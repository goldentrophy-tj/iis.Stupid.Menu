/*
 * ii's Stupid Menu  Modules/Classes/Anime/AnimeArt.cs
 * A mod menu for Gorilla Tag with over 1000+ mods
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
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Anime
{
    /// <summary>Pictures and shapes drawn in code for the anime mods.</summary>
    public static class AnimeArt
    {
        private static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        public static Color Rgb(int r, int g, int b, float a = 1f) => new Color(r / 255f, g / 255f, b / 255f, a);

        public static void Free()
        {
            NoTint();
            RenderPipelineManager.beginCameraRendering -= TurnAll;
            turned.Clear();
            foreach (Material material in materials.Values)
                Object.Destroy(material);
            foreach (Texture2D picture in pictures.Values)
                Object.Destroy(picture);
            materials.Clear();
            pictures.Clear();
        }

        #region Pictures

        private static Texture2D Paint(string name, int width, int height, Func<float, float, Color> at)
        {
            if (pictures.TryGetValue(name, out Texture2D picture) && picture != null)
                return picture;
            picture = new Texture2D(width, height, TextureFormat.RGBA32, true) { name = "iiMenu_" + name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            Color32[] pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = at((x + 0.5f) / width * 2f - 1f, (y + 0.5f) / height * 2f - 1f);
            picture.SetPixels32(pixels);
            picture.Apply(true, true);
            return pictures[name] = picture;
        }

        private static Material Of(string name, bool additive, Func<Texture2D> picture)
        {
            if (materials.TryGetValue(name, out Material material) && material != null)
                return material;
            return materials[name] = ToyKit.Blended(picture(), additive);
        }

        private static float Smooth(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        private static Color Ramp(float at, params (float at, Color color)[] stops)
        {
            for (int i = 1; i < stops.Length; i++)
                if (at <= stops[i].at)
                    return Color.Lerp(stops[i - 1].color, stops[i].color, Mathf.InverseLerp(stops[i - 1].at, stops[i].at, at));
            return stops[stops.Length - 1].color;
        }

        // Thin curved strands inside a ball, bent around it so they look like they lie on a sphere
        private static Texture2D Strands(string name, int arms, float twist, float thin) => Paint(name, 256, 256, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            if (r > 0.97f)
                return new Color(1f, 1f, 1f, 0f);
            float depth = Mathf.Asin(r) / 1.5708f, turn = Mathf.Atan2(y, x), line = 0f;
            for (int i = 0; i < 3; i++)
            {
                float wave = Mathf.Sin(turn * (arms + i) + depth * twist * (i + 2) * 0.5f + i * 2.1f + Mathf.Sin(depth * 9f + i) * 0.7f);
                line = Mathf.Max(line, Mathf.Pow(Mathf.Abs(wave), thin) * (0.6f + 0.4f * Mathf.Sin(turn * (i + 1) + i * 1.7f)));
            }
            return new Color(1f, 1f, 1f, Mathf.Clamp01(line) * Smooth(0.97f, 0.86f, r) * Smooth(0.05f, 0.3f, r));
        });

        private static Texture2D Rays(string name, int count, float seed) => Paint(name, 256, 256, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y), turn = Mathf.Repeat(Mathf.Atan2(y, x) / (Mathf.PI * 2f), 1f) * count;
            int ray = Mathf.FloorToInt(turn);
            float tip = 0.45f + 0.55f * Mathf.Repeat(Mathf.Sin(ray * 12.9898f + seed) * 43758.55f, 1f), across = Mathf.Abs(turn - ray - 0.5f) * 2f;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(1f - r / tip) * Smooth(1f - r * 0.35f, 0.1f, across));
        });

        private static Texture2D Ring => Paint("ring", 256, 256, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y), turn = Mathf.Atan2(y, x), rag = Mathf.Sin(turn * 23f) * 0.02f + Mathf.Sin(turn * 41f + 1f) * 0.015f;
            return new Color(1f, 1f, 1f, Smooth(0.45f, 0.93f + rag, r) * Smooth(0.98f, 0.94f + rag * 0.5f, r));
        });

        // Black splashes with a white middle, the drawing that shows for a moment when a punch lands
        private static Texture2D Splash => Paint("splash", 256, 256, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y), turn = Mathf.Atan2(y, x);
            float edge = 0.55f + 0.16f * Mathf.Sin(turn * 7f + 1f) + 0.12f * Mathf.Sin(turn * 17f) + 0.09f * Mathf.Sin(turn * 31f + 2f), inner = edge * 0.55f;
            return r < inner ? Color.white : r < edge ? Color.black : r < edge + 0.05f ? Color.white : Color.clear;
        });

        // Bands across the ribbon: ink, navy, blue, sky and foam, with thin wavy lines between them
        private static Texture2D Wave
        {
            get
            {
                Texture2D made = Paint("wave", 512, 128, (x, y) =>
                {
                    float along = (x + 1f) * Mathf.PI, v = y + 0.06f * Mathf.Sin(along * 2f) + 0.035f * Mathf.Sin(along * 5f + 1f), side = Mathf.Abs(y);
                    if (side > 0.93f)
                        return Color.clear;
                    if (side > 0.84f)
                        return Rgb(8, 10, 26);
                    foreach (float line in new[] { -0.62f, -0.2f, 0.16f, 0.52f })
                        if (Mathf.Abs(v - line) < 0.026f + 0.016f * Mathf.Sin(along * 3f + line * 9f))
                            return Rgb(244, 252, 255);
                    return v < -0.62f ? Rgb(12, 24, 93) : v < -0.2f ? Rgb(36, 66, 157) : v < 0.16f ? Rgb(52, 138, 221) : v < 0.52f ? Rgb(116, 218, 245) : Rgb(36, 66, 157);
                });
                made.wrapModeU = TextureWrapMode.Repeat;
                return made;
            }
        }

        // One curl of foam in the style of the woodblock prints: a white hook with an ink outline
        private static Texture2D Foam => Paint("foam", 256, 256, (x, y) =>
        {
            float best = 9f;
            for (int i = 0; i < 26; i++)
            {
                float t = i / 25f, turn = -0.6f + t * 5.2f, far = Mathf.Lerp(0.62f, 0.12f, t);
                best = Mathf.Min(best, Vector2.Distance(new Vector2(x, y), new Vector2(Mathf.Cos(turn) * far, Mathf.Sin(turn) * far)) - Mathf.Lerp(0.2f, 0.075f, t));
            }
            for (int i = 0; i < 6; i++)
            {
                float turn = -0.5f + i * 0.52f;
                best = Mathf.Min(best, Vector2.Distance(new Vector2(x, y), new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * 0.76f) - 0.1f);
            }
            return best > 0.07f ? Color.clear : best > 0f ? Rgb(8, 10, 26) : best > -0.045f ? Rgb(116, 218, 245) : Color.white;
        });

        private static float Bar(Vector2 at, Vector2 from, Vector2 to, float half)
        {
            Vector2 line = to - from, off = at - from;
            float along = Mathf.Clamp(Vector2.Dot(off, line) / line.sqrMagnitude, 0f, 1f);
            Vector2 near = off - line * along, way = line.normalized;
            return Mathf.Max(Mathf.Abs(Vector2.Dot(near, way)), Mathf.Abs(near.x * way.y - near.y * way.x)) - half;
        }

        private static Texture2D GoPicture => Paint("go", 256, 256, (x, y) =>
        {
            Vector2 at = new Vector2(x - y * 0.16f, y - x * 0.1f) * 1.12f;
            float shape = Mathf.Min(Bar(at, new Vector2(-0.6f, 0.36f), new Vector2(0.3f, 0.36f), 0.135f), Bar(at, new Vector2(0.3f, 0.36f), new Vector2(0.24f, -0.52f), 0.135f));
            shape = Mathf.Min(shape, Bar(at, new Vector2(-0.66f, -0.52f), new Vector2(0.42f, -0.52f), 0.135f));
            shape = Mathf.Min(shape, Bar(at, new Vector2(0.52f, 0.78f), new Vector2(0.6f, 0.5f), 0.075f));
            shape = Mathf.Min(shape, Bar(at, new Vector2(0.76f, 0.82f), new Vector2(0.84f, 0.54f), 0.075f));
            return shape < 0f ? Color.Lerp(Rgb(214, 62, 190), Rgb(226, 170, 246), Smooth(-0.5f, 0.6f, at.y + at.x * 0.3f)) : shape < 0.075f ? Rgb(16, 6, 22) : shape < 0.105f ? Rgb(176, 96, 232) : Color.clear;
        });

        public static Material Go => Of("go", false, () => GoPicture);
        public static Material Horizon => Of("horizon", true, () => Paint("horizon", 256, 256, (x, y) =>
        {
            float far = Mathf.Sqrt(x * x + y * y), away = far - 0.6f;
            float light = away < 0f ? Mathf.Exp(away * 60f) : Mathf.Exp(-away * 26f) + 0.4f * Mathf.Exp(-away * 9f) + 0.35f * Mathf.Exp(-Mathf.Pow((far - 0.8f) * 45f, 2f));
            return new Color(0.86f, 0.88f, 1f, Mathf.Clamp01(light) * Mathf.Clamp01((1f - far) * 8f));
        }));
        public static Material FoamCurl => Of("foam", false, () => Foam);
        public static Material WaveBand => Of("wave", false, () => Wave);
        public const int OverTint = (int)RenderQueue.Transparent + 500;

        public static Material EyeGlow
        {
            get
            {
                Material material = Of("eyes", true, () => ToyKit.Dot);
                material.color = Rgb(200, 10, 16, 0.55f);
                material.renderQueue = OverTint - 1;
                return material;
            }
        }

        public static Material SplashInk => Of("splash", false, () => Splash);

        private static Color Clear(Color color) => new Color(color.r, color.g, color.b, 0f);

        #endregion

        #region Facing

        private sealed class Turned
        {
            public Transform transform;
            public float roll;
        }

        private static readonly List<Turned> turned = new List<Turned>();

        /// <summary>Turns a flat picture to every camera that draws it, so mirrors and spectator cameras see it right too.</summary>
        public static void Face(Transform picture, float roll)
        {
            foreach (Turned one in turned)
                if (one.transform == picture)
                {
                    one.roll = roll;
                    return;
                }
            if (turned.Count == 0)
                RenderPipelineManager.beginCameraRendering += TurnAll;
            turned.Add(new Turned { transform = picture, roll = roll });
        }

        private static void TurnAll(ScriptableRenderContext context, UnityEngine.Camera camera)
        {
            Transform eye = camera.transform;
            Vector3 from = eye.position, up = eye.up;
            for (int i = turned.Count - 1; i >= 0; i--)
            {
                Transform picture = turned[i].transform;
                if (picture == null)
                    turned.RemoveAt(i);
                else
                    picture.rotation = Quaternion.LookRotation(picture.position - from, up) * Quaternion.Euler(0f, 0f, turned[i].roll);
            }
            if (turned.Count == 0)
                RenderPipelineManager.beginCameraRendering -= TurnAll;
        }

        #endregion

        #region Energy balls

        public sealed class Style
        {
            public string name;
            public Color core = Color.white, mid, edge, halo, strand = Color.white;
            public float coreSize = 0.35f, haloSize = 2.4f, spin = 160f, strandAlpha = 0.8f, raySize;
            public int arms = 5, arcs;
            public Color arc;
        }

        public static readonly Style Rasengan = new Style { name = "rasengan", core = Rgb(240, 253, 255), mid = Rgb(172, 226, 252), edge = Rgb(112, 176, 236), halo = Rgb(150, 205, 255, 0.5f), coreSize = 0.22f, haloSize = 1.9f, spin = 620f, arms = 6, strandAlpha = 0.95f };
        public static readonly Style Spirit = new Style { name = "spirit", core = Rgb(250, 255, 255), mid = Rgb(206, 245, 243), edge = Rgb(84, 206, 226), halo = Rgb(110, 225, 240, 0.55f), coreSize = 0.55f, haloSize = 1.75f, spin = 14f, strandAlpha = 0.28f, raySize = 1.7f };
        public static readonly Style BlueBall = new Style { name = "blue", core = Rgb(236, 248, 255), mid = Rgb(60, 140, 255), edge = Rgb(14, 34, 170), halo = Rgb(40, 110, 255, 0.75f), coreSize = 0.2f, spin = -300f, arms = 4, strand = Rgb(150, 205, 255), strandAlpha = 0.6f };
        public static readonly Style RedBall = new Style { name = "red", core = Rgb(255, 240, 230), mid = Rgb(255, 58, 44), edge = Rgb(150, 0, 18), halo = Rgb(255, 40, 30, 0.75f), coreSize = 0.24f, spin = 340f, arms = 4, strand = Rgb(255, 176, 150), strandAlpha = 0.6f, raySize = 1.9f };
        public static readonly Style PurpleBall = new Style { name = "purple", core = Rgb(253, 250, 254), mid = Rgb(226, 79, 232), edge = Rgb(96, 0, 200), halo = Rgb(140, 1, 239, 0.85f), coreSize = 0.5f, haloSize = 2.8f, spin = 220f, strand = Rgb(246, 196, 255), strandAlpha = 0.6f, arcs = 5, arc = Rgb(176, 150, 255), raySize = 2.1f };
        public static readonly Style Lightning = new Style { name = "chidori", core = Color.white, mid = Rgb(214, 242, 255), edge = Rgb(94, 179, 235), halo = Rgb(94, 179, 235, 0.8f), coreSize = 0.6f, haloSize = 3.4f, spin = 500f, strandAlpha = 0.3f, arcs = 9, arc = Rgb(110, 190, 245), raySize = 3f };
        public static readonly Style Rose = new Style { name = "rose", core = Color.white, mid = Rgb(255, 150, 246), edge = Rgb(180, 11, 171), halo = Rgb(200, 30, 210, 0.85f), coreSize = 0.5f, haloSize = 2.8f, spin = 120f, strandAlpha = 0.3f, arcs = 3, arc = Rgb(236, 90, 240), raySize = 3.4f };
        public static readonly Style Special = new Style { name = "special", core = Rgb(255, 255, 214), mid = Rgb(255, 226, 40), edge = Rgb(240, 140, 60), halo = Rgb(224, 70, 170, 0.75f), coreSize = 0.4f, haloSize = 2.8f, spin = 260f, strandAlpha = 0.25f, raySize = 3.6f };

        /// <summary>A ball of energy that always looks round. Diameter 1 before scaling.</summary>
        public sealed class Orb
        {
            private readonly Style style;
            private readonly Transform[] layers;
            private readonly float[] sizes;
            private readonly Bolts bolts;
            private readonly Transform holder;

            public Orb(Transform parent, Style style)
            {
                this.style = style;
                holder = parent;
                List<Transform> made = new List<Transform>();
                List<float> size = new List<float>();
                void Layer(string name, Material material, float scale)
                {
                    MeshRenderer renderer = ToyKit.Quad(name, parent, material);
                    renderer.sortingOrder = made.Count;
                    made.Add(renderer.transform);
                    size.Add(scale);
                }

                Material halo = Of(style.name + "halo", true, () => ToyKit.Dot);
                halo.color = style.halo;
                Layer("Halo", halo, style.haloSize);
                Material strands = Of(style.name + "strands", false, () => Strands("strands" + style.arms, style.arms, 7f, 9f));
                strands.color = new Color(style.strand.r, style.strand.g, style.strand.b, style.strandAlpha);
                Layer("Body", Of(style.name + "body", false, () => Paint(style.name + "body", 256, 256, (x, y) =>
                {
                    float r = Mathf.Sqrt(x * x + y * y);
                    Color color = Ramp(r, (0f, style.core), (style.coreSize, style.core), (Mathf.Lerp(style.coreSize, 1f, 0.45f), style.mid), (0.9f, style.edge), (0.95f, Color.Lerp(style.edge, Color.white, 0.75f)), (1f, Color.Lerp(style.edge, Color.white, 0.75f)));
                    color.a = Smooth(1f, 0.95f, r) * Mathf.Lerp(1f, 0.9f, r);
                    return color;
                })), 1f);
                Layer("StrandsA", strands, 0.97f);
                Layer("StrandsB", strands, -0.97f);
                Material core = Of(style.name + "core", true, () => ToyKit.Dot);
                core.color = Color.Lerp(style.core, style.mid, 0.4f) * new Color(1f, 1f, 1f, 0.55f);
                Layer("Core", core, style.coreSize * 1.5f + 0.1f);
                if (style.raySize > 0f)
                {
                    Material rays = Of(style.name + "rays", true, () => Rays("rays", 26, 3f));
                    rays.color = Color.Lerp(style.mid, style.halo, 0.3f);
                    Layer("Rays", rays, style.raySize);
                }
                layers = made.ToArray();
                sizes = size.ToArray();
                if (style.arcs > 0)
                    bolts = new Bolts(parent, style.arcs, Color.white, style.arc);
            }

            public void Show(float age)
            {
                for (int i = 0; i < layers.Length; i++)
                {
                    float turn = i == 2 ? age * style.spin : i == 3 ? age * style.spin * 0.7f + 40f : i == 5 ? age * -30f : 0f;
                    float pulse = i == 0 ? 1f + 0.06f * Mathf.Sin(age * 9f) : i == 5 ? 1f + 0.12f * Mathf.Sin(age * 13f) : 1f;
                    Face(layers[i], turn);
                    layers[i].localScale = new Vector3(sizes[i] * pulse, Mathf.Abs(sizes[i]) * pulse, 1f);
                }
                bolts?.Strike(age, holder.position, 0.4f * holder.lossyScale.x, 1.5f * holder.lossyScale.x);
            }
        }

        /// <summary>Lightning that keeps jumping around a point.</summary>
        public sealed class Bolts
        {
            private const int Steps = 7;
            private readonly LineRenderer[] cores, rims;
            private readonly float[] until;
            private readonly Vector3[] points = new Vector3[Steps];

            public Bolts(Transform parent, int count, Color core, Color rim)
            {
                cores = new LineRenderer[count];
                rims = new LineRenderer[count];
                until = new float[count];
                for (int i = 0; i < count; i++)
                {
                    rims[i] = Line(parent, rim, 8);
                    cores[i] = Line(parent, core, 9);
                }
            }

            private static LineRenderer Line(Transform parent, Color color, int order)
            {
                GameObject holder = new GameObject("Bolt");
                holder.transform.SetParent(parent, false);
                LineRenderer line = holder.AddComponent<LineRenderer>();
                line.sharedMaterial = AnimeFx.LineMaterial;
                line.useWorldSpace = true;
                line.positionCount = Steps;
                line.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.15f);
                line.startColor = line.endColor = color;
                line.sortingOrder = order;
                line.shadowCastingMode = ShadowCastingMode.Off;
                return line;
            }

            public void Strike(float age, Vector3 center, float inner, float outer)
            {
                for (int i = 0; i < cores.Length; i++)
                {
                    if (age < until[i])
                        continue;
                    until[i] = age + Random.Range(0.04f, 0.13f);
                    Vector3 way = Random.onUnitSphere;
                    Vector3 from = center + way * (inner * 0.6f), to = center + Vector3.Slerp(way, Random.onUnitSphere, 0.25f) * Random.Range(inner + (outer - inner) * 0.35f, outer);
                    float wild = Vector3.Distance(from, to) * 0.14f;
                    for (int step = 0; step < Steps; step++)
                        points[step] = Vector3.Lerp(from, to, step / (Steps - 1f)) + (step == 0 ? Vector3.zero : Random.insideUnitSphere * wild);
                    cores[i].SetPositions(points);
                    rims[i].SetPositions(points);
                    float width = outer * Random.Range(0.012f, 0.03f);
                    cores[i].widthMultiplier = width;
                    rims[i].widthMultiplier = width * 2.6f;
                }
            }
        }

        #endregion

        #region Beams

        /// <summary>A beam along +Z: a white core with glow around it, or a thin core with a coil winding around it.</summary>
        public sealed class Beam
        {
            private const float Length = 60f;
            private readonly Transform[] tubes;
            private readonly float[] widths;
            private readonly Transform coil;
            private readonly Orb muzzle;
            private readonly Transform muzzleHolder;
            private readonly bool special;

            public Beam(GameObject holder, bool special)
            {
                this.special = special;
                (float width, Color color, bool glow)[] parts = special
                    ? new[] { (0.05f, Rgb(255, 252, 190), false), (0.1f, Rgb(255, 214, 40, 0.6f), true), (0.2f, Rgb(214, 60, 160, 0.3f), true) }
                    : new[] { (0.34f, Color.white, false), (0.47f, Rgb(255, 120, 245, 0.75f), true), (0.64f, Rgb(180, 11, 171, 0.55f), true), (0.9f, Rgb(119, 12, 130, 0.35f), true) };
                tubes = new Transform[parts.Length];
                widths = new float[parts.Length];
                Mesh tube = Tube();
                OwnedAssets.Track(holder, tube);
                for (int i = 0; i < parts.Length; i++)
                {
                    Material material = ToyKit.Blended(Texture2D.whiteTexture, parts[i].glow);
                    material.color = parts[i].color;
                    OwnedAssets.Track(holder, material);
                    MeshRenderer renderer = ToyKit.Quad("Tube", holder.transform, material);
                    renderer.GetComponent<MeshFilter>().sharedMesh = tube;
                    renderer.sortingOrder = -i;
                    tubes[i] = renderer.transform;
                    widths[i] = parts[i].width;
                }

                if (special)
                {
                    coil = new GameObject("Coil").transform;
                    coil.SetParent(holder.transform, false);
                    Coil(0.055f, 0f, Rgb(236, 92, 80)).Make("CoilEdge", coil);
                    Coil(0.036f, 0.022f, Rgb(255, 226, 44)).Make("CoilGold", coil);
                }
                muzzleHolder = new GameObject("Muzzle").transform;
                muzzleHolder.SetParent(holder.transform, false);
                muzzle = new Orb(muzzleHolder, special ? Special : Rose);
            }

            private static ToyMesh Coil(float half, float lift, Color color)
            {
                ToyMesh mesh = new ToyMesh();
                const int perTurn = 14, turns = 46;
                const float pitch = 0.42f;
                Vector3 P(int step, float side)
                {
                    float turn = step * Mathf.PI * 2f / perTurn;
                    float radius = Mathf.Min(0.23f, 0.05f + step * 0.004f) + lift;
                    return new Vector3(Mathf.Cos(turn) * radius, Mathf.Sin(turn) * radius, step * pitch / perTurn + side);
                }
                for (int i = 0; i < perTurn * turns; i++)
                    mesh.Quad(P(i, -half), P(i + 1, -half), P(i + 1, half), P(i, half), color, true);
                return mesh;
            }

            private static Mesh Tube()
            {
                const int sides = 20;
                Vector3[] points = new Vector3[(sides + 1) * 2];
                int[] triangles = new int[sides * 6];
                for (int i = 0; i <= sides; i++)
                {
                    float turn = i * Mathf.PI * 2f / sides;
                    points[i * 2] = new Vector3(Mathf.Cos(turn), Mathf.Sin(turn), 0f);
                    points[i * 2 + 1] = points[i * 2] + Vector3.forward;
                    if (i == sides)
                        break;
                    int at = i * 6, from = i * 2;
                    triangles[at] = from;
                    triangles[at + 1] = from + 2;
                    triangles[at + 2] = from + 1;
                    triangles[at + 3] = from + 1;
                    triangles[at + 4] = from + 2;
                    triangles[at + 5] = from + 3;
                }
                Mesh mesh = new Mesh { name = "iiMenu_Beam", vertices = points, uv = new Vector2[points.Length], triangles = triangles };
                mesh.RecalculateBounds();
                return mesh;
            }

            public void Show(float age)
            {
                float length = Mathf.Min(Length, 1f + age * 90f), open = Mathf.Clamp01(age * 7f);
                for (int i = 0; i < tubes.Length; i++)
                {
                    float width = widths[i] * open * (1f + 0.07f * Mathf.Sin(age * (31f + i * 9f) + i));
                    tubes[i].localScale = new Vector3(width, width, length);
                }
                if (coil != null)
                {
                    coil.localRotation = Quaternion.Euler(0f, 0f, age * -900f);
                    coil.localScale = new Vector3(open, open, Mathf.Min(1f, length / 19.4f) * 1.8f);
                }
                muzzleHolder.localScale = Vector3.one * ((special ? 0.34f : 1.15f) * open);
                muzzle.Show(age);
            }
        }

        #endregion

        #region Rubber arm

        private static Mesh Fist(float grow, Color32 skin, Color32 shade)
        {
            ToyMesh mesh = new ToyMesh();
            Vector3 G(float x, float y, float z) => new Vector3(x + grow, y + grow, z + grow);
            mesh.Ball(new Vector3(0f, 0f, 0.01f), G(0.082f, 0.07f, 0.075f), skin, 10, 16, true);
            for (int i = 0; i < 4; i++)
            {
                mesh.Ball(new Vector3(-0.057f + i * 0.038f, 0.02f, 0.075f), G(0.021f, 0.031f, 0.026f), skin, 8, 12, true);
                mesh.Ball(new Vector3(-0.057f + i * 0.038f, -0.03f, 0.073f), G(0.02f, 0.026f, 0.021f), shade, 8, 12, true);
            }
            return mesh.Ball(new Vector3(-0.01f, -0.055f, 0.06f), G(0.05f, 0.02f, 0.024f), skin, 8, 12, true).Build();
        }

        /// <summary>Flat colors with an ink outline, like it is drawn in the show. Returns the part that gets longer.</summary>
        public static Transform RubberArm(GameObject holder)
        {
            Color32 skin = ToyKit.Rgb(250, 204, 160), shade = ToyKit.Rgb(224, 160, 118), ink = ToyKit.Rgb(28, 14, 12);
            Material outline = new Material(ToyPlayer.UnlitShader) { color = ink };
            outline.SetFloat("_Cull", 1f);
            OwnedAssets.Track(holder, outline);
            Transform arm = new GameObject("Arm").transform;
            arm.SetParent(holder.transform, false);

            void Part(Mesh mesh, Transform parent, bool ring)
            {
                OwnedAssets.Track(holder, mesh);
                ToyKit.Quad("Part", parent, ring ? outline : ToyKit.Solid).GetComponent<MeshFilter>().sharedMesh = mesh;
            }

            Mesh Sleeve(float grow) => new ToyMesh().Tube(Vector3.zero, Vector3.back, 0.041f + grow, 0.047f + grow, skin, 14, true, false).Build();
            Part(Sleeve(0f), arm, false);
            Part(Sleeve(0.007f), arm, true);
            Part(Fist(0f, skin, shade), holder.transform, false);
            Part(Fist(0.007f, ink, ink), holder.transform, true);
            return arm;
        }

        #endregion

        #region Shock wave

        /// <summary>Rings that run outwards over the floor and around the middle.</summary>
        public static void ShockWave(Transform parent, Vector3 position, float reach, Color color, float life)
        {
            GameObject holder = new GameObject("iiMenu_AnimeWave");
            holder.transform.SetParent(parent, false);
            holder.transform.position = position;
            Material material = ToyKit.Blended(Ring, false);
            OwnedAssets.Track(holder, material);
            Transform[] rings = new Transform[4];
            for (int i = 0; i < rings.Length; i++)
            {
                rings[i] = ToyKit.Quad("Ring", holder.transform, material).transform;
                rings[i].localRotation = i == 0 ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.Euler(90f + Random.Range(-16f, 16f), 0f, Random.Range(-16f, 16f));
            }
            holder.AddComponent<Fade>().Begin(life, t =>
            {
                float open = 1f - Mathf.Pow(1f - t, 3f);
                material.color = new Color(color.r, color.g, color.b, color.a * (1f - t) * (1f - t));
                for (int i = 0; i < rings.Length; i++)
                    rings[i].localScale = Vector3.one * (reach * 2f * Mathf.Max(0.01f, open - i * 0.13f));
            });
        }

        /// <summary>A flat drawing that faces the camera for a moment.</summary>
        public static void Flash(Transform parent, Material material, Vector3 position, float size, float life)
        {
            Transform picture = ToyKit.Quad("iiMenu_AnimeFlash", parent, material).transform;
            picture.position = position;
            float turn = Random.Range(0f, 360f);
            picture.gameObject.AddComponent<Fade>().Begin(life, t =>
            {
                Face(picture, turn);
                picture.localScale = Vector3.one * (size * (0.75f + 0.35f * t));
            });
        }

        public sealed class Fade : MonoBehaviour
        {
            private Action<float> show;
            private float age, life;

            public void Begin(float seconds, Action<float> step)
            {
                life = seconds;
                show = step;
                step(0f);
            }

            private void LateUpdate()
            {
                age += Time.deltaTime;
                if (age >= life)
                    Destroy(gameObject);
                else
                    show(age / life);
            }
        }

        #endregion

        #region Writing

        /// <summary>Makes every letter a bit different, and can bend the lines around a point below them.</summary>
        public static void Scrawl(TMP_Text text, float mess, float bend = 0f)
        {
            text.ForceMeshUpdate();
            TMP_TextInfo info = text.textInfo;
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo letter = info.characterInfo[i];
                if (!letter.isVisible)
                    continue;
                Vector3[] points = info.meshInfo[letter.materialReferenceIndex].vertices;
                int at = letter.vertexIndex;
                float a = Mathf.Repeat(Mathf.Sin(i * 12.9898f + letter.character * 3.7f) * 43758.55f, 1f) * 2f - 1f, b = Mathf.Repeat(Mathf.Sin(i * 78.233f + letter.character) * 12543.31f, 1f) * 2f - 1f;
                Vector3 middle = (points[at] + points[at + 2]) * 0.5f;
                float tall = letter.ascender - letter.descender;
                Quaternion turn = Quaternion.Euler(0f, 0f, a * 14f * mess);
                float scale = 1f + b * 0.28f * mess;
                Vector3 put = middle + new Vector3(0f, a * b * 0.16f * tall * mess, 0f);
                if (bend > 0f)
                {
                    float angle = put.x / bend, far = bend + put.y;
                    put = new Vector3(Mathf.Sin(angle) * far, Mathf.Cos(angle) * far - bend, 0f);
                    turn = Quaternion.Euler(0f, 0f, -angle * Mathf.Rad2Deg) * turn;
                }
                for (int corner = 0; corner < 4; corner++)
                    points[at + corner] = put + turn * (points[at + corner] - middle) * scale;
            }
            text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }

        #endregion

        #region Eyes

        private static MeshRenderer tint;
        private static UnityEngine.Camera seen;

        /// <summary>Colors everything the player sees, but not what other cameras see.</summary>
        public static void Tint(Color color)
        {
            if (tint == null)
            {
                Material material = Of("tint", false, () => Texture2D.whiteTexture);
                material.SetFloat("_SrcBlend", (float)BlendMode.DstColor);
                material.SetFloat("_DstBlend", (float)BlendMode.Zero);
                material.SetFloat("_ZTest", (float)CompareFunction.Always);
                material.renderQueue = (int)RenderQueue.Transparent + 400;
                tint = ToyKit.Quad("iiMenu_AnimeTint", ToyPlayer.Camera, material);
                tint.forceRenderingOff = true;
                RenderPipelineManager.beginCameraRendering += Before;
                RenderPipelineManager.endCameraRendering += After;
            }
            seen = ToyPlayer.Camera.GetComponent<UnityEngine.Camera>();
            tint.sharedMaterial.color = color;
            tint.transform.localPosition = Vector3.forward * (seen.nearClipPlane * 1.5f + 0.02f);
            tint.transform.localScale = Vector3.one * 2f;
        }

        private static void Before(ScriptableRenderContext context, UnityEngine.Camera camera)
        {
            if (tint != null)
                tint.forceRenderingOff = camera != seen;
        }

        private static void After(ScriptableRenderContext context, UnityEngine.Camera camera)
        {
            if (tint != null)
                tint.forceRenderingOff = true;
        }

        public static void NoTint()
        {
            RenderPipelineManager.beginCameraRendering -= Before;
            RenderPipelineManager.endCameraRendering -= After;
            if (tint != null)
                Object.Destroy(tint.gameObject);
            tint = null;
        }

        #endregion
    }
}
