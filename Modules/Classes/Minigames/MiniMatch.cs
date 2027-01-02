/*
 * ii's Stupid Menu  Modules/Classes/Minigames/MiniMatch.cs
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
    public enum MiniPhase : byte { Lobby, Countdown, Playing, RoundOver, Finished }

    /// <summary>Where someone is, measured from the middle of the arena.</summary>
    public struct MiniBody
    {
        public Vector3 head, forward, left, right;
        /// <summary>How big the gorilla is, 1 is normal.</summary>
        public float scale;
    }

    public sealed class MiniPlayer
    {
        public int actor;
        public bool ready, modded, playing, alive;
        /// <summary>0 is no team.</summary>
        public byte team, weapon, spawn;
        public Vector3 place;
        /// <summary>score counts rounds won, points count in this round.</summary>
        public int score, points;
        public float health = 100f, shield, back;
        public byte number;

        // Only the host uses these
        public MiniBody body;
        public bool placed;
        public Vector3 velocity;
        public float graceUntil, budget, actAt, thinkAt, aimAt, oldWeaponUntil;
        public byte oldWeapon;
        public Vector3 goal;
        public readonly float[] own = new float[4];

        public bool Bot => actor >= MiniMatch.FirstBot;
        public bool In => playing && alive;
    }

    /// <summary>What a match needs from the outside. The game gives it the real thing, and the tests give it a pretend room.</summary>
    public interface IMiniWorld
    {
        float Now { get; }
        int Me { get; }
        bool Present(int actor);
        bool Body(int actor, out MiniBody body);
        /// <summary>To one player, or to everyone with the mod when target is 0.</summary>
        void Send(int target, bool certain, byte[] packet);
        /// <summary>Somewhere to put an arena, or on the map the spawns go into places. False when there is no room.</summary>
        bool FindRoom(bool onMap, float reach, float height, int count, out Vector3 origin, List<Vector3> places);
        bool AllowSpot(Vector3 origin, Vector3 place, bool onMap);
        void Noted(byte code, int a, int b, int number);
        void Shot(int actor, byte weapon, Vector3 from, Vector3 to);
        void Told(string text);
    }

    /// <summary>One lobby and the rounds played from it. The host decides everything, and everyone else gets a copy that the next host can go on from.</summary>
    public sealed partial class MiniMatch
    {
        public const int FirstBot = 1000, MostPlayers = 20, MostBots = 8, MostMobs = 32;
        public const byte NoteKilled = 1, NoteOut = 2, NoteWonRound = 3, NoteWon = 4, NoteJoined = 5, NoteLeft = 6, NoteHost = 7, NoteNobody = 8, NoteBack = 9, OwnNotes = 100;
        private const float CountTime = 5f, RoundOverTime = 6f, FinishedTime = 11f, Silence = 8f;

        public static readonly int[] RoundCounts = { 1, 2, 3, 5 };
        public static readonly string[] Places = { "Arena", "Map" };

        public readonly IMiniWorld world;
        public readonly MiniMode[] Modes;
        public readonly List<MiniPlayer> Roster = new List<MiniPlayer>();

        /// <summary>0 when there is no lobby.</summary>
        public int Host { get; private set; }
        public bool Hosting => Host != 0 && Host == world.Me;
        /// <summary>You pressed join. Nothing ever happens to you without it.</summary>
        public bool Joined { get; private set; }
        public MiniPhase Phase { get; private set; }
        public int ModeIndex { get; private set; }
        public MiniMode Mode => Modes[ModeIndex];
        public MiniArena Arena { get; private set; }
        public Vector3 Origin { get; private set; }
        public int Round { get; private set; }
        public int Rounds => RoundCounts[rounds];
        public int BotCount { get; private set; }
        public bool OnMap => place == 1 && Mode.OnMap || Mode.Stays;
        /// <summary>Seconds left in this phase.</summary>
        public float Left { get; private set; }
        /// <summary>Seconds since the round was let go.</summary>
        public float Clock { get; private set; }
        public int Winner { get; private set; }
        public MiniPlayer Mine => Joined ? Find(world.Me) : null;
        public System.Random Random { get; private set; } = new System.Random();
        public bool Running => Host != 0 && Phase != MiniPhase.Lobby;
        /// <summary>Goes up when a new arena has to be shown.</summary>
        public int Built { get; private set; }

        private readonly int[] options = new int[4];
        private int rounds, place, seed, arenaFor;
        private byte epoch;
        private float last, heardAt, joinAt, sendAt, moveAt, stalledAt = -99f, lookAt;
        private bool dirty, soon;
        private (int mode, int seed, int round, int players, int options) shape;
        private readonly Dictionary<int, float> lobbies = new Dictionary<int, float>();
        private readonly List<Vector3> mapPlaces = new List<Vector3>();

        public MiniMatch(IMiniWorld world, MiniMode[] modes)
        {
            this.world = world;
            Modes = modes;
            foreach (MiniMode mode in modes)
                mode.Match = this;
            last = world.Now;
            SetDefaults();
        }

        public MiniPlayer Find(int actor)
        {
            foreach (MiniPlayer player in Roster)
                if (player.actor == actor)
                    return player;
            return null;
        }

        public int ModeOption(int index) => index < Mode.Options.Length ? Mathf.Clamp(options[index], 0, Mode.Options[index].values.Length - 1) : 0;
        public int CountIn => Roster.Count(player => player.In);
        public int CountPlaying => Roster.Count(player => player.playing);
        /// <summary>People who are in the lobby, without bots.</summary>
        public int People => Roster.Count(player => !player.Bot);
        /// <summary>How many other lobbies are in the room.</summary>
        public int Others => lobbies.Count(lobby => lobby.Key != Host);

        #region Lobby

        private void SetDefaults()
        {
            for (int i = 0; i < options.Length; i++)
                options[i] = i < Mode.Options.Length ? Mode.Options[i].start : 0;
        }

        public void Open(int mode)
        {
            if (Joined || world.Me == 0)
                return;
            Reset();
            Host = world.Me;
            Joined = true;
            epoch = 0;
            ModeIndex = Mathf.Clamp(mode, 0, Modes.Length - 1);
            SetDefaults();
            Roster.Add(new MiniPlayer { actor = world.Me, ready = true });
            dirty = true;
        }

        public void Choose(int mode)
        {
            if (!Hosting || Phase != MiniPhase.Lobby)
                return;
            ModeIndex = (mode % Modes.Length + Modes.Length) % Modes.Length;
            SetDefaults();
            dirty = true;
        }

        public void SetOption(int index, int value)
        {
            if (!Hosting || Phase != MiniPhase.Lobby || index >= Mode.Options.Length)
                return;
            int count = Mode.Options[index].values.Length;
            options[index] = (value % count + count) % count;
            dirty = true;
        }

        public void SetRounds(int value)
        {
            if (!Hosting || Phase != MiniPhase.Lobby)
                return;
            rounds = (value % RoundCounts.Length + RoundCounts.Length) % RoundCounts.Length;
            dirty = true;
        }

        public int RoundsIndex => rounds;

        public void SetPlace(bool onMap)
        {
            if (!Hosting || Phase != MiniPhase.Lobby)
                return;
            place = onMap ? 1 : 0;
            dirty = true;
        }

        public void SetBots(int count)
        {
            if (!Hosting || Phase != MiniPhase.Lobby)
                return;
            BotCount = (count % (MostBots + 1) + MostBots + 1) % (MostBots + 1);
            dirty = true;
        }

        /// <summary>Looks at the next lobby in the room.</summary>
        public void NextLobby()
        {
            if (Joined || lobbies.Count == 0)
                return;
            int[] hosts = lobbies.Keys.OrderBy(host => host).ToArray();
            int next = hosts[(Array.IndexOf(hosts, Host) + 1) % hosts.Length];
            Reset();
            Host = next;
            heardAt = world.Now;
            Send(next, writer => writer.Write((byte)Kind.Look));
        }

        public void Join()
        {
            if (Joined || Host == 0 || world.Me == 0)
                return;
            Joined = true;
            joinAt = world.Now + 2f;
            Send(Host, writer => writer.Write((byte)Kind.Join));
        }

        public void Leave()
        {
            if (!Joined)
                return;
            Joined = false;
            if (!Hosting)
            {
                Send(Host, writer => writer.Write((byte)Kind.Leave));
                MiniPlayer me = Find(world.Me);
                if (me != null)
                    Roster.Remove(me);
                return;
            }

            // The next host goes on from this last state
            SendState();
            MiniPlayer next = Successor();
            Send(0, writer => writer.Write((byte)Kind.Quit));
            int host = next?.actor ?? 0;
            MiniPlayer mine = Find(world.Me);
            if (mine != null)
                Roster.Remove(mine);
            if (host == 0)
                Reset();
            else
            {
                Host = host;
                heardAt = world.Now;
            }
        }

        public void SetReady(bool ready, bool modded)
        {
            MiniPlayer me = Mine;
            if (me == null)
                return;
            if (Hosting)
                GotReady(me, ready, modded);
            else
                Send(Host, writer =>
                {
                    writer.Write((byte)Kind.Ready);
                    writer.Write((byte)((ready ? 1 : 0) | (modded ? 2 : 0)));
                });
        }

        private void GotReady(MiniPlayer player, bool ready, bool modded)
        {
            player.modded = modded;
            dirty = true;
            if (player.ready == ready)
                return;
            player.ready = ready;
            if (ready && !player.playing && Phase == MiniPhase.Playing && Mode.JoinsLate)
                Enter(player);
        }

        /// <summary>Everything about the match is gone, and you are free to go.</summary>
        public void Reset()
        {
            Roster.Clear();
            foreach (MiniMode mode in Modes)
                mode.Mobs.Clear();
            Host = Winner = Round = 0;
            Joined = false;
            Phase = MiniPhase.Lobby;
            Arena = null;
            shape = default;
            Left = Clock = 0f;
            Built++;
        }

        /// <summary>You are in another room, or not in one at all.</summary>
        public void NewRoom()
        {
            lobbies.Clear();
            lookAt = 0f;
            Reset();
        }

        #endregion

        #region Running

        /// <summary>What still has to happen before the host can start, or null.</summary>
        public string Missing()
        {
            if (!Hosting || Phase != MiniPhase.Lobby)
                return "Only the host can start.";
            int ready = Roster.Count(player => player.ready && !player.Bot) + (Mode.Bots && !OnMap ? BotCount : 0);
            return ready < Mode.Least ? $"{Mode.Name} needs {Mode.Least} players." + (Mode.Bots && !OnMap ? " Bots count too." : "") : null;
        }

        /// <summary>Starts with everyone who is ready. The others only watch.</summary>
        public void Start()
        {
            string missing = Missing();
            if (missing != null)
            {
                world.Told(missing);
                return;
            }

            if (Mode.Bots && !OnMap)
                for (int i = 0; i < BotCount && Roster.Count < MostPlayers; i++)
                    Roster.Add(new MiniPlayer { actor = FirstBot + i, ready = true });
            foreach (MiniPlayer player in Roster)
            {
                player.score = 0;
                player.playing = player.alive = false;
            }
            Random = new System.Random(Environment.TickCount ^ world.Me * 7919);
            seed = Random.Next(1, int.MaxValue);
            Round = 0;
            Origin = default;
            if (!NextRound())
                ToLobby();
        }

        private bool NextRound()
        {
            Round++;
            Winner = 0;
            arenaFor = Roster.Count(player => player.ready);
            MakeArena();
            if (!Mode.Stays && (Round == 1 || OnMap))
            {
                mapPlaces.Clear();
                if (!world.FindRoom(OnMap, Arena.reach, Arena.height, Mathf.Max(arenaFor, Mode.MapSpots), out Vector3 origin, mapPlaces) || OnMap && mapPlaces.Count == 0)
                {
                    world.Told(OnMap ? "There is no room to play here. Go to a bigger open place." : "There is no room for an arena above here.");
                    return false;
                }
                Origin = origin;
            }

            byte number = 0;
            foreach (MiniPlayer player in Roster.OrderBy(player => Random.Next()).ToArray())
            {
                player.playing = player.alive = player.ready;
                player.points = 0;
                player.team = 0;
                player.back = 0f;
                Array.Clear(player.own, 0, player.own.Length);
                if (!player.playing)
                    continue;
                player.number = number++;
                Restore(player);
            }
            foreach (MiniPlayer player in Roster)
                if (player.playing)
                    Put(player, SpawnOf(player.number));
            Mode.Mobs.Clear();
            Mode.Begin();
            Phase = MiniPhase.Countdown;
            Left = CountTime;
            Clock = 0f;
            dirty = soon = true;
            return true;
        }

        private static void Restore(MiniPlayer player)
        {
            player.health = 100f;
            player.shield = 0f;
            player.weapon = player.oldWeapon = MiniArms.None;
            player.alive = true;
        }

        private void MakeArena()
        {
            (int, int, int, int, int) wanted = (ModeIndex, seed, Round, arenaFor, options[0] | options[1] << 8 | options[2] << 16 | options[3] << 24 | place << 30);
            if (Arena != null && shape == wanted)
                return;
            shape = wanted;
            Arena = Mode.Build(new System.Random(unchecked(seed + Round * 7919)), Mathf.Max(arenaFor, 1));
            Built++;
        }

        public Vector3 SpawnOf(int number)
        {
            List<Vector3> places = OnMap && mapPlaces.Count > 0 ? mapPlaces : Arena.spawns;
            return places.Count == 0 ? Vector3.up : places[number % places.Count];
        }

        /// <summary>The spawn that is furthest from everyone who is in.</summary>
        public Vector3 FarSpawn(MiniPlayer away = null)
        {
            List<Vector3> places = OnMap && mapPlaces.Count > 0 ? mapPlaces : Arena.spawns;
            Vector3 best = SpawnOf(Random.Next(0, 1000));
            float most = -1f;
            foreach (Vector3 spot in places)
            {
                float near = 1000f;
                foreach (MiniPlayer other in Roster)
                    if (other != away && other.In && other.placed)
                        near = Mathf.Min(near, (other.body.head - spot).magnitude);
                near += (float)Random.NextDouble() * 3f;
                if (near <= most)
                    continue;
                most = near;
                best = spot;
            }
            return best;
        }

        /// <summary>Moves someone to a point on the ground. Only for the host.</summary>
        public void Put(MiniPlayer player, Vector3 spot)
        {
            player.place = spot;
            player.spawn++;
            player.graceUntil = world.Now + 2.5f;
            player.velocity = Vector3.zero;
            if (player.Bot)
            {
                player.goal = spot;
                SetBot(player, spot, player.body.forward);
            }
            dirty = true;
        }

        public void Arm(MiniPlayer player, byte weapon)
        {
            if (player.weapon == weapon)
                return;
            player.oldWeapon = player.weapon;
            player.oldWeaponUntil = world.Now + 1.5f;
            player.weapon = weapon;
            dirty = true;
        }

        /// <summary>Out for the rest of the round.</summary>
        public void Out(MiniPlayer player, MiniPlayer from = null)
        {
            if (!player.In)
                return;
            player.alive = false;
            player.health = player.shield = player.back = 0f;
            Arm(player, MiniArms.None);
            Note(from != null ? NoteKilled : NoteOut, player.actor, from?.actor ?? 0);
            if (!OnMap)
                Put(player, Arena.stand + new Vector3(player.number % 5 * 1.2f - 2.4f, 0f, player.number / 5 * 0.9f - 0.9f));
        }

        /// <summary>Out for some seconds, then back at the spawn furthest from everyone.</summary>
        public void Down(MiniPlayer player, MiniPlayer from, float seconds)
        {
            if (!player.In)
                return;
            player.alive = false;
            player.health = player.shield = 0f;
            player.back = Mathf.Max(0.1f, seconds);
            Arm(player, MiniArms.None);
            Note(from != null ? NoteKilled : NoteOut, player.actor, from?.actor ?? 0);
        }

        private void Enter(MiniPlayer player)
        {
            player.playing = true;
            player.points = 0;
            player.back = 0f;
            player.number = (byte)(Roster.Max(other => other.number) + 1);
            Restore(player);
            Put(player, FarSpawn(player));
            Mode.Spawned(player);
            Note(NoteBack, player.actor);
        }

        public void Damage(MiniPlayer target, MiniPlayer from, float damage)
        {
            if (!target.In || !(damage > 0f))
                return;
            float blocked = Mathf.Min(target.shield, damage);
            target.shield -= blocked;
            target.health = Mathf.Max(0f, target.health - (damage - blocked));
            dirty = true;
            if (target.health < 0.5f)
                Mode.Killed(target, from);
        }

        public void Score(MiniPlayer player, int points)
        {
            player.points = Mathf.Clamp(player.points + points, -9999, 9999);
            dirty = true;
        }

        /// <summary>The one with the most points, or null when that is a tie at the top.</summary>
        public MiniPlayer Best()
        {
            MiniPlayer[] best = Roster.Where(player => player.playing).OrderByDescending(player => player.points).Take(2).ToArray();
            return best.Length == 0 || best.Length == 2 && best[0].points == best[1].points ? null : best[0];
        }

        /// <summary>Ends the round when at most one is left. True when it did.</summary>
        public bool LastOne()
        {
            int left = CountIn;
            if (left > 1 || left == 1 && CountPlaying == 1)
                return false;
            EndRound(Roster.FirstOrDefault(player => player.In));
            return true;
        }

        public void EndRound(params MiniPlayer[] winners)
        {
            if (Phase != MiniPhase.Playing)
                return;
            winners = winners == null ? new MiniPlayer[0] : winners.Where(player => player != null).ToArray();
            foreach (MiniPlayer player in winners)
                player.score++;
            Winner = winners.Length > 0 ? winners[0].actor : 0;
            bool done = Round >= Rounds || Roster.Count(player => player.playing && !player.Bot) == 0;
            if (done)
            {
                int most = Roster.Max(player => player.score);
                MiniPlayer[] top = Roster.Where(player => player.score == most && most > 0).ToArray();
                Winner = top.Length == 1 || Rounds == 1 && top.Length > 0 ? top[0].actor : 0;
            }
            Phase = done ? MiniPhase.Finished : MiniPhase.RoundOver;
            Left = done ? FinishedTime : RoundOverTime;
            foreach (MiniPlayer player in Roster)
            {
                player.weapon = MiniArms.None;
                player.back = 0f;
            }
            Note(Winner == 0 ? NoteNobody : done ? NoteWon : NoteWonRound, Winner);
            dirty = soon = true;
        }

        /// <summary>Stops the match for everyone and goes back to the lobby.</summary>
        public void Stop()
        {
            if (Hosting && Phase != MiniPhase.Lobby)
                ToLobby();
        }

        private void ToLobby()
        {
            Phase = MiniPhase.Lobby;
            Round = 0;
            Left = Clock = 0f;
            Arena = null;
            shape = default;
            Built++;
            Mode.Mobs.Clear();
            Roster.RemoveAll(player => player.Bot);
            foreach (MiniPlayer player in Roster)
            {
                player.ready = player.actor == Host;
                player.playing = player.alive = false;
                player.team = player.weapon = 0;
                player.back = 0f;
            }
            dirty = soon = true;
        }

        public void Note(byte code, int a = 0, int b = 0, int number = 0)
        {
            if (!Hosting)
                return;
            Send(0, writer =>
            {
                writer.Write((byte)Kind.Note);
                writer.Write(code);
                writer.Write((ushort)a);
                writer.Write((ushort)b);
                writer.Write((short)number);
            });
            if (Joined)
                world.Noted(code, a, b, number);
        }

        /// <summary>The host changed something the others have to hear about.</summary>
        public void Changed() => dirty = true;

        /// <summary>Every frame.</summary>
        public void Tick()
        {
            float now = world.Now, real = now - last, delta = Mathf.Clamp(real, 0f, 0.25f);
            last = now;
            if (real > 4f)
                stalledAt = now;
            foreach (int host in lobbies.Keys.ToArray())
                if (!world.Present(host) || now > lobbies[host] + 10f)
                    lobbies.Remove(host);

            if (Host == 0)
            {
                if (lobbies.Count > 0)
                    NextLobby();
                else if (now > lookAt && world.Me != 0)
                {
                    lookAt = now + 20f;
                    Send(0, writer => writer.Write((byte)Kind.Look));
                }
                return;
            }

            if (Phase != MiniPhase.Lobby)
            {
                Left = Mathf.Max(0f, Left - delta);
                if (Phase == MiniPhase.Playing)
                    Clock += delta;
                foreach (MiniPlayer player in Roster)
                    if (player.back > 0f)
                        player.back = Mathf.Max(0.01f, player.back - delta);
                if (Arena != null)
                    Mode.Follow(delta);
            }

            if (Hosting)
                RunHost(now, delta);
            else
                RunGuest(now);
        }

        private MiniPlayer Successor()
        {
            foreach (MiniPlayer player in Roster)
                if (player.actor != Host && !player.Bot && (player.actor == world.Me || world.Present(player.actor)))
                    return player;
            return null;
        }

        private void RunGuest(float now)
        {
            if (!world.Present(Host) || now > heardAt + Silence)
            {
                lobbies.Remove(Host);
                MiniPlayer next = Successor();
                if (next == null || !Joined && now > heardAt + Silence * 2f)
                {
                    Reset();
                    return;
                }
                if (next.actor == world.Me && Joined)
                    TakeOver();
                else if (!world.Present(Host))
                {
                    Roster.Remove(Find(Host));
                    Host = next.actor;
                    heardAt = now;
                }
                return;
            }
            if (Joined && Find(world.Me) == null && now > joinAt)
            {
                joinAt = now + 2f;
                Send(Host, writer => writer.Write((byte)Kind.Join));
            }
        }

        private void TakeOver()
        {
            MiniPlayer old = Find(Host);
            if (old != null)
            {
                Roster.Remove(old);
                if (Phase != MiniPhase.Lobby)
                    Mode.Gone(old);
            }
            Host = world.Me;
            epoch++;
            Random = new System.Random(Environment.TickCount ^ world.Me * 7919);
            foreach (MiniPlayer player in Roster)
            {
                player.graceUntil = world.Now + 2.5f;
                player.goal = player.body.head;
            }
            if (Phase != MiniPhase.Lobby)
            {
                if (OnMap && mapPlaces.Count == 0)
                    mapPlaces.AddRange(Roster.Where(player => player.playing).Select(player => player.place));
                Mode.TakeOver();
            }
            Note(NoteHost, Host);
            dirty = soon = true;
        }

        private void Remove(MiniPlayer player)
        {
            Roster.Remove(player);
            Note(NoteLeft, player.actor);
            if (Phase == MiniPhase.Countdown || Phase == MiniPhase.Playing)
                Mode.Gone(player);
            dirty = true;
        }

        private void RunHost(float now, float delta)
        {
            for (int i = Roster.Count - 1; i >= 0; i--)
                if (i < Roster.Count && !Roster[i].Bot && Roster[i].actor != world.Me && !world.Present(Roster[i].actor))
                    Remove(Roster[i]);

            if (Phase != MiniPhase.Lobby)
            {
                ReadBodies(now, delta);
                switch (Phase)
                {
                    case MiniPhase.Countdown when Left <= 0f:
                        Phase = MiniPhase.Playing;
                        Left = Mode.Length;
                        Clock = 0f;
                        dirty = soon = true;
                        break;
                    case MiniPhase.Playing:
                        Play(now, delta);
                        break;
                    case MiniPhase.RoundOver when Left <= 0f:
                        if (!NextRound())
                            ToLobby();
                        break;
                    case MiniPhase.Finished when Left <= 0f:
                        ToLobby();
                        break;
                }
                if (now >= moveAt && (Mode.Mobs.Count > 0 || Roster.Any(player => player.Bot)))
                {
                    moveAt = now + 0.12f;
                    SendMoves();
                }
            }

            if (soon || dirty && now >= sendAt || now >= sendAt + 1f)
                SendState();
        }

        private void ReadBodies(float now, float delta)
        {
            foreach (MiniPlayer player in Roster)
            {
                if (player.Bot)
                    continue;
                player.placed = world.Body(player.actor, out MiniBody body);
                if (!player.placed)
                    continue;
                if (delta > 0f)
                    player.velocity = Vector3.Lerp(player.velocity, (body.head - player.body.head) / delta, 0.2f);
                player.body = body;
            }
        }

        private void Play(float now, float delta)
        {
            if (Roster.Count(player => player.playing && !player.Bot) == 0)
            {
                EndRound();
                return;
            }
            foreach (MiniPlayer player in Roster.ToArray())
            {
                if (!player.playing || Phase != MiniPhase.Playing)
                    continue;
                MiniArms.Arm arm = MiniArms.Of(player.weapon);
                player.budget = Mathf.Min(player.budget + arm.second * 1.5f * delta, arm.burst * 4f + arm.second * 0.5f);
                if (!player.alive && player.back > 0f && player.back <= 0.011f)
                {
                    player.back = 0f;
                    Restore(player);
                    Put(player, FarSpawn(player));
                    Mode.Spawned(player);
                }
                if (!player.placed || now < player.graceUntil || OnMap)
                    continue;
                Vector3 head = player.body.head;
                if (head.y > Arena.floor && new Vector2(head.x, head.z).magnitude < Arena.reach + 20f)
                    continue;
                if (player.alive)
                    Mode.Fell(player);
                else if (player.back <= 0f)
                    Put(player, Arena.stand);
            }
            if (Phase != MiniPhase.Playing)
                return;
            Mode.Tick(delta);
            if (Phase == MiniPhase.Playing && Left <= 0f)
                Mode.TimeUp();
        }

        #endregion
    }
}
