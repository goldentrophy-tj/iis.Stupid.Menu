/*
 * ii's Stupid Menu  Patches/Rigs/ShirtBodies.cs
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

using iiMenu.Modules.Classes.Shirts;
using HarmonyLib;
using iiMenu.Modules.Classes;

namespace iiMenu.Patches.Rigs
{
    /// <summary>Some shirts replace the head or the whole body. The game mode still goes first.</summary>
    [HarmonyPatch(typeof(GorillaBodyRenderer), nameof(GorillaBodyRenderer.GetActiveBodyType))]
    public class ShirtBodies
    {
        public static void Postfix(GorillaBodyRenderer __instance, ref GorillaBodyType __result)
        {
            if (ShirtWearer.Bodies.Count > 0 && !GorillaBodyRenderer.oopsAllSkeletons && __instance.gameModeBodyType == GorillaBodyType.Default
                && ShirtWearer.Bodies.TryGetValue(__instance.rig, out GorillaBodyType body))
                __result = body;
        }
    }
}
