/*
 * ii's Stupid Menu  Modules/Classes/Minigames/MiniFurniture.cs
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
using System;
using UnityEngine;
using static iiMenu.Modules.Classes.Toys.ToyKit;
using static iiMenu.Modules.Classes.Toys.ToyModels;

namespace iiMenu.Modules.Classes.Minigames
{
    /// <summary>What stands around in an arena. Everything has its foot at 0 and its front at -Z, in meters.</summary>
    public static class MiniFurniture
    {
        private static readonly Color32 brass = Rgb(214, 168, 78), iron = Rgb(72, 76, 86), steel = Rgb(168, 174, 186), black = Rgb(34, 35, 42), paper = Rgb(244, 238, 222), cream = Rgb(240, 226, 196), leaf = Rgb(66, 128, 62), warm = Rgb(255, 228, 170);

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static Vector2 P(float x, float y) => new Vector2(x, y);
        private static Color32 Mix(Color32 a, Color32 b, float t) => Color32.Lerp(a, b, t);

        /// <summary>A name for a model and its colors, for MiniArena.Model.</summary>
        public static string Key(string name, params Color32[] colors)
        {
            foreach (Color32 color in colors)
                name += "," + (color.r << 16 | color.g << 8 | color.b);
            return name;
        }

        private static ToyMesh Start(float line = 0.005f) => new ToyMesh().With(ToyFinish.Satin, line);

        private static void Leg(ToyMesh m, Vector3 top, float tall, float thick, Color32 wood) =>
            m.With(ToyFinish.Gloss).Turned(top, Vector3.down, wood, 0.004f, P(0f, 0f), P(thick, 0f), P(thick * 1.1f, tall * 0.25f), P(thick * 0.6f, tall * 0.55f), P(thick * 0.75f, tall * 0.9f), P(thick * 0.5f, tall), P(0f, tall));

        private static Func<Vector3, Color32> Grain(float seed, bool up = false) => at => ToyMesh.Part(Clouds(up ? V(at.x * 26f + seed, at.y * 2.5f, at.z * 26f) : V(at.x * 2.5f + seed, at.y * 26f, at.z * 26f), 3) * 1.7f - 0.35f);

        public static ToyMesh Sofa(float wide, Color32 cloth, Color32 wood)
        {
            ToyMesh m = Start(0.006f);
            Color32 dark = Mix(cloth, black, 0.18f), light = Mix(cloth, cream, 0.14f);
            m.With(ToyFinish.Matte).Block(V(0f, 0.25f, 0.02f), V(wide - 0.05f, 0.26f, 0.8f), 0.06f, dark);
            int seats = wide > 1.4f ? 2 : 1;
            float each = (wide - 0.38f) / seats;
            for (int i = 0; i < seats; i++)
            {
                float x = (i - (seats - 1) * 0.5f) * each;
                m.Block(V(x, 0.46f, -0.06f), V(each - 0.008f, 0.19f, 0.68f), 0.075f, cloth, steps: 6).At(V(x, 0.77f, 0.24f), V(9f, 0f, 0f)).Block(Vector3.zero, V(each - 0.012f, 0.5f, 0.2f), 0.085f, cloth, steps: 6).At(Vector3.zero);
                m.With(ToyFinish.Gloss, 0.002f).Orb(V(x, 0.8f, 0.128f), V(0.016f, 0.016f, 0.009f), dark, 8, 14).With(ToyFinish.Matte, 0.006f);
            }
            m.At(V(0f, 0.66f, 0.37f), V(7f, 0f, 0f)).Block(Vector3.zero, V(wide - 0.1f, 0.84f, 0.17f), 0.08f, dark, steps: 6).At(Vector3.zero);
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (wide * 0.5f - 0.11f);
                m.Block(V(x, 0.36f, 0f), V(0.2f, 0.5f, 0.84f), 0.07f, cloth).Rod(V(x, 0.61f, -0.42f), V(x, 0.61f, 0.4f), 0.115f, 0.115f, cloth, 0.03f);
                m.With(ToyFinish.Gloss, 0.002f).Turned(V(x, 0.61f, -0.418f), Vector3.back, wood, 0.006f, P(0.05f, 0f), P(0.046f, 0.012f), P(0.016f, 0.016f), P(0f, 0.022f)).With(ToyFinish.Matte, 0.006f);
                foreach (float z in new[] { -0.33f, 0.33f })
                    Leg(m, V(side * (wide * 0.5f - 0.13f), 0.14f, z), 0.14f, 0.032f, wood);
                m.With(ToyFinish.Matte, 0.005f);
                if (seats > 1)
                    m.At(V(side * (wide * 0.5f - 0.4f), 0.69f, -0.02f), V(-16f, side * 14f, side * 38f)).Block(Vector3.zero, V(0.33f, 0.33f, 0.13f), 0.064f, light, 0.94f, 0.94f, steps: 6).At(Vector3.zero);
            }
            return m;
        }

        public static ToyMesh Bookcase(float wide, float tall, float deep, Color32 wood, int seed)
        {
            System.Random random = new System.Random(seed);
            float Roll(float low, float high) => low + (float)random.NextDouble() * (high - low);
            Color32 dark = Mix(wood, black, 0.35f);
            Color32[] covers = { Rgb(150, 44, 42), Rgb(44, 84, 124), Rgb(54, 104, 72), Rgb(196, 148, 66), Rgb(98, 62, 110), Rgb(214, 200, 168), Rgb(66, 68, 78), Rgb(176, 92, 50) };
            ToyMesh m = Start(0.005f).Ramp(dark, Mix(wood, cream, 0.1f));
            m.With(ToyFinish.Gloss);
            foreach (float side in new[] { -1f, 1f })
                m.Block(V(side * (wide * 0.5f - 0.025f), tall * 0.5f, 0f), V(0.05f, tall - 0.06f, deep), 0.01f, Grain(side * 4f, true), inside: 8);
            m.Block(V(0f, tall * 0.5f, deep * 0.5f - 0.015f), V(wide - 0.04f, tall - 0.08f, 0.03f), 0.005f, dark);
            m.Block(V(0f, tall - 0.045f, -0.015f), V(wide + 0.07f, 0.05f, deep + 0.07f), 0.018f, wood).Block(V(0f, tall - 0.085f, -0.005f), V(wide + 0.03f, 0.04f, deep + 0.03f), 0.014f, dark).Block(V(0f, 0.05f, 0f), V(wide + 0.03f, 0.1f, deep + 0.03f), 0.016f, wood);
            int shelves = Mathf.Max(2, Mathf.RoundToInt((tall - 0.2f) / 0.36f)), bays = wide > 1.6f ? 2 : 1;
            float high = (tall - 0.2f) / shelves, bay = (wide - 0.1f) / bays;
            if (bays > 1)
                m.Block(V(0f, tall * 0.5f, 0f), V(0.04f, tall - 0.14f, deep - 0.03f), 0.008f, Grain(2f, true), inside: 8);
            for (int shelf = 0; shelf < shelves; shelf++)
            {
                float y = 0.1f + shelf * high;
                m.With(ToyFinish.Gloss, 0.004f).Block(V(0f, y + 0.013f, 0f), V(wide - 0.07f, 0.028f, deep - 0.02f), 0.007f, Grain(shelf), inside: 7);
                for (int part = 0; part < bays; part++)
                {
                    float x = -wide * 0.5f + 0.07f + part * bay, end = x + bay - 0.05f;
                    int thing = random.Next(5);
                    if (thing == 0)
                    {
                        float middle = end - 0.13f;
                        m.With(ToyFinish.Gloss, 0.003f).Turned(V(middle, y + 0.027f, -0.02f), Vector3.up, covers[random.Next(covers.Length)], 0.004f, ToyMesh.Round(5, false, P(0f, 0f), P(0.045f, 0f), P(0.075f, 0.07f), P(0.06f, 0.14f), P(0.028f, 0.18f), P(0.038f, 0.215f), P(0.03f, 0.216f), P(0f, 0.17f)));
                        end -= 0.28f;
                    }
                    else if (thing == 1)
                        end -= Roll(0.15f, 0.4f);
                    m.With(ToyFinish.Satin, 0f);
                    while (true)
                    {
                        float thick = Roll(0.026f, 0.055f), size = Mathf.Min(high - 0.06f, Roll(0.2f, 0.31f)), far = Roll(0.15f, 0.2f);
                        if (x + thick > end)
                            break;
                        Color32 cover = covers[random.Next(covers.Length)];
                        m.Block(V(x + thick * 0.5f, y + 0.027f + size * 0.5f, -deep * 0.5f + 0.045f + far * 0.5f), V(thick - 0.002f, size, far), thick * 0.24f, cover, steps: 1);
                        if (random.Next(3) == 0)
                            foreach (float up in new[] { 0.2f, 0.8f })
                                m.Block(V(x + thick * 0.5f, y + 0.027f + size * up, -deep * 0.5f + 0.0445f), V(thick * 0.72f, 0.008f, 0.005f), 0.002f, brass, steps: 1);
                        x += thick + 0.0015f;
                    }
                }
            }
            return m;
        }

        public static ToyMesh Cabinet(float wide, float tall, float deep, Color32 wood, Color32 trim)
        {
            Color32 dark = Mix(wood, black, 0.3f);
            ToyMesh m = Start(0.005f).Ramp(dark, Mix(wood, cream, 0.12f)).With(ToyFinish.Gloss);
            m.Block(V(0f, tall * 0.5f + 0.04f, 0f), V(wide - 0.06f, tall - 0.14f, deep - 0.06f), 0.012f, Grain(3f, true), inside: 9);
            m.Block(V(0f, tall - 0.035f, 0f), V(wide + 0.04f, 0.06f, deep + 0.04f), 0.024f, wood).Block(V(0f, tall - 0.085f, 0f), V(wide - 0.01f, 0.045f, deep - 0.01f), 0.016f, dark).Block(V(0f, 0.11f, 0f), V(wide, 0.1f, deep), 0.02f, wood);
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (wide * 0.25f - 0.012f), door = wide * 0.5f - 0.06f;
                m.With(ToyFinish.Gloss, 0.004f).Block(V(x, tall * 0.53f, -deep * 0.5f + 0.022f), V(door, tall - 0.38f, 0.035f), 0.01f, Grain(side * 7f, true), inside: 9);
                foreach ((float y, float high) in new[] { (tall * 0.72f, tall * 0.4f), (tall * 0.32f, tall * 0.28f) })
                    m.Block(V(x, y, -deep * 0.5f + 0.003f), V(door - 0.1f, high, 0.018f), 0.0085f, dark).Block(V(x, y, -deep * 0.5f - 0.004f), V(door - 0.16f, high - 0.06f, 0.02f), 0.0095f, wood);
                m.With(ToyFinish.Metal, 0.0025f).Turned(V(side * 0.035f, tall * 0.5f, -deep * 0.5f + 0.006f), Vector3.back, brass, 0.002f, P(0.017f, 0f), P(0.015f, 0.006f), P(0.007f, 0.01f), P(0.007f, 0.022f), P(0.019f, 0.032f), P(0.014f, 0.044f), P(0f, 0.047f));
                foreach (float z in new[] { -1f, 1f })
                    Leg(m.With(ToyFinish.Gloss, 0.004f), V(side * (wide * 0.5f - 0.07f), 0.075f, z * (deep * 0.5f - 0.07f)), 0.075f, 0.04f, dark);
            }
            return m.With(ToyFinish.Gloss, 0.003f).Turned(V(0f, tall - 0.005f, 0f), Vector3.up, trim, 0.004f, ToyMesh.Round(5, false, P(0f, 0f), P(0.07f, 0f), P(0.13f, 0.1f), P(0.1f, 0.22f), P(0.045f, 0.28f), P(0.065f, 0.33f), P(0.052f, 0.332f), P(0f, 0.27f)));
        }

        /// <summary>A small cupboard with drawers and a lamp on it.</summary>
        public static ToyMesh Chest(Color32 wood, Color32 trim)
        {
            Color32 dark = Mix(wood, black, 0.3f);
            ToyMesh m = Start(0.005f).Ramp(dark, Mix(wood, cream, 0.12f)).With(ToyFinish.Gloss);
            m.Block(V(0f, 0.53f, 0f), V(1.04f, 0.9f, 1.04f), 0.02f, Grain(5f), inside: 9).Block(V(0f, 1.02f, 0f), V(1.18f, 0.07f, 1.18f), 0.028f, wood, inside: 2).Block(V(0f, 0.07f, 0f), V(1.1f, 0.1f, 1.1f), 0.02f, dark);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.24f + i * 0.28f;
                m.With(ToyFinish.Gloss, 0.004f).Block(V(0f, y, -0.525f), V(0.94f, 0.25f, 0.03f), 0.012f, Grain(i * 3f), inside: 9);
                foreach (float side in new[] { -1f, 1f })
                    m.With(ToyFinish.Metal, 0.0025f).Pipe(brass, 0.009f, V(side * 0.26f - 0.06f, y + 0.015f, -0.535f), V(side * 0.26f - 0.055f, y - 0.005f, -0.565f), V(side * 0.26f + 0.055f, y - 0.005f, -0.565f), V(side * 0.26f + 0.06f, y + 0.015f, -0.535f));
            }
            Lamp(m, V(0f, 1.05f, 0.1f), trim, 1.2f);
            return m.At(V(0.3f, 1.085f, -0.28f), V(0f, 24f, 0f)).With(ToyFinish.Satin, 0.003f).Block(Vector3.zero, V(0.3f, 0.05f, 0.21f), 0.008f, Rgb(44, 84, 124)).Block(V(0f, 0.045f, 0.01f), V(0.26f, 0.04f, 0.19f), 0.007f, Rgb(150, 44, 42)).At(Vector3.zero);
        }

        private static void Lamp(ToyMesh m, Vector3 at, Color32 body, float size)
        {
            m.With(ToyFinish.Gloss, 0.003f).Turned(at, Vector3.up, body, 0.004f, ToyMesh.Round(5, false, P(0f, 0f), P(0.09f * size, 0f), P(0.095f * size, 0.02f * size), P(0.05f * size, 0.045f * size), P(0.1f * size, 0.14f * size), P(0.08f * size, 0.24f * size), P(0.03f * size, 0.3f * size), P(0f, 0.31f * size)));
            m.With(ToyFinish.Metal).Rod(at + V(0f, 0.3f * size, 0f), at + V(0f, 0.4f * size, 0f), 0.01f, 0.01f, brass);
            Shade(m, at + V(0f, 0.36f * size, 0f), 0.2f * size, 0.13f * size, 0.24f * size);
        }

        private static void Shade(ToyMesh m, Vector3 at, float low, float top, float tall)
        {
            m.With(ToyFinish.Matte, 0.003f).Turned(at, Vector3.up, _ => warm, 0f, new[] { P(low, 0f), P(top, tall) }, 44, true);
            m.With(ToyFinish.Metal, 0f).Torus(at, Vector3.up, low, 0.006f, brass).Torus(at + Vector3.up * tall, Vector3.up, top, 0.005f, brass).With(ToyFinish.Matte).Orb(at + Vector3.up * (tall * 0.4f), Vector3.one * (top * 0.5f), Rgb(255, 250, 226), 10, 16, true);
        }

        public static ToyMesh FloorLamp(Color32 metal)
        {
            ToyMesh m = Start(0.004f).With(ToyFinish.Metal);
            m.Turned(Vector3.zero, Vector3.up, metal, 0.005f, ToyMesh.Round(4, false, P(0f, 0f), P(0.17f, 0f), P(0.17f, 0.018f), P(0.06f, 0.035f), P(0.022f, 0.07f), P(0.017f, 0.12f), P(0.015f, 0.8f))).Turned(V(0f, 0.8f, 0f), Vector3.up, brass, 0.004f, P(0.015f, 0f), P(0.027f, 0.012f), P(0.027f, 0.03f), P(0.015f, 0.042f)).Rod(V(0f, 0.84f, 0f), V(0f, 1.78f, 0f), 0.014f, 0.012f, metal);
            Shade(m, V(0f, 1.68f, 0f), 0.31f, 0.2f, 0.42f);
            return m;
        }

        public static ToyMesh HangingLamp(float cord)
        {
            ToyMesh m = Start(0.004f).With(ToyFinish.Metal).Rod(V(0f, 0.3f, 0f), V(0f, 0.3f + cord, 0f), 0.007f, 0.007f, black).Turned(V(0f, 0.28f, 0f), Vector3.up, brass, 0.004f, P(0f, 0f), P(0.05f, 0f), P(0.04f, 0.04f), P(0.012f, 0.06f), P(0f, 0.06f));
            m.With(ToyFinish.Gloss).Turned(V(0f, 0.02f, 0f), Vector3.up, Rgb(38, 76, 66), 0f, ToyMesh.Round(6, false, P(0.3f, 0f), P(0.285f, 0.05f), P(0.2f, 0.13f), P(0.1f, 0.2f), P(0.055f, 0.27f)));
            m.Torus(V(0f, 0.02f, 0f), Vector3.up, 0.3f, 0.007f, brass);
            return m.With(ToyFinish.Matte, 0f).Orb(V(0f, 0.06f, 0f), Vector3.one * 0.075f, Rgb(255, 246, 214), 14, 22, true);
        }

        public static ToyMesh WallLamp()
        {
            ToyMesh m = Start(0.003f).With(ToyFinish.Metal);
            m.Turned(V(0f, 0f, 0f), Vector3.back, brass, 0.004f, P(0f, 0f), P(0.06f, 0f), P(0.055f, 0.014f), P(0.02f, 0.02f), P(0f, 0.024f)).Pipe(brass, 0.009f, V(0f, 0f, -0.01f), V(0f, -0.06f, -0.07f), V(0f, -0.03f, -0.14f), V(0f, 0.04f, -0.14f));
            m.Turned(V(0f, 0.03f, -0.14f), Vector3.up, brass, 0.003f, P(0f, 0f), P(0.03f, 0.005f), P(0.035f, 0.016f), P(0f, 0.018f));
            Shade(m, V(0f, 0.07f, -0.14f), 0.085f, 0.055f, 0.13f);
            return m;
        }

        public static ToyMesh Plant(Color32 pot)
        {
            ToyMesh m = Start(0.005f).With(ToyFinish.Gloss).Turned(Vector3.zero, Vector3.up, pot, 0.008f, ToyMesh.Round(4, false, P(0f, 0f), P(0.2f, 0f), P(0.25f, 0.06f), P(0.3f, 0.34f), P(0.33f, 0.5f), P(0.355f, 0.54f), P(0.34f, 0.58f), P(0.3f, 0.57f), P(0.29f, 0.53f), P(0f, 0.53f)));
            m.With(ToyFinish.Matte, 0f).Turned(V(0f, 0.5f, 0f), Vector3.up, Rgb(70, 48, 36), 0f, P(0.295f, 0.035f), P(0.15f, 0.055f), P(0f, 0.06f));
            m.With(ToyFinish.Satin, 0.003f).Ramp(Rgb(44, 96, 48), Rgb(84, 152, 70), Rgb(128, 188, 88));
            System.Random random = new System.Random(4);
            for (int i = 0; i < 20; i++)
            {
                float turn = i * 2.39996f, steep = Mathf.Lerp(1.15f, 0.25f, i / 19f) + (float)random.NextDouble() * 0.14f, long_ = Mathf.Lerp(0.55f, 0.95f, i / 19f) * (0.9f + (float)random.NextDouble() * 0.25f);
                Vector3 out_ = V(Mathf.Cos(turn), 0f, Mathf.Sin(turn)), side = V(-out_.z, 0f, out_.x), root = V(0f, 0.53f, 0f) + out_ * 0.05f;
                Vector3 Mid(float t) => root + out_ * (Mathf.Sin(steep) * long_ * t + 0.16f * t * t) + Vector3.up * (Mathf.Cos(steep) * long_ * t - 0.42f * steep * t * t * t);
                m.Skin(8, 14, (column, row) =>
                {
                    float t = row / 14f, half = Mathf.Max(0.0015f, 0.085f * Mathf.Pow(Mathf.Sin(Mathf.Clamp01(t * 0.93f + 0.05f) * Mathf.PI), 0.8f)), angle = column % 8 * Mathf.PI * 0.25f, c = Mathf.Cos(angle);
                    return Mid(t) + side * (c * half) + Vector3.up * (Mathf.Abs(c) * half * 0.35f + Mathf.Sin(angle) * 0.005f);
                }, (column, row) => ToyMesh.Part(row / 14f * 0.6f + (column % 4 == 2 ? 0.34f : 0f) + i * 0.006f));
            }
            return m;
        }

        public static ToyMesh RoundTable(Color32 wood, Color32 trim)
        {
            ToyMesh m = Start(0.005f).Ramp(Mix(wood, black, 0.3f), Mix(wood, cream, 0.14f)).With(ToyFinish.Gloss);
            m.Turned(V(0f, 0.7f, 0f), Vector3.up, (angle, high) => ToyMesh.Part(Clouds(V(Mathf.Cos(angle) * 2f + 4f, Mathf.Sin(angle) * 9f + 9f, high * 20f), 3) * 1.6f - 0.35f), 0.018f, new[] { P(0f, 0f), P(0.64f, 0f), P(0.65f, 0.025f), P(0.63f, 0.05f) }, 64);
            m.At(V(0f, 0.7505f, 0f), V(90f, 0f, 0f)).Board(Circle(0.632f, 56), 0.002f, 0f, (point, _) => ToyMesh.Part(Clouds(V(point.x * 3f + 4f, point.y * 24f + 9f, 1f), 3) * 1.6f - 0.35f)).At(Vector3.zero);
            m.Turned(Vector3.zero, Vector3.up, trim, 0.006f, ToyMesh.Round(4, false, P(0f, 0.1f), P(0.07f, 0.1f), P(0.1f, 0.2f), P(0.055f, 0.32f), P(0.05f, 0.5f), P(0.09f, 0.62f), P(0.2f, 0.7f), P(0f, 0.7f)));
            for (int i = 0; i < 4; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 90f + 45f, 0f) * Vector3.forward;
                m.Pipe(new[] { way * 0.03f + Vector3.up * 0.18f, way * 0.2f + Vector3.up * 0.13f, way * 0.38f + Vector3.up * 0.032f }, t => Mathf.Lerp(0.045f, 0.03f, t), _ => trim);
            }
            m.With(ToyFinish.Gloss, 0.003f).Turned(V(0.12f, 0.75f, 0.1f), Vector3.up, paper, 0.003f, P(0f, 0f), P(0.06f, 0f), P(0.11f, 0.014f), P(0.108f, 0.019f), P(0.055f, 0.007f), P(0f, 0.007f)).Turned(V(0.12f, 0.757f, 0.1f), Vector3.up, paper, 0.003f, ToyMesh.Round(4, false, P(0f, 0f), P(0.03f, 0f), P(0.05f, 0.03f), P(0.056f, 0.075f), P(0.05f, 0.075f), P(0.042f, 0.02f), P(0f, 0.014f))).With(ToyFinish.Gloss, 0f).Turned(V(0.12f, 0.757f, 0.1f), Vector3.up, Rgb(92, 54, 30), 0f, P(0.0495f, 0.058f), P(0f, 0.058f)).With(ToyFinish.Gloss, 0.002f).Pipe(paper, 0.0055f, V(0.168f, 0.82f, 0.1f), V(0.196f, 0.815f, 0.1f), V(0.196f, 0.785f, 0.1f), V(0.16f, 0.778f, 0.1f));
            return m.At(V(-0.2f, 0.754f, -0.12f), V(0f, 32f, 0f)).With(ToyFinish.Satin, 0.002f).Block(Vector3.zero, V(0.3f, 0.012f, 0.22f), 0.005f, Rgb(150, 44, 42)).Block(V(-0.073f, 0.011f, 0f), V(0.142f, 0.014f, 0.206f), 0.006f, paper).Block(V(0.073f, 0.011f, 0f), V(0.142f, 0.014f, 0.206f), 0.006f, paper).At(Vector3.zero);
        }

        private static Vector2[] Circle(float radius, int sides)
        {
            Vector2[] points = new Vector2[sides];
            for (int i = 0; i < sides; i++)
                points[i] = P(Mathf.Cos(i * Mathf.PI * 2f / sides) * radius, Mathf.Sin(i * Mathf.PI * 2f / sides) * radius);
            return points;
        }

        /// <summary>A landscape in a gold frame. Its middle is at 0.</summary>
        public static ToyMesh Painting(float wide, float tall, int scene)
        {
            ToyMesh m = Start(0.004f);
            (float into, float thick, float deep, Color32 color)[] rims = { (0f, 0.055f, 0.05f, Rgb(176, 126, 52)), (0.045f, 0.03f, 0.036f, Rgb(232, 190, 96)), (0.07f, 0.02f, 0.045f, Rgb(150, 104, 42)) };
            foreach ((float into, float thick, float deep, Color32 color) in rims)
                foreach (float side in new[] { -1f, 1f })
                    m.With(ToyFinish.Metal).Block(V(0f, side * (tall * 0.5f - into - thick * 0.5f), -deep * 0.5f), V(wide - into * 2f, thick, deep), thick * 0.35f, color, inside: 2).Block(V(side * (wide * 0.5f - into - thick * 0.5f), 0f, -deep * 0.5f), V(thick, tall - into * 2f, deep), thick * 0.35f, color, inside: 2);
            Color32[][] skies = { new[] { Rgb(250, 190, 120), Rgb(236, 138, 104), Rgb(96, 88, 132) }, new[] { Rgb(206, 230, 240), Rgb(128, 184, 222), Rgb(70, 128, 190) }, new[] { Rgb(70, 92, 132), Rgb(40, 52, 96), Rgb(22, 26, 58) } };
            Color32[] hills = scene % 3 == 0 ? new[] { Rgb(120, 78, 96), Rgb(84, 62, 80), Rgb(52, 48, 56) } : scene % 3 == 1 ? new[] { Rgb(126, 164, 168), Rgb(96, 144, 96), Rgb(64, 112, 62) } : new[] { Rgb(52, 70, 104), Rgb(38, 54, 78), Rgb(24, 34, 50) };
            float w = wide - 0.17f, h = tall - 0.17f;
            m.With(ToyFinish.Matte, 0f).Ramp(skies[scene % 3]).Sheet(2, 16, (column, row) => (V((column * 0.5f - 0.5f) * w, (row / 16f - 0.5f) * h, -0.012f), V(0.35f, 0.85f, -0.4f)), (column, row) => ToyMesh.Part(row / 16f));
            m.At(V(w * (scene % 2 == 0 ? 0.2f : -0.24f), h * 0.16f, -0.013f), V(0f, 0f, 0f)).Board(Circle(h * 0.085f, 24), 0.001f, 0f, Rgb(255, 244, 206), true).At(Vector3.zero);
            for (int i = 0; i < 3; i++)
            {
                int layer = i;
                float Top(float x) => h * (0.06f - layer * 0.17f + 0.2f * (Clouds(V(x * (2.2f + layer) + scene * 9f + layer * 31f, 5f, 3f), 3) - 0.5f) * (3f - layer) * 0.7f);
                m.Sheet(40, 1, (column, row) => (V((column / 40f - 0.5f) * w, row == 0 ? -h * 0.5f : Top(column / 40f), -0.014f - layer * 0.001f), V(0.2f, 0.5f, -0.8f)), (column, row) => hills[layer]);
            }
            return m;
        }

        /// <summary>A wooden box, as wide as size.</summary>
        public static ToyMesh Crate(float size, Color32 wood)
        {
            Color32 dark = Mix(wood, black, 0.35f);
            float half = size * 0.5f, beam = size * 0.13f;
            ToyMesh m = Start(0.006f).Ramp(dark, wood, Mix(wood, cream, 0.22f));
            for (int axis = 0; axis < 3; axis++)
                foreach (float way in new[] { -1f, 1f })
                {
                    Vector3 turn = axis == 0 ? V(0f, way * 90f, 0f) : axis == 1 ? V(way * 90f, 0f, 0f) : V(0f, way > 0f ? 0f : 180f, 0f);
                    m.At(V(0f, half, 0f), turn).With(ToyFinish.Matte, 0f);
                    for (int i = 0; i < 5; i++)
                        m.Block(V(0f, (i - 2) * size * 0.188f, half - size * 0.055f), V(size * 0.9f, size * 0.18f, size * 0.05f), size * 0.012f, Grain(i * 5f + axis * 17f + way), steps: 1, inside: 5);
                    m.With(ToyFinish.Satin, 0.006f);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        m.Block(V(0f, side * (half - beam * 0.5f), half - size * 0.03f), V(size - beam * 0.1f, beam, size * 0.06f), size * 0.014f, Grain(side * 9f + axis * 3f), steps: 1, inside: 5);
                        if (axis != 1)
                            m.Block(V(side * (half - beam * 0.5f), 0f, half - size * 0.032f), V(beam, size - beam * 1.8f, size * 0.056f), size * 0.014f, Grain(side * 5f + axis * 3f, true), steps: 1, inside: 5);
                        foreach (float x in new[] { -1f, 1f })
                            m.With(ToyFinish.Metal, 0f).Orb(V(x * (half - beam * 0.5f), side * (half - beam * 0.5f), half), V(size * 0.016f, size * 0.016f, size * 0.008f), iron, 6, 12).With(ToyFinish.Satin, 0.006f);
                    }
                    if (axis == 1)
                        continue;
                    m.At(V(0f, half, 0f) + Quaternion.Euler(turn) * V(0f, 0f, half - size * 0.03f), V(0f, turn.y, 45f)).Block(Vector3.zero, V(size * 0.98f, beam * 0.9f, size * 0.045f), size * 0.012f, Grain(axis * 21f + way), steps: 1, inside: 5);
                }
            return m.At(Vector3.zero);
        }

        public static ToyMesh Column(float radius, float tall, Color32 stone)
        {
            Color32 light = Mix(stone, paper, 0.3f);
            ToyMesh m = Start(0.008f).Ramp(Mix(stone, black, 0.22f), stone, light);
            m.With(ToyFinish.Matte).Block(V(0f, 0.09f, 0f), V(radius * 2.5f, 0.18f, radius * 2.5f), 0.03f, light).Turned(V(0f, 0.18f, 0f), Vector3.up, light, 0.01f, ToyMesh.Round(4, false, P(radius * 1.16f, 0f), P(radius * 1.2f, 0.05f), P(radius * 1.05f, 0.1f), P(radius * 1.1f, 0.15f), P(radius, 0.2f)));
            m.Skin(96, 12, (column, row) =>
            {
                float angle = column % 96 * Mathf.PI * 2f / 96f, flute = 1f - 0.055f * Mathf.Pow(Mathf.Abs(Mathf.Sin(angle * 8f)), 0.7f), t = row / 12f;
                return V(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (radius * flute * Mathf.Lerp(1f, 0.9f, t)) + Vector3.up * Mathf.Lerp(0.36f, tall - 0.34f, t);
            }, (column, row) => ToyMesh.Part(Clouds(V(Mathf.Cos(column * 0.0654f) * 3f + 5f, row * 0.5f, Mathf.Sin(column * 0.0654f) * 3f + 5f), 3) * 1.5f - 0.25f));
            return m.Turned(V(0f, tall - 0.36f, 0f), Vector3.up, light, 0.01f, ToyMesh.Round(4, false, P(radius * 0.9f, 0f), P(radius, 0.04f), P(radius * 0.92f, 0.08f), P(radius * 1.05f, 0.13f), P(radius * 1.24f, 0.2f))).Block(V(0f, tall - 0.08f, 0f), V(radius * 2.7f, 0.16f, radius * 2.7f), 0.03f, light);
        }

        public static ToyMesh Bush(int seed)
        {
            System.Random random = new System.Random(seed);
            ToyMesh m = Start(0.008f).With(ToyFinish.Matte);
            for (int i = 0; i < 7; i++)
            {
                float turn = i * 2.39996f, far = i == 0 ? 0f : 0.34f, size = i == 0 ? 0.46f : 0.24f + (float)random.NextDouble() * 0.12f, off = i * 7f + seed * 3f;
                Vector3 at = V(Mathf.Cos(turn) * far, size * 0.72f + (i % 3) * 0.06f, Mathf.Sin(turn) * far);
                m.Ramp(Rgb(40, 84, 40), Rgb(74, 130, 60), Rgb(122, 172, 82)).Skin(40, 24, (column, row) =>
                {
                    float v = Mathf.PI * row / 24f, u = Mathf.PI * 2f * (column % 40) / 40f;
                    Vector3 way = V(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
                    return at + way * (size * (0.84f + 0.3f * Noise(way * 7f + Vector3.one * (off + 20f))));
                }, (column, row) =>
                {
                    float v = Mathf.PI * row / 24f, u = Mathf.PI * 2f * (column % 40) / 40f;
                    return ToyMesh.Part(0.15f + 0.75f * Noise(V(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u)) * 7f + Vector3.one * (off + 20f)));
                });
            }
            return m;
        }

        /// <summary>A cloth with a mark on it, hanging from a pole. Its top is at 0.</summary>
        public static ToyMesh Banner(Color32 team, float wide, float tall)
        {
            Color32 dark = Mix(team, black, 0.35f);
            ToyMesh m = Start(0.004f).With(ToyFinish.Metal).Rod(V(-wide * 0.5f - 0.12f, 0f, -0.06f), V(wide * 0.5f + 0.12f, 0f, -0.06f), 0.025f, 0.025f, brass, 0.006f);
            foreach (float side in new[] { -1f, 1f })
                m.Orb(V(side * (wide * 0.5f + 0.15f), 0f, -0.06f), Vector3.one * 0.045f, brass, 14, 22);
            float Wave(float x, float y) => -0.06f + Mathf.Sin(x * 9f) * 0.022f * Mathf.Clamp01(-y * 1.5f);
            m.With(ToyFinish.Satin);
            foreach (float face in new[] { -1f, 1f })
                m.Sheet(28, 20, (column, row) =>
                {
                    float x = (column / 28f - 0.5f) * wide, end = tall * (1f - 0.16f * Mathf.Abs(Mathf.Abs(x / wide * 2f) - 0f)), y = -row / 20f * end, slope = Mathf.Cos(x * 9f) * 0.2f;
                    return (V(x, y, Wave(x, y) + face * 0.004f), V(-slope * face, 0.1f, face));
                }, (column, row) => column < 2 || column > 26 || row < 1 ? brass : column > 11 && column < 17 || row > 6 && row < 10 ? paper : team);
            return m;
        }

        public static ToyMesh Desk(float wide, float deep, Color32 wood)
        {
            ToyMesh m = Start(0.005f).Ramp(Mix(wood, black, 0.3f), Mix(wood, cream, 0.15f)).With(ToyFinish.Gloss).Block(V(0f, 0.72f, 0f), V(wide, 0.1f, deep), 0.022f, at => ToyMesh.Part(Clouds(V(at.x * 2f, at.y * 20f, at.z * 20f), 3) * 1.6f - 0.35f), inside: 18);
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * 1.2f;
                m.With(ToyFinish.Metal).Block(V(x, 0.045f, 0f), V(0.1f, 0.05f, deep - 0.14f), 0.018f, iron);
                foreach (float z in new[] { -0.3f, 0.3f })
                    m.Rod(V(x, 0.05f, z), V(x, 0.68f, z), 0.03f, 0.03f, steel);
            }
            m.Rod(V(-1.2f, 0.28f, 0.3f), V(1.2f, 0.28f, 0.3f), 0.018f, 0.018f, steel);
            // A lamp, papers, a mug and a screen
            m.With(ToyFinish.Gloss, 0.003f).Turned(V(-1.08f, 0.77f, 0.3f), Vector3.up, Rgb(50, 112, 122), 0.005f, P(0f, 0f), P(0.1f, 0f), P(0.1f, 0.018f), P(0.03f, 0.03f), P(0f, 0.03f)).With(ToyFinish.Metal).Pipe(steel, 0.011f, V(-1.08f, 0.79f, 0.3f), V(-1.12f, 1.06f, 0.34f), V(-0.99f, 1.24f, 0.16f));
            m.With(ToyFinish.Gloss).Turned(V(-0.99f, 1.25f, 0.16f), V(0.35f, -1f, -0.45f), _ => Rgb(50, 112, 122), 0.002f, ToyMesh.Round(4, false, P(0f, -0.02f), P(0.035f, -0.01f), P(0.05f, 0.05f), P(0.11f, 0.13f))).With(ToyFinish.Matte, 0f).Orb(V(-0.965f, 1.18f, 0.128f), Vector3.one * 0.045f, warm, 10, 16, true);
            foreach ((float x, float z, float turn, int sheets) in new[] { (-0.5f, 0.05f, 12f, 5), (0.42f, -0.06f, -8f, 3), (0.1f, -0.2f, 24f, 1) })
                for (int i = 0; i < sheets; i++)
                {
                    m.At(V(x, 0.7735f + i * 0.0035f, z), V(0f, turn + i * (i % 2 == 0 ? 3f : -4f), 0f)).With(ToyFinish.Matte, i == sheets - 1 ? 0.001f : 0f).Block(Vector3.zero, V(0.3f, 0.003f, 0.42f), 0.001f, paper, steps: 1);
                    if (i == sheets - 1)
                        for (int n = 0; n < 9; n++)
                            m.With(ToyFinish.Matte, 0f).Block(V(n % 3 == 2 ? -0.04f : 0f, 0.0017f, 0.16f - n * 0.038f), V(n % 3 == 2 ? 0.16f : 0.24f, 0.001f, 0.007f), 0.0004f, n == 0 ? Rgb(196, 56, 50) : Rgb(120, 122, 132), steps: 1);
                }
            m.At(V(0.96f, 0.77f, 0.1f), V(0f, 20f, 0f)).With(ToyFinish.Gloss, 0.003f).Turned(Vector3.zero, Vector3.up, Rgb(196, 56, 50), 0.004f, P(0f, 0f), P(0.045f, 0f), P(0.048f, 0.1f), P(0.042f, 0.1f), P(0.04f, 0.012f), P(0f, 0.012f)).Pipe(Rgb(196, 56, 50), 0.008f, V(0.045f, 0.08f, 0f), V(0.082f, 0.075f, 0f), V(0.082f, 0.03f, 0f), V(0.045f, 0.022f, 0f)).With(ToyFinish.Gloss, 0f).Turned(Vector3.zero, Vector3.up, Rgb(60, 36, 24), 0f, P(0.042f, 0.085f), P(0f, 0.085f));
            return m.At(Vector3.zero);
        }

        /// <summary>A control desk with small screens, buttons and lights. 2.4 wide and 1.1 tall.</summary>
        public static ToyMesh Console(Color32 body)
        {
            Color32 dark = Mix(body, black, 0.45f);
            ToyMesh m = Start(0.006f).With(ToyFinish.Satin).Block(V(0f, 0.53f, 0.06f), V(2.38f, 1.06f, 1.46f), 0.05f, body).Block(V(0f, 0.06f, 0f), V(2.3f, 0.12f, 1.5f), 0.03f, black).Block(V(0f, 1.13f, 0.02f), V(2.5f, 0.09f, 1.66f), 0.04f, steel);
            m.Block(V(0f, 0.6f, -0.68f), V(2.14f, 0.72f, 0.05f), 0.02f, dark);
            Color32[] lights = { Rgb(74, 210, 112), Rgb(255, 178, 46), Rgb(240, 66, 58), Rgb(70, 138, 255) };
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 0.7f;
                m.With(ToyFinish.Gloss, 0.003f).Block(V(x, 0.73f, -0.705f), V(0.58f, 0.36f, 0.03f), 0.014f, black).With(ToyFinish.Matte, 0f).Block(V(x, 0.73f, -0.719f), V(0.52f, 0.3f, 0.008f), 0.003f, Rgb(18, 52, 48), steps: 2, glow: true);
                for (int n = 0; n < 12; n++)
                    m.Block(V(x - 0.22f + n * 0.04f, 0.6f + 0.1f * Noise(V(n * 0.9f, i * 5f, 1f)), -0.7235f), V(0.022f, 0.02f + 0.2f * Noise(V(n * 0.9f, i * 5f, 1f)), 0.002f), 0.0008f, lights[i], steps: 1, glow: true);
                for (int n = 0; n < 6; n++)
                    m.With(ToyFinish.Gloss, 0.002f).Turned(V(x - 0.225f + n * 0.09f, 0.42f, -0.7f), Vector3.back, lights[(n + i) % 4], 0.005f, P(0.026f, 0f), P(0.026f, 0.014f), P(0.02f, 0.02f), P(0f, 0.022f));
                m.With(ToyFinish.Metal, 0f);
                for (int n = 0; n < 7; n++)
                    m.Block(V(x, 0.3f - n * 0.012f, -0.706f), V(0.5f, 0.005f, 0.006f), 0.002f, steel, steps: 1);
            }
            foreach (float side in new[] { -1f, 1f })
                foreach (float y in new[] { 0.28f, 0.92f })
                    Screw(m, V(side * 1.02f, y, -0.706f), Vector3.back, 0.016f, steel);
            return m;
        }

        public static ToyMesh Drum(Color32 color)
        {
            Color32 dark = Mix(color, black, 0.3f);
            ToyMesh m = Start(0.005f).With(ToyFinish.Gloss).Turned(Vector3.zero, Vector3.up, color, 0.007f, P(0f, 0.02f), P(0.28f, 0.02f), P(0.28f, 0f), P(0.3f, 0f), P(0.3f, 0.03f), P(0.288f, 0.04f), P(0.288f, 0.28f), P(0.302f, 0.3f), P(0.288f, 0.32f), P(0.288f, 0.58f), P(0.302f, 0.6f), P(0.288f, 0.62f), P(0.288f, 0.86f), P(0.3f, 0.87f), P(0.3f, 0.9f), P(0.28f, 0.9f), P(0.275f, 0.875f), P(0f, 0.875f));
            m.Turned(V(0.15f, 0.873f, 0f), Vector3.up, steel, 0.003f, P(0.045f, 0f), P(0.045f, 0.014f), P(0.032f, 0.02f), P(0f, 0.02f)).Turned(V(-0.17f, 0.873f, 0.05f), Vector3.up, dark, 0.003f, P(0.028f, 0f), P(0.028f, 0.012f), P(0f, 0.014f));
            // A sign that goes around the front
            m.With(ToyFinish.Matte, 0f).Sheet(20, 8, (column, row) =>
            {
                float a = (column / 20f - 0.5f) * 1.1f, y = 0.345f + row / 8f * 0.21f;
                return (V(Mathf.Sin(a) * 0.2892f, y, -Mathf.Cos(a) * 0.2892f), V(Mathf.Sin(a), 0f, -Mathf.Cos(a)));
            }, (column, row) => (column + row) / 3 % 2 == 0 ? Rgb(246, 196, 54) : black);
            return m;
        }

        /// <summary>Two pipes along a wall with brackets and a valve, for a wall that is long.</summary>
        public static ToyMesh Pipes(float long_, Color32 first, Color32 second)
        {
            ToyMesh m = Start(0.005f).Plain().With(ToyFinish.Metal).Rod(V(-long_ * 0.5f, 0.14f, -0.13f), V(long_ * 0.5f, 0.14f, -0.13f), 0.085f, 0.085f, first).Rod(V(-long_ * 0.5f, -0.1f, -0.1f), V(long_ * 0.5f, -0.1f, -0.1f), 0.05f, 0.05f, second);
            for (float x = -long_ * 0.5f + 0.7f; x < long_ * 0.5f; x += 2.1f)
            {
                m.Turned(V(x, 0.14f, -0.13f), Vector3.right, steel, 0.006f, P(0.085f, 0f), P(0.115f, 0f), P(0.115f, 0.05f), P(0.085f, 0.05f)).Turned(V(x, -0.1f, -0.1f), Vector3.right, steel, 0.005f, P(0.05f, 0f), P(0.07f, 0f), P(0.07f, 0.04f), P(0.05f, 0.04f));
                m.Block(V(x + 0.7f, 0.02f, -0.02f), V(0.06f, 0.5f, 0.04f), 0.01f, iron);
            }
            m.Rod(V(0.35f, 0.14f, -0.2f), V(0.35f, 0.14f, -0.31f), 0.015f, 0.015f, steel).With(ToyFinish.Gloss).Torus(V(0.35f, 0.14f, -0.31f), Vector3.forward, 0.1f, 0.014f, Rgb(214, 54, 46));
            for (int i = 0; i < 3; i++)
                m.Rod(V(0.35f, 0.14f, -0.31f), V(0.35f, 0.14f, -0.31f) + Quaternion.Euler(0f, 0f, i * 120f) * (Vector3.up * 0.1f), 0.009f, 0.008f, Rgb(214, 54, 46));
            return m;
        }

        public static ToyMesh Clutter(int seed)
        {
            ToyMesh m = Start(0.006f).With(ToyFinish.Matte).Ramp(Rgb(96, 100, 108), Rgb(148, 152, 160), Rgb(186, 190, 194));
            System.Random random = new System.Random(seed);
            for (int i = 0; i < 3; i++)
            {
                float size = 0.36f - i * 0.1f, turn = i * 2.2f + seed, off = (float)random.NextDouble() * 60f + 9f;
                Vector3 at = i == 0 ? V(0f, size * 0.36f, 0f) : V(Mathf.Cos(turn) * 0.4f, size * 0.36f, Mathf.Sin(turn) * 0.34f);
                Vector3 Way(int column, int row) => V(Mathf.Sin(Mathf.PI * row / 18f) * Mathf.Cos(Mathf.PI * 2f * (column % 30) / 30f), Mathf.Cos(Mathf.PI * row / 18f), Mathf.Sin(Mathf.PI * row / 18f) * Mathf.Sin(Mathf.PI * 2f * (column % 30) / 30f));
                m.Skin(30, 18, (column, row) => at + Vector3.Scale(Way(column, row), V(1f, 0.72f, 0.86f)) * (size * (0.72f + 0.5f * Clouds(Way(column, row) * 1.6f + Vector3.one * off, 3))), (column, row) => ToyMesh.Part(Clouds(Way(column, row) * 4f + Vector3.one * off, 3) * 1.6f - 0.3f));
            }
            return m;
        }
    }
}
