/*
 * ii's Stupid Menu  Modules/Classes/Disasters/DisasterNet.cs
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

namespace iiMenu.Modules.Classes.Disasters
{
    /// <summary>
    /// Finds the others in the room who have Disaster Networking on, and tells them what you started and stopped.
    /// A disaster is 37 bytes, because everything in it follows from its seed and age. Nobody else gets more than one hello.
    /// </summary>
    public static class DisasterNet
    {
        private const string Command = "disasters";
        private const byte Version = 1, Hello = 1, HelloBack = 2, Bye = 3, Begun = 4, Ended = 5;
        // A hello can carry what runs already. Hellos and disasters count for more, because they make others answer and build
        private const int RecordLength = 37, MostRecords = 4, MostPoints = 16;
        private const float CountSeconds = 5f;

        private static readonly HashSet<int> users = new HashSet<int>();
        private static readonly Dictionary<int, (float since, int count)> counts = new Dictionary<int, (float, int)>();
        private static string room;
        private static float tidyAt;
        private static bool on, friendsOnly;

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
        }

        private static void Greet()
        {
            if (!InRoom)
                return;
            RaiseEventOptions options = friendsOnly ? new RaiseEventOptions { TargetActors = Friends.GetAllNetworkActorNumbers() } : new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            if (!friendsOnly || options.TargetActors.Length > 0)
                Raise(Pack(Hello, Disasters.Own()), options);
        }

        private static void Leave()
        {
            Send(users.ToArray(), new[] { Version, Bye });
            ForgetAll();
        }

        private static void ForgetAll()
        {
            foreach (int user in users.ToArray())
                Forget(user);
        }

        private static void Forget(int user)
        {
            if (users.Remove(user))
                Disasters.Remove(user);
        }

        private static void Raise(byte[] packet, RaiseEventOptions options) =>
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, packet }, options, SendOptions.SendReliable);

        private static void Send(int[] targets, byte[] packet)
        {
            if (InRoom && targets.Length > 0)
                Raise(packet, new RaiseEventOptions { TargetActors = targets });
        }

        internal static void Started(Disaster one)
        {
            if (on)
                Send(users.ToArray(), Pack(Begun, new[] { one }));
        }

        internal static void StoppedAll()
        {
            if (on)
                Send(users.ToArray(), new[] { Version, Ended });
        }

        public static void Update()
        {
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now != room)
            {
                room = now;
                ForgetAll();
                counts.Clear();
                Greet();
            }
            if (Time.unscaledTime < tidyAt || !InRoom)
                return;
            tidyAt = Time.unscaledTime + 1f;
            foreach (int user in users.ToArray())
                if (PhotonNetwork.CurrentRoom.GetPlayer(user) == null || !Allowed(user))
                    Forget(user);
        }

        private static bool Allowed(int actor) => !friendsOnly || Friends.IsPlayerFriend(PhotonNetwork.CurrentRoom.GetPlayer(actor));

        private static void Receive(EventData data)
        {
            if (data.Code != Friends.FriendByte || !InRoom || room != PhotonNetwork.CurrentRoom.Name || !(data.CustomData is object[] args) || args.Length < 2 || !(args[0] is string command) || command != Command || !(args[1] is byte[] packet))
                return;
            int sender = data.Sender;
            int records = (packet.Length - 2) / RecordLength;
            if (packet.Length < 2 || records > MostRecords || packet.Length != 2 + records * RecordLength || packet[0] != Version || PhotonNetwork.CurrentRoom.GetPlayer(sender) == null || !Allowed(sender))
                return;

            // These only take away
            if (packet[1] == Bye)
                Forget(sender);
            else if (packet[1] == Ended)
                Disasters.Remove(sender);
            if (packet[1] != Hello && packet[1] != HelloBack && (packet[1] != Begun || !users.Contains(sender)))
                return;

            (float since, int count) = counts.TryGetValue(sender, out (float, int) before) ? before : (Time.unscaledTime, 0);
            if (Time.unscaledTime > since + CountSeconds)
                (since, count) = (Time.unscaledTime, 0);
            count += (packet[1] == Hello ? 4 : 1) + 2 * records;
            counts[sender] = (since, Mathf.Min(count, MostPoints + 1));
            if (count > MostPoints)
                return;

            if (packet[1] != Begun)
                users.Add(sender);
            if (packet[1] == Hello)
                Send(new[] { sender }, Pack(HelloBack, Disasters.Own()));
            for (int i = 0; i < records; i++)
                Unpack(packet, 2 + i * RecordLength, sender);
        }

        public static byte[] Pack(byte type, IEnumerable<Disaster> disasters)
        {
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(Version);
                writer.Write(type);
                foreach (Disaster one in disasters.Take(MostRecords))
                {
                    writer.Write((byte)one.kind);
                    writer.Write(one.seed);
                    foreach (float number in new[] { one.spot.x, one.spot.y, one.spot.z, one.heading, one.size, one.strength, one.length, one.age })
                        writer.Write(number);
                }
                return stream.ToArray();
            }
        }

        /// <summary>Starts the disaster at a place in a packet, or does nothing when anything about it is wrong.</summary>
        public static Disaster Unpack(byte[] packet, int at, int sender)
        {
            if (packet[at] >= Disasters.Names.Length)
                return null;
            float[] numbers = new float[8];
            for (int i = 0; i < numbers.Length; i++)
            {
                numbers[i] = BitConverter.ToSingle(packet, at + 5 + i * 4);
                if (float.IsNaN(numbers[i]) || Mathf.Abs(numbers[i]) > 40000f)
                    return null;
            }
            float length = numbers[6], age = numbers[7];
            if (length < 5f || age < 0f || age > length - 1f)
                return null;
            return Disasters.Add((DisasterKind)packet[at], sender, BitConverter.ToUInt32(packet, at + 1), new Vector3(numbers[0], numbers[1], numbers[2]), numbers[3],
                Mathf.Clamp(numbers[4], 0.25f, 3f), Mathf.Clamp(numbers[5], 0.25f, 2f), length, age);
        }
    }
}
