/*
 * ii's Stupid Menu  Modules/Classes/Minigames/MiniMatch.Packets.cs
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
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames
{
    public sealed partial class MiniMatch
    {
        private enum Kind : byte { Look = 1, Join, Leave, Ready, Quit, State, Moves, Note, Hit, HitMob, Take, Shot, Own, Shared }

        private readonly Dictionary<int, float> hits = new Dictionary<int, float>();
        private readonly Dictionary<ushort, float> mobHits = new Dictionary<ushort, float>();
        private float hitAt, shotAt;
        private int shots;

        private void Send(int target, Action<BinaryWriter> write, bool certain = true)
        {
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                write(writer);
                world.Send(target, certain, stream.ToArray());
            }
        }

        #region What you do

        /// <summary>You hit another player in the round with your weapon.</summary>
        public void Hit(int target, float damage) => hits[target] = (hits.TryGetValue(target, out float before) ? before : 0f) + damage;

        public void HitMob(ushort id, float damage) => mobHits[id] = (mobHits.TryGetValue(id, out float before) ? before : 0f) + damage;

        /// <summary>Sends the hits of the last moments together.</summary>
        public void FlushHits()
        {
            if (hits.Count + mobHits.Count == 0 || world.Now < hitAt)
                return;
            hitAt = world.Now + 0.08f;
            MiniPlayer me = Mine;
            if (me != null && Phase == MiniPhase.Playing)
            {
                foreach (KeyValuePair<int, float> hit in hits)
                    if (Hosting)
                        GotHit(me, hit.Key, hit.Value);
                    else
                        Send(Host, writer =>
                        {
                            writer.Write((byte)Kind.Hit);
                            writer.Write((ushort)hit.Key);
                            writer.Write((ushort)Mathf.Clamp(Mathf.RoundToInt(hit.Value * 10f), 0, 65535));
                        });
                foreach (KeyValuePair<ushort, float> hit in mobHits)
                    if (Hosting)
                        GotMobHit(me, hit.Key, hit.Value);
                    else
                        Send(Host, writer =>
                        {
                            writer.Write((byte)Kind.HitMob);
                            writer.Write(hit.Key);
                            writer.Write((ushort)Mathf.Clamp(Mathf.RoundToInt(hit.Value * 10f), 0, 65535));
                        });
            }
            hits.Clear();
            mobHits.Clear();
        }

        public void Take(int pickup)
        {
            MiniPlayer me = Mine;
            if (me == null || Phase != MiniPhase.Playing)
                return;
            if (Hosting)
                GotTake(me, pickup);
            else
                Send(Host, writer =>
                {
                    writer.Write((byte)Kind.Take);
                    writer.Write((byte)pickup);
                });
        }

        /// <summary>Shows a shot of yours to the others in the round. At most 12 a second are sent.</summary>
        public void Shoot(byte weapon, Vector3 from, Vector3 to)
        {
            if (Mine?.In != true)
                return;
            if (world.Now > shotAt)
            {
                shotAt = world.Now + 1f;
                shots = 0;
            }
            if (++shots <= 12)
                SendShot(world.Me, weapon, from, to);
        }

        private void SendShot(int actor, byte weapon, Vector3 from, Vector3 to)
        {
            byte[] packet;
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write((byte)Kind.Shot);
                writer.Write((ushort)actor);
                writer.Write(weapon);
                WritePoint(writer, from);
                WritePoint(writer, to);
                packet = stream.ToArray();
            }
            foreach (MiniPlayer player in Roster)
                if (!player.Bot && player.actor != world.Me)
                    world.Send(player.actor, false, packet);
        }

        /// <summary>Only the host uses it, for bots. Shows the shot and counts the hit.</summary>
        public void BotShot(MiniPlayer bot, MiniPlayer target, bool lands, float damage)
        {
            Vector3 from = bot.body.right, to = target.body.head + Vector3.down * 0.25f;
            if (!lands)
                to += new Vector3((float)Random.NextDouble() - 0.5f, (float)Random.NextDouble() - 0.3f, (float)Random.NextDouble() - 0.5f) * 2.5f;
            SendShot(bot.actor, bot.weapon, from, to);
            world.Shot(bot.actor, bot.weapon, from, to);
            if (lands && target.In && Mode.CanHit(target, bot))
                Mode.Hurt(target, bot, damage);
        }

        #endregion

        #region What the host hears

        private void GotHit(MiniPlayer from, int actor, float damage)
        {
            MiniPlayer target = Find(actor);
            if (Phase != MiniPhase.Playing || target == null || target == from || !target.In || !from.In || world.Now < target.graceUntil - 1.5f || !Mode.CanHit(target, from))
                return;
            damage = Allowed(from, damage, target.placed ? target.body.head : (Vector3?)null);
            if (damage > 0f)
                Mode.Hurt(target, from, damage);
        }

        private void GotMobHit(MiniPlayer from, ushort id, float damage)
        {
            MiniMob mob = Mode.Mobs.Find(other => other.id == id);
            if (Phase != MiniPhase.Playing || mob == null || !from.In)
                return;
            damage = Allowed(from, damage, mob.at + Vector3.up);
            if (damage > 0f)
                Mode.HitMob(mob, from, damage);
        }

        private float Allowed(MiniPlayer from, float damage, Vector3? at)
        {
            MiniArms.Arm arm = MiniArms.Of(from.weapon), old = MiniArms.Of(world.Now < from.oldWeaponUntil ? from.oldWeapon : MiniArms.None);
            // Hits of a moment come together, so a fast weapon gets more than one shot
            float most = Mathf.Min(Mathf.Max(Mathf.Max(arm.burst, arm.second * 0.25f), Mathf.Max(old.burst, old.second * 0.25f)) * 1.1f, from.budget);
            if (!(damage > 0f) || most <= 0f)
                return 0f;
            if (at.HasValue && from.placed && (from.body.head - at.Value).magnitude > Mathf.Max(arm.reach, old.reach) + 2f)
                return 0f;
            damage = Mathf.Min(damage, most);
            from.budget -= damage;
            return damage;
        }

        private void GotTake(MiniPlayer player, int pickup)
        {
            if (Phase != MiniPhase.Playing || !player.In || Arena == null || pickup < 0 || pickup >= Arena.pickups.Count || !Mode.PickupShown(pickup))
                return;
            if (!player.placed || (player.body.head - Arena.pickups[pickup].at).magnitude < 4f)
                Mode.Took(player, pickup);
        }

        #endregion

        /// <summary>A packet of someone in the room who has the mod on. Bad ones throw IOException.</summary>
        public void Receive(int sender, byte[] packet)
        {
            using (MemoryStream stream = new MemoryStream(packet, false))
            using (BinaryReader reader = new BinaryReader(stream))
                Receive(sender, reader);
        }

        private void Receive(int sender, BinaryReader reader)
        {
            Kind kind = (Kind)reader.ReadByte();
            if (GotParty(sender, (byte)kind, reader))
                return;
            MiniPlayer from = Find(sender);
            switch (kind)
            {
                case Kind.Look:
                    if (Hosting)
                        SendState(sender);
                    return;
                case Kind.State:
                    GotState(sender, reader);
                    return;
                case Kind.Moves:
                    if (sender == Host && !Hosting)
                        ReadMoves(reader);
                    return;
                case Kind.Quit:
                    lobbies.Remove(sender);
                    if (sender != Host || Hosting)
                        return;
                    MiniPlayer next = Successor();
                    if (next == null)
                        Reset();
                    else if (next.actor == world.Me && Joined)
                        TakeOver();
                    else
                    {
                        Roster.Remove(Find(sender));
                        Host = next.actor;
                        heardAt = world.Now;
                    }
                    return;
                case Kind.Note:
                    if (sender != Host || Hosting || !Joined)
                        return;
                    byte code = reader.ReadByte();
                    world.Noted(code, reader.ReadUInt16(), reader.ReadUInt16(), reader.ReadInt16());
                    return;
                case Kind.Shot:
                    int shooter = reader.ReadUInt16();
                    byte weapon = reader.ReadByte();
                    Vector3 start = ReadPoint(reader), end = ReadPoint(reader);
                    if (Joined && Phase == MiniPhase.Playing && weapon > 0 && weapon < MiniArms.Count && Find(shooter)?.playing == true && (shooter == sender || shooter >= FirstBot && sender == Host))
                        world.Shot(shooter, weapon, start, end);
                    return;
                case Kind.Own:
                case Kind.Shared:
                    GotOwn(kind, sender, from, reader);
                    return;
            }

            if (!Hosting)
                return;
            if (kind == Kind.Join)
            {
                if (from != null || Roster.Count(player => !player.Bot) >= MostPlayers || Roster.Count >= MostPlayers + MostBots)
                    return;
                Roster.Add(new MiniPlayer { actor = sender });
                Note(NoteJoined, sender);
                dirty = soon = true;
                return;
            }
            if (from == null)
                return;
            switch (kind)
            {
                case Kind.Leave:
                    Remove(from);
                    return;
                case Kind.Ready:
                    byte flags = reader.ReadByte();
                    GotReady(from, (flags & 1) != 0, (flags & 2) != 0);
                    return;
                case Kind.Hit:
                    GotHit(from, reader.ReadUInt16(), reader.ReadUInt16() / 10f);
                    return;
                case Kind.HitMob:
                    GotMobHit(from, reader.ReadUInt16(), reader.ReadUInt16() / 10f);
                    return;
                case Kind.Take:
                    GotTake(from, reader.ReadByte());
                    return;
            }
        }

        #region State

        private void SendState(int target = 0)
        {
            if (target == 0)
            {
                dirty = soon = false;
                sendAt = world.Now + 0.12f;
            }
            Send(target, WriteState);
        }

        private void WriteState(BinaryWriter writer)
        {
            writer.Write((byte)Kind.State);
            writer.Write(epoch);
            writer.Write((byte)Phase);
            writer.Write((byte)ModeIndex);
            foreach (int option in options)
                writer.Write((byte)option);
            writer.Write((byte)rounds);
            writer.Write((byte)place);
            writer.Write((byte)BotCount);
            writer.Write((byte)Round);
            writer.Write((byte)arenaFor);
            writer.Write(seed);
            writer.Write((ushort)Mathf.Clamp(Mathf.RoundToInt(Left * 10f), 0, 65535));
            writer.Write(Clock);
            writer.Write((ushort)Winner);
            writer.Write(Origin.x);
            writer.Write(Origin.y);
            writer.Write(Origin.z);
            writer.Write((byte)Roster.Count);
            foreach (MiniPlayer player in Roster)
            {
                writer.Write((ushort)player.actor);
                writer.Write((byte)((player.ready ? 1 : 0) | (player.modded ? 2 : 0) | (player.playing ? 4 : 0) | (player.alive ? 8 : 0)));
                writer.Write(player.number);
                writer.Write((byte)player.score);
                if (!player.playing)
                    continue;
                writer.Write(player.team);
                writer.Write(player.weapon);
                writer.Write(player.spawn);
                WritePoint(writer, player.place);
                writer.Write((short)player.points);
                writer.Write((ushort)Mathf.Clamp(Mathf.CeilToInt(player.health * 10f), 0, 65535));
                writer.Write((ushort)Mathf.Clamp(Mathf.CeilToInt(player.shield * 10f), 0, 65535));
                writer.Write((byte)Mathf.Clamp(Mathf.CeilToInt(player.back * 10f), 0, 255));
            }
            if (Phase != MiniPhase.Lobby)
                Mode.Write(writer);
        }

        private void GotState(int sender, BinaryReader reader)
        {
            byte sentEpoch = reader.ReadByte();
            lobbies[sender] = world.Now;
            if (sender != Host)
            {
                // The host is gone, or you were the host and your game stood still for so long that someone else took over
                bool lost = !Hosting && Host != 0 && (!world.Present(Host) || world.Now > heardAt + Silence - 2f) && Successor()?.actor == sender;
                bool replaced = Hosting && world.Now < stalledAt + 6f && Find(sender) != null && (byte)(sentEpoch - epoch) is byte ahead && ahead > 0 && ahead < 100;
                if (!lost && !replaced)
                    return;
                Host = sender;
            }
            else if (Hosting)
                return;

            int phase = reader.ReadByte(), mode = reader.ReadByte();
            int[] sentOptions = { reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte() };
            int sentRounds = reader.ReadByte(), sentPlace = reader.ReadByte(), bots = reader.ReadByte(), round = reader.ReadByte(), players = reader.ReadByte(), sentSeed = reader.ReadInt32();
            float left = reader.ReadUInt16() / 10f, clock = reader.ReadSingle();
            int winner = reader.ReadUInt16();
            Vector3 origin = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            int count = reader.ReadByte();
            Check(phase <= (int)MiniPhase.Finished && mode < Modes.Length && sentRounds < RoundCounts.Length && sentPlace < 2 && bots <= MostBots && round <= 5 && players <= MostPlayers + MostBots && count <= MostPlayers + MostBots);
            Check(clock >= 0f && clock < 36000f && Good(origin.x) && Good(origin.y) && Good(origin.z));
            MiniOption[] offered = Modes[mode].Options;
            for (int i = 0; i < sentOptions.Length; i++)
                Check(sentOptions[i] == 0 || i < offered.Length && sentOptions[i] < offered[i].values.Length);

            List<MiniPlayer> sent = new List<MiniPlayer>(count);
            for (int i = 0; i < count; i++)
            {
                int actor = reader.ReadUInt16();
                Check(actor > 0 && actor < FirstBot + MostBots && sent.All(other => other.actor != actor));
                // Keeps the same object for the same player, with where it was last seen
                MiniPlayer player = Find(actor) ?? new MiniPlayer { actor = actor };
                byte flags = reader.ReadByte(), number = reader.ReadByte(), score = reader.ReadByte();
                bool playing = (flags & 4) != 0;
                byte team = 0, weapon = 0, spawn = player.spawn;
                Vector3 place = player.place;
                int points = 0;
                float health = 0f, shield = 0f, back = 0f;
                if (playing)
                {
                    team = reader.ReadByte();
                    weapon = reader.ReadByte();
                    spawn = reader.ReadByte();
                    place = ReadPoint(reader);
                    points = reader.ReadInt16();
                    health = reader.ReadUInt16() / 10f;
                    shield = reader.ReadUInt16() / 10f;
                    back = reader.ReadByte() / 10f;
                    Check(weapon < MiniArms.Count);
                }
                player.ready = (flags & 1) != 0;
                player.modded = (flags & 2) != 0;
                player.playing = playing;
                player.alive = (flags & 8) != 0;
                player.number = number;
                player.score = score;
                player.team = team;
                player.weapon = weapon;
                player.spawn = spawn;
                player.place = place;
                player.points = points;
                player.health = health;
                player.shield = shield;
                player.back = back;
                sent.Add(player);
            }

            MiniPhase before = Phase;
            bool otherMode = mode != ModeIndex;
            if (otherMode)
                Mode.Mobs.Clear();
            epoch = sentEpoch;
            heardAt = world.Now;
            Roster.Clear();
            Roster.AddRange(sent);
            Phase = (MiniPhase)phase;
            ModeIndex = mode;
            sentOptions.CopyTo(options, 0);
            rounds = sentRounds;
            place = sentPlace;
            BotCount = bots;
            Round = round;
            arenaFor = players;
            seed = sentSeed;
            Left = left;
            // Small steps back would make everything that follows the clock shake
            if (before != Phase || Mathf.Abs(Clock - clock) > 0.25f)
                Clock = clock;
            Winner = winner;
            Origin = origin;

            if (!Joined && Find(world.Me) != null && world.Now > joinAt)
            {
                joinAt = world.Now + 2f;
                Send(Host, writer => writer.Write((byte)Kind.Leave));
            }
            if (Phase == MiniPhase.Lobby)
            {
                if (Arena != null)
                    Built++;
                Arena = null;
                shape = default;
                Mode.Mobs.Clear();
                return;
            }
            MakeArena();
            Mode.Read(reader);
        }

        private static bool Good(float number) => number > -20000f && number < 20000f;

        internal static void Check(bool good)
        {
            if (!good)
                throw new InvalidDataException("A number in it can not be right.");
        }

        // Centimeters, up to 327 m from the middle of the arena
        public static void WritePoint(BinaryWriter writer, Vector3 point)
        {
            for (int axis = 0; axis < 3; axis++)
                writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(point[axis] * 100f), -32000, 32000));
        }

        public static Vector3 ReadPoint(BinaryReader reader) => new Vector3(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16()) * 0.01f;

        #endregion

        #region Bots and mobs

        private void SendMoves() => Send(0, writer =>
        {
            writer.Write((byte)Kind.Moves);
            MiniPlayer[] bots = Roster.Where(player => player.Bot && player.playing).ToArray();
            writer.Write((byte)bots.Length);
            foreach (MiniPlayer bot in bots)
            {
                writer.Write((ushort)bot.actor);
                WritePoint(writer, bot.body.head);
                writer.Write(Turn(Mathf.Atan2(bot.body.forward.x, bot.body.forward.z) * Mathf.Rad2Deg));
                writer.Write((sbyte)Mathf.Clamp(bot.body.forward.y * 100f, -100f, 100f));
                writer.Write((byte)((bot.body.left.y > bot.body.head.y ? 1 : 0) | (bot.body.right.y > bot.body.head.y ? 2 : 0)));
            }
            writer.Write((byte)Mode.Mobs.Count);
            foreach (MiniMob mob in Mode.Mobs)
            {
                writer.Write(mob.id);
                writer.Write(mob.kind);
                WritePoint(writer, mob.at);
                writer.Write(Turn(mob.facing));
                writer.Write((byte)Mathf.Clamp(mob.way.magnitude * 20f, 0f, 255f));
            }
        }, false);

        private static byte Turn(float degrees) => (byte)Mathf.RoundToInt(Mathf.Repeat(degrees, 360f) / 360f * 256f);

        private void ReadMoves(BinaryReader reader)
        {
            int bots = reader.ReadByte();
            Check(bots <= MostBots);
            for (int i = 0; i < bots; i++)
            {
                MiniPlayer bot = Find(reader.ReadUInt16());
                Vector3 head = ReadPoint(reader);
                float turn = reader.ReadByte() / 256f * Mathf.PI * 2f, up = reader.ReadSByte() / 100f;
                byte arms = reader.ReadByte();
                if (bot == null || !bot.Bot)
                    continue;
                SetBot(bot, head + Vector3.down * BotHeight, new Vector3(Mathf.Sin(turn), up, Mathf.Cos(turn)), (arms & 1) != 0, (arms & 2) != 0);
            }
            int mobs = reader.ReadByte();
            Check(mobs <= MostMobs);
            List<MiniMob> list = Mode.Mobs, seen = new List<MiniMob>(mobs);
            for (int i = 0; i < mobs; i++)
            {
                ushort id = reader.ReadUInt16();
                byte kind = reader.ReadByte();
                Vector3 at = ReadPoint(reader);
                float facing = reader.ReadByte() / 256f * 360f, speed = reader.ReadByte() / 20f;
                Check(kind < 5 && seen.All(other => other.id != id));
                MiniMob mob = list.Find(other => other.id == id && other.kind == kind) ?? new MiniMob { id = id, kind = kind, health = 60f };
                mob.at = at;
                mob.facing = facing;
                mob.way = new Vector3(Mathf.Sin(facing * Mathf.Deg2Rad), 0f, Mathf.Cos(facing * Mathf.Deg2Rad)) * speed;
                mob.seenAt = world.Now;
                seen.Add(mob);
            }
            list.Clear();
            list.AddRange(seen);
        }

        /// <summary>How high the head of a bot is above the ground.</summary>
        public const float BotHeight = 0.62f;

        /// <summary>Puts the body of a bot on a point on the ground.</summary>
        public static void SetBot(MiniPlayer bot, Vector3 ground, Vector3 forward, bool leftUp = false, bool rightUp = false)
        {
            if (forward.sqrMagnitude < 0.01f)
                forward = Vector3.forward;
            Vector3 flat = new Vector3(forward.x, 0f, forward.z).normalized, side = new Vector3(flat.z, 0f, -flat.x), head = ground + Vector3.up * BotHeight;
            bot.placed = true;
            bot.body = new MiniBody
            {
                head = head,
                forward = forward,
                left = head + flat * 0.3f - side * 0.28f + Vector3.up * (leftUp ? 0.5f : -0.3f),
                right = head + flat * 0.3f + side * 0.28f + Vector3.up * (rightUp ? 0.5f : -0.3f),
                scale = 1f
            };
        }

        public static Vector3 FeetOf(MiniPlayer bot) => bot.body.head + Vector3.down * BotHeight;

        /// <summary>Walks a bot over the ground of the arena toward a point, hopping up to 1.3 m. False when something is in the way.</summary>
        public bool Walk(MiniPlayer bot, Vector3 goal, float speed, float delta, Vector3? look = null)
        {
            Vector3 feet = FeetOf(bot);
            bool moved = Step(ref feet, goal, speed, delta, 0.3f, out Vector3 way);
            Vector3 forward = look.HasValue ? look.Value - bot.body.head : way.sqrMagnitude > 0f ? way : bot.body.forward;
            SetBot(bot, feet, forward.sqrMagnitude > 1e-4f ? forward.normalized : bot.body.forward);
            return moved;
        }

        /// <summary>One step over the ground, around what is in the way. Falls when there is no ground.</summary>
        public bool Step(ref Vector3 feet, Vector3 goal, float speed, float delta, float width, out Vector3 way)
        {
            way = new Vector3(goal.x - feet.x, 0f, goal.z - feet.z);
            bool grounded = Arena.Ground(feet + Vector3.up * 0.05f, out float ground) && feet.y - ground < 0.06f;
            bool moved = false;
            float length = Mathf.Min(way.magnitude, speed * delta);
            if (way.magnitude > 0.05f)
            {
                way = way.normalized;
                for (int turn = 0; turn < 7 && !moved; turn++)
                {
                    float angle = (turn % 2 == 0 ? 1f : -1f) * ((turn + 1) / 2) * 30f * Mathf.Deg2Rad, sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
                    Vector3 turned = new Vector3(way.x * cos + way.z * sin, 0f, way.z * cos - way.x * sin);
                    Vector3 next = feet + turned * length, ahead = feet + turned * (length + width);
                    if (!Arena.Ground(ahead + Vector3.up * 1.3f, out float step))
                        continue;
                    if (!Arena.Clear(new Vector3(feet.x, Mathf.Max(feet.y, step) + 0.3f, feet.z), new Vector3(ahead.x, Mathf.Max(feet.y, step) + 0.3f, ahead.z)))
                        continue;
                    if (step > feet.y + 0.05f)
                        next.y = Mathf.MoveTowards(feet.y, step, 5f * delta);
                    feet = next;
                    way = turned;
                    moved = true;
                }
            }
            else
                way = Vector3.zero;
            if (Arena.Ground(feet + Vector3.up * 1.3f, out ground))
                feet.y = ground > feet.y ? Mathf.MoveTowards(feet.y, ground, 5f * delta) : Mathf.Max(ground, feet.y - 7f * delta);
            else
                feet.y -= 9f * delta;
            return moved || grounded && way == Vector3.zero;
        }

        /// <summary>A bot that wanders between the spots and shoots at whoever it sees. How often it hits is skill, 0 to 1.</summary>
        public void Fight(MiniPlayer bot, float delta, float skill = 0.3f, float speed = 3.2f, Vector3? toward = null)
        {
            float now = world.Now;
            MiniPlayer target = null;
            float near = MiniArms.Of(bot.weapon).melee ? 12f : 45f;
            foreach (MiniPlayer other in Roster)
            {
                if (other == bot || !other.In || !other.placed || !Mode.CanHit(other, bot))
                    continue;
                float away = (other.body.head - bot.body.head).magnitude;
                if (away < near && Arena.Clear(bot.body.head, other.body.head))
                {
                    near = away;
                    target = other;
                }
            }

            bool melee = MiniArms.Of(bot.weapon).melee;
            if (melee && target != null)
                bot.goal = target.body.head;
            else if (now > bot.thinkAt || (new Vector2(bot.goal.x, bot.goal.z) - new Vector2(bot.body.head.x, bot.body.head.z)).magnitude < 0.6f)
            {
                bot.thinkAt = now + 3f + (float)Random.NextDouble() * 4f;
                bot.goal = toward ?? (Arena.spots.Count > 0 ? Arena.spots[Random.Next(Arena.spots.Count)] : SpawnOf(Random.Next(0, 1000)));
            }
            if (!Walk(bot, bot.goal, speed, delta, target?.body.head))
                bot.thinkAt = Mathf.Min(bot.thinkAt, now + 0.5f);

            if (target == null || bot.weapon == MiniArms.None)
            {
                bot.aimAt = now + 0.7f;
                return;
            }
            if (now < bot.aimAt || now < bot.actAt || melee && near > 1.8f)
                return;
            bot.actAt = now + (melee ? 0.8f : 0.55f) + (float)Random.NextDouble() * 0.5f;
            float chance = melee ? skill + 0.3f : skill * Mathf.Clamp(1.3f - near / 40f, 0.25f, 1f);
            BotShot(bot, target, Random.NextDouble() < chance, melee ? 30f : Mathf.Min(MiniArms.Of(bot.weapon).burst, 24f));
        }

        #endregion
    }
}
