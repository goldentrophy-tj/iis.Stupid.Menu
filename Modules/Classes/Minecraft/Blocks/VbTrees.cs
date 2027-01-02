/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbTrees.cs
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
    /// <summary>The trees that grow from saplings, with the same steps as in Minecraft, and the decay of their leaves.</summary>
    public static class VbTrees
    {
        private const int Oak = 0, Birch = 1, Spruce = 2, Jungle = 3, Acacia = 4, DarkOak = 5, Cherry = 6;
        internal const int Kinds = 7, Farthest = 7, Kept = 8;

        internal static byte Log(int kind) => kind == 0 ? VbData.Heartwood : (byte)(VbData.BirchLog + kind - 1);
        internal static byte Plank(int kind) => kind == 0 ? VbData.Planks : (byte)(VbData.BirchPlanks + kind - 1);
        internal static byte Leaf(int kind) => kind == 0 ? VbData.Fronds : (byte)(VbData.BirchLeaves + kind - 1);
        private static bool IsLog(byte block) => block == VbData.Heartwood || block >= VbData.BirchLog && block <= VbData.CherryLog;
        private static bool IsLeaf(byte block) => block == VbData.Fronds || block >= VbData.BirchLeaves && block <= VbData.CherryLeaves;

        #region Leaves
        /// <summary>Meta is how far the next log is, 1 to 7, and 8 more for leaves a player placed. Older worlds have 0.</summary>
        internal static void Measure(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            if (!IsLeaf(VbWorld.Block(value)))
                return;
            int least = Farthest, kept = value >> 8 == 0 ? Kept : value >> 8 & Kept;
            foreach (Vector3Int side in VbWorld.Sides)
            {
                ushort near = VbWorld.Get(cell + side);
                byte block = VbWorld.Block(near);
                if (IsLog(block))
                    least = 1;
                else if (IsLeaf(block) && (near >> 8 & 7) != 0)
                    least = Math.Min(least, (near >> 8 & 7) + 1);
            }
            VbWorld.Set(cell, VbWorld.Value(VbWorld.Block(value), least | kept));
        }

        internal static void Decay(Vector3Int cell)
        {
            if (VbWorld.Meta(VbWorld.Get(cell)) == Farthest)
                VbWorld.Break(cell, !VbWorld.Creative);
        }
        #endregion

        internal static void GrowSapling(Vector3Int cell)
        {
            if (VbPlants.Bright(cell + Vector3Int.up) >= 9 && dice.Next(7) == 0)
                Advance(cell);
        }

        internal static void Advance(Vector3Int cell)
        {
            ushort sapling = VbWorld.Get(cell);
            if (sapling >> 8 == 0)
                VbWorld.Set(cell, VbWorld.Value(VbWorld.Block(sapling), 1));
            else
                Grow(cell, VbWorld.Block(sapling) - VbData.OakSapling);
        }

        private static readonly System.Random dice = new System.Random();
        private static readonly Dictionary<Vector3Int, ushort> plan = new Dictionary<Vector3Int, ushort>();
        private static readonly List<Vector3Int> roots = new List<Vector3Int>();
        private static byte log, leaf;

        /// <summary>Puts a tree where the sapling is. False when it has no room or, for dark oak, not four saplings.</summary>
        internal static bool Grow(Vector3Int at, int kind, bool? big = null)
        {
            plan.Clear();
            roots.Clear();
            log = Log(kind);
            leaf = Leaf(kind);
            if (kind == DarkOak && !Four(ref at))
                return false;
            if (kind != DarkOak)
                roots.Add(at);
            foreach (Vector3Int root in roots)
                plan[root] = 0;
            bool done;
            switch (kind)
            {
                case Birch:
                    done = Straight(at, 5 + dice.Next(3), 1);
                    break;
                case Spruce:
                    done = GrowSpruce(at);
                    break;
                case Jungle:
                    done = Straight(at, 4 + dice.Next(9), 1);
                    break;
                case Acacia:
                    done = GrowAcacia(at);
                    break;
                case DarkOak:
                    done = GrowDarkOak(at);
                    break;
                case Cherry:
                    done = GrowCherry(at);
                    break;
                default:
                    done = big ?? dice.Next(10) == 0 ? GrowBigOak(at) : Straight(at, 4 + dice.Next(3), 1);
                    break;
            }
            if (!done)
                return false;
            Measure();
            foreach (Vector3Int root in roots)
                if (VbWorld.Get(root + Vector3Int.down) is ushort soil && (soil == VbData.MossLoam || VbWorld.Block(soil) == VbData.Farmland))
                    VbWorld.Set(root + Vector3Int.down, VbData.Loam);
            foreach (KeyValuePair<Vector3Int, ushort> part in plan)
                VbWorld.Set(part.Key, part.Value);
            return true;
        }

        private static bool Four(ref Vector3Int at)
        {
            for (int x = 0; x >= -1; x--)
                for (int z = 0; z >= -1; z--)
                {
                    roots.Clear();
                    for (int i = 0; i < 4; i++)
                        if (VbWorld.Block(VbWorld.Get(at + new Vector3Int(x + (i & 1), 0, z + (i >> 1)))) == VbData.DarkOakSapling)
                            roots.Add(at + new Vector3Int(x + (i & 1), 0, z + (i >> 1)));
                    if (roots.Count < 4)
                        continue;
                    at = roots[0];
                    return true;
                }
            return false;
        }

        /// <summary>Every new leaf knows how far its log is, so nothing has to be measured again after this.</summary>
        private static void Measure()
        {
            Queue<Vector3Int> queue = new Queue<Vector3Int>();
            foreach (KeyValuePair<Vector3Int, ushort> part in plan)
                if (VbWorld.Block(part.Value) == log)
                    queue.Enqueue(part.Key);
            while (queue.Count > 0)
            {
                Vector3Int cell = queue.Dequeue();
                int next = VbWorld.Block(plan[cell]) == log ? 1 : (plan[cell] >> 8) + 1;
                foreach (Vector3Int side in VbWorld.Sides)
                    if (plan.TryGetValue(cell + side, out ushort near) && VbWorld.Block(near) == leaf && near >> 8 > next)
                    {
                        plan[cell + side] = VbWorld.Value(leaf, next);
                        queue.Enqueue(cell + side);
                    }
            }
        }

        #region Parts
        /// <summary>Nothing, leaves, a small plant or water.</summary>
        private static bool Free(Vector3Int cell)
        {
            if (!plan.TryGetValue(cell, out ushort value))
            {
                if (VbWorld.MapSolid(cell) || !VbWorld.InReach(cell))
                    return false;
                value = VbWorld.Get(cell);
            }
            byte block = VbWorld.Block(value);
            return block == 0 || IsLeaf(block) || block == VbData.ShortGrass || block == VbData.TallGrass || block == VbData.Water;
        }

        private static bool FreeOrLog(Vector3Int cell) => Free(cell) || IsLog(VbWorld.Block(plan.TryGetValue(cell, out ushort value) ? value : VbWorld.Get(cell)));

        private static bool PutLog(Vector3Int cell, int axis = 0)
        {
            if (!Free(cell))
                return false;
            plan[cell] = VbWorld.Value(log, axis);
            return true;
        }

        private static bool PutLeaf(Vector3Int cell)
        {
            if (!Free(cell))
                return false;
            plan[cell] = VbWorld.Value(leaf, Farthest);
            return true;
        }

        /// <summary>How high a tree of this height can get here, with so much room needed on each side at each height.</summary>
        private static int Room(Vector3Int at, int height, Func<int, int> wide)
        {
            for (int y = 0; y <= height + 1; y++)
                for (int x = -wide(y); x <= wide(y); x++)
                    for (int z = -wide(y); z <= wide(y); z++)
                        if (!FreeOrLog(at + new Vector3Int(x, y, z)))
                            return y - 2;
            return height;
        }

        /// <summary>One layer of leaves. Skip gets how far off it is on both sides. A double trunk is two wide.</summary>
        private static void Layer(Vector3Int middle, int radius, bool twice, Func<int, int, bool> skip)
        {
            int more = twice ? 1 : 0;
            for (int x = -radius; x <= radius + more; x++)
                for (int z = -radius; z <= radius + more; z++)
                    if (!skip(twice ? Math.Min(Math.Abs(x), Math.Abs(x - 1)) : Math.Abs(x), twice ? Math.Min(Math.Abs(z), Math.Abs(z - 1)) : Math.Abs(z)))
                        PutLeaf(middle + new Vector3Int(x, 0, z));
        }

        private static Vector3Int Up(Vector3Int from, int by) => from + Vector3Int.up * by;
        private static int Axis(int turn) => (turn & 1) == 1 ? 1 : 2;
        #endregion

        #region Kinds
        /// <summary>Small oak, birch and small jungle: a trunk with a ball of leaves.</summary>
        private static bool Straight(Vector3Int at, int height, int limit)
        {
            if (Room(at, height, y => y < limit ? 0 : 1) < height)
                return false;
            for (int y = 0; y < height; y++)
                PutLog(Up(at, y));
            for (int y = 0; y >= -3; y--)
            {
                int radius = Math.Max(1 - y / 2, 0), now = y;
                Layer(Up(at, height + y), radius, false, (x, z) => x == radius && z == radius && (dice.Next(2) == 0 || now == 0));
            }
            return true;
        }

        private static bool GrowSpruce(Vector3Int at)
        {
            int height = 5 + dice.Next(3) + dice.Next(2), leaves = Math.Max(4, height - dice.Next(1, 3)), widest = dice.Next(2, 4);
            if (Room(at, height, y => y < 2 ? 0 : 2) < height)
                return false;
            for (int y = 0; y < height; y++)
                PutLog(Up(at, y));
            int radius = dice.Next(2), most = 1, back = 0;
            for (int y = dice.Next(3); y >= -leaves; y--)
            {
                int now = radius;
                Layer(Up(at, height + y), now, false, (x, z) => x == now && z == now && now > 0);
                if (radius >= most)
                {
                    radius = back;
                    back = 1;
                    most = Math.Min(most + 1, widest);
                }
                else
                    radius++;
            }
            return true;
        }

        private static bool GrowAcacia(Vector3Int at)
        {
            int height = 5 + dice.Next(3) + dice.Next(3);
            if (Room(at, height, y => y < 1 ? 0 : 2) < height)
                return false;
            int way = dice.Next(4), bend = height - dice.Next(4) - 1, steps = 3 - dice.Next(3), top = 0;
            Vector3Int spot = at;
            for (int y = 0; y < height; y++)
            {
                if (y >= bend && steps > 0)
                {
                    spot += VbData.Ahead(way);
                    steps--;
                }
                if (PutLog(Up(spot, y)))
                    top = y + 1;
            }
            Crown(Up(spot, top), 3);
            int other = dice.Next(4);
            if (other == way)
                return true;
            spot = at;
            top = 0;
            int from = bend - dice.Next(2) - 1;
            steps = 1 + dice.Next(3);
            for (int y = from; y < height && steps > 0; y++, steps--)
            {
                if (y < 1)
                    continue;
                spot += VbData.Ahead(other);
                if (PutLog(Up(spot, y)))
                    top = y + 1;
            }
            if (top > 0)
                Crown(Up(spot, top), 2);
            return true;

            static void Crown(Vector3Int middle, int radius)
            {
                Layer(middle + Vector3Int.down, radius, false, (x, z) => x == radius && z == radius);
                Layer(middle, 1, false, (x, z) => false);
                Layer(middle, radius - 1, false, (x, z) => (x > 1 || z > 1) && x != 0 && z != 0);
            }
        }

        private static bool GrowDarkOak(Vector3Int at)
        {
            int height = 6 + dice.Next(3) + dice.Next(2);
            if (Room(at, height, y => y < 1 ? 0 : y >= height - 1 ? 2 : 1) < height)
                return false;
            int way = dice.Next(4), bend = height - dice.Next(4), steps = 2 - dice.Next(3);
            Vector3Int spot = at;
            for (int y = 0; y < height; y++)
            {
                if (y >= bend && steps > 0)
                {
                    spot += VbData.Ahead(way);
                    steps--;
                }
                if (Free(Up(spot, y)))
                    for (int i = 0; i < 4; i++)
                        PutLog(Up(spot, y) + new Vector3Int(i & 1, 0, i >> 1));
            }
            List<(Vector3Int at, bool twice)> crowns = new List<(Vector3Int, bool)> { (Up(spot, height - 1), true) };
            for (int x = -1; x <= 2; x++)
                for (int z = -1; z <= 2; z++)
                {
                    if (x >= 0 && x <= 1 && z >= 0 && z <= 1 || dice.Next(3) > 0)
                        continue;
                    int length = dice.Next(3) + 2;
                    for (int y = 0; y < length; y++)
                        PutLog(Up(at, height - 2 - y) + new Vector3Int(x, 0, z));
                    crowns.Add((Up(spot, height - 1) + new Vector3Int(x, 0, z), false));
                }
            foreach ((Vector3Int middle, bool twice) in crowns)
                if (!twice)
                {
                    Layer(middle + Vector3Int.down, 2, false, (x, z) => x == 2 && z == 2);
                    Layer(middle, 1, false, (x, z) => false);
                }
                else
                {
                    Layer(middle + Vector3Int.down, 2, true, (x, z) => false);
                    for (int x = -3; x <= 4; x++)
                        for (int z = -3; z <= 4; z++)
                            if (x > -3 && x < 3 || z > -3 && z < 3)
                                PutLeaf(middle + new Vector3Int(x, 0, z));
                    Layer(Up(middle, 1), 2, true, (x, z) => x + z > 2);
                    if (dice.Next(2) == 0)
                        Layer(Up(middle, 2), 0, true, (x, z) => false);
                }
            return true;
        }

        private static bool GrowCherry(Vector3Int at)
        {
            int height = 7 + dice.Next(2);
            if (Room(at, height, y => y < 1 ? 0 : 2) < height)
                return false;
            int first = Math.Max(0, height - 1 + dice.Next(-4, -2)), second = Math.Max(0, height - 5), branches = 1 + dice.Next(3);
            if (second >= first)
                second++;
            int trunk = branches == 3 ? height : branches == 2 ? Math.Max(first, second) + 1 : first + 1;
            for (int y = 0; y < trunk; y++)
                PutLog(Up(at, y));
            List<Vector3Int> crowns = new List<Vector3Int>();
            if (branches == 3)
                crowns.Add(Up(at, trunk));
            int way = dice.Next(4);
            crowns.Add(Branch(way, first));
            if (branches > 1)
                crowns.Add(Branch(way + 2 & 3, second));
            foreach (Vector3Int crown in crowns)
            {
                Petals(crown, 1, 2);
                Petals(crown, 2, 1);
                Petals(crown, 3, 0);
                Hanging(crown, 3, -1);
                Hanging(crown, 2, -2);
            }
            return true;

            Vector3Int Branch(int turn, int start)
            {
                Vector3Int spot = Up(at, start), out1 = VbData.Ahead(turn);
                int ends = height - 1 + dice.Next(-1, 1);
                bool longer = start < trunk - 1 || ends < start;
                Vector3Int to = Up(at, ends) + out1 * (dice.Next(2, 5) + (longer ? 1 : 0));
                for (int i = longer ? 2 : 1; i > 0; i--)
                    PutLog(spot += out1, Axis(turn));
                Vector3Int rise = to.y > spot.y ? Vector3Int.up : Vector3Int.down;
                for (int left; (left = Far(spot, to)) > 0;)
                {
                    bool up = dice.NextDouble() < (float)Math.Abs(to.y - spot.y) / left;
                    spot += up ? rise : out1;
                    PutLog(spot, up ? 0 : Axis(turn));
                }
                return Up(to, 1);
            }

            static int Far(Vector3Int a, Vector3Int b) => Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y) + Math.Abs(a.z - b.z);

            static void Petals(Vector3Int crown, int radius, int y) => Layer(Up(crown, y), radius, false, (x, z) =>
            {
                if (y == -1 && (x == radius || z == radius) && dice.NextDouble() < 0.25)
                    return true;
                bool corner = x == radius && z == radius;
                return radius > 2 ? corner || x + z > radius * 2 - 2 && dice.NextDouble() < 0.25 : corner && dice.NextDouble() < 0.25;
            });

            static void Hanging(Vector3Int crown, int radius, int y)
            {
                Petals(crown, radius, y);
                for (int turn = 0; turn < 4; turn++)
                    for (int k = -radius; k < radius; k++)
                    {
                        Vector3Int cell = Up(crown, y) + VbData.Ahead(turn + 1 & 3) * radius + VbData.Ahead(turn) * k;
                        if (plan.TryGetValue(cell, out ushort value) && VbWorld.Block(value) == leaf && Hang(cell + Vector3Int.down, 1f / 6f))
                            Hang(cell + Vector3Int.down * 2, 1f / 3f);
                    }

                bool Hang(Vector3Int cell, float chance) => Far(cell, crown + Vector3Int.down) < 7 && dice.NextDouble() <= chance && PutLeaf(cell);
            }
        }

        /// <summary>The big oak with branches. With little room above it gets smaller, down to the one that is a balloon.</summary>
        private static bool GrowBigOak(Vector3Int at)
        {
            int height = 3 + dice.Next(12), room = Room(at, height, y => 0);
            if (room < height && room < 4)
                return false;
            int tall = room + 2, trunk = (int)Math.Floor(tall * 0.618);
            List<(Vector3Int at, int from)> crowns = new List<(Vector3Int, int)> { (Up(at, tall - 5), trunk) };
            for (int y = tall - 5; y >= 0; y--)
            {
                float width = Width(tall, y);
                if (width < 0f)
                    continue;
                double far = width * (dice.NextDouble() + 0.328), angle = dice.NextDouble() * 2.0 * Math.PI;
                Vector3Int spot = at + new Vector3Int((int)Math.Floor(far * Math.Sin(angle) + 0.5), y - 1, (int)Math.Floor(far * Math.Cos(angle) + 0.5));
                if (!Limb(spot, Up(spot, 5), false))
                    continue;
                int x = at.x - spot.x, z = at.z - spot.z, from = Math.Min(trunk, (int)(spot.y - at.y - Math.Sqrt(x * x + z * z) * 0.381));
                if (Limb(Up(at, from), spot, false))
                    crowns.Add((spot, from));
            }
            Limb(at, Up(at, trunk), true);
            foreach ((Vector3Int spot, int from) in crowns)
                if (Up(at, from) != spot && from >= tall * 0.2)
                    Limb(Up(at, from), spot, true);
            foreach ((Vector3Int spot, int from) in crowns)
                if (from >= tall * 0.2)
                    for (int y = 4; y >= 0; y--)
                    {
                        int radius = y == 4 || y == 0 ? 2 : 3;
                        Layer(Up(spot, y), radius, false, (x, z) => (x + 0.5f) * (x + 0.5f) + (z + 0.5f) * (z + 0.5f) > radius * radius);
                    }
            return true;

            static float Width(int tall, int y)
            {
                if (y < tall * 0.3f)
                    return -1f;
                float half = tall / 2f, off = half - y;
                return off == 0f ? half * 0.5f : Math.Abs(off) >= half ? 0f : (float)Math.Sqrt(half * half - off * off) * 0.5f;
            }

            static bool Limb(Vector3Int from, Vector3Int to, bool put)
            {
                Vector3Int way = to - from;
                int steps = Math.Max(Math.Abs(way.x), Math.Max(Math.Abs(way.y), Math.Abs(way.z)));
                for (int i = 0; i <= steps; i++)
                {
                    float part = steps == 0 ? 0f : (float)i / steps;
                    Vector3Int off = new Vector3Int((int)Math.Floor(0.5f + way.x * part), (int)Math.Floor(0.5f + way.y * part), (int)Math.Floor(0.5f + way.z * part));
                    int x = Math.Abs(off.x), z = Math.Abs(off.z);
                    if (put)
                        PutLog(from + off, x == 0 && z == 0 ? 0 : x >= z ? 1 : 2);
                    else if (!FreeOrLog(from + off))
                        return false;
                }
                return true;
            }
        }
        #endregion
    }
}
