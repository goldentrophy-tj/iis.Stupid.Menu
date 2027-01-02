/*
 * ii's Stupid Menu  Modules/Classes/Body/HumanRig.cs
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

using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Categories;
using iiMenu.Patches.Netcode;
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Controls.Controllers;
using BodyTracking = iiMenu.Modules.Categories.Rig.BodyTracking;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Body
{
    /// <summary>
    /// Makes you look like a person with legs. Your own rig is the upper body, and a second upside-down gorilla is
    /// the legs. That one is either your own rig sent from two places in turn, or a photon bot.
    /// </summary>
    public static class HumanRig
    {
        /// <summary>What a photon bot needs to be the legs, already packed the way the game sends it.</summary>
        [Serializable]
        public class LegsPacket
        {
            /// <summary>Which bot this is for, counted from the first one in the room.</summary>
            public int part;
            public HumanBody.Rig pose;
            public int head, rotation, body;
            public int leftElbow, rightElbow;
            public long leftHand, rightHand, position;
            public float r, g, b;
        }

        public static readonly string[] ModeNames = { "Double Rig", "Photon Bot" };
        public static int Mode;
        public static bool ShowFlicker;

        public static bool Enabled { get; private set; }
        public static bool Grounded { get; private set; }

        /// <summary>True once the animations are loaded and you are held up at the height of a person.</summary>
        public static bool Standing => Enabled && animation != null;

        private const string BundleName = "human";
        /// <summary>True while you are held up in the air, with legs or without.</summary>
        public static bool HeldUp => Standing || MechRig.Enabled;

        public const float EyeHeight = 0.14f;
        public const float FullHeight = EyeHeight + HumanBody.HeadHeight;
        private const float JumpSpeed = 4.85f;
        private const float CrouchDepth = 0.5f;
        private const float MechCrouchDepth = 0.25f;
        private const float CrouchSpeed = 1.2f;
        private const float CrouchLean = 25f;
        public const float DoubleRigRate = 72f;
        // The legs move when the bot sends, so both halves go out together at the rate that is set for the bots
        public static float BotRate => PhotonBots.Enabled && PhotonBots.ConnectedCount > 0 ? PhotonBots.SerializationRate : ExternalPhotonBots.SerializationRate;
        private const float BotDelay = 0.03f;

        private static bool UsesBot => Mode == 1;
        public static bool InVR => XRSettings.isDeviceActive;
        public static bool Emoting => Categories.Movement.FortniteEmotes.IsPlaying;

        private static bool OtherMovement(string name) => Manager.GetIndex(name).enabled;
        private static bool WalksItself => !OtherMovement("Source Movement") && !OtherMovement("Walk Simulator") && !OtherMovement("WASD Fly");

        /// <summary>The game must not let the hands push you around while the legs do the walking.</summary>
        public static bool HoldsHands => HeldUp && !OtherMovement("Walk Simulator");

        private static GameObject body;
        private static Animator animator;
        private static HumanAnimator animation;
        private static BodyCalibration.Rest rest;
        private static HumanRigDriver driver;
        private static readonly Part legs = new Part();
        private static float facing;
        private static float legTurn;
        private static float crouched;
        private static float nextSend;
        private static bool sendLegs;
        private static bool warned;
        private static HumanBody.Rig ownPose;
        private static bool ownElbows, shownAsLegs, armsPosed;

        /// <summary>Where the feet are, straight under the head.</summary>
        public static Vector3 Feet
        {
            get
            {
                Vector3 head = References.HeadCollider.transform.position;
                return new Vector3(head.x, head.y - FullHeight + (BodyTracking.FeetTracked ? BodyTracking.Lowered : crouched), head.z);
            }
        }

        public static void Enable()
        {
            if (OtherMovement("Mech"))
                Manager.Toggle("Mech");

            Enabled = true;
            warned = false;
            HoldUp();

            AssetBundleLoader.EnsureServer($"AssetBundles/{BundleName}", null, Build);
        }

        public static void HoldUp()
        {
            // Its hands cannot reach the ground from up here.
            if (OtherMovement("Walk Simulator"))
                Manager.Toggle("Walk Simulator");

            facing = References.HeadCollider.transform.eulerAngles.y;
            driver = References.Player.gameObject.AddComponent<HumanRigDriver>();
            if (!InVR)
                Categories.Movement.StartLook();
        }

        public static void Disable()
        {
            Enabled = false;
            animation?.Destroy();
            animation = null;
            Object.Destroy(body);
            legs.Remove();
            if (References.LocalRig != null)
                TakeOffLegs(References.LocalRig);
            LetGo();
        }

        public static void LetGo()
        {
            Grounded = false;
            crouched = 0f;

            Object.Destroy(driver);
            if (ViewSerialization.OverrideSerialization == HoldBackOwnRig)
                ViewSerialization.OverrideSerialization = null;

            GorillaIK.playerIK?.ResetIKData();
            Rig.EnableRig();

            if (!InVR && WalksItself)
                References.Player.GetControllerTransform(false).parent.rotation = Quaternion.identity;
        }

        private static void Build(AssetBundle bundle)
        {
            if (!Enabled || animation != null) return;

            GameObject prefab = bundle == null ? null : bundle.LoadAsset<GameObject>("Human");
            AnimationClip[] clips = bundle == null ? null : HumanAnimator.ClipNames.Select(name => bundle.LoadAsset<AnimationClip>(name)).ToArray();
            if (prefab == null || clips.Any(clip => clip == null))
            {
                Notifications.SendFormat("red", "HUMAN RIG", "The animations could not be downloaded. Try again later.");
                return;
            }

            body = Object.Instantiate(prefab);
            body.name = "iiMenu_HumanRig";
            Object.DontDestroyOnLoad(body);
            animator = body.GetComponent<Animator>();
            animator.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            rest = new BodyCalibration.Rest(animator);
            animation = new HumanAnimator(animator, clips);
        }

        public static void Update()
        {
            if (animation == null || References.LocalRig == null) return;

            Look();

            VRRig rig = References.LocalRig;
            TakeOffLegs(rig);
            bool ownArms = InVR && !Emoting;
            Animator human = Emoting ? Categories.Movement.FortniteEmotes.Body : animator;
            if (human == null) return;

            BodyTracking.Update();

            HumanBody.Rig top;
            HumanBody.Rig bottom;
            if (ownArms && BodyTracking.Calibrating)
            {
                rig.enabled = false;
                StandStill(out top, out bottom);
                Pose(rig, top);
                armsPosed = true;
            }
            else if (ownArms)
            {
                if (armsPosed)
                {
                    armsPosed = false;
                    rig.myIk.ResetIKData();
                }

                rig.enabled = true;
                rig.PostTick();
                rig.enabled = false;
                Animate(rig.transform.eulerAngles.y);
                top = new HumanBody.Rig { position = rig.transform.position, rotation = rig.transform.rotation };
                bottom = BodyTracking.Legs(top, HumanBody.Legs(human, top));
            }
            else
            {
                rig.enabled = false;
                if (!Emoting)
                    Animate(TurnBody());

                top = HumanBody.Top(human);
                if (!Emoting)
                    AimTop(ref top);
                Pose(rig, top);
                armsPosed = true;
                bottom = HumanBody.Legs(human, top);
            }

            Send(rig, bottom);

            bool flicker = ShowFlicker && !UsesBot;
            if (flicker)
                legs.Remove();
            else
                legs.Show(rig, bottom, UsesBot);

            if (flicker && sendLegs)
            {
                ownPose = Read(rig);
                ownElbows = rig.myIk != null && rig.myIk.usingUpdatedIK;
                shownAsLegs = true;
                Pose(rig, bottom);
            }
        }

        public static void Look()
        {
            ViewSerialization.OverrideSerialization ??= HoldBackOwnRig;
            if (!InVR && !Categories.Movement.FortniteEmotes.Detached && WalksItself)
                Categories.Movement.WASDLook();
        }

        // The T-pose you line up with to calibrate your trackers.
        private static void StandStill(out HumanBody.Rig top, out HumanBody.Rig bottom)
        {
            Quaternion look = References.HeadCollider.transform.rotation;
            Quaternion ahead = Quaternion.Euler(0f, look.eulerAngles.y, 0f);
            top = Stand(rest.top);
            top.head = Quaternion.Inverse(top.rotation) * look;
            bottom = Stand(rest.legs);

            HumanBody.Rig Stand(HumanBody.Rig pose)
            {
                pose.position = Feet + ahead * pose.position;
                pose.rotation = ahead * pose.rotation;
                return pose;
            }
        }

        private static void TakeOffLegs(VRRig rig)
        {
            if (!shownAsLegs) return;
            shownAsLegs = false;
            Pose(rig, ownPose);
            rig.myIk.usingUpdatedIK = ownElbows;
        }

        // The body trails behind the camera while standing and follows it while moving.
        public static float TurnBody()
        {
            float look = References.HeadCollider.transform.eulerAngles.y;
            Vector3 velocity = Vector3.ProjectOnPlane(References.Rigidbody.linearVelocity, Vector3.up);
            float off = Mathf.DeltaAngle(facing, look);
            float rest = velocity.magnitude > 0.3f ? 0f : 45f;
            if (Mathf.Abs(off) > rest)
                facing = Mathf.LerpAngle(facing, look - Mathf.Sign(off) * rest, 1f - Mathf.Exp(-12f * Time.deltaTime));
            return facing;
        }

        private static void Animate(float yaw)
        {
            Vector3 velocity = References.Rigidbody.linearVelocity;
            Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * new Vector3(velocity.x, 0f, velocity.z);
            float speed = local.magnitude;
            float turn = speed > 0.3f ? Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg : 0f;
            if (Mathf.Abs(turn) > 100f)
            {
                turn -= Mathf.Sign(turn) * 180f;
                speed = -speed;
            }

            legTurn = Mathf.Lerp(legTurn, turn, 1f - Mathf.Exp(-12f * Time.deltaTime));
            animator.transform.SetPositionAndRotation(Feet, Quaternion.Euler(0f, yaw + legTurn, 0f));
            animation.Step(Time.deltaTime, speed, velocity.y, Grounded || Categories.Movement.SourceNoclip);
        }

        // Keeps the chest pointing ahead while the legs step sideways, and puts the head where the camera is.
        private static void AimTop(ref HumanBody.Rig top)
        {
            Quaternion untwist = Quaternion.Euler(0f, legTurn * -0.7f, 0f);
            Vector3 hips = top.position - top.rotation * Vector3.up * HumanBody.TorsoLength;
            top.rotation = untwist * top.rotation;
            top.position = hips + top.rotation * Vector3.up * HumanBody.TorsoLength;
            top.position.y -= crouched;
            top.rotation = Quaternion.AngleAxis(CrouchLean * crouched / CrouchDepth, Vector3.Cross(Vector3.up, top.rotation * Vector3.forward)) * top.rotation;

            Vector3 feet = Feet;
            top.position.x = feet.x;
            top.position.z = feet.z;
            top.head = Quaternion.Inverse(top.rotation) * References.HeadCollider.transform.rotation;
        }

        public static void Pose(VRRig rig, HumanBody.Rig pose)
        {
            Transform root = rig.transform;
            root.SetPositionAndRotation(pose.position, pose.rotation);
            rig.head.rigTarget.rotation = pose.rotation * pose.head;
            rig.leftHand.rigTarget.SetPositionAndRotation(root.TransformPoint(pose.left.position), pose.rotation * pose.left.rotation);
            rig.rightHand.rigTarget.SetPositionAndRotation(root.TransformPoint(pose.right.position), pose.rotation * pose.right.rotation);

            GorillaIK ik = rig.myIk != null ? rig.myIk : rig.myIk = rig.GetComponent<GorillaIK>();
            ik.usingUpdatedIK = true;
            ik.targetBodyRot = ik.bodyInitialRot;
            ik.leftElbowDirection = pose.left.elbow;
            ik.rightElbowDirection = pose.right.elbow;
        }

        public static bool HoldBackOwnRig()
        {
            Serialization.MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });
            return false;
        }

        private static void Send(VRRig rig, HumanBody.Rig bottom)
        {
            if (Time.unscaledTime < nextSend) return;
            nextSend = Time.unscaledTime + 1f / Mathf.Max(1f, UsesBot ? BotRate : DoubleRigRate);

            if (UsesBot)
            {
                if (!PhotonBots.Enabled && !ExternalPhotonBots.Enabled)
                {
                    if (!warned)
                        Notifications.SendFormat("yellow", "HUMAN RIG", "Turn on Internal or External Photon Bots so a bot can be your legs.");
                    warned = true;
                }

                SendToBot(Pack(rig, bottom, 0));

                if (!Core.Networking.InRoom) return;
                Serialization.SendSerialize(rig.GetPhotonView());
                return;
            }

            sendLegs = !sendLegs;
            if (!Core.Networking.InRoom) return;

            // Only the legs send elbows. Everyone else blends them slowly, so sending both would smear the knees.
            SendFrom(rig, sendLegs ? bottom : (HumanBody.Rig?)null, sendLegs);
        }

        public static void SendToBot(LegsPacket packet)
        {
            if (PhotonBots.Enabled && PhotonBots.ConnectedCount > 0)
                PhotonBots.SendLegs(packet);
            else if (ExternalPhotonBots.Enabled)
                ExternalPhotonBots.SendLegs(packet);
        }

        /// <summary>Sends your own rig once from another place, or from where it is when there is none.</summary>
        public static void SendFrom(VRRig rig, HumanBody.Rig? pose, bool elbows)
        {
            Vector3 position = rig.transform.position;
            Quaternion rotation = rig.transform.rotation;
            HumanBody.Rig own = Read(rig);
            GorillaIK ik = rig.myIk != null ? rig.myIk : rig.myIk = rig.GetComponent<GorillaIK>();
            bool usedElbows = ik.usingUpdatedIK;

            // The far away send in between makes everyone else snap instead of slide.
            ik.usingUpdatedIK = false;
            rig.justTeleportedSendsRemaining = 3;
            rig.transform.position = position - Vector3.up * 99999f;
            Serialization.SendSerialize(rig.GetPhotonView());
            rig.transform.SetPositionAndRotation(position, rotation);

            if (pose != null)
            {
                Pose(rig, pose.Value);
                ik.usingUpdatedIK = elbows;
            }

            rig.justTeleportedSendsRemaining = 3;
            Serialization.SendSerialize(rig.GetPhotonView());

            if (pose != null)
                Pose(rig, own);
            ik.usingUpdatedIK = usedElbows;
        }

        private static HumanBody.Rig Read(VRRig rig)
        {
            Transform root = rig.transform;
            Quaternion toRig = Quaternion.Inverse(root.rotation);
            GorillaIK ik = rig.myIk;
            return new HumanBody.Rig
            {
                position = root.position,
                rotation = root.rotation,
                head = toRig * rig.head.rigTarget.rotation,
                left = new HumanBody.Arm
                {
                    position = root.InverseTransformPoint(rig.leftHand.rigTarget.position),
                    rotation = toRig * rig.leftHand.rigTarget.rotation,
                    elbow = ik == null ? Vector3.zero : ik.leftElbowDirection
                },
                right = new HumanBody.Arm
                {
                    position = root.InverseTransformPoint(rig.rightHand.rigTarget.position),
                    rotation = toRig * rig.rightHand.rigTarget.rotation,
                    elbow = ik == null ? Vector3.zero : ik.rightElbowDirection
                }
            };
        }

        public static LegsPacket Pack(VRRig rig, HumanBody.Rig pose, int part)
        {
            // The bot sends a moment after we do.
            pose.position += References.Rigidbody.linearVelocity * BotDelay;
            Color color = rig.playerColor;
            return new LegsPacket
            {
                part = part,
                pose = pose,
                head = BitPackUtils.PackQuaternionForNetwork(pose.head),
                rotation = BitPackUtils.PackQuaternionForNetwork(pose.rotation),
                body = BitPackUtils.PackQuaternionForNetwork(rig.GetComponent<GorillaIK>().bodyInitialRot),
                leftElbow = (short)BitPackUtils.PackRelativePos16(pose.left.elbow, Vector3.zero, 1f),
                rightElbow = (short)BitPackUtils.PackRelativePos16(pose.right.elbow, Vector3.zero, 1f),
                leftHand = BitPackUtils.PackHandPosRotForNetwork(pose.left.position, pose.left.rotation),
                rightHand = BitPackUtils.PackHandPosRotForNetwork(pose.right.position, pose.right.rotation),
                position = BitPackUtils.PackWorldPosForNetwork(pose.position),
                r = color.r, g = color.g, b = color.b
            };
        }

        /// <summary>One more gorilla that belongs to you, the way you see it.</summary>
        internal sealed class Part
        {
            private LagGhost.Ghost copy;
            private VRRig source;
            private VRRig botRig;
            private HumanBody.Rig pose;

            // Everyone else gets it over the network. On your own screen that would lag behind, so a copy is drawn.
            public void Show(VRRig rig, HumanBody.Rig newPose, bool usesBot, params Part[] others)
            {
                pose = newPose;
                VRRig bot = usesBot ? FindBotRig(others) : null;
                if (bot != botRig)
                {
                    HideRig(botRig, false);
                    HideRig(bot, true);
                    botRig = bot;
                }

                VRRig from = bot != null ? bot : rig;
                if (from.mainSkin == null) return;

                if (copy == null || copy.Holder == null || source != from || copy.Skin.sharedMesh != from.mainSkin.sharedMesh)
                {
                    if (copy != null)
                        Object.Destroy(copy.Holder);
                    copy = LagGhost.Create(from, true);
                    source = from;
                }

                copy.Skin.sharedMaterials = from.mainSkin.sharedMaterials;
                copy.Skin.gameObject.layer = rig.mainSkin.gameObject.layer;
                LagGhost.Place(copy, from, pose);
            }

            public void Remove()
            {
                HideRig(botRig, false);
                botRig = source = null;
                if (copy != null)
                    Object.Destroy(copy.Holder);
                copy = null;
            }

            private VRRig FindBotRig(Part[] others)
            {
                if (Fits(botRig)) return botRig;
                return Players.ActiveRigs.Where(rig => Fits(rig) && others.All(other => other == this || other.botRig != rig))
                    .OrderBy(rig => Quaternion.Angle(rig.syncRotation, pose.rotation) / 60f + (rig.syncPos - pose.position).magnitude).FirstOrDefault();
            }

            // Nobody else has their head tucked into their chest this close to us.
            private bool Fits(VRRig rig) =>
                rig != null && !rig.isLocal && Players.IsActiveRig(rig)
                && Quaternion.Angle(rig.head.syncRotation, pose.head) < 30f
                && (rig.syncPos - pose.position).sqrMagnitude < 9f;

            private static void HideRig(VRRig rig, bool hidden)
            {
                if (rig == null) return;
                rig.mainSkin.forceRenderingOff = hidden;
                if (rig.faceSkin != null)
                    rig.faceSkin.forceRenderingOff = hidden;
            }
        }

        /// <summary>Holds you up at the height of a person and walks you around.</summary>
        public sealed class HumanRigDriver : MonoBehaviour
        {
            private const float ProbeRadius = 0.12f;
            private const float SnapDown = 0.25f;
            private const float StepHeight = 0.45f;
            private const float LegRadius = 0.1f;
            private const float LegHeight = 1.2f;
            private const float CrouchRate = 2.5f;

            private float held;
            private float lastJumpPress = -1f;

            private static bool Jumping => !menu && UnityInput.GetKey(Key.Space) || rightPrimary || gamepadJump;

            private void Update()
            {
                if (Jumping)
                    lastJumpPress = Time.time;
            }

            private void FixedUpdate()
            {
                if (!HeldUp || Categories.Movement.SourceNoclip || Categories.Movement.FortniteEmotes.Detached || OtherMovement("WASD Fly"))
                {
                    crouched = 0f;
                    Grounded = false;
                    return;
                }

                Rigidbody rigidbody = References.Rigidbody;
                Vector3 velocity = rigidbody.linearVelocity;

                // Something else pushed us up since the last step, so this is a jump.
                bool leaving = velocity.y > (Grounded ? held : 0f) + 0.8f;
                LayerMask layers = References.Player.locomotionEnabledLayers;
                float standing = Crouch(layers);
                Vector3 feet = Feet;

                // The game keeps the head out of the ground, so anything between it and the feet has the legs inside it.
                float height = References.HeadCollider.transform.position.y - feet.y;
                bool found = Physics.SphereCast(feet + Vector3.up * height, ProbeRadius, Vector3.down, out RaycastHit hit, height - ProbeRadius + SnapDown, layers, QueryTriggerInteraction.Ignore);
                float gap = found ? feet.y - hit.point.y : float.MaxValue;
                bool walkable = found && hit.normal.y > 0.5f;
                bool stand = walkable && !leaving && gap < (Grounded ? SnapDown : 0.02f);

                if (stand)
                {
                    float climb = -(velocity.x * hit.normal.x + velocity.z * hit.normal.z) / hit.normal.y;
                    velocity.y = held = Mathf.Clamp(climb + standing - gap * 15f, -8f, 5f);
                }
                Grounded = stand;

                if (WalksItself)
                    velocity = Walk(velocity);

                if (found && !walkable && gap < 0f)
                    velocity = PushOut(velocity, hit.normal, Mathf.Min(-gap * hit.normal.y * 15f, 3f));
                velocity = BlockLegs(velocity, feet, Mathf.Min(LegHeight, height), layers);

                rigidbody.linearVelocity = velocity;
            }

            // Returns how fast the head has to go up or down for the feet to stay where they are.
            private static float Crouch(LayerMask layers)
            {
                if (BodyTracking.FeetTracked)
                {
                    crouched = 0f;
                    return 0f;
                }

                bool wanted = WalksItself && !Emoting && !menu && !References.Player.disableMovement && (UnityInput.GetKey(Key.LeftCtrl) || rightJoystickClick);
                float before = crouched;
                if (wanted || !Physics.SphereCast(References.HeadCollider.transform.position, LegRadius, Vector3.up, out RaycastHit _, 0.15f, layers, QueryTriggerInteraction.Ignore))
                    crouched = Mathf.MoveTowards(crouched, wanted ? MechRig.Enabled ? MechCrouchDepth : CrouchDepth : 0f, CrouchRate * Time.fixedDeltaTime);
                return (before - crouched) / Time.fixedDeltaTime;
            }

            private static Vector3 PushOut(Vector3 velocity, Vector3 normal, float speed) =>
                velocity + normal * Mathf.Max(0f, speed - Vector3.Dot(velocity, normal));

            // Walls below the head stop the legs too. Anything lower than a step is climbed instead.
            private static Vector3 BlockLegs(Vector3 velocity, Vector3 feet, float height, LayerMask layers)
            {
                if (height < StepHeight + LegRadius * 2f) return velocity;

                Vector3 low = feet + Vector3.up * (StepHeight + LegRadius);
                Vector3 high = feet + Vector3.up * (height - LegRadius);
                for (int i = 0; i < 2; i++)
                {
                    Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
                    if (flat.sqrMagnitude < 0.0001f ||
                        !Physics.CapsuleCast(low, high, LegRadius, flat.normalized, out RaycastHit wall, flat.magnitude * Time.fixedDeltaTime + 0.05f, layers, QueryTriggerInteraction.Ignore) ||
                        wall.normal.y > 0.5f)
                        break;

                    velocity = PushOut(velocity, new Vector3(wall.normal.x, 0f, wall.normal.z).normalized, 0f);
                }

                return velocity;
            }

            private Vector3 Walk(Vector3 velocity)
            {
                Vector2 input = Vector2.zero;
                if (!menu)
                {
                    if (UnityInput.GetKey(Key.A)) input.x -= 1f;
                    if (UnityInput.GetKey(Key.D)) input.x += 1f;
                    if (UnityInput.GetKey(Key.S)) input.y -= 1f;
                    if (UnityInput.GetKey(Key.W)) input.y += 1f;
                }

                float speed = UnityInput.GetKey(Key.LeftShift) || gamepadSprint ? HumanAnimator.RunSpeed : HumanAnimator.WalkSpeed;
                Vector2 stick = InVR ? leftJoystick : gamepadMove;
                if (stick.magnitude > 0.1f)
                {
                    input = stick;
                    speed = Mathf.Lerp(0f, HumanAnimator.RunSpeed, stick.magnitude);
                }

                if (crouched > 0f)
                    speed = Mathf.Min(speed, Mathf.Lerp(HumanAnimator.RunSpeed, CrouchSpeed, crouched / CrouchDepth));

                if (References.Player.disableMovement)
                    input = Vector2.zero;

                Vector3 way = Quaternion.Euler(0f, References.HeadCollider.transform.eulerAngles.y, 0f) * new Vector3(input.x, 0f, input.y).normalized;
                Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
                if (Grounded || input != Vector2.zero)
                    flat = Vector3.MoveTowards(flat, way * speed, (Grounded ? 30f : 8f) * Time.fixedDeltaTime);

                bool jump = Grounded && Time.time < lastJumpPress + 0.1f && !References.Player.disableMovement;
                if (jump)
                {
                    lastJumpPress = -1f;
                    Grounded = false;
                }

                return new Vector3(flat.x, jump ? JumpSpeed : velocity.y, flat.z);
            }
        }
    }
}
