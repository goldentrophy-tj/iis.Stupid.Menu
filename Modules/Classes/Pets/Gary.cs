/*
 * ii's Stupid Menu  Modules/Classes/Pets/Gary.cs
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
    public sealed class Gary : SculptedPet
    {
        protected override Vector3 MouthAt => new Vector3(0f, 0.04f, 0.17f);
        private static readonly Vector3 StalkAt = V(0.026f, 0.04f, 0.098f);

        private Transform shell, foot;
        private Transform[] stalks, eyes;
        private readonly MeshRenderer[] balls = new MeshRenderer[2];

        public Gary(Transform holder) : base(holder) { }

        public override Vector3 Ribs => V(0f, 0.12f, -0.03f);
        public override Vector3 ScruffPoint => V(0f, 0.28f, -0.03f);
        public override float RibsTilt => -30f;
        public override float ScruffTilt => -50f;
        protected override float StepRate => 5f + pace * 3f;

        protected override Part[] Sculpt()
        {
            Color pink = C(250, 176, 172), rose = C(226, 132, 134), red = C(188, 34, 52), spot = C(134, 146, 204), blue = C(136, 206, 238), deep = C(98, 164, 206), lime = C(218, 234, 180), line = C(34, 28, 34);

            Part shellPart = new Part { name = "Shell", center = V(0f, 0.15f, -0.03f), columns = 88, rows = 64, size = 384, line = line };
            shellPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.168f, -0.034f), V(0.074f, 0.122f, 0.118f));
                d = Join(d, Oval(p, V(0f, 0.075f, -0.026f), V(0.056f, 0.045f, 0.086f)), 0.05f);
                return Join(d, Oval(p, V(0f, 0.046f, -0.024f), V(0.064f, 0.0125f, 0.1f)), 0.008f);
            };
            Vector2[] swirl =
            {
                new Vector2(-0.058f, 0.03f), new Vector2(-0.012f, 0.088f), new Vector2(0f, 0.13f), new Vector2(-0.006f, 0.168f), new Vector2(-0.03f, 0.197f),
                new Vector2(-0.055f, 0.196f), new Vector2(-0.07f, 0.174f), new Vector2(-0.066f, 0.148f), new Vector2(-0.048f, 0.136f), new Vector2(-0.034f, 0.146f), new Vector2(-0.036f, 0.158f)
            };
            Vector2 Along(float t)
            {
                float at = Mathf.Min(t, 0.9999f) * (swirl.Length - 1);
                int i = (int)at;
                t = at - i;
                Vector2 a = swirl[Mathf.Max(i - 1, 0)], b = swirl[i], c = swirl[i + 1], d = swirl[Mathf.Min(i + 2, swirl.Length - 1)];
                return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
            }
            shellPart.paint = (p, n) =>
            {
                Color color = Over(pink, rose, Mathf.Clamp01(-n.y * 1.2f - 0.1f) * 0.8f);
                if (Mathf.Abs(p.x) < 0.012f)
                    return color;
                float mark = 1f;
                for (int i = 0; i < 40; i++)
                {
                    Vector2 from = Along(i / 40f), to = Along((i + 1) / 40f);
                    mark = Mathf.Min(mark, Stroke(p.z, p.y, from.x, from.y, to.x, to.y, 0.0105f - i * 0.00014f, 0.0104f - i * 0.00014f));
                }
                color = Over(color, red, Fill(mark));
                float spots = Mathf.Min(Ring(p.z, p.y, -0.03f, 0.238f, 0.022f, 0.0125f), Mathf.Min(Ring(p.z, p.y, 0.022f, 0.212f, 0.0095f, 0.0085f), Mathf.Min(Ring(p.z, p.y, -0.088f, 0.22f, 0.0095f, 0.008f), Mathf.Min(Ring(p.z, p.y, 0.04f, 0.158f, 0.0085f, 0.01f), Ring(p.z, p.y, -0.114f, 0.172f, 0.009f, 0.0085f)))));
                return Over(color, spot, Fill(spots));
            };

            Part footPart = new Part { name = "Foot", center = V(0f, 0.024f, 0f), columns = 96, rows = 32, size = 256, line = line };
            footPart.shape = p =>
            {
                float wave = Mathf.Sin(Mathf.Atan2(p.x * 1.8f, p.z) * 13f);
                float d = Oval(p, V(0f, 0.02f, 0f), V(0.062f, 0.024f, 0.13f));
                d = Join(d, Oval(p, V(0f, 0.032f, 0.098f), V(0.042f, 0.026f, 0.042f)), 0.025f);
                d = Join(d, Oval(p, V(0f, 0.008f + wave * 0.0025f, -0.006f), V(0.079f + wave * 0.0035f, 0.0075f, 0.152f + wave * 0.003f)), 0.01f);
                return Mathf.Max(d, -p.y) * 0.85f;
            };
            footPart.paint = (p, n) =>
            {
                float wave = Mathf.Sin(Mathf.Atan2(p.x * 1.8f, p.z) * 13f);
                Color color = Over(blue, deep, Mathf.Clamp01(-n.y * 1.2f));
                color = Over(color, lime, Mathf.Clamp01((0.0155f + wave * 0.001f - p.y) * 900f) * (p.z > 0.12f && Mathf.Abs(p.x) < 0.024f ? 0f : 1f));
                if (p.z < 0.1f)
                    return color;
                float mouth = Mathf.Max(Ring(p.x, p.y, 0f, 0.021f, 0.0185f, 0.0068f), -1f);
                color = Over(color, C(120, 44, 48), Fill(mouth));
                return Over(color, line, Fill(Mathf.Abs(mouth) - 0.001f));
            };

            Part stalk = Tube("Stalk", new[] { Vector3.zero, V(0.003f, 0.05f, 0.006f), V(0.008f, 0.1f, 0.01f), V(0.012f, 0.145f, 0.012f) }, along => Mathf.Lerp(0.0105f, 0.0065f, Mathf.Clamp01(along * 1.6f)), (along, n) => Over(blue, deep, Mathf.Clamp01(-n.z * 0.8f)), line, 14, 20);

            Part ball = new Part { name = "Eye", columns = 40, rows = 32, size = 192, line = line, faceFront = -1f, faceTop = 1f, shape = p => p.magnitude - 0.0335f, paint = (p, n) => Over(lime, C(178, 200, 142), Mathf.Clamp01(-n.y * 1.2f - 0.1f)) };
            ball.face = (p, look, color) =>
            {
                float lid = look == 0 ? 0.0225f : look == 1 ? -0.02f : -0.002f, height = p.y - p.z * 0.1f - lid;
                if (p.z > 0f)
                {
                    color = Over(color, C(244, 126, 44), Fill(Ring(p.x, p.y, 0f, 0f, 0.0132f, 0.0135f)));
                    color = Over(color, line, Fill(Ring(p.x, p.y, 0f, 0f, 0.0062f, 0.0064f)));
                }
                color = Over(color, blue, Fill(-height));
                return Over(color, line, Fill(Mathf.Abs(height) - 0.0009f));
            };
            return new[] { footPart, shellPart, stalk, ball };
        }

        protected override void Build(Part[] parts)
        {
            chest = Joint("Body", holder, Vector3.zero);
            foot = Joint("Foot", chest, Vector3.zero);
            Add(parts[0], foot);
            shell = Joint("Shell", chest, V(0f, 0.04f, -0.03f));
            Transform hull = Joint("Hull", shell, V(0f, -0.04f, 0.03f));
            Add(parts[1], hull);
            stalks = Pair(parts[2], chest, StalkAt, Vector3.zero);
            eyes = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                eyes[i] = Joint("Eye", stalks[i], V(0.012f, 0.172f, 0.014f));
                balls[i] = Add(parts[3], eyes[i]);
            }
            faceRenderer = balls[0];
            faces = parts[3].materials;
        }

        protected override void Pose(float delta)
        {
            float push = Mathf.Sin(stride) * walk, low = Mathf.Max(sleep, scruffed * 0.4f);
            foot.localScale = V(1f - push * 0.05f, 1f + push * 0.06f, 1f + push * 0.08f);
            shell.localRotation = Quaternion.Euler(push * -4f + (happy ? Mathf.Sin(age * 14f) * 3f : 0f), 0f, Mathf.Sin(stride * 0.5f) * 3f * walk + touched * 0.4f);
            shell.localScale = V(1f + breath * 0.008f, 1f + breath * 0.01f, 1f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, sway = Mathf.Sin(age * (happy ? 8f : 1.3f) + i * 0.7f) * (happy ? 7f : 3f) * (1f - sleep);
                stalks[i].localPosition = V(side * StalkAt.x, StalkAt.y, StalkAt.z);
                stalks[i].localRotation = Quaternion.Euler(run * -10f + push * 5f + low * 16f + sway * 0.5f + held * 14f, 0f, sway - touched * 0.8f);
                stalks[i].localScale = V(side, 1f - low * 0.5f + sit * 0.04f, 1f);
                eyes[i].localScale = V(1f, 1f / stalks[i].localScale.y, 1f);
                eyes[i].localRotation = Quaternion.Inverse(stalks[i].localRotation);
            }
            if (balls[1].sharedMaterial != balls[0].sharedMaterial)
                balls[1].sharedMaterial = balls[0].sharedMaterial;
        }
    }
}
