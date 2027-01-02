/*
 * ii's Stupid Menu  Modules/Classes/Making/PenDrawing.cs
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

using iiMenu.Modules.Classes.Toys;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Making
{
    public sealed class PenStroke
    {
        public const int MostPoints = 256;
        public const float Thinnest = 0.0004f, Thickest = 0.25f;

        public ushort id;
        public byte color;
        public float radius;
        public bool done;
        public int sent;
        public readonly List<Vector3> points = new List<Vector3>();
        internal PenPiece piece;

        public bool Touches(Vector3 at, float reach)
        {
            reach += radius;
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 from = points[i], way = points[Mathf.Min(i + 1, points.Count - 1)] - from;
                float along = way.sqrMagnitude < 1e-9f ? 0f : Mathf.Clamp01(Vector3.Dot(at - from, way) / way.sqrMagnitude);
                if ((from + way * along - at).sqrMagnitude < reach * reach)
                    return true;
            }
            return false;
        }

        /// <summary>A round line through the points. Each ring turns as little as it can from the last one, so the line never twists.</summary>
        public static void Tube(IReadOnlyList<Vector3> points, float radius, int sides, List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
        {
            int start = vertices.Count, count = points.Count;
            if (count == 0)
                return;
            Vector3 last = Vector3.zero, side = Vector3.zero;
            for (int i = 0; i < count; i++)
            {
                Vector3 way = points[Mathf.Min(i + 1, count - 1)] - points[Mathf.Max(i - 1, 0)];
                way = way.sqrMagnitude < 1e-12f ? last == Vector3.zero ? Vector3.up : last : way.normalized;
                if (i == 0)
                    side = Vector3.Cross(way, Mathf.Abs(way.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                else
                {
                    side = Vector3.ProjectOnPlane(side, way);
                    side = side.sqrMagnitude < 1e-6f ? Vector3.Cross(way, Mathf.Abs(way.y) > 0.9f ? Vector3.right : Vector3.up).normalized : side.normalized;
                }
                last = way;
                Vector3 up = Vector3.Cross(way, side);

                // The ends are round: a smaller ring a bit further out
                if (i == 0)
                    Ring(points[i] - way * (radius * 0.8f), side, up, -way, radius * 0.6f, sides, vertices, normals);
                Ring(points[i], side, up, Vector3.zero, radius, sides, vertices, normals);
                if (i == count - 1)
                    Ring(points[i] + way * (radius * 0.8f), side, up, way, radius * 0.6f, sides, vertices, normals);
            }

            int rings = count + 2;
            for (int ring = 0; ring < rings - 1; ring++)
                for (int i = 0; i < sides; i++)
                {
                    int a = start + ring * sides + i, b = start + ring * sides + (i + 1) % sides;
                    triangles.Add(a);
                    triangles.Add(a + sides);
                    triangles.Add(b);
                    triangles.Add(b);
                    triangles.Add(a + sides);
                    triangles.Add(b + sides);
                }
            int end = start + (rings - 1) * sides;
            for (int i = 1; i < sides - 1; i++)
            {
                triangles.Add(start);
                triangles.Add(start + i);
                triangles.Add(start + i + 1);
                triangles.Add(end);
                triangles.Add(end + i + 1);
                triangles.Add(end + i);
            }
        }

        private static void Ring(Vector3 center, Vector3 side, Vector3 up, Vector3 lean, float radius, int sides, List<Vector3> vertices, List<Vector3> normals)
        {
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                Vector3 way = side * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                vertices.Add(center + way * radius);
                normals.Add(lean == Vector3.zero ? way : (way + lean).normalized);
            }
        }
    }

    /// <summary>One mesh with a group of finished lines in it, or with a single line that is still growing.</summary>
    internal sealed class PenPiece
    {
        public const int Most = 2500;
        private const int Sides = 6;
        private static readonly List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
        private static readonly List<Vector2> uvs = new List<Vector2>();
        private static readonly List<int> triangles = new List<int>();

        public readonly List<PenStroke> strokes = new List<PenStroke>();
        public bool dirty;
        private GameObject made;
        private Mesh mesh;

        public int Points
        {
            get
            {
                int points = 0;
                foreach (PenStroke stroke in strokes)
                    points += stroke.points.Count;
                return points;
            }
        }

        public void Draw()
        {
            if (!dirty)
                return;
            dirty = false;
            if (made == null)
            {
                mesh = new Mesh { name = "iiMenu_AirPen", indexFormat = IndexFormat.UInt32 };
                mesh.MarkDynamic();
                made = new GameObject("iiMenu_AirPenLines");
                made.transform.SetParent(ToyWorld.Root, false);
                made.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = made.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = ToyKit.Solid;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                OwnedAssets.Track(made, mesh);
            }
            vertices.Clear();
            normals.Clear();
            uvs.Clear();
            triangles.Clear();
            foreach (PenStroke stroke in strokes)
            {
                PenStroke.Tube(stroke.points, stroke.radius, Sides, vertices, normals, triangles);
                for (int i = uvs.Count; i < vertices.Count; i++)
                    uvs.Add(ToyKit.Shade(Making.Colors[stroke.color], 0.6f + 0.4f * Vector3.Dot(normals[i], new Vector3(0.35f, 0.85f, -0.4f))));
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        public void Remove()
        {
            if (made != null)
                Object.Destroy(made);
            made = null;
        }
    }

    /// <summary>Everything one person drew.</summary>
    public sealed class PenDrawing
    {
        public const int MostStrokes = 400, MostPoints = 16000;
        public readonly List<PenStroke> strokes = new List<PenStroke>();
        private readonly List<PenPiece> pieces = new List<PenPiece>();

        public int Points { get; private set; }
        public bool Full => strokes.Count >= MostStrokes || Points >= MostPoints;

        public PenStroke Find(ushort id)
        {
            for (int i = strokes.Count - 1; i >= 0; i--)
                if (strokes[i].id == id)
                    return strokes[i];
            return null;
        }

        public void Begin(PenStroke stroke)
        {
            strokes.Add(stroke);
            stroke.piece = new PenPiece();
            stroke.piece.strokes.Add(stroke);
            stroke.piece.dirty = true;
            pieces.Add(stroke.piece);
            Points += stroke.points.Count;
        }

        public bool Add(PenStroke stroke, Vector3 point)
        {
            if (stroke.points.Count >= PenStroke.MostPoints || Points >= MostPoints)
                return false;
            stroke.points.Add(point);
            Points++;
            stroke.piece.dirty = true;
            return true;
        }

        public void Finish(PenStroke stroke)
        {
            if (stroke.done)
                return;
            stroke.done = true;
            PenPiece into = null;
            foreach (PenPiece piece in pieces)
                if (piece != stroke.piece && piece.strokes.Count > 0 && piece.strokes[0].done && piece.Points + stroke.points.Count <= PenPiece.Most)
                    into = piece;
            if (into == null)
                return;
            stroke.piece.Remove();
            pieces.Remove(stroke.piece);
            stroke.piece = into;
            into.strokes.Add(stroke);
            into.dirty = true;
        }

        public void Remove(PenStroke stroke)
        {
            if (!strokes.Remove(stroke))
                return;
            Points -= stroke.points.Count;
            stroke.piece.strokes.Remove(stroke);
            stroke.piece.dirty = true;
            if (stroke.piece.strokes.Count > 0)
                return;
            stroke.piece.Remove();
            pieces.Remove(stroke.piece);
        }

        public void Draw()
        {
            // The rest waits for the next frame when many change at once
            int points = 0;
            foreach (PenPiece piece in pieces)
                if (piece.dirty && points < PenPiece.Most)
                {
                    points += piece.Points;
                    piece.Draw();
                }
        }

        public void Clear()
        {
            foreach (PenPiece piece in pieces)
                piece.Remove();
            pieces.Clear();
            strokes.Clear();
            Points = 0;
        }
    }
}
