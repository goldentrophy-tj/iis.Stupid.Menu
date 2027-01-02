/*
 * ii's Stupid Menu  Modules/Classes/Training/TrickNet.cs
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
using iiMenu.Libraries.Networking;
using Photon.Pun;
using Photon.Realtime;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Training
{
    /// <summary>Tells the others in the room what rank your combo has. Only people with Trick Score on see it, and nobody answers.</summary>
    public static class TrickNet
    {
        private const string Command = "training";
        private const byte Version = 1, Combo = 1, None = 255;
        private const int Length = 6, MostPackets = 6;
        private const float Gap = 0.5f, Repeat = 4f, Forget = 10f;

        private sealed class Peer
        {
            public byte rank = None;
            public int score, packets;
            public float heardAt, countAt = -9f;
            public string text;
        }

        private static readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>();
        private static byte sentRank = None;
        private static int sentScore;
        private static float sentAt;
        private static string room = "";

        public static bool FriendsOnly;

        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;

        public static void Enable() => ManagerRegistry.NetworkingClient.EventReceived += Receive;

        public static void Disable()
        {
            ManagerRegistry.NetworkingClient.EventReceived -= Receive;
            if (sentRank != None && InRoom)
                Send(None, 0);
            sentRank = None;
            peers.Clear();
        }

        /// <summary>Also says it again now and then, so people who join late see it.</summary>
        public static void Tell(int rank, int score)
        {
            byte want = rank < 0 ? None : (byte)rank;
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now != room)
            {
                room = now;
                peers.Clear();
                sentRank = None;
            }
            if (now == "" || want == None && sentRank == None || Time.unscaledTime < sentAt + Gap || want == sentRank && (want == None || score == sentScore) && Time.unscaledTime < sentAt + Repeat)
                return;
            Send(want, score);
        }

        private static void Send(byte rank, int score)
        {
            sentRank = rank;
            sentScore = score;
            sentAt = Time.unscaledTime;
            RaiseEventOptions options = FriendsOnly ? new RaiseEventOptions { TargetActors = Friends.GetAllNetworkActorNumbers() } : new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            if (!FriendsOnly || options.TargetActors.Length > 0)
                PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, Pack(rank, score) }, options, rank == None ? SendOptions.SendReliable : SendOptions.SendUnreliable);
        }

        public static byte[] Pack(byte rank, int score) => new[] { Version, Combo, rank, (byte)score, (byte)(score >> 8), (byte)(score >> 16) };

        public static bool Read(byte[] packet, out byte rank, out int score)
        {
            rank = None;
            score = 0;
            if (packet == null || packet.Length != Length || packet[0] != Version || packet[1] != Combo)
                return false;
            rank = packet[2];
            score = packet[3] | packet[4] << 8 | packet[5] << 16;
            return rank == None || rank < TrickRules.Ranks.Length && score <= TrickRules.MostScore && TrickRules.RankOf(score) == rank;
        }

        private static void Receive(EventData data)
        {
            if (data.Code != Friends.FriendByte || !InRoom || !(data.CustomData is object[] args) || args.Length != 2 || !(args[0] is string command) || command != Command || !(args[1] is byte[] packet))
                return;
            Player sender = PhotonNetwork.CurrentRoom.GetPlayer(data.Sender);
            if (sender == null || sender.IsLocal || FriendsOnly && !Friends.IsPlayerFriend(sender))
                return;
            if (!peers.TryGetValue(data.Sender, out Peer peer))
                peers[data.Sender] = peer = new Peer();
            float now = Time.unscaledTime;
            if (now > peer.countAt + 1f)
                (peer.countAt, peer.packets) = (now, 0);
            if (++peer.packets > MostPackets || !Read(packet, out byte rank, out int score))
                return;
            (peer.rank, peer.score, peer.heardAt) = (rank, score, now);
            peer.text = rank == None ? null : $"{TrickRules.Ranks[rank]}  {score}";
        }

        /// <summary>What to show over someone's head, or null.</summary>
        public static string TextOf(VRRig rig) => Of(rig)?.text;
        public static Color ColorOf(VRRig rig) => Of(rig) is Peer peer ? TrickScore.Colors[peer.rank] : Color.white;

        private static Peer Of(VRRig rig) =>
            rig.Creator != null && peers.TryGetValue(rig.Creator.ActorNumber, out Peer peer) && peer.rank != None && Time.unscaledTime < peer.heardAt + Forget ? peer : null;
    }
}
