using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace BossLab;

public partial class Trial
{
    static bool Hard=>type is NPCID.QueenSlimeBoss or NPCID.TheDestroyer || !Manual && Fighter.Hunt(type);
    static int burst;
    const int depth=41;
    internal const int Circuit=8;
    static void BuildCircuit()
    {
        void Brick(int x,int y)
        {
            var tile=Main.tile[x,y];
            tile.HasTile=true;
            tile.TileType=TileID.BlueDungeonBrick;
        }
        // House walls over the runway exclude searches starting above Scout.
        for(int x=X-19;x<X;x++)
        {
            if(x<X-1)Brick(x,Y);
            for(int y=Y-57;y<=Y-40;y++)
            {
                var tile=Main.tile[x,y];
                tile.WallType=WallID.Glass;
            }
        }
        Brick(X,Y+depth);
        int style=new Item(ItemID.GrayPressurePlate).placeStyle;
        // At a standing start the runner accelerates between each pair of plates.
        int[] steps=[2,4,7,11];
        for(int i=0;i<steps.Length;i++)
        {
            int plate=X-steps[i];
            int tx=X+(i%2==0?6:-6), ty=Y+depth+(i<2?4:-7);
            Brick(tx,ty+1);
            for(int y=Y-56;y<=ty;y++)
            {
                var tile=Main.tile[tx,y];
                tile.WallType=WallID.Wood;
            }
            WorldGen.PlaceTile(plate,Y-1,TileID.PressurePlates,true,false,-1,style);
            WorldGen.PlaceTile(tx,ty,TileID.Explosives,true,false);
            void Connect(int x,int y)
            {
                var tile=Main.tile[x,y];
                switch(i)
                {
                    case 0:tile.RedWire=true;break;
                    case 1:tile.BlueWire=true;break;
                    case 2:tile.GreenWire=true;break;
                    case 3:tile.YellowWire=true;break;
                }
            }
            // Route under each pair. Passing through the other tile fires both.
            for(int y=Y-1;y<=ty+1;y++)Connect(plate,y);
            for(int x=Math.Min(plate,tx);x<=Math.Max(plate,tx);x++)Connect(x,ty+1);
            Connect(tx,ty);
            Log($"BOARD {plate-X} {tx-X} {ty-Y} {Main.tile[plate,Y-1].TileType} {Main.tile[tx,ty].TileType}");
        }
    }
    static int lastTag;
    static void HardGear(Player p)
    {
        lastTag=-1;
        bool typhoon=skullKit=="typhoon";
        bool arc=skullKit is "arc" or "crit";
        bool spellKit=arc || skullKit is "hallowed" or "trident" or "rainbow" or "typhoon" or "spectre" or "lunar";
        bool swap=loadouts && skullKit=="hallowed";
        bool mage=skullKit=="mage" || spellKit,hybrid=skullKit is "hybrid" or "adamantite";
        bool triple=skullKit=="triple";
        p.ConsumedManaCrystals=9;
        // Slots 3..9 include the Demon Heart and Master accessory slots.
        int[] gear=mage?
            [ItemID.AdamantiteHeadgear,ItemID.AdamantiteBreastplate,ItemID.AdamantiteLeggings,
             ItemID.FrozenWings,ItemID.AmphibianBoots,burst>=0?ItemID.CobaltShield:ItemID.Magiluminescence,ItemID.SorcererEmblem,
             ItemID.MagnetFlower,ItemID.SharkToothNecklace,ItemID.StingerNecklace]:
            [ItemID.SpiderMask,ItemID.SpiderBreastplate,ItemID.SpiderGreaves,
             ItemID.FrozenWings,ItemID.AmphibianBoots,ItemID.Magiluminescence,ItemID.SummonerEmblem,
             ItemID.PygmyNecklace,ItemID.WickedClaws,triple?ItemID.SilverBracer:ItemID.SnakeBand];
        if(Fighter.Hunt(type))gear[5]=ItemID.EoCShield;
        if(type==NPCID.Spazmatism && !triple)gear[9]=ItemID.Magiluminescence;
        if(hybrid)gear[9]=ItemID.MagnetFlower;
        if(spellKit)
        {
            bool spectre=skullKit is "spectre" or "arc";
            gear[0]=spectre?ItemID.SpectreMask:ItemID.HallowedHeadgear;
            gear[1]=spectre?ItemID.SpectreRobe:ItemID.HallowedPlateMail;
            gear[2]=spectre?ItemID.SpectrePants:ItemID.HallowedGreaves;
            if(typhoon)gear[3]=ItemID.FishronWings;
            else if(NPC.downedGolemBoss)gear[3]=ItemID.SteampunkWings;
            if(NPC.downedGolemBoss)gear[8]=ItemID.DestroyerEmblem;
            if(arc || skullKit=="lunar")
            {
                gear[3]=ItemID.BetsyWings;
                gear[4]=ItemID.RestorationShield;
                if(!marathon || humanMoon)gear[5]=ItemID.MysticArtsSash;
                gear[7]=ItemID.ArcaneFlower;
            }
            if(skullKit=="crit")
            {
                gear[0]=ItemID.TitaniumHeadgear;
                gear[1]=ItemID.SpectreRobe;
                gear[2]=ItemID.ApprenticeAltPants;
            }
            if(type!=NPCID.SkeletronPrime)gear[9]=ItemID.CelestialEmblem;
            if(type==NPCID.MoonLordCore && System.IO.File.Exists(System.IO.Path.Combine(dir,"boots.flag")))
            {
                gear[6]=ItemID.TerrasparkBoots;
                Log("BOOTS moon");
            }
            if(swap)gear[8]=ItemID.PygmyNecklace;
            if(Pillar && skullKit=="spectre")
            {
                gear[0]=ItemID.SpectreHood;
                gear[1]=ItemID.SpectreRobe;
                gear[2]=ItemID.SpectrePants;
                gear[8]=ItemID.FrozenShield;
            }
        }
        if(skullKit=="adamantite")
        {
            gear[0]=ItemID.AdamantiteHeadgear;
            gear[1]=ItemID.AdamantiteBreastplate;
            gear[2]=ItemID.AdamantiteLeggings;
        }
        if(dayRun)
        {
            gear[3]=ItemID.BetsyWings;
            gear[4]=ItemID.TerrasparkBoots;
            gear[5]=ItemID.EoCShield;
            gear[7]=ItemID.ArcaneFlower;
        }
        for(int i=0;i<gear.Length;i++)
        {
            var item=p.armor[i];
            item.SetDefaults(gear[i]);
            if(i>=3)item.Prefix(mage?PrefixID.Lucky:PrefixID.Menacing);
            Log($"EQUIP {i} {item.AffixName()}");
        }
        p.GetModPlayer<Fighter>().DressForWhip=swap;
        if(skullKit=="arc")
        {
            for(int i=1;i<gear.Length;i++)p.armor[i].favorited=true;
            p.Loadouts[1].Armor[0].SetDefaults(ItemID.SpectreHood);
            p.Loadouts[2].Armor[0].SetDefaults(ItemID.TitaniumHeadgear);
            p.Loadouts[2].Armor[2].SetDefaults(ItemID.ApprenticeAltPants);
            Log("TRIO");
            loadouts=true;
        }
        if(swap)
        {
            int[] whip=[ItemID.SpiderMask,ItemID.SpiderBreastplate,ItemID.SpiderGreaves,
                gear[3],gear[4],gear[5],ItemID.SummonerEmblem,ItemID.WickedClaws,ItemID.PygmyNecklace,ItemID.PowerGlove];
            for(int i=0;i<whip.Length;i++)
            {
                if(gear[i]==whip[i])
                {
                    // Vanilla shares favourites into empty matching slots.
                    p.armor[i].favorited=true;
                    Log($"SHARE {i} {gear[i]}");
                    continue;
                }
                var piece=p.Loadouts[1].Armor[i];
                piece.SetDefaults(whip[i]);
                if(i>=3)piece.Prefix(PrefixID.Menacing);
                Log($"SECOND {i} {piece.AffixName()}");
            }
            mage=false;hybrid=true;
        }
        p.inventory[0].SetDefaults(!mage?ItemID.FireWhip:type==NPCID.TheDestroyer?ItemID.CrystalVileShard:ItemID.SkyFracture);
        if(typhoon)p.inventory[0].SetDefaults(ItemID.RazorbladeTyphoon);
        if(skullKit is "trident" or "rainbow")p.inventory[0].SetDefaults(ItemID.UnholyTrident);
        if(skullKit=="rainbow")
        {
            p.inventory[7].SetDefaults(ItemID.RainbowRod);
            p.inventory[7].Prefix(PrefixID.Mythical);
        }
        if(skullKit=="spectre")p.inventory[0].SetDefaults(type==NPCID.CultistBoss?ItemID.HeatRay:ItemID.SpectreStaff);
        if(skullKit=="lunar")p.inventory[0].SetDefaults(ItemID.NebulaBlaze);
        if(arc)p.inventory[0].SetDefaults(ItemID.ArcSurge);
        if(dayRun || type==NPCID.CultistBoss && arc)
            p.inventory[0].Prefix(PrefixID.Mythical);
        if(spellKit && !typhoon)
        {
            p.inventory[11].SetDefaults(type==NPCID.MoonLordCore?ItemID.SuperHealingPotion:ItemID.GreaterHealingPotion);
            p.inventory[11].stack=6;
        }
        p.inventory[1].SetDefaults(mage||hybrid||triple||skullKit=="bat"?ItemID.SanguineStaff:ItemID.AbigailsFlower);
        if(SyncMoon)
        {
            p.inventory[1].TurnToAir();
            if(skullKit=="lunar")p.inventory[7].SetDefaults(ItemID.ArcSurge);
            Log("SYNC");
        }
        p.inventory[3].SetDefaults(mage?ItemID.NimbusRod:ItemID.CoolWhip);
        if(dayRun)p.inventory[3].SetDefaults(ItemID.RainbowGun);
        if(triple)p.inventory[4].SetDefaults(ItemID.ThornWhip);
        if(mage || hybrid)
        {
            if(hybrid)p.inventory[5].SetDefaults(ItemID.SkyFracture);
            else p.inventory[4].SetDefaults(ItemID.ClingerStaff);
            if(skullKit is "trident" or "rainbow" || type is NPCID.DukeFishron or NPCID.SkeletronPrime)
                p.inventory[hybrid?5:0].Prefix(PrefixID.Mythical);
            p.inventory[10].SetDefaults(ItemID.GreaterManaPotion);
            p.inventory[10].stack=spellKit?100:hybrid?60:40;
            p.AddBuff(BuffID.Clairvoyance,36000);
            p.AddBuff(BuffID.MagicPower,14400);
            p.AddBuff(BuffID.ManaRegeneration,28800);
        }
        p.AddBuff(BuffID.Bewitched,36000);
        foreach(int id in new[]{ItemID.SummoningPotion,ItemID.WrathPotion,ItemID.RagePotion,ItemID.IronskinPotion,
            ItemID.RegenerationPotion,ItemID.SwiftnessPotion,ItemID.Burger,ItemID.LifeforcePotion,ItemID.FlaskofIchor})
        {
            var potion=new Item(id);
            p.AddBuff(potion.buffType,potion.buffTime);
        }
        p.GetModPlayer<Fighter>().SwitchWhips=skullKit=="switch";
        p.GetModPlayer<Fighter>().Perch=burst;
        if(burst>=0)
        {
            p.inventory[5].SetDefaults(ItemID.CrimsonRod);
            if(burst is >0 and <Circuit){p.inventory[6].SetDefaults(ItemID.StickyDynamite);p.inventory[6].stack=13;}
        }
        Log($"KIT {skullKit} {p.inventory[0].Name} {p.inventory[1].Name} {p.inventory[3].Name}");
        if(spellKit)Log($"SPELL {p.inventory[swap?5:0].shoot} {swap}");
        previousHeal=p.inventory[11].stack;
        protectedByHoly=false;
    }

    static int previousHeal;
    static bool protectedByHoly;
    // Referee only. Tag state and out-of-sight positions never feed the driver.
    static void RecordHard(Player p,NPC boss)
    {
        if(p.inventory[11].stack<previousHeal)Log($"MEND {p.statLife} {p.inventory[11].stack}");
        previousHeal=p.inventory[11].stack;
        if(protectedByHoly && !p.shadowDodge && p.immuneTime>0)Log($"EVADE {p.immuneTime}");
        protectedByHoly=p.shadowDodge;
        int tags=(p.TagEffectStack.IsNPCTagged(ItemID.FireWhip,boss.whoAmI)?1:0) |
                 (p.TagEffectStack.IsNPCTagged(ItemID.CoolWhip,boss.whoAmI)?2:0) |
                 (skullKit=="triple" && p.TagEffectStack.IsNPCTagged(ItemID.ThornWhip,boss.whoAmI)?4:0);
        if(tags!=lastTag){Log($"TAGS {tags}");lastTag=tags;}
        if(age%12==0 && skullKit=="triple")Log($"BOOST {Fighter.BuffLeft(p,BuffID.ThornWhipPlayerBuff)} {Fighter.BuffLeft(p,BuffID.CoolWhipPlayerBuff)}");
        if(age%12==0)Log($"FLY {p.wingTime:F0} {p.HeldItem.type} {p.slotsMinions}");
        if(skullKit=="arc" && age%30==0)
            Log($"ARCSET {p.CurrentLoadoutIndex} {p.GetWeaponCrit(p.inventory[0])} {p.GetWeaponDamage(p.inventory[0])} {p.statDefense} {p.moonLeech}");
        if(type==NPCID.MoonLordCore && age%12==0)
            Log($"AIR {p.GetModPlayer<Fighter>().MoonMove} {p.wingTime:F0} {p.velocity.X:F1} {p.velocity.Y:F1}");
        if(type==NPCID.MoonLordCore && age%12==0)
            foreach(var n in Main.ActiveNPCs)
                if(n.type is NPCID.MoonLordHead or NPCID.MoonLordHand or NPCID.MoonLordCore)
                    Log($"MOON {n.type} {n.whoAmI} {n.life} {n.Center.X-p.Center.X:F0} {n.Center.Y-p.Center.Y:F0} {n.frame.Y} {n.dontTakeDamage} {Fighter.InSight(p,n) && !RecordNPC.Hidden(n) && n.alpha<255}");
        if(type==NPCID.CultistBoss && age%30==0)
        {
            var pilot=p.GetModPlayer<Fighter>();
            Log($"MASK {pilot.Glints} {pilot.Blanks} {pilot.Blocked}");
        }
        if(type==NPCID.DukeFishron && age%4==0)
        {
            var driver=p.GetModPlayer<Fighter>();
            Log($"SURF {driver.DukePlan} {driver.Lane} {p.dashDelay} {p.wingTime:F0}");
        }
        if(type==NPCID.QueenSlimeBoss && age%4==0)
        {
            var bot=p.GetModPlayer<Fighter>();
            Log($"PLAN {bot.Rebounds} {bot.VolleyIn} {bot.FollowIn} {bot.Lane} {bot.Sweep} {bot.DodgingSlam}"+(bot.DodgeQueen?$" {bot.Previews} {bot.ChangedRoute} {bot.Edge}":""));
        }
        if(type==NPCID.TheDestroyer && age%4==0)
        {
            var parts=new System.Text.StringBuilder();
            foreach(var n in Main.ActiveNPCs)
                if(n.type is NPCID.TheDestroyerBody or NPCID.TheDestroyerTail && Vector2.DistanceSquared(n.Center,p.Center)<900*900)
                    parts.Append($" {n.whoAmI} {n.Center.X-p.Center.X:F0} {n.Center.Y-p.Center.Y:F0}");
            if(parts.Length>0)Log("COIL"+parts);
        }
    }
}

public partial class Fighter
{
    internal bool SwitchWhips,DodgeQueen,DressForWhip;
    internal int ArenaHalf,Edge;
    internal int Perch;
    int casting;
    bool raised,queenFlying;
    bool Barrage(Player p)
    {
        p.controlUseItem=p.controlLeft=p.controlRight=p.controlJump=p.controlDown=false;
        if(casting==1 && !raised)
        {
            p.controlJump=p.Bottom.Y>(floor-43)*16 && p.wingTime>0;
            if(p.Bottom.Y<(floor-42)*16)raised=true;
            return true;
        }
        if(casting==1 && p.velocity.Y!=0)return true;
        bool ready=casting>=4;
        if(ready && Perch==Trial.Circuit)return false;
        if(ready && !summoned && (Perch==0 || p.inventory[6].stack<=13-Perch))return false;
        if(summoned && (Perch==0 || p.inventory[6].stack<=6 || p.inventory[6].IsAir || Main.GameUpdateCount-fightAt>750))return false;
        if(p.itemAnimation>0 || p.itemTime>0 || !p.releaseUseItem)return true;
        int slot=casting switch{0=>4,1=>5,2 or 3=>3,_=>6};
        p.selectedItemState.Select(slot);
        if(p.HeldItem.type!=p.inventory[slot].type)return true;
        Aim(p.Center+new Vector2(0,slot==6?240:slot==4?-50:slot==5?125:casting==2?175:230));
        p.controlUseItem=true;
        casting++;
        return true;
    }
    internal static int BuffLeft(Player p,int id)
    {
        int i=p.FindBuffIndex(id);
        return i<0?0:p.buffTime[i];
    }
    uint iceAt,rainAt,flameAt,thornAt;
    int climb,slamDir;
    uint slamUntil;
    void ResetFlight()
    {
        Glints=Blanks=Blocked=0;
        maskAt=0;
        arcDirection=Vector2.Zero;
        arcHits.Clear();
        ResetMoon();
        lanceUntil=streamUntil=0;
        arcChanged=0;
        boltSeen=0;
        hookedFish=castLine=false;
        flowerOpen=false;
        duke=default;
        fireSeen=greenSeen=peelUntil=0;
        greenRush=redRush=default;
        orbit=spinFrames=sprayDir=0;
        shipAt=0;
        climb=casting=0;raised=queenFlying=false;iceAt=rainAt=flameAt=thornAt=slamUntil=0;
        gelHistory.Clear();
        choiceAt=lastCue=rest=0;
        Lane=VolleyIn=FollowIn=Sweep=Edge=0;
        lockedGel=false;
    }

    // Compare nine short routes. The same falling gel can miss a running player
    // and hit a rising one. Test it against each path, not just current velocity.
    readonly System.Collections.Generic.List<(Vector2 d,Vector2 v,float g,float w,float h,int from,int to)> flightThreats=new();
    readonly System.Collections.Generic.Dictionary<int,(uint at,Vector2 pos,float vy,int bounces)> gelHistory=new();
    internal int Rebounds;
    int Horizon=>DodgeQueen?54:36;
    void TrackGel(Player p,Projectile pr)
    {
        uint now=Main.GameUpdateCount;
        var speed=pr.velocity;
        int used=0;
        if(gelHistory.TryGetValue(pr.whoAmI,out var last) && now-last.at==1 && Vector2.DistanceSquared(pr.Center,last.pos)<24*24)
            used=last.bounces+(last.vy>1 && speed.Y<0?1:0);
        gelHistory[pr.whoAmI]=(now,pr.Center,speed.Y,used);
        int remaining=(pr.type==926?1:2)-used;
        // The ground Scout started on is solid. The platforms above it let gel through.
        float ground=(floor+1)*16-p.Center.Y-pr.height/2;
        var start=pr.Center-p.Center;
        float y=start.Y,vy=speed.Y;
        int from=0;
        for(int tick=1;tick<=Horizon;tick++)
        {
            vy+=.15f;
            if(vy>0 && y+vy>ground)
            {
                flightThreats.Add((start,speed,.15f,pr.width/2+12,pr.height/2+23,from,tick-1));
                if(remaining--<=0 || vy<=1)return;
                vy*=-.95f;
                Rebounds++;
                y+=vy;
                from=tick;
                start=new Vector2(pr.Center.X-p.Center.X+speed.X*tick,y);
                speed.Y=vy;
            }
            else y+=vy;
        }
        flightThreats.Add((start,speed,.15f,pr.width/2+12,pr.height/2+23,from,Horizon));
    }
    internal int VolleyIn,FollowIn,Lane,Sweep,Previews,ChangedRoute;
    internal int DodgingSlam=>Main.GameUpdateCount<slamUntil?slamDir:0;
    int choiceAt,lastCue,rest;
    bool lockedGel;

    // Re-anchor on visible bursts and impacts, never on hidden attack timers.
    // A grounded Queen can also jump or teleport. Only preview a fan if she stays put.
    void ReadQueen(Player p,NPC boss,bool burst,bool impact)
    {
        int now=(int)Main.GameUpdateCount;
        if(!queenFlying && boss!=null && boss.life*2<=boss.lifeMax)
        {
            queenFlying=true;
            choiceAt=now+121;
            lastCue=now;
            slamUntil=0;
        }
        if((impact||burst) && now-lastCue>60)
        {
            lastCue=now;
            choiceAt=now+(queenFlying?121:61);
            rest=0;
            lockedGel=false;
        }
        VolleyIn=FollowIn=0;
        if(!queenFlying)
        {
            rest=boss!=null && boss.velocity.Y==0 && Math.Abs(boss.velocity.X)<.5f?rest+1:0;
            if(rest<65)return;
            if(choiceAt<=0 || now-choiceAt>65)choiceAt=now+61-rest;
        }
        if(queenFlying && now>choiceAt+61 && now-lastCue<365)
        {
            // The volley can happen off screen. Keep the next beat tentatively.
            choiceAt+=181;
            lockedGel=false;
        }
        if(now>choiceAt+61){choiceAt=0;lockedGel=false;return;}
        if(choiceAt<=0)return;
        int wait=choiceAt-now;
        if(wait==0 && boss!=null)
            lockedGel=queenFlying && (Math.Abs(boss.Center.X-p.Center.X)>250 || p.Bottom.Y<boss.Bottom.Y);
        VolleyIn=wait+60;
        // Second volley if the first is a fan. A visible slam resets both windows.
        FollowIn=VolleyIn+(queenFlying?181:121);
        if(boss==null || VolleyIn<1 || VolleyIn>36)return;
        Vector2 release=boss.Center-p.Center+boss.velocity*VolleyIn;
        for(int i=0;i<(queenFlying?10:6);i++)
        {
            var v=new Vector2(9,0).RotatedBy(-i*MathHelper.TwoPi/10);
            flightThreats.Add((release,v,.15f,18,29,VolleyIn,36));
        }
    }

    // Shooters can fire the instant they land. Only preview the first shot,
    // using the falling slime and a visible foothold, never its attack timer.
    void PreviewLanding(Player p,NPC add)
    {
        if(add.type is not (NPCID.QueenSlimeMinionBlue or NPCID.QueenSlimeMinionPink) || add.velocity.Y<=0)return;
        var foot=add.Bottom;
        var v=add.velocity;
        for(int t=1;t<=14;t++)
        {
            v.Y=Math.Min(10,v.Y+.3f);
            foot+=v;
            var cell=foot.ToTileCoordinates();
            if(!Visible(p,cell.X,cell.Y-1) || !IsGround(cell.X,cell.Y))continue;
            var d=new Vector2(foot.X,cell.Y*16-add.height/2)-p.Center;
            float range=d.Length();
            if(add.type==NPCID.QueenSlimeMinionPink)
            {
                var shot=(p.velocity*t-d-new Vector2(0,100)).SafeNormalize(-Vector2.UnitY);
                flightThreats.Add((d,shot*(range>250?11.25f:9),.15f,19,30,t,36));
            }
            else for(int i=-1;i<=1;i++)
                flightThreats.Add((d,Vector2.Normalize(new Vector2(i,-4))*(range>250?9:6),.15f,15,26,t,36));
            return;
        }
    }

    // From the end of a route, see if coasting or lifting still leaves an
    // exit through the next wave. Replan every tick instead of locking it in.
    float ExitRisk(Vector2 pos,Vector2 speed,float platform,bool canLift,int known)
    {
        float coast=0,rise=0;
        float up=pos.Y,vy=pos.Y==platform?-6.2f:speed.Y;
        for(int t=37;t<=54;t++)
        {
            pos.X+=speed.X;
            speed.Y=Math.Min(10,speed.Y+.4f);
            pos.Y=Math.Min(platform,pos.Y+speed.Y);
            vy=Math.Max(-8.6f,vy-(vy>0?.62f:.22f));
            up=Math.Min(platform,up+vy);
            if(t%3!=0)continue;
            for(int k=0;k<known;k++)
            {
                var h=flightThreats[k];
                if(t<h.from || t>h.to)continue;
                int dt=t-h.from;
                var d=h.d+h.v*dt;
                d.Y+=h.g*dt*(dt+1)*.5f;
                float dx=Math.Abs(d.X-pos.X)-h.w;
                if(dx>30)continue;
                coast=Math.Max(coast,30-Math.Max(dx,Math.Abs(d.Y-pos.Y)-h.h));
                rise=Math.Max(rise,30-Math.Max(dx,Math.Abs(d.Y-up)-h.h));
            }
        }
        return Math.Min(100,2*(canLift?Math.Min(coast,rise):coast));
    }

    void FlightPath(Player p,NPC boss,bool worm,int known)
    {
        int x=X(p)-origin;
        int y=Feet(p);
        bool ground=p.velocity.Y==0 && IsGround(X(p),y+1);
        float top=floor*16-p.Bottom.Y;
        float platform=999;
        for(int j=0;j<=18;j++)
            if(Visible(p,X(p),y+j) && IsGround(X(p),y+j+1))
            { platform=(y+j+1)*16-p.Bottom.Y;break; }
        if(ground)platform=0;
        float best=float.MaxValue,shortBest=float.MaxValue;
        int move=0,lift=0,shortMove=0,shortLift=0;
        int away=dir!=0?dir:p.direction;
        if(queenFlying && boss!=null && Math.Abs(boss.Center.X-p.Center.X)>68)
            away=p.Center.X>boss.Center.X?1:-1;
        if(Lane==0)Lane=away;
        bool evadeDrop=false;
        if(!worm)
        {
            // Leave room to keep running through the following attack. Turn early
            // only if the visible Queen is safely above or below the crossing.
            float runway=(ArenaHalf-15-Lane*x)*16;
            bool crossing=boss!=null && Math.Abs(p.Center.Y-boss.Center.Y)>176 && boss.velocity.Y<3;
            if(runway<245 || (crossing && FollowIn>0 && runway<FollowIn*5 && VolleyIn>60))
                Lane=x>0?-1:1;
            else if(queenFlying && boss!=null && Math.Abs(boss.Center.X-p.Center.X)>120 &&
                    Math.Abs(x)<ArenaHalf-63 && Math.Abs(p.Center.Y-boss.Center.Y)<155)Lane=away;
            if(queenFlying && boss!=null && VolleyIn is >=56 and <=104 &&
                p.Center.Y-boss.Center.Y>145 && Math.Abs(boss.Center.X-p.Center.X)<360)
            {
                // At commitment her horizontal speed bleeds off in a few ticks.
                // If she is overtaking us, the side she is on now is misleading.
                int lead=Math.Clamp(VolleyIn-60,0,36);
                float landing=boss.Center.X-p.Center.X+boss.velocity.X*(lead+4);
                int escape=Math.Abs(landing)>65?-Math.Sign(landing):Lane;
                if(escape*x<(DodgeQueen?ArenaHalf+5:115))
                {
                    Lane=escape;
                    evadeDrop=true;
                }
            }
            if(queenFlying)away=Lane;
        }
        if(!worm && Math.Abs(x)>ArenaHalf-31)away=x>0?-1:1;
        // A shrinking grounded Queen is about to teleport. Start the jump
        // while her old position is still visible, even if she is far away.
        if(DodgeQueen && !queenFlying && boss!=null && boss.width<94 && boss.velocity.Y==0 &&
           ground && Main.GameUpdateCount>=slamUntil)
        {
            slamDir=Math.Abs(x)>ArenaHalf-50?-Math.Sign(x):Lane;
            slamUntil=Main.GameUpdateCount+42;
        }
        // Her leap before a smash is much faster than an ordinary hop.
        // Start running at takeoff. Waiting for the descent loses the first 30 frames.
        if(!worm && !queenFlying && boss!=null && boss.velocity.Y<0 &&
           boss.velocity.LengthSquared()>15*15 && Main.GameUpdateCount>=slamUntil)
        {
            // If she came into view mid-leap, estimate how long she has already
            // been rising from the decay of her vertical speed. Then she brakes.
            float dx=boss.Center.X-p.Center.X;
            float travel=34;
            if(DodgeQueen)
            {
                float initial=MathF.Sqrt(Math.Max(1,400-boss.velocity.X*boss.velocity.X));
                float elapsed=Math.Clamp(MathF.Log(-boss.velocity.Y/initial)/MathF.Log(.95f),0,30);
                travel-=elapsed;
            }
            float landing=dx+boss.velocity.X*travel;
            slamDir=Math.Abs(landing)>80?-Math.Sign(landing):Math.Abs(p.velocity.X)>2?Math.Sign(p.velocity.X):x>0?-1:1;
            if(DodgeQueen && Math.Abs(landing)<95 && Math.Abs(dx)>90 && Math.Abs(p.velocity.X)<3)slamDir=-Math.Sign(dx);
            if(Math.Abs(x)>(DodgeQueen?ArenaHalf+5:120))slamDir=x>0?-1:1;
            slamUntil=Main.GameUpdateCount+97;
            Lane=slamDir;
        }
        if(!worm && boss!=null && Main.GameUpdateCount+32>=slamUntil &&
           boss.Center.Y<p.Center.Y+40 && boss.velocity.Y>.6f &&
           Math.Abs(boss.velocity.X)<2.4f && Math.Abs(boss.Center.X-p.Center.X)<330)
        {
            slamDir=p.Center.X>boss.Center.X?1:-1;
            if(Math.Abs(p.Center.X-boss.Center.X)<56 && Math.Abs(p.velocity.X)>2)slamDir=Math.Sign(p.velocity.X);
            slamUntil=Main.GameUpdateCount+32;
        }
        // The raised platform ends before the ground. Borrow a few tiles during
        // a dive, then turn back when we can cross above or below the Queen.
        int sideOut=Math.Sign(x);
        float edgeLimit=(ArenaHalf+(ground || p.wingTime>=40?10:5))*16;
        float outward=Math.Max(0,p.velocity.X*sideOut);
        bool brake=DodgeQueen && Math.Abs(x)*16+outward*outward/.6f+16>=edgeLimit;
        Edge=0;
        if(DodgeQueen && Math.Abs(x)>=ArenaHalf-(queenFlying?38:55))
        {
            var d=boss==null?Vector2.Zero:boss.Center-p.Center;
            bool diving=evadeDrop && Lane==sideOut || Main.GameUpdateCount<slamUntil && slamDir==sideOut;
            bool blocked=boss!=null && d.X*sideOut<0 && Math.Abs(d.X)<460 &&
                (Math.Abs(d.Y)<155 || Math.Abs(d.Y+16*(boss.velocity.Y-p.velocity.Y))<140);
            if(brake || !(diving || blocked))
            {
                Edge=-1;
                Lane=away=-sideOut;
            }
            else
            {
                Edge=1;
                Lane=away=sideOut;
            }
        }
        // A late glimpse of a leap from below can leave less time than it takes
        // to brake. Stop descending while there is still room above the impact.
        bool risingBelow=DodgeQueen && !queenFlying && boss!=null && boss.velocity.Y<0 &&
            boss.Center.Y>p.Center.Y+155 && Math.Abs(boss.Center.X-p.Center.X)<265 && p.velocity.Y>3;
        float range=queenFlying?290:p.inventory[0].type==ItemID.FireWhip?182:305;
        Span<Vector2> path=stackalloc Vector2[12];
        for(int steer=-1;steer<=1;steer++)for(int thrust=-1;thrust<=1;thrust++)
        {
            if(thrust<0 && (!ground || y>=floor-2) || thrust>0 && (!ground && p.wingTime<1 || top>1190))continue;
            if(brake && steer!=-sideOut)continue;
            Vector2 pos=default, speed=p.velocity;
            float score=0;
            if(steer!=dir)score+=6;
            if(thrust!=climb)score+=5;
            if(thrust>0)score+=5+Math.Max(0,top-620)*.16f;
            if(risingBelow && thrust<=0)score+=225;
            float support=platform;
            for(int t=1;t<=36;t++)
            {
                float accel=worm || ground ? .32f : steer==0 ? .13f : steer*speed.X<0 ? .40f : .16f;
                if(DodgeQueen && ground && thrust==0 && steer*speed.X>=0 && steer!=0)accel=.235f;
                speed.X+=Math.Clamp(steer*6.8f-speed.X,-accel,accel);
                if(thrust>0 && t<=21 && (ground || t<p.wingTime))
                {
                    if(ground && t<=16)speed.Y=-6.2f;
                    else
                    {
                        float liftRate=worm ? (speed.Y>0?1.1f:.52f) : (speed.Y>0?.62f:.22f);
                        speed.Y=Math.Max(-8.6f,speed.Y-liftRate);
                    }
                }
                else speed.Y=Math.Min(10,speed.Y+.4f);
                pos+=speed;
                if(Edge!=0 && Math.Abs(x*16+pos.X)>(ArenaHalf+1)*16)support=top;
                if(thrust>=0 && pos.Y>=support && speed.Y>0){speed.Y=0;pos.Y=support;}
                if(t%3==0)path[t/3-1]=pos;
            }
            for(int k=0;k<flightThreats.Count;k++)
            {
                var h=flightThreats[k];
                float worst=0;
                // Leave the column before a slow falling shot reaches head height.
                // A last-second jump closes the gap and gives up the ground turn.
                bool overhead=DodgeQueen && !queenFlying && ground && k<known && h.from==0 &&
                    h.g==.15f && h.d.Y< -30 && h.v.Y>0 && Math.Abs(h.v.X)<4;
                int end=Math.Min(36,h.to);
                for(int t=Math.Max(3,(h.from+2)/3*3);t<=end;t+=3)
                {
                    int elapsed=t-h.from;
                    var d=h.d+h.v*elapsed-path[t/3-1];
                    d.Y+=h.g*elapsed*(elapsed+1)*.5f;
                    float gap=Math.Max(Math.Abs(d.X)-h.w,Math.Abs(d.Y)-h.h);
                    float risk=gap<5?220+Math.Min(65,5-gap)*4:Math.Max(0,57-gap)*1.5f;
                    if(overhead && gap<20)risk+=Math.Min(300,(20-gap)*12)+(thrust>0?115:0);
                    if(!worm && gap<3 && t<=15)risk+=420;
                    // When falling into a rising gel, leave its column before trying to brake.
                    if(!worm && h.g==.15f && p.velocity.Y>5 && h.v.Y<0 && gap<10 && t<=25)
                        risk+=340;
                    worst=Math.Max(worst,risk*(1.3f-t*.021f));
                }
                score+=k<known?worst:worst*(lockedGel && k<flightThreats.Count-Previews ? .55f : .25f);
            }
            bool escaping=DodgeQueen && Main.GameUpdateCount<slamUntil;
            float limit=Edge!=0?edgeLimit:ArenaHalf*16-(queenFlying || escaping?340:680);
            score+=Math.Max(0,Math.Abs(x*16+pos.X)-limit)*2;
            if(Edge!=0 && steer!=away)score+=Edge==1?155:80;
            if(!worm && Main.GameUpdateCount<slamUntil)
            {
                if(steer!=slamDir)score+=375;
                if(!queenFlying && thrust!=1 && top<1100 && Main.GameUpdateCount+56>=slamUntil)score+=285;
            }
            if(queenFlying)
            {
                // Keep moving when she climbs out of view. Don't jump up into a dive.
                if(steer!=away)score+=evadeDrop?275:steer==0?88:114;
                if(VolleyIn is >=60 and <=111 && boss!=null)
                {
                    int t=Math.Clamp(VolleyIn-60,3,36);
                    float gap=boss.Center.X-p.Center.X+boss.velocity.X*t-path[t/3-1].X;
                    score+=Math.Clamp(280-Math.Abs(gap),0,150)*(evadeDrop?1.4f:.55f);
                }
                if(FollowIn>0 && p.wingTime<55 && thrust>0 && !ground)score+=28;
                if(thrust>0 && (boss==null || (boss.Center.Y<p.Center.Y-60 &&
                   Math.Abs(boss.Center.X-p.Center.X)<140)))score+=210;
            }
            if(!worm && boss!=null)
            {
                var d=boss.Center-p.Center+boss.velocity*16-pos;
                if(!queenFlying)
                {
                    int side=boss.Center.X>p.Center.X?-1:1;
                    if(Math.Abs(x)<ArenaHalf-35 && Math.Abs(d.X)<215 && Math.Abs(d.Y)<180 && steer!=side)
                        score+=Math.Abs(d.X)<138?132:46;
                    if(helpers.Count>0 && Math.Abs(x)<ArenaHalf-53 && steer!=side &&
                       Math.Abs(boss.Center.X-p.Center.X)<330)score+=83;
                }
                score+=Math.Abs(d.Length()-range)*.28f;
                score+=Math.Max(0,(queenFlying?210:145)-Math.Abs(d.X))*(queenFlying?.62f:.35f);
            }
            else if(worm)
            {
                int way=dir==0?1:dir;
                if(Math.Abs(x)>115)way=x>0?-1:1;
                if(steer!=way)score+=45;
            }
            else score+=steer==0?0:24;
            if(DodgeQueen && known>0)
            {
                if(score<shortBest){shortMove=steer;shortLift=thrust;shortBest=score;}
                score+=ExitRisk(pos,speed,thrust<0?top:support,p.wingTime>36 || ground,known);
            }
            if(score<best){move=steer;lift=thrust;best=score;}
        }
        ChangedRoute=DodgeQueen && known>0 && (shortMove!=move || shortLift!=lift)?1:0;
        dir=move;climb=lift;
        p.controlLeft=dir<0;p.controlRight=dir>0;
        p.controlJump=climb>0;p.controlDown=climb<0;
        if(worm && Perch>=0)
        {
            p.controlRight=p.controlDown=p.controlJump=false;
            p.controlLeft=Perch==Trial.Circuit && x>-13;
        }
    }

    readonly System.Collections.Generic.List<NPC> helpers=new();
    void Fly(Player p)
    {
        p.controlUseItem=p.controlDown=p.controlJump=p.controlLeft=p.controlRight=p.controlHook=false;
        uint now=Main.GameUpdateCount;
        NPC boss=null, target=null;
        float best=float.MaxValue;
        bool worm=bossType==NPCID.TheDestroyer;
        bool impact=false;
        int freshGel=0;
        helpers.Clear();
        flightThreats.Clear();
        foreach(var n in Main.ActiveNPCs)
        {
            if(n.friendly || n.life<=0 || n.hide || n.alpha>=255 || !InSight(p,n))continue;
            bool part=n.type==bossType || worm && n.type is NPCID.TheDestroyerBody or NPCID.TheDestroyerTail;
            if(n.type==bossType)boss=n;
            if(!part && n.type is not (NPCID.Probe or NPCID.QueenSlimeMinionBlue or NPCID.QueenSlimeMinionPink or NPCID.QueenSlimeMinionPurple))continue;
            var offset=n.Center-p.Center;
            if(!worm && !part && !n.dontTakeDamage && offset.LengthSquared()<360*360)helpers.Add(n);
            float distance=offset.Length();
            if(n.damage>0 && distance<590)
            {
                float gravity=!worm && part && n.life*2>n.lifeMax && n.velocity.Y!=0?.32f:0;
                flightThreats.Add((offset,n.velocity,gravity,n.width/2+12,n.height/2+23,0,36));
            }
            float score=distance+(part?0:distance<105?35:235);
            if(!n.dontTakeDamage && score<best){target=n;best=score;}
        }
        Rebounds=0;
        foreach(var pr in Main.ActiveProjectiles)
        {
            if(!pr.hostile || pr.damage<=0 || !InSight(p,pr))continue;
            if(!worm)
            {
                if(pr.type==922)impact=true;
                if(pr.type==926 && boss!=null && Math.Abs(pr.velocity.Length()-9)<.07f &&
                   Vector2.DistanceSquared(pr.Center,boss.Center)<60*60)freshGel++;
            }
            if(!worm && pr.type is 921 or 926){TrackGel(p,pr);continue;}
            float g=pr.type==920?.15f:0;
            flightThreats.Add((pr.Center-p.Center,pr.velocity*(pr.extraUpdates+1),g,pr.width/2+11,pr.height/2+21,0,Horizon));
        }
        if(boss!=null)seen=now;
        int known=flightThreats.Count;
        if(!worm)ReadQueen(p,boss,freshGel>=2,impact);
        int before=flightThreats.Count;
        if(DodgeQueen)foreach(var add in helpers)PreviewLanding(p,add);
        Previews=flightThreats.Count-before;
        FlightPath(p,boss,worm,known);
        if(worm && Perch==Trial.Circuit)return; // The entire attack is the run across the plates.
        bool mage=p.inventory[0].type!=ItemID.FireWhip;
        Sweep=0;
        if(!worm && !mage)
        {
            int way=dir==0?Lane:dir;
            // Even behind us a shooter can tag the landing zone. Turn the whip,
            // never the running controls, and only if it will still be in reach.
            float priority=float.MaxValue;
            foreach(var add in helpers)
            {
                var d=add.Center-p.Center+(add.velocity-p.velocity)*10;
                float range=d.Length();
                bool shooter=add.type is NPCID.QueenSlimeMinionPink or NPCID.QueenSlimeMinionBlue;
                if(range>(shooter?275+add.width/2:140))continue;
                float cost=range+(d.X*way<0?32:0);
                if(!shooter && range>60)cost+=290;
                if(add.type==NPCID.QueenSlimeMinionPink)cost-=25;
                if(cost>=priority)continue;
                priority=cost;target=add;Sweep=add.type;
            }
        }
        Strike(p,target,worm,mage);
    }

    // Sky Fracture fires three times per animation and samples the cursor on each shot.
    static Vector2 SwordAim(Player p,Vector2 d,Vector2 v,Item sword)
    {

        float speed=sword.shootSpeed*(sword.type==ItemID.UnholyTrident?3:2);
        float time=d.Length()/speed;
        // A charging eye brakes before a long-range sword can reach it.
        float horizon=v.LengthSquared()>12*12?14:28;
        for(int i=0;i<3;i++)time=(d+v*Math.Min(horizon,time)).Length()/speed;
        var ray=d+v*Math.Min(time,horizon);
        // Keep the angle if the intended intercept lies outside the viewport.
        float span=Math.Max(Math.Abs(ray.X)/(View.Width/2-15),Math.Abs(ray.Y)/(View.Height/2-15));
        return p.Center+ray/Math.Max(span,1);
    }

    Vector2 arcDirection;
    readonly System.Collections.Generic.Queue<uint> arcHits=new();
    uint arcChanged;
    internal int ArcHits=>arcHits.Count;
    void Strike(Player p,NPC target,bool worm,bool mage,Vector2? guess=null)
    {
        uint now=Main.GameUpdateCount;
        if(p.inventory[0].type==ItemID.ArcSurge || p.HeldItem.type==ItemID.ArcSurge)
        {
            // Each cast samples the cursor three times, six ticks apart.
            if(target!=null)arcDirection=target.Center-p.Center;
            else if(bossType==NPCID.MoonLordCore)arcDirection=new Vector2(0,280);
            if(p.itemAnimation>0 && p.HeldItem.type==ItemID.ArcSurge)
            {
                var point=p.Center+arcDirection;
                Aim(Vector2.Clamp(point,new Vector2(View.Left+10,View.Top+10),new Vector2(View.Right-10,View.Bottom-10)));
            }
            while(arcHits.Count>0 && now-arcHits.Peek()>=60)arcHits.Dequeue();
            if(!p.UsingOrReusingItem && (p.CurrentLoadoutIndex!=0 || p.armor[0].type==ItemID.SpectreMask))
            {
                int current=p.CurrentLoadoutIndex;
                bool need=!p.moonLeech && p.statLife<p.statLifeMax2*(current==1?.88f:.62f);
                int threshold=bossType==NPCID.CultistBoss?7:10;
                // Healing overrides the hold time. Avoid switching back mid-pack
                // just because a few hits fell out of the one-second window.
                bool crowd=arcHits.Count>=threshold || current==2 &&
                    (now-arcChanged<75 || arcHits.Count>=threshold-2);
                int next=need?1:crowd?2:0;
                if(next!=current)
                {
                    p.TrySwitchingLoadout(next);
                    if(p.CurrentLoadoutIndex==next){arcChanged=now;return;}
                }
            }
        }
        if(target==null && !guess.HasValue)
        {
            if(DressForWhip && p.CurrentLoadoutIndex!=0 && !p.UsingOrReusingItem)p.TrySwitchingLoadout(0);
            return;
        }
        var sword=p.inventory[mage?0:5];
        bool sky=Hunt(bossType) && sword.type==ItemID.SkyFracture;
        var delta=(guess??target.Center)-p.Center;
        var velocity=guess.HasValue?greenSpeed:target.velocity;
        Vector2 aim=sky?SwordAim(p,delta,velocity,sword):default;
        if(p.itemAnimation>0 || p.itemTime>0)
        {
            if(sky && p.HeldItem.type==ItemID.SkyFracture)Aim(aim);
            return;
        }

        int slot=0;
        Vector2 at;
        var lead=delta+(velocity-p.velocity)*13;
        bool cast=guess.HasValue || !mage && sky && lead.Length()>250+target.width/2;
        if(DressForWhip && p.CurrentLoadoutIndex!=(cast?0:1))
        {
            // Normal hotkey rules apply. Let the new armour take effect
            // before starting the attack, including on a failed switch.
            if(!p.UsingOrReusingItem)p.TrySwitchingLoadout(cast?0:1);
            return;
        }
        if(cast)
        {
            slot=mage?0:5;
            at=sky?aim:guess.Value;
        }
        else if(!mage)
        {
            if(SwitchWhips && (iceAt==0 || now-iceAt>155))slot=3;

            if(Sweep==0 && lead.Length()>275+target.width/2 && delta.Length()>275+target.width/2)return;
            // Refresh visible buffs on a close pass. A missed short whip should
            // never starve the bats of Firecracker hits on the next swing.
            if(p.inventory[4].type==ItemID.ThornWhip)
            {
                float reach=lead.Length()-target.width/2;
                if(reach<215 && (thornAt==0 || now-thornAt>=48) && BuffLeft(p,BuffID.ThornWhipPlayerBuff)<60)slot=4;
                else if(reach<260 && (iceAt==0 || now-iceAt>=48) && BuffLeft(p,BuffID.CoolWhipPlayerBuff)<45)slot=3;
            }
            at=p.Center+Vector2.Lerp(delta,lead,.77f);
        }
        else if(worm && Perch>=0)at=target.Center;
        else if(worm && (flameAt==0 || now-flameAt>490))
        {
            slot=4; at=target.Center;
        }
        else if(bossType==NPCID.MoonLordCore && trim){slot=7;at=target.Center;}
        else if(p.inventory[0].type==ItemID.ArcSurge)at=target.Center;
        else if(bossType==NPCID.Plantera && !flowerOpen && p.inventory[7].type==ItemID.RainbowRod)
        {
            // Tap, then let the released missile home while we keep moving.
            slot=7;
            at=target.Center+velocity*6;
        }
        else if(sword.type==ItemID.UnholyTrident)at=SwordAim(p,delta,velocity,sword);
        else if(p.inventory[0].type==ItemID.HeatRay)
            at=p.Center+delta+velocity*Math.Min(6,delta.Length()/60);
        else if(p.inventory[0].type is ItemID.RazorbladeTyphoon or ItemID.SpectreStaff or ItemID.NebulaBlaze)
            at=p.Center+delta+velocity*Math.Min(12,delta.Length()/18);
        else if(rainAt==0 || now-rainAt>490)
        {
            slot=3;at=target.Center+new Vector2(0,-200);
        }
        else at=sky?aim:target.Center+target.velocity*Math.Min(20,delta.Length()/24);
        p.selectedItemState.Select(slot);
        if(p.HeldItem.type!=p.inventory[slot].type)return;
        Aim(Vector2.Clamp(at,new Vector2(View.Left+10,View.Top+10),new Vector2(View.Right-10,View.Bottom-10)));
        p.ChangeDir(at.X>p.Center.X?1:-1);
        p.controlUseItem=p.releaseUseItem || p.HeldItem.autoReuse;
        if(!p.controlUseItem)return;
        if(slot==4){if(mage)flameAt=now;else thornAt=now;}
        if(slot==3){if(mage)rainAt=now;else iceAt=now;}
    }
}
