/*
 * ii's Stupid Menu  Modules/Classes/Camera/HeadsetFov.cs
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
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace iiMenu.Modules.Classes.Cameras
{
    /// <summary>Fills the headset's lenses with a wider or narrower view. 90 degrees is the normal picture.</summary>
    public static class HeadsetFov
    {
        private const float MinFov = 30f, MaxFov = 130f;

        public static float strength = 1f;
        public static float darkness;

        // The natural log of how much wider than normal the view is, so zooming in and out feel the same
        private static float zoom;
        private static bool hooked;
        private static Mesh edge;
        private static Material edgeMaterial;

        /// <summary>Eases the headset toward a field of view in degrees. Call it every frame.</summary>
        public static void Show(float fov)
        {
            float target = Mathf.Log(Mathf.Tan(Mathf.Clamp(fov, MinFov, MaxFov) * 0.5f * Mathf.Deg2Rad)) * strength;
            if (Mathf.Abs(target) < 0.001f) target = 0f;
            zoom = Mathf.Abs(zoom - target) < 0.001f ? target : Mathf.Lerp(zoom, target, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
            Hook(zoom != 0f);
        }

        public static void Hide()
        {
            zoom = 0f;
            Hook(false);
            if (edge == null) return;
            Object.Destroy(edge);
            Object.Destroy(edgeMaterial);
            edge = null;
        }

        private static void Hook(bool on)
        {
            if (hooked == on) return;
            hooked = on;
            if (on)
            {
                XRSystem.SetLayoutOverride(Override);
                RenderPipelineManager.beginCameraRendering += DarkenEdges;
            }
            else
            {
                XRSystem.SetLayoutOverride(null);
                RenderPipelineManager.beginCameraRendering -= DarkenEdges;
            }
        }

        // URP calls this each time it has read the eyes from the headset, before anything uses them
        private static void Override(XRLayout layout, Camera camera)
        {
            float scale = Mathf.Exp(zoom);
            foreach ((Camera _, XRPass pass) in layout.GetActivePasses())
            {
                // shortcut: only single pass headsets, add one eye per pass if the game ever stops using it
                if (pass.viewCount != 2) continue;

                Quaternion toHead = HalfCant(pass.GetViewMatrix(0), pass.GetViewMatrix(1));
                SetProjection(pass, 0, Scale(pass.GetProjMatrix(0), toHead, scale));
                SetProjection(pass, 1, Scale(pass.GetProjMatrix(1), Quaternion.Inverse(toHead), scale));
                pass.AssignCullingParams(pass.cullingPassId, Cull(pass.cullingParams, scale));
            }
        }

        private static void SetProjection(XRPass pass, int eye, Matrix4x4 projection) =>
            pass.AssignView(eye, new XRView(projection, pass.GetViewMatrix(eye), pass.GetPrevViewMatrix(eye), pass.GetPrevViewValid(eye),
                pass.GetViewport(eye), pass.GetOcclusionMesh(eye), pass.GetVisibleMesh(eye), pass.GetTextureArraySlice(eye)));

        /// <summary>The turn from the left eye's direction to straight ahead, which is halfway to the right eye's.</summary>
        public static Quaternion HalfCant(Matrix4x4 left, Matrix4x4 right) =>
            Quaternion.Slerp(Quaternion.identity, (right * left.inverse).rotation, 0.5f);

        /// <summary>Scales what an eye sees around straight ahead of the head, so far away things stay in the same place for both eyes.</summary>
        public static Matrix4x4 Scale(Matrix4x4 projection, Quaternion toHead, float scale) =>
            projection * Matrix4x4.Rotate(Quaternion.Inverse(toHead)) * Matrix4x4.Scale(new Vector3(1f / scale, 1f / scale, 1f)) * Matrix4x4.Rotate(toHead);

        private static readonly Plane[] planes = new Plane[6];

        public static ScriptableCullingParameters Cull(ScriptableCullingParameters culling, float scale)
        {
            if (scale <= 1f)
            {
                // The normal view already covers a narrower one, only the detail has to go up
                LODParameters lod = culling.lodParameters;
                lod.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(scale * Mathf.Tan(lod.fieldOfView * 0.5f * Mathf.Deg2Rad));
                culling.lodParameters = lod;
                return culling;
            }

            culling.stereoProjectionMatrix = Scale(culling.stereoProjectionMatrix, Quaternion.identity, scale);
            culling.cullingMatrix = culling.stereoProjectionMatrix * culling.stereoViewMatrix;
            GeometryUtility.CalculateFrustumPlanes(culling.cullingMatrix, planes);
            for (int i = 0; i < planes.Length; i++)
                culling.SetCullingPlane(i, planes[i]);
            return culling;
        }

        private static void DarkenEdges(ScriptableRenderContext context, Camera camera)
        {
            if (darkness <= 0f || camera != References.MainCamera || !camera.stereoEnabled) return;
            if (edge == null)
            {
                edge = Ring(0.55f, 1.15f, 4f);
                edgeMaterial = RingMaterial();
            }

            edgeMaterial.color = new Color(0f, 0f, 0f, darkness * Mathf.Clamp01(Mathf.Abs(zoom) * 3f));
            float distance = camera.farClipPlane * 0.5f, width = distance * Mathf.Exp(zoom);
            Graphics.DrawMesh(edge, Matrix4x4.TRS(camera.transform.position, camera.transform.rotation, new Vector3(width, width, distance)),
                edgeMaterial, 0, camera, 0, null, ShadowCastingMode.Off, false);
        }

        /// <summary>A ring one meter away that is clear at the inner radius, black from the outer one and ends at the last.</summary>
        public static Mesh Ring(float inner, float outer, float end)
        {
            const int sides = 48, rings = 8;
            Vector3[] vertices = new Vector3[sides * rings];
            Color32[] colors = new Color32[vertices.Length];
            int[] triangles = new int[sides * (rings - 1) * 6];

            for (int ring = 0; ring < rings; ring++)
            {
                float blend = Mathf.Min(1f, ring / (rings - 2f));
                float radius = ring == rings - 1 ? end : Mathf.Lerp(inner, outer, blend);
                for (int side = 0; side < sides; side++)
                {
                    int i = ring * sides + side;
                    float angle = side * Mathf.PI * 2f / sides;
                    vertices[i] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 1f);
                    colors[i] = new Color32(255, 255, 255, (byte)(255f * Mathf.SmoothStep(0f, 1f, blend)));
                    if (ring == rings - 1) continue;

                    int next = ring * sides + (side + 1) % sides, t = i * 6;
                    triangles[t] = i;
                    triangles[t + 1] = triangles[t + 4] = i + sides;
                    triangles[t + 2] = triangles[t + 3] = next;
                    triangles[t + 5] = next + sides;
                }
            }

            return new Mesh { hideFlags = HideFlags.HideAndDontSave, vertices = vertices, colors32 = colors, triangles = triangles };
        }

        public static Material RingMaterial()
        {
            Material material = new Material(GameObj.FindShader("UI/Default")) { hideFlags = HideFlags.HideAndDontSave, renderQueue = 5000 };
            material.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            return material;
        }
    }
}
