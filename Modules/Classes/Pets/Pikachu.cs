/*
 * ii's Stupid Menu  Modules/Classes/Pets/Pikachu.cs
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
    public sealed class Pikachu : TwoLegPet
    {
        private Transform[] ears;

        public Pikachu(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Hips => V(0f, 0.05f, 0f);
        protected override Vector3 Neck => V(0f, 0.148f, 0f);
        protected override Vector3 HeadAt => V(0f, 0.06f, 0.004f);
        protected override Vector3 TailAt => V(0f, 0.05f, -0.05f);
        protected override Vector3 ArmAt => V(0.044f, 0.128f, 0.014f);
        protected override Vector3 LegAt => V(0.036f, 0.03f, 0.004f);
        protected override float SitDrop => 0.014f;
        protected override float ArmOut => 34f;
        protected override float ArmsUp => 108f;

        protected override Part[] Sculpt()
        {
            Color yellow = C(252, 214, 84), shade = C(226, 172, 78), brown = C(146, 82, 48), line = C(74, 50, 30), ink = C(28, 24, 26), red = C(228, 84, 62);
            Color Fur(Vector3 n) => Over(yellow, shade, Mathf.Clamp01(-n.y * 1.3f - 0.25f));

            Part headPart = new Part { name = "Head", columns = 96, rows = 64, size = 384, line = line, faceFront = 0f, faceTop = 1f };
            headPart.shape = p =>
            {
                Vector3 m = Mirror(p);
                float d = Oval(p, V(0f, 0.006f, 0f), V(0.078f, 0.07f, 0.07f));
                return Join(d, Oval(m, V(0.034f, -0.024f, 0.008f), V(0.052f, 0.043f, 0.058f)), 0.03f);
            };
            headPart.paint = (p, n) => Fur(n);
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                color = Over(color, red, Fill(Ring(x, y, 0.0665f, -0.026f, 0.0165f, 0.0185f)));
                if (look == 0)
                {
                    float shift = p.x < 0f ? -1f : 1f;
                    color = Over(color, ink, Fill(Ring(x, y, 0.0415f, 0.01f, 0.0132f, 0.0145f)));
                    color = Over(color, Color.white, Fill(Ring(p.x, y, shift * 0.0415f - 0.003f, 0.0155f, 0.0054f, 0.0058f)));
                }
                else
                    color = Over(color, ink, Fill(Arc(x, y, 0.0415f, look == 1 ? 0.02f : 0.001f, 0.0145f, look == 1 ? 215f : 25f, look == 1 ? 325f : 155f, 0.0019f)));
                color = Over(color, ink, Fill(Mathf.Max(Ring(x, y, 0f, -0.0055f, 0.0042f, 0.0026f), -1f)));
                if (look < 2)
                    return Over(color, line, Fill(Arc(x, y, 0.0085f, -0.0165f, 0.0085f, 190f, 350f, 0.0011f)));
                float mouth = Mathf.Max(Ring(x, y, 0f, -0.0205f, 0.0175f, 0.0275f), y + 0.0205f - x * 0.18f);
                color = Over(color, C(126, 44, 40), Fill(mouth));
                color = Over(color, C(236, 122, 128), Fill(Mathf.Max(mouth, Ring(x, y, 0f, -0.045f, 0.0135f, 0.0165f))));
                return Over(color, line, Fill(Mathf.Abs(mouth) - 0.001f));
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.085f, 0f), columns = 72, rows = 48, size = 256, line = line };
            bodyPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.064f, 0f), V(0.069f, 0.054f, 0.059f));
                return Join(d, Oval(p, V(0f, 0.12f, 0.002f), V(0.055f, 0.052f, 0.047f)), 0.05f);
            };
            bodyPart.paint = (p, n) =>
            {
                Color color = Over(Fur(n), shade, Mathf.Clamp01((p.y - 0.142f) * 80f) * 0.6f);
                if (p.z > -0.01f)
                    return color;
                float x = Mathf.Abs(p.x), stripes = Mathf.Min(Stroke(x, p.y, 0f, 0.115f, 0.044f, 0.119f, 0.0085f, 0.0005f), Stroke(x, p.y, 0f, 0.085f, 0.052f, 0.089f, 0.0085f, 0.0005f));
                return Over(color, brown, Fill(stripes));
            };

            Part arm = new Part { name = "Arm", center = V(0f, -0.026f, 0f), columns = 28, rows = 24, size = 48, line = line, paint = (p, n) => Fur(n) };
            arm.shape = p => Join(Limb(p, Vector3.zero, V(0f, -0.045f, 0.006f), 0.017f, 0.0155f), Limb(Mirror(p), V(0.004f, -0.05f, 0.006f), V(0.0085f, -0.064f, 0.008f), 0.0065f, 0.003f), 0.008f);
            Part leg = new Part { name = "Leg", center = V(0f, -0.016f, 0.012f), columns = 32, rows = 24, size = 64, line = line };
            leg.shape = p => Join(Join(Oval(p, V(0f, -0.004f, 0f), V(0.022f, 0.022f, 0.024f)), Oval(p, V(0f, -0.02f, 0.02f), V(0.018f, 0.01f, 0.034f)), 0.012f), Oval(Mirror(p), V(0.0105f, -0.021f, 0.046f), V(0.0065f, 0.0075f, 0.013f)), 0.005f);
            leg.paint = (p, n) => Fur(n);

            Vector2[] bolt =
            {
                new Vector2(0f, -0.006f), new Vector2(0.04f, 0.01f), new Vector2(0.03f, 0.034f), new Vector2(0.07f, 0.047f), new Vector2(0.056f, 0.076f), new Vector2(0.15f, 0.104f),
                new Vector2(0.132f, 0.178f), new Vector2(0.018f, 0.13f), new Vector2(0.032f, 0.09f), new Vector2(0f, 0.074f), new Vector2(0.012f, 0.038f), new Vector2(-0.008f, 0.016f)
            };
            Part tailPart = Slab("Tail", bolt, 0.009f, p => p.y - Mathf.PingPong(p.x, 0.005f) * 1.6f < 0.026f ? brown : yellow, line);

            Part ear = new Part { name = "Ear", center = V(0f, 0.05f, 0f), columns = 32, rows = 40, size = 128, line = line };
            ear.shape = p => Leaf(p, 0.042f, 0.118f, 0.022f);
            ear.paint = (p, n) => p.y > 0.079f - p.x * 0.3f ? ink : Fur(n);
            return new[] { headPart, bodyPart, tailPart, arm, leg, ear };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            tail.GetChild(0).localRotation = tail.GetChild(1).localRotation = Quaternion.Euler(0f, 90f, 0f);
            ears = Pair(parts[5], skull, V(0.043f, 0.05f, -0.006f), V(-8f, 0f, -34f));
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, flick = Mathf.Max(0f, Mathf.Sin(age * 0.9f + i * 2f) - 0.96f) * 300f;
                ears[i].localRotation = Quaternion.Euler(-8f - run * 24f - sleep * 26f, 0f, side * (-34f - sleep * 34f + (happy ? 14f : 0f) + flick));
            }
        }

        protected override void Fall()
        {
            base.Fall();
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Blow(ears[i], Quaternion.Euler(-26f, 0f, side * -70f), Quaternion.Euler(-6f, 0f, side * (-10f + Flutter(i) * 8f)));
            }
        }
    }
}
