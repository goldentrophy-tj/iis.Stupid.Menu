/*
 * ii's Stupid Menu  Patches/Netcode/RigSerialization.cs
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
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Networking;
using System;
using System.Collections.Generic;

namespace iiMenu.Patches.Netcode
{
    [HarmonyPatch(typeof(VRRig), nameof(VRRig.SerializeReadShared))]
    public class RigSerialization
    {
        public static bool stopSerialization;
        public static float? delay;

        public static readonly HashSet<VRRig> skippedRigs = new HashSet<VRRig>();

        public static event Action<VRRig> OnPlayerSerialize;
        public static bool Prefix(VRRig __instance, InputStruct data)
        {
            if (stopSerialization)
                return false;

            if (skippedRigs.Contains(__instance))
                return false;

            if (delay != null)
            {
                Coroutines.instance.StartCoroutine(
                    Serialization.SerializationDelay(() =>
                    {
                        float oldDelay = delay.Value;
                        delay = null;
                        try
                        {
                            __instance.SerializeReadShared(data);
                        }
                        catch (Exception swallowed) { iiMenu.Core.Logs.Debug(swallowed); }
                        delay = oldDelay;
                    }, delay.Value)
                );

                return false;
            }

            return true;
        }

        public static void Postfix(VRRig __instance, InputStruct data) =>
            OnPlayerSerialize?.Invoke(__instance);
    }
}
