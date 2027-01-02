/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbHome.cs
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
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    /// <summary>The cake, the pumpkin pie and the ender chest.</summary>
    public static partial class VbData
    {
        public const byte Cake = 105, EnderChest = 106;
        public const ushort PumpkinPie = 585;

        static partial void AddHome()
        {
            VbBlock cake = Block(Cake, "Cake", 0.75f, VbTool.None, VbShape.Model);
            Items[Cake].tile = VbHome.CakeItem;
            Items[Cake].tab = "Food & Drinks";
            Items[Cake].stack = 1;
            cake.metas = VbHome.Slices;
            cake.high = 0.5f;
            cake.sound = "soft";
            cake.drop = 0;
            VbPart[][] cakes = new VbPart[VbHome.Slices][];
            for (int i = 0; i < cakes.Length; i++)
                cakes[i] = new[] { new VbPart(1f + i * 2f, 0f, 1f, 15f, 8f, 15f, VbHome.CakeSide, i == 0 ? VbHome.CakeSide : VbHome.CakeInside, VbHome.CakeTop, VbHome.CakeBottom, VbHome.CakeSide, VbHome.CakeSide) };
            cake.look = (meta, _) => cakes[Math.Min(meta, VbHome.Slices - 1)];
            cake.face = (_, __) => VbHome.CakeTop;
            cake.reach = meta => new Bounds(new Vector3(8f + meta, 4f, 8f), new Vector3(14f - meta * 2f, 8f, 14f));
            cake.stays = (cell, _) => VbWorld.Solid(cell + Vector3Int.down);
            cake.use = touch =>
            {
                int eaten = VbWorld.Meta(VbWorld.Get(touch.cell)) + 1;
                return VbWorld.Set(touch.cell, eaten < VbHome.Slices ? VbWorld.Value(Cake, eaten) : (ushort)0);
            };
            VbRedstone.Reads[Cake] = cell => (VbHome.Slices - VbWorld.Meta(VbWorld.Get(cell))) * 2;
            Make(Cake, 1, true, (MilkBucket, 3), (Sugar, 2), (Egg, 1), (Wheat, 3));

            VbItem pie = Thing(PumpkinPie, "Pumpkin Pie");
            pie.tile = VbHome.PieItem;
            pie.food = 8;
            Make(PumpkinPie, 1, false, (Pumpkin, 1), (Sugar, 1), (Egg, 1));

            VbBlock chest = Hard(Block(EnderChest, "Ender Chest", 33.75f, VbTool.Pick, VbShape.Model), 0);
            Items[EnderChest].tab = "Functional Blocks";
            chest.light = 7;
            chest.high = 0.875f;
            chest.sound = "stone";
            VbPart[][] shut = Chests(VbHome.EnderSide, VbHome.EnderTop, VbHome.EnderInside, VbHome.EnderLatch, 0f), open = Chests(VbHome.EnderSide, VbHome.EnderTop, VbHome.EnderInside, VbHome.EnderLatch, 80f);
            chest.look = (meta, _) => ((meta & 4) != 0 ? open : shut)[meta & 3];
            chest.face = (_, side) => side == 2 || side == 3 ? VbHome.EnderTop : VbHome.EnderSide;
            chest.aim = spot => VbWorld.Value(EnderChest, spot.turn);
            chest.loot = (_, __, ___) => new[] { new VbStack(Obsidian, 8) };
            chest.use = VbMusic.Peek;
            chest.near = VbMusic.Settle;
            chest.later = (cell, _) => VbMusic.Recount(cell);
            Make(EnderChest, 1, true, (Obsidian, 8), (EnderEye, 1));
        }
    }

    public static class VbHome
    {
        internal const int CakeTop = VbTiles.Mechanics2 + 220, CakeSide = VbTiles.Mechanics2 + 221, CakeInside = VbTiles.Mechanics2 + 222, CakeBottom = VbTiles.Mechanics2 + 223, CakeItem = VbTiles.Mechanics2 + 224, PieItem = VbTiles.Mechanics2 + 225,
            EnderSide = VbTiles.Mechanics2 + 226, EnderTop = VbTiles.Mechanics2 + 227, EnderInside = VbTiles.Mechanics2 + 228, EnderLatch = VbTiles.Mechanics2 + 229;
        internal const int Slices = 7, SliceFood = 2;
    }
}
