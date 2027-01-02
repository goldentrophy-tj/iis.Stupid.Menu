/*
 * ii's Stupid Menu  Modules/Classes/Mirrors/PlaceableMirror.cs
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

using iiMenu.Modules.Classes.Lighting;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Controls.Controllers;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Mirrors
{
    /// <summary>Mirrors the player can put anywhere. The picture is taken from behind the glass, so it only has to be stretched over it.</summary>
    public static class PlaceableMirror
    {
        public const int MaxMirrors = 4;
        private const float MaxDistance = 15f;
        private const float Shape = 1.5f;
        private const float GlassOffset = 0.004f;

        public static readonly int[] Resolutions = { 256, 512, 768, 1024, 1536, 2048 };
        public static readonly int[] Rates = { 15, 30, 45, 60, 0 };

        public static int Resolution = 1024;
        public static int Rate = 45;
        public static float Size = 1f;
        public static bool OnDesktop = true;

        public sealed class Mirror
        {
            public GameObject root;
            public Transform frame;
            public float width;
            // Left eye, right eye, desktop
            public readonly RenderTexture[] pictures = new RenderTexture[3];
            public readonly float[] taken = { -1f, -1f };

            public float Height => width * Shape;
            public Matrix4x4 Glass => root.transform.localToWorldMatrix * Matrix4x4.TRS(new Vector3(0f, 0f, GlassOffset), Quaternion.identity, new Vector3(width, Height, 1f));
        }

        public static readonly List<Mirror> mirrors = new List<Mirror>();
        private static readonly Plane[] frustum = new Plane[6];
        private static readonly bool[] gripHeld = new bool[2];
        private static readonly Vector3[] grabPosition = new Vector3[2];
        private static readonly Quaternion[] grabRotation = new Quaternion[2];
        // The mirror whose picture is being taken, which must not show up in it
        public static Mirror Taking { get; private set; }
        private static Mirror held;
        private static int holdingHand;
        private static float stretchStart, stretchWidth;
        private static bool stretching;

        private static Camera camera;
        private static MirrorPass pass;
        private static bool hooked, rendering;
        private static int fails;

        public static void Enable()
        {
            fails = 0;
            pass = new MirrorPass();
            if (hooked) return;
            hooked = true;
            Application.onBeforeRender += Render;
            RenderPipelineManager.beginCameraRendering += OnCamera;
        }

        public static void Add()
        {
            if (!hooked)
            {
                Notifications.SendFormat("yellow", "MIRROR", "Turn on Placeable Mirror first.");
                return;
            }
            if (mirrors.Count >= MaxMirrors)
            {
                Notifications.SendFormat("yellow", "MIRROR", $"You can have {MaxMirrors} mirrors at most.");
                return;
            }
            Spawn();
        }

        private static void Spawn()
        {
            Mirror mirror = new Mirror { width = 0.8f * Size * References.Player.scale, root = new GameObject("iiMenu_PlaceableMirror") };
            GameObject frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(frame.GetComponent<Collider>());
            frame.transform.SetParent(mirror.root.transform, false);
            Renderer renderer = frame.GetComponent<Renderer>();
            renderer.material = new Material(GameObj.FindShader("GorillaTag/UberShader")) { color = new Color32(40, 40, 46, 255) };
            OwnedAssets.Track(mirror.root, renderer.sharedMaterial);
            mirror.frame = frame.transform;
            Resize(mirror, mirror.width);
            PlaceInFront(mirror);
            mirrors.Add(mirror);
        }

        private static void Resize(Mirror mirror, float width)
        {
            mirror.width = Mathf.Clamp(width, 0.2f, 4f);
            const float depth = 0.03f;
            mirror.frame.localPosition = new Vector3(0f, 0f, -depth / 2f);
            mirror.frame.localScale = new Vector3(mirror.width + 0.05f, mirror.Height + 0.05f, depth);
        }

        private static void PlaceInFront(Mirror mirror)
        {
            Transform head = References.MainCamera.transform;
            Vector3 forward = Quaternion.Euler(0f, head.eulerAngles.y, 0f) * Vector3.forward;
            float distance = Mathf.Max(1.1f * References.Player.scale, mirror.width * 0.9f);
            mirror.root.transform.SetPositionAndRotation(head.position + forward * distance, Quaternion.LookRotation(-forward));
        }

        public static void ApplySize(int percent)
        {
            Size = percent / 100f;
            if (References.Player == null) return;
            foreach (Mirror mirror in mirrors)
                if (mirror.root != null) Resize(mirror, 0.8f * Size * References.Player.scale);
        }

        public static void BringHere()
        {
            if (mirrors.Count > 0 && mirrors[^1].root != null && References.MainCamera != null)
                PlaceInFront(mirrors[^1]);
        }

        public static void RemoveLast()
        {
            if (mirrors.Count > 1) Remove(mirrors.Count - 1);
        }

        public static void Update()
        {
            if (References.MainCamera == null || References.Player == null) return;

            for (int i = mirrors.Count - 1; i >= 0; i--)
                if (mirrors[i].root == null) Remove(i);
            if (mirrors.Count == 0) Spawn();

            Grab();
        }

        private static void Grab()
        {
            float playerScale = References.Player.scale;
            for (int i = 0; i < 2; i++)
            {
                Transform hand = i == 0 ? References.LeftHand : References.RightHand;
                bool grip = i == 0 ? leftGrab : rightGrab;
                if (grip && !gripHeld[i])
                {
                    if (held == null)
                    {
                        held = Near(hand.position, playerScale);
                        if (held != null) Hold(i, hand);
                    }
                    else if (Near(hand.position, playerScale) == held)
                    {
                        stretching = true;
                        stretchStart = Mathf.Max(0.05f, Vector3.Distance(References.LeftHand.position, References.RightHand.position));
                        stretchWidth = held.width;
                    }
                }
                else if (!grip && gripHeld[i] && held != null)
                {
                    if (stretching)
                    {
                        stretching = false;
                        holdingHand = 1 - i;
                        Hold(holdingHand, holdingHand == 0 ? References.LeftHand : References.RightHand);
                    }
                    else if (holdingHand == i) held = null;
                }
                gripHeld[i] = grip;
            }

            if (held == null || held.root == null)
            {
                held = null;
                stretching = false;
                return;
            }

            if (stretching)
                Resize(held, stretchWidth * Vector3.Distance(References.LeftHand.position, References.RightHand.position) / stretchStart);

            Transform holder = holdingHand == 0 ? References.LeftHand : References.RightHand;
            held.root.transform.SetPositionAndRotation(holder.TransformPoint(grabPosition[holdingHand]), holder.rotation * grabRotation[holdingHand]);
        }

        private static void Hold(int side, Transform hand)
        {
            holdingHand = side;
            grabPosition[side] = hand.InverseTransformPoint(held.root.transform.position);
            grabRotation[side] = Quaternion.Inverse(hand.rotation) * held.root.transform.rotation;
            References.Tagger.StartVibration(side == 0, References.Tagger.tagHapticStrength / 2f, 0.05f);
        }

        private static Mirror Near(Vector3 point, float playerScale)
        {
            float reach = 0.12f * playerScale;
            foreach (Mirror mirror in mirrors)
            {
                if (mirror.root == null) continue;
                Vector3 local = mirror.root.transform.InverseTransformPoint(point);
                if (Mathf.Abs(local.x) < mirror.width / 2f + reach && Mathf.Abs(local.y) < mirror.Height / 2f + reach && Mathf.Abs(local.z) < reach) return mirror;
            }
            return null;
        }

        #region Pictures

        // A mirror seen in another mirror shows its last picture, so facing mirrors never render each other
        private static void Render()
        {
            if (rendering || fails >= 5 || mirrors.Count == 0) return;
            rendering = true;
            try
            {
                Camera headset = References.MainCamera;
                bool vr = headset != null && headset.isActiveAndEnabled && headset.stereoEnabled;
                Camera desktop = (OnDesktop || !vr) && TPC != null && TPC.isActiveAndEnabled ? TPC : null;

                // Only one mirror is drawn per frame, the one that has waited longest
                Mirror next = null;
                Camera view = null;
                float oldest = Time.unscaledTime - (Rate > 0 ? 1f / Rate - 0.002f : 0f);
                foreach (Mirror mirror in mirrors)
                {
                    if (vr && mirror.taken[0] <= oldest && Seen(mirror, headset))
                    {
                        next = mirror;
                        view = headset;
                        oldest = mirror.taken[0];
                    }
                    if (desktop != null && mirror.taken[1] <= oldest && Seen(mirror, desktop))
                    {
                        next = mirror;
                        view = desktop;
                        oldest = mirror.taken[1];
                    }
                }
                if (next == null) return;

                Vector3 eye = view.transform.position;
                if (view == desktop)
                {
                    next.taken[1] = Time.unscaledTime;
                    Take(next, 2, eye, view);
                }
                else
                {
                    next.taken[0] = Time.unscaledTime;
                    float apart = Vector3.Distance(view.GetStereoViewMatrix(Camera.StereoscopicEye.Left).inverse.GetColumn(3), view.GetStereoViewMatrix(Camera.StereoscopicEye.Right).inverse.GetColumn(3));
                    if (apart < 0.0001f) apart = view.stereoSeparation;
                    Vector3 half = view.transform.right * (apart * 0.5f);
                    Take(next, 0, eye - half, view);
                    Take(next, 1, eye + half, view);
                }
                fails = 0;
            }
            catch (Exception e)
            {
                fails++;
                Logs.LogError($"Placeable Mirror: {e.Message}");
            }
            finally { rendering = false; }
        }

        private static bool Seen(Mirror mirror, Camera view)
        {
            if (mirror.root == null) return false;
            Transform glass = mirror.root.transform;
            Vector3 toEye = view.transform.position - glass.position;
            if (Vector3.Dot(toEye, glass.forward) < 0.03f || toEye.sqrMagnitude > MaxDistance * MaxDistance) return false;
            GeometryUtility.CalculateFrustumPlanes(view, frustum);
            return GeometryUtility.TestPlanesAABB(frustum, new Bounds(glass.position, Vector3.one * Mathf.Sqrt(mirror.width * mirror.width + mirror.Height * mirror.Height)));
        }

        /// <summary>The eye reflected behind the glass, and the frustum from there through the edges of the glass.</summary>
        public static bool Reflect(Vector3 center, Quaternion rotation, Vector2 size, Vector3 eye, float far, out Vector3 behind, out Matrix4x4 projection)
        {
            Vector3 normal = rotation * Vector3.forward;
            float distance = Vector3.Dot(eye - center, normal);
            behind = eye - normal * (2f * distance);
            projection = Matrix4x4.identity;
            if (distance < 0.02f) return false;

            Vector3 middle = Quaternion.Inverse(rotation) * (center - behind);
            projection = Matrix4x4.Frustum(middle.x - size.x / 2f, middle.x + size.x / 2f, middle.y - size.y / 2f, middle.y + size.y / 2f, distance, Mathf.Max(far, distance + 1f));
            return true;
        }

        private static void Take(Mirror mirror, int slot, Vector3 eye, Camera view)
        {
            Transform glass = mirror.root.transform;
            Vector3 center = glass.position + glass.forward * GlassOffset;
            if (!Reflect(center, glass.rotation, new Vector2(mirror.width, mirror.Height), eye, view.farClipPlane, out Vector3 behind, out Matrix4x4 projection)) return;

            if (camera == null) CreateCamera();
            camera.transform.SetPositionAndRotation(behind, glass.rotation);
            camera.nearClipPlane = Mathf.Max(0.01f, Vector3.Dot(eye - center, glass.forward));
            camera.farClipPlane = Mathf.Max(view.farClipPlane, camera.nearClipPlane + 1f);
            camera.projectionMatrix = projection;
            camera.cullingMask = References.Tagger.MirrorCameraCullingMask.value;
            camera.clearFlags = view.clearFlags == CameraClearFlags.Nothing ? CameraClearFlags.Skybox : view.clearFlags;
            camera.backgroundColor = view.backgroundColor;
            camera.targetTexture = Picture(mirror, slot);
            Taking = mirror;
            try { camera.Render(); }
            finally
            {
                Taking = null;
                camera.targetTexture = null;
            }
        }

        private static RenderTexture Picture(Mirror mirror, int slot)
        {
            int tall = Resolution;
            int wide = Mathf.RoundToInt(tall / Shape);
            RenderTexture texture = mirror.pictures[slot];
            if (texture != null && texture.height == tall) return texture;

            Free(texture);
            texture = new RenderTexture(wide, tall, 24, RenderTextureFormat.RGB111110Float)
            {
                name = "iiMenu_Mirror", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, antiAliasing = tall > 1024 ? 1 : 2
            };
            return mirror.pictures[slot] = texture;
        }

        private static void CreateCamera()
        {
            camera = new GameObject("iiMenu_MirrorCamera").AddComponent<Camera>();
            camera.enabled = false;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.allowHDR = false;
            camera.useOcclusionCulling = false;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.allowXRRendering = false;
            LightingPass.skyCameras.Add(camera);
        }

        private static void OnCamera(ScriptableRenderContext context, Camera view)
        {
            if (mirrors.Count == 0 || pass == null || view.cameraType != CameraType.Game) return;
            UniversalAdditionalCameraData data = view.GetUniversalAdditionalCameraData();
            if (data != null && data.renderType == CameraRenderType.Base)
                data.scriptableRenderer?.EnqueuePass(pass);
        }

        #endregion

        private static void Free(RenderTexture texture)
        {
            if (texture == null) return;
            texture.Release();
            Object.Destroy(texture);
        }

        private static void Remove(int index)
        {
            Mirror mirror = mirrors[index];
            mirrors.RemoveAt(index);
            if (held == mirror) held = null;
            foreach (RenderTexture texture in mirror.pictures) Free(texture);
            if (mirror.root != null) Object.Destroy(mirror.root);
        }

        public static void Disable()
        {
            Application.onBeforeRender -= Render;
            RenderPipelineManager.beginCameraRendering -= OnCamera;
            hooked = false;
            while (mirrors.Count > 0) Remove(mirrors.Count - 1);
            held = null;
            stretching = false;
            if (camera != null)
            {
                LightingPass.skyCameras.Remove(camera);
                Object.Destroy(camera.gameObject);
            }
            camera = null;
            pass?.Dispose();
            pass = null;
        }
    }
}
