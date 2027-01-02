/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbRedstonePower.cs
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
    /// <summary>How redstone power goes from block to block. A side is a number in VbWorld.Sides. Other blocks join in by setting their id in the tables here.</summary>
    public static partial class VbRedstone
    {
        /// <summary>The power from 0 to 15 a block gives out of one side: its cell, its meta and that side. Strong power also goes through the block that it reaches.</summary>
        public static readonly Func<Vector3Int, int, int, int>[] Weak = new Func<Vector3Int, int, int, int>[256], Strong = new Func<Vector3Int, int, int, int>[256];
        /// <summary>What a comparator reads from a block, 0 to 15. A block with slots that is not here gives how full it is.</summary>
        public static readonly Func<Vector3Int, int>[] Reads = new Func<Vector3Int, int>[256];
        /// <summary>If dust next to this side of a block with this meta points to it.</summary>
        public static readonly Func<int, int, bool>[] Joins = new Func<int, int, bool>[256];
        /// <summary>If power goes through a block. Null is true for a whole cube that no light goes through.</summary>
        public static readonly bool?[] Conducts = new bool?[256];

        private static readonly int[] spin = { 4, 0, 5, 1 }, turnOf = { 1, 3, -1, -1, 0, 2 }, flat = { 0, 1, 4, 5 };
        private static bool quiet;

        public static bool Conductor(ushort value) => value != 0 && (Conducts[(byte)value] ?? VbData.Blocks[(byte)value].Opaque);

        /// <summary>What comes out of this side of a cell, with the strong power that goes through it.</summary>
        public static int From(Vector3Int cell, int side)
        {
            ushort value = VbWorld.Get(cell);
            int power = value == 0 ? 0 : Weak[(byte)value]?.Invoke(cell, value >> 8, side) ?? 0;
            if (power >= 15 || value != 0 && !Conductor(value))
                return power;
            int through = Into(cell);
            return through > power && (value != 0 || VbWorld.MapSolid(cell)) ? through : power;
        }

        /// <summary>The strong power that reaches a cell.</summary>
        private static int Into(Vector3Int cell)
        {
            int most = 0;
            for (int side = 0; side < 6 && most < 15; side++)
                most = Math.Max(most, StrongFrom(cell + VbWorld.Sides[side], side ^ 1));
            return most;
        }

        private static int StrongFrom(Vector3Int cell, int side)
        {
            ushort value = VbWorld.Get(cell);
            return value == 0 ? 0 : Strong[(byte)value]?.Invoke(cell, value >> 8, side) ?? 0;
        }

        /// <summary>The power a block in this cell gets from what is around it.</summary>
        public static int PowerAt(Vector3Int cell)
        {
            int most = 0;
            for (int side = 0; side < 6 && most < 15; side++)
                most = Math.Max(most, From(cell + VbWorld.Sides[side], side ^ 1));
            return most;
        }

        public static bool Powered(Vector3Int cell)
        {
            for (int side = 0; side < 6; side++)
                if (From(cell + VbWorld.Sides[side], side ^ 1) > 0)
                    return true;
            return false;
        }

        /// <summary>Changes a block that gives power, and lets what is behind the block on this side look too.</summary>
        public static void Change(Vector3Int cell, ushort value, int side)
        {
            VbWorld.Set(cell, value);
            VbWorld.Tell(cell + VbWorld.Sides[side]);
        }

        private static byte IdAt(Vector3Int cell) => (byte)VbWorld.Get(cell);

        #region Dust
        private static readonly Dictionary<Vector3Int, int> wave = new Dictionary<Vector3Int, int>();
        private static readonly Queue<(Vector3Int cell, int power)> falling = new Queue<(Vector3Int, int)>();
        private static readonly Queue<Vector3Int> rising = new Queue<Vector3Int>();
        private static readonly List<Vector3Int> emptied = new List<Vector3Int>();
        private static readonly Vector3Int[] linked = new Vector3Int[12];
        private static Vector3Int origin;
        private static readonly VbNear around = (x, y, z) => VbWorld.Get(new Vector3Int(origin.x + x, origin.y + y, origin.z + z));

        private static bool IsDust(ushort value) => (byte)value == VbData.RedstoneWire;

        /// <summary>A bit for every side that dust points to, and the same bit 8 higher where it also climbs up there.</summary>
        // shortcut: a piece of the map next to dust counts as air here, because this also runs on threads that can not look at the map
        public static int Shape(int meta, VbNear near)
        {
            int mask = 0;
            bool roof = Conductor(near(0, 1, 0));
            foreach (int side in flat)
            {
                Vector3Int way = VbWorld.Sides[side];
                ushort next = near(way.x, 0, way.z);
                if (!roof && IsDust(near(way.x, 1, way.z)))
                    mask |= 1 << side | (next == 0 || Conductor(next) ? 256 << side : 0);
                else if (IsDust(next) || next != 0 && Joins[(byte)next]?.Invoke(next >> 8, side ^ 1) == true || !Conductor(next) && IsDust(near(way.x, -1, way.z)))
                    mask |= 1 << side;
            }
            if (mask == 0)
                return (meta & 16) != 0 ? 0 : 51;
            bool x = (mask & 3) != 0, z = (mask & 48) != 0;
            return mask | (z ? 0 : 3) | (x ? 0 : 48);
        }

        private static int DustPower(Vector3Int cell, int meta, int side)
        {
            int power = meta & 15;
            if (quiet || power == 0 || side == 2)
                return 0;
            if (side == 3)
                return power;
            origin = cell;
            return (Shape(meta, around) >> side & 1) != 0 ? power : 0;
        }

        private static int Level(Vector3Int cell) => wave.TryGetValue(cell, out int power) ? power : VbWorld.Meta(VbWorld.Get(cell)) & 15;

        /// <summary>The dust that gives this one power, or the dust that gets power from it.</summary>
        private static int Links(Vector3Int cell, bool gives)
        {
            int count = 0;
            bool roof = Conductor(VbWorld.Get(cell + Vector3Int.up));
            foreach (int side in flat)
            {
                Vector3Int beside = cell + VbWorld.Sides[side];
                ushort next = VbWorld.Get(beside);
                if (IsDust(next))
                {
                    linked[count++] = beside;
                    continue;
                }
                bool through = Conductor(next);
                Vector3Int high = beside + Vector3Int.up, low = beside + Vector3Int.down;
                // It goes down over the edge of a conductor only, and up over glass too
                if (!roof && IsDust(VbWorld.Get(high)) && (gives || next == 0 || through))
                    linked[count++] = high;
                if (!through && IsDust(VbWorld.Get(low)) && (!gives || VbWorld.Get(cell + Vector3Int.down) is ushort under && (under == 0 || Conductor(under))))
                    linked[count++] = low;
            }
            return count;
        }

        private static int Wanted(Vector3Int cell)
        {
            quiet = true;
            int power = PowerAt(cell);
            quiet = false;
            for (int i = power < 15 ? Links(cell, false) - 1 : -1; i >= 0; i--)
                power = Math.Max(power, Level(linked[i]) - 1);
            return power;
        }

        private static void Flow(Vector3Int cell)
        {
            int had = Level(cell), wanted = Wanted(cell);
            if (had == wanted)
                return;
            if (wanted < had)
            {
                wave[cell] = 0;
                falling.Enqueue((cell, had));
                while (falling.Count > 0)
                {
                    (Vector3Int from, int power) = falling.Dequeue();
                    emptied.Add(from);
                    for (int i = Links(from, true) - 1; i >= 0; i--)
                        if (Level(linked[i]) is int there && there > 0 && there < power)
                        {
                            wave[linked[i]] = 0;
                            falling.Enqueue((linked[i], there));
                        }
                }
                foreach (Vector3Int empty in emptied)
                    if (Wanted(empty) is int again && again > Level(empty))
                    {
                        wave[empty] = again;
                        rising.Enqueue(empty);
                    }
                emptied.Clear();
            }
            else
            {
                wave[cell] = wanted;
                rising.Enqueue(cell);
            }
            while (rising.Count > 0)
            {
                Vector3Int from = rising.Dequeue();
                int power = Level(from) - 1;
                for (int i = Links(from, true) - 1; i >= 0; i--)
                    if (Level(linked[i]) < power)
                    {
                        wave[linked[i]] = power;
                        rising.Enqueue(linked[i]);
                    }
            }
            foreach (KeyValuePair<Vector3Int, int> dust in wave)
            {
                ushort value = VbWorld.Get(dust.Key);
                if ((value >> 8 & 15) == dust.Value)
                    continue;
                VbWorld.Set(dust.Key, VbWorld.Value(VbData.RedstoneWire, dust.Value | value >> 8 & 16));
                Spread(dust.Key);
            }
            wave.Clear();
        }

        /// <summary>Tells what dust reaches through the blocks around it, and the pistons and dispensers that feel the cell above them.</summary>
        private static void Spread(Vector3Int cell)
        {
            for (int side = 0; side < 6; side++)
            {
                Vector3Int beside = cell + VbWorld.Sides[side];
                ushort value = VbWorld.Get(beside);
                if (Conductor(value) || value == 0 && side == 3)
                    for (int i = 0; i < 6; i++)
                        if (i != (side ^ 1))
                            VbWorld.Tell1(beside + VbWorld.Sides[i]);
                if (side != 2)
                    VbWorld.Tell1(beside + Vector3Int.down);
            }
        }

        /// <summary>Dust one step up or down can point here now.</summary>
        private static void Corners(Vector3Int cell)
        {
            foreach (int side in flat)
                VbWorld.Tell(cell + VbWorld.Sides[side]);
        }

        private static readonly Dictionary<Vector3Int, int> pointed = new Dictionary<Vector3Int, int>();

        private static void DustNear(Vector3Int cell)
        {
            Flow(cell);
            // Where it points also changes what gets power
            origin = cell;
            int shape = Shape(VbWorld.Meta(VbWorld.Get(cell)), around) & 51;
            if (pointed.TryGetValue(cell, out int before) && before == shape)
                return;
            pointed[cell] = shape;
            VbWorld.Tell(cell);
            Spread(cell);
        }
        #endregion

        #region Torches
        private static readonly Dictionary<Vector3Int, List<long>> flips = new Dictionary<Vector3Int, List<long>>();

        /// <summary>The side that the thing with this meta holds on to: 0 is the floor, 1 to 4 are the walls by turn.</summary>
        private static int TorchSide(int meta) => (meta & 7) == 0 ? 3 : spin[(meta & 7) - 1 & 3];

        private static bool TorchGets(Vector3Int cell, int meta) => From(cell + VbWorld.Sides[TorchSide(meta)], TorchSide(meta) ^ 1) > 0;

        private static void TorchNear(Vector3Int cell)
        {
            int meta = VbWorld.Meta(VbWorld.Get(cell));
            if (((meta & 8) == 0) == TorchGets(cell, meta))
                VbWorld.Later(cell, 1);
        }

        private static void TorchLater(Vector3Int cell)
        {
            int meta = VbWorld.Meta(VbWorld.Get(cell));
            bool gets = TorchGets(cell, meta), lit = (meta & 8) == 0;
            flips.TryGetValue(cell, out List<long> times);
            times?.RemoveAll(time => VbWorld.Now - time > 30);
            if (lit && gets)
            {
                Glow(cell, meta | 8);
                if (times == null)
                    flips[cell] = times = new List<long>();
                times.Add(VbWorld.Now);
                if (times.Count < 8)
                    return;
                VbSounds.Play("fizz", VbWorld.Middle(cell), 0.5f);
                VbWorld.Later(cell, 80);
            }
            else if (!lit && !gets && (times == null || times.Count < 8))
                Glow(cell, meta & 7);
        }

        private static void Glow(Vector3Int cell, int meta)
        {
            VbWorld.Set(cell, VbWorld.Value(VbData.RedstoneTorch, meta));
            foreach (Vector3Int side in VbWorld.Sides)
                VbWorld.Tell(cell + side);
        }
        #endregion

        #region Repeaters and comparators
        private static bool IsDiode(ushort value) => (byte)value == VbData.Repeater || (byte)value == VbData.Comparator;

        private static int Behind(Vector3Int cell, int turn)
        {
            Vector3Int back = cell + VbWorld.Sides[spin[turn] ^ 1];
            int power = From(back, spin[turn]);
            return power < 15 && VbWorld.Get(back) is ushort value && IsDust(value) ? Math.Max(power, value >> 8 & 15) : power;
        }

        private static int Beside(Vector3Int cell, int turn, bool diodes)
        {
            int most = 0;
            for (int i = 1; i < 4; i += 2)
            {
                int side = spin[turn + i & 3];
                Vector3Int at = cell + VbWorld.Sides[side];
                ushort value = VbWorld.Get(at);
                if (value == 0 || diodes && !IsDiode(value))
                    continue;
                most = Math.Max(most, (byte)value == VbData.RedstoneBlock ? 15 : IsDust(value) ? value >> 8 & 15 : StrongFrom(at, side ^ 1));
            }
            return most;
        }

        /// <summary>A diode that points into another one goes first, and off goes before on, like in Minecraft.</summary>
        private static int Turn(Vector3Int cell, int turn, bool on)
        {
            ushort front = VbWorld.Get(cell + VbWorld.Sides[spin[turn]]);
            return IsDiode(front) && (front >> 8 & 3) != (turn ^ 2) ? 0 : on ? 1 : 2;
        }

        private static void RepeaterNear(Vector3Int cell)
        {
            int meta = VbWorld.Meta(VbWorld.Get(cell)), turn = meta & 3;
            bool locked = Beside(cell, turn, true) > 0, on = (meta & 16) != 0;
            if (locked != ((meta & 32) != 0))
                VbWorld.Set(cell, VbWorld.Value(VbData.Repeater, meta ^= 32));
            if (!locked && on != Behind(cell, turn) > 0)
                VbWorld.Later(cell, (meta >> 2 & 3) + 1, 0, Turn(cell, turn, on));
        }

        private static void RepeaterLater(Vector3Int cell)
        {
            int meta = VbWorld.Meta(VbWorld.Get(cell)), turn = meta & 3;
            if (Beside(cell, turn, true) > 0)
                return;
            bool on = (meta & 16) != 0, gets = Behind(cell, turn) > 0;
            if (on && gets)
                return;
            Change(cell, VbWorld.Value(VbData.Repeater, meta ^ 16), spin[turn]);
            // A pulse that is shorter than the delay still comes out as long as the delay
            if (!on && !gets)
                VbWorld.Later(cell, (meta >> 2 & 3) + 1, 0, 1);
        }

        private static int Compared(Vector3Int cell, int meta)
        {
            int turn = meta & 3, side = spin[turn] ^ 1, power = Behind(cell, turn);
            Vector3Int back = cell + VbWorld.Sides[side];
            int read = ReadAt(back);
            if (read < 0 && power < 15 && ReadAt(back + VbWorld.Sides[side]) is int far && far >= 0 && (Conductor(VbWorld.Get(back)) || VbWorld.MapSolid(back)))
                read = far;
            if (read >= 0)
                power = read;
            int sides = Beside(cell, turn, false);
            return sides > power ? 0 : (meta & 4) != 0 ? power - sides : power;
        }

        private static void ComparatorNear(Vector3Int cell)
        {
            int meta = VbWorld.Meta(VbWorld.Get(cell));
            if (Compared(cell, meta) != meta >> 3)
                VbWorld.Later(cell, 1, 0, Turn(cell, meta & 3, false) == 0 ? 2 : 3);
        }

        private static void ComparatorLater(Vector3Int cell)
        {
            int meta = VbWorld.Meta(VbWorld.Get(cell)), power = Compared(cell, meta);
            if (power != meta >> 3)
                Change(cell, VbWorld.Value(VbData.Comparator, meta & 7 | power << 3), spin[meta & 3]);
        }

        /// <summary>-1 when there is nothing to read.</summary>
        private static int ReadAt(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            if (value == 0)
                return -1;
            if (Reads[(byte)value] != null)
                return Reads[(byte)value](cell);
            return VbData.Blocks[(byte)value].slots == 0 ? -1 : VbWorld.Boxes.TryGetValue(cell, out VbBox box) ? Fullness(box) : 0;
        }

        public static int Fullness(VbBox box) => Scale(Full(box, 0f), box.slots.Length);

        internal static float Full(VbBox box, float full)
        {
            foreach (VbStack stack in box.slots)
                if (!stack.Empty)
                    full += (float)stack.count / stack.Item.stack;
            return full;
        }

        internal static int Scale(float full, int slots) => full == 0f ? 0 : 1 + (int)(full / slots * 14f);

        /// <summary>What a comparator reads from this cell is different now. Blocks that change their value or their box do not need it.</summary>
        public static void TellReaders(Vector3Int cell)
        {
            foreach (int side in flat)
            {
                Vector3Int at = cell + VbWorld.Sides[side];
                if (IdAt(at) != VbData.Comparator)
                    at += VbWorld.Sides[side];
                if (IdAt(at) == VbData.Comparator)
                    VbWorld.Tell1(at);
            }
        }
        #endregion
    }
}
