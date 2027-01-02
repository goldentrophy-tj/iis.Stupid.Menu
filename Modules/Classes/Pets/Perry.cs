/*
 * ii's Stupid Menu  Modules/Classes/Pets/Perry.cs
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
    public sealed class Perry : FourLegPet
    {
        protected override Vector3 MouthAt => new Vector3(0f, 0.095f, 0.16f);
        private Transform hat;
        private readonly MeshRenderer[] balls = new MeshRenderer[2];

        public Perry(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Hips => V(0f, 0.1f, -0.07f);
        protected override Vector3 Neck => V(0f, 0.108f, 0.056f);
        protected override Vector3 HeadAt => V(0f, 0.006f, 0.016f);
        protected override Vector3 TailAt => V(0f, 0.124f, -0.094f);
        protected override Vector3 FrontLegAt => V(0.028f, 0.074f, 0.04f);
        protected override Vector3 BackLegAt => V(0.03f, 0.074f, -0.072f);
        protected override float SitDrop => 0.03f;
        protected override float SleepDrop => 0.034f;
        protected override float SitTilt => -26f;

        protected override Part[] Sculpt()
        {
            Color teal = C(12, 176, 180), shade = C(4, 134, 146), orange = C(254, 178, 58), amber = C(226, 128, 34), tan = C(250, 166, 98), brown = C(116, 54, 38), line = C(14, 40, 46), ink = C(26, 20, 22), felt = C(112, 62, 58), band = C(38, 30, 34);
            Color Fur(Vector3 n) => Over(teal, shade, Mathf.Clamp01(-n.y * 1.3f - 0.2f));

            float Box(Vector3 p, Vector3 at, Vector3 half, float round)
            {
                Vector3 q = p - at;
                q = V(Mathf.Abs(q.x) - half.x + round, Mathf.Abs(q.y) - half.y + round, Mathf.Abs(q.z) - half.z + round);
                return Vector3.Max(q, Vector3.zero).magnitude + Mathf.Min(Mathf.Max(q.x, Mathf.Max(q.y, q.z)), 0f) - round;
            }

            Part headPart = new Part { name = "Head", center = V(0f, 0f, 0f), columns = 56, rows = 40, size = 128, line = line, paint = (p, n) => Fur(n), shape = p => Box(p, V(0f, 0.004f, 0f), V(0.043f, 0.05f, 0.036f), 0.022f) };
            for (int i = 0; i < 3; i++)
                headPart.tufts.Add((V((i - 1f) * 0.008f, 0.053f, 0.008f), V((i - 1f) * 0.35f, 1f, -0.35f - i * 0.25f), 0.036f, 0.0024f));

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.114f, -0.014f), columns = 48, rows = 34, size = 128, line = line, paint = (p, n) => Fur(n), shape = p => Box(p, V(0f, 0.114f, -0.014f), V(0.045f, 0.047f, 0.086f), 0.026f) };

            Part tailPart = new Part { name = "Tail", center = V(0f, -0.01f, -0.064f), columns = 48, rows = 32, size = 256, line = amber };
            tailPart.shape = p => Join(Box(p, V(0f, -0.018f, -0.084f), V(0.036f, 0.0085f, 0.046f), 0.0082f), Limb(p, V(0f, 0f, 0.004f), V(0f, -0.01f, -0.05f), 0.0195f, 0.0145f), 0.02f);
            tailPart.paint = (p, n) =>
            {
                float grid = Mathf.Min(Mathf.Abs(Mathf.Repeat(p.x + p.z * 0.7f, 0.019f) - 0.0095f), Mathf.Abs(Mathf.Repeat(p.x - p.z * 0.7f, 0.019f) - 0.0095f)) - 0.0008f;
                return Mathf.Abs(n.y) > 0.4f ? Over(tan, amber, Fill(grid)) : tan;
            };

            Part Leg(bool front)
            {
                Part leg = new Part { name = "Leg", center = V(0f, -0.036f, 0.002f), columns = 32, rows = 28, size = 64, line = line };
                leg.shape = p => front
                    ? Join(Limb(p, V(0f, 0.004f, 0f), V(0f, -0.056f, 0f), 0.0145f, 0.0095f), Oval(p, V(0f, -0.0635f, 0.007f), V(0.0125f, 0.0095f, 0.0165f)), 0.008f)
                    : Limb(p, V(0f, 0.004f, 0f), V(0f, -0.06f, 0f), 0.0185f, 0.0082f);
                leg.paint = (p, n) => Fur(n);
                return leg;
            }

            Part foot = new Part { name = "Foot", center = V(0f, 0f, 0.012f), columns = 36, rows = 12, size = 48, line = amber, paint = (p, n) => orange };
            foot.shape = p => Join(Oval(p, V(0f, 0f, 0.012f), V(0.0175f, 0.0068f, 0.024f)), Mathf.Min(Limb(p, V(0f, 0f, 0.02f), V(0f, 0f, 0.04f), 0.0065f, 0.005f), Limb(Mirror(p), V(0.004f, 0f, 0.016f), V(0.018f, 0f, 0.036f), 0.0065f, 0.005f)), 0.004f);

            Part bill = new Part { name = "Bill", center = V(0f, 0f, 0.012f), columns = 56, rows = 32, size = 128, line = amber };
            bill.shape = p => Join(Oval(p, V(0f, -0.004f, 0.026f), V(0.047f, 0.0085f, 0.034f)), Limb(p, V(0f, 0.016f, -0.004f), V(0f, 0.002f, 0.024f), 0.0165f, 0.009f), 0.016f);
            bill.paint = (p, n) => Over(orange, amber, Fill(Mathf.Abs(p.y + 0.0055f) - 0.0008f) * (p.z > 0.006f ? 1f : 0f));

            Part ball = new Part { name = "Eye", columns = 28, rows = 20, size = 160, line = line, faceFront = -1f, faceTop = 1f, shape = p => Oval(p, V(0f, 0f, 0f), V(0.0215f, 0.0185f, 0.0125f)), paint = (p, n) => Color.white };
            ball.face = (p, look, color) =>
            {
                if (p.z > 0f)
                {
                    color = Over(color, brown, Fill(Ring(p.x, p.y, 0.002f, 0f, 0.0088f, 0.0078f)));
                    color = Over(color, ink, Fill(Ring(p.x, p.y, 0.002f, 0f, 0.0042f, 0.0042f)));
                    color = Over(color, Color.white, Fill(Ring(p.x, p.y, -0.0005f, 0.0028f, 0.0018f, 0.0018f)));
                }
                float lid = look == 0 ? -1f : look == 1 ? p.y + 0.015f : p.y - 0.0035f - p.x * 0.42f;
                color = Over(color, teal, Fill(-lid));
                return look == 0 ? color : Over(color, line, Fill(Mathf.Abs(lid) - 0.0011f));
            };

            Part hatPart = new Part { name = "Hat", center = V(0f, 0.012f, 0f), columns = 44, rows = 28, size = 128, line = ink };
            hatPart.shape = p =>
            {
                float crown = Limb(p, V(0f, 0.008f, 0f), V(0f, 0.034f, 0f), 0.0365f, 0.0275f) + Mathf.Max(0f, 0.014f - Mathf.Abs(p.x)) * Mathf.Clamp01((p.y - 0.03f) * 30f) * 0.6f;
                return Join(Mathf.Max(crown, -p.y - 0.002f), Oval(p, V(0f, 0.001f, 0f), V(0.066f, 0.0058f, 0.062f)), 0.004f);
            };
            hatPart.paint = (p, n) => p.y > 0.0075f && p.y < 0.021f ? band : felt;
            return new[] { headPart, bodyPart, tailPart, Leg(true), Leg(false), bill, ball, hatPart, foot };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            Add(parts[5], Joint("Bill", skull, V(0f, -0.024f, 0.034f)));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Transform eye = Joint("Eye", skull, V(side * 0.0315f, 0.018f, 0.032f));
                eye.localRotation = Quaternion.Euler(0f, side * 32f, 0f);
                eye.localScale = V(side, 1f, 1f);
                balls[i] = Add(parts[6], eye);
            }
            faceRenderer = balls[0];
            faces = parts[6].materials;
            hat = Joint("Hat", skull, V(0f, 0.044f, -0.004f));
            Add(parts[7], hat);
            hat.localScale = Vector3.one * 0.001f;
            for (int i = 2; i < 4; i++)
                Add(parts[8], Joint("Foot", legs[i], V(0f, -0.067f, 0f)));
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            // Perry the Platypus becomes Agent P
            hat.localScale = Vector3.one * Mathf.MoveTowards(hat.localScale.x, Look == 2 ? 1f : 0.001f, delta * 6f);
            hat.localRotation = Quaternion.Euler(-6f, 0f, -7f);
            if (balls[1].sharedMaterial != balls[0].sharedMaterial)
                balls[1].sharedMaterial = balls[0].sharedMaterial;
        }
    }
}
