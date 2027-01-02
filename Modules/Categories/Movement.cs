/*
 * ii's Stupid Menu  Modules/Categories/Movement.cs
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
using iiMenu.Modules.Classes.Builders;
using iiMenu.Modules.Classes.Movement;
using ExitGames.Client.Photon;
using GorillaExtensions;
using GorillaGameModes;
using GorillaLocomotion;
using GorillaLocomotion.Climbing;
using GorillaLocomotion.Swimming;
using GorillaNetworking;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Frontend.Classes;
using iiMenu.Frontend.Colors;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Entities;
using iiMenu.Libraries.Holdables;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Classes;
using iiMenu.Patches.Locomotion;
using iiMenu.Patches.Netcode;
using GorillaTagScripts.Subscription.AlarmClocks;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.XR;
using Valve.Newtonsoft.Json.Linq;
using static iiMenu.Core.Security;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Extensions.Players;
using static iiMenu.Extensions.Random;
using static iiMenu.Extensions.Vectors;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Libraries.Core.Assets;
using static iiMenu.Libraries.Networking.LocalPlayer;
using static iiMenu.Libraries.Networking.Serialization;
using static iiMenu.Modules.Classes.GunLibrary;
using static iiMenu.Modules.Manager;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Categories
{
    public static class Movement
    {
        #region Types
        public struct PlayerPosition
        {
            public Vector3 position;
            public Vector3 velocity;

            public (Vector3 position, Quaternion rotation) leftHand;
            public (Vector3 position, Quaternion rotation) rightHand;

            public bool leftGrip;
            public bool rightGrip;

            public bool leftTrigger;
            public bool rightTrigger;

            public readonly void MoveTo()
            {
                TeleportPlayer(position);
                References.Rigidbody.linearVelocity = velocity;

                References.LeftHand.position = leftHand.position;
                References.LeftHand.rotation = leftHand.rotation;

                References.RightHand.position = rightHand.position;
                References.RightHand.rotation = rightHand.rotation;

                References.InputPoller.leftControllerGripFloat = leftGrip ? 1f : 0f;
                References.InputPoller.rightControllerGripFloat = rightGrip ? 1f : 0f;

                References.InputPoller.leftControllerIndexFloat = leftTrigger ? 1f : 0f;
                References.InputPoller.rightControllerIndexFloat = rightTrigger ? 1f : 0f;
            }

            public static PlayerPosition CurrentPosition() =>
                new PlayerPosition
                {
                    position = References.BodyCollider.transform.position,
                    velocity = References.Rigidbody.linearVelocity,

                    leftHand = (References.LeftHand.position, References.LeftHand.rotation),
                    rightHand = (References.RightHand.position, References.RightHand.rotation),

                    leftGrip = leftGrab,
                    rightGrip = rightGrab,

                    leftTrigger = false,
                    rightTrigger = Controllers.rightTrigger > 0.5f
                };

            public readonly JObject ToJObject() => new JObject
            {
                ["position"] = Vec3ToJObject(position),
                ["velocity"] = Vec3ToJObject(velocity),

                ["leftHand"] = new JObject
                {
                    ["position"] = Vec3ToJObject(leftHand.position),
                    ["rotation"] = QuatToJObject(leftHand.rotation)
                },
                ["rightHand"] = new JObject
                {
                    ["position"] = Vec3ToJObject(rightHand.position),
                    ["rotation"] = QuatToJObject(rightHand.rotation)
                },
                ["leftGrip"] = leftGrip,
                ["rightGrip"] = rightGrip,
                ["leftTrigger"] = leftTrigger,
                ["rightTrigger"] = rightTrigger
            };

            public static PlayerPosition FromJObject(JObject obj)
            {
                var position = new PlayerPosition
                {
                    position = JObjectToVec3((JObject)obj["position"]),
                    velocity = JObjectToVec3((JObject)obj["velocity"]),

                    leftHand = (
                        JObjectToVec3((JObject)obj["leftHand"]["position"]),
                        JObjectToQuat((JObject)obj["leftHand"]["rotation"])
                    ),
                    rightHand = (
                        JObjectToVec3((JObject)obj["rightHand"]["position"]),
                        JObjectToQuat((JObject)obj["rightHand"]["rotation"])
                    )
                };

                if (obj["leftGrip"] != null)
                    position.leftGrip = (bool)obj["leftGrip"];

                if (obj["rightGrip"] != null)
                    position.rightGrip = (bool)obj["rightGrip"];

                if (obj["leftTrigger"] != null)
                    position.leftTrigger = (bool)obj["leftTrigger"];

                if (obj["rightTrigger"] != null)
                    position.rightTrigger = (bool)obj["rightTrigger"];

                return position;
            }

            private static JObject Vec3ToJObject(Vector3 v) =>
                new JObject { ["x"] = v.x, ["y"] = v.y, ["z"] = v.z };

            private static Vector3 JObjectToVec3(JObject obj) =>
                new Vector3((float)obj["x"], (float)obj["y"], (float)obj["z"]);

            private static JObject QuatToJObject(Quaternion q) =>
                new JObject { ["x"] = q.x, ["y"] = q.y, ["z"] = q.z, ["w"] = q.w };

            private static Quaternion JObjectToQuat(JObject obj) =>
                new Quaternion((float)obj["x"], (float)obj["y"], (float)obj["z"], (float)obj["w"]);
        }

        public class Macro
        {
            public List<PlayerPosition> positions;
            public float macroStepDuration;
            public long markerId;
            public string name;
            public bool enabled;

            public string DumpJSON()
            {
                var obj = new JObject
                {
                    ["name"] = name,
                    ["enabled"] = enabled,
                    ["positions"] = new JArray(positions.ConvertAll(p => p.ToJObject())),
                    ["step-time"] = macroStepDuration
                };
                return obj.ToString();
            }

            public static Macro LoadJSON(string json)
            {
                var obj = JObject.Parse(json);

                var macro = new Macro
                {
                    name = (string)obj["name"],
                    enabled = (bool)obj["enabled"],
                    positions = new List<PlayerPosition>()
                };

                foreach (var token in (JArray)obj["positions"])
                    macro.positions.Add(PlayerPosition.FromJObject((JObject)token));

                macro.macroStepDuration = obj.TryGetValue("step-time", out JToken stepTimeToken) ? (float)stepTimeToken : 0.1f;

                return macro;
            }
        }
        #endregion

        #region Settings
        public static int platformMode;
        public static readonly string[] PlatformTypeNames = {
            "Normal", "Invisible", "Rainbow", "Random Color", "Noclip", "Glass", "Projectile"
        };

        public static int platformShape;
        public static readonly string[] PlatformShapeNames = {
            "Sphere", "Cube", "Cylinder", "Legacy", "Small", "Long", "1x1", "Massive"
        };

        public static int flySpeedCycle = 1;
        public static float _flySpeed = 10f;

        public static float FlySpeed
        {
            get => _flySpeed * (scaleWithPlayer ? References.Player.scale : 1f);
            set => _flySpeed = value;
        }

        public static int speedboostCycle = 1;
        public static float jspeed = 7.5f;
        public static float jmulti = 1.1f;

        public static int longarmCycle = 2;
        public static float armlength = 1.25f;

        public static GameObject leftplat;
        public static GameObject rightplat;

        private static readonly Dictionary<bool, List<GameObject>> frozonicPlatforms = new Dictionary<bool, List<GameObject>>();
        private static readonly Dictionary<bool, int> platformIndex = new Dictionary<bool, int>();

        public static readonly float[] SpeedBoostAmounts = { 2f, 7.5f, 8f, 9f, 200f };
        public static readonly float[] SpeedBoostMultipliers = { 0.5f, 1.1f, 1.5f, 2f, 10f };
        public static readonly string[] SpeedBoostNames = { "Slow", "Normal", "Middle", "Fast", "Ultra Fast" };

        public static readonly float[] FlySpeedAmounts = { 5f, 10f, 30f, 60f, 0.5f };
        public static readonly string[] FlySpeedNames = { "Slow", "Normal", "Fast", "Extra Fast", "Extra Slow" };

        public static int playspaceAbuseIndex;
        public static readonly float[] PlayspaceAbuseAmounts = { 0.004f, 0.01f, 0.1f, 0.001f, 0.002f };
        public static readonly string[] PlayspaceAbuseNames = { "Normal", "Fast", "Extra Fast", "Extra Slow", "Slow" };

        public static readonly float[] ArmLengthAmounts = { 0.75f, 1.1f, 1.25f, 1.5f, 2f };
        public static readonly string[] ArmLengthNames = { "Shorter", "Unnoticable", "Normal", "Long", "Extreme" };

        public static bool noclip;

        public static float startX = -1f;
        public static float startY = -1f;

        public static float subThingy;
        public static float subThingyZ;

        public static Vector3 lastPosition = Vector3.zero;

        // Same as DriveSpeedAmounts[0] ("Normal"), which the setting shows until it is changed.
        private static float driveSpeed = 10f;
        public static int driveInt;
        public static readonly float[] DriveSpeedAmounts = { 10f, 30f, 50f, 100f, 3f };
        public static readonly string[] DriveSpeedNames = { "Normal", "Fast", "Ultra Fast", "The Flash", "Slow" };

        public static int fastRopesInt;
        public static readonly float[] FastRopesSpeedAmounts = { 5f, 10f, 30f };
        public static readonly string[] FastRopesSpeedNames = { "Normal", "Fast", "Ultra Fast" };

        public static Vector2 driveLerpDirection = Vector2.zero;

        private static bool previousDash;

        private static readonly float revCooldown = 0.5f;
        private static float nextrevTime = 0f;


        private static float loaoalsode;

        public static Vector3 rightgrapplePoint;
        public static Vector3 leftgrapplePoint;
        public static SpringJoint rightjoint;
        public static SpringJoint leftjoint;
        public static bool isLeftGrappling;
        public static bool isRightGrappling;

        private struct RewindFrame
        {
            public Vector3 body, left, right, velocity;
            public Quaternion leftRotation, rightRotation;
        }

        private const int RewindFrames = 8640;
        private static RewindFrame[] rewindFrames;
        private static int rewindNext, rewindCount;

        public static float macroPlaybackRange = 1f;
        public static int macroPlaybackRangeIndex = 1;
        public static readonly float[] MacroPlaybackRangeAmounts = { 0.5f, 1f, 2f, 3f, 0.25f };
        public static readonly string[] MacroPlaybackRangeNames = { "Small", "Normal", "Large", "Extra Large", "Extra Small" };

        public static Dictionary<string, Macro> macros = new Dictionary<string, Macro>();

        public static bool recordingMacro;
        public static float positionDelay;
        public const float defaultMacroStep = 0.05f;
        public static List<PlayerPosition> recordingData = new List<PlayerPosition>();

        public static Coroutine activeMacro;

        public static bool frameStepper;
        public static bool midpointMacros;
        public static bool didMacro;
        public static bool directionBased;

        private static bool frameCompleted;
        private static bool frameStepperNotified;

        private static Vector3 walkPos;
        private static Vector3 walkNormal;

        public static int wallHelperStrengthIndex = 3;
        private static float wallHelperStrength = 0.8f;
        public static readonly float[] WallHelperStrengthAmounts = { 0.2f, 0.4f, 0.6f, 0.8f, 0.95f, 1f };
        public static readonly string[] WallHelperStrengthNames = { "20%", "40%", "60%", "80%", "95%", "100%" };
        public static void ApplyWallHelperStrength(int index) => wallHelperStrength = WallHelperStrengthAmounts[index];

        public static int wallWalkStrengthIndex = 2;
        private static float wallWalkStrength = 9.81f;

        public static bool leftWallWalk;
        public static bool bothWallWalk;
        public static bool wallWalkKeepGravity;

        public static readonly float[] WallWalkStrengthAmounts = { 2f, 5f, 9.81f, 15f, 50f };
        public static readonly string[] WallWalkStrengthNames = { "Very Weak", "Weak", "Normal", "Strong", "Very Strong" };

        static Quaternion spiderRot;
        static Quaternion tappedRot;

        private static int rememberPageNumber;
        public static readonly Dictionary<string, GTZone> mapData = new Dictionary<string, GTZone>()
        {
            { "Forest", GTZone.forest },
            { "Ranked Forest", GTZone.ranked },
            { "City", GTZone.city },
            { "Atrium", GTZone.mall },
            { "Canyons", GTZone.canyon },
            { "Clouds", GTZone.skyJungle },
            { "Caves", GTZone.cave },
            { "Beach", GTZone.beach },
            { "Mountains", GTZone.mountain },
            { "Basement", GTZone.basement },
            { "Metropolis", GTZone.Metropolis },
            { "Arcade", GTZone.arcade },
            { "Critters", GTZone.critters },
            { "Skate Park", GTZone.hoverboard },
            { "Monke Blocks", GTZone.monkeBlocks },
            { "Ghost Reactor", GTZone.ghostReactor },
            { "Rotating", GTZone.rotating },
            { "Bayou", GTZone.bayou },
            { "Virtual Stump", GTZone.customMaps },
            { "GTFC", GTZone.GTFC },
            { "Lava Forest", GTZone.VIMExperience1 },
            { "OG Basement", GTZone.VIMExperience2 },
            { "Fossil Hunt", GTZone.VIMExperience3 },
            { "Space Map", GTZone.spaceMap },
        };

        public static bool previousTeleportTrigger;

        public static GameObject CheckPoint;

        public static int selectedCheckpoint = -1;
        public static float selectedCheckpointDelay;
        public static readonly List<GameObject> checkpoints = new List<GameObject>();

        public static GameObject BombObject;

        private static GameObject pearl;
        private static Texture2D pearltxt;
        private static Material pearlmat;
        private static bool isrighthandedpearl;

        public static Playspace playspace;

        public static readonly List<GameObject> forestColliders = new List<GameObject>();







































        public static float sizeScale = 1f;











        private static readonly Dictionary<GorillaSurfaceOverride, float> velocityArchive = new Dictionary<GorillaSurfaceOverride, float>();

        public static GameObject stickpart;

        private static bool leftisclimbing;
        private static bool rightisclimbing;
        private static GameObject climb;

        public static float oldSlide;

        private sealed class PunchHand
        {
            public Vector3 position, synced;
            public float speed, seen;
            public bool touching;
        }

        private static readonly Dictionary<Transform, PunchHand> punchHands = new Dictionary<Transform, PunchHand>();
        private static readonly float[] punchSpeeds = { 1.5f, 3f, 4.5f };
        private static float punchEffectDelay;

        private static VRRig sithlord;
        private static bool sithright;
        private static float sithdist = 1f;
        private static readonly Collider[] sithOverlaps = new Collider[32];

        public static readonly Dictionary<VRRig, List<GameObject>> RigColliders = new Dictionary<VRRig, List<GameObject>>();

        public static readonly string[] PullMethodNames = { "Default", "Classic", "Stable", "Dynamic", "Smooth", "Elastic", "Directional", "Curve" };
        public static int pullMethod;
        public static float pullPowerScale = 1f;
        public static float pullUphillScale = 1f;

        private static float pullReleaseTime;
        private static Vector3 smoothedPull;
        private static readonly bool[] pullHands = { false, true };
        private static readonly Dictionary<bool, bool> previousTouchingGround = new Dictionary<bool, bool>();

        public static GameObject leftThrow;
        public static GameObject rightThrow;

        public static GameObject flickLeft;
        public static GameObject flickRight;

        private static Quaternion initialRotationLeft = Quaternion.identity;
        private static Quaternion initialRotationRight = Quaternion.identity;

        public static bool passWorldScaleCheck;
        private static Vector3? lastFramePosition;
        private static bool wasHandsNearHead;

        public static float extendingTime;

        public static GameObject lvT;
        public static GameObject rvT;

        public static float predCount = 0.0125f;
        public static int predInt = 1;
        public static readonly float[] PredictionAmounts = { 0.00625f, 0.0125f, 0.025f, 0.05f };
        public static readonly string[] PredictionAmountNames = { "Low", "Normal", "High", "Extreme" };

        public static int fakeLagDelayIndex = 10;
        public static float fakeLagDelay = 1f;

        public static bool isBlinking;

        public static int timerPowerIndex = 15;

        private static float timerPower = 1.5f;

        public static Vector3? longJumpPower;
        public static float? keepVelocityUntil;
        public static Vector3? velocity;

        public static float playspaceAbusePower = 0.004f;

        private static float preBounciness;
        private static PhysicsMaterialCombine whateverthisis = PhysicsMaterialCombine.Maximum;
        private static float preFrictiness;

        public static GameObject airSwimPart;

        private static List<float> waterSurfaceJumpAmount;
        private static List<float> waterSurfaceJumpMaxSpeed;



        public static int targetHz = 4000;

        public static Dictionary<Guid, Voices.Clip> tinnitus = new Dictionary<Guid, Voices.Clip>();
        public static float soundSpamDelay;










        public static int multiplicationAmount = 15;

        public static Material glass;
        #endregion

        #region Methods
        public static void ApplyPlatformType(int index) => platformMode = index;
        public static void ApplyPlatformShape(int index) => platformShape = index;

        public static PrimitiveType GetPlatformPrimitiveType()
        {
            return platformShape switch
            {
                0 => PrimitiveType.Sphere,
                1 => PrimitiveType.Cube,
                2 => PrimitiveType.Cylinder,
                _ => PrimitiveType.Cube,
            };
        }

        public static Vector3 GetPlatformScale()
        {
            return new[]
            {
                new Vector3(0.333f, 0.333f, 0.333f),
                new Vector3(0.333f, 0.333f, 0.333f),
                new Vector3(0.333f, 0.333f, 0.333f),
                new Vector3(0.025f, 0.3f, 0.4f),
                new Vector3(0.025f, 0.15f, 0.2f),
                new Vector3(0.025f, 0.3f, 0.8f),
                new Vector3(0.1f, 0.1f, 0.1f),
                new Vector3(0.025f, 1f, 1f)
            }[platformShape] * (scaleWithPlayer ? References.Player.scale : 1f);
        }

        public static GameObject CreatePlatform()
        {
            GameObject platform = GameObject.CreatePrimitive(GetPlatformPrimitiveType());
            platform.transform.localScale = GetPlatformScale();

            Renderer platformRenderer = platform.GetComponent<Renderer>();

            switch (platformMode)
            {
                case 1:
                case 6:
                    platformRenderer.enabled = false;
                    break;
                case 4:
                    UpdateClipColliders(false);
                    break;
                case 5:
                    platform.AddComponent<GorillaSurfaceOverride>().overrideIndex = 29;
                    if (glass == null)
                        glass = new Material(GameObj.FindShader("GUI/Text Shader"));

                    platformRenderer.material = glass;
                    break;
            }

            if (!Manager.GetIndex("Non-Sticky Platforms").enabled)
                FixStickyColliders(platform);

            if (platformRenderer.enabled && platform)
            {
                ObjectColors colorChanger = platform.AddComponent<ObjectColors>();
                colorChanger.colors = backgroundColor;

                if (platformMode == 2 || platformMode == 3)
                {
                    colorChanger.colors = colorChanger.colors.Clone();
                    colorChanger.colors.rainbow |= platformMode == 2;
                    colorChanger.colors.epileptic |= platformMode == 3;
                }
            }

            if (Manager.GetIndex("Platform Outlines").enabled)
            {
                GameObject gameObject = GameObject.CreatePrimitive(GetPlatformPrimitiveType());
                Object.Destroy(gameObject.GetComponent<Collider>());
                gameObject.transform.parent = platform.transform;
                gameObject.transform.localPosition = Vector3.zero;
                gameObject.transform.localRotation = Quaternion.identity;
                gameObject.transform.localScale = new Vector3(0.95f, 1.05f, 1.05f);

                ObjectColors outlineColorChanger = gameObject.AddComponent<ObjectColors>();
                outlineColorChanger.colors = buttonColors[0];
            }

            foreach (Collider collider in platform.GetComponentsInChildren<Collider>(true))
                collider.gameObject.layer = PlatformLayer;

            return platform;
        }

        public static void SetPlatformPosition(GameObject platform, bool left)
        {
            var (position, rotation, _, _, right) = left ? Controllers.GetTrueLeftHand() : Controllers.GetTrueRightHand();

            platform.transform.position = position;
            platform.transform.rotation = rotation;

            if (Manager.GetIndex("Non-Sticky Platforms").enabled)
                platform.transform.position += right * ((left ? 1f : -1f) * ((0.025f + platform.transform.localScale.x / 2f) * (scaleWithPlayer ? References.Player.scale : 1f)));

            Friends.PlatformSpawned(true, platform.transform.position, platform.transform.rotation, platform.transform.localScale, GetPlatformPrimitiveType());
        }
        public static void ProcessPlatform(bool left, bool value)
        {
            GameObject platform = left ? leftplat : rightplat;
            switch (value)
            {
                case true when platform == null:
                    {
                        GameObject newPlatform = CreatePlatform();
                        SetPlatformPosition(newPlatform, left);
                        if (left)
                            leftplat = newPlatform;
                        else
                            rightplat = newPlatform;

                        break;
                    }
                case false when platform != null:
                    {
                        if (Manager.GetIndex("Platform Gravity").enabled)
                        {
                            platform.AddComponent(typeof(Rigidbody));
                            Object.Destroy(platform.GetComponent<Collider>());
                            Object.Destroy(platform, 2f);
                        }
                        else
                            Object.Destroy(platform);

                        if (left)
                            leftplat = null;
                        else
                            rightplat = null;
                        if (platformMode == 4 && rightplat == null)
                            UpdateClipColliders(true);

                        Friends.PlatformDespawned(true);
                        break;
                    }
            }
        }

        public static void Platforms(bool? left = null, bool? right = null)
        {
            if (platformMode == 6)
                Projectile.GrabProjectile();

            ProcessPlatform(true, left ?? leftGrab);
            ProcessPlatform(false, right ?? rightGrab);
        }
        public static void HandleFrozone(bool left)
        {
            bool grip = left ? leftGrab : rightGrab;

            frozonicPlatforms.TryGetValue(left, out List<GameObject> frozonicPlatformList);
            if (frozonicPlatformList == null)
            {
                frozonicPlatformList = new List<GameObject>();
                frozonicPlatforms.Add(left, frozonicPlatformList);
            }

            platformIndex.TryGetValue(left, out int index);

            if (grip)
            {
                GameObject platform;
                if (frozonicPlatformList.Count >= 72)
                    platform = frozonicPlatformList[index];
                else
                {
                    platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    platform.layer = PlatformLayer;
                    platform.GetComponent<Renderer>().material.color = backgroundColor.GetCurrentColor();
                    OwnedAssets.TrackPrimitive(platform);
                    platform.transform.localScale = new Vector3(0.025f, 0.3f, 0.4f) * (scaleWithPlayer ? References.Player.scale : 1f);
                    platform.AddComponent<GorillaSurfaceOverride>().overrideIndex = 61;
                    frozonicPlatformList.Add(platform);
                }

                var (position, rotation, _, _, right) = left ? Controllers.GetTrueLeftHand() : Controllers.GetTrueRightHand();

                platform.transform.position = position + (right * ((left ? 1f : -1f) * ((0.025f + platform.transform.localScale.x / 2f) * (scaleWithPlayer ? References.Player.scale : 1f))));
                platform.transform.rotation = rotation;

                index = (index + 1) % 72;
            }

            platformIndex[left] = index;

            if (!grip && frozonicPlatformList.Count > 0)
            {
                int platformIndex = frozonicPlatformList.Count - 1;

                Object.Destroy(frozonicPlatformList[platformIndex]);
                frozonicPlatformList.RemoveAt(platformIndex);
            }
        }

        public static void Frozone()
        {
            HandleFrozone(true);
            HandleFrozone(false);

            References.BodyCollider.enabled = !(leftGrab || rightGrab);
        }
        public static void ApplySpeedBoostAmount(int index) { jspeed = SpeedBoostAmounts[index]; jmulti = SpeedBoostMultipliers[index]; }

        public static void PlatformSpam()
        {
            if (rightGrab)
            {
                GameObject platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(platform.GetComponent<BoxCollider>());
                platform.GetComponent<Renderer>().material.color = backgroundColor.GetCurrentColor();
                platform.GetComponent<Renderer>().material.shader = GameObj.FindShader("GorillaTag/UberShader");
                OwnedAssets.TrackPrimitive(platform);
                platform.transform.localScale = new Vector3(0.025f, 0.3f, 0.4f);
                platform.transform.position = References.RightHand.position;
                platform.transform.rotation = References.RightHand.rotation;
                Object.Destroy(platform, 1f);
                PhotonNetwork.RaiseEvent(69, new object[] { platform.transform.position, platform.transform.rotation }, new RaiseEventOptions { Receivers = ReceiverGroup.Others }, SendOptions.SendReliable);
            }
        }

        public static void PlatformGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                GameObject platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(platform.GetComponent<BoxCollider>());
                platform.GetComponent<Renderer>().material.color = backgroundColor.GetCurrentColor();
                platform.GetComponent<Renderer>().material.shader = GameObj.FindShader("GorillaTag/UberShader");
                OwnedAssets.TrackPrimitive(platform);
                platform.transform.localScale = new Vector3(0.025f, 0.3f, 0.4f);
                platform.transform.position = NewPointer.transform.position;
                platform.transform.rotation = Quaternion.Euler(Random.Range(0, 360), Random.Range(0, 360), Random.Range(0, 360));
                Object.Destroy(platform, 1f);
                PhotonNetwork.RaiseEvent(69, new object[] { platform.transform.position, platform.transform.rotation }, new RaiseEventOptions { Receivers = ReceiverGroup.Others }, SendOptions.SendReliable);
            });
        }
        public static void ApplyFlySpeed(int index) => FlySpeed = FlySpeedAmounts[index];
        public static void ApplyPlayspaceAbuseSpeed(int index) => playspaceAbusePower = PlayspaceAbuseAmounts[index];
        public static void ApplyArmLength(int index) => armlength = ArmLengthAmounts[index];

        public static void Fly()
        {
            if (rightPrimary)
            {
                References.Player.transform.position += References.HeadCollider.transform.forward * (Time.deltaTime * FlySpeed);
                References.Rigidbody.linearVelocity = Vector3.zero;
            }
        }

        public static void TriggerFly()
        {
            if (rightTrigger > 0.5f)
            {
                References.Player.transform.position += References.HeadCollider.transform.forward * (Time.deltaTime * FlySpeed);
                References.Rigidbody.linearVelocity = Vector3.zero;
            }
        }

        /// <summary>
        /// Right trigger to fly up, left trigger to fly down.
        /// </summary>
        public static void UpDownFly()
        {
            if (rightTrigger > 0.5f)
            {
                References.Player.transform.position += Vector3.up * (Time.deltaTime * FlySpeed);
                References.Rigidbody.linearVelocity = Vector3.zero;
            }
            if (leftTrigger > 0.5f)
            {
                References.Player.transform.position += Vector3.down * (Time.deltaTime * FlySpeed);
                References.Rigidbody.linearVelocity = Vector3.zero;
            }
        }

        /// <summary>
        /// Right trigger to fly right, left trigger to fly left.
        /// </summary>
        public static void RightLeftFly()
        {
            if (rightTrigger > 0.5f)
            {
                References.Player.transform.position += References.HeadCollider.transform.right * (Time.deltaTime * FlySpeed);
                References.Rigidbody.linearVelocity = Vector3.zero;
            }
            if (leftTrigger > 0.5f)
            {
                References.Player.transform.position -= References.HeadCollider.transform.right * (Time.deltaTime * FlySpeed);
                References.Rigidbody.linearVelocity = Vector3.zero;
            }
        }

        /// <summary>
        /// Right trigger to fly forward, left trigger to fly backward.
        /// </summary>
        public static void ForwardBackwardFly()
        {
            if (rightTrigger > 0.5f)
            {
                References.Player.transform.position += References.HeadCollider.transform.forward * (Time.deltaTime * FlySpeed);
                References.Rigidbody.linearVelocity = Vector3.zero;
            }
            if (leftTrigger > 0.5f)
            {
                References.Player.transform.position -= References.HeadCollider.transform.forward * (Time.deltaTime * FlySpeed);
                References.Rigidbody.linearVelocity = Vector3.zero;
            }
        }

        private static int alarmClockIndex;

        /// <summary>
        /// Cycles your spawn point through the different alarm clocks.
        /// </summary>
        // Credits to Malachi_New <@1276116949893517363>
        public static void SetAlarmClock()
        {
            var manager = GorillaTagScripts.Subscription.AlarmClocks.AlarmClockManager.Instance;
            if (manager == null)
                return;

            var clockData = manager._clockData;
            if (clockData == null || clockData.Length == 0)
                return;

            var valid = clockData.Where(data => data.Key != "gtfc").ToArray();
            if (valid.Length == 0)
                return;

            alarmClockIndex++;
            if (alarmClockIndex > valid.Length - 1)
                alarmClockIndex = 0;

            string key = valid[alarmClockIndex].Key;
            manager.ActiveKey = key;
            PlayerPrefs.SetString("AlarmClock", key);
            PlayerPrefs.Save();
            Notifications.SendFormat("green", "SUCCESS", "Set alarm clock to " + key.ToUpper() + ".");
        }
        public static void NoclipFly()
        {
            if (rightPrimary)
            {
                References.Player.transform.position += References.HeadCollider.transform.forward * (Time.deltaTime * FlySpeed);
                References.Rigidbody.linearVelocity = Vector3.zero;
                if (!noclip)
                {
                    noclip = true;
                    UpdateClipColliders(false);
                }
            }
            else
            {
                if (noclip)
                {
                    noclip = false;
                    UpdateClipColliders(true);
                }
            }
        }

        public static void JoystickFly()
        {
            Vector2 joy = leftJoystick;

            if (Mathf.Abs(joy.x) > 0.3 || Mathf.Abs(joy.y) > 0.3)
            {
                References.Player.transform.position += References.HeadCollider.transform.forward * (Time.deltaTime * (joy.y * FlySpeed)) + References.HeadCollider.transform.right * (Time.deltaTime * (joy.x * FlySpeed));
                References.Rigidbody.linearVelocity = Vector3.zero;
            }
        }

        public static void BarkFly()
        {
            Vector3 inputDirection = new Vector3(leftJoystick.x, rightJoystick.y, leftJoystick.y);

            Vector3 playerForward = References.Player.bodyCollider.transform.forward.X_Z();
            Vector3 playerRight = References.Player.bodyCollider.transform.right.X_Z();

            Vector3 velocity = inputDirection.x * playerRight + inputDirection.y * Vector3.up + inputDirection.z * playerForward;
            velocity *= FlySpeed;
            References.Rigidbody.linearVelocity = Vector3.Lerp(References.Rigidbody.linearVelocity, velocity, 0.12875f);

            ZeroGravity();
        }

        public static void VelocityBarkFly()
        {
            if (Mathf.Abs(leftJoystick.x) > 0.3 || Mathf.Abs(leftJoystick.y) > 0.3 || Mathf.Abs(rightJoystick.x) > 0.3 || Mathf.Abs(rightJoystick.y) > 0.3)
                BarkFly();
        }

        public static void HandFly()
        {
            if (rightPrimary)
            {
                References.Player.transform.position += Controllers.GetTrueRightHand().forward * (Time.deltaTime * FlySpeed);
                References.Rigidbody.linearVelocity = Vector3.zero;
            }
        }

        public static void FlyTowardsGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                References.Player.transform.position += (lockTarget.transform.position - References.BodyCollider.transform.position) * (Time.deltaTime * FlySpeed);
                References.Rigidbody.linearVelocity = Vector3.zero;
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void SlingshotFly()
        {
            if (rightPrimary)
                References.Rigidbody.linearVelocity += References.Player.headCollider.transform.forward * (Time.deltaTime * (FlySpeed * 2));
        }

        public static void ZeroGravitySlingshotFly()
        {
            if (rightPrimary)
            {
                ZeroGravity();
                References.Rigidbody.linearVelocity += References.Player.headCollider.transform.forward * (Time.deltaTime * FlySpeed);
            }
        }
        private static float wasdPitch;
        private static bool wasdDragging;

        public static void EnableWASDFly()
        {
            lastPosition = References.Rigidbody.transform.position;
            float pitch = References.Player.GetControllerTransform(false).parent.eulerAngles.x;
            wasdPitch = pitch > 180f ? pitch - 360f : pitch;
            wasdDragging = false;
            if (XRSettings.isDeviceActive && Time.time < timeMenuStarted + 1f)
                Toggle("WASD Fly");
        }

        public static void StartLook()
        {
            float pitch = References.Player.GetControllerTransform(false).parent.eulerAngles.x;
            wasdPitch = pitch > 180f ? pitch - 360f : pitch;
            wasdDragging = false;
        }

        public static void DisableWASDFly()
        {
            MouseHands.Stop();
            References.Player.GetControllerTransform(false).parent.rotation = Quaternion.Euler(0, 0, 0);
        }

        public static void WASDLook(bool mouseHands = false)
        {
            Transform parentTransform = References.Player.GetControllerTransform(false).parent;

            float turnSpeed = 250f;
            float yaw = parentTransform.eulerAngles.y;

            if (UnityInput.GetKey(Key.LeftArrow))
                yaw -= turnSpeed * Time.deltaTime;
            if (UnityInput.GetKey(Key.RightArrow))
                yaw += turnSpeed * Time.deltaTime;
            if (UnityInput.GetKey(Key.UpArrow))
                wasdPitch -= turnSpeed * Time.deltaTime;
            if (UnityInput.GetKey(Key.DownArrow))
                wasdPitch += turnSpeed * Time.deltaTime;

            yaw += gamepadLook.x * turnSpeed * Time.deltaTime;
            wasdPitch -= gamepadLook.y * turnSpeed * Time.deltaTime;

            mouseHands &= MouseHands.enabled;
            if (Mouse.current != null && !(mouseHands && MouseHands.Holding) && (mouseHands ? Mouse.current.middleButton : Mouse.current.rightButton).isPressed)
            {
                if (!wasdDragging)
                {
                    wasdDragging = true;
                    startX = yaw;
                    startY = wasdPitch;
                    subThingy = Mouse.current.position.value.x / Screen.width;
                    subThingyZ = Mouse.current.position.value.y / Screen.height;
                }

                wasdPitch = startY - (Mouse.current.position.value.y / Screen.height - subThingyZ) * 360 * 1.33f;
                yaw = startX + (Mouse.current.position.value.x / Screen.width - subThingy) * 360 * 1.33f;
            }
            else
                wasdDragging = false;

            wasdPitch = Mathf.Clamp(wasdPitch, -89f, 89f);
            parentTransform.rotation = Quaternion.Euler(wasdPitch, yaw, 0f);

            References.LocalRig.head.rigTarget.transform.rotation = References.HeadCollider.transform.rotation;
        }

        private static float nextWalkJump;
        public static int walkSpeed = 10, walkHeight;
        private static float WalkLift => walkHeight * 0.05f * References.Player.scale;

        private static void WalkJump()
        {
            nextWalkJump = Time.time + 0.6f;
            BotAddVelocity(Vector3.up * 4f);
        }

        private static Vector3 WalkVelocity(Vector3 direction, bool sprint) =>
            direction * ((sprint ? 7f : 4f) * walkSpeed * 0.1f * References.Player.scale);

        // Nothing slows you down off the floor, so this also steers
        private static bool HoldWalkHeight(Vector3 walk)
        {
            Rigidbody body = References.Rigidbody;
            if (walkHeight == 0 || body.isKinematic || Time.time < nextWalkJump - 0.25f)
                return false;
            float s = References.Player.scale, feet = References.BodyCollider.bounds.extents.y;
            if (!Physics.Raycast(References.BodyCollider.transform.position, Vector3.down, out RaycastHit ground, feet + WalkLift + 0.3f * s, References.Player.locomotionEnabledLayers))
                return false;
            Vector3 velocity = body.linearVelocity;
            Vector3 flat = Vector3.ProjectOnPlane(velocity, Vector3.up);
            velocity += Vector3.MoveTowards(flat, walk, 30f * s * Time.deltaTime) - flat;
            velocity.y = Mathf.MoveTowards(velocity.y, Mathf.Clamp((WalkLift - (ground.distance - feet)) * 10f, -3f * s, 3f * s), 60f * s * Time.deltaTime);
            body.linearVelocity = velocity;
            return true;
        }

        public static void EnableWalkSimulator()
        {
            float pitch = References.Player.GetControllerTransform(false).parent.eulerAngles.x;
            wasdPitch = pitch > 180f ? pitch - 360f : pitch;
            wasdDragging = false;
            if (XRSettings.isDeviceActive && Time.time < timeMenuStarted + 1f)
                Toggle("Walk Simulator");
        }

        public static void DisableWalkSimulator()
        {
            if (XRSettings.isDeviceActive)
            {
                StopAutoWalk();
                return;
            }

            MouseHands.Stop();
            References.Player.GetControllerTransform(false).parent.rotation = Quaternion.Euler(0, 0, 0);
            SetRightHandHeld(false);
            walkWasGrounded = false;
            walkWasMoving = false;
            walkLeft.placed = walkRight.placed = false;
        }

        public static void WalkSimulator()
        {
            if (XRSettings.isDeviceActive)
            {
                if (rightPrimary && Time.time > nextWalkJump && WalkGrounded())
                    WalkJump();
                AutoWalk();
                if (!autoWalking)
                    HoldWalkHeight(Vector3.zero);
                return;
            }

            if (menu)
            {
                MouseHands.Update(false);
                return;
            }

            if (Builds.Moving)
            {
                MouseHands.Update(false);
                WASDLook();
                return;
            }

            bool source = sourceDriver != null;
            if (!source)
                WASDLook(true);

            Transform look = References.Player.GetControllerTransform(false).parent;
            Vector3 forward = Vector3.ProjectOnPlane(look.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(look.right, Vector3.up).normalized;

            Vector3 direction = Vector3.zero;
            if (UnityInput.GetKey(Key.W)) direction += forward;
            if (UnityInput.GetKey(Key.S)) direction -= forward;
            if (UnityInput.GetKey(Key.D)) direction += right;
            if (UnityInput.GetKey(Key.A)) direction -= right;
            direction += forward * gamepadMove.y + right * gamepadMove.x;

            bool sprint = UnityInput.GetKey(Key.LeftShift) || gamepadSprint;
            if (!source && !HoldWalkHeight(WalkVelocity(direction.normalized, sprint)) && direction != Vector3.zero)
                BotAddVelocity(direction.normalized * BotChaseSpeed * walkSpeed * 0.1f * (sprint ? 2f : 1f));

            if (!source && (UnityInput.GetKey(Key.Space) || gamepadJump) && Time.time > nextWalkJump)
                WalkJump();

            bool grabbing = ((source || !MouseHands.enabled) && Mouse.current != null && Mouse.current.leftButton.isPressed) || rightGrab;
            SetRightHandHeld(grabbing);
            ApplyHeldInput();

            AnimateWalkHands(direction != Vector3.zero, sprint, grabbing);
            MouseHands.Update();
        }

        private class WalkLimb
        {
            public bool left;
            public bool planted = true;
            public float phaseOffset;
            public float swingT;
            public Vector3 liftPoint;
            public Vector3 plantPoint;
            public Vector3 plantNormal = Vector3.up;
            public Vector3 travel;
            public Vector3 position;
            public bool placed;
        }

        private static readonly WalkLimb walkLeft = new WalkLimb { left = true };
        private static readonly WalkLimb walkRight = new WalkLimb { phaseOffset = 0.5f };
        private static readonly WalkLimb[] walkLimbs = { walkLeft, walkRight };
        private static float walkPhase;
        private static bool walkWasMoving;
        private static bool walkWasGrounded;

        private static Vector3 WalkHandDefault(bool left)
        {
            Transform head = BotHead;
            return head.position + Quaternion.Euler(0f, head.eulerAngles.y, 0f) * new Vector3(left ? -0.25f : 0.25f, -0.45f, 0.2f) * References.Player.scale;
        }

        private static bool WalkGrounded() =>
            Physics.Raycast(new Ray(References.BodyCollider.transform.position, Vector3.down), References.BodyCollider.bounds.extents.y + 0.3f * References.Player.scale + WalkLift, References.Player.locomotionEnabledLayers);

        private static (Vector3 point, Vector3 normal) WalkGroundBelow(Vector3 point, WalkLimb limb)
        {
            float s = References.Player.scale;
            if (Physics.Raycast(point + Vector3.up * 0.4f * s, Vector3.down, out RaycastHit hit, 1.3f * s + WalkLift, References.Player.locomotionEnabledLayers))
                return (hit.point, hit.normal);

            return (point, limb.planted ? limb.plantNormal : Vector3.up);
        }

        private static void WalkPlant(WalkLimb limb, (Vector3 point, Vector3 normal) spot)
        {
            limb.planted = true;
            limb.swingT = 0f;
            limb.plantPoint = spot.point;
            limb.plantNormal = spot.normal;
        }

        private static void WalkSwing(WalkLimb limb)
        {
            limb.planted = false;
            limb.swingT = 0f;
            limb.liftPoint = limb.plantPoint;
        }

        private static (Vector3 point, Vector3 normal) WalkTarget(WalkLimb limb, Vector3 travel, float swingT, float stride, float duty) =>
            WalkGroundBelow(WalkHandDefault(limb.left) + travel * (stride * ((1f - swingT) * (1f - duty) + duty / 2f)), limb);

        private static void AnimateWalkHands(bool input, bool sprint, bool grabbing)
        {
            float s = References.Player.scale;
            float stride = (sprint ? 2f : 1f) * s;
            float duty = sprint ? 0.45f : 0.65f;
            float stepHeight = (sprint ? 0.22f : 0.12f) * s;
            float dt = Time.deltaTime;
            WalkLimb[] limbs = walkLimbs;

            if (!WalkGrounded())
            {
                foreach (WalkLimb limb in limbs)
                {
                    limb.planted = false;
                    limb.swingT = 0f;
                    limb.liftPoint = limb.position;
                    Vector3 hang = WalkHandDefault(limb.left) + (Vector3.up * 0.15f + BotHead.forward * 0.1f) * s;
                    limb.position = Vector3.Lerp(limb.placed ? limb.position : hang, hang, 1f - Mathf.Pow(0.85f, dt * 50f));
                    limb.placed = true;
                    ApplyWalkHand(limb, limb.position, BotHead.forward, limb.left ? BotHead.right : -BotHead.right, grabbing);
                }

                walkWasGrounded = false;
                walkWasMoving = false;
                return;
            }

            if (!walkWasGrounded)
            {
                foreach (WalkLimb limb in limbs)
                    WalkPlant(limb, WalkGroundBelow(WalkHandDefault(limb.left), limb));

                walkWasGrounded = true;
                walkWasMoving = false;
            }

            Vector3 velocity = Vector3.ProjectOnPlane(References.Rigidbody.linearVelocity, Vector3.up);
            float speed = velocity.magnitude;
            bool moving = input && speed > 0.1f * s;

            if (moving)
            {
                Vector3 travel = velocity / speed;

                if (!walkWasMoving)
                {
                    WalkLimb swinging = limbs.FirstOrDefault(limb => !limb.planted);
                    walkPhase = swinging != null
                        ? Mathf.Repeat(duty + swinging.swingT * (1f - duty) - swinging.phaseOffset, 1f)
                        : Mathf.Repeat(duty - walkLeft.phaseOffset + 0.001f, 1f);
                }

                walkPhase = Mathf.Repeat(walkPhase + speed * dt / stride, 1f);

                foreach (WalkLimb limb in limbs)
                {
                    float p = Mathf.Repeat(walkPhase + limb.phaseOffset, 1f);
                    if (p >= duty)
                    {
                        if (limb.planted)
                            WalkSwing(limb);

                        limb.swingT = (p - duty) / (1f - duty);
                        limb.travel = travel;
                    }
                    else if (!limb.planted)
                        WalkPlant(limb, WalkTarget(limb, travel, 1f, stride, duty));
                }
            }
            else
            {
                foreach (WalkLimb limb in limbs)
                {
                    WalkLimb other = limb == walkLeft ? walkRight : walkLeft;
                    limb.travel = Vector3.zero;

                    if (!limb.planted)
                    {
                        limb.swingT += dt / 0.18f;
                        if (limb.swingT >= 1f)
                            WalkPlant(limb, WalkGroundBelow(WalkHandDefault(limb.left), limb));
                    }
                    else if (other.planted)
                    {
                        float error = Vector3.Distance(limb.plantPoint, WalkGroundBelow(WalkHandDefault(limb.left), limb).point);
                        float otherError = Vector3.Distance(other.plantPoint, WalkGroundBelow(WalkHandDefault(other.left), other).point);
                        if (error > 0.18f * s && error >= otherError)
                            WalkSwing(limb);
                    }
                }
            }

            walkWasMoving = moving;

            foreach (WalkLimb limb in limbs)
            {
                Vector3 position;
                Vector3 normal;
                float curl = 0f;
                float rate;

                if (limb.planted)
                {
                    position = limb.plantPoint;
                    normal = limb.plantNormal;
                    rate = 0.7f;
                }
                else
                {
                    var target = limb.travel == Vector3.zero ? WalkGroundBelow(WalkHandDefault(limb.left), limb) : WalkTarget(limb, limb.travel, limb.swingT, stride, duty);
                    float t = Mathf.SmoothStep(0f, 1f, limb.swingT);
                    float arc = Mathf.Sin(limb.swingT * Mathf.PI);
                    normal = Vector3.Slerp(limb.plantNormal, target.normal, t);
                    position = Vector3.Lerp(limb.liftPoint, target.point, t) + normal * stepHeight * arc;
                    curl = 25f * arc;
                    rate = 0.6f;
                }

                limb.position = limb.placed ? Vector3.Lerp(limb.position, position, 1f - Mathf.Pow(1f - rate, dt * 50f)) : position;
                limb.placed = true;

                Vector3 forward = Vector3.ProjectOnPlane(BotHead.forward, normal).normalized;
                if (forward == Vector3.zero)
                    forward = BotHead.forward;

                Vector3 right = Vector3.Cross(normal, forward);
                forward = Quaternion.AngleAxis(curl, right) * forward;
                ApplyWalkHand(limb, limb.position, forward, limb.left ? right : -right, grabbing);
            }
        }

        private static void ApplyWalkHand(WalkLimb limb, Vector3 position, Vector3 forward, Vector3 up, bool grabbing)
        {
            Transform head = BotHead;
            Transform controller = limb.left ? References.Player.LeftHand.controllerTransform : References.Player.RightHand.controllerTransform;

            if (grabbing && !limb.left)
            {
                controller.position = head.position + head.forward * 0.4f + head.right * 0.2f;
                return;
            }

            controller.position = position;
            controller.rotation = Quaternion.LookRotation(forward, up);
        }

        private static SourceMovementDriver sourceDriver;

        public static bool SourceNoclip => sourceDriver != null && sourceDriver.Noclip;

        public static float sourceJumpHeight = 1f;
        public static float sourceSpeed = 1f;
        public static float sourceAcceleration = 1f;
        public static float sourceAirAcceleration = 1f;
        public static float sourceFriction = 1f;

        public static void EnableSourceMovement()
        {
            if (sourceDriver != null)
                return;

            SourceMovementPatch.enabled = true;
            sourceDriver = References.Player.gameObject.AddComponent<SourceMovementDriver>();
        }

        public static void RestartSourceMovement()
        {
            if (sourceDriver == null)
                return;

            DisableSourceMovement();
            EnableSourceMovement();
        }

        public static void DisableSourceMovement()
        {
            SourceMovementPatch.enabled = false;
            SourceMovementPatch.Release();

            if (sourceDriver != null)
                Object.Destroy(sourceDriver);

            sourceDriver = null;
        }

        public class SourceMovementDriver : MonoBehaviour
        {
            private static float Accel => 200f * sourceAcceleration;
            private static float AirAccel => 300f * sourceAirAcceleration;
            private static float MaxSpeed => 6.4f * sourceSpeed;
            private const float MaxAirSpeed = 0.6f;
            private static float Friction => 8f * sourceFriction;
            private static float JumpForce => 3f * Mathf.Sqrt(sourceJumpHeight);
            private const float JumpBuffer = 0.1f;
            private const float NoclipSpeed = 3f;
            private const float NoclipAccel = 5f;
            private const float NoclipFriction = 4f;
            private const float Sensitivity = 0.333f;
            private const string SoundPath = "Audio/Mods/Movement/SourceMovement/";

            private static readonly string[] SoundNames = { "valve", "walk", "music", "jump1", "jump2", "jump3", "jump4" };

            private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
            private AudioSource sfxSource;
            private AudioSource walkSource;
            private AudioSource musicSource;

            private float lastJumpPress = -1f;
            private float nextJumpSound;
            private float fastStartTime = -1f;
            private float rotX;
            private float rotY;
            private bool cursorLocked = true;
            private bool onGround;
            private bool stickHeld;
            private readonly List<Collider> passedThrough = new List<Collider>();
            private Voices.Clip musicVoice;
            private Voices.Clip walkVoice;

            private static bool Sfx => !Manager.GetIndex("Disable Source SFX").enabled;
            private static bool Bgm => !Manager.GetIndex("Disable Source BGM").enabled;
            private static bool NetworkAll => Manager.GetIndex("Network All Source Sounds").enabled;
            private static bool CanNetwork => iiMenu.Core.Networking.InRoom && iiMenu.Patches.Voice.VoiceRecorder.enabled;
            private static bool NetworkedBgm => !Manager.GetIndex("Disable Source Networked BGM").enabled;
            private static bool HeadRotation => Manager.GetIndex("Source Head Rotation").enabled;

            public bool Noclip { get; private set; }

            private void Awake()
            {
                sfxSource = CreateSource(false);
                walkSource = CreateSource(true);
                musicSource = CreateSource(true);

                foreach (string soundName in SoundNames)
                {
                    string name = soundName;
                    LoadServerSound($"{SoundPath}{name}.ogg", clip =>
                    {
                        if (clip == null)
                            return;

                        clips[name] = clip;
                        if (name == "valve" && this != null)
                            PlaySfx("valve");
                    });
                }

                Transform look = References.Player.GetControllerTransform(false).parent;
                rotX = look.eulerAngles.x > 180f ? look.eulerAngles.x - 360f : look.eulerAngles.x;
                rotY = look.eulerAngles.y;
            }

            private AudioSource CreateSource(bool loop)
            {
                AudioSource source = new GameObject("SourceMovementAudio").AddComponent<AudioSource>();
                source.transform.SetParent(transform, false);
                source.spatialBlend = 0f;
                source.loop = loop;
                return source;
            }

            private void PlaySfx(string name, float volume = 1f)
            {
                if (!Sfx || !clips.TryGetValue(name, out AudioClip clip))
                    return;

                sfxSource.volume = musicSource.isPlaying ? volume / 2f : volume;
                sfxSource.PlayOneShot(clip);

                if (NetworkAll && CanNetwork)
                {
                    Voices.Clip voice = Voices.Get().AudioClip(clip);
                    if (voice != null)
                    {
                        voice.Volume = sfxSource.volume;
                        voice.PlaysLocally = true;
                    }
                }
            }

            private void Update()
            {
                if (UnityInput.GetKey(Key.Space) || rightPrimary || gamepadJump)
                    lastJumpPress = Time.time;

                if (XRSettings.isDeviceActive)
                {
                    if (leftJoystickClick && !stickHeld)
                        SetNoclip(!Noclip);
                    stickHeld = leftJoystickClick;
                    return;
                }

                if (UnityInput.GetKeyDown(Key.V) && !menu && !FortniteEmotes.IsPlaying)
                    SetNoclip(!Noclip);

                if (UnityInput.GetKeyDown(Key.C))
                    cursorLocked = !cursorLocked;

                bool lockCursor = cursorLocked && !menu;
                Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !lockCursor;

                if (lockCursor && Mouse.current != null)
                {
                    Vector2 delta = Mouse.current.delta.ReadValue();
                    rotX = Mathf.Clamp(rotX - delta.y * Sensitivity, -90f, 90f);
                    rotY += delta.x * Sensitivity;
                    References.Player.GetControllerTransform(false).parent.rotation = Quaternion.Euler(rotX, rotY, 0f);
                }

                if (HeadRotation)
                    References.LocalRig.head.rigTarget.rotation = References.HeadCollider.transform.rotation;
            }

            private void SetNoclip(bool on)
            {
                if (Noclip == on)
                    return;

                Noclip = on;
                if (on)
                {
                    int solid = References.Player.locomotionEnabledLayers;
                    foreach (Collider collider in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    {
                        if (!collider.enabled || collider.isTrigger || (solid & (1 << collider.gameObject.layer)) == 0)
                            continue;
                        if (collider.attachedRigidbody != null && !collider.attachedRigidbody.isKinematic)
                            continue;

                        collider.enabled = false;
                        passedThrough.Add(collider);
                    }

                    References.Player.SetGravityOverride(this, _ => { });
                    onGround = false;
                    fastStartTime = -1f;
                    StopSoundtrack();
                    UpdateWalkSound(false);
                    return;
                }

                foreach (Collider collider in passedThrough)
                    if (collider != null)
                        collider.enabled = true;

                passedThrough.Clear();
                References.Player.UnsetGravityOverride(this);
            }

            private void Fly(Rigidbody body)
            {
                Transform look = References.HeadCollider.transform;
                Vector3 wish = Vector3.zero;

                if (!menu)
                {
                    if (UnityInput.GetKey(Key.W)) wish += look.forward;
                    if (UnityInput.GetKey(Key.S)) wish -= look.forward;
                    if (UnityInput.GetKey(Key.D)) wish += look.right;
                    if (UnityInput.GetKey(Key.A)) wish -= look.right;
                    if (UnityInput.GetKey(Key.Space)) wish += Vector3.up;
                    if (UnityInput.GetKey(Key.LeftCtrl)) wish -= Vector3.up;

                    bool vr = XRSettings.isDeviceActive;
                    Vector2 stick = vr ? leftJoystick : gamepadMove;
                    if (stick.magnitude > 0.05f)
                        wish += look.forward * stick.y + look.right * stick.x;
                    float rise = vr ? rightJoystick.y : gamepadVertical;
                    if (Mathf.Abs(rise) > 0.1f)
                        wish += Vector3.up * rise;
                }

                float top = MaxSpeed * NoclipSpeed;
                if (UnityInput.GetKey(Key.LeftShift))
                    top /= 2f;

                Vector3 velocity = body.linearVelocity;
                float speed = velocity.magnitude;
                if (speed > 0f)
                    velocity *= Mathf.Max(speed - Mathf.Max(speed, top / 4f) * NoclipFriction * Time.fixedDeltaTime, 0f) / speed;

                wish = Vector3.ClampMagnitude(wish, 1f) * top;
                float missing = wish.magnitude - Vector3.Dot(velocity, wish.normalized);
                if (missing > 0f)
                    velocity += wish.normalized * Mathf.Min(missing, NoclipAccel * wish.magnitude * Time.fixedDeltaTime);

                body.linearVelocity = velocity;
            }

            private void FixedUpdate()
            {
                Rigidbody body = References.Rigidbody;
                if (Noclip)
                {
                    Fly(body);
                    return;
                }

                Vector2 input = Vector2.zero;

                if (!menu)
                {
                    if (UnityInput.GetKey(Key.A)) input.x -= 1f;
                    if (UnityInput.GetKey(Key.D)) input.x += 1f;
                    if (UnityInput.GetKey(Key.S)) input.y -= 1f;
                    if (UnityInput.GetKey(Key.W)) input.y += 1f;

                    Vector2 pad = XRSettings.isDeviceActive ? leftJoystick : gamepadMove;
                    if (body.linearVelocity.magnitude > MaxSpeed * 3f)
                        pad.y = 0f;
                    if (pad.magnitude > 0.05f)
                        input += pad.normalized;
                }

                onGround = CheckGround();

                Vector3 velocity = body.linearVelocity;
                if (onGround && !Jumping && velocity.sqrMagnitude > 0f)
                {
                    float speed = velocity.magnitude;
                    velocity *= Mathf.Max(speed - speed * Friction * Time.fixedDeltaTime, 0f) / speed;
                }

                velocity += CalculateMovement(input, velocity);
                body.linearVelocity = velocity;

                if (velocity.magnitude > MaxSpeed * 2f)
                {
                    if (fastStartTime < 0f)
                        fastStartTime = Time.time;
                }
                else
                {
                    fastStartTime = -1f;
                    StopSoundtrack();
                }

                UpdateWalkSound(onGround && input.magnitude > 0f);
            }

            private bool Jumping => UnityInput.GetKey(Key.Space) || rightPrimary || gamepadJump;

            private Vector3 CalculateMovement(Vector2 input, Vector3 velocity)
            {
                float accel = onGround ? Accel : AirAccel;
                float maxSpeed = onGround ? MaxSpeed : MaxAirSpeed;

                Quaternion facing = Quaternion.Euler(0f, References.HeadCollider.transform.eulerAngles.y, 0f);
                Vector3 inputVelocity = facing * new Vector3(input.x * accel, 0f, input.y * accel);
                Vector3 aligned = new Vector3(inputVelocity.x, 0f, inputVelocity.z) * Time.fixedDeltaTime;

                Vector3 current = new Vector3(velocity.x, 0f, velocity.z);
                float max = Mathf.Max(0f, 1f - current.magnitude / maxSpeed);
                float dot = Vector3.Dot(current, aligned);

                Vector3 result = Vector3.Lerp(aligned, aligned * max, dot);
                result += GetJumpVelocity(velocity.y);
                return result;
            }

            private Vector3 GetJumpVelocity(float yVelocity)
            {
                if (Time.time >= lastJumpPress + JumpBuffer || yVelocity >= JumpForce || !onGround)
                    return Vector3.zero;

                if (Time.time > nextJumpSound)
                {
                    PlaySfx("jump" + Random.Range(1, 4));
                    nextJumpSound = Time.time + JumpBuffer;
                }

                if (fastStartTime >= 0f && Time.time > fastStartTime + 2.7f)
                    PlaySoundtrack();

                lastJumpPress = -1f;
                return new Vector3(0f, JumpForce - yVelocity, 0f);
            }

            private bool CheckGround() => HumanRig.HeldUp ? HumanRig.Grounded :
                Physics.Raycast(new Ray(References.BodyCollider.transform.position, Vector3.down), References.BodyCollider.bounds.extents.y + 0.1f, References.Player.locomotionEnabledLayers);

            private void UpdateWalkSound(bool walking)
            {
                if (walking && Sfx && clips.TryGetValue("walk", out AudioClip clip))
                {
                    if (!walkSource.isPlaying)
                    {
                        walkSource.clip = clip;
                        walkSource.Play();
                    }

                    if (NetworkAll && CanNetwork && (walkVoice == null || !Voices.Get().AudioClips.Contains(walkVoice)))
                    {
                        walkVoice = Voices.Get().AudioClip(clip);
                        if (walkVoice != null)
                        {
                            walkVoice.Looping = true;
                            walkVoice.PlaysLocally = true;
                        }
                    }
                }
                else
                {
                    if (walkSource.isPlaying)
                        walkSource.Pause();

                    StopVoice(ref walkVoice);
                }
            }

            private void PlaySoundtrack()
            {
                if (!Sfx || !Bgm || musicSource.isPlaying || !clips.TryGetValue("music", out AudioClip clip))
                    return;

                musicSource.clip = clip;
                musicSource.volume = 1f;
                musicSource.Play();

                if (NetworkedBgm && CanNetwork)
                {
                    musicVoice = Voices.Get().AudioClip(clip);
                    if (musicVoice != null)
                    {
                        musicVoice.Looping = true;
                        musicVoice.PlaysLocally = true;
                    }
                }
            }

            private void StopSoundtrack()
            {
                if (!musicSource.isPlaying)
                    return;

                musicSource.Stop();
                StopVoice(ref musicVoice);
            }

            private static void StopVoice(ref Voices.Clip voice)
            {
                if (voice == null)
                    return;

                Voices.Get().StopAudioClip(voice);
                voice = null;
            }

            private void OnDestroy()
            {
                SetNoclip(false);
                StopVoice(ref musicVoice);
                StopVoice(ref walkVoice);

                foreach (AudioSource source in new[] { sfxSource, walkSource, musicSource })
                    if (source != null)
                        Destroy(source.gameObject);

                if (!XRSettings.isDeviceActive)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    References.Player.GetControllerTransform(false).parent.rotation = Quaternion.identity;
                }
            }
        }

        public static void WASDFly()
        {
            if (LucyGhost.Floating || Builds.Moving)
            {
                MouseHands.Update(false);
                if (!menu && !LucyGhost.Floating)
                    WASDLook();
                return;
            }

            bool stationary = !Manager.GetIndex("Disable Stationary WASD Fly").enabled && !MouseHands.Pushing;
            bool keys = !menu;

            bool W = keys && UnityInput.GetKey(Key.W);
            bool A = keys && UnityInput.GetKey(Key.A);
            bool S = keys && UnityInput.GetKey(Key.S);
            bool D = keys && UnityInput.GetKey(Key.D);
            bool Space = keys && UnityInput.GetKey(Key.Space);
            bool Ctrl = keys && UnityInput.GetKey(Key.LeftCtrl);
            bool Shift = keys && UnityInput.GetKey(Key.LeftShift);
            bool Alt = keys && UnityInput.GetKey(Key.LeftAlt);

            bool LeftArrow = keys && UnityInput.GetKey(Key.LeftArrow);
            bool RightArrow = keys && UnityInput.GetKey(Key.RightArrow);
            bool UpArrow = keys && UnityInput.GetKey(Key.UpArrow);
            bool DownArrow = keys && UnityInput.GetKey(Key.DownArrow);

            bool padMoving = keys && (gamepadMove != Vector2.zero || gamepadVertical != 0f);

            if (stationary || W || A || S || D || Space || Ctrl || padMoving)
                References.Rigidbody.linearVelocity = Vector3.zero;

            if (!menu)
            {
                WASDLook(true);

                float speed = FlySpeed;
                if (Shift || gamepadSprint)
                    speed *= 2f;
                else if (Alt)
                    speed /= 2;

                if (W)
                    References.Rigidbody.transform.position += References.Player.GetControllerTransform(false).parent.forward * (Time.deltaTime * speed);

                if (S)
                    References.Rigidbody.transform.position += References.Player.GetControllerTransform(false).parent.forward * (Time.deltaTime * -speed);

                if (A)
                    References.Rigidbody.transform.position += References.Player.GetControllerTransform(false).parent.right * (Time.deltaTime * -speed);

                if (D)
                    References.Rigidbody.transform.position += References.Player.GetControllerTransform(false).parent.right * (Time.deltaTime * speed);

                if (Space)
                    References.Rigidbody.transform.position += new Vector3(0f, Time.deltaTime * speed, 0f);

                if (Ctrl)
                    References.Rigidbody.transform.position += new Vector3(0f, Time.deltaTime * -speed, 0f);

                Transform padLook = References.Player.GetControllerTransform(false).parent;
                References.Rigidbody.transform.position += (padLook.forward * gamepadMove.y + padLook.right * gamepadMove.x + Vector3.up * gamepadVertical) * (Time.deltaTime * speed);
            }

            if (!W && !A && !S && !D && !Space && !Ctrl && !padMoving && lastPosition != Vector3.zero && stationary)
                References.Rigidbody.transform.position = lastPosition;
            else
                lastPosition = References.Rigidbody.transform.position;

            MouseHands.Update(keys);
        }
        public static void ApplyDriveSpeed(int index) => driveSpeed = DriveSpeedAmounts[index];

        public static void ApplyFastRopesSpeed(int index) => RopeAttach.amplifier = FastRopesSpeedAmounts[index];
        public static void Drive()
        {
            Vector2 joy = leftJoystick;
            driveLerpDirection = Vector2.Lerp(driveLerpDirection, joy, 0.05f);

            Vector3 addition = References.BodyCollider.transform.forward * driveLerpDirection.y + References.BodyCollider.transform.right * driveLerpDirection.x;
            Physics.Raycast(References.BodyCollider.transform.position - new Vector3(0f, 0.2f, 0f), Vector3.down, out var Ray, 512f, References.Player.locomotionEnabledLayers);
            Vector3 targetVelocity = addition * driveSpeed;

            if (Ray.distance < 0.2f && (Mathf.Abs(driveLerpDirection.x) > 0.05f || Mathf.Abs(driveLerpDirection.y) > 0.05f))
                References.Rigidbody.linearVelocity = new Vector3(targetVelocity.x, References.Rigidbody.linearVelocity.y, targetVelocity.z);
        }

        public static void HardDrive()
        {
            bool elevatedStickyDrive = Manager.GetIndex("Elevated Sticky Drive").enabled;
            if ((Mathf.Abs(leftJoystick.x) > 0.05f || Mathf.Abs(leftJoystick.y) > 0.05f) && closePosition == Vector3.zero)
            {
                Vector3 direction = References.BodyCollider.transform.forward * leftJoystick.y
                                  + References.BodyCollider.transform.right * leftJoystick.x;

                Vector3 raycastPosition = References.BodyCollider.transform.position
                    + Vector3.up * 5f
                    + direction * (Time.deltaTime * driveSpeed);
                Physics.Raycast(raycastPosition, Vector3.down, out var Ray, 50f, References.Player.locomotionEnabledLayers);

                Vector3 targetPosition = Ray.point == Vector3.zero ? raycastPosition : Ray.point;

                TeleportPlayer(targetPosition + Vector3.up * (elevatedStickyDrive ? 0.7f : 0.2f));
                References.Rigidbody.linearVelocity = Vector3.zero;
            }
        }
        public static void Dash()
        {
            if (rightPrimary && !previousDash)
                References.Rigidbody.linearVelocity += References.Player.headCollider.transform.forward * FlySpeed;

            previousDash = rightPrimary;
        }
        private static bool previousDashBack, previousDashLeft, previousDashRight;
        public static void DashBack()
        {
            if (rightPrimary && !previousDashBack)
                References.Rigidbody.linearVelocity -= References.Player.headCollider.transform.forward * FlySpeed;

            previousDashBack = rightPrimary;
        }
        public static void DashLeft()
        {
            if (rightPrimary && !previousDashLeft)
                References.Rigidbody.linearVelocity -= References.Player.headCollider.transform.right * FlySpeed;

            previousDashLeft = rightPrimary;
        }
        public static void DashRight()
        {
            if (rightPrimary && !previousDashRight)
                References.Rigidbody.linearVelocity += References.Player.headCollider.transform.right * FlySpeed;

            previousDashRight = rightPrimary;
        }

        private static Vector3 lastLeftHandDragPos, lastRightHandDragPos;
        public static void PlaySpaceDrag()
        {
            if (leftGrab)
                References.Rigidbody.linearVelocity -= (References.LeftHand.position - lastLeftHandDragPos) * (scaleWithPlayer ? References.Player.scale : 1f) * 10f;
            lastLeftHandDragPos = References.LeftHand.position;

            if (rightGrab)
                References.Rigidbody.linearVelocity -= (References.RightHand.position - lastRightHandDragPos) * (scaleWithPlayer ? References.Player.scale : 1f) * 10f;
            lastRightHandDragPos = References.RightHand.position;
        }




        public static void ReverseVelocity()
        {
            if (Time.time < nextrevTime)
                return;

            if (rightPrimary)
            {
                References.Rigidbody.linearVelocity = -References.Rigidbody.linearVelocity;

                nextrevTime = Time.time + revCooldown;
            }
        }
        public static void BirdFly()
        {
            const float climb = 4f, cruise = 8f, sink = 1.5f;
            float s = References.Player.scale, delta = Time.deltaTime;
            Rigidbody body = References.Rigidbody;
            if (body.isKinematic || Vector3.Distance(References.LeftHand.position, References.RightHand.position) < 0.9f * s)
                return;
            if (!InputDevices.GetDeviceAtXRNode(XRNode.LeftHand).TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceVelocity, out Vector3 left) ||
                !InputDevices.GetDeviceAtXRNode(XRNode.RightHand).TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceVelocity, out Vector3 right))
                return;

            Vector3 velocity = body.linearVelocity / s, look = Vector3.ProjectOnPlane(References.HeadCollider.transform.forward, Vector3.up).normalized;
            float rise = velocity.y;
            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);

            if (left.y < -0.5f && right.y < -0.5f)
            {
                float stroke = Mathf.Min(-(left.y + right.y) / 2f, 4f) * delta;
                rise = Mathf.Max(rise, Mathf.Min(rise + stroke * 12f, climb));
                if (Vector3.Dot(flat, look) < cruise)
                    flat += look * (stroke * 4f);
            }

            if (!WalkGrounded())
            {
                if (rise < -sink)
                {
                    float slowed = Mathf.MoveTowards(rise, -sink, 25f * delta);
                    if (flat.magnitude < cruise)
                        flat += look * ((slowed - rise) * 0.4f);
                    rise = slowed;
                }
                flat = Vector3.RotateTowards(flat, look * flat.magnitude, 1.5f * delta, 0f);
            }

            body.linearVelocity = new Vector3(flat.x, rise, flat.z) * s;
        }

        public static void IronMan()
        {
            Rigidbody rb = References.Rigidbody;

            if (leftPrimary)
            {
                Vector3 leftForce = FlySpeed * -References.LeftHand.right;
                rb.AddForce(leftForce * Time.deltaTime, ForceMode.VelocityChange);

                float hapticStrength = References.Tagger.tapHapticStrength / 50f * rb.linearVelocity.magnitude;
                References.Tagger.StartVibration(true, hapticStrength, References.Tagger.tapHapticDuration);
            }

            if (rightPrimary)
            {
                Vector3 rightForce = FlySpeed * References.RightHand.right;
                rb.AddForce(rightForce * Time.deltaTime, ForceMode.VelocityChange);

                float hapticStrength = References.Tagger.tapHapticStrength / 50f * rb.linearVelocity.magnitude;
                References.Tagger.StartVibration(false, hapticStrength, References.Tagger.tapHapticDuration);
            }
        }
        public static BalloonHoldable GetTargetBalloon()
        {
            foreach (BalloonHoldable balloo in GetAllType<BalloonHoldable>())
            {
                if (balloo.gameObject.activeInHierarchy && balloo.IsMyItem())
                    return balloo;
            }
            if (Time.time > loaoalsode)
            {
                Notifications.SendFormat("red", "ERROR", "You must equip a balloon.");
                loaoalsode = Time.time + 1f;
            }
            return null;
        }

        private static LineRenderer leftWeb;
        private static LineRenderer rightWeb;

        // Spider Man left and right, then Grappling Hooks left and right
        private static readonly LineRenderer[] grappleLines = new LineRenderer[4];
        private static readonly bool[] grappleLineHeld = new bool[4];

        private static void DrawGrappleLine(int slot, bool held, Vector3 start, Vector3 end, Color startColor, Color endColor)
        {
            LineRenderer liner = grappleLines[slot];
            if (liner == null || grappleLineHeld[slot] != held)
            {
                ClearGrappleLine(slot);

                liner = new GameObject("Line").AddComponent<LineRenderer>();
                liner.material.shader = GameObj.FindShader(held ? "GorillaTag/UberShader" : "Sprites/Default");
                OwnedAssets.Track(liner.gameObject, liner.material);
                liner.startWidth = 0.025f;
                liner.endWidth = 0.025f;
                liner.positionCount = 2;
                liner.useWorldSpace = true;

                grappleLines[slot] = liner;
                grappleLineHeld[slot] = held;
            }

            liner.numCapVertices = smoothLines ? 10 : 0;
            liner.numCornerVertices = smoothLines ? 5 : 0;
            liner.startColor = startColor;
            liner.endColor = endColor;
            liner.SetPosition(0, start);
            liner.SetPosition(1, end);
        }

        private static void ClearGrappleLine(int slot)
        {
            if (grappleLines[slot] != null)
                Object.Destroy(grappleLines[slot].gameObject);

            grappleLines[slot] = null;
        }

        private static void DrawWeb(bool left, Vector3 start, Vector3 end)
        {
            if (Manager.GetIndex("Legacy Spider Webs").enabled)
            {
                ClearWeb(left);
                DrawGrappleLine(left ? 0 : 1, true, start, end, Color.red, Color.red);
                return;
            }

            ClearGrappleLine(left ? 0 : 1);

            const int steps = 16;
            LineRenderer web = left ? leftWeb : rightWeb;

            if (web == null)
            {
                GameObject line = new GameObject("SpiderWeb");
                web = line.AddComponent<LineRenderer>();
                if (smoothLines)
                {
                    web.numCapVertices = 10;
                    web.numCornerVertices = 5;
                }
                web.startColor = Color.red;
                web.endColor = Color.red;
                web.startWidth = 0.025f;
                web.endWidth = 0.025f;
                web.useWorldSpace = true;
                web.material.shader = GameObj.FindShader("GorillaTag/UberShader");
                OwnedAssets.Track(web.gameObject, web.material);
                web.positionCount = steps;

                for (int i = 0; i < steps; i++)
                    web.SetPosition(i, Vector3.Lerp(start, end, i / (steps - 1f)));

                line.AddComponent<RopePhysics>();

                if (left)
                    leftWeb = web;
                else
                    rightWeb = web;
            }

            RopePhysics physics = web.GetComponent<RopePhysics>();
            physics.segmentLength = Vector3.Distance(start, end) / (steps - 1) * 1.1f;
            physics.SetStartPosition(start);
            physics.SetEndPosition(end);
        }

        private static void ClearWeb(bool left)
        {
            if (left)
            {
                if (leftWeb != null)
                    Object.Destroy(leftWeb.gameObject);

                leftWeb = null;
            }
            else
            {
                if (rightWeb != null)
                    Object.Destroy(rightWeb.gameObject);

                rightWeb = null;
            }
        }

        public static void SpiderMan()
        {
            if (leftGrab)
            {
                if (!isLeftGrappling)
                {
                    isLeftGrappling = true;
                    References.Rigidbody.linearVelocity += References.LeftHand.forward * 5f;
                    if (Networking.InRoom)
                    {
                        References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.All, 89, true, 0.1f);
                    }
                    else
                        References.LocalRig.PlayHandTapLocal(89, true, 999999f);

                    RPCProtection();

                    leftgrapplePoint = References.LeftHand.position + References.LeftHand.forward * 16f;

                    leftjoint = References.Tagger.gameObject.AddComponent<SpringJoint>();
                    leftjoint.autoConfigureConnectedAnchor = false;
                    leftjoint.connectedAnchor = leftgrapplePoint;

                    float leftdistanceFromPoint = Vector3.Distance(References.Rigidbody.position, leftgrapplePoint);

                    leftjoint.maxDistance = leftdistanceFromPoint * 0.8f;
                    leftjoint.minDistance = leftdistanceFromPoint * 0.25f;

                    leftjoint.spring = 10f;
                    leftjoint.damper = 50f;
                    leftjoint.massScale = 12f;
                }

                DrawWeb(true, References.LeftHand.position, leftgrapplePoint);
            }
            else
            {
                Vector3 EndPosition = References.LeftHand.position + References.LeftHand.forward * 16f;
                ClearWeb(true);

                DrawGrappleLine(0, false, References.LeftHand.position, EndPosition, backgroundColor.GetCurrentColor() - new Color32(0, 0, 0, 128), backgroundColor.GetCurrentColor(0.5f) - new Color32(0, 0, 0, 128));

                isLeftGrappling = false;
                Object.Destroy(leftjoint);
            }

            if (rightGrab)
            {
                if (!isRightGrappling)
                {
                    isRightGrappling = true;
                    References.Rigidbody.linearVelocity += References.RightHand.forward * 5f;
                    if (Networking.InRoom)
                    {
                        References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.All, 89, false, 0.1f);
                        RPCProtection();
                    }
                    else
                        References.LocalRig.PlayHandTapLocal(89, false, 999999f);

                    rightgrapplePoint = References.RightHand.position + References.RightHand.forward * 16f;

                    if (rightgrapplePoint == Vector3.zero)
                        rightgrapplePoint = References.RightHand.position + References.RightHand.forward * 512f;

                    rightjoint = References.Tagger.gameObject.AddComponent<SpringJoint>();
                    rightjoint.autoConfigureConnectedAnchor = false;
                    rightjoint.connectedAnchor = rightgrapplePoint;

                    float rightdistanceFromPoint = Vector3.Distance(References.Rigidbody.position, rightgrapplePoint);

                    rightjoint.maxDistance = rightdistanceFromPoint * 0.8f;
                    rightjoint.minDistance = rightdistanceFromPoint * 0.25f;

                    rightjoint.spring = 10f;
                    rightjoint.damper = 50f;
                    rightjoint.massScale = 12f;
                }

                DrawWeb(false, References.RightHand.position, rightgrapplePoint);
            }
            else
            {
                Vector3 EndPosition = References.RightHand.position + References.RightHand.forward * 16f;
                ClearWeb(false);

                DrawGrappleLine(1, false, References.RightHand.position, EndPosition, backgroundColor.GetCurrentColor() - new Color32(0, 0, 0, 128), backgroundColor.GetCurrentColor(0.5f) - new Color32(0, 0, 0, 128));

                isRightGrappling = false;
                Object.Destroy(rightjoint);
            }
        }

        public static void GrapplingHooks()
        {
            if (leftGrab)
            {
                if (!isLeftGrappling)
                {
                    isLeftGrappling = true;
                    References.Rigidbody.linearVelocity += References.LeftHand.forward * 5f;
                    if (Networking.InRoom)
                    {
                        References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.All, 89, true, 0.1f);
                    }
                    else
                        References.LocalRig.PlayHandTapLocal(89, true, 999999f);

                    RPCProtection();
                    leftgrapplePoint = References.LeftHand.position + References.LeftHand.forward * 16f;
                }
                else
                    References.Rigidbody.linearVelocity += Vector3.Normalize(leftgrapplePoint - References.LeftHand.position) * 0.5f;

                DrawGrappleLine(2, true, References.LeftHand.position, leftgrapplePoint, Color.gray, Color.gray);
            }
            else
            {
                Vector3 EndPosition = References.LeftHand.position + References.LeftHand.forward * 16f;

                DrawGrappleLine(2, false, References.LeftHand.position, EndPosition, backgroundColor.GetCurrentColor() - new Color32(0, 0, 0, 128), backgroundColor.GetCurrentColor(0.5f) - new Color32(0, 0, 0, 128));

                isLeftGrappling = false;
                Object.Destroy(leftjoint);
            }

            if (rightGrab)
            {
                if (!isRightGrappling)
                {
                    isRightGrappling = true;
                    References.Rigidbody.linearVelocity += References.RightHand.forward * 5f;
                    if (Networking.InRoom)
                    {
                        References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.All, 89, false, 0.1f);
                        RPCProtection();
                    }
                    else
                        References.LocalRig.PlayHandTapLocal(89, false, 999999f);

                    rightgrapplePoint = References.RightHand.position + References.RightHand.forward * 16f;
                }
                else
                    References.Rigidbody.linearVelocity += Vector3.Normalize(rightgrapplePoint - References.RightHand.position) * 0.5f;

                DrawGrappleLine(3, true, References.RightHand.position, rightgrapplePoint, Color.gray, Color.gray);
            }
            else
            {
                Vector3 EndPosition = References.RightHand.position + References.RightHand.forward * 16f;

                DrawGrappleLine(3, false, References.RightHand.position, EndPosition, backgroundColor.GetCurrentColor() - new Color32(0, 0, 0, 128), backgroundColor.GetCurrentColor(0.5f) - new Color32(0, 0, 0, 128));

                isRightGrappling = false;
            }
        }

        public static void DisableSpiderMan()
        {
            ClearWeb(true);
            ClearWeb(false);
            for (int i = 0; i < grappleLines.Length; i++)
                ClearGrappleLine(i);

            isLeftGrappling = false;
            Object.Destroy(leftjoint);
            isRightGrappling = false;
            Object.Destroy(rightjoint);
        }

        public static void NetworkedGrappleMods()
        {
            if (Manager.GetIndex("Spider Man").enabled || Manager.GetIndex("Grappling Hooks").enabled)
            {
                if (isLeftGrappling || isRightGrappling)
                {
                    BalloonHoldable tb = GetTargetBalloon();
                    if (tb == null)
                        return;

                    tb.balloonState = BalloonHoldable.BalloonStates.Normal;
                    tb.maxDistanceFromOwner = float.MaxValue;

                    tb.rigidbodyInstance.isKinematic = true;
                    BalloonDynamics dynamics = tb.gameObject.GetComponent<BalloonDynamics>();
                    dynamics.stringLength = 512f;
                    dynamics.stringStrength = 512f;
                    dynamics.enableDynamics = false;

                    if (tb != null)
                    {
                        if (isLeftGrappling || isRightGrappling)
                        {
                            if (!tb.lineRenderer.enabled)
                                tb.currentState = TransferrableObject.PositionState.InLeftHand;
                        }

                        if (isLeftGrappling)
                        {
                            tb.transform.position = leftgrapplePoint;
                            tb.transform.LookAt(References.LeftHand.position);
                        }
                        else
                        {
                            tb.transform.position = rightgrapplePoint;
                            tb.transform.LookAt(References.RightHand.position);
                            tb.transform.Rotate(Vector3.left, 90f, Space.Self);
                        }
                    }
                }
                else
                {
                    BalloonHoldable tb = GetTargetBalloon();
                    if (tb == null)
                        return;

                    BalloonHoldable.BalloonStates balloonState = tb.balloonState;

                    if (balloonState != BalloonHoldable.BalloonStates.Pop && balloonState != BalloonHoldable.BalloonStates.Waiting && balloonState != BalloonHoldable.BalloonStates.Refilling && balloonState != BalloonHoldable.BalloonStates.Returning)
                        tb.balloonState = BalloonHoldable.BalloonStates.Normal;

                    tb.rigidbodyInstance.isKinematic = false;
                    tb.gameObject.GetComponent<BalloonDynamics>().stringLength = 0.5f;
                    tb.gameObject.GetComponent<BalloonDynamics>().stringStrength = 0.9f;
                    tb.gameObject.GetComponent<BalloonDynamics>().enableDynamics = true;

                    if (tb != null)
                        tb.currentState = TransferrableObject.PositionState.Dropped;
                }
            }
        }

        public static void PortalGun()
        {
            Portals.HighQuality = Manager.GetIndex("High Quality Portals").enabled;
            Portals.Update();
        }

        public static void UpAndDown()
        {
            if (rightTrigger > 0.5f || rightGrab)
                ZeroGravity();

            if (rightTrigger > 0.5f)
                References.Rigidbody.linearVelocity += Vector3.up * (Time.deltaTime * FlySpeed * 3f);

            if (rightGrab)
                References.Rigidbody.linearVelocity += Vector3.up * (Time.deltaTime * FlySpeed * -3f);
        }

        public static void LeftAndRight()
        {
            if (rightTrigger > 0.5f || rightGrab)
                ZeroGravity();

            if (rightTrigger > 0.5f)
                References.Rigidbody.linearVelocity += References.BodyCollider.transform.right * (Time.deltaTime * FlySpeed * -3f);

            if (rightGrab)
                References.Rigidbody.linearVelocity += References.BodyCollider.transform.right * (Time.deltaTime * FlySpeed * 3f);
        }

        public static void ForwardsAndBackwards()
        {
            if (rightTrigger > 0.5f || rightGrab)
                ZeroGravity();

            if (rightTrigger > 0.5f)
                References.Rigidbody.linearVelocity += References.BodyCollider.transform.forward * (Time.deltaTime * FlySpeed * 3f);

            if (rightGrab)
                References.Rigidbody.linearVelocity += References.BodyCollider.transform.forward * (Time.deltaTime * FlySpeed * -3f);
        }

        private const float WalkHandReturn = 0.3f;
        private static readonly (Vector3 at, Quaternion turn)[] walkHandsLeft = new (Vector3, Quaternion)[2];
        private static bool autoWalking;
        private static float walkHandsReturned = -1f;
        private static int autoWalkFrame;

        public static void AutoWalk()
        {
            if (autoWalkFrame == Time.frameCount)
                return;
            autoWalkFrame = Time.frameCount;

            Vector2 joy = Vector2.ClampMagnitude(leftJoystick, 1f);
            Rigidbody body = References.Rigidbody;
            if (joy.magnitude < 0.05f || body.isKinematic)
            {
                if (autoWalking)
                    walkHandsReturned = Time.time;
                StopAutoWalk();
                ReturnWalkHands();
                return;
            }

            autoWalking = true;
            float s = References.Player.scale;
            Vector3 forward = Vector3.ProjectOnPlane(BotHead.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(BotHead.right, Vector3.up).normalized;
            Vector3 flat = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
            Vector3 target = WalkVelocity(forward * joy.y + right * joy.x, leftJoystickClick);
            body.linearVelocity += Vector3.MoveTowards(flat, target, (WalkGrounded() ? 30f : 8f) * s * Time.deltaTime) - flat;

            HoldWalkHeight(target);
            AnimateWalkHands(true, leftJoystickClick, false);
            KeepWalkHands();
        }

        private static void KeepWalkHands()
        {
            for (int i = 0; i < 2; i++)
            {
                Transform hand = WalkController(i);
                walkHandsLeft[i] = (hand.localPosition, hand.localRotation);
            }
        }

        private static void ForgetWalkHands()
        {
            walkWasGrounded = walkWasMoving = false;
            walkLeft.placed = walkRight.placed = false;
        }

        private static Transform WalkController(int i) =>
            (i == 0 ? References.Player.LeftHand : References.Player.RightHand).controllerTransform;

        // Your real hands can be under the floor by now, and there in one frame they would throw you up
        private static void ReturnWalkHands()
        {
            float done = (Time.time - walkHandsReturned) / WalkHandReturn;
            if (walkHandsReturned < 0f || done >= 1f)
                return;
            for (int i = 0; i < 2; i++)
            {
                Transform hand = WalkController(i);
                hand.localPosition = Vector3.Lerp(walkHandsLeft[i].at, hand.localPosition, done);
                hand.localRotation = Quaternion.Slerp(walkHandsLeft[i].turn, hand.localRotation, done);
            }
        }

        public static void StopAutoWalk()
        {
            if (!autoWalking)
                return;
            autoWalking = false;
            ForgetWalkHands();
        }

        // Hands the game tracks push you off the floor, so the steps would make you hop. Without controllers they never do.
        [HarmonyPatch(typeof(ConnectedControllerHandler), nameof(ConnectedControllerHandler.LeftValid), MethodType.Getter)]
        public class WalkLeftHandPatch
        {
            public static void Postfix(ref bool __result) => __result &= !autoWalking && !BotInVR;
        }

        [HarmonyPatch(typeof(ConnectedControllerHandler), nameof(ConnectedControllerHandler.RightValid), MethodType.Getter)]
        public class WalkRightHandPatch
        {
            public static void Postfix(ref bool __result) => __result &= !autoWalking && !BotInVR;
        }

        public static void AutoFunnyRun()
        {
            if (rightGrab)
            {
                if (bothHands)
                {
                    float time = Time.frameCount;
                    References.RightHand.position = References.HeadCollider.transform.position + References.HeadCollider.transform.forward * MathF.Cos(time) / 10 + new Vector3(0, -0.5f - MathF.Sin(time) / 7, 0) + References.HeadCollider.transform.right * -0.05f;
                    References.LeftHand.position = References.HeadCollider.transform.position + References.HeadCollider.transform.forward * MathF.Cos(time + 180) / 10 + new Vector3(0, -0.5f - MathF.Sin(time + 180) / 7, 0) + References.HeadCollider.transform.right * 0.05f;
                }
                else
                {
                    float time = Time.frameCount;
                    References.RightHand.position = References.HeadCollider.transform.position + References.HeadCollider.transform.forward * MathF.Cos(time) / 10 + new Vector3(0, -0.5f - MathF.Sin(time) / 7, 0);
                }
            }
        }

        public static void AutoPinchClimb()
        {
            if (rightGrab)
            {
                float time = Time.frameCount / 3f;
                References.RightHand.position = References.HeadCollider.transform.position + References.HeadCollider.transform.right * (0.4f + MathF.Cos(time) * 0.4f) + References.HeadCollider.transform.up * (MathF.Sin(time) * 0.6f) + References.HeadCollider.transform.forward * 0.75f;
                References.LeftHand.position = References.HeadCollider.transform.position + References.HeadCollider.transform.right * -(0.4f + MathF.Cos(time) * 0.4f) + References.HeadCollider.transform.up * (MathF.Sin(time) * 0.6f) + References.HeadCollider.transform.forward * 0.75f;
            }
        }

        public static void AutoElevatorClimb()
        {
            if (rightGrab)
            {
                float time = Time.frameCount / 3f;
                References.RightHand.position = References.HeadCollider.transform.position + References.HeadCollider.transform.right * (0.4f + MathF.Cos(time) * 0.4f) + References.HeadCollider.transform.up * (MathF.Sin(time) * 0.6f) + References.HeadCollider.transform.forward * 0.75f;
            }
        }
        public static void AutoBranch() =>
            BranchHands.Run(rightGrab);

        public static void ForceTagFreeze() =>
            References.Player.disableMovement = true;

        public static void NoTagFreeze() =>
            References.Player.disableMovement = false;
        public static void FeatherFalling()
        {
            Rigidbody rb = References.Rigidbody;

            if (rb.linearVelocity.magnitude > 0.1f || !References.Tagger.IsGrounded(0.2f))
            {
                Vector3 velocityAdjustment = rb.linearVelocity * 4;
                rb.linearVelocity -= velocityAdjustment * Time.fixedDeltaTime;

                if (References.Tagger.IsGrounded() && rb.linearVelocity.y < 0)
                {
                    rb.linearVelocity = new Vector3(rb.linearVelocity.x,
                                                Mathf.Max(rb.linearVelocity.y, -2f),
                                                rb.linearVelocity.z);
                }
            }
        }
        public static void LowGravity() =>
            References.Rigidbody.AddForce(Vector3.up * 6.66f, ForceMode.Acceleration);

        public static void ZeroGravity() =>
            References.Rigidbody.AddForce(-Physics.gravity, ForceMode.Acceleration);

        public static void HighGravity() =>
            References.Rigidbody.AddForce(Vector3.down * 7.77f, ForceMode.Acceleration);

        public static void ReverseGravity()
        {
            References.Player.SetGravityOverride(References.Player, p => p.AddForce(-Physics.gravity, ForceMode.Acceleration));
            GTPlayerTransform.ApplyRotationOverride(Quaternion.Euler(180f, 0f, 0f), Time.frameCount);
        }

        public static void UnflipCharacter()
        {
            References.Player.UnsetGravityOverride(References.Player);
            GTPlayerTransform.ApplyRotationOverride(Quaternion.identity, Time.frameCount);
        }





        public static void Rewind()
        {
            if (rightTrigger > 0.5f)
            {
                if (rewindCount > 0)
                {
                    int last = (rewindNext + RewindFrames - 1) % RewindFrames;
                    RewindFrame frame = rewindFrames[last];

                    TeleportPlayer(frame.body);

                    References.LeftHand.position = frame.left;
                    References.LeftHand.rotation = frame.leftRotation;

                    References.RightHand.position = frame.right;
                    References.RightHand.rotation = frame.rightRotation;

                    References.Rigidbody.linearVelocity = frame.velocity * -1f;

                    rewindNext = last;
                    rewindCount--;
                }
            }
            else
            {
                rewindFrames ??= new RewindFrame[RewindFrames];
                rewindFrames[rewindNext] = new RewindFrame
                {
                    body = References.BodyCollider.transform.position,

                    left = References.LeftHand.position,
                    leftRotation = References.LeftHand.rotation,

                    right = References.RightHand.position,
                    rightRotation = References.RightHand.rotation,

                    velocity = References.Rigidbody.linearVelocity
                };

                rewindNext = (rewindNext + 1) % RewindFrames;
                rewindCount = Mathf.Min(rewindCount + 1, RewindFrames);
            }
        }

        public static void ClearRewind()
        {
            rewindFrames = null;
            rewindNext = rewindCount = 0;
        }
        public static void ApplyMacroPlaybackRange(int index) => macroPlaybackRange = MacroPlaybackRangeAmounts[index];

        public static string FormatMacroName(string input)
        {
            if (string.IsNullOrEmpty(input))
                return input;

            StringBuilder result = new StringBuilder();
            foreach (char c in input)
                result.Append(char.IsLetterOrDigit(c) ? c : '-');

            return result.ToString();
        }
        public static void LoadMacros()
        {
            macros.Clear();

            string[] files = Directory.GetFiles($"{PluginInfo.BaseDirectory}/Macros");
            for (int i = 0; i < files.Length; i++)
            {
                string file = files[i];
                if (!file.EndsWith(".json")) continue;

                string fileName = Path.GetFileNameWithoutExtension(file);
                Macro macro = Macro.LoadJSON(File.ReadAllText(file));

                macro.markerId = 3000L + macros.Count * 1000L;
                macros[fileName] = macro;
            }

            List<Module> buttons = new List<Module>
            {
                new Module { name = "Exit Macros", method =() => Manager.CurrentCategoryName = "Movement Mods", isTogglable = false, toolTip = "Returns you back to the movement mods."},
            };

            int index = 0;
            foreach (KeyValuePair<string, Macro> macroData in macros)
            {
                Macro macro = macroData.Value;
                string macroName = macroData.Key;

                buttons.Add(new Module { name = $"Macro{macroName}", displayName = macro.name, enabled = macro.enabled, enableMethod = () => ToggleMacro(macroName, true), method = () => ExecuteMacroButton(macro), disableMethod = () => ToggleMacro(macroName, false), toolTip = $"Toggles on and off the {macro.name} macro." });
                index++;
            }

            buttons.AddRange(new[]
            {
                new Module { name = $"Record {Strings.Bracket("green", "LT")}", method = RecordMacro, toolTip = "Record your macros with your <color=green>left trigger</color>." },
                Manager.GetIndex("Target Macro Record Gun"),
                new Module { name = "Open Macros Folder", method = OpenMacrosFolder, isTogglable = false, toolTip = "Opens the folder in which your plugins are located." },
                new Module { name = "Reload Macros", method = LoadMacros, isTogglable = false, toolTip = "Reloads your macros." },
                new Module
                {
                    name = "Enable All Macros",
                    method = () =>
                    {
                        foreach (var kvp in macros)
                        {
                            string macroName = kvp.Key;
                            kvp.Value.enabled = true;
                            ToggleMacro(macroName, true);
                        }

                        LoadMacros();
                    },
                    isTogglable = false,
                    toolTip = "Enables all macros."
                },
                new Module
                {
                    name = "Disable All Macro",
                    method = () =>
                    {
                        foreach (var kvp in macros)
                        {
                            string macroName = kvp.Key;
                            kvp.Value.enabled = false;
                            ToggleMacro(macroName, false);
                        }

                        StopMacro();
                        LoadMacros();
                    },
                    isTogglable = false,
                    toolTip = "Disables all macros."
                }

            });
            Manager.modules["Macros"] = buttons.ToArray();
        }

        public static void OpenMacrosFolder()
        {
            string filePath = Files.GetGamePath() + $"/{PluginInfo.BaseDirectory}/Macros";
            Files.Start(filePath);
        }

        public static void ToggleMacro(string macroName, bool enabled)
        {
            string filePath = $"{PluginInfo.BaseDirectory}/Macros/{macroName}.json";
            if (!File.Exists(filePath))
                return;

            Macro macro = macros[macroName];
            macro.enabled = enabled;

            File.WriteAllText(filePath, macro.DumpJSON());
        }

        public static void RecordMacro()
        {
            if (leftTrigger > 0.5f)
            {
                if (!recordingMacro)
                {
                    recordingData.Clear();
                    recordingMacro = true;

                    Notifications.SendFormat("green", "RECORDING", "Started recording...");
                }

                References.InputPoller.leftControllerIndexFloat = 0f;

                if (recordingMacro && Time.time > positionDelay)
                {
                    positionDelay = Time.time + defaultMacroStep;
                    recordingData.Add(PlayerPosition.CurrentPosition());
                }

                if (recordingMacro && recordingData.Count > 0)
                    VisualizePlayerPosition(recordingData[0], Color.green, indexIdOffset: 2000);
            }
            else
            {
                if (recordingMacro)
                {
                    recordingMacro = false;

                    Notifications.SendFormat("green", "RECORDING", "Stopped recording.");
                    FinalizeRecording();
                }
            }
        }

        public static void FinalizeRecording()
        {
            List<PlayerPosition> savedRecordingData = recordingData;
            Prompt("Would you like to save your macro?", ("Yes", () =>
            {
                Prompt("Please name your macro:", true, ("Done", () =>
                {
                    string name = keyboardInput;
                    if (name.IsNullOrEmpty())
                        name = $"Macro #{macros.Count + 1}";

                    SaveMacro(name, FormatMacroName(name), savedRecordingData);
                    LoadMacros();
                }), ("Cancel", null));
            }), ("No", null));
        }

        private static void SaveMacro(string name, string fileName, List<PlayerPosition> positions)
        {
            Macro macro = new Macro
            {
                name = name,
                positions = positions,
                enabled = true,
                macroStepDuration = defaultMacroStep
            };

            File.WriteAllText(Path.Combine(PluginInfo.BaseDirectory, "Macros", fileName + ".json"), macro.DumpJSON());
        }

        private const int TargetMacroMinSamples = 20;
        private const int TargetMacroMaxSamples = 6000;

        private static VRRig targetMacroRig;
        private static NetPlayer targetMacroPlayer;
        private static List<PlayerPosition> targetMacroData;
        private static string targetMacroName;
        private static string targetMacroRoom;
        private static float targetMacroSampleTime;

        public static void TargetMacroRecordGun()
        {
            if (gunLocked && !lockTarget)
                gunLocked = false;

            GunLibrary.Target(_ => { }, new GunLibrary.GunSettings { locks = true });
            VRRig target = gunLocked ? lockTarget : null;

            if (targetMacroData != null)
            {
                if (target != targetMacroRig || !targetMacroRig || !targetMacroRig.gameObject.activeInHierarchy ||
                    targetMacroRig.GetPlayer() != targetMacroPlayer || PhotonNetwork.CurrentRoom?.Name != targetMacroRoom)
                    StopTargetMacro();
                else if (Time.time >= targetMacroSampleTime)
                {
                    targetMacroSampleTime = Mathf.Max(targetMacroSampleTime + defaultMacroStep, Time.time);
                    targetMacroData.Add(RigPosition(targetMacroRig, targetMacroData));

                    if (targetMacroData.Count >= TargetMacroMaxSamples)
                        StopTargetMacro();
                }
            }

            if (target == null)
                targetMacroRig = null;
            else if (target != targetMacroRig && target.gameObject.activeInHierarchy && target.head?.rigTarget && target.leftHand?.rigTarget && target.rightHand?.rigTarget)
            {
                targetMacroRig = target;
                targetMacroPlayer = target.GetPlayer();
                targetMacroRoom = PhotonNetwork.CurrentRoom?.Name;
                targetMacroName = FormatMacroName(targetMacroPlayer?.NickName);
                if (string.IsNullOrEmpty(targetMacroName))
                    targetMacroName = "Player";

                targetMacroData = new List<PlayerPosition>();
                targetMacroSampleTime = Time.time;

                Notifications.SendFormat("green", "RECORDING", $"Recording {targetMacroName}. Let go of grip to stop and save.");
            }
        }

        public static void StopTargetMacro()
        {
            List<PlayerPosition> data = targetMacroData;
            if (data == null)
                return;

            targetMacroData = null;

            if (data.Count < TargetMacroMinSamples)
            {
                Notifications.SendFormat("yellow", "RECORDING", "Recording too short, not saved.");
                return;
            }

            string name = UniqueMacroName(Path.Combine(PluginInfo.BaseDirectory, "Macros"), targetMacroName);
            SaveMacro(name, name, data);
            Coroutines.instance.StartCoroutine(ReloadMacrosNextFrame());
            Notifications.SendFormat("green", "RECORDING", $"Stopped recording. Saved macro {name}.");
        }

        public static void DisableTargetMacroRecordGun()
        {
            StopTargetMacro();
            targetMacroRig = null;
            gunLocked = false;
            lockTarget = null;
        }

        // Reloading replaces Manager.modules["Macros"], which would break a caller looping over the modules (Panic)
        private static IEnumerator ReloadMacrosNextFrame()
        {
            yield return null;
            LoadMacros();
        }

        // The "-Macro" suffix also keeps nicknames like CON or NUL from being reserved file names
        private static string UniqueMacroName(string directory, string baseName)
        {
            string name = $"{baseName}-Macro";
            for (int i = 2; File.Exists(Path.Combine(directory, name + ".json")); i++)
                name = $"{baseName}-Macro-{i}";

            return name;
        }

        // Undoes VRMap.MapMine: rig targets carry avatar offsets that the local controller transforms do not
        private static (Vector3 position, Quaternion rotation) ControllerPose(VRMap map, float scale) =>
            (map.rigTarget.position - map.rigTarget.rotation * map.trackingPositionOffset * scale,
             map.rigTarget.rotation * Quaternion.Inverse(Quaternion.Euler(map.trackingRotationOffset)));

        private static PlayerPosition RigPosition(VRRig rig, List<PlayerPosition> previous)
        {
            GTPlayer player = References.Player;
            Transform camera = References.Tagger.mainCamera.transform;
            float scale = rig.scaleFactor;

            var head = ControllerPose(rig.head, scale);
            Vector3 headColliderOffset = camera.InverseTransformPoint(References.HeadCollider.transform.position);

            // GTPlayer's body collider placement, using their head: macros store the body collider position
            Vector3 position = head.position + head.rotation * (headColliderOffset + player.bodyOffset) * scale +
                               Vector3.down * (player._bodyInitialHeight * scale / 2f);

            return new PlayerPosition
            {
                position = position,
                velocity = previous.Count > 0 ? (position - previous[^1].position) / defaultMacroStep : Vector3.zero,

                leftHand = ControllerPose(rig.leftHand, scale),
                rightHand = ControllerPose(rig.rightHand, scale),

                leftGrip = rig.leftMiddle.calcT > 0.5f,
                rightGrip = rig.rightMiddle.calcT > 0.5f,

                leftTrigger = rig.leftIndex.calcT > 0.5f,
                rightTrigger = rig.rightIndex.calcT > 0.5f
            };
        }
        public static IEnumerator PlayMacro(Macro macro, int startFromPosition = 0)
        {
            List<PlayerPosition> positions = macro.positions;
            PlayerPosition startPosition = PlayerPosition.CurrentPosition();

            if (startFromPosition > 0 && startFromPosition < positions.Count)
                positions = positions.GetRange(startFromPosition, positions.Count - startFromPosition);

            float macroStartTime = Time.time;
            float macroEndTime = positions.Count * macro.macroStepDuration;

            while (Time.time < macroStartTime + macroEndTime)
            {
                if (rightTrigger < 0.5f)
                {
                    StopMacro();
                    yield break;
                }

                float elapsed = Time.time - macroStartTime;
                float stepElapsed = elapsed % macro.macroStepDuration;

                int currentMacroPosition = Mathf.FloorToInt(elapsed / macro.macroStepDuration);
                currentMacroPosition = Mathf.Clamp(currentMacroPosition, 0, positions.Count);

                PlayerPosition lastPosition = currentMacroPosition - 1 < 0 ? startPosition : positions[currentMacroPosition - 1];
                PlayerPosition currentPosition = positions[currentMacroPosition];

                float t = stepElapsed / macro.macroStepDuration;
                Vector3 position = lastPosition.position.Lerp(currentPosition.position, t);
                TeleportPlayer(position);
                References.LocalRig.transform.position = position;

                References.Rigidbody.linearVelocity = lastPosition.velocity.Lerp(currentPosition.velocity, t);

                References.LeftHand.position = lastPosition.leftHand.position.Lerp(currentPosition.leftHand.position, t);
                References.LeftHand.rotation = lastPosition.leftHand.rotation.Lerp(currentPosition.leftHand.rotation, t);

                References.RightHand.position = lastPosition.rightHand.position.Lerp(currentPosition.rightHand.position, t);
                References.RightHand.rotation = lastPosition.rightHand.rotation.Lerp(currentPosition.rightHand.rotation, t);

                References.InputPoller.leftControllerGripFloat = Mathf.Lerp(lastPosition.leftGrip ? 1f : 0f, currentPosition.leftGrip ? 1f : 0f, t);
                References.InputPoller.rightControllerGripFloat = Mathf.Lerp(lastPosition.rightGrip ? 1f : 0f, currentPosition.rightGrip ? 1f : 0f, t);
                References.InputPoller.leftControllerIndexFloat = Mathf.Lerp(lastPosition.leftTrigger ? 1f : 0f, currentPosition.leftTrigger ? 1f : 0f, t);

                Notifications.information["Macro Time"] = $"{macroEndTime - elapsed:F1}s";
                Notifications.information["Macro Name"] = macro.name;

                yield return null;

                if (currentMacroPosition + (int)(1 / macro.macroStepDuration) < positions.Count)
                {
                    PlayerPosition futurePosition = positions[currentMacroPosition + (int)(1 / macro.macroStepDuration)];
                    VisualizePlayerPosition(futurePosition, Color.cyan, indexIdOffset: 0);
                }

                VisualizePlayerPosition(positions[^1], Color.red, indexIdOffset: 1000);
            }

            StopMacro();
            yield break;
        }

        public static void StopMacro()
        {
            if (activeMacro != null)
            {
                Coroutines.instance.StopCoroutine(activeMacro);
                activeMacro = null;
            }

            Notifications.information.Remove("Macro Time");
            Notifications.information.Remove("Macro Name");
        }

        public static void VisualizePlayerPosition(PlayerPosition position, Color color, float alpha = 0.15f, long indexIdOffset = 0)
        {
            Visual.Visualize(PrimitiveType.Cube, position.position, Quaternion.LookRotation(position.velocity), new Vector3(0.1f, 0.1f, 0.25f), color, -39228393 + indexIdOffset, alpha);
            Visual.Visualize(PrimitiveType.Cube, position.position + position.velocity.normalized * 0.125f, Quaternion.LookRotation(position.velocity), new Vector3(0.15f, 0.15f, 0.05f), color, -48492012 + indexIdOffset, alpha);
            Visual.Visualize(PrimitiveType.Sphere, position.leftHand.position, Quaternion.identity, new Vector3(0.15f, 0.15f, 0.15f), color, -58692092 + indexIdOffset, alpha);
            Visual.Visualize(PrimitiveType.Sphere, position.rightHand.position, Quaternion.identity, new Vector3(0.15f, 0.15f, 0.15f), color, -65843922 + indexIdOffset, alpha);
        }
        public static void ExecuteMacroButton(Macro macro)
        {
            didMacro = midpointMacros && (didMacro
                ? rightTrigger >= 0.5f
                : activeMacro != null);

            if (rightTrigger < 0.5f || activeMacro != null || didMacro)
                return;

            int position = 0;
            if (midpointMacros)
            {
                Vector3 body = References.BodyCollider.transform.position;
                float closest = float.PositiveInfinity;
                for (int i = 0; i < macro.positions.Count; i++)
                {
                    float distance = Vector3.Distance(body, macro.positions[i].position);
                    if (distance < closest)
                    {
                        closest = distance;
                        position = i;
                    }
                }
            }

            PlayerPosition startPosition = macro.positions[position];

            if (frameStepper)
            {
                if (rightTriggerPressed && !frameStepperNotified)
                {
                    Notifications.SendFormat("green", "MACRO", "Frame Stepper is on. Hit the A button to progress instead.");
                    frameStepperNotified = true;
                }
                if (!frameCompleted && rightPrimary)
                    frameCompleted = true;

                if (!frameCompleted)
                {
                    VisualizePlayerPosition(startPosition, Color.white, 0.05f, macro.markerId);
                    return;
                }

                frameCompleted = false;
            }

            bool doMacro = !directionBased || (References.Rigidbody.linearVelocity.magnitude > 2f && Vector3.Angle(startPosition.velocity.normalized, References.Rigidbody.linearVelocity.normalized) < 70f);

            VisualizePlayerPosition(startPosition, doMacro ? buttonColors[1].GetCurrentColor() : Color.white, doMacro ? 0.15f : 0.05f, macro.markerId);
            if (doMacro)
                Visual.Visualize(PrimitiveType.Sphere, startPosition.position, Quaternion.identity, new Vector3(1f, 1f, 1f), buttonColors[1].GetCurrentColor(), -71000000 + macro.markerId, 0.05f);
            else
                return;

            if (Vector3.Distance(References.BodyCollider.transform.position, startPosition.position) < 1f)
                activeMacro = Coroutines.instance.StartCoroutine(PlayMacro(macro, position));
        }
        public static void ApplyWallWalkStrength(int index) => wallWalkStrength = WallWalkStrengthAmounts[index];

        public static void WallWalk()
        {
            if (References.Player.IsHandTouching(true) || References.Player.IsHandTouching(false))
            {
                RaycastHit ray = References.Player.lastHitInfoHand;
                walkPos = ray.point;
                walkNormal = ray.normal;
            }

            bool wallWalkKey =
                bothWallWalk ? leftGrab || rightGrab :
                leftWallWalk ? leftGrab : rightGrab;

            if (walkPos != Vector3.zero && wallWalkKey)
            {
                References.Rigidbody.AddForce(walkNormal * -wallWalkStrength, ForceMode.Acceleration);
                if (!wallWalkKeepGravity)
                    ZeroGravity();
            }
        }

        public static void LegitimateWallWalk()
        {
            float range = 0.2f;
            float power = -2f;

            if (leftGrab && (leftWallWalk || bothHands))
            {
                RaycastHit ray = References.Player.lastHitInfoHand;

                if (Physics.Raycast(Controllers.GetTrueLeftHand().position, -ray.normal, out var Ray, range, References.Player.locomotionEnabledLayers))
                    References.Rigidbody.AddForce(Ray.normal * power, ForceMode.Acceleration);
            }

            if (rightGrab && (!leftWallWalk || bothHands))
            {
                RaycastHit ray = References.Player.lastHitInfoHand;

                if (Physics.Raycast(Controllers.GetTrueRightHand().position, -ray.normal, out var Ray, range, References.Player.locomotionEnabledLayers))
                    References.Rigidbody.AddForce(Ray.normal * power, ForceMode.Acceleration);
            }
        }
        private static bool wallHelperWasTouching;
        private static bool wallHelperActive;
        private static bool wallHelperTriggerHeld;
        private static Vector3 wallHelperNormal;

        public static void WallHelper()
        {
            bool touching = References.Player.IsHandTouching(true) || References.Player.IsHandTouching(false);
            bool gripping =
                bothWallWalk ? leftGrab || rightGrab :
                leftWallWalk ? leftGrab : rightGrab;
            bool triggerPressed = leftTriggerPressed || rightTriggerPressed;

            if (touching)
                wallHelperNormal = References.Player.lastHitInfoHand.normal;

            bool released = wallHelperWasTouching && !touching && gripping;
            wallHelperWasTouching = touching;

            if (released)
            {
                wallHelperActive = true;

                Vector3 releaseVelocity = References.Rigidbody.linearVelocity;
                float pushOff = Vector3.Dot(releaseVelocity, wallHelperNormal);
                if (pushOff > 0f)
                    References.Rigidbody.linearVelocity = releaseVelocity - wallHelperNormal * pushOff * wallHelperStrength;
            }
            else if (touching || !gripping)
                wallHelperActive = false;

            bool boost = released ? triggerPressed : triggerPressed && !wallHelperTriggerHeld;
            wallHelperTriggerHeld = triggerPressed;

            if (!wallHelperActive)
                return;

            Vector3 velocity = References.Rigidbody.linearVelocity;

            if (boost)
                velocity.y *= 1.5f;

            float maxSpeed = References.Player.maxJumpSpeed * References.Player.scale;
            if (velocity.magnitude > maxSpeed)
                velocity = velocity.normalized * maxSpeed;

            References.Rigidbody.linearVelocity = velocity;
        }

        public static void DisableWallHelper() =>
            wallHelperWasTouching = wallHelperActive = wallHelperTriggerHeld = false;

        private static bool directiveStrafeWasTouching;
        private static LineRenderer directiveStrafeLine;

        private static Vector3? GetDirectiveStrafeDirection()
        {
            VRRig local = References.LocalRig;
            bool tagged = local.IsTagged();

            VRRig target = null;
            float best = float.MaxValue;
            foreach (VRRig rig in ActiveRigs)
            {
                if (rig == null || rig == local || rig.IsTagged() == tagged)
                    continue;

                float distance = local.Distance(rig);
                if (distance < best)
                {
                    best = distance;
                    target = rig;
                }
            }

            if (target == null)
                return null;

            Vector3 direction = target.transform.position - local.transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
                return null;

            return tagged ? direction.normalized : -direction.normalized;
        }

        public static void DirectiveStrafe()
        {
            bool touching = References.Player.IsHandTouching(true) || References.Player.IsHandTouching(false);
            Vector3? direction = GetDirectiveStrafeDirection();

            if (direction.HasValue)
            {
                if (directiveStrafeLine == null)
                {
                    GameObject line = new GameObject("DirectiveStrafeLine");
                    directiveStrafeLine = line.AddComponent<LineRenderer>();
                    if (smoothLines)
                    {
                        directiveStrafeLine.numCapVertices = 10;
                        directiveStrafeLine.numCornerVertices = 5;
                    }
                    directiveStrafeLine.positionCount = 2;
                    directiveStrafeLine.useWorldSpace = true;
                    directiveStrafeLine.startWidth = 0.025f;
                    directiveStrafeLine.endWidth = 0.025f;
                    directiveStrafeLine.material.shader = GameObj.FindShader("GorillaTag/UberShader");
                    OwnedAssets.Track(directiveStrafeLine.gameObject, directiveStrafeLine.material);
                }

                float scale = References.Player.scale;
                Vector3 start = References.BodyCollider.transform.position + Vector3.down * 0.45f * scale;
                directiveStrafeLine.startColor = directiveStrafeLine.endColor = References.LocalRig.IsTagged() ? Color.red : Color.green;
                directiveStrafeLine.SetPosition(0, start);
                directiveStrafeLine.SetPosition(1, start + direction.Value * 1.5f * scale);
            }
            else if (directiveStrafeLine != null)
                Object.Destroy(directiveStrafeLine.gameObject);

            bool jumped = directiveStrafeWasTouching && !touching;
            directiveStrafeWasTouching = touching;

            if (!jumped || !direction.HasValue)
                return;

            Vector3 velocity = References.Rigidbody.linearVelocity;
            float speed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            if (speed < 0.1f)
                return;

            Vector3 redirected = direction.Value * speed;
            References.Rigidbody.linearVelocity = new Vector3(redirected.x, velocity.y, redirected.z);
        }

        public static void DisableDirectiveStrafe()
        {
            directiveStrafeWasTouching = false;
            if (directiveStrafeLine != null)
                Object.Destroy(directiveStrafeLine.gameObject);
        }

        public static void SpiderWalk()
        {
            if (References.Player.IsHandTouching(true) || References.Player.IsHandTouching(false))
            {
                RaycastHit ray = References.Player.lastHitInfoHand;
                Vector3 up = ray.normal.normalized;
                Vector3 forward = Vector3.Cross(Vector3.right, up);
                tappedRot = Quaternion.LookRotation(forward, up);
            }

            float t = 1f - Mathf.Exp(-5f * Time.deltaTime);
            spiderRot = Quaternion.Slerp(spiderRot, tappedRot, t);
            GTPlayerTransform.ApplyRotationOverride(spiderRot, Time.frameCount);
            References.Player.SetGravityOverride(References.Player, p => p.AddForce(spiderRot * Physics.gravity, ForceMode.Acceleration));
        }

        public static void TeleportToRandom()
        {
            closePosition = Vector3.zero;
            TeleportPlayer(GetRandomVRRig().transform.position);
            References.Rigidbody.linearVelocity = Vector3.zero;
        }

        private static readonly Dictionary<long, string> customMapNames = new Dictionary<long, string>();

        private static async void FetchCustomMapName(long id)
        {
            customMapNames[id] = null;
            try
            {
                var (_, mod) = await ModIOManager.GetMod(new Modio.Mods.ModId(id));
                if (mod != null)
                    customMapNames[id] = mod.Name;
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static string GetRigMapName(VRRig rig)
        {
            GTZone zone = rig.zoneEntity.currentZone;
            if (zone == GTZone.customMaps)
            {
                long id = GorillaTagScripts.VirtualStumpCustomMaps.CustomMapManager.GetRoomMapId()._id;
                if (id > 0)
                {
                    if (!customMapNames.TryGetValue(id, out string name))
                        FetchCustomMapName(id);
                    else if (!string.IsNullOrEmpty(name))
                        return name;
                }
            }

            foreach (KeyValuePair<string, GTZone> entry in mapData)
                if (entry.Value == zone)
                    return entry.Key;

            return zone.ToString();
        }

        public static void TeleportToPlayer(NetPlayer plr)
        {
            VRRig rig = GetVRRigFromPlayer(plr);
            GTZone zone = rig.zoneEntity.currentZone;

            if (zone == GTZone.none || zone == References.LocalRig.zoneEntity.currentZone)
                TeleportPlayer(rig.headMesh.transform.position);
            else
                Coroutines.instance.StartCoroutine(TeleportToPlayerMap(rig, zone));
        }

        private static IEnumerator TeleportToPlayerMap(VRRig rig, GTZone zone)
        {
            if (zone == GTZone.customMaps)
            {
                var id = GorillaTagScripts.VirtualStumpCustomMaps.CustomMapManager.GetRoomMapId();
                if (id._id > 0 && !CustomMapLoader.IsMapLoaded(id))
                {
                    var load = GorillaTagScripts.VirtualStumpCustomMaps.CustomMapManager.LoadMap(id);
                    while (!load.IsCompleted)
                        yield return null;
                }
            }
            else
                yield return TeleportToZone(zone);

            yield return new WaitForSeconds(1f);

            if (rig != null)
                TeleportPlayer(rig.headMesh.transform.position);
        }

        public static void ExitTeleportToMap()
        {
            Manager.CurrentCategoryName = "Movement Mods";
            pageNumber = rememberPageNumber;
        }

        public static void EnterTeleportToMap()
        {
            rememberPageNumber = pageNumber;
            List<Module> tpbuttons = new List<Module>
            {
                new Module
                {
                    name = "Exit Teleport to Map",
                    method = ExitTeleportToMap,
                    isTogglable = false,
                    toolTip = "Returns you back to the movement mods."
                }
            };

            foreach (KeyValuePair<string, GTZone> entry in AllMaps())
            {
                tpbuttons.Add(new Module
                {
                    name = "TeleportMap" + tpbuttons.Count,
                    displayName = entry.Key,
                    method = () => TeleportToMap(entry.Value),
                    isTogglable = false,
                    toolTip = "Teleports you to the " + entry.Key + " map."
                });
            }

            Manager.modules["Temporary Category"] = tpbuttons.ToArray();
            Manager.CurrentCategoryName = "Temporary Category";
        }

        // Alarm clock spawns and join triggers cover maps added after mapData was written.
        public static IEnumerable<KeyValuePair<string, GTZone>> AllMaps()
        {
            HashSet<GTZone> known = new HashSet<GTZone>(mapData.Values) { GTZone.none };

            IEnumerable<GTZone> found = (AlarmClockManager.Instance?._clockData.Where(clock => clock.Zones.Length > 0).Select(clock => clock.Zones[0]) ?? Enumerable.Empty<GTZone>())
                .Concat(ManagerRegistry.PhotonNetworkController.allJoinTriggers.Select(trigger => trigger.zone));

            return mapData.Concat(found.Where(known.Add).Select(zone => new KeyValuePair<string, GTZone>(zone.ToString(), zone)).ToArray());
        }

        public static void TeleportToMap(GTZone zone) =>
            Coroutines.instance.StartCoroutine(TeleportToZone(zone));

        private static IEnumerator TeleportToZone(GTZone zone)
        {
            GorillaNetworkJoinTrigger trigger = ManagerRegistry.PhotonNetworkController.allJoinTriggers.FirstOrDefault(t => t.zone == zone);
            AlarmClockManager.AlarmClockData clock = AlarmClockManager.Instance?._clockData.FirstOrDefault(data => data.Zones.Length > 0 && data.Zones[0] == zone && data.SpawnPoint != null);

            if (clock == null)
            {
                ZoneManagement.SetActiveZone(zone);
                trigger?.OnBoxTriggered();
                TeleportPlayer(trigger?.transform.position ?? References.LocalRig.transform.position);
                yield break;
            }

            // The same steps the game takes when an alarm clock wakes you up in this map.
            ZoneManagement.SetActiveZones(clock.Zones);
            trigger?.OnBoxTriggered();

            float giveUp = Time.time + 10f;
            while (!clock.SkipZoneReadyWait && Time.time < giveUp && (ZoneManagement.instance.AnyActiveLoadOps() || clock.Zones.Any(loading => !ZoneManagement.instance.IsSceneLoaded(loading))))
                yield return null;

            foreach (XSceneRef reference in clock.Objects)
                if (reference.TryResolve(out GameObject target))
                    target.SetActive(true);

            TeleportPlayer(clock.SpawnPoint.position);
            References.Rigidbody.linearVelocity = Vector3.zero;
        }
        public static void TeleportGun()
        {
            if (!GetGunInput(true))
                previousTeleportTrigger = false;

            GunLibrary.Point(NewPointer =>
            {
                {
                    closePosition = Vector3.zero;
                    TeleportPlayer(NewPointer.transform.position + Vector3.up);
                    References.Rigidbody.linearVelocity = Vector3.zero;
                }

                previousTeleportTrigger = GetGunInput(true);
            }, new GunLibrary.GunSettings { when = () => !previousTeleportTrigger });
        }

        public static void Airstrike()
        {
            if (!GetGunInput(true))
                previousTeleportTrigger = false;

            GunLibrary.Point(NewPointer =>
            {
                {
                    References.Rigidbody.linearVelocity = new Vector3(0f, -20f, 0f);
                    TeleportPlayer(NewPointer.transform.position + new Vector3(0f, 30f, 0f));
                    References.Rigidbody.linearVelocity = new Vector3(0f, -20f, 0f);
                }

                previousTeleportTrigger = GetGunInput(true);
            }, new GunLibrary.GunSettings { when = () => !previousTeleportTrigger });
        }
        public static void Checkpoint()
        {
            if (rightGrab)
            {
                if (CheckPoint == null)
                {
                    CheckPoint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(CheckPoint.GetComponent<SphereCollider>());
                    CheckPoint.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
                    OwnedAssets.Track(CheckPoint, CheckPoint.GetComponent<Renderer>().material);
                }
                CheckPoint.transform.position = References.RightHand.position;
            }
            if (CheckPoint != null)
            {
                if (rightPrimary)
                {
                    CheckPoint.GetComponent<Renderer>().material.color = backgroundColor.GetColor(0);
                    TeleportPlayer(CheckPoint.transform.position);
                    References.Rigidbody.linearVelocity = Vector3.zero;
                }
                else
                    CheckPoint.GetComponent<Renderer>().material.color = buttonColors[0].GetColor(0);
            }
        }

        public static void DisableCheckpoint()
        {
            if (CheckPoint != null)
            {
                Object.Destroy(CheckPoint);
                CheckPoint = null;
            }
        }
        public static void AdvancedCheckpoints()
        {
            if (rightGrab)
            {
                bool isNearCheckpoint = false;
                foreach (var checkpoint in checkpoints.Where(checkpoint => Vector3.Distance(References.RightHand.position, checkpoint.transform.position) < 0.2f))
                {
                    isNearCheckpoint = true;
                    checkpoint.transform.position = References.RightHand.transform.position;
                    break;
                }

                if (!isNearCheckpoint)
                {
                    GameObject newCheckpoint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(newCheckpoint.GetComponent<SphereCollider>());
                    newCheckpoint.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
                    newCheckpoint.transform.position = References.RightHand.position;
                    newCheckpoint.GetComponent<Renderer>().material.shader = GameObj.FindShader("GUI/Text Shader");
                    newCheckpoint.GetComponent<Renderer>().material.color = backgroundColor.GetCurrentColor();
                    OwnedAssets.TrackPrimitive(newCheckpoint);

                    GameObject MeshHolder = new GameObject("Label");
                    MeshHolder.transform.parent = newCheckpoint.transform;
                    MeshHolder.transform.localPosition = Vector3.zero;
                    TextMeshPro newMesh = MeshHolder.AddComponent<TextMeshPro>();

                    Renderer MeshRender = newMesh.GetComponent<Renderer>();
                    MeshRender.GetComponent<Renderer>().material.shader = GameObj.FindShader("GUI/Text Shader");
                    newMesh.fontSize = 1.2f;
                    newMesh.SafeSetFont(activeFont);
                    newMesh.SafeSetFontStyle(activeFontStyle);
                    newMesh.alignment = TextAlignmentOptions.Center;
                    newMesh.Chams();
                    newMesh.color = Color.white;
                    newMesh.text = (checkpoints.Count + 1).ToString();

                    MeshRender.material.renderQueue = newCheckpoint.GetComponent<Renderer>().material.renderQueue + 2;
                    checkpoints.Add(newCheckpoint);
                }
            }

            if (rightTrigger > 0.5f)
            {
                foreach (var checkpoint in checkpoints.ToList().Where(checkpoint => Vector3.Distance(References.RightHand.position, checkpoint.transform.position) < 0.2f))
                {
                    checkpoints.Remove(checkpoint);
                    Object.Destroy(checkpoint);
                }
            }

            if (rightPrimary)
                TeleportPlayer(checkpoints[selectedCheckpoint].transform.position);

            foreach (GameObject checkpoint in checkpoints)
            {
                checkpoint.GetComponent<Renderer>().material.color = backgroundColor.GetCurrentColor();

                GameObject textObject = checkpoint.transform.Find("Label").gameObject;
                textObject.transform.LookAt(References.MainCamera.transform.position);
                textObject.transform.Rotate(0f, 180f, 0f);
            }

            if (Mathf.Abs(rightJoystick.y) > 0.5f && Time.time > selectedCheckpointDelay)
            {
                selectedCheckpointDelay = Time.time + 0.2f;
                selectedCheckpoint += rightJoystick.y > 0 ? 1 : -1;

                if (selectedCheckpoint < 0)
                    selectedCheckpoint = checkpoints.Count - 1;
            }

            if (selectedCheckpoint < 0 && checkpoints.Count > 0)
                selectedCheckpoint = 0;

            if (selectedCheckpoint > checkpoints.Count - 1)
                selectedCheckpoint = 0;

            Visual.GetLabel("CheckpointLabel", false, (selectedCheckpoint + 1).ToString(), Color.white);
        }

        public static void DisableAdvancedCheckpoints()
        {
            selectedCheckpoint = 0;

            foreach (GameObject checkpoint in checkpoints)
                Object.Destroy(checkpoint);

            checkpoints.Clear();
        }
        public static void Bomb()
        {
            if (rightGrab)
            {
                if (BombObject == null)
                {
                    BombObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(BombObject.GetComponent<SphereCollider>());
                    BombObject.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
                    OwnedAssets.Track(BombObject, BombObject.GetComponent<Renderer>().material);
                }
                BombObject.transform.position = References.RightHand.position;
            }
            if (BombObject != null)
            {
                if (rightPrimary)
                {
                    Vector3 dir = References.BodyCollider.transform.position - BombObject.transform.position;
                    dir.Normalize();
                    References.Rigidbody.linearVelocity += 25f * dir;
                    Object.Destroy(BombObject);
                    BombObject = null;
                }
                else
                    BombObject.GetComponent<Renderer>().material.color = buttonColors[0].GetColor(0);
            }
        }

        public static void DisableBomb()
        {
            if (BombObject != null)
            {
                Object.Destroy(BombObject);
                BombObject = null;
            }
        }
        private static VRRig cuffTarget;
        private static LineRenderer cuffLine;
        private const float CuffLength = 1f;

        public static void HandcuffGun()
        {
            GunLibrary.Target(gunTarget => cuffTarget = gunTarget);

            if (cuffTarget == null || !Players.IsActiveRig(cuffTarget))
            {
                ReleaseHandcuff();
                return;
            }

            if (cuffLine == null)
            {
                cuffLine = new GameObject("iiMenu_Handcuff").AddComponent<LineRenderer>();
                cuffLine.material.shader = GameObj.FindShader("GUI/Text Shader");
                OwnedAssets.Track(cuffLine.gameObject, cuffLine.material);
                cuffLine.startWidth = cuffLine.endWidth = 0.02f;
                cuffLine.startColor = cuffLine.endColor = new Color32(180, 180, 190, 255);
            }

            Vector3 mine = References.LeftHand.position;
            Vector3 theirs = cuffTarget.rightHandTransform.position;
            cuffLine.SetPosition(0, mine);
            cuffLine.SetPosition(1, theirs);

            Vector3 pull = theirs - mine;
            float stretch = pull.magnitude - CuffLength;
            if (stretch > 0f)
                References.Rigidbody.linearVelocity = Vector3.Lerp(References.Rigidbody.linearVelocity, pull.normalized * Mathf.Min(stretch * 8f, 15f), Time.deltaTime * 10f);
        }

        public static void ReleaseHandcuff()
        {
            cuffTarget = null;
            if (cuffLine != null)
                Object.Destroy(cuffLine.gameObject);
        }

        private static float skateHeight;
        private static Vector3 skateLeft;
        private static Vector3 skateRight;

        public static void IceSkate()
        {
            Vector3 body = References.Rigidbody.position;
            Vector3 left = References.LeftHand.position - body;
            Vector3 right = References.RightHand.position - body;
            Vector3 push = skateLeft - left + (skateRight - right);
            skateLeft = left;
            skateRight = right;

            if (!(leftGrab || rightGrab) || !Physics.Raycast(References.HeadCollider.transform.position, Vector3.down, out RaycastHit ground, 2f * References.Player.scale, References.Player.locomotionEnabledLayers))
            {
                skateHeight = 0f;
                return;
            }

            if (skateHeight <= 0f)
                skateHeight = Mathf.Clamp(ground.distance, 0.4f * References.Player.scale, 1.2f * References.Player.scale);

            Vector3 velocity = References.Rigidbody.linearVelocity;
            Vector3 glide = new Vector3(velocity.x, 0f, velocity.z);
            push.y = 0f;
            if (push.magnitude > 1.2f * Time.deltaTime)
                glide += push * 1.5f;

            Vector3 facing = References.HeadCollider.transform.forward;
            facing.y = 0f;
            if (Vector3.Dot(glide, facing) > 0f)
                glide = Vector3.RotateTowards(glide, facing.normalized * glide.magnitude, 1.5f * Time.deltaTime, 0f);

            glide = Vector3.ClampMagnitude(glide * Mathf.Exp(-0.15f * Time.deltaTime), 12f);
            References.Rigidbody.linearVelocity = new Vector3(glide.x, Mathf.Clamp((skateHeight - ground.distance) * 8f, -6f, 6f), glide.z);
        }

        private const float LapRadius = 1.5f;
        private static GameObject lapGate;
        private static bool lapLeft;
        private static float lapStart = -1f;
        private static float lapBest;

        public static void LapTimer()
        {
            Vector3 body = References.BodyCollider.transform.position;
            if (leftGrab && rightGrab)
            {
                if (lapGate == null)
                {
                    lapGate = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Object.Destroy(lapGate.GetComponent<Collider>());
                    lapGate.transform.localScale = new Vector3(LapRadius * 2f, 0.01f, LapRadius * 2f);
                    lapGate.GetComponent<Renderer>().material.shader = GameObj.FindShader("GUI/Text Shader");
                    lapGate.GetComponent<Renderer>().material.color = new Color32(80, 255, 120, 90);
                    OwnedAssets.TrackPrimitive(lapGate);
                }

                lapGate.transform.position = body + Vector3.down * 0.3f;
                lapStart = -1f;
                lapBest = 0f;
                lapLeft = false;
                Notifications.information.Remove("Last Lap");
                Notifications.information.Remove("Best Lap");
                Notifications.information["Lap"] = "ready";
                return;
            }

            if (lapGate == null) return;

            float distance = Vector3.Distance(body, lapGate.transform.position);
            if (distance > LapRadius * 1.5f)
            {
                if (lapStart < 0f)
                    lapStart = Time.time;

                lapLeft = true;
            }
            else if (lapLeft && distance < LapRadius)
            {
                float lap = Time.time - lapStart;
                lapBest = lapBest <= 0f ? lap : Mathf.Min(lapBest, lap);
                lapStart = Time.time;
                lapLeft = false;
                Notifications.information["Last Lap"] = $"{lap:F2}s";
                Notifications.information["Best Lap"] = $"{lapBest:F2}s";
            }

            if (lapStart >= 0f)
                Notifications.information["Lap"] = $"{Time.time - lapStart:F1}s";
        }

        public static void DisableLapTimer()
        {
            if (lapGate != null)
                Object.Destroy(lapGate);

            lapStart = -1f;
            lapBest = 0f;
            lapLeft = false;
            Notifications.information.Remove("Lap");
            Notifications.information.Remove("Last Lap");
            Notifications.information.Remove("Best Lap");
        }

        private static Vector3 gForceVelocity;
        private static float gForceTime;
        private static float gForcePeak;

        public static void GForceOverlay()
        {
            float elapsed = Time.time - gForceTime;
            if (elapsed < 0.1f) return;

            Vector3 velocity = References.Rigidbody.linearVelocity;
            if (elapsed < 0.5f)
            {
                float force = ((velocity - gForceVelocity) / elapsed - Physics.gravity).magnitude / 9.81f;
                gForcePeak = Mathf.Max(gForcePeak, force);
                Notifications.information["G-Force"] = $"{force:F1}g (max {gForcePeak:F1}g)";
            }

            gForceVelocity = velocity;
            gForceTime = Time.time;
        }

        public static void HideGForceOverlay()
        {
            gForcePeak = 0f;
            Notifications.information.Remove("G-Force");
        }

        public static void EnderPearl()
        {
            if (rightGrab || leftGrab)
            {
                if (pearl == null)
                {
                    pearl = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.Destroy(pearl.GetComponent<Collider>());

                    pearl.transform.localScale = new Vector3(0.1f, 0.1f, 0.01f);
                    if (pearlmat == null)
                    {
                        pearlmat = new Material(GameObj.FindShader("Universal Render Pipeline/Unlit"))
                        {
                            color = Color.white
                        };
                        if (pearltxt == null)
                        {
                            pearltxt = LoadServerTexture("Images/Mods/Movement/pearl.png");
                            pearltxt.filterMode = FilterMode.Point;
                            pearltxt.wrapMode = TextureWrapMode.Clamp;
                        }
                        pearlmat.mainTexture = pearltxt;

                        pearlmat.SetFloat("_Surface", 1);
                        pearlmat.SetFloat("_Blend", 0);
                        pearlmat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                        pearlmat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        pearlmat.SetFloat("_ZWrite", 0);
                        pearlmat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        pearlmat.renderQueue = (int)RenderQueue.Transparent;
                    }
                    pearl.GetComponent<Renderer>().material = pearlmat;
                }

                if (pearl.GetComponent<Rigidbody>() != null)
                    Object.Destroy(pearl.GetComponent<Rigidbody>());

                isrighthandedpearl = rightGrab;
                pearl.transform.position = rightGrab ? References.RightHand.position : References.LeftHand.position;
            }
            else
            {
                if (pearl != null)
                {
                    if (pearl.GetComponent<Rigidbody>() == null)
                    {
                        Rigidbody comp = pearl.AddComponent(typeof(Rigidbody)) as Rigidbody;
                        comp.linearVelocity = isrighthandedpearl ? References.Player.RightHand.velocityTracker.GetAverageVelocity(true, 0) : References.Player.LeftHand.velocityTracker.GetAverageVelocity(true, 0);
                    }
                    Physics.Raycast(pearl.transform.position, pearl.GetComponent<Rigidbody>().linearVelocity, out var Ray, 0.25f, References.Player.locomotionEnabledLayers);
                    if (Ray.collider != null)
                    {
                        TeleportPlayer(pearl.transform.position);
                        if (Networking.InRoom)
                            References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.All, 84, true, 0.1f);
                        else
                            References.LocalRig.PlayHandTapLocal(84, true, 999999f);

                        RPCProtection();
                        Object.Destroy(pearl);
                    }
                }
            }
            if (pearl != null)
            {
                pearl.transform.LookAt(References.HeadCollider.transform.position);
                pearl.GetComponent<Rigidbody>()?.AddForce(Vector3.up * (Time.deltaTime * (6.66f / Time.deltaTime)), ForceMode.Acceleration);
            }
        }

        public static void DestroyEnderPearl()
        {
            if (pearl != null)
                Object.Destroy(pearl);
        }

        public static void SpeedBoost()
        {
            float jspt = jspeed;
            float jmpt = jmulti;

            if (Manager.GetIndex("Factored Speed Boost").enabled)
            {
                jspt = jspt / 6.5f * References.Player.maxJumpSpeed;
                jmpt = jmpt / 1.1f * References.Player.jumpMultiplier;
            }

            if (!Manager.GetIndex("Disable Max Speed Modification").enabled)
                References.Player.maxJumpSpeed = jspt;

            References.Player.jumpMultiplier = jmpt;
        }

        public static void FunMove() =>
            References.Rigidbody.linearVelocity += References.Rigidbody.linearVelocity * Time.deltaTime;

        public static void DynamicSpeedBoost()
        {
            bool isTagged = References.LocalRig.IsTagged();

            Vector3 body = References.BodyCollider.transform.position;
            float rigDistance = float.MaxValue;
            foreach (VRRig rig in Players.ActiveRigs)
                if (rig != null && !rig.isLocal && rig.IsTagged() != isTagged)
                    rigDistance = Mathf.Min(rigDistance, Vector3.Distance(body, rig.transform.position));

            if (rigDistance < 15f)
            {
                float jspt = jspeed;
                float jmpt = jmulti;

                if (Manager.GetIndex("Factored Speed Boost").enabled)
                {
                    jspt = jspt / 6.5f * References.Player.maxJumpSpeed;
                    jmpt = jmpt / 1.1f * References.Player.jumpMultiplier;
                }

                jspt = Mathf.Lerp(References.Player.maxJumpSpeed, jspt, Mathf.Clamp(rigDistance, 1f, 15f) / 15f);
                jmpt = Mathf.Lerp(References.Player.jumpMultiplier, jmpt, Mathf.Clamp(rigDistance, 1f, 15f) / 15f);

                if (!Manager.GetIndex("Disable Max Speed Modification").enabled)
                    References.Player.maxJumpSpeed = jspt;

                References.Player.jumpMultiplier = jmpt;
            }
        }

        public static void AlwaysMaxVelocity()
        {
            if (Manager.GetIndex("Uncap Max Velocity").enabled)
                Toggle("Uncap Max Velocity");
            else
                References.Player.jumpMultiplier = 99999f;
        }
        public static void DisableVelocityCap()
        {
            playspace = GetAllType<Playspace>().FirstOrDefault();
            playspace.enabled = false;
        }

        private static int PlatformLayer => LayerMask.NameToLayer("BuilderProp");

        private static readonly List<MeshCollider> clippedColliders = new List<MeshCollider>();
        public static bool noclipInMenu;

        public static void UpdateClipColliders(bool enabled)
        {
            if (enabled)
            {
                if (noclipInMenu)
                    return;

                foreach (MeshCollider v in clippedColliders)
                    if (v != null)
                        v.enabled = true;

                clippedColliders.Clear();
                return;
            }

            int platformLayer = PlatformLayer;
            foreach (MeshCollider v in Resources.FindObjectsOfTypeAll<MeshCollider>())
            {
                if (!v.enabled || v.gameObject.layer == platformLayer)
                    continue;

                v.enabled = false;
                clippedColliders.Add(v);
            }
        }

        public static void SetNoclipInMenu(bool enabled)
        {
            noclipInMenu = enabled;
            if (enabled)
                UpdateClipColliders(false);
            else if (!noclip && !(platformMode == 4 && (leftplat != null || rightplat != null)))
                UpdateClipColliders(true);
        }

        public static void Noclip()
        {
            bool gripNoclip = Manager.GetIndex("Grip Noclip").enabled;
            if (gripNoclip ? rightGrab : rightTrigger > 0.5f || Manager.GetIndex("Constant Noclip").enabled)
            {
                if (!noclip)
                {
                    noclip = true;
                    UpdateClipColliders(false);
                }
            }
            else
            {
                if (noclip)
                {
                    noclip = false;
                    UpdateClipColliders(true);
                }
            }
        }






























































































        public static void SizeChanger()
        {
            float increment = 0.05f;
            if (!Manager.GetIndex("Disable Size Changer Buttons").enabled)
            {
                if (leftTrigger > 0.5f)
                    increment = 0.2f;

                if (leftGrab)
                    increment = 0.01f;

                if (rightTrigger > 0.5f)
                    sizeScale += increment;

                if (rightGrab)
                    sizeScale -= increment;

                if (rightPrimary)
                    sizeScale = 1f;
            }

            if (sizeScale < 0.05f)
                sizeScale = 0.05f;

            Friends.ShareSize(sizeScale);
            References.LocalRig.transform.localScale = Vector3.one * sizeScale;
            References.LocalRig.NativeScale = sizeScale;
            References.Player.nativeScale = sizeScale;
        }
        public static void DisableSizeChanger()
        {
            sizeScale = 1f;

            References.LocalRig.transform.localScale = Vector3.one * sizeScale;
            References.LocalRig.NativeScale = sizeScale;
            References.Player.nativeScale = sizeScale;
        }

        public static void SilentRotate(bool enable, Quaternion rot)
        {
            if (enable)
            {
                ViewSerialization.OverrideSerialization ??= () =>
                {
                    if (!Networking.InRoom)
                        return true;

                    Quaternion archive = References.LocalRig.transform.rotation;
                    References.LocalRig.transform.rotation = rot;
                    SendSerialize(References.LocalRig.GetPhotonView());

                    References.LocalRig.transform.rotation = archive;
                    return false;
                };
            }
            else if (!enable)
                ViewSerialization.OverrideSerialization = null;
        }





























        public static void SlipSlap()
        {
            foreach (var surface in GetAllType<GorillaSurfaceOverride>())
            {
                float slidePercent = surface.slidePercentageOverride > 0f ? surface.slidePercentageOverride : References.Player.materialData[surface.overrideIndex].slidePercent;
                if (slidePercent > 0f)
                {
                    velocityArchive[surface] = surface.extraVelMultiplier;
                    surface.extraVelMultiplier += slidePercent;
                }
            }
        }

        public static void DisableSlipSlap()
        {
            foreach (var vel in velocityArchive)
                vel.Key.extraVelMultiplier = vel.Value;

            velocityArchive.Clear();
        }
        public static void StickyHands()
        {
            if (stickpart == null)
            {
                stickpart = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                stickpart.transform.localScale = new Vector3(0.15f, 0.15f, 0.15f);
                FixStickyColliders(stickpart);
                stickpart.GetComponent<Renderer>().enabled = false;
            }
            if (References.Player.IsHandTouching(true))
                stickpart.transform.position = Controllers.GetTrueLeftHand().position;

            if (References.Player.IsHandTouching(false))
                stickpart.transform.position = Controllers.GetTrueRightHand().position;

            if (References.Player.IsHandTouching(true) && References.Player.IsHandTouching(false))
                stickpart.transform.position = Vector3.zero;
        }

        public static void DisableStickyHands()
        {
            if (stickpart != null)
            {
                Object.Destroy(stickpart);
                stickpart = null;
            }
        }
        public static void ClimbyHands()
        {
            if (climb == null)
            {
                climb = new GameObject("GR");
                climb.AddComponent<GorillaClimbable>();
            }
            if (leftGrab)
            {
                if (References.Player.IsHandTouching(true) && !leftisclimbing)
                {
                    climb.transform.position = References.LeftHand.position;
                    leftisclimbing = true;
                    References.Player.BeginClimbing(climb.AddComponent<GorillaClimbable>(), GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/LeftHand Controller/GorillaHandClimber").GetComponent<GorillaHandClimber>());
                }
            }
            else
                leftisclimbing = false;

            if (rightGrab)
            {
                if (References.Player.IsHandTouching(false) && !rightisclimbing)
                {
                    climb.transform.position = References.RightHand.position;
                    rightisclimbing = true;
                    References.Player.BeginClimbing(climb.AddComponent<GorillaClimbable>(), GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/RightHand Controller/GorillaHandClimber").GetComponent<GorillaHandClimber>());
                }
            }
            else
                rightisclimbing = false;
        }

        public static void DisableClimbyHands()
        {
            if (climb != null)
            {
                Object.Destroy(climb);
                climb = null;
            }
        }

        public static void SetHandEnabled(bool value)
        {
            References.Player.leftHand.isHolding = !value;
            References.Player.rightHand.isHolding = !value;
        }
        public static float slideamt = 1f;
        public static bool slidecached;

        public static void EnableSlideControl()
        {
            if (!slidecached) {  oldSlide = References.Player.slideControl; slidecached = true; }
            References.Player.slideControl = slideamt;
        }

        public static void DisableSlideControl()
        {
            if (slidecached)  References.Player.slideControl = oldSlide;
        }

        public static void SetSlideControlAmount(int v)
        {
            slideamt = v / 10f;
            if (slidecached) References.Player.slideControl = slideamt;
        }

        public static void PunchMod()
        {
            Vector3 localBodyPos = References.LocalRig.bodyTransform.position;
            foreach (var vrrig in Players.ActiveRigs)
            {
                if (vrrig.isLocal)
                    continue;

                HandlePunch(vrrig, vrrig.rightHand, vrrig.rightHandTransform, localBodyPos);
                HandlePunch(vrrig, vrrig.leftHand, vrrig.leftHandTransform, localBodyPos);
            }

            static void HandlePunch(VRRig rig, VRMap map, Transform handTransform, Vector3 localBodyPos)
            {
                Vector3 handPos = handTransform.position;
                Vector3 synced = rig.syncRotation * map.syncPos * rig.scaleFactor;

                if (!punchHands.TryGetValue(handTransform, out PunchHand hand) || Time.time > hand.seen + 0.5f)
                    punchHands[handTransform] = hand = new PunchHand { position = handPos, synced = synced };

                // The hand you see is smoothed and never gets as fast as the real punch, so the speed comes from the 10 positions a second they send
                if (synced != hand.synced)
                {
                    hand.speed = Mathf.Max(((synced - hand.synced) * 10f + rig.LatestVelocity()).magnitude, hand.speed * 0.5f);
                    hand.synced = synced;
                }

                bool touching = Vector3.Distance(handPos, localBodyPos) < 0.25f;
                if (touching)
                {
                    if (!hand.touching && Time.time > punchEffectDelay && Manager.GetIndex(GraphicPunch).enabled)
                    {
                        punchEffectDelay = Time.time + 0.3f;
                        PlayPunchEffects(handPos, hand.speed);
                    }

                    References.Rigidbody.linearVelocity +=
                        Vector3.Normalize(handPos - hand.position) * 10f;
                }

                hand.touching = touching;
                hand.position = handPos;
                hand.seen = Time.time;
            }
        }

        public const string GraphicPunch = "Graphic Punch Mod";

        private static void PlayPunchEffects(Vector3 position, float speed)
        {
            var blood = ThrowableProjectiles.FindProjectile("Apple");
            if (blood?.Throwable != null)
            {
                // Others only see a projectile if they already know what you are holding
                Projectile.UpdateNetworkedProjectile(blood.ThrowableIndex, blood.Model);
                if (iiMenu.Core.Networking.InRoom)
                    Serialization.SendSerialize(References.LocalRig.netView?.reliableView);

                Projectile.SendProjectile(blood, position, Vector3.down * 4f, new Color32(100, 0, 0, 255));
            }

            string file = PunchSound(punchSpeeds.Count(level => speed >= level) + 1);
            LoadServerSound(file, clip =>
            {
                if (clip != null)
                    SharedSounds.Play(clip, 1f, GraphicPunch);
            });
        }

        private static string PunchSound(int level) => $"Audio/Mods/Movement/PunchMod/{level}.ogg";

        public static void PreloadPunchSounds()
        {
            for (int level = 1; level <= punchSpeeds.Length + 1; level++)
                LoadServerSound(PunchSound(level));
        }

        public static void Telekinesis()
        {
            if (sithlord == null)
            {
                foreach (VRRig vrrig in Players.ActiveRigs)
                {
                    try
                    {
                        if (!vrrig.isLocal)
                        {
                            if (vrrig.rightIndex.calcT < 0.5f && vrrig.rightMiddle.calcT > 0.5f)
                            {
                                Vector3 dir = vrrig.transform.Find("rig/hand.R").up;
                                Physics.SphereCast(vrrig.rightHandTransform.position + dir * 0.1f, 0.3f, dir, out var Ray, 512f, NoInvisLayerMask());
                                {
                                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                                    if (gunTarget && gunTarget.isLocal)
                                    {
                                        sithlord = vrrig;
                                        sithright = true;
                                        sithdist = Ray.distance;
                                    }
                                }
                            }
                            if (vrrig.leftIndex.calcT < 0.5f && vrrig.leftMiddle.calcT > 0.5f)
                            {
                                Vector3 dir = vrrig.transform.Find("rig/hand.L").up;
                                Physics.SphereCast(vrrig.leftHandTransform.position + dir * 0.1f, 0.3f, dir, out var Ray, 512f, NoInvisLayerMask());
                                {
                                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                                    if (gunTarget && gunTarget.isLocal)
                                    {
                                        sithlord = vrrig;
                                        sithright = false;
                                        sithdist = Ray.distance;
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception swallowed) { Logs.Debug(swallowed); }
                }
            }
            else
            {
                if (sithright ? sithlord.rightIndex.calcT < 0.5f && sithlord.rightMiddle.calcT > 0.5f : sithlord.leftMiddle.calcT < 0.5f && sithlord.leftMiddle.calcT > 0.5f)
                {
                    Transform hand = sithright ? sithlord.rightHandTransform : sithlord.leftHandTransform;
                    Vector3 dir = sithright ? sithlord.transform.Find("rig/hand.R").up : sithlord.transform.Find("rig/hand.L").up;
                    Vector3 body = References.BodyCollider.transform.position;
                    TeleportPlayer(body + FreeSpaceMove((hand.position + dir * sithdist - body) * 0.1f));
                    References.Rigidbody.linearVelocity = Vector3.zero;
                    ZeroGravity();
                }
                else
                    sithlord = null;
            }
        }

        // TeleportTo resets the head position the game sweeps from, so its own collision never stops these moves
        private static Vector3 FreeSpaceMove(Vector3 move)
        {
            GTPlayer player = References.Player;
            SphereCollider headCollider = References.HeadCollider;
            Quaternion rotation = headCollider.transform.rotation;
            LayerMask layers = player.locomotionEnabledLayers;
            Vector3 start = headCollider.transform.position;
            Vector3 head = start;
            float radius = headCollider.radius * 0.9f * player.scale;
            float skin = 0.01f * player.scale;

            for (int i = 0; i < 4; i++)
            {
                bool pushed = false;
                int count = Physics.OverlapSphereNonAlloc(head, radius, sithOverlaps, layers, QueryTriggerInteraction.Ignore);
                for (int j = 0; j < count; j++)
                {
                    Transform surface = sithOverlaps[j].transform;
                    if (!Physics.ComputePenetration(headCollider, head, rotation, sithOverlaps[j], surface.position, surface.rotation, out Vector3 normal, out float depth)) continue;
                    head += normal * depth;
                    pushed = true;
                }
                if (!pushed) break;
            }

            Vector3 down = GTPlayerTransform.Down;
            float length = Mathf.Max((Vector3.Dot(rotation * player.bodyOffset, down) + player.bodyInitialHeight) * player.scale - radius, 0f);
            if (Physics.SphereCast(head, radius, down, out RaycastHit ground, length, layers, QueryTriggerInteraction.Ignore))
            {
                float reach = Mathf.Max(ground.distance - skin, 0f);
                float rise = length - reach;
                if (Physics.SphereCast(head, radius, -down, out RaycastHit ceiling, rise + skin, layers, QueryTriggerInteraction.Ignore))
                    rise = Mathf.Max(ceiling.distance - skin, 0f);
                head -= down * rise;
                length = reach + rise;
            }

            Vector3 body = down * length;
            for (int i = 0; i < 4; i++)
            {
                float distance = move.magnitude;
                if (distance < 0.00001f) break;

                Vector3 direction = move / distance;
                bool blocked = Physics.CapsuleCast(head, head + body, radius, direction, out RaycastHit hit, distance + skin, layers, QueryTriggerInteraction.Ignore);
                // capsule casts can miss mesh floors at triangle seams, sphere casts don't
                for (int j = 0; j < 3; j++)
                    if (Physics.SphereCast(head + body * (j * 0.5f), radius, direction, out RaycastHit part, distance + skin, layers, QueryTriggerInteraction.Ignore) && (!blocked || part.distance < hit.distance))
                    {
                        hit = part;
                        blocked = true;
                    }

                float free = blocked ? Mathf.Clamp(hit.distance * 0.999f - skin, 0f, distance) : distance;
                head += direction * free;
                if (!blocked) break;

                float gap = (hit.distance - free) * -Vector3.Dot(direction, hit.normal);
                move = Vector3.ProjectOnPlane(direction * (distance - free), hit.normal) + hit.normal * Mathf.Max(skin - gap, 0f);
            }

            return head - start;
        }

        public static void SafetyBubble()
        {
            Vector3 body = References.BodyCollider.transform.position;
            bool near = false;
            foreach (VRRig rig in Players.ActiveRigs)
                near |= rig != null && !rig.isLocal && Vector3.Distance(rig.transform.position, body) < 2f;

            if (!near)
                return;

            foreach (VRRig rig in
                Players.ActiveRigs
                    .Where(rig => rig != null && !rig.isLocal)
                    .OrderBy(rig => Vector3.Distance(rig.transform.position, References.BodyCollider.transform.position)))
            {
                if (Vector3.Distance(rig.transform.position, References.BodyCollider.transform.position) < 2f)
                {
                    Vector3 direction = References.BodyCollider.transform.position - rig.transform.position;
                    direction = new Vector3(direction.x, 0f, direction.z).normalized;

                    TeleportPlayer(References.BodyCollider.transform.position + direction * 2f);
                }
            }
        }
        public static void SolidPlayers()
        {
            List<VRRig> toRemove = new List<VRRig>();
            foreach (VRRig rig in RigColliders.Keys)
            {
                if (!Players.ActiveRigs.Contains(rig))
                    toRemove.Add(rig);
            }

            foreach (GameObject gameObject in toRemove.SelectMany(removeRig => RigColliders[removeRig]))
                Object.Destroy(gameObject);

            foreach (VRRig rig in toRemove)
                RigColliders.Remove(rig);

            toRemove.Clear();

            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                if (!RigColliders.TryGetValue(vrrig, out List<GameObject> colliders))
                {
                    colliders = new List<GameObject>();

                    GameObject bodyCollider = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    colliders.Add(bodyCollider);
                    var bodyRenderer = bodyCollider.GetComponent<Renderer>().enabled = false;
                    bodyCollider.transform.localScale = new Vector3(0.3f, 0.55f, 0.3f);

                    for (int i = 0; i < 19; i++)
                    {
                        GameObject boneCollider = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        colliders.Add(boneCollider);
                        var boneRenderer = boneCollider.GetComponent<Renderer>().enabled = false;
                        boneCollider.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
                    }

                    RigColliders[vrrig] = colliders;
                }

                colliders[0].transform.position = vrrig.head.rigTarget.transform.position + new Vector3(0f, -0.12f, 0f);
                colliders[0].transform.rotation = vrrig.transform.rotation;

                Transform[] bones = vrrig.mainSkin.bones;
                for (int i = 0; i < 19; i++)
                {
                    GameObject boneCollider = colliders[i + 1];
                    Vector3 pointA = bones[Visual.bones[i * 2]].position;
                    Vector3 pointB = bones[Visual.bones[i * 2 + 1]].position;

                    boneCollider.transform.position = Vector3.Lerp(pointA, pointB, 0.5f);
                    boneCollider.transform.LookAt(pointB);
                    boneCollider.transform.localScale = new Vector3(0.2f, 0.2f, Vector3.Distance(pointA, pointB));
                }
            }
        }

        public static void DisableSolidPlayers()
        {
            foreach (var gameObject in RigColliders.Values.SelectMany(gameObjects => gameObjects))
                Object.Destroy(gameObject);

            RigColliders.Clear();
        }
        public static void ApplyPullMethod(int index) => pullMethod = index;
        public static void ProcessPullHand(bool left)
        {
            if ((left ? !leftGrab : !rightGrab))
                return;

            bool touchingGround = References.Player.IsHandTouching(left);
            previousTouchingGround.TryGetValue(left, out bool wasTouchingGround);

            if (!touchingGround && wasTouchingGround)
            {
                Vector3 normal = References.Player.lastHitInfoHand.normal;
                Vector3 direction = References.Rigidbody.linearVelocity.X_Z();
                Vector3 pull = (direction - normal * Vector3.Dot(direction, normal)).normalized * (direction.magnitude / References.Player.maxJumpSpeed * (0.25f * pullPowerScale));
                if (pull.y > 0f)
                    pull.y *= pullUphillScale;

                References.Player.transform.position += pull * (scaleWithPlayer ? References.Player.scale : 1f);
            }

            previousTouchingGround[left] = touchingGround;
        }

        public static void PullMod()
        {
            if (pullMethod == 0)
            {
                ProcessPullHand(false);
                ProcessPullHand(true);
                return;
            }

            bool released = false;
            foreach (bool left in pullHands)
            {
                bool touching = References.Player.IsHandTouching(left);
                previousTouchingGround.TryGetValue(left, out bool wasTouching);
                released |= wasTouching && !touching;
                previousTouchingGround[left] = touching;
            }

            pullReleaseTime = released ? 0.1f : Mathf.Max(0f, pullReleaseTime - Time.deltaTime);
            bool classic = pullMethod == 1;

            if (!(leftGrab || rightGrab) || (classic ? !released : pullReleaseTime <= 0f))
            {
                smoothedPull = Vector3.zero;
                return;
            }

            Vector3 pull = GetPull(References.Rigidbody.linearVelocity) * (classic ? 1f : Time.deltaTime / Time.fixedDeltaTime);
            References.Player.transform.position += pull * (scaleWithPlayer ? References.Player.scale : 1f);
        }

        private static Vector3 GetPull(Vector3 velocity)
        {
            const float maxVelocity = 15f;
            float power = 0.025f * pullPowerScale;

            if (pullMethod == 1)
                return AxisPull(velocity, power);

            velocity = Vector3.ClampMagnitude(velocity, maxVelocity);
            float speed = Mathf.Clamp01(velocity.magnitude / maxVelocity);
            float maxPull = 0.07f * Mathf.Max(1f, pullPowerScale, pullUphillScale);
            Vector3 pull;

            switch (pullMethod)
            {
                case 3:
                    pull = AxisPull(velocity, Mathf.Clamp(power + velocity.magnitude * 0.001f, power, power * 8f)) * Mathf.Lerp(0.85f, 1.5f, speed);
                    break;
                case 5:
                    pull = AxisPull(velocity, Mathf.Lerp(power * 0.25f, power, Mathf.Sin(speed * Mathf.PI * 0.5f)));
                    break;
                case 6:
                    float alignment = Mathf.Clamp01(Vector3.Dot(velocity.normalized, References.BodyCollider.transform.forward));
                    pull = AxisPull(velocity, power * Mathf.Lerp(0.5f, 1f, alignment));
                    break;
                case 7:
                    pull = AxisPull(velocity, Mathf.Lerp(power * 0.25f, power, speed * speed));
                    break;
                default:
                    pull = AxisPull(velocity, power);
                    break;
            }

            pull = Vector3.ClampMagnitude(pull, maxPull);

            if (pullMethod == 4)
                pull = smoothedPull = Vector3.Lerp(smoothedPull, pull, 1f - Mathf.Exp(-12f * Time.deltaTime));

            return pull;
        }

        private static Vector3 AxisPull(Vector3 velocity, float power) =>
            new Vector3(velocity.x * power, velocity.y * 0.02f * pullUphillScale, velocity.z * power);
        public static void ThrowControllers()
        {
            if (leftPrimary)
            {
                if (leftThrow != null)
                {
                    References.Player.GetControllerTransform(true).position = leftThrow.transform.position;
                    References.Player.GetControllerTransform(true).rotation = leftThrow.transform.rotation;
                }
                else
                {
                    leftThrow = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    leftThrow.GetComponent<Renderer>().enabled = false;
                    Object.Destroy(leftThrow.GetComponent<BoxCollider>());

                    leftThrow.transform.position = References.Player.GetControllerTransform(true).position;
                    leftThrow.transform.rotation = References.Player.GetControllerTransform(true).rotation;
                    Rigidbody comp = leftThrow.AddComponent(typeof(Rigidbody)) as Rigidbody;
                    comp.linearVelocity = References.Player.LeftHand.velocityTracker.GetAverageVelocity(true, 0);
                    try
                    {
                        if (GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/LeftHand Controller").GetComponent<GorillaVelocityEstimator>() == null)
                            GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/LeftHand Controller").AddComponent<GorillaVelocityEstimator>();

                        comp.angularVelocity = GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/LeftHand Controller").GetComponent<GorillaVelocityEstimator>().angularVelocity;
                    }
                    catch (Exception swallowed) { Logs.Debug(swallowed); }
                }
            }
            else
            {
                if (leftThrow != null)
                {
                    Object.Destroy(leftThrow);
                    leftThrow = null;
                }
            }

            if (rightPrimary)
            {
                if (rightThrow != null)
                {
                    References.Player.GetControllerTransform(false).position = rightThrow.transform.position;
                    References.Player.GetControllerTransform(false).rotation = rightThrow.transform.rotation;
                }
                else
                {
                    rightThrow = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    rightThrow.GetComponent<Renderer>().enabled = false;
                    Object.Destroy(rightThrow.GetComponent<BoxCollider>());

                    rightThrow.transform.position = References.Player.GetControllerTransform(false).position;
                    rightThrow.transform.rotation = References.Player.GetControllerTransform(false).rotation;
                    Rigidbody comp = rightThrow.AddComponent(typeof(Rigidbody)) as Rigidbody;
                    comp.linearVelocity = References.Player.RightHand.velocityTracker.GetAverageVelocity(true, 0);
                    try
                    {
                        if (GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/RightHand Controller").GetComponent<GorillaVelocityEstimator>() == null)
                            GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/RightHand Controller").AddComponent<GorillaVelocityEstimator>();

                        comp.angularVelocity = GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/RightHand Controller").GetComponent<GorillaVelocityEstimator>().angularVelocity;
                    }
                    catch (Exception swallowed) { Logs.Debug(swallowed); }
                }
            }
            else
            {
                if (rightThrow != null)
                {
                    Object.Destroy(rightThrow);
                    rightThrow = null;
                }
            }
        }
        public static void EnableControllerFlick()
        {
            flickLeft = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(flickLeft.GetComponent<BoxCollider>());
            flickLeft.GetComponent<Renderer>().enabled = false;
            flickLeft.AddComponent<GorillaVelocityTracker>();
            Rigidbody leftRigid = flickLeft.AddComponent<Rigidbody>();
            leftRigid.isKinematic = true;
            leftRigid.useGravity = false;

            flickRight = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(flickRight.GetComponent<BoxCollider>());
            flickRight.GetComponent<Renderer>().enabled = false;
            flickRight.AddComponent<GorillaVelocityTracker>();
            Rigidbody rightRigid = flickRight.AddComponent<Rigidbody>();
            rightRigid.isKinematic = true;
            rightRigid.useGravity = false;
        }

        public static void DisableControllerFlick()
        {
            Object.Destroy(flickLeft);
            Object.Destroy(flickRight);
        }
        public static void ControllerFlick()
        {
            if (leftPrimary)
            {
                if (initialRotationLeft == Quaternion.identity)
                    initialRotationLeft = References.LeftHand.rotation;

                Rigidbody rigidbody = flickLeft.GetComponent<Rigidbody>();
                if (rigidbody.isKinematic)
                {
                    rigidbody.isKinematic = false;
                    rigidbody.linearVelocity = rigidbody.GetComponent<GorillaVelocityTracker>().GetAverageVelocity(true, 0);
                }

                References.LeftHand.position = References.HeadCollider.transform.position - flickLeft.transform.position;
                References.LeftHand.rotation = initialRotationLeft;
            }
            else
            {
                Rigidbody rigidbody = flickLeft.GetComponent<Rigidbody>();
                rigidbody.isKinematic = true;
                flickLeft.transform.position = References.HeadCollider.transform.position - References.LeftHand.position;
                initialRotationLeft = Quaternion.identity;
            }

            if (rightPrimary)
            {
                if (initialRotationRight == Quaternion.identity)
                    initialRotationRight = References.RightHand.rotation;

                Rigidbody rigidbody = flickRight.GetComponent<Rigidbody>();
                if (rigidbody.isKinematic)
                {
                    rigidbody.isKinematic = false;
                    rigidbody.linearVelocity = rigidbody.GetComponent<GorillaVelocityTracker>().GetAverageVelocity(true, 0);
                }

                References.RightHand.position = References.HeadCollider.transform.position - flickRight.transform.position;
                References.RightHand.rotation = initialRotationRight;
            }
            else
            {
                Rigidbody rigidbody = flickRight.GetComponent<Rigidbody>();
                rigidbody.isKinematic = true;
                flickRight.transform.position = References.HeadCollider.transform.position - References.RightHand.position;
                initialRotationRight = Quaternion.identity;
            }
        }

        public static void StickLongArms()
        {
            References.Player.GetControllerTransform(true).transform.position = References.LeftHand.position + References.LeftHand.forward * ((armlength - 0.917f) * References.Player.scale);
            References.Player.GetControllerTransform(false).transform.position = References.RightHand.position + References.RightHand.forward * ((armlength - 0.917f) * References.Player.scale);
        }
        public static void EnableSteamLongArms()
        {
            if (passWorldScaleCheck)
            {
                Vector3 headPosition = ControllerInputPoller.DevicePosition(XRNode.Head);
                Vector3 leftHandPosition = ControllerInputPoller.DevicePosition(XRNode.LeftHand);
                Vector3 rightHandPosition = ControllerInputPoller.DevicePosition(XRNode.RightHand);

                bool bothHandsNotMoving =
                    References.Player.RightHand.velocityTracker.GetAverageVelocity(true, 0).magnitude < 2f &&
                    References.Player.LeftHand.velocityTracker.GetAverageVelocity(true, 0).magnitude < 2f;

                bool handsNearHead =
                    headPosition.Distance(leftHandPosition) < 0.2f &&
                    headPosition.Distance(rightHandPosition) < 0.2f &&
                    bothHandsNotMoving;

                if (handsNearHead && !wasHandsNearHead)
                {
                    lastFramePosition = References.BodyCollider.transform.position;
                    DisableSteamLongArms();
                }

                if (!handsNearHead && wasHandsNearHead)
                {
                    if (lastFramePosition.HasValue)
                    {
                        TeleportPlayer(lastFramePosition.Value);
                        lastFramePosition = null;
                    }
                }

                wasHandsNearHead = handsNearHead;
            }

            References.Player.transform.localScale = Vector3.one * (References.LocalRig.NativeScale * armlength);
        }

        public static void DisableSteamLongArms() =>
            References.Player.transform.localScale = Vector3.one * References.LocalRig.NativeScale;
        public static void Extenders()
        {
            extendingTime += rightJoystickClick ? 0 - Time.unscaledDeltaTime : Time.unscaledDeltaTime;
            if (extendingTime > 1) extendingTime = 1;
            if (extendingTime < 0) extendingTime = 0;

            float delayedLength = (armlength - 1f) * extendingTime + 1f;
            References.Player.transform.localScale = new Vector3(delayedLength, delayedLength, delayedLength);
        }

        public static void MultipliedLongArms()
        {
            References.Player.GetControllerTransform(true).transform.position = References.HeadCollider.transform.position - (References.HeadCollider.transform.position - References.LeftHand.position) * armlength;
            References.Player.GetControllerTransform(false).transform.position = References.HeadCollider.transform.position - (References.HeadCollider.transform.position - References.RightHand.position) * armlength;
        }

        public static void VerticalLongArms()
        {
            Vector3 lefty = References.HeadCollider.transform.position - References.LeftHand.position;
            lefty.y *= armlength;
            Vector3 righty = References.HeadCollider.transform.position - References.RightHand.position;
            righty.y *= armlength;
            References.Player.GetControllerTransform(true).transform.position = References.HeadCollider.transform.position - lefty;
            References.Player.GetControllerTransform(false).transform.position = References.HeadCollider.transform.position - righty;
        }

        public static void HorizontalLongArms()
        {
            Vector3 lefty = References.HeadCollider.transform.position - References.LeftHand.position;
            lefty.x *= armlength;
            lefty.z *= armlength;
            Vector3 righty = References.HeadCollider.transform.position - References.RightHand.position;
            righty.x *= armlength;
            righty.z *= armlength;
            References.Player.GetControllerTransform(true).position = References.HeadCollider.transform.position - lefty;
            References.Player.GetControllerTransform(false).position = References.HeadCollider.transform.position - righty;
        }
        public static void CreateVelocityTrackers()
        {
            lvT = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(lvT.GetComponent<BoxCollider>());
            lvT.GetComponent<Renderer>().enabled = false;
            lvT.AddComponent<GorillaVelocityTracker>();

            rvT = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(rvT.GetComponent<BoxCollider>());
            rvT.GetComponent<Renderer>().enabled = false;
            rvT.AddComponent<GorillaVelocityTracker>();
        }

        public static void DestroyVelocityTrackers()
        {
            Object.Destroy(lvT);
            Object.Destroy(rvT);
        }
        public static void ApplyPredictionAmount(int index) => predCount = PredictionAmounts[index];
        public static void VelocityLongArms()
        {
            lvT.transform.position = References.HeadCollider.transform.position - References.LeftHand.position;
            rvT.transform.position = References.HeadCollider.transform.position - References.RightHand.position;
            References.Player.GetControllerTransform(true).transform.position -= lvT.GetComponent<GorillaVelocityTracker>().GetAverageVelocity(true, 0) * predCount;
            References.Player.GetControllerTransform(false).transform.position -= rvT.GetComponent<GorillaVelocityTracker>().GetAverageVelocity(true, 0) * predCount;
        }

        public static void ApplyFakeLagStrength(int index) => fakeLagDelay = index / 10f;
        public static void ApplyTimerSpeed(int index) => timerPower = index / 10f;
        public static void Timer()
        {
            References.Player.debugMovement = true;
            Time.timeScale = timerPower;
        }

        public static void FlickJump()
        {
            if (rightPrimary)
                References.Player.GetControllerTransform(false).transform.position = References.RightHand.position + new Vector3(0f, -1.5f, 0f);
        }
        public static void PlayspaceAbuse()
        {
            if (rightPrimary)
            {
                keepVelocityUntil ??= Time.time + 0.5f;
                velocity ??= References.Rigidbody.linearVelocity;

                if (Time.time < keepVelocityUntil)
                    References.Rigidbody.linearVelocity = velocity.Value;

                longJumpPower ??= (References.Rigidbody.linearVelocity * playspaceAbusePower).X_Z();
                References.Player.transform.position += longJumpPower.Value;
            }
            else
            {
                longJumpPower = null;
                velocity = null;
            }
        }

        public static void BunnyHop()
        {
            Physics.Raycast(References.BodyCollider.transform.position - new Vector3(0f, 0.2f, 0f), Vector3.down, out var Ray, 512f, References.Player.locomotionEnabledLayers);

            if (Ray.distance < 0.15f)
                References.Rigidbody.linearVelocity = new Vector3(References.Rigidbody.linearVelocity.x, References.Player.jumpMultiplier * 2.727272727f, References.Rigidbody.linearVelocity.z);
        }

        public static void Strafe()
        {
            Vector3 direction = Manager.GetIndex("Hand Oriented Strafe").enabled
                ? new Vector3(-References.RightHand.up.x, 0f, -References.RightHand.up.z).normalized
                : References.BodyCollider.transform.forward;

            float power = References.Player.maxJumpSpeed;
            Vector3 velocity = direction * power;

            References.Rigidbody.linearVelocity = new Vector3(velocity.x, References.Rigidbody.linearVelocity.y, velocity.z);
        }

        public static void DynamicStrafe()
        {
            Vector3 direction = Manager.GetIndex("Hand Oriented Strafe").enabled
                ? new Vector3(-References.RightHand.up.x, 0f, -References.RightHand.up.z).normalized
                : References.BodyCollider.transform.forward;

            float power = new Vector3(References.Rigidbody.linearVelocity.x, 0, References.Rigidbody.linearVelocity.z).magnitude;
            Vector3 velocity = direction * power;

            References.Rigidbody.linearVelocity = new Vector3(velocity.x, References.Rigidbody.linearVelocity.y, velocity.z);
        }

        public static void GroundHelper()
        {
            if (rightGrab)
            {
                Vector3 x3 = References.Rigidbody.linearVelocity;
                if (x3.y > 0f)
                    References.Rigidbody.linearVelocity = new Vector3(x3.x, 0f, x3.z);
            }
        }

        public static void LowFPSMovement()
        {
            References.Player.velocityHistorySize = 12;
            References.Player.InitializeValues();
        }

        public static void PreBouncy()
        {
            preBounciness = References.BodyCollider.material.bounciness;
            whateverthisis = References.BodyCollider.material.bounceCombine;
            preFrictiness = References.BodyCollider.material.dynamicFriction;
        }

        public static void Bouncy()
        {
            References.BodyCollider.material.bounciness = 1f;
            References.BodyCollider.material.bounceCombine = PhysicsMaterialCombine.Maximum;
            References.BodyCollider.material.dynamicFriction = 0f;
        }

        public static void PostBouncy()
        {
            References.BodyCollider.material.bounciness = preBounciness;
            References.BodyCollider.material.bounceCombine = whateverthisis;
            References.BodyCollider.material.dynamicFriction = preFrictiness;
        }

        public static void DisableWater()
        {
            foreach (WaterVolume waterVolume in GetAllType<WaterVolume>())
            {
                GameObject v = waterVolume.gameObject;
                v.layer = LayerMask.NameToLayer("TransparentFX");
            }
        }

        public static void SolidWater()
        {
            foreach (WaterVolume waterVolume in GetAllType<WaterVolume>())
            {
                GameObject v = waterVolume.gameObject;
                v.layer = LayerMask.NameToLayer("Default");
            }
        }

        public static void FixWater()
        {
            foreach (WaterVolume waterVolume in GetAllType<WaterVolume>())
            {
                GameObject v = waterVolume.gameObject;
                v.layer = LayerMask.NameToLayer("Water");
            }
        }
        public static void AirSwim()
        {
            if (airSwimPart == null)
            {
                airSwimPart = Object.Instantiate(GetObject("Environment Objects/LocalObjects_Prefab/ForestToBeach/ForestToBeach_Prefab_V4/ForestToBeach_Geo/CaveWaterVolume"));
                airSwimPart.transform.localScale = new Vector3(5f, 5f, 5f);
                airSwimPart.GetComponent<Renderer>().enabled = false;
            }
            else
            {
                References.Player.audioManager.UnsetMixerSnapshot();
                airSwimPart.transform.position = References.HeadCollider.transform.position + new Vector3(0f, 2.5f, 0f);
            }
        }

        public static void DisableAirSwim()
        {
            if (airSwimPart != null)
                Object.Destroy(airSwimPart);
        }

        public static void SetSwimSpeed(float speed = 3f) =>
            References.Player.swimmingParamsList.ForEach(s => s.swimmingVelocityOutOfWaterDrainRate = speed);
        public static void LiquidRunHelper(bool enable)
        {
            if (enable)
            {
                waterSurfaceJumpAmount = References.Player.swimmingParamsList.Select(s => s.waterSurfaceJumpAmount).ToList();
                waterSurfaceJumpMaxSpeed = References.Player.swimmingParamsList.Select(s => s.waterSurfaceJumpMaxSpeed).ToList();

                References.Player.swimmingParamsList.ForEach(s =>
                {
                    s.waterSurfaceJumpAmount = 1.25f;
                    s.waterSurfaceJumpMaxSpeed = 4.333f;
                });
            }
            else
            {
                for (int i = 0; i < References.Player.swimmingParamsList.Count; i++)
                {
                    References.Player.swimmingParamsList[i].waterSurfaceJumpAmount = waterSurfaceJumpAmount[i];
                    References.Player.swimmingParamsList[i].waterSurfaceJumpMaxSpeed = waterSurfaceJumpMaxSpeed[i];
                }
            }
        }



























        public static void ApplyTinnitusHz(int index) => targetHz = 4000 + index * 500;
        public static AudioClip CreateTinnitusSound(int targetHz, float seconds = 180f)
        {
            var vm = Voices.Get();
            int sampleRate = vm.OutputRate;

            int hz = Mathf.Clamp(targetHz, 1, (sampleRate / 2) - 1);
            int samples = Mathf.CeilToInt(sampleRate * seconds);

            var clip = AudioClip.Create("tinnitus", samples, 1, sampleRate, false);
            var data = new float[samples];

            double inc = (double)hz / sampleRate;

            for (int i = 0; i < samples; i++)
                data[i] = (float)Math.Sin(2.0 * Math.PI * hz * i / sampleRate);

            clip.SetData(data, 0);
            return clip;
        }

        public static void RemoveCopy()
        {
            gunLocked = false;
            lockTarget = null;
            References.LocalRig.enabled = true;
        }













        public static void ApplyMultiplicationAmount(int index) => multiplicationAmount = index;

        #region Tweaks

        #endregion


        [RunOnLaunch(LaunchPriority.Macros)]
        public static void Initialize()
        {
            try
            {
                LoadMacros();
            }
            catch (Exception exc)
            {
                Logs.LogError(
                $"Error with Movement.LoadMacros() at {exc.StackTrace}: {exc.Message}");
            }
        }
        #endregion

        /// <summary>
        /// Velocity based fly,'s Velocity Fly. Instead of teleporting the player,
        /// it stacks fly velocity onto the rigidbody while holding A, keeping momentum.
        /// </summary>
        public static void VelocityFly()
        {
            if (rightPrimary)
                References.Rigidbody.linearVelocity += References.HeadCollider.transform.forward * (Time.deltaTime * 40f);
        }

        /// <summary>
        /// Anti Planet Pull, Disables every gravity zone in range so planets in the space map stop pulling you.
        /// </summary>
        public static void ToggleAntiPlanetPull()
        {
            antiPlanetPull = !antiPlanetPull;

            foreach (GorillaTag.Gravity.BasicGravityZone zone in GetAllType<GorillaTag.Gravity.BasicGravityZone>())
                zone.enabled = !antiPlanetPull;
        }

        public static bool antiPlanetPull;

        /// <summary>
        /// PBBV Walk, Locks your movement speed to zero so you can only turn in place.
        /// </summary>
        public static void PBBVWalk()
        {
            pbbvWalk = !pbbvWalk;
            References.Player.maxJumpSpeed = pbbvWalk ? 0f : References.Player.maxJumpSpeed;
        }

        public static bool pbbvWalk;

        /// <summary>
        /// No Slippery Walls, Overrides the slippery wall surfaces in the forest pit with normal ones.
        /// </summary>
        public static void EnableNoSlipperyWalls()
        {
            try
            {
                GorillaSurfaceOverride lower = GetObject("Environment Objects/ForestObjects/PersistentObjects/pit lower slippery wall")?.GetComponent<GorillaSurfaceOverride>();
                GorillaSurfaceOverride upper = GetObject("Environment Objects/ForestObjects/PersistentObjects/pit upper slippery wall")?.GetComponent<GorillaSurfaceOverride>();

                if (upper != null && upper.overrideIndex != 5)
                {
                    if (lower != null) lower.overrideIndex = 5;
                    upper.overrideIndex = 5;
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void DisableNoSlipperyWalls()
        {
            try
            {
                GorillaSurfaceOverride lower = GetObject("Environment Objects/ForestObjects/PersistentObjects/pit lower slippery wall")?.GetComponent<GorillaSurfaceOverride>();
                GorillaSurfaceOverride upper = GetObject("Environment Objects/ForestObjects/PersistentObjects/pit upper slippery wall")?.GetComponent<GorillaSurfaceOverride>();

                if (upper != null && upper.overrideIndex != 3)
                {
                    if (lower != null) lower.overrideIndex = 2;
                    upper.overrideIndex = 3;
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void EnableVelMaxBoost() => iiMenu.Patches.Locomotion.VelMaxBoost.Enabled = true;
        public static void DisableVelMaxBoost() => iiMenu.Patches.Locomotion.VelMaxBoost.Enabled = false;

        public enum SelfBotMode
        {
            Default,
            Ghost,
            Modder
        }

        public static SelfBotMode botMode = SelfBotMode.Default;
        public static readonly string[] BotModeNames = { "Default AI", "Ghost AI", "Modder AI" };

        public static void ApplyBotMode(int index) =>
            botMode = (SelfBotMode)index;

        private const float BotMoveSpeed = 11f;
        private const float BotChaseSpeed = 0.1f;

        private static string ownerId = "";
        private static readonly List<VRRig> metPlayers = new List<VRRig>();

        private static bool rightGripHeld;
        private static bool rightTriggerHeld;

        private static bool randomWalk;
        private static float walkStart;
        private static float randomWalkLength;

        private static string fakeMod = "";
        private static bool jumpOnCooldown;

        private static float pathCooldown;
        private static float checkDistance = 0.45f;
        private static Vector3 lastBestPath = Vector3.forward;
        private static bool arrived;

        private static float lastMoveIntent;
        private static float stuckCheckTime;
        private static float escapeUntil;
        private static Vector3 stuckSample;
        private static Vector3 escapeDirection = Vector3.forward;

        #region Helpers
        private static Transform BotHead => BotInVR ? botHead : References.HeadCollider.transform;

        // The headset turns your head back every frame, so in VR the bot steers with a head of its own
        private static Transform botHead;
        private static int botFrame = -10, botScrambled = -10;
        private static bool BotInVR => botHead != null && Time.frameCount - botFrame <= 1;

        private static void RunVRBot()
        {
            Transform head = References.HeadCollider.transform;
            if (!BotInVR)
            {
                if (botHead == null)
                {
                    botHead = new GameObject("iiMenu_BotHead").transform;
                    UnityEngine.Object.DontDestroyOnLoad(botHead.gameObject);
                }
                botHead.rotation = Quaternion.Euler(0f, head.eulerAngles.y, 0f);
                ForgetWalkHands();
            }

            botFrame = Time.frameCount;
            botHead.position = head.position;
            AnimateWalkHands(Time.time - lastMoveIntent < 0.1f, false, false);
            KeepWalkHands();
        }

        private static void PauseVRBot()
        {
            if (BotInVR)
            {
                walkHandsReturned = Time.time;
                botFrame = -10;
                ForgetWalkHands();
                SetRightHandHeld(false);
            }
            ReturnWalkHands();
        }

        // Shows others the head of the bot and not yours
        [HarmonyPatch(typeof(VRRig), nameof(VRRig.PostTick))]
        public class BotRigPatch
        {
            public static void Postfix(VRRig __instance)
            {
                if (!BotInVR || !__instance.isLocal || !__instance.enabled)
                    return;

                __instance.transform.rotation = Quaternion.Euler(0f, botHead.eulerAngles.y, 0f);
                __instance.head.MapMine(__instance.scaleFactor, __instance.playerOffsetTransform);
                __instance.leftHand.MapMine(__instance.scaleFactor, __instance.playerOffsetTransform);
                __instance.rightHand.MapMine(__instance.scaleFactor, __instance.playerOffsetTransform);
                __instance.head.rigTarget.rotation = Time.frameCount - botScrambled <= 1 ? UnityEngine.Random.rotation : botHead.rotation * Quaternion.Euler(__instance.head.trackingRotationOffset);
            }
        }

        private static bool Escaping => Time.time < escapeUntil;

        private static bool BotTick()
        {
            if (XRSettings.isDeviceActive)
            {
                if (menu != null || References.Rigidbody.isKinematic)
                {
                    PauseVRBot();
                    return false;
                }
                RunVRBot();
            }

            ApplyHeldInput();
            UpdateStuck();
            return true;
        }

        // Flags the bot as stuck when it keeps pushing but barely moves, then sends it the way with the most open space.
        private static void UpdateStuck()
        {
            if (Escaping || Time.time < stuckCheckTime)
                return;

            stuckCheckTime = Time.time + 0.75f;

            Vector3 position = References.BodyCollider.transform.position;
            bool stuck = Time.time - lastMoveIntent < 0.75f && Vector3.Distance(position, stuckSample) < 0.15f;
            stuckSample = position;

            if (!stuck)
                return;

            float bestClearance = -1f;
            float offset = UnityEngine.Random.Range(0f, 45f);

            for (int i = 0; i < 8; i++)
            {
                Vector3 direction = Quaternion.AngleAxis(offset + i * 45f, Vector3.up) * Vector3.forward;
                float clearance = Physics.SphereCast(position, 0.2f, direction, out RaycastHit hit, 3f, 513) ? hit.distance : 3f;

                if (clearance <= bestClearance)
                    continue;

                bestClearance = clearance;
                escapeDirection = direction;
            }

            escapeUntil = Time.time + 0.8f;
            BotAddVelocity(Vector3.up * BotChaseSpeed * 2.2f);
        }

        private static bool InMode(params GameModeType[] modes)
        {
            if (!iiMenu.Core.Networking.InRoom || ManagerRegistry.GorillaGameManager == null)
                return false;

            return Array.IndexOf(modes, ManagerRegistry.GorillaGameManager.GameType()) >= 0;
        }

        private static VRRig ClosestRig(Func<VRRig, bool> filter) =>
            ActiveRigs
                .Where(rig => rig != null && rig != References.LocalRig && filter(rig))
                .OrderBy(rig => rig.Distance(References.LocalRig))
                .FirstOrDefault();

        private static bool IsGuardianRig(VRRig rig)
        {
            NetPlayer player = rig.GetPlayer();
            return player != null && GameModes.IsGuardian(player);
        }

        private static bool LockOwner =>
            Manager.GetIndex("Lock Bot Owner").enabled;

        private static void BotAddVelocity(Vector3 force)
        {
            lastMoveIntent = Time.time;
            References.Rigidbody.AddForce(force, ForceMode.VelocityChange);
        }

        // These pushes are added every frame, and a headset has fewer of them
        private static void BotPush(Vector3 force) =>
            BotAddVelocity(BotInVR ? force * (Time.deltaTime * 144f) : force);

        private static void StepForward(float speedMultiplier = 1f)
        {
            if (Escaping)
                BotHead.forward = escapeDirection;

            BotPush(BotHead.forward * BotChaseSpeed * speedMultiplier);
        }

        private static void Wander(float speedMultiplier)
        {
            if (UnityEngine.Random.Range(0, 400) == 300)
                BotHead.forward += RandomVector3(90f);

            StepForward(speedMultiplier);
        }

        private static void ApplyHeldInput()
        {
            if (rightGripHeld)
            {
                References.InputPoller.rightControllerGripFloat = 1f;
                References.InputPoller.rightGrab = true;
                References.InputPoller.rightGrabRelease = false;
            }

            if (rightTriggerHeld)
                References.InputPoller.rightControllerIndexFloat = 1f;
        }

        private static void SetRightHandHeld(bool held)
        {
            rightGripHeld = held;
            rightTriggerHeld = held;
        }

        private static void PutHandInFront()
        {
            Transform head = BotHead;
            References.Player.RightHand.controllerTransform.position = head.position + head.forward * 0.4f + head.right * 0.2f;
        }

        public static void StopBot()
        {
            PauseVRBot();
            SetRightHandHeld(false);
            fakeMod = "";
            randomWalk = false;
            escapeUntil = 0f;
            metPlayers.Clear();
        }

        public static bool FistBumpGesture(VRRig target)
        {
            Vector3 me = References.Player.transform.position;
            bool close = Vector3.Distance(me, target.rightHand.rigTarget.position) < 1.3f || Vector3.Distance(me, target.leftHand.rigTarget.position) < 1.3f;
            bool fist = (target.rightIndex.calcT > 0.2f && target.rightMiddle.calcT > 0.2f) || (target.leftIndex.calcT > 0.2f && target.leftMiddle.calcT > 0.2f);

            return close && fist;
        }

        public static bool HighFive(VRRig target)
        {
            bool fingersCurled = target.rightIndex.calcT > 0.2f || target.rightMiddle.calcT > 0.2f || target.leftIndex.calcT > 0.2f || target.leftMiddle.calcT > 0.2f;
            if (fingersCurled)
                return false;

            Vector3 me = References.Player.transform.position;
            return Vector3.Distance(me, target.rightHand.rigTarget.position) < 1f || Vector3.Distance(me, target.leftHand.rigTarget.position) < 1f;
        }

        // Greets whoever is in reach: fist bump if offered, high five if an open hand is held out.
        private static void GreetGestures(VRRig target, bool lookAtTarget)
        {
            if (FistBumpGesture(target))
            {
                SetRightHandHeld(true);
                if (lookAtTarget)
                    BotHead.LookAt(target.transform.position);

                PutHandInFront();
                return;
            }

            SetRightHandHeld(false);
            if (HighFive(target))
            {
                PutHandInFront();
                References.Player.RightHand.controllerTransform.Rotate(0f, 90f, 0f);
            }
        }

        public static Vector3 GetBestDirection(Vector3 targetPosition)
        {
            if (Escaping)
                return escapeDirection;

            Transform body = References.BodyCollider.transform;
            Visual.DrawLine(body.position, targetPosition, Color.yellow, Color.magenta);

            if (Time.time > pathCooldown || Vector3.Distance(body.position, targetPosition) < 10f)
            {
                pathCooldown = Time.time + 0.2f;

                Vector3[] directions = { body.forward, -body.forward, body.right, -body.right, body.up, -body.up };
                float bestDistance = float.PositiveInfinity;
                const int layerMask = 513;

                foreach (Vector3 direction in directions)
                {
                    Vector3 probe = body.position + direction * checkDistance;
                    bool blocked = Physics.Raycast(body.position, direction, checkDistance, layerMask) || Physics.CheckSphere(probe, 0.1f, layerMask);

                    Visual.DrawLine(body.position, probe, blocked ? Color.red : Color.green, blocked ? Color.red : Color.green);
                    if (blocked)
                        continue;

                    float distance = Vector3.Distance(probe, targetPosition);
                    if (distance >= bestDistance)
                        continue;

                    bestDistance = distance;
                    lastBestPath = direction;
                }
            }

            Visual.DrawLine(body.position, body.position + lastBestPath * checkDistance, Color.cyan, Color.cyan);
            checkDistance = UnityEngine.Random.Range(0.1f, 0.63f);

            return lastBestPath;
        }
        #endregion

        #region Owner
        private static VRRig GetOwnerRig() =>
            string.IsNullOrEmpty(ownerId) ? null : ActiveRigs.FirstOrDefault(rig => rig != null && rig.GetPlayer()?.UserId == ownerId);

        private static void UpdateOwner()
        {
            VRRig ownerRig = GetOwnerRig();
            if (ownerRig == null)
            {
                if (!LockOwner)
                    ownerId = "";
            }
            else
                Visual.DrawLine(ownerRig.transform.position, ownerRig.transform.position + Vector3.up, Color.green, Color.green, 0.05f);

            if (LockOwner)
                return;

            // Owner is whoever holds a pointing right hand against the bot.
            foreach (VRRig rig in ActiveRigs)
            {
                if (rig == null || rig == References.LocalRig || rig.rightIndex.calcT < 0.7f || rig.rightMiddle.calcT > 0.4f)
                    continue;

                Vector3 botPosition = References.LocalRig.transform.position;
                if (Vector3.Distance(rig.leftHand.rigTarget.position, botPosition) > 0.2f && Vector3.Distance(rig.rightHand.rigTarget.position, botPosition) > 0.2f)
                    continue;

                NetPlayer player = rig.GetPlayer();
                ownerId = player.UserId;
                Notifications.SendFormat("green", "BOT", $"{player.NickName} is now your owner! They can command the bot by changing their name.");
            }
        }

        private static void FollowOwner(VRRig ownerRig)
        {
            string command = ownerRig.GetPlayer().NickName;

            if (command == "LEAVE")
                ManagerRegistry.NetworkSystem.ReturnToSinglePlayer();

            if (command == "FOLLOWME")
            {
                BotHead.LookAt(ownerRig.transform.position);
                StepForward();
            }

            // Owner points with their right hand to send the bot at whoever they are looking at.
            if (ownerRig.rightMiddle.calcT >= 0.7f && ownerRig.rightIndex.calcT <= 0.3f)
            {
                Transform hand = ownerRig.rightHand.rigTarget;
                Vector3 origin = hand.position + hand.up * 0.3f;

                if (Physics.Raycast(origin, hand.up, out RaycastHit hit))
                {
                    Visual.DrawLine(origin, hit.point, Color.green, Color.green, 0.04f, 0.5f);

                    VRRig pointed = hit.collider.GetComponentInParent<VRRig>();
                    if (pointed != null && pointed != ownerRig && pointed != References.LocalRig)
                    {
                        BotHead.LookAt(pointed.transform.position);
                        StepForward(1f / 1.5f);
                    }
                }
            }

            // Owner holds a fist against the bot to be carried to their hand.
            if (ownerRig.rightIndex.calcT > 0.2f && ownerRig.rightMiddle.calcT > 0.2f && Vector3.Distance(BotHead.position, ownerRig.rightHand.rigTarget.position) < 0.5f)
            {
                References.Rigidbody.linearVelocity = Vector3.zero;
                References.Player.RightHand.controllerTransform.position += Vector3.up * 0.35f;
                References.Player.LeftHand.controllerTransform.position += Vector3.up * 0.35f;
                if (BotInVR)
                    References.Player.transform.position += ownerRig.rightHand.rigTarget.position - BotHead.position;
                else
                    BotHead.position = ownerRig.rightHand.rigTarget.position;
            }
        }
        #endregion

        #region Self Bot
        private static void StartRandomWalk()
        {
            randomWalk = true;
            randomWalkLength = UnityEngine.Random.Range(0.05f, 4f);
        }

        // Returns true while a random walk is active, stopping it once its time is up.
        private static bool TickRandomWalk()
        {
            if (!randomWalk)
            {
                walkStart = Time.time;
                return false;
            }

            if (Time.time > walkStart + randomWalkLength)
            {
                randomWalk = false;
                return false;
            }

            return true;
        }

        private static void ScrambleHead()
        {
            botScrambled = Time.frameCount;
            References.LocalRig.head.rigTarget.forward = RandomVector3(360f);
        }

        public static void SelfBot()
        {
            if (!iiMenu.Core.Networking.InRoom)
            {
                PauseVRBot();
                metPlayers.Clear();
                if (!LockOwner)
                    ownerId = "";

                return;
            }

            if (!BotTick())
                return;

            UpdateOwner();
            VRRig ownerRig = GetOwnerRig();
            VRRig closestRig = References.LocalRig.GetClosest();

            switch (botMode)
            {
                case SelfBotMode.Default:
                    DefaultBot(closestRig);
                    break;
                case SelfBotMode.Ghost:
                    GhostBot(closestRig);
                    break;
                case SelfBotMode.Modder:
                    ModderBot();
                    break;
            }

            if (ownerRig != null)
                FollowOwner(ownerRig);
        }

        private static void DefaultBot(VRRig closestRig)
        {
            if (closestRig != null && closestRig.Distance(References.LocalRig.transform.position) <= 3f)
            {
                if (!metPlayers.Contains(closestRig))
                {
                    BotHead.LookAt(closestRig.transform.position);
                    metPlayers.Add(closestRig);
                }
                else if (UnityEngine.Random.Range(0, 800) == 600)
                    BotHead.LookAt(closestRig.transform.position);

                GreetGestures(closestRig, true);
            }

            if (UnityEngine.Random.Range(0, 900) == 300)
                StartRandomWalk();

            if (UnityEngine.Random.Range(0, 1000) == 300)
                BotAddVelocity(Vector3.up * 0.3f);

            if (!TickRandomWalk())
                return;

            if (UnityEngine.Random.Range(0, 160) == 0)
                BotHead.forward += RandomVector3(80f);

            StepForward(0.5f);
        }

        private static void GhostBot(VRRig closestRig)
        {
            if (closestRig != null && closestRig.Distance(References.BodyCollider.transform.position) < 30f)
            {
                BotHead.LookAt(closestRig.transform.position);
                StepForward();
                randomWalk = false;

                if (closestRig.Distance(References.BodyCollider.transform.position) < 10f)
                {
                    StepForward(0.09f);
                    ScrambleHead();
                }

                return;
            }

            WanderRandomly();
        }

        private static void WanderRandomly()
        {
            if (UnityEngine.Random.Range(0, 500) == 300)
                StartRandomWalk();

            if (!TickRandomWalk())
                return;

            if (UnityEngine.Random.Range(0, 200) == 30)
                BotHead.forward += RandomVector3(80f);

            if (UnityEngine.Random.Range(0, 50) == 30)
                ScrambleHead();

            StepForward(1f / 2.3f);
        }

        private static void ModderBot()
        {
            WanderRandomly();

            if (UnityEngine.Random.Range(0, 1000) == 500)
            {
                fakeMod = new[] { "water", "balloonorbit", "projectile" }[UnityEngine.Random.Range(0, 3)];
                References.LocalRig.PlayHandTapLocal(67, true, 0.3f);
            }

            if (UnityEngine.Random.Range(0, 400) == 300)
            {
                fakeMod = "";
                References.LocalRig.PlayHandTapLocal(67, true, 0.3f);
            }

            switch (fakeMod)
            {
                case "water":
                    Fun.WaterSplash(BotHead.position + RandomVector3(0.6f), UnityEngine.Random.rotation, 2f, general: RpcTarget.Others);
                    break;
                case "balloonorbit":
                    Balloons.OrbitBalloons();
                    break;
            }

            rightGripHeld = fakeMod == "projectile";
            if (rightGripHeld)
                References.Player.RightHand.controllerTransform.position = BotHead.position + References.BodyCollider.transform.forward * 0.5f + References.BodyCollider.transform.right * 0.1f;
        }
        #endregion

        #region Infection Chase Bot
        private static void TagChaseBot(params GameModeType[] modes)
        {
            if (!InMode(modes))
            {
                PauseVRBot();
                return;
            }

            if (!BotTick())
                return;

            if (References.LocalRig.IsTagged())
                ChaseTarget(References.LocalRig.GetClosestUntagged());
            else
                Evade(rig => rig.IsTagged());
        }

        public static void InfectionChaseBot() =>
            TagChaseBot(GameModeType.Infection, GameModeType.InfectionCompetitive, GameModeType.SuperInfect);

        public static void FreezeTagChaseBot() =>
            TagChaseBot(GameModeType.FreezeTag);

        public static void GhostChaseBot() =>
            TagChaseBot(GameModeType.Ghost, GameModeType.Ambush);

        public static void GuardianPlayBot()
        {
            if (!InMode(GameModeType.Guardian))
            {
                PauseVRBot();
                return;
            }

            if (!BotTick())
                return;

            NetPlayer me = iiMenu.Core.Networking.LocalPlayer;
            if (me != null && GameModes.IsGuardian(me))
                ChaseTarget(ClosestRig(rig => !IsGuardianRig(rig)));
            else
                Evade(IsGuardianRig);
        }

        public static void HuntChaseBot()
        {
            if (!InMode(GameModeType.HuntDown))
            {
                PauseVRBot();
                return;
            }

            if (!BotTick())
                return;

            NetPlayer target = ManagerRegistry.GorillaHuntManager.GetTargetOf(iiMenu.Core.Networking.LocalPlayer);
            ChaseTarget(target == null ? null : GetVRRigFromPlayer(target));
        }

        public static void PaintbrawlKillBot()
        {
            if (!InMode(GameModeType.Paintbrawl))
            {
                PauseVRBot();
                return;
            }

            if (!BotTick())
                return;

            VRRig target = References.LocalRig.GetClosestUntagged();
            ChaseTarget(target);

            NetPlayer player = target?.GetPlayer();
            if (player != null && target.Distance(BotHead.position) < 12f)
                GameModes.KillPaintbrawlPlayer(player);
        }

        private static void ChaseTarget(VRRig target)
        {
            if (target == null || target.Distance(References.Player.transform.position) >= 60f)
            {
                Wander(0.5f);
                return;
            }

            if (target.Distance(BotHead.position) < 1f)
                References.Player.RightHand.controllerTransform.position = target.transform.position;

            Vector3 direction = GetBestDirection(target.transform.position);
            BotHead.forward = direction;
            BotPush(direction * BotChaseSpeed);
        }

        private static void Evade(Func<VRRig, bool> isThreat)
        {
            VRRig closestRig = References.LocalRig.GetClosest();
            if (closestRig == null)
                return;

            Vector3 playerPosition = References.Player.transform.position;
            float distance = closestRig.Distance(playerPosition);
            bool closestTagged = isThreat(closestRig);

            if (distance < 18f && closestTagged)
            {
                BotHead.forward = -(closestRig.transform.position - playerPosition).normalized;

                Physics.Raycast(BotHead.position + BotHead.forward * 0.24f, BotHead.forward, out RaycastHit hit);
                if (hit.distance < 2f)
                {
                    BotHead.Rotate(0f, 120f, 0f);
                    BotAddVelocity(BotHead.up * BotChaseSpeed * 2.2f);
                }

                if (distance < 4f)
                {
                    References.Player.transform.position += BotHead.forward * 0.04f;

                    if (!jumpOnCooldown)
                    {
                        if (UnityEngine.Random.value > 0.5f)
                            BotAddVelocity(BotHead.up * BotChaseSpeed * 1.6f);
                        else
                        {
                            (BotInVR ? BotHead : References.Player.transform).LookAt(closestRig.transform.position);
                            BotAddVelocity(BotHead.right * BotChaseSpeed * 3f);
                        }

                        jumpOnCooldown = true;
                    }
                }
                else
                    jumpOnCooldown = false;
            }

            if (distance < 3.8f && !closestTagged)
            {
                BotHead.LookAt(closestRig.transform.position);

                if (FistBumpGesture(closestRig))
                {
                    SetRightHandHeld(true);
                    PutHandInFront();
                }
                else
                {
                    SetRightHandHeld(false);
                    if (HighFive(closestRig))
                    {
                        PutHandInFront();
                        References.Player.RightHand.controllerTransform.Rotate(-90f, 0f, 0f);
                    }
                }

                return;
            }

            if (UnityEngine.Random.Range(0, 300) == 100)
                BotHead.forward += RandomVector3(90f);

            StepForward();
        }
        #endregion

        #region Pathfinding
        public static void PathfindToClosest()
        {
            if (!iiMenu.Core.Networking.InRoom)
                return;

            UpdateStuck();

            VRRig closestRig = References.LocalRig.GetClosest();
            if (closestRig == null)
                return;

            if (closestRig.Distance(BotHead.position) > 1f)
            {
                arrived = false;

                Vector3 direction = GetBestDirection(closestRig.transform.position);
                BotHead.forward = direction;
                BotAddVelocity(direction * BotMoveSpeed * Time.deltaTime);
            }
            else if (!arrived)
            {
                arrived = true;
                References.LocalRig.PlayHandTapLocal(67, true, 0.3f);
            }
        }
        #endregion

        public static class FortniteEmotes
        {
            public const string Category = "Fortnite Emotes";

            public const string SelectCategory = "Select Emote";
            private const string SearchCategory = "Emote Search";
            private const string PlayingModule = "Emote Playing";

            private static string EmoteModuleName(EmoteLibrary.Emote emote) => "Emote " + emote.id;

            private static float emoteVolume = 0.25f;
            private static float emoteSpeed = 1f;

            public static bool Traversal;
            private static bool sessionTraversal;
            private static bool fullRotation, matchElbows;

            public static bool IsPlaying => kyle != null;

            /// <summary>The emote plays in place while you watch it from the front.</summary>
            public static bool Detached => kyle != null && !sessionTraversal;

            public static Animator Body => kyle == null ? null : kyle.transform.Find("KyleRobot")?.GetComponent<Animator>();

            public static void SetVolume(int value) => ApplyEmoteVolume(value);

            public static void SetSpeed(int value) => ApplyEmoteSpeed(value);

            private static void ApplyEmoteSpeed(int value)
            {
                emoteSpeed = Mathf.Clamp(value, 3, 30) / 10f;

                if (audioHost != null)
                    audioHost.GetComponent<AudioSource>().pitch = emoteSpeed;
                if (voiceClip != null)
                    voiceClip.Speed = emoteSpeed;
            }

            public static void PlayRemote(string id)
            {
                Traversal = true;
                Find(id, emote =>
                {
                    if (current != emote)
                        PlayMyself(emote);
                });
            }

            private static EmoteLibrary.Emote[] shown = Array.Empty<EmoteLibrary.Emote>();
            private static string[] names = Array.Empty<string>();
            private static readonly List<Module> pickers = new List<Module>();
            private static Module versionPicker, selector;
            private static bool listed;

            /// <summary>Reads the emotes that were downloaded before, the first time something needs them.</summary>
            public static void ReadList()
            {
                if (listed)
                    return;

                listed = true;
                EmoteLibrary.ReadDisk();
                if (EmoteLibrary.Versions.Length > 0)
                    versionPicker.onValueChanged();
                if (EmoteLibrary.Version != null)
                    EmoteLibrary.ReadDisk();

                ListEmotes();
            }

            /// <summary>Runs the action once the emotes are there, and downloads the list when it was never downloaded.</summary>
            public static void Need(Action action)
            {
                ReadList();
                if (EmoteLibrary.Emotes.Length > 0 && EmoteLibrary.Rig != null)
                    action();
                else
                    EmoteLibrary.Refresh(ready =>
                    {
                        ListEmotes();
                        if (ready)
                            action();
                        else
                            Notifications.SendFormat("red", "FORTNITE EMOTES", "The emotes could not be downloaded. Try again later.");
                    });
            }

            /// <summary>Emote modules only exist once the list is read, so a favorite or a bind of one reads it.</summary>
            public static void ReadListFor(string module)
            {
                if (!listed && module.StartsWith("Emote EID_", StringComparison.Ordinal))
                    ReadList();
            }

            /// <summary>A button that goes through the emotes for the bots.</summary>
            public static Module Picker(string name, Action<string> choose, string toolTip)
            {
                Module picker = Frontend.Classes.ButtonHelper.Create(name, () => names, "Selected Emote", index => choose(index == 0 ? null : shown[index - 1].id), toolTip, true);
                Action<bool> cycle = picker.cycleValue;
                picker.cycleValue = positive => Need(() => cycle(positive));
                pickers.Add(picker);
                return picker;
            }

            /// <summary>The emote picked in Select Emote. Bots play it too, unless they have their own.</summary>
            public static string SelectedId => Array.Find(EmoteLibrary.Emotes, emote => emote.name == (string)selector.value)?.id;

            private static void Select(EmoteLibrary.Emote emote)
            {
                selector.value = emote.name;
                selector.onValueChanged();
                Backend.Preferences.SaveButton(selector);

                if (Manager.CurrentCategoryName == SelectCategory || Manager.CurrentCategoryName == SearchCategory)
                    Manager.CurrentCategoryName = Category;
            }

            private static void PlaySelected() => Need(() => Find(SelectedId, PlayMyself));

            private static void Find(string id, Action<EmoteLibrary.Emote> found)
            {
                ReadList();
                EmoteLibrary.Emote emote = EmoteLibrary.Find(id);
                if (emote != null && EmoteLibrary.Rig != null)
                {
                    found(emote);
                    return;
                }

                EmoteLibrary.Refresh(_ =>
                {
                    ListEmotes();
                    emote = EmoteLibrary.Find(id);
                    if (emote != null && EmoteLibrary.Rig != null)
                        found(emote);
                    else
                        Notifications.SendFormat("red", "EMOTES", "Pick an emote in Select Emote first.");
                });
            }

            private static void ApplyEmoteVolume(int value)
            {
                emoteVolume = Mathf.Clamp(value, 0, 20) / 20f;
                if (audioHost != null)
                    audioHost.GetComponent<AudioSource>().volume = emoteVolume;
                if (voiceClip != null)
                    voiceClip.Volume = emoteVolume;
            }

            public static Module[] BuildModules()
            {
                Manager.OnCategoryChanged += () =>
                {
                    if (Manager.CurrentCategoryName == Category || Manager.CurrentCategoryName == SelectCategory || Manager.CurrentCategoryName == "Internal Photon Bots" || Manager.CurrentCategoryName == "External Photon Bots")
                        Open();
                };

                versionPicker = Frontend.Classes.ButtonHelper.Create("Emote Version", () => EmoteLibrary.Versions.Length == 0 ? EmoteLibrary.Versions : EmoteLibrary.Versions.Prepend("Newest").ToArray(), "Newest", ChangeVersion, "Which version of Fortnite the emotes come from.");
                selector = new Module { name = "Select Emote", method = () => Manager.CurrentCategoryName = SelectCategory, isTogglable = false, isSetting = true, value = "Dance Moves", toolTip = "Opens every emote to pick one from." };
                selector.onValueChanged = () => selector.displayName = $"Select Emote {Strings.Bracket("green", (string)selector.value)}";
                selector.onValueChanged();

                return new[]
                {
                    new Module { name = "Exit Fortnite Emotes", method = () => Manager.CurrentCategoryName = "Rig Mods", isTogglable = false, toolTip = "Returns you back to the rig mods." },
                    selector,
                    new Module { name = "Play Emote", method = PlaySelected, isTogglable = false, toolTip = "Plays the selected emote." },
                    new Module { name = "Stop Emote", method = StopCurrent, isTogglable = false, toolTip = "Stops the current emote." },
                    versionPicker,
                    Frontend.Classes.ButtonHelper.CreateNumeric("Emote Volume", 0, 20, 5, ApplyEmoteVolume,
                        value => $"{value * 5}%", "Adjusts emote playback and broadcast volume in 5% steps. Applies immediately."),
                    Frontend.Classes.ButtonHelper.CreateNumeric("Emote Speed", 3, 30, 10, ApplyEmoteSpeed,
                        value => $"{value * 10}%", "Speeds up or slows down the emote animation and its audio in 10% steps. Applies immediately."),
                    new Module { name = "Traversal Emotes", enableMethod = () => Traversal = true, disableMethod = () => Traversal = false, toolTip = "The emote rig follows you around instead of you leaving your body for the third person view." },
                    new Module { name = "Full Body Rotation", enableMethod = () => fullRotation = true, disableMethod = () => fullRotation = false, toolTip = "Matches the emote's pitch and roll too instead of only turning your body left and right." },
                    new Module { name = "Match Elbow Rotation", enableMethod = () => matchElbows = true, disableMethod = () => { matchElbows = false; if (IsPlaying) Rig.ResetElbows(); }, toolTip = "Your elbows bend the way they do in the emote. Others only see it if you have VIM with body tracking turned on in the game." },
                    new Module { name = PlayingModule, method = Run, disableMethod = End, excludeFromSave = true, toolTip = "On while you are emoting. Turn it off to stop." }
                };
            }

            public static Module[] SelectModules() => selectButtons;

            private static readonly Module[] selectButtons =
            {
                new Module { name = "Exit Select Emote", method = () => Manager.CurrentCategoryName = Category, isTogglable = false, toolTip = "Returns you back to the emote controls." },
                new Module { name = "Search Emote", method = Search, isTogglable = false, toolTip = "Finds an emote by its name." }
            };

            private static Module EmoteModule(EmoteLibrary.Emote emote) => new Module
            {
                name = EmoteModuleName(emote),
                displayName = emote.name,
                method = () => Select(emote),
                isTogglable = false,
                toolTip = $"Selects the {emote.name} emote."
            };

            private static void ListEmotes()
            {
                Manager.modules[SelectCategory] = selectButtons.Concat(EmoteLibrary.Emotes.Select(EmoteModule)).ToArray();
                shown = EmoteLibrary.Emotes;
                names = shown.Length == 0 ? Array.Empty<string>() : shown.Select(emote => emote.name).Prepend("Selected Emote").ToArray();
                versionPicker.onValueChanged();
                foreach (Module picker in pickers)
                    picker.onValueChanged();
            }

            private static void ChangeVersion(int index)
            {
                string version = index <= 0 || index > EmoteLibrary.Versions.Length ? null : EmoteLibrary.Versions[index - 1];
                if (EmoteLibrary.Version == version)
                    return;

                EmoteLibrary.Version = version;
                EmoteLibrary.Refresh(_ =>
                {
                    ListEmotes();
                    Frontend.Core.ReloadMenu();
                });
            }

            private static void Search() => Prompt("Search for an emote.", true, ("Search", () =>
            {
                string[] words = keyboardInput.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                List<Module> results = new List<Module>
                {
                    new Module { name = "Exit Emote Search", method = () => Manager.CurrentCategoryName = SelectCategory, isTogglable = false, toolTip = "Returns you back to all of the emotes." },
                    new Module { name = "Search Emote Again", method = Search, isTogglable = false, toolTip = "Finds another emote by its name." }
                };
                results.AddRange(Manager.modules[SelectCategory].Skip(selectButtons.Length).Where(module => words.All(word => module.displayName.Contains(word, StringComparison.OrdinalIgnoreCase))));

                Manager.modules[SearchCategory] = results.ToArray();
                Manager.CurrentCategoryName = SearchCategory;
                Frontend.Core.ReloadMenu();
            }), ("Cancel", null));

            private static bool refreshed;

            private static void Open()
            {
                ReadList();
                if (refreshed)
                    return;

                refreshed = true;
                EmoteLibrary.Refresh(ready =>
                {
                    refreshed = ready;
                    if (!ready)
                    {
                        Notifications.SendFormat("red", "FORTNITE EMOTES", "The emotes could not be downloaded. Try again later.");
                        return;
                    }

                    ListEmotes();
                    Frontend.Core.ReloadMenu();
                });
            }

            private static EmoteLibrary.Emote wanted;

            public static void PlayMyself(EmoteLibrary.Emote emote)
            {
                if (GTPlayer.Instance == null || References.LocalRig == null || EmoteLibrary.Rig == null)
                    return;

                wanted = emote;
                EmoteLibrary.Get(emote, (motion, sound) =>
                {
                    if (wanted != emote)
                        return;

                    wanted = null;
                    if (motion == null)
                    {
                        Notifications.SendFormat("red", "EMOTES", $"{emote.name} could not be downloaded.");
                        return;
                    }

                    StartEmote(emote, motion, sound);
                    if (!Manager.GetIndex(PlayingModule).enabled)
                        Manager.Toggle(PlayingModule);
                });
            }

            private static GameObject audioHost;
            private static AudioSource AudioOut
            {
                get
                {
                    if (audioHost == null)
                    {
                        audioHost = new GameObject("iiMenu_EmoteAudio");
                        audioHost.AddComponent<AudioSource>().spatialBlend = 0f;
                    }
                    return audioHost.GetComponent<AudioSource>();
                }
            }

            private static void PlayUI(AudioClip clip, float volume)
            {
                if (clip == null) return;
                AudioSource source = AudioOut;
                source.volume = volume;
                source.PlayOneShot(clip);
            }

            private static GameObject kyle;
            private static EmoteLibrary.Emote current;
            private static EmoteMotion currentMotion;
            private static Transform[] currentBones;
            private static float playhead, soundLength;
            private static AudioClip loopingSound;
            private static Vector3 archivePosition;

            private static readonly List<GameObject> portedCosmetics = new List<GameObject>();
            private static readonly List<GameObject> mirrorOnlyParts = new List<GameObject>();
            private static readonly List<Renderer> hiddenRenderers = new List<Renderer>();

            private static void DisableCosmetics()
            {
                try
                {
                    References.LocalRig.transform.Find("rig/head/gorillaface").gameObject.layer = LayerMask.NameToLayer("Default");
                    foreach (GameObject cosmetic in References.LocalRig.cosmetics)
                    {
                        if (!cosmetic.activeSelf || cosmetic.transform.parent != References.LocalRig.mainCamera.transform.Find("HeadCosmetics"))
                            continue;

                        portedCosmetics.Add(cosmetic);
                        cosmetic.transform.SetParent(References.LocalRig.headMesh.transform, false);
                        cosmetic.transform.localPosition += new Vector3(0f, 0.1333f, 0.1f);
                        Ragdoll.ShowHiddenRenderers(cosmetic, hiddenRenderers);
                    }

                    Ragdoll.ShowMirrorParts(mirrorOnlyParts);
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }

            private static void EnableCosmetics()
            {
                try
                {
                    References.LocalRig.transform.Find("rig/head/gorillaface").gameObject.layer = LayerMask.NameToLayer("MirrorOnly");
                    foreach (GameObject cosmetic in portedCosmetics)
                    {
                        if (cosmetic == null) continue;
                        cosmetic.transform.SetParent(References.LocalRig.mainCamera.transform.Find("HeadCosmetics"), false);
                        cosmetic.transform.localPosition -= new Vector3(0f, 0.1333f, 0.1f);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }

                Ragdoll.HideMirrorParts(mirrorOnlyParts);
                Ragdoll.HideRenderers(hiddenRenderers);
                portedCosmetics.Clear();
            }

            private static void CurlFingers()
            {
                VRRig rig = References.LocalRig;
                float Curl(int finger) => currentMotion.Curl(finger, playhead);

                rig.leftThumb.calcT = Curl(0);
                rig.leftIndex.calcT = Curl(1);
                rig.leftMiddle.calcT = Curl(2);
                rig.rightThumb.calcT = Curl(3);
                rig.rightIndex.calcT = Curl(4);
                rig.rightMiddle.calcT = Curl(5);

                rig.leftThumb.LerpFinger(1f, false);
                rig.leftIndex.LerpFinger(1f, false);
                rig.leftMiddle.LerpFinger(1f, false);
                rig.rightThumb.LerpFinger(1f, false);
                rig.rightIndex.LerpFinger(1f, false);
                rig.rightMiddle.LerpFinger(1f, false);
            }

            private static Voices.Clip Say(EmoteLibrary.Emote emote, AudioClip sound, float volume, float speed)
            {
                Voices.Clip voice = sound == null ? null : Voices.Get().AudioClip(sound);
                if (voice == null)
                    return null;

                voice.LoopStart = emote.soundLoop ?? 0f;
                voice.Looping = emote.soundLoop != null;
                voice.Volume = volume;
                voice.Speed = speed;
                return voice;
            }

            /// <summary>An emote that plays out of sight, for photon bots to copy the moves and the sound of.</summary>
            public sealed class BotEmote
            {
                private readonly GameObject rig;
                private readonly Transform spine;
                private readonly Voices.Clip voice;
                private readonly EmoteMotion motion;
                private readonly Transform[] bones;
                private readonly float started, length;
                private readonly float pivotHeight;

                public bool Finished => !motion.Loops && Time.time - started > length;

                private BotEmote(EmoteLibrary.Emote emote, EmoteMotion motion, AudioClip sound, float volume)
                {
                    this.motion = motion;
                    rig = EmoteMotion.SpawnRig(EmoteLibrary.Rig);
                    bones = EmoteMotion.Bones(rig.transform);
                    spine = rig.transform.Find("KyleRobot/ROOT/Hips/Spine1/Spine2");
                    pivotHeight = References.LocalRig.transform.InverseTransformPoint(References.LocalRig.transform.Find("rig/body_pivot").position).y;

                    Object.DontDestroyOnLoad(rig);
                    rig.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

                    voice = Say(emote, sound, volume, 1f);
                    if (voice != null)
                        voice.BotsOnly = true;

                    started = Time.time;
                    length = Mathf.Max(motion.Length, sound == null ? 0f : sound.length);
                }

                public static void Start(string id, float volume, Action<BotEmote> started)
                {
                    if (References.LocalRig == null)
                        return;

                    Find(id, emote => EmoteLibrary.Get(emote, (motion, sound) =>
                    {
                        if (motion == null)
                            Notifications.SendFormat("red", "EMOTES", $"{emote.name} could not be downloaded.");
                        else
                            started(new BotEmote(emote, motion, sound, volume));
                    }));
                }

                public void SetVolume(float volume)
                {
                    if (voice != null)
                        voice.Volume = volume;
                }

                /// <summary>The pose for a bot that faces forward. The position is how far its rig is from where it stands normally.</summary>
                public HumanBody.Rig Pose()
                {
                    motion.Apply(bones, Time.time - started);

                    Quaternion rotation = fullRotation ? spine.rotation * Quaternion.Euler(0f, 0f, 90f) : Quaternion.Euler(0f, spine.eulerAngles.y, 0f);
                    Vector3 position = spine.position - spine.right / 2.5f;
                    Quaternion toRig = Quaternion.Inverse(rotation);

                    HumanBody.Arm Arm(string path, Quaternion offset)
                    {
                        Transform hand = spine.Find(path);
                        return new HumanBody.Arm { position = toRig * (hand.position - position), rotation = toRig * hand.rotation * offset };
                    }

                    return new HumanBody.Rig
                    {
                        position = position + Vector3.up * (pivotHeight - 1.15f),
                        rotation = rotation,
                        head = toRig * spine.Find("Neck/Head").rotation * Quaternion.Euler(0f, 0f, 90f),
                        left = Arm("LeftShoulder/LeftUpperArm/LeftArm/LeftHand", Quaternion.Euler(0f, 0f, 75f)),
                        right = Arm("RightShoulder/RightUpperArm/RightArm/RightHand", Quaternion.Euler(180f, 0f, -75f))
                    };
                }

                public void Stop()
                {
                    if (voice != null)
                        Voices.Get().StopAudioClip(voice);

                    Object.Destroy(rig);
                }
            }

            private static void StartEmote(EmoteLibrary.Emote emote, EmoteMotion motion, AudioClip sound)
            {
                VRRig rig = References.LocalRig;
                bool alreadyEmoting = kyle != null;

                if (alreadyEmoting)
                    Object.Destroy(kyle);

                GameObject spawned = EmoteMotion.SpawnRig(EmoteLibrary.Rig);
                rig.enabled = false;

                if (!alreadyEmoting)
                {
                    DisableCosmetics();
                    sessionTraversal = Traversal;

                    if (!sessionTraversal)
                    {
                        archivePosition = GorillaTagger.Instance.transform.position;
                        GTPlayer.Instance.GetControllerTransform(false).parent.rotation *= Quaternion.Euler(0f, 180f, 0f);
                    }
                }

                kyle = spawned;
                kyle.transform.position = rig.transform.Find("rig/body_pivot").position - new Vector3(0f, 1.15f, 0f);
                kyle.transform.rotation = Quaternion.Euler(0f, rig.transform.Find("rig/body_pivot").eulerAngles.y, 0f);

                if (HumanRig.HeldUp)
                    kyle.transform.position = HumanRig.Feet;

                current = emote;
                currentMotion = motion;
                currentBones = EmoteMotion.Bones(kyle.transform);
                playhead = 0f;
                soundLength = sound == null ? 0f : sound.length;

                AudioSource source = AudioOut;
                source.Stop();
                source.volume = emoteVolume;
                source.pitch = emoteSpeed;
                Object.Destroy(loopingSound);
                loopingSound = sound != null && emote.soundLoop != null ? EmoteLibrary.Endless(sound, emote.soundLoop.Value) : null;
                source.loop = loopingSound != null;
                source.clip = loopingSound != null ? loopingSound : sound;
                if (sound != null)
                    source.Play();

                LoadServerSound("Audio/Mods/Movement/EmoteStart.ogg", clip =>
                {
                    if (clip != null)
                        source.PlayOneShot(clip);
                });

                StopVoice();
                voiceClip = Manager.GetIndex("Disable Networked Emote Sounds").enabled ? null : Say(emote, sound, emoteVolume, emoteSpeed);
                if (voiceClip != null)
                    voiceClip.PlaysLocally = true;
            }

            private static Voices.Clip voiceClip;

            private static void StopVoice()
            {
                if (voiceClip == null)
                    return;

                Voices.Get().StopAudioClip(voiceClip);
                voiceClip = null;
            }

            private static UnityEngine.Playables.PlayableGraph customGraph;
            private static UnityEngine.Animations.AnimationClipPlayable customPlayable;
            private static AnimationClip customClip;

            private static Animator SpawnRig()
            {
                if (GTPlayer.Instance == null || References.LocalRig == null)
                    return null;

                ReadList();
                if (EmoteLibrary.Rig == null)
                {
                    EmoteLibrary.Refresh(_ => ListEmotes());
                    Notifications.SendFormat("red", "ANIMATIONS", "The rig that animations play on is downloading. Try again in a moment.");
                    return null;
                }

                StopCurrent();
                StopEmote();

                GameObject spawned = EmoteMotion.SpawnRig(EmoteLibrary.Rig);
                Animator animator = spawned.transform.Find("KyleRobot").GetComponent<Animator>();

                VRRig rig = References.LocalRig;
                rig.enabled = false;
                DisableCosmetics();
                sessionTraversal = true;

                kyle = spawned;
                kyle.transform.position = rig.transform.Find("rig/body_pivot").position - new Vector3(0f, 1.15f, 0f);
                kyle.transform.rotation = Quaternion.Euler(0f, rig.transform.Find("rig/body_pivot").eulerAngles.y, 0f);
                return animator;
            }

            public static Animator StartPose() => SpawnRig();

            public static void FollowPose()
            {
                if (kyle != null)
                    FollowEmote();
            }

            public static bool StartCustom(AnimationClip clip, bool loop, float speed)
            {
                if (clip == null)
                    return false;

                Animator animator = SpawnRig();
                if (animator == null)
                    return false;

                animator.enabled = true;
                customGraph = UnityEngine.Playables.PlayableGraph.Create("iiMenu_Animation");
                customGraph.SetTimeUpdateMode(UnityEngine.Playables.DirectorUpdateMode.GameTime);
                UnityEngine.Animations.AnimationPlayableOutput output = UnityEngine.Animations.AnimationPlayableOutput.Create(customGraph, "Animation", animator);
                customPlayable = UnityEngine.Animations.AnimationClipPlayable.Create(customGraph, clip);
                customPlayable.SetSpeed(speed);
                output.SetSourcePlayable(customPlayable);
                customGraph.Play();

                customClip = clip;
                return true;
            }

            public static void SetCustomSpeed(float speed)
            {
                if (customGraph.IsValid() && customPlayable.IsValid())
                    customPlayable.SetSpeed(speed);
            }

            public static bool FollowCustom(bool loop)
            {
                if (kyle == null || customClip == null || !customPlayable.IsValid())
                    return false;

                if (customPlayable.GetTime() >= customClip.length)
                {
                    if (!loop)
                        return false;

                    customPlayable.SetTime(0.0);
                }

                FollowEmote();
                return true;
            }

            public static void StopCustom() => StopEmote();

            private static void StopEmote()
            {
                if (customGraph.IsValid())
                    customGraph.Destroy();

                customClip = null;

                if (kyle == null)
                    return;

                Object.Destroy(kyle);
                kyle = null;
                current = null;

                AudioOut.Stop();

                if (matchElbows)
                    Rig.ResetElbows();

                if (References.LocalRig != null)
                {
                    References.LocalRig.enabled = true;
                    EnableCosmetics();
                }

                StopVoice();

                if (sessionTraversal)
                    return;

                GorillaTagger.Instance.transform.position = archivePosition;
                GTPlayer.Instance.GetControllerTransform(false).parent.rotation *= Quaternion.Euler(0f, 180f, 0f);
            }

            private static Vector3 World2Player(Vector3 world) =>
                world - GorillaTagger.Instance.bodyCollider.transform.position + GorillaTagger.Instance.transform.position;

            private static void FollowEmote()
            {
                VRRig rig = References.LocalRig;
                rig.enabled = false;

                Transform spine = kyle.transform.Find("KyleRobot/ROOT/Hips/Spine1/Spine2");
                Transform leftHand = spine.Find("LeftShoulder/LeftUpperArm/LeftArm/LeftHand");
                Transform rightHand = spine.Find("RightShoulder/RightUpperArm/RightArm/RightHand");

                if (sessionTraversal)
                {
                    kyle.transform.position = GorillaTagger.Instance.bodyCollider.transform.position - new Vector3(0f, 1.15f, 0f);

                    // Poses and custom animations also come through here and keep the way they were placed.
                    if (current != null)
                        kyle.transform.rotation = Quaternion.Euler(0f, GorillaTagger.Instance.bodyCollider.transform.eulerAngles.y, 0f);

                    if (HumanRig.HeldUp)
                        kyle.transform.position = HumanRig.Feet;
                }
                else
                {
                    GorillaTagger.Instance.transform.position = World2Player(kyle.transform.position + kyle.transform.forward * 1.5f + new Vector3(0f, 1.15f, 0f)) + new Vector3(0f, 0.5f, 0f);
                    GorillaTagger.Instance.leftHandTransform.position = GorillaTagger.Instance.bodyCollider.transform.position;
                    GorillaTagger.Instance.rightHandTransform.position = GorillaTagger.Instance.bodyCollider.transform.position;
                    GorillaTagger.Instance.rigidbody.linearVelocity = Vector3.zero;
                }

                if (HumanRig.HeldUp)
                    return;

                rig.transform.position = spine.position - spine.right / 2.5f;
                rig.transform.rotation = fullRotation ? spine.rotation * Quaternion.Euler(0f, 0f, 90f) : Quaternion.Euler(0f, spine.rotation.eulerAngles.y, 0f);

                rig.leftHand.rigTarget.transform.position = leftHand.position;
                rig.rightHand.rigTarget.transform.position = rightHand.position;
                rig.leftHand.rigTarget.transform.rotation = leftHand.rotation * Quaternion.Euler(0, 0, 75);
                rig.rightHand.rigTarget.transform.rotation = rightHand.rotation * Quaternion.Euler(180, 0, -75);
                rig.head.rigTarget.transform.rotation = spine.Find("Neck/Head").rotation * Quaternion.Euler(0f, 0f, 90f);

                if (!matchElbows)
                    return;

                Vector3 Elbow(bool left, Transform hand) =>
                    HumanBody.Elbow(left, rig.transform.rotation, hand.parent.parent.position, hand.parent.position, hand.position);

                Rig.SetElbows(Elbow(true, leftHand), Elbow(false, rightHand));
            }

                        private static bool PcStopHeld => !XRSettings.isDeviceActive && UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.vKey.isPressed;

            public static void StopCurrent()
            {
                wanted = null;
                if (Manager.GetIndex(PlayingModule).enabled)
                    Manager.Toggle(PlayingModule);
            }

            private static void End()
            {
                if (current != null)
                    StopEmote();
            }

            private static void Run()
            {
                playhead += Time.deltaTime * emoteSpeed;
                if (current == null || kyle == null || Controllers.leftJoystickClick || PcStopHeld
                    || !currentMotion.Loops && playhead > Mathf.Max(currentMotion.Length, soundLength))
                {
                    Manager.Toggle(PlayingModule);
                    return;
                }

                currentMotion.Apply(currentBones, playhead);
                CurlFingers();
                FollowEmote();
            }
        }
    }

    public sealed class SlideControlHelper : MonoBehaviour
    {
        private static SlideControlHelper active;

        public static void Start()
        {
            if (active == null)
                active = References.Player.gameObject.AddComponent<SlideControlHelper>();
        }

        public static void Stop()
        {
            if (active == null) return;
            active.enabled = false;
            Destroy(active);
            active = null;
        }

        private void LateUpdate()
        {
            if (!rightGrab || References.Player == null || References.Rigidbody == null)
                return;

            Transform head = References.HeadCollider != null ? References.HeadCollider.transform : References.MainCamera?.transform;
            if (head == null)
                return;

            Vector3 look = head.forward;
            look.y = 0f;
            if (look.sqrMagnitude < 0.0001f)
                return;

            look.Normalize();

            Rigidbody rb = References.Rigidbody;
            bool handSlide = References.Player.anyHandIsSliding;
            Vector3 velocity = handSlide ? References.Player.slideVelocity : rb.linearVelocity;
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            Vector3 next = look * speed;
            next.y = velocity.y;

            if (handSlide)
                References.Player.slideVelocity = next;
            else
                rb.linearVelocity = next;
        }
    }
}
