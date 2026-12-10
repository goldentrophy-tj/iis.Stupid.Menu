/*
 * ii's Stupid Menu  Patches/Interface/PlayerStats.cs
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

using HarmonyLib;

namespace iiMenu.Patches.Interface
{
    [HarmonyPatch(typeof(GTPlayerStats), nameof(GTPlayerStats.DelayedUpdate))]
    public class PlayerStats
    {
        public static bool SpoofFPS;
        public static bool SpoofTargetFPS;
        public static short FPS = 90;
        public static short TargetFPS = 90;
        public static bool SpazFPS;
        public static bool SpazTargetFPS;
        public static bool SpazPing;
        public static bool SpazSystemProperties;

        public static bool Prefix()
        {
            if (SpazFPS || SpazTargetFPS || SpazPing || SpazSystemProperties)
            {
                if (SpazPing)
                    GTPlayerStats.Ping = (short)UnityEngine.Random.Range(short.MinValue, short.MaxValue + 1);
                if (SpazSystemProperties)
                    GTPlayerStats.SystemPropertiesFlags = (SystemProperties)UnityEngine.Random.Range(0, 0x4000);
                if (SpazFPS)
                    GTPlayerStats.FPS = (short)UnityEngine.Random.Range(short.MinValue, short.MaxValue + 1);
                if (SpazTargetFPS)
                    GTPlayerStats.TargetFPS = (short)UnityEngine.Random.Range(short.MinValue, short.MaxValue + 1);

                return false;
            }

            if (SpoofFPS || SpoofTargetFPS)
            {
                if (SpoofFPS)
                    GTPlayerStats.FPS = FPS;
                if (SpoofTargetFPS)
                    GTPlayerStats.TargetFPS = TargetFPS;

                return false;
            }
            return true;
        }
    }
}
