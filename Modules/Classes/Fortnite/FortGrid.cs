/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortGrid.cs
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

namespace iiMenu.Modules.Classes.Fortnite
{
    public enum FortKind : byte { Wall, Floor, Stair, Roof }

    /// <summary>One side or edge of a cell and which of its points a piece touches.</summary>
    public struct FortLink
    {
        public Vector3Int cell;
        public int axis, points;

        public long Key(Vector3Int at) => FortGrid.Key(at + cell, axis);

        /// <summary>Two pieces hold each other when they share a point on the same side, or more than one on the same edge.</summary>
        public bool Joins(int other)
        {
            int both = points & other;
            return axis < 3 ? both != 0 : (both & both - 1) != 0;
        }
    }

    public sealed class FortShape
    {
        public string name, tiles;
        public FortKind kind;
        public byte index;
        /// <summary>From 1 to 9, how much there is of it. It decides the health.</summary>
        public int size;
        /// <summary>Which model it uses, and if that one is flipped.</summary>
        public int part;
        public bool mirrored;
        public FortLink[][] links;
    }

    /// <summary>The building grid and the edits of Fortnite. Shapes, tiles, sizes and links are the ones in its game files (EMP_* and PBWA_*).</summary>
    public static class FortGrid
    {
        public const int DoorPart = 32;
        public static readonly Vector3 Cell = new Vector3(5.12f, 3.84f, 5.12f) * Fort.World;
        public static readonly Vector3Int[] Ways = { new Vector3Int(0, 0, 1), new Vector3Int(1, 0, 0), new Vector3Int(0, 0, -1), new Vector3Int(-1, 0, 0) };

        private static Dictionary<FortShape, int[]> faces;

        // Sides: front (toward -Z), left, back, right, top, bottom
        public static readonly List<FortShape> Shapes = new List<FortShape>
        {
            S("Solid", FortKind.Wall, "111111111", 9, 0xfc63f, 0x84210, 0x0, 0x8421, 0x1f00000, 0x1f00000),
            S("DoorC", FortKind.Wall, "111101101", 8, 0xfc63f, 0x84210, 0x0, 0x8421, 0x1f00000, 0x1f00000),
            S("DoorSide", FortKind.Wall, "111011011", 8, 0xfc63f, 0x84210, 0x0, 0x8421, 0x1f00000, 0x1f00000),
            S("DoorS", FortKind.Wall, "111010011", 7, 0xfc63f, 0x84210, 0x0, 0x8421, 0x1f00000, 0x1f00000),
            S("WindowC", FortKind.Wall, "111101111", 8, 0xfc63f, 0x84210, 0x0, 0x8421, 0x1f00000, 0x1f00000),
            S("WindowSide", FortKind.Wall, "111011111", 8, 0xfc63f, 0x84210, 0x0, 0x8421, 0x1f00000, 0x1f00000),
            S("Windows", FortKind.Wall, "111010111", 7, 0xfc63f, 0x84210, 0x0, 0x8421, 0x1f00000, 0x1f00000),
            S("Archway", FortKind.Wall, "111101000", 7, 0x8c63f, 0x84210, 0x0, 0x8421, 0x1f00000, 0x1100000),
            S("ArchwayLarge", FortKind.Wall, "111001001", 6, 0xc423f, 0x210, 0x0, 0x8421, 0x1f00000, 0x1800000),
            S("ArchwayLargeSupport", FortKind.Wall, "001001001", 3, 0xc4218, 0x0, 0x0, 0x8421, 0x1800000, 0x1800000),
            S("Brace", FortKind.Wall, "111011001", 7, 0x8421f, 0x10, 0x0, 0x8421, 0x1f00000, 0x1000000),
            S("RoofWall", FortKind.Wall, "100110111", 7, 0xf8421, 0x84210, 0x0, 0x8000, 0x100000, 0x1f00000),
            S("HalfWallS", FortKind.Wall, "000111111", 6, 0xfc620, 0x84200, 0x0, 0x8420, 0x0, 0x1f00000),
            S("HalfWallDoor", FortKind.Wall, "000101101", 5, 0xfc620, 0x84200, 0x0, 0x8420, 0x0, 0x1f00000),
            S("HalfWallDoorS", FortKind.Wall, "000011011", 5, 0xfc620, 0x84200, 0x0, 0x8420, 0x0, 0x1f00000),
            S("HalfWallHalf", FortKind.Wall, "000100100", 4, 0x18420, 0x84200, 0x0, 0x0, 0x0, 0x300000),
            S("QuarterWallS", FortKind.Wall, "000000111", 3, 0xfc400, 0x84000, 0x0, 0x8400, 0x0, 0x1f00000),
            S("QuarterWallHalf", FortKind.Wall, "000000110", 2, 0x78400, 0x84000, 0x0, 0x0, 0x0, 0xf00000),
            S("Floor", FortKind.Floor, "1111", 7, 0xf8000, 0xf8000, 0xf8000, 0xf8000, 0x0, 0x1f8d63f),
            S("BalconyI", FortKind.Floor, "1011", 6, 0xf8000, 0xf8000, 0xe0000, 0x38000, 0x0, 0x1f8d427),
            S("BalconyS", FortKind.Floor, "0011", 4, 0xf8000, 0xe0000, 0x0, 0x38000, 0x0, 0x1f8d400),
            S("BalconyD", FortKind.Floor, "1001", 4, 0xe0000, 0x38000, 0xe0000, 0x38000, 0x0, 0x1c85427),
            S("BalconyO", FortKind.Floor, "0010", 2, 0x38000, 0xe0000, 0x0, 0x0, 0x0, 0x709400),
            S("StairW", FortKind.Stair, "2211", 7, 0xf8000, 0x80001, 0x1f, 0x8010, 0x1f, 0x1f00000),
            S("StairF", FortKind.Stair, "2010", 4, 0x38000, 0x80001, 0x1c, 0x0, 0x7, 0x700000),
            S("StairT", FortKind.Stair, "2310", 5, 0x38000, 0x80420, 0x4201, 0x1c, 0x4210, 0x700000),
            S("StairR", FortKind.Stair, "2314", 6, 0x3801c, 0x80420, 0x4620, 0x4201, 0x1c00000, 0x700000),
            S("RoofC", FortKind.Roof, "0000", 7, 0xf8000, 0xf8000, 0xf8000, 0xf8000, 0x1000, 0x1f8c63f),
            S("RoofO", FortKind.Roof, "0100", 7, 0xf8000, 0xf8000, 0x80001, 0x8010, 0x10, 0x1f08421),
            S("RoofS", FortKind.Roof, "1100", 7, 0xf8000, 0x80001, 0x1f, 0x8010, 0x1f, 0x1f00000),
            S("RoofD", FortKind.Roof, "1001", 7, 0x8010, 0x80001, 0x8010, 0x80001, 0x1001001, 0x100010),
            S("RoofI", FortKind.Roof, "1101", 7, 0x8010, 0x80001, 0x1f, 0x1f, 0x108421f, 0x100000),
        };

        private static readonly byte[] plain = new byte[4];

        static FortGrid()
        {
            int count = Shapes.Count;
            for (int i = 0; i < count; i++)
            {
                FortShape shape = Shapes[i];
                shape.index = (byte)i;
                shape.part = i;
                if (shape.kind != FortKind.Stair || shape.name == "StairW")
                    continue;
                FortShape other = new FortShape { name = shape.name, kind = shape.kind, size = shape.size, index = (byte)Shapes.Count, part = i, mirrored = true, links = new FortLink[4][], tiles = Flip(shape.tiles) };
                for (int turn = 0; turn < 4; turn++)
                    other.links[turn] = Links(faces[shape], turn, true);
                Shapes.Add(other);
            }
            foreach (FortShape shape in Shapes)
                if (shape.name == "Solid" || shape.name == "Floor" || shape.name == "StairW" || shape.name == "RoofC")
                    plain[(int)shape.kind] = shape.index;
            faces.Clear();
        }

        /// <summary>The piece before any edit.</summary>
        public static FortShape Plain(FortKind kind) => Shapes[plain[(int)kind]];

        private static FortShape S(string name, FortKind kind, string tiles, int size, params int[] sides)
        {
            FortShape shape = new FortShape { name = name, kind = kind, tiles = tiles, size = size, links = new FortLink[4][] };
            faces ??= new Dictionary<FortShape, int[]>();
            faces[shape] = sides;
            for (int turn = 0; turn < 4; turn++)
                shape.links[turn] = Links(sides, turn, false);
            return shape;
        }

        private static FortLink[] Links(int[] sides, int turn, bool mirror)
        {
            Dictionary<(Vector3Int, int), int> found = new Dictionary<(Vector3Int, int), int>();
            for (int side = 0; side < 6; side++)
                for (int bit = 0; bit < 25; bit++)
                {
                    if ((sides[side] >> bit & 1) == 0)
                        continue;
                    int column = bit % 5, height = 3 - bit / 5;
                    Vector3Int point, normal;
                    switch (side)
                    {
                        case 0: point = new Vector3Int(column, height, 0); normal = new Vector3Int(0, 0, -1); break;
                        case 1: point = new Vector3Int(0, height, 4 - column); normal = new Vector3Int(-1, 0, 0); break;
                        case 2: point = new Vector3Int(4 - column, height, 4); normal = new Vector3Int(0, 0, 1); break;
                        case 3: point = new Vector3Int(4, height, column); normal = new Vector3Int(1, 0, 0); break;
                        case 4: point = new Vector3Int(column, 3, 4 - bit / 5); normal = new Vector3Int(0, 1, 0); break;
                        default: point = new Vector3Int(column, 0, 4 - bit / 5); normal = new Vector3Int(0, -1, 0); break;
                    }
                    if (mirror)
                    {
                        point.x = 4 - point.x;
                        normal.x = -normal.x;
                    }
                    for (int i = 0; i < turn; i++)
                    {
                        point = new Vector3Int(point.z, point.y, 4 - point.x);
                        normal = new Vector3Int(normal.z, normal.y, -normal.x);
                    }
                    int axis = normal.x != 0 ? 0 : normal.y != 0 ? 1 : 2;
                    Add(Vector3Int.Max(normal, Vector3Int.zero), axis, axis == 0 ? point.y * 5 + point.z : axis == 1 ? point.z * 5 + point.x : point.y * 5 + point.x);

                    bool x = point.x % 4 == 0, y = point.y % 3 == 0, z = point.z % 4 == 0;
                    Vector3Int corner = new Vector3Int(point.x / 4, point.y / 3, point.z / 4);
                    if (y && z)
                        Add(new Vector3Int(0, corner.y, corner.z), 4, point.x);
                    if (x && z)
                        Add(new Vector3Int(corner.x, 0, corner.z), 5, point.y);
                    if (x && y)
                        Add(new Vector3Int(corner.x, corner.y, 0), 6, point.z);
                }

            void Add(Vector3Int cell, int axis, int spot)
            {
                found.TryGetValue((cell, axis), out int points);
                found[(cell, axis)] = points | 1 << spot;
            }

            List<FortLink> links = new List<FortLink>();
            foreach (KeyValuePair<(Vector3Int cell, int axis), int> one in found)
                links.Add(new FortLink { cell = one.Key.cell, axis = one.Key.axis, points = one.Value });
            links.RemoveAll(link => !link.Joins(link.points));
            return links.ToArray();
        }

        public static long Key(Vector3Int cell, int axis) => (long)axis << 60 | (long)(cell.x & 0xFFFFF) << 40 | (long)(cell.y & 0xFFFFF) << 20 | (long)(cell.z & 0xFFFFF);

        /// <summary>Only one piece fits in each of these. Stairs and roofs share the middle of the cell.</summary>
        public static long Slot(FortKind kind, Vector3Int cell, int turn)
        {
            if (kind == FortKind.Floor)
                return Key(cell, 1);
            if (kind != FortKind.Wall)
                return Key(cell, 3);
            if (turn >= 2)
                cell -= Ways[turn];
            return Key(cell, turn % 2 == 0 ? 2 : 0);
        }

        public static Vector3Int CellOf(Vector3 point) => new Vector3Int(Mathf.FloorToInt(point.x / Cell.x), Mathf.FloorToInt(point.y / Cell.y), Mathf.FloorToInt(point.z / Cell.z));

        public static Quaternion Rotation(int turn) => Quaternion.Euler(0f, turn * 90f, 0f);

        /// <summary>Where the model goes. Walls stand on the near side of their cell, the rest in the middle of it.</summary>
        public static Vector3 Position(FortKind kind, Vector3Int cell, int turn)
        {
            Vector3 middle = new Vector3((cell.x + 0.5f) * Cell.x, cell.y * Cell.y, (cell.z + 0.5f) * Cell.z);
            return kind == FortKind.Wall ? middle - (Vector3)Ways[turn] * (Cell.x * 0.5f) : middle;
        }

        public static int TurnOf(Vector3 way) => Mathf.Abs(way.x) > Mathf.Abs(way.z) ? way.x > 0f ? 1 : 3 : way.z > 0f ? 0 : 2;

        private static string Flip(string t) => t.Length == 9 ? $"{t[2]}{t[1]}{t[0]}{t[5]}{t[4]}{t[3]}{t[8]}{t[7]}{t[6]}" : $"{t[1]}{t[0]}{t[3]}{t[2]}";
        private static string Spin(string t) => $"{t[2]}{t[0]}{t[3]}{t[1]}";

        /// <summary>The shape the tiles make. False when the game has none for them.</summary>
        public static bool Match(FortKind kind, string tiles, ref Vector3Int cell, ref int turn, out FortShape shape)
        {
            foreach (FortShape one in Shapes)
            {
                shape = one;
                if (one.kind != kind)
                    continue;
                if (kind == FortKind.Wall)
                {
                    if (one.tiles == tiles)
                        return true;
                    if (Flip(one.tiles) != tiles)
                        continue;
                    // The other hand of a wall is the same wall seen from behind
                    cell -= Ways[turn];
                    turn = (turn + 2) % 4;
                    return true;
                }
                string turned = one.tiles;
                for (int i = 0; i < 4; i++)
                {
                    if (turned == tiles)
                    {
                        turn = (turn + i) % 4;
                        return true;
                    }
                    turned = Spin(turned);
                }
            }
            shape = null;
            return false;
        }

        /// <summary>The tiles of stairs that were drawn as a path. No path is the full ramp.</summary>
        public static string Path(List<int> path)
        {
            if (path.Count == 0)
                return Plain(FortKind.Stair).tiles;
            char[] tiles = { '0', '0', '0', '0' };
            for (int i = 0; i < path.Count; i++)
                tiles[path[i]] = (char)('1' + i);
            return new string(tiles);
        }

        private static readonly int[] wood = { 90, 95, 100, 115, 120, 125, 140, 145, 150 }, stone = { 140, 150, 160, 210, 220, 230, 280, 290, 300 }, metal = { 200, 220, 240, 330, 350, 370, 460, 480, 500 };

        public static float MaxHealth(FortMat mat, int size) => (mat == FortMat.Wood ? wood : mat == FortMat.Stone ? stone : metal)[size - 1];
        public static float StartHealth(FortMat mat) => mat == FortMat.Wood ? 0.6f : mat == FortMat.Stone ? 0.333f : 0.22f;
        public static float BuildTime(FortMat mat) => mat == FortMat.Wood ? 4f : mat == FortMat.Stone ? 12f : 25f;
    }
}
