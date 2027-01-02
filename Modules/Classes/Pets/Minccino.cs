/*
 * ii's Stupid Menu  Modules/Classes/Pets/Minccino.cs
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
    public sealed class Minccino : TwoLegPet
    {
        private Transform[] ears;

        public Minccino(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Hips => V(0f, 0.04f, 0f);
        protected override Vector3 Neck => V(0f, 0.108f, 0f);
        protected override Vector3 HeadAt => V(0f, 0.05f, 0.004f);
        protected override Vector3 TailAt => V(0f, 0.034f, -0.032f);
        protected override Vector3 ArmAt => V(0.03f, 0.098f, 0.006f);
        protected override Vector3 LegAt => V(0.021f, 0.018f, 0.004f);
        protected override float SitDrop => 0.008f;
        protected override float ArmOut => 52f;
        protected override float ArmsUp => 88f;

        protected override Part[] Sculpt()
        {
            Color grey = C(210, 205, 205), shade = C(168, 160, 166), white = C(250, 249, 247), pink = C(226, 128, 144), line = C(70, 60, 62), ink = C(52, 42, 42);
            Color Fur(Vector3 n) => Over(grey, shade, Mathf.Clamp01(-n.y * 1.3f - 0.2f));

            Part headPart = new Part { name = "Head", columns = 80, rows = 52, size = 384, line = line, faceFront = 0f, faceTop = 1f, paint = (p, n) => Fur(n) };
            headPart.shape = p => Join(Oval(p, V(0f, 0.002f, 0f), V(0.066f, 0.056f, 0.058f)), Oval(Mirror(p), V(0.03f, -0.018f, 0.006f), V(0.042f, 0.036f, 0.048f)), 0.03f);
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                color = Eyes(color, p, look, 0.0335f, -0.002f, 0.0135f, 0.0195f, C(116, 88, 80), ink);
                color = Over(color, ink, Fill(Ring(x, y, 0f, -0.0165f, 0.0034f, 0.0022f)));
                return look < 2 ? Over(color, line, Fill(Arc(x, y, 0f, -0.011f, 0.0165f, 235f, 305f, 0.001f))) : Grin(color, x, y, -0.0235f, 0.0135f, 0.0165f, C(150, 60, 66), C(238, 130, 138), line);
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.062f, 0f), columns = 48, rows = 36, size = 96, line = line, paint = (p, n) => Fur(n) };
            bodyPart.shape = p => Join(Oval(p, V(0f, 0.046f, 0f), V(0.041f, 0.038f, 0.037f)), Oval(p, V(0f, 0.086f, 0f), V(0.026f, 0.034f, 0.026f)), 0.04f);

            Part tailPart = Tube("Tail", new[] { V(0f, 0f, 0.012f), V(0f, -0.004f, -0.04f), V(0f, 0.024f, -0.094f), V(0f, 0.08f, -0.13f), V(0f, 0.144f, -0.13f), V(0f, 0.19f, -0.112f) },
                along => along < 0.45f ? Mathf.Lerp(0.009f, 0.029f, along / 0.45f) : Mathf.Lerp(0.029f, 0.009f, (along - 0.45f) / 0.55f), (along, n) => along > 0.74f + Mathf.PingPong(n.x * 1.4f, 0.04f) ? white : Fur(n), line, 20, 40);

            Part arm = new Part { name = "Arm", center = V(0f, -0.018f, 0f), columns = 24, rows = 20, size = 48, line = line, paint = (p, n) => Fur(n) };
            arm.shape = p => Limb(p, Vector3.zero, V(0f, -0.04f, 0.005f), 0.0105f, 0.0135f);
            Part leg = new Part { name = "Leg", center = V(0f, -0.006f, 0.008f), columns = 28, rows = 20, size = 48, line = line };
            leg.shape = p => Join(Join(Oval(p, V(0f, 0.004f, 0f), V(0.0145f, 0.016f, 0.0155f)), Oval(p, V(0f, -0.0095f, 0.012f), V(0.0145f, 0.0085f, 0.0205f)), 0.008f), Oval(Mirror(p), V(0.0065f, -0.01f, 0.028f), V(0.006f, 0.0065f, 0.007f)), 0.003f);
            leg.paint = (p, n) => p.z > 0.02f ? white : Fur(n);

            Part ear = new Part { name = "Ear", center = V(0f, 0.068f, 0f), columns = 40, rows = 44, size = 256, line = line };
            ear.shape = p => Join(Leaf(p, 0.082f, 0.15f, 0.022f), Oval(p, V(0f, 0.082f, 0f), V(0.043f, 0.056f, 0.0095f)), 0.012f);
            ear.paint = (p, n) =>
            {
                Color color = p.y > 0.106f + Mathf.PingPong(p.x + 0.05f, 0.014f) * 0.45f ? white : Fur(n);
                return p.z > 0f ? Over(color, Over(pink, C(182, 90, 110), Mathf.Clamp01(0.7f - p.y * 14f)), Fill(Ring(p.x, p.y, 0f, 0.066f, 0.0225f, 0.036f))) : color;
            };
            Part lock3 = Tube("Lock", new[] { V(0f, -0.006f, 0f), V(-0.006f, 0.02f, 0.006f), V(-0.004f, 0.042f, 0.008f), V(0.008f, 0.06f, 0.006f) }, along => 0.0015f + Mathf.Sin(Mathf.Clamp01(along * 0.9f + 0.1f) * Mathf.PI) * 0.0095f, (along, n) => Fur(n), line, 14, 20);
            Part fluff = Tube("Fluff", new[] { Vector3.zero, V(0.005f, 0.012f, 0f), V(0.004f, 0.026f, 0f) }, along => 0.001f + Mathf.Sin(Mathf.Clamp01(along) * Mathf.PI) * 0.0065f, (along, n) => Fur(n), line, 10, 10);
            return new[] { headPart, bodyPart, tailPart, arm, leg, ear, lock3, fluff };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            ears = Pair(parts[5], skull, V(0.046f, 0.012f, -0.006f), V(-4f, 0f, -36f));
            foreach (Transform ear in ears)
                for (int i = 0; i < 2; i++)
                {
                    Transform side = Joint("Fluff", ear, V(-0.016f + i * 0.005f, 0.018f + i * 0.016f, 0.01f));
                    side.localScale = Vector3.one * 1.25f;
                    side.localRotation = Quaternion.Euler(0f, 0f, 34f - i * 26f);
                    Add(parts[7], side);
                }
            Add(parts[6], Joint("Lock", skull, V(0f, 0.052f, 0.008f)));
            for (int i = 0; i < 4; i++)
            {
                Transform fluff = Joint("Fluff", chest, V((i - 1.5f) * 0.005f, 0.098f, 0.026f));
                fluff.localRotation = Quaternion.Euler(-24f, 0f, 125f + i * 38f);
                fluff.localScale = Vector3.one * 1.3f;
                Add(parts[7], fluff);
            }
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            tail.localRotation *= Quaternion.Euler(sleep * -18f, 0f, Mathf.Sin(age * 1.4f) * 5f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, flick = Mathf.Max(0f, Mathf.Sin(age * 0.9f + i * 2f) - 0.96f) * 260f;
                ears[i].localRotation = Quaternion.Euler(-4f - run * 20f - sleep * 14f, 0f, side * (-36f - sleep * 38f + (happy ? 12f : 0f) + flick));
            }
        }

        protected override void Fall()
        {
            base.Fall();
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Blow(ears[i], Quaternion.Euler(-18f, 0f, side * -74f), Quaternion.Euler(-4f, 0f, side * (-14f + Flutter(i) * 9f)));
            }
        }
    }
}
