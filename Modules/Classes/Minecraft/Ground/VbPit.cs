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
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Ground
{
    /// <summary>The dug cells of the map and the block faces around them. It never touches Unity's objects, so it runs on another thread.</summary>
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

        private const int MostLines = 160;
        public readonly VbShell shell;
        public readonly HashSet<Vector3Int> dug = new HashSet<Vector3Int>();
        private readonly Dictionary<Vector3Int, List<Piece>> faces = new Dictionary<Vector3Int, List<Piece>>();
        /// <summary>The dug cells of each chunk.</summary>
        public readonly Dictionary<Vector3Int, List<Vector3Int>> chunks = new Dictionary<Vector3Int, List<Vector3Int>>();
        private readonly Dictionary<Vector3Int, byte> blocks = new Dictionary<Vector3Int, byte>();
        private readonly Dictionary<Vector3Int, int> opens = new Dictionary<Vector3Int, int>();

        public VbPit(VbShell shell) => this.shell = shell;

        /// <summary>The faces of this dug cell.</summary>
        public List<Piece> Faces(Vector3Int cell) => faces.TryGetValue(cell, out List<Piece> list) ? list : null;

        public static float Edge(int cell, bool high) => high ? (cell + 1) * VbWorld.Cell + VbCutter.More : cell * VbWorld.Cell - VbCutter.More;

        #region Blocks
        /// <summary>What the map is made of in this cell. 0 when it is so far behind everything that only a hole next to it makes it ground. Only ask for cells that are known to be ground, or have a surface in them.</summary>
        public byte BlockOf(Vector3Int cell)
        {
            if (blocks.TryGetValue(cell, out byte block))
                return block;
            Vector3 min = (Vector3)cell * VbWorld.Cell, max = min + Vector3.one * VbWorld.Cell, middle = VbWorld.Middle(cell);
            // The stuff with the most surface in the cell decides, so a tree in the grass is a tree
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
            if (least > 1e-3f)
                block = VbStuffs.Block(best, 0f, cell);
            else if (Ground(middle) || Walled(cell))
                block = !shell.Around(middle, out VbSource source, out float near, out _) ? (byte)(Walled(cell) ? VbData.Basalt : 0) : source.stuff == VbStuff.Snow && near < 1.25f && BlockOf(cell + Vector3Int.up) == VbData.Snow ? VbData.MossLoam : VbStuffs.Block(source.stuff, near, cell);
            return blocks[cell] = block;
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
                if (Faces(cell + VbWorld.Sides[side]) is List<Piece> pieces)
                    foreach (Piece piece in pieces)
                        if (piece.side == (side ^ 1))
                        {
                            Corners(piece, 0f, false, out Vector3 a, out Vector3 b, out Vector3 c, out Vector3 d);
                            cover.AddRange(new[] { a, b, c, a, c, d });
                        }
            return cover.ToArray();
        }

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
        #endregion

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
        /// <summary>Digs cells, fills cells again and works out the faces that change. Returns the cells whose faces are new.</summary>
        public HashSet<Vector3Int> Change(List<Vector3Int> dig, List<Vector3Int> fill)
        {
            HashSet<Vector3Int> changed = new HashSet<Vector3Int>();
            foreach (Vector3Int cell in dig)
                if (dug.Add(cell))
                {
                    if (!chunks.TryGetValue(VbWorld.ChunkOf(cell), out List<Vector3Int> list))
                        chunks[VbWorld.ChunkOf(cell)] = list = new List<Vector3Int>();
                    list.Add(cell);
                    Mark(cell);
                }
            foreach (Vector3Int cell in fill)
                if (dug.Remove(cell))
                {
                    chunks[VbWorld.ChunkOf(cell)].Remove(cell);
                    faces.Remove(cell);
                    opens.Remove(cell);
                    Mark(cell);
                }
            foreach (Vector3Int cell in changed)
                if (dug.Contains(cell))
                    Build(cell);
            return changed;

            void Mark(Vector3Int cell)
            {
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                        for (int z = -1; z <= 1; z++)
                            changed.Add(cell + new Vector3Int(x, y, z));
            }
        }

        /// <summary>Works everything out again, for when more of the map was loaded.</summary>
        public void Again()
        {
            blocks.Clear();
            skies.Clear();
            grounds.Clear();
            foreach (Vector3Int cell in dug)
                Build(cell);
        }

        /// <summary>The sky is looked at again.</summary>
        public void Wake() => skies.Clear();

        /// <summary>The next question about these cells is answered anew.</summary>
        public void Forget() => blocks.Clear();

        private void Build(Vector3Int cell)
        {
            if (!faces.TryGetValue(cell, out List<Piece> list))
                faces[cell] = list = new List<Piece>();
            list.Clear();
            int open = 0;
            for (int side = 0; side < 6; side++)
                if (!dug.Contains(cell + VbWorld.Sides[side]))
                {
                    float solid = Side(cell, side, list);
                    if (solid < 0.8f)
                        open |= 1 << side;
                    if (solid > 0.5f)
                        open |= 64 << side;
                }
            opens[cell] = open;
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
                float edge = (cell[along] + (far ? 1 : 0)) * VbWorld.Cell, more = !dug.Contains(cell + way) ? VbCutter.More : dug.Contains(beyond + way) ? -VbCutter.More : 0f;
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
            foreach (int triangle in shell.Near(min, max))
            {
                if (shell.SourceOf(triangle).thin)
                    continue;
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
            bool deep = lines.Count == 0 && Bare(cell) && (Ground(VbWorld.Middle(cell)) || shell.Shut(VbWorld.Middle(cell)));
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
                if (!deep && !slit && !Ground(middle))
                    continue;
                if (block == 0)
                    block = Covering(beyond, middle);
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
        internal void Rims(IEnumerable<Vector3Int> cells, List<VbSkin> skins)
        {
            foreach (Vector3Int cell in cells)
            {
                if (!faces.TryGetValue(cell, out List<Piece> list))
                    continue;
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

        private bool Ground(Vector3 point) => shell.Inside(point) || shell.Void(point);

        private bool Walled(Vector3Int cell)
        {
            for (int side = 0; side < 6; side++)
                if (Faces(cell + VbWorld.Sides[side]) is List<Piece> pieces && pieces.Exists(piece => piece.side == (side ^ 1)))
                    return true;
            return false;
        }

        private bool Bare(Vector3Int cell)
        {
            Vector3 min = new Vector3(Edge(cell.x, false), Edge(cell.y, false), Edge(cell.z, false)), max = new Vector3(Edge(cell.x, true), Edge(cell.y, true), Edge(cell.z, true));
            foreach (int triangle in shell.Near(min, max))
                if (!shell.SourceOf(triangle).thin && Touches(shell.Point(triangle * 3), shell.Point(triangle * 3 + 1), shell.Point(triangle * 3 + 2), min, max))
                    return false;
            return true;
        }

        // Longest first and always the same, no matter in which order the map was read
        private static int Order(Line a, Line b)
        {
            int by = (b.u2 - b.u1 + Mathf.Abs(b.v2 - b.v1)).CompareTo(a.u2 - a.u1 + Mathf.Abs(a.v2 - a.v1));
            by = by != 0 ? by : a.u1.CompareTo(b.u1);
            by = by != 0 ? by : a.v1.CompareTo(b.v1);
            return by != 0 ? by : a.v2.CompareTo(b.v2);
        }

        /// <summary>A face always needs a block, and what you can see you can dig.</summary>
        private byte Covering(Vector3Int cell, Vector3 point)
        {
            byte block = BlockOf(cell);
            if (block == 0)
                blocks[cell] = block = shell.Around(point, out VbSource source, out float near, out _) ? VbStuffs.Block(source.stuff, near, cell) : VbData.Basalt;
            return block;
        }
        #endregion

        #region Light
        /// <summary>Sky in the low 4 bits, warm light above it, like the blocks have it.</summary>
        public Dictionary<Vector3Int, ushort> light = new Dictionary<Vector3Int, ushort>();
        private readonly Dictionary<Vector3Int, int> skies = new Dictionary<Vector3Int, int>();
        private readonly Queue<Vector3Int> queue = new Queue<Vector3Int>();

        /// <summary>Chunks where the light of the map is known. There it says itself how dark it is at the surface.</summary>
        public Func<Vector3Int, bool> Known = _ => false;

        /// <summary>Lamps are blocks with light and filled are blocks no light gets through, both where players placed them.</summary>
        public void Shine(Dictionary<Vector3Int, byte> lamps, HashSet<Vector3Int> filled)
        {
            light = new Dictionary<Vector3Int, ushort>(dug.Count);
            foreach (Vector3Int cell in dug)
                light[cell] = 0;
            this.filled = filled;
            queue.Clear();
            foreach (KeyValuePair<Vector3Int, int> cell in opens)
            {
                if ((cell.Value & 63) == 0 || filled.Contains(cell.Key))
                    continue;
                int most = 0;
                for (int side = 0; side < 6; side++)
                    if ((cell.Value & 1 << side) != 0 && !filled.Contains(cell.Key + VbWorld.Sides[side]))
                        most = Mathf.Max(most, Sky(cell.Key + VbWorld.Sides[side]));
                Put(cell.Key, 0, most);
            }
            Spread(0, filled);
            foreach (KeyValuePair<Vector3Int, byte> lamp in lamps)
            {
                Put(lamp.Key, 4, lamp.Value);
                foreach (Vector3Int side in VbWorld.Sides)
                    if (!filled.Contains(lamp.Key + side))
                        Put(lamp.Key + side, 4, lamp.Value - 1);
            }
            Spread(4, filled);
        }

        private void Put(Vector3Int cell, int shift, int level)
        {
            if (level <= 0 || !dug.Contains(cell))
                return;
            light.TryGetValue(cell, out ushort had);
            if ((had >> shift & 15) >= level)
                return;
            light[cell] = (ushort)(had & ~(15 << shift) | level << shift);
            queue.Enqueue(cell);
        }

        private void Spread(int shift, HashSet<Vector3Int> filled)
        {
            while (queue.Count > 0)
            {
                Vector3Int cell = queue.Dequeue();
                int level = light[cell] >> shift & 15;
                for (int side = 0; side < 6; side++)
                {
                    Vector3Int next = cell + VbWorld.Sides[side];
                    if (!filled.Contains(next))
                        Put(next, shift, shift == 0 && level == 15 && side == 3 ? 15 : level - 1);
                }
            }
        }

        /// <summary>The cells next to a dug one that are mostly ground.</summary>
        public HashSet<Vector3Int> Walls()
        {
            HashSet<Vector3Int> walls = new HashSet<Vector3Int>();
            foreach (KeyValuePair<Vector3Int, int> cell in opens)
                for (int side = 0; side < 6; side++)
                    if ((cell.Value & 64 << side) != 0)
                        walls.Add(cell.Key + VbWorld.Sides[side]);
            return walls;
        }

        private readonly Dictionary<Vector3Int, bool> grounds = new Dictionary<Vector3Int, bool>();
        private HashSet<Vector3Int> filled = new HashSet<Vector3Int>();

        private bool Dark(Vector3Int cell)
        {
            if (dug.Contains(cell))
                return filled.Contains(cell);
            if (!grounds.TryGetValue(cell, out bool ground))
                grounds[cell] = ground = shell.Inside(VbWorld.Middle(cell));
            return ground;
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
                int level = light.TryGetValue(at, out ushort lit) ? lit : dug.Contains(at) ? 0 : Sky(at);
                sum += new Vector3(level & 15, level >> 4 & 15);
                count++;
            }
        }

        /// <summary>How much of the sky an open cell of the map sees.</summary>
        private int Sky(Vector3Int cell)
        {
            if (skies.TryGetValue(cell, out int level))
                return level;
            return skies[cell] = Known(VbWorld.ChunkOf(cell)) ? 15 : 7 + Mathf.RoundToInt(8f * shell.Open(VbWorld.Middle(cell)));
        }
        #endregion
    }
}
