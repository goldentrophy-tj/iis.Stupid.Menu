/*
 * ii's Stupid Menu  Modules/Classes/Pets/Cubone.cs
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
    public sealed class Cubone : TwoLegPet
    {
        public Cubone(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Hips => V(0f, 0.05f, 0f);
        protected override Vector3 Neck => V(0f, 0.142f, 0f);
        protected override Vector3 HeadAt => V(0f, 0.058f, 0.006f);
        protected override Vector3 TailAt => V(0f, 0.045f, -0.052f);
        protected override Vector3 ArmAt => V(0.046f, 0.128f, 0.004f);
        protected override Vector3 LegAt => V(0.042f, 0.036f, 0.002f);
        protected override float SitDrop => 0.016f;
        protected override float ArmOut => 38f;
        protected override float ArmsUp => 98f;

        protected override Part[] Sculpt()
        {
            Color brown = C(204, 152, 94), shade = C(164, 114, 66), cream = C(242, 228, 194), bone = C(222, 226, 230), dim = C(166, 172, 184), line = C(44, 36, 34), dark = C(56, 50, 52);
            Color Fur(Vector3 n) => Over(brown, shade, Mathf.Clamp01(-n.y * 1.3f - 0.2f));
            Color Bone(Vector3 n) => Over(bone, dim, Mathf.Clamp01(-n.y * 1.1f - 0.1f));

            Part headPart = new Part { name = "Head", columns = 88, rows = 58, size = 512, line = line, faceFront = 0f, faceTop = 1f, paint = (p, n) => Bone(n) };
            headPart.shape = p =>
            {
                Vector3 m = Mirror(p);
                float d = Oval(p, V(0f, 0.012f, -0.006f), V(0.066f, 0.056f, 0.062f));
                d = Join(d, Limb(p, V(0f, -0.008f, 0.03f), V(0f, -0.032f, 0.078f), 0.04f, 0.0285f), 0.02f);
                d = Join(d, Oval(m, V(0.05f, -0.018f, -0.008f), V(0.024f, 0.02f, 0.034f)), 0.02f);
                return Join(d, Limb(m, V(0.044f, 0.03f, 0.03f), V(0.056f, 0.004f, 0.026f), 0.012f, 0.012f), 0.012f);
            };
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                if (p.z > 0.074f)
                {
                    color = Over(color, dark, Fill(Ring(x + (y + 0.03f) * 0.45f, y, 0.0135f, -0.024f, 0.0052f, 0.0095f)));
                    return Over(color, line, Fill(Stroke(x, y, 0f, -0.049f, 0.02f, -0.047f, 0.0009f, 0.0004f)));
                }
                float tilt = x + (y - 0.006f) * 0.3f, hole = Ring(tilt, y, 0.0435f, 0.008f, 0.0155f, 0.0205f), brow = y - 0.019f - (x - 0.04f) * 0.42f;
                color = Over(color, dim, Fill(hole - 0.004f));
                color = Over(color, brown, Fill(hole));
                if (look == 0)
                {
                    float white = Mathf.Max(Ring(tilt, y, 0.0425f, 0.004f, 0.0105f, 0.0145f), brow);
                    color = Over(color, Color.white, Fill(white));
                    color = Over(color, dark, Fill(Mathf.Max(Ring(tilt, y, 0.0405f, 0.003f, 0.006f, 0.011f), brow)));
                    color = Over(color, Color.white, Fill(Ring(tilt, y, 0.039f, 0.008f, 0.0024f, 0.0032f)));
                    color = Over(color, line, Fill(Mathf.Max(Mathf.Abs(brow) - 0.0012f, hole)));
                }
                else
                    color = Over(color, line, Fill(Arc(x, y, 0.0435f, look == 1 ? 0.013f : 0f, 0.0105f, look == 1 ? 215f : 25f, look == 1 ? 325f : 155f, 0.0016f)));
                return Over(color, line, Fill(Mathf.Abs(hole) - 0.001f));
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.085f, 0f), columns = 52, rows = 36, size = 256, line = line };
            bodyPart.shape = p => Join(Oval(p, V(0f, 0.072f, 0.002f), V(0.063f, 0.054f, 0.056f)), Oval(p, V(0f, 0.12f, 0f), V(0.047f, 0.044f, 0.042f)), 0.04f);
            bodyPart.paint = (p, n) =>
            {
                if (p.z < 0f)
                    return Fur(n);
                float belly = Ring(p.x, p.y, 0f, 0.082f, 0.045f, 0.052f);
                return Over(Over(Fur(n), cream, Fill(belly)), line, Fill(Mathf.Abs(belly) - 0.0007f));
            };

            Part tailPart = Tube("Tail", new[] { V(0f, 0.004f, 0.016f), V(0f, -0.018f, -0.03f), V(0f, -0.022f, -0.066f), V(0f, -0.01f, -0.09f) }, along => Mathf.Lerp(0.03f, 0.003f, along), (along, n) => Fur(n), line, 24, 24);
            Part arm = new Part { name = "Arm", center = V(0f, -0.028f, 0f), columns = 28, rows = 24, size = 64, line = line };
            arm.shape = p => Join(Limb(p, Vector3.zero, V(0f, -0.046f, 0.004f), 0.0165f, 0.0145f), Oval(p, V(0f, -0.054f, 0.008f), V(0.015f, 0.014f, 0.0165f)), 0.008f);
            arm.paint = (p, n) => Fur(n);
            Part leg = new Part { name = "Leg", center = V(0f, -0.012f, 0.006f), columns = 40, rows = 28, size = 96, line = line };
            leg.shape = p => Join(Oval(p, V(0f, -0.002f, 0f), V(0.03f, 0.034f, 0.034f)), Oval(p, V(-0.002f, -0.026f, 0.018f), V(0.0185f, 0.0105f, 0.028f)), 0.012f);
            leg.paint = (p, n) => p.z > 0.034f && p.y < -0.018f ? C(246, 244, 238) : Fur(n);

            Part horn = Tube("Horn", new[] { V(0f, -0.01f, 0f), V(0.003f, 0.014f, 0f), V(0.014f, 0.036f, 0f) }, along => Mathf.Lerp(0.0165f, 0.0085f, along), (along, n) => Bone(n), line, 16, 16);
            Part fang = Tube("Fang", new[] { V(0f, 0.006f, 0f), V(0f, -0.006f, 0.001f), V(0f, -0.019f, 0.003f) }, along => Mathf.Lerp(0.0095f, 0.0015f, along), (along, n) => Bone(n), line, 14, 12);
            Part club = new Part { name = "Club", center = V(0f, -0.03f, 0f), columns = 32, rows = 40, size = 96, line = line };
            club.shape = p =>
            {
                Vector3 m = Mirror(p);
                float d = Limb(p, V(0f, 0.02f, 0f), V(0f, -0.08f, 0f), 0.0085f, 0.0085f);
                d = Join(d, Oval(m, V(0.009f, 0.026f, 0f), V(0.0105f, 0.0105f, 0.0105f)), 0.008f);
                return Join(d, Oval(m, V(0.0125f, -0.088f, 0f), V(0.0145f, 0.0145f, 0.0135f)), 0.01f);
            };
            club.paint = (p, n) => Bone(n);
            return new[] { headPart, bodyPart, tailPart, arm, leg, horn, fang, club };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            Pair(parts[5], skull, V(0.04f, 0.05f, -0.012f), V(-6f, 0f, -20f));
            Pair(parts[5], skull, V(0.058f, 0f, -0.022f), V(-14f, 0f, -72f));
            Pair(parts[6], skull, V(0.026f, -0.05f, 0.052f), Vector3.zero);
            Transform hand = Joint("Hand", arms[0], V(0f, -0.056f, 0.03f));
            hand.localRotation = Quaternion.Euler(-62f, 0f, 18f);
            Add(parts[7], hand);
        }
    }
}
