/*
 * ii's Stupid Menu  Patches/Netcode/RoomConnection.cs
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
using iiMenu.Modules;

namespace iiMenu.Patches.Netcode
{
    public class RoomConnection
    {
        [HarmonyPatch(typeof(NetworkSystemPUN), nameof(NetworkSystemPUN.ConnectToRoom))]
        public class ConnectToRoom
        {
            public static bool Prefix(string roomName, RoomConfig opts, int regionIndex = -1)
            {
                if (Manager.GetIndex("Anti Link").enabled)
                    iiMenu.Modules.Categories.Safety.ApplyAntiLink();

                if (Manager.GetIndex("Unlock Fan Club Subscription").enabled)
                {
                    if (opts.MaxPlayers == 20)
                        opts.MaxPlayers = 10;
                    if ((string)opts.CustomProps["fan_club"] == "true")
                        opts.CustomProps["fan_club"] = "false";
                }
                // Quest players without crossplay sit in PROTECTED rooms (ranked ones are tagged Quest), and the matchmaker filters on this tag
                if (Manager.GetIndex("Join Quest Rooms").enabled && opts.isPublic && opts.CustomProps != null && opts.CustomProps.ContainsKey("platform"))
                {
                    string tag = opts.CustomProps.ContainsKey("mmrTier") ? "Quest" : "PROTECTED";
                    opts.CustomProps["platform"] = tag;
                    if (opts.SearchFilter != null && opts.SearchFilter.ContainsKey("platform"))
                        opts.SearchFilter["platform"] = tag;
                }
                return true;
            }
        }
    }
}
