/*
 * ii's Stupid Menu  Patches/Locomotion/HandLinkRelease.cs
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
using iiMenu.Core;
using iiMenu.Extensions;
using UnityEngine;

namespace iiMenu.Patches.Locomotion
{
    [HarmonyPatch(typeof(TakeMyHand_HandLink), nameof(TakeMyHand_HandLink.OnRelease))]
    public class HandLinkRelease
    {
        public static bool enabled;

        public static bool Prefix(TakeMyHand_HandLink __instance, ref bool __result, DropZone zoneReleased, GameObject releasingHand)
        {
            if (enabled)
            {
                if (!__instance.myRig.isOfflineVRRig)
                {
                    bool grounded = false;

                    TakeMyHand_HandLink handLink = releasingHand == ManagerRegistry.EquipmentInteractor.leftHand ? References.LocalRig.leftHandLink : References.LocalRig.rightHandLink;

                    HandLinkAuthorityStatus selfHandLinkAuthority = References.Player.TakeMyHand_GetSelfHandLinkAuthority();
                    HandLinkAuthorityStatus selfChainAuthority = handLink.GetChainAuthority(out _);

                    if (selfHandLinkAuthority.type >= HandLinkAuthorityType.ButtGrounded && selfChainAuthority.type < selfHandLinkAuthority.type)
                        grounded = true;
                    else if (handLink.myOtherHandLink.grabbedLink != null)
                    {
                        HandLinkAuthorityStatus otherChainAuthority = handLink.myOtherHandLink.GetChainAuthority(out _);
                        if (otherChainAuthority.type >= HandLinkAuthorityType.ButtGrounded && selfChainAuthority.type < otherChainAuthority.type)
                            grounded = true;
                    }

                    if (grounded)
                    {
                        Vector3 averageVelocity = (handLink.isLeftHand ? References.Player.LeftHand.velocityTracker : References.Player.RightHand.velocityTracker).GetAverageVelocity(true).normalized * 20f;
                        __instance.myRig.GetNetView().SendRPC("DroppedByPlayer", __instance.myRig.GetPlayer(), averageVelocity);
                        __instance.myRig.ApplyLocalTrajectoryOverride(averageVelocity);
                    }

                    handLink.BreakLink();
                    __result = true;
                }
                return false;
            }

            return true;
        }
    }
}
