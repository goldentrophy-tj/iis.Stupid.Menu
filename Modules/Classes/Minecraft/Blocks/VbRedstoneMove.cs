/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbRedstoneMove.cs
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
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    /// <summary>What a piston does with a block.</summary>
    public enum VbPush : byte { Moves, Stays, Breaks }

    public static partial class VbRedstone
    {
        /// <summary>What pistons do with a block. Null goes by what it is: with slots it stays, and what hangs on something breaks.</summary>
        public static readonly VbPush?[] Pushes = new VbPush?[256];
        /// <summary>Blocks went this way. The cells are where they were.</summary>
        public static Action<List<Vector3Int>, Vector3Int> Moved = (_, __) => { };

        private const int MostMoved = 12;
        private static readonly Dictionary<Vector3Int, long> stretched = new Dictionary<Vector3Int, long>();
        private static readonly List<Vector3Int> load = new List<Vector3Int>(), broken = new List<Vector3Int>();
        private static Vector3Int engine, way;

        public static VbPush PushOf(ushort value)
        {
            byte id = (byte)value;
            VbBlock block = VbData.Blocks[id];
            if (id == VbData.Piston || id == VbData.StickyPiston)
                return (value >> 8 & 8) != 0 ? VbPush.Stays : VbPush.Moves;
            if (Pushes[id] is VbPush own)
                return own;
            if (block.shape == VbShape.Fluid)
                return VbPush.Breaks;
            if (block.hardness < 0f || block.slots > 0)
                return VbPush.Stays;
            return block.passes || block.leafy || block.pair != null || block.stays != null || block.shape == VbShape.Torch || block.shape == VbShape.Ladder || block.shape == VbShape.Door || block.shape == VbShape.Cutout && block.id == VbData.Fronds ? VbPush.Breaks : VbPush.Moves;
        }

        /// <summary>If one of these changes is only a block that a piston moved: it is gone here and there in the same line.</summary>
        public static bool Pushed(List<(Vector3Int cell, ushort before, ushort now)> changes, (Vector3Int cell, ushort before, ushort now) one)
        {
            bool piston = false, twin = (byte)one.before == VbData.PistonHead || (byte)one.now == VbData.PistonHead;
            foreach ((Vector3Int cell, ushort before, ushort now) in changes)
            {
                Vector3Int off = cell - one.cell;
                piston |= (byte)now == VbData.Piston || (byte)now == VbData.StickyPiston;
                twin |= ((byte)one.before != 0 ? (byte)now == (byte)one.before : (byte)before == (byte)one.now) && (off.x == 0 ? 1 : 0) + (off.y == 0 ? 1 : 0) + (off.z == 0 ? 1 : 0) == 2;
            }
            return piston && twin;
        }

        private static bool Sticky(ushort value) => (byte)value == VbData.SlimeBlock || (byte)value == VbData.HoneyBlock;
        private static bool Stick(ushort a, ushort b) => (Sticky(a) || Sticky(b)) && !(Sticky(a) && Sticky(b) && (byte)a != (byte)b);

        /// <summary>It feels power on every side but its front, and like in Java Edition also what would power the cell above it.</summary>
        private static bool PistonGets(Vector3Int cell, int front)
        {
            for (int side = 0; side < 6; side++)
                if (side != front && From(cell + VbWorld.Sides[side], side ^ 1) > 0)
                    return true;
            return GetsAbove(cell);
        }

        private static bool GetsAbove(Vector3Int cell)
        {
            for (int side = 0; side < 6; side++)
                if (side != 3 && From(cell + Vector3Int.up + VbWorld.Sides[side], side ^ 1) > 0)
                    return true;
            return false;
        }

        private static void PistonNear(Vector3Int cell)
        {
            int meta = VbWorld.Meta(VbWorld.Get(cell));
            if (!VbWorld.Waits(cell) && PistonGets(cell, meta & 7) != ((meta & 8) != 0))
                VbWorld.Later(cell, 1);
        }

        private static void PistonLater(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            int front = (value >> 8 & 7) % 6;
            bool sticky = (byte)value == VbData.StickyPiston;
            Vector3Int ahead = cell + VbWorld.Sides[front];
            if ((value >> 8 & 8) == 0)
            {
                if (VbWorld.Count >= VbWorld.MostBlocks || !Plan(cell, ahead, VbWorld.Sides[front], true))
                    return;
                stretched[cell] = VbWorld.Now;
                Move(() =>
                {
                    VbWorld.Set(cell, (ushort)(value | 8 << 8));
                    VbWorld.Set(ahead, VbWorld.Value(VbData.PistonHead, front | (sticky ? 8 : 0)));
                });
                return;
            }
            // After a pulse of one tick a sticky piston lets go of its block
            bool lets = !sticky || stretched.TryGetValue(cell, out long at) && VbWorld.Now - at <= 1;
            stretched.Remove(cell);
            VbWorld.Set(cell, (ushort)(value & ~(8 << 8)));
            if (IdAt(ahead) == VbData.PistonHead)
                VbWorld.Set(ahead, 0);
            Vector3Int pulled = ahead + VbWorld.Sides[front];
            if (!lets && VbWorld.Get(pulled) is ushort there && there != 0 && PushOf(there) == VbPush.Moves && Plan(cell, pulled, -VbWorld.Sides[front], false))
                Move(null);
        }

        #region What moves together
        private static bool Plan(Vector3Int piston, Vector3Int start, Vector3Int to, bool pushing)
        {
            load.Clear();
            broken.Clear();
            engine = piston;
            way = to;
            if (VbWorld.Get(start) == 0)
                return !VbWorld.MapSolid(start);
            if (PushOf(VbWorld.Get(start)) == VbPush.Breaks && pushing)
            {
                broken.Add(start);
                return true;
            }
            if (!Movable(start, false) || !Line(start))
                return false;
            for (int i = 0; i < load.Count; i++)
                if (Sticky(VbWorld.Get(load[i])) && !Branches(load[i]))
                    return false;
            return true;
        }

        private static bool Movable(Vector3Int cell, bool breaking)
        {
            VbPush push = PushOf(VbWorld.Get(cell));
            return cell != engine && VbWorld.InReach(cell + way) && (push == VbPush.Moves || breaking && push == VbPush.Breaks);
        }

        private static bool Line(Vector3Int start)
        {
            ushort value = VbWorld.Get(start);
            if (value == 0 || !Movable(start, false) || load.Contains(start))
                return true;
            int behind = 1;
            while (Sticky(value) && load.Count + behind <= MostMoved)
            {
                Vector3Int at = start - way * behind;
                ushort next = VbWorld.Get(at);
                if (next == 0 || !Stick(value, next) || !Movable(at, false))
                    break;
                value = next;
                behind++;
            }
            if (load.Count + behind > MostMoved)
                return false;
            int added = behind;
            while (--behind >= 0)
                load.Add(start - way * behind);
            for (Vector3Int at = start + way; ; at += way)
            {
                int met = load.IndexOf(at);
                if (met >= 0)
                {
                    List<Vector3Int> last = load.GetRange(load.Count - added, added);
                    load.RemoveRange(load.Count - added, added);
                    load.InsertRange(met, last);
                    for (int i = 0; i <= met + added; i++)
                        if (Sticky(VbWorld.Get(load[i])) && !Branches(load[i]))
                            return false;
                    return true;
                }
                value = VbWorld.Get(at);
                if (value == 0)
                    return !VbWorld.MapSolid(at);
                if (!Movable(at, true))
                    return false;
                if (PushOf(value) == VbPush.Breaks)
                {
                    broken.Add(at);
                    return true;
                }
                if (load.Count >= MostMoved)
                    return false;
                load.Add(at);
                added++;
            }
        }

        private static bool Branches(Vector3Int cell)
        {
            foreach (Vector3Int side in VbWorld.Sides)
                if (side != way && side != -way && VbWorld.Get(cell + side) is ushort value && value != 0 && Stick(VbWorld.Get(cell), value) && !Line(cell + side))
                    return false;
            return true;
        }

        private static void Move(Action piston)
        {
            Vector3Int to = way;
            List<Vector3Int> from = new List<Vector3Int>(load);
            foreach (Vector3Int cell in broken.ToArray())
                VbWorld.Break(cell, true);
            Dictionary<Vector3Int, ushort> values = new Dictionary<Vector3Int, ushort>();
            foreach (Vector3Int cell in from)
            {
                ushort value = VbWorld.Get(cell);
                if (value != 0)
                    values[cell] = (byte)value == VbData.Observer ? (ushort)(value & ~(8 << 8)) : value;
            }
            foreach (Vector3Int cell in values.Keys)
                if (!values.ContainsKey(cell - to))
                    VbWorld.Set(cell, 0);
            foreach (KeyValuePair<Vector3Int, ushort> moved in values)
                VbWorld.Set(moved.Key + to, moved.Value);
            piston?.Invoke();
            foreach (KeyValuePair<Vector3Int, ushort> moved in values)
            {
                if ((byte)moved.Value == VbData.Observer)
                    VbWorld.Later(moved.Key + to, 1);
                VbWorld.Settle(moved.Key + to);
                VbWorld.Settle(moved.Key + Vector3Int.up);
            }
            Moved(from, to);
        }
        #endregion
    }
}
