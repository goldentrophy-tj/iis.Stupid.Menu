/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortLooks.cs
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

namespace iiMenu.Modules.Classes.Fortnite
{
    /// <summary>Models and materials of the building pieces. Each file has every shape as one part, in the order of FortGrid.Shapes with the door last.</summary>
    public static class FortLooks
    {
        private static readonly string[] files = { "Building/wood.fnm", "Building/stone.fnm", "Building/metal.fnm", "Building/shapes.fnm" };
        private static readonly FortModel[] models = new FortModel[4];
        private static readonly Vector3[][] points = new Vector3[4][];
        private static readonly Vector2[][] uvs = new Vector2[4][];
        private static readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>();
        private static readonly Dictionary<int, (Vector3[], int[])> triangles = new Dictionary<int, (Vector3[], int[])>();
        private static readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();
        private static readonly Dictionary<int, Material[]> steps = new Dictionary<int, Material[]>();
        private static readonly Color[] wear = { Color.white, new Color(0.78f, 0.74f, 0.7f), new Color(0.55f, 0.5f, 0.46f) };
        private static bool loading;

        public static bool Ready { get; private set; }

        public static void Load()
        {
            if (Ready || loading)
                return;
            loading = true;
            for (int i = 0; i < files.Length; i++)
            {
                int slot = i;
                FortAssets.Model(files[i], model =>
                {
                    models[slot] = model;
                    points[slot] = model.mesh.vertices;
                    uvs[slot] = model.mesh.uv;
                    foreach (FortModel one in models)
                        if (one == null)
                            return;
                    loading = false;
                    Ready = true;
                    FortPieces.ShowAll();
                });
            }
        }

        public static Mesh Whole(FortMat mat, int part, bool mirrored) => Get((int)mat, part, mirrored, false);
        public static Mesh Steps(FortMat mat, int part, bool mirrored) => Get((int)mat, part, mirrored, true);
        public static Mesh Solid(int part, bool mirrored) => Get(3, part, mirrored, false);

        public static void Triangles(int part, bool mirrored, out Vector3[] corners, out int[] order)
        {
            int key = part * 2 + (mirrored ? 1 : 0);
            if (!triangles.TryGetValue(key, out (Vector3[], int[]) found))
            {
                Mesh mesh = Solid(part, mirrored);
                triangles[key] = found = (mesh.vertices, mesh.triangles);
            }
            (corners, order) = found;
        }

        private static Mesh Get(int file, int part, bool mirrored, bool inSteps)
        {
            int key = ((file * 64 + part) * 2 + (mirrored ? 1 : 0)) * 2 + (inSteps ? 1 : 0);
            if (meshes.TryGetValue(key, out Mesh mesh) && mesh != null)
                return mesh;

            int[] indices = models[file].mesh.GetIndices(part);
            Dictionary<int, int> moved = new Dictionary<int, int>();
            List<Vector3> vertices = new List<Vector3>();
            List<Vector2> uv = new List<Vector2>();
            List<List<int>> groups = new List<List<int>> { new List<int>() };
            for (int i = 0; i < indices.Length; i += 3)
            {
                // Triangles without any size in the file mark where the next building step starts
                if (indices[i] == indices[i + 1])
                {
                    if (inSteps)
                        groups.Add(new List<int>());
                    continue;
                }
                for (int j = 0; j < 3; j++)
                {
                    int from = indices[i + (mirrored ? 2 - j : j)];
                    if (!moved.TryGetValue(from, out int to))
                    {
                        moved[from] = to = vertices.Count;
                        Vector3 point = points[file][from];
                        vertices.Add(mirrored ? new Vector3(-point.x, point.y, point.z) : point);
                        uv.Add(uvs[file][from]);
                    }
                    groups[groups.Count - 1].Add(to);
                }
            }

            mesh = new Mesh { name = "Fortnite Piece" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = groups.Count;
            for (int i = 0; i < groups.Count; i++)
                mesh.SetTriangles(groups[i], i);
            mesh.RecalculateBounds();
            return meshes[key] = mesh;
        }

        private static Material Make(int key, Material look, Color color, bool clear)
        {
            if (materials.TryGetValue(key, out Material made) && made != null)
                return made;
            made = clear ? ToyKit.Blended(look != null ? look.mainTexture : null, false) : new Material(look);
            made.color = color;
            return materials[key] = made;
        }

        // Unlit walls would all look the same, so the ones that face sideways are a bit darker
        private static int Key(FortMat mat, int part, int damage, int turn) => (((int)mat * 2 + (part == FortGrid.DoorPart ? 1 : 0)) * 4 + damage) * 2 + turn % 2;

        public static Material Paint(FortMat mat, int part, int damage, int turn) =>
            Make(Key(mat, part, damage, turn), models[(int)mat].materials[part], (Color)wear[damage] * (turn % 2 == 0 ? Color.white : new Color(0.88f, 0.88f, 0.9f)), false);

        public static Material[] PaintSteps(FortMat mat, int part, int damage, int turn, int stage)
        {
            int key = Key(mat, part, damage, turn) * 16 + stage;
            if (steps.TryGetValue(key, out Material[] made))
                return made;
            made = new Material[stage];
            for (int i = 0; i < stage; i++)
                made[i] = Paint(mat, part, damage, turn);
            return steps[key] = made;
        }

        public static Material Blueprint(FortMat mat, bool good) =>
            Make(100 + (int)mat * 2 + (good ? 1 : 0), models[(int)mat].materials[0], good ? new Color(0.35f, 0.75f, 1.6f, 0.5f) : new Color(1.8f, 0.3f, 0.25f, 0.5f), true);

        public static Material Tile(int look)
        {
            Color[] colors = { new Color(0.1f, 0.45f, 1f, 0.5f), new Color(0.35f, 0.7f, 1f, 0.75f), new Color(1f, 1f, 1f, 0.12f), new Color(1f, 1f, 1f, 0.35f), new Color(1f, 0.2f, 0.15f, 0.5f), new Color(1f, 0.45f, 0.4f, 0.75f) };
            return materials.TryGetValue(200 + look, out Material made) && made != null ? made : Make(200 + look, null, colors[look], true);
        }

        public static void Free()
        {
            foreach (Mesh mesh in meshes.Values)
                Object.Destroy(mesh);
            foreach (Material material in materials.Values)
                Object.Destroy(material);
            meshes.Clear();
            triangles.Clear();
            materials.Clear();
            steps.Clear();
        }
    }
}
