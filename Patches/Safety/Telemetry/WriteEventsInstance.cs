/*
 * ii's Stupid Menu  Patches/Safety/Telemetry/WriteEventsInstance.cs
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
using PlayFab.EventsModels;
using System;
using System.Collections.Generic;
using static iiMenu.Patches.PatchHandler;

namespace iiMenu.Patches.Safety.Telemetry
{
    /// <summary>
    /// The static PlayFabEventsAPI calls are covered elsewhere. The session/focus tracker talks to the
    /// instance API instead, so its client_session_start payload (device model, OS, device type) would
    /// otherwise go out as-is. Rewrite those fields in place, and block outright when device info is off.
    /// </summary>
    [PatchOnAwake]
    [HarmonyPatch(typeof(PlayFab.PlayFabEventsInstanceAPI), nameof(PlayFab.PlayFabEventsInstanceAPI.WriteEvents))]
    public class WriteEventsInstance
    {
        private static bool Prefix(WriteEventsRequest request)
        {
            if (DeviceSpoof.disabled)
                return false;

            Spoof(request);
            return true;
        }

        internal static void Spoof(WriteEventsRequest request)
        {
            List<EventContents> events = request?.Events;
            if (events == null)
                return;

            foreach (EventContents ev in events)
                if (ev?.Payload is Dictionary<string, object> payload)
                    DeviceSpoof.ApplySessionPayload(payload);
        }
    }

    [PatchOnAwake]
    [HarmonyPatch(typeof(PlayFab.PlayFabEventsInstanceAPI), nameof(PlayFab.PlayFabEventsInstanceAPI.WriteTelemetryEvents))]
    public class WriteTelemetryEventsInstance
    {
        private static bool Prefix(WriteEventsRequest request)
        {
            if (DeviceSpoof.disabled)
                return false;

            WriteEventsInstance.Spoof(request);
            return true;
        }
    }
}