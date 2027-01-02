/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbPlants.cs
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
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    /// <summary>Farming, trees and small plants.</summary>
    public static partial class VbData
    {
        public const byte Farmland = 120, WheatCrop = 121, CarrotCrop = 122, PotatoCrop = 123, BeetrootCrop = 124, MelonStem = 125, PumpkinStem = 126, Melon = 127, Pumpkin = 128, SugarCane = 129, Cactus = 130, BerryBush = 131, WartCrop = 132, SoulSand = 133, CocoaPod = 134, Composter = 135,
            OakSapling = 136, BirchSapling = 137, SpruceSapling = 138, JungleSapling = 139, AcaciaSapling = 140, DarkOakSapling = 141, CherrySapling = 142,
            BirchLog = 143, SpruceLog = 144, JungleLog = 145, AcaciaLog = 146, DarkOakLog = 147, CherryLog = 148, BirchPlanks = 149, SprucePlanks = 150, JunglePlanks = 151, AcaciaPlanks = 152, DarkOakPlanks = 153, CherryPlanks = 154,
            BirchLeaves = 155, SpruceLeaves = 156, JungleLeaves = 157, AcaciaLeaves = 158, DarkOakLeaves = 159, CherryLeaves = 160,
            ShortGrass = 161, TallGrass = 162, Dandelion = 163, Poppy = 164, Cornflower = 165, OxeyeDaisy = 166, AzureBluet = 167, BrownMushroom = 168, RedMushroom = 169;
        public const ushort WheatSeeds = 500, Wheat = 501, BeetrootSeeds = 502, Beetroot = 503, Carrot = 504, Potato = 505, BakedPotato = 506, PoisonousPotato = 507, MelonSeeds = 508, PumpkinSeeds = 509, MelonSlice = 510, Bread = 511, Cookie = 512, CocoaBeans = 513, NetherWart = 514,
            Bone = 515, BoneMeal = 516, Bowl = 517, BeetrootSoup = 518, Apple = 519, Sugar = 520, GoldenCarrot = 523, GoldenApple = 524, FirstHoe = 530;

        static partial void AddPlants()
        {
            VbItem Find(ushort id, string name, int tile, int food = 0)
            {
                VbItem item = Thing(id, name);
                item.tile = tile;
                item.food = food;
                return item;
            }
            Find(WheatSeeds, "Wheat Seeds", VbPlants.WheatSeedsItem);
            Find(Wheat, "Wheat", VbPlants.WheatItem);
            Find(BeetrootSeeds, "Beetroot Seeds", VbPlants.BeetrootSeedsItem);
            Find(Beetroot, "Beetroot", VbPlants.BeetrootItem, 1);
            Find(Carrot, "Carrot", VbPlants.CarrotItem, 3);
            Find(Potato, "Potato", VbPlants.PotatoItem, 1).cooked = BakedPotato;
            Find(BakedPotato, "Baked Potato", VbPlants.BakedPotatoItem, 5);
            Find(PoisonousPotato, "Poisonous Potato", VbPlants.PoisonousPotatoItem, 2);
            Find(MelonSeeds, "Melon Seeds", VbPlants.MelonSeedsItem);
            Find(PumpkinSeeds, "Pumpkin Seeds", VbPlants.PumpkinSeedsItem);
            Find(MelonSlice, "Melon Slice", VbPlants.MelonSliceItem, 2);
            Find(Bread, "Bread", VbPlants.BreadItem, 5);
            Find(Cookie, "Cookie", VbPlants.CookieItem, 2);
            Find(CocoaBeans, "Cocoa Beans", VbPlants.CocoaBeansItem);
            Find(NetherWart, "Nether Wart", VbPlants.NetherWartItem);
            Find(Bone, "Bone", VbPlants.BoneItem);
            Find(BoneMeal, "Bone Meal", VbPlants.BoneMealItem);
            Find(Bowl, "Bowl", VbPlants.BowlItem).fuel = 4f;
            Find(BeetrootSoup, "Beetroot Soup", VbPlants.BeetrootSoupItem, 6).stack = 1;
            Find(Apple, "Apple", VbPlants.AppleItem, 4);
            Find(Sugar, "Sugar", VbPlants.SugarItem);
            Find(GoldenCarrot, "Golden Carrot", VbPlants.GoldenCarrotItem, 6);
            Find(GoldenApple, "Golden Apple", VbPlants.GoldenAppleItem, 4);
            Items[BeetrootSoup].leaves = Items[Stew].leaves = Bowl;
            Items[Stew].stack = 1;
            Items[Stew].food = 6;
            Items[Truffle].food = 0;
            foreach (ushort id in new[] { WheatSeeds, BeetrootSeeds, MelonSeeds, PumpkinSeeds, CocoaBeans, NetherWart, Truffle })
                Items[id].tab = "Natural Blocks";

            (string name, ushort pick, ushort stuff, int tile)[] hoes =
            {
                ("Wooden", ToolId(0, VbTool.Pick), Planks, VbPlants.WoodenHoe), ("Stone", ToolId(1, VbTool.Pick), Rubble, VbPlants.StoneHoe), ("Copper", ToolId(2, VbTool.Pick), CopperBar, VbPlants.CopperHoe), ("Iron", ToolId(3, VbTool.Pick), IronBar, VbPlants.IronHoe),
                ("Diamond", ToolId(4, VbTool.Pick), Sunstone, VbPlants.DiamondHoe), ("Golden", GoldTools, GoldIngot, VbPlants.GoldenHoe), ("Netherite", NetheriteTools, NetheriteIngot, VbPlants.NetheriteHoe)
            };
            for (int i = 0; i < hoes.Length; i++)
            {
                VbItem hoe = Find((ushort)(FirstHoe + i), hoes[i].name + " Hoe", hoes[i].tile);
                hoe.stack = 1;
                hoe.handle = true;
                hoe.tab = "Tools & Utilities";
                hoe.durability = Items[hoes[i].pick].durability;
                hoe.ask = (cell, map) => VbPlants.Tills(cell, map) ? VbAsk.Wears : VbAsk.No;
                hoe.use = VbPlants.Till;
                if (i == hoes.Length - 1)
                    Make(hoe.id, 1, true, (FirstHoe + 4, 1), (hoes[i].stuff, 1));
                else
                    Make(hoe.id, 1, true, (hoes[i].stuff, 2), (Stick, 2));
            }

            VbBlock farmland = Block(Farmland, "Farmland", 0.9f, VbTool.Spade, VbShape.Model);
            VbPart[] dry = { new VbPart(0f, 0f, 0f, 16f, 15f, 16f, VbTiles.Loam, VbTiles.Loam, VbPlants.FieldDry, VbTiles.Loam, VbTiles.Loam, VbTiles.Loam) }, wet = { new VbPart(0f, 0f, 0f, 16f, 15f, 16f, VbTiles.Loam, VbTiles.Loam, VbPlants.FieldWet, VbTiles.Loam, VbTiles.Loam, VbTiles.Loam) };
            farmland.look = (meta, _) => meta == 7 ? wet : dry;
            farmland.face = (_, __) => VbTiles.Loam;
            farmland.high = 0.9375f;
            farmland.drop = Loam;
            farmland.random = VbPlants.Dry;
            farmland.near = cell =>
            {
                if (VbWorld.BlockAt(cell + Vector3Int.up)?.Solid == true)
                    VbWorld.Set(cell, Loam);
            };
            farmland.use = touch => touch.held == 0 && touch.side == 2 && VbWorld.Set(touch.cell, Loam);

            VbPart Plane(float x0, float y0, float z0, float x1, float y1, float z1, int tile, Vector4 uv, float turn = 0f) => new VbPart(x0, y0, z0, x1, y1, z1, tile) { clear = true, soft = true, even = true, turn = VbPart.Euler(0f, turn, 0f), uv = new[] { uv, uv, uv, uv, uv, uv } };
            Vector4 all = new Vector4(0f, 0f, 16f, 16f);
            // As wide as from corner to corner, one pixel less on each side
            VbPart[] Cross(int tile) => new[] { Plane(-2.18f, 0f, 8f, 18.18f, 16f, 8f, tile, all, 45f), Plane(-2.18f, 0f, 8f, 18.18f, 16f, 8f, tile, all, -45f) };
            VbPart[] Rows(int tile) => new[] { Plane(4f, -1f, 0f, 4f, 15f, 16f, tile, all), Plane(12f, -1f, 0f, 12f, 15f, 16f, tile, all), Plane(0f, -1f, 4f, 16f, 15f, 4f, tile, all), Plane(0f, -1f, 12f, 16f, 15f, 12f, tile, all) };
            static Bounds Box(float wide, float tall) => new Bounds(new Vector3(8f, tall * 0.5f, 8f), new Vector3(wide, tall, wide));

            VbBlock Grows(byte id, string name, int metas, VbPart[][] looks, Func<int, Bounds> reach)
            {
                VbBlock block = Block(id, name, 0f, VbTool.None, VbShape.Model);
                block.metas = metas;
                block.passes = true;
                block.sound = "soft";
                int face = looks[0][0].tiles[0];
                block.look = (meta, _) => looks[Math.Min(meta, looks.Length - 1)];
                block.face = (_, __) => face;
                block.reach = reach;
                return block;
            }

            // Crops have no item of their own, their seeds place them
            VbBlock Crop(byte id, string name, int last, VbPart[][] looks, float tall, ushort seeds, byte ground, Action<Vector3Int> random, Func<int, IEnumerable<VbStack>> loot)
            {
                VbBlock block = Grows(id, name, last + 1, looks, meta => Box(16f, Math.Max(2f, (Math.Min(meta, last) + 1) * tall / (last + 1))));
                Items.Remove(id);
                block.drop = seeds;
                block.stays = (cell, _) => VbWorld.Block(VbWorld.Get(cell + Vector3Int.down)) == ground;
                block.random = random;
                block.loot = (_, value, __) => loot(value >> 8);
                VbPlants.Seeds(Items[seeds], id, (cell, map) => !map && VbWorld.Block(VbWorld.Get(cell)) == ground && (ground != Farmland || VbPlants.Bright(cell + Vector3Int.up) >= 8));
                return block;
            }
            VbStack[] Seeded(ushort crop, ushort seeds, bool ripe) => ripe ? new[] { new VbStack(crop), new VbStack(seeds, 1 + VbPlants.Luck(3, 4f / 7f)) } : new[] { new VbStack(seeds) };
            Crop(WheatCrop, "Wheat Crops", 7, new[] { Rows(VbPlants.Wheat0), Rows(VbPlants.Wheat1), Rows(VbPlants.Wheat2), Rows(VbPlants.Wheat3), Rows(VbPlants.Wheat4), Rows(VbPlants.Wheat5), Rows(VbPlants.Wheat6), Rows(VbPlants.Wheat7) }, 16f, WheatSeeds, Farmland, VbPlants.GrowCrop, age => Seeded(Wheat, WheatSeeds, age == 7));
            VbPart[][] Roots(int first)
            {
                VbPart[] a = Rows(first), b = Rows(first + 1), c = Rows(first + 2), d = Rows(first + 3);
                return new[] { a, a, b, b, c, c, c, d };
            }
            Crop(CarrotCrop, "Carrots", 7, Roots(VbPlants.Carrots0), 9f, Carrot, Farmland, VbPlants.GrowCrop, age => new[] { new VbStack(Carrot, age == 7 ? 2 + VbPlants.Luck(3, 4f / 7f) : 1) });
            Crop(PotatoCrop, "Potatoes", 7, Roots(VbPlants.Potatoes0), 9f, Potato, Farmland, VbPlants.GrowCrop, age => new[] { new VbStack(Potato, age == 7 ? 2 + VbPlants.Luck(3, 4f / 7f) : 1), new VbStack(PoisonousPotato, age == 7 ? VbPlants.Luck(1, 0.02f) : 0) });
            Crop(BeetrootCrop, "Beetroots", 3, new[] { Rows(VbPlants.Beets0), Rows(VbPlants.Beets1), Rows(VbPlants.Beets2), Rows(VbPlants.Beets3) }, 14f, BeetrootSeeds, Farmland, VbPlants.GrowCrop, age => Seeded(Beetroot, BeetrootSeeds, age == 3));
            VbPart[] wart = Rows(VbPlants.Wart1);
            Crop(WartCrop, "Nether Wart Crops", 3, new[] { Rows(VbPlants.Wart0), wart, wart, Rows(VbPlants.Wart2) }, 14f, NetherWart, SoulSand, VbPlants.GrowWart, age => new[] { new VbStack(NetherWart, age == 3 ? VbPlants.Dice.Next(2, 5) : 1) });

            void Stem(byte id, string name, int tile, int bent, byte fruit, ushort seeds)
            {
                VbPart[][] looks = new VbPart[12][];
                for (int age = 0; age < 8; age++)
                {
                    Vector4 uv = new Vector4(0f, 0f, 16f, age * 2 + 2);
                    looks[age] = new[] { Plane(0f, -1f, 8f, 16f, age * 2 + 1, 8f, tile + age, uv, 45f), Plane(0f, -1f, 8f, 16f, age * 2 + 1, 8f, tile + age, uv, -45f) };
                }
                Vector4 half = new Vector4(0f, 0f, 16f, 8f);
                VbPart arm = Plane(0f, -1f, 8f, 9f, 15f, 8f, bent, all);
                arm.uv[4] = new Vector4(9f, 0f, 0f, 16f);
                arm.uv[5] = new Vector4(0f, 0f, 9f, 16f);
                // The picture goes to -x, which is turn 3
                VbPart[][] turns = VbPart.Turns(Plane(0f, -1f, 8f, 16f, 7f, 8f, tile + 7, half, 45f), Plane(0f, -1f, 8f, 16f, 7f, 8f, tile + 7, half, -45f), arm);
                for (int way = 0; way < 4; way++)
                    looks[8 + way] = turns[way + 1 & 3];
                VbBlock stem = Crop(id, name, 7, looks, 16f, seeds, Farmland, VbPlants.GrowStem, age => new[] { new VbStack(seeds, VbPlants.Luck(3, (Math.Min(age, 7) + 1) / 15f)) });
                stem.metas = 12;
                stem.reach = meta => Box(6f, meta > 7 ? 10f : meta * 2 + 2);
                stem.near = cell =>
                {
                    int meta = VbWorld.Meta(VbWorld.Get(cell));
                    if (meta > 7 && VbWorld.Block(VbWorld.Get(cell + Ahead(meta & 3))) != fruit)
                        VbWorld.Set(cell, VbWorld.Value(id, 7));
                };
            }
            Stem(MelonStem, "Melon Stem", VbPlants.MelonStem0, VbPlants.MelonBent, Melon, MelonSeeds);
            Stem(PumpkinStem, "Pumpkin Stem", VbPlants.PumpkinStem0, VbPlants.PumpkinBent, Pumpkin, PumpkinSeeds);
            VbBlock Ends(byte id, string name, float hardness, VbTool tool, int side, int end, string tab = "Natural Blocks")
            {
                VbBlock block = Block(id, name, hardness, tool);
                block.face = (_, at) => at == 2 || at == 3 ? end : side;
                Items[id].tab = tab;
                return block;
            }
            Ends(Melon, "Melon", 1.5f, VbTool.Axe, VbPlants.MelonSide, VbPlants.MelonTop).loot = (_, __, ___) => new[] { new VbStack(MelonSlice, VbPlants.Dice.Next(3, 8)) };
            Ends(Pumpkin, "Pumpkin", 1.5f, VbTool.Axe, VbPlants.PumpkinSide, VbPlants.PumpkinTop);
            Ends(SoulSand, "Soul Sand", 0.75f, VbTool.Spade, VbPlants.Sand, VbPlants.Sand);

            VbBlock Small(byte id, string name, int tile, float wide, float tall, Func<Vector3Int, bool, bool> ground)
            {
                VbBlock block = Grows(id, name, 1, new[] { Cross(tile) }, _ => Box(wide, tall));
                Items[id].tile = tile;
                Items[id].tab = "Natural Blocks";
                block.stays = (cell, _) => ground(cell, false);
                block.aim = spot => ground(spot.cell, true) ? id : (ushort)0;
                return block;
            }
            bool Earth(Vector3Int cell, bool exact) => VbPlants.Ground(cell + Vector3Int.down, exact, Loam, MossLoam, Farmland);

            VbBlock cane = Small(SugarCane, "Sugar Cane", VbPlants.Cane, 12f, 16f, VbPlants.CaneStays);
            cane.metas = 16;
            cane.random = cell => VbPlants.GrowTall(cell, SugarCane);
            Items[SugarCane].tile = VbPlants.SugarCaneItem;
            VbBlock cactus = Block(Cactus, "Cactus", 0.6f, VbTool.None, VbShape.Model);
            cactus.sound = "soft";
            cactus.metas = 16;
            cactus.stays = (cell, _) => VbPlants.CactusStays(cell, false);
            cactus.aim = spot => VbPlants.CactusStays(spot.cell, true) ? Cactus : (ushort)0;
            cactus.random = cell => VbPlants.GrowTall(cell, Cactus);
            cactus.face = (_, at) => at == 2 ? VbPlants.CactusTop : at == 3 ? VbPlants.CactusBottom : VbPlants.CactusSide;
            const int spikes = VbPlants.CactusSide;
            VbPart[] spiny =
            {
                new VbPart(0f, 0f, 0f, 16f, 16f, 16f, -1, -1, VbPlants.CactusTop, VbPlants.CactusBottom, -1, -1) { clear = true, soft = true },
                new VbPart(1f, 0f, 0f, 15f, 16f, 16f, spikes, spikes, -1, -1, -1, -1) { clear = true, soft = true },
                new VbPart(0f, 0f, 1f, 16f, 16f, 15f, -1, -1, -1, -1, spikes, spikes) { clear = true, soft = true },
                new VbPart(1f, 0f, 1f, 15f, 15f, 15f)
            };
            cactus.look = (_, __) => spiny;
            cactus.reach = _ => Box(14f, 16f);
            Items[Cactus].tab = "Natural Blocks";

            VbBlock bush = Grows(BerryBush, "Sweet Berry Bush", 4, new[] { Cross(VbPlants.Bush0), Cross(VbPlants.Bush1), Cross(VbPlants.Bush2), Cross(VbPlants.Bush3) }, meta => meta == 0 ? Box(10f, 8f) : Box(14f, 16f));
            Items.Remove(BerryBush);
            bush.stays = (cell, _) => Earth(cell, false);
            bush.random = VbPlants.GrowBush;
            bush.loot = (_, value, __) => value >> 8 < 2 ? Array.Empty<VbStack>() : new[] { new VbStack(Berries, VbPlants.Dice.Next(1, 3) + (value >> 8) - 2) };
            bush.ask = (meta, held) => meta == 3 || meta == 2 && held?.id != BoneMeal ? VbAsk.Yes : VbAsk.No;
            bush.hint = (meta, held) => meta > 1 ? "Pick" : null;
            bush.use = VbPlants.Pick;
            VbPlants.Seeds(Items[Berries], BerryBush, (cell, map) => VbPlants.Ground(cell, true, Loam, MossLoam, Farmland));

            VbPart Pod(float x0, float y0, float z0, float x1, float y1, float z1, int tile, float cap, Vector4 side) => new VbPart(x0, y0, z0, x1, y1, z1, tile) { uv = new[] { side, side, new Vector4(0f, 0f, cap, cap), new Vector4(0f, 0f, cap, cap), side, side } };
            VbPart[][] Cocoa(int tile, VbPart pod)
            {
                VbPart stalk = Plane(8f, 12f, 12f, 8f, 16f, 16f, tile, default);
                stalk.uv[0] = new Vector4(16f, 0f, 12f, 4f);
                stalk.uv[1] = new Vector4(12f, 0f, 16f, 4f);
                return VbPart.Turns(pod, stalk);
            }
            VbPart[][] young = Cocoa(VbPlants.Cocoa0, Pod(6f, 7f, 11f, 10f, 12f, 15f, VbPlants.Cocoa0, 4f, new Vector4(11f, 4f, 15f, 9f))), grown = Cocoa(VbPlants.Cocoa1, Pod(5f, 5f, 9f, 11f, 12f, 15f, VbPlants.Cocoa1, 6f, new Vector4(9f, 4f, 15f, 11f))), ripe = Cocoa(VbPlants.Cocoa2, Pod(4f, 3f, 7f, 12f, 12f, 15f, VbPlants.Cocoa2, 7f, new Vector4(8f, 4f, 16f, 13f)));
            VbBlock cocoa = Block(CocoaPod, "Cocoa", 0.3f, VbTool.Axe, VbShape.Model);
            Items.Remove(CocoaPod);
            cocoa.metas = 12;
            cocoa.look = (meta, _) => (meta >> 2 == 0 ? young : meta >> 2 == 1 ? grown : ripe)[meta & 3];
            cocoa.face = (meta, _) => VbPlants.Cocoa2;
            cocoa.reach = meta =>
            {
                Vector3 to = new Vector3(8f, 0f, 8f) + (Vector3)Ahead(meta & 3) * (5f - (meta >> 2));
                float wide = 4f + (meta >> 2) * 2f, low = 7f - (meta >> 2) * 2f;
                return new Bounds(new Vector3(to.x, (low + 12f) * 0.5f, to.z), new Vector3(wide, 12f - low, wide));
            };
            cocoa.stays = (cell, value) => VbWorld.Block(VbWorld.Get(cell + Ahead(value >> 8 & 3))) == JungleLog;
            cocoa.random = cell =>
            {
                if (VbPlants.Dice.Next(5) == 0)
                    VbPlants.Older(cell, 4, 11);
            };
            cocoa.drop = CocoaBeans;
            cocoa.loot = (_, value, __) => new[] { new VbStack(CocoaBeans, value >> 10 == 2 ? 3 : 1) };
            Items[CocoaBeans].ask = (cell, map) => !map && VbWorld.Block(VbWorld.Get(cell)) == JungleLog ? VbAsk.Takes : VbAsk.No;
            Items[CocoaBeans].use = VbPlants.HangCocoa;

            VbBlock composter = Block(Composter, "Composter", 0.9f, VbTool.Axe, VbShape.Model);
            Items[Composter].fuel = 12f;
            Items[Composter].tab = "Functional Blocks";
            composter.metas = 9;
            const int wall = VbPlants.ComposterSide, rim = VbPlants.ComposterTop, floor = VbPlants.ComposterBottom;
            VbPart[][] bins = new VbPart[9][];
            for (int level = 0; level < 9; level++)
            {
                List<VbPart> bin = new List<VbPart>
                {
                    new VbPart(0f, 0f, 0f, 16f, 2f, 16f, -1, -1, floor, floor, -1, -1), new VbPart(0f, 0f, 0f, 2f, 16f, 16f, wall, wall, rim, -1, wall, wall), new VbPart(14f, 0f, 0f, 16f, 16f, 16f, wall, wall, rim, -1, wall, wall),
                    new VbPart(2f, 0f, 0f, 14f, 16f, 2f, -1, -1, rim, -1, wall, wall), new VbPart(2f, 0f, 14f, 14f, 16f, 16f, -1, -1, rim, -1, wall, wall)
                };
                if (level > 0)
                    bin.Add(new VbPart(2f, 2f, 2f, 14f, Math.Min(level, 7) * 2 + 1, 14f, -1, -1, level == 8 ? VbPlants.CompostReady : VbPlants.Compost, -1, -1, -1));
                bins[level] = bin.ToArray();
            }
            composter.look = (meta, _) => bins[Math.Min(meta, 8)];
            composter.face = (_, __) => wall;
            composter.ask = (meta, held) => meta == 8 ? VbAsk.Yes : meta < 7 && held != null && VbPlants.Rots(held.id) > 0f ? VbAsk.Takes : VbAsk.No;
            composter.hint = (meta, held) => meta == 8 ? "Take bone meal" : meta < 7 && held != null && VbPlants.Rots(held.id) > 0f ? "Compost" : null;
            composter.use = VbPlants.Rot;
            composter.near = cell =>
            {
                if (VbWorld.Meta(VbWorld.Get(cell)) == 7)
                    VbWorld.Later(cell, 10);
            };
            composter.later = (cell, _) =>
            {
                if (VbWorld.Get(cell) == VbWorld.Value(Composter, 7))
                    VbWorld.Set(cell, VbWorld.Value(Composter, 8));
            };
            composter.loot = (_, value, __) => new[] { new VbStack(Composter), new VbStack(BoneMeal, value >> 8 == 8 ? 1 : 0) };

            string[] woods = { "Oak", "Birch", "Spruce", "Jungle", "Acacia", "Dark Oak", "Cherry" };
            for (int kind = 0; kind < woods.Length; kind++)
            {
                byte log = VbTrees.Log(kind), planks = VbTrees.Plank(kind), leaves = VbTrees.Leaf(kind), sapling = (byte)(OakSapling + kind);
                int across = VbPlants.OakAcross + kind, bark = kind == 0 ? VbTiles.Bark : VbPlants.BirchBark + kind - 1, rings = kind == 0 ? VbTiles.Rings : VbPlants.BirchRings + kind - 1, board = VbPlants.BirchBoards + kind - 1, leaf = kind == 0 ? VbTiles.Fronds : VbPlants.BirchLeaf + kind - 1;
                if (kind > 0)
                {
                    Burns(Block(log, woods[kind] + " Log", Blocks[Heartwood].hardness, VbTool.Axe));
                    Burns(Block(planks, woods[kind] + " Planks", Blocks[Planks].hardness, VbTool.Axe));
                    Burns(Block(leaves, woods[kind] + " Leaves", Blocks[Fronds].hardness, VbTool.Blade, VbShape.Cutout));
                    Blocks[planks].face = (_, __) => board;
                    Items[log].fuel = Items[planks].fuel = Items[Planks].fuel;
                    Items[log].like = Heartwood;
                    Items[planks].like = Planks;
                    Items[leaves].tab = "Natural Blocks";
                    Make(planks, 4, false, (log, 1));
                }
                // 0 stands, 1 lies along x, 2 along z
                Blocks[log].metas = 3;
                Blocks[log].aim = spot => VbWorld.Value(log, spot.side < 2 ? 1 : spot.side < 4 ? 0 : 2);
                Blocks[log].face = (meta, side) => side >> 1 == (meta == 1 ? 0 : meta == 2 ? 2 : 1) ? rings : meta == 1 || meta == 2 && side < 2 ? across : bark;

                VbBlock green = Blocks[leaves];
                green.leafy = green.clear = true;
                green.face = (_, __) => leaf;
                green.metas = 16;
                green.aim = _ => VbWorld.Value(leaves, VbTrees.Kept | VbTrees.Farthest);
                green.near = cell => VbWorld.Later(cell, 1);
                green.later = (cell, _) => VbTrees.Measure(cell);
                green.random = VbTrees.Decay;
                bool apples = kind == 0 || kind == 5;
                float sprouts = kind == 3 ? 0.025f : 0.05f;
                green.loot = (_, __, with) => with?.name == "Shears" ? new[] { new VbStack(leaves) } : new[] { new VbStack(sapling, VbPlants.Luck(1, sprouts)), new VbStack(Stick, VbPlants.Luck(1, 0.02f) * VbPlants.Dice.Next(1, 3)), new VbStack(Apple, apples ? VbPlants.Luck(1, 0.005f) : 0) };

                VbBlock small = Small(sapling, woods[kind] + " Sapling", VbPlants.OakSprout + kind, 12f, 12f, Earth);
                small.metas = 2;
                small.random = VbTrees.GrowSapling;
                Items[sapling].fuel = 4f;
            }
            Recipes.Find(recipe => recipe.makes.id == Planks).exact = true;

            Blocks[MossLoam].random = VbPlants.Spread;
            VbBlock grass = Small(ShortGrass, "Short Grass", VbPlants.ShortGrass, 12f, 13f, Earth);
            grass.loot = (_, __, with) => with?.name == "Shears" ? new[] { new VbStack(ShortGrass) } : new[] { new VbStack(WheatSeeds, VbPlants.Luck(1, 0.125f)) };
            VbBlock tall = Small(TallGrass, "Tall Grass", VbPlants.TallGrassLow, 12f, 16f, Earth);
            VbPart[][] halves = { Cross(VbPlants.TallGrassLow), Cross(VbPlants.TallGrassHigh) };
            Items[TallGrass].tile = VbPlants.TallGrassHigh;
            tall.metas = 2;
            tall.look = (meta, _) => halves[meta & 1];
            tall.pair = (cell, value) => (cell + (value >> 8 == 0 ? Vector3Int.up : Vector3Int.down), (ushort)(value ^ 1 << 8));
            tall.stays = (cell, value) => value >> 8 == 0 ? Earth(cell, false) : VbWorld.Get(cell + Vector3Int.down) == TallGrass;
            tall.loot = (_, __, with) => with?.name == "Shears" ? new[] { new VbStack(ShortGrass, 2) } : new[] { new VbStack(WheatSeeds, VbPlants.Luck(1, 0.125f)) };
            Small(Dandelion, "Dandelion", VbPlants.Dandelion, 6f, 10f, Earth);
            Small(Poppy, "Poppy", VbPlants.Poppy, 6f, 10f, Earth);
            Small(Cornflower, "Cornflower", VbPlants.Cornflower, 6f, 10f, Earth);
            Small(OxeyeDaisy, "Oxeye Daisy", VbPlants.Oxeye, 6f, 10f, Earth);
            Small(AzureBluet, "Azure Bluet", VbPlants.Bluet, 6f, 10f, Earth);
            foreach (byte id in new[] { BrownMushroom, RedMushroom })
            {
                VbBlock mushroom = Small(id, id == RedMushroom ? "Red Mushroom" : "Brown Mushroom", id == RedMushroom ? VbPlants.RedMushroom : VbPlants.BrownMushroom, 6f, 6f, (cell, exact) => VbPlants.Firm(cell + Vector3Int.down) && (!exact || VbPlants.Bright(cell) < 13));
                mushroom.random = VbPlants.SpreadMushroom;
            }
            // The brown one is the item that pigs already drop
            Items.Remove(BrownMushroom);
            Blocks[BrownMushroom].drop = Truffle;
            VbPlants.Seeds(Items[Truffle], BrownMushroom, (cell, map) => (map || VbPlants.Firm(cell)) && VbPlants.Bright(cell + Vector3Int.up) < 13);

            Items[BoneMeal].ask = (cell, map) => VbPlants.Feeds(cell, true) ? VbAsk.Takes : VbAsk.No;
            Items[BoneMeal].use = touch => touch.Paid && VbPlants.Feeds(touch.cell, false) && VbPlants.Feed(touch.cell);

            Make(BoneMeal, 3, false, (Bone, 1));
            Make(Bread, 1, true, (Wheat, 3));
            Make(Cookie, 8, true, (Wheat, 2), (CocoaBeans, 1));
            Make(Bowl, 4, true, (Planks, 3));
            Make(BeetrootSoup, 1, true, (Beetroot, 6), (Bowl, 1));
            Make(Sugar, 1, false, (SugarCane, 1));
            Make(Paper, 3, true, (SugarCane, 3));
            Make(Melon, 1, true, (MelonSlice, 9));
            Make(MelonSeeds, 1, false, (MelonSlice, 1));
            Make(PumpkinSeeds, 4, false, (Pumpkin, 1));
            Make(GoldenCarrot, 1, true, (GoldNugget, 8), (Carrot, 1));
            Make(GoldenApple, 1, true, (GoldIngot, 8), (Apple, 1));
            Make(Composter, 1, true, (Planks, 4));
            Make(Wheat, 9, false, (Thatch, 1));
            Recipes.Find(recipe => recipe.makes.id == Thatch).needs = new[] { ((ushort)Wheat, 9) };
            Recipes.Find(recipe => recipe.makes.id == Thatch).bench = true;
            VbRecipe stew = Recipes.Find(recipe => recipe.makes.id == Stew);
            stew.needs = new[] { ((ushort)Truffle, 1), ((ushort)RedMushroom, 1), (Bowl, 1) };
            stew.bench = false;
        }
    }

    /// <summary>How plants grow. Only the host runs what changes something.</summary>
    public static class VbPlants
    {
        internal const int
            OakAcross = VbTiles.Plants + 0, BirchAcross = VbTiles.Plants + 1, SpruceAcross = VbTiles.Plants + 2, JungleAcross = VbTiles.Plants + 3, AcaciaAcross = VbTiles.Plants + 4, DarkOakAcross = VbTiles.Plants + 5, CherryAcross = VbTiles.Plants + 6, BirchBark = VbTiles.Plants + 7,
            SpruceBark = VbTiles.Plants + 8, JungleBark = VbTiles.Plants + 9, AcaciaBark = VbTiles.Plants + 10, DarkOakBark = VbTiles.Plants + 11, CherryBark = VbTiles.Plants + 12, BirchRings = VbTiles.Plants + 13, SpruceRings = VbTiles.Plants + 14, JungleRings = VbTiles.Plants + 15,
            AcaciaRings = VbTiles.Plants + 16, DarkOakRings = VbTiles.Plants + 17, CherryRings = VbTiles.Plants + 18, BirchBoards = VbTiles.Plants + 19, SpruceBoards = VbTiles.Plants + 20, JungleBoards = VbTiles.Plants + 21, AcaciaBoards = VbTiles.Plants + 22, DarkOakBoards = VbTiles.Plants + 23,
            CherryBoards = VbTiles.Plants + 24, BirchLeaf = VbTiles.Plants + 25, SpruceLeaf = VbTiles.Plants + 26, JungleLeaf = VbTiles.Plants + 27, AcaciaLeaf = VbTiles.Plants + 28, DarkOakLeaf = VbTiles.Plants + 29, CherryLeaf = VbTiles.Plants + 30, OakSprout = VbTiles.Plants + 31,
            BirchSprout = VbTiles.Plants + 32, SpruceSprout = VbTiles.Plants + 33, JungleSprout = VbTiles.Plants + 34, AcaciaSprout = VbTiles.Plants + 35, DarkOakSprout = VbTiles.Plants + 36, CherrySprout = VbTiles.Plants + 37, Wheat0 = VbTiles.Plants + 38, Wheat1 = VbTiles.Plants + 39,
            Wheat2 = VbTiles.Plants + 40, Wheat3 = VbTiles.Plants + 41, Wheat4 = VbTiles.Plants + 42, Wheat5 = VbTiles.Plants + 43, Wheat6 = VbTiles.Plants + 44, Wheat7 = VbTiles.Plants + 45, Carrots0 = VbTiles.Plants + 46, Carrots1 = VbTiles.Plants + 47,
            Carrots2 = VbTiles.Plants + 48, Carrots3 = VbTiles.Plants + 49, Potatoes0 = VbTiles.Plants + 50, Potatoes1 = VbTiles.Plants + 51, Potatoes2 = VbTiles.Plants + 52, Potatoes3 = VbTiles.Plants + 53, Beets0 = VbTiles.Plants + 54, Beets1 = VbTiles.Plants + 55,
            Beets2 = VbTiles.Plants + 56, Beets3 = VbTiles.Plants + 57, MelonStem0 = VbTiles.Plants + 58, MelonStem1 = VbTiles.Plants + 59, MelonStem2 = VbTiles.Plants + 60, MelonStem3 = VbTiles.Plants + 61, MelonStem4 = VbTiles.Plants + 62, MelonStem5 = VbTiles.Plants + 63,
            MelonStem6 = VbTiles.Plants + 64, MelonStem7 = VbTiles.Plants + 65, PumpkinStem0 = VbTiles.Plants + 66, PumpkinStem1 = VbTiles.Plants + 67, PumpkinStem2 = VbTiles.Plants + 68, PumpkinStem3 = VbTiles.Plants + 69, PumpkinStem4 = VbTiles.Plants + 70, PumpkinStem5 = VbTiles.Plants + 71,
            PumpkinStem6 = VbTiles.Plants + 72, PumpkinStem7 = VbTiles.Plants + 73, MelonBent = VbTiles.Plants + 74, PumpkinBent = VbTiles.Plants + 75, MelonSide = VbTiles.Plants + 76, MelonTop = VbTiles.Plants + 77, PumpkinSide = VbTiles.Plants + 78, PumpkinTop = VbTiles.Plants + 79,
            Cane = VbTiles.Plants + 80, CactusSide = VbTiles.Plants + 81, CactusTop = VbTiles.Plants + 82, CactusBottom = VbTiles.Plants + 83, Bush0 = VbTiles.Plants + 84, Bush1 = VbTiles.Plants + 85, Bush2 = VbTiles.Plants + 86, Bush3 = VbTiles.Plants + 87,
            Wart0 = VbTiles.Plants + 88, Wart1 = VbTiles.Plants + 89, Wart2 = VbTiles.Plants + 90, Sand = VbTiles.Plants + 91, Cocoa0 = VbTiles.Plants + 92, Cocoa1 = VbTiles.Plants + 93, Cocoa2 = VbTiles.Plants + 94, ComposterSide = VbTiles.Plants + 95,
            ComposterTop = VbTiles.Plants + 96, ComposterBottom = VbTiles.Plants + 97, Compost = VbTiles.Plants + 98, CompostReady = VbTiles.Plants + 99, FieldDry = VbTiles.Plants + 100, FieldWet = VbTiles.Plants + 101, ShortGrass = VbTiles.Plants + 102, TallGrassLow = VbTiles.Plants + 103,
            TallGrassHigh = VbTiles.Plants + 104, Dandelion = VbTiles.Plants + 105, Poppy = VbTiles.Plants + 106, Cornflower = VbTiles.Plants + 107, Oxeye = VbTiles.Plants + 108, Bluet = VbTiles.Plants + 109, BrownMushroom = VbTiles.Plants + 110, RedMushroom = VbTiles.Plants + 111,
            WheatSeedsItem = VbTiles.Plants + 192, WheatItem = VbTiles.Plants + 193, BeetrootSeedsItem = VbTiles.Plants + 194, BeetrootItem = VbTiles.Plants + 195, CarrotItem = VbTiles.Plants + 196, PotatoItem = VbTiles.Plants + 197, BakedPotatoItem = VbTiles.Plants + 198, PoisonousPotatoItem = VbTiles.Plants + 199,
            MelonSeedsItem = VbTiles.Plants + 200, PumpkinSeedsItem = VbTiles.Plants + 201, MelonSliceItem = VbTiles.Plants + 202, BreadItem = VbTiles.Plants + 203, CookieItem = VbTiles.Plants + 204, CocoaBeansItem = VbTiles.Plants + 205, NetherWartItem = VbTiles.Plants + 206, BoneItem = VbTiles.Plants + 207,
            BoneMealItem = VbTiles.Plants + 208, BowlItem = VbTiles.Plants + 209, BeetrootSoupItem = VbTiles.Plants + 210, AppleItem = VbTiles.Plants + 211, SugarItem = VbTiles.Plants + 212, GoldenCarrotItem = VbTiles.Plants + 213, GoldenAppleItem = VbTiles.Plants + 214, SugarCaneItem = VbTiles.Plants + 215,
            WoodenHoe = VbTiles.Plants + 216, StoneHoe = VbTiles.Plants + 217, CopperHoe = VbTiles.Plants + 218, IronHoe = VbTiles.Plants + 219, DiamondHoe = VbTiles.Plants + 220, GoldenHoe = VbTiles.Plants + 221, NetheriteHoe = VbTiles.Plants + 222;

        internal static readonly System.Random Dice = new System.Random();
        /// <summary>The light in a cell from 0 to 15, the same at night. Set by whoever knows it.</summary>
        public static Func<Vector3Int, int> Bright = _ => 15;
        /// <summary>What the map is made of in a cell, 0 when that is not known yet. Only for what this player does.</summary>
        public static Func<Vector3Int, byte> MapBlock;

        /// <summary>How many of these tries work.</summary>
        internal static int Luck(int tries, float chance)
        {
            int won = 0;
            for (int i = 0; i < tries; i++)
                if (Dice.NextDouble() < chance)
                    won++;
            return won;
        }

        private static byte At(Vector3Int cell) => VbWorld.Block(VbWorld.Get(cell));
        internal static bool Empty(Vector3Int cell) => VbWorld.Get(cell) == 0 && !VbWorld.MapSolid(cell);

        /// <summary>If this cell is one of these, as a block or as a part of the map. Exact asks what the map really is there, and not only what it can be.</summary>
        internal static bool Ground(Vector3Int cell, bool exact, params byte[] kinds)
        {
            byte block = At(cell);
            if (block != 0 || !VbWorld.MapSolid(cell))
                return Array.IndexOf(kinds, block) >= 0;
            return exact && MapBlock != null ? Array.IndexOf(kinds, MapBlock(cell)) >= 0 : Array.Exists(kinds, kind => VbWorld.MapHas(cell, kind));
        }

        internal static bool Firm(Vector3Int cell) => VbWorld.BlockAt(cell)?.Opaque == true || VbWorld.MapSolid(cell);

        /// <summary>This item plants a block on top of the cell it is used on.</summary>
        internal static void Seeds(VbItem item, byte block, Func<Vector3Int, bool, bool> ground)
        {
            item.ask = (cell, map) => Empty(cell + Vector3Int.up) && ground(cell, map) ? VbAsk.Takes : VbAsk.No;
            item.use = touch =>
            {
                Vector3Int cell = touch.cell + Vector3Int.up;
                return touch.Paid && Empty(cell) && VbData.Blocks[block].stays(cell, block) && VbWorld.Set(cell, block);
            };
        }

        #region Farmland and grass
        internal static bool Tills(Vector3Int cell, bool map) => (map ? Ground(cell, true, VbData.Loam, VbData.MossLoam) : At(cell) == VbData.Loam || At(cell) == VbData.MossLoam) && Empty(cell + Vector3Int.up);

        internal static bool Till(VbTouch touch)
        {
            bool map = At(touch.cell) == 0;
            return (!map || !VbWorld.IsDug(touch.cell)) && Ground(touch.cell, false, VbData.Loam, VbData.MossLoam) && Empty(touch.cell + Vector3Int.up) && (!map || VbWorld.SetDug(touch.cell, true)) && VbWorld.Set(touch.cell, VbData.Farmland);
        }

        internal static void Dry(Vector3Int cell)
        {
            int wet = VbWorld.Meta(VbWorld.Get(cell));
            if (VbRain.Falls(cell))
            {
                VbWorld.Set(cell, VbWorld.Value(VbData.Farmland, 7));
                return;
            }
            for (int x = -4; x <= 4; x++)
                for (int z = -4; z <= 4; z++)
                    for (int y = 0; y < 2; y++)
                        if (At(cell + new Vector3Int(x, y, z)) == VbData.Water)
                        {
                            VbWorld.Set(cell, VbWorld.Value(VbData.Farmland, 7));
                            return;
                        }
            if (wet > 0)
                VbWorld.Set(cell, VbWorld.Value(VbData.Farmland, wet - 1));
            else if (!(At(cell + Vector3Int.up) is byte crop && crop >= VbData.WheatCrop && crop <= VbData.PumpkinStem))
                VbWorld.Set(cell, VbData.Loam);
        }

        private static bool Breathes(Vector3Int cell) => !Firm(cell + Vector3Int.up) && VbWorld.Get(cell + Vector3Int.up) != VbData.Water;

        internal static void Spread(Vector3Int cell)
        {
            if (!Breathes(cell))
                VbWorld.Set(cell, VbData.Loam);
            else if (Bright(cell + Vector3Int.up) >= 9)
                for (int i = 0; i < 4; i++)
                {
                    Vector3Int to = cell + new Vector3Int(Dice.Next(3) - 1, Dice.Next(5) - 3, Dice.Next(3) - 1);
                    if (At(to) == VbData.Loam && Breathes(to) && Bright(to + Vector3Int.up) >= 4)
                        VbWorld.Set(to, VbData.MossLoam);
                }
        }

        internal static void SpreadMushroom(Vector3Int cell)
        {
            if (Dice.Next(25) != 0)
                return;
            byte kind = At(cell);
            int left = 5;
            for (int x = -4; x <= 4; x++)
                for (int y = -1; y <= 1; y++)
                    for (int z = -4; z <= 4; z++)
                        if (At(cell + new Vector3Int(x, y, z)) == kind && --left <= 0)
                            return;
            Vector3Int Near(Vector3Int from) => from + new Vector3Int(Dice.Next(3) - 1, Dice.Next(2) - Dice.Next(2), Dice.Next(3) - 1);
            bool Fits(Vector3Int at) => Empty(at) && Firm(at + Vector3Int.down) && Bright(at) < 13;
            Vector3Int to = Near(cell);
            for (int i = 0; i < 4; i++)
            {
                if (Fits(to))
                    cell = to;
                to = Near(cell);
            }
            if (Fits(to))
                VbWorld.Set(to, kind);
        }
        #endregion

        #region Growing
        /// <summary>Adds to the meta, unless it would go over last.</summary>
        internal static void Older(Vector3Int cell, int more, int last)
        {
            ushort value = VbWorld.Get(cell);
            if ((value >> 8) + more <= last)
                VbWorld.Set(cell, VbWorld.Value(VbWorld.Block(value), (value >> 8) + more));
        }

        /// <summary>How fast a crop grows here: wet soil, soil around it, and rows instead of fields.</summary>
        internal static float Speed(Vector3Int cell)
        {
            byte crop = At(cell);
            float speed = 1f;
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                {
                    ushort soil = VbWorld.Get(cell + new Vector3Int(x, -1, z));
                    if (VbWorld.Block(soil) == VbData.Farmland)
                        speed += (soil >> 8 > 0 ? 3f : 1f) / (x == 0 && z == 0 ? 1f : 4f);
                }
            bool Same(int x, int z) => At(cell + new Vector3Int(x, 0, z)) == crop;
            return (Same(-1, 0) || Same(1, 0)) && (Same(0, -1) || Same(0, 1)) || Same(-1, -1) || Same(1, -1) || Same(1, 1) || Same(-1, 1) ? speed / 2f : speed;
        }

        private static bool Ready(Vector3Int cell) => Bright(cell) >= 9 && Dice.Next((int)(25f / Speed(cell)) + 1) == 0;
        private static int Last(byte crop) => crop == VbData.BeetrootCrop ? 3 : 7;

        internal static void GrowCrop(Vector3Int cell)
        {
            if ((At(cell) != VbData.BeetrootCrop || Dice.Next(3) != 0) && Ready(cell))
                Older(cell, 1, Last(At(cell)));
        }

        internal static void GrowWart(Vector3Int cell)
        {
            if (Dice.Next(10) == 0)
                Older(cell, 1, 3);
        }

        internal static void GrowBush(Vector3Int cell)
        {
            if (Dice.Next(5) == 0 && Bright(cell + Vector3Int.up) >= 9)
                Older(cell, 1, 3);
        }

        internal static void GrowStem(Vector3Int cell)
        {
            ushort stem = VbWorld.Get(cell);
            if (stem >> 8 > 7 || !Ready(cell))
                return;
            if (stem >> 8 < 7)
            {
                Older(cell, 1, 7);
                return;
            }
            int way = Dice.Next(4);
            Vector3Int to = cell + VbData.Ahead(way);
            if (Empty(to) && Ground(to + Vector3Int.down, false, VbData.Loam, VbData.MossLoam, VbData.Farmland) && VbWorld.Set(to, VbWorld.Block(stem) == VbData.MelonStem ? VbData.Melon : VbData.Pumpkin))
                VbWorld.Set(cell, VbWorld.Value(VbWorld.Block(stem), 8 + way));
        }

        /// <summary>Sugar cane and cactus: one more on top after 16 random moments, up to 3.</summary>
        internal static void GrowTall(Vector3Int cell, byte kind)
        {
            Vector3Int up = cell + Vector3Int.up;
            if (!Empty(up) || At(cell + Vector3Int.down) == kind && At(cell + Vector3Int.down * 2) == kind)
                return;
            int age = VbWorld.Meta(VbWorld.Get(cell));
            if (age < 15)
                VbWorld.Set(cell, VbWorld.Value(kind, age + 1));
            else if (VbWorld.Set(up, kind))
                VbWorld.Set(cell, kind);
        }

        internal static bool CaneStays(Vector3Int cell, bool exact)
        {
            Vector3Int below = cell + Vector3Int.down;
            if (At(below) == VbData.SugarCane)
                return true;
            if (!Ground(below, exact, VbData.Loam, VbData.MossLoam, VbData.Silt))
                return false;
            for (int way = 0; way < 4; way++)
                if (At(below + VbData.Ahead(way)) == VbData.Water)
                    return true;
            return false;
        }

        internal static bool CactusStays(Vector3Int cell, bool exact)
        {
            for (int way = 0; way < 4; way++)
                if (VbWorld.Solid(cell + VbData.Ahead(way)) || At(cell + VbData.Ahead(way)) == VbData.Magma)
                    return false;
            return Ground(cell + Vector3Int.down, exact, VbData.Cactus, VbData.Silt) && VbWorld.BlockAt(cell + Vector3Int.up)?.shape != VbShape.Fluid;
        }

        internal static bool Pick(VbTouch touch)
        {
            int age = VbWorld.Meta(VbWorld.Get(touch.cell));
            if (age < 2 || !VbWorld.Set(touch.cell, VbWorld.Value(VbData.BerryBush, 1)))
                return false;
            VbWorld.AddDrop(new VbStack(VbData.Berries, Dice.Next(1, 3) + age - 2), VbWorld.Middle(touch.cell));
            return true;
        }

        internal static bool HangCocoa(VbTouch touch)
        {
            if (!touch.Paid || touch.side == 2 || touch.side == 3)
                return false;
            Vector3Int cell = touch.cell + VbWorld.Sides[touch.side];
            ushort value = VbWorld.Value(VbData.CocoaPod, touch.side == 0 ? 3 : touch.side == 1 ? 1 : touch.side == 4 ? 2 : 0);
            return Empty(cell) && VbData.Blocks[VbData.CocoaPod].stays(cell, value) && VbWorld.Set(cell, value);
        }
        #endregion

        #region Bone meal
        private static readonly byte[] flowers = { VbData.Poppy, VbData.AzureBluet, VbData.OxeyeDaisy, VbData.Cornflower };

        internal static bool Feeds(Vector3Int cell, bool exact)
        {
            ushort value = VbWorld.Get(cell);
            int age = value >> 8;
            byte block = VbWorld.Block(value);
            switch (block)
            {
                case 0:
                case VbData.MossLoam:
                    return Empty(cell + Vector3Int.up) && Ground(cell, exact, VbData.MossLoam);
                case VbData.WheatCrop:
                case VbData.CarrotCrop:
                case VbData.PotatoCrop:
                case VbData.BeetrootCrop:
                case VbData.MelonStem:
                case VbData.PumpkinStem:
                    return age < Last(block);
                case VbData.BerryBush: return age < 3;
                case VbData.CocoaPod: return age < 8;
                case VbData.ShortGrass: return Empty(cell + Vector3Int.up);
                default: return block >= VbData.OakSapling && block <= VbData.CherrySapling;
            }
        }

        internal static bool Feed(Vector3Int cell)
        {
            VbSounds.Play("bonemeal", VbWorld.Middle(cell), 0.8f);
            byte block = At(cell);
            switch (block)
            {
                case 0:
                case VbData.MossLoam:
                    FeedGrass(cell + Vector3Int.up);
                    break;
                case VbData.BeetrootCrop:
                    Older(cell, Dice.Next(2, 6) / 3, 3);
                    break;
                case VbData.BerryBush:
                    Older(cell, 1, 3);
                    break;
                case VbData.CocoaPod:
                    Older(cell, 4, 11);
                    break;
                case VbData.ShortGrass:
                    Double(cell);
                    break;
                case VbData.MelonStem:
                case VbData.PumpkinStem:
                case VbData.WheatCrop:
                case VbData.CarrotCrop:
                case VbData.PotatoCrop:
                    VbWorld.Set(cell, VbWorld.Value(block, Math.Min(7, VbWorld.Meta(VbWorld.Get(cell)) + Dice.Next(2, 6))));
                    if (block >= VbData.MelonStem && VbWorld.Meta(VbWorld.Get(cell)) == 7)
                        GrowStem(cell);
                    break;
                default:
                    if (Dice.NextDouble() < 0.45)
                        VbTrees.Advance(cell);
                    break;
            }
            return true;
        }

        private static void Double(Vector3Int cell)
        {
            if (!Empty(cell + Vector3Int.up))
                return;
            VbWorld.Set(cell, VbData.TallGrass);
            VbWorld.Set(cell + Vector3Int.up, VbWorld.Value(VbData.TallGrass, 1));
        }

        private static void FeedGrass(Vector3Int start)
        {
            for (int i = 0; i < 128; i++)
            {
                Vector3Int at = start;
                bool lost = false;
                for (int step = 0; step < i / 16 && !lost; step++)
                {
                    at += new Vector3Int(Dice.Next(3) - 1, (Dice.Next(3) - 1) * Dice.Next(3) / 2, Dice.Next(3) - 1);
                    lost = !Ground(at + Vector3Int.down, true, VbData.MossLoam) || Firm(at);
                }
                if (lost)
                    continue;
                if (At(at) == VbData.ShortGrass && Dice.Next(10) == 0)
                    Double(at);
                else if (Empty(at))
                    VbWorld.Set(at, Dice.Next(8) != 0 ? VbData.ShortGrass : Dice.Next(3) != 0 ? VbData.Dandelion : flowers[Dice.Next(flowers.Length)]);
            }
        }
        #endregion

        #region Composter
        private static readonly Dictionary<ushort, float> rots = new Dictionary<ushort, float>();

        /// <summary>The chance that an item fills a composter by one level, 0 for what it does not take.</summary>
        internal static float Rots(ushort id)
        {
            if (rots.Count == 0)
            {
                void Add(float chance, params ushort[] ids)
                {
                    foreach (ushort item in ids)
                        rots[item] = chance;
                }
                Add(0.3f, VbData.BeetrootSeeds, VbData.ShortGrass, VbData.MelonSeeds, VbData.PumpkinSeeds, VbData.Berries, VbData.WheatSeeds);
                for (int kind = 0; kind < VbTrees.Kinds; kind++)
                    Add(0.3f, VbTrees.Leaf(kind), (ushort)(VbData.OakSapling + kind));
                Add(0.5f, VbData.Cactus, VbData.MelonSlice, VbData.SugarCane, VbData.TallGrass);
                Add(0.65f, VbData.Apple, VbData.Beetroot, VbData.Carrot, VbData.CocoaBeans, VbData.Dandelion, VbData.Poppy, VbData.Cornflower, VbData.OxeyeDaisy, VbData.AzureBluet, VbData.Truffle, VbData.RedMushroom, VbData.Melon, VbData.NetherWart, VbData.Potato, VbData.Pumpkin, VbData.CarvedPumpkin, VbData.JackOLantern, VbData.Wheat);
                Add(1f, VbData.Cake, VbData.PumpkinPie);
                Add(0.85f, VbData.BakedPotato, VbData.Bread, VbData.Cookie, VbData.Thatch);
            }
            return rots.TryGetValue(id, out float found) ? found : 0f;
        }

        internal static bool Rot(VbTouch touch)
        {
            int level = VbWorld.Meta(VbWorld.Get(touch.cell));
            if (level == 8)
            {
                if (!touch.stack.Empty)
                    return false;
                VbWorld.Set(touch.cell, VbData.Composter);
                VbWorld.AddDrop(new VbStack(VbData.BoneMeal), VbWorld.Middle(touch.cell + Vector3Int.up));
                return true;
            }
            float chance = Rots(touch.held);
            if (level == 7 || !touch.Paid || chance == 0f)
                return false;
            if (level == 0 || Dice.NextDouble() < chance)
                VbWorld.Set(touch.cell, VbWorld.Value(VbData.Composter, level + 1));
            return true;
        }
        #endregion
    }
}
