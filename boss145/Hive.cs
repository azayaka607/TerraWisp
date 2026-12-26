using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace BossLab;

public partial class Fighter
{
    readonly List<(Vector2 d,Vector2 v,float w,float h,float gravity)> hazards=new();

    // For a possible turn, include the time spent braking. Test the jump
    // against the boss as well as the smaller threats that prompted it.
    float RunGap(Player p,NPC boss,int way,int lift,float landing=-1,bool dash=false,bool slime=false)
    {
        bool bend=bossType==NPCID.SkeletronHead && skulls.Count>0;
        if(boss==null && hazards.Count==0 && !bend)return 999;
        float vx=way==0?p.velocity.X:p.velocity.X*way,x=0, gap=999;
        float vy=p.velocity.Y,y=0;
        for(int t=1;t<=32;t++)
        {
            if(bossType==NPCID.WallofFlesh)vx=MathHelper.Lerp(vx,drift.X,.18f);
            else if(dash && t==1)vx=14.5f;
            else if(dash || bossType==NPCID.SkeletronHead && p.eocDash>0 && way!=0 && vx>p.accRunSpeed)
                vx=Math.Max(p.accRunSpeed,(vx-.1f)*(vx>12 ? .985f : .94f));
            else if(way==0)vx-=Math.Sign(vx)*Math.Min(Math.Abs(vx),p.runSlowdown);
            else if(vx<0)vx+=p.runSlowdown+p.runAcceleration;
            else if(vx<p.maxRunSpeed)vx+=p.runAcceleration;
            else if(vx<p.accRunSpeed)vx+=.05f;
            x+=way==0?vx:vx*way;
            float fall=Math.Max(0,t-lift);
            if(lift>0)y=-4.6f*t+.2f*fall*(fall+1);
            else if(lift<0 || landing>=0)
            {
                if(landing<0 || Main.GameUpdateCount+t>jumping)vy=Math.Min(10,vy+.4f);
                y+=slime && t<=18 ? 2*vy : vy;
                if(landing>=0)y=Math.Min(landing,y);
            }
            var runner=new Vector2(x,y);
            if(bend)route[t-1]=runner;
            if(boss!=null){
                var d=boss.Center-p.Center+boss.velocity*t-runner;
                gap=Math.Min(gap,Math.Max(Math.Abs(d.X)-boss.width/2-10,Math.Abs(d.Y)-boss.height/2-21));
            }
            foreach(var shot in hazards){
                var d=shot.d+shot.v*t-runner;
                d.Y+=shot.gravity*t*(t+1);
                gap=Math.Min(gap,Math.Max(Math.Abs(d.X)-shot.w,Math.Abs(d.Y)-shot.h));
            }
        }
        return bend?Math.Min(gap,SkullClearance()):gap;
    }

    void Hive(Player p,NPC queen,NPC incoming)
    {
        uint now=Main.GameUpdateCount;
        int x=X(p),y=Feet(p);
        bool ground=p.velocity.Y==0 && Footing(p,x,y);
        p.controlJump=now<jumping;
        p.controlDown=now<dropping;
        p.controlHook=p.controlUp=false;
        if(dir==0)dir=1;
        if(p.grappling[0]>=0)
        {
            // Hold the direction through the pull to avoid a second tap on release.
            p.controlLeft=dir<0;
            p.controlRight=dir>0;
            var hook=Main.projectile[p.grappling[0]];
            if(Vector2.Distance(p.Center,hook.Center)<48 || now-hooked>34)
                p.controlJump=p.releaseJump;
            return;
        }
        // She first tracks the player's height, then commits to a straight pass.
        // Let her line up before spending a jump or dropping a platform.
        bool rush=false,drop=false;
        if(queen!=null && Math.Abs(queen.velocity.X)>15 && Math.Abs(queen.velocity.Y)<4)
        {
            var d=queen.Center-p.Center;
            float t=d.X/(p.velocity.X-queen.velocity.X);
            float height=d.Y+queen.velocity.Y*t;
            rush=t>0 && t<29 && Math.Abs(height)<100;
            // Falling takes longer than jumping. Save it for a long approach.
            drop=rush && (t>=19 && height<14 || t>=13 && height< -28);
            if(Math.Abs(d.Y)<130)rushUntil=now+48;
        }
        // Score a whole volley before moving. A jump that clears the first
        // stinger can put our head in the next one's path.
        hazards.Clear();
        foreach(var pr in Main.ActiveProjectiles)
            if(pr.hostile && pr.type==ProjectileID.QueenBeeStinger && pr.alpha<255 && InSight(p,pr))
                hazards.Add((pr.Center-p.Center,pr.velocity,15,26,.05f));

        int edge=(x-origin)*dir;
        bool turn=edge>=43 && !rush && now>=backstep;
        if(!ground && !p.wet && !rush && hazards.Count>0)
        {
            // Recheck after takeoff. The next stinger often aims at the
            // landing, and a mid-drop turn can cross an older diagonal.
            float landing=320;
            for(int row=y+1;row<=y+18;row++)
                if(Footing(p,x,row)){landing=(row+1)*16-p.Bottom.Y;break;}
            float coast=RunGap(p,queen,dir,0,landing);
            float back=RunGap(p,queen,-dir,0,landing);
            // Once outside the double-tap window, a new projectile can
            // interrupt an otherwise committed turn.
            bool evade=edge> -54 && now+16>=backstep && coast<9 && back>Math.Max(15,coast+22);
            turn=turn && back>16 || evade;
            float best=turn?back:coast;
            if(best<10 && !p.controlJump && p.velocity.Y> -2 && p.releaseJump && p.AnyExtraJumpUsable())
            {
                float up=RunGap(p,queen,turn?-dir:dir,13);
                if(up>Math.Max(8,best+10))
                {
                    p.controlDown=false;
                    dropping=0;
                    jumping=now+13;
                    p.controlJump=true;
                }
            }
        }
        if(ground && !rush && now>=backstep)
        {
            float ahead=RunGap(p,queen,dir,0);
            float back=RunGap(p,queen,-dir,0);
            turn=edge>=43 && back>42 || edge> -46 && ahead<25 && back>ahead+45;
        }
        // Don't tail a queen slowing down to line up the next pass.
        if(!rush && queen!=null && now<rushUntil && edge> -45 && now>=backstep)
        {
            var d=queen.Center-p.Center;
            if(d.X*dir>90 && d.X*dir<420 && Math.Abs(queen.velocity.X)<9 && Math.Abs(d.Y)<260)
                turn=true;
        }
        // In the fastest chain she brakes roughly 300 px past the player.
        // Start opening the gap at the crossing, before the next line-up.
        if(queen!=null && queen.velocity.X*dir>22.5f && edge> -46)
        {
            var d=queen.Center-p.Center;
            if(d.X*dir>0 && d.X*dir<145 && Math.Abs(d.Y)<190)turn=true;
        }
        if(edge>62 || turn)
        {
            dir=-dir;
            backstep=now+32;
        }
        p.controlLeft=dir<0;
        p.controlRight=dir>0;
        if(p.wet)
        {
            // A shallow pool disables normal footing checks. Pull towards a
            // visible platform, or jump out if there is no usable anchor.
            dropping=0;
            p.controlDown=false;
            if(now-hooked>42 && Hook(p,queen)){p.controlJump=false;return;}
            if(p.velocity.Y==0 && p.releaseJump)jumping=now+13;
            p.controlJump=now<jumping;
            return;
        }
        if(p.controlDown || p.controlJump)return;

        bool danger=incoming!=null && incoming!=queen;
        if(!rush && queen!=null)
        {
            var d=queen.Center-p.Center;
            var v=queen.velocity-p.velocity;
            float t=Math.Clamp(-Vector2.Dot(d,v)/Math.Max(1,v.LengthSquared()),0,20);
            if((d+v*t).LengthSquared()<76*76 && d.Y>0)danger=true;
        }
        // A bee below us is not a reason to jump into the queen or a stinger.
        if(!ground && !rush && danger && RunGap(p,queen,dir,13)<12)danger=false;
        if(ground && !rush)
        {
            float run=RunGap(p,queen,dir,0);
            float up=RunGap(p,queen,dir,13);
            if(up<10)danger=false;
            if(run<12)
            {
                float down=y<=floor ? RunGap(p,queen,dir,-1) : -999;
                drop=up<10 && down>Math.Max(up,run)+6;
                danger=!drop && up>run+5;
            }
        }
        if(drop && ground && y<=floor && Main.tileSolidTop[Main.tile[x,y+1].TileType])
        {
            // The same dash is still in view after the first 12 ticks.
            // Finish falling past its hitbox before allowing a second jump.
            dropping=now+32;
            p.controlDown=true;
        }
        else if((rush || danger) && p.releaseJump &&
                (ground || !drop && p.velocity.Y>(rush?-2:1) && p.AnyExtraJumpUsable()))
        {
            jumping=now+13;
            p.controlJump=true;
        }
        else if(y>floor+4 && now-hooked>48 && (ground && !rush || p.velocity.Y<0 && now-jumping<10))
            Hook(p,queen);
    }
}
