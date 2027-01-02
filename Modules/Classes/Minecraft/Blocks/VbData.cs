/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/VbData.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2027  Goldentrophy Software
 * https://tianjo.cc/goldentrophy/iis.Stupid.Menu
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

using System;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    public enum VbTool : byte { Pick, Axe, Spade, Blade, None }
    public enum VbShape : byte { Cube, Cutout, Torch, Ladder, Door, Fluid, Slab, Model }
    /// <summary>What using something with a held item does: nothing, it works, it works and takes one of the item, or it works and wears the tool.</summary>
    public enum VbAsk : byte { No, Yes, Takes, Wears }
    public enum VbWear : byte { Head, Chest, Arms, None }

    /// <summary>One box of a block model, in pixels from 0 to 16. Its front looks along -z, towards the player who placed it with turn 0.</summary>
    public sealed class VbPart
    {
        public Vector3 from, to, pivot = new Vector3(8f, 8f, 8f);
        /// <summary>Turns the box around its pivot, then the whole block around its middle.</summary>
        public Quaternion turn = Quaternion.identity, whole = Quaternion.identity;
        /// <summary>One layer for every side, or one for each side in the order of VbWorld.Sides. -1 leaves that side out.</summary>
        public int[] tiles;
        /// <summary>For each side left, top, right and bottom in pixels of the picture. Null or all 0 takes the part of the picture where the side is.</summary>
        public Vector4[] uv;
        /// <summary>Glow is always bright. Clear has holes where the picture is clear. Blend is see-through. Soft has nothing to touch. Flows is see-through and moves like water. Even is as bright on its sides as on top, like plants.</summary>
        public bool glow, clear, blend, soft, even, flows;

        public VbPart(float x0, float y0, float z0, float x1, float y1, float z1, params int[] tiles)
        {
            from = new Vector3(x0, y0, z0);
            to = new Vector3(x1, y1, z1);
            this.tiles = tiles;
        }

        public static VbPart[] Turned(VbPart[] parts, Quaternion turn) => Array.ConvertAll(parts, part =>
        {
            VbPart copy = (VbPart)part.MemberwiseClone();
            copy.whole = turn * part.whole;
            return copy;
        });

        /// <summary>Quaternion.Euler without Unity's native code, so the tests can run it.</summary>
        public static Quaternion Euler(float x, float y, float z)
        {
            static Quaternion Around(Vector3 axis, float degrees)
            {
                float half = degrees * Mathf.Deg2Rad * 0.5f;
                axis *= Mathf.Sin(half);
                return new Quaternion(axis.x, axis.y, axis.z, Mathf.Cos(half));
            }
            return Around(new Vector3(0f, 1f, 0f), y) * Around(new Vector3(1f, 0f, 0f), x) * Around(new Vector3(0f, 0f, 1f), z);
        }

        /// <summary>The four turns of a block, by the turn of who placed it.</summary>
        public static VbPart[][] Turns(params VbPart[] parts) => new[] { parts, Turned(parts, Euler(0f, 90f, 0f)), Turned(parts, Euler(0f, 180f, 0f)), Turned(parts, Euler(0f, 270f, 0f)) };
    }

    /// <summary>Gives the value of the cell this far away.</summary>
    public delegate ushort VbNear(int x, int y, int z);

    /// <summary>Where a player wants to put a block.</summary>
    public struct VbSpot
    {
        public Vector3Int cell, against;
        /// <summary>Side is the one of against that they point at. Turn is where they look: 0 is +z, 1 is +x, 2 is -z, 3 is -x. Pitch is in degrees, down is above 0.</summary>
        public int side, turn;
        /// <summary>Yaw is where they look in degrees.</summary>
        public float pitch, yaw;
        public Vector3 point;
    }

    /// <summary>A player uses a block, or an item on a cell. Only the host runs these.</summary>
    public struct VbTouch
    {
        public Vector3Int cell;
        public int side, actor;
        public ushort held;
        /// <summary>The item they gave for it. Empty when it takes none and in creative.</summary>
        public VbStack stack;
        public bool Paid => VbWorld.Creative || !stack.Empty;
    }

    public sealed class VbBlock
    {
        public byte id, tier, light;
        public string name;
        /// <summary>Seconds to break it by hand. Below 0 it can not be broken.</summary>
        public float hardness;
        public VbTool tool = VbTool.None;
        public VbShape shape;
        /// <summary>Without the right tool it breaks slower and drops nothing.</summary>
        public bool needsTool, falls, flammable;
        public ushort drop;
        /// <summary>Points for breaking it with the right tool and how many more it can be at random, how many items it holds, and how many values its meta has. Meta ends at 127.</summary>
        public byte learn, learnMore, slots;
        public int metas = 8;
        /// <summary>How high you stand on it, 1 is the whole cell.</summary>
        public float high = 1f;
        /// <summary>The same by meta, for what is not always as high.</summary>
        public Func<int, float> tall;
        /// <summary>Creatures never step onto it. Joins shows arms to both sides in its icon.</summary>
        public bool fence, joins;
        /// <summary>You can walk through it. Clear is for a cube with holes in its picture, leafy for leaves.</summary>
        public bool passes, clear, leafy;
        /// <summary>With this meta you can walk through it, like an open door.</summary>
        public Func<int, bool> open;
        /// <summary>soft, wood, stone or snow. Null goes by the tool.</summary>
        public string sound;

        // How it looks. These run on other threads too, so they only use what they are given
        /// <summary>Meta and side to the layer of a cube.</summary>
        public Func<int, int, int> face;
        /// <summary>The boxes of a Model. Return the same arrays every time.</summary>
        public Func<int, VbNear, VbPart[]> look;
        public Func<int, int> shine;
        /// <summary>The part of the cell you can point at, in pixels. Null is all of it.</summary>
        public Func<int, Bounds> reach;

        // What the player's own game asks
        /// <summary>The value to place, 0 for not here. Null is meta 0.</summary>
        public Func<VbSpot, ushort> aim;
        /// <summary>Opens something that only this player sees. True when it did.</summary>
        public Func<Vector3Int, bool> opens;
        public Func<int, VbItem, VbAsk> ask;
        public Func<int, VbItem, string> hint;

        // What the host does
        public Func<VbTouch, bool> use;
        /// <summary>It or a cell next to it changed. Also runs for every block of a world that was just opened.</summary>
        public Action<Vector3Int> near;
        /// <summary>A random moment, about every 68 seconds like in Minecraft.</summary>
        public Action<Vector3Int> random;
        /// <summary>What VbWorld.Later asked for, with its number.</summary>
        public Action<Vector3Int, int> later;
        public Action<Vector3Int, ushort> placed, gone;
        /// <summary>It fell down to this cell, from this many cells above.</summary>
        public Action<Vector3Int, int> lands;
        /// <summary>If it can be here with this value. When not, it breaks.</summary>
        public Func<Vector3Int, ushort, bool> stays;
        /// <summary>The other half of a block of two cells.</summary>
        public Func<Vector3Int, ushort, (Vector3Int cell, ushort value)> pair;
        /// <summary>What it drops, with the held item. Null is one of drop.</summary>
        public Func<Vector3Int, ushort, VbItem, IEnumerable<VbStack>> loot;
        /// <summary>The item of this meta, for a block that comes in colors or woods. It drops that one too.</summary>
        public Func<int, ushort> item;
        /// <summary>If this slot takes this item.</summary>
        public Func<int, VbItem, bool> holds;

        public int Light(int meta) => shine?.Invoke(meta) ?? light;
        public float High(int meta) => tall?.Invoke(meta) ?? high;
        public bool Solid => !passes && shape != VbShape.Torch && shape != VbShape.Fluid && shape != VbShape.Ladder;
        public bool Opaque => shape == VbShape.Cube;
    }

    public sealed class VbItem
    {
        public ushort id, durability;
        public string name;
        public byte stack = 64, tier, armour;
        public VbTool tool = VbTool.None;
        public VbWear wear = VbWear.None;
        public float speed = 1f, damage = 1f, fuel;
        public int food;
        /// <summary>What is left of it after eating.</summary>
        public ushort leaves;
        public ushort cooked;
        /// <summary>Its layer in the pictures. 0 is the usual place, or drawn as a block.</summary>
        public int tile;
        /// <summary>Recipes that need this other item take it too.</summary>
        public ushort like;
        /// <summary>It is held by a handle like a tool, also when it is none of VbTool.</summary>
        public bool handle;
        public bool Handled => handle || tool != VbTool.None;
        /// <summary>The creative tab. Null goes by what it is.</summary>
        public string tab;
        /// <summary>The block it places, for an item that is not a block itself.</summary>
        public byte places;
        /// <summary>This goes into the meta of the block it places: the color or the wood.</summary>
        public byte meta;
        /// <summary>The player's own game asks if it does something on this cell. True is for a cell of the map and not a block.</summary>
        public Func<Vector3Int, bool, VbAsk> ask;
        /// <summary>The host does it.</summary>
        public Func<VbTouch, bool> use;
        /// <summary>The player's own game: used without a target, like throwing it. True when it did something.</summary>
        public Func<bool> cast;
    }

    public struct VbStack
    {
        public ushort id, wear;
        public byte count;
        /// <summary>Its enchantments and what an anvil did to it, packed by VbMagic.</summary>
        public ulong magic;
        public bool Empty => id == 0 || count == 0;
        public VbItem Item => VbData.Item(id);
        public VbStack(ushort id, int count = 1, ushort wear = 0, ulong magic = 0)
        {
            this.id = id;
            this.count = (byte)Math.Max(0, Math.Min(255, count));
            this.wear = wear;
            this.magic = magic;
        }

        /// <summary>The same with another count. Use this to split or stack things, so nothing about them is lost.</summary>
        public VbStack With(int count) => new VbStack(id, count, wear, magic);
        public bool Stacks(VbStack other) => id == other.id && wear == other.wear && magic == other.magic;
    }

    public sealed class VbRecipe
    {
        public VbStack makes;
        public (ushort id, int count)[] needs;
        public bool bench;
        /// <summary>It does not take items that are only like the ones it needs.</summary>
        public bool exact;
        public bool Takes(ushort need, VbStack stack) => !stack.Empty && (stack.id == need || !exact && stack.Item.like == need);
    }

    /// <summary>Every block, item and recipe of Minecraft. Ids are in saves and packets, so never reuse one.</summary>
    public static partial class VbData
    {
        public const byte Loam = 1, MossLoam = 2, Shale = 3, Rubble = 4, Basalt = 5, Silt = 6, Heartwood = 7, Planks = 8, Fronds = 9, CopperVein = 10, IronVein = 11, EmberSeam = 12, SunstoneVein = 13, Workbench = 14, Kiln = 15, Crate = 16, Torch = 17, Door = 18, Ladder = 19, BlastKeg = 20, Water = 21, Magma = 22, Glass = 23, Brick = 24, Glowcap = 25, Thatch = 26, Bedroll = 27;
        public const ushort Stick = 256, Ember = 257, Flint = 258, RawCopper = 259, RawIron = 260, CopperBar = 261, IronBar = 262, Sunstone = 263, Hide = 264, RawMeat = 265, RoastMeat = 266, Tuft = 267, Truffle = 268, Stew = 269, BlastPowder = 270, Thorn = 271, Bucket = 272, WaterBucket = 273, MagmaBucket = 274, Berries = 275, Slinger = 276, AncientHeart = 277;
        public const ushort FirstTool = 300, FirstArmour = 340;

        public static readonly VbBlock[] Blocks = new VbBlock[256];
        public static readonly Dictionary<ushort, VbItem> Items = new Dictionary<ushort, VbItem>();
        public static readonly List<VbRecipe> Recipes = new List<VbRecipe>();
        public static readonly string[] Tiers = { "Wooden", "Stone", "Copper", "Iron", "Diamond" };

        public static VbItem Item(ushort id) => Items.TryGetValue(id, out VbItem item) ? item : null;
        public static ushort ToolId(int tier, VbTool tool) => (ushort)(FirstTool + tier * 4 + (int)tool);
        public static ushort ArmourId(int tier, VbWear slot) => (ushort)(FirstArmour + tier * 3 + (int)slot);

        static VbData()
        {
            Block(Loam, "Dirt", 0.9f, VbTool.Spade);
            Block(MossLoam, "Grass Block", 1f, VbTool.Spade).drop = Loam;
            Hard(Block(Shale, "Stone", 2.4f, VbTool.Pick), 0).drop = Rubble;
            Hard(Block(Rubble, "Cobblestone", 2.8f, VbTool.Pick), 0);
            Hard(Block(Basalt, "Deepslate", 7f, VbTool.Pick), 1);
            Block(Silt, "Sand", 0.8f, VbTool.Spade).falls = true;
            Burns(Block(Heartwood, "Oak Log", 3.2f, VbTool.Axe));
            Burns(Block(Planks, "Oak Planks", 2.6f, VbTool.Axe));
            Burns(Block(Fronds, "Oak Leaves", 0.4f, VbTool.Blade, VbShape.Cutout));
            Hard(Block(CopperVein, "Copper Ore", 4.5f, VbTool.Pick), 1).drop = RawCopper;
            Hard(Block(IronVein, "Iron Ore", 4.5f, VbTool.Pick), 1).drop = RawIron;
            Hard(Block(EmberSeam, "Coal Ore", 4.5f, VbTool.Pick), 0).drop = Ember;
            Hard(Block(SunstoneVein, "Diamond Ore", 4.5f, VbTool.Pick), 3).drop = Sunstone;
            Burns(Block(Workbench, "Crafting Table", 3f, VbTool.Axe));
            Hard(Block(Kiln, "Furnace", 4f, VbTool.Pick), 0);
            Burns(Block(Crate, "Chest", 3f, VbTool.Axe, VbShape.Model));
            Block(Torch, "Torch", 0.1f, VbTool.None, VbShape.Torch).light = 13;
            Burns(Block(Door, "Oak Door", 3f, VbTool.Axe, VbShape.Door));
            Block(Ladder, "Ladder", 0.6f, VbTool.Axe, VbShape.Ladder);
            Burns(Block(BlastKeg, "TNT", 0.3f, VbTool.None));
            Blocks[BlastKeg].sound = "soft";
            Block(Water, "Water", -1f, VbTool.None, VbShape.Fluid);
            Block(Magma, "Lava", -1f, VbTool.None, VbShape.Fluid).light = 14;
            Block(Glass, "Glass", 0.5f, VbTool.None, VbShape.Cutout);
            Hard(Block(Brick, "Bricks", 3.4f, VbTool.Pick), 0);
            Block(Glowcap, "Glowstone", 0.6f, VbTool.Pick).light = 15;
            Burns(Block(Thatch, "Hay Bale", 0.7f, VbTool.Blade));
            Burns(Block(Bedroll, "Bed", 0.5f, VbTool.None, VbShape.Model));

            Thing(Stick, "Stick").fuel = 4f;
            Thing(Ember, "Coal").fuel = 60f;
            Thing(Flint, "Flint");
            Thing(RawCopper, "Raw Copper").cooked = CopperBar;
            Thing(RawIron, "Raw Iron").cooked = IronBar;
            Thing(CopperBar, "Copper Ingot");
            Thing(IronBar, "Iron Ingot");
            Thing(Sunstone, "Diamond");
            Thing(Hide, "Leather");
            VbItem meat = Thing(RawMeat, "Raw Beef");
            meat.food = 2;
            meat.cooked = RoastMeat;
            Thing(RoastMeat, "Steak").food = 7;
            Thing(Tuft, "Feather");
            Thing(Truffle, "Brown Mushroom").food = 3;
            VbItem stew = Thing(Stew, "Mushroom Stew");
            stew.food = 11;
            stew.stack = 8;
            Thing(BlastPowder, "Gunpowder");
            Thing(Thorn, "Arrow");
            Thing(Bucket, "Bucket").stack = 16;
            Thing(WaterBucket, "Water Bucket").stack = 1;
            VbItem hot = Thing(MagmaBucket, "Lava Bucket");
            hot.stack = 1;
            hot.fuel = 400f;
            Thing(Berries, "Sweet Berries").food = 2;
            VbItem slinger = Thing(Slinger, "Bow");
            slinger.stack = 1;
            slinger.durability = 250;
            Thing(AncientHeart, "Heart of the Sea").stack = 4;
            Items[Heartwood].fuel = Items[Planks].fuel = 12f;
            Items[Shale].cooked = Items[Rubble].cooked = Basalt;
            Items[Silt].cooked = Glass;
            Items[Loam].cooked = Brick;

            float[] speeds = { 2f, 4f, 5f, 6f, 8f }, hits = { 2f, 7f, 2.5f, 4f, 3f, 9f, 3.5f, 5f, 3f, 9f, 3.5f, 5f, 4f, 9f, 4.5f, 6f, 5f, 9f, 5.5f, 7f };
            ushort[] lasts = { 59, 131, 190, 250, 1561 }, heads = { Planks, Rubble, CopperBar, IronBar, Sunstone };
            string[] kinds = { "Pickaxe", "Axe", "Shovel", "Sword" };
            int[] costs = { 3, 3, 1, 2 };
            for (int tier = 0; tier < 5; tier++)
                for (int kind = 0; kind < 4; kind++)
                {
                    VbItem tool = Thing(ToolId(tier, (VbTool)kind), Tiers[tier] + " " + kinds[kind]);
                    tool.tool = (VbTool)kind;
                    tool.tier = (byte)tier;
                    tool.stack = 1;
                    tool.durability = lasts[tier];
                    tool.speed = speeds[tier];
                    tool.damage = hits[tier * 4 + kind];
                    Make(tool.id, 1, true, (heads[tier], costs[kind]), (Stick, 2 - kind / 3));
                }
            string[] coats = { "Leather", "Copper", "Iron", "Diamond" }, parts = { "Helmet", "Chestplate", "Boots" };
            ushort[] stuff = { Hide, CopperBar, IronBar, Sunstone };
            int[] guard = { 1, 3, 1, 2, 4, 1, 2, 6, 2, 3, 8, 3 }, cloth = { 5, 8, 4 }, wears = { 11, 16, 13 }, hard = { 5, 11, 15, 33 };
            for (int tier = 0; tier < 4; tier++)
                for (int part = 0; part < 3; part++)
                {
                    VbItem armour = Thing(ArmourId(tier, (VbWear)part), coats[tier] + " " + parts[part]);
                    armour.wear = (VbWear)part;
                    armour.tier = (byte)tier;
                    armour.stack = 1;
                    armour.durability = (ushort)(wears[part] * hard[tier]);
                    armour.armour = (byte)guard[tier * 3 + part];
                    Make(armour.id, 1, true, (stuff[tier], cloth[part]));
                }

            Make(Planks, 4, false, (Heartwood, 1));
            Make(Stick, 4, false, (Planks, 2));
            Make(Workbench, 1, false, (Planks, 5));
            Make(Torch, 4, false, (Stick, 1), (Ember, 1));
            Make(Kiln, 1, true, (Rubble, 9));
            Make(Crate, 1, true, (Planks, 8));
            Make(Door, 2, true, (Planks, 6));
            Make(Ladder, 4, true, (Stick, 7));
            Make(Thatch, 4, false, (Fronds, 4));
            Make(Bedroll, 1, true, (Thatch, 3), (Tuft, 4));
            Make(BlastKeg, 1, true, (BlastPowder, 4), (Planks, 4));
            Make(BlastPowder, 2, false, (Ember, 1), (Silt, 1));
            Make(Flint, 2, false, (Rubble, 1));
            Make(Bucket, 1, true, (IronBar, 3));
            Make(Slinger, 1, true, (Stick, 4), (Hide, 2));
            Make(Thorn, 4, false, (Flint, 1), (Stick, 1));
            Make(Stew, 1, true, (Truffle, 2), (RoastMeat, 1));
            Make(Glowcap, 1, true, (Torch, 2), (Truffle, 1));

            Blocks[Crate].slots = VbWorld.CrateSlots;
            Blocks[Kiln].slots = 3;
            Blocks[Kiln].holds = (slot, item) => slot == 0 && item.cooked != 0 || slot == 1 && item.fuel > 0f;
            Blocks[Door].metas = 32;
            Blocks[Door].pair = (cell, value) => (cell + ((value >> 8 & 8) != 0 ? Vector3Int.down : Vector3Int.up), (ushort)(value ^ 8 << 8));
            Blocks[Bedroll].metas = 16;
            Blocks[Bedroll].high = 0.5625f;
            Blocks[Bedroll].use = touch => VbWorld.Rests?.Invoke(touch.actor) ?? false;
            Blocks[Bedroll].aim = spot => VbWorld.Value(Bedroll, spot.turn);
            Blocks[Bedroll].pair = (cell, value) => (cell + Ahead(value >> 8 & 3) * ((value >> 8 & 8) != 0 ? -1 : 1), (ushort)(value ^ 8 << 8));
            Blocks[Crate].aim = spot => VbWorld.Value(Crate, spot.turn);
            AddShapes();
            AddOres();
            AddPlants();
            AddRedstone();
            AddMusic();
            AddEnchanting();
            AddBrewing();
            AddVehicles();
            AddGear();
            AddVillage();
            AddNether();
            AddEnd();
            AddEggs();
            AddColors();
            AddSigns();
            AddBuild();
            AddHome();
            AddFire();
            AddCreatures();
        }

        static partial void AddShapes();
        static partial void AddOres();
        static partial void AddPlants();
        static partial void AddRedstone();
        static partial void AddMusic();
        static partial void AddEnchanting();
        static partial void AddBrewing();
        static partial void AddVehicles();
        static partial void AddGear();
        static partial void AddVillage();
        static partial void AddNether();
        static partial void AddEnd();
        static partial void AddEggs();
        static partial void AddColors();
        static partial void AddSigns();
        static partial void AddBuild();
        static partial void AddHome();
        static partial void AddFire();
        static partial void AddCreatures();

        /// <summary>The cell in front of someone with this turn.</summary>
        public static Vector3Int Ahead(int turn) => turn == 0 ? new Vector3Int(0, 0, 1) : turn == 1 ? new Vector3Int(1, 0, 0) : turn == 2 ? new Vector3Int(0, 0, -1) : new Vector3Int(-1, 0, 0);

        private static VbBlock Block(byte id, string name, float hardness, VbTool tool, VbShape shape = VbShape.Cube)
        {
            Thing(id, name);
            return Blocks[id] = new VbBlock { id = id, name = name, hardness = hardness, tool = tool, shape = shape, drop = shape == VbShape.Fluid ? (ushort)0 : id };
        }

        private static VbBlock Hard(VbBlock block, byte tier)
        {
            block.needsTool = true;
            block.tier = tier;
            return block;
        }

        private static void Burns(VbBlock block) => block.flammable = true;
        private static VbItem Thing(ushort id, string name) => Items[id] = new VbItem { id = id, name = name };
        private static void Make(ushort id, int count, bool bench, params (ushort, int)[] needs) => Recipes.Add(new VbRecipe { makes = new VbStack(id, count), needs = needs, bench = bench });

        /// <summary>The item you get for pointing at a block, 0 for none.</summary>
        public static ushort ItemOf(byte block)
        {
            if (block == 0 || Item(block) is VbItem own && own.tab != "")
                return block;
            foreach (VbItem item in Items.Values)
                if (item.places == block)
                    return item.id;
            return Blocks[block]?.drop ?? 0;
        }

        /// <summary>Like ItemOf, in the right color or wood.</summary>
        public static ushort ItemAt(ushort value) => Blocks[(byte)value]?.item?.Invoke(value >> 8) ?? ItemOf((byte)value);

        /// <summary>The cell an item without a picture of its own is drawn as.</summary>
        internal static ushort Shown(ushort id) => id >= Stick && Item(id) is VbItem item ? VbWorld.Value(item.places, item.meta) : id;

        /// <summary>If breaking it with this gives the drop.</summary>
        public static bool Harvests(VbBlock block, VbItem held) => !block.needsTool || held != null && held.tool == block.tool && held.tier >= block.tier;

        /// <summary>Seconds of digging. Negative when it can not be broken.</summary>
        public static float DigTime(VbBlock block, VbItem held, ulong magic = 0)
        {
            if (block == null || block.hardness < 0f)
                return -1f;
            float speed = VbGear.Cuts(block, held) ? 15f : held != null && held.tool == block.tool && block.tool != VbTool.None ? held.speed + VbMagic.Haste(magic) : 1f;
            return block.hardness / speed * (Harvests(block, held) ? 1f : 10f / 3f);
        }

        /// <summary>Damage that is left after armour, where every point takes off a bit less than the one before.</summary>
        public static float AfterArmour(float damage, int armour) => damage * 14f / (14f + Math.Max(0, armour));
    }
}
