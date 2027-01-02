/*
 * ii's Stupid Menu  Modules/Classes/Tables/TableNet.cs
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

namespace iiMenu.Modules.Classes.Tables
{
    /// <summary>Finds the others in the room who have Table Games on, and carries packets between them. Nobody else gets more than one hello.</summary>
    public static class TableNet
    {
        private const string Command = "tables";
        private const byte Version = 1, Hello = 1, HelloBack = 2, Bye = 3;
        private const int LargestPacket = 4096, MostPackets = 60;

        private static readonly HashSet<int> users = new HashSet<int>();
        private static readonly Dictionary<int, float> greeted = new Dictionary<int, float>();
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
                    Join();
            }
        }

        /// <summary>0 when not in a room.</summary>
        public static int Me => InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 0;
        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;
        public static IEnumerable<int> Users => users;

        public static string NameOf(int actor)
        {
            Player player = InRoom ? PhotonNetwork.CurrentRoom.GetPlayer(actor) : null;
            return player == null ? actor == Me ? "You" : "Someone" : Players.CleanPlayerName(player.NickName);
        }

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

        private static void Join() => Greet(Hello);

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
            Send(users.ToArray(), new[] { Version, Bye }, true);
            foreach (int user in users.ToArray())
                Forget(user);
        }

        private static void Forget(int user)
        {
            users.Remove(user);
            TableGames.Left(user);
        }

        private static void Raise(byte[] packet, RaiseEventOptions options, bool certain) =>
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, packet }, options, certain ? SendOptions.SendReliable : SendOptions.SendUnreliable);

        private static void Send(int[] targets, byte[] packet, bool certain)
        {
            if (InRoom && targets.Length > 0)
                Raise(packet, new RaiseEventOptions { TargetActors = targets }, certain);
        }

        /// <summary>The first byte is what kind of packet it is, from 10 up.</summary>
        public static void Send(int target, bool certain, Action<BinaryWriter> write)
        {
            if (target >= 0 && !users.Contains(target))
                return;
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(Version);
                write(writer);
                Send(target >= 0 ? new[] { target } : users.ToArray(), stream.ToArray(), certain);
            }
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
                TableGames.NewRoom();
                Join();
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
            if (packet.Length < 2 || packet.Length > LargestPacket || packet[0] != Version || PhotonNetwork.CurrentRoom.GetPlayer(sender) == null || !Allowed(sender))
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
                        Send(new[] { sender }, new[] { Version, HelloBack }, true);
                    if (!known || packet[1] == Hello)
                        TableGames.Joined(sender);
                    return;
                case Bye:
                    Forget(sender);
                    return;
            }
            if (!users.Contains(sender))
                return;
            try
            {
                using (MemoryStream stream = new MemoryStream(packet, 1, packet.Length - 1, false))
                using (BinaryReader reader = new BinaryReader(stream))
                    TableGames.Receive(sender, reader);
            }
            catch (Exception e)
            {
                if (Logs.ShouldLogRepeated("table-packet", out int times))
                    Logs.LogError($"Bad table packet (x{times}): {e.Message}");
            }
        }
    }
}
