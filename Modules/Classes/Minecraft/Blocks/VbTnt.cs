/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbTnt.cs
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

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    /// <summary>TNT that burns. It is no block any more, and the place is the middle of its bottom in cells.</summary>
    public sealed class VbLit
    {
        public ushort id;
        public Vector3 at, speed;
        /// <summary>Ticks of 1/20 s until it explodes, and the cell it was a block in.</summary>
        public int left;
        public Vector3Int from;
        public bool gone;
        public Vector3 Position => at * VbWorld.Cell;
    }

    /// <summary>Everyone moves the burning TNT the same way. The host says what is new, pushed or gone, and only there it explodes.</summary>
    public static class VbTnt
    {
        public const int Most = 200, Fuse = 80;
        private const int MostBlasts = 4, MostWork = 5, Silence = 200;
        private const float Size = 0.98f;

        public static readonly List<VbLit> All = new List<VbLit>();
        /// <summary>It is new, a blast pushed it or it is gone.</summary>
        public static event Action<VbLit> Changed;
        private static readonly System.Random dice = new System.Random();
        /// <summary>Blocks that a blast lit while too much burned already.</summary>
        private static readonly HashSet<Vector3Int> waiting = new HashSet<Vector3Int>();
        private static ushort lastId;

        internal static void Clear()
        {
            All.Clear();
            waiting.Clear();
        }

        /// <summary>White for 5 ticks and then normal for 5.</summary>
        internal static bool White(float left) => (int)Mathf.Max(0f, left) / 5 % 2 == 0;

        /// <summary>Host only. Makes the block in this cell burn.</summary>
        internal static bool Light(Vector3Int cell, int fuse)
        {
            if (All.Count >= Most)
                return false;
            do
                lastId++;
            while (All.Exists(lit => lit.id == lastId));
            double turn = dice.NextDouble() * Math.PI * 2.0;
            Add(new VbLit { id = lastId, at = cell + new Vector3(0.5f, 0f, 0.5f), speed = new Vector3((float)-Math.Sin(turn) * 0.02f, 0.2f, (float)-Math.Cos(turn) * 0.02f), left = fuse, from = cell });
            VbWorld.Set(cell, 0);
            VbWorld.Loosen(cell, true);
            return true;
        }

        /// <summary>Host only. What a blast does to the block, which burns 10 to 30 ticks then.</summary>
        internal static void Chain(Vector3Int cell)
        {
            if (!Light(cell, dice.Next(Fuse / 8, Fuse * 3 / 8)))
                waiting.Add(cell);
        }

        private static void Add(VbLit one)
        {
            All.Add(one);
            Changed?.Invoke(one);
        }

        private static void Remove(VbLit one)
        {
            one.gone = true;
            All.Remove(one);
            Changed?.Invoke(one);
        }

        /// <summary>What the host says. Below 0 left it is gone.</summary>
        internal static void Apply(ushort id, int left, Vector3 position, Vector3 speed)
        {
            VbLit one = All.Find(lit => lit.id == id);
            if (left < 0)
            {
                if (one != null)
                    Remove(one);
                return;
            }
            Vector3 at = position / VbWorld.Cell;
            if (one != null)
                (one.at, one.speed, one.left) = (at, speed, left);
            else if (All.Count < Most)
                Add(new VbLit { id = lastId = id, at = at, speed = speed, left = left, from = VbWorld.CellAt(position) });
        }

        /// <summary>10 times a second for everyone.</summary>
        internal static void Tick()
        {
            for (int i = All.Count - 1; i >= 0; i--)
            {
                VbLit one = All[i];
                Step(one);
                Step(one);
                if (!VbWorld.InReach(Vector3Int.FloorToInt(one.at)) || !VbWorld.Hosting && one.left < -Silence)
                    Remove(one);
            }
            if (!VbWorld.Hosting)
                return;
            // What does not fit into this tick explodes in the next one
            Stopwatch work = Stopwatch.StartNew();
            for (int i = 0; i < MostBlasts && work.ElapsedMilliseconds < MostWork && All.Find(lit => lit.left <= 0) is VbLit one; i++)
            {
                Remove(one);
                VbWorld.Explode(one.Position + Vector3.up * (Size * 0.0625f * VbWorld.Cell), 4f, 22f);
            }
            if (waiting.Count == 0 || All.Count >= Most)
                return;
            List<Vector3Int> next = new List<Vector3Int>(waiting);
            waiting.Clear();
            foreach (Vector3Int cell in next)
                if (VbWorld.Block(VbWorld.Get(cell)) == VbData.BlastKeg)
                    Chain(cell);
        }

        private static void Step(VbLit one)
        {
            one.left--;
            one.speed.y -= 0.04f;
            for (int axis = 0; axis < 3; axis += 2)
            {
                if (Mathf.Abs(one.speed[axis]) < 0.001f)
                    continue;
                Vector3 to = one.at;
                to[axis] += one.speed[axis];
                if (VbVehicles.Wall(one.Position, to * VbWorld.Cell, Size * 0.5f * VbWorld.Cell))
                    one.speed[axis] = 0f;
                else
                    one.at = to;
            }
            bool lands = Fall(one);
            one.speed *= 0.98f;
            if (lands)
                one.speed = new Vector3(one.speed.x * 0.7f, 0f, one.speed.z * 0.7f);
        }

        /// <summary>True on the ground.</summary>
        private static bool Fall(VbLit one)
        {
            float y = one.at.y + one.speed.y;
            if (one.speed.y > 0f)
            {
                if (VbWorld.Solid(Vector3Int.FloorToInt(new Vector3(one.at.x, y + Size, one.at.z))))
                    one.speed.y = 0f;
                else
                    one.at.y = y;
                return false;
            }
            // Someone built into it: it stays instead of sinking through everything
            Vector3Int inside = Vector3Int.FloorToInt(one.at + Vector3.up * 0.3f);
            if (VbWorld.BlockAt(inside) is VbBlock block && block.Solid && one.at.y + 0.3f < inside.y + VbWorld.High(inside))
            {
                one.speed.y = 0f;
                return true;
            }
            float ground = VbVehicles.Floor(one.Position, 0.15f, -one.speed.y * VbWorld.Cell + 0.01f, out float floor) ? floor / VbWorld.Cell : float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector3Int cell = Vector3Int.FloorToInt(new Vector3(one.at.x + ((i & 1) - 0.5f) * 0.9f, y, one.at.z + ((i >> 1) - 0.5f) * 0.9f));
                if (VbWorld.BlockAt(cell) is VbBlock under && under.Solid && cell.y + VbWorld.High(cell) <= one.at.y + 0.01f)
                    ground = Mathf.Max(ground, cell.y + VbWorld.High(cell));
            }
            if (ground >= y - 0.02f)
            {
                one.at.y = ground;
                one.speed.y = 0f;
                return true;
            }
            // The map may not be there yet, then nothing falls off it
            if (!VbRedstone.MapHere(Vector3Int.FloorToInt(one.at)))
                one.speed.y = 0f;
            else
                one.at.y = y;
            return false;
        }

        /// <summary>Host only. A blast throws what burns already, by how near it is and how much of it is in the open.</summary>
        internal static void Push(Vector3 center, float reach)
        {
            center /= VbWorld.Cell;
            foreach (VbLit one in All)
            {
                Vector3 way = one.at - center;
                float near = 1f - way.magnitude / (2f * reach);
                if (near <= 0f || way == Vector3.zero)
                    continue;
                int open = 0;
                for (int i = 0; i < 8; i++)
                    if (Sees(one.at + new Vector3(((i & 1) - 0.5f) * 0.8f, 0.1f + (i >> 1 & 1) * 0.8f, ((i >> 2) - 0.5f) * 0.8f), center))
                        open++;
                if (open == 0)
                    continue;
                one.speed += way.normalized * (near * open / 8f);
                Changed?.Invoke(one);
            }
        }

        private static bool Sees(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            float length = way.magnitude;
            for (float far = 0.5f; far < length; far += 0.5f)
                if (VbWorld.Solid(Vector3Int.FloorToInt(from + way * (far / length))))
                    return false;
            return true;
        }
    }
}
