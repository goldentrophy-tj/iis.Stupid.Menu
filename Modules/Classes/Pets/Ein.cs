/*
 * ii's Stupid Menu  Modules/Classes/Pets/Ein.cs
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
    /// <summary>Ein from Cowboy Bebop.</summary>
    public sealed class Ein : FourLegPet
    {
        private readonly Transform[] ears = new Transform[2];

        public Ein(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Hips => V(0f, 0.09f, -0.1f);
        protected override Vector3 Neck => V(0f, 0.185f, 0.066f);
        protected override Vector3 HeadAt => V(0f, 0.05f, 0.018f);
        protected override Vector3 TailAt => V(0f, 0.148f, -0.17f);
        protected override Vector3 FrontLegAt => V(0.036f, 0.076f, 0.052f);
        protected override Vector3 BackLegAt => V(0.038f, 0.076f, -0.118f);
        protected override float SitDrop => 0.03f;
        protected override float SleepDrop => 0.05f;
        protected override float SitTilt => -30f;

        private static readonly Color tan = C(170, 104, 44), shade = C(108, 64, 32), white = C(250, 246, 234), dim = C(214, 200, 176), ink = C(42, 26, 20), red = C(182, 36, 44);

        private static Color Coat(Vector3 normal) => Over(tan, shade, Mathf.Clamp01((-normal.y - 0.35f) * 5f));
        private static Color Pale(Vector3 normal) => Over(white, dim, Mathf.Clamp01((-normal.y - 0.35f) * 4f));
        private static float Jag(float along, float size) => (Mathf.Abs(Mathf.Repeat(along, 1f) - 0.5f) - 0.25f) * size;

        protected override Part[] Sculpt()
        {
            Part skullPart = new Part { name = "Head", columns = 84, rows = 56, size = 512, line = ink, faceFront = 0.015f, faceTop = 0.045f };
            skullPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.004f, -0.004f), V(0.056f, 0.049f, 0.05f));
                d = Join(d, Oval(Mirror(p), V(0.026f, -0.02f, 0f), V(0.034f, 0.03f, 0.038f)), 0.02f);
                d = Join(d, Limb(p, V(0f, -0.019f, 0.03f), V(0f, -0.0235f, 0.063f), 0.0285f, 0.019f), 0.022f);
                return Join(d, Oval(p, V(0f, -0.0125f, 0.081f), V(0.0105f, 0.0085f, 0.007f)), 0.004f);
            };
            skullPart.paint = (p, n) =>
            {
                Color color = Coat(n);
                if (p.z < 0f)
                    return color;
                float x = Mathf.Abs(p.x), y = p.y;
                float chin = Mathf.Max(y + 0.034f + Jag(p.z * 90f, 0.004f), 0.03f - p.z);
                color = Over(color, Pale(n), Fill(chin));
                float blaze = Mathf.Max(x - Mathf.Lerp(0.0095f, 0.0015f, Mathf.InverseLerp(-0.012f, 0.026f, y)), Mathf.Max(-0.02f - y, y - 0.026f));
                color = Over(color, white, Fill(p.z > 0.04f ? blaze : 1f));
                color = Over(color, C(36, 30, 32), Fill(p.z > 0.068f ? Ring(x, y, 0f, -0.0115f, 0.0115f, 0.0088f) : 1f));
                return Over(color, C(120, 116, 120), Fill(p.z > 0.072f ? Ring(p.x, y, 0.003f, -0.0075f, 0.0032f, 0.0014f) : 1f));
            };
            skullPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                if (look == 0)
                {
                    float eye = Ring(x, y, 0.0245f, 0.0105f, 0.0068f, 0.0066f);
                    color = Over(color, C(94, 44, 26), Fill(eye));
                    color = Over(color, C(26, 14, 14), Fill(Ring(x, y, 0.024f, 0.0105f, 0.004f, 0.0044f)));
                    color = Over(color, Color.white, Fill(Ring(p.x, y, p.x < 0f ? -0.0225f : 0.026f, 0.0132f, 0.0019f, 0.0019f)));
                    color = Over(color, ink, Fill(Mathf.Abs(eye) - (y > 0.0105f ? 0.0013f : 0.0006f)));
                }
                else
                    color = Over(color, ink, Fill(look == 1 ? Arc(x, y, 0.0245f, 0.018f, 0.0095f, 210f, 330f, 0.0015f) : Arc(x, y, 0.0245f, 0.003f, 0.0105f, 25f, 155f, 0.0017f)));
                color = Over(color, shade, Fill(Stroke(x, y, 0.0165f, 0.025f, 0.025f, 0.0275f, 0.0013f, 0.0006f)));
                if (look == 2)
                {
                    float mouth = Mathf.Max(Ring(x, y, 0f, -0.0295f, 0.0225f, 0.022f), y + 0.031f - x * 0.3f);
                    color = Over(color, C(88, 34, 34), Fill(mouth));
                    color = Over(color, C(240, 146, 158), Fill(Mathf.Max(mouth, Ring(x, y, 0f, -0.045f, 0.0105f, 0.0165f))));
                    return Over(color, ink, Fill(Mathf.Abs(mouth) - 0.0009f));
                }
                float line = x < 0.031f && p.z > 0.02f ? Mathf.Abs(y + 0.0325f - Mathf.Max(0f, x - 0.008f) * Mathf.Max(0f, x - 0.008f) * 26f) - 0.0011f : 1f;
                return Over(color, ink, Fill(Mathf.Min(line, p.z > 0.066f ? Stroke(p.x, y, 0f, -0.02f, 0f, -0.032f, 0.0008f, 0.0008f) : 1f)));
            };
            foreach (int side in new[] { 1, -1 })
                for (int i = 0; i < 3; i++)
                    skullPart.tufts.Add((V(side * (0.054f - i * 0.005f), -0.012f - i * 0.013f, 0.002f), V(side, -0.9f - i * 0.4f, -0.25f), 0.016f, 0.0075f));

            Vector3 root = V(0.036f, 0.028f, -0.004f), top = V(0.058f, 0.079f, -0.004f);
            Part ear = new Part { name = "Ear", center = V(0.045f, 0.055f, -0.004f), columns = 28, rows = 20, size = 128, line = ink };
            ear.shape = p => Limb(V(p.x, p.y, (p.z + 0.004f) * 2.4f - 0.004f), root, top, 0.0275f, 0.0135f) * 0.42f;
            ear.paint = (p, n) => n.z < 0.1f || p.y < 0.034f ? tan : Over(tan, Over(C(244, 226, 204), C(164, 118, 92), Mathf.Clamp01((0.056f - p.y) * 45f)), Fill(Limb(V(p.x, p.y, 0f), V(root.x, root.y, 0f), V(top.x, top.y, 0f), 0.0195f, 0.0065f)));

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.125f, -0.04f), columns = 64, rows = 44, size = 384, line = ink };
            bodyPart.shape = p =>
            {
                float d = Join(Oval(p, V(0f, 0.123f, -0.108f), V(0.056f, 0.053f, 0.066f)), Oval(p, V(0f, 0.124f, 0.012f), V(0.058f, 0.058f, 0.07f)), 0.06f);
                d = Join(d, Oval(p, V(0f, 0.125f, -0.05f), V(0.055f, 0.053f, 0.07f)), 0.03f);
                return Join(d, Limb(p, V(0f, 0.14f, 0.032f), V(0f, 0.196f, 0.066f), 0.05f, 0.041f), 0.03f);
            };
            bodyPart.paint = (p, n) =>
            {
                float x = Mathf.Abs(p.x), jag = Jag(p.y * 75f, 0.01f), bib = Mathf.Max(x - 0.043f + jag - (0.15f - p.y) * 0.1f, 0.045f + (p.y - 0.12f) * 0.35f - p.z), belly = p.y - 0.09f + Jag(p.z * 60f, 0.008f), rump = p.z < -0.1f ? Mathf.Max(x - 0.016f, p.y - 0.135f) : 1f;
                Color color = Over(Coat(n), Pale(n), Fill(Mathf.Min(rump, Mathf.Min(bib, belly))));
                float band = p.y - 0.1755f + (p.z - 0.05f) * 0.55f;
                return Over(color, red, Fill(Mathf.Abs(band) - 0.004f));
            };
            for (int i = 0; i < 5; i++)
            {
                float side = (i - 2) * 0.018f;
                bodyPart.tufts.Add((V(side, 0.098f + Mathf.Abs(side) * 0.4f, 0.074f - Mathf.Abs(side) * 0.4f), V(side * 7f, -1f, 0.1f), 0.024f, 0.012f));
            }

            Part tailPart = new Part { name = "Tail", center = V(0f, 0.002f, -0.012f), columns = 20, rows = 16, size = 64, line = ink };
            tailPart.shape = p => Join(Oval(p, V(0f, 0f, -0.004f), V(0.018f, 0.018f, 0.018f)), Limb(p, V(0f, 0f, -0.01f), V(0f, -0.004f, -0.03f), 0.014f, 0.007f), 0.01f);
            tailPart.paint = (p, n) => Over(Coat(n), Pale(n), Fill(p.z + 0.02f + Jag(Mathf.Atan2(n.x, n.y) * 1.4f, 0.01f)));
            tailPart.tufts.Add((V(0f, 0.002f, -0.03f), V(0f, 0.1f, -1f), 0.02f, 0.009f));

            Part Leg(bool front)
            {
                Part leg = new Part { name = "Leg", center = V(0f, -0.034f, 0f), columns = 26, rows = 20, size = 192, line = ink };
                leg.shape = p => Join(front ? Limb(p, Vector3.zero, V(0f, -0.056f, 0f), 0.027f, 0.0165f) : Join(Oval(p, V(0f, 0.002f, 0f), V(0.028f, 0.034f, 0.034f)), Limb(p, V(0f, -0.02f, 0f), V(0f, -0.056f, 0f), 0.022f, 0.016f), 0.012f), Oval(p, V(0f, -0.065f, 0.009f), V(0.0195f, 0.0125f, 0.0265f)), 0.012f);
                leg.paint = (p, n) =>
                {
                    Color color = Beans(Over(Coat(n), Pale(n), Fill(p.y + 0.035f + Jag(Mathf.Atan2(p.x, p.z) * 1.6f, 0.008f))), C(92, 66, 62), p, n, 0.009f, 0.0195f, Paw.Dog);
                    if (p.z > 0.019f && p.y < -0.055f)
                        foreach (float x in new[] { -0.0065f, 0.0065f })
                            color = Over(color, ink, Fill(Stroke(p.x, p.y, x, -0.06f, x, -0.074f, 0.0005f, 0.0009f)));
                    return color;
                };
                return leg;
            }

            Part tag = new Part { name = "Tag", center = V(0f, -0.012f, 0f), columns = 20, rows = 14, size = 64, line = C(74, 52, 20) };
            tag.shape = p => Mathf.Max(new Vector2(p.x, p.y + 0.012f).magnitude - 0.0105f, Mathf.Abs(p.z) - 0.003f);
            tag.paint = (p, n) => Over(C(230, 184, 66), C(160, 112, 34), Fill(Mathf.Abs(new Vector2(p.x, p.y + 0.012f).magnitude - 0.007f) - 0.0006f));

            return new[] { skullPart, bodyPart, tailPart, Leg(true), Leg(false), ear, tag };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            Add(parts[6], Joint("Tag", chest, V(0f, 0.156f, 0.09f)));
            for (int i = 0; i < 2; i++)
            {
                ears[i] = Joint("Ear", skull, Vector3.zero);
                ears[i].localScale = V(i == 0 ? -1f : 1f, 1f, 1f);
                Add(parts[5], ears[i]);
            }
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            if (happy)
                body.localRotation *= Quaternion.Euler(0f, Mathf.Sin(age * 16f) * 7f, 0f);
            for (int i = 0; i < 2; i++)
                ears[i].localRotation = Quaternion.Euler(run * -10f, 0f, (i == 0 ? 1f : -1f) * (sleep * 14f + (happy ? 12f : 0f) + Mathf.Pow(Mathf.Max(0f, Mathf.Sin(age * 1.2f + i * 1.7f)), 24f) * 9f));
        }
    }
}
