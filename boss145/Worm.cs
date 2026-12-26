using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace BossLab;

public partial class Fighter
{
    // Body segments follow their neighbours. Measure their motion on screen
    // instead of querying the chain or following the head underground.
    readonly uint[] sampled=new uint[Main.maxNPCs];
    readonly Vector2[] positions=new Vector2[Main.maxNPCs];
    readonly List<(Vector2 d,Vector2 v,int type,int flight)> wormView=new();

    bool swapGear;
    uint mobileUntil,rideAt;

    static bool Spit(int t)=>t is NPCID.VileSpit or NPCID.VileSpitEaterOfWorlds;

    internal int WormAimAge {get; private set;}

    void Worm(Player p)
    {
        uint now=Main.GameUpdateCount;
        wormView.Clear();
        WormAimAge=-1;
        int pieces=0;
        float nearest=float.MaxValue;
        foreach(var n in Main.ActiveNPCs)
        {
            if(n.type is not (NPCID.EaterofWorldsHead or NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail) &&
               !Spit(n.type))continue;
            if(n.hide || n.alpha>=255 || n.life<=0 || !InSight(p,n))continue;
            int id=n.whoAmI;
            var v=now-sampled[id]==1 ? n.Center-positions[id] : n.velocity;
            if(v.LengthSquared()>24*24)v=Vector2.Zero;
            positions[id]=n.Center;
            sampled[id]=now;
            int flight=n.type==NPCID.EaterofWorldsHead ? FreeFlight(p,n.Center,v) : 0;
            wormView.Add((n.Center-p.Center,v,n.type,flight));
            if(Spit(n.type))continue;
            pieces++;
            float score=Vector2.DistanceSquared(n.Center,p.Center)*(n.type==NPCID.EaterofWorldsHead ? .5f:1);
            if(score>=nearest)continue;
            nearest=score;
            last=n.Center;
            drift=v;
            seen=now;
            probe=1;
        }
        Runway(p,now);
        p.controlUseItem=false;
        if(swapGear && (p.controlJump || p.controlHook || p.grappling[0]>=0))mobileUntil=now+70;
        if(p.controlHook)return;
        bool lost=wormView.Count==0;
        int age=(int)(now-seen);
        // Keep the cursor on the last crossing while running or recovering
        // from a cast. Stop extrapolating before the worm can turn underground.
        if(lost && (seen==0 || age>150))return;
        Vector2 track=last-p.Center+drift*Math.Min(age+8,16);
        if(lost){
            var lane=new Vector2(Math.Clamp(track.X,-380,380),Math.Clamp(track.Y,100,260));
            track=Vector2.Lerp(track,lane,Math.Min(1,age/36f));
        }
        if(lost || pieces is >0 and <=4){
            WormAimAge=age;
            Aim(p.Center+track.SafeNormalize(Vector2.UnitY)*270);
        }
        if(p.itemAnimation>0 && !p.channel)return;
        if(lost && (age<38 || age>85 || probe==0))return;
        var guard=Intercept(p);
        int slot=ChooseWormItem(p,pieces,ref guard);
        if(swapGear && !p.UsingOrReusingItem)
        {
            // Stay in the movement set across a brief landing. Only put on
            // the defensive set when we have a real swing to make.
            int set=guard!=Vector2.Zero ? 2 : now<mobileUntil || p.velocity.Y!=0 ? 1 : 0;
            if(set!=p.CurrentLoadoutIndex && (slot>=0 || set==1))p.TrySwitchingLoadout(set);
        }
        if(slot<0)return;
        p.selectedItemState.Select(slot);
        if(p.HeldItem.type!=p.inventory[slot].type)return;
        var line=lost ? track.SafeNormalize(Vector2.UnitY) : guard!=Vector2.Zero ? guard : Pierce(p);
        WormAimAge=lost?age:0;
        Aim(p.Center+line*270);
        p.ChangeDir(line.X>0?1:-1);
        p.controlUseItem=p.releaseUseItem || p.HeldItem.autoReuse || p.channel;
        if(lost && p.controlUseItem)probe=0;
    }

    // Only choose items we can actually use from the hotbar. Reserve the last
    // bit of mana by switching to arrows whenever the staff can't fire.
    int ChooseWormItem(Player p,int pieces,ref Vector2 guard)
    {
        int bow=-1,staff=-1,blade=-1,scythe=-1,fox=-1;
        for(int i=0;i<10;i++)
        {
            var item=p.inventory[i];
            if(item.IsAir)continue;
            bool mana=p.manaFlower || p.statMana>=p.GetManaCost(item);
            if(item.type==ItemID.BladeofGrass || item.type==ItemID.SilverBroadsword)blade=i;
            else if(item.useAmmo==AmmoID.Arrow && p.HasAmmo(item))bow=i;
            else if(item.type==ItemID.PalworldMinionFoxsparks)fox=i;
            else if(item.type==ItemID.DemonScythe && mana)scythe=i;
            else if(item.type is >= ItemID.AmethystStaff and <= ItemID.DiamondStaff && mana)staff=i;
        }
        if(wormView.Count==0){
            // One covering cast per gap. Save the arrows and enough mana
            // for a follow-up when the head actually breaks the surface.
            int slot=scythe>=0?scythe:staff;
            return slot>=0 && p.statMana>=2*p.GetManaCost(p.inventory[slot]) ? slot : -1;
        }
        if(guard!=Vector2.Zero && blade>=0)return blade;
        guard=Vector2.Zero;
        if(fox>=0)return fox;
        // The bow's item damage alone leaves out the piercing arrow.
        if(pieces<=4 && staff>=0 && bow<0)return staff;
        if(scythe>=0)return scythe;
        if(bow>=0)return bow;
        if(staff>=0)return staff;
        return -1;
    }

    // In open air the nearby head drops by 0.11 px/tick of vertical speed.
    // A platform can let it steer again. Stop extrapolating at that crossing.
    static int FreeFlight(Player p,Vector2 head,Vector2 v)
    {
        for(int t=0;t<36;t+=3)
        {
            var q=head+v*t+new Vector2(0,.055f*t*(t+1));
            int x=(int)(q.X/16), y=(int)(q.Y/16);
            if(!Visible(p,x,y))return t;
            for(int j=y-1;j<=y+1;j++)
                if(Visible(p,x,j) && IsGround(x,j))return t;
        }
        return 36;
    }

    // Face the incoming spit early enough for the swing and the leaf.
    Vector2 Intercept(Player p)
    {
        float first=20;
        Vector2 aim=Vector2.Zero;
        foreach(var (d,v,type,_) in wormView)
        {
            if(!Spit(type))continue;
            var rel=v-p.velocity;
            float t=-Vector2.Dot(d,rel)/Math.Max(1,rel.LengthSquared());
            if(t<=0 || t>=first || (d+rel*t).LengthSquared()>58*58)continue;
            first=t;
            aim=(d+rel*(t*.45f)).SafeNormalize(Vector2.UnitX);
        }
        return aim;
    }

    // Project the runner as well as the enemies. A reversal takes about 12
    // ticks just to brake. Include the descent and the first visible landing.
    float RunGap(Player p,int way,bool jump,float landing)
    {
        float best=250, x=0,y=0,vx=p.velocity.X*way,vy=p.velocity.Y;
        int lift=jump?12:(int)Math.Max(0,(long)jumping-Main.GameUpdateCount);
        if(jump && p.velocity.Y!=0)vx=Math.Max(vx,Math.Min(8.6f,vx*1.4f));
        float sprint=Math.Max(p.maxRunSpeed,p.accRunSpeed);
        // After knockback we can pass through the current segment. Pick
        // the lane that will still be open when normal contact resumes.
        int grace=p.immune ? Math.Clamp(p.immuneTime-6,0,33) : 0;
        for(int i=1;i<=42;i++)
        {
            vx=vx<0 ? vx+p.runSlowdown+p.runAcceleration : vx<p.maxRunSpeed?vx+p.runAcceleration:vx>sprint+.1f?vx-.1f:Math.Min(sprint,vx+.05f);
            x+=way*vx;
            vy=i<=lift?-4.6f:Math.Min(10,vy+.4f);
            y=Math.Min(landing,y+vy);
            if(i%3!=0 || i<grace)continue;
            foreach(var (d,v,type,flight) in wormView)
            {
                var gap=d+v*i-new Vector2(x,y);
                int t=Math.Min(i,flight);
                gap.Y+=.055f*t*(t+1);
                float r=gap.Length()-(Spit(type)?28:type==NPCID.EaterofWorldsHead?47:40);
                best=Math.Min(best,r+(i-grace)*.6f);
            }
        }
        return best;
    }

    // A head skimming a platform can follow us for the whole straight.
    // Leave that lane while it still has to turn, but don't drop into a second worm.
    bool Dive(Player p,int x,int y)
    {
        bool chase=false;
        foreach(var (d,v,type,_) in wormView)
        {
            if(type==NPCID.EaterofWorldsHead && Math.Abs(d.Y)<52 && Math.Abs(v.Y)<2 &&
               Math.Abs(v.X)>4 && d.X*v.X<0 && Math.Abs(d.X)>165 && Math.Abs(d.X)<560)chase=true;
        }
        if(!chase)return false;
        for(int j=6;j<=20;j++)
        {
            if(!Footing(p,x+dir*6,y+j))continue;
            foreach(var part in wormView)
                for(int i=4;i<=36;i+=4)
                {
                    var d=part.d+part.v*i-new Vector2(p.velocity.X*i,Math.Min(j*16,.2f*i*i));
                    if(d.LengthSquared()<85*85)return false;
                }
            return true;
        }
        return false;
    }

    // Only mount over a visible section and while falling. The game itself
    // decides whether the landing bounces or hurts.
    bool Saddle(Player p,uint now,NPC head=null)
    {
        if(p.miscEquips[3].type!=ItemID.SlimySaddle)return false;
        // SetControls runs after the normal mount key has already been read.
        // Use the key's own handler, which checks the item and space to mount.
        if(p.mount.Active)
        {
            if(p.releaseMount && (p.velocity.Y<=0 || now-rideAt>18))p.QuickMount();
            return true;
        }
        if(!p.releaseMount || now-rideAt<35 || p.velocity.Y<2)return false;
        if(bossType==NPCID.SkeletronHead)
        {
            if(head==null)return false;
            var d=head.Center-p.Center;
            var v=head.velocity-p.velocity;
            float gap=d.Y-head.height/2-p.height/2;
            if(gap<=0 || v.Y>=0)return false;
            float t=gap/-v.Y;
            if(t>8 || Math.Abs(d.X+v.X*t)>head.width/2+2)return false;
            p.QuickMount();
            rideAt=now;
            return p.mount.Active;
        }
        if(now<dropping)return false;
        foreach(var (d,v,type,_) in wormView)
        {
            if(Spit(type) || d.Y<52 || d.Y>140)continue;
            var rel=v-p.velocity;
            if(rel.Y>=0)continue;
            float t=(d.Y-43)/-rel.Y;
            if(t<1 || t>8 || Math.Abs(d.X+rel.X*t)>24)continue;
            p.QuickMount();
            rideAt=now;
            return p.mount.Active;
        }
        return false;
    }

    // Check the actual hook direction. At the end of a lane it points
    // slightly back, even when the player is still running forward.
    bool WormHookClear(Vector2 pull)
    {
        float t=pull.Length()/12+5;
        foreach(var part in wormView)
        {
            var d=part.d+part.v*t;
            if(Math.Abs(d.X-pull.X)<120 && d.Y<0 && d.Y>pull.Y-80)return false;
        }
        return true;
    }

    void Runway(Player p,uint now)
    {
        int x=X(p),y=Feet(p);
        bool ground=p.velocity.Y==0 && Footing(p,x,y);
        p.controlDown=p.controlHook=p.controlUp=false;
        p.controlJump=now<jumping;
        if(dir==0)dir=1;
        int edge=(x-origin)*dir;
        if(p.grappling[0]>=0)
        {
            var hook=Main.projectile[p.grappling[0]];
            if(Vector2.Distance(p.Center,hook.Center)<42 || now-hooked>32)
                p.controlJump=p.releaseJump;
            return;
        }
        if(ground && now>=dropping && y<floor-5 && Main.tileSolidTop[Main.tile[x,y+1].TileType] && Dive(p,x,y))
            dropping=now+12;
        p.controlDown=now<dropping;
        if(Saddle(p,now) || p.controlDown)
        {
            p.controlLeft=dir<0;
            p.controlRight=dir>0;
            p.controlJump=false;
            return;
        }
        float landing=ground ? 0:420;
        if(!ground)
            for(int j=0;j<=20;j++)
                if(Footing(p,x,y+j)){landing=(y+j+1)*16-p.Bottom.Y;break;}
        float run=RunGap(p,dir,false,landing);
        bool pushed=p.immune && p.immuneTime>=28;
        if((pushed || now>=backstep) && (edge>=42 || run<42) || edge>=67)
        {
            float back=RunGap(p,-dir,false,landing);
            if(edge>=67 || edge>=42 && back>65 || edge> -44 && run<42 && back>run+(pushed?12:30))
            {
                dir=-dir;
                backstep=now+42;
                run=back;
            }
        }
        // Use the upper platform as an exit, especially after a hit.
        if(y>=floor-4 && now-hooked>45 && (pushed || ground && run>62) && Hook(p,null))
        {
            jumping=0;
            p.controlJump=false;
        }
        if(run<55)mobileUntil=now+50;
        if(!p.controlHook && run<50 && now>=jumping)
        {
            bool canJump=p.releaseJump && (ground || p.velocity.Y>0 && p.AnyExtraJumpUsable());
            float hop=canJump ? RunGap(p,dir,true,landing) : -100;
            if((ground || run<12 || p.velocity.Y>=4) && hop>run+14 && Visible(p,x,y-6))
            {
                jumping=now+12;
                p.controlJump=true;
            }
            else if(!ground && p.velocity.Y>=-3 && now-hooked>42 && run<24)
                Hook(p,null);
        }
        p.controlLeft=dir<0;
        p.controlRight=dir>0;
    }

    // Try one line through each visible piece. Score all the pieces crossing
    // that line when the shot reaches them, including spit we can intercept.
    Vector2 Pierce(Player p)
    {
        int item=p.HeldItem.type;
        bool bow=p.HeldItem.useAmmo==AmmoID.Arrow, fox=item==ItemID.PalworldMinionFoxsparks;
        var ammo=bow?p.PickAmmo_PickAmmoItem(p.HeldItem):null;
        float speed=bow?(p.HeldItem.shootSpeed+(ammo?.shootSpeed??0))*(p.archery?1.2f:1f):
            item==ItemID.DemonScythe?6:fox?22:item==ItemID.SapphireStaff?p.HeldItem.shootSpeed:40;
        // A Jester's Arrow travels twice per game tick.
        if(bow && ammo?.type==ItemID.JestersArrow)speed*=2;
        float width=bow?22:32;
        float horizon=bow && wormView.Count<=4 ? 36:25;
        float best=-1;
        Vector2 line=Vector2.UnitX;
        foreach(var (d,v,_,flight) in wormView)
        {
            var point=d;
            for(int i=0;i<3;i++)
            {
                float t=Math.Min(horizon,point.Length()/speed);
                point=d+v*t;
                float air=Math.Min(t,flight);
                point.Y+=.055f*air*(air+1);
            }
            var axis=point.SafeNormalize(Vector2.UnitX);
            float score=0;
            foreach(var (gap,vel,type,airTime) in wormView)
            {
                var relative=axis*speed-vel;
                float t=Vector2.Dot(gap,relative)/Math.Max(1,relative.LengthSquared());
                if(t<0 || t>65)continue;
                float air=Math.Min(t,airTime);
                float miss=(gap-relative*t+new Vector2(0,.055f*air*(air+1))).Length();
                if(miss>width)continue;
                float value=type==NPCID.EaterofWorldsHead?1.6f:1;
                if(Spit(type))value=gap.Length()<210?6:1.4f;
                score+=value*(1-.42f*miss/width)/(1+t*.025f);
            }
            if(score>best){best=score;line=axis;}
        }
        return line;
    }
}
