/*
 * ii's Stupid Menu  Modules/Classes/Pets/Cubchoo.cs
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
    public sealed class Cubchoo : TwoLegPet
    {
        private Transform snot;

        public Cubchoo(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Hips => V(0f, 0.05f, 0f);
        protected override Vector3 Neck => V(0f, 0.13f, 0f);
        protected override Vector3 HeadAt => V(0f, 0.052f, 0.006f);
        protected override Vector3 TailAt => V(0f, 0.052f, -0.05f);
        protected override Vector3 ArmAt => V(0.036f, 0.114f, 0.014f);
        protected override Vector3 LegAt => V(0.028f, 0.036f, 0.002f);
        protected override float SitDrop => 0.02f;
        protected override float ArmOut => 22f;

        protected override Part[] Sculpt()
        {
            Color blue = C(182, 226, 242), shade = C(136, 190, 216), muzzle = C(172, 202, 236), white = C(250, 251, 253), dim = C(204, 210, 220), nose = C(86, 86, 92), line = C(42, 46, 54), ink = C(44, 44, 50);
            Color Fur(Vector3 n) => Over(blue, shade, Mathf.Clamp01(-n.y * 1.3f - 0.2f));
            Color Snow(Vector3 n) => Over(white, dim, Mathf.Clamp01(-n.y * 1.3f - 0.2f));

            Part headPart = new Part { name = "Head", columns = 88, rows = 60, size = 384, line = line, faceFront = 0f, faceTop = 1f };
            headPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.004f, 0f), V(0.065f, 0.057f, 0.058f));
                d = Join(d, Oval(p, V(0f, 0.034f, 0f), V(0.034f, 0.036f, 0.036f)), 0.03f);
                return Join(d, Limb(p, V(0f, -0.008f, 0.03f), V(0f, -0.006f, 0.064f), 0.036f, 0.022f), 0.015f);
            };
            headPart.paint = (p, n) =>
            {
                float patch = Join(Ring(p.x, p.y, 0f, -0.012f, 0.035f, 0.031f), Ring(p.x, p.y, 0f, 0.022f, 0.012f, 0.012f), 0.02f);
                return p.z > 0.02f ? Over(Fur(n), Over(muzzle, C(132, 166, 210), Mathf.Clamp01(-n.y * 1.2f - 0.1f)), Fill(patch)) : Fur(n);
            };
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y, patch = Join(Ring(x, y, 0f, -0.012f, 0.035f, 0.031f), Ring(x, y, 0f, 0.022f, 0.012f, 0.012f), 0.02f);
                if (p.z > 0.02f)
                    color = Over(color, line, Fill(Mathf.Abs(patch) - 0.0006f));
                color = Eyes(color, p, look, 0.0435f, 0.009f, 0.0082f, 0.0145f, nose, ink);
                if (look == 0)
                    color = Over(color, Color.white, Fill(Ring(p.x, y, p.x < 0f ? -0.043f : 0.043f, -0.0005f, 0.0024f, 0.0028f)));
                return look < 2 ? Over(color, line, Fill(Mathf.Max(Arc(x, y, 0f, -0.018f, 0.011f, 220f, 320f, 0.0009f), -1f))) : Grin(color, x, y, -0.0205f, 0.0165f, 0.0145f, C(150, 56, 50), C(242, 140, 148), line);
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.08f, 0f), columns = 56, rows = 40, size = 192, line = line };
            bodyPart.shape = p => Join(Oval(p, V(0f, 0.064f, 0f), V(0.052f, 0.048f, 0.046f)), Oval(p, V(0f, 0.105f, 0f), V(0.041f, 0.044f, 0.037f)), 0.04f);
            bodyPart.paint = (p, n) => p.y > 0.121f - Mathf.Abs(Mathf.Sin(Mathf.Atan2(p.x, p.z) * 4f)) * 0.007f ? Fur(n) : Snow(n);

            Part tailPart = new Part { name = "Tail", center = V(0f, 0f, -0.008f), columns = 24, rows = 18, size = 48, line = line, shape = p => Oval(p, V(0f, 0f, -0.008f), V(0.0185f, 0.0185f, 0.0185f)), paint = (p, n) => Snow(n) };
            Part arm = new Part { name = "Arm", center = V(0f, -0.024f, 0f), columns = 28, rows = 24, size = 64, line = line };
            arm.shape = p => Join(Limb(p, Vector3.zero, V(0f, -0.034f, 0.006f), 0.0145f, 0.016f), Oval(p, V(0f, -0.042f, 0.008f), V(0.0185f, 0.0205f, 0.0185f)), 0.01f);
            arm.paint = (p, n) => p.y < -0.044f && p.z > 0.008f ? Over(Snow(n), line, Fill(Mathf.Min(Stroke(p.x, p.y, -0.0055f, -0.052f, -0.005f, -0.064f, 0.0006f, 0.0008f), Stroke(p.x, p.y, 0.0055f, -0.052f, 0.005f, -0.064f, 0.0006f, 0.0008f)))) : Snow(n);
            Part leg = new Part { name = "Leg", center = V(0f, -0.012f, 0.004f), columns = 32, rows = 24, size = 96, line = line };
            leg.shape = p => Join(Limb(p, V(0f, 0.004f, 0f), V(0f, -0.016f, 0f), 0.0235f, 0.021f), Oval(p, V(0f, -0.0245f, 0.008f), V(0.021f, 0.0115f, 0.0255f)), 0.012f);
            leg.paint = (p, n) => n.y < -0.7f ? Over(Snow(n), nose, Fill(Ring(p.x, p.z, 0f, 0.008f, 0.0095f, 0.012f))) : Snow(n);

            Part ear = new Part { name = "Ear", columns = 32, rows = 28, size = 64, line = line, shape = p => Oval(p, V(0f, 0f, 0f), V(0.0335f, 0.0335f, 0.017f)), paint = (p, n) => Fur(n) };
            Part nosePart = new Part { name = "Nose", columns = 24, rows = 16, size = 48, line = line, shape = p => Oval(p, V(0f, 0f, 0f), V(0.0165f, 0.0105f, 0.0105f)), paint = (p, n) => Over(nose, C(140, 140, 148), Mathf.Clamp01(n.y - 0.75f) * 3f) };
            Part snot = Tube("Snot", new[] { V(0f, 0.004f, 0f), V(0f, -0.024f, 0.002f), V(0f, -0.062f, 0.002f) }, along => Mathf.Lerp(0.0036f, 0.0125f, along * along), (along, n) => Color.Lerp(C(150, 208, 236), white, Mathf.Clamp01((along - 0.7f) * 4f)), line, 18, 24);
            return new[] { headPart, bodyPart, tailPart, arm, leg, ear, nosePart, snot };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            Pair(parts[5], skull, V(0.064f, 0.032f, -0.008f), V(0f, 14f, -20f));
            Add(parts[6], Joint("Nose", skull, V(0f, 0.004f, 0.082f)));
            snot = Joint("Snot", skull, V(0.006f, -0.002f, 0.09f));
            Add(parts[7], snot);
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            float sniff = Mathf.Repeat(age, 6f) < 0.5f ? Mathf.Sin(Mathf.Repeat(age, 6f) * 2f * Mathf.PI) : 0f, stretch = 1f + breath * 0.08f - sniff * 0.65f;
            snot.localRotation = Quaternion.Inverse(head.localRotation) * Quaternion.Euler(run * 22f + swing * 14f - 6f, 0f, Mathf.Sin(age * 1.7f) * 5f);
            snot.localScale = V(1f, stretch, 1f);
        }

        protected override void Fall()
        {
            base.Fall();
            Blow(snot, Quaternion.identity, Quaternion.Euler(-128f + Flutter(0f) * 10f, 0f, Flutter(1f) * 12f));
            snot.localScale = V(1f, Mathf.Lerp(snot.localScale.y, 1.3f + Flutter(2f) * 0.15f, air), 1f);
        }
    }
}
