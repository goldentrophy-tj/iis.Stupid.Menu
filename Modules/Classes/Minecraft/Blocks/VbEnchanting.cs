/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbEnchanting.cs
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

using iiMenu.Modules.Classes.Hands;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    public static partial class VbData
    {
        public const byte EnchantingTable = 180, Obsidian = 181, Anvil = 182, ChippedAnvil = 183, DamagedAnvil = 184, Grindstone = 185;
        public const ushort EnchantedBook = 640;

        static partial void AddEnchanting()
        {
            VbItem book = Thing(EnchantedBook, "Enchanted Book");
            book.tile = VbMagic.EnchantedBookItem;
            book.stack = 1;

            Hard(Block(Obsidian, "Obsidian", 75f, VbTool.Pick), 4).face = (_, __) => VbMagic.ObsidianFace;

            const int side = VbMagic.TableSide;
            VbPart[] table = { new VbPart(0f, 0f, 0f, 16f, 12f, 16f, side, side, VbMagic.TableTop, VbMagic.ObsidianFace, side, side) };
            VbBlock block = Hard(Block(EnchantingTable, "Enchanting Table", 7.5f, VbTool.Pick, VbShape.Model), 0);
            block.look = (_, __) => table;
            block.high = 0.75f;
            block.light = 7;
            block.metas = 1;
            block.hint = (_, __) => "Enchant";
            Items[EnchantingTable].tab = "Functional Blocks";

            byte[] anvils = { Anvil, ChippedAnvil, DamagedAnvil };
            string[] names = { "Anvil", "Chipped Anvil", "Damaged Anvil" };
            for (int i = 0; i < 3; i++)
            {
                const int body = VbMagic.AnvilBody;
                VbPart[][] looks = VbPart.Turns(VbPart.Turned(new[]
                {
                    new VbPart(2f, 0f, 2f, 14f, 4f, 14f, body),
                    new VbPart(4f, 4f, 3f, 12f, 5f, 13f, body),
                    new VbPart(6f, 5f, 4f, 10f, 10f, 12f, body),
                    new VbPart(3f, 10f, 0f, 13f, 16f, 16f, body, body, VbMagic.AnvilTop + i, body, body, body)
                }, VbPart.Euler(0f, 90f, 0f)));
                byte id = anvils[i], worse = i < 2 ? anvils[i + 1] : (byte)0;
                block = Hard(Block(id, names[i], 7.5f, VbTool.Pick, VbShape.Model), 0);
                block.look = (meta, _) => looks[meta & 3];
                block.metas = 4;
                block.falls = true;
                block.aim = spot => VbWorld.Value(id, spot.turn);
                block.hint = (_, __) => "Repair";
                block.use = touch =>
                {
                    if (VbWorld.Creative || VbMagic.Dice.NextDouble() >= 0.12)
                    {
                        VbSounds.Play("anvil_use", VbWorld.Middle(touch.cell), 0.6f);
                        return true;
                    }
                    return VbMagic.Worsen(touch.cell, worse);
                };
                block.lands = (cell, fell) =>
                {
                    VbMagic.Crush(cell, fell, Math.Min(40f, (fell - 1) * 2f));
                    if (fell > 1 && VbMagic.Dice.NextDouble() < 0.05 + (fell - 1) * 0.05)
                        VbMagic.Worsen(cell, worse);
                    else
                        VbSounds.Play("anvil_land", VbWorld.Middle(cell), 0.5f);
                };
                Items[id].tab = "Functional Blocks";
            }

            Vector4 across = new Vector4(0f, 0f, 8f, 12f), wide = new Vector4(0f, 0f, 12f, 12f), pin = new Vector4(0f, 0f, 6f, 7f), edge = new Vector4(8f, 0f, 10f, 6f), thin = new Vector4(8f, 0f, 10f, 7f);
            const int pivot = VbMagic.GrindPivot, leg = VbMagic.GrindLeg, round = VbMagic.GrindRound, flat = VbMagic.GrindSide;
            VbPart[] stone =
            {
                new VbPart(4f, 4f, 2f, 12f, 16f, 14f, flat, flat, round, round, round, round) { uv = new[] { wide, wide, across, across, across, across } },
                new VbPart(2f, 6f, 5f, 4f, 13f, 11f, pivot) { uv = new[] { pin, pin, edge, edge, thin, thin } },
                new VbPart(12f, 6f, 5f, 14f, 13f, 11f, pivot) { uv = new[] { pin, pin, edge, edge, thin, thin } },
                new VbPart(2f, 0f, 6f, 4f, 7f, 10f, leg),
                new VbPart(12f, 0f, 6f, 14f, 7f, 10f, leg)
            };
            VbPart[][][] places = { VbPart.Turns(stone), VbPart.Turns(VbPart.Turned(stone, VbPart.Euler(-90f, 0f, 0f))), VbPart.Turns(VbPart.Turned(stone, VbPart.Euler(180f, 0f, 0f))) };
            block = Hard(Block(Grindstone, "Grindstone", 3f, VbTool.Pick, VbShape.Model), 0);
            block.look = (meta, _) => places[Math.Min(meta >> 2, 2)][meta & 3];
            block.metas = 12;
            block.aim = spot => VbWorld.Value(Grindstone, spot.side == 2 ? spot.turn : spot.side == 3 ? spot.turn | 8 : (spot.side == 5 ? 0 : spot.side == 1 ? 1 : spot.side == 4 ? 2 : 3) | 4);
            block.hint = (_, __) => "Disenchant";
            block.use = touch =>
            {
                VbSounds.Play("grindstone", VbWorld.Middle(touch.cell), 0.6f);
                return true;
            };
            Items[Grindstone].tab = "Functional Blocks";

            Make(EnchantingTable, 1, true, (Book, 1), (Sunstone, 2), (Obsidian, 4));
            Make(Anvil, 1, true, (IronBlock, 3), (IronBar, 4));
            Make(Grindstone, 1, true, (Stick, 2), (Shale, 1), (Planks, 2));
        }
    }

    /// <summary>The order is where they are in the bits of VbStack.magic, so new ones go to the end.</summary>
    public enum VbSpell : byte
    {
        Protection, FireProtection, FeatherFalling, BlastProtection, ProjectileProtection, Respiration, Thorns, Sharpness, Smite, Bane, Knockback, FireAspect, Looting,
        Efficiency, SilkTouch, Unbreaking, Fortune, Power, Punch, Flame, Infinity, Mending
    }

    public sealed class VbEnchantment
    {
        public string name;
        /// <summary>Low and high are the modified levels that give level 1, and step is how much more each level after it needs. Cost is for an anvil, for each level of it.</summary>
        public int most, weight, low, high, step, cost;
        /// <summary>Two of the same kind do not go on one item. 0 goes with everything.</summary>
        public int kind;
        /// <summary>What an anvil can put it on. Table is what a table can, when that is less.</summary>
        public Func<VbItem, bool> on, table;
        internal int shift;
        internal ulong mask;
        public int Least(int level) => low + (level - 1) * step;
        public int Most(int level) => high + (level - 1) * step;
    }

    public struct VbOffer
    {
        /// <summary>The level it needs. 0 is no offer.</summary>
        public int level;
        public ulong magic;
        public VbSpell clue;
    }

    /// <summary>The rules of enchanting, of the anvil and of the grindstone, like in Minecraft Java.</summary>
    public static class VbMagic
    {
        internal const int TableTop = VbTiles.Mechanics + 48, TableSide = VbTiles.Mechanics + 49, ObsidianFace = VbTiles.Mechanics + 50, AnvilBody = VbTiles.Mechanics + 51, AnvilTop = VbTiles.Mechanics + 52, ChippedTop = VbTiles.Mechanics + 53, DamagedTop = VbTiles.Mechanics + 54,
            GrindRound = VbTiles.Mechanics + 55, GrindSide = VbTiles.Mechanics + 56, GrindPivot = VbTiles.Mechanics + 57, GrindLeg = VbTiles.Mechanics + 58, EnchantedBookItem = VbTiles.Mechanics + 59, Glint = VbTiles.Mechanics + 60, Glyphs = VbTiles.Mechanics + 61, BookCover = VbTiles.Mechanics + 62, BookPage = VbTiles.Mechanics + 63;
        public const int Spells = 22, MostShelves = 15, TooExpensive = 40;
        private const int WorkShift = 61;
        private const ulong WorkMask = 7ul << WorkShift;
        internal static readonly System.Random Dice = new System.Random();
        /// <summary>A block came down here after this many cells, and does this much damage to who was in its way. Set by the part that knows who is where.</summary>
        internal static Action<Vector3Int, int, float> Crush = (_, __, ___) => { };

        private static readonly Func<VbItem, bool> armour = item => item.wear != VbWear.None && item.armour > 0, blade = item => item.tool == VbTool.Blade, sharp = item => item.tool == VbTool.Blade || item.tool == VbTool.Axe,
            digger = item => item.tool != VbTool.None && item.tool != VbTool.Blade, bow = item => item.id == VbData.Slinger, lasts = item => item.durability > 0;

        public static readonly VbEnchantment[] All = Pack(
            new VbEnchantment { name = "Protection", most = 4, weight = 10, low = 1, high = 12, step = 11, cost = 1, kind = 1, on = armour },
            new VbEnchantment { name = "Fire Protection", most = 4, weight = 5, low = 10, high = 18, step = 8, cost = 2, kind = 1, on = armour },
            new VbEnchantment { name = "Feather Falling", most = 4, weight = 5, low = 5, high = 11, step = 6, cost = 2, on = item => armour(item) && item.wear == VbWear.Arms },
            new VbEnchantment { name = "Blast Protection", most = 4, weight = 2, low = 5, high = 13, step = 8, cost = 4, kind = 1, on = armour },
            new VbEnchantment { name = "Projectile Protection", most = 4, weight = 5, low = 3, high = 9, step = 6, cost = 2, kind = 1, on = armour },
            new VbEnchantment { name = "Respiration", most = 3, weight = 2, low = 10, high = 40, step = 10, cost = 4, on = item => armour(item) && item.wear == VbWear.Head },
            new VbEnchantment { name = "Thorns", most = 3, weight = 1, low = 10, high = 60, step = 20, cost = 8, on = armour, table = item => armour(item) && item.wear == VbWear.Chest },
            new VbEnchantment { name = "Sharpness", most = 5, weight = 10, low = 1, high = 21, step = 11, cost = 1, kind = 2, on = sharp, table = blade },
            new VbEnchantment { name = "Smite", most = 5, weight = 5, low = 5, high = 25, step = 8, cost = 2, kind = 2, on = sharp, table = blade },
            new VbEnchantment { name = "Bane of Arthropods", most = 5, weight = 5, low = 5, high = 25, step = 8, cost = 2, kind = 2, on = sharp, table = blade },
            new VbEnchantment { name = "Knockback", most = 2, weight = 5, low = 5, high = 55, step = 20, cost = 2, on = blade },
            new VbEnchantment { name = "Fire Aspect", most = 2, weight = 2, low = 10, high = 60, step = 20, cost = 4, on = blade },
            new VbEnchantment { name = "Looting", most = 3, weight = 2, low = 15, high = 65, step = 9, cost = 4, on = blade },
            new VbEnchantment { name = "Efficiency", most = 5, weight = 10, low = 1, high = 51, step = 10, cost = 1, on = digger },
            new VbEnchantment { name = "Silk Touch", most = 1, weight = 1, low = 15, high = 65, cost = 8, kind = 3, on = digger },
            new VbEnchantment { name = "Unbreaking", most = 3, weight = 5, low = 5, high = 55, step = 8, cost = 2, on = lasts },
            new VbEnchantment { name = "Fortune", most = 3, weight = 2, low = 15, high = 65, step = 9, cost = 4, kind = 3, on = digger },
            new VbEnchantment { name = "Power", most = 5, weight = 10, low = 1, high = 16, step = 10, cost = 1, on = bow },
            new VbEnchantment { name = "Punch", most = 2, weight = 2, low = 12, high = 37, step = 20, cost = 4, on = bow },
            new VbEnchantment { name = "Flame", most = 1, weight = 2, low = 20, high = 50, cost = 4, on = bow },
            new VbEnchantment { name = "Infinity", most = 1, weight = 1, low = 20, high = 50, cost = 8, kind = 4, on = bow },
            new VbEnchantment { name = "Mending", most = 1, weight = 2, low = 25, high = 75, step = 25, cost = 4, kind = 4, on = lasts, table = _ => false });

        private static VbEnchantment[] Pack(params VbEnchantment[] all)
        {
            int at = 0;
            foreach (VbEnchantment one in all)
            {
                int bits = one.most > 3 ? 3 : one.most > 1 ? 2 : 1;
                one.shift = at;
                one.mask = (1ul << bits) - 1 << at;
                at += bits;
            }
            return all;
        }

        #region What is on an item
        public static int Level(ulong magic, VbSpell spell) => (int)((magic & All[(int)spell].mask) >> All[(int)spell].shift);
        public static ulong With(ulong magic, VbSpell spell, int level) => magic & ~All[(int)spell].mask | (ulong)level << All[(int)spell].shift;
        public static bool Any(ulong magic) => (magic & ~(WorkMask | VbBrewing.Mask)) != 0;
        /// <summary>How often an anvil worked on it, at most 7. Each time doubles what the next one costs.</summary>
        public static int Work(ulong magic) => (int)(magic >> WorkShift);
        private static ulong Worked(ulong magic, int times) => magic & ~WorkMask | (ulong)Math.Min(7, times) << WorkShift;
        private static int Penalty(ulong magic) => (1 << Work(magic)) - 1;
        public static bool Together(VbSpell a, VbSpell b) => a == b || All[(int)a].kind == 0 || All[(int)a].kind != All[(int)b].kind;

        public static IEnumerable<(VbSpell spell, int level)> On(ulong magic)
        {
            for (int i = 0; i < Spells; i++)
                if (Level(magic, (VbSpell)i) is int level && level > 0)
                    yield return ((VbSpell)i, level);
        }

        private static readonly string[] numbers = { "", "", " II", " III", " IV", " V" };
        public static string Name(VbSpell spell, int level) => All[(int)spell].name + (All[(int)spell].most == 1 ? "" : level == 1 ? " I" : numbers[level]);

        public static VbStack Book(VbSpell spell, int level) => new VbStack(VbData.EnchantedBook, 1, 0, With(0, spell, level));

        /// <summary>If an item can have these. Saves and packets are checked with it.</summary>
        public static bool Real(VbStack stack)
        {
            if (stack.magic == 0)
                return true;
            if (VbBrewing.IsPotion(stack.id))
                return VbBrewing.Real(stack.magic);
            VbItem item = stack.Item;
            bool book = stack.id == VbData.EnchantedBook;
            if (item == null || item.stack != 1 || !book && item.durability == 0)
                return false;
            ulong known = WorkMask;
            for (int i = 0; i < Spells; i++)
            {
                known |= All[i].mask;
                int level = Level(stack.magic, (VbSpell)i);
                if (level > All[i].most || level > 0 && !book && !All[i].on(item))
                    return false;
                for (int j = 0; level > 0 && j < i; j++)
                    if (Level(stack.magic, (VbSpell)j) > 0 && !Together((VbSpell)i, (VbSpell)j) && !book)
                        return false;
            }
            return (stack.magic & ~known) == 0;
        }
        #endregion

        #region The enchanting table
        /// <summary>How well a material takes enchantments. 0 can not go into a table.</summary>
        public static int Talent(VbItem item)
        {
            if (item == null)
                return 0;
            if (item.id == VbData.Book || item.id == VbData.Slinger)
                return 1;
            bool worn = armour(item);
            if (!worn && item.tool == VbTool.None)
                return 0;
            if (item.id >= VbData.GoldTools && item.id < VbData.GoldTools + 4 || item.id >= VbData.GoldArmour && item.id < VbData.GoldArmour + 3)
                return worn ? 25 : 22;
            if (item.id >= VbData.NetheriteTools && item.id < VbData.NetheriteTools + 4 || item.id >= VbData.NetheriteArmour && item.id < VbData.NetheriteArmour + 3)
                return 15;
            int[] talents = worn ? armourTalents : toolTalents;
            return talents[Math.Min((int)item.tier, talents.Length - 1)];
        }

        private static readonly int[] toolTalents = { 15, 5, 13, 14, 10 }, armourTalents = { 15, 8, 9, 10 };

        /// <summary>The bookshelves that count for a table: two cells away, on its height or one above, with air between.</summary>
        public static int Shelves(Vector3Int table)
        {
            int count = 0;
            foreach (Vector3Int off in ShelfPlaces)
                if (ShelfAt(table, off))
                    count++;
            return Math.Min(count, MostShelves);
        }

        internal static readonly Vector3Int[] ShelfPlaces = (from y in Enumerable.Range(0, 2) from x in Enumerable.Range(-2, 5) from z in Enumerable.Range(-2, 5) where Math.Abs(x) == 2 || Math.Abs(z) == 2 select new Vector3Int(x, y, z)).ToArray();

        internal static bool ShelfAt(Vector3Int table, Vector3Int off)
        {
            Vector3Int between = table + new Vector3Int(off.x / 2, off.y, off.z / 2);
            return VbWorld.Block(VbWorld.Get(table + off)) == VbData.Bookshelf && VbWorld.Get(between) == 0 && !VbWorld.MapSolid(between);
        }

        /// <summary>The three offers. The same seed gives the same ones, so taking the item out and putting it back changes nothing.</summary>
        public static VbOffer[] Offers(int seed, VbStack stack, int shelves)
        {
            VbOffer[] offers = new VbOffer[3];
            if (stack.Empty || Any(stack.magic) || Talent(stack.Item) == 0)
                return offers;
            shelves = Math.Min(shelves, MostShelves);
            System.Random dice = new System.Random(seed);
            for (int i = 0; i < 3; i++)
            {
                int level = dice.Next(8) + 1 + (shelves >> 1) + dice.Next(shelves + 1);
                level = i == 0 ? Math.Max(level / 3, 1) : i == 1 ? level * 2 / 3 + 1 : Math.Max(level, shelves * 2);
                offers[i].level = level < i + 1 ? 0 : level;
            }
            for (int i = 0; i < 3; i++)
            {
                if (offers[i].level == 0)
                    continue;
                dice = new System.Random(unchecked(seed + i));
                List<(VbSpell spell, int level)> picked = Pick(dice, stack.Item, offers[i].level);
                if (stack.id == VbData.Book && picked.Count > 1)
                    picked.RemoveAt(dice.Next(picked.Count));
                if (picked.Count == 0)
                {
                    offers[i].level = 0;
                    continue;
                }
                foreach ((VbSpell spell, int level) in picked)
                    offers[i].magic = With(offers[i].magic, spell, level);
                offers[i].clue = picked[dice.Next(picked.Count)].spell;
            }
            return offers;
        }

        internal static List<(VbSpell spell, int level)> Pick(System.Random dice, VbItem item, int level)
        {
            List<(VbSpell spell, int level)> picked = new List<(VbSpell, int)>(), left = new List<(VbSpell, int)>();
            int talent = Talent(item);
            level += 1 + dice.Next(talent / 4 + 1) + dice.Next(talent / 4 + 1);
            float luck = (float)(dice.NextDouble() + dice.NextDouble() - 1.0) * 0.15f;
            level = Math.Max(1, (int)Math.Round(level + level * luck));
            for (int i = 0; i < Spells; i++)
            {
                VbEnchantment one = All[i];
                if (i == (int)VbSpell.Mending || item.id != VbData.Book && !(one.table ?? one.on)(item))
                    continue;
                for (int rank = one.most; rank > 0; rank--)
                    if (level >= one.Least(rank) && level <= one.Most(rank))
                    {
                        left.Add(((VbSpell)i, rank));
                        break;
                    }
            }
            while (left.Count > 0)
            {
                int roll = dice.Next(left.Sum(one => All[(int)one.spell].weight)), at = 0;
                while ((roll -= All[(int)left[at].spell].weight) >= 0)
                    at++;
                VbSpell last = left[at].spell;
                picked.Add(left[at]);
                if (dice.Next(50) > level)
                    break;
                left.RemoveAll(one => one.spell == last || !Together(one.spell, last));
                level /= 2;
            }
            return picked;
        }
        #endregion

        #region The anvil and the grindstone
        /// <summary>What repairs something, when that is not the first thing of its tier.</summary>
        internal static readonly Dictionary<ushort, ushort> Menders = new Dictionary<ushort, ushort>();

        private static readonly ushort[] toolStuff = { VbData.Planks, VbData.Rubble, VbData.CopperBar, VbData.IronBar, VbData.Sunstone }, armourStuff = { VbData.Hide, VbData.CopperBar, VbData.IronBar, VbData.Sunstone };

        private static ushort StuffOf(VbItem item)
        {
            if (Menders.TryGetValue(item.id, out ushort stuff))
                return stuff;
            if (!armour(item) && item.tool == VbTool.None)
                return 0;
            if (item.id >= VbData.GoldTools && item.id < VbData.GoldTools + 4 || item.id >= VbData.GoldArmour && item.id < VbData.GoldArmour + 3)
                return VbData.GoldIngot;
            if (item.id >= VbData.NetheriteTools && item.id < VbData.NetheriteTools + 4 || item.id >= VbData.NetheriteArmour && item.id < VbData.NetheriteArmour + 3)
                return VbData.NetheriteIngot;
            ushort[] all = item.tool != VbTool.None ? toolStuff : armourStuff;
            return all[Math.Min((int)item.tier, all.Length - 1)];
        }

        /// <summary>What an anvil makes of these two, or nothing. Cost is in levels, and uses is how many of the second it takes. At 40 and more it only works in creative.</summary>
        public static VbStack Combine(VbStack first, VbStack second, bool creative, out int cost, out int uses)
        {
            cost = uses = 0;
            VbItem item = first.Empty ? null : first.Item;
            if (item == null || second.Empty || first.id != VbData.EnchantedBook && item.durability == 0)
                return default;
            VbStack made = first;
            bool book = second.id == VbData.EnchantedBook && Any(second.magic);
            int work = 0;
            if (item.durability > 0 && second.id == StuffOf(item))
            {
                for (int part = Math.Min(made.wear, item.durability / 4); part > 0 && uses < second.count; part = Math.Min(made.wear, item.durability / 4))
                {
                    made.wear -= (ushort)part;
                    uses++;
                }
                if (uses == 0)
                    return default;
                work = uses;
            }
            else
            {
                if (!book && (first.id != second.id || item.durability == 0))
                    return default;
                uses = second.count;
                if (!book)
                {
                    int left = item.durability - first.wear + (item.durability - second.wear) + item.durability * 12 / 100, wear = Math.Max(0, item.durability - left);
                    if (wear < made.wear)
                    {
                        made.wear = (ushort)wear;
                        work += 2;
                    }
                }
                bool some = false, refused = false;
                foreach ((VbSpell spell, int level) in On(second.magic))
                {
                    VbEnchantment one = All[(int)spell];
                    int had = Level(made.magic, spell), now = Math.Min(one.most, had == level ? level + 1 : Math.Max(had, level));
                    bool fits = first.id == VbData.EnchantedBook || one.on(item);
                    foreach ((VbSpell other, int _) in On(made.magic))
                        if (!Together(spell, other))
                        {
                            fits = false;
                            work++;
                        }
                    if (!fits)
                    {
                        refused = true;
                        continue;
                    }
                    some = true;
                    made.magic = With(made.magic, spell, now);
                    work += (book ? Math.Max(1, one.cost / 2) : one.cost) * now;
                }
                if (refused && !some)
                    return default;
            }
            if (work <= 0)
                return default;
            cost = work + Penalty(first.magic) + Penalty(second.magic);
            if (cost >= TooExpensive && !creative)
                return default;
            made.magic = Worked(made.magic, Math.Max(Work(first.magic), Work(second.magic)) + 1);
            return made;
        }

        /// <summary>Takes the enchantments off one thing, or repairs one with another of the same. Points is what they give back.</summary>
        public static VbStack Grind(VbStack first, VbStack second, out int points)
        {
            points = 0;
            VbStack made = first.Empty ? second : first;
            if (made.Empty || made.count > 1)
                return default;
            if (first.Empty || second.Empty)
            {
                if (!Any(made.magic))
                    return default;
            }
            else
            {
                int most = made.Item.durability;
                if (first.id != second.id || most == 0 || second.count > 1)
                    return default;
                made.wear = (ushort)Math.Max(0, first.wear + second.wear - most - most * 5 / 100);
            }
            made.magic = 0;
            if (made.id == VbData.EnchantedBook)
                made.id = VbData.Book;
            int sum = On(first.Empty ? 0 : first.magic).Concat(On(second.Empty ? 0 : second.magic)).Sum(one => All[(int)one.spell].Least(one.level));
            points = (sum + 1) / 2;
            return made;
        }

        /// <summary>The points of Grind are the least of it. The most is nearly twice that.</summary>
        public static int Points(int least) => least == 0 ? 0 : least + Dice.Next(least);

        /// <summary>Makes an anvil one stage worse, or breaks it. Always true.</summary>
        internal static bool Worsen(Vector3Int cell, byte worse)
        {
            VbSounds.Play(worse == 0 ? "anvil_break" : "anvil_use", VbWorld.Middle(cell), 0.6f);
            return VbWorld.Set(cell, worse == 0 ? (ushort)0 : VbWorld.Value(worse, VbWorld.Meta(VbWorld.Get(cell)))) | true;
        }
        #endregion

        #region What they do
        /// <summary>What Efficiency adds to the speed of the right tool.</summary>
        public static float Haste(ulong magic) => magic != 0 && Level(magic, VbSpell.Efficiency) is int level && level > 0 ? level * level + 1 : 0f;

        /// <summary>The damage that a blade does more.</summary>
        public static float Edge(ulong magic, bool undead, bool bug)
        {
            if (magic == 0)
                return 0f;
            int sharpness = Level(magic, VbSpell.Sharpness);
            return (sharpness > 0 ? sharpness * 0.5f + 0.5f : 0f) + (undead ? Level(magic, VbSpell.Smite) * 2.5f : 0f) + (bug ? Level(magic, VbSpell.Bane) * 2.5f : 0f);
        }

        /// <summary>How many times harder an arrow hits.</summary>
        public static float Pull(ulong magic) => magic != 0 && Level(magic, VbSpell.Power) is int level && level > 0 ? 1.25f + level * 0.25f : 1f;
        /// <summary>How many times further a hit knocks back.</summary>
        public static float Push(ulong magic) => magic == 0 ? 1f : 1f + Level(magic, VbSpell.Knockback) + Level(magic, VbSpell.Punch) * 1.5f;
        /// <summary>How long a hit burns, in seconds.</summary>
        public static float Burn(ulong magic) => magic == 0 ? 0f : Level(magic, VbSpell.FireAspect) * 4f + Level(magic, VbSpell.Flame) * 5f;
        /// <summary>The most that thorns do.</summary>
        public const int ThornDamage = 5;

        /// <summary>The part of the damage that is left after the enchantments of what is worn.</summary>
        public static float Guard(VbStack[] worn, string cause)
        {
            if (cause == "Hunger")
                return 1f;
            int points = 0;
            foreach (VbStack stack in worn)
                if (!stack.Empty && stack.magic != 0)
                    points += Level(stack.magic, VbSpell.Protection) + (cause == "Fire" || cause == "Lava" ? Level(stack.magic, VbSpell.FireProtection) * 2 : cause == "Blast" ? Level(stack.magic, VbSpell.BlastProtection) * 2 :
                        cause == "Arrow" || cause == "Wither Skull" || cause == "Fireball" ? Level(stack.magic, VbSpell.ProjectileProtection) * 2 : cause == "Fall" ? Level(stack.magic, VbSpell.FeatherFalling) * 3 : 0);
            return 1f - Math.Min(points, 20) / 25f;
        }

        public static int Best(VbStack[] worn, VbSpell spell)
        {
            int best = 0;
            foreach (VbStack stack in worn)
                if (!stack.Empty && stack.magic != 0)
                    best = Math.Max(best, Level(stack.magic, spell));
            return best;
        }

        /// <summary>If this use wears it, with Unbreaking.</summary>
        public static bool Wears(VbStack stack)
        {
            int level = stack.magic == 0 ? 0 : Level(stack.magic, VbSpell.Unbreaking);
            return level == 0 || stack.Item.wear != VbWear.None && Dice.NextDouble() < 0.6 || Dice.Next(level + 1) == 0;
        }

        /// <summary>Silk Touch takes the block itself when it usually gives something else.</summary>
        private static bool Silky(VbBlock block) => (block.drop != block.id || block.loot != null) && block.pair == null && block.slots == 0 && !block.passes && (block.shape == VbShape.Cube || block.shape == VbShape.Cutout || block.id == VbData.GlassPane || block.id == VbData.EnderChest);

        /// <summary>What a block drops when this broke it.</summary>
        internal static IEnumerable<VbStack> Loot(Vector3Int cell, ushort value, VbItem with, ulong magic)
        {
            VbBlock block = VbData.Blocks[VbWorld.Block(value)];
            if (magic != 0 && Level(magic, VbSpell.SilkTouch) > 0 && Silky(block))
                return new[] { new VbStack(block.id) };
            IEnumerable<VbStack> drops = block.loot != null ? block.loot(cell, value, with) : block.item != null ? new[] { new VbStack(block.item(value >> 8)) } : block.drop != 0 ? new[] { new VbStack(block.drop) } : Array.Empty<VbStack>();
            int fortune = magic == 0 ? 0 : Level(magic, VbSpell.Fortune);
            if (fortune == 0 || block.tool != VbTool.Pick || block.drop < VbData.Stick)
                return drops;
            if (block.drop == VbData.RedstoneDust)
                return drops.Select(stack => stack.With(stack.count + Dice.Next(fortune + 1)));
            return drops.Select(stack => stack.With(stack.count * Math.Max(1, Dice.Next(fortune + 2))));
        }
        #endregion
    }
}
