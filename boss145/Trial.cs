using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
namespace BossLab;

// Test fixtures run only in a fresh, marked local copy made by run.ps1.
public partial class Trial : ModSystem
{
    static int X=>type==NPCID.DukeFishron?210:Pillar?pillarX:2098;
    static bool Pillar=>Fighter.Tower(type);
    static bool SyncMoon=>type==NPCID.MoonLordCore && skullKit is "lunar" or "arc" or "crit";
    static int pillarX,shieldLeft;
    static int Y;
    static int age, start, rows, gap, type, summon, born, hits, shots, low=400, lastHp;
    static bool ready, won, done, loadouts, flawless;
    static bool humanMoon,marathon;
    static int budgetArrows;
    static int lastSet;
    static bool saddle,mounted,wet,shield,charging,sandBridge;
    static int queenRadius,twinKills;
    static int Radius => dayRun?1960:Manual?1720:Wall?1050:type==NPCID.MoonLordCore?1000:type==NPCID.Golem?64:type is NPCID.Spazmatism or NPCID.SkeletronPrime?340:type==NPCID.DukeFishron?172:type==NPCID.Plantera?100:type==NPCID.QueenSlimeBoss?queenRadius:Skel||Hard?180:80;
    static bool Wall => type==NPCID.WallofFlesh;
    static string skullKit;
    static int bashTarget;
    static float falling;
    static bool Skel => type==NPCID.SkeletronHead;
    static bool Queen => type==NPCID.QueenBee;
    static bool Worm => type==NPCID.EaterofWorldsHead;
    static bool Segment(NPC n) => n.type is NPCID.EaterofWorldsHead or NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail;
    static string file, dir;
    static bool stay, preSpike, hold, surface, eyeKilled;
    static int flames, prepBalls, prepFox;
    static void Log(string s)=>File.AppendAllText(file,Main.GameUpdateCount+" "+s+"\n");

    public override void OnWorldLoad()
    {
        ready=false;
        if(Main.netMode!=0 || Main.worldName!="测试") return;
        stay=File.Exists(Path.Combine(Main.SavePath,"stay.flag"));
        OpenRound(Main.SavePath);
    }

    static void OpenRound(string path)
    {
        string marker=Path.Combine(path,"boss-test.txt");
        if(!File.Exists(marker))return;
        var args=File.ReadAllText(marker).Trim().Split(' ');
        if(args.Length!=4 || !int.TryParse(args[1],out start) || start<90 ||
            !int.TryParse(args[2],out rows) || rows<1 || rows>5 ||
            !int.TryParse(args[3],out gap) || gap<12 || gap>(args[0]=="duke"?40:19)) return;
        switch(args[0])
        {
            case "eye": type=NPCID.EyeofCthulhu; summon=ItemID.SuspiciousLookingEye; break;
            case "king": type=NPCID.KingSlime; summon=ItemID.SlimeCrown; break;
            case "queen": type=NPCID.QueenSlimeBoss; summon=ItemID.QueenSlimeCrystal; break;
            case "duke": type=NPCID.DukeFishron; summon=ItemID.GoldenFishingRod; break;
            case "plant": type=NPCID.Plantera; summon=ItemID.PickaxeAxe; break;
            case "golem": type=NPCID.Golem; summon=ItemID.LihzahrdPowerCell; break;
            case "cultist": type=NPCID.CultistBoss; summon=0; break;
            case "moon": type=NPCID.MoonLordCore; summon=ItemID.CelestialSigil; break;
            case "solar": type=NPCID.LunarTowerSolar; summon=0; break;
            case "vortex": type=NPCID.LunarTowerVortex; summon=0; break;
            case "nebula": type=NPCID.LunarTowerNebula; summon=0; break;
            case "stardust": type=NPCID.LunarTowerStardust; summon=0; break;
            case "twins": type=NPCID.Spazmatism; summon=ItemID.MechanicalEye; break;
            case "prime": type=NPCID.SkeletronPrime; summon=ItemID.MechanicalSkull; break;
            case "empress": type=NPCID.HallowBoss; summon=ItemID.EmpressButterfly; break;
            case "destroyer": type=NPCID.TheDestroyer; summon=ItemID.MechanicalWorm; break;
            case "wall": type=NPCID.WallofFlesh; summon=0; break;
            case "skel": type=NPCID.SkeletronHead; summon=0; break;
            case "bee": type=NPCID.QueenBee; summon=ItemID.Abeemination; break;
            case "worm": type=NPCID.EaterofWorldsHead; summon=ItemID.WormFood; break;
            case "brain": type=NPCID.BrainofCthulhu; summon=ItemID.BloodySpine; break;
            default: return;
        }
        dayRun=type==NPCID.HallowBoss && File.Exists(Path.Combine(path,"sprint.flag"));
        file=Path.Combine(path,Manual?"manual.log":"fights.log");
        if(File.Exists(file)) return;
        dir=path;
        string trapFile=Path.Combine(dir,"king-trap.txt");
        kingTrap=type==NPCID.KingSlime && File.Exists(trapFile)?File.ReadAllText(trapFile).Trim():null;
        humanMoon=type==NPCID.MoonLordCore && File.Exists(Path.Combine(dir,"human.flag"));
        marathon=type==NPCID.MoonLordCore && File.Exists(Path.Combine(dir,"sprint.flag"));
        string width=Path.Combine(dir,"width.txt");
        queenRadius=File.Exists(width)?Math.Clamp(int.Parse(File.ReadAllText(width)),90,180):180;
        string setup=Path.Combine(dir,"coil.txt");
        burst=type==NPCID.TheDestroyer && File.Exists(setup)?int.Parse(File.ReadAllText(setup)):-1;
        skullKit=(Skel||Wall||Hard) && File.Exists(Path.Combine(dir,"opening.txt"))?File.ReadAllText(Path.Combine(dir,"opening.txt")):"staff";
        loadouts=skullKit=="arc" || (Worm||Skel||skullKit=="hallowed") && File.Exists(Path.Combine(dir,"loadouts.flag"));
        lastSet=-1;
        string arrows=Path.Combine(dir,"arrows.txt");
        budgetArrows=Worm && File.Exists(arrows)?Math.Clamp(int.Parse(File.ReadAllText(arrows)),0,500):-1;
        sandBridge=Wall && File.Exists(Path.Combine(dir,"sand-bridge.flag"));
        saddle=(Worm||Skel) && File.Exists(Path.Combine(dir,"saddle.flag"));
        shield=dayRun || !Manual && Fighter.Hunt(type) && !DripBox && skullKit is not ("arc" or "crit" or "lunar") || (Queen||Skel) && File.Exists(Path.Combine(dir,"shield.flag"));
        wet=mounted=charging=false;
        bashTarget=-1;
        falling=0;
        bool underground=Queen || type is NPCID.Plantera or NPCID.Golem || Worm && File.Exists(Path.Combine(dir,"underground.flag"));
        Y=type==NPCID.DukeFishron?(int)Main.worldSurface-32:Wall?Main.UnderworldLayer+70:underground?(int)Main.worldSurface+130:225;
        eyeKilled=false;
        twinKills=0;
        hold=type==NPCID.BrainofCthulhu && File.Exists(Path.Combine(dir,"hold.flag"));
        surface=type==NPCID.BrainofCthulhu && File.Exists(Path.Combine(dir,"surface.flag"));
        preSpike=File.Exists(Path.Combine(dir,"pre-spike.flag"));
        flames=prepBalls=prepFox=lastHp=0;
        age=born=hits=shots=0;
        low=400;
        won=done=false;
        flawless=File.Exists(Path.Combine(dir,"flawless.flag"));
        ready=true;
        Log($"TEST {args[0]} {type} {start} {rows} {gap}");
        if(Skel||Wall||Hard)Log($"ARENA {Radius} {skullKit}");
        if(humanMoon)Log("HUMAN moon");
        else if(Hard)start+=420;
        if(type==NPCID.QueenSlimeBoss)Log("CLEAR shooters drop");
        if(burst>=0)Log($"PERCH {burst} {depth}");
        if(skullKit=="imp" || Wall)start+=180;
        Log($"RUN pid={Environment.ProcessId} preSpike={preSpike} hold={hold} surface={surface} underground={underground} loadouts={loadouts} saddle={saddle} shield={shield} sandBridge={sandBridge}");
    }

    public override void OnWorldUnload() => ready=false;

    // Frame the runway and the arena below it in one shot. The camera
    // follows the fixed stage, never an NPC or a predicted spawn point.
    static bool filmCircuit;
    public override void ModifyScreenPosition()
    {
        if(!ready || !filmCircuit || Main.gameMenu || Main.screenHeight<940 || age<=start+120)return;
        float t=Math.Clamp((age-start-120)/45f,0,1);
        Main.screenPosition.Y=(int)MathHelper.SmoothStep(Main.screenPosition.Y,
            Y*16+depth*8-Main.screenHeight/2,t);
    }
    // A single set after the Eye, without the Goblin Tinkerer, rare drops or reforges.
    static void BudgetGear(Player p)
    {
        p.ConsumedManaCrystals=5;
        p.inventory[6].SetDefaults(ItemID.DemonBow);
        p.inventory[3].SetDefaults(ItemID.SapphireStaff);
        p.inventory[8].SetDefaults(ItemID.SilverBroadsword);
        if(budgetArrows>0)
        {
            p.inventory[55].SetDefaults(ItemID.JestersArrow);
            p.inventory[55].stack=budgetArrows;
        }
        int[] gear={ItemID.SilverHelmet,ItemID.SilverChainmail,ItemID.SilverGreaves,
            ItemID.HermesBoots,ItemID.CloudinaBottle};
        for(int i=0;i<gear.Length;i++)p.armor[i].SetDefaults(gear[i]);
        Log("KIT budget "+string.Join(" ",gear.Select((id,i)=>p.armor[i].AffixName())));
        Log($"EXTRA {ItemID.CloudinaBottle}");
        Log($"ARROWS {budgetArrows}");
        foreach(int id in new[]{ItemID.IronskinPotion,ItemID.RegenerationPotion,ItemID.SwiftnessPotion,
            ItemID.ArcheryPotion,ItemID.ManaRegenerationPotion})
        {
            var buff=new Item(id);
            p.AddBuff(buff.buffType,buff.buffTime);
        }
    }

    static void MageGear(Player p){
      p.ConsumedManaCrystals=9;
      p.inventory[54].TurnToAir();
      if(!(Skel||Wall) || skullKit=="staff"){
          p.inventory[0].SetDefaults(ItemID.EmeraldStaff);
          Log($"STAFF {p.inventory[0].AffixName()} {p.inventory[0].damage} {p.inventory[0].useTime} {p.inventory[0].shootSpeed}");
      }

      if(preSpike){p.inventory[3].SetDefaults(ItemID.SpikyBall);p.inventory[3].stack=12;}
      string kit=Path.Combine(dir,"opening.txt");
      if((Worm || type==NPCID.BrainofCthulhu) && File.Exists(kit))
      {
          string opening=File.ReadAllText(kit);
          int id=opening switch{
              "scythe" or "mixed"=>ItemID.DemonScythe, "bow"=>ItemID.PlatinumBow, "blade"=>ItemID.BladeofGrass,
              "spikes"=>ItemID.SpikyBall, "fox"=>ItemID.PalworldMinionFoxsparks, _=>0
          };
          if(id!=0)
          {
              var item=p.inventory[1];
              item.SetDefaults(id);
              if(opening=="mixed")p.inventory[4].SetDefaults(ItemID.BladeofGrass);
              if(opening=="spikes")item.stack=250;
              if(opening=="bow")
              {
                  p.inventory[54].SetDefaults(ItemID.JestersArrow);
                  p.inventory[54].stack=Worm?500:250;
                  if(Worm){var buff=new Item(ItemID.ArcheryPotion);p.AddBuff(buff.buffType,buff.buffTime);}
              }
              Log($"KIT {opening} {item.AffixName()} {item.damage} {item.useTime} {item.shoot} {item.shootSpeed}");
          }
      }
      if(surface && File.Exists(Path.Combine(dir,"sword.flag")))
      {
          var sword=p.inventory[4];
          sword.SetDefaults(ItemID.BladeofGrass);
          Log($"SWORD {sword.AffixName()} {sword.damage} swing={sword.useAnimation} kb={sword.knockBack:F1} staffKB={p.inventory[0].knockBack:F1} leaf={sword.shoot}");
      }
      p.inventory[10].SetDefaults(ItemID.ManaPotion);
      p.inventory[10].stack=25;
      // Make independent copies for the actual equipment slots. Swapping in combat
      // goes through the same restrictions as the three loadout hotkeys.
      void Equip(Item[] gear,int head,int body,int legs,int second,int third,int fifth)
      {
          gear[0].SetDefaults(head);
          gear[1].SetDefaults(body);
          gear[2].SetDefaults(legs);
          int[] acc={ItemID.Magiluminescence,second,third,ItemID.FartinaJar,fifth,sandBridge?ItemID.SandBoots:Wall?ItemID.LightningBoots:ItemID.SpectreBoots};
          for(int i=0;i<6;i++){
             int slot=i==5?9:3+i;
             gear[slot].SetDefaults(acc[i]);
             gear[slot].Prefix(PrefixID.Lucky);
             Log($"ACC {slot} {gear[slot].AffixName()}");
          }
      }
      bool mixed=Worm && p.inventory[4].type==ItemID.BladeofGrass;
      int bottle=File.Exists(Path.Combine(dir,"sandstorm.flag"))?ItemID.SandstorminaBottle:ItemID.CloudinaBottle;
      if(Worm)Log($"EXTRA {(mixed?(loadouts?ItemID.SandstorminaBottle:bottle):ItemID.ManaRegenerationBand)}");
      if((Skel||Wall) && skullKit!="staff")
      {
          bool imps=skullKit=="imp";
          bool stars=skullKit=="star";
          bool bees=skullKit=="bees",gun=skullKit=="beegun";
          p.inventory[0].SetDefaults(stars?ItemID.StarCannon:bees?ItemID.BeesKnees:gun?ItemID.BeeGun:ItemID.MoltenFury);
          if(!gun)
          {
              p.inventory[54].SetDefaults(stars?ItemID.FallenStar:bees?ItemID.WoodenArrow:ItemID.JestersArrow);
              p.inventory[54].stack=stars?300:500;
              p.inventory[10].TurnToAir();
          }
          if(skullKit=="duo")
          {
              // Put a short supply of piercing arrows first. When they run
              // out, Terraria naturally selects wood for The Bee's Knees.
              p.inventory[1].SetDefaults(ItemID.BeesKnees);
              p.inventory[54].stack=42;
              p.inventory[55].SetDefaults(ItemID.WoodenArrow);
              p.inventory[55].stack=500;
          }
          if(stars && Skel)
          {
              int[] purse={591,60,15,3};
              for(int i=0;i<purse.Length;i++)
              {
                  p.inventory[50+i].SetDefaults(ItemID.PlatinumCoin-i);
                  p.inventory[50+i].stack=purse[i];
              }
          }
          if(imps||Wall)p.inventory[1].SetDefaults(ItemID.ImpStaff);
          if(gun)
          {
              Equip(p.armor,ItemID.JungleHat,ItemID.JungleShirt,ItemID.JunglePants,
                  ItemID.HiveBackpack,shield?ItemID.EoCShield:ItemID.StingerNecklace,ItemID.MagnetFlower);
              var regen=new Item(ItemID.ManaRegenerationPotion);
              p.AddBuff(regen.buffType,regen.buffTime);
          }
          else if(Wall)
          {
              Equip(p.armor,ItemID.NecroHelmet,ItemID.NecroBreastplate,ItemID.NecroGreaves,
                  bees?ItemID.HiveBackpack:ItemID.SharkToothNecklace,ItemID.StingerNecklace,ItemID.CobaltShield);
          }
          else Equip(p.armor,imps?ItemID.BeeHeadgear:ItemID.FossilHelm,
              imps?ItemID.BeeBreastplate:ItemID.FossilShirt,imps?ItemID.BeeGreaves:ItemID.FossilPants,
              bees||skullKit=="duo" && !loadouts?ItemID.HiveBackpack:ItemID.SharkToothNecklace,
              shield && !(loadouts && skullKit=="duo")?ItemID.EoCShield:ItemID.CloudinaBottle,ItemID.StingerNecklace);
          if(loadouts)
              Equip(p.Loadouts[1].Armor,ItemID.FossilHelm,ItemID.FossilShirt,ItemID.FossilPants,
                  ItemID.HiveBackpack,shield?ItemID.EoCShield:ItemID.CloudinaBottle,ItemID.StingerNecklace);
          Log($"KIT {skullKit} {p.inventory[0].Name} {p.armor[0].Name} {p.armor[1].Name} {p.armor[2].Name}");
          foreach(int id in new[]{gun?ItemID.MagicPowerPotion:ItemID.ArcheryPotion,ItemID.WrathPotion,ItemID.IronskinPotion,
              ItemID.RegenerationPotion,ItemID.SwiftnessPotion,ItemID.Burger,ItemID.SummoningPotion})
          {
              if(!imps && !Wall && id==ItemID.SummoningPotion || stars && id==ItemID.ArcheryPotion)continue;
              var buff=new Item(id);
              p.AddBuff(buff.buffType,buff.buffTime);
          }
          return;
      }
      Equip(p.armor,ItemID.WizardHat,ItemID.AmethystRobe,ItemID.JunglePants,
          ItemID.SharkToothNecklace,shield?ItemID.EoCShield:Queen?ItemID.Bezoar:Skel?ItemID.CloudinaBottle:mixed && !loadouts?bottle:ItemID.ManaRegenerationBand,ItemID.MagnetFlower);
      if(loadouts)
      {
          Equip(p.Loadouts[1].Armor,ItemID.JungleHat,ItemID.JungleShirt,ItemID.JunglePants,
              ItemID.CloudinaBottle,ItemID.SandstorminaBottle,ItemID.MagnetFlower);
          Equip(p.Loadouts[2].Armor,ItemID.PlatinumHelmet,ItemID.PlatinumChainmail,ItemID.PlatinumGreaves,
              ItemID.SharkToothNecklace,ItemID.SandstorminaBottle,ItemID.FeralClaws);
      }
      foreach(int id in new[]{ItemID.MagicPowerPotion, ItemID.ManaRegenerationPotion,Worm||Queen||Skel?ItemID.WrathPotion:ItemID.RagePotion,
          ItemID.IronskinPotion, ItemID.RegenerationPotion, ItemID.SwiftnessPotion,ItemID.Burger}){
         var prep=new Item(id);
         p.AddBuff(prep.buffType,prep.buffTime);
      }
    }

    static void PrepareKit(Player p)
    {
      if(KingTrap)PrepareKingTrap(p);
      else if(DripBox)PrepareDripBox(p);
      else if(Hard)HardGear(p);
      else if(budgetArrows>=0)BudgetGear(p);
      else MageGear(p);
      if(humanMoon)
      {
          p.inventory[2].stack=Math.Min(20,p.inventory[2].maxStack);
          foreach(var item in p.inventory.Where(i=>!i.IsAir && i.damage>0 && i.DamageType==DamageClass.Magic))
          {
              // In this test copy only, allow Mythical on zero-knockback spells.
              if(!item.Prefix(PrefixID.Mythical) && item.knockBack==0)
              {
                  item.knockBack=1;
                  item.Prefix(PrefixID.Mythical);
                  item.knockBack=0;
              }
              Log($"HUMANGEAR {item.AffixName()} prefix={item.prefix} damage={item.damage} mana={item.mana} kb={item.knockBack}");
          }
      }
      else if(marathon && p.inventory[0].type==ItemID.NebulaBlaze)p.inventory[0].Prefix(PrefixID.Mythical);
      Log("PREFIX "+string.Join(" ",p.inventory.Where(i=>!i.IsAir && i.damage>0).Select(i=>$"{i.type}={i.prefix}")));
      if(dayRun)
      {
          Log($"DAYLIGHT daytime={Main.dayTime} runway={Radius*2}");
          return;
      }
      if(burst>=0 || DripBox || KingTrap)return;
      for(int x=X-Radius/60*60;x<=X+Radius;x+=60){
         foreach(var (id,dx,dy) in new[]{(ItemID.Campfire,0,-1),(ItemID.HeartLantern,-4,-18),(ItemID.StarinaBottle,4,-18)}){
            var item=new Item(id);
            bool ok=WorldGen.PlaceObject(x+dx,Y+dy,item.createTile,true,item.placeStyle);
            Log($"PLACE {item.Name} {ok}");
         }
      }
    }

    static void CloseLab()
    {
        ready=false;
        Main.QueueMainThreadAction(()=>WorldGen.SaveAndQuit(()=>Main.QueueMainThreadAction(()=>Main.instance.Exit())));
    }

    static void WaitForRound()
    {
        if(Main.GameUpdateCount%15!=0)return;
        string request=Path.Combine(Main.SavePath,"next.txt");
        if(!File.Exists(request))return;
        string key=File.ReadAllText(request).Trim();
        File.Delete(request);
        if(key=="close"){CloseLab();return;}
        if(System.Text.RegularExpressions.Regex.IsMatch(key,@"^\d{8}-\d{6}-(king|eye|brain|worm|bee|skel|queen|destroyer|twins|prime|duke|plant|golem|cultist|moon|solar|nebula|vortex|stardust|empress)-\d+$"))
            OpenRound(Path.Combine(Directory.GetParent(Path.TrimEndingDirectorySeparator(Main.SavePath)).FullName,key));
    }

    static void NextHumanPractice()
    {
        // After a natural respawn prepare the same isolated practice setup.
        // A living player keeps their inventory until they use another sigil.
        var next=Path.Combine(Directory.GetParent(Path.TrimEndingDirectorySeparator(dir)).FullName,
            DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-moon-"+start);
        if(Directory.Exists(next))return;
        Directory.CreateDirectory(next);
        foreach(string name in new[]{"boss-test.txt","opening.txt","sprint.flag","boots.flag","human.flag"})
            if(File.Exists(Path.Combine(dir,name)))File.Copy(Path.Combine(dir,name),Path.Combine(next,name));
        bool summoning=NPC.MoonLordCountdown>0;
        OpenRound(next);
        if(summoning)
        {
            // Do not rebuild the world or cancel an in-progress summon.
            age=start-1;
            var p=Main.LocalPlayer;
            Log("SYNC");
            Log("KIT lunar");
            if(p.armor[6].type==ItemID.TerrasparkBoots)Log("BOOTS moon");
            Log($"PREFIX {p.inventory[0].type}={p.inventory[0].prefix}");
            previousHeal=p.inventory[11].stack;
            protectedByHoly=false;
        }
    }

    public override void PostUpdateEverything()
    {
        if(!ready || Main.gameMenu || Main.netMode!=0) return;
        var p=Main.LocalPlayer;
        if(!p.active || p.name!="Scout")return;
        if(done)
        {
            if(!Manual && !humanMoon)Main.time=1400;
            WaitForRound();
            if(ready && done && humanMoon && !p.dead && (!won || NPC.MoonLordCountdown>0) &&
               !NPC.AnyNPCs(NPCID.MoonLordCore))NextHumanPractice();
            return;
        }
        if(++age==1)
        {
            bool replay=File.Exists(Path.Combine(Main.SavePath,"replay.flag"));
            filmCircuit=replay && burst==Circuit;
            if(replay)
                Main.instance.Window.Title="Terraria - BossLab";
            Main.instance.TargetElapsedTime=TimeSpan.FromSeconds(1.0/60);
            if(File.Exists(Path.Combine(Main.SavePath,"fast.flag")))
            {
                if(Main.graphics.SynchronizeWithVerticalRetrace)
                {
                    Main.graphics.SynchronizeWithVerticalRetrace=false;
                    Main.graphics.ApplyChanges();
                }
                Main.instance.TargetElapsedTime=TimeSpan.FromSeconds(1.0/180);
                Log("FAST");
            }
            Main.GameMode=2;Main.dayTime=Worm||Queen||ColumnTrap||type==NPCID.HallowBoss;Main.time=Main.dayTime?20000:1400;
            // Only this isolated test world is recycled between fights.
            foreach(var n in Main.ActiveNPCs)n.active=false;
            foreach(var shot in Main.ActiveProjectiles)shot.active=false;
            foreach(var item in Main.ActiveItems)item.TurnToAir();
            NPC.downedBoss1=NPC.downedBoss2=NPC.downedBoss3=NPC.downedSlimeKing=Hard;
            Main.hardMode=Hard;
            NPC.downedQueenSlime=NPC.downedMechBoss1=NPC.downedMechBoss2=NPC.downedMechBoss3=NPC.downedMechBossAny=false;
            p.extraAccessory=Hard;
            NPC.downedPlantBoss=dayRun || Pillar || type is NPCID.Golem or NPCID.CultistBoss or NPCID.MoonLordCore;
            NPC.downedGolemBoss=dayRun || Pillar || type is NPCID.CultistBoss or NPCID.MoonLordCore;
            NPC.downedAncientCultist=Pillar || type==NPCID.MoonLordCore;
            NPC.downedTowerSolar=NPC.downedTowerVortex=NPC.downedTowerNebula=NPC.downedTowerStardust=type==NPCID.MoonLordCore;
            NPC.TowerActiveSolar=NPC.TowerActiveVortex=NPC.TowerActiveNebula=NPC.TowerActiveStardust=false;
            NPC.LunarApocalypseIsUp=false;
            NPC.MoonLordCountdown=0;
            if(Pillar)
            {
                // The game places all four towers and initializes the shields.
                // Only the referee uses this location to prepare a test arena.
                WorldGen.TriggerLunarApocalypse();
                var pillar=Main.npc.First(n=>n.active && n.type==type);
                pillarX=(int)pillar.Center.X/16;
                Y=Math.Max(165,(int)pillar.Bottom.Y/16+4);
                shieldLeft=NPC.ShieldStrengthTowerMax;
                Log($"PILLAR {pillarX} {Y} {shieldLeft}");
            }
            if(type==NPCID.SkeletronPrime)
                NPC.downedMechBoss1=NPC.downedMechBoss2=NPC.downedMechBossAny=true;
            if(type==NPCID.Plantera || NPC.downedPlantBoss)NPC.downedMechBoss1=NPC.downedMechBoss2=NPC.downedMechBoss3=NPC.downedMechBossAny=true;
            if(p.dead)p.Spawn(PlayerSpawnContext.ReviveFromDeath);
            Array.Clear(p.buffType);
            Array.Clear(p.buffTime);
            Array.Clear(p.hurtCooldowns);
            p.immune=false;
            p.immuneTime=p.reuseDelay=0;
            p.channel=false;
            p.SetItemTime(0);
            p.SetItemAnimation(0);
            p.RemoveAllGrapplingHooks();
            p.grapCount=0;
            Array.Fill(p.grappling,-1);
            p.releaseUseItem=p.releaseHook=p.releaseJump=true;
            if(p.mount.Active)p.mount.Dismount(p);
            p.miscEquips[3].TurnToAir();
            if(saddle)p.miscEquips[3].SetDefaults(ItemID.SlimySaddle);
            if(type==NPCID.Spazmatism)p.miscEquips[3].SetDefaults(ItemID.PirateShipMountItem);
            p.pendingItemReuse=false;
            p.TrySwitchingLoadout(0);
            foreach(var gear in p.armor)gear.TurnToAir();
            foreach(var set in p.Loadouts)
                foreach(var gear in set.Armor)gear.TurnToAir();
            bool ocean=type==NPCID.DukeFishron;
            // The marathon crosses the floating islands above the top deck.
            int ceiling=marathon || dayRun?10:ocean?54:Y-110;
            for(int x=X-Radius-12;x<=X+Radius+12;x++)for(int y=ceiling;y<=Y+(Queen||dayRun?20:Worm||surface?15:type==NPCID.BrainofCthulhu?9:3);y++)
            {
                var tile=Main.tile[x,y]; tile.ClearEverything();
                // Seal both ends before the ocean flows back onto either runway.
                if(dayRun)tile.LiquidAmount=0;
                if((ocean || dayRun) && Math.Abs(x-X)==Radius+12){tile.HasTile=true;tile.TileType=TileID.Stone;}
                if(Wall && y<=Y-38){tile.HasTile=true;tile.TileType=TileID.Ash;}
                if(y>=Y){tile.HasTile=true;tile.TileType=Manual||type==NPCID.QueenSlimeBoss?TileID.Pearlstone:Wall?TileID.Ash:Queen || type==NPCID.Plantera ? TileID.JungleGrass : Worm ? TileID.Ebonstone : type==NPCID.BrainofCthulhu && y<Y+10 ? TileID.Crimstone : TileID.Dirt;}
                if(dayRun && y>=Y)tile.TileType=y==Y?TileID.Asphalt:TileID.Pearlstone;
                if(!KingTrap && kingTrap!="build" && type!=NPCID.HallowBoss && y<Y && y>=Y-rows*gap && (Y-y)%gap==0 && Math.Abs(x-X)<=Radius)
                {tile.HasTile=true;tile.TileType=TileID.Platforms;}
            }
            if(sandBridge)
            {
                for(int x=X-Radius;x<=X+Radius;x++)
                {
                    Main.tile[x,Y-gap].TileType=TileID.Sand;
                    var support=Main.tile[x,Y-gap+1];
                    support.HasTile=true;
                    support.TileType=TileID.Platforms;
                }
            }
            if(burst>=0)
            {
                // An open sky arena with a ledge for Scout and one natural spawn pad.
                for(int x=X-100;x<=X+100;x++)
                    for(int y=Y-64;y<=Y+76;y++)Main.tile[x,y].ClearEverything();
                foreach(var (x,y) in new[]{(X-1,Y),(X,Y+depth)})
                {
                    var block=Main.tile[x,y];
                    block.HasTile=true;block.TileType=y==Y?TileID.Platforms:TileID.CobaltBrick;
                }
                if(burst==Circuit)BuildCircuit();
            }
            for(int k=0;k<58;k++)p.inventory[k].TurnToAir();
            p.ConsumedLifeCrystals=15;
            p.ConsumedLifeFruit=NPC.downedMechBossAny?20:0;
            if(!Skel && !Wall)p.inventory[2].SetDefaults(summon);
            if(Wall)
            {
                // A lava pocket below the bridge for the doll.
                for(int x=X-13;x<=X-10;x++)for(int y=Y;y<Y+2;y++)
                {
                    var tile=Main.tile[x,y];
                    tile.ClearEverything();
                    tile.LiquidType=LiquidID.Lava;
                    tile.LiquidAmount=255;
                }
            }
            if(kingTrap=="build")PrepareWorkshop(p);
            else if(!Manual && Fighter.Hunt(type))PrepareHunt(p);
            if(Manual)PrepareDaylight(p);
            else if(kingTrap!="build")PrepareKit(p);
            p.miscEquips[4].SetDefaults(ItemID.GrapplingHook);
            // Keep a visible lane under the runner for approaching servants.
            bool raised=type==NPCID.EyeofCthulhu && rows>=2;
            int runway=Skel || marathon && !humanMoon?Y-rows*gap:Worm||Queen||Wall||raised?Y-gap:Y;
            if(burst>=0)runway=Y+depth;
            if(KingTrap)runway=Y-trapHeight;
            // Summon the bats outside the tower's reach before entering the arena.
            p.Bottom=new Vector2((type==NPCID.HallowBoss?RailStart:Pillar?X+Radius-4:X)*16+(KingTrap?trapOffset:DripBox?0:8),runway*16);p.velocity=Vector2.Zero;p.fallStart=runway;
            p.selectedItemState.Select(0);
            if(humanMoon)
            {
                var pilot=p.GetModPlayer<Fighter>();
                pilot.Stop();
                pilot.CallImps=pilot.RailAssist=false;
            }
        }
        if(kingTrap=="build"){
            Main.dayTime=true;Main.time=27000;
            if(age%30==1)ReadWorkshop(p);
            WaitForRound();
            return;
        }
        if(Manual){WatchDaylight(p);return;}
        int lit=Wall?(int)(p.Center.X/16):X;
        int span=Wall?56:Radius+8;
        for(int x=lit-span;x<=lit+span;x+=8)for(int y=Y-(type==NPCID.DukeFishron?Math.Min(225,Y-54):Wall?39:96);y<Y;y+=5) Lighting.AddLight(x,y,1f,.9f,.8f);
        if(burst>=0)
        {
            for(int y=Y;y<=Y+depth;y+=4)Lighting.AddLight(X,y,1,.9f,.8f);
            if(age>=start && born==0 && age%30==0)Log($"STAGE {p.Bottom.X-X*16:F0} {p.Bottom.Y-Y*16:F0} {p.wingTime:F0} {p.HeldItem.type}");
        }
        if(age<start)
        {
            if((skullKit=="imp" || Wall) && age==30)p.GetModPlayer<Fighter>().CallImps=true;
            if(Hard && age==140)
            {
                // 1.4.5 can restore the last round's summons after respawn.
                p.ClearBuff(BuffID.BatOfLight);
                p.ClearBuff(BuffID.AbigailMinion);
                foreach(var shot in Main.ActiveProjectiles)
                    if(shot.owner==p.whoAmI && (shot.minion || shot.type is ProjectileID.AbigailCounter or ProjectileID.AbigailMinion or ProjectileID.BatOfLight))
                        shot.active=false;
            }
            if(Hard && !DripBox && !SyncMoon && age==150)p.GetModPlayer<Fighter>().CallImps=true;
            return;
        }
        if(shield)
        {
            if(p.controlDash)Log("INTENT");
            if(!charging && p.eocDash>0)Log($"DASH {p.velocity.X:F1}");
            charging=p.eocDash>0;
            if(p.eocHit>=0 && p.eocHit!=bashTarget)
                Log($"BASH {Main.npc[p.eocHit].type} immune={p.immuneTime}");
            bashTarget=p.eocHit;
        }
        if(type==NPCID.Spazmatism && mounted!=p.mount.Active)
        {
            mounted=p.mount.Active;
            Log($"SHIP {(mounted?1:0)} {p.velocity.X:F1} {p.velocity.Y:F1} {p.wingTime:F0} {p.height}");
        }
        if((Queen || dayRun || type==NPCID.DukeFishron) && wet!=p.wet){wet=p.wet;Log(wet?"WET":"DRY");}
        if(saddle)
        {
            bool riding=p.mount.Active && p.mount.Type==MountID.Slime;
            if(mounted!=riding)Log($"RIDE {(riding?1:0)}");
            if(riding && falling>0 && p.velocity.Y< -6 && !p.controlJump && p.grappling[0]<0 &&
               Main.npc.Any(n=>n.active && (Skel?n.type==NPCID.SkeletronHead:Segment(n)) &&
                    Math.Abs(n.Center.X-p.Center.X)<(Skel?52:44) && n.Center.Y>p.Center.Y && n.Center.Y-p.Bottom.Y<(Skel?82:52)))
                Log($"REBOUND {falling:F1} {p.velocity.Y:F1}");
            mounted=riding;
            falling=p.velocity.Y;
        }
        if(loadouts && lastSet!=p.CurrentLoadoutIndex)
        {
            lastSet=p.CurrentLoadoutIndex;
            Log($"DRESS {lastSet} {p.armor[0].type} {p.GetEffectiveArmor(5).type}"+(Skel?$" {p.armor[4].type}":Hard?$" {p.armor[6].type} {p.slotsMinions}":""));
            if(Hard)Log($"SHARED {lastSet} {p.GetEffectiveArmor(3).type} {p.GetEffectiveArmor(4).type} {p.GetEffectiveArmor(5).type} {p.GetEffectiveArmor(8).type}");
            if(skullKit=="arc")Log($"SWAP {lastSet} {p.GetModPlayer<Fighter>().ArcHits} {p.statLife} {p.GetEffectiveArmor(1).type} {p.GetEffectiveArmor(2).type}");
        }
        if(age==start)
        {
            if(!Main.masterMode)throw new Exception("Master only");
            if(Pillar)p.Bottom=new Vector2(X*16+8,Y*16);
            if(Hard)
            {
                var pilot=p.GetModPlayer<Fighter>();
                pilot.DodgeQueen=type==NPCID.QueenSlimeBoss && File.Exists(Path.Combine(dir,"dodge.flag"));
                pilot.ArenaHalf=Radius;
                pilot.CycleEyes=type==NPCID.MoonLordCore && File.Exists(Path.Combine(dir,"cycle.flag"));
                if(pilot.CycleEyes)Log("CYCLE 1200");
                pilot.SprintMoon=marathon;
                if(pilot.SprintMoon)Log("SPRINT moon");
                if(pilot.DodgeQueen)Log("DODGE queen edge early");
                int bats=p.ownedProjectileCounts[ProjectileID.BatOfLight];
                int ghosts=p.ownedProjectileCounts[ProjectileID.AbigailMinion];
                bool clean=SyncMoon?p.slotsMinions==0 && ghosts==0 && bats==0:DripBox?p.slotsMinions==0 && ghosts==0 && bats==0 && p.statDefense>=50 && p.noKnockback && p.longInvince:p.slotsMinions==p.maxMinions && (p.inventory[1].type==ItemID.SanguineStaff ?
                    ghosts==0 && bats==p.maxMinions : bats==0 && ghosts==1);
                Log($"READY hard={Main.hardMode} hallow={p.ZoneHallow} minions={p.slotsMinions}/{p.maxMinions} tags={p.maxTagEffects} wings={p.wingTimeMax} damage={p.GetWeaponDamage(p.inventory[0])} bats={bats} ghosts={ghosts} clean={clean}");
                if(!clean || DripBox && Main.tile[X-1,Y-1].TileType!=TileID.Statues || type==NPCID.QueenSlimeBoss && !p.ZoneHallow || skullKit=="triple" && p.maxTagEffects<3)
                {
                    Log("ABORT invalid setup");
                    done=true;
                    p.GetModPlayer<Fighter>().CallImps=false;
                    if(!stay)CloseLab();
                    return;
                }
            }
            if(Fighter.Hunt(type))Log($"ZONE ocean={p.ZoneBeach} jungle={p.ZoneJungle} mech={NPC.downedMechBossAny}");
            if(dayRun)Log($"SUN day={Main.dayTime} hallow={p.ZoneHallow}");
            if(type==NPCID.Golem)Log($"TEMPLE {p.ZoneLihzhardTemple} altar={Main.tile[X+3,Y-1].TileType}");
            if(type==NPCID.CultistBoss)
                Log($"RITUAL {Terraria.GameContent.Events.CultistRitual.TrySpawning(X+18,Y,true)}");
            if(Queen)Log($"HIVE jungle={p.ZoneJungle} underground={p.Center.Y>16*Main.worldSurface}");
            if(Worm)Log($"PACE {p.maxRunSpeed:F2} {p.accRunSpeed:F2} {p.runAcceleration:F2} {p.runSlowdown:F2}");
            if(!humanMoon || NPC.MoonLordCountdown==0)p.statLife=p.statLifeMax2;
            low=p.statLife;
            if(!humanMoon || NPC.MoonLordCountdown==0)p.statMana=p.statManaMax2;
            Log($"START master={Main.masterMode} hp={p.statLife} def={p.statDefense} mana={p.statMana} crit={p.GetWeaponCrit(p.inventory[budgetArrows>=0?6:0])} crimson={p.ZoneCrimson} corrupt={p.ZoneCorrupt} platformY={Y} surfaceY={Main.worldSurface:F0} view={Fighter.View.Width}x{Fighter.View.Height}");
            if(Wall)
            {
                Log($"MINIONS {p.ownedProjectileCounts[ProjectileID.FlyingImp]} {p.maxMinions}");
                if(File.Exists(Path.Combine(dir,"dodge.flag"))){
                    p.GetModPlayer<Fighter>().DodgeWall=true;
                    Log("DODGE");
                }
            }
            if(Skel)
            {
                var fighter=p.GetModPlayer<Fighter>();
                fighter.MidRange=File.Exists(Path.Combine(dir,"mid.flag"));
                if(fighter.MidRange)Log("MID");
                if(skullKit=="star")
                    Log("CAMEO "+string.Join(" ",p.inventory.Skip(50).Take(5).Select(i=>$"{i.type}={i.stack}")));
                Log($"MINIONS {p.ownedProjectileCounts[ProjectileID.FlyingImp]} {p.maxMinions}");
                // The fixture stands the Old Man next to Scout at night and
                // invokes the game's normal Curse action, not a direct head spawn.
                int i=NPC.NewNPC(new Terraria.DataStructures.EntitySource_Misc("BossLab"),
                    (int)p.Center.X-72,(int)p.Bottom.Y,NPCID.OldMan);
                if(Main.dayTime || i>=Main.maxNPCs || Vector2.Distance(p.Center,Main.npc[i].Center)>96 || !Fighter.InSight(p,Main.npc[i]))
                    throw new InvalidOperationException("Old Man unavailable.");
                Log($"CURSE night={!Main.dayTime} distance={Vector2.Distance(p.Center,Main.npc[i].Center):F0}");
                NPC.SpawnSkeletron(p.whoAmI);
            }
            if(Wall)
            {
                var src=new Terraria.DataStructures.EntitySource_Misc("BossLab");
                NPC.NewNPC(src,(X-22)*16,(Y-gap)*16,NPCID.Guide);
                Item.NewItem(src,new Vector2((X-12)*16+4,Y*16+8),ItemID.GuideVoodooDoll);
                Log($"DOLL {Main.UnderworldLayer} {Y} {Main.masterMode}");
            }
            if(humanMoon)
            {
                Log($"HUMANREADY slot1={p.inventory[0].AffixName()} slot3={p.inventory[2].Name} stack={p.inventory[2].stack} slot8={p.inventory[7].AffixName()} heals={p.inventory[11].stack} mana={p.inventory[10].stack}");
                Main.NewText("手动模式 · 3 号位天界符，1 号位星云烈焰。准备好再召唤。",110,240,215);
            }
            else p.GetModPlayer<Fighter>().Begin(type,summon,preSpike,hold,surface);
        }
        // The referee counts every surviving segment. A split or a lost head isn't a win.
        var b=Main.npc.FirstOrDefault(z=>z.active && z.type==type);
        if(dayRun && born==0 && age%12==0)
            Log($"LURE {p.HeldItem.type} {p.itemAnimation} {p.inventory[2].stack} {p.wet} {p.ZoneHallow} {NPC.AnyNPCs(NPCID.EmpressButterfly)} {p.controlUseItem} {p.Bottom.Y/16-Y:F1}");
        if(humanMoon && born==0 && b==null && !p.dead){WaitForRound();return;}
        int total=b?.life??0, heads=0, parts=0;
        if(type==NPCID.Spazmatism)
        {
            var red=Main.npc.FirstOrDefault(n=>n.active && n.type==NPCID.Retinazer);
            b??=red;
            total+=red?.life??0;
        }
        if(Worm)
        {
            total=0;
            foreach(var n in Main.ActiveNPCs)
            {
                if(!Segment(n))continue;
                b??=n;
                total+=Math.Max(0,n.life);
                parts++;
                if(n.type==type)heads++;
            }
            if(born>0 && parts==0)won=NPC.downedBoss2 && !p.dead;
        }
        if(b!=null)
        {
            if(Pillar)
            {
                int left=type switch {NPCID.LunarTowerSolar=>NPC.ShieldStrengthTowerSolar,NPCID.LunarTowerNebula=>NPC.ShieldStrengthTowerNebula,
                    NPCID.LunarTowerVortex=>NPC.ShieldStrengthTowerVortex,_=>NPC.ShieldStrengthTowerStardust};
                if(left!=shieldLeft || born==0)Log($"WAVE {left}");
                shieldLeft=left;
            }
            if(born==0){
                if(burst>=0)foreach(var pr in Main.ActiveProjectiles)
                    if(pr.type is 470 or 238 or 482 or 244)Log($"SETUP {pr.type} {pr.timeLeft} {pr.Center.X-X*16:F0} {pr.Center.Y-Y*16:F0}");
                prepBalls=Main.projectile.Count(z=>z.active && z.owner==p.whoAmI && z.type==ProjectileID.SpikyBall);
                prepFox=Main.projectile.Count(z=>z.active && z.owner==p.whoAmI && z.type==ProjectileID.PalworldMinionFoxsparks);
                Log($"PREP {prepBalls} {prepFox} {p.Bottom.X/16-X:F1} {p.Bottom.Y/16-Y:F1}");
                born=age;Log($"BOSS {(type==NPCID.Spazmatism?total:b.lifeMax)} {b.Center.X-p.Center.X:F0} {b.Center.Y-p.Center.Y:F0}");}
            lastHp=total;
            if(KingTrap)RecordKingTrap(b,p);
            else if(DripBox)RecordBox(p);
            else if(Hard)RecordHard(p,b);
            if(age%4==0)
            {
                var a=p.Center-new Vector2(X*16,Y*16);
                var d=b.Center-p.Center;
                if(type==NPCID.Spazmatism)
                {
                    var pilot=p.GetModPlayer<Fighter>();
                    if(pilot.orbit!=0)Log("ARC");
                    if(pilot.Plume)Log("PLUME");
                }
                Log($"M {a.X:F0} {a.Y:F0} {p.velocity.X:F1} {p.velocity.Y:F1} {d.X:F0} {d.Y:F0} {b.velocity.X:F1} {b.velocity.Y:F1} {total} {p.statLife} {b.width} {b.height} {((DripBox?Fighter.ThroughGlass(p,b):Fighter.InSight(p,b))&&!RecordNPC.Hidden(b)&&b.alpha<255?1:0)} {(p.controlJump?1:0)} {(p.controlDown?1:0)} {p.grappling[0]}");
                if(Queen||Skel||Wall)
                {
                    foreach(var pr in Main.ActiveProjectiles)
                        if(pr.hostile && pr.type==(Wall?ProjectileID.EyeLaser:Skel?ProjectileID.Skull:ProjectileID.QueenBeeStinger) && Vector2.DistanceSquared(pr.Center,p.Center)<720*720)
                            Log($"STING {pr.Center.X-p.Center.X:F0} {pr.Center.Y-p.Center.Y:F0}");
                }
                if(Worm)
                {
                    int ageSinceSeen=p.GetModPlayer<Fighter>().WormAimAge;
                    if(ageSinceSeen>=0)Log($"AIM {Main.MouseWorld.X-p.Center.X:F0} {Main.MouseWorld.Y-p.Center.Y:F0} {ageSinceSeen}");
                    var line=new System.Text.StringBuilder($"W {parts} {heads}");
                    foreach(var n in Main.ActiveNPCs)
                        if(Segment(n) || n.type is NPCID.VileSpit or NPCID.VileSpitEaterOfWorlds)
                        {
                            var v=n.Center-p.Center;
                            if(Math.Abs(v.X)<820 && Math.Abs(v.Y)<560)
                                line.Append($" {n.type} {n.whoAmI} {v.X:F0} {v.Y:F0}");
                        }
                    Log(line.ToString());
                }
                else foreach(var n in Main.ActiveNPCs)
                    if(n!=b&&!n.friendly&&n.damage>0&&n.type is not (NPCID.TheDestroyerBody or NPCID.TheDestroyerTail) && Vector2.DistanceSquared(n.Center,p.Center)<(Skel||Wall||Hard?760*760:380*380))
                        Log($"N {n.type} {n.whoAmI} {n.Center.X-p.Center.X:F0} {n.Center.Y-p.Center.Y:F0} {n.velocity.X:F1} {n.velocity.Y:F1}");
                foreach(var pr in Main.ActiveProjectiles)
                    if(pr.hostile && Vector2.DistanceSquared(pr.Center,p.Center)<(Wall||Hard?720*720:380*380))
                        Log($"D {pr.type} {pr.Center.X-p.Center.X:F0} {pr.Center.Y-p.Center.Y:F0} {pr.velocity.X:F1} {pr.velocity.Y:F1}"+(type==NPCID.QueenSlimeBoss?$" {pr.whoAmI}":type==NPCID.Spazmatism?$" {pr.extraUpdates+1} {pr.width} {pr.alpha}":""));
            }
            if((Queen || type==NPCID.Plantera) && age%60==0 && !p.ZoneJungle)Log("OUTSIDE");
            if(age%60==0)Log($"P {p.statLife} {total} {p.Center.X/16-X:F0} {p.Bottom.Y/16-Y:F0} {p.statMana} {hits}");
        }
        if(p.controlHook)Log($"HOOK {(Main.MouseWorld.X-p.Center.X)/16:F1} {(Main.MouseWorld.Y-p.Center.Y)/16:F1}");
        low=Math.Min(low,p.statLife);
        // End the stationary drill at the last kill. This is scoring only.
        bool cleared=hold && eyeKilled && !p.dead && b!=null && !Main.npc.Any(z=>z.active && z.type==NPCID.Creeper);
        int wait=type is NPCID.DukeFishron or NPCID.CultistBoss or NPCID.MoonLordCore?2400:burst>=0?900:620;
        bool stalled=KingTrap && born>0 && age-born>1250 && b!=null && b.life==b.lifeMax;
        bool timedOut=stalled||born==0&&age>start+wait||age-start>=(DripBox||ColumnTrap||KingTrap&&Main.getGoodWorld?21600:Pillar||type is NPCID.DukeFishron or NPCID.MoonLordCore?16200:10800);
        if(cleared||p.dead||won||flawless&&hits>0||born>0&&b==null||!humanMoon&&timedOut)
        {
            done=true;
            p.GetModPlayer<Fighter>().Stop();
            if(skullKit=="duo")Log($"AMMO {542-p.inventory[54].stack-p.inventory[55].stack}");
            else if((Skel||Wall) && skullKit is not ("staff" or "beegun"))Log($"AMMO {(skullKit=="star"?300:500)-p.inventory[54].stack}");
            if(budgetArrows>=0)Log($"LEFT {p.inventory[55].stack}");
            if(flawless)Log("FLAWLESS");
            if(DripBox)StopBox(p);
            if(KingTrap)StopKingTrap(p);
            Log($"FLAMES {flames}");
            if(burst==Circuit)Log($"PAD {Main.tile[X,Y+depth].HasTile} {Main.tile[X,Y+depth].TileType}");
            Log($"END won={won} p1={cleared} dead={p.dead} hits={hits} min={low} hp={p.statLife} remaining={(won?0:lastHp)} ticks={(born==0?0:age-born)} shots={shots} pots={p.inventory[10].stack}");
            if(humanMoon)Main.NewText("手动实战已记录。",110,240,215);
            else if(!stay)CloseLab();
            else
            {
                foreach(var npc in Main.ActiveNPCs)npc.active=false;
                foreach(var pr in Main.ActiveProjectiles)pr.active=false;
                Main.instance.TargetElapsedTime=TimeSpan.FromSeconds(1.0/20);
            }
        }
    }

    public class RecordNPC : GlobalNPC
    {
        public override void OnSpawn(NPC n,Terraria.DataStructures.IEntitySource source)
        {
            if(ready && !done && type==NPCID.MoonLordCore && n.type==NPCID.MoonLordFreeEye)
                Log($"TRUEEYE {n.whoAmI}");
        }

        // The Moon Lord skips the ordinary NPC draw pass. Confirm that the
        // special pass actually drew this part before allowing it as a target.
        static readonly uint[] drawn=new uint[Main.maxNPCs];
        public override void PostDraw(NPC n,Microsoft.Xna.Framework.Graphics.SpriteBatch batch,Vector2 screenPos,Color drawColor)
        {
            if(ready && !done && type==NPCID.MoonLordCore && n.type is NPCID.MoonLordHead or NPCID.MoonLordHand or NPCID.MoonLordCore)
                drawn[n.whoAmI]=Main.GameUpdateCount;
        }
        internal static bool Hidden(NPC n)=>n.hide && (!(n.type is NPCID.MoonLordHead or NPCID.MoonLordHand or NPCID.MoonLordCore)
            || Main.GameUpdateCount-drawn[n.whoAmI]>5);

        public override void EditSpawnRate(Player player,ref int spawnRate,ref int maxSpawns)
        {
            if(ready && (!Pillar || age<start || done))maxSpawns=0;
        }
        public override void OnKill(NPC n)
        {
            if(!ready||done)return;
            if(type==NPCID.Spazmatism)
            {
                twinKills|=n.type switch {NPCID.Spazmatism=>1,NPCID.Retinazer=>2,_=>0};
                won=twinKills==3;
            }
            else if(!Worm && n.type==type)won=true;
            if(n.type==NPCID.Creeper)eyeKilled=true;
            Log($"KILL {n.type}");
        }
        public override void OnHitByItem(NPC n,Player p,Item item,NPC.HitInfo hit,int damageDone)
        {
            if(ready&&!done)Log($"MELEE {n.type} {item.type} {damageDone} {n.life}");
        }
        public override void OnHitByProjectile(NPC n,Projectile pr,NPC.HitInfo hit,int damageDone)
        {
            if(ready&&!done)Log($"HIT {n.type} {pr.type} {damageDone} {n.life}"+(marathon && pr.type is 634 or 635?$" {pr.whoAmI}":Worm?$" {pr.whoAmI} {n.whoAmI}":type==NPCID.Spazmatism && pr.type==ProjectileID.SkyFracture?$" {pr.whoAmI} {(Fighter.View.Intersects(n.Hitbox)?1:0)}":""));
        }
    }
    public class Shot : GlobalProjectile
    {
        public override void OnSpawn(Projectile pr,Terraria.DataStructures.IEntitySource src)
        {
            if(!ready || done)return;
            // Referee only. Attribute the attacks after the fight without
            // exposing enemy timers or projectile ownership to the driver.
            if(type==NPCID.MoonLordCore && src is Terraria.DataStructures.EntitySource_Parent parent &&
               parent.Entity is NPC source && source.type==NPCID.MoonLordFreeEye)
            {
                var offset=source.Center-Main.LocalPlayer.Center;
                Log($"EYEFIRE {source.whoAmI} {pr.type} {offset.X:F0} {offset.Y:F0} {Main.LocalPlayer.velocity.X:F1}");
            }
            if((Wall && pr.type==ProjectileID.EyeLaser)||(Queen && pr.type==ProjectileID.QueenBeeStinger)||(Skel && pr.type==ProjectileID.Skull))Log($"FIRE {pr.velocity.Length():F1}");
            if(burst==Circuit && pr.type==ProjectileID.Explosives)Log($"PULSE {pr.Center.X-X*16:F0} {pr.Center.Y-Y*16:F0}");
            if(type==NPCID.QueenSlimeBoss && (pr.type==922 || pr.type==926 && pr.velocity.X>8.9f))
                Log($"QUEENMOVE {pr.type}");
            if(pr.owner!=Main.myPlayer)return;
            if(Manual && pr.type==ProjectileID.ChlorophyteBullet)
                Log($"SHOT {pr.velocity.X:F1} {pr.velocity.Y:F1} {pr.type}");
            if(Hard && pr.friendly)
            {
                if(skullKit is "arc" or "crit" && pr.type==Main.LocalPlayer.inventory[0].shoot)
                {
                    var aim=Main.MouseWorld-Main.LocalPlayer.Center;
                    var from=pr.Center-Main.LocalPlayer.Center;
                    Log($"ARC {aim.X:F0} {aim.Y:F0} {from.X:F0} {from.Y:F0} {pr.velocity.X:F0} {pr.velocity.Y:F0}");
                }
                if(burst>=0 && pr.type is 470 or 237 or 238 or 482 or 243 or 244)
                    Log($"CAST {pr.type} {pr.timeLeft} {pr.Center.X-X*16:F0} {pr.Center.Y-Y*16:F0}");
                if(marathon && !humanMoon && pr.type is 634 or 635)
                    Log($"BLAZE {pr.whoAmI} {(Main.LocalPlayer.GetModPlayer<Fighter>().blind?1:0)}");
                if(!DripBox && (ProjectileID.Sets.IsAWhip[pr.type] || pr.type==Main.LocalPlayer.inventory[0].shoot))shots++;
                if(DripBox && pr.arrow)
                {
                    if(shots<6)Log($"RAIN {pr.Center.X-X*16:F0} {pr.Center.Y-Y*16:F0} {pr.velocity.Y:F1} {pr.extraUpdates+1}");
                    shots++;
                }
                if((type==NPCID.Spazmatism || type==NPCID.DukeFishron) && pr.type==ProjectileID.SkyFracture)
                {
                    var aim=Main.MouseWorld-Main.LocalPlayer.Center;
                    bool outside=Main.npc.Any(eye=>eye.active && eye.type==NPCID.Spazmatism && !Fighter.View.Intersects(eye.Hitbox));
                    Log($"SWORDCAST {aim.X:F0} {aim.Y:F0} {pr.velocity.Length()*(1+pr.extraUpdates):F1} {pr.whoAmI} {(Main.LocalPlayer.GetModPlayer<Fighter>().blind?1:0)} {(outside?1:0)}");
                }
                if(ProjectileID.Sets.IsAWhip[pr.type])
                    Log($"SWING {pr.type} {pr.damage} {pr.tagEffectType} {Main.LocalPlayer.GetModPlayer<Fighter>().Sweep}");
                return;
            }
            if(pr.type==ProjectileID.PalworldMinionFoxsparksFlames) flames++;
            if(Skel && skullKit=="beegun" && pr.type is ProjectileID.Bee or ProjectileID.GiantBee)
            {
                // The gun can launch several bees per use. Count projectiles.
                shots++;Log($"SHOT {pr.velocity.X:F1} {pr.velocity.Y:F1} {pr.type}");
            }
            else if(((Skel||Wall) && pr.type==ProjectileID.BeeArrow || (Skel||Wall) && skullKit=="star" && pr.type==ProjectileID.StarCannonStar || pr.type==ProjectileID.DemonScythe || pr.type is >= ProjectileID.AmethystBolt and <= ProjectileID.DiamondBolt || pr.type==ProjectileID.JestersArrow || pr.type==ProjectileID.BladeOfGrass || pr.type==ProjectileID.SpikyBall || pr.type==ProjectileID.PalworldMinionFoxsparks))
            {shots++;Log($"SHOT {pr.velocity.X:F1} {pr.velocity.Y:F1} {pr.type}"+(Worm?$" {pr.whoAmI} {Main.LocalPlayer.GetModPlayer<Fighter>().WormAimAge}":""));}
        }
    }
    public class Damage : ModPlayer
    {
        public override void OnHurt(Player.HurtInfo info)
        {
            if(!ready||Player!=Main.LocalPlayer||done||age<start)return;
            int i=info.DamageSource.SourceNPCIndex;
            var n=i>=0&&i<Main.maxNPCs?Main.npc[i]:null;
            hits++;
            Log($"HURT {info.Damage} npc={n?.type} index={i} projectile={info.DamageSource.SourceProjectileType}");
        }
    }
}
