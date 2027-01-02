/*
 * ii's Stupid Menu  Modules/Classes/Pets/Chopper.cs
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
    /// <summary>Tony Tony Chopper from One Piece, the way he looks after the time skip.</summary>
    public sealed class Chopper : TwoLegPet
    {
        private readonly Transform[] flaps = new Transform[2], ears = new Transform[2];

        public Chopper(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Hips => V(0f, 0.052f, 0f);
        protected override Vector3 Neck => V(0f, 0.122f, 0f);
        protected override Vector3 HeadAt => V(0f, 0.04f, 0.004f);
        protected override Vector3 TailAt => V(0f, 0.058f, -0.03f);
        protected override Vector3 ArmAt => V(0.03f, 0.11f, 0f);
        protected override Vector3 LegAt => V(0.0195f, 0.054f, 0f);
        protected override float SitDrop => 0.032f;
        protected override float ArmOut => 32f;

        private static readonly Color tan = C(228, 178, 116), fur = C(186, 118, 72), blue = C(66, 180, 218), navy = C(38, 128, 170), pink = C(236, 128, 134), white = C(248, 248, 244), horn = C(146, 100, 66), hoof = C(74, 70, 66), ink = C(44, 28, 26);

        private static Color Skin(Vector3 normal) => Over(tan, fur, Mathf.Clamp01((-normal.y - 0.35f) * 4f));

        protected override Part[] Sculpt()
        {
            Part skullPart = new Part { name = "Head", columns = 76, rows = 50, size = 512, line = ink, faceFront = 0.01f, faceTop = 0.02f };
            skullPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.002f, 0f), V(0.055f, 0.045f, 0.047f));
                d = Join(d, Oval(p, V(0f, -0.02f, 0.02f), V(0.035f, 0.02f, 0.034f)), 0.02f);
                return Join(d, Oval(p, V(0f, -0.0105f, 0.055f), V(0.0075f, 0.0055f, 0.006f)), 0.002f);
            };
            skullPart.paint = (p, n) =>
            {
                Color color = Over(Skin(n), fur, Fill(0.012f - p.y));
                return p.z < 0.045f ? color : Over(color, C(52, 92, 190), Fill(Ring(p.x, p.y, 0f, -0.0098f, 0.0078f, 0.0062f)));
            };
            skullPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                if (look == 0)
                {
                    float eye = Ring(x, y, 0.0265f, 0.0015f, 0.0112f, 0.0122f);
                    color = Over(color, Color.white, Fill(eye));
                    color = Over(color, C(28, 18, 20), Fill(Ring(x, y, 0.0258f, 0.001f, 0.0074f, 0.0086f)));
                    color = Over(color, Color.white, Fill(Ring(p.x, y, p.x < 0f ? -0.0232f : 0.0282f, 0.0048f, 0.0022f, 0.0024f)));
                    color = Over(color, ink, Fill(Mathf.Abs(eye) - 0.0009f));
                }
                else
                    color = Over(color, ink, Fill(look == 1 ? Arc(x, y, 0.0265f, 0.006f, 0.0105f, 205f, 335f, 0.0014f) : Arc(x, y, 0.0265f, -0.0065f, 0.0125f, 25f, 155f, 0.0017f)));
                color = Over(color, ink, Fill(Stroke(p.x, y, 0f, -0.0155f, 0f, -0.0205f, 0.0007f, 0.0007f)));
                if (look == 2)
                {
                    float mouth = Mathf.Max(Ring(x, y, 0f, -0.0205f, 0.0175f, 0.0155f), y + 0.021f - x * 0.18f);
                    color = Over(color, C(150, 44, 52), Fill(mouth));
                    color = Over(color, C(240, 134, 142), Fill(Mathf.Max(mouth, Ring(x, y, 0f, -0.0345f, 0.0105f, 0.0085f))));
                    return Over(color, ink, Fill(Mathf.Abs(mouth) - 0.0009f));
                }
                return Over(color, ink, Fill(Arc(x, y, 0.0062f, -0.0195f, 0.0062f, 185f, 330f, 0.0009f)));
            };

            Vector3 dome = V(0f, 0.035f, -0.006f), ahead = V(0f, 0.42f, 0.9f).normalized, over = Vector3.Cross(ahead, Vector3.right);
            Part hat = new Part { name = "Hat", center = dome, columns = 60, rows = 44, size = 384, line = C(20, 44, 58) };
            hat.shape = p =>
            {
                float d = Join(Oval(p, dome, V(0.079f, 0.073f, 0.074f)), Oval(p, V(0f, -0.004f, -0.016f), V(0.066f, 0.042f, 0.055f)), 0.012f);
                d = Mathf.Max(d, -0.032f - p.y);
                return Mathf.Max(d, -Mathf.Max(p.y - 0.024f, 0.006f - p.z));
            };
            hat.paint = (p, n) =>
            {
                Vector3 way = (p - dome).normalized;
                float x = way.x, y = Vector3.Dot(way, over), far = Mathf.Acos(Mathf.Clamp(Vector3.Dot(way, ahead), -1f, 1f)), scale = far / Mathf.Max(0.0001f, Mathf.Sqrt(x * x + y * y));
                x *= scale;
                y *= scale;
                float spin = Mathf.Repeat(Mathf.Atan2(y, x) / (Mathf.PI / 6f), 1f) - 0.5f, tilt = 0.7071f;
                Color color = Over(blue, navy, Mathf.Clamp01((-n.y - 0.05f) * 4f));
                color = Over(color, white, Fill((new Vector2(spin * 0.44f, (far - 0.85f) * 0.8f).magnitude - 0.074f) * 0.066f));
                color = Over(color, C(226, 240, 240), Fill((far - 0.66f) * 0.066f));
                color = Over(color, ink, Fill((Mathf.Abs(far - 0.66f) - 0.012f) * 0.066f));
                color = Over(color, pink, Fill((far - 0.54f) * 0.066f));
                float a = Mathf.Abs((x + y) * tilt), b = Mathf.Abs((x - y) * tilt);
                return Over(color, white, Fill(Mathf.Max(Mathf.Min(a, b) - 0.105f, Mathf.Max(a, b) - 0.4f) * 0.066f));
            };

            Part brim = new Part { name = "Brim", columns = 32, rows = 16, size = 96, line = C(96, 36, 42) };
            brim.shape = p => Oval(V(p.x, p.y + Mathf.Min(p.x * p.x, 0.0036f) * 4.5f + Mathf.Clamp(p.z, -0.05f, 0.05f) * 0.2f, p.z), Vector3.zero, V(0.063f, 0.0095f, 0.034f)) * 0.7f;
            brim.paint = (p, n) => Over(pink, C(202, 92, 102), Mathf.Clamp01((-n.y - 0.1f) * 4f));

            Part flap = new Part { name = "Flap", center = V(0f, -0.028f, 0f), columns = 18, rows = 14, size = 48, line = C(20, 44, 58), paint = (p, n) => blue };
            flap.shape = p => Limb(V(p.x * 2f, p.y, p.z), Vector3.zero, V(0f, -0.068f, 0.006f), 0.019f, 0.0075f) * 0.5f;

            Part antler = new Part { name = "Antler", center = V(0.026f, 0.016f, 0f), columns = 40, rows = 26, size = 192, line = ink };
            antler.shape = p =>
            {
                float d = Limb(p, V(-0.008f, 0f, 0f), V(0.018f, 0f, 0f), 0.0095f, 0.011f);
                d = Join(d, Oval(p, V(0.027f, 0.012f, 0f), V(0.0135f, 0.018f, 0.031f)), 0.008f);
                foreach (float z in new[] { -0.029f, -0.0105f, 0.0105f, 0.029f })
                    d = Join(d, Limb(p, V(0.029f, 0.014f, z * 0.8f), V(0.026f, 0.072f - Mathf.Abs(z) * 0.35f, z * 1.25f), 0.0098f, 0.0086f), 0.003f);
                return d;
            };
            antler.paint = (p, n) =>
            {
                Color color = Over(horn, C(108, 70, 46), Mathf.Clamp01((-n.y - 0.2f) * 4f));
                if (p.y < 0.012f)
                    return color;
                float lines = 1f;
                foreach (float z in new[] { -0.0195f, 0f, 0.0195f })
                    lines = Mathf.Min(lines, Mathf.Abs(p.z - z * (0.85f + p.y * 5f)) - 0.0008f);
                return Over(color, C(92, 58, 40), Fill(lines));
            };

            Part brace = new Part { name = "Brace", center = V(0.004f, 0f, 0f), columns = 16, rows = 12, size = 48, line = ink };
            brace.shape = p => Mathf.Max(new Vector2(p.y, p.z).magnitude - 0.0142f, Mathf.Abs(p.x - 0.004f) - 0.006f);
            brace.paint = (p, n) => Over(C(212, 206, 178), C(120, 112, 96), Fill(Mathf.Abs(Mathf.Repeat(Mathf.Atan2(p.y, p.z) * 1.6f, 1f) - 0.5f) * 0.012f - 0.0014f));

            Part ear = new Part { name = "Ear", center = V(0.01f, -0.002f, 0f), columns = 16, rows = 12, size = 48, line = ink, paint = (p, n) => tan };
            ear.shape = p => Limb(V(p.x, p.y, p.z * 1.6f), Vector3.zero, V(0.017f, -0.005f, 0f), 0.007f, 0.0078f) * 0.62f;

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.085f, 0f), columns = 48, rows = 32, size = 256, line = ink };
            bodyPart.shape = p => Join(Oval(p, V(0f, 0.075f, 0f), V(0.042f, 0.034f, 0.034f)), Limb(p, V(0f, 0.09f, 0f), V(0f, 0.118f, 0f), 0.031f, 0.02f), 0.02f);
            bodyPart.paint = (p, n) =>
            {
                float turn = Mathf.Atan2(p.x, Mathf.Abs(p.z)) * Mathf.Rad2Deg, neck = 0.1235f - Mathf.Max(0f, p.z) * 0.35f - p.y;
                Color shirt = Mathf.Abs(Mathf.Repeat(turn / 34f + 0.5f, 1f) - 0.5f) < 0.24f ? C(240, 190, 52) : white;
                shirt = Over(shirt, C(196, 180, 150), Mathf.Clamp01((-n.y - 0.3f) * 3f) * 0.5f);
                Color color = Over(shirt, tan, Fill(neck));
                color = Over(color, C(236, 116, 48), Fill(p.y - 0.0655f));
                return Over(color, ink, Fill(Mathf.Abs(p.y - 0.0655f) - 0.0007f));
            };

            Part tailPart = new Part { name = "Tail", center = V(0f, 0.004f, -0.008f), columns = 16, rows = 12, size = 48, line = ink, paint = (p, n) => tan };
            tailPart.shape = p => Limb(p, Vector3.zero, V(0f, 0.012f, -0.018f), 0.01f, 0.0075f);
            tailPart.tufts.Add((V(0f, 0.014f, -0.02f), V(0f, 0.7f, -1f), 0.015f, 0.007f));

            Part arm = new Part { name = "Arm", center = V(0f, -0.026f, 0f), columns = 20, rows = 18, size = 64, line = ink };
            arm.shape = p => Join(Limb(p, Vector3.zero, V(0f, -0.044f, 0f), 0.0095f, 0.0085f), Oval(p, V(0f, -0.054f, 0f), V(0.0105f, 0.0115f, 0.0125f)), 0.006f);
            arm.paint = (p, n) => Over(Over(Skin(V(0f, 1f, 0f)), hoof, Fill(p.y + 0.05f)), ink, Fill(Mathf.Max(Mathf.Abs(p.z) - 0.0008f, p.y + 0.05f)));

            Part leg = new Part { name = "Leg", center = V(0f, -0.026f, 0.002f), columns = 24, rows = 20, size = 96, line = ink };
            leg.shape = p =>
            {
                float d = Join(Limb(p, Vector3.zero, V(0f, -0.018f, 0f), 0.0195f, 0.0185f), Limb(p, V(0f, -0.018f, 0f), V(0f, -0.04f, 0.002f), 0.011f, 0.0115f), 0.004f);
                return Mathf.Max(Join(d, Oval(p, V(0f, -0.046f, 0.007f), V(0.0155f, 0.0125f, 0.02f)), 0.006f), -0.054f - p.y);
            };
            leg.paint = (p, n) =>
            {
                Color color = Over(tan, C(236, 116, 48), Fill(-0.0295f - p.y));
                color = Over(color, hoof, Fill(p.y + 0.0425f + p.z * 0.15f));
                return p.z > 0.012f ? Over(color, ink, Fill(Mathf.Max(Mathf.Abs(p.x) - 0.0011f, p.y + 0.04f))) : color;
            };

            Part pack = new Part { name = "Backpack", center = Vector3.zero, columns = 30, rows = 22, size = 128, line = C(34, 24, 62) };
            pack.shape = p =>
            {
                Vector3 at = V(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z)) - V(0.022f, 0.02f, 0.008f);
                return Vector3.Max(at, Vector3.zero).magnitude + Mathf.Min(0f, Mathf.Max(at.x, Mathf.Max(at.y, at.z))) - 0.0135f;
            };
            pack.paint = (p, n) =>
            {
                Color color = Over(C(112, 96, 176), C(80, 66, 138), Mathf.Clamp01((-n.y - 0.3f) * 4f));
                color = Over(color, C(134, 118, 198), Fill(0.008f + p.x * p.x * 7f - p.y));
                color = Over(color, C(46, 34, 84), Fill(Mathf.Abs(p.y - 0.008f - p.x * p.x * 7f) - 0.0008f));
                return p.z > 0f ? color : Over(color, C(222, 190, 92), Fill(Ring(p.x, p.y, 0f, 0.004f, 0.0045f, 0.0055f)));
            };

            return new[] { skullPart, bodyPart, tailPart, arm, leg, hat, brim, flap, antler, brace, ear, pack };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            Add(parts[5], skull);
            Add(parts[6], Joint("Brim", skull, V(0f, 0.03f, 0.056f)));
            Add(parts[11], Joint("Backpack", chest, V(0f, 0.094f, -0.044f)));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                flaps[i] = Joint("Flap", skull, V(side * 0.063f, -0.008f, 0.004f));
                ears[i] = Joint("Ear", skull, V(side * 0.064f, 0.008f, 0.004f));
                Transform antler = Joint("Antler", skull, V(side * 0.077f, 0.034f, 0.002f));
                antler.localRotation = Quaternion.Euler(0f, side * 38f, side * -6f);
                ears[i].localScale = antler.localScale = V(side, 1f, 1f);
                Add(parts[7], flaps[i]);
                Add(parts[8], antler);
                Add(parts[10], ears[i]);
                if (i == 0)
                    Add(parts[9], antler);
            }
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            if (happy && held < 0.5f)
                body.localRotation *= Quaternion.Euler(0f, 0f, Mathf.Sin(age * 9f) * 9f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                flaps[i].localRotation = Quaternion.Euler(run * 28f + Mathf.Sin(age * 1.7f + i) * 3f, 0f, side * (4f + run * (12f + Mathf.Sin(stride * 2f) * 10f) + (happy ? 14f + Mathf.Sin(age * 18f) * 10f : 0f)));
                ears[i].localRotation = Quaternion.Euler(0f, 0f, side * (happy ? Mathf.Sin(age * 15f) * 16f : Mathf.Pow(Mathf.Max(0f, Mathf.Sin(age * 1.3f + i)), 24f) * 14f));
            }
        }

        protected override void Fall()
        {
            base.Fall();
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Blow(flaps[i], Quaternion.Euler(4f, 0f, side * 2f), Quaternion.Euler(20f, 0f, side * (96f + Flutter(i) * 16f)));
                Blow(ears[i], Quaternion.Euler(0f, 0f, side * -30f), Quaternion.Euler(0f, 0f, side * (34f + Flutter(i + 2f) * 12f)));
            }
        }
    }
}
