/*
 * ii's Stupid Menu  Patches/Safety/AntiCrash/SecondLookSkeletonPatches.cs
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

namespace iiMenu.Patches.Safety.AntiCrash
{
    /// <summary>
    /// Anti App Quit. Blocks the mines skeleton's catch methods so other players
    /// with a skeleton that has its urn opened can't force quit your game.
    ///'s APQ and APQ2 patches. The methods are private, so they are patched by name.
    /// </summary>
    [HarmonyPatch(typeof(SecondLookSkeleton), nameof(SecondLookSkeleton.FloatPlayer))]
    public class AntiAppQuitFloat
    {
        public static bool enabled;

        private static bool Prefix() =>
            !enabled;
    }

    [HarmonyPatch(typeof(SecondLookSkeleton), nameof(SecondLookSkeleton.ChuckPlayer))]
    public class AntiAppQuitChuck
    {
        private static bool Prefix() =>
            !AntiAppQuitFloat.enabled;
    }
}
