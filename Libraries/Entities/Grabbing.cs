/*
 * ii's Stupid Menu  Libraries/Entities/Grabbing.cs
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

using GorillaLocomotion;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using iiMenu.Modules.Categories;
using iiMenu.Modules.Classes;
using iiMenu.Patches.Locomotion;
using UnityEngine;
using WebSocketSharp;
using static iiMenu.Extensions.Players;
using static iiMenu.Modules.Classes.GunLibrary;

namespace iiMenu.Libraries.Entities
{
    /// <summary>
    /// Forcibly grabbing other players' hands (and the mods that fling, bring or crash them once grabbed).
    /// </summary>
    public static class Grabbing
    {
        public static float grabDelay = 0;

        public static bool GrabStatus
        {
            get => HandLink.enabled;
            set
            {
                HandLink.enabled = value;

                if (!value && !References.LocalRig.enabled)
                    References.LocalRig.enabled = true;
            }
        }

        public static void GiveFlyOnGrab()
        {
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!rig.isLocal)
                {
                    if (rig.leftHandLink.grabbedPlayer == iiMenu.Core.Networking.LocalPlayer || rig.rightHandLink.grabbedPlayer == iiMenu.Core.Networking.LocalPlayer)
                    {
                        bool grabbedOnLeft = References.LocalRig.leftHandLink.grabbedPlayer == rig.GetPlayer();
                        if (grabbedOnLeft ? rig.leftIndex.calcT > 0 : rig.rightIndex.calcT > 0)
                        {
                            References.Player.transform.position += rig.headMesh.transform.forward * (Time.deltaTime * Movement.FlySpeed);
                            References.Rigidbody.linearVelocity = Vector3.zero;
                        }
                    }
                }
            }
        }

        public static void ForceGrab(Vector3 targetTransform)
        {
            foreach (VRRig rig in Players.ActiveRigs)
                ForceGrab(rig, targetTransform);
        }

        public static bool ForceGrab(VRRig rig, Vector3 targetTransform, bool returnOnGrab = false, bool enableRigOnceDone = false)
        {
            if (rig == null || rig.IsLocal()) return false;

            bool isLeftHand = rig.IsLeftHandGrabbable();
            bool isRightHand = rig.IsRightHandGrabbable();

            if (!isLeftHand && !isRightHand)
            {
                References.LocalRig.enabled = true;
                return false;
            }

            References.LocalRig.enabled = false;
            References.LocalRig.justTeleportedSendsRemaining = 3;
            References.LocalRig.transform.position = rig.syncPos;

            var localLink = isLeftHand ? References.LocalRig.leftHandLink : References.LocalRig.rightHandLink;
            var remoteLink = isLeftHand ? rig.leftHandLink : rig.rightHandLink;

            if (remoteLink.grabbedPlayer != iiMenu.Core.Networking.LocalPlayer)
            {
                if (grabDelay == 0)
                    grabDelay = remoteLink.rejectGrabsUntilTimestamp > Time.time ? remoteLink.rejectGrabsUntilTimestamp : Time.time + 1f;

                if (Time.time > grabDelay)
                {
                    localLink.TentacleTryCreateLink(remoteLink);
                    References.LocalRig.transform.position = targetTransform;
                    References.LocalRig.justTeleportedSendsRemaining = 3;

                    Notifications.SendFormat("purple", "MENU", "Tried to grab " + rig.GetPlayer().NickName + ".");
                    grabDelay = remoteLink.rejectGrabsUntilTimestamp > Time.time ? remoteLink.rejectGrabsUntilTimestamp : Time.time + 1f;
                }
            }
            else if (returnOnGrab)
            {
                if (enableRigOnceDone && !References.LocalRig.enabled)
                    References.LocalRig.enabled = true;
                return true;
            }

            return false;
        }

        public static void FlingOnGrab()
        {
            VRRig localRig = References.LocalRig;
            if (localRig == null || !localRig.IsBeingHeld())
                return;

            VRRig rig = localRig.leftHandLink?.grabbedPlayer?.VRRig() ?? localRig.rightHandLink?.grabbedPlayer?.VRRig();
            NetPlayer target = rig?.GetPlayer();
            if (rig == null || target == null || rig.netView == null)
                return;

            rig.GetNetView().SendRPC("DroppedByPlayer", target, rig.transform.up * 3f);
        }

        public static void ForceGrabGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    ForceGrab(lockTarget, References.LocalRig.transform.position);

                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                        gunLocked = false;
                    References.LocalRig.enabled = true;
                }
            });
        }

        public static void GrabFlingGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (!lockTarget.IsBeingHeld())
                    {
                        if (!lockTarget.IsNear())
                        {
                            References.LocalRig.enabled = false;
                            References.LocalRig.justTeleportedSendsRemaining = 3;
                            References.LocalRig.transform.position = lockTarget.transform.position;
                        }
                        else if (!References.LocalRig.enabled)
                            References.LocalRig.enabled = true;
                        References.LocalRig.rightHandLink.TentacleTryCreateLink(lockTarget.rightHandLink);
                    }
                    else if (lockTarget.IsBeingHeld(References.LocalRig))
                    {
                        if (lockTarget.rightHandLink.grabbedPlayer == References.LocalRig.GetPlayer())
                        {
                            Vector3 velocity = lockTarget.transform.up * 3f;
                            lockTarget.GetNetView().SendRPC("DroppedByPlayer", lockTarget.GetPlayer(), velocity);
                        }
                    }
                }

                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                        gunLocked = false;
                    References.LocalRig.enabled = true;
                }
            });
        }

        public static void GrabFlingAll()
        {
            if (!References.LocalRig.IsBeingHeld())
            {
                VRRig target = GetTargetPlayer();
                if (target == null || !target.Active())
                    return;

                if (!target.IsNear())
                {
                    References.LocalRig.enabled = false;
                    References.LocalRig.justTeleportedSendsRemaining = 3;
                    References.LocalRig.transform.position = target.transform.position;
                    References.LocalRig.rightHandLink.TentacleTryCreateLink(target.rightHandLink);
                }
            }
            else
            {
                FlingOnGrab();
                if (!References.LocalRig.enabled)
                    References.LocalRig.enabled = true;
            }
        }

        private const float TornadoSpinSpeed = 720f;
        private const float TornadoGrabDelaySeconds = 0.25f;

        private static float tornadoSpinAngle;
        private static float tornadoOriginalYaw;
        private static float tornadoGrabDelay;

        public static void EnableGrabTornado()
        {
            GrabStatus = true;

            tornadoOriginalYaw = References.Player != null ? References.Player.transform.eulerAngles.y : 0f;
            tornadoSpinAngle = tornadoOriginalYaw;
            tornadoGrabDelay = 0f;
        }

        public static void DisableGrabTornado()
        {
            GrabStatus = false;

            if (References.LocalRig != null)
            {
                FlingTornadoVictim(References.LocalRig.leftHandLink);
                FlingTornadoVictim(References.LocalRig.rightHandLink);

                References.LocalRig.leftHandLink?.BreakLink();
                References.LocalRig.rightHandLink?.BreakLink();
                References.LocalRig.enabled = true;
            }

            if (References.Player != null)
                GTPlayerTransform.ApplyRotationOverride(Quaternion.Euler(0f, tornadoOriginalYaw, 0f), Time.frameCount);
        }

        private static void FlingTornadoVictim(TakeMyHand_HandLink link)
        {
            NetPlayer target = link?.grabbedPlayer;
            if (target == null)
                return;

            VRRig rig = target.VRRig();
            if (rig == null || rig.GetNetView() == null)
                return;

            rig.GetNetView().SendRPC("DroppedByPlayer", target, rig.transform.up * 3f);
        }

        public static void GrabTornado()
        {
            if (References.LocalRig == null || References.Player == null)
                return;

            tornadoSpinAngle = Mathf.Repeat(tornadoSpinAngle + TornadoSpinSpeed * Time.deltaTime, 360f);

            if (Time.time >= tornadoGrabDelay)
            {
                if (TryGrabTornadoHand(true, null, out VRRig leftRig))
                    tornadoGrabDelay = Time.time + TornadoGrabDelaySeconds;

                if (TryGrabTornadoHand(false, leftRig, out _))
                    tornadoGrabDelay = Time.time + TornadoGrabDelaySeconds;
            }

            PoseTornadoRig();
            GTPlayerTransform.ApplyRotationOverride(Quaternion.Euler(0f, tornadoSpinAngle, 0f), Time.frameCount);
        }

        private static void PoseTornadoRig()
        {
            VRRig rig = References.LocalRig;
            Vector3 center = References.BodyCollider.transform.position + Vector3.up * 0.15f;
            Quaternion spin = Quaternion.Euler(0f, tornadoSpinAngle, 0f);

            rig.enabled = false;
            rig.transform.position = center;
            rig.transform.rotation = spin;

            rig.head.rigTarget.transform.rotation = spin;

            rig.leftHand.rigTarget.transform.position = center + spin * new Vector3(-0.45f, 1.55f, 0.15f);
            rig.rightHand.rigTarget.transform.position = center + spin * new Vector3(0.45f, 1.55f, 0.15f);

            rig.leftHand.rigTarget.transform.rotation = spin;
            rig.rightHand.rigTarget.transform.rotation = spin;

            iiMenu.Modules.Categories.Rig.FixRigHandRotation();
        }

        private static bool TryGrabTornadoHand(bool left, VRRig exclude, out VRRig grabbedRig)
        {
            grabbedRig = null;

            if (References.LocalRig == null)
                return false;

            TakeMyHand_HandLink localLink = left ? References.LocalRig.leftHandLink : References.LocalRig.rightHandLink;
            if (localLink == null || localLink.grabbedPlayer != null)
                return false;

            VRRig target = null;
            TakeMyHand_HandLink remoteLink = null;
            Vector3 origin = References.LocalRig.transform.position;
            float bestDistance = float.MaxValue;

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig == null || rig.IsLocal() || rig == exclude || !rig.isActiveAndEnabled)
                    continue;
                if (IsGrabbedByLocal(rig))
                    continue;

                TakeMyHand_HandLink candidate = left ? rig.leftHandLink : rig.rightHandLink;
                if (candidate == null || !candidate.CanBeGrabbed())
                    continue;

                float distance = (rig.transform.position - origin).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    target = rig;
                    remoteLink = candidate;
                }
            }

            if (target == null || remoteLink == null || Time.time < remoteLink.rejectGrabsUntilTimestamp)
                return false;

            Vector3 savedPosition = References.LocalRig.transform.position;
            Quaternion savedRotation = References.LocalRig.transform.rotation;
            bool wasEnabled = References.LocalRig.enabled;

            References.LocalRig.enabled = false;
            References.LocalRig.justTeleportedSendsRemaining = 3;
            References.LocalRig.transform.position = target.syncPos;

            localLink.TentacleTryCreateLink(remoteLink);

            References.LocalRig.transform.position = savedPosition;
            References.LocalRig.transform.rotation = savedRotation;
            References.LocalRig.justTeleportedSendsRemaining = 3;
            References.LocalRig.enabled = wasEnabled;

            grabbedRig = target;
            return true;
        }

        private static bool IsGrabbedByLocal(VRRig rig)
        {
            NetPlayer localPlayer = iiMenu.Core.Networking.LocalPlayer;
            return (rig.leftHandLink != null && rig.leftHandLink.grabbedPlayer == localPlayer) ||
                (rig.rightHandLink != null && rig.rightHandLink.grabbedPlayer == localPlayer);
        }

        public static void BringPlayerGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                ForceGrab(lockTarget, References.LocalRig.transform.position - References.LocalRig.transform.forward * 10f);
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void BringAllPlayers() =>
            ForceGrab(References.LocalRig.transform.position - References.LocalRig.transform.forward * 10f);

        public static void PushPlayerGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    ForceGrab(lockTarget, References.LocalRig.transform.position = lockTarget.transform.position - lockTarget.transform.forward * 10f);

                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                        gunLocked = false;
                    References.LocalRig.enabled = true;
                }
            });
        }

        public static void PushAllPlayers()
        {
            foreach (VRRig rig in Players.ActiveRigs)
                ForceGrab(rig, rig.transform.position - rig.transform.forward * 10f);
        }

        public static void GrabCrashGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;
                float value = float.MaxValue / 4f;
                if (gunLocked && lockTarget != null)
                    ForceGrab(lockTarget, new Vector3(value, -value, value));

                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                        gunLocked = false;
                    References.LocalRig.enabled = true;
                }
            });
        }

        public static void GrabCrashAll()
        {
            float value = float.MaxValue / 4f;
            ForceGrab(new Vector3(value, -value, value));
        }
    }
}
