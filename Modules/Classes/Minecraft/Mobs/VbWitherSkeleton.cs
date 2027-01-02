/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbWitherSkeleton.cs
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
    internal static class VbWitherSkeleton
    {
        private const int Body = 0, Head = 1, RightArm = 2, LeftArm = 3, RightLeg = 4, LeftLeg = 5;

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "wither_skeleton", held = "sword_stone", wide = 64, tall = 32, plain = new Color32(44, 44, 44, 255),
            radius = 0.27f, height = 1.2f, side = 0.22f, size = 1.2f
        };

        private static void Build(VbMobModels.Shape m)
        {
            VbSkeleton.Bones(m);
            VbPiglin.Sword(m, 5f);
        }

        private static void Pose(VbMobModel m)
        {
            VbPiglin.Swing(m, out float up, out float cut);
            float step = m.Leg(false), sway = Mathf.Cos(m.clock * 1.8f) * 2f + 2f;
            m.Turn(Body, -m.hurt * 12f, step * 0.05f);
            m.Turn(Head, m.breathe * 2f + m.hurt * 18f, Mathf.Sin(m.clock * 0.7f) * 9f);
            m.Turn(RightArm, -step * 0.4f - 20f - up * 120f + cut * 20f, 0f, sway);
            m.Turn(LeftArm, step * 0.5f, 0f, -sway);
            m.Turn(RightLeg, step);
            m.Turn(LeftLeg, m.Leg(true));
        }
    }
}
