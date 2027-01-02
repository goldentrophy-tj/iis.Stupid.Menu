/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbPumpkin.cs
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
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    /// <summary>Carved pumpkins and the meat of pigs and chickens.</summary>
    public static partial class VbData
    {
        public const byte CarvedPumpkin = 103, JackOLantern = 104;
        public const ushort RawPorkchop = 581, CookedPorkchop = 582, RawChicken = 583, CookedChicken = 584;

        static partial void AddCreatures()
        {
            VbBlock Carved(byte id, string name, int front, string tab)
            {
                VbBlock block = Block(id, name, 1.5f, VbTool.Axe);
                block.metas = 4;
                block.face = (meta, side) => side == 2 || side == 3 ? VbPlants.PumpkinTop : side == VbPumpkin.Front(meta) ? front : VbPlants.PumpkinSide;
                block.aim = spot => VbWorld.Value(id, spot.turn);
                block.placed = (cell, value) => VbPumpkin.Build(cell, VbWorld.Meta(value));
                Items[id].tab = tab;
                VbRedstone.Pushes[id] = VbPush.Breaks;
                return block;
            }
            Carved(CarvedPumpkin, "Carved Pumpkin", VbPumpkin.CarvedFace, "Natural Blocks");
            Items[CarvedPumpkin].wear = VbWear.Head;
            Carved(JackOLantern, "Jack o'Lantern", VbPumpkin.JackFace, "Functional Blocks").light = 15;
            Make(JackOLantern, 1, false, (CarvedPumpkin, 1), (Torch, 1));
            Blocks[Pumpkin].ask = (_, held) => held?.id == Shears ? VbAsk.Wears : VbAsk.No;
            Blocks[Pumpkin].hint = (_, held) => held?.id == Shears ? "Carve" : null;
            Blocks[Pumpkin].use = VbPumpkin.Carve;

            void Meat(ushort id, string name, int tile, int food, ushort cooked = 0)
            {
                VbItem item = Thing(id, name);
                item.tile = tile;
                item.food = food;
                item.cooked = cooked;
            }
            Meat(RawPorkchop, "Raw Porkchop", VbPumpkin.RawPorkchopItem, 3, CookedPorkchop);
            Meat(CookedPorkchop, "Cooked Porkchop", VbPumpkin.CookedPorkchopItem, 8);
            Meat(RawChicken, "Raw Chicken", VbPumpkin.RawChickenItem, 2, CookedChicken);
            Meat(CookedChicken, "Cooked Chicken", VbPumpkin.CookedChickenItem, 6);
        }
    }

    /// <summary>Carving pumpkins, wearing them, and the golems that are built with them.</summary>
    internal static class VbPumpkin
    {
        internal const int CarvedFace = VbTiles.Ores + 96, JackFace = VbTiles.Ores + 97, RawPorkchopItem = VbTiles.Ores + 98, CookedPorkchopItem = VbTiles.Ores + 99, RawChickenItem = VbTiles.Ores + 100, CookedChickenItem = VbTiles.Ores + 101;

        /// <summary>You wear one, and the actor numbers of the others who do.</summary>
        internal static bool Mine;
        internal static readonly HashSet<int> Others = new HashSet<int>();
        /// <summary>Brings a golem to life, an iron one when true. False when there is no room for another creature.</summary>
        internal static Func<bool, Vector3, float, bool> Golem = (_, __, ___) => false;

        /// <summary>The side with the face, by the turn of who placed it.</summary>
        internal static int Front(int turn) => turn == 0 ? 5 : turn == 1 ? 1 : turn == 2 ? 4 : 0;

        internal static bool Carve(VbTouch touch)
        {
            if (touch.held != VbData.Shears)
                return false;
            int turn = touch.side == 1 ? 1 : touch.side == 4 ? 2 : touch.side == 0 ? 3 : 0;
            VbWorld.Set(touch.cell, VbWorld.Value(VbData.CarvedPumpkin, turn));
            VbWorld.AddDrop(new VbStack(VbData.PumpkinSeeds, 4), VbWorld.Middle(touch.cell) + (Vector3)VbWorld.Sides[Front(turn)] * (VbWorld.Cell * 0.65f));
            VbSounds.Play("pumpkin_carve", VbWorld.Middle(touch.cell), 0.8f);
            return true;
        }

        /// <summary>The head of a golem comes last. Like in Minecraft the body can stand, lie or hang.</summary>
        internal static void Build(Vector3Int head, int turn)
        {
            bool Has(Vector3Int cell, byte block) => VbWorld.Block(VbWorld.Get(cell)) == block;
            for (int i = 0; i < 6; i++)
            {
                Vector3Int down = VbWorld.Sides[i], chest = head + down, legs = chest + down;
                if (Has(chest, VbData.Snow) && Has(legs, VbData.Snow))
                {
                    Wake(false, turn, legs, head, chest);
                    return;
                }
                if (!Has(chest, VbData.IronBlock) || !Has(legs, VbData.IronBlock))
                    continue;
                for (int j = 0; j < 6; j += 2)
                {
                    Vector3Int arm = VbWorld.Sides[j];
                    if (j / 2 == i / 2 || !Has(chest + arm, VbData.IronBlock) || !Has(chest - arm, VbData.IronBlock) || VbWorld.Get(head + arm) != 0 || VbWorld.Get(head - arm) != 0 || VbWorld.Get(legs + arm) != 0 || VbWorld.Get(legs - arm) != 0)
                        continue;
                    Wake(true, turn, legs, head, chest, chest + arm, chest - arm);
                    return;
                }
            }
        }

        private static void Wake(bool iron, int turn, Vector3Int legs, params Vector3Int[] rest)
        {
            if (!Golem(iron, VbWorld.Middle(legs) + Vector3.down * (VbWorld.Cell * 0.5f), turn * 90f + 180f))
                return;
            VbWorld.Break(legs, false);
            foreach (Vector3Int cell in rest)
                VbWorld.Break(cell, false);
        }
    }
}
