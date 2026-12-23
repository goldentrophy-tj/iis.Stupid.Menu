/*
 * ii's Stupid Menu  Patches/Safety/AntiCrash/GTSignalRelayOnEvent.cs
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

using ExitGames.Client.Photon;
using HarmonyLib;

namespace iiMenu.Patches.Safety.AntiCrash
{
    [HarmonyPatch(typeof(GTSignalRelay), "Photon.Realtime.IOnEventCallback.OnEvent", new System.Type[] { typeof(EventData) })]
    public class GTSignalRelayOnEvent
    {
        private const byte SignalEventCode = 186;
        private const double MaxSignalsPerSecond = 80d;
        private const byte SignalBudgetChannel = 2;

        public static bool Prefix(EventData eventData)
        {
            if (AntiCrashPatches.enabled && eventData.Code == SignalEventCode)
            {
                if (!(eventData.CustomData is object[] array) || array.Length == 0 || !(array[0] is int))
                    return false;

                if (!TrafficLimiter.Allow(SignalBudgetChannel, eventData.Sender, MaxSignalsPerSecond, MaxSignalsPerSecond))
                    return false;
            }
            return true;
        }
    }
}
