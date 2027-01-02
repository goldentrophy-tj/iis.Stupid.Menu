/*
 * ii's Stupid Menu  Modules/Classes/Minigames/MiniPaint.cs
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

using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames
{
    /// <summary>One touch of the brush. The place is measured on the gorilla as it stands before any bone moves, in bytes, the same way it is sent.</summary>
    public struct MiniDot
    {
        public byte x, y, z, size;
        public Color32 color;

        private const float Half = 0.66f;
        private static readonly Vector3 middle = new Vector3(0f, -0.19f, 0f);

        public static MiniDot At(Vector3 point, float size, Color32 color)
        {
            Vector3 way = (point - middle) / Half;
            return new MiniDot { x = Pack(way.x), y = Pack(way.y), z = Pack(way.z), size = (byte)Mathf.Clamp(Mathf.RoundToInt(size * 1000f), Smallest, Biggest), color = color };
        }

        public const int Smallest = 12, Biggest = 130;
        private static byte Pack(float way) => (byte)Mathf.Clamp(Mathf.RoundToInt((way + 1f) * 127.5f), 0, 255);
        public Vector3 Point => middle + new Vector3(x / 127.5f - 1f, y / 127.5f - 1f, z / 127.5f - 1f) * Half;
        public float Size => size * 0.001f;
    }

    /// <summary>What someone has painted on. Everyone keeps the same list.</summary>
    public sealed class MiniCoat
    {
        public const int Most = 1200;
        public Color32 fill;
        public readonly List<MiniDot> dots = new List<MiniDot>();
        /// <summary>Goes up when the whole coat was painted over.</summary>
        public int fills;
        // How much more may come from them right now, so nobody can flood the others
        public float budget = 300f, budgetAt;

        public void Fill(Color32 color)
        {
            fill = color;
            dots.Clear();
            fills++;
        }

        public bool Spend(float now, float amount)
        {
            budget = Mathf.Min(300f, budget + Mathf.Max(0f, now - budgetAt) * 150f);
            budgetAt = now;
            if (budget < amount)
                return false;
            budget -= amount;
            return true;
        }
    }

    /// <summary>Knows where every pixel of the texture is on the gorilla, so a round dot also goes over the seams.</summary>
    public sealed class MiniPainter
    {
        public const int Side = 512;
        // The texture coordinates of the gorilla go from 0 to 2
        public const float Span = 2f;
        private const int Cells = 16;
        private const float CellSize = 0.1f;
        private static readonly Vector3 corner = new Vector3(-0.8f, -1f, -0.8f);

        private readonly Vector3[] points;
        private readonly int[] triangles;
        private readonly List<int> pixels = new List<int>();
        private readonly List<Vector3> places = new List<Vector3>(), normals = new List<Vector3>();
        private readonly List<int>[] cells = new List<int>[Cells * Cells * Cells];

        public int Count => pixels.Count;

        public MiniPainter(Vector3[] points, Vector2[] uvs, int[] triangles)
        {
            this.points = points;
            this.triangles = triangles;
            int[] owner = new int[Side * Side];
            for (int i = 0; i + 2 < triangles.Length; i += 3)
                Raster(i, uvs, owner);

            // Two more pixels around every piece, so nothing else shines through at the seams
            List<int> edge = new List<int>(pixels);
            for (int round = 0; round < 2; round++)
            {
                List<int> next = new List<int>();
                foreach (int pixel in edge)
                {
                    int x = pixel % Side, y = pixel / Side, from = owner[pixel] - 1;
                    for (int way = 0; way < 4; way++)
                    {
                        int nextX = x + (way == 0 ? 1 : way == 1 ? -1 : 0), nextY = y + (way == 2 ? 1 : way == 3 ? -1 : 0), at = nextY * Side + nextX;
                        if (nextX < 0 || nextY < 0 || nextX >= Side || nextY >= Side || owner[at] != 0)
                            continue;
                        Add(at, places[from], normals[from], owner);
                        next.Add(at);
                    }
                }
                edge = next;
            }

            for (int i = 0; i < places.Count; i++)
            {
                int cell = CellOf(places[i]);
                (cells[cell] ?? (cells[cell] = new List<int>())).Add(i);
            }
        }

        private void Add(int pixel, Vector3 place, Vector3 normal, int[] owner)
        {
            pixels.Add(pixel);
            places.Add(place);
            normals.Add(normal);
            owner[pixel] = pixels.Count;
        }

        private void Raster(int first, Vector2[] uvs, int[] owner)
        {
            int one = triangles[first], two = triangles[first + 1], three = triangles[first + 2];
            Vector2 a = uvs[one] * (Side / Span), b = uvs[two] * (Side / Span), c = uvs[three] * (Side / Span);
            float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
            Vector3 normal = Vector3.Cross(points[two] - points[one], points[three] - points[one]).normalized;
            if (Mathf.Abs(area) < 1e-6f || normal == Vector3.zero)
                return;
            int left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)))), right = Mathf.Min(Side - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
            int low = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)))), high = Mathf.Min(Side - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
            for (int y = low; y <= high; y++)
                for (int x = left; x <= right; x++)
                {
                    float atX = x + 0.5f - a.x, atY = y + 0.5f - a.y;
                    float second = (atX * (c.y - a.y) - (c.x - a.x) * atY) / area, third = ((b.x - a.x) * atY - atX * (b.y - a.y)) / area;
                    if (second < 0f || third < 0f || second + third > 1f || owner[y * Side + x] != 0)
                        continue;
                    Add(y * Side + x, points[one] + (points[two] - points[one]) * second + (points[three] - points[one]) * third, normal, owner);
                }
        }

        private static int CellOf(Vector3 place) => One(place.x - corner.x) + One(place.y - corner.y) * Cells + One(place.z - corner.z) * Cells * Cells;
        private static int One(float way) => Mathf.Clamp((int)(way / CellSize), 0, Cells - 1);

        public static void Fill(Color32[] picture, Color32 color)
        {
            color.a = 255;
            for (int i = 0; i < picture.Length; i++)
                picture[i] = color;
        }

        public void Paint(Color32[] picture, MiniDot dot)
        {
            Vector3 at = dot.Point;
            float size = dot.Size, best = float.MaxValue;
            Color32 color = dot.color;
            color.a = 255;
            int lowX = One(at.x - size - corner.x), highX = One(at.x + size - corner.x), lowY = One(at.y - size - corner.y), highY = One(at.y + size - corner.y), lowZ = One(at.z - size - corner.z), highZ = One(at.z + size - corner.z);
            // The side of the body it was put on is the one of the closest pixel, so a dot on the chest does not come out at the back
            Vector3 normal = Vector3.zero;
            for (int round = 0; round < 2; round++)
                for (int z = lowZ; z <= highZ; z++)
                    for (int y = lowY; y <= highY; y++)
                        for (int x = lowX; x <= highX; x++)
                        {
                            List<int> cell = cells[x + y * Cells + z * Cells * Cells];
                            if (cell == null)
                                continue;
                            foreach (int i in cell)
                            {
                                float away = (places[i] - at).sqrMagnitude;
                                if (round == 0)
                                {
                                    if (away >= best)
                                        continue;
                                    best = away;
                                    normal = normals[i];
                                }
                                else if (away < size * size && Vector3.Dot(normals[i], normal) > -0.1f)
                                    picture[pixels[i]] = color;
                            }
                        }
        }

        /// <summary>Where a line first meets the gorilla.</summary>
        public bool Hit(Vector3 from, Vector3 way, float most, out Vector3 point)
        {
            float near = most;
            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                Vector3 a = points[triangles[i]], one = points[triangles[i + 1]] - a, two = points[triangles[i + 2]] - a, side = Vector3.Cross(way, two);
                float size = Vector3.Dot(one, side);
                // Only the front of it
                if (size < 1e-9f)
                    continue;
                Vector3 off = from - a;
                float u = Vector3.Dot(off, side) / size;
                if (u < 0f || u > 1f)
                    continue;
                Vector3 up = Vector3.Cross(off, one);
                float v = Vector3.Dot(way, up) / size;
                if (v < 0f || u + v > 1f)
                    continue;
                float away = Vector3.Dot(two, up) / size;
                if (away > 0f && away < near)
                    near = away;
            }
            point = from + way * near;
            return near < most;
        }
    }
}