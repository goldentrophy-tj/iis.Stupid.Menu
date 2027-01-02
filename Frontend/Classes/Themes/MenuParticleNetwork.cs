/*
 * ii's Stupid Menu  Frontend/Classes/Themes/MenuParticleNetwork.cs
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

using iiMenu.Extensions;
using System.Collections.Generic;
using UnityEngine;
using static iiMenu.Frontend.Settings;
using Random = UnityEngine.Random;

namespace iiMenu.Frontend.Classes.Themes
{
    public class MenuParticleNetwork : MonoBehaviour
    {
        private const int Sides = 6;
        private const int DotSides = 6;
        private const float SurfaceOffset = 0.0006f;
        private const int CurvedSegments = 6;

        private static readonly int[,] Axes = { { 0, 1, 2 }, { 1, 0, 2 }, { 2, 0, 1 } };

        private sealed class Surface
        {
            public const int Grid = 32;
            public readonly float[] depth = new float[Grid * Grid];
            public readonly Vector3[] normal = new Vector3[Grid * Grid];
            public bool flat, uniform;
            public float coverage;

            private static readonly Dictionary<(Mesh, Vector3), Surface[]> cache = new Dictionary<(Mesh, Vector3), Surface[]>();

            public static Surface[] Get(Mesh mesh, Vector3 divisor)
            {
                if (cache.TryGetValue((mesh, divisor), out Surface[] cached))
                    return cached;

                Surface[] built = new Surface[Sides];
                for (int i = 0; i < Sides; i++)
                    built[i] = Build(mesh, divisor, i);

                cache[(mesh, divisor)] = built;
                return built;
            }

            private static Surface Build(Mesh mesh, Vector3 divisor, int side)
            {
                int normalAxis = Axes[side / 2, 0], axisA = Axes[side / 2, 1], axisB = Axes[side / 2, 2];
                float sign = side % 2 == 0 ? 1f : -1f;

                Surface surface = new Surface();
                for (int i = 0; i < surface.depth.Length; i++)
                    surface.depth[i] = float.NaN;

                Vector3[] vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++)
                    vertices[i] = new Vector3(vertices[i].x / divisor.x, vertices[i].y / divisor.y, vertices[i].z / divisor.z);

                int[] triangles = mesh.triangles;
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    Vector3 p0 = vertices[triangles[t]], p1 = vertices[triangles[t + 1]], p2 = vertices[triangles[t + 2]];
                    Vector2 a = new Vector2(Component(p0, axisA), Component(p0, axisB));
                    Vector2 b = new Vector2(Component(p1, axisA), Component(p1, axisB));
                    Vector2 c = new Vector2(Component(p2, axisA), Component(p2, axisB));

                    float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
                    if (Mathf.Abs(area) < 1e-9f)
                        continue;

                    Vector3 faceNormal = Vector3.Cross(p1 - p0, p2 - p0).normalized;
                    if (sign * Component(faceNormal, normalAxis) < 0f)
                        faceNormal = -faceNormal;

                    int minX = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x, c.x) + 0.5f) * Grid - 0.5f));
                    int maxX = Mathf.Min(Grid - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x, c.x) + 0.5f) * Grid - 0.5f));
                    int minY = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y, c.y) + 0.5f) * Grid - 0.5f));
                    int maxY = Mathf.Min(Grid - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y, c.y) + 0.5f) * Grid - 0.5f));

                    for (int y = minY; y <= maxY; y++)
                    {
                        for (int x = minX; x <= maxX; x++)
                        {
                            Vector2 point = new Vector2(-0.5f + (x + 0.5f) / Grid, -0.5f + (y + 0.5f) / Grid);
                            float w0 = ((b.x - point.x) * (c.y - point.y) - (c.x - point.x) * (b.y - point.y)) / area;
                            float w1 = ((c.x - point.x) * (a.y - point.y) - (a.x - point.x) * (c.y - point.y)) / area;
                            float w2 = 1f - w0 - w1;
                            if (w0 < 0f || w1 < 0f || w2 < 0f)
                                continue;

                            float d = w0 * Component(p0, normalAxis) + w1 * Component(p1, normalAxis) + w2 * Component(p2, normalAxis);
                            int index = y * Grid + x;
                            if (!float.IsNaN(surface.depth[index]) && sign * d <= sign * surface.depth[index])
                                continue;

                            surface.depth[index] = d;
                            surface.normal[index] = faceNormal;
                        }
                    }
                }

                float low = float.MaxValue, high = float.MinValue;
                int hits = 0;
                foreach (float d in surface.depth)
                {
                    if (float.IsNaN(d))
                        continue;

                    hits++;
                    low = Mathf.Min(low, d);
                    high = Mathf.Max(high, d);
                }

                surface.coverage = hits / (float)surface.depth.Length;
                surface.flat = hits == 0 || high - low < 0.02f;
                surface.uniform = hits > 0 && high == low;
                return surface;
            }

            public bool Sample(float u, float v, out float outDepth, out Vector3 outNormal)
            {
                float gx = (u + 0.5f) * Grid - 0.5f, gy = (v + 0.5f) * Grid - 0.5f;
                gx = gx < 0f ? 0f : gx > Grid - 1 ? Grid - 1 : gx;
                gy = gy < 0f ? 0f : gy > Grid - 1 ? Grid - 1 : gy;
                int nearest = (int)(gy + 0.5f) * Grid + (int)(gx + 0.5f);

                outDepth = depth[nearest];
                outNormal = normal[nearest];
                if (float.IsNaN(outDepth))
                    return false;
                if (uniform)
                    return true;

                int x0 = (int)gx, y0 = (int)gy;
                if (x0 > Grid - 2) x0 = Grid - 2;
                if (y0 > Grid - 2) y0 = Grid - 2;
                float d00 = depth[y0 * Grid + x0], d10 = depth[y0 * Grid + x0 + 1];
                float d01 = depth[(y0 + 1) * Grid + x0], d11 = depth[(y0 + 1) * Grid + x0 + 1];

                if (!float.IsNaN(d00) && !float.IsNaN(d10) && !float.IsNaN(d01) && !float.IsNaN(d11))
                {
                    float near = d00 + (d10 - d00) * (gx - x0);
                    outDepth = near + (d01 + (d11 - d01) * (gx - x0) - near) * (gy - y0);
                }

                return true;
            }
        }

        private sealed class Face
        {
            public int axisA, axisB, normal;
            public float sign;
            public Surface surface;
            public Vector2[] position, velocity;
            public Vector2 size;

            public Vector3 scale, shownNormal, lift;
            public float scaleA, scaleB;
            public int[] neighbors;
        }

        private readonly Face[] faces = new Face[Sides];
        private Vector3[] vertices = new Vector3[2048];
        private int vertexCount;
        private (int a, int b, float distance)[] links = new (int, int, float)[512];
        private const int Levels = 5;
        private readonly int[][] triangles = new int[Levels][];
        private readonly int[] triangleCounts = new int[Levels];
        private int level = Levels - 1;
        private Material[] materials;
        private Color shownColor = new Color(-1f, -1f, -1f);
        private static readonly Vector2[] dotEdges = new Vector2[DotSides];

        private Transform background;
        private Mesh mesh;
        private Mesh surfaceMesh;
        private Vector3 surfaceDivisor;
        private bool surfaceReady;

        public static void Attach(GameObject menuBackground)
        {
            GameObject host = new GameObject("ParticleNetwork");
            host.transform.SetParent(menuBackground.transform, false);
            host.AddComponent<MenuParticleNetwork>().background = menuBackground.transform;
        }

        private void Awake()
        {
            mesh = new Mesh { name = "ParticleNetwork" };
            mesh.MarkDynamic();

            Shader shader = GameObj.FindShader("Universal Render Pipeline/Unlit");
            materials = new Material[Levels];
            for (int i = 0; i < DotSides; i++)
            {
                float angle = i * Mathf.PI * 2f / DotSides;
                dotEdges[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }

            for (int i = 0; i < Levels; i++)
            {
                triangles[i] = new int[1024];
                Material fade = new Material(shader) { color = Color.white };
                fade.SetFloat("_Surface", 1);
                fade.SetFloat("_Blend", 0);
                fade.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                fade.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                fade.SetFloat("_ZWrite", 0);
                fade.SetFloat("_Cull", 0);
                fade.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                fade.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                materials[i] = fade;
            }

            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterials = materials;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;

            for (int i = 0; i < Sides; i++)
                faces[i] = new Face { normal = Axes[i / 2, 0], axisA = Axes[i / 2, 1], axisB = Axes[i / 2, 2], sign = i % 2 == 0 ? 1f : -1f };
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (materials != null)
                foreach (Material fade in materials)
                    if (fade != null) Destroy(fade);
        }

        private static float Component(Vector3 vector, int axis) =>
            axis == 0 ? vector.x : axis == 1 ? vector.y : vector.z;

        private static void SetComponent(ref Vector3 vector, int axis, float value)
        {
            if (axis == 0) vector.x = value;
            else if (axis == 1) vector.y = value;
            else vector.z = value;
        }

        private Mesh FindSurfaceMesh(out Vector3 divisor)
        {
            divisor = Vector3.one;

            if (roundMenu && background.parent != null)
            {
                Renderer target = background.GetComponent<Renderer>();
                foreach (iiMenu.Modules.Classes.ClampColor clamp in background.parent.GetComponentsInChildren<iiMenu.Modules.Classes.ClampColor>())
                {
                    if (clamp.targetRenderer != target)
                        continue;

                    MeshFilter rounded = clamp.GetComponent<MeshFilter>();
                    if (rounded == null || rounded.sharedMesh == null)
                        continue;

                    divisor = background.localScale;
                    return rounded.sharedMesh;
                }
            }

            return menuShape > 0 ? background.GetComponent<MeshFilter>()?.sharedMesh : null;
        }

        private void PrepareSurfaces()
        {
            surfaceReady = true;
            surfaceMesh = FindSurfaceMesh(out surfaceDivisor);

            Surface[] surfaces = surfaceMesh != null ? Surface.Get(surfaceMesh, surfaceDivisor) : null;
            for (int i = 0; i < Sides; i++)
            {
                faces[i].surface = surfaces?[i];
                faces[i].position = null;
            }
        }

        private static float DotDiameter() => particleDotSize * 0.001f;
        private static float LineWidth() => Mathf.Min(particleLineSize, particleDotSize) * 0.001f;

        private float DotRadius(Face face) => Mathf.Min(DotDiameter() * 0.5f, Mathf.Min(face.size.x, face.size.y) * 0.3f);
        private float LineWidth(Face face) => Mathf.Min(LineWidth(), DotRadius(face) * 2f, Mathf.Min(face.size.x, face.size.y) * 0.2f);

        private void Resize(Face face, Vector3 scale)
        {
            Vector2 size = new Vector2(Mathf.Abs(Component(scale, face.axisA)), Mathf.Abs(Component(scale, face.axisB)));
            float coverage = face.surface != null ? Mathf.Max(face.surface.coverage, 0.05f) : 1f;
            int count = Mathf.Clamp(Mathf.RoundToInt(size.x * size.y * coverage / 0.0016f), 10, 110);

            if (face.position != null && face.position.Length == count && (size - face.size).sqrMagnitude < 1e-8f)
                return;

            bool regenerate = face.position == null || face.position.Length != count;
            face.size = size;
            if (!regenerate)
                return;

            face.neighbors = new int[count];
            face.position = new Vector2[count];
            face.velocity = new Vector2[count];
            float speed = Mathf.Max(size.x, size.y) * 0.05f;

            for (int i = 0; i < count; i++)
            {
                Vector2 point = Vector2.zero;
                for (int attempt = 0; attempt < 24; attempt++)
                {
                    point = new Vector2(Random.Range(-0.5f, 0.5f) * size.x, Random.Range(-0.5f, 0.5f) * size.y);
                    if (Inside(face, scale, point))
                        break;
                }

                face.position[i] = point;
                face.velocity[i] = Random.insideUnitCircle.normalized * speed * Random.Range(0.5f, 1f);
            }
        }

        private static bool Inside(Face face, Vector3 scale, Vector2 point) =>
            face.surface == null || face.surface.Sample(point.x / Component(scale, face.axisA), point.y / Component(scale, face.axisB), out _, out _);

        private void Step(Face face, Vector3 scale, float delta)
        {
            Vector2 limit = face.size * 0.5f - Vector2.one * DotRadius(face);

            for (int i = 0; i < face.position.Length; i++)
            {
                Vector2 position = face.position[i] + face.velocity[i] * delta;
                Vector2 velocity = face.velocity[i];

                if (Mathf.Abs(position.x) > limit.x) { position.x = Mathf.Clamp(position.x, -limit.x, limit.x); velocity.x = -velocity.x; }
                if (Mathf.Abs(position.y) > limit.y) { position.y = Mathf.Clamp(position.y, -limit.y, limit.y); velocity.y = -velocity.y; }

                if (!Inside(face, scale, position))
                {
                    position = face.position[i];
                    velocity = -velocity;
                }

                face.position[i] = position;
                face.velocity[i] = velocity;
            }
        }

        private bool Project(Face face, float x, float y, out Vector3 local)
        {
            float u = x / face.scaleA, v = y / face.scaleB;
            float depth = face.sign * 0.5f;

            if (face.surface != null)
            {
                if (!face.surface.Sample(u, v, out depth, out Vector3 normal))
                {
                    local = Vector3.zero;
                    return false;
                }

                if (normal.x != face.shownNormal.x || normal.y != face.shownNormal.y || normal.z != face.shownNormal.z)
                    SetLift(face, normal);
            }

            local = face.normal == 0 ? new Vector3(depth + face.lift.x, u + face.lift.y, v + face.lift.z)
                : face.normal == 1 ? new Vector3(u + face.lift.x, depth + face.lift.y, v + face.lift.z)
                : new Vector3(u + face.lift.x, v + face.lift.y, depth + face.lift.z);
            return true;
        }

        private static void SetLift(Face face, Vector3 normal)
        {
            Vector3 scale = face.scale;
            Vector3 world = new Vector3(normal.x / scale.x, normal.y / scale.y, normal.z / scale.z).normalized * SurfaceOffset;
            face.shownNormal = normal;
            face.lift = new Vector3(world.x / scale.x, world.y / scale.y, world.z / scale.z);
        }

        private void AddTriangle(int a, int b, int c)
        {
            int[] list = triangles[level];
            int at = triangleCounts[level];
            if (at + 3 > list.Length)
            {
                System.Array.Resize(ref list, list.Length * 2);
                triangles[level] = list;
            }

            list[at] = a; list[at + 1] = b; list[at + 2] = c;
            triangleCounts[level] = at + 3;
        }

        private void AddLine(Face face, Vector2 from, Vector2 to, float width)
        {
            float x = to.x - from.x, y = to.y - from.y;
            float length = Mathf.Sqrt(x * x + y * y);
            if (length < 1e-5f)
                return;

            float half = width * 0.5f / length;
            float sideX = -y * half, sideY = x * half;
            int segments = face.surface == null || face.surface.flat ? 1 : CurvedSegments;

            if (vertexCount + segments * 4 > vertices.Length)
                System.Array.Resize(ref vertices, vertices.Length * 2);

            bool lastHit = false;
            Vector3 lastLeft = Vector3.zero, lastRight = Vector3.zero;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float middleX = from.x + x * t, middleY = from.y + y * t;
                Vector3 right = Vector3.zero;
                bool hit = Project(face, middleX + sideX, middleY + sideY, out Vector3 left) && Project(face, middleX - sideX, middleY - sideY, out right);

                if (hit && lastHit)
                {
                    int start = vertexCount;
                    vertices[start] = lastLeft;
                    vertices[start + 1] = lastRight;
                    vertices[start + 2] = right;
                    vertices[start + 3] = left;
                    vertexCount += 4;
                    AddTriangle(start, start + 1, start + 2);
                    AddTriangle(start, start + 2, start + 3);
                }

                lastHit = hit;
                lastLeft = left;
                lastRight = right;
            }
        }

        private void AddDot(Face face, Vector2 center, float radius)
        {
            if (!Project(face, center.x, center.y, out Vector3 middle))
                return;

            if (vertexCount + DotSides + 1 > vertices.Length)
                System.Array.Resize(ref vertices, vertices.Length * 2);

            int start = vertexCount;
            vertices[vertexCount++] = middle;

            for (int i = 0; i < DotSides; i++)
                vertices[vertexCount++] = Project(face, center.x + dotEdges[i].x * radius, center.y + dotEdges[i].y * radius, out Vector3 rim) ? rim : middle;

            for (int i = 0; i < DotSides; i++)
                AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % DotSides);
        }

        private static int ToLevel(float alpha) => Mathf.Clamp(Mathf.CeilToInt(alpha * Levels) - 1, 0, Levels - 1);

        private void LateUpdate()
        {
            if (background == null)
                return;

            Vector3 scale = background.lossyScale;
            if (scale.x <= 0f || scale.y <= 0f || scale.z <= 0f)
                return;

            if (!surfaceReady)
                PrepareSurfaces();

            float delta = Mathf.Min(Time.deltaTime, 0.05f);
            vertexCount = 0;
            System.Array.Clear(triangleCounts, 0, Levels);

            foreach (Face face in faces)
            {
                Resize(face, scale);
                Step(face, scale, delta);

                face.scale = scale;
                face.scaleA = Component(scale, face.axisA);
                face.scaleB = Component(scale, face.axisB);
                Vector3 outward = Vector3.zero;
                SetComponent(ref outward, face.normal, face.sign);
                SetLift(face, outward);

                float linkDistance = Mathf.Max(face.size.x, face.size.y) * 0.2f;
                float width = LineWidth(face), radius = DotRadius(face);

                Vector2[] position = face.position;
                int[] neighbors = face.neighbors;
                int count = position.Length, linkCount = 0;
                float linkSquared = linkDistance * linkDistance;
                System.Array.Clear(neighbors, 0, count);
                for (int i = 0; i < count; i++)
                {
                    float x = position[i].x, y = position[i].y;
                    for (int j = i + 1; j < count; j++)
                    {
                        float dx = x - position[j].x, dy = y - position[j].y;
                        float squared = dx * dx + dy * dy;
                        if (squared >= linkSquared)
                            continue;

                        neighbors[i]++;
                        neighbors[j]++;
                        if (linkCount == links.Length)
                            System.Array.Resize(ref links, linkCount * 2);
                        links[linkCount++] = (i, j, Mathf.Sqrt(squared));
                    }
                }

                for (int i = 0, link = 0; i < count; i++)
                {
                    level = ToLevel(1f / (1f + 0.3f * neighbors[i]));
                    AddDot(face, position[i], radius);

                    for (; link < linkCount && links[link].a == i; link++)
                    {
                        int j = links[link].b;
                        float crowd = 1f / (1f + 0.15f * (neighbors[i] + neighbors[j]));
                        level = ToLevel((1f - links[link].distance / linkDistance) * 0.8f * crowd * 2f);
                        AddLine(face, position[i], position[j], width);
                    }
                }
            }

            mesh.Clear();
            mesh.SetVertices(vertices, 0, vertexCount);
            mesh.subMeshCount = Levels;
            for (int i = 0; i < Levels; i++)
                mesh.SetTriangles(triangles[i], 0, triangleCounts[i], i, false);
            mesh.RecalculateBounds();

            Color color = (outlineMenuGradient ?? buttonColors[1]).GetCurrentColor();
            if (color == shownColor)
                return;

            shownColor = color;
            for (int i = 0; i < Levels; i++)
                materials[i].color = new Color(color.r, color.g, color.b, (i + 1) / (float)Levels);
        }
    }
}
