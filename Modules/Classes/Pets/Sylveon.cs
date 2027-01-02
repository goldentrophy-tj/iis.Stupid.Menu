/*
 * ii's Stupid Menu  Modules/Classes/Pets/Sylveon.cs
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
    public sealed class Sylveon : FourLegPet
    {
        private const float RibbonLength = 0.28f;
        private static readonly Color white = C(251, 251, 253), shade = C(228, 208, 218), pink = C(242, 158, 176), pinkShade = C(214, 118, 142), navy = C(92, 116, 178), sky = C(150, 212, 242);

        private readonly Ribbon[] ribbons = new Ribbon[4];
        private Transform[] ears;

        public Sylveon(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        public override Vector3 Ribs => V(0f, 0.15f, 0.02f);
        public override Vector3 ScruffPoint => V(0f, 0.215f, 0.045f);
        protected override Vector3 Hips => V(0f, 0.14f, -0.085f);
        protected override Vector3 Neck => V(0f, 0.214f, 0.07f);
        protected override Vector3 HeadAt => V(0f, 0.058f, 0.016f);
        protected override Vector3 TailAt => V(0f, 0.182f, -0.125f);
        protected override Vector3 FrontLegAt => V(0.026f, 0.138f, 0.05f);
        protected override Vector3 BackLegAt => V(0.031f, 0.14f, -0.09f);
        protected override float SitDrop => 0.062f;
        protected override float SleepDrop => 0.094f;

        /// <summary>A long flat feeler. Its rest shape is a curve in the space of its joint, and it lags behind when that joint moves.</summary>
        private sealed class Ribbon
        {
            public readonly Transform[] bones = new Transform[9];
            private readonly Transform parent;
            private readonly Vector3[] rest = new Vector3[9], spots = new Vector3[9];
            private readonly Vector3 near, far;
            private readonly float number;
            private bool placed;

            public Ribbon(Transform parent, Vector3 near, Vector3 far, float number, params Vector3[] curve)
            {
                this.parent = parent;
                this.near = near;
                this.far = far;
                this.number = number;
                for (int i = 0; i < bones.Length; i++)
                {
                    bones[i] = Joint("Bone", parent, Vector3.zero);
                    float at = Mathf.Min(i / (bones.Length - 1f), 0.9999f) * (curve.Length - 1);
                    int k = (int)at;
                    float t = at - k;
                    Vector3 a = curve[Mathf.Max(k - 1, 0)], b = curve[k], c = curve[k + 1], d = curve[Mathf.Min(k + 2, curve.Length - 1)];
                    rest[i] = 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
                }
            }

            public void Move(float delta, float age, float wave, float sag, float tuck, float size, Transform floor)
            {
                for (int i = 0; i < bones.Length; i++)
                {
                    float along = i / (bones.Length - 1f), beat = age * Mathf.Lerp(1.7f, 6f, wave) - along * 4.5f + number * 1.9f;
                    Vector3 face = Vector3.Lerp(near, far, along).normalized;
                    Vector3 goal = rest[i] + (face * Mathf.Sin(beat) + Vector3.up * (Mathf.Cos(beat * 0.7f) * 0.6f)) * (along * Mathf.Lerp(0.009f, 0.018f, wave));
                    goal.x *= 1f - tuck * along;
                    goal = parent.TransformPoint(goal) + Vector3.down * (sag * along * size);
                    if (floor != null)
                    {
                        Vector3 low = floor.InverseTransformPoint(goal);
                        low.y = Mathf.Max(low.y, 0.012f);
                        goal = floor.TransformPoint(low);
                    }
                    Vector3 spot = placed ? Vector3.Lerp(spots[i], goal, 1f - Mathf.Exp(-Mathf.Lerp(60f, 8f, along) * delta)) : goal;
                    spots[i] = goal + Vector3.ClampMagnitude(spot - goal, 0.085f * along * size);
                }
                placed = true;
                for (int i = 0; i < bones.Length; i++)
                {
                    Vector3 way = spots[Mathf.Min(i + 1, bones.Length - 1)] - spots[Mathf.Max(i - 1, 0)];
                    Vector3 face = Vector3.ProjectOnPlane(parent.TransformDirection(Vector3.Lerp(near, far, i / (bones.Length - 1f))), way);
                    bones[i].SetPositionAndRotation(spots[i], Quaternion.LookRotation(face, way));
                }
            }
        }

        protected override Part[] Sculpt()
        {
            Color blue = C(100, 122, 182), line = C(52, 34, 42), ink = C(24, 24, 34);
            Color Fur(Vector3 n) => Over(white, shade, Mathf.Clamp01(-n.y * 1.2f - 0.15f));
            Color Pink(Vector3 n) => Over(pink, pinkShade, Mathf.Clamp01(-n.y * 1.2f - 0.2f));

            Part headPart = new Part { name = "Head", columns = 80, rows = 50, size = 384, line = line, faceFront = 0f, faceTop = 1f };
            headPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.008f, -0.002f), V(0.062f, 0.051f, 0.056f));
                d = Join(d, Oval(Mirror(p), V(0.027f, -0.016f, 0.01f), V(0.036f, 0.032f, 0.042f)), 0.03f);
                return Join(d, Oval(p, V(0f, -0.021f, 0.048f), V(0.018f, 0.012f, 0.012f)), 0.022f);
            };
            headPart.paint = (p, n) =>
            {
                float x = Mathf.Abs(p.x), middle = Mathf.Min(0f, (p.z - 0.028f) * 0.75f);
                float mask = Join(p.y - middle, Ring(x, p.y, 0.0315f, 0f, 0.0315f, 0.032f) + Mathf.Max(0f, 0.034f - p.z) * 0.8f, Mathf.Lerp(0.001f, 0.022f, x * 17f));
                return Over(Pink(n), Fur(n), Fill(mask));
            };
            headPart.tufts.Add((V(0.05f, 0.036f, 0.008f), V(0.8f, 0.5f, 0.1f), 0.032f, 0.018f));
            headPart.tufts.Add((V(0.055f, 0.026f, 0.01f), V(1f, 0f, 0.1f), 0.024f, 0.014f));
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y, ex = 0.0315f, ey = -0.001f;
                if (look == 0)
                {
                    float eye = Ring(x, y, ex, ey, 0.0152f, 0.0205f);
                    color = Over(color, Over(C(98, 190, 238), C(160, 222, 248), Fill(y - ey + 0.0085f - (x - ex) * (x - ex) * 14f)), Fill(eye));
                    color = Over(color, ink, Fill(Mathf.Abs(eye) - 0.0009f));
                    color = Over(color, Color.white, Fill(Ring(p.x, y, (p.x < 0f ? -ex : ex) - 0.0035f, ey + 0.0065f, 0.0042f, 0.0078f)));
                }
                else
                    color = Over(color, ink, Fill(Arc(x, y, ex, look == 1 ? ey + 0.009f : ey - 0.011f, 0.0155f, look == 1 ? 210f : 25f, look == 1 ? 330f : 155f, 0.0018f)));
                color = Over(color, ink, Fill(Ring(x, y, 0f, -0.0165f, 0.0032f, 0.0021f)));
                return look < 2 ? Over(color, ink, Fill(Arc(x, y, 0f, -0.0145f, 0.0135f, 218f, 322f, 0.0009f))) : Grin(color, x, y, -0.0255f, 0.0115f, 0.0135f, C(170, 62, 78), C(240, 132, 142), line);
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.155f, -0.02f), columns = 56, rows = 36, size = 128, line = line, paint = (p, n) => Fur(n) };
            bodyPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.153f, -0.088f), V(0.043f, 0.044f, 0.05f));
                d = Join(d, Oval(p, V(0f, 0.152f, -0.02f), V(0.036f, 0.035f, 0.07f)), 0.04f);
                d = Join(d, Oval(p, V(0f, 0.152f, 0.042f), V(0.039f, 0.044f, 0.044f)), 0.04f);
                return Join(d, Limb(p, V(0f, 0.172f, 0.052f), V(0f, 0.226f, 0.074f), 0.031f, 0.024f), 0.03f);
            };

            Part Leg(bool front)
            {
                Part leg = new Part { name = "Leg", center = V(0f, -0.07f, 0f), columns = 32, rows = 40, size = 128, line = line };
                leg.shape = p =>
                {
                    float d = front
                        ? Limb(p, V(0f, 0.004f, 0f), V(0f, -0.112f, 0f), 0.0195f, 0.0105f)
                        : Join(Join(Oval(p, V(0f, -0.012f, 0.002f), V(0.022f, 0.042f, 0.035f)), Limb(p, V(0f, -0.03f, 0.006f), V(0f, -0.088f, -0.012f), 0.022f, 0.0115f), 0.02f), Limb(p, V(0f, -0.088f, -0.012f), V(0f, -0.12f, -0.002f), 0.0115f, 0.0115f), 0.01f);
                    float floor = front ? -0.1255f : -0.1275f;
                    d = Join(d, Oval(p, V(0f, floor, 0.007f), V(0.0165f, 0.0125f, 0.0215f)), 0.012f);
                    return Join(d, Oval(Mirror(p), V(0.0068f, floor - 0.002f, 0.0205f), V(0.0068f, 0.009f, 0.0075f)), 0.004f);
                };
                leg.paint = (p, n) =>
                {
                    Color color = Over(Pink(n), Fur(n), Fill(-0.093f + Mathf.PingPong(Mathf.Atan2(p.x, p.z) / Mathf.PI * 2f + 1f, 1f) * 0.018f - p.y));
                    return p.z > 0.018f && p.y < -0.114f ? Over(color, line, Fill(Stroke(p.x, p.y, 0f, -0.119f, 0f, -0.134f, 0.0004f, 0.0008f))) : color;
                };
                return leg;
            }

            Part tailPart = Tube("Tail", new[] { V(0f, -0.006f, 0.012f), V(0f, 0.004f, -0.03f), V(0f, 0.028f, -0.066f), V(0f, 0.076f, -0.082f), V(0f, 0.124f, -0.058f) },
                along => along < 0.6f ? Mathf.Lerp(0.0075f, 0.0205f, along / 0.6f) : 0.001f + 0.0195f * Mathf.Sqrt(Mathf.Max(0f, 1f - (along - 0.6f) / 0.4f)), (along, n) => Pink(n), line, 20, 36);
            Part spur = Tube("Spur", new[] { V(0f, 0.004f, -0.03f), V(0f, 0.012f, -0.062f), V(0f, 0.03f, -0.1f) }, along => 0.013f * Mathf.Sqrt(1.005f - along), (along, n) => Pink(n), line, 14, 18);

            Part ear = new Part { name = "Ear", center = V(0f, 0.07f, 0f), columns = 40, rows = 48, size = 160, line = line };
            ear.shape = p => Join(Leaf(p, 0.056f, 0.15f, 0.022f), Limb(V(p.x, p.y, p.z * 1.7f), V(0.014f, 0.062f, 0f), V(0.0305f, 0.108f, 0f), 0.011f, 0.002f), 0.003f);
            ear.paint = (p, n) => p.z > 0f ? Over(Pink(n), blue, Fill(Leaf(p.x, p.y - 0.004f, 0.021f, 0.086f))) : Pink(n);

            Part petal = new Part { name = "Petal", center = V(0f, 0.032f, 0f), columns = 32, rows = 28, size = 128, line = line };
            petal.shape = p => Join(Oval(p, V(0f, 0.036f, 0f), V(0.0195f, 0.026f, 0.0095f)), Limb(p, V(0f, 0.004f, 0f), V(0f, 0.058f, 0f), 0.0085f, 0.004f), 0.018f);
            petal.paint = (p, n) => Over(Fur(n), Pink(n), Fill(Ring(p.x, p.y, 0f, 0.008f, 0.024f, 0.024f)));

            Part bow = new Part { name = "Bow", columns = 40, rows = 32, size = 192, line = line };
            bow.shape = p =>
            {
                Vector3 m = Mirror(p);
                float x = m.x - 0.0185f, tx = x * 0.97f + m.y * -0.24f, ty = m.y * 0.97f + x * 0.24f;
                return Join(Leaf(V(tx, ty + 0.031f, m.z), 0.043f, 0.062f, 0.021f), Oval(m, Vector3.zero, V(0.008f, 0.0125f, 0.008f)), 0.006f);
            };
            bow.paint = (p, n) => p.z > 0f ? Over(Fur(n), Pink(n), Fill(Ring(Mathf.Abs(p.x), p.y, 0.0085f, 0.001f, 0.0125f, 0.0175f))) : Fur(n);

            Part ribbon = new Part { name = "Ribbon", columns = 20, rows = 36, size = 128, line = C(120, 108, 122) };
            ribbon.surface = (u, v) =>
            {
                float turn = u * Mathf.PI * 2f, across = Mathf.Cos(turn), prong = 1f - Mathf.Abs(Mathf.Abs(across) - 0.55f) / 0.55f;
                float end = RibbonLength * (0.86f + 0.14f * Mathf.Clamp01(prong)), split = RibbonLength * 0.8f;
                float y = v < 0.8f ? v * RibbonLength : Mathf.Lerp(split, end, (v - 0.8f) / 0.2f);
                float wide = Mathf.Lerp(0.007f, 0.0135f, Mathf.SmoothStep(0f, 1f, v * 3f)) * (1f + 0.18f * Mathf.SmoothStep(0f, 1f, (v - 0.75f) * 4f)), cap = v > 0.94f ? (v - 0.94f) / 0.06f : v < 0.03f ? 1f - v / 0.03f : 0f;
                Vector3 way = V(across * 0.35f, 0f, Mathf.Sin(turn)).normalized;
                return (V(across * wide, y, Mathf.Sin(turn) * 0.0022f * Mathf.Sqrt(Mathf.Max(0f, 1f - cap * cap))), (way + Vector3.up * ((v > 0.5f ? 1f : -1f) * cap)).normalized);
            };
            ribbon.paint = (p, n) =>
            {
                float y = p.y / RibbonLength;
                Color color = Over(white, pink, Mathf.Clamp01((y - 0.66f) * 300f));
                return Over(Over(color, navy, Mathf.Clamp01((y - 0.725f) * 300f)), sky, Mathf.Clamp01((y - 0.8f) * 300f));
            };
            return new[] { headPart, bodyPart, tailPart, Leg(true), Leg(false), spur, ear, petal, bow, ribbon };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            Add(parts[5], tail);
            ears = Pair(parts[6], skull, V(0.031f, 0.036f, -0.008f), V(-6f, 6f, -17f));

            Transform knot = Joint("Knot", skull, V(-0.036f, 0.043f, 0.03f));
            knot.localRotation = Quaternion.Euler(-14f, -14f, 0f);
            for (int i = 0; i < 2; i++)
            {
                Transform half = Joint("Petal", knot, Vector3.zero);
                half.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? -8f : 104f);
                Add(parts[7], half);
            }
            Transform tie = Joint("Bow", chest, V(0f, 0.194f, 0.104f));
            tie.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            Add(parts[8], tie);

            ribbons[0] = new Ribbon(skull, V(0f, 1f, 0.2f), V(0f, 0.2f, 1f), 0f, V(-0.034f, 0.045f, 0.016f), V(0f, 0.064f, -0.024f), V(0.05f, 0.068f, -0.04f), V(0.093f, 0.1f, -0.03f), V(0.105f, 0.152f, 0f), V(0.072f, 0.196f, 0.028f));
            ribbons[1] = new Ribbon(skull, V(0f, 0.3f, 1f), V(0.2f, 0.2f, 1f), 1f, V(-0.04f, 0.038f, 0.016f), V(-0.078f, 0.02f, -0.008f), V(-0.125f, 0.012f, -0.036f), V(-0.17f, 0.034f, -0.058f), V(-0.215f, 0.075f, -0.07f));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                ribbons[i + 2] = new Ribbon(chest, V(side, 0.35f, 0.5f), V(side, 0.2f, -0.3f), i + 2.6f, V(side * 0.012f, 0.194f, 0.098f), V(side * 0.05f, 0.184f, 0.066f), V(side * 0.066f, 0.166f, 0.01f), V(side * 0.072f, 0.178f, -0.05f), V(side * 0.082f, 0.166f, -0.1f), V(side * 0.086f, 0.115f, -0.128f));
            }
            for (int i = 0; i < 4; i++)
                AddBent(parts[9], i < 2 ? skull : chest, ribbons[i].bones, RibbonLength);
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, flick = Mathf.Max(0f, Mathf.Sin(age * 0.8f + i * 2.4f) - 0.96f) * 300f;
                ears[i].localRotation = Quaternion.Euler(-6f - run * 26f - sleep * 34f, side * 6f, side * (-17f - sleep * 26f + (happy ? 6f : 0f) + flick));
            }
        }

        public override void Animate(float delta, float size)
        {
            base.Animate(delta, size);
            if (ribbons[3] == null)
                return;
            Transform floor = Perch == 0 && held < 0.5f ? holder : null;
            for (int i = 0; i < 4; i++)
                ribbons[i].Move(delta, age, Mathf.Max(happy ? 1f : 0f, run * 0.7f), sleep * (i < 2 ? 0.09f : 0.03f), i < 2 ? perched * 0.65f : 0f, size, floor);
        }
    }
}
