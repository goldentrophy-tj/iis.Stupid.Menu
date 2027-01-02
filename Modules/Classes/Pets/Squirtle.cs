/*
 * ii's Stupid Menu  Modules/Classes/Pets/Squirtle.cs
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
    public sealed class Squirtle : TwoLegPet
    {
        public Squirtle(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Hips => V(0f, 0.055f, 0f);
        protected override Vector3 Neck => V(0f, 0.144f, 0.006f);
        protected override Vector3 HeadAt => V(0f, 0.054f, 0.01f);
        protected override Vector3 TailAt => V(0f, 0.058f, -0.058f);
        protected override Vector3 ArmAt => V(0.05f, 0.128f, 0.012f);
        protected override Vector3 LegAt => V(0.044f, 0.046f, 0.008f);
        protected override float SitDrop => 0.02f;
        protected override float ArmOut => 48f;

        protected override Part[] Sculpt()
        {
            Color blue = C(128, 200, 220), shade = C(84, 152, 184), yellow = C(246, 226, 142), dim = C(212, 184, 100), brown = C(200, 118, 62), dark = C(140, 74, 40), rim = C(248, 246, 238), line = C(36, 46, 56), ink = C(28, 24, 30);
            Color Skin(Vector3 n) => Over(blue, shade, Mathf.Clamp01(-n.y * 1.3f - 0.2f));

            Part headPart = new Part { name = "Head", columns = 80, rows = 52, size = 384, line = line, faceFront = 0f, faceTop = 1f, paint = (p, n) => Skin(n) };
            headPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.01f, -0.002f), V(0.063f, 0.061f, 0.062f));
                d = Join(d, Oval(Mirror(p), V(0.026f, -0.022f, 0.012f), V(0.042f, 0.032f, 0.05f)), 0.025f);
                return Join(d, Oval(p, V(0f, -0.015f, 0.05f), V(0.03f, 0.017f, 0.022f)), 0.02f);
            };
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                if (look == 0)
                {
                    float white = Ring(x, y, 0.0365f, 0.011f, 0.0135f, 0.0195f), iris = Mathf.Max(Ring(x, y, 0.0335f, 0.01f, 0.0105f, 0.0185f), white);
                    color = Over(color, Color.white, Fill(white));
                    color = Over(color, Color.Lerp(C(196, 62, 84), C(66, 22, 36), Mathf.Clamp01((y - 0.002f) * 70f)), Fill(iris));
                    color = Over(color, ink, Fill(Mathf.Max(Ring(x, y, 0.0325f, 0.013f, 0.0055f, 0.0125f), white)));
                    color = Over(color, Color.white, Fill(Ring(p.x, y, (p.x < 0f ? -0.0335f : 0.0335f) - 0.001f, 0.0215f, 0.0044f, 0.0056f)));
                    color = Over(color, ink, Fill(Mathf.Abs(white) - 0.0009f));
                    color = Over(color, ink, Fill(Stroke(x, y, 0.026f, 0.029f, 0.045f, 0.0295f, 0.0014f, 0.0008f)));
                }
                else
                    color = Eyes(color, p, look, 0.0355f, 0.009f, 0.0135f, 0.018f, ink, ink);
                color = Over(color, line, Fill(Ring(x, y, 0.0055f, -0.006f, 0.0011f, 0.0017f)));
                return look < 2 ? Over(color, line, Fill(Mathf.Min(Arc(x, y, 0.0105f, -0.028f, 0.0125f, 40f, 140f, 0.001f), Stroke(x, y, 0.0195f, -0.02f, 0.042f, -0.0145f, 0.001f, 0.0006f)))) : Grin(color, x, y, -0.0195f, 0.029f, 0.023f, C(150, 42, 56), C(236, 120, 132), line);
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.095f, 0.004f), columns = 64, rows = 48, size = 320, line = line };
            bodyPart.shape = p => Join(Oval(p, V(0f, 0.082f, 0.006f), V(0.056f, 0.053f, 0.046f)), Oval(p, V(0f, 0.122f, 0.004f), V(0.048f, 0.036f, 0.038f)), 0.03f);
            bodyPart.paint = (p, n) =>
            {
                float x = Mathf.Abs(p.x);
                Color color = Over(yellow, dim, Mathf.Clamp01(-n.y * 1.2f - 0.1f));
                float lines = Mathf.Min(Mathf.Min(Stroke(x, p.y, 0f, 0.034f, 0f, 0.152f, 0.0007f, 0.0007f), Stroke(x, p.y, 0f, 0.128f, 0.032f, 0.126f, 0.0007f, 0.0007f)), Mathf.Min(Stroke(x, p.y, 0f, 0.092f, 0.034f, 0.09f, 0.0007f, 0.0007f), Stroke(x, p.y, 0f, 0.056f, 0.027f, 0.058f, 0.0007f, 0.0007f)));
                lines = Mathf.Min(lines, Mathf.Min(Mathf.Min(Stroke(x, p.y, 0.032f, 0.126f, 0.034f, 0.09f, 0.0007f, 0.0007f), Stroke(x, p.y, 0.034f, 0.09f, 0.027f, 0.058f, 0.0007f, 0.0007f)), Mathf.Min(Stroke(x, p.y, 0.034f, 0.09f, 0.06f, 0.092f, 0.0007f, 0.0007f), Stroke(x, p.y, 0.027f, 0.058f, 0.046f, 0.046f, 0.0007f, 0.0007f))));
                return Over(color, line, Fill(lines));
            };

            Part shell = new Part { name = "Shell", center = V(0f, 0.098f, -0.03f), columns = 56, rows = 40, size = 256, line = line };
            shell.shape = p => Mathf.Max(Oval(p, V(0f, 0.1f, -0.024f), V(0.066f, 0.066f, 0.058f)), p.z + 0.018f);
            shell.paint = (p, n) =>
            {
                float x = Mathf.Abs(p.x), y = p.y - 0.1f, middle = Mathf.Max(x * 0.87f + Mathf.Abs(y) * 0.5f, Mathf.Abs(y)) - 0.026f;
                float lines = Mathf.Min(Mathf.Abs(middle), middle < 0f ? 1f : Mathf.Min(Stroke(x, y, 0.03f, 0f, 0.07f, 0f, 0.0004f, 0.0004f), Stroke(x, Mathf.Abs(y), 0.015f, 0.026f, 0.036f, 0.062f, 0.0004f, 0.0004f)));
                return Over(Over(brown, dark, Mathf.Clamp01(-n.y * 1.1f)), Over(dark, line, 0.4f), Fill(lines - 0.001f));
            };
            Part rimPart = new Part { name = "Rim", center = V(0f, 0.1f, -0.014f), columns = 56, rows = 20, size = 64, line = line, paint = (p, n) => rim };
            rimPart.shape = p => Oval(p, V(0f, 0.1f, -0.014f), V(0.071f, 0.071f, 0.011f));

            Part tailPart = Tube("Tail", new[] { V(0f, 0f, 0.02f), V(0f, -0.014f, -0.022f), V(0f, 0.004f, -0.068f), V(0f, 0.046f, -0.09f), V(0f, 0.088f, -0.066f), V(0f, 0.082f, -0.028f), V(0f, 0.05f, -0.028f), V(0f, 0.044f, -0.054f), V(0f, 0.06f, -0.058f) },
                along => along < 0.55f ? Mathf.Lerp(0.019f, 0.0245f, along / 0.55f) : Mathf.Lerp(0.0245f, 0.011f, (along - 0.55f) / 0.45f), (along, n) => Skin(n), line, 18, 44);

            Part arm = new Part { name = "Arm", center = V(0f, -0.028f, 0f), columns = 28, rows = 24, size = 48, line = line, paint = (p, n) => Skin(n) };
            arm.shape = p => Join(Join(Limb(p, Vector3.zero, V(0f, -0.044f, 0.006f), 0.0185f, 0.0145f), Oval(p, V(0f, -0.052f, 0.008f), V(0.0155f, 0.0145f, 0.0145f)), 0.008f), Limb(Mirror(p), V(0.006f, -0.056f, 0.01f), V(0.0115f, -0.07f, 0.012f), 0.0065f, 0.0025f), 0.005f);
            Part leg = new Part { name = "Leg", center = V(0f, -0.018f, 0.006f), columns = 32, rows = 24, size = 48, line = line, paint = (p, n) => Skin(n) };
            leg.shape = p => Join(Join(Limb(p, V(0f, 0.006f, 0f), V(-0.004f, -0.028f, 0.002f), 0.0255f, 0.021f), Oval(p, V(-0.005f, -0.036f, 0.012f), V(0.0215f, 0.0105f, 0.0285f)), 0.012f), Limb(Mirror(p + V(0.005f, 0f, 0f)), V(0.01f, -0.038f, 0.03f), V(0.0125f, -0.042f, 0.044f), 0.0075f, 0.003f), 0.005f);
            return new[] { headPart, bodyPart, tailPart, arm, leg, shell, rimPart };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            Add(parts[5], chest);
            Add(parts[6], chest);
        }
    }
}
