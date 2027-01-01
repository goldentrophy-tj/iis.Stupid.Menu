/*
 * ii's Stupid Menu  Modules/Classes/VoxelBlocks/VbMobs.cs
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
    /// <summary>The order is in packets. Thorn, Seed and Spike are what some of them throw or grow, and travel the same way.</summary>
    public enum VbMobKind : byte { Mossback, Tuftling, Snout, Hollow, Thornspitter, Fumecap, Skitter, Wisp, Rootmother, GaleRay, Thorn, Seed, Spike }
    public enum VbMobPose : byte { Calm, Windup, Strike, Climb, Rooted, Dig, Hide, Swell, Feed, Open, Sweep, Tired, Dying }
    public enum VbMobSide : byte { Passive, Hostile, Boss, Thing }

    public sealed class VbMobSort
    {
        public string name;
        public VbMobSide side;
        public float health, speed, radius, height, damage, step = 0.6f, weight = 1f;

        public static readonly VbMobSort[] All =
        {
            new VbMobSort { name = "Mossback", side = VbMobSide.Passive, health = 16f, speed = 0.55f, radius = 0.5f, height = 0.85f, weight = 3f },
            new VbMobSort { name = "Tuftling", side = VbMobSide.Passive, health = 4f, speed = 1.3f, radius = 0.25f, height = 0.45f, step = 1.1f, weight = 0.6f },
            new VbMobSort { name = "Snout", side = VbMobSide.Passive, health = 9f, speed = 0.9f, radius = 0.35f, height = 0.5f },
            new VbMobSort { name = "Hollow", side = VbMobSide.Hostile, health = 18f, speed = 2.1f, radius = 0.35f, height = 1.45f, damage = 3f },
            new VbMobSort { name = "Thornspitter", side = VbMobSide.Hostile, health = 13f, speed = 1.1f, radius = 0.4f, height = 1f, damage = 2f, weight = 2f },
            new VbMobSort { name = "Fumecap", side = VbMobSide.Hostile, health = 10f, speed = 1.9f, radius = 0.4f, height = 0.95f, damage = 10f },
            new VbMobSort { name = "Skitter", side = VbMobSide.Hostile, health = 8f, speed = 2.7f, radius = 0.4f, height = 0.4f, damage = 2f },
            new VbMobSort { name = "Wisp", side = VbMobSide.Hostile, health = 6f, speed = 3f, radius = 0.35f, height = 0.8f, damage = 1f, weight = 0.5f },
            new VbMobSort { name = "Rootmother", side = VbMobSide.Boss, health = 260f, radius = 1.6f, height = 4f, damage = 5f, weight = 1000f },
            new VbMobSort { name = "Gale Ray", side = VbMobSide.Boss, health = 200f, speed = 7f, radius = 1.4f, height = 1f, damage = 5f, weight = 1000f },
            new VbMobSort { name = "Thorn", side = VbMobSide.Thing, damage = 2f, radius = 0.05f, height = 0.1f },
            new VbMobSort { name = "Seed", side = VbMobSide.Thing, damage = 6f, radius = 0.2f, height = 0.4f },
            new VbMobSort { name = "Spike", side = VbMobSide.Thing, damage = 5f, radius = 0.6f, height = 1.8f }
        };
    }

    /// <summary>What everybody else gets to know about a creature, 12 bytes.</summary>
    public struct VbMobState
    {
        public const int Size = 12;
        private const float Fine = 16f;
        public ushort id;
        public VbMobKind kind;
        public VbMobPose pose;
        /// <summary>0 when it is dying, 255 when it is not hurt.</summary>
        public byte health;
        public Vector3 position;
        public float facing;

        public void Write(BinaryWriter to)
        {
            to.Write(id);
            to.Write((byte)((int)kind | (int)pose << 4));
            to.Write(health);
            to.Write(Pack(position.x));
            to.Write(Pack(position.y));
            to.Write(Pack(position.z));
            to.Write((ushort)Mathf.RoundToInt(Mathf.Repeat(facing, 360f) / 360f * 65536f));
        }

        private static short Pack(float value) => (short)Mathf.Clamp(Mathf.RoundToInt(value * Fine), -32767, 32767);

        /// <summary>Throws InvalidDataException or EndOfStreamException when it is broken.</summary>
        public static VbMobState Read(BinaryReader from)
        {
            VbMobState state = new VbMobState { id = from.ReadUInt16() };
            byte what = from.ReadByte();
            state.kind = (VbMobKind)(what & 15);
            state.pose = (VbMobPose)(what >> 4);
            state.health = from.ReadByte();
            state.position = new Vector3(from.ReadInt16(), from.ReadInt16(), from.ReadInt16()) / Fine;
            state.facing = from.ReadUInt16() * (360f / 65536f);
            if (!state.Valid)
                throw new InvalidDataException("mob");
            return state;
        }

        public bool Valid => id != 0 && kind <= VbMobKind.Spike && pose <= VbMobPose.Dying && VbMobs.Fine(position) && VbMobs.Fine(facing)
            && VbWorld.InReach(VbWorld.CellAt(position)) && pose == VbMobPose.Dying == (health == 0);
    }

    /// <summary>A player that creatures can go after.</summary>
    public struct VbTarget
    {
        public int actor;
        public Vector3 head;
        /// <summary>Creatures live near them but leave them alone.</summary>
        public bool creative;
        public VbTarget(int actor, Vector3 head, bool creative = false)
        {
            this.actor = actor;
            this.head = head;
            this.creative = creative;
        }
    }

    public sealed partial class VbMob
    {
        public readonly ushort Id;
        public readonly VbMobKind Kind;
        public readonly VbMobSort Sort;
        public float Health { get; internal set; }
        public Vector3 Position { get; internal set; }
        public float Facing { get; internal set; }
        public VbMobPose Pose { get; internal set; }
        public bool Gone { get; internal set; }
        public bool Dying => Pose == VbMobPose.Dying;
        public Vector3 Center => Position + Vector3.up * (Sort.height * 0.5f);
        public Vector3 Forward => new Vector3(Mathf.Sin(Facing * Mathf.Deg2Rad), 0f, Mathf.Cos(Facing * Mathf.Deg2Rad));
        public float Health01 => Sort.health <= 0f ? 1f : Mathf.Clamp01(Health / Sort.health);

        internal VbMob(ushort id, VbMobKind kind, Vector3 at, float facing)
        {
            Id = id;
            Kind = kind;
            Sort = VbMobSort.All[(int)kind];
            Health = Sort.health;
            Position = home = goal = from = to = at;
            Facing = fromFacing = toFacing = facing;
            bornAt = poseAt = heardAt = VbMobs.Now;
            thinkAt = VbMobs.Now + (id & 7) * 0.06f;
        }

        public VbMobState State => new VbMobState
        {
            id = Id, kind = Kind, pose = Pose, position = Position, facing = Facing,
            health = Dying ? (byte)0 : (byte)Mathf.Clamp(Mathf.CeilToInt(Health01 * 255f), 1, 255)
        };

        #region What you see
        private Vector3 from, to;
        private float fromFacing, toFacing, shownAt, gap = VbMobs.Step, flashUntil, drawnSpeed;
        private VbMobPose drawnPose;
        private float drawnPoseAt;
        internal float heardAt;
        private VbMobModel model;

        /// <summary>A new place to glide to from where it is drawn now.</summary>
        internal void Glide(float seconds)
        {
            float t = Mathf.Clamp01((VbMobs.Clock - shownAt) / gap);
            from = Vector3.Lerp(from, to, t);
            fromFacing = Mathf.LerpAngle(fromFacing, toFacing, t);
            to = Position;
            toFacing = Facing;
            if ((to - from).sqrMagnitude > 16f)
                from = to;
            shownAt = VbMobs.Clock;
            gap = Mathf.Clamp(seconds, 0.05f, 0.35f);
        }

        internal void Draw(float delta)
        {
            if (model == null)
            {
                model = VbMobModels.Take(Kind);
                drawnPose = Pose;
                drawnPoseAt = VbMobs.Clock;
            }
            float t = Mathf.Clamp01((VbMobs.Clock - shownAt) / gap);
            Vector3 at = Vector3.Lerp(from, to, t), way = (to - from) / gap;
            if (drawnPose != Pose)
            {
                drawnPose = Pose;
                drawnPoseAt = VbMobs.Clock;
            }
            drawnSpeed = Mathf.Lerp(drawnSpeed, t < 1f ? new Vector2(way.x, way.z).magnitude : 0f, 1f - Mathf.Exp(-10f * delta));
            model.Draw(at, Mathf.LerpAngle(fromFacing, toFacing, t), way, drawnSpeed, drawnPose, VbMobs.Clock - drawnPoseAt, Health01, VbMobs.Clock < flashUntil, delta, VbMobs.Clock + Id * 1.7f);
        }

        /// <summary>The sounds and the flash, the same for the host and for everyone who only hears of it.</summary>
        internal void React(VbMobPose before, float healthBefore)
        {
            if (Sort.side != VbMobSide.Thing && Health < healthBefore - 0.01f && !Dying)
            {
                flashUntil = VbMobs.Clock + 0.15f;
                VbSounds.Play("mob_hurt", Center, 0.8f);
            }
            if (before == Pose)
                return;
            bool boss = Sort.side == VbMobSide.Boss;
            switch (Pose)
            {
                case VbMobPose.Dying:
                    if (Kind == VbMobKind.Thorn)
                        VbSounds.Play("break_wood", Position, 0.25f);
                    else if (Sort.side != VbMobSide.Thing)
                        VbSounds.Play(boss ? "boss_roar" : "mob_die", Center);
                    break;
                case VbMobPose.Swell:
                    VbSounds.Play("fuse", Center, 0.8f);
                    break;
                case VbMobPose.Strike:
                    VbSounds.Play(Kind == VbMobKind.Spike ? "break_wood" : "swing", Center, 0.7f);
                    break;
                case VbMobPose.Dig:
                    VbSounds.Play("dig_soft", Position, 0.5f);
                    break;
                case VbMobPose.Feed:
                    VbSounds.Play("eat", Center, 0.5f);
                    break;
                case VbMobPose.Open:
                case VbMobPose.Sweep:
                    VbSounds.Play("boss_roar", Center, 0.8f);
                    break;
                case VbMobPose.Windup:
                    if (boss)
                        VbSounds.Play("boss_roar", Center, 0.5f);
                    break;
            }
        }

        internal void Hide()
        {
            if (model != null)
                VbMobModels.Give(model);
            model = null;
        }
        #endregion
    }

    /// <summary>The creatures of VoxelBlocks. The host runs them ten times a second, everyone else only shows what it says.</summary>
    public static class VbMobs
    {
        public const float Step = 0.1f;
        public const int MostClient = 96, MostThings = 40;
        private const int HostileCap = 12, PassiveCap = 9;
        private const float Silence = 6f;

        public static readonly List<VbMob> All = new List<VbMob>();
        public static readonly List<VbTarget> Targets = new List<VbTarget>();
        public static bool NaturalSpawns = true;
        /// <summary>The most creatures at once, bosses too.</summary>
        public static int Limit = 24;
        public static bool Night { get; internal set; }

        /// <summary>Host only: a creature hurt this player. Whoever listens tells that player, or hurts you when the actor is VbWorld.Me().</summary>
        public static event Action<int, float, string, Vector3> HurtPlayer;
        /// <summary>1 hurt, 2 killed, 3 burst.</summary>
        public static event Action<VbMob, byte> Struck;
        /// <summary>Host only: adds everyone else who plays to the list. Set by the networking.</summary>
        public static Action<List<VbTarget>> OtherPlayers;

        internal delegate bool Probe(Vector3 from, Vector3 way, float length, float radius, out Vector3 point, out Vector3 normal);
        /// <summary>Looks at the map. The test program puts its own ground here.</summary>
        internal static Probe Map = PhysicsMap;
        internal static System.Random Dice = new System.Random();
        internal static float Now, Clock;

        private static readonly HashSet<Vector3Int> lamps = new HashSet<Vector3Int>();
        private static float spare, nextSpawn, nextLook;
        private static ushort lastId;
        private static int mask;
        private static bool on, bossShown;

        #region On and off
        public static void Enable()
        {
            if (on)
                return;
            on = true;
            VbWorld.MobHit = Hit;
            VbWorld.MobSpawn = SpawnFor;
            VbWorld.Changed += OnChanged;
            VbWorld.Cleared += OnCleared;
            VbWorld.Exploded += OnExploded;
            foreach (VbChunk chunk in VbWorld.Chunks.Values)
                for (int i = 0; i < VbChunk.Cells; i++)
                    if (Light(chunk.cells[i]) > 0)
                        lamps.Add(chunk.CellOf(i));
            spare = nextLook = 0f;
        }

        public static void Disable()
        {
            if (!on)
                return;
            on = false;
            Clear();
            VbWorld.MobHit = VbWorld.MobSpawn = (_, __) => false;
            VbWorld.Changed -= OnChanged;
            VbWorld.Cleared -= OnCleared;
            VbWorld.Exploded -= OnExploded;
            lamps.Clear();
            Targets.Clear();
            VbMobModels.Free();
        }

        public static void Clear()
        {
            foreach (VbMob mob in All)
                mob.Hide();
            All.Clear();
            ShowBoss(null);
        }

        private static byte Light(ushort value) => value == 0 ? (byte)0 : VbData.Blocks[VbWorld.Block(value)].light;
        private static void OnCleared() => lamps.Clear();

        private static void OnChanged(Vector3Int cell, ushort before, ushort now)
        {
            if (Light(now) > 0)
                lamps.Add(cell);
            else if (Light(before) > 0)
                lamps.Remove(cell);
        }

        private static void OnExploded(Vector3 center, float reach, float damage)
        {
            if (!VbWorld.Hosting)
                return;
            float far = reach * VbWorld.Cell * 1.6f;
            foreach (VbMob mob in All)
            {
                Vector3 way = mob.Center - center;
                float near = 1f - Mathf.Max(0f, way.magnitude - mob.Sort.radius) / far;
                if (near > 0f)
                    mob.Hurt(damage * near, way.normalized * (6f * near) + Vector3.up * (3f * near), null);
            }
        }
        #endregion

        #region Every frame
        public static void Update()
        {
            if (!on)
                return;
            float delta = Mathf.Min(Time.deltaTime, 0.3f);
            Clock += delta;
            mask = ToyPlayer.MapMask;
            if (Clock >= nextLook)
            {
                nextLook = Clock + 2f;
                Night = ToyPlayer.TimeOfDay(out bool _).IndexOf("night", StringComparison.OrdinalIgnoreCase) >= 0;
                VbMobModels.Light(Night ? 0.62f : 1f);
            }
            spare = Mathf.Min(spare + delta, Step * 3f);
            while (spare >= Step)
            {
                spare -= Step;
                if (VbWorld.Hosting)
                    Tick(Step);
                else
                    Listen(Step);
            }
            VbMob boss = null;
            for (int i = All.Count - 1; i >= 0; i--)
            {
                VbMob mob = All[i];
                mob.Draw(delta);
                if (mob.Sort.side == VbMobSide.Boss && (mob.Position - ToyPlayer.Head).sqrMagnitude < 60f * 60f)
                    boss = mob;
            }
            ShowBoss(boss);
        }

        private static void ShowBoss(VbMob boss)
        {
            if (boss != null)
                VbHud.Boss(boss.Sort.name, boss.Dying ? 0f : boss.Health01);
            else if (bossShown)
                VbHud.Boss("", -1f);
            bossShown = boss != null;
        }

        /// <summary>The host's turn.</summary>
        internal static void Tick(float seconds)
        {
            Now += seconds;
            Targets.Clear();
            AddMe();
            OtherPlayers?.Invoke(Targets);
            // What is born during this waits for the next turn
            for (int i = All.Count - 1; i >= 0; i--)
            {
                VbMob mob = All[i];
                mob.Tick(seconds);
                mob.Glide(seconds);
                if (mob.Gone)
                    Remove(i);
            }
            if (NaturalSpawns && Now >= nextSpawn)
            {
                nextSpawn = Now + 1.5f;
                TrySpawn();
            }
        }

        internal static Action AddMe = () =>
        {
            if (ToyPlayer.Ready && VbPlayer.Alive)
                Targets.Add(new VbTarget(VbWorld.Me(), ToyPlayer.Head, VbPlayer.Creative));
        };

        private static void Remove(int index)
        {
            All[index].Hide();
            All.RemoveAt(index);
        }

        private static void Listen(float seconds)
        {
            Now += seconds;
            for (int i = All.Count - 1; i >= 0; i--)
                if (Now > All[i].heardAt + (All[i].Dying ? VbMob.DyingTime : Silence))
                    Remove(i);
        }

        /// <summary>Clients: what the host says about a creature. Needs to come at least every 6 seconds, or the creature leaves.</summary>
        public static void Apply(VbMobState state)
        {
            if (!on || VbWorld.Hosting || !state.Valid)
                return;
            int index = IndexOf(state.id);
            if (index >= 0 && All[index].Kind != state.kind)
            {
                Remove(index);
                index = -1;
            }
            if (index < 0)
            {
                if (All.Count >= MostClient || state.pose == VbMobPose.Dying)
                    return;
                All.Add(new VbMob(state.id, state.kind, state.position, state.facing) { Pose = state.pose, Health = state.health / 255f * VbMobSort.All[(int)state.kind].health });
                lastId = Math.Max(lastId, state.id);
                return;
            }
            VbMob mob = All[index];
            if (mob.Dying)
                return;
            VbMobPose before = mob.Pose;
            float health = mob.Health, since = Now - mob.heardAt;
            mob.Pose = state.pose;
            mob.Position = state.position;
            mob.Facing = state.facing;
            mob.Health = state.health / 255f * mob.Sort.health;
            mob.heardAt = Now;
            mob.Glide(since <= 0f ? Step : since);
            mob.React(before, health);
        }
        #endregion

        #region Asking for things
        public static VbMob Find(int id)
        {
            int index = IndexOf(id);
            return index < 0 ? null : All[index];
        }

        private static int IndexOf(int id)
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i].Id == id)
                    return i;
            return -1;
        }

        /// <summary>The first living creature on a line, for swinging and aiming.</summary>
        public static VbMob Aim(Vector3 from, Vector3 way, float reach, float extra, out float distance)
        {
            VbMob best = null;
            distance = reach;
            foreach (VbMob mob in All)
            {
                if (mob.Dying || mob.Sort.side == VbMobSide.Thing)
                    continue;
                float half = Mathf.Max(0f, mob.Sort.height * 0.5f - mob.Sort.radius), along = Mathf.Clamp(Vector3.Dot(mob.Center - from, way), 0f, distance);
                Vector3 off = from + way * along - mob.Center;
                off.y -= Mathf.Clamp(off.y, -half, half);
                float touch = mob.Sort.radius + extra;
                if (off.sqrMagnitude > touch * touch)
                    continue;
                distance = Mathf.Max(0f, along - Mathf.Sqrt(touch * touch - off.sqrMagnitude));
                best = mob;
            }
            return best;
        }

        public static VbMob Spawn(VbMobKind kind, Vector3 at) => Spawn(kind, at, Roll(0f, 360f));

        internal static VbMob Spawn(VbMobKind kind, Vector3 at, float facing)
        {
            if (!VbWorld.Hosting || kind > VbMobKind.Spike || !Fine(at) || !VbWorld.InReach(VbWorld.CellAt(at)))
                return null;
            VbMobSide side = VbMobSort.All[(int)kind].side;
            if (side == VbMobSide.Thing ? Count(side) >= MostThings : All.Count - Count(VbMobSide.Thing) >= Limit || side == VbMobSide.Boss && Count(side) > 0)
                return null;
            do
                lastId++;
            while (lastId == 0 || IndexOf(lastId) >= 0);
            VbMob mob = new VbMob(lastId, kind, at, facing);
            All.Add(mob);
            return mob;
        }

        private static bool SpawnFor(VbAction action, int actor) =>
            action.id >= 0 && action.id <= (int)VbMobKind.GaleRay && Spawn((VbMobKind)action.id, action.point) != null;

        /// <summary>Id is the creature, amount the damage and push which way it is knocked.</summary>
        public static bool Hit(VbAction action, int actor)
        {
            VbMob mob = Find(action.id);
            if (mob == null || mob.Sort.side == VbMobSide.Thing || !Fine(action.push) || !Fine(action.amount) || action.amount <= 0f)
                return false;
            return mob.Hurt(Mathf.Min(action.amount, 40f), Vector3.ClampMagnitude(action.push, 12f), actor);
        }

        internal static void Bite(int actor, float damage, string cause, Vector3 push) => HurtPlayer?.Invoke(actor, damage, cause, push);
        internal static void Tell(VbMob mob, byte what) => Struck?.Invoke(mob, what);

        internal static int Count(VbMobSide side)
        {
            int count = 0;
            foreach (VbMob mob in All)
                if (mob.Sort.side == side)
                    count++;
            return count;
        }

        internal static int Count(VbMobKind kind)
        {
            int count = 0;
            foreach (VbMob mob in All)
                if (mob.Kind == kind && !mob.Dying)
                    count++;
            return count;
        }

        internal static bool Fine(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        internal static bool Fine(Vector3 value) => Fine(value.x) && Fine(value.y) && Fine(value.z);
        internal static float Roll(float from, float to) => from + (float)Dice.NextDouble() * (to - from);
        internal static bool Chance(float chance) => Dice.NextDouble() < chance;
        #endregion

        #region The ground
        private static bool PhysicsMap(Vector3 from, Vector3 way, float length, float radius, out Vector3 point, out Vector3 normal)
        {
            bool touched = radius > 0f
                ? Physics.SphereCast(from, radius, way, out RaycastHit hit, length, mask, QueryTriggerInteraction.Ignore)
                : Physics.Raycast(from, way, out hit, length, mask, QueryTriggerInteraction.Ignore);
            point = hit.point;
            normal = hit.normal;
            return touched;
        }

        /// <summary>True when a block is in the way of a body here. Open doors are not.</summary>
        internal static bool Full(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            VbBlock block = VbData.Blocks[VbWorld.Block(value)];
            return block != null && block.Solid && (block.shape != VbShape.Door || (VbWorld.Meta(value) & 4) == 0);
        }

        /// <summary>The highest ground between up above and down below this point.</summary>
        internal static bool Floor(Vector3 at, float up, float down, out float y)
        {
            y = float.MinValue;
            Vector3 top = at + Vector3.up * up;
            Vector3Int cell = VbWorld.CellAt(top);
            if (Full(cell) && top.y < Top(cell))
                return false;
            for (int last = Mathf.FloorToInt((at.y - down) / VbWorld.Cell); cell.y >= last; cell.y--)
                if (Full(cell))
                {
                    float there = Top(cell);
                    if (there >= at.y - down && there <= top.y)
                        y = there;
                    break;
                }
            if (Map(top, Vector3.down, up + down, 0f, out Vector3 point, out Vector3 normal) && normal.y > 0.5f && point.y > y)
                y = point.y;
            return y > float.MinValue;
        }

        private static float Top(Vector3Int cell) => (cell.y + (VbWorld.BlockAt(cell).shape == VbShape.Slab ? 0.5f : 1f)) * VbWorld.Cell;

        /// <summary>If a body of this size fits with its feet here.</summary>
        internal static bool Fits(Vector3 feet, float height)
        {
            Vector3Int cell = VbWorld.CellAt(feet + Vector3.up * 0.3f);
            for (int last = Mathf.FloorToInt((feet.y + Mathf.Max(0.35f, height - 0.1f)) / VbWorld.Cell); cell.y <= last; cell.y++)
                if (Full(cell))
                    return false;
            return true;
        }

        internal static bool Sees(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            float length = way.magnitude;
            if (length < 0.01f)
                return true;
            way /= length;
            for (float at = 0.25f; at < length; at += 0.25f)
                if (Full(VbWorld.CellAt(from + way * at)) && VbWorld.BlockAt(VbWorld.CellAt(from + way * at)).id != VbData.Glass)
                    return false;
            return !Map(from, way, length, 0f, out _, out _);
        }

        /// <summary>True when something is over this point, so it is no open sky.</summary>
        internal static bool Covered(Vector3 at)
        {
            Vector3Int cell = VbWorld.CellAt(at);
            for (int i = 0; i < 24; i++)
                if (Full(cell += Vector3Int.up))
                    return true;
            return Map(at, Vector3.up, 30f, 0f, out _, out _);
        }

        /// <summary>How bright the lamps make it here, 0 to 14.</summary>
        internal static float LampLight(Vector3 at)
        {
            float best = 0f;
            foreach (Vector3Int lamp in lamps)
                best = Mathf.Max(best, Light(VbWorld.Get(lamp)) - Vector3.Distance(VbWorld.Middle(lamp), at) / VbWorld.Cell);
            return best;
        }

        internal static bool NearTorch(Vector3 at, float reach, out Vector3Int torch)
        {
            float best = reach * reach;
            torch = default;
            bool found = false;
            foreach (Vector3Int lamp in lamps)
            {
                float far = (VbWorld.Middle(lamp) - at).sqrMagnitude;
                if (far >= best || VbWorld.Block(VbWorld.Get(lamp)) != VbData.Torch)
                    continue;
                best = far;
                torch = lamp;
                found = true;
            }
            return found;
        }

        internal static float NearestPlayer(Vector3 at)
        {
            float best = float.MaxValue;
            foreach (VbTarget target in Targets)
                best = Mathf.Min(best, Vector3.Distance(target.head, at));
            return best;
        }
        #endregion

        #region Appearing on their own
        private static void TrySpawn()
        {
            if (Targets.Count == 0)
                return;
            int hostile = Count(VbMobSide.Hostile), passive = Count(VbMobSide.Passive);
            if (hostile + passive >= Limit)
                return;
            for (int i = 0; i < 4; i++)
            {
                float angle = Roll(0f, Mathf.PI * 2f), far = Roll(10f, 26f);
                Vector3 at = Targets[Dice.Next(Targets.Count)].head + new Vector3(Mathf.Sin(angle) * far, Roll(-3f, 5f), Mathf.Cos(angle) * far);
                if (!Floor(at, 0f, 14f, out float y))
                    continue;
                at.y = y;
                if (NearestPlayer(at) < 9f || !Fits(at, 1.45f) || !VbWorld.Open(VbWorld.Get(VbWorld.CellAt(at + Vector3.up * 0.1f))) || VbWorld.Get(VbWorld.CellAt(at + Vector3.up * 0.1f)) != 0)
                    continue;
                bool covered = Covered(at + Vector3.up * 1.5f);
                VbMobKind kind = PickKind(Night, covered, LampLight(at), hostile < HostileCap, passive < PassiveCap, (float)Dice.NextDouble(), (float)Dice.NextDouble());
                if (kind == VbMobKind.Spike)
                    continue;
                Spawn(kind, at);
                return;
            }
        }

        /// <summary>Hostile ones want the dark: night or a roof, and no lamp near. Spike stands for nothing.</summary>
        internal static VbMobKind PickKind(bool night, bool covered, float lamp, bool hostile, bool passive, float luck, float which)
        {
            if ((night || covered) && lamp < 4f && hostile && luck < 0.7f)
                return which < 0.32f ? VbMobKind.Hollow : which < 0.54f ? VbMobKind.Skitter : which < 0.71f ? VbMobKind.Fumecap : which < 0.87f ? VbMobKind.Thornspitter : VbMobKind.Wisp;
            if (passive && luck > (covered ? 0.9f : night ? 0.85f : 0.55f))
                return which < 0.45f ? VbMobKind.Tuftling : which < 0.75f ? VbMobKind.Snout : VbMobKind.Mossback;
            return VbMobKind.Spike;
        }
        #endregion
    }

    public sealed partial class VbMob
    {
        internal const float DyingTime = 1f;
        private static readonly float[] turns = { 0f, 35f, -35f, 70f, -70f, 110f, -110f, 165f }, turnsKept = { 0f, 35f, 70f, 110f, 145f, -35f, -70f, -110f };

        private Vector3 home, goal, knock, velocity, detour, scare;
        private VbTarget target;
        private bool hunting, grounded, stuckToWall;
        private float bornAt, poseAt, thinkAt, seenAt = -99f, nextAct, until, fall, safeUntil, detourUntil, detourFor = 0.6f, restUntil, burnAt, scaredUntil, flatAway, lostAt;
        private int side = 1, step, left;
        private byte stage;

        private float PoseTime => VbMobs.Now - poseAt;
        internal bool Flies => Kind == VbMobKind.Wisp || Kind == VbMobKind.GaleRay;
        /// <summary>Bosses get angrier: 0, 1 or 2.</summary>
        public int Phase => Health01 > 0.66f ? 0 : Health01 > 0.33f ? 1 : 2;

        private void SetPose(VbMobPose pose)
        {
            if (Pose == pose || Dying)
                return;
            VbMobPose before = Pose;
            Pose = pose;
            poseAt = VbMobs.Now;
            React(before, Health);
        }

        #region Getting hurt
        internal static float Taken(VbMobKind kind, VbMobPose pose)
        {
            switch (kind)
            {
                case VbMobKind.Mossback:
                    return pose == VbMobPose.Hide ? 0.25f : 1f;
                case VbMobKind.Rootmother:
                    return pose == VbMobPose.Open ? 1f : 0.1f;
                case VbMobKind.GaleRay:
                    return pose == VbMobPose.Tired ? 1f : 0.5f;
                default:
                    return 1f;
            }
        }

        /// <summary>No actor for falls, fire and explosions, which also ignore the short time it is safe after a hit.</summary>
        internal bool Hurt(float damage, Vector3 push, int? actor)
        {
            if (Dying || Gone || Sort.side == VbMobSide.Thing || damage <= 0f || actor != null && VbMobs.Now < safeUntil)
                return false;
            float before = Health;
            Health -= damage * Taken(Kind, Pose);
            if (actor != null)
                safeUntil = VbMobs.Now + 0.2f;
            knock += new Vector3(push.x, 0f, push.z) / Sort.weight;
            if (!Flies && Sort.weight < 100f && push.y > 0f)
                fall = Mathf.Min(fall, -Mathf.Min(push.y, 6f) / Sort.weight);
            if (Flies && Sort.weight < 100f)
                velocity += push / Sort.weight;
            if (Health <= 0f)
            {
                Die(true);
                return true;
            }
            React(Pose, before);
            VbMobs.Tell(this, 1);
            scare = Position - push;
            foreach (VbTarget one in VbMobs.Targets)
                if (one.actor == actor)
                {
                    scare = one.head;
                    if (Sort.side == VbMobSide.Hostile && !one.creative)
                    {
                        target = one;
                        hunting = true;
                        seenAt = VbMobs.Now;
                    }
                }
            if (Sort.side == VbMobSide.Passive)
            {
                scaredUntil = VbMobs.Now + 6f;
                if (Kind == VbMobKind.Mossback)
                {
                    SetPose(VbMobPose.Hide);
                    until = VbMobs.Now + 3f;
                }
                else
                    SetPose(VbMobPose.Calm);
            }
            return true;
        }

        private void Die(bool loot)
        {
            Health = 0f;
            SetPose(VbMobPose.Dying);
            fall = Mathf.Max(fall, 0f);
            VbMobs.Tell(this, 2);
            if (loot)
                Loot();
        }

        private void Loot()
        {
            switch (Kind)
            {
                case VbMobKind.Mossback:
                    Drop(VbData.Hide, 1, 2);
                    Drop(VbData.RawMeat, 1, 3);
                    break;
                case VbMobKind.Tuftling:
                    Drop(VbData.Tuft, 1, 3);
                    break;
                case VbMobKind.Snout:
                    Drop(VbData.RawMeat, 1, 2);
                    Drop(VbData.Truffle, 0, 1);
                    break;
                case VbMobKind.Hollow:
                    Drop(VbData.Stick, 0, 2);
                    Drop(VbData.Ember, 0, 1);
                    break;
                case VbMobKind.Thornspitter:
                    Drop(VbData.Thorn, 1, 4);
                    break;
                case VbMobKind.Fumecap:
                    Drop(VbData.BlastPowder, 1, 2);
                    break;
                case VbMobKind.Skitter:
                    Drop(VbData.Flint, 0, 2);
                    break;
                case VbMobKind.Wisp:
                    Drop(VbData.Ember, 1, 1 + Mathf.Min(left, 3));
                    break;
                case VbMobKind.Rootmother:
                case VbMobKind.GaleRay:
                    Drop(VbData.AncientHeart, 1, 1);
                    Drop(VbData.Sunstone, 2, 3);
                    break;
            }
        }

        private void Drop(ushort id, int least, int most)
        {
            int count = VbMobs.Dice.Next(least, most + 1);
            if (count > 0)
                VbWorld.AddDrop(new VbStack(id, count), Center + new Vector3(VbMobs.Roll(-0.3f, 0.3f), 0f, VbMobs.Roll(-0.3f, 0.3f)));
        }

        private void Strike(VbTarget who, float damage, float power)
        {
            Vector3 way = who.head - Center;
            way.y = 0f;
            VbMobs.Bite(who.actor, damage, Sort.name, way.normalized * power + Vector3.up * (power * 0.4f));
        }

        private bool Touches(Vector3 head, float reach)
        {
            float up = head.y - Position.y;
            return up > -0.6f && up < Sort.height + 0.8f && Flat(head - Position).magnitude < reach + Sort.radius;
        }

        private static Vector3 Flat(Vector3 way) => new Vector3(way.x, 0f, way.z);
        #endregion

        internal void Tick(float seconds)
        {
            if (Gone)
                return;
            if (Dying)
            {
                if (PoseTime > DyingTime)
                    Gone = true;
                else if (Sort.side != VbMobSide.Thing && Kind != VbMobKind.Rootmother)
                    Settle(seconds);
                return;
            }
            if (Sort.side == VbMobSide.Thing)
            {
                TickThing(seconds);
                return;
            }
            if (VbMobs.Now >= thinkAt)
            {
                thinkAt = VbMobs.Now + 0.5f;
                Look();
                if (Gone)
                    return;
            }
            foreach (VbTarget one in VbMobs.Targets)
                if (hunting && one.actor == target.actor && VbMobs.Now < seenAt + 0.7f)
                    target = one;

            switch (Kind)
            {
                case VbMobKind.Mossback: TickMossback(seconds); break;
                case VbMobKind.Tuftling: TickTuftling(seconds); break;
                case VbMobKind.Snout: TickSnout(seconds); break;
                case VbMobKind.Hollow: TickHollow(seconds); break;
                case VbMobKind.Thornspitter: TickThornspitter(seconds); break;
                case VbMobKind.Fumecap: TickFumecap(seconds); break;
                case VbMobKind.Skitter: TickSkitter(seconds); break;
                case VbMobKind.Wisp: TickWisp(seconds); break;
                case VbMobKind.Rootmother: TickRootmother(seconds); break;
                case VbMobKind.GaleRay: TickGaleRay(seconds); break;
            }
            if (Gone || Dying || Kind == VbMobKind.Rootmother)
                return;
            if (!Flies)
            {
                if (knock.sqrMagnitude > 0.05f)
                    Move(knock * seconds, 4f);
                if (!stuckToWall)
                    Settle(seconds);
            }
            knock *= Mathf.Max(0f, 1f - seconds * 5f);
            Elements(seconds);
        }

        #region Senses
        private void Look()
        {
            bool boss = Sort.side == VbMobSide.Boss;
            float near = float.MaxValue, best = boss ? 50f : hunting ? 24f : 15f;
            bool found = false;
            foreach (VbTarget one in VbMobs.Targets)
            {
                float away = Vector3.Distance(one.head, Position);
                near = Mathf.Min(near, away);
                float score = hunting && one.actor == target.actor ? away * 0.7f : away;
                if (one.creative || Sort.side == VbMobSide.Passive || score >= best || !boss && !VbMobs.Sees(Position + Vector3.up * (Sort.height * 0.85f), one.head))
                    continue;
                best = score;
                target = one;
                found = true;
            }
            if (found)
                seenAt = VbMobs.Now;
            hunting = found || hunting && VbMobs.Now < seenAt + 8f;

            if (VbMobs.Targets.Count == 0)
                return;
            bool stray = Sort.side == VbMobSide.Hostile && !hunting && near > 16f && !VbMobs.Night && VbMobs.Now > bornAt + 20f;
            if (near > (boss ? 90f : 60f) || stray && VbMobs.Chance(0.02f))
                Gone = true;
        }

        private void Elements(float seconds)
        {
            byte around = VbWorld.Block(VbWorld.Get(VbWorld.CellAt(Position + Vector3.up * 0.2f)));
            if (around == VbData.Water && !Flies)
            {
                fall = 0f;
                Position += Vector3.up * (0.9f * seconds);
            }
            if (VbMobs.Now < burnAt)
                return;
            burnAt = VbMobs.Now + 1f;
            if (around == VbData.Magma)
                Hurt(4f, Vector3.zero, null);
            else if (Kind == VbMobKind.Hollow && !VbMobs.Night && !VbMobs.Covered(Position + Vector3.up * Sort.height))
                Hurt(2f, Vector3.zero, null);
        }
        #endregion

        #region Walking
        // shortcut: feels its way around walls with a memory of the last detour, no real path finding. Add A* if mazes should not stop them.
        private bool Move(Vector3 way, float drop)
        {
            float length = way.magnitude;
            if (length < 0.0005f)
                return false;
            Vector3 next = Position + way, ahead = next + way / length * (Sort.radius * 0.6f);
            if (!VbMobs.Floor(ahead, Sort.step, drop, out float y))
                return false;
            float rise = Mathf.Max(0f, y - Position.y);
            if (!VbMobs.Fits(new Vector3(ahead.x, Mathf.Max(y, Position.y), ahead.z), Sort.height))
                return false;
            float ball = Mathf.Min(Sort.radius * 0.8f, 0.25f);
            if (VbMobs.Map(Position + Vector3.up * (rise + 0.3f + ball), way / length, length + Sort.radius * 0.6f, ball, out _, out Vector3 normal) && normal.y < 0.5f)
                return false;
            Position = next;
            return true;
        }

        private void Settle(float seconds)
        {
            if (fall >= 0f && VbMobs.Floor(Position, Sort.step, Mathf.Max(0.12f, fall * seconds + 0.05f), out float y))
            {
                Position = new Vector3(Position.x, y, Position.z);
                grounded = true;
                if (fall > 11f)
                    Hurt(fall - 11f, Vector3.zero, null);
                fall = 0f;
                return;
            }
            grounded = false;
            fall = Mathf.Min(fall + 14f * seconds, 25f);
            Vector3 next = Position + Vector3.down * (fall * seconds);
            if (fall < 0f && VbMobs.Full(VbWorld.CellAt(next + Vector3.up * Sort.height)))
                fall = 0f;
            else
                Position = next;
            if (fall >= 25f && VbMobs.Now > bornAt + 8f && Position.y < home.y - 80f)
                Gone = true;
        }

        private void Face(Vector3 way, float speed = 30f)
        {
            if (way.x * way.x + way.z * way.z > 0.0001f)
                Facing = Mathf.MoveTowardsAngle(Facing, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, speed);
        }

        private static Vector3 Turned(Vector3 way, float degrees)
        {
            float sin = Mathf.Sin(degrees * Mathf.Deg2Rad), cos = Mathf.Cos(degrees * Mathf.Deg2Rad);
            return new Vector3(way.x * cos + way.z * sin, 0f, way.z * cos - way.x * sin);
        }

        /// <summary>One step toward something, around what is in the way. False when nothing works.</summary>
        private bool Walk(Vector3 way, float speed, float seconds, float drop = 1.1f)
        {
            way = Flat(way);
            if (way.sqrMagnitude < 0.0004f || !grounded && fall > 2f)
                return false;
            way = way.normalized;
            bool around = VbMobs.Now < detourUntil;
            // Right after a detour it keeps to the same side, or it would walk back and forth in front of a wall
            float[] tries = VbMobs.Now < detourUntil + 3f ? turnsKept : turns;
            Vector3 want = around ? detour : way;
            for (int i = 0; i < tries.Length; i++)
            {
                Vector3 go = Turned(want, tries[i] * side);
                if (!Move(go * (speed * seconds), drop))
                    continue;
                Face(go);
                if (i > 0)
                {
                    if (tries[i] < 0f)
                        side = -side;
                    detour = go;
                    if (!around)
                    {
                        detourFor = Mathf.Min(detourFor * 1.4f, 5f);
                        detourUntil = VbMobs.Now + detourFor;
                    }
                }
                else if (!around)
                    detourFor = Mathf.Max(0.6f, detourFor - seconds * 0.5f);
                return true;
            }
            detourUntil = 0f;
            return false;
        }

        private void Wander(float speed, float seconds)
        {
            if (VbMobs.Now >= until)
            {
                bool rest = VbMobs.Chance(0.45f);
                until = VbMobs.Now + VbMobs.Roll(2f, 6f);
                float angle = VbMobs.Roll(0f, 360f);
                Vector3 back = Flat(home - Position);
                goal = rest ? Vector3.zero : back.sqrMagnitude > 225f ? back.normalized : Turned(Vector3.forward, angle);
            }
            if (goal.sqrMagnitude > 0.1f && goal.sqrMagnitude < 1.1f && !Walk(goal, speed, seconds, 0.6f))
                until = Mathf.Min(until, VbMobs.Now + 0.3f);
        }

        private bool Scared => VbMobs.Now < scaredUntil;
        private void Flee(float speed, float seconds) => Walk(Position - scare, speed, seconds, 2f);
        #endregion

        #region The gentle ones
        private void TickMossback(float seconds)
        {
            if (Pose == VbMobPose.Hide)
            {
                if (VbMobs.Now < until)
                    return;
                SetPose(VbMobPose.Calm);
            }
            if (Scared)
                Flee(Sort.speed * 1.8f, seconds);
            else
                Wander(Sort.speed, seconds);
        }

        private void TickTuftling(float seconds)
        {
            if (!Scared)
                foreach (VbTarget one in VbMobs.Targets)
                    if ((one.head - Position).sqrMagnitude < 4f)
                    {
                        scare = one.head;
                        scaredUntil = VbMobs.Now + 1.5f;
                    }
            if (Scared)
                Flee(Sort.speed * 2.3f, seconds);
            else
                Wander(Sort.speed, seconds);
        }

        private void TickSnout(float seconds)
        {
            if (Scared)
            {
                Flee(Sort.speed * 2.6f, seconds);
                return;
            }
            if (Pose == VbMobPose.Dig)
            {
                if (PoseTime < 3f)
                    return;
                SetPose(VbMobPose.Calm);
                nextAct = VbMobs.Now + VbMobs.Roll(25f, 60f);
                if (VbMobs.Chance(0.25f) && VbWorld.Drops.Count < VbWorld.MostDrops / 2)
                    VbWorld.AddDrop(new VbStack(VbData.Truffle), Position + Forward * 0.5f + Vector3.up * 0.3f);
            }
            if (nextAct == 0f)
                nextAct = VbMobs.Now + VbMobs.Roll(8f, 40f);
            if (grounded && VbMobs.Now > nextAct)
                SetPose(VbMobPose.Dig);
            else
                Wander(Sort.speed, seconds);
        }
        #endregion

        #region The rest
        /// <summary>Winds up when close, then hits whoever is still there. True while it is busy with that.</summary>
        private bool Melee(float reach, float windup, float rest)
        {
            if (Pose == VbMobPose.Windup)
            {
                Face(target.head - Position);
                if (PoseTime < windup)
                    return true;
                SetPose(VbMobPose.Strike);
                if (Touches(target.head, reach + 0.25f) && VbMobs.Sees(Center, target.head))
                    Strike(target, Sort.damage, 4f);
                nextAct = VbMobs.Now + rest;
                return true;
            }
            if (Pose == VbMobPose.Strike)
            {
                if (PoseTime < 0.35f)
                    return true;
                SetPose(VbMobPose.Calm);
            }
            if (!hunting || VbMobs.Now < nextAct || !Touches(target.head, reach))
                return false;
            SetPose(VbMobPose.Windup);
            return true;
        }

        private void TickHollow(float seconds)
        {
            if (Melee(0.7f, 0.45f, 0.8f))
                return;
            if (!hunting)
                Wander(Sort.speed * 0.4f, seconds);
            else if (!Touches(target.head, 0.45f))
                Walk(target.head - Position, Sort.speed, seconds, 3f);
            else
                Face(target.head - Position);
        }

        private void TickThornspitter(float seconds)
        {
            float away = hunting ? Vector3.Distance(target.head, Center) : 99f;
            bool sees = hunting && VbMobs.Now < seenAt + 0.7f;
            if (Pose == VbMobPose.Calm)
            {
                // Out of the ground it can only walk, so it digs in again as soon as the place is good
                if (PoseTime > 1.2f && grounded && (sees && away < 11f && away > 3f || !hunting && PoseTime > 5f || PoseTime > 9f))
                {
                    SetPose(VbMobPose.Rooted);
                    nextAct = VbMobs.Now + 0.8f;
                    lostAt = VbMobs.Now + VbMobs.Roll(12f, 25f);
                }
                else if (hunting)
                    Walk(away < 3f ? Position - target.head : target.head - Position, Sort.speed, seconds, 2f);
                else
                    Wander(Sort.speed * 0.6f, seconds);
                return;
            }
            if (hunting)
                Face(target.head - Position, 15f);
            if (Pose == VbMobPose.Windup)
            {
                if (PoseTime < 0.6f)
                    return;
                SetPose(VbMobPose.Strike);
                Spit();
                nextAct = VbMobs.Now + VbMobs.Roll(1.4f, 2.2f);
                return;
            }
            if (Pose == VbMobPose.Strike)
            {
                if (PoseTime > 0.3f)
                    SetPose(VbMobPose.Rooted);
                return;
            }
            if (sees && away < 14f)
            {
                lostAt = VbMobs.Now + 4f;
                if (away < 2f && PoseTime > 2f)
                    SetPose(VbMobPose.Calm);
                else if (VbMobs.Now >= nextAct)
                    SetPose(VbMobPose.Windup);
            }
            else if (VbMobs.Now > lostAt)
                SetPose(VbMobPose.Calm);
        }

        private void Spit()
        {
            Vector3 mouth = Position + Vector3.up * 0.85f + Forward * 0.45f, way = target.head + Vector3.down * 0.1f - mouth;
            float time = way.magnitude / 11f;
            VbMob thorn = VbMobs.Spawn(VbMobKind.Thorn, mouth, Facing);
            if (thorn != null)
                thorn.velocity = way / Mathf.Max(time, 0.05f) + Vector3.up * (ThornFall * 0.5f * time);
        }

        private void TickFumecap(float seconds)
        {
            float away = hunting ? Vector3.Distance(target.head, Center) : 99f;
            if (Pose == VbMobPose.Swell)
            {
                if (away > 3.4f)
                {
                    SetPose(VbMobPose.Calm);
                    nextAct = VbMobs.Now + 0.8f;
                }
                else if (PoseTime > 1.4f)
                {
                    Die(false);
                    VbMobs.Tell(this, 3);
                    VbWorld.Explode(Center, 2.2f, Sort.damage);
                }
                return;
            }
            if (hunting && away < 1.7f && VbMobs.Now > nextAct)
                SetPose(VbMobPose.Swell);
            else if (hunting)
                Walk(target.head - Position, Sort.speed, seconds, 3f);
            else
                Wander(Sort.speed * 0.4f, seconds);
        }

        private bool WallAhead(Vector3 way, float up) => VbMobs.Full(VbWorld.CellAt(Position + Vector3.up * up + way * (Sort.radius + 0.25f)))
            || VbMobs.Map(Position + Vector3.up * up, way, Sort.radius + 0.35f, 0f, out _, out Vector3 normal) && normal.y < 0.5f;

        private void TickSkitter(float seconds)
        {
            if (stuckToWall)
            {
                Vector3 way = Forward;
                float up = Sort.speed * 0.8f * seconds;
                bool roof = VbMobs.Full(VbWorld.CellAt(Position + Vector3.up * (0.35f + up))) || VbMobs.Map(Position + Vector3.up * 0.1f, Vector3.up, 0.35f + up, 0f, out _, out _);
                if (!WallAhead(way, 0.1f))
                {
                    Position += way * 0.3f;
                    if (!VbMobs.Floor(Position, 0.3f, 0.5f, out _) && PoseTime < 8f)
                        return;
                }
                else if (!roof && PoseTime < 8f && hunting)
                {
                    Position += Vector3.up * up;
                    return;
                }
                else
                    restUntil = VbMobs.Now + 3f;
                stuckToWall = false;
                SetPose(VbMobPose.Calm);
                return;
            }
            if (Melee(0.45f, 0.25f, 0.7f))
                return;
            if (!hunting)
            {
                Wander(Sort.speed * 0.4f, seconds);
                return;
            }
            Vector3 to = Flat(target.head - Position);
            if (to.sqrMagnitude > 0.01f && grounded && VbMobs.Now > restUntil && WallAhead(to.normalized, 0.75f) && !Move(to.normalized * (Sort.speed * seconds), 3f))
            {
                Facing = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                stuckToWall = true;
                fall = 0f;
                SetPose(VbMobPose.Climb);
                return;
            }
            if (!Touches(target.head, 0.25f))
                Walk(to, Sort.speed, seconds, 5f);
        }

        /// <summary>Flies there, gliding along what it bumps into.</summary>
        private void Fly(Vector3 there, float speed, float pull, float seconds)
        {
            velocity = Vector3.MoveTowards(velocity, Vector3.ClampMagnitude((there - Position) * 2f, speed), pull * seconds);
            Vector3 go = velocity * seconds;
            float length = go.magnitude;
            if (length < 0.0005f)
                return;
            float body = Mathf.Min(Sort.radius, 0.5f);
            Vector3 middle = Center;
            bool block = VbMobs.Full(VbWorld.CellAt(middle + go + go / length * body));
            Vector3 normal = Vector3.zero;
            if (block || VbMobs.Map(middle, go / length, length + 0.1f, body, out _, out normal))
            {
                if (normal.y > 0.5f)
                {
                    velocity.y = Mathf.Max(velocity.y, 1f);
                    go = velocity * seconds;
                    if (!VbMobs.Full(VbWorld.CellAt(middle + go)) && !VbMobs.Map(middle, go.normalized, go.magnitude + 0.1f, body * 0.5f, out _, out _))
                        Position += go;
                    Face(velocity);
                    return;
                }
                bool roof = VbMobs.Full(VbWorld.CellAt(middle + Vector3.up * (body + 0.4f))) || VbMobs.Map(middle, Vector3.up, body + 0.6f, 0f, out _, out _);
                velocity = new Vector3(-velocity.z * 0.6f * side, roof ? -speed * 0.5f : speed * 0.5f, velocity.x * 0.6f * side);
                if (roof)
                    side = -side;
                Vector3 climb = velocity * seconds;
                if (!VbMobs.Full(VbWorld.CellAt(middle + climb)) && !VbMobs.Map(middle, climb.normalized, climb.magnitude + 0.1f, body * 0.5f, out _, out _))
                    Position += climb;
            }
            else
                Position += go;
            // A cast that starts inside the ground does not feel it
            if (velocity.y < 0f && VbMobs.Floor(Position, Sort.height, 0f, out float ground) && ground > Position.y)
                Position = new Vector3(Position.x, ground, Position.z);
            Face(velocity);
        }

        private void TickWisp(float seconds)
        {
            if (Pose == VbMobPose.Feed)
            {
                Fly(goal, 1f, 8f, seconds);
                if (VbWorld.Block(VbWorld.Get(VbWorld.CellAt(goal))) != VbData.Torch)
                    SetPose(VbMobPose.Calm);
                else if (PoseTime > 1.5f)
                {
                    VbWorld.Break(VbWorld.CellAt(goal), false);
                    VbWorld.AddDrop(new VbStack(VbData.Stick), goal);
                    left++;
                    SetPose(VbMobPose.Calm);
                    nextAct = VbMobs.Now + 3f;
                }
                return;
            }
            if (VbMobs.Now >= until)
            {
                until = VbMobs.Now + 1f;
                step = 0;
                if (VbMobs.Now > nextAct && VbMobs.NearTorch(Position, 24f, out Vector3Int torch))
                {
                    step = 1;
                    goal = VbWorld.Middle(torch);
                }
            }
            if (step == 1)
            {
                Fly(goal + Vector3.down * (Sort.height * 0.5f), Sort.speed, 9f, seconds);
                if ((Center - goal).sqrMagnitude < 0.6f)
                {
                    step = 0;
                    if (VbWorld.Block(VbWorld.Get(VbWorld.CellAt(goal))) == VbData.Torch)
                        SetPose(VbMobPose.Feed);
                }
                return;
            }
            if (Pose == VbMobPose.Strike && PoseTime > 0.5f)
                SetPose(VbMobPose.Calm);
            bool dive = hunting && VbMobs.Now > restUntil;
            float wave = VbMobs.Now * 0.8f + Id;
            Vector3 around = (hunting ? target.head : home) + new Vector3(Mathf.Sin(wave) * 3.5f, 1.8f + Mathf.Sin(wave * 1.7f) * 0.5f, Mathf.Cos(wave) * 3.5f);
            Fly(dive ? target.head + Vector3.down * 0.4f : around, dive ? Sort.speed * 1.5f : Sort.speed * 0.6f, 7f, seconds);
            if (dive && Vector3.Distance(Center, target.head) < 0.8f)
            {
                SetPose(VbMobPose.Strike);
                Strike(target, Sort.damage, 2f);
                restUntil = VbMobs.Now + VbMobs.Roll(4f, 7f);
            }
            else if (dive && VbMobs.Now > restUntil + 5f)
                restUntil = VbMobs.Now + 3f;
        }
        #endregion

        #region Rootmother
        // Spikes, spikes and Hollows, then the core is open for a while, and again
        private void TickRootmother(float seconds)
        {
            int phase = Phase;
            if (hunting && Pose != VbMobPose.Open)
                Face(target.head - Position, 6f);
            switch (Pose)
            {
                case VbMobPose.Calm:
                    if (!hunting)
                        return;
                    if (Flat(target.head - Position).magnitude < 3.2f && VbMobs.Now > restUntil)
                    {
                        // A stomp, so nobody stands right at her feet the whole time
                        restUntil = VbMobs.Now + 5f;
                        foreach (VbTarget one in VbMobs.Targets)
                            if (!one.creative && Flat(one.head - Position).magnitude < 3.6f && one.head.y < Position.y + 4.5f)
                                Strike(one, 2f, 9f);
                    }
                    if (PoseTime < 1.6f - phase * 0.45f)
                        return;
                    step++;
                    if (step > 3)
                    {
                        step = 0;
                        SetPose(VbMobPose.Open);
                        return;
                    }
                    left = step == 2 ? 0 : 3 + phase * 2;
                    nextAct = VbMobs.Now + 0.7f;
                    SetPose(step == 2 ? VbMobPose.Strike : VbMobPose.Windup);
                    break;
                case VbMobPose.Windup:
                    if (VbMobs.Now < nextAct)
                        return;
                    if (left <= 0)
                    {
                        SetPose(VbMobPose.Calm);
                        return;
                    }
                    nextAct = VbMobs.Now + 0.65f - phase * 0.13f;
                    left--;
                    foreach (VbTarget one in VbMobs.Targets)
                        if (!one.creative && (one.head - Position).sqrMagnitude < 2500f)
                            Spike(one.head);
                    if (phase == 2 && left % 3 == 0)
                        for (int i = 0; i < 6; i++)
                            Spike(Position + Turned(Vector3.forward, i * 60f + left * 10f) * (3.5f + left * 0.9f) + Vector3.up);
                    break;
                case VbMobPose.Strike:
                    if (PoseTime < 0.9f)
                        return;
                    for (int i = VbMobs.Count(VbMobKind.Hollow); i < 2 + phase; i++)
                    {
                        Vector3 at = Position + Turned(Vector3.forward, VbMobs.Roll(0f, 360f)) * VbMobs.Roll(3f, 5f);
                        if (VbMobs.Floor(at, 1.5f, 3f, out float y))
                            VbMobs.Spawn(VbMobKind.Hollow, new Vector3(at.x, y, at.z));
                    }
                    SetPose(VbMobPose.Calm);
                    break;
                case VbMobPose.Open:
                    if (PoseTime > 7f - phase)
                        SetPose(VbMobPose.Calm);
                    break;
            }
        }

        private void Spike(Vector3 head)
        {
            if (VbMobs.Floor(head, 0.1f, 3f, out float y))
                VbMobs.Spawn(VbMobKind.Spike, new Vector3(head.x, y, head.z));
        }
        #endregion

        #region Gale Ray
        private void TickGaleRay(float seconds)
        {
            int phase = Phase;
            Vector3 head = hunting ? target.head : home + Vector3.up;
            switch (Pose)
            {
                case VbMobPose.Calm:
                    float wave = (VbMobs.Now - bornAt) * 0.55f;
                    float high = VbMobs.Map(head, Vector3.up, 9f, 0f, out Vector3 roof, out _) ? Mathf.Max(2.5f, roof.y - head.y - 1.5f) : 7.5f;
                    Fly(head + new Vector3(Mathf.Sin(wave) * 9f, high + Mathf.Sin(wave * 2f), Mathf.Cos(wave) * 9f), Sort.speed, 12f, seconds);
                    if (!hunting)
                        return;
                    if (VbMobs.Now >= nextAct && Position.y > head.y + 1.5f)
                    {
                        nextAct = VbMobs.Now + 1.5f - phase * 0.4f;
                        VbMob seed = VbMobs.Spawn(VbMobKind.Seed, Position, VbMobs.Roll(0f, 360f));
                        if (seed != null)
                        {
                            float time = Mathf.Sqrt(2f * Mathf.Max(1f, Position.y - head.y) / SeedFall);
                            seed.velocity = Vector3.ClampMagnitude(Flat(head - Position) / time, 9f) + new Vector3(VbMobs.Roll(-0.8f, 0.8f), 0f, VbMobs.Roll(-0.8f, 0.8f));
                        }
                    }
                    if (PoseTime < 7f - phase)
                        return;
                    left = 1 + phase;
                    SetPose(VbMobPose.Windup);
                    break;
                case VbMobPose.Windup:
                    Fly(Position, 1f, 20f, seconds);
                    Face(head - Position, 40f);
                    if (PoseTime < 1f - phase * 0.2f)
                        return;
                    Vector3 way = Flat(head - Position);
                    flatAway = way.magnitude + 7f;
                    detour = way.sqrMagnitude < 0.01f ? Forward : way.normalized;
                    goal = Position;
                    stage = 0;
                    SetPose(VbMobPose.Sweep);
                    break;
                case VbMobPose.Sweep:
                    float done = Vector3.Dot(Position - goal, detour), dip = Mathf.Clamp01((done + 2f) / Mathf.Max(1f, (flatAway - 7f) * 0.8f));
                    float height = done < flatAway - 7f ? Mathf.Lerp(goal.y, head.y + 0.1f, dip * (2f - dip)) : head.y + 0.1f + (done - flatAway + 7f) * 0.5f;
                    Vector3 there = goal + detour * (done + 7f);
                    there.y = Position.y + (height - Position.y) * 4f;
                    Fly(there, 10f + phase * 2f, 45f, seconds);
                    foreach (VbTarget one in VbMobs.Targets)
                        if (stage == 0 && !one.creative && Mathf.Abs(one.head.y - Center.y) < 1.2f && Flat(one.head - Position).magnitude < 2.2f)
                        {
                            Strike(one, Sort.damage, 8f);
                            stage = 1;
                        }
                    if (done < flatAway && PoseTime < 4f)
                        return;
                    SetPose(--left > 0 ? VbMobPose.Windup : VbMobPose.Tired);
                    velocity *= 0.3f;
                    break;
                case VbMobPose.Tired:
                    if (PoseTime > 8f - phase)
                    {
                        nextAct = VbMobs.Now + 1.5f;
                        SetPose(VbMobPose.Calm);
                        return;
                    }
                    velocity = Vector3.zero;
                    if (VbMobs.Floor(Position, 0.4f, 25f, out float y))
                        Position = new Vector3(Position.x, Mathf.MoveTowards(Position.y, y, 5f * seconds), Position.z);
                    break;
            }
        }
        #endregion

        #region Thrown and grown
        private const float ThornFall = 5f, SeedFall = 8f;

        private void TickThing(float seconds)
        {
            float age = VbMobs.Now - bornAt;
            if (Kind == VbMobKind.Spike)
            {
                if (Pose == VbMobPose.Calm && age > 0.8f)
                {
                    SetPose(VbMobPose.Strike);
                    foreach (VbTarget one in VbMobs.Targets)
                        if (!one.creative && Touches(one.head, 0.1f))
                            Strike(one, Sort.damage, 5f);
                }
                else if (age > 2f)
                    Die(false);
                return;
            }
            velocity += Vector3.down * ((Kind == VbMobKind.Thorn ? ThornFall : SeedFall) * seconds);
            Vector3 way = velocity * seconds;
            float length = Mathf.Max(way.magnitude, 0.001f);
            bool stop = age > 6f;
            foreach (VbTarget one in VbMobs.Targets)
            {
                Vector3 off = one.head + Vector3.down * 0.15f - Position;
                float along = Mathf.Clamp(Vector3.Dot(off, way / length), 0f, length);
                if (stop || one.creative || (off - way / length * along).sqrMagnitude > 0.16f)
                    continue;
                if (Kind == VbMobKind.Thorn)
                    Strike(one, Sort.damage, 2f);
                way = way / length * along;
                stop = true;
            }
            for (float at = 0f; !stop && at <= length; at += 0.2f)
                if (VbMobs.Full(VbWorld.CellAt(Position + way / length * at)))
                {
                    way = way / length * Mathf.Max(0f, at - 0.2f);
                    stop = true;
                }
            if (!stop && VbMobs.Map(Position, way / length, length, 0f, out Vector3 point, out _))
            {
                way = point - Position;
                stop = true;
            }
            Position += way;
            Face(way, 360f);
            if (!stop)
                return;
            Die(false);
            if (Kind == VbMobKind.Seed)
                VbWorld.Explode(Position, 1.6f, Sort.damage);
        }
        #endregion
    }
}
