/*
 * ii's Stupid Menu  Frontend/Classes/MenuSeasonalDecor.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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

using iiMenu.Extensions;
using System;
using System.Collections.Generic;
using UnityEngine;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Frontend.Classes
{
    public enum Season { None, Christmas, Halloween, Valentines, Pride }

    // Decoration for the time of year, drawn on the menu background as one mesh with a submesh per color:
    // Christmas lights, Halloween cobwebs, Valentine's hearts and a Pride rainbow border.
    public class MenuSeasonalDecor : MonoBehaviour
    {
        public static readonly string[] ThemeNames = { "Auto", "Christmas", "Halloween", "Valentines", "Pride", "None" };

        // Index 0 follows the calendar, 1 to 4 force a season, and the last entry turns the decoration off
        public static Season ActiveSeason =>
            seasonalThemeIndex == 0 ? CalendarSeason : seasonalThemeIndex <= 4 ? (Season)seasonalThemeIndex : Season.None;

        public static Season CalendarSeason
        {
            get
            {
                DateTime now = DateTime.Now;

                if (now.Month == 12)
                    return Season.Christmas;
                if ((now.Month == 10 && now.Day >= 15) || (now.Month == 11 && now.Day == 1))
                    return Season.Halloween;
                if (now.Month == 2 && now.Day >= 7 && now.Day <= 14)
                    return Season.Valentines;
                if (now.Month == 6)
                    return Season.Pride;

                return Season.None;
            }
        }

        private static readonly Color[] ChristmasBulbs =
        {
            new Color(1f, 0f, 0f), new Color(0f, 1f, 0f), new Color(0f, 0f, 1f),
            new Color(1f, 1f, 0f), new Color(0f, 1f, 1f), new Color(1f, 0f, 1f)
        };

        private static readonly Color[] Hearts = { new Color(1f, 0.1f, 0.25f), new Color(1f, 0.4f, 0.65f), new Color(1f, 0.75f, 0.85f) };

        private static readonly Color[] Rainbow =
        {
            new Color(0.9f, 0.1f, 0.1f), new Color(1f, 0.5f, 0.05f), new Color(1f, 0.9f, 0.1f),
            new Color(0.1f, 0.75f, 0.2f), new Color(0.1f, 0.4f, 1f), new Color(0.55f, 0.15f, 0.85f)
        };

        private const float WireHeight = 0.0012f;
        private const int CurveSegments = 8;
        private const int BlinkGroups = 5;

        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<List<int>> submeshes = new List<List<int>>();
        private readonly List<Vector2> path = new List<Vector2>();
        private readonly List<float> lengths = new List<float>();

        private Transform background;
        private Mesh mesh;
        private Material[] materials;
        private Color[] baseColors;
        private Season season;
        private int seed;
        private Vector3 builtScale = Vector3.zero;

        public static void Attach(GameObject menuBackground, Season season)
        {
            GameObject host = new GameObject("SeasonalDecor");
            host.transform.SetParent(menuBackground.transform, false);

            MenuSeasonalDecor decor = host.AddComponent<MenuSeasonalDecor>();
            decor.background = menuBackground.transform;
            decor.season = season;
            decor.seed = UnityEngine.Random.Range(0, int.MaxValue);
        }

        private void Awake()
        {
            mesh = new Mesh { name = "SeasonalDecor" };
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }

        private void Start()
        {
            switch (season)
            {
                case Season.Christmas:
                    // Wire, then several copies of each bulb color so they can blink out of step
                    baseColors = new Color[1 + ChristmasBulbs.Length * BlinkGroups];
                    baseColors[0] = new Color(0.2f, 0.9f, 0.2f);
                    for (int i = 1; i < baseColors.Length; i++)
                        baseColors[i] = ChristmasBulbs[(i - 1) / BlinkGroups];
                    break;
                case Season.Halloween:
                    baseColors = new[] { new Color(0.88f, 0.88f, 0.92f) };
                    break;
                case Season.Valentines:
                    baseColors = new Color[Hearts.Length * 2];
                    for (int i = 0; i < baseColors.Length; i++)
                        baseColors[i] = Hearts[i / 2];
                    break;
                default:
                    baseColors = Rainbow;
                    break;
            }

            // The menu's own unlit URP shader, so it renders the same in VR and on PC
            Shader shader = GameObj.FindShader("Universal Render Pipeline/Unlit");
            materials = new Material[baseColors.Length];
            for (int i = 0; i < materials.Length; i++)
                materials[i] = new Material(shader) { color = baseColors[i] };

            GetComponent<MeshRenderer>().sharedMaterials = materials;
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (materials == null) return;

            foreach (Material material in materials)
                if (material != null)
                    Destroy(material);
        }

        // World-space 2D plane of the face, mapped back onto the background's local axes (normal along X, plane along Y and Z)
        private static Vector3 ToLocal(Vector3 scale, bool flat, float sign, Vector2 point, float height) =>
            new Vector3((flat ? sign * 0.5f : 0f) + sign * height / scale.x, point.x / scale.y, point.y / scale.z);

        private void AddTriangle(int submesh, int a, int b, int c)
        {
            List<int> list = submeshes[submesh];
            list.Add(a); list.Add(b); list.Add(c);
            list.Add(a); list.Add(c); list.Add(b);
        }

        private void AddRibbon(int submesh, IList<Vector2> points, float width, float height, Vector3 scale, bool flat, float sign)
        {
            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector2 along = points[i + 1] - points[i];
                if (along.sqrMagnitude < 1e-10f)
                    continue;

                Vector2 side = new Vector2(-along.y, along.x).normalized * (width * 0.5f);
                int start = vertices.Count;
                vertices.Add(ToLocal(scale, flat, sign, points[i] + side, height));
                vertices.Add(ToLocal(scale, flat, sign, points[i] - side, height));
                vertices.Add(ToLocal(scale, flat, sign, points[i + 1] - side, height));
                vertices.Add(ToLocal(scale, flat, sign, points[i + 1] + side, height));
                AddTriangle(submesh, start, start + 1, start + 2);
                AddTriangle(submesh, start, start + 2, start + 3);
            }
        }

        // The edge of the face as a counter-clockwise loop: a rounded rectangle, or an ellipse on curved shapes
        private void BuildLoop(List<Vector2> into, Vector2 half, bool rounded)
        {
            into.Clear();

            if (menuShape > 0)
            {
                for (int i = 0; i < 96; i++)
                {
                    float angle = i * Mathf.PI * 2f / 96f;
                    into.Add(new Vector2(half.x * Mathf.Cos(angle), half.y * Mathf.Sin(angle)));
                }

                return;
            }

            float radius = Mathf.Clamp(rounded ? 0.0077f * roundingAmount : 0.002f, 0.002f, Mathf.Max(Mathf.Min(half.x, half.y) - 0.001f, 0.002f));
            Vector2[] centers =
            {
                new Vector2(half.x - radius, -(half.y - radius)), new Vector2(half.x - radius, half.y - radius),
                new Vector2(-(half.x - radius), half.y - radius), new Vector2(-(half.x - radius), -(half.y - radius))
            };

            for (int corner = 0; corner < 4; corner++)
                for (int step = 0; step <= 6; step++)
                {
                    float angle = (corner * 90f - 90f + step * 15f) * Mathf.Deg2Rad;
                    into.Add(centers[corner] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                }
        }

        private void MeasurePath()
        {
            lengths.Clear();
            float total = 0f;
            for (int i = 0; i < path.Count; i++)
            {
                lengths.Add(total);
                total += Vector2.Distance(path[i], path[(i + 1) % path.Count]);
            }

            lengths.Add(total);
        }

        // Point at a distance along the closed path, with the direction that points into the face (the path runs counter-clockwise)
        private void SamplePath(float distance, out Vector2 point, out Vector2 inward)
        {
            float total = lengths[lengths.Count - 1];
            distance = ((distance % total) + total) % total;

            int index = 0;
            while (index < path.Count - 1 && lengths[index + 1] <= distance)
                index++;

            Vector2 from = path[index], to = path[(index + 1) % path.Count];
            float segment = Mathf.Max(lengths[index + 1] - lengths[index], 1e-6f);
            point = Vector2.Lerp(from, to, (distance - lengths[index]) / segment);

            Vector2 tangent = (to - from).normalized;
            inward = new Vector2(-tangent.y, tangent.x);
        }

        #region Christmas
        private void BuildChristmas(Vector3 scale, bool flat, float sign, Vector2 half)
        {
            const float spacing = 0.05f, wireHeight = 0.002f;

            BuildLoop(path, half + Vector2.one * 0.011f, roundMenu);
            MeasurePath();

            float total = lengths[lengths.Count - 1];
            int anchors = Mathf.Max(8, Mathf.RoundToInt(total / spacing));
            float step = total / anchors;

            System.Random random = new System.Random(seed);
            int lastColor = -1;

            for (int k = 0; k < anchors; k++)
            {
                SamplePath(k * step, out Vector2 from, out _);
                SamplePath((k + 1) * step, out Vector2 to, out _);
                SamplePath((k + 0.5f) * step, out _, out Vector2 inward);
                inward = -inward;

                float sag = Vector2.Distance(from, to) * (0.12f + (float)random.NextDouble() * 0.1f);
                List<Vector2> scallop = new List<Vector2>();
                for (int i = 0; i <= CurveSegments; i++)
                {
                    float t = i / (float)CurveSegments;
                    scallop.Add(Vector2.Lerp(from, to, t) + inward * (sag * 4f * t * (1f - t)));
                }

                AddRibbon(0, scallop, 0.0028f, wireHeight, scale, flat, sign);

                foreach (float t in new[] { 0.25f, 0.75f })
                {
                    float size = 0.9f + (float)random.NextDouble() * 0.2f;
                    float bulbLength = 0.023f * size, bulbRadius = 0.0066f * size, bulbHeight = bulbRadius + 0.001f;
                    Vector2 hangDir = random.Next(2) == 0 ? inward : -inward;
                    Vector2 hang = Vector2.Lerp(from, to, t) + inward * (sag * 4f * t * (1f - t));
                    Vector2 across = new Vector2(-hangDir.y, hangDir.x);
                    Vector2 center = hang + hangDir * (bulbLength * 0.5f);
                    int color;
                    do color = random.Next(ChristmasBulbs.Length); while (color == lastColor);
                    lastColor = color;
                    int submesh = 1 + color * BlinkGroups + random.Next(BlinkGroups);

                    AddRibbon(0, new List<Vector2> { hang, center - hangDir * (bulbLength * 0.4f) }, 0.002f, wireHeight, scale, flat, sign);

                    // A hexagonal bipyramid hanging from the wire
                    int start = vertices.Count;
                    vertices.Add(ToLocal(scale, flat, sign, center + hangDir * (bulbLength * 0.6f), bulbHeight));
                    vertices.Add(ToLocal(scale, flat, sign, center - hangDir * (bulbLength * 0.4f), bulbHeight));
                    for (int i = 0; i < 6; i++)
                    {
                        float angle = i * Mathf.PI * 2f / 6f;
                        vertices.Add(ToLocal(scale, flat, sign, center + across * (Mathf.Cos(angle) * bulbRadius), bulbHeight + Mathf.Sin(angle) * bulbRadius));
                    }

                    for (int i = 0; i < 6; i++)
                    {
                        int a = start + 2 + i, b = start + 2 + (i + 1) % 6;
                        AddTriangle(submesh, start, a, b);
                        AddTriangle(submesh, start + 1, b, a);
                    }
                }
            }
        }
        #endregion

        #region Halloween
        // A cobweb in each corner: strands fanning out of the corner, joined by sagging arcs
        private void BuildCobwebs(Vector3 scale, bool flat, float sign, Vector2 half)
        {
            const int strands = 5;
            float reach = Mathf.Min(0.11f, Mathf.Min(half.x, half.y) * 0.6f);
            float[] rings = { 0.3f, 0.55f, 0.8f, 1f };

            // Corner signs, and the angle the fan starts at so it sweeps across the inside of the corner
            (Vector2 corner, float startAngle)[] corners =
            {
                (new Vector2(half.x, half.y), 180f), (new Vector2(-half.x, half.y), 270f),
                (new Vector2(half.x, -half.y), 90f), (new Vector2(-half.x, -half.y), 0f)
            };

            foreach ((Vector2 corner, float startAngle) in corners)
            {
                // On a curved shape the corner sits on the outline at 45 degrees instead of beyond it
                Vector2 anchor = menuShape > 0 ? corner * 0.7071f : corner;
                Vector2[] tips = new Vector2[strands];

                for (int s = 0; s < strands; s++)
                {
                    float angle = (startAngle + s * (90f / (strands - 1))) * Mathf.Deg2Rad;
                    tips[s] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    AddRibbon(0, new List<Vector2> { anchor, anchor + tips[s] * reach }, 0.0009f, WireHeight, scale, flat, sign);
                }

                foreach (float ring in rings)
                {
                    for (int s = 0; s < strands - 1; s++)
                    {
                        Vector2 a = anchor + tips[s] * (reach * ring), b = anchor + tips[s + 1] * (reach * ring);
                        Vector2 towardCorner = anchor - (a + b) * 0.5f;

                        List<Vector2> arc = new List<Vector2>();
                        for (int i = 0; i <= 6; i++)
                        {
                            float t = i / 6f;
                            arc.Add(Vector2.Lerp(a, b, t) + towardCorner * (0.22f * 4f * t * (1f - t)));
                        }

                        AddRibbon(0, arc, 0.0008f, WireHeight, scale, flat, sign);
                    }
                }
            }
        }
        #endregion

        #region Valentines
        // Hearts in a row around the edge with the point turned toward the middle of the face
        private void BuildHearts(Vector3 scale, bool flat, float sign, Vector2 half)
        {
            const float spacing = 0.034f, size = 0.0125f;
            const int outline = 20;

            BuildLoop(path, half, roundMenu);
            MeasurePath();

            Vector2[] shape = new Vector2[outline];
            for (int i = 0; i < outline; i++)
            {
                float t = i * Mathf.PI * 2f / outline;
                shape[i] = new Vector2(16f * Mathf.Pow(Mathf.Sin(t), 3f), 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t)) / 17f;
            }

            float total = lengths[lengths.Count - 1];
            int count = Mathf.Max(8, Mathf.RoundToInt(total / spacing));
            System.Random random = new System.Random(seed);

            for (int k = 0; k < count; k++)
            {
                SamplePath(k * total / count, out Vector2 point, out Vector2 inward);
                Vector2 tangent = new Vector2(inward.y, -inward.x);
                int submesh = (k % Hearts.Length) * 2 + random.Next(2);

                int start = vertices.Count;
                vertices.Add(ToLocal(scale, flat, sign, point, WireHeight));
                foreach (Vector2 vertex in shape)
                    vertices.Add(ToLocal(scale, flat, sign, point + tangent * (vertex.x * size) - inward * (vertex.y * size), WireHeight));

                for (int i = 0; i < outline; i++)
                    AddTriangle(submesh, start, start + 1 + i, start + 1 + (i + 1) % outline);
            }
        }
        #endregion

        #region Pride
        private void BuildRainbow(Vector3 scale, bool flat, float sign, Vector2 half)
        {
            const float stripe = 0.002f;
            List<Vector2> loop = new List<Vector2>();

            for (int i = 0; i < Rainbow.Length; i++)
            {
                Vector2 inner = half - Vector2.one * (i * stripe);
                if (inner.x < 0.02f || inner.y < 0.02f)
                    break;

                BuildLoop(loop, inner, roundMenu);
                List<Vector2> closed = new List<Vector2>(loop) { loop[0] };
                AddRibbon(i, closed, stripe * 1.05f, WireHeight, scale, flat, sign);
            }
        }
        #endregion

        private void Build(Vector3 scale)
        {
            builtScale = scale;
            vertices.Clear();
            submeshes.Clear();
            for (int i = 0; i < materials.Length; i++)
                submeshes.Add(new List<int>());

            bool flat = menuShape == 0;
            float inset = season == Season.Pride ? 0.004f : season == Season.Halloween ? 0.003f : 0.009f;
            Vector2 half = new Vector2(scale.y, scale.z) * 0.5f - Vector2.one * inset;

            if (half.x > 0.02f && half.y > 0.02f)
            {
                // Flat menus get the decoration on each face. A curved shape gets one at its widest point.
                for (int face = 0; face < (flat ? 2 : 1); face++)
                {
                    float sign = face == 0 ? 1f : -1f;

                    switch (season)
                    {
                        case Season.Christmas: BuildChristmas(scale, flat, sign, half); break;
                        case Season.Halloween: BuildCobwebs(scale, flat, sign, half); break;
                        case Season.Valentines: BuildHearts(scale, flat, sign, half); break;
                        case Season.Pride: BuildRainbow(scale, flat, sign, half); break;
                    }
                }
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.subMeshCount = submeshes.Count;
            for (int i = 0; i < submeshes.Count; i++)
                mesh.SetTriangles(submeshes[i], i);
            mesh.RecalculateBounds();
        }

        private float Brightness(int material)
        {
            switch (season)
            {
                case Season.Christmas:
                    // Each color blinks in several groups at their own speeds, so the string never settles into a pattern
                    if (material == 0) return 1f;
                    int group = (material - 1) % BlinkGroups, color = (material - 1) / BlinkGroups;
                    float speed = 1.3f + group * 0.9f + color * 0.37f;
                    float wave = Mathf.Sin(Time.time * speed + group * 2.1f + color) + 0.6f * Mathf.Sin(Time.time * speed * 2.7f + color * 1.7f);
                    return Mathf.Clamp01(0.5f + 0.5f * wave / 1.6f * 1.5f) * 0.25f + 0.75f;
                case Season.Valentines:
                    // Two quick beats, a rest, and again
                    float beat = Mathf.Repeat(Time.time * 1.1f + (material & 1) * 0.5f, 1f);
                    return 0.6f + 0.4f * Mathf.Max(Mathf.Exp(-Mathf.Pow((beat - 0.1f) * 14f, 2f)), 0.8f * Mathf.Exp(-Mathf.Pow((beat - 0.3f) * 14f, 2f)));
                default:
                    return 1f;
            }
        }

        private void LateUpdate()
        {
            if (background == null || materials == null)
                return;

            Vector3 scale = background.lossyScale;
            if (scale.x <= 0f || scale.y <= 0f || scale.z <= 0f)
                return;

            if ((scale - builtScale).sqrMagnitude > 1e-9f)
                Build(scale);

            if (season != Season.Christmas && season != Season.Valentines)
                return;

            for (int i = 0; i < materials.Length; i++)
            {
                float brightness = Brightness(i);
                materials[i].color = new Color(baseColors[i].r * brightness, baseColors[i].g * brightness, baseColors[i].b * brightness, 1f);
            }
        }
    }
}
