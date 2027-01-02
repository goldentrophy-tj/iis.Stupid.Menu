/*
 * ii's Stupid Menu  Modules/Classes/Pets/Happy.cs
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
    /// <summary>Happy from Fairy Tail. He grows his wings when he is in a hurry or glad.</summary>
    public sealed class Happy : TwoLegPet
    {
        private readonly Transform[] ears = new Transform[2], wings = new Transform[2];
        private float fly;

        public Happy(Transform holder) : base(holder) { }

        protected override Vector3 Hips => V(0f, 0.05f, 0f);
        protected override Vector3 Neck => V(0f, 0.126f, 0f);
        protected override Vector3 HeadAt => V(0f, 0.064f, 0.004f);
        protected override Vector3 TailAt => V(0f, 0.052f, -0.026f);
        protected override Vector3 ArmAt => V(0.024f, 0.112f, 0f);
        protected override Vector3 LegAt => V(0.021f, 0.042f, 0f);
        protected override float SitDrop => 0.026f;
        protected override float ArmOut => 26f;

        private static readonly Color blue = C(105, 185, 213), deep = C(74, 144, 182), white = C(240, 245, 247), ink = C(18, 26, 38), green = C(104, 166, 84), leaf = C(70, 122, 62);

        private static Color Fur(Vector3 normal) => Over(blue, deep, Mathf.Clamp01((-normal.y - 0.35f) * 5f));

        private static Vector3 Along(Vector3[] spine, float along)
        {
            float at = Mathf.Clamp(along, 0f, 0.9999f) * (spine.Length - 1);
            int i = (int)at;
            float t = at - i;
            Vector3 a = spine[Mathf.Max(i - 1, 0)], b = spine[i], c = spine[i + 1], d = spine[Mathf.Min(i + 2, spine.Length - 1)];
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
        }

        protected override Part[] Sculpt()
        {
            Part skullPart = new Part { name = "Head", columns = 84, rows = 56, size = 512, line = ink, faceFront = 0.005f, faceTop = 0.06f };
            skullPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.004f, -0.002f), V(0.064f, 0.064f, 0.06f));
                return Join(d, Oval(Mirror(p), V(0.026f, -0.024f, 0.004f), V(0.043f, 0.04f, 0.05f)), 0.03f);
            };
            Vector3 eyeWay = V(0.036f, 0.001f, 0.05f).normalized, eyeAt = Vector3.zero;
            for (int i = 0; i < 200 && skullPart.shape(eyeAt) < 0f; i++)
                eyeAt += eyeWay * 0.0005f;
            Vector3 across = Vector3.Cross(Vector3.up, V(0.3f, 0f, 1f).normalized).normalized;
            skullPart.paint = (p, n) =>
            {
                Color color = Fur(n);
                if (p.z < 0f)
                    return color;
                float x = Mathf.Abs(p.x), y = p.y;
                color = Over(color, C(206, 238, 246), Fill(Ring(x, y, 0.0475f, -0.032f, 0.0075f, 0.0046f)));
                color = Over(color, ink, Fill(Stroke(x, y, 0.011f, 0.036f, 0.016f, 0.0375f, 0.0007f, 0.0005f)));
                return Over(color, C(92, 58, 50), Fill(Ring(x, y, 0f, -0.0225f, 0.0046f, 0.0031f)));
            };
            skullPart.face = (p, look, color) =>
            {
                Vector3 at = Mirror(p) - eyeAt;
                float x = Vector3.Dot(at, across), y = at.y, side = Mathf.Abs(p.x);
                if (look == 0)
                {
                    float eye = Ring(x, y, 0f, 0f, 0.024f, 0.0245f);
                    color = Over(color, C(250, 252, 253), Fill(eye));
                    color = Over(color, C(14, 14, 18), Fill(Ring(x, y, -0.001f, 0.0025f, 0.0132f, 0.014f)));
                    color = Over(color, ink, Fill(Mathf.Abs(eye) - 0.0009f));
                }
                else
                    color = Over(color, ink, Fill(look == 1 ? Arc(x, y, 0f, 0.008f, 0.019f, 205f, 335f, 0.0016f) : Arc(x, y, 0f, -0.012f, 0.02f, 25f, 155f, 0.0019f)));
                if (look != 1)
                {
                    float big = look == 2 ? 1.35f : 1f, mouth = Mathf.Max(Ring(side, p.y, 0f, -0.031f, 0.0105f * big, 0.0165f * big), p.y + 0.032f - side * 0.15f);
                    color = Over(color, C(236, 146, 150), Fill(mouth));
                    color = Over(color, ink, Fill(Mathf.Abs(mouth) - 0.0008f));
                }
                return Over(color, ink, Fill(Arc(side, p.y, 0.0085f, -0.0285f, 0.0085f, 185f, 350f, 0.0009f)));
            };

            Vector2 tip = new Vector2(0.063f, 0.106f), outside = new Vector2(0.066f, 0.02f), inside = new Vector2(0.018f, 0.054f);
            float Side(Vector2 at, Vector2 from, Vector2 to)
            {
                Vector2 way = (to - from).normalized;
                return Vector2.Dot(at - from, new Vector2(-way.y, way.x));
            }
            float Flat(Vector3 p) => Mathf.Max(Mathf.Max(Side(p, tip, outside), Side(p, inside, tip)), 0.026f - p.y);
            Part ear = new Part { name = "Ear", center = V(0.052f, 0.054f, 0f), columns = 28, rows = 18, size = 128, line = ink };
            ear.shape = p => -Join(-Flat(p) - 0.003f, Mathf.Lerp(0.012f, 0.004f, Mathf.InverseLerp(0.03f, 0.1f, p.y)) - Mathf.Abs(p.z), 0.006f);
            ear.paint = (p, n) =>
            {
                float inner = Flat(p) + 0.0085f;
                if (n.z < 0.1f || p.y < 0.034f)
                    return blue;
                Color color = Over(blue, C(238, 172, 180), Fill(inner));
                for (int i = 0; i < 4; i++)
                    color = Over(color, C(64, 48, 62), Fill(Stroke(p.x, p.y, 0.05f + i * 0.003f, 0.036f + i * 0.001f, 0.036f + i * 0.0075f, 0.052f + i * 0.0085f, 0.0008f, 0.0002f)) * Fill(inner));
                return color;
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.08f, 0f), columns = 40, rows = 32, size = 256, line = ink };
            bodyPart.shape = p => Join(Oval(p, V(0f, 0.062f, -0.002f), V(0.038f, 0.038f, 0.034f)), Oval(p, V(0f, 0.1f, 0f), V(0.027f, 0.038f, 0.026f)), 0.04f);
            bodyPart.paint = (p, n) => p.z < 0f ? Fur(n) : Over(Fur(n), white, Fill(Ring(p.x, p.y, 0f, 0.079f, 0.0265f, 0.036f)));

            Vector3[] spine = { V(0f, 0f, 0.01f), V(0f, -0.012f, -0.035f), V(0f, 0.012f, -0.085f), V(0f, 0.07f, -0.102f), V(0f, 0.13f, -0.092f), V(0f, 0.175f, -0.105f), V(0f, 0.186f, -0.14f) };
            Part tailPart = new Part { name = "Tail", columns = 12, rows = 40, size = 128, line = ink };
            tailPart.surface = (u, v) =>
            {
                Vector3 way = (Along(spine, v + 0.01f) - Along(spine, v - 0.01f)).normalized, up = Vector3.Cross(way, Vector3.right).normalized;
                Vector3 round = Vector3.right * Mathf.Sin(u * Mathf.PI * 2f) + up * Mathf.Cos(u * Mathf.PI * 2f);
                return (Along(spine, v) + round * (Mathf.Lerp(0.0085f, 0.0115f, v) * Mathf.Sqrt(Mathf.Clamp01((1f - v) * 14f))), round);
            };
            tailPart.paint = (p, n) => Over(Fur(n), white, Fill(0.152f - Mathf.Abs(Mathf.Repeat(Mathf.Atan2(n.x, n.z) * 1.6f, 1f) - 0.5f) * 0.014f - p.y));

            Part arm = new Part { name = "Arm", center = V(0f, -0.028f, 0f), columns = 20, rows = 16, size = 64, line = ink, paint = (p, n) => Fur(n) };
            arm.shape = p => Join(Limb(p, Vector3.zero, V(0f, -0.045f, 0f), 0.0085f, 0.009f), Oval(p, V(0f, -0.051f, 0.001f), V(0.0115f, 0.0115f, 0.011f)), 0.008f);

            Part leg = new Part { name = "Leg", center = V(0f, -0.022f, 0f), columns = 20, rows = 16, size = 96, line = ink };
            leg.shape = p => Join(Limb(p, Vector3.zero, V(0f, -0.03f, 0f), 0.0165f, 0.0115f), Oval(p, V(0f, -0.034f, 0.007f), V(0.0135f, 0.008f, 0.0195f)), 0.008f);
            leg.paint = (p, n) =>
            {
                Color color = Fur(n);
                if (p.z > 0.016f)
                    foreach (float x in new[] { -0.0045f, 0.0045f })
                        color = Over(color, ink, Fill(Stroke(p.x, p.y, x, -0.03f, x, -0.04f, 0.0004f, 0.0007f)));
                return color;
            };

            Part scarf = new Part { name = "Scarf", center = V(0f, 0.122f, 0.004f), columns = 32, rows = 16, size = 64, line = C(28, 50, 30) };
            scarf.shape = p => Join(Oval(p, V(0f, 0.124f, 0.001f), V(0.034f, 0.01f, 0.033f)), Oval(p, V(0f, 0.117f, 0.034f), V(0.0085f, 0.0075f, 0.0075f)), 0.004f);
            scarf.paint = (p, n) => Over(green, leaf, Mathf.Clamp01((-n.y - 0.2f) * 3f));
            foreach (int side in new[] { 1, -1 })
            {
                scarf.tufts.Add((V(side * 0.004f, 0.115f, 0.036f), V(side * 0.75f, -0.75f, 0.1f), 0.034f, 0.0095f));
                scarf.tufts.Add((V(side * 0.003f, 0.115f, 0.037f), V(side * 0.22f, -1f, 0.1f), 0.027f, 0.007f));
            }

            Part bundle = new Part { name = "Bundle", center = V(0f, 0.09f, -0.048f), columns = 28, rows = 20, size = 128, line = C(28, 50, 30) };
            bundle.shape = p => Join(Oval(p, V(0f, 0.086f, -0.05f), V(0.034f, 0.031f, 0.026f)), Limb(p, V(0f, 0.1f, -0.044f), V(0f, 0.124f, -0.034f), 0.015f, 0.007f), 0.016f);
            bundle.paint = (p, n) =>
            {
                Color color = Over(green, leaf, Mathf.Clamp01((-n.y - 0.1f) * 3f));
                for (int i = -2; i < 3; i++)
                    color = Over(color, leaf, Fill(Stroke(p.x, p.y, i * 0.003f, 0.119f, i * 0.0105f, 0.092f, 0.0009f, 0.0001f)));
                return color;
            };

            Vector2[] rim =
            {
                new Vector2(0f, 4f), new Vector2(22f, 26f), new Vector2(56f, 48f), new Vector2(92f, 62f), new Vector2(124f, 68f), new Vector2(112f, 50f), new Vector2(118f, 44f), new Vector2(101f, 34f),
                new Vector2(106f, 26f), new Vector2(88f, 19f), new Vector2(91f, 10f), new Vector2(72f, 6f), new Vector2(73f, -3f), new Vector2(54f, -3f), new Vector2(52f, -12f), new Vector2(34f, -7f), new Vector2(28f, -14f), new Vector2(10f, -6f)
            };
            Part wing = new Part { name = "Wing", columns = rim.Length * 3, rows = 8, size = 128, line = C(70, 92, 112) };
            wing.surface = (u, v) =>
            {
                float at = Mathf.Repeat(u, 1f) * rim.Length, turn = v * Mathf.PI;
                int i = (int)at % rim.Length;
                Vector2 middle = new Vector2(52f, 20f), edge = Vector2.Lerp(rim[i], rim[(i + 1) % rim.Length], at - (int)at) - middle, flat = (middle + edge * Mathf.Sin(turn)) * 0.001f;
                edge.Normalize();
                return (V(flat.x, flat.y, Mathf.Cos(turn) * -0.003f - flat.x * flat.x * 2f), V(edge.x * Mathf.Sin(turn), edge.y * Mathf.Sin(turn), -Mathf.Cos(turn)).normalized);
            };
            wing.paint = (p, n) =>
            {
                float x = p.x * 1000f, y = p.y * 1000f, lines = 1f;
                Color color = Over(C(252, 254, 255), C(196, 224, 236), Mathf.Clamp01((x * 0.5f - y) / 40f));
                for (int i = 0; i < 6; i++)
                    lines = Mathf.Min(lines, Stroke(x, y, 20f + i * 12f, 12f + i * 7.5f, rim[17 - i * 2].x, rim[17 - i * 2].y, 0.9f, 0.5f));
                return Over(color, C(120, 156, 178), Mathf.Clamp01(0.7f - lines));
            };

            Part whiskers = new Part { name = "Whiskers", center = V(0.045f, -0.036f, 0.025f), columns = 8, rows = 6, size = 16, line = ink, paint = (p, n) => ink };
            whiskers.shape = p => (p - whiskers.center).magnitude - 0.004f;
            for (int i = 0; i < 3; i++)
                whiskers.tufts.Add((V(0.053f, -0.035f - i * 0.006f, 0.026f), V(1f, 0.12f - i * 0.22f, -0.1f), 0.036f, 0.0011f));

            return new[] { skullPart, bodyPart, tailPart, arm, leg, ear, scarf, bundle, wing, whiskers };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            Add(parts[6], chest);
            Add(parts[7], chest);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                ears[i] = Joint("Ear", skull, Vector3.zero);
                Transform hairs = Joint("Whiskers", skull, Vector3.zero);
                wings[i] = Joint("Wing", chest, V(side * 0.014f, 0.104f, -0.024f));
                ears[i].localScale = hairs.localScale = V(side, 1f, 1f);
                Add(parts[5], ears[i]);
                Add(parts[8], wings[i]);
                Add(parts[9], hairs);
                hairs.GetChild(0).gameObject.SetActive(false);
            }
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            fly = Mathf.MoveTowards(fly, (run > 0.25f || happy || air > 0.3f) && held < 0.5f ? 1f : 0f, delta * (air > 0.3f ? 8f : 4f));
            Vector3 lift = V(0f, fly * (0.05f + Mathf.Sin(age * 5f) * 0.008f), 0f);
            body.localPosition += lift;
            body.localRotation *= Quaternion.Euler(fly * run * 24f, 0f, 0f);
            head.localRotation *= Quaternion.Euler(fly * run * -22f, 0f, 0f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, grown = Mathf.SmoothStep(0f, 1f, fly);
                legs[i].localPosition += lift;
                legs[i].localRotation = Quaternion.Slerp(legs[i].localRotation, Quaternion.Euler(18f + run * 36f + Mathf.Sin(age * 6f + i * 2f) * 8f, 0f, side * 6f), fly);
                if (!happy)
                    arms[i].localRotation = Quaternion.Slerp(arms[i].localRotation, Quaternion.Euler(run * 20f, 0f, side * 48f), fly);
                wings[i].gameObject.SetActive(grown > 0.01f);
                wings[i].localScale = V(side * 1.6f, 1.6f, 1.6f) * grown;
                wings[i].localRotation = Quaternion.Euler(0f, side * 14f, 0f) * Quaternion.Euler(0f, 0f, side * (Mathf.Sin(age * 15f) * 26f - 4f));
                ears[i].localRotation = Quaternion.Euler(0f, 0f, side * -(sleep * 6f + Mathf.Pow(Mathf.Max(0f, Mathf.Sin(age * 1.3f + i)), 30f) * 7f));
            }
        }

        protected override void Fall()
        {
            Tumble(Quaternion.Euler(8f, 0f, 0f), Quaternion.Euler(16f + Mathf.Sin(age * 2.9f) * 5f, 0f, Mathf.Sin(age * 2.1f) * 9f));
            Blow(head, Quaternion.Euler(-14f, 0f, 0f), Quaternion.Euler(-6f, 0f, 0f));
            Blow(tail, Quaternion.Euler(-18f, 0f, 0f), Quaternion.Euler(20f + Flutter(0f) * 4f, Mathf.Sin(age * 2.4f) * 10f, 0f));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, beat = Mathf.Sin(age * 24f) * 32f;
                Blow(arms[i], Quaternion.Euler(0f, 0f, side * 20f), Quaternion.Euler(0f, 0f, side * (78f + Mathf.Sin(age * 5f + i) * 6f)));
                Dangle(i, Quaternion.Euler(18f, 0f, side * 4f), Quaternion.Euler(14f + Mathf.Sin(age * 5f + i * 2f) * 9f, 0f, side * 9f));
                Quaternion spread = Quaternion.Euler(0f, side * 14f, 0f);
                Blow(wings[i], spread * Quaternion.Euler(0f, 0f, side * beat), spread * Quaternion.Euler(0f, 0f, side * (20f + Flutter(i) * (3f + panic * 4f))));
            }
            Land();
        }
    }
}
