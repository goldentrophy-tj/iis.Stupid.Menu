/*
 * ii's Stupid Menu  Modules/Classes/VoxelBlocks/VbWorld.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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
using System.IO;
using UnityEngine;

namespace iiMenu.Modules.Classes
{
    public sealed class VbChunk
    {
        public const int Size = 16, Cells = Size * Size * Size;
        public readonly ushort[] cells = new ushort[Cells];
        public readonly Vector3Int at;
        public int filled;
        public VbChunk(Vector3Int at) => this.at = at;
        public static int Index(Vector3Int cell) => (cell.x & 15) | (cell.y & 15) << 4 | (cell.z & 15) << 8;
        public Vector3Int CellOf(int index) => at * Size + new Vector3Int(index & 15, index >> 4 & 15, index >> 8 & 15);
    }

    /// <summary>What is inside a crate or a kiln. A kiln has three slots: in, fuel, out.</summary>
    public sealed class VbBox
    {
        public VbStack[] slots;
        public float burn, cook;
    }

    public sealed class VbDrop
    {
        public int id;
        public VbStack stack;
        public Vector3 position;
        public float age;
    }

    public enum VbAct : byte { Break = 1, Place, Use, BoxPut, BoxTake, PickUp, Drop, HitMob, SpawnMob, Ignite, Scoop, Deposit, Clear }

    /// <summary>Something a player wants to do to the world. The host runs it.</summary>
    public struct VbAction
    {
        public VbAct kind;
        public Vector3Int cell;
        /// <summary>Break: the held item. Place: the cell value. Box: the slot is in id.</summary>
        public ushort value;
        public VbStack stack;
        public int id;
        public float amount;
        public Vector3 point, push;
    }

    /// <summary>The blocks, drops and boxes of the world that is open. Everyone has all of it, but only the host changes it.</summary>
    public static class VbWorld
    {
        public const float Cell = 0.5f, CookTime = 8f, DropLife = 300f;
        public const int MostBlocks = 60000, MostChunks = 600, MostDrops = 200, MostBoxes = 300, MostReach = 4000, MostFluid = 2500, CrateSlots = 24;

        public static readonly Dictionary<Vector3Int, VbChunk> Chunks = new Dictionary<Vector3Int, VbChunk>();
        public static readonly Dictionary<Vector3Int, VbBox> Boxes = new Dictionary<Vector3Int, VbBox>();
        public static readonly Dictionary<int, VbDrop> Drops = new Dictionary<int, VbDrop>();
        private static readonly Dictionary<Vector3Int, float> fuses = new Dictionary<Vector3Int, float>();
        private static readonly Queue<Vector3Int> flowing = new Queue<Vector3Int>();
        private static readonly HashSet<Vector3Int> flowingSet = new HashSet<Vector3Int>();
        private static readonly List<Vector3Int> due = new List<Vector3Int>();
        private static readonly List<int> gone = new List<int>();
        public static readonly Vector3Int[] Sides = { new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };

        public static int Count { get; private set; }
        public static int Fluids { get; private set; }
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
        public static event Action<Vector3Int> BoxChanged;
        public static event Action<VbDrop> DropAdded;
        /// <summary>Id and who took it, 0 for nobody.</summary>
        public static event Action<int, int> DropGone;
        /// <summary>Center, reach in cells, damage in the middle.</summary>
        public static event Action<Vector3, float, float> Exploded;
        public static event Action<Vector3Int, float> Lit;

        /// <summary>A client wants the host to do this. Set by the networking.</summary>
        public static Action<VbAction> SendToHost;
        /// <summary>Hands items to a player by actor number. Set by the player part for yourself and the networking for others.</summary>
        public static Action<int, VbStack> Give = (_, __) => { };
        public static Func<int> Me = () => 0;
        public static Func<VbAction, int, bool> MobHit = (_, __) => false, MobSpawn = (_, __) => false, MakeDeposit = (_, __) => false;

        public static byte Block(ushort value) => (byte)value;
        public static byte Meta(ushort value) => (byte)(value >> 8);
        public static ushort Value(byte block, int meta = 0) => (ushort)(block | meta << 8);
        public static VbBlock BlockAt(Vector3Int cell) => VbData.Blocks[Block(Get(cell))];
        public static Vector3Int CellAt(Vector3 point) => Vector3Int.FloorToInt(point / Cell);
        public static Vector3 Middle(Vector3Int cell) => ((Vector3)cell + new Vector3(0.5f, 0.5f, 0.5f)) * Cell;
        public static Vector3Int ChunkOf(Vector3Int cell) => new Vector3Int(cell.x >> 4, cell.y >> 4, cell.z >> 4);
        public static bool InReach(Vector3Int cell) => cell.x > -MostReach && cell.x < MostReach && cell.y > -MostReach && cell.y < MostReach && cell.z > -MostReach && cell.z < MostReach;
        public static bool Solid(Vector3Int cell) => BlockAt(cell)?.Solid == true || MapSolid(cell);
        public static bool Open(ushort value) => value == 0 || VbData.Blocks[Block(value)]?.shape == VbShape.Fluid;

        public static ushort Get(Vector3Int cell) => Chunks.TryGetValue(ChunkOf(cell), out VbChunk chunk) ? chunk.cells[VbChunk.Index(cell)] : (ushort)0;

        /// <summary>Only for the host and for what the host said. False when it is outside or there are too many blocks.</summary>
        public static bool Set(Vector3Int cell, ushort value)
        {
            if (!InReach(cell) || value != 0 && VbData.Blocks[Block(value)] == null)
                return false;
            Vector3Int at = ChunkOf(cell);
            if (!Chunks.TryGetValue(at, out VbChunk chunk))
            {
                if (value == 0)
                    return true;
                if (Chunks.Count >= MostChunks)
                    return false;
                Chunks[at] = chunk = new VbChunk(at);
            }
            int index = VbChunk.Index(cell);
            ushort before = chunk.cells[index];
            if (before == value)
                return true;
            if (before == 0 && Count >= MostBlocks)
                return false;
            chunk.cells[index] = value;
            int more = (value == 0 ? 0 : 1) - (before == 0 ? 0 : 1);
            Count += more;
            chunk.filled += more;
            Fluids += (IsFluid(value) ? 1 : 0) - (IsFluid(before) ? 1 : 0);
            if (chunk.filled == 0)
                Chunks.Remove(at);
            if (Block(before) != Block(value))
            {
                if (Boxes.Remove(cell))
                    BoxChanged?.Invoke(cell);
                fuses.Remove(cell);
            }
            Changed?.Invoke(cell, before, value);
            return true;
        }

        private static bool IsFluid(ushort value) => value != 0 && VbData.Blocks[Block(value)].shape == VbShape.Fluid;

        public static void Clear()
        {
            Chunks.Clear();
            Boxes.Clear();
            Drops.Clear();
            fuses.Clear();
            flowing.Clear();
            flowingSet.Clear();
            Count = Fluids = 0;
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
            if (!done && !action.stack.Empty && (action.kind == VbAct.Place || action.kind == VbAct.BoxPut || action.kind == VbAct.Drop || action.kind == VbAct.Scoop))
                Give(actor, action.stack);
            return done;
        }

        private static bool TryRun(VbAction action, int actor)
        {
            Vector3Int cell = action.cell;
            ushort now = Get(cell);
            VbBlock block = VbData.Blocks[Block(now)];
            switch (action.kind)
            {
                case VbAct.Break:
                    if (block == null || block.hardness < 0f)
                        return false;
                    Break(cell, !Creative && VbData.Harvests(block, VbData.Item(action.value)));
                    return true;
                case VbAct.Place:
                    return Place(cell, action.value);
                case VbAct.Use:
                    if (block?.shape != VbShape.Door)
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
                case VbAct.Ignite:
                    return Ignite(cell, 4f);
                case VbAct.Scoop:
                    if (action.stack.id != VbData.Bucket || !IsFluid(now) || Meta(now) != 0)
                        return false;
                    Set(cell, 0);
                    Stir(cell);
                    Give(actor, new VbStack(Block(now) == VbData.Water ? VbData.WaterBucket : VbData.MagmaBucket));
                    return true;
                case VbAct.Deposit:
                    return MakeDeposit(action, actor);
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
            if (block.shape == VbShape.Door)
            {
                Vector3Int top = cell + Vector3Int.up;
                int turn = Meta(value) & 3;
                if (!Open(Get(top)) || MapSolid(top) || !Set(cell, Value(block.id, turn)))
                    return false;
                if (!Set(top, Value(block.id, turn | 8)))
                {
                    Set(cell, 0);
                    return false;
                }
                return true;
            }
            if (!Set(cell, value))
                return false;
            Stir(cell);
            Settle(cell);
            return true;
        }

        public static void Break(Vector3Int cell, bool drop)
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
            if (block.shape == VbShape.Door)
            {
                Vector3Int other = cell + ((Meta(before) & 8) != 0 ? Vector3Int.down : Vector3Int.up);
                if (Block(Get(other)) == block.id)
                    Set(other, 0);
            }
            Set(cell, 0);
            if (drop && block.drop != 0)
                AddDrop(new VbStack(block.drop), middle);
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
        private static void Settle(Vector3Int cell)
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
            }
        }
        #endregion

        #region Boxes
        public static VbBox BoxAt(Vector3Int cell)
        {
            if (Boxes.TryGetValue(cell, out VbBox box))
                return box;
            byte block = Block(Get(cell));
            if (block != VbData.Crate && block != VbData.Kiln || Boxes.Count >= MostBoxes)
                return null;
            return Boxes[cell] = new VbBox { slots = new VbStack[block == VbData.Crate ? CrateSlots : 3] };
        }

        public static void TellBox(Vector3Int cell) => BoxChanged?.Invoke(cell);
        public static void TellBlast(Vector3 center, float reach, float damage) => Exploded?.Invoke(center, reach, damage);

        private static bool Put(Vector3Int cell, int slot, VbStack stack, int actor)
        {
            VbBox box = BoxAt(cell);
            VbItem item = stack.Item;
            if (box == null || stack.Empty || item == null || slot < 0 || slot >= box.slots.Length || stack.count > item.stack)
                return false;
            if (box.slots.Length == 3 && (slot == 0 && item.cooked == 0 || slot == 1 && item.fuel <= 0f || slot == 2))
                return false;
            VbStack there = box.slots[slot];
            if (!there.Empty && there.id != stack.id)
                return false;
            int moved = Math.Min(stack.count, item.stack - (there.Empty ? 0 : there.count));
            if (moved <= 0)
                return false;
            box.slots[slot] = new VbStack(stack.id, (there.Empty ? 0 : there.count) + moved, stack.wear);
            if (moved < stack.count)
                Give(actor, new VbStack(stack.id, stack.count - moved, stack.wear));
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
            if (Drops.Count >= MostDrops || stack.Empty)
                return null;
            Vector3Int cell = CellAt(position);
            for (int i = 0; i < 64 && !Solid(cell + Vector3Int.down); i++)
                cell += Vector3Int.down;
            VbDrop drop = new VbDrop { id = ++lastDrop, stack = stack, position = new Vector3(position.x, cell.y * Cell + 0.12f, position.z) };
            PutDrop(drop);
            return drop;
        }

        public static void PutDrop(VbDrop drop)
        {
            lastDrop = Math.Max(lastDrop, drop.id);
            Drops[drop.id] = drop;
            DropAdded?.Invoke(drop);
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

            due.Clear();
            due.AddRange(fuses.Keys);
            foreach (Vector3Int cell in due)
                if (fuses.TryGetValue(cell, out float left) && (fuses[cell] = left - seconds) <= 0f)
                {
                    fuses.Remove(cell);
                    Set(cell, 0);
                    Explode(Middle(cell), 4f, 22f);
                }

            due.Clear();
            foreach (KeyValuePair<Vector3Int, VbBox> box in Boxes)
                if (box.Value.slots.Length == 3 && (box.Value.burn > 0f || !box.Value.slots[0].Empty))
                    due.Add(box.Key);
            foreach (Vector3Int cell in due)
                Cook(cell, Boxes[cell], seconds);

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

        public static bool Ignite(Vector3Int cell, float fuse)
        {
            if (Block(Get(cell)) != VbData.BlastKeg || fuses.ContainsKey(cell))
                return false;
            fuses[cell] = fuse;
            Lit?.Invoke(cell, fuse);
            return true;
        }

        /// <summary>Breaks what is near, weaker the harder it is, and sets off other kegs.</summary>
        public static void Explode(Vector3 center, float reach, float damage)
        {
            Vector3Int middle = CellAt(center);
            int size = Mathf.CeilToInt(reach);
            for (int x = -size; x <= size; x++)
                for (int y = -size; y <= size; y++)
                    for (int z = -size; z <= size; z++)
                    {
                        Vector3Int cell = middle + new Vector3Int(x, y, z);
                        float power = reach - Mathf.Sqrt(x * x + y * y + z * z);
                        VbBlock block = BlockAt(cell);
                        if (power <= 0f || block == null || block.hardness < 0f)
                            continue;
                        if (block.id == VbData.BlastKeg)
                            Ignite(cell, 0.4f);
                        else if (power * 2.5f >= block.hardness)
                            Break(cell, (x * 7 + y * 13 + z * 29 & 3) == 0);
                    }
            Exploded?.Invoke(center, reach, damage);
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
                    Set(hot, Value(Meta(Get(hot)) == 0 ? VbData.Basalt : VbData.Rubble));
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
            return !MapSolid(below) && (value == 0 || Block(value) == block && Meta(value) != 0);
        }

        private static void Spread(Vector3Int cell, byte block, int far)
        {
            ushort now = Get(cell);
            bool thinner = Block(now) == block && Meta(now) != 0 && Meta(now) != 7 && (far == 7 || Meta(now) > far);
            if (now != 0 && !thinner || Fluids >= MostFluid || MapSolid(cell) || !Set(cell, Value(block, far)))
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
            to.Write(stack.count);
            to.Write(stack.wear);
        }

        /// <summary>Throws InvalidDataException for items that do not exist or are too many.</summary>
        public static VbStack ReadStack(BinaryReader from)
        {
            ushort id = from.ReadUInt16();
            if (id == 0)
                return default;
            VbStack stack = new VbStack(id, from.ReadByte(), from.ReadUInt16());
            VbItem item = stack.Item;
            if (item == null || stack.count == 0 || stack.count > item.stack || stack.wear > item.durability)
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
                while (i + run < VbChunk.Cells && chunk.cells[i + run] == chunk.cells[i])
                    run++;
                to.Write((ushort)run);
                to.Write(chunk.cells[i]);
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
                ushort value = from.ReadUInt16();
                if (run == 0 || i + run > VbChunk.Cells || value != 0 && VbData.Blocks[Block(value)] == null)
                    throw new InvalidDataException("run");
                for (int end = i + run; i < end; i++)
                    chunk.cells[i] = value;
                if (value != 0)
                    chunk.filled += run;
            }
            return chunk;
        }

        /// <summary>Replaces everything in that chunk.</summary>
        public static void Apply(VbChunk chunk)
        {
            for (int i = 0; i < VbChunk.Cells; i++)
                Set(chunk.CellOf(i), chunk.cells[i]);
        }
        #endregion
    }
}
