/*
 * ii's Stupid Menu  Modules/Classes/VoxelBlocks/VbData.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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

namespace iiMenu.Modules.Classes
{
    public enum VbTool : byte { Pick, Axe, Spade, Blade, None }
    public enum VbShape : byte { Cube, Cutout, Torch, Ladder, Door, Fluid, Slab }
    public enum VbWear : byte { Head, Chest, Arms, None }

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
        public bool Solid => shape != VbShape.Torch && shape != VbShape.Fluid && shape != VbShape.Ladder;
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
        public ushort cooked;
    }

    public struct VbStack
    {
        public ushort id, wear;
        public byte count;
        public bool Empty => id == 0 || count == 0;
        public VbItem Item => VbData.Item(id);
        public VbStack(ushort id, int count = 1, ushort wear = 0)
        {
            this.id = id;
            this.count = (byte)Math.Max(0, Math.Min(255, count));
            this.wear = wear;
        }
    }

    public sealed class VbRecipe
    {
        public VbStack makes;
        public (ushort id, int count)[] needs;
        public bool bench;
    }

    /// <summary>Every block, item and recipe of VoxelBlocks. Ids are in saves and packets, so never reuse one.</summary>
    public static class VbData
    {
        public const byte Loam = 1, MossLoam = 2, Shale = 3, Rubble = 4, Basalt = 5, Silt = 6, Heartwood = 7, Planks = 8, Fronds = 9, CopperVein = 10, IronVein = 11, EmberSeam = 12, SunstoneVein = 13, Workbench = 14, Kiln = 15, Crate = 16, Torch = 17, Door = 18, Ladder = 19, BlastKeg = 20, Water = 21, Magma = 22, Glass = 23, Brick = 24, Glowcap = 25, Thatch = 26, Bedroll = 27;
        public const ushort Stick = 256, Ember = 257, Flint = 258, RawCopper = 259, RawIron = 260, CopperBar = 261, IronBar = 262, Sunstone = 263, Hide = 264, RawMeat = 265, RoastMeat = 266, Tuft = 267, Truffle = 268, Stew = 269, BlastPowder = 270, Thorn = 271, Bucket = 272, WaterBucket = 273, MagmaBucket = 274, Berries = 275, Slinger = 276, AncientHeart = 277;
        public const ushort FirstTool = 300, FirstArmour = 340;

        public static readonly VbBlock[] Blocks = new VbBlock[256];
        public static readonly Dictionary<ushort, VbItem> Items = new Dictionary<ushort, VbItem>();
        public static readonly List<VbRecipe> Recipes = new List<VbRecipe>();
        public static readonly string[] Tiers = { "Wooden", "Flint", "Copper", "Iron", "Sunstone" };

        public static VbItem Item(ushort id) => Items.TryGetValue(id, out VbItem item) ? item : null;
        public static ushort ToolId(int tier, VbTool tool) => (ushort)(FirstTool + tier * 4 + (int)tool);
        public static ushort ArmourId(int tier, VbWear slot) => (ushort)(FirstArmour + tier * 3 + (int)slot);

        static VbData()
        {
            Block(Loam, "Loam", 0.9f, VbTool.Spade);
            Block(MossLoam, "Moss Loam", 1f, VbTool.Spade).drop = Loam;
            Hard(Block(Shale, "Shale", 2.4f, VbTool.Pick), 0).drop = Rubble;
            Hard(Block(Rubble, "Rubble", 2.8f, VbTool.Pick), 0);
            Hard(Block(Basalt, "Basalt", 7f, VbTool.Pick), 1);
            Block(Silt, "Silt", 0.8f, VbTool.Spade).falls = true;
            Burns(Block(Heartwood, "Heartwood", 3.2f, VbTool.Axe));
            Burns(Block(Planks, "Planks", 2.6f, VbTool.Axe));
            Burns(Block(Fronds, "Fronds", 0.4f, VbTool.Blade, VbShape.Cutout));
            Hard(Block(CopperVein, "Copper Vein", 4.5f, VbTool.Pick), 1).drop = RawCopper;
            Hard(Block(IronVein, "Iron Vein", 5.5f, VbTool.Pick), 1).drop = RawIron;
            Hard(Block(EmberSeam, "Ember Seam", 4f, VbTool.Pick), 0).drop = Ember;
            Hard(Block(SunstoneVein, "Sunstone Vein", 8f, VbTool.Pick), 3).drop = Sunstone;
            Burns(Block(Workbench, "Workbench", 3f, VbTool.Axe));
            Hard(Block(Kiln, "Kiln", 4f, VbTool.Pick), 0);
            Burns(Block(Crate, "Crate", 3f, VbTool.Axe));
            Block(Torch, "Torch", 0.1f, VbTool.None, VbShape.Torch).light = 13;
            Burns(Block(Door, "Door", 3f, VbTool.Axe, VbShape.Door));
            Block(Ladder, "Ladder", 0.6f, VbTool.Axe, VbShape.Ladder);
            Burns(Block(BlastKeg, "Blast Keg", 0.3f, VbTool.None));
            Block(Water, "Water", -1f, VbTool.None, VbShape.Fluid);
            Block(Magma, "Magma", -1f, VbTool.None, VbShape.Fluid).light = 14;
            Block(Glass, "Glass", 0.5f, VbTool.None, VbShape.Cutout);
            Hard(Block(Brick, "Brick", 3.4f, VbTool.Pick), 0);
            Block(Glowcap, "Glowcap", 0.6f, VbTool.Axe).light = 11;
            Burns(Block(Thatch, "Thatch", 0.7f, VbTool.Blade));
            Burns(Block(Bedroll, "Bedroll", 0.5f, VbTool.None, VbShape.Slab));

            Thing(Stick, "Stick").fuel = 4f;
            Thing(Ember, "Ember").fuel = 60f;
            Thing(Flint, "Flint");
            Thing(RawCopper, "Raw Copper").cooked = CopperBar;
            Thing(RawIron, "Raw Iron").cooked = IronBar;
            Thing(CopperBar, "Copper Bar");
            Thing(IronBar, "Iron Bar");
            Thing(Sunstone, "Sunstone");
            Thing(Hide, "Hide");
            VbItem meat = Thing(RawMeat, "Raw Meat");
            meat.food = 2;
            meat.cooked = RoastMeat;
            Thing(RoastMeat, "Roast Meat").food = 7;
            Thing(Tuft, "Tuft");
            Thing(Truffle, "Truffle").food = 3;
            VbItem stew = Thing(Stew, "Truffle Stew");
            stew.food = 11;
            stew.stack = 8;
            Thing(BlastPowder, "Blast Powder");
            Thing(Thorn, "Thorn");
            Thing(Bucket, "Bucket").stack = 16;
            Thing(WaterBucket, "Water Bucket").stack = 1;
            VbItem hot = Thing(MagmaBucket, "Magma Bucket");
            hot.stack = 1;
            hot.fuel = 400f;
            Thing(Berries, "Berries").food = 2;
            VbItem slinger = Thing(Slinger, "Slinger");
            slinger.stack = 1;
            slinger.durability = 250;
            Thing(AncientHeart, "Ancient Heart").stack = 4;
            Items[Heartwood].fuel = Items[Planks].fuel = 12f;
            Items[Shale].cooked = Items[Rubble].cooked = Basalt;
            Items[Silt].cooked = Glass;
            Items[Loam].cooked = Brick;

            float[] speeds = { 2f, 3.4f, 4.6f, 6.5f, 9f };
            ushort[] lasts = { 50, 110, 190, 320, 1200 }, heads = { Planks, Flint, CopperBar, IronBar, Sunstone };
            string[] kinds = { "Pick", "Axe", "Spade", "Blade" };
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
                    tool.damage = (kind == 3 ? 4f : kind == 1 ? 3f : 2f) + tier * (kind == 3 ? 1.25f : 0.75f);
                    Make(tool.id, 1, true, (heads[tier], costs[kind]), (Stick, 2));
                }
            string[] coats = { "Hide", "Copper", "Iron", "Sunstone" }, parts = { "Hood", "Vest", "Bracers" };
            ushort[] stuff = { Hide, CopperBar, IronBar, Sunstone };
            int[] guard = { 1, 3, 1 }, cloth = { 4, 7, 5 };
            for (int tier = 0; tier < 4; tier++)
                for (int part = 0; part < 3; part++)
                {
                    VbItem armour = Thing(ArmourId(tier, (VbWear)part), coats[tier] + " " + parts[part]);
                    armour.wear = (VbWear)part;
                    armour.tier = (byte)tier;
                    armour.stack = 1;
                    armour.durability = (ushort)(60 + tier * tier * 60);
                    armour.armour = (byte)(guard[part] + tier * (part == 1 ? 2 : 1));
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
        }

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

        /// <summary>If breaking it with this gives the drop.</summary>
        public static bool Harvests(VbBlock block, VbItem held) => !block.needsTool || held != null && held.tool == block.tool && held.tier >= block.tier;

        /// <summary>Seconds of digging. Negative when it can not be broken.</summary>
        public static float DigTime(VbBlock block, VbItem held)
        {
            if (block == null || block.hardness < 0f)
                return -1f;
            float speed = held != null && held.tool == block.tool && block.tool != VbTool.None ? held.speed : 1f;
            return block.hardness / speed * (Harvests(block, held) ? 1f : 2.5f);
        }

        /// <summary>Damage that is left after armour, where every point takes off a bit less than the one before.</summary>
        public static float AfterArmour(float damage, int armour) => damage * 14f / (14f + Math.Max(0, armour));
    }
}
