/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbFireball.cs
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
    internal static class VbFireball
    {
        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "fireball", bright = true, wide = 32, tall = 16, plain = new Color32(236, 120, 20, 255),
            radius = 0.25f, height = 0.5f, size = 1.8f, end = VbMobEnd.Pops
        };

        private static void Build(VbMobModels.Shape m)
        {
            m.Bone("ball", 0f, 4f, 0f);
            m.Box(0, 0, new Vector3(-4f, 0f, -4f), new Vector3(8f, 8f, 8f));
            m.Bone("nothing", 0f, 0f, 0f);
        }

        private static void Pose(VbMobModel m) => m.Turn(0, m.clock * 200f, m.clock * 130f);
    }

    public sealed partial class VbMob
    {
        private bool returned;

        /// <summary>Something that flies and that you can hit.</summary>
        internal bool Returns => Kind == VbMobKind.Fireball && !Baby;

        /// <summary>Back where the player points it, and right at who sent it when that is about there.</summary>
        internal bool Return(Vector3 from)
        {
            if (!Returns || Dying || Gone || returned)
                return false;
            Vector3 way = (Position - from).normalized;
            if (shooter != null && !shooter.Gone && Vector3.Angle(way, shooter.Center - Position) < 50f)
                way = (shooter.Center - Position).normalized;
            velocity = way * (FireballSpeed * 1.6f);
            shooter = null;
            returned = true;
            bornAt = safeUntil = VbMobs.Now;
            return true;
        }
    }
}
