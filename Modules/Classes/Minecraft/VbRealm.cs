/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/VbRealm.cs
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
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft
{
    /// <summary>Another world: a closed box far away from every map that is not stored anywhere, because everyone works out the same blocks for it. VbWorld.Chunks only has what was changed in it, where the dug bit means that it is air now.</summary>
    internal abstract class VbRealm
    {
        /// <summary>No realm has a cell below this x, and no map has one above it. The network can not send a place that is 1024 m (2048 cells) away from the middle.</summary>
        public const int Edge = 1536;
        /// <summary>In chunks.</summary>
        private const int See = 6;
        private const int Workers = 2, Batch = 4, MostArrivals = 8;

        public static readonly VbRealm[] All = { new VbNether(), new VbEndRealm() };

        public readonly string name;
        /// <summary>The box in cells. High is the first one outside. Both are on borders of chunks.</summary>
        public readonly Vector3Int Low, High;
        /// <summary>Of what is far away, and the light everywhere without a lamp, linear.</summary>
        public Color Sky, Light;
        /// <summary>Where the fog hides everything, in metres.</summary>
        public float Fog = 30f;

        protected VbRealm(string name, Vector3Int low, Vector3Int high)
        {
            this.name = name;
            (Low, High) = (low, high);
        }

        /// <summary>What was there before anyone changed it, only from the cell and Seed. Runs on other threads. Only asked for cells inside of the box.</summary>
        public abstract ushort At(int x, int y, int z);

        public bool Has(Vector3Int cell) => cell.x >= Low.x && cell.x < High.x && cell.y >= Low.y && cell.y < High.y && cell.z >= Low.z && cell.z < High.z;

        public static VbRealm Of(Vector3Int cell)
        {
            if (cell.x < Edge)
                return null;
            foreach (VbRealm realm in All)
                if (realm.Has(cell))
                    return realm;
            return null;
        }

        public static VbRealm Of(Vector3 point) => point.x < Edge * VbWorld.Cell ? null : Of(VbWorld.CellAt(point));
        private static VbRealm OfChunk(Vector3Int at) => Of(at * VbChunk.Size);

        #region Numbers that look random
        /// <summary>Comes with the world, in saves and when someone joins. VbWorld.Clear rolls a new one.</summary>
        public static int Seed { get; private set; } = 1;

        internal static uint Hash(int x, int y, int z, int salt)
        {
            unchecked
            {
                uint hash = (uint)(x * 374761393 + y * 668265263 + z * 1274126177 + salt * 1103515245 + Seed * 987654323);
                hash = (hash ^ hash >> 15) * 2246822519;
                hash = (hash ^ hash >> 13) * 3266489917;
                return hash ^ hash >> 16;
            }
        }

        /// <summary>Smooth noise from 0 to 1023 that changes over 1 &lt;&lt; wide cells sideways and 1 &lt;&lt; high up. Only whole numbers, so that every PC gets the same.</summary>
        internal static int Noise(int x, int y, int z, int wide, int high, int salt)
        {
            int cx = x >> wide, cy = y >> high, cz = z >> wide, fx = Ease(x, wide), fy = Ease(y, high), fz = Ease(z, wide);
            return Mix(Mix(Mix(Corner(0, 0, 0), Corner(1, 0, 0), fx), Mix(Corner(0, 1, 0), Corner(1, 1, 0), fx), fy), Mix(Mix(Corner(0, 0, 1), Corner(1, 0, 1), fx), Mix(Corner(0, 1, 1), Corner(1, 1, 1), fx), fy), fz);

            int Corner(int a, int b, int c) => (int)(Hash(cx + a, cy + b, cz + c, salt) & 1023);
            static int Mix(int a, int b, int part) => a + ((b - a) * part >> 10);
            static int Ease(int at, int size)
            {
                int part = ((at & (1 << size) - 1) << 10) >> size;
                return part * part / 1024 * (3072 - 2 * part) / 1024;
            }
        }
        #endregion

        #region What is near you
        private sealed class Part
        {
            public VbChunk chunk;
            public int near, needs;
        }

        private static readonly Dictionary<Vector3Int, Part> parts = new Dictionary<Vector3Int, Part>();
        private static readonly HashSet<Vector3Int> making = new HashSet<Vector3Int>();
        private static readonly List<Vector3Int> wanted = new List<Vector3Int>(), far = new List<Vector3Int>();
        private static readonly ConcurrentQueue<(int session, Vector3Int at, ushort[] cells)> made = new ConcurrentQueue<(int, Vector3Int, ushort[])>();
        private static Vector3Int seenFrom, seenNext;
        private static int session, busy;
        private static bool fresh;

        /// <summary>A chunk and all around it are there, so it can be drawn. And one is gone again.</summary>
        internal static Action<Vector3Int> Built = _ => { }, Freed = _ => { };

        /// <summary>The blocks of a chunk as they are now, null while they are not there.</summary>
        internal static VbChunk Look(Vector3Int at) => parts.TryGetValue(at, out Part part) ? part.chunk : null;
        internal static bool Ready(Vector3Int at) => parts.TryGetValue(at, out Part part) && part.near == part.needs;

        /// <summary>For the cells of chunks that are not there. VbWorld.Get asks for it.</summary>
        internal ushort Now(Vector3Int cell)
        {
            if (VbWorld.Chunks.TryGetValue(VbWorld.ChunkOf(cell), out VbChunk changed))
            {
                int index = VbChunk.Index(cell);
                if (changed.cells[index] != 0 || changed.Dug(index))
                    return changed.cells[index];
            }
            return At(cell.x, cell.y, cell.z);
        }

        /// <summary>Makes what is near one of the two places and forgets the rest. Every frame.</summary>
        internal static void Stream(Vector3 head, Vector3? next)
        {
            bool here = Of(head) != null, there = next.HasValue && Of(next.Value) != null;
            if (!here && !there)
            {
                if (parts.Count + making.Count > 0)
                    Free();
                return;
            }
            Vector3Int from = VbWorld.ChunkOf(VbWorld.CellAt(here ? head : next.Value)), to = there ? VbWorld.ChunkOf(VbWorld.CellAt(next.Value)) : from;
            if (from != seenFrom || to != seenNext || !fresh)
            {
                (seenFrom, seenNext, fresh) = (from, to, true);
                Want();
            }
            for (int i = 0; i < MostArrivals && made.TryDequeue(out (int session, Vector3Int at, ushort[] cells) one);)
                if (one.session == session)
                {
                    busy--;
                    making.Remove(one.at);
                    if (Near(one.at) > (See + 1) * (See + 1))
                        continue;
                    Arrive(one.at, one.cells);
                    i++;
                }
            for (; busy < Workers * Batch && wanted.Count > 0;)
            {
                int count = Math.Min(Batch, wanted.Count), mine = session;
                Vector3Int[] some = wanted.GetRange(wanted.Count - count, count).ToArray();
                wanted.RemoveRange(wanted.Count - count, count);
                making.UnionWith(some);
                busy += count;
                Task.Run(() =>
                {
                    for (int i = some.Length - 1; i >= 0; i--)
                        made.Enqueue((mine, some[i], Make(some[i])));
                });
            }
        }

        private static int Near(Vector3Int at) => Math.Min((at - seenFrom).sqrMagnitude, (at - seenNext).sqrMagnitude);

        private static void Want()
        {
            wanted.Clear();
            for (int pass = 0; pass < (seenFrom == seenNext ? 1 : 2); pass++)
                for (int x = -See; x <= See; x++)
                    for (int y = -See; y <= See; y++)
                        for (int z = -See; z <= See; z++)
                        {
                            Vector3Int at = (pass == 0 ? seenFrom : seenNext) + new Vector3Int(x, y, z);
                            if (x * x + y * y + z * z <= See * See && !parts.ContainsKey(at) && !making.Contains(at) && OfChunk(at) != null && (pass == 0 || !wanted.Contains(at)))
                                wanted.Add(at);
                        }
            // The nearest is the last, which goes first
            wanted.Sort((one, two) => Near(two).CompareTo(Near(one)));
            far.Clear();
            foreach (Vector3Int at in parts.Keys)
                if (Near(at) > (See + 1) * (See + 1))
                    far.Add(at);
            foreach (Vector3Int at in far)
                Leave(at);
        }

        internal static ushort[] Make(Vector3Int at)
        {
            ushort[] cells = new ushort[VbChunk.Cells];
            VbRealm realm = OfChunk(at);
            Vector3Int from = at * VbChunk.Size;
            for (int i = 0; i < cells.Length; i++)
                cells[i] = realm.At(from.x + (i & 15), from.y + (i >> 4 & 15), from.z + (i >> 8));
            return cells;
        }

        private static void Arrive(Vector3Int at, ushort[] cells)
        {
            if (VbWorld.Chunks.TryGetValue(at, out VbChunk changed))
                for (int i = 0; i < cells.Length; i++)
                    if (changed.cells[i] != 0 || changed.Dug(i))
                        cells[i] = changed.cells[i];
            Part part = parts[at] = new Part { chunk = new VbChunk(at, cells) { filled = 1 } };
            for (int i = 0; i < 27; i++)
            {
                Vector3Int beside = Beside(at, i);
                if (i == 13 || OfChunk(beside) == null)
                    continue;
                part.needs++;
                if (!parts.TryGetValue(beside, out Part other))
                    continue;
                part.near++;
                if (++other.near == other.needs)
                    Built(beside);
            }
            if (part.near == part.needs)
                Built(at);
        }

        private static void Leave(Vector3Int at)
        {
            if (!parts.Remove(at))
                return;
            for (int i = 0; i < 27; i++)
                if (i != 13 && parts.TryGetValue(Beside(at, i), out Part other))
                    other.near--;
            VbWorld.Forget(at);
            Freed(at);
        }

        private static Vector3Int Beside(Vector3Int at, int i) => at + new Vector3Int(i % 3 - 1, i / 3 % 3 - 1, i / 9 - 1);

        /// <summary>Everything that was made goes, because the world is another one or nobody is here.</summary>
        internal static void Free()
        {
            session++;
            busy = 0;
            fresh = false;
            wanted.Clear();
            making.Clear();
            while (made.TryDequeue(out _)) { }
            far.Clear();
            far.AddRange(parts.Keys);
            parts.Clear();
            foreach (Vector3Int at in far)
            {
                VbWorld.Forget(at);
                Freed(at);
            }
        }

        /// <summary>Before anything of a world is there.</summary>
        internal static void Sow(int seed)
        {
            Free();
            Seed = seed;
        }
        #endregion
    }
}
