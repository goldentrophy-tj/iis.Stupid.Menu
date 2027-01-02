/*
 * ii's Stupid Menu  Modules/Classes/Pets/Mimikyu.cs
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
    public sealed class Mimikyu : SculptedPet
    {
        protected override Vector3 MouthAt => new Vector3(0f, 0.145f, 0.08f);
        private static readonly Vector3 Neck = V(0f, 0.118f, 0f);

        private Transform cloth, head, skull, tail, stiff, limp;
        private float drag;

        public Mimikyu(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        public override Vector3 Ribs => V(0f, 0.09f, 0f);
        public override Vector3 ScruffPoint => V(0f, 0.12f, -0.03f);
        public override float RibsTilt => -30f;
        public override float ScruffTilt => -50f;

        protected override Part[] Sculpt()
        {
            Color cream = C(240, 228, 184), shade = C(188, 174, 128), black = C(56, 54, 60), wood = C(132, 98, 84), bark = C(92, 64, 56), orange = C(238, 146, 72), line = C(44, 38, 34), ink = C(26, 24, 26);
            Color Cloth(Vector3 n) => Over(cream, shade, Mathf.Clamp01(-n.y * 1.3f - 0.15f));

            Part headPart = new Part { name = "Head", columns = 88, rows = 56, size = 384, line = line, faceFront = 0f, faceTop = 1f, paint = (p, n) => Cloth(n) };
            headPart.shape = p => Join(Oval(p, V(0f, 0.008f, 0f), V(0.061f, 0.052f, 0.054f)), Oval(Mirror(p), V(0.026f, -0.02f, 0.004f), V(0.042f, 0.033f, 0.046f)), 0.03f);
            headPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                foreach (float side in new[] { -1f, 1f })
                {
                    float away = new Vector2((p.x - side * 0.034f) / 0.8f, y - 0.012f).magnitude, turn = Mathf.Atan2(y - 0.012f, p.x - side * 0.034f) / (Mathf.PI * 2f);
                    float scribble = Mathf.Max(Mathf.Abs(Mathf.Repeat(away / 0.0052f - side * turn, 1f) - 0.5f) * 0.0052f - 0.0016f, away - 0.0145f);
                    color = Over(color, ink, Fill(scribble));
                }
                float cheek = Mathf.Max(Ring(x, y, 0.0505f, -0.0145f, 0.0125f, 0.0145f), Mathf.PingPong(x * 0.75f + y, 0.0026f) - 0.0019f);
                color = Over(color, orange, Fill(cheek));
                Vector2[] zigzag = { new Vector2(-0.037f, -0.0145f), new Vector2(-0.0255f, -0.0265f), new Vector2(-0.0165f, -0.0185f), new Vector2(-0.0055f, -0.028f), new Vector2(0.0045f, -0.0185f), new Vector2(0.0145f, -0.0275f), new Vector2(0.0245f, -0.0165f), new Vector2(0.036f, -0.0085f) };
                float mouth = 1f;
                for (int i = 0; i < zigzag.Length - 1; i++)
                    mouth = Mathf.Min(mouth, Stroke(p.x, y, zigzag[i].x, zigzag[i].y, zigzag[i + 1].x, zigzag[i + 1].y, 0.0013f, 0.0013f));
                return Over(color, ink, Fill(mouth));
            };

            // The real face is the one that looks through the cloth
            Part bodyPart = new Part { name = "Body", columns = 80, rows = 48, size = 256, line = line, faceFront = 0f, faceTop = 1f, paint = (p, n) => Cloth(n) };
            bodyPart.shape = p => Join(Limb(p, V(0f, -0.022f, 0f), V(0f, 0.04f, 0f), 0.05f, 0.0265f), Oval(p, V(0f, -0.044f, 0f), V(0.064f, 0.014f, 0.062f)), 0.03f);
            for (int i = 0; i < 11; i++)
            {
                float turn = i * Mathf.PI * 2f / 11f + 0.2f, wild = Mathf.Sin(i * 7.3f);
                bodyPart.tufts.Add((V(Mathf.Sin(turn) * 0.061f, -0.045f, Mathf.Cos(turn) * 0.059f), V(Mathf.Sin(turn), -0.34f + wild * 0.12f, Mathf.Cos(turn)), 0.03f + wild * 0.006f, 0.019f));
            }
            bodyPart.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x), y = p.y;
                if (look == 0)
                    return Over(color, ink, Fill(Ring(x, y, 0.0105f, 0.009f, 0.0034f, 0.0085f)));
                return Over(color, ink, Fill(look == 1 ? Stroke(x, y, 0.0068f, 0.008f, 0.0142f, 0.008f, 0.001f, 0.001f) : Arc(x, y, 0.0105f, 0.006f, 0.0045f, 25f, 155f, 0.0012f)));
            };

            Part under = new Part { name = "Under", center = V(0f, 0.012f, 0f), columns = 40, rows = 16, size = 48, line = ink, paint = (p, n) => black, shape = p => Oval(p, V(0f, 0.012f, 0f), V(0.054f, 0.0105f, 0.052f)) };
            for (int i = 0; i < 9; i++)
            {
                float turn = i * Mathf.PI * 2f / 9f + 0.5f;
                under.tufts.Add((V(Mathf.Sin(turn) * 0.052f, 0.009f, Mathf.Cos(turn) * 0.05f), V(Mathf.Sin(turn), -0.05f, Mathf.Cos(turn)), 0.036f, 0.0155f));
            }

            Part up = Tube("Ear", new[] { V(0f, -0.012f, 0f), V(0.004f, 0.034f, 0f), V(0.006f, 0.066f, 0f), V(0.018f, 0.086f, 0f), V(0.04f, 0.094f, 0f) }, along => along < 0.62f ? Mathf.Lerp(0.0215f, 0.0145f, along / 0.62f) : Mathf.Lerp(0.0135f, 0.0015f, (along - 0.62f) / 0.38f), (along, n) => along > 0.62f + Mathf.PingPong(n.x * 0.12f, 0.03f) ? black : Cloth(n), line, 18, 32);
            Part down = Tube("Ear", new[] { V(0f, -0.01f, 0f), V(0.03f, 0.022f, 0f), V(0.056f, 0.036f, 0f), V(0.074f, 0.022f, 0f), V(0.086f, 0.042f, 0f) }, along => along < 0.58f ? Mathf.Lerp(0.0205f, 0.0135f, along / 0.58f) : Mathf.Lerp(0.0125f, 0.0015f, (along - 0.58f) / 0.42f), (along, n) => along > 0.58f + Mathf.PingPong(n.y * 0.12f, 0.03f) ? black : Cloth(n), line, 18, 32);

            Part stick = Slab("Tail", new[] { new Vector2(0f, -0.004f), new Vector2(0.022f, 0.014f), new Vector2(0.018f, 0.026f), new Vector2(0.04f, 0.04f), new Vector2(0.036f, 0.054f), new Vector2(0.084f, 0.086f), new Vector2(0.068f, 0.11f), new Vector2(0.016f, 0.066f), new Vector2(0.024f, 0.05f), new Vector2(0.004f, 0.034f), new Vector2(0.01f, 0.02f), new Vector2(-0.006f, 0.006f) }, 0.011f,
                p => Over(wood, bark, Fill(Mathf.Min(Stroke(p.x, p.y, 0.036f, 0.07f, 0.058f, 0.088f, 0.0012f, 0.0006f), Stroke(p.x, p.y, 0.048f, 0.07f, 0.07f, 0.087f, 0.0012f, 0.0006f)))), line);
            return new[] { headPart, bodyPart, under, up, down, stick };
        }

        protected override void Build(Part[] parts)
        {
            chest = Joint("Body", holder, Vector3.zero);
            Add(parts[2], chest);
            cloth = Joint("Cloth", chest, V(0f, 0.066f, 0f));
            AddFace(parts[1], cloth);
            tail = Joint("Tail", chest, V(0f, 0.03f, -0.045f));
            Transform stick = Joint("Stick", tail, Vector3.zero);
            stick.localRotation = Quaternion.Euler(0f, 90f, 0f);
            Add(parts[5], stick);
            head = Joint("Neck", chest, Neck);
            skull = Joint("Skull", head, V(0f, 0.04f, 0.004f));
            Add(parts[0], skull);
            stiff = Joint("Ear", skull, V(0.034f, 0.04f, -0.004f));
            Add(parts[3], stiff);
            limp = Joint("Ear", skull, V(-0.038f, 0.034f, -0.004f));
            limp.localScale = V(-1f, 1f, 1f);
            Add(parts[4], limp);
        }

        protected override void Pose(float delta)
        {
            drag = Mathf.Lerp(drag, run, 1f - Mathf.Exp(-5f * delta));
            float hop = happy ? Mathf.Abs(Mathf.Sin(age * 9f)) : 0f, low = Mathf.Max(sit * 0.3f, sleep), wave = Mathf.Sin(age * 9f) * walk;
            chest.localPosition = V(0f, hop * 0.018f * (1f - held), 0f);
            chest.localRotation = Quaternion.Euler(drag * 9f, 0f, wave * 3f);
            chest.localScale = V(1f + low * 0.08f + breath * 0.01f, 1f - low * 0.1f + hop * 0.05f, 1f + low * 0.08f + breath * 0.01f);
            cloth.localRotation = Quaternion.Euler(0f, wave * 5f, 0f);
            // The fake head has no muscles, so it drops and swings behind the body
            head.localRotation = Quaternion.Euler(drag * -16f + sleep * 34f - held * Mathf.Lerp(-12f, -30f, scruffed) + (happy ? Mathf.Sin(age * 18f) * 7f : 0f), Mathf.Sin(age * 0.7f) * 6f, 9f + Mathf.Sin(age * 1.3f) * 4f + wave * 7f - touched + sleep * 14f);
            limp.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(age * 1.9f) * 6f + sleep * 24f - hop * 24f);
            stiff.localRotation = Quaternion.Euler(drag * -14f, 0f, Mathf.Sin(age * 1.6f + 1f) * 3f);
            tail.localRotation = Quaternion.Euler(0f, Mathf.Sin(age * (happy ? 12f : 2f)) * (happy ? 20f : 6f), 0f);
        }

        protected override bool Falls => true;

        // The cloth fills with air and the fake head is blown up on its stick
        protected override void Fall()
        {
            float open = air * drop, wild = 0.5f + panic * 0.5f, flat = 1f - squash, wide = 1f + squash * 0.5f;
            Blow(chest, Quaternion.Euler(-8f, 0f, 0f), Quaternion.Euler(Mathf.Sin(age * 4.3f) * 9f * wild, Mathf.Sin(age * 2.3f) * 20f * wild, Mathf.Sin(age * 3.4f) * 12f * wild + stagger));
            chest.localScale = Vector3.Scale(chest.localScale, V((1f + open * (0.2f + Flutter(0f) * 0.03f)) * wide, (1f - open * 0.06f + air * (1f - drop) * 0.1f) * flat, (1f + open * (0.2f - Flutter(0f) * 0.03f)) * wide));
            Blow(head, Quaternion.Euler(22f, 0f, 14f), Quaternion.Euler(-6f + Flutter(1f) * 9f * wild, 0f, Mathf.Sin(age * 6.7f) * 17f * wild));
            Blow(limp, Quaternion.Euler(0f, 0f, 34f), Quaternion.Euler(0f, 0f, -46f + Flutter(2f) * 14f));
            Blow(stiff, Quaternion.Euler(-16f, 0f, -10f), Quaternion.Euler(0f, 0f, Flutter(3f) * 9f));
            Blow(tail, Quaternion.Euler(-14f, 0f, 0f), Quaternion.Euler(24f + Flutter(4f) * 8f, Flutter(5f) * 14f, 0f));
        }
    }
}
