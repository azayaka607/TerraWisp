using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Enums;

namespace BossLab;

public partial class Trial
{
    static string kingTrap;
    internal static bool DropTrap=>kingTrap=="drop";
    internal static bool ColumnTrap=>kingTrap=="column";
    internal static bool KingTrap=>kingTrap is "cross" or "stairs" or "double" or "tall" || DropTrap || ColumnTrap;
    static int kingWarps;
    static int trapOffset,trapHeight,trapArrows;
    static float maxShift;
    static bool previousWorthy;

    static string lastDrawing;
    static void PrepareWorkshop(Player p)
    {
        p.GetModPlayer<Fighter>().Stop();
        int[] gear=[ItemID.Wood,ItemID.WoodPlatform,ItemID.PlatinumHammer,ItemID.PlatinumPickaxe,
            ItemID.Rope,ItemID.Torch,ItemID.StoneBlock,ItemID.WorkBench,ItemID.PlatinumBow,ItemID.SlimeCrown];
        for(int i=0;i<gear.Length;i++){
            p.inventory[i].SetDefaults(gear[i]);
            p.inventory[i].stack=i is 2 or 3 or 8 ? 1 : i==9 ? 5 : Math.Min(p.inventory[i].maxStack,999);
        }
        p.inventory[54].SetDefaults(ItemID.JestersArrow);
        p.inventory[54].stack=800;
        p.miscEquips[3].SetDefaults(ItemID.CosmicCarKey);
        p.armor[3].SetDefaults(ItemID.ArchitectGizmoPack);
        p.statLife=400;
        lastDrawing=null;
        Main.NewText("自由搭建 · 1 木块  2 平台  3 锤  4 镐  R 飞碟。不会自动召唤。",135,245,210);
        Log("WORKSHOP");
    }

    static void ReadWorkshop(Player p)
    {
        var rows=new System.Text.StringBuilder();
        rows.AppendLine($"feet {(p.Bottom.X-X*16)/16:F2} {(Y*16-p.Bottom.Y)/16:F2}");
        for(int h=48;h>=-5;h--){
            for(int x=-60;x<=60;x++){
                var t=Main.tile[X+x,Y-h];
                rows.Append(!t.HasTile?'.':t.IsHalfBlock?'_':t.Slope switch {
                    SlopeType.SlopeDownLeft=>'/', SlopeType.SlopeDownRight=>'\\',
                    SlopeType.SlopeUpLeft=>'<', SlopeType.SlopeUpRight=>'>',
                    _=>t.TileType switch {TileID.Platforms=>'=',TileID.Dirt=>'D',TileID.Rope=>'|',TileID.Torches=>'*',TileID.Stone=>'S',_=>'#'}
                });
            }
            rows.AppendLine();
        }
        string drawing=rows.ToString();
        if(lastDrawing==drawing)return;
        File.WriteAllText(Path.Combine(dir,"workshop.txt"),drawing);
        lastDrawing=drawing;
    }

    static void PrepareKingTrap(Player p)
    {
        // Start on the middle of the floor unless P marks a raised platform.
        var plan=File.ReadAllLines(Path.Combine(dir,"layout.txt"));
        int half=plan[1].Length/2;
        trapOffset=plan[1].Length%2*8;
        trapHeight=0;
        int style=DropTrap?new Item(ItemID.BorealWoodPlatform).placeStyle:0;
        for(int row=1;row<plan.Length;row++)
        for(int dx=-half;dx<plan[1].Length-half;dx++)
        {
            char c=plan[row][dx+half];
            var tile=Main.tile[X+dx,Y-plan.Length+row+1];
            tile.ClearEverything();
            if(c=='.')continue;
            tile.HasTile=true;
            tile.TileType=c is '=' or 'P' or 'L'?TileID.Platforms:c=='D'?TileID.Dirt:TileID.WoodBlock;
            if(tile.TileType==TileID.Platforms)tile.TileFrameY=(short)(style*18);
            if(c=='P'){
                // The column's right slope starts one tile to the right of P.
                trapOffset=16*dx+(ColumnTrap?16-p.width/2:8);
                trapHeight=plan.Length-row-1;
            }
            if(c=='_')tile.IsHalfBlock=true;
            if(c=='/')tile.Slope=SlopeType.SlopeDownLeft;
            if(c is '\\' or 'L')tile.Slope=SlopeType.SlopeDownRight;
            if(c=='<')tile.Slope=SlopeType.SlopeUpLeft;
            if(c=='>')tile.Slope=SlopeType.SlopeUpRight;
        }
        for(int x=X-half-1;x<=X+half+1;x++)for(int y=Y-plan.Length;y<=Y;y++)WorldGen.SquareTileFrame(x,y);
        p.inventory[0].SetDefaults(plan[0] switch{
            "mace"=>ItemID.FlamingMace, "sword"=>ItemID.PlatinumBroadsword, _=>ItemID.PlatinumBow
        });
        previousWorthy=Main.getGoodWorld;
        Main.getGoodWorld=File.Exists(Path.Combine(dir,"worthy.flag"));
        trapArrows=Main.getGoodWorld || ColumnTrap?800:400;
        if(plan[0]=="bow"){
            p.inventory[54].SetDefaults(ItemID.JestersArrow);
            p.inventory[54].stack=trapArrows;
        }
        p.ConsumedLifeCrystals=0;
        kingWarps=0;
        maxShift=0;
        Log($"TRAP {kingTrap} kit={plan[0]} weapon={p.inventory[0].type} ammo={p.inventory[54].type} worthy={Main.getGoodWorld}");
    }

    // Referee only. Compare actual positions, including teleports into the booth.
    static void RecordKingTrap(NPC b,Player p)
    {
        maxShift=Math.Max(maxShift,Vector2.Distance(p.Bottom,new Vector2(X*16+trapOffset,(Y-trapHeight)*16)));
        if(ColumnTrap && (age-born)%30==0){
            bool clear=Collision.CanHitLine(b.Center,0,0,p.Center,0,0);
            Log($"VIEW clear={clear} dy={b.Top.Y-p.Bottom.Y:F0} charge={b.ai[2]:F0}");
        }
        // First tick of reappearing, including a warp back to the exact same spot.
        if(b.ai[1]==6 && b.ai[0]==0)
        {
            kingWarps++;
            Log($"WARP {(b.Bottom.X-p.Bottom.X)/16:F1} {(b.Bottom.Y-p.Bottom.Y)/16:F1} hp={b.life} size={b.width}x{b.height}");
        }
    }

    static void StopKingTrap(Player p)
    {
        Main.getGoodWorld=previousWorthy;
        int arrows=p.inventory[0].type==ItemID.PlatinumBow?trapArrows-p.inventory[54].stack:0;
        Log($"TRAPEND {kingTrap} arrows={arrows} warps={kingWarps} moved={maxShift:F1}");
    }
}

public partial class Fighter
{
    // Drop through the bridge during the first teleport wind-up, using the summon clock.
    void ShootUp(Player p)
    {
        p.controlLeft=p.controlRight=p.controlUp=p.controlDown=p.controlJump=p.controlHook=false;
        if(Trial.DropTrap)p.controlDown=Main.GameUpdateCount-fightAt is >=341 and <365;
        p.controlUseItem=false;
        if(p.HeldItem.type==ItemID.FlamingMace && p.channel){p.controlUseItem=true;return;}
        if(p.itemAnimation>0)return;
        p.selectedItemState.Select(0);
        var aim=p.Center-new Vector2(0,160);
        if(Trial.DropTrap || Trial.ColumnTrap){
            foreach(var n in Main.ActiveNPCs)
                if(n.type==NPCID.KingSlime && !n.hide && n.alpha<255 && InSight(p,n)){aim=n.Center;break;}
        }
        Aim(aim);
        p.controlUseItem=p.releaseUseItem || p.HeldItem.autoReuse || p.HeldItem.channel;
    }
}
