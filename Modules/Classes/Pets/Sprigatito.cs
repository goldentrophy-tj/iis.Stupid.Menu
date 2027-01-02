/*
 * ii's Stupid Menu  Modules/Classes/Pets/Sprigatito.cs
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
    public sealed class Sprigatito : FourLegPet
    {
        private Transform[] ears;

        public Sprigatito(Transform holder) : base(holder) { }

        protected override Vector3 Hips => V(0f, 0.09f, -0.06f);
        protected override Vector3 Neck => V(0f, 0.146f, 0.044f);
        protected override Vector3 HeadAt => V(0f, 0.056f, 0.014f);
        protected override Vector3 TailAt => V(0f, 0.116f, -0.084f);
        protected override Vector3 FrontLegAt => V(0.024f, 0.082f, 0.032f);
        protected override Vector3 BackLegAt => V(0.028f, 0.082f, -0.058f);
        protected override float SitDrop => 0.03f;
        protected override float SleepDrop => 0.042f;

        protected override Part[] Sculpt()
        {
            Color pale = C(220, 238, 196), shade = C(166, 194, 144), green = C(96, 172, 62), dark = C(58, 124, 54), rose = C(204, 92, 112), line = C(40, 62, 40), ink = C(28, 26, 30);
            Color Fur(Vector3 n) => Over(pale, shade, Mathf.Clamp01(-n.y * 1.3f - 0.2f));

            Part headPart = new Part { name = "Head", columns = 72, rows = 46, size = 384, line = line, faceFront = 0f, faceTop = 1f, paint = (p, n) => Fur(n) };
            headPart.shape = p => Join(Oval(p, V(0f, 0.004f, 0f), V(0.073f, 0.058f, 0.061f)), Oval(Mirror(p), V(0.034f, -0.018f, 0.006f), V(0.046f, 0.036f, 0.05f)), 0.03f);
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                float mask = Mathf.Max(Join(Ring(x, y, 0.034f, 0.006f, 0.031f, 0.029f), Ring(x, y, 0f, -0.012f, 0.026f, 0.017f), 0.01f), y - 0.013f - x * 0.62f);
                mask = Mathf.Min(mask, Mathf.Max(Stroke(x, y, 0.05f, 0.006f, 0.066f, 0.02f, 0.013f, 0.003f), -1f));
                color = Over(color, Over(green, dark, Mathf.Clamp01((y - 0.014f) * 30f) * 0.5f), Fill(mask));
                if (look == 0)
                {
                    float white = Ring(x, y, 0.0365f, 0.004f, 0.0165f, 0.0205f);
                    color = Over(color, Color.white, Fill(white));
                    color = Over(color, Color.Lerp(C(232, 160, 172), rose, Mathf.Clamp01((y + 0.012f) * 60f)), Fill(Ring(x, y, 0.0345f, 0.004f, 0.0128f, 0.0178f)));
                    color = Over(color, ink, Fill(Ring(x, y, 0.0335f, 0.003f, 0.0052f, 0.0105f)));
                    color = Over(color, Color.white, Fill(Ring(p.x, y, (p.x < 0f ? -0.0345f : 0.0345f) - 0.004f, 0.0125f, 0.0042f, 0.005f)));
                    color = Over(color, ink, Fill(Mathf.Abs(white) - 0.0011f));
                }
                else
                    color = Eyes(color, p, look, 0.0355f, 0.004f, 0.0155f, 0.02f, ink, ink);
                color = Over(color, C(226, 116, 128), Fill(Mathf.Max(Ring(x, y, 0f, -0.0105f, 0.0056f, 0.005f), y + 0.0088f)));
                if (look < 2)
                    return Smile(color, x, y, -0.0215f, 0.0085f, line);
                color = Grin(color, x, y, -0.0205f, 0.0145f, 0.0205f, C(110, 58, 96), C(196, 124, 150), line);
                return Over(color, Color.white, Fill(Mathf.Max(Mathf.Abs(x - 0.0088f) + (-0.0175f - y) * 0.42f - 0.0025f, y + 0.0192f)));
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.1f, -0.014f), columns = 48, rows = 32, size = 96, line = line, paint = (p, n) => Fur(n) };
            bodyPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.094f, -0.052f), V(0.04f, 0.04f, 0.044f));
                d = Join(d, Oval(p, V(0f, 0.1f, 0.016f), V(0.035f, 0.039f, 0.043f)), 0.05f);
                return Join(d, Limb(p, V(0f, 0.12f, 0.03f), V(0f, 0.15f, 0.044f), 0.026f, 0.021f), 0.03f);
            };

            Part tailPart = Tube("Tail", new[] { V(0f, -0.004f, 0.012f), V(0f, 0.004f, -0.024f), V(0f, 0.024f, -0.06f), V(0f, 0.046f, -0.094f), V(0f, 0.082f, -0.124f) }, along => 0.0015f + Mathf.Sin(Mathf.Clamp01(along * 0.93f + 0.07f) * Mathf.PI) * 0.034f, (along, n) => Fur(n), line, 24, 32);
            Part Leg(bool front)
            {
                Part leg = new Part { name = "Leg", center = V(0f, -0.04f, 0f), columns = 28, rows = 24, size = 48, line = line, paint = (p, n) => Fur(n) };
                leg.shape = p => Join(Limb(p, Vector3.zero, V(0f, -0.062f, 0f), front ? 0.0175f : 0.0215f, 0.0145f), Oval(p, V(0f, -0.071f, 0.006f), V(0.0175f, 0.0115f, 0.0215f)), 0.012f);
                return leg;
            }

            Part leaf = new Part { name = "Leaf", center = V(0f, 0.022f, 0f), columns = 24, rows = 20, size = 64, line = line };
            leaf.shape = p => Leaf(p, 0.032f, 0.05f, 0.0095f);
            leaf.paint = (p, n) => Over(green, dark, Fill(Mathf.Abs(p.x) - 0.0008f) * 0.7f);
            Part ear = new Part { name = "Ear", center = V(0f, 0.034f, 0f), columns = 36, rows = 32, size = 160, line = line };
            ear.shape = p => Leaf(p, 0.076f, 0.116f, 0.022f);
            ear.paint = (p, n) => p.z > 0f ? Over(Over(green, dark, 0.25f), Fur(n), Fill(Leaf(p.x, p.y + 0.004f, 0.052f, 0.096f))) : green;
            Part cheek = Tube("Cheek", new[] { V(-0.014f, 0f, 0f), V(0.008f, -0.003f, 0f), V(0.024f, 0.003f, 0f), V(0.034f, 0.016f, 0f) }, along => Mathf.Lerp(0.0165f, 0.001f, along), (along, n) => Fur(n), line, 14, 16);
            return new[] { headPart, bodyPart, tailPart, Leg(true), Leg(false), leaf, ear, cheek };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            for (int i = 0; i < 7; i++)
            {
                float turn = i * 360f / 7f;
                Transform leaf = Joint("Leaf", chest, V(0f, 0.146f, 0.044f) + Quaternion.Euler(0f, turn, 0f) * V(0f, 0f, 0.016f));
                leaf.localRotation = Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(132f, 0f, 0f);
                Add(parts[5], leaf);
            }
            Pair(parts[7], skull, V(0.066f, 0.002f, 0f), V(0f, 14f, 8f));
            Pair(parts[7], skull, V(0.068f, -0.014f, 0.002f), V(180f, -14f, -8f));
            Pair(parts[7], skull, V(0.06f, -0.03f, 0.004f), V(180f, -14f, 28f));
            ears = Pair(parts[6], skull, V(0.041f, 0.016f, -0.008f), V(-6f, 0f, -22f));
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, flick = Mathf.Max(0f, Mathf.Sin(age * 0.8f + i * 2.4f) - 0.96f) * 300f;
                ears[i].localRotation = Quaternion.Euler(-6f - run * 20f, 0f, side * (-20f - sleep * 22f + (happy ? 8f : 0f) - flick));
            }
        }
    }
}
