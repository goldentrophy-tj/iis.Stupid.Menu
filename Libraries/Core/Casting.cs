/*
 * ii's Stupid Menu  Libraries/Core/Casting.cs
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

using iiMenu.Modules.Classes.Cameras;
using iiMenu.Modules.Classes.Scenery;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Controls;
using iiMenu.Modules;
using iiMenu.Modules.Classes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Valve.Newtonsoft.Json;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Libraries.Core
{
    /// <summary>Picks who the desktop camera is on and where it sits. The interface only reads and changes what is in here.</summary>
    public static class Casting
    {
        public enum View { FirstPerson, ThirdPerson, Selfie, FreeCam, Tripod, Drone, Path }
        public static readonly string[] ViewNames = { "First Person", "Third Person", "Selfie", "Free Cam", "Tripod", "Drone", "Path" };

        public const int MinFov = 30, MaxFov = 150;
        public const int MinNearClip = 1, MaxNearClip = 100;
        public const int MaxSmoothing = 30;
        private const float Countdown = 10f;

        public class Config
        {
            public View view = View.ThirdPerson;
            public int fov = 90;
            public int nearClip = 1;
            public int smoothing = 12;
            public bool rollLock = true;
            public bool snappySmoothing;
            public bool autoCast;
            public bool bodyLock;
            public float[] offset = { 0f, 0.3f, -2f };
            public bool leaderboard = true;
            public bool scoreboard;
            public bool miniMap;
            public bool closestLava = true;
            public bool nametags = true;
            public bool playerCard = true;
            public bool rigSmoothing;
            public float rigSmoothingAmount = 0.155f;
            public string[] teams = { "Team 1", "Team 2" };
            public int[] scores = { 0, 0 };
            public Dictionary<string, float[]> windows = new Dictionary<string, float[]>();
        }

        public static Config config;
        public static bool Active => config != null;

        public static Vector3 Position { get; private set; }
        public static Quaternion Rotation { get; private set; } = Quaternion.identity;
        public static float NearClip => config.nearClip * 0.01f;
        public static float Fov => config.view == View.Path && CameraPaths.Fov > 0f ? CameraPaths.Fov : config.fov;

        /// <summary>The camera held in VR, or null when it is put away.</summary>
        public static Transform Device;
        public static bool DeviceHeld;
        public static bool DeviceLocked;

        /// <summary>Everyone in the room in the order they joined, with you at 0. The number keys use the same order.</summary>
        public static readonly List<VRRig> Roster = new List<VRRig>();

        private static VRRig target;
        private static NetPlayer targetPlayer;

        private static bool placed;
        public static bool Placed => Active && placed;
        private static float pitch, yaw;
        private static float timerStart = -1f;
        private static bool smoothedRigs;

        public static float LastTime { get; private set; }
        public static bool TimerRunning => timerStart >= 0f;
        public static float Timer => TimerRunning ? Time.unscaledTime - timerStart - Countdown : -Countdown;

        /// <summary>Time of day to hold, or -1 to leave it alone.</summary>
        public static int HeldTime { get; private set; } = -1;

        private static string ConfigPath => $"{PluginInfo.BaseDirectory}/CastingMod.json";

        public static VRRig Target
        {
            get
            {
                // Rigs are pooled, so the same rig can belong to someone else later
                if (target == null || (target != References.LocalRig && (!Players.ActiveRigs.Contains(target) || target.GetPlayer() != targetPlayer)))
                    Target = References.LocalRig;
                return target;
            }
            set
            {
                target = value;
                targetPlayer = value == null ? null : value.GetPlayer();
            }
        }

        public static void Enable()
        {
            config = null;
            try
            {
                if (File.Exists(ConfigPath))
                    config = JsonConvert.DeserializeObject<Config>(File.ReadAllText(ConfigPath), new JsonSerializerSettings { ObjectCreationHandling = ObjectCreationHandling.Replace });
            }
            catch (Exception exc) { Logs.LogError($"Could not read casting config: {exc.Message}"); }

            config ??= new Config();
            if (config.offset?.Length != 3) config.offset = new Config().offset;
            if (config.teams?.Length != 2) config.teams = new Config().teams;
            if (config.scores?.Length != 2) config.scores = new Config().scores;
            config.windows ??= new Dictionary<string, float[]>();
            config.fov = Mathf.Clamp(config.fov, MinFov, MaxFov);
            config.nearClip = Mathf.Clamp(config.nearClip, MinNearClip, MaxNearClip);
            config.smoothing = Mathf.Clamp(config.smoothing, 0, MaxSmoothing);
            config.view = (View)Mathf.Clamp((int)config.view, 0, ViewNames.Length - 1);
            if (config.view == View.Path) config.view = View.ThirdPerson;
            if (config.autoCast)
            {
                // Older versions kept this in here instead of in the menu
                config.autoCast = false;
                if (!AutoDirector.enabled) Manager.Toggle("Auto Director");
            }
            CameraPaths.RefreshSaved();

            placed = false;
            timerStart = -1f;
            HeldTime = -1;
            RenderPipelineManager.beginCameraRendering += HideHead;
            RenderPipelineManager.endCameraRendering += ShowHead;
        }

        public static void Disable()
        {
            RenderPipelineManager.beginCameraRendering -= HideHead;
            RenderPipelineManager.endCameraRendering -= ShowHead;
            RestoreHead();
            StopLooking();
            DroneCamera.Land();
            CameraPaths.Stop();
            CameraPaths.RemoveMarkers();
            AutoDirector.Forget();
            blendStart = -BlendTime;
            cut = false;
            headParts = Array.Empty<Renderer>();
            headOwner = null;

            Save();
            if (smoothedRigs) RestoreRigSmoothing();
            ReleaseTime();

            config = null;
            target = null;
            Device = null;
            Model = Array.Empty<Renderer>();
            Roster.Clear();
        }

        public static void Save()
        {
            if (config == null) return;
            try { File.WriteAllText(ConfigPath, JsonConvert.SerializeObject(config, Formatting.Indented)); }
            catch (Exception exc) { Logs.LogError($"Could not save casting config: {exc.Message}"); }
        }

        public static void Update()
        {
            UpdateRoster();
            UpdateKeys();
            AutoDirector.Tick();
            UpdateRigSmoothing();
            UpdateHead();

            if (HeldTime >= 0)
                ManagerRegistry.BetterDayNightManager.SetTimeOfDay(HeldTime);

            Move();
            CameraPaths.UpdateMarkers();
        }

        /// <summary>Turns the casting mod on if it is off, and picks a view if one is given.</summary>
        public static bool Open(View? view = null)
        {
            if (!Active) Manager.Toggle("Casting Mod");
            if (!Active) return false;
            if (view != null) config.view = view.Value;
            return true;
        }

        #region Players

        private static readonly List<VRRig> listed = new List<VRRig>();

        private static bool RosterCurrent(List<VRRig> active)
        {
            if (Roster.Count == 0 || !ReferenceEquals(Roster[0], References.LocalRig) || active.Count != listed.Count)
                return false;

            for (int i = 0; i < active.Count; i++)
                if (!ReferenceEquals(active[i], listed[i]))
                    return false;

            return true;
        }

        private static void UpdateRoster()
        {
            List<VRRig> active = Players.ActiveRigs;
            if (RosterCurrent(active))
                return;

            listed.Clear();
            listed.AddRange(active);
            Roster.RemoveAll(rig => rig == null || rig == References.LocalRig || !active.Contains(rig));
            foreach (VRRig rig in active)
            {
                if (rig != References.LocalRig && !Roster.Contains(rig))
                    Roster.Add(rig);
            }
            Roster.Insert(0, References.LocalRig);
        }

        public static void Cycle(int step)
        {
            UpdateRoster();
            if (Roster.Count == 0) return;
            int index = Mathf.Max(0, Roster.IndexOf(Target));
            Target = Roster[(index + step + Roster.Count) % Roster.Count];
        }

        public static string NameOf(VRRig rig)
        {
            if (rig == null) return "Nobody";
            string name = rig == References.LocalRig ? Photon.Pun.PhotonNetwork.LocalPlayer?.NickName : rig.GetName();
            return string.IsNullOrEmpty(name) ? "Unknown" : Strings.NoRichtextTags(name);
        }

        public static Vector3 HeadOf(VRRig rig) =>
            rig == References.LocalRig ? References.HeadCollider.transform.position : rig.headMesh.transform.position;

        /// <summary>Distance to the closest tagged player, or infinity when nobody is tagged.</summary>
        public static float TaggedDistance(VRRig rig, List<VRRig> tagged)
        {
            float closest = float.PositiveInfinity;
            foreach (VRRig other in tagged)
            {
                if (other != rig)
                    closest = Mathf.Min(closest, Vector3.Distance(HeadOf(rig), HeadOf(other)));
            }
            return closest;
        }

        public static List<VRRig> TaggedRigs()
        {
            HashSet<NetPlayer> infected = new HashSet<NetPlayer>(Networking.GameModes.InfectedList());
            return Roster.Where(rig => infected.Contains(rig.GetPlayer())).ToList();
        }

        private static void UpdateRigSmoothing()
        {
            bool wanted = config.rigSmoothing && Manager.GetIndex("Disable Rig Lerping")?.enabled != true;
            if (!wanted)
            {
                if (smoothedRigs) RestoreRigSmoothing();
                return;
            }

            smoothedRigs = true;
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig.isLocal) continue;
                rig.lerpValueBody = config.rigSmoothingAmount;
                rig.lerpValueFingers = config.rigSmoothingAmount;
            }
        }

        private static void RestoreRigSmoothing()
        {
            smoothedRigs = false;
            Modules.Categories.Visual.ReSmoothRigs();
        }

        #endregion

        #region Controls

        /// <summary>True while a text box has the keyboard, so typing a name does not switch cameras.</summary>
        public static bool Typing
        {
            get
            {
                if (menu != null && (Frontend.Keyboard.isSearching || Frontend.Keyboard.inTextInput)) return true;
                GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                return selected != null && selected.TryGetComponent(out TMP_InputField input) && input.isFocused;
            }
        }

        /// <summary>True while the camera should not listen to the movement keys.</summary>
        public static bool KeysTaken => Typing || Manager.GetIndex("WASD Fly")?.enabled == true || Manager.GetIndex("Walk Simulator")?.enabled == true;

        private static readonly Key[] NumberKeys = { Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };

        private static void UpdateKeys()
        {
            if (Typing) return;

            if (UnityInput.GetKeyDown(Key.P))
                config.view = config.view == View.FirstPerson ? View.ThirdPerson : View.FirstPerson;

            if (UnityInput.GetKeyDown(Key.V))
                ToggleTimer();

            if (UnityInput.GetKeyDown(Key.K)) CameraPaths.Drop();
            if (UnityInput.GetKeyDown(Key.J)) CameraPaths.Replace();
            if (UnityInput.GetKeyDown(Key.L)) CameraPaths.Toggle();
            if (UnityInput.GetKeyDown(Key.Delete)) CameraPaths.Delete();
            if (UnityInput.GetKeyDown(Key.Comma)) CameraPaths.Select(-1);
            if (UnityInput.GetKeyDown(Key.Period)) CameraPaths.Select(1);
            if (UnityInput.GetKeyDown(Key.O)) CameraPhotos.Take();

            for (int i = 0; i < NumberKeys.Length && i < Roster.Count; i++)
            {
                if (UnityInput.GetKeyDown(NumberKeys[i]))
                    Target = Roster[i];
            }
        }

        public static void ToggleTimer()
        {
            if (TimerRunning)
            {
                LastTime = Mathf.Max(0f, Timer);
                timerStart = -1f;
            }
            else
                timerStart = Time.unscaledTime;
        }

        public static void HoldTime(int index) => HeldTime = index;

        public static void ReleaseTime()
        {
            if (HeldTime < 0) return;
            HeldTime = -1;
            if (ManagerRegistry.BetterDayNightManager != null)
                ManagerRegistry.BetterDayNightManager.currentSetting = TimeSettings.Normal;
        }

        #endregion

        #region Camera

        private const float BlendTime = 0.9f;
        private const float BlendReach = 14f;
        private static bool cut;
        private static float blendStart = -BlendTime;
        private static Vector3 blendPosition, steadyPosition;
        private static Quaternion blendRotation, steadyRotation;

        /// <summary>Switches to a player without flying across the map: a short blend when the new spot is close and in sight, a cut otherwise.</summary>
        public static void CutTo(VRRig rig)
        {
            Target = rig;
            cut = true;
        }

        private static void Move()
        {
            VRRig rig = Target;
            if (rig == null) return;

            if (config.view != View.FreeCam)
                StopLooking();
            if (config.view != View.Drone)
                DroneCamera.Land();

            Vector3 shownPosition = Position;
            Quaternion shownRotation = Rotation;
            if (placed)
            {
                Position = steadyPosition;
                Rotation = steadyRotation;
            }

            if (!placed)
            {
                placed = true;
                Position = TPC.transform.position;
                Rotation = TPC.transform.rotation;
                Vector3 angles = Rotation.eulerAngles;
                pitch = Mathf.DeltaAngle(0f, angles.x);
                yaw = angles.y;
            }

            bool local = rig == References.LocalRig;
            Transform head = local ? References.HeadCollider.transform : rig.headMesh.transform;
            float scale = local ? References.Player.scale : rig.scaleFactor;
            float ease = cut ? 1f : Ease();

            Vector3 position = Position;
            Quaternion rotation = Rotation;

            switch (config.view)
            {
                case View.FirstPerson:
                    // The view stays on the head and only the turning is smoothed, or the body would drift into the picture
                    position = local ? head.position : head.TransformPoint(new Vector3(0f, 0.25f, 0.25f));
                    rotation = Turn(head.rotation, ease);
                    break;

                case View.ThirdPerson:
                    Transform body = local ? References.BodyCollider.transform : rig.transform;
                    Quaternion facing = config.bodyLock ? body.rotation : head.rotation;
                    if (config.rollLock) facing = Level(facing);

                    Vector3 offset = new Vector3(config.offset[0], config.offset[1], config.offset[2]) * scale;
                    position = Vector3.Lerp(Position, head.position + facing * offset, ease);
                    Vector3 toHead = head.position - position;
                    rotation = Turn(toHead.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toHead) : facing, ease);
                    break;

                case View.Selfie:
                    if (Device != null)
                    {
                        position = Vector3.Lerp(Position, Device.position - Device.forward * (0.03f * Device.localScale.x), ease);
                        rotation = Turn(Device.rotation * Quaternion.Euler(0f, 180f, 0f), ease);
                    }
                    else
                    {
                        Transform own = References.HeadCollider.transform;
                        Vector3 ahead = Vector3.ProjectOnPlane(own.forward, Vector3.up).normalized;
                        position = Vector3.Lerp(Position, own.position + (ahead + Vector3.up * 0.15f) * References.Player.scale, ease);
                        rotation = Turn(Quaternion.LookRotation(own.position - position), ease);
                    }
                    break;

                case View.FreeCam:
                    if (DeviceLocked && DeviceHeld && Device != null)
                    {
                        position = Device.position + Device.forward * (0.03f * Device.localScale.x);
                        rotation = Device.rotation;
                        Vector3 angles = rotation.eulerAngles;
                        pitch = Mathf.DeltaAngle(0f, angles.x);
                        yaw = angles.y;
                    }
                    else
                        Fly(ref position, ref rotation, ease);
                    break;

                case View.Tripod:
                    // The held camera is the tripod while it is out
                    if (Device != null)
                        position = Device.position - Device.forward * (0.03f * Device.localScale.x);
                    Vector3 toPlayer = head.position - position;
                    if (toPlayer.sqrMagnitude > 0.01f)
                        rotation = Turn(Quaternion.LookRotation(toPlayer), ease);
                    break;

                case View.Drone:
                    DroneCamera.Fly(ref position, ref rotation);
                    break;

                case View.Path:
                    CameraPaths.Follow(ref position, ref rotation);
                    break;
            }

            if (config.rollLock && config.view != View.Drone && config.view != View.Path)
                rotation = Level(rotation);

            Position = steadyPosition = position;
            Rotation = steadyRotation = rotation;

            if (cut)
            {
                cut = false;
                bool near = Vector3.Distance(shownPosition, position) < BlendReach && !Physics.Linecast(shownPosition, position, References.Player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore);
                blendStart = near ? Time.unscaledTime : -BlendTime;
                blendPosition = shownPosition;
                blendRotation = shownRotation;
            }

            float blend = (Time.unscaledTime - blendStart) / BlendTime;
            if (blend >= 1f || config.view == View.Drone || config.view == View.Path || config.view == View.FreeCam) return;
            blend = Mathf.SmoothStep(0f, 1f, blend);
            Position = Vector3.Lerp(blendPosition, position, blend);
            Rotation = Quaternion.Slerp(blendRotation, rotation, blend);
        }

        private static Quaternion Level(Quaternion rotation)
        {
            Vector3 forward = rotation * Vector3.forward;
            return Mathf.Abs(forward.y) > 0.999f ? rotation : Quaternion.LookRotation(forward, Vector3.up);
        }

        // The same feel at any frame rate: 0 is instant and 30 takes about a second to catch up
        private static float Ease()
        {
            if (config.smoothing <= 0) return 1f;
            float speed = Mathf.Lerp(40f, 2f, Mathf.Sqrt(config.smoothing / (float)MaxSmoothing));
            return 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime);
        }

        private static Quaternion Turn(Quaternion goal, float ease)
        {
            // Snappy smoothing keeps small movements soft but catches up fast on a quick turn
            if (config.snappySmoothing)
                ease = Mathf.Lerp(ease, 1f, Mathf.InverseLerp(5f, 60f, Quaternion.Angle(Rotation, goal)) * 0.6f);

            return Quaternion.Slerp(Rotation, goal, ease);
        }

        private static Vector3 flyPosition;
        private static bool flying;
        private static int flyFrame;

        private static void StopLooking()
        {
            if (!flying) return;
            flying = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private static void Fly(ref Vector3 position, ref Quaternion rotation, float ease)
        {
            if (flyFrame != Time.frameCount - 1)
            {
                flyPosition = Position;
                Vector3 angles = Rotation.eulerAngles;
                pitch = Mathf.DeltaAngle(0f, angles.x);
                yaw = angles.y;
            }
            flyFrame = Time.frameCount;

            Mouse mouse = Mouse.current;
            bool looking = mouse != null && mouse.rightButton.isPressed;
            if (looking)
            {
                Vector2 delta = mouse.delta.ReadValue() * 0.12f;
                yaw += delta.x;
                pitch -= delta.y;
            }
            if (looking != flying)
            {
                flying = looking;
                Cursor.lockState = looking ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !looking;
            }

            // Those mods walk the player with the same keys
            bool shared = Manager.GetIndex("WASD Fly")?.enabled == true || Manager.GetIndex("Walk Simulator")?.enabled == true;
            Vector3 move = Vector3.zero;
            float speed = 8f;
            if (!Typing && (!shared || looking))
            {
                if (UnityInput.GetKey(Key.W)) move.z += 1f;
                if (UnityInput.GetKey(Key.S)) move.z -= 1f;
                if (UnityInput.GetKey(Key.D)) move.x += 1f;
                if (UnityInput.GetKey(Key.A)) move.x -= 1f;
                if (UnityInput.GetKey(Key.Space)) move.y += 1f;
                if (UnityInput.GetKey(Key.LeftCtrl)) move.y -= 1f;
                if (UnityInput.GetKey(Key.LeftShift)) speed *= 3f;
            }

            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 stick = pad.leftStick.ReadValue();
                Vector2 look = pad.rightStick.ReadValue() * (120f * Time.unscaledDeltaTime);
                move += new Vector3(stick.x, pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue(), stick.y);
                yaw += look.x;
                pitch -= look.y;
                if (pad.leftStickButton.isPressed) speed = 24f;
            }

            pitch = Mathf.Clamp(pitch, -89f, 89f);
            Quaternion goal = Quaternion.Euler(pitch, yaw, 0f);
            move = Vector3.ClampMagnitude(move, 1f);
            flyPosition += (goal * new Vector3(move.x, 0f, move.z) + Vector3.up * move.y) * (speed * Time.unscaledDeltaTime);

            position = Vector3.Lerp(Position, flyPosition, ease);
            rotation = Turn(goal, ease);
        }

        #endregion

        #region Head

        // Hats and faces would cover a first person view. They are only hidden while the casting cameras draw.
        public static Renderer[] Model = Array.Empty<Renderer>();
        private static VRRig headOwner;
        private static float nextHeadScan;
        private static Renderer[] headParts = Array.Empty<Renderer>();
        private static readonly List<Renderer> hidden = new List<Renderer>();

        private static void UpdateHead()
        {
            VRRig rig = Target;
            if (config.view != View.FirstPerson || rig == null)
            {
                headParts = Array.Empty<Renderer>();
                headOwner = null;
                return;
            }

            if (rig == headOwner && Time.time < nextHeadScan) return;
            headOwner = rig;
            nextHeadScan = Time.time + 1f;
            headParts = rig.headMesh.GetComponentsInChildren<Renderer>();
        }

        /// <summary>True for the cameras other people see: the computer screen, the picture on the held camera, photos and videos.</summary>
        public static bool Records(Camera camera)
        {
            Camera held = Modules.Categories.Important.HeldCamera;
            return camera == TPC || (held != null && camera == held) || (!ReferenceEquals(CameraPhotos.Camera, null) && camera == CameraPhotos.Camera) || (!ReferenceEquals(VideoExport.Camera, null) && camera == VideoExport.Camera) || PhotoFaces.Live.Contains(camera);
        }

        private static void HideHead(ScriptableRenderContext context, Camera camera)
        {
            RestoreHead();
            if (Records(camera))
            {
                Hide(headParts);
                Hide(Model);
            }
            if (camera != References.MainCamera && !camera.stereoEnabled && !(camera == TPC && CameraPaths.OnScreen))
                Hide(CameraPaths.Markers);
        }

        private static void Hide(Renderer[] parts)
        {
            foreach (Renderer part in parts)
            {
                if (part == null || part.forceRenderingOff) continue;
                part.forceRenderingOff = true;
                hidden.Add(part);
            }
        }

        private static void ShowHead(ScriptableRenderContext context, Camera camera)
        {
            RestoreHead();
        }

        private static void RestoreHead()
        {
            foreach (Renderer part in hidden)
            {
                if (part != null)
                    part.forceRenderingOff = false;
            }
            hidden.Clear();
        }

        #endregion

        /// <summary>Mods the player announces through their properties.</summary>
        public static List<string> ModsOf(VRRig rig)
        {
            List<string> found = new List<string>();
            NetPlayer player = rig == null ? null : rig.GetPlayer();
            if (player?.GetPlayer() == null) return found;

            HashSet<string> keys = new HashSet<string>(player.GetCustomProperties().Keys.Select(key => key.ToString()), StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> mod in Modules.Categories.Visual.ModDictionary)
            {
                if (keys.Contains(mod.Key) && !found.Contains(mod.Value))
                    found.Add(mod.Value);
            }
            return found;
        }
    }
}
