using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace BossLab;

public partial class Trial
{
    static bool DripBox=>type==NPCID.DukeFishron && skullKit=="drip";
    static int drippers;

    static void PrepareDripBox(Player p)
    {
        // Two tiles wide, three high. Cast through the open right wall.
        // Blue actuates only that wall. Red connects only timer and statue.
        for(int x=X-2;x<=X+1;x++)
        for(int y=Y-4;y<Y;y++)
        {
            var tile=Main.tile[x,y];
            if(y>Y-4 && x>=X-1 && x<=X)continue;
            tile.HasTile=true;
            tile.TileType=TileID.Glass;
            if(x==X+1 && y>Y-4){tile.HasActuator=true;tile.IsActuated=true;}
        }
        var statue=new Item(ItemID.DripplerStatue);
        WorldGen.Place2xX(X-1,Y-1,TileID.Statues,statue.placeStyle);
        WorldGen.PlaceTile(X-1,Y-5,TileID.Timers,true,false,-1,new Item(ItemID.TimerOneHalfSecond).placeStyle);
        WorldGen.PlaceTile(X,Y-5,TileID.Switches,true,false);
        for(int y=Y-5;y<Y;y++)
        {
            var blue=Main.tile[X+1,y];blue.BlueWire=true;
            var red=Main.tile[X-1,y];red.RedWire=true;
        }
        var button=Main.tile[X,Y-5];button.BlueWire=true;
        drippers=0;
        Log($"BOX {Main.tile[X-1,Y-1].TileType} {Main.tile[X-1,Y-5].TileType} {button.TileType} style={statue.placeStyle}");
        int[] gear=[ItemID.AdamantiteMask,ItemID.AdamantiteBreastplate,ItemID.AdamantiteLeggings,
            ItemID.CobaltShield,ItemID.CrossNecklace,ItemID.FleshKnuckles,ItemID.CharmofMyths,
            ItemID.MagicQuiver,ItemID.RangerEmblem,ItemID.WormScarf];
        for(int i=0;i<gear.Length;i++)
        {
            p.armor[i].SetDefaults(gear[i]);
            if(i>=3)p.armor[i].Prefix(PrefixID.Warding);
            Log($"EQUIP {i} {p.armor[i].AffixName()}");
        }
        p.inventory[0].SetDefaults(ItemID.DaedalusStormbow);
        p.inventory[55].SetDefaults(ItemID.IchorArrow);
        p.inventory[55].stack=999;
        foreach(int id in new[]{ItemID.ArcheryPotion,ItemID.IronskinPotion,ItemID.RegenerationPotion,
            ItemID.Burger,ItemID.LifeforcePotion,ItemID.EndurancePotion,ItemID.WrathPotion})
        {
            var potion=new Item(id);
            p.AddBuff(potion.buffType,potion.buffTime);
        }
        Log($"KIT drip {p.inventory[0].Name} {p.inventory[55].Name}");
    }

    static void RecordBox(Player p)
    {
        if(age!=born && age%30!=0)return;
        int count=Main.npc.Count(n=>n.active && n.type==NPCID.Drippler);
        if(count!=drippers || age==born || age%300==0)
        {
            drippers=count;
            int touching=Main.npc.Count(n=>n.active && n.type==NPCID.Drippler && n.Hitbox.Intersects(p.Hitbox));
            var drip=Main.npc.FirstOrDefault(n=>n.active && n.type==NPCID.Drippler);
            Log($"DRIP {count} touching={touching} shut={!Main.tile[X+1,Y-2].IsActuated} timer={Main.tile[X-1,Y-5].TileFrameY} summons={p.slotsMinions} power={drip?.damage}");
        }
    }

    static void StopBox(Player p)
    {
        if(Main.tile[X-1,Y-5].TileFrameY!=0)Wiring.HitSwitch(X-1,Y-5);
        Log($"BOXEND {drippers} arrows={999-p.inventory[55].stack} summons={p.slotsMinions}");
    }
}

public partial class Fighter
{
    void SealBox(Player p)
    {
        // Both controls are directly above the player, within normal reach.
        int x=X(p),y=Feet(p)-4;
        if(Main.tile[x,y].TileType==TileID.Switches && Main.tile[x+1,y+2].IsActuated)
            Wiring.HitSwitch(x,y);
        if(Main.tile[x-1,y].TileType==TileID.Timers && Main.tile[x-1,y].TileFrameY==0)
            Wiring.HitSwitch(x-1,y);
    }

    // Clear glass blocks projectiles but lets us see an illuminated target.
    // Still reject opaque tiles, darkness and anything outside the camera.
    internal static bool ThroughGlass(Player p,Entity target)
    {
        if(!View.Intersects(target.Hitbox))return false;
        var cell=target.Center.ToTileCoordinates();
        if(!WorldGen.InWorld(cell.X,cell.Y,1) || Lighting.Brightness(cell.X,cell.Y)<=.04f)return false;
        var ray=target.Center-p.Center;
        int steps=(int)(ray.Length()/3)+1;
        for(int i=1;i<=steps;i++)
        {
            var at=(p.Center+ray*(i/(float)steps)).ToTileCoordinates();
            if(IsWall(at.X,at.Y) && Main.tile[at.X,at.Y].TileType!=TileID.Glass)return false;
        }
        return true;
    }

    void StormBow(Player p)
    {
        p.controlLeft=p.controlRight=p.controlJump=p.controlDown=p.controlDash=p.controlUseItem=false;
        NPC fish=null;
        foreach(var n in Main.ActiveNPCs)
        {
            if(n.type!=NPCID.DukeFishron || n.hide || n.alpha>=255 || !ThroughGlass(p,n))continue;
            fish=n;
            break;
        }
        int now=(int)Main.GameUpdateCount;
        duke.Watch(fish,p,now);
        if(duke.observed==0 || now-duke.observed>42 || p.itemAnimation>0 || p.itemTime>0)return;
        // Ichor arrows in this kit fall about 32 px per tick. Follow the
        // middle of the volley until it crosses the predicted body.
        var at=duke.at-p.Center;
        var speed=duke.speed;
        int side=duke.side,spin=duke.spin;
        for(int tick=duke.observed+1;tick<=now+38;tick++)
        {
            StepDuke(tick,duke.next,duke.start+duke.Run,Vector2.Zero,ref at,ref speed,ref side,ref spin);
            if((tick-now)*32>=775+at.Y)break;
        }
        // When the fish passes through the roof, cover the exit side.
        if(Math.Abs(at.X)<86)at.X=speed.X>=0?86:-86;
        at.Y=Math.Min(at.Y,-32);
        var point=p.Center+at;
        Aim(Vector2.Clamp(point,new Vector2(View.Left+10,View.Top+10),new Vector2(View.Right-10,View.Bottom-10)));
        p.selectedItemState.Select(0);
        p.ChangeDir(at.X>0?1:-1);
        if(p.HeldItem.type==ItemID.DaedalusStormbow)
            p.controlUseItem=p.releaseUseItem;
    }
}
