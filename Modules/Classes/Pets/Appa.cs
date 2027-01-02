/*
 * ii's Stupid Menu  Modules/Classes/Pets/Appa.cs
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
    /// <summary>Appa from Avatar: The Last Airbender, small enough to hold. He flies instead of running.</summary>
    public sealed class Appa : FourLegPet
    {
        private readonly Transform[] middle = new Transform[2], ears = new Transform[2];

        public Appa(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Hips => V(0f, 0.1f, -0.08f);
        protected override Vector3 Neck => V(0f, 0.138f, 0.078f);
        protected override Vector3 HeadAt => V(0f, 0.008f, 0.034f);
        protected override Vector3 TailAt => V(0f, 0.112f, -0.122f);
        protected override Vector3 FrontLegAt => V(0.061f, 0.085f, 0.052f);
        protected override Vector3 BackLegAt => V(0.061f, 0.085f, -0.086f);
        protected override float SitDrop => 0.012f;
        protected override float SleepDrop => 0.04f;
        protected override float SitTilt => -12f;
        protected override float Wag => 9f;

        private static readonly Color cream = C(252, 247, 226), shade = C(206, 192, 162), brown = C(148, 118, 102), dark = C(112, 90, 84), hide = C(166, 154, 148), toe = C(72, 50, 40), ink = C(46, 36, 34);

        private static Color Coat(Vector3 normal) => Over(cream, shade, Mathf.Clamp01((-normal.y - 0.35f) * 5f));
        private static float Jag(float along, float size) => (Mathf.Abs(Mathf.Repeat(along, 1f) - 0.5f) - 0.25f) * size;

        protected override Part[] Sculpt()
        {
            Vector3 snout = V(0f, -0.023f, 0.036f), nose = V(0f, -0.01f, 0.066f);
            Part skullPart = new Part { name = "Head", columns = 84, rows = 56, size = 512, line = ink, faceFront = 0.01f, faceTop = 0.018f };
            skullPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.014f, -0.004f), V(0.075f, 0.056f, 0.062f));
                d = Join(d, Oval(p, V(0f, -0.036f, 0.018f), V(0.046f, 0.026f, 0.036f)), 0.016f);
                d = Join(d, Oval(p, snout, V(0.06f, 0.0245f, 0.034f)), 0.006f);
                return Join(d, Oval(p, nose, V(0.024f, 0.0105f, 0.012f)), 0.004f);
            };
            skullPart.paint = (p, n) =>
            {
                float x = Mathf.Abs(p.x), y = p.y, around = Mathf.Atan2(y - 0.004f, p.z) * Mathf.Rad2Deg, jag = Jag(around * 0.12f, 0.003f);
                Color color = Coat(n);
                if (y > 0.004f)
                    color = Over(color, brown, Fill(Mathf.Min(Mathf.Max(x - (around - 26f) * 0.00118f, (around - 60f) * 0.0011f + Jag(x * 120f, 0.003f)), Mathf.Max(x - 0.0145f + jag, (56f - around) * 0.0011f))));
                if (p.z < 0.008f)
                    return color;
                color = Over(color, dark, Fill(Mathf.Max(Mathf.Max(y - 0.012f - Jag(p.x * 130f, 0.005f), -0.028f - y), x - 0.067f)));
                float muzzle = Mathf.Max(Oval(p, snout, V(0.0615f, 0.026f, 0.0355f)) - 0.001f, -0.041f - x * x * 2f - y);
                color = Over(color, Over(hide, C(126, 114, 112), Mathf.Clamp01((-n.y - 0.3f) * 4f)), Fill(muzzle));
                color = Over(color, ink, Fill(Mathf.Abs(muzzle) - 0.0006f));
                float tip = Oval(p, nose, V(0.024f, 0.0105f, 0.012f)) - 0.0022f;
                color = Over(color, Over(C(72, 82, 98), C(48, 54, 68), Mathf.Clamp01((-n.y - 0.1f) * 5f)), Fill(tip));
                color = Over(color, C(140, 152, 168), Fill(p.z > 0.06f ? Ring(p.x, y, 0.008f, -0.0035f, 0.0065f, 0.0014f) : 1f));
                return p.z > 0.06f ? Over(color, C(28, 26, 34), Fill(Stroke(x, y, 0.008f, -0.0135f, 0.016f, -0.0115f, 0.0012f, 0.0019f))) : color;
            };
            skullPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                if (look == 0)
                {
                    float eye = Mathf.Max(Ring(x, y, 0.043f, 0.0015f, 0.0095f, 0.0072f), y - 0.0052f - (x - 0.043f) * 0.22f);
                    color = Over(color, C(236, 226, 200), Fill(eye));
                    color = Over(color, C(92, 48, 36), Fill(Mathf.Max(eye, Ring(x, y, 0.042f, 0.0015f, 0.0052f, 0.0056f))));
                    color = Over(color, C(26, 16, 16), Fill(Mathf.Max(eye, Ring(x, y, 0.042f, 0.0015f, 0.0028f, 0.0032f))));
                    color = Over(color, Color.white, Fill(Ring(p.x, y, p.x < 0f ? -0.0405f : 0.0435f, 0.003f, 0.0014f, 0.0014f)));
                    color = Over(color, ink, Fill(Mathf.Abs(eye) - (y > 0.002f ? 0.0011f : 0.0006f)));
                }
                else
                    color = Over(color, ink, Fill(look == 1 ? Arc(x, y, 0.043f, 0.0065f, 0.0095f, 210f, 330f, 0.0013f) : Arc(x, y, 0.043f, -0.0045f, 0.0105f, 30f, 150f, 0.0015f)));
                if (look == 2)
                {
                    float mouth = Mathf.Max(Ring(x, y, 0f, -0.0385f, 0.022f, 0.0145f), y + 0.0385f);
                    color = Over(color, C(116, 48, 52), Fill(mouth));
                    color = Over(color, C(238, 140, 150), Fill(Mathf.Max(mouth, Ring(x, y, 0f, -0.0515f, 0.014f, 0.008f))));
                    return Over(color, ink, Fill(Mathf.Abs(mouth) - 0.0009f));
                }
                return Over(color, ink, Fill(Arc(x, y, 0f, -0.077f, 0.043f, 62f, 118f, 0.0011f)));
            };
            for (int i = 0; i < 13; i++)
            {
                float x = (i - 6) * 0.0108f, z = -0.004f + 0.062f * Mathf.Sqrt(1f - x * x / 0.005625f - 0.03f);
                skullPart.tufts.Add((V(x, 0.0225f, z - 0.0035f), V(x * 3f, -1f, 0.22f), i % 2 == 0 ? 0.021f : 0.016f, 0.0085f));
            }
            for (int i = 0; i < 5; i++)
                skullPart.tufts.Add((V((i - 2) * 0.014f, -0.054f + Mathf.Abs(i - 2) * 0.004f, 0.026f), V((i - 2) * 0.25f, -1f, 0.1f), 0.014f, 0.0085f));

            Vector3[] spine = { V(-0.014f, 0f, 0f), V(0.008f, -0.004f, 0.002f), V(0.025f, 0.007f, 0.004f), V(0.029f, 0.029f, 0.001f), V(0.028f, 0.05f, -0.004f), V(0.037f, 0.071f, -0.008f) };
            Vector3 At(float along)
            {
                float at = Mathf.Clamp(along, 0f, 0.9999f) * (spine.Length - 1), t = at - (int)at;
                int i = (int)at;
                Vector3 a = spine[Mathf.Max(i - 1, 0)], b = spine[i], c = spine[i + 1], d = spine[Mathf.Min(i + 2, spine.Length - 1)];
                return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
            }
            Part horn = new Part { name = "Horn", columns = 14, rows = 18, size = 64, line = C(28, 28, 32) };
            horn.surface = (u, v) =>
            {
                Vector3 way = (At(v + 0.02f) - At(v - 0.02f)).normalized, across = Vector3.Cross(way, Vector3.forward).normalized;
                Vector3 round = across * Mathf.Sin(u * Mathf.PI * 2f) + Vector3.Cross(way, across) * Mathf.Cos(u * Mathf.PI * 2f);
                return (At(v) + round * Mathf.Lerp(0.0112f, 0.0004f, v * v), round);
            };
            horn.paint = (p, n) => Over(Over(C(92, 98, 98), C(58, 62, 66), Mathf.Clamp01((-n.x * 0.6f - n.y) * 3f)), C(148, 156, 154), Mathf.Clamp01((n.x + n.y * 0.4f - 0.85f) * 6f));

            Part ear = new Part { name = "Ear", center = V(0.011f, -0.005f, 0f), columns = 16, rows = 12, size = 64, line = ink };
            ear.shape = p => Limb(V(p.x, p.y, p.z * 2f), Vector3.zero, V(0.024f, -0.013f, 0f), 0.0125f, 0.0012f) * 0.5f;
            ear.paint = (p, n) => n.z > 0.2f ? C(206, 176, 156) : Coat(Vector3.up);

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.125f, -0.02f), columns = 60, rows = 44, size = 384, line = ink };
            bodyPart.shape = p => Join(Oval(p, V(0f, 0.127f, -0.036f), V(0.087f, 0.077f, 0.102f)), Oval(p, V(0f, 0.122f, 0.034f), V(0.079f, 0.069f, 0.066f)), 0.04f);
            bodyPart.paint = (p, n) =>
            {
                float x = Mathf.Abs(p.x), under = Mathf.Max(x - 0.047f - Jag(p.z * 70f, 0.004f), p.z > 0.04f ? p.y - 0.115f : p.y - 0.082f);
                Color skin = Over(C(134, 112, 108), C(98, 80, 80), Fill(Mathf.Abs(Mathf.Repeat(p.z - p.y * 0.9f, 0.02f) - 0.01f) - 0.0008f));
                Color color = Over(Coat(n), skin, Fill(under));
                if (p.y < 0.1f)
                    return color;
                float stripes = x - 0.0135f + Jag(p.z * 60f, 0.003f);
                foreach (float z in new[] { 0.01f, -0.035f, -0.08f })
                    stripes = Mathf.Min(stripes, Mathf.Max(Mathf.Abs(p.z - z + x * 0.12f) - 0.0085f + x * 0.1f, x - 0.066f));
                return Over(color, brown, Fill(stripes));
            };

            Part tailPart = new Part { name = "Tail", center = V(0f, -0.012f, -0.062f), columns = 32, rows = 22, size = 192, line = ink };
            tailPart.shape = p => Join(Limb(V(p.x * 0.62f, p.y, p.z), V(0f, 0f, 0.02f), V(0f, -0.014f, -0.05f), 0.034f, 0.02f), Oval(p, V(0f, -0.018f, -0.092f), V(0.044f, 0.013f, 0.05f)), 0.024f);
            tailPart.paint = (p, n) =>
            {
                if (n.y < -0.25f)
                    return Over(C(134, 112, 108), C(98, 80, 80), Fill(Mathf.Abs(Mathf.Repeat(p.z, 0.017f) - 0.0085f) - 0.0008f));
                float bands = 1f;
                foreach (float z in new[] { -0.042f, -0.084f, -0.126f })
                    bands = Mathf.Min(bands, Mathf.Abs(p.z - z) - 0.0088f + Jag(p.x * 70f, 0.003f));
                return Over(cream, brown, Fill(bands));
            };
            for (int i = 0; i < 5; i++)
                tailPart.tufts.Add((V((i - 2) * 0.014f, -0.018f, -0.134f + Mathf.Abs(i - 2) * 0.007f), V((i - 2) * 0.3f, 0f, -1f), 0.017f, 0.009f));

            Part leg = new Part { name = "Leg", center = V(0f, -0.036f, 0f), columns = 26, rows = 20, size = 128, line = ink };
            leg.shape = p =>
            {
                float d = Join(Limb(p, V(-0.006f, 0f, 0f), V(0f, -0.055f, 0f), 0.036f, 0.0275f), Oval(p, V(0f, -0.071f, 0.006f), V(0.0275f, 0.014f, 0.03f)), 0.008f);
                foreach (float x in new[] { -0.0175f, 0f, 0.0175f })
                    d = Join(d, Oval(p, V(x, -0.074f, 0.03f - Mathf.Abs(x) * 0.35f), V(0.0098f, 0.011f, 0.0125f)), 0.002f);
                return Mathf.Max(d, -0.085f - p.y);
            };
            leg.paint = (p, n) => Over(Coat(p.y > -0.05f ? Vector3.up : n), toe, Fill(p.y + 0.0635f + Jag(Mathf.Atan2(p.x, p.z) * 1.9f, 0.01f)));

            return new[] { skullPart, bodyPart, tailPart, leg, leg, horn, ear };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                middle[i] = Joint("Leg", chest, V(side * 0.065f, 0.085f, -0.017f));
                Add(parts[3], middle[i]);
                Transform horn = Joint("Horn", skull, V(side * 0.062f, 0.032f, -0.006f));
                ears[i] = Joint("Ear", skull, V(side * 0.066f, -0.004f, -0.002f));
                horn.localScale = ears[i].localScale = V(side, 1f, 1f);
                Add(parts[5], horn);
                Add(parts[6], ears[i]);
            }
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            float fly = Mathf.Max(run, happy ? 1f : 0f) * (1f - held);
            body.localPosition += V(0f, fly * (0.055f + Mathf.Sin(age * 2.6f) * 0.012f), 0f);
            tail.localRotation *= Quaternion.Euler(Mathf.Sin(age * (fly > 0.3f ? 5f : 1.6f)) * (4f + fly * 13f) + sleep * 20f, 0f, 0f);
            for (int i = 0; i < 4; i++)
                legs[i].localRotation = Quaternion.Slerp(legs[i].localRotation, Quaternion.Euler(28f + Mathf.Sin(age * 2.6f + i) * 6f, 0f, 0f), fly * 0.85f);
            for (int i = 0; i < 2; i++)
            {
                float still = Mathf.Max(fly, Mathf.Max(held, Mathf.Max(sit, sleep)));
                middle[i].localRotation = Quaternion.Slerp(legs[1 - i].localRotation, legs[i + 2].localRotation, still);
                middle[i].localScale = legs[i + 2].localScale;
                ears[i].localRotation = Quaternion.Euler(0f, 0f, (i == 0 ? -1f : 1f) * (Mathf.Sin(age * 1.4f + i) * 4f + (happy ? Mathf.Sin(age * 13f) * 14f : 0f)));
            }
        }
    }
}
