/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyModelsProps.cs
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
using iiMenu.Modules.Classes.Props;
using System;
using System.Collections.Generic;
using UnityEngine;
using static iiMenu.Modules.Classes.Toys.ToyKit;

namespace iiMenu.Modules.Classes.Toys
{
    // The props of the sandbox. They stand on 0, and their front looks to -Z
    public static partial class ToyModels
    {
        private static readonly Color32 pine = Rgb(222, 172, 108), pineDark = Rgb(160, 108, 58), oak = Rgb(176, 112, 62), oakDark = Rgb(112, 66, 34);

        /// <summary>One side of a plank that lies on something. Way is where it faces, and along is its length.</summary>
        private static ToyMesh Plank(ToyMesh m, Vector3 center, Vector3 way, Vector3 along, float length, float wide, float high, int seed)
        {
            const int columns = 10, rows = 7;
            Vector3 across = Vector3.Cross(way, along);
            float round = Mathf.Min(high, wide * 0.2f);
            float[] places = { 0f, 0.12f, 0.45f, 1f };
            (float at, float down, float tilt) Edge(int i, int count, float half)
            {
                int near = Mathf.Min(i, count - i);
                float side = i * 2 < count ? -1f : 1f;
                if (near < 4)
                    return (side * (half - round + round * Mathf.Cos(places[near] * Mathf.PI * 0.5f)), high - high * (1f - Mathf.Sin(places[near] * Mathf.PI * 0.5f)), side * Mathf.Cos(places[near] * Mathf.PI * 0.5f));
                return (Mathf.Lerp(round - half, half - round, (i - 3f) / (count - 6f)), high, 0f);
            }
            return m.Sheet(columns, rows, (column, row) =>
            {
                (float x, float downX, float tiltX) = Edge(column, columns, length * 0.5f);
                (float y, float downY, float tiltY) = Edge(row, rows, wide * 0.5f);
                return (center + along * x + across * y + way * Mathf.Min(downX, downY), way * Mathf.Max(0.05f, 1f - Mathf.Abs(tiltX) - Mathf.Abs(tiltY)) + along * tiltX + across * tiltY);
            }, (column, row) => Part(0.15f + Hash(seed, 3, 7) * 0.3f + Clouds(V(column * 0.35f + seed * 5.3f, row * 1.7f, seed), 2) * 0.6f));
        }

        /// <summary>A beam with grain along its longest side.</summary>
        private static ToyMesh Beam(ToyMesh m, Vector3 center, Vector3 size, float radius, int seed, int inside = 4)
        {
            float most = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            Vector3 fine = V(size.x == most ? 3f / most : 4f / size.x, size.y == most ? 3f / most : 4f / size.y, size.z == most ? 3f / most : 4f / size.z);
            return m.Block(center, size, radius, at => Part(0.1f + Hash(seed, 5, 9) * 0.3f + Clouds(Vector3.Scale(at, fine) + Vector3.one * (seed * 3.1f + 20f), 2) * 0.65f), steps: 2, inside: inside);
        }

        private static ToyMesh Stud(ToyMesh m, Vector3 at, float size) => m.With(ToyFinish.Metal, 0f).Orb(at, Vector3.one * size, steel, 4, 7);

        private static ToyMesh Small(this ToyMesh m, Vector3 from, Vector3 way, Color32 color, float bevel, params Vector2[] profile) => m.Turned(from, way, _ => color, bevel, profile, 18);
        private static ToyMesh Wire(this ToyMesh m, Color32 color, float radius, params Vector3[] spine) => m.Pipe(spine, _ => radius, _ => color, 10, detail: 3);

        private static readonly Vector3[] faces = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left, Vector3.up, Vector3.down };

        #region Containers

        public static ToyMesh WoodenCrate(float size, bool big)
        {
            float half = size * 0.5f, beam = size * 0.13f, deep = half - size * 0.055f;
            int seed = big ? 40 : 1;
            ToyMesh m = new ToyMesh().With(ToyFinish.Matte, 0f).At(V(0f, half, 0f)).Block(Vector3.zero, Vector3.one * (deep * 2f - 0.004f), 0.01f, Rgb(66, 40, 24), steps: 1);
            Color32 light = big ? oak : pine, shade = big ? oakDark : pineDark;
            foreach (Vector3 way in faces)
            {
                bool flat = Mathf.Abs(way.y) > 0.5f;
                Vector3 along = flat ? Vector3.right : big ? Vector3.up : Vector3.Cross(Vector3.up, way), across = Vector3.Cross(way, along);
                const int planks = 5;
                float room = size - beam * 1.7f, wide = room / planks;
                m.With(ToyFinish.Satin, 0f).Ramp(shade, light);
                for (int i = 0; i < planks; i++)
                    Plank(m, way * deep + across * ((i - (planks - 1) * 0.5f) * wide), way, along, room + beam * 0.4f, wide * 0.955f, size * 0.022f, seed++);
                if (flat || big)
                    continue;
                // The diagonal board on each side
                Vector3 right = Vector3.Cross(Vector3.up, way);
                float length = room * 1.27f;
                m.Ramp(Mix(shade, light, 0.15f), Mix(shade, light, 0.75f));
                Vector3 slant = (right + Vector3.up).normalized;
                m.With(ToyFinish.Satin, size * 0.005f);
                Plank(m, way * (deep + size * 0.018f), way, slant, length, beam * 0.95f, size * 0.03f, seed++);
            }
            m.Ramp(Mix(shade, light, 0.1f), Mix(shade, light, 0.8f));
            float edge = half - beam * 0.5f;
            foreach (float a in new[] { -edge, edge })
                foreach (float b in new[] { -edge, edge })
                {
                    m.With(ToyFinish.Satin, size * 0.005f);
                    Beam(m, V(a, 0f, b), V(beam, size, beam), size * 0.018f, seed++, 1);
                    Beam(m, V(0f, a, b), V(size - beam * 2f + 0.01f, beam * 0.94f, beam * 0.94f), size * 0.016f, seed++, 1);
                    Beam(m, V(a, b, 0f), V(beam * 0.94f, beam * 0.94f, size - beam * 2f + 0.01f), size * 0.016f, seed++, 1);
                }
            foreach (Vector3 way in faces)
            {
                if (way.y != 0f)
                    continue;
                Vector3 right = Vector3.Cross(Vector3.up, way);
                Vector3 turn = Quaternion.LookRotation(-way).eulerAngles;
                foreach (float x in new[] { -edge, edge })
                    foreach (float y in new[] { -edge, edge })
                    {
                        Vector3 corner = way * half + right * x + Vector3.up * y;
                        if (big)
                            m.At(V(0f, half, 0f) + corner, turn).With(ToyFinish.Metal, size * 0.003f).Block(Vector3.zero, V(beam * 1.1f, beam * 1.1f, size * 0.016f), size * 0.006f, iron, steps: 1).At(V(0f, half, 0f));
                        Stud(m, corner + way * (big ? size * 0.008f : 0f), size * 0.012f);
                    }
                // Two arrows that say which side goes up
                if (!big || way.z == 0f)
                    continue;
                foreach (float x in new[] { -0.13f, 0.13f })
                {
                    Vector2[] arrow = { P(0f, 0.15f), P(0.095f, 0.03f), P(0.04f, 0.03f), P(0.04f, -0.13f), P(-0.04f, -0.13f), P(-0.04f, 0.03f), P(-0.095f, 0.03f) };
                    m.At(V(0f, half, 0f) + way * (deep + size * 0.022f) + right * (x * size), turn).With(ToyFinish.Matte, 0f).Board(Array.ConvertAll(arrow, point => point * size), size * 0.008f, size * 0.003f, Rgb(44, 30, 26));
                }
                m.At(V(0f, half, 0f));
            }
            return m.At(Vector3.zero);
        }

        public static ToyMesh MetalCrate()
        {
            Color32 shell = Rgb(74, 112, 92), light = Rgb(98, 142, 116), edge = Rgb(58, 84, 72);
            Vector3 size = V(0.74f, 0.46f, 0.46f);
            ToyMesh m = new ToyMesh().With(ToyFinish.Satin, 0.0032f).Block(V(0f, 0.18f, 0f), V(size.x, 0.33f, size.z), 0.024f, shell, steps: 3);
            m.Block(V(0f, 0.4f, 0f), V(size.x, 0.1f, size.z), 0.024f, light, steps: 3);
            m.With(ToyFinish.Satin, 0.002f).Block(V(0f, 0.3475f, 0f), V(size.x + 0.018f, 0.02f, size.z + 0.018f), 0.008f, edge, steps: 2).Block(V(0f, 0.02f, 0f), V(size.x + 0.018f, 0.032f, size.z + 0.018f), 0.01f, edge, steps: 2);
            foreach (float side in new[] { -1f, 1f })
            {
                for (int i = 0; i < 4; i++)
                    m.With(ToyFinish.Satin, 0f).Block(V(-0.255f + i * 0.17f, 0.18f, side * (size.z * 0.5f + 0.001f)), V(0.045f, 0.27f, 0.02f), 0.009f, light, steps: 1);
                m.Block(V(0f, 0.4515f, side * 0.11f), V(0.5f, 0.014f, 0.05f), 0.006f, shell, steps: 2);
                m.Block(V(side * (size.x * 0.5f + 0.004f), 0.22f, 0f), V(0.012f, 0.1f, 0.2f), 0.005f, edge, steps: 2);
                m.With(ToyFinish.Metal, 0.0018f).Wire(steel, 0.0085f, V(side * 0.374f, 0.235f, -0.07f), V(side * 0.405f, 0.232f, -0.068f), V(side * 0.412f, 0.226f, -0.045f), V(side * 0.412f, 0.226f, 0.045f), V(side * 0.405f, 0.232f, 0.068f), V(side * 0.374f, 0.235f, 0.07f));
                Vector3 latch = V(side * 0.2f, 0.345f, -size.z * 0.5f - 0.014f);
                m.With(ToyFinish.Metal, 0f).Block(latch + V(0f, 0.022f, 0f), V(0.062f, 0.04f, 0.014f), 0.005f, steel, steps: 2).Block(latch + V(0f, -0.03f, -0.003f), V(0.046f, 0.064f, 0.014f), 0.005f, steel, steps: 2).Rod(latch + V(-0.03f, 0f, -0.004f), latch + V(0.03f, 0f, -0.004f), 0.008f, 0.008f, iron, 0.002f, 16);
            }
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f })
                    foreach (float y in new[] { 0.032f, 0.434f })
                        m.With(ToyFinish.Metal, 0.0018f).Block(V(x * (size.x * 0.5f - 0.022f), y, z * (size.z * 0.5f - 0.022f)), V(0.066f, 0.066f, 0.066f), 0.016f, iron, steps: 2);
            Vector2[] star = new Vector2[10];
            for (int i = 0; i < 10; i++)
                star[i] = P(Mathf.Sin(i * Mathf.PI / 5f), Mathf.Cos(i * Mathf.PI / 5f)) * (i % 2 == 0 ? 0.058f : 0.025f);
            return m.With(ToyFinish.Satin, 0f).At(V(0f, 0.2f, -size.z * 0.5f - 0.002f)).Board(star, 0.006f, 0.002f, Rgb(236, 232, 214)).At(Vector3.zero);
        }

        public static ToyMesh CardboardBox()
        {
            Vector3 size = V(0.48f, 0.36f, 0.38f);
            Color32 card = Rgb(206, 158, 104), shade = Rgb(176, 128, 78), print = Rgb(112, 74, 44), tape = Rgb(232, 204, 148);
            ToyMesh m = new ToyMesh().With(ToyFinish.Matte, 0.0026f).Ramp(shade, card);
            Color32 Paper(Vector3 at) => Part(0.5f + 0.5f * Clouds(at * 9f + Vector3.one * 9f, 2));
            m.Block(V(0f, size.y * 0.5f - 0.004f, 0f), size - Vector3.up * 0.008f, 0.007f, Paper, steps: 2, inside: 8);
            foreach (float side in new[] { -1f, 1f })
                m.Block(V(0f, size.y - 0.003f, side * size.z * 0.2505f), V(size.x + 0.004f, 0.008f, size.z * 0.499f), 0.0035f, Paper, steps: 2, inside: 4);
            m.With(ToyFinish.Satin, 0f).Block(V(0f, size.y + 0.0045f, 0f), V(size.x + 0.006f, 0.004f, 0.062f), 0.0018f, tape, steps: 2);
            foreach (float side in new[] { -1f, 1f })
                m.Block(V(side * (size.x * 0.5f + 0.0015f), size.y - 0.045f, 0f), V(0.004f, 0.1f, 0.062f), 0.0018f, tape, steps: 2);
            // A label with some lines, and two arrows
            float front = -size.z * 0.5f - 0.0035f;
            m.With(ToyFinish.Satin).Block(V(-0.1f, 0.13f, front), V(0.17f, 0.11f, 0.004f), 0.0018f, white, steps: 2).With(ToyFinish.Matte);
            m.Block(V(-0.1f, 0.168f, front - 0.002f), V(0.15f, 0.014f, 0.0025f), 0.001f, red, steps: 1);
            for (int i = 0; i < 9; i++)
                m.Block(V(-0.166f + i * 0.0165f, 0.1f, front - 0.002f), V(i % 3 == 0 ? 0.009f : 0.005f, 0.036f, 0.0025f), 0.001f, dark, steps: 1);
            m.Block(V(-0.12f, 0.142f, front - 0.002f), V(0.11f, 0.006f, 0.0025f), 0.001f, Rgb(150, 150, 156), steps: 1);
            foreach (float x in new[] { 0.085f, 0.155f })
                m.At(V(x, 0.145f, front + 0.0015f)).Board(new[] { P(0f, 0.05f), P(0.027f, 0.016f), P(0.01f, 0.016f), P(0.01f, -0.032f), P(-0.01f, -0.032f), P(-0.01f, 0.016f), P(-0.027f, 0.016f) }, 0.004f, 0.0012f, print).At(Vector3.zero);
            return m.Block(V(0.12f, 0.1f, front + 0.0015f), V(0.13f, 0.007f, 0.004f), 0.0012f, print, steps: 1);
        }

        private static ToyMesh SteelDrum(Color32 color, Color32 edge, Color32 stripe, Color32 other)
        {
            const float r = 0.285f, high = 0.86f;
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0035f);
            m.Turned(Vector3.zero, Vector3.up, _ => color, 0f, ToyMesh.Round(2, false, P(r - 0.012f, 0f), P(r + 0.006f, 0.006f), P(r + 0.0085f, 0.014f), P(r + 0.003f, 0.026f), P(r - 0.002f, 0.034f), P(r - 0.003f, 0.246f), P(r + 0.004f, 0.258f), P(r + 0.0115f, 0.27f), P(r + 0.0115f, 0.284f), P(r + 0.004f, 0.3f), P(r - 0.003f, 0.312f)), 44);
            // The stripes lean, and the points lean with them
            foreach ((float from, float to) in new[] { (0.312f, 0.332f), (0.528f, 0.548f) })
                m.Turned(Vector3.zero, Vector3.up, _ => color, 0f, new[] { P(r - 0.003f, from), P(r - 0.003f, to) }, 44);
            m.Sheet(96, 4, (column, row) =>
            {
                float high = Mathf.Lerp(0.332f, 0.528f, row / 4f), angle = column % 96 * Mathf.PI * 2f / 96f + row * 0.09f;
                Vector3 way = V(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                return (way * (r - 0.003f) + Vector3.up * high, way);
            }, (column, row) => column % 96 / 4 % 2 == 0 ? stripe : other);
            m.Turned(Vector3.zero, Vector3.up, _ => color, 0f, ToyMesh.Round(2, false, P(r - 0.003f, 0.548f), P(r + 0.004f, 0.56f), P(r + 0.0115f, 0.574f), P(r + 0.0115f, 0.588f), P(r + 0.004f, 0.6f), P(r - 0.003f, 0.612f), P(r - 0.003f, high - 0.03f)), 44);
            m.With(ToyFinish.Metal).Turned(Vector3.zero, Vector3.up, _ => edge, 0.004f, new[] { P(r - 0.01f, high - 0.03f), P(r + 0.01f, high - 0.026f), P(r + 0.01f, high), P(r - 0.012f, high), P(r - 0.016f, high - 0.022f) }, 44);
            m.With(ToyFinish.Gloss, 0f).Turned(Vector3.zero, Vector3.up, _ => color, 0f, ToyMesh.Round(2, false, P(r - 0.012f, high - 0.022f), P(r - 0.05f, high - 0.021f), P(r - 0.06f, high - 0.015f), P(r - 0.09f, high - 0.015f), P(0f, high - 0.015f)), 36);
            m.With(ToyFinish.Metal, 0f).Turned(Vector3.up * 0.002f, Vector3.down, _ => edge, 0f, new[] { P(r - 0.004f, 0f), P(r - 0.02f, 0.001f), P(0f, 0.001f) }, 40);
            foreach ((float x, float wide) in new[] { (0.16f, 0.036f), (-0.17f, 0.022f) })
            {
                m.With(ToyFinish.Metal, 0f).Small(V(x, high - 0.016f, 0f), Vector3.up, steel, 0.003f, P(wide * 1.25f, 0f), P(wide * 1.25f, 0.005f), P(wide, 0.007f), P(wide, 0.018f), P(0f, 0.018f));
                m.With(ToyFinish.Satin, 0f).Block(V(x, high + 0.003f, 0f), V(wide * 1.3f, 0.006f, wide * 0.3f), 0.002f, iron, steps: 2);
            }
            return m;
        }

        public static ToyMesh OilDrum()
        {
            ToyMesh m = SteelDrum(Rgb(38, 96, 168), steel, white, white);
            // A drop on both sides, bent around the drum
            Vector2[] drop = ToyMesh.Round(4, true, P(0f, 0.078f), P(0.018f, 0.038f), P(0.042f, -0.002f), P(0.05f, -0.032f), P(0.034f, -0.062f), P(0f, -0.074f), P(-0.034f, -0.062f), P(-0.05f, -0.032f), P(-0.042f, -0.002f), P(-0.018f, 0.038f));
            foreach (float turn in new[] { 0f, 180f })
                m.With(ToyFinish.Gloss, 0f).Sheet(drop.Length, 3, (column, row) =>
                {
                    Vector2 point = drop[column % drop.Length] * (row / 3f);
                    Vector3 way = Quaternion.Euler(0f, turn + point.x / 0.285f * Mathf.Rad2Deg, 0f) * Vector3.back;
                    return (way * 0.2835f + Vector3.up * (0.43f + point.y), way);
                }, (column, row) => dark);
            return m;
        }

        public static ToyMesh ExplosiveBarrel() => SteelDrum(Rgb(206, 40, 34), Rgb(176, 182, 192), Rgb(252, 196, 38), dark);

        public static ToyMesh TrashCan()
        {
            Color32 zinc = Rgb(176, 184, 196);
            ToyMesh m = new ToyMesh().With(ToyFinish.Metal, 0.003f);
            // Soft waves around the can
            m.Skin(90, 8, (column, row) =>
            {
                float angle = column % 90 * Mathf.PI * 2f / 90f, high = row / 8f, wave = row > 0 && row < 8 ? Mathf.Pow(0.5f + 0.5f * Mathf.Cos(angle * 18f), 2f) * 0.0085f : 0f, r = Mathf.Lerp(0.205f, 0.238f, high) + wave;
                return V(Mathf.Cos(angle) * r, 0.025f + high * 0.54f, Mathf.Sin(angle) * r);
            }, (column, row) => zinc);
            m.Turned(Vector3.zero, Vector3.up, _ => zinc, 0f, new[] { P(0f, 0.01f), P(0.2f, 0.01f), P(0.205f, 0f), P(0.216f, 0.001f), P(0.219f, 0.016f), P(0.216f, 0.03f), P(0.2f, 0.034f) }, 40);
            m.Torus(V(0f, 0.57f, 0f), Vector3.up, 0.242f, 0.009f, zinc, 0.011f, 44, 8).With(ToyFinish.Metal, 0f).Torus(V(0f, 0.3f, 0f), Vector3.up, 0.2285f, 0.006f, zinc, 0.008f, 44, 8).With(ToyFinish.Metal, 0.003f);
            m.Turned(Vector3.zero, Vector3.up, _ => Rgb(190, 197, 208), 0f, ToyMesh.Round(3, false, P(0.252f, 0.566f), P(0.259f, 0.574f), P(0.256f, 0.592f), P(0.236f, 0.602f), P(0.2f, 0.606f), P(0.185f, 0.616f), P(0.13f, 0.64f), P(0.06f, 0.652f), P(0f, 0.654f)), 44);
            m.Wire(steel, 0.0095f, V(-0.06f, 0.644f, 0f), V(-0.056f, 0.684f, 0f), V(-0.03f, 0.695f, 0f), V(0.03f, 0.695f, 0f), V(0.056f, 0.684f, 0f), V(0.06f, 0.644f, 0f));
            foreach (float side in new[] { -1f, 1f })
            {
                m.With(ToyFinish.Metal, 0f).Block(V(side * 0.236f, 0.45f, 0f), V(0.014f, 0.04f, 0.15f), 0.005f, steel, steps: 2);
                m.With(ToyFinish.Metal, 0.002f).Wire(steel, 0.0085f, V(side * 0.238f, 0.45f, -0.052f), V(side * 0.27f, 0.44f, -0.054f), V(side * 0.282f, 0.425f, -0.035f), V(side * 0.282f, 0.425f, 0.035f), V(side * 0.27f, 0.44f, 0.054f), V(side * 0.238f, 0.45f, 0.052f));
            }
            return m;
        }

        #endregion

        #region Furniture

        public static ToyMesh Chair()
        {
            ToyMesh m = new ToyMesh().With(ToyFinish.Satin, 0.0026f).Ramp(Rgb(150, 86, 44), Rgb(206, 138, 78));
            Color32 Wave(float t, int seed) => Part(0.35f + 0.6f * Clouds(V(t * 5f, seed * 4.7f, 2f), 2));
            foreach (float side in new[] { -1f, 1f })
            {
                m.Turned(V(side * 0.19f, 0f, -0.185f), V(side * -0.012f, 0.44f, 0.01f), high => Wave(high, side > 0f ? 1 : 2), 0f, ToyMesh.Round(2, false, P(0f, 0f), P(0.0135f, 0.001f), P(0.015f, 0.02f), P(0.02f, 0.14f), P(0.0165f, 0.16f), P(0.0225f, 0.18f), P(0.0165f, 0.2f), P(0.021f, 0.24f), P(0.022f, 0.44f)), 16);
                m.Pipe(new[] { V(side * 0.19f, 0.006f, 0.215f), V(side * 0.185f, 0.24f, 0.19f), V(side * 0.184f, 0.46f, 0.19f), V(side * 0.18f, 0.7f, 0.222f), V(side * 0.172f, 0.93f, 0.275f) }, t => Mathf.Lerp(0.017f, 0.0195f, Mathf.Sin(t * Mathf.PI)), t => Wave(t, 5), 12, detail: 4);
                m.With(ToyFinish.Satin, 0f).Turned(V(side * 0.187f, 0.17f, -0.18f), Vector3.forward, high => Wave(high, 7), 0f, ToyMesh.Round(3, false, P(0.008f, 0f), P(0.0105f, 0.08f), P(0.0135f, 0.188f), P(0.0105f, 0.29f), P(0.008f, 0.375f)), 12).With(ToyFinish.Satin, 0.0026f);
            }
            m.Turned(V(-0.187f, 0.17f, 0.01f), Vector3.right, high => Wave(high, 9), 0f, ToyMesh.Round(3, false, P(0.008f, 0f), P(0.0135f, 0.187f), P(0.008f, 0.374f)), 16);
            Vector2[] seat = ToyMesh.Round(6, true, P(-0.225f, -0.21f), P(0f, -0.232f), P(0.225f, -0.21f), P(0.222f, 0f), P(0.205f, 0.195f), P(0f, 0.212f), P(-0.205f, 0.195f), P(-0.222f, 0f));
            m.At(V(0f, 0.452f, 0f), V(90f, 0f, 0f)).Board(seat, 0.036f, 0.014f, (point, edge) => Part(0.3f + 0.5f * Clouds(V(point.x * 26f, point.y * 3f, 8f), 2))).At(Vector3.zero);
            // The seat is hollowed out a bit
            const int cells = 18;
            m.With(ToyFinish.Satin, 0f).Sheet(cells, cells, (column, row) =>
            {
                float x = (column / (float)cells - 0.5f) * 2f, z = (row / (float)cells - 0.5f) * 2f, flat = Mathf.Sqrt(1f - z * z * 0.5f), deep = Mathf.Sqrt(1f - x * x * 0.5f);
                return (V(x * flat * 0.215f, 0.4706f, z * deep * 0.2f), V(-x * (1f - x * x) * 0.9f, 1f, -z * (1f - z * z) * 0.9f));
            }, (column, row) => Part(0.45f + 0.55f * Clouds(V(column * 0.96f, row * 0.1f, 4f), 2)));
            m.With(ToyFinish.Satin, 0.0024f);
            // The boards of the back are bent
            foreach ((float y, float z, float high) in new[] { (0.875f, 0.262f, 0.085f), (0.745f, 0.233f, 0.05f), (0.64f, 0.212f, 0.05f) })
                m.Skin(16, 14, (column, row) =>
                {
                    float angle = column % 16 * Mathf.PI * 2f / 16f, along = row / 14f * 2f - 1f, c = Mathf.Cos(angle), s = Mathf.Sin(angle), end = row == 0 || row == 14 ? 0.05f : 1f;
                    return V(along * 0.178f, y + Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.6f) * high * 0.5f * end, z + (1f - along * along) * 0.022f + Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.6f) * 0.0095f * end);
                }, (column, row) => Part(0.4f + 0.55f * Clouds(V(row * 0.3f, Mathf.Min(column % 16, 16 - column % 16) * 0.55f, y * 30f), 2)));
            return m;
        }

        public static ToyMesh Stool()
        {
            Color32 leather = Rgb(196, 36, 40);
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0026f);
            m.Turned(Vector3.zero, Vector3.up, _ => leather, 0f, ToyMesh.Round(3, false, P(0.165f, 0.612f), P(0.179f, 0.622f), P(0.186f, 0.645f), P(0.176f, 0.668f), P(0.14f, 0.68f), P(0.06f, 0.6845f), P(0f, 0.6835f)), 44);
            m.With(ToyFinish.Gloss, 0f).Torus(V(0f, 0.6685f, 0f), Vector3.up, 0.1755f, 0.0035f, Rgb(150, 22, 28), 0.0035f, 44, 6);
            m.With(ToyFinish.Metal, 0.0026f).Turned(Vector3.zero, Vector3.up, _ => steel, 0f, new[] { P(0f, 0.585f), P(0.168f, 0.585f), P(0.176f, 0.59f), P(0.176f, 0.616f), P(0.165f, 0.62f) }, 44);
            for (int i = 0; i < 4; i++)
            {
                Vector3 way = Quaternion.Euler(0f, 45f + i * 90f, 0f) * Vector3.forward;
                m.With(ToyFinish.Metal, 0.0022f).Pipe(new[] { way * 0.11f + Vector3.up * 0.59f, way * 0.135f + Vector3.up * 0.52f, way * 0.17f + Vector3.up * 0.3f, way * 0.215f + Vector3.up * 0.018f }, _ => 0.0125f, _ => steel, 10, detail: 4);
                m.With(ToyFinish.Satin, 0f).Small(way * 0.216f, Vector3.up, rubber, 0.004f, P(0f, 0f), P(0.019f, 0f), P(0.018f, 0.032f), P(0.0125f, 0.036f));
            }
            return m.With(ToyFinish.Metal, 0.0022f).Torus(V(0f, 0.2f, 0f), Vector3.up, 0.192f, 0.0095f, steel, 0.0095f, 44, 8);
        }

        public static ToyMesh Table()
        {
            ToyMesh m = new ToyMesh().Ramp(oakDark, Rgb(204, 138, 78));
            const float high = 0.72f;
            for (int i = 0; i < 5; i++)
                Beam(m.With(ToyFinish.Satin, 0.003f), V(0f, high - 0.02f, (i - 2f) * 0.1445f), V(1.24f, 0.04f, 0.1425f), 0.011f, 60 + i, 3);
            m.Ramp(Rgb(92, 54, 30), Rgb(150, 92, 50));
            foreach (float side in new[] { -1f, 1f })
            {
                Beam(m.With(ToyFinish.Satin, 0f), V(0f, high - 0.085f, side * 0.285f), V(1.04f, 0.09f, 0.028f), 0.007f, 70 + (int)side, 1);
                Beam(m, V(side * 0.53f, high - 0.085f, 0f), V(0.028f, 0.09f, 0.54f), 0.007f, 74 + (int)side, 1);
                foreach (float z in new[] { -0.285f, 0.285f })
                {
                    Beam(m.With(ToyFinish.Satin, 0f), V(side * 0.53f, high - 0.1f, z), V(0.072f, 0.125f, 0.072f), 0.009f, 80, 1);
                    m.With(ToyFinish.Satin, 0.0028f).Turned(V(side * 0.53f, 0f, z), Vector3.up, height => Part(0.3f + 0.6f * Clouds(V(height * 9f, side * 4f + 9f, z * 9f + 9f), 2)), 0f, ToyMesh.Round(2, false, P(0f, 0f), P(0.019f, 0.002f), P(0.024f, 0.02f), P(0.021f, 0.045f), P(0.03f, 0.1f), P(0.037f, 0.26f), P(0.0335f, 0.42f), P(0.024f, 0.478f), P(0.035f, 0.5f), P(0.035f, 0.515f), P(0.025f, 0.53f), P(0.031f, 0.56f)), 18);
                }
            }
            return m;
        }

        public static ToyMesh Shelf()
        {
            ToyMesh m = new ToyMesh();
            const float wide = 0.84f, high = 1.5f, deep = 0.3f;
            m.Ramp(Rgb(104, 62, 36), Rgb(150, 94, 54));
            Beam(m.With(ToyFinish.Satin, 0f), V(0f, high * 0.5f + 0.02f, deep * 0.5f - 0.012f), V(wide - 0.03f, high - 0.08f, 0.014f), 0.003f, 90, 8);
            m.Ramp(Rgb(140, 86, 46), Rgb(214, 152, 92));
            foreach (float side in new[] { -1f, 1f })
                Beam(m.With(ToyFinish.Satin, 0.0032f), V(side * (wide * 0.5f - 0.016f), high * 0.5f, 0f), V(0.032f, high - 0.02f, deep), 0.007f, 92 + (int)side, 4);
            for (int i = 0; i < 4; i++)
                Beam(m.With(ToyFinish.Satin, 0.0028f), V(0f, 0.1f + i * 0.43f, -0.002f), V(wide - 0.06f, 0.028f, deep - 0.02f), 0.006f, 96 + i, 3);
            m.With(ToyFinish.Satin, 0.003f).Block(V(0f, high - 0.008f, -0.006f), V(wide + 0.05f, 0.034f, deep + 0.036f), 0.012f, at => Part(0.35f + 0.55f * Clouds(V(at.x * 4f + 9f, at.y * 30f + 9f, at.z * 24f + 9f), 2)), steps: 2, inside: 4);
            m.Block(V(0f, high - 0.036f, -0.004f), V(wide + 0.022f, 0.026f, deep + 0.016f), 0.01f, Rgb(140, 86, 46), steps: 2);
            return m.Block(V(0f, 0.04f, -0.004f), V(wide + 0.014f, 0.08f, deep + 0.012f), 0.009f, Rgb(150, 94, 52), steps: 2);
        }

        /// <summary>A pillow that is thick in the middle, with a seam around it.</summary>
        private static ToyMesh Cushion(ToyMesh m, Vector3 center, Vector3 size, Vector3 euler, Color32 cloth, Color32 seam)
        {
            const int around = 48, rows = 12;
            m.At(center, euler).With(ToyFinish.Matte, 0f);
            Vector3 Edge(float angle, float shrink)
            {
                float x = Mathf.Cos(angle), z = Mathf.Sin(angle), far = Mathf.Pow(Mathf.Pow(Mathf.Abs(x), 7f) + Mathf.Pow(Mathf.Abs(z), 7f), -1f / 7f) * shrink;
                return V(x * far * size.x * 0.5f, 0f, z * far * size.z * 0.5f);
            }
            m.Skin(around, rows, (column, row) =>
            {
                float turned = (row / (float)rows - 0.5f) * Mathf.PI, out_ = Mathf.Cos(turned), up = Mathf.Sin(turned);
                float shrink = row == 0 || row == rows ? 0.0001f : Mathf.Pow(out_, 0.42f);
                return Edge(column % around * Mathf.PI * 2f / around, shrink) + Vector3.up * (Mathf.Sign(up) * Mathf.Pow(Mathf.Abs(up), 0.75f) * size.y * 0.5f);
            }, (column, row) => cloth);
            Vector3[] line = new Vector3[32];
            for (int i = 0; i < 32; i++)
                line[i] = Edge(i * Mathf.PI / 16f, 1.003f);
            return m.Pipe(line, _ => 0.0052f, _ => seam, 6, true, detail: 1).At(Vector3.zero);
        }

        public static ToyMesh Sofa()
        {
            Color32 cloth = Rgb(42, 126, 134), light = Rgb(54, 148, 154), seam = Rgb(28, 92, 100), leg = Rgb(120, 72, 38);
            ToyMesh m = new ToyMesh().With(ToyFinish.Matte, 0.0045f);
            m.Block(V(0f, 0.2f, 0.01f), V(1.6f, 0.2f, 0.74f), 0.05f, cloth, steps: 4);
            m.At(V(0f, 0.5f, 0.335f), V(9f, 0f, 0f)).Block(Vector3.zero, V(1.6f, 0.62f, 0.17f), 0.075f, cloth, steps: 4).At(Vector3.zero);
            foreach (float side in new[] { -1f, 1f })
            {
                // Round arms, a bit wider at the top
                Vector2[] arm = ToyMesh.Round(5, true, P(-0.075f, 0.11f), P(0.075f, 0.11f), P(0.082f, 0.35f), P(0.108f, 0.47f), P(0.094f, 0.56f), P(0f, 0.595f), P(-0.094f, 0.56f), P(-0.108f, 0.47f), P(-0.082f, 0.35f));
                m.At(V(side * 0.84f, 0f, 0f)).With(ToyFinish.Matte, 0.0045f).Board(arm, 0.78f, 0.045f, cloth);
                Vector3[] piping = Array.ConvertAll(new[] { P(-0.055f, 0.15f), P(0.055f, 0.15f), P(0.06f, 0.35f), P(0.078f, 0.47f), P(0.068f, 0.53f), P(0f, 0.557f), P(-0.068f, 0.53f), P(-0.078f, 0.47f), P(-0.06f, 0.35f) }, point => V(point.x, point.y, -0.3885f));
                m.With(ToyFinish.Matte, 0f).Pipe(piping, _ => 0.0055f, _ => seam, 6, true, detail: 4).At(Vector3.zero);
                Cushion(m, V(side * 0.376f, 0.365f, -0.06f), V(0.745f, 0.19f, 0.66f), Vector3.zero, light, seam);
                Cushion(m, V(side * 0.376f, 0.64f, 0.2f), V(0.73f, 0.19f, 0.46f), V(-76f, 0f, 0f), light, seam);
                foreach (float z in new[] { -0.3f, 0.3f })
                    m.With(ToyFinish.Satin, 0f).Turned(V(side * 0.8f, 0f, z), Vector3.up, _ => leg, 0f, new[] { P(0f, 0f), P(0.019f, 0f), P(0.032f, 0.115f), P(0f, 0.12f) }, 16);
            }
            return m;
        }

        public const float LampBulb = 1.36f;

        public static ToyMesh FloorLamp(bool lit)
        {
            Color32 shade = lit ? Rgb(255, 226, 160) : Rgb(232, 218, 188), trim = lit ? Rgb(226, 176, 104) : Rgb(190, 166, 124);
            ToyMesh m = new ToyMesh().With(ToyFinish.Metal, 0.0028f).Turned(Vector3.zero, Vector3.up, _ => brass, 0f, ToyMesh.Round(3, false, P(0f, 0.001f), P(0.15f, 0f), P(0.158f, 0.008f), P(0.15f, 0.02f), P(0.1f, 0.029f), P(0.05f, 0.036f), P(0.026f, 0.052f), P(0.017f, 0.08f)), 40);
            m.Turned(Vector3.zero, Vector3.up, _ => brass, 0f, ToyMesh.Round(2, false, P(0.013f, 0.07f), P(0.0125f, 0.6f), P(0.0125f, 0.66f), P(0.021f, 0.672f), P(0.028f, 0.692f), P(0.021f, 0.712f), P(0.0125f, 0.724f), P(0.0118f, 0.8f), P(0.0115f, 1.24f), P(0.018f, 1.25f), P(0.024f, 1.27f), P(0.022f, 1.3f), P(0f, 1.3f)), 16);
            // The shade is open at the top and the bottom
            m.With(ToyFinish.Matte, 0.003f).Turned(Vector3.zero, Vector3.up, _ => shade, 0f, new[] { P(0.208f, 1.2f), P(0.1875f, 1.29f), P(0.166f, 1.38f), P(0.143f, 1.48f) }, 44, lit);
            m.With(ToyFinish.Matte, 0f).Turned(Vector3.zero, Vector3.up, _ => lit ? Rgb(255, 238, 190) : Rgb(206, 192, 162), 0f, new[] { P(0.14f, 1.48f), P(0.163f, 1.38f), P(0.1845f, 1.29f), P(0.205f, 1.2f) }, 44, lit);
            m.With(ToyFinish.Satin, 0.002f).Torus(V(0f, 1.2f, 0f), Vector3.up, 0.2068f, 0.005f, trim, 0.008f, 44, 6, lit).Torus(V(0f, 1.48f, 0f), Vector3.up, 0.1418f, 0.005f, trim, 0.008f, 44, 6, lit);
            m.With(ToyFinish.Gloss, 0f).Turned(Vector3.zero, Vector3.up, _ => lit ? Rgb(255, 252, 232) : Rgb(244, 244, 240), 0f, ToyMesh.Round(3, false, P(0.017f, 1.29f), P(0.022f, 1.315f), P(0.039f, LampBulb - 0.008f), P(0.034f, LampBulb + 0.026f), P(0f, LampBulb + 0.042f)), 20, lit);
            for (int i = 0; i < 3; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward;
                m.With(ToyFinish.Metal, 0f).Pipe(new[] { way * 0.02f + Vector3.up * 1.285f, way * 0.055f + Vector3.up * 1.31f, way * 0.1f + Vector3.up * 1.43f, way * 0.142f + Vector3.up * 1.478f }, _ => 0.0032f, _ => brass, 8, detail: 4);
            }
            // A chain to pull
            for (int i = 0; i < 9; i++)
                m.Orb(V(0f, 1.262f - i * 0.0115f, -0.06f), Vector3.one * 0.0045f, brass, 5, 8);
            return m.Pipe(new[] { V(0f, 1.27f, -0.02f), V(0f, 1.275f, -0.045f), V(0f, 1.264f, -0.06f) }, _ => 0.0028f, _ => brass, 8, detail: 3).Orb(V(0f, 1.15f, -0.06f), V(0.0085f, 0.012f, 0.0085f), brass, 8, 14);
        }

        public static ToyMesh Bathtub()
        {
            Color32 enamel = Rgb(246, 246, 244), inside = Rgb(252, 252, 250), coat = Rgb(66, 140, 176);
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0045f);
            // How far out and how high, from under the tub over the rim and down on the inside
            Vector2[] wall = ToyMesh.Round(3, false, P(0f, 0.13f), P(0.45f, 0.135f), P(0.72f, 0.17f), P(0.86f, 0.28f), P(0.91f, 0.42f), P(0.945f, 0.54f)), rim = ToyMesh.Round(2, false, P(0.94f, 0.536f), P(1f, 0.546f), P(1.035f, 0.566f), P(1.01f, 0.588f), P(0.95f, 0.588f), P(0.905f, 0.566f), P(0.885f, 0.5f)), well = ToyMesh.Round(3, false, P(0.887f, 0.505f), P(0.85f, 0.36f), P(0.78f, 0.25f), P(0.6f, 0.19f), P(0.3f, 0.175f), P(0f, 0.172f));
            ToyMesh Wrap(Vector2[] line, Color32 color) => m.Sheet(52, line.Length - 1, (column, row) =>
            {
                Vector3 At(float part, int on)
                {
                    float angle = part * Mathf.PI * 2f / 52f, x = Mathf.Cos(angle), z = Mathf.Sin(angle), lean = x > 0f ? 1f + 0.12f * x * Mathf.InverseLerp(0.1f, 0.6f, line[on].y) : 1f;
                    return V(Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 0.8f) * line[on].x * 0.68f * lean, line[on].y + (x > 0f ? x * x * 0.06f * Mathf.InverseLerp(0.3f, 0.58f, line[on].y) : 0f), Mathf.Sign(z) * Mathf.Pow(Mathf.Abs(z), 0.8f) * line[on].x * 0.36f);
                }
                int on = Mathf.Clamp(row, line[0].x == 0f ? 1 : 0, line[line.Length - 1].x == 0f ? line.Length - 2 : line.Length - 1);
                Vector3 up = At(column % 52, Mathf.Min(on + 1, line.Length - 1)) - At(column % 52, Mathf.Max(on - 1, 0)), around = At(column % 52 + 0.2f, on) - At(column % 52 - 0.2f, on);
                return (At(column % 52, row), Vector3.Cross(up * 100f, around * 100f));
            }, (column, row) => color);
            Wrap(wall, coat);
            Wrap(rim, enamel);
            m.With(ToyFinish.Gloss, 0f);
            Wrap(well, inside);
            foreach (float x in new[] { -0.44f, 0.46f })
                foreach (float z in new[] { -1f, 1f })
                    m.With(ToyFinish.Metal, 0.003f).Pipe(new[] { V(x, 0.235f, z * 0.265f), V(x, 0.17f, z * 0.292f), V(x, 0.1f, z * 0.262f), V(x, 0.045f, z * 0.27f), V(x, 0.024f, z * 0.3f) }, t => t < 0.75f ? Mathf.Lerp(0.045f, 0.018f, t / 0.75f) : Mathf.Lerp(0.018f, 0.028f, (t - 0.75f) * 4f), _ => brass, 12, detail: 3);
            // Taps, and a hole with a ring in the bottom
            m.With(ToyFinish.Metal, 0f).Small(V(-0.645f, 0.57f, 0f), Vector3.up, brass, 0.004f, P(0.034f, 0f), P(0.034f, 0.014f), P(0.019f, 0.022f), P(0.019f, 0.07f), P(0f, 0.072f));
            m.With(ToyFinish.Metal, 0.0024f).Pipe(new[] { V(-0.645f, 0.62f, 0f), V(-0.645f, 0.73f, 0f), V(-0.61f, 0.785f, 0f), V(-0.55f, 0.775f, 0f), V(-0.525f, 0.72f, 0f) }, t => Mathf.Lerp(0.0155f, 0.0135f, t), _ => brass, 10, detail: 4);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 tap = V(-0.63f, 0.57f, side * 0.1f);
                m.With(ToyFinish.Metal, 0f).Turned(tap, Vector3.up, _ => brass, 0.003f, new[] { P(0.026f, 0f), P(0.026f, 0.012f), P(0.013f, 0.018f), P(0.011f, 0.052f), P(0f, 0.054f) }, 12);
                m.With(ToyFinish.Gloss, 0f);
                for (int i = 0; i < 2; i++)
                    m.Pipe(new[] { tap + Quaternion.Euler(0f, 45f + i * 90f, 0f) * V(-0.032f, 0.058f, 0f), tap + Vector3.up * 0.06f, tap + Quaternion.Euler(0f, 45f + i * 90f, 0f) * V(0.032f, 0.058f, 0f) }, t => 0.0075f + 0.0035f * Mathf.Abs(t - 0.5f) * 2f, _ => enamel, 8, detail: 3);
                m.Orb(tap + Vector3.up * 0.068f, V(0.011f, 0.006f, 0.011f), side < 0f ? red : Rgb(50, 110, 220), 8, 16);
            }
            return m.With(ToyFinish.Metal, 0f).Small(V(-0.36f, 0.182f, 0f), Vector3.up, steel, 0.0015f, P(0.032f, 0f), P(0.03f, 0.005f), P(0.022f, 0.004f), P(0.021f, 0.001f)).With(ToyFinish.Matte).Small(V(-0.36f, 0.184f, 0f), Vector3.up, dark, 0f, P(0.022f, 0f), P(0f, 0.0005f));
        }

        #endregion

        #region Street

        public static ToyMesh TrafficCone()
        {
            Color32 cone = Rgb(255, 104, 24), band = Rgb(246, 246, 242);
            ToyMesh m = new ToyMesh().With(ToyFinish.Satin, 0.0032f).Block(V(0f, 0.022f, 0f), V(0.4f, 0.044f, 0.4f), 0.014f, Rgb(40, 42, 50), steps: 4);
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f })
                    m.With(ToyFinish.Satin, 0f).Block(V(x * 0.155f, 0.045f, z * 0.155f), V(0.05f, 0.01f, 0.05f), 0.004f, rubber, steps: 2);
            m.With(ToyFinish.Gloss, 0.0032f).Turned(Vector3.zero, Vector3.up, _ => cone, 0f, ToyMesh.Round(4, false, P(0.175f, 0.04f), P(0.172f, 0.056f), P(0.155f, 0.07f), P(0.145f, 0.1f), P(0.1325f, 0.18f)), 52);
            float R(float high) => Mathf.Lerp(0.1325f, 0.036f, (high - 0.18f) / 0.5f);
            void Ring(float from, float to, Color32 color, float more) => m.Turned(Vector3.zero, Vector3.up, _ => color, 0f, new[] { P(R(from) + more - 0.002f, from), P(R(from + 0.004f) + more, from + 0.004f), P(R((from + to) * 0.5f) + more, (from + to) * 0.5f), P(R(to - 0.004f) + more, to - 0.004f), P(R(to) + more - 0.002f, to) }, 52);
            Ring(0.176f, 0.265f, cone, 0f);
            Ring(0.262f, 0.392f, band, 0.0022f);
            Ring(0.389f, 0.455f, cone, 0f);
            Ring(0.452f, 0.535f, band, 0.0022f);
            Ring(0.532f, 0.665f, cone, 0f);
            m.Turned(Vector3.zero, Vector3.up, _ => cone, 0f, ToyMesh.Round(4, false, P(0.0385f, 0.66f), P(0.041f, 0.668f), P(0.041f, 0.682f), P(0.035f, 0.69f), P(0.028f, 0.686f), P(0.026f, 0.66f)), 40);
            return m.With(ToyFinish.Matte, 0f).Turned(V(0f, 0.662f, 0f), Vector3.up, dark, 0f, P(0.0275f, 0f), P(0f, 0.001f));
        }

        public static ToyMesh Tire()
        {
            Color32 tread = Rgb(30, 36, 42), wall = Rgb(48, 50, 58);
            ToyMesh m = new ToyMesh().With(ToyFinish.Satin, 0.0035f);
            const float mid = 0.1f;
            m.Turned(V(0f, mid, 0f), Vector3.up, _ => wall, 0f, ToyMesh.Round(2, false, P(0.19f, -0.075f), P(0.202f, -0.09f), P(0.24f, -0.099f), P(0.285f, -0.095f), P(0.312f, -0.074f), P(0.32f, -0.04f), P(0.322f, 0f), P(0.32f, 0.04f), P(0.312f, 0.074f), P(0.285f, 0.095f), P(0.24f, 0.099f), P(0.202f, 0.09f), P(0.19f, 0.075f)), 48);
            m.With(ToyFinish.Satin, 0f);
            for (int i = 0; i < 30; i++)
                foreach (float side in new[] { -1f, 1f })
                {
                    Quaternion turn = Quaternion.Euler(0f, i * 360f / 30f + (side > 0f ? 180f / 30f : 0f), 0f);
                    m.At(V(0f, mid, 0f) + turn * V(0f, side * 0.041f, 0.3225f), (turn * Quaternion.Euler(side * -7f, 0f, side * 16f)).eulerAngles).Block(Vector3.zero, V(0.041f, 0.064f, 0.018f), 0.005f, tread, steps: 1);
                }
            m.At(V(0f, mid, 0f));
            foreach (float side in new[] { -1f, 1f })
            {
                m.Torus(Vector3.up * (side * 0.0985f), Vector3.up, 0.252f, 0.0035f, Rgb(216, 216, 210), 0.0025f, 48, 5);
                m.With(ToyFinish.Metal, 0f).Turned(Vector3.zero, Vector3.up * side, _ => steel, 0f, ToyMesh.Round(2, false, P(0.196f, 0.072f), P(0.19f, 0.084f), P(0.181f, 0.08f), P(0.176f, 0.05f), P(0.168f, 0.028f), P(0.168f, 0f)), 40).With(ToyFinish.Satin);
            }
            m.With(ToyFinish.Metal, 0f).Turned(V(0f, -0.030f, 0f), Vector3.up, _ => iron, 0.004f, new[] { P(0f, 0f), P(0.05f, 0f), P(0.052f, 0.06f), P(0.03f, 0.068f), P(0f, 0.07f) }, 20);
            for (int i = 0; i < 5; i++)
            {
                m.At(V(0f, mid, 0f), V(0f, i * 72f, 0f)).With(ToyFinish.Metal, 0f).Block(V(0f, 0.004f, 0.108f), V(0.052f, 0.030f, 0.14f), 0.012f, steel, steps: 2).At(V(0f, mid, 0f));
                Stud(m, Quaternion.Euler(0f, 36f + i * 72f, 0f) * V(0f, 0.033f, 0.035f), 0.0065f);
            }
            return m.At(Vector3.zero);
        }

        public static ToyMesh Pallet()
        {
            ToyMesh m = new ToyMesh().Ramp(Rgb(150, 110, 68), Rgb(224, 184, 128));
            for (int i = 0; i < 7; i++)
                Beam(m.With(ToyFinish.Matte, 0.003f), V((i - 3f) * 0.1755f, 0.129f, 0f), V(i % 3 == 0 ? 0.145f : 0.115f, 0.022f, 0.8f), 0.005f, 110 + i, 2);
            for (int i = 0; i < 3; i++)
            {
                float z = (i - 1f) * 0.345f;
                Beam(m.With(ToyFinish.Matte, 0f), V(0f, 0.107f, z), V(1.19f, 0.022f, 0.1f), 0.004f, 120 + i, 2);
                Beam(m.With(ToyFinish.Matte, 0.0028f), V(0f, 0.011f, z), V(1.19f, 0.022f, 0.1f), 0.004f, 124 + i, 2);
                for (int j = 0; j < 3; j++)
                    Beam(m.With(ToyFinish.Matte, 0f), V((j - 1f) * 0.53f, 0.059f, z), V(0.12f, 0.078f, 0.098f), 0.005f, 130 + i * 3 + j, 1);
                for (int j = 0; j < 7; j++)
                    Stud(m, V((j - 3f) * 0.1755f, 0.14f, z), 0.0055f);
            }
            return m;
        }

        public static ToyMesh RoadBarrier()
        {
            Color32 orange = Rgb(250, 100, 26);
            ToyMesh m = new ToyMesh();
            foreach ((float y, float high) in new[] { (0.8f, 0.2f), (0.45f, 0.15f) })
            {
                m.With(ToyFinish.Satin, 0.0032f).Block(V(0f, y, 0f), V(1.24f, high, 0.034f), 0.01f, white, steps: 3);
                foreach (float side in new[] { -1f, 1f })
                    for (int i = 0; i < 6; i++)
                    {
                        float lean = high * 0.34f, half = 0.052f, top = high * 0.5f - 0.005f;
                        m.At(V(side * (-0.5f + i * 0.2f), y, side * 0.0165f), V(0f, side < 0f ? 0f : 180f, 0f)).With(ToyFinish.Satin, 0f).Board(new[] { P(-half - lean, -top), P(half - lean, -top), P(half + lean, top), P(-half + lean, top) }, 0.005f, 0.0016f, orange);
                    }
                m.At(Vector3.zero);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * 0.47f;
                foreach (float z in new[] { -1f, 1f })
                {
                    m.With(ToyFinish.Metal, 0.0028f).Pipe(new[] { V(x, 0.91f, z * 0.03f), V(x, 0.84f, z * 0.042f), V(x, 0.45f, z * 0.13f), V(x, 0.03f, z * 0.235f) }, _ => 0.0155f, _ => steel, 10, detail: 3);
                    m.With(ToyFinish.Satin, 0f).Block(V(x, 0.018f, z * 0.238f), V(0.06f, 0.036f, 0.07f), 0.012f, rubber, steps: 2);
                }
                m.With(ToyFinish.Metal, 0f).Rod(V(x, 0.24f, -0.19f), V(x, 0.24f, 0.19f), 0.009f, 0.009f, steel, 0.002f, 14);
                // A warning light on top
                m.With(ToyFinish.Satin, 0.0025f).Block(V(x, 0.945f, 0f), V(0.085f, 0.07f, 0.065f), 0.014f, yellow, steps: 2);
                m.With(ToyFinish.Satin, 0.0025f).Turned(V(x, 1.04f, 0.03f), Vector3.back, _ => dark, 0.005f, new[] { P(0f, 0f), P(0.066f, 0f), P(0.066f, 0.06f), P(0.058f, 0.064f), P(0.056f, 0.05f) }, 26);
                foreach (float z in new[] { -1f, 1f })
                    m.With(ToyFinish.Gloss, 0f).Orb(V(x, 1.04f, z < 0f ? -0.022f : 0.027f), V(0.055f, 0.055f, 0.022f), Rgb(255, 168, 28), 10, 24, true).Torus(V(x, 1.04f, z < 0f ? -0.041f : 0.046f), Vector3.back, 0.026f, 0.0022f, Rgb(255, 206, 96), 0.002f, 24, 5, true);
            }
            return m;
        }

        public static ToyMesh StopSign()
        {
            ToyMesh m = new ToyMesh().With(ToyFinish.Satin, 0.0032f);
            m.Turned(Vector3.zero, Vector3.up, _ => Rgb(46, 48, 57), 0.012f, new[] { P(0f, 0f), P(0.2f, 0f), P(0.2f, 0.035f), P(0.16f, 0.06f), P(0.045f, 0.075f), P(0.042f, 0.1f), P(0f, 0.1f) }, 52);
            m.With(ToyFinish.Metal, 0.0026f).Block(V(0f, 0.86f, 0.004f), V(0.05f, 1.56f, 0.024f), 0.006f, steel, steps: 3);
            for (int i = 0; i < 18; i++)
                m.With(ToyFinish.Matte, 0f).Turned(V(0f, 0.17f + i * 0.055f, -0.0085f), Vector3.back, _ => dark, 0f, new[] { P(0.0065f, 0f), P(0f, 0.0006f) }, 16);
            Vector2[] Eight(float r)
            {
                Vector2[] points = new Vector2[8];
                for (int i = 0; i < 8; i++)
                    points[i] = P(Mathf.Sin((i + 0.5f) * Mathf.PI / 4f), Mathf.Cos((i + 0.5f) * Mathf.PI / 4f)) * r;
                return points;
            }
            const float y = 1.42f;
            m.At(V(0f, y, -0.018f)).With(ToyFinish.Gloss, 0.0032f).Board(Eight(0.29f), 0.012f, 0.004f, white).With(ToyFinish.Gloss, 0f);
            m.At(V(0f, y, -0.0235f)).Board(Eight(0.272f), 0.006f, 0.002f, Rgb(200, 28, 36)).At(Vector3.zero);
            // The letters are drawn with round strokes
            Vector2[][] letters =
            {
                new[] { P(0.062f, 0.066f), P(0.034f, 0.086f), P(0f, 0.072f), P(0f, 0.03f), P(0.034f, 0.004f), P(0.066f, -0.026f), P(0.062f, -0.072f), P(0.03f, -0.086f), P(-0.002f, -0.066f) },
                new[] { P(0.1f, 0.082f), P(0.138f, 0.082f), P(0.176f, 0.082f) },
                new[] { P(0.138f, 0.08f), P(0.138f, 0f), P(0.138f, -0.085f) },
                new[] { P(0.246f, 0.086f), P(0.214f, 0.058f), P(0.21f, 0f), P(0.214f, -0.058f), P(0.246f, -0.086f), P(0.278f, -0.058f), P(0.282f, 0f), P(0.278f, 0.058f), P(0.246f, 0.086f) },
                new[] { P(0.326f, -0.085f), P(0.326f, 0f), P(0.326f, 0.082f) },
                new[] { P(0.326f, 0.082f), P(0.362f, 0.08f), P(0.386f, 0.044f), P(0.364f, 0.008f), P(0.326f, 0.004f) }
            };
            foreach (Vector2[] letter in letters)
                m.With(ToyFinish.Satin, 0f).Pipe(Array.ConvertAll(letter, point => V(point.x * 0.95f - 0.183f, point.y * 0.95f + y, -0.0235f)), _ => 0.0125f, _ => white, 10, detail: 5);
            foreach (float side in new[] { -0.2f, 0.2f })
                Screw(m, V(0f, y + side, -0.027f), Vector3.back, 0.011f, steel);
            return m;
        }

        public static ToyMesh Bench()
        {
            ToyMesh m = new ToyMesh().Ramp(Rgb(138, 78, 40), Rgb(208, 138, 78));
            foreach ((Vector3 at, float turn) in new[] { (V(0f, 0.448f, -0.2f), 4f), (V(0f, 0.442f, -0.1f), 1f), (V(0f, 0.442f, 0f), 0f), (V(0f, 0.45f, 0.1f), -5f), (V(0f, 0.56f, 0.186f), -75f), (V(0f, 0.665f, 0.214f), -75f), (V(0f, 0.77f, 0.243f), -75f) })
                Beam(m.At(at, V(turn, 0f, 0f)).With(ToyFinish.Satin, 0.003f), Vector3.zero, V(1.5f, 0.03f, 0.084f), 0.011f, 140 + (int)(at.z * 90f), 2);
            m.At(Vector3.zero);
            Color32 cast = Rgb(54, 60, 70);
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * 0.6f;
                void Bar(float thick, float line, params Vector2[] points) => m.With(ToyFinish.Satin, line).Pipe(Array.ConvertAll(points, point => V(x, point.x, point.y)), _ => thick, _ => cast, 10, detail: 3);
                Bar(0.018f, 0.0032f, P(0.02f, 0.3f), P(0.16f, 0.22f), P(0.33f, 0.18f), P(0.5f, 0.196f), P(0.68f, 0.244f), P(0.83f, 0.287f));
                Bar(0.018f, 0.0032f, P(0.02f, -0.27f), P(0.2f, -0.215f), P(0.36f, -0.235f), P(0.418f, -0.2f), P(0.41f, -0.05f), P(0.415f, 0.1f), P(0.43f, 0.19f));
                // The arm rolls up at its end
                Bar(0.0155f, 0.0032f, P(0.66f, 0.24f), P(0.685f, 0.1f), P(0.68f, -0.1f), P(0.665f, -0.24f), P(0.615f, -0.265f), P(0.59f, -0.225f), P(0.615f, -0.195f));
                Bar(0.013f, 0f, P(0.41f, -0.2f), P(0.5f, -0.155f), P(0.6f, -0.175f), P(0.67f, -0.17f));
                Bar(0.0125f, 0f, P(0.2f, -0.215f), P(0.27f, -0.06f), P(0.27f, 0.07f), P(0.2f, 0.212f));
                foreach (float z in new[] { -0.275f, 0.305f })
                    m.With(ToyFinish.Satin, 0f).Turned(V(x, 0f, z), Vector3.up, _ => cast, 0.006f, new[] { P(0f, 0f), P(0.042f, 0f), P(0.04f, 0.014f), P(0.018f, 0.03f), P(0f, 0.032f) }, 18);
                foreach (float z in new[] { -0.2f, -0.1f, 0f, 0.1f })
                    Stud(m, V(x, z == -0.2f ? 0.463f : z == 0.1f ? 0.465f : 0.457f, z), 0.008f);
            }
            return m;
        }

        public static ToyMesh WheelieBin()
        {
            Color32 green = Rgb(42, 122, 74), lid = Rgb(34, 102, 62), deep = Rgb(28, 84, 52);
            ToyMesh m = new ToyMesh().With(ToyFinish.Satin, 0.0038f);
            m.Skin(60, 8, (column, row) =>
            {
                float angle = column % 60 * Mathf.PI * 2f / 60f, high = Mathf.Clamp01((row - 2) / 6f), shrink = row == 0 ? 0.001f : row == 1 ? 0.94f : 1f;
                float x = Mathf.Cos(angle), z = Mathf.Sin(angle), far = Mathf.Pow(Mathf.Pow(Mathf.Abs(x), 9f) + Mathf.Pow(Mathf.Abs(z), 9f), -1f / 9f) * shrink;
                return V(x * far * Mathf.Lerp(0.205f, 0.27f, high), row < 2 ? 0.042f + row * 0.004f : 0.055f + high * 0.835f, z * far * Mathf.Lerp(0.215f, 0.29f, high) - 0.02f + high * 0.02f);
            }, (column, row) => green);
            // A wide edge under the lid
            m.Block(V(0f, 0.895f, 0f), V(0.586f, 0.05f, 0.63f), 0.02f, green, steps: 3);
            m.At(V(0f, 0.945f, -0.01f), V(2.5f, 0f, 0f)).Block(Vector3.zero, V(0.6f, 0.05f, 0.66f), 0.022f, lid, steps: 3).Block(V(0f, 0.03f, -0.02f), V(0.44f, 0.03f, 0.44f), 0.013f, lid, steps: 2).Block(V(0f, 0f, -0.34f), V(0.22f, 0.032f, 0.05f), 0.012f, deep, steps: 2);
            m.At(V(0f, 0.5f, -0.2665f), V(4.2f, 0f, 0f)).With(ToyFinish.Satin, 0.0022f).Block(Vector3.zero, V(0.3f, 0.3f, 0.014f), 0.006f, deep, steps: 2);
            // Three arrows that chase each other
            for (int i = 0; i < 3; i++)
                m.At(V(0f, 0.5f, -0.275f), V(4.2f, 0f, i * 120f)).With(ToyFinish.Satin, 0f).Board(new[] { P(-0.055f, 0.045f), P(0.022f, 0.045f), P(0.022f, 0.027f), P(0.064f, 0.06f), P(0.022f, 0.094f), P(0.022f, 0.076f), P(-0.036f, 0.076f) }, 0.006f, 0.002f, white);
            m.At(Vector3.zero).With(ToyFinish.Satin, 0.003f);
            m.Pipe(new[] { V(-0.2f, 0.91f, 0.3f), V(-0.2f, 0.935f, 0.37f), V(-0.16f, 0.94f, 0.385f), V(0.16f, 0.94f, 0.385f), V(0.2f, 0.935f, 0.37f), V(0.2f, 0.91f, 0.3f) }, _ => 0.0165f, _ => deep, 10, detail: 3);
            m.With(ToyFinish.Metal, 0f).Rod(V(-0.25f, 0.1f, 0.235f), V(0.25f, 0.1f, 0.235f), 0.012f, 0.012f, iron, 0.002f, 14);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 wheel = V(side * 0.235f, 0.1f, 0.235f), way = Vector3.right * side;
                m.With(ToyFinish.Satin, 0.003f).Turned(wheel, way, _ => rubber, 0.012f, new[] { P(0.05f, 0.002f), P(0.1f, 0f), P(0.1f, 0.06f), P(0.068f, 0.062f), P(0.062f, 0.052f) }, 30);
                m.With(ToyFinish.Satin, 0f).Turned(wheel, way, _ => Rgb(150, 156, 168), 0.004f, new[] { P(0.064f, 0.05f), P(0.03f, 0.044f), P(0.022f, 0.062f), P(0f, 0.064f) }, 20);
            }
            return m;
        }

        #endregion

        #region Fun

        private static Vector3 OnBall(int column, int row, int around, int rings)
        {
            float v = Mathf.PI * row / rings, u = Mathf.PI * 2f * (column % around) / around;
            return V(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
        }

        public static ToyMesh BeachBall()
        {
            const float r = 0.24f;
            Color32[] panels = { Rgb(232, 48, 54), white, Rgb(42, 120, 226), white, Rgb(252, 200, 44), white };
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0035f).Sheet(60, 32, (column, row) => (OnBall(column, row, 60, 32) * r + Vector3.up * r, OnBall(column, row, 60, 32)), (column, row) => row < 3 || row > 28 ? white : panels[column % 60 / 10]);
            return m.With(ToyFinish.Satin, 0f).Turned(V(0f, r * 2f - 0.003f, 0f), Vector3.up, Rgb(226, 226, 222), 0.001f, P(0.014f, 0f), P(0.014f, 0.004f), P(0.006f, 0.006f), P(0f, 0.006f));
        }

        public static ToyMesh Basketball()
        {
            const float r = 0.125f;
            ToyMesh m = new ToyMesh().With(ToyFinish.Satin, 0.0024f).Ramp(Rgb(206, 88, 26), Rgb(244, 130, 50));
            m.Sheet(56, 32, (column, row) =>
            {
                Vector3 way = OnBall(column, row, 56, 32), rough = way * 24f + Vector3.one * 30f;
                return (way * r + Vector3.up * r, way + (V(Noise(rough), Noise(rough + Vector3.one * 5f), Noise(rough + Vector3.one * 9f)) - Vector3.one * 0.5f) * 0.3f);
            }, (column, row) => Part(0.35f + 0.5f * Noise(OnBall(column, row, 56, 32) * 23f + Vector3.one * 30f)));
            Vector3 middle = Vector3.up * r;
            m.With(ToyFinish.Matte, 0f).Torus(middle, Vector3.up, r, 0.0023f, rubber, 0.0026f, 56, 6).Torus(middle, Vector3.right, r, 0.0023f, rubber, 0.0026f, 56, 6);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3[] line = new Vector3[28];
                for (int i = 0; i < 28; i++)
                {
                    float a = i * Mathf.PI / 14f;
                    line[i] = middle + V(side * Mathf.Lerp(0.42f, 0.78f, Mathf.Sin(a) * Mathf.Sin(a)), Mathf.Cos(a) * 0.86f, Mathf.Sin(a) * 0.72f).normalized * r;
                }
                m.Pipe(line, _ => 0.0025f, _ => rubber, 6, true, detail: 2);
            }
            return m;
        }

        public static ToyMesh Watermelon()
        {
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0032f).Ramp(Rgb(24, 74, 36), Rgb(42, 112, 46), Rgb(140, 190, 84), Rgb(176, 214, 112));
            const int around = 104, rings = 32;
            m.Sheet(around, rings, (column, row) =>
            {
                float v = Mathf.PI * row / rings, u = Mathf.PI * 2f * (column % around) / around;
                Vector3 way = V(Mathf.Cos(v), Mathf.Sin(v) * Mathf.Cos(u), Mathf.Sin(v) * Mathf.Sin(u));
                return (V(0f, 0.15f, 0f) + Vector3.Scale(way, V(0.2f, 0.15f, 0.15f)), V(way.x / 0.2f, way.y / 0.15f, way.z / 0.15f));
            }, (column, row) =>
            {
                float u = column % around / (float)around, v = row / (float)rings;
                Vector3 round = V(Mathf.Cos(u * Mathf.PI * 2f) * 2f + 8f, v * 9f, Mathf.Sin(u * Mathf.PI * 2f) * 2f + 8f);
                float stripe = Mathf.Repeat(u * 11f + (Clouds(round, 3) - 0.5f) * 0.9f, 1f);
                return Part(Mathf.SmoothStep(0f, 1f, Mathf.Abs(stripe - 0.5f) * 3.4f - 0.35f) * 0.85f + 0.12f * Noise(round * 4f));
            });
            return m.With(ToyFinish.Matte, 0.0016f).Pipe(new[] { V(0.195f, 0.15f, 0f), V(0.214f, 0.154f, 0f), V(0.228f, 0.168f, 0.006f), V(0.232f, 0.186f, 0.016f) }, t => Mathf.Lerp(0.0085f, 0.005f, t), _ => Rgb(146, 126, 62), 12, detail: 5);
        }

        public static ToyMesh Dynamite()
        {
            Color32 stick = Rgb(214, 38, 38), paper = Rgb(240, 216, 170), cord = Rgb(226, 200, 150);
            ToyMesh m = new ToyMesh();
            for (int i = 0; i < 7; i++)
            {
                Vector3 at = i == 0 ? Vector3.zero : Quaternion.Euler(0f, i * 60f, 0f) * V(0f, 0f, 0.0655f);
                m.With(ToyFinish.Satin, i == 0 ? 0f : 0.0022f).Turned(at, Vector3.up, _ => stick, 0.004f, new[] { P(0f, 0f), P(0.032f, 0f), P(0.032f, 0.27f), P(0.027f, 0.276f), P(0.024f, 0.27f) }, 18);
                m.With(ToyFinish.Matte, 0f).Small(at + Vector3.up * 0.271f, Vector3.up, paper, 0f, P(0.026f, 0f), P(0f, 0.002f));
                if (i > 0)
                    m.Pipe(new[] { at + Vector3.up * 0.27f, at * 0.9f + Vector3.up * 0.3f, at * 0.4f + Vector3.up * 0.315f, Vector3.up * 0.33f }, _ => 0.0042f, _ => cord, 6, detail: 3);
            }
            // Tape around all of them
            foreach (float y in new[] { 0.065f, 0.205f })
                m.With(ToyFinish.Gloss, 0.0018f).Skin(60, 5, (column, row) =>
                {
                    float angle = column % 60 * 6f, off = Mathf.Abs(Mathf.Repeat(angle + 30f, 60f) - 30f), side = 0.0655f * Mathf.Sin(off * Mathf.Deg2Rad);
                    float r = off < 9.74f ? 0.0655f * Mathf.Cos(off * Mathf.Deg2Rad) + Mathf.Sqrt(0.032f * 0.032f - side * side) : 0.0887f / Mathf.Cos((30f - off) * Mathf.Deg2Rad);
                    return Quaternion.Euler(0f, angle, 0f) * V(0f, y + (row / 5f - 0.5f) * 0.046f, r + (row == 0 || row == 5 ? 0f : 0.0026f));
                }, (column, row) => rubber);
            m.With(ToyFinish.Matte, 0.0016f).Pipe(new[] { V(0f, 0.27f, 0f), V(0f, 0.33f, 0f), V(0.012f, 0.37f, 0f), V(0.04f, 0.392f, 0f), V(0.066f, 0.412f, 0f) }, _ => 0.0078f, t => t > 0.93f ? Rgb(255, 150, 50) : Mathf.Repeat(t * 15f, 1f) < 0.5f ? cord : Rgb(150, 120, 84), 10);
            // A label on the front
            m.At(V(0f, 0.136f, -0.0985f)).With(ToyFinish.Matte, 0.0012f).Block(Vector3.zero, V(0.112f, 0.066f, 0.008f), 0.003f, paper, steps: 2).With(ToyFinish.Matte, 0f);
            void Stroke(params Vector2[] points) => m.Pipe(Array.ConvertAll(points, point => V(point.x, point.y, -0.004f)), _ => 0.0042f, _ => Rgb(60, 34, 26), 6, detail: 3);
            foreach (float x in new[] { -0.034f, 0.034f })
            {
                Stroke(P(x - 0.0115f, 0.019f), P(x, 0.019f), P(x + 0.0115f, 0.019f));
                Stroke(P(x, 0.018f), P(x, 0f), P(x, -0.019f));
            }
            Stroke(P(-0.011f, -0.019f), P(-0.011f, 0f), P(-0.011f, 0.019f));
            Stroke(P(-0.011f, 0.019f), P(0f, 0f), P(0.011f, -0.019f));
            Stroke(P(0.011f, -0.019f), P(0.011f, 0f), P(0.011f, 0.019f));
            return m.At(Vector3.zero);
        }

        public static ToyMesh PartyBalloon()
        {
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0032f).Turned(Vector3.zero, Vector3.up, _ => Rgb(232, 40, 62), 0f, ToyMesh.Round(7, false, P(0.012f, 0.312f), P(0.03f, 0.33f), P(0.09f, 0.4f), P(0.137f, 0.49f), P(0.15f, 0.575f), P(0.128f, 0.655f), P(0.076f, 0.705f), P(0f, 0.72f)), 56);
            m.With(ToyFinish.Gloss, 0.002f).Turned(Vector3.zero, Vector3.up, _ => Rgb(196, 24, 46), 0f, ToyMesh.Round(4, false, P(0f, 0.292f), P(0.02f, 0.286f), P(0.022f, 0.292f), P(0.011f, 0.304f), P(0.013f, 0.316f)), 28);
            return m.With(ToyFinish.Matte, 0f).Pipe(new[] { V(0f, 0.3f, 0f), V(0.006f, 0.25f, 0.003f), V(-0.01f, 0.17f, -0.004f), V(0.009f, 0.08f, 0.004f), V(-0.004f, 0.003f, 0f) }, _ => 0.0019f, _ => white, 6);
        }

        public const float TrampolineBed = 0.34f, TrampolineWide = 0.78f;

        public static ToyMesh Trampoline()
        {
            Color32 pad = Rgb(38, 104, 220), stitch = Rgb(250, 206, 60);
            ToyMesh m = new ToyMesh().With(ToyFinish.Satin, 0.0045f);
            m.Torus(V(0f, TrampolineBed, 0f), Vector3.up, 0.9f, 0.105f, pad, 0.036f, 64, 12);
            m.With(ToyFinish.Satin, 0f).Torus(V(0f, TrampolineBed + 0.0365f, 0f), Vector3.up, 0.9f, 0.005f, stitch, 0.0035f, 64, 5);
            for (int i = 0; i < 12; i++)
                m.At(V(0f, TrampolineBed, 0f), V(0f, i * 30f, 0f)).Pipe(new[] { V(0f, 0.008f, 0.8f), V(0f, 0.0335f, 0.845f), V(0f, 0.0385f, 0.9f), V(0f, 0.0335f, 0.955f), V(0f, 0.006f, 1f) }, _ => 0.0042f, _ => Rgb(26, 74, 170), 5, detail: 2);
            m.At(Vector3.zero).With(ToyFinish.Matte, 0f).Ramp(Rgb(28, 30, 38), Rgb(58, 62, 74));
            m.Turned(Vector3.zero, Vector3.up, high => Part((TrampolineBed - high) * 42f), 0f, ToyMesh.Round(4, false, P(0.81f, TrampolineBed), P(0.6f, TrampolineBed - 0.006f), P(0.3f, TrampolineBed - 0.012f), P(0f, TrampolineBed - 0.014f)), 56);
            m.Turned(V(0f, TrampolineBed - 0.016f, 0f), Vector3.down, rubber, 0f, P(0.81f, 0f), P(0f, 0.002f));
            foreach (float r in new[] { 0.34f, 0.37f })
                m.With(ToyFinish.Satin).Torus(V(0f, TrampolineBed - 0.0105f, 0f), Vector3.up, r, 0.0045f, stitch, 0.0022f, 48, 5);
            for (int i = 0; i < 6; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward;
                m.With(ToyFinish.Metal, 0.003f).Pipe(new[] { way * 0.9f + Vector3.up * (TrampolineBed - 0.02f), way * 0.915f + Vector3.up * 0.2f, way * 0.945f + Vector3.up * 0.03f }, _ => 0.0205f, _ => steel, 12, detail: 3);
                m.With(ToyFinish.Satin, 0f).Turned(way * 0.948f, Vector3.up, _ => rubber, 0.008f, new[] { P(0f, 0f), P(0.034f, 0f), P(0.032f, 0.05f), P(0.02f, 0.056f) }, 18);
            }
            return m;
        }

        public static ToyMesh GasBottle()
        {
            Color32 coat = Rgb(240, 128, 34), warn = Rgb(250, 208, 60);
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0032f);
            m.Turned(Vector3.zero, Vector3.up, _ => coat, 0f, ToyMesh.Round(3, false, P(0f, 0.032f), P(0.08f, 0.036f), P(0.135f, 0.058f), P(0.155f, 0.1f), P(0.156f, 0.16f), P(0.156f, 0.196f)), 42);
            m.Turned(Vector3.zero, Vector3.up, _ => white, 0.003f, new[] { P(0.152f, 0.192f), P(0.1575f, 0.195f), P(0.1575f, 0.3f), P(0.152f, 0.303f) }, 42);
            m.Turned(Vector3.zero, Vector3.up, _ => coat, 0f, ToyMesh.Round(3, false, P(0.156f, 0.299f), P(0.156f, 0.34f), P(0.148f, 0.395f), P(0.12f, 0.436f), P(0.07f, 0.462f), P(0f, 0.47f)), 42);
            m.With(ToyFinish.Satin, 0.0028f).Turned(Vector3.zero, Vector3.up, _ => Mix(coat, dark, 0.25f), 0f, new[] { P(0.1f, 0.05f), P(0.122f, 0.045f), P(0.126f, 0f), P(0.114f, 0f), P(0.108f, 0.05f) }, 36);
            // A collar with an opening at the front, and the valve in it
            m.With(ToyFinish.Satin, 0.0026f).Skin(14, 36, (column, row) =>
            {
                float angle = column % 14 * Mathf.PI * 2f / 14f, c = Mathf.Cos(angle), s = Mathf.Sin(angle), end = row == 0 || row == 36 ? 0.05f : 1f, high = Mathf.Lerp(0.03f, 0.05f, Mathf.Sin(row / 36f * Mathf.PI));
                return Quaternion.Euler(0f, 180f + Mathf.Lerp(48f, 312f, row / 36f), 0f) * V(0f, 0.492f + Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.5f) * high * end, 0.092f + Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.6f) * 0.0055f * end);
            }, (column, row) => coat);
            m.With(ToyFinish.Metal, 0f).Small(V(0f, 0.455f, 0f), Vector3.up, brass, 0.003f, P(0.024f, 0f), P(0.022f, 0.022f), P(0.015f, 0.027f), P(0.015f, 0.062f), P(0.008f, 0.066f), P(0.008f, 0.078f)).Small(V(0f, 0.5f, 0f), Vector3.back, brass, 0.002f, P(0.011f, 0f), P(0.011f, 0.028f), P(0.015f, 0.03f), P(0.015f, 0.046f), P(0.008f, 0.047f), P(0.007f, 0.036f));
            m.With(ToyFinish.Gloss, 0.002f).Skin(48, 8, (column, row) =>
            {
                float angle = column % 48 * Mathf.PI * 2f / 48f, turned = row / 8f * Mathf.PI, r = (0.03f + 0.0025f * Mathf.Cos(angle * 6f)) * Mathf.Pow(Mathf.Sin(Mathf.Clamp(turned, 0.02f, Mathf.PI - 0.02f)), 0.4f);
                return V(Mathf.Cos(angle) * r, 0.542f - Mathf.Cos(turned) * 0.0095f, Mathf.Sin(angle) * r);
            }, (column, row) => red);
            // A warning sign with a flame
            m.At(V(0f, 0.248f, -0.1585f), V(0f, 0f, 45f)).With(ToyFinish.Satin, 0f).Block(Vector3.zero, V(0.074f, 0.074f, 0.008f), 0.0035f, dark, steps: 2).Block(V(0f, 0f, -0.0015f), V(0.066f, 0.066f, 0.008f), 0.003f, warn, steps: 2);
            return m.At(V(0f, 0.245f, -0.1635f)).Board(ToyMesh.Round(3, true, P(0f, -0.026f), P(0.016f, -0.018f), P(0.0175f, -0.002f), P(0.009f, 0.01f), P(0.0045f, 0.029f), P(-0.008f, 0.014f), P(-0.0105f, 0.004f), P(-0.0165f, 0.006f), P(-0.0185f, -0.008f), P(-0.014f, -0.021f)), 0.003f, 0.001f, Rgb(214, 42, 34)).At(Vector3.zero);
        }

        public static ToyMesh RubberDuck()
        {
            Color32 duck = Rgb(255, 208, 30), beak = Rgb(255, 122, 24);
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.003f);
            // The body, chest and head melt into each other
            (Vector3 at, Vector3 size)[] lumps = { (V(0f, 0.085f, 0.015f), V(0.098f, 0.085f, 0.13f)), (V(0f, 0.1f, -0.055f), V(0.078f, 0.08f, 0.075f)), (V(0f, 0.222f, -0.068f), V(0.074f, 0.07f, 0.076f)), (V(0f, 0.13f, 0.125f), V(0.034f, 0.024f, 0.045f)), (V(0f, 0.157f, 0.158f), V(0.016f, 0.014f, 0.02f)) };
            float Inside(Vector3 at)
            {
                float sum = 0f;
                foreach ((Vector3 middle, Vector3 size) in lumps)
                {
                    Vector3 away = at - middle;
                    sum += Mathf.Exp(-3.2f * (V(away.x / size.x, away.y / size.y, away.z / size.z).sqrMagnitude - 1f));
                }
                return sum - 1f;
            }
            Vector3 Slope(Vector3 at) => V(Inside(at - Vector3.right * 0.002f) - Inside(at + Vector3.right * 0.002f), Inside(at - Vector3.up * 0.002f) - Inside(at + Vector3.up * 0.002f), Inside(at - Vector3.forward * 0.002f) - Inside(at + Vector3.forward * 0.002f)).normalized;
            Vector3 Surface(Vector3 from, Vector3 ray)
            {
                float near = 0f, far = 0.16f;
                for (int i = 0; i < 18; i++)
                {
                    float middle = (near + far) * 0.5f;
                    if (Inside(from + ray * middle) > 0f)
                        near = middle;
                    else
                        far = middle;
                }
                return from + ray * near;
            }
            // Rays out of a line from the tail over the body up to the head find the skin
            Vector3[] spine = { Surface(V(0f, 0.157f, 0.158f), V(0f, 0.7f, 0.7f)), V(0f, 0.125f, 0.118f), V(0f, 0.09f, 0.045f), V(0f, 0.1f, -0.03f), V(0f, 0.16f, -0.066f), V(0f, 0.222f, -0.068f), Surface(V(0f, 0.222f, -0.068f), Vector3.up) };
            const int around = 40, rows = 46;
            m.Sheet(around, rows, (column, row) =>
            {
                float t = (1f - Mathf.Cos(row * Mathf.PI / rows)) * 0.5f;
                Vector3 from = ToyMesh.Curve(spine, t), way = (ToyMesh.Curve(spine, Mathf.Min(t + 0.02f, 1f)) - ToyMesh.Curve(spine, Mathf.Max(t - 0.02f, 0f))).normalized, up = Vector3.Cross(way, Vector3.right);
                float angle = column % around * Mathf.PI * 2f / around;
                if (row == 0 || row == rows)
                    return (from, Slope(from));
                Vector3 at = Surface(from, Vector3.right * Mathf.Cos(angle) + up * Mathf.Sin(angle));
                return (at, Slope(at));
            }, (column, row) => duck);
            foreach (float side in new[] { -1f, 1f })
            {
                // Wings that stand out a little
                m.At(V(side * 0.094f, 0.1f, 0.028f), V(-14f, side * 7f, side * -14f)).With(ToyFinish.Gloss, 0.0026f).Orb(Vector3.zero, V(0.017f, 0.04f, 0.072f), Rgb(250, 190, 20), 12, 20).At(Vector3.zero);
                m.With(ToyFinish.Gloss, 0f).Orb(V(side * 0.036f, 0.244f, -0.123f), V(0.0155f, 0.019f, 0.0135f), white, 10, 18).Orb(V(side * 0.0375f, 0.245f, -0.1325f), V(0.0095f, 0.0125f, 0.007f), Rgb(20, 20, 26), 8, 16).Orb(V(side * 0.035f, 0.2505f, -0.1385f), V(0.0032f, 0.0036f, 0.002f), white, 6, 10, true);
            }
            return m.With(ToyFinish.Gloss, 0.0022f).Orb(V(0f, 0.2165f, -0.149f), V(0.034f, 0.0105f, 0.034f), beak, 10, 24).Orb(V(0f, 0.2045f, -0.142f), V(0.027f, 0.0085f, 0.027f), Rgb(232, 96, 16), 8, 20);
        }

        #endregion

        #region Pieces

        public static ToyMesh Splinter()
        {
            ToyMesh m = new ToyMesh().With(ToyFinish.Satin, 0.0018f).Ramp(pineDark, pine);
            return m.Block(Vector3.zero, V(0.055f, 0.018f, 0.2f), 0.005f, at => Part(Clouds(V(at.x * 60f + 9f, at.y * 60f + 9f, at.z * 9f + 9f), 2)), 0.35f, steps: 2, inside: 4);
        }

        public static ToyMesh Scrap() => new ToyMesh().With(ToyFinish.Metal, 0.0018f).Block(Vector3.zero, V(0.12f, 0.012f, 0.09f), 0.005f, steel, 0.5f, steps: 2);

        public static ToyMesh CardPiece() => new ToyMesh().With(ToyFinish.Matte, 0.0018f).Block(Vector3.zero, V(0.15f, 0.008f, 0.12f), 0.0035f, Rgb(206, 158, 104), 0.8f, steps: 2);

        /// <summary>A piece of a watermelon with its rind under it.</summary>
        public static ToyMesh MelonPiece()
        {
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.002f);
            float Wide(int column) => 0.062f * (1f + 0.22f * Mathf.Sin(column % 36 * Mathf.PI * 2f / 36f * 3f));
            Vector3 Out(int column) => V(Mathf.Cos(column % 36 * Mathf.PI * 2f / 36f), 0f, Mathf.Sin(column % 36 * Mathf.PI * 2f / 36f));
            m.Skin(36, 9, (column, row) => Out(column) * (Wide(column) * Mathf.Sqrt(row / 9f)) + Vector3.up * (row / 9f * 0.02f), (column, row) => Rgb(44, 112, 48));
            m.Skin(36, 2, (column, row) => Out(column) * (Wide(column) * (1f - row * 0.02f)) + Vector3.up * (0.02f + row * 0.004f), (column, row) => Rgb(222, 236, 186));
            m.With(ToyFinish.Gloss, 0f).Skin(36, 8, (column, row) => Out(column) * (Wide(column) * 0.96f * (1f - row / 8f)) + Vector3.up * (0.028f + 0.022f * Mathf.Sin(row / 8f * Mathf.PI * 0.5f)), (column, row) => Rgb(236, 62, 74));
            for (int i = 0; i < 6; i++)
                m.Orb(Quaternion.Euler(0f, i * 60f + 15f, 0f) * V(0f, 0.0445f, 0.029f), V(0.003f, 0.0025f, 0.005f), Rgb(36, 26, 24), 6, 10);
            return m;
        }

        #endregion
    }
}
