/*
 * ii's Stupid Menu  Modules/Categories/Rig.cs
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
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Interface;
using iiMenu.Modules.Classes;
using iiMenu.Patches.Netcode;
using iiMenu.Patches.Rigs;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using Valve.VR;
using WebSocketSharp;
using static iiMenu.Core.Security;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Extensions.Players;
using static iiMenu.Extensions.Random;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Libraries.Networking.LocalPlayer;
using static iiMenu.Libraries.Networking.Serialization;
using static iiMenu.Modules.Classes.GunLibrary;
using Audio = iiMenu.Modules.Categories.Sound.Audio;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Categories
{
    public static class Rig
    {
        public static bool wasDisabledAlready;
        public static bool invisMonke;
        public static bool lastHit;
        public static bool lastHit2;
        private static bool ghostMonke;
        public static int weepingAngelMode;
        public static readonly string[] WeepingAngelModeNames = { "Specific Player", "Anyone" };
        public static void ApplyWeepingAngelMode(int index)
        {
            weepingAngelMode = index;
            weepingAngelPlayer = null;
        }
        private static NetPlayer weepingAngelPlayer;
        private static bool weepingAngelFrozen;
        public static Vector3? startPosition;
        public static float? rigLockHeightY;
        public static Vector3 stillBeybladeStartPos = Vector3.zero;
        public static int SpinBotSpeed = 180;
        public static readonly Dictionary<VRRig, Vector3> followPositions = new Dictionary<VRRig, Vector3>();
        public static void ResetRig()
        {
            References.LocalRig.enabled = true;
            References.LocalRig.transform.localRotation = Quaternion.identity;
            References.HeadCollider.transform.localRotation = Quaternion.identity;
        }
        public static void BecomePlayerGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                References.LocalRig.enabled = false;
                References.LocalRig.transform.position = lockTarget.transform.position;
                References.LocalRig.transform.rotation = lockTarget.transform.rotation;

                References.LocalRig.head.rigTarget.position = lockTarget.head.rigTarget.position;
                References.LocalRig.head.rigTarget.rotation = lockTarget.head.rigTarget.rotation;
                References.LocalRig.leftHand.rigTarget.position = lockTarget.leftHand.rigTarget.position;
                References.LocalRig.leftHand.rigTarget.rotation = lockTarget.leftHand.rigTarget.rotation;
                References.LocalRig.rightHand.rigTarget.position = lockTarget.rightHand.rigTarget.position;
                References.LocalRig.rightHand.rigTarget.rotation = lockTarget.rightHand.rigTarget.rotation;

                References.LocalRig.bodyTransform.rotation = lockTarget.bodyTransform.rotation;
                References.LocalRig.headMesh.transform.rotation = lockTarget.headMesh.transform.rotation;
            }, new GunLibrary.GunSettings { locks = true, onIdle = () => { if (gunLocked) { gunLocked = false; References.LocalRig.enabled = true; } } });
        }
        public static void Invisible()
        {
            bool hit = rightSecondary;
            if (Manager.GetIndex("Non-Togglable Invisible").enabled)
                invisMonke = hit;
            if (invisMonke)
            {
                References.LocalRig.justTeleportedSendsRemaining = 3;
                References.LocalRig.enabled = false;
                References.LocalRig.transform.position = References.BodyCollider.transform.position - Vector3.up * 99999f;
            }
            if (hit && !lastHit2)
            {
                References.LocalRig.justTeleportedSendsRemaining = 3;
                invisMonke = !invisMonke;
                if (invisMonke)
                    wasDisabledAlready = References.LocalRig.enabled;
                else
                    References.LocalRig.enabled = wasDisabledAlready;
            }
            lastHit2 = hit;
        }
        public static void Ghost()
        {
            bool hit = rightPrimary;
            if (Manager.GetIndex("Non-Togglable Ghost").enabled)
                ghostMonke = hit;

            References.LocalRig.enabled = !ghostMonke;
            if (hit && !lastHit)
                ghostMonke = !ghostMonke;

            lastHit = hit;
        }
        public static void EnableRig()
        {
            References.LocalRig.enabled = true;
            ghostException = false;
        }

        #region Rig Movement Modes

        private static bool greyScreenFlipped;

        /// <summary>
        /// Makes your head flick backwards when you click your right joystick.
        /// </summary>
        public static void FakeGreyScreen()
        {
            References.LocalRig.head.trackingRotationOffset.y = greyScreenFlipped ? 180f : 0f;

            if (rightSecondary && !greyScreenLast)
                greyScreenFlipped = !greyScreenFlipped;
            greyScreenLast = rightSecondary;
        }

        private static bool greyScreenLast;

        #endregion
        public static void WeepingAngel()
        {
            if (weepingAngelMode == 0)
            {
                GunLibrary.Aim(GunData =>
                {
                    if (GetGunInput(true))
                    {
                        VRRig gunTarget = GunData.Ray.collider?.GetComponentInParent<VRRig>();
                        NetPlayer gunPlayer = gunTarget && !gunTarget.IsLocal() ? GetPlayerFromVRRig(gunTarget) : null;
                        if (gunPlayer != null && gunPlayer != weepingAngelPlayer)
                        {
                            weepingAngelPlayer = gunPlayer;
                            Notifications.SendFormat("green", "WEEPING ANGEL", $"Only {gunPlayer.NickName} can freeze you now.");
                        }
                    }
                });
            }

            VRRig target = weepingAngelPlayer == null ? null : GetVRRigFromPlayer(weepingAngelPlayer);
            if (weepingAngelMode == 0 && target == null)
                weepingAngelPlayer = null;

            bool observed = weepingAngelMode == 0
                ? target != null && IsWatching(target)
                : Players.ActiveRigs.Any(rig => !rig.IsLocal() && IsWatching(rig));

            VRRig prey = !observed && Manager.GetIndex("Weeping Angel Chase").enabled
                ? (weepingAngelMode == 0 ? target : References.LocalRig.GetClosest())
                : null;

            bool detached = observed || prey != null;
            if (detached != weepingAngelFrozen)
            {
                weepingAngelFrozen = detached;
                References.LocalRig.enabled = !detached;
            }

            if (prey != null) ChaseWeepingAngelPrey(prey);
        }
        public static void DisableWeepingAngel()
        {
            if (weepingAngelFrozen) EnableRig();
            weepingAngelFrozen = false;
            weepingAngelPlayer = null;
        }
        public static void RigGun()
        {
            GunLibrary.Aim(GunData =>
            {
                GameObject NewPointer = GunData.NewPointer;

                if (GetGunInput(true))
                {
                    References.LocalRig.enabled = false;
                    References.LocalRig.transform.position = NewPointer.transform.position + new Vector3(0, 1, 0);
                }
                else
                    References.LocalRig.enabled = true;
            }, new GunLibrary.GunSettings { onRelease = () => References.LocalRig.enabled = true });
        }
        public static void JerkOffAnimation()
        {
            Transform hand = References.Player.rightHand.controllerTransform;
            Transform body = References.BodyCollider.transform;

            float bob = Mathf.Sin(Time.time * 6f) * 0.1f;
            hand.position = body.position + Vector3.down * 0.2f + body.rotation * new Vector3(0f, 0f, bob + 0.1f);
            hand.rotation = Quaternion.Euler(0f, 10f, 0f) * body.rotation;

            References.InputPoller.rightControllerGripFloat = 1f;
            References.InputPoller.rightControllerIndexFloat = 1f;
            References.InputPoller.rightControllerPrimaryButton = true;
        }
        public static void GrabRig()
        {
            if (rightGrab)
            {
                References.LocalRig.enabled = false;

                References.LocalRig.transform.position = References.RightHand.position;
                References.LocalRig.transform.rotation = References.RightHand.rotation;
            }
            else
            {
                References.LocalRig.enabled = true;
            }
        }
        private static GameObject physicsRigObject;
        private static Vector3 physicsRigOffset;

        public static void RigPhysics()
        {
            if (rightTrigger > 0.5f)
            {
                if (physicsRigObject == null)
                {
                    // The ball starts at the body, not at the rig's origin (the feet): spawned half inside the floor it falls through it.
                    Vector3 bodyCenter = References.BodyCollider.transform.position;
                    physicsRigOffset = References.LocalRig.transform.position - bodyCenter;

                    physicsRigObject = new GameObject("iiMenu_RigPhysics");
                    physicsRigObject.layer = References.PhysicsLayer;
                    physicsRigObject.transform.position = bodyCenter;
                    physicsRigObject.transform.rotation = References.LocalRig.transform.rotation;

                    SphereCollider physicsCollider = physicsRigObject.AddComponent<SphereCollider>();
                    physicsCollider.radius = 0.25f;

                    Rigidbody physicsBody = physicsRigObject.AddComponent<Rigidbody>();
                    physicsBody.mass = 1f;
                    physicsBody.interpolation = RigidbodyInterpolation.Interpolate;
                    physicsBody.collisionDetectionMode = CollisionDetectionMode.Continuous;
                    physicsBody.linearVelocity = References.Rigidbody.linearVelocity;
                }

                References.LocalRig.enabled = false;
                References.LocalRig.transform.position = physicsRigObject.transform.position + physicsRigOffset;
                References.LocalRig.transform.rotation = physicsRigObject.transform.rotation;
            }
            else
                DisableRigPhysics();
        }

        public static void DisableRigPhysics()
        {
            if (physicsRigObject != null)
            {
                Object.Destroy(physicsRigObject);
                physicsRigObject = null;
            }

            References.LocalRig.enabled = true;
        }


        public static void EnableSpazRig()
        {
            ghostException = true;
            offsetLH = References.LocalRig.leftHand.trackingPositionOffset;
            offsetRH = References.LocalRig.rightHand.trackingPositionOffset;
            offsetH = References.LocalRig.head.trackingPositionOffset;
        }
        public static void SpazRig()
        {
            if (rightPrimary)
            {
                float spazAmount = 0.1f;
                ghostException = true;
                References.LocalRig.leftHand.trackingPositionOffset = offsetLH + RandomVector3(spazAmount);
                References.LocalRig.rightHand.trackingPositionOffset = offsetRH + RandomVector3(spazAmount);
                References.LocalRig.head.trackingPositionOffset = offsetH + RandomVector3(spazAmount);
            }
            else
            {
                ghostException = false;
                References.LocalRig.leftHand.trackingPositionOffset = offsetLH;
                References.LocalRig.rightHand.trackingPositionOffset = offsetRH;
                References.LocalRig.head.trackingPositionOffset = offsetH;
            }
        }
        public static void DisableSpazRig()
        {
            ghostException = false;
            References.LocalRig.leftHand.trackingPositionOffset = offsetLH;
            References.LocalRig.rightHand.trackingPositionOffset = offsetRH;
            References.LocalRig.head.trackingPositionOffset = offsetH;
        }
        public static void SpazHands()
        {
            if (rightPrimary)
            {
                References.LocalRig.enabled = false;

                References.LocalRig.transform.position = References.BodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
                References.LocalRig.transform.rotation = References.BodyCollider.transform.rotation;

                References.LocalRig.head.rigTarget.transform.rotation = References.HeadCollider.transform.rotation;

                References.LocalRig.leftHand.rigTarget.transform.rotation = RandomQuaternion();
                References.LocalRig.rightHand.rigTarget.transform.rotation = RandomQuaternion();

                References.LocalRig.leftHand.rigTarget.transform.position = References.LeftHand.position + References.LocalRig.leftHand.rigTarget.transform.forward * 3f;
                References.LocalRig.rightHand.rigTarget.transform.position = References.RightHand.position + References.LocalRig.rightHand.rigTarget.transform.forward * 3f;
            }
            else
                References.LocalRig.enabled = true;
        }
        public static void SpazRealHands()
        {
            if (rightPrimary)
            {
                References.Player.GetControllerTransform(true).rotation = RandomQuaternion();
                References.Player.GetControllerTransform(true).position = References.LeftHand.position + References.Player.GetControllerTransform(true).forward * 3f;

                References.Player.GetControllerTransform(false).rotation = RandomQuaternion();
                References.Player.GetControllerTransform(false).position = References.RightHand.position + References.Player.GetControllerTransform(false).forward * 3f;
            }
            else
                References.LocalRig.enabled = true;
        }
        public static void FreezeRigLimbs()
        {
            References.LocalRig.enabled = false;

            References.LocalRig.transform.position = References.BodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
            References.LocalRig.transform.rotation = References.BodyCollider.transform.rotation;
        }
        public static void FreezeRigBody()
        {
            References.LocalRig.enabled = false;

            var (_, leftRotation, _, _, _) = Controllers.GetTrueLeftHand();
            var (_, rightRotation, _, _, _) = Controllers.GetTrueRightHand();

            References.LocalRig.leftHand.rigTarget.transform.position = References.LeftHand.position;
            References.LocalRig.rightHand.rigTarget.transform.position = References.RightHand.position;

            References.LocalRig.leftHand.rigTarget.transform.rotation = leftRotation;
            References.LocalRig.rightHand.rigTarget.transform.rotation = rightRotation;

            FixRigHandRotation();

            References.LocalRig.head.rigTarget.transform.rotation = References.HeadCollider.transform.rotation;
        }
        public static void FreezeRig()
        {
            if (startPosition == null)
                startPosition = References.LocalRig.transform.position;

            References.LocalRig.enabled = true;
            References.LocalRig.PostTick();
            References.LocalRig.transform.position = startPosition.Value;
            References.LocalRig.enabled = false;
        }
        public static void ParalyzeRig()
        {
            References.LocalRig.enabled = false;
            References.LocalRig.transform.position = References.BodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
            References.LocalRig.transform.rotation = References.BodyCollider.transform.rotation;
            References.LocalRig.head.rigTarget.transform.rotation = References.HeadCollider.transform.rotation;

            References.LocalRig.leftHand.rigTarget.transform.position = References.BodyCollider.transform.position + References.BodyCollider.transform.right * -0.08f + References.BodyCollider.transform.up * 0.12f;
            References.LocalRig.rightHand.rigTarget.transform.position = References.BodyCollider.transform.position + References.BodyCollider.transform.right * 0.08f + References.BodyCollider.transform.up * 0.12f;

            References.LocalRig.leftHand.rigTarget.transform.rotation = References.BodyCollider.transform.rotation * Quaternion.Euler(0f, 180f, 180f);
            References.LocalRig.rightHand.rigTarget.transform.rotation = References.BodyCollider.transform.rotation * Quaternion.Euler(0f, 180f, 180f);
        }
        public static void RemoveLeftArmUpdate()
        {
            References.LocalRig.leftHand.rigTarget.transform.position = References.BodyCollider.transform.position + References.BodyCollider.transform.right * -0.08f + References.BodyCollider.transform.up * 0.12f;
            References.LocalRig.leftHand.rigTarget.transform.rotation = References.BodyCollider.transform.rotation * Quaternion.Euler(0f, 180f, 180f);
        }
        public static void RemoveRightArmUpdate()
        {
            References.LocalRig.rightHand.rigTarget.transform.position = References.BodyCollider.transform.position + References.BodyCollider.transform.right * 0.08f + References.BodyCollider.transform.up * 0.12f;
            References.LocalRig.rightHand.rigTarget.transform.rotation = References.BodyCollider.transform.rotation * Quaternion.Euler(0f, 180f, 180f);
        }
        public static void ChickenRig()
        {
            References.LocalRig.enabled = false;
            References.LocalRig.transform.position = References.BodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
            References.LocalRig.transform.rotation = References.BodyCollider.transform.rotation;
            References.LocalRig.head.rigTarget.transform.rotation = References.HeadCollider.transform.rotation;

            References.LocalRig.leftHand.rigTarget.transform.position = References.BodyCollider.transform.position + References.BodyCollider.transform.right * 0.2f + References.BodyCollider.transform.up * -0.2f;
            References.LocalRig.rightHand.rigTarget.transform.position = References.BodyCollider.transform.position + References.BodyCollider.transform.right * -0.2f + References.BodyCollider.transform.up * -0.2f;

            References.LocalRig.leftHand.rigTarget.transform.rotation = References.BodyCollider.transform.rotation;
            References.LocalRig.rightHand.rigTarget.transform.rotation = References.BodyCollider.transform.rotation;
        }
        private static readonly Quaternion HiddenHead = Quaternion.Euler(15f, -84f, 174f);
        public static void AmputateRig()
        {
            References.LocalRig.enabled = false;
            References.LocalRig.transform.position = References.BodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
            References.LocalRig.transform.rotation = References.BodyCollider.transform.rotation;
            References.LocalRig.head.rigTarget.transform.rotation = References.BodyCollider.transform.rotation * HiddenHead;

            References.LocalRig.leftHand.rigTarget.transform.position = References.BodyCollider.transform.position + References.BodyCollider.transform.right * -0.08f + References.BodyCollider.transform.up * 0.12f;
            References.LocalRig.rightHand.rigTarget.transform.position = References.BodyCollider.transform.position + References.BodyCollider.transform.right * 0.08f + References.BodyCollider.transform.up * 0.12f;

            References.LocalRig.leftHand.rigTarget.transform.rotation = References.BodyCollider.transform.rotation * Quaternion.Euler(0f, 180f, 180f);
            References.LocalRig.rightHand.rigTarget.transform.rotation = References.BodyCollider.transform.rotation * Quaternion.Euler(0f, 180f, 180f);
        }
        public static void DecapitateRigUpdate() =>
            References.LocalRig.head.rigTarget.transform.rotation = References.BodyCollider.transform.rotation * HiddenHead;
        public static void SetBodyPatch(bool enabled, Torso.PoseMode mode = Torso.PoseMode.Spin)
        {
            Torso.enabled = enabled;
            Torso.mode = mode;

            if (!enabled && recBodyRotary != null)
                Object.Destroy(recBodyRotary);
        }
        // Spin body mods turn the whole rig, so they also show the ghost rig, like Spin Bot does.
        public static void SetSpinBodyPatch(bool enabled, Torso.PoseMode mode = Torso.PoseMode.Spin)
        {
            SetBodyPatch(enabled, mode);
            ghostException = enabled;
        }

        public static void RecRoomBody()
        {
            SetBodyPatch(true, Torso.PoseMode.RecRoomRotary);

            if (recBodyRotary == null)
                recBodyRotary = new GameObject("ii_recBodyRotary");

            recBodyRotary.transform.rotation = Quaternion.Lerp(recBodyRotary.transform.rotation, Quaternion.Euler(0f, References.HeadCollider.transform.rotation.eulerAngles.y, 0f), Time.deltaTime * 6.5f);
        }
        private static float semiFullBodyYRotation;
        public static void SemiFullBody()
        {
            Transform head = References.HeadCollider.transform;

            if (SemiFullBodyHandsDown(head))
                semiFullBodyYRotation = Mathf.LerpAngle(semiFullBodyYRotation, SemiFullBodyTargetRotation(head), 0.8f);
            else
                semiFullBodyYRotation = head.eulerAngles.y;

            SetBodyPatch(true, Torso.PoseMode.RecRoomRotary);

            if (recBodyRotary == null)
                recBodyRotary = new GameObject("ii_recBodyRotary");

            recBodyRotary.transform.rotation = Quaternion.Euler(0f, semiFullBodyYRotation, 0f);
        }

        private static bool SemiFullBodyHandsDown(Transform head) =>
            References.LeftHand.position.y < head.position.y && References.RightHand.position.y < head.position.y;

        private static float SemiFullBodyTargetRotation(Transform head)
        {
            Vector3 headForward = head.forward;
            headForward.y = 0f;
            headForward.Normalize();

            Vector3 handCenter = (References.LeftHand.position + References.RightHand.position) / 2f;
            Vector3 handDirection = handCenter - head.position;
            handDirection.y = 0f;
            handDirection.Normalize();

            Vector3 torsoDirection = Vector3.Lerp(headForward, handDirection, 0.45f);
            torsoDirection.Normalize();

            // Hands behind you: ignore them.
            if (Vector3.Dot(torsoDirection, headForward) < 0f)
                torsoDirection = headForward;

            return Quaternion.LookRotation(torsoDirection, Vector3.up).eulerAngles.y;
        }

        /// <summary>
        /// Moves your body with whatever SteamVR trackers you wear. Your waist, chest and elbows always work, and your
        /// feet and knees only have something to move while Human Rig gives you legs.
        /// </summary>
        public static class BodyTracking
        {
            private const float LostAfter = 1f;
            private const float TallestJump = 0.6f;

            public static bool Calibrating { get; private set; }

            /// <summary>True while a tracker decides how high your feet are.</summary>
            public static bool FeetTracked => calibration != null && HumanRig.Standing && (Tracked(BodyCalibration.Part.LeftFoot) || Tracked(BodyCalibration.Part.RightFoot));

            /// <summary>How much closer the head is to the feet than when standing up straight.</summary>
            public static float Lowered => Mathf.Clamp(HumanRig.FullHeight - (Head.y - Floor) * calibration.Scale, -TallestJump, HumanRig.FullHeight - 0.15f);

            private static readonly BodyCalibration.Part[] parts = (BodyCalibration.Part[])Enum.GetValues(typeof(BodyCalibration.Part));
            private static readonly string[] partNames = { "waist", "chest", "left elbow", "right elbow", "left foot", "right foot", "left knee", "right knee" };

            private static readonly Dictionary<int, Pose> local = new Dictionary<int, Pose>();
            private static readonly Dictionary<int, Pose> world = new Dictionary<int, Pose>();
            private static readonly Dictionary<int, float> seen = new Dictionary<int, float>();
            private static readonly Dictionary<int, Renderer> markers = new Dictionary<int, Renderer>();
            private static TrackedDevicePose_t[] renderPoses, gamePoses;
            private static Pose alignment = Pose.identity;
            private static BodyCalibration calibration;
            private static bool enabled, withLegs, released, warned, movedElbows;
            private static float nextText;
            private static int updatedFrame;

            private static Vector3 Head => References.HeadCollider.transform.position;
            private static float Yaw => References.HeadCollider.transform.eulerAngles.y;
            private static Transform Space => References.MainCamera.transform.parent;
            private static float Floor => Space.TransformPoint(alignment.position).y;

            private static bool Tracked(BodyCalibration.Part part) => calibration.Tracks(part, world);
            private static bool Usable(BodyCalibration.Part part) => HumanRig.Standing || part < BodyCalibration.Part.LeftFoot;
            private static string Names(IEnumerable<BodyCalibration.Part> list) => string.Join(", ", list.Select(part => partNames[(int)part]));

            public static void Enable()
            {
                enabled = true;
                Restart();
                Torso.VRRigLateUpdate += MoveBody;
            }

            public static void Disable()
            {
                Torso.VRRigLateUpdate -= MoveBody;
                enabled = false;
                Restart();
                LetGoOfElbows();
            }

            private static void Restart()
            {
                warned = false;
                calibration = null;
                StopCalibrating();
            }

            private static void StopCalibrating()
            {
                Calibrating = false;
                foreach (Renderer marker in markers.Values)
                    if (marker != null)
                        Object.Destroy(marker.gameObject);
                markers.Clear();
            }

            public static void Recalibrate()
            {
                if (enabled)
                    Restart();
                else
                    Notifications.SendFormat("yellow", "FULL BODY", "Turn on Full Body Tracking first.");
            }

            public static void Update()
            {
                if (!enabled || updatedFrame == Time.frameCount) return;
                updatedFrame = Time.frameCount;

                world.Clear();
                if (!XRSettings.isDeviceActive || Movement.FortniteEmotes.IsPlaying)
                {
                    StopCalibrating();
                    return;
                }

                try
                {
                    ReadTrackers();
                }
                catch (Exception exception)
                {
                    Logs.LogError($"Could not read the trackers: {exception}");
                    Manager.Toggle("Full Body Tracking");
                    return;
                }

                bool lost = false;
                foreach (KeyValuePair<int, float> tracker in seen)
                    lost |= Time.unscaledTime - tracker.Value > LostAfter;

                foreach (int gone in !lost ? Array.Empty<int>() : seen.Where(tracker => Time.unscaledTime - tracker.Value > LostAfter).Select(tracker => tracker.Key).ToArray())
                {
                    seen.Remove(gone);
                    local.Remove(gone);
                }

                foreach (KeyValuePair<int, Pose> tracker in local)
                {
                    Pose pose = tracker.Value.GetTransformedBy(alignment);
                    world[tracker.Key] = new Pose(Space.TransformPoint(pose.position), Space.rotation * pose.rotation);
                }

                if (calibration != null && HumanRig.Standing && !withLegs)
                    Restart();
                if (calibration != null) return;

                if (world.Count == 0)
                {
                    StopCalibrating();
                    if (!warned)
                        Notifications.SendFormat("yellow", "FULL BODY", "No SteamVR trackers found. Turn them on and you can calibrate.");
                    warned = true;
                    return;
                }

                Calibrate();
            }

            private static void Calibrate()
            {
                if (!Calibrating)
                {
                    Calibrating = true;
                    released = false;
                    nextText = 0f;
                }

                BodyCalibration attempt = new BodyCalibration(Head, Yaw, Floor, HumanRig.FullHeight, world);
                BodyCalibration.Part[] found = parts.Where(part => Usable(part) && attempt.Has(part)).ToArray();
                ShowMarkers(attempt, found);

                if (Time.unscaledTime > nextText)
                {
                    nextText = Time.unscaledTime + 0.5f;
                    string where = HumanRig.Standing ? " on top of the body's feet" : "";
                    string missing = HumanRig.Standing && found.Length < parts.Length ? $" Not found: {Names(parts.Except(found))}." : "";
                    Notifications.SendLive("FullBody", $"{"FULL BODY".FormatTag("grey")} Look ahead, stand in a T-pose{where} and press <color=green>both triggers</color>. Found: {(found.Length == 0 ? "nothing yet" : Names(found))}.{missing}");
                }

                bool pressed = leftTriggerPressed && rightTriggerPressed;
                if (!pressed)
                    released = true;
                if (!pressed || !released || menu) return;
                released = false;

                if (found.Length == 0)
                {
                    Notifications.SendFormat("red", "FULL BODY", HumanRig.Standing
                        ? "None of your trackers are on the body. Line up with it and try again."
                        : "None of your trackers are on your waist, chest or elbows. Foot and knee trackers need Human Rig.");
                    return;
                }

                StopCalibrating();
                calibration = attempt;
                withLegs = HumanRig.Standing;
                GorillaTagger.Instance.StartVibration(true, 0.5f, 0.2f);
                GorillaTagger.Instance.StartVibration(false, 0.5f, 0.2f);
                Notifications.SendFormat("green", "FULL BODY", $"Calibrated your {Names(found)}.");
            }

            // Green trackers belong to a part of the body. With Human Rig they are drawn where they are on its legs.
            private static void ShowMarkers(BodyCalibration attempt, BodyCalibration.Part[] found)
            {
                foreach (int gone in markers.Keys.Where(tracker => !world.ContainsKey(tracker)).ToArray())
                {
                    Object.Destroy(markers[gone].gameObject);
                    markers.Remove(gone);
                }

                foreach (KeyValuePair<int, Pose> tracker in world)
                {
                    if (!markers.TryGetValue(tracker.Key, out Renderer marker))
                    {
                        GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        ball.name = "iiMenu_Tracker";
                        Object.Destroy(ball.GetComponent<Collider>());
                        ball.transform.localScale = Vector3.one * 0.08f;
                        marker = markers[tracker.Key] = ball.GetComponent<Renderer>();
                        marker.material.shader = FindShader("GUI/Text Shader");
                    }

                    marker.transform.position = HumanRig.Standing ? attempt.Scaled(Head, tracker.Value.position) : tracker.Value.position;
                    marker.material.color = found.Any(part => attempt.Uses(part, tracker.Key)) ? Color.green : Color.red;
                }
            }

            // Runs right after the game has placed your body, which it always hangs straight down from your head.
            private static void MoveBody()
            {
                if (calibration == null)
                {
                    LetGoOfElbows();
                    return;
                }

                VRRig rig = References.LocalRig;
                Transform root = rig.transform, left = rig.leftHand.rigTarget, right = rig.rightHand.rigTarget;
                if (calibration.Torso(Head, world, out Quaternion torso))
                {
                    Quaternion headRotation = rig.head.rigTarget.rotation;
                    left.GetPositionAndRotation(out Vector3 leftPosition, out Quaternion leftRotation);
                    right.GetPositionAndRotation(out Vector3 rightPosition, out Quaternion rightRotation);

                    Vector3 neck = rig.mainCamera.transform.position + rig.headConstraint.rotation * rig.head.trackingPositionOffset * rig.lastScaleFactor;
                    root.SetPositionAndRotation(neck + torso * rig.headBodyOffset * rig.lastScaleFactor, torso);
                    rig.head.rigTarget.rotation = headRotation;
                    left.SetPositionAndRotation(leftPosition, leftRotation);
                    right.SetPositionAndRotation(rightPosition, rightRotation);
                }

                bool leftElbow = calibration.Elbow(true, Head, world, out Vector3 leftAt);
                bool rightElbow = calibration.Elbow(false, Head, world, out Vector3 rightAt);
                if (!leftElbow && !rightElbow)
                {
                    LetGoOfElbows();
                    return;
                }

                // An arm without a direction bends the way it always does.
                movedElbows = true;
                SetElbows(
                    leftElbow ? HumanBody.Elbow(true, root.InverseTransformPoint(leftAt), root.InverseTransformPoint(left.position)) : Vector3.zero,
                    rightElbow ? HumanBody.Elbow(false, root.InverseTransformPoint(rightAt), root.InverseTransformPoint(right.position)) : Vector3.zero);
            }

            private static void LetGoOfElbows()
            {
                if (!movedElbows) return;
                movedElbows = false;
                ResetElbows();
            }

            /// <summary>Puts the legs of Human Rig where your feet are. Legs without a tracker keep their animation.</summary>
            public static HumanBody.Rig Legs(HumanBody.Rig top, HumanBody.Rig animated) =>
                calibration == null ? animated : calibration.Legs(top, animated, Head, world);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void ReadTrackers()
            {
                CVRSystem system = OpenVR.System;
                CVRCompositor compositor = OpenVR.Compositor;
                if (system == null || compositor == null) return;

                renderPoses ??= new TrackedDevicePose_t[OpenVR.k_unMaxTrackedDeviceCount];
                gamePoses ??= new TrackedDevicePose_t[OpenVR.k_unMaxTrackedDeviceCount];
                if (compositor.GetLastPoses(renderPoses, gamePoses) != EVRCompositorError.None) return;

                for (int i = 1; i < renderPoses.Length; i++)
                {
                    if (!renderPoses[i].bPoseIsValid || !renderPoses[i].bDeviceIsConnected ||
                        system.GetTrackedDeviceClass((uint)i) != ETrackedDeviceClass.GenericTracker) continue;
                    local[i] = ToPose(renderPoses[i].mDeviceToAbsoluteTracking);
                    seen[i] = Time.unscaledTime;
                }

                Align(renderPoses[OpenVR.k_unTrackedDeviceIndex_Hmd]);
            }

            // SteamVR and the game normally agree on where the headset is. If they do not, the trackers have to move along.
            private static void Align(TrackedDevicePose_t headset)
            {
                Vector3 speed = new Vector3(headset.vVelocity.v0, headset.vVelocity.v1, headset.vVelocity.v2);
                Vector3 spin = new Vector3(headset.vAngularVelocity.v0, headset.vAngularVelocity.v1, headset.vAngularVelocity.v2);
                if (!headset.bPoseIsValid || speed.magnitude > 0.2f || spin.magnitude > 0.3f) return;

                Pose real = ToPose(headset.mDeviceToAbsoluteTracking);
                Transform camera = References.MainCamera.transform;
                Quaternion turn = camera.localRotation * Quaternion.Inverse(real.rotation);
                Pose wanted = new Pose(camera.localPosition - turn * real.position, turn);
                Vector3 off = wanted.position + wanted.rotation * real.position - (alignment.position + alignment.rotation * real.position);
                if (off.magnitude > 0.05f || Quaternion.Angle(wanted.rotation, alignment.rotation) > 5f)
                    alignment = wanted;
            }

            private static Pose ToPose(HmdMatrix34_t matrix) => new Pose(
                new Vector3(matrix.m3, matrix.m7, -matrix.m11),
                Quaternion.LookRotation(new Vector3(-matrix.m2, -matrix.m6, matrix.m10), new Vector3(matrix.m1, matrix.m5, -matrix.m9)));
        }

        public static void FreezeBodyRotation()
        {
            SetBodyPatch(true, Torso.PoseMode.RecRoomRotary);

            if (recBodyRotary == null)
                recBodyRotary = new GameObject("ii_recBodyRotary");

            recBodyRotary.transform.rotation = rightGrab ? recBodyRotary.transform.rotation : Quaternion.Euler(0f, References.HeadCollider.transform.rotation.eulerAngles.y, 0f);
        }
        public static void AutoDance()
        {
            if (rightPrimary)
            {
                References.LocalRig.enabled = false;

                Vector3 bodyOffset = References.BodyCollider.transform.right * (Mathf.Cos(Time.frameCount / 20f) * 0.3f) + new Vector3(0f, Mathf.Abs(Mathf.Sin(Time.frameCount / 20f) * 0.2f), 0f);
                References.LocalRig.transform.position = References.BodyCollider.transform.position + new Vector3(0f, 0.15f, 0f) + bodyOffset;
                References.LocalRig.transform.rotation = References.BodyCollider.transform.rotation;

                References.LocalRig.head.rigTarget.transform.rotation = References.BodyCollider.transform.rotation;

                References.LocalRig.leftHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.forward * 0.2f + References.LocalRig.transform.right * -0.4f + References.LocalRig.transform.up * (0.3f + Mathf.Sin(Time.frameCount / 20f) * 0.2f);
                References.LocalRig.rightHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.forward * 0.2f + References.LocalRig.transform.right * 0.4f + References.LocalRig.transform.up * (0.3f + Mathf.Sin(Time.frameCount / 20f) * -0.2f);

                References.LocalRig.leftHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;
                References.LocalRig.rightHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;

                FixRigHandRotation();
            }
            else
                References.LocalRig.enabled = true;
        }
        public static void AutoGriddy()
        {
            if (rightPrimary)
            {
                References.LocalRig.enabled = false;

                Vector3 bodyOffset = References.LocalRig.transform.forward * (5f * Time.deltaTime);
                References.LocalRig.transform.position = References.LocalRig.transform.position + bodyOffset;
                References.LocalRig.head.rigTarget.transform.rotation = References.LocalRig.transform.rotation;

                References.LocalRig.leftHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.right * -0.33f + References.LocalRig.transform.forward * (0.5f * Mathf.Cos(Time.frameCount / 10f)) + References.LocalRig.transform.up * (-0.5f * Mathf.Abs(Mathf.Sin(Time.frameCount / 10f)));
                References.LocalRig.rightHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.right * 0.33f + References.LocalRig.transform.forward * (0.5f * Mathf.Cos(Time.frameCount / 10f)) + References.LocalRig.transform.up * (-0.5f * Mathf.Abs(Mathf.Sin(Time.frameCount / 10f)));

                References.LocalRig.leftHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;
                References.LocalRig.rightHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;

                FixRigHandRotation();
            }
            else
                References.LocalRig.enabled = true;
        }
        public static void AutoTPose()
        {
            if (rightPrimary)
            {
                References.LocalRig.enabled = false;

                References.LocalRig.transform.position = References.BodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
                References.LocalRig.transform.rotation = References.BodyCollider.transform.rotation;

                References.LocalRig.head.rigTarget.transform.rotation = References.BodyCollider.transform.rotation;

                References.LocalRig.leftHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.right * -1f;
                References.LocalRig.rightHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.right * 1f;

                References.LocalRig.leftHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;
                References.LocalRig.rightHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;

                FixRigHandRotation();
            }
            else
                References.LocalRig.enabled = true;
        }
        public static void Helicopter()
        {
            if (rightPrimary)
            {
                References.LocalRig.enabled = false;

                References.LocalRig.transform.position += new Vector3(0f, 0.05f, 0f);
                References.LocalRig.transform.rotation = Quaternion.Euler(References.LocalRig.transform.rotation.eulerAngles + new Vector3(0f, 10f, 0f));

                References.LocalRig.head.rigTarget.transform.rotation = References.LocalRig.transform.rotation;

                References.LocalRig.leftHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.right * -1f;
                References.LocalRig.rightHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.right * 1f;

                References.LocalRig.leftHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;
                References.LocalRig.rightHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;

                FixRigHandRotation();
            }
            else
                References.LocalRig.enabled = true;
        }
        public static void Beyblade()
        {
            if (rightPrimary)
            {
                References.LocalRig.enabled = false;

                References.LocalRig.transform.position = References.BodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
                References.LocalRig.transform.rotation = Quaternion.Euler(References.LocalRig.transform.rotation.eulerAngles + new Vector3(0f, 10f, 0f));

                References.LocalRig.head.rigTarget.transform.rotation = References.LocalRig.transform.rotation;

                References.LocalRig.leftHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.right * -1f;
                References.LocalRig.rightHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.right * 1f;

                References.LocalRig.leftHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;
                References.LocalRig.rightHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;

                FixRigHandRotation();
            }
            else
                References.LocalRig.enabled = true;
        }
        public static void StillBeyblade()
        {
            if (rightPrimary)
            {
                if (stillBeybladeStartPos == Vector3.zero)
                    stillBeybladeStartPos = References.BodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);

                References.LocalRig.enabled = false;

                References.LocalRig.transform.position = stillBeybladeStartPos;
                References.LocalRig.transform.rotation = Quaternion.Euler(References.LocalRig.transform.rotation.eulerAngles + new Vector3(0f, 10f, 0f));

                References.LocalRig.head.rigTarget.transform.rotation = References.LocalRig.transform.rotation;

                References.LocalRig.leftHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.right * -1f;
                References.LocalRig.rightHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.right * 1f;

                References.LocalRig.leftHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;
                References.LocalRig.rightHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;

                FixRigHandRotation();
            }
            else
            {
                stillBeybladeStartPos = Vector3.zero;
                References.LocalRig.enabled = true;
            }
        }
        public static void SpinBot() =>
            References.LocalRig.transform.rotation *= Quaternion.Euler(0f, Time.time * SpinBotSpeed % 360f, 0f);
        public static void ElbowSpinBot()
        {
            Quaternion spin = Quaternion.AngleAxis(Time.time * SpinBotSpeed % 360f, Vector3.up);
            SetElbows(spin * Vector3.left, spin * Vector3.right);
        }
        public static void SpazElbows() =>
            SetElbows(UnityEngine.Random.rotation * Vector3.forward, UnityEngine.Random.rotation * Vector3.forward);
        public static void SetElbows(Vector3 left, Vector3 right)
        {
            var ik = GorillaIK.playerIK;
            if (ik == null)
                return;

            ik.usingUpdatedIK = true;
            ik.leftElbowDirection = left;
            ik.rightElbowDirection = right;
        }
        public static void ResetElbows() =>
            GorillaIK.playerIK?.ResetIKData();
        public static void AntiAim() =>
            References.LocalRig.transform.rotation *= Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        public static void FreezeRigHeight()
        {
            rigLockHeightY ??= References.LocalRig.transform.position.y;
            Vector3 p = References.LocalRig.transform.position;
            References.LocalRig.transform.position = new Vector3(p.x, rigLockHeightY.Value, p.z);
        }
        public static int zFightFace;
        public static readonly string[] ZFightFaceNames = { "Front", "Back", "Right", "Left", "Top", "Bottom" };
        public static void ApplyZFightFace(int index) => zFightFace = index;

        private static readonly Vector3 zFightHeadLocal = new Vector3(0f, 0.3f, 0f);

        private static Mesh zFightMesh;
        private static Vector3[] zFightVerts;
        private static BoneWeight[] zFightWeights;
        private static Matrix4x4[] zFightBindposes;
        private static int[] zFightTriangles;
        private static Vector3[] zFightSkinned;
        private static Matrix4x4[] zFightBoneMatrices = new Matrix4x4[0];
        private static int zFightTriangle = -1;
        private static int zFightTriangleFace;
        private static float zFightPosedAt;

        private static void CacheZFightMesh(SkinnedMeshRenderer skin)
        {
            Mesh mesh = skin.sharedMesh;
            if (mesh == null || mesh == zFightMesh)
                return;

            zFightMesh = mesh;
            zFightVerts = mesh.vertices;
            zFightWeights = mesh.boneWeights;
            zFightBindposes = mesh.bindposes;
            zFightTriangles = mesh.triangles;
            zFightSkinned = new Vector3[zFightVerts.Length];
            zFightTriangle = -1;
        }

        /// <summary>
        /// Skins the shared mesh vertices in software from the current bone transforms into rig-local space, no BakeMesh.
        /// </summary>
        private static bool SkinZFightMesh(VRRig rig)
        {
            SkinnedMeshRenderer skin = rig.mainSkin;
            if (skin == null)
                return false;

            CacheZFightMesh(skin);
            if (zFightMesh == null || zFightVerts.Length == 0 || zFightWeights.Length != zFightVerts.Length || zFightTriangles.Length == 0)
                return false;

            Transform[] bones = skin.bones;
            if (bones == null || bones.Length == 0)
                return false;

            int boneCount = Mathf.Min(bones.Length, zFightBindposes.Length);
            if (zFightBoneMatrices.Length < boneCount)
                zFightBoneMatrices = new Matrix4x4[boneCount];

            Matrix4x4 toRig = rig.transform.worldToLocalMatrix;
            for (int i = 0; i < boneCount; i++)
                zFightBoneMatrices[i] = bones[i] != null ? toRig * bones[i].localToWorldMatrix * zFightBindposes[i] : Matrix4x4.identity;

            // Once a triangle is picked, only its corners are used
            bool picking = zFightTriangle < 0 || zFightTriangleFace != zFightFace;
            for (int corner = 0; corner < (picking ? zFightVerts.Length : 3); corner++)
            {
                int i = picking ? corner : zFightTriangles[zFightTriangle + corner];
                Vector3 v = zFightVerts[i];
                BoneWeight bw = zFightWeights[i];
                Vector3 local = Vector3.zero;

                if (bw.weight0 > 0f && bw.boneIndex0 >= 0 && bw.boneIndex0 < boneCount)
                    local += bw.weight0 * zFightBoneMatrices[bw.boneIndex0].MultiplyPoint3x4(v);
                if (bw.weight1 > 0f && bw.boneIndex1 >= 0 && bw.boneIndex1 < boneCount)
                    local += bw.weight1 * zFightBoneMatrices[bw.boneIndex1].MultiplyPoint3x4(v);
                if (bw.weight2 > 0f && bw.boneIndex2 >= 0 && bw.boneIndex2 < boneCount)
                    local += bw.weight2 * zFightBoneMatrices[bw.boneIndex2].MultiplyPoint3x4(v);
                if (bw.weight3 > 0f && bw.boneIndex3 >= 0 && bw.boneIndex3 < boneCount)
                    local += bw.weight3 * zFightBoneMatrices[bw.boneIndex3].MultiplyPoint3x4(v);

                zFightSkinned[i] = local;
            }

            return true;
        }

        private static Vector3 ZFightNormal(int triangle) =>
            Vector3.Cross(zFightSkinned[zFightTriangles[triangle + 1]] - zFightSkinned[zFightTriangles[triangle]],
                zFightSkinned[zFightTriangles[triangle + 2]] - zFightSkinned[zFightTriangles[triangle]]);

        private static int FindZFightTriangle(Vector3 faceLocal)
        {
            List<(int Triangle, float Area)> candidates = new List<(int, float)>();

            for (int i = 0; i + 2 < zFightTriangles.Length; i += 3)
            {
                Vector3 normal = ZFightNormal(i);
                float area = normal.magnitude;
                if (area > 0f && Vector3.Dot(normal / area, faceLocal) >= 0.5f)
                    candidates.Add((i, area));
            }

            if (candidates.Count == 0)
                return -1;

            candidates.Sort((a, b) => b.Area.CompareTo(a.Area));

            foreach (var (triangle, _) in candidates)
                if (!IsZFightTriangleCovered(triangle))
                    return triangle;

            return candidates[0].Triangle;
        }

        private static bool IsZFightTriangleCovered(int triangle)
        {
            Vector3 origin = zFightSkinned[zFightTriangles[triangle]];
            Vector3 edge1 = zFightSkinned[zFightTriangles[triangle + 1]] - origin;
            Vector3 edge2 = zFightSkinned[zFightTriangles[triangle + 2]] - origin;
            Vector3 normal = Vector3.Cross(edge1, edge2).normalized;

            float d00 = Vector3.Dot(edge1, edge1), d01 = Vector3.Dot(edge1, edge2), d11 = Vector3.Dot(edge2, edge2);
            float denominator = d00 * d11 - d01 * d01;

            foreach (Vector3 vertex in zFightSkinned)
            {
                Vector3 offset = vertex - origin;
                if (Vector3.Dot(offset, normal) <= 0.005f)
                    continue;

                float d20 = Vector3.Dot(offset, edge1), d21 = Vector3.Dot(offset, edge2);
                float u = (d11 * d20 - d01 * d21) / denominator;
                float v = (d00 * d21 - d01 * d20) / denominator;

                if (u >= 0f && v >= 0f && u + v <= 1f)
                    return true;
            }

            return false;
        }

        private static readonly Dictionary<Mesh, (Vector3[] Vertices, int[][] SubMeshes)> zFightSurfaces = new Dictionary<Mesh, (Vector3[], int[][])>();
        private static Vector3 zFightAim = Vector3.positiveInfinity;
        private static Vector3 zFightPoint;
        private static Vector3 zFightNormal;

        private static (Vector3[] Vertices, int[][] SubMeshes) ReadSurfaceMesh(Mesh mesh)
        {
            if (zFightSurfaces.TryGetValue(mesh, out var cached))
                return cached;

            (Vector3[] Vertices, int[][] SubMeshes) data = (null, null);
            try
            {
                if (mesh.isReadable)
                {
                    int[][] readable = new int[mesh.subMeshCount][];
                    for (int i = 0; i < readable.Length; i++)
                        readable[i] = mesh.GetTopology(i) == MeshTopology.Triangles ? mesh.GetIndices(i) : new int[0];

                    data = (mesh.vertices, readable);
                }
                else
                    data = ReadSurfaceFromGpu(mesh);
            }
            catch (Exception swallowed) { Core.Logs.Debug(swallowed); }

            if (zFightSurfaces.Count >= 64)
                zFightSurfaces.Clear();

            zFightSurfaces[mesh] = data;
            return data;
        }

        internal static (Vector3[] Vertices, int[][] SubMeshes) ReadSurfaceFromGpu(Mesh mesh)
        {
            int stream = mesh.GetVertexAttributeStream(VertexAttribute.Position);
            int offset = mesh.GetVertexAttributeOffset(VertexAttribute.Position);
            bool half = mesh.GetVertexAttributeFormat(VertexAttribute.Position) == VertexAttributeFormat.Float16;
            int stride = mesh.GetVertexBufferStride(stream);

            using GraphicsBuffer vertexBuffer = mesh.GetVertexBuffer(stream);
            byte[] bytes = new byte[vertexBuffer.count * vertexBuffer.stride];
            vertexBuffer.GetData(bytes);

            Vector3[] vertices = new Vector3[mesh.vertexCount];
            for (int i = 0; i < vertices.Length; i++)
            {
                int at = i * stride + offset;
                for (int axis = 0; axis < 3; axis++)
                    vertices[i][axis] = half ? Mathf.HalfToFloat(BitConverter.ToUInt16(bytes, at + axis * 2)) : BitConverter.ToSingle(bytes, at + axis * 4);
            }

            using GraphicsBuffer indexBuffer = mesh.GetIndexBuffer();
            byte[] indexBytes = new byte[indexBuffer.count * indexBuffer.stride];
            indexBuffer.GetData(indexBytes);
            bool shortIndices = indexBuffer.stride == 2;

            int[][] subMeshes = new int[mesh.subMeshCount][];
            for (int i = 0; i < subMeshes.Length; i++)
            {
                SubMeshDescriptor part = mesh.GetSubMesh(i);
                subMeshes[i] = new int[part.topology == MeshTopology.Triangles ? part.indexCount : 0];
                for (int j = 0; j < subMeshes[i].Length; j++)
                {
                    int index = part.indexStart + j;
                    subMeshes[i][j] = part.baseVertex + (shortIndices ? BitConverter.ToUInt16(indexBytes, index * 2) : BitConverter.ToInt32(indexBytes, index * 4));
                }
            }

            return (vertices, subMeshes);
        }

        private static readonly List<(Vector3 A, Vector3 B, Vector3 C)> zFightNearby = new List<(Vector3, Vector3, Vector3)>();
        private static Vector3 zFightNearbyCentre = Vector3.positiveInfinity;

        private static void CollectNearbySurface(Vector3 centre, GameObject pointer)
        {
            const float radius = 1f;
            zFightNearbyCentre = centre;
            zFightNearby.Clear();

            foreach (MeshRenderer renderer in GetAllType<MeshRenderer>())
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.gameObject == pointer || renderer.gameObject.layer == 2)
                    continue;

                Bounds bounds = renderer.bounds;
                if (bounds.size.magnitude < 0.5f || bounds.SqrDistance(centre) > radius * radius || renderer.GetComponentInParent<VRRig>() != null)
                    continue;

                Mesh mesh = renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if (mesh == null)
                    continue;

                var (vertices, subMeshes) = ReadSurfaceMesh(mesh);
                if (vertices == null)
                    continue;

                bool batched = renderer.isPartOfStaticBatch;
                Matrix4x4 toWorld = batched ? Matrix4x4.identity : renderer.localToWorldMatrix;
                Vector3 localCentre = toWorld.inverse.MultiplyPoint3x4(centre);
                Vector3 scale = toWorld.lossyScale;
                float localRadius = radius / Mathf.Max(0.0001f, Mathf.Min(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));

                int first = batched ? renderer.subMeshStartIndex : 0;
                int last = batched ? Mathf.Min(first + renderer.sharedMaterials.Length, subMeshes.Length) : subMeshes.Length;

                for (int sub = first; sub < last; sub++)
                {
                    int[] triangles = subMeshes[sub];
                    for (int i = 0; i + 2 < triangles.Length; i += 3)
                    {
                        Vector3 a = vertices[triangles[i]];
                        Vector3 b = vertices[triangles[i + 1]];
                        Vector3 c = vertices[triangles[i + 2]];

                        Vector3 closest = Vector3.Max(Vector3.Min(a, Vector3.Min(b, c)), Vector3.Min(localCentre, Vector3.Max(a, Vector3.Max(b, c))));
                        if ((closest - localCentre).sqrMagnitude > localRadius * localRadius)
                            continue;

                        zFightNearby.Add((toWorld.MultiplyPoint3x4(a), toWorld.MultiplyPoint3x4(b), toWorld.MultiplyPoint3x4(c)));
                    }
                }
            }
        }

        private static void FindVisibleSurface(RaycastHit hit, GameObject pointer)
        {
            zFightAim = hit.point;
            zFightPoint = hit.point;
            zFightNormal = hit.normal;

            if ((hit.point - zFightNearbyCentre).sqrMagnitude > 0.16f)
                CollectNearbySurface(hit.point, pointer);

            Vector3 origin = hit.point + hit.normal * 0.5f;
            Vector3 direction = -hit.normal;
            float nearest = 1f;

            foreach (var (a, b, c) in zFightNearby)
            {
                Vector3 edge1 = b - a;
                Vector3 edge2 = c - a;
                Vector3 cross = Vector3.Cross(direction, edge2);
                float determinant = Vector3.Dot(edge1, cross);
                if (determinant > -1e-8f && determinant < 1e-8f)
                    continue;

                Vector3 toOrigin = origin - a;
                float u = Vector3.Dot(toOrigin, cross) / determinant;
                if (u < 0f || u > 1f)
                    continue;

                Vector3 other = Vector3.Cross(toOrigin, edge1);
                float v = Vector3.Dot(direction, other) / determinant;
                if (v < 0f || u + v > 1f)
                    continue;

                float distance = Vector3.Dot(edge2, other) / determinant;
                if (distance < 0f || distance >= nearest)
                    continue;

                Vector3 normal = Vector3.Cross(edge1, edge2).normalized;
                nearest = distance;
                zFightPoint = origin + direction * distance;
                zFightNormal = Vector3.Dot(normal, direction) > 0f ? -normal : normal;
            }
        }

        public static void ZFightingGun() =>
            Aim(gunData =>
            {
                RaycastHit ray = gunData.Ray;
                VRRig rig = References.LocalRig;
                if (rig == null)
                    return;

                if (!GetGunInput(true))
                {
                    rig.enabled = true;
                    return;
                }

                if (ray.collider == null)
                    return;

                if (rig.enabled)
                {
                    rig.enabled = false;
                    zFightAim = Vector3.positiveInfinity;
                    zFightNearbyCentre = Vector3.positiveInfinity;
                    zFightTriangle = -1;
                    zFightPosedAt = Time.time + 0.25f;
                }

                Vector3 faceLocal = zFightFace switch
                {
                    1 => Vector3.back,
                    2 => Vector3.right,
                    3 => Vector3.left,
                    4 => Vector3.up,
                    5 => Vector3.down,
                    _ => Vector3.forward
                };

                Transform body = rig.transform;

                if (SkinZFightMesh(rig))
                {
                    // The arms need a few frames to reach the pose before the triangle is picked
                    if (Time.time >= zFightPosedAt && (zFightTriangleFace != zFightFace || zFightTriangle < 0))
                    {
                        zFightTriangle = FindZFightTriangle(faceLocal);
                        zFightTriangleFace = zFightFace;
                    }

                    if (zFightTriangle >= 0)
                    {
                        Vector3 centre = (zFightSkinned[zFightTriangles[zFightTriangle]] + zFightSkinned[zFightTriangles[zFightTriangle + 1]] + zFightSkinned[zFightTriangles[zFightTriangle + 2]]) / 3f;
                        if ((ray.point - zFightAim).sqrMagnitude > 0.0004f)
                            FindVisibleSurface(ray, gunData.NewPointer);

                        body.rotation = Quaternion.FromToRotation(ZFightNormal(zFightTriangle).normalized, zFightNormal);
                        body.position = zFightPoint - body.TransformVector(centre);
                    }
                }

                Vector3 behind = faceLocal * -0.2f + new Vector3(0f, -0.1f, 0f);
                rig.head.rigTarget.SetPositionAndRotation(body.TransformPoint(zFightHeadLocal), body.rotation);
                rig.leftHand.rigTarget.SetPositionAndRotation(body.TransformPoint(behind + new Vector3(-0.15f, 0f, 0f)), body.rotation);
                rig.rightHand.rigTarget.SetPositionAndRotation(body.TransformPoint(behind + new Vector3(0.15f, 0f, 0f)), body.rotation);
                FixRigHandRotation();
            }, new GunSettings { onIdle = () => References.LocalRig.enabled = true, layerMask = References.Player.locomotionEnabledLayers });
        public static void Fan()
        {
            if (rightPrimary)
            {
                References.LocalRig.enabled = false;

                References.LocalRig.transform.position = References.BodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
                References.LocalRig.transform.rotation = References.BodyCollider.transform.rotation;

                References.LocalRig.head.rigTarget.transform.rotation = References.LocalRig.transform.rotation;

                References.LocalRig.leftHand.rigTarget.transform.position = References.LocalRig.transform.position + (References.LocalRig.transform.up * (Mathf.Cos(Time.time * 15f) * 2f) + References.LocalRig.transform.right * (Mathf.Sin(Time.time * 15f) * 2f));
                References.LocalRig.rightHand.rigTarget.transform.position = References.LocalRig.transform.position - (References.LocalRig.transform.up * (Mathf.Cos(Time.time * 15f) * 2f) + References.LocalRig.transform.right * (Mathf.Sin(Time.time * 15f) * 2f));

                References.LocalRig.leftHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;
                References.LocalRig.rightHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;

                FixRigHandRotation();
            }
            else
                References.LocalRig.enabled = true;
        }
        public static void GhostAnimations()
        {
            References.LocalRig.enabled = false;

            if (headPos == Vector3.zero)
                headPos = References.HeadCollider.transform.position;
            if (headRot == Vector3.zero)
                headRot = References.HeadCollider.transform.rotation.eulerAngles;

            if (handPos_L == Vector3.zero)
                handPos_L = References.LeftHand.transform.position;
            if (handRot_L == Vector3.zero)
                handRot_L = References.LeftHand.transform.rotation.eulerAngles;

            if (handPos_R == Vector3.zero)
                handPos_R = References.RightHand.transform.position;
            if (handRot_R == Vector3.zero)
                handRot_R = References.RightHand.transform.rotation.eulerAngles;

            float positionSpeed = 0.01f;
            float rotationSpeed = 2.0f;
            float positionThreshold = 0.05f;
            float rotationThreshold = 11.5f;
            if (Vector3.Distance(headPos, References.HeadCollider.transform.position) > positionThreshold)
                headPos += Vector3.Normalize(References.HeadCollider.transform.position - headPos) * positionSpeed;

            if (Quaternion.Angle(Quaternion.Euler(headRot), References.HeadCollider.transform.rotation) > rotationThreshold)
                headRot = Quaternion.RotateTowards(Quaternion.Euler(headRot), References.HeadCollider.transform.rotation, rotationSpeed).eulerAngles;

            if (Vector3.Distance(handPos_L, References.LeftHand.transform.position) > positionThreshold)
                handPos_L += Vector3.Normalize(References.LeftHand.transform.position - handPos_L) * positionSpeed;

            if (Quaternion.Angle(Quaternion.Euler(handRot_L), References.LeftHand.transform.rotation) > rotationThreshold)
                handRot_L = Quaternion.RotateTowards(Quaternion.Euler(handRot_L), References.LeftHand.transform.rotation, rotationSpeed).eulerAngles;

            if (Vector3.Distance(handPos_R, References.RightHand.transform.position) > positionThreshold)
                handPos_R += Vector3.Normalize(References.RightHand.transform.position - handPos_R) * positionSpeed;

            if (Quaternion.Angle(Quaternion.Euler(handRot_R), References.RightHand.transform.rotation) > rotationThreshold)
                handRot_R = Quaternion.RotateTowards(Quaternion.Euler(handRot_R), References.RightHand.transform.rotation, rotationSpeed).eulerAngles;

            References.LocalRig.transform.position = headPos - new Vector3(0f, 0.15f, 0f);
            References.LocalRig.transform.rotation = Quaternion.Euler(new Vector3(0f, headRot.y, 0f));

            References.LocalRig.head.rigTarget.transform.rotation = Quaternion.Euler(headRot);

            References.LocalRig.leftHand.rigTarget.transform.position = handPos_L;
            References.LocalRig.rightHand.rigTarget.transform.position = handPos_R;

            References.LocalRig.leftHand.rigTarget.transform.rotation = Quaternion.Euler(handRot_L);
            References.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.Euler(handRot_R);

            References.LocalRig.leftIndex.calcT = leftTrigger;
            References.LocalRig.leftMiddle.calcT = leftGrab ? 1 : 0;
            References.LocalRig.leftThumb.calcT = leftPrimary || leftSecondary ? 1 : 0;

            References.LocalRig.leftIndex.LerpFinger(1f, false);
            References.LocalRig.leftMiddle.LerpFinger(1f, false);
            References.LocalRig.leftThumb.LerpFinger(1f, false);

            References.LocalRig.rightIndex.calcT = rightTrigger;
            References.LocalRig.rightMiddle.calcT = rightGrab ? 1 : 0;
            References.LocalRig.rightThumb.calcT = rightPrimary || rightSecondary ? 1 : 0;

            References.LocalRig.rightIndex.LerpFinger(1f, false);
            References.LocalRig.rightMiddle.LerpFinger(1f, false);
            References.LocalRig.rightThumb.LerpFinger(1f, false);

            FixRigHandRotation();
        }
        public static void DisableGhostAnimations()
        {
            headPos = Vector3.zero;
            headRot = Vector3.zero;

            handPos_L = Vector3.zero;
            handRot_L = Vector3.zero;

            handPos_R = Vector3.zero;
            handRot_R = Vector3.zero;

            References.LocalRig.enabled = true;
        }
        public static void MinecraftAnimations()
        {
            References.LocalRig.enabled = false;

            References.LocalRig.transform.position = References.BodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
            References.LocalRig.transform.rotation = References.BodyCollider.transform.rotation;

            References.LocalRig.head.rigTarget.transform.rotation = References.BodyCollider.transform.rotation;

            References.LocalRig.leftHand.rigTarget.transform.rotation = References.BodyCollider.transform.rotation;
            References.LocalRig.rightHand.rigTarget.transform.rotation = References.BodyCollider.transform.rotation;

            if (rightPrimary)
            {
                References.LocalRig.leftHand.rigTarget.transform.position = References.BodyCollider.transform.position + References.BodyCollider.transform.right * -0.25f + References.BodyCollider.transform.up * -1f + References.BodyCollider.transform.forward * Mathf.Sin(Time.frameCount / 10f);
                References.LocalRig.rightHand.rigTarget.transform.position = References.BodyCollider.transform.position + References.BodyCollider.transform.right * 0.25f + References.BodyCollider.transform.up * -1f + -(References.BodyCollider.transform.forward * Mathf.Sin(Time.frameCount / 10f));
            }
            else
            {
                References.LocalRig.leftHand.rigTarget.transform.position = References.BodyCollider.transform.position + References.BodyCollider.transform.right * -0.25f + References.BodyCollider.transform.up * -1f;
                References.LocalRig.rightHand.rigTarget.transform.position = References.BodyCollider.transform.position + References.BodyCollider.transform.right * 0.25f + References.BodyCollider.transform.up * -1f;
            }

            if (rightSecondary)
            {
                References.LocalRig.rightHand.rigTarget.transform.position = References.BodyCollider.transform.position + References.BodyCollider.transform.right * 0.25f + Vector3.Lerp(References.RightHand.forward, -References.RightHand.up, 0.5f) * 2f;
                References.LocalRig.rightHand.rigTarget.transform.rotation = References.RightHand.rotation;
            }

            FixRigHandRotation();
        }
        public static void StareAtNearby()
        {
            VRRig closest = GetClosestVRRig();
            if (closest != null)
                References.LocalRig.head.rigTarget.LookAt(closest.headMesh.transform.position);
        }
        public static void StareAtTarget() =>
            References.LocalRig.head.rigTarget.LookAt(lockTarget.headMesh.transform.position);
        public static void StareAtGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (!hasAdded)
                {
                    hasAdded = true;
                    Torso.VRRigLateUpdate += StareAtTarget;
                }

                gunLocked = true;
                lockTarget = gunTarget;
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                    {
                        gunLocked = false;
                        if (hasAdded)
                        {
                            hasAdded = false;
                            Torso.VRRigLateUpdate -= StareAtTarget;
                        }
                    }
                }
            });
        }
        public static void StareAtAll()
        {
            ViewSerialization.OverrideSerialization = () =>
            {
                MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                Quaternion headRotArchive = References.LocalRig.head.rigTarget.transform.rotation;
                foreach (NetPlayer Player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);
                    if (targetRig == null)
                        continue;

                    Vector3 toTarget = targetRig.headMesh.transform.position - References.LocalRig.head.rigTarget.transform.position;
                    if (toTarget.sqrMagnitude > 0.0001f)
                        References.LocalRig.head.rigTarget.transform.rotation = Quaternion.LookRotation(toTarget);
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();
                References.LocalRig.head.rigTarget.transform.rotation = headRotArchive;

                return false;
            };
        }
        public static void EyeContact()
        {
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!(!rig.IsLocal()))
                    continue;

                if (Physics.SphereCast(rig.headMesh.transform.position + (rig.headMesh.transform.forward * 0.25f), 0.25f, rig.headMesh.transform.forward, out _, 512f, NoInvisLayerMask()))
                {
                    References.LocalRig.head.rigTarget.LookAt(rig.headMesh.transform.position);
                    break;
                }
            }
        }
        public static void EnableFloatingRig() =>
            offsetH = References.LocalRig.head.trackingPositionOffset;
        public static void FloatingRig() =>
            References.LocalRig.head.trackingPositionOffset = offsetH + new Vector3(0f, 0.65f + Mathf.Sin(Time.frameCount / 40f) * 0.2f, 0f);
        public static void DisableFloatingRig() =>
            References.LocalRig.head.trackingPositionOffset = offsetH;
        public static void Bees()
        {
            References.LocalRig.enabled = false;
            if (Time.time > beesDelay)
            {
                VRRig target = GetRandomVRRig();

                References.LocalRig.transform.position = target.transform.position + Vector3.up;

                References.LocalRig.leftHand.rigTarget.transform.position = target.transform.position;
                References.LocalRig.rightHand.rigTarget.transform.position = target.transform.position;

                beesDelay = Time.time + 0.777f;
            }
        }
        public static void VRRigLateUpdate_Dinnerbone() =>
            References.LocalRig.transform.RotateAround(References.LocalRig.bodyTransform.position, References.LocalRig.bodyTransform.forward, 180f);
        public static void VRRigLateUpdate_SpazBody() => Rotate(Random.rotation);
        public static void VRRigLateUpdate_FakeFBT()
        {
            Rotate(References.MainCamera.transform.rotation);
            References.LocalRig.head.MapMine(References.LocalRig.lastScaleFactor, References.LocalRig.playerOffsetTransform);
            References.LocalRig.leftHand.MapMine(References.LocalRig.lastScaleFactor, References.LocalRig.playerOffsetTransform);
            References.LocalRig.rightHand.MapMine(References.LocalRig.lastScaleFactor, References.LocalRig.playerOffsetTransform);
        }
        public static void VRRigLateUpdate_Control()
        {
            if (rightJoystickClick || leftJoystickClick || UnityInput.GetKeyDown(Key.Enter))
                vrrigJoystickRot = null;

            Vector2 r = rightJoystick;
            Vector2 l = leftJoystick;
            Vector2 stick = (l.sqrMagnitude > r.sqrMagnitude) ? l : r;

            Vector2 keys = Vector2.zero;
            if (UnityInput.GetKey(Key.LeftArrow)) keys.x -= 1f;
            if (UnityInput.GetKey(Key.RightArrow)) keys.x += 1f;
            if (UnityInput.GetKey(Key.UpArrow)) keys.y += 1f;
            if (UnityInput.GetKey(Key.DownArrow)) keys.y -= 1f;

            if (keys.sqrMagnitude > 0f)
                keys.Normalize();

            if (keys.sqrMagnitude > stick.sqrMagnitude)
                stick = keys;

            if (stick.sqrMagnitude > 0.0025)
            {
                if (!vrrigJoystickRot.HasValue)
                    vrrigJoystickRot = References.LocalRig.transform.rotation;

                float yaw = stick.x * 200f * Manager.GetIndex("Joystick Rotation Speed").GetValue<int>() * Time.deltaTime;
                float pitch = -stick.y * 200f * Manager.GetIndex("Joystick Rotation Speed").GetValue<int>() * Time.deltaTime;

                Quaternion rot = vrrigJoystickRot.Value;
                rot = Quaternion.AngleAxis(yaw, Vector3.up) * rot;
                Vector3 localRight = rot * Vector3.right;
                rot = Quaternion.AngleAxis(pitch, localRight) * rot;
                rot.Normalize();

                vrrigJoystickRot = rot;
            }

            if (vrrigJoystickRot != null)
                References.LocalRig.transform.rotation = vrrigJoystickRot.Value;
        }
        public static void ControlBodyRotation()
        {
            if (rightJoystickClick || leftJoystickClick || UnityInput.GetKeyDown(Key.Enter))
                bodyJoystickRot = null;

            Vector2 r = rightJoystick;
            Vector2 l = leftJoystick;
            Vector2 stick = (l.sqrMagnitude > r.sqrMagnitude) ? l : r;

            Vector2 keys = Vector2.zero;
            if (UnityInput.GetKey(Key.LeftArrow)) keys.x -= 1f;
            if (UnityInput.GetKey(Key.RightArrow)) keys.x += 1f;
            if (UnityInput.GetKey(Key.UpArrow)) keys.y += 1f;
            if (UnityInput.GetKey(Key.DownArrow)) keys.y -= 1f;

            if (keys.sqrMagnitude > 0f)
                keys.Normalize();

            if (keys.sqrMagnitude > stick.sqrMagnitude)
                stick = keys;

            float yawSpeed = 200f;
            float pitchSpeed = 200f;

            if (stick.sqrMagnitude > 0.0025)
            {
                if (!bodyJoystickRot.HasValue)
                    bodyJoystickRot = References.LocalRig.transform.rotation;

                float yaw = stick.x * yawSpeed * Manager.GetIndex("Joystick Rotation Speed").GetValue<int>() * Time.deltaTime;
                float pitch = -stick.y * pitchSpeed * Manager.GetIndex("Joystick Rotation Speed").GetValue<int>() * Time.deltaTime;

                Quaternion rot = bodyJoystickRot.Value;
                rot = Quaternion.AngleAxis(yaw, Vector3.up) * rot;
                Vector3 localRight = rot * Vector3.right;
                rot = Quaternion.AngleAxis(pitch, localRight) * rot;
                rot.Normalize();

                bodyJoystickRot = rot;
            }

            if (bodyJoystickRot != null)
                References.LocalRig.transform.rotation = bodyJoystickRot.Value;
        }
        public static void Flip()
        {
            bool silentFlip = Manager.GetIndex("Silent Flip").enabled;
            if (!flipping && (rightPrimary || rightSecondary) && References.LocalRig.enabled)
            {
                if (References.Player.playerRigidBody)
                {
                    flipping = true;
                    flipStart = Time.time;
                    flipAxis = rightPrimary ? References.LocalRig.transform.right : -References.LocalRig.transform.right;
                    flipFrom = References.Player?.playerRigidBody?.rotation ?? Quaternion.identity;
                }
            }
            if (!flipping) return;

            float t = (Time.time - flipStart) / flipDuration;
            if (t >= 1f)
            {
                flipping = false;
                if (silentFlip)
                    References.LocalRig.transform.rotation = flipFrom;
                else
                    GTPlayerTransform.ApplyRotationOverride(flipFrom, Time.frameCount);

                return;
            }
            var rot = Quaternion.AngleAxis(-360f * t, flipAxis) * flipFrom;
            if (silentFlip)
                References.LocalRig.transform.rotation = Quaternion.Euler(0f, References.BodyCollider.transform.eulerAngles.y, 0f) * rot;
            else
                GTPlayerTransform.ApplyRotationOverride(rot, Time.frameCount);
        }
        public static void SpiderCrawl() =>
            References.HeadCollider.transform.rotation = Quaternion.Euler(-270, References.HeadCollider.transform.rotation.eulerAngles.y, 0);
        public static void ButtHead() => RigPose(270, 0);
        public static void LayDown() => RigPose(90, 0);
        public static void FlatOnBack() => RigPose(270, 0);
        public static void Sideways() => RigPose(90, 90);
        public static void TiltLeft() => RigPose(0, 45);
        public static void TiltRight() => RigPose(0, -45);
        public static void LeanForward() => RigPose(45, 0);
        public static void LeanBack() => RigPose(-45, 0);
        public static void UpwardsBody() =>
             References.HeadCollider.transform.rotation = Quaternion.Euler(-180, References.HeadCollider.transform.rotation.eulerAngles.y, References.HeadCollider.transform.rotation.eulerAngles.z);
        public static void PiggybackGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                TeleportPlayer(lockTarget.transform.position + new Vector3(0f, 0.5f, 0f));
                References.Rigidbody.linearVelocity = Vector3.zero;
            }, new GunLibrary.GunSettings { locks = true });
        }
        public static void PiggybackAll()
        {
            ViewSerialization.OverrideSerialization = () =>
            {
                MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                Vector3 archivePos = References.LocalRig.transform.position;

                foreach (NetPlayer Player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                {
                    References.LocalRig.transform.position = GetVRRigFromPlayer(Player).headMesh.transform.position;
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                References.LocalRig.transform.position = archivePos;

                return false;
            };
        }
        private static bool shadowCloneActive;

        /// <summary>
        /// Locks onto a player and makes your avatar mirror their body, head, and hands while standing beside them.
        /// </summary>
        public static void ShadowCloneGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                shadowCloneActive = true;

                VRRig local = References.LocalRig;
                local.enabled = false;

                Vector3 offset = gunTarget.syncRotation * Vector3.right;

                local.transform.position = gunTarget.syncPos + offset;
                local.transform.rotation = gunTarget.syncRotation;

                local.head.rigTarget.rotation = gunTarget.head.rigTarget.rotation;

                local.leftHand.rigTarget.position = gunTarget.leftHand.rigTarget.position + offset;
                local.rightHand.rigTarget.position = gunTarget.rightHand.rigTarget.position + offset;

                local.leftHand.rigTarget.rotation = gunTarget.leftHand.rigTarget.rotation;
                local.rightHand.rigTarget.rotation = gunTarget.rightHand.rigTarget.rotation;
            }, new GunLibrary.GunSettings { locks = true });

            // Locking target gives no idle hook, so hand the avatar back once the lock ends
            if (shadowCloneActive && !gunLocked)
            {
                shadowCloneActive = false;
                References.LocalRig.enabled = true;
            }
        }

        public static void DisableShadowCloneGun()
        {
            shadowCloneActive = false;
            EnableRig();
        }

        /// <summary>
        /// Holds a non-VR player's hands out at their sides instead of the default PC pose.
        /// </summary>
        public static void PCAvatarPose()
        {
            VRRig rig = References.LocalRig;
            if (XRSettings.isDeviceActive || !rig.enabled)
                return;

            Transform body = rig.transform;

            rig.leftHand.rigTarget.position = body.position + body.rotation * new Vector3(-0.55f, 0f, 0.15f);
            rig.rightHand.rigTarget.position = body.position + body.rotation * new Vector3(0.55f, 0f, 0.15f);

            rig.leftHand.rigTarget.rotation = body.rotation;
            rig.rightHand.rigTarget.rotation = body.rotation;

            FixRigHandRotation();
        }

        public static void CopyMovementGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    CopyMovementPlayer(lockTarget.GetPlayer());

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
                    {
                        gunLocked = false;
                        References.LocalRig.enabled = true;
                    }
                }
            });
        }
        public static void CopyMovementPlayer(NetPlayer player, bool fingers = true)
        {
            VRRig targetRig = GetVRRigFromPlayer(player);
            if (targetRig == null || References.LocalRig == null)
                return;

            References.LocalRig.enabled = false;

            References.LocalRig.transform.position = targetRig.syncPos;
            References.LocalRig.transform.rotation = targetRig.syncRotation;

            References.LocalRig.leftHand.rigTarget.transform.position = targetRig.leftHand.rigTarget.transform.position;
            References.LocalRig.rightHand.rigTarget.transform.position = targetRig.rightHand.rigTarget.transform.position;

            References.LocalRig.leftHand.rigTarget.transform.rotation = targetRig.leftHand.rigTarget.transform.rotation;
            References.LocalRig.rightHand.rigTarget.transform.rotation = targetRig.rightHand.rigTarget.transform.rotation;

            if (fingers)
            {
                References.LocalRig.leftIndex.calcT = targetRig.leftIndex.calcT;
                References.LocalRig.leftMiddle.calcT = targetRig.leftMiddle.calcT;
                References.LocalRig.leftThumb.calcT = targetRig.leftThumb.calcT;

                References.LocalRig.leftIndex.LerpFinger(1f, false);
                References.LocalRig.leftMiddle.LerpFinger(1f, false);
                References.LocalRig.leftThumb.LerpFinger(1f, false);

                References.LocalRig.rightIndex.calcT = targetRig.rightIndex.calcT;
                References.LocalRig.rightMiddle.calcT = targetRig.rightMiddle.calcT;
                References.LocalRig.rightThumb.calcT = targetRig.rightThumb.calcT;

                References.LocalRig.rightIndex.LerpFinger(1f, false);
                References.LocalRig.rightMiddle.LerpFinger(1f, false);
                References.LocalRig.rightThumb.LerpFinger(1f, false);
            }

            References.LocalRig.head.rigTarget.transform.rotation = targetRig.head.rigTarget.transform.rotation;
        }
        public static void CopyMovementAll()
        {
            ViewSerialization.OverrideSerialization = () =>
            {
                MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                Vector3 archivePos = References.LocalRig.transform.position;
                Quaternion archiveRot = References.LocalRig.transform.rotation;

                Vector3 archivePosLeft = References.LocalRig.leftHand.rigTarget.position;
                Quaternion archiveRotLeft = References.LocalRig.leftHand.rigTarget.rotation;

                Vector3 archivePosRight = References.LocalRig.rightHand.rigTarget.position;
                Quaternion archiveRotRight = References.LocalRig.rightHand.rigTarget.rotation;

                Quaternion archiveHeadRot = References.LocalRig.head.rigTarget.transform.rotation;

                foreach (NetPlayer Player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                {
                    CopyMovementPlayer(Player, false);
                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                References.LocalRig.enabled = true;

                References.LocalRig.transform.position = archivePos;
                References.LocalRig.transform.rotation = archiveRot;

                References.LocalRig.leftHand.rigTarget.position = archivePosLeft;
                References.LocalRig.leftHand.rigTarget.rotation = archiveRotLeft;

                References.LocalRig.rightHand.rigTarget.position = archivePosRight;
                References.LocalRig.rightHand.rigTarget.rotation = archiveRotRight;

                References.LocalRig.head.rigTarget.transform.rotation = archiveHeadRot;

                return false;
            };
        }
        public static void FollowPlayer(NetPlayer player, bool fingers = true)
        {
            VRRig targetRig = GetVRRigFromPlayer(player);
            References.LocalRig.enabled = false;

            Vector3 look = targetRig.transform.position - References.LocalRig.transform.position;
            look.Normalize();

            Vector3 position = References.LocalRig.transform.position + look * (Movement.FlySpeed / 2f * Time.deltaTime);

            References.LocalRig.transform.position = position;
            References.LocalRig.transform.LookAt(targetRig.transform.position);

            References.LocalRig.head.rigTarget.transform.rotation = References.LocalRig.transform.rotation;
            References.LocalRig.leftHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.right * -1f;
            References.LocalRig.rightHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.right * 1f;

            References.LocalRig.leftHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;
            References.LocalRig.rightHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;

            FixRigHandRotation();

            if (fingers)
            {
                References.LocalRig.leftIndex.calcT = 0f;
                References.LocalRig.leftMiddle.calcT = 0f;
                References.LocalRig.leftThumb.calcT = 0f;

                References.LocalRig.leftIndex.LerpFinger(1f, false);
                References.LocalRig.leftMiddle.LerpFinger(1f, false);
                References.LocalRig.leftThumb.LerpFinger(1f, false);

                References.LocalRig.rightIndex.calcT = 0f;
                References.LocalRig.rightMiddle.calcT = 0f;
                References.LocalRig.rightThumb.calcT = 0f;

                References.LocalRig.rightIndex.LerpFinger(1f, false);
                References.LocalRig.rightMiddle.LerpFinger(1f, false);
                References.LocalRig.rightThumb.LerpFinger(1f, false);
            }
        }
        public static void FollowPlayerGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    FollowPlayer(lockTarget.GetPlayer());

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
                    {
                        gunLocked = false;
                        References.LocalRig.enabled = true;
                    }
                }
            });
        }
        public static void FollowAllPlayers()
        {
            ViewSerialization.OverrideSerialization = () =>
            {
                MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                Vector3 archivePos = References.LocalRig.transform.position;
                Quaternion archiveRot = References.LocalRig.transform.rotation;

                Vector3 archivePosLeft = References.LocalRig.leftHand.rigTarget.position;
                Quaternion archiveRotLeft = References.LocalRig.leftHand.rigTarget.rotation;

                Vector3 archivePosRight = References.LocalRig.rightHand.rigTarget.position;
                Quaternion archiveRotRight = References.LocalRig.rightHand.rigTarget.rotation;

                Quaternion archiveHeadRot = References.LocalRig.head.rigTarget.transform.rotation;

                foreach (NetPlayer Player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    Vector3 position = followPositions.GetValueOrDefault(targetRig, archivePos);

                    Vector3 look = targetRig.transform.position - position;
                    look.Normalize();

                    position += look * (Movement.FlySpeed / 2f * Time.deltaTime);

                    followPositions.Remove(targetRig);

                    followPositions.Add(targetRig, position);

                    References.LocalRig.transform.position = position;
                    References.LocalRig.transform.LookAt(targetRig.transform.position);

                    References.LocalRig.head.rigTarget.transform.rotation = References.LocalRig.transform.rotation;
                    References.LocalRig.leftHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.right * -1f;
                    References.LocalRig.rightHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.right * 1f;

                    References.LocalRig.leftHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;
                    References.LocalRig.rightHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;

                    FixRigHandRotation();

                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                References.LocalRig.transform.position = archivePos;
                References.LocalRig.transform.rotation = archiveRot;

                References.LocalRig.leftHand.rigTarget.position = archivePosLeft;
                References.LocalRig.leftHand.rigTarget.rotation = archiveRotLeft;

                References.LocalRig.rightHand.rigTarget.position = archivePosRight;
                References.LocalRig.rightHand.rigTarget.rotation = archiveRotRight;

                References.LocalRig.head.rigTarget.transform.rotation = archiveHeadRot;

                return false;
            };
        }
        public static void OrbitPlayerGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    References.LocalRig.enabled = false;

                    References.LocalRig.transform.position = lockTarget.transform.position + new Vector3(Mathf.Cos(Time.frameCount / 20f), 0.5f, Mathf.Sin(Time.frameCount / 20f));
                    References.LocalRig.transform.LookAt(lockTarget.transform.position);

                    References.LocalRig.head.rigTarget.transform.rotation = References.LocalRig.transform.rotation;
                    References.LocalRig.leftHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.right * -1f;
                    References.LocalRig.rightHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.right * 1f;

                    References.LocalRig.leftHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;
                    References.LocalRig.rightHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;

                    FixRigHandRotation();

                    References.LocalRig.leftIndex.calcT = 0f;
                    References.LocalRig.leftMiddle.calcT = 0f;
                    References.LocalRig.leftThumb.calcT = 0f;

                    References.LocalRig.leftIndex.LerpFinger(1f, false);
                    References.LocalRig.leftMiddle.LerpFinger(1f, false);
                    References.LocalRig.leftThumb.LerpFinger(1f, false);

                    References.LocalRig.rightIndex.calcT = 0f;
                    References.LocalRig.rightMiddle.calcT = 0f;
                    References.LocalRig.rightThumb.calcT = 0f;

                    References.LocalRig.rightIndex.LerpFinger(1f, false);
                    References.LocalRig.rightMiddle.LerpFinger(1f, false);
                    References.LocalRig.rightThumb.LerpFinger(1f, false);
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
                    {
                        gunLocked = false;
                        References.LocalRig.enabled = true;
                    }
                }
            });
        }
        public static void OrbitAllPlayers()
        {
            ViewSerialization.OverrideSerialization = () =>
            {
                MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                Vector3 archivePos = References.LocalRig.transform.position;
                Quaternion archiveRot = References.LocalRig.transform.rotation;

                Vector3 archivePosLeft = References.LocalRig.leftHand.rigTarget.position;
                Quaternion archiveRotLeft = References.LocalRig.leftHand.rigTarget.rotation;

                Vector3 archivePosRight = References.LocalRig.rightHand.rigTarget.position;
                Quaternion archiveRotRight = References.LocalRig.rightHand.rigTarget.rotation;

                Quaternion archiveHeadRot = References.LocalRig.head.rigTarget.transform.rotation;

                foreach (NetPlayer Player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    References.LocalRig.transform.position = targetRig.transform.position + new Vector3(Mathf.Cos(Time.frameCount / 20f), 0.5f, Mathf.Sin(Time.frameCount / 20f));
                    References.LocalRig.transform.LookAt(targetRig.transform.position);

                    References.LocalRig.head.rigTarget.transform.rotation = References.LocalRig.transform.rotation;
                    References.LocalRig.leftHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.right * -1f;
                    References.LocalRig.rightHand.rigTarget.transform.position = References.LocalRig.transform.position + References.LocalRig.transform.right * 1f;

                    References.LocalRig.leftHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;
                    References.LocalRig.rightHand.rigTarget.transform.rotation = References.LocalRig.transform.rotation;

                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                References.LocalRig.transform.position = archivePos;
                References.LocalRig.transform.rotation = archiveRot;

                References.LocalRig.leftHand.rigTarget.position = archivePosLeft;
                References.LocalRig.leftHand.rigTarget.rotation = archiveRotLeft;

                References.LocalRig.rightHand.rigTarget.position = archivePosRight;
                References.LocalRig.rightHand.rigTarget.rotation = archiveRotRight;

                References.LocalRig.head.rigTarget.transform.rotation = archiveHeadRot;

                return false;
            };
        }
        private static void JumpscareRig(VRRig target)
        {
            References.LocalRig.enabled = false;

            References.LocalRig.transform.position = target.headMesh.transform.position + target.headMesh.transform.forward * Random.Range(0.1f, 0.5f);
            References.LocalRig.head.rigTarget.transform.LookAt(target.headMesh.transform.position);
            References.LocalRig.head.rigTarget.transform.rotation *= RandomQuaternion(60f);
            Quaternion dirLook = References.LocalRig.head.rigTarget.transform.rotation;

            References.LocalRig.transform.rotation = dirLook;

            References.LocalRig.leftHand.rigTarget.transform.position = target.headMesh.transform.position + target.headMesh.transform.right * 0.2f;
            References.LocalRig.rightHand.rigTarget.transform.position = target.headMesh.transform.position + target.headMesh.transform.right * -0.2f;

            References.LocalRig.head.rigTarget.transform.rotation = dirLook;

            References.LocalRig.leftHand.rigTarget.transform.rotation = Quaternion.Euler(References.LocalRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
            References.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.Euler(References.LocalRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

            FixRigHandRotation();

            References.LocalRig.leftIndex.calcT = 0f;
            References.LocalRig.leftMiddle.calcT = 0f;
            References.LocalRig.leftThumb.calcT = 0f;

            References.LocalRig.leftIndex.LerpFinger(1f, false);
            References.LocalRig.leftMiddle.LerpFinger(1f, false);
            References.LocalRig.leftThumb.LerpFinger(1f, false);

            References.LocalRig.rightIndex.calcT = 0f;
            References.LocalRig.rightMiddle.calcT = 0f;
            References.LocalRig.rightThumb.calcT = 0f;

            References.LocalRig.rightIndex.LerpFinger(1f, false);
            References.LocalRig.rightMiddle.LerpFinger(1f, false);
            References.LocalRig.rightThumb.LerpFinger(1f, false);
        }

        public static void JumpscareGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                    JumpscareRig(lockTarget);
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
                    {
                        gunLocked = false;
                        References.LocalRig.enabled = true;
                    }
                }
            });
        }
        private enum ShapeshiftStage { Selecting, Staring, Static, Finishing, Done }

        private static ShapeshiftStage shapeshiftStage;
        private static VRRig shapeshiftTarget;
        private static float shapeshiftStageStart;
        private static int shapeshiftSession;
        private static bool shapeshiftActive;
        private static readonly List<iiMenu.Libraries.Audio.Voices.Clip> shapeshiftClips = new List<iiMenu.Libraries.Audio.Voices.Clip>();

        private const string ShapeshiftAudio = "Audio/Mods/Rig/";
        private const string StaticAudio = "Audio/Mods/Fun/Soundboard/Sounds/Static.ogg";

        public static void PreloadGhostShapeshift()
        {
            foreach (string file in new[] { ShapeshiftAudio + "horror-clock.ogg", ShapeshiftAudio + "gore-splatter.ogg", StaticAudio })
                iiMenu.Libraries.Core.Assets.LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/{file}", file);
        }

        private static void PlayShapeshiftSound(string file, float volume, bool loop)
        {
            int session = shapeshiftSession;
            iiMenu.Libraries.Core.Assets.LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/{file}", file, sound =>
            {
                if (session != shapeshiftSession || sound == null)
                    return;

                iiMenu.Libraries.Audio.Voices.Clip clip = iiMenu.Libraries.Audio.Voices.Get().AudioClip(sound);
                if (clip == null)
                    return;

                clip.Volume = volume;
                clip.Looping = loop;
                clip.PlaysLocally = !loop;
                shapeshiftClips.Add(clip);

                if (!loop)
                    iiMenu.Libraries.Audio.Sounds.Play2DAudio(sound);
            });
        }

        private static void StopShapeshiftSounds()
        {
            foreach (iiMenu.Libraries.Audio.Voices.Clip clip in shapeshiftClips)
                iiMenu.Libraries.Audio.Voices.Get().StopAudioClip(clip);

            shapeshiftClips.Clear();
        }

        private static void CancelShapeshift()
        {
            if (!shapeshiftActive)
                return;

            shapeshiftActive = false;
            shapeshiftSession++;
            StopShapeshiftSounds();

            ViewSerialization.OverrideSerialization = null;
            References.LocalRig.enabled = true;

            shapeshiftStage = ShapeshiftStage.Selecting;
            shapeshiftTarget = null;
        }

        private static void SetShapeshiftStage(ShapeshiftStage stage)
        {
            shapeshiftStage = stage;
            shapeshiftStageStart = Time.time;
        }

        private static void StareAt(VRRig target)
        {
            Vector3 lookPosition = target.headMesh.transform.position;

            Vector3 flat = lookPosition - References.LocalRig.transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.0001f)
                References.LocalRig.transform.rotation = Quaternion.LookRotation(flat);

            Transform head = References.LocalRig.head.rigTarget.transform;
            head.rotation = Quaternion.LookRotation(lookPosition - head.position) * Quaternion.AngleAxis(Random.Range(5f, 10f), Random.onUnitSphere);
        }

        public static void StopGhostShapeshift() => CancelShapeshift();

        public static void GhostShapeshiftGun()
        {
            GunLibrary.Aim(GunData =>
            {
                shapeshiftActive = true;
                References.LocalRig.enabled = false;

                if (shapeshiftStage == ShapeshiftStage.Selecting)
                {
                    if (!GetGunInput(true))
                        return;

                    VRRig gunTarget = GunData.Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget == null || gunTarget.IsLocal())
                        return;

                    shapeshiftTarget = gunTarget;
                    SnappyRig();
                    PlayShapeshiftSound(ShapeshiftAudio + "horror-clock.ogg", 1f, false);
                    SetShapeshiftStage(ShapeshiftStage.Staring);
                    return;
                }

                if (shapeshiftTarget == null)
                {
                    CancelShapeshift();
                    return;
                }

                switch (shapeshiftStage)
                {
                    case ShapeshiftStage.Staring:
                        StareAt(shapeshiftTarget);

                        if (rightPrimary)
                        {
                            PlayShapeshiftSound(StaticAudio, 4f, true);
                            SetShapeshiftStage(ShapeshiftStage.Static);
                        }
                        break;

                    case ShapeshiftStage.Static:
                        JumpscareRig(shapeshiftTarget);

                        if (Time.time - shapeshiftStageStart >= 2f)
                        {
                            StopShapeshiftSounds();
                            PlayShapeshiftSound(ShapeshiftAudio + "gore-splatter.ogg", 1f, false);

                            ChangeName(shapeshiftTarget.GetPlayer().NickName);
                            ChangeColor(shapeshiftTarget.playerColor);
                            SetShapeshiftStage(ShapeshiftStage.Finishing);
                        }
                        break;

                    case ShapeshiftStage.Finishing:
                        if (Time.time - shapeshiftStageStart >= 0.5f)
                        {
                            CopyMovementPlayer(shapeshiftTarget.GetPlayer());
                            SetShapeshiftStage(ShapeshiftStage.Done);
                        }
                        break;
                }
            }, new GunLibrary.GunSettings { onIdle = CancelShapeshift });
        }

        public static void JumpscareAll()
        {
            ViewSerialization.OverrideSerialization = () =>
            {
                MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                Vector3 archivePos = References.LocalRig.transform.position;
                Quaternion archiveRot = References.LocalRig.transform.rotation;

                Vector3 archivePosLeft = References.LocalRig.leftHand.rigTarget.position;
                Quaternion archiveRotLeft = References.LocalRig.leftHand.rigTarget.rotation;

                Vector3 archivePosRight = References.LocalRig.rightHand.rigTarget.position;
                Quaternion archiveRotRight = References.LocalRig.rightHand.rigTarget.rotation;

                Quaternion archiveHeadRot = References.LocalRig.head.rigTarget.transform.rotation;

                foreach (NetPlayer Player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    References.LocalRig.transform.position = targetRig.headMesh.transform.position + targetRig.headMesh.transform.forward * Random.Range(0.1f, 0.5f);
                    References.LocalRig.head.rigTarget.transform.LookAt(targetRig.headMesh.transform.position);
                    Quaternion dirLook = References.LocalRig.head.rigTarget.transform.rotation;

                    References.LocalRig.transform.rotation = dirLook;

                    References.LocalRig.leftHand.rigTarget.transform.position = targetRig.headMesh.transform.position + targetRig.headMesh.transform.right * 0.2f;
                    References.LocalRig.rightHand.rigTarget.transform.position = targetRig.headMesh.transform.position + targetRig.headMesh.transform.right * -0.2f;

                    References.LocalRig.head.rigTarget.transform.rotation = dirLook;

                    References.LocalRig.leftHand.rigTarget.transform.rotation = Quaternion.Euler(References.LocalRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                    References.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.Euler(References.LocalRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                References.LocalRig.transform.position = archivePos;
                References.LocalRig.transform.rotation = archiveRot;

                References.LocalRig.leftHand.rigTarget.position = archivePosLeft;
                References.LocalRig.leftHand.rigTarget.rotation = archiveRotLeft;

                References.LocalRig.rightHand.rigTarget.position = archivePosRight;
                References.LocalRig.rightHand.rigTarget.rotation = archiveRotRight;

                References.LocalRig.head.rigTarget.transform.rotation = archiveHeadRot;

                return false;
            };
        }
        public static void AnnoyPlayerGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    References.LocalRig.enabled = false;

                    Vector3 position = lockTarget.transform.position + RandomVector3();

                    References.LocalRig.transform.position = position;
                    References.LocalRig.transform.LookAt(lockTarget.transform.position);

                    References.LocalRig.head.rigTarget.transform.rotation = RandomQuaternion();
                    References.LocalRig.leftHand.rigTarget.transform.position = lockTarget.transform.position + RandomVector3();
                    References.LocalRig.rightHand.rigTarget.transform.position = lockTarget.transform.position + RandomVector3();

                    References.LocalRig.leftHand.rigTarget.transform.rotation = RandomQuaternion();
                    References.LocalRig.rightHand.rigTarget.transform.rotation = RandomQuaternion();

                    References.LocalRig.leftIndex.calcT = 0f;
                    References.LocalRig.leftMiddle.calcT = 0f;
                    References.LocalRig.leftThumb.calcT = 0f;

                    References.LocalRig.leftIndex.LerpFinger(1f, false);
                    References.LocalRig.leftMiddle.LerpFinger(1f, false);
                    References.LocalRig.leftThumb.LerpFinger(1f, false);

                    References.LocalRig.rightIndex.calcT = 0f;
                    References.LocalRig.rightMiddle.calcT = 0f;
                    References.LocalRig.rightThumb.calcT = 0f;

                    References.LocalRig.rightIndex.LerpFinger(1f, false);
                    References.LocalRig.rightMiddle.LerpFinger(1f, false);
                    References.LocalRig.rightThumb.LerpFinger(1f, false);

                    Audio.SoundSpam(337, true);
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
                    {
                        gunLocked = false;
                        References.LocalRig.enabled = true;
                    }
                }
            });
        }
        public static void AnnoyAllPlayers()
        {
            ViewSerialization.OverrideSerialization = () =>
            {
                MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                Vector3 archivePos = References.LocalRig.transform.position;
                Quaternion archiveRot = References.LocalRig.transform.rotation;

                Vector3 archivePosLeft = References.LocalRig.leftHand.rigTarget.position;
                Quaternion archiveRotLeft = References.LocalRig.leftHand.rigTarget.rotation;

                Vector3 archivePosRight = References.LocalRig.rightHand.rigTarget.position;
                Quaternion archiveRotRight = References.LocalRig.rightHand.rigTarget.rotation;

                Quaternion archiveHeadRot = References.LocalRig.head.rigTarget.transform.rotation;

                foreach (NetPlayer Player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    Vector3 position = targetRig.transform.position + RandomVector3();

                    References.LocalRig.transform.position = position;
                    References.LocalRig.transform.LookAt(targetRig.transform.position);

                    References.LocalRig.head.rigTarget.transform.rotation = RandomQuaternion();
                    References.LocalRig.leftHand.rigTarget.transform.position = targetRig.transform.position + RandomVector3();
                    References.LocalRig.rightHand.rigTarget.transform.position = targetRig.transform.position + RandomVector3();

                    References.LocalRig.leftHand.rigTarget.transform.rotation = RandomQuaternion();
                    References.LocalRig.rightHand.rigTarget.transform.rotation = RandomQuaternion();

                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                References.LocalRig.transform.position = archivePos;
                References.LocalRig.transform.rotation = archiveRot;

                References.LocalRig.leftHand.rigTarget.position = archivePosLeft;
                References.LocalRig.leftHand.rigTarget.rotation = archiveRotLeft;

                References.LocalRig.rightHand.rigTarget.position = archivePosRight;
                References.LocalRig.rightHand.rigTarget.rotation = archiveRotRight;

                References.LocalRig.head.rigTarget.transform.rotation = archiveHeadRot;

                return false;
            };
        }
        public static void IntercourseGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    References.LocalRig.enabled = false;

                    if (!Manager.GetIndex("Reverse Intercourse").enabled)
                    {
                        float stroke = ThrustStroke();
                        References.LocalRig.transform.position = lockTarget.transform.position + lockTarget.transform.forward * -(0.2f + stroke * 0.1f);
                        References.LocalRig.transform.rotation = lockTarget.transform.rotation * Quaternion.Euler(-stroke * 10f, 0f, 0f);

                        References.LocalRig.leftHand.rigTarget.transform.position = lockTarget.transform.position + lockTarget.transform.right * -0.2f + lockTarget.transform.up * -0.4f;
                        References.LocalRig.rightHand.rigTarget.transform.position = lockTarget.transform.position + lockTarget.transform.right * 0.2f + lockTarget.transform.up * -0.4f;

                        References.LocalRig.leftHand.rigTarget.transform.rotation = lockTarget.transform.rotation;
                        References.LocalRig.rightHand.rigTarget.transform.rotation = lockTarget.transform.rotation;
                    }
                    else
                    {
                        float stroke = ThrustStroke();
                        References.LocalRig.transform.position = lockTarget.transform.position + lockTarget.transform.forward * (0.2f + stroke * 0.1f);
                        References.LocalRig.transform.rotation = lockTarget.transform.rotation * Quaternion.Euler(stroke * 10f, 0f, 0f);

                        References.LocalRig.leftHand.rigTarget.transform.position = lockTarget.transform.position + lockTarget.transform.right * -0.2f + lockTarget.transform.up * -0.4f;
                        References.LocalRig.rightHand.rigTarget.transform.position = lockTarget.transform.position + lockTarget.transform.right * 0.2f + lockTarget.transform.up * -0.4f;

                        References.LocalRig.leftHand.rigTarget.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                        References.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        References.LocalRig.head.rigTarget.transform.rotation = lockTarget.transform.rotation;
                    }

                    FixRigHandRotation();
                    IntercourseNoises();

                    References.LocalRig.leftIndex.calcT = 0f;
                    References.LocalRig.leftMiddle.calcT = 0f;
                    References.LocalRig.leftThumb.calcT = 0f;

                    References.LocalRig.leftIndex.LerpFinger(1f, false);
                    References.LocalRig.leftMiddle.LerpFinger(1f, false);
                    References.LocalRig.leftThumb.LerpFinger(1f, false);

                    References.LocalRig.rightIndex.calcT = 0f;
                    References.LocalRig.rightMiddle.calcT = 0f;
                    References.LocalRig.rightThumb.calcT = 0f;

                    References.LocalRig.rightIndex.LerpFinger(1f, false);
                    References.LocalRig.rightMiddle.LerpFinger(1f, false);
                    References.LocalRig.rightThumb.LerpFinger(1f, false);

                    References.LocalRig.head.rigTarget.transform.rotation = lockTarget.transform.rotation;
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
                    {
                        gunLocked = false;
                        References.LocalRig.enabled = true;
                    }
                }
            });
        }
        private static float ThrustStroke() => Mathf.Sin(Time.frameCount / 8f);

        private static int intercourseStroke = -1;
        public static void IntercourseNoises()
        {
            const float StrokeFrames = Mathf.PI * 16f;
            int stroke = (int)(Time.frameCount / StrokeFrames);
            float phase = Time.frameCount - stroke * StrokeFrames;
            if (phase < StrokeFrames * 0.75f || stroke == intercourseStroke)
                return;

            intercourseStroke = stroke;

            if (Networking.InRoom)
            {
                References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.All, 64, true, 0.1f);

                if (Manager.GetIndex("Splash Intercourse").enabled)
                    Fun.WaterSplash(References.LocalRig.transform.position, References.LocalRig.transform.rotation);

                RPCProtection();
            }
            else
                References.LocalRig.PlayHandTapLocal(64, true, 999999f);
        }
        public static void IntercourseAll()
        {
            ViewSerialization.OverrideSerialization = () =>
            {
                MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                Vector3 archivePos = References.LocalRig.transform.position;
                Quaternion archiveRot = References.LocalRig.transform.rotation;

                Vector3 archivePosLeft = References.LocalRig.leftHand.rigTarget.position;
                Quaternion archiveRotLeft = References.LocalRig.leftHand.rigTarget.rotation;

                Vector3 archivePosRight = References.LocalRig.rightHand.rigTarget.position;
                Quaternion archiveRotRight = References.LocalRig.rightHand.rigTarget.rotation;

                Quaternion archiveHeadRot = References.LocalRig.head.rigTarget.transform.rotation;

                foreach (NetPlayer Player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    if (!Manager.GetIndex("Reverse Intercourse").enabled)
                    {
                        float stroke = ThrustStroke();
                        References.LocalRig.transform.position = targetRig.transform.position + targetRig.transform.forward * -(0.2f + stroke * 0.1f);
                        References.LocalRig.transform.rotation = targetRig.transform.rotation * Quaternion.Euler(-stroke * 10f, 0f, 0f);

                        References.LocalRig.leftHand.rigTarget.transform.position = targetRig.transform.position + targetRig.transform.right * -0.2f + targetRig.transform.up * -0.4f;
                        References.LocalRig.rightHand.rigTarget.transform.position = targetRig.transform.position + targetRig.transform.right * 0.2f + targetRig.transform.up * -0.4f;

                        References.LocalRig.leftHand.rigTarget.transform.rotation = targetRig.transform.rotation;
                        References.LocalRig.rightHand.rigTarget.transform.rotation = targetRig.transform.rotation;
                    }
                    else
                    {
                        float stroke = ThrustStroke();
                        References.LocalRig.transform.position = targetRig.transform.position + targetRig.transform.forward * (0.2f + stroke * 0.1f);
                        References.LocalRig.transform.rotation = targetRig.transform.rotation * Quaternion.Euler(stroke * 10f, 0f, 0f);

                        References.LocalRig.leftHand.rigTarget.transform.position = targetRig.transform.position + targetRig.transform.right * -0.2f + targetRig.transform.up * -0.4f;
                        References.LocalRig.rightHand.rigTarget.transform.position = targetRig.transform.position + targetRig.transform.right * 0.2f + targetRig.transform.up * -0.4f;

                        References.LocalRig.leftHand.rigTarget.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                        References.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        References.LocalRig.head.rigTarget.transform.rotation = targetRig.transform.rotation;
                    }

                    FixRigHandRotation();

                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                References.LocalRig.transform.position = archivePos;
                References.LocalRig.transform.rotation = archiveRot;

                References.LocalRig.leftHand.rigTarget.position = archivePosLeft;
                References.LocalRig.leftHand.rigTarget.rotation = archiveRotLeft;

                References.LocalRig.rightHand.rigTarget.position = archivePosRight;
                References.LocalRig.rightHand.rigTarget.rotation = archiveRotRight;

                References.LocalRig.head.rigTarget.transform.rotation = archiveHeadRot;

                return false;
            };
        }
        public static void HeadGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    References.LocalRig.enabled = false;

                    if (!Manager.GetIndex("Reverse Intercourse").enabled)
                    {
                        References.LocalRig.transform.position = lockTarget.transform.position + lockTarget.transform.forward * (0.2f + Mathf.Sin(Time.frameCount / 8f) * 0.1f) + lockTarget.transform.up * -0.4f;
                        References.LocalRig.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        References.LocalRig.leftHand.rigTarget.transform.position = lockTarget.transform.position + lockTarget.transform.right * 0.2f + lockTarget.transform.up * -0.4f;
                        References.LocalRig.rightHand.rigTarget.transform.position = lockTarget.transform.position + lockTarget.transform.right * -0.2f + lockTarget.transform.up * -0.4f;

                        References.LocalRig.leftHand.rigTarget.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                        References.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        References.LocalRig.head.rigTarget.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                    }
                    else
                    {
                        References.LocalRig.transform.position = lockTarget.transform.position + lockTarget.transform.forward * (0.2f + Mathf.Sin(Time.frameCount / 8f) * 0.1f) + lockTarget.transform.up * 0.4f;
                        References.LocalRig.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        References.LocalRig.leftHand.rigTarget.transform.position = lockTarget.transform.position + lockTarget.transform.right * 0.2f + lockTarget.transform.up * 0.4f;
                        References.LocalRig.rightHand.rigTarget.transform.position = lockTarget.transform.position + lockTarget.transform.right * -0.2f + lockTarget.transform.up * 0.4f;

                        References.LocalRig.leftHand.rigTarget.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                        References.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        References.LocalRig.head.rigTarget.transform.rotation = Quaternion.Euler(lockTarget.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                    }

                    References.LocalRig.leftIndex.calcT = 0f;
                    References.LocalRig.leftMiddle.calcT = 0f;
                    References.LocalRig.leftThumb.calcT = 0f;

                    References.LocalRig.leftIndex.LerpFinger(1f, false);
                    References.LocalRig.leftMiddle.LerpFinger(1f, false);
                    References.LocalRig.leftThumb.LerpFinger(1f, false);

                    References.LocalRig.rightIndex.calcT = 0f;
                    References.LocalRig.rightMiddle.calcT = 0f;
                    References.LocalRig.rightThumb.calcT = 0f;

                    References.LocalRig.rightIndex.LerpFinger(1f, false);
                    References.LocalRig.rightMiddle.LerpFinger(1f, false);
                    References.LocalRig.rightThumb.LerpFinger(1f, false);

                    FixRigHandRotation();
                    IntercourseNoises();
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
                    {
                        gunLocked = false;
                        References.LocalRig.enabled = true;
                    }
                }
            });
        }
        public static void HeadAll()
        {
            ViewSerialization.OverrideSerialization = () =>
            {
                MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                Vector3 archivePos = References.LocalRig.transform.position;
                Quaternion archiveRot = References.LocalRig.transform.rotation;

                Vector3 archivePosLeft = References.LocalRig.leftHand.rigTarget.position;
                Quaternion archiveRotLeft = References.LocalRig.leftHand.rigTarget.rotation;

                Vector3 archivePosRight = References.LocalRig.rightHand.rigTarget.position;
                Quaternion archiveRotRight = References.LocalRig.rightHand.rigTarget.rotation;

                Quaternion archiveHeadRot = References.LocalRig.head.rigTarget.transform.rotation;

                foreach (NetPlayer Player in ManagerRegistry.NetworkSystem.PlayerListOthers)
                {
                    VRRig targetRig = GetVRRigFromPlayer(Player);

                    if (!Manager.GetIndex("Reverse Intercourse").enabled)
                    {
                        References.LocalRig.transform.position = targetRig.transform.position + targetRig.transform.forward * (0.2f + Mathf.Sin(Time.frameCount / 8f) * 0.1f) + targetRig.transform.up * -0.4f;
                        References.LocalRig.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        References.LocalRig.leftHand.rigTarget.transform.position = targetRig.transform.position + targetRig.transform.right * 0.2f + targetRig.transform.up * -0.4f;
                        References.LocalRig.rightHand.rigTarget.transform.position = targetRig.transform.position + targetRig.transform.right * -0.2f + targetRig.transform.up * -0.4f;

                        References.LocalRig.leftHand.rigTarget.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                        References.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        References.LocalRig.head.rigTarget.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                    }
                    else
                    {
                        References.LocalRig.transform.position = targetRig.transform.position + targetRig.transform.forward * (0.2f + Mathf.Sin(Time.frameCount / 8f) * 0.1f) + targetRig.transform.up * 0.4f;
                        References.LocalRig.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        References.LocalRig.leftHand.rigTarget.transform.position = targetRig.transform.position + targetRig.transform.right * 0.2f + targetRig.transform.up * 0.4f;
                        References.LocalRig.rightHand.rigTarget.transform.position = targetRig.transform.position + targetRig.transform.right * -0.2f + targetRig.transform.up * 0.4f;

                        References.LocalRig.leftHand.rigTarget.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                        References.LocalRig.rightHand.rigTarget.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));

                        References.LocalRig.head.rigTarget.transform.rotation = Quaternion.Euler(targetRig.transform.rotation.eulerAngles + new Vector3(0f, 180f, 0f));
                    }

                    FixRigHandRotation();

                    SendSerialize(References.LocalRig.GetPhotonView(), new RaiseEventOptions { TargetActors = new[] { Player.ActorNumber } });
                }

                RPCProtection();

                References.LocalRig.transform.position = archivePos;
                References.LocalRig.transform.rotation = archiveRot;

                References.LocalRig.leftHand.rigTarget.position = archivePosLeft;
                References.LocalRig.leftHand.rigTarget.rotation = archiveRotLeft;

                References.LocalRig.rightHand.rigTarget.position = archivePosRight;
                References.LocalRig.rightHand.rigTarget.rotation = archiveRotRight;

                References.LocalRig.head.rigTarget.transform.rotation = archiveHeadRot;

                return false;
            };
        }
        public static void SpazHead()
        {
            if (References.LocalRig.enabled)
            {
                References.LocalRig.head.trackingRotationOffset.x = Random.Range(0f, 360f);
                References.LocalRig.head.trackingRotationOffset.y = Random.Range(0f, 360f);
                References.LocalRig.head.trackingRotationOffset.z = Random.Range(0f, 360f);
            }
            else
                References.LocalRig.head.rigTarget.transform.rotation = RandomQuaternion();
        }
        public static void RandomSpazHead()
        {
            if (headspazType)
            {
                SpazHead();
                if (Time.time > headspazDelay)
                {
                    headspazType = false;
                    headspazDelay = Time.time + Random.Range(1000f, 4000f) / 1000f;
                }
            }
            else
            {
                FixHead();
                if (Time.time > headspazDelay)
                {
                    headspazType = true;
                    headspazDelay = Time.time + Random.Range(200f, 1000f) / 1000f;
                }
            }
        }
        public static void EnableSpazHead() =>
            headoffs = References.LocalRig.head.trackingPositionOffset;
        public static void SpazHeadPosition() =>
            References.LocalRig.head.trackingPositionOffset = headoffs + new Vector3(Random.Range(-0.1f, 0.1f), Random.Range(-0.1f, 0.1f), Random.Range(-0.1f, 0.1f));
        public static void FixHeadPosition() =>
            References.LocalRig.head.trackingPositionOffset = headoffs;
        public static void RandomSpazHeadPosition()
        {
            if (headspazType)
            {
                SpazHeadPosition();
                if (Time.time > headspazDelay)
                {
                    headspazType = false;
                    headspazDelay = Time.time + Random.Range(1000f, 4000f) / 1000f;
                }
            }
            else
            {
                FixHeadPosition();
                if (Time.time > headspazDelay)
                {
                    headspazType = true;
                    headspazDelay = Time.time + Random.Range(200f, 1000f) / 1000f;
                }
            }
        }
        public static void LaggyRig()
        {
            References.LocalRig.enabled = false;
            ghostException = true;
            if (Time.time > laggyRigDelay)
            {
                References.LocalRig.enabled = true;
                References.LocalRig.PostTick();
                References.LocalRig.enabled = false;

                laggyRigDelay = Time.time + 0.5f;
            }
        }
        public static void SnappyRig()
        {
            ViewSerialization.OverrideSerialization = () =>
            {
                MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                Vector3 rigPos = References.LocalRig.transform.position;
                References.LocalRig.transform.position = rigPos - (Vector3.up * 16f);
                References.LocalRig.justTeleportedSendsRemaining = 3;
                SendSerialize(References.LocalRig.GetPhotonView());
                References.LocalRig.transform.position = rigPos;
                References.LocalRig.justTeleportedSendsRemaining = 3;
                SendSerialize(References.LocalRig.GetPhotonView());
                RPCProtection();

                return false;
            };
        }
        
        public static void FlashRig()
        {
            ghostException = true;
            if ((Time.frameCount % 2) == 1)
            {
                References.LocalRig.enabled = true;
                References.LocalRig.PostTick();
                References.LocalRig.enabled = false;
            }
            else
                References.LocalRig.transform.position = References.BodyCollider.transform.position - Vector3.up * 99999f;

            References.LocalRig.justTeleportedSendsRemaining = 3;
            SendSerialize(References.LocalRig.GetPhotonView());
        }
        public static void DoubleRig()
        {
            ghostException = true;

            References.LocalRig.enabled = true;
            References.LocalRig.PostTick();
            References.LocalRig.enabled = false;

            Vector3 defaultPos = References.LocalRig.transform.position;

            References.LocalRig.justTeleportedSendsRemaining = 3;
            References.LocalRig.transform.position = References.BodyCollider.transform.position - Vector3.up * 99999f;
            SendSerialize(References.LocalRig.GetPhotonView());

            References.LocalRig.justTeleportedSendsRemaining = 3;
            References.LocalRig.transform.position = defaultPos + References.BodyCollider.transform.right * ((Time.frameCount % 2) == 1 ? 0.5f : -0.5f);
            SendSerialize(References.LocalRig.GetPhotonView());
        }
        public static void DoubleOrbitRig()
        {
            ghostException = true;

            References.LocalRig.enabled = true;
            References.LocalRig.PostTick();
            References.LocalRig.enabled = false;

            Vector3 defaultPos = References.LocalRig.transform.position;

            References.LocalRig.justTeleportedSendsRemaining = 3;
            References.LocalRig.transform.position = References.BodyCollider.transform.position - Vector3.up * 99999f;
            SendSerialize(References.LocalRig.GetPhotonView());

            References.LocalRig.justTeleportedSendsRemaining = 3;
            References.LocalRig.transform.position = defaultPos + ((Time.frameCount % 2) == 1 ? new Vector3(MathF.Cos((float)Time.frameCount / 30), 1, MathF.Sin((float)Time.frameCount / 30)) : Vector3.zero);
            SendSerialize(References.LocalRig.GetPhotonView());
        }
        private class RigDuplicatePose
        {
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 headPosition;
            public Quaternion headRotation;
            public Vector3 leftHandPosition;
            public Quaternion leftHandRotation;
            public Vector3 rightHandPosition;
            public Quaternion rightHandRotation;
        }
        private static readonly List<RigDuplicatePose> duplicatorPoses = new List<RigDuplicatePose>();
        private static bool wasDuplicatorPrimary;
        public static void EnableRigDuplicator()
        {
            duplicatorPoses.Clear();
            wasDuplicatorPrimary = false;
        }
        public static void RigDuplicator()
        {
            ghostException = true;

            VRRig rig = References.LocalRig;
            rig.enabled = true;
            rig.PostTick();
            rig.enabled = false;

            RigDuplicatePose current = new RigDuplicatePose
            {
                position = rig.transform.position,
                rotation = rig.transform.rotation,
                headPosition = rig.head.rigTarget.position,
                headRotation = rig.head.rigTarget.rotation,
                leftHandPosition = rig.leftHand.rigTarget.position,
                leftHandRotation = rig.leftHand.rigTarget.rotation,
                rightHandPosition = rig.rightHand.rigTarget.position,
                rightHandRotation = rig.rightHand.rigTarget.rotation
            };

            if (rightPrimary && !wasDuplicatorPrimary)
                duplicatorPoses.Add(current);
            wasDuplicatorPrimary = rightPrimary;

            RigDuplicatePose target = duplicatorPoses.Count > 0 && Time.frameCount % (duplicatorPoses.Count + 1) < duplicatorPoses.Count
                ? duplicatorPoses[Time.frameCount % (duplicatorPoses.Count + 1)]
                : current;

            rig.enabled = false;
            rig.transform.position = target.position;
            rig.transform.rotation = target.rotation;
            rig.head.rigTarget.position = target.headPosition;
            rig.head.rigTarget.rotation = target.headRotation;
            rig.leftHand.rigTarget.position = target.leftHandPosition;
            rig.leftHand.rigTarget.rotation = target.leftHandRotation;
            rig.rightHand.rigTarget.position = target.rightHandPosition;
            rig.rightHand.rigTarget.rotation = target.rightHandRotation;

            rig.justTeleportedSendsRemaining = 3;
            SendSerialize(rig.GetPhotonView());
        }
        public static void UpdateRig()
        {
            References.LocalRig.enabled = false;
            ghostException = true;
            if (rightPrimary && !wasRightPrimaryPressed)
            {
                References.LocalRig.enabled = true;
                References.LocalRig.PostTick();
                References.LocalRig.enabled = false;
            }

            wasRightPrimaryPressed = rightPrimary;
        }
        public static void SpinHead(string axis)
        {
            if (References.LocalRig.enabled)
            {
                switch (axis.ToLower())
                {
                    case "x":
                        References.LocalRig.head.trackingRotationOffset.x += Fun.headSpinSpeed * Time.deltaTime;
                        break;
                    case "y":
                        References.LocalRig.head.trackingRotationOffset.y += Fun.headSpinSpeed * Time.deltaTime;
                        break;
                    case "z":
                        References.LocalRig.head.trackingRotationOffset.z += Fun.headSpinSpeed * Time.deltaTime;
                        break;
                    default:
                        return;
                }
            }
            else
            {
                switch (axis.ToLower())
                {
                    case "x":
                        References.LocalRig.head.rigTarget.transform.rotation = Quaternion.Euler(References.LocalRig.head.rigTarget.transform.rotation.eulerAngles + new Vector3(Fun.headSpinSpeed, 0f, 0f));
                        break;
                    case "y":
                        References.LocalRig.head.rigTarget.transform.rotation = Quaternion.Euler(References.LocalRig.head.rigTarget.transform.rotation.eulerAngles + new Vector3(0f, Fun.headSpinSpeed, 0f));
                        break;
                    case "z":
                        References.LocalRig.head.rigTarget.transform.rotation = Quaternion.Euler(References.LocalRig.head.rigTarget.transform.rotation.eulerAngles + new Vector3(0f, 0f, Fun.headSpinSpeed));
                        break;
                    default:
                        return;
                }
            }
        }
        public static void FixHead()
        {
            References.LocalRig.head.trackingRotationOffset.x = 0f;
            References.LocalRig.head.trackingRotationOffset.y = 0f;
            References.LocalRig.head.trackingRotationOffset.z = 0f;
        }
        public static void SpazHead(string axis)
        {
            int offset = Random.Range(0, 360);
            switch (axis.ToLower())
            {
                case "x":
                    References.LocalRig.head.trackingRotationOffset.x = offset;
                    break;
                case "y":
                    References.LocalRig.head.trackingRotationOffset.y = offset;
                    break;
                case "z":
                    References.LocalRig.head.trackingRotationOffset.z = offset;
                    break;
                default:
                    return;
            }
        }

        public static float headspazDelay;
        public static bool headspazType;
        private static Vector3 headoffs = Vector3.zero;
        public static float laggyRigDelay;
        public static bool wasRightPrimaryPressed;
        private static void ChaseWeepingAngelPrey(VRRig prey)
        {
            Transform rig = References.LocalRig.transform;
            Vector3 goal = prey.transform.position;
            float distance = Vector3.Distance(rig.position, goal);
            if (distance > 1f)
                rig.position = Vector3.MoveTowards(rig.position, goal, Mathf.Min(Movement.FlySpeed / 2f * Time.deltaTime, distance - 1f));

            Vector3 facing = goal - rig.position;
            facing.y = 0f;
            if (facing.sqrMagnitude > 0.0001f) rig.rotation = Quaternion.LookRotation(facing);

            References.LocalRig.head.rigTarget.transform.rotation = rig.rotation;
            References.LocalRig.leftHand.rigTarget.transform.position = rig.position + rig.forward * 0.5f - rig.right * 0.3f + rig.up * 0.2f;
            References.LocalRig.rightHand.rigTarget.transform.position = rig.position + rig.forward * 0.5f + rig.right * 0.3f + rig.up * 0.2f;
            References.LocalRig.leftHand.rigTarget.transform.rotation = rig.rotation;
            References.LocalRig.rightHand.rigTarget.transform.rotation = rig.rotation;
            FixRigHandRotation();
        }
        private static bool IsWatching(VRRig rig)
        {
            Transform eyes = rig.headMesh.transform;
            Vector3 head = References.LocalRig.headMesh.transform.position;
            Vector3 direction = head - eyes.position;
            if (Vector3.Angle(eyes.forward, direction) > 45f) return false;

            Vector3 offset = direction.normalized * Mathf.Min(0.25f, direction.magnitude * 0.25f);
            return !Physics.Linecast(eyes.position + offset, head - offset, GTPlayer.LocomotionEnabledLayers);
        }
        public static void FixRigHandRotation()
        {
            References.LocalRig.leftHand.rigTarget.transform.rotation *= Quaternion.Euler(References.LocalRig.leftHand.trackingRotationOffset);
            References.LocalRig.rightHand.rigTarget.transform.rotation *= Quaternion.Euler(References.LocalRig.rightHand.trackingRotationOffset);
        }
        public static Vector3 offsetLH = Vector3.zero;
        public static Vector3 offsetRH = Vector3.zero;
        public static Vector3 offsetH = Vector3.zero;
        private static Vector3 headPos = Vector3.zero;
        private static Vector3 headRot = Vector3.zero;
        private static Vector3 handPos_L = Vector3.zero;
        private static Vector3 handRot_L = Vector3.zero;
        private static Vector3 handPos_R = Vector3.zero;
        private static Vector3 handRot_R = Vector3.zero;
        private static bool hasAdded;
        public static float beesDelay;
        private static Quaternion? vrrigJoystickRot;
        private static Quaternion? bodyJoystickRot;
        static bool flipping;
        static float flipStart;
        static Quaternion flipFrom;
        static Vector3 flipAxis;
        const float flipDuration = 1f;
        public static void Rotate(Quaternion rot) =>
            References.LocalRig.transform.rotation = rot;
        public static void RigPose(float pitch, float roll) =>
            References.HeadCollider.transform.rotation = Quaternion.Euler(pitch, References.HeadCollider.transform.rotation.eulerAngles.y, roll);

        public static GameObject recBodyRotary;

    }

    public static class Ragdoll
    {
        private const string RagdollBundleUrl = "https://tianjo.cc/goldentrophy/RagdollMod/raw/branch/master/Resources/ragdoll";
        private const string RagdollModuleName = "Ragdoll Rig";
        private static string RagdollBundlePath => System.IO.Path.Combine(PluginInfo.BaseDirectory, "ragdoll");
        private static AssetBundle ragdollBundle;
        private static GameObject ragdollPrefab, ragdollRoot, ragdollUI, ragdollAudio;
        private static Transform ragdollBody, ragdollHead, ragdollLeftHand, ragdollRightHand, ragdollTurnParent;
        private static Quaternion ragdollTurnRotation;
        private static Vector3 ragdollForward;
        private static VRRig ragdollRig;
        private static bool ragdollWasEnabled, ragdollPressed;
        private static Coroutine ragdollUICoroutine;
        private static iiMenu.Libraries.Audio.Voices.Clip ragdollVoiceClip;
        private static float ragdollSoundEnd;
        private static readonly List<(Transform item, Transform parent, Vector3 position, Quaternion rotation)> ragdollCosmetics = new List<(Transform item, Transform parent, Vector3 position, Quaternion rotation)>();
        private static readonly List<(GameObject item, bool active)> ragdollShoulders = new List<(GameObject item, bool active)>();
        private static readonly List<GameObject> ragdollMirrorParts = new List<GameObject>();
        private static readonly List<Renderer> ragdollHiddenRenderers = new List<Renderer>();
        private static GameObject ragdollFace;
        private static int ragdollFaceLayer;

        private static bool RagdollButtonHeld => rightJoystickClick ||
            (Keyboard.current != null && Keyboard.current.bKey.isPressed);

        public static void EnableRagdollRig()
        {
            ragdollPressed = RagdollButtonHeld;
            if (ragdollBundle != null) return;

            bool downloaded = Libraries.Core.AssetBundleLoader.IsDownloaded(RagdollBundlePath);
            if (!downloaded)
                Manager.GetIndex(RagdollModuleName).SetEnabled(false);

            Libraries.Core.AssetBundleLoader.Ensure(RagdollBundleUrl, RagdollBundlePath, "Ragdoll assets", OnRagdollBundle, 120, ValidateRagdoll);
        }

        private static void OnRagdollBundle(AssetBundle bundle)
        {
            if (bundle == null)
            {
                Manager.GetIndex(RagdollModuleName).SetEnabled(false);
                Notifications.SendFormat("red", "RAGDOLL", "Could not load the download. Enable Ragdoll Rig to retry.");
                Frontend.Core.ReloadMenu();
                return;
            }

            ragdollBundle = bundle;
            ragdollPrefab = bundle.LoadAsset<GameObject>("ragdoll");
            ragdollPressed = RagdollButtonHeld;
            Manager.GetIndex(RagdollModuleName).SetEnabled(true);
            Notifications.SendFormat("green", "RAGDOLL", "Ready! Click the right joystick or press keyboard B to ragdoll.");
            Frontend.Core.ReloadMenu();
        }

        private static bool ValidateRagdoll(AssetBundle bundle)
        {
            GameObject prefab = bundle.LoadAsset<GameObject>("ragdoll");
            Transform body = prefab != null ? prefab.transform.Find("Stand/Gorilla Rig/body") : null;
            return body != null && body.GetComponent<Rigidbody>() != null &&
                body.Find("head") != null &&
                body.Find("shoulder.L/upper_arm.L/forearm.L/hand.L") != null &&
                body.Find("shoulder.R/upper_arm.R/forearm.R/hand.R") != null;
        }

        public static void RagdollRig()
        {
            if (References.Player == null || References.LocalRig == null)
            {
                StopRagdoll();
                return;
            }
            if (ragdollBundle == null)
            {
                EnableRagdollRig();
                return;
            }
            bool pressed = RagdollButtonHeld;
            if (pressed && !ragdollPressed)
            {
                if (ragdollRoot != null) StopRagdoll();
                else
                {
                    try { StartRagdoll(); }
                    catch (System.Exception exception)
                    {
                        StopRagdoll();
                        Logs.LogError("Could not start ragdoll: " + exception);
                        Notifications.SendFormat("red", "RAGDOLL", "Could not start the ragdoll. See the log for details.");
                    }
                }
            }
            ragdollPressed = pressed;
            if (ragdollRoot == null) return;
            if (ragdollRig != References.LocalRig)
            {
                StopRagdoll();
                return;
            }
            if (ragdollSoundEnd > 0 && Time.time >= ragdollSoundEnd)
            {
                StopRagdollVoice();
                ragdollSoundEnd = 0;
            }
            FollowRagdoll();
        }

        // The headset does not draw this layer, only the PC camera does. Hats keep their mirror copy in the override list.
        public static void ShowMirrorParts(List<GameObject> shown)
        {
            foreach (GameObject cosmetic in References.LocalRig.cosmetics.Concat(References.LocalRig.overrideCosmetics))
            {
                if (cosmetic == null || !cosmetic.activeSelf)
                    continue;

                foreach (Transform part in cosmetic.GetComponentsInChildren<Transform>(true))
                    if (part.gameObject.layer == (int)UnityLayer.MirrorOnly)
                    {
                        shown.Add(part.gameObject);
                        part.gameObject.layer = (int)UnityLayer.Default;
                    }
            }
        }

        // The game's option to hide hats in first person stays on the renderers after they are moved to the head
        public static void ShowHiddenRenderers(GameObject cosmetic, List<Renderer> shown)
        {
            foreach (Renderer renderer in cosmetic.GetComponentsInChildren<Renderer>(true))
                if (renderer.forceRenderingOff)
                {
                    shown.Add(renderer);
                    renderer.forceRenderingOff = false;
                }
        }

        public static void HideRenderers(List<Renderer> shown)
        {
            foreach (Renderer renderer in shown)
                if (renderer != null) renderer.forceRenderingOff = true;

            shown.Clear();
        }

        public static void HideMirrorParts(List<GameObject> shown)
        {
            foreach (GameObject part in shown)
                if (part != null) part.layer = (int)UnityLayer.MirrorOnly;

            shown.Clear();
        }

        private static void StartRagdoll(bool quiet = false)
        {
            if (!References.LocalRig.enabled)
            {
                Notifications.SendFormat("red", "RAGDOLL", "Stop the active rig mod or emote before ragdolling.");
                return;
            }
            ragdollRig = References.LocalRig;
            ragdollWasEnabled = ragdollRig.enabled;
            ragdollRoot = Object.Instantiate(ragdollPrefab);
            ragdollBody = ragdollRoot.transform.Find("Stand/Gorilla Rig/body");
            ragdollHead = ragdollBody.Find("head");
            ragdollLeftHand = ragdollBody.Find("shoulder.L/upper_arm.L/forearm.L/hand.L");
            ragdollRightHand = ragdollBody.Find("shoulder.R/upper_arm.R/forearm.R/hand.R");
            Transform bodyPivot = ragdollRig.transform.Find("rig/body_pivot");
            ragdollBody.SetPositionAndRotation(bodyPivot.position, bodyPivot.rotation);
            ragdollLeftHand.SetPositionAndRotation(ragdollRig.leftHand.rigTarget.position, ragdollRig.leftHand.rigTarget.rotation);
            ragdollRightHand.SetPositionAndRotation(ragdollRig.rightHand.rigTarget.position, ragdollRig.rightHand.rigTarget.rotation);
            ragdollHead.rotation = References.HeadCollider.transform.rotation;
            int ragdollLayer = References.PhysicsLayer;
            foreach (Collider collider in ragdollRoot.GetComponentsInChildren<Collider>())
                collider.gameObject.layer = ragdollLayer;
            foreach (Rigidbody body in ragdollRoot.GetComponentsInChildren<Rigidbody>())
            {
                body.linearVelocity = References.Rigidbody.linearVelocity;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }
            ragdollLeftHand.GetComponent<Rigidbody>().linearVelocity = References.Player.LeftHand.velocityTracker.GetAverageVelocity(true, 0);
            ragdollRightHand.GetComponent<Rigidbody>().linearVelocity = References.Player.RightHand.velocityTracker.GetAverageVelocity(true, 0);
            var mesh = ragdollRoot.transform.Find("Stand/Mesh")?.GetComponent<Renderer>();
            if (mesh != null) mesh.renderingLayerMask = 0;
            ragdollForward = ragdollRoot.transform.forward;
            ragdollTurnParent = References.Player.GetControllerTransform(false).parent;
            ragdollTurnRotation = ragdollTurnParent.localRotation;
            ragdollTurnParent.rotation *= Quaternion.Euler(0, 180, 0);
            ragdollRig.enabled = false;
            foreach (string side in new[] { "Left", "Right" })
            {
                var item = ragdollRig.transform.Find("rig/body_pivot/TransferrableItem" + side + "Shoulder");
                if (item == null) continue;
                ragdollShoulders.Add((item.gameObject, item.gameObject.activeSelf));
                item.gameObject.SetActive(false);
            }
            ragdollFace = ragdollRig.transform.Find("rig/head/gorillaface")?.gameObject;
            if (ragdollFace != null)
            {
                ragdollFaceLayer = ragdollFace.layer;
                ragdollFace.layer = 0;
            }
            Transform headCosmetics = ragdollRig.mainCamera.transform.Find("HeadCosmetics");
            foreach (GameObject cosmetic in ragdollRig.cosmetics)
            {
                if (cosmetic == null || !cosmetic.activeSelf || cosmetic.transform.parent != headCosmetics) continue;
                Transform item = cosmetic.transform;
                ragdollCosmetics.Add((item, item.parent, item.localPosition, item.localRotation));
                item.SetParent(ragdollRig.headMesh.transform, false);
                item.localPosition += new Vector3(0, 0.1333f, 0.1f);
                ShowHiddenRenderers(cosmetic, ragdollHiddenRenderers);
            }
            ShowMirrorParts(ragdollMirrorParts);
            ragdollUICoroutine = iiMenu.Libraries.Core.Coroutines.instance.StartCoroutine(ShowRagdollUI());
            AudioClip sound = quiet ? null : ragdollBundle.LoadAsset<AudioClip>("GMOD-Net");
            if (sound != null)
            {
                ragdollAudio = new GameObject("iiMenu_RagdollAudio");
                var source = ragdollAudio.AddComponent<AudioSource>();
                source.spatialBlend = 0;
                source.clip = sound;
                source.volume = 0.5f;
                source.Play();
                StopRagdollVoice();
                ragdollVoiceClip = Manager.GetIndex("Disable Networked Ragdoll Sounds").enabled ? null : iiMenu.Libraries.Audio.Voices.Get().AudioClip(sound);
                if (ragdollVoiceClip != null)
                    ragdollVoiceClip.PlaysLocally = true;
                ragdollSoundEnd = Time.time + sound.length;
            }
        }

        public static void PrepareFall()
        {
            if (ragdollBundle != null) return;
            Libraries.Core.AssetBundleLoader.Ensure(RagdollBundleUrl, RagdollBundlePath, "Ragdoll assets", bundle =>
            {
                if (bundle == null || ragdollBundle != null) return;
                ragdollBundle = bundle;
                ragdollPrefab = bundle.LoadAsset<GameObject>("ragdoll");
            }, 120, ValidateRagdoll);
        }

        // Falls over for a moment without the Ragdoll Rig mod, and without playing anything into the microphone
        public static void Fall(float seconds)
        {
            if (ragdollBundle == null || ragdollRoot != null || References.Player == null || References.LocalRig == null || !References.LocalRig.enabled) return;
            iiMenu.Libraries.Core.Coroutines.instance.StartCoroutine(FallFor(seconds));
        }

        private static System.Collections.IEnumerator FallFor(float seconds)
        {
            try { StartRagdoll(true); }
            catch (System.Exception exception)
            {
                StopRagdoll();
                Logs.LogError("Could not start ragdoll: " + exception);
                yield break;
            }
            GameObject mine = ragdollRoot;
            float end = Time.time + seconds;
            while (mine != null && ragdollRoot == mine && Time.time < end && ragdollRig != null && ragdollRig == References.LocalRig)
            {
                FollowRagdoll();
                yield return null;
            }
            if (mine != null && ragdollRoot == mine) StopRagdoll();
        }

        private static System.Collections.IEnumerator ShowRagdollUI()
        {
            GameObject prefab = ragdollBundle.LoadAsset<GameObject>("UI");
            if (prefab == null || References.MainCamera == null) yield break;
            ragdollUI = Object.Instantiate(prefab, References.MainCamera.transform, false);
            ragdollUI.transform.localPosition = Vector3.zero;
            ragdollUI.transform.localRotation = Quaternion.identity;
            foreach (var text in ragdollUI.GetComponentsInChildren<UnityEngine.UI.Text>())
                if (text.name == "Name" || text.name == "Shadow") text.text = PhotonNetwork.NickName;
            var cube = ragdollUI.transform.Find("Cube")?.GetComponent<Renderer>();
            if (cube != null) OwnedAssets.Track(ragdollUI, cube.material);
            float end = Time.time + 5f;
            while (ragdollUI != null && Time.time < end)
            {
                if (cube != null)
                    cube.material.color = new Color(0.898f, 0.227f, 0.129f, 0.15f * (end - Time.time) / 5f);
                yield return null;
            }
            if (cube != null) cube.material.color = Color.clear;
            yield return new WaitForSeconds(5);
            Object.Destroy(ragdollUI);
            ragdollUI = null;
            ragdollUICoroutine = null;
        }

        private static Vector3 RagdollWorldToPlayer(Vector3 world) =>
            world - References.BodyCollider.transform.position + References.Tagger.transform.position;

        private static void FollowRagdoll()
        {
            if (ragdollRoot == null || ragdollRig == null || References.Player == null) return;
            References.Player.TeleportTo(RagdollWorldToPlayer(ragdollBody.position + ragdollForward * 2f + Vector3.up * 2f),
                References.Player.transform.rotation);
            References.Rigidbody.linearVelocity = Vector3.zero;
            References.LeftHand.position = References.BodyCollider.transform.position;
            References.RightHand.position = References.BodyCollider.transform.position;
            ragdollRig.enabled = false;
            ragdollRig.transform.SetPositionAndRotation(ragdollBody.position, ragdollBody.rotation);
            ragdollRig.leftHand.rigTarget.SetPositionAndRotation(ragdollLeftHand.position, ragdollLeftHand.rotation);
            ragdollRig.rightHand.rigTarget.SetPositionAndRotation(ragdollRightHand.position, ragdollRightHand.rotation);
            ragdollRig.head.rigTarget.rotation = ragdollHead.rotation;
        }

        [HarmonyLib.HarmonyPatch(typeof(PhotonNetwork), nameof(PhotonNetwork.RunViewUpdate))]
        private static class RagdollSerialization
        {
            private static void Prefix()
            {
                if (ragdollRoot == null || ragdollRig == null) return;
                ragdollRig.transform.SetPositionAndRotation(ragdollBody.position + ragdollBody.up * 0.375f,
                    Quaternion.Euler(0, ragdollBody.eulerAngles.y, 0));
                ragdollRig.leftHand.rigTarget.SetPositionAndRotation(ragdollLeftHand.position, ragdollLeftHand.rotation * Quaternion.Euler(0, 0, 75));
                ragdollRig.rightHand.rigTarget.SetPositionAndRotation(ragdollRightHand.position, ragdollRightHand.rotation * Quaternion.Euler(180, 0, -75));
            }
            private static void Postfix() => FollowRagdoll();
        }

        private static void StopRagdollVoice()
        {
            if (ragdollVoiceClip == null) return;
            iiMenu.Libraries.Audio.Voices.Get().StopAudioClip(ragdollVoiceClip);
            ragdollVoiceClip = null;
        }

        private static void StopRagdoll()
        {
            if (ragdollUICoroutine != null)
                iiMenu.Libraries.Core.Coroutines.instance.StopCoroutine(ragdollUICoroutine);
            ragdollUICoroutine = null;
            Object.Destroy(ragdollUI);
            Object.Destroy(ragdollAudio);
            ragdollUI = ragdollAudio = null;
            if (ragdollTurnParent != null) ragdollTurnParent.localRotation = ragdollTurnRotation;
            ragdollTurnParent = null;
            if (ragdollRoot != null && References.Player != null && ragdollBody != null)
                References.Player.TeleportTo(RagdollWorldToPlayer(ragdollBody.position), References.Player.transform.rotation);
            foreach (var saved in ragdollCosmetics)
            {
                if (saved.item == null) continue;
                saved.item.SetParent(saved.parent, false);
                saved.item.localPosition = saved.position;
                saved.item.localRotation = saved.rotation;
            }
            ragdollCosmetics.Clear();
            HideMirrorParts(ragdollMirrorParts);
            HideRenderers(ragdollHiddenRenderers);
            foreach (var saved in ragdollShoulders)
                if (saved.item != null) saved.item.SetActive(saved.active);
            ragdollShoulders.Clear();
            if (ragdollFace != null) ragdollFace.layer = ragdollFaceLayer;
            ragdollFace = null;
            if (ragdollRig != null) ragdollRig.enabled = ragdollWasEnabled;
            ragdollRig = null;
            Object.Destroy(ragdollRoot);
            ragdollRoot = null;
            ragdollBody = ragdollHead = ragdollLeftHand = ragdollRightHand = null;
            ragdollSoundEnd = 0;
            StopRagdollVoice();
        }

        public static void DisableRagdollRig()
        {
            Libraries.Core.AssetBundleLoader.Forget(RagdollBundlePath);
            ragdollPressed = false;
            StopRagdoll();
        }
    }
}
