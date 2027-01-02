/*
 * ii's Stupid Menu  Modules/Classes/Pets/RyoOhki.cs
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

using UnityEngine;
using static iiMenu.Modules.Classes.Pets.Pixiu;

namespace iiMenu.Modules.Classes.Pets
{
    /// <summary>Ryo-Ohki from Tenchi Muyo, a cabbit. She hops, and her ears work like wings.</summary>
    public sealed class RyoOhki : FourLegPet
    {
        private readonly Transform[] ears = new Transform[2];

        public RyoOhki(Transform holder) : base(holder) { }

        protected override Vector3 Neck => V(0f, 0.166f, 0.048f);
        protected override Vector3 HeadAt => V(0f, 0.048f, 0.022f);
        protected override Vector3 TailAt => V(0f, 0.148f, -0.112f);
        protected override Vector3 FrontLegAt => V(0.025f, 0.084f, 0.036f);
        protected override Vector3 BackLegAt => V(0.031f, 0.084f, -0.07f);
        protected override Vector3 Hips => V(0f, 0.09f, -0.074f);
        protected override float SitDrop => 0.03f;
        protected override float SleepDrop => 0.05f;

        private static readonly Color fur = C(116, 100, 90), shade = C(70, 56, 54), cream = C(248, 234, 212), pink = C(248, 192, 202), white = C(253, 247, 238), ink = C(38, 26, 28);

        private static Color Coat(Vector3 normal) => Over(fur, shade, Mathf.Clamp01((-normal.y - 0.3f) * 5f));

        protected override Part[] Sculpt()
        {
            Part skullPart = new Part { name = "Head", columns = 84, rows = 56, size = 512, line = ink, faceFront = 0.005f, faceTop = 0.045f };
            skullPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.004f, -0.002f), V(0.056f, 0.051f, 0.05f));
                d = Join(d, Oval(Mirror(p), V(0.022f, -0.022f, 0.006f), V(0.036f, 0.03f, 0.042f)), 0.026f);
                d = Join(d, Oval(p, V(0f, -0.022f, 0.043f), V(0.014f, 0.011f, 0.011f)), 0.014f);
                return Join(d, Oval(p, V(0f, 0.0335f, 0.037f), V(0.0052f, 0.0085f, 0.005f)), 0.002f);
            };
            Vector3 eyeWay = V(0.028f, 0.002f, 0.05f).normalized, eyeAt = Vector3.zero;
            for (int i = 0; i < 200 && skullPart.shape(eyeAt) < 0f; i++)
                eyeAt += eyeWay * 0.0005f;
            Vector3 across = Vector3.Cross(Vector3.up, V(0.3f, 0f, 1f).normalized).normalized;
            skullPart.paint = (p, n) =>
            {
                Color color = Coat(n);
                if (p.z < 0f)
                    return color;
                float gem = Ring(p.x, p.y, 0f, 0.0335f, 0.0056f, 0.0092f);
                color = Over(color, Color.Lerp(C(226, 34, 48), C(122, 12, 30), Mathf.Clamp01((0.036f - p.y) * 90f)), Fill(gem));
                color = Over(color, C(255, 196, 200), Fill(Ring(p.x, p.y, 0.0014f, 0.038f, 0.0016f, 0.0024f)));
                color = Over(color, ink, Fill(Mathf.Abs(gem) - 0.0007f));
                return Over(color, C(214, 140, 176), Fill(Ring(p.x, p.y, 0f, -0.0165f, 0.0044f, 0.003f)));
            };
            skullPart.face = (p, look, color) =>
            {
                Vector3 at = Mirror(p) - eyeAt;
                float x = Vector3.Dot(at, across), y = at.y, side = Mathf.Abs(p.x);
                if (look == 0)
                {
                    float eye = Ring(x, y, 0f, 0f, 0.0125f, 0.0135f);
                    Color iris = Color.Lerp(C(250, 198, 66), C(176, 92, 24), Mathf.Clamp01(y * 60f + 0.45f));
                    iris = Over(iris, C(48, 24, 20), Fill(Ring(x, y, 0f, 0.001f, 0.0058f, 0.0082f)));
                    iris = Over(iris, Color.white, Fill(Ring(p.x < 0f ? -x : x, y, 0.0038f, 0.0055f, 0.0042f, 0.0044f)));
                    color = Over(color, iris, Fill(eye));
                    color = Over(color, ink, Fill(Mathf.Abs(eye) - (y > 0.002f ? 0.0017f : 0.0008f)));
                    color = Over(color, ink, Fill(Mathf.Min(Stroke(x, y, 0.011f, 0.007f, 0.018f, 0.011f, 0.0011f, 0.0003f), Stroke(x, y, 0.0125f, 0.003f, 0.019f, 0.005f, 0.001f, 0.0003f))));
                }
                else
                    color = Over(color, ink, Fill(look == 1 ? Arc(x, y, 0f, 0.006f, 0.0125f, 205f, 335f, 0.0016f) : Arc(x, y, 0f, -0.009f, 0.0145f, 25f, 155f, 0.0019f)));
                if (look == 2)
                {
                    float mouth = Mathf.Max(Ring(side, p.y, 0f, -0.0245f, 0.0115f, 0.0215f), p.y + 0.0245f - side * 0.2f);
                    color = Over(color, C(238, 96, 108), Fill(mouth));
                    color = Over(color, Color.white, Fill(Stroke(side, p.y, 0.0075f, -0.0235f, 0.0068f, -0.0285f, 0.0018f, 0.0003f)));
                    color = Over(color, ink, Fill(Mathf.Abs(mouth) - 0.0009f));
                }
                return Over(color, ink, Fill(Arc(side, p.y, 0.0058f, -0.0225f, 0.0058f, 185f, 345f, 0.0009f)));
            };
            foreach (int side in new[] { 1, -1 })
                for (int i = 0; i < 4; i++)
                    skullPart.tufts.Add((V(side * (0.053f - i * i * 0.0035f), -0.008f - i * 0.0125f, 0.008f), V(side, -0.5f - i * 0.5f, -0.1f), 0.019f, 0.0085f));
            for (int i = -1; i < 2; i++)
                skullPart.tufts.Add((V(i * 0.013f, 0.052f, 0.006f), V(i * 0.5f, 1f, -0.5f), 0.016f, 0.007f));

            Vector2[] rim =
            {
                new Vector2(-6f, 6f), new Vector2(24f, 27f), new Vector2(60f, 44f), new Vector2(98f, 55f), new Vector2(136f, 60f), new Vector2(152f, 57f), new Vector2(142f, 47f), new Vector2(128f, 30f),
                new Vector2(108f, 8f), new Vector2(84f, -14f), new Vector2(58f, -30f), new Vector2(30f, -32f), new Vector2(6f, -20f), new Vector2(-6f, -6f)
            };
            Part ear = new Part { name = "Ear", columns = rim.Length * 4, rows = 10, size = 192, line = ink };
            ear.surface = (u, v) =>
            {
                float at = Mathf.Repeat(u, 1f) * rim.Length, turn = v * Mathf.PI;
                int i = (int)at % rim.Length;
                Vector2 middle = new Vector2(62f, 14f), edge = Vector2.Lerp(rim[i], rim[(i + 1) % rim.Length], at - (int)at) - middle, flat = (middle + edge * Mathf.Sin(turn)) * 0.00108f;
                edge.Normalize();
                return (V(flat.x, flat.y, Mathf.Cos(turn) * -0.0035f - flat.x * flat.x * 1.4f), V(edge.x * Mathf.Sin(turn), edge.y * Mathf.Sin(turn), -Mathf.Cos(turn)).normalized);
            };
            ear.paint = (p, n) =>
            {
                if (n.z < 0f)
                    return fur;
                float x = p.x * 1000f, y = p.y * 1000f, top = Mathf.Min(6f + x * 0.62f, 26f + x * 0.27f);
                Color color = Over(pink, C(226, 156, 172), Mathf.Clamp01((30f - x) / 40f));
                return Over(color, fur, Mathf.Clamp01(y - top + 7f));
            };

            Part fluff = new Part { name = "Fluff", center = V(0.008f, -0.006f, 0.006f), columns = 16, rows = 12, size = 64, line = C(150, 120, 104), paint = (p, n) => cream };
            fluff.shape = p => Oval(p, V(0.008f, -0.006f, 0.006f), V(0.016f, 0.02f, 0.007f));
            (float x, float y, float turn, float length)[] locks = { (0.016f, 0.01f, 9f, 0.108f), (0.02f, 0.002f, -8f, 0.12f), (0.02f, -0.007f, -26f, 0.116f), (0.016f, -0.015f, -44f, 0.104f), (0.009f, -0.021f, -62f, 0.09f), (0.002f, -0.024f, -80f, 0.066f), (0.01f, 0.014f, 25f, 0.07f) };
            foreach ((float x, float y, float turn, float length) in locks)
                fluff.tufts.Add((V(x, y, 0.009f), V(Mathf.Cos(turn * Mathf.Deg2Rad), Mathf.Sin(turn * Mathf.Deg2Rad), 0.02f), length, 0.0185f));

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.12f, -0.02f), columns = 52, rows = 36, size = 192, line = ink };
            bodyPart.shape = p =>
            {
                float d = Join(Oval(p, V(0f, 0.118f, -0.064f), V(0.047f, 0.046f, 0.054f)), Oval(p, V(0f, 0.122f, 0.014f), V(0.041f, 0.046f, 0.05f)), 0.05f);
                return Join(d, Limb(p, V(0f, 0.13f, 0.024f), V(0f, 0.176f, 0.05f), 0.033f, 0.028f), 0.03f);
            };
            bodyPart.paint = (p, n) => Over(Coat(n), C(166, 40, 46), Fill(Mathf.Abs(p.y - 0.158f + (p.z - 0.04f) * 0.55f) - 0.003f));
            for (int i = 0; i < 7; i++)
            {
                float turn = Mathf.Lerp(-1.5f, 1.5f, i / 6f), s = Mathf.Sin(turn), c = Mathf.Cos(turn);
                bodyPart.tufts.Add((V(s * 0.041f, 0.136f - c * 0.012f, 0.018f + c * 0.043f), V(s * 0.6f, -1f, c * 0.2f), 0.024f, 0.0125f));
            }
            foreach (int side in new[] { 1, -1 })
                for (int i = 0; i < 3; i++)
                    bodyPart.tufts.Add((V(side * 0.043f, 0.118f - i * 0.004f, -0.045f - i * 0.022f), V(side * 0.5f, -0.6f, -1f), 0.022f, 0.011f));

            Part tailPart = new Part { name = "Tail", center = V(0f, 0.036f, -0.018f), columns = 28, rows = 20, size = 64, line = ink, paint = (p, n) => Coat(n) };
            tailPart.shape = p => Join(Oval(p, V(0f, 0.038f, -0.018f), V(0.026f, 0.032f, 0.027f)), Limb(p, V(0f, -0.006f, 0.012f), V(0f, 0.02f, -0.012f), 0.014f, 0.018f), 0.014f);
            for (int i = 0; i < 12; i++)
            {
                float turn = i * 2.399963f, up = 1f - i / 11f * 1.3f, wide = Mathf.Sqrt(1f - up * up);
                Vector3 way = V(Mathf.Cos(turn) * wide, up, Mathf.Sin(turn) * wide);
                tailPart.tufts.Add((V(way.x * 0.025f, 0.038f + way.y * 0.03f, -0.018f + way.z * 0.026f), way + V(0f, 0.35f, 0f), 0.018f, 0.0105f));
            }

            Part Leg(bool front)
            {
                Part leg = new Part { name = "Leg", center = V(0f, -0.038f, 0f), columns = 26, rows = 20, size = 96, line = ink };
                leg.shape = p => Join(front ? Limb(p, Vector3.zero, V(0f, -0.064f, 0f), 0.02f, 0.012f) : Join(Oval(p, V(0f, -0.006f, 0f), V(0.024f, 0.034f, 0.032f)), Limb(p, V(0f, -0.02f, -0.004f), V(0f, -0.064f, 0f), 0.018f, 0.0125f), 0.012f), Oval(p, V(0f, -0.075f, front ? 0.006f : 0.012f), V(0.0155f, 0.0105f, front ? 0.02f : 0.029f)), 0.01f);
                leg.paint = (p, n) =>
                {
                    Color color = Over(Coat(n), white, Fill(p.y + 0.058f + (Mathf.Abs(Mathf.Repeat(Mathf.Atan2(p.x, p.z) * 1.6f, 1f) - 0.5f) - 0.25f) * 0.008f));
                    if (p.z > 0.014f && p.y < -0.066f)
                        foreach (float x in new[] { -0.005f, 0.005f })
                            color = Over(color, ink, Fill(Stroke(p.x, p.y, x, -0.07f, x, -0.082f, 0.0005f, 0.0009f)));
                    return color;
                };
                return leg;
            }

            Part whiskers = new Part { name = "Whiskers", center = V(0.028f, -0.022f, 0.036f), columns = 8, rows = 6, size = 16, line = ink, paint = (p, n) => white };
            whiskers.shape = p => (p - V(0.028f, -0.022f, 0.036f)).magnitude - 0.004f;
            for (int i = 0; i < 3; i++)
                whiskers.tufts.Add((V(0.038f, -0.015f - i * 0.006f, 0.034f), V(1f, 0.3f - i * 0.28f, 0.25f), 0.062f, 0.0011f));
            for (int i = 0; i < 2; i++)
                whiskers.tufts.Add((V(0.014f + i * 0.008f, 0.03f, 0.035f), V(0.25f + i * 0.25f, 1f, 0.25f), 0.036f, 0.0009f));

            return new[] { skullPart, bodyPart, tailPart, Leg(true), Leg(false), ear, fluff, whiskers };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                ears[i] = Joint("Ear", skull, V(side * 0.038f, 0.026f, -0.006f));
                Transform hairs = Joint("Whiskers", skull, Vector3.zero);
                ears[i].localScale = hairs.localScale = V(side, 1f, 1f);
                Add(parts[5], ears[i]);
                Add(parts[6], ears[i]);
                Add(parts[7], hairs);
                hairs.GetChild(0).gameObject.SetActive(false);
            }
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            float jump = Mathf.Abs(Mathf.Sin(stride * 0.5f)) * walk;
            body.localPosition += V(0f, jump * 0.05f, 0f);
            for (int i = 0; i < 4; i++)
                if (held <= 0f && walk > 0f)
                    legs[i].localRotation = Quaternion.Euler((i < 2 ? -1f : 1f) * jump * 55f, 0f, 0f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, flap = happy || run > 0.2f ? Mathf.Sin(age * 16f) * 22f : Mathf.Sin(age * 1.8f) * 3f;
                ears[i].localRotation = Quaternion.Euler(0f, side * (10f + sleep * 20f), side * (flap - 6f - sleep * 38f - held * 24f - sit * 8f));
            }
        }
    }
}
