/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbMagmaCube.cs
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

using iiMenu.Modules.Classes.Minecraft.Play;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Mobs
{
    internal static class VbMagmaCube
    {
        private const int Slices = 2;

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "magma_cube", bright = true, wide = 64, tall = 32, plain = new Color32(78, 20, 4, 255),
            radius = 0.5f, height = 1f, side = 0.4f, size = 4f, end = VbMobEnd.Pops
        };

        private static void Build(VbMobModels.Shape m)
        {
            m.Bone("core", 0f, 0f, 0f);
            m.Box(0, 16, new Vector3(-2f, 2f, -2f), new Vector3(4f, 4f, 4f));
            // The second bone of a small one keeps its size
            m.Bone("nothing", 0f, 0f, 0f);
            for (int i = 0; i < 8; i++)
            {
                m.Bone("slice " + i, 0f, i, 0f);
                // Counted from the top on the skin, and the two with the eyes are somewhere else
                int row = 7 - i;
                m.Box(row == 2 || row == 3 ? 24 : 0, row == 2 ? 10 : row == 3 ? 19 : row, new Vector3(-4f, i, -4f), new Vector3(8f, 1f, 8f));
            }
        }

        private static void Pose(VbMobModel m)
        {
            float high = Mathf.Clamp(m.rise * 0.18f, 0f, 0.5f);
            m.blend = Mathf.Lerp(m.blend, high, 1f - Mathf.Exp(-12f * m.delta));
            for (int i = 0; i < 8; i++)
                m.Shift(Slices + i, 0f, i * m.blend * VbMobModels.Pixel * 4f);
            m.Shift(0, 0f, m.blend * 4f * VbMobModels.Pixel * 4f);
        }
    }

    public sealed partial class VbMob
    {
        // Waits, and jumps with a lot of room between
        private void TickMagmaCube(float seconds) => Hop(seconds, Baby ? 2f : Sort.damage, hunting ? 0.6f : 1.5f, hunting ? 1.2f : 4f, Baby ? 3.6f : 4.6f);

        private void Hop(float seconds, float damage, float least, float most, float jump)
        {
            if (damage > 0f && hunting && VbMobs.Now > restUntil && Touches(target.head, 0.15f) && VbMobs.Sees(Center, target.head))
            {
                restUntil = VbMobs.Now + 1f;
                Strike(target, damage, 4f);
            }
            if (!grounded)
            {
                Move(goal * (Sort.speed * seconds), 4f);
                return;
            }
            if (VbMobs.Now < nextAct)
                return;
            nextAct = VbMobs.Now + VbMobs.Roll(least, most);
            goal = hunting ? Flat(target.head - Position).normalized : Turned(Vector3.forward, VbMobs.Roll(0f, 360f));
            Face(goal, 360f);
            fall = -jump;
            grounded = false;
            if (Kind == VbMobKind.Slime)
                VbSounds.Play("mob_slime_jump", Position, 0.4f * Scale(Kind, Marks) + 0.1f);
        }

        private void Split()
        {
            for (int i = VbMobs.Roll(0f, 1f) < 0.5f ? 2 : 3; i > 0; i--)
                if (VbMobs.Spawn(Kind, Position + new Vector3(VbMobs.Roll(-0.4f, 0.4f), 0.1f, VbMobs.Roll(-0.4f, 0.4f))) is VbMob small)
                {
                    small.Mark(BabyMark, true);
                    small.Health = small.Most;
                }
        }
    }
}
