/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Ground/VbPit.cs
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
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Ground
{
    /// <summary>The dug cells of one chunk as everyone else sees them. Never changed, only replaced.</summary>
    internal sealed class VbHole
    {
        public ulong[] dug;
        /// <summary>For each side of a dug cell: bits 0 to 5 for what light comes through, 6 to 11 for what is mostly ground.</summary>
        public ushort[] opens;
        /// <summary>Sky in the low 4 bits, warm light above it, like the blocks have it.</summary>
        public byte[] light;
        public bool Dug(int index) => (dug[index >> 6] >> (index & 63) & 1) != 0;
    }

    /// <summary>The dug cells of the map and the block faces around them. It never touches Unity's objects, so it runs on other threads. The cost of a change depends on what is around it, not on how much was dug.</summary>
    public sealed class VbPit
    {
        /// <summary>A part of one side of a cell. Between its two u it goes from the line low to the line high.</summary>
        public struct Piece
        {
            public Vector3Int cell;
            public byte side, block;
            public Vector2 u;
            /// <summary>Low at both u, then high at both u.</summary>
            public Vector4 v;
            /// <summary>How much further it is drawn where it ends at the surface of the map: at v like above, and at both u.</summary>
            public Vector4 lips;
            public Vector2 ends;
        }

        private struct Line
        {
            public float u1, v1, u2, v2;
            public float At(float u) => u2 - u1 < 1e-7f ? v1 : v1 + (v2 - v1) * Mathf.Clamp01((u - u1) / (u2 - u1));
        }

        /// <summary>The dug cells of one chunk.</summary>
        internal sealed class Pocket
        {
            public readonly Vector3Int at;
            public readonly Piece[][] faces = new Piece[VbChunk.Cells][];
            public VbHole hole = new VbHole { dug = new ulong[VbChunk.Cells / 64], opens = new ushort[VbChunk.Cells], light = new byte[VbChunk.Cells] };
            /// <summary>The light that comes from outside of the hole or from a lamp, before it spreads.</summary>
            public readonly byte[] seeds = new byte[VbChunk.Cells];
            public int count;
            /// <summary>What was shown last, while it is being changed.</summary>
            public VbHole before;
            /// <summary>The cells whose faces are to be made.</summary>
            public readonly ulong[] anew = new ulong[VbChunk.Cells / 64];
            public bool marked;

            public Pocket(Vector3Int at)
            {
                this.at = at;
                before = hole;
            }

            public bool Dug(int index) => hole.Dug(index);
            public Vector3Int CellOf(int index) => at * VbChunk.Size + new Vector3Int(index & 15, index >> 4 & 15, index >> 8);
        }

        /// <summary>What is known of the ground itself in one chunk, 0 where nobody asked yet. Two threads may work out the same thing, and get the same.</summary>
        private sealed class Rock
        {
            public readonly byte[] blocks = new byte[VbChunk.Cells], covers = new byte[VbChunk.Cells], skies = new byte[VbChunk.Cells], solid = new byte[VbChunk.Cells];
        }

        private const int MostLines = 160;
        public readonly VbShell shell;
        internal readonly Dictionary<Vector3Int, Pocket> pockets = new Dictionary<Vector3Int, Pocket>();
        private readonly ConcurrentDictionary<Vector3Int, Rock> rocks;
        private readonly Mate[] mates = new Mate[VbCrew.Size];

        public int Count { get; private set; }

        public VbPit(VbShell shell) : this(shell, new ConcurrentDictionary<Vector3Int, Rock>()) { }

        private VbPit(VbShell shell, ConcurrentDictionary<Vector3Int, Rock> rocks)
        {
            this.shell = shell;
            this.rocks = rocks;
            for (int i = 0; i < mates.Length; i++)
                mates[i] = new Mate(this, i == 0 ? shell : shell.Twin());
        }

        /// <summary>The same map without any holes.</summary>
        public VbPit Whole() => new VbPit(shell, rocks) { Known = Known };

        /// <summary>What the thread with this number works with.</summary>
        internal Mate Of(int who) => mates[who];

        /// <summary>The faces of this dug cell.</summary>
        public Piece[] Faces(Vector3Int cell) => pockets.TryGetValue(VbWorld.ChunkOf(cell), out Pocket pocket) ? pocket.faces[VbChunk.Index(cell)] : null;

        public bool Dug(Vector3Int cell) => pockets.TryGetValue(VbWorld.ChunkOf(cell), out Pocket pocket) && pocket.Dug(VbChunk.Index(cell));

        /// <summary>What the map is made of in this cell. 0 when it is so far behind everything that only a hole next to it makes it ground. Only ask for cells that are known to be ground, or have a surface in them.</summary>
        public byte BlockOf(Vector3Int cell) => mates[0].BlockOf(cell);
        public Vector3[] Cover(Vector3Int cell) => mates[0].Cover(cell);

        public static float Edge(int cell, bool high) => high ? (cell + 1) * VbWorld.Cell + VbCutter.More : cell * VbWorld.Cell - VbCutter.More;

        /// <summary>The corners of a piece, clockwise when you look at it from the dug cell. More makes it a bit bigger at the sides of the cell, lips makes it end where the map is drawn.</summary>
        public static void Corners(Piece piece, float more, bool lips, out Vector3 a, out Vector3 b, out Vector3 c, out Vector3 d)
        {
            int axis = piece.side >> 1;
            float plane = Edge(piece.cell[axis], (piece.side & 1) == 0);
            float u0 = piece.u.x - Mathf.Max(more, lips ? piece.ends.x : 0f), u1 = piece.u.y + Mathf.Max(more, lips ? piece.ends.y : 0f);
            a = At(u0, piece.v.x - Mathf.Max(more, lips ? piece.lips.x : 0f));
            b = At(u0, piece.v.z + Mathf.Max(more, lips ? piece.lips.z : 0f));
            c = At(u1, piece.v.w + Mathf.Max(more, lips ? piece.lips.w : 0f));
            d = At(u1, piece.v.y - Mathf.Max(more, lips ? piece.lips.y : 0f));
            if ((piece.side & 1) != 0)
                (b, d) = (d, b);

            Vector3 At(float u, float v)
            {
                Vector3 point = default;
                point[axis] = plane;
                point[(axis + 1) % 3] = u;
                point[(axis + 2) % 3] = v;
                return point;
            }
        }

        internal static bool Touches(Vector3 a, Vector3 b, Vector3 c, Vector3 min, Vector3 max)
        {
            if (a.x > max.x && b.x > max.x && c.x > max.x || a.x < min.x && b.x < min.x && c.x < min.x || a.y > max.y && b.y > max.y && c.y > max.y
                || a.y < min.y && b.y < min.y && c.y < min.y || a.z > max.z && b.z > max.z && c.z > max.z || a.z < min.z && b.z < min.z && c.z < min.z)
                return false;
            Vector3 normal = Vector3.Cross(b - a, c - a), half = (max - min) * 0.5f;
            return Mathf.Abs(Vector3.Dot(normal, (min + max) * 0.5f - a)) <= Mathf.Abs(normal.x) * half.x + Mathf.Abs(normal.y) * half.y + Mathf.Abs(normal.z) * half.z + 1e-6f;
        }
        /// <summary>The line on which a triangle goes through a plane.</summary>
        internal static bool Cross(Vector3 a, Vector3 b, Vector3 c, int axis, float plane, out Vector3 p, out Vector3 q)
        {
            bool overA = a[axis] >= plane, overB = b[axis] >= plane, overC = c[axis] >= plane;
            if (overA == overB && overB == overC)
                p = q = default;
            else if (overA == overB)
                (p, q) = (Meet(a, c), Meet(b, c));
            else if (overB == overC)
                (p, q) = (Meet(a, b), Meet(a, c));
            else
                (p, q) = (Meet(a, b), Meet(b, c));
            return overA != overB || overB != overC;

            Vector3 Meet(Vector3 from, Vector3 to) => VbCutter.Meet(new VbCutter.Corner { at = from }, new VbCutter.Corner { at = to }, axis, plane).at;
        }

        #region Digging
        /// <summary>The pockets that change, until everything about them is worked out.</summary>
        internal readonly List<Pocket> changing = new List<Pocket>();
        private readonly List<Pocket> marked = new List<Pocket>();

        /// <summary>Digs cells, fills cells again and works out the faces that change. What is drawn of the map is in skins.</summary>
        internal void Change(List<Vector3Int> dig, List<Vector3Int> fill, List<VbSkin> skins)
        {
            Mark(dig, fill);
            Build(skins);
        }

        internal void Mark(List<Vector3Int> dig, List<Vector3Int> fill)
        {
            Turn(dig, true);
            Turn(fill, false);

            void Turn(List<Vector3Int> cells, bool now)
            {
                Pocket pocket = null;
                foreach (Vector3Int cell in cells)
                {
                    Vector3Int at = VbWorld.ChunkOf(cell);
                    if (pocket == null || pocket.at != at)
                        pocket = Open(at);
                    int index = VbChunk.Index(cell);
                    if (pocket.Dug(index) == now)
                        continue;
                    Own(pocket);
                    pocket.hole.dug[index >> 6] ^= 1ul << (index & 63);
                    pocket.count += now ? 1 : -1;
                    Count += now ? 1 : -1;
                    if (!now)
                    {
                        pocket.faces[index] = null;
                        pocket.hole.opens[index] = 0;
                    }
                    for (int z = -1; z <= 1; z++)
                        for (int y = -1; y <= 1; y++)
                            for (int x = -1; x <= 1; x++)
                                Anew(pocket, (cell.x & 15) + x, (cell.y & 15) + y, (cell.z & 15) + z);
                }
            }
        }

        private void Anew(Pocket pocket, int x, int y, int z)
        {
            if (((x | y | z) & ~15) != 0)
            {
                if (!pockets.TryGetValue(pocket.at + new Vector3Int(x >> 4, y >> 4, z >> 4), out pocket))
                    return;
                (x, y, z) = (x & 15, y & 15, z & 15);
            }
            if (!pocket.marked)
            {
                pocket.marked = true;
                marked.Add(pocket);
                Own(pocket);
            }
            pocket.anew[y >> 2 | z << 2] |= 1ul << (x | (y & 3) << 4);
        }

        /// <summary>All faces of this chunk are made again, for when more of the map was loaded.</summary>
        internal void Again(Vector3Int chunk)
        {
            if (!pockets.TryGetValue(chunk, out Pocket pocket))
                return;
            Anew(pocket, 0, 0, 0);
            pocket.anew.AsSpan().Fill(ulong.MaxValue);
        }

        private Pocket Open(Vector3Int at)
        {
            if (!pockets.TryGetValue(at, out Pocket pocket))
                pockets[at] = pocket = new Pocket(at);
            return pocket;
        }

        private void Own(Pocket pocket)
        {
            if (pocket.before != pocket.hole)
                return;
            pocket.hole = new VbHole { dug = (ulong[])pocket.hole.dug.Clone(), opens = (ushort[])pocket.hole.opens.Clone(), light = (byte[])pocket.hole.light.Clone() };
            changing.Add(pocket);
        }

        internal void Build(List<VbSkin> skins)
        {
            foreach (Mate mate in mates)
                mate.Fresh();
            List<(Pocket pocket, int index)> work = new List<(Pocket, int)>();
            foreach (Pocket pocket in marked)
                for (int i = 0; i < VbChunk.Cells; i++)
                    if ((pocket.anew[i >> 6] & pocket.hole.dug[i >> 6]) == 0)
                        i |= 63;
                    else if ((pocket.anew[i >> 6] & pocket.hole.dug[i >> 6] & 1ul << (i & 63)) != 0)
                        work.Add((pocket, i));
            VbCrew.Each((work.Count + 7) / 8, (part, who) =>
            {
                for (int i = part * 8, end = Math.Min(work.Count, i + 8); i < end; i++)
                {
                    mates[who].Look(work[i].pocket.at, skins);
                    mates[who].Build(work[i].pocket, work[i].index);
                }
            });
        }

        /// <summary>The dug cells in this box.</summary>
        internal List<Vector3Int> In(Bounds box)
        {
            List<Vector3Int> cells = new List<Vector3Int>();
            foreach (Pocket pocket in pockets.Values)
                if (pocket.count > 0 && Around(pocket.at, VbCutter.More).Intersects(box))
                    for (int i = 0; i < VbChunk.Cells; i++)
                        if (pocket.hole.dug[i >> 6] == 0)
                            i |= 63;
                        else if (pocket.Dug(i))
                            cells.Add(pocket.CellOf(i));
            return cells;
        }

        /// <summary>The space of a chunk and a bit more.</summary>
        internal static Bounds Around(Vector3Int chunk, float more) => new Bounds(((Vector3)chunk + Vector3.one * 0.5f) * (VbChunk.Size * VbWorld.Cell), Vector3.one * (VbChunk.Size * VbWorld.Cell + more * 2f));

        /// <summary>After the map around here became another one.</summary>
        internal void Forget(Vector3 min, Vector3 max)
        {
            foreach (KeyValuePair<Vector3Int, Rock> rock in rocks)
            {
                Vector3 low = (Vector3)(rock.Key * VbChunk.Size) * VbWorld.Cell, high = low + Vector3.one * (VbChunk.Size * VbWorld.Cell);
                if (low.x < max.x + VbShell.Reach && low.y < max.y + VbShell.Deep && low.z < max.z + VbShell.Reach && high.x > min.x - VbShell.Reach && high.y > min.y - VbShell.Reach && high.z > min.z - VbShell.Reach)
                    rocks.TryRemove(rock.Key, out _);
            }
        }
        #endregion

        #region Light
        /// <summary>Chunks where the light of the map is known. There it says itself how dark it is at the surface.</summary>
        public Func<Vector3Int, bool> Known = _ => false;
        /// <summary>The blocks that players put into a chunk, or null.</summary>
        public Func<Vector3Int, VbChunk> Placed = _ => null;

        private readonly List<(Pocket pocket, int index)> queue = new List<(Pocket, int)>();
        private readonly List<(Pocket pocket, int index, int level)> dimmed = new List<(Pocket, int, int)>();
        private readonly List<(Pocket pocket, int index)> ask = new List<(Pocket, int)>();

        /// <summary>Spreads the light anew around the cells that were built, those where a block changed and the chunks that got to know their own light.</summary>
        internal void Shine(ICollection<Vector3Int> blocks, ICollection<Vector3Int> skies)
        {
            ask.Clear();
            foreach (Mate mate in mates)
                mate.Fresh();
            foreach (Pocket pocket in marked)
            {
                for (int i = 0; i < VbChunk.Cells; i++)
                    if (pocket.anew[i >> 6] == 0)
                        i |= 63;
                    else if ((pocket.anew[i >> 6] >> (i & 63) & 1) != 0)
                        Ask(pocket, i);
                Array.Clear(pocket.anew, 0, pocket.anew.Length);
                pocket.marked = false;
            }
            marked.Clear();
            foreach (Vector3Int cell in blocks)
            {
                Change(cell);
                foreach (Vector3Int side in VbWorld.Sides)
                    Change(cell + side);
            }
            HashSet<Pocket> around = new HashSet<Pocket>();
            foreach (Vector3Int chunk in skies)
            {
                Near(chunk);
                foreach (Vector3Int side in VbWorld.Sides)
                    Near(chunk + side);
            }
            foreach (Pocket pocket in around)
                for (int i = 0; i < VbChunk.Cells; i++)
                    if ((pocket.hole.opens[i] & 63) != 0)
                        ask.Add((pocket, i));
            byte[] seeds = new byte[ask.Count];
            VbCrew.Each((ask.Count + 255) / 256, (part, who) =>
            {
                for (int i = part * 256, end = Math.Min(ask.Count, i + 256); i < end; i++)
                    seeds[i] = mates[who].Seed(ask[i].pocket, ask[i].index);
            });
            Spread(0, seeds);
            Spread(4, seeds);

            void Ask(Pocket pocket, int index)
            {
                if (pocket.Dug(index) || pocket.hole.light[index] != 0)
                    ask.Add((pocket, index));
            }
            void Change(Vector3Int cell)
            {
                if (pockets.TryGetValue(VbWorld.ChunkOf(cell), out Pocket pocket))
                    Ask(pocket, VbChunk.Index(cell));
            }
            void Near(Vector3Int chunk)
            {
                if (pockets.TryGetValue(chunk, out Pocket pocket))
                    around.Add(pocket);
            }
        }

        private static readonly int[] steps = { 1, -1, 16, -16, 256, -256 };

        private Pocket Beside(Pocket pocket, int index, int side, out int next)
        {
            int shift = (side >> 1) * 4, at = index >> shift & 15;
            if ((side & 1) == 0 ? at < 15 : at > 0)
            {
                next = index + steps[side];
                return pocket;
            }
            next = index ^ 15 << shift;
            return pockets.TryGetValue(pocket.at + VbWorld.Sides[side], out Pocket other) ? other : null;
        }

        private bool Shut(Pocket pocket, int index) => mates[0].Shut(pocket.CellOf(index));

        private void Put(Pocket pocket, int index, int shift, int level)
        {
            Own(pocket);
            pocket.hole.light[index] = (byte)(pocket.hole.light[index] & ~(15 << shift) | level << shift);
        }

        private void Spread(int shift, byte[] seeds)
        {
            queue.Clear();
            dimmed.Clear();
            // First everything goes dark that may have its light from a place that lost it
            for (int i = 0; i < ask.Count; i++)
            {
                (Pocket pocket, int index) = ask[i];
                int level = pocket.hole.light[index] >> shift & 15;
                if (level > 0 && ((seeds[i] >> shift & 15) < (pocket.seeds[index] >> shift & 15) || !pocket.Dug(index) || Shut(pocket, index)))
                    Dim(pocket, index, level);
            }
            for (int i = 0; i < ask.Count; i++)
            {
                (Pocket pocket, int index) = ask[i];
                pocket.seeds[index] = (byte)(pocket.seeds[index] & ~(15 << shift) | seeds[i] & 15 << shift);
            }
            for (int i = 0; i < dimmed.Count; i++)
            {
                (Pocket pocket, int index, int level) = dimmed[i];
                for (int side = 0; side < 6; side++)
                {
                    Pocket next = Beside(pocket, index, side, out int to);
                    int there = next == null ? 0 : next.hole.light[to] >> shift & 15;
                    if (there > 0 && (there < level || shift == 0 && side == 3 && level == 15))
                        Dim(next, to, there);
                    else if (there > 1)
                        queue.Add((next, to));
                }
            }
            // Then it comes back from what is still lit, and from outside
            foreach ((Pocket pocket, int index, _) in dimmed)
                Raise(pocket, index, pocket.seeds[index] >> shift & 15);
            foreach ((Pocket pocket, int index) in ask)
            {
                Raise(pocket, index, pocket.seeds[index] >> shift & 15);
                for (int side = 0; side < 6; side++)
                    if (Beside(pocket, index, side, out int from) is Pocket next && (next.hole.light[from] >> shift & 15) > 1)
                        queue.Add((next, from));
            }
            for (int i = 0; i < queue.Count; i++)
            {
                (Pocket pocket, int index) = queue[i];
                int level = pocket.hole.light[index] >> shift & 15;
                for (int side = 0; side < 6 && level > 1; side++)
                {
                    int more = shift == 0 && side == 3 && level == 15 ? 15 : level - 1;
                    if (Beside(pocket, index, side, out int to) is Pocket next && (next.hole.light[to] >> shift & 15) < more && next.Dug(to) && !Shut(next, to))
                        Raise(next, to, more);
                }
            }

            void Dim(Pocket pocket, int index, int level)
            {
                Put(pocket, index, shift, 0);
                dimmed.Add((pocket, index, level));
            }
            void Raise(Pocket pocket, int index, int level)
            {
                if ((pocket.hole.light[index] >> shift & 15) >= level)
                    return;
                Put(pocket, index, shift, level);
                queue.Add((pocket, index));
            }
        }
        #endregion

        /// <summary>What one thread needs to look at the map and the holes in it.</summary>
        internal sealed class Mate
        {
            private readonly VbPit pit;
            public readonly VbShell shell;
            private Pocket pocket;
            private VbChunk chunk;
            private Rock rock;
            private Vector3Int chunkAt, rockAt;
            private bool chunkKnown;
            private readonly List<VbSkin> skins = new List<VbSkin>();
            private Vector3Int skinsAt;
            private bool skinsKnown;

            public Mate(VbPit pit, VbShell shell)
            {
                this.pit = pit;
                this.shell = shell;
            }

            /// <summary>What was looked up is not true any more.</summary>
            public void Fresh()
            {
                rock = null;
                chunkKnown = skinsKnown = false;
            }

            public bool Dug(Vector3Int cell) => At(cell) is Pocket here && here.Dug(VbChunk.Index(cell));

            private Pocket At(Vector3Int cell)
            {
                Vector3Int at = VbWorld.ChunkOf(cell);
                if (pocket != null && pocket.at == at)
                    return pocket;
                if (!pit.pockets.TryGetValue(at, out Pocket here))
                    return null;
                return pocket = here;
            }

            private Rock RockAt(Vector3Int cell)
            {
                Vector3Int at = VbWorld.ChunkOf(cell);
                if (rock != null && rockAt == at)
                    return rock;
                rockAt = at;
                return rock = pit.rocks.GetOrAdd(at, _ => new Rock());
            }

            private ushort Placed(Vector3Int cell)
            {
                Vector3Int at = VbWorld.ChunkOf(cell);
                if (!chunkKnown || chunkAt != at)
                {
                    chunkAt = at;
                    chunkKnown = true;
                    chunk = pit.Placed(at);
                }
                return chunk == null || chunk.filled == 0 ? (ushort)0 : chunk.cells[VbChunk.Index(cell)];
            }

            public bool Shut(Vector3Int cell) => VbData.Blocks[VbWorld.Block(Placed(cell))]?.Opaque == true;

            #region Blocks
            public byte BlockOf(Vector3Int cell)
            {
                Rock here = RockAt(cell);
                int index = VbChunk.Index(cell);
                byte block = here.blocks[index];
                if (block == 0)
                {
                    Vector3 middle = VbWorld.Middle(cell);
                    here.blocks[index] = block = Surface(cell) != 0 || Ground(middle) && shell.Around(middle, out _, out _, out _) ? Covering(cell) : byte.MaxValue;
                }
                return block != byte.MaxValue ? block : Walled(cell) ? Covering(cell) : (byte)0;
            }

            /// <summary>What a face next to this cell shows. A face always needs a block, and what you can see you can dig.</summary>
            private byte Covering(Vector3Int cell)
            {
                Rock here = RockAt(cell);
                int index = VbChunk.Index(cell);
                byte block = here.covers[index];
                if (block != 0)
                    return block;
                block = Surface(cell);
                if (block == 0)
                    block = !shell.Around(VbWorld.Middle(cell), out VbSource source, out float near, out _) ? VbData.Basalt : source.stuff == VbStuff.Snow && near < 1.25f && BlockOf(cell + Vector3Int.up) == VbData.Snow ? VbData.MossLoam : VbStuffs.Block(source.stuff, near, cell);
                return here.covers[index] = block;
            }

            /// <summary>The stuff with the most surface in the cell, so a tree in the grass is a tree. 0 when there is none.</summary>
            private byte Surface(Vector3Int cell)
            {
                Vector3 min = (Vector3)cell * VbWorld.Cell, max = min + Vector3.one * VbWorld.Cell;
                most.Clear();
                foreach (int triangle in shell.Near(min, max))
                {
                    Clip(shell.Point(triangle * 3), shell.Point(triangle * 3 + 1), shell.Point(triangle * 3 + 2), min, max);
                    float area = 0f;
                    for (int i = 2; i < clipped.Count; i++)
                        area += Vector3.Cross(clipped[i - 1] - clipped[0], clipped[i] - clipped[0]).magnitude * 0.5f;
                    if (area == 0f)
                        continue;
                    VbStuff stuff = shell.SourceOf(triangle).stuff;
                    most.TryGetValue(stuff, out float had);
                    most[stuff] = had + area;
                }
                VbStuff best = default;
                float least = 1e-3f;
                foreach (KeyValuePair<VbStuff, float> pair in most)
                    if (pair.Value > least * 1.001f || pair.Value > least * 0.999f && pair.Key < best)
                    {
                        least = pair.Value;
                        best = pair.Key;
                    }
                return least > 1e-3f ? VbStuffs.Block(best, 0f, cell) : (byte)0;
            }

            private bool Ground(Vector3 point) => shell.Inside(point) || shell.Void(point);

            private bool Walled(Vector3Int cell)
            {
                for (int side = 0; side < 6; side++)
                    if (pit.Faces(cell + VbWorld.Sides[side]) is Piece[] pieces && Array.Exists(pieces, piece => piece.side == (side ^ 1)))
                        return true;
                return false;
            }

            private readonly Dictionary<VbStuff, float> most = new Dictionary<VbStuff, float>();
            private readonly List<Vector3> clipped = new List<Vector3>(), uncut = new List<Vector3>();

            /// <summary>What of a triangle is in the box goes into clipped, as the corners of a polygon.</summary>
            private void Clip(Vector3 a, Vector3 b, Vector3 c, Vector3 min, Vector3 max)
            {
                clipped.Clear();
                if (!Touches(a, b, c, min, max))
                    return;
                clipped.Add(a);
                clipped.Add(b);
                clipped.Add(c);
                for (int side = 0; side < 6 && clipped.Count > 0; side++)
                {
                    int axis = side >> 1;
                    float turn = (side & 1) == 0 ? 1f : -1f, edge = (side & 1) == 0 ? max[axis] : -min[axis];
                    uncut.Clear();
                    uncut.AddRange(clipped);
                    clipped.Clear();
                    for (int i = 0; i < uncut.Count; i++)
                    {
                        Vector3 from = uncut[i], to = uncut[(i + 1) % uncut.Count];
                        float over = from[axis] * turn - edge, next = to[axis] * turn - edge;
                        if (over <= 0f)
                            clipped.Add(from);
                        if (over < 0f && next > 0f || over > 0f && next < 0f)
                            clipped.Add(Vector3.Lerp(from, to, over / (over - next)));
                    }
                }
            }
            /// <summary>Everything you can see of the map in this cell, three corners for each triangle. Cracks are drawn on it.</summary>
            public Vector3[] Cover(Vector3Int cell)
            {
                List<Vector3> cover = new List<Vector3>();
                Vector3 min = (Vector3)cell * VbWorld.Cell, max = min + Vector3.one * VbWorld.Cell;
                foreach (int triangle in shell.Near(min, max))
                {
                    Clip(shell.Point(triangle * 3), shell.Point(triangle * 3 + 1), shell.Point(triangle * 3 + 2), min, max);
                    for (int i = 2; i < clipped.Count; i++)
                    {
                        cover.Add(clipped[0]);
                        cover.Add(clipped[i - 1]);
                        cover.Add(clipped[i]);
                    }
                }
                for (int side = 0; side < 6; side++)
                    if (pit.Faces(cell + VbWorld.Sides[side]) is Piece[] pieces)
                        foreach (Piece piece in pieces)
                            if (piece.side == (side ^ 1))
                            {
                                Corners(piece, 0f, false, out Vector3 a, out Vector3 b, out Vector3 c, out Vector3 d);
                                cover.AddRange(new[] { a, b, c, a, c, d });
                            }
                return cover.ToArray();
            }
            #endregion

            #region Cutting the map
            private readonly VbCutter cutter = new VbCutter();
            private readonly List<Vector3Int> near = new List<Vector3Int>();
            private readonly List<Bounds> boxes = new List<Bounds>();

            /// <summary>What is left of a triangle of the map, like the cutter gives it.</summary>
            public List<VbCutter.Corner> Cut(Vector3 a, Vector3 b, Vector3 c)
            {
                near.Clear();
                Find(a, b, c, false, near);
                if (near.Count == 0)
                    return null;
                VbCutter.Boxes(near, boxes);
                return cutter.Cut(a, b, c, boxes);
            }

            /// <summary>True when the triangle runs through a dug cell, or only through one that is new or was filled.</summary>
            public bool Meets(Vector3 a, Vector3 b, Vector3 c, bool turned) => Find(a, b, c, turned, null);

            private bool Find(Vector3 a, Vector3 b, Vector3 c, bool turned, List<Vector3Int> to)
            {
                Vector3 more = Vector3.one * VbCutter.More;
                Vector3Int low = VbWorld.CellAt(Vector3.Min(a, Vector3.Min(b, c)) - more), high = VbWorld.CellAt(Vector3.Max(a, Vector3.Max(b, c)) + more), from = VbWorld.ChunkOf(low), till = VbWorld.ChunkOf(high), size = till - from + Vector3Int.one;
                bool any = false;
                if ((long)size.x * size.y * size.z > pit.pockets.Count)
                {
                    foreach (Pocket here in pit.pockets.Values)
                        if (In(here))
                            return true;
                    return any;
                }
                for (int x = from.x; x <= till.x; x++)
                    for (int y = from.y; y <= till.y; y++)
                        for (int z = from.z; z <= till.z; z++)
                            if (pit.pockets.TryGetValue(new Vector3Int(x, y, z), out Pocket here) && In(here))
                                return true;
                return any;

                bool In(Pocket here)
                {
                    if (turned ? here.before == here.hole : here.count == 0)
                        return false;
                    Vector3Int start = here.at * VbChunk.Size, first = Vector3Int.Max(low - start, Vector3Int.zero), last = Vector3Int.Min(high - start, Vector3Int.one * 15);
                    if (first.x > last.x || first.y > last.y || first.z > last.z || !Touches(a, b, c, (Vector3)start * VbWorld.Cell - more, (Vector3)(start + Vector3Int.one * VbChunk.Size) * VbWorld.Cell + more))
                        return false;
                    for (int z = first.z; z <= last.z; z++)
                        for (int y = first.y; y <= last.y; y++)
                        {
                            int word = y >> 2 | z << 2, shift = (y & 3) << 4;
                            int row = (int)((turned ? here.hole.dug[word] ^ here.before.dug[word] : here.hole.dug[word]) >> shift & 0xFFFF);
                            for (int x = first.x; x <= last.x && row != 0; x++)
                            {
                                if ((row >> x & 1) == 0)
                                    continue;
                                Vector3Int cell = start + new Vector3Int(x, y, z);
                                Vector3 min = (Vector3)cell * VbWorld.Cell - more;
                                if (!Touches(a, b, c, min, min + Vector3.one * VbWorld.Cell + more * 2f))
                                    continue;
                                if (to == null)
                                    return true;
                                any = true;
                                to.Add(cell);
                            }
                        }
                    return false;
                }
            }
            #endregion

            #region Faces
            /// <summary>Before cells of this chunk are built.</summary>
            public void Look(Vector3Int chunk, List<VbSkin> all)
            {
                if (skinsKnown && skinsAt == chunk)
                    return;
                skinsAt = chunk;
                skinsKnown = true;
                skins.Clear();
                Bounds box = Around(chunk, MostLip);
                foreach (VbSkin skin in all)
                    if (skin.World.Intersects(box))
                        skins.Add(skin);
            }

            private readonly List<int> close = new List<int>();
            private readonly List<Piece> pieces = new List<Piece>();
            /// <summary>1 when it goes on as ground behind a side without a surface, 0 when not and -1 while nobody asked.</summary>
            private int deep;

            public void Build(Pocket here, int index)
            {
                Vector3Int cell = here.CellOf(index);
                pocket = here;
                deep = -1;
                int open = 0;
                bool looked = false;
                for (int side = 0; side < 6; side++)
                    if (!Dug(cell + VbWorld.Sides[side]))
                    {
                        if (!looked)
                        {
                            looked = true;
                            pieces.Clear();
                            close.Clear();
                            Vector3 min = new Vector3(Edge(cell.x, false), Edge(cell.y, false), Edge(cell.z, false)), max = new Vector3(Edge(cell.x, true), Edge(cell.y, true), Edge(cell.z, true));
                            foreach (int triangle in shell.Near(min, max))
                                if (!shell.Thin(triangle) && Touches(shell.Point(triangle * 3), shell.Point(triangle * 3 + 1), shell.Point(triangle * 3 + 2), min, max))
                                    close.Add(triangle);
                        }
                        float solid = Side(cell, side, pieces);
                        if (solid < 0.8f)
                        {
                            open |= 1 << side;
                            Sky(cell + VbWorld.Sides[side]);
                        }
                        if (solid > 0.5f)
                            open |= 64 << side;
                    }
                here.hole.opens[index] = (ushort)open;
                if (looked && pieces.Count > 0)
                    Rims(cell, pieces);
                here.faces[index] = looked && pieces.Count > 0 ? pieces.ToArray() : null;
            }

            private readonly List<Line> lines = new List<Line>();
            private readonly List<float> stops = new List<float>();
            private readonly List<(float v, int line)> order = new List<(float, int)>();
            private readonly Dictionary<(int, int), int> going = new Dictionary<(int, int), int>(), before = new Dictionary<(int, int), int>();

            /// <summary>Adds what is solid of one side. Returns how much of it that is, 0 to 1.</summary>
            private float Side(Vector3Int cell, int side, List<Piece> to)
            {
                int axis = side >> 1, u = (axis + 1) % 3, v = (axis + 2) % 3;
                bool high = (side & 1) == 0;
                Vector3Int beyond = cell + VbWorld.Sides[side];
                float plane = Edge(cell[axis], high);
                float End(int along, bool far)
                {
                    Vector3Int way = default;
                    way[along] = far ? 1 : -1;
                    float edge = (cell[along] + (far ? 1 : 0)) * VbWorld.Cell, more = !Dug(cell + way) ? VbCutter.More : Dug(beyond + way) ? -VbCutter.More : 0f;
                    return far ? edge + more : edge - more;
                }
                float u0 = End(u, false), u1 = End(u, true), v0 = End(v, false), v1 = End(v, true);

                Vector3 min = default, max = default;
                min[axis] = max[axis] = plane;
                min[u] = u0;
                max[u] = u1;
                min[v] = v0;
                max[v] = v1;
                lines.Clear();
                foreach (int triangle in close)
                {
                    Vector3 a = shell.Point(triangle * 3), b = shell.Point(triangle * 3 + 1), c = shell.Point(triangle * 3 + 2);
                    if (!Touches(a, b, c, min, max))
                        continue;
                    if (!Cross(a, b, c, axis, plane, out Vector3 p, out Vector3 q))
                        continue;
                    if (p[u] > q[u])
                        (p, q) = (q, p);
                    if (q[u] <= u0 || p[u] >= u1 || Mathf.Max(p[v], q[v]) <= v0 || Mathf.Min(p[v], q[v]) >= v1)
                        continue;
                    lines.Add(new Line { u1 = p[u], v1 = p[v], u2 = q[u], v2 = q[v] });
                }
                lines.Sort(Order);
                if (lines.Count > MostLines)
                    lines.RemoveRange(MostLines, lines.Count - MostLines);

                stops.Clear();
                stops.Add(u0);
                stops.Add(u1);
                for (int i = 0; i < lines.Count; i++)
                {
                    Line line = lines[i];
                    Stop(line.u1);
                    Stop(line.u2);
                    float rise = line.v2 - line.v1;
                    if (rise != 0f)
                    {
                        Stop(line.u1 + (line.u2 - line.u1) * Mathf.Clamp01((v0 - line.v1) / rise));
                        Stop(line.u1 + (line.u2 - line.u1) * Mathf.Clamp01((v1 - line.v1) / rise));
                    }
                    for (int k = 0; k < i; k++)
                    {
                        Line other = lines[k];
                        float from = Mathf.Max(line.u1, other.u1), till = Mathf.Min(line.u2, other.u2);
                        if (till - from < 1e-6f)
                            continue;
                        float gap1 = line.At(from) - other.At(from), gap2 = line.At(till) - other.At(till);
                        if (gap1 < -1e-6f && gap2 > 1e-6f || gap1 > 1e-6f && gap2 < -1e-6f)
                            Stop(from + (till - from) * gap1 / (gap1 - gap2));
                    }
                }
                void Stop(float at)
                {
                    if (at > u0 && at < u1)
                        stops.Add(at);
                }
                stops.Sort();

                float solid = 0f;
                int start = to.Count;
                before.Clear();
                float last = stops[0];
                for (int i = 1; i < stops.Count; i++)
                {
                    float a = last, b = stops[i];
                    if (b - a < 2e-6f)
                        continue;
                    last = b;
                    // A surface that stands straight up here is in no step, but the two sides of it are not the same
                    foreach (Line line in lines)
                        if (line.u2 - line.u1 < 4e-6f && Mathf.Abs(line.u1 - a) < 4e-6f)
                            before.Clear();
                    float middle = (a + b) * 0.5f;
                    order.Clear();
                    for (int k = 0; k < lines.Count; k++)
                        if (lines[k].u1 <= middle && lines[k].u2 >= middle && lines[k].At(middle) is float at && at > v0 && at < v1)
                            order.Add((at, k));
                    order.Sort((p, q) => p.v != q.v ? p.v.CompareTo(q.v) : p.line.CompareTo(q.line));
                    going.Clear();
                    for (int k = 0; k <= order.Count; k++)
                    {
                        int low = k == 0 ? -1 : order[k - 1].line, top = k == order.Count ? -2 : order[k].line;
                        float lowA = low < 0 ? v0 : Mathf.Clamp(lines[low].At(a), v0, v1), lowB = low < 0 ? v0 : Mathf.Clamp(lines[low].At(b), v0, v1), topA = top < 0 ? v1 : Mathf.Clamp(lines[top].At(a), v0, v1), topB = top < 0 ? v1 : Mathf.Clamp(lines[top].At(b), v0, v1);
                        if (topA - lowA + topB - lowB < 2e-5f)
                            continue;
                        if (before.TryGetValue((low, top), out int known))
                        {
                            going[(low, top)] = known;
                            Piece longer = to[known];
                            longer.u.y = b;
                            longer.v.y = lowB;
                            longer.v.w = topB;
                            to[known] = longer;
                            continue;
                        }
                        going[(low, top)] = to.Count;
                        to.Add(new Piece { cell = cell, side = (byte)side, u = new Vector2(a, b), v = new Vector4(lowA, lowB, topA, topB) });
                    }
                    before.Clear();
                    foreach (KeyValuePair<(int, int), int> pair in going)
                        before[pair.Key] = pair.Value;
                }

                // Without a surface in between it goes on the way it was
                if (close.Count == 0 && deep < 0)
                    deep = Ground(VbWorld.Middle(cell)) || shell.Shut(VbWorld.Middle(cell)) ? 1 : 0;
                int kept = start;
                byte block = 0;
                for (int i = start; i < to.Count; i++)
                {
                    Piece piece = to[i];
                    Vector3 middle = default;
                    middle[axis] = plane + (high ? 0.001f : -0.001f);
                    middle[u] = (piece.u.x + piece.u.y) * 0.5f;
                    middle[v] = (piece.v.x + piece.v.y + piece.v.z + piece.v.w) * 0.25f;
                    // Walls that are a few millimeters apart would leave a slit
                    bool slit = piece.u.y - piece.u.x < 0.005f || piece.v.z + piece.v.w - piece.v.x - piece.v.y < 0.01f;
                    if ((close.Count > 0 || deep == 0) && !slit && !Ground(middle))
                        continue;
                    if (block == 0)
                        block = Covering(beyond);
                    piece.block = block;
                    to[kept++] = piece;
                    solid += (piece.u.y - piece.u.x) * (piece.v.z + piece.v.w - piece.v.x - piece.v.y) * 0.5f;
                }
                to.RemoveRange(kept, to.Count - kept);
                return solid / (VbWorld.Cell * VbWorld.Cell);
            }
            private const float Lip = 0.025f, MostLip = 0.15f;
            private readonly List<Vector4> drawn = new List<Vector4>();

            /// <summary>What is drawn of the map is up to a few centimeters next to what is solid. The faces go on up to there, or you could look through between them.</summary>
            private void Rims(Vector3Int cell, List<Piece> list)
            {
                int side = -1;
                for (int i = 0; i < list.Count; i++)
                {
                    Piece piece = list[i];
                    int axis = piece.side >> 1, u = (axis + 1) % 3, v = (axis + 2) % 3;
                    float u0 = cell[u] * VbWorld.Cell, u1 = u0 + VbWorld.Cell, v0 = cell[v] * VbWorld.Cell, v1 = v0 + VbWorld.Cell;
                    bool left = piece.u.x > u0 + 0.003f, right = piece.u.y < u1 - 0.003f;
                    bool low = piece.v.x > v0 + 0.003f || piece.v.y > v0 + 0.003f, high = piece.v.z < v1 - 0.003f || piece.v.w < v1 - 0.003f;
                    if (!left && !right && !low && !high)
                        continue;
                    if (side != piece.side)
                    {
                        side = piece.side;
                        drawn.Clear();
                        float plane = Edge(cell[axis], (side & 1) == 0);
                        Vector3 min = default, max = default;
                        min[axis] = max[axis] = plane;
                        min[u] = u0 - MostLip;
                        max[u] = u1 + MostLip;
                        min[v] = v0 - MostLip;
                        max[v] = v1 + MostLip;
                        foreach (VbSkin skin in skins)
                            skin.Lines(axis, plane, min, max, drawn);
                    }
                    float wide = Mathf.Max(piece.u.y - piece.u.x, 1e-4f);
                    if (low)
                    {
                        float most = Most(piece.v.y - piece.v.x);
                        piece.lips.x = Gap(0, piece.u.x, piece.v.x, -1f, most);
                        piece.lips.y = Gap(0, piece.u.y, piece.v.y, -1f, most);
                    }
                    if (high)
                    {
                        float most = Most(piece.v.w - piece.v.z);
                        piece.lips.z = Gap(0, piece.u.x, piece.v.z, 1f, most);
                        piece.lips.w = Gap(0, piece.u.y, piece.v.w, 1f, most);
                    }
                    if (left && piece.v.z - piece.v.x > 0.01f)
                        piece.ends.x = Gap(1, (piece.v.x + piece.v.z) * 0.5f, piece.u.x, -1f, MostLip);
                    if (right && piece.v.w - piece.v.y > 0.01f)
                        piece.ends.y = Gap(1, (piece.v.y + piece.v.w) * 0.5f, piece.u.y, 1f, MostLip);
                    list[i] = piece;

                    float Most(float rise) => Mathf.Min(MostLip * Mathf.Sqrt(1f + rise * rise / (wide * wide)), VbWorld.Cell);
                }

                // The way from a point to the next line that is drawn. Along 0 goes up and down, 1 to the sides
                float Gap(int along, float at, float from, float way, float most)
                {
                    float best = most;
                    foreach (Vector4 line in drawn)
                    {
                        float a = along == 0 ? line.x : line.y, b = along == 0 ? line.z : line.w;
                        if (Mathf.Min(a, b) > at + 0.001f || Mathf.Max(a, b) < at - 0.001f)
                            continue;
                        float c = along == 0 ? line.y : line.x, d = along == 0 ? line.w : line.z;
                        float gap = ((Mathf.Abs(b - a) < 1e-5f ? (c + d) * 0.5f : Mathf.Lerp(c, d, (at - a) / (b - a))) - from) * way;
                        if (gap > -0.001f && gap < best)
                            best = gap;
                    }
                    return best == most ? Lip : Mathf.Max(best + 0.01f, Lip);
                }
            }
            // Longest first and always the same, no matter in which order the map was read
            private static int Order(Line a, Line b)
            {
                int by = (b.u2 - b.u1 + Mathf.Abs(b.v2 - b.v1)).CompareTo(a.u2 - a.u1 + Mathf.Abs(a.v2 - a.v1));
                by = by != 0 ? by : a.u1.CompareTo(b.u1);
                by = by != 0 ? by : a.v1.CompareTo(b.v1);
                return by != 0 ? by : a.v2.CompareTo(b.v2);
            }
            #endregion

            #region Light
            /// <summary>The light that gets into a dug cell from outside and from blocks.</summary>
            public byte Seed(Pocket here, int index)
            {
                if (!here.Dug(index))
                    return 0;
                Vector3Int cell = here.CellOf(index);
                int warm = Lamp(Placed(cell), out bool opaque), sky = 0, open = here.hole.opens[index];
                for (int side = 0; side < 6 && !opaque; side++)
                {
                    warm = Mathf.Max(warm, Lamp(Placed(cell + VbWorld.Sides[side]), out bool shut) - 1);
                    if (!shut && (open & 1 << side) != 0)
                        sky = Mathf.Max(sky, Sky(cell + VbWorld.Sides[side]));
                }
                return (byte)(sky | warm << 4);
            }

            private static int Lamp(ushort value, out bool opaque)
            {
                VbBlock block = value == 0 ? null : VbData.Blocks[VbWorld.Block(value)];
                opaque = block != null && block.Opaque;
                return block == null ? 0 : block.Light(VbWorld.Meta(value));
            }

            /// <summary>How much of the sky an open cell of the map sees.</summary>
            private int Sky(Vector3Int cell)
            {
                if (pit.Known(VbWorld.ChunkOf(cell)))
                    return 15;
                byte[] skies = RockAt(cell).skies;
                int index = VbChunk.Index(cell);
                return skies[index] != 0 ? skies[index] : skies[index] = (byte)(7 + Mathf.RoundToInt(8f * shell.Open(VbWorld.Middle(cell))));
            }

            private bool Dark(Vector3Int cell)
            {
                if (Dug(cell))
                    return Shut(cell);
                byte[] solid = RockAt(cell).solid;
                int index = VbChunk.Index(cell);
                if (solid[index] == 0)
                    solid[index] = (byte)(shell.Inside(VbWorld.Middle(cell)) ? 2 : 1);
                return solid[index] == 2;
            }

            /// <summary>The light at one corner of a side of a cell, a and b are the ways to it: sky, warm and how deep it is in a corner, 0 to 3.</summary>
            public Vector3 Corner(Vector3Int cell, Vector3Int a, Vector3Int b)
            {
                bool blockA = Dark(cell + a), blockB = Dark(cell + b), blockC = blockA && blockB || Dark(cell + a + b);
                Vector3 sum = default;
                int count = 0;
                Add(cell);
                if (!blockA)
                    Add(cell + a);
                if (!blockB)
                    Add(cell + b);
                if (!blockC)
                    Add(cell + a + b);
                sum /= count;
                sum.z = (blockA ? 1 : 0) + (blockB ? 1 : 0) + (blockC ? 1 : 0);
                return sum;

                void Add(Vector3Int at)
                {
                    int level = Dug(at) ? pocket.hole.light[VbChunk.Index(at)] : Sky(at);
                    sum += new Vector3(level & 15, level >> 4 & 15);
                    count++;
                }
            }
            #endregion
        }
    }
}
