/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortSpots.cs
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
using System.Diagnostics;
using UnityEngine;

namespace iiMenu.Modules.Classes.Fortnite
{
    /// <summary>
    /// Finds places on one map where a chest can stand. It walks through the air of the map in a fixed grid, starting where the
    /// game lets players in, so everything it finds can be reached. Nothing in here depends on where you are or how fast
    /// your PC is, so two players with the same map get the same places.
    /// </summary>
    public sealed class FortSpots
    {
        public struct Spot
        {
            public Vector3 position;
            public float yaw;
            public ushort id;
        }

        private const float Cell = 1.25f, Drop = 8f, Spacing = 6f;
        private const int MostCells = 200000, FewGrounds = 40, MostGrounds = 3000;
        private static readonly Vector3 half = new Vector3(0.22f, 0.16f, 0.18f);
        private static readonly Vector3Int[] ways =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 0, 1),
            new Vector3Int(0, 0, -1), new Vector3Int(0, -1, 0), new Vector3Int(0, 1, 0)
        };

        private readonly int map, layers;
        private readonly Func<Collider, bool> mine;
        private readonly Func<Vector3, bool> inside;
        private readonly HashSet<Vector3Int> seen = new HashSet<Vector3Int>();
        private readonly Queue<Vector3Int> open = new Queue<Vector3Int>();
        private readonly List<Vector3Int> grounds = new List<Vector3Int>();
        private readonly Dictionary<Vector3Int, Spot?> known = new Dictionary<Vector3Int, Spot?>();
        private static readonly Collider[] touching = new Collider[16];

        private readonly List<Vector3> spare;
        private readonly List<(uint order, Vector3Int cell)> order = new List<(uint, Vector3Int)>();
        private int count, next;
        private float roof;

        /// <summary>The places for the round that Choose started, done when Pick says so.</summary>
        public readonly List<Spot> Picked = new List<Spot>();
        public int Cells { get; private set; }
        public int Grounds => grounds.Count;

        /// <summary>mine says if a collider is a fixed part of this map, inside if a point is in this map, and starts are points players can be at. When those are
        /// walled off it goes on from the spare ones.</summary>
        public FortSpots(int map, int layers, Func<Collider, bool> mine, Func<Vector3, bool> inside, IEnumerable<Vector3> starts, IEnumerable<Vector3> spare)
        {
            this.map = map;
            this.layers = layers;
            this.mine = mine;
            this.inside = inside;
            this.spare = new List<Vector3>(spare);
            foreach (Vector3 start in starts)
                Start(start);
        }

        private void Start(Vector3 start)
        {
            Vector3Int middle = Vector3Int.RoundToInt(start / Cell);
            for (int i = 0; i < 27; i++)
            {
                Vector3Int cell = middle + new Vector3Int((i + 1) % 3 - 1, (i / 3 + 1) % 3 - 1, (i / 9 + 1) % 3 - 1);
                Vector3 at = (Vector3)cell * Cell;
                if (inside(at) && Clear(start, at))
                    Add(cell);
            }
        }

        private void Add(Vector3Int cell)
        {
            if (seen.Count < MostCells && seen.Add(cell))
                open.Enqueue(cell);
        }

        /// <summary>Goes on for that many milliseconds. True when the whole map is done.</summary>
        public bool Walk(float milliseconds)
        {
            long end = Stopwatch.GetTimestamp() + (long)(milliseconds * Stopwatch.Frequency / 1000f);
            while (open.Count > 0 && Stopwatch.GetTimestamp() < end)
                Visit(open.Dequeue());
            if (open.Count > 0)
                return false;

            if (grounds.Count < FewGrounds && spare.Count > 0)
            {
                foreach (Vector3 start in spare)
                    Start(start);
                spare.Clear();
                return false;
            }

            Cells = seen.Count;
            seen.Clear();
            seen.TrimExcess();
            open.TrimExcess();
            List<int> heights = grounds.ConvertAll(cell => cell.y);
            heights.Sort();
            roof = heights.Count > 0 ? heights[heights.Count / 2] * Cell + 22f : 0f;
            return true;
        }

        private void Visit(Vector3Int cell)
        {
            Vector3 at = (Vector3)cell * Cell;
            bool near = Cast(at, Vector3.down, Drop, out RaycastHit ground);
            if (near && ground.distance <= Cell && ground.normal.y > 0.9f)
                grounds.Add(cell);

            // From high up in the air you only get down, or this would climb over the edge of the map
            for (int i = 0; i < ways.Length; i++)
                if ((near || i == 4) && inside(at + (Vector3)ways[i] * Cell) && !seen.Contains(cell + ways[i]) && Clear(at, at + (Vector3)ways[i] * Cell))
                    Add(cell + ways[i]);
        }

        // Most of the map only has a front side, so this has to look from both ends
        private bool Clear(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            float length = way.magnitude;
            return length < 0.01f || !Cast(from, way / length, length, out _) && !Cast(to, -way / length, length, out _);
        }

        private bool Cast(Vector3 from, Vector3 way, float length, out RaycastHit hit)
        {
            float gone = 0f;
            for (int i = 0; i < 6; i++)
            {
                if (!Physics.Raycast(from + way * gone, way, out hit, length - gone, layers, QueryTriggerInteraction.Ignore))
                    return false;
                hit.distance += gone;
                if (mine(hit.collider))
                    return true;
                gone = hit.distance + 0.01f;
                if (gone >= length)
                    return false;
            }
            hit = default;
            return false;
        }

        public static uint Mix(uint a, uint b)
        {
            uint hash = (a ^ b * 0x9E3779B1u) * 0x85EBCA6Bu;
            hash = (hash ^ hash >> 13) * 0xC2B2AE35u;
            return hash ^ hash >> 16;
        }

        private static uint Hash(Vector3Int cell) => Mix(Mix((uint)cell.x, (uint)cell.y), (uint)cell.z);

        /// <summary>Starts looking for the places of one round. With a lower count you get the first ones of the same list.</summary>
        public void Choose(uint seed, int count)
        {
            this.count = count;
            next = 0;
            Picked.Clear();
            order.Clear();
            uint skip = (uint)(grounds.Count / MostGrounds + 1);
            foreach (Vector3Int cell in grounds)
            {
                uint hash = Mix(seed, Hash(cell));
                // The tops of the walls around a map can be walked on, but nobody gets up there
                if (hash % skip == 0 && cell.y * Cell < roof)
                    order.Add((hash, cell));
            }
            order.Sort(byOrder);
        }

        private static readonly Comparison<(uint order, Vector3Int cell)> byOrder = (a, b) => a.order != b.order ? a.order.CompareTo(b.order) : Hash(a.cell).CompareTo(Hash(b.cell));

        /// <summary>Goes on for that many milliseconds. True when Picked is complete.</summary>
        public bool Pick(float milliseconds)
        {
            long end = Stopwatch.GetTimestamp() + (long)(milliseconds * Stopwatch.Frequency / 1000f);
            while (next < order.Count && Picked.Count < count)
            {
                if (Stopwatch.GetTimestamp() >= end)
                    return false;
                Vector3Int cell = order[next++].cell;
                Vector3 at = (Vector3)cell * Cell;
                bool room = true;
                foreach (Spot other in Picked)
                    room &= (other.position - at).sqrMagnitude > Spacing * Spacing;
                if (!room)
                    continue;
                if (!known.TryGetValue(cell, out Spot? spot))
                    known[cell] = spot = Check(cell);
                if (spot == null)
                    continue;
                foreach (Spot other in Picked)
                    room &= other.id != spot.Value.id;
                if (room)
                    Picked.Add(spot.Value);
            }
            return true;
        }

        private Spot? Check(Vector3Int cell)
        {
            uint hash = Hash(cell);
            Vector3 middle = (Vector3)cell * Cell;
            Vector3 from = middle + new Vector3((hash & 255) / 255f - 0.5f, 0f, (hash >> 8 & 255) / 255f - 0.5f) * (Cell * 0.8f);
            if (!Clear(middle, from) || !Cast(from, Vector3.down, Cell * 1.5f, out RaycastHit ground))
                return null;

            // Its back goes to the closest wall, like in Fortnite
            Vector3 eye = ground.point + Vector3.up * 0.4f;
            float closest = 2f, yaw = (hash >> 16 & 255) / 255f * 360f;
            Vector3 back = Vector3.zero;
            for (int i = 0; i < 8; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                if (!Cast(eye, way, closest, out RaycastHit wall) || Mathf.Abs(wall.normal.y) > 0.3f)
                    continue;
                closest = wall.distance;
                back = new Vector3(-wall.normal.x, 0f, -wall.normal.z).normalized;
            }

            Vector3 at = ground.point;
            if (back != Vector3.zero && Cast(eye, back, 2.2f, out RaycastHit behind))
            {
                at += back * (behind.distance - 0.28f);
                yaw = Quaternion.LookRotation(-back).eulerAngles.y;
            }
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);

            float low = float.MaxValue, high = float.MinValue;
            Vector3 normal = Vector3.zero;
            for (int i = 0; i < 5; i++)
            {
                Vector3 corner = i == 4 ? Vector3.zero : new Vector3(i % 2 * 2 - 1, 0f, i / 2 * 2 - 1);
                Vector3 top = at + turn * new Vector3(corner.x * 0.2f, 0f, corner.z * 0.17f) + Vector3.up * 0.4f;
                if (!Clear(eye, top) || !Cast(top, Vector3.down, 0.6f, out RaycastHit floor) || floor.normal.y < 0.94f)
                    return null;
                low = Mathf.Min(low, floor.point.y);
                high = Mathf.Max(high, floor.point.y);
                normal += floor.normal;
            }
            if (high - low > 0.05f)
                return null;
            at.y = high;

            // Room for a hand on top and in front of it
            if (Cast(at + Vector3.up * 0.1f, Vector3.up, 1.3f, out _) || Cast(at + Vector3.up * 0.25f, turn * Vector3.forward, 1f, out _) || Blocked(at + Vector3.up * (half.y + 0.06f), turn) || Buried(at + Vector3.up * 0.5f))
                return null;

            return new Spot { position = at, yaw = yaw, id = (ushort)(map << 10 | (int)(Mix(hash, 77u) & 1023u)) };
        }

        private bool Blocked(Vector3 middle, Quaternion turn)
        {
            int count = Physics.OverlapBoxNonAlloc(middle, half, touching, turn, layers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (mine(touching[i]))
                    return true;
            return false;
        }

        // Behind the walls of a map you see the back of it
        private bool Buried(Vector3 from)
        {
            bool before = Physics.queriesHitBackfaces;
            int backs = 0;
            for (int i = 0; i < 10; i++)
            {
                Vector3 way = i == 8 ? Vector3.up : i == 9 ? Vector3.down : Quaternion.Euler(-20f, i * 45f, 0f) * Vector3.forward;
                Physics.queriesHitBackfaces = true;
                bool any = Cast(from, way, 100f, out RaycastHit first);
                Physics.queriesHitBackfaces = false;
                if (any && (!Cast(from, way, 100f, out RaycastHit front) || first.distance < front.distance - 0.01f))
                    backs++;
            }
            Physics.queriesHitBackfaces = before;
            return backs > 1;
        }
    }
}
