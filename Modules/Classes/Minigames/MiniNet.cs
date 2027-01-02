/*
 * ii's Stupid Menu  Modules/Classes/Minigames/MiniNet.cs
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

namespace iiMenu.Modules.Classes.Minigames
{
    /// <summary>Finds the others in the room who have Minigames on, and carries packets between them. Nobody else gets more than one hello.</summary>
    public static class MiniNet
    {
        private const string Command = "minigames";
        private const byte Version = 2, Hello = 1, HelloBack = 2, Bye = 3, Game = 4;
        private const int LargestPacket = 4096, MostPackets = 90;

        private static readonly HashSet<int> users = new HashSet<int>();
        private static readonly Dictionary<int, float> greeted = new Dictionary<int, float>();
        private static readonly Dictionary<int, (float since, int count)> counts = new Dictionary<int, (float, int)>();
        private static int[] everyone = Array.Empty<int>();
        private static string room;
        private static float tidyAt;
        private static bool on, friendsOnly;

        public static Action<int, byte[]> Got;
        public static Action RoomChanged;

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
        /// <summary>1 when not in a room, since you can also play alone.</summary>
        public static int Me => InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;
        public static bool Present(int actor) => actor == Me || users.Contains(actor);

        public static string NameOf(int actor)
        {
            if (actor >= MiniMatch.FirstBot)
                return $"Bot {actor - MiniMatch.FirstBot + 1}";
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
            greeted.Clear();
            counts.Clear();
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
            SendTo(everyone, new[] { Version, Bye }, true);
            users.Clear();
            everyone = Array.Empty<int>();
        }

        private static void Forget(int user)
        {
            if (users.Remove(user))
                everyone = users.ToArray();
        }

        private static void Raise(byte[] packet, RaiseEventOptions options, bool certain) =>
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, packet }, options, certain ? SendOptions.SendReliable : SendOptions.SendUnreliable);

        private static void SendTo(int[] targets, byte[] packet, bool certain)
        {
            if (InRoom && targets.Length > 0)
                Raise(packet, new RaiseEventOptions { TargetActors = targets }, certain);
        }

        /// <summary>To one user, or to all of them when target is 0.</summary>
        public static void Send(int target, bool certain, byte[] packet)
        {
            if (target != 0 && !users.Contains(target))
                return;
            byte[] whole = new byte[packet.Length + 2];
            whole[0] = Version;
            whole[1] = Game;
            Buffer.BlockCopy(packet, 0, whole, 2, packet.Length);
            SendTo(target != 0 ? new[] { target } : everyone, whole, certain);
        }

        public static void Update()
        {
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now != room)
            {
                room = now;
                users.Clear();
                everyone = Array.Empty<int>();
                counts.Clear();
                greeted.Clear();
                RoomChanged();
                Greet(Hello);
            }
            if (Time.unscaledTime < tidyAt || !InRoom)
                return;
            tidyAt = Time.unscaledTime + 0.5f;
            foreach (int user in everyone)
                if (PhotonNetwork.CurrentRoom.GetPlayer(user) == null || !Allowed(user))
                    Forget(user);
        }

        private static bool Allowed(int actor) => !friendsOnly || Friends.IsPlayerFriend(PhotonNetwork.CurrentRoom.GetPlayer(actor));

        private static void Receive(EventData data)
        {
            if (data.Code != Friends.FriendByte || !InRoom || room != PhotonNetwork.CurrentRoom.Name || !(data.CustomData is object[] args) || args.Length < 2 || !(args[0] is string command) || command != Command || !(args[1] is byte[] packet))
                return;
            int sender = data.Sender;
            if (packet.Length < 2 || packet.Length > LargestPacket || packet[0] != Version || sender == Me || PhotonNetwork.CurrentRoom.GetPlayer(sender) == null || !Allowed(sender))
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
                    if (users.Add(sender))
                        everyone = users.ToArray();
                    if (packet[1] == Hello)
                        SendTo(new[] { sender }, new[] { Version, HelloBack }, true);
                    return;
                case Bye:
                    Forget(sender);
                    return;
                case Game:
                    if (!users.Contains(sender))
                        return;
                    try
                    {
                        byte[] inside = new byte[packet.Length - 2];
                        Buffer.BlockCopy(packet, 2, inside, 0, inside.Length);
                        Got(sender, inside);
                    }
                    catch (Exception e) when (e is IOException || e is System.IO.InvalidDataException)
                    {
                        if (Logs.ShouldLogRepeated("minigame-packet", out int times))
                            Logs.LogError($"Bad minigame packet (x{times}): {e.Message}");
                    }
                    return;
            }
        }
    }
}
