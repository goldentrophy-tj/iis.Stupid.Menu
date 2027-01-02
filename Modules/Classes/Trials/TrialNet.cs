/*
 * ii's Stupid Menu  Modules/Classes/Trials/TrialNet.cs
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

using ExitGames.Client.Photon;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Networking;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Trials
{
    /// <summary>Shares best times, where you are on a course and ghosts with the others in the room who have Parkour Trials on. Nobody else gets more than one hello.</summary>
    public static class TrialNet
    {
        private const string Command = "trial";
        private const byte Version = 1, Hello = 1, HelloBack = 2, Bye = 3, Times = 10, Live = 11, Ask = 12, Part = 13;
        private const int LargestPacket = 1200, MostPackets = 40, PartSize = 1000, LargestGhost = 64 * PartSize, MostTimes = 400, TimesPerPacket = 100;

        public sealed class Runner
        {
            public readonly Dictionary<uint, int> clean = new Dictionary<uint, int>(), modded = new Dictionary<uint, int>();
            public uint course;
            public int next, milliseconds;
            public float heardAt = -100f;
            internal float greetedAt = -100f, askedAt = -100f, toldAt = -100f, since;
            internal int count;
        }

        private sealed class Download
        {
            public int from, next;
            public uint course;
            public float until;
            public MemoryStream bytes = new MemoryStream();
        }

        private static readonly Dictionary<int, Runner> runners = new Dictionary<int, Runner>();
        // Everyone who sent something, so a stranger cannot get around the limits by never saying hello
        private static readonly Dictionary<int, Runner> senders = new Dictionary<int, Runner>();
        private static readonly Queue<(int to, byte[] packet)> parts = new Queue<(int, byte[])>();
        private static Download download;
        private static string room;
        private static float tidyAt, partAt;
        private static bool on, friendsOnly;
        private static int users;

        public static bool shareGhosts = true;
        /// <summary>A ghost you asked for came in, or null when it did not.</summary>
        public static Action<TrialGhost> Arrived;

        public static bool FriendsOnly
        {
            set
            {
                if (friendsOnly == value)
                    return;
                if (on)
                    Leave();
                friendsOnly = value;
                if (on)
                    Greet(Hello);
            }
        }

        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;
        public static IEnumerable<KeyValuePair<int, Runner>> Runners => runners;

        public static string NameOf(int actor)
        {
            Player player = InRoom ? PhotonNetwork.CurrentRoom.GetPlayer(actor) : null;
            return player == null ? "Someone" : Players.CleanPlayerName(player.NickName);
        }

        /// <summary>Parkour Trials and Car Races both use it, so it stays on until the last of them is off.</summary>
        public static void Enable()
        {
            if (users++ > 0)
                return;
            on = true;
            room = null;
            ManagerRegistry.NetworkingClient.EventReceived += Receive;
        }

        public static void Disable()
        {
            if (users == 0 || --users > 0)
                return;
            on = false;
            ManagerRegistry.NetworkingClient.EventReceived -= Receive;
            Leave();
            senders.Clear();
        }

        private static void Greet(byte kind)
        {
            if (!InRoom)
                return;
            RaiseEventOptions options = friendsOnly ? new RaiseEventOptions { TargetActors = Friends.GetAllNetworkActorNumbers() } : new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            if (!friendsOnly || options.TargetActors.Length > 0)
                Raise(new[] { Version, kind }, options, true);
        }

        private static void Leave()
        {
            Send(runners.Keys.ToArray(), new[] { Version, Bye }, true);
            runners.Clear();
            parts.Clear();
            StopDownload();
        }

        private static void Raise(byte[] packet, RaiseEventOptions options, bool certain) =>
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, packet }, options, certain ? SendOptions.SendReliable : SendOptions.SendUnreliable);

        private static void Send(int[] targets, byte[] packet, bool certain)
        {
            if (InRoom && targets.Length > 0)
                Raise(packet, new RaiseEventOptions { TargetActors = targets }, certain);
        }

        private static byte[] Packet(byte kind, Action<BinaryWriter> write)
        {
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(Version);
                writer.Write(kind);
                write(writer);
                return stream.ToArray();
            }
        }

        #region Sending

        public static void SendTime(uint course, int milliseconds, bool modded) =>
            Send(runners.Keys.ToArray(), Packet(Times, writer =>
            {
                writer.Write((byte)1);
                Write(writer, course, milliseconds, modded);
            }), true);

        private static void Write(BinaryWriter writer, uint course, int milliseconds, bool modded)
        {
            writer.Write(course);
            writer.Write(milliseconds);
            writer.Write(modded);
        }

        private static void SendTimes(int to)
        {
            List<(uint id, int milliseconds, bool modded)> mine = new List<(uint, int, bool)>();
            foreach ((uint id, TrialRecord record) in TrialStore.Records())
                foreach (bool modded in new[] { false, true })
                    if (record.Best(modded) is TrialTime best)
                        mine.Add((id, best.milliseconds, modded));
            for (int i = 0; i < Math.Min(mine.Count, MostTimes); i += TimesPerPacket)
            {
                var some = mine.Skip(i).Take(Math.Min(TimesPerPacket, MostTimes - i)).ToArray();
                Send(new[] { to }, Packet(Times, writer =>
                {
                    writer.Write((byte)some.Length);
                    foreach ((uint id, int milliseconds, bool modded) in some)
                        Write(writer, id, milliseconds, modded);
                }), true);
            }
        }

        /// <summary>Next is 0 when you stopped.</summary>
        public static void SendLive(uint course, int next, int milliseconds) =>
            Send(runners.Keys.ToArray(), Packet(Live, writer =>
            {
                writer.Write(course);
                writer.Write((byte)next);
                writer.Write(milliseconds);
            }), false);

        /// <summary>Asks the fastest clean runner in the room for their ghost. False when nobody has a time.</summary>
        public static bool AskGhost(uint course)
        {
            var best = runners.Where(pair => pair.Value.clean.ContainsKey(course)).OrderBy(pair => pair.Value.clean[course]).FirstOrDefault();
            if (best.Value == null)
                return false;
            download = new Download { from = best.Key, course = course, until = Time.unscaledTime + 8f };
            Send(new[] { best.Key }, Packet(Ask, writer => writer.Write(course)), true);
            return true;
        }

        private static void StopDownload()
        {
            if (download == null)
                return;
            download = null;
            Arrived?.Invoke(null);
        }

        #endregion

        public static void Update()
        {
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now != room)
            {
                room = now;
                runners.Clear();
                senders.Clear();
                parts.Clear();
                StopDownload();
                Greet(Hello);
            }
            if (!InRoom)
                return;

            if (parts.Count > 0 && Time.unscaledTime > partAt)
            {
                partAt = Time.unscaledTime + 0.1f;
                (int to, byte[] packet) = parts.Dequeue();
                if (runners.ContainsKey(to))
                    Send(new[] { to }, packet, true);
            }
            if (download != null && Time.unscaledTime > download.until)
                StopDownload();

            if (Time.unscaledTime < tidyAt)
                return;
            tidyAt = Time.unscaledTime + 1f;
            foreach (int actor in senders.Keys.Union(runners.Keys).ToArray())
                if (PhotonNetwork.CurrentRoom.GetPlayer(actor) == null || !Allowed(actor))
                {
                    runners.Remove(actor);
                    senders.Remove(actor);
                }
        }

        private static bool Allowed(int actor) => !friendsOnly || Friends.IsPlayerFriend(PhotonNetwork.CurrentRoom.GetPlayer(actor));

        private static void Receive(EventData data)
        {
            if (data.Code != Friends.FriendByte || !InRoom || room != PhotonNetwork.CurrentRoom.Name || !(data.CustomData is object[] args) || args.Length != 2 || !(args[0] is string command) || command != Command || !(args[1] is byte[] packet))
                return;
            int sender = data.Sender;
            if (packet.Length < 2 || packet.Length > LargestPacket || packet[0] != Version || PhotonNetwork.CurrentRoom.GetPlayer(sender) == null || !Allowed(sender))
                return;

            if (!senders.TryGetValue(sender, out Runner runner))
                senders[sender] = runner = new Runner();
            if (Time.unscaledTime > runner.since + 1f)
            {
                runner.since = Time.unscaledTime;
                runner.count = 0;
            }
            if (++runner.count > MostPackets)
                return;

            switch (packet[1])
            {
                case Hello:
                case HelloBack:
                    bool isNew = !runners.ContainsKey(sender);
                    if (Time.unscaledTime < runner.greetedAt + 0.5f)
                        return;
                    runner.greetedAt = Time.unscaledTime;
                    runners[sender] = runner;
                    if (packet[1] == Hello)
                        Send(new[] { sender }, new[] { Version, HelloBack }, true);
                    if ((isNew || packet[1] == Hello) && Time.unscaledTime > runner.toldAt + 3f)
                    {
                        runner.toldAt = Time.unscaledTime;
                        SendTimes(sender);
                    }
                    return;
                case Bye:
                    runners.Remove(sender);
                    return;
            }
            if (!runners.ContainsKey(sender))
                return;
            try
            {
                using (MemoryStream stream = new MemoryStream(packet, 2, packet.Length - 2, false))
                using (BinaryReader reader = new BinaryReader(stream))
                    Read(sender, runner, packet[1], reader);
            }
            catch (Exception e)
            {
                if (Logs.ShouldLogRepeated("trial-packet", out int times))
                    Logs.LogError($"Bad trial packet (x{times}): {e.Message}");
            }
        }

        private static void Read(int sender, Runner runner, byte kind, BinaryReader reader)
        {
            uint course;
            switch (kind)
            {
                case Times:
                    int count = Math.Min((int)reader.ReadByte(), TimesPerPacket);
                    for (int i = 0; i < count; i++)
                    {
                        course = reader.ReadUInt32();
                        int milliseconds = reader.ReadInt32();
                        Dictionary<uint, int> times = reader.ReadBoolean() ? runner.modded : runner.clean;
                        if (milliseconds > 0 && milliseconds < 3600000 && (times.Count < MostTimes || times.ContainsKey(course)))
                            times[course] = milliseconds;
                    }
                    return;
                case Live:
                    course = reader.ReadUInt32();
                    byte next = reader.ReadByte();
                    int elapsed = reader.ReadInt32();
                    if (next > Trial.MostPoints || elapsed < 0 || elapsed > 3600000)
                        return;
                    runner.course = course;
                    runner.next = next;
                    runner.milliseconds = elapsed;
                    runner.heardAt = Time.unscaledTime;
                    return;
                case Ask:
                    course = reader.ReadUInt32();
                    if (!shareGhosts || Time.unscaledTime < runner.askedAt + 5f || parts.Count > 200)
                        return;
                    runner.askedAt = Time.unscaledTime;
                    byte[] ghost = TrialStore.GhostBytes(course);
                    if (ghost == null || ghost.Length > LargestGhost)
                        return;
                    int all = (ghost.Length + PartSize - 1) / PartSize;
                    for (int i = 0; i < all; i++)
                    {
                        int part = i, size = Math.Min(PartSize, ghost.Length - i * PartSize);
                        parts.Enqueue((sender, Packet(Part, writer =>
                        {
                            writer.Write(course);
                            writer.Write((byte)part);
                            writer.Write((byte)all);
                            writer.Write((ushort)size);
                            writer.Write(ghost, part * PartSize, size);
                        })));
                    }
                    return;
                case Part:
                    course = reader.ReadUInt32();
                    int index = reader.ReadByte(), total = reader.ReadByte(), length = reader.ReadUInt16();
                    if (download == null || download.from != sender || download.course != course || index != download.next || total == 0 || total > LargestGhost / PartSize || index >= total || length == 0 || length > PartSize)
                        return;
                    byte[] bytes = reader.ReadBytes(length);
                    if (bytes.Length != length)
                        return;
                    download.bytes.Write(bytes, 0, length);
                    download.next++;
                    download.until = Time.unscaledTime + 8f;
                    if (download.next < total)
                        return;
                    TrialGhost arrived = TrialGhost.Load(download.bytes.ToArray());
                    download = null;
                    if (arrived != null)
                    {
                        arrived.name = NameOf(sender);
                        if (arrived.course != course || arrived.modded)
                            arrived = null;
                    }
                    Arrived?.Invoke(arrived);
                    return;
            }
        }
    }
}
