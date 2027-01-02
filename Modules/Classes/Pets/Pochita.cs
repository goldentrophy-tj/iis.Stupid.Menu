/*
 * ii's Stupid Menu  Modules/Classes/Pets/Pochita.cs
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

using System;
using UnityEngine;
using static iiMenu.Modules.Classes.Pets.Pixiu;

namespace iiMenu.Modules.Classes.Pets
{
    /// <summary>Pochita from Chainsaw Man.</summary>
    public sealed class Pochita : FourLegPet
    {
        private Transform saw;

        public Pochita(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        public override Vector3 ScruffPoint => V(0f, 0.25f, -0.03f);
        protected override Vector3 Hips => V(0f, 0.11f, -0.06f);
        protected override Vector3 TailAt => V(0f, 0.125f, -0.158f);
        protected override Vector3 FrontLegAt => V(0.05f, 0.082f, 0.05f);
        protected override Vector3 BackLegAt => V(0.056f, 0.082f, -0.062f);
        protected override float SitDrop => 0.026f;
        protected override float SleepDrop => 0.045f;
        protected override float SitTilt => -20f;

        private static readonly Color orange = C(217, 116, 65), shade = C(138, 62, 56), ink = C(58, 32, 30), metal = C(53, 59, 61);

        private static Color Skin(Vector3 normal) => Over(orange, shade, Mathf.Clamp01((-normal.y - 0.62f) * 14f));

        private static Part Tube(string name, Func<float, Vector3> path, float width, bool closed) => new Part
        {
            name = name,
            columns = 8,
            rows = 30,
            size = 32,
            line = C(20, 22, 24),
            paint = (p, n) => Over(metal, C(120, 128, 130), Mathf.Clamp01(n.y * 2f - 1.3f)),
            surface = (u, v) =>
            {
                Vector3 way = (path(v + 0.01f) - path(v - 0.01f)).normalized, side = Vector3.right, up = Vector3.Cross(way, side).normalized;
                float turn = u * Mathf.PI * 2f, end = closed ? 1f : Mathf.Clamp01(Mathf.Min(v, 1f - v) * 40f);
                Vector3 round = side * Mathf.Cos(turn) + up * Mathf.Sin(turn);
                return (path(v) + round * (width * end), round);
            }
        };

        protected override Part[] Sculpt()
        {
            Vector3 middle = V(0f, 0.15f, 0f);
            Part egg = new Part { name = "Body", center = middle, columns = 100, rows = 66, size = 512, line = ink, faceFront = 0.02f, faceTop = 0.3f };
            egg.shape = p =>
            {
                Vector3 m = Mirror(p);
                float d = Join(Oval(p, V(0f, 0.157f, 0.022f), V(0.091f, 0.094f, 0.092f)), Oval(p, V(0f, 0.137f, -0.04f), V(0.096f, 0.09f, 0.086f)), 0.06f);
                d = Join(d, Oval(m, V(0.019f, 0.136f, 0.104f), V(0.022f, 0.018f, 0.018f)), 0.01f);
                return Join(d, Limb(p, V(0f, 0.122f, -0.1f), V(0f, 0.125f, -0.156f), 0.032f, 0.006f), 0.03f);
            };
            Vector3 eyeWay = V(0.052f, 0.022f, 0.096f).normalized, eyeAt = middle;
            for (int i = 0; i < 200 && egg.shape(eyeAt) < 0f; i++)
                eyeAt += eyeWay * 0.001f;
            Vector3 across = Vector3.Cross(Vector3.up, eyeWay).normalized, above = Vector3.Cross(eyeWay, across);
            egg.paint = (p, n) =>
            {
                Color color = Skin(n);
                float x = Mathf.Abs(p.x);
                return p.z < 0.06f ? color : Over(color, shade, Fill(Mathf.Max(-Ring(x, p.y, 0.019f, 0.142f, 0.021f, 0.02f), Mathf.Max(Ring(x, p.y, 0.019f, 0.137f, 0.022f, 0.02f), p.y - 0.13f))));
            };
            egg.face = (p, look, color) =>
            {
                Vector3 at = Mirror(p) - eyeAt;
                float x = Vector3.Dot(at, across), y = Vector3.Dot(at, above), side = Mathf.Abs(p.x);
                if (look == 0)
                {
                    float eye = Ring(x, y, 0f, 0f, 0.0235f, 0.0245f);
                    color = Over(color, C(238, 238, 236), Fill(eye));
                    color = Over(color, Color.Lerp(C(24, 26, 38), C(62, 66, 86), Mathf.Clamp01(x * 30f - y * 20f)), Fill(Ring(x, y, -0.001f, 0f, 0.0165f, 0.018f)));
                    color = Over(color, ink, Fill(Mathf.Abs(eye) - 0.001f));
                }
                else
                    color = Over(color, ink, Fill(look == 1 ? Arc(x, y, 0f, 0.008f, 0.019f, 205f, 335f, 0.0018f) : Arc(x, y, 0f, -0.01f, 0.019f, 25f, 155f, 0.002f)));
                if (p.z < 0.05f)
                    return color;
                if (look == 2)
                {
                    float mouth = Mathf.Max(Ring(side, p.y, 0f, 0.12f, 0.024f, 0.027f), 0.017f - new Vector2(side - 0.019f, p.y - 0.137f).magnitude);
                    mouth = Mathf.Max(mouth, p.y - 0.13f);
                    color = Over(color, C(112, 34, 38), Fill(mouth));
                    color = Over(color, C(224, 112, 112), Fill(Mathf.Max(mouth, Ring(side, p.y, 0f, 0.1f, 0.017f, 0.014f))));
                    color = Over(color, ink, Fill(Mathf.Abs(mouth) - 0.0009f));
                }
                return Over(color, ink, Fill(Arc(side, p.y, 0.019f, 0.137f, 0.0195f, 180f, 375f, 0.0011f)));
            };

            Part arch = new Part { name = "Handle", columns = 16, rows = 44, size = 64, line = C(20, 22, 24) };
            Vector2[] bow = { new Vector2(-0.087f, -0.05f), new Vector2(-0.078f, 0.044f), new Vector2(0.078f, 0.044f), new Vector2(0.087f, -0.05f) };
            Vector2 Bow(float v)
            {
                float at = Mathf.Clamp01(v) * 344f;
                return at < 94f ? Vector2.Lerp(bow[0], bow[1], at / 94f) : at < 250f ? Vector2.Lerp(bow[1], bow[2], (at - 94f) / 156f) : Vector2.Lerp(bow[2], bow[3], (at - 250f) / 94f);
            }
            arch.surface = (u, v) =>
            {
                Vector2 at = (Bow(v - 0.02f) + Bow(v) + Bow(v + 0.02f)) / 3f, way = (Bow(v + 0.03f) - Bow(v - 0.03f)).normalized;
                float turn = u * Mathf.PI * 2f, c = Mathf.Cos(turn), s = Mathf.Sin(turn), box = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(c), 5f) + Mathf.Pow(Mathf.Abs(s), 5f), 0.2f), end = Mathf.Clamp01(Mathf.Min(v, 1f - v) * 40f);
                Vector3 outward = V(-way.y, way.x, 0f);
                return (V(at.x, at.y, 0f) + (outward * (c * 0.012f) + Vector3.forward * (s * 0.0105f)) * (box * end), (outward * c + Vector3.forward * s).normalized);
            };
            arch.paint = (p, n) =>
            {
                float shine = Mathf.Min(Mathf.Max(Mathf.Abs(p.x - 0.06f) - 0.007f, Mathf.Abs(p.y - 0.047f) - 0.003f), Mathf.Max(Mathf.Abs(p.x - 0.043f) - 0.004f, Mathf.Abs(p.y - 0.047f) - 0.002f));
                return Over(metal, C(150, 156, 158), Fill(shine));
            };

            const float half = 0.034f, reach = 0.115f;
            Part blade = new Part { name = "Saw", columns = 72, rows = 18, size = 256, line = C(20, 22, 24) };
            Vector2 Rim(float u)
            {
                float round = Mathf.PI * half, whole = 2f * reach + 2f * round, at = Mathf.Repeat(u, 1f) * whole;
                if (at < reach)
                    return new Vector2(at, -half);
                if (at < reach + round)
                    return new Vector2(reach + Mathf.Sin((at - reach) / half) * half, -Mathf.Cos((at - reach) / half) * half);
                if (at < 2f * reach + round)
                    return new Vector2(2f * reach + round - at, half);
                float back = (at - 2f * reach - round) / half;
                return new Vector2(-Mathf.Sin(back) * half, Mathf.Cos(back) * half);
            }
            float Inside(float z, float y) => half - new Vector2(z - Mathf.Clamp(z, 0f, reach), y).magnitude;
            blade.surface = (u, v) =>
            {
                Vector2 rim = Rim(u), core = new Vector2(Mathf.Clamp(rim.x, 0f, reach), 0f), outward = (rim - core).normalized;
                float turn = v * Mathf.PI, edge = Mathf.Sin(turn), thick = Mathf.Cos(turn) < 0f ? -1f : 1f;
                Vector2 at = Vector2.Lerp(core, rim, v < 0.02f || v > 0.98f ? 0f : Mathf.Pow(edge, 0.35f));
                return (V(thick * 0.0065f * Mathf.Pow(Mathf.Abs(Mathf.Cos(turn)), 0.4f), at.y, at.x), V(thick * (1f - edge) + 0.001f, outward.y * edge * edge, outward.x * edge * edge).normalized);
            };
            blade.shape = p => Mathf.Max(-Inside(p.z, p.y), Mathf.Abs(p.x) - 0.005f);
            blade.paint = (p, n) =>
            {
                float deep = Inside(p.z, p.y);
                Color color = Color.Lerp(C(158, 166, 172), C(182, 190, 195), Mathf.Clamp01(p.y * 12f + 0.5f));
                if (deep > 0.0085f)
                    return color;
                float along = p.z > reach ? Mathf.Atan2(p.y, p.z - reach) * half : p.z;
                color = Over(C(75, 84, 80), C(38, 43, 42), Fill(Mathf.Abs(Mathf.Repeat(along, 0.0125f) - 0.00625f) - 0.0007f));
                return Over(color, C(38, 43, 42), Fill(Mathf.Abs(deep - 0.008f) - 0.0007f));
            };
            for (int i = 0; i < 13; i++)
            {
                float u = Mathf.Lerp(0.1f, 0.66f, i / 12f);
                Vector2 rim = Rim(u), way = (Rim(u + 0.005f) - rim).normalized;
                blade.tufts.Add((V(0f, rim.y, rim.x), V(0f, -way.x + way.y * 0.35f, way.y + way.x * 0.35f), 0.017f, 0.0048f));
            }

            Part grip = new Part { name = "Grip", center = V(0f, 0.088f, -0.106f), columns = 20, rows = 14, size = 32, line = C(12, 14, 16), paint = (p, n) => Over(C(24, 27, 30), C(70, 76, 78), Mathf.Clamp01(n.y * 2f - 1.2f)) };
            grip.shape = p =>
            {
                Vector3 q = p - grip.center;
                q = V(Mathf.Abs(q.x) - 0.009f, Mathf.Abs(q.y) - 0.02f, Mathf.Abs(q.z) - 0.014f);
                return Vector3.Max(q, Vector3.zero).magnitude + Mathf.Min(Mathf.Max(q.x, Mathf.Max(q.y, q.z)), 0f) - 0.006f;
            };

            Vector3 Cord(float v) => V(0f, Mathf.Lerp(0f, 0.052f, v * v), Mathf.Lerp(0.006f, -0.05f, 1f - (1f - v) * (1f - v)));
            Vector3[] pull = { V(0f, 0.052f, -0.05f), V(0f, 0.081f, -0.043f), V(0f, 0.071f, -0.073f) };
            Vector3 Pull(float v)
            {
                float at = Mathf.Repeat(v, 1f) * 3f;
                int i = (int)at % 3;
                return Vector3.Lerp(pull[i], pull[(i + 1) % 3], at - (int)at);
            }

            Part Leg(bool front)
            {
                Part leg = new Part { name = "Leg", center = V(0f, -0.04f, 0f), columns = 28, rows = 20, size = 128, line = ink };
                leg.shape = p =>
                {
                    float d = front ? Limb(p, V(-0.004f, 0f, 0f), V(0f, -0.06f, 0f), 0.025f, 0.018f) : Join(Oval(p, V(-0.004f, -0.004f, 0f), V(0.03f, 0.036f, 0.036f)), Limb(p, V(0f, -0.02f, 0f), V(0f, -0.06f, 0f), 0.024f, 0.018f), 0.012f);
                    return Join(d, Oval(p, V(0f, -0.07f, 0.008f), V(0.021f, 0.0125f, 0.028f)), 0.012f);
                };
                leg.paint = (p, n) =>
                {
                    Color color = Skin(n);
                    if (p.z > 0.015f && p.y < -0.06f)
                        foreach (float x in new[] { -0.007f, 0.007f })
                            color = Over(color, ink, Fill(Stroke(p.x, p.y, x, -0.064f, x, -0.079f, 0.0005f, 0.001f)));
                    return color;
                };
                return leg;
            }

            return new[] { egg, arch, Tube("Cord", Cord, 0.0028f, false), Leg(true), Leg(false), blade, grip, Tube("Pull", Pull, 0.0028f, true) };
        }

        protected override void Build(Part[] parts)
        {
            body = Joint("Hips", holder, Hips);
            chest = Joint("Body", body, -Hips);
            head = Joint("Neck", chest, V(0f, 0.16f, 0.04f));
            AddFace(parts[0], chest);
            Transform handle = Joint("Handle", chest, V(0f, 0.243f, -0.012f));
            handle.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            Add(parts[1], handle);
            tail = Joint("Tail", chest, TailAt);
            Add(parts[2], tail);
            Add(parts[7], tail);
            saw = Joint("Saw", chest, V(0f, 0.165f, 0.062f));
            Add(parts[5], saw);
            Add(parts[6], chest);
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = i < 2 ? FrontLegAt : BackLegAt;
                legs[i] = Joint("Leg", chest, V(i % 2 == 0 ? -at.x : at.x, at.y, at.z));
                Add(parts[i < 2 ? 3 : 4], legs[i]);
            }
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            body.localRotation *= Quaternion.Euler(0f, Mathf.Sin(age * 0.8f) * 5f * (1f - run) * (1f - sleep), swing * 5f - touched * 0.6f + (happy ? Mathf.Sin(age * 14f) * 4f : 0f));
            float rev = happy ? 1f : 0f;
            saw.localRotation = Quaternion.Euler(-20f + Mathf.Sin(age * 70f) * 1.2f * rev, 0f, 0f);
            saw.localPosition = V(0f, 0.165f, 0.062f + Mathf.Sin(age * 90f) * 0.0012f * rev);
        }
    }
}
