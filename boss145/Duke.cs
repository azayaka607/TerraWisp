using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace BossLab;

public partial class Fighter
{
    // Anchor the rhythm to a visible launch. When a dash begins off screen,
    // keep the estimated beat until a visible acceleration can correct it.
    struct DukeRhythm
    {
        public int phase, pass, start, next, side;
        public Vector2 at,speed;
        public int observed, lane, clearUntil, spin;
        public bool vortex;
        public int Run=>phase==3?25:phase==2?27:28;
        public int Group=>phase==3?6:phase==2?3:5;
        public float Pace=>phase==3?27:phase==2?21:17;
        void Count(int tick)
        {
            start=tick;
            if(pass==Group)vortex=!vortex;
            pass=pass%Group+1;
            // Five charges, bubbles, five, tornado. Three per group in P2.
            // In P3 the teleports separate packets of one, two and three.
            int wait=phase==3?(pass is 1 or 3 or 6?90:30):
                pass!=Group?(phase==1?30:40):40+(vortex?90:phase==1?80:120)+(phase==1?30:40);
            next=start+Run+wait;
        }
        public void Watch(NPC fish,Player p,int now)
        {
            // If the whole charge went unseen, advance the beat once, without
            // assuming any new position. A visible launch always resyncs it.
            if(observed!=0 && now==next+Run && observed<=next)Count(next);
            if(fish==null)return;
            float v=fish.velocity.Length();
            if(observed==0)
            {
                phase=1;
                next=now+84; // appearance followed by the first approach
                start=now-100;
            }
            if(pass==0 && observed+1==now && speed.Y==-2 && fish.velocity.Y!=speed.Y)next=now+29;
            int form=Math.Abs(v-17)<.01f?1:Math.Abs(v-21)<.01f?2:Math.Abs(v-27)<.01f?3:0;
            // The two circular sweeps move at 20, distinct from a 21-speed
            // charge. They identify the third pass even after a missed start.
            if(phase==2 && Math.Abs(v-20)<.01f)
            {
                if(spin==0)spin=-fish.direction;
                if(observed+1==now && Math.Abs(speed.Length()-20)<.01f)
                    spin=Math.Sign(speed.X*fish.velocity.Y-speed.Y*fish.velocity.X);
                if(now-start>=66 && now-start<188)
                {
                    pass=3;vortex=false;next=start+227;
                }
            }
            else spin=0;
            if(form>=phase && (form!=phase || now-start>35))
            {
                if(form!=phase){phase=form;pass=0;vortex=false;next=now;}
                Count(observed+1!=now && now>=next && now-next<Run?next:now);
            }
            if(now-start<=Run || side==0)side=fish.Center.X>=p.Center.X?1:-1;
            observed=now;at=fish.Center;speed=fish.velocity;
        }
    }
    DukeRhythm duke;
    internal string DukePlan=>$"{duke.phase} {duke.pass} {duke.next-(int)Main.GameUpdateCount}";

    static float SteerFish(float current,float wanted,float change)
    {
        current+=Math.Sign(wanted-current)*change;
        if(current*wanted<0)current+=Math.Sign(wanted)*change;
        return current;
    }

    // Shared by flying routes and the stationary Stormbow intercept.
    void StepDuke(int t,int wind,int run,Vector2 pos,ref Vector2 body,ref Vector2 vel,ref int side,ref int spin)
    {
        const float turn=MathHelper.TwoPi/60;
        bool second=duke.phase==2,third=duke.phase==3;
        // Each possible route gives him a different launch point and angle.
        if(t==wind)vel=(pos-body).SafeNormalize(Vector2.UnitY)*duke.Pace;
        // Each spiral lasts two full turns. The bubbles appear
        // in front of his mouth, so stay outside the sweep.
        else if(spin!=0 && wind-t>=40)vel=vel.RotatedBy(turn*spin);
        else if(second && !duke.vortex && duke.pass==3 && t==run+40)
        {
            spin=body.X>pos.X?1:-1;
            vel=(pos-body).SafeNormalize(Vector2.UnitY)*20;
        }
        else if(t>run && t<wind && (wind-t<=40 || second && t<run+40))
        {
            if(t==run+1)side=body.X>pos.X?1:-1;
            var goal=pos+new Vector2(side*(duke.phase==3?360:300),-200);
            bool fast=second && (duke.pass<3 || wind-t<=40);
            var wanted=(goal-body-vel).SafeNormalize(Vector2.Zero)*(third?12:fast?10:8.5f);
            float a=third?.7f:fast?.6f:.55f;
            vel=new Vector2(SteerFish(vel.X,wanted.X,a),SteerFish(vel.Y,wanted.Y,a));
        }
        else if(t>run && wind-t>40)vel*=.92f;
        body+=vel;
    }

    void Surf(Player p,NPC fish,Projectile bolt)
    {
        int now=(int)Main.GameUpdateCount;
        duke.Watch(fish,p,now);
        int x=X(p),y=Feet(p);
        float height=(floor+1)*16-p.Bottom.Y, center=p.Center.X-origin*16;
        bool ground=p.velocity.Y==0 && IsGround(x,y+1);
        float land=height, platform=float.PositiveInfinity;
        for(int j=0;j<=21;j++)
            if(Visible(p,x,y+j) && IsGround(x,y+j+1) && (y+j+1)*16>=p.Bottom.Y)
            { land=(y+j+1)*16-p.Bottom.Y;break; }
        // The large tracking bubble is harmless. Its vortex starts just above
        // the platform underneath it, even if we are falling through that row.
        if(bolt!=null)
            for(int j=-21;j<=21;j++)
                if(Visible(p,x,y+j) && IsGround(x,y+j) && Math.Abs((y+j)*16-p.Center.Y)<Math.Abs(platform))
                    platform=(y+j)*16-p.Center.Y;

        int age=now-duke.observed, wind=duke.next-now, run=duke.start+duke.Run-now;
        bool tracking=duke.observed!=0 && age<24;
        Vector2 offset=duke.at-p.Center,velocity=duke.speed;
        const float turn=MathHelper.TwoPi/60;
        for(int t=0;tracking && t<age;t++)
        {
            if(duke.spin!=0)velocity=velocity.RotatedBy(turn*duke.spin);
            offset+=velocity;
        }
        if(Lane==0)Lane=-1;
        // Run the long side during the bubble spiral. The following tracking
        // bubble plants the vortex on the first platform below us.
        bool second=duke.phase==2;
        bool third=duke.phase==3;
        if(second && duke.lane==0 && duke.pass==3 && !duke.vortex)
            duke.lane=Math.Abs(center)>660?-Math.Sign(center):Lane;
        bool bait=second && (bolt!=null || duke.vortex && duke.pass==3);
        if(bolt!=null && now>=duke.clearUntil)
        {
            if(duke.lane==0)duke.lane=Lane;
            if(now-duke.start is >=122 and <197)
            {
                duke.pass=3;duke.vortex=true;
                duke.next=duke.start+197;wind=duke.next-now;
            }
            if(Vector2.DistanceSquared(bolt.Center,p.Center)<86*86 || center*duke.lane>(ArenaHalf-16)*16)
            {
                duke.clearUntil=now+115;
                duke.lane=Math.Abs(center)>240?-Math.Sign(center):-duke.lane;
            }
        }
        bool dive=now<duke.clearUntil;
        bool corner=second && Math.Abs(center)>(ArenaHalf-55)*16;
        bool crossing=corner && (run>0 || wind is >=0 and <26);
        // Once the spiral ends, commit the turn to the route as well as
        // the current input. Otherwise one step inward restores the old lane.
        if(second && !bait && duke.pass!=3 && center*duke.lane>(ArenaHalf-30)*16)
            duke.lane=-Math.Sign(center);
        if(second && duke.lane!=0)Lane=duke.lane;
        if(Math.Abs(center)>(ArenaHalf-(second?16:48))*16)
        {
            Lane=-Math.Sign(center);
            if(second)duke.lane=Lane;
        }
        // After a teleport he can appear above either shoulder. On a fast
        // climb brake horizontally until he shows which side he picked.
        bool brake=third && duke.pass is 1 or 3 or 6 && wind is >0 and <=48 &&
            !tracking && p.velocity.Y < -4;
        bool canDash=p.dashDelay==0 && p.releaseDash && p.eocDash==0 && p.armor[5].type==ItemID.EoCShield;
        float best=float.PositiveInfinity;
        bool dash=false;
        int move=Lane,lift=0;
        for(int boost=0;boost<=(canDash?1:0);boost++)
        for(int steer=-1;steer<=1;steer+=brake?1:2)
        for(int thrust=-1;thrust<=1;thrust++)
        {
            if(steer==0 && boost==1)continue;
            if(thrust<0 && (height<20 || land>340 && !ground && !dive && !third) ||
               thrust>0 && (height>2900 || !ground && p.wingTime<1))continue;
            float score=(steer==dir?0:20)+(thrust==climb?0:10)+(steer==Lane?0:84)+boost*85;
            if(brake && steer!=(Math.Abs(p.velocity.X)>1?-Math.Sign(p.velocity.X):0))score+=220;
            if(second && boost==1 && steer==Lane && center*Lane<1400 && wind>55 &&
               (dive || tracking && offset.X*Lane < -160))score-=112;
            // Do not spend the shield on a turn if the next lunge will
            // start before it recovers. An imminent collision still wins.
            if(boost==1 && run<=0 && wind is >8 and <43 &&
               (second && bolt!=null || third && !tracking))
                score+=640;
            Vector2 speed=p.velocity,pos=default,body=offset,vel=velocity;
            if(boost==1)speed.X=steer*14.5f;
            float support=thrust<0?height:land;
            // At a turn, allow for the fast fall being arrested for one
            // frame on a platform even with Down held.
            bool catchRow=(corner || third) && thrust<0 && land>0 && land<height;
            float risk=0,others=0;
            var guide=bolt==null?default:bolt.Center-p.Center;
            float tow=bolt?.velocity.Length()??0;
            int side=duke.side,spin=duke.spin;
            for(int t=1;t<=52;t++)
            {
                float accel=Math.Abs(speed.X)>7.1f?Math.Abs(speed.X)>12?.3f:.68f:
                    speed.X*steer<0?.36f:.14f;
                speed.X+=Math.Clamp(steer*(ground && thrust==0?5.9f:6.75f)-speed.X,-accel,accel);
                if(thrust>0 && (ground || t<=p.wingTime))
                {
                    if(ground && t<=16)speed.Y=-6.2f;
                    else speed.Y=Math.Max(-9.9f,speed.Y-(speed.Y>0?.6f:speed.Y>-3?.2f:.1f));
                }
                else speed.Y=Math.Min(10,speed.Y+.4f);
                pos+=speed;
                if(catchRow && pos.Y>=land)
                {
                    pos.Y=land;speed.Y=0;catchRow=false;
                }
                if(pos.Y>=support && speed.Y>0){pos.Y=support;speed.Y=0;}
                if(tow>0 && t<=46)
                {
                    var aim=pos-guide;
                    if(aim.LengthSquared()<=52*52)
                    {
                        float room=platform-guide.Y;
                        // The nearest row can be overhead. The last runway
                        // still catches the bolt and cannot be dived through.
                        if(room < -48)room=height+p.height/2-guide.Y;
                        // The bolt can still plant a tornado on this row
                        // until it clears the whole tile. Allow for the
                        // catch radius and the player falling past it.
                        if(room>=-48 && room<240)
                            score+=(room<125?1750:450)+(240-room)*2;
                        tow=0;
                    }
                    else
                    {
                        guide+=aim.SafeNormalize(Vector2.Zero)*tow;
                        tow+=.05f;
                    }
                }
                if(tracking)
                {
                    StepDuke(t,wind,run,pos,ref body,ref vel,ref side,ref spin);
                    var d=body-pos;
                    float gap=Math.Max(Math.Abs(d.X)-85,Math.Abs(d.Y)-71);
                    if(spin!=0 && wind-t>=40)
                    {
                        float mouth=(d+vel*3.5f).Length();
                        gap=Math.Min(gap,mouth-77);
                        if(t==20)score+=Math.Max(0,365-d.Length())*.9f;
                    }
                    float cost=gap<6?1300+Math.Min(65,6-gap)*10:Math.Max(0,82-gap)*3;
                    risk=Math.Max(risk,cost*(1.4f-t*.021f));
                }
                if(t>35 || t%2!=0)continue;
                foreach(var h in flightThreats)
                {
                    var d=h.d+h.v*t-pos;
                    float gap=Math.Max(Math.Abs(d.X)-h.w,Math.Abs(d.Y)-h.h);
                    float cost=gap<5?900+Math.Min(50,5-gap)*9:Math.Max(0,55-gap)*3;
                    others=Math.Max(others,cost*(1.4f-t*.03f));
                }
            }
            // Let a charge cross before forcing the turn back to centre.
            float bound=(ArenaHalf+(crossing?4:-12))*16;
            score+=risk+others+Math.Max(0,Math.Abs(center+pos.X)-bound)*4;
            if(crossing && steer*p.velocity.X<0)score+=120;
            if(dive)
            {
                if(bolt==null)score+=Math.Max(0,height-pos.Y-340)*.6f;
                if(steer!=Lane && !crossing)score+=180;
            }
            else if(third)
            {
                // Cross each new charge at speed. Use the longer teleport
                // break to land and choose the next vertical direction.
                score+=Math.Abs(height-pos.Y-1150)*.09f;
                if(wind is >0 and <52 || run>10)
                    score+=Math.Max(0,365-Math.Abs(pos.Y))*.8f;
                if(wind>53 && p.wingTime<65 && thrust>0)score+=170;
            }
            else if(second)
            {
                score+=Math.Abs(height-pos.Y-(bait?1920:1080))*(bait?.38f:.15f);
                if(steer!=Lane && !crossing)score+=155;
            }
            else score+=Math.Abs(height-pos.Y-820)*.08f;
            // Diving can keep a bolt on our heels all the way to the floor.
            // Leave room to brake and let it catch up while still airborne.
            if(bolt!=null)score+=Math.Max(0,320-height+pos.Y)*3;
            if(thrust>0 && !ground)score+=Math.Max(0,65-p.wingTime)*2.4f;
            if(thrust<0 && height>560 && p.wingTime<55)score+=75;
            if(tracking)score+=Math.Max(0,(body-pos).Length()-485)*.1f;
            if(score<best){best=score;move=steer;lift=thrust;dash=boost==1;}
        }
        dir=move;climb=lift;
        p.controlLeft=move<0;p.controlRight=move>0;
        p.controlJump=lift>0;p.controlDown=lift<0;
        if(dash){p.ChangeDir(move);p.controlDash=true;}
    }
}
