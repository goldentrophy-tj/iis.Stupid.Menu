/*
 * ii's Stupid Menu  Modules/Classes/Pets/Akamaru.cs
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
    /// <summary>Akamaru from Naruto, as a puppy.</summary>
    public sealed class Akamaru : FourLegPet
    {
        private readonly Transform[] ears = new Transform[2];

        public Akamaru(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Neck => V(0f, 0.19f, 0.056f);
        protected override Vector3 HeadAt => V(0f, 0.05f, 0.022f);
        protected override Vector3 TailAt => V(0f, 0.166f, -0.128f);
        protected override Vector3 FrontLegAt => V(0.028f, 0.1f, 0.042f);
        protected override Vector3 BackLegAt => V(0.031f, 0.1f, -0.086f);
        protected override float Wag => happy ? 30f : 16f;

        private static readonly Color white = C(246, 239, 235), shade = C(210, 192, 185), brown = C(104, 82, 80), ink = C(62, 44, 42);

        private static Color Coat(Vector3 normal) => Over(white, shade, Mathf.Clamp01((-normal.y - 0.3f) * 5f));

        protected override Part[] Sculpt()
        {
            Part skullPart = new Part { name = "Head", columns = 84, rows = 56, size = 512, line = ink, faceFront = 0.01f, faceTop = 0.05f };
            skullPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.008f, -0.004f), V(0.052f, 0.056f, 0.051f));
                d = Join(d, Oval(p, V(0f, -0.026f, 0.034f), V(0.037f, 0.025f, 0.036f)), 0.03f);
                return Join(d, Oval(p, V(0f, -0.012f, 0.069f), V(0.0095f, 0.007f, 0.006f)), 0.004f);
            };
            skullPart.paint = (p, n) =>
            {
                Color color = Coat(n);
                return p.z < 0.05f ? color : Over(color, C(92, 62, 62), Fill(Ring(p.x, p.y, 0f, -0.0105f, 0.0098f, 0.0072f)));
            };
            skullPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                Color dark = C(70, 42, 42);
                float eye = look == 0 ? Arc(x, y, 0.0255f, 0.0045f, 0.0115f, 30f, 160f, 0.0022f) : look == 1 ? Arc(x, y, 0.0255f, 0.019f, 0.0115f, 210f, 330f, 0.0018f) : Arc(x, y, 0.0255f, 0.0035f, 0.0145f, 25f, 155f, 0.0025f);
                color = Over(color, dark, Fill(eye));
                if (look == 2)
                {
                    float mouth = Mathf.Max(Ring(x, y, 0f, -0.027f, 0.027f, 0.021f), y + 0.029f - x * 0.25f);
                    color = Over(color, C(132, 52, 58), Fill(mouth));
                    color = Over(color, C(236, 138, 140), Fill(Mathf.Max(mouth, Ring(x, y, 0f, -0.046f, 0.0145f, 0.0115f))));
                    color = Over(color, dark, Fill(Mathf.Abs(mouth) - 0.0011f));
                }
                else
                    color = Over(color, dark, Fill(Mathf.Min(Arc(x, y, 0.0125f, -0.0215f, 0.0125f, 190f, 330f, 0.0016f), Stroke(x, y, 0.022f, -0.0295f, 0.031f, -0.0205f, 0.0012f, 0.0016f))));
                return Over(color, dark, Fill(Stroke(p.x, y, 0f, -0.017f, 0f, -0.0235f, 0.0008f, 0.0008f)));
            };
            (float x, float z, float way, float length)[] locks = { (-0.018f, 0.014f, -0.5f, 0.03f), (0f, 0.02f, -0.15f, 0.036f), (0.017f, 0.012f, 0.35f, 0.028f), (-0.026f, -0.012f, -0.9f, 0.028f), (-0.006f, -0.006f, -0.35f, 0.036f), (0.012f, -0.012f, 0.2f, 0.034f), (0.028f, -0.014f, 0.9f, 0.026f), (-0.012f, -0.032f, -0.4f, 0.03f), (0.012f, -0.034f, 0.4f, 0.03f) };
            foreach ((float x, float z, float way, float length) in locks)
                skullPart.tufts.Add((V(x, 0.057f - Mathf.Abs(x) * 0.35f - Mathf.Max(0f, -z) * 0.25f, z), V(way, 0.9f, -0.45f + z * 9f), length, 0.0165f));
            foreach (int side in new[] { 1, -1 })
            {
                skullPart.tufts.Add((V(side * 0.026f, -0.045f, 0.03f), V(side * 0.4f, -1f, -0.2f), 0.017f, 0.007f));
                skullPart.tufts.Add((V(side * 0.01f, -0.048f, 0.036f), V(side * 0.1f, -1f, -0.1f), 0.016f, 0.007f));
            }

            Part ear = new Part { name = "Ear", center = V(0.006f, -0.034f, 0f), columns = 28, rows = 20, size = 128, line = ink };
            ear.shape = p => Join(Limb(V(p.x * 2.4f, p.y, p.z), Vector3.zero, V(0.016f, -0.07f, 0.004f), 0.015f, 0.024f), Limb(V(p.x * 2.4f, p.y, p.z), Vector3.zero, V(-0.03f, 0.006f, 0f), 0.013f, 0.01f), 0.01f) * 0.42f;
            ear.paint = (p, n) => n.x < 0.25f ? Coat(n) : Over(white, brown, Fill(Ring(p.z, p.y, 0.003f, -0.054f, 0.0185f, 0.038f)));

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.14f, -0.02f), columns = 56, rows = 40, size = 128, line = ink, paint = (p, n) => Coat(n) };
            bodyPart.shape = p =>
            {
                float d = Join(Oval(p, V(0f, 0.137f, -0.08f), V(0.048f, 0.048f, 0.056f)), Oval(p, V(0f, 0.142f, 0.014f), V(0.047f, 0.052f, 0.056f)), 0.05f);
                return Join(d, Limb(p, V(0f, 0.155f, 0.03f), V(0f, 0.2f, 0.056f), 0.044f, 0.037f), 0.03f);
            };
            for (int i = 0; i < 5; i++)
            {
                float side = (i - 2) * 0.016f;
                bodyPart.tufts.Add((V(side, 0.118f + Mathf.Abs(side) * 0.5f, 0.064f - Mathf.Abs(side) * 0.45f), V(side * 8f, -1f, 0.15f), 0.024f, 0.011f));
            }

            Part tailPart = new Part { name = "Tail", center = V(0f, 0.052f, -0.044f), columns = 32, rows = 24, size = 96, line = ink, paint = (p, n) => Coat(n) };
            tailPart.shape = p =>
            {
                float d = Join(Limb(p, V(0f, -0.008f, 0.012f), V(0f, 0.02f, -0.036f), 0.012f, 0.017f), Limb(p, V(0f, 0.02f, -0.036f), V(0f, 0.062f, -0.048f), 0.017f, 0.02f), 0.012f);
                return Join(d, Limb(p, V(0f, 0.062f, -0.048f), V(0f, 0.092f, -0.024f), 0.02f, 0.006f), 0.012f);
            };
            tailPart.tufts.Add((V(0f, 0.088f, -0.026f), V(0f, 0.4f, 1f), 0.028f, 0.01f));
            tailPart.tufts.Add((V(0.004f, 0.08f, -0.018f), V(0.1f, -0.1f, 1f), 0.024f, 0.009f));
            tailPart.tufts.Add((V(0f, 0.074f, -0.064f), V(0f, 1f, -0.35f), 0.026f, 0.01f));

            Part Leg(bool front)
            {
                Part leg = new Part { name = "Leg", center = V(0f, -0.045f, 0f), columns = 26, rows = 20, size = 192, line = ink };
                leg.shape = p => Join(Limb(p, Vector3.zero, V(0f, -0.08f, 0f), front ? 0.022f : 0.028f, 0.014f), Oval(p, V(0f, -0.09f, 0.007f), V(0.0175f, 0.0115f, 0.0225f)), 0.012f);
                leg.paint = (p, n) =>
                {
                    Color color = Beans(Coat(n), C(112, 84, 84), p, n, 0.007f, 0.0175f, Paw.Dog);
                    if (p.z > 0.017f && p.y < -0.08f)
                        foreach (float x in new[] { -0.006f, 0.006f })
                            color = Over(color, ink, Fill(Stroke(p.x, p.y, x, -0.085f, x, -0.099f, 0.0005f, 0.0009f)));
                    return color;
                };
                return leg;
            }

            return new[] { skullPart, bodyPart, tailPart, Leg(true), Leg(false), ear };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                ears[i] = Joint("Ear", skull, V(side * 0.052f, 0.03f, -0.004f));
                ears[i].localScale = V(side, 1f, 1f);
                Add(parts[5], ears[i]);
            }
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                ears[i].localRotation = Quaternion.Euler(held * 12f - run * 24f, 0f, side * (4f + run * (24f + Mathf.Sin(stride * 2f) * 22f) + (happy ? 10f + Mathf.Sin(age * 14f) * 8f : 0f)));
            }
        }
    }
}
