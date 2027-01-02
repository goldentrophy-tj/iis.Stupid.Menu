/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbFire.cs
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
    public static partial class VbData
    {
        public const byte Fire = 102;

        static partial void AddFire()
        {
            VbBlock fire = Block(Fire, "Fire", 0f, VbTool.None, VbShape.Model);
            Items.Remove(Fire);
            fire.drop = 0;
            fire.metas = 32;
            fire.light = 15;
            fire.passes = true;
            fire.face = (_, __) => VbFire.Flame;
            VbPart[][] looks = VbFire.Looks();
            fire.look = (meta, _) => looks[meta & 31];
            fire.reach = VbFire.Reach;
            fire.near = VbFire.Look;
            fire.later = (cell, _) => VbFire.Burn(cell);
            Blocks[Magma].random = VbFire.Spark;

            for (int kind = 0; kind < VbTrees.Kinds; kind++)
            {
                VbFire.Odds[VbTrees.Log(kind)] = (5, 5);
                VbFire.Odds[VbTrees.Plank(kind)] = (5, 20);
                VbFire.Odds[VbTrees.Leaf(kind)] = (30, 60);
            }
            foreach (byte plant in new[] { ShortGrass, TallGrass, Dandelion, Poppy, Cornflower, OxeyeDaisy, AzureBluet, BerryBush })
                VbFire.Odds[plant] = (60, 100);
            VbFire.Odds[WoodStairs] = VbFire.Odds[WoodSlab] = VbFire.Odds[Fence] = (5, 20);
            VbFire.Odds[FenceGate] = VbFire.Odds[Composter] = VbFire.Odds[Barrel] = (5, 20);
            VbFire.Odds[Bookshelf] = VbFire.Odds[Lectern] = (30, 20);
            VbFire.Odds[Target] = (15, 20);
            VbFire.Odds[Wool] = (30, 60);
            VbFire.Odds[Carpet] = (60, 20);
            VbFire.Odds[CoalBlock] = (5, 5);
            VbFire.Odds[Thatch] = (60, 20);
            VbFire.Odds[BlastKeg] = (15, 100);
            foreach (VbBlock block in Blocks)
                if (block != null && block.flammable && VbFire.Odds[block.id] == default)
                    VbFire.Odds[block.id] = (5, 20);

            Func<Vector3Int, bool, VbAsk> ask = Items[FlintAndSteel].ask;
            Func<VbTouch, bool> use = Items[FlintAndSteel].use;
            Items[FlintAndSteel].ask = (cell, map) => ask(cell, map) is VbAsk answer && answer != VbAsk.No ? answer : VbFire.Takes(cell) ? VbAsk.Wears : VbAsk.No;
            Items[FlintAndSteel].use = touch => use(touch) || VbFire.Light(touch);
        }
    }

    /// <summary>Fire with the numbers of Minecraft Java. Its meta says where it holds on: 0 is on the ground, else one bit for each of VbWorld.Sides but the one below.</summary>
    public static class VbFire
    {
        /// <summary>This cell of the page is what is shown, and the 32 after it are copied into it one after the other.</summary>
        internal const int Flame = VbTiles.Nether + 215, Frames = 32;
        internal const int Most = 160, MostLit = 200;
        private const int NewEach = 4, AskEach = 4, DigEach = 6, DigEvery = 10, MostWaiting = 64, MostBurnt = VbWorld.MostDug * 2 / 3;
        public static bool Spreads = true;

        /// <summary>For each block how easily it catches fire and how fast it burns away.</summary>
        internal static readonly (int ignite, int burn)[] Odds = new (int, int)[256];
        /// <summary>Every fire and its age. Only the host knows the age, so after loading they start again at 0.</summary>
        internal static readonly Dictionary<Vector3Int, int> All = new Dictionary<Vector3Int, int>();
        /// <summary>Set by whoever can look at the map. The block the map is made of, or -1 while that is not known.</summary>
        internal static Func<Vector3Int, int> MapBlock = _ => 0;

        private static readonly Dictionary<Vector3Int, byte> map = new Dictionary<Vector3Int, byte>();
        private static readonly Queue<(Vector3Int cell, int age)> burnt = new Queue<(Vector3Int, int)>();
        private static readonly Queue<(Vector3Int cell, int age, int roll, long until)> waiting = new Queue<(Vector3Int, int, int, long)>();
        private static readonly System.Random dice = new System.Random();
        private static int lit, asked;

        static VbFire()
        {
            VbWorld.Changed += (cell, before, now) =>
            {
                if (VbWorld.Block(now) != VbData.Fire)
                    All.Remove(cell);
                else if (!All.ContainsKey(cell))
                    All[cell] = 0;
            };
            VbWorld.Cleared += () =>
            {
                All.Clear();
                map.Clear();
                burnt.Clear();
                waiting.Clear();
            };
            VbWorld.Ticked += Tick;
        }

        #region How it looks
        internal static VbPart[][] Looks()
        {
            Vector4 all = new Vector4(0f, 0.5f, 16f, 16f);
            VbPart Sheet(float y, float z, float lean, float length)
            {
                VbPart sheet = new VbPart(0f, y, z, 16f, y + length, z, Flame) { uv = new[] { all, all, all, all, all, all }, pivot = new Vector3(8f, y, z), turn = VbPart.Euler(lean, 0f, 0f) };
                sheet.glow = sheet.clear = sheet.soft = sheet.even = true;
                return sheet;
            }
            // The front of a block is the side of -z
            VbPart[][] wall = VbPart.Turns(Sheet(0f, 0.2f, 0f, 22.4f)), cross = VbPart.Turns(Sheet(0.3f, 12.1f, -22.5f, 24.2f)), under = VbPart.Turns(Sheet(15.8f, 0f, 112.5f, 17.3f));
            List<VbPart> ground = new List<VbPart>();
            foreach (VbPart[] side in wall.Concat(cross))
                ground.AddRange(side);
            VbPart[][] looks = new VbPart[32][];
            looks[0] = ground.ToArray();
            for (int meta = 1; meta < looks.Length; meta++)
            {
                List<VbPart> parts = new List<VbPart>();
                for (int side = 0; side < 6; side++)
                    if ((meta & Bit(side)) != 0)
                        parts.AddRange(side == 2 ? under[0].Concat(under[2]) : wall[side == 0 ? 3 : side == 1 ? 1 : side == 4 ? 2 : 0]);
                looks[meta] = parts.ToArray();
            }
            return looks;
        }

        private static int Bit(int side) => side == 3 ? 0 : 1 << (side > 3 ? side - 1 : side);

        internal static Bounds Reach(int meta)
        {
            for (int side = 0; side < 6; side++)
                if (meta == Bit(side) && side != 3)
                    return new Bounds(new Vector3(8f, 8f, 8f) + (Vector3)VbWorld.Sides[side] * 3f, new Vector3(side < 2 ? 10f : 16f, side == 2 ? 10f : 16f, side > 3 ? 10f : 16f));
            return new Bounds(new Vector3(8f, meta == 0 ? 6f : 8f, 8f), new Vector3(16f, meta == 0 ? 12f : 16f, 16f));
        }
        #endregion

        #region What burns
        /// <summary>The block in this cell, also when it is the map. -1 while that is not known.</summary>
        private static int BlockIn(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            if (value != 0 && VbWorld.Block(value) != VbData.Fire)
                return VbWorld.Block(value);
            // So much of the map is gone that what is left of it does not burn
            if (VbRealm.Of(cell) != null || VbWorld.IsDug(cell) || VbWorld.DugCount >= MostBurnt)
                return 0;
            if (map.TryGetValue(cell, out byte known))
                return known;
            if (asked >= AskEach)
                return -1;
            int block = MapBlock(cell);
            if (block < 0)
                asked++;
            else
                map[cell] = (byte)block;
            return block;
        }

        private static bool Free(Vector3Int cell) => VbWorld.InReach(cell) && VbWorld.Get(cell) == 0 && !VbWorld.MapSolid(cell);

        /// <summary>The best odds to catch fire of what is around this cell. -1 while that is not known.</summary>
        private static int Catches(Vector3Int cell)
        {
            int best = 0;
            bool known = true;
            foreach (Vector3Int side in VbWorld.Sides)
            {
                int block = BlockIn(cell + side);
                known &= block >= 0;
                best = Math.Max(best, block < 0 ? 0 : Odds[block].ignite);
            }
            return known ? best : -1;
        }

        /// <summary>Where a fire in this cell holds on, as its meta. -1 for nowhere, and -2 while that is not known.</summary>
        private static int Holds(Vector3Int cell)
        {
            if (VbWorld.Solid(cell + Vector3Int.down))
                return 0;
            int meta = 0;
            bool known = true;
            for (int side = 0; side < 6; side++)
            {
                int block = BlockIn(cell + VbWorld.Sides[side]);
                known &= block >= 0;
                if (block <= 0 || Odds[block].ignite == 0)
                    continue;
                if (side == 3)
                    return 0;
                meta |= Bit(side);
            }
            return meta != 0 ? meta : known ? -1 : -2;
        }

        private static bool Put(Vector3Int cell, int age, int most)
        {
            if (All.Count >= most || !Free(cell))
                return false;
            int meta = Holds(cell);
            if (meta == -1 || !VbWorld.Set(cell, VbWorld.Value(VbData.Fire, Math.Max(0, meta))))
                return false;
            All[cell] = Math.Min(15, age);
            return true;
        }
        #endregion

        #region Lighting it
        /// <summary>If flint and steel may do something on this cell.</summary>
        internal static bool Takes(Vector3Int cell)
        {
            foreach (Vector3Int side in VbWorld.Sides)
                if (Free(cell + side))
                    return true;
            return Free(cell);
        }

        internal static bool Light(VbTouch touch)
        {
            bool done = touch.side >= 0 && touch.side < 6 && Put(touch.cell + VbWorld.Sides[touch.side], 0, MostLit);
            // The map does not line up with the cells, so the fire goes where there is room
            if (!done && VbWorld.Get(touch.cell) == 0)
            {
                done = Put(touch.cell + Vector3Int.up, 0, MostLit) || Put(touch.cell, 0, MostLit);
                foreach (Vector3Int side in VbWorld.Sides)
                    done = done || Put(touch.cell + side, 0, MostLit);
            }
            if (done)
                VbSounds.Play("flint", VbWorld.Middle(touch.cell), 0.7f);
            return done;
        }

        /// <summary>A fireball hit something here. A blast leaves fire in a third of the cells it opened.</summary>
        internal static void Strike(Vector3 at, float reach)
        {
            if (reach <= 0f)
                Put(VbWorld.CellAt(at), 0, Most);
            else
                foreach ((Vector3Int cell, float _) in VbWorld.Ball(at, reach))
                    if (dice.Next(3) == 0 && VbWorld.Solid(cell + Vector3Int.down))
                        Put(cell, 0, Most);
        }

        /// <summary>A random moment of lava.</summary>
        internal static void Spark(Vector3Int cell)
        {
            if (!Spreads)
                return;
            int up = dice.Next(3);
            for (int i = 0; i < up; i++)
            {
                cell += new Vector3Int(dice.Next(3) - 1, 1, dice.Next(3) - 1);
                if (!Free(cell))
                {
                    if (VbWorld.Solid(cell))
                        return;
                }
                else if (Catches(cell) > 0)
                {
                    Put(cell, 0, Most);
                    return;
                }
            }
            for (int i = 0; up == 0 && i < 3; i++)
            {
                Vector3Int side = cell + new Vector3Int(dice.Next(3) - 1, 0, dice.Next(3) - 1);
                if (Free(side + Vector3Int.up) && BlockIn(side) is int block && block > 0 && Odds[block].ignite > 0)
                    Put(side + Vector3Int.up, 0, Most);
            }
        }
        #endregion

        #region Burning
        /// <summary>Something next to it changed, or the world was just opened.</summary>
        internal static void Look(Vector3Int cell)
        {
            int meta = Holds(cell);
            if (meta == -1)
                VbWorld.Set(cell, 0);
            else if (meta >= 0)
                VbWorld.Set(cell, VbWorld.Value(VbData.Fire, meta));
            if (meta != -1)
                VbWorld.Later(cell, meta == -2 ? 3 : 15 + dice.Next(5));
        }

        internal static void Burn(Vector3Int cell)
        {
            if (VbRain.Raining && All.TryGetValue(cell, out int old) && dice.NextDouble() < 0.2 + old * 0.03 && VbRain.Falls(cell))
            {
                VbWorld.Set(cell, 0);
                return;
            }
            if (!Spreads)
            {
                VbWorld.Later(cell, 15 + dice.Next(5));
                return;
            }
            Look(cell);
            if (!All.TryGetValue(cell, out int age))
                return;
            int below = BlockIn(cell + Vector3Int.down);
            bool stays = below == VbData.Netherrack;
            All[cell] = age = Math.Min(15, age + dice.Next(3) / 2);
            if (!stays && (Catches(cell) == 0 && (age > 3 || !VbWorld.Solid(cell + Vector3Int.down)) || age == 15 && dice.Next(4) == 0 && below >= 0 && Odds[below].ignite == 0))
            {
                VbWorld.Set(cell, 0);
                return;
            }
            foreach (Vector3Int side in VbWorld.Sides)
                Eat(cell + side, side.y == 0 ? 300 : 250, age);
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    for (int y = -1; y <= 4; y++)
                    {
                        // Even the best odds need a small number here, so nearly every cell is done without looking at it
                        int roll = dice.Next(y > 1 ? y * 100 : 100);
                        if (roll * (age + 30) <= 114 && (x != 0 || y != 0 || z != 0))
                            Spread(cell + new Vector3Int(x, y, z), age, roll, VbWorld.Now + 50);
                    }
        }

        private static void Spread(Vector3Int cell, int age, int roll, long until)
        {
            if (All.Count >= Most || !Free(cell))
                return;
            int odds = Catches(cell);
            if (odds < 0 || lit >= NewEach)
            {
                if (waiting.Count < MostWaiting && VbWorld.Now < until)
                    waiting.Enqueue((cell, age, roll, until));
            }
            // 54 is 40 and 7 for each step of the difficulty, which is normal here
            else if (odds > 0 && (odds + 54) / (age + 30) is int chance && chance > 0 && roll <= chance && Put(cell, age + dice.Next(5) / 4, Most))
                lit++;
        }

        private static void Eat(Vector3Int cell, int chance, int age)
        {
            int block = BlockIn(cell);
            if (block <= 0 || dice.Next(chance) >= Odds[block].burn)
                return;
            if (block == VbData.BlastKeg)
                VbWorld.Ignite(cell, 4f);
            else if (VbWorld.Block(VbWorld.Get(cell)) != block)
            {
                if (burnt.Count < MostWaiting)
                    burnt.Enqueue((cell, age));
            }
            else
            {
                VbWorld.Break(cell, false);
                After(cell, age);
            }
        }

        private static void After(Vector3Int cell, int age)
        {
            if (dice.Next(age + 10) < 5)
                Put(cell, age + dice.Next(5) / 4, Most);
        }

        private static void Tick()
        {
            lit = asked = 0;
            for (int i = waiting.Count; i > 0; i--)
            {
                (Vector3Int cell, int age, int roll, long until) = waiting.Dequeue();
                Spread(cell, age, roll, until);
            }
            if (VbWorld.Now % 600 == 0)
                map.Clear();
            // All at once, because every dig makes the meshes of the map again
            for (int i = 0; VbWorld.Now % DigEvery == 0 && i < DigEach && burnt.Count > 0; i++)
            {
                (Vector3Int cell, int age) = burnt.Dequeue();
                if (Spreads && VbWorld.DugCount < MostBurnt && !VbWorld.IsDug(cell) && VbWorld.SetDug(cell, true))
                    After(cell, age);
            }
        }
        #endregion
    }
}
