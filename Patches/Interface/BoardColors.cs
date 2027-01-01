/*
 * ii's Stupid Menu  Patches/Interface/BoardColors.cs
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

using HarmonyLib;
using iiMenu.Libraries.Interface;

namespace iiMenu.Patches.Interface
{
    public class BoardColors
    {
        [HarmonyPatch(typeof(GorillaScoreBoard), nameof(GorillaScoreBoard.OnEnable))]
        public class ScoreboardEnable
        {
            private static void Postfix(GorillaScoreBoard __instance) =>
                CustomBoards.AddScoreboard(__instance);
        }

        [HarmonyPatch(typeof(GorillaComputerTerminal), nameof(GorillaComputerTerminal.Init))]
        public class MonitorInit
        {
            private static void Postfix(GorillaComputerTerminal __instance) =>
                CustomBoards.AddMonitor(__instance);
        }

        [HarmonyPatch(typeof(GorillaComputerTerminal), nameof(GorillaComputerTerminal.OnMaterialsChanged))]
        public class MonitorMaterials
        {
            private static void Postfix(GorillaComputerTerminal __instance) =>
                CustomBoards.AddMonitor(__instance);
        }
    }
}
