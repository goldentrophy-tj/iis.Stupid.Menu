/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Ground/VbStronghold.cs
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
using iiMenu.Modules.Classes.Minecraft.Blocks;
using System;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Ground
{
    /// <summary>Finds the place in the ground of a map where its stronghold is. The same for everyone, from the seed of the world.</summary>
    internal static class VbStronghold
    {
        /// <summary>How deep under the open air the portal room is, in cells. Closer it would be seen, deeper nobody finds it.</summary>
        internal const int Least = 3, Most = 30;
        private const int Looks = 30000, MostTries = 150000, Blind = 60000;

        /// <summary>If a place belongs to this map.</summary>
        internal static Func<Vector3, bool> Mine = _ => true;
        /// <summary>A quick look at the map, which may say yes too often.</summary>
        internal static Func<Vector3Int, int, bool> Maybe = (_, __) => true;

        // First it finds out how big the map is, then it tries places in it
        private static Vector3Int low, high, least, most;
        private static int number, found;
        internal static bool Over { get; private set; }

        internal static void Restart()
        {
            low = new Vector3Int(-520, -60, -840);
            high = new Vector3Int(520, 120, 280);
            (least, most) = (high, low);
            number = found = 0;
            Over = false;
        }

        /// <summary>Goes on with this many numbers. True when there is a place to look at closely.</summary>
        internal static bool Next(int count, out Vector3Int at, out int turn)
        {
            for (at = default, turn = 0; count > 0 && !Over; count--)
            {
                at = Spot(number++, out turn);
                bool mine = Mine(VbWorld.Middle(at));
                if (number <= Looks)
                {
                    if (!mine)
                        continue;
                    found++;
                    least = Vector3Int.Min(least, at);
                    most = Vector3Int.Max(most, at);
                    continue;
                }
                if (number == Looks + 1)
                {
                    Over = found == 0;
                    (low, high) = (least - Vector3Int.one * 8, most + Vector3Int.one * 9);
                    // The ground of some maps belongs to no map or to the one below
                    low.y -= 24;
                    continue;
                }
                Over = number >= MostTries;
                if ((mine || number > Blind && Mine(VbWorld.Middle(at + Vector3Int.up * 24))) && Maybe(at, turn))
                    return true;
            }
            return false;
        }

        private static Vector3Int Spot(int number, out int turn)
        {
            uint one = VbRealm.Hash(number, 1, 0, 35), two = VbRealm.Hash(number, 2, 0, 35), three = VbRealm.Hash(number, 3, 0, 35);
            turn = (int)(one >> 30);
            return new Vector3Int(low.x + (int)((one & 0xFFFFFF) % (high.x - low.x)), low.y + (int)(two % (high.y - low.y)), low.z + (int)(three % (high.z - low.z)));
        }

        /// <summary>The box it is in, in metres, with this many cells around it.</summary>
        internal static void Box(Vector3Int at, int turn, int more, out Vector3 min, out Vector3 max)
        {
            Vector3Int a = VbEnd.Turned(VbEnd.Low, turn), b = VbEnd.Turned(VbEnd.High, turn);
            min = (Vector3)(at + Vector3Int.Min(a, b) - Vector3Int.one * more) * VbWorld.Cell;
            max = (Vector3)(at + Vector3Int.Max(a, b) + Vector3Int.one * (more + 1)) * VbWorld.Cell;
        }

        /// <summary>If there is nothing but ground here, and open air not too far above. On the thread that has the shell.</summary>
        internal static bool Fits(VbShell shell, Vector3Int at, int turn)
        {
            Box(at, turn, 1, out Vector3 min, out Vector3 max);
            if (!Ground(at + Vector3Int.up * 2))
                return false;
            foreach (int triangle in shell.Near(min, max))
                if (!shell.SourceOf(triangle).thin && VbPit.Touches(shell.Point(triangle * 3), shell.Point(triangle * 3 + 1), shell.Point(triangle * 3 + 2), min, max))
                    return false;
            for (int i = 0; i < 8; i++)
                if (!Ground(at + VbEnd.Turned(new Vector3Int((i & 1) == 0 ? VbEnd.Low.x : VbEnd.High.x, (i & 2) == 0 ? VbEnd.Low.y : VbEnd.High.y, (i & 4) == 0 ? VbEnd.Low.z : VbEnd.High.z), turn)))
                    return false;
            for (int up = VbEnd.High.y + 1; up <= Most; up++)
            {
                Vector3 point = VbWorld.Middle(at + Vector3Int.up * up);
                if (shell.Inside(point))
                    continue;
                return up >= VbEnd.High.y + Least && !shell.Void(point);
            }
            return false;

            bool Ground(Vector3Int cell) => shell.Inside(VbWorld.Middle(cell)) && shell.Around(VbWorld.Middle(cell), out _, out _, out _);
        }
    }
}
