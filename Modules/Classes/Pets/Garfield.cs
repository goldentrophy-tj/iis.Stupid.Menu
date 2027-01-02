/*
 * ii's Stupid Menu  Modules/Classes/Pets/Garfield.cs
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
    public sealed class Garfield : TwoLegPet
    {
        public Garfield(Transform holder) : base(holder) { }

        protected override Vector3 Hips => V(0f, 0.07f, 0f);
        protected override Vector3 Neck => V(0f, 0.158f, 0f);
        protected override Vector3 HeadAt => V(0f, 0.058f, 0.006f);
        protected override Vector3 TailAt => V(0f, 0.075f, -0.05f);
        protected override Vector3 ArmAt => V(0.05f, 0.142f, 0f);
        protected override Vector3 LegAt => V(0.028f, 0.062f, 0f);
        protected override float SitDrop => 0.034f;
        protected override float ArmOut => 24f;
        protected override float StepRate => 4.5f + pace * 3f;

        protected override Part[] Sculpt()
        {
            Color orange = C(250, 146, 40), shade = C(214, 108, 26), yellow = C(250, 214, 62), pink = C(238, 150, 146), line = C(44, 26, 18), ink = C(30, 22, 20);
            Color Fur(Vector3 n) => Over(orange, shade, Mathf.Clamp01(-n.y * 1.2f - 0.3f));

            // Rows of thin wedges that point away from the back
            float Bars(float x, float y, float edge, float reach, float gap, float rows)
            {
                float row = Mathf.Round(y / gap), at = Mathf.Abs(y - row * gap);
                return Mathf.Abs(row) > rows ? 1f : at - (x - edge + reach) / reach * gap * 0.3f;
            }

            Part headPart = new Part { name = "Head", columns = 88, rows = 58, size = 512, line = line, faceFront = 0.015f, faceTop = 1f };
            headPart.shape = p =>
            {
                Vector3 m = Mirror(p);
                float d = Oval(p, V(0f, 0f, 0f), V(0.074f, 0.064f, 0.062f));
                d = Join(d, Oval(m, V(0.036f, -0.018f, 0.004f), V(0.05f, 0.044f, 0.05f)), 0.03f);
                d = Join(d, Oval(m, V(0.019f, 0.024f, 0.038f), V(0.022f, 0.036f, 0.026f)), 0.008f);
                return Join(d, Oval(m, V(0.025f, -0.02f, 0.047f), V(0.034f, 0.0175f, 0.024f)), 0.006f);
            };
            headPart.paint = (p, n) =>
            {
                Color color = Fur(n);
                float side = Mathf.Abs(p.x), back = p.z < 0.02f ? Bars(side, p.y + 0.004f, 0.086f, 0.034f, 0.021f, 1f) : 1f;
                return Over(color, ink, Fill(back));
            };
            headPart.face = (p, look, color) =>
            {
                Color skin = color;
                float x = Mathf.Abs(p.x), y = p.y, eye = Ring(x, y, 0.0192f, 0.0245f, 0.0192f, 0.034f);
                float muzzle = Join(Ring(x, y, 0.026f, -0.0205f, 0.031f, 0.0155f), Ring(x, y, 0.05f, -0.004f, 0.0135f, 0.0135f), 0.01f);
                float lid = look == 0 ? y - 0.0115f : look == 1 ? y + 0.006f : 1f;
                color = Over(color, Over(orange, Color.white, look == 2 ? 1f : Fill(lid)), Fill(eye));
                if (look != 1)
                {
                    float pupil = look == 0 ? Mathf.Max(Ring(x, y, 0.0105f, 0.0095f, 0.0055f, 0.0075f), lid) : Ring(x, y, 0.0085f, 0.004f, 0.0042f, 0.006f);
                    color = Over(color, ink, Fill(Mathf.Max(pupil, eye)));
                }
                if (look != 2)
                    color = Over(color, ink, Fill(Mathf.Max(Mathf.Abs(lid) - 0.0011f, eye)));
                color = Over(color, line, Fill(Mathf.Abs(eye) - 0.0009f));

                color = Over(skin, color, Mathf.Clamp01((p.z - 0.034f) * 160f));
                color = Over(color, yellow, Fill(muzzle));
                color = Over(color, line, Fill(Mathf.Abs(muzzle) - 0.0008f));
                if (look == 2)
                {
                    float grin = Mathf.Max(Ring(x, y, 0f, -0.018f, 0.05f, 0.026f), y + 0.0135f - x * 0.16f);
                    color = Over(color, Color.white, Fill(grin));
                    float teeth = Mathf.Min(Mathf.Abs(y + 0.027f - x * 0.1f), Mathf.Abs(Mathf.Repeat(x + 0.005f, 0.01f) - 0.005f)) - 0.0005f;
                    color = Over(color, ink, Fill(Mathf.Max(teeth, grin)));
                    color = Over(color, ink, Fill(Mathf.Abs(grin) - 0.001f));
                }
                else
                {
                    foreach (Vector2 dot in new[] { new Vector2(0.03f, -0.016f), new Vector2(0.04f, -0.0195f), new Vector2(0.036f, -0.026f), new Vector2(0.05f, -0.002f), new Vector2(0.056f, -0.007f) })
                        color = Over(color, line, Fill(Ring(x, y, dot.x, dot.y, 0.0011f, 0.0011f)));
                    color = Over(color, line, Fill(Mathf.Max(Stroke(x, y, 0f, -0.012f, 0f, -0.024f, 0.0009f, 0.0009f), -1f)));
                }
                return Over(color, pink, Fill(Ring(x, y, 0f, -0.0085f, 0.0085f, 0.0065f)));
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.105f, 0f), columns = 72, rows = 48, size = 256, line = line };
            bodyPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.095f, 0.004f), V(0.064f, 0.05f, 0.056f));
                return Join(d, Oval(p, V(0f, 0.132f, 0f), V(0.046f, 0.04f, 0.04f)), 0.04f);
            };
            bodyPart.paint = (p, n) =>
            {
                float around = Mathf.Abs(Mathf.Atan2(p.x, p.z)) * 0.05f;
                return Over(Fur(n), ink, Fill(Bars(around, p.y - 0.106f, 0.157f, 0.062f, 0.02f, 2f)));
            };

            Part arm = new Part { name = "Arm", center = V(0f, -0.036f, 0f), columns = 28, rows = 28, size = 64, line = line, paint = (p, n) => Fur(n) };
            arm.shape = p => Join(Join(Limb(p, Vector3.zero, V(0f, -0.052f, 0.004f), 0.0145f, 0.0125f), Oval(p, V(0f, -0.066f, 0.005f), V(0.0165f, 0.017f, 0.0185f)), 0.01f), Limb(p, V(0f, -0.062f, 0.012f), V(-0.002f, -0.064f, 0.024f), 0.0075f, 0.006f), 0.005f);
            Part leg = new Part { name = "Leg", center = V(0f, -0.045f, 0.01f), columns = 40, rows = 32, size = 96, line = line };
            leg.shape = p =>
            {
                float d = Join(Limb(p, V(0f, 0.006f, 0f), V(0f, -0.046f, 0f), 0.019f, 0.0145f), Oval(p, V(0.004f, -0.05f, 0.022f), V(0.0265f, 0.0125f, 0.042f)), 0.012f);
                return Join(d, Oval(Mirror(p - V(0.005f, 0f, 0f)), V(0.013f, -0.05f, 0.054f), V(0.0125f, 0.0125f, 0.014f)), 0.004f);
            };
            leg.paint = (p, n) => p.z > 0.05f ? Over(Fur(n), line, Fill(Stroke(Mathf.Abs(p.x - 0.005f), p.y, 0.008f, -0.044f, 0.0095f, -0.06f, 0.0005f, 0.0009f))) : Fur(n);

            Part tailPart = Tube("Tail", new[] { V(0f, -0.006f, 0.01f), V(0f, -0.03f, -0.035f), V(0.004f, -0.024f, -0.085f), V(0.008f, 0.02f, -0.112f), V(0.01f, 0.062f, -0.108f) }, along => 0.013f + along * 0.006f,
                (along, n) => along > 0.86f || along > 0.25f && Mathf.Repeat(along, 0.17f) < 0.05f && n.y > -0.35f ? ink : Fur(n), line);

            Part ear = new Part { name = "Ear", center = V(0f, 0.016f, 0f), columns = 28, rows = 24, size = 96, line = line };
            ear.shape = p => Oval(p, V(0f, 0.012f, 0f), V(0.0195f, 0.032f, 0.011f));
            ear.paint = (p, n) => p.z > 0f && p.y > 0.012f && Mathf.Repeat(p.x + 0.0025f, 0.0085f) < 0.005f - (0.03f - p.y) * 0.16f ? ink : Fur(n);

            Part whisker = Tube("Whisker", new[] { Vector3.zero, V(0.014f, 0.007f, 0f), V(0.03f, 0.008f, 0f) }, along => 0.0011f, (along, n) => ink, ink, 5, 6);
            return new[] { headPart, bodyPart, tailPart, arm, leg, ear, whisker };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            Pair(parts[5], skull, V(0.026f, 0.05f, -0.004f), V(-6f, 0f, -14f));
            for (int i = 0; i < 3; i++)
                Pair(parts[6], skull, V(0.061f - i * 0.004f, 0.026f + i * 0.007f, 0f), V(0f, 0f, i * 22f));
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            float side = Mathf.Sin(stride) * walk;
            body.localRotation *= Quaternion.Euler(0f, side * 6f, side * -3f);
        }

        // He drops like a stone and could not care less
        protected override void Fall()
        {
            Tumble(Quaternion.identity, Quaternion.Euler(-6f, 0f, Mathf.Sin(age * 1.7f) * 3f));
            Blow(head, Quaternion.identity, Quaternion.Euler(4f, 0f, 0f));
            Blow(tail, Quaternion.Euler(-16f, 0f, 0f), Quaternion.Euler(24f, Flutter(0f) * 5f, 0f));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Blow(arms[i], Quaternion.Euler(0f, 0f, side * 18f), Quaternion.Euler(0f, 0f, side * (34f + Flutter(i) * 2f)));
                Dangle(i, Quaternion.identity, Quaternion.Euler(0f, 0f, side * 5f));
            }
            Land();
        }
    }
}
