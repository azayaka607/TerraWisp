using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace BossLab;

public partial class Fighter
{
    // Only counter a closing body that our current jump or fall won't clear.
    // Terraria owns the dash, collision, bounce, immunity and cooldown.
    static bool TryBash(Player p,NPC threat,NPC head)
    {
        if(threat==null || threat.type is not (NPCID.QueenBee or NPCID.SkeletronHand)
           || p.armor[5].type!=ItemID.EoCShield || p.immune || p.dashDelay!=0 || !p.releaseDash
           || p.eocDash>0 || p.controlHook || p.grappling[0]>=0 || p.wet)return false;
        var d=threat.Center-p.Center;
        int side=Math.Sign(d.X);
        float speed=-threat.velocity.X*side;
        float closing=speed+p.velocity.X*side;
        if(speed<2 || closing<4)return false;
        float gap=Math.Abs(d.X)-threat.width/2-10;
        float t=gap/closing, contact=gap/(14.5f+speed);
        if(t<1 || t>12 || contact>11)return false;
        float vy=p.controlJump && p.velocity.Y>=0 ? -5 : p.velocity.Y;
        float h=threat.height/2+21;
        float dy=threat.velocity.Y-vy;
        if(Math.Abs(d.Y+dy*t)>h || Math.Abs(d.Y+dy*contact)>h-3)return false;

        if(threat.type==NPCID.SkeletronHand)
        {
            // Slow hands keep tracking through the bounce. Only parry a sweep.
            if(speed<13)return false;
            // After a hit the shield bounces backwards. A slow, tracking head
            // can follow through that bounce, even if the hand misses us.
            float after=contact+12;
            if(head!=null && (head.Center-p.Center+head.velocity*after).Length()<175)return false;
            foreach(var n in Main.ActiveNPCs)
                if(n!=threat && n.type==NPCID.SkeletronHand && !n.hide && n.alpha<255 && InSight(p,n)
                   && (n.Center-p.Center+n.velocity*after).Length()<120)return false;
        }

        p.controlLeft=side<0;
        p.controlRight=side>0;
        p.ChangeDir(side);
        p.controlDash=true;
        return true;
    }

    internal bool MidRange;
    bool firing,waiting;
    readonly Vector2[] route=new Vector2[32];
    readonly Dictionary<int,(uint first,uint last)> skullTracks=new();
    readonly List<(Vector2 d,Vector2 v,int age)> skulls=new();

    // Time since first sight is an estimate. Don't read the projectile's AI
    // timer or assume we know its position before it enters the screen.
    float SkullClearance()
    {
        float gap=999;
        foreach(var shot in skulls)
        {
            var d=shot.d;
            var v=shot.v;
            int age=shot.age;
            foreach(var runner in route)
            {
                float speed=v.Length();
                if(++age>30 && age<110)
                {
                    var aim=(runner-d).SafeNormalize(Vector2.Zero);
                    v=(24*v+aim*speed).SafeNormalize(Vector2.Zero)*speed;
                }
                if(speed<18)v*=1.02f;
                d+=v;
                var miss=d-runner;
                gap=Math.Min(gap,Math.Max(Math.Abs(miss.X)-23,Math.Abs(miss.Y)-34));
            }
        }
        return gap;
    }

    // Check the wait for the hook to latch as well as the pull. A side
    // escape needs enough clearance from the moving head and visible skulls.
    bool SkullHookClear(Player p,NPC head,Vector2 pull)
    {
        int flight=(int)Math.Ceiling(pull.Length()/11);
        Vector2 runner=Vector2.Zero;
        float vy=p.velocity.Y;
        for(int t=1;t<=route.Length;t++)
        {
            if(t<=flight)
            {
                if(Main.GameUpdateCount+t>jumping)vy=Math.Min(10,vy+.4f);
                runner+=new Vector2(p.velocity.X,vy);
            }
            else
            {
                var line=pull-runner;
                runner+=line.SafeNormalize(Vector2.Zero)*Math.Min(11,line.Length());
            }
            var gap=head.Center-p.Center+head.velocity*t-runner;
            if(Math.Abs(gap.X)<66 && Math.Abs(gap.Y)<88)return false;
            route[t-1]=runner;
        }
        return SkullClearance()>9;
    }

    void Bones(Player p,NPC head)
    {
        uint now=Main.GameUpdateCount;
        int x=X(p),y=Feet(p);
        bool ground=p.velocity.Y==0 && Footing(p,x,y);
        p.controlUp=p.controlHook=false;
        p.controlJump=now<jumping;
        p.controlDown=now<dropping;
        if(dir==0)dir=1;

        if(p.grappling[0]>=0)
        {
            var anchor=Main.projectile[p.grappling[0]].Center;
            p.controlJump=p.releaseJump && ((anchor-p.Center).Length()<46 || now-hooked>38);
            p.controlLeft=dir<0;
            p.controlRight=dir>0;
            return;
        }
        if(Saddle(p,now,head))
        {
            p.controlJump=p.controlDown=false;
            p.controlLeft=dir<0;
            p.controlRight=dir>0;
            return;
        }
        hazards.Clear();
        skulls.Clear();
        bool slam=false;
        foreach(var n in Main.ActiveNPCs)
            if(n.type==NPCID.SkeletronHand && !n.hide && n.alpha<255 && InSight(p,n))
            {
                var d=n.Center-p.Center;
                // A downward slap brakes as soon as it passes our height.
                // Don't turn into the spot where the hand is about to stop.
                if(n.velocity.Y>13 && d.Y<0 && d.X*dir<0 && Math.Abs(d.X)<340)slam=true;
                hazards.Add((d,n.velocity,n.width/2+10,n.height/2+21,0));
            }
        foreach(var pr in Main.ActiveProjectiles)
            if(pr.hostile && pr.type==ProjectileID.Skull && pr.alpha<255 && InSight(p,pr))
            {
                if(!skullTracks.TryGetValue(pr.whoAmI,out var track) || now-track.last>4)
                    track=(now,now);
                skullTracks[pr.whoAmI]=(track.first,now);
                int age=(int)(now-track.first);
                if(pr.velocity.Length()>17 && age<30)age=30;
                skulls.Add((pr.Center-p.Center,pr.velocity,age));
            }

        if(skulls.Count>0)firing=true;
        // Don't spend the length of the runway before the spin. During the
        // last part of the hover, face into the longer half of the arena.
        uint phase=(now-fightAt)%1200;
        int edge=(x-origin)*dir;
        bool chase=phase>=790;
        bool platform=ground && Main.tileSolidTop[Main.tile[x,y+1].TileType];
        float landing=ground?-1:360;
        if(!ground && (skulls.Count>0 || firing))
            for(int row=y+1;row<=y+20;row++)
                if(Footing(p,x,row)){landing=(row+1)*16-p.Bottom.Y;break;}
        if(firing && !ground && head!=null && hazards.Count==0 && now-hooked>55 && p.velocity.Y<3)
        {
            var d=head.Center-p.Center;
            var crossing=d.X+(head.velocity.X-p.velocity.X)*24;
            bool cross=d.Y>70 && d.Y<200 && Math.Abs(d.X)<300 && Math.Abs(crossing)<132;
            // At the top of the last jump a long diagonal may latch too
            // late. Use a short pull for a volley that blocks both ways.
            bool trapped=skulls.Count>0 && !p.AnyExtraJumpUsable() &&
                RunGap(p,head,dir,0,landing)<10 && RunGap(p,head,-dir,0,landing)<14;
            if((cross || trapped) && Hook(p,head,overhead:trapped))
            {
                dropping=0;
                p.controlDown=false;
                p.controlLeft=dir<0;
                p.controlRight=dir>0;
                return;
            }
        }
        // A dash can cut across a volley, or open space in the other
        // direction. Don't dash into the head or off the runway.
        if(firing && head!=null && hazards.Count==0 && now-hooked>23 && p.eocDash<=0)
        {
            float runGap=RunGap(p,head,dir,0,landing);
            if(runGap<20 && !ground && p.velocity.Y>=1 && landing>55 && now-rideAt>35 &&
               p.miscEquips[3].type==ItemID.SlimySaddle && p.releaseMount &&
               RunGap(p,head,dir,0,landing,slime:true)>Math.Max(16,runGap+12))
            {
                p.QuickMount();
                if(p.mount.Active)
                {
                    rideAt=now;
                    jumping=dropping=0;
                    p.controlJump=p.controlDown=false;
                    p.controlLeft=dir<0;
                    p.controlRight=dir>0;
                    return;
                }
            }
            if(runGap<16 && p.armor[5].type==ItemID.EoCShield && p.releaseDash && p.dashDelay==0)
            {
                float forward=edge<146?RunGap(p,head,dir,0,landing,dash:true):-999;
                float reverse=edge> -146?RunGap(p,head,-dir,0,landing,dash:true):-999;
                if(Math.Max(forward,reverse)>Math.Max(20,runGap+15))
                {
                    if(reverse>forward)dir=-dir;
                    backstep=now+30;
                    p.controlLeft=dir<0;
                    p.controlRight=dir>0;
                    p.controlDash=true;
                    return;
                }
            }
        }
        if(!chase || skulls.Count>0)
        {
            // When a spin ends, the head still travels along our lane before
            // it rises. Give it room to climb before turning back underneath.
            bool low=phase<105 && head!=null && (head.Center.X-p.Center.X)*dir<0 &&
                Math.Abs(head.Center.Y-p.Center.Y)<120 && edge<150;
            bool corner=!chase && !slam && !low && now>=backstep && (edge>=110 || phase>=540 && edge>58);
            if(!chase && phase>=670 && edge>6 && now>=backstep && hazards.Count==0 && head!=null &&
               (head.Center-p.Center).Length()>310)corner=true;
            float ahead=RunGap(p,head,dir,0,landing),back=RunGap(p,head,-dir,0,landing);
            bool dodge=skulls.Count>0 && edge> -145 && now+48>=backstep && ahead<12 && back>Math.Max(19,ahead+26);
            bool avoid=ground && !chase && now>=backstep && edge> -95 && ahead<12 && back>ahead+55 && phase<590;
            bool landingOnSide=false;
            if(firing && !ground && head!=null && p.velocity.Y>=0)
            {
                var d=head.Center-p.Center;
                landingOnSide=d.Y>70 && d.Y<180 && d.X*dir>10 && d.X*dir<85 &&
                    head.velocity.X*dir>4 && edge> -145 && back>25;
            }
            if(landingOnSide || !low && (dodge || !slam && (corner && back>35 || avoid)))
            {
                dir=-dir;
                backstep=now+70;
            }
        }
        // If we run out of track mid-spin, start the climb while we
        // still have a few hundred pixels for the hook to catch.
        if(firing && chase && phase<=1130 && edge>=157 && ground && head!=null &&
           hazards.Count==0 && skulls.Count==0 && now-hooked>55 &&
           (p.Center.X-head.Center.X)*dir>285 && Hook(p,head,overhead:true))
        {
            dir=-dir;
            p.controlLeft=dir<0;
            p.controlRight=dir>0;
            return;
        }
        // Near the end of a spin, leave room for the first skull rather
        // than crossing directly over its spawn as the head stops.
        if(firing && phase>1130 && edge>=152 && ground && head!=null &&
           (p.Center.X-head.Center.X)*dir>265 && skulls.Count==0)
        {
            p.controlLeft=p.controlRight=false;
            return;
        }
        if((x-origin)*dir>163)dir=-dir;
        // Let the head catch up without steering towards it. Release sooner
        // if a skull would intercept us while slowing down.
        bool brake=false;
        if(MidRange && firing && !chase && phase<740 && hazards.Count==0 && (head!=null || seen!=0 && now-seen<80))
        {
            var offset=(head!=null?head.Center:last+drift*Math.Min(18u,now-seen))-p.Center;
            var v=head!=null?head.velocity:drift;
            float behind=-offset.X*dir;
            float soon=behind+(p.velocity.X-v.X)*dir*14;
            waiting=behind>0 && (waiting?behind>215 && soon>130:behind>315 || soon>355);
            brake=waiting && RunGap(p,head,0,0,landing)>20;
        }
        else waiting=false;
        p.controlLeft=!brake && dir<0;
        p.controlRight=!brake && dir>0;
        if(brake || p.controlDown || p.controlJump || !p.releaseJump)return;
        if(!ground && (!p.AnyExtraJumpUsable() || p.velocity.Y< -1))return;
        float run=RunGap(p,head,dir,0,landing);
        if(run>(skulls.Count>0?14:23))return;
        float up=RunGap(p,head,dir,14);
        float down=platform ? RunGap(p,head,dir,-1) : -999;
        if(down>Math.Max(run,up)+5)
        {
            dropping=now+31;
            p.controlDown=true;
        }
        else if(up>run+5)
        {
            jumping=now+14;
            p.controlJump=true;
        }
    }
}
