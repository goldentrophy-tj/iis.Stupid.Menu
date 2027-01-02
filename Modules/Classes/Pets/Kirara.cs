/*
 * ii's Stupid Menu  Modules/Classes/Pets/Kirara.cs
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
    /// <summary>Kirara (Kilala) from Inuyasha, in her small form with two tails.</summary>
    public sealed class Kirara : FourLegPet
    {
        private readonly Transform[] ears = new Transform[2];
        private Transform lowTail;

        public Kirara(Transform holder) : base(holder) { }

        public override Vector3 Ribs => V(0f, 0.1f, 0f);
        public override Vector3 ScruffPoint => V(0f, 0.16f, 0.02f);
        protected override Vector3 Hips => V(0f, 0.09f, -0.075f);
        protected override Vector3 Neck => V(0f, 0.155f, 0.052f);
        protected override Vector3 HeadAt => V(0f, 0.077f, 0.018f);
        protected override Vector3 TailAt => V(0f, 0.142f, -0.1f);
        protected override Vector3 FrontLegAt => V(0.03f, 0.085f, 0.05f);
        protected override Vector3 BackLegAt => V(0.034f, 0.085f, -0.078f);
        protected override float SitDrop => 0.038f;
        protected override float SleepDrop => 0.041f;
        protected override float SitTilt => -34f;

        protected override Part[] Sculpt()
        {
            Color cream = C(236, 233, 200), shade = C(202, 189, 132), black = C(43, 37, 32), ink = C(32, 28, 22), pink = C(235, 184, 168);

            Color Fur(float dark) => Over(cream, shade, Mathf.Clamp01(dark * 14f));

            Part headPart = new Part { name = "Head", columns = 88, rows = 60, size = 512, line = ink, faceFront = 0f, faceTop = 0.055f };
            headPart.shape = p =>
            {
                Vector3 m = Mirror(p);
                float d = Oval(p, V(0f, 0.005f, 0f), V(0.078f, 0.067f, 0.074f));
                d = Join(d, Oval(m, V(0.036f, -0.026f, 0.004f), V(0.046f, 0.036f, 0.056f)), 0.03f);
                d = Join(d, Oval(p, V(0f, -0.044f, 0.045f), V(0.034f, 0.027f, 0.03f)), 0.025f);
                return Join(d, Oval(p, V(0f, -0.045f, 0.07f), V(0.014f, 0.01f, 0.012f)), 0.014f);
            };
            headPart.paint = (p, n) =>
            {
                Color color = Fur(-n.y - 0.62f);
                return p.z < 0f ? color : Over(color, black, Fill((Mathf.Abs(p.x) / 0.0088f + Mathf.Abs(p.y - 0.033f) / 0.02f - 1f) * 0.008f));
            };
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y, ex = 0.0435f, ey = -0.005f;
                if (look == 0)
                {
                    float eye = Join(Ring(x, y, ex, ey, 0.0238f, 0.0255f), Ring(x, y, ex - 0.0145f, ey - 0.0145f, 0.0045f, 0.0045f), 0.012f);
                    Color iris = Over(C(212, 120, 105), C(137, 65, 51), Fill(-Ring(x, y, ex - 0.001f, ey - 0.0065f, 0.0235f, 0.0265f)));
                    iris = Over(iris, ink, Fill(Mathf.Min(Stroke(x, y, ex - 0.002f, ey, ex - 0.003f, ey + 0.016f, 0.0014f, 0.0003f), Stroke(x, y, ex - 0.002f, ey, ex - 0.001f, ey - 0.015f, 0.0014f, 0.0003f))));
                    color = Over(color, iris, Fill(eye));
                    color = Over(color, ink, Fill(Mathf.Abs(eye) - Mathf.Lerp(0.0009f, 0.0021f, Mathf.Clamp01((y - ey + (x - ex) * 0.6f) * 50f + 0.5f))));
                    color = Over(color, ink, Fill(Stroke(x, y, ex + 0.0225f, ey + 0.003f, ex + 0.03f, ey + 0.008f, 0.0022f, 0.0003f)));
                }
                else
                    color = Over(color, ink, Fill(look == 1 ? Arc(x, y, ex, ey + 0.012f, 0.021f, 215f, 330f, 0.0018f) : Arc(x, y, ex, ey - 0.014f, 0.021f, 25f, 155f, 0.0022f)));

                if (look == 2)
                {
                    float mouth = Mathf.Max(Ring(x, y, 0f, -0.0525f, 0.0128f, 0.0155f), y + 0.0525f - x * 0.15f);
                    color = Over(color, C(190, 116, 133), Fill(mouth));
                    color = Over(color, C(120, 48, 58), Fill(Mathf.Max(mouth, -Ring(x, y, 0f, -0.0645f, 0.0095f, 0.0085f))));
                    color = Over(color, Color.white, Fill(Stroke(x, y, 0.0078f, -0.0525f, 0.007f, -0.0575f, 0.0019f, 0.0003f)));
                    color = Over(color, ink, Fill(Mathf.Abs(mouth) - 0.0009f));
                }
                return Over(color, ink, Fill(Ring(x, y, 0f, -0.0435f, 0.0072f, 0.0041f)));
            };
            foreach (int side in new[] { 1, -1 })
            {
                for (int i = 0; i < 7; i++)
                {
                    float turn = Mathf.Lerp(0.1f, 1.25f, i / 6f);
                    headPart.tufts.Add((V(side * Mathf.Cos(turn) * 0.081f, -Mathf.Sin(turn) * 0.062f, -0.008f + i * 0.003f), V(side * (0.55f - i * 0.05f), -0.85f, -0.25f), 0.021f, 0.013f));
                }
                headPart.tufts.Add((V(side * 0.036f, 0.056f, 0.016f), V(side * 0.55f, 0.85f, 0f), 0.018f, 0.009f));
            }

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.115f, -0.005f), columns = 64, rows = 40, size = 256, line = ink };
            bodyPart.shape = p =>
            {
                Vector3 m = Mirror(p);
                float d = Oval(p, V(0f, 0.112f, -0.045f), V(0.044f, 0.042f, 0.072f));
                d = Join(d, Oval(m, V(0.03f, 0.1f, -0.072f), V(0.032f, 0.046f, 0.04f)), 0.022f);
                d = Join(d, Oval(p, V(0f, 0.125f, 0.048f), V(0.066f, 0.056f, 0.056f)), 0.02f);
                d = Join(d, Oval(p, V(0f, 0.146f, 0.026f), V(0.052f, 0.036f, 0.05f)), 0.02f);
                return Join(d, Oval(p, V(0f, 0.095f, 0.068f), V(0.034f, 0.034f, 0.032f)), 0.02f);
            };
            bodyPart.paint = (p, n) => Fur(Mathf.Max(-n.y - 0.5f, (0.084f - Mathf.Max(0.06f - p.z, 0f) * 0.7f + Mathf.Abs(p.x) * 0.45f + Mathf.Abs(Mathf.Repeat(p.x + 0.006f, 0.024f) - 0.012f) * 1.6f - p.y) * 20f));
            for (int i = 0; i < 13; i++)
            {
                float turn = Mathf.Lerp(-2.05f, 2.05f, i / 12f), middle = Mathf.Max(Mathf.Cos(turn * 0.65f), 0f), odd = i % 2;
                bodyPart.tufts.Add((V(Mathf.Sin(turn) * (0.062f - middle * middle * 0.012f), 0.13f - middle * middle * 0.052f + odd * 0.006f, 0.046f + Mathf.Cos(turn) * 0.047f), V(Mathf.Sin(turn) * 0.15f, -1f, Mathf.Cos(turn) * -0.1f), 0.034f - odd * 0.008f, 0.018f));
            }

            Part Tail(bool low)
            {
                Vector3[] spine = low
                    ? new[] { V(0f, -0.01f, 0.004f), V(0f, 0.045f, -0.012f), V(0f, 0.105f, -0.006f), V(0f, 0.16f, 0.006f), V(0f, 0.215f, 0.032f) }
                    : new[] { V(0f, -0.01f, 0.004f), V(0f, 0.045f, -0.009f), V(0f, 0.105f, -0.032f), V(0f, 0.16f, -0.056f), V(0f, 0.215f, -0.066f) };
                float[] wide = { 0.01f, 0.015f, 0.031f, 0.043f, 0.046f, 0.041f, 0.029f, 0.013f, 0f };
                float Smooth(float a, float b, float c, float d, float t) => 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
                Vector3 Spine(float along)
                {
                    float at = Mathf.Clamp(along, 0f, 0.9999f) * (spine.Length - 1);
                    int i = (int)at;
                    Vector3 a = spine[Mathf.Max(i - 1, 0)], b = spine[i], c = spine[i + 1], d = spine[Mathf.Min(i + 2, spine.Length - 1)];
                    return V(0f, Smooth(a.y, b.y, c.y, d.y, at - i), Smooth(a.z, b.z, c.z, d.z, at - i));
                }
                float Wide(float along)
                {
                    float at = Mathf.Clamp(along, 0f, 0.9999f) * (wide.Length - 1);
                    int i = (int)at;
                    return Mathf.Max(Smooth(wide[Mathf.Max(i - 1, 0)], wide[i], wide[i + 1], wide[Mathf.Min(i + 2, wide.Length - 1)], at - i), 0f);
                }
                Vector3 bulb = Spine(0.62f), tip = Spine(0.86f);
                Part part = new Part { name = "Tail", center = V(0f, 0.1f, tip.z), columns = 24, rows = 32, size = 256, line = ink };
                part.shape = p => Oval(p, bulb, V(0.04f, 0.09f, 0.045f));
                part.surface = (u, v) =>
                {
                    Vector3 way = (Spine(v + 0.01f) - Spine(v - 0.01f)).normalized, up = Vector3.Cross(way, Vector3.right).normalized;
                    Vector3 round = Vector3.right * (Mathf.Sin(u * Mathf.PI * 2f) * 0.85f) + up * Mathf.Cos(u * Mathf.PI * 2f);
                    float slope = (Wide(v + 0.01f) - Wide(v - 0.01f)) / 0.0045f;
                    return (Spine(v) + round * Wide(v), (round - way * slope).normalized);
                };
                part.paint = (p, n) =>
                {
                    float along = (p.y + 0.01f) / 0.225f, across = Mathf.Clamp((p.z - Spine(along).z) / Mathf.Max(Wide(along), 0.004f), -1f, 1f) * 0.04f;
                    float bands = Mathf.Min(Stroke(across, p.y, 0.042f, 0.136f, -0.034f, 0.15f, 0.0105f, 0.003f), Stroke(across, p.y, -0.042f, 0.161f, 0.034f, 0.177f, 0.0105f, 0.003f));
                    return Over(Fur(n.x * 0.5f - n.z * 0.7f - 0.6f), black, Fill(bands));
                };
                part.tufts.Add((V(0f, tip.y - 0.004f, tip.z - 0.012f), V(0f, 1f, -0.3f), 0.034f, 0.018f));
                return part;
            }

            Part Leg(bool front)
            {
                Part leg = new Part { name = "Leg", center = V(0f, -0.04f, 0f), columns = 24, rows = 20, size = 192, line = ink };
                leg.shape = p => Join(Limb(p, Vector3.zero, V(0f, -0.068f, 0f), front ? 0.019f : 0.022f, 0.0112f), Oval(p, V(0f, -0.0755f, 0.006f), V(0.0132f, 0.0098f, 0.018f)), 0.01f);
                leg.paint = (p, n) =>
                {
                    float around = Mathf.Atan2(p.x, p.z) * 0.015f, sock = p.y + 0.052f - Mathf.Abs(around) * 0.12f;
                    if (front)
                        sock = Mathf.Min(sock, Stroke(Mathf.Abs(around), p.y, 0.04f, -0.029f, 0.004f, -0.044f, 0.005f, 0.0012f));
                    return Beans(Over(Fur(-n.y - 0.5f), black, Fill(sock)), C(206, 146, 138), p, n, 0.006f, 0.0132f);
                };
                return leg;
            }

            Part ear = new Part { name = "Ear", center = V(0f, 0.014f, 0f), columns = 32, rows = 20, size = 192, line = ink };
            float Edge(Vector3 p) => Mathf.Max((Mathf.Abs(p.x - p.y * 0.1f) - (0.054f - p.y) * 0.5f) * 0.9f, -0.014f - p.y);
            ear.shape = p => -Join(-Edge(p), Mathf.Lerp(0.013f, 0.005f, p.y / 0.05f) - Mathf.Abs(p.z), 0.008f);
            ear.paint = (p, n) => p.z < 0f ? black : Over(black, Over(pink, C(179, 126, 99), Fill(p.x + 0.007f - p.y * 0.15f)), Fill(Edge(p) + 0.0062f));

            return new[] { headPart, bodyPart, Tail(false), Leg(true), Leg(false), Tail(true), ear };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            lowTail = Joint("LowTail", chest, TailAt);
            Add(parts[5], lowTail);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                ears[i] = Joint("Ear", skull, V(side * 0.05f, 0.05f, 0.002f));
                ears[i].localScale = V(side, 1f, 1f);
                Add(parts[6], ears[i]);
            }
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            float awake = 1f - sleep, speed = happy || run > 0.3f ? 7f : 1.8f, sway = Mathf.Sin(age * speed) * 7f * awake, other = Mathf.Sin(age * speed + 2.2f) * 7f * awake;
            float lift = (happy ? 10f : Mathf.Abs(touched) * 0.6f) - sit * SitTilt - swing * 5f;
            head.localPosition = Neck + V(0f, -0.042f, 0.022f) * sleep;
            head.localRotation *= Quaternion.Euler(0f, 0f, sit * Mathf.Clamp01(Mathf.Sin(age * 0.45f) * 6f - 4.5f) * 24f);
            tail.localRotation = Quaternion.Slerp(Quaternion.Euler(lift + sway * 0.4f - run * 12f - held * 60f, 0f, 14f + sit * 8f + sway), Quaternion.Euler(-90f, 125f, 0f), sleep);
            lowTail.localRotation = Quaternion.Slerp(Quaternion.Euler(lift - 62f + sit * 34f + other * 0.4f - held * 20f, 0f, -14f - sit * 12f + other), Quaternion.Euler(-90f, -125f, 0f), sleep);
            for (int i = 0; i < 2; i++)
            {
                legs[i].localScale = V(legs[i].localScale.x, 1f + sit * 0.3f, 1f);
                float flick = Mathf.Max(0f, Mathf.Sin(age * 1.3f + i * 2f) - 0.97f) * 500f * awake;
                ears[i].localRotation = Quaternion.Euler(run * -12f - (happy ? 10f : 0f), (i == 0 ? -1f : 1f) * 34f, (i == 0 ? 1f : -1f) * (8f + sleep * 50f + flick));
            }
        }
    }
}
