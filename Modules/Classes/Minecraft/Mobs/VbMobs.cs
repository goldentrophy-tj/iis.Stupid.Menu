/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/VbMobs.cs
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
using iiMenu.Modules.Classes.Minecraft.Play;
using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Mobs
{
    /// <summary>The order is in packets. Arrow, WitherSkull and Fangs are what some of them throw or grow, and travel the same way.</summary>
    public enum VbMobKind : byte { Cow, Chicken, Pig, Zombie, Skeleton, Creeper, Spider, Phantom, Wither, EnderDragon, Arrow, WitherSkull, Fangs, Thrown, Villager, Wolf, Sheep, Blaze, Ghast, Piglin, MagmaCube, WitherSkeleton, Fireball, Enderman, EndCrystal, EnderEye, SnowGolem, IronGolem, Cat, Slime }
    public enum VbMobPose : byte { Calm, Windup, Strike, Climb, Rooted, Dig, Hide, Swell, Feed, Open, Sweep, Tired, Dying, Shake }
    public enum VbMobSide : byte { Passive, Hostile, Boss, Thing }

    public sealed class VbMobSort
    {
        public string name;
        public VbMobSide side;
        public float health, speed, damage, step = 0.6f;
        /// <summary>How much of a knockback it does not feel, from 0 to 1.</summary>
        public float resists;
        /// <summary>The size of the body, which is next to its boxes in the Mobs folder.</summary>
        public float radius, height;
        /// <summary>Null for the ones without a voice of their own.</summary>
        public string idle, hurt, die;

        public VbMobSort(string voice = null)
        {
            if (voice == null)
                return;
            idle = $"mob_{voice}_idle";
            hurt = $"mob_{voice}_hurt";
            die = $"mob_{voice}_die";
        }

        static VbMobSort()
        {
            for (int i = 0; i < All.Length; i++)
            {
                All[i].radius = VbMobModels.Looks[i].radius;
                All[i].height = VbMobModels.Looks[i].height;
            }
        }

        public static readonly VbMobSort[] All =
        {
            new VbMobSort("cow") { name = "Cow", side = VbMobSide.Passive, health = 16f, speed = 0.55f },
            new VbMobSort("chicken") { name = "Chicken", side = VbMobSide.Passive, health = 4f, speed = 1.3f, step = 1.1f },
            new VbMobSort("pig") { name = "Pig", side = VbMobSide.Passive, health = 9f, speed = 0.9f },
            new VbMobSort("zombie") { name = "Zombie", side = VbMobSide.Hostile, health = 18f, speed = 2.1f, damage = 3f },
            new VbMobSort("skeleton") { name = "Skeleton", side = VbMobSide.Hostile, health = 13f, speed = 1.1f, damage = 2f },
            new VbMobSort("creeper") { name = "Creeper", side = VbMobSide.Hostile, health = 10f, speed = 1.9f, damage = 10f },
            new VbMobSort("spider") { name = "Spider", side = VbMobSide.Hostile, health = 8f, speed = 2.7f, damage = 2f },
            new VbMobSort("phantom") { name = "Phantom", side = VbMobSide.Hostile, health = 6f, speed = 3f, damage = 1f },
            new VbMobSort("wither") { name = "Wither", side = VbMobSide.Boss, health = 260f, speed = 0.7f, damage = 5f, resists = 1f },
            new VbMobSort("enderdragon") { name = "Ender Dragon", side = VbMobSide.Boss, health = 200f, speed = 7f, damage = 5f, resists = 1f },
            new VbMobSort { name = "Arrow", side = VbMobSide.Thing, damage = 2f },
            new VbMobSort { name = "Wither Skull", side = VbMobSide.Thing, damage = 6f },
            new VbMobSort { name = "Fangs", side = VbMobSide.Thing, damage = 5f },
            new VbMobSort { name = "Thrown", side = VbMobSide.Thing, health = 255f },
            new VbMobSort("villager") { name = "Villager", side = VbMobSide.Passive, health = 20f, speed = 1f },
            new VbMobSort("wolf") { name = "Wolf", side = VbMobSide.Passive, health = 8f, speed = 2.4f, damage = 4f },
            new VbMobSort("sheep") { name = "Sheep", side = VbMobSide.Passive, health = 8f, speed = 0.7f },
            new VbMobSort("blaze") { name = "Blaze", side = VbMobSide.Hostile, health = 16f, speed = 1.4f, damage = 4f },
            new VbMobSort("ghast") { name = "Ghast", side = VbMobSide.Hostile, health = 10f, speed = 1.3f },
            new VbMobSort("zombified_piglin") { name = "Zombified Piglin", side = VbMobSide.Passive, health = 18f, speed = 2.2f, damage = 4f },
            new VbMobSort("magma_cube") { name = "Magma Cube", side = VbMobSide.Hostile, health = 14f, speed = 2.2f, damage = 4f },
            new VbMobSort("wither_skeleton") { name = "Wither Skeleton", side = VbMobSide.Hostile, health = 16f, speed = 2f, damage = 5f },
            new VbMobSort { name = "Fireball", side = VbMobSide.Thing, damage = 5f },
            new VbMobSort("enderman") { name = "Enderman", side = VbMobSide.Hostile, health = 40f, speed = 2.6f, damage = 5f, step = 1.1f },
            new VbMobSort { name = "End Crystal", side = VbMobSide.Thing, health = 1f },
            new VbMobSort { name = "Eye of Ender", side = VbMobSide.Thing },
            new VbMobSort("snow_golem") { name = "Snow Golem", side = VbMobSide.Passive, health = 4f, speed = 1.5f, idle = null },
            new VbMobSort("iron_golem") { name = "Iron Golem", side = VbMobSide.Passive, health = 100f, speed = 2.2f, damage = 14.5f, resists = 1f, idle = null },
            new VbMobSort("cat") { name = "Cat", side = VbMobSide.Passive, health = 10f, speed = 2.4f },
            new VbMobSort("slime") { name = "Slime", side = VbMobSide.Hostile, health = 16f, speed = 2f, damage = 4f, idle = null }
        };
    }

    /// <summary>What everybody else gets to know about a creature, 15 bytes.</summary>
    public struct VbMobState
    {
        public const int Size = 15;
        private const float Fine = 16f;
        public ushort id;
        public VbMobKind kind;
        public VbMobPose pose;
        /// <summary>0 when it is dying, 255 when it is not hurt.</summary>
        public byte health;
        public Vector3 position;
        public float facing;
        /// <summary>If it is a baby, tame, sheared and so on, see VbMob.Marks.</summary>
        public ushort marks;

        public void Write(BinaryWriter to)
        {
            to.Write(id);
            to.Write((byte)kind);
            to.Write((byte)pose);
            to.Write(health);
            to.Write(Pack(position.x));
            to.Write(Pack(position.y));
            to.Write(Pack(position.z));
            to.Write((ushort)Mathf.RoundToInt(Mathf.Repeat(facing, 360f) / 360f * 65536f));
            to.Write(marks);
        }

        private static short Pack(float value) => (short)Mathf.Clamp(Mathf.RoundToInt(value * Fine), -32767, 32767);

        /// <summary>Throws InvalidDataException or EndOfStreamException when it is broken.</summary>
        public static VbMobState Read(BinaryReader from)
        {
            VbMobState state = new VbMobState { id = from.ReadUInt16() };
            state.kind = (VbMobKind)from.ReadByte();
            state.pose = (VbMobPose)from.ReadByte();
            state.health = from.ReadByte();
            state.position = new Vector3(from.ReadInt16(), from.ReadInt16(), from.ReadInt16()) / Fine;
            state.facing = from.ReadUInt16() * (360f / 65536f);
            state.marks = from.ReadUInt16();
            if (!state.Valid)
                throw new InvalidDataException("mob");
            return state;
        }

        public bool Valid => id != 0 && (int)kind < VbMobSort.All.Length && pose <= VbMobPose.Shake && VbMob.Sane(kind, marks) && VbMobs.Fine(position) && VbMobs.Fine(facing)
            && VbWorld.InReach(VbWorld.CellAt(position)) && pose == VbMobPose.Dying == (health == 0);
    }

    /// <summary>A player that creatures can go after.</summary>
    public struct VbTarget
    {
        public int actor;
        public Vector3 head;
        /// <summary>Creatures live near them but leave them alone.</summary>
        public bool creative;
        /// <summary>Where it looks, zero when nobody knows.</summary>
        public Vector3 look;
        public VbTarget(int actor, Vector3 head, bool creative = false, Vector3 look = default)
        {
            this.look = look;
            this.actor = actor;
            this.head = head;
            this.creative = creative;
        }
    }

    public sealed partial class VbMob
    {
        public readonly ushort Id;
        public readonly VbMobKind Kind;
        public VbMobSort Sort => Kind == VbMobKind.Slime ? slimes[Halved] : sort;
        private readonly VbMobSort sort;
        public float Health { get; internal set; }
        public Vector3 Position { get; internal set; }
        public float Facing { get; internal set; }
        public VbMobPose Pose { get; internal set; }
        public bool Gone { get; internal set; }
        public bool Dying => Pose == VbMobPose.Dying;
        /// <summary>If it can be hit. Of the things only crystals can.</summary>
        internal bool Solid => Sort.side != VbMobSide.Thing || Kind == VbMobKind.EndCrystal;
        public Vector3 Center => Position + Vector3.up * (Sort.height * 0.5f);
        public Vector3 Forward => new Vector3(Mathf.Sin(Facing * Mathf.Deg2Rad), 0f, Mathf.Cos(Facing * Mathf.Deg2Rad));
        public float Health01 => Sort.health <= 0f ? 1f : Mathf.Clamp01(Health / Most);

        internal VbMob(ushort id, VbMobKind kind, Vector3 at, float facing)
        {
            Id = id;
            Kind = kind;
            sort = VbMobSort.All[(int)kind];
            Health = Sort.health;
            Position = home = goal = from = to = at;
            Facing = fromFacing = toFacing = facing;
            bornAt = poseAt = heardAt = VbMobs.Now;
            thinkAt = VbMobs.Now + (id & 7) * 0.06f;
        }

        public VbMobState State => new VbMobState
        {
            id = Id, kind = Kind, pose = Pose, position = Position, facing = Facing, marks = Marks,
            health = Dying ? (byte)0 : (byte)Mathf.Clamp(Mathf.CeilToInt(Health01 * 255f), 1, 255)
        };

        #region What you see
        private Vector3 from, to;
        private float fromFacing, toFacing, shownAt, gap = VbMobs.Step, flashUntil, drawnSpeed;
        private VbMobPose drawnPose;
        private float drawnPoseAt;
        internal float heardAt;
        private VbMobModel model;
        private float talkAt;

        /// <summary>A new place to glide to from where it is drawn now.</summary>
        internal void Glide(float seconds)
        {
            float t = Mathf.Clamp01((VbMobs.Clock - shownAt) / gap);
            from = Vector3.Lerp(from, to, t);
            fromFacing = Mathf.LerpAngle(fromFacing, toFacing, t);
            to = Position;
            toFacing = Facing;
            if ((to - from).sqrMagnitude > (Kind == VbMobKind.Enderman ? 1f : 16f))
            {
                if (Kind == VbMobKind.Enderman)
                    VbEnd.Blinked(from, to);
                from = to;
            }
            shownAt = VbMobs.Clock;
            gap = Mathf.Clamp(seconds, 0.05f, 0.35f);
        }

        /// <summary>The middle of it where it is drawn.</summary>
        internal Vector3 Shown => Vector3.Lerp(from, to, Mathf.Clamp01((VbMobs.Clock - shownAt) / gap)) + Vector3.up * (Sort.height * 0.5f);

        internal void Draw(float delta)
        {
            if (Kind == VbMobKind.Thrown)
            {
                VbThrown.Show?.Invoke(this, Vector3.Lerp(from, to, Mathf.Clamp01((VbMobs.Clock - shownAt) / gap)));
                return;
            }
            if (model == null)
            {
                model = VbMobModels.Take(Kind);
                drawnPose = Pose;
                drawnPoseAt = VbMobs.Clock;
                talkAt = VbMobs.Clock + VbMobs.Roll(2f, 12f);
                if (Kind == VbMobKind.WitherSkull || Kind == VbMobKind.Fireball)
                    VbSounds.Play(Kind == VbMobKind.Fireball ? "fireball" : "mob_wither_shoot", Position, 0.8f);
            }
            if (Sort.idle != null && VbMobs.Clock > talkAt)
            {
                talkAt = VbMobs.Clock + VbMobs.Roll(7f, 20f);
                if (!Dying && (Position - ToyPlayer.Head).sqrMagnitude < 400f)
                    VbSounds.Play(Angry && Kind == VbMobKind.Wolf ? "mob_wolf_growl" : Kind == VbMobKind.Cat && Tame && VbMobs.Chance(0.25f) ? "mob_cat_purr" : Sort.idle, Center, 0.5f);
            }
            float t = Mathf.Clamp01((VbMobs.Clock - shownAt) / gap);
            Vector3 at = Vector3.Lerp(from, to, t), way = (to - from) / gap;
            if (drawnPose != Pose)
            {
                drawnPose = Pose;
                drawnPoseAt = VbMobs.Clock;
            }
            drawnSpeed = Mathf.Lerp(drawnSpeed, t < 1f ? new Vector2(way.x, way.z).magnitude : 0f, 1f - Mathf.Exp(-10f * delta));
            // Its tip follows the path, so the real speed right away
            if (Kind == VbMobKind.Arrow || Kind == VbMobKind.WitherSkull)
                drawnSpeed = new Vector2(way.x, way.z).magnitude;
            model.marks = Marks;
            model.Draw(at, Mathf.LerpAngle(fromFacing, toFacing, t), way, drawnSpeed, drawnPose, VbMobs.Clock - drawnPoseAt, Health01, VbMobs.Clock < flashUntil, delta, VbMobs.Clock + Id * 1.7f);
        }

        /// <summary>The sounds and the flash, the same for the host and for everyone who only hears of it.</summary>
        internal void React(VbMobPose before, float healthBefore)
        {
            if (Kind == VbMobKind.Thrown)
            {
                if (before != Pose)
                    VbThrown.Changed?.Invoke(this);
                return;
            }
            if (Sort.side != VbMobSide.Thing && Health < healthBefore - 0.01f && !Dying)
            {
                flashUntil = VbMobs.Clock + 0.15f;
                VbSounds.Play(Sort.hurt ?? "mob_hurt", Center, 0.8f);
            }
            if (before == Pose)
                return;
            bool boss = Sort.side == VbMobSide.Boss;
            switch (Pose)
            {
                case VbMobPose.Dying:
                    if (Kind == VbMobKind.Arrow)
                        VbSounds.Play("arrow_hit", Position, 0.7f);
                    else if (Kind == VbMobKind.EnderEye)
                        VbSounds.Play("fizz", Position, 0.5f);
                    else if (Sort.side != VbMobSide.Thing)
                        VbSounds.Play(Sort.die ?? "boss_roar", Center);
                    if (Kind == VbMobKind.EnderDragon)
                        VbSounds.Play("boom", Center, 0.8f);
                    break;
                case VbMobPose.Swell:
                    VbSounds.Play("fuse", Center, 0.8f);
                    break;
                case VbMobPose.Strike:
                    VbSounds.Play(Kind == VbMobKind.Fangs ? "fangs" : Kind == VbMobKind.Skeleton ? "mob_skeleton_shoot" : Kind == VbMobKind.IronGolem ? "mob_iron_golem_attack" : "swing", Center, 0.7f);
                    break;
                case VbMobPose.Dig:
                    VbSounds.Play("dig_soft", Position, 0.5f);
                    break;
                case VbMobPose.Feed:
                    VbSounds.Play("eat", Center, 0.5f);
                    break;
                case VbMobPose.Shake:
                    VbSounds.Play("mob_wolf_shake", Center, 0.6f);
                    break;
                case VbMobPose.Open:
                case VbMobPose.Sweep:
                    VbSounds.Play("boss_roar", Center, 0.8f);
                    break;
                case VbMobPose.Windup:
                    if (boss)
                        VbSounds.Play(Kind == VbMobKind.Wither ? "mob_wither_idle" : "boss_roar", Center, 0.7f);
                    break;
            }
        }

        internal void Hide()
        {
            if (Kind == VbMobKind.Thrown)
                VbThrown.Hidden?.Invoke(this);
            if (model != null)
                VbMobModels.Give(model);
            model = null;
        }
        #endregion
    }

    /// <summary>The creatures of Minecraft. The host runs them ten times a second, everyone else only shows what it says.</summary>
    public static partial class VbMobs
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
        /// <summary>A dead creature is gone now.</summary>
        internal static Action<VbMob> Faded = _ => { };
        /// <summary>Host only: adds everyone else who plays to the list. Set by the networking.</summary>
        public static Action<List<VbTarget>> OtherPlayers;

        internal delegate bool Probe(Vector3 from, Vector3 way, float length, float radius, out Vector3 point, out Vector3 normal);
        /// <summary>Looks at the map. The test program puts its own ground here.</summary>
        internal static Probe Map = PhysicsMap;
        internal static System.Random Dice = new System.Random();
        internal static float Now, Clock;

        private static readonly HashSet<Vector3Int> lamps = new HashSet<Vector3Int>();
        /// <summary>Every block that villagers can work at.</summary>
        internal static readonly HashSet<Vector3Int> Jobs = new HashSet<Vector3Int>();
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
            VbWorld.MobUse = Use;
            VbWorld.Throws = VbThrown.Throw;
            VbPumpkin.Golem = (iron, feet, facing) => Spawn(iron ? VbMobKind.IronGolem : VbMobKind.SnowGolem, feet, facing) != null;
            VbWorld.Changed += OnChanged;
            VbWorld.Cleared += OnCleared;
            VbWorld.Exploded += OnExploded;
            VbWorld.DugChanged += VbPaths.OnDug;
            VbWorld.Filled += OnFilled;
            foreach (VbChunk chunk in VbWorld.Chunks.Values)
                for (int i = 0; chunk.filled > 0 && i < VbChunk.Cells; i++)
                {
                    if (Light(chunk.cells[i]) > 0)
                        lamps.Add(chunk.CellOf(i));
                    if (Works(chunk.cells[i]))
                        Jobs.Add(chunk.CellOf(i));
                }
            spare = nextLook = 0f;
        }

        private static void OnFilled(VbChunk _) => VbPaths.OnDug(default, true);

        public static void Disable()
        {
            if (!on)
                return;
            on = false;
            Clear();
            VbWorld.MobHit = VbWorld.MobSpawn = VbWorld.MobUse = VbWorld.Throws = (_, __) => false;
            VbPumpkin.Golem = (_, __, ___) => false;
            VbWorld.Changed -= OnChanged;
            VbWorld.Cleared -= OnCleared;
            VbWorld.Exploded -= OnExploded;
            VbWorld.DugChanged -= VbPaths.OnDug;
            VbWorld.Filled -= OnFilled;
            OnCleared();
            Targets.Clear();
            VbMobModels.Free();
        }

        public static void Clear()
        {
            foreach (VbMob mob in All)
                mob.Hide();
            All.Clear();
            VbPaths.Forget();
            ShowBoss(null);
        }

        private static byte Light(ushort value) => value == 0 ? (byte)0 : (byte)VbData.Blocks[VbWorld.Block(value)].Light(VbWorld.Meta(value));
        private static readonly bool[] works = Enumerable.Range(0, 256).Select(id => VbData.Blocks[id] != null && VbVillage.JobAt((byte)id) != 0).ToArray();
        private static bool Works(ushort value) => works[VbWorld.Block(value)];

        private static void OnCleared()
        {
            lamps.Clear();
            Jobs.Clear();
        }

        private static void OnChanged(Vector3Int cell, ushort before, ushort now)
        {
            VbPaths.Version++;
            if (Light(now) > 0)
                lamps.Add(cell);
            else if (Light(before) > 0)
                lamps.Remove(cell);
            if (Works(now))
                Jobs.Add(cell);
            else if (Works(before))
                Jobs.Remove(cell);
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
                    mob.Hurt(damage * near, Blast(center, reach, mob.Position, mob.Sort.radius, mob.Sort.height), null, null, true);
            }
        }
        #endregion

        /// <summary>The push of an explosion on a body, by how near it is and how much of it is in the open. Reach is in blocks.</summary>
        internal static Vector3 Blast(Vector3 center, float reach, Vector3 feet, float radius, float height)
        {
            float near = 1f - (feet - center).magnitude / (2f * reach * VbWorld.Cell);
            if (near <= 0f)
                return Vector3.zero;
            int open = 0;
            for (int i = 0; i < 12; i++)
            {
                Vector3 at = feet + new Vector3(((i & 1) - 0.5f) * 1.8f * radius, height * (0.1f + 0.4f * (i >> 2)), ((i >> 1 & 1) - 0.5f) * 1.8f * radius);
                if (Sees(at, Vector3.MoveTowards(center, at, 0.1f)))
                    open++;
            }
            return (feet + Vector3.up * (height * 0.85f) - center).normalized * (near * open / 12f * VbGear.Unit);
        }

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
                Night = VbRain.Storm || (VbTime.On ? VbTime.Night : ToyPlayer.TimeOfDay(out bool _).IndexOf("night", StringComparison.OrdinalIgnoreCase) >= 0);
                VbMobModels.Dress();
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
            VbPaths.Tick();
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
                Targets.Add(new VbTarget(VbWorld.Me(), ToyPlayer.Head, VbPlayer.Creative || VbPlayer.Hidden, VbPumpkin.Mine ? default : ToyPlayer.Forward));
        };

        private static void Remove(int index)
        {
            if (All[index].Dying && All[index].Sort.side != VbMobSide.Thing)
                Faded(All[index]);
            All[index].Hide();
            All.RemoveAt(index);
        }

        private static void Listen(float seconds)
        {
            Now += seconds;
            // Only for heads that look at somebody
            Targets.Clear();
            AddMe();
            OtherPlayers?.Invoke(Targets);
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
                VbMob met = new VbMob(state.id, state.kind, state.position, state.facing) { Pose = state.pose, Marks = state.marks };
                met.Health = state.health / 255f * met.Most;
                All.Add(met);
                lastId = Math.Max(lastId, state.id);
                return;
            }
            VbMob mob = All[index];
            if (mob.Dying)
                return;
            VbMobPose before = mob.Pose;
            mob.Marks = state.marks;
            float health = mob.Health, since = Now - mob.heardAt;
            mob.Pose = state.pose;
            mob.Position = state.position;
            mob.Facing = state.facing;
            mob.Health = state.health / 255f * mob.Most;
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

        internal static void Forget(int actor)
        {
            if (VbWorld.Hosting)
                foreach (VbMob mob in All)
                    mob.Forgive(actor);
        }

        /// <summary>The first living creature on a line, for swinging and aiming.</summary>
        public static VbMob Aim(Vector3 from, Vector3 way, float reach, float extra, out float distance)
        {
            VbMob best = null;
            distance = reach;
            foreach (VbMob mob in All)
            {
                if (mob.Dying || !mob.Solid && !mob.Returns)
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
            if (!VbWorld.Hosting || (int)kind >= VbMobSort.All.Length || !Fine(at) || !VbWorld.InReach(VbWorld.CellAt(at)))
                return null;
            VbMobSide side = VbMobSort.All[(int)kind].side;
            if (side == VbMobSide.Thing ? Count(side) >= MostThings : All.Count - Count(VbMobSide.Thing) >= Limit || side == VbMobSide.Boss && Count(side) > 0)
                return null;
            do
                lastId++;
            while (lastId == 0 || IndexOf(lastId) >= 0);
            VbMob mob = new VbMob(lastId, kind, at, facing);
            mob.Vary();
            All.Add(mob);
            return mob;
        }

        /// <summary>An arrow without a shooter, as fast as from a dispenser.</summary>
        internal static void ShootFrom(Vector3 from, Vector3 way)
        {
            if (Spawn(VbMobKind.Arrow, from, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg) is VbMob arrow)
                arrow.Launch(way * 11f + Vector3.up * 0.55f);
        }

        internal static VbMob Nearest(VbMobKind kind, Vector3 at, float far)
        {
            VbMob best = null;
            far *= far;
            foreach (VbMob mob in All)
                if (mob.Kind == kind && !mob.Dying && (mob.Position - at).sqrMagnitude is float away && away < far)
                {
                    far = away;
                    best = mob;
                }
            return best;
        }

        private static bool SpawnFor(VbAction action, int actor) =>
            action.id >= 0 && action.id < VbMobSort.All.Length && VbMobSort.All[action.id].side != VbMobSide.Thing && Spawn((VbMobKind)action.id, action.point) != null;

        /// <summary>Id is the creature, amount the damage and push which way it is knocked. A push of more than its enchantments give is from someone who runs.</summary>
        public static bool Hit(VbAction action, int actor)
        {
            VbMob mob = Find(action.id);
            if (mob?.Returns == true)
            {
                foreach (VbTarget one in Targets)
                    if (one.actor == actor)
                        return mob.Return(one.head);
                return false;
            }
            if (mob == null || !mob.Solid || !Fine(action.push) || !Fine(action.amount) || action.amount <= 0f)
                return false;
            if (mob.Kind == VbMobKind.Enderman && action.value == VbData.Slinger)
                return mob.Dodge(actor);
            if (!mob.Hit(Mathf.Min(action.amount, 40f), Vector3.ClampMagnitude(action.push, 30f), actor, action.magic, action.value == VbData.Slinger))
                return false;
            Rally(actor, mob);
            return true;
        }

        /// <summary>The wolves of this player go after who they fight with.</summary>
        internal static void Rally(int actor, VbMob other)
        {
            foreach (VbMob wolf in All)
                if (wolf.Helps(actor, other))
                    wolf.Hunt(other);
        }

        /// <summary>A player uses what is in the hand on a creature, or trades with it. Id is the creature.</summary>
        private static bool Use(VbAction action, int actor) => Find(action.id) is VbMob mob && (action.kind == VbAct.Trade ? mob.Trade(action, actor) : mob.Use(action, actor));

        /// <summary>The damage that the enchantments of a blade do more to this kind.</summary>
        internal static float Edge(ulong magic, VbMobKind kind) => VbMagic.Edge(magic, kind == VbMobKind.Zombie || kind == VbMobKind.Skeleton || kind == VbMobKind.Phantom || kind == VbMobKind.Wither || kind == VbMobKind.Piglin || kind == VbMobKind.WitherSkeleton, kind == VbMobKind.Spider);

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
            return block != null && block.Solid && (block.shape != VbShape.Door || (VbWorld.Meta(value) & 4) == 0) && block.open?.Invoke(VbWorld.Meta(value)) != true;
        }

        /// <summary>The highest ground between up above and down below this point.</summary>
        internal static bool Floor(Vector3 at, float up, float down, out float y)
        {
            if (!Built(at, up, down, false, out y))
                return false;
            if (Map(at + Vector3.up * up, Vector3.down, up + down, 0f, out Vector3 point, out Vector3 normal) && normal.y > 0.5f && point.y > y)
                y = point.y;
            return y > float.MinValue;
        }

        /// <summary>The same for blocks only, float.MinValue when there are none. False inside of one. Doors is for who can open them.</summary>
        internal static bool Built(Vector3 at, float up, float down, bool doors, out float y)
        {
            y = float.MinValue;
            Vector3 top = at + Vector3.up * up;
            Vector3Int cell = VbWorld.CellAt(top);
            if (Blocks(cell, doors) && top.y < Top(cell))
                return false;
            for (int last = Mathf.FloorToInt((at.y - down) / VbWorld.Cell); cell.y >= last; cell.y--)
                if (Blocks(cell, doors))
                {
                    float there = Top(cell);
                    if (VbWorld.BlockAt(cell).fence && there > at.y + 0.05f)
                        return false;
                    if (there >= at.y - down && there <= top.y)
                        y = there;
                    break;
                }
            return true;
        }

        private static bool Blocks(Vector3Int cell, bool doors) => Full(cell) && !(doors && VbWorld.Block(VbWorld.Get(cell)) == VbData.Door);

        internal static float Top(Vector3Int cell) => (cell.y + (VbWorld.BlockAt(cell).shape == VbShape.Slab ? 0.5f : VbWorld.High(cell))) * VbWorld.Cell;

        /// <summary>If a body of this size fits with its feet here.</summary>
        internal static bool Fits(Vector3 feet, float height, bool doors = false)
        {
            Vector3Int cell = VbWorld.CellAt(feet + Vector3.up * 0.3f);
            for (int last = Mathf.FloorToInt((feet.y + Mathf.Max(0.35f, height - 0.1f)) / VbWorld.Cell); cell.y <= last; cell.y++)
                if (Blocks(cell, doors))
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
            {
                // No lamp is brighter than 15, so the others are too far
                float away = (VbWorld.Middle(lamp) - at).sqrMagnitude;
                if (away < 15f * 15f * VbWorld.Cell * VbWorld.Cell)
                    best = Mathf.Max(best, Light(VbWorld.Get(lamp)) - Mathf.Sqrt(away) / VbWorld.Cell);
            }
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
                VbTarget near = Targets[Dice.Next(Targets.Count)];
                if (VbRealm.Of(near.head) is VbRealm realm)
                {
                    if (!SpawnIn(realm, near.head, hostile < HostileCap, passive < PassiveCap))
                        continue;
                    return;
                }
                bool tired = VbTime.Tired(near.actor);
                Vector3 at = near.head + new Vector3(Mathf.Sin(angle) * far, Roll(-3f, 5f), Mathf.Cos(angle) * far);
                if (!Floor(at, 0f, 14f, out float y))
                    continue;
                at.y = y;
                if (NearestPlayer(at) < 9f || !Fits(at, 1.45f) || !VbWorld.Open(VbWorld.Get(VbWorld.CellAt(at + Vector3.up * 0.1f))) || VbWorld.Get(VbWorld.CellAt(at + Vector3.up * 0.1f)) != 0)
                    continue;
                bool covered = Covered(at + Vector3.up * 1.5f);
                VbMobKind kind = Local(VbWorld.CellAt(at), covered, hostile < HostileCap, passive < PassiveCap) ?? PickKind(Night, covered, tired, LampLight(at), hostile < HostileCap, passive < PassiveCap, (float)Dice.NextDouble(), (float)Dice.NextDouble());
                if (kind == VbMobKind.Fangs)
                    continue;
                Spawn(kind, at);
                return;
            }
        }

        /// <summary>One chunk in ten has slimes under the ground, and others have cats.</summary>
        internal static bool HasSlimes(Vector3Int cell) => VbRealm.Hash(cell.x >> 4, 0, cell.z >> 4, 60) % 10 == 0;
        internal static bool HasCats(Vector3Int cell) => VbRealm.Hash(cell.x >> 4, 0, cell.z >> 4, 61) % 10 == 0;

        private static VbMobKind? Local(Vector3Int cell, bool covered, bool hostile, bool passive)
        {
            if (covered && hostile && HasSlimes(cell) && Count(VbMobKind.Slime) < 4 && Chance(0.3f))
                return VbMobKind.Slime;
            return !covered && passive && HasCats(cell) && Count(VbMobKind.Cat) < 3 && Chance(0.2f) ? VbMobKind.Cat : (VbMobKind?)null;
        }

        private static bool SpawnIn(VbRealm realm, Vector3 head, bool hostile, bool passive)
        {
            float angle = Roll(0f, Mathf.PI * 2f), far = Roll(10f, 26f);
            Vector3 at = head + new Vector3(Mathf.Sin(angle) * far, Roll(-3f, 5f), Mathf.Cos(angle) * far);
            VbNether nether = realm as VbNether;
            bool fort = nether != null && Chance(0.5f);
            if (fort)
            {
                at = nether.OnBridge(Dice);
                far = Vector3.Distance(at, head);
                if (far < 9f || far > 30f)
                    return false;
            }
            if (!Floor(at, 0f, 14f, out at.y) || NearestPlayer(at) < 9f || !Fits(at, 1.45f) || VbWorld.Get(VbWorld.CellAt(at + Vector3.up * 0.1f)) != 0)
                return false;
            VbMobKind kind = nether == null ? hostile ? VbMobKind.Enderman : VbMobKind.Fangs : PickNether(VbWorld.Block(VbWorld.Get(VbWorld.CellAt(at + Vector3.down * 0.1f))), nether.Burns(at), hostile, passive, (float)Dice.NextDouble());
            if (kind == VbMobKind.Ghast)
                at.y += 4f;
            return kind != VbMobKind.Fangs && (kind != VbMobKind.Ghast || Count(kind) < 2 && VbMob.Room(at)) && (kind != VbMobKind.Blaze || Count(kind) < 4) && Spawn(kind, at) != null;
        }

        /// <summary>Fangs stands for nothing.</summary>
        internal static VbMobKind PickNether(byte ground, bool blazes, bool hostile, bool passive, float which)
        {
            if (ground == VbData.NetherBricks)
                return !hostile ? VbMobKind.Fangs : blazes ? VbMobKind.Blaze : which < 0.7f ? VbMobKind.WitherSkeleton : VbMobKind.Fangs;
            VbMobKind kind = ground == VbData.SoulSand ? which < 0.35f ? VbMobKind.Skeleton : which < 0.6f ? VbMobKind.Ghast : VbMobKind.Fangs : which < 0.45f ? VbMobKind.Piglin : which < 0.6f ? VbMobKind.MagmaCube : which < 0.75f ? VbMobKind.Ghast : VbMobKind.Fangs;
            return (kind == VbMobKind.Piglin ? passive : hostile) ? kind : VbMobKind.Fangs;
        }

        /// <summary>Hostile ones want the dark: night or a roof, and no lamp near. Phantoms only come out of the night sky to who did not sleep. Fangs stands for nothing.</summary>
        internal static VbMobKind PickKind(bool night, bool covered, bool tired, float lamp, bool hostile, bool passive, float luck, float which)
        {
            if ((night || covered) && lamp < 4f && hostile && luck < 0.7f)
            {
                if (!tired || !night || covered)
                    which *= 0.87f;
                // Few, but this is where pearls come from
                if (luck < 0.04f)
                    return VbMobKind.Enderman;
                return which < 0.32f ? VbMobKind.Zombie : which < 0.54f ? VbMobKind.Spider : which < 0.71f ? VbMobKind.Creeper : which < 0.87f ? VbMobKind.Skeleton : VbMobKind.Phantom;
            }
            if (passive && luck > (covered ? 0.9f : night ? 0.85f : 0.55f))
                return which < 0.222f ? VbMobKind.Chicken : which < 0.444f ? VbMobKind.Pig : which < 0.622f ? VbMobKind.Cow : which < 0.889f ? VbMobKind.Sheep : VbMobKind.Wolf;
            return VbMobKind.Fangs;
        }
        #endregion
    }

    public sealed partial class VbMob
    {
        internal const float DyingTime = 1f;
        private static readonly float[] turns = { 0f, 35f, -35f, 70f, -70f, 110f, -110f, 165f }, turnsKept = { 0f, 35f, 70f, 110f, 145f, -35f, -70f, -110f };

        private Vector3 home, goal, knock, velocity, detour, scare;
        private VbTarget target;
        private VbMob shooter;
        private bool hunting, grounded, stuckToWall, leaping, straight, swims, roams, flung;
        private float bornAt, poseAt, thinkAt, seenAt = -99f, nextAct, until, fall, safeUntil, pushUntil, detourUntil, detourFor = 0.6f, restUntil, burnAt, scaredUntil, fleeAt, flatAway, leapAt;
        private int side = 1, step, left;
        private byte stage;

        private float PoseTime => VbMobs.Now - poseAt;
        internal bool Flies => Kind == VbMobKind.Phantom || Kind == VbMobKind.EnderDragon || Kind == VbMobKind.Blaze || Kind == VbMobKind.Ghast;
        /// <summary>Bosses get angrier: 0, 1 or 2.</summary>
        public int Phase => PhaseOf(Health01);
        internal static int PhaseOf(float health) => health > 0.66f ? 0 : health > 0.33f ? 1 : 2;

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
                case VbMobKind.Wither:
                    return pose == VbMobPose.Open ? 1f : 0.1f;
                case VbMobKind.EnderDragon:
                    return pose == VbMobPose.Tired ? 1f : 0.5f;
                default:
                    return 1f;
            }
        }

        private float fireUntil;
        private int looting;

        internal bool Hit(float damage, Vector3 push, int actor, ulong magic, bool shot)
        {
            if (Dying || Gone || !Solid || VbMobs.Now < safeUntil)
                return false;
            looting = magic == 0 || Sort.side == VbMobSide.Boss ? 0 : VbMagic.Level(magic, VbSpell.Looting);
            if (VbMagic.Burn(magic) is float burn && burn > 0f)
                fireUntil = Mathf.Max(fireUntil, VbMobs.Now + burn);
            Vector3 way = Flat(push);
            foreach (VbTarget one in VbMobs.Targets)
                if (!shot && one.actor == actor && push != Vector3.zero && Flat(Position - one.head) is Vector3 away && away.sqrMagnitude > 0.01f)
                    way = away;
            bool again = VbMobs.Now < pushUntil;
            if (!Hurt(damage, way.normalized * VbGear.HitPush, actor))
                return false;
            if (again || push == Vector3.zero || Kind == VbMobKind.Enderman)
                return true;
            if (!shot)
            {
                int level = VbMagic.Level(magic, VbSpell.Knockback);
                Knock(push, 0.5f * (Flat(push).magnitude > VbGear.HitPush + (level + 0.5f) * 0.5f * VbGear.Unit ? level + 1 : level));
            }
            else if (VbMagic.Level(magic, VbSpell.Punch) is int punch && punch > 0)
                Toss((way.normalized * (0.6f * punch) + Vector3.up * 0.1f) * VbGear.Unit);
            return true;
        }

        /// <summary>No actor for falls, fire and explosions, which also ignore the short time it is safe after a hit.</summary>
        internal bool Hurt(float damage, Vector3 push, int? actor, VbMob by = null, bool blast = false)
        {
            if (Dying || Gone || !Solid || damage <= 0f || actor != null && VbMobs.Now < safeUntil)
                return false;
            float before = Health;
            Health -= damage * Taken(Kind, Pose);
            if (actor != null)
                safeUntil = VbMobs.Now + 0.2f;
            if (blast)
                Toss(push);
            else
                Shove(push);
            if (Health <= 0f)
            {
                Die(true);
                return true;
            }
            React(Pose, before);
            VbMobs.Tell(this, 1);
            scare = by?.Position ?? Position - push;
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
            if (Kind == VbMobKind.Enderman && actor != null)
                Dodge(actor.Value);
            if (Kind == VbMobKind.Wolf || Kind == VbMobKind.Piglin)
            {
                Mark(SitMark, false);
                if (by != null)
                    Hunt(by);
                else if (actor != null)
                    Rage(actor.Value);
                else
                    scaredUntil = VbMobs.Now + 6f;
            }
            else if (Sort.side == VbMobSide.Passive)
            {
                Mark(LoveMark | SitMark, false);
                scaredUntil = VbMobs.Now + 6f;
                SetPose(VbMobPose.Calm);
            }
            return true;
        }

        private void Die(bool loot)
        {
            Health = 0f;
            SetPose(VbMobPose.Dying);
            if (!flung)
                fall = Mathf.Max(fall, 0f);
            VbMobs.Tell(this, 2);
            if (loot)
                Loot();
        }

        private static readonly ushort[] rare = { VbData.IronBar, VbData.Carrot, VbData.Potato };

        private void Loot()
        {
            if (Baby)
                return;
            switch (Kind)
            {
                case VbMobKind.Blaze:
                    Drop(VbData.BlazeRod, 0, 1);
                    break;
                case VbMobKind.Ghast:
                    Drop(VbData.GhastTear, 0, 1);
                    Drop(VbData.BlastPowder, 0, 2);
                    break;
                case VbMobKind.Piglin:
                    Drop(VbData.RottenFlesh, 0, 1);
                    Drop(VbData.GoldNugget, 0, 1);
                    if (VbMobs.Dice.Next(1000) < 25 + 10 * looting)
                        VbWorld.AddDrop(new VbStack(VbData.GoldIngot), Center);
                    break;
                case VbMobKind.MagmaCube:
                    Drop(VbData.MagmaCream, 0, 1);
                    Split();
                    break;
                case VbMobKind.Slime:
                    if (Halved == 2)
                        Drop(VbData.Slimeball, 0, 2);
                    else
                        Halve();
                    break;
                case VbMobKind.Cat:
                    Drop(VbData.String, 0, 2);
                    break;
                case VbMobKind.SnowGolem:
                    looting = 0;
                    Drop(VbData.Snowball, 0, 15);
                    break;
                case VbMobKind.IronGolem:
                    looting = 0;
                    Drop(VbData.IronBar, 3, 5);
                    Drop(VbData.Poppy, 0, 2);
                    break;
                case VbMobKind.WitherSkeleton:
                    Drop(VbData.Ember, 0, 1);
                    Drop(VbData.Bone, 0, 2);
                    break;
                case VbMobKind.Sheep:
                    Drop(VbData.Mutton, 1, 2);
                    if (!Shorn)
                        VbWorld.AddDrop(new VbStack(VbData.Wool), Center);
                    break;
                case VbMobKind.Cow:
                    Drop(VbData.Hide, 1, 2);
                    Drop(VbData.RawMeat, 1, 3);
                    break;
                case VbMobKind.Chicken:
                    Drop(VbData.Tuft, 0, 2);
                    Drop(VbData.RawChicken, 1, 1);
                    break;
                case VbMobKind.Pig:
                    Drop(VbData.RawPorkchop, 1, 3);
                    Drop(VbData.Truffle, 0, 1);
                    break;
                case VbMobKind.Zombie:
                    Drop(VbData.Stick, 0, 2);
                    Drop(VbData.Ember, 0, 1);
                    if (VbMobs.Dice.Next(1000) < 25 + 10 * looting)
                        VbWorld.AddDrop(new VbStack(rare[VbMobs.Dice.Next(rare.Length)]), Center);
                    break;
                case VbMobKind.Skeleton:
                    Drop(VbData.Thorn, 1, 4);
                    Drop(VbData.Bone, 0, 2);
                    break;
                case VbMobKind.Creeper:
                    Drop(VbData.BlastPowder, 1, 2);
                    break;
                case VbMobKind.Spider:
                    Drop(VbData.String, 0, 2);
                    if (VbMobs.Dice.Next(3) == 0)
                        Drop(VbData.SpiderEye, 1, 1);
                    break;
                case VbMobKind.Phantom:
                    Drop(VbData.PhantomMembrane, 0, 1);
                    break;
                case VbMobKind.Enderman:
                    Drop(VbData.EnderPearl, 0, 1);
                    break;
                case VbMobKind.Wither:
                case VbMobKind.EnderDragon:
                    Drop(VbData.AncientHeart, 1, 1);
                    Drop(VbData.Sunstone, 2, 3);
                    break;
            }
        }

        private void Drop(ushort id, int least, int most)
        {
            int count = VbMobs.Dice.Next(least, most + 1) + VbMobs.Dice.Next(looting + 1);
            if (VbMobs.Now < fireUntil && VbVillage.Meat(id) && VbData.Item(id).cooked is ushort roast && roast != 0)
                id = roast;
            if (count > 0)
                VbWorld.AddDrop(new VbStack(id, count), Center + new Vector3(VbMobs.Roll(-0.3f, 0.3f), 0f, VbMobs.Roll(-0.3f, 0.3f)));
        }

        private void Strike(VbTarget who, float damage, float power)
        {
            Vector3 way = Kind == VbMobKind.Arrow || Kind == VbMobKind.Fireball ? velocity : who.head - Center;
            way.y = 0f;
            Vector3 push = way.normalized * power + Vector3.up * (power * 0.4f);
            if (prey != null && who.actor == -prey.Id)
            {
                if (Kind == VbMobKind.IronGolem)
                    Fling(prey);
                else
                    prey.Hurt(damage, push, null, this);
                return;
            }
            VbMobs.Bite(who.actor, damage, Sort.name, push);
            VbMobs.Rally(who.actor, shooter ?? this);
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
                if (Kind == VbMobKind.EndCrystal && stage == 0)
                    Burst();
                if (PoseTime > DyingTime)
                    Gone = true;
                else if (Sort.side != VbMobSide.Thing && Sort.side != VbMobSide.Boss)
                    Tumble(seconds, grounded);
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
            if (prey != null && hunting)
                target = prey.AsPrey;

            bool stood = grounded;
            grounded &= !flung;
            if (!Breeds || !Family(seconds))
                switch (Kind)
                {
                    case VbMobKind.Cow: TickCow(seconds); break;
                    case VbMobKind.Chicken: TickChicken(seconds); break;
                    case VbMobKind.Pig: TickPig(seconds); break;
                    case VbMobKind.Zombie: TickZombie(seconds); break;
                    case VbMobKind.Skeleton: TickSkeleton(seconds); break;
                    case VbMobKind.Creeper: TickCreeper(seconds); break;
                    case VbMobKind.Spider: TickSpider(seconds); break;
                    case VbMobKind.Phantom: TickPhantom(seconds); break;
                    case VbMobKind.Wither: TickWither(seconds); break;
                    case VbMobKind.EnderDragon: TickEnderDragon(seconds); break;
                    case VbMobKind.Villager: TickVillager(seconds); break;
                    case VbMobKind.Wolf: TickWolf(seconds); break;
                    case VbMobKind.Sheep: TickSheep(seconds); break;
                    case VbMobKind.Blaze: TickBlaze(seconds); break;
                    case VbMobKind.Ghast: TickGhast(seconds); break;
                    case VbMobKind.Piglin: TickPiglin(seconds); break;
                    case VbMobKind.MagmaCube: TickMagmaCube(seconds); break;
                    case VbMobKind.WitherSkeleton: TickZombie(seconds); break;
                    case VbMobKind.Enderman: TickEnderman(seconds); break;
                    case VbMobKind.SnowGolem: TickSnowGolem(seconds); break;
                    case VbMobKind.IronGolem: TickIronGolem(seconds); break;
                    case VbMobKind.Cat: TickCat(seconds); break;
                    case VbMobKind.Slime: TickSlime(seconds); break;
                }
            if (Gone || Dying || Kind == VbMobKind.Wither)
                return;
            if (!Flies && !stuckToWall)
            {
                if (!flung)
                    Spread(seconds);
                Tumble(seconds, stood);
            }
            Elements(seconds);
        }

        #region Senses
        internal void Forgive(int actor)
        {
            if (Angry && grudge == actor)
                Mark(AngryMark, false);
            if (hunting && prey == null && target.actor == actor)
            {
                hunting = false;
                seenAt = -99f;
                thinkAt = 0f;
            }
        }

        private void Look()
        {
            bool boss = Sort.side == VbMobSide.Boss;
            float near = float.MaxValue, best = boss ? 50f : Kind == VbMobKind.Ghast ? 32f : Kind == VbMobKind.Enderman ? StareFar : Golem ? 8f : hunting ? 24f : 15f;
            bool found = false;
            if (prey != null && (prey.Gone || prey.Dying || (prey.Position - Position).sqrMagnitude > 400f))
            {
                prey = null;
                hunting = false;
            }
            if (Kind == VbMobKind.Villager)
                Fear();
            foreach (VbTarget one in VbMobs.Targets)
            {
                float away = Vector3.Distance(one.head, Position);
                near = Mathf.Min(near, away);
                float score = hunting && one.actor == target.actor ? away * 0.7f : away;
                if (one.creative || (Sort.side == VbMobSide.Passive || Kind == VbMobKind.Enderman) && (!Angry || one.actor != grudge) || score >= best || !boss && !VbMobs.Sees(Position + Vector3.up * (Sort.height * 0.85f), one.head))
                    continue;
                best = score;
                target = one;
                found = true;
            }
            if (found)
                prey = null;
            if (Preys)
                foreach (VbMob mob in VbMobs.All)
                {
                    float away = mob.Dying || !Wants(mob) ? best : Vector3.Distance(mob.Center, Position) * (prey == mob ? 0.7f : 1f);
                    if (away >= best || !VbMobs.Sees(Position + Vector3.up * (Sort.height * 0.85f), mob.Center))
                        continue;
                    best = away;
                    prey = mob;
                    target = mob.AsPrey;
                    found = true;
                }
            else if (prey != null)
            {
                target = prey.AsPrey;
                found = true;
            }
            if (found)
                seenAt = VbMobs.Now;
            hunting = found || hunting && VbMobs.Now < seenAt + 8f;

            if (VbMobs.Targets.Count == 0)
                return;
            bool stray = Sort.side == VbMobSide.Hostile && !hunting && near > 16f && !VbMobs.Night && VbMobs.Now > bornAt + 20f;
            if (near > (boss ? 90f : 60f) && !Tame && !Golem && Kind != VbMobKind.Villager || stray && VbMobs.Chance(0.02f))
                Gone = true;
        }

        private void Elements(float seconds)
        {
            ushort value = VbWorld.Get(VbWorld.CellAt(Position + Vector3.up * 0.2f));
            byte around = VbWorld.Block(value);
            if (around == VbData.Water && !Flies)
            {
                fall = 0f;
                if (!swims)
                    Position += Vector3.up * (0.9f * seconds);
            }
            if (around == VbData.Water)
                fireUntil = 0f;
            if (VbMobs.Now < burnAt)
                return;
            burnAt = VbMobs.Now + 1f;
            if (Fireproof)
            {
                if (Kind == VbMobKind.Blaze && around == VbData.Water)
                    Hurt(1f, Vector3.zero, null);
                return;
            }
            if (around == VbData.Magma)
                Hurt(4f, Vector3.zero, null);
            else if (around == VbData.Fire)
            {
                fireUntil = VbMobs.Now + 8f;
                Hurt(1f, Vector3.zero, null);
            }
            else if (around == VbData.Campfire && VbMusic.Burns(VbWorld.Meta(value)))
                Hurt(1f, Vector3.zero, null);
            else if ((Kind == VbMobKind.Zombie || Kind == VbMobKind.Skeleton || Kind == VbMobKind.Phantom) && !VbMobs.Night && around != VbData.Water && VbRealm.Of(Position) == null && !VbMobs.Covered(Position + Vector3.up * Sort.height))
                Hurt(2f, Vector3.zero, null);
            else if (VbMobs.Now < fireUntil)
                Hurt(1f, Vector3.zero, null);
        }
        #endregion

        #region Walking
        private bool Move(Vector3 way, float drop, bool blind = false)
        {
            float length = way.magnitude;
            if (length < 0.0005f)
                return false;
            if (flung)
                return true;
            Vector3 next = Position + way, ahead = next + way / length * (Sort.radius * 0.6f);
            if (Kind == VbMobKind.Villager)
                OpenDoor(ahead);
            bool floor = VbMobs.Floor(ahead, Sort.step, drop, out float y);
            if (VbPaths.Surface(ahead, drop, out float top) && !(y > top))
                y = top;
            else if (!floor)
                return false;
            if (!blind && VbPaths.Hot(new Vector3(ahead.x, y, ahead.z)) && !VbPaths.Hot(Position))
                return false;
            if (Kind != VbMobKind.MagmaCube && VbWorld.Block(VbWorld.Get(VbWorld.CellAt(new Vector3(ahead.x, y + 0.2f, ahead.z)))) == VbData.Magma && VbWorld.Block(VbWorld.Get(VbWorld.CellAt(Position + Vector3.up * 0.2f))) != VbData.Magma)
                return false;
            float rise = Mathf.Max(0f, y - Position.y);
            if (!VbMobs.Fits(new Vector3(ahead.x, Mathf.Max(y, Position.y), ahead.z), Sort.height))
                return false;
            float ball = Mathf.Min(Sort.radius * 0.8f, 0.25f);
            if (VbPaths.Wall(Position + Vector3.up * rise, way / length, length + Sort.radius * 0.6f, ball))
                return false;
            Position = next;
            return true;
        }

        private void Settle(float seconds)
        {
            swims = VbPaths.Surface(Position, 0f, out float top);
            if (swims)
            {
                fall = 0f;
                grounded = flung = false;
                Position = new Vector3(Position.x, Mathf.MoveTowards(Position.y, top, 1.5f * seconds), Position.z);
                return;
            }
            float below = flung ? fall * seconds + 0.001f : Mathf.Max(0.12f, fall * seconds + 0.05f);
            // With a block at its head the first look finds nothing, and it would fall through the floor
            if (fall >= 0f && (VbMobs.Floor(Position, Sort.step, below, out float y) || VbMobs.Floor(Position, 0.05f, below, out y)))
            {
                Position = new Vector3(Position.x, y, Position.z);
                grounded = true;
                flung = false;
                if (fall > 11f && !Golem && Kind != VbMobKind.Cat)
                    Hurt(fall - 11f, Vector3.zero, null);
                fall = 0f;
                return;
            }
            grounded = false;
            if (VbMobs.Full(VbWorld.CellAt(Position + Vector3.up * 0.05f)))
            {
                // Somebody built on it
                fall = 0f;
                Position += Vector3.up * (2f * seconds);
                return;
            }
            float now = fall;
            fall = flung ? (fall + 0.08f * VbGear.Unit) * 0.98f : now = Mathf.Min(fall + 14f * seconds, 25f);
            Vector3 next = Position + Vector3.down * (now * seconds);
            if (now < 0f && (VbMobs.Full(VbWorld.CellAt(next + Vector3.up * Sort.height)) || flung && VbMobs.Map(Center, Vector3.up, Sort.height * 0.5f - now * seconds, 0f, out _, out _)))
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
                roams = !VbMobs.Chance(0.45f);
                until = VbMobs.Now + VbMobs.Roll(2f, 6f);
                Vector3 back = Flat(home - Position);
                roams = roams && Pick(back.sqrMagnitude > 225f ? back.normalized : Vector3.zero, 5f, 0.6f);
            }
            roams = roams && Seek(goal, speed, seconds, 0.6f);
        }

        /// <summary>Somewhere it can walk to, that way or anywhere. The gentle ones like grass.</summary>
        private bool Pick(Vector3 way, float far, float drop)
        {
            bool found = false;
            for (int i = 0; i < 6 && !VbPaths.Busy; i++)
            {
                Vector3 go = way == Vector3.zero ? Turned(Vector3.forward, VbMobs.Roll(0f, 360f)) : Turned(way, VbMobs.Roll(-20f, 20f) * (i + 1));
                Vector3 there = VbPaths.Foot(Position + go * (far * (1f - i * 0.13f)) + Vector3.up);
                bool grass = Sort.side != VbMobSide.Passive || Grass(VbWorld.CellAt(there + Vector3.down * 0.1f));
                if (found && !grass || !VbPaths.Clear(this, Position, there, drop))
                    continue;
                goal = there;
                found = true;
                if (grass)
                    break;
            }
            return found;
        }

        internal VbTrail Trail => route ??= new VbTrail();
        private VbTrail route;

        /// <summary>Walks there the best way it can find. False when it is there or can not get any nearer.</summary>
        private bool Seek(Vector3 there, float speed, float seconds, float drop = 1.1f)
        {
            VbTrail way = Trail;
            if (!grounded && fall > 2f)
                return true;
            if (VbMobs.Now >= way.lookAt && (grounded || swims) && !VbPaths.Busy)
            {
                way.lookAt = VbMobs.Now + 0.6f;
                Plan(way, there, drop);
            }
            // Spiders climb what they know no way around
            if (VbMobs.Now < way.feelUntil || Kind == VbMobKind.Spider && !way.direct && !way.whole && Flat(there - Position).sqrMagnitude > 0.1f)
                return Walk(there - Position, speed, seconds, way.known ? drop : 1.1f);
            while (!way.direct && way.at < way.count && Flat(way.points[way.at] - Position).sqrMagnitude < 0.0225f && Mathf.Abs(way.points[way.at].y - Position.y) < 0.7f)
            {
                way.at++;
                way.near = float.MaxValue;
                Shorten(way);
            }
            bool last = way.direct || way.at >= way.count;
            if (last && !way.direct && !way.whole)
            {
                Face(there - Position);
                return way.waits || !way.known;
            }
            Vector3 to = Flat((last ? there : way.points[way.at]) - Position);
            float far = to.magnitude;
            if (far < 0.1f)
                return !last;
            if (!grounded || far < way.near - 0.05f)
            {
                way.near = far;
                way.nearAt = VbMobs.Now;
            }
            Vector3 go = to / far * Mathf.Min(far, speed * seconds);
            bool moves = Move(go, drop);
            for (int i = 1; i < 5 && !moves; i++)
                moves = Move(Turned(go, turns[i] * side), drop);
            Face(to);
            if (VbMobs.Now < way.nearAt + 0.8f)
                return true;
            way.near = float.MaxValue;
            way.nearAt = VbMobs.Now;
            if (last && !way.direct)
                return false;
            // The cells say it fits but the map does not
            if (++way.fails > 1)
            {
                way.fails = 0;
                way.feelUntil = VbMobs.Now + 1.5f;
            }
            way.Drop();
            return true;
        }

        private void Shorten(VbTrail way)
        {
            while (way.at + 1 < way.count && !VbPaths.Busy && VbPaths.Clear(this, Position, way.points[way.at + 1], way.drop))
                way.at++;
        }

        private void Plan(VbTrail way, Vector3 there, float drop)
        {
            Vector3 foot = VbPaths.Foot(there);
            way.drop = drop;
            bool moved = (foot - way.goal).sqrMagnitude > 0.3f;
            if (VbPaths.Clear(this, Position, foot, drop))
            {
                if (!way.direct)
                    way.near = float.MaxValue;
                way.Drop();
                way.direct = true;
                way.goal = foot;
                return;
            }
            if (way.direct)
                way.Drop();
            if (way.waits)
                return;
            if (way.known && way.whole)
            {
                if (moved && way.count > 0 && way.count < VbPaths.Longest && VbPaths.Clear(this, way.points[way.count - 1], foot, drop))
                {
                    way.points[way.count++] = foot;
                    way.goal = foot;
                    moved = false;
                }
                if (!moved && way.at < way.count && VbPaths.Clear(this, Position, way.points[way.at], drop, true))
                {
                    Shorten(way);
                    return;
                }
                if (!moved && way.at >= way.count && way.version == VbPaths.Version)
                    return;
            }
            // Nothing changed, so there is still no better place to stand
            if (way.known && (!moved && !way.whole && way.version == VbPaths.Version && VbMobs.Now < way.again + 20f || VbMobs.Now < way.again))
                return;
            way.goal = foot;
            VbPaths.Ask(this);
        }

        /// <summary>They do not stand in each other.</summary>
        private void Spread(float seconds)
        {
            if (Sits && !hunting || served || Pose == VbMobPose.Swell || Pose == VbMobPose.Feed || Pose == VbMobPose.Dig)
                return;
            Vector3 push = Vector3.zero;
            foreach (VbMob other in VbMobs.All)
            {
                if (other == this || other.Sort.side == VbMobSide.Thing || other.Flies || other.Dying)
                    continue;
                Vector3 way = Position - other.Position;
                float near = (Sort.radius + other.Sort.radius) * 0.9f, away = way.x * way.x + way.z * way.z;
                if (away >= near * near || Mathf.Abs(way.y) > 0.8f)
                    continue;
                away = Mathf.Sqrt(away);
                push += (away > 0.01f ? Flat(way) / away : Turned(Vector3.forward, Id * 77f)) * (1f - away / near);
            }
            if (push != Vector3.zero)
                Move(Vector3.ClampMagnitude(push, 1f) * (1.5f * seconds), 0.6f);
        }

        private bool Scared => VbMobs.Now < scaredUntil;
        /// <summary>Runs away this many times faster than it walks. False when nothing scares it.</summary>
        private bool Flees(float times, float seconds)
        {
            if (!Scared)
                return false;
            if (VbMobs.Now >= fleeAt)
            {
                fleeAt = VbMobs.Now + 1.5f;
                Vector3 away = Flat(Position - scare).normalized;
                bool flees = Pick(away, 7f, 2f) && Flat(goal - scare).sqrMagnitude > Flat(Position - scare).sqrMagnitude + 1f;
                // Out of a corner, past who scares it
                if (!flees)
                    goal = VbPaths.Foot(Position + Turned(away, VbMobs.Roll(60f, 300f)) * 7f + Vector3.up);
                roams = false;
            }
            if (!Seek(goal, Sort.speed * times, seconds, 2f))
                fleeAt = Mathf.Min(fleeAt, VbMobs.Now + 0.2f);
            return true;
        }
        #endregion

        #region The gentle ones
        private void TickCow(float seconds)
        {
            if (Flees(3.6f, seconds))
                return;
            if (Pose == VbMobPose.Feed)
            {
                if (PoseTime < 3f)
                    return;
                SetPose(VbMobPose.Calm);
                nextAct = 0f;
            }
            if (nextAct == 0f)
                nextAct = VbMobs.Now + VbMobs.Roll(8f, 30f);
            if (grounded && VbMobs.Now > nextAct)
                SetPose(VbMobPose.Feed);
            else
                Wander(Sort.speed, seconds);
        }

        private void TickChicken(float seconds)
        {
            if (!Baby)
                Lay();
            if (!Scared && !InLove)
                foreach (VbTarget one in VbMobs.Targets)
                    if ((one.head - Position).sqrMagnitude < 4f)
                    {
                        scare = one.head;
                        scaredUntil = VbMobs.Now + 1.5f;
                    }
            if (!Flees(2.3f, seconds))
                Wander(Sort.speed, seconds);
        }

        private void TickPig(float seconds)
        {
            if (Flees(2.6f, seconds))
                return;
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

        private bool Near(float reach) => VbMobs.Now < seenAt + 0.7f && Touches(target.head, reach);

        private void TickZombie(float seconds)
        {
            if (Melee(0.7f, 0.45f, 0.8f))
                return;
            if (!hunting)
                Wander(Sort.speed * 0.4f, seconds);
            else if (Near(0.45f) || !Seek(target.head, Sort.speed, seconds, 3f))
                Face(target.head - Position);
        }

        // Rooted is how it stands with the bow up. It keeps walking while it aims and draws
        private void TickSkeleton(float seconds)
        {
            float away = hunting ? Vector3.Distance(target.head, Center) : 99f;
            bool sees = hunting && VbMobs.Now < seenAt + 0.7f;
            if (Pose == VbMobPose.Calm)
            {
                if (sees && away < 9f)
                {
                    SetPose(VbMobPose.Rooted);
                    nextAct = Mathf.Max(nextAct, VbMobs.Now + 0.5f);
                }
                else if (hunting)
                {
                    if (!Seek(target.head, Sort.speed, seconds, 2f))
                        Face(target.head - Position);
                }
                else
                    Wander(Sort.speed * 0.6f, seconds);
                return;
            }
            if (Pose == VbMobPose.Strike)
            {
                if (PoseTime > 0.3f)
                    SetPose(VbMobPose.Rooted);
            }
            else if (!sees || away > 12f)
            {
                SetPose(VbMobPose.Calm);
                return;
            }
            else if (Pose == VbMobPose.Windup && PoseTime >= VbSkeleton.Draw)
            {
                SetPose(VbMobPose.Strike);
                Shoot();
                nextAct = VbMobs.Now + VbMobs.Roll(1f, 1.8f);
            }
            else if (Pose == VbMobPose.Rooted && VbMobs.Now >= nextAct)
                SetPose(VbMobPose.Windup);

            Vector3 to = Flat(target.head - Position);
            if (to.sqrMagnitude > 0.01f)
            {
                to = to.normalized;
                if (VbMobs.Now >= until)
                {
                    until = VbMobs.Now + VbMobs.Roll(1f, 3f);
                    side = VbMobs.Chance(0.5f) ? 1 : -1;
                }
                Vector3 back = away < 3.5f ? -to * 1.4f : away > 7f ? to : Vector3.zero, go = (Turned(to, 90f * side) + back).normalized * (Sort.speed * (away < 3.5f ? 0.9f : 0.55f) * seconds);
                // Not behind a corner, where it has no shot
                if (!VbMobs.Sees(Position + go + Vector3.up * (Sort.height * 0.85f), target.head) || !Move(go, 1.1f))
                {
                    side = -side;
                    if (back != Vector3.zero)
                        Move(back.normalized * go.magnitude, 1.1f);
                }
            }
            Face(to, 20f);
        }

        internal void Launch(Vector3 speed) => velocity = speed;

        private void Shoot()
        {
            Vector3 mouth = Position + Vector3.up * (Sort.height * 0.75f) + Forward * 0.45f, way = target.head + Vector3.down * 0.1f - mouth;
            float time = way.magnitude / 11f;
            VbMob arrow = VbMobs.Spawn(VbMobKind.Arrow, mouth, Facing);
            if (arrow == null)
                return;
            arrow.shooter = this;
            arrow.velocity = way / Mathf.Max(time, 0.05f) + Vector3.up * (ArrowFall * 0.5f * time);
        }

        private void TickCreeper(float seconds)
        {
            float away = hunting ? Vector3.Distance(target.head, Center) : 99f;
            bool sees = VbMobs.Now < seenAt + 0.7f;
            if (Pose == VbMobPose.Swell)
            {
                Face(target.head - Position);
                if (away > 3.4f || !sees)
                {
                    SetPose(VbMobPose.Calm);
                    nextAct = VbMobs.Now + 0.8f;
                }
                else if (PoseTime > 1.4f)
                {
                    Die(false);
                    VbMobs.Tell(this, 3);
                    VbWorld.Explode(Position + Vector3.up * 0.1f, 3f, Sort.damage);
                }
                return;
            }
            if (sees && away < 1.7f && VbMobs.Now > nextAct)
                SetPose(VbMobPose.Swell);
            else if (FearsCats(3f) && Flees(1.2f, seconds))
                return;
            else if (hunting)
            {
                if (!Seek(target.head, Sort.speed, seconds, 3f))
                    Face(target.head - Position);
            }
            else
                Wander(Sort.speed * 0.4f, seconds);
        }

        private bool WallAhead(Vector3 way, float up) => VbMobs.Full(VbWorld.CellAt(Position + Vector3.up * up + way * (Sort.radius + 0.25f))) || VbMobs.Full(VbWorld.CellAt(Position + Vector3.up * up + way * 0.3f))
            || VbMobs.Map(Position + Vector3.up * up, way, Sort.radius + 0.35f, 0f, out _, out Vector3 normal) && normal.y < 0.5f;

        /// <summary>Pulls it to the wall it climbs, so its feet are on it.</summary>
        private void Cling(Vector3 way, float most)
        {
            Vector3 from = Position + Vector3.up * 0.1f;
            float gap = VbMobs.Map(from, way, Sort.radius + 0.35f, 0f, out Vector3 point, out _) ? Flat(point - from).magnitude : Sort.radius + 0.35f;
            for (float at = 0f; at < gap; at += 0.05f)
                if (VbMobs.Full(VbWorld.CellAt(from + way * at)))
                    gap = at;
            Position += way * Mathf.Clamp(gap - 0.06f, 0f, most);
        }

        private void TickSpider(float seconds)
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
                    Cling(way, 0.15f);
                    return;
                }
                else
                {
                    restUntil = VbMobs.Now + 3f;
                    Position -= way * 0.3f;
                }
                stuckToWall = false;
                SetPose(VbMobPose.Calm);
                return;
            }
            if (leaping)
            {
                leaping = !grounded;
                if (leaping)
                {
                    Move(velocity * seconds, 5f, true);
                    if (VbMobs.Now >= nextAct && Touches(target.head, 0.3f) && VbMobs.Sees(Center, target.head))
                    {
                        SetPose(VbMobPose.Strike);
                        Strike(target, Sort.damage, 4f);
                        nextAct = VbMobs.Now + 0.7f;
                        velocity *= 0.3f;
                    }
                    return;
                }
            }
            if (Melee(0.45f, 0.25f, 0.7f))
                return;
            if (!hunting)
            {
                Wander(Sort.speed * 0.4f, seconds);
                return;
            }
            Vector3 to = Flat(target.head - Position);
            if (to.sqrMagnitude > 0.01f && grounded && VbMobs.Now > restUntil && !Trail.whole && WallAhead(to.normalized, 0.75f) && !Move(to.normalized * (Sort.speed * seconds), 3f))
            {
                Facing = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                stuckToWall = true;
                fall = 0f;
                SetPose(VbMobPose.Climb);
                return;
            }
            float far = to.magnitude;
            if (grounded && far > 1.3f && far < 2.8f && VbMobs.Now > leapAt && VbMobs.Now < seenAt + 0.7f && !VbMobs.Full(VbWorld.CellAt(Position + Vector3.up)) && VbMobs.Sees(Center, target.head))
            {
                leapAt = VbMobs.Now + VbMobs.Roll(2.5f, 5f);
                leaping = true;
                velocity = to / far * Mathf.Max(3.2f, far * 1.9f);
                fall = -3.6f;
                Face(to, 360f);
                return;
            }
            if (!Near(0.25f) && !Seek(target.head, Sort.speed, seconds, 5f))
                Face(to);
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

        private void TickPhantom(float seconds)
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
            if (dive && FearsCats(8f))
            {
                restUntil = VbMobs.Now + 1f;
                dive = false;
            }
            float wave = VbMobs.Now * 0.8f + Id;
            Vector3 around = (hunting ? target.head : home) + new Vector3(Mathf.Sin(wave) * 3.5f, 2.4f + Mathf.Sin(wave * 1.7f) * 0.5f, Mathf.Cos(wave) * 3.5f);
            Fly(dive ? target.head + Vector3.down * 0.4f : around, dive ? Sort.speed * 1.5f : Sort.speed * 0.6f, 7f, seconds);
            if (dive && Vector3.Distance(Center, target.head) < 0.8f)
            {
                SetPose(VbMobPose.Strike);
                Strike(target, Sort.damage, 4f);
                restUntil = VbMobs.Now + VbMobs.Roll(4f, 7f);
            }
            else if (dive && VbMobs.Now > restUntil + 5f)
                restUntil = VbMobs.Now + 3f;
        }
        #endregion

        #region Wither
        private const float Arena = 10f, Hover = 0.6f;
        private const int FangLine = 8;

        internal static float OpenTime(int phase) => 7f - phase;

        // Skulls, fangs and Zombies, lines of fangs, then it is open for a while, and again
        private void TickWither(float seconds)
        {
            int phase = Phase;
            if (hunting && Pose != VbMobPose.Open)
                Face(target.head - Position, 5f);
            Drift(phase, seconds);
            switch (Pose)
            {
                case VbMobPose.Calm:
                    if (!hunting)
                        return;
                    if (Flat(target.head - Position).magnitude < 1.8f && VbMobs.Now > restUntil)
                    {
                        // A push, so nobody stands right under it the whole time
                        restUntil = VbMobs.Now + 5f;
                        foreach (VbTarget one in VbMobs.Targets)
                            if (!one.creative && Flat(one.head - Position).magnitude < 2.2f && one.head.y < Position.y + 3f)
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
                    left = step == 1 ? 4 + phase * 2 : 1 + phase;
                    stage = 0;
                    nextAct = VbMobs.Now + 0.7f;
                    SetPose(step == 1 ? VbMobPose.Windup : step == 2 ? VbMobPose.Strike : VbMobPose.Sweep);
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
                    Shoot(left % 3, left % 3 == 0 ? target : Anyone(), 5f + phase);
                    break;
                case VbMobPose.Strike:
                    if (PoseTime < 0.9f)
                        return;
                    for (int i = VbMobs.Count(VbMobKind.Zombie); i < 2 + phase; i++)
                    {
                        Vector3 at = Position + Turned(Vector3.forward, VbMobs.Roll(0f, 360f)) * VbMobs.Roll(3f, 5f);
                        if (VbMobs.Floor(at, 1.5f, 3f, out float y))
                            VbMobs.Spawn(VbMobKind.Zombie, new Vector3(at.x, y, at.z));
                    }
                    Ring(6, 1.8f);
                    if (phase > 0)
                        Ring(10, 3.2f);
                    SetPose(VbMobPose.Calm);
                    break;
                case VbMobPose.Sweep:
                    if (VbMobs.Now < nextAct)
                        return;
                    if (left <= 0)
                    {
                        SetPose(VbMobPose.Calm);
                        return;
                    }
                    if (stage == 0)
                    {
                        detour = Flat(Anyone().head - Position);
                        if (detour.magnitude < 2f)
                        {
                            Ring(5, 1.1f);
                            Ring(8, 2.2f);
                            left--;
                            nextAct = VbMobs.Now + 1f;
                            return;
                        }
                        detour.Normalize();
                    }
                    // One after the other, in one line or a fan of two or three when it is angry
                    for (int i = 0; i <= phase; i++)
                    {
                        Vector3 way = Turned(detour, (i - phase * 0.5f) * 30f);
                        Bite(Position + way * (1.2f + stage * 1.2f), way);
                    }
                    nextAct = VbMobs.Now + 0.09f;
                    if (++stage < FangLine)
                        return;
                    stage = 0;
                    left--;
                    nextAct = VbMobs.Now + 1f + phase * 0.7f;
                    break;
                case VbMobPose.Open:
                    if (PoseTime > OpenTime(phase))
                        SetPose(VbMobPose.Calm);
                    break;
            }
        }

        // Slowly after its prey, never far from where it was called, and low when it is open
        private void Drift(int phase, float seconds)
        {
            bool open = Pose == VbMobPose.Open;
            Vector3 there = home;
            if (hunting)
            {
                there = target.head + Flat(Position - target.head).normalized * 3f;
                if (Flat(target.head - Position).magnitude < 3f)
                    there = Position;
            }
            Vector3 way = Flat(home + Vector3.ClampMagnitude(Flat(there - home), Arena) - Position);
            if (!open && way.sqrMagnitude > 0.01f)
            {
                way = Vector3.ClampMagnitude(way, Sort.speed * (1f + phase * 0.35f) * seconds);
                if (!Glides(way) && !Glides(Turned(way, 60f * side)) && !Glides(Turned(way, -60f * side)))
                    side = -side;
            }
            if (!VbMobs.Floor(Position, 0.5f, 8f, out float y))
                return;
            float high = Mathf.MoveTowards(Position.y, y + (open ? 0.15f : Hover), 0.9f * seconds);
            Vector3 up = new Vector3(Position.x, high, Position.z);
            if (high <= Position.y || VbMobs.Fits(up, Sort.height) && !VbMobs.Map(Center, Vector3.up, Sort.height * 0.5f + 0.1f, 0f, out _, out _))
                Position = up;
        }

        private bool Glides(Vector3 way)
        {
            Vector3 next = Position + way, ahead = next + way.normalized * Sort.radius;
            if (!VbMobs.Floor(next, 0.5f, 4f, out _) || !VbMobs.Fits(ahead, Sort.height) || VbMobs.Map(Center, way.normalized, way.magnitude + 0.15f, Sort.radius, out _, out _))
                return false;
            Position = next;
            return true;
        }

        private VbTarget Anyone()
        {
            VbTarget best = target;
            int seen = 0;
            foreach (VbTarget one in VbMobs.Targets)
                if (!one.creative && (one.head - Position).sqrMagnitude < 2500f && VbMobs.Dice.Next(++seen) == 0)
                    best = one;
            return best;
        }

        // Out of the middle, the right or the left head
        private void Shoot(int which, VbTarget who, float speed)
        {
            Vector3 mouth = Position + Vector3.up * (which == 0 ? 1.5f : 1.3f) + Turned(new Vector3(which == 0 ? 0f : which == 1 ? 0.56f : -0.56f, 0f, 0.35f), Facing);
            VbMob skull = VbMobs.Spawn(VbMobKind.WitherSkull, mouth, Facing);
            if (skull == null)
                return;
            skull.velocity = (who.head + Vector3.down * 0.15f - mouth).normalized * speed;
            skull.straight = true;
        }

        private void Ring(int count, float far)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 way = Turned(Forward, i * 360f / count);
                Bite(Position + way * far, way);
            }
        }

        private void Bite(Vector3 at, Vector3 way)
        {
            if (VbMobs.Floor(at, 0.9f, 4f, out float y))
                VbMobs.Spawn(VbMobKind.Fangs, new Vector3(at.x, y, at.z), Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg);
        }
        #endregion

        #region Ender Dragon
        private void TickEnderDragon(float seconds)
        {
            int phase = Phase;
            Vector3 head = hunting ? target.head : home + Vector3.up;
            Heal(seconds);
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
                        VbMob skull = VbMobs.Spawn(VbMobKind.WitherSkull, Position, VbMobs.Roll(0f, 360f));
                        if (skull != null)
                        {
                            float time = Mathf.Sqrt(2f * Mathf.Max(1f, Position.y - head.y) / SkullFall);
                            skull.velocity = Vector3.ClampMagnitude(Flat(head - Position) / time, 9f) + new Vector3(VbMobs.Roll(-0.8f, 0.8f), 0f, VbMobs.Roll(-0.8f, 0.8f));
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
        private const float ArrowFall = 5f, SkullFall = 8f;

        private void TickThing(float seconds)
        {
            if (Kind == VbMobKind.Thrown)
            {
                TickThrown();
                return;
            }
            if (Kind == VbMobKind.EndCrystal)
                return;
            if (Kind == VbMobKind.EnderEye)
            {
                TickEnderEye(seconds);
                return;
            }
            float age = VbMobs.Now - bornAt;
            if (Kind == VbMobKind.Fangs)
            {
                if (Pose == VbMobPose.Calm && age > 0.8f)
                {
                    SetPose(VbMobPose.Strike);
                    foreach (VbTarget one in VbMobs.Targets)
                        if (!one.creative && Touches(one.head, 0.1f))
                            Strike(one, Sort.damage, 4f);
                }
                else if (age > 2f)
                    Die(false);
                return;
            }
            if (!straight)
                velocity += Vector3.down * ((Kind == VbMobKind.Arrow ? ArrowFall : SkullFall) * seconds);
            Vector3 way = velocity * seconds;
            float length = Mathf.Max(way.magnitude, 0.001f);
            bool stop = age > 6f;
            foreach (VbTarget one in VbMobs.Targets)
            {
                Vector3 off = one.head + Vector3.down * 0.15f - Position;
                float along = Mathf.Clamp(Vector3.Dot(off, way / length), 0f, length);
                if (stop || one.creative || returned || (off - way / length * along).sqrMagnitude > 0.16f)
                    continue;
                if (Kind == VbMobKind.Arrow || Kind == VbMobKind.Fireball && Baby)
                    Strike(one, Sort.damage, 4f);
                way = way / length * along;
                stop = true;
            }
            for (int i = 0; !stop && (Kind == VbMobKind.Arrow || Kind == VbMobKind.Fireball) && i < VbMobs.All.Count; i++)
            {
                VbMob mob = VbMobs.All[i];
                if (mob == shooter || mob.Dying || !mob.Solid)
                    continue;
                float along = Mathf.Clamp(Vector3.Dot(mob.Center - Position, way / length), 0f, length);
                Vector3 off = mob.Center - Position - way / length * along;
                if (Mathf.Abs(off.y) > mob.Sort.height * 0.5f + 0.15f || Flat(off).magnitude > mob.Sort.radius + 0.15f)
                    continue;
                mob.Hurt(returned && mob.Kind == VbMobKind.Ghast ? 1000f : mob.Fireproof && Kind == VbMobKind.Fireball ? 0f : Sort.damage, Flat(way).normalized * VbGear.HitPush, null, shooter);
                if (mob.Kind == VbMobKind.Creeper && mob.Dying && shooter?.Kind == VbMobKind.Skeleton)
                    mob.Drop((ushort)(VbData.FirstDisc + VbMobs.Dice.Next(VbMusic.FromCreepers)), 1, 1);
                way = way / length * along;
                stop = true;
            }
            bool struck = stop;
            for (float at = 0f; !stop && at <= length; at += 0.2f)
                if (VbMobs.Full(VbWorld.CellAt(Position + way / length * at)))
                {
                    VbRedstone.Hit(VbWorld.CellAt(Position + way / length * at), Position + way / length * at, Kind == VbMobKind.Arrow);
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
            if (Kind == VbMobKind.WitherSkull || Returns)
                VbWorld.Explode(Position, 1.6f, Sort.damage);
            if (Kind == VbMobKind.Fireball && (Returns || !struck))
                VbFire.Strike(Position, Returns ? 1.6f : 0f);
        }
        #endregion
    }
}
