/*
 * ii's Stupid Menu  Modules/Classes/Pets/Jigglypuff.cs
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
    public sealed class Jigglypuff : TwoLegPet
    {
        private Transform[] ears;

        public Jigglypuff(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        public override Vector3 Ribs => V(0f, 0.09f, 0f);
        public override Vector3 ScruffPoint => V(0f, 0.15f, -0.05f);
        protected override Vector3 Hips => V(0f, 0.03f, 0f);
        protected override Vector3 Neck => V(0f, 0.105f, 0f);
        protected override Vector3 HeadAt => Vector3.zero;
        protected override Vector3 ArmAt => V(0.076f, 0.09f, 0.022f);
        protected override Vector3 LegAt => V(0.036f, 0.02f, 0.014f);
        protected override float SitDrop => 0.012f;
        protected override float ArmOut => 74f;

        protected override Part[] Sculpt()
        {
            Color pink = C(252, 206, 216), shade = C(226, 156, 180), black = C(62, 58, 68), teal = C(26, 138, 154), aqua = C(104, 214, 214), line = C(86, 44, 58), ink = C(28, 24, 32);
            Color Fur(Vector3 n) => Over(pink, shade, Mathf.Clamp01(-n.y * 1.2f - 0.25f));

            Part ball = new Part { name = "Head", columns = 104, rows = 72, size = 512, line = line, faceFront = 0f, faceTop = 1f, paint = (p, n) => Fur(n), shape = p => Oval(p, V(0f, 0f, 0f), V(0.09f, 0.087f, 0.084f)) };
            ball.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                if (look == 0)
                {
                    float white = Ring(x, y, 0.0415f, 0.0075f, 0.0235f, 0.0265f);
                    color = Over(color, Color.white, Fill(white));
                    color = Over(color, Color.Lerp(aqua, teal, Mathf.Clamp01((y + 0.012f) * 34f)), Fill(Ring(x, y, 0.0395f, 0.0065f, 0.0182f, 0.021f)));
                    color = Over(color, C(16, 84, 104), Fill(Ring(x, y, 0.0385f, 0.0085f, 0.0105f, 0.0135f)));
                    color = Over(color, Color.white, Fill(Ring(p.x, y, (p.x < 0f ? -0.0395f : 0.0395f) + 0.0055f, 0.0165f, 0.0064f, 0.0068f)));
                    color = Over(color, line, Fill(Mathf.Abs(white) - 0.001f));
                }
                else
                    color = Eyes(color, p, look, 0.0405f, 0.006f, 0.0205f, 0.024f, ink, ink);
                return look < 2 ? Over(color, line, Fill(Arc(x, y, 0f, -0.0235f, 0.0125f, 225f, 315f, 0.0011f))) : Grin(color, x, y, -0.0285f, 0.0165f, 0.0215f, C(140, 36, 52), C(240, 112, 122), line);
            };

            Part core = new Part { name = "Core", center = V(0f, 0.1f, 0f), columns = 8, rows = 6, size = 16, line = line, paint = (p, n) => pink, shape = p => Oval(p, V(0f, 0.1f, 0f), V(0.02f, 0.02f, 0.02f)) };
            Part arm = Tube("Arm", new[] { V(0.008f, 0.012f, 0f), V(0f, -0.012f, 0.003f), V(0.002f, -0.042f, 0.004f) }, along => Mathf.Lerp(0.0195f, 0.0075f, along * along), (along, n) => Fur(n), line, 20, 20);
            Part leg = new Part { name = "Leg", center = V(-0.004f, -0.008f, 0.012f), columns = 32, rows = 22, size = 48, line = line, paint = (p, n) => Fur(n), shape = p => Join(Oval(p, V(0f, 0f, 0f), V(0.02f, 0.016f, 0.02f)), Oval(p, V(-0.006f, -0.0085f, 0.016f), V(0.0215f, 0.0115f, 0.0365f)), 0.014f) };

            Part ear = new Part { name = "Ear", center = V(0f, 0.032f, 0f), columns = 32, rows = 28, size = 128, line = line };
            ear.shape = p => Leaf(p, 0.084f, 0.118f, 0.024f);
            ear.paint = (p, n) => p.z > 0f ? Over(Fur(n), black, Fill(Leaf(p.x, p.y - 0.004f, 0.056f, 0.096f))) : Fur(n);
            Part curl = Tube("Curl", new[] { V(0.006f, -0.014f, -0.03f), V(0.004f, 0.022f, -0.014f), V(0f, 0.032f, 0.014f), V(-0.004f, 0.018f, 0.038f), V(0.002f, -0.006f, 0.046f), V(0.016f, -0.012f, 0.042f), V(0.018f, 0.002f, 0.042f) }, along => along < 0.4f ? Mathf.Lerp(0.0225f, 0.0275f, along / 0.4f) : Mathf.Lerp(0.0275f, 0.0085f, (along - 0.4f) / 0.6f), (along, n) => Fur(n), line, 22, 36);
            return new[] { ball, core, null, arm, leg, ear, curl };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            ears = Pair(parts[5], skull, V(0.052f, 0.03f, -0.008f), V(-6f, 0f, -34f));
            Transform curl = Joint("Curl", skull, V(0f, 0.07f, 0.02f));
            curl.localScale = Vector3.one * 1.35f;
            Add(parts[6], curl);
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            float bounce = Mathf.Abs(Mathf.Sin(stride * 0.5f)) * walk, squash = (Mathf.Cos(stride) * walk + (happy ? Mathf.Sin(age * 18f) : 0f)) * 0.07f + breath * 0.012f + sleep * 0.1f;
            Vector3 lift = V(0f, bounce * 0.055f, 0f);
            body.localPosition += lift;
            body.localRotation *= Quaternion.Slerp(Quaternion.identity, head.localRotation, 0.5f);
            body.localScale = V(1f + squash * 0.6f, 1f - squash, 1f + squash * 0.6f);
            head.localRotation = Quaternion.identity;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                legs[i].localPosition += lift;
                ears[i].localRotation = Quaternion.Euler(-6f - run * 14f, 0f, side * (-34f - sleep * 16f + Mathf.Sin(age * 1.8f + i) * 2f));
            }
        }

        // She takes a deep breath and comes down like a balloon
        protected override void Fall()
        {
            float full = 1f + air * (0.08f + drop * 0.22f + Mathf.Sin(age * 5f) * 0.02f), sway = Mathf.Sin(age * 2.2f);
            body.localScale *= full;
            Tumble(Quaternion.Euler(-10f, 0f, 0f), Quaternion.Euler(-8f + Mathf.Sin(age * 1.7f) * 7f, sway * 10f, sway * 12f));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Blow(arms[i], Quaternion.Euler(0f, 0f, side * 50f), Quaternion.Euler(0f, 0f, side * (104f + Mathf.Sin(age * 6f + i) * 12f)));
                Dangle(i, Quaternion.Euler(16f, 0f, 0f), Quaternion.Euler(Mathf.Sin(age * 6f + i * 3f) * 16f, 0f, side * 10f));
                Blow(ears[i], Quaternion.Euler(-16f, 0f, side * -54f), Quaternion.Euler(-4f, 0f, side * (-16f + Flutter(i) * 6f)));
            }
            Land();
        }
    }
}
