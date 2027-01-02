/*
 * ii's Stupid Menu  Modules/Classes/Pets/Buneary.cs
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
    public sealed class Buneary : TwoLegPet
    {
        private Transform tall, rolled;

        public Buneary(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Hips => V(0f, 0.05f, 0f);
        protected override Vector3 Neck => V(0f, 0.124f, 0f);
        protected override Vector3 HeadAt => V(0f, 0.05f, 0.004f);
        protected override Vector3 TailAt => V(0f, 0.046f, -0.052f);
        protected override Vector3 ArmAt => V(0.026f, 0.112f, 0.004f);
        protected override Vector3 LegAt => V(0.024f, 0.028f, 0.004f);
        protected override float SitDrop => 0.014f;
        protected override float ArmOut => 58f;

        protected override Part[] Sculpt()
        {
            Color brown = C(192, 126, 106), shade = C(150, 88, 74), cream = C(246, 232, 158), dim = C(212, 190, 108), pink = C(240, 158, 172), line = C(66, 38, 34), ink = C(32, 24, 26);
            Color Fur(Vector3 n) => Over(brown, shade, Mathf.Clamp01(-n.y * 1.3f - 0.2f));
            Color Fluff(Vector3 n) => Over(cream, dim, Mathf.Clamp01(-n.y * 1.2f - 0.05f));

            Part headPart = new Part { name = "Head", columns = 80, rows = 52, size = 384, line = line, faceFront = 0f, faceTop = 1f, paint = (p, n) => Fur(n) };
            headPart.shape = p => Join(Oval(p, V(0f, 0.004f, 0f), V(0.063f, 0.055f, 0.058f)), Oval(p, V(0f, -0.018f, 0.016f), V(0.046f, 0.034f, 0.046f)), 0.03f);
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                color = Eyes(color, p, look, 0.0325f, -0.003f, 0.0092f, 0.0135f, C(70, 52, 50), ink);
                color = Over(color, cream, Fill(Ring(x, y, 0.0285f, 0.0225f, 0.0052f, 0.0056f)));
                color = Over(color, line, Fill(Mathf.Abs(Ring(x, y, 0.0285f, 0.0225f, 0.0052f, 0.0056f)) - 0.0005f));
                color = Over(color, pink, Fill(Mathf.Max(Ring(x, y, 0f, -0.012f, 0.0062f, 0.0056f), y + 0.0098f)));
                color = Over(color, line, Fill(Stroke(x, y, 0f, -0.018f, 0f, -0.028f, 0.0006f, 0.0006f)));
                return look < 2 ? Over(color, line, Fill(Arc(x, y, 0f, -0.0105f, 0.018f, 230f, 310f, 0.0009f))) : Grin(color, x, y, -0.0275f, 0.0115f, 0.0135f, C(150, 56, 60), C(240, 136, 144), line);
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.09f, 0f), columns = 40, rows = 32, size = 64, line = line, paint = (p, n) => Fur(n) };
            bodyPart.shape = p => Join(Oval(p, V(0f, 0.07f, 0f), V(0.034f, 0.034f, 0.032f)), Oval(p, V(0f, 0.105f, 0f), V(0.026f, 0.032f, 0.025f)), 0.03f);
            Part puff = new Part { name = "Fluff", center = V(0f, 0.058f, 0f), columns = 72, rows = 44, size = 192, line = line, paint = (p, n) => Fluff(n), shape = p => Puff(p, V(0f, 0.058f, 0f), V(0.054f, 0.038f, 0.05f), 0.26f) };
            Part tailPart = new Part { name = "Tail", center = V(0f, 0f, -0.004f), columns = 32, rows = 22, size = 64, line = line, paint = (p, n) => Fluff(n), shape = p => Puff(p, V(0f, 0f, -0.004f), V(0.017f, 0.017f, 0.016f), 0.3f) };

            Part arm = new Part { name = "Arm", center = V(0f, -0.02f, 0f), columns = 24, rows = 20, size = 48, line = line, paint = (p, n) => Fur(n) };
            arm.shape = p => Join(Limb(p, Vector3.zero, V(0f, -0.036f, 0.004f), 0.0095f, 0.0115f), Oval(Mirror(p), V(0.0055f, -0.045f, 0.005f), V(0.0055f, 0.0075f, 0.0065f)), 0.004f);
            Part leg = new Part { name = "Leg", center = V(0f, -0.012f, 0.008f), columns = 32, rows = 22, size = 64, line = line };
            leg.shape = p => Join(Oval(p, V(0f, -0.002f, 0f), V(0.0165f, 0.02f, 0.0175f)), Oval(p, V(0f, -0.0175f, 0.014f), V(0.0165f, 0.0105f, 0.0265f)), 0.01f);
            leg.paint = (p, n) => p.z > 0.028f ? Over(Fluff(n), line, Fill(Stroke(Mathf.Abs(p.x), p.y, 0.0055f, -0.012f, 0.0058f, -0.025f, 0.0004f, 0.0007f))) : Fluff(n);

            Part ear = new Part { name = "Ear", center = V(0f, 0.05f, 0f), columns = 32, rows = 36, size = 128, line = line };
            ear.shape = p => Join(Oval(p, V(0f, 0.036f, 0f), V(0.02f, 0.05f, 0.012f)), Oval(p, V(0f, 0.084f, 0f), V(0.0255f, 0.03f, 0.014f)), 0.02f);
            ear.paint = (p, n) => p.z > 0f ? Over(Fur(n), pink, Fill(Ring(p.x, p.y, 0f, 0.05f, 0.0105f, 0.036f))) : Fur(n);
            Part bent = Tube("Rolled", new[] { V(-0.004f, -0.012f, 0f), V(0.012f, 0.024f, 0f), V(0.04f, 0.026f, 0.002f), V(0.056f, 0.002f, 0.004f), V(0.05f, -0.024f, 0.006f) }, along => Mathf.Lerp(0.017f, 0.0255f, along), (along, n) => Fur(n), line, 20, 24);
            Part ball = new Part { name = "Ball", columns = 38, rows = 26, size = 96, line = line, paint = (p, n) => Fluff(n), shape = p => Puff(p, V(0f, 0f, 0f), V(0.037f, 0.03f, 0.031f), 0.3f) };
            return new[] { headPart, bodyPart, tailPart, arm, leg, puff, ear, bent, ball };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            Add(parts[5], chest);
            tall = Joint("Ear", skull, V(-0.026f, 0.046f, -0.008f));
            Add(parts[6], tall);
            Add(parts[8], Joint("Ball", tall, V(0f, 0.124f, 0f)));
            rolled = Joint("Ear", skull, V(0.034f, 0.042f, -0.008f));
            Add(parts[7], rolled);
            Transform ball = Joint("Ball", rolled, V(0.052f, 0.008f, 0.026f));
            ball.localScale = Vector3.one * 0.86f;
            Add(parts[8], ball);
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            tall.localRotation = Quaternion.Euler(-6f - run * 24f - sleep * 14f, 0f, 6f + Mathf.Sin(age * (happy ? 9f : 1.6f)) * (happy ? 9f : 3f) + sleep * 42f);
            rolled.localRotation = Quaternion.Euler(run * -8f, 0f, Mathf.Sin(age * (happy ? 9f : 1.6f) + 1f) * (happy ? 8f : 2f) - sleep * 12f + (happy ? 10f : 0f));
        }

        protected override void Fall()
        {
            base.Fall();
            Blow(tall, Quaternion.Euler(-30f, 0f, 42f), Quaternion.Euler(-4f, 0f, 2f + Flutter(0f) * 9f));
            Blow(rolled, Quaternion.Euler(-10f, 0f, -22f), Quaternion.Euler(0f, 0f, 38f + Flutter(1f) * 12f));
        }
    }
}
