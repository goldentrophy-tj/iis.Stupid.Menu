/*
 * ii's Stupid Menu  Modules/Classes/Sports/SportsNet.cs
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

namespace iiMenu.Modules.Classes.Sports
{
    /// <summary>Finds the others in the room who have a sport on, and carries packets between them. Nobody else gets more than one hello.</summary>
    public static class SportsNet
    {
        private const string Command = "sports";
        private const byte Version = 1, Hello = 1, HelloBack = 2, Bye = 3;
        private const int LargestPacket = 2048, MostPackets = 60;

        private static readonly HashSet<string> mods = new HashSet<string>();
        private static readonly HashSet<int> users = new HashSet<int>();
        private static readonly Dictionary<int, float> greeted = new Dictionary<int, float>();
        private static readonly Dictionary<int, (float since, int count)> counts = new Dictionary<int, (float, int)>();
        private static string room;
        private static float tidyAt;
        private static int updated;
        private static bool friendsOnly;

        public static bool FriendsOnly
        {
            set
            {
                if (friendsOnly == value)
                    return;
                if (mods.Count > 0)
                    Leave();
                friendsOnly = value;
                if (mods.Count > 0)
                    Greet(Hello);
            }
        }

        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;
        /// <summary>0 when not in a room.</summary>
        public static int Me => InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 0;
        public static bool Present(int actor) => actor == Me || users.Contains(actor);

        public static string NameOf(int actor)
        {
            Player player = InRoom ? PhotonNetwork.CurrentRoom.GetPlayer(actor) : null;
            return player == null ? actor == Me ? "You" : "Someone" : Players.CleanPlayerName(player.NickName);
        }

        public static void Use(string mod)
        {
            if (!mods.Add(mod))
                return;
            if (mods.Count == 1)
            {
                room = null;
                ManagerRegistry.NetworkingClient.EventReceived += Receive;
            }
            else
                // Whoever was already found has to tell about this sport again
                Greet(Hello);
        }

        public static void Drop(string mod)
        {
            if (!mods.Remove(mod) || mods.Count > 0)
                return;
            ManagerRegistry.NetworkingClient.EventReceived -= Receive;
            Leave();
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
            Raise(users.ToArray(), new[] { Version, Bye }, true);
            foreach (int user in users.ToArray())
                Forget(user);
        }

        private static void Forget(int user)
        {
            users.Remove(user);
            foreach (Sport sport in Sport.All)
                sport.Left(user);
        }

        private static void Raise(byte[] packet, RaiseEventOptions options, bool certain) =>
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, packet }, options, certain ? SendOptions.SendReliable : SendOptions.SendUnreliable);

        private static void Raise(int[] targets, byte[] packet, bool certain)
        {
            if (InRoom && targets.Length > 0)
                Raise(packet, new RaiseEventOptions { TargetActors = targets }, certain);
        }

        /// <summary>To everyone when target is -1. kind goes from 10 up.</summary>
        public static void Send(int target, byte kind, bool certain, Action<BinaryWriter> write)
        {
            if (users.Count == 0 || target >= 0 && !users.Contains(target))
                return;
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(Version);
                writer.Write(kind);
                write(writer);
                Raise(target >= 0 ? new[] { target } : users.ToArray(), stream.ToArray(), certain);
            }
        }

        public static void Update()
        {
            if (updated == Time.frameCount)
                return;
            updated = Time.frameCount;
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now != room)
            {
                room = now;
                foreach (int user in users.ToArray())
                    Forget(user);
                counts.Clear();
                greeted.Clear();
                foreach (Sport sport in Sport.All)
                    sport.NewRoom();
                Greet(Hello);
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
                    users.Add(sender);
                    if (packet[1] == Hello)
                        Raise(new[] { sender }, new[] { Version, HelloBack }, true);
                    foreach (Sport sport in Sport.All)
                        sport.Joined(sender);
                    return;
                case Bye:
                    Forget(sender);
                    return;
            }
            if (!users.Contains(sender))
                return;
            try
            {
                using (MemoryStream stream = new MemoryStream(packet, 2, packet.Length - 2, false))
                using (BinaryReader reader = new BinaryReader(stream))
                    if (packet[1] == RockPaperScissors.Shown)
                        RockPaperScissors.Receive(sender, reader);
                    else
                        Sport.Receive(sender, packet[1], reader);
            }
            catch (Exception e)
            {
                if (Logs.ShouldLogRepeated("sports-packet", out int times))
                    Logs.LogError($"Bad sports packet (x{times}): {e.Message}");
            }
        }
    }
}
