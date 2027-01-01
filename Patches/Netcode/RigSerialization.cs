/*
 * ii's Stupid Menu  Patches/Netcode/RigSerialization.cs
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

using HarmonyLib;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Networking;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Patches.Netcode
{
    [HarmonyPatch(typeof(VRRig), nameof(VRRig.SerializeReadShared))]
    public class RigSerialization
    {
        public static bool stopSerialization;
        public static bool antiBodyTracking;
        public static float? delay;

        public static readonly HashSet<VRRig> skippedRigs = new HashSet<VRRig>();

        public static event Action<VRRig> OnPlayerSerialize;
        public static bool Prefix(VRRig __instance, ref InputStruct data)
        {
            if (stopSerialization)
                return false;

            if (skippedRigs.Contains(__instance))
                return false;

            if (delay != null)
            {
                InputStruct delayed = data;
                Modules.Classes.LagGhost.Receive(__instance, data);

                Coroutines.instance.StartCoroutine(
                    Serialization.SerializationDelay(() =>
                    {
                        float oldDelay = delay.Value;
                        delay = null;
                        try
                        {
                            __instance.SerializeReadShared(delayed);
                        }
                        catch (Exception swallowed) { iiMenu.Core.Logs.Debug(swallowed); }
                        delay = oldDelay;
                    }, delay.Value)
                );

                return false;
            }

            return true;
        }

        // Runs after the game has read the update, so it does not matter how the update was packed
        private static void StraightenBody(VRRig rig)
        {
            Vector3 position = rig.syncPos, left = rig.leftHand.syncPos, right = rig.rightHand.syncPos;
            Straighten(rig, ref position, ref rig.syncRotation, ref rig.head.syncRotation,
                ref left, ref rig.leftHand.syncRotation, ref right, ref rig.rightHand.syncRotation);

            rig.syncPos = position;
            rig.leftHand.syncPos = left;
            rig.rightHand.syncPos = right;

            GorillaIK ik = rig.myIk != null ? rig.myIk : rig.GetComponent<GorillaIK>();
            if (ik != null)
                ik.targetBodyRot = ik.bodyInitialRot;
        }

        // Head and hands are relative to the body, so they are moved back to where they were in the world
        public static void Straighten(VRRig rig, ref Vector3 position, ref Quaternion body, ref Quaternion head,
            ref Vector3 leftPosition, ref Quaternion leftRotation, ref Vector3 rightPosition, ref Quaternion rightRotation)
        {
            Quaternion worldHead = body * head;
            Quaternion straight = Quaternion.Euler(0f, worldHead.eulerAngles.y, 0f);
            Vector3 straightPosition = position + (straight * rig.headBodyOffset - body * rig.headBodyOffset) * rig.scaleFactor;

            Quaternion turn = Quaternion.Inverse(straight) * body;
            Vector3 shift = Quaternion.Inverse(straight) * (position - straightPosition) / Mathf.Max(0.01f, rig.scaleFactor);

            leftPosition = turn * leftPosition + shift;
            leftRotation = turn * leftRotation;
            rightPosition = turn * rightPosition + shift;
            rightRotation = turn * rightRotation;
            head = Quaternion.Inverse(straight) * worldHead;
            body = straight;
            position = straightPosition;
        }

        public static void Postfix(VRRig __instance, bool __runOriginal)
        {
            if (antiBodyTracking && __runOriginal)
                StraightenBody(__instance);

            OnPlayerSerialize?.Invoke(__instance);
        }
    }
}
