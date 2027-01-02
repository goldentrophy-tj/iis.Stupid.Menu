/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Ground/VbCutter.cs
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
    /// <summary>Cuts boxes out of triangles. New corners only appear where an edge really meets a box, so the triangle next to it gets the same ones and no cracks open between them.</summary>
    public sealed class VbCutter
    {
        /// <summary>How much more than the cell is cut, in meters. A floor that lies exactly on the side of a cell goes too, and the block face takes its place.</summary>
        public const float More = 0.002f;

        /// <summary>A corner with its place in the triangle it was cut from: how much of the first and second corner it has.</summary>
        public struct Corner
        {
            public Vector3 at;
            public float a, b;
        }

        private struct Node
        {
            public Corner corner;
            /// <summary>The side of the triangle that starts here, or -1 along a box.</summary>
            public int side;
        }

        private List<Corner> now = new List<Corner>(), then = new List<Corner>();
        private readonly Corner[] tri = new Corner[3];
        private Node[] poly = new Node[24], next = new Node[24];
        private readonly Corner[] loop = new Corner[40];
        private readonly Vector2[] flat = new Vector2[40];
        private readonly int[] ring = new int[40];

        /// <summary>What is left of the triangle, three corners each. The result is used again by the next call. Null when nothing was cut.</summary>
        public List<Corner> Cut(Vector3 a, Vector3 b, Vector3 c, List<Bounds> boxes)
        {
            now.Clear();
            now.Add(new Corner { at = a, a = 1f });
            now.Add(new Corner { at = b, b = 1f });
            now.Add(new Corner { at = c });
            bool any = false;
            foreach (Bounds box in boxes)
            {
                then.Clear();
                bool here = false;
                for (int i = 0; i < now.Count; i += 3)
                {
                    tri[0] = now[i];
                    tri[1] = now[i + 1];
                    tri[2] = now[i + 2];
                    int count = Clip(box.min, box.max);
                    if (count < 3 || Area(count) < 1e-9f)
                    {
                        then.Add(tri[0]);
                        then.Add(tri[1]);
                        then.Add(tri[2]);
                        continue;
                    }
                    here = true;
                    if (Area(count) < Vector3.Cross(tri[1].at - tri[0].at, tri[2].at - tri[0].at).magnitude * 0.499999f)
                        Rest(count);
                }
                if (!here)
                    continue;
                any = true;
                (now, then) = (then, now);
            }
            return any ? now : null;
        }

        private float Area(int count)
        {
            Vector3 sum = Vector3.zero;
            for (int i = 2; i < count; i++)
                sum += Vector3.Cross(poly[i - 1].corner.at - poly[0].corner.at, poly[i].corner.at - poly[0].corner.at);
            return sum.magnitude * 0.5f;
        }

        /// <summary>Puts the part of the triangle inside the box into poly.</summary>
        private int Clip(Vector3 min, Vector3 max)
        {
            int count = 3;
            for (int i = 0; i < 3; i++)
                poly[i] = new Node { corner = tri[i], side = i };
            for (int plane = 0; plane < 6 && count > 0; plane++)
            {
                int axis = plane >> 1, made = 0;
                bool high = (plane & 1) == 1;
                float edge = high ? max[axis] : min[axis];
                for (int i = 0; i < count; i++)
                {
                    Node from = poly[i], to = poly[(i + 1) % count];
                    bool fromIn = high ? from.corner.at[axis] <= edge : from.corner.at[axis] >= edge, toIn = high ? to.corner.at[axis] <= edge : to.corner.at[axis] >= edge;
                    if (fromIn)
                        next[made++] = from;
                    if (fromIn == toIn)
                        continue;
                    // Always from the whole side and always the same way round, so both triangles at a side get the same corner
                    Corner first = from.side >= 0 ? tri[from.side] : from.corner, second = from.side >= 0 ? tri[(from.side + 1) % 3] : to.corner;
                    next[made++] = new Node { corner = Meet(first, second, axis, edge), side = fromIn ? -1 : from.side };
                }
                (poly, next) = (next, poly);
                count = made;
            }
            return count;
        }

        internal static Corner Meet(Corner first, Corner second, int axis, float edge)
        {
            Vector3 p = first.at, q = second.at;
            if (p.x != q.x ? p.x > q.x : p.y != q.y ? p.y > q.y : p.z > q.z)
                (first, second) = (second, first);
            float span = second.at[axis] - first.at[axis], part = span == 0f ? 0f : Mathf.Clamp01((edge - first.at[axis]) / span);
            Corner made = new Corner { at = first.at + (second.at - first.at) * part, a = first.a + (second.a - first.a) * part, b = first.b + (second.b - first.b) * part };
            made.at[axis] = edge;
            return made;
        }

        /// <summary>Fills the triangle around the hole that is in poly and adds it to then.</summary>
        private void Rest(int hole)
        {
            Vector3 normal = Vector3.Cross(tri[1].at - tri[0].at, tri[2].at - tri[0].at), size = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
            int drop = size.x > size.y && size.x > size.z ? 0 : size.y > size.z ? 1 : 2, u = (drop + 1) % 3, v = (drop + 2) % 3;
            bool turned = normal[drop] < 0f;
            Vector3 origin = tri[0].at;
            Vector2 Flat(Vector3 at) => turned ? new Vector2(at[v] - origin[v], at[u] - origin[u]) : new Vector2(at[u] - origin[u], at[v] - origin[v]);

            // The hole without double corners
            int kept = 0;
            for (int i = 0; i < hole; i++)
                if (kept == 0 || (poly[i].corner.at - poly[kept - 1].corner.at).sqrMagnitude > 1e-12f)
                    poly[kept++] = poly[i];
            while (kept > 1 && (poly[kept - 1].corner.at - poly[0].corner.at).sqrMagnitude <= 1e-12f)
                kept--;
            hole = kept;
            if (hole < 3)
            {
                then.Add(tri[0]);
                then.Add(tri[1]);
                then.Add(tri[2]);
                return;
            }

            int start = then.Count;
            float whole = Cross(Flat(tri[0].at), Flat(tri[1].at), Flat(tri[2].at)), want = whole, got = 0f;
            for (int i = 2; i < hole; i++)
                want -= Cross(Flat(poly[0].corner.at), Flat(poly[i - 1].corner.at), Flat(poly[i].corner.at));

            bool sides = false;
            for (int i = 0; i < hole; i++)
            {
                if (poly[i].side < 0)
                    continue;
                sides = true;
                // From where the hole leaves a side of the triangle along the triangle to where it comes back to one, and back around the hole
                int leave = (i + 1) % hole, back = leave;
                if (poly[leave].side >= 0)
                    continue;
                while (poly[back].side < 0)
                    back = (back + 1) % hole;
                int count = 0, corner = poly[i].side;
                do
                {
                    corner = (corner + 1) % 3;
                    loop[count++] = tri[corner];
                }
                while (corner != poly[back].side);
                for (int k = back; ; k = (k + hole - 1) % hole)
                {
                    loop[count++] = poly[k].corner;
                    if (k == leave)
                        break;
                }
                got += Fill(count);
            }
            if (!sides)
            {
                // A bridge from the nearest corner that can see the hole makes one ring of both
                int outer = 0, inner = 0, count = 0;
                float least = float.MaxValue;
                for (int i = 0; i < 3; i++)
                    for (int k = 0; k < hole; k++)
                    {
                        Vector2 eye = Flat(tri[i].at), at = Flat(poly[k].corner.at), before = Flat(poly[(k + hole - 1) % hole].corner.at), after = Flat(poly[(k + 1) % hole].corner.at);
                        float far = (eye - at).sqrMagnitude;
                        if (far < least && (Cross(before, at, eye) < -1e-9f || Cross(at, after, eye) < -1e-9f))
                        {
                            least = far;
                            outer = i;
                            inner = k;
                        }
                    }
                for (int i = 0; i <= 3; i++)
                    loop[count++] = tri[(outer + i) % 3];
                for (int k = 0; k <= hole; k++)
                    loop[count++] = poly[(inner + hole - k) % hole].corner;
                got = Fill(count);
            }
            if (Mathf.Abs(got - want) <= 2e-6f + whole * 2e-5f)
                return;
            then.RemoveRange(start, then.Count - start);
            Slices(hole);

            // Cuts the ears off the ring and gives back twice its size
            float Fill(int count)
            {
                float filled = 0f;
                for (int i = 0; i < count; i++)
                {
                    flat[i] = Flat(loop[i].at);
                    ring[i] = i;
                }
                while (count > 2)
                {
                    int best = -1;
                    float worth = -1f;
                    for (int i = 0; i < count; i++)
                    {
                        Vector2 a = flat[ring[(i + count - 1) % count]], b = flat[ring[i]], c = flat[ring[(i + 1) % count]];
                        float area = Cross(a, b, c);
                        if (area < 1e-10f || !Ear(a, b, c, count, out bool touches))
                            continue;
                        // The fattest ear first, and one whose new side runs over another corner only if there is nothing else
                        float longest = Mathf.Max((b - a).sqrMagnitude, Mathf.Max((c - b).sqrMagnitude, (a - c).sqrMagnitude)), good = touches ? 1e-6f * area / longest : area / longest;
                        if (good > worth)
                        {
                            worth = good;
                            best = i;
                        }
                    }
                    if (best < 0)
                    {
                        // Only flat corners are left, drop the flattest
                        float flattest = float.MaxValue;
                        for (int i = 0; i < count; i++)
                        {
                            float area = Mathf.Abs(Cross(flat[ring[(i + count - 1) % count]], flat[ring[i]], flat[ring[(i + 1) % count]]));
                            if (area < flattest)
                            {
                                flattest = area;
                                best = i;
                            }
                        }
                        if (flattest > 1e-7f)
                            break;
                    }
                    else
                    {
                        filled += Cross(flat[ring[(best + count - 1) % count]], flat[ring[best]], flat[ring[(best + 1) % count]]);
                        then.Add(loop[ring[(best + count - 1) % count]]);
                        then.Add(loop[ring[best]]);
                        then.Add(loop[ring[(best + 1) % count]]);
                    }
                    for (int i = best; i < count - 1; i++)
                        ring[i] = ring[i + 1];
                    count--;
                }
                return filled;
            }
        }

        private static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

        private bool Ear(Vector2 a, Vector2 b, Vector2 c, int count, out bool touches)
        {
            touches = false;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = flat[ring[i]];
                bool atA = (p - a).sqrMagnitude < 1e-12f, atB = (p - b).sqrMagnitude < 1e-12f;
                if (atA || atB || (p - c).sqrMagnitude < 1e-12f)
                {
                    // The bridge and the hole can go through the ear from its own corners
                    Vector2 to = atA ? b : atB ? c : a, from = atA ? c : atB ? a : b;
                    for (int k = -1; k < 2; k += 2)
                    {
                        Vector2 way = flat[ring[(i + k + count) % count]];
                        if (Cross(p, to, way) > 1e-9f && Cross(p, way, from) > 1e-9f)
                            return false;
                    }
                    continue;
                }
                float ab = Cross(a, b, p), bc = Cross(b, c, p), ca = Cross(c, a, p);
                if (ab > 1e-9f && bc > 1e-9f && ca > 1e-9f)
                    return false;
                touches |= ab > -1e-9f && bc > -1e-9f && ca > -1e-9f;
            }
            return true;
        }

        /// <summary>The simple way, for shapes too thin for the other one: every side of the hole slices off what is outside of it.</summary>
        private void Slices(int hole)
        {
            Vector3 normal = Vector3.Cross(tri[1].at - tri[0].at, tri[2].at - tri[0].at).normalized;
            List<Corner> left = new List<Corner> { tri[0], tri[1], tri[2] }, inside = new List<Corner>(), outside = new List<Corner>();
            for (int k = 0; k < hole && left.Count > 2; k++)
            {
                Vector3 from = poly[k].corner.at, way = Vector3.Cross(normal, poly[(k + 1) % hole].corner.at - from).normalized;
                inside.Clear();
                outside.Clear();
                for (int i = 0; i < left.Count; i++)
                {
                    Corner p = left[i], q = left[(i + 1) % left.Count];
                    float at = Vector3.Dot(p.at - from, way), then1 = Vector3.Dot(q.at - from, way);
                    (at >= 0f ? inside : outside).Add(p);
                    if (at >= 0f == then1 >= 0f)
                        continue;
                    float part = at / (at - then1);
                    Corner cut = new Corner { at = Vector3.Lerp(p.at, q.at, part), a = Mathf.Lerp(p.a, q.a, part), b = Mathf.Lerp(p.b, q.b, part) };
                    inside.Add(cut);
                    outside.Add(cut);
                }
                for (int i = 2; i < outside.Count; i++)
                {
                    if (Vector3.Cross(outside[i - 1].at - outside[0].at, outside[i].at - outside[0].at).sqrMagnitude < 1e-16f)
                        continue;
                    then.Add(outside[0]);
                    then.Add(outside[i - 1]);
                    then.Add(outside[i]);
                }
                left.Clear();
                left.AddRange(inside);
            }
        }

        /// <summary>The cells as few boxes as easily possible, a bit bigger than they are.</summary>
        public static void Boxes(List<Vector3Int> cells, List<Bounds> boxes)
        {
            boxes.Clear();
            cells.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.z != b.z ? a.z.CompareTo(b.z) : a.x.CompareTo(b.x));
            HashSet<Vector3Int> left = new HashSet<Vector3Int>(cells);
            foreach (Vector3Int cell in cells)
            {
                if (!left.Contains(cell))
                    continue;
                Vector3Int size = Vector3Int.one;
                for (int axis = 0; axis < 3; axis++)
                    while (true)
                    {
                        Vector3Int more = size;
                        more[axis] = 1;
                        Vector3Int from = cell;
                        from[axis] += size[axis];
                        if (!All(from, more))
                            break;
                        size[axis]++;
                    }
                for (int x = 0; x < size.x; x++)
                    for (int y = 0; y < size.y; y++)
                        for (int z = 0; z < size.z; z++)
                            left.Remove(cell + new Vector3Int(x, y, z));
                Bounds box = default;
                box.SetMinMax((Vector3)cell * VbWorld.Cell - Vector3.one * More, (Vector3)(cell + size) * VbWorld.Cell + Vector3.one * More);
                boxes.Add(box);
            }

            bool All(Vector3Int from, Vector3Int size)
            {
                for (int x = 0; x < size.x; x++)
                    for (int y = 0; y < size.y; y++)
                        for (int z = 0; z < size.z; z++)
                            if (!left.Contains(from + new Vector3Int(x, y, z)))
                                return false;
                return true;
            }
        }
    }
}
