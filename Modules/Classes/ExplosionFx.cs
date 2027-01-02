/*
 * ii's Stupid Menu  Modules/Classes/ExplosionFx.cs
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

using iiMenu.Modules.Classes.Anime;
using iiMenu.Modules.Classes.Gore;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Libraries.Audio;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes
{
    /// <summary>Megumin's Explosion from KonoSuba: the tower of magic circles, the staff, and everything from the beam to the mushroom cloud.</summary>
    public static class ExplosionFx
    {
        public const float Reach = 22f, Fuse = 0.95f, BuildUp = 5f;
        private const float BeamAt = 0.45f, Length = 16f;
        private const int CircleSize = 1024, CloudSize = 512;

        private static readonly List<Blast> blasts = new List<Blast>();
        private static readonly int baseColor = Shader.PropertyToID("_BaseColor"), baseMapPlace = Shader.PropertyToID("_BaseMap_ST");

        public static bool Busy => blasts.Count > 0;

        // Friends only get a place, a turn and a charge, and a turn around the up axis means nothing here, so the scale of the caster hides in it
        public static Quaternion Pack(float scale) => Quaternion.Euler(0f, Mathf.Clamp(Mathf.Log(Mathf.Max(scale, 0.01f), 2f) * 25f, -170f, 170f), 0f);
        public static float Unpack(Quaternion turn) => Mathf.Pow(2f, Mathf.DeltaAngle(0f, turn.eulerAngles.y) / 25f);

        private static float Ease(float from, float to, float value) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));

        #region Drawing in the background

        private sealed class Shape
        {
            public Vector3[] points;
            public Vector2[] uvs;
            public int[] triangles;

            public Mesh Make()
            {
                Mesh mesh = new Mesh { name = "iiMenu_Explosion", vertices = points, uv = uvs, triangles = triangles };
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                return mesh;
            }
        }

        private sealed class Drawn
        {
            public byte[] swirl, runes, clouds, fade, dome, scorch, star, ramp;
            public Shape cap, stem, skirt, halo, column;
        }

        private static Task<Drawn> drawing;
        private static bool ready;
        private static Texture2D swirl, runes, clouds, fade, dome, scorch, star, ramp;
        private static Mesh capMesh, stemMesh, skirtMesh, haloMesh, columnMesh, ballMesh;
        private static Material swirlMaterial, runeMaterial, cloudMaterial, fadeMaterial, domeMaterial, scorchMaterial, starMaterial, smokeMaterial, vaporMaterial, dimMaterial, flashMaterial;
        private static MeshRenderer dim, flash;
        private static MaterialPropertyBlock block;
        private static float flashedAt = -99f;

        /// <summary>Draws everything on another thread and then uploads it. Worth calling early and often, so it is done before the first circle opens.</summary>
        public static void Prepare() => Ready();

        private static void Draw()
        {
            if (drawing != null)
                return;
            ToyKit.Warm("gather", "plasma", "railgun", "blast", "rumble");
            drawing = Task.Run(() => new Drawn
            {
                swirl = Paint(CircleSize, Swirl),
                runes = Paint(CircleSize, Runes),
                clouds = Paint(CloudSize, Clouds),
                fade = Paint(128, (x, y, radius, angle) => new Color(1f, 1f, 1f, Mathf.Pow(0.5f - y * 0.5f, 2f) * (0.5f + 0.5f * Noise(Mathf.Abs(x) * 14f, 3f)))),
                dome = Paint(256, (x, y, radius, angle) => new Color(1f, Mathf.Lerp(0.98f, 0.84f, radius), Mathf.Lerp(0.72f, 0.22f, radius), radius > 1f ? 0f : Mathf.Lerp(0.95f, 0.5f, radius) * Mathf.InverseLerp(1f, 0.93f, radius) + 0.4f * Band(radius, 0.94f, 0.04f))),
                scorch = Paint(CloudSize, Scorch),
                star = Paint(64, (x, y, radius, angle) => new Color(1f, 1f, 1f, Mathf.Clamp01(1f - radius) * Mathf.Clamp01(0.035f / (Mathf.Abs(x * y) * 6f + 0.02f) - 0.05f))),
                ramp = Paint(256, Ramp, false),
                cap = Cap(),
                stem = Stem(),
                skirt = Torus(0.2f, 8.5f, 0.75f),
                halo = Halo(),
                column = Column()
            });
        }

        private static bool Ready()
        {
            if (ready)
                return true;
            Draw();
            if (!drawing.IsCompleted)
                return false;
            Drawn drawn = drawing.Result;
            Texture2D Upload(byte[] bytes, int size, bool mips = true)
            {
                Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, mips) { wrapMode = TextureWrapMode.Clamp, filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear, anisoLevel = mips ? 8 : 0 };
                texture.LoadRawTextureData(bytes);
                texture.Apply(false, true);
                return texture;
            }
            Material Mix(Texture texture, bool additive, int queue)
            {
                Material material = ToyKit.Blended(texture, additive);
                material.renderQueue = queue;
                return material;
            }

            swirl = Upload(drawn.swirl, CircleSize);
            runes = Upload(drawn.runes, CircleSize);
            clouds = Upload(drawn.clouds, CloudSize);
            fade = Upload(drawn.fade, 128);
            dome = Upload(drawn.dome, 256);
            scorch = Upload(drawn.scorch, CloudSize);
            star = Upload(drawn.star, 64);
            ramp = Upload(drawn.ramp, 256, false);
            capMesh = drawn.cap.Make();
            stemMesh = drawn.stem.Make();
            skirtMesh = drawn.skirt.Make();
            haloMesh = drawn.halo.Make();
            columnMesh = drawn.column.Make();
            ballMesh = new ToyMesh().Ball(Vector3.zero, Vector3.one, Color.white, glow: true).Build();

            // The dark layer goes under everything here and the flash on top of it
            dimMaterial = Mix(null, false, 2985);
            cloudMaterial = Mix(clouds, false, 2990);
            scorchMaterial = Mix(scorch, false, 2991);
            smokeMaterial = Mix(ramp, false, 2995);
            smokeMaterial.SetFloat("_ZWrite", 1f);
            smokeMaterial.SetFloat("_Cull", 2f);
            vaporMaterial = Mix(fade, false, 2996);
            swirlMaterial = Mix(swirl, true, 3001);
            runeMaterial = Mix(runes, true, 3001);
            fadeMaterial = Mix(fade, true, 3002);
            domeMaterial = Mix(dome, true, 3003);
            starMaterial = new Material(ToyPlayer.SpriteShader) { mainTexture = star, renderQueue = 3004 };
            flashMaterial = Mix(null, false, 3100);
            block = new MaterialPropertyBlock();
            drawing = Task.FromResult<Drawn>(null);
            return ready = true;
        }

        private static byte[] Paint(int size, Func<float, float, float, float, Color> pixel, bool mips = true)
        {
            List<byte> all = new List<byte>(size * size * (mips ? 6 : 4));
            Color[] level = new Color[size * size];
            Parallel.For(0, size, row =>
            {
                for (int column = 0; column < size; column++)
                {
                    float x = (column + 0.5f) / size * 2f - 1f, y = (row + 0.5f) / size * 2f - 1f;
                    level[row * size + column] = pixel(x, y, Mathf.Sqrt(x * x + y * y), Mathf.Atan2(y, x));
                }
            });
            while (true)
            {
                foreach (Color color in level)
                {
                    Color32 small = color;
                    all.Add(small.r);
                    all.Add(small.g);
                    all.Add(small.b);
                    all.Add(small.a);
                }
                if (!mips || size == 1)
                    return all.ToArray();
                size /= 2;
                Color[] next = new Color[size * size];
                for (int i = 0; i < next.Length; i++)
                {
                    int at = i / size * 2 * size * 2 + i % size * 2;
                    next[i] = (level[at] + level[at + 1] + level[at + size * 2] + level[at + size * 2 + 1]) * 0.25f;
                }
                level = next;
            }
        }

        private static float Hash(int x, int y, int z = 0)
        {
            unchecked
            {
                uint value = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
                value = (value ^ value >> 13) * 1274126177;
                return ((value ^ value >> 16) & 0xFFFFFF) / 16777216f;
            }
        }

        private static float Noise(float x, float y)
        {
            int left = Mathf.FloorToInt(x), low = Mathf.FloorToInt(y);
            float u = Mathf.SmoothStep(0f, 1f, x - left), v = Mathf.SmoothStep(0f, 1f, y - low);
            return Mathf.Lerp(Mathf.Lerp(Hash(left, low), Hash(left + 1, low), u), Mathf.Lerp(Hash(left, low + 1), Hash(left + 1, low + 1), u), v);
        }

        private static float Layers(float x, float y) => Noise(x, y) * 0.55f + Noise(x * 2.1f + 9f, y * 2.1f) * 0.29f + Noise(x * 4.3f, y * 4.3f + 5f) * 0.16f;

        /// <summary>Round billows like a cauliflower, 1 on top of one and 0 in the gaps.</summary>
        private static float Billow(Vector3 at)
        {
            int cx = Mathf.FloorToInt(at.x), cy = Mathf.FloorToInt(at.y), cz = Mathf.FloorToInt(at.z);
            float best = 1f;
            for (int x = cx - 1; x <= cx + 1; x++)
                for (int y = cy - 1; y <= cy + 1; y++)
                    for (int z = cz - 1; z <= cz + 1; z++)
                        best = Mathf.Min(best, (new Vector3(x + Hash(x, y, z), y + Hash(x, y, z + 77), z + Hash(x, y, z + 191)) - at).sqrMagnitude);
            return Mathf.Sqrt(Mathf.Max(0f, 1f - best * 1.35f));
        }

        private static float Band(float value, float at, float width) => Mathf.Clamp01(1.4f - Mathf.Abs(value - at) / width);
        private static float Aura(float value, float at, float width) => Mathf.Exp(-Mathf.Abs(value - at) / width);

        // Red at the edge of a line, then orange and yellow, and white where it is brightest
        private static Color Heat(float ink)
        {
            Color color = ink < 0.35f ? Color.Lerp(new Color(0.75f, 0.06f, 0.02f), new Color(0.95f, 0.27f, 0.06f), ink / 0.35f)
                : ink < 0.8f ? Color.Lerp(new Color(0.95f, 0.27f, 0.06f), new Color(1f, 0.78f, 0.3f), (ink - 0.35f) / 0.45f)
                : Color.Lerp(new Color(1f, 0.78f, 0.3f), new Color(1f, 0.99f, 0.9f), (ink - 0.8f) / 0.4f);
            color.a = Mathf.Clamp01(ink * 1.25f);
            return color;
        }

        // The circle of the show: a bright ring in the middle and curved arms that run into a ragged burning rim
        private static Color Swirl(float x, float y, float radius, float angle)
        {
            if (radius > 1f)
                return Color.clear;
            float wild = (Layers(x * 7f + 20f, y * 7f + 20f) - 0.5f) * 0.045f;
            float ink = Mathf.Max(Band(radius, 0.265f, 0.017f) * 1.25f, Aura(radius, 0.265f, 0.02f) * 0.55f);
            float rim = Mathf.Max(Band(radius + wild, 0.925f, 0.014f), Band(radius - wild * 1.3f, 0.895f, 0.009f) * 0.85f);
            ink = Mathf.Max(ink, Mathf.Max(rim, Aura(radius, 0.91f, 0.035f) * 0.45f));
            if (radius > 0.27f && radius < 0.93f)
            {
                const int arms = 14;
                float t = (radius - 0.27f) / 0.65f, bend = 0.25f + 1.35f * t * t * t, slope = radius * 4.05f * t * t / 0.65f;
                float slot = Mathf.PI * 2f / arms, off = Mathf.Repeat(angle - bend + wild * 2f + slot * 0.5f, slot) - slot * 0.5f;
                float away = Mathf.Abs(off) * radius / Mathf.Sqrt(1f + slope * slope);
                ink = Mathf.Max(ink, Band(away, 0f, 0.004f + 0.011f * t) * (0.5f + 0.4f * t));
                ink = Mathf.Max(ink, Aura(away, 0f, 0.018f) * 0.3f);
                for (int set = 0; set < 3; set++)
                {
                    float thread = (angle + (set - 1.3f) * (0.9f + set) * t) * 17f / (Mathf.PI * 2f) + set * 0.37f;
                    int which = Mathf.FloorToInt(Mathf.Repeat(thread, 17f));
                    float line = Mathf.Abs(Mathf.Repeat(thread, 1f) - 0.2f - 0.6f * Hash(which, set)) * radius * Mathf.PI * 2f / 17f;
                    if (Hash(which, set, 5) > 0.35f)
                        ink = Mathf.Max(ink, Band(line, 0f, 0.0028f) * 0.42f * (1f - t * 0.5f));
                }
            }
            return Heat(Mathf.Max(ink, radius < 0.93f ? 0.045f : 0f));
        }

        // The second circle: a braided rope around a band of made up letters and a star
        private static Color Runes(float x, float y, float radius, float angle)
        {
            if (radius > 1f)
                return Color.clear;
            float wave = Mathf.Sin(angle * 44f) * 0.013f;
            float ink = Mathf.Max(Band(radius, 0.965f + wave, 0.007f), Band(radius, 0.965f - wave, 0.007f)) * 0.9f;
            ink = Mathf.Max(ink, Mathf.Max(Band(radius, 0.9f, 0.006f), Band(radius, 0.72f, 0.008f)) * 0.85f);
            ink = Mathf.Max(ink, Mathf.Max(Band(radius, 0.3f, 0.014f) * 1.2f, Aura(radius, 0.3f, 0.02f) * 0.5f));
            ink = Mathf.Max(ink, Aura(radius, 0.94f, 0.03f) * 0.35f);

            const int letters = 30;
            if (radius > 0.73f && radius < 0.89f)
            {
                float turn = Mathf.Repeat(angle / (Mathf.PI * 2f), 1f) * letters;
                int letter = Mathf.FloorToInt(turn);
                Vector2 at = new Vector2((turn - letter - 0.5f) * 0.17f, radius - 0.81f);
                for (int stroke = 0; stroke < 4; stroke++)
                {
                    Vector2 Corner(int end) => new Vector2((Mathf.Floor(Hash(letter, stroke, end) * 3f) - 1f) * 0.045f, (Mathf.Floor(Hash(letter, stroke, end + 9) * 3f) - 1f) * 0.052f);
                    Vector2 from = Corner(0), line = Corner(1) - from;
                    float along = line.sqrMagnitude < 0.0001f ? 0f : Mathf.Clamp01(Vector2.Dot(at - from, line) / line.sqrMagnitude);
                    ink = Mathf.Max(ink, Band((at - from - line * along).magnitude, 0f, 0.006f) * 0.95f);
                }
            }

            // A seven pointed star that touches the band of letters
            if (radius < 0.72f)
                for (int side = 0; side < 7; side++)
                {
                    float line = radius * Mathf.Cos(angle - side * Mathf.PI * 2f / 7f), reach = 0.72f * Mathf.Cos(Mathf.PI * 3f / 7f);
                    ink = Mathf.Max(ink, Band(line, reach, 0.006f) * 0.7f);
                }
            return Heat(Mathf.Max(ink, 0.03f));
        }

        private static Color Clouds(float x, float y, float radius, float angle)
        {
            float turn = 3.2f * (1f - radius) * (1f - radius) + radius, sin = Mathf.Sin(turn), cos = Mathf.Cos(turn);
            float thick = Layers((x * cos - y * sin) * 4.5f + 30f, (x * sin + y * cos) * 4.5f + 30f);
            float cover = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.6f, thick)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 0.55f, radius));
            Color color = Color.Lerp(new Color(0.16f, 0.07f, 0.05f), new Color(0.43f, 0.28f, 0.17f), Mathf.InverseLerp(0.45f, 0.8f, thick));
            color = Color.Lerp(new Color(1f, 0.5f, 0.16f), color, Mathf.InverseLerp(0.08f, 0.5f, radius + (thick - 0.5f) * 0.3f));
            color.a = cover * 0.92f;
            return color;
        }

        private static Color Scorch(float x, float y, float radius, float angle)
        {
            float rough = Layers(x * 6f + 40f, y * 6f + 40f);
            float cracks = Mathf.Abs(Layers(x * 9f + 11f, y * 9f + 60f) - 0.5f);
            Color color = Color.Lerp(new Color(0.09f, 0.06f, 0.05f), new Color(0.2f, 0.12f, 0.08f), rough);
            color = Color.Lerp(color, new Color(1f, 0.42f, 0.08f), Mathf.Clamp01(1f - cracks / 0.035f) * Mathf.Clamp01(1.25f - radius * 1.7f));
            color.a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 0.6f, radius + (rough - 0.5f) * 0.5f)) * 0.93f;
            return color;
        }

        // Left to right the cloud cools down, bottom to top is from its gaps to its lit side
        private static readonly (float at, Color32 deep, Color32 low, Color32 high, Color32 top)[] cooling =
        {
            (0f, new Color32(255, 214, 90, 255), new Color32(255, 240, 140, 255), new Color32(255, 252, 214, 255), new Color32(255, 255, 250, 255)),
            (0.14f, new Color32(196, 34, 10, 255), new Color32(255, 170, 40, 255), new Color32(255, 240, 130, 255), new Color32(255, 253, 225, 255)),
            (0.3f, new Color32(128, 28, 10, 255), new Color32(226, 92, 22, 255), new Color32(255, 190, 80, 255), new Color32(255, 238, 170, 255)),
            (0.5f, new Color32(84, 34, 22, 255), new Color32(160, 74, 38, 255), new Color32(222, 140, 88, 255), new Color32(246, 204, 150, 255)),
            (0.72f, new Color32(70, 52, 50, 255), new Color32(102, 76, 70, 255), new Color32(142, 116, 108, 255), new Color32(184, 162, 152, 255)),
            (1f, new Color32(74, 66, 74, 255), new Color32(100, 88, 94, 255), new Color32(130, 124, 134, 255), new Color32(168, 170, 186, 255))
        };

        private static Color Ramp(float x, float y, float radius, float angle)
        {
            float u = x * 0.5f + 0.5f, v = y * 0.5f + 0.5f;
            int step = 0;
            while (step < cooling.Length - 2 && u > cooling[step + 1].at)
                step++;
            float blend = Mathf.InverseLerp(cooling[step].at, cooling[step + 1].at, u);
            Color Tone(Color32 before, Color32 after) => Color.Lerp(before, after, blend);
            Color color = Tone(cooling[step].deep, cooling[step + 1].deep);
            // Narrow blends keep the painted bands of a cartoon
            color = Color.Lerp(color, Tone(cooling[step].low, cooling[step + 1].low), Mathf.InverseLerp(0.24f, 0.31f, v));
            color = Color.Lerp(color, Tone(cooling[step].high, cooling[step + 1].high), Mathf.InverseLerp(0.47f, 0.55f, v));
            return Color.Lerp(color, Tone(cooling[step].top, cooling[step + 1].top), Mathf.InverseLerp(0.7f, 0.79f, v));
        }

        /// <summary>A closed sheet of points. The place gives its position for two numbers from 0 to 1 and how deep in a gap it is.</summary>
        private static Shape Sheet(int around, int along, Func<float, float, (Vector3 point, float crest, float hot)> place)
        {
            int wide = around + 1, count = wide * (along + 1);
            Shape shape = new Shape { points = new Vector3[count], uvs = new Vector2[count], triangles = new int[around * along * 6] };
            float[] crests = new float[count], heats = new float[count];
            Parallel.For(0, along + 1, row =>
            {
                for (int column = 0; column < wide; column++)
                    (shape.points[row * wide + column], crests[row * wide + column], heats[row * wide + column]) = place(column % around / (float)around, row / (float)along);
            });
            int next = 0;
            Vector3[] normals = new Vector3[count];
            for (int row = 0; row < along; row++)
                for (int column = 0; column < around; column++)
                {
                    int a = row * wide + column, b = a + 1, c = a + wide, d = c + 1;
                    foreach ((int one, int two, int three) in new[] { (a, b, c), (b, d, c) })
                    {
                        shape.triangles[next++] = one;
                        shape.triangles[next++] = two;
                        shape.triangles[next++] = three;
                        Vector3 normal = Vector3.Cross(shape.points[two] - shape.points[one], shape.points[three] - shape.points[one]);
                        normals[one] += normal;
                        normals[two] += normal;
                        normals[three] += normal;
                    }
                }
            Vector3 light = new Vector3(-0.45f, 0.8f, -0.4f).normalized;
            for (int i = 0; i < count; i++)
            {
                float lit = Vector3.Dot(normals[i].normalized, light) * 0.5f + 0.5f;
                shape.uvs[i] = new Vector2(-0.3f * heats[i], Mathf.Clamp(0.1f + lit * 0.45f + (crests[i] - 0.55f) * 0.95f, 0.02f, 0.98f));
            }
            return shape;
        }

        private static Shape Cap() => Sheet(128, 72, (u, v) =>
        {
            float turn = u * Mathf.PI * 2f, tilt = v * Mathf.PI;
            Vector3 way = new Vector3(Mathf.Sin(tilt) * Mathf.Cos(turn), Mathf.Cos(tilt), Mathf.Sin(tilt) * Mathf.Sin(turn));
            float big = Billow(way * 2.8f + Vector3.one * 5f), small = Billow(way * 6.5f + Vector3.one * 30f);
            Vector3 point = way * (0.74f + 0.19f * big + 0.08f * small);
            point.y *= way.y > 0f ? 0.7f : 0.46f;
            return (point, big * 0.6f + small * 0.4f, Mathf.Clamp01(-way.y * 1.3f + 0.2f) * 0.8f + (1f - big) * 0.35f);
        });

        private static Shape Stem() => Sheet(48, 30, (u, v) =>
        {
            float turn = u * Mathf.PI * 2f, height = 1f - v, wide = 0.5f + 1.1f * Mathf.Pow(1f - height, 5f) + 0.35f * Mathf.Pow(height, 4f);
            Vector3 way = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
            float big = Billow(way * 1.7f + new Vector3(8f, height * 4f, 8f)), small = Billow(way * 3.6f + new Vector3(50f, height * 9f, 50f));
            return (way * (wide * (0.72f + 0.24f * big + 0.1f * small)) + Vector3.up * height, big * 0.6f + small * 0.4f, 0.35f + height * 0.5f);
        });

        private static Shape Torus(float thick, float lumps, float flat) => Sheet(lumps > 0f ? 300 : 48, lumps > 0f ? 22 : 12, (u, v) =>
        {
            float turn = u * Mathf.PI * 2f, roll = -v * Mathf.PI * 2f;
            Vector3 way = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)), side = way * Mathf.Cos(roll) + Vector3.up * (Mathf.Sin(roll) * flat);
            if (lumps <= 0f)
                return (way + side * thick, 0.5f, 0f);
            float big = Billow((way + side * thick) * lumps + Vector3.one * 60f), small = Billow((way + side * thick) * (lumps * 2.3f) + Vector3.one * 90f);
            return (way + side * (thick * (0.35f + 0.8f * big + 0.35f * small)), big * 0.6f + small * 0.4f, 0.15f);
        });

        // Thick on the outside and gone on the inside, like the rings of vapor around the cloud
        private static Shape Halo()
        {
            Shape shape = Torus(0.16f, 0f, 0.5f);
            for (int i = 0; i < shape.uvs.Length; i++)
                shape.uvs[i] = new Vector2(i % 49 / 48f, Mathf.Sin(i / 49 / 12f * Mathf.PI) * 0.98f + 0.01f);
            return shape;
        }

        // An open tube, one wide and one high, with the soft edge of its picture on top
        private static Shape Column()
        {
            Shape shape = Sheet(40, 1, (u, v) => (new Vector3(Mathf.Cos(u * Mathf.PI * 2f), 1f - v, Mathf.Sin(u * Mathf.PI * 2f)), 0.5f, 0f));
            for (int i = 0; i < shape.uvs.Length; i++)
                shape.uvs[i] = new Vector2(i % 41 / 40f, i < 41 ? 0.98f : 0.02f);
            return shape;
        }

        #endregion

        #region Screen light

        // Around the head of the player, so both eyes see the same even color and nothing of the map has to be changed and put back
        private static void Cover(ref MeshRenderer cover, Material material, Color color)
        {
            if (cover == null)
            {
                if (color.a < 0.004f)
                    return;
                cover = ToyKit.Quad("iiMenu_ExplosionLight", ToyPlayer.Camera, material);
                cover.GetComponent<MeshFilter>().sharedMesh = ballMesh;
            }
            cover.enabled = color.a >= 0.004f;
            if (!cover.enabled)
                return;
            // Smaller than this and the near plane would cut the corners of the view out of it
            float near = ToyPlayer.Camera.TryGetComponent(out Camera camera) ? camera.nearClipPlane * 3.5f : 0f;
            cover.transform.localScale = Vector3.one * ((Mathf.Max(0.06f * ToyPlayer.Scale, near) + 0.05f * ToyPlayer.Scale) / Mathf.Max(0.001f, ToyPlayer.Camera.lossyScale.x));
            Tint(cover, color);
        }

        private static void Tint(Renderer renderer, Color color, float cool = 0f)
        {
            block.SetColor(baseColor, color);
            block.SetVector(baseMapPlace, new Vector4(1f, 1f, cool, 0f));
            renderer.SetPropertyBlock(block);
        }

        private static float dark, bright;
        private static Color brightColor;

        private static void Darken(float amount, Vector3 from) =>
            dark = Mathf.Max(dark, amount * Mathf.Clamp(1.7f - Vector3.Distance(from, ToyPlayer.Head) / 220f, 0f, 1f));

        #endregion

        #region Circles

        // How high and how wide each circle of the tower is, measured from the show with the top one as 1
        private static readonly (float height, float width, bool letters)[] tower =
        {
            (0.05f, 0.62f, false), (0.27f, 0.32f, true), (0.38f, 0.56f, false), (0.51f, 0.7f, true), (0.62f, 0.5f, false), (0.72f, 0.36f, true), (0.81f, 0.23f, false), (1f, 1f, false)
        };

        /// <summary>The tower of circles, one unit being a meter. The ones low down open first and the wide one on top is last.</summary>
        public sealed class Tower
        {
            private const float High = Reach * 1.2f, Wide = Reach * 1.6f;
            private readonly Transform holder;
            private readonly AudioSource drone;
            private readonly string share;
            private MeshRenderer[] circles;
            private MeshRenderer sky, core, glare, halo;
            private float emberAt;
            private int opened;

            public Tower(Transform holder, bool silent = false, string share = null)
            {
                this.holder = holder;
                this.share = share;
                if (silent)
                    return;
                drone = ToyWorld.Speaker("Drone", holder);
                drone.loop = true;
                drone.minDistance = 14f;
                drone.maxDistance = 200f;
                SharedSounds.Share(drone, share);
            }

            private void Make()
            {
                circles = new MeshRenderer[tower.Length];
                for (int i = 0; i < circles.Length; i++)
                    circles[i] = ToyKit.Quad("Circle", holder, tower[i].letters ? runeMaterial : swirlMaterial);
                sky = ToyKit.Quad("Sky", holder, cloudMaterial);
                core = ToyKit.Quad("Core", holder, fadeMaterial);
                core.GetComponent<MeshFilter>().sharedMesh = columnMesh;
                halo = ToyKit.Quad("Halo", holder, ToyKit.Glow);
                glare = ToyKit.Quad("Glare", holder, ToyKit.Glow);
            }

            public void Show(float charge, float gather = 0f, float shine = 1f)
            {
                if (!Ready())
                    return;
                if (circles == null)
                    Make();
                float scale = holder.lossyScale.x, time = Time.time;
                int open = 0;
                for (int i = 0; i < circles.Length; i++)
                {
                    float grown = Mathf.Clamp01(charge * 1.05f * circles.Length - i), back = 1f - grown;
                    if (grown > 0f)
                        open++;
                    circles[i].enabled = grown > 0f && shine > 0f;
                    // Overshoots a little and spins in fast, then keeps turning slowly
                    float size = 1f - back * back * back + 0.35f * Mathf.Sin(grown * Mathf.PI) * back;
                    float way = i % 2 == 0 ? 1f : -1f;
                    circles[i].transform.localPosition = Vector3.up * (tower[i].height * High);
                    circles[i].transform.localRotation = Quaternion.Euler(0f, time * 11f * way + i * 71f, 0f) * Quaternion.Euler(90f + 5f * (1.4f - tower[i].width), 0f, way * (time * (14f + 26f * (1f - tower[i].width)) + back * back * 260f));
                    circles[i].transform.localScale = Vector3.one * (tower[i].width * Wide * size * (1f - 0.12f * gather));
                    Tint(circles[i], new Color(1.25f, 0.9f, 0.62f, 1f) * ((1f + 0.7f * back + 0.6f * gather) * shine));
                }
                if (open > opened && drone != null)
                    ToyWorld.Play("plasma", holder.position + Vector3.up * (tower[open - 1].height * High * scale), 0.8f, 0.45f + open * 0.05f, share: share);
                opened = open;

                float power = Ease(0f, 1f, charge);
                sky.transform.localPosition = Vector3.up * (High * 1.18f);
                sky.transform.localRotation = Quaternion.Euler(-90f, time * -5f, 0f);
                sky.transform.localScale = Vector3.one * (Wide * (1.5f + power * 0.9f));
                Tint(sky, new Color(1f, 1f, 1f, power * shine));

                core.transform.localScale = new Vector3(0.55f + gather, High * (0.35f + 0.75f * power) * 1.6f, 0.55f + gather);
                Tint(core, new Color(1f, 0.72f, 0.3f, power * shine));
                Face(halo, holder.position + Vector3.up * (1.5f * scale), Reach * (0.9f + 0.7f * gather), Reach * (0.9f + 0.7f * gather));
                Tint(halo, new Color(1f, 0.09f, 0.03f, 0.8f * power * shine));
                Face(glare, holder.position + Vector3.up * (0.5f * scale), Reach * (0.7f + 2.1f * gather) * power, Reach * (0.13f - 0.05f * gather));
                Tint(glare, new Color(1f, 0.93f, 0.75f, power * shine));
                Darken((0.92f * Ease(0f, 0.6f, charge) + 0.05f * Mathf.Min(1f, gather)) * shine, holder.position);

                if (drone != null)
                {
                    if (!drone.isPlaying)
                    {
                        drone.clip = ToyKit.Sound("gather");
                        drone.Play();
                    }
                    drone.pitch = 0.75f + 0.75f * charge;
                    drone.volume = (0.35f + 0.65f * charge) * ToyWorld.Volume;
                }
                if (time < emberAt)
                    return;
                emberAt = time + Mathf.Lerp(0.09f, 0.025f, charge);
                Vector3 out_ = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * (Random.Range(0.15f, 0.75f) * Reach * scale);
                ToyWorld.Puff(holder.position + out_, (Vector3.up * Random.Range(4f, 9f) - out_ / scale * 0.35f) * scale, Random.value < 0.3f ? new Color(1f, 0.85f, 0.5f) : new Color(1f, 0.36f, 0.1f), Random.Range(0.15f, 0.45f) * scale, Random.Range(1f, 2.2f));
            }
        }

        // Turned to the head, not to an eye, and only around the up axis so it does not roll with the view
        private static void Face(MeshRenderer renderer, Vector3 position, float wide, float high)
        {
            renderer.transform.position = position;
            Vector3 look = position - ToyPlayer.Head;
            if (look.sqrMagnitude > 0.01f)
                renderer.transform.rotation = Quaternion.LookRotation(look);
            renderer.transform.localScale = new Vector3(wide, high, 1f);
        }

        #endregion

        #region Staff

        /// <summary>The staff in the hand of the caster, with the magic that streams into its tip. Its age tells how far the spell is.</summary>
        public sealed class Staff
        {
            private const int Streams = 7, Steps = 14;
            private static readonly Vector3 tip = new Vector3(0f, 0f, 0.88f);
            private readonly Transform holder;
            private readonly LineRenderer[] streams = new LineRenderer[Streams];
            private readonly Vector3[] points = new Vector3[Steps];
            private readonly MeshRenderer orb, shine;
            private MeshRenderer circle;
            private ParticleSystem stars;
            private float starAt;

            public Staff(Transform holder)
            {
                this.holder = holder;
                Color32 wood = ToyKit.Rgb(150, 86, 44), light = ToyKit.Rgb(214, 146, 74), wrap = ToyKit.Rgb(236, 226, 206);
                ToyMesh mesh = new ToyMesh().Tube(new Vector3(0f, 0f, -0.6f), new Vector3(0f, 0f, 0.7f), 0.014f, 0.022f, wood)
                    .Tube(new Vector3(0f, 0f, -0.12f), new Vector3(0f, 0f, 0.36f), 0.021f, 0.024f, wrap);
                Vector3 Curl(float turn) => tip + new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)) * (0.13f + 0.012f * turn);
                for (int i = 0; i < 12; i++)
                {
                    float at = Mathf.PI + 0.35f - i * 0.4f;
                    mesh.Tube(Curl(at), Curl(at - 0.42f), 0.034f - i * 0.0018f, 0.0322f - i * 0.0018f, i % 4 == 3 ? light : wood, 6);
                }
                mesh.Ball(tip, Vector3.one * 0.055f, ToyKit.Rgb(210, 24, 66), glow: true).Make("Staff", holder);
                orb = ToyKit.Quad("Orb", holder, ToyKit.Glow);
                shine = ToyKit.Quad("Shine", holder, ToyKit.Glow);
                orb.enabled = shine.enabled = false;

                for (int i = 0; i < Streams; i++)
                {
                    GameObject child = new GameObject("Stream");
                    child.transform.SetParent(holder, false);
                    LineRenderer line = streams[i] = child.AddComponent<LineRenderer>();
                    line.sharedMaterial = AnimeFx.LineMaterial;
                    line.positionCount = Steps;
                    line.shadowCastingMode = ShadowCastingMode.Off;
                    line.startColor = i % 3 == 0 ? new Color(0.35f, 0.95f, 1f, 0f) : new Color(0.04f, 0.1f, 0.6f, 0f);
                    line.endColor = i % 3 == 0 ? new Color(0.8f, 1f, 1f, 0.95f) : new Color(0.12f, 0.4f, 1f, 0.9f);
                    line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.15f));
                }
            }

            public void Show(float age)
            {
                if (!Ready())
                    return;
                if (circle == null)
                {
                    orb.enabled = shine.enabled = true;
                    circle = ToyKit.Quad("Circle", holder, swirlMaterial);
                    stars = Stars(holder);
                }
                float scale = holder.lossyScale.x, charge = Ease(0f, BuildUp, age), time = Time.time;
                Vector3 at = holder.TransformPoint(tip);
                float pulse = 1f + 0.06f * Mathf.Sin(time * 5f);
                Face(orb, at, (0.28f + 0.5f * charge) * pulse, (0.28f + 0.5f * charge) * pulse);
                Tint(orb, new Color(0.6f, 0.17f, 1f, 0.4f + 0.55f * charge));
                Face(shine, at, 0.12f + 0.26f * charge, 0.12f + 0.26f * charge);
                Tint(shine, new Color(1f, 0.9f, 1f, 0.5f + 0.5f * charge));

                float open = Ease(2.2f, 3.2f, age);
                circle.enabled = open > 0f;
                circle.transform.localPosition = tip + Vector3.forward * 0.3f;
                circle.transform.localRotation = Quaternion.Euler(0f, 0f, time * 50f + (1f - open) * 200f);
                circle.transform.localScale = Vector3.one * (0.95f * open);
                Tint(circle, new Color(0.8f, 0.6f, 0.4f, 1f));

                for (int i = 0; i < Streams; i++)
                {
                    float strong = Mathf.Clamp01(age * 1.4f - i * 0.25f);
                    for (int step = 0; step < Steps; step++)
                    {
                        float t = step / (Steps - 1f), far = (1f - t) * (1f - t) * 1.5f * strong;
                        float turn = i * Mathf.PI * 2f / Streams + time * 1.7f + (1f - t) * 2.4f;
                        points[step] = holder.TransformPoint(tip + new Vector3(Mathf.Cos(turn) * far, Mathf.Sin(turn) * far, far * 0.7f));
                    }
                    streams[i].SetPositions(points);
                    streams[i].widthMultiplier = (i % 3 == 0 ? 0.018f : 0.06f) * strong * scale;
                }

                if (time < starAt)
                    return;
                starAt = time + 0.07f;
                stars.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitSphere * (1.9f * scale),
                    velocity = Random.insideUnitSphere * (0.25f * scale),
                    startColor = starColors[Random.Range(0, starColors.Length)],
                    startSize = Random.Range(0.08f, 0.3f) * scale,
                    startLifetime = Random.Range(0.5f, 1.1f),
                    rotation = Random.Range(-20f, 20f)
                }, 1);
            }
        }

        private static readonly Color[] starColors = { new Color(0.35f, 1f, 0.8f), new Color(1f, 0.4f, 1f), new Color(1f, 0.92f, 0.45f), new Color(0.55f, 0.6f, 1f) };

        private static ParticleSystem Stars(Transform parent)
        {
            GameObject child = new GameObject("Stars");
            child.transform.SetParent(parent, false);
            ParticleSystem system = child.AddComponent<ParticleSystem>();
            system.Stop();
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 24;
            main.playOnAwake = false;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0f)));
            ParticleSystemRenderer renderer = child.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = starMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return system;
        }

        #endregion

        #region Blast

        private sealed class Blast
        {
            public readonly bool Guest;
            public readonly Vector3 Place;
            public float Age;
            public readonly GameObject Holder;
            private readonly float power, scale, reach;
            private readonly Tower tower;
            private MeshRenderer cap, stem, skirt, shell, glow, wall, ground, scorchMark;
            private MeshRenderer[] halos, beams;
            private bool struck, burst;

            public Blast(Vector3 place, float power, float scale, bool guest)
            {
                Place = place;
                Guest = guest;
                this.power = Mathf.Clamp(power, 0.2f, 1f);
                this.scale = scale;
                reach = Reach * this.power;
                Holder = new GameObject("iiMenu_Explosion");
                Holder.transform.SetParent(ToyWorld.Root, false);
                Holder.transform.position = place;
                Holder.transform.localScale = Vector3.one * scale;
                tower = new Tower(Holder.transform, true);
            }

            private MeshRenderer Part(string name, Mesh mesh, Material material)
            {
                MeshRenderer renderer = ToyKit.Quad(name, Holder.transform, material);
                if (mesh != null)
                    renderer.GetComponent<MeshFilter>().sharedMesh = mesh;
                renderer.enabled = false;
                return renderer;
            }

            private void Make()
            {
                cap = Part("Cap", capMesh, smokeMaterial);
                stem = Part("Stem", stemMesh, smokeMaterial);
                skirt = Part("Dust", skirtMesh, smokeMaterial);
                halos = new[] { Part("Ring", haloMesh, vaporMaterial), Part("Ring", haloMesh, vaporMaterial) };
                beams = new[] { Part("Beam", columnMesh, fadeMaterial), Part("Beam", columnMesh, fadeMaterial) };
                wall = Part("Shockwave", columnMesh, fadeMaterial);
                shell = Part("Dome", null, domeMaterial);
                glow = Part("Glow", null, ToyKit.Glow);
                Mesh floor = Floor();
                OwnedAssets.Track(Holder, floor);
                ground = Part("Ground", floor, ToyKit.Glow);
                scorchMark = Part("Crater", floor, scorchMaterial);
            }

            // Follows the ground, since a flat mark that big would be buried in every slope
            private Mesh Floor()
            {
                const int rings = 9, sides = 28;
                Shape shape = Sheet(sides, rings, (u, v) =>
                {
                    Vector3 way = new Vector3(Mathf.Cos(u * Mathf.PI * 2f), 0f, Mathf.Sin(u * Mathf.PI * 2f)) * v;
                    return (way, way.x, way.z);
                });
                float top = reach * 0.22f * scale;
                for (int i = 0; i < shape.points.Length; i++)
                {
                    Vector3 flat = shape.points[i];
                    shape.uvs[i] = new Vector2(flat.x * 0.5f + 0.5f, flat.z * 0.5f + 0.5f);
                    Vector3 from = Place + flat * (reach * scale) + Vector3.up * top;
                    float height = Physics.Raycast(from, Vector3.down, out RaycastHit hit, top * 3f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? hit.point.y - Place.y : 0f;
                    shape.points[i].y = (height + 0.06f * scale) / (reach * scale);
                }
                return shape.Make();
            }

            private static void Smoke(MeshRenderer part, Vector3 position, Vector3 size, float cool, float alpha)
            {
                part.enabled = alpha > 0.01f && size.x > 0.01f;
                part.transform.localPosition = position;
                part.transform.localScale = size;
                Tint(part, new Color(1f, 1f, 1f, alpha), cool);
            }

            private static void Light(MeshRenderer part, Color color)
            {
                part.enabled = color.a > 0.01f;
                Tint(part, color);
            }

            public bool Animate(float delta)
            {
                Age += delta;
                if (Holder == null || Age > Fuse + Length)
                    return false;
                if (!Ready())
                    return true;
                if (cap == null)
                    Make();
                if (Age < Fuse)
                    Fall();
                else
                    Burst(Age - Fuse);
                return true;
            }

            // Dead silence with only a red glow and a white line, then the beam
            private void Fall()
            {
                float gather = Ease(0f, 0.3f, Age), down = Ease(BeamAt, BeamAt + 0.2f, Age);
                tower.Show(power, gather);
                if (Age > BeamAt && !struck)
                {
                    struck = true;
                    Speak("railgun", 0.7f, 0.5f);
                }
                float high = reach * 6f, wide = reach * (0.05f + 0.09f * Ease(BeamAt + 0.1f, Fuse, Age));
                for (int i = 0; i < beams.Length; i++)
                {
                    float thin = i == 0 ? 1f : 0.45f;
                    beams[i].transform.localPosition = Vector3.up * (high * 0.6f * (1f - down));
                    beams[i].transform.localScale = new Vector3(wide * thin, high, wide * thin);
                    Light(beams[i], i == 0 ? new Color(1f, 0.42f, 0.07f, down) : new Color(1f, 0.93f, 0.62f, down));
                }
                ground.transform.localScale = Vector3.one * (reach * 1.3f);
                Light(ground, new Color(1f, 0.3f, 0.045f, down * 0.9f));
            }

            private void Burst(float age)
            {
                float grow = 1f - Mathf.Exp(-age * 3.2f), rise = Ease(0.5f, 6.5f, age), alpha = 1f - Ease(Length - 5f, Length - 0.3f, age), cool = Mathf.Pow(Mathf.Clamp01(age / 9.5f), 1.25f) * 1.3f;
                if (!burst)
                {
                    burst = true;
                    Speak("blast", 1f, 1f);
                    Speak("rumble", 1f, 1f);
                    foreach (MeshRenderer part in beams)
                        part.enabled = false;
                    Shrapnel();
                }
                // The tower goes out in the flash
                if (age < 0.4f)
                    tower.Show(power, 1f, Mathf.Clamp01(1f - age * 4f));

                float ball = reach * (0.12f + 0.5f * grow + 0.14f * rise);
                Vector3 middle = Vector3.up * (reach * (0.12f + 0.3f * Ease(0.1f, 1.6f, age) + 0.62f * rise));
                Smoke(cap, middle, new Vector3(ball, ball * Mathf.Lerp(1.15f, 0.92f, rise), ball), cool * 0.94f, alpha);
                cap.transform.localRotation = Quaternion.Euler(0f, age * 2.5f, 0f);
                float neck = reach * Mathf.Lerp(0.1f, 0.34f, Ease(0.6f, 2.5f, age));
                Smoke(stem, Vector3.down * (reach * 0.04f), new Vector3(neck, middle.y - reach * 0.02f, neck), cool + 0.04f, age < 0.5f ? 0f : alpha);
                float spread = reach * (0.3f + 0.45f * grow + 0.07f * rise);
                Smoke(skirt, Vector3.up * (reach * 0.05f), new Vector3(spread, reach * (0.42f + 0.14f * grow), spread), cool * 1.15f + 0.05f, alpha);
                skirt.transform.localRotation = Quaternion.Euler(0f, age * -1.5f, 0f);

                for (int i = 0; i < halos.Length; i++)
                {
                    float open = Ease(0.7f + i * 0.35f, 6f, age);
                    float wide = reach * (0.5f + (1.05f - i * 0.25f) * open);
                    halos[i].transform.localPosition = middle + Vector3.up * (reach * (0.12f + 0.36f * i));
                    halos[i].transform.localScale = new Vector3(wide, wide * 0.8f, wide);
                    Light(halos[i], new Color(1f, 0.74f - age * 0.02f, 0.45f + age * 0.03f, Ease(0.7f, 1.3f, age) * (1f - Ease(3.5f, 8f, age)) * 0.75f));
                }

                float shellOpen = 1f - Mathf.Pow(1f - Mathf.Clamp01(age / 0.75f), 3f);
                Face(shell, Place, reach * 2.3f * shellOpen, reach * 2.3f * shellOpen);
                Light(shell, new Color(1f, 1f, 0.8f, 1f - Ease(0.55f, 1.7f, age)));
                Face(glow, Place + middle * scale, reach * (4.5f - 1.5f * rise), reach * (4.5f - 1.5f * rise));
                Light(glow, new Color(1f, 0.42f, 0.1f, 0.8f * (1f - Ease(0.6f, 7f, age))));

                float sweep = reach * 6f * (1f - Mathf.Exp(-age * 2f));
                wall.transform.localScale = new Vector3(sweep, reach * 0.22f, sweep);
                Light(wall, new Color(1f, 0.68f, 0.36f, 0.9f * (1f - Ease(0.3f, 1.6f, age))));
                ground.transform.localScale = scorchMark.transform.localScale = Vector3.one * reach;
                Light(ground, new Color(1f, 0.38f, 0.07f, 0.9f * (1f - Ease(1f, 9f, age))));
                Light(scorchMark, new Color(1f, 1f, 1f, Ease(0.2f, 0.8f, age) * alpha));

                float near = Mathf.Clamp(1.25f - Vector3.Distance(Place, ToyPlayer.Head) / (reach * scale * 9f), 0.15f, 1f);
                if (age < 0.05f && Time.time > flashedAt + 2.5f)
                    flashedAt = Time.time - age;
                // One flash for everyone, even when friends blow things up together
                if (Time.time - flashedAt < 2.5f && age < 2.5f)
                {
                    float shown = Ease(0f, 0.05f, age) * (0.8f * (1f - Ease(0.12f, 0.45f, age)) + 0.19f * (1f - Ease(0.4f, 1.8f, age))) * near;
                    if (shown > bright)
                    {
                        bright = shown;
                        brightColor = Color.Lerp(new Color(1f, 0.98f, 0.9f), new Color(1f, 0.6f, 0.2f), Ease(0.15f, 0.8f, age));
                    }
                }
                Darken(0.95f * power * (1f - Ease(3.5f, 10f, age)), Place);

                float quake = (1.3f * Mathf.Exp(-age * 0.9f) + 0.45f * Mathf.Exp(-Mathf.Pow((age - 4.5f) / 2f, 2f))) * power;
                if (quake > 0.03f)
                {
                    ToyWorld.Shake(Place, quake, reach * scale * 8f);
                    float felt = Mathf.Clamp01(quake * near);
                    ToyPlayer.Vibrate(true, felt, 0.05f);
                    ToyPlayer.Vibrate(false, felt, 0.05f);
                }
            }

            private void Shrapnel()
            {
                for (int i = 0; i < 70; i++)
                {
                    Vector3 way = (Random.onUnitSphere + Vector3.up * 0.9f).normalized;
                    ToyWorld.Sparks(Place + way * (reach * 0.2f * scale), way, i % 3 == 0 ? new Color(1f, 0.92f, 0.6f) : new Color(1f, 0.45f, 0.1f), 1, reach * scale * 1.5f, 0.6f * scale, 3f);
                }
                for (int i = 0; i < 60; i++)
                {
                    Vector3 way = Random.insideUnitSphere + Vector3.up * 0.7f;
                    ToyWorld.Puff(Place + way * (reach * 0.6f * scale), way * (reach * 0.9f * scale), i % 2 == 0 ? new Color(1f, 0.55f, 0.15f) : new Color(1f, 0.85f, 0.45f), Random.Range(0.25f, 0.8f) * scale, Random.Range(3f, 8f));
                }
            }

            // Loud from far away too, which the shared speakers are not made for
            private void Speak(string sound, float volume, float pitch)
            {
                AudioSource source = ToyWorld.Speaker("Sound", Holder.transform);
                source.minDistance = reach * scale * 1.5f;
                source.maxDistance = 600f;
                source.spatialBlend = 0.75f;
                source.priority = 10;
                source.pitch = pitch;
                source.clip = ToyKit.Sound(sound);
                source.volume = volume * Mathf.Lerp(0.6f, 1f, power) * Mathf.Min(1f, ToyWorld.Volume * 1.6f);
                source.Play();
                SharedSounds.Share(source, AnimeFx.Share(Guest));
            }
        }

        public static void Begin(Vector3 place, float power, float scale, bool guest)
        {
            Prepare();
            blasts.Add(new Blast(place, power, scale, guest));
        }

        /// <summary>True when a blast here already shows everything, so the normal explosion only has to do its damage.</summary>
        public static bool Covers(Vector3 position)
        {
            foreach (Blast blast in blasts)
                if (blast.Age < Fuse + 3f && (blast.Place - position).sqrMagnitude < 9f * Mathf.Max(1f, ToyPlayer.Scale))
                    return true;
            return false;
        }

        /// <summary>Takes away your own blasts, for when the mod is turned off in the middle of one.</summary>
        public static void Stop()
        {
            for (int i = blasts.Count - 1; i >= 0; i--)
                if (!blasts[i].Guest)
                {
                    Object.Destroy(blasts[i].Holder);
                    blasts.RemoveAt(i);
                }
        }

        /// <summary>Runs after all circles were moved, since those also ask for a darker sky.</summary>
        public static void Update(float delta)
        {
            for (int i = blasts.Count - 1; i >= 0; i--)
                if (!blasts[i].Animate(delta))
                {
                    if (blasts[i].Holder != null)
                        Object.Destroy(blasts[i].Holder);
                    blasts.RemoveAt(i);
                }
            if (!ready)
                return;
            Cover(ref dim, dimMaterial, new Color(0.32f, 0.14f, 0.075f, Mathf.Min(dark, 0.975f)));
            brightColor.a = bright;
            Cover(ref flash, flashMaterial, brightColor);
            dark = bright = 0f;
        }

        public static void Free()
        {
            blasts.Clear();
            foreach (MeshRenderer cover in new[] { dim, flash })
                if (cover != null)
                    Object.Destroy(cover.gameObject);
            foreach (Object asset in new Object[] { swirl, runes, clouds, fade, dome, scorch, star, ramp, capMesh, stemMesh, skirtMesh, haloMesh, columnMesh, ballMesh, swirlMaterial, runeMaterial, cloudMaterial, fadeMaterial, domeMaterial, scorchMaterial, starMaterial, smokeMaterial, vaporMaterial, dimMaterial, flashMaterial })
                if (asset != null)
                    Object.Destroy(asset);
            dim = flash = null;
            drawing = null;
            ready = false;
            dark = bright = 0f;
        }

        #endregion
    }
}
