/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbNether.cs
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

using iiMenu.Modules.Classes.Fortnite;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    public static partial class VbData
    {
        public const byte Portal = 97, Netherrack = 98, NetherBricks = 99, Bedrock = 100, Gravel = 101;
        public const ushort NetherBrick = 900, RottenFlesh = 901;

        static partial void AddNether()
        {
            VbPart[] Pane(float x0, float z0, float x1, float z1, params int[] tiles) => new[] { new VbPart(x0, 0f, z0, x1, 16f, z1, tiles) { flows = true, glow = true, soft = true } };
            const int film = VbNether.PortalFilm;
            // The sides of a box go in the order of VbWorld.Sides, and only the two big ones are there
            VbPart[][] panes = { Pane(0f, 6f, 16f, 10f, -1, -1, -1, -1, film, film), Pane(6f, 0f, 10f, 16f, film, film, -1, -1, -1, -1) };
            VbBlock portal = Block(Portal, "Nether Portal", -1f, VbTool.None, VbShape.Model);
            Items.Remove(Portal);
            portal.drop = 0;
            portal.metas = 2;
            portal.light = 11;
            portal.passes = true;
            portal.look = (meta, _) => panes[meta & 1];
            portal.face = (_, __) => film;
            portal.stays = VbNether.Stays;
            portal.use = touch => VbNether.Open(touch.cell);

            Hard(Block(Netherrack, "Netherrack", 0.6f, VbTool.Pick), 0).face = (_, __) => VbNether.Rack;
            Items[Netherrack].tab = "Natural Blocks";
            Hard(Block(NetherBricks, "Nether Bricks", 3f, VbTool.Pick), 0).face = (_, __) => VbNether.Bricks;
            Block(Bedrock, "Bedrock", -1f, VbTool.None).face = (_, __) => VbNether.Hardest;
            Items[Bedrock].tab = "Natural Blocks";

            VbBlock gravel = Block(Gravel, "Gravel", 0.9f, VbTool.Spade);
            gravel.falls = true;
            gravel.face = (_, __) => VbNether.Pebbles;
            gravel.loot = (_, __, ___) => new[] { new VbStack(VbOres.Dice.Next(10) == 0 ? Flint : Gravel) };
            Items[Gravel].tab = "Natural Blocks";

            Thing(NetherBrick, "Nether Brick").tile = VbNether.BrickItem;
            Items[Netherrack].cooked = NetherBrick;
            Make(NetherBricks, 1, false, (NetherBrick, 4));
            VbItem flesh = Thing(RottenFlesh, "Rotten Flesh");
            flesh.tile = VbNether.FleshItem;
            flesh.food = 4;
            // There is no lava under the maps, and without it nobody gets obsidian for the first portal
            Make(MagmaBucket, 1, true, (Bucket, 1), (Rubble, 8), (Ember, 1));

            Items[FlintAndSteel].ask = (cell, map) => !map && VbNether.Find(cell, -1) != null ? VbAsk.Wears : VbAsk.No;
            Items[FlintAndSteel].use = touch => VbNether.Ignite(touch.cell, touch.side);
        }
    }

    /// <summary>The Nether and the portals to it.</summary>
    internal sealed class VbNether : VbRealm
    {
        internal const int PortalFilm = VbTiles.Nether + 0, Rack = VbTiles.Nether + 1, Bricks = VbTiles.Nether + 2, Hardest = VbTiles.Nether + 3, BrickItem = VbTiles.Nether + 4, FleshItem = VbTiles.Nether + 5, Pebbles = VbTiles.Nether + 6;
        /// <summary>The top of the lava, and where you walk on the bridges, both counted from the floor of the box.</summary>
        internal const int Sea = 31, Deck = 50;
        private const int Margin = 24, Arm = 64, LinkReach = 16;

        public static VbNether It => (VbNether)All[0];

        public VbNether() : base("The Nether", new Vector3Int(1536, 512, 1536), new Vector3Int(1792, 640, 1792))
        {
            Sky = new Color(0.055f, 0.008f, 0.008f);
            Light = new Color(0.38f, 0.27f, 0.25f);
        }

        #region What it is made of
        public override ushort At(int x, int y, int z)
        {
            int up = y - Low.y, wall = Math.Min(Math.Min(x - Low.x, High.x - 1 - x), Math.Min(Math.Min(up, High.y - 1 - y), Math.Min(z - Low.z, High.z - 1 - z)));
            if (wall < 4 && wall <= (Hash(x, y, z, 1) & 3))
                return VbData.Bedrock;
            bool rock = wall < 4 || Rock(x, y, z, up);
            if (Fort(x, y, z, up, rock, out ushort built))
                return built;
            if (!rock)
                return up <= Sea ? VbData.Magma : Glows(x, y, z) ? VbData.Glowcap : (ushort)0;
            if (up >= 8 && up < 24 && Blob(x, y, z, 2, 240, 2, 1))
                return VbData.AncientDebris;
            if (Blob(x, y, z, 3, 320, 3, 2))
                return VbData.QuartzOre;
            if (Blob(x, y, z, 4, 170, 3, 2))
                return VbData.NetherGoldOre;
            if (up < 90 && up > 24)
            {

                int region = Noise(x, 0, z, 6, 6, 5);
                bool soul = region > 580, shore = up < Sea + 5 && Noise(x, 0, z, 4, 4, 6) > 600;
                if (soul || shore)
                    for (int i = 1; i <= 3; i++)
                        if (!Rock(x, y + i, z, up + i))
                            return soul ? VbData.SoulSand : VbData.Gravel;
            }
            return VbData.Netherrack;
        }

        /// <summary>Caves in the middle, more rock towards every wall.</summary>
        private bool Rock(int x, int y, int z, int up)
        {
            int side = Math.Min(Math.Min(x - Low.x, High.x - 1 - x), Math.Min(z - Low.z, High.z - 1 - z));
            int more = up < 14 ? (14 - up) * 25 - 50 : up > 96 ? (up - 96) * 14 - 60 : -60;
            if (side < 12)
                more += (12 - side) * 45;
            return Noise(x, y, z, 5, 4, 7) * 4 + Noise(x, y, z, 4, 3, 8) * 3 + Noise(x, y, z, 2, 2, 9) + more * 8 > 4096;
        }

        /// <summary>One vein in some of the cubes of 8 cells.</summary>
        private static bool Blob(int x, int y, int z, int salt, int chance, int wide, int parts)
        {
            uint hash = Hash(x >> 3, y >> 3, z >> 3, salt);
            if ((hash & 1023) >= chance)
                return false;
            int dx = (x & 7) - 2 - (int)(hash >> 10 & 3), dy = (y & 7) - 2 - (int)(hash >> 12 & 3), dz = (z & 7) - 2 - (int)(hash >> 14 & 3);
            return dx * dx + dy * dy + dz * dz < wide && Hash(x, y, z, salt) % 3 < parts;
        }

        /// <summary>Clusters that hang from the ceiling, one in half of the cubes of 16 cells.</summary>
        private bool Glows(int x, int y, int z)
        {
            uint hash = Hash(x >> 4, y >> 4, z >> 4, 10);
            int cx = (x & ~15) + 4 + (int)(hash >> 2 & 7), cz = (z & ~15) + 4 + (int)(hash >> 5 & 7), off = Math.Abs(x - cx) + Math.Abs(z - cz);
            if ((hash & 1) == 0 || off > 3)
                return false;
            int from = y & ~15;
            for (int top = from + 15; top >= from; top--)
                if (Rock(cx, top + 1, cz, top + 1 - Low.y) && !Rock(cx, top, cz, top - Low.y))
                {
                    int down = top - y;
                    return down >= -1 && top - Low.y > Sea + 12 && off + Math.Max(0, down) <= 1 + Hash(x, y, z, 11) % 4;
                }
            return false;
        }

        /// <summary>Where the two bridges cross.</summary>
        internal Vector3Int Middle => new Vector3Int(Low.x + 96 + (int)(Hash(1, 0, 0, 12) & 63), Low.y + Deck, Low.z + 96 + (int)(Hash(2, 0, 0, 12) & 63));

        /// <summary>Two bridges on pillars that cross, with a place for blazes at two of the ends and a room with nether wart at the others.</summary>
        private bool Fort(int x, int y, int z, int up, bool rock, out ushort built)
        {
            built = 0;
            Vector3Int middle = Middle;
            int dx = x - middle.x, dz = z - middle.z, ax = Math.Abs(dx), az = Math.Abs(dz);
            if (ax > Arm + 5 || az > Arm + 5 || ax > 5 && az > 5 || up > Deck + 7)
                return false;
            bool blazes = ax >= Arm - 5 && az <= 5, garden = az >= Arm - 5 && ax <= 5;
            if (blazes || garden)
            {
                int at = Math.Max(blazes ? Math.Abs(ax - Arm) : Math.Abs(az - Arm), blazes ? az : ax), across = blazes ? az : ax;
                bool door = across <= 1 && (blazes ? ax : az) < Arm;
                if (up == Deck)
                    built = garden && at <= 2 ? VbData.SoulSand : VbData.NetherBricks;
                else if (up < Deck)
                    return at <= 2 && Pillar(rock, out built);
                else if (blazes)
                    built = up == Deck + 1 && at == 5 && !door || up <= Deck + 4 && at == 5 && across == 5 && ax != Arm ? VbData.NetherBricks : (ushort)0;
                else if (at == 5 || up == Deck + 7)
                    built = door && up <= Deck + 4 ? (ushort)0 : VbData.NetherBricks;
                else if (up == Deck + 6 && at == 0)
                    built = VbData.Glowcap;
                else if (up == Deck + 1 && at <= 2)
                    built = VbWorld.Value(VbData.WartCrop, (int)(Hash(x, y, z, 13) & 3));
                return true;
            }
            int edge = Math.Min(ax, az), along = Math.Max(ax, az);
            if (edge > 3)
                return false;
            // Around both bridges at the crossing
            if (up < Deck)
                return (along & 15) <= 1 && edge <= 1 && Pillar(rock, out built);
            if (up == Deck)
                built = edge <= 2 ? VbData.NetherBricks : (ushort)0;
            else if (edge == 2 && along > 2)
                built = up == Deck + 1 ? VbData.NetherBricks : (ushort)0;
            else if (edge == 3 || up > Deck + 5)
                // Through rock it is a tunnel
                built = rock && along > 3 && up <= Deck + 6 ? VbData.NetherBricks : (ushort)0;
            return edge <= 2 && up <= Deck + 5 || built != 0;
        }

        /// <summary>A place over the bridges, and if it is where the blazes are.</summary>
        internal Vector3 OnBridge(System.Random dice)
        {
            bool end = dice.Next(3) == 0;
            int along = end ? (Arm + dice.Next(-4, 5)) * (dice.Next(2) * 2 - 1) : dice.Next(-Arm - 4, Arm + 5), across = dice.Next(-1, 2);
            return VbWorld.Middle(Middle + (end || dice.Next(2) == 0 ? new Vector3Int(along, 2, across) : new Vector3Int(across, 2, along)));
        }

        internal bool Burns(Vector3 at)
        {
            Vector3Int off = VbWorld.CellAt(at) - Middle;
            return Math.Abs(off.x) >= Arm - 5 && Math.Abs(off.z) <= 5;
        }

        private static bool Pillar(bool rock, out ushort built)
        {
            built = VbData.NetherBricks;
            return !rock;
        }
        #endregion

        #region Portals
        private const int Most = 21;

        internal struct Frame
        {
            /// <summary>The lowest free cell on the side of -x or -z. Along is 0 for x and 1 for z.</summary>
            public Vector3Int from;
            public int along, wide, tall;
            public Vector3Int Way => along == 0 ? Vector3Int.right : new Vector3Int(0, 0, 1);
        }

        private static bool Is(Vector3Int cell, byte block) => VbWorld.Block(VbWorld.Get(cell)) == block;
        private static bool Free(Vector3Int cell) => (VbWorld.Get(cell) == 0 || Is(cell, VbData.Fire)) && !VbWorld.MapSolid(cell);

        /// <summary>The frame around this free cell that could be lit. The corners do not have to be there.</summary>
        internal static Frame? FrameAt(Vector3Int cell, int along)
        {
            Frame frame = new Frame { along = along };
            Vector3Int way = frame.Way;
            if (!Free(cell))
                return null;
            for (int i = 0; i < Most && Free(cell + Vector3Int.down); i++)
                cell += Vector3Int.down;
            for (int i = 0; i < Most && Free(cell - way); i++)
                cell -= way;
            frame.from = cell;
            while (frame.wide <= Most && Free(cell + way * frame.wide))
                frame.wide++;
            while (frame.tall <= Most && Free(cell + Vector3Int.up * frame.tall))
                frame.tall++;
            if (frame.wide < 2 || frame.wide > Most || frame.tall < 3 || frame.tall > Most)
                return null;
            for (int x = -1; x <= frame.wide; x++)
                for (int y = -1; y <= frame.tall; y++)
                {
                    Vector3Int at = cell + way * x + Vector3Int.up * y;
                    bool side = x < 0 || x == frame.wide, end = y < 0 || y == frame.tall;
                    if (!(side && end) && (side || end ? !Is(at, VbData.Obsidian) : !Free(at)))
                        return null;
                }
            return frame;
        }

        /// <summary>The frame that this piece of obsidian is a part of. Side is what you point at, or -1.</summary>
        internal static Frame? Find(Vector3Int cell, int side)
        {
            if (!Is(cell, VbData.Obsidian) || VbRealm.Of(cell) is VbRealm realm && !(realm is VbNether))
                return null;
            for (int i = -1; i < VbWorld.Sides.Length; i++)
            {
                int to = i < 0 ? side : i;
                for (int along = 0; to >= 0 && to < VbWorld.Sides.Length && along < 2; along++)
                    if (FrameAt(cell + VbWorld.Sides[to], along) is Frame frame)
                        return frame;
            }
            return null;
        }

        internal static bool Ignite(Vector3Int cell, int side)
        {
            if (!(Find(cell, side) is Frame frame))
                return false;
            Fill(frame);
            VbSounds.Play("flint", VbWorld.Middle(cell), 0.7f);
            return true;
        }

        private static void Fill(Frame frame)
        {
            for (int x = 0; x < frame.wide; x++)
                for (int y = 0; y < frame.tall; y++)
                    VbWorld.Set(frame.from + frame.Way * x + Vector3Int.up * y, VbWorld.Value(VbData.Portal, frame.along));
        }

        internal static bool Stays(Vector3Int cell, ushort value)
        {
            Vector3Int way = (VbWorld.Meta(value) & 1) == 0 ? Vector3Int.right : new Vector3Int(0, 0, 1);
            bool Holds(Vector3Int at) => VbWorld.Get(at) == value || Is(at, VbData.Obsidian);
            return Holds(cell + Vector3Int.up) && Holds(cell + Vector3Int.down) && Holds(cell + way) && Holds(cell - way);
        }

        /// <summary>Where you come out: 8 steps on the map are one here, and it starts over at the end.</summary>
        internal Vector3Int To(Vector3Int map)
        {
            static int Wrap(int at, int size) => ((at >> 3) % size + size) % size;
            return new Vector3Int(Low.x + Margin + Wrap(map.x, High.x - Low.x - Margin * 2), Low.y + 64, Low.z + Margin + Wrap(map.z, High.z - Low.z - Margin * 2));
        }

        /// <summary>The bottom cell of the portal on the other side that belongs to this one.</summary>
        internal Vector3Int? Linked(Vector3Int portal)
        {
            bool back = Has(portal);
            Vector3Int goal = back ? portal : To(portal);
            Vector3Int? best = null;
            long least = long.MaxValue;
            foreach (VbChunk chunk in VbWorld.Chunks.Values)
                for (int i = 0; chunk.filled > 0 && i < VbChunk.Cells; i++)
                {
                    if ((byte)chunk.cells[i] != VbData.Portal)
                        continue;
                    Vector3Int cell = chunk.CellOf(i);
                    if (back ? VbRealm.Of(cell) != null : !Has(cell))
                        continue;
                    Vector3Int off = (back ? To(cell) : cell) - goal;
                    if (Math.Max(Math.Abs(off.x), Math.Abs(off.z)) > LinkReach || Is(cell + Vector3Int.down, VbData.Portal))
                        continue;
                    // Two on the map that end at the same place here: the one that is higher up or further along must not change who wins
                    long away = ((long)(off.x * off.x + off.z * off.z) << 12) + Math.Abs(back ? 0 : off.y);
                    if (away < least || away == least && Before(cell, best.Value))
                        (least, best) = (away, cell);
                }
            return best;
        }

        private static bool Before(Vector3Int one, Vector3Int two) => one.y != two.y ? one.y < two.y : one.x != two.x ? one.x < two.x : one.z < two.z;

        /// <summary>Only for the host: makes the portal on this side if there is none for that one.</summary>
        internal static bool Open(Vector3Int portal)
        {
            if (!Is(portal, VbData.Portal) || VbRealm.Of(portal) != null)
                return false;
            if (It.Linked(portal) == null)
                It.Build(It.To(portal));
            return true;
        }

        private void Build(Vector3Int goal)
        {
            Vector3Int at = Spot(goal) ?? goal;
            for (int x = -1; x <= 2; x++)
                for (int y = -1; y <= 3; y++)
                    for (int z = -1; z <= 1; z++)
                    {
                        bool side = x < 0 || x > 1, end = y < 0 || y > 2;
                        Vector3Int cell = at + new Vector3Int(x, y, z);
                        if (z == 0 ? side || end : y < 0 && !VbWorld.Solid(cell))
                            VbWorld.Set(cell, VbData.Obsidian);
                        else if (y >= 0 && (z != 0 || !side && !end))
                            VbWorld.Set(cell, 0);
                    }
            Fill(new Frame { from = at, wide = 2, tall = 3 });
        }

        /// <summary>The nearest floor with room for a portal and for who comes out of it.</summary>
        private Vector3Int? Spot(Vector3Int goal)
        {
            for (int far = 0; far <= LinkReach - 2; far++)
                for (int x = -far; x <= far; x++)
                    for (int z = -far; z <= far; z += Math.Abs(x) == far ? 1 : far * 2)
                        for (int y = Low.y + Sea + 3; y < High.y - 20; y++)
                            if (Room(new Vector3Int(goal.x + x, y, goal.z + z)))
                                return new Vector3Int(goal.x + x, y, goal.z + z);
            return null;
        }

        private static bool Room(Vector3Int at)
        {
            if (!VbWorld.Solid(at + Vector3Int.down) || VbWorld.Get(at) != 0)
                return false;
            for (int x = -1; x <= 2; x++)
                for (int z = -1; z <= 1; z++)
                {
                    if (!VbWorld.Solid(at + new Vector3Int(x, -1, z)))
                        return false;
                    for (int y = 0; y <= 3; y++)
                        if (VbWorld.Get(at + new Vector3Int(x, y, z)) != 0)
                            return false;
                }
            return true;
        }
        #endregion
    }
}
