using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace BossLab;

public partial class Trial
{
    static bool dayRun;
    static bool Manual=>type==NPCID.HallowBoss && !dayRun;
    static int RailStart=>X-Radius+80;
    const int RailGap=90;
    static int RightGate=>X+Radius-12;
    // Drop just after the trailing spears have marked the upper rail.
    static int LeftGate=>X-Radius+540;

    static void PrepareDaylight(Player p)
    {
        // Manual by default. Opt in separately to the on-screen rail assist.
        Main.hardMode=p.extraAccessory=true;
        NPC.downedSlimeKing=NPC.downedBoss1=NPC.downedBoss2=NPC.downedBoss3=true;
        NPC.downedMechBoss1=NPC.downedMechBoss2=NPC.downedMechBoss3=NPC.downedMechBossAny=true;
        NPC.downedPlantBoss=NPC.downedGolemBoss=true;
        var pilot=p.GetModPlayer<Fighter>();
        pilot.Stop();
        pilot.CallImps=false;
        pilot.RailAssist=System.IO.File.Exists(System.IO.Path.Combine(dir,"assist.flag"));
        pilot.Departed=pilot.HoldFire=false;
        if(pilot.RailAssist)Log("ASSIST summon steer jump hold-click");
        p.ConsumedManaCrystals=9;
        int[] gear=[ItemID.ShroomiteMask,ItemID.HuntressAltShirt,ItemID.HuntressAltPants,
            ItemID.RangerEmblem,ItemID.AvengerEmblem,ItemID.DestroyerEmblem,ItemID.SniperScope,
            ItemID.ReconScope,ItemID.CelestialStone,ItemID.CelestialShell];
        for(int i=0;i<gear.Length;i++){
            p.armor[i].SetDefaults(gear[i]);
            if(i>=3)p.armor[i].Prefix(PrefixID.Menacing);
        }
        int[] items=[ItemID.XenoStaff,ItemID.ClingerStaff,ItemID.EmpressButterfly,ItemID.ScytheWhip,
            ItemID.RainbowGun,ItemID.RodofDiscord,ItemID.ChainGun,ItemID.FireWhip];
        for(int i=0;i<items.Length;i++)p.inventory[i].SetDefaults(items[i]);
        p.inventory[2].stack=12;
        p.inventory[54].SetDefaults(ItemID.ChlorophyteBullet);
        p.inventory[54].stack=3996;
        p.miscEquips[2].SetDefaults(ItemID.MinecartMech);
        p.unlockedSuperCart=p.enabledSuperCart=true;
        if(!pilot.RailAssist)p.miscEquips[3].SetDefaults(ItemID.WitchBroom);
        p.AddBuff(BuffID.Bewitched,36000);
        foreach(int id in new[]{ItemID.SummoningPotion,ItemID.WrathPotion,ItemID.RagePotion,
            ItemID.SwiftnessPotion,ItemID.Burger,ItemID.AmmoReservationPotion}){
            var potion=new Item(id);
            p.AddBuff(potion.buffType,potion.buffTime);
        }
        int bottom=Y-3,top=bottom-RailGap;
        BuildRail(bottom,RightGate);
        BuildRail(top,LeftGate);
        // A full jump on the return leg can land above a line of spears.
        BuildRail(top-5,-1);
        BuildRail(top-10,-1);
        BuildRail(top-15,-1);
        foreach(int x in new[]{LeftGate,RightGate}){
            foreach(int y in new[]{top,bottom}){
                for(int i=-1;i<=1;i++){
                    var ground=Main.tile[x+i,y+2];
                    ground.HasTile=true;
                    ground.TileType=TileID.Pearlstone;
                }
                WorldGen.PlaceTile(x,y+1,TileID.Teleporter,true,false);
                for(int i=-1;i<=1;i++){
                    var pad=Main.tile[x+i,y+1];
                    pad.RedWire=true;
                    if(!pad.HasTile || pad.TileType!=TileID.Teleporter)Log($"PAD failed {x+i} {y+1}");
                }
            }
            for(int y=top+1;y<=bottom+1;y++){var tile=Main.tile[x,y];tile.RedWire=true;}
        }
    }

    static void BuildRail(int y,int gate)
    {
        // Open ends drop all jump lanes onto the same rail before the down station.
        int first=gate<0?LeftGate+75:X-Radius,last=X+Radius;
        for(int x=first;x<=last;x++){
            int dx=x-RailStart;
            bool trigger=System.Math.Abs(x-gate)<=1;
            var tile=Main.tile[x,y];
            Minecart.PlaceTrack(tile,trigger?1:gate==RightGate && dx is >=6 and <=12?3:0);
            if(trigger)tile.RedWire=true;
        }
        for(int x=first;x<=last;x++)Minecart.FrameTrack(x,y,false,true);
        foreach(int x in new[]{first,last}){
            bool drop=gate<0 && x==first;
            for(int i=0;i<6;i++){
                int frame=Main.tile[x,y].TileFrameX;
                if(drop?!Minecart.DrawBumper(frame) && !Minecart.DrawBouncyBumper(frame):Minecart.DrawBouncyBumper(frame))break;
                Minecart.FrameTrack(x,y,true,true);
            }
            Log($"TRACK {x} {y} frame={Main.tile[x,y].TileFrameX}");
        }
    }

    static void WatchDaylight(Player p)
    {
        if(age==140 && p.GetModPlayer<Fighter>().RailAssist)p.GetModPlayer<Fighter>().CallImps=true;
        if(age==90){
            p.statLife=p.statLifeMax2;
            p.statMana=p.statManaMax2;
            Log($"MANUAL master={Main.masterMode} day={Main.dayTime} hallow={p.ZoneHallow} slots={p.maxMinions} mech={p.UsingSuperCart}");
        }
        int index=NPC.FindFirstNPC(NPCID.HallowBoss);
        if(index<0 && born==0 && !p.dead){WaitForRound();return;}
        if(index>=0){
            var boss=Main.npc[index];
            if(born==0){
                born=age;
                Log($"BOSS {boss.lifeMax} day={Main.dayTime} hallow={p.ZoneHallow} summons={p.slotsMinions}");
            }
            lastHp=boss.life;
            if((age-born)%6==0){
                foreach(var pr in Main.ActiveProjectiles){
                    if(!pr.hostile || pr.damage<=0 || !Fighter.InSight(p,pr))continue;
                    var d=pr.Center-p.Center;
                    Log($"SEEN {pr.type} {d.X:F0} {d.Y:F0} {pr.velocity.X:F1} {pr.velocity.Y:F1} {pr.rotation:F2}");
                }
            }
            if((age-born)%30==0 || p.velocity.Y!=0 && (age-born)%3==0 ||
                p.Center.X/16>RightGate-8 || System.Math.Abs(p.Center.X/16-LeftGate)<8)
                Log($"STATUS {lastHp} cart={p.mount.Cart} vx={p.velocity.X:F1} vy={p.velocity.Y:F1} height={Y*16-p.Center.Y:F0}");
        }
        if(!won && !p.dead && index>=0)return;
        done=true;
        p.GetModPlayer<Fighter>().RailAssist=false;
        Log($"END won={won} day={Main.dayTime} dead={p.dead} hits={hits} remaining={(won?0:lastHp)} ticks={age-born}");
        if(!stay)CloseLab();
    }
}

public partial class Fighter
{
    internal bool RailAssist,Departed,HoldFire;

    void ReleaseLacewing(Player p)
    {
        p.controlUseItem=false;
        // Cast a rainbow through the release point before using the critter.
        if(p.HeldItem.type==ItemID.RainbowGun && p.itemAnimation>0)castLine=true;
        if(p.itemAnimation>0 || p.itemTime>0)return;
        if(!castLine)
        {
            p.selectedItemState.Select(3);
            Aim(p.Center+new Vector2(320,-40));
            p.controlUseItem=p.HeldItem.type==ItemID.RainbowGun && p.releaseUseItem;
            return;
        }
        foreach(var n in Main.ActiveNPCs)
        {
            if(n.type is not (NPCID.EmpressButterfly or NPCID.HallowBoss) || n.hide || n.alpha>=255 || !InSight(p,n))continue;
            if(n.type==NPCID.HallowBoss){summoned=true;return;}
            Strike(p,n,false,true);
            return;
        }
        if(p.inventory[2].type!=ItemID.EmpressButterfly)return;
        p.selectedItemState.Select(2);
        Aim(p.Center+new Vector2(44,-5));
        p.controlUseItem=p.HeldItem.type==ItemID.EmpressButterfly && p.releaseUseItem;
    }

    uint lanceUntil,streamUntil;
    void DayRun(Player p,NPC target)
    {
        if(Lane==0)Lane=1;
        int x=X(p)-origin;
        // A reversal inside the spear fan closes the gap between its rows.
        // Keep the last stretch in reserve until the visible volley clears.
        bool spears=Main.GameUpdateCount<lanceUntil;
        if(x*Lane>ArenaHalf-(spears?14:65))
        {
            Lane=-Lane;
            p.controlDash=p.dashDelay==0 && p.releaseDash && p.eocDash==0;
        }
        dir=Lane;
        // Let her catch up between attacks. Unused runway is worth more
        // than top speed when the boss is already behind the screen.
        float gap=target==null?1000:(p.Center.X-target.Center.X)*Lane;
        float pace=MathHelper.Clamp(12+(700-gap)*.013f,10.6f,19);
        bool sprint=flightThreats.Count>0 || seen==0 || spears;
        bool run=sprint || p.velocity.X*dir<pace;
        p.controlLeft=dir<0 && run;
        p.controlRight=dir>0 && run;
        // The fan has a single horizontal spear. The later barrage sends a
        // whole row down the same lane: stay above it until the tail passes.
        int following=0;
        foreach(var h in flightThreats)
            if(h.v.X*Lane>38 && System.Math.Abs(h.v.Y)<1 && h.d.X*Lane<0 &&
               ++following==2){streamUntil=Main.GameUpdateCount+24;break;}
        if(p.jump>0 && p.velocity.Y<0){p.controlJump=true;return;}
        if(Main.GameUpdateCount<streamUntil && p.Bottom.Y<(floor+1)*16-45 && p.wingTime>0)
        {
            p.controlJump=true;
            p.controlDown=p.Bottom.Y<(floor+1)*16-110;
            return;
        }
        if(!p.releaseJump || p.velocity.Y!=0)return;
        foreach(var h in flightThreats)
        {
            if(h.v.LengthSquared()>37*37)
            {
                // Jump only if a launched spear crosses the running lane.
                // Losing asphalt speed on takeoff brings the impact forward.
                float time=h.d.X/(p.velocity.X-h.v.X);
                if(time>3 && time<17 && System.Math.Abs(h.d.Y+h.v.Y*time)<37)
                {p.controlJump=true;return;}
                continue;
            }
            for(int t=5;t<=22;t++)
            {
                var d=h.d+(h.v-p.velocity)*t;
                if(System.Math.Abs(d.X)>h.w+8 || System.Math.Abs(d.Y)>h.h+4)continue;
                if(d.Y>=-12 || h.v.Y>0){p.controlJump=true;return;}
            }
        }
    }

    void Rail(Player p)
    {
        // Manually board the flat start before releasing the lacewing.
        // Assist begins only on a visible spawn. The player picks the gun and aims.
        if(!p.mount.Cart)return;
        if(!Departed){
            foreach(var n in Main.ActiveNPCs)
                if(n.type==NPCID.HallowBoss && n.alpha<255 && !n.hide && InSight(p,n)){Departed=true;break;}
            if(!Departed)return;
        }
        if(p.HeldItem.type!=ItemID.ChainGun || Main.playerInventory)HoldFire=false;
        else if(!p.mouseInterface && p.controlUseItem)HoldFire=true;
        if(HoldFire && !p.mouseInterface)p.controlUseItem=true;
        if(System.Math.Abs(p.velocity.X)<20f){
            if(p.velocity.X<0)p.controlLeft=true;
            else p.controlRight=true;
        }
        if(p.jump>0 && p.velocity.Y<0){p.controlJump=true;return;}
        if(p.velocity.Y!=0 || !p.releaseJump)return;
        foreach(var pr in Main.ActiveProjectiles){
            if(!pr.hostile || pr.damage<=0 || pr.alpha>=255 || !InSight(p,pr))continue;
            var d=pr.Center-p.Center;
            var v=pr.velocity*(pr.extraUpdates+1)-p.velocity;
            if(pr.type==ProjectileID.FairyQueenLance && pr.velocity.LengthSquared()<1)continue;
            for(int t=6;t<=18;t+=2){
                var offset=d+v*t;
                if(MathHelper.Distance(offset.X,0)>pr.width/2+16 || MathHelper.Distance(offset.Y,0)>pr.height/2+24)continue;
                if(offset.Y>=-14 || v.Y>0){p.controlJump=true;return;}
            }
        }
    }
}
