/*
 * ii's Stupid Menu  Modules/Classes/Disasters/DisasterMesh.cs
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
using UnityEngine.Rendering;

namespace iiMenu.Modules.Classes.Disasters
{
    /// <summary>Builds meshes for DisasterFx.Solid: vertex colors with the glow in the alpha, and where each piece flies in the second uv.</summary>
    public sealed class DisasterMesh
    {
        private readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<Vector4> pieces = new List<Vector4>();
        private readonly List<int> triangles = new List<int>();
        private System.Random random;
        private static readonly (int, int, int, int)[] sides = { (0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5) };
        private const float Golden = 1.618f;
        private static readonly Vector3[] ballPoints = { new Vector3(-1, Golden, 0), new Vector3(1, Golden, 0), new Vector3(-1, -Golden, 0), new Vector3(1, -Golden, 0), new Vector3(0, -1, Golden), new Vector3(0, 1, Golden), new Vector3(0, -1, -Golden), new Vector3(0, 1, -Golden), new Vector3(Golden, 0, -1), new Vector3(Golden, 0, 1), new Vector3(-Golden, 0, -1), new Vector3(-Golden, 0, 1) };
        private static readonly int[] ballFaces = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
        private readonly Vector3[] corners = new Vector3[8];
        private readonly List<Vector3> ball = new List<Vector3>();
        private Vector3 offset;
        private Quaternion turn = Quaternion.identity;
        private Vector4 piece;

        public DisasterMesh(int seed) => random = new System.Random(seed);

        /// <summary>Makes it empty for the next mesh, without new lists.</summary>
        public void Restart(int seed)
        {
            random = new System.Random(seed);
            points.Clear();
            normals.Clear();
            colors.Clear();
            pieces.Clear();
            triangles.Clear();
        }

        public float Next(float from, float to) => from + (float)random.NextDouble() * (to - from);

        public DisasterMesh At(Vector3 position, Quaternion rotation)
        {
            (offset, turn) = (position, rotation);
            return this;
        }

        /// <summary>What comes next is a new piece of the debris around a tornado: when it starts, how far out, how fast and how much of the funnel it climbs.</summary>
        public DisasterMesh Piece(float start, float away, float speed, float climb)
        {
            piece = new Vector4(start, away, speed, climb);
            return this;
        }

        private Color32 Shade(Color32 color, float by) => new Color32((byte)Mathf.Clamp(color.r * by, 0f, 255f), (byte)Mathf.Clamp(color.g * by, 0f, 255f), (byte)Mathf.Clamp(color.b * by, 0f, 255f), color.a);

        public DisasterMesh Tri(Vector3 a, Vector3 b, Vector3 c, Color32 color)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            normal = turn * normal;
            Corner(a, normal, color);
            Corner(b, normal, color);
            Corner(c, normal, color);
            return this;
        }

        private void Corner(Vector3 point, Vector3 normal, Color32 color)
        {
            triangles.Add(points.Count);
            points.Add(turn * point + offset);
            normals.Add(normal);
            colors.Add(color);
            pieces.Add(piece);
        }

        public DisasterMesh Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color) => Tri(a, b, c, color).Tri(a, c, d, color);

        public DisasterMesh Box(Vector3 size, Color32 color, float rough = 0f)
        {
            for (int i = 0; i < 8; i++)
                corners[i] = Vector3.Scale(new Vector3((i & 1) - 0.5f, (i >> 1 & 1) - 0.5f, (i >> 2) - 0.5f), size) + new Vector3(Next(-rough, rough), Next(-rough, rough), Next(-rough, rough));
            foreach ((int a, int b, int c, int d) in sides)
                Quad(corners[a], corners[b], corners[c], corners[d], Shade(color, Next(0.85f, 1.1f)));
            return this;
        }

        /// <summary>A stone. Smooth has soft edges, otherwise every face is flat.</summary>
        public DisasterMesh Rock(float radius, Color32 color, int detail = 2, float rough = 0.3f, bool smooth = false)
        {
            ball.Clear();
            foreach (Vector3 point in ballPoints)
                ball.Add(point.normalized);
            IList<int> faces = ballFaces;
            for (int level = 0; level < detail; level++)
            {
                Dictionary<long, int> halves = new Dictionary<long, int>();
                int Half(int a, int b)
                {
                    long key = (long)Mathf.Min(a, b) << 32 | (uint)Mathf.Max(a, b);
                    if (halves.TryGetValue(key, out int found))
                        return found;
                    ball.Add((ball[a] + ball[b]).normalized);
                    return halves[key] = ball.Count - 1;
                }
                List<int> finer = new List<int>();
                for (int i = 0; i < faces.Count; i += 3)
                {
                    int a = faces[i], b = faces[i + 1], c = faces[i + 2], ab = Half(a, b), bc = Half(b, c), ca = Half(c, a);
                    finer.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                faces = finer;
            }

            Vector3 stretch = new Vector3(Next(0.75f, 1.2f), Next(0.65f, 1f), Next(0.8f, 1.25f));
            Vector3 seed = new Vector3(Next(0f, 50f), Next(0f, 50f), Next(0f, 50f));
            float Bump(Vector3 at) => Mathf.PerlinNoise(at.x * 1.1f + seed.x, at.y * 1.1f + at.z * 0.7f + seed.y) + 0.45f * Mathf.PerlinNoise(at.y * 2.6f + seed.z, at.z * 2.6f + at.x * 1.3f + seed.x) - 0.72f;
            for (int i = 0; i < ball.Count; i++)
                ball[i] = Vector3.Scale(ball[i], stretch) * (radius * (1f + Bump(ball[i]) * rough * 2f));
            int first = points.Count;
            for (int i = 0; i < faces.Count; i += 3)
                Tri(ball[faces[i]], ball[faces[i + 1]], ball[faces[i + 2]], Shade(color, Next(0.86f, 1.1f)));
            if (!smooth)
                return this;
            Vector3[] soft = new Vector3[ball.Count];
            for (int i = 0; i < faces.Count; i++)
                soft[faces[i]] += normals[first + i];
            for (int i = 0; i < faces.Count; i++)
                normals[first + i] = soft[faces[i]].normalized;
            return this;
        }

        /// <summary>A branch with a few twigs, along the z axis.</summary>
        public DisasterMesh Branch(float length, float radius, Color32 color)
        {
            Stick(Vector3.back * (length * 0.5f), Vector3.forward * (length * 0.5f) + Bent(length * 0.12f), radius, radius * 0.45f, color);
            for (int i = 0; i < 3; i++)
            {
                Vector3 from = Vector3.forward * (length * Next(-0.25f, 0.4f));
                Stick(from, from + Vector3.forward * (length * 0.2f) + Bent(length * 0.25f), radius * 0.45f, radius * 0.15f, color);
            }
            return this;
        }

        private Vector3 Bent(float by) => new Vector3(Next(-by, by), Next(-by, by), 0f);

        public DisasterMesh Stick(Vector3 from, Vector3 to, float start, float end, Color32 color, int sides = 5)
        {
            Vector3 along = (to - from).normalized, right = Vector3.Cross(Mathf.Abs(along.y) > 0.9f ? Vector3.right : Vector3.up, along).normalized, up = Vector3.Cross(along, right);
            Vector3 Ring(int i) => right * Mathf.Cos(i * Mathf.PI * 2f / sides) + up * Mathf.Sin(i * Mathf.PI * 2f / sides);
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Ring(i), b = Ring(i + 1);
                Quad(from + a * start, from + b * start, to + b * end, to + a * end, color);
                Tri(from, from + b * start, from + a * start, color);
                Tri(to, to + a * end, to + b * end, color);
            }
            return this;
        }

        public DisasterMesh Leaf(float length, Color32 color)
        {
            Vector3 side = Vector3.right * (length * 0.3f), tip = new Vector3(0f, length * 0.12f, length * 0.5f);
            return Quad(-Vector3.forward * (length * 0.5f), -side + Vector3.up * (length * 0.06f), tip, side + Vector3.up * (length * 0.06f), color);
        }

        public Mesh Build(string name = "Solid")
        {
            Mesh mesh = new Mesh { name = "iiMenu_" + name, indexFormat = points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(1, pieces);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
