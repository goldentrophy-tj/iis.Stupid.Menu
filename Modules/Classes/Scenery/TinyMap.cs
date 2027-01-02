/*
 * ii's Stupid Menu  Modules/Classes/Scenery/TinyMap.cs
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

using iiMenu.Modules.Classes.Textures;
using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Logs = iiMenu.Core.Logs;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Scenery
{
    /// <summary>A simpler copy of the loaded map in a few sizes of detail, and the piece of it a round table can show.</summary>
    public sealed class TinyMap : IDisposable
    {
        // How big the smallest thing in each copy is, in meters
        public static readonly float[] Details = { 0.35f, 0.9f, 2.4f };
        private const string SliceKeyword = "_GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z";
        private const int Wide = 256, High = 128, MostShown = 160000, AtOnce = 3, Sides = 32;
        private static readonly int atlasId = Shader.PropertyToID("_BaseMap_Atlas"), mapId = Shader.PropertyToID("_BaseMap"), tintId = Shader.PropertyToID("_BaseColor");

        private struct Face
        {
            public Vector3 a, b, c;
            public ushort color;
        }

        private sealed class Use
        {
            public Matrix4x4 place;
            public int first;
            public Paint[] paints;
        }

        private class Paint
        {
            public Color32 color;
            public Color32[] layers;
            public Color tint;
        }

        private readonly Dictionary<Mesh, List<Use>> wanted = new Dictionary<Mesh, List<Use>>();
        private readonly Queue<Mesh> queue = new Queue<Mesh>();
        private readonly Dictionary<Texture, Paint> pictures = new Dictionary<Texture, Paint>();
        private readonly List<Material> materials = new List<Material>();
        private readonly Cells[] cells = new Cells[Details.Length];
        private readonly object gate = new object();
        private Face[][] faces;
        private int reading, painting;
        private bool finishing, cutting, gone;
        private Texture2D palette;
        private Material material;

        public readonly Mesh mesh;
        public Material Material => material;
        public bool Ready => faces != null;
        public bool Busy => cutting;
        public int Count => faces == null ? 0 : faces[0].Length;

        // Corners that fall into the same small cube become one corner in the middle of them
        private sealed class Cells
        {
            public readonly float size;
            private readonly Dictionary<Vector3Int, int> index = new Dictionary<Vector3Int, int>();
            private readonly List<Vector3> sums = new List<Vector3>();
            private readonly List<int> counts = new List<int>();
            private readonly HashSet<(int, int, int)> known = new HashSet<(int, int, int)>();
            private readonly List<(int a, int b, int c, ushort color)> triangles = new List<(int, int, int, ushort)>();

            public Cells(float size) => this.size = size;

            private int Cell(Vector3 place)
            {
                Vector3Int key = Vector3Int.FloorToInt(place / size);
                if (!index.TryGetValue(key, out int at))
                {
                    index[key] = at = sums.Count;
                    sums.Add(Vector3.zero);
                    counts.Add(0);
                }
                sums[at] += place;
                counts[at]++;
                return at;
            }

            public void Add(Vector3 a, Vector3 b, Vector3 c, ushort color)
            {
                int i = Cell(a), k = Cell(b), m = Cell(c);
                if (i == k || k == m || i == m)
                    return;
                int low = Math.Min(i, Math.Min(k, m)), high = Math.Max(i, Math.Max(k, m));
                if (known.Add((low, i + k + m - low - high, high)))
                    triangles.Add((i, k, m, color));
            }

            public Face[] Finish()
            {
                Face[] made = new Face[triangles.Count];
                for (int i = 0; i < made.Length; i++)
                {
                    (int a, int b, int c, ushort color) = triangles[i];
                    Face face = new Face { a = sums[a] / counts[a], b = sums[b] / counts[b], c = sums[c] / counts[c] };
                    Vector3 normal = Vector3.Cross(face.b - face.a, face.c - face.a).normalized;
                    float light = 0.72f + 0.28f * Mathf.Abs(normal.y) + 0.1f * normal.x;
                    face.color = Pack((color >> 10) / 31f * light, (color >> 5 & 31) / 31f * light, (color & 31) / 31f * light);
                    made[i] = face;
                }
                return made;
            }
        }

        private static ushort Pack(float r, float g, float b) => (ushort)(Mathf.RoundToInt(Mathf.Clamp01(r) * 31f) << 10 | Mathf.RoundToInt(Mathf.Clamp01(g) * 31f) << 5 | Mathf.RoundToInt(Mathf.Clamp01(b) * 31f));

        public TinyMap(IEnumerable<MeshRenderer> renderers)
        {
            for (int i = 0; i < cells.Length; i++)
                cells[i] = new Cells(Details[i]);
            mesh = new Mesh { name = "iiMenu_TinyMap", indexFormat = IndexFormat.UInt32 };
            mesh.MarkDynamic();
            palette = new Texture2D(Wide, High, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            Color32[] colors = new Color32[Wide * High];
            for (int i = 0; i < colors.Length; i++)
                colors[i] = new Color32((byte)((i >> 10) * 255 / 31), (byte)((i >> 5 & 31) * 255 / 31), (byte)((i & 31) * 255 / 31), 255);
            palette.SetPixels32(colors);
            palette.Apply(false, true);
            material = new Material(ToyPlayer.UnlitShader) { color = Color.white, mainTexture = palette };
            // Walls are only there from their front, so you can look over the ones on your side
            material.SetFloat("_Cull", (float)CullMode.Back);

            foreach (MeshRenderer renderer in renderers)
                Want(renderer);
            foreach (Mesh one in wanted.Keys)
                queue.Enqueue(one);
        }

        private void Want(MeshRenderer renderer)
        {
            if (!renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
                return;
            renderer.GetSharedMaterials(materials);
            Use use = new Use { place = renderer.isPartOfStaticBatch ? Matrix4x4.identity : renderer.localToWorldMatrix, first = renderer.isPartOfStaticBatch ? renderer.subMeshStartIndex : 0, paints = new Paint[materials.Count] };
            bool any = false;
            for (int i = 0; i < materials.Count; i++)
                any |= (use.paints[i] = PaintOf(materials[i])) != null;
            if (!any)
                return;
            if (!wanted.TryGetValue(filter.sharedMesh, out List<Use> uses))
                wanted[filter.sharedMesh] = uses = new List<Use>();
            uses.Add(use);
        }

        private Paint PaintOf(Material from)
        {
            if (from == null)
                return null;
            Color tint = from.HasColor(tintId) ? from.GetColor(tintId) : Color.white;
            if (from.renderQueue >= (int)RenderQueue.Transparent && tint.a < 0.1f)
                return null;
            if (from.HasTexture(atlasId) && from.HasFloat("_BaseMap_AtlasSlice"))
            {
                (Texture atlas, float slice) = RealisticTextures.MapTexture(from);
                if (atlas is Texture2DArray array)
                {
                    Paint all = Picture(array);
                    return from.IsKeywordEnabled(SliceKeyword) ? new Later(all, -1, tint) : new Later(all, (int)slice, tint);
                }
            }
            if (from.HasTexture(mapId) && from.GetTexture(mapId) is Texture2D flat)
                return new Later(Picture(flat), 0, tint);
            bool water = from.name.IndexOf("water", StringComparison.OrdinalIgnoreCase) >= 0;
            return new Paint { color = water ? new Color32(70, 140, 176, 255) : (Color32)tint, tint = Color.white };
        }

        // The colors of a picture are only known once the graphics card answered
        private sealed class Later : Paint
        {
            private readonly Paint from;
            private readonly int slice;

            public Later(Paint from, int slice, Color tint) => (this.from, this.slice, this.tint) = (from, slice, tint);

            public Color32 Of(int layer)
            {
                int at = slice < 0 ? layer : slice;
                return from.layers != null && at >= 0 && at < from.layers.Length ? from.layers[at] : new Color32(128, 124, 118, 255);
            }

            public bool Merged => slice < 0;
        }

        private Paint Picture(Texture texture)
        {
            if (pictures.TryGetValue(texture, out Paint known))
                return known;
            Paint paint = pictures[texture] = new Paint();
            painting++;
            if (texture is Texture2DArray atlas)
                SceneryFiles.Print(atlas, prints =>
                {
                    painting--;
                    if (prints != null)
                        paint.layers = Average(prints);
                });
            else
            {
                RenderTexture small = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(texture, small);
                AsyncGPUReadback.Request(small, 0, TextureFormat.RGBA32, request =>
                {
                    painting--;
                    RenderTexture.ReleaseTemporary(small);
                    if (!request.hasError)
                        paint.layers = Average(request.GetData<uint>().ToArray());
                });
            }
            return paint;
        }

        internal static Color32[] Average(uint[] prints)
        {
            Color32[] colors = new Color32[prints.Length / SceneryFiles.PrintSize];
            for (int i = 0; i < colors.Length; i++)
            {
                int r = 0, g = 0, b = 0;
                for (int k = 0; k < SceneryFiles.PrintSize; k++)
                {
                    uint print = prints[i * SceneryFiles.PrintSize + k];
                    r += (int)(print & 255);
                    g += (int)(print >> 8 & 255);
                    b += (int)(print >> 16 & 255);
                }
                colors[i] = new Color32((byte)(r / SceneryFiles.PrintSize), (byte)(g / SceneryFiles.PrintSize), (byte)(b / SceneryFiles.PrintSize), 255);
            }
            return colors;
        }

        /// <summary>Reads a few meshes at a time. Call it every frame until Ready.</summary>
        public void Update()
        {
            if (painting > 0 || gone)
                return;
            while (reading < AtOnce && queue.Count > 0)
            {
                Mesh next = queue.Dequeue();
                if (next == null)
                    continue;
                List<Use> uses = wanted[next];
                string title = next.name;
                if (MapMesh.Read(next, read =>
                {
                    if (read == null || gone)
                    {
                        reading--;
                        return;
                    }
                    Task.Run(() => Add(read, uses)).ContinueWith(task =>
                    {
                        reading--;
                        if (task.IsFaulted)
                            Logs.LogError($"Tabletop Map could not read {title}: {task.Exception?.GetBaseException()}");
                    }, TaskScheduler.FromCurrentSynchronizationContext());
                }))
                    reading++;
            }
            if (finishing || reading > 0 || queue.Count > 0)
                return;
            finishing = true;
            Task.Run(() => Array.ConvertAll(cells, one => one.Finish())).ContinueWith(task =>
            {
                faces = task.IsFaulted ? new[] { Array.Empty<Face>(), Array.Empty<Face>(), Array.Empty<Face>() } : task.Result;
                Array.Clear(cells, 0, cells.Length);
                wanted.Clear();
                pictures.Clear();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void Add(MapMesh read, List<Use> uses)
        {
            foreach (Use use in uses)
                for (int i = 0; i < use.paints.Length && use.first + i < read.subs.Length; i++)
                {
                    Paint paint = use.paints[i];
                    if (paint == null)
                        continue;
                    Later later = paint as Later;
                    int[] triangles = read.Triangles(use.first + i);
                    int layer = int.MinValue;
                    bool mirrored = use.place.determinant < 0f;
                    ushort color = 0;
                    lock (gate)
                        for (int t = 0; t + 2 < triangles.Length; t += 3)
                        {
                            int now = later != null && later.Merged ? read.Layer(triangles[t]) : 0;
                            if (now != layer)
                            {
                                layer = now;
                                Color32 base32 = later != null ? later.Of(layer) : paint.color;
                                color = Pack(base32.r / 255f * paint.tint.r, base32.g / 255f * paint.tint.g, base32.b / 255f * paint.tint.b);
                            }
                            Vector3 a = use.place.MultiplyPoint3x4(read.Place(triangles[t])), b = use.place.MultiplyPoint3x4(read.Place(triangles[t + 1])), c = use.place.MultiplyPoint3x4(read.Place(triangles[t + 2]));
                            if (mirrored)
                                (b, c) = (c, b);
                            foreach (Cells one in cells)
                                one.Add(a, b, c, color);
                        }
                }
        }

        /// <summary>Puts everything around the middle in the mesh, in meters from it.</summary>
        public void Cut(Vector3 middle, float radius, float below, float above, Action done)
        {
            if (!Ready || cutting || gone)
                return;
            cutting = true;
            Face[] all = faces[radius <= 22f ? 0 : radius <= 60f ? 1 : 2];
            Task.Run(() =>
            {
                List<Vector3> places = new List<Vector3>();
                List<Vector2> uvs = new List<Vector2>();
                float reach = radius * radius;
                Vector3[] shape = new Vector3[Sides + 8], spare = new Vector3[Sides + 8];
                for (int i = 0; i < all.Length && places.Count < MostShown * 3; i++)
                {
                    Vector3 a = all[i].a - middle, b = all[i].b - middle, c = all[i].c - middle;
                    int before = places.Count;
                    if (In(a, reach, below, above) && In(b, reach, below, above) && In(c, reach, below, above))
                    {
                        places.Add(a);
                        places.Add(b);
                        places.Add(c);
                    }
                    else if (!Clip(a, b, c, radius, below, above, ref shape, ref spare, places))
                        continue;
                    Vector2 uv = new Vector2((all[i].color % Wide + 0.5f) / Wide, (all[i].color / Wide + 0.5f) / High);
                    for (int k = before; k < places.Count; k++)
                        uvs.Add(uv);
                }
                int[] order = new int[places.Count];
                for (int i = 0; i < order.Length; i++)
                    order[i] = i;
                return (places, uvs, order);
            }).ContinueWith(task =>
            {
                cutting = false;
                if (gone || task.IsFaulted)
                    return;
                mesh.Clear();
                mesh.SetVertices(task.Result.places);
                mesh.SetUVs(0, task.Result.uvs);
                mesh.SetTriangles(task.Result.order, 0, false);
                mesh.bounds = new Bounds(new Vector3(0f, (above - below) * 0.5f, 0f), new Vector3(radius * 2f, above + below, radius * 2f));
                done();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // Cuts off what sticks out of the round table
        internal static bool Clip(Vector3 a, Vector3 b, Vector3 c, float radius, float below, float above, ref Vector3[] shape, ref Vector3[] spare, List<Vector3> places)
        {
            if (Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > radius || Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < -radius || Mathf.Min(a.z, Mathf.Min(b.z, c.z)) > radius || Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < -radius)
                return false;
            (shape[0], shape[1], shape[2]) = (a, b, c);
            int count = Cut(shape, 3, Vector3.up, above, spare);
            count = Cut(spare, count, Vector3.down, below, shape);
            for (int i = 0; i < Sides && count > 2; i++)
            {
                float angle = i * Mathf.PI * 2f / Sides;
                count = Cut(shape, count, new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)), radius, spare);
                (shape, spare) = (spare, shape);
            }
            for (int i = 1; i + 1 < count; i++)
            {
                places.Add(shape[0]);
                places.Add(shape[i]);
                places.Add(shape[i + 1]);
            }
            return count > 2;
        }

        private static int Cut(Vector3[] from, int count, Vector3 way, float limit, Vector3[] to)
        {
            int made = 0;
            for (int i = 0; i < count; i++)
            {
                Vector3 a = from[i], b = from[(i + 1) % count];
                float one = Vector3.Dot(a, way) - limit, two = Vector3.Dot(b, way) - limit;
                if (one <= 0f)
                    to[made++] = a;
                if (one <= 0f != two <= 0f)
                    to[made++] = Vector3.Lerp(a, b, one / (one - two));
            }
            return made;
        }

        private static bool In(Vector3 place, float reach, float below, float above) => place.x * place.x + place.z * place.z < reach && place.y > -below && place.y < above;

        public void Dispose()
        {
            gone = true;
            Object.Destroy(mesh);
            Object.Destroy(material);
            Object.Destroy(palette);
        }
    }
}
