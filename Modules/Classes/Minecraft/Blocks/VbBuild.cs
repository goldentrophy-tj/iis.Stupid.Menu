/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbBuild.cs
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
    /// <summary>Stairs, slabs, fences, walls and panes. What they are made of is the low four bits of the meta.</summary>
    public static partial class VbData
    {
        public const byte WoodStairs = 57, StoneStairs = 58, WoodSlab = 59, StoneSlab = 60, Fence = 61, Wall = 62, GlassPane = 63, IronBars = 64;
        /// <summary>The first of each has the id of its block, and these are where the others start.</summary>
        private const ushort FirstStairs = 537, FirstSlab = 550, FirstFence = 563, FirstWall = 569, FirstGate = 575;

        static partial void AddBuild()
        {
            byte[] woods = new byte[VbTrees.Kinds], stones = { Shale, Rubble, StoneBricks, MossyStoneBricks, Brick, NetherBricks, EndStoneBricks, QuartzBlock }, walls = { Rubble, StoneBricks, MossyStoneBricks, Brick, EndStoneBricks, NetherBricks };
            string[] woodNames = new string[VbTrees.Kinds], stoneNames = { "Stone", "Cobblestone", "Stone Brick", "Mossy Stone Brick", "Brick", "Nether Brick", "End Stone Brick", "Quartz" };
            for (int i = 0; i < woods.Length; i++)
            {
                woods[i] = VbTrees.Plank(i);
                woodNames[i] = Items[woods[i]].name.Replace(" Planks", "");
            }

            // Item gives the kind its name, and kinds above the last one are drawn as the first
            VbBlock Shape(byte id, ushort first, byte[] kinds, Func<int, string> name, int turns, int made, int costs, bool sticks, float fuel, Func<VbBuild.Faces, int, VbNear, VbPart[]> look)
            {
                bool wood = kinds == woods;
                VbBlock block = Block(id, name(0), wood ? 3f : 2.8f, wood ? VbTool.Axe : VbTool.Pick, VbShape.Model);
                if (wood)
                    Burns(block);
                else
                    Hard(block, 0);
                block.metas = turns * 16;
                block.item = meta => (meta & 15) is int kind && kind > 0 && kind < kinds.Length ? (ushort)(first + kind - 1) : id;
                VbBuild.Faces[] faces = Array.ConvertAll(kinds, kind => new VbBuild.Faces(kind));
                block.look = (meta, near) => look(faces[(meta & 15) < faces.Length ? meta & 15 : 0], meta, near);
                block.face = (meta, side) => faces[(meta & 15) < faces.Length ? meta & 15 : 0].sides[side];
                for (int i = 0; i < kinds.Length; i++)
                {
                    VbItem item = i == 0 ? Items[id] : Thing(block.item(i), name(i));
                    item.places = id;
                    item.meta = (byte)i;
                    item.fuel = fuel;
                    item.tab = "Building Blocks";
                    if (sticks)
                        Make(item.id, made, true, (kinds[i], costs), (Stick, 2));
                    else
                        Make(item.id, made, true, (kinds[i], costs));
                    // Any planks would do for oak otherwise
                    Recipes[Recipes.Count - 1].exact = true;
                }
                return block;
            }
            void Stairs(byte id, ushort first, byte[] kinds, string[] names, float fuel) =>
                Shape(id, first, kinds, i => names[i] + " Stairs", 8, 4, 6, false, fuel, (faces, meta, near) => faces.Stairs(meta, near)).aim = spot => VbWorld.Value(id, spot.turn << 4 | (VbBuild.Upper(spot.side, spot.point) ? 64 : 0));
            Stairs(WoodStairs, FirstStairs, woods, woodNames, Items[Planks].fuel);
            Stairs(StoneStairs, FirstStairs + 6, stones, stoneNames, 0f);

            void Slabs(byte id, ushort first, byte[] kinds, string[] names, float fuel)
            {
                VbBlock slab = Shape(id, first, kinds, i => names[i] + " Slab", 3, 6, 3, false, fuel, (faces, meta, _) => faces.slabs[Math.Min(meta >> 4, 2)]);
                slab.aim = spot => VbWorld.Value(id, VbBuild.Upper(spot.side, spot.point) ? 16 : 0);
                slab.tall = meta => meta >> 4 == 0 ? 0.5f : 1f;
                slab.reach = meta => new Bounds(new Vector3(8f, meta >> 4 == 0 ? 4f : meta >> 4 == 1 ? 12f : 8f, 8f), new Vector3(16f, meta >> 4 < 2 ? 8f : 16f, 16f));
                slab.loot = (_, value, __) => new[] { new VbStack(slab.item(value >> 8), value >> 12 == 2 ? 2 : 1) };
                slab.use = VbBuild.Double;
            }
            Slabs(WoodSlab, FirstSlab, woods, woodNames, Items[Planks].fuel / 2f);
            Slabs(StoneSlab, FirstSlab + 6, stones, stoneNames, 0f);

            VbBlock fence = Shape(Fence, FirstFence, woods, i => woodNames[i] + " Fence", 1, 3, 4, true, Items[Planks].fuel, (faces, meta, near) => faces.fences[VbBuild.Joined(VbWorld.Value(Fence, meta), near)]);
            // The nether brick fence is here because it does not burn either
            VbBlock wall = Shape(Wall, FirstWall, walls, i => i == VbBuild.NetherFence ? "Nether Brick Fence" : Items[walls[i]].name.Replace("Bricks", "Brick") + " Wall", 1, 6, 6, false, 0f, (faces, meta, near) => faces.Wall(meta, near));
            foreach (VbBlock one in new[] { fence, wall, Blocks[FenceGate] })
                one.fence = true;
            fence.joins = wall.joins = true;

            VbBlock gate = Blocks[FenceGate];
            gate.metas = VbTrees.Kinds * 16;
            gate.item = meta => meta >> 4 == 0 || meta >> 4 >= VbTrees.Kinds ? FenceGate : (ushort)(FirstGate + (meta >> 4) - 1);
            Func<int, VbNear, VbPart[]> plain = gate.look;
            VbPart[][] gates = new VbPart[VbTrees.Kinds * 8][];
            for (int i = 0; i < gates.Length; i++)
            {
                int[] tile = { new VbBuild.Faces(woods[i >> 3]).sides[0] };
                gates[i] = Array.ConvertAll(plain(i & 7, null), part => new VbPart(part.from.x, part.from.y, part.from.z, part.to.x, part.to.y, part.to.z, tile) { soft = part.soft, whole = part.whole });
            }
            gate.look = (meta, _) => gates[Math.Min(meta >> 4, VbTrees.Kinds - 1) << 3 | meta & 7];
            gate.face = (meta, _) => gates[Math.Min(meta >> 4, VbTrees.Kinds - 1) << 3][0].tiles[0];
            Recipes.Find(recipe => recipe.makes.id == FenceGate).exact = true;
            for (int i = 1; i < VbTrees.Kinds; i++)
            {
                VbItem item = Thing(gate.item(i << 4), woodNames[i] + " Fence Gate");
                item.places = FenceGate;
                item.meta = (byte)(i << 4);
                item.fuel = Items[Planks].fuel;
                item.tab = Items[FenceGate].tab;
                Make(item.id, 1, true, (Stick, 4), (woods[i], 2));
            }

            void Pane(byte id, string name, float hardness, VbTool tool, int face, int edge, ushort from)
            {
                VbBlock pane = Block(id, name, hardness, tool, VbShape.Model);
                VbPart[][] looks = VbBuild.Panes(face, edge);
                pane.look = (_, near) => looks[VbBuild.Joined(id, near)];
                pane.face = (_, __) => face;
                pane.metas = 1;
                Items[id].tile = face;
                Items[id].tab = "Building Blocks";
                Make(id, 16, true, (from, 6));
            }
            Pane(GlassPane, "Glass Pane", 0.5f, VbTool.None, VbTiles.Glass, VbBuild.PaneEdge, Glass);
            Blocks[GlassPane].drop = 0;
            Pane(IronBars, "Iron Bars", 7.5f, VbTool.Pick, VbBuild.BarsFace, VbBuild.BarsFace, IronBar);
            Hard(Blocks[IronBars], 0);
        }
    }

    public static class VbBuild
    {
        internal const int BarsFace = VbTiles.Mechanics2 + 218, PaneEdge = VbTiles.Mechanics2 + 219;
        internal const int NetherFence = 5;

        /// <summary>If it goes into the upper half of the cell.</summary>
        internal static bool Upper(int side, Vector3 point) => side == 3 || side != 2 && Mathf.Repeat(point.y / VbWorld.Cell, 1f) > 0.5f;

        private static bool IsSlab(byte block) => block == VbData.WoodSlab || block == VbData.StoneSlab;

        /// <summary>If this slab goes into the free half of the one in this cell.</summary>
        internal static bool Fills(Vector3Int cell, VbItem held, bool upper)
        {
            ushort value = VbWorld.Get(cell);
            return held != null && IsSlab(held.places) && VbWorld.Block(value) == held.places && VbWorld.Meta(value) == (held.meta | (upper ? 0 : 16));
        }

        internal static bool Double(VbTouch touch)
        {
            VbItem held = VbData.Item(touch.held);
            return touch.Paid && (Fills(touch.cell, held, true) || Fills(touch.cell, held, false)) && VbWorld.Set(touch.cell, VbWorld.Value(held.places, held.meta | 32));
        }

        #region Joining
        private static bool IsNetherFence(ushort value) => VbWorld.Block(value) == VbData.Wall && (value >> 8 & 15) == NetherFence;

        /// <summary>If a block like me holds on to this one, which is on the side of this turn.</summary>
        private static bool Holds(ushort me, ushort other, int turn)
        {
            byte mine = VbWorld.Block(me), block = VbWorld.Block(other);
            if (block == 0)
                return false;
            bool wall = mine == VbData.Wall && !IsNetherFence(me), thin = mine == VbData.GlassPane || mine == VbData.IronBars;
            int meta = other >> 8 & 127;
            switch (block)
            {
                case VbData.Fence:
                    return mine == VbData.Fence;
                case VbData.Wall:
                    return IsNetherFence(other) ? IsNetherFence(me) : wall || thin;
                case VbData.GlassPane:
                case VbData.IronBars:
                    return wall || thin;
                case VbData.FenceGate:
                    return !thin && (meta & 1) != (turn & 1);
                case VbData.Glass:
                    return true;
                case VbData.WoodSlab:
                case VbData.StoneSlab:
                    return meta >> 4 == 2;
                case VbData.WoodStairs:
                case VbData.StoneStairs:
                    return (meta >> 4 & 3) == (turn ^ 2);
                case VbData.Pumpkin:
                case VbData.CarvedPumpkin:
                case VbData.JackOLantern:
                case VbData.Melon:
                    return false;
            }
            return VbData.Blocks[block]?.Opaque == true;
        }

        private static ushort Beside(VbNear near, int turn) => near(turn == 1 ? 1 : turn == 3 ? -1 : 0, 0, turn == 0 ? 1 : turn == 2 ? -1 : 0);

        /// <summary>A bit for each of the four turns it has a neighbour at.</summary>
        internal static int Joined(ushort me, VbNear near)
        {
            int key = 0;
            for (int turn = 0; turn < 4; turn++)
                if (Holds(me, Beside(near, turn), turn))
                    key |= 1 << turn;
            return key;
        }

        /// <summary>The middle and an arm to each neighbour, for all 16 ways.</summary>
        private static VbPart[][] Arms(VbPart[] middle, params VbPart[] arm)
        {
            VbPart[][] turns = VbPart.Turns(arm), all = new VbPart[16][];
            for (int key = 0; key < 16; key++)
            {
                List<VbPart> parts = new List<VbPart>(middle);
                for (int turn = 0; turn < 4; turn++)
                    if ((key >> turn & 1) != 0)
                        parts.AddRange(turns[turn]);
                all[key] = parts.ToArray();
            }
            return all;
        }

        internal static VbPart[][] Panes(int face, int edge)
        {
            VbPart Thin(float z0, float z1, int back, int front) => new VbPart(7f, 0f, z0, 9f, 16f, z1, face, face, edge, edge, back, front) { clear = true };
            VbPart[][] all = Arms(new VbPart[0], Thin(9f, 16f, edge, -1));
            for (int key = 0; key < 16; key++)
            {
                // The middle shows only the sides where nothing goes on
                VbPart middle = Thin(7f, 9f, 0, 0);
                middle.tiles = new[] { (key & 2) != 0 ? -1 : edge, (key & 8) != 0 ? -1 : edge, edge, edge, (key & 1) != 0 ? -1 : edge, (key & 4) != 0 ? -1 : edge };
                all[key] = new List<VbPart>(all[key]) { middle }.ToArray();
            }
            return all;
        }
        #endregion

        /// <summary>All shapes of one material.</summary>
        internal sealed class Faces
        {
            public readonly int[] sides = new int[6];
            public readonly VbPart[][] slabs, fences;
            private readonly VbPart[][] stairs = new VbPart[40][], walls, tallWalls, straight = new VbPart[4][];

            public Faces(byte block)
            {
                int whole = block == VbData.Planks ? VbTiles.Planks : block == VbData.Shale ? VbTiles.Shale : block == VbData.Rubble ? VbTiles.Rubble : VbTiles.Brick;
                for (int side = 0; side < 6; side++)
                    sides[side] = VbData.Blocks[block].face?.Invoke(0, side) ?? whole;
                VbPart Box(float x0, float y0, float z0, float x1, float y1, float z1) => new VbPart(x0, y0, z0, x1, y1, z1, sides);
                slabs = new[] { new[] { Box(0f, 0f, 0f, 16f, 8f, 16f) }, new[] { Box(0f, 8f, 0f, 16f, 16f, 16f) }, new[] { Box(0f, 0f, 0f, 16f, 16f, 16f) } };
                for (int half = 0; half < 2; half++)
                {
                    float low = half == 0 ? 8f : 0f, flat = half == 0 ? 0f : 8f;
                    VbPart step = Box(0f, flat, 0f, 16f, flat + 8f, 16f);
                    VbPart Top(float x0, float z0, float x1, float z1) => Box(x0, low, z0, x1, low + 8f, z1);
                    // Straight, then the outer corner to the left and the right, then the inner ones
                    VbPart[][] shapes =
                    {
                        new[] { step, Top(0f, 8f, 16f, 16f) },
                        new[] { step, Top(0f, 8f, 8f, 16f) },
                        new[] { step, Top(8f, 8f, 16f, 16f) },
                        new[] { step, Top(0f, 8f, 16f, 16f), Top(0f, 0f, 8f, 8f) },
                        new[] { step, Top(0f, 8f, 16f, 16f), Top(8f, 0f, 16f, 8f) }
                    };
                    for (int shape = 0; shape < 5; shape++)
                        VbPart.Turns(shapes[shape]).CopyTo(stairs, half * 20 + shape * 4);
                }
                fences = Arms(new[] { Box(6f, 0f, 6f, 10f, 16f, 10f) }, Box(7f, 6f, 10f, 9f, 9f, 16f), Box(7f, 12f, 10f, 9f, 15f, 16f));
                walls = Arms(new[] { Box(4f, 0f, 4f, 12f, 16f, 12f) }, Box(5f, 0f, 12f, 11f, 14f, 16f));
                tallWalls = Arms(new[] { Box(4f, 0f, 4f, 12f, 16f, 12f) }, Box(5f, 0f, 12f, 11f, 16f, 16f));
                for (int i = 0; i < 4; i++)
                    straight[i] = VbPart.Turns(Box(5f, 0f, 0f, 11f, i < 2 ? 14f : 16f, 16f))[i & 1];
            }

            public VbPart[] Stairs(int meta, VbNear near)
            {
                int turn = meta >> 4 & 3, half = meta >> 6 & 1, shape = 0;
                int Other(int way)
                {
                    ushort value = Beside(near, way & 3);
                    byte block = VbWorld.Block(value);
                    return (block == VbData.WoodStairs || block == VbData.StoneStairs) && (value >> 14 & 1) == half ? value >> 12 & 3 : -1;
                }
                int front = Other(turn), back = Other(turn + 2);
                if (front >= 0 && ((front ^ turn) & 1) != 0 && Other(front + 2) != turn)
                    shape = front == (turn + 3 & 3) ? 1 : 2;
                else if (back >= 0 && ((back ^ turn) & 1) != 0 && Other(back) != turn)
                    shape = back == (turn + 3 & 3) ? 3 : 4;
                return stairs[half * 20 + shape * 4 + turn];
            }

            public VbPart[] Wall(int meta, VbNear near)
            {
                int key = Joined(VbWorld.Value(VbData.Wall, meta), near);
                if ((meta & 15) == NetherFence)
                    return fences[key];
                ushort above = near(0, 1, 0);
                bool tall = above != 0 && (VbWorld.Block(above) == VbData.Wall || VbData.Blocks[VbWorld.Block(above)]?.Opaque == true);
                if ((key == 5 || key == 10) && (above == 0 || tall))
                    return straight[(key == 5 ? 0 : 1) + (tall ? 2 : 0)];
                return (tall ? tallWalls : walls)[key];
            }
        }
    }
}
