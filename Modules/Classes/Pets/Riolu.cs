/*
 * ii's Stupid Menu  Modules/Classes/Pets/Riolu.cs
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
    public sealed class Riolu : TwoLegPet
    {
        private Transform[] locks;

        public Riolu(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Hips => V(0f, 0.085f, 0f);
        protected override Vector3 Neck => V(0f, 0.168f, 0f);
        protected override Vector3 HeadAt => V(0f, 0.052f, 0.004f);
        protected override Vector3 TailAt => V(0f, 0.09f, -0.034f);
        protected override Vector3 ArmAt => V(0.028f, 0.152f, 0f);
        protected override Vector3 LegAt => V(0.021f, 0.078f, 0f);
        protected override float SitDrop => 0.052f;
        protected override float ArmOut => 26f;

        protected override Part[] Sculpt()
        {
            Color blue = C(130, 196, 232), shade = C(78, 146, 196), black = C(92, 92, 98), dark = C(60, 60, 68), yellow = C(244, 222, 120), line = C(30, 38, 48), ink = C(26, 24, 28);
            Color Fur(Vector3 n) => Over(blue, shade, Mathf.Clamp01(-n.y * 1.3f - 0.2f));
            Color Dark(Vector3 n) => Over(black, dark, Mathf.Clamp01(-n.y * 1.3f - 0.1f));

            Part headPart = new Part { name = "Head", columns = 88, rows = 60, size = 384, line = line, faceFront = -0.03f, faceTop = 1f, paint = (p, n) => Fur(n) };
            headPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.008f, -0.002f), V(0.057f, 0.053f, 0.055f));
                d = Join(d, Oval(Mirror(p), V(0.02f, -0.018f, 0.014f), V(0.034f, 0.028f, 0.04f)), 0.025f);
                return Join(d, Limb(p, V(0f, -0.012f, 0.04f), V(0f, -0.009f, 0.064f), 0.019f, 0.0105f), 0.02f);
            };
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y, mask = Mathf.Max(Join(Ring(x, y, 0.036f, 0.007f, 0.036f, 0.0205f), Ring(x, y, 0f, -0.002f, 0.0135f, 0.0145f), 0.01f), -p.z - 0.022f);
                color = Over(color, black, Fill(mask));
                color = Over(color, line, Fill(Mathf.Abs(mask) - 0.0006f));
                if (p.z < 0f)
                    return color;
                if (look == 0)
                {
                    float white = Mathf.Max(Ring(x, y, 0.0315f, 0.006f, 0.0155f, 0.0145f), y - 0.0105f - (x - 0.02f) * 0.42f);
                    color = Over(color, Color.white, Fill(white));
                    color = Over(color, C(236, 96, 44), Fill(Mathf.Max(Ring(x, y, 0.0275f, 0.005f, 0.0088f, 0.0135f), white)));
                    color = Over(color, ink, Fill(Mathf.Max(Ring(x, y, 0.0268f, 0.005f, 0.0034f, 0.0075f), white)));
                    color = Over(color, ink, Fill(Mathf.Abs(white) - 0.001f));
                }
                else
                    color = Over(color, look == 1 ? ink : Color.white, Fill(Arc(x, y, 0.0305f, look == 1 ? 0.012f : -0.002f, 0.0125f, look == 1 ? 215f : 25f, look == 1 ? 325f : 155f, 0.0016f)));
                if (p.z > 0.062f)
                    color = Over(color, ink, Fill(Ring(x, y, 0f, -0.0035f, 0.0062f, 0.0042f)));
                return look < 2 ? Smile(color, x, y, -0.0215f, 0.0085f, line) : Grin(color, x, y, -0.021f, 0.0135f, 0.0145f, C(140, 44, 48), C(236, 120, 124), line);
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.12f, 0f), columns = 56, rows = 44, size = 192, line = line };
            bodyPart.shape = p => Join(Oval(p, V(0f, 0.092f, 0f), V(0.041f, 0.034f, 0.036f)), Limb(p, V(0f, 0.12f, 0f), V(0f, 0.164f, 0f), 0.026f, 0.021f), 0.03f);
            bodyPart.paint = (p, n) => p.y > 0.126f - Mathf.PingPong(Mathf.Atan2(p.x, p.z) * 7f / Mathf.PI + 0.5f, 1f) * 0.02f + 0.008f ? Dark(n) : Fur(n);
            Part collar = new Part { name = "Collar", center = V(0f, 0.166f, 0f), columns = 32, rows = 14, size = 48, line = line, shape = p => Oval(p, V(0f, 0.166f, 0f), V(0.028f, 0.0085f, 0.028f)), paint = (p, n) => yellow };

            Part tailPart = Tube("Tail", new[] { V(0f, -0.004f, 0.012f), V(0f, -0.008f, -0.03f), V(0f, 0.002f, -0.07f), V(0f, 0.03f, -0.104f), V(0f, 0.044f, -0.142f) }, along => along < 0.7f ? Mathf.Lerp(0.011f, 0.0205f, along / 0.7f) : Mathf.Lerp(0.0205f, 0.002f, (along - 0.7f) / 0.3f), (along, n) => Fur(n), line, 20, 28);

            Part arm = new Part { name = "Arm", center = V(0f, -0.045f, 0f), columns = 28, rows = 32, size = 96, line = line };
            arm.shape = p => Join(Join(Limb(p, Vector3.zero, V(0f, -0.058f, 0.004f), 0.0105f, 0.0135f), Oval(p, V(0f, -0.076f, 0.006f), V(0.0155f, 0.0155f, 0.0165f)), 0.01f), Oval(Mirror(p), V(0.0068f, -0.087f, 0.01f), V(0.0062f, 0.0075f, 0.0085f)), 0.003f);
            arm.paint = (p, n) => p.x < 0f ? Over(Fur(n), Color.white, Fill(Ring(p.z, p.y, 0.004f, -0.06f, 0.0085f, 0.0125f))) : Fur(n);
            Part leg = new Part { name = "Leg", center = V(0f, -0.04f, 0.002f), columns = 32, rows = 32, size = 64, line = line, paint = (p, n) => Dark(n) };
            leg.shape = p => Join(Join(Limb(p, V(0f, 0.004f, 0f), V(-0.002f, -0.054f, 0f), 0.0125f, 0.0135f), Oval(p, V(-0.003f, -0.0675f, 0.011f), V(0.0175f, 0.0105f, 0.0285f)), 0.01f), Oval(Mirror(p + V(0.003f, 0f, 0f)), V(0.0095f, -0.0675f, 0.032f), V(0.0068f, 0.0085f, 0.0105f)), 0.003f);

            Part ear = new Part { name = "Ear", center = V(0f, 0.02f, 0f), columns = 24, rows = 20, size = 48, line = line, shape = p => Leaf(p, 0.038f, 0.064f, 0.018f), paint = (p, n) => Fur(n) };
            Part lockPart = Tube("Lock", new[] { V(0f, 0.004f, 0f), V(0.012f, -0.014f, -0.002f), V(0.02f, -0.046f, -0.004f), V(0.02f, -0.078f, -0.002f) }, along => Mathf.Lerp(0.0085f, 0.0185f, Mathf.Sin(along * Mathf.PI * 0.62f)), (along, n) => Dark(n), line, 20, 24);
            return new[] { headPart, bodyPart, tailPart, arm, leg, collar, ear, lockPart };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            Add(parts[5], chest);
            Pair(parts[6], skull, V(0.03f, 0.032f, -0.006f), V(-6f, 0f, -14f));
            locks = Pair(parts[7], skull, V(0.05f, 0.012f, -0.012f), Vector3.zero);
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                locks[i].localRotation = Quaternion.Euler(run * 48f + Mathf.Sin(age * 1.6f + i) * 4f + swing * 10f, 0f, side * (6f + run * 22f + (happy ? 40f + Mathf.Sin(age * 12f) * 18f : 0f) + touched * side * 0.6f));
            }
        }

        protected override void Fall()
        {
            base.Fall();
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Blow(locks[i], Quaternion.Euler(6f, 0f, side * 2f), Quaternion.Euler(0f, 0f, side * (128f + Flutter(i) * 16f)));
            }
        }
    }
}
