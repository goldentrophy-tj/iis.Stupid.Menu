/*
 * ii's Stupid Menu  Modules/Classes/SnowPrints.cs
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

using HarmonyLib;
using iiMenu.Core;
using iiMenu.Extensions;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Rendering;

namespace iiMenu.Modules.Classes
{
    /// <summary>Handprints where hands tap snow. All prints share one mesh with a fixed number of patches.</summary>
    public static class SnowPrints
    {
        private const int Side = 4;
        private const int PrintVertices = Side * Side;
        private const int PrintIndices = (Side - 1) * (Side - 1) * 6;
        private const int TextureSize = 128;
        private const float PrintSize = 0.22f;
        private const float Lift = 0.004f;
        private const float MaxDistance = 25f;
        private const float SnowfallSpeed = 3f;

        public static readonly float[] FadeTimes = { 10f, 30f, 60f, 180f, 600f, float.PositiveInfinity };
        public static readonly int[] Amounts = { 32, 64, 128, 256 };

        public static float FadeTime = 60f;
        public static bool OtherPlayers = true;
        private static int amount = 128;

        private struct Print
        {
            public Transform ground;
            public float age;
            public bool alive;
        }

        private static readonly Regex SnowMaterial = new Regex("pitgroundwinter|whitesnow|snowpile|snowcovered|cliffwalk_snow", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Dictionary<Material, bool> materials = new Dictionary<Material, bool>();
        private static readonly HashSet<int> snowIndexes = new HashSet<int>();

        private static bool enabled;
        private static GameObject holder;
        private static Mesh mesh;
        private static Print[] prints;
        private static Vector3[] vertices;
        private static Color32[] colors;
        private static int next;
        private static bool dirty;
        private static float nextFade, nextCheck, light = 1f;
        private static bool snowing;
        private static GameObject snowfall;

        public static void SetAmount(int value)
        {
            amount = value;
            if (enabled) Clear();
        }

        public static void Enable() => enabled = true;

        public static void Disable()
        {
            enabled = false;
            Clear();
            materials.Clear();
            snowIndexes.Clear();
        }

        private static void Clear()
        {
            if (holder != null) Object.Destroy(holder);
            holder = null;
            prints = null;
        }

        private static void Build()
        {
            holder = new GameObject("iiMenu_Handprints");
            prints = new Print[amount];
            vertices = new Vector3[amount * PrintVertices];
            colors = new Color32[vertices.Length];
            next = 0;

            Vector2[] uvs = new Vector2[vertices.Length];
            int[] triangles = new int[amount * PrintIndices];
            int index = 0;
            for (int print = 0; print < amount; print++)
            {
                int first = print * PrintVertices;
                for (int i = 0; i < PrintVertices; i++)
                    uvs[first + i] = new Vector2(i % Side, i / Side) / (Side - 1f);
                for (int y = 0; y < Side - 1; y++)
                    for (int x = 0; x < Side - 1; x++)
                    {
                        int corner = first + y * Side + x;
                        triangles[index++] = corner;
                        triangles[index++] = corner + Side;
                        triangles[index++] = corner + 1;
                        triangles[index++] = corner + 1;
                        triangles[index++] = corner + Side;
                        triangles[index++] = corner + Side + 1;
                    }
            }

            mesh = new Mesh { vertices = vertices, uv = uvs, colors32 = colors, triangles = triangles, bounds = new Bounds(Vector3.zero, Vector3.one * 20000f) };
            mesh.MarkDynamic();
            Texture2D texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            texture.SetPixels32(Shape(TextureSize));
            texture.Apply(true, true);
            Material material = new Material(GameObj.FindShader("UI/Default")) { mainTexture = texture };
            material.SetInt("unity_GUIZTestMode", (int)CompareFunction.LessEqual);

            holder.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = holder.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            OwnedAssets.Track(holder, mesh);
            OwnedAssets.Track(holder, texture);
            OwnedAssets.Track(holder, material);
        }

        #region Shape

        private static float Capsule(Vector2 point, Vector2 from, Vector2 to, float radius)
        {
            Vector2 line = to - from;
            float along = Mathf.Clamp01(Vector2.Dot(point - from, line) / line.sqrMagnitude);
            return (point - from - line * along).magnitude - radius;
        }

        private static float Join(float a, float b, float soft)
        {
            float mix = Mathf.Max(soft - Mathf.Abs(a - b), 0f) / soft;
            return Mathf.Min(a, b) - mix * mix * soft * 0.25f;
        }

        // A right hand seen from above: palm, two thick fingers and a thumb. Negative is inside.
        private static float Hand(Vector2 point)
        {
            float palm = Capsule(point, new Vector2(-0.04f, -0.42f), new Vector2(0.08f, -0.3f), 0.3f);
            float fingers = Mathf.Min(Capsule(point, new Vector2(-0.1f, 0f), new Vector2(-0.17f, 0.6f), 0.13f), Capsule(point, new Vector2(0.21f, -0.02f), new Vector2(0.25f, 0.55f), 0.13f));
            float thumb = Capsule(point, new Vector2(-0.22f, -0.35f), new Vector2(-0.58f, 0.03f), 0.12f);
            return Join(Join(palm, fingers, 0.12f), thumb, 0.12f);
        }

        /// <summary>Dark where the snow is pushed down, darkest along the wall, with a pale ridge of pushed up snow around it.</summary>
        public static Color32[] Shape(int size)
        {
            Color32[] pixels = new Color32[size * size];
            Vector2 sun = new Vector2(-0.6f, 0.8f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 point = new Vector2(x + 0.5f, y + 0.5f) / size * 2f - Vector2.one;
                    float distance = Hand(point);
                    Vector2 slope = new Vector2(Hand(point + new Vector2(0.01f, 0f)) - distance, Hand(point + new Vector2(0f, 0.01f)) - distance).normalized;
                    float facing = Vector2.Dot(slope, sun);

                    float inside = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, -0.05f, distance));
                    float wall = Mathf.Exp(-Mathf.Pow((distance + 0.04f) / 0.05f, 2f));
                    float ridge = Mathf.Exp(-Mathf.Pow((distance - 0.06f) / 0.04f, 2f));

                    float dark = Mathf.Clamp01(inside * 0.3f + wall * (0.28f + 0.18f * facing));
                    float pale = ridge * (0.4f - 0.2f * facing) * (1f - inside);
                    float alpha = dark + pale;
                    float white = alpha > 0.001f ? pale / alpha : 0f;
                    float edge = Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(point.x), Mathf.Abs(point.y))) * 12f);
                    pixels[y * size + x] = new Color32((byte)Mathf.Lerp(52f, 255f, white), (byte)Mathf.Lerp(70f, 255f, white), (byte)Mathf.Lerp(104f, 255f, white), (byte)(alpha * edge * 255f));
                }
            return pixels;
        }

        #endregion

        public static void OnHandTap(VRRig rig, int surface, bool left, Vector3 position, Vector3 toGround)
        {
            if (!enabled || rig == null || References.Player == null || References.MainCamera == null) return;
            if (!rig.isOfflineVRRig && !OtherPlayers) return;
            if ((position - References.MainCamera.transform.position).sqrMagnitude > MaxDistance * MaxDistance || toGround.sqrMagnitude < 0.5f) return;

            float scale = rig.scaleFactor;
            int mask = References.Player.locomotionEnabledLayers;
            if (!Physics.Raycast(position - toGround * (0.2f * scale), toGround, out RaycastHit hit, 0.5f * scale, mask, QueryTriggerInteraction.Ignore)) return;
            if (!IsSnow(surface) && !IsSnow(hit.collider)) return;

            Transform hand = left ? rig.leftHandTransform : rig.rightHandTransform;
            Transform knuckle = left ? rig.leftMiddle.fingerBone1 : rig.rightMiddle.fingerBone1;
            if (hand == null) return;
            Vector3 fingers = Vector3.ProjectOnPlane(knuckle != null ? knuckle.position - hand.position : hand.up, hit.normal);
            if (fingers.sqrMagnitude < 0.00001f) fingers = Vector3.ProjectOnPlane(rig.transform.forward, hit.normal);
            if (fingers.sqrMagnitude < 0.00001f) return;

            Stamp(hit, fingers.normalized, left, PrintSize * scale, mask);
        }

        private static void Stamp(RaycastHit hit, Vector3 up, bool left, float size, int mask)
        {
            if (holder == null) Build();
            Vector3 right = Vector3.Cross(hit.normal, up) * (left ? -1f : 1f);
            float room = size * 0.35f;
            int first = next * PrintVertices;
            for (int i = 0; i < PrintVertices; i++)
            {
                float x = i % Side / (Side - 1f) - 0.5f, y = i / Side / (Side - 1f) - 0.5f;
                Vector3 point = hit.point + (right * x + up * y) * size;
                // Snow is uneven, so every corner looks for the ground under it
                if (Physics.Raycast(point + hit.normal * room, -hit.normal, out RaycastHit ground, room * 2f, mask, QueryTriggerInteraction.Ignore) && ground.collider == hit.collider)
                    point = ground.point;
                vertices[first + i] = point + hit.normal * Lift;
            }
            prints[next] = new Print { ground = hit.collider.transform, alive = true };
            Paint(next);
            next = (next + 1) % prints.Length;
            dirty = true;
        }

        private static bool IsSnow(int surface)
        {
            if (snowIndexes.Count == 0)
            {
                List<GorillaLocomotion.GTPlayer.MaterialData> list = References.Player.materialData;
                for (int i = 0; i < list.Count; i++)
                    if (list[i].matName != "growingsnowball" && list[i].audio != null && list[i].audio.name.StartsWith("snowstep")) snowIndexes.Add(i);
                snowIndexes.Add(-1);
            }
            return surface >= 0 && snowIndexes.Contains(surface);
        }

        private static bool IsSnow(Collider collider)
        {
            if (!collider.TryGetComponent(out Renderer renderer) || renderer.sharedMaterial == null) return false;
            Material material = renderer.sharedMaterial;
            if (materials.TryGetValue(material, out bool snow)) return snow;
            if (materials.Count > 512) materials.Clear();
            return materials[material] = SnowMaterial.IsMatch(material.name);
        }

        private static void Paint(int index)
        {
            float left = 1f - prints[index].age;
            byte strength = (byte)(prints[index].alive ? Mathf.Clamp01(left * 1.6f) * 255f : 0f);
            byte tint = (byte)(light * 255f);
            Color32 color = new Color32(tint, tint, tint, strength);
            int first = index * PrintVertices;
            for (int i = 0; i < PrintVertices; i++) colors[first + i] = color;
        }

        public static void Update()
        {
            if (prints == null) return;
            if (holder == null)
            {
                prints = null;
                return;
            }

            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + 2f;
                snowing = Snowing();
                string time = BetterDayNightManager.instance != null ? BetterDayNightManager.instance.currentTimeOfDay ?? "" : "";
                light = time.IndexOf("night", System.StringComparison.OrdinalIgnoreCase) >= 0 ? 0.45f : 1f;
            }

            if (Time.time >= nextFade)
            {
                float passed = Mathf.Min(Time.time - nextFade + 0.1f, 1f);
                nextFade = Time.time + 0.1f;
                // Prints that never fade still fill up while it snows
                float speed = float.IsInfinity(FadeTime) ? snowing ? SnowfallSpeed / 600f : 0f : (snowing ? SnowfallSpeed : 1f) / FadeTime;
                bool any = false;
                for (int i = 0; i < prints.Length; i++)
                {
                    if (!prints[i].alive) continue;
                    any = true;
                    prints[i].age += passed * speed;
                    if (prints[i].age >= 1f || prints[i].ground == null || !prints[i].ground.gameObject.activeInHierarchy)
                        prints[i].alive = false;
                    Paint(i);
                }
                if (any) mesh.colors32 = colors;
            }

            if (!dirty) return;
            dirty = false;
            mesh.SetVertices(vertices);
            mesh.colors32 = colors;
        }

        private static bool Snowing()
        {
            if (snowfall == null)
            {
                Transform found = GameObj.GetObject("Environment Objects/LocalObjects_Prefab/Forest/Environment/WeatherDayNight")?.transform.Find("snow/snow partic");
                snowfall = found != null ? found.gameObject : null;
            }
            return snowfall != null && snowfall.activeInHierarchy;
        }
    }

    [HarmonyPatch(typeof(VRRig), "SetHandEffectData")]
    public class SnowPrintsHandTap
    {
        public static void Postfix(VRRig __instance, HandEffectContext effectContext, int audioClipIndex, bool isDownTap, bool isLeftHand, Vector3 dirFromHitToHand)
        {
            if (isDownTap)
                SnowPrints.OnHandTap(__instance, audioClipIndex, isLeftHand, effectContext.position, dirFromHitToHand);
        }
    }
}
