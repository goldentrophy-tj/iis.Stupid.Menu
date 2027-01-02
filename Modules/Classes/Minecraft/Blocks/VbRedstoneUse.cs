/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbRedstoneUse.cs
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


using iiMenu.Modules.Classes.Gore;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    public static partial class VbRedstone
    {
        /// <summary>Fills in where the players and mobs are, each with a number of its own. Runs every tick of the host.</summary>
        public static Action<List<(int who, Bounds box)>> Bodies = _ => { };
        /// <summary>The light of the sky from 0 to 15 in a cell, and the time as a part of the day: 0 is noon, 0.5 midnight.</summary>
        public static Func<Vector3Int, (int light, float time)> Sky = _ => (15, 0f);
        /// <summary>If the map is loaded around a cell. When it is not, nothing falls off it.</summary>
        public static Func<Vector3Int, bool> MapHere = _ => true;

        private static readonly System.Random dice = new System.Random();
        /// <summary>The ones of this tick.</summary>
        internal static readonly List<(int who, Bounds box)> bodies = new List<(int, Bounds)>();
        private static readonly HashSet<int> counted = new HashSet<int>();
        private static long quietUntil = -1;

        internal static void Listen()
        {
            VbWorld.Ticked += OnTick;
            VbWorld.Changed += OnChanged;
            VbWorld.BoxChanged += OnBox;
            VbWorld.DropAdded += OnDrop;
            VbWorld.Cleared += () =>
            {
                pointed.Clear();
                flips.Clear();
                stretched.Clear();
                // The blocks of a world that opens now were not placed
                quietUntil = VbWorld.Now;
            };
        }

        #region What things hold on to
        private static readonly Dictionary<int, bool> covers = new Dictionary<int, bool>();
        private static readonly VbNear nothing = (_, __, ___) => 0;

        /// <summary>If this side of a cell holds something: all of it, or with small only its middle.</summary>
        public static bool Sturdy(Vector3Int cell, int side, bool small = false)
        {
            ushort value = VbWorld.Get(cell);
            if (value == 0)
                return VbWorld.MapSolid(cell);
            VbBlock block = VbData.Blocks[(byte)value];
            if (block.shape != VbShape.Model)
                return block.shape == VbShape.Cube || block.shape == VbShape.Cutout && !block.leafy && block.id != VbData.Fronds;
            if (block.look == null || block.passes)
                return false;
            int key = value | side << 16 | (small ? 1 << 20 : 0);
            if (covers.TryGetValue(key, out bool sturdy))
                return sturdy;
            float least = small ? 7f : 0f, most = small ? 9f : 16f;
            Vector3 middle = new Vector3(8f, 8f, 8f);
            foreach (VbPart part in block.look(value >> 8, nothing))
            {
                Vector3 a = part.whole * (part.pivot + part.turn * (part.from - part.pivot) - middle) + middle, b = part.whole * (part.pivot + part.turn * (part.to - part.pivot) - middle) + middle;
                Vector3 from = Vector3.Min(a, b), to = Vector3.Max(a, b);
                int axis = side >> 1, u = (axis + 1) % 3, v = (axis + 2) % 3;
                sturdy |= !part.soft && ((side & 1) == 0 ? to[axis] > 15.9f : from[axis] < 0.1f) && from[u] < least + 0.1f && from[v] < least + 0.1f && to[u] > most - 0.1f && to[v] > most - 0.1f;
            }
            return covers[key] = sturdy;
        }

        /// <summary>For stays: also true while the map there is not loaded.</summary>
        private static bool Holds(Vector3Int cell, int side, bool small = false) => Sturdy(cell + VbWorld.Sides[side], side ^ 1, small) || VbWorld.Get(cell + VbWorld.Sides[side]) == 0 && !MapHere(cell);

        /// <summary>The side of a cell that something placed there holds on to, or -1.</summary>
        private static int Against(VbSpot spot, bool small = false)
        {
            if (spot.against != spot.cell)
                return Sturdy(spot.against, spot.side, small) ? spot.side ^ 1 : -1;
            int best = -1;
            float least = float.MaxValue;
            for (int side = 0; side < 6; side++)
            {
                float far = Vector3.Dot(VbWorld.Middle(spot.cell) + (Vector3)VbWorld.Sides[side] * (VbWorld.Cell * 0.5f) - spot.point, VbWorld.Sides[side]);
                if (Mathf.Abs(far) < least && Sturdy(spot.cell + VbWorld.Sides[side], side ^ 1, small))
                {
                    least = Mathf.Abs(far);
                    best = side;
                }
            }
            return best;
        }

        /// <summary>Where a player looks, as one of six sides.</summary>
        private static int Looks(VbSpot spot) => spot.pitch > 45f ? 3 : spot.pitch < -45f ? 2 : spin[spot.turn];
        #endregion

        #region Levers and buttons
        // Turn in two bits, then the floor, the ceiling or a wall, then on
        private static int HandleSide(int meta) => (meta >> 2 & 3) == 0 ? 3 : (meta >> 2 & 3) == 1 ? 2 : spin[meta & 3];

        private static ushort HandleAim(byte id, VbSpot spot)
        {
            int side = Against(spot);
            return side < 0 ? (ushort)0 : VbWorld.Value(id, side == 3 ? spot.turn : side == 2 ? spot.turn | 4 : turnOf[side] | 8);
        }

        private static bool Toggle(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            Change(cell, (ushort)(value ^ 16 << 8), HandleSide(value >> 8));
            return true;
        }

        private static bool Press(Vector3Int cell, int tenths)
        {
            if ((VbWorld.Get(cell) >> 8 & 16) == 0)
                Toggle(cell);
            VbWorld.Later(cell, tenths);
            return true;
        }

        private static void HandleBack(Vector3Int cell)
        {
            if ((VbWorld.Get(cell) >> 8 & 16) != 0)
                Toggle(cell);
        }

        private static void HandleNear(Vector3Int cell, int tenths)
        {
            if ((VbWorld.Get(cell) >> 8 & 16) != 0)
                VbWorld.Later(cell, tenths);
        }
        #endregion

        #region Pressure plates and tripwire
        private static bool IsPlate(byte id) => id >= VbData.StonePlate && id <= VbData.HeavyPlate;

        private static void OnTick()
        {
            bodies.Clear();
            Bodies(bodies);
            foreach ((int _, Bounds box) in bodies)
            {
                Vector3Int from = VbWorld.CellAt(box.min), to = VbWorld.CellAt(box.max);
                for (int x = from.x; x <= to.x; x++)
                    for (int y = from.y; y <= to.y; y++)
                        for (int z = from.z; z <= to.z; z++)
                            Step(new Vector3Int(x, y, z));
            }
        }

        private static void OnDrop(VbDrop drop)
        {
            if (!VbWorld.Hosting)
                return;
            Vector3Int cell = VbWorld.CellAt(drop.position);
            Step(cell);
            Wake(cell);
            Wake(cell + Vector3Int.down);
        }

        private static void Step(Vector3Int cell)
        {
            byte id = IdAt(cell);
            if ((IsPlate(id) || id == VbData.Tripwire) && !VbWorld.Waits(cell))
                Feel(cell);
        }

        /// <summary>Counts what is on a plate or in a string, and looks again later while there is something.</summary>
        private static void Feel(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            byte id = (byte)value;
            bool wire = id == VbData.Tripwire;
            Vector3 corner = (Vector3)cell * VbWorld.Cell;
            Bounds area = default;
            area.SetMinMax(corner + (wire ? new Vector3(0f, (value >> 8 & 2) != 0 ? 1f : 0f, 0f) : new Vector3(1f, 0f, 1f)) * (VbWorld.Cell / 16f), corner + (wire ? new Vector3(16f, (value >> 8 & 2) != 0 ? 2.5f : 8f, 16f) : new Vector3(15f, 4f, 15f)) * (VbWorld.Cell / 16f));
            counted.Clear();
            foreach ((int who, Bounds box) in bodies)
                if (box.Intersects(area))
                    counted.Add(who);
            int count = counted.Count;
            if (id != VbData.StonePlate)
                foreach (VbDrop drop in VbWorld.Drops.Values)
                    if (area.Intersects(new Bounds(drop.position, Vector3.one * (VbWorld.Cell * 0.5f))))
                        count++;
            int power = id == VbData.LightPlate ? Math.Min(count, 15) : id == VbData.HeavyPlate ? (Math.Min(count, 150) * 15 + 149) / 150 : count > 0 ? 1 : 0;
            ushort now = wire ? (ushort)(value & ~(1 << 8) | power << 8) : VbWorld.Value(id, power);
            if (now != value)
                Change(cell, now, 3);
            if (count > 0)
                VbWorld.Later(cell, id == VbData.StonePlate || id == VbData.OakPlate ? 10 : 5);
        }

        private static void StepNear(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            if ((value >> 8 & (IsPlate((byte)value) ? 15 : 1)) != 0)
                VbWorld.Later(cell, 5);
        }

        private const int MostWire = 40;
        private static Vector3Int sheared;

        /// <summary>A hook looks along its string for the other one. A string that was just broken still pulls.</summary>
        private static void HookNear(Vector3Int cell)
        {
            if (!VbWorld.Waits(cell))
                Hook(cell, false);
        }

        private static void Hook(Vector3Int cell, bool pulled)
        {
            ushort value = VbWorld.Get(cell);
            Vector3Int step = -VbWorld.Sides[spin[value >> 8 & 3]], at = cell + step;
            bool tied = false;
            int length = 0;
            for (; length <= MostWire && IdAt(at) == VbData.Tripwire; length++, at += step)
                pulled |= (VbWorld.Get(at) >> 8 & 1) != 0;
            ushort other = VbWorld.Get(at);
            if (length > 0 && length <= MostWire && (byte)other == VbData.TripwireHook && (other >> 8 & 3) == (value >> 8 & 3 ^ 2))
                tied = true;
            SetHook(cell, value, tied, tied && pulled);
            if (!tied)
                return;
            SetHook(at, other, true, pulled);
            for (at = cell + step; length-- > 0; at += step)
                if ((VbWorld.Get(at) >> 8 & 2) == 0)
                    VbWorld.Set(at, (ushort)(VbWorld.Get(at) | 2 << 8));
        }

        private static void SetHook(Vector3Int cell, ushort value, bool tied, bool pulled)
        {
            ushort now = VbWorld.Value(VbData.TripwireHook, value >> 8 & 3 | (tied ? 4 : 0) | (pulled ? 8 : 0));
            if (now != value)
                Change(cell, now, spin[value >> 8 & 3]);
        }

        private static IEnumerable<Vector3Int> HooksOf(Vector3Int wire)
        {
            foreach (int side in flat)
            {
                Vector3Int at = wire;
                for (int i = 0; i <= MostWire; i++)
                {
                    at += VbWorld.Sides[side];
                    byte id = IdAt(at);
                    if (id == VbData.TripwireHook && spin[VbWorld.Get(at) >> 8 & 3] == side)
                        yield return at;
                    if (id != VbData.Tripwire)
                        break;
                }
            }
        }

        private static void WireGone(Vector3Int cell, ushort value)
        {
            bool cut = sheared == cell && (value >> 8 & 2) != 0;
            sheared = default;
            foreach (Vector3Int hook in HooksOf(cell))
            {
                ushort now = VbWorld.Get(hook);
                if ((now >> 8 & 4) != 0 && !cut)
                {
                    SetHook(hook, now, false, true);
                    VbWorld.Later(hook, 5);
                }
                else
                    VbWorld.Tell1(hook);
            }
            foreach (int side in flat)
                Loose(cell, side);
        }

        private static void HookGone(Vector3Int cell, ushort value)
        {
            int side = spin[value >> 8 & 3];
            VbWorld.Tell(cell + VbWorld.Sides[side]);
            Loose(cell, side ^ 1);
        }

        /// <summary>The string that starts here is not tied any more.</summary>
        private static void Loose(Vector3Int cell, int side)
        {
            Vector3Int at = cell + VbWorld.Sides[side];
            for (; IdAt(at) == VbData.Tripwire && (VbWorld.Get(at) >> 8 & 2) != 0; at += VbWorld.Sides[side])
                VbWorld.Set(at, (ushort)(VbWorld.Get(at) & ~(2 << 8)));
            if (IdAt(at) == VbData.TripwireHook)
                VbWorld.Tell1(at);
        }
        #endregion

        #region Things that look around
        private static void OnChanged(Vector3Int cell, ushort before, ushort now)
        {
            if (!VbWorld.Hosting || VbWorld.Now <= quietUntil)
                return;
            for (int side = 0; side < 6; side++)
            {
                Vector3Int at = cell + VbWorld.Sides[side];
                ushort value = VbWorld.Get(at);
                if ((byte)value == VbData.Observer && (value >> 8) == (side ^ 1))
                    VbWorld.Later(at, 1);
            }
            byte was = (byte)before, id = (byte)now;
            if (Reads[was] != null || Reads[id] != null)
                TellReaders(cell);
            if (id == VbData.Tripwire && (was != id || ((before ^ now) >> 8 & 1) != 0))
                foreach (Vector3Int hook in HooksOf(cell))
                    VbWorld.Tell1(hook);
        }

        private static void ObserverNear(Vector3Int cell)
        {
            if ((VbWorld.Get(cell) >> 8 & 8) != 0)
                VbWorld.Later(cell, 1);
        }

        private static void ObserverLater(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            Change(cell, (ushort)(value ^ 8 << 8), (value >> 8 & 7) % 6 ^ 1);
        }

        /// <summary>Something that flies hit a block. Arrows keep a target on for longer.</summary>
        public static void Hit(Vector3Int cell, Vector3 point, bool arrow)
        {
            if (IdAt(cell) == VbData.Target)
                Light(cell, TargetPower(cell, point), arrow ? 10 : 4);
        }

        private static bool Light(Vector3Int cell, int power, int tenths)
        {
            if (VbWorld.Waits(cell))
                return false;
            VbWorld.Set(cell, VbWorld.Value(VbData.Target, Math.Max(1, Math.Min(15, power))));
            VbWorld.Later(cell, tenths);
            return true;
        }

        public static int TargetPower(Vector3Int cell, Vector3 point)
        {
            Vector3 off = (point - VbWorld.Middle(cell)) / VbWorld.Cell;
            float x = Mathf.Abs(off.x), y = Mathf.Abs(off.y), z = Mathf.Abs(off.z), far = x >= y && x >= z ? Math.Max(y, z) : y >= z ? Math.Max(x, z) : Math.Max(x, y);
            return Math.Max(1, (int)Math.Ceiling(15f * Mathf.Clamp01((0.5f - far) / 0.5f)));
        }

        private static void DaylightLater(Vector3Int cell)
        {
            int meta = VbWorld.Meta(VbWorld.Get(cell));
            (int light, float time) = Sky(cell);
            // Java Edition's numbers: the night takes 11 levels of the sky's light, and the sun counts as a bit higher than it is
            float sun = time * 2f * Mathf.PI;
            int left = light - (int)(11f * (1f - Mathf.Clamp01(Mathf.Cos(sun) * 2f + 0.5f)));
            int power = (meta & 16) != 0 ? 15 - left : left <= 0 ? 0 : (int)Math.Round(left * Mathf.Cos(sun + ((time < 0.5f ? 0f : 2f * Mathf.PI) - sun) * 0.2f));
            power = Math.Max(0, Math.Min(15, power));
            if (power != (meta & 15))
                VbWorld.Set(cell, VbWorld.Value(VbData.DaylightDetector, power | meta & 16));
            VbWorld.Later(cell, 10);
        }
        #endregion

        #region Things that power moves
        private static void LampNear(Vector3Int cell)
        {
            bool lit = VbWorld.Get(cell) >> 8 != 0, gets = Powered(cell);
            if (gets && !lit)
                VbWorld.Set(cell, VbWorld.Value(VbData.RedstoneLamp, 1));
            else if (lit && !gets)
                VbWorld.Later(cell, 2);
        }

        private static void LampLater(Vector3Int cell)
        {
            if (VbWorld.Get(cell) >> 8 != 0 && !Powered(cell))
                VbWorld.Set(cell, VbData.RedstoneLamp);
        }

        /// <summary>Doors, trapdoors and gates: open is bit 4, and this bit remembers the power. Only a change of the power moves them.</summary>
        private static void DoorNear(Vector3Int cell, int bit)
        {
            ushort value = VbWorld.Get(cell);
            VbBlock block = VbData.Blocks[(byte)value];
            Vector3Int other = cell;
            ushort half = 0;
            if (block.pair != null)
            {
                (other, half) = block.pair(cell, value);
                if (VbWorld.Get(other) != half)
                    return;
            }
            bool gets = Powered(cell) || block.pair != null && Powered(other);
            if (gets == ((value >> 8 & bit) != 0))
                return;
            int Now(int meta) => meta & ~(bit | 4) | (gets ? bit | 4 : 0);
            VbWorld.Set(cell, VbWorld.Value(block.id, Now(value >> 8)));
            if (block.pair != null)
                VbWorld.Set(other, VbWorld.Value(block.id, Now(half >> 8)));
        }

        private static void NoteNear(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            if (Powered(cell) != ((value >> 8 & 32) != 0))
                VbWorld.Set(cell, (ushort)(value ^ 32 << 8));
        }

        /// <summary>The pitch goes up by one. The last bit flips every time, so that everyone hears it.</summary>
        private static bool Tune(Vector3Int cell)
        {
            int meta = VbWorld.Meta(VbWorld.Get(cell));
            return VbWorld.Set(cell, VbWorld.Value(VbData.NoteBlock, ((meta & 31) + 1) % 25 | (meta ^ 64) & 96));
        }

        private static void BellNear(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            bool had = (value >> 8 & 16) != 0;
            if (Powered(cell) != had)
                VbWorld.Set(cell, (ushort)(value ^ (had ? 16 : 48) << 8));
        }
        #endregion

        #region Instruments
        public static readonly string[] Instruments = { "harp", "basedrum", "snare", "hat", "bass", "flute", "bell", "guitar", "chime", "xylophone", "iron_xylophone", "cow_bell", "didgeridoo", "bit", "banjo", "pling" };

        private static readonly Dictionary<string, int> players = new Dictionary<string, int>
        {
            ["Clay"] = 5, ["Honeycomb Block"] = 5, ["Block of Gold"] = 6, ["Packed Ice"] = 8, ["Bone Block"] = 9, ["Block of Iron"] = 10, ["Soul Sand"] = 11, ["Pumpkin"] = 12, ["Block of Emerald"] = 13, ["Hay Bale"] = 14, ["Glowstone"] = 15,
            ["Sand"] = 2, ["Gravel"] = 2, ["Glass"] = 3
        };

        /// <summary>The instrument of a note block that stands on this block.</summary>
        public static int Instrument(ushort below)
        {
            if (below == 0)
                return 0;
            VbBlock block = VbData.Blocks[(byte)below];
            if (players.TryGetValue(block.name, out int own))
                return own;
            if (block.name.EndsWith("Wool"))
                return 7;
            if (block.name.EndsWith("Concrete Powder"))
                return 2;
            if (block.name.EndsWith("Glass"))
                return 3;
            return block.tool == VbTool.Axe ? 4 : block.tool == VbTool.Pick && block.needsTool ? 1 : 0;
        }
        #endregion
    }
}
