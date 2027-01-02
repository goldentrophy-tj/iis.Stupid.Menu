/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbWitherSkull.cs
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
    internal static class VbWitherSkull
    {
        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "wither", plain = new Color32(30, 30, 30, 255),
            radius = 0.2f, height = 0.4f, end = VbMobEnd.Pops
        };

        private static void Build(VbMobModels.Shape m)
        {
            m.Bone("head", 0f, 0f, 0f);
            m.Box(0, 0, new Vector3(-4f, -4f, -4f), new Vector3(8f, 8f, 8f));
        }

        private static void Pose(VbMobModel m) => m.Turn(0, -Mathf.Atan2(m.rise, Mathf.Max(m.speed, 0.5f)) * Mathf.Rad2Deg);
    }
}
