/*
 * ii's Stupid Menu  Patches/Safety/Web/Patch_WebClient_UploadString_Uri.cs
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
using System;
using System.Net;

namespace iiMenu.Patches.Safety.Web
{
    [PatchHandler.SecurityPatch]
    [HarmonyPatch(typeof(WebClient), nameof(WebClient.UploadString), new[] { typeof(Uri), typeof(string) })]
    internal class Patch_WebClient_UploadString_Uri
    {
        static bool Prefix(Uri address, ref string __result)
        {
            if (address != null && URLBlocker.IsBanned(address.ToString(), out var reason))
            {
                URLBlocker.Notify(address.ToString(), reason);
                __result = string.Empty;
                return false;
            }
            return true;
        }
    }
}
