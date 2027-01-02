/*
 * ii's Stupid Menu  Modules/Classes/Pets/Eevee.cs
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
    public sealed class Eevee : FourLegPet
    {
        private Transform[] ears;

        public Eevee(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Neck => V(0f, 0.172f, 0.058f);
        protected override Vector3 HeadAt => V(0f, 0.068f, 0.018f);
        protected override Vector3 TailAt => V(0f, 0.13f, -0.105f);
        protected override Vector3 FrontLegAt => V(0.03f, 0.09f, 0.045f);
        protected override Vector3 BackLegAt => V(0.036f, 0.09f, -0.072f);
        protected override Vector3 Hips => V(0f, 0.1f, -0.075f);
        protected override float SitDrop => 0.036f;
        protected override float SleepDrop => 0.05f;

        protected override Part[] Sculpt()
        {
            Color brown = C(200, 143, 78), shade = C(160, 104, 56), cream = C(244, 230, 190), dim = C(214, 194, 146), dark = C(84, 44, 26), line = C(66, 40, 26), ink = C(38, 22, 20);
            Color Fur(Vector3 n) => Over(brown, shade, Mathf.Clamp01(-n.y * 1.3f - 0.2f));

            Part headPart = new Part { name = "Head", columns = 72, rows = 46, size = 384, line = line, faceFront = 0f, faceTop = 1f };
            headPart.shape = p =>
            {
                Vector3 m = Mirror(p);
                float d = Oval(p, V(0f, 0.012f, 0f), V(0.074f, 0.064f, 0.066f));
                d = Join(d, Oval(m, V(0.032f, -0.022f, 0.008f), V(0.05f, 0.046f, 0.054f)), 0.03f);
                return Join(d, Oval(p, V(0f, -0.028f, 0.056f), V(0.022f, 0.014f, 0.012f)), 0.02f);
            };
            headPart.paint = (p, n) => Fur(n);
            for (int i = 0; i < 5; i++)
                headPart.tufts.Add((V((i - 2f) * 0.013f, 0.069f - Mathf.Abs(i - 2f) * 0.003f, 0.02f), V((i - 2f) * 0.3f, 0.7f, 0.45f), 0.026f, 0.014f));
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y, ex = 0.0405f, ey = 0.002f;
                if (look == 0)
                {
                    float shift = p.x < 0f ? -1f : 1f, eye = Ring(x, y, ex, ey, 0.014f, 0.0225f);
                    color = Over(color, Color.Lerp(C(150, 84, 52), ink, Mathf.Clamp01((y - ey + 0.012f) * 90f)), Fill(eye));
                    color = Over(color, ink, Fill(Mathf.Abs(eye) - 0.0011f));
                    color = Over(color, Color.white, Fill(Ring(p.x, y, shift * ex, ey + 0.0105f, 0.0047f, 0.0066f)));
                }
                else
                    color = Over(color, ink, Fill(Arc(x, y, ex, look == 1 ? ey + 0.012f : ey - 0.012f, 0.0155f, look == 1 ? 215f : 25f, look == 1 ? 325f : 155f, 0.002f)));
                color = Over(color, line, Fill(Stroke(x, y, 0.031f, 0.034f, 0.0265f, 0.0295f, 0.0012f, 0.0006f)));
                color = Over(color, ink, Fill(Ring(x, y, 0f, -0.0205f, 0.0044f, 0.003f)));
                if (look < 2)
                    return Over(color, line, Fill(Arc(x, y, 0.0085f, -0.0315f, 0.0085f, 195f, 350f, 0.001f)));
                float mouth = Mathf.Max(Ring(x, y, 0f, -0.0345f, 0.0135f, 0.0185f), y + 0.0345f - x * 0.15f);
                color = Over(color, C(200, 84, 78), Fill(mouth));
                return Over(color, line, Fill(Mathf.Abs(mouth) - 0.001f));
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.115f, -0.02f), columns = 48, rows = 32, size = 128, line = line, paint = (p, n) => Fur(n) };
            bodyPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.112f, -0.07f), V(0.05f, 0.05f, 0.054f));
                d = Join(d, Oval(p, V(0f, 0.12f, 0.02f), V(0.043f, 0.047f, 0.055f)), 0.05f);
                d = Join(d, Oval(Mirror(p), V(0.03f, 0.092f, -0.074f), V(0.032f, 0.04f, 0.04f)), 0.02f);
                return Join(d, Oval(p, V(0f, 0.155f, 0.045f), V(0.034f, 0.04f, 0.034f)), 0.03f);
            };

            Part ruff = new Part { name = "Ruff", center = V(0f, 0.152f, 0.044f), columns = 56, rows = 32, size = 192, line = line };
            ruff.shape = p =>
            {
                float d = Oval(p, V(0f, 0.158f, 0.042f), V(0.084f, 0.036f, 0.064f));
                d = Join(d, Oval(Mirror(p), V(0.046f, 0.148f, 0.05f), V(0.038f, 0.034f, 0.046f)), 0.02f);
                return Join(d, Oval(p, V(0f, 0.132f, 0.078f), V(0.04f, 0.044f, 0.032f)), 0.025f);
            };
            ruff.paint = (p, n) =>
            {
                Color color = Over(cream, dim, Mathf.Clamp01(-n.y * 1.2f - 0.05f));
                float x = Mathf.Abs(p.x);
                return p.z < 0.06f ? color : Over(color, C(150, 118, 78), Fill(Mathf.Min(Stroke(x, p.y, 0.03f, 0.158f, 0.036f, 0.132f, 0.0005f, 0.001f), Stroke(p.x, p.y, 0.006f, 0.152f, 0.01f, 0.128f, 0.0004f, 0.0009f))));
            };
            for (int i = 0; i < 11; i++)
            {
                float turn = Mathf.Lerp(-2.6f, 2.6f, i / 10f), front = Mathf.Max(0f, Mathf.Cos(turn));
                ruff.tufts.Add((V(Mathf.Sin(turn) * 0.074f, 0.142f - front * front * 0.03f, 0.044f + Mathf.Cos(turn) * 0.056f), V(Mathf.Sin(turn) * 0.7f, -1f, Mathf.Cos(turn) * 0.15f), 0.036f, 0.027f));
            }

            Part tailPart = new Part { name = "Tail", center = V(0f, 0.062f, -0.075f), columns = 40, rows = 40, size = 256, line = line };
            tailPart.shape = p =>
            {
                float d = Limb(p, Vector3.zero, V(0f, 0.03f, -0.045f), 0.012f, 0.032f);
                d = Join(d, Oval(p, V(0f, 0.06f, -0.078f), V(0.045f, 0.062f, 0.056f)), 0.03f);
                d = Join(d, Oval(p, V(0f, 0.108f, -0.092f), V(0.032f, 0.044f, 0.036f)), 0.03f);
                return Join(d, Limb(p, V(0f, 0.135f, -0.095f), V(0f, 0.186f, -0.082f), 0.018f, 0.002f), 0.02f);
            };
            tailPart.paint = (p, n) => Over(Fur(n), cream, Mathf.Clamp01((p.y - 0.112f - Mathf.PingPong(Mathf.Atan2(p.x, p.z + 0.09f) * 1.6f, 1f) * 0.022f) * 900f));

            Part Leg(bool front)
            {
                Part leg = new Part { name = "Leg", center = V(0f, -0.045f, 0f), columns = 32, rows = 28, size = 96, line = line };
                leg.shape = p => Join(Join(Limb(p, Vector3.zero, V(0f, -0.066f, 0f), front ? 0.022f : 0.027f, 0.0175f), Oval(p, V(0f, -0.077f, 0.007f), V(0.0215f, 0.0135f, 0.026f)), 0.012f), Oval(Mirror(p), V(0.0085f, -0.079f, 0.025f), V(0.0085f, 0.0105f, 0.0085f)), 0.004f);
                leg.paint = (p, n) => p.z > 0.02f && p.y < -0.066f ? Over(Fur(n), line, Fill(Mathf.Min(Stroke(Mathf.Abs(p.x), p.y, 0.0075f, -0.072f, 0.0075f, -0.086f, 0.0004f, 0.0008f), 1f))) : Fur(n);
                return leg;
            }

            Part ear = new Part { name = "Ear", center = V(0f, 0.06f, 0f), columns = 32, rows = 40, size = 128, line = line };
            ear.shape = p => Leaf(p, 0.058f, 0.135f, 0.022f);
            ear.paint = (p, n) => p.z > 0f ? Over(Fur(n), Color.Lerp(ink, dark, Mathf.Clamp01((p.y - 0.02f) * 25f)), Fill(Leaf(p.x, p.y - 0.004f, 0.04f, 0.112f))) : Fur(n);
            return new[] { headPart, bodyPart, tailPart, Leg(true), Leg(false), ruff, ear };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            Add(parts[5], chest);
            ears = Pair(parts[6], skull, V(0.044f, 0.044f, -0.01f), V(-6f, 0f, -34f));
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, flick = Mathf.Max(0f, Mathf.Sin(age * 0.8f + i * 2.4f) - 0.96f) * 300f;
                ears[i].localRotation = Quaternion.Euler(-6f - run * 26f - sleep * 20f, 0f, side * (-34f - sleep * 30f + (happy ? 12f : 0f) + flick));
            }
        }
    }
}
