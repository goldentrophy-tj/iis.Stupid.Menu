/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbRain.cs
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
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    /// <summary>When it rains and where lightning strikes. Both come from the world clock, so everyone has the same weather without sending it.</summary>
    public static class VbRain
    {
        /// <summary>Once in every hour it rains for 10 to 20 minutes, and two times out of five a part of that is a storm.</summary>
        internal const int Cycle = 3600, Square = 32, Slot = 4;
        private const float StrikeChance = 0.011f;

        public static bool Raining { get; private set; }
        public static bool Storm { get; private set; }
        /// <summary>If rain can fall on this cell.</summary>
        internal static Func<Vector3Int, bool> Open = _ => false;
        internal static bool Falls(Vector3Int cell) => Raining && VbRealm.Of(cell) == null && Open(cell);

        internal static void Set(bool raining, bool storm)
        {
            Raining = raining;
            Storm = storm;
        }

        internal static (bool rain, bool storm) At(double seconds)
        {
            int cycle = (int)(seconds / Cycle);
            double into = seconds - (double)cycle * Cycle, length = 600 + Roll(cycle, 1) * 600, start = Roll(cycle, 2) * (Cycle - length);
            if (into < start || into >= start + length)
                return (false, false);
            double most = Math.Min(length, 780), thunder = 180 + Roll(cycle, 3) * (most - 180), from = start + Roll(cycle, 4) * (length - thunder);
            return (true, Roll(cycle, 5) < 0.4f && into >= from && into < from + thunder);
        }

        /// <summary>If lightning strikes in this square of the map in these few seconds, and where in it and when.</summary>
        internal static bool Strikes(int slot, int x, int z, out Vector2 at, out float late)
        {
            int seed = unchecked(slot * 73856093 ^ x * 19349663 ^ z * 83492791);
            at = new Vector2(x + Roll(seed, 2), z + Roll(seed, 3)) * Square;
            late = Roll(seed, 4) * Slot;
            return Roll(seed, 1) < StrikeChance;
        }

        private static float Roll(int seed, int part)
        {
            unchecked
            {
                uint mixed = (uint)seed * 2654435761u + (uint)part * 3266489917u;
                mixed = (mixed ^ mixed >> 15) * 2246822519u;
                mixed = (mixed ^ mixed >> 13) * 3266489917u;
                return ((mixed ^ mixed >> 16) & 0xFFFFFF) / 16777216f;
            }
        }
    }
}
