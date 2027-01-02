/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyMeshSmooth.cs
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

namespace iiMenu.Modules.Classes.Toys
{
    public enum ToyFinish : byte { Matte, Satin, Gloss, Metal }

    // Round shapes that share their points, so they look smooth. Shadows in the corners and the shine are worked out in Bake.
    public sealed partial class ToyMesh
    {
        private struct Soft
        {
            public int vertex;
            public Vector3 normal;
            public Color32 color;
            public int ramp;
            public ToyFinish finish;
            public float line;
            public bool glow;
        }

        private readonly List<Soft> soft = new List<Soft>();
        private readonly List<int> softTriangles = new List<int>();
        private List<int> hull;
        private ToyFinish finish = ToyFinish.Satin;
        private float line;
        private int ramp;
        private bool plain, turns;
        private float[] shadows;

        /// <summary>Colors that go over into each other. Part picks a place between the first and the last of them.</summary>
        public ToyMesh Ramp(params Color32[] colors)
        {
            ramp = ToyKit.Ramp(colors);
            return this;
        }

        public static Color32 Part(float amount) => new Color32(0, 0, 0, (byte)(Mathf.Clamp01(amount) * 254f));

        /// <summary>Without shadows in the corners, for things too big for them.</summary>
        public ToyMesh Plain()
        {
            plain = true;
            return this;
        }

        /// <summary>Remembers what Relight needs.</summary>
        public ToyMesh Turns()
        {
            turns = true;
            return this;
        }

        /// <summary>Lights the round shapes again for when this side of them is up. The slow part, for another thread.</summary>
        public void Relight(Vector3 up)
        {
            Quaternion way = Quaternion.FromToRotation(up, Vector3.up);
            for (int i = 0; i < soft.Count; i++)
                if (!soft[i].glow)
                    uvs[soft[i].vertex] = new Vector2(uvs[soft[i].vertex].x, ToyKit.Row(Lit(way * soft[i].normal, soft[i].finish, shadows[i])));
        }

        /// <summary>Gives an editable mesh the light of the last Relight.</summary>
        public void Shade(Mesh mesh) => mesh.SetUVs(0, uvs);

        /// <summary>How the next round shapes shine, and how thick the dark line around them is.</summary>
        public ToyMesh With(ToyFinish finish, float line = -1f)
        {
            this.finish = finish;
            if (line >= 0f)
                this.line = line;
            return this;
        }

        private int Point(Vector3 at, Vector3 normal, Color32 color, bool glow)
        {
            while (softOf.Count < vertices.Count)
                softOf.Add(-1);
            softOf.Add(soft.Count);
            soft.Add(new Soft { vertex = vertices.Count, normal = (turn * normal).normalized, color = color, ramp = ramp, finish = finish, line = line, glow = glow });
            vertices.Add(turn * at + offset);
            uvs.Add(Vector2.zero);
            return vertices.Count - 1;
        }

        private void Face(int a, int b, int c)
        {
            Vector3 cross = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            if (cross.sqrMagnitude < 1e-16f)
                return;
            if (Vector3.Dot(cross, NormalOf(a) + NormalOf(b) + NormalOf(c)) < 0f)
                (b, c) = (c, b);
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
            softTriangles.Add(a);
            softTriangles.Add(b);
            softTriangles.Add(c);
        }

        private readonly List<int> softOf = new List<int>();

        private Vector3 NormalOf(int vertex) => soft[softOf[vertex]].normal;

        private static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a || a.a < 255 && b.a < 255;

        // The palette has no colors between two colors, so a point where the color changes is there once for each of them
        private int Like(int vertex, int first)
        {
            Soft point = soft[softOf[vertex]], from = soft[softOf[first]];
            if (Same(point.color, from.color))
                return vertex;
            while (softOf.Count < vertices.Count)
                softOf.Add(-1);
            softOf.Add(soft.Count);
            point.vertex = vertices.Count;
            point.color = from.color;
            soft.Add(point);
            vertices.Add(vertices[vertex]);
            uvs.Add(Vector2.zero);
            return vertices.Count - 1;
        }

        /// <summary>A grid of points with the way each of them faces.</summary>
        public ToyMesh Sheet(int columns, int rows, Func<int, int, (Vector3 at, Vector3 normal)> place, Func<int, int, Color32> color, bool glow = false)
        {
            int start = vertices.Count;
            for (int row = 0; row <= rows; row++)
                for (int column = 0; column <= columns; column++)
                {
                    (Vector3 at, Vector3 normal) = place(column, row);
                    Point(at, normal, color(column, row), glow);
                }
            for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    int at = start + row * (columns + 1) + column;
                    int beside = Like(at + 1, at), over = Like(at + columns + 1, at), across = Like(at + columns + 2, at);
                    Face(at, beside, across);
                    Face(at, across, over);
                }
            return this;
        }

        /// <summary>A grid that works out itself which way it faces. Inside is a point behind each row.</summary>
        public ToyMesh Skin(int columns, int rows, Func<int, int, Vector3> place, Func<int, int, Color32> color, bool around = true, bool glow = false)
        {
            Vector3[,] points = new Vector3[columns + 1, rows + 1];
            Vector3[] middle = new Vector3[rows + 1];
            for (int row = 0; row <= rows; row++)
                for (int column = 0; column <= columns; column++)
                {
                    points[column, row] = place(column, row);
                    if (column < columns)
                        middle[row] += points[column, row] / columns;
                }
            float side = 0f, widest = 0f;
            float[] wide = new float[rows + 1];
            for (int row = 0; row <= rows; row++)
            {
                for (int column = 0; column < columns; column++)
                    wide[row] += (points[column, row] - middle[row]).magnitude;
                widest = Mathf.Max(widest, wide[row]);
            }
            for (int row = 0; row < rows && around; row++)
                for (int column = 0; column < columns; column++)
                    side += Vector3.Dot(Vector3.Cross(points[column + 1, row] - points[column, row], points[column, row + 1] - points[column, row]), points[column, row] - middle[row]);
            return Sheet(columns, rows, (column, row) =>
            {
                Vector3 at = points[column, row], before = around ? points[(column + columns - 1) % columns, row] : points[Mathf.Max(column - 1, 0), row], after = around ? points[(column + 1) % columns, row] : points[Mathf.Min(column + 1, columns), row];
                Vector3 along = points[column, Mathf.Min(row + 1, rows)] - points[column, Mathf.Max(row - 1, 0)], across = after - before;
                if (across.sqrMagnitude < 1e-12f || around && (row == 0 || row == rows) && wide[row] < widest * 0.1f)
                    return (at, row > 0 && row < rows ? at - middle[row] : row == 0 ? middle[0] - middle[1] : middle[rows] - middle[rows - 1]);
                Vector3 normal = Vector3.Cross(across * 1000f, along * 1000f).normalized;
                return (at, side < 0f ? -normal : normal);
            }, color, glow);
        }

        /// <summary>Something turned on a lathe. Points are the radius and how far along the way.</summary>
        public ToyMesh Turned(Vector3 from, Vector3 way, Color32 color, float bevel, params Vector2[] profile) => Turned(from, way, _ => color, bevel, profile);

        public ToyMesh Turned(Vector3 from, Vector3 way, Func<float, Color32> color, float bevel, Vector2[] profile, int sides = 40, bool glow = false) => Turned(from, way, (angle, high) => color(high), bevel, profile, sides, glow);

        public ToyMesh Turned(Vector3 from, Vector3 way, Func<float, float, Color32> color, float bevel, Vector2[] profile, int sides = 40, bool glow = false)
        {
            way = way.normalized;
            Vector3 right = Vector3.Cross(Mathf.Abs(way.y) > 0.9f ? Vector3.right : Vector3.up, way).normalized, up = Vector3.Cross(way, right);
            List<Vector2> points = Bevelled(profile, bevel);
            Vector2[] normals = new Vector2[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 before = i > 0 ? points[i] - points[i - 1] : Vector2.zero, after = i + 1 < points.Count ? points[i + 1] - points[i] : Vector2.zero, both = before + after;
                normals[i] = new Vector2(both.y, -both.x).normalized;
            }
            // The profile goes up the outside, or down the inside of something hollow
            return Sheet(sides, points.Count - 1, (column, row) =>
            {
                float angle = column % sides * Mathf.PI * 2f / sides;
                Vector3 round = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                return (from + round * points[row].x + way * points[row].y, round * normals[row].x + way * normals[row].y);
            }, (column, row) => color(column % sides * Mathf.PI * 2f / sides, points[row].y), glow);
        }

        private static List<Vector2> Bevelled(Vector2[] profile, float bevel)
        {
            List<Vector2> points = new List<Vector2> { profile[0] };
            for (int i = 1; i + 1 < profile.Length; i++)
            {
                Vector2 before = profile[i - 1] - profile[i], after = profile[i + 1] - profile[i];
                if (bevel <= 0f || Vector2.Angle(-before, after) < 14f)
                {
                    points.Add(profile[i]);
                    continue;
                }
                float cut = Mathf.Min(bevel, Mathf.Min(before.magnitude, after.magnitude) * 0.45f);
                Vector2 a = profile[i] + before.normalized * cut, b = profile[i] + after.normalized * cut;
                for (int step = 0; step <= 4; step++)
                {
                    float t = step * 0.25f;
                    points.Add(Vector2.Lerp(Vector2.Lerp(a, profile[i], t), Vector2.Lerp(profile[i], b, t), t));
                }
            }
            points.Add(profile[profile.Length - 1]);
            return points;
        }

        /// <summary>A rod with round edges.</summary>
        public ToyMesh Rod(Vector3 from, Vector3 to, float startRadius, float endRadius, Color32 color, float bevel = 0.002f, int sides = 32, bool glow = false)
        {
            float length = Vector3.Distance(from, to);
            return Turned(from, to - from, _ => color, bevel, new[] { Vector2.zero, new Vector2(startRadius, 0f), new Vector2(endRadius, length), new Vector2(0f, length) }, sides, glow);
        }

        /// <summary>A ring like a washer or a tire, around the way.</summary>
        public ToyMesh Torus(Vector3 center, Vector3 way, float radius, float thick, Color32 color, float deep = 0f, int sides = 48, int round = 14, bool glow = false)
        {
            way = way.normalized;
            Vector3 right = Vector3.Cross(Mathf.Abs(way.y) > 0.9f ? Vector3.right : Vector3.up, way).normalized, up = Vector3.Cross(way, right);
            if (deep <= 0f)
                deep = thick;
            return Sheet(sides, round, (column, row) =>
            {
                float angle = column % sides * Mathf.PI * 2f / sides, turned = row % round * Mathf.PI * 2f / round;
                Vector3 outward = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                return (center + outward * (radius + Mathf.Cos(turned) * thick) + way * (Mathf.Sin(turned) * deep), outward * (Mathf.Cos(turned) * deep) + way * (Mathf.Sin(turned) * thick));
            }, (column, row) => color, glow);
        }

        public ToyMesh Orb(Vector3 center, Vector3 radius, Color32 color, int rings = 20, int sides = 36, bool glow = false) => Orb(center, radius, _ => color, rings, sides, glow);

        public ToyMesh Orb(Vector3 center, Vector3 radius, Func<Vector3, Color32> color, int rings = 20, int sides = 36, bool glow = false)
        {
            Vector3 Way(int column, int row)
            {
                float v = Mathf.PI * row / rings, u = Mathf.PI * 2f * (column % sides) / sides;
                return new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u));
            }
            return Sheet(sides, rings, (column, row) =>
            {
                Vector3 way = Way(column, row);
                return (center + Vector3.Scale(way, radius), new Vector3(way.x / radius.x, way.y / radius.y, way.z / radius.z));
            }, (column, row) => color(Way(column, row)), glow);
        }

        /// <summary>A box with round edges. front is how big the +Z face is compared to the back one.</summary>
        public ToyMesh Block(Vector3 center, Vector3 size, float radius, Color32 color, float frontX = 1f, float frontY = 1f, bool glow = false, int steps = 4, int inside = 1) => Block(center, size, radius, _ => color, frontX, frontY, glow, steps, inside);

        public ToyMesh Block(Vector3 center, Vector3 size, float radius, Func<Vector3, Color32> color, float frontX = 1f, float frontY = 1f, bool glow = false, int steps = 4, int inside = 1)
        {
            Vector3 half = size * 0.5f;
            radius = Mathf.Min(radius, Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * 0.999f);
            int count = steps * 2 + inside;
            float Along(int i, float h)
            {
                float flat = h - radius;
                if (i <= steps)
                    return -flat - radius * Mathf.Tan((steps - i) * Mathf.PI * 0.25f / steps);
                if (i >= steps + inside)
                    return flat + radius * Mathf.Tan((i - steps - inside) * Mathf.PI * 0.25f / steps);
                return Mathf.Lerp(-flat, flat, (i - steps) / (float)inside);
            }
            for (int axis = 0; axis < 3; axis++)
                for (int side = -1; side < 2; side += 2)
                {
                    int across = (axis + 1) % 3, up = (axis + 2) % 3, way = side;
                    Vector3 Start(int column, int row)
                    {
                        Vector3 point = default;
                        point[axis] = way * half[axis];
                        point[across] = Along(column, half[across]);
                        point[up] = Along(row, half[up]);
                        return point;
                    }
                    Sheet(count, count, (column, row) =>
                    {
                        Vector3 point = Start(column, row), core = default;
                        for (int i = 0; i < 3; i++)
                            core[i] = Mathf.Clamp(point[i], radius - half[i], half[i] - radius);
                        Vector3 normal = (point - core).normalized;
                        point = core + normal * radius;
                        float front = Mathf.InverseLerp(-half.z, half.z, point.z);
                        point.x *= Mathf.Lerp(1f, frontX, front);
                        point.y *= Mathf.Lerp(1f, frontY, front);
                        return (center + point, normal);
                    }, (column, row) => color(Start(column, row)), glow);
                }
            return this;
        }

        /// <summary>A round pipe along a curve through the points.</summary>
        public ToyMesh Pipe(Vector3[] spine, Func<float, float> radius, Func<float, Color32> color, int sides = 16, bool closed = false, bool glow = false, int detail = 8)
        {
            int rows = (closed ? spine.Length : spine.Length - 1) * detail, caps = closed ? 0 : 4;
            Vector3 right = Vector3.zero, last = Vector3.zero;
            (Vector3 at, Vector3 way, Vector3 right, Vector3 up)[] frames = new (Vector3, Vector3, Vector3, Vector3)[rows + 1];
            for (int i = 0; i <= rows; i++)
            {
                Vector3 way = (Curve(spine, (i + 0.1f) / rows, closed) - Curve(spine, (i - 0.1f) / rows, closed)).normalized;
                if (i == 0)
                    right = Vector3.Cross(Mathf.Abs(way.y) > 0.9f ? Vector3.right : Vector3.up, way).normalized;
                else
                    right = Vector3.ProjectOnPlane(Quaternion.FromToRotation(last, way) * right, way).normalized;
                last = way;
                frames[i] = (Curve(spine, i / (float)rows, closed), way, right, Vector3.Cross(way, right));
            }
            return Sheet(sides, rows + caps * 2, (column, row) =>
            {
                int on = Mathf.Clamp(row - caps, 0, rows);
                float cap = row < caps ? (row - caps) / (float)caps : row > rows + caps ? (row - rows - caps) / (float)caps : 0f, dome = cap * Mathf.PI * 0.5f, angle = column % sides * Mathf.PI * 2f / sides;
                (Vector3 at, Vector3 way, Vector3 side, Vector3 up) = frames[closed && on == rows ? 0 : on];
                Vector3 round = side * Mathf.Cos(angle) + up * Mathf.Sin(angle), normal = round * Mathf.Cos(dome) + way * Mathf.Sin(dome);
                return (at + normal * radius(on / (float)rows), normal);
            }, (column, row) => color(Mathf.Clamp01((row - caps) / (float)rows)), glow);
        }

        public ToyMesh Pipe(Color32 color, float radius, params Vector3[] spine) => Pipe(spine, _ => radius, _ => color);

        public static Vector3 Curve(Vector3[] points, float along, bool closed = false)
        {
            int count = points.Length;
            float at = closed ? Mathf.Repeat(along, 1f) * count : Mathf.Clamp(along, 0f, 0.99999f) * (count - 1);
            int i = (int)at;
            float t = at - i;
            Vector3 P(int n) => closed ? points[(n + count) % count] : points[Mathf.Clamp(n, 0, count - 1)];
            Vector3 a = P(i - 1), b = P(i), c = P(i + 1), d = P(i + 2);
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
        }

        /// <summary>More points on a smooth line through these.</summary>
        public static Vector2[] Round(int detail, bool closed, params Vector2[] points)
        {
            int count = (closed ? points.Length : points.Length - 1) * detail;
            Vector3[] spine = Array.ConvertAll(points, point => (Vector3)point);
            Vector2[] made = new Vector2[closed ? count : count + 1];
            for (int i = 0; i < made.Length; i++)
                made[i] = Curve(spine, i / (float)count, closed);
            return made;
        }

        /// <summary>The surface of a shape that tells how far away from it a point is. Below zero is inside.</summary>
        public ToyMesh Molded(Bounds bounds, float cell, Func<Vector3, float> away, Color32 color)
        {
            int wide = Mathf.CeilToInt(bounds.size.x / cell) + 1, high = Mathf.CeilToInt(bounds.size.y / cell) + 1, deep = Mathf.CeilToInt(bounds.size.z / cell) + 1;
            float[] values = new float[wide * high * deep];
            int[] points = new int[values.Length], steps = { 1, wide, wide * high };
            Vector3 Corner(int x, int y, int z) => bounds.min + new Vector3(x, y, z) * cell;
            // Far from the surface, one look is enough for a whole piece. Away can be off by a factor of two.
            const int piece = 4;
            for (int pz = 0; pz < deep; pz += piece)
                for (int py = 0; py < high; py += piece)
                    for (int px = 0; px < wide; px += piece)
                    {
                        float middle = away(Corner(px, py, pz) + Vector3.one * (cell * (piece - 1) * 0.5f));
                        bool far = Mathf.Abs(middle) > cell * piece * 2f;
                        for (int z = pz; z < Mathf.Min(pz + piece, deep); z++)
                            for (int y = py; y < Mathf.Min(py + piece, high); y++)
                                for (int x = px; x < Mathf.Min(px + piece, wide); x++)
                                    values[x + y * steps[1] + z * steps[2]] = far ? middle : away(Corner(x, y, z));
                    }

            // One point in every cell the surface goes through, then a face around every edge it crosses
            for (int z = 0; z < deep - 1; z++)
                for (int y = 0; y < high - 1; y++)
                    for (int x = 0; x < wide - 1; x++)
                    {
                        int at = x + y * steps[1] + z * steps[2], crossed = 0;
                        Vector3 sum = Vector3.zero;
                        for (int axis = 0; axis < 3; axis++)
                            for (int side = 0; side < 4; side++)
                            {
                                Vector3 from = Vector3.zero, way = Vector3.zero;
                                from[(axis + 1) % 3] = side & 1;
                                from[(axis + 2) % 3] = side >> 1;
                                way[axis] = 1f;
                                int start = at + (side & 1) * steps[(axis + 1) % 3] + (side >> 1) * steps[(axis + 2) % 3];
                                float a = values[start], b = values[start + steps[axis]];
                                if (a < 0f == b < 0f)
                                    continue;
                                sum += from + way * (a / (a - b));
                                crossed++;
                            }
                        if (crossed == 0)
                            continue;
                        Vector3 point = Corner(x, y, z) + sum / crossed * cell, slope = Vector3.zero;
                        for (int again = 0; again < 2; again++)
                        {
                            float near = cell * 0.1f;
                            for (int axis = 0; axis < 3; axis++)
                            {
                                Vector3 way = Vector3.zero;
                                way[axis] = near;
                                slope[axis] = (away(point + way) - away(point - way)) / (near * 2f);
                            }
                            if (again < 1 && slope.sqrMagnitude > 1e-6f)
                                point -= Vector3.ClampMagnitude(slope * (away(point) / slope.sqrMagnitude), cell * 0.5f);
                        }
                        points[at] = Point(point, slope, color, false);
                    }
            for (int z = 1; z < deep - 1; z++)
                for (int y = 1; y < high - 1; y++)
                    for (int x = 1; x < wide - 1; x++)
                        for (int axis = 0; axis < 3; axis++)
                        {
                            int at = x + y * steps[1] + z * steps[2], a = steps[(axis + 1) % 3], b = steps[(axis + 2) % 3];
                            if (values[at] < 0f == values[at + steps[axis]] < 0f)
                                continue;
                            Face(points[at], points[at - a], points[at - a - b]);
                            Face(points[at], points[at - a - b], points[at - b]);
                        }
            return this;
        }

        /// <summary>A board cut along an outline in the x and y plane, with round edges.</summary>
        public ToyMesh Board(Vector2[] outline, float thick, float bevel, Func<Vector2, bool, Color32> color, bool glow = false)
        {
            int count = outline.Length;
            float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
            float area = 0f;
            for (int i = 0; i < count; i++)
                area += Cross(outline[i], outline[(i + 1) % count]);
            if (area < 0f)
                Array.Reverse(outline = (Vector2[])outline.Clone());
            Vector2[] outward = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                Vector2 way = outline[(i + 1) % count] - outline[(i + count - 1) % count];
                outward[i] = new Vector2(way.y, -way.x).normalized;
            }
            bevel = Mathf.Min(bevel, thick * 0.499f);
            // No further in than the middle of the shape there, or the edge folds over itself
            float[] insets = new float[count];
            for (int i = 0; i < count; i++)
            {
                insets[i] = bevel;
                for (int j = 0; j < count; j++)
                {
                    Vector2 apart = outline[i] - outline[j];
                    float facing = Vector2.Dot(apart, outward[i]);
                    if (facing > apart.sqrMagnitude * 0.01f / bevel)
                        insets[i] = Mathf.Min(insets[i], apart.sqrMagnitude / facing * 0.45f);
                }
            }
            const int steps = 5;
            int rows = steps * 2 + 1;
            (Vector3, Vector3) Edge(int column, int row)
            {
                int i = column % count;
                bool back = row > steps;
                float angle = (back ? rows - row : row) * Mathf.PI * 0.5f / steps, way = back ? -1f : 1f;
                return ((Vector3)(outline[i] - outward[i] * (insets[i] * (1f - Mathf.Sin(angle)))) + Vector3.forward * (way * (thick * 0.5f - bevel * (1f - Mathf.Cos(angle)))), (Vector3)outward[i] * Mathf.Sin(angle) + Vector3.forward * (way * Mathf.Cos(angle)));
            }
            Sheet(count, rows, Edge, (column, row) => color(outline[column % count], row > 0 && row < rows), glow);

            List<int> left = new List<int>();
            Vector2[] flat = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                left.Add(i);
                flat[i] = outline[i] - outward[i] * insets[i];
            }
            int front = vertices.Count;
            for (int side = 1; side > -2; side -= 2)
                for (int i = 0; i < count; i++)
                    Point((Vector3)flat[i] + Vector3.forward * (side * thick * 0.5f), Vector3.forward * side, color(outline[i], false), glow);
            for (int at = 0, missed = 0; left.Count > 2; at++)
            {
                int turned = at % left.Count, a = left[(turned + left.Count - 1) % left.Count], b = left[turned], c = left[(turned + 1) % left.Count];
                bool ear = Cross(flat[b] - flat[a], flat[c] - flat[b]) > 0f;
                for (int i = 0; ear && i < left.Count; i++)
                {
                    int other = left[i];
                    ear = other == a || other == b || other == c || Cross(flat[b] - flat[a], flat[other] - flat[a]) < 0f || Cross(flat[c] - flat[b], flat[other] - flat[b]) < 0f || Cross(flat[a] - flat[c], flat[other] - flat[c]) < 0f;
                }
                if (!ear && missed++ <= left.Count)
                    continue;
                missed = 0;
                Face(front + a, front + b, front + c);
                Face(front + count + a, front + count + b, front + count + c);
                left.RemoveAt(turned);
            }
            return this;
        }

        public ToyMesh Board(Vector2[] outline, float thick, float bevel, Color32 color, bool glow = false) => Board(outline, thick, bevel, (point, edge) => color, glow);

        #region Light

        private static readonly Vector3 key = new Vector3(0.35f, 0.85f, -0.4f).normalized, shine = new Vector3(0.22f, 0.72f, -0.66f).normalized;
        private static readonly AnimationCurve chrome = new AnimationCurve(new Keyframe(-1f, 0.5f), new Keyframe(-0.45f, 0.72f), new Keyframe(-0.08f, 0.1f), new Keyframe(0.18f, 0.3f), new Keyframe(0.5f, 0.8f), new Keyframe(0.76f, 1.38f), new Keyframe(0.9f, 1.1f), new Keyframe(1f, 0.92f));

        private static float Lit(Vector3 normal, ToyFinish finish, float shadow)
        {
            float wrapped = 0.5f + 0.5f * Vector3.Dot(normal, key), light = Mathf.Lerp(0.02f, 0.9f, wrapped), bright = Mathf.Max(0f, Vector3.Dot(normal, shine));
            if (finish == ToyFinish.Metal)
                light = chrome.Evaluate(Vector3.Dot(normal, new Vector3(0.18f, 0.9f, -0.4f)));
            else if (finish == ToyFinish.Gloss)
                light += Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.955f, 0.985f, bright)) * 0.5f + Mathf.Pow(bright, 9f) * 0.12f;
            else if (finish == ToyFinish.Satin)
                light += Mathf.Pow(bright, 14f) * 0.2f;
            return light - shadow * (finish == ToyFinish.Metal ? 0.5f : 0.62f);
        }

        private void Bake()
        {
            if (soft.Count == 0)
                return;
            shadows = plain ? new float[soft.Count] : Shadows();
            for (int i = 0; i < soft.Count; i++)
                uvs[soft[i].vertex] = ToyKit.Tone(soft[i].color, soft[i].ramp, soft[i].glow ? 1f : Lit(soft[i].normal, soft[i].finish, shadows[i]));
            if (turns)
                return;
            shadows = null;
            soft.Clear();
            softOf.Clear();
        }

        // How much of what is around each point is filled, from a rough grid of the whole thing
        private float[] Shadows()
        {
            Bounds bounds = new Bounds(vertices[0], Vector3.zero);
            foreach (Vector3 point in vertices)
                bounds.Encapsulate(point);
            const int most = 44, pad = 7;
            float cell = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z)) / most;
            Vector3 corner = bounds.min - Vector3.one * (cell * pad);
            int wide = most + pad * 2 + 1;
            bool[] filled = new bool[wide * wide * wide];
            for (int i = 0; i < triangles.Count; i += 3)
            {
                Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]] - a, c = vertices[triangles[i + 2]] - a;
                int across = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(b.magnitude, c.magnitude) / cell * 1.4f), 1, 60);
                a = (a - corner) / cell;
                b /= cell * across;
                c /= cell * across;
                for (int u = 0; u <= across; u++)
                    for (int v = 0; v <= across - u; v++)
                        filled[(int)(a.x + b.x * u + c.x * v) + ((int)(a.y + b.y * u + c.y * v) + (int)(a.z + b.z * u + c.z * v) * wide) * wide] = true;
            }
            const int rays = 26;
            Vector3[] ways = new Vector3[rays];
            for (int i = 0; i < rays; i++)
            {
                float up = 1f - (i + 0.5f) * 2f / rays, ring = Mathf.Sqrt(1f - up * up), angle = i * 2.39996f;
                ways[i] = new Vector3(Mathf.Cos(angle) * ring, up, Mathf.Sin(angle) * ring);
            }
            const int steps = 4;
            float[] shadows = new float[soft.Count], offX = new float[rays * steps], offY = new float[rays * steps], offZ = new float[rays * steps];
            for (int i = 0; i < offX.Length; i++)
            {
                Vector3 off = ways[i / steps] * ((i % steps + 1) * 1.1f);
                offX[i] = off.x;
                offY[i] = off.y;
                offZ[i] = off.z;
            }
            for (int i = 0; i < soft.Count; i++)
            {
                Vector3 normal = soft[i].normal, from = (vertices[soft[i].vertex] + normal * (cell * 1.3f) - corner) / cell;
                float blocked = 0f, all = 0f, x = from.x, y = from.y, z = from.z;
                for (int ray = 0; ray < rays; ray++)
                {
                    float facing = ways[ray].x * normal.x + ways[ray].y * normal.y + ways[ray].z * normal.z;
                    if (facing < 0.25f)
                        continue;
                    all += facing;
                    for (int step = 0; step < steps; step++)
                    {
                        int at = ray * steps + step;
                        if (!filled[(int)(x + offX[at]) + ((int)(y + offY[at]) + (int)(z + offZ[at]) * wide) * wide])
                            continue;
                        blocked += facing * (0.95f - step * 0.2f);
                        break;
                    }
                }
                shadows[i] = blocked / all;
            }
            return shadows;
        }

        // The dark line around a pet is the same shape a bit bigger, seen from the inside
        private void Outline()
        {
            if (hull != null || soft.Count == 0)
                return;
            hull = new List<int>();
            Dictionary<Vector3Int, Vector3> ways = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 at) => Vector3Int.RoundToInt(at * 20000f);
            foreach (Soft one in soft)
            {
                ways.TryGetValue(Key(vertices[one.vertex]), out Vector3 sum);
                ways[Key(vertices[one.vertex])] = sum + one.normal;
            }
            Dictionary<int, int> grown = new Dictionary<int, int>();
            for (int i = 0; i < softTriangles.Count; i += 3)
            {
                if (soft[softOf[softTriangles[i]]].line <= 0f)
                    continue;
                for (int n = 0; n < 3; n++)
                {
                    int vertex = softTriangles[i + n];
                    if (!grown.TryGetValue(vertex, out int made))
                    {
                        Soft one = soft[softOf[vertex]];
                        grown[vertex] = made = vertices.Count;
                        vertices.Add(vertices[vertex] + ways[Key(vertices[vertex])].normalized * one.line);
                        uvs.Add(ToyKit.Ink(one.color, one.ramp));
                    }
                    hull.Add(made);
                }
            }
            if (hull.Count == 0)
                hull = null;
        }

        #endregion
    }
}
