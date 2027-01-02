/*
 * ii's Stupid Menu  Modules/Classes/Pets/Vulpix.cs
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
    public sealed class Vulpix : FourLegPet
    {
        private readonly Transform[] tails = new Transform[6];
        private Transform[] ears;

        public Vulpix(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Hips => V(0f, 0.1f, -0.075f);
        protected override Vector3 Neck => V(0f, 0.172f, 0.052f);
        protected override Vector3 HeadAt => V(0f, 0.052f, 0.022f);
        protected override Vector3 TailAt => V(0f, 0.138f, -0.104f);
        protected override Vector3 FrontLegAt => V(0.029f, 0.094f, 0.042f);
        protected override Vector3 BackLegAt => V(0.034f, 0.094f, -0.072f);
        protected override float SitDrop => 0.036f;
        protected override float SleepDrop => 0.05f;

        protected override Part[] Sculpt()
        {
            Color red = C(214, 132, 102), shade = C(170, 94, 74), hair = C(238, 122, 84), hairShade = C(188, 78, 62), paw = C(126, 66, 58), cream = C(246, 236, 206), line = C(62, 34, 30), ink = C(34, 26, 26);
            Color Fur(Vector3 n) => Over(red, shade, Mathf.Clamp01(-n.y * 1.3f - 0.2f));
            Color Hair(Vector3 n) => Over(hair, hairShade, Mathf.Clamp01(-n.y * 1.2f - 0.1f));

            Part headPart = new Part { name = "Head", columns = 80, rows = 50, size = 384, line = line, faceFront = 0f, faceTop = 1f, paint = (p, n) => Fur(n) };
            headPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.008f, 0f), V(0.066f, 0.056f, 0.06f));
                d = Join(d, Oval(Mirror(p), V(0.028f, -0.018f, 0.012f), V(0.038f, 0.034f, 0.044f)), 0.03f);
                return Join(d, Limb(p, V(0f, -0.022f, 0.04f), V(0f, -0.024f, 0.066f), 0.022f, 0.0125f), 0.024f);
            };
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                color = look == 0 ? Eyes(color, p, 0, 0.038f, 0.002f, 0.0135f, 0.0165f, C(168, 142, 116), C(112, 88, 72)) : Eyes(color, p, look, 0.038f, 0.002f, 0.0135f, 0.0165f, ink, ink);
                if (look == 0)
                    color = Over(color, ink, Fill(Arc(x, y, 0.038f, 0f, 0.0165f, 40f, 140f, 0.0014f)));
                color = Over(color, ink, Fill(Ring(x, y, 0f, -0.0185f, 0.0066f, 0.0042f)));
                return look < 2 ? Smile(color, x, y, -0.031f, 0.0075f, line) : Grin(color, x, y, -0.0295f, 0.011f, 0.014f, C(140, 48, 48), C(232, 120, 120), line);
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.115f, -0.02f), columns = 48, rows = 32, size = 192, line = line };
            bodyPart.shape = p =>
            {
                float d = Oval(p, V(0f, 0.114f, -0.066f), V(0.047f, 0.047f, 0.05f));
                d = Join(d, Oval(p, V(0f, 0.118f, 0.02f), V(0.042f, 0.046f, 0.052f)), 0.05f);
                return Join(d, Limb(p, V(0f, 0.14f, 0.04f), V(0f, 0.18f, 0.056f), 0.034f, 0.028f), 0.03f);
            };
            bodyPart.paint = (p, n) => Over(Fur(n), cream, Fill(Mathf.Max(Mathf.Abs(p.x) - 0.026f, p.z > -0.075f && (p.y < 0.1f || p.z > 0.05f) ? p.y - 0.158f : 1f)));

            Part Leg(bool front)
            {
                Part leg = new Part { name = "Leg", center = V(0f, -0.045f, 0f), columns = 32, rows = 28, size = 96, line = line };
                leg.shape = p => Join(Join(Limb(p, Vector3.zero, V(0f, -0.07f, 0f), front ? 0.0205f : 0.026f, 0.0155f), Oval(p, V(0f, -0.082f, 0.006f), V(0.019f, 0.0125f, 0.023f)), 0.012f), Oval(Mirror(p), V(0.0075f, -0.084f, 0.022f), V(0.0075f, 0.01f, 0.008f)), 0.004f);
                leg.paint = (p, n) => p.y < -0.052f + Mathf.PingPong(Mathf.Atan2(p.x, p.z) * 1.6f, 1f) * 0.01f ? Over(paw, line, Mathf.Clamp01(-n.y) * 0.4f) : Fur(n);
                return leg;
            }

            Part curl = Tube("Curl", new[] { V(0f, -0.004f, 0.012f), V(0f, 0.048f, -0.024f), V(0.002f, 0.096f, -0.048f), V(0.026f, 0.13f, -0.064f), V(0.06f, 0.116f, -0.072f), V(0.06f, 0.084f, -0.074f), V(0.034f, 0.084f, -0.08f), V(0.038f, 0.103f, -0.084f) },
                along => along < 0.45f ? Mathf.Lerp(0.009f, 0.0255f, along / 0.45f) : Mathf.Lerp(0.0255f, 0.0085f, (along - 0.45f) / 0.55f), (along, n) => Hair(n), line, 12, 32);

            Part tuft = new Part { name = "Hair", columns = 48, rows = 32, size = 192, line = line };
            tuft.shape = p =>
            {
                float d = Oval(p, V(0f, 0.012f, 0.002f), V(0.0205f, 0.033f, 0.03f));
                d = Mathf.Min(d, Oval(Mirror(p), V(0.0275f, 0.004f, 0f), V(0.0185f, 0.027f, 0.026f)));
                return Mathf.Min(d, Limb(p, V(0f, 0.004f, 0.012f), V(0.002f, -0.022f, 0.043f), 0.024f, 0.004f));
            };
            tuft.paint = (p, n) => Hair(n);
            Part ear = new Part { name = "Ear", center = V(0f, 0.034f, 0f), columns = 32, rows = 32, size = 128, line = line };
            ear.shape = p => Leaf(p, 0.05f, 0.082f, 0.022f);
            ear.paint = (p, n) => p.z > 0f ? Over(Fur(n), paw, Fill(Leaf(p.x, p.y - 0.004f, 0.034f, 0.066f))) : Fur(n);
            return new[] { headPart, bodyPart, null, Leg(true), Leg(false), curl, tuft, ear };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            for (int i = 0; i < 6; i++)
            {
                tails[i] = Joint("Curl", tail, V((i - 2.5f) * 0.004f, 0f, 0f));
                Add(parts[5], tails[i]);
                tails[i].localScale = V(i < 3 ? -1f : 1f, 1f, 1f);
            }
            Joint("Hair", skull, V(0f, 0.06f, 0.006f));
            Add(parts[6], skull.Find("Hair"));
            ears = Pair(parts[7], skull, V(0.043f, 0.032f, -0.012f), V(-6f, 12f, -48f));
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            for (int i = 0; i < 6; i++)
            {
                float fan = i - 2.5f;
                tails[i].localRotation = Quaternion.Euler(-Mathf.Abs(fan) * 7f + Mathf.Sin(age * (happy ? 7f : 1.7f) + i) * 4f, 0f, fan * (-23f + sleep * 6f));
            }
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, flick = Mathf.Max(0f, Mathf.Sin(age * 0.8f + i * 2.4f) - 0.96f) * 300f;
                ears[i].localRotation = Quaternion.Euler(-6f - run * 20f, side * 12f, side * (-48f - sleep * 26f + (happy ? 12f : 0f) + flick));
            }
        }
    }
}
