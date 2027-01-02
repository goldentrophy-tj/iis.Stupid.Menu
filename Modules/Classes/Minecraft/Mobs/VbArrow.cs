/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbArrow.cs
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
    internal static class VbArrow
    {
        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "arrow", wide = 32, tall = 32, plain = new Color32(134, 100, 62, 255),
            radius = 0.05f, height = 0.1f, end = VbMobEnd.Pops
        };

        private static void Build(VbMobModels.Shape m)
        {
            m.Bone("arrow", 0f, 0f, 0f);
            for (int i = -1; i <= 1; i += 2)
                m.Box(0, -16, new Vector3(0f, -2.5f, -11f), new Vector3(0f, 5f, 16f), turn: new Vector3(0f, 0f, i * 45f));
            m.Box(0, 5, new Vector3(-2.5f, -2.5f, -10f), new Vector3(5f, 5f, 0f), turn: new Vector3(0f, 0f, 45f));
        }

        private static void Pose(VbMobModel m)
        {
            bool still = m.speed < 0.01f && Mathf.Abs(m.rise) < 0.01f;
            if (!still)
                m.blend = -Mathf.Atan2(m.rise, m.speed) * Mathf.Rad2Deg;
            m.Turn(0, m.blend);
            // It is born a moment before it flies, and nothing should hang in front of the bow until then
            m.bones[0].localScale = still && m.stride == 0f && m.pose == VbMobPose.Calm && m.poseTime < 0.3f ? Vector3.zero : Vector3.one;
        }
    }
}
