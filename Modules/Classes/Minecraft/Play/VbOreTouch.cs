/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Play/VbOreTouch.cs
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
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Play
{
    /// <summary>Redstone ore lights up when a player hits it, uses it or walks on it.</summary>
    public static class VbOreTouch
    {
        private static Vector3Int asked;
        private static float again;

        public static void Touch(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            if (value != VbData.RedstoneOre && value != VbData.DeepRedstoneOre || cell == asked && Time.time < again)
                return;
            asked = cell;
            again = Time.time + 1f;
            VbWorld.Do(new VbAction { kind = VbAct.Apply, cell = cell, point = VbWorld.Middle(cell) });
        }

        /// <summary>Gorillas walk on their hands.</summary>
        public static void Walk()
        {
            for (int hand = 0; hand < 2; hand++)
                if (References.Player.IsHandTouching(hand == 0))
                    foreach (Vector3Int side in VbWorld.Sides)
                        Touch(VbWorld.CellAt(ToyPlayer.HandTransform(hand == 0).position + (Vector3)side * (0.1f * ToyPlayer.Scale)));
        }
    }
}
