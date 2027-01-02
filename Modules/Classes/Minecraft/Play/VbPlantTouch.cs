/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Play/VbPlantTouch.cs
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
using iiMenu.Modules.Classes.Minecraft.Ground;
using iiMenu.Modules.Classes.Toys;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Play
{
    /// <summary>What plants need from the game: the light, the map, sounds, and who touches their thorns.</summary>
    public static class VbPlantTouch
    {
        private static float nextPrick;

        public static void Enable()
        {
            VbPlants.Bright = VbMesh.Level;
            VbPlants.MapBlock = cell => VbGround.Ask(cell, out VbGround.Answer map) ? map.block : (byte)0;
            VbWorld.Changed += OnChanged;
        }

        public static void Disable()
        {
            VbWorld.Changed -= OnChanged;
            VbPlants.Bright = _ => 15;
            VbPlants.MapBlock = null;
        }

        /// <summary>Everybody hears these, because everybody gets the change.</summary>
        private static void OnChanged(Vector3Int cell, ushort before, ushort now)
        {
            byte old = VbWorld.Block(before), made = VbWorld.Block(now);
            if (made == VbData.Farmland && old != made)
                VbSounds.Play("till", VbWorld.Middle(cell), 0.8f);
            else if (made == VbData.Composter && old == made)
                VbSounds.Play("compost", VbWorld.Middle(cell), 0.8f);
            else if (made == VbData.BerryBush && old == made && now < before)
                VbSounds.Play("berries", VbWorld.Middle(cell), 0.8f);
        }

        /// <summary>A cactus hurts on touch, a grown berry bush when you move in it.</summary>
        public static void Prick()
        {
            if (Time.time < nextPrick)
                return;
            float scale = ToyPlayer.Scale;
            bool moving = ToyPlayer.Velocity.sqrMagnitude > 0.04f;
            Vector3 head = ToyPlayer.Head;
            if (!Thorny(head, 0.16f) && !Thorny(head + Vector3.down * (0.3f * scale), 0.16f) && !Thorny(ToyPlayer.HandTransform(true).position, 0.08f) && !Thorny(ToyPlayer.HandTransform(false).position, 0.08f))
                return;
            nextPrick = Time.time + 0.5f;

            bool Thorny(Vector3 at, float wide)
            {
                wide *= scale;
                for (int i = 0; i < 8; i++)
                {
                    ushort value = VbWorld.Get(VbWorld.CellAt(at + new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1) * wide));
                    bool cactus = VbWorld.Block(value) == VbData.Cactus;
                    if (!cactus && !(VbWorld.Block(value) == VbData.BerryBush && value >> 8 > 0 && moving))
                        continue;
                    VbPlayer.Hurt(1f, cactus ? "a cactus" : "a berry bush", Vector3.zero);
                    return true;
                }
                return false;
            }
        }
    }
}
