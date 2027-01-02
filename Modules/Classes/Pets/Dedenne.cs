/*
 * ii's Stupid Menu  Modules/Classes/Pets/Dedenne.cs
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
    public sealed class Dedenne : TwoLegPet
    {
        private Transform[] ears, feelers;
        private readonly Transform[] tip = new Transform[1];

        public Dedenne(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        protected override Vector3 Hips => V(0f, 0.045f, 0f);
        protected override Vector3 Neck => V(0f, 0.105f, 0f);
        protected override Vector3 HeadAt => V(0f, 0.034f, 0.004f);
        protected override Vector3 TailAt => V(0f, 0.032f, -0.058f);
        protected override Vector3 ArmAt => V(0.05f, 0.086f, 0.026f);
        protected override Vector3 LegAt => V(0.03f, 0.012f, 0.012f);
        protected override float SitDrop => 0.004f;
        protected override float ArmOut => 26f;
        protected override float ArmsUp => 92f;

        protected override Part[] Sculpt()
        {
            Color orange = C(230, 146, 38), shade = C(188, 106, 26), cream = C(242, 238, 194), dim = C(206, 200, 150), black = C(64, 56, 58), red = C(236, 104, 48), line = C(62, 38, 22), ink = C(32, 24, 24);
            Color Fur(Vector3 n) => Over(orange, shade, Mathf.Clamp01(-n.y * 1.3f - 0.2f));

            Part headPart = new Part { name = "Head", columns = 80, rows = 52, size = 384, line = line, faceFront = 0f, faceTop = 1f };
            headPart.shape = p => Join(Oval(p, V(0f, 0f, 0f), V(0.066f, 0.052f, 0.057f)), Oval(Mirror(p), V(0.032f, -0.022f, 0.004f), V(0.042f, 0.036f, 0.051f)), 0.03f);
            headPart.paint = (p, n) => p.z < 0f ? Over(Fur(n), black, Fill(Mathf.Abs(p.x) - 0.017f - Mathf.Max(0f, 0.03f - p.y) * 0.08f)) : Fur(n);
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                color = Over(color, red, Fill(Ring(x, y, 0.055f, -0.018f, 0.0145f, 0.0155f)));
                color = Eyes(color, p, look, 0.0295f, 0.006f, 0.0092f, 0.0115f, C(110, 66, 38), ink);
                color = Over(color, C(238, 130, 60), Fill(Ring(x, y, 0f, -0.0025f, 0.003f, 0.002f)));
                color = look < 2 ? Smile(color, x, y, -0.0115f, 0.0085f, line) : Grin(color, x, y, -0.011f, 0.0145f, 0.0195f, C(150, 48, 44), C(238, 126, 122), line);
                float teeth = Mathf.Max(x - 0.0042f, Mathf.Abs(y + 0.0175f) - 0.0032f);
                color = Over(color, Color.white, Fill(teeth));
                return Over(color, line, Fill(Mathf.Max(Mathf.Min(Mathf.Abs(teeth), x) - 0.0005f, teeth - 0.0006f)));
            };

            Part bodyPart = new Part { name = "Body", center = V(0f, 0.068f, 0f), columns = 64, rows = 44, size = 256, line = line };
            bodyPart.shape = p => Join(Oval(p, V(0f, 0.052f, 0f), V(0.075f, 0.046f, 0.066f)), Oval(p, V(0f, 0.094f, 0f), V(0.066f, 0.046f, 0.056f)), 0.04f);
            bodyPart.paint = (p, n) =>
            {
                if (p.z < 0f)
                    return Over(Fur(n), black, Fill(Mathf.Abs(p.x) - 0.019f * Mathf.Clamp01((p.y - 0.012f) * 22f)));
                return Over(Fur(n), Over(cream, dim, Mathf.Clamp01(-n.y * 1.2f - 0.1f)), Fill(Ring(p.x, p.y, 0f, 0.036f, 0.049f, 0.034f)));
            };

            Part tailPart = Tube("Tail", new[] { V(0f, -0.008f, 0.014f), V(0f, -0.018f, -0.03f), V(0.02f, 0.004f, -0.076f), V(0.036f, 0.056f, -0.09f), V(0.022f, 0.104f, -0.074f), V(0.022f, 0.146f, -0.07f), V(0.044f, 0.184f, -0.082f) }, along => 0.0062f, (along, n) => black, ink, 10, 40);
            Part arm = new Part { name = "Arm", center = V(0f, -0.014f, 0f), columns = 24, rows = 20, size = 48, line = line, paint = (p, n) => Fur(n) };
            arm.shape = p => Join(Limb(p, Vector3.zero, V(0f, -0.026f, 0.008f), 0.0125f, 0.0095f), Limb(Mirror(p), V(0.003f, -0.03f, 0.009f), V(0.006f, -0.04f, 0.012f), 0.0045f, 0.0022f), 0.005f);
            Part leg = new Part { name = "Leg", center = V(0f, 0f, 0.012f), columns = 24, rows = 18, size = 48, line = line, paint = (p, n) => Fur(n) };
            leg.shape = p => Join(Oval(p, V(0f, 0.004f, 0.006f), V(0.0165f, 0.013f, 0.025f)), Limb(Mirror(p), V(0.006f, -0.003f, 0.028f), V(0.011f, -0.006f, 0.042f), 0.0055f, 0.0025f), 0.005f);

            Part ear = new Part { name = "Ear", center = V(0f, 0.034f, 0f), columns = 36, rows = 32, size = 160, line = ink };
            ear.shape = p => Oval(p, V(0f, 0.036f, 0f), V(0.0325f, 0.041f, 0.011f));
            ear.paint = (p, n) => p.z < 0f ? black : Over(black, Over(cream, dim, Mathf.Clamp01(0.6f - p.y * 16f)), Fill(Ring(p.x, p.y, 0f, 0.035f, 0.0255f, 0.0335f)));

            Part star = new Part { name = "Star", center = V(0f, 0.012f, 0f), columns = 40, rows = 28, size = 48, line = ink, paint = (p, n) => black };
            star.shape = p => p.magnitude < 0.0001f ? -0.01f : Join(Oval(p, V(0f, 0.012f, 0f), V(0.0115f, 0.015f, 0.0065f)), Mathf.Min(Limb(p, V(0f, 0.012f, 0f), V(0f, 0.044f, 0f), 0.009f, 0.001f), Mathf.Min(Limb(Mirror(p), V(0.002f, 0.012f, 0f), V(0.026f, 0.034f, 0f), 0.008f, 0.001f), Limb(Mirror(p), V(0.002f, 0.01f, 0f), V(0.028f, 0.01f, 0f), 0.007f, 0.001f))), 0.004f);

            Part rod = Tube("Feeler", new[] { Vector3.zero, V(0.024f, 0f, 0f), V(0.052f, 0f, 0f) }, along => 0.0017f - along * 0.0009f, (along, n) => black, ink, 6, 6);
            return new[] { headPart, bodyPart, tailPart, arm, leg, ear, star, rod };
        }

        protected override void Build(Part[] parts)
        {
            base.Build(parts);
            ears = Pair(parts[5], skull, V(0.034f, 0.036f, -0.01f), V(-4f, 0f, -24f));
            Transform end = Joint("Star", tail, V(0.044f, 0.182f, -0.082f));
            end.localRotation = Quaternion.Euler(-16f, 0f, -30f);
            Add(parts[6], end);
            tip[0] = end;
            feelers = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                feelers[i] = Joint("Feelers", skull, V(side * 0.056f, -0.018f, 0.03f));
                feelers[i].localScale = V(side, 1f, 1f) * 1.45f;
                foreach (float turn in new[] { 26f, -12f })
                {
                    Transform rod = Joint("Rod", feelers[i], Vector3.zero);
                    rod.localRotation = Quaternion.Euler(0f, 12f, turn);
                    Add(parts[7], rod);
                    if (turn > 0f)
                        for (int bar = 0; bar < 2; bar++)
                        {
                            Transform cross = Joint("Bar", rod, V(0.026f + bar * 0.011f, -0.0095f, 0f));
                            cross.localRotation = Quaternion.Euler(0f, 0f, 90f);
                            cross.localScale = V(0.37f, 1f, 1f);
                            Add(parts[7], cross);
                        }
                }
            }
        }

        protected override void Pose(float delta)
        {
            base.Pose(delta);
            tip[0].localRotation = Quaternion.Euler(-16f, 0f, -30f + Mathf.Sin(age * 2.2f) * 10f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, flick = Mathf.Max(0f, Mathf.Sin(age * 0.9f + i * 2f) - 0.96f) * 300f;
                ears[i].localRotation = Quaternion.Euler(-4f - run * 22f - sleep * 14f, 0f, side * (-24f - sleep * 30f + (happy ? 8f : 0f) + flick));
                feelers[i].localRotation = Quaternion.Euler(0f, 0f, side * (Mathf.Sin(age * (happy ? 16f : 2.4f)) * 5f - sleep * 14f));
            }
        }

        protected override void Fall()
        {
            base.Fall();
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Blow(ears[i], Quaternion.Euler(-20f, 0f, side * -62f), Quaternion.Euler(-4f, 0f, side * (-10f + Flutter(i) * 8f)));
                Blow(feelers[i], Quaternion.Euler(0f, 0f, side * -34f), Quaternion.Euler(0f, 0f, side * (36f + Flutter(i + 2f) * 12f)));
            }
        }
    }
}
