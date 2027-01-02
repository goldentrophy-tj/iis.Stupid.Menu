/*
 * ii's Stupid Menu  Modules/Classes/Minigames/MiniSurface.cs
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

using iiMenu.Modules.Classes.Gore;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Extensions;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Minigames
{
    /// <summary>The walls and floors of an arena with a picture on them, light from above, and shadows where things meet.</summary>
    public sealed class MiniSurface
    {
        private const float Cell = 1.5f;
        private static readonly float[] shades = { 0.12f, 0.35f, 0.8f };

        private sealed class Part
        {
            public readonly List<Vector3> points = new List<Vector3>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<Color> colors = new List<Color>();
            public readonly List<int> triangles = new List<int>();
        }

        private readonly MiniArena arena;
        private readonly Dictionary<MiniStuff, Part> parts = new Dictionary<MiniStuff, Part>();
        private readonly Dictionary<(int, int), List<MiniBlock>> near = new Dictionary<(int, int), List<MiniBlock>>();

        public MiniSurface(MiniArena arena)
        {
            this.arena = arena;
            foreach (MiniBlock block in arena.blocks)
            {
                if (block.ghost || block.glow)
                    continue;
                float reach = (block.shape == MiniShape.Box ? new Vector2(block.size.x, block.size.z).magnitude : block.size.x) * 0.5f + 1f;
                bool straight = block.shape == MiniShape.Box && block.yaw == 0f;
                float wide = straight ? block.size.x * 0.5f + 1f : reach, deep = straight ? block.size.z * 0.5f + 1f : reach;
                for (int x = Mathf.FloorToInt((block.center.x - wide) / Cell); x <= Mathf.FloorToInt((block.center.x + wide) / Cell); x++)
                    for (int z = Mathf.FloorToInt((block.center.z - deep) / Cell); z <= Mathf.FloorToInt((block.center.z + deep) / Cell); z++)
                    {
                        if (!near.TryGetValue((x, z), out List<MiniBlock> list))
                            near[(x, z)] = list = new List<MiniBlock>();
                        list.Add(block);
                    }
            }
        }

        private static float Away(MiniBlock block, Vector3 point)
        {
            Vector3 local = block.Local(point);
            float high = Mathf.Abs(local.y) - block.size.y * 0.5f, x, z;
            if (block.shape == MiniShape.Box)
            {
                x = Mathf.Abs(local.x) - block.size.x * 0.5f;
                z = Mathf.Abs(local.z) - block.size.z * 0.5f;
            }
            else
            {
                x = Mathf.Sqrt(local.x * local.x + local.z * local.z) - block.size.x * 0.5f;
                z = -1f;
            }
            float a = Mathf.Max(x, 0f), b = Mathf.Max(high, 0f), c = Mathf.Max(z, 0f);
            return Mathf.Sqrt(a * a + b * b + c * c);
        }

        private Color Lit(Vector3 at, Vector3 normal, Color32 color, bool glow)
        {
            if (glow)
                return ((Color)color).linear;
            float light = 0.5f + 0.5f * Vector3.Dot(normal, new Vector3(0.35f, 0.85f, -0.4f)), open = 1f;
            if (near.TryGetValue((Mathf.FloorToInt(at.x / Cell), Mathf.FloorToInt(at.z / Cell)), out List<MiniBlock> blocks))
                foreach (float far in shades)
                {
                    Vector3 probe = at + normal * far;
                    float free = far;
                    for (int i = 0; i < blocks.Count && free > 0f; i++)
                        free = Mathf.Min(free, Away(blocks[i], probe));
                    open -= (1f - free / far) * 0.2f;
                }
            float strength = Mathf.Lerp(0.6f, 1f, light) * open;
            foreach ((Vector3 lamp, float far) in arena.lamps)
            {
                Vector3 way = lamp - at;
                if (way.sqrMagnitude >= far * far)
                    continue;
                float away = way.magnitude / far;
                    strength += (1f - away) * (1f - away) * Mathf.Max(0f, 0.35f + 0.65f * Vector3.Dot(normal, way.normalized)) * open;
            }
            Color made = color;
            return new Color(Mathf.Min(1f, made.r * strength), Mathf.Min(1f, made.g * strength), Mathf.Min(1f, made.b * Mathf.Lerp(1.05f, 1f, strength) * strength)).linear;
        }

        private static float[] Cuts(float length, float edge, float step)
        {
            int inner = Mathf.Clamp(Mathf.CeilToInt((length - edge * 2f) / step), 1, 90), round = edge > 0f ? edge > 0.08f ? 4 : edge > 0.025f ? 2 : 1 : 0;
            List<float> cuts = new List<float>();
            for (int i = 0; i < round; i++)
                cuts.Add(edge * (1f - Mathf.Cos(i * Mathf.PI * 0.25f / round) / 1f) * 0.99f);
            for (int i = 0; i <= inner; i++)
                cuts.Add(edge + (length - edge * 2f) * i / inner);
            for (int i = round - 1; i >= 0; i--)
                cuts.Add(length - cuts[i]);
            return cuts.ToArray();
        }

        private Part Of(MiniStuff stuff) => parts.TryGetValue(stuff, out Part part) ? part : parts[stuff] = new Part();

        private void Grid(Part part, int columns, int rows, Func<int, int, (Vector3 at, Vector3 normal, Vector2 uv)> place, Color32 color, bool glow)
        {
            int start = part.points.Count;
            void Two(int a, int b, int c, int d, int e, int f)
            {
                part.triangles.Add(a);
                part.triangles.Add(b);
                part.triangles.Add(c);
                part.triangles.Add(d);
                part.triangles.Add(e);
                part.triangles.Add(f);
            }
            for (int row = 0; row <= rows; row++)
                for (int column = 0; column <= columns; column++)
                {
                    (Vector3 at, Vector3 normal, Vector2 uv) = place(column, row);
                    part.points.Add(at);
                    part.uvs.Add(uv);
                    part.colors.Add(Lit(at, normal, color, glow));
                }
            for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    int a = start + row * (columns + 1) + column, b = a + columns + 1;
                    // Cut from the corner that is further from the shadow, so shadows have no steps
                    if (part.colors[a].g + part.colors[b + 1].g > part.colors[a + 1].g + part.colors[b].g)
                        Two(a, b, b + 1, a, b + 1, a + 1);
                    else
                        Two(a, b, a + 1, a + 1, b, b + 1);
                }
        }

        public void Add(MiniBlock block)
        {
            Part part = Of(block.stuff);
            Quaternion turn = Quaternion.Euler(0f, block.yaw, 0f);
            float step = block.ghost ? 1f : 0.55f, scale = Sizes(block.stuff), edge = Mathf.Min(block.edge, Mathf.Min(block.size.x, Mathf.Min(block.size.y, block.size.z)) * 0.49f);
            Vector3 half = block.size * 0.5f, core = half - Vector3.one * edge;
            Vector2 shift = block.size.x + block.size.z < 9f ? new Vector2(block.center.x * 0.37f, block.center.z * 0.61f) : Vector2.zero;
            if (block.shape == MiniShape.Box)
            {
                for (int axis = 0; axis < 3; axis++)
                    for (int way = -1; way < 2; way += 2)
                    {
                        // Nobody sees the bottom of a floor
                        if (axis == 1 && way < 0 && block.Top < 0.2f)
                            continue;
                        int across = axis == 0 ? 2 : 0, up = axis == 1 ? 2 : 1;
                        // Strips are too thin to need points for shadows across
                        float[] wide = Cuts(block.size[across], edge, block.size[across] < 0.3f ? 9f : step), high = Cuts(block.size[up], edge, block.size[up] < 0.3f ? 9f : step);
                        bool flip = axis == 2 ? way > 0 : way < 0;
                        bool stand = axis != 1 && block.size.y > block.size[across] && (block.stuff == MiniStuff.Wood || block.stuff == MiniStuff.Planks) || axis == 1 && block.stuff != MiniStuff.Planks && block.size.z > block.size.x;
                        int sideAxis = axis, sideWay = way;
                        Grid(part, wide.Length - 1, high.Length - 1, (column, row) =>
                        {
                            Vector3 at = default;
                            at[sideAxis] = sideWay * half[sideAxis];
                            at[across] = (flip ? wide[wide.Length - 1 - column] : wide[column]) - half[across];
                            at[up] = high[row] - half[up];
                            Vector3 flat = at, normal = default;
                            normal[sideAxis] = sideWay;
                            if (edge > 0f)
                            {
                                Vector3 inside = new Vector3(Mathf.Clamp(at.x, -core.x, core.x), Mathf.Clamp(at.y, -core.y, core.y), Mathf.Clamp(at.z, -core.z, core.z));
                                normal = (at - inside).normalized;
                                at = inside + normal * edge;
                            }
                            Vector3 world = block.center + turn * at, place = block.yaw == 0f ? block.center + flat : flat;
                            Vector2 uv = new Vector2(place[across], place[up]) / scale + shift;
                            return (world, turn * normal, stand ? new Vector2(uv.y, uv.x) : uv);
                        }, block.color, block.glow);
                    }
                return;
            }

            int sides = block.shape == MiniShape.Hex ? 6 : block.size.x > 8f ? 72 : block.size.x < 0.3f ? 16 : 40;
            int round = edge > 0f ? 5 : 0, tall = Mathf.Clamp(Mathf.CeilToInt(block.size.y / step), 1, 20), rings = Mathf.Clamp(Mathf.CeilToInt(half.x / step), 2, 30);
            Vector3 Out(int column)
            {
                float angle = -column * Mathf.PI * 2f / sides;
                return turn * new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            }
            Grid(part, sides, tall, (column, row) => (block.center + Out(column) * half.x + Vector3.up * Mathf.Lerp(-half.y, half.y - edge, row / (float)tall), Out(column), new Vector2(Mathf.Round(Mathf.Max(1f, half.x * Mathf.PI * 2f / scale)) * column / sides, row / (float)tall * (block.size.y - edge) / scale)), block.color, block.glow);
            foreach (float way in new[] { 1f, -1f })
            {
                if (way < 0f && block.Top < 1.2f)
                    continue;
                float bend = way > 0f ? edge : 0f;
                int all = rings + (way > 0f ? round : 0);
                Grid(part, sides, all, (column, row) =>
                {
                    Vector3 out_ = Out(way > 0f ? column : -column);
                    float far = half.x - bend, angle = 0f;
                    if (row < all - rings)
                        angle = (1f - row / (float)round) * Mathf.PI * 0.5f;
                    else
                        far *= 1f - (row - (all - rings)) / (float)rings;
                    Vector3 normal = (out_ * Mathf.Sin(angle) + Vector3.up * (way * Mathf.Cos(angle))).normalized;
                    Vector3 at = block.center + out_ * (far + Mathf.Sin(angle) * bend) + Vector3.up * (way * half.y - bend + Mathf.Cos(angle) * bend);
                    return (at, normal, new Vector2(at.x, at.z) / scale);
                }, block.color, block.glow);
            }
        }

        public IEnumerable<(Mesh mesh, Material material)> Build()
        {
            foreach (KeyValuePair<MiniStuff, Part> pair in parts)
            {
                Mesh mesh = new Mesh { name = "iiMenu_Minigame" };
                if (pair.Value.points.Count > 65000)
                    mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(pair.Value.points);
                mesh.SetUVs(0, pair.Value.uvs);
                mesh.SetColors(pair.Value.colors);
                mesh.SetTriangles(pair.Value.triangles, 0);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                yield return (mesh, MaterialOf(pair.Key));
            }
        }

        #region Pictures

        private const int Size = 256;
        private static readonly Dictionary<MiniStuff, Material> materials = new Dictionary<MiniStuff, Material>();

        // How many meters one picture is wide
        private static float Sizes(MiniStuff stuff) => stuff switch { MiniStuff.Fabric => 0.5f, MiniStuff.Paper => 0.9f, MiniStuff.Wood => 1.4f, MiniStuff.Planks => 1.6f, MiniStuff.Grass => 1.7f, MiniStuff.Hazard => 1f, MiniStuff.Stone => 2f, _ => 2.4f };

        private static Material MaterialOf(MiniStuff stuff)
        {
            if (materials.TryGetValue(stuff, out Material material) && material != null)
                return material;
            material = new Material(GameObj.FindShader("Universal Render Pipeline/Particles/Unlit") ?? ToyPlayer.SpriteShader) { name = "iiMenu_" + stuff, color = Color.white };
            materials[stuff] = material;
            Fill(material, stuff);
            return material;
        }

        private static async void Fill(Material material, MiniStuff stuff)
        {
            Color32[] pixels = await Task.Run(() => Paint(stuff));
            if (material != null)
                Show(material, pixels);
        }

        private static void Show(Material material, Color32[] pixels)
        {
            Texture2D picture = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { name = material.name, filterMode = FilterMode.Trilinear, anisoLevel = 8, wrapMode = TextureWrapMode.Repeat };
            picture.SetPixels32(pixels);
            picture.Apply(true);
            picture.Compress(false);
            picture.Apply(false, true);
            material.mainTexture = picture;
        }

        public static void Free()
        {
            foreach (Material material in materials.Values)
                if (material != null)
                {
                    Object.Destroy(material.mainTexture);
                    Object.Destroy(material);
                }
            materials.Clear();
        }

        private static float Chance(int x, int y, int seed)
        {
            unchecked
            {
                int n = x * 374761393 + y * 668265263 + seed * 1274126177;
                n = (n ^ n >> 13) * 1274126177;
                return ((n ^ n >> 16) & 0xFFFF) / 65535f;
            }
        }

        private static int Wrap(int value, int count) => (value % count + count) % count;

        // Noise that fits together with itself at the edges
        private static float Noise(float u, float v, int wide, int high, int seed)
        {
            float x = u * wide, y = v * high;
            int a = Mathf.FloorToInt(x), b = Mathf.FloorToInt(y);
            float s = x - a, t = y - b;
            s = s * s * (3f - 2f * s);
            t = t * t * (3f - 2f * t);
            float At(int i, int j) => Chance(Wrap(a + i, wide), Wrap(b + j, high), seed);
            return Mathf.Lerp(Mathf.Lerp(At(0, 0), At(1, 0), s), Mathf.Lerp(At(0, 1), At(1, 1), s), t);
        }

        private static float Cloud(float u, float v, int wide, int high, int seed, int layers = 4)
        {
            float sum = 0f, size = 0.5f, all = 0f;
            for (int i = 0; i < layers; i++, size *= 0.5f)
            {
                sum += Noise(u, v, wide << i, high << i, seed + i) * size;
                all += size;
            }
            return sum / all;
        }

        // How far from the nearest of many points, for pebbles and stones
        private static (float far, float second, float which) Cells(float u, float v, int count, int seed)
        {
            float x = u * count, y = v * count, best = 9f, next = 9f, which = 0f;
            int a = Mathf.FloorToInt(x), b = Mathf.FloorToInt(y);
            for (int i = -1; i < 2; i++)
                for (int j = -1; j < 2; j++)
                {
                    int cx = Wrap(a + i, count), cy = Wrap(b + j, count);
                    float dx = a + i + 0.15f + Chance(cx, cy, seed) * 0.7f - x, dy = b + j + 0.15f + Chance(cx, cy, seed + 1) * 0.7f - y, far = Mathf.Sqrt(dx * dx + dy * dy);
                    if (far < best)
                    {
                        next = best;
                        best = far;
                        which = Chance(cx, cy, seed + 2);
                    }
                    else if (far < next)
                        next = far;
                }
            return (best, next, which);
        }

        private static float Soft(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        // high makes the light and dark sides of bumps, tone is how bright it is
        private static (float high, float tone) Look(MiniStuff stuff, float u, float v)
        {
            switch (stuff)
            {
                case MiniStuff.Planks:
                case MiniStuff.Wood:
                {
                    int boards = stuff == MiniStuff.Planks ? 8 : 1, board = Mathf.FloorToInt(v * boards);
                    float inside = v * boards - board, shift = Chance(board, 0, 5), along = u + shift, grain = Cloud(along, v, 3, stuff == MiniStuff.Planks ? 64 : 26, 11 + board * 3, 3), fine = Noise(along, v, 12, 128, 31);
                    float rings = 0.5f + 0.5f * Mathf.Sin((grain * 5f + Noise(along, v, 2, boards * 2, 40 + board) * 3f) * 6.283f);
                    float tone = 0.8f + grain * 0.16f - rings * 0.07f + (fine - 0.5f) * 0.09f, high = grain * 0.4f;
                    if (stuff == MiniStuff.Wood)
                        return (high, tone);
                    tone *= 0.84f + Chance(board, 1, 6) * 0.2f;
                    float end = Mathf.Abs(Mathf.Repeat(along, 1f) - 0.5f) * 1.6f, gap = Mathf.Min(Mathf.Min(inside, 1f - inside) * 0.2f, end);
                    return (high + Soft(0f, 0.014f, gap) * 1.6f, tone * Mathf.Lerp(0.42f, 1f, Soft(0.001f, 0.009f, gap)));
                }
                case MiniStuff.Plaster:
                    return (Cloud(u, v, 8, 8, 3, 5) * 1.3f, 0.93f + (Cloud(u, v, 3, 3, 9) - 0.5f) * 0.12f);
                case MiniStuff.Paper:
                {
                    // Stripes with a flower pattern in between
                    float stripe = Mathf.Repeat(u * 4f, 1f), x = Mathf.Repeat(u * 2f, 1f) * 2f - 1f, y = (Mathf.Repeat(v * 2f + Mathf.Floor(u * 2f) * 0.5f, 1f) * 2f - 1f) * 1f;
                    float angle = Mathf.Atan2(y, x), far = Mathf.Sqrt(x * x + y * y), petal = 0.46f + 0.17f * Mathf.Cos(angle * 4f) + 0.07f * Mathf.Cos(angle * 8f);
                    float flower = Soft(petal + 0.04f, petal - 0.04f, far) - Soft(petal - 0.1f, petal - 0.16f, far) + Soft(0.2f, 0.14f, far) + Soft(0.05f, 0.02f, Mathf.Abs(Mathf.Abs(x) + Mathf.Abs(y) - 0.98f));
                    float band = Soft(0.03f, 0.05f, Mathf.Min(stripe, 1f - stripe));
                    return (Noise(u, v, 90, 90, 4) * 0.25f, 0.83f + 0.14f * Mathf.Clamp01(flower) + 0.03f * band + (Cloud(u, v, 4, 4, 8) - 0.5f) * 0.06f);
                }
                case MiniStuff.Grass:
                {
                    float blades = Cloud(u + Noise(u, v, 9, 9, 2) * 0.05f, v, 110, 40, 5, 2), cross = Cloud(u, v + Noise(u, v, 9, 9, 7) * 0.05f, 48, 90, 15, 2), all = Mathf.Max(blades, cross);
                    return (all * 1.2f, 0.56f + all * 0.5f + (Cloud(u, v, 3, 3, 21) - 0.5f) * 0.24f);
                }
                case MiniStuff.Dirt:
                {
                    (float far, _, float which) = Cells(u, v, 18, 6);
                    float pebble = which > 0.62f ? Soft(0.34f, 0.1f, far) : 0f;
                    return (Cloud(u, v, 10, 10, 3, 5) * 3f + pebble * 2f, 0.72f + Cloud(u, v, 5, 5, 12) * 0.26f + pebble * 0.14f * (which - 0.5f) * 2f);
                }
                case MiniStuff.Stone:
                {
                    // Cut stones in rows
                    int row = Mathf.FloorToInt(v * 5f);
                    float shift = (row % 2) * 0.17f + Chance(row, 3, 2) * 0.08f, along = Mathf.Repeat(u + shift, 1f) * 3f, rough = Cloud(u, v, 12, 12, 30, 4);
                    int which = Mathf.FloorToInt(along);
                    float x = Mathf.Min(along - which, 1f - along + which) * 0.333f, y = Mathf.Min(v * 5f - row, 1f - v * 5f + row) * 0.2f, gap = Mathf.Min(x, y) + (rough - 0.5f) * 0.014f;
                    float tone = 0.76f + Chance(which, row, 9) * 0.2f + (rough - 0.5f) * 0.26f;
                    return (Soft(0f, 0.022f, gap) * 3.4f + rough * 2.2f, tone * Mathf.Lerp(0.5f, 1f, Soft(0.001f, 0.012f, gap)));
                }
                case MiniStuff.Rock:
                {
                    float rough = Cloud(u, v, 7, 7, 30, 5);
                    return (rough * 3.5f, 0.74f + rough * 0.28f);
                }
                case MiniStuff.Concrete:
                {
                    float rough = Cloud(u, v, 24, 24, 5, 3), stain = Cloud(u, v, 3, 2, 14, 4);
                    (float far, _, float which) = Cells(u, v, 26, 3);
                    float hole = which > 0.9f ? Soft(0.16f, 0.06f, far) : 0f, gap = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    return (rough * 0.9f - hole * 2f + Soft(0f, 0.006f, gap) * 2f, (0.78f + stain * 0.24f + (rough - 0.5f) * 0.08f - hole * 0.2f) * Mathf.Lerp(0.62f, 1f, Soft(0.001f, 0.005f, gap)));
                }
                case MiniStuff.Fabric:
                {
                    float x = Mathf.Sin(u * 6.283f * 32f), y = Mathf.Sin(v * 6.283f * 32f);
                    bool over = (Mathf.FloorToInt(u * 32f) + Mathf.FloorToInt(v * 32f)) % 2 == 0;
                    return ((over ? x : y) * 0.5f, 0.86f + 0.06f * (over ? Mathf.Abs(x) : Mathf.Abs(y)) + (Cloud(u, v, 8, 8, 3) - 0.5f) * 0.14f);
                }
                case MiniStuff.Metal:
                    return (Noise(u, v, 4, 128, 6) * 0.3f, 0.86f + (Cloud(u, v, 3, 90, 2, 2) - 0.5f) * 0.14f + (Cloud(u, v, 4, 4, 12) - 0.5f) * 0.1f);
                case MiniStuff.Hazard:
                {
                    float worn = Cloud(u, v, 9, 9, 3, 4), stripe = Mathf.Abs(Mathf.Repeat((u + v) * 3f, 1f) - 0.5f) * 2f;
                    return (0f, Mathf.Lerp(0.16f, 1f, Soft(0.45f, 0.5f, stripe)) * (worn > 0.64f ? 0.82f : 1f) + (worn > 0.66f ? 0.06f : 0f));
                }
                default:
                    return (0f, 1f);
            }
        }

        public static Color32[] Paint(MiniStuff stuff)
        {
            float[] high = new float[Size * Size], tone = new float[Size * Size];
            Color32[] pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    (high[y * Size + x], tone[y * Size + x]) = Look(stuff, (x + 0.5f) / Size, (y + 0.5f) / Size);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float slope = high[y * Size + x] - high[Wrap(y + 1, Size) * Size + Wrap(x - 1, Size)];
                    byte shade = (byte)(Mathf.Clamp01(tone[y * Size + x] + Mathf.Clamp(slope * 0.42f, -0.3f, 0.22f)) * 255f);
                    pixels[y * Size + x] = new Color32(shade, shade, shade, 255);
                }
            return pixels;
        }

        #endregion
    }
}
