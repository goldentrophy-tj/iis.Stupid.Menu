/*
 * ii's Stupid Menu  Modules/Classes/Controllers/ControllerModels.cs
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
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;
using Valve.VR;
using static iiMenu.Libraries.Core.Assets;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.ControllerLooks
{
    /// <summary>Shows your real controllers, with the models SteamVR has for them, where you are holding them. Only you see them.</summary>
    public static class ControllerModels
    {
        private const float NameCheckSeconds = 0.5f;
        private const float HandDepth = 0.15f;

        private sealed class Part
        {
            public string Component;
            public string Model;
            public IntPtr Native;
            public Mesh Mesh;
            public Transform Transform;
            public MeshRenderer Renderer;
            public bool Done;
        }

        private sealed class Hand
        {
            public ETrackedControllerRole Role;
            public string Path;
            public ulong Source;
            public uint Device = OpenVR.k_unTrackedDeviceIndexInvalid;
            public string Model;
            public float NextCheck;
            public GameObject Root;
            public readonly List<Part> Parts = new List<Part>();
        }

        private static readonly Hand[] hands =
        {
            new Hand { Role = ETrackedControllerRole.LeftHand, Path = "/user/hand/left" },
            new Hand { Role = ETrackedControllerRole.RightHand, Path = "/user/hand/right" }
        };

        // Key is the SteamVR texture id, negative for models without a texture
        private static readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();
        private static readonly List<Material> painted = new List<Material>();
        private static readonly List<Object> textures = new List<Object>();
        private static readonly StringBuilder text = new StringBuilder(256);
        private static TrackedDevicePose_t[] renderPoses, gamePoses;
        private static bool enabled;
        private static float preparedPull;
        private static bool prepared, preparedInstancing, preparedMultiview;

        public static bool HideBehindHands;

        public static void Enable()
        {
            try
            {
                if (!Available())
                {
                    Notifications.SendFormat("yellow", "CONTROLLERS", "Show Controllers needs SteamVR.");
                    return;
                }
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not reach SteamVR: {exception}");
                Notifications.SendFormat("yellow", "CONTROLLERS", "Show Controllers needs SteamVR.");
                return;
            }

            enabled = true;
            NetworkedControllers.Local = true;
            Application.onBeforeRender += Place;
        }

        public static void Disable()
        {
            if (!enabled) return;
            enabled = false;
            NetworkedControllers.Local = false;
            Application.onBeforeRender -= Place;

            foreach (Hand hand in hands)
            {
                Clear(hand);
                hand.Device = OpenVR.k_unTrackedDeviceIndexInvalid;
                hand.NextCheck = 0f;
            }

            foreach (Material material in materials.Values)
                Scrap(material);
            materials.Clear();

            foreach (Object texture in textures)
                Object.Destroy(texture);
            textures.Clear();
        }

        public static void Update()
        {
            if (!enabled) return;
            try
            {
                NetworkedControllers.Update();
                if (NetworkedControllers.Override > 0)
                {
                    foreach (Hand hand in hands)
                        if (hand.Root != null)
                            Clear(hand);
                    return;
                }
                Load();
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        }

        private static void Fail(Exception exception)
        {
            Logs.LogError($"Could not show the controllers: {exception}");
            Manager.Toggle("Show Controllers");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Available() => OpenVR.System != null && OpenVR.RenderModels != null && OpenVR.Compositor != null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Load()
        {
            if (!Available()) return;
            CVRSystem system = OpenVR.System;
            CVRRenderModels models = OpenVR.RenderModels;

            foreach (Hand hand in hands)
            {
                uint device = system.GetTrackedDeviceIndexForControllerRole(hand.Role);
                if (device != hand.Device || Time.unscaledTime >= hand.NextCheck)
                {
                    hand.Device = device;
                    hand.NextCheck = Time.unscaledTime + NameCheckSeconds;

                    // A sleeping controller has no name, so its model is kept until a different one shows up
                    string model = ModelName(system, device);
                    if (model != null && (model != hand.Model || hand.Root == null))
                        Build(models, hand, model);
                }

                foreach (Part part in hand.Parts)
                    if (!part.Done)
                        LoadPart(models, part);

                Move(models, hand);
            }
        }

        private static string ModelName(CVRSystem system, uint device)
        {
            if (device == OpenVR.k_unTrackedDeviceIndexInvalid || !system.IsTrackedDeviceConnected(device)) return null;

            ETrackedPropertyError error = ETrackedPropertyError.TrackedProp_Success;
            text.Clear();
            system.GetStringTrackedDeviceProperty(device, ETrackedDeviceProperty.Prop_RenderModelName_String, text, (uint)text.Capacity, ref error);
            return error == ETrackedPropertyError.TrackedProp_Success && text.Length > 0 ? text.ToString() : null;
        }

        private static void Build(CVRRenderModels models, Hand hand, string model)
        {
            Clear(hand);
            hand.Model = model;
            hand.Root = new GameObject("iiMenu_Controller");
            hand.Root.SetActive(false);
            Object.DontDestroyOnLoad(hand.Root);
            OpenVR.Input?.GetInputSourceHandle(hand.Path, ref hand.Source);

            uint count = models.GetComponentCount(model);
            for (uint i = 0; i < count; i++)
            {
                text.Clear();
                if (models.GetComponentName(model, i, text, (uint)text.Capacity) == 0) continue;
                string component = text.ToString();

                // Components without a model of their own are only attachment points
                text.Clear();
                if (models.GetComponentRenderModelName(model, component, text, (uint)text.Capacity) == 0) continue;
                hand.Parts.Add(new Part { Component = component, Model = text.ToString() });
            }

            if (hand.Parts.Count == 0)
                hand.Parts.Add(new Part { Model = model });

            foreach (Part part in hand.Parts)
            {
                part.Transform = new GameObject(part.Component ?? "model").transform;
                part.Transform.SetParent(hand.Root.transform, false);
            }
        }

        private static void Clear(Hand hand)
        {
            foreach (Part part in hand.Parts)
            {
                if (part.Native != IntPtr.Zero)
                    OpenVR.RenderModels?.FreeRenderModel(part.Native);
                if (part.Mesh != null)
                    Object.Destroy(part.Mesh);
            }
            hand.Parts.Clear();

            if (hand.Root != null)
                Object.Destroy(hand.Root);
            hand.Root = null;
            hand.Model = null;
        }

        // SteamVR loads in the background, so this is called every frame until it stops answering with Loading
        private static void LoadPart(CVRRenderModels models, Part part)
        {
            if (part.Native == IntPtr.Zero)
            {
                EVRRenderModelError error = models.LoadRenderModel_Async(part.Model, ref part.Native);
                if (error == EVRRenderModelError.Loading) return;
                if (error != EVRRenderModelError.None)
                {
                    Logs.LogError($"Could not load the render model {part.Model}: {error}");
                    part.Native = IntPtr.Zero;
                    part.Done = true;
                    return;
                }
            }

            RenderModel_t model = Marshal.PtrToStructure<RenderModel_t>(part.Native);
            if (part.Mesh == null)
                part.Mesh = BuildMesh(model);

            int id = model.diffuseTextureId;
            if (!materials.TryGetValue(id, out Material material))
            {
                Texture2D texture = null;
                if (id >= 0)
                {
                    IntPtr native = IntPtr.Zero;
                    EVRRenderModelError error = models.LoadTexture_Async(id, ref native);
                    if (error == EVRRenderModelError.Loading) return;
                    if (error == EVRRenderModelError.None)
                    {
                        texture = BuildTexture(Marshal.PtrToStructure<RenderModel_TextureMap_t>(native));
                        models.FreeTexture(native);
                    }
                }
                materials[id] = material = Paint(texture);
            }

            models.FreeRenderModel(part.Native);
            part.Native = IntPtr.Zero;

            part.Transform.gameObject.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
            part.Renderer = part.Transform.gameObject.AddComponent<MeshRenderer>();
            part.Renderer.sharedMaterial = material;
            part.Renderer.shadowCastingMode = ShadowCastingMode.Off;
            part.Renderer.receiveShadows = false;
            part.Done = true;
        }

        private static Mesh BuildMesh(RenderModel_t model)
        {
            Vector3[] vertices = new Vector3[model.unVertexCount];
            Vector3[] normals = new Vector3[model.unVertexCount];
            Vector2[] uvs = new Vector2[model.unVertexCount];
            Color32[] colors = new Color32[model.unVertexCount];
            int stride = Marshal.SizeOf<RenderModel_Vertex_t>();
            for (int i = 0; i < vertices.Length; i++)
            {
                RenderModel_Vertex_t vertex = Marshal.PtrToStructure<RenderModel_Vertex_t>(IntPtr.Add(model.rVertexData, i * stride));
                vertices[i] = new Vector3(vertex.vPosition.v0, vertex.vPosition.v1, -vertex.vPosition.v2);
                normals[i] = new Vector3(vertex.vNormal.v0, vertex.vNormal.v1, -vertex.vNormal.v2);
                uvs[i] = new Vector2(vertex.rfTextureCoord0, vertex.rfTextureCoord1);
                colors[i] = new Color32(255, 255, 255, 255);
            }

            short[] indices = new short[model.unTriangleCount * 3];
            Marshal.Copy(model.rIndexData, indices, 0, indices.Length);
            int[] triangles = new int[indices.Length];
            for (int i = 0; i < triangles.Length; i += 3)
            {
                triangles[i] = (ushort)indices[i + 2];
                triangles[i + 1] = (ushort)indices[i + 1];
                triangles[i + 2] = (ushort)indices[i];
            }

            Mesh mesh = new Mesh { name = "iiMenu_Controller", indexFormat = IndexFormat.UInt32, vertices = vertices, normals = normals, uv = uvs, colors32 = colors, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Texture2D BuildTexture(RenderModel_TextureMap_t map)
        {
            // Compressed formats are only sent to applications that ask for them
            if (map.format != EVRRenderModelTextureFormat.RGBA8_SRGB) return null;

            Texture2D texture = new Texture2D(map.unWidth, map.unHeight, TextureFormat.RGBA32, true);
            byte[] pixels = new byte[map.unWidth * map.unHeight * 4];
            Marshal.Copy(map.rubTextureMapData, pixels, 0, pixels.Length);
            texture.SetPixelData(pixels, 0);
            texture.Apply(true, true);
            textures.Add(texture);
            return texture;
        }

        /// <summary>A material that draws over the gorilla hand holding the controller, since the hands are far bigger and swallow it. Scrap it when done.</summary>
        public static Material Paint(Texture2D texture)
        {
            Material material = new Material(LoadAsset<Shader>("Controller"));
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", texture != null ? Color.white : (Color)new Color32(70, 70, 75, 255));
            if (painted.Count == 0)
                RenderPipelineManager.beginCameraRendering += Prepare;
            painted.Add(material);
            prepared = false;
            return material;
        }

        public static void Scrap(Material material)
        {
            Object.Destroy(material);
            if (painted.Remove(material) && painted.Count == 0)
                RenderPipelineManager.beginCameraRendering -= Prepare;
        }

        private static void Prepare(ScriptableRenderContext context, Camera camera)
        {
            Camera head = References.MainCamera;
            float pull = HideBehindHands || head == null ? 0f : HandDepth * head.transform.lossyScale.x;
            XRSettings.StereoRenderingMode mode = XRSettings.stereoRenderingMode;
            bool stereo = camera.stereoEnabled;
            bool instancing = stereo && mode == XRSettings.StereoRenderingMode.SinglePassInstanced;
            bool multiview = stereo && mode == XRSettings.StereoRenderingMode.SinglePassMultiview;
            if (prepared && pull == preparedPull && instancing == preparedInstancing && multiview == preparedMultiview) return;

            prepared = true;
            preparedPull = pull;
            preparedInstancing = instancing;
            preparedMultiview = multiview;
            foreach (Material material in painted)
            {
                material.SetFloat("_Pull", pull);
                CoreUtils.SetKeyword(material, "IIMENU_STEREO_INSTANCING", instancing);
                CoreUtils.SetKeyword(material, "IIMENU_STEREO_MULTIVIEW", multiview);
            }
        }

        private static void Move(CVRRenderModels models, Hand hand)
        {
            if (hand.Root == null || hand.Source == 0) return;

            RenderModel_ControllerMode_State_t mode = default;
            foreach (Part part in hand.Parts)
            {
                RenderModel_ComponentState_t state = default;
                if (part.Component == null || !models.GetComponentStateForDevicePath(hand.Model, part.Component, hand.Source, ref mode, ref state)) continue;

                Pose pose = ToPose(state.mTrackingToComponentRenderModel);
                part.Transform.localPosition = pose.position;
                part.Transform.localRotation = pose.rotation;
                part.Transform.gameObject.SetActive((state.uProperties & (uint)EVRComponentProperty.IsVisible) != 0);
            }
        }

        // Runs after the game has moved the camera to the headset for this frame
        [BeforeRenderOrder(30000)]
        private static void Place()
        {
            try
            {
                Follow();
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Follow()
        {
            CVRSystem system = OpenVR.System;
            CVRCompositor compositor = OpenVR.Compositor;
            Camera camera = References.MainCamera;
            if (system == null || compositor == null || camera == null) return;

            renderPoses ??= new TrackedDevicePose_t[OpenVR.k_unMaxTrackedDeviceCount];
            gamePoses ??= new TrackedDevicePose_t[OpenVR.k_unMaxTrackedDeviceCount];
            bool posed = compositor.GetLastPoses(renderPoses, gamePoses) == EVRCompositorError.None && renderPoses[OpenVR.k_unTrackedDeviceIndex_Hmd].bPoseIsValid;

            // Controllers are placed relative to the headset, so the rig, turning, player size and tracking origin all come from the camera
            Pose head = default;
            if (posed)
            {
                head = ToPose(renderPoses[OpenVR.k_unTrackedDeviceIndex_Hmd].mDeviceToAbsoluteTracking);
                Vector3 eyes = (ToPose(system.GetEyeToHeadTransform(EVREye.Eye_Left)).position + ToPose(system.GetEyeToHeadTransform(EVREye.Eye_Right)).position) / 2f;
                head.position += head.rotation * eyes;
            }

            Transform view = camera.transform;
            Vector3 scale = view.lossyScale;
            foreach (Hand hand in hands)
            {
                if (hand.Root == null) continue;

                bool tracked = posed && hand.Device < renderPoses.Length && renderPoses[hand.Device].bDeviceIsConnected && renderPoses[hand.Device].bPoseIsValid;
                hand.Root.SetActive(tracked);
                if (!tracked) continue;

                Pose pose = ToPose(renderPoses[hand.Device].mDeviceToAbsoluteTracking);
                Quaternion inverse = Quaternion.Inverse(head.rotation);
                hand.Root.transform.SetPositionAndRotation(
                    view.position + view.rotation * Vector3.Scale(scale, inverse * (pose.position - head.position)),
                    view.rotation * inverse * pose.rotation);
                hand.Root.transform.localScale = scale;
            }
        }

        internal static Pose ToPose(HmdMatrix34_t matrix) => new Pose(
            new Vector3(matrix.m3, matrix.m7, -matrix.m11),
            Quaternion.LookRotation(new Vector3(-matrix.m2, -matrix.m6, matrix.m10), new Vector3(matrix.m1, matrix.m5, -matrix.m9)));
    }
}
