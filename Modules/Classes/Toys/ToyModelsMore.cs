/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyModelsMore.cs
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


using System;
using System.Collections.Generic;
using UnityEngine;
using static iiMenu.Modules.Classes.Toys.ToyKit;

namespace iiMenu.Modules.Classes.Toys
{
    // Instruments, planets and the bowling lane
    public static partial class ToyModels
    {
        private static readonly Color32 shellRed = Rgb(186, 26, 38), skin = Rgb(242, 239, 230), maple = Rgb(224, 176, 112), walnut = Rgb(124, 70, 38), orange = Rgb(244, 130, 40);

        /// <summary>The orange bar you carry an instrument by.</summary>
        public static ToyMesh Grip(ToyMesh m, Vector3 at)
        {
            m.With(ToyFinish.Satin, 0.0013f).Turned(at + Vector3.left * 0.058f, Vector3.right, orange, 0.003f, P(0f, 0f), P(0.0145f, 0.002f), P(0.0125f, 0.014f), P(0.0138f, 0.058f), P(0.0125f, 0.102f), P(0.0145f, 0.114f), P(0f, 0.116f));
            foreach (float side in new[] { -1f, 1f })
                m.With(ToyFinish.Metal).Pipe(iron, 0.0055f, at + V(side * 0.056f, 0f, 0f), at + V(side * 0.068f, 0f, 0.006f), at + V(side * 0.068f, 0f, 0.026f), at + V(side * 0.062f, 0f, 0.045f));
            return m;
        }

        private static ToyMesh Shell(ToyMesh m, Vector3 from, Vector3 way, float radius, float deep, Color32 color, int lugs)
        {
            way = way.normalized;
            Vector3 right = Vector3.Cross(Mathf.Abs(way.y) > 0.9f ? Vector3.right : Vector3.up, way).normalized, up = Vector3.Cross(way, right);
            m.With(ToyFinish.Gloss, 0.0016f).Turned(from, way, _ => color, 0.002f, new[] { P(radius * 0.9f, 0f), P(radius, 0f), P(radius, deep), P(radius * 0.9f, deep) }, 56);
            m.With(ToyFinish.Metal);
            foreach (float end in new[] { 0f, deep })
                m.Turned(from + way * (end - 0.009f), way, _ => steel, 0.0025f, new[] { P(radius * 0.99f, 0f), P(radius * 1.055f, 0f), P(radius * 1.055f, 0.018f), P(radius * 0.99f, 0.018f) }, 56);
            for (int i = 0; i < lugs; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI * 2f / lugs;
                Vector3 out_ = right * Mathf.Cos(angle) + up * Mathf.Sin(angle), side = from + out_ * (radius * 1.045f);
                m.Turned(side, way, _ => steel, 0f, new[] { P(0.0022f, 0f), P(0.0022f, deep) }, 10);
                m.Orb(side + way * (deep * 0.5f) - out_ * 0.003f, Vector3.one * 0.0075f, steel, 8, 14);
            }
            return m;
        }

        private static ToyMesh Head(ToyMesh m, Vector3 at, Vector3 way, float radius, Color32 color, Color32 edge) =>
            m.With(ToyFinish.Satin, 0f).Ramp(edge, color).Turned(at, way, high => ToyMesh.Part(high * 1000f / 3f), 0f, new[] { P(radius, 0f), P(radius * 0.94f, 0.0016f), P(radius * 0.8f, 0.003f), P(0f, 0.0034f) }, 48);

        public static ToyMesh DrumStand(Vector3 handle, IEnumerable<(Vector3 at, bool metal)> pads)
        {
            ToyMesh m = new ToyMesh();
            Vector3 kick = V(0f, -0.14f, 0.12f);
            Shell(m, kick, Vector3.forward, 0.2f, 0.24f, shellRed, 8);
            Head(m, kick + Vector3.back * 0.004f, Vector3.back, 0.196f, skin, Rgb(206, 202, 190));
            m.With(ToyFinish.Matte, 0f).Turned(kick + Vector3.back * 0.0066f, Vector3.back, dark, 0f, P(0.06f, 0f), P(0.05f, 0.0016f), P(0f, 0.0018f));
            m.With(ToyFinish.Gloss).Torus(kick + Vector3.back * 0.0076f, Vector3.back, 0.062f, 0.003f, orange, 0.0015f);
            Head(m, kick + Vector3.forward * 0.244f, Vector3.forward, 0.196f, Rgb(40, 42, 50), Rgb(26, 28, 34));
            m.With(ToyFinish.Gloss).Torus(kick + Vector3.forward * 0.2474f, Vector3.forward, 0.12f, 0.0045f, orange, 0.0015f);
            foreach (float side in new[] { -1f, 1f })
                m.With(ToyFinish.Metal, 0.0014f).Pipe(steel, 0.0065f, V(side * 0.15f, -0.26f, 0.17f), V(side * 0.21f, -0.31f, 0.13f), V(side * 0.235f, -0.345f, 0.1f)).With(ToyFinish.Satin).Orb(V(side * 0.236f, -0.348f, 0.1f), Vector3.one * 0.0115f, rubber, 12, 18);
            foreach ((Vector3 at, bool metal) in pads)
            {
                Vector3 top = at + V(0f, metal ? -0.004f : -0.05f, 0.01f), foot = V(at.x * 0.96f, -0.36f, at.z + 0.02f), knee = Vector3.Lerp(foot, top, 0.42f);
                m.With(ToyFinish.Metal, 0.0014f).Rod(foot + Vector3.up * 0.025f, knee, 0.0088f, 0.0088f, steel, 0.0015f, 18).Rod(knee, top, 0.0062f, 0.0062f, steel, 0.001f, 16).Turned(knee - (top - foot).normalized * 0.014f, top - foot, iron, 0.002f, P(0.0088f, 0f), P(0.0125f, 0.002f), P(0.0125f, 0.02f), P(0.0062f, 0.024f));
                for (int i = 0; i < 3; i++)
                {
                    Vector3 way = Quaternion.Euler(0f, i * 120f + 30f, 0f) * Vector3.forward;
                    m.With(ToyFinish.Metal).Pipe(steel, 0.0045f, foot + Vector3.up * 0.055f, foot + way * 0.045f + Vector3.up * 0.03f, foot + way * 0.085f + Vector3.up * 0.002f).With(ToyFinish.Satin).Orb(foot + way * 0.087f, Vector3.one * 0.0075f, rubber, 8, 12);
                }
            }
            return Grip(m, handle);
        }

        /// <summary>A drum or a cymbal. The top is at 0.</summary>
        public static ToyMesh Drum(float radius, float deep, bool kick)
        {
            ToyMesh m = new ToyMesh();
            if (kick)
            {
                m.With(ToyFinish.Satin, 0.0015f).Turned(Vector3.down * deep, Vector3.up, rubber, 0.006f, P(0f, 0f), P(radius, 0f), P(radius, deep), P(radius * 0.9f, deep + 0.003f), P(radius * 0.86f, deep), P(0f, deep));
                return m.With(ToyFinish.Gloss, 0f).Turned(Vector3.zero, Vector3.up, orange, 0.002f, P(radius * 0.84f, 0f), P(radius * 0.82f, 0.005f), P(0f, 0.006f));
            }
            Shell(m, Vector3.down * deep, Vector3.up, radius, deep, shellRed, radius > 0.13f ? 8 : 6);
            return Head(m, Vector3.up * 0.0015f, Vector3.up, radius * 0.99f, skin, Rgb(204, 200, 188));
        }

        public static ToyMesh Cymbal(float radius, bool hat)
        {
            ToyMesh m = new ToyMesh().Ramp(Rgb(176, 116, 40), Rgb(250, 206, 104));
            Vector2[] Curve(float high)
            {
                Vector2[] bow = ToyMesh.Round(7, false, P(radius, 0f), P(radius * 0.8f, high * 0.3f), P(radius * 0.5f, high * 0.52f), P(radius * 0.27f, high * 0.62f), P(radius * 0.2f, high * 1.05f), P(radius * 0.1f, high * 1.5f), P(0f, high * 1.6f));
                return bow;
            }
            // Fine rings from the lathe
            Color32 Ring(float high) => ToyMesh.Part(0.5f + 0.5f * Noise(V(high * 5200f, 3f, 8f)));
            m.With(ToyFinish.Metal, 0.0013f).Turned(Vector3.zero, Vector3.up, Ring, 0f, Curve(0.019f), 64);
            m.Torus(Vector3.zero, Vector3.up, radius - 0.0006f, 0.0011f, Rgb(232, 180, 80), 0.0011f, 64, 8);
            if (hat)
                m.Turned(Vector3.down * 0.007f, Vector3.down, Ring, 0f, Curve(0.017f), 64);
            return m.With(ToyFinish.Satin).Turned(Vector3.up * 0.0285f, Vector3.up, Rgb(190, 40, 44), 0.0015f, P(0.011f, 0f), P(0.011f, 0.006f), P(0.005f, 0.0075f)).With(ToyFinish.Metal).Turned(Vector3.up * 0.0355f, Vector3.up, steel, 0.0012f, P(0.0065f, 0f), P(0.0065f, 0.007f), P(0.003f, 0.0085f), P(0f, 0.0085f));
        }

        public static ToyMesh Drumstick(float length)
        {
            ToyMesh m = new ToyMesh().With(ToyFinish.Satin, 0.0009f).Ramp(Rgb(232, 190, 128), Rgb(196, 146, 84));
            return m.Turned(Vector3.zero, Vector3.forward, (angle, high) => ToyMesh.Part(Clouds(V(Mathf.Cos(angle) * 2.6f + 5f, Mathf.Sin(angle) * 2.6f + 5f, high * 14f), 2) * 1.7f - 0.45f), 0f, ToyMesh.Round(6, false, P(0f, -0.062f), P(0.0066f, -0.06f), P(0.0092f, -0.052f), P(0.009f, 0.04f), P(0.0082f, length - 0.12f), P(0.0045f, length - 0.035f), P(0.0036f, length - 0.024f), P(0.0066f, length - 0.014f), P(0.007f, length - 0.007f), P(0.004f, length), P(0f, length + 0.0012f)), 28);
        }

        public static ToyMesh Theremin(Vector3 handle, Vector3 rodFrom, Vector3 rodTo, Vector3 loop)
        {
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0014f).Ramp(Rgb(150, 88, 46), Rgb(92, 48, 26));
            Color32 Grain(Vector3 at) => ToyMesh.Part(Clouds(V(at.x * 9f, at.y * 95f + at.z * 60f, at.z * 60f), 3) * 2f - 0.55f);
            m.Block(V(0f, -0.022f, 0f), V(0.44f, 0.106f, 0.17f), 0.014f, Grain, inside: 26);
            m.Block(V(0f, 0.0365f, 0f), V(0.456f, 0.013f, 0.186f), 0.006f, Rgb(82, 42, 24)).Block(V(0f, -0.0745f, 0f), V(0.456f, 0.013f, 0.186f), 0.006f, Rgb(82, 42, 24));
            m.With(ToyFinish.Metal).Block(V(0f, -0.02f, -0.086f), V(0.35f, 0.066f, 0.006f), 0.0028f, brass);
            foreach (float x in new[] { -0.163f, 0.163f })
                foreach (float y in new[] { -0.043f, 0.003f })
                    Screw(m, V(x, y, -0.0892f), Vector3.back, 0.0036f, steel);
            for (int i = 0; i < 4; i++)
            {
                Vector3 knob = V(-0.12f + i * 0.08f, -0.02f, -0.089f);
                m.With(ToyFinish.Satin).Turned(knob, Vector3.back, rubber, 0.002f, P(0.0165f, 0f), P(0.0165f, 0.003f), P(0.0125f, 0.005f), P(0.0115f, 0.017f), P(0f, 0.018f));
                m.With(ToyFinish.Gloss).At(knob, V(0f, 0f, 35f - i * 30f)).Block(V(0f, 0.006f, -0.0176f), V(0.0024f, 0.0085f, 0.0018f), 0.0008f, white, steps: 2).At(Vector3.zero);
            }
            m.With(ToyFinish.Metal).Pipe(steel, 0.0075f, V(0.205f, 0f, 0f), V(0.228f, 0f, 0f), rodFrom + Vector3.up * 0.018f, rodFrom + Vector3.up * 0.05f).Rod(rodFrom + Vector3.up * 0.04f, rodTo, 0.0058f, 0.0052f, steel, 0.001f, 20).Orb(rodTo, Vector3.one * 0.0095f, brass, 14, 22);
            Vector3[] ring = new Vector3[20];
            for (int i = 0; i < 20; i++)
                ring[i] = loop + V(Mathf.Cos(i * Mathf.PI / 10f) * 0.1f, 0f, Mathf.Sin(i * Mathf.PI / 10f) * 0.06f);
            m.Pipe(ring, _ => 0.006f, _ => steel, 14, true, detail: 4);
            m.Turned(V(0f, -0.08f, 0f), Vector3.down, iron, 0.002f, P(0.032f, 0f), P(0.032f, 0.008f), P(0.0165f, 0.012f), P(0.0165f, 0.2f), P(0.0205f, 0.205f), P(0.0205f, 0.23f), P(0.013f, 0.234f), P(0.013f, 0.4f));
            for (int i = 0; i < 3; i++)
            {
                Vector3 way = V(Mathf.Sin(i * 2.094f), 0f, Mathf.Cos(i * 2.094f));
                m.With(ToyFinish.Metal).Pipe(iron, 0.0095f, V(0f, -0.445f, 0f), way * 0.09f + Vector3.down * 0.475f, way * 0.2f + Vector3.down * 0.556f).With(ToyFinish.Satin).Orb(way * 0.203f + Vector3.down * 0.558f, Vector3.one * 0.0135f, rubber, 12, 18);
            }
            return Grip(m, handle);
        }

        /// <summary>The neck is along +Z and the strings are on top, at 0.022.</summary>
        public static ToyMesh Guitar(float[] frets)
        {
            Color32 body = Rgb(198, 30, 40), rose = Rgb(74, 42, 30), cream = Rgb(246, 242, 230), pearl = Rgb(236, 236, 226);
            ToyMesh m = new ToyMesh().With(ToyFinish.Gloss, 0.0016f);
            ToyMesh Flat(float high) => m.At(V(0f, high, 0f), V(90f, 0f, 0f));
            Vector2[] shape = ToyMesh.Round(7, true, P(0f, -0.25f), P(0.085f, -0.24f), P(0.145f, -0.19f), P(0.158f, -0.12f), P(0.132f, -0.045f), P(0.11f, 0.005f), P(0.118f, 0.06f), P(0.136f, 0.125f), P(0.132f, 0.168f), P(0.108f, 0.182f), P(0.078f, 0.15f), P(0.05f, 0.108f), P(0f, 0.094f), P(-0.05f, 0.1f), P(-0.076f, 0.124f), P(-0.104f, 0.136f), P(-0.124f, 0.116f), P(-0.122f, 0.066f), P(-0.11f, 0.005f), P(-0.132f, -0.055f), P(-0.156f, -0.125f), P(-0.142f, -0.195f), P(-0.08f, -0.242f));
            Flat(-0.0165f).Board(shape, 0.046f, 0.016f, body);
            Vector2[] guard = ToyMesh.Round(7, true, P(0.046f, 0.088f), P(0.084f, 0.118f), P(0.096f, 0.1f), P(0.082f, 0.03f), P(0.07f, -0.05f), P(0.046f, -0.105f), P(-0.02f, -0.112f), P(-0.062f, -0.16f), P(-0.108f, -0.166f), P(-0.116f, -0.11f), P(-0.088f, -0.04f), P(-0.086f, 0.03f), P(-0.088f, 0.085f), P(-0.05f, 0.082f));
            Flat(0.0078f).With(ToyFinish.Gloss, 0.0006f).Board(guard, 0.0032f, 0.0012f, cream).At(Vector3.zero);
            m.With(ToyFinish.Gloss, 0.0009f);
            foreach ((float z, float turn) in new[] { (0.058f, 0f), (-0.008f, 0f), (-0.078f, -9f) })
            {
                m.At(V(0f, 0.0125f, z), V(0f, turn, 0f)).With(ToyFinish.Gloss).Block(Vector3.zero, V(0.086f, 0.011f, 0.019f), 0.0048f, rubber);
                for (int i = 0; i < 6; i++)
                    m.With(ToyFinish.Metal, 0f).Orb(V((i - 2.5f) * 0.0125f, 0.0053f, 0f), V(0.0028f, 0.0012f, 0.0028f), steel, 6, 14);
                m.With(ToyFinish.Gloss, 0.0009f);
            }
            m.At(Vector3.zero).With(ToyFinish.Metal).Block(V(0f, 0.0105f, -0.142f), V(0.088f, 0.007f, 0.034f), 0.0026f, steel);
            for (int i = 0; i < 6; i++)
                m.Block(V((i - 2.5f) * 0.0125f, 0.0165f, -0.14f), V(0.0102f, 0.0085f, 0.024f), 0.0022f, steel, steps: 3);
            m.Pipe(steel, 0.0026f, V(-0.036f, 0.012f, -0.135f), V(-0.048f, 0.03f, -0.13f), V(-0.066f, 0.039f, -0.095f), V(-0.084f, 0.041f, -0.04f)).With(ToyFinish.Gloss).Orb(V(-0.086f, 0.041f, -0.033f), V(0.0048f, 0.0048f, 0.0095f), cream, 12, 18);
            foreach (Vector2 knob in new[] { P(-0.07f, -0.075f), P(-0.083f, -0.108f), P(-0.095f, -0.14f) })
                m.With(ToyFinish.Gloss).Turned(V(knob.x, 0.009f, knob.y), Vector3.up, pearl, 0.0015f, P(0.0112f, 0f), P(0.0106f, 0.003f), P(0.0084f, 0.0045f), P(0.0076f, 0.013f), P(0f, 0.0138f));
            m.With(ToyFinish.Metal).Turned(V(-0.1502f, -0.014f, -0.165f), V(-1f, 0f, -0.35f), steel, 0.001f, P(0.0115f, 0f), P(0.0115f, 0.002f), P(0.006f, 0.0035f), P(0.0042f, 0.001f), P(0f, 0.001f));
            Screw(m, V(0.112f, -0.014f, 0.1785f), V(0.15f, 0f, 1f), 0.0065f, steel);
            Screw(m, V(0f, -0.014f, -0.25f), Vector3.back, 0.0065f, steel);

            // Neck: round at the back, flat where the frets are
            m.With(ToyFinish.Satin, 0.0012f).Ramp(Rgb(232, 188, 124), Rgb(204, 152, 88)).Skin(28, 30, (column, row) =>
            {
                float along = row / 30f, z = Mathf.Lerp(0.07f, 0.79f, along), wide = Mathf.Lerp(0.0285f, 0.0232f, along), angle = column % 28 * Mathf.PI * 2f / 28f, y = Mathf.Sin(angle);
                return V(Mathf.Cos(angle) * wide, y > 0f ? 0.0085f + y * 0.002f : 0.0085f + y * Mathf.Lerp(0.0225f, 0.0185f, along), z);
            }, (column, row) => ToyMesh.Part(Clouds(V(Mathf.Min(column, 28 - column) * 0.8f, row * 0.22f, 2f), 2) * 1.6f - 0.4f));
            m.With(ToyFinish.Satin).Ramp(rose, Rgb(104, 62, 42)).Block(V(0f, 0.0125f, 0.43f), V(0.055f, 0.0065f, 0.7f), 0.0024f, at => ToyMesh.Part(Clouds(V(at.x * 190f, 1f, at.z * 12f), 3) * 2f - 0.6f), 0.85f, inside: 22);
            m.With(ToyFinish.Metal, 0f);
            foreach (float z in frets)
                m.Pipe(new[] { V(-0.0265f, 0.0156f, z), V(0f, 0.0164f, z), V(0.0265f, 0.0156f, z) }, _ => 0.0014f, _ => steel, 8, detail: 3);
            for (int i = 0; i + 1 < frets.Length; i++)
                m.With(ToyFinish.Gloss).Turned(V(0f, 0.0155f, (frets[i] + frets[i + 1]) * 0.5f), Vector3.up, pearl, 0f, P(0.0056f, 0f), P(0.005f, 0.0006f), P(0f, 0.0007f));
            m.With(ToyFinish.Gloss, 0.0008f).Block(V(0f, 0.0165f, 0.777f), V(0.046f, 0.012f, 0.0065f), 0.002f, cream);
            Vector2[] top = ToyMesh.Round(7, true, P(-0.0225f, 0.775f), P(-0.026f, 0.8f), P(-0.04f, 0.825f), P(-0.043f, 0.87f), P(-0.04f, 0.925f), P(-0.02f, 0.953f), P(0.006f, 0.945f), P(0.03f, 0.957f), P(0.046f, 0.925f), P(0.043f, 0.87f), P(0.04f, 0.825f), P(0.026f, 0.8f), P(0.0225f, 0.775f));
            Flat(-0.0005f).With(ToyFinish.Gloss, 0.0014f).Board(top, 0.018f, 0.005f, maple).At(Vector3.zero);
            for (int i = 0; i < 6; i++)
            {
                float side = i % 2 == 0 ? 1f : -1f, z = 0.824f + i / 2 * 0.036f;
                m.With(ToyFinish.Metal, 0.0008f).Turned(V(side * 0.022f, 0.008f, z), Vector3.up, steel, 0.001f, P(0.0075f, 0f), P(0.0075f, 0.0022f), P(0.0034f, 0.003f), P(0.003f, 0.01f), P(0.0042f, 0.0135f), P(0f, 0.014f));
                m.Rod(V(side * 0.036f, -0.001f, z), V(side * 0.052f, -0.001f, z), 0.0026f, 0.0026f, steel, 0.0005f, 12).Orb(V(side * 0.0575f, -0.001f, z), V(0.0078f, 0.0036f, 0.0092f), steel, 12, 20);
            }
            return m;
        }

        private static void Rock(ToyMesh m, Vector3 at, Vector3 up, float size, Color32 color, float seed)
        {
            Quaternion turn = Quaternion.FromToRotation(Vector3.up, up);
            m.Skin(18, 11, (column, row) =>
            {
                float v = Mathf.PI * row / 11f, u = Mathf.PI * 2f * (column % 18) / 18f;
                Vector3 way = V(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
                return at + turn * Vector3.Scale(way, V(1f, 0.72f, 0.9f)) * (size * (0.72f + 0.55f * Noise(way * 1.7f + Vector3.one * seed)));
            }, (column, row) => color);
        }

        /// <summary>A planet to walk on. Hills are only painted on, so the ground is where it looks to be.</summary>
        public static ToyMesh Planet(float radius, int style, System.Random random)
        {
            float Roll(float low, float high) => low + (float)random.NextDouble() * (high - low);
            Vector3 Way() => V(Roll(-1f, 1f), Roll(-1f, 1f), Roll(-1f, 1f) + 0.001f).normalized;
            Vector3 seed = V(Roll(20f, 90f), Roll(20f, 90f), Roll(20f, 90f));
            (Vector3 way, float size)[] craters = new (Vector3, float)[style == 1 ? 26 : 0];
            for (int i = 0; i < craters.Length; i++)
                craters[i] = (Way(), i < 5 ? Roll(0.24f, 0.36f) : Roll(0.07f, 0.2f));

            // How high it is, 0 to 1, and where in the colors
            (float high, float paint) Look(Vector3 way)
            {
                if (style == 0)
                {
                    float land = Clouds(way * 2.1f + seed, 5);
                    if (land < 0.49f)
                        return (0.3f, Mathf.Lerp(0f, 0.3f, Mathf.InverseLerp(0.3f, 0.49f, land)));
                    float inland = Mathf.InverseLerp(0.49f, 0.75f, land);
                    return (0.3f + inland * 0.9f, inland < 0.07f ? 0.4f : Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(inland * 1.1f + (Noise(way * 26f + seed) - 0.5f) * 0.5f)));
                }
                if (style == 1)
                {
                    float high = Clouds(way * 4f + seed, 4) * 0.55f;
                    foreach ((Vector3 middle, float size) in craters)
                    {
                        float away = Vector3.Distance(way, middle) / size;
                        if (away < 1.5f)
                            high += (away < 0.85f ? Mathf.Lerp(-0.75f, 0.45f, Mathf.Pow(away / 0.85f, 3f)) : Mathf.Lerp(0.45f, 0f, (away - 0.85f) / 0.65f)) * Mathf.Min(1f, size * 4.5f);
                    }
                    return (high, 0.35f + high * 0.6f);
                }
                if (style == 2)
                {
                    float wave = (way.x * 1.2f + way.y * 2.3f + Clouds(way * 1.7f + seed, 3) * 2.1f) * 4.6f, dune = 1f - Mathf.Abs(Mathf.Sin(wave)), ripple = Noise(way * 24f + seed) * 0.05f;
                    return (dune * 0.5f + ripple, 0.2f + dune * 0.6f + Noise(way * 30f + seed) * 0.15f);
                }
                float ridge = 1f - Mathf.Abs(Clouds(way * (style == 3 ? 2.8f : 2.3f) + seed, 3) * 2f - 1f) * 5f, rough = Clouds(way * 7f + seed, 3);
                if (style == 3)
                    return (rough * 0.35f - Mathf.Clamp01(ridge) * 0.4f, Mathf.Clamp01(1f - Mathf.Clamp01(ridge * 1.3f)) * (0.55f + rough * 0.45f));
                return (rough * 0.8f - Mathf.Clamp01(ridge) * 0.6f, ridge > 0.35f ? Mathf.Lerp(0.6f, 1f, (ridge - 0.35f) / 0.65f) : Mathf.Lerp(rough * 0.5f, 0.55f, Mathf.Clamp01(ridge / 0.35f)));
            }

            Color32[][] colors =
            {
                new[] { Rgb(30, 92, 168), Rgb(54, 132, 204), Rgb(226, 206, 150), Rgb(126, 190, 84), Rgb(90, 160, 70), Rgb(58, 122, 58) },
                new[] { Rgb(104, 104, 114), Rgb(160, 160, 168), Rgb(212, 212, 216) },
                new[] { Rgb(190, 138, 82), Rgb(226, 186, 124), Rgb(246, 218, 162) },
                new[] { Rgb(64, 136, 200), Rgb(150, 206, 238), Rgb(216, 238, 250), Rgb(248, 252, 255) },
                new[] { Rgb(40, 34, 38), Rgb(68, 58, 60), Rgb(92, 72, 68), Rgb(240, 74, 18), Rgb(255, 180, 50), Rgb(255, 236, 140) }
            };
            const int cells = 44;
            float scale = style == 1 ? 0.1f : style == 2 ? 0.07f : 0.085f;
            ToyMesh m = new ToyMesh().With(style == 3 ? ToyFinish.Gloss : ToyFinish.Matte, 0f).Ramp(colors[style]);
            for (int face = 0; face < 6; face++)
            {
                Quaternion turn = face < 4 ? Quaternion.Euler(0f, face * 90f, 0f) : Quaternion.Euler(face == 4 ? 90f : -90f, 0f, 0f);
                Vector3 Point(int column, int row) => turn * V(Mathf.Tan((column / (float)cells - 0.5f) * Mathf.PI * 0.5f), Mathf.Tan((row / (float)cells - 0.5f) * Mathf.PI * 0.5f), 1f).normalized;
                (float high, float paint)[,] looks = new (float, float)[cells + 3, cells + 3];
                for (int column = -1; column <= cells + 1; column++)
                    for (int row = -1; row <= cells + 1; row++)
                        looks[column + 1, row + 1] = Look(Point(column, row));
                Vector3 High(int column, int row) => Point(column, row) * (1f + looks[column + 1, row + 1].high * scale);
                m.Sheet(cells, cells, (column, row) =>
                {
                    Vector3 way = Point(column, row), normal = Vector3.Cross(High(column + 1, row) - High(column - 1, row), High(column, row + 1) - High(column, row - 1)).normalized;
                    if (Vector3.Dot(normal, way) < 0f)
                        normal = -normal;
                    // Lava is bright from every side
                    if (style == 4 && looks[column + 1, row + 1].paint > 0.58f)
                        normal = V(0.35f, 0.85f, -0.4f);
                    return (way * radius, normal);
                }, (column, row) => ToyMesh.Part(looks[column + 1, row + 1].paint));
            }

            // Small things on the ground that hands go through
            float big = Mathf.Clamp(radius / 3.5f, 0.6f, 1.4f);
            for (int i = 0; i < 20; i++)
            {
                Vector3 way = Way(), foot = way * (radius - 0.02f);
                float tall = Roll(0.28f, 0.58f) * big, paint = Look(way).paint;
                if (style == 0 && paint < 0.55f || style == 4 && paint > 0.5f || style == 3 && paint < 0.4f)
                    continue;
                if (style == 0)
                {
                    Vector3 lean = (way + Way() * 0.12f).normalized, side = Vector3.Cross(lean, Vector3.one).normalized;
                    Color32 leaf = Mix(Rgb(60, 138, 62), Rgb(112, 178, 72), Roll(0f, 1f));
                    m.With(ToyFinish.Matte, 0.006f).Pipe(new[] { foot, foot + way * (tall * 0.25f), foot + lean * (tall * 0.6f) }, t => tall * Mathf.Lerp(0.085f, 0.045f, t), _ => Rgb(122, 82, 54), 12, detail: 4);
                    foreach ((float up, float out_, float size) in new[] { (0.78f, 0.12f, 0.3f), (0.68f, -0.17f, 0.24f), (1.04f, -0.02f, 0.25f) })
                        m.With(ToyFinish.Satin).Orb(foot + lean * (tall * up) + side * (tall * out_), Vector3.one * (tall * size), leaf, 12, 20);
                }
                else if (style == 2 && i % 3 == 0)
                {
                    Vector3 side = Vector3.Cross(way, Vector3.one).normalized;
                    Color32 green = Rgb(86, 152, 88);
                    m.With(ToyFinish.Satin, 0.005f).Pipe(new[] { foot, foot + way * (tall * 0.5f), foot + way * (tall * 1.1f) }, _ => tall * 0.12f, _ => green, 16, detail: 4).Pipe(new[] { foot + way * (tall * 0.5f), foot + way * (tall * 0.52f) + side * (tall * 0.3f), foot + way * (tall * 0.9f) + side * (tall * 0.34f) }, _ => tall * 0.075f, _ => green, 14, detail: 6)
                        .Pipe(new[] { foot + way * (tall * 0.34f), foot + way * (tall * 0.36f) - side * (tall * 0.27f), foot + way * (tall * 0.66f) - side * (tall * 0.3f) }, _ => tall * 0.07f, _ => green, 14, detail: 6);
                }
                else if (style == 3)
                    for (int n = 0; n < 3; n++)
                        m.Tube(foot, foot + (way + Way() * (n * 0.35f)).normalized * (tall * (1f - n * 0.25f)), tall * 0.13f, tall * 0.1f, Rgb(140, 202, 242), 6, caps: false);
                else
                    Rock(m.With(ToyFinish.Matte, 0.005f), foot, way, tall * Roll(0.18f, 0.42f), style == 4 ? Rgb(62, 52, 56) : style == 2 ? Rgb(196, 146, 94) : Rgb(156, 156, 166), i * 3.1f);
            }
            return m;
        }

        public static ToyMesh Lane(float wide, float gutter, float length, float deep)
        {
            const int boards = 21;
            float end = length + deep, start = -1.4f, board = wide / boards, half = wide * 0.5f;
            ToyMesh m = new ToyMesh().Plain().With(ToyFinish.Gloss, 0f).Ramp(Rgb(120, 78, 40), Rgb(204, 148, 84), Rgb(228, 180, 114), Rgb(246, 210, 150));
            int rows = Mathf.CeilToInt((end - start) / 0.16f);
            float[] edges = { 0f, 0.05f, 0.35f, 0.65f, 0.95f };
            m.Sheet(boards * 5, rows, (column, row) => (V(column / 5 * board + edges[column % 5] * board - half, 0f, Mathf.Lerp(start, end, row / (float)rows)), (Vector3.up + V(0f, 0f, -0.25f)).normalized), (column, row) =>
            {
                int which = column / 5, cut = (row + which * 17) / 23;
                float seam = column % 5 == 0 || (row + which * 17) % 23 == 0 ? 0.42f : 0f;
                return ToyMesh.Part(0.5f + Hash(which, cut, 5) * 0.34f + (Clouds(V(column * 1.3f, row * 0.18f, cut * 3f), 2) - 0.5f) * 0.42f - seam);
            });
            Color32 side = Rgb(92, 52, 32), dim = Rgb(46, 48, 58), lineColor = Rgb(40, 32, 34), mark = Rgb(116, 58, 30);
            foreach (float way in new[] { -1f, 1f })
            {
                float middle = way * (half + gutter * 0.5f);
                m.With(ToyFinish.Gloss).Sheet(14, 24, (column, row) =>
                {
                    float angle = Mathf.PI * (1f + column / 14f);
                    return (V(middle + Mathf.Cos(angle) * gutter * 0.5f, Mathf.Sin(angle) * 0.055f, Mathf.Lerp(0f, end, row / 24f)), V(-Mathf.Cos(angle) * 0.55f, 1f, 0f));
                }, (column, row) => dim);
                float outer = way * (half + gutter + 0.03f);
                m.With(ToyFinish.Gloss, 0.004f).Block(V(outer, 0.0f, end * 0.5f), V(0.06f, 0.1f, end), 0.018f, side).Block(V(outer, 0.3f, length + deep * 0.5f - 0.15f), V(0.06f, 0.6f, deep + 0.3f), 0.02f, side);
                m.With(ToyFinish.Matte, 0f);
                for (int i = 0; i < 4; i++)
                {
                    float x = way * (0.11f + i * 0.11f), z = length * 0.33f - i * 0.14f;
                    m.At(V(x, 0.0012f, z), V(90f, 0f, 0f)).Board(ToyMesh.Round(5, true, P(-0.02f, 0.004f), P(0f, 0.016f), P(0.02f, 0.004f), P(0.006f, 0.08f), P(0f, 0.13f), P(-0.006f, 0.08f)), 0.002f, 0.0004f, mark).At(Vector3.zero);
                    for (int n = 0; n < 2; n++)
                        m.Turned(V(x, 0f, length * 0.11f + n * 0.35f), Vector3.up, mark, 0f, P(0.0105f, 0.0016f), P(0f, 0.0018f));
                }
            }
            for (int i = -1; i < 2; i++)
                m.Turned(V(i * 0.2f, 0f, -0.9f), Vector3.up, mark, 0f, P(0.012f, 0.0016f), P(0f, 0.0018f));
            m.With(ToyFinish.Satin).Block(V(0f, 0.0006f, 0f), V(wide, 0.004f, 0.03f), 0.0015f, lineColor);
            // Where the pins stand: a dark back, and a board above it with pins and stars on it
            float all = wide + gutter * 2f + 0.12f;
            m.With(ToyFinish.Matte, 0.005f).Block(V(0f, 0.34f, end + 0.3f), V(all, 0.8f, 0.05f), 0.015f, Rgb(34, 34, 44));
            m.With(ToyFinish.Gloss, 0.006f).Block(V(0f, 0.72f, length - 0.1f), V(all + 0.04f, 0.36f, 0.08f), 0.035f, Rgb(30, 62, 158)).With(ToyFinish.Gloss, 0f).Block(V(0f, 0.72f, length - 0.137f), V(all - 0.1f, 0.25f, 0.016f), 0.007f, Rgb(46, 104, 224));
            for (int i = -2; i < 3; i++)
            {
                Vector2[] pin = ToyMesh.Round(5, true, P(-0.017f, -0.095f), P(0.017f, -0.095f), P(0.037f, -0.035f), P(0.026f, 0.018f), P(0.014f, 0.046f), P(0.019f, 0.078f), P(0f, 0.1f), P(-0.019f, 0.078f), P(-0.014f, 0.046f), P(-0.026f, 0.018f), P(-0.037f, -0.035f));
                m.At(V(i * all * 0.17f, 0.72f, length - 0.148f), V(0f, 0f, i * -7f)).With(ToyFinish.Gloss, 0.003f).Board(pin, 0.012f, 0.005f, white).With(ToyFinish.Gloss, 0f).Block(V(0f, 0.047f, -0.0045f), V(0.03f, 0.008f, 0.005f), 0.002f, red, steps: 2).At(Vector3.zero);
            }
            for (int i = 0; i < 9; i++)
                m.With(ToyFinish.Gloss, 0f).Orb(V((i - 4f) * all * 0.11f, 0.565f, length - 0.137f), Vector3.one * 0.014f, i % 2 == 0 ? yellow : white, 10, 16, true);
            return m;
        }

        /// <summary>Two rails and a floor the blocks of Rhythm Blades come along.</summary>
        public static ToyMesh RhythmTrack(float floor, float from, float to, Color32 left, Color32 right)
        {
            float middle = (from + to) * 0.5f, length = to - from;
            ToyMesh m = new ToyMesh().Plain().With(ToyFinish.Satin, 0.004f).Block(V(0f, floor - 0.035f, middle), V(1.42f, 0.05f, length + 0.44f), 0.02f, Rgb(28, 30, 40));
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -0.67f : 0.67f;
                m.With(ToyFinish.Metal, 0.003f).Turned(V(x, floor - 0.006f, from - 0.18f), Vector3.forward, iron, 0.006f, P(0f, 0f), P(0.03f, 0f), P(0.03f, 0.05f), P(0.02f, 0.054f), P(0.02f, length + 0.3f), P(0.03f, length + 0.306f), P(0.03f, length + 0.36f), P(0f, length + 0.36f));
                m.With(ToyFinish.Gloss, 0f).Turned(V(x, floor + 0.0005f, from - 0.12f), Vector3.forward, _ => i == 0 ? left : right, 0f, new[] { P(0.0175f, 0f), P(0.0175f, length + 0.24f) }, 20, true);
            }
            m.With(ToyFinish.Satin, 0f);
            for (int i = 1; i < 4; i++)
                m.Block(V((i - 2) * 0.3f, floor - 0.009f, middle), V(0.009f, 0.005f, length), 0.002f, Rgb(84, 92, 114), steps: 2);
            for (int i = 1; i < 14; i++)
                m.Block(V(0f, floor - 0.0095f, from + length * i / 14f), V(1.24f, 0.004f, 0.014f), 0.0018f, Rgb(52, 57, 74), steps: 2);
            return m.Block(V(0f, floor - 0.004f, from), V(1.28f, 0.014f, 0.034f), 0.006f, Rgb(210, 222, 255), glow: true);
        }
    }
}
