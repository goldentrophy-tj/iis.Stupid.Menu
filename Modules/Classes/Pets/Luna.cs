/*
 * ii's Stupid Menu  Modules/Classes/Pets/Luna.cs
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
    /// <summary>Luna from Sailor Moon.</summary>
    public sealed class Luna : FourLegPet
    {
        private readonly Transform[] ears = new Transform[2];

        public Luna(Transform holder) : base(holder) { }

        protected override Vector3 Neck => V(0f, 0.196f, 0.054f);
        protected override Vector3 HeadAt => V(0f, 0.05f, 0.022f);
        protected override Vector3 TailAt => V(0f, 0.162f, -0.13f);
        protected override Vector3 FrontLegAt => V(0.023f, 0.112f, 0.04f);
        protected override Vector3 BackLegAt => V(0.027f, 0.112f, -0.09f);
        protected override float SitTilt => -38f;

        private static readonly Color fur = C(70, 58, 88), shade = C(44, 35, 58), light = C(86, 74, 106), ink = C(30, 16, 26);

        private static Color Coat(Vector3 normal) => Over(Over(fur, light, Mathf.Clamp01(normal.y * 1.4f - 0.6f)), shade, Mathf.Clamp01((-normal.y - 0.3f) * 5f));

        private static Vector3 Along(Vector3[] spine, float along)
        {
            float at = Mathf.Clamp(along, 0f, 0.9999f) * (spine.Length - 1);
            int i = (int)at;
            float t = at - i;
            Vector3 a = spine[Mathf.Max(i - 1, 0)], b = spine[i], c = spine[i + 1], d = spine[Mathf.Min(i + 2, spine.Length - 1)];
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
        }

        protected override Part[] Sculpt()
        {
            Part skullPart = new Part { name = "Head", columns = 84, rows = 56, size = 512, line = ink, faceFront = 0.005f, faceTop = 0.05f };
            skullPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.004f, -0.002f), V(0.061f, 0.054f, 0.054f));
                d = Join(d, Oval(Mirror(p), V(0.022f, -0.022f, 0.006f), V(0.038f, 0.033f, 0.045f)), 0.03f);
                return Join(d, Oval(p, V(0f, -0.024f, 0.047f), V(0.013f, 0.01f, 0.01f)), 0.016f);
            };
            Vector3 eyeWay = V(0.031f, -0.002f, 0.05f).normalized, eyeAt = Vector3.zero;
            for (int i = 0; i < 200 && skullPart.shape(eyeAt) < 0f; i++)
                eyeAt += eyeWay * 0.0005f;
            Vector3 across = Vector3.Cross(Vector3.up, V(0.3f, 0f, 1f).normalized).normalized;
            skullPart.paint = (p, n) =>
            {
                Color color = Coat(n);
                if (p.z < 0f)
                    return color;
                color = Over(color, C(240, 210, 78), Fill(Mathf.Max(Ring(p.x, p.y, 0f, 0.0335f, 0.0115f, 0.0112f), -Ring(p.x, p.y, 0f, 0.0395f, 0.0086f, 0.0092f))));
                color = Over(color, C(214, 104, 116), Mathf.Clamp01(1f - new Vector2((Mathf.Abs(p.x) - 0.036f) / 0.011f, (p.y + 0.03f) / 0.0055f).sqrMagnitude) * 0.4f);
                return Over(color, C(206, 128, 122), Fill(Ring(p.x, p.y, 0f, -0.0195f, 0.0032f, 0.0024f)));
            };
            skullPart.face = (p, look, color) =>
            {
                Vector3 at = Mirror(p) - eyeAt;
                float x = Vector3.Dot(at, across), y = at.y, side = Mathf.Abs(p.x);
                Color dark = C(34, 20, 30);
                if (look == 0)
                {
                    float eye = Ring(x + y * 0.1f, y, 0f, 0f, 0.0158f, 0.0205f);
                    color = Over(color, C(250, 248, 246), Fill(eye));
                    Color iris = Color.Lerp(C(230, 156, 70), C(142, 62, 40), Mathf.Clamp01(y * 45f + 0.45f));
                    iris = Over(iris, C(70, 28, 26), Fill(Ring(x, y, -0.0022f, 0.001f, 0.0045f, 0.0085f)));
                    iris = Over(iris, Color.white, Fill(Ring(p.x < 0f ? -x : x, y, p.x < 0f ? 0.006f : 0.001f, 0.0075f, 0.0042f, 0.0052f)));
                    color = Over(color, iris, Fill(Mathf.Max(eye, Ring(x, y, -0.002f, 0f, 0.0108f, 0.0165f))));
                    color = Over(color, dark, Fill(Mathf.Abs(eye) - (y > 0.004f ? 0.0014f : 0.0006f)));
                    foreach (float lash in new[] { 0f, 0.0055f, 0.011f })
                        color = Over(color, dark, Fill(Stroke(x, y, 0.0135f, 0.0085f - lash, 0.0215f, 0.0135f - lash * 1.3f, 0.0009f, 0.0003f)));
                }
                else
                    color = Over(color, dark, Fill(look == 1 ? Arc(x, y, 0f, 0.009f, 0.0165f, 205f, 335f, 0.0015f) : Arc(x, y, 0f, -0.01f, 0.0165f, 25f, 155f, 0.0017f)));
                if (look == 2)
                {
                    float mouth = Mathf.Max(Ring(side, p.y, 0f, -0.0275f, 0.0088f, 0.0125f), p.y + 0.0278f - side * 0.15f);
                    color = Over(color, C(222, 116, 122), Fill(mouth));
                    color = Over(color, dark, Fill(Mathf.Abs(mouth) - 0.0007f));
                }
                return Over(color, dark, Fill(Arc(side, p.y, 0.0055f, -0.0255f, 0.0055f, 185f, 345f, 0.0008f)));
            };

            Vector2 tip = new Vector2(0.06f, 0.108f), outside = new Vector2(0.064f, 0.012f), inside = new Vector2(0.01f, 0.05f);
            float Side(Vector2 at, Vector2 from, Vector2 to)
            {
                Vector2 way = (to - from).normalized;
                return Vector2.Dot(at - from, new Vector2(-way.y, way.x));
            }
            float Flat(Vector3 p) => Mathf.Max(Mathf.Max(Side(p, tip, outside), Side(p, inside, tip)), 0.022f - p.y);
            Part ear = new Part { name = "Ear", center = V(0.046f, 0.05f, 0f), columns = 28, rows = 18, size = 128, line = ink };
            ear.shape = p => -Join(-Flat(p) - 0.003f, Mathf.Lerp(0.012f, 0.004f, Mathf.InverseLerp(0.03f, 0.1f, p.y)) - Mathf.Abs(p.z), 0.006f);
            ear.paint = (p, n) => n.z < 0.1f || p.y < 0.03f ? fur : Over(fur, Over(C(206, 142, 140), C(150, 92, 108), Mathf.Clamp01((0.05f - p.y) * 40f)), Fill(Flat(p) + 0.0095f));

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.148f, -0.03f), columns = 56, rows = 40, size = 128, line = ink, paint = (p, n) => Coat(n) };
            bodyPart.shape = p =>
            {
                float d = Join(Oval(p, V(0f, 0.143f, -0.085f), V(0.041f, 0.044f, 0.052f)), Oval(p, V(0f, 0.146f, 0.012f), V(0.035f, 0.042f, 0.056f)), 0.05f);
                d = Join(d, Oval(Mirror(p), V(0.022f, 0.122f, -0.092f), V(0.024f, 0.038f, 0.034f)), 0.02f);
                return Join(d, Limb(p, V(0f, 0.155f, 0.03f), V(0f, 0.206f, 0.058f), 0.031f, 0.025f), 0.03f);
            };

            Vector3[] spine = { V(0f, -0.01f, 0.02f), V(0f, 0.005f, -0.025f), V(0f, 0.055f, -0.055f), V(0f, 0.12f, -0.062f), V(0f, 0.17f, -0.045f), V(0f, 0.185f, -0.008f), V(0f, 0.165f, 0.01f) };
            Part tailPart = new Part { name = "Tail", columns = 12, rows = 40, size = 64, line = ink, paint = (p, n) => Coat(n) };
            tailPart.surface = (u, v) =>
            {
                Vector3 way = (Along(spine, v + 0.01f) - Along(spine, v - 0.01f)).normalized, up = Vector3.Cross(way, Vector3.right).normalized;
                Vector3 round = Vector3.right * Mathf.Sin(u * Mathf.PI * 2f) + up * Mathf.Cos(u * Mathf.PI * 2f);
                return (Along(spine, v) + round * (Mathf.Lerp(0.0095f, 0.0075f, v) * Mathf.Sqrt(Mathf.Clamp01((1f - v) * 18f))), round);
            };

            Part Leg(bool front)
            {
                Part leg = new Part { name = "Leg", center = V(0f, -0.05f, 0f), columns = 28, rows = 24, size = 192, line = ink };
                leg.shape = p => Join(Limb(p, Vector3.zero, V(0f, -0.09f, 0f), front ? 0.0175f : 0.022f, 0.0105f), Oval(p, V(0f, -0.103f, 0.006f), V(0.0145f, 0.01f, 0.0195f)), 0.012f);
                leg.paint = (p, n) =>
                {
                    Color color = Beans(Coat(n), C(206, 142, 140), p, n, 0.006f, 0.0145f);
                    if (p.z > 0.014f && p.y < -0.095f)
                        foreach (float x in new[] { -0.005f, 0.005f })
                            color = Over(color, ink, Fill(Stroke(p.x, p.y, x, -0.099f, x, -0.11f, 0.0004f, 0.0007f)));
                    return color;
                };
                return leg;
            }

            Part whiskers = new Part { name = "Whiskers", center = V(0.03f, -0.026f, 0.036f), columns = 8, rows = 6, size = 16, line = ink, paint = (p, n) => C(216, 206, 214) };
            whiskers.shape = p => (p - whiskers.center).magnitude - 0.004f;
            for (int i = 0; i < 3; i++)
                whiskers.tufts.Add((V(0.041f, -0.02f - i * 0.006f, 0.035f), V(1f, 0.25f - i * 0.25f, -0.1f), 0.075f, 0.001f));

            return new[] { skullPart, bodyPart, tailPart, Leg(true), Leg(false), ear, whiskers };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            for (int i = 0; i < 2; i++)
            {
                ears[i] = Joint("Ear", skull, Vector3.zero);
                Transform hairs = Joint("Whiskers", skull, Vector3.zero);
                ears[i].localScale = hairs.localScale = V(i == 0 ? -1f : 1f, 1f, 1f);
                Add(parts[5], ears[i]);
                Add(parts[6], hairs);
                hairs.GetChild(0).gameObject.SetActive(false);
            }
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            tail.localRotation *= Quaternion.Euler(0f, 0f, sit * 34f + sleep * 60f);
            for (int i = 0; i < 2; i++)
                ears[i].localRotation = Quaternion.Euler(0f, 0f, (i == 0 ? 1f : -1f) * (sleep * 7f + Mathf.Pow(Mathf.Max(0f, Mathf.Sin(age * 1.1f + i * 2f)), 30f) * 7f));
        }
    }
}
