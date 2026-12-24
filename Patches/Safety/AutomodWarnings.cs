/*
 * ii's Stupid Menu  Patches/Safety/AutomodWarnings.cs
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
using iiMenu.Libraries.Interface;
using UnityEngine.UI;

namespace iiMenu.Patches.Safety
{
    public static class AutomodWarnings
    {
        public static bool enabled;

        // The game writes the board text first, then opens the overlay. Only sanctions pass isSanction.
        [HarmonyPatch(typeof(GorillaMetaReport), "StartOverlay")]
        public static class Overlay
        {
            private static bool Prefix(GorillaMetaReport __instance, bool isSanction)
            {
                if (!enabled || !isSanction)
                    return true;

                Notifications.SendFormat("red", "AUTOMOD", __instance.ReportText.GetComponent<Text>().text, 10000);
                return false;
            }
        }
    }
}
