using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace BossLab;

public partial class Fighter
{
    // Only remember health bars seen on screen. A closed eye can heal.
    readonly NPC[] eyes=new NPC[3];
    readonly int[] bars=new int[3];
    int firstHand;
    uint moonStart;
    int approach;
    uint hopUntil;
    bool releaseEyes,heartOpen,foreheadGone,turnOver,gliding,trim,waitBall;
    bool accelerating;
    uint bodySeen;
    float bodyX;
    internal int MoonMove;
    internal bool CycleEyes,SprintMoon;
    uint nextEye;
    readonly bool[] broken=new bool[3];

    void ResetMoon()
    {
        Array.Clear(eyes);
        Array.Clear(broken);
        nextEye=0;
        Array.Fill(bars,int.MaxValue);
        firstHand=-1;
        moonStart=hopUntil=0;
        approach=MoonMove=0;
        releaseEyes=heartOpen=foreheadGone=turnOver=gliding=trim=waitBall=false;
        accelerating=false;
        bodySeen=0;
    }

    NPC MoonTarget(Player p,NPC core)
    {
        if(core!=null){heartOpen=true;trim=false;return core;}
        const int reserve=1450;
        int open=0;
        bool low=true;
        for(int i=0;i<3;i++)
        {
            var eye=eyes[i];
            if(eye!=null && eye.dontTakeDamage && eye.life==eye.lifeMax && !broken[i] &&
               (bars[i]<20000 || SprintMoon && i==0 && bars[i]<eye.lifeMax))
            {
                // A depleted socket stops showing its damaged health bar.
                broken[i]=true;
                if(i==0)foreheadGone=true;
                if(CycleEyes)nextEye=Main.GameUpdateCount+1199;
            }
            if(broken[i])continue;
            if(eye!=null && !eye.dontTakeDamage)
            {
                bars[i]=eye.life;
                if(!SprintMoon && eye.life<10000 && p.inventory[7].type==ItemID.ArcSurge)trim=true;
                open++;
            }
            if(bars[i]>reserve)low=false;
        }
        if(low && open==3)releaseEyes=true;
        bool wait=CycleEyes && Main.GameUpdateCount<nextEye;
        NPC best=null;
        float score=-1;
        for(int i=0;i<3;i++)
        {
            var eye=eyes[i];
            if(eye==null || eye.dontTakeDamage || broken[i] || !SprintMoon && (!releaseEyes || wait) && eye.life<=reserve)continue;
            // The forehead has longer closed periods. Leave it for last only
            // when its bar is already low and the hands still need work.
            float urgency=eye.life*(i==0?2.2f:1f);
            if(!SprintMoon && releaseEyes && !wait)urgency=i==0?3:2f-eye.life/(float)eye.lifeMax;
            if(urgency>score){best=eye;score=urgency;}
        }
        return best;
    }

    // Aim down the pursuit lane. Once the heart leaves the screen we only
    // know its last side and the height of the platform we are running on.
    Vector2? MoonGuess(Player p)
    {
        uint age=Main.GameUpdateCount-seen;
        if(seen==0 || age>(heartOpen?2400:1200))return null;
        var ray=last+drift*Math.Min(age,32)-p.Center;
        if(age>32 && bodySeen!=0 && (bodyX-p.Center.X)*Lane<0)
        {
            var dy=heartOpen?60:foreheadGone?0:-250;
            ray=new Vector2(-Lane*1200,(floor+1)*16+dy-p.Center.Y);
        }
        float scale=Math.Max(Math.Abs(ray.X)/(View.Width/2-15),Math.Abs(ray.Y)/(View.Height/2-15));
        return p.Center+ray/Math.Max(scale,1);
    }

    // Count from the first visible appearance. The forehead beam starts
    // about 1,000 ticks later and repeats every 20 seconds.
    void MoonFlight(Player p,NPC core)
    {
        MoonMove=0;
        if(moonStart==0)return;
        uint phase=(Main.GameUpdateCount-moonStart)%1200;
        if((core??eyes[0]) is NPC body)
        {
            bodyX=body.Center.X;
            bodySeen=Main.GameUpdateCount;
        }
        if(!heartOpen)
        {
            // A bolt launched across the platform can reach us in six ticks.
            // Start the hop just before that hand fires, only if level with it.
            if((phase==578 || phase==788) && p.velocity.Y==0)
                for(int i=1;i<=2;i++)
                    if(eyes[i] is NPC hand && !hand.dontTakeDamage &&
                       Math.Abs(hand.Center.X-p.Center.X)<420 && Math.Abs(hand.Center.Y-p.Center.Y)<75)
                        hopUntil=Main.GameUpdateCount+17;
            if(Main.GameUpdateCount<hopUntil)
            {
                p.controlJump=true;
                p.controlDown=false;
                MoonMove=6;
                return;
            }
        }
        if(!foreheadGone && !heartOpen && phase>=(SprintMoon?850:880) && phase<(waitBall?1151:1130))
        {
            // A sphere rising just ahead brakes in the path of the first
            // climb. Let it clear the takeoff lane first.
            if(phase<930)waitBall=false;
            if(phase>=930 && phase<960)
                foreach(var ball in Main.ActiveProjectiles)
                {
                    if(ball.type!=ProjectileID.PhantasmalSphere || ball.alpha>=255 || !InSight(p,ball))continue;
                    var d=ball.Center-p.Center;
                    if(d.X*approach is >300 and <540 && Math.Abs(d.Y)<165 && ball.velocity.Y< -7)waitBall=true;
                }
            if(phase<(SprintMoon?920:waitBall?981:960) || SprintMoon && phase<980 && p.wingTime<90)
            {
                gliding=turnOver=false;
                accelerating=false;
                // Settle on a platform before committing the whole ascent.
                approach=Math.Abs(p.velocity.X)>2?Math.Sign(p.velocity.X):Lane;
                p.controlJump=p.controlDown=p.controlDash=false;
                MoonMove=1;
                return;
            }
            if(approach==0)approach=Lane;
            // Trace the outside of the eye. Delay the turn until we are
            // level with it, then level out only after clearing its top.
            var head=eyes[0];
            float above=head==null?float.NegativeInfinity:head.Center.Y-p.Center.Y;
            if(phase>=(SprintMoon?995:1030) && (above> -15 || phase>=1081 || SprintMoon && head==null && phase>=1000))turnOver=true;
            // On a wide approach the head is still climbing when we turn.
            // Keep rising through the crossing instead of flattening the arc.
            if(turnOver && (SprintMoon?phase>=1095:above>155 || phase>=1114))gliding=true;
            if(SprintMoon)p.controlDash=false;
            dir=Lane=turnOver?-approach:approach;
            p.controlRight=dir>0;
            p.controlLeft=dir<0;
            p.controlJump=p.wingTime>0 || p.velocity.Y==0;
            p.controlDown=gliding;
            MoonMove=gliding?4:turnOver?3:2;
            return;
        }
        if(p.GetEffectiveArmor(3).type!=ItemID.BetsyWings || p.wingTime<=30 || dir!=Lane)return;
        if(SprintMoon)
        {
            // Accelerate out of a turn while the Moon Lord is still near.
            // Leave time to land and recharge before the next climb.
            // With the forehead nearly gone, coast a little earlier. Bring
            // the heart back into view before deciding to cross the beam.
            if(!foreheadGone && !heartOpen && phase>=(bars[0]<30000?570:740)){accelerating=false;return;}
            // Estimate the chase after the entire body leaves the screen.
            if(bodySeen==0 || Main.GameUpdateCount-bodySeen>1800)return;
            float gap=(p.Center.X-bodyX)*Lane-7.8f*(Main.GameUpdateCount-bodySeen);
            // Free eyes sweep on staggered beats. Bank speed before the
            // sweep, then coast between beats rather than outrun the boss.
            uint beat=phase%400;
            bool sweep=heartOpen && beat>=96 && beat<275;
            float coast=heartOpen?(sweep?1660:1330):1260;
            if(gap<coast-(sweep?90:210))accelerating=true;
            if(gap>=coast)accelerating=false;
            if(!accelerating || p.controlDash || p.controlDown || gap< -150)return;
            // Kick off with the shield and carry that speed with the wings.
            if(gap<440 && p.velocity.X*Lane is >2 and <8 && p.dashDelay==0 &&
               p.releaseDash && p.eocDash==0 && p.GetEffectiveArmor(5).type==ItemID.EoCShield)
            {
                p.controlDash=true;
                MoonMove=7;
                return;
            }
            if(p.velocity.Y==0 && p.velocity.X*Lane>5)
            {
                // A held jump carried through landing won't start another jump.
                p.controlJump=p.releaseJump || !IsGround(X(p),Feet(p)+1);
                return;
            }
            if(p.velocity.Y==0 || Math.Abs(p.velocity.Y)>5.3f)return;
        }
        else if(!heartOpen || p.velocity.Y==0 || Math.Abs(p.velocity.Y)>=3 || phase%120>=38)return;
        p.controlJump=p.controlDown=true;
        MoonMove=5;
    }
}
