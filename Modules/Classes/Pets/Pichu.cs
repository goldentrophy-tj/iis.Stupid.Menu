/*
 * ii's Stupid Menu  Modules/Classes/Pets/Pichu.cs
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
    public sealed class Pichu : TwoLegPet
    {
        private Transform[] ears;

        public Pichu(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Hips => V(0f, 0.04f, 0f);
        protected override Vector3 Neck => V(0f, 0.112f, 0f);
        protected override Vector3 HeadAt => V(0f, 0.052f, 0.004f);
        protected override Vector3 TailAt => V(0f, 0.045f, -0.036f);
        protected override Vector3 ArmAt => V(0.032f, 0.098f, 0.008f);
        protected override Vector3 LegAt => V(0.028f, 0.02f, 0.004f);
        protected override float SitDrop => 0.008f;
        protected override float ArmOut => 36f;
        protected override float ArmsUp => 92f;

        protected override Part[] Sculpt()
        {
            Color yellow = C(250, 232, 92), shade = C(222, 190, 74), black = C(40, 38, 42), line = C(66, 54, 26), ink = C(26, 22, 24), pink = C(240, 124, 152);
            Color Fur(Vector3 n) => Over(yellow, shade, Mathf.Clamp01(-n.y * 1.3f - 0.25f));

            Part headPart = new Part { name = "Head", columns = 88, rows = 56, size = 384, line = line, faceFront = 0f, faceTop = 1f, paint = (p, n) => Fur(n) };
            headPart.shape = p => Join(Oval(p, V(0f, 0.004f, 0f), V(0.076f, 0.061f, 0.066f)), Oval(Mirror(p), V(0.034f, -0.02f, 0.006f), V(0.05f, 0.04f, 0.055f)), 0.03f);
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                color = Over(color, pink, Fill(Ring(x, y, 0.066f, -0.023f, 0.0155f, 0.017f)));
                color = Eyes(color, p, look, 0.0385f, 0.007f, 0.0148f, 0.0165f, C(70, 46, 36), ink);
                color = Over(color, ink, Fill(Ring(x, y, 0f, -0.0065f, 0.0032f, 0.002f)));
                return look < 2 ? Smile(color, x, y, -0.0165f, 0.0075f, line) : Grin(color, x, y, -0.0155f, 0.0145f, 0.024f, C(150, 48, 62), C(240, 122, 142), line);
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.068f, 0f), columns = 72, rows = 44, size = 256, line = line };
            bodyPart.shape = p => Join(Oval(p, V(0f, 0.05f, 0f), V(0.048f, 0.04f, 0.043f)), Oval(p, V(0f, 0.09f, 0f), V(0.034f, 0.036f, 0.032f)), 0.04f);
            bodyPart.paint = (p, n) => p.y > 0.093f - Mathf.PingPong(Mathf.Atan2(p.x, p.z) * 11f / Mathf.PI + 0.5f, 1f) * 0.018f + 0.006f ? black : Fur(n);

            Part tailPart = Slab("Tail", new[] { new Vector2(0f, -0.006f), new Vector2(0.026f, 0.004f), new Vector2(0.03f, -0.012f), new Vector2(0.088f, 0.014f), new Vector2(0.066f, 0.058f), new Vector2(0.018f, 0.026f), new Vector2(0.022f, 0.014f), new Vector2(0f, 0.006f) }, 0.008f, p => black, ink);

            Part arm = new Part { name = "Arm", center = V(0f, -0.018f, 0f), columns = 28, rows = 20, size = 48, line = line, paint = (p, n) => Fur(n) };
            arm.shape = p => Join(Limb(p, Vector3.zero, V(0f, -0.034f, 0.006f), 0.0125f, 0.0115f), Limb(Mirror(p), V(0.003f, -0.038f, 0.006f), V(0.0065f, -0.049f, 0.008f), 0.005f, 0.0025f), 0.006f);
            Part leg = new Part { name = "Leg", center = V(0f, -0.008f, 0.01f), columns = 32, rows = 20, size = 48, line = line, paint = (p, n) => Fur(n) };
            leg.shape = p => Join(Join(Oval(p, V(0f, -0.001f, 0f), V(0.017f, 0.016f, 0.018f)), Oval(p, V(0f, -0.011f, 0.016f), V(0.0155f, 0.0085f, 0.026f)), 0.01f), Oval(Mirror(p), V(0.008f, -0.012f, 0.036f), V(0.0065f, 0.007f, 0.01f)), 0.004f);

            Part ear = new Part { name = "Ear", center = V(0f, 0.056f, 0f), columns = 40, rows = 40, size = 192, line = ink };
            ear.shape = p => Leaf(p, 0.074f, 0.126f, 0.024f);
            ear.paint = (p, n) => p.y < 0.078f + Mathf.PingPong(p.x + 0.02f, 0.011f) * 1.7f && Leaf(p.x, p.y + 0.024f, 0.05f, 0.15f) < 0f ? Fur(n) : black;
            return new[] { headPart, bodyPart, tailPart, arm, leg, ear };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            tail.GetChild(0).localRotation = tail.GetChild(1).localRotation = Quaternion.Euler(0f, 90f, 0f);
            ears = Pair(parts[5], skull, V(0.045f, 0.034f, -0.004f), V(-8f, 0f, -44f));
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, flick = Mathf.Max(0f, Mathf.Sin(age * 0.9f + i * 2f) - 0.96f) * 300f;
                ears[i].localRotation = Quaternion.Euler(-8f - run * 22f - sleep * 20f, 0f, side * (-44f - sleep * 34f + (happy ? 14f : 0f) + flick));
            }
        }

        protected override void Fall()
        {
            base.Fall();
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Blow(ears[i], Quaternion.Euler(-24f, 0f, side * -78f), Quaternion.Euler(-6f, 0f, side * (-14f + Flutter(i) * 9f)));
            }
        }
    }
}
