/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbOres.cs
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
    public static partial class VbData
    {
        public const byte GoldOre = 30, RedstoneOre = 31, LapisOre = 32, EmeraldOre = 33, DeepCoalOre = 34, DeepIronOre = 35, DeepCopperOre = 36, DeepGoldOre = 37, DeepRedstoneOre = 38, DeepLapisOre = 39, DeepEmeraldOre = 40, DeepDiamondOre = 41,
            NetherGoldOre = 42, QuartzOre = 43, AncientDebris = 44, CoalBlock = 45, IronBlock = 46, CopperBlock = 47, GoldBlock = 48, DiamondBlock = 49, LapisBlock = 50, EmeraldBlock = 51, NetheriteBlock = 52, RawIronBlock = 53, RawCopperBlock = 54, RawGoldBlock = 55, QuartzBlock = 56;
        public const ushort RawGold = 400, GoldIngot = 401, GoldNugget = 402, IronNugget = 403, RedstoneDust = 404, Lapis = 405, Emerald = 406, Quartz = 407, NetheriteScrap = 408, NetheriteIngot = 409;
        public const ushort GoldTools = 360, NetheriteTools = 364, GoldArmour = 370, NetheriteArmour = 373;

        static partial void AddOres()
        {
            void Find(ushort id, string name, int tile) => Thing(id, name).tile = tile;
            Find(RawGold, "Raw Gold", VbOres.RawGoldItem);
            Find(GoldIngot, "Gold Ingot", VbOres.GoldIngotItem);
            Find(GoldNugget, "Gold Nugget", VbOres.GoldNuggetItem);
            Find(IronNugget, "Iron Nugget", VbOres.IronNuggetItem);
            Find(RedstoneDust, "Redstone Dust", VbOres.RedstoneItem);
            Find(Lapis, "Lapis Lazuli", VbOres.LapisItem);
            Find(Emerald, "Emerald", VbOres.EmeraldItem);
            Find(Quartz, "Nether Quartz", VbOres.QuartzItem);
            Find(NetheriteScrap, "Netherite Scrap", VbOres.ScrapItem);
            Find(NetheriteIngot, "Netherite Ingot", VbOres.NetheriteIngotItem);
            Items[RawGold].cooked = GoldIngot;

            // Hardness is Minecraft's times 1.5, which makes it the seconds by hand
            void Vein(byte id, string name, float hardness, byte tier, int tile, ushort drop, ushort cooked)
            {
                VbBlock block = Hard(Block(id, name, hardness * 1.5f, VbTool.Pick), tier);
                block.face = (_, __) => tile;
                block.drop = drop;
                Items[id].cooked = cooked;
                Items[id].tab = "Natural Blocks";
            }
            Vein(GoldOre, "Gold Ore", 3f, 3, VbOres.Gold, RawGold, GoldIngot);
            Vein(RedstoneOre, "Redstone Ore", 3f, 3, VbOres.Redstone, RedstoneDust, RedstoneDust);
            Vein(LapisOre, "Lapis Lazuli Ore", 3f, 1, VbOres.LapisLazuli, Lapis, Lapis);
            Vein(EmeraldOre, "Emerald Ore", 3f, 3, VbOres.Emeralds, Emerald, Emerald);
            Vein(DeepCoalOre, "Deepslate Coal Ore", 4.5f, 0, VbOres.DeepCoal, Ember, Ember);
            Vein(DeepIronOre, "Deepslate Iron Ore", 4.5f, 1, VbOres.DeepIron, RawIron, IronBar);
            Vein(DeepCopperOre, "Deepslate Copper Ore", 4.5f, 1, VbOres.DeepCopper, RawCopper, CopperBar);
            Vein(DeepGoldOre, "Deepslate Gold Ore", 4.5f, 3, VbOres.DeepGold, RawGold, GoldIngot);
            Vein(DeepRedstoneOre, "Deepslate Redstone Ore", 4.5f, 3, VbOres.DeepRedstone, RedstoneDust, RedstoneDust);
            Vein(DeepLapisOre, "Deepslate Lapis Lazuli Ore", 4.5f, 1, VbOres.DeepLapis, Lapis, Lapis);
            Vein(DeepEmeraldOre, "Deepslate Emerald Ore", 4.5f, 3, VbOres.DeepEmerald, Emerald, Emerald);
            Vein(DeepDiamondOre, "Deepslate Diamond Ore", 4.5f, 3, VbOres.DeepDiamond, Sunstone, Sunstone);
            Vein(NetherGoldOre, "Nether Gold Ore", 3f, 0, VbOres.NetherGold, GoldNugget, GoldIngot);
            Vein(QuartzOre, "Nether Quartz Ore", 3f, 0, VbOres.NetherQuartz, Quartz, Quartz);
            Vein(AncientDebris, "Ancient Debris", 30f, 4, VbOres.DebrisSide, AncientDebris, NetheriteScrap);
            Blocks[AncientDebris].face = (_, side) => side == 2 || side == 3 ? VbOres.DebrisTop : VbOres.DebrisSide;
            Items[EmberSeam].cooked = Ember;
            Items[IronVein].cooked = IronBar;
            Items[CopperVein].cooked = CopperBar;
            Items[SunstoneVein].cooked = Sunstone;

            void Gives(int least, int most, params byte[] ids)
            {
                foreach (byte id in ids)
                {
                    ushort drop = Blocks[id].drop;
                    Blocks[id].loot = (_, __, ___) => new[] { new VbStack(drop, VbOres.Dice.Next(least, most + 1)) };
                }
            }
            Gives(2, 5, CopperVein, DeepCopperOre);
            Gives(4, 5, RedstoneOre, DeepRedstoneOre);
            Gives(4, 9, LapisOre, DeepLapisOre);
            Gives(2, 6, NetherGoldOre);

            void Learns(byte least, byte most, params byte[] ids)
            {
                foreach (byte id in ids)
                {
                    Blocks[id].learn = least;
                    Blocks[id].learnMore = (byte)(most - least);
                }
            }
            Learns(0, 2, EmberSeam, DeepCoalOre);
            Learns(1, 5, RedstoneOre, DeepRedstoneOre);
            Learns(2, 5, LapisOre, DeepLapisOre, QuartzOre);
            Learns(3, 7, EmeraldOre, DeepEmeraldOre, SunstoneVein, DeepDiamondOre);
            Learns(0, 1, NetherGoldOre);

            foreach (byte id in new[] { RedstoneOre, DeepRedstoneOre })
            {
                VbBlock block = Blocks[id];
                block.metas = 2;
                block.shine = meta => meta == 1 ? 9 : 0;
                block.use = touch => VbWorld.Set(touch.cell, VbWorld.Value(id, 1));
                block.random = cell => VbWorld.Set(cell, id);
            }

            void Store(byte id, string name, float hardness, byte tier, int tile, ushort of)
            {
                Hard(Block(id, "Block of " + name, hardness * 1.5f, VbTool.Pick), tier).face = (_, __) => tile;
                Make(id, 1, true, (of, 9));
                Make(of, 9, false, (id, 1));
            }
            Store(CoalBlock, "Coal", 5f, 0, VbOres.Coals, Ember);
            Store(IronBlock, "Iron", 5f, 1, VbOres.Irons, IronBar);
            Store(CopperBlock, "Copper", 3f, 1, VbOres.Coppers, CopperBar);
            Store(GoldBlock, "Gold", 3f, 3, VbOres.Golds, GoldIngot);
            Store(DiamondBlock, "Diamond", 5f, 3, VbOres.Diamonds, Sunstone);
            Store(LapisBlock, "Lapis Lazuli", 3f, 1, VbOres.Lapises, Lapis);
            Store(EmeraldBlock, "Emerald", 5f, 3, VbOres.EmeraldPile, Emerald);
            Store(NetheriteBlock, "Netherite", 50f, 4, VbOres.Netherites, NetheriteIngot);
            Store(RawIronBlock, "Raw Iron", 5f, 1, VbOres.RawIrons, RawIron);
            Store(RawCopperBlock, "Raw Copper", 5f, 1, VbOres.RawCoppers, RawCopper);
            Store(RawGoldBlock, "Raw Gold", 5f, 3, VbOres.RawGolds, RawGold);
            Items[RawIronBlock].tab = Items[RawCopperBlock].tab = Items[RawGoldBlock].tab = "Natural Blocks";
            Items[CoalBlock].fuel = Items[Ember].fuel * 10f;
            Hard(Block(QuartzBlock, "Block of Quartz", 0.8f * 1.5f, VbTool.Pick), 0).face = (_, side) => side == 2 || side == 3 ? VbOres.QuartzTop : VbOres.QuartzSide;
            Make(QuartzBlock, 1, false, (Quartz, 4));

            Make(GoldIngot, 1, true, (GoldNugget, 9));
            Make(GoldNugget, 9, false, (GoldIngot, 1));
            Make(IronBar, 1, true, (IronNugget, 9));
            Make(IronNugget, 9, false, (IronBar, 1));
            Make(NetheriteIngot, 1, true, (NetheriteScrap, 4), (GoldIngot, 4));

            string[] kinds = { "Pickaxe", "Axe", "Shovel", "Sword" }, parts = { "Helmet", "Chestplate", "Boots" };
            int[] costs = { 3, 3, 1, 2 }, cloth = { 5, 8, 4 };
            void Tool(ushort first, int kind, string tier, byte digs, ushort lasts, float speed, float damage, int tile)
            {
                VbItem tool = Thing((ushort)(first + kind), tier + " " + kinds[kind]);
                tool.tool = (VbTool)kind;
                tool.tier = digs;
                tool.stack = 1;
                tool.durability = lasts;
                tool.speed = speed;
                tool.damage = damage;
                tool.tile = tile + kind;
            }
            void Armour(ushort first, int part, string tier, byte rank, ushort lasts, byte guard, int tile)
            {
                VbItem armour = Thing((ushort)(first + part), tier + " " + parts[part]);
                armour.wear = (VbWear)part;
                armour.tier = rank;
                armour.stack = 1;
                armour.durability = lasts;
                armour.armour = guard;
                armour.tile = tile + part;
            }
            float[] goldHits = { 2f, 7f, 2.5f, 4f }, netheriteHits = { 6f, 10f, 6.5f, 8f };
            for (int kind = 0; kind < 4; kind++)
            {
                Tool(GoldTools, kind, "Golden", 0, 32, 12f, goldHits[kind], VbOres.GoldPick);
                Tool(NetheriteTools, kind, "Netherite", 5, 2031, 9f, netheriteHits[kind], VbOres.NetheritePick);
                Make((ushort)(GoldTools + kind), 1, true, (GoldIngot, costs[kind]), (Stick, 2 - kind / 3));
                Make((ushort)(NetheriteTools + kind), 1, true, (ToolId(4, (VbTool)kind), 1), (NetheriteIngot, 1));
            }
            ushort[] goldLasts = { 77, 112, 91 }, netheriteLasts = { 407, 592, 481 };
            byte[] goldGuard = { 2, 5, 1 }, netheriteGuard = { 3, 8, 3 };
            for (int part = 0; part < 3; part++)
            {
                Armour(GoldArmour, part, "Golden", 1, goldLasts[part], goldGuard[part], VbOres.GoldHood);
                Armour(NetheriteArmour, part, "Netherite", 4, netheriteLasts[part], netheriteGuard[part], VbOres.NetheriteHood);
                Make((ushort)(GoldArmour + part), 1, true, (GoldIngot, cloth[part]));
                Make((ushort)(NetheriteArmour + part), 1, true, (ArmourId(3, (VbWear)part), 1), (NetheriteIngot, 1));
            }
        }
    }

    /// <summary>The pictures of the ores and where they are in the ground.</summary>
    public static class VbOres
    {
        internal const int Gold = VbTiles.Ores + 0, Redstone = VbTiles.Ores + 1, LapisLazuli = VbTiles.Ores + 2, Emeralds = VbTiles.Ores + 3, DeepCoal = VbTiles.Ores + 4, DeepIron = VbTiles.Ores + 5, DeepCopper = VbTiles.Ores + 6, DeepGold = VbTiles.Ores + 7,
            DeepRedstone = VbTiles.Ores + 8, DeepLapis = VbTiles.Ores + 9, DeepEmerald = VbTiles.Ores + 10, DeepDiamond = VbTiles.Ores + 11, NetherGold = VbTiles.Ores + 12, NetherQuartz = VbTiles.Ores + 13, DebrisSide = VbTiles.Ores + 14, DebrisTop = VbTiles.Ores + 15,
            Coals = VbTiles.Ores + 16, Irons = VbTiles.Ores + 17, Coppers = VbTiles.Ores + 18, Golds = VbTiles.Ores + 19, Diamonds = VbTiles.Ores + 20, Lapises = VbTiles.Ores + 21, EmeraldPile = VbTiles.Ores + 22, Netherites = VbTiles.Ores + 23,
            RawIrons = VbTiles.Ores + 24, RawCoppers = VbTiles.Ores + 25, RawGolds = VbTiles.Ores + 26, QuartzTop = VbTiles.Ores + 27, QuartzSide = VbTiles.Ores + 28,
            RawGoldItem = VbTiles.Ores + 32, GoldIngotItem = VbTiles.Ores + 33, GoldNuggetItem = VbTiles.Ores + 34, IronNuggetItem = VbTiles.Ores + 35, RedstoneItem = VbTiles.Ores + 36, LapisItem = VbTiles.Ores + 37, EmeraldItem = VbTiles.Ores + 38, QuartzItem = VbTiles.Ores + 39,
            ScrapItem = VbTiles.Ores + 40, NetheriteIngotItem = VbTiles.Ores + 41,
            GoldPick = VbTiles.Ores + 48, GoldAxe = VbTiles.Ores + 49, GoldSpade = VbTiles.Ores + 50, GoldBlade = VbTiles.Ores + 51, GoldHood = VbTiles.Ores + 52, GoldVest = VbTiles.Ores + 53, GoldBoots = VbTiles.Ores + 54,
            NetheritePick = VbTiles.Ores + 64, NetheriteAxe = VbTiles.Ores + 65, NetheriteSpade = VbTiles.Ores + 66, NetheriteBlade = VbTiles.Ores + 67, NetheriteHood = VbTiles.Ores + 68, NetheriteVest = VbTiles.Ores + 69, NetheriteBoots = VbTiles.Ores + 70;

        internal static readonly System.Random Dice = new System.Random();

        /// <summary>The surface is at Minecraft's height 64, and every half meter under it is 4 lower, so the deepest ground of 16 m is at its bottom, -64.</summary>
        public const int Levels = 33, SlateLevel = 16;

        // Veins are cubes of this many cells, with this much of them filled. Each batch is how often a chunk of Minecraft tries it, how many blocks that gives on average, and its lowest and highest height. Most is in the middle when it peaks
        private static readonly (byte ore, byte slate, int edge, float fill, (float tries, float size, int low, int high, bool peaks)[] batches)[] veins =
        {
            (VbData.SunstoneVein, VbData.DeepDiamondOre, 2, 0.4f, new[] { (7f, 2.3f, -144, 16, true), (2f, 5f, -64, -4, false), (4f, 5f, -144, 16, true), (1f / 9f, 10.6f, -144, 16, true) }),
            (VbData.EmeraldOre, VbData.DeepEmeraldOre, 2, 0.2f, new[] { (100f, 1.7f, -16, 480, true) }),
            (VbData.LapisOre, VbData.DeepLapisOre, 2, 0.5f, new[] { (2f, 4.1f, -32, 32, true), (4f, 4.1f, -64, 64, false) }),
            (VbData.GoldOre, VbData.DeepGoldOre, 2, 0.75f, new[] { (4f, 6.1f, -64, 32, true), (0.5f, 6.1f, -64, -48, false) }),
            (VbData.RedstoneOre, VbData.DeepRedstoneOre, 2, 0.6f, new[] { (4f, 5f, -64, 15, false), (8f, 5f, -96, -32, true) }),
            (VbData.IronVein, VbData.DeepIronOre, 2, 0.75f, new[] { (10f, 6.1f, -24, 56, true), (10f, 2.3f, -64, 72, false) }),
            (VbData.CopperVein, VbData.DeepCopperOre, 2, 0.9f, new[] { (16f, 7.4f, -16, 112, true) }),
            (VbData.EmberSeam, VbData.DeepCoalOre, 3, 0.8f, new[] { (20f, 22.3f, 0, 192, true) })
        };
        private static readonly uint[][] odds = Array.ConvertAll(veins, vein =>
        {
            uint[] levels = new uint[Levels];
            for (int level = 0; level < Levels; level++)
                levels[level] = (uint)(Share(vein.batches, 64 - level * 4) / vein.fill * 1000000f);
            return levels;
        });

        /// <summary>How much of the rock at this height is one ore in Minecraft.</summary>
        private static float Share((float tries, float size, int low, int high, bool peaks)[] batches, int y)
        {
            float share = 0f;
            foreach ((float tries, float size, int low, int high, bool peaks) in batches)
            {
                float half = (high - low) * 0.5f;
                share += tries * size / 256f * (y < low || y > high ? 0f : peaks ? (1f - Math.Abs(y - low - half) / half) / half : 1f / (high - low + 1));
            }
            return share;
        }

        /// <summary>The ore in this cell of rock, or 0. Deep is in meters from the surface, slate is for ground that is deepslate near the surface too. The same on every PC.</summary>
        public static byte At(Vector3Int cell, float deep, bool slate)
        {
            int level = Math.Max(0, Math.Min(Levels - 1, (int)(deep * 2f)));
            for (int i = 0; i < veins.Length; i++)
            {
                (byte ore, byte deepOre, int edge, float fill, _) = veins[i];
                Vector3Int vein = new Vector3Int(Down(cell.x, edge), Down(cell.y, edge), Down(cell.z, edge));
                if (Hash(vein, i + 1) % 1000000 < odds[i][level] && Hash(cell, i + 101) % 100 < fill * 100f)
                    return slate || level >= SlateLevel ? deepOre : ore;
            }
            return 0;
        }

        private static int Down(int cell, int edge) => (cell < 0 ? cell - edge + 1 : cell) / edge;

        private static uint Hash(Vector3Int cell, int salt)
        {
            unchecked
            {
                uint hash = (uint)cell.x * 374761393u + (uint)cell.y * 668265263u + (uint)cell.z * 3266489917u + (uint)salt * 2654435761u;
                hash = (hash ^ hash >> 15) * 2246822519u;
                hash = (hash ^ hash >> 13) * 3266489917u;
                return hash ^ hash >> 16;
            }
        }
    }
}
