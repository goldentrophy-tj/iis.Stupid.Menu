/*
 * ii's Stupid Menu  Patches/Locomotion/HandLinkScale.cs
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

using GorillaExtensions;
using HarmonyLib;
using iiMenu.Core;
using UnityEngine;

namespace iiMenu.Patches.Locomotion
{
    public class HandLinkScale
    {
        public static bool enabled;

        [HarmonyPatch(typeof(InteractionPoint), nameof(InteractionPoint.OverlapCheck))]
        public class GrabRadius
        {
            private static void Postfix(InteractionPoint __instance, Vector3 point, ref bool __result)
            {
                if (!enabled || __result || !(__instance.Holdable is TakeMyHand_HandLink link))
                    return;

                float scale = References.LocalRig.scaleFactor;
                if (link.myRig.scaleFactor >= scale)
                    return;

                float radius = __instance.interactionRadius > 0f ? __instance.interactionRadius : 0.1f;
                __result = (__instance.transform.position - point).IsShorterThan(radius * scale * Vector3.one);
            }
        }

        [HarmonyPatch(typeof(TakeMyHand_HandLink), nameof(TakeMyHand_HandLink.IsLocalGrabInRange))]
        public class GrabRange
        {
            private static void Prefix(TakeMyHand_HandLink __instance, ref Vector3 handLocalPos)
            {
                if (enabled)
                    handLocalPos *= __instance.myRig.scaleFactor;
            }
        }

        // Other players place your hand without your size and reject the grab when it looks too far away, so a new link sends where the hand really is
        [HarmonyPatch(typeof(VRRig), nameof(VRRig.SerializeWriteShared))]
        public class SentHand
        {
            private static readonly NetPlayer[] linkedPlayers = new NetPlayer[2];
            private static readonly float[] linkedTimes = new float[2];

            private static void Postfix(VRRig __instance, ref InputStruct __result)
            {
                if (!enabled || !__instance.isLocal)
                    return;

                if (IsNewLink(__instance.leftHandLink, 0))
                    __result.leftHandLong = PackHand(__instance, __instance.leftHandLink, __instance.leftHand);
                if (IsNewLink(__instance.rightHandLink, 1))
                    __result.rightHandLong = PackHand(__instance, __instance.rightHandLink, __instance.rightHand);
            }

            private static bool IsNewLink(TakeMyHand_HandLink link, int hand)
            {
                if (linkedPlayers[hand] != link.grabbedPlayer)
                {
                    linkedPlayers[hand] = link.grabbedPlayer;
                    linkedTimes[hand] = Time.time;
                }

                if (link.grabbedPlayer == null || link.grabbedLink == null || Mathf.Abs(link.myRig.scaleFactor - 1f) < 0.01f)
                    return false;

                return Time.time - linkedTimes[hand] < 1f || link.grabbedLink.grabbedPlayer?.IsLocal != true;
            }

            private static long PackHand(VRRig rig, TakeMyHand_HandLink link, VRMap hand) =>
                BitPackUtils.PackHandPosRotForNetwork(
                    Quaternion.Inverse(rig.transform.rotation) * (link.transform.position - rig.transform.position),
                    hand.rigTarget.localRotation);
        }
    }
}
