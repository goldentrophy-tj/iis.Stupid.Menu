/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbShapes.cs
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
    /// <summary>The blocks from the start that are not a whole cube.</summary>
    public static partial class VbData
    {
        static partial void AddShapes()
        {
            VbPart[][] closed = Chests(VbTiles.CrateSide, VbTiles.CrateTop, VbTiles.CrateIn, VbTiles.Latch, 0f), open = Chests(VbTiles.CrateSide, VbTiles.CrateTop, VbTiles.CrateIn, VbTiles.Latch, 80f);
            Blocks[Crate].look = (meta, _) => ((meta & 4) != 0 ? open : closed)[meta & 3];
            Blocks[Crate].high = 0.875f;

            const int leg = VbTiles.BedLeg, under = VbTiles.BedUnder;
            Vector4 all = new Vector4(0f, 0f, 3f, 3f), along = new Vector4(16f, 7f, 0f, 13f);
            VbPart Leg(float x, float z) => new VbPart(x, 0f, z, x + 3f, 3f, z + 3f, leg) { uv = new[] { all, all, all, all, all, all } };
            VbPart[] Bed(int cover, int edge, int end, float z) => new[]
            {
                new VbPart(0f, 3f, 0f, 16f, 9f, 16f, edge, edge, cover, under, z > 8f ? end : -1, z > 8f ? -1 : end) { uv = new[] { default, along, default, default, default, default } },
                Leg(0f, z),
                Leg(13f, z)
            };
            VbPart[][] foot = VbPart.Turns(Bed(VbTiles.BedFootTop, VbTiles.BedFootSide, VbTiles.BedFootEnd, 0f)), pillow = VbPart.Turns(Bed(VbTiles.BedTop, VbTiles.BedSide, VbTiles.BedHeadEnd, 13f));
            Blocks[Bedroll].look = (meta, _) => ((meta & 8) != 0 ? pillow : foot)[meta & 3];
        }

        private static VbPart[][] Chests(int side, int top, int inside, int latch, float open)
        {
            // The bottom ten rows of the picture are the box, the five above them the lid
            Vector4 lid = new Vector4(1f, 1f, 15f, 6f);
            VbPart Part(VbPart part)
            {
                part.pivot = new Vector3(8f, 9f, 15f);
                part.turn = open == 0f ? Quaternion.identity : VbPart.Euler(open, 0f, 0f);
                return part;
            }
            return VbPart.Turns(
                new VbPart(1f, 0f, 1f, 15f, 10f, 15f, side, side, inside, top, side, side),
                Part(new VbPart(1f, 9f, 1f, 15f, 14f, 15f, side, side, top, inside, side, side) { uv = new[] { lid, lid, default, default, lid, lid } }),
                Part(new VbPart(7f, 7f, 0f, 9f, 11f, 1f, latch)));
        }
    }
}
