/*
 * ii's Stupid Menu  Patches/Safety/Telemetry/AttributeInstallInstance.cs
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
using PlayFab;
using PlayFab.ClientModels;
using static iiMenu.Patches.PatchHandler;

namespace iiMenu.Patches.Safety.Telemetry
{
    /// <summary>
    /// The instance form of AttributeInstall is what PlayFabDeviceUtil calls when it has settings
    /// without the static API. Spoof the advertising ID here too, and block when device info is off.
    /// </summary>
    [PatchOnAwake]
    [HarmonyPatch(typeof(PlayFabClientInstanceAPI), nameof(PlayFabClientInstanceAPI.AttributeInstall))]
    public class AttributeInstallInstance
    {
        private static bool Prefix(AttributeInstallRequest request)
        {
            if (DeviceSpoof.disabled)
                return false;

            DeviceSpoof.ApplyAdId(request);
            return true;
        }
    }
}