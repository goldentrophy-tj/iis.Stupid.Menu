/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/VbWorld.cs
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
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft
{
    public sealed class VbChunk
    {
        public const int Size = 16, Cells = Size * Size * Size;
        public readonly ushort[] cells;
        public readonly Vector3Int at;
        internal readonly int x, y, z;
        public int filled, holes;
        /// <summary>One bit for each cell where the map itself was dug away. A block can stand in such a cell too.</summary>
        public ulong[] dug;
        /// <summary>A row of bits along x for each z: the columns with a block that light does not go through.</summary>
        internal readonly ushort[] roof;
        public ushort Whole(int index) => (ushort)(cells[index] | (Dug(index) ? VbWorld.DugBit : 0));
        public bool Dug(int index) => dug != null && (dug[index >> 6] >> (index & 63) & 1) != 0;
        public VbChunk(Vector3Int at) : this(at, new ushort[Cells]) { }
        internal VbChunk(Vector3Int at, ushort[] cells)
        {
            this.at = at;
            this.cells = cells;
            roof = cells == null ? null : new ushort[Size];
            (x, y, z) = (at.x, at.y, at.z);
        }
        public static int Index(Vector3Int cell) => (cell.x & 15) | (cell.y & 15) << 4 | (cell.z & 15) << 8;
        public Vector3Int CellOf(int index) => at * Size + new Vector3Int(index & 15, index >> 4 & 15, index >> 8 & 15);
    }

    /// <summary>What is inside a crate or a kiln. A kiln has three slots: in, fuel, out.</summary>
    public sealed class VbBox
    {
        public VbStack[] slots;
        public float burn, cook;
        /// <summary>A sign has no slots, but words and their color.</summary>
        public string text;
        public byte ink = 15;
    }

    public sealed class VbDrop
    {
        public int id;
        public VbStack stack;
        public Vector3 position;
        public float age;
    }

    public enum VbAct : byte { Break = 1, Place, Use, BoxPut, BoxTake, PickUp, Drop, HitMob, SpawnMob, Ignite, Scoop, Mine, Clear, Apply, Throw, UseMob, Trade, Vehicle, Write }

    /// <summary>Something a player wants to do to the world. The host runs it.</summary>
    public struct VbAction
    {
        public VbAct kind;
        public Vector3Int cell;
        /// <summary>Break and Mine: the held item. Place: the cell value. Box: the slot is in id. Mine: what the map is made of there is in id. Apply: the held item, and the side is in id. UseMob: the held item, and the creature is in id. Trade: which one from 1, 0 to leave. Vehicle: a VbRideAct and 8 times the held item, and the vehicle is in id.</summary>
        public ushort value;
        public VbStack stack;
        public int id;
        public float amount;
        public Vector3 point, push;
        /// <summary>Write: what the sign says.</summary>
        public string text;
        /// <summary>The enchantments of the held item, for Break, Mine and HitMob.</summary>
        public ulong magic;
    }

    /// <summary>The blocks, drops and boxes of the world that is open. Everyone has all of it, but only the host changes it.</summary>
    public static class VbWorld
    {
        public const float Cell = 0.5f, CookTime = 8f, DropLife = 300f;
        public const int MostBlocks = 60000, MostBuilt = 600, MostChunks = 6000, MostDrops = 200, MostBoxes = 300, MostReach = 4000, MostFluid = 2500, CrateSlots = 27, MostDug = 2000000;
        /// <summary>In saves and packets this bit of a cell says that the map was dug away there.</summary>
        public const ushort DugBit = 0x8000;

        public static readonly Dictionary<Vector3Int, VbChunk> Chunks = new Dictionary<Vector3Int, VbChunk>();
        public static readonly Dictionary<Vector3Int, VbBox> Boxes = new Dictionary<Vector3Int, VbBox>();
        public static readonly Dictionary<int, VbDrop> Drops = new Dictionary<int, VbDrop>();
        private static readonly Queue<Vector3Int> flowing = new Queue<Vector3Int>();
        private static readonly HashSet<Vector3Int> flowingSet = new HashSet<Vector3Int>();
        private static readonly List<Vector3Int> due = new List<Vector3Int>();
        private static readonly List<int> gone = new List<int>();
        private static readonly Queue<Vector3Int> told = new Queue<Vector3Int>();
        private static readonly HashSet<Vector3Int> toldSet = new HashSet<Vector3Int>();
        private static readonly SortedDictionary<long, List<(Vector3Int cell, int what)>> plans = new SortedDictionary<long, List<(Vector3Int, int)>>();
        private static readonly HashSet<(Vector3Int, int)> planned = new HashSet<(Vector3Int, int)>();
        private static readonly List<VbChunk> living = new List<VbChunk>();
        private static readonly System.Random dice = new System.Random();
        private const int MostTold = 20000, RandomCells = 6, MostWork = 5;
        private static bool awake, telling;
        /// <summary>Seconds the clock is ahead because people slept, from 0 to 1199. The host decides it.</summary>
        public static int Slept { get; set; }
        /// <summary>Someone went to bed.</summary>
        public static Func<int, bool> Rests;
        /// <summary>Goes up 10 times a second on the host.</summary>
        public static long Now { get; private set; }
        public static readonly Vector3Int[] Sides = { new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };

        public static int Count { get; private set; }
        public static int Fluids { get; private set; }
        public static int DugCount { get; private set; }
        /// <summary>How many chunks have a block in them.</summary>
        private static int built;
        /// <summary>Called once for each world when something does not fit into it any more, with what is too much.</summary>
        internal static Action<string> Full = _ => { };
        private static bool full;
        private static int lastDrop;
        private static float nextFlow;

        /// <summary>True when this PC runs the world. The networking changes it.</summary>
        public static bool Hosting = true;
        public static bool Creative;
        /// <summary>Set by whoever can look at the map. True when the map itself fills this cell.</summary>
        public static Func<Vector3Int, bool> MapSolid = _ => false;

        /// <summary>Cell, value before, value now.</summary>
        public static event Action<Vector3Int, ushort, ushort> Changed;
        public static event Action Cleared;
        /// <summary>The map was dug away in a cell, or is whole there again.</summary>
        public static event Action<Vector3Int, bool> DugChanged;
        /// <summary>A whole chunk was put in at once. Its dug cells are only told here, its blocks also one by one.</summary>
        internal static event Action<VbChunk> Filled;
        /// <summary>A world is being opened or sent, so nothing that changes now is seen or heard.</summary>
        internal static bool Filling;
        public static event Action<Vector3Int> BoxChanged;
        public static event Action<VbDrop> DropAdded;
        /// <summary>Id and who took it, 0 for nobody.</summary>
        public static event Action<int, int> DropGone;
        /// <summary>Center, reach in cells, damage in the middle.</summary>
        public static event Action<Vector3, float, float> Exploded;
        /// <summary>Every tick of the world on the host, before the blocks do something.</summary>
        public static event Action Ticked;

        /// <summary>A client wants the host to do this. Set by the networking.</summary>
        public static Action<VbAction> SendToHost;
        /// <summary>Hands items to a player by actor number. Set by the player part for yourself and the networking for others.</summary>
        public static Action<int, VbStack> Give = (_, __) => { };
        public static Func<int> Me = () => 0;
        public static Func<VbAction, int, bool> MobHit = (_, __) => false, MobSpawn = (_, __) => false, Throws = (_, __) => false, MobUse = (_, __) => false;
        /// <summary>Set by whoever can look at the map. True when the map can be made of this block in this cell.</summary>
        public static Func<Vector3Int, byte, bool> MapHas = (_, __) => false;

        public static byte Block(ushort value) => (byte)value;
        public static byte Meta(ushort value) => (byte)(value >> 8);
        public static ushort Value(byte block, int meta = 0) => (ushort)(block | meta << 8);
        public static VbBlock BlockAt(Vector3Int cell) => VbData.Blocks[Block(Get(cell))];
        public static Vector3Int CellAt(Vector3 point) => Vector3Int.FloorToInt(point / Cell);
        public static Vector3 Middle(Vector3Int cell) => ((Vector3)cell + new Vector3(0.5f, 0.5f, 0.5f)) * Cell;
        public static Vector3Int ChunkOf(Vector3Int cell) => new Vector3Int(cell.x >> 4, cell.y >> 4, cell.z >> 4);
        public static bool InReach(Vector3Int cell) => cell.x > -MostReach && cell.x < MostReach && cell.y > -MostReach && cell.y < MostReach && cell.z > -MostReach && cell.z < MostReach;
        /// <summary>How high you stand on what is in this cell.</summary>
        internal static float High(Vector3Int cell)
        {
            ushort value = Get(cell);
            return VbData.Blocks[Block(value)]?.High(Meta(value)) ?? 1f;
        }

        public static bool Solid(Vector3Int cell) => BlockAt(cell)?.Solid == true || MapSolid(cell);
        public static bool Open(ushort value) => value == 0 || Block(value) == VbData.Fire || VbData.Blocks[Block(value)]?.shape == VbShape.Fluid;

        // The chunks of the last Gets, because redstone asks for the same few thousands of times a tick. Also the ones that are not there, without cells
        private static readonly VbChunk[] recent = new VbChunk[64];
        private static int Recent(Vector3Int at) => (at.x & 3) | (at.y & 3) << 2 | (at.z & 3) << 4;

        public static ushort Get(Vector3Int cell) => Near(cell) is VbChunk chunk ? chunk.cells == null ? (ushort)0 : chunk.cells[VbChunk.Index(cell)] : VbRealm.Of(cell).Now(cell);

        /// <summary>Null for a chunk of a realm that is not made yet.</summary>
        private static VbChunk Near(Vector3Int cell)
        {
            int x = cell.x, y = cell.y, z = cell.z;
            VbChunk chunk = recent[(x >> 4 & 3) | (y >> 2 & 12) | (z & 48)];
            if (chunk == null || chunk.x != x >> 4 || chunk.y != y >> 4 || chunk.z != z >> 4)
            {
                Vector3Int at = ChunkOf(cell);
                if (x >= VbRealm.Edge && VbRealm.Of(cell) != null)
                {
                    if ((chunk = VbRealm.Look(at)) == null)
                        return null;
                }
                else if (!Chunks.TryGetValue(at, out chunk))
                    chunk = new VbChunk(at, null);
                recent[Recent(at)] = chunk;
            }
            return chunk;
        }

        /// <summary>The chunk of a realm is not there any more.</summary>
        internal static void Forget(Vector3Int at)
        {
            if (recent[Recent(at)]?.at == at)
                recent[Recent(at)] = null;
        }

        /// <summary>Only for the host and for what the host said. False when it is outside or there are too many blocks.</summary>
        public static bool Set(Vector3Int cell, ushort value)
        {
            if (!InReach(cell) || value != 0 && VbData.Blocks[Block(value)] == null)
                return false;
            if (cell.x >= VbRealm.Edge && VbRealm.Of(cell) is VbRealm realm)
                return Set(realm, cell, value);
            Vector3Int at = ChunkOf(cell);
            bool there = Chunks.TryGetValue(at, out VbChunk chunk);
            if (!there && value == 0)
                return true;
            if (!there && Chunks.Count >= MostChunks)
                return Refuse("places");
            int index = VbChunk.Index(cell);
            ushort before = there ? chunk.cells[index] : (ushort)0;
            if (before == value)
                return true;
            if (before == 0 && (Count >= MostBlocks || (!there || chunk.filled == 0) && built >= MostBuilt))
                return Refuse("blocks");
            if (!there)
                Chunks[at] = recent[Recent(at)] = chunk = new VbChunk(at);
            chunk.cells[index] = value;
            Counted(chunk, (value == 0 ? 0 : 1) - (before == 0 ? 0 : 1));
            Fluids += (IsFluid(value) ? 1 : 0) - (IsFluid(before) ? 1 : 0);
            if (IsOpaque(value))
                chunk.roof[index >> 8] |= (ushort)(1 << (index & 15));
            else if (IsOpaque(before))
            {
                bool left = false;
                for (int i = index & ~240, end = i + 256; i < end && !left; i += 16)
                    left = IsOpaque(chunk.cells[i]);
                if (!left)
                    chunk.roof[index >> 8] &= (ushort)~(1 << (index & 15));
            }
            if (chunk.filled + chunk.holes == 0)
                Chunks.Remove(at);
            After(cell, before, value);
            return true;
        }

        private static bool Refuse(string what)
        {
            if (!full)
                Full(what);
            full = true;
            return false;
        }

        private static void Counted(VbChunk chunk, int more)
        {
            built += chunk.filled == 0 && more > 0 ? 1 : chunk.filled > 0 && chunk.filled + more == 0 ? -1 : 0;
            chunk.filled += more;
            Count += more;
        }

        private static void After(Vector3Int cell, ushort before, ushort value)
        {
            if (Block(before) != Block(value))
                if (Boxes.Remove(cell))
                    BoxChanged?.Invoke(cell);
            if (Hosting && awake)
                Tell(cell);
            Changed?.Invoke(cell, before, value);
        }

        /// <summary>Only what is not as it was made is kept, and what was taken away counts as well.</summary>
        private static bool Set(VbRealm realm, Vector3Int cell, ushort value)
        {
            ushort before = Get(cell);
            if (before == value)
                return true;
            Vector3Int at = ChunkOf(cell);
            int index = VbChunk.Index(cell);
            bool has = value != realm.At(cell.x, cell.y, cell.z);
            Chunks.TryGetValue(at, out VbChunk chunk);
            ushort old = chunk == null ? (ushort)0 : chunk.cells[index], now = has ? value : (ushort)0;
            bool dug = chunk != null && chunk.Dug(index), dig = has && value == 0;
            if (chunk == null && Chunks.Count >= MostChunks)
                return Refuse("places");
            if (now != 0 && old == 0 && (Count >= MostBlocks || (chunk == null || chunk.filled == 0) && built >= MostBuilt))
                return Refuse("blocks");
            if (dig && !dug && DugCount >= MostDug)
                return Refuse("holes");
            chunk ??= Chunks[at] = new VbChunk(at);
            chunk.cells[index] = now;
            Counted(chunk, (now == 0 ? 0 : 1) - (old == 0 ? 0 : 1));
            Fluids += (IsFluid(now) ? 1 : 0) - (IsFluid(old) ? 1 : 0);
            DugCount += (dig ? 1 : 0) - (dug ? 1 : 0);
            if (dug != dig)
            {
                chunk.dug ??= new ulong[VbChunk.Cells / 64];
                chunk.dug[index >> 6] ^= 1ul << (index & 63);
                chunk.holes += value == 0 ? 1 : -1;
            }
            if (chunk.filled + chunk.holes == 0)
                Chunks.Remove(at);
            if (VbRealm.Look(at) is VbChunk shown)
                shown.cells[index] = value;
            After(cell, before, value);
            return true;
        }

        public static bool IsDug(Vector3Int cell) => cell.x >= VbRealm.Edge ? (GetWhole(cell) & DugBit) != 0 : Near(cell).Dug(VbChunk.Index(cell));

        /// <summary>Only for the host and for what the host said. Takes the map away in this cell or puts it back.</summary>
        public static bool SetDug(Vector3Int cell, bool now)
        {
            if (!InReach(cell) || VbRealm.Of(cell) != null)
                return false;
            Vector3Int at = ChunkOf(cell);
            bool there = Chunks.TryGetValue(at, out VbChunk chunk);
            int index = VbChunk.Index(cell);
            if ((there && chunk.Dug(index)) == now)
                return true;
            if (now && DugCount >= MostDug)
                return Refuse("holes");
            if (!there && Chunks.Count >= MostChunks)
                return Refuse("places");
            if (!there)
                Chunks[at] = recent[Recent(at)] = chunk = new VbChunk(at);
            chunk.dug ??= new ulong[VbChunk.Cells / 64];
            chunk.dug[index >> 6] ^= 1ul << (index & 63);
            chunk.holes += now ? 1 : -1;
            DugCount += now ? 1 : -1;
            if (chunk.filled + chunk.holes == 0)
                Chunks.Remove(at);
            DugChanged?.Invoke(cell, now);
            return true;
        }

        /// <summary>Puts in a chunk that was read and is not there yet, outside of the realms. Much faster than one cell after the other.</summary>
        internal static bool Put(VbChunk chunk)
        {
            if (Chunks.ContainsKey(chunk.at) || Count + chunk.filled > MostBlocks || DugCount + chunk.holes > MostDug || Chunks.Count >= MostChunks || chunk.filled > 0 && built >= MostBuilt)
                return Refuse("places");
            if (chunk.filled + chunk.holes == 0)
                return true;
            Chunks[chunk.at] = recent[Recent(chunk.at)] = chunk;
            int filled = chunk.filled;
            chunk.filled = 0;
            Counted(chunk, filled);
            DugCount += chunk.holes;
            for (int i = 0; filled > 0 && i < VbChunk.Cells; i++)
                if (chunk.cells[i] != 0)
                {
                    Fluids += IsFluid(chunk.cells[i]) ? 1 : 0;
                    if (IsOpaque(chunk.cells[i]))
                        chunk.roof[i >> 8] |= (ushort)(1 << (i & 15));
                }
            Filled?.Invoke(chunk);
            for (int i = 0; filled > 0 && i < VbChunk.Cells; i++)
                if (chunk.cells[i] is ushort value && value != 0)
                    After(chunk.CellOf(i), 0, value);
            return true;
        }

        /// <summary>A cell the way saves and packets have it: the block and if the map was dug away.</summary>
        public static ushort GetWhole(Vector3Int cell) => Chunks.TryGetValue(ChunkOf(cell), out VbChunk chunk) ? chunk.Whole(VbChunk.Index(cell)) : (ushort)0;

        public static bool SetWhole(Vector3Int cell, ushort whole) => cell.x >= VbRealm.Edge && VbRealm.Of(cell) is VbRealm realm ? Set(cell, whole == 0 ? realm.At(cell.x, cell.y, cell.z) : (ushort)(whole & ~DugBit))
            : SetDug(cell, (whole & DugBit) != 0) & Set(cell, (ushort)(whole & ~DugBit));

        private static bool IsOpaque(ushort value) => value != 0 && VbData.Blocks[Block(value)].Opaque;
        private static bool IsFluid(ushort value) => value != 0 && VbData.Blocks[Block(value)].shape == VbShape.Fluid;

        public static void Clear()
        {
            Chunks.Clear();
            Array.Clear(recent, 0, recent.Length);
            Boxes.Clear();
            Drops.Clear();
            VbTnt.Clear();
            flowing.Clear();
            flowingSet.Clear();
            told.Clear();
            toldSet.Clear();
            plans.Clear();
            planned.Clear();
            Count = Fluids = DugCount = built = 0;
            full = false;
            VbRealm.Sow(dice.Next());
            Cleared?.Invoke();
        }

        #region What players do
        public static void Do(VbAction action)
        {
            if (Hosting)
                Run(action, Me());
            else
                SendToHost?.Invoke(action);
        }

        /// <summary>Host only. Whoever calls this for someone else has checked who they are and how far away. What could not be used is given back.</summary>
        public static bool Run(VbAction action, int actor)
        {
            bool done = TryRun(action, actor);
            Hear();
            if (!done)
                GiveBack(action, actor);
            return done;
        }

        /// <summary>What was paid for something that did not happen.</summary>
        internal static void GiveBack(VbAction action, int actor)
        {
            if (!action.stack.Empty && (action.kind == VbAct.Place || action.kind == VbAct.Apply || action.kind == VbAct.Vehicle || action.kind == VbAct.BoxPut || action.kind == VbAct.Drop || action.kind == VbAct.Scoop || action.kind == VbAct.Throw || action.kind == VbAct.UseMob || action.kind == VbAct.Trade || action.kind == VbAct.SpawnMob))
                Give(actor, action.stack);
            if (!Second(action).Empty)
                Give(actor, Second(action));
        }

        /// <summary>A trade can cost two things. The id and count of the second one are in the cell.</summary>
        internal static VbStack Second(VbAction action) => action.kind == VbAct.Trade && action.cell.x > 0 && action.cell.x <= ushort.MaxValue && VbData.Item((ushort)action.cell.x) is VbItem item && action.cell.y > 0 && action.cell.y <= item.stack ? new VbStack(item.id, action.cell.y) : default;

        private static bool TryRun(VbAction action, int actor)
        {
            Vector3Int cell = action.cell;
            ushort now = Get(cell);
            VbBlock block = VbData.Blocks[Block(now)];
            switch (action.kind)
            {
                case VbAct.Break:
                    if (block == null || block.hardness < 0f && (!Creative || block.shape == VbShape.Fluid))
                        return false;
                    Break(cell, !Creative && VbData.Harvests(block, VbData.Item(action.value)), VbData.Item(action.value), action.magic);
                    return true;
                case VbAct.Place:
                    return Place(cell, action.value);
                case VbAct.Use:
                    if (block?.shape != VbShape.Door || block.id == VbData.IronDoor)
                        return false;
                    int meta = Meta(now) ^ 4;
                    Vector3Int other = cell + ((meta & 8) != 0 ? Vector3Int.down : Vector3Int.up);
                    Set(cell, Value(block.id, meta));
                    if (Block(Get(other)) == block.id)
                        Set(other, Value(block.id, meta ^ 8));
                    return true;
                case VbAct.BoxPut:
                    return Put(cell, action.id, action.stack, actor);
                case VbAct.BoxTake:
                    return Take(cell, action.id, actor);
                case VbAct.PickUp:
                    if (!Drops.TryGetValue(action.id, out VbDrop drop))
                        return false;
                    RemoveDrop(action.id, actor);
                    Give(actor, drop.stack);
                    return true;
                case VbAct.Drop:
                    return !action.stack.Empty && action.stack.Item != null && AddDrop(action.stack, action.point) != null;
                case VbAct.HitMob:
                    return MobHit(action, actor);
                case VbAct.SpawnMob:
                    return MobSpawn(action, actor);
                case VbAct.Throw:
                    return Throws(action, actor);
                case VbAct.UseMob:
                case VbAct.Trade:
                    return MobUse(action, actor);
                case VbAct.Ignite:
                    return Ignite(cell, 4f);
                case VbAct.Scoop:
                    if (action.stack.id != VbData.Bucket || !IsFluid(now) || Meta(now) != 0)
                        return false;
                    Set(cell, 0);
                    Stir(cell);
                    Give(actor, new VbStack(Block(now) == VbData.Water ? VbData.WaterBucket : VbData.MagmaBucket));
                    return true;
                case VbAct.Mine:
                    if (!Open(now) || IsDug(cell) || action.id < 1 || action.id > 255 || !MapHas(cell, (byte)action.id))
                        return false;
                    block = VbData.Blocks[action.id];
                    if (!SetDug(cell, true))
                        return false;
                    if (!Creative && VbData.Harvests(block, VbData.Item(action.value)))
                        foreach (VbStack stack in VbMagic.Loot(cell, Value(block.id), VbData.Item(action.value), action.magic))
                            AddDrop(stack, Middle(cell));
                    Loosen(cell, true);
                    return true;
                case VbAct.Apply:
                    VbTouch touch = new VbTouch { cell = cell, side = action.id, actor = actor, held = action.value, stack = action.stack };
                    return block?.use != null && block.use(touch) || VbData.Item(action.value)?.use is Func<VbTouch, bool> use && use(touch);
                case VbAct.Vehicle:
                    return VbVehicles.Act(action, actor);
                case VbAct.Write:
                    return VbSigns.Write(cell, action.text);
                case VbAct.Clear:
                    Clear();
                    return true;
            }
            return false;
        }

        private static bool Place(Vector3Int cell, ushort value)
        {
            VbBlock block = VbData.Blocks[Block(value)];
            if (block == null || !InReach(cell) || !Open(Get(cell)) || MapSolid(cell))
                return false;
            if (block.shape == VbShape.Fluid && Fluids >= MostFluid)
                return false;
            if (block.id == VbData.Water && VbRealm.Of(cell) is VbNether)
            {
                VbSounds.Play("fizz", Middle(cell));
                return true;
            }
            if (block.stays != null && !block.stays(cell, value))
                return false;
            if (block.pair != null)
            {
                (Vector3Int other, ushort half) = block.pair(cell, value);
                if (!Open(Get(other)) || MapSolid(other) || !Set(cell, value))
                    return false;
                if (!Set(other, half))
                {
                    Set(cell, 0);
                    return false;
                }
                block.placed?.Invoke(cell, value);
                return true;
            }
            if (!Set(cell, value))
                return false;
            block.placed?.Invoke(cell, value);
            Stir(cell);
            Settle(cell);
            return true;
        }

        public static void Break(Vector3Int cell, bool drop, VbItem with = null, ulong magic = 0)
        {
            ushort before = Get(cell);
            VbBlock block = VbData.Blocks[Block(before)];
            if (block == null)
                return;
            Vector3 middle = Middle(cell);
            if (Boxes.TryGetValue(cell, out VbBox box))
                foreach (VbStack stack in box.slots)
                    if (!stack.Empty)
                        AddDrop(stack, middle);
            if (block.pair != null)
            {
                (Vector3Int other, ushort half) = block.pair(cell, before);
                if (Get(other) == half)
                    Set(other, 0);
            }
            Set(cell, 0);
            if (drop)
                foreach (VbStack stack in VbMagic.Loot(cell, before, with, magic))
                    AddDrop(stack, middle);
            block.gone?.Invoke(cell, before);
            Loosen(cell, drop);
        }

        /// <summary>What stood on this cell or hung on it falls.</summary>
        internal static void Loosen(Vector3Int cell, bool drop)
        {
            Stir(cell);
            Settle(cell + Vector3Int.up);
            foreach (Vector3Int side in Sides)
                if (BlockAt(cell + side) is VbBlock near && (near.shape == VbShape.Torch || near.shape == VbShape.Ladder) && !Held(cell + side))
                    Break(cell + side, drop);
        }

        private static bool Held(Vector3Int cell)
        {
            foreach (Vector3Int side in Sides)
                if (side.y != 1 && Solid(cell + side))
                    return true;
            return false;
        }

        /// <summary>Lets loose blocks from here upwards fall straight to the next ground.</summary>
        internal static void Settle(Vector3Int cell)
        {
            for (int i = 0; i < 64 && BlockAt(cell)?.falls == true; i++, cell += Vector3Int.up)
            {
                Vector3Int to = cell;
                for (int fall = 0; fall < 64 && Open(Get(to + Vector3Int.down)) && !MapSolid(to + Vector3Int.down); fall++)
                    to += Vector3Int.down;
                if (to == cell)
                    return;
                ushort value = Get(cell);
                Set(cell, 0);
                Set(to, value);
                Stir(cell);
                VbData.Blocks[Block(value)].lands?.Invoke(to, cell.y - to.y);
            }
        }
        #endregion

        #region Boxes
        public static VbBox BoxAt(Vector3Int cell)
        {
            if (Boxes.TryGetValue(cell, out VbBox box))
                return box;
            int slots = VbVehicles.IsBox(cell) ? CrateSlots : BlockAt(cell)?.slots ?? 0;
            return slots == 0 && !VbSigns.Is(Block(Get(cell))) || Boxes.Count >= MostBoxes ? null : Boxes[cell] = new VbBox { slots = new VbStack[slots] };
        }

        public static void TellBox(Vector3Int cell) => BoxChanged?.Invoke(cell);
        public static void TellBlast(Vector3 center, float reach, float damage) => Exploded?.Invoke(center, reach, damage);

        private static bool Put(Vector3Int cell, int slot, VbStack stack, int actor)
        {
            VbBox box = BoxAt(cell);
            VbItem item = stack.Item;
            if (box == null || stack.Empty || item == null || slot < 0 || slot >= box.slots.Length || stack.count > item.stack)
                return false;
            if (BlockAt(cell)?.holds is Func<int, VbItem, bool> holds && !holds(slot, item))
                return false;
            VbStack there = box.slots[slot];
            if (!there.Empty && !there.Stacks(stack))
                return false;
            int moved = Math.Min(stack.count, item.stack - (there.Empty ? 0 : there.count));
            if (moved <= 0)
                return false;
            box.slots[slot] = stack.With((there.Empty ? 0 : there.count) + moved);
            if (moved < stack.count)
                Give(actor, stack.With(stack.count - moved));
            TellBox(cell);
            return true;
        }

        private static bool Take(Vector3Int cell, int slot, int actor)
        {
            if (!Boxes.TryGetValue(cell, out VbBox box) || slot < 0 || slot >= box.slots.Length || box.slots[slot].Empty)
                return false;
            VbStack stack = box.slots[slot];
            box.slots[slot] = default;
            TellBox(cell);
            Give(actor, stack);
            return true;
        }

        private static void Cook(Vector3Int cell, VbBox box, float seconds)
        {
            VbItem item = box.slots[0].Empty ? null : box.slots[0].Item;
            bool room = item != null && item.cooked != 0 && (box.slots[2].Empty || box.slots[2].id == item.cooked && box.slots[2].count < VbData.Item(item.cooked).stack);
            bool burning = box.burn > 0f;
            box.burn = Math.Max(0f, box.burn - seconds);
            if (!room)
                box.cook = 0f;
            else
            {
                if (box.burn <= 0f && !box.slots[1].Empty && box.slots[1].Item.fuel > 0f)
                {
                    box.burn = box.slots[1].Item.fuel;
                    box.slots[1] = box.slots[1].id == VbData.MagmaBucket ? new VbStack(VbData.Bucket) : new VbStack(box.slots[1].id, box.slots[1].count - 1);
                    TellBox(cell);
                }
                if (box.burn > 0f && (box.cook += seconds) >= CookTime)
                {
                    box.cook = 0f;
                    box.slots[0] = new VbStack(box.slots[0].id, box.slots[0].count - 1);
                    box.slots[2] = new VbStack(item.cooked, (box.slots[2].Empty ? 0 : box.slots[2].count) + 1);
                    TellBox(cell);
                }
            }
            if (burning != box.burn > 0f && Block(Get(cell)) == VbData.Kiln)
                Set(cell, Value(VbData.Kiln, Meta(Get(cell)) & 3 | (box.burn > 0f ? 4 : 0)));
        }
        #endregion

        #region Drops
        public static VbDrop AddDrop(VbStack stack, Vector3 position)
        {
            if (heap != null)
            {
                Heap(stack);
                return null;
            }
            if (Drops.Count >= MostDrops || stack.Empty)
                return null;
            VbDrop drop = new VbDrop { id = ++lastDrop, stack = stack, position = new Vector3(position.x, Floor(CellAt(position)).y * Cell + 0.12f, position.z) };
            PutDrop(drop);
            return drop;
        }

        private static Vector3Int Floor(Vector3Int cell)
        {
            for (int i = 0; i < 64 && !Solid(cell + Vector3Int.down); i++)
                cell += Vector3Int.down;
            return cell;
        }

        public static void PutDrop(VbDrop drop)
        {
            lastDrop = Math.Max(lastDrop, drop.id);
            Drops[drop.id] = drop;
            DropAdded?.Invoke(drop);
        }

        /// <summary>The drops for a save. Burning TNT is one of them there.</summary>
        internal static List<VbDrop> Kept()
        {
            List<VbDrop> kept = new List<VbDrop>(Drops.Values);
            foreach (VbLit one in VbTnt.All)
                if (kept.Count < MostDrops)
                    kept.Add(new VbDrop { id = lastDrop + 1 + kept.Count, stack = new VbStack(VbData.BlastKeg), position = one.Position + Vector3.up * 0.12f });
            return kept;
        }

        public static void RemoveDrop(int id, int actor)
        {
            if (Drops.Remove(id))
                DropGone?.Invoke(id, actor);
        }
        #endregion

        #region Time
        /// <summary>Host only, about 10 times a second.</summary>
        public static void Tick(float seconds)
        {
            gone.Clear();
            foreach (VbDrop drop in Drops.Values)
                if ((drop.age += seconds) > DropLife)
                    gone.Add(drop.id);
            foreach (int id in gone)
                RemoveDrop(id, 0);

            VbTnt.Tick();

            due.Clear();
            foreach (KeyValuePair<Vector3Int, VbBox> box in Boxes)
                if (box.Value.slots.Length == 3 && Block(Get(box.Key)) == VbData.Kiln && (box.Value.burn > 0f || !box.Value.slots[0].Empty))
                    due.Add(box.Key);
            foreach (Vector3Int cell in due)
                Cook(cell, Boxes[cell], seconds);

            Live();
            if ((nextFlow -= seconds) > 0f)
                return;
            nextFlow = 0.3f;
            for (int i = Math.Min(flowing.Count, 96); i > 0; i--)
            {
                Vector3Int cell = flowing.Dequeue();
                flowingSet.Remove(cell);
                Flow(cell);
            }
        }

        /// <summary>Lets the near of this block and of the six around it run soon.</summary>
        public static void Tell(Vector3Int cell)
        {
            Tell1(cell);
            foreach (Vector3Int side in Sides)
                Tell1(cell + side);
        }

        internal static void Tell1(Vector3Int cell)
        {
            if (BlockAt(cell) is VbBlock block && (block.near != null || block.stays != null) && toldSet.Add(cell))
                told.Enqueue(cell);
        }

        private static void Hear()
        {
            if (telling)
                return;
            telling = true;
            try
            {
                for (int i = 0; told.Count > 0 && i < MostTold; i++)
                {
                    Vector3Int cell = told.Dequeue();
                    toldSet.Remove(cell);
                    VbBlock block = BlockAt(cell);
                    if (block?.stays != null && !block.stays(cell, Get(cell)))
                        Break(cell, true);
                    else
                        block?.near?.Invoke(cell);
                }
            }
            finally
            {
                telling = false;
            }
        }

        /// <summary>Runs the later of the block that is in this cell then, after this many tenths of a second. The same number for the same cell waits only once. Of what is due together, a turn from 0 to 3 says what goes first.</summary>
        public static void Later(Vector3Int cell, int tenths, int what = 0, int turn = 3)
        {
            if (!planned.Add((cell, what)))
                return;
            long at = (Now + Math.Max(1, tenths)) * 4 + turn;
            if (!plans.TryGetValue(at, out List<(Vector3Int, int)> list))
                plans[at] = list = new List<(Vector3Int, int)>();
            list.Add((cell, what));
        }

        public static bool Waits(Vector3Int cell, int what = 0) => planned.Contains((cell, what));

        /// <summary>This PC does not run the world now. When it does again, every block looks around once.</summary>
        public static void Sleep()
        {
            if (!awake)
                return;
            awake = false;
            told.Clear();
            toldSet.Clear();
            plans.Clear();
            planned.Clear();
        }

        private static void Live()
        {
            Now++;
            living.Clear();
            foreach (VbChunk chunk in Chunks.Values)
                if (chunk.filled > 0)
                    living.Add(chunk);
            if (!awake)
            {
                awake = true;
                foreach (VbChunk chunk in living)
                    for (int i = 0; i < VbChunk.Cells; i++)
                        if (chunk.cells[i] != 0)
                            Tell1(chunk.CellOf(i));
            }
            Ticked?.Invoke();
            Hear();
            // What does not fit into this moment runs in the next one, so too big a machine gets slow instead of the game
            System.Diagnostics.Stopwatch work = System.Diagnostics.Stopwatch.StartNew();
            while (plans.Count > 0)
            {
                KeyValuePair<long, List<(Vector3Int cell, int what)>> plan = default;
                foreach (KeyValuePair<long, List<(Vector3Int, int)>> first in plans)
                {
                    plan = first;
                    break;
                }
                if (plan.Key >> 2 > Now || work.ElapsedMilliseconds >= MostWork)
                    break;
                int done = 0;
                while (done < plan.Value.Count && work.ElapsedMilliseconds < MostWork)
                {
                    (Vector3Int cell, int what) = plan.Value[done++];
                    if (!planned.Remove((cell, what)))
                        continue;
                    BlockAt(cell)?.later?.Invoke(cell, what);
                    Hear();
                }
                if (done < plan.Value.Count)
                    plan.Value.RemoveRange(0, done);
                else
                    plans.Remove(plan.Key);
            }
            Hear();
            foreach (VbChunk chunk in living)
                for (int i = 0; i < RandomCells; i++)
                {
                    int index = dice.Next(VbChunk.Cells);
                    if (chunk.cells[index] != 0)
                        VbData.Blocks[Block(chunk.cells[index])].random?.Invoke(chunk.CellOf(index));
                }
            Hear();
        }

        public static bool Ignite(Vector3Int cell, float fuse) => Block(Get(cell)) == VbData.BlastKeg && VbTnt.Light(cell, Mathf.RoundToInt(fuse * 20f));

        /// <summary>A blast here breaks nothing.</summary>
        internal static bool Wet(Vector3 point) => IsFluid(Get(CellAt(point))) || VbGear.MapWater(point) > point.y;

        /// <summary>Breaks what is near, weaker the harder it is, and sets off other kegs. VbGround does the same to the map.</summary>
        public static void Explode(Vector3 center, float reach, float damage)
        {
            VbTnt.Push(center, reach);
            if (Wet(center))
            {
                Exploded?.Invoke(center, reach, damage);
                return;
            }
            List<Vector3Int> broken = new List<Vector3Int>();
            heap = new List<VbStack>();
            try
            {
                foreach ((Vector3Int cell, float power) in Ball(center, reach))
                    if (Block(Get(cell)) == VbData.BlastKeg)
                    {
                        broken.Add(cell);
                        VbTnt.Chain(cell);
                    }
                    else if (Weak(Block(Get(cell)), power))
                    {
                        broken.Add(cell);
                        Break(cell, Keeps(reach));
                    }
            }
            finally
            {
                Spill(broken);
            }
            Exploded?.Invoke(center, reach, damage);
        }

        /// <summary>Host only. The map is open in these cells now, so what stood on it falls. What a blast took drops too, the block is 0 for the others.</summary>
        internal static void Crumble(List<(Vector3Int cell, byte block, float reach)> blown)
        {
            List<Vector3Int> cells = blown.ConvertAll(one => one.cell);
            HashSet<Vector3Int> hole = new HashSet<Vector3Int>(cells);
            heap = new List<VbStack>();
            try
            {
                foreach ((Vector3Int cell, byte block, float reach) in blown)
                {
                    if (block != 0 && !Creative && Keeps(reach))
                        foreach (VbStack stack in VbMagic.Loot(cell, block, null, 0))
                            Heap(stack);
                    Tell(cell);
                    Settle(cell);
                    Loosen(cell, true);
                }
                Hear();
            }
            finally
            {
                Spill(cells);
            }
            foreach (VbDrop drop in new List<VbDrop>(Drops.Values))
            {
                Vector3Int at = CellAt(drop.position);
                if ((hole.Contains(at) || hole.Contains(at + Vector3Int.down)) && Floor(at) != at)
                {
                    RemoveDrop(drop.id, 0);
                    AddDrop(drop.stack, drop.position).age = drop.age;
                }
            }
        }

        internal static IEnumerable<(Vector3Int cell, float power)> Ball(Vector3 center, float reach)
        {
            Vector3Int middle = CellAt(center);
            int size = Mathf.CeilToInt(reach);
            for (int x = -size; x <= size; x++)
                for (int y = -size; y <= size; y++)
                    for (int z = -size; z <= size; z++)
                        if (reach - Mathf.Sqrt(x * x + y * y + z * z) is float power && power > 0f)
                            yield return (middle + new Vector3Int(x, y, z), power);
        }

        internal static bool Weak(byte block, float power) => VbData.Blocks[block] is VbBlock one && one.hardness >= 0f && power * 2.5f >= one.hardness;

        // Like in Minecraft, TNT leaves everything and smaller blasts only a part
        private static bool Keeps(float reach) => reach >= 4f || dice.NextDouble() * reach < 1.0;

        // While there is one, everything that drops is gathered here to full stacks
        private static List<VbStack> heap;

        private static void Heap(VbStack stack)
        {
            if (stack.Empty)
                return;
            for (int i = 0; i < heap.Count && !stack.Empty; i++)
                if (heap[i].Stacks(stack) && Math.Min(stack.count, stack.Item.stack - heap[i].count) is int moved && moved > 0)
                {
                    heap[i] = heap[i].With(heap[i].count + moved);
                    stack = stack.With(stack.count - moved);
                }
            if (!stack.Empty)
                heap.Add(stack);
        }

        private static void Spill(List<Vector3Int> cells)
        {
            List<VbStack> all = heap;
            heap = null;
            foreach (VbStack stack in all)
                AddDrop(stack, Middle(cells[dice.Next(cells.Count)]));
        }

        /// <summary>Tells the fluids around here to look if they have to move.</summary>
        private static void Stir(Vector3Int cell)
        {
            Queue(cell);
            foreach (Vector3Int side in Sides)
                Queue(cell + side);
        }

        private static void Queue(Vector3Int cell)
        {
            if (IsFluid(Get(cell)) && flowingSet.Add(cell))
                flowing.Enqueue(cell);
        }

        /// <summary>Meta is how far it is from a spring: 0 is one, 1 to 6 get thinner, and 7 is falling.</summary>
        private static void Flow(Vector3Int cell)
        {
            ushort value = Get(cell);
            if (!IsFluid(value))
                return;
            byte block = Block(value);
            int far = Meta(value), most = block == VbData.Water ? 6 : 3;
            byte rival = block == VbData.Water ? VbData.Magma : VbData.Water;
            foreach (Vector3Int side in Sides)
                if (Block(Get(cell + side)) == rival)
                {
                    Vector3Int hot = block == VbData.Magma ? cell : cell + side;
                    Set(hot, Value(Meta(Get(hot)) == 0 ? VbData.Obsidian : VbData.Rubble));
                    Stir(hot);
                    return;
                }
            if (far != 0)
            {
                bool fed = Block(Get(cell + Vector3Int.up)) == block;
                int best = fed ? 7 : 99;
                if (!fed)
                    foreach (Vector3Int side in Sides)
                        if (side.y == 0 && Get(cell + side) is ushort near && Block(near) == block && !Falls(cell + side, block))
                            best = Math.Min(best, (Meta(near) == 7 ? 0 : Meta(near)) + 1);
                if (!fed && best > most)
                {
                    Set(cell, 0);
                    Stir(cell);
                    return;
                }
                if (best != far)
                {
                    Set(cell, Value(block, best));
                    Stir(cell);
                    far = best;
                }
            }
            if (Falls(cell, block))
            {
                Spread(cell + Vector3Int.down, block, 7);
                if (far != 0)
                    return;
            }
            int next = (far == 7 ? 0 : far) + 1;
            if (next <= most && !Falls(cell, block))
                foreach (Vector3Int side in Sides)
                    if (side.y == 0)
                        Spread(cell + side, block, next);
        }

        private static bool Falls(Vector3Int cell, byte block)
        {
            Vector3Int below = cell + Vector3Int.down;
            ushort value = Get(below);
            return !MapSolid(below) && (value == 0 || Block(value) == VbData.Fire || Block(value) == block && Meta(value) != 0);
        }

        private static void Spread(Vector3Int cell, byte block, int far)
        {
            ushort now = Get(cell);
            bool thinner = Block(now) == block && Meta(now) != 0 && Meta(now) != 7 && (far == 7 || Meta(now) > far);
            if (now != 0 && Block(now) != VbData.Fire && !thinner || Fluids >= MostFluid || MapSolid(cell) || !Set(cell, Value(block, far)))
                return;
            Stir(cell);
        }
        #endregion

        #region Encoding, for saves and for late joiners
        public static void WriteStack(BinaryWriter to, VbStack stack)
        {
            to.Write(stack.Empty ? (ushort)0 : stack.id);
            if (stack.Empty)
                return;
            // Older saves never have this bit of the count, and nothing after it
            to.Write((byte)(stack.count | (stack.magic != 0 ? 128 : 0)));
            to.Write(stack.wear);
            if (stack.magic != 0)
                to.Write(stack.magic);
        }

        /// <summary>Throws InvalidDataException for items that do not exist or are too many.</summary>
        public static VbStack ReadStack(BinaryReader from)
        {
            ushort id = from.ReadUInt16();
            if (id == 0)
                return default;
            byte count = from.ReadByte();
            VbStack stack = new VbStack(id, count & 127, from.ReadUInt16());
            if (count > 127)
                stack.magic = from.ReadUInt64();
            VbItem item = stack.Item;
            if (item == null || !VbMagic.Real(stack) || stack.count == 0 || stack.count > item.stack || stack.wear > item.durability)
                throw new InvalidDataException("item");
            return stack;
        }

        public static void WriteChunk(BinaryWriter to, VbChunk chunk)
        {
            to.Write((short)chunk.at.x);
            to.Write((short)chunk.at.y);
            to.Write((short)chunk.at.z);
            for (int i = 0; i < VbChunk.Cells;)
            {
                int run = 1;
                ushort whole = chunk.Whole(i);
                while (i + run < VbChunk.Cells && chunk.Whole(i + run) == whole)
                    run++;
                to.Write((ushort)run);
                to.Write(whole);
                i += run;
            }
        }

        /// <summary>Reads it without changing the world. Throws InvalidDataException or EndOfStreamException when it is broken.</summary>
        public static VbChunk ReadChunk(BinaryReader from)
        {
            Vector3Int at = new Vector3Int(from.ReadInt16(), from.ReadInt16(), from.ReadInt16());
            if (!InReach(at * VbChunk.Size) || !InReach(at * VbChunk.Size + Vector3Int.one * (VbChunk.Size - 1)))
                throw new InvalidDataException("chunk");
            VbChunk chunk = new VbChunk(at);
            for (int i = 0; i < VbChunk.Cells;)
            {
                int run = from.ReadUInt16();
                ushort whole = from.ReadUInt16(), value = (ushort)(whole & ~DugBit);
                if (run == 0 || i + run > VbChunk.Cells || value != 0 && VbData.Blocks[Block(value)] == null)
                    throw new InvalidDataException("run");
                for (int end = i + run; i < end; i++)
                {
                    chunk.cells[i] = value;
                    if (whole != value)
                        (chunk.dug ??= new ulong[VbChunk.Cells / 64])[i >> 6] |= 1ul << (i & 63);
                }
                if (value != 0)
                    chunk.filled += run;
                if (whole != value)
                    chunk.holes += run;
            }
            return chunk;
        }

        /// <summary>Replaces everything in that chunk.</summary>
        public static void Apply(VbChunk chunk)
        {
            for (int i = 0; i < VbChunk.Cells; i++)
                SetWhole(chunk.CellOf(i), chunk.Whole(i));
        }
        #endregion
    }
}
