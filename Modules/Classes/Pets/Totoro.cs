/*
 * ii's Stupid Menu  Modules/Classes/Pets/Totoro.cs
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
    /// <summary>The big Totoro from My Neighbor Totoro, in the size of a pet.</summary>
    public sealed class Totoro : TwoLegPet
    {
        private readonly Transform[] ears = new Transform[2];
        private static readonly Vector3 LeafAt = V(0f, 0.055f, 0.006f);
        private static readonly Quaternion LeafTurn = Quaternion.Euler(8f, 62f, 0f);
        private Transform leaf;

        public Totoro(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Neck => V(0f, 0.19f, 0f);
        protected override Vector3 HeadAt => V(0f, 0.032f, 0f);
        protected override Vector3 TailAt => V(0f, 0.052f, -0.068f);
        protected override Vector3 ArmAt => V(0.076f, 0.164f, 0.008f);
        protected override Vector3 LegAt => V(0.046f, 0.026f, 0.018f);
        protected override float SitDrop => 0.012f;
        protected override float ArmOut => 20f;

        private static readonly Color fur = C(118, 116, 114), shade = C(84, 82, 84), cream = C(236, 228, 196), ink = C(40, 38, 42), claw = C(62, 58, 60);

        private static Color Coat(Vector3 normal) => Over(fur, shade, Mathf.Clamp01((-normal.y - 0.25f) * 4f));

        protected override Part[] Sculpt()
        {
            Part skullPart = new Part { name = "Head", columns = 84, rows = 56, size = 512, line = ink, faceFront = 0.01f, faceTop = 0.055f };
            skullPart.shape = p => Join(Oval(p, V(0f, 0.006f, 0f), V(0.064f, 0.052f, 0.057f)), Oval(p, V(0f, -0.026f, 0f), V(0.084f, 0.046f, 0.073f)), 0.03f);
            skullPart.paint = (p, n) =>
            {
                Color color = Coat(V(0f, p.y > -0.03f ? n.y : 0f, 0f));
                if (p.z < 0f)
                    return color;
                float x = Mathf.Abs(p.x), nose = Mathf.Max(Ring(x, p.y, 0f, 0.016f, 0.0135f, 0.0068f), -0.013f - p.y + x * 0.2f);
                color = Over(color, C(48, 46, 50), Fill(nose));
                return Over(color, C(126, 124, 130), Fill(Ring(p.x, p.y, 0f, 0.0195f, 0.006f, 0.0014f)));
            };
            skullPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                if (look == 1)
                    color = Over(color, ink, Fill(Arc(x, y, 0.034f, 0.031f, 0.01f, 205f, 335f, 0.0014f)));
                else
                {
                    float eye = Ring(x, y, 0.0345f, 0.0235f, 0.0108f, 0.0112f);
                    color = Over(color, C(250, 249, 242), Fill(eye));
                    color = Over(color, C(22, 20, 24), Fill(Ring(x, y, 0.0335f, 0.0238f, look == 2 ? 0.0062f : 0.0052f, look == 2 ? 0.0064f : 0.0054f)));
                    color = Over(color, Color.white, Fill(Ring(p.x, y, p.x < 0f ? -0.0318f : 0.0352f, 0.0258f, 0.0015f, 0.0015f)));
                    color = Over(color, ink, Fill(Mathf.Abs(eye) - 0.0008f));
                }
                if (look != 2)
                    return color;
                float grin = Mathf.Max(Ring(x, y, 0f, 0.012f, 0.054f, 0.044f), y + 0.004f - x * x * 6.5f);
                color = Over(color, C(250, 248, 238), Fill(grin));
                float teeth = Mathf.Min(Mathf.Abs(Mathf.Repeat(p.x + 0.004f, 0.008f) - 0.004f) - 0.0004f, Mathf.Abs(y + 0.0175f - x * x * 3f) - 0.0006f);
                color = Over(color, C(120, 112, 112), Fill(Mathf.Max(grin, teeth)));
                return Over(color, ink, Fill(Mathf.Abs(grin) - 0.0011f));
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.1f, 0f), columns = 60, rows = 44, size = 384, line = ink };
            bodyPart.shape = p =>
            {
                float d = Join(Oval(p, V(0f, 0.086f, 0f), V(0.116f, 0.083f, 0.096f)), Oval(p, V(0f, 0.166f, 0f), V(0.086f, 0.066f, 0.076f)), 0.05f);
                return Mathf.Max(d, 0.012f - p.y);
            };
            bodyPart.paint = (p, n) =>
            {
                Color color = Coat(p.y > 0.12f ? Vector3.up : n);
                if (p.z < 0f)
                    return color;
                float belly = Ring(p.x, p.y, 0f, 0.09f, 0.092f, 0.088f);
                color = Over(color, Over(cream, C(206, 194, 160), Mathf.Clamp01((-n.y - 0.35f) * 4f)), Fill(belly));
                float marks = 1f;
                for (int i = 0; i < 7; i++)
                {
                    bool top = i < 3;
                    float at = top ? (i - 1) * 0.035f : (i - 4.5f) * 0.034f, x = Mathf.Abs(p.x - at), y = p.y - (top ? 0.156f : 0.13f) + at * at * 3.5f;
                    marks = Mathf.Min(marks, Mathf.Max(y - 0.0085f + x * x * 90f, -0.0005f - x * x * 22f - y));
                }
                return Over(color, C(104, 102, 100), Fill(marks));
            };

            Part tailPart = new Part { name = "Tail", center = V(0f, 0.004f, -0.026f), columns = 28, rows = 20, size = 64, line = ink, paint = (p, n) => Coat(n) };
            tailPart.shape = p => Join(Limb(p, V(0f, 0f, 0.012f), V(0f, 0.004f, -0.03f), 0.026f, 0.034f), Oval(p, V(0f, 0.016f, -0.046f), V(0.033f, 0.036f, 0.026f)), 0.016f);

            Part arm = new Part { name = "Arm", center = V(0f, -0.05f, 0.003f), columns = 28, rows = 24, size = 96, line = ink, paint = (p, n) => Coat(n) };
            arm.shape = p => Join(Limb(p, V(-0.004f, 0f, 0f), V(0.006f, -0.056f, 0.002f), 0.021f, 0.024f), Oval(p, V(0.004f, -0.084f, 0.006f), V(0.019f, 0.026f, 0.022f)), 0.014f);

            Part claws = new Part { name = "Claws", columns = 8, rows = 6, size = 16, line = ink, paint = (p, n) => claw };
            claws.shape = p => p.magnitude - 0.004f;
            for (int i = 0; i < 4; i++)
                claws.tufts.Add((V(0f, 0f, (i - 1.5f) * 0.0085f), V(0f, -1f, (i - 1.5f) * 0.2f), 0.014f, 0.0036f));

            Part leg = new Part { name = "Leg", center = V(0f, -0.012f, 0.01f), columns = 28, rows = 20, size = 128, line = ink };
            leg.shape = p => Mathf.Max(Join(Oval(p, V(0f, -0.012f, 0.012f), V(0.031f, 0.018f, 0.044f)), Limb(p, V(0f, 0.004f, -0.008f), V(0f, -0.006f, 0f), 0.022f, 0.022f), 0.012f), -0.026f - p.y);
            leg.paint = (p, n) =>
            {
                Color color = Coat(n);
                if (p.z > 0.03f)
                    foreach (float x in new[] { -0.017f, 0f, 0.017f })
                        color = Over(color, claw, Fill(Stroke(p.x, p.y, x, -0.012f, x, -0.026f, 0.0012f, 0.0042f)));
                return color;
            };

            Part ear = new Part { name = "Ear", center = V(0f, 0.034f, 0f), columns = 28, rows = 24, size = 96, line = ink, paint = (p, n) => p.y < 0.01f ? fur : Coat(n) };
            ear.shape = p =>
            {
                Vector3 thin = V(p.x, p.y, p.z * 1.25f);
                float d = Join(Limb(thin, Vector3.zero, V(0f, 0.02f, 0f), 0.0085f, 0.007f), Oval(thin, V(0f, 0.04f, 0f), V(0.0155f, 0.022f, 0.0155f)), 0.01f);
                return Join(d, Limb(thin, V(0f, 0.048f, 0f), V(0f, 0.076f, 0f), 0.011f, 0.0012f), 0.01f) * 0.8f;
            };

            Part leaf = new Part { name = "Leaf", columns = 36, rows = 10, size = 128, line = C(34, 62, 30) };
            leaf.surface = (u, v) =>
            {
                float around = u * Mathf.PI * 2f, turn = v * Mathf.PI, wide = Mathf.Sin(turn), tip = Mathf.Cos(around);
                float x = Mathf.Sin(around) * 0.034f * (1f - tip * tip * 0.35f) * wide, z = tip * -0.047f * wide;
                return (V(x, 0.009f - z * z * 5f + Mathf.Abs(x) * 0.2f - Mathf.Cos(turn) * 0.0022f, z), V(Mathf.Sin(around) * wide, -Mathf.Cos(turn), -tip * wide).normalized);
            };
            leaf.paint = (p, n) =>
            {
                float vein = Mathf.Min(Mathf.Abs(p.x) - 0.0008f, Mathf.Abs(Mathf.Repeat(p.z + Mathf.Abs(p.x) * 0.7f, 0.012f) - 0.006f) - 0.0004f);
                return Over(n.y < 0f ? C(66, 112, 48) : C(96, 156, 62), C(58, 104, 44), Fill(vein));
            };

            Part whiskers = new Part { name = "Whiskers", columns = 8, rows = 6, size = 16, line = ink, paint = (p, n) => ink };
            whiskers.shape = p => (p - V(0.03f, 0f, 0.03f)).magnitude - 0.004f;
            whiskers.center = V(0.03f, 0f, 0.03f);
            for (int i = 0; i < 3; i++)
                whiskers.tufts.Add((V(0.055f, 0.008f - i * 0.0085f, 0.032f), V(1f, 0.22f - i * 0.24f, 0.05f), 0.066f, 0.0012f));

            return new[] { skullPart, bodyPart, tailPart, arm, leg, claws, ear, leaf, whiskers };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Add(parts[5], Joint("Claws", arms[i], V(0.004f, -0.105f, 0.008f)));
                ears[i] = Joint("Ear", skull, V(side * 0.031f, 0.042f, -0.004f));
                Add(parts[6], ears[i]);
                Transform hairs = Joint("Whiskers", skull, Vector3.zero);
                hairs.localScale = V(side, 1f, 1f);
                Add(parts[8], hairs);
                hairs.GetChild(0).gameObject.SetActive(false);
            }
            leaf = Joint("Leaf", skull, LeafAt);
            leaf.localRotation = LeafTurn;
            Add(parts[7], leaf);
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            for (int i = 0; i < 2; i++)
                legs[i].localRotation = Quaternion.Slerp(legs[i].localRotation, Quaternion.Euler(-14f, (i == 0 ? -1f : 1f) * 16f, 0f), Mathf.Max(sit, sleep) * (1f - held));
            for (int i = 0; i < 2; i++)
                ears[i].localRotation = Quaternion.Euler(run * -16f, 0f, (i == 0 ? 1f : -1f) * (9f + sleep * 22f + (happy ? Mathf.Sin(age * 13f) * 7f : Mathf.Pow(Mathf.Max(0f, Mathf.Sin(age * 1.1f + i * 2f)), 24f) * 12f)));
        }

        // He spins down under his leaf, which has grown into an umbrella
        protected override void Fall()
        {
            float open = air * drop, sway = Mathf.Sin(age * 2.2f);
            Tumble(Quaternion.Euler(-5f, 0f, 0f), Quaternion.Euler(Mathf.Sin(age * 1.7f) * 4f, 0f, sway * 8f));
            leaf.localScale = Vector3.one * (1f + open * 2.4f);
            leaf.localPosition = LeafAt + V(0f, open * 0.055f, 0f);
            leaf.localRotation = Quaternion.Slerp(LeafTurn, Quaternion.Euler(0f, 90f + sway * 14f, 0f), open);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Blow(arms[i], Quaternion.Euler(0f, 0f, side * 14f), Quaternion.Euler(0f, 0f, side * (150f + Flutter(i) * 3f)));
                Dangle(i, Quaternion.Euler(8f, 0f, 0f), Quaternion.Euler(sway * 14f, 0f, side * 8f));
                Blow(ears[i], Quaternion.Euler(-14f, 0f, side * -20f), Quaternion.Euler(0f, 0f, side * (-6f + Flutter(i) * 5f)));
            }
            Land();
        }
    }
}
