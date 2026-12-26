using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace BossLab;

public partial class Fighter
{
    public bool DodgeWall;
    uint clearUntil;

    // The test bridge starts on the left side of the world. Hold until
    // something actually comes into view. Never use the global wall index.
    void March(Player p)
    {
        uint now=Main.GameUpdateCount;
        NPC mouth=null,eye=null,add=null;
        hazards.Clear();
        foreach(var n in Main.ActiveNPCs)
        {
            if(n.type is < NPCID.WallofFlesh or > NPCID.LeechTail ||
               n.hide || n.alpha>=255 || n.life<=0 || !InSight(p,n))continue;
            if(n.type==NPCID.WallofFlesh)mouth=n;
            else if(n.type==NPCID.WallofFleshEye)
            {
                if(eye==null || Math.Abs(n.Center.Y-p.Center.Y)<Math.Abs(eye.Center.Y-p.Center.Y))eye=n;
            }
            else
            {
                if(add==null || Vector2.DistanceSquared(n.Center,p.Center)<Vector2.DistanceSquared(add.Center,p.Center))add=n;
                if(DodgeWall && n.type<=NPCID.LeechHead && Vector2.DistanceSquared(n.Center,p.Center)<360*360)
                    clearUntil=now+45;
                hazards.Add((n.Center-p.Center,n.velocity,n.width/2+11,n.height/2+22,0));
            }
        }
        foreach(var shot in Main.ActiveProjectiles)
            if(shot.type==ProjectileID.EyeLaser && shot.hostile && shot.alpha<255 && InSight(p,shot))
                hazards.Add((shot.Center-p.Center,shot.velocity*(shot.extraUpdates+1),16,28,0));

        var wall=mouth??eye;
        if(wall!=null)
        {
            seen=now;
            last=wall.Center;
            drift=wall.velocity;
        }
        // Apply short taps instead of running away and then reversing.
        p.controlLeft=p.controlRight=p.controlHook=p.controlDash=p.controlUp=false;
        if(seen!=0 && now-seen<30)
        {
            float distance=p.Center.X-(last.X+drift.X*(now-seen));
            float lane=33;
            if(DodgeWall){
                // Leave room for the opening pack and let the wall catch up
                // gradually. Accelerate away from a visible rush.
                if(drift.X<2.6f)lane=40;
                if(now<clearUntil)lane=42;
            }
            float correction=(lane*16-distance)/12;
            float targetSpeed=drift.X+(DodgeWall?Math.Max(-1.2f,correction):correction);
            p.controlRight=p.velocity.X<targetSpeed+(p.runSlowdown-p.runAcceleration)*.5f;
        }
        p.controlJump=now<jumping;
        p.controlDown=false;
        // Dunerider Boots lose their speed the instant we leave the sand.
        bool sprint=p.armor[9].type==ItemID.SandBoots && drift.X>=4.6f;
        if(!sprint && hazards.Count>0 && p.releaseJump && !p.controlJump)
        {
            bool ground=p.velocity.Y==0 && Footing(p,X(p),Feet(p));
            if(ground || p.velocity.Y>2 && p.AnyExtraJumpUsable())
            {
                float level=RunGap(p,null,1,0,ground?-1:360);
                if(level<1)
                {
                    float up=RunGap(p,null,1,14);
                    if(up>level+4){p.controlJump=true;jumping=now+14;}
                }
            }
        }
        var target=eye??mouth??add;
        if(add!=null && (DodgeWall || p.inventory[0].type==ItemID.BeesKnees) &&
           Vector2.DistanceSquared(p.Center,add.Center)<(DodgeWall?330*330:235*235))target=add;
        p.controlUseItem=false;
        p.selectedItemState.Select(0);
        if(target==null || p.itemAnimation>0)return;
        Aim(Lead(p,target));
        p.controlUseItem=p.releaseUseItem || p.HeldItem.autoReuse;
    }
}
