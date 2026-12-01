/*
 * ii's Stupid Menu  Frontend/Classes/MenuSeasonalLights.cs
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

    // A string of lights looped around the edge of the menu background, drawn on both faces. What it looks like depends on the date.
    public class MenuSeasonalLights : MonoBehaviour
    {
        private sealed class Style
        {
            public Color wire;
            public Color[] bulbs;
            public bool sequential;
        }

        private static readonly Dictionary<Season, Style> Styles = new Dictionary<Season, Style>
        {
            [Season.Christmas] = new Style
            {
                wire = new Color(0.04f, 0.38f, 0.12f),
                bulbs = new[]
                {
                    new Color(1f, 0.12f, 0.1f), new Color(0.15f, 0.45f, 1f), new Color(1f, 0.85f, 0.1f),
                    new Color(1f, 0.5f, 0.05f), new Color(0.9f, 0.2f, 0.9f), new Color(0.1f, 0.9f, 0.9f)
                }
            },
            [Season.Halloween] = new Style
            {
                wire = new Color(0.08f, 0.06f, 0.1f),
                bulbs = new[]
                {
                    new Color(1f, 0.45f, 0.02f), new Color(0.6f, 0.2f, 0.95f), new Color(0.35f, 0.95f, 0.1f), new Color(1f, 0.7f, 0.1f)
                }
            },
            [Season.Valentines] = new Style
            {
                wire = new Color(0.55f, 0.1f, 0.25f),
                bulbs = new[]
                {
                    new Color(1f, 0.08f, 0.2f), new Color(1f, 0.4f, 0.65f), new Color(1f, 0.75f, 0.85f), new Color(0.85f, 0.05f, 0.45f)
                }
            },
            [Season.Pride] = new Style
            {
                wire = new Color(0.3f, 0.3f, 0.32f),
                sequential = true,
                bulbs = new[]
                {
                    new Color(0.9f, 0.1f, 0.1f), new Color(1f, 0.5f, 0.05f), new Color(1f, 0.9f, 0.1f),
                    new Color(0.1f, 0.75f, 0.2f), new Color(0.1f, 0.4f, 1f), new Color(0.55f, 0.15f, 0.85f)
                }
            }
        };

        public static Season CurrentSeason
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

        private const float Inset = 0.009f;
        private const float AnchorSpacing = 0.06f;
        private const float WireWidth = 0.0016f;
        private const float WireHeight = 0.0012f;
        private const float BulbLength = 0.012f;
        private const float BulbRadius = 0.0035f;
        private const float BulbHeight = 0.004f;
        private const int ScallopSegments = 8;
        private const int BulbSides = 6;

        private readonly List<Vector3> vertices = new List<Vector3>();
        private List<int>[] submeshes;
        private readonly List<Vector2> path = new List<Vector2>();
        private readonly List<float> lengths = new List<float>();

        private Transform background;
        private Mesh mesh;
        private Material[] materials;
        private Style style;
        private int seed;
        private Vector3 builtScale = Vector3.zero;

        public static void Attach(GameObject menuBackground)
        {
            GameObject host = new GameObject("SeasonalLights");
            host.transform.SetParent(menuBackground.transform, false);

            MenuSeasonalLights lights = host.AddComponent<MenuSeasonalLights>();
            lights.background = menuBackground.transform;
            lights.style = Styles[CurrentSeason];
            lights.seed = UnityEngine.Random.Range(0, int.MaxValue);
        }

        private void Awake()
        {
            mesh = new Mesh { name = "SeasonalLights" };
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }

        private void Start()
        {
            // The menu's own unlit URP shader, so it renders the same in VR and on PC. One material for the wire, two per bulb color so they can blink out of step.
            Shader shader = GameObj.FindShader("Universal Render Pipeline/Unlit");
            materials = new Material[1 + style.bulbs.Length * 2];
            for (int i = 0; i < materials.Length; i++)
                materials[i] = new Material(shader) { color = i == 0 ? style.wire : style.bulbs[(i - 1) / 2] };

            GetComponent<MeshRenderer>().sharedMaterials = materials;
            submeshes = new List<int>[materials.Length];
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

        private void BuildPath(Vector2 half, bool rounded)
        {
            path.Clear();

            if (menuShape > 0)
            {
                for (int i = 0; i < 96; i++)
                {
                    float angle = i * Mathf.PI * 2f / 96f;
                    path.Add(new Vector2(half.x * Mathf.Cos(angle), half.y * Mathf.Sin(angle)));
                }
            }
            else
            {
                float radius = Mathf.Clamp(rounded ? 0.0077f * roundingAmount : 0.002f, 0.002f, Mathf.Min(half.x, half.y) - 0.001f);
                Vector2[] centers =
                {
                    new Vector2(half.x - radius, -(half.y - radius)), new Vector2(half.x - radius, half.y - radius),
                    new Vector2(-(half.x - radius), half.y - radius), new Vector2(-(half.x - radius), -(half.y - radius))
                };

                for (int corner = 0; corner < 4; corner++)
                    for (int step = 0; step <= 6; step++)
                    {
                        float angle = (corner * 90f - 90f + step * 15f) * Mathf.Deg2Rad;
                        path.Add(centers[corner] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                    }
            }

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

        private void AddRibbon(List<Vector2> points, Vector3 scale, bool flat, float sign)
        {
            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector2 along = points[i + 1] - points[i];
                if (along.sqrMagnitude < 1e-10f)
                    continue;

                Vector2 side = new Vector2(-along.y, along.x).normalized * (WireWidth * 0.5f);
                int start = vertices.Count;
                vertices.Add(ToLocal(scale, flat, sign, points[i] + side, WireHeight));
                vertices.Add(ToLocal(scale, flat, sign, points[i] - side, WireHeight));
                vertices.Add(ToLocal(scale, flat, sign, points[i + 1] - side, WireHeight));
                vertices.Add(ToLocal(scale, flat, sign, points[i + 1] + side, WireHeight));
                AddTriangle(0, start, start + 1, start + 2);
                AddTriangle(0, start, start + 2, start + 3);
            }
        }

        // A hexagonal bipyramid hanging along 'down', with a short lead joining it to the wire
        private void AddBulb(Vector2 wirePoint, Vector2 down, int submesh, Vector3 scale, bool flat, float sign)
        {
            Vector2 across = new Vector2(-down.y, down.x);
            Vector2 center = wirePoint + down * (BulbLength * 0.5f);

            AddRibbon(new List<Vector2> { wirePoint, center - down * (BulbLength * 0.4f) }, scale, flat, sign);

            int start = vertices.Count;
            vertices.Add(ToLocal(scale, flat, sign, center + down * (BulbLength * 0.6f), BulbHeight));
            vertices.Add(ToLocal(scale, flat, sign, center - down * (BulbLength * 0.4f), BulbHeight));

            for (int i = 0; i < BulbSides; i++)
            {
                float angle = i * Mathf.PI * 2f / BulbSides;
                vertices.Add(ToLocal(scale, flat, sign, center + across * (Mathf.Cos(angle) * BulbRadius), BulbHeight + Mathf.Sin(angle) * BulbRadius));
            }

            for (int i = 0; i < BulbSides; i++)
            {
                int a = start + 2 + i, b = start + 2 + (i + 1) % BulbSides;
                AddTriangle(submesh, start, a, b);
                AddTriangle(submesh, start + 1, b, a);
            }
        }

        private void Build(Vector3 scale)
        {
            builtScale = scale;
            vertices.Clear();
            for (int i = 0; i < submeshes.Length; i++)
                submeshes[i] = new List<int>();

            bool flat = menuShape == 0;
            Vector2 half = new Vector2(scale.y, scale.z) * 0.5f - Vector2.one * Inset;

            if (half.x > 0.02f && half.y > 0.02f)
            {
                BuildPath(half, roundMenu);

                float total = lengths[lengths.Count - 1];
                int anchors = Mathf.Max(8, Mathf.RoundToInt(total / AnchorSpacing));
                float step = total / anchors;

                // Flat menus get a string on each face. A curved shape gets one ring around its widest point.
                for (int face = 0; face < (flat ? 2 : 1); face++)
                {
                    float sign = face == 0 ? 1f : -1f;
                    System.Random random = new System.Random(seed);
                    int bulbCount = 0;

                    for (int k = 0; k < anchors; k++)
                    {
                        SamplePath(k * step, out Vector2 from, out _);
                        SamplePath((k + 1) * step, out Vector2 to, out _);
                        SamplePath((k + 0.5f) * step, out _, out Vector2 inward);

                        float sag = Vector2.Distance(from, to) * 0.3f;
                        List<Vector2> scallop = new List<Vector2>();
                        for (int i = 0; i <= ScallopSegments; i++)
                        {
                            float t = i / (float)ScallopSegments;
                            scallop.Add(Vector2.Lerp(from, to, t) + inward * (sag * 4f * t * (1f - t)));
                        }

                        AddRibbon(scallop, scale, flat, sign);

                        foreach (float t in new[] { 0.3f, 0.7f })
                        {
                            Vector2 hang = Vector2.Lerp(from, to, t) + inward * (sag * 4f * t * (1f - t));
                            int color = style.sequential ? bulbCount % style.bulbs.Length : random.Next(style.bulbs.Length);
                            AddBulb(hang, inward, 1 + color * 2 + (bulbCount & 1), scale, flat, sign);
                            bulbCount++;
                        }
                    }
                }
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.subMeshCount = submeshes.Length;
            for (int i = 0; i < submeshes.Length; i++)
                mesh.SetTriangles(submeshes[i], i);
            mesh.RecalculateBounds();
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

            // Bulbs in the same color blink in two groups, so the string twinkles instead of pulsing all at once
            for (int i = 1; i < materials.Length; i++)
            {
                float brightness = 0.55f + 0.45f * Mathf.Sin(Time.time * 2.4f + ((i - 1) & 1) * Mathf.PI);
                Color baseColor = style.bulbs[(i - 1) / 2];
                materials[i].color = new Color(baseColor.r * brightness, baseColor.g * brightness, baseColor.b * brightness, 1f);
            }
        }
    }
}
