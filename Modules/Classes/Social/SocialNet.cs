/*
 * ii's Stupid Menu  Modules/Classes/Social/SocialNet.cs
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
using System.Text;
using UnityEngine;

namespace iiMenu.Modules.Classes.Social
{
    public interface ISocialPart
    {
        /// <summary>Somebody in the room has this mod on now, and so do you.</summary>
        void Joined(int actor);
        void Left(int actor);
        void NewRoom();
        void Receive(int sender, byte kind, BinaryReader packet);
    }

    /// <summary>Text that goes over the network: short, on one line and without tags.</summary>
    public static class SocialText
    {
        public static string Clean(string text, int most)
        {
            StringBuilder clean = new StringBuilder();
            foreach (char letter in text ?? "")
                if (!char.IsControl(letter) && letter != '<' && letter != '>' && letter != '\u2028' && letter != '\u2029')
                    clean.Append(letter);
            string done = clean.ToString().Trim();
            if (done.Length > most)
                done = done.Substring(0, char.IsHighSurrogate(done[most - 1]) ? most - 1 : most).TrimEnd();
            return done;
        }

        public static void Write(BinaryWriter packet, string text, int most)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(Clean(text, most));
            packet.Write((byte)bytes.Length);
            packet.Write(bytes, 0, bytes.Length);
        }

        public static string Read(BinaryReader packet, int most)
        {
            int length = packet.ReadByte();
            byte[] bytes = packet.ReadBytes(length);
            if (bytes.Length != length)
                throw new EndOfStreamException();
            return Clean(Encoding.UTF8.GetString(bytes), most);
        }
    }

    /// <summary>Carries the packets of Entrance Card, Room Vote and Scrim Brackets between those who have them on. Nobody else gets more than one hello.</summary>
    public static class SocialNet
    {
        public const int Card = 0, Vote = 1, Bracket = 2;
        private const string Command = "social";
        private const byte Version = 1, Hello = 1, Features = 2;
        private const int LargestPacket = 2048, MostPackets = 20, FirstKind = 10;

        private static readonly ISocialPart[] parts = new ISocialPart[3];
        /// <summary>Which of the three each player has on, one bit each.</summary>
        private static readonly Dictionary<int, int> users = new Dictionary<int, int>();
        private static readonly Dictionary<int, (float since, int count)> counts = new Dictionary<int, (float, int)>();
        private static string room;
        private static float tidyAt;
        private static int lastFrame;
        private static bool friendsOnly;

        private static bool On => parts.Any(part => part != null);
        private static byte Mine => (byte)Enumerable.Range(0, parts.Length).Where(part => parts[part] != null).Sum(part => 1 << part);

        public static bool FriendsOnly
        {
            set
            {
                if (friendsOnly == value)
                    return;
                if (On)
                    Leave();
                friendsOnly = value;
                if (On)
                    Greet();
            }
        }

        /// <summary>0 when not in a room.</summary>
        public static int Me => InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 0;
        public static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;
        public static bool Present(int actor) => InRoom && PhotonNetwork.CurrentRoom.GetPlayer(actor) != null;
        public static IEnumerable<int> Users(int part) => users.Where(user => (user.Value >> part & 1) != 0).Select(user => user.Key);
        private static bool HasPart(int actor, int part) => users.TryGetValue(actor, out int has) && (has >> part & 1) != 0;

        public static string NameOf(int actor)
        {
            Player player = InRoom ? PhotonNetwork.CurrentRoom.GetPlayer(actor) : null;
            return player == null ? "Someone" : Players.CleanPlayerName(player.NickName, 16);
        }

        public static string IdOf(int actor) => (InRoom ? PhotonNetwork.CurrentRoom.GetPlayer(actor)?.UserId : null) ?? actor.ToString();

        public static void Enable(int part, ISocialPart handler)
        {
            bool first = !On;
            parts[part] = handler;
            if (first)
            {
                room = null;
                ManagerRegistry.NetworkingClient.EventReceived += Receive;
                return;
            }
            Tell(Features);
            foreach (int user in Users(part).ToArray())
                handler.Joined(user);
        }

        public static void Disable(int part)
        {
            parts[part] = null;
            if (On)
            {
                Tell(Features);
                return;
            }
            ManagerRegistry.NetworkingClient.EventReceived -= Receive;
            Leave();
            counts.Clear();
        }

        private static void Greet()
        {
            if (!InRoom)
                return;
            RaiseEventOptions options = friendsOnly ? new RaiseEventOptions { TargetActors = Friends.GetAllNetworkActorNumbers() } : new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            if (!friendsOnly || options.TargetActors.Length > 0)
                Raise(new[] { Version, Hello, Mine }, options);
        }

        private static void Tell(byte kind) => Send(users.Keys.ToArray(), new[] { Version, kind, Mine });

        private static void Leave()
        {
            Send(users.Keys.ToArray(), new byte[] { Version, Features, 0 });
            foreach (int user in users.Keys.ToArray())
                SetUser(user, 0);
        }

        private static void SetUser(int user, int has)
        {
            users.TryGetValue(user, out int had);
            if (has == 0)
                users.Remove(user);
            else
                users[user] = has;
            for (int part = 0; part < parts.Length; part++)
            {
                bool before = (had >> part & 1) != 0, after = (has >> part & 1) != 0;
                if (before == after || parts[part] == null)
                    continue;
                if (after)
                    parts[part].Joined(user);
                else
                    parts[part].Left(user);
            }
        }

        private static void Raise(byte[] packet, RaiseEventOptions options) =>
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, packet }, options, SendOptions.SendReliable);

        private static void Send(int[] targets, byte[] packet)
        {
            if (InRoom && targets.Length > 0)
                Raise(packet, new RaiseEventOptions { TargetActors = targets });
        }

        /// <summary>Sends to one player who has the same mod on, or to all of them when the target is 0. Kinds go from 10 up and say which mod it is for.</summary>
        public static void Send(int part, int target, byte kind, Action<BinaryWriter> write)
        {
            int[] targets = target == 0 ? Users(part).ToArray() : HasPart(target, part) ? new[] { target } : Array.Empty<int>();
            if (targets.Length == 0)
                return;
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter packet = new BinaryWriter(stream))
            {
                packet.Write(Version);
                packet.Write((byte)(FirstKind + part * 10 + kind));
                write(packet);
                Send(targets, stream.ToArray());
            }
        }

        public static void Update()
        {
            if (lastFrame == Time.frameCount)
                return;
            lastFrame = Time.frameCount;
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now != room)
            {
                room = now;
                users.Clear();
                counts.Clear();
                foreach (ISocialPart part in parts)
                    part?.NewRoom();
                Greet();
            }
            if (Time.unscaledTime < tidyAt || !InRoom)
                return;
            tidyAt = Time.unscaledTime + 1f;
            foreach (int user in users.Keys.ToArray())
                if (PhotonNetwork.CurrentRoom.GetPlayer(user) == null || !Allowed(user))
                    SetUser(user, 0);
        }

        private static bool Allowed(int actor) => !friendsOnly || Friends.IsPlayerFriend(PhotonNetwork.CurrentRoom.GetPlayer(actor));

        private static void Receive(EventData data)
        {
            if (data.Code != Friends.FriendByte || !InRoom || room != PhotonNetwork.CurrentRoom.Name || !(data.CustomData is object[] args) || args.Length < 2 || !(args[0] is string command) || command != Command || !(args[1] is byte[] packet))
                return;
            int sender = data.Sender;
            if (packet.Length < 3 || packet.Length > LargestPacket || packet[0] != Version || sender == Me || PhotonNetwork.CurrentRoom.GetPlayer(sender) == null || !Allowed(sender))
                return;

            (float since, int count) = counts.TryGetValue(sender, out (float, int) before) ? before : (Time.unscaledTime, 0);
            if (Time.unscaledTime > since + 1f)
                (since, count) = (Time.unscaledTime, 0);
            counts[sender] = (since, count + 1);
            if (count > MostPackets)
                return;

            try
            {
                if (packet[1] == Hello || packet[1] == Features)
                {
                    // Answered first, so they know you before anything else of yours arrives
                    if (packet[1] == Hello)
                        Send(new[] { sender }, new[] { Version, Features, Mine });
                    else if (!users.ContainsKey(sender) && packet[2] != 0)
                        Send(new[] { sender }, new[] { Version, Features, Mine });
                    SetUser(sender, packet[2] & 7);
                    return;
                }
                int part = (packet[1] - FirstKind) / 10;
                if (packet[1] < FirstKind || part >= parts.Length || parts[part] == null || !HasPart(sender, part))
                    return;
                using (MemoryStream stream = new MemoryStream(packet, 2, packet.Length - 2, false))
                using (BinaryReader reader = new BinaryReader(stream))
                    parts[part].Receive(sender, (byte)(packet[1] % 10), reader);
            }
            catch (Exception e)
            {
                if (Logs.ShouldLogRepeated("social-packet", out int times))
                    Logs.LogError($"Bad social packet (x{times}): {e.Message}");
            }
        }
    }
}
