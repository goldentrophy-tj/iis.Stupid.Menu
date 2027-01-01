/*
 * ii's Stupid Menu  Patches/Safety/AntiBan/AutoBanPlayfabFunction.cs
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

using GorillaNetworking;
using HarmonyLib;
using iiMenu.Libraries.Networking;
using PlayFab;
using PlayFab.CloudScriptModels;
using System;

namespace iiMenu.Patches.Safety.AntiBan
{
    [HarmonyPatch(typeof(GorillaServer), nameof(GorillaServer.CheckForBadName))]
    public class AutoBanPlayfabFunction
    {
        public static bool Prefix(CheckForBadNameRequest request, Action<ExecuteFunctionResult> successCallback, Action<PlayFabError> errorCallback)
        {
            // Without a PlayFab login the game never answers this, which leaves the computer loading forever
            if (BanPatches.enabled || CustomServers.Enabled)
            {
                successCallback?.Invoke(new ExecuteFunctionResult { FunctionResult = new PlayFab.Json.JsonObject { { "result", 0 } } });
                return false;
            }

            return true;
        }
    }
}
