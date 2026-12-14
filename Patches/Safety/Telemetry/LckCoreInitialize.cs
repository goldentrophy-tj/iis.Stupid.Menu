/*
 * ii's Stupid Menu  Patches/Safety/Telemetry/LckCoreInitialize.cs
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
using Liv.Lck.Core;
using static iiMenu.Patches.PatchHandler;

namespace iiMenu.Patches.Safety.Telemetry
{
    /// <summary>
    /// LckCoreHandler initializes LIV's native core with a GameInfo struct built from the real machine
    /// (graphics API, platform, persistent data path). It runs from a RuntimeInitializeOnLoadMethod, not
    /// a managed API call, so the send cannot be blocked the normal way. Spoof the identifying fields
    /// here instead. Focus-time and other telemetry events are handled separately.
    /// </summary>
    [PatchOnAwake]
    [HarmonyPatch(typeof(LckCore), nameof(LckCore.Initialize))]
    public class LckCoreInitialize
    {
        private static bool Prefix(ref GameInfo gameInfo)
        {
            if (DeviceSpoof.disabled)
                return true;

            gameInfo.PersistentDataPath = DeviceSpoof.PersistentDataPath;
            gameInfo.GraphicsAPI = "Direct3D11";
            return true;
        }
    }
}