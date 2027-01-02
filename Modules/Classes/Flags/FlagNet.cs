/*
 * ii's Stupid Menu  Modules/Classes/Flags/FlagNet.cs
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

using iiMenu.Modules.Classes.Toys;
using ExitGames.Client.Photon;
using iiMenu.Core;
using iiMenu.Libraries.Networking;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Flags
{
    /// <summary>Tells the others in the room who have Flags on where your flags are. Only changes are sent: everyone works out the throws and the hands themselves.</summary>
    public static class FlagNet
    {
        private const string Command = "flags";
        private const byte Version = 1, Hello = 1, HelloBack = 2, Bye = 3, Put = 4, Gone = 5;
        private const int LargestPacket = 4096, MostPackets = 30;
        private const float SendInterval = 0.1f;

        private static readonly HashSet<int> users = new HashSet<int>();
        private static readonly Dictionary<int, float> greeted = new Dictionary<int, float>();
        private static readonly Dictionary<int, (float since, int count)> counts = new Dictionary<int, (float, int)>();
        private static readonly HashSet<ushort> changed = new HashSet<ushort>(), gone = new HashSet<ushort>();
        private static string room;
        private static float tidyAt, sendAt;
        private static bool on, friendsOnly;

        public static bool FriendsOnly
        {
            get => friendsOnly;
            set
            {
                if (friendsOnly == value)
                    return;
                if (on)
                    Leave();
                friendsOnly = value;
                if (on)
                    Greet();
            }
        }

        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;

        public static void Enable()
        {
            on = true;
            room = null;
            ManagerRegistry.NetworkingClient.EventReceived += Receive;
        }

        public static void Disable()
        {
            on = false;
            ManagerRegistry.NetworkingClient.EventReceived -= Receive;
            Leave();
            changed.Clear();
            gone.Clear();
        }

        public static void Changed(PoleFlag flag) => changed.Add(flag.id);

        public static void Removed(PoleFlag flag)
        {
            changed.Remove(flag.id);
            gone.Add(flag.id);
        }

        private static void Greet()
        {
            if (!InRoom)
                return;
            RaiseEventOptions options = friendsOnly ? new RaiseEventOptions { TargetActors = Friends.GetAllNetworkActorNumbers() } : new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            if (!friendsOnly || options.TargetActors.Length > 0)
                Raise(new[] { Version, Hello }, options);
        }

        private static void Leave()
        {
            Send(users.ToArray(), new[] { Version, Bye });
            foreach (int user in users.ToArray())
                Forget(user);
        }

        private static void Forget(int user)
        {
            users.Remove(user);
            FlagMod.Left(user);
        }

        private static void Raise(byte[] packet, RaiseEventOptions options) =>
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, packet }, options, SendOptions.SendReliable);

        private static void Send(int[] targets, byte[] packet)
        {
            if (InRoom && targets.Length > 0)
                Raise(packet, new RaiseEventOptions { TargetActors = targets });
        }

        private static byte[] Pack(byte kind, Action<BinaryWriter> write)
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

        private static void Tell(int[] targets, List<PoleFlag> flags)
        {
            if (flags.Count > 0)
                Send(targets, Pack(Put, writer =>
                {
                    writer.Write((byte)flags.Count);
                    foreach (PoleFlag flag in flags)
                        FlagMod.Describe(flag).Write(writer);
                }));
        }

        public static void Update()
        {
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now != room)
            {
                room = now;
                foreach (int user in users.ToArray())
                    Forget(user);
                counts.Clear();
                greeted.Clear();
                Greet();
            }

            if (Time.unscaledTime > sendAt && changed.Count + gone.Count > 0)
            {
                sendAt = Time.unscaledTime + SendInterval;
                if (users.Count > 0)
                {
                    int[] targets = users.ToArray();
                    Tell(targets, FlagMod.Own.Where(flag => changed.Contains(flag.id)).ToList());
                    if (gone.Count > 0)
                        Send(targets, Pack(Gone, writer =>
                        {
                            writer.Write((byte)Mathf.Min(gone.Count, 255));
                            foreach (ushort id in gone.Take(255))
                                writer.Write(id);
                        }));
                }
                changed.Clear();
                gone.Clear();
            }

            if (Time.unscaledTime < tidyAt || !InRoom)
                return;
            tidyAt = Time.unscaledTime + 1f;
            foreach (int user in users.ToArray())
                if (PhotonNetwork.CurrentRoom.GetPlayer(user) == null || !Allowed(user))
                    Forget(user);
        }

        public static bool Allowed(int actor) => !friendsOnly || Friends.IsPlayerFriend(PhotonNetwork.CurrentRoom.GetPlayer(actor));

        private static void Receive(EventData data)
        {
            if (data.Code != Friends.FriendByte || !InRoom || room != PhotonNetwork.CurrentRoom.Name || !(data.CustomData is object[] args) || args.Length < 2 || !(args[0] is string command) || command != Command || !(args[1] is byte[] packet))
                return;
            int sender = data.Sender;
            if (packet.Length < 2 || packet.Length > LargestPacket || packet[0] != Version || sender == PhotonNetwork.LocalPlayer.ActorNumber || PhotonNetwork.CurrentRoom.GetPlayer(sender) == null || !Allowed(sender))
                return;

            (float since, int count) = counts.TryGetValue(sender, out (float, int) before) ? before : (Time.unscaledTime, 0);
            if (Time.unscaledTime > since + 1f)
                (since, count) = (Time.unscaledTime, 0);
            counts[sender] = (since, count + 1);
            if (count > MostPackets)
                return;

            switch (packet[1])
            {
                case Hello:
                case HelloBack:
                    if (greeted.TryGetValue(sender, out float last) && Time.unscaledTime < last + 0.5f)
                        return;
                    greeted[sender] = Time.unscaledTime;
                    bool known = !users.Add(sender);
                    if (packet[1] == Hello)
                        Send(new[] { sender }, new[] { Version, HelloBack });
                    if (!known || packet[1] == Hello)
                        Tell(new[] { sender }, FlagMod.Own);
                    return;
                case Bye:
                    Forget(sender);
                    return;
            }
            if (!users.Contains(sender) || !ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            try
            {
                using (MemoryStream stream = new MemoryStream(packet, 2, packet.Length - 2, false))
                using (BinaryReader reader = new BinaryReader(stream))
                {
                    int things = reader.ReadByte();
                    counts[sender] = (since, count + 1 + things / 8);
                    for (int i = 0; i < things && packet[1] == Put; i++)
                        FlagMod.Seen(sender, FlagRecord.Read(reader));
                    for (int i = 0; i < things && packet[1] == Gone; i++)
                        FlagMod.Lost(sender, reader.ReadUInt16());
                }
            }
            catch (Exception exception) when (exception is IOException || exception is System.IO.InvalidDataException)
            {
                if (Logs.ShouldLogRepeated("flag-packet", out int times))
                    Logs.LogError($"Bad flag packet (x{times}): {exception.Message}");
            }
        }
    }
}
