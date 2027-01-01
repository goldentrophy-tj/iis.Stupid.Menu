/*
 * ii's Stupid Menu  Modules/Classes/MapHoles.cs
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
using System.Linq;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace iiMenu.Modules.Classes
{
    /// <summary>
    /// Finds gaps in the map that a head fits through. Every frame it casts a tight square of rays in a random
    /// direction. Rays that hit nothing with hits all around them went through a gap, and it only counts when the
    /// other side of it is outside of the map, so the open sky does not.
    /// </summary>
    public static class MapHoles
    {
        public struct Hole
        {
            public Vector3 position;
            public Vector3 way;
        }

        private const int Side = 45;
        private const float RayLength = 500f;
        private const float FarthestGap = 100f;
        private const float Spacing = 1f;
        private const int MostHoles = 40;
        private const int TriesPerGap = 6;
        private static readonly float[] widths = { 12f, 12f, 12f, 30f, 70f };

        public static readonly List<Hole> Found = new List<Hole>();

        private static readonly Vector3[] ways = new Vector3[Side * Side];
        private static readonly bool[] seen = new bool[Side * Side];
        private static readonly RaycastHit[] hits = new RaycastHit[Side * Side];
        private static readonly List<int> gap = new List<int>();
        private static readonly Dictionary<float, Vector3[]> grids = new Dictionary<float, Vector3[]>();
        private static readonly RaycastCommand[] rays = new RaycastCommand[Side * Side];
        private static NativeArray<RaycastCommand> commands;
        private static NativeArray<RaycastHit> results;
        private static JobHandle handle;
        private static Vector3 origin;
        private static bool running;
        private static int nextCheck;
        private static Vector3 edge;
        private static Vector3 facing;

        public static void Update(Vector3 head, float radius, int layers)
        {
            if (running)
            {
                handle.Complete();
                running = false;
                results.CopyTo(hits);
                FindGaps(radius, layers);
            }

            CheckAgain(radius, layers);
            Cast(head, layers);
        }

        public static void Stop()
        {
            handle.Complete();
            running = false;
            Found.Clear();
            if (!commands.IsCreated) return;
            commands.Dispose();
            results.Dispose();
        }

        private static void Cast(Vector3 head, int layers)
        {
            if (!commands.IsCreated)
            {
                commands = new NativeArray<RaycastCommand>(Side * Side, Allocator.Persistent);
                results = new NativeArray<RaycastHit>(Side * Side, Allocator.Persistent);
            }

            origin = head;
            Quaternion rotation = Random.rotation;
            Vector3[] grid = Grid(widths[Random.Range(0, widths.Length)]);
            QueryParameters query = new QueryParameters(layers, false, QueryTriggerInteraction.Ignore, false);
            for (int i = 0; i < ways.Length; i++)
            {
                ways[i] = rotation * grid[i];
                rays[i] = new RaycastCommand(origin, ways[i], query, RayLength);
            }
            commands.CopyFrom(rays);

            handle = RaycastCommand.ScheduleBatch(commands, results, 128);
            JobHandle.ScheduleBatchedJobs();
            running = true;
        }

        private static Vector3[] Grid(float width)
        {
            if (grids.TryGetValue(width, out Vector3[] grid))
                return grid;

            float reach = Mathf.Tan(width * 0.5f * Mathf.Deg2Rad);
            grids[width] = grid = new Vector3[Side * Side];
            for (int i = 0; i < grid.Length; i++)
            {
                float x = (i % Side / (Side - 1f) * 2f - 1f) * reach;
                float y = (i / Side / (Side - 1f) * 2f - 1f) * reach;
                grid[i] = new Vector3(x, y, 1f).normalized;
            }
            return grid;
        }

        private static bool Missed(int i) => hits[i].colliderInstanceID == 0;

        private static void FindGaps(float radius, int layers)
        {
            System.Array.Clear(seen, 0, seen.Length);
            for (int i = 0; i < seen.Length; i++)
                if (!seen[i] && Missed(i) && Surrounded(i, out float distance) && distance < FarthestGap)
                    TryGap(distance, radius, layers);
        }

        // Collects every miss next to this one. It is not a gap when it runs off the edge of the square.
        private static bool Surrounded(int start, out float distance)
        {
            bool closed = true;
            distance = 0f;
            float nearest = float.MaxValue;
            int edges = 0;
            edge = facing = Vector3.zero;
            gap.Clear();
            gap.Add(start);
            seen[start] = true;

            for (int next = 0; next < gap.Count; next++)
            {
                int column = gap[next] % Side, row = gap[next] / Side;
                for (int y = row - 1; y <= row + 1; y++)
                    for (int x = column - 1; x <= column + 1; x++)
                    {
                        if (x < 0 || y < 0 || x >= Side || y >= Side)
                        {
                            closed = false;
                            continue;
                        }

                        int i = y * Side + x;
                        if (!Missed(i))
                        {
                            if (!closed) continue;
                            distance = Mathf.Max(distance, hits[i].distance);
                            nearest = Mathf.Min(nearest, hits[i].distance);
                            edge += hits[i].point;
                            facing += hits[i].normal;
                            edges++;
                        }
                        else if (!seen[i])
                        {
                            seen[i] = true;
                            gap.Add(i);
                        }
                    }
            }

            edge /= Mathf.Max(1, edges);
            facing /= Mathf.Max(1, edges);
            // Between something close and something far behind it there is no gap, it only looks like one from here.
            return closed && distance < nearest * 1.5f + 1f;
        }

        private static void TryGap(float distance, float radius, int layers)
        {
            Vector3 middle = Vector3.zero;
            foreach (int i in gap)
                middle += ways[i];
            middle.Normalize();

            if (Known(origin + middle * distance)) return;

            foreach (int i in gap.OrderBy(i => (ways[i] - middle).sqrMagnitude).Take(TriesPerGap))
                if (TryHole(origin, new Hole { position = origin + ways[i] * distance, way = ways[i] }, radius, layers))
                    return;

            // From a flat angle the head does not fit in a straight line, so this goes right through the surface.
            if (facing.magnitude < 0.8f) return;
            Plane surface = new Plane(facing, edge);
            Bounds opening = new Bounds();
            bool any = false;
            foreach (int i in gap)
            {
                Ray ray = new Ray(origin, ways[i]);
                if (!surface.Raycast(ray, out float along) || along > FarthestGap) continue;

                if (any)
                    opening.Encapsulate(ray.GetPoint(along));
                else
                    opening = new Bounds(ray.GetPoint(along), Vector3.zero);
                any = true;
            }

            if (any && !Known(opening.center))
                TryHole(opening.center + surface.normal * 0.5f, new Hole { position = opening.center, way = -surface.normal }, radius, layers);
        }

        private static bool Known(Vector3 position)
        {
            foreach (Hole hole in Found)
                if ((hole.position - position).sqrMagnitude < Spacing * Spacing)
                    return true;
            return false;
        }

        private static bool TryHole(Vector3 from, Hole hole, float radius, int layers)
        {
            if (!Fits(from, hole, radius, layers) || !LeadsOutside(hole, radius, layers)) return false;

            if (Found.Count >= MostHoles)
                Found.Remove(Found.OrderByDescending(other => (other.position - origin).sqrMagnitude).First());
            Found.Add(hole);
            return true;
        }

        private static float Past(float radius) => radius + 0.5f;

        private static bool Fits(Vector3 from, Hole hole, float radius, int layers) =>
            !Physics.SphereCast(from, radius, hole.way, out _, (hole.position - from).magnitude + Past(radius), layers, QueryTriggerInteraction.Ignore);

        // Outside there is either nothing to land on, or the back of the map is in the way.
        private static bool LeadsOutside(Hole hole, float radius, int layers)
        {
            Vector3 outside = hole.position + hole.way * Past(radius);
            if (IsOutside(outside, layers)) return true;

            // Straight above a hole in a roof you only see the floor through it, so this also looks next to it.
            Quaternion turn = Quaternion.LookRotation(hole.way);
            int around = 0;
            for (int i = 0; i < 4; i++)
                if (IsOutside(outside + turn * Quaternion.Euler(0f, 0f, i * 90f) * Vector3.up * 1.5f, layers))
                    around++;
            return around >= 3;
        }

        private static bool IsOutside(Vector3 outside, int layers)
        {
            if (!Physics.Raycast(outside, Vector3.down, out RaycastHit ground, RayLength, layers, QueryTriggerInteraction.Ignore))
                return true;

            bool before = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            bool blocked = Physics.Raycast(outside, Vector3.down, out RaycastHit back, RayLength, layers, QueryTriggerInteraction.Ignore);
            Physics.queriesHitBackfaces = before;
            return blocked && back.distance < ground.distance - 0.01f;
        }

        // Doors close and maps unload, so one of the old ones is checked every frame.
        private static void CheckAgain(float radius, int layers)
        {
            if (Found.Count == 0) return;
            nextCheck = (nextCheck + 1) % Found.Count;
            Hole hole = Found[nextCheck];
            if (!Fits(hole.position - hole.way * 0.5f, hole, radius, layers) || !LeadsOutside(hole, radius, layers))
                Found.RemoveAt(nextCheck);
        }
    }
}
