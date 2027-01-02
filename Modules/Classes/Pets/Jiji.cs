/*
 * ii's Stupid Menu  Modules/Classes/Pets/Jiji.cs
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
    /// <summary>Jiji, the black cat from Kiki's Delivery Service.</summary>
    public sealed class Jiji : FourLegPet
    {
        // Every size comes from the film as a part of the head's width
        private const float W = 0.115f;

        private readonly Transform[] ears = new Transform[2];

        public Jiji(Transform holder) : base(holder) { }

        protected override Vector3 Neck => V(0f, 0.185f, 0.055f);
        protected override Vector3 HeadAt => V(0f, 0.04f, 0.03f);
        protected override Vector3 TailAt => V(0f, 0.158f, -0.106f);
        protected override Vector3 FrontLegAt => V(0.022f, 0.115f, 0.04f);
        protected override Vector3 BackLegAt => V(0.024f, 0.115f, -0.085f);
        protected override float SitTilt => -55f;
        protected override float SitDrop => 0.07f;
        protected override float SleepDrop => 0.07f;

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                ears[i] = Joint("Ear", skull, V(side * 0.26f * W, 0.3f * W, -0.03f * W));
                ears[i].localScale = V(side, 1f, 1f);
                Add(parts[5], ears[i]);
                Transform whiskers = Joint("Whiskers", skull, Vector3.zero);
                whiskers.localScale = V(side, 1f, 1f);
                Add(parts[6], whiskers);
            }
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            float awake = 1f - sleep, sway = Mathf.Sin(age * (happy || run > 0.3f ? 7f : 1.7f));
            head.localPosition = Neck + V(0f, sit * 0.036f - 0.012f - sleep * 0.012f + held * 0.022f, sit * 0.014f + sleep * 0.01f);
            head.localRotation *= Quaternion.Euler(0f, Mathf.Sin(age * 0.55f) * 14f * sit, 0f);
            tail.localRotation = Quaternion.Inverse(body.localRotation) * Quaternion.Euler(Mathf.Lerp(-6f - sit * 8f - run * 8f, -86f, sleep) - held * 110f, sleep * 40f, (sway * 7f - sit * 29f) * awake);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, twitch = Mathf.Max(0f, Mathf.Sin(age * 1.3f + i * 2.4f) - 0.96f) * Mathf.Sin(age * 40f) * 220f;
                ears[i].localRotation = Quaternion.Euler(-10f * sleep - 14f * held, 0f, -side * (Mathf.Abs(touched) * 1.6f + 16f * sleep + 20f * scruffed * held + twitch));
                legs[i].localRotation = Quaternion.Slerp(legs[i].localRotation, Quaternion.Euler(-SitTilt, 0f, 0f), sit);
                legs[i].localPosition = V(side * FrontLegAt.x, FrontLegAt.y + sit * 0.013f, FrontLegAt.z - sit * 0.022f);
                legs[i].localScale = V(-side, 1f + sit * 0.16f, 1f);
                legs[i + 2].localPosition = V(side * (BackLegAt.x + sit * 0.01f), BackLegAt.y, BackLegAt.z);
                legs[i + 2].localRotation = Quaternion.Slerp(legs[i + 2].localRotation, Quaternion.Euler(-SitTilt - 58f, side * 14f, 0f), sit);
                legs[i + 2].localScale = V(-side * (1f + sit * 0.25f), 1f - sit * 0.42f, 1f + sit * 0.4f);
            }
        }

        protected override Part[] Sculpt()
        {
            Color fur = C(24, 32, 42), light = C(40, 52, 67), shade = C(10, 19, 26), line = C(4, 6, 8), black = C(5, 8, 8), white = C(206, 230, 212);

            Color Coat(Vector3 normal) => Over(Over(fur, light, Mathf.Clamp01(normal.y * 1.4f - 0.5f)), shade, Mathf.Clamp01(-normal.y * 1.6f - 0.2f));

            Part headPart = new Part { name = "Head", columns = 80, rows = 52, size = 512, line = line, faceTop = 0.2f * W };
            headPart.shape = p =>
            {
                Vector3 q = p / W, m = Mirror(q);
                float d = Join(Oval(q, V(0f, 0.02f, 0f), V(0.475f, 0.37f, 0.42f)), Oval(m, V(0.2f, -0.06f, 0.04f), V(0.3f, 0.29f, 0.32f)), 0.1f);
                return Join(d, Oval(q, V(0f, -0.13f, 0.34f), V(0.16f, 0.1f, 0.12f)), 0.08f) * W;
            };
            headPart.paint = (p, n) => Coat(n);
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                if (look == 1)
                    color = Over(color, C(112, 128, 144), Fill(Arc(x, y, 0.235f * W, 0.13f * W, 0.17f * W, 215f, 325f, 0.012f * W)));
                else
                {
                    float eye = Ring(x, y, 0.235f * W, 0f, 0.138f * W, 0.176f * W);
                    color = Over(color, line, Fill(eye - 0.012f * W));
                    color = Over(color, white, Fill(eye));
                    color = Over(color, black, Fill(Ring(x, y, 0.185f * W, 0f, 0.046f * W, 0.07f * W)));
                }
                color = Over(color, line, Fill(Arc(x, y, 0f, -0.1f * W, 0.06f * W, 45f, 135f, 0.009f * W)));
                color = Over(color, C(162, 92, 96), Fill(Ring(x, y, 0f, -0.09f * W, Mathf.Clamp(0.092f + y / W * 0.5f, 0.02f, 0.05f) * W, 0.027f * W)));
                if (look < 2)
                    return Over(color, C(4, 7, 10), Fill(Arc(x, y, 0f, -0.3f * W, 0.06f * W, 35f, 145f, 0.009f * W)));
                float top = (-0.15f + x / W * x / W * 0.35f) * W, mouth = Mathf.Max(Ring(x, y, 0f, -0.15f * W, 0.28f * W, 0.19f * W), y - top);
                color = Over(color, line, Fill(mouth - 0.012f * W));
                color = Over(color, C(200, 55, 94), Fill(mouth));
                color = Over(color, C(228, 95, 120), Fill(Mathf.Max(mouth, Ring(x, y, 0f, -0.32f * W, 0.17f * W, 0.08f * W))));
                return Over(color, Color.white, Fill(Mathf.Max(mouth, Mathf.Abs(x - 0.2f * W) * 0.9f - (y - top + 0.075f * W) * 0.42f)));
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.145f, -0.03f), columns = 48, rows = 36, size = 192, line = line };
            bodyPart.shape = p =>
            {
                float d = Join(Oval(p, V(0f, 0.142f, -0.074f), V(0.037f, 0.042f, 0.05f)), Oval(p, V(0f, 0.141f, 0.008f), V(0.041f, 0.043f, 0.06f)), 0.04f);
                return Join(d, Limb(p, V(0f, 0.155f, 0.03f), V(0f, 0.195f, 0.062f), 0.032f, 0.0195f), 0.03f);
            };
            bodyPart.paint = (p, n) => Coat(n);
            for (int i = 0; i < 6; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f, along = i / 2 * 0.009f;
                bodyPart.tufts.Add((V(side * (0.022f + along * 0.5f), 0.183f - along * 0.8f, 0.052f - along * 0.6f), V(side * 0.8f, -0.6f, -0.3f), 0.013f, 0.0045f));
            }

            Vector3 Spine(float along) => V(Mathf.Pow(Mathf.Max(0f, along - 0.72f) / 0.28f, 2f) * -0.012f, along * 1.95f * W, Mathf.Sin(along * 5.5f) * -0.011f - Mathf.Pow(Mathf.Max(0f, along - 0.72f) / 0.28f, 2f) * 0.022f);
            Part tailPart = new Part { name = "Tail", columns = 14, rows = 32, size = 64, line = line, paint = (p, n) => Coat(n) };
            tailPart.surface = (u, v) =>
            {
                float along = Mathf.Clamp01(v / 0.88f), dome = Mathf.Clamp01((v - 0.88f) / 0.12f) * Mathf.PI * 0.5f;
                Vector3 way = (Spine(along + 0.01f) - Spine(along - 0.01f)).normalized, up = Vector3.Cross(way, Vector3.right).normalized;
                Vector3 round = Vector3.right * Mathf.Sin(u * Mathf.PI * 2f) + up * Mathf.Cos(u * Mathf.PI * 2f), normal = round * Mathf.Cos(dome) + way * Mathf.Sin(dome);
                float rag = Mathf.Sin(dome * 2f) * Mathf.Cos(u * Mathf.PI * 14f) * 0.0035f;
                return (Spine(along) + normal * (0.0098f + along * 0.0008f) + way * rag, normal);
            };

            Part Leg(bool front)
            {
                Part leg = new Part { name = "Leg", center = V(0f, -0.05f, 0f), columns = 28, rows = 28, size = 192, line = line };
                leg.shape = p =>
                {
                    float d = Join(Limb(p, V(0f, 0f, 0f), V(0f, -0.1f, 0f), front ? 0.019f : 0.018f, 0.0135f), Oval(p, V(0f, -0.103f, 0.005f), V(0.0168f, 0.0125f, 0.021f)), 0.01f);
                    return front ? d : Join(d, Oval(p, V(0f, -0.006f, 0.002f), V(0.021f, 0.034f, 0.034f)), 0.02f);
                };
                leg.paint = (p, n) =>
                {
                    float toes = Mathf.Max(0.02f - p.z + Mathf.Abs(p.x) * 0.5f, Mathf.Max(p.y + 0.096f, Mathf.Abs(Mathf.Abs(p.x) - 0.0055f) - 0.0007f));
                    return Beans(Over(Over(Coat(n), shade, Mathf.Clamp01(-p.x * 30f - 0.1f)), line, Fill(toes)), C(132, 98, 112), p, n, 0.005f, 0.0168f);
                };
                return leg;
            }

            Part earPart = new Part { name = "Ear", columns = 48, rows = 12, size = 192, line = line };
            float Outside(float y) => Mathf.Sqrt(0.893f - (y - 0.17f) * (y - 0.17f)) - 0.72f;
            Vector2 Rim(float u)
            {
                float y = Mathf.Lerp(-0.2f, 0.59f, u * 2f);
                return u < 0.5f ? new Vector2(Outside(y), y) : u < 0.85f ? Vector2.Lerp(new Vector2(Outside(0.59f), 0.59f), new Vector2(-0.2f, 0.02f), (u - 0.5f) / 0.35f) : Vector2.Lerp(new Vector2(-0.2f, 0.02f), new Vector2(Outside(-0.2f), -0.2f), (u - 0.85f) / 0.15f);
            }
            earPart.surface = (u, v) =>
            {
                Vector2 middle = new Vector2(0.02f, 0.12f), edge = Rim(Mathf.Repeat(u, 1f)) - middle, flat = middle + edge * Mathf.Sin(v * Mathf.PI);
                float front = Mathf.Cos(v * Mathf.PI), round = Mathf.Sin(v * Mathf.PI);
                Vector2 way = edge.normalized * round;
                return (V(flat.x, flat.y, front * 0.05f - flat.x * 0.55f) * W, V(way.x + front * 0.4f, way.y, front * 0.9f - way.x * 0.3f).normalized);
            };
            earPart.paint = (p, n) =>
            {
                Vector3 q = p / W;
                float jag = Mathf.Abs(Mathf.Repeat(q.x * 16f, 1f) - 0.5f) * 0.09f;
                float open = Mathf.Max(Mathf.Max(q.x - Outside(q.y) + 0.018f, q.y * 0.2f + 0.005f - q.x), Mathf.Max(0.03f + jag - q.y - q.x * 0.9f, -q.x * 0.55f - q.z));
                return Over(Coat(n), Over(C(100, 86, 132), C(78, 68, 106), Mathf.Clamp01(0.7f - q.y * 2f)), Fill(open * W));
            };

            Part whiskerPart = new Part { name = "Whiskers", columns = 4, rows = 6, size = 8, line = line, paint = (p, n) => line };
            whiskerPart.surface = (u, v) =>
            {
                int at = Mathf.RoundToInt(v * 6f), hair = Mathf.Min(at / 2, 2);
                Vector3 spot = at % 2 == 1 ? V(0.74f, 0.02f - hair * 0.15f, 0.16f) : V(0.3f, -0.12f - at * 0.02f, 0.2f);
                Vector3 round = V(0f, Mathf.Cos(u * Mathf.PI * 2f), Mathf.Sin(u * Mathf.PI * 2f));
                return (spot * W + round * (at % 2 == 1 ? 0.0004f : 0.0009f), round * 0.05f);
            };

            return new[] { headPart, bodyPart, tailPart, Leg(true), Leg(false), earPart, whiskerPart };
        }
    }
}
