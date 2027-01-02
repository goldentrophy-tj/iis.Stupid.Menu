/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbSlime.cs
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

using iiMenu.Modules.Classes.Minecraft.Blocks;
using iiMenu.Modules.Classes.Minecraft.Play;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Mobs
{
    internal static class VbSlime
    {
        private const int Body = 0;

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = m => Build(m, false), pose = Pose, skin = "slime", wide = 64, tall = 32, size = 4f, plain = new Color32(96, 168, 82, 255),
            radius = 0.5f, height = 1f, side = 0.4f, end = VbMobEnd.Pops,
            over = new VbMobLook { build = m => Build(m, true), skin = "slime", wide = 64, tall = 32, size = 4f, plain = new Color32(118, 190, 104, 150), blend = true }
        };

        private static void Build(VbMobModels.Shape m, bool outside)
        {
            m.Bone("body", 0f, 0f, 0f);
            if (outside)
                m.Box(0, 0, new Vector3(-4f, 0f, -4f), new Vector3(8f, 8f, 8f));
            else
            {
                m.Box(0, 16, new Vector3(-3f, 1f, -3f), new Vector3(6f, 6f, 6f));
                m.Box(32, 0, new Vector3(1.25f, 4f, 1.5f), new Vector3(2f, 2f, 2f));
                m.Box(32, 4, new Vector3(-3.25f, 4f, 1.5f), new Vector3(2f, 2f, 2f));
                m.Box(32, 8, new Vector3(-1f, 2f, 2.5f), new Vector3(1f, 1f, 1f));
            }
            // The second bone of a small one keeps its size
            m.Bone("nothing", 0f, 0f, 0f);
        }

        private static void Pose(VbMobModel m)
        {
            m.over.enabled = true;
            // Long while it jumps, flat when it lands
            if (Mathf.Abs(m.rise) < 0.02f && m.blend > 0.2f)
                m.blend = -0.5f;
            m.blend = Mathf.Lerp(m.blend, m.rise > 0.5f ? 1f : m.rise < -0.5f ? 0.4f : 0f, 1f - Mathf.Exp(-9f * m.delta));
            float wide = 1f / (1f + m.blend / 3f);
            m.bones[Body].localScale = new Vector3(wide, 1f / wide, wide);
        }
    }

    public sealed partial class VbMob
    {
        private static readonly VbMobSort[] slimes = { VbMobSort.All[(int)VbMobKind.Slime], Smaller(4f, 2f, 1.6f, 0.5f), Smaller(1f, 0f, 1.2f, 0.25f) };

        private static VbMobSort Smaller(float health, float damage, float speed, float size) => new VbMobSort("slime")
        {
            name = "Slime", side = VbMobSide.Hostile, health = health, damage = damage, speed = speed, idle = null, radius = VbSlime.Look.radius * size, height = VbSlime.Look.height * size
        };

        /// <summary>How often this slime was halved, from 0 to 2.</summary>
        private int Halved => Mathf.Min(Marks >> JobShift, 2);

        private void Shrink(int times)
        {
            Marks = (ushort)(times << JobShift);
            Health = Most;
        }

        private void TickSlime(float seconds) => Hop(seconds, Sort.damage, hunting ? 0.17f : 0.5f, hunting ? 0.5f : 1.5f, 4.3f);

        private void Halve()
        {
            float off = Sort.radius * 0.5f;
            for (int i = 2 + VbMobs.Dice.Next(3); i > 0; i--)
                VbMobs.Spawn(Kind, Position + new Vector3(VbMobs.Roll(-off, off), 0.1f, VbMobs.Roll(-off, off)))?.Shrink(Halved + 1);
        }
    }
}
