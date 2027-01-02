/*
 * ii's Stupid Menu  Modules/Classes/Pets/Emolga.cs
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
    public sealed class Emolga : TwoLegPet
    {
        private Transform[] ears;

        public Emolga(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Hips => V(0f, 0.045f, 0f);
        protected override Vector3 Neck => V(0f, 0.118f, 0f);
        protected override Vector3 HeadAt => V(0f, 0.052f, 0.004f);
        protected override Vector3 TailAt => V(0f, 0.05f, -0.032f);
        protected override Vector3 ArmAt => V(0.03f, 0.104f, 0f);
        protected override Vector3 LegAt => V(0.022f, 0.02f, 0.002f);
        protected override float SitDrop => 0.01f;
        protected override float ArmOut => 62f;

        protected override Part[] Sculpt()
        {
            Color white = C(248, 248, 250), shade = C(196, 200, 212), black = C(74, 72, 80), yellow = C(252, 204, 66), gold = C(222, 164, 44), line = C(44, 40, 46), ink = C(30, 28, 32);
            Color Fur(Vector3 n) => Over(white, shade, Mathf.Clamp01(-n.y * 1.2f - 0.2f));

            Part headPart = new Part { name = "Head", columns = 88, rows = 56, size = 384, line = line, faceFront = -0.02f, faceTop = 1f };
            headPart.shape = p => Join(Oval(p, V(0f, 0.004f, 0f), V(0.069f, 0.059f, 0.062f)), Oval(Mirror(p), V(0.032f, -0.018f, 0.006f), V(0.043f, 0.037f, 0.05f)), 0.03f);
            headPart.paint = (p, n) =>
            {
                float x = Mathf.Abs(p.x), edge = p.y - 0.036f + Mathf.PingPong(x + 0.013f, 0.013f) * 1.5f - Mathf.Max(0f, x - 0.03f) * 0.4f;
                return p.z < 0.004f - x * 0.1f || edge > 0f ? black : Fur(n);
            };
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                if (p.z < 0f)
                    return color;
                color = Over(color, yellow, Fill(Ring(x, y, 0.0535f, -0.022f, 0.0145f, 0.0155f)));
                color = Over(color, gold, Fill(Mathf.Abs(Ring(x, y, 0.0535f, -0.022f, 0.0145f, 0.0155f)) - 0.0006f));
                color = Eyes(color, p, look, 0.0335f, 0.009f, 0.0125f, 0.0155f, C(84, 80, 78), ink);
                color = Over(color, ink, Fill(Ring(x, y, 0f, -0.0065f, 0.003f, 0.002f)));
                return look < 2 ? Smile(color, x, y, -0.0175f, 0.0075f, line) : Grin(color, x, y, -0.016f, 0.0165f, 0.021f, C(150, 56, 66), C(238, 130, 138), line);
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.07f, 0f), columns = 56, rows = 40, size = 128, line = line };
            bodyPart.shape = p => Join(Oval(p, V(0f, 0.052f, 0f), V(0.042f, 0.041f, 0.038f)), Oval(p, V(0f, 0.094f, 0f), V(0.031f, 0.036f, 0.029f)), 0.04f);
            bodyPart.paint = (p, n) => p.z < -0.012f && Mathf.Abs(p.x) < 0.03f ? black : Fur(n);

            Part tailPart = Slab("Tail", new[] { new Vector2(0f, -0.007f), new Vector2(0.05f, -0.018f), new Vector2(0.112f, -0.004f), new Vector2(0.074f, 0.02f), new Vector2(0.152f, 0.04f), new Vector2(0.092f, 0.052f), new Vector2(0.148f, 0.104f), new Vector2(0.066f, 0.08f), new Vector2(0.02f, 0.034f), new Vector2(0f, 0.007f) }, 0.009f, p => black, ink);

            Part arm = new Part { name = "Arm", center = V(0f, -0.03f, 0f), columns = 24, rows = 24, size = 48, line = line, paint = (p, n) => Fur(n) };
            arm.shape = p => Join(Limb(p, V(0f, 0.004f, 0f), V(0f, -0.052f, 0.002f), 0.0115f, 0.0075f), Limb(Mirror(p), V(0.003f, -0.056f, 0.002f), V(0.0065f, -0.068f, 0.003f), 0.0045f, 0.002f), 0.005f);
            Part leg = new Part { name = "Leg", center = V(0f, -0.006f, 0.006f), columns = 24, rows = 20, size = 48, line = line, paint = (p, n) => Fur(n) };
            leg.shape = p => Join(Oval(p, V(0f, 0.004f, 0f), V(0.0135f, 0.018f, 0.015f)), Oval(p, V(0f, -0.0115f, 0.01f), V(0.0115f, 0.0075f, 0.0195f)), 0.008f);

            Part wing = new Part { name = "Wing", center = V(0.021f, -0.03f, 0f), columns = 36, rows = 24, size = 64, line = line };
            wing.shape = p => Join(Oval(p, V(0.012f, -0.024f, 0f), V(0.028f, 0.031f, 0.0065f)), Oval(p, V(0.034f, -0.036f, 0f), V(0.026f, 0.027f, 0.0065f)), 0.02f);
            wing.paint = (p, n) => n.z < 0f ? black : yellow;

            Part ear = new Part { name = "Ear", center = V(0f, 0.036f, 0f), columns = 36, rows = 32, size = 160, line = line };
            ear.shape = p => Join(Oval(p, V(0f, 0.042f, 0f), V(0.0305f, 0.037f, 0.012f)), Oval(p, V(0f, 0.012f, 0f), V(0.02f, 0.022f, 0.012f)), 0.02f);
            ear.paint = (p, n) => p.z < 0f ? black : Over(Over(black, yellow, Fill(Ring(p.x, p.y, 0f, 0.039f, 0.0215f, 0.0295f))), white, Fill(Ring(p.x, p.y, 0f, 0.027f, 0.012f, 0.0185f)));
            return new[] { headPart, bodyPart, tailPart, arm, leg, wing, ear };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            tail.GetChild(0).localRotation = tail.GetChild(1).localRotation = Quaternion.Euler(0f, 90f, 0f);
            foreach (Transform arm in arms)
                Add(parts[5], arm);
            ears = Pair(parts[6], skull, V(0.034f, 0.042f, -0.006f), V(-6f, 0f, -26f));
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            float glide = run * (1f - held);
            Vector3 lift = V(0f, glide * (0.05f + Mathf.Sin(age * 5f) * 0.012f), 0f);
            body.localPosition += lift;
            body.localRotation = Quaternion.Euler(glide * 42f + sleep * 10f, 0f, Mathf.Sin(age * 3f) * 7f * glide);
            head.localRotation *= Quaternion.Euler(glide * -34f, 0f, 0f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, flick = Mathf.Max(0f, Mathf.Sin(age * 0.9f + i * 2f) - 0.96f) * 300f;
                legs[i].localPosition += lift + V(0f, 0.01f * glide, -0.01f * glide);
                legs[i].localRotation = Quaternion.Slerp(legs[i].localRotation, Quaternion.Euler(70f + Mathf.Sin(age * 6f + i) * 8f, 0f, side * 8f), glide);
                arms[i].localRotation = Quaternion.Slerp(arms[i].localRotation, Quaternion.Euler(0f, 0f, side * (78f + Mathf.Sin(age * 5f) * 8f)), glide);
                ears[i].localRotation = Quaternion.Euler(-6f - run * 26f - sleep * 16f, 0f, side * (-26f - sleep * 30f + (happy ? 10f : 0f) + flick));
            }
        }

        protected override void Fall()
        {
            float sway = Mathf.Sin(age * 2.6f);
            Tumble(Quaternion.Euler(-10f, 0f, 0f), Quaternion.Euler(66f + Mathf.Sin(age * 3.4f) * 6f, 0f, sway * 14f));
            Blow(head, Quaternion.Euler(-12f, 0f, 0f), Quaternion.Euler(-46f, 0f, sway * -8f));
            Blow(tail, Quaternion.Euler(-20f, 0f, 0f), Quaternion.Euler(-18f + Flutter(3f) * 6f, sway * 10f, 0f));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Blow(arms[i], Quaternion.Euler(0f, 0f, side * 34f), Quaternion.Euler(0f, 0f, side * (96f + Flutter(i) * (3f + panic * 5f))));
                Dangle(i, Quaternion.Euler(14f, 0f, side * 4f), Quaternion.Euler(8f + Flutter(i + 1f) * 4f, 0f, side * 34f));
                Blow(ears[i], Quaternion.Euler(-24f, 0f, side * -58f), Quaternion.Euler(-34f, 0f, side * (-30f + Flutter(i) * 6f)));
            }
            Land();
        }
    }
}
