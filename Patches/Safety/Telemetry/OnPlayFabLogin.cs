/*
 * ii's Stupid Menu  Patches/Safety/Telemetry/OnPlayFabLogin.cs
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
using PlayFab.Internal;
using static iiMenu.Patches.PatchHandler;

namespace iiMenu.Patches.Safety.Telemetry
{
    /// <summary>
    /// OnPlayFabLogin decides whether to call AttributeInstall based on the advertising ID settings.
    /// This game never populates them, so AttributeInstall would never fire and the ad ID would never
    /// be sent. Fill them with the spoofed ID so the normal login flow sends a consistent fake ad ID.
    /// </summary>
    [PatchOnAwake]
    [HarmonyPatch(typeof(PlayFabDeviceUtil), nameof(PlayFabDeviceUtil.OnPlayFabLogin))]
    public class OnPlayFabLogin
    {
        private static void Prefix(PlayFabApiSettings settings)
        {
            if (DeviceSpoof.disabled || settings == null)
                return;

            settings.AdvertisingIdType = PlayFabSettings.AD_TYPE_ANDROID_ID;
            settings.AdvertisingIdValue = DeviceSpoof.AdId;
        }
    }
}