/*
 * ii's Stupid Menu  Modules/Classes/LucyGhost.cs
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

using iiMenu.Modules.Classes.Body;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Categories;
using iiMenu.Patches.Events;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Controls.Controllers;
using ChaseState = HalloweenGhostChaser.ChaseState;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes
{
    /// <summary>
    /// Makes you Lucy. A copy of the game's own ghost goes through the same states as the real one, with you in place of
    /// its path finding, and your rig takes its pose for everyone else.
    /// </summary>
    public static class LucyGhost
    {
        public const string Name = "Become Lucy";

        private const float FootingRange = 5f;
        private const float MaxPitch = 45f;
        private const float SummonedSpeed = 3f;
        private const float HideInterval = 0.5f;

        private static readonly Quaternion BoneSpace = Quaternion.Euler(270f, 0f, 0f);

        public static bool Enabled { get; private set; }

        /// <summary>True while Lucy moves you instead of your hands.</summary>
        public static bool Floating => Enabled && ghost != null && state != ChaseState.Dormant;

        private static HalloweenGhostChaser source;
        private static HalloweenGhostChaser ghost;
        private static GameObject holder, root;
        private static AudioSource bells, creaks;
        private static AudioClip creakLoop;
        private static Material material;
        private static float eyeHeight;

        private static ChaseState state;
        private static float stateStarted, riseYaw;
        private static VRRig grabbed;
        private static bool native, wasInRoom, wasBlue, wasRed, warned;

        private static readonly List<Renderer> found = new List<Renderer>(), hidden = new List<Renderer>();
        private static float nextHide;

        public static void Enable()
        {
            foreach (string other in new[] { "Human Rig", "Mech" })
                if (Manager.GetIndex(other).enabled)
                    Manager.Toggle(other);

            Enabled = true;
            warned = wasInRoom = false;
            wasBlue = wasRed = true;
            if (!HumanRig.InVR)
                Categories.Movement.StartLook();
        }

        public static void Disable()
        {
            if (ghost != null)
                Change(ChaseState.Dormant);
            Enabled = false;

            Object.Destroy(holder);
            Object.Destroy(root);
            Object.Destroy(material);
            Object.Destroy(creakLoop);
            ghost = null;

            if (References.LocalRig == null) return;
            References.LocalRig.justTeleportedSendsRemaining = 3;
            GorillaIK.playerIK?.ResetIKData();
            Rig.EnableRig();

            if (!HumanRig.InVR && !Manager.GetIndex("WASD Fly").enabled)
                References.Player.GetControllerTransform(false).parent.rotation = Quaternion.identity;
        }

        public static void Update()
        {
            bool inRoom = Core.Networking.InRoom;
            if (wasInRoom && !inRoom)
            {
                Manager.Toggle(Name);
                return;
            }
            wasInRoom = inRoom;

            if (References.LocalRig == null || ghost == null && !Create()) return;

            if (creakLoop == null)
            {
                if (new[] { ghost.gong, ghost.defaultLaugh, ghost.deepLaugh, creaks.clip }.Any(clip => clip.loadState == AudioDataLoadState.Loading)) return;
                Loop();
                Change(ChaseState.InitialRise);
            }

            bool blue = menu == null && rightPrimary, red = menu == null && leftPrimary;
            if (red && !wasRed)
            {
                Change(ChaseState.Dormant);
                Change(ChaseState.Gong);
            }
            else if (blue && !wasBlue)
                Change(state == ChaseState.Dormant ? ChaseState.InitialRise : ChaseState.Dormant);
            wasBlue = blue;
            wasRed = red;

            Advance();
            Animate();
            Show();
        }

        private static bool Create()
        {
            if (source == null)
                source = GameObj.GetAllType<HalloweenGhostChaser>().FirstOrDefault(chaser => chaser != null && chaser.ghostBody != null);
            if (source == null)
            {
                if (!warned)
                    Notifications.SendFormat("red", "ERROR", "Lucy is not loaded.");
                warned = true;
                return false;
            }

            // Nothing in here ever wakes up, so the copy never joins the network. Only its body is taken out.
            holder = new GameObject("iiMenu_LucyHolder");
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
            ghost = Object.Instantiate(source.gameObject, holder.transform).GetComponent<HalloweenGhostChaser>();

            root = new GameObject("iiMenu_Lucy");
            Object.DontDestroyOnLoad(root);
            ghost.ghostBody.SetActive(false);
            ghost.ghostBody.transform.SetParent(root.transform, false);
            eyeHeight = ghost.skullTransform.localPosition.z;

            material = new Material(source.ghostMaterial);
            foreach (Renderer renderer in ghost.ghostBody.GetComponentsInChildren<Renderer>(true))
                if (renderer.sharedMaterial == source.ghostMaterial)
                    renderer.sharedMaterial = material;
            ghost.ghostMaterial = material;

            // You look out of the skull. Mirrors and cameras still show it.
            ghost.skullTransform.gameObject.layer = (int)UnityLayer.MirrorOnly;

            creaks = ghost.ghostBody.GetComponent<AudioSource>();
            bells = ghost.skullTransform.gameObject.AddComponent<AudioSource>();
            bells.playOnAwake = false;
            bells.outputAudioMixerGroup = ghost.laugh.outputAudioMixerGroup;
            bells.spatialBlend = ghost.laugh.spatialBlend;
            bells.minDistance = ghost.laugh.minDistance;
            bells.maxDistance = ghost.laugh.maxDistance;
            bells.rolloffMode = ghost.laugh.rolloffMode;
            bells.SetCustomCurve(AudioSourceCurveType.CustomRolloff, ghost.laugh.GetCustomCurve(AudioSourceCurveType.CustomRolloff));

            foreach (AudioClip clip in new[] { ghost.gong, ghost.defaultLaugh, ghost.deepLaugh, creaks.clip })
                clip.LoadAudioData();

            state = ChaseState.Dormant;
            return true;
        }

        // The game skips the ends of this sound. Cut to that part it loops the same way for you and in your microphone.
        private static void Loop()
        {
            SmoothLoop loop = ghost.ghostBody.GetComponent<SmoothLoop>();
            AudioClip clip = creaks.clip;
            int start = (int)(loop.loopStart * clip.frequency), length = (int)(clip.samples * loop.loopEnd) - start;
            float[] samples = new float[length * clip.channels];
            clip.GetData(samples, start);

            int rate = Voices.Instance?.OutputRate ?? 48000;
            samples = Voices.Resample(samples, clip.frequency, rate, clip.channels);
            creakLoop = AudioClip.Create(clip.name, samples.Length / clip.channels, clip.channels, rate, false);
            creakLoop.SetData(samples, 0);
            creaks.clip = creakLoop;
            Object.DestroyImmediate(loop);
        }

        private static void Advance()
        {
            float passed = Time.time - stateStarted;
            switch (state)
            {
                case ChaseState.Gong when passed > ghost.gongDuration:
                    Change(ChaseState.InitialRise);
                    break;
                case ChaseState.InitialRise when passed > ghost.totalTimeToRise:
                    Change(ChaseState.Chasing);
                    break;
                case ChaseState.Chasing:
                    VRRig caught = Players.ActiveRigs.FirstOrDefault(rig => !rig.IsLocal() &&
                        (rig.head.rigTarget.position - ghost.ghostBody.transform.position).sqrMagnitude < ghost.catchDistance * ghost.catchDistance);
                    if (caught == null) break;
                    grabbed = caught;
                    Change(ChaseState.Grabbing);
                    break;
                case ChaseState.Grabbing when passed > ghost.grabDuration || !Players.IsActiveRig(grabbed):
                    Change(ChaseState.Dormant);
                    break;
            }
        }

        private static void Change(ChaseState next)
        {
            state = next;
            stateStarted = Time.time;
            Transform body = ghost.ghostBody.transform;

            switch (next)
            {
                case ChaseState.Dormant:
                    foreach (AudioSource sound in new[] { ghost.laugh, bells, creaks })
                        SharedSounds.Share(sound, null);
                    body.gameObject.SetActive(false);
                    ghost.isSummoned = false;
                    ghost.SetGhostColor(ghost.defaultColor);
                    ghost.SetInitialRotations();
                    ghost.nextHeadAngleTime = ghost.lastSpeedIncreased = ghost.currentSpeed = 0f;
                    grabbed = null;
                    Release();
                    break;
                case ChaseState.Gong:
                    Appear();
                    ghost.isSummoned = true;
                    Play(bells, ghost.gong, 1f);
                    break;
                case ChaseState.InitialRise:
                    Appear();
                    ghost.currentSpeed = ghost.isSummoned ? SummonedSpeed : 0f;
                    bells.volume = 0.25f;
                    Laugh();
                    ghost.SetGhostColor(ghost.isSummoned ? ghost.summonedColor : ghost.defaultColor);
                    ghost.SetInitialRotations();
                    break;
                case ChaseState.Grabbing:
                    Laugh();
                    ghost.leftArm.localEulerAngles = ghost.leftArmGrabbingLocal;
                    ghost.rightArm.localEulerAngles = ghost.rightArmGrabbingLocal;
                    ghost.leftHand.localEulerAngles = ghost.leftHandGrabbingLocal;
                    ghost.rightHand.localEulerAngles = ghost.rightHandGrabbingLocal;
                    body.localPosition = ghost.ghostOffsetGrabbingLocal;
                    body.localEulerAngles = ghost.ghostGrabbingEulerRotation;

                    root.transform.SetPositionAndRotation(grabbed.transform.position, grabbed.transform.rotation);
                    LocalPlayer.TeleportPlayer(References.BodyCollider.transform.position + Eyes - References.HeadCollider.transform.position);
                    LocalPlayer.SetRotation(root.transform.eulerAngles.y + 180f);
                    break;
            }
        }

        private static Vector3 Eyes => ghost.ghostBody.transform.position + Vector3.up * eyeHeight;

        private static void Appear()
        {
            if (ghost.ghostBody.activeSelf) return;
            riseYaw = References.HeadCollider.transform.eulerAngles.y;
            nextHide = 0f;
            native = IsNative;
            References.LocalRig.justTeleportedSendsRemaining = 3;
            EquipmentInteractor.instance.ForceStopClimbing();
            References.Player.SetGravityOverride(root, _ => { });
            Place();
            ghost.ghostBody.SetActive(true);
            ShareCreaks();
        }

        private static void Release()
        {
            References.Player?.UnsetGravityOverride(root);
            foreach (Renderer renderer in hidden)
                if (renderer != null)
                    renderer.forceRenderingOff = false;
            hidden.Clear();

            LucyChaser.enabled = false;
            if (native && IsNative)
                source.currentState = ChaseState.Dormant;
            native = false;
            if (References.LocalRig != null)
                References.LocalRig.justTeleportedSendsRemaining = 3;
        }

        private static void Laugh() => Play(ghost.laugh, ghost.isSummoned ? ghost.deepLaugh : ghost.defaultLaugh, 0.25f);

        private static void Play(AudioSource sound, AudioClip clip, float volume)
        {
            sound.clip = clip;
            sound.volume = volume;
            sound.Play();
            SharedSounds.Share(sound, native ? null : Name);
        }

        private static void ShareCreaks()
        {
            creaks.Play();
            SharedSounds.Share(creaks, native ? null : Name);
        }

        // During the event the master client owns the real ghost, so everyone can see and hear that one instead of your rig.
        private static bool IsNative => source != null && source.gameObject.activeInHierarchy && Core.Networking.InRoom && source.IsMine;

        private static void Animate()
        {
            if (state == ChaseState.Dormant) return;

            Move();
            Place();
            if (state == ChaseState.Chasing)
                ghost.MoveBodyShared();
            if (state != ChaseState.Gong)
                ghost.MoveHead();
        }

        private static void Move()
        {
            if (!HumanRig.InVR)
                Categories.Movement.WASDLook();

            Transform head = References.HeadCollider.transform;
            if (state == ChaseState.Grabbing)
            {
                root.transform.SetPositionAndRotation(grabbed.transform.position, grabbed.transform.rotation);
                References.Rigidbody.linearVelocity = Vector3.ClampMagnitude((Eyes - head.position) * 15f, 10f);
                return;
            }

            Vector3 way = Vector3.zero;
            if (state == ChaseState.Chasing)
            {
                if (Time.time > ghost.lastSpeedIncreased + ghost.velocityIncreaseTime)
                {
                    ghost.lastSpeedIncreased = Time.time;
                    ghost.currentSpeed += ghost.velocityStep;
                }
                Vector2 input = Steer();
                way = head.forward * input.y + head.right * input.x;

                Vector3 angles = Quaternion.LookRotation(way == Vector3.zero ? head.forward : way).eulerAngles;
                if (Mathf.Abs(angles.x) > MaxPitch)
                    angles.x = 0f;
                root.transform.eulerAngles = angles;
            }
            else
                root.transform.eulerAngles = new Vector3(0f, riseYaw, 0f);

            Vector3 velocity = way.normalized * ghost.currentSpeed;
            if (Physics.Raycast(Center, Vector3.down, out RaycastHit ground, FootingRange, References.Player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore) && ground.distance < ghost.heightAboveNavmesh)
                velocity.y = Mathf.Max(velocity.y, (ghost.heightAboveNavmesh - ground.distance) * 15f);
            References.Rigidbody.linearVelocity = velocity;
        }

        private static Vector2 Steer()
        {
            if (menu != null) return Vector2.zero;
            if (leftJoystick.magnitude > 0.3f && (HumanRig.InVR || GamepadActive)) return leftJoystick;

            Vector2 input = Vector2.zero;
            if (UnityInput.GetKey(Key.A)) input.x -= 1f;
            if (UnityInput.GetKey(Key.D)) input.x += 1f;
            if (UnityInput.GetKey(Key.S)) input.y -= 1f;
            if (UnityInput.GetKey(Key.W)) input.y += 1f;
            return input;
        }

        private static Vector3 Center => References.HeadCollider.transform.position + Vector3.down * eyeHeight;

        private static void Place()
        {
            if (state == ChaseState.Grabbing) return;

            float under = state == ChaseState.Gong ? 1f : state == ChaseState.InitialRise ? 1f - Mathf.Clamp01((Time.time - stateStarted) / ghost.totalTimeToRise) : 0f;
            root.transform.position = Center + Vector3.down * (under * ghost.riseDistance);
        }

        private static void Show()
        {
            VRRig rig = References.LocalRig;
            rig.enabled = false;

            if (state != ChaseState.Dormant && native != IsNative)
            {
                native = !native;
                LucyChaser.enabled = false;
                ShareCreaks();
            }

            if (state == ChaseState.Dormant || native)
            {
                rig.transform.position = References.BodyCollider.transform.position + Vector3.down * 99999f;
                if (!native) return;

                LucyChaser.enabled = true;
                source.ghostBody.SetActive(false);
                source.transform.SetPositionAndRotation(root.transform.position, root.transform.rotation);
                source.currentState = state;
                source.currentSpeed = ghost.currentSpeed;
                source.isSummoned = ghost.isSummoned;
                source.targetPlayer = null;
                return;
            }

            HumanRig.Pose(rig, RigPose());
            if (Time.time < nextHide) return;
            nextHide = Time.time + HideInterval;
            rig.GetComponentsInChildren(true, found);
            foreach (GameObject cosmetic in rig.cosmetics.Concat(rig.overrideCosmetics))
                if (cosmetic != null)
                    found.AddRange(cosmetic.GetComponentsInChildren<Renderer>(true));
            foreach (Renderer renderer in found)
                if (!renderer.forceRenderingOff)
                {
                    renderer.forceRenderingOff = true;
                    hidden.Add(renderer);
                }
        }

        private static HumanBody.Rig RigPose()
        {
            Quaternion toBody = Quaternion.Inverse(BoneSpace);
            Quaternion facing = ghost.ghostBody.transform.rotation * toBody;
            HumanBody.Rig pose = new HumanBody.Rig
            {
                position = ghost.skullTransform.position + facing * Vector3.down * HumanRig.EyeHeight,
                rotation = facing,
                head = Quaternion.Inverse(facing) * ghost.skullTransform.rotation * toBody
            };
            pose.left = Arm(pose, ghost.leftArm, ghost.leftHand, true);
            pose.right = Arm(pose, ghost.rightArm, ghost.rightHand, false);
            return pose;
        }

        private static HumanBody.Arm Arm(HumanBody.Rig pose, Transform shoulder, Transform hand, bool left)
        {
            Vector3 fingers = -hand.forward, thumb = hand.GetChild(0).position - hand.position;
            Vector3 palm = Vector3.Cross(fingers, thumb) * (left ? -1f : 1f);
            Vector3 elbow = hand.parent.position - (shoulder.position + hand.position) / 2f;
            return HumanBody.Reach(pose, left, hand.position, fingers, palm.normalized, elbow);
        }
    }
}
