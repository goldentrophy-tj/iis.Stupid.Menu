/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/VbPaths.cs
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

using iiMenu.Modules.Classes.Minecraft.Blocks;
using iiMenu.Modules.Classes.Minecraft.Mobs;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft
{
    /// <summary>The way one creature walks, and when it has to look again.</summary>
    internal sealed class VbTrail
    {
        internal readonly Vector3[] points = new Vector3[VbPaths.Longest];
        internal int count, at, version, fails;
        /// <summary>Whole when it ends where the creature wants to go, else it ends as near as it gets. Direct when nothing is in the way.</summary>
        internal bool whole, waits, direct, known;
        internal Vector3 goal;
        internal float drop, lookAt, again, feelUntil, near, nearAt;

        internal void Drop()
        {
            count = at = 0;
            whole = direct = known = false;
        }
    }

    /// <summary>Finds ways through the blocks and the map, a little every tick for one creature after the other.</summary>
    internal static class VbPaths
    {
        internal const int Longest = 64;
        private const int MostSteps = 700, FewSteps = 150, MostNodes = 3000, Work = 420, ForLooks = 140, CastWork = 4, MostKnown = 24000;
        private const float Cell = VbWorld.Cell, Climb = 0.6f, Ball = 0.2f, Deep = 5.1f, Ahead = 6f;
        private const int Row = 6;
        private static readonly Vector3Int[] ways = { new Vector3Int(1, 0, 0), new Vector3Int(0, 0, 1), new Vector3Int(-1, 0, 0), new Vector3Int(0, 0, -1) };

        private static int left;
        internal static int Version;
        private static float forgetAt;
        /// <summary>What the map answered. It rarely changes, so nobody has to ask twice.</summary>
        private static readonly Dictionary<long, float> known = new Dictionary<long, float>(MostKnown);
        private static readonly Queue<VbMob> line = new Queue<VbMob>();

        internal static void Forget()
        {
            known.Clear();
            line.Clear();
            lost.Clear();
            who = null;
        }

        /// <summary>The ground is cut a moment after somebody digs.</summary>
        internal static void OnDug(Vector3Int cell, bool now)
        {
            Version++;
            forgetAt = Mathf.Min(forgetAt, VbMobs.Now + 1f);
        }

        internal static void Tick()
        {
            left = Work;
            if (VbMobs.Now >= forgetAt || known.Count > MostKnown - 500)
            {
                known.Clear();
                forgetAt = VbMobs.Now + 30f;
            }
            while (left > ForLooks)
            {
                if (who == null)
                {
                    if (line.Count == 0)
                        return;
                    who = line.Dequeue();
                    if (who.Gone || who.Dying)
                        who = null;
                    else
                        Begin();
                }
                else if (who.Gone || who.Dying)
                    who = null;
                else if (Expand())
                    who = null;
            }
        }

        internal static void Ask(VbMob mob)
        {
            if (mob.Trail.waits)
                return;
            mob.Trail.waits = true;
            line.Enqueue(mob);
        }

        internal static bool Busy => left <= 0;

        #region One step
        private static long Key(Vector3 at, int what, float more = 0f)
        {
            Vector3Int cell = VbWorld.CellAt(at);
            return (long)(cell.x & 0xffff) << 40 | (long)(cell.z & 0xffff) << 24 | (long)(Mathf.RoundToInt(at.y * 8f) & 0xffff) << 8 | (long)(Mathf.Clamp(Mathf.RoundToInt(more * 8f), 0, 31) << 3 | what);
        }

        private static bool Map(Vector3 from, Vector3 way, float length, float radius, out Vector3 point, out Vector3 normal)
        {
            left -= CastWork;
            return VbMobs.Map(from, way, length, radius, out point, out normal);
        }

        /// <summary>Looks from as high as its head, so what hangs lower is found too.</summary>
        private static float MapFloor(Vector3 at, float up, int what = 4)
        {
            long key = Key(at, what, up);
            if (!known.TryGetValue(key, out float y))
                known[key] = y = Map(at + Vector3.up * up, Vector3.down, up + Deep, 0f, out Vector3 point, out Vector3 normal) && normal.y > 0.5f ? point.y : float.MinValue;
            return y;
        }

        private static bool MapWall(Vector3 from, Vector3 to, int way, float rise, bool exact)
        {
            long key = exact ? 0 : Key(from, way, rise);
            if (!exact && known.TryGetValue(key, out float wall))
                return wall > 0f;
            Vector3 go = new Vector3(to.x - from.x, 0f, to.z - from.z);
            float length = go.magnitude;
            if (!exact && rise < 0.06f)
            {
                // One look along the row answers for the cells behind this one too
                int free = Row;
                if (Map(from + Vector3.up * (0.3f + Ball), go / length, Row * Cell, Ball, out Vector3 point, out _))
                    free = Mathf.FloorToInt((Vector3.Dot(point - from, go / length) - Ball) / Cell);
                for (int i = 0; i < free; i++)
                    known[Key(from + (Vector3)ways[way] * (i * Cell), way)] = 0f;
                if (free > 0)
                    return false;
            }
            bool shut = length > 0.01f && Wall(from + Vector3.up * rise, go / length, length, Ball);
            if (!exact)
                known[key] = shut ? 1f : 0f;
            return shut;
        }

        /// <summary>If the map is in the way of a body of this width. What it can step on is not.</summary>
        internal static bool Wall(Vector3 feet, Vector3 way, float length, float ball)
        {
            if (!Map(feet + Vector3.up * (0.3f + ball), way, length, ball, out Vector3 point, out Vector3 normal) || normal.y >= 0.5f)
                return false;
            return !Map(new Vector3(point.x, feet.y + Climb, point.z) + way * 0.05f, Vector3.down, Climb, 0f, out Vector3 top, out normal) || normal.y < 0.5f
                || Map(new Vector3(feet.x, top.y + 0.3f + ball, feet.z), way, length, ball, out _, out normal) && normal.y < 0.5f;
        }

        private static bool Wet(Vector3Int cell) => VbWorld.Block(VbWorld.Get(cell)) == VbData.Water;

        /// <summary>Where its feet are when it swims here. Only in water it can not stand in.</summary>
        internal static bool Surface(Vector3 at, float down, out float y)
        {
            y = 0f;
            if (VbWorld.Fluids == 0)
                return false;
            Vector3Int cell = VbWorld.CellAt(at + Vector3.up * 0.1f);
            for (int last = Mathf.FloorToInt((at.y - down) / Cell); !Wet(cell); cell.y--)
                if (cell.y <= last || VbMobs.Full(cell))
                    return false;
            bool deep = Wet(cell + Vector3Int.down);
            for (int i = 0; i < 16 && Wet(cell + Vector3Int.up); i++, cell.y++)
                deep = true;
            y = (cell.y + 1) * Cell - 0.35f;
            return deep;
        }

        private static bool HotCell(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            return value != 0 && (VbWorld.Block(value) == VbData.Magma || VbWorld.Block(value) == VbData.Fire || VbWorld.Block(value) == VbData.Campfire && VbMusic.Burns(VbWorld.Meta(value)));
        }

        /// <summary>If it burns with its feet here.</summary>
        internal static bool Hot(Vector3 feet) => HotCell(VbWorld.CellAt(feet + Vector3.up * 0.2f));

        /// <summary>From here to the middle of the next cell. Extra is what makes it a bad way.</summary>
        private static bool Step(VbMob mob, Vector3 at, int way, float drop, bool exact, out Vector3 there, out float extra)
        {
            left--;
            extra = 0f;
            Vector3Int cell = VbWorld.CellAt(at) + ways[way];
            there = VbWorld.Middle(cell);
            there.y = at.y;
            bool doors = mob.Kind == VbMobKind.Villager;
            if (!VbMobs.Built(there, Climb, drop, doors, out float y))
                return false;
            float up = Mathf.Max(Climb, mob.Sort.height - 0.05f), ground = MapFloor(there, up);
            // A slope or a stair can rise more than one step in a cell
            if (ground < at.y - Climb || ground > at.y + Climb)
            {
                Vector3 half = new Vector3((at.x + there.x) * 0.5f, at.y, (at.z + there.z) * 0.5f);
                half.y = MapFloor(half, up, 6 + (way & 1));
                if (half.y > at.y + 0.1f && half.y < at.y + Climb)
                    ground = MapFloor(new Vector3(there.x, half.y, there.z), up);
                else
                    half.y = at.y;
                if (ground > half.y + Climb)
                    return false;
            }
            if (ground > y && ground >= at.y - drop)
                y = ground;
            if (Surface(there, drop, out float top) && top > y)
            {
                y = top;
                extra = 2f;
            }
            if (y == float.MinValue)
                return false;
            float high = Mathf.Max(y, at.y);
            if (!VbMobs.Fits(new Vector3(there.x, high, there.z), mob.Sort.height, doors) || MapWall(at, there, way, Mathf.Max(0f, y - at.y), exact))
                return false;
            there.y = y;
            if (Hot(there) && !Hot(at))
                return false;
            Vector3Int feet = VbWorld.CellAt(there + Vector3.up * 0.2f);
            if (doors && VbMobs.Full(feet))
                extra += 0.5f;
            foreach (Vector3Int side in ways)
                if (HotCell(feet + side) || HotCell(feet + side + Vector3Int.down))
                    extra += 1f;
            return true;
        }

        /// <summary>If it can walk straight there, or at least the next 6 meters. Any also takes water, doors and the side of lava.</summary>
        internal static bool Clear(VbMob mob, Vector3 from, Vector3 to, float drop, bool any = false)
        {
            Vector3 way = new Vector3(to.x - from.x, 0f, to.z - from.z);
            float all = way.magnitude, length = Mathf.Min(all, Ahead);
            if (length < 0.05f)
                return Mathf.Abs(to.y - from.y) < 0.8f;
            way /= all;
            Vector3Int cell = VbWorld.CellAt(from);
            Vector3 at = VbWorld.Middle(cell);
            at.y = from.y;
            int onX = way.x > 0f ? 0 : 2, onZ = way.z > 0f ? 1 : 3;
            float perX = Cell / Mathf.Max(Mathf.Abs(way.x), 1e-5f), perZ = Cell / Mathf.Max(Mathf.Abs(way.z), 1e-5f);
            float nextX = Mathf.Abs((way.x > 0f ? cell.x + 1 : cell.x) * Cell - from.x) / Cell * perX, nextZ = Mathf.Abs((way.z > 0f ? cell.z + 1 : cell.z) * Cell - from.z) / Cell * perZ;
            while (Mathf.Min(nextX, nextZ) < length)
            {
                // Close to a corner its body is in both cells
                if (Mathf.Abs(nextX - nextZ) < 0.3f)
                {
                    if (!Step(mob, at, onX, drop, false, out Vector3 x, out float a) || !Step(mob, at, onZ, drop, false, out Vector3 z, out float b)
                        || !Step(mob, x, onZ, drop, false, out Vector3 end, out float c) || !Step(mob, z, onX, drop, false, out _, out _) || !any && a + b + c > 0f)
                        return false;
                    at = end;
                    nextX += perX;
                    nextZ += perZ;
                    continue;
                }
                bool first = nextX < nextZ;
                if (!Step(mob, at, first ? onX : onZ, drop, false, out at, out float extra) || !any && extra > 0f)
                    return false;
                if (first)
                    nextX += perX;
                else
                    nextZ += perZ;
            }
            // Down a hole it has to know how it goes on
            if (length == all ? Mathf.Abs(at.y - to.y) > 0.8f : at.y < from.y - 1.1f)
                return false;
            return Mathf.Abs(at.y - from.y) > 0.2f || !Map(from + Vector3.up * (0.3f + Ball), way, length, Ball, out _, out Vector3 normal) || normal.y > 0.5f;
        }

        /// <summary>The ground under somebody's head, or the head when they are high up.</summary>
        internal static Vector3 Foot(Vector3 head)
        {
            left -= CastWork;
            if (VbMobs.Floor(head, 0.1f, 2.5f, out float y))
                head.y = y;
            if (Surface(head, 2.5f, out float top) && top > head.y)
                head.y = top;
            return head;
        }
        #endregion

        #region Searching
        private static readonly Vector3[] spot = new Vector3[MostNodes];
        private static readonly float[] cost = new float[MostNodes], extras = new float[MostNodes];
        private static readonly int[] from = new int[MostNodes], links = new int[MostNodes * 4];
        private static readonly bool[] done = new bool[MostNodes];
        private static readonly Dictionary<long, int> nodes = new Dictionary<long, int>(MostNodes);
        private static readonly List<(float guess, int node)> open = new List<(float, int)>(MostNodes * 2);
        private static readonly List<Vector3> chain = new List<Vector3>(MostSteps);
        /// <summary>Where nobody found a way to lately. They look less far for those.</summary>
        private static readonly List<(Vector3Int goal, float until, int version)> lost = new List<(Vector3Int, float, int)>();
        private static VbMob who;
        private static Vector3 goal;
        private static int count, steps, most, best;
        private static float bestAway, drop;

        private static void Begin()
        {
            goal = who.Trail.goal;
            drop = who.Trail.drop;
            count = steps = best = 0;
            nodes.Clear();
            open.Clear();
            lost.RemoveAll(past);
            Vector3Int cell = VbWorld.CellAt(goal);
            most = MostSteps;
            foreach ((Vector3Int goal, float until, int version) one in lost)
                if ((one.goal - cell).sqrMagnitude <= 4)
                    most = FewSteps;
            Node(who.Position, 0f);
            bestAway = Vector3.Distance(who.Position, goal);
            Reach(0, -1, 0f);
        }

        private static readonly System.Predicate<(Vector3Int goal, float until, int version)> past = one => VbMobs.Now > one.until || one.version != Version;

        private static int Node(Vector3 at, float extra)
        {
            Vector3Int cell = VbWorld.CellAt(at);
            long key = Place(cell, at.y);
            if (nodes.TryGetValue(key, out int node))
                return node;
            if (count == MostNodes)
                return -1;
            nodes[key] = count;
            spot[count] = at;
            extras[count] = extra;
            cost[count] = float.MaxValue;
            done[count] = false;
            for (int i = 0; i < 4; i++)
                links[count * 4 + i] = -2;
            return count++;
        }

        private static long Place(Vector3Int cell, float y) => (long)(cell.x & 0xffff) << 32 | (long)(cell.z & 0xffff) << 16 | (long)(Mathf.RoundToInt(y * 4f) & 0xffff);

        private static bool Done(Vector3Int cell, float y) => nodes.TryGetValue(Place(cell, y), out int node) && done[node];

        private static int Link(int node, int way)
        {
            int link = links[node * 4 + way];
            if (link != -2)
                return link;
            link = Step(who, spot[node], way, drop, node == 0, out Vector3 there, out float extra) ? Node(there, extra) : -1;
            return links[node * 4 + way] = link;
        }

        private static void Reach(int node, int before, float length)
        {
            if (node < 0 || done[node])
                return;
            float now = before < 0 ? 0f : cost[before] + length + extras[node] + Mathf.Max(0f, spot[before].y - spot[node].y) * 0.3f;
            if (now >= cost[node] - 0.001f)
                return;
            cost[node] = now;
            from[node] = before;
            float x = Mathf.Abs(spot[node].x - goal.x), z = Mathf.Abs(spot[node].z - goal.z);
            Push(now + 1.25f * (Mathf.Max(x, z) + 0.414f * Mathf.Min(x, z) + 0.5f * Mathf.Abs(spot[node].y - goal.y)), node);
        }

        /// <summary>True when the search is over.</summary>
        private static bool Expand()
        {
            left--;
            if (open.Count == 0 || steps >= most)
            {
                Finish(best, false);
                return true;
            }
            int node = Pop();
            if (done[node])
                return false;
            done[node] = true;
            steps++;
            Vector3 way = goal - spot[node];
            float flat = way.x * way.x + way.z * way.z, away = way.magnitude;
            if (flat < 0.36f && Mathf.Abs(way.y) < 0.8f)
            {
                Vector3Int cell = VbWorld.CellAt(spot[node]), end = VbWorld.CellAt(goal);
                if (cell.x == end.x && cell.z == end.z || VbMobs.Full(end) || !Map(spot[node] + Vector3.up * 0.5f, way / away, away, 0f, out _, out _))
                {
                    Finish(node, true);
                    return true;
                }
            }
            if (away < bestAway - 0.2f)
            {
                bestAway = away;
                best = node;
            }
            Vector3Int here = VbWorld.CellAt(spot[node]);
            for (int i = 0; i < 4; i++)
                if (!Done(here + ways[i], spot[node].y))
                    Reach(Link(node, i), node, Cell);
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) & 3;
                if (Done(here + ways[i] + ways[next], spot[node].y))
                    continue;
                int a = Link(node, i), b = Link(node, next);
                if (a < 0 || b < 0)
                    continue;
                int end = Link(a, next);
                if (end >= 0 && end == Link(b, i))
                    Reach(end, node, Cell * 1.414f);
            }
            return false;
        }

        private static void Finish(int node, bool whole)
        {
            VbTrail trail = who.Trail;
            chain.Clear();
            for (; node > 0; node = from[node])
                chain.Add(spot[node]);
            trail.count = trail.at = 0;
            for (int i = chain.Count - 1; i >= 0 && trail.count < Longest; i--)
            {
                // Only the corners
                if (i > 0 && trail.count > 0 && (chain[i - 1] - 2f * chain[i] + chain[i + 1]).sqrMagnitude < 0.0001f)
                    continue;
                trail.points[trail.count++] = chain[i];
            }
            bool cut = chain.Count > 0 && trail.count == Longest && trail.points[Longest - 1] != chain[0];
            trail.whole = whole && !cut;
            trail.known = true;
            trail.waits = false;
            trail.version = Version;
            trail.fails = whole ? 0 : Mathf.Min(trail.fails + 1, 3);
            trail.again = VbMobs.Now + (whole ? 1f : 1.5f * trail.fails);
            trail.near = float.MaxValue;
            if (!whole && lost.Count < 16)
                lost.Add((VbWorld.CellAt(goal), VbMobs.Now + 10f, Version));
        }

        private static void Push(float guess, int node)
        {
            int at = open.Count;
            open.Add((guess, node));
            while (at > 0 && open[(at - 1) >> 1].guess > guess)
            {
                open[at] = open[(at - 1) >> 1];
                at = (at - 1) >> 1;
            }
            open[at] = (guess, node);
        }

        private static int Pop()
        {
            int node = open[0].node, last = open.Count - 1, at = 0;
            (float guess, int node) moved = open[last];
            open.RemoveAt(last);
            for (int child = 1; child < last; child = at * 2 + 1)
            {
                if (child + 1 < last && open[child + 1].guess < open[child].guess)
                    child++;
                if (open[child].guess >= moved.guess)
                    break;
                open[at] = open[child];
                at = child;
            }
            if (last > 0)
                open[at] = moved;
            return node;
        }
        #endregion
    }
}
