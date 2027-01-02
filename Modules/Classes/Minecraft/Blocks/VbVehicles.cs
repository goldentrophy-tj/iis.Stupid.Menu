/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbVehicles.cs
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
using System.IO;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    public static partial class VbData
    {
        public const byte Rail = 200, PoweredRail = 201, DetectorRail = 202, ActivatorRail = 203;
        public const ushort Minecart = 710, ChestMinecart = 711, TntMinecart = 712, FurnaceMinecart = 713, OakBoat = 714, BirchBoat = 715, SpruceBoat = 716, JungleBoat = 717, AcaciaBoat = 718, DarkOakBoat = 719, CherryBoat = 720;

        static partial void AddVehicles()
        {
            const string tab = "Redstone Blocks", tools = "Tools & Utilities";
            (byte id, string name, int tile)[] rails = { (Rail, "Rail", VbRails.Straight), (PoweredRail, "Powered Rail", VbRails.GoldOff), (DetectorRail, "Detector Rail", VbRails.DetectorOff), (ActivatorRail, "Activator Rail", VbRails.ActivatorOff) };
            foreach ((byte id, string name, int tile) in rails)
            {
                VbBlock block = Block(id, name, 1.05f, VbTool.Pick, VbShape.Model);
                block.passes = true;
                block.metas = id == Rail ? 32 : 16;
                Items[id].tile = tile;
                Items[id].tab = tab;
            }
            VbRails.Add();

            void Ride(ushort id, string name, int tile, VbRideKind kind)
            {
                VbItem item = Thing(id, name);
                item.tile = tile;
                item.tab = tools;
                item.stack = 1;
                item.use = touch => VbVehicles.Put(touch, kind);
                if (kind < VbRideKind.OakBoat)
                    item.ask = (cell, map) => !map && VbRails.IsRail(cell) ? VbAsk.Takes : VbAsk.No;
                else
                {
                    item.fuel = 48f;
                    item.cast = () => VbVehicles.Launch(id);
                }
            }
            Ride(Minecart, "Minecart", VbRails.CartItem, VbRideKind.Cart);
            Ride(ChestMinecart, "Minecart with Chest", VbRails.ChestCartItem, VbRideKind.ChestCart);
            Ride(TntMinecart, "Minecart with TNT", VbRails.TntCartItem, VbRideKind.TntCart);
            Ride(FurnaceMinecart, "Minecart with Furnace", VbRails.FurnaceCartItem, VbRideKind.FurnaceCart);
            string[] woods = { "Oak", "Birch", "Spruce", "Jungle", "Acacia", "Dark Oak", "Cherry" };
            for (int i = 0; i < 7; i++)
            {
                Ride((ushort)(OakBoat + i), woods[i] + " Boat", VbRails.OakBoatItem + i, (VbRideKind)((int)VbRideKind.OakBoat + i));
                Make((ushort)(OakBoat + i), 1, true, (VbTrees.Plank(i), 5));
            }
            Recipes.Find(recipe => recipe.makes.id == OakBoat).exact = true;

            Make(Rail, 16, true, (IronBar, 6), (Stick, 1));
            Make(PoweredRail, 6, true, (GoldIngot, 6), (Stick, 1), (RedstoneDust, 1));
            Make(DetectorRail, 6, true, (IronBar, 6), (StonePlate, 1), (RedstoneDust, 1));
            Make(ActivatorRail, 6, true, (IronBar, 6), (Stick, 2), (RedstoneTorch, 1));
            Make(Minecart, 1, true, (IronBar, 5));
            Make(ChestMinecart, 1, false, (Crate, 1), (Minecart, 1));
            Make(TntMinecart, 1, false, (BlastKeg, 1), (Minecart, 1));
            Make(FurnaceMinecart, 1, false, (Kiln, 1), (Minecart, 1));
            VbVehicles.Listen();
        }
    }

    /// <summary>The order is in packets and saves.</summary>
    public enum VbRideKind : byte { Cart, ChestCart, TntCart, FurnaceCart, OakBoat, BirchBoat, SpruceBoat, JungleBoat, AcaciaBoat, DarkOakBoat, CherryBoat }
    /// <summary>What a player does with a vehicle. It is the lowest bits of the value of a VbAct.Vehicle.</summary>
    public enum VbRideAct : byte { In, Out, Steer, Hit, Fuel }

    /// <summary>What everybody else gets to know about a vehicle.</summary>
    public struct VbRideState
    {
        public const int Size = 22;
        public ushort id, first, second;
        public VbRideKind kind;
        /// <summary>Oars that move, and a fuse or a fire that burns.</summary>
        public bool left, right, lit;
        public byte harm;
        public Vector3 position;
        public float facing;

        public void Write(BinaryWriter to)
        {
            to.Write(id);
            to.Write((byte)((int)kind | (left ? 16 : 0) | (right ? 32 : 0) | (lit ? 64 : 0)));
            to.Write(harm);
            to.Write(position.x);
            to.Write(position.y);
            to.Write(position.z);
            to.Write((ushort)Mathf.RoundToInt(Mathf.Repeat(facing, 360f) / 360f * 65536f));
            to.Write(first);
            to.Write(second);
        }

        /// <summary>Throws InvalidDataException or EndOfStreamException when it is broken.</summary>
        public static VbRideState Read(BinaryReader from)
        {
            VbRideState state = new VbRideState { id = from.ReadUInt16() };
            byte what = from.ReadByte();
            state.kind = (VbRideKind)(what & 15);
            state.left = (what & 16) != 0;
            state.right = (what & 32) != 0;
            state.lit = (what & 64) != 0;
            state.harm = from.ReadByte();
            state.position = new Vector3(from.ReadSingle(), from.ReadSingle(), from.ReadSingle());
            state.facing = from.ReadUInt16() * (360f / 65536f);
            state.first = from.ReadUInt16();
            state.second = from.ReadUInt16();
            const float most = (VbWorld.MostReach - 1) * VbWorld.Cell;
            bool Fine(float value) => value >= -most && value <= most;
            if (state.id == 0 || state.id > VbVehicles.LastId || what > 127 || state.kind > VbRideKind.CherryBoat || !Fine(state.position.x) || !Fine(state.position.y) || !Fine(state.position.z))
                throw new InvalidDataException("vehicle");
            return state;
        }
    }

    /// <summary>A minecart or a boat. Points and speeds are in blocks and for a twentieth of a second, like in Java Edition.</summary>
    public sealed class VbVehicle
    {
        public readonly ushort id;
        public readonly VbRideKind kind;
        /// <summary>Actor numbers, -1 is a free seat. The first one steers.</summary>
        public readonly int[] riders;
        internal Vector3 at, speed, push;
        internal float yaw, turning, harm, fell;
        internal int fuse = -1, fuel, lost;
        internal Vector2 steer;
        internal long steerAt;
        public bool left, right, lit;
        /// <summary>For the networking: when it said what about this one.</summary>
        internal VbRideState sent;
        internal float sentAt = -99f, heardAt;

        internal VbVehicle(ushort id, VbRideKind kind, Vector3 position, float yaw)
        {
            this.id = id;
            this.kind = kind;
            this.yaw = yaw;
            at = position / VbWorld.Cell;
            riders = new int[Boat ? 2 : kind == VbRideKind.Cart ? 1 : 0];
            Array.Fill(riders, -1);
        }

        public bool Boat => kind >= VbRideKind.OakBoat;
        public Vector3 Position => at * VbWorld.Cell;
        public float Yaw => yaw;
        public float Harm => harm;
        public ushort Item => (ushort)(VbData.Minecart + (int)kind);
        /// <summary>Where the things in it are, a cell that no block can have.</summary>
        public Vector3Int Box => new Vector3Int(id, VbVehicles.BoxHeight, 0);
        internal float Half => Boat ? 0.6875f : 0.49f;
        internal float High => Boat ? 0.5625f : 0.7f;
        internal Bounds Body => new Bounds(at + Vector3.up * (High * 0.5f), new Vector3(Half * 2f, High, Half * 2f));
        public bool Empty => Array.TrueForAll(riders, rider => rider < 0);
        public int SeatOf(int actor) => Array.IndexOf(riders, actor);

        private int Seat(int index) => index < riders.Length ? Math.Max(0, riders[index]) : 0;

        public VbRideState State => new VbRideState
        {
            id = id, kind = kind, left = left, right = right, lit = lit, harm = (byte)Mathf.Clamp(Mathf.CeilToInt(harm), 0, 255), position = Position, facing = yaw,
            first = (ushort)Seat(0), second = (ushort)Seat(1)
        };

        #region Where it was
        private readonly (long when, Vector3 position, float yaw)[] trail = new (long, Vector3, float)[5];
        private int marks;

        /// <summary>Remembers where it is at this tick. After a rest it starts from where it stood.</summary>
        internal void Mark(long when)
        {
            if (marks > 0 && when > trail[0].when + 5)
                Push((when - 2, trail[0].position, trail[0].yaw));
            if (marks > 0 && (when <= trail[0].when || (Position - trail[0].position).sqrMagnitude > 9f))
                marks = 0;
            Push((when, Position, yaw));
        }

        private void Push((long, Vector3, float) mark)
        {
            Array.Copy(trail, 0, trail, 1, trail.Length - 1);
            trail[0] = mark;
            marks = Math.Min(marks + 1, trail.Length);
        }

        internal void Forget() => marks = 0;

        public void Look(double when, out Vector3 position, out float facing)
        {
            position = Position;
            facing = yaw;
            if (marks == 0 || when >= trail[0].when)
                return;
            int i = 1;
            while (i < marks && trail[i].when > when)
                i++;
            if (i >= marks)
            {
                position = trail[marks - 1].position;
                facing = trail[marks - 1].yaw;
                return;
            }
            float t = (float)((when - trail[i].when) / (trail[i - 1].when - trail[i].when));
            position = Vector3.Lerp(trail[i].position, trail[i - 1].position, t);
            facing = Mathf.LerpAngle(trail[i].yaw, trail[i - 1].yaw, t);
        }
        #endregion
    }

    /// <summary>The minecarts and boats of the world. The host runs them, everyone else only shows what it says.</summary>
    public static class VbVehicles
    {
        public const int Most = 40, LastId = 30000, BoxHeight = 30000;
        internal const float Reach = 2.6f;
        private const float Silence = 6f, CartMost = 0.4f, CoalMost = 0.2f, Breaks = 40f;
        private const int Fuse = 80, CoalTime = 3600;

        internal delegate bool FloorAt(Vector3 at, float up, float down, out float y);
        public static readonly List<VbVehicle> All = new List<VbVehicle>();
        /// <summary>The ones that are gone since the networking last said so.</summary>
        internal static readonly List<ushort> Gone = new List<ushort>();
        /// <summary>The ground under a point and if something is in the way of a body, in metres. Set by whoever can look at the map.</summary>
        internal static FloorAt Floor = CellFloor;
        internal static Func<Vector3, Vector3, float, bool> Wall = CellWall;
        /// <summary>If this player is still where the vehicle is.</summary>
        internal static Func<int, Vector3, bool> Near = (_, __) => true;
        /// <summary>The player's own game: puts a boat where they point.</summary>
        internal static Func<ushort, bool> Launch = _ => false;
        /// <summary>The tick of the newest places, and whose ticks they are. 0 is this PC.</summary>
        public static long Stamp { get; private set; }
        private static int source;
        private static ushort lastId;
        private static readonly System.Random dice = new System.Random();
        private static readonly HashSet<int> pushed = new HashSet<int>();
        private static readonly List<VbVehicle> turn = new List<VbVehicle>();

        internal static void Listen()
        {
            VbWorld.Ticked += Tick;
            VbWorld.Cleared += Clear;
            VbWorld.Exploded += OnExploded;
            VbWorld.BoxChanged += cell =>
            {
                if (VbWorld.Hosting && IsBox(cell) && Find(cell.x) is VbVehicle cart)
                    VbRedstone.TellReaders(CellOf(cart));
            };
        }

        internal static void Reset()
        {
            Floor = CellFloor;
            Wall = CellWall;
            Near = (_, __) => true;
            Launch = _ => false;
        }

        private static void Clear()
        {
            All.Clear();
            Gone.Clear();
            Stamp = 0;
        }

        public static bool IsBox(Vector3Int cell) => cell.y == BoxHeight && cell.z == 0 && cell.x > 0 && cell.x <= LastId;
        /// <summary>The middle of a box, also of one in a cart.</summary>
        internal static Vector3 Spot(Vector3Int box) => IsBox(box) ? Find(box.x)?.Position ?? VbWorld.Middle(box) : VbWorld.Middle(box);
        public static VbVehicle Find(int id) => All.Find(one => one.id == id);
        public static VbVehicle RiddenBy(int actor) => All.Find(one => one.SeatOf(actor) >= 0);
        private static Vector3Int CellOf(VbVehicle one) => Vector3Int.FloorToInt(one.at);
        private static bool Overlap(Vector3 minA, Vector3 maxA, Vector3 minB, Vector3 maxB) => minA.x < maxB.x && maxA.x > minB.x && minA.y < maxB.y && maxA.y > minB.y && minA.z < maxB.z && maxA.z > minB.z;

        /// <summary>A cart that touches the rail in this cell.</summary>
        internal static VbVehicle CartOn(Vector3Int cell, VbRideKind? kind = null)
        {
            Vector3 from = cell + new Vector3(0.2f, 0f, 0.2f), to = cell + new Vector3(0.8f, 0.8f, 0.8f);
            foreach (VbVehicle one in All)
                if (!one.Boat && (kind == null || one.kind == kind) && one.Body is Bounds body && Overlap(body.min, body.max, from, to))
                    return one;
            return null;
        }

        /// <summary>The first vehicle on a line.</summary>
        public static VbVehicle Aim(Vector3 from, Vector3 way, float reach, out float far)
        {
            VbVehicle best = null;
            far = reach;
            foreach (VbVehicle one in All)
            {
                Bounds body = one.Body;
                Vector3 low = body.min * VbWorld.Cell - from, high = body.max * VbWorld.Cell - from;
                float first = 0f, last = far;
                for (int i = 0; i < 3; i++)
                {
                    float by = Mathf.Abs(way[i]) < 1e-5f ? 1e-5f : way[i], a = low[i] / by, b = high[i] / by;
                    first = Mathf.Max(first, Mathf.Min(a, b));
                    last = Mathf.Min(last, Mathf.Max(a, b));
                }
                if (first > last)
                    continue;
                far = first;
                best = one;
            }
            return best;
        }

        #region Coming and going
        internal static bool Put(VbTouch touch, VbRideKind kind)
        {
            if (!touch.Paid)
                return false;
            Vector3Int cell = touch.cell;
            if (kind < VbRideKind.OakBoat)
                return VbRails.IsRail(cell) && VbRails.Along(cell + new Vector3(0.5f, 0.1f, 0.5f), 0f) is Vector3 on && Add(kind, on * VbWorld.Cell, VbRails.Ends[VbRails.Shape(VbWorld.Get(cell))][1].x != 0 ? 90f : 0f) != null;
            if (!VbWorld.Open(VbWorld.Get(cell)) || VbWorld.Block(VbWorld.Get(cell)) == VbData.Magma)
                return false;
            float high = WaterTop(cell);
            Vector3 to = (cell + new Vector3(0.5f, high > 0f ? high - 0.36f : 0.01f, 0.5f)) * VbWorld.Cell;
            if (high == 0f && Floor(to + Vector3.up * (VbWorld.Cell * 0.9f), 0f, VbWorld.Cell * 1.8f, out float ground))
                to.y = ground;
            return Add(kind, to, touch.side == 0 ? 90f : touch.side == 1 ? 270f : touch.side == 5 ? 180f : 0f) != null;
        }

        public static VbVehicle Add(VbRideKind kind, Vector3 position, float yaw)
        {
            if (All.Count >= Most || !VbWorld.InReach(VbWorld.CellAt(position)))
                return null;
            do
                lastId = (ushort)(lastId % LastId + 1);
            while (Find(lastId) != null);
            VbVehicle made = new VbVehicle(lastId, kind, position, yaw);
            made.Mark(Stamp);
            All.Add(made);
            return made;
        }

        private static void Remove(VbVehicle one, bool drop)
        {
            if (!All.Remove(one))
                return;
            Gone.Add(one.id);
            if (VbWorld.Boxes.TryGetValue(one.Box, out VbBox box))
            {
                foreach (VbStack stack in box.slots)
                    VbWorld.AddDrop(stack, one.Position + Vector3.up * 0.1f);
                VbWorld.Boxes.Remove(one.Box);
                VbWorld.TellBox(one.Box);
            }
            if (drop)
                VbWorld.AddDrop(new VbStack(one.Item), one.Position + Vector3.up * 0.1f);
        }

        private static void Explode(VbVehicle one, float speed2)
        {
            Vector3 middle = one.Position + Vector3.up * 0.15f;
            Remove(one, false);
            VbWorld.Explode(middle, 4f + (float)dice.NextDouble() * 1.5f * Mathf.Min(Mathf.Sqrt(speed2), 5f), 22f);
        }

        private static void Hurt(VbVehicle one, float damage)
        {
            one.harm += damage * 10f;
            if (one.harm <= Breaks && !VbWorld.Creative)
                return;
            float fast = one.speed.x * one.speed.x + one.speed.z * one.speed.z;
            if (one.kind == VbRideKind.TntCart && !VbWorld.Creative && fast >= 0.01f)
                Explode(one, fast);
            else
                Remove(one, !VbWorld.Creative);
        }

        private static void OnExploded(Vector3 center, float reach, float damage)
        {
            if (!VbWorld.Hosting)
                return;
            foreach (VbVehicle one in All.ToArray())
            {
                float near = 1f - Vector3.Distance(one.Position, center) / (reach * 2f * VbWorld.Cell);
                if (near <= 0f || !All.Contains(one))
                    continue;
                if (one.kind == VbRideKind.TntCart && one.fuse < 0)
                    one.fuse = dice.Next(10, 30);
                else if (one.fuse < 0)
                    Hurt(one, damage * near);
            }
        }
        #endregion

        #region What players do
        /// <summary>Host only. Whoever calls this for someone else has checked how far away they are.</summary>
        public static bool Act(VbAction action, int actor)
        {
            if (!(Find(action.id) is VbVehicle one))
                return false;
            switch ((VbRideAct)(action.value & 7))
            {
                case VbRideAct.In:
                    int seat = Array.IndexOf(one.riders, -1);
                    if (seat < 0 || one.SeatOf(actor) >= 0)
                        return false;
                    Leave(actor);
                    one.riders[seat] = actor;
                    one.lost = 0;
                    return true;
                case VbRideAct.Out:
                    return Leave(actor);
                case VbRideAct.Steer:
                    if (one.SeatOf(actor) != 0 || !(action.point.sqrMagnitude <= 4f))
                        return false;
                    one.steer = Vector2.ClampMagnitude(new Vector2(action.point.x, action.point.z), one.Boat ? 1.5f : 1f);
                    one.steerAt = VbWorld.Now;
                    return true;
                case VbRideAct.Hit:
                    if (!(action.amount > 0f))
                        return false;
                    Hurt(one, Mathf.Min(action.amount, 40f));
                    return true;
                case VbRideAct.Fuel:
                    if (one.kind != VbRideKind.FurnaceCart || action.stack.Empty && !VbWorld.Creative || !action.stack.Empty && action.stack.id != VbData.Ember || one.fuel + CoalTime > 32000)
                        return false;
                    one.fuel += CoalTime;
                    one.push = new Vector3(action.push.x, 0f, action.push.z).normalized;
                    return true;
            }
            return false;
        }

        private static bool Leave(int actor)
        {
            VbVehicle one = RiddenBy(actor);
            if (one == null)
                return false;
            int seat = one.SeatOf(actor);
            if (seat == 0 && one.riders.Length > 1)
                one.riders[0] = one.riders[1];
            one.riders[one.riders.Length - 1] = -1;
            one.steer = default;
            return true;
        }
        #endregion

        #region The host's turn
        private static void Tick()
        {
            if (source != 0)
                Follow(0);
            Stamp = VbWorld.Now;
            if (All.Count == 0)
                return;
            turn.Clear();
            turn.AddRange(All);
            foreach (VbVehicle one in turn)
            {
                if (!All.Contains(one))
                    continue;
                if (VbWorld.Now % 10 == 0)
                    Check(one);
                if (VbWorld.Now > one.steerAt + 10)
                    one.steer = default;
                for (int i = 0; i < 2 && All.Contains(one); i++)
                    Step(one);
                if (!All.Contains(one))
                    continue;
                one.Mark(Stamp);
                if (!one.Boat)
                    Press(one);
            }
        }

        private static void Check(VbVehicle one)
        {
            bool gone = false;
            for (int seat = one.riders.Length - 1; seat >= 0; seat--)
            {
                int rider = one.riders[seat];
                if (rider < 0 || Near(rider, one.Position))
                    continue;
                gone = true;
                if (one.lost >= 2)
                    Leave(rider);
            }
            one.lost = gone ? one.lost + 1 : 0;
        }

        private static void Press(VbVehicle cart)
        {
            Vector3Int from = Vector3Int.FloorToInt(cart.Body.min), to = Vector3Int.FloorToInt(cart.Body.max);
            for (int x = from.x; x <= to.x; x++)
                for (int y = from.y; y <= to.y; y++)
                    for (int z = from.z; z <= to.z; z++)
                    {
                        Vector3Int cell = new Vector3Int(x, y, z);
                        if (VbWorld.Block(VbWorld.Get(cell)) == VbData.DetectorRail && !VbRails.Lit(VbWorld.Get(cell)))
                            VbRails.Feel(cell);
                    }
        }

        private static void Step(VbVehicle one)
        {
            one.harm = Mathf.Max(0f, one.harm - 1f);
            if (VbWorld.Block(VbWorld.Get(CellOf(one))) == VbData.Magma)
            {
                Remove(one, false);
                return;
            }
            if (one.fuse > 0 && --one.fuse == 0)
            {
                Explode(one, one.speed.x * one.speed.x + one.speed.z * one.speed.z);
                return;
            }
            if (one.Boat)
                Sail(one);
            else
                Roll(one);
            if (!All.Contains(one))
                return;
            one.lit = one.kind == VbRideKind.FurnaceCart ? one.fuel > 0 : one.fuse > 0;
            Shove(one);
            // Below everything it is lost
            if (!VbWorld.InReach(CellOf(one)))
                Remove(one, false);
        }

        /// <summary>Bodies push what they touch, and vehicles push each other.</summary>
        private static void Shove(VbVehicle one)
        {
            Bounds body = one.Body;
            pushed.Clear();
            foreach ((int who, Bounds box) in VbRedstone.bodies)
            {
                Vector3 from = box.min / VbWorld.Cell, to = box.max / VbWorld.Cell;
                if (who >= 0 && one.SeatOf(who) >= 0 || !Overlap(body.min, body.max, from, to) || !pushed.Add(who))
                    continue;
                one.speed += Away(one.at - (from + to) * 0.5f) * 0.05f;
            }
            Vector3 low = body.min - new Vector3(0.2f, 0f, 0.2f), high = body.max + new Vector3(0.2f, 0f, 0.2f);
            foreach (VbVehicle other in All)
            {
                // No two are wider than this together
                if (other == one || Mathf.Abs(other.at.x - one.at.x) > 2f || Mathf.Abs(other.at.z - one.at.z) > 2f || !(other.Body is Bounds near) || !Overlap(low, high, near.min, near.max))
                    continue;
                Vector3 away = Away(other.at - one.at) * 0.05f;
                if (one.Boat || other.Boat)
                {
                    other.speed += away;
                    one.speed -= away;
                    continue;
                }
                Vector3 between = other.at - one.at, along = new Vector3(Mathf.Sin(one.yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(one.yaw * Mathf.Deg2Rad));
                between.y = 0f;
                if (Mathf.Abs(Vector3.Dot(between.normalized, along)) < 0.8f)
                    continue;
                bool pulls = one.kind == VbRideKind.FurnaceCart, pulled = other.kind == VbRideKind.FurnaceCart;
                Vector3 mine = one.speed, theirs = other.speed;
                if (pulls != pulled)
                {
                    VbVehicle engine = pulls ? one : other, wagon = pulls ? other : one;
                    wagon.speed = new Vector3(wagon.speed.x * 0.2f + engine.speed.x, wagon.speed.y, wagon.speed.z * 0.2f + engine.speed.z) + (pulls ? away : -away);
                    engine.speed = new Vector3(engine.speed.x * 0.95f, engine.speed.y, engine.speed.z * 0.95f);
                    continue;
                }
                Vector3 both = (mine + theirs) * 0.5f;
                both.y = 0f;
                one.speed = new Vector3(mine.x * 0.2f, mine.y, mine.z * 0.2f) + both - away;
                other.speed = new Vector3(theirs.x * 0.2f, theirs.y, theirs.z * 0.2f) + both + away;
            }
        }

        private static Vector3 Away(Vector3 off)
        {
            off.y = 0f;
            float far = off.magnitude;
            return far < 0.01f ? Vector3.zero : off / far * Mathf.Min(1f, 1f / far);
        }

        private static void Roll(VbVehicle cart)
        {
            Vector3Int cell = CellOf(cart);
            if (!VbRails.IsRail(cell) && VbRails.IsRail(cell + Vector3Int.down))
                cell += Vector3Int.down;
            if (cart.fuel > 0 && --cart.fuel == 0)
                cart.push = default;
            if (!VbRails.IsRail(cell))
            {
                cart.speed.x = Mathf.Clamp(cart.speed.x, -Top(cart), Top(cart));
                cart.speed.z = Mathf.Clamp(cart.speed.z, -Top(cart), Top(cart));
                if (!Drop(cart))
                {
                    cart.speed *= 0.95f;
                    return;
                }
                float deep = cart.fell;
                cart.fell = 0f;
                cart.speed *= 0.5f;
                if (cart.kind == VbRideKind.TntCart && deep >= 3f)
                    Explode(cart, deep * deep * 0.01f);
                return;
            }
            cart.fell = 0f;
            ushort rail = VbWorld.Get(cell);
            byte id = (byte)rail;
            bool lit = VbRails.Lit(rail);
            Glide(cart, cell, VbRails.Shape(rail), id == VbData.PoweredRail && lit, id == VbData.PoweredRail && !lit);
            if (id != VbData.ActivatorRail || !lit)
                return;
            if (cart.kind == VbRideKind.TntCart && cart.fuse < 0)
                cart.fuse = Fuse;
            else if (!cart.Empty)
            {
                Array.Fill(cart.riders, -1);
                cart.harm = Mathf.Max(cart.harm, 1f);
            }
        }

        private static float Top(VbVehicle cart) => cart.kind == VbRideKind.FurnaceCart ? CoalMost : CartMost;

        private static void Glide(VbVehicle cart, Vector3Int cell, int shape, bool boosts, bool brakes)
        {
            Vector3Int a = VbRails.Ends[shape][0], b = VbRails.Ends[shape][1];
            Vector3 speed = cart.speed;
            speed.y = 0f;
            Vector3Int high = a.y > 0 ? a : b;
            if (high.y > 0)
                speed -= new Vector3(high.x, 0f, high.z) * 0.0078125f;
            Vector3 way = new Vector3(b.x - a.x, 0f, b.z - a.z).normalized;
            speed = way * (Mathf.Min(2f, speed.magnitude) * (Vector3.Dot(speed, way) < 0f ? -1f : 1f));
            if (cart.steer != default && speed.sqrMagnitude < 0.01f)
            {
                speed += new Vector3(cart.steer.x, 0f, cart.steer.y) * 0.02f;
                brakes = false;
            }
            if (brakes)
                speed = speed.magnitude < 0.03f ? Vector3.zero : speed * 0.5f;

            Vector3 middle = cell + new Vector3(0.5f, 0f, 0.5f), from = middle + new Vector3(a.x, 0f, a.z) * 0.5f, whole = new Vector3(b.x - a.x, 0f, b.z - a.z) * 0.5f, off = cart.at - from;
            off.y = 0f;
            Vector3 on = from + whole * Mathf.Clamp01(Vector3.Dot(off, whole) / whole.sqrMagnitude);
            on.y = cell.y + VbRails.Rise(shape, on.x - cell.x, on.z - cell.z);
            float slow = cart.Empty ? 1f : 0.75f, top = Top(cart);
            Vector3 move = new Vector3(Mathf.Clamp(speed.x * slow, -top, top), 0f, Mathf.Clamp(speed.z * slow, -top, top)), now = on + move;

            Vector3Int ahead = cell + (Vector3.Dot(speed, way) < 0f ? a : b);
            Vector3 out1 = ahead - cell;
            out1.y = 0f;
            if (move != Vector3.zero && Vector3.Dot(now - middle, out1) > 0.01f && VbWorld.Solid(ahead) && !VbRails.IsRail(ahead) && !VbRails.IsRail(ahead + Vector3Int.down))
            {
                now = middle + out1 * Mathf.Max(0f, Mathf.Min(Vector3.Dot(on - middle, out1), 0.01f));
                speed = Vector3.zero;
            }

            // Slower by what it rolls on with, and by a hill it comes up
            speed = Slow(cart, speed);
            Vector3Int next = new Vector3Int(Mathf.FloorToInt(now.x), cell.y, Mathf.FloorToInt(now.z));
            bool leaves = next != cell;
            if (leaves && ahead.y > cell.y && next.x == ahead.x && next.z == ahead.z)
                next.y++;
            if (leaves && !VbRails.IsRail(next) && VbRails.IsRail(next + Vector3Int.down))
                next += Vector3Int.down;
            now.y = VbRails.IsRail(next) ? next.y + VbRails.Rise(VbRails.Shape(VbWorld.Get(next)), now.x - next.x, now.z - next.z) : next.y + 0.0625f;
            float fast = speed.magnitude, hill = (on.y - now.y) * 0.05f;
            if (fast > 0f)
                speed *= Mathf.Max(0f, fast + hill) / fast;
            if (leaves)
                speed = new Vector3(next.x - cell.x, 0f, next.z - cell.z) * speed.magnitude;
            if (boosts)
            {
                fast = speed.magnitude;
                if (fast > 0.01f)
                    speed += speed / fast * 0.06f;
                else if (shape < 2)
                    speed = VbWorld.Solid(cell + a) ? (Vector3)b * 0.02f : VbWorld.Solid(cell + b) ? (Vector3)a * 0.02f : speed;
            }
            if (cart.push != Vector3.zero && speed.sqrMagnitude > 1e-4f)
                cart.push = speed.normalized;
            cart.speed = speed;
            cart.at = now;
            if (speed.sqrMagnitude > 1e-6f)
                Face(cart, Mathf.Atan2(speed.x, speed.z) * Mathf.Rad2Deg);
        }

        // A cart looks the same from both ends, so it never turns around
        private static void Face(VbVehicle cart, float yaw) => cart.yaw = Mathf.Repeat(Mathf.Abs(Mathf.DeltaAngle(cart.yaw, yaw)) > 90f ? yaw + 180f : yaw, 360f);

        private static Vector3 Slow(VbVehicle cart, Vector3 speed)
        {
            switch (cart.kind)
            {
                case VbRideKind.ChestCart:
                    return speed * (0.98f + (15 - (VbWorld.Boxes.TryGetValue(cart.Box, out VbBox box) ? VbRedstone.Fullness(box) : 0)) * 0.001f);
                case VbRideKind.FurnaceCart:
                    return (cart.push != Vector3.zero ? speed * 0.8f + cart.push : speed * 0.98f) * 0.96f;
                default:
                    return speed * (cart.Empty ? 0.96f : 0.997f);
            }
        }

        /// <summary>Falls and slides without rails. True on the ground.</summary>
        private static bool Drop(VbVehicle one)
        {
            one.speed.y -= 0.04f;
            for (int axis = 0; axis < 3; axis += 2)
            {
                if (one.speed[axis] == 0f)
                    continue;
                Vector3 to = one.at;
                to[axis] += one.speed[axis];
                if (Wall(one.Position, to * VbWorld.Cell, one.Half * VbWorld.Cell))
                    one.speed[axis] = 0f;
                else
                    one.at = to;
            }
            // Someone built into it: it stays instead of sinking through everything
            Vector3Int inside = VbWorld.CellAt(one.Position + Vector3.up * 0.15f);
            if (VbWorld.BlockAt(inside) is VbBlock block && block.Solid && one.at.y + 0.3f < inside.y + block.high)
            {
                one.speed.y = 0f;
                return true;
            }
            float y = one.at.y + one.speed.y;
            if (Floor(one.Position, 0.15f, Mathf.Max(0f, -one.speed.y) * VbWorld.Cell + 0.01f, out float ground) && ground / VbWorld.Cell >= y - 0.02f)
            {
                one.at.y = ground / VbWorld.Cell;
                one.speed.y = 0f;
                return true;
            }
            // The map may not be there yet, then nothing falls off it
            if (!VbRedstone.MapHere(CellOf(one)))
            {
                one.speed.y = 0f;
                return false;
            }
            one.fell = one.speed.y < 0f ? one.fell - one.speed.y : 0f;
            one.at.y = y;
            return false;
        }

        private static float WaterTop(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            if (VbWorld.Block(value) != VbData.Water)
                return 0f;
            if (VbWorld.Block(VbWorld.Get(cell + Vector3Int.up)) == VbData.Water)
                return 1f + WaterTop(cell + Vector3Int.up);
            int far = VbWorld.Meta(value);
            return far == 7 ? 1f : (8 - far) / 9f;
        }

        private static void Sail(VbVehicle boat)
        {
            float top = float.MinValue;
            for (int i = 0; i < 5; i++)
            {
                Vector3 corner = boat.at + (i == 0 ? Vector3.zero : new Vector3((i & 1) == 0 ? -0.6f : 0.6f, 0f, i < 3 ? -0.6f : 0.6f));
                for (int up = 0; up < 2; up++)
                {
                    Vector3Int cell = Vector3Int.FloorToInt(corner) + Vector3Int.up * up;
                    float high = WaterTop(cell);
                    if (high > 0f)
                        top = Mathf.Max(top, cell.y + high);
                }
            }
            bool swims = top > boat.at.y;
            // Drop takes the 0.04 away again
            if (swims)
                boat.speed.y = (boat.speed.y - 0.04f + (top - boat.at.y) / 0.5625f * 0.06153846f) * 0.75f + 0.04f;
            bool ground = Drop(boat);
            float drag = swims || !ground ? 0.9f : boat.Empty ? 0.6f : 0.3f;
            boat.speed = new Vector3(boat.speed.x * drag, boat.speed.y, boat.speed.z * drag);
            boat.turning *= drag;
            if (swims)
                boat.fell = 0f;
            float side = Mathf.Clamp(boat.steer.x, -1f, 1f), gas = Mathf.Clamp(boat.steer.y, -1f, 1f);
            boat.turning += side;
            boat.yaw = Mathf.Repeat(boat.yaw + boat.turning, 360f);
            float pull = gas > 0f ? gas * 0.04f : gas * 0.005f;
            if (side != 0f && gas == 0f)
                pull += 0.005f;
            boat.speed += new Vector3(Mathf.Sin(boat.yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(boat.yaw * Mathf.Deg2Rad)) * pull;
            boat.left = side > 0f || gas > 0f;
            boat.right = side < 0f || gas > 0f;
        }

        private static bool CellFloor(Vector3 at, float up, float down, out float y)
        {
            y = 0f;
            Vector3Int cell = VbWorld.CellAt(at + Vector3.up * up);
            for (int last = Mathf.FloorToInt((at.y - down) / VbWorld.Cell); cell.y >= last; cell.y--)
                if (VbWorld.Solid(cell))
                {
                    y = (cell.y + (VbWorld.BlockAt(cell)?.high ?? 1f)) * VbWorld.Cell;
                    return y >= at.y - down && y <= at.y + up;
                }
            return false;
        }

        private static bool CellWall(Vector3 from, Vector3 to, float half) => VbWorld.Solid(VbWorld.CellAt(to + (to - from).normalized * half + Vector3.up * 0.16f));
        #endregion

        #region Hearing from the host
        /// <summary>The places that come now are from this player, at this tick of theirs. False when they are older than what is known.</summary>
        internal static bool Follow(int actor, ushort tick = 0)
        {
            if (source != actor)
            {
                source = actor;
                foreach (VbVehicle one in All)
                    one.Forget();
                Stamp = actor == 0 ? VbWorld.Now : tick;
                return true;
            }
            short ahead = (short)(tick - (ushort)Stamp);
            if (ahead < 0)
                return false;
            Stamp += ahead;
            return true;
        }

        internal static void Apply(VbRideState state, float now)
        {
            VbVehicle one = Find(state.id);
            if (one != null && one.kind != state.kind)
            {
                All.Remove(one);
                one = null;
            }
            if (one == null)
            {
                if (All.Count >= Most)
                    return;
                All.Add(one = new VbVehicle(state.id, state.kind, state.position, state.facing));
                lastId = Math.Max(lastId, state.id);
            }
            one.speed = default;
            one.at = state.position / VbWorld.Cell;
            one.yaw = state.facing;
            one.harm = state.harm;
            one.left = state.left;
            one.right = state.right;
            one.lit = state.lit;
            if (one.riders.Length > 0)
                one.riders[0] = state.first == 0 ? -1 : state.first;
            if (one.riders.Length > 1)
                one.riders[1] = state.second == 0 ? -1 : state.second;
            one.heardAt = now;
            one.Mark(Stamp);
        }

        internal static void ApplyGone(ushort id) => Lose(one => one.id == id);
        internal static void Tidy(float now) => Lose(one => now > one.heardAt + Silence);

        private static void Lose(Predicate<VbVehicle> which)
        {
            foreach (VbVehicle one in All.FindAll(which))
            {
                All.Remove(one);
                VbWorld.Boxes.Remove(one.Box);
            }
        }
        #endregion

        #region The save
        public static void Write(BinaryWriter to)
        {
            to.Write((byte)All.Count);
            foreach (VbVehicle one in All)
            {
                VbRideState state = one.State;
                state.first = state.second = 0;
                state.Write(to);
                to.Write((ushort)one.fuel);
                to.Write(one.push.x);
                to.Write(one.push.z);
            }
        }

        public static List<VbVehicle> Read(BinaryReader from)
        {
            int count = from.ReadByte();
            List<VbVehicle> read = new List<VbVehicle>();
            if (count > Most)
                throw new InvalidDataException("vehicles");
            for (int i = 0; i < count; i++)
            {
                VbRideState state = VbRideState.Read(from);
                VbVehicle one = new VbVehicle(state.id, state.kind, state.position, state.facing) { fuel = from.ReadUInt16(), push = new Vector3(from.ReadSingle(), 0f, from.ReadSingle()), fuse = state.lit && state.kind == VbRideKind.TntCart ? Fuse : -1 };
                if (!(one.push.sqrMagnitude <= 1.1f) || read.Exists(other => other.id == one.id))
                    throw new InvalidDataException("vehicle");
                read.Add(one);
            }
            return read;
        }

        /// <summary>Puts those of a save into the world that just opened.</summary>
        public static void Open(List<VbVehicle> read)
        {
            All.AddRange(read);
            foreach (VbVehicle one in read)
                lastId = Math.Max(lastId, one.id);
        }
        #endregion
    }
}
