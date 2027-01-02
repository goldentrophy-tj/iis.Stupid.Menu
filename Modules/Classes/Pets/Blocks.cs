/*
 * ii's Stupid Menu  Modules/Classes/Pets/Blocks.cs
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

using System;
using UnityEngine;
using static iiMenu.Modules.Classes.Pets.Pixiu;

namespace iiMenu.Modules.Classes.Pets
{
    /// <summary>A pet made of boxes with the classic block proportions: 2 by 2 by 1 torso, and limbs of 1 by 2 by 1.</summary>
    public abstract class BlockPet : TwoLegPet
    {
        protected const float Stud = 0.058f;

        protected BlockPet(Transform holder) : base(holder) { }

        public override bool Purrs => false;
        public override Vector3 Ribs => V(0f, Stud * 3f, 0f);
        public override Vector3 ScruffPoint => V(0f, Stud * 4f, -Stud * 0.5f);
        protected override Vector3 Hips => V(0f, Stud * 2f, 0f);
        protected override Vector3 Neck => V(0f, Stud * 4f, 0f);
        protected override Vector3 HeadAt => V(0f, Stud * 0.6f, 0f);
        protected override Vector3 ArmAt => V(Stud * 1.52f, Stud * 3.75f, 0f);
        protected override Vector3 LegAt => V(Stud * 0.505f, Stud * 2f, 0f);
        protected override float SitDrop => Stud * 1.5f;
        protected override float ArmOut => 1f;

        /// <summary>Limbs of blocks have no joints, so they stay stiff and only turn.</summary>
        protected void Stiff(Quaternion rising, Quaternion falling, float arm, float leg, float shake)
        {
            Tumble(rising, falling);
            Blow(head, Quaternion.Euler(-16f, 0f, 0f), Quaternion.Euler(20f, 0f, 0f));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, beat = Mathf.Sin(flail + i * Mathf.PI) * shake * (0.4f + panic * 0.6f);
                Blow(arms[i], Quaternion.Euler(0f, 0f, side * 6f), Quaternion.Euler(beat, 0f, side * arm));
                Dangle(i, Quaternion.identity, Quaternion.Euler(-beat, 0f, side * leg));
            }
            Land();
        }

        protected static Part Torso(Color color) => Box("Body", V(0f, Stud * 3f, 0f), V(Stud * 2f, Stud * 2f, Stud), color);
        protected static Part Arm(Color color) => Box("Arm", V(0f, Stud * -0.75f, 0f), V(Stud, Stud * 2f, Stud) * 0.98f, color);
        protected static Part Leg(Color color) => Box("Leg", V(0f, Stud * -1f, 0f), V(Stud, Stud * 2f, Stud) * 0.98f, color);

        protected static Part Box(string name, Vector3 center, Vector3 size, Color color)
        {
            Vector3[] ways = { Vector3.up, Vector3.forward, Vector3.right, Vector3.left, Vector3.back, Vector3.down };
            float[] light = { 1f, 0.95f, 0.87f, 0.87f, 0.82f, 0.7f };
            Part part = new Part { name = name, size = 6, line = Color.Lerp(color, Color.black, 0.65f), points = new Vector3[24], normals = new Vector3[24], uvs = new Vector2[24], triangles = new int[36], pixels = new[] { new Color32[72] } };
            for (int side = 0; side < 6; side++)
            {
                Vector3 way = ways[side], up = Mathf.Abs(way.y) > 0.5f ? Vector3.forward : Vector3.up, right = Vector3.Cross(up, way);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 corner = way + right * (i % 2 * 2 - 1) + up * (i / 2 * 2 - 1);
                    int at = side * 4 + i;
                    part.points[at] = center + Vector3.Scale(corner, size) * 0.5f;
                    part.normals[at] = corner;
                    part.uvs[at] = new Vector2(0.5f, (side + 0.5f) / 6f);
                }
                Array.Copy(new[] { side * 4, side * 4 + 1, side * 4 + 3, side * 4, side * 4 + 3, side * 4 + 2 }, 0, part.triangles, side * 6, 6);
                Color shade = color * light[side];
                shade.a = 1f;
                for (int x = 0; x < 12; x++)
                    part.pixels[0][side * 12 + x] = shade;
            }
            return part;
        }
    }

    public sealed class Blocky : BlockPet
    {
        public Blocky(Transform holder) : base(holder) { }

        protected override Vector3 HeadAt => V(0f, Stud * 0.55f, 0f);
        protected override void Fall() => Stiff(Quaternion.identity, Quaternion.Euler(-18f, 0f, 0f), 40f, 6f, 38f);

        protected override Part[] Sculpt() => new[] { Box("Head", Vector3.zero, Vector3.one * (Stud * 1.1f), Color.white), Torso(Color.white), null, null, Leg(Color.white) };
    }

    public sealed class Noob : BlockPet
    {
        public Noob(Transform holder) : base(holder) { }

        protected override Part[] Sculpt()
        {
            Color yellow = C(245, 205, 48), ink = C(24, 22, 20);
            const float wide = Stud * 0.6f, tall = Stud * 0.6f, round = Stud * 0.16f;
            Part head = new Part
            {
                name = "Head",
                columns = 64,
                rows = 64,
                size = 256,
                line = Color.Lerp(yellow, Color.black, 0.65f),
                faceTop = 1f,
                shape = p =>
                {
                    Vector2 edge = new Vector2(new Vector2(p.x, p.z).magnitude - wide + round, Mathf.Abs(p.y) - tall + round);
                    return Vector2.Max(edge, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(edge.x, edge.y), 0f) - round;
                },
                paint = (p, n) => Color.Lerp(yellow * 0.75f, yellow, Mathf.Clamp01(0.7f + n.y * 0.35f + n.z * 0.25f)) + Color.black
            };
            head.face = (p, look, color) =>
            {
                float x = Mathf.Abs(p.x) / Stud, y = p.y / Stud, soft = 0.012f;
                float Dot(float distance) => Mathf.Clamp01(0.5f - distance / soft);
                float eye = look == 0 ? Ring(x, y, 0.17f, 0.14f, 0.055f, 0.1f) : Stroke(x, y, 0.1f, look == 1 ? 0.12f : 0.1f, 0.17f, look == 1 ? 0.12f : 0.17f, 0.022f, 0.022f);
                if (look != 0)
                    eye = Mathf.Min(eye, Stroke(x, y, 0.17f, look == 1 ? 0.12f : 0.17f, 0.24f, look == 1 ? 0.12f : 0.1f, 0.022f, 0.022f));
                float smile = Mathf.Max(Mathf.Abs(new Vector2(x, y - 0.12f).magnitude - 0.36f) - 0.024f, y + 0.1f);
                float corner = Stroke(x, y, 0.27f, -0.115f, 0.315f, -0.075f, 0.024f, 0.018f);
                return Over(color, ink, Dot(Mathf.Min(eye, Mathf.Min(smile, corner))));
            };
            return new[] { head, Torso(C(13, 105, 172)), null, Arm(yellow), Leg(C(164, 189, 71)) };
        }

        // Falls the classic way, with both arms straight up
        protected override void Fall() => Stiff(Quaternion.Euler(-6f, 0f, 0f), Quaternion.Euler(Mathf.Sin(age * 3.7f) * 12f, Mathf.Sin(age * 1.9f) * 30f * panic, Mathf.Sin(age * 2.9f) * 12f), 180f, 10f, 16f);
    }
}
