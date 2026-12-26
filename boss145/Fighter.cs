using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace BossLab;

// Local single-player controls only. The test harness owns setup and scoring.
public partial class Fighter : ModPlayer
{
    int bossType, summonItem;
    internal bool CallImps;
    bool summoned, hold, guarding, surface;
    int probe, retreat;
    uint retreatUntil;
    uint seen, lastSpike;
    Vector2 last, drift;
    int dir, origin, floor, turning;
    uint jumping, dropping, hooked, rushUntil, belowUntil, backstep;

    uint fightAt;
    public void Begin(int type, int summon, bool preSpike, bool stationary, bool onSurface)
    {
        if(type==NPCID.EaterofWorldsHead)
        {
            Array.Clear(sampled);
            swapGear=Player.Loadouts[1].Armor[0].type==ItemID.JungleHat &&
                     Player.Loadouts[2].Armor[0].type==ItemID.PlatinumHelmet;
            mobileUntil=rideAt=0;
        }
        if(type==NPCID.SkeletronHead){skullTracks.Clear();firing=waiting=false;rideAt=0;}
        if(type is NPCID.QueenSlimeBoss or NPCID.TheDestroyer || Hunt(type))ResetFlight();
        CallImps=false;
        hold=stationary;
        surface=onSurface;
        probe=1;
        retreat=0;
        retreatUntil=0;
        returning=false;
        summoned=Tower(type) || type is NPCID.SkeletronHead or NPCID.WallofFlesh or NPCID.CultistBoss;
        seen=lastSpike=jumping=dropping=hooked=rushUntil=belowUntil=backstep=0;
        observed=measured=escapeUntil=baitAt=0;
        last=drift=span=oldSpan=oldCenter=Vector2.Zero;
        dir=turning=landing=width=lastWidth=sideX=sideY=0;
        baitY=0;
        bool fox=Player.inventory[1].type==ItemID.PalworldMinionFoxsparks;
        guarding=type==NPCID.BrainofCthulhu && fox && !hold;
        fightAt=Main.GameUpdateCount+(preSpike || fox ? 270u : 0u);
        bossType=type;
        summonItem=summon;
        origin=X(Player);
        if(type==NPCID.HallowBoss)origin+=ArenaHalf-80;
        floor=Feet(Player);
    }

    public void Stop() => bossType=0;
    public static Rectangle View
    {
        get
        {
            float zoom=Math.Max(1f,Main.GameViewMatrix.Zoom.X);
            int w=(int)(Main.screenWidth/zoom), h=(int)(Main.screenHeight/zoom);
            return new((int)Main.screenPosition.X+(Main.screenWidth-w)/2,
                (int)Main.screenPosition.Y+(Main.screenHeight-h)/2,w,h);
        }
    }
    public static bool InSight(Player p, Entity target)
    {
        if (!View.Intersects(target.Hitbox)) return false;
        var cell=target.Center.ToTileCoordinates();
        return WorldGen.InWorld(cell.X,cell.Y,1) && Lighting.Brightness(cell.X,cell.Y)>0.04f
            && Collision.CanHitLine(p.position,p.width,p.height,target.position,target.width,target.height);
    }
    static int X(Player p) => (int)(p.Center.X / 16);
    static int Feet(Player p) => (int)((p.Bottom.Y - 1) / 16);
    static bool Visible(Player p, int x, int y)
    {
        if (!WorldGen.InWorld(x,y,12)) return false;
        var v = new Vector2(x*16+8, y*16+8);
        return View.Contains(v.ToPoint()) && Lighting.Brightness(x,y) > 0.08f
            && Collision.CanHitLine(p.position,p.width,p.height,v,1,1);
    }

    // For a slope, look at the air above the step. Never inspect a landing under a roof.
    static bool Footing(Player p, int x, int y)
    {
        if (!WorldGen.InWorld(x,y,12) || !Visible(p,x,y-2) || Lighting.Brightness(x,y)<=0.08f) return false;
        for (int row=y-2; row<=y; row++)
            if (IsWall(x,row) || Main.tile[x,row].LiquidAmount>0) return false;
        return IsGround(x,y+1);
    }

    static bool IsGround(int x,int y){
        var t=Main.tile[x,y]; return t.HasUnactuatedTile && (Main.tileSolid[t.TileType]||Main.tileSolidTop[t.TileType]);
    }
    static bool IsWall(int x,int y)=>IsGround(x,y)&&!Main.tileSolidTop[Main.tile[x,y].TileType];
    static void Aim(Vector2 world) {
        Main.mouseX=(int)(world.X-Main.screenPosition.X);
        Main.mouseY=(int)(world.Y-Main.screenPosition.Y);
        Main.SmartCursorWanted_Mouse=false;
    }

    // All four copies have the same unsigned distance from the player. Never give
    // the controller a quadrant or velocity from the underlying brain NPC.
    Vector2 ShadowSpan(Player p)
    {
        foreach(var n in Main.ActiveNPCs)
        {
            if(n.type!=NPCID.BrainofCthulhu || n.hide || n.alpha>=255 || !InSight(p,n)) continue;
            // Damage on the visible health bar confirms that the shield is gone.
            if(n.life<n.lifeMax) guarding=false;
            var d=n.Center-p.Center;
            return new Vector2(Math.Abs(d.X),Math.Abs(d.Y));
        }
        return new Vector2(9999);
    }
    Vector2 span, oldSpan, oldCenter;
    int sideX, sideY;
    uint observed;
    // When a runner gains ground on one copy, the horizontal gap closes.
    // Ignore slow motion, sudden reappearances and tiny ambiguous differences.
    void TrackShadows(Player p)
    {
        span=ShadowSpan(p);
        uint now=Main.GameUpdateCount;
        if(span.X>900 || Math.Abs(span.X-oldSpan.X)>135 || Math.Abs(span.Y-oldSpan.Y)>135)
        {
            sideX=sideY=0;
        }
        else if(now-observed<6)return;
        else
        {
            Vector2 move=p.Center-oldCenter;
            Vector2 closing=oldSpan-span;
            if(Math.Abs(move.X)>22 && Math.Abs(closing.X)>12)sideX=Math.Sign(move.X*closing.X);
            if(Math.Abs(move.Y)>20 && Math.Abs(closing.Y)>10)sideY=Math.Sign(move.Y*closing.Y);
        }
        oldSpan=span;
        oldCenter=p.Center;
        observed=now;
    }

    NPC Target(Player p, out NPC boss, out NPC incoming)
    {
        NPC add=null;
        boss=incoming=null;
        float urgency=0;
        float best=float.MaxValue;
        foreach(var n in Main.ActiveNPCs)
        {
            // Do not use the NPC list to pick the real brain among its illusions.
            if(bossType==NPCID.BrainofCthulhu && n.type!=NPCID.Creeper)continue;
            if(n.life<=0 || n.hide || n.alpha>=255 || !InSight(p,n)) continue;
            if(n.type==bossType) boss=n;
            if(!n.friendly && n.damage>0)
            {
                var gap=n.Center-p.Center;
                var rel=n.velocity-p.velocity;
                float t=Math.Clamp(-Vector2.Dot(gap,rel)/Math.Max(1,rel.LengthSquared()),0,27);
                float danger=72+n.width/2-(gap+rel*t).Length()-t;
                if(danger>urgency){ urgency=danger; incoming=n; }
            }
            if(n.dontTakeDamage) continue;
            bool minion=bossType==NPCID.EyeofCthulhu ? n.type==NPCID.ServantofCthulhu :
                bossType==NPCID.BrainofCthulhu ? n.type==NPCID.Creeper :
                bossType==NPCID.SkeletronHead ? n.type==NPCID.SkeletronHand :
                bossType==NPCID.QueenBee ? n.type is NPCID.Bee or NPCID.BeeSmall :
                n.type==NPCID.BlueSlime || n.type==NPCID.SlimeSpiked;
            if(!minion) continue;
            float d=Vector2.DistanceSquared(n.Center,p.Center);
            if(bossType==NPCID.QueenBee && d>240*240)continue;
            if(bossType==NPCID.KingSlime && d>(n.type==NPCID.SlimeSpiked?280*280:148*148))continue;
            if(d<best){ add=n; best=d; }
        }
        return add ?? (boss!=null && !boss.dontTakeDamage ? boss : null);
    }

    Vector2 Lead(Player p,NPC target)
    {
        var gap=target.Center-p.Center;
        var velocity=target.velocity;
        if(target.type==NPCID.WallofFleshEye)velocity.X=drift.X;
        float speed=Math.Max(1,p.HeldItem.shootSpeed);
        if(p.HeldItem.type==ItemID.BladeofGrass) return target.Center+velocity*4;
        if(p.HeldItem.type==ItemID.SpikyBall) return p.Center+new Vector2(160*dir,40);
        if(p.HeldItem.type is ItemID.PlatinumBow or ItemID.MoltenFury or ItemID.StarCannon or ItemID.BeesKnees or ItemID.BeeGun)
        {
            speed+=p.PickAmmo_PickAmmoItem(p.HeldItem)?.shootSpeed??0;
            if((bossType is NPCID.SkeletronHead or NPCID.WallofFlesh) && p.inventory[54].type==ItemID.JestersArrow)
                speed*=p.archery?2.4f:2;
            if(p.HeldItem.type==ItemID.BeesKnees && p.archery)speed*=1.2f;
            var aim=gap;
            for(int i=0;i<4;i++) aim=gap+velocity*Math.Min(36,aim.Length()/speed);
            return p.Center+aim;
        }
        if(bossType!=NPCID.EyeofCthulhu) speed*=5;
        if(target.type!=bossType) return target.Center+velocity*Math.Min(14,gap.Length()/speed);
        float horizon=velocity.LengthSquared()>11*11 ? 15 : 25;
        var offset=gap;
        for(int i=0;i<6;i++)
            offset=gap+velocity*Math.Min(horizon,offset.Length()/speed);
        return p.Center+offset;
    }


    // Regular throws and a single summon before using the boss item.
    static void Prepare(Player p,uint left)
    {
        p.controlUseItem=false;
        if(p.itemAnimation>0 || !p.releaseUseItem)return;
        if(left>62 && p.inventory[3].type==ItemID.SpikyBall)
        {
            p.selectedItemState.Select(3);
            int i=p.inventory[3].stack;
            int side=i%2==0 ? -1:1;
            Aim(p.Center+new Vector2(side*160,100-(i-1)/2*54));
            p.ChangeDir(side);
        }
        else if(left<=62 && left>30 && p.inventory[1].type==ItemID.PalworldMinionFoxsparks &&
                p.ownedProjectileCounts[ProjectileID.PalworldMinionFoxsparks]==0)
        {
            p.selectedItemState.Select(1);
            Aim(p.Center+new Vector2(60,-50));
        }
        else return;
        p.controlUseItem=true;
    }

    // Finish a short step even if a single flame briefly stops the charge.
    void Sidestep(Player p,NPC eye,ref NPC target)
    {
        uint now=Main.GameUpdateCount;
        p.controlJump=now<jumping;
        bool closing=false;
        if(eye!=null)
        {
            var d=eye.Center-p.Center;
            var v=eye.velocity-p.velocity;
            float t=Math.Clamp(-Vector2.Dot(d,v)/Math.Max(1,v.LengthSquared()),0,16);
            closing=d.LengthSquared()<140*140 && t>0 && (d+v*t).LengthSquared()<44*44;
            if(closing)
            {
                target=eye;
                retreat=d.X<0 ? 1:-1;
                retreatUntil=now+12;
            }
        }
        if(now>=retreatUntil || target==null) return;
        int step=retreat;
        int x=X(p),y=Feet(p);
        if(p.velocity.Y==0 && !Footing(p,x+step*3,y)) return;
        foreach(var n in Main.ActiveNPCs)
        {
            if(n.type!=NPCID.Creeper || n.hide || n.alpha>=255 || !InSight(p,n)) continue;
            var other=n.Center-p.Center+n.velocity*6;
            if(other.X*step>0 && other.X*step<85 && Math.Abs(other.Y)<55)
            {
                if(closing && eye.Center.Y>p.Center.Y-24 && p.velocity.Y==0 && p.releaseJump && Visible(p,x,y-5))
                {
                    jumping=Main.GameUpdateCount+7;
                    p.controlJump=true;
                }
                return;
            }
        }
        p.controlLeft=step<0;
        p.controlRight=step>0;
    }

    // The impact of our own visible shot gives away a side, until the next fade.
    public override void OnHitNPCWithProj(Projectile proj,NPC target,NPC.HitInfo hit,int damageDone)
    {
        if(bossType!=0 && Player.inventory[0].type==ItemID.ArcSurge && proj.type==Player.inventory[0].shoot &&
           damageDone>0 && !Trial.RecordNPC.Hidden(target) && target.alpha<255 && InSight(Player,target))
            arcHits.Enqueue(Main.GameUpdateCount);
        if(!surface || bossType==0 || target.type!=NPCID.BrainofCthulhu || damageDone<=0 ||
            !InSight(Player,proj) || !InSight(Player,target) || target.alpha>=255 || target.hide) return;
        float offset=proj.Center.X-Player.Center.X;
        if(Math.Abs(offset)>36)sideX=Math.Sign(offset);
    }

    public override void SetControls()
    {
        var p=Player;
        if(CallImps && p==Main.LocalPlayer && Main.netMode==NetmodeID.SinglePlayer && !Main.gameMenu && !p.dead)
        {
            p.controlUseItem=false;
            if(p.itemAnimation>0)return;
            if(p.slotsMinions>=p.maxMinions){CallImps=false; p.selectedItemState.Select(0);return;}
            p.selectedItemState.Select(RailAssist?0:1);
            Aim(p.Center-new Vector2(0,60));
            p.controlUseItem=(p.HeldItem.type is ItemID.ImpStaff or ItemID.AbigailsFlower or ItemID.SanguineStaff or ItemID.XenoStaff) && p.releaseUseItem;
            return;
        }
        if(RailAssist && p==Main.LocalPlayer && Main.netMode==NetmodeID.SinglePlayer && !Main.gameMenu && !p.dead){Rail(p);return;}
        if(bossType==0 || p!=Main.LocalPlayer || Main.netMode!=NetmodeID.SinglePlayer ||
           Main.gameMenu || p.dead || (p.wet && bossType!=NPCID.QueenBee) || p.gravDir!=1) return;
        if(p.mount.Active && !(bossType==NPCID.Spazmatism && p.mount.Type==MountID.PirateShip) &&
           !(bossType is NPCID.EaterofWorldsHead or NPCID.SkeletronHead && p.mount.Type==MountID.Slime))return;
        if(Main.GameUpdateCount<fightAt)
        {
            Prepare(p,fightAt-Main.GameUpdateCount);
            return;
        }
        if(bossType==NPCID.TheDestroyer && Perch>=0 && Barrage(p))return;
        if(!summoned && bossType==NPCID.HallowBoss){ReleaseLacewing(p);return;}
        if(!summoned && bossType is NPCID.DukeFishron or NPCID.Plantera or NPCID.Golem){Lure(p);return;}
        if(!summoned)
        {
            if(p.HeldItem.type==summonItem && p.itemAnimation>0) summoned=true;
            else if(p.inventory[2].type==summonItem)
            {
                p.selectedItemState.Select(2);
                p.controlUseItem=p.releaseUseItem;
                return;
            }
            else return;
        }
        if(bossType==NPCID.KingSlime && Trial.KingTrap){ShootUp(p);return;}
        if(bossType==NPCID.DukeFishron && p.inventory[0].type==ItemID.DaedalusStormbow){StormBow(p);return;}
        if(Hunt(bossType)){Duel(p);return;}
        if(bossType is NPCID.QueenSlimeBoss or NPCID.TheDestroyer){Fly(p);return;}
        if(bossType==NPCID.WallofFlesh){March(p);return;}
        if(bossType==NPCID.EaterofWorldsHead){Worm(p);return;}
        if(bossType==NPCID.BrainofCthulhu) TrackShadows(p);
        var target=Target(p,out var boss,out var incoming);
        p.controlUseItem=false;
        if(hold || guarding || surface)
        {
            p.controlLeft=p.controlRight=p.controlUp=p.controlDown=p.controlJump=p.controlHook=false;
            if(guarding)
            {
                Sidestep(p,incoming,ref target);
                if(target!=null)seen=Main.GameUpdateCount;
            }
            // A brief gap in the swarm needn't trigger a weapon swap.
            if(target==null && (hold || seen==0 || Main.GameUpdateCount-seen<24 || span.X>900))return;
        }
        else if(bossType==NPCID.SkeletronHead){p.controlDash=false;Bones(p,boss);}
        else if(bossType==NPCID.QueenBee) Hive(p,boss,incoming);
        else if(bossType==NPCID.KingSlime) Kite(p,boss);
        else Orbit(p,boss??incoming);
        if(boss!=null){seen=Main.GameUpdateCount; last=boss.Center; drift=boss.velocity;}
        if(bossType is NPCID.QueenBee or NPCID.SkeletronHead)
        {
            if(bossType==NPCID.QueenBee)p.controlDash=false;
            if(!p.controlDash && TryBash(p,incoming,boss))return;
        }
        if(p.controlHook || p.inventory[0].type!=ItemID.EmeraldStaff && bossType!=NPCID.SkeletronHead) return;
        if(p.HeldItem.type==ItemID.PalworldMinionFoxsparks && p.channel && target!=null)
        {
            Aim(target.Center+target.velocity*4);
            p.controlUseItem=true;
            return;
        }
        if(p.itemAnimation>0) return;
        int opening=p.inventory[1].type;
        bool useOpening=bossType==NPCID.BrainofCthulhu && target?.type==NPCID.Creeper && (opening switch
        {
            ItemID.PlatinumBow=>p.inventory[54].type==ItemID.JestersArrow,
            ItemID.SpikyBall=>Main.GameUpdateCount-lastSpike>72 && p.velocity.Y==0,
            ItemID.BladeofGrass or ItemID.PalworldMinionFoxsparks=>true,
            _=>false
        });
        // Start the swing before contact, allowing for the staff's recovery time.
        bool close=surface && !guarding && target==null && p.inventory[4].type==ItemID.BladeofGrass &&
            span.X<148 && span.Y<150;
        int slot=close ? 4 : useOpening ? 1 : 0;
        if(bossType==NPCID.SkeletronHead && opening==ItemID.BeesKnees &&
           p.PickAmmo_PickAmmoItem(p.inventory[1])?.type==ItemID.WoodenArrow)
        {
            if(p.CurrentLoadoutIndex==0 && p.Loadouts[1].Armor[4].type==ItemID.HiveBackpack)
                p.TrySwitchingLoadout(1);
            slot=1;
        }
        p.selectedItemState.Select(slot);
        if(p.HeldItem.type!=p.inventory[slot].type) return;
        Vector2 at;
        if(target!=null) at=Lead(p,target);
        else if(bossType==NPCID.BrainofCthulhu)
        {
            // Let the game handle homing. Aim along the open diagonal, not at an NPC slot.
            if(surface)
            {
                if(span.X>900)return;
                // The continuous floor favors the two upper images. Probe both until a hit.
                int side=sideX==0 ? probe : sideX;
                at=p.Center+new Vector2(side*span.X,-span.Y);
                if(p.releaseUseItem || p.HeldItem.autoReuse)probe=-side;
            }
            else
            {
                int side=dir==0 ? 1:dir;
                at=p.Center+new Vector2(sideX==0 ? -side*260 : sideX*span.X,
                    sideY==0 ? (p.velocity.Y<0 ? 185:-185) : sideY*span.Y);
            }
        }
        else
        {
            uint lost=Main.GameUpdateCount-seen;
            if(seen==0 || lost>90) return;
            at=last+drift*Math.Min(lost,drift.Length()>12 ? 8:20);
            at=Vector2.Clamp(at,new Vector2(View.Left+8,View.Top+8),new Vector2(View.Right-8,View.Bottom-8));
        }
        Aim(at);
        p.ChangeDir(at.X>p.Center.X?1:-1);
        p.controlUseItem=p.releaseUseItem || p.HeldItem.autoReuse;
        if(p.controlUseItem && p.HeldItem.type==ItemID.SpikyBall)lastSpike=Main.GameUpdateCount;
    }

    // Against a jumper, keep a lateral gap on the platform above its last landing.
    void Kite(Player p,NPC boss)
    {
        uint now=Main.GameUpdateCount;
        int x=X(p), y=Feet(p);
        bool ground=p.velocity.Y==0 && Footing(p,x,y);
        p.controlJump=now<jumping;
        p.controlDown=now<dropping;
        p.controlHook=false;
        if(dir==0) dir=1;
        if(boss!=null && boss.velocity.Y==0 && !boss.dontTakeDamage)
            landing=(int)(boss.Bottom.Y/16);
        float dx=(boss?.Center.X??last.X)-p.Center.X;
        bool recent=boss!=null || seen!=0&&now-seen<70;
        // If a diagonal hook pulls us out of a head-on jump, keep that new direction.
        if(boss!=null && p.grappling[0]>=0 && p.velocity.X*dir< -6 &&
            dx*dir>0 && (x-origin)*dir> -35)
            dir=-dir;
        // A teleport can begin off screen. Growth on our own platform is the other cue.
        bool appearing=boss!=null && (now-seen<=2 ? boss.width>lastWidth : Math.Abs(dx)<490 && boss.velocity.Y==0) &&
            Math.Abs(boss.Bottom.Y-p.Bottom.Y)<6 && Math.Abs(dx)>145;
        if(boss!=null) lastWidth=boss.width;
        // Visible shrink over several frames warns of a teleport. Don't brake at the old position.
        if(boss!=null && now>=escapeUntil)
        {
            if(now-measured>12 || boss.velocity.Y!=0)
            { measured=now; width=boss.width; }
            else if(width-boss.width>=5)
            {
                if((x-origin)*dir>35 && !Threat(p,-dir*5)) dir=-dir;
                escapeUntil=now+83;
            }
        }
        // Complete the pass instead of repeatedly steering toward a moving distance threshold.
        int edge=(x-origin)*dir;
        if(edge>=65 || edge>=38 && now>=escapeUntil && !Threat(p,-dir*5) &&
            (edge>=49 || !recent || dx*dir< -600))
        {
            // At the top, cross to the lower lane before reversing toward a jumping king.
            bool blocked=!recent || dx*dir<0 && Math.Abs(landing-y-1)<=3;
            if(ground && y<floor-3 && edge<53 && blocked && !PlatformAbove(p,x,y) &&
                CanDescend(p,x,y,true))
            {
                dropping=now+14;
                p.controlDown=true;
            }
            else if(now>=dropping || edge>=65)
            {
                dir=-dir;
                returning=true;
            }
        }
        if(Math.Abs(x-origin)<14) returning=false;
        bool under=landing!=0 ? y>=landing-5 : y>=floor-2;
        bool pressed=recent && dx*dir>0 && Math.Abs(dx)<495;
        // King Slime can pass through a platform when the player's top is below its bottom.
        // Keep running clear of its landing instead of jumping straight back into it.
        bool overhead=dropping!=0 && now<dropping+65 && boss!=null && p.Top.Y>boss.Bottom.Y && Math.Abs(dx)<430;
        if(ground && !p.controlDown && !p.controlJump)
        {
            // Pass over a possible reappearance on our own lane, using only the shrink cue.
            bool vanish=escapeUntil>now && escapeUntil-now<=52 && escapeUntil-now>=42;
            // Spend altitude on a straightaway. A rising king cannot follow immediately.
            bool rising=boss!=null && boss.velocity.Y< -3 && boss.Bottom.Y<p.Bottom.Y;
            // Once the teleport has committed, invite it down through this platform.
            bool bait=(now<escapeUntil && escapeUntil-now<=52 || appearing) && y<floor-3 &&
                (baitAt==0 || now-baitAt>140) && p.miscEquips[4].type==ItemID.GrapplingHook;
            if(bait && CanDescend(p,x,y,true))
            {
                baitAt=now;
                baitY=p.Bottom.Y;
                dropping=now+14;
                p.controlDown=true;
            }
            else if(now>=escapeUntil && y<floor-3 && edge<24 && p.velocity.X*dir>4 &&
                (!recent || dx*dir<0) && CanDescend(p,x,y,rising))
            {
                dropping=now+14;
                p.controlDown=true;
            }
            else if(!overhead && (vanish || (under && pressed || Threat(p)) && now>=escapeUntil) && Visible(p,x,y-7))
            {
                jumping=now+15;
                p.controlJump=true;
            }
        }
        p.controlLeft=dir<0;
        p.controlRight=dir>0;
        if(baitAt!=0 && now-baitAt<34 && hooked<baitAt)
        {
            if(p.Top.Y>baitY && boss!=null && boss.Bottom.Y>baitY+5 && boss.velocity.Y>0)
                Hook(p,boss);
            return;
        }
        if(overhead && p.grappling[0]<0) return;
        if(hooked!=0 && p.grappling[0]>=0)
        {
            var anchor=Main.projectile[p.grappling[0]].Center;
            if(Vector2.Distance(p.Center,anchor)<36 || now-hooked>=52) p.controlJump=p.releaseJump;
        }
        else if(!ground && p.velocity.Y>0 && p.releaseJump && p.AnyExtraJumpUsable() &&
                Threat(p) && Visible(p,x,y-7))
        {
            jumping=now+12;
            p.controlJump=true;
        }
        else if(!ground && jumping!=0 && now-jumping<8 && hooked<jumping && now>=escapeUntil && (under || returning))
            Hook(p,boss);
    }
    bool returning;
    int landing, width, lastWidth;
    uint measured, escapeUntil, baitAt;
    float baitY;

    static bool PlatformAbove(Player p,int x,int y)
    {
        for(int i=4;i<=20;i++)
            if(Visible(p,x,y-i) && IsGround(x,y-i) && Main.tileSolidTop[Main.tile[x,y-i].TileType])
                return true;
        return false;
    }

    bool CanDescend(Player p,int x,int y,bool allowFloor)
    {
        for(int depth=3;depth<=21;depth++)
        {
            if(!Footing(p,x,y+depth)) continue;
            if(y+depth>=floor-3 && !allowFloor) return false;
            // Estimate where a running drop ends, then check the whole arc.
            int ticks=(depth*16+125)/10;
            int end=x+(int)(p.velocity.X*ticks/16);
            return Footing(p,end,y+depth) && !Threat(p,drop:depth);
        }
        return false;
    }

    static bool Threat(Player p,float? vx=null,int drop=0)
    {
        var motion=new Vector2(vx??p.velocity.X,p.velocity.Y);
        int horizon=drop>0 ? (drop*16+125)/10+6 : 28;
        bool Crosses(Entity n,float gravity)
        {
            var d=n.Center-p.Center;
            if(drop==0 && (Math.Abs(d.X)>320 || Math.Abs(d.Y)>240)) return false;
            if(!InSight(p,n)) return false;
            for(int i=4;i<=horizon;i+=4)
            {
                var gap=d+(n.velocity-motion)*i;
                gap.Y+=gravity*i*i/2;
                if(drop>0)gap.Y-=Math.Min(drop*16,i<=25 ? .2f*i*i : 10*i-125);
                if(Math.Abs(gap.X)<n.width/2+36 && Math.Abs(gap.Y)<n.height/2+42)return true;
            }
            return false;
        }
        foreach(var n in Main.ActiveNPCs)
            if(!n.friendly && n.damage>0 && !n.hide && n.alpha<255 && Crosses(n,n.velocity.Y!=0 ? .3f:0))return true;
        foreach(var pr in Main.ActiveProjectiles)
            if(pr.hostile && pr.type==ProjectileID.SpikedSlimeSpike && pr.alpha<255 && Crosses(pr,.15f))return true;
        return false;
    }

    // Compare the closest approach along the path, including the first few frames of a dash.
    static float Clearance(Vector2 offset, Vector2 relative, int vertical=0)
    {
        float best=float.MaxValue;
        for(int tick=3;tick<=27;tick+=3)
        {
            var next=offset+relative*tick;
            if(vertical>0) next.Y-=tick<=25 ? .2f*tick*tick : 10*tick-125;
            if(vertical<0)
            {
                int fall=Math.Max(0,tick-15);
                next.Y+=4.6f*tick-.2f*fall*fall;
            }
            best=Math.Min(best,next.LengthSquared());
        }
        return MathF.Sqrt(best);
    }

    static bool Crowded(Player p,Vector2 anchor)
    {
        foreach(var n in Main.ActiveNPCs)
            if((n.type==NPCID.BlueSlime || n.type==NPCID.SlimeSpiked) && !n.hide && n.alpha<255 &&
                Math.Abs(n.Bottom.Y-anchor.Y)<34 && Math.Abs(n.Center.X-anchor.X)<64 && InSight(p,n))
                return true;
        return false;
    }

    // Compare visible hook points, including the diagonal away from a pursuer.
    bool Hook(Player p,NPC boss,bool overhead=false)
    {
        float range=p.miscEquips[4].type==ItemID.GrapplingHook?300f:0f;
        if(range<=0 || !p.releaseHook) return false;
        Vector2 aim=default;
        float best=float.MinValue;
        int away=boss==null ? 0 : Math.Sign(p.Center.X-boss.Center.X);
        bool chased=boss!=null && (boss.life*100<=boss.lifeMax*65 ||
            bossType==NPCID.EyeofCthulhu && boss.Center.Y<p.Center.Y && boss.velocity.Y<0) &&
            away==dir && boss.velocity.X*dir>0 &&
            Math.Abs(p.Center.Y-boss.Center.Y)<180 && Math.Abs(p.Center.X-boss.Center.X)<480;
        // A runner moves about eight tiles before the hook catches. Lead that motion.
        int reach=bossType==NPCID.KingSlime ? 10 : 6;
        int forward=bossType!=NPCID.EyeofCthulhu && (X(p)-origin)*dir<36 ? dir*reach : -dir;
        if(bossType==NPCID.SkeletronHead)forward=overhead?dir*2:dir*9;
        if(bossType==NPCID.KingSlime && away==-dir && Math.Abs(boss.Center.X-p.Center.X)<450)
            forward=away*3;
        // During a feint there are only a few ticks left before touching the lower lane.
        if(baitAt!=0 && Main.GameUpdateCount-baitAt<34 && Math.Abs(forward)>4)
            forward=Math.Sign(forward)*4;
        for(int i=3;i<=18;i++)
        {
            for(int k=0;k<=(away==0?0:1);k++)
            {
                int x=X(p)+(k==0 ? forward : away*(chased?11:7));
                int y=(int)(p.Center.Y/16)-i;
                var target=new Vector2(x*16+8,y*16+8);
                var pull=target-p.Center;
                if(pull.Length()>range-10 || Math.Abs(x-origin)>(bossType==NPCID.SkeletronHead?172:70) || !Visible(p,x,y) ||
                    !IsGround(x,y) || !Main.tileSolidTop[Main.tile[x,y].TileType]) continue;
                if(bossType==NPCID.SkeletronHead && !SkullHookClear(p,boss,pull))continue;
                if(bossType==NPCID.KingSlime && Crowded(p,target)) continue;
                if(bossType==NPCID.EaterofWorldsHead && !WormHookClear(pull)) continue;
                float score=0;
                if(boss!=null)
                {
                    float flight=pull.Length()/12;
                    var d=boss.Center-p.Center+(boss.velocity-p.velocity)*flight;
                    if(bossType==NPCID.KingSlime)
                    {
                        // No pull until the hook lands. Reject crossings on the way there.
                        var gap=boss.Center-p.Center;
                        var rel=boss.velocity-p.velocity;
                        float t=Math.Clamp(-Vector2.Dot(gap,rel)/Math.Max(1,rel.LengthSquared()),0,flight);
                        if((gap+rel*t).Length()<boss.width/2+50 ||
                            pull.X*gap.X>0 && Math.Abs(gap.X)<300 && Math.Abs(gap.Y)<190) continue;
                    }
                    score=Math.Min(210,Clearance(d,boss.velocity-Vector2.Normalize(pull)*11))+k*(chased?34:-18);
                }
                if(score>best){best=score; aim=target;}
            }
            if(best>float.MinValue) break;
        }
        if(best==float.MinValue) return false;
        hooked=Main.GameUpdateCount;
        p.controlUseItem=false;
        p.controlHook=true;
        Aim(aim);
        return true;
    }

    // Run out along the lower lane, climb at one end, drop through at the other.
    void Orbit(Player p,NPC boss)
    {
        uint now=Main.GameUpdateCount;
        int x=X(p), y=Feet(p);
        bool ground=p.velocity.Y==0 && Footing(p,x,y);
        bool Room(int dir)
        {
            for(int i=1;i<=9;i++) if(!Footing(p,x+dir*i,y)) return false;
            return true;
        }
        if(ground && dir==0 && bossType==NPCID.BrainofCthulhu && Room(-1))dir=-1;
        if(ground && dir==0) dir=Room(1) ? 1 : Room(-1) ? -1 : 0;
        if(dir==0) return;
        p.controlDown=now<dropping;
        p.controlJump=now<jumping;
        p.controlHook=false;
        Vector2 delta=boss==null ? default : boss.Center-p.Center;
        Vector2 relative=boss==null ? default : boss.velocity-p.velocity;
        // Remember the side it disappeared on, without following an off-screen NPC.
        if(boss!=null) belowUntil=delta.Y>90 ? now+70 : 0;
        if(boss!=null && boss.velocity.LengthSquared()>14*14) rushUntil=now+55;
        bool rush=now<rushUntil;
        // On a climb, start the bend while the hook still carries us up.
        bool crest=rush && bossType==NPCID.EyeofCthulhu && p.velocity.Y< -7 &&
            boss!=null && boss.velocity.Y>9 && delta.X*dir<0 && delta.Y> -110;
        if(turning!=0 && Math.Abs(y-turning)>=(p.miscEquips[4].IsAir ? 4 : crest ? 7 : 10))
        {
            var back=relative;
            back.X+=p.velocity.X+dir*5;
            // Let a diving boss pass behind us before reversing into its path.
            if(!ground && p.velocity.Y>0 && boss!=null && boss.velocity.Y>12 &&
               delta.Y<0 && delta.X*dir<0 && (x-origin)*dir<74 &&
               Clearance(delta,back)<125 && Clearance(delta,relative)>85)
            {

                p.controlLeft=dir<0;
                p.controlRight=dir>0;
                return;
            }
            if(boss==null || delta.X*dir>=0 || Clearance(delta,back)>(crest ? 115 : 155) || (x-origin)*dir>66)
            {
                dir=-dir;
                turning=0;
            }
            else if(ground && Room(dir)) turning=0;
        }
        if(bossType==NPCID.BrainofCthulhu && ground && turning==0 && sideX==dir &&
           span.X<250 && span.Y<155 && (x-origin)*dir>-53 && Room(-dir))
            dir=-dir;
        bool stride=turning==0 || rush && (x-origin)*dir<64;
        int step=now<backstep ? -dir:dir;
        p.controlLeft=stride && step<0;
        p.controlRight=stride && step>0;
        if(hooked!=0 && p.grappling[0]>=0)
        {
            var hook=Main.projectile[p.grappling[0]];
            if(Vector2.Distance(p.Center,hook.Center)<48 || now-hooked>=34)
                p.controlJump=p.releaseJump;
            return;
        }
        if(p.controlDown || p.controlJump) return;
        if(turning!=0 && jumping!=0 && now-jumping<9 && hooked<jumping && !ground)
        {
            Hook(p,boss);
            return;
        }
        if(!ground)
        {
            // A second diagonal can arrive before the first jump lands.
            // Brake across it instead of continuing to run along the dash.
            if(bossType==NPCID.EyeofCthulhu && boss!=null && now>=backstep &&
               boss.velocity.Y< -12 && boss.velocity.X*dir>8 && delta.Y>135 &&
               delta.X*dir<0 && Math.Abs(x-origin)<63 && Clearance(delta,relative)<78 &&
               p.releaseJump && p.AnyExtraJumpUsable() && Visible(p,x,y-7))
            {
                var cross=boss.velocity;
                cross.X+=dir*2;
                if(Clearance(delta,cross,-1)>125){
                    backstep=now+20;
                    p.controlLeft=dir>0;
                    p.controlRight=dir<0;
                    jumping=now+12;
                    p.controlJump=true;
                    return;
                }
            }
            // A closing shadow below the runner is a reason to delay the landing.
            if(bossType==NPCID.BrainofCthulhu && boss==null && p.velocity.Y>0 &&
                sideY>0 && span.X<205 && span.Y<180 && p.releaseJump &&
                p.AnyExtraJumpUsable() && Visible(p,x,y-7))
            {
                p.controlJump=true;
                jumping=now+11;
                return;
            }
            if(boss==null || turning!=0 || now-hooked<35) return;
            float coast=Clearance(delta,relative);
            if(coast>=112) return;
            var flat=relative;
            flat.Y=boss.velocity.Y;
            if(p.releaseJump && p.AnyExtraJumpUsable() && Clearance(delta,flat,-1)>coast+32)
            {
                p.controlJump=true;
                jumping=now+10;
            }
            else if(!rush && p.velocity.Y>0 && now-hooked>100 && y>floor-24 &&
                delta.Y>0 && coast<88) Hook(p,boss);
            return;
        }
        bool upper=y<floor-3 && Main.tileSolidTop[Main.tile[x,y+1].TileType];
        bool turn=turning!=0 || (x-origin)*dir>=(rush?59:42) || !Room(dir);
        // When the boss just went below the runway, don't meet it on the ground at the corner.
        bool climbInstead=false;
        if(turn && upper && now<belowUntil && y>floor-28 && !p.miscEquips[4].IsAir)
            for(int j=5;j<=20;j++)
                if(Visible(p,x,y-j) && IsGround(x,y-j) && Main.tileSolidTop[Main.tile[x,y-j].TileType])
                { climbInstead=true; break; }
        if(climbInstead) upper=false;
        if(bossType==NPCID.BrainofCthulhu && span.X<255 && span.X>118 && span.Y<56 &&
            Visible(p,x,y-7) && !turn)
        {
            p.controlJump=true;
            jumping=now+15;
            return;
        }
        if(boss!=null)
        {
            float run=Clearance(delta,relative);
            float change=Clearance(delta,relative,upper?1:-1);
            if(turn && !upper && delta.Y< -65 && Math.Abs(delta.X)<190 &&
               (x-origin)*dir<60 && Room(dir)) return;
            // During fast chains, keep running across steep dashes. A hop needn't start a U-turn.
            if(rush && !turn)
            {
                // After a drop we can still back out of a diagonal before accelerating into it.
                if(bossType==NPCID.EyeofCthulhu && Math.Abs(p.velocity.X)<3 && delta.Y< -120 &&
                   delta.X*dir>0 && boss.velocity.X*dir< -8 && boss.velocity.Y>8 &&
                   (x-origin)*dir> -60 && Room(-dir) && Visible(p,x,y-7))
                {
                    var forward=boss.velocity;
                    forward.X-=dir*3;
                    var back=boss.velocity;
                    back.X+=dir*2;
                    if(Clearance(delta,forward)<95 && Clearance(delta,back,-1)>95)
                    {
                        backstep=now+23;
                        jumping=now+15;
                        p.controlLeft=dir>0;
                        p.controlRight=dir<0;
                        p.controlJump=true;
                        return;
                    }
                }
                bool trailing=delta.X*dir<0 && boss.velocity.X*dir>9 && boss.velocity.Y>8;
                float hop=Clearance(delta,relative,-1);
                if(run<104 && hop>(trailing ? Math.Max(run+12,70) : Math.Max(run+35,100)) && Visible(p,x,y-7))
                {
                    p.controlJump=true;
                    jumping=now+13;
                }
                return;
            }
            if(run<180 && change>run+14 && change>=95) turn=true;
            if(turn && (x-origin)*dir<64 && Room(dir) && change<155 && change<Math.Max(95,run+8)) turn=false;
            // A jump from the upper lane can avoid an ascending dash better than dropping into it.
            if(upper && run<115 && Clearance(delta,relative,-1)>Math.Max(run,change)+18 && Visible(p,x,y-7))
            {
                p.controlJump=true;
                jumping=now+15;
                return;
            }
        }
        if(bossType==NPCID.BrainofCthulhu && boss==null && span.X<240 && span.Y>118 &&
           (x-origin)*dir<62 && Room(dir))return;
        if(!turn)return;
        if(upper)
        {
            for(int j=3;j<=22;j++)
                if(Footing(p,x-dir*4,y+j))
                {
                    p.controlDown=true;
                    dropping=now+16;
                    break;
                }
        }
        else if(Visible(p,x,y-7))
        {
            p.controlJump=true;
            jumping=now+15;
        }
        if(p.controlJump || p.controlDown) turning=y;
        else if(Room(-dir)) { dir=-dir; turning=0; }
        p.controlLeft=p.controlRight=false;
    }

}
