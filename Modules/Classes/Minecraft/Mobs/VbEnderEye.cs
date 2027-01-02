/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbEnderEye.cs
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
    internal static class VbEnderEye
    {
        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = m => m.Turn(0, 0f, m.clock * 200f), skin = "ender_eye", eyes = "ender_eye", wide = 32, tall = 32, plain = new Color32(60, 130, 100, 255),
            radius = 0.1f, height = 0.25f, end = VbMobEnd.Pops
        };

        private static void Build(VbMobModels.Shape m)
        {
            m.Bone("eye", 0f, 0f, 0f);
            m.Box(0, 0, new Vector3(-4f, 0f, 0f), new Vector3(8f, 8f, 0f));
        }
    }

    public sealed partial class VbMob
    {
        private const float EyeTime = 4f;

        /// <summary>Sends an eye to a stronghold, or straight up when there is none.</summary>
        internal bool Seek(Vector3? hold)
        {
            goal = hold.HasValue ? VbEnd.Aim(Position, hold.Value) : Position + Vector3.up * (4f * VbWorld.Cell);
            velocity = Vector3.up * 1.5f;
            return true;
        }

        private void TickEnderEye(float seconds)
        {
            float age = VbMobs.Now - bornAt;
            Vector3 way = goal - Position;
            velocity = Vector3.Lerp(velocity, Vector3.ClampMagnitude(way * 1.5f, 4f), seconds * 3f);
            Position += velocity * seconds;
            if (age < EyeTime)
                return;
            if (!VbMobs.Chance(0.2f))
                VbWorld.AddDrop(new VbStack(VbData.EnderEye), Position);
            Die(false);
        }
    }
}
