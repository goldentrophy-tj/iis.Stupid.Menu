/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Ground/VbShell.cs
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

namespace iiMenu.Modules.Classes.Minecraft.Ground
{
    /// <summary>One solid object of the map.</summary>
    public sealed class VbSource
    {
        public string name;
        public VbStuff stuff;
        /// <summary>Has an inside of its own, like a rock or a trunk. Ground and cave walls are open and only have sides.</summary>
        public bool closed;
        /// <summary>Leaves, windows and small loose pieces. They can be dug but have nothing behind them.</summary>
        public bool thin;
        /// <summary>An open piece that is too small to be the skin of the ground, like a floor with no underside. What is behind it can be air.</summary>
        public bool sheet;
        public Vector3 min, max;
        /// <summary>Where its triangles are in the shell. First is -1 as long as they are not.</summary>
        internal int first = -1, count;
    }

    /// <summary>The surfaces of the map as it was built, never cut. It tells what is inside the ground. Only one thread may use it at a time.</summary>
    public sealed class VbShell
    {
        /// <summary>How far it looks. Everything nearer than this has to be added before asking.</summary>
        public const float Reach = 16f;
        private const float Weld = 200f;
        private const float Grid = 2f;

        public readonly List<VbSource> sources = new List<VbSource>();
        private readonly Dictionary<Vector3Int, List<int>> grid = new Dictionary<Vector3Int, List<int>>();
        private Vector3[] points = new Vector3[3072], normals = new Vector3[1024];
        private int[] from = new int[1024], seen = new int[1024];
        private int count, stamp;
        private readonly List<VbSource> panes = new List<VbSource>();
        private readonly List<int> around = new List<int>();

        // Up and down first, the four sides, then the corners
        private static readonly Vector3[] ways = new Vector3[14];

        static VbShell()
        {
            ways[0] = Vector3.up;
            ways[1] = Vector3.down;
            ways[2] = Vector3.right;
            ways[3] = Vector3.left;
            ways[4] = Vector3.forward;
            ways[5] = Vector3.back;
            for (int i = 0; i < 8; i++)
                ways[6 + i] = new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 2) * 2 - 1).normalized;
        }

        public int Triangles => count;
        public Vector3 Point(int corner) => points[corner];
        public Vector3 Normal(int triangle) => normals[triangle];
        public ReadOnlySpan<Vector3> Corners(VbSource source) => points.AsSpan(source.first * 3, source.count * 3);
        public VbSource SourceOf(int triangle) => sources[from[triangle]];

        #region Building
        /// <summary>Corners are in the world, three for each triangle, clockwise from the front like Unity has them.</summary>
        public void Add(VbSource source, Vector3[] corners, int length)
        {
            source.min = Vector3.positiveInfinity;
            source.max = Vector3.negativeInfinity;
            source.closed = Closed(corners, length);
            int id = sources.Count;
            sources.Add(source);
            source.first = count;
            Vector3 facing = Vector3.zero;
            float area = 0f;
            for (int i = 0; i + 2 < length; i += 3)
            {
                Vector3 a = corners[i], b = corners[i + 1], c = corners[i + 2], normal = Vector3.Cross(b - a, c - a);
                float size = normal.magnitude;
                if (size < 1e-8f)
                    continue;
                facing += normal;
                area += size;
                if (count == from.Length)
                {
                    Array.Resize(ref points, count * 6);
                    Array.Resize(ref normals, count * 2);
                    Array.Resize(ref from, count * 2);
                    Array.Resize(ref seen, count * 2);
                }
                points[count * 3] = a;
                points[count * 3 + 1] = b;
                points[count * 3 + 2] = c;
                normals[count] = normal / size;
                from[count] = id;
                seen[count] = 0;
                Vector3 low = Vector3.Min(a, Vector3.Min(b, c)), high = Vector3.Max(a, Vector3.Max(b, c));
                source.min = Vector3.Min(source.min, low);
                source.max = Vector3.Max(source.max, high);
                Vector3Int first = Box(low - Vector3.one * 0.01f), last = Box(high + Vector3.one * 0.01f);
                bool many = last.x - first.x + last.y - first.y + last.z - first.z > 2;
                for (int x = first.x; x <= last.x; x++)
                    for (int y = first.y; y <= last.y; y++)
                        for (int z = first.z; z <= last.z; z++)
                        {
                            Vector3Int box = new Vector3Int(x, y, z);
                            if (many && !Near(box, count))
                                continue;
                            if (!grid.TryGetValue(box, out List<int> list))
                                grid[box] = list = new List<int>();
                            list.Add(count);
                        }
                count++;
            }
            source.count = count - source.first;
            float size1 = (source.max - source.min).magnitude;
            source.thin = !source.closed && (source.stuff == VbStuff.Leaves || size1 < 4f);
            source.sheet = !source.closed && size1 < 14f;
            // A slide of glass bends, and around that is rock
            if (source.stuff == VbStuff.Window && size1 > 2f && (source.closed || facing.magnitude > area * 0.5f))
            {
                source.thin = true;
                panes.Add(source);
            }
        }

        private static Vector3Int Box(Vector3 point) => Vector3Int.FloorToInt(point / Grid);

        private bool Near(Vector3Int box, int triangle)
        {
            Vector3 normal = normals[triangle], middle = ((Vector3)box + Vector3.one * 0.5f) * Grid;
            return Mathf.Abs(Vector3.Dot(normal, middle - points[triangle * 3])) <= (Mathf.Abs(normal.x) + Mathf.Abs(normal.y) + Mathf.Abs(normal.z)) * (Grid * 0.5f + 0.01f);
        }

        /// <summary>True when what is missing is small next to the whole surface, like the bottom of a trunk, and the front is outside.</summary>
        private static bool Closed(Vector3[] corners, int length)
        {
            Dictionary<(Vector3Int, Vector3Int), int> edges = new Dictionary<(Vector3Int, Vector3Int), int>();
            double volume = 0, area = 0, open = 0;
            Vector3 origin = length > 0 ? corners[0] : default;
            for (int i = 0; i + 2 < length; i += 3)
            {
                volume += Vector3.Dot(corners[i] - origin, Vector3.Cross(corners[i + 1] - origin, corners[i + 2] - origin));
                area += Vector3.Cross(corners[i + 1] - corners[i], corners[i + 2] - corners[i]).magnitude * 0.5f;
                for (int k = 0; k < 3; k++)
                {
                    Vector3Int a = Round(corners[i + k]), b = Round(corners[i + (k + 1) % 3]);
                    if (a == b)
                        continue;
                    bool order = a.x != b.x ? a.x < b.x : a.y != b.y ? a.y < b.y : a.z < b.z;
                    (Vector3Int, Vector3Int) key = order ? (a, b) : (b, a);
                    edges.TryGetValue(key, out int sides);
                    edges[key] = sides + (order ? 1 : -1);
                }
            }
            foreach (KeyValuePair<(Vector3Int, Vector3Int), int> edge in edges)
                if (edge.Value != 0)
                    open += ((Vector3)(edge.Key.Item1 - edge.Key.Item2)).magnitude / Weld;
            return volume > 0 && open * open < area * 3;
        }

        private static Vector3Int Round(Vector3 point) => Vector3Int.RoundToInt(point * Weld);
        #endregion

        #region Asking
        private readonly List<int> held = new List<int>();
        private float[] reaches = new float[16];
        private bool[] backs = new bool[16];

        /// <summary>The nearest open surface that way, and for every closed object in held the nearest of its own.</summary>
        private float Look(Vector3 start, Vector3 way, out int hit)
        {
            float best = Reach;
            bool front = false;
            hit = -1;
            float least = 0f;
            for (int i = 0; i < held.Count; i++)
            {
                reaches[i] = Reach;
                least = Mathf.Max(least, (sources[held[i]].max - sources[held[i]].min).magnitude);
            }
            stamp++;
            Vector3Int box = Box(start);
            Vector3Int step = new Vector3Int(way.x < 0f ? -1 : 1, way.y < 0f ? -1 : 1, way.z < 0f ? -1 : 1);
            Vector3 every = new Vector3(Mathf.Abs(Grid / way.x), Mathf.Abs(Grid / way.y), Mathf.Abs(Grid / way.z)), next = new Vector3(First(start.x, way.x), First(start.y, way.y), First(start.z, way.z));
            for (float at = 0f; at < Reach;)
            {
                if (grid.TryGetValue(box, out List<int> list))
                    foreach (int triangle in list)
                    {
                        if (seen[triangle] == stamp)
                            continue;
                        seen[triangle] = stamp;
                        int own = -1;
                        VbSource source = sources[from[triangle]];
                        if (source.thin || source.closed && (own = held.IndexOf(from[triangle])) < 0)
                            continue;
                        if (!Hits(start, way, triangle, out float far))
                            continue;
                        bool seesFront = Vector3.Dot(way, normals[triangle]) < 0f;
                        if (own >= 0)
                        {
                            if (far < reaches[own] - 1e-4f || far < reaches[own] + 1e-4f && seesFront)
                            {
                                reaches[own] = far;
                                backs[own] = !seesFront;
                            }
                        }
                        else if (far < best - 1e-4f || far < best + 1e-4f && seesFront && !front)
                        {
                            best = far;
                            hit = triangle;
                            front = seesFront;
                        }
                    }
                if (next.x < next.y && next.x < next.z)
                {
                    at = next.x;
                    next.x += every.x;
                    box.x += step.x;
                }
                else if (next.y < next.z)
                {
                    at = next.y;
                    next.y += every.y;
                    box.y += step.y;
                }
                else
                {
                    at = next.z;
                    next.z += every.z;
                    box.z += step.z;
                }
                if (hit >= 0 && best < at && least < at)
                    break;
            }
            return best;
        }

        private static float First(float start, float way)
        {
            if (Mathf.Abs(way) < 1e-6f)
                return float.PositiveInfinity;
            float cell = Mathf.Floor(start / Grid) * Grid;
            return (way > 0f ? cell + Grid - start : start - cell) / Mathf.Abs(way);
        }

        private bool Hits(Vector3 start, Vector3 way, int triangle, out float far)
        {
            far = 0f;
            Vector3 a = points[triangle * 3], ab = points[triangle * 3 + 1] - a, ac = points[triangle * 3 + 2] - a, p = Vector3.Cross(way, ac);
            float det = Vector3.Dot(ab, p);
            if (Mathf.Abs(det) < 1e-9f)
                return false;
            Vector3 t = start - a;
            float u = Vector3.Dot(t, p) / det;
            if (u < -1e-5f || u > 1.00001f)
                return false;
            Vector3 q = Vector3.Cross(t, ab);
            float v = Vector3.Dot(way, q) / det;
            if (v < -1e-5f || u + v > 1.00001f)
                return false;
            far = Vector3.Dot(ac, q) / det;
            return far >= 0f;
        }

        /// <summary>True when this point is inside the ground, a wall, a trunk or a rock. A point that sees nothing but backs of surfaces is inside, and so is one that sees nothing at all. The nearer a surface is, the more it counts.</summary>
        public bool Inside(Vector3 point)
        {
            if (Outlook(point))
                return false;
            Hold(point);
            int fronts = 0, bark = 0, backs = 0;
            float solid = 0f, air = 0f;
            Span<int> covered = stackalloc int[16], own = stackalloc int[16];
            covered.Clear();
            own.Clear();
            for (int i = 0; i < ways.Length; i++)
            {
                float far = Look(point, ways[i], out int hit);
                bool front = hit >= 0 && Vector3.Dot(ways[i], normals[hit]) < 0f;
                if (hit >= 0)
                {
                    // A tree goes on under the ground, so its bark does not mean air. Small pieces often do too
                    if (front && sources[from[hit]].stuff != VbStuff.Trunk)
                    {
                        air += sources[from[hit]].sheet ? 0f : 1f / (0.5f + far);
                        fronts++;
                    }
                    else if (front)
                        bark++;
                    else
                    {
                        backs++;
                        solid += sources[from[hit]].sheet ? 0f : 1f / (0.5f + far);
                    }
                }
                for (int k = 0; k < held.Count; k++)
                    if (front && far < reaches[k])
                        covered[k]++;
                    else if (reaches[k] < Reach)
                        own[k] += this.backs[k] ? 1 : -3;
            }
            for (int k = 0; k < held.Count; k++)
                if (own[k] >= 7 - covered[k] && covered[k] < 7)
                    return true;
            // Between the roots of a tree there is not much else than bark
            if (solid == 0f && fronts > 0 && fronts + bark > 8)
                return !Below(point);
            // High up in the air there is hardly anything to see, but a floor far below
            if (fronts < 3 && backs == 0 && Floor(point))
                return false;
            // A single front is a crack in the map that looks into some other room. Real air has something below it
            return fronts < 3 || solid * 2f > air || !Below(point);
        }

        /// <summary>For a point next to the map that does not look like ground: true when it is only the emptiness behind a wall. Out there is no floor, or several surfaces around show their backs or nothing at all.</summary>
        public bool Void(Vector3 point)
        {
            if (Outlook(point))
                return false;
            if (!Floor(point))
                return true;
            float least = 1f;
            bool front = false, big = false;
            foreach (int triangle in Near(point - Vector3.one, point + Vector3.one))
            {
                VbSource source = SourceOf(triangle);
                if (source.thin || source.closed)
                    continue;
                Vector3 off = point - Nearest(point, points[triangle * 3], points[triangle * 3 + 1], points[triangle * 3 + 2]);
                float far = off.magnitude, side = Vector3.Dot(off, normals[triangle]);
                // At an edge two surfaces are as near. The one that is looked at more directly tells
                far -= Mathf.Abs(side) * 1e-3f;
                if (far >= least)
                    continue;
                least = far;
                front = side >= 0f;
                big = !source.sheet;
            }
            Hold(point);
            bool wall = big && !front;
            int behind = 0, close = 0;
            for (int i = 0; i < ways.Length; i++)
            {
                if (Look(point, ways[i], out int hit) < 2.5f)
                    close++;
                if (hit < 0 && ways[i].y < 0f)
                    behind += 2;
                else if (hit >= 0 && !sources[from[hit]].sheet && Vector3.Dot(ways[i], normals[hit]) > 0f)
                {
                    behind++;
                    wall = true;
                }
            }
            // High up in the air nothing is below either, but there is no wall to be behind. Next to the front of one it takes a crack with something on most sides
            return (wall || big && close > 5) && behind > (front ? 3 : 2);
        }

        private const float View = 4f;

        /// <summary>True when a window is the nearest thing. What you see through it is air, even where the map has nothing that says so.</summary>
        private bool Outlook(Vector3 point)
        {
            Vector3 reach = Vector3.one * View;
            if (!panes.Exists(pane => Within(point + reach, point - reach, pane)))
                return false;
            float least = View * View;
            bool window = false;
            foreach (int triangle in Near(point - reach, point + reach))
            {
                VbSource source = SourceOf(triangle);
                bool pane = source.thin && source.stuff == VbStuff.Window;
                if (source.thin && !pane)
                    continue;
                float far = (point - Nearest(point, points[triangle * 3], points[triangle * 3 + 1], points[triangle * 3 + 2])).sqrMagnitude;
                if (far >= least)
                    continue;
                least = far;
                window = pane;
            }
            return window;
        }

        private bool Floor(Vector3 point)
        {
            float least = float.PositiveInfinity;
            bool front = false;
            Vector3Int box = Box(point);
            for (int i = 0; i < 20 && !front; i++, box.y--)
                if (grid.TryGetValue(box, out List<int> list))
                    foreach (int triangle in list)
                        if (!sources[from[triangle]].thin && Hits(point, Vector3.down, triangle, out float far) && far < least)
                        {
                            least = far;
                            front = normals[triangle].y > 0f;
                        }
            return front;
        }

        /// <summary>The point of a triangle that is nearest to this one.</summary>
        internal static Vector3 Nearest(Vector3 point, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = point - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f)
                return a;
            Vector3 bp = point - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3)
                return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f)
                return a + ab * (d1 / (d1 - d3));
            Vector3 cp = point - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6)
                return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f)
                return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f)
                return b + (c - b) * ((d4 - d3) / (d4 - d3 + (d5 - d6)));
            return a + ab * (vb / (va + vb + vc)) + ac * (vc / (va + vb + vc));
        }

        /// <summary>With the map close on every side it is a crack or a pocket in the ground.</summary>
        internal bool Shut(Vector3 point)
        {
            held.Clear();
            foreach (Vector3 way in ways)
                if (Look(point, way, out _) > 4f)
                    return false;
            return true;
        }

        private bool Below(Vector3 point)
        {
            Vector3Int box = Box(point);
            for (int i = 0; i < 40; i++, box.y--)
                if (grid.TryGetValue(box, out List<int> list))
                    foreach (int triangle in list)
                        if (!sources[from[triangle]].thin && Hits(point, Vector3.down, triangle, out _))
                            return true;
            return false;
        }

        /// <summary>How free the way up is, 0 to 1.</summary>
        public float Open(Vector3 point)
        {
            held.Clear();
            int free = 0;
            for (int i = 0; i < ways.Length; i++)
                if (ways[i].y > 0f && Look(point, ways[i], out _) > 9f)
                    free++;
            return free / 5f;
        }

        private void Hold(Vector3 point)
        {
            held.Clear();
            Near(point, point);
            foreach (int triangle in around)
            {
                int id = from[triangle];
                VbSource source = sources[id];
                if (source.closed && held.Count < 16 && !held.Contains(id) && Within(point, source))
                    held.Add(id);
            }
            if (bigs != sources.Count)
            {
                big.Clear();
                for (bigs = 0; bigs < sources.Count; bigs++)
                    if (sources[bigs].closed && (sources[bigs].max - sources[bigs].min).magnitude > Grid * 0.9f)
                        big.Add(bigs);
            }
            foreach (int id in big)
                if (held.Count < 16 && Within(point, sources[id]) && !held.Contains(id))
                    held.Add(id);
        }

        private readonly List<int> big = new List<int>();
        private int bigs = -1;

        private static bool Within(Vector3 point, VbSource source) => Within(point, point, source);
        private static bool Within(Vector3 high, Vector3 low, VbSource source) => high.x >= source.min.x && high.y >= source.min.y && high.z >= source.min.z && low.x <= source.max.x && low.y <= source.max.y && low.z <= source.max.z;

        /// <summary>What is around a point inside the ground: the object whose surface is nearest, how far that is, and how much ground is above. False when no surface is near enough, which is where digging ends.</summary>
        public bool Around(Vector3 point, out VbSource source, out float near, out float above)
        {
            source = null;
            near = above = Reach;
            Hold(point);
            for (int i = 0; i < 6; i++)
            {
                float far = Look(point, ways[i], out int hit);
                if (hit >= 0 && Vector3.Dot(ways[i], normals[hit]) < 0f)
                    hit = -1;
                for (int k = 0; k < held.Count; k++)
                    if (reaches[k] < far && backs[k])
                    {
                        far = reaches[k];
                        hit = -2 - k;
                    }
                if (hit == -1)
                    continue;
                if (i == 0)
                    above = far;
                if (far < near)
                {
                    near = far;
                    source = hit >= 0 ? sources[from[hit]] : sources[held[-2 - hit]];
                }
            }
            return source != null;
        }

        /// <summary>Every triangle that may touch this box, without repeats. The list is used again by the next call.</summary>
        public List<int> Near(Vector3 min, Vector3 max)
        {
            around.Clear();
            stamp++;
            Vector3Int first = Box(min), last = Box(max);
            for (int x = first.x; x <= last.x; x++)
                for (int y = first.y; y <= last.y; y++)
                    for (int z = first.z; z <= last.z; z++)
                        if (grid.TryGetValue(new Vector3Int(x, y, z), out List<int> list))
                            foreach (int triangle in list)
                                if (seen[triangle] != stamp)
                                {
                                    seen[triangle] = stamp;
                                    around.Add(triangle);
                                }
            return around;
        }
        #endregion
    }
}
