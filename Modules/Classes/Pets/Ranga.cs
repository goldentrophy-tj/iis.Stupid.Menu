/*
 * ii's Stupid Menu  Modules/Classes/Pets/Ranga.cs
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
    /// <summary>Ranga, the tempest wolf from That Time I Got Reincarnated as a Slime, with one horn.</summary>
    public sealed class Ranga : FourLegPet
    {
        private readonly Transform[] ears = new Transform[2];
        private float bow;

        public Ranga(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        public override Vector3 Ribs => V(0f, 0.135f, 0.005f);
        public override Vector3 ScruffPoint => V(0f, 0.3f, -0.01f);
        protected override Vector3 Hips => V(0f, 0.14f, -0.115f);
        protected override Vector3 Neck => V(0f, 0.222f, 0.06f);
        protected override Vector3 HeadAt => V(0f, 0.042f, 0.042f);
        protected override Vector3 TailAt => V(0f, 0.19f, -0.172f);
        protected override Vector3 FrontLegAt => V(0.036f, 0.135f, 0.04f);
        protected override Vector3 BackLegAt => V(0.036f, 0.135f, -0.131f);
        protected override float SitDrop => 0.056f;
        protected override float SleepDrop => 0.088f;
        protected override float Wag => happy ? 34f : 13f;

        protected override Part[] Sculpt()
        {
            Color fur = C(88, 96, 128), deep = C(44, 48, 70), white = C(228, 229, 241), gray = C(152, 154, 178), star = C(30, 56, 112), line = C(26, 27, 40);

            Color Coat(Vector3 n) => Over(fur, deep, Mathf.Clamp01(-n.y * 1.5f - 0.1f));
            Color Pale(Vector3 n) => Over(white, gray, Mathf.Clamp01(-n.y * 1.3f - 0.25f) * 0.9f);
            float Zigzag(float x) => Mathf.Abs(Mathf.Repeat(x, 1f) - 0.5f) * 2f;

            Part headPart = new Part { name = "Head", columns = 80, rows = 56, size = 512, line = line, faceFront = 0.015f, faceTop = 0.05f };
            headPart.shape = p =>
            {
                Vector3 m = Mirror(p);
                float d = Oval(p, V(0f, 0.014f, -0.008f), V(0.07f, 0.064f, 0.064f));
                d = Join(d, Oval(m, V(0.042f, -0.014f, -0.002f), V(0.034f, 0.042f, 0.046f)), 0.025f);
                d = Join(d, Limb(p, V(0f, -0.024f, 0.035f), V(0f, -0.041f, 0.087f), 0.037f, 0.0205f), 0.022f);
                return Join(d, Oval(p, V(0f, -0.033f, 0.106f), V(0.0115f, 0.0092f, 0.0085f)), 0.004f);
            };
            headPart.paint = (p, n) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                Color color = Coat(n);
                if (p.z < 0f)
                    return color;
                float jag = Zigzag(Mathf.Atan2(y + 0.02f, x) * 4.5f) * 0.006f;
                float mask = Mathf.Min(Ring(x, y, 0.044f, -0.014f, 0.029f, 0.029f), Ring(x, y, 0f, -0.045f, 0.05f, 0.04f)) + jag;
                mask = Mathf.Max(mask, 0.0135f - x * 0.75f + y);
                color = Over(color, Pale(n), Fill(mask));

                float mark = Mathf.Min(Mathf.Max(x - (0.09f - y) * 0.42f, 0.03f + x * -0.45f - y), Mathf.Max(y - 0.056f + x * 0.28f, 0.036f + x * 0.1f - y));
                mark = Mathf.Max(mark, y - 0.085f);
                mark = Mathf.Min(mark, Stroke(x, y, 0.0225f, 0.039f, 0.034f, 0.013f, 0.0075f, 0.0045f));
                return Over(color, star, Fill(mark));
            };
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y, ex = 0.0345f, ey = 0.004f;
                Color ink = C(20, 18, 26);
                if (look < 2)
                    color = Over(color, star, Fill(Stroke(x, y, ex + 0.002f, ey - 0.006f, ex + 0.0045f, ey - 0.024f, 0.0042f, 0.0004f)));
                if (look == 0)
                {
                    float lid = ey + 0.0065f + (x - ex) * 0.17f, eye = Mathf.Max(Ring(x, y, ex, ey, 0.0118f, 0.0108f), y - lid);
                    color = Over(color, ink, Fill(eye - 0.0018f));
                    Color iris = Color.Lerp(C(255, 226, 96), C(236, 160, 34), Mathf.Clamp01((y - ey) * 55f + 0.5f));
                    iris = Over(iris, ink, Fill(Ring(x, y, ex - 0.001f, ey, 0.0034f, 0.0058f)));
                    iris = Over(iris, Color.white, Fill(Ring(p.x, y, (p.x < 0f ? -ex : ex) + 0.0035f, ey + 0.0028f, 0.0023f, 0.0023f)));
                    color = Over(color, iris, Fill(eye));
                    color = Over(color, ink, Fill(Stroke(x, y, ex - 0.0135f, lid - (x - ex) * 0.17f - 0.0022f, ex + 0.0125f, ey + 0.0088f, 0.0009f, 0.0017f)));
                }
                else
                    color = Over(color, ink, Fill(look == 1 ? Arc(x, y, ex, ey + 0.009f, 0.0145f, 215f, 325f, 0.0019f) : Arc(x, y, ex, ey - 0.0125f, 0.0135f, 20f, 160f, 0.0028f)));

                if (p.z < 0.05f)
                    return color;
                if (look == 2)
                {
                    float mouth = Mathf.Max(Ring(x, y, 0f, -0.047f, 0.0145f, 0.0125f), y + 0.047f - x * 0.2f);
                    color = Over(color, C(120, 36, 48), Fill(mouth));
                    color = Over(color, C(232, 116, 122), Fill(Mathf.Max(mouth, Ring(x, y, 0f, -0.059f, 0.0085f, 0.0085f))));
                    color = Over(color, Color.white, Fill(Stroke(x, y, 0.0095f, -0.0455f, 0.009f, -0.0515f, 0.0018f, 0.0003f)));
                    color = Over(color, ink, Fill(Mathf.Abs(mouth) - 0.0008f));
                }
                else
                    color = Over(color, ink, Fill(Mathf.Min(Stroke(x, y, 0f, -0.0465f, 0.009f, -0.0495f, 0.0009f, 0.0009f), Stroke(x, y, 0.009f, -0.0495f, 0.021f, -0.041f, 0.0009f, 0.0014f))));
                float nose = Ring(x, y, 0f, -0.0325f - x * x * 20f, 0.0112f, 0.0082f);
                color = Over(color, C(52, 42, 48), Fill(Mathf.Max(nose, 0.092f - p.z)));
                return Over(color, C(128, 118, 128), Fill(Ring(x, y, 0.003f, -0.0285f, 0.0036f, 0.0014f)) * 0.8f);
            };
            foreach (int side in new[] { 1, -1 })
            {
                headPart.tufts.Add((V(side * 0.067f, 0.01f, -0.018f), V(side * 0.7f, -0.2f, -1f), 0.032f, 0.014f));
                headPart.tufts.Add((V(side * 0.071f, -0.012f, -0.015f), V(side * 0.7f, -0.45f, -0.9f), 0.034f, 0.015f));
                headPart.tufts.Add((V(side * 0.066f, -0.032f, -0.013f), V(side * 0.55f, -0.75f, -0.7f), 0.032f, 0.015f));
                headPart.tufts.Add((V(side * 0.052f, -0.047f, -0.01f), V(side * 0.3f, -1f, -0.6f), 0.026f, 0.014f));
            }

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.17f, -0.065f), columns = 44, rows = 32, size = 192, line = line, paint = (p, n) => Coat(n) };
            bodyPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.17f, -0.11f), V(0.052f, 0.05f, 0.083f));
                d = Join(d, Oval(p, V(0f, 0.178f, 0f), V(0.048f, 0.054f, 0.06f)), 0.03f);
                return Join(d, Oval(Mirror(p), V(0.034f, 0.145f, -0.131f), V(0.034f, 0.045f, 0.042f)), 0.022f);
            };

            Vector3 middle = V(0f, 0.218f, 0.006f), wide = V(0.086f, 0.094f, 0.08f);
            Part manePart = new Part { name = "Mane", center = middle, columns = 44, rows = 32, size = 256, line = line, shape = p => Oval(p, middle, wide) };
            manePart.paint = (p, n) =>
            {
                float turn = Mathf.Atan2(p.x, p.y - middle.y), lock1 = Zigzag(turn * 2.2f + 0.3f), along = (p.z + 0.05f) / 0.1f;
                Color color = Pale(n);
                return Over(color, gray, Fill((Mathf.Abs(along - 0.45f + lock1 * 0.35f) - 0.09f * lock1) * 0.02f) * 0.55f);
            };
            void Ruff(int count, float shift, float depth, float length, float back)
            {
                float round = Mathf.Sqrt(1f - depth * depth);
                for (int i = 0; i < count; i++)
                {
                    float turn = (i + shift) / count * Mathf.PI * 2f;
                    Vector3 way = V(Mathf.Sin(turn), Mathf.Cos(turn), 0f);
                    manePart.tufts.Add((middle + V(way.x * wide.x * round, way.y * wide.y * round, wide.z * depth), way * 0.62f + V(0f, -0.12f, -back), length, 0.026f));
                }
            }
            Ruff(11, 0f, -0.72f, 0.05f, 1f);
            Ruff(13, 0.5f, -0.2f, 0.048f, 0.8f);
            for (int i = 0; i < 9; i++)
            {
                bool low = i < 5;
                float turn = (i - (low ? 2f : 6.5f)) * 0.42f, drop = low ? 0.03f : 0.002f;
                manePart.tufts.Add((middle + V(Mathf.Sin(turn) * wide.x * 0.86f, -drop - Mathf.Cos(turn) * 0.024f, Mathf.Cos(turn) * wide.z * (low ? 0.82f : 0.92f)), V(Mathf.Sin(turn) * 0.3f, -1f, 0.1f), 0.046f, 0.026f));
            }

            Vector3 Spine(float t)
            {
                float s = 1f - t;
                return V(0f, -0.018f, -0.004f) * (s * s * s) + V(0f, 0.06f, 0.034f) * (3f * s * s * t) + V(0f, 0.12f, -0.012f) * (3f * s * t * t) + V(0f, 0.185f, 0.03f) * (t * t * t);
            }
            float Bush(float t) => 0.011f + 0.026f * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.8f)) * (0.6f + t * 0.6f);
            Part tailPart = new Part { name = "Tail", center = V(0f, 0.1f, 0.012f), columns = 24, rows = 32, size = 128, line = line, shape = p => Limb(p, V(0f, 0.02f, 0.012f), V(0f, 0.17f, 0.018f), 0.03f, 0.02f) };
            tailPart.surface = (u, v) =>
            {
                float along = Mathf.Min(v / 0.94f, 1f), end = Mathf.Clamp01((v - 0.94f) / 0.06f) * Mathf.PI * 0.5f;
                Vector3 way = (Spine(along + 0.01f) - Spine(along - 0.01f)).normalized, up = Vector3.Cross(way, Vector3.right);
                Vector3 round = Vector3.right * Mathf.Sin(u * Mathf.PI * 2f) + up * Mathf.Cos(u * Mathf.PI * 2f), normal = round * Mathf.Cos(end) + way * Mathf.Sin(end);
                return (Spine(along) + normal * Bush(along), normal);
            };
            tailPart.paint = (p, n) => Over(Coat(n), Pale(n), Fill(0.115f + Zigzag(Mathf.Atan2(p.x, p.z - 0.01f) * 0.955f) * 0.02f - p.y));
            for (int i = 0; i < 6; i++)
            {
                float turn = i * Mathf.PI / 3f, t = i % 2 == 0 ? 0.84f : 0.72f;
                Vector3 outward = V(Mathf.Sin(turn), 0f, Mathf.Cos(turn));
                tailPart.tufts.Add((Spine(t) + outward * (Bush(t) * 0.85f), outward * 0.4f + V(0f, 1f, 0.2f), 0.045f, 0.019f));
            }
            tailPart.tufts.Add((Spine(0.96f), V(0f, 1f, 0.45f), 0.045f, 0.015f));

            Part Leg(bool front)
            {
                Vector3 knee = front ? V(0f, -0.05f, 0f) : V(0f, -0.058f, -0.012f), foot = V(0f, -0.118f, front ? 0f : -0.008f);
                Part leg = new Part { name = "Leg", center = V(0f, -0.088f, front ? 0.003f : -0.005f), columns = 24, rows = 28, size = 384, line = line };
                leg.shape = p =>
                {
                    float d = Join(Limb(p, V(0f, 0f, 0f), knee, front ? 0.028f : 0.034f, 0.0212f), Limb(p, knee, foot, 0.0208f, 0.0188f), 0.008f);
                    return Join(d, Oval(p, V(0f, -0.124f, 0.009f), V(0.0215f, 0.012f, 0.026f)), 0.006f);
                };
                leg.paint = (p, n) =>
                {
                    if (Mathf.Abs(p.y + 0.0775f) < 0.0265f)
                    {
                        float band = Mathf.Repeat((p.y + 0.1075f + p.x * 0.12f) / 0.011f, 1f);
                        Color wrap = Over(C(182, 204, 164), C(112, 138, 102), Mathf.Clamp01(0.75f - band * 2f) + Mathf.Clamp01(-p.z * 40f) * 0.4f);
                        return Over(wrap, C(62, 82, 58), Fill(Mathf.Min((band - 0.1f) * 0.011f, 0.0257f - Mathf.Abs(p.y + 0.0775f))));
                    }
                    if (p.y > -0.08f)
                        return Coat(n);
                    Color color = Beans(Pale(n), C(84, 80, 100), p, n, 0.009f, 0.0215f, Paw.Dog);
                    if (p.z < 0.012f)
                        return color;
                    float toe = Mathf.Abs(Mathf.Repeat(p.x / 0.0105f + 0.5f, 1f) - 0.5f) * 0.0105f;
                    color = Over(color, line, Fill(Mathf.Max(0.0047f - toe, 0.018f - p.z)) * 0.8f);
                    return Over(color, C(112, 114, 132), Fill(Stroke(toe, p.y, 0f, -0.1225f, 0f, -0.131f, 0.0022f, 0.0006f)));
                };
                return leg;
            }

            Part earPart = new Part { name = "Ear", center = V(0f, 0.018f, 0f), columns = 16, rows = 16, size = 96, line = line };
            earPart.shape = p => Limb(V(p.x, p.y, p.z * 2f), V(0f, 0f, 0f), V(0.006f, 0.052f, 0f), 0.0235f, 0.0015f) * 0.6f;
            earPart.paint = (p, n) => n.z < 0.1f ? Coat(n) : Over(fur, Pale(n), Fill(Stroke(p.x, p.y, 0f, -0.006f, 0.0055f, 0.044f, 0.0185f, 0.0005f)));

            const float tall = 0.1f;
            Part hornPart = new Part { name = "Horn", columns = 12, rows = 40, size = 128, line = C(74, 54, 30) };
            hornPart.surface = (u, v) =>
            {
                float turn = u * Mathf.PI * 2f, ridge = Mathf.Repeat(v * 9f + u, 1f);
                Vector3 round = V(Mathf.Sin(turn), 0.12f, Mathf.Cos(turn));
                float thick = 0.0125f * (1f - v) * (1.08f - ridge * 0.16f);
                return (V(round.x * thick, v * tall, round.z * thick), round.normalized);
            };
            hornPart.paint = (p, n) =>
            {
                float ridge = Mathf.Repeat(p.y / tall * 9f + Mathf.Atan2(p.x, p.z) / (Mathf.PI * 2f), 1f);
                return Over(Over(C(234, 216, 166), C(168, 136, 80), Mathf.Clamp01(-n.x * 0.7f + 0.1f) + Mathf.Clamp01(ridge - 0.6f)), C(96, 70, 38), ridge > 0.9f ? 0.9f : 0f);
            };

            return new[] { headPart, bodyPart, tailPart, Leg(true), Leg(false), manePart, earPart, hornPart };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            Add(parts[5], chest);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                ears[i] = Joint("Ear", skull, V(side * 0.046f, 0.058f, -0.008f));
                ears[i].localScale = V(side, 1f, 1f);
                Add(parts[6], ears[i]);
            }
            Transform horn = Joint("Horn", skull, V(0f, 0.058f, 0.036f));
            horn.localRotation = Quaternion.Euler(37f, 0f, 0f);
            Add(parts[7], horn);
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            bow = Mathf.Lerp(bow, happy ? (1f - held) * (1f - run) * (1f - sit) * (1f - sleep) : 0f, 1f - Mathf.Exp(-9f * delta));
            body.localRotation *= Quaternion.Euler(bow * 18f, 0f, Mathf.Sin(age * 9f) * 4f * bow);
            head.localRotation = Quaternion.Euler(bow * -22f, 0f, 0f) * head.localRotation;
            float drop = Mathf.Lerp(Mathf.Lerp(-128f, -92f, run), -112f, Mathf.Max(sit, sleep)) + bow * 98f, wag = Mathf.Sin(age * (happy || run > 0.3f ? 9f : 2.2f)) * Wag * (1f - sleep);
            drop = Mathf.Lerp(drop - sit * SitTilt - swing * 5f, Mathf.Lerp(-124f, -96f, scruffed), held);
            tail.localRotation = Quaternion.Euler(drop, wag * (1f - bow), -wag * bow);
            for (int i = 0; i < 4; i++)
                legs[i].localRotation = Quaternion.Euler(bow * (i < 2 ? -67f : -18f), 0f, 0f) * legs[i].localRotation;
            for (int i = 0; i < 2; i++)
            {
                float twitch = Mathf.Max(0f, Mathf.Sin(age * 1.3f + i * 2.1f) - 0.93f) * Mathf.Sin(age * 40f) * 200f;
                ears[i].localRotation = Quaternion.Euler(-run * 22f - sleep * 18f, 0f, (i == 0 ? 1f : -1f) * (bow * 14f + sleep * 14f) + twitch);
            }
        }
    }
}
