/*
 * ii's Stupid Menu  Modules/Classes/Pets/Jake.cs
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
    public sealed class Jake : TwoLegPet
    {
        protected override Vector3 MouthAt => new Vector3(0f, 0.165f, 0.092f);
        private readonly MeshRenderer[] balls = new MeshRenderer[2];

        public Jake(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        public override Vector3 Ribs => V(0f, 0.13f, 0f);
        public override Vector3 ScruffPoint => V(0f, 0.19f, -0.04f);
        protected override Vector3 Hips => V(0f, 0.07f, 0f);
        protected override Vector3 Neck => V(0f, 0.14f, 0f);
        protected override Vector3 HeadAt => Vector3.zero;
        protected override Vector3 TailAt => V(0f, 0.09f, -0.052f);
        protected override Vector3 ArmAt => V(0.056f, 0.142f, 0.012f);
        protected override Vector3 LegAt => V(0.03f, 0.076f, 0.002f);
        protected override float SitDrop => 0.05f;
        protected override float ArmOut => 26f;

        protected override Part[] Sculpt()
        {
            Color yellow = C(254, 194, 40), shade = C(226, 150, 22), line = C(62, 40, 14), ink = C(24, 20, 20);
            Color Fur(Vector3 n) => Over(yellow, shade, Mathf.Clamp01(-n.y * 1.2f - 0.3f));

            Part main = new Part { name = "Head", columns = 72, rows = 56, size = 512, line = line, paint = (p, n) => Fur(n) };
            main.shape = p => Join(Limb(p, V(0f, -0.018f, 0f), V(0f, 0.052f, 0f), 0.065f, 0.0555f), Oval(p, V(0f, -0.03f, 0f), V(0.066f, 0.058f, 0.06f)), 0.03f);

            Part ball = new Part { name = "Eye", columns = 30, rows = 22, size = 192, line = line, faceFront = -1f, faceTop = 1f, shape = p => Oval(p, V(0f, 0f, 0f), V(0.0235f, 0.0235f, 0.0125f)), paint = (p, n) => ink };
            ball.face = (p, look, color) =>
            {
                if (look == 1)
                    return Over(Fur(p.normalized), ink, Fill(p.z < 0f ? 1f : Arc(p.x, p.y, 0f, 0.011f, 0.0165f, 215f, 325f, 0.0019f)));
                if (p.z < -0.002f)
                    return color;
                color = Over(color, Color.white, Fill(Ring(p.x, p.y, 0.0026f, -0.0026f, 0.0192f, 0.0192f)));
                return look == 2 ? Over(color, ink, Fill(Ring(p.x, p.y, 0.001f, -0.002f, 0.0052f, 0.0066f))) : color;
            };
            Part core = new Part { name = "Core", center = V(0f, 0.14f, 0f), columns = 8, rows = 6, size = 16, line = line, paint = (p, n) => yellow, shape = p => Oval(p, V(0f, 0.14f, 0f), V(0.02f, 0.02f, 0.02f)) };

            Part jowls = new Part { name = "Jowls", center = V(0f, 0.004f, 0f), columns = 52, rows = 34, size = 192, line = line };
            jowls.shape = p =>
            {
                Vector3 m = Mirror(p);
                float d = Oval(p, V(0f, 0.008f, 0f), V(0.0195f, 0.0145f, 0.0145f));
                return Join(d, Limb(m, V(0.011f, 0.006f, 0f), V(0.0215f, -0.0205f, -0.004f), 0.0125f, 0.0105f), 0.006f);
            };
            jowls.paint = (p, n) => p.z > 0f ? Over(Fur(n), line, Fill(Stroke(Mathf.Abs(p.x), p.y, 0f, 0.003f, 0f, -0.007f, 0.0008f, 0.0008f))) : Fur(n);
            Part nose = new Part { name = "Nose", columns = 28, rows = 20, size = 64, line = ink, shape = p => Oval(p, V(0f, 0f, 0f), V(0.0115f, 0.0078f, 0.0078f)), paint = (p, n) => Over(ink, Color.white, Fill(Ring(p.x, p.y, -0.0035f, 0.0036f, 0.0026f, 0.0014f)) * 0.8f) };
            Part ear = new Part { name = "Ear", center = V(0f, -0.01f, 0f), columns = 24, rows = 20, size = 48, line = line, paint = (p, n) => Fur(n), shape = p => Oval(p, V(0f, -0.01f, 0f), V(0.0085f, 0.0165f, 0.0065f)) };

            Part arm = new Part { name = "Arm", center = V(-0.002f, -0.05f, 0.004f), columns = 28, rows = 40, size = 64, line = line, paint = (p, n) => Fur(n) };
            arm.shape = p => Join(Limb(p, Vector3.zero, V(-0.002f, -0.076f, 0.008f), 0.0082f, 0.0068f), Join(Oval(p, V(-0.002f, -0.086f, 0.009f), V(0.0088f, 0.0098f, 0.0088f)), Limb(Mirror(p + V(0.002f, 0f, 0f)), V(0.003f, -0.088f, 0.01f), V(0.0068f, -0.1f, 0.012f), 0.0036f, 0.0028f), 0.003f), 0.005f);
            Part leg = new Part { name = "Leg", center = V(0f, -0.036f, 0.002f), columns = 28, rows = 36, size = 64, line = line, paint = (p, n) => Fur(n) };
            leg.shape = p => Join(Limb(p, V(0f, 0.004f, 0f), V(0f, -0.066f, 0f), 0.0095f, 0.0078f), Oval(p, V(-0.002f, -0.0695f, 0.009f), V(0.0105f, 0.0068f, 0.0185f)), 0.006f);
            Part tailPart = Tube("Tail", new[] { V(0f, 0f, 0.012f), V(0f, -0.002f, -0.012f), V(0f, 0.01f, -0.026f), V(0f, 0.028f, -0.03f) }, along => Mathf.Lerp(0.0075f, 0.001f, along), (along, n) => Fur(n), line, 12, 14);
            return new[] { main, core, tailPart, arm, leg, jowls, nose, ear, ball };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            Add(parts[5], Joint("Jowls", skull, V(0f, 0.026f, 0.062f)));
            Add(parts[6], Joint("Nose", skull, V(0f, 0.04f, 0.072f)));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Transform eye = Joint("Eye", skull, V(side * 0.0285f, 0.052f, 0.0465f));
                eye.localRotation = Quaternion.Euler(-4f, side * 24f, 0f);
                balls[i] = Add(parts[8], eye);
            }
            faceRenderer = balls[0];
            faces = parts[8].materials;
            Pair(parts[7], skull, V(0.0585f, 0.058f, -0.004f), V(0f, 0f, 14f));
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            if (balls[1].sharedMaterial != balls[0].sharedMaterial)
                balls[1].sharedMaterial = balls[0].sharedMaterial;
            float reach = happy ? 0.5f + Mathf.Sin(age * 6f) * 0.5f : 0f, tall = 1f + reach * 0.45f + breath * 0.012f - sleep * 0.12f, stilts = 1f + reach * 0.5f * (1f - held);
            body.localPosition += V(0f, (stilts - 1f) * 0.07f, 0f);
            body.localRotation *= Quaternion.Slerp(Quaternion.identity, head.localRotation, 0.5f);
            head.localRotation = Quaternion.identity;
            head.localPosition = Neck + V(0f, (tall - 1f) * 0.08f, 0f);
            head.localScale = V(1f / Mathf.Sqrt(tall), tall, 1f / Mathf.Sqrt(tall));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, wave = Mathf.Sin(age * 6f + i * 2f) * 0.25f;
                legs[i].localPosition += V(0f, (stilts - 1f) * 0.07f, 0f);
                legs[i].localScale = V(-side, stilts + Mathf.Max(0f, side * swing) * 0.25f, 1f);
                arms[i].localScale = V(-side, 1f + (happy ? 0.45f + wave : 0f) + held * 0.2f, 1f);
            }
        }

        // He makes himself wide and flat like a parachute
        protected override void Fall()
        {
            float open = air * drop, sway = Mathf.Sin(age * 2.7f);
            Tumble(Quaternion.Euler(-6f, 0f, 0f), Quaternion.Euler(Mathf.Sin(age * 2.1f) * 5f, 0f, sway * 11f));
            head.localScale = Vector3.Lerp(Vector3.Lerp(head.localScale, V(0.88f, 1.28f, 0.88f), air), V(1.75f + Flutter(0f) * 0.03f, 0.72f, 1.6f), open);
            Blow(tail, Quaternion.Euler(-30f, 0f, 0f), Quaternion.Euler(20f, 0f, 0f));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Blow(arms[i], Quaternion.Euler(0f, 0f, side * 12f), Quaternion.Euler(0f, 0f, side * (112f + Flutter(i) * 7f)));
                arms[i].localPosition = V(side * ArmAt.x * (1f + open * 0.6f), ArmAt.y, ArmAt.z);
                arms[i].localScale = V(-side, Mathf.Lerp(arms[i].localScale.y, 1.4f, air), 1f);
                Dangle(i, Quaternion.Euler(10f, 0f, side * 2f), Quaternion.Euler(sway * 12f + Flutter(i + 1f) * 5f, 0f, side * 4f - sway * 8f));
                legs[i].localScale = V(-side, Mathf.Lerp(legs[i].localScale.y, 1.35f, air), 1f);
            }
            Land();
        }
    }
}
