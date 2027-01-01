/*
 * ii's Stupid Menu  Libraries/Core/ModelFile.cs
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
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEngine;

namespace iiMenu.Libraries.Core
{
    /// <summary>
    /// Reads STL, OBJ, FBX and G-code files into triangles, and turns those into a grid of blocks.
    /// </summary>
    public sealed class ModelFile
    {
        public static readonly string[] Extensions = { ".stl", ".obj", ".fbx", ".gcode", ".gco", ".g" };

        private const int MaxCells = 8000000;

        /// <summary>
        /// Three points per triangle, Y up. G-code lines are triangles whose last two points are the same.
        /// </summary>
        public readonly List<Vector3> Points = new List<Vector3>();

        public struct Block
        {
            public int Shape;
            public Vector3 Center;
            public int Up;
            public int Forward;
        }

        public sealed class Grid
        {
            public int X, Y, Z;
            public bool[] Surface;
            public bool[] Solid;

            public int Index(int x, int y, int z) => x + X * (z + Z * y);
        }

        public static ModelFile Load(string path)
        {
            ModelFile model = new ModelFile();
            byte[] data = File.ReadAllBytes(path);

            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".stl":
                    model.ReadStl(data);
                    break;
                case ".obj":
                    model.ReadObj(data);
                    break;
                case ".fbx":
                    model.ReadFbx(data);
                    break;
                case ".gcode":
                case ".gco":
                case ".g":
                    model.ReadGcode(data);
                    break;
                default:
                    throw new InvalidDataException("This file type is not supported.");
            }

            if (model.Points.Count == 0)
                throw new InvalidDataException("There is no model in this file.");

            return model;
        }

        private static bool Finite(Vector3 v) =>
            !float.IsNaN(v.x + v.y + v.z) && !float.IsInfinity(v.x + v.y + v.z);

        private static Vector3 FromZUp(Vector3 v) => new Vector3(v.x, v.z, v.y);
        private static Vector3 FromYUp(Vector3 v) => new Vector3(v.x, v.y, -v.z);

        private void Add(Vector3 a, Vector3 b, Vector3 c)
        {
            if (!Finite(a) || !Finite(b) || !Finite(c)) return;

            Points.Add(a);
            Points.Add(b);
            Points.Add(c);
        }

        private static float Number(string text) =>
            float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

        private static IEnumerable<string> Lines(byte[] data)
        {
            using StreamReader reader = new StreamReader(new MemoryStream(data));
            string line;
            while ((line = reader.ReadLine()) != null)
                yield return line;
        }

        private static readonly char[] Blank = { ' ', '\t' };

        private static string[] Words(string line) =>
            line.Split(Blank, StringSplitOptions.RemoveEmptyEntries);

        #region STL / OBJ
        private void ReadStl(byte[] data)
        {
            if (data.Length >= 84 && 84 + BitConverter.ToUInt32(data, 80) * 50L <= data.Length && BitConverter.ToUInt32(data, 80) > 0)
            {
                uint count = BitConverter.ToUInt32(data, 80);
                Vector3 Read(int at) => FromZUp(new Vector3(BitConverter.ToSingle(data, at), BitConverter.ToSingle(data, at + 4), BitConverter.ToSingle(data, at + 8)));

                for (int i = 0; i < count; i++)
                {
                    int at = 84 + i * 50 + 12;
                    Add(Read(at), Read(at + 12), Read(at + 24));
                }
                return;
            }

            List<Vector3> corners = new List<Vector3>();
            foreach (string line in Lines(data))
            {
                string[] words = Words(line);
                if (words.Length < 4 || !words[0].Equals("vertex", StringComparison.OrdinalIgnoreCase)) continue;

                corners.Add(FromZUp(new Vector3(Number(words[1]), Number(words[2]), Number(words[3]))));
                if (corners.Count < 3) continue;

                Add(corners[0], corners[1], corners[2]);
                corners.Clear();
            }
        }

        private void ReadObj(byte[] data)
        {
            List<Vector3> vertices = new List<Vector3>();
            List<int> face = new List<int>();

            foreach (string line in Lines(data))
            {
                string[] words = Words(line);
                if (words.Length < 4) continue;

                if (words[0] == "v")
                    vertices.Add(FromYUp(new Vector3(Number(words[1]), Number(words[2]), Number(words[3]))));
                else if (words[0] == "f")
                {
                    face.Clear();
                    for (int i = 1; i < words.Length; i++)
                    {
                        int index = int.Parse(words[i].Split('/')[0], CultureInfo.InvariantCulture);
                        face.Add(index < 0 ? vertices.Count + index : index - 1);
                    }
                    AddFace(vertices, face);
                }
            }
        }

        private void AddFace(List<Vector3> vertices, List<int> face)
        {
            if (face.Any(index => index < 0 || index >= vertices.Count)) return;

            for (int i = 2; i < face.Count; i++)
                Add(vertices[face[0]], vertices[face[i - 1]], vertices[face[i]]);
        }
        #endregion

        #region G-code
        private static readonly string[] SkippedParts = { "skirt", "brim", "support", "tower", "custom" };

        private void ReadGcode(byte[] data)
        {
            List<string> lines = Lines(data).ToList();

            string PartOf(string line)
            {
                string text = line.TrimStart(';', ' ');
                if (!line.StartsWith(";")) return null;
                if (text.StartsWith("TYPE:", StringComparison.OrdinalIgnoreCase)) return text.Substring(5).ToLowerInvariant();
                return text.StartsWith("FEATURE:", StringComparison.OrdinalIgnoreCase) ? text.Substring(8).ToLowerInvariant() : null;
            }

            // Slicers that label their parts put the start line before the first label
            bool skip = lines.Any(line => PartOf(line) != null);
            bool absolute = true, absoluteExtruder = true;
            Vector3 position = Vector3.zero;
            float extruded = 0f;

            foreach (string raw in lines)
            {
                string part = PartOf(raw);
                if (part != null)
                {
                    skip = SkippedParts.Any(part.Contains);
                    continue;
                }

                string[] words = Words(raw.Split(';')[0].ToUpperInvariant());
                if (words.Length == 0) continue;

                float? Value(char letter)
                {
                    for (int i = 1; i < words.Length; i++)
                        if (words[i][0] == letter && float.TryParse(words[i].Substring(1), NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
                            return value;
                    return null;
                }

                switch (words[0])
                {
                    case "G90": absolute = true; break;
                    case "G91": absolute = false; break;
                    case "M82": absoluteExtruder = true; break;
                    case "M83": absoluteExtruder = false; break;
                    case "G28": position = Vector3.zero; break;
                    case "G92":
                        extruded = Value('E') ?? extruded;
                        position = new Vector3(Value('X') ?? position.x, Value('Y') ?? position.y, Value('Z') ?? position.z);
                        break;
                    case "G0": case "G00": case "G1": case "G01":
                    case "G2": case "G02": case "G3": case "G03":
                    {
                        Vector3 origin = absolute ? Vector3.zero : position;
                        Vector3 target = new Vector3(
                            Value('X') + origin.x ?? position.x,
                            Value('Y') + origin.y ?? position.y,
                            Value('Z') + origin.z ?? position.z);

                        float? e = Value('E');
                        bool extrudes = e.HasValue && (absoluteExtruder ? e.Value > extruded : e.Value > 0f);
                        if (e.HasValue && absoluteExtruder) extruded = e.Value;

                        if (extrudes && !skip)
                        {
                            char kind = words[0][words[0].Length - 1];
                            if (kind == '2' || kind == '3')
                                AddArc(position, target, Value('I') ?? 0f, Value('J') ?? 0f, kind == '2');
                            else if (target != position)
                                Add(FromZUp(position), FromZUp(target), FromZUp(target));
                        }
                        position = target;
                        break;
                    }
                }
            }
        }

        private void AddArc(Vector3 from, Vector3 to, float i, float j, bool clockwise)
        {
            Vector3 center = new Vector3(from.x + i, from.y + j, from.z);
            float radius = Mathf.Sqrt(i * i + j * j);
            float start = Mathf.Atan2(from.y - center.y, from.x - center.x);
            float sweep = Mathf.Atan2(to.y - center.y, to.x - center.x) - start;

            if (clockwise && sweep >= -0.0001f) sweep -= Mathf.PI * 2f;
            if (!clockwise && sweep <= 0.0001f) sweep += Mathf.PI * 2f;

            const int steps = 16;
            Vector3 last = from;
            for (int step = 1; step <= steps; step++)
            {
                float t = step / (float)steps, angle = start + sweep * t;
                Vector3 next = step == steps || radius == 0f ? to : new Vector3(center.x + Mathf.Cos(angle) * radius, center.y + Mathf.Sin(angle) * radius, Mathf.Lerp(from.z, to.z, t));
                Add(FromZUp(last), FromZUp(next), FromZUp(next));
                last = next;
            }
        }
        #endregion

        #region FBX
        private sealed class Node
        {
            public string Name;
            public readonly List<object> Values = new List<object>();
            public readonly List<Node> Children = new List<Node>();

            public Node Child(string name) => Children.FirstOrDefault(child => child.Name == name);

            public double[] Numbers()
            {
                if (Values.Count == 1 && Values[0] is double[] array) return array;

                // The text format keeps arrays in a child named "a"
                Node inner = Child("a");
                return (inner ?? this).Values.OfType<double>().ToArray();
            }

            public Vector3? Property(string name)
            {
                Node property = Child("Properties70")?.Children.FirstOrDefault(p => p.Values.Count >= 7 && p.Values[0] as string == name);
                if (property == null) return null;

                double[] numbers = property.Values.Skip(4).OfType<double>().ToArray();
                return numbers.Length < 3 ? (Vector3?)null : new Vector3((float)numbers[0], (float)numbers[1], (float)numbers[2]);
            }

            public double? Single(string name) =>
                Child("Properties70")?.Children.FirstOrDefault(p => p.Values.Count >= 5 && p.Values[0] as string == name)?.Values[4] as double?;
        }

        private void ReadFbx(byte[] data)
        {
            Node root = Encoding.ASCII.GetString(data, 0, Math.Min(18, data.Length)) == "Kaydara FBX Binary" ? ReadBinaryFbx(data) : ReadTextFbx(data);

            Node objects = root.Child("Objects");
            if (objects == null) return;

            bool zUp = root.Child("GlobalSettings")?.Single("UpAxis") == 2d;

            Dictionary<double, Node> models = new Dictionary<double, Node>();
            foreach (Node node in objects.Children)
                if (node.Name == "Model" && node.Values.Count > 0 && node.Values[0] is double id)
                    models[id] = node;

            ILookup<double, double> parents = (root.Child("Connections")?.Children ?? new List<Node>())
                .Where(c => c.Values.Count >= 3 && c.Values[1] is double && c.Values[2] is double)
                .ToLookup(c => (double)c.Values[1], c => (double)c.Values[2]);

            foreach (Node geometry in objects.Children.Where(node => node.Name == "Geometry"))
            {
                double[] numbers = geometry.Child("Vertices")?.Numbers();
                double[] indices = geometry.Child("PolygonVertexIndex")?.Numbers();
                if (numbers == null || indices == null) continue;

                double[] owners = geometry.Values.Count > 0 && geometry.Values[0] is double geometryId
                    ? parents[geometryId].Where(models.ContainsKey).ToArray()
                    : new double[0];

                if (owners.Length == 0)
                    AddFbxMesh(numbers, indices, Matrix4x4.identity, zUp);

                foreach (double owner in owners)
                {
                    Node model = models[owner];
                    Matrix4x4 matrix = Transform(model.Property("GeometricTranslation"), null, model.Property("GeometricRotation"), model.Property("GeometricScaling"));

                    double current = owner;
                    for (int depth = 0; depth < 64; depth++)
                    {
                        Node node = models[current];
                        matrix = Transform(node.Property("Lcl Translation"), node.Property("PreRotation"), node.Property("Lcl Rotation"), node.Property("Lcl Scaling")) * matrix;

                        double[] above = parents[current].Where(models.ContainsKey).ToArray();
                        if (above.Length == 0) break;
                        current = above[0];
                    }

                    AddFbxMesh(numbers, indices, matrix, zUp);
                }
            }
        }

        private void AddFbxMesh(double[] numbers, double[] indices, Matrix4x4 matrix, bool zUp)
        {
            List<Vector3> vertices = new List<Vector3>(numbers.Length / 3);
            for (int i = 0; i + 2 < numbers.Length; i += 3)
            {
                Vector3 vertex = matrix.MultiplyPoint3x4(new Vector3((float)numbers[i], (float)numbers[i + 1], (float)numbers[i + 2]));
                vertices.Add(zUp ? FromZUp(vertex) : FromYUp(vertex));
            }

            List<int> face = new List<int>();
            foreach (double value in indices)
            {
                // The last corner of a face is stored as its bitwise complement
                int index = (int)value;
                face.Add(index < 0 ? ~index : index);
                if (index >= 0) continue;

                AddFace(vertices, face);
                face.Clear();
            }
        }

        private static Matrix4x4 Transform(Vector3? translation, Vector3? preRotation, Vector3? rotation, Vector3? scale)
        {
            Vector3 t = translation ?? Vector3.zero, s = scale ?? Vector3.one;
            Matrix4x4 move = Matrix4x4.identity, size = Matrix4x4.identity;
            move.m03 = t.x; move.m13 = t.y; move.m23 = t.z;
            size.m00 = s.x; size.m11 = s.y; size.m22 = s.z;
            return move * Rotation(preRotation ?? Vector3.zero) * Rotation(rotation ?? Vector3.zero) * size;
        }

        private static Matrix4x4 Rotation(Vector3 degrees)
        {
            Vector3 r = degrees * Mathf.Deg2Rad;
            Matrix4x4 x = Matrix4x4.identity, y = Matrix4x4.identity, z = Matrix4x4.identity;
            x.m11 = x.m22 = Mathf.Cos(r.x); x.m21 = Mathf.Sin(r.x); x.m12 = -x.m21;
            y.m00 = y.m22 = Mathf.Cos(r.y); y.m02 = Mathf.Sin(r.y); y.m20 = -y.m02;
            z.m00 = z.m11 = Mathf.Cos(r.z); z.m10 = Mathf.Sin(r.z); z.m01 = -z.m10;
            return z * y * x;
        }

        private static Node ReadBinaryFbx(byte[] data)
        {
            using BinaryReader reader = new BinaryReader(new MemoryStream(data));
            reader.BaseStream.Position = 23;
            bool wide = reader.ReadUInt32() >= 7500;

            Node root = new Node();
            Node child;
            while (reader.BaseStream.Position < data.Length && (child = ReadBinaryNode(reader, wide)) != null)
                root.Children.Add(child);
            return root;
        }

        private static Node ReadBinaryNode(BinaryReader reader, bool wide)
        {
            long Size() => wide ? reader.ReadInt64() : reader.ReadUInt32();

            long end = Size(), count = Size();
            Size();
            string name = Encoding.ASCII.GetString(reader.ReadBytes(reader.ReadByte()));
            if (end == 0) return null;
            if (end <= reader.BaseStream.Position - 1 || end > reader.BaseStream.Length) throw new InvalidDataException("This FBX file is damaged.");

            Node node = new Node { Name = name };
            for (long i = 0; i < count; i++)
                node.Values.Add(ReadBinaryValue(reader));

            while (reader.BaseStream.Position < end)
            {
                Node child = ReadBinaryNode(reader, wide);
                if (child == null) break;
                node.Children.Add(child);
            }

            reader.BaseStream.Position = end;
            return node;
        }

        private static object ReadBinaryValue(BinaryReader reader)
        {
            char type = (char)reader.ReadByte();
            switch (type)
            {
                case 'Y': return (double)reader.ReadInt16();
                case 'C': return (double)reader.ReadByte();
                case 'I': return (double)reader.ReadInt32();
                case 'F': return (double)reader.ReadSingle();
                case 'D': return reader.ReadDouble();
                case 'L': return (double)reader.ReadInt64();
                case 'S': return Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
                case 'R': return reader.ReadBytes(reader.ReadInt32());
                case 'f': case 'd': case 'l': case 'i': case 'b':
                {
                    int count = reader.ReadInt32();
                    bool packed = reader.ReadInt32() == 1;
                    byte[] bytes = reader.ReadBytes(reader.ReadInt32());
                    if (packed)
                    {
                        using DeflateStream inflate = new DeflateStream(new MemoryStream(bytes, 2, bytes.Length - 2), CompressionMode.Decompress);
                        using MemoryStream output = new MemoryStream();
                        inflate.CopyTo(output);
                        bytes = output.ToArray();
                    }

                    int size = type == 'd' || type == 'l' ? 8 : type == 'b' ? 1 : 4;
                    if (count < 0 || (long)count * size > bytes.Length) throw new InvalidDataException("This FBX file is damaged.");

                    double[] values = new double[count];
                    for (int i = 0; i < count; i++)
                        values[i] = type switch
                        {
                            'f' => BitConverter.ToSingle(bytes, i * 4),
                            'd' => BitConverter.ToDouble(bytes, i * 8),
                            'l' => BitConverter.ToInt64(bytes, i * 8),
                            'i' => BitConverter.ToInt32(bytes, i * 4),
                            _ => bytes[i]
                        };
                    return values;
                }
                default:
                    throw new InvalidDataException("This FBX file is damaged.");
            }
        }

        private static Node ReadTextFbx(byte[] data)
        {
            Node root = new Node();
            Stack<Node> open = new Stack<Node>();
            open.Push(root);
            Node current = root;

            foreach (string raw in Lines(data))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == ';') continue;

                if (line[0] == '}')
                {
                    if (open.Count > 1) open.Pop();
                    current = open.Peek();
                    continue;
                }

                bool opens = line.EndsWith("{");
                if (opens) line = line.Substring(0, line.Length - 1).TrimEnd();

                int colon = line.IndexOf(':');
                if (colon > 0 && line[0] != '"' && line.IndexOf('"', 0, colon) < 0)
                {
                    current = new Node { Name = line.Substring(0, colon) };
                    open.Peek().Children.Add(current);
                    line = line.Substring(colon + 1);
                }

                foreach (string piece in line.Split(','))
                {
                    string text = piece.Trim();
                    if (text.Length == 0 || text[0] == '*') continue;

                    if (text[0] != '"' && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
                        current.Values.Add(number);
                    else
                        current.Values.Add(text.Trim('"'));
                }

                if (opens) open.Push(current);
            }

            return root;
        }
        #endregion

        /// <summary>
        /// Fits the model into a grid whose longest side has the given number of blocks.
        /// </summary>
        /// <param name="cell">Size of one block. Only the proportions matter.</param>
        /// <param name="tilt">Quarter turns around the X axis.</param>
        public Grid ToGrid(Vector3 cell, int length, int tilt)
        {
            Vector3 Turn(Vector3 v) => tilt switch
            {
                1 => new Vector3(v.x, v.z, -v.y),
                2 => new Vector3(v.x, -v.y, -v.z),
                3 => new Vector3(v.x, -v.z, v.y),
                _ => v
            };

            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            foreach (Vector3 point in Points)
            {
                Vector3 turned = Turn(point);
                min = Vector3.Min(min, turned);
                max = Vector3.Max(max, turned);
            }

            Vector3 extent = max - min;
            float longest = Mathf.Max(extent.x, Mathf.Max(extent.y, extent.z));
            if (!(longest > 0f)) throw new InvalidDataException("The model has no size.");

            float scale = length * Mathf.Max(cell.x, Mathf.Max(cell.y, cell.z)) / longest;
            Vector3 perCell = new Vector3(scale / cell.x, scale / cell.y, scale / cell.z);
            Vector3 size = Vector3.Scale(extent, perCell);

            int Cells(float value) => Mathf.Max(1, Mathf.CeilToInt(value - 0.001f));
            Grid grid = new Grid { X = Cells(size.x), Y = Cells(size.y), Z = Cells(size.z) };
            if ((long)grid.X * grid.Y * grid.Z > MaxCells) throw new InvalidDataException("The model is too big for this block.");

            grid.Surface = new bool[grid.X * grid.Y * grid.Z];

            Vector3 offset = new Vector3((grid.X - size.x) / 2f, 0f, (grid.Z - size.z) / 2f);
            Vector3 ToCells(Vector3 point) => Vector3.Scale(Turn(point) - min, perCell) + offset;

            void Mark(Vector3 p) => grid.Surface[grid.Index(
                Mathf.Clamp((int)p.x, 0, grid.X - 1),
                Mathf.Clamp((int)p.y, 0, grid.Y - 1),
                Mathf.Clamp((int)p.z, 0, grid.Z - 1))] = true;

            for (int i = 0; i < Points.Count; i += 3)
            {
                Vector3 a = ToCells(Points[i]), b = ToCells(Points[i + 1]), c = ToCells(Points[i + 2]);
                float ab = (a - b).sqrMagnitude, bc = (b - c).sqrMagnitude, ca = (c - a).sqrMagnitude;

                // Rows run along the shortest edge, so long thin triangles stay cheap
                if (ab < bc && ab <= ca) (a, b, c) = (c, a, b);
                else if (ca < bc) (a, b, c) = (b, c, a);

                int rows = Mathf.CeilToInt(Mathf.Sqrt(Mathf.Max((a - b).sqrMagnitude, (a - c).sqrMagnitude)) * 2f);
                for (int row = 0; row <= rows; row++)
                {
                    float t = rows == 0 ? 0f : row / (float)rows;
                    Vector3 from = a + (b - a) * t, to = a + (c - a) * t;
                    int steps = Mathf.CeilToInt((to - from).magnitude * 2f);
                    for (int step = 0; step <= steps; step++)
                        Mark(steps == 0 ? from : from + (to - from) * (step / (float)steps));
                }
            }

            FillInside(grid);
            return grid;
        }

        private static void FillInside(Grid grid)
        {
            bool[] outside = new bool[grid.Surface.Length];
            Stack<int> open = new Stack<int>();

            void Visit(int x, int y, int z)
            {
                if (x < 0 || y < 0 || z < 0 || x >= grid.X || y >= grid.Y || z >= grid.Z) return;

                int index = grid.Index(x, y, z);
                if (outside[index] || grid.Surface[index]) return;

                outside[index] = true;
                open.Push(index);
            }

            for (int y = 0; y < grid.Y; y++)
                for (int z = 0; z < grid.Z; z++)
                    for (int x = 0; x < grid.X; x++)
                        if (x == 0 || y == 0 || z == 0 || x == grid.X - 1 || y == grid.Y - 1 || z == grid.Z - 1)
                            Visit(x, y, z);

            while (open.Count > 0)
            {
                int index = open.Pop();
                int x = index % grid.X, z = index / grid.X % grid.Z, y = index / grid.X / grid.Z;
                Visit(x - 1, y, z); Visit(x + 1, y, z);
                Visit(x, y - 1, z); Visit(x, y + 1, z);
                Visit(x, y, z - 1); Visit(x, y, z + 1);
            }

            grid.Solid = outside.Select(empty => !empty).ToArray();
        }

        private static readonly int[][] Turns =
        {
            new[] { 0, 1, 2 }, new[] { 2, 1, 0 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }
        };

        /// <summary>
        /// Covers the surface of the grid with as few blocks as it can, from the bottom up. Shapes are sizes in cells and have to include a 1x1x1.
        /// </summary>
        public static List<Block> Pack(Grid grid, Vector3Int[] shapes)
        {
            List<(int shape, int up, int forward, Vector3Int size)> options = new List<(int, int, int, Vector3Int)>();
            for (int shape = 0; shape < shapes.Length; shape++)
                foreach (int[] turn in Turns)
                {
                    Vector3Int size = Vector3Int.zero;
                    for (int axis = 0; axis < 3; axis++)
                        size[turn[axis]] = shapes[shape][axis];

                    if (options.All(option => option.size != size))
                        options.Add((shape, turn[1], turn[2], size));
                }

            bool[] used = new bool[grid.Surface.Length];
            List<Block> blocks = new List<Block>();

            int Score(int x, int y, int z, Vector3Int size)
            {
                if (x + size.x > grid.X || y + size.y > grid.Y || z + size.z > grid.Z) return 0;

                int covered = 0;
                for (int dy = 0; dy < size.y; dy++)
                    for (int dz = 0; dz < size.z; dz++)
                        for (int dx = 0; dx < size.x; dx++)
                        {
                            int index = grid.Index(x + dx, y + dy, z + dz);
                            if (used[index] || !grid.Solid[index]) return 0;
                            if (grid.Surface[index]) covered++;
                        }
                return covered;
            }

            for (int y = 0; y < grid.Y; y++)
                for (int z = 0; z < grid.Z; z++)
                    for (int x = 0; x < grid.X; x++)
                    {
                        int cell = grid.Index(x, y, z);
                        if (used[cell] || !grid.Surface[cell]) continue;

                        int best = 0;
                        var pick = options[0];
                        foreach (var option in options)
                        {
                            int score = Score(x, y, z, option.size);
                            int volume = option.size.x * option.size.y * option.size.z;
                            if (score < best || score == 0 || (score == best && volume >= pick.size.x * pick.size.y * pick.size.z)) continue;

                            best = score;
                            pick = option;
                        }

                        for (int dy = 0; dy < pick.size.y; dy++)
                            for (int dz = 0; dz < pick.size.z; dz++)
                                for (int dx = 0; dx < pick.size.x; dx++)
                                    used[grid.Index(x + dx, y + dy, z + dz)] = true;

                        blocks.Add(new Block
                        {
                            Shape = pick.shape,
                            Center = new Vector3(x + pick.size.x / 2f - grid.X / 2f, y + pick.size.y / 2f, z + pick.size.z / 2f - grid.Z / 2f),
                            Up = pick.up,
                            Forward = pick.forward
                        });
                    }

            return blocks;
        }
    }
}
