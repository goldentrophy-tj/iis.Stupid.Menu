/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyModels.cs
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


using iiMenu.Modules.Classes.Builders;
using iiMenu.Modules.Classes.Comfort;
using iiMenu.Modules.Classes.Gore;
using iiMenu.Modules.Classes.Music;
using iiMenu.Modules.Classes.Props;
using iiMenu.Modules.Classes.Sports;
using System;
using UnityEngine;
using static iiMenu.Modules.Classes.Toys.ToyKit;

namespace iiMenu.Modules.Classes.Toys
{
    /// <summary>The detailed models of the props, made of round shapes.</summary>
    public static partial class ToyModels
    {
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static Vector2 P(float x, float y) => new Vector2(x, y);
        private static Color32 Mix(Color32 a, Color32 b, float amount) => Color32.Lerp(a, b, amount);
        private static Color32 Part(float amount) => ToyMesh.Part(amount);

        private static readonly Color32 steel = Rgb(196, 202, 212), iron = Rgb(112, 118, 130), dark = Rgb(44, 47, 56), rubber = Rgb(30, 32, 38), brass = Rgb(226, 170, 74), copper = Rgb(216, 126, 74), white = Rgb(242, 242, 238), red = Rgb(208, 42, 42), yellow = Rgb(252, 190, 38);

        public static ToyMesh Screw(ToyMesh m, Vector3 at, Vector3 way, float size, Color32 color)
        {
            way = way.normalized;
            return m.With(ToyFinish.Metal).Turned(at - way * size * 0.2f, way, _ => color, 0f, new[] { P(size, 0f), P(size, size * 0.3f), P(size * 0.8f, size * 0.5f), P(0f, size * 0.55f) }, 18);
        }

        private static bool InStar(float x, float y, float radius)
        {
            float angle = Mathf.Repeat(Mathf.Atan2(x, y), Mathf.PI * 0.4f) - Mathf.PI * 0.2f, far = Mathf.Sqrt(x * x + y * y), tip = Mathf.Abs(angle);
            // From the tip of the star down to the corner next to it
            Vector2 a = P(Mathf.Cos(Mathf.PI * 0.2f), Mathf.Sin(Mathf.PI * 0.2f)) * radius, b = P(radius * 0.46f, 0f), at = P(Mathf.Cos(tip), Mathf.Sin(tip)) * far;
            return (a.x - b.x) * (at.y - b.y) - (a.y - b.y) * (at.x - b.x) > 0f;
        }

        public static ToyMesh Glove()
        {
            Color32 leather = Rgb(66, 58, 56), strap = Rgb(44, 40, 42), wire = Rgb(222, 58, 46), light = Rgb(120, 226, 255);
            ToyMesh m = new ToyMesh().With(ToyFinish.Satin, 0.0009f);
            // Padded plate on the back of the hand, the engine and a wrist band that goes all around
            m.Block(V(0f, 0.033f, -0.014f), V(0.066f, 0.014f, 0.09f), 0.0068f, leather, 0.86f).Block(V(0f, 0.0405f, -0.018f), V(0.05f, 0.008f, 0.064f), 0.0038f, strap, 0.9f);
            m.With(ToyFinish.Metal).Block(V(0f, 0.045f, -0.02f), V(0.042f, 0.008f, 0.052f), 0.0035f, steel, 0.92f);
            m.Turned(V(0f, 0.047f, -0.02f), Vector3.up, copper, 0.0012f, P(0.0195f, 0f), P(0.0195f, 0.004f), P(0.0165f, 0.006f), P(0.0165f, 0.0095f), P(0.0125f, 0.0105f), P(0.0115f, 0.0085f), P(0f, 0.0085f));
            m.With(ToyFinish.Gloss).Orb(V(0f, 0.0555f, -0.02f), V(0.0108f, 0.0045f, 0.0108f), light, 10, 30, true);
            m.With(ToyFinish.Metal);
            for (int i = 0; i < 4; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI * 0.5f;
                Screw(m, V(Mathf.Cos(angle) * 0.0235f * 0.78f, 0.0492f, -0.02f + Mathf.Sin(angle) * 0.03f * 0.78f), Vector3.up, 0.0026f, iron);
            }
            m.With(ToyFinish.Satin).Turned(V(0f, 0f, -0.092f), Vector3.forward, leather, 0.0025f, P(0.0385f, 0.001f), P(0.0385f, 0.035f), P(0.0405f, 0.037f), P(0.0435f, 0.036f), P(0.0445f, 0.018f), P(0.0438f, 0f), P(0.0405f, -0.001f), P(0.0385f, 0.001f));
            m.With(ToyFinish.Metal).Turned(V(0f, 0f, -0.082f), Vector3.forward, copper, 0.001f, P(0.0442f, 0f), P(0.0472f, 0.001f), P(0.0472f, 0.009f), P(0.0442f, 0.01f));
            m.Block(V(0f, 0.0475f, -0.077f), V(0.018f, 0.006f, 0.015f), 0.002f, steel);
            foreach (float side in new[] { -1f, 1f })
            {
                // Pistons to the knuckles, wires back to the band and two emitter prongs
                m.With(ToyFinish.Metal).Rod(V(side * 0.0165f, 0.0445f, 0.008f), V(side * 0.0165f, 0.0385f, 0.034f), 0.0046f, 0.0046f, iron, 0.001f, 24).Rod(V(side * 0.0165f, 0.0387f, 0.033f), V(side * 0.0165f, 0.0335f, 0.056f), 0.0028f, 0.0028f, steel, 0.0006f, 20);
                m.Orb(V(side * 0.0165f, 0.0332f, 0.057f), Vector3.one * 0.0052f, copper, 12, 20);
                m.With(ToyFinish.Gloss).Pipe(wire, 0.0018f, V(side * 0.012f, 0.049f, -0.036f), V(side * 0.0165f, 0.0535f, -0.05f), V(side * 0.0185f, 0.049f, -0.064f), V(side * 0.0165f, 0.0435f, -0.074f));
                m.With(ToyFinish.Satin).Block(V(side * 0.0275f, 0.0385f, -0.012f), V(0.007f, 0.007f, 0.046f), 0.003f, dark);
                m.With(ToyFinish.Gloss).Block(V(side * 0.0275f, 0.0415f, -0.012f), V(0.003f, 0.003f, 0.03f), 0.0014f, light, glow: true);
            }
            return m;
        }

        public static ToyMesh ToolGun()
        {
            Color32 shell = Rgb(240, 242, 246), blue = Rgb(70, 190, 255), orange = Rgb(255, 140, 40), line = Rgb(150, 156, 168);
            ToyMesh m = new ToyMesh().With(ToyFinish.Satin, 0.0011f);
            Vector2[] grip = ToyMesh.Round(7, true, P(-0.018f, 0.03f), P(0.021f, 0.03f), P(0.02f, 0.006f), P(0.0165f, -0.004f), P(0.0215f, -0.018f), P(0.0165f, -0.031f), P(0.0195f, -0.046f), P(0.0165f, -0.066f), P(-0.02f, -0.07f), P(-0.0265f, -0.058f), P(-0.0225f, -0.02f));
            m.At(V(0f, -0.006f, -0.01f), V(14f, 90f, 0f)).Board(Array.ConvertAll(grip, point => P(-point.x, point.y)), 0.032f, 0.009f, rubber).At(Vector3.zero);
            Vector3 C(float z) => V(0f, 0.055f, z);
            // The body is one turned shell, a bit flat on its sides
            Vector2[] body = ToyMesh.Round(7, false, P(0.02f, -0.058f), P(0.0295f, -0.05f), P(0.0335f, -0.025f), P(0.034f, 0.02f), P(0.0325f, 0.07f), P(0.0275f, 0.115f), P(0.019f, 0.134f));
            m.With(ToyFinish.Gloss).Sheet(44, body.Length - 1, (column, row) =>
            {
                float angle = column % 44 * Mathf.PI * 2f / 44f, x = Mathf.Cos(angle), y = Mathf.Sin(angle), flat = 0.84f;
                Vector2 slope = body[Mathf.Min(row + 1, body.Length - 1)] - body[Mathf.Max(row - 1, 0)];
                return (C(body[row].y) + V(x * body[row].x * flat, y * body[row].x, 0f), V(x * slope.y / flat, y * slope.y, -slope.x));
            }, (column, row) => shell);
            m.With(ToyFinish.Satin).Turned(C(-0.066f), Vector3.forward, dark, 0.002f, P(0f, 0.002f), P(0.0185f, 0.002f), P(0.0195f, 0f), P(0.0255f, 0.002f), P(0.0265f, 0.013f), P(0.02f, 0.016f));
            m.With(ToyFinish.Gloss).Orb(C(-0.064f), V(0.0165f, 0.0165f, 0.004f), blue, 10, 32, true);
            m.With(ToyFinish.Gloss).Block(V(0f, 0.0895f, 0.024f), V(0.018f, 0.013f, 0.098f), 0.0058f, orange, 0.8f).With(ToyFinish.Satin).Block(V(0f, 0.0965f, 0.055f), V(0.006f, 0.008f, 0.014f), 0.0025f, dark).Block(V(0f, 0.0965f, -0.012f), V(0.013f, 0.008f, 0.01f), 0.0025f, dark);
            foreach (float side in new[] { -1f, 1f })
            {
                m.With(ToyFinish.Satin).Block(V(side * 0.0278f, 0.055f, 0.03f), V(0.005f, 0.018f, 0.076f), 0.0024f, dark, 1f, 0.8f);
                for (int i = 0; i < 4; i++)
                    m.With(ToyFinish.Gloss).Block(V(side * 0.0302f, 0.055f, 0.006f + i * 0.016f), V(0.0028f, 0.0085f, 0.0085f), 0.0013f, blue, glow: true);
                Screw(m, V(side * 0.0262f, 0.055f, -0.033f), Vector3.right * side, 0.0042f, steel);
            }
            m.With(ToyFinish.Metal).Rod(C(0.125f), C(0.24f), 0.0115f, 0.0105f, iron, 0.002f);
            for (int i = 0; i < 4; i++)
                m.With(i % 2 == 0 ? ToyFinish.Gloss : ToyFinish.Satin).Torus(C(0.1475f + i * 0.0205f), Vector3.forward, 0.0172f - i * 0.0013f, 0.0066f - i * 0.0005f, i % 2 == 0 ? orange : blue, 0.0066f, glow: i % 2 == 1);
            m.With(ToyFinish.Metal).Turned(C(0.222f), Vector3.forward, steel, 0.0015f, P(0.0105f, 0f), P(0.0175f, 0.003f), P(0.0175f, 0.013f), P(0.012f, 0.0165f), P(0.0085f, 0.013f));
            m.With(ToyFinish.Gloss).Orb(C(0.252f), Vector3.one * 0.0098f, blue, 14, 24, true);
            for (int i = 0; i < 3; i++)
            {
                m.At(C(0.235f), V(0f, 0f, i * 120f)).With(ToyFinish.Gloss).Pipe(new[] { V(0f, 0.014f, -0.002f), V(0f, 0.0255f, 0.008f), V(0f, 0.025f, 0.026f), V(0f, 0.0135f, 0.041f) }, t => Mathf.Lerp(0.0044f, 0.0022f, t), t => t > 0.86f ? orange : shell);
                m.At(Vector3.zero);
            }
            // Trigger inside its guard
            m.With(ToyFinish.Gloss).Pipe(new[] { V(0f, 0.022f, 0.036f), V(0f, 0.012f, 0.034f), V(0f, 0.002f, 0.039f) }, t => Mathf.Lerp(0.0042f, 0.0032f, t), _ => orange);
            return m.With(ToyFinish.Satin).Pipe(dark, 0.0031f, V(0f, 0.024f, 0.064f), V(0f, 0.008f, 0.066f), V(0f, -0.006f, 0.056f), V(0f, -0.0095f, 0.034f), V(0f, -0.008f, 0.01f));
        }

        private static float Hash(int x, int y, int z)
        {
            unchecked
            {
                int n = x * 374761393 + y * 668265263 + z * 1274126177;
                n = (n ^ n >> 13) * 1274126177;
                return ((n ^ n >> 16) & 0xFFFF) / 65535f;
            }
        }

        public static float Noise(Vector3 p)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            float S(float t) => t * t * (3f - 2f * t);
            float a = S(p.x - x), b = S(p.y - y), c = S(p.z - z);
            float L(int i, int j) => Mathf.Lerp(Hash(x, y + i, z + j), Hash(x + 1, y + i, z + j), a);
            return Mathf.Lerp(Mathf.Lerp(L(0, 0), L(1, 0), b), Mathf.Lerp(L(0, 1), L(1, 1), b), c);
        }

        public static float Clouds(Vector3 p, int layers = 4)
        {
            float sum = 0f, size = 0.5f, all = 0f;
            for (int i = 0; i < layers; i++, p = p * 2.03f + Vector3.one * 7.3f, size *= 0.5f)
            {
                sum += Noise(p) * size;
                all += size;
            }
            return sum / all;
        }

        public static ToyMesh TennisBall(float radius)
        {
            Color32 felt = Rgb(208, 234, 58), light = Rgb(230, 246, 112), seam = Rgb(248, 250, 242);
            Vector3[] line = new Vector3[40];
            for (int i = 0; i < 40; i++)
            {
                float a = i / 40f * Mathf.PI * 2f;
                line[i] = V(0.74f * Mathf.Cos(a) + 0.26f * Mathf.Cos(3f * a), 0.74f * Mathf.Sin(a) - 0.26f * Mathf.Sin(3f * a), 0.877f * Mathf.Sin(2f * a)).normalized * (radius * 0.974f);
            }
            // The fuzz stands up a little, and a seam lies in a groove of it
            ToyMesh m = new ToyMesh().With(ToyFinish.Matte, radius * 0.024f).Ramp(felt, light);
            Vector3 Way(int column, int row)
            {
                float v = Mathf.PI * row / 40f, u = Mathf.PI * 2f * (column % 72) / 72f;
                return V(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
            }
            float Groove(Vector3 way)
            {
                float near = 1f;
                foreach (Vector3 point in line)
                    near = Mathf.Min(near, (point / (radius * 0.974f) - way).magnitude);
                return Mathf.Clamp01(1f - near / 0.17f);
            }
            m.Sheet(72, 40, (column, row) =>
            {
                Vector3 way = Way(column, row);
                return (way * (radius * (0.994f + 0.006f * Noise(way * 9f) - 0.02f * Groove(way))), (way + (V(Noise(way * 21f), Noise(way * 21f + Vector3.one * 5f), Noise(way * 21f + Vector3.one * 9f)) - Vector3.one * 0.5f) * 0.55f).normalized);
            }, (column, row) => Part(Noise(Way(column, row) * 19f)));
            return m.With(ToyFinish.Satin, 0f).Pipe(line, _ => radius * 0.045f, _ => seam, 10, true, detail: 4);
        }

        public static ToyMesh Plane()
        {
            Color32 stripe = Rgb(36, 74, 152), glass = Rgb(112, 186, 222), cream = Rgb(246, 244, 236);
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0016f);
            // Nose to tail: place, half width, half height and how high the middle is
            Vector3[] shape = { V(0.3f, 0.036f, 0.035f), V(0.285f, 0.047f, 0.046f), V(0.24f, 0.0555f, 0.055f), V(0.16f, 0.059f, 0.06f), V(0.06f, 0.0595f, 0.063f), V(-0.04f, 0.0565f, 0.06f), V(-0.14f, 0.042f, 0.046f), V(-0.25f, 0.026f, 0.031f), V(-0.34f, 0.0145f, 0.021f), V(-0.385f, 0.004f, 0.01f) };
            const int around = 40, rows = 72;
            float Middle(float z) => z > -0.02f ? 0.003f : 0.003f + (-0.02f - z) * 0.085f;
            m.Skin(around, rows, (column, row) =>
            {
                Vector3 at = ToyMesh.Curve(shape, row / (float)rows);
                float angle = column % around * Mathf.PI * 2f / around, x = Mathf.Cos(angle), y = Mathf.Sin(angle), square = 0.78f;
                return V(Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), square) * at.y, Middle(at.x) + Mathf.Sign(y) * Mathf.Pow(Mathf.Abs(y), square) * at.z, at.x);
            }, (column, row) =>
            {
                float z = ToyMesh.Curve(shape, row / (float)rows).x, up = Mathf.Sin(column % around * Mathf.PI * 2f / around);
                return z > 0.155f ? red : up > -0.16f && up < 0.2f ? z > 0.13f ? cream : red : up > 0.2f && up < 0.36f ? stripe : cream;
            });
            // Cowling, exhausts and a turned spinner behind the propeller
            m.With(ToyFinish.Metal).Turned(V(0f, 0.003f, 0.292f), Vector3.forward, iron, 0.002f, P(0.04f, 0f), P(0.038f, 0.012f), P(0.031f, 0.0135f), P(0.027f, 0.006f), P(0f, 0.004f));
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < 3; i++)
                    m.Pipe(iron, 0.0052f, V(side * 0.049f, -0.016f, 0.262f - i * 0.026f), V(side * 0.061f, -0.02f, 0.256f - i * 0.026f), V(side * 0.066f, -0.026f, 0.243f - i * 0.026f));
            // Cabin with window frames
            Vector3[] cabin = { V(0.145f, 0.026f, 0.046f), V(0.12f, 0.036f, 0.066f), V(0.085f, 0.0425f, 0.096f), V(0.04f, 0.044f, 0.105f), V(-0.01f, 0.043f, 0.102f), V(-0.05f, 0.036f, 0.082f), V(-0.095f, 0.022f, 0.056f) };
            m.Skin(32, 48, (column, row) =>
            {
                Vector3 at = ToyMesh.Curve(cabin, row / 48f);
                float angle = column % 32 * Mathf.PI * 2f / 32f, x = Mathf.Cos(angle), y = Mathf.Sin(angle);
                return V(Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 0.62f) * at.y, 0.035f + Mathf.Max(0f, Mathf.Pow(Mathf.Abs(y), 0.62f) * Mathf.Sign(y)) * (at.z - 0.035f), at.x);
            }, (column, row) =>
            {
                float z = ToyMesh.Curve(cabin, row / 48f).x;
                int side = column % 32;
                bool frame = z < -0.035f || Mathf.Abs(z - 0.082f) < 0.005f || Mathf.Abs(z - 0.022f) < 0.005f || side == 0 || side == 16 || z > 0.132f;
                return frame ? cream : glass;
            });

            // Wings with a real profile, round tips and a stripe
            const int chord = 36, spans = 26;
            Vector3 Foil(float t, float long_, float thick)
            {
                float along = t <= 0.5f ? 1f - t * 2f : t * 2f - 1f, x = along * along;
                float high = 2.9f * thick * (0.2969f * Mathf.Sqrt(x) - 0.126f * x - 0.3516f * x * x + 0.2843f * x * x * x - 0.1036f * x * x * x * x);
                return V(0f, (t <= 0.5f ? high * 1.25f : -high * 0.55f) * long_, (0.5f - x) * long_);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                m.With(ToyFinish.Gloss).Skin(chord, spans, (column, row) =>
                {
                    float out_ = Mathf.Sin(row * Mathf.PI * 0.5f / spans), tip = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.InverseLerp(0.86f, 1f, out_), 2f))), x = out_ < 0.86f ? out_ * 0.405f / 0.86f : Mathf.Lerp(0.405f, 0.445f, Mathf.Sin(Mathf.InverseLerp(0.86f, 1f, out_) * Mathf.PI * 0.5f));
                    return V(side * x, 0.106f + x * 0.05f, 0.055f) + Foil(column / (float)chord % 1f, Mathf.Lerp(0.152f, 0.126f, out_) * Mathf.Max(tip, 0.02f), 0.13f);
                }, (column, row) => row > 12 ? red : row > 10 ? stripe : cream);
                m.Skin(28, 12, (column, row) =>
                {
                    float out_ = Mathf.Sin(row * Mathf.PI / 24f), tip = Mathf.Sqrt(Mathf.Max(0.0004f, 1f - Mathf.Pow(Mathf.InverseLerp(0.7f, 1f, out_), 2f)));
                    return V(side * out_ * 0.158f, 0.037f, Mathf.Lerp(-0.313f, -0.326f, out_)) + Foil(column / 28f % 1f, Mathf.Lerp(0.108f, 0.078f, out_) * tip, 0.08f);
                }, (column, row) => red);
                m.With(ToyFinish.Metal).Rod(V(side * 0.05f, -0.018f, 0.06f), V(side * 0.2f, 0.113f, 0.06f), 0.0042f, 0.0042f, steel, 0.001f, 14).Rod(V(side * 0.05f, -0.018f, 0.02f), V(side * 0.2f, 0.113f, 0.03f), 0.0036f, 0.0036f, steel, 0.001f, 14);
                Vector3 hub = V(side * 0.096f, -0.105f, 0.11f);
                m.Pipe(steel, 0.0052f, V(side * 0.034f, -0.045f, 0.1f), V(side * 0.07f, -0.082f, 0.106f), hub);
                m.With(ToyFinish.Matte).Torus(hub, Vector3.right, 0.023f, 0.0105f, rubber, 0.0125f);
                m.With(ToyFinish.Metal).Turned(hub - Vector3.right * 0.0095f, Vector3.right, steel, 0.002f, P(0f, 0f), P(0.0165f, 0.0025f), P(0.0165f, 0.0165f), P(0.006f, 0.019f), P(0f, 0.021f));
                // Wheel cover
                m.With(ToyFinish.Gloss).Orb(hub + V(0f, 0.017f, -0.006f), V(0.0165f, 0.019f, 0.043f), red, 18, 28);
            }
            Vector2[] fin = ToyMesh.Round(6, true, P(-0.235f, 0.034f), P(-0.285f, 0.066f), P(-0.322f, 0.13f), P(-0.35f, 0.158f), P(-0.384f, 0.15f), P(-0.394f, 0.09f), P(-0.384f, 0.03f), P(-0.3f, 0.026f));
            m.At(Vector3.zero, V(0f, -90f, 0f)).Board(fin, 0.009f, 0.0042f, red).At(Vector3.zero);
            m.With(ToyFinish.Metal).Pipe(steel, 0.003f, V(0f, 0.016f, -0.335f), V(0f, -0.012f, -0.352f), V(0f, -0.032f, -0.362f));
            m.With(ToyFinish.Matte).Torus(V(0f, -0.034f, -0.364f), Vector3.right, 0.0085f, 0.005f, rubber, 0.006f, 28, 12);
            return m.With(ToyFinish.Metal).Pipe(steel, 0.0011f, V(0f, 0.11f, -0.03f), V(0f, 0.15f, -0.055f), V(0f, 0.162f, -0.064f));
        }

        public static ToyMesh Propeller()
        {
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0013f).Turned(V(0f, 0f, -0.012f), Vector3.forward, red, 0.001f, ToyMesh.Round(5, false, P(0.0235f, 0f), P(0.0235f, 0.012f), P(0.0185f, 0.027f), P(0.0095f, 0.039f), P(0f, 0.043f)));
            foreach (float side in new[] { -1f, 1f })
                m.With(ToyFinish.Satin).Skin(20, 24, (column, row) =>
                {
                    float out_ = Mathf.Sin(row * Mathf.PI / 48f), angle = column % 20 * Mathf.PI * 2f / 20f, wide = Mathf.Lerp(0.0075f, 0.0155f, Mathf.Sin(Mathf.Clamp01(out_ * 1.25f) * Mathf.PI * 0.62f)) * Mathf.Sqrt(Mathf.Max(0.0005f, 1f - Mathf.Pow(Mathf.InverseLerp(0.78f, 1f, out_), 2f)));
                    return Quaternion.Euler(0f, side * Mathf.Lerp(42f, 14f, out_), 0f) * V(Mathf.Cos(angle) * wide, 0f, Mathf.Sin(angle) * 0.0026f) + V(0f, side * (0.014f + out_ * 0.114f), 0f);
                }, (column, row) => row > 16 ? yellow : dark);
            return m;
        }

        public static ToyMesh CannonCart()
        {
            Color32 wood = Rgb(150, 94, 52), deep = Rgb(112, 68, 38);
            ToyMesh m = new ToyMesh().With(ToyFinish.Satin, 0.006f);
            Vector2[] cheek = ToyMesh.Round(6, true, P(0.26f, 0.2f), P(0.24f, 0.6f), P(0.14f, 0.7f), P(-0.04f, 0.69f), P(-0.17f, 0.6f), P(-0.28f, 0.47f), P(-0.5f, 0.34f), P(-0.84f, 0.22f), P(-0.97f, 0.16f), P(-0.97f, 0.06f), P(-0.84f, 0.05f), P(-0.4f, 0.1f), P(0f, 0.15f));
            foreach (float side in new[] { -1f, 1f })
            {
                m.At(V(side * 0.44f, 0f, 0f), V(0f, -90f, 0f)).With(ToyFinish.Satin).Board(cheek, 0.09f, 0.02f, wood).At(Vector3.zero);
                foreach (Vector2 bolt in new[] { P(0.12f, 0.62f), P(-0.1f, 0.58f), P(-0.45f, 0.26f), P(-0.8f, 0.14f) })
                    Screw(m, V(side * 0.487f, bolt.y, bolt.x), Vector3.right * side, 0.026f, brass);
                Vector3 hub = V(side * 0.56f, 0.4f, 0.1f);
                m.With(ToyFinish.Gloss).Torus(hub, Vector3.right, 0.345f, 0.036f, red, 0.05f, 64, 18);
                m.With(ToyFinish.Metal).Turned(hub - Vector3.right * 0.044f, Vector3.right, iron, 0.006f, P(0.378f, 0f), P(0.4f, 0.004f), P(0.4f, 0.084f), P(0.378f, 0.088f));
                for (int i = 0; i < 10; i++)
                {
                    Vector3 way = Quaternion.Euler(36f * i, 0f, 0f) * Vector3.up;
                    m.With(ToyFinish.Gloss).Turned(hub + way * 0.06f, way, yellow, 0f, ToyMesh.Round(4, false, P(0.021f, 0f), P(0.029f, 0.05f), P(0.0195f, 0.13f), P(0.0165f, 0.2f), P(0.025f, 0.262f)));
                }
                m.With(ToyFinish.Gloss).Turned(hub - Vector3.right * (side * 0.065f), Vector3.right * side, red, 0.008f, P(0f, 0f), P(0.09f, 0f), P(0.09f, 0.1f), P(0.066f, 0.125f), P(0.066f, 0.14f), P(0f, 0.15f));
                m.With(ToyFinish.Metal).Turned(hub + Vector3.right * (side * 0.07f), Vector3.right * side, brass, 0.004f, P(0.044f, 0f), P(0.04f, 0.026f), P(0.016f, 0.042f), P(0f, 0.045f));
            }
            m.With(ToyFinish.Satin).Block(V(0f, 0.13f, -0.84f), V(0.88f, 0.11f, 0.12f), 0.025f, deep).Block(V(0f, 0.27f, 0.12f), V(0.86f, 0.09f, 0.16f), 0.025f, deep);
            return m.With(ToyFinish.Metal).Rod(V(-0.56f, 0.4f, 0.1f), V(0.56f, 0.4f, 0.1f), 0.036f, 0.036f, iron, 0.004f).Rod(V(-0.45f, BuildModels.PivotHeight, 0f), V(0.45f, BuildModels.PivotHeight, 0f), 0.05f, 0.05f, iron, 0.006f);
        }

        public static ToyMesh CannonBarrel()
        {
            Color32 blue = Rgb(44, 92, 200), inside = Rgb(28, 24, 30), rope = Rgb(226, 200, 150);
            const float end = BuildModels.BarrelLength;
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.006f);
            Vector2[] tube = ToyMesh.Round(6, false, P(0.392f, -0.38f), P(0.398f, -0.1f), P(0.383f, 0.3f), P(0.366f, 0.8f), P(0.362f, end - 0.1f));
            m.Turned(Vector3.zero, Vector3.forward, _ => red, 0f, tube, 64).With(ToyFinish.Gloss, 0f);
            Vector2[] middle = new Vector2[56];
            for (int i = 0; i < 56; i++)
                middle[i] = P(Mathf.Lerp(0.3845f, 0.3685f, i / 55f), Mathf.Lerp(0.36f, 0.87f, i / 55f));
            m.Turned(Vector3.zero, Vector3.forward, (angle, high) => InStar((Mathf.Repeat(angle + Mathf.PI / 6f, Mathf.PI / 3f) - Mathf.PI / 6f) * 0.375f, high - 0.61f, 0.15f) ? white : red, 0f, middle, 240).With(ToyFinish.Gloss, 0.006f);
            m.Turned(Vector3.zero, Vector3.forward, _ => blue, 0f, ToyMesh.Round(7, false, P(0f, -0.575f), P(0.1f, -0.572f), P(0.24f, -0.535f), P(0.35f, -0.46f), P(0.395f, -0.37f)), 72);
            m.With(ToyFinish.Metal);
            foreach (float band in new[] { -0.36f, 0.3f, 0.86f })
                m.Turned(V(0f, 0f, band), Vector3.forward, _ => brass, 0.012f, new[] { P(0.37f, -0.005f), P(0.418f, 0f), P(0.428f, 0.035f), P(0.418f, 0.07f), P(0.36f, 0.075f) }, 72);
            // A wide round lip, then down the inside
            m.Turned(Vector3.zero, Vector3.forward, _ => brass, 0f, ToyMesh.Round(6, false, P(0.36f, end - 0.13f), P(0.405f, end - 0.105f), P(0.44f, end - 0.045f), P(0.428f, end + 0.01f), P(0.375f, end + 0.03f), P(0.325f, end + 0.005f), P(0.31f, end - 0.05f)), 72);
            m.With(ToyFinish.Matte, 0f).Turned(Vector3.zero, Vector3.forward, _ => inside, 0f, new[] { P(0.311f, end - 0.045f), P(0.315f, 0.8f), P(0.32f, 0.2f), P(0.322f, -0.36f), P(0f, -0.38f) }, 48);
            m.With(ToyFinish.Gloss, 0.004f);
            foreach (float side in new[] { -1f, 1f })
                m.With(ToyFinish.Metal, 0.005f).Pipe(iron, 0.019f, V(side * 0.15f, 0f, -0.5f), V(side * 0.155f, 0f, -0.57f), V(side * 0.15f, 0f, -0.62f));
            m.With(ToyFinish.Gloss).Turned(V(-0.22f, 0f, -0.62f), Vector3.right, _ => yellow, 0.008f, new[] { P(0f, 0f), P(0.033f, 0.003f), P(0.027f, 0.05f), P(0.03f, 0.12f), P(0.033f, 0.22f), P(0.03f, 0.32f), P(0.027f, 0.39f), P(0.033f, 0.437f), P(0f, 0.44f) });
            m.With(ToyFinish.Metal).Turned(V(0f, 0.375f, -0.28f), Vector3.up, brass, 0.004f, P(0.045f, 0f), P(0.04f, 0.018f), P(0.022f, 0.024f), P(0.0175f, 0.01f));
            m.With(ToyFinish.Matte, 0.003f).Pipe(new[] { V(0f, 0.36f, -0.28f), V(0.004f, 0.4f, -0.277f), BuildModels.FuseSpot }, t => 0.0125f - t * 0.003f, t => (int)(t * 11f) % 2 == 0 ? rope : Mix(rope, dark, 0.3f));
            return m.With(ToyFinish.Metal, 0.004f).Rod(V(0.36f, 0.05f, -0.3f), BuildModels.PegSpot + Vector3.right * 0.02f, 0.02f, 0.02f, iron, 0.004f).Turned(BuildModels.PegSpot + Vector3.right * 0.01f, Vector3.right, brass, 0.004f, P(0f, 0f), P(0.034f, 0.002f), P(0.034f, 0.016f), P(0f, 0.022f));
        }

        public static ToyMesh Target()
        {
            const int rings = 5;
            float R(float part) => BuildModels.TargetRadius * part / rings;
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.008f).Torus(V(0f, 0.045f, 0f), Vector3.up, R(5f) - 0.045f, 0.055f, red, 0.045f, 96, 18);
            m.With(ToyFinish.Satin, 0f);
            for (int ring = 0; ring < rings; ring++)
                m.Turned(Vector3.zero, Vector3.up, _ => ring == 0 ? yellow : ring % 2 == 0 ? red : white, 0.006f, new[] { P(Mathf.Min(R(ring + 1), R(5f) - 0.06f), 0.05f), P(Mathf.Min(R(ring + 1), R(5f) - 0.06f) - 0.004f, 0.062f), P(R(ring) + 0.004f, 0.062f), P(R(ring), 0.05f) }, 96);
            return m;
        }

        public static ToyMesh NailGun()
        {
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0013f);
            // Motor housing, the grip and its rubber back, a battery and a magazine that leans
            Vector2[] housing = ToyMesh.Round(6, true, P(0.145f, 0.056f), P(0.15f, 0.012f), P(0.11f, -0.004f), P(0.06f, -0.006f), P(0.02f, -0.006f), P(-0.03f, -0.004f), P(-0.052f, 0.012f), P(-0.056f, 0.046f), P(-0.038f, 0.066f), P(0.03f, 0.071f), P(0.11f, 0.069f));
            m.At(Vector3.zero, V(0f, -90f, 0f)).Board(housing, 0.06f, 0.019f, yellow);
            Vector2[] grip = ToyMesh.Round(6, true, P(0.026f, 0.012f), P(0.022f, -0.022f), P(0.018f, -0.05f), P(0.026f, -0.084f), P(-0.034f, -0.084f), P(-0.034f, -0.05f), P(-0.037f, -0.02f), P(-0.04f, 0.014f));
            m.With(ToyFinish.Satin).Board(grip, 0.04f, 0.015f, rubber).At(Vector3.zero);
            m.With(ToyFinish.Satin).Block(V(0f, -0.1f, 0.0f), V(0.062f, 0.04f, 0.092f), 0.011f, dark).With(ToyFinish.Gloss).Block(V(0f, -0.083f, 0f), V(0.064f, 0.008f, 0.094f), 0.0038f, yellow);
            for (int i = 0; i < 3; i++)
                m.Block(V(0.0305f, -0.103f, -0.02f + i * 0.014f), V(0.004f, 0.006f, 0.008f), 0.0018f, Rgb(96, 232, 120), glow: true);
            m.With(ToyFinish.Metal).At(V(0f, -0.04f, 0.085f), V(-9f, 0f, 0f)).Block(Vector3.zero, V(0.022f, 0.13f, 0.03f), 0.006f, steel).With(ToyFinish.Satin).Block(V(0f, -0.061f, 0f), V(0.03f, 0.02f, 0.038f), 0.006f, dark);
            for (int i = 0; i < 6; i++)
                m.With(ToyFinish.Metal).Block(V(0.0108f, 0.032f - i * 0.0145f, 0f), V(0.003f, 0.0055f, 0.018f), 0.0014f, brass);
            m.At(Vector3.zero).With(ToyFinish.Metal).Turned(V(0f, 0.03f, 0.135f), Vector3.forward, iron, 0.0025f, P(0.026f, 0f), P(0.026f, 0.012f), P(0.018f, 0.022f), P(0.0165f, 0.055f), P(0.0125f, 0.06f), P(0.0125f, 0.084f), P(0.0075f, 0.085f), P(0.007f, 0.07f), P(0f, 0.07f));
            m.With(ToyFinish.Gloss).Torus(V(0f, 0.03f, 0.196f), Vector3.forward, 0.0125f, 0.0036f, red, 0.0045f);
            // Cap of the piston, the top rail and vents
            m.With(ToyFinish.Satin).Turned(V(0f, 0.033f, -0.05f), Vector3.back, dark, 0.004f, P(0.028f, 0f), P(0.027f, 0.012f), P(0.018f, 0.018f), P(0f, 0.019f));
            m.Block(V(0f, 0.072f, 0.035f), V(0.026f, 0.012f, 0.12f), 0.005f, rubber, 0.85f);
            foreach (float side in new[] { -1f, 1f })
            {
                for (int i = 0; i < 4; i++)
                    m.With(ToyFinish.Satin).Block(V(side * 0.0295f, 0.032f, -0.022f + i * 0.0115f), V(0.0035f, 0.028f, 0.0052f), 0.0015f, dark);
                Screw(m, V(side * 0.0298f, 0.05f, 0.1f), Vector3.right * side, 0.0052f, steel);
                Screw(m, V(side * 0.0298f, 0.014f, 0.1f), Vector3.right * side, 0.0052f, steel);
            }
            return m.With(ToyFinish.Gloss).Pipe(new[] { V(0f, -0.004f, 0.034f), V(0f, -0.018f, 0.0305f), V(0f, -0.032f, 0.036f) }, t => Mathf.Lerp(0.0062f, 0.0044f, t), _ => red);
        }

        public static ToyMesh Nail()
        {
            ToyMesh m = new ToyMesh().With(ToyFinish.Metal, 0.0016f).Turned(Vector3.zero, Vector3.forward, _ => steel, 0f, new[] { P(0.015f, -0.05f), P(0.015f, 0.126f) }, 20);
            return m.Turned(Vector3.zero, Vector3.forward, _ => steel, 0.004f, new[] { P(0.015f, 0.126f), P(0.044f, 0.129f), P(0.044f, 0.14f), P(0.034f, 0.1445f), P(0f, 0.1465f) }, 28);
        }

        /// <summary>A steel rope, with a knob at both ends.</summary>
        public static ToyMesh Cable(Vector3[] points, float size)
        {
            ToyMesh m = new ToyMesh().Plain().With(ToyFinish.Metal, 0.004f * size);
            m.Pipe(points, _ => 0.016f * size, t => (int)(t * (points.Length - 1) * 4f) % 2 == 0 ? iron : Mix(iron, dark, 0.35f), 12, detail: 4);
            for (int i = 0; i < 2; i++)
            {
                Vector3 end = points[i * (points.Length - 1)], way = (points[i == 0 ? 1 : points.Length - 2] - end).normalized;
                m.With(ToyFinish.Gloss).Orb(end, Vector3.one * (0.085f * size), yellow, 18, 30).With(ToyFinish.Metal).Turned(end + way * (0.066f * size), way, steel, 0.006f * size, P(0.05f * size, 0f), P(0.05f * size, 0.02f * size), P(0.03f * size, 0.05f * size), P(0.016f * size, 0.055f * size));
            }
            return m;
        }

        public static ToyMesh Sprayer()
        {
            Color32 shell = Rgb(232, 236, 242);
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0012f);
            m.Turned(Vector3.zero, Vector3.forward, _ => shell, 0f, ToyMesh.Round(6, false, P(0f, -0.064f), P(0.014f, -0.061f), P(0.022f, -0.048f), P(0.0235f, -0.01f), P(0.0255f, 0.04f), P(0.0245f, 0.085f), P(0.0195f, 0.105f)));
            m.With(ToyFinish.Satin).Turned(Vector3.zero, Vector3.forward, dark, 0.002f, P(0.0205f, 0.098f), P(0.0235f, 0.102f), P(0.0215f, 0.122f), P(0.0135f, 0.146f), P(0.0125f, 0.15f));
            m.With(ToyFinish.Metal).Turned(Vector3.zero, Vector3.forward, steel, 0.0018f, P(0.0125f, 0.146f), P(0.0195f, 0.151f), P(0.0215f, 0.166f), P(0.0175f, 0.172f), P(0.0115f, 0.162f), P(0f, 0.158f));
            for (int i = 0; i < 4; i++)
                m.With(ToyFinish.Satin).Torus(V(0f, 0f, -0.042f + i * 0.0125f), Vector3.forward, 0.0222f + i * 0.0003f, 0.0028f, rubber, 0.0038f);
            // Collar and cradle under the tank, a hose to the nozzle and a button
            m.With(ToyFinish.Metal).Turned(V(0f, 0.018f, 0.03f), Vector3.up, steel, 0.0018f, P(0.0195f, 0f), P(0.0195f, 0.008f), P(0.0155f, 0.0105f), P(0.0155f, 0.015f), P(0.0215f, 0.0185f), P(0.0215f, 0.022f), P(0.012f, 0.0225f));
            m.With(ToyFinish.Satin).Pipe(dark, 0.0042f, V(0f, 0.029f, 0.05f), V(0f, 0.04f, 0.072f), V(0f, 0.037f, 0.1f), V(0f, 0.021f, 0.124f));
            return m.With(ToyFinish.Gloss).Block(V(0f, 0.0235f, -0.018f), V(0.012f, 0.008f, 0.024f), 0.0036f, Rgb(255, 120, 50));
        }

        /// <summary>White, so it can be tinted in the color of the gel.</summary>
        public static ToyMesh Tank()
        {
            Color32 clear = Rgb(255, 255, 255);
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0012f).Orb(Vector3.zero, V(0.037f, 0.038f, 0.037f), clear, 26, 44);
            return m.Torus(Vector3.zero, Vector3.up, 0.0368f, 0.0022f, Rgb(205, 210, 220), 0.0045f).Turned(V(0f, 0.034f, 0f), Vector3.up, Rgb(170, 176, 188), 0.0015f, P(0.0135f, 0f), P(0.0135f, 0.007f), P(0.007f, 0.0095f), P(0f, 0.0095f));
        }

        public static ToyMesh Wand(float length)
        {
            Color32 wood = Rgb(120, 72, 40), deep = Rgb(66, 38, 24), tip = Rgb(190, 235, 255);
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0008f).Ramp(wood, deep);
            Color32 Grain(float angle, float z) => Part(Clouds(V(Mathf.Cos(angle) * 3.4f + 9f, Mathf.Sin(angle) * 3.4f + 9f, z * 16f), 3) * 2.2f - 0.6f);
            m.Turned(Vector3.zero, Vector3.forward, Grain, 0f, ToyMesh.Round(6, false, P(0f, -0.072f), P(0.008f, -0.07f), P(0.0128f, -0.0615f), P(0.0108f, -0.053f), P(0.0074f, -0.0485f), P(0.0098f, -0.043f), P(0.0118f, -0.022f), P(0.0112f, 0.008f), P(0.0092f, 0.034f), P(0.0078f, 0.042f), P(0.0122f, 0.047f), P(0.0134f, 0.0515f), P(0.0122f, 0.056f), P(0.0076f, 0.061f), P(0.0092f, 0.066f), P(0.0076f, 0.071f), P(0.0079f, 0.1f), P(0.0066f, 0.17f), P(0.0046f, length - 0.01f), P(0.0036f, length), P(0f, length + 0.0025f)));
            // A vine winds around the handle and a silver band holds it
            Vector3[] vine = new Vector3[22];
            for (int i = 0; i < vine.Length; i++)
            {
                float along = i / 21f, angle = along * Mathf.PI * 7f, radius = Mathf.Lerp(0.0118f, 0.0086f, Mathf.Abs(along * 2f - 0.8f));
                vine[i] = V(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, Mathf.Lerp(-0.045f, 0.038f, along));
            }
            m.With(ToyFinish.Satin).Pipe(vine, t => 0.0017f * Mathf.Clamp01(Mathf.Min(t, 1f - t) * 9f + 0.35f), _ => deep, 10, detail: 6);
            m.With(ToyFinish.Metal).Torus(V(0f, 0f, 0.0515f), Vector3.forward, 0.0132f, 0.0013f, steel).Torus(V(0f, 0f, 0.066f), Vector3.forward, 0.0092f, 0.0011f, steel).Torus(V(0f, 0f, -0.0485f), Vector3.forward, 0.0078f, 0.0014f, steel);
            return m.With(ToyFinish.Gloss, 0f).Orb(V(0f, 0f, length + 0.001f), Vector3.one * 0.0048f, tip, 12, 20, true);
        }

        public static ToyMesh Spyglass()
        {
            Color32 leather = Rgb(108, 58, 34), stitch = Rgb(214, 174, 116), deep = Rgb(70, 36, 24), glass = Rgb(40, 66, 96);
            ToyMesh m = new ToyMesh().With(ToyFinish.Metal, 0.0009f);
            // Open at the eye, where the lens is
            m.Turned(Vector3.zero, Vector3.forward, brass, 0.0014f, P(0.0215f, 0.0012f), P(0.0262f, 0.0006f), P(0.0272f, 0.005f), P(0.0255f, 0.0125f), P(0.0198f, 0.02f), P(0.0174f, 0.026f), P(0.0174f, 0.113f), P(0.0208f, 0.1135f), P(0.0232f, 0.117f), P(0.0232f, 0.1235f), P(0.0212f, 0.127f));
            foreach (float z in new[] { 0.032f, 0.072f, 0.106f })
                m.Torus(V(0f, 0f, z), Vector3.forward, 0.0174f, 0.0013f, brass);
            m.With(ToyFinish.Satin).Turned(Vector3.zero, Vector3.forward, leather, 0.0015f, P(0.0195f, 0.125f), P(0.0216f, 0.127f), P(0.0219f, 0.175f), P(0.0216f, 0.223f), P(0.0195f, 0.225f));
            m.Turned(Vector3.zero, Vector3.forward, leather, 0.0015f, P(0.0235f, 0.275f), P(0.0262f, 0.277f), P(0.0266f, 0.312f), P(0.0262f, 0.348f), P(0.0235f, 0.35f));
            m.With(ToyFinish.Matte, 0f);
            for (int i = 0; i < 40; i++)
            {
                float angle = i * Mathf.PI / 20f;
                Vector3 way = V(Mathf.Cos(angle), Mathf.Sin(angle), 0f), across = V(-way.y, way.x, 0f) * 0.0011f;
                foreach ((float z, float radius) in new[] { (0.1315f, 0.0218f), (0.2185f, 0.0218f), (0.2815f, 0.0264f), (0.3435f, 0.0264f) })
                    m.Pipe(new[] { way * radius + across + Vector3.forward * z, way * (radius + 0.0002f) - across + Vector3.forward * z }, _ => 0.0004f, _ => stitch, 5, detail: 1);
            }
            m.With(ToyFinish.Metal, 0.0009f).Turned(Vector3.zero, Vector3.forward, brass, 0.0014f, P(0.0255f, 0.348f), P(0.0288f, 0.35f), P(0.0288f, 0.354f), P(0.0272f, 0.357f), P(0.0288f, 0.364f), P(0.0318f, 0.373f), P(0.0325f, 0.3785f), P(0.0305f, 0.38f), P(0.0285f, 0.374f), P(0.0278f, 0.366f));
            m.With(ToyFinish.Gloss, 0f).Orb(V(0f, 0f, 0.366f), V(0.0282f, 0.0282f, 0.0055f), glass, 12, 40);
            // A strap ring with a bit of leather on it
            m.With(ToyFinish.Metal, 0.0007f).Torus(V(0f, -0.0262f, 0.12f), Vector3.right, 0.0044f, 0.001f, steel, 0.001f, 28, 10);
            return m.With(ToyFinish.Satin).Pipe(new[] { V(0f, -0.0295f, 0.12f), V(0.0015f, -0.038f, 0.121f), V(-0.001f, -0.05f, 0.1185f), V(0.002f, -0.06f, 0.12f) }, t => Mathf.Lerp(0.0014f, 0.002f, t), _ => deep, 10);
        }

        public static ToyMesh SpyglassRing()
        {
            ToyMesh m = new ToyMesh().With(ToyFinish.Metal, 0.0009f).Turned(Vector3.zero, Vector3.forward, brass, 0.0014f, P(0.0235f, 0.225f), P(0.0274f, 0.2255f), P(0.0284f, 0.2285f), P(0.0274f, 0.232f), P(0.0262f, 0.233f), P(0.0262f, 0.267f), P(0.0274f, 0.268f), P(0.0284f, 0.2715f), P(0.0274f, 0.2745f), P(0.0235f, 0.275f));
            for (int i = 0; i < 24; i++)
                m.At(Vector3.zero, V(0f, 0f, i * 15f)).Block(V(0.0268f, 0f, 0.25f), V(0.0028f, 0.0036f, 0.031f), 0.0013f, brass, steps: 2);
            return m.At(Vector3.zero);
        }

        /// <summary>The housing behind the glass, with the glass in the middle of the front.</summary>
        public static ToyMesh CarMirror(float wide, float tall)
        {
            Vector2[] Shape(float more)
            {
                float x = wide * 0.5f + more, y = tall * 0.5f + more, corner = tall * 0.33f + more;
                Vector2[] points = new Vector2[40];
                for (int i = 0; i < 40; i++)
                {
                    float angle = (i % 10 / 9f + i / 10) * Mathf.PI * 0.5f;
                    points[i] = P((i / 10 == 0 || i / 10 == 3 ? 1f : -1f) * (x - corner) + Mathf.Cos(angle) * corner, (i / 10 < 2 ? 1f : -1f) * (y - corner) + Mathf.Sin(angle) * corner);
                }
                return points;
            }
            Vector2[][] rings = { Shape(-0.0035f), Shape(0.0015f), Shape(0.0075f), Shape(0.0095f), Shape(0.0085f), Shape(0.002f), Shape(-0.012f), Shape(-0.03f), Array.ConvertAll(Shape(-0.03f), point => point * 0.02f) };
            float[] deep = { -0.0012f, -0.005f, -0.0045f, 0.003f, 0.012f, 0.0225f, 0.03f, 0.033f, 0.0335f };
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0013f).Skin(40, 32, (column, row) =>
            {
                float at = Mathf.Min(row / 4f, 7.9999f);
                int i = (int)at;
                Vector2 point = Vector2.Lerp(rings[i][column % 40], rings[i + 1][column % 40], at - i);
                return V(point.x, point.y, Mathf.Lerp(deep[i], deep[i + 1], at - i));
            }, (column, row) => Rgb(38, 40, 48));
            // The arm that holds it, the ball it turns on and the lever for the night
            m.With(ToyFinish.Metal).Orb(V(0f, 0f, 0.0415f), Vector3.one * 0.0125f, steel, 16, 28).With(ToyFinish.Satin).Pipe(new[] { V(0f, 0.002f, 0.049f), V(0f, 0.02f, 0.058f), V(0f, 0.048f, 0.06f), V(0f, 0.078f, 0.058f) }, t => Mathf.Lerp(0.007f, 0.0085f, t), _ => dark, 20);
            m.Turned(V(0f, 0.074f, 0.058f), Vector3.up, dark, 0.003f, P(0.01f, 0f), P(0.022f, 0.004f), P(0.024f, 0.01f), P(0f, 0.011f));
            return m.With(ToyFinish.Satin).Block(V(0f, -tall * 0.5f - 0.0115f, 0.008f), V(0.022f, 0.008f, 0.012f), 0.0035f, rubber);
        }

        public static ToyMesh PotatoBomb()
        {
            Color32 shell = Rgb(52, 55, 70), cord = Rgb(224, 194, 136);
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0028f).Orb(Vector3.zero, Vector3.one * 0.13f, shell, 36, 60);
            m.Turned(Vector3.zero, Vector3.up, _ => red, 0.004f, new[] { P(0.124f, -0.021f), P(0.1335f, -0.019f), P(0.1355f, 0f), P(0.1335f, 0.019f), P(0.124f, 0.021f) }, 64);
            for (int i = 0; i < 10; i++)
                Screw(m, Quaternion.Euler(0f, i * 36f, 0f) * V(0f, 0f, 0.1352f), Quaternion.Euler(0f, i * 36f, 0f) * Vector3.forward, 0.0075f, steel);
            m.With(ToyFinish.Metal).Turned(V(0f, 0.11f, 0f), Vector3.up, steel, 0.004f, P(0.062f, 0f), P(0.061f, 0.018f), P(0.05f, 0.022f), P(0.047f, 0.046f), P(0.036f, 0.05f), P(0.02f, 0.046f), P(0f, 0.045f));
            return m.With(ToyFinish.Matte, 0.0018f).Pipe(new[] { V(0f, 0.145f, 0f), V(0.004f, 0.178f, 0f), V(0.024f, 0.205f, 0f), V(0.047f, 0.212f, 0f), V(0.063f, 0.228f, 0f) }, _ => 0.0105f, t => t > 0.93f ? Rgb(255, 150, 50) : Mathf.Repeat(t * 14f, 1f) < 0.5f ? cord : Mix(cord, dark, 0.28f), 16);
        }

        /// <summary>A speaker of a stage. +Z is its back, like the boxes around it, and the middle is at 0.</summary>
        public static ToyMesh Speaker(ToyMesh m, Vector3 at, Vector3 size, Color32 light)
        {
            Color32 box = Rgb(58, 60, 72), baffle = Rgb(38, 40, 49), cone = Rgb(96, 101, 116), grey = Rgb(168, 174, 188);
            float front = -size.z * 0.5f, big = Mathf.Min(size.x, size.y) * 0.31f, low = -size.y * 0.14f, high = size.y * 0.33f;
            m.At(at).With(ToyFinish.Satin, 0.008f).Block(Vector3.zero, size, 0.07f, box).Block(V(0f, 0f, front + 0.01f), V(size.x - 0.24f, size.y - 0.16f, 0.07f), 0.03f, baffle);
            front -= 0.025f;
            foreach (float side in new[] { -1f, 1f })
                foreach (float up in new[] { -1f, 1f })
                    m.With(ToyFinish.Metal).Block(V(side * (size.x * 0.5f - 0.055f), up * (size.y * 0.5f - 0.055f), front + 0.075f), V(0.14f, 0.14f, 0.14f), 0.035f, grey, steps: 3);
            void Driver(float x, float y, float radius)
            {
                Vector3 middle = V(x, y, front + 0.012f);
                m.With(ToyFinish.Metal, 0.006f).Turned(middle, Vector3.back, _ => grey, radius * 0.03f, new[] { P(radius * 1.16f, 0f), P(radius * 1.16f, radius * 0.17f), P(radius * 1.02f, radius * 0.22f), P(radius * 0.97f, radius * 0.16f) }, 56);
                m.With(ToyFinish.Satin, 0f).Turned(middle, Vector3.back, _ => rubber, 0f, ToyMesh.Round(5, false, P(radius * 0.99f, radius * 0.15f), P(radius * 0.9f, radius * 0.235f), P(radius * 0.81f, radius * 0.17f)), 56);
                m.Turned(middle, Vector3.back, _ => cone, 0f, ToyMesh.Round(4, false, P(radius * 0.82f, radius * 0.175f), P(radius * 0.55f, radius * 0.085f), P(radius * 0.26f, radius * 0.06f)), 56);
                m.With(ToyFinish.Gloss).Orb(middle - V(0f, 0f, radius * 0.045f), V(radius * 0.3f, radius * 0.3f, radius * 0.14f), grey, 16, 40);
                for (int i = 0; i < 8; i++)
                    Screw(m, middle + Quaternion.Euler(0f, 0f, i * 45f) * V(radius * 1.09f, 0f, -radius * 0.2f), Vector3.back, radius * 0.045f, steel);
            }
            Driver(0f, low, big);
            Driver(-size.x * 0.24f, high, big * 0.33f);
            Driver(size.x * 0.24f, high, big * 0.33f);
            m.With(ToyFinish.Gloss, 0f).Torus(V(0f, low, front - 0.008f), Vector3.back, big * 1.2f, 0.018f, light, 0.018f, 64, 10, true).Block(V(0f, high, front - 0.004f), V(size.x * 0.11f, size.y * 0.1f, 0.03f), 0.014f, light, glow: true);
            foreach (float side in new[] { -1f, 1f })
                m.With(ToyFinish.Metal, 0.006f).Pipe(new[] { V(side * size.x * 0.49f, 0.06f, -0.2f), V(side * (size.x * 0.5f + 0.055f), 0.06f, -0.17f), V(side * (size.x * 0.5f + 0.06f), 0.06f, 0f), V(side * (size.x * 0.5f + 0.055f), 0.06f, 0.17f), V(side * size.x * 0.49f, 0.06f, 0.2f) }, _ => 0.022f, _ => grey, 14);
            return m.At(Vector3.zero);
        }

        public static ToyMesh Boombox(float wide, float high, float deep)
        {
            Color32 body = Rgb(54, 58, 70), trim = Rgb(238, 92, 54), dim = Rgb(28, 30, 37);
            float front = -deep * 0.5f;
            ToyMesh m = new ToyMesh().With(ToyFinish.Satin, 0.0014f).Block(V(0f, high * 0.5f, 0f), V(wide, high, deep), 0.022f, body, steps: 6);
            m.With(ToyFinish.Gloss).Block(V(0f, high * 0.5f, 0.012f), V(wide + 0.007f, high + 0.007f, 0.014f), 0.0065f, trim);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 middle = V(side * 0.145f, 0.085f, front);
                m.With(ToyFinish.Metal).Turned(middle + Vector3.forward * 0.006f, Vector3.back, _ => steel, 0.0016f, new[] { P(0.0745f, 0f), P(0.0745f, 0.009f), P(0.069f, 0.0135f), P(0.0625f, 0.0125f), P(0.06f, 0.006f) }, 64);
                m.With(ToyFinish.Matte, 0f).Turned(middle, Vector3.back, dim, 0f, P(0.061f, 0.0015f), P(0f, 0.0015f));
                m.With(ToyFinish.Satin, 0.0014f);
                for (int i = 0; i < 6; i++)
                    Screw(m, middle + Quaternion.Euler(0f, 0f, i * 60f + 30f) * V(0.0687f, 0f, -0.0068f), Vector3.back, 0.0026f, iron);
                // Feet and the joints of the handle
                m.With(ToyFinish.Satin).Block(V(side * (wide * 0.5f - 0.06f), 0f, 0f), V(0.05f, 0.012f, deep * 0.7f), 0.005f, rubber);
                m.With(ToyFinish.Metal).Turned(V(side * (0.176f + 0.011f), high + 0.004f, 0f), Vector3.right * -side, steel, 0.0025f, P(0f, 0f), P(0.0145f, 0f), P(0.0145f, 0.022f), P(0f, 0.022f));
                m.Block(V(side * (wide * 0.5f - 0.018f), high * 0.9f, front + 0.004f), V(0.012f, 0.012f, 0.012f), 0.004f, steel);
            }
            m.With(ToyFinish.Metal).Pipe(new[] { V(-0.176f, high + 0.004f, 0f), V(-0.176f, high + 0.036f, 0f), V(-0.158f, high + 0.052f, 0f), V(-0.06f, high + 0.0545f, 0f), V(0.06f, high + 0.0545f, 0f), V(0.158f, high + 0.052f, 0f), V(0.176f, high + 0.036f, 0f), V(0.176f, high + 0.004f, 0f) }, _ => 0.0068f, _ => steel, 18);
            m.With(ToyFinish.Satin).Turned(V(-0.095f, high + 0.0545f, 0f), Vector3.right, rubber, 0.003f, P(0.0068f, 0f), P(0.0118f, 0.002f), P(0.0118f, 0.188f), P(0.0068f, 0.19f));
            for (int i = 0; i < 2; i++)
                m.With(ToyFinish.Metal).Turned(V(-0.06f + i * 0.12f, high - 0.001f, -0.02f), Vector3.up, trim, 0.0015f, P(0.0125f, 0f), P(0.0115f, 0.011f), P(0f, 0.0115f));
            Vector3 foot = V(0.19f, high + 0.002f, 0.04f), top = V(0.26f, high + 0.26f, 0.04f);
            m.Orb(foot, Vector3.one * 0.0078f, iron, 12, 20);
            for (int i = 0; i < 4; i++)
                m.Rod(Vector3.Lerp(foot, top, i * 0.25f), Vector3.Lerp(foot, top, (i + 1) * 0.25f), 0.0034f - i * 0.0006f, 0.0034f - i * 0.0006f, steel, 0.0005f, 16);
            return m.Orb(top, Vector3.one * 0.0052f, steel, 12, 18);
        }

        public static ToyMesh BoomboxCone()
        {
            Color32 cone = Rgb(74, 79, 92);
            ToyMesh m = new ToyMesh().With(ToyFinish.Satin, 0f).Turned(Vector3.zero, Vector3.back, _ => rubber, 0f, ToyMesh.Round(5, false, P(0.0605f, -0.002f), P(0.056f, 0.0035f), P(0.0505f, -0.001f)), 56);
            m.Turned(Vector3.zero, Vector3.back, _ => cone, 0f, ToyMesh.Round(4, false, P(0.051f, -0.001f), P(0.034f, -0.0055f), P(0.018f, -0.009f)), 56);
            return m.With(ToyFinish.Metal).Orb(V(0f, 0f, 0.0055f), V(0.021f, 0.021f, 0.0125f), steel, 16, 40);
        }

        /// <summary>A block of Rhythm Blades. Side is -1 or 1 for a half of it after the cut, 0 for all of it.</summary>
        public static ToyMesh RhythmBlock(float half, Color32 color, int side, bool dot = false)
        {
            Color32 frame = Rgb(30, 32, 42), pure = Rgb(255, 255, 255);
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0022f);
            float wide = side == 0 ? half * 2f : half - 0.004f, x = side * (half * 0.5f + 0.002f);
            m.Block(V(x, 0f, 0f), V(wide, half * 2f, half * 2f), 0.03f, color, steps: 6);
            m.With(ToyFinish.Satin);
            foreach (float face in new[] { -1f, 1f })
                m.Block(V(x, 0f, face * (half - 0.004f)), V(wide - 0.036f, half * 2f - 0.036f, 0.014f), 0.006f, frame);
            float front = -half - 0.004f;
            if (side != 0)
                m.With(ToyFinish.Gloss, 0f).Block(V(side * 0.0035f, 0f, 0f), V(0.007f, half * 2f - 0.02f, half * 2f - 0.02f), 0.003f, pure, glow: true);
            if (dot)
            {
                Vector2[] round = new Vector2[side == 0 ? 48 : 25];
                for (int i = 0; i < round.Length; i++)
                    round[i] = P(Mathf.Sin(i * Mathf.PI / 24f) * (side < 0 ? -1f : 1f), Mathf.Cos(i * Mathf.PI / 24f)) * 0.06f;
                return m.With(ToyFinish.Gloss, 0f).At(V(0f, 0f, front)).Board(round, 0.024f, 0.0115f, pure, true).At(Vector3.zero);
            }
            if (side != 0)
                return m;
            // The arrow points the way to cut
            m.With(ToyFinish.Gloss, 0f).At(V(0f, 0f, front)).Board(ToyMesh.Round(5, true, P(-0.072f, 0.012f), P(-0.066f, -0.002f), P(-0.05f, -0.004f), P(-0.028f, 0.018f), P(-0.019f, 0.012f), P(-0.018f, -0.07f), P(0f, -0.08f), P(0.018f, -0.07f), P(0.019f, 0.012f), P(0.028f, 0.018f), P(0.05f, -0.004f), P(0.066f, -0.002f), P(0.072f, 0.012f), P(0.01f, 0.076f), P(0f, 0.08f), P(-0.01f, 0.076f)), 0.01f, 0.004f, pure, true).At(Vector3.zero);
            return m;
        }

        public static ToyMesh BowlingPin(Vector2[] profile)
        {
            Color32 stripe = Rgb(214, 38, 44), coat = Rgb(250, 248, 242);
            Vector2[] smooth = ToyMesh.Round(5, false, profile);
            return new ToyMesh().With(ToyFinish.Gloss, 0.0016f).Turned(Vector3.zero, Vector3.up, high => high > 0.252f && high < 0.264f || high > 0.276f && high < 0.288f ? stripe : high < 0.006f ? Rgb(196, 190, 176) : coat, 0f, Join(new[] { P(0f, 0f) }, smooth), 44);
        }

        private static Vector2[] Join(Vector2[] a, Vector2[] b)
        {
            Vector2[] all = new Vector2[a.Length + b.Length];
            a.CopyTo(all, 0);
            b.CopyTo(all, a.Length);
            return all;
        }

        public static ToyMesh BowlingBall(float radius)
        {
            Color32 deep = Rgb(22, 40, 128), light = Rgb(74, 142, 240), swirl = Rgb(146, 206, 255), hole = Rgb(10, 12, 24);
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, radius * 0.016f).Ramp(deep, light, swirl).Orb(Vector3.zero, Vector3.one * radius, way =>
            {
                float cloud = Clouds(way * 2.1f + Vector3.one * Clouds(way * 3f, 3) * 2.2f, 4);
                return Part(Mathf.Clamp01(cloud * 2.6f - 0.85f) * 0.55f + Mathf.Clamp01(1f - Mathf.Abs(cloud - 0.56f) * 20f) * 0.45f);
            }, 72, 110);
            float Cap(float wide) => Mathf.Sqrt(Mathf.Pow(radius + 0.0005f, 2f) - wide * wide);
            foreach (Vector3 finger in new[] { V(-0.014f, 0f, 0.016f), V(0.014f, 0f, 0.016f), V(0f, 0f, -0.028f) })
            {
                Vector3 way = V(finger.x, Mathf.Sqrt(radius * radius - finger.sqrMagnitude), finger.z).normalized;
                m.With(ToyFinish.Matte, 0f).Turned(Vector3.zero, way, hole, 0f, P(0.0112f, Cap(0.0112f)), P(0.008f, Cap(0.008f)), P(0.004f, Cap(0.004f)), P(0f, Cap(0f))).With(ToyFinish.Gloss).Torus(way * (radius * 0.9935f), way, 0.0114f, 0.0013f, light, 0.0013f, 32, 8);
            }
            return m;
        }

        public static ToyMesh BallStand(Vector3 rack, float radius)
        {
            ToyMesh m = new ToyMesh().With(ToyFinish.Metal, 0.003f).Turned(V(rack.x, 0f, rack.z), Vector3.up, steel, 0.008f, P(0f, 0f), P(0.17f, 0f), P(0.17f, 0.018f), P(0.07f, 0.045f), P(0.035f, 0.075f), P(0.028f, 0.2f), P(0.028f, rack.y - radius - 0.06f), P(0.05f, rack.y - radius - 0.03f));
            return m.With(ToyFinish.Satin).Turned(V(rack.x, 0f, rack.z), Vector3.up, _ => Rgb(54, 56, 66), 0.006f, new[] { P(0.05f, rack.y - radius - 0.035f), P(0.09f, rack.y - radius - 0.012f), P(0.118f, rack.y - radius * 0.62f), P(0.108f, rack.y - radius * 0.58f), P(0.085f, rack.y - radius * 0.8f), P(0f, rack.y - radius - 0.004f) });
        }

        public static ToyMesh GolfBall(float radius, Color32 color)
        {
            Vector3[] dimples = new Vector3[180];
            for (int i = 0; i < dimples.Length; i++)
            {
                float up = 1f - (i + 0.5f) * 2f / dimples.Length, ring = Mathf.Sqrt(1f - up * up), angle = i * 2.39996f;
                dimples[i] = V(Mathf.Cos(angle) * ring, up, Mathf.Sin(angle) * ring);
            }
            const int rings = 56, sides = 96;
            Vector3 Way(int column, int row)
            {
                float v = Mathf.PI * row / rings, u = Mathf.PI * 2f * (column % sides) / sides;
                return V(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
            }
            return new ToyMesh().With(ToyFinish.Gloss, radius * 0.03f).Sheet(sides, rings, (column, row) =>
            {
                Vector3 way = Way(column, row), near = dimples[0];
                foreach (Vector3 dimple in dimples)
                    if (Vector3.Dot(dimple, way) > Vector3.Dot(near, way))
                        near = dimple;
                Vector3 off = way - near;
                float inside = Mathf.Clamp01(1f - off.magnitude / 0.098f);
                return (way * (radius * (1f - inside * 0.022f)), (way - off * (inside > 0f ? 6f * Mathf.Min(1f, inside * 4f) : 0f)).normalized);
            }, (column, row) => color);
        }

        public static ToyMesh GolfCup(float wide)
        {
            Color32 inside = Rgb(16, 20, 18), flag = Rgb(232, 48, 46);
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0f).Turned(Vector3.zero, Vector3.up, _ => white, 0f, new[] { P(wide + 0.014f, 0.0015f), P(wide + 0.011f, 0.007f), P(wide + 0.003f, 0.0078f), P(wide, 0.0062f) }, 56);
            m.Turned(Vector3.zero, Vector3.up, _ => inside, 0f, new[] { P(wide + 0.001f, 0.0062f), P(0f, 0.0062f) }, 56);
            m.With(ToyFinish.Gloss, 0.002f).Turned(V(0f, 0.004f, wide), Vector3.up, high => Mathf.Repeat(high * 3.3f, 1f) < 0.5f && high < 1.2f ? flag : white, 0.002f, Poles());
            m.With(ToyFinish.Metal).Orb(V(0f, 1.515f, wide), Vector3.one * 0.019f, brass, 14, 24);
            // The flag hangs in the wind
            float Wave(float x, float y) => Mathf.Sin(x * 17f - y * 4f) * 0.022f * Mathf.Clamp01(x * 6f);
            const int columns = 30, rows = 14;
            (float x, float y) At(int column, int row)
            {
                float x = column / (float)columns, y = row / (float)rows;
                return (x * 0.4f, Mathf.Lerp(Mathf.Lerp(1.2f, 1.33f, x), Mathf.Lerp(1.49f, 1.39f, x), y));
            }
            foreach (float side in new[] { -1f, 1f })
                m.With(ToyFinish.Satin, 0f).Sheet(columns, rows, (column, row) =>
                {
                    (float x, float y) = At(column, row);
                    float slope = (Wave(x + 0.002f, y) - Wave(x - 0.002f, y)) / 0.004f;
                    return (V(0.008f + x, y - x * 0.05f, wide + Wave(x, y) + side * 0.0012f), V(-slope, 0.25f, 1f) * side + Vector3.up * 0.35f);
                }, (column, row) => flag);
            return m;
        }

        private static Vector2[] Poles()
        {
            Vector2[] points = new Vector2[60];
            for (int i = 0; i < 60; i++)
                points[i] = P(0.0095f - i * 0.00002f, i * 1.5f / 59f);
            return points;
        }

        public static ToyMesh GolfTee()
        {
            Color32 turf = Rgb(70, 168, 84), cut = Rgb(54, 142, 72), frame = Rgb(236, 236, 230);
            ToyMesh m = new ToyMesh().With(ToyFinish.Matte, 0f).Ramp(cut, turf).Sheet(50, 36, (column, row) =>
            {
                float x = (column / 50f - 0.5f) * 0.49f, z = (row / 36f - 0.5f) * 0.35f;
                return (V(x, 0.0085f + Noise(V(x * 190f, 0f, z * 190f)) * 0.0022f, z), (Vector3.up + V(Noise(V(x * 190f, 5f, z * 190f)) - 0.5f, 0f, Noise(V(x * 190f, 9f, z * 190f)) - 0.5f) * 0.7f).normalized);
            }, (column, row) => Part((column / 10 % 2 == 0 ? 0.72f : 0.18f) + Noise(V(column, row, 3f) * 0.9f) * 0.28f));
            m.With(ToyFinish.Gloss, 0.002f);
            foreach (float side in new[] { -1f, 1f })
                m.Block(V(side * 0.252f, 0.017f, 0f), V(0.03f, 0.036f, 0.38f), 0.011f, frame).Orb(V(side * 0.252f, 0.041f, 0.165f), Vector3.one * 0.02f, red, 16, 26);
            return m.Block(V(0f, 0.006f, 0.182f), V(0.49f, 0.014f, 0.014f), 0.005f, frame).Block(V(0f, 0.006f, -0.182f), V(0.49f, 0.014f, 0.014f), 0.005f, frame);
        }

        public static ToyMesh Putter()
        {
            Color32 body = Rgb(62, 68, 84);
            Vector2[] head = ToyMesh.Round(6, true, P(-0.018f, 0.017f), P(0.04f, 0.0175f), P(0.104f, 0.017f), P(0.11f, 0.006f), P(0.104f, -0.016f), P(0.075f, -0.03f), P(0.044f, -0.034f), P(0.012f, -0.03f), P(-0.018f, -0.016f), P(-0.023f, 0.004f));
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0011f).At(V(0f, 0.02f, 0f), V(90f, 0f, 0f)).Board(head, 0.032f, 0.008f, body).At(Vector3.zero);
            m.With(ToyFinish.Metal).Block(V(0.045f, 0.0205f, 0.0165f), V(0.118f, 0.026f, 0.005f), 0.0022f, steel);
            m.With(ToyFinish.Gloss, 0f).Block(V(0.045f, 0.0362f, -0.006f), V(0.0035f, 0.0015f, 0.04f), 0.0007f, white);
            return m.With(ToyFinish.Metal, 0.0011f).Pipe(new[] { V(0.016f, 0.034f, 0f), V(0.011f, 0.046f, 0f), V(0.002f, 0.058f, 0f), V(0f, 0.072f, 0f) }, _ => 0.0068f, _ => steel, 16);
        }

        public static ToyMesh PutterShaft()
        {
            ToyMesh m = new ToyMesh().With(ToyFinish.Metal, 0.001f).Turned(Vector3.zero, Vector3.forward, steel, 0.001f, P(0.0062f, 0f), P(0.0062f, 0.25f), P(0.0068f, 0.255f), P(0.0068f, 0.5f), P(0.0076f, 0.505f), P(0.0076f, 0.81f));
            m.With(ToyFinish.Gloss).Torus(V(0f, 0f, 0.8f), Vector3.forward, 0.0095f, 0.003f, red);
            return m.With(ToyFinish.Satin).Turned(Vector3.zero, Vector3.forward, z => Mathf.Repeat(z * 46f, 1f) < 0.16f ? iron : rubber, 0.003f, Grip());
        }

        private static Vector2[] Grip()
        {
            Vector2[] points = new Vector2[44];
            for (int i = 0; i < 42; i++)
                points[i] = P(Mathf.Lerp(0.0118f, 0.0158f, i / 41f), 0.803f + i * 0.0057f);
            points[42] = P(0.0135f, 1.0435f);
            points[43] = P(0f, 1.045f);
            return points;
        }

        /// <summary>A bomb case with dynamite behind it. The screen goes on the front of it.</summary>
        public static ToyMesh DefuseBomb()
        {
            Color32 shell = Rgb(72, 79, 96), stick = Rgb(206, 50, 46), cap = Rgb(226, 206, 170), strap = Rgb(38, 42, 54);
            ToyMesh m = new ToyMesh().With(ToyFinish.Satin, 0.0035f).Block(V(0f, 0f, 0.1f), V(1.13f, 0.83f, 0.18f), 0.045f, shell, steps: 6);
            foreach (float x in new[] { -1f, 1f })
                foreach (float y in new[] { -1f, 1f })
                {
                    m.With(ToyFinish.Metal).Block(V(x * 0.528f, y * 0.378f, 0.1f), V(0.1f, 0.1f, 0.2f), 0.03f, iron);
                    Screw(m, V(x * 0.535f, y * 0.385f, 0.002f), Vector3.back, 0.0125f, steel);
                }
            m.With(ToyFinish.Metal).Pipe(new[] { V(-0.23f, 0.4f, 0.1f), V(-0.23f, 0.455f, 0.1f), V(-0.19f, 0.487f, 0.1f), V(0f, 0.492f, 0.1f), V(0.19f, 0.487f, 0.1f), V(0.23f, 0.455f, 0.1f), V(0.23f, 0.4f, 0.1f) }, _ => 0.0185f, _ => steel, 20);
            m.With(ToyFinish.Satin).Turned(V(-0.14f, 0.491f, 0.1f), Vector3.right, rubber, 0.006f, P(0.02f, 0f), P(0.029f, 0.006f), P(0.029f, 0.274f), P(0.02f, 0.28f));
            for (int i = 0; i < 4; i++)
            {
                float y = -0.28f + i * 0.187f;
                m.With(ToyFinish.Satin).Turned(V(-0.51f, y, 0.27f), Vector3.right, _ => stick, 0.014f, new[] { P(0.079f, 0.006f), P(0.089f, 0f), P(0.089f, 1.02f), P(0.079f, 1.014f) });
                foreach (float side in new[] { -1f, 1f })
                {
                    m.With(ToyFinish.Matte).Turned(V(side * 0.499f, y, 0.27f), Vector3.right * side, cap, 0.004f, P(0.08f, 0f), P(0f, 0.002f));
                    m.With(ToyFinish.Metal).Turned(V(side * 0.5f, y, 0.27f), Vector3.right * side, brass, 0.004f, P(0.026f, 0f), P(0.024f, 0.024f), P(0f, 0.026f));
                }
                // Wires from the sticks up to the case
                Color32 wire = i % 2 == 0 ? Rgb(250, 200, 50) : Rgb(70, 140, 250);
                m.With(ToyFinish.Gloss, 0.002f).Pipe(wire, 0.0085f, V(0.522f, y, 0.27f), V(0.575f, y + 0.012f, 0.25f), V(0.59f, y + 0.05f, 0.18f), V(0.56f, y + 0.07f, 0.12f)).With(ToyFinish.Gloss, 0.0035f);
            }
            foreach (float x in new[] { -0.28f, 0.28f })
            {
                m.With(ToyFinish.Satin).Block(V(x, 0f, 0.28f), V(0.085f, 0.79f, 0.205f), 0.03f, strap);
                m.With(ToyFinish.Metal).Block(V(x, 0f, 0.388f), V(0.11f, 0.075f, 0.018f), 0.008f, steel);
            }
            return m;
        }

        public static ToyMesh Boomerang(ToyMesh m)
        {
            Color32 wood = Rgb(206, 132, 64), deep = Rgb(150, 84, 38), paint = Rgb(214, 42, 40), sun = Rgb(252, 196, 52);
            const int around = 32, rows = 88;
            return m.With(ToyFinish.Gloss, 0.0014f).Ramp(wood, deep).Skin(around, rows, (column, row) =>
            {
                // Wide in the middle, round at both ends, curved on top and nearly flat below
                float bend = Mathf.Sin((row / (float)rows - 0.5f) * Mathf.PI), far = Mathf.Abs(bend), tip = Mathf.Sqrt(Mathf.Max(0.0006f, 1f - Mathf.Pow(Mathf.InverseLerp(0.84f, 1f, far), 2f)));
                float wide = Mathf.Lerp(0.04f, 0.0285f, Mathf.SmoothStep(0f, 1f, far * 1.4f)) * tip, angle = column % around * Mathf.PI * 2f / around;
                Vector3 middle = V(0.15f - 0.17f * Mathf.Sqrt(bend * bend + 0.05f) - 0.06f, 0f, 0.145f + bend * 0.2f);
                Vector3 way = V(-0.17f * bend / Mathf.Sqrt(bend * bend + 0.05f), 0f, 0.2f).normalized, across = V(way.z, 0f, -way.x);
                float up = Mathf.Sin(angle);
                return middle + across * (Mathf.Cos(angle) * wide) + Vector3.up * ((up > 0f ? up * 0.0098f : up * 0.0042f) * Mathf.Lerp(0.05f, 1f, tip * 1.6f));
            }, (column, row) =>
            {
                float bend = Mathf.Sin((row / (float)rows - 0.5f) * Mathf.PI), far = Mathf.Abs(bend);
                if (far > 0.66f && far < 0.8f)
                    return paint;
                if (far > 0.61f && far < 0.66f || far > 0.8f && far < 0.85f)
                    return white;
                if (far < 0.05f || far > 0.16f && far < 0.19f)
                    return paint;
                if (far <= 0.16f)
                    return sun;
                return Part(Clouds(V(Mathf.Min(column, around - column) * 1.1f, row * 0.07f, 1f), 2) * 1.5f - 0.4f);
            });
        }
    }
}
