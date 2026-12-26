using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace BossLab;

public partial class Trial
{
    static void PrepareHunt(Player p)
    {
        if(type==NPCID.Golem)
        {
            // A chamber inside a jungle, with temple walls and a solid altar base.
            for(int x=X-Radius-5;x<=X+Radius+5;x++)
            for(int y=Y-80;y<=Y+3;y++)
            {
                var tile=Main.tile[x,y];
                tile.WallType=WallID.LihzahrdBrickUnsafe;
                if(y<Y-73 || y>Y+1 || Math.Abs(x-X)>Radius+2)
                {tile.HasTile=true;tile.TileType=TileID.JungleGrass;}
                else if(y>=Y || y<=Y-70 || Math.Abs(x-X)>=Radius)
                {tile.HasTile=true;tile.TileType=TileID.LihzahrdBrick;}
            }
            WorldGen.AddLihzahrdAltar(X+2,Y-2);
        }
        if(type==NPCID.DukeFishron)
        {
            p.inventory[54].SetDefaults(ItemID.TruffleWorm);
            // Surface fishing pool, open under the wooden runway.
            for(int x=X+3;x<X+85;x++)for(int y=Y;y<=Y+23;y++)
            {
                var tile=Main.tile[x,y];
                tile.ClearEverything();
                if(x==X+3 || x==X+84 || y==Y+23){tile.HasTile=true;tile.TileType=TileID.Stone;}
                else if(y==Y){tile.HasTile=true;tile.TileType=TileID.Platforms;}
                else if(y>=Y+2){tile.LiquidType=LiquidID.Water;tile.LiquidAmount=255;}
            }
            Log($"LAKE {X} {Y}");
        }
        if(type==NPCID.Plantera)
        {
            // Keep the jungle on the upper half of the loop as well.
            for(int x=X-Radius;x<=X+Radius;x++)
            for(int y=Y-90;y<Y-86;y++)
            {
                var tile=Main.tile[x,y];
                tile.HasTile=true;tile.TileType=TileID.JungleGrass;
            }
            WorldGen.PlaceTile(X+3,Y-1,TileID.PlanteraBulb,true,true);
            Log($"BULB {Main.tile[X+3,Y-1].TileType} {Main.tile[X+3,Y-1].HasTile}");
        }
    }
}

public partial class Fighter
{
    bool castLine,hookedFish;
    bool flowerOpen;
    uint fireSeen,greenSeen,peelUntil;
    internal bool Plume=>fireSeen!=0 && Main.GameUpdateCount-fireSeen<32;
    int spinFrames;
    float greenAngle,greenX;
    int sprayDir;
    uint shipAt;
    Vector2 greenPos,greenSpeed;
    bool mechanical;
    internal bool blind;
    internal int orbit;
    // For a chain of charges, measure the interval from the last visible
    // acceleration. No NPC timers. Ignore reacquisition after a gap in sight.
    struct Charge
    {
        uint observed,expected,lastRush;
        public int Pass { get; private set; }
        float speed;
        public bool Charging=>expected>Main.GameUpdateCount;
        public void Watch(NPC eye,uint now,bool green)
        {
            float v=eye.velocity.Length();
            bool transformed=eye.frame.Height>0 && eye.frame.Y>=eye.frame.Height*3;
            // Six lunges, then a spray. Gaps shorter than a volley can also
            // contain a missed lunge. Count only from an observed high speed.
            if(transformed && green && v>16.2f && now-lastRush>40)
            {
                uint gap=now-lastRush;
                Pass=gap>335 || Pass>=6?1:Math.Min(6,Pass+(int)((gap+27)/55));
                lastRush=now;
            }
            if(transformed && (!green || Pass==6))expected=0;
            else if(observed+1==now && v>=13 && speed<8)
                expected=now+(transformed?55u:green?43u:72u);
            observed=now;
            speed=v;
        }

        public Vector2 Predict(Player p,NPC eye,out int delay)
        {
            delay=0;
            if(eye==null || expected<=Main.GameUpdateCount || expected>Main.GameUpdateCount+23)return default;
            delay=(int)(expected-Main.GameUpdateCount);
            bool green=eye.type==NPCID.Spazmatism;
            float brake=!green?.96f:eye.frame.Y>=eye.frame.Height*3?.93f:.9f;
            return eye.Center-p.Center+eye.velocity*(brake*(1-MathF.Pow(brake,delay))/(1-brake));
        }
    }
    Charge redRush,greenRush;
    void Lure(Player p)
    {
        p.controlUseItem=false;
        p.selectedItemState.Select(2);
        if(bossType==NPCID.Golem)
        {
            p.controlUseTile=false;
            if(p.inventory[2].IsAir){summoned=true;return;}
            int tx=origin+3;
            if(Visible(p,tx,floor) && Main.tile[tx,floor].TileType==TileID.LihzahrdAltar)
            {
                Aim(new Vector2(tx*16+8,floor*16+8));
                p.controlUseTile=p.releaseUseTile;
            }
            return;
        }
        if(p.HeldItem.type!=summonItem)return;
        if(bossType==NPCID.Plantera)
        {
            int x=X(p)+3,y=Feet(p);
            if(!Visible(p,x,y))return;
            if(Main.tile[x,y].TileType!=TileID.PlanteraBulb || !Main.tile[x,y].HasTile){summoned=true;return;}
            Aim(new Vector2(x*16+8,y*16+8));
            p.controlUseItem=true;
            return;
        }
        Aim(p.Center+new Vector2(180,86));
        if(!castLine){p.controlUseItem=castLine=p.releaseUseItem;return;}
        foreach(var bob in Main.ActiveProjectiles)
        {
            if(!bob.bobber || bob.owner!=p.whoAmI)continue;
            bool box=p.inventory[0].type==ItemID.DaedalusStormbow;
            if(!(box?ThroughGlass(p,bob):InSight(p,bob)))return;
            // A bite dips a previously settled bobber. Do not inspect the rolled catch.
            if(bob.wet && Math.Abs(bob.velocity.Y)<.1f)
            {
                if(box && !hookedFish)SealBox(p);
                hookedFish=true;
            }
            if(hookedFish && bob.velocity.Y>1 && p.releaseUseItem){p.controlUseItem=true;summoned=true;}
            return;
        }
        if(p.itemAnimation==0 && p.releaseUseItem)castLine=false;
    }

    internal static bool Tower(int type)=>type is NPCID.LunarTowerSolar or NPCID.LunarTowerVortex or NPCID.LunarTowerNebula or NPCID.LunarTowerStardust;
    internal static bool Hunt(int type)=>Tower(type) || type is NPCID.Spazmatism or NPCID.SkeletronPrime or NPCID.DukeFishron or NPCID.Plantera
        or NPCID.Golem or NPCID.CultistBoss or NPCID.MoonLordCore or NPCID.HallowBoss;

    // EyeFire has a transparent sprite. Both forms shed visible green sparks.
    // Give either plume room without tracking invisible hitboxes or reading AI.
    static bool GreenSparks(Player p,Vector2 center,int radius,int needed)
    {

        foreach(var mote in Main.dust)
        {
            if(!mote.active || mote.type!=DustID.CursedTorch || mote.alpha>=255 ||
               Vector2.DistanceSquared(center,mote.position)>radius*radius)continue;
            var cell=mote.position.ToTileCoordinates();
            if(View.Contains(mote.position.ToPoint()) && Visible(p,cell.X,cell.Y) && --needed==0)return true;
        }
        return false;
    }

    // Dead reckoning from the last visible frame only. Let a dash coast and
    // brake, then steer the estimate back toward the player. Never steer us
    // toward this point, and discard it when it should be plainly visible.
    Vector2? TrackGreen(Player p,uint age)
    {
        if(greenSeen==0 || age>150)return null;
        var chase=(p.Center-greenPos).SafeNormalize(Vector2.Zero);
        float speed=greenSpeed.Length();
        if(speed>13 && age<(mechanical?16:7))greenPos+=greenSpeed;
        else
        {
            if(speed>12)greenSpeed*=mechanical?.93f:.9f;
            else greenSpeed=Vector2.Lerp(greenSpeed,chase*(mechanical?6:10),.055f);
            greenPos+=greenSpeed;
        }
        var inner=View;
        inner.Inflate(-94,-94);
        if(inner.Contains(greenPos.ToPoint()))
        {
            greenSeen=0;
            return null;
        }
        return greenPos;
    }

    // Read the visible mask on the current animation frame. Both robes
    // enter here. Only the real mask has a white 2x2 glint inside the eye.
    readonly System.Collections.Generic.Dictionary<(Microsoft.Xna.Framework.Graphics.Texture2D,int),bool> masks=new();
    internal int Glints,Blanks,Blocked;
    uint maskAt;
    Vector2 maskSpot;
    uint boltSeen;
    Vector2 spark;
    bool Glint(NPC actor)
    {
        if(actor.alpha>160 || !View.Contains(actor.Hitbox))return false;
        var art=Terraria.GameContent.TextureAssets.Npc[actor.type];
        if(!art.IsLoaded)return false;
        var tex=art.Value;
        int top=actor.frame.Y;
        if(tex.Width!=46 || tex.Height!=1024 || top<0 || top+20>tex.Height)return false;
        if(!masks.TryGetValue((tex,top),out bool bright))
        {
            var pixels=new Color[12];
            tex.GetData(0,new Rectangle(14,top+14,2,6),pixels,0,pixels.Length);
            // On the raised-arm frame the rim also crosses this strip.
            int offset=top==13*64?0:top<4*64?8:4;
            bright=true;
            for(int i=offset;i<offset+4;i++)
                bright&=pixels[i].R>220 && pixels[i].G>220 && pixels[i].B>220 && pixels[i].A>200;
            masks[(tex,top)]=bright;
        }
        if(bright)Glints++;else Blanks++;
        return bright;
    }
    readonly System.Collections.Generic.List<Vector2> decoys=new();
    void Duel(Player p)
    {
        if(p.inventory[11].healLife>0 && p.statLifeMax2-p.statLife>=p.inventory[11].healLife && p.potionDelay==0)
            p.QuickHeal();
        p.controlUp=false;
        p.controlDash=p.controlUseItem=p.controlDown=p.controlJump=p.controlLeft=p.controlRight=p.controlHook=false;
        bool mage=p.inventory[0].type!=ItemID.FireWhip;
        NPC target=null,red=null,green=null,fish=null,bubble=null,emitter=null;
        NPC dragon=null;
        bool moon=bossType==NPCID.MoonLordCore;
        NPC core=null;
        if(moon)Array.Clear(eyes);
        Projectile bolt=null;
        float closest=220;
        float best=float.MaxValue;
        flightThreats.Clear();
        decoys.Clear();
        foreach(var n in Main.ActiveNPCs)
        {
            if(n.friendly || n.life<=0 || Trial.RecordNPC.Hidden(n) || n.alpha>=255 || !InSight(p,n))continue;
            if(n.type==NPCID.Retinazer){red=n;redRush.Watch(n,Main.GameUpdateCount,false);}
            if(n.type is NPCID.PrimeLaser or NPCID.Plantera)emitter=n;
            if(n.type==NPCID.Plantera && n.life*2<=n.lifeMax)flowerOpen=true;
            if(n.type==NPCID.SkeletronPrime){target=n;best=float.NegativeInfinity;}
            if(n.type is NPCID.GolemHead or NPCID.GolemHeadFree)emitter=n;
            if(n.type is NPCID.CultistBoss or NPCID.CultistBossClone)
            {
                if(!Glint(n)){decoys.Add(n.Center-p.Center);continue;}
                emitter=n;
                maskAt=Main.GameUpdateCount;
                maskSpot=n.Center;
                if(!n.dontTakeDamage){target=n;best=float.NegativeInfinity;}
                continue;
            }
            if(n.type==NPCID.Spazmatism){green=n;greenRush.Watch(n,Main.GameUpdateCount,true);}
            var d=n.Center-p.Center;
            if(n.type==NPCID.DukeFishron)fish=n;
            // A bubble bursts before its small sprite touches the player.
            else if(n.type==NPCID.DetonatingBubble)flightThreats.Add((d,n.velocity,0,70,81,0,36));
            else if(n.type is NPCID.PrimeSaw or NPCID.PrimeVice)
                flightThreats.Add((d,n.velocity,0,n.width/2+30,n.height/2+41,0,36));
            else if(n.damage>0)flightThreats.Add((d,n.velocity,0,n.width/2+13,n.height/2+24,0,36));
            if(moon)
            {
                if(moonStart==0)moonStart=Main.GameUpdateCount;
                if(n.type==NPCID.MoonLordHead)eyes[0]=n;
                if(n.type==NPCID.MoonLordHand)
                {
                    if(firstHand<0)firstHand=n.whoAmI;
                    eyes[n.whoAmI==firstHand?1:2]=n;
                }
                if(n.type==NPCID.MoonLordCore)core=n;
                if(n.type==NPCID.MoonLordFreeEye)releaseEyes=true;
                continue;
            }
            if(n.dontTakeDamage)continue;
            if(bossType==NPCID.CultistBoss && p.inventory[0].type==ItemID.ArcSurge &&
               n.type is >=NPCID.CultistDragonHead and <=NPCID.CultistDragonTail &&
               (dragon==null || d.LengthSquared()<Vector2.DistanceSquared(dragon.Center,p.Center)))dragon=n;
            if(n.type==NPCID.DetonatingBubble)
            {
                var relative=n.velocity-p.velocity;
                float t=Math.Clamp(-Vector2.Dot(d,relative)/Math.Max(1,relative.LengthSquared()),0,15);
                float miss=(d+relative*t).Length()+t*4;
                if(duke.phase!=2 && (miss>150 || d.LengthSquared()>290*290))continue;
                if(miss<closest){closest=miss;bubble=n;}
            }
            bool primary=n.type==bossType || n.type is NPCID.GolemHead or NPCID.MoonLordHead or NPCID.CultistDevote or NPCID.CultistArcherBlue;
            float cost=d.Length()+(primary?0:n.type==NPCID.Retinazer?200:340);
            if(cost<best){target=n;best=cost;}
        }
        foreach(var pr in Main.ActiveProjectiles)
        {
            if(bossType==NPCID.CultistBoss && pr.type==ProjectileID.CultistBossLightningOrb &&
               pr.alpha<255 && InSight(p,pr)){spark=pr.Center;boltSeen=Main.GameUpdateCount;}
            if(bossType==NPCID.DukeFishron && pr.type==ProjectileID.SharknadoBolt && duke.phase==2 &&
               pr.alpha<255 && InSight(p,pr))bolt=pr;
            // Leave space above a forming vortex for the first shark.
            if(bossType==NPCID.DukeFishron && pr.type==ProjectileID.Cthulunado &&
               pr.alpha<255 && InSight(p,pr))
                flightThreats.Add((pr.Center-p.Center-new Vector2(0,40),Vector2.Zero,0,84,105,0,36));
            if(!pr.hostile || pr.damage<=0 || !InSight(p,pr))continue;
            if(bossType==NPCID.HallowBoss && pr.type==ProjectileID.FairyQueenLance && pr.alpha<255)
            {
                // The stationary warning line is not yet a moving spear.
                lanceUntil=Main.GameUpdateCount+80;
                if(pr.velocity.LengthSquared()<1)continue;
            }
            // EyeFire is drawn as particles. Only track a moving flame where a
            // lit green particle is actually visible beside it on screen.
            if(pr.alpha>=255 && (pr.type!=ProjectileID.EyeFire ||
               !View.Contains(pr.Center.ToPoint()) || !GreenSparks(p,pr.Center,20,1)))continue;

            // Terraria's Damage_GetHitbox inflates EyeFire by 30 px on every side.
            int pad=pr.type==ProjectileID.EyeFire?30:0;
            if(pad>0)fireSeen=Main.GameUpdateCount;
            flightThreats.Add((pr.Center-p.Center,pr.velocity*(pr.extraUpdates+1),0,pr.width/2+12+pad,pr.height/2+23+pad,0,36));
        }
        uint now=Main.GameUpdateCount;
        Vector2? guess=null;
        if(green!=null)
        {
            // The eye visibly spins in place while transforming. Keep the arc
            // direction chosen on entry, even as the eye passes overhead.
            float spin=Math.Abs(MathHelper.WrapAngle(green.rotation-greenAngle));
            bool spinning=now-greenSeen==1 && green.velocity.LengthSquared()<25 &&
                spin>.09f && now>=peelUntil;
            // Peel out as the spin slows. A brief turn isn't a transformation.
            if(spinFrames>32 && (spin<.16f || !spinning))
            {
                peelUntil=now+100;
                spinning=false;
            }
            spinFrames=spinning?spinFrames+1:0;
            greenAngle=green.rotation;
            greenX=green.Center.X;
            greenPos=green.Center;
            greenSpeed=green.velocity;
            mechanical=green.frame.Height>0 && green.frame.Y>=3*green.frame.Height;
            greenSeen=now;
            if(spinFrames<9)orbit=0;
            else if(orbit==0)
            {
                var radial=p.Center-green.Center;
                orbit=radial.X*p.velocity.Y-radial.Y*p.velocity.X<0?-1:1;
            }
            // Only the mechanical face emits the sustained jet. The first form
            // also sheds green sparks when hit.
            if(green.frame.Height>0 && green.frame.Y>=3*green.frame.Height && GreenSparks(p,green.Center,165,5))fireSeen=now;
            target=green;
        }
        else
        {
            orbit=spinFrames=0;
            if(bossType==NPCID.Spazmatism)guess=TrackGreen(p,now-greenSeen);
            if(guess.HasValue)target=null;
        }
        if(moon)target=MoonTarget(p,core is {dontTakeDamage:false}?core:null);
        // Once the dragon is visible keep firing, even with other masks in the way.
        if(dragon!=null && (emitter==null || emitter.dontTakeDamage))target=dragon;
        if(target!=null){seen=Main.GameUpdateCount;last=target.Center;drift=target.velocity;}
        if(bossType==NPCID.DukeFishron)
        {
            Surf(p,fish,bolt);
            if(bubble!=null)target=bubble;
            else if(fish!=null && !fish.dontTakeDamage)target=fish;
        }
        else if(bossType==NPCID.HallowBoss)
        {
            DayRun(p,target);
            if(target==null && seen!=0 && now-seen<360)
                guess=p.Center+new Vector2(-Lane*650,-170);
        }
        else DodgeFlight(p,target,mage,red??emitter,green);
        if(moon)
        {
            MoonFlight(p,core);
            if(SprintMoon && target==null && p.inventory[0].type==ItemID.NebulaBlaze)guess=MoonGuess(p);
        }
        Sweep=0;
        blind=guess.HasValue && (moon || bossType==NPCID.HallowBoss || p.inventory[mage?0:5].type==ItemID.SkyFracture);
        if(bossType==NPCID.CultistBoss && decoys.Count>0 && dragon==null)
        {
            var ray=(target==null?Vector2.Zero:target.Center-p.Center).SafeNormalize(Vector2.Zero);
            foreach(var mask in decoys)
            {
                // A piercing shot can still continue through a second mask.
                if(target!=emitter || Vector2.Dot(mask,ray)>0 && Math.Abs(mask.X*ray.Y-mask.Y*ray.X)<32)
                {target=null;Blocked++;break;}
            }
        }
        Strike(p,target,false,mage,blind?guess:null);
        if(p.controlDash)p.ChangeDir(dir);
    }

    // Compare holding course with braking, lifting and dropping to the next visible platform.
    void DodgeFlight(Player p,NPC target,bool mage,NPC red,NPC green)
    {
        int x=X(p),y=Feet(p);
        float height=(floor+1)*16-p.Bottom.Y;
        bool ground=p.velocity.Y==0 && IsGround(x,y+1);
        float land=height,below=height;
        for(int j=0;j<=21;j++){
            if(!Visible(p,x,y+j) || !IsGround(x,y+j+1))continue;
            float fall=(y+j+1)*16-p.Bottom.Y;
            if(fall>=0)land=Math.Min(land,fall);
            if(fall>4){below=fall;break;}
        }
        float center=(x-origin)*16;
        if(Lane==0)Lane=1;

        uint lost=Main.GameUpdateCount-seen;
        bool recent=seen!=0 && lost<36;
        Vector2 enemy=recent?last-p.Center+drift*Math.Min(20,lost+18):default;
        float best=float.MaxValue;
        int move=Lane,lift=0;
        bool temple=bossType==NPCID.Golem;
        bool prime=bossType==NPCID.SkeletronPrime;
        bool tower=Tower(bossType),solar=bossType==NPCID.LunarTowerSolar;
        bool moon=bossType==NPCID.MoonLordCore;
        bool ritual=bossType==NPCID.CultistBoss;
        bool known=ritual && maskAt!=0 && Main.GameUpdateCount-maskAt<385;
        bool arcRange=known && p.inventory[0].type==ItemID.ArcSurge;
        bool thunder=ritual && boltSeen!=0 && Main.GameUpdateCount-boltSeen<85;
        var robe=maskSpot-p.Center;
        bool twins=bossType is NPCID.Spazmatism or NPCID.SkeletronPrime or NPCID.Plantera or NPCID.CultistBoss or NPCID.MoonLordCore;
        bool lateChain=green!=null && mechanical && !Plume &&
            (greenRush.Pass>=5 || fireSeen!=0 && Main.GameUpdateCount-fireSeen>=175);
        bool aboutToFire=green!=null && mechanical &&
            green.velocity.LengthSquared()<6*6 && Vector2.DistanceSquared(p.Center,green.Center)<370*370;
        bool burning=orbit==0 && (Main.GameUpdateCount<peelUntil || Plume || aboutToFire);
        // Finish crossing a spray in one direction. The first charge and a
        // clear lane behind it are the best time to turn back.
        bool jet=twins && burning && (green==null || green.velocity.LengthSquared()<14*14);
        if(lateChain && greenRush.Pass==5 && Math.Abs(center)>(ArenaHalf-170)*16)
            Lane=-Math.Sign(center);
        bool airborneRoom=height>320 && p.wingTime>=42;
        float edge=(ArenaHalf+(airborneRoom?26:7))*16;
        if(!jet)sprayDir=0;
        else if(sprayDir==0)
        {
            sprayDir=Math.Abs(p.velocity.X)>3?Math.Sign(p.velocity.X):Lane;
            if(Main.GameUpdateCount<peelUntil && Math.Abs(center)>(ArenaHalf-170)*16)
                sprayDir=-Math.Sign(center);
            else if(Math.Abs(greenX-p.Center.X)>240 && Math.Abs(center)<(ArenaHalf-70)*16)
                sprayDir=p.Center.X>greenX?1:-1;
        }
        if(jet && Math.Abs(center)<edge-100)Lane=sprayDir;
        else if(Math.Abs(center)>(tower?675:moon && !SprintMoon?1650:bossType==NPCID.CultistBoss?410:(ArenaHalf-(temple?16:30))*16))Lane=-Math.Sign(center);
        if(twins && !jet && greenRush.Charging && green!=null && Math.Abs(center)>(ArenaHalf-135)*16 &&
            (green.Center.X-p.Center.X)*center>0 && green.velocity.X*center>0)
            Lane=-Math.Sign(center);
        Vector2 arc=default;
        if(orbit!=0)
        {
            var radial=(p.Center-green.Center).SafeNormalize(Vector2.UnitX);
            arc=green.Center-p.Center+radial.RotatedBy(orbit*.9f)*(mage?286:230);
            // Aim the exit towards the long side before the nozzle opens.
            if(Math.Abs(center)>(ArenaHalf-165)*16 && spinFrames>30)
                arc.X-=Math.Sign(center)*240;
        }
        // Cross the line of fire before the projectile becomes visible.
        float Exposure(NPC source,Vector2 travel)
        {
            var ray=source.Center-p.Center;
            float distance=Math.Max(1,ray.Length());
            float cross=Math.Abs(ray.X*travel.Y-ray.Y*travel.X)/distance;
            return Math.Max(0,Math.Min(135,48500/distance)-cross);
        }
        var gStart=greenRush.Predict(p,green,out int gDelay);
        var rStart=redRush.Predict(p,red,out int rDelay);
        bool riding=p.mount.Active && p.mount.Type==MountID.PirateShip;
        bool canBoard=twins && p.miscEquips[3].type==ItemID.PirateShipMountItem && p.releaseMount &&
            !ground && !riding && p.eocDash==0 && Main.GameUpdateCount-shipAt>45;
        bool dash=false,sail=false;
        bool ready=p.dashDelay==0 && p.releaseDash && p.eocDash==0 && p.GetEffectiveArmor(5).type==ItemID.EoCShield;
        // Take a wide loop around the middle of the excavated room. Avoid
        // the bottom, where thorn balls keep bouncing after a turn.
        bool flower=bossType==NPCID.Plantera;
        Vector2 loop=default;
        if(ritual)
        {
            // Stay near the stage. If the ritual started just outside our
            // view, return to the last visible mask without chasing a copy.
            var home=new Vector2(center,430-height);
            loop=home.SafeNormalize(Vector2.UnitY).RotatedBy(.88f)*270-home;
            if(arcRange)
            {
                // Channel from the far side of the screen. A pass by the
                // mask is a chance to keep running, not a cue to brake.
                int side=Math.Abs(robe.X)>120?-Math.Sign(robe.X):Lane;
                loop.X=robe.X+side*Math.Min(700,View.Width/2-95);
                loop.Y=Math.Clamp(loop.Y,robe.Y-360,robe.Y+360);
                if(thunder && Math.Abs(p.velocity.X)>3 && Math.Abs(center)<(ArenaHalf-35)*16)
                    loop.X=Math.Sign(p.velocity.X)*320;
            }
            else if(known)
            {
                loop.X=Math.Clamp(loop.X,robe.X-515,robe.X+515);
                loop.Y=Math.Clamp(loop.Y,robe.Y-240,robe.Y+240);
            }
            if(Math.Abs(loop.X)>36)Lane=Math.Sign(loop.X);
        }
        if(flower)
        {
            var radial=new Vector2(center,610-height);
            loop=radial.SafeNormalize(Vector2.UnitY).RotatedBy(-.55f)*450-radial;
            if(Math.Abs(loop.X)>55)Lane=Math.Sign(loop.X);
        }
        for(int boost=0;boost<=((canBoard || riding)?2:ready?1:0);boost++)
        for(int steer=-1;steer<=1;steer++)for(int thrust=-1;thrust<=1;thrust++)
        {
            bool ship=boost==2;
            if(boost==1 && (!ready || riding || steer==0))continue;
            if(moon && SprintMoon && boost==1 && steer!=Lane)continue;
            if(moon && SprintMoon && heartOpen && steer*Lane<0)continue;
            if(!ship && (thrust<0 && (height<8 || !ground && (!twins || land>155 || p.velocity.Y<=0)) ||
                thrust>0 && (height>(temple?880:twins?1620:1040) || !ground && p.wingTime<1)))continue;
            Vector2 pos=default, speed=p.velocity;
            float support=thrust<0?(ground?below:height):land;
            float score=(steer==dir?0:12)+(climb==thrust?0:9)+(steer==0?65:0)+(steer==Lane?0:80);
            if(boost==1){speed.X=steer*14.5f;score+=60;}
            if(ship)
            {
                // Boarding the Black Spot cuts both velocity components by 80%.
                // Reserve the brake for a collision or a shortage of wing time.
                if(!riding)speed*=.2f;
                score+=riding?25:p.wingTime<20?65:410;
                if(riding && Main.GameUpdateCount-shipAt<10)score-=120;
                if(riding && Main.GameUpdateCount-shipAt>28)score+=65;
            }
            if(thrust>0)score+=5;
            float risk=0;
            float rebound=0;
            Vector2 step=default,greenPath=default,redPath=default;
            float rushRisk=0;
            for(int t=1;t<=36;t++)
            {
                float a=twins && Math.Abs(speed.X)>7.1f?Math.Abs(speed.X)>12?.3f:.56f:
                    boost==1 && t<=14?.1f:steer==0?.14f:steer*speed.X<0?.36f:ground?.18f:.13f;
                if(ship)
                {
                    speed.X+=Math.Clamp(steer*6-speed.X,-.12f,.12f);
                    speed.Y+=Math.Clamp(-thrust*6-speed.Y,-.35f,.35f);
                }
                else
                {
                    speed.X+=Math.Clamp(steer*7-speed.X,-a,a);
                    if(thrust>0 && t<25 && (ground || t<p.wingTime))
                    {
                        if(ground && t<=15)speed.Y=-6.2f;
                        else if(twins)speed.Y=Math.Max(-9.2f,speed.Y-(speed.Y>0?.6f:speed.Y>-2?.2f:.1f));
                        else speed.Y=Math.Max(-8.6f,speed.Y-(speed.Y>0?.7f:.28f));
                    }
                    else speed.Y=Math.Min(10,speed.Y+.4f);
                }
                pos+=speed;
                float landing=support;
                if(twins && Math.Abs(center+pos.X)>ArenaHalf*16)
                    landing=Math.Abs(center+pos.X)>(ArenaHalf+11)*16?height+520:height;
                if(pos.Y>=landing && speed.Y>0){pos.Y=landing;speed.Y=0;}
                if(t==16)step=pos;
                // Each route changes where a charging eye would aim.
                if(t==gDelay)greenPath=(pos-gStart).SafeNormalize(Vector2.Zero)*16;
                if(t==rDelay)redPath=(pos-rStart).SafeNormalize(Vector2.Zero)*15;
                if(gDelay>0 && t>=gDelay)
                    rushRisk=Math.Max(rushRisk,126-(gStart+greenPath*Math.Min(green.frame.Y>=green.frame.Height*3?32:15,t-gDelay)-pos).Length());
                if(rDelay>0 && t>=rDelay)
                    rushRisk=Math.Max(rushRisk,126-(rStart+redPath*(t-rDelay)-pos).Length());
                if(t%2!=0 && (!twins || t>16))continue;
                foreach(var h in flightThreats)
                {
                    var d=h.d+h.v*t-pos;
                    if(ship!=riding)d.Y+=ship?12:-12;
                    float gap=Math.Max(Math.Abs(d.X)-h.w,Math.Abs(d.Y)-h.h-(ship?12:0));
                    // A shield bash sends us back towards the other arms.
                    // Check the return path before committing to a close dash.
                    if(prime && boost==1 && t<=12 && h.w>=30 && gap<12)
                    {
                        var end=pos-new Vector2(steer*84,24);
                        foreach(var arm in flightThreats)
                            if(arm.w>=30 && arm.d!=h.d &&
                               (arm.d+arm.v*(t+12)-end).LengthSquared()<120*120)rebound=480;
                    }
                    // Fast beams move in substeps. A shot can cross the hitbox
                    // between two apparently safe samples.
                    if(twins && t<=16 && h.v.LengthSquared()>20*20)
                    {
                        var mid=d-h.v*.5f;
                        gap=Math.Min(gap,Math.Max(Math.Abs(mid.X)-h.w,Math.Abs(mid.Y)-h.h-(ship?12:0)));
                    }
                    if(gap>=48)continue;
                    float cost=gap<5?380+Math.Min(65,5-gap)*6:(48-gap)*2;
                    if(twins && gap<6 && t<25)cost+=950*(1-t/28f);
                    risk=Math.Max(risk,cost*(1.5f-t*.03f));
                }
            }
            score+=rushRisk*4+rebound;
            if(target?.type==NPCID.SkeletronPrime)
            {
                // Give the pincers room to launch before we cross under the skull.
                var skull=target.Center-p.Center;
                score+=Math.Max(0,430-(skull+target.velocity*18-step).Length())*.75f;
                score+=Math.Max(0,370-(skull+target.velocity*24-pos).Length())*.5f;
            }
            if(moon)
            {
                if(SprintMoon)
                {
                    // Run close to the top deck between beam crossings.
                    score+=Math.Max(0,pos.Y-height)*1.4f+Math.Max(0,height-pos.Y-110)*.7f;
                    if(step.X*Lane<0)score+=360;
                }
                else score+=Math.Max(0,height-pos.Y-920)*1.2f;
                if(!SprintMoon && target!=null && target.type==NPCID.MoonLordHead)
                    score+=Math.Max(0,Math.Abs(enemy.Y-pos.Y)-290)*2;
            }
            if(tower)
            {
                score+=Math.Max(0,Math.Abs(center+pos.X)-810)*2;
                // Stay near the deck in the Solar zone to avoid Crawltipedes.
                if(solar)score+=Math.Max(0,height-pos.Y-75)*2;
            }
            if(ritual)
            {
                if(thunder)
                {
                    // The ray zigzags and the tail can still hit. Keep moving
                    // across the entire volley, even beyond our casting range.
                    if(p.wingTime>2 && height<1540 && thrust!=1)score+=1650;
                    var ray=(spark-p.Center).SafeNormalize(Vector2.UnitY);
                    float across=Math.Abs(ray.X*step.Y-ray.Y*step.X);
                    score+=Math.Max(0,150-across)*3.8f;
                }
                score+=Vector2.Distance(loop,pos)*(thunder?.32f:.92f);
                score+=Math.Max(0,Math.Abs(center+pos.X)-(arcRange?(ArenaHalf-20)*16:505))*1.3f;
                if(!thunder)score+=Math.Max(0,height-pos.Y-725)*1.4f;
                if(arcRange)
                {
                    var gap=robe-pos;
                    score+=Math.Max(0,Math.Min(610,View.Width/2-125)-gap.Length())*1.2f;
                    if(!thunder)
                        score+=Math.Max(0,Math.Abs(gap.X)-(View.Width/2-60))*1.2f+Math.Max(0,Math.Abs(gap.Y)-(View.Height/2-60));
                    else if(step.X*p.velocity.X<0)score+=350;
                }
                else if(known)
                    score+=Math.Max(0,Math.Abs(robe.X-pos.X)-420)*1.6f+Math.Max(0,Math.Abs(robe.Y-pos.Y)-255)*1.6f;
            }
            if(flower)
            {
                score+=Vector2.Distance(loop,pos)*1.15f;
                score+=Math.Max(0,190-height+pos.Y)*1.4f;
                score+=Math.Max(0,height-pos.Y-1080)*2;
            }
            score+=risk+Math.Max(0,Math.Abs(center+pos.X)-(twins?edge:(ArenaHalf-16)*16))*2;
            if(jet && Lane==sprayDir && step.X*sprayDir<0)score+=420;
            if(twins && Math.Abs(center+pos.X)>ArenaHalf*16)
            {
                score+=Math.Max(0,310-height+pos.Y)*1.5f;
                if(!jet)score+=Math.Max(0,Math.Abs(center+pos.X)-ArenaHalf*16)*.6f;
            }
            if(orbit!=0)
            {
                score+=Vector2.Distance(pos,arc)*1.4f;
                if(boost==1)score+=120;
            }
            else if(!ritual)score+=Math.Max(0,195-Math.Abs(pos.X))*.8f;
            score+=Math.Max(0,height-pos.Y-740)*(twins?.38f:.28f);
            if(twins)
            {
                score+=Math.Max(0,height-pos.Y-1100)*.45f+Math.Max(0,height-pos.Y-1380)*1.5f;
                // Find a platform before the last few wing beats. Leave enough
                // lift to cross a laser rather than stalling in mid-air.
                if(!ship && !ground && p.wingTime<44 && thrust>0)
                    score+=(44-p.wingTime)*2;
            }
            if(red!=null)
            {
                var ray=red.Center-p.Center;
                score+=Exposure(red,step)*(orbit==0?2.2f:.9f);
                // At point blank the beam reaches us before a change of course.
                score+=Math.Max(0,350-(ray+red.velocity*16-step).Length())*1.5f;
                if(boost==1 && steer*ray.X>0 && Math.Abs(center)<(ArenaHalf-20)*16)
                    score+=ray.LengthSquared()<550*550?260:90;
            }
            if(green!=null && orbit==0)
            {
                var future=green.Center-p.Center+green.velocity*20-pos;
                score+=Exposure(green,step)*(burning?3f:.58f);
                // The last charge can end in a spray at almost point blank
                // range. Open the gap during the preceding passes.
                if(lateChain)
                {
                    var exit=green.Center-p.Center+green.velocity*13-pos;
                    score+=Math.Max(0,560-exit.Length())*(greenRush.Pass>=5?2.6f:1.55f);
                    score+=Exposure(green,step)*1.15f;
                }
                if(burning)
                {
                    var ray=green.Center-p.Center;
                    score+=Math.Max(0,535-future.Length())*1.35f;
                    // No reversing back into the stream while crossing it.
                    score+=Math.Max(0,Vector2.Dot(ray,step)/Math.Max(1,ray.Length()))*1.8f;
                }
            }
            if(jet && green==null && Main.GameUpdateCount-greenSeen<32)
            {
                if((greenX-p.Center.X)*step.X>0)score+=210;
                score+=Math.Max(0,105-Math.Abs(step.Y))*.95f;
            }
            // Keep the runway when the pursuing eye just slipped out of view.
            // A shield reversal is still worthwhile if it clears an immediate collision.
            if(twins && boost==1 && greenSeen!=0 && Main.GameUpdateCount-greenSeen<225 &&
               steer*p.velocity.X<0 && steer*(greenX-p.Center.X)>0 && Math.Abs(center)<(ArenaHalf-28)*16)
                score+=310;
            if(twins && boost==1 && !burning)
            {
                score+=50;
                if(green!=null && (green.Center.X-p.Center.X)*steer>0 &&
                   Math.Abs(green.Center.Y-p.Center.Y)<120)score+=160;
            }
            if(moon && SprintMoon)score+=Math.Abs(height-pos.Y)*.08f;
            else if(recent && orbit==0)
            {
                float range=arcRange?700:burning?560:mage||twins?425:300;
                var delta=enemy-pos;
                score+=Math.Abs(delta.Length()-range)*.15f+Math.Max(0,240-delta.Length())*.85f;
                if(target!=null && Math.Abs(target.velocity.X)>10 && Math.Abs(target.velocity.Y)<5)
                    score+=Math.Max(0,155-Math.Abs(delta.Y))*.6f;
            }
            else score+=Math.Abs(height-pos.Y-330)*.1f;
            if(score<best){best=score;move=steer;lift=thrust;dash=boost==1;sail=ship;}
        }
        if(sail!=riding && p.releaseMount)
        {
            p.QuickMount();
            if(p.mount.Active!=riding)shipAt=Main.GameUpdateCount;
        }
        dir=move;climb=lift;
        p.controlLeft=move<0;p.controlRight=move>0;
        p.controlUp=sail && lift>0;
        p.controlJump=!sail && lift>0;p.controlDown=lift<0;
        if(dash){p.ChangeDir(move);p.controlDash=true;}
    }
}
