/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbColors.cs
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
    /// <summary>Wool, carpet, clay and terracotta in the 16 colors, and the dyes. The color is the low four bits of the meta.</summary>
    public static partial class VbData
    {
        public const byte Carpet = 177, Clay = 178, Terracotta = 179, StainedTerracotta = 186, GlazedTerracotta = 187;
        /// <summary>The first of 16 in the order of VbColors.Names. What is white has the id of its block, so white is left out of the ones that are blocks.</summary>
        public const ushort FirstDye = 768, FirstWool = 784, FirstCarpet = 800, FirstStained = 816, FirstGlazed = 832, ClayBall = 848, BrickPiece = 849, InkSac = 850;

        static partial void AddColors()
        {
            const string colored = "Colored Blocks";
            VbItem Find(ushort id, string name, int tile)
            {
                VbItem item = Thing(id, name);
                item.tile = tile;
                return item;
            }
            void Colors(byte id, ushort first, string kind, float fuel = 0f)
            {
                VbBlock block = Blocks[id];
                block.item = meta => (meta & 15) == 0 ? id : (ushort)(first + (meta & 15));
                block.aim ??= _ => id;
                for (int i = 0; i < 16; i++)
                {
                    VbItem item = i == 0 ? Items[id] : Thing((ushort)(first + i), VbColors.Names[i] + " " + kind);
                    item.tab = colored;
                    item.fuel = fuel;
                    if (i == 0)
                        continue;
                    item.places = id;
                    item.meta = (byte)i;
                }
            }
            for (int i = 0; i < 16; i++)
                Find((ushort)(FirstDye + i), VbColors.Names[i] + " Dye", VbColors.DyeItems + i);

            VbBlock wool = Blocks[Wool];
            wool.metas = 16;
            wool.face = (meta, _) => (meta & 15) == 0 ? VbVillage.WoolFace : VbColors.WoolDyed + (meta & 15) - 1;
            Colors(Wool, FirstWool, "Wool", 4f);

            VbBlock carpet = Block(Carpet, "White Carpet", 0.1f, VbTool.None, VbShape.Model);
            Burns(carpet);
            carpet.metas = 16;
            carpet.high = 0.0625f;
            carpet.sound = "soft";
            VbPart[][] carpets = new VbPart[16][];
            for (int i = 0; i < 16; i++)
                carpets[i] = new[] { new VbPart(0f, 0f, 0f, 16f, 1f, 16f, wool.face(i, 0)) };
            carpet.look = (meta, _) => carpets[meta & 15];
            carpet.reach = _ => new Bounds(new Vector3(8f, 0.5f, 8f), new Vector3(16f, 1f, 16f));
            carpet.stays = (cell, _) => VbWorld.Get(cell + Vector3Int.down) != 0 || VbWorld.MapSolid(cell + Vector3Int.down);
            Colors(Carpet, FirstCarpet, "Carpet", 2.7f);

            Block(Clay, "Clay", 0.6f, VbTool.Spade).face = (_, __) => VbColors.ClayFace;
            Blocks[Clay].drop = ClayBall;
            Blocks[Clay].loot = (_, __, ___) => new[] { new VbStack(ClayBall, 4) };
            Items[Clay].tab = "Natural Blocks";
            Items[Clay].cooked = Terracotta;
            Find(ClayBall, "Clay Ball", VbColors.ClayBallItem).cooked = BrickPiece;
            Find(BrickPiece, "Brick", VbColors.BrickPieceItem);
            Make(Clay, 1, false, (ClayBall, 4));
            Make(Brick, 1, false, (BrickPiece, 4));

            Hard(Block(Terracotta, "Terracotta", 1.25f, VbTool.Pick), 0).face = (_, __) => VbColors.TerracottaFace;
            Items[Terracotta].tab = colored;
            VbBlock stained = Hard(Block(StainedTerracotta, "White Terracotta", 1.25f, VbTool.Pick), 0);
            stained.metas = 16;
            stained.face = (meta, _) => VbColors.StainedFaces + (meta & 15);
            Colors(StainedTerracotta, FirstStained, "Terracotta");

            VbBlock glazed = Hard(Block(GlazedTerracotta, "White Glazed Terracotta", 1.4f, VbTool.Pick, VbShape.Model), 0);
            glazed.metas = 64;
            VbPart[][] tops = new VbPart[64][];
            for (int i = 0; i < 16; i++)
            {
                VbPart[][] turns = VbPart.Turns(new VbPart(0f, 0f, 0f, 16f, 16f, 16f, VbColors.GlazedFaces + i));
                for (int turn = 0; turn < 4; turn++)
                    tops[i | turn << 4] = turns[turn];
            }
            glazed.look = (meta, _) => tops[meta & 63];
            glazed.face = (meta, _) => VbColors.GlazedFaces + (meta & 15);
            glazed.aim = spot => VbWorld.Value(GlazedTerracotta, spot.turn << 4);
            Colors(GlazedTerracotta, FirstGlazed, "Glazed Terracotta");

            for (int i = 0; i < 16; i++)
            {
                ushort dye = (ushort)(FirstDye + i), dyedWool = wool.item(i), dyedCarpet = carpet.item(i), dyedClay = stained.item(i);
                Make(dyedCarpet, 3, false, (dyedWool, 2));
                Recipes[Recipes.Count - 1].exact = true;
                Make(dyedClay, 8, true, (Terracotta, 8), (dye, 1));
                Items[dyedClay].cooked = glazed.item(i);
                if (i == 0)
                    continue;
                // Beds take any wool, and so does dye
                Items[dyedWool].like = Wool;
                Items[dyedCarpet].like = Carpet;
                Make(dyedWool, 1, false, (Wool, 1), (dye, 1));
                Make(dyedCarpet, 8, true, (Carpet, 8), (dye, 1));
            }
            Find(InkSac, "Ink Sac", VbColors.InkSacItem);
            ushort Dye(string name) => (ushort)(FirstDye + Array.IndexOf(VbColors.Names, name));
            void One(string name, ushort from, int count = 1) => Make(Dye(name), count, false, (from, 1));
            One("White", BoneMeal);
            One("Yellow", Dandelion);
            One("Light Gray", OxeyeDaisy);
            One("Light Gray", AzureBluet);
            One("Blue", Lapis);
            One("Blue", Cornflower);
            One("Brown", CocoaBeans);
            One("Red", Poppy);
            One("Red", Beetroot);
            One("Black", InkSac);
            Items[Cactus].cooked = Dye("Green");
            void Mix(string name, string one, string two) => Make(Dye(name), 2, false, (Dye(one), 1), (Dye(two), 1));
            Mix("Orange", "Red", "Yellow");
            Mix("Magenta", "Purple", "Pink");
            Mix("Light Blue", "Blue", "White");
            Mix("Lime", "Green", "White");
            Mix("Pink", "Red", "White");
            Mix("Gray", "Black", "White");
            Mix("Light Gray", "Gray", "White");
            Mix("Cyan", "Blue", "Green");
            Mix("Purple", "Blue", "Red");
        }
    }

    public static class VbColors
    {
        internal const int WoolDyed = VbTiles.Mechanics2 + 128, StainedFaces = VbTiles.Mechanics2 + 144, GlazedFaces = VbTiles.Mechanics2 + 160, DyeItems = VbTiles.Mechanics2 + 176,
            ClayFace = VbTiles.Mechanics2 + 213, TerracottaFace = VbTiles.Mechanics2 + 214, ClayBallItem = VbTiles.Mechanics2 + 215, BrickPieceItem = VbTiles.Mechanics2 + 216, InkSacItem = VbTiles.Mechanics2 + 217;

        /// <summary>The order is in saves and packets.</summary>
        public static readonly string[] Names = { "White", "Orange", "Magenta", "Light Blue", "Yellow", "Lime", "Pink", "Gray", "Light Gray", "Cyan", "Purple", "Blue", "Brown", "Green", "Red", "Black" };

        /// <summary>The color of a dye, or -1.</summary>
        public static int Of(VbItem item) => item != null && item.id >= VbData.FirstDye && item.id < VbData.FirstDye + 16 ? item.id - VbData.FirstDye : -1;
    }
}
