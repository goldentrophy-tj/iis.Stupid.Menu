/*
 * ii's Stupid Menu  Modules/Classes/Cars/CarNet.cs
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

using iiMenu.Modules.Classes.Trials;
using iiMenu.Modules.Classes.Toys;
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

namespace iiMenu.Modules.Classes.Cars
{
    [Flags]
    public enum CarGame : byte { Soccer = 1, Races = 2, Toys = 4 }

    /// <summary>Connects Car Soccer, Car Races and Remote Control Toys with the others in the room who have the same one on. Nobody else gets more than one hello.</summary>
    public static class CarNet
    {
        private const string Command = "cars";
        private const byte Version = 1, Hello = 1, HelloBack = 2, Bye = 3;
        /// <summary>Kinds of packets start here: soccer, races, toys.</summary>
        public const byte Soccer = 10, Races = 30, Toys = 50;
        private const int LargestPacket = 1600, MostPackets = 45;

        private sealed class Peer
        {
            public CarGame games;
            public float greetedAt = -100f, since;
            public int count;
            public bool met;
        }

        private static readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>();
        private static readonly List<int> gone = new List<int>();
        private static CarGame games;
        private static string room;
        private static float tidyAt;
        private static int frame;
        private static bool friendsOnly;

        public static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;
        public static int Me => InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 1;
        /// <summary>Milliseconds that are the same for everybody in the room.</summary>
        public static int Now => InRoom ? PhotonNetwork.ServerTimestamp : (int)(Time.unscaledTimeAsDouble * 1000.0);

        public static bool FriendsOnly
        {
            set
            {
                if (friendsOnly == value)
                    return;
                Leave();
                friendsOnly = value;
                Greet(Hello);
            }
        }

        public static void Set(CarGame game, bool on)
        {
            CarGame before = games;
            games = on ? games | game : games & ~game;
            if (before == games)
                return;
            if (before == 0)
            {
                room = null;
                ManagerRegistry.NetworkingClient.EventReceived += Receive;
            }
            else if (games == 0)
            {
                ManagerRegistry.NetworkingClient.EventReceived -= Receive;
                Leave();
                peers.Clear();
            }
            else if (InRoom && Everyone() is int[] all && all.Length > 0)
                Raise(new[] { Version, Hello, (byte)games }, new RaiseEventOptions { TargetActors = all }, true);
        }

        private static int[] Everyone() => peers.Where(pair => pair.Value.met).Select(pair => pair.Key).ToArray();

        public static string NameOf(int actor)
        {
            if (!InRoom)
                return "You";
            Player player = PhotonNetwork.CurrentRoom.GetPlayer(actor);
            return player == null ? "Someone" : Trial.Clean(Players.CleanPlayerName(player.NickName ?? ""), 20);
        }

        public static bool Here(int actor) => actor == Me || InRoom && PhotonNetwork.CurrentRoom.GetPlayer(actor) != null;

        /// <summary>True for you and for everyone who has this game on.</summary>
        public static bool Has(int actor, CarGame game) => actor == Me ? (games & game) != 0 : peers.TryGetValue(actor, out Peer peer) && peer.met && (peer.games & game) != 0;

        /// <summary>True when somebody else has this game on.</summary>
        public static bool Any(CarGame game)
        {
            foreach (Peer peer in peers.Values)
                if (peer.met && (peer.games & game) != 0)
                    return true;
            return false;
        }

        private static void Greet(byte kind)
        {
            if (!InRoom || games == 0)
                return;
            RaiseEventOptions options = friendsOnly ? new RaiseEventOptions { TargetActors = Friends.GetAllNetworkActorNumbers() } : new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            if (!friendsOnly || options.TargetActors.Length > 0)
                Raise(new[] { Version, kind, (byte)games }, options, true);
        }

        private static void Leave()
        {
            int[] all = Everyone();
            if (InRoom && all.Length > 0)
                Raise(new[] { Version, Bye }, new RaiseEventOptions { TargetActors = all }, true);
            foreach (int actor in all)
                Forget(actor);
        }

        private static void Forget(int actor)
        {
            if (peers.TryGetValue(actor, out Peer peer))
                peer.met = false;
            CarSoccer.Left(actor);
            CarRaces.Left(actor);
            RcToys.Left(actor);
        }

        private static void Raise(byte[] packet, RaiseEventOptions options, bool certain) =>
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, packet }, options, certain ? SendOptions.SendReliable : SendOptions.SendUnreliable);

        private static CarGame GameOf(byte kind) => kind < Races ? CarGame.Soccer : kind < Toys ? CarGame.Races : CarGame.Toys;

        /// <summary>To everyone who has the game of this kind of packet on, or to one of them.</summary>
        public static void Send(byte kind, Action<BinaryWriter> write, bool certain, int to = 0)
        {
            if (!InRoom)
                return;
            CarGame game = GameOf(kind);
            int count = 0;
            foreach (KeyValuePair<int, Peer> pair in peers)
                if (pair.Value.met && (pair.Value.games & game) != 0 && (to == 0 || to == pair.Key))
                    count++;
            if (count == 0)
                return;
            int[] targets = new int[count];
            foreach (KeyValuePair<int, Peer> pair in peers)
                if (pair.Value.met && (pair.Value.games & game) != 0 && (to == 0 || to == pair.Key))
                    targets[--count] = pair.Key;
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(Version);
                writer.Write(kind);
                write(writer);
                Raise(stream.ToArray(), new RaiseEventOptions { TargetActors = targets }, certain);
            }
        }

        /// <summary>Every game calls this from its method. It runs once a frame no matter how many do.</summary>
        public static void Update()
        {
            if (frame == Time.frameCount)
                return;
            frame = Time.frameCount;
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now != room)
            {
                room = now;
                foreach (int actor in peers.Keys.ToArray())
                    Forget(actor);
                peers.Clear();
                CarSoccer.NewRoom();
                CarRaces.NewRoom();
                Greet(Hello);
            }
            if (!InRoom || Time.unscaledTime < tidyAt)
                return;
            tidyAt = Time.unscaledTime + 1f;
            gone.Clear();
            foreach (int actor in peers.Keys)
                if (PhotonNetwork.CurrentRoom.GetPlayer(actor) == null || !Allowed(actor))
                    gone.Add(actor);
            foreach (int actor in gone)
            {
                Forget(actor);
                peers.Remove(actor);
            }
        }

        private static bool Allowed(int actor) => !friendsOnly || Friends.IsPlayerFriend(PhotonNetwork.CurrentRoom.GetPlayer(actor));

        private static void Receive(EventData data)
        {
            if (data.Code != Friends.FriendByte || !InRoom || room != PhotonNetwork.CurrentRoom.Name || !(data.CustomData is object[] args) || args.Length != 2 || !(args[0] is string command) || command != Command || !(args[1] is byte[] packet))
                return;
            int sender = data.Sender;
            if (packet.Length < 2 || packet.Length > LargestPacket || packet[0] != Version || sender == Me || PhotonNetwork.CurrentRoom.GetPlayer(sender) == null || !Allowed(sender))
                return;

            if (!peers.TryGetValue(sender, out Peer peer))
                peers[sender] = peer = new Peer();
            if (Time.unscaledTime > peer.since + 1f)
            {
                peer.since = Time.unscaledTime;
                peer.count = 0;
            }
            if (++peer.count > MostPackets)
                return;

            byte kind = packet[1];
            if (kind == Bye)
            {
                if (peer.met)
                    Forget(sender);
                return;
            }
            if (kind == Hello || kind == HelloBack)
            {
                if (packet.Length < 3)
                    return;
                CarGame before = peer.met ? peer.games : 0;
                peer.games = (CarGame)packet[2];
                peer.met = true;
                if (kind == Hello && Time.unscaledTime > peer.greetedAt + 0.5f)
                {
                    peer.greetedAt = Time.unscaledTime;
                    Raise(new[] { Version, HelloBack, (byte)games }, new RaiseEventOptions { TargetActors = new[] { sender } }, true);
                }
                CarGame lost = before & ~peer.games, got = peer.games & ~before & games;
                if ((lost & CarGame.Soccer) != 0)
                    CarSoccer.Left(sender);
                if ((lost & CarGame.Races) != 0)
                    CarRaces.Left(sender);
                if ((lost & CarGame.Toys) != 0)
                    RcToys.Left(sender);
                if ((got & CarGame.Soccer) != 0)
                    CarSoccer.Met(sender);
                if ((got & CarGame.Races) != 0)
                    CarRaces.Met(sender);
                return;
            }
            CarGame game = GameOf(kind);
            if (!peer.met || kind < Soccer || (games & game) == 0 || (peer.games & game) == 0 || !ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            try
            {
                using (MemoryStream stream = new MemoryStream(packet, 2, packet.Length - 2, false))
                using (BinaryReader reader = new BinaryReader(stream))
                    if (game == CarGame.Soccer)
                        CarSoccer.Read(sender, kind, reader);
                    else if (game == CarGame.Races)
                        CarRaces.Read(sender, kind, reader);
                    else
                        RcToys.Read(sender, kind, reader);
            }
            catch (Exception e)
            {
                if (Logs.ShouldLogRepeated("car-packet", out int times))
                    Logs.LogError($"Bad car packet (x{times}): {e.Message}");
            }
        }

        #region Numbers
        public static void Write(BinaryWriter writer, Vector3 value)
        {
            writer.Write(value.x);
            writer.Write(value.y);
            writer.Write(value.z);
        }

        public static Vector3 ReadPoint(BinaryReader reader)
        {
            Vector3 value = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            if (!float.IsFinite(value.x) || !float.IsFinite(value.y) || !float.IsFinite(value.z) || value.sqrMagnitude > 4e8f)
                throw new System.IO.InvalidDataException("a broken position");
            return value;
        }

        /// <summary>In six bytes, up to most in every direction.</summary>
        public static void Small(BinaryWriter writer, Vector3 value, float most)
        {
            for (int i = 0; i < 3; i++)
                writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(value[i] / most, -1f, 1f) * short.MaxValue));
        }

        public static Vector3 ReadSmall(BinaryReader reader, float most) =>
            new Vector3(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16()) * (most / short.MaxValue);

        public static void Write(BinaryWriter writer, Quaternion turn)
        {
            for (int i = 0; i < 4; i++)
                writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(turn[i], -1f, 1f) * short.MaxValue));
        }

        public static Quaternion ReadTurn(BinaryReader reader)
        {
            Quaternion turn = new Quaternion(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16());
            return Quaternion.Dot(turn, turn) < 1f ? Quaternion.identity : turn.normalized;
        }
        #endregion
    }
}
