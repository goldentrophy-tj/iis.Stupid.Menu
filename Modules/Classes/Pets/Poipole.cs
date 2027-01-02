/*
 * ii's Stupid Menu  Modules/Classes/Pets/Poipole.cs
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
    public sealed class Poipole : TwoLegPet
    {
        private Transform[] pods;
        private Transform stem;

        public Poipole(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Hips => V(0f, 0.11f, 0f);
        protected override Vector3 Neck => V(0f, 0.146f, 0f);
        protected override Vector3 HeadAt => V(0f, 0.056f, 0.004f);
        protected override Vector3 TailAt => V(0f, 0.1f, -0.006f);
        protected override Vector3 ArmAt => V(0.016f, 0.136f, 0.004f);
        protected override Vector3 LegAt => V(0.018f, 0.1f, 0.004f);
        protected override float SitDrop => 0.02f;
        protected override float ArmOut => 40f;
        protected override float Wag => 20f;

        protected override Part[] Sculpt()
        {
            Color purple = C(118, 66, 162), shade = C(80, 42, 122), pink = C(222, 72, 146), plum = C(172, 44, 112), glow = C(156, 232, 236), needle = C(204, 196, 228), line = C(34, 20, 48);
            Color Skin(Vector3 n) => Over(purple, shade, Mathf.Clamp01(-n.y * 1.2f - 0.1f));
            Color Pink(Vector3 n) => Over(pink, plum, Mathf.Clamp01(-n.y * 1.2f - 0.1f));

            Part headPart = new Part { name = "Head", columns = 96, rows = 64, size = 512, line = line, faceFront = 0f, faceTop = 1f };
            headPart.shape = p => Join(Oval(p, V(0f, 0.018f, 0f), V(0.066f, 0.064f, 0.064f)), Oval(p, V(0f, -0.022f, 0.004f), V(0.05f, 0.042f, 0.05f)), 0.03f);
            headPart.paint = (p, n) =>
            {
                float turn = Mathf.Atan2(p.x, p.z), cap = 0.056f - Mathf.Abs(Mathf.Sin(turn * 2f)) * 0.016f - p.y;
                Color color = Over(Skin(n), Pink(n), Fill(cap));
                return Over(color, line, Fill(Mathf.Min(Mathf.Abs(cap), Mathf.Abs(p.y - 0.006f + Mathf.Abs(Mathf.Sin(turn * 2f)) * 0.012f)) - 0.0007f));
            };
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y, mask = Mathf.Max(Ring(x, y, 0f, -0.034f, 0.05f, 0.037f), y + 0.021f - x * 0.62f);
                float gem = (x / 0.0095f + Mathf.Abs(y - 0.021f) / 0.021f - 1f) * 0.008f, hood = Mathf.Max((x / 0.017f + Mathf.Abs(y - 0.016f) / 0.037f - 1f) * 0.013f, -1f);
                if (y > -0.03f)
                    color = Over(color, purple, Fill(hood));
                color = Over(color, pink, Fill(mask));
                color = Over(color, line, Fill(Mathf.Min(Mathf.Abs(mask), y > -0.022f ? Mathf.Abs(hood) : 1f) - 0.0008f));
                color = Over(color, pink, Fill(gem));
                color = Over(color, line, Fill(Mathf.Abs(gem) - 0.0007f));
                if (look == 0)
                {
                    float eye = Mathf.Max(Ring(x, y, 0.0275f, -0.026f, 0.0175f, 0.0125f), y + 0.0305f - x * 0.42f);
                    color = Over(color, glow, Fill(eye));
                    color = Over(color, line, Fill(Mathf.Abs(eye) - 0.0009f));
                }
                else
                    color = Over(color, look == 1 ? line : glow, Fill(Arc(x, y, 0.0265f, look == 1 ? -0.019f : -0.036f, 0.0125f, look == 1 ? 215f : 25f, look == 1 ? 325f : 155f, look == 1 ? 0.0012f : 0.0024f)));
                float width = look == 2 ? 0.0155f : 0.0095f, mouth = look == 1 ? Stroke(x, y, 0f, -0.0475f, 0.008f, -0.0465f, 0.0002f, 0.0002f) : Mathf.Max(Ring(x, y, 0f, -0.0445f, width, look == 2 ? 0.0165f : 0.009f), y + 0.0445f - x * 0.2f);
                return Over(Over(color, glow, Fill(mouth)), line, Fill(Mathf.Abs(mouth) - 0.0009f));
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.12f, 0f), columns = 40, rows = 32, size = 96, line = line };
            bodyPart.shape = p => Join(Oval(p, V(0f, 0.1f, 0f), V(0.025f, 0.025f, 0.023f)), Limb(p, V(0f, 0.116f, 0f), V(0f, 0.152f, 0f), 0.0155f, 0.0135f), 0.02f);
            bodyPart.paint = (p, n) => p.z > 0f && p.y > 0.106f && Mathf.Abs(p.x) < 0.0085f + Mathf.Abs(p.y - 0.126f) * 0.5f ? Pink(n) : Skin(n);

            Part arm = Tube("Arm", new[] { Vector3.zero, V(-0.002f, -0.014f, 0.002f), V(0f, -0.036f, 0.008f) }, along => Mathf.Lerp(0.0075f, 0.0012f, along * along), (along, n) => Skin(n), line, 14, 14);
            Part leg = Tube("Leg", new[] { V(0f, 0.004f, 0f), V(-0.0035f, -0.014f, 0.006f), V(0f, -0.034f, 0.006f), V(0.001f, -0.052f, -0.002f) }, along => 0.0012f + Mathf.Sin(Mathf.Clamp01(along * 0.75f + 0.25f) * Mathf.PI) * 0.0145f, (along, n) => Skin(n), line, 18, 20);
            Part stemPart = Tube("Tail", new[] { V(0f, 0.004f, 0.004f), V(0f, -0.028f, -0.008f), V(0f, -0.058f, -0.034f), V(0f, -0.076f, -0.076f), V(0f, -0.06f, -0.118f), V(0f, -0.026f, -0.138f) }, along => Mathf.Lerp(0.022f, 0.0012f, Mathf.Pow(along, 0.8f)), (along, n) => along > 0.82f ? Pink(n) : Skin(n), line, 20, 36);
            Part fin = Tube("Fin", new[] { V(0f, 0f, 0f), V(0f, 0.012f, -0.006f), V(0f, 0.026f, -0.004f) }, along => Mathf.Lerp(0.0065f, 0.001f, along), (along, n) => Skin(n), line, 10, 10);

            Part pod = new Part { name = "Pod", center = V(0.004f, 0.018f, 0f), columns = 36, rows = 36, size = 96, line = line };
            pod.shape = p => Join(Oval(p, V(0f, 0.004f, 0f), V(0.017f, 0.038f, 0.026f)), Limb(p, V(0.002f, 0.03f, 0f), V(0.008f, 0.062f, 0f), 0.0145f, 0.0065f), 0.012f);
            pod.paint = (p, n) => p.y > 0.032f + p.z * 0.5f && n.x > -0.2f ? Pink(n) : Skin(n);
            Part spike = Tube("Needle", new[] { V(0f, -0.004f, 0f), V(0f, 0.022f, 0f), V(0f, 0.05f, 0f) }, along => Mathf.Lerp(0.0095f, 0.0042f, Mathf.Sqrt(along)), (along, n) => along > 0.98f ? line : needle, line, 14, 12);
            Part collar = new Part { name = "Cap", center = V(0f, 0f, 0f), columns = 32, rows = 16, size = 48, line = line, paint = (p, n) => Pink(n), shape = p => Join(Oval(p, V(0f, 0f, 0f), V(0.028f, 0.0105f, 0.028f)), Oval(p, V(0f, 0.008f, 0f), V(0.0155f, 0.0105f, 0.0155f)), 0.004f) };
            return new[] { headPart, bodyPart, null, arm, leg, stemPart, fin, pod, spike, collar };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            stem = Joint("Stem", tail, Vector3.zero);
            Add(parts[5], stem);
            Add(parts[6], Joint("Fin", stem, V(0f, -0.058f, -0.076f)));
            Add(parts[9], Joint("Cap", skull, V(0f, 0.08f, -0.002f)));
            Add(parts[8], Joint("Needle", skull, V(0f, 0.092f, -0.002f)));
            pods = Pair(parts[7], skull, V(0.06f, -0.012f, 0.002f), V(0f, 0f, -14f));
            foreach (Transform pod in pods)
            {
                Transform spike = Joint("Needle", pod, V(0.0075f, 0.06f, 0f));
                spike.localRotation = Quaternion.Euler(0f, 0f, -8f);
                spike.localScale = Vector3.one * 0.62f;
                Add(parts[8], spike);
            }
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            Vector3 lift = V(0f, (0.02f + Mathf.Sin(age * 2.4f) * 0.01f) * (1f - held) * (1f - sleep * 0.8f), 0f);
            body.localPosition += lift;
            body.localRotation *= Quaternion.Euler(run * 22f, 0f, 0f);
            head.localRotation *= Quaternion.Euler(run * -22f, 0f, 0f);
            stem.localRotation = Quaternion.Euler(Mathf.Sin(age * 2.4f - 1f) * 7f + run * 8f - held * 30f, 0f, 0f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                legs[i].localPosition += lift;
                legs[i].localRotation = Quaternion.Euler(10f + run * 34f + Mathf.Sin(age * 2.4f + i) * 7f - held * 10f, 0f, side * 9f);
                pods[i].localRotation = Quaternion.Euler(0f, 0f, side * (-14f - sleep * 16f + (happy ? Mathf.Sin(age * 14f) * 6f : 0f)));
            }
        }

        // It can fly, so it only hovers down
        protected override void Fall()
        {
            float bob = Mathf.Sin(age * 4.2f);
            Tumble(Quaternion.Euler(-14f, 0f, 0f), Quaternion.Euler(10f + bob * 4f, 0f, Mathf.Sin(age * 2.6f) * 10f));
            Blow(head, Quaternion.Euler(-10f, 0f, 0f), Quaternion.Euler(-4f, 0f, Mathf.Sin(age * 2.6f) * -6f));
            Blow(stem, Quaternion.Euler(-24f, 0f, 0f), Quaternion.Euler(26f + bob * 10f, 0f, 0f));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Blow(arms[i], Quaternion.Euler(0f, 0f, side * 22f), Quaternion.Euler(0f, 0f, side * (82f + Mathf.Sin(age * 9f) * 16f)));
                Dangle(i, Quaternion.Euler(20f, 0f, side * 5f), Quaternion.Euler(12f + bob * 8f, 0f, side * 14f));
                Blow(pods[i], Quaternion.Euler(0f, 0f, side * -24f), Quaternion.Euler(0f, 0f, side * (-4f + Flutter(i) * 3f)));
            }
            Land();
        }
    }
}
