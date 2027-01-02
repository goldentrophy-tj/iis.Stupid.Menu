/*
 * ii's Stupid Menu  Modules/Classes/Movement/WingCloth.cs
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
using System.Collections.Generic;
using iiMenu.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace iiMenu.Modules.Classes.Movement
{
    /// <summary>The cloth between the arms and the body of a wingsuit, for you or for someone else.</summary>
    public sealed class WingCloth
    {
        private const int Along = 9, Across = 6, Side = Along * Across, Count = Side * 2;
        private const float SeenFrom = 60f;
        private static readonly Vector3 shoulder = new Vector3(0.1f, -0.03f, 0.02f), hip = new Vector3(0.1f, -0.45f, 0f);
        private static readonly Vector3 sun = new Vector3(0.35f, 0.8f, 0.5f).normalized;

        private static readonly List<WingCloth> all = new List<WingCloth>();
        private static readonly Vector3[] points = new Vector3[Count];
        private static readonly Color[] colors = new Color[Count];
        private static readonly Vector2[] uvs = new Vector2[Count];
        private static readonly int[] triangles = new int[2 * 6 * (Along - 1) * (Across - 1)];
        private static int drawnFrame;

        public readonly VRRig rig;
        private readonly GameObject holder;
        private readonly MeshRenderer renderer;
        private readonly Mesh mesh;
        private Vector3 wind;
        private bool awake;

        /// <summary>From 0 to 1, makes it shake.</summary>
        public float flutter;

        static WingCloth()
        {
            int next = 0;
            for (int i = 0; i < Count; i++)
            {
                int along = i % Side / Across, across = i % Across;
                uvs[i] = new Vector2(along / (Along - 1f), across / (Across - 1f));
                if (along == Along - 1 || across == Across - 1)
                    continue;
                foreach (int corner in new[] { 0, Across, 1, 1, Across, Across + 1 })
                    triangles[next++] = i + corner;
            }
        }

        public WingCloth(VRRig rig)
        {
            this.rig = rig;
            holder = new GameObject("WingCloth");
            holder.transform.SetParent(ToyWorld.Root, false);
            mesh = new Mesh { name = "iiMenu_WingCloth" };
            mesh.MarkDynamic();
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            Texture2D panel = Panel();
            Material material = new Material(ToyPlayer.SpriteShader) { mainTexture = panel };
            OwnedAssets.Track(holder, mesh);
            OwnedAssets.Track(holder, material);
            OwnedAssets.Track(holder, panel);
            holder.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = holder.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.enabled = false;
            if (all.Count == 0)
                Application.onBeforeRender += DrawAll;
            all.Add(this);
        }

        public void Remove()
        {
            if (!all.Remove(this))
                return;
            if (all.Count == 0)
                Application.onBeforeRender -= DrawAll;
            if (holder != null)
                Object.Destroy(holder);
        }

        // The seams run from the body to the arm, and the hem is darker
        private static Texture2D Panel()
        {
            const int size = 64;
            Texture2D made = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                float along = (i % size + 0.5f) / size, across = (i / size + 0.5f) / size;
                float seam = Mathf.Abs(Mathf.Repeat(along * 4f, 1f) - 0.5f) * 2f;
                float light = across > 0.34f && across < 0.44f ? 1f : 0.82f;
                if (seam > 0.9f)
                    light *= 0.78f;
                if (along > 0.95f || across < 0.05f || across > 0.95f)
                    light *= 0.6f;
                byte value = (byte)(light * 255f);
                pixels[i] = new Color32(value, value, value, 255);
            }
            made.SetPixels32(pixels);
            made.Apply(true, true);
            return made;
        }

        private static void DrawAll()
        {
            if (drawnFrame == Time.frameCount || References.MainCamera == null)
                return;
            drawnFrame = Time.frameCount;
            Vector3 eye = References.MainCamera.transform.position;
            foreach (WingCloth cloth in all)
                cloth.Draw(eye, cloth.rig == null ? Vector3.zero : cloth.rig == References.LocalRig ? References.Rigidbody.linearVelocity : cloth.rig.LatestVelocity(), Time.time, Time.deltaTime);
        }

        private bool Shown(Vector3 eye)
        {
            if (rig == null || !rig.gameObject.activeInHierarchy || rig.myIk == null || (rig.transform.position - eye).sqrMagnitude > SeenFrom * SeenFrom)
                return false;
            SkinnedMeshRenderer skin = rig.bodyRenderer != null ? rig.bodyRenderer.ActiveBody : null;
            return skin != null && skin.enabled && skin.gameObject.activeInHierarchy;
        }

        private void Draw(Vector3 eye, Vector3 velocity, float time, float delta)
        {
            if (renderer == null)
                return;
            bool shown = Shown(eye);
            renderer.enabled = shown;
            if (!shown)
            {
                awake = false;
                return;
            }
            GorillaIK arms = rig.myIk;
            Shape(arms.bodyBone, arms.leftLowerArm.position, arms.leftHand.position, arms.rightLowerArm.position, arms.rightHand.position, rig.playerColor, eye, velocity, time, delta);
        }

        /// <summary>Everything about where the cloth is. The body is the bone at the neck that turns with the torso.</summary>
        public void Shape(Transform body, Vector3 leftElbow, Vector3 leftHand, Vector3 rightElbow, Vector3 rightHand, Color color, Vector3 eye, Vector3 velocity, float time, float delta)
        {
            float scale = body.lossyScale.x;
            wind = awake ? Vector3.Lerp(wind, -velocity / scale, 1f - Mathf.Exp(-7f * delta)) : -velocity / scale;
            awake = true;
            Vector3 center = body.position;
            holder.transform.SetPositionAndRotation(center, Quaternion.identity);

            float blow = Mathf.Clamp01(wind.magnitude / 12f), shake = (0.006f + 0.02f * blow + 0.05f * Mathf.Clamp01(flutter)) * (0.15f + blow);
            Vector3 pull = (wind * 0.5f - Vector3.up * 1.2f - body.forward * 0.8f).normalized;
            renderer.sharedMaterial.color = Color.Lerp(color, Color.gray, 0.1f);

            for (int side = 0; side < 2; side++)
            {
                float mirror = side == 0 ? -1f : 1f;
                Vector3 top = body.TransformPoint(shoulder.x * mirror, shoulder.y, shoulder.z) - center, bottom = body.TransformPoint(hip.x * mirror, hip.y, hip.z) - center;
                Vector3 elbow = (side == 0 ? leftElbow : rightElbow) - center, hand = (side == 0 ? leftHand : rightHand) - center;
                elbow += (bottom - elbow).normalized * (0.035f * scale);
                hand += (bottom - hand).normalized * (0.03f * scale);

                int first = side * Side;
                for (int i = 0; i < Along; i++)
                {
                    float along = i / (Along - 1f);
                    Vector3 arm = along < 0.5f ? Vector3.Lerp(top, elbow, along * 2f) : Vector3.Lerp(elbow, hand, along * 2f - 1f);
                    Vector3 waist = Vector3.Lerp(top, bottom, along);
                    Vector3 span = waist - arm;
                    float length = span.magnitude, rest = 0.9f * along * scale;
                    // Cloth does not shrink, so what the arms don't stretch hangs loose
                    float loose = Mathf.Sqrt(Mathf.Max(0f, rest * rest - length * length)) * 0.4f;
                    Vector3 away = length > 0.001f ? Vector3.ProjectOnPlane(pull, span / length) : pull;
                    float bulge = loose + along * scale * 0.06f * blow;
                    for (int j = 0; j < Across; j++)
                    {
                        float across = j / (Across - 1f), middle = Mathf.Sin(across * Mathf.PI);
                        float wave = Mathf.Sin(time * 23f + along * 9f + across * 5f + side * 2f) + 0.6f * Mathf.Sin(time * 37f - along * 14f + across * 8f);
                        Vector3 point = Vector3.Lerp(arm, waist, across) - (Vector3.Lerp(arm, waist, 0.5f) - top) * (middle * along * along * 0.08f);
                        points[first + i * Across + j] = point + away * (middle * (bulge + wave * shake * along * scale));
                    }
                }
            }

            for (int i = 0; i < Count; i++)
            {
                int along = i % Side / Across, across = i % Across;
                Vector3 one = points[along < Along - 1 ? i + Across : i] - points[along > 0 ? i - Across : i];
                // All points at the shoulder are the same one
                Vector3 two = along == 0 ? points[i + Across + (across < Across - 1 ? 1 : 0)] - points[i + Across - (across > 0 ? 1 : 0)] : points[across < Across - 1 ? i + 1 : i] - points[across > 0 ? i - 1 : i];
                Vector3 normal = Vector3.Cross(one, two).normalized;
                if (Vector3.Dot(normal, eye - center - points[i]) < 0f)
                    normal = -normal;
                float light = Mathf.Lerp(0.3f, 0.9f, 0.5f + 0.5f * Vector3.Dot(normal, sun));
                colors[i] = new Color(light, light, light, 1f);
            }
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.RecalculateBounds();
        }
    }
}
