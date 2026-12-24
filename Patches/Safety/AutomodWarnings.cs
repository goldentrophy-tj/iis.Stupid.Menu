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

namespace iiMenu.Patches.Safety
{
    public static class AutomodWarnings
    {
        public static bool enabled;

        private static void Notify(string message) =>
            Notifications.SendFormat("red", "AUTOMOD", message, 10000);

        [HarmonyPatch(typeof(GorillaMetaReport), "OnWarning")]
        public static class Warning
        {
            private static bool Prefix(string warningNotification)
            {
                if (!enabled)
                    return true;

                // "kind|reason,reason"
                string[] parts = warningNotification.Split('|');
                if (parts.Length != 2)
                    return true;

                Notify($"{parts[0].ToUpper()} WARNING FOR {parts[1].Replace(",", ", ").ToUpper()}");
                return false;
            }
        }

        [HarmonyPatch(typeof(GorillaMetaReport), "OnMuteSanction")]
        public static class Mute
        {
            private static bool Prefix(string muteNotification)
            {
                if (!enabled)
                    return true;

                // "voice|...|seconds", with no seconds for a permanent mute
                string[] parts = muteNotification.Split('|');
                if (parts.Length != 3 || !parts[0].Equals("voice", System.StringComparison.OrdinalIgnoreCase))
                    return true;

                bool timed = int.TryParse(parts[2], out int seconds);
                if (GorillaTagger.hasInstance)
                    GorillaTagger.moderationMutedTime = timed ? seconds : float.PositiveInfinity;

                Notify(timed ? $"MUTED FOR {seconds / 60} MINUTES" : "MUTED FOREVER");
                return false;
            }
        }
    }
}
