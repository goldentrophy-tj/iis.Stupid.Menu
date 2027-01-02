/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbRails.cs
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

using iiMenu.Modules.Classes.Gore;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    /// <summary>
    /// Rails join their neighbors like in Java Edition. The shapes are its numbers: 0 along z, 1 along x, 2 to 5 climb to +x, -x, -z and +z, 6 to 9 are corners.
    /// A plain rail keeps in its meta bit 16 if it has power, the others in bit 8.
    /// </summary>
    public static class VbRails
    {
        internal const int
            Straight = VbTiles.Mechanics2 + 0, Corner = VbTiles.Mechanics2 + 1, GoldOff = VbTiles.Mechanics2 + 2, GoldOn = VbTiles.Mechanics2 + 3, DetectorOff = VbTiles.Mechanics2 + 4, DetectorOn = VbTiles.Mechanics2 + 5,
            ActivatorOff = VbTiles.Mechanics2 + 6, ActivatorOn = VbTiles.Mechanics2 + 7, CartItem = VbTiles.Mechanics2 + 8, ChestCartItem = VbTiles.Mechanics2 + 9, TntCartItem = VbTiles.Mechanics2 + 10, FurnaceCartItem = VbTiles.Mechanics2 + 11,
            OakBoatItem = VbTiles.Mechanics2 + 12, BirchBoatItem = VbTiles.Mechanics2 + 13, SpruceBoatItem = VbTiles.Mechanics2 + 14, JungleBoatItem = VbTiles.Mechanics2 + 15, AcaciaBoatItem = VbTiles.Mechanics2 + 16, DarkOakBoatItem = VbTiles.Mechanics2 + 17, CherryBoatItem = VbTiles.Mechanics2 + 18;
        private const int Far = 8;

        /// <summary>Where the two ends of each shape lead, with 1 up where it climbs.</summary>
        internal static readonly Vector3Int[][] Ends =
        {
            Pair(0, 0, -1, 0, 0, 1), Pair(-1, 0, 0, 1, 0, 0),
            Pair(-1, 0, 0, 1, 1, 0), Pair(-1, 1, 0, 1, 0, 0), Pair(0, 1, -1, 0, 0, 1), Pair(0, 0, -1, 0, 1, 1),
            Pair(0, 0, 1, 1, 0, 0), Pair(0, 0, 1, -1, 0, 0), Pair(0, 0, -1, -1, 0, 0), Pair(0, 0, -1, 1, 0, 0)
        };
        private static readonly Vector3Int north = new Vector3Int(0, 0, -1), south = new Vector3Int(0, 0, 1), west = new Vector3Int(-1, 0, 0), east = new Vector3Int(1, 0, 0);

        private static Vector3Int[] Pair(int x0, int y0, int z0, int x1, int y1, int z1) => new[] { new Vector3Int(x0, y0, z0), new Vector3Int(x1, y1, z1) };
        private static bool IsRail(byte id) => id >= VbData.Rail && id <= VbData.ActivatorRail;
        public static bool IsRail(Vector3Int cell) => IsRail(VbWorld.Block(VbWorld.Get(cell)));
        internal static int Shape(ushort value) => (byte)value == VbData.Rail ? Math.Min(value >> 8 & 15, 9) : Math.Min(value >> 8 & 7, 5);
        internal static bool Lit(ushort value) => (value >> 8 & ((byte)value == VbData.Rail ? 16 : 8)) != 0;
        private static bool Climbs(int shape) => shape > 1 && shape < 6;

        /// <summary>The rail in this cell or in the one above or below it.</summary>
        private static Vector3Int? Find(Vector3Int cell) =>
            IsRail(cell) ? cell : IsRail(cell + Vector3Int.up) ? cell + Vector3Int.up : IsRail(cell + Vector3Int.down) ? cell + Vector3Int.down : (Vector3Int?)null;

        #region Joining
        private sealed class Node
        {
            public Vector3Int at;
            public ushort value;
            public bool bends;
            public readonly List<Vector3Int> links = new List<Vector3Int>();

            public Node(Vector3Int at)
            {
                this.at = at;
                value = VbWorld.Get(at);
                bends = (byte)value == VbData.Rail;
                Link();
            }

            private void Link()
            {
                links.Clear();
                foreach (Vector3Int end in Ends[Shape(value)])
                    links.Add(at + end);
            }

            public bool Goes(Vector3Int to) => links.Exists(link => link.x == to.x && link.z == to.z);

            /// <summary>Forgets links to rails that do not lead back here.</summary>
            public void Loosen()
            {
                for (int i = links.Count - 1; i >= 0; i--)
                    if (Find(links[i]) is Vector3Int there && new Node(there).Goes(at))
                        links[i] = there;
                    else
                        links.RemoveAt(i);
            }

            public bool Takes(Node other) => Goes(other.at) || links.Count != 2;

            private bool Open(Vector3Int way)
            {
                if (!(Find(at + way) is Vector3Int there))
                    return false;
                Node other = new Node(there);
                other.Loosen();
                return other.Takes(this);
            }

            public int Count()
            {
                int count = 0;
                foreach (Vector3Int way in new[] { north, south, west, east })
                    count += Find(at + way) != null ? 1 : 0;
                return count;
            }

            private int Slope(int shape)
            {
                if (shape == 0)
                    return IsRail(at + south + Vector3Int.up) ? 5 : IsRail(at + north + Vector3Int.up) ? 4 : 0;
                return shape != 1 ? shape : IsRail(at + west + Vector3Int.up) ? 3 : IsRail(at + east + Vector3Int.up) ? 2 : 1;
            }

            private bool Put(int shape)
            {
                ushort now = VbWorld.Value((byte)value, value >> 8 & (bends ? 16 : 8) | shape);
                bool changed = now != VbWorld.Get(at);
                value = now;
                Link();
                if (changed)
                    VbWorld.Set(at, now);
                return changed;
            }

            private void Join(Node other)
            {
                links.Add(other.at);
                bool n = Goes(at + north), s = Goes(at + south), w = Goes(at + west), e = Goes(at + east);
                int shape = n || s ? 0 : -1;
                if (w || e)
                    shape = 1;
                if (bends)
                {
                    if (s && e && !n && !w)
                        shape = 6;
                    if (s && w && !n && !e)
                        shape = 7;
                    if (n && w && !s && !e)
                        shape = 8;
                    if (n && e && !s && !w)
                        shape = 9;
                }
                Put(Slope(Math.Max(shape, 0)));
            }

            /// <summary>Takes the shape that fits to the rails around it, and bends those to it. Power picks the other corner at a junction.</summary>
            public void Settle(bool powered, bool always)
            {
                bool n = Open(north), s = Open(south), w = Open(west), e = Open(east), z = n || s, x = w || e;
                int shape = z && !x ? 0 : x && !z ? 1 : -1;
                if (bends && s && e && !n && !w)
                    shape = 6;
                if (bends && s && w && !n && !e)
                    shape = 7;
                if (bends && n && w && !s && !e)
                    shape = 8;
                if (bends && n && e && !s && !w)
                    shape = 9;
                if (shape < 0)
                {
                    shape = Shape(value);
                    if (bends && x && z)
                        shape = powered ? n && w ? 8 : n && e ? 9 : s && w ? 7 : 6 : s && e ? 6 : s && w ? 7 : n && e ? 9 : 8;
                }
                if (Climbs(shape))
                    shape = shape < 4 ? 1 : 0;
                if (!Put(Slope(shape)) && !always)
                    return;
                foreach (Vector3Int link in links.ToArray())
                    if (Find(link) is Vector3Int there)
                    {
                        Node other = new Node(there);
                        other.Loosen();
                        if (other.Takes(this))
                            other.Join(this);
                    }
            }
        }

        private static void Settle(Vector3Int cell, bool always)
        {
            ushort value = VbWorld.Get(cell);
            bool powered = VbRedstone.Powered(cell);
            if ((byte)value == VbData.Rail && powered != Lit(value))
                VbWorld.Set(cell, (ushort)(value ^ 16 << 8));
            new Node(cell).Settle(powered, always);
        }
        #endregion

        #region Blocks
        private static bool Ground(Vector3Int cell) => VbRedstone.Sturdy(cell, 2) || VbWorld.Get(cell) == 0 && !VbRedstone.MapHere(cell);

        private static bool Stays(Vector3Int cell, ushort value)
        {
            int shape = value >> 8 & ((byte)value == VbData.Rail ? 15 : 7);
            if (shape > ((byte)value == VbData.Rail ? 9 : 5) || !Ground(cell + Vector3Int.down))
                return false;
            foreach (Vector3Int end in Ends[shape])
                if (end.y > 0 && !Ground(cell + end + Vector3Int.down))
                    return false;
            return true;
        }

        private static void RailNear(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            bool powered = VbRedstone.Powered(cell);
            if (powered == Lit(value))
                return;
            VbWorld.Set(cell, (ushort)(value ^ 16 << 8));
            Node node = new Node(cell);
            if (node.Count() == 3)
                node.Settle(powered, false);
        }

        private static void GoldNear(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            bool lit = VbRedstone.Powered(cell) || Fed(cell, value, true, 0) || Fed(cell, value, false, 0);
            if (lit == Lit(value))
                return;
            VbWorld.Set(cell, (ushort)(value ^ 8 << 8));
            VbWorld.Tell(cell + Vector3Int.down);
            if (Climbs(Shape(value)))
                VbWorld.Tell(cell + Vector3Int.up);
        }

        /// <summary>If power comes to it along the same kind of rail from one of its ends.</summary>
        private static bool Fed(Vector3Int cell, ushort value, bool first, int gone)
        {
            if (gone >= Far)
                return false;
            Vector3Int end = Ends[Shape(value)][first ? 0 : 1], next = cell + end;
            bool alongX = end.x != 0;
            return Gives(next, (byte)value, first, alongX, gone) || end.y == 0 && Gives(next + Vector3Int.down, (byte)value, first, alongX, gone);
        }

        private static bool Gives(Vector3Int cell, byte id, bool first, bool alongX, int gone)
        {
            ushort value = VbWorld.Get(cell);
            return (byte)value == id && Lit(value) && Ends[Shape(value)][0].x != 0 == alongX && (VbRedstone.Powered(cell) || Fed(cell, value, first, gone + 1));
        }

        /// <summary>The host's turn for a detector rail that a cart is on, and its look a second later.</summary>
        internal static void Feel(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            bool on = VbVehicles.CartOn(cell) != null;
            if (on != Lit(value))
                VbRedstone.Change(cell, (ushort)(value ^ 8 << 8), 3);
            if (on)
                VbWorld.Later(cell, 10);
            VbRedstone.TellReaders(cell);
        }

        internal static void Add()
        {
            VbBlock rail = VbData.Blocks[VbData.Rail];
            rail.near = RailNear;
            foreach (byte id in new[] { VbData.PoweredRail, VbData.ActivatorRail })
                VbData.Blocks[id].near = GoldNear;
            VbBlock feels = VbData.Blocks[VbData.DetectorRail];
            feels.near = cell =>
            {
                if (Lit(VbWorld.Get(cell)))
                    VbWorld.Later(cell, 10);
            };
            feels.later = (cell, _) => Feel(cell);
            VbRedstone.Weak[VbData.DetectorRail] = (_, meta, __) => (meta & 8) != 0 ? 15 : 0;
            VbRedstone.Strong[VbData.DetectorRail] = (_, meta, side) => (meta & 8) != 0 && side == 3 ? 15 : 0;
            VbRedstone.Joins[VbData.DetectorRail] = (_, __) => true;
            VbRedstone.Reads[VbData.DetectorRail] = cell => Lit(VbWorld.Get(cell)) && VbVehicles.CartOn(cell, VbRideKind.ChestCart) is VbVehicle cart && VbWorld.Boxes.TryGetValue(cart.Box, out VbBox box) ? VbRedstone.Fullness(box) : 0;

            Bounds low = default, high = default;
            low.SetMinMax(Vector3.zero, new Vector3(16f, 2f, 16f));
            high.SetMinMax(Vector3.zero, new Vector3(16f, 8f, 16f));
            (byte id, int off, int on)[] looks = { (VbData.Rail, Straight, Straight), (VbData.PoweredRail, GoldOff, GoldOn), (VbData.DetectorRail, DetectorOff, DetectorOn), (VbData.ActivatorRail, ActivatorOff, ActivatorOn) };
            foreach ((byte id, int off, int on) in looks)
            {
                VbBlock block = VbData.Blocks[id];
                VbPart[][] dark = Looks(off), lit = on == off ? dark : Looks(on);
                block.look = (meta, _) => (Lit(VbWorld.Value(id, meta)) ? lit : dark)[Shape(VbWorld.Value(id, meta))];
                block.reach = meta => Climbs(Shape(VbWorld.Value(id, meta))) ? high : low;
                block.aim = spot => VbWorld.Value(id, spot.turn & 1);
                block.stays = Stays;
                block.placed = (cell, _) => Settle(cell, true);
                VbRedstone.Pushes[id] = VbPush.Moves;
            }
        }

        private static VbPart[][] Looks(int tile)
        {
            VbPart Plate(int picture, float y, float longer) => new VbPart(0f, y, 8f - longer, 16f, y, 8f + longer, -1, -1, picture, picture, -1, -1) { clear = true, soft = true, uv = new[] { default, default, whole, whole, default, default } };
            VbPart up = Plate(tile, 9f, 8f * Mathf.Sqrt(2f));
            up.pivot = new Vector3(8f, 9f, 8f);
            up.turn = VbPart.Euler(-45f, 0f, 0f);
            VbPart[][] flat = VbPart.Turns(Plate(tile, 1f, 8f)), climbs = VbPart.Turns(up), corners = VbPart.Turns(Plate(Corner, 1f, 8f));
            return new[] { flat[0], flat[1], climbs[1], climbs[3], climbs[2], climbs[0], corners[3], corners[2], corners[1], corners[0] };
        }

        private static readonly Vector4 whole = new Vector4(0f, 0f, 16f, 16f);
        #endregion

        #region The way of a cart
        /// <summary>How much higher than its cell a rail is at a point of it, in blocks.</summary>
        internal static float Rise(int shape, float x, float z) => 0.0625f + (shape == 2 ? x : shape == 3 ? 1f - x : shape == 4 ? 1f - z : shape == 5 ? z : 0f);

        /// <summary>The point of the rails that is this far along from one, in blocks. Null where there are none.</summary>
        internal static Vector3? Along(Vector3 at, float far)
        {
            Vector3Int cell = Vector3Int.FloorToInt(at);
            if (!IsRail(cell) && !IsRail(cell += Vector3Int.down))
                return null;
            int shape = Shape(VbWorld.Get(cell));
            Vector3 from = (Vector3)Ends[shape][0] * 0.5f, way = (Vector3)Ends[shape][1] * 0.5f - from, middle = cell + new Vector3(0.5f, 0f, 0.5f);
            from.y = way.y = 0f;
            float t = Mathf.Clamp01(Vector3.Dot(at - middle - from, way) / way.sqrMagnitude);
            Vector3 point = middle + from + way * t + way.normalized * far;
            if (far != 0f && (point.x < cell.x || point.x >= cell.x + 1f || point.z < cell.z || point.z >= cell.z + 1f))
            {
                point.y = cell.y + 0.0625f + Ends[shape][far > 0f ? 1 : 0].y;
                return Along(point, 0f);
            }
            point.y = cell.y + Rise(shape, point.x - cell.x, point.z - cell.z);
            return point;
        }
        #endregion
    }
}
