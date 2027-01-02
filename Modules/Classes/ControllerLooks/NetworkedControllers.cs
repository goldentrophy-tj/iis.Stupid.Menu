/*
 * ii's Stupid Menu  Modules/Classes/Controllers/NetworkedControllers.cs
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

using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using Photon.Pun;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;
using Valve.VR;
using CommonUsages = UnityEngine.XR.CommonUsages;
using Data = iiMenu.Modules.Classes.ControllerLooks.NetworkedControllerData;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using InputDevice = UnityEngine.XR.InputDevice;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.ControllerLooks
{
    /// <summary>
    /// Shows your controllers where you hold them, and tells other users of this mod which ones they are through a player
    /// custom property so they can draw them on your hands.
    /// </summary>
    public static class NetworkedControllers
    {
        private const string PropertyKey = "iiCtl";
        private const float DetectSeconds = 1f;
        private const float SendSeconds = 1f;
        private const float ScanSeconds = 0.25f;
        private const float RetrySeconds = 60f;

        // 0 is automatic, anything else is a model picked by hand
        public static int Override;

        private sealed class View
        {
            public int Model;
            public GameObject Root;
            public Transform[] Nodes;
            public float[] Amounts;
            public Material[] Materials;
        }

        private sealed class Remote
        {
            public int Value;
            public float BuiltAt;
            public Photon.Realtime.Player Player;
            public Data.Runtime Runtime;
            public readonly int[] Models = new int[2];
            public readonly View[] Views = { new View(), new View() };
        }

        private static readonly View[] own = { new View(), new View() };
        private static readonly int[] detected = new int[2];
        private static readonly Pose[] grips = new Pose[2];
        private static readonly Dictionary<int, Data.Model> models = new Dictionary<int, Data.Model>();
        private static readonly Dictionary<int, float> retryAt = new Dictionary<int, float>();
        private static readonly HashSet<int> downloading = new HashSet<int>();
        private static readonly Dictionary<VRRig, Remote> remotes = new Dictionary<VRRig, Remote>();
        private static readonly HashSet<VRRig> seen = new HashSet<VRRig>();
        private static readonly List<VRRig> stale = new List<VRRig>();
        private static readonly StringBuilder text = new StringBuilder(256);
        private static Data.Runtime runtime;
        private static float nextDetect, nextSend, nextScan;
        private static bool enabled, local, openVRUnavailable, ovrUnavailable;

        /// <summary>Show Controllers is on. It draws the SteamVR models itself, and leaves models picked by hand to this class.</summary>
        public static bool Local
        {
            set
            {
                if (local == value) return;
                if (value && !enabled) Start();
                local = value;
                if (!value && !enabled) Stop();
            }
        }

        public static void Enable()
        {
            if (enabled) return;
            if (!local) Start();
            enabled = true;
            nextSend = nextScan = 0f;
        }

        private static void Start()
        {
            nextDetect = 0f;
            Application.onBeforeRender += Place;
        }

        public static void Disable()
        {
            if (!enabled) return;
            enabled = false;

            Announce(0);

            foreach (Remote remote in remotes.Values)
                Clear(remote);
            remotes.Clear();
            if (!local) Stop();
        }

        private static void Stop()
        {
            Application.onBeforeRender -= Place;

            foreach (View view in own)
                Clear(view);

            foreach (Data.Model model in models.Values)
                model.Destroy();
            models.Clear();
            retryAt.Clear();
            detected[0] = detected[1] = 0;
        }

        public static void Update()
        {
            if (!enabled && !local) return;
            try
            {
                if (Time.unscaledTime >= nextDetect)
                {
                    nextDetect = Time.unscaledTime + DetectSeconds;
                    Detect();
                }

                int left = Override > 0 && detected[0] != 0 ? Override : detected[0];
                int right = Override > 0 && detected[1] != 0 ? Override : detected[1];
                bool draw = Override > 0 || !local;
                Show(own[0], draw ? left : 0, 0, false);
                Show(own[1], draw ? right : 0, 1, false);
                if (!enabled) return;

                if (Time.unscaledTime >= nextSend)
                {
                    int value = Patches.Netcode.PropertyOverrides.enabled ? 0 : Data.Encode(runtime, left, right);
                    if (Announce(value))
                        nextSend = Time.unscaledTime + SendSeconds;
                }

                if (Time.unscaledTime >= nextScan)
                {
                    nextScan = Time.unscaledTime + ScanSeconds;
                    Scan();
                }
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not show the networked controllers: {exception}");
                Fail();
            }
        }

        // Only touches the property when it has to change. 0 removes it
        private static bool Announce(int value)
        {
            Photon.Realtime.Player player = PhotonNetwork.LocalPlayer;
            if (player?.CustomProperties == null) return false;

            player.CustomProperties.TryGetValue(PropertyKey, out object current);
            if (value == 0 ? current == null : current is int packed && packed == value) return false;

            player.SetCustomProperties(new Hashtable { { PropertyKey, value == 0 ? null : (object)value } });
            return true;
        }

        #region Detection

        private static void Detect()
        {
            string loader = XRSettings.loadedDeviceName ?? "";
            runtime = loader.IndexOf("openvr", StringComparison.OrdinalIgnoreCase) >= 0 ? Data.Runtime.OpenVR
                : loader.IndexOf("oculus", StringComparison.OrdinalIgnoreCase) >= 0 ? Data.Runtime.Oculus : Data.Runtime.OpenXR;

            InputDevice head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            string headset = head.isValid ? $"{head.name} {head.manufacturer}" : "";
            if (runtime == Data.Runtime.Oculus && !ovrUnavailable)
            {
                try { headset += " " + OculusHeadset(); }
                catch (Exception) { ovrUnavailable = true; }
            }

            bool steam = runtime == Data.Runtime.OpenVR && !openVRUnavailable;
            if (steam)
            {
                try { headset += " " + SteamProperties(OpenVR.k_unTrackedDeviceIndex_Hmd); }
                catch (Exception) { steam = false; openVRUnavailable = true; }
            }

            for (int side = 0; side < 2; side++)
            {
                InputDevice device = InputDevices.GetDeviceAtXRNode(side == 0 ? XRNode.LeftHand : XRNode.RightHand);

                // A sleeping controller keeps its last model, so others are not told about every nap
                if (!XRSettings.isDeviceActive || !device.isValid) continue;

                string controller = $"{device.name} {device.manufacturer}";
                string renderModel = null;
                if (steam)
                {
                    try { controller += " " + SteamController(side == 0, out renderModel); }
                    catch (Exception) { steam = false; openVRUnavailable = true; }
                }

                detected[side] = Data.Detect(controller, headset);
                int model = Override > 0 ? Override : detected[side];
                grips[side] = Data.Grip(runtime, model, side == 0);

                // SteamVR knows the exact grip of the controller it has, which beats the table
                if (steam && Override == 0 && renderModel != null)
                {
                    try
                    {
                        if (SteamGrip(renderModel, side == 0, out Pose grip))
                            grips[side] = grip;
                    }
                    catch (Exception) { openVRUnavailable = true; }
                }
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string OculusHeadset() => OVRPlugin.GetSystemHeadsetType().ToString();

        private static string SteamString(uint device, ETrackedDeviceProperty property)
        {
            ETrackedPropertyError error = ETrackedPropertyError.TrackedProp_Success;
            text.Clear();
            OpenVR.System.GetStringTrackedDeviceProperty(device, property, text, (uint)text.Capacity, ref error);
            return error == ETrackedPropertyError.TrackedProp_Success ? text.ToString() : "";
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string SteamProperties(uint device) =>
            OpenVR.System == null || device == OpenVR.k_unTrackedDeviceIndexInvalid ? "" :
                $"{SteamString(device, ETrackedDeviceProperty.Prop_ControllerType_String)} {SteamString(device, ETrackedDeviceProperty.Prop_ModelNumber_String)} {SteamString(device, ETrackedDeviceProperty.Prop_ManufacturerName_String)} {SteamString(device, ETrackedDeviceProperty.Prop_TrackingSystemName_String)}";

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string SteamController(bool left, out string renderModel)
        {
            renderModel = null;
            if (OpenVR.System == null) return "";

            uint device = OpenVR.System.GetTrackedDeviceIndexForControllerRole(left ? ETrackedControllerRole.LeftHand : ETrackedControllerRole.RightHand);
            if (device == OpenVR.k_unTrackedDeviceIndexInvalid) return "";

            renderModel = SteamString(device, ETrackedDeviceProperty.Prop_RenderModelName_String);
            return $"{SteamProperties(device)} {renderModel}";
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool SteamGrip(string renderModel, bool left, out Pose grip)
        {
            grip = default;
            if (OpenVR.RenderModels == null || OpenVR.Input == null) return false;

            ulong source = 0;
            OpenVR.Input.GetInputSourceHandle(left ? "/user/hand/left" : "/user/hand/right", ref source);

            RenderModel_ControllerMode_State_t mode = default;
            RenderModel_ComponentState_t state = default;
            if (!OpenVR.RenderModels.GetComponentStateForDevicePath(renderModel, "openxr_grip", source, ref mode, ref state)) return false;

            HmdMatrix34_t matrix = state.mTrackingToComponentLocal;
            grip = new Pose(
                new Vector3(matrix.m3, matrix.m7, -matrix.m11),
                Quaternion.LookRotation(new Vector3(-matrix.m2, -matrix.m6, matrix.m10), new Vector3(matrix.m1, matrix.m5, -matrix.m9)));
            return true;
        }

        #endregion

        #region Models

        private static Data.Model GetModel(int id)
        {
            if (models.TryGetValue(id, out Data.Model model)) return model;
            if (downloading.Contains(id) || retryAt.TryGetValue(id, out float retry) && Time.unscaledTime < retry) return null;

            string name = $"Controllers/{Data.Files[id]}.bin";
            string path = iiMenu.Libraries.Core.Assets.ServerFile(name);
            if (!File.Exists(path))
            {
                downloading.Add(id);
                Coroutines.instance.StartCoroutine(Download(id, name, path));
                return null;
            }

            try
            {
                return models[id] = Data.Load(File.ReadAllBytes(path), ToyPlayer.UnlitShader);
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not read {name}: {exception.Message}");
                retryAt[id] = Time.unscaledTime + RetrySeconds;
                try { File.Delete(path); }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
                return null;
            }
        }

        private static IEnumerator Download(int id, string name, string path)
        {
            yield return iiMenu.Libraries.Core.Assets.DownloadServerFile(name, 30);

            downloading.Remove(id);
            if (!File.Exists(path))
                retryAt[id] = Time.unscaledTime + RetrySeconds;
        }

        private static void Show(View view, int id, int side, bool resting)
        {
            if (view.Root != null && view.Model == id) return;
            Clear(view);
            view.Model = id;
            if (id == 0) return;

            Data.Model model = GetModel(id);
            if (model == null) return;

            Data.Hand hand = model.Hands[side];
            view.Root = new GameObject("iiMenu_NetworkedController");
            view.Root.SetActive(false);
            Object.DontDestroyOnLoad(view.Root);

            if (resting)
            {
                Draw(view.Root, hand.Rest, hand.RestMaterials);
                return;
            }

            view.Nodes = new Transform[hand.Nodes.Length];
            view.Amounts = new float[hand.Nodes.Length];
            for (int i = 0; i < hand.Nodes.Length; i++)
            {
                Data.Node node = hand.Nodes[i];
                Transform transform = view.Nodes[i] = new GameObject("node").transform;
                transform.SetParent(node.Parent < 0 ? view.Root.transform : view.Nodes[node.Parent], false);
                transform.localPosition = node.Position;
                transform.localRotation = node.Rotation;
                transform.localScale = node.Scale;
                view.Amounts[i] = float.NaN;
            }

            view.Materials = new Material[model.Materials.Length];
            for (int i = 0; i < view.Materials.Length; i++)
                view.Materials[i] = ControllerModels.Paint(model.Textures[i]);

            foreach (Data.Part part in hand.Parts)
            {
                GameObject piece = new GameObject("part");
                piece.transform.SetParent(part.Node < 0 ? view.Root.transform : view.Nodes[part.Node], false);
                Draw(piece, part.Mesh, new[] { view.Materials[part.Texture] });
            }
        }

        private static void Draw(GameObject target, Mesh mesh, Material[] materials)
        {
            target.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = target.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static void Clear(View view)
        {
            if (view.Root != null)
                Object.Destroy(view.Root);
            foreach (Material material in view.Materials ?? new Material[0])
                ControllerModels.Scrap(material);
            view.Materials = null;
            view.Root = null;
            view.Nodes = null;
            view.Model = 0;
        }

        private static void Clear(Remote remote)
        {
            foreach (View view in remote.Views)
                Clear(view);
        }

        #endregion

        #region Others

        private static void Scan()
        {
            seen.Clear();
            if (PhotonNetwork.InRoom)
                foreach (VRRig rig in Players.ActiveRigs)
                {
                    if (rig == null || rig.isLocal) continue;

                    Photon.Realtime.Player player = rig.GetPhotonPlayer();
                    if (player?.CustomProperties == null || !player.CustomProperties.TryGetValue(PropertyKey, out object value) ||
                        !Data.Decode(value, out Data.Runtime theirs, out int left, out int right))
                        continue;

                    seen.Add(rig);
                    if (!remotes.TryGetValue(rig, out Remote remote))
                        remotes[rig] = remote = new Remote();

                    int packed = (int)value;
                    if (remote.Value != packed || !Equals(remote.Player, player))
                    {
                        // Faster than a real menu sends is someone making this client rebuild models over and over
                        if (remote.Value != 0 && Equals(remote.Player, player) && Time.unscaledTime < remote.BuiltAt + SendSeconds) continue;

                        Clear(remote);
                        remote.Value = packed;
                        remote.BuiltAt = Time.unscaledTime;
                        remote.Player = player;
                        remote.Runtime = theirs;
                        remote.Models[0] = left;
                        remote.Models[1] = right;
                    }

                    for (int side = 0; side < 2; side++)
                        Show(remote.Views[side], remote.Models[side], side, true);
                }

            stale.Clear();
            foreach (VRRig rig in remotes.Keys)
                if (!seen.Contains(rig))
                    stale.Add(rig);

            foreach (VRRig rig in stale)
            {
                Clear(remotes[rig]);
                remotes.Remove(rig);
            }
        }

        #endregion

        #region Placing

        // Runs after the game has moved the camera and the rigs for this frame
        [BeforeRenderOrder(30000)]
        private static void Place()
        {
            try
            {
                PlaceOwn();
                PlaceOthers();
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not place the networked controllers: {exception}");
                Fail();
            }
        }

        private static void Fail()
        {
            if (enabled) Manager.Toggle("Networked Controllers");
            if (local) Manager.Toggle("Show Controllers");
        }

        private static bool DevicePose(XRNode node, InputFeatureUsage<Vector3> positionUsage, InputFeatureUsage<Quaternion> rotationUsage, out Pose pose)
        {
            InputDevice device = InputDevices.GetDeviceAtXRNode(node);
            pose = default;
            return device.isValid && device.TryGetFeatureValue(positionUsage, out pose.position) && device.TryGetFeatureValue(rotationUsage, out pose.rotation);
        }

        private static void PlaceOwn()
        {
            Camera camera = References.MainCamera;
            Pose head = default;
            bool posed = camera != null && DevicePose(XRNode.CenterEye, CommonUsages.centerEyePosition, CommonUsages.centerEyeRotation, out head);

            for (int side = 0; side < 2; side++)
            {
                View view = own[side];
                if (view.Root == null) continue;

                Pose hand = default;
                bool tracked = posed && DevicePose(side == 0 ? XRNode.LeftHand : XRNode.RightHand, CommonUsages.devicePosition, CommonUsages.deviceRotation, out hand);
                view.Root.SetActive(tracked);
                if (!tracked) continue;

                // Placed relative to the headset, so the rig, turning, player size and tracking origin all come from the camera
                Transform eyes = camera.transform;
                Vector3 scale = eyes.lossyScale;
                Quaternion inverse = Quaternion.Inverse(head.rotation);
                Quaternion rotation = eyes.rotation * inverse * hand.rotation;
                Vector3 position = eyes.position + eyes.rotation * Vector3.Scale(scale, inverse * (hand.position - head.position));

                view.Root.transform.SetPositionAndRotation(position + rotation * Vector3.Scale(scale, grips[side].position), rotation * grips[side].rotation);
                view.Root.transform.localScale = scale;
                Animate(view, side == 0);
            }
        }

        private static void Animate(View view, bool left)
        {
            if (!models.TryGetValue(view.Model, out Data.Model model)) return;

            Data.Node[] nodes = model.Hands[left ? 0 : 1].Nodes;
            Vector2 stick = left ? Controllers.leftJoystick : Controllers.rightJoystick;
            for (int i = 0; i < nodes.Length && i < view.Nodes.Length; i++)
            {
                Data.Node node = nodes[i];
                float amount;
                switch (node.Input)
                {
                    case 0: amount = left ? Controllers.leftTrigger : Controllers.rightTrigger; break;
                    case 1: amount = References.InputPoller == null ? 0f : left ? References.InputPoller.leftControllerGripFloat : References.InputPoller.rightControllerGripFloat; break;
                    case 2: amount = (left ? Controllers.leftJoystickClick : Controllers.rightJoystickClick) ? 1f : 0f; break;
                    case 3: amount = (stick.x + 1f) / 2f; break;
                    case 4: amount = (1f - stick.y) / 2f; break;
                    case 5: amount = (left ? Controllers.leftPrimary : Controllers.rightPrimary) ? 1f : 0f; break;
                    case 6: amount = (left ? Controllers.leftSecondary : Controllers.rightSecondary) ? 1f : 0f; break;
                    default: amount = 0f; break;
                }

                if (amount == view.Amounts[i]) continue;
                view.Amounts[i] = amount;
                view.Nodes[i].localPosition = Vector3.Lerp(node.MinPosition, node.MaxPosition, amount);
                view.Nodes[i].localRotation = Quaternion.Slerp(node.MinRotation, node.MaxRotation, amount);
            }
        }

        private static void PlaceOthers()
        {
            foreach (KeyValuePair<VRRig, Remote> pair in remotes)
            {
                VRRig rig = pair.Key;
                Remote remote = pair.Value;
                for (int side = 0; side < 2; side++)
                {
                    View view = remote.Views[side];
                    if (view.Root == null) continue;

                    bool visible = rig != null && rig.isActiveAndEnabled;
                    view.Root.SetActive(visible);
                    if (!visible) continue;

                    VRMap map = side == 0 ? rig.leftHand : rig.rightHand;
                    float scale = rig.scaleFactor;

                    Pose held = Data.Held(remote.Runtime, remote.Models[side], side == 0, map.trackingRotationOffset);
                    Transform palm = map.rigTarget;

                    view.Root.transform.SetPositionAndRotation(palm.position + palm.rotation * held.position * scale, palm.rotation * held.rotation);
                    view.Root.transform.localScale = Vector3.one * scale;
                }
            }
        }

        #endregion
    }
}
