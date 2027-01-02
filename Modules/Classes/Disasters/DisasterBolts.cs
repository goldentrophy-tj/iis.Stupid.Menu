/*
 * ii's Stupid Menu  Modules/Classes/Disasters/DisasterBolts.cs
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

namespace iiMenu.Modules.Classes.Disasters
{
    /// <summary>Lightning bolts with branches, for storms and volcanoes. Make one, and call Tick every frame and End when done.</summary>
    public sealed class DisasterBolts
    {
        private sealed class Bolt
        {
            public Mesh mesh;
            public MeshRenderer renderer;
            public Material material;
            public float age = 99f, power;
        }

        private static readonly int look = Shader.PropertyToID("_Bolt");
        private readonly Bolt[] bolts;
        private readonly List<Vector3> points = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Vector4> ways = new List<Vector4>();
        private readonly List<int> triangles = new List<int>();
        private System.Random random;
        private int next;

        public DisasterBolts(Transform parent, int most = 3)
        {
            bolts = new Bolt[most];
            for (int i = 0; i < most; i++)
            {
                Bolt bolt = bolts[i] = new Bolt { mesh = new Mesh { name = "iiMenu_Bolt" }, material = DisasterFx.Make("DisasterBolt") };
                bolt.renderer = DisasterFx.Renderer("Bolt", parent, bolt.mesh, bolt.material);
                bolt.renderer.enabled = false;
            }
        }

        private float Next(float from, float to) => from + (float)random.NextDouble() * (to - from);
        private Vector3 Side() => new Vector3(Next(-1f, 1f), Next(-1f, 1f), Next(-1f, 1f));

        /// <summary>Strikes from one point to another. The same seed makes the same bolt. Width is in meters.</summary>
        public void Strike(Vector3 from, Vector3 to, int seed, float power = 1f, float width = 0.06f, int branches = 7)
        {
            random = new System.Random(seed);
            Bolt bolt = bolts[next++ % bolts.Length];
            points.Clear();
            uvs.Clear();
            ways.Clear();
            triangles.Clear();

            List<Vector3> main = Path(from, to, 8, 0.12f);
            Line(main, width, 0f, 1f, 0.75f);
            for (int i = 0; i < branches; i++)
            {
                int start = (int)(main.Count * Next(0.12f, 0.82f));
                float along = start / (float)main.Count, left = Vector3.Distance(main[start], to);
                Vector3 way = ((to - from).normalized + Side() * 0.85f).normalized * (left * Next(0.2f, 0.55f));
                List<Vector3> branch = Path(main[start], main[start] + way, 4, 0.16f);
                Line(branch, width * Next(0.3f, 0.55f), along, along + 0.3f, 0.1f);
                if (i % 2 != 0)
                    continue;
                int fork = branch.Count / 2;
                Line(Path(branch[fork], branch[fork] + (way.normalized + Side() * 0.8f).normalized * (way.magnitude * 0.45f), 3, 0.18f), width * 0.22f, along + 0.15f, along + 0.4f, 0.1f);
            }
            bolt.mesh.Clear();
            bolt.mesh.SetVertices(points);
            bolt.mesh.SetUVs(0, uvs);
            bolt.mesh.SetUVs(1, ways);
            bolt.mesh.SetTriangles(triangles, 0);
            bolt.mesh.RecalculateBounds();
            bolt.age = 0f;
            bolt.power = power;
        }

        private List<Vector3> Path(Vector3 from, Vector3 to, int splits, float wild)
        {
            List<Vector3> path = new List<Vector3> { from, to };
            float reach = Vector3.Distance(from, to) * wild;
            for (int split = 0; split < splits; split++, reach *= 0.58f)
                for (int i = path.Count - 2; i >= 0; i--)
                    path.Insert(i + 1, Vector3.Lerp(path[i], path[i + 1], Next(0.38f, 0.62f)) + Side() * reach);
            return path;
        }

        private void Line(List<Vector3> path, float width, float from, float to, float thin)
        {
            for (int i = 0; i < path.Count - 1; i++)
            {
                float a = i / (path.Count - 1f), b = (i + 1) / (path.Count - 1f);
                int start = points.Count;
                for (int corner = 0; corner < 4; corner++)
                {
                    bool end = corner > 1;
                    int at = end ? i + 1 : i;
                    Vector3 way = (path[Mathf.Min(at + 1, path.Count - 1)] - path[Mathf.Max(at - 1, 0)]).normalized;
                    float along = end ? b : a;
                    points.Add(path[at]);
                    uvs.Add(new Vector2(Mathf.Lerp(from, to, along), corner == 0 || corner == 3 ? -1f : 1f));
                    ways.Add(new Vector4(way.x, way.y, way.z, width * Mathf.Lerp(1f, thin, along)));
                }
                triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
        }

        public void Tick(float delta)
        {
            foreach (Bolt bolt in bolts)
            {
                bolt.age += delta;
                float age = bolt.age;
                bolt.renderer.enabled = age < 0.5f;
                if (!bolt.renderer.enabled)
                    continue;
                // It grows down, flares up, and the way it made lights up once more
                float shine = age < 0.05f ? 0.5f : age < 0.12f ? 1.5f : age < 0.2f ? 0.35f : age < 0.25f ? 1.1f : Mathf.Clamp01((0.5f - age) * 3f) * 0.8f;
                if (DisasterFx.NoFlash)
                    shine = Mathf.Clamp01(1f - age * 2f) * 0.5f;
                bolt.material.SetVector(look, new Vector4(shine * bolt.power, age < 0.05f ? age / 0.05f : 2f, 1f, 0f));
            }
        }

        public void End()
        {
            foreach (Bolt bolt in bolts)
            {
                DisasterFx.Forget(bolt.material);
                Object.Destroy(bolt.mesh);
                if (bolt.renderer != null)
                    Object.Destroy(bolt.renderer.gameObject);
            }
        }
    }
}
