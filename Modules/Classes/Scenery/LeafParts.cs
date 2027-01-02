/*
 * ii's Stupid Menu  Modules/Classes/Scenery/LeafParts.cs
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
using System.Runtime.InteropServices;
using UnityEngine;

namespace iiMenu.Modules.Classes.Scenery
{
    public enum PlantKind : byte { None, Leaf, Hanging, Strands, Palm, Ground }

    [StructLayout(LayoutKind.Sequential)]
    public struct Leaf
    {
        public Vector3 rest;
        public uint at;
        public Vector3 from;
        public float weight;
    }

    /// <summary>Finds the clusters of leaves in a merged map mesh and how far each corner may move, so wood stays still and nothing tears apart.</summary>
    public static class LeafParts
    {
        private sealed class Cluster
        {
            public PlantKind kind;
            public Vector3 low = Vector3.one * float.MaxValue, high = Vector3.one * float.MinValue;
            public Cluster into;

            public Cluster Top()
            {
                Cluster top = this;
                while (top.into != null)
                    top = top.into;
                return top;
            }

            public void Take(Cluster other)
            {
                low = Vector3.Min(low, other.low);
                high = Vector3.Max(high, other.high);
                other.into = this;
            }
        }

        /// <summary>Turn is how the mesh stands in the world, and kindOf tells what a corner of a submesh shows.</summary>
        public static Leaf[] Find(Vector3[] places, Vector2[] uvs, int[][] triangles, Func<int, int, PlantKind> kindOf, Matrix4x4 turn, Func<int, uint> address)
        {
            PlantKind[] kinds = new PlantKind[places.Length];
            int[] weld = new int[places.Length], parent = new int[places.Length];
            List<int> used = new List<int>();
            Dictionary<(PlantKind, Vector3Int), int> spots = new Dictionary<(PlantKind, Vector3Int), int>();
            for (int i = 0; i < parent.Length; i++)
                parent[i] = i;

            int Root(int i)
            {
                while (parent[i] != i)
                    i = parent[i] = parent[parent[i]];
                return i;
            }

            for (int part = 0; part < triangles.Length; part++)
                for (int t = 0; t + 2 < triangles[part].Length; t += 3)
                {
                    int first = triangles[part][t];
                    PlantKind kind = kindOf(part, first);
                    // The palms have their trunk in the same picture, left of the leaves
                    if (kind == PlantKind.Palm && (uvs[first].x < 0.62f || uvs[triangles[part][t + 1]].x < 0.62f || uvs[triangles[part][t + 2]].x < 0.62f))
                        continue;
                    if (kind == PlantKind.None)
                        continue;
                    for (int k = 0; k < 3; k++)
                    {
                        int corner = triangles[part][t + k];
                        if (kinds[corner] == PlantKind.None)
                        {
                            kinds[corner] = kind;
                            used.Add(corner);
                            (PlantKind, Vector3Int) spot = (kind, Vector3Int.RoundToInt(turn.MultiplyPoint3x4(places[corner]) * 500f));
                            weld[corner] = spots.TryGetValue(spot, out int same) ? same : spots[spot] = corner;
                        }
                        parent[Root(weld[corner])] = Root(weld[first]);
                    }
                }

            Dictionary<int, Cluster> clusters = new Dictionary<int, Cluster>();
            Vector3[] world = new Vector3[used.Count];
            for (int i = 0; i < used.Count; i++)
            {
                world[i] = turn.MultiplyPoint3x4(places[used[i]]);
                int root = Root(weld[used[i]]);
                if (!clusters.TryGetValue(root, out Cluster cluster))
                    clusters[root] = cluster = new Cluster { kind = kinds[used[i]] };
                cluster.low = Vector3.Min(cluster.low, world[i]);
                cluster.high = Vector3.Max(cluster.high, world[i]);
            }
            Join(clusters.Values);

            Matrix4x4 back = turn.inverse;
            List<Leaf> leaves = new List<Leaf>(used.Count);
            for (int i = 0; i < used.Count; i++)
            {
                Cluster cluster = clusters[Root(weld[used[i]])].Top();
                Vector3 middle = (cluster.low + cluster.high) * 0.5f, size = cluster.high - cluster.low;
                float weight = Weight(cluster.kind, world[i], middle, size, cluster.low.y);
                if (weight > 0.0005f)
                    leaves.Add(new Leaf { rest = places[used[i]], at = address(used[i]), from = back.MultiplyPoint3x4(middle), weight = weight });
            }
            return leaves.ToArray();
        }

        // The flowers of a hanging vine are loose pieces that have to stay on it
        private static void Join(IEnumerable<Cluster> all)
        {
            List<Cluster> strands = new List<Cluster>();
            foreach (Cluster cluster in all)
                if (cluster.kind == PlantKind.Strands)
                    strands.Add(cluster);
            for (bool changed = strands.Count > 1; changed;)
            {
                changed = false;
                for (int i = 0; i < strands.Count; i++)
                    for (int k = strands.Count - 1; k > i; k--)
                    {
                        Cluster a = strands[i], b = strands[k];
                        if (a.low.x - 0.05f > b.high.x || b.low.x - 0.05f > a.high.x || a.low.y - 0.05f > b.high.y || b.low.y - 0.05f > a.high.y || a.low.z - 0.05f > b.high.z || b.low.z - 0.05f > a.high.z)
                            continue;
                        a.Take(b);
                        strands.RemoveAt(k);
                        changed = true;
                    }
            }
        }

        // Meters in a light wind. Everything is held where it grows from: leaves in the middle, moss at the top and bushes on the ground.
        private static float Weight(PlantKind kind, Vector3 place, Vector3 middle, Vector3 size, float floor)
        {
            switch (kind)
            {
                case PlantKind.Hanging:
                case PlantKind.Strands:
                    // People hang on the big vines, so those may not leave their place by much
                    return (kind == PlantKind.Strands ? 0.015f : 0.05f) * Mathf.Clamp(size.y, 0.2f, 3f) * Mathf.Pow(Mathf.Clamp01((floor + size.y - place.y) / Mathf.Max(size.y, 0.01f)), 1.4f);
                case PlantKind.Ground:
                    return 0.05f * Mathf.Clamp(size.y, 0.2f, 2f) * Mathf.Pow(Mathf.Clamp01((place.y - floor) / Mathf.Max(size.y, 0.01f)), 1.4f);
                default:
                    Vector3 away = place - middle;
                    away.y *= 0.5f;
                    float wide = Mathf.Max(new Vector2(size.x, size.z).magnitude * 0.5f, 0.05f);
                    return 0.05f * Mathf.Clamp(wide, 0.25f, 2f) * Mathf.Pow(Mathf.Clamp01(away.magnitude / wide), 1.3f);
            }
        }
    }
}
