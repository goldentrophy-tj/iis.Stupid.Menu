/*
 * ii's Stupid Menu  Modules/Classes/Scenery/SceneryNet.cs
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
using UnityEngine;

namespace iiMenu.Modules.Classes.Scenery
{
    /// <summary>Your pulse and your map markers, for the people you chose. Nobody ever answers a packet, so nobody can use this to find out who has the menu.</summary>
    public static class SceneryNet
    {
        private const string Command = "scenery";
        private const byte Version = 1, Pulse = 1, Mark = 2, Unmark = 3;
        private const int MostPackets = 6, MostPeers = 64;
        private const float Tick = 2f, Forget = 30f, Again = 10f, Farthest = 5000f;

        public sealed class Peer
        {
            public int pulse;
            public float pulseAt, countAt, markAt;
            public int packets;
            public bool marked;
            public Vector3 mark;
        }

        public static readonly Dictionary<int, Peer> Peers = new Dictionary<int, Peer>();
        private static readonly Dictionary<int, float> told = new Dictionary<int, float>();
        private static readonly List<int> show = new List<int>(), hide = new List<int>();
        private static string room = "";
        private static float tickAt;
        private static int sent;
        private static bool marked;
        private static Vector3 mark;
        private static readonly HashSet<int> markTold = new HashSet<int>();

        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;

        public static void Update()
        {
            int pulse = HeartRate.Shared;
            if (pulse == 0 && told.Count == 0 && Peers.Count == 0 && !marked || Time.unscaledTime < tickAt)
                return;
            tickAt = Time.unscaledTime + Tick;
            Enter();
            if (!InRoom)
                return;
            TellPulse(pulse);
            if (marked)
                TellMark();
            hide.Clear();
            foreach (int actor in Peers.Keys)
                if (PhotonNetwork.CurrentRoom.GetPlayer(actor) == null)
                    hide.Add(actor);
            foreach (int actor in hide)
                Peers.Remove(actor);
        }

        private static void Enter()
        {
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now == room)
                return;
            room = now;
            told.Clear();
            Peers.Clear();
            marked = false;
            markTold.Clear();
        }

        // Sent again once in a while, so it also reaches who joins later. Who may not see it anymore gets a zero.
        private static void TellPulse(int pulse)
        {
            bool changed = Mathf.Abs(pulse - sent) >= 1;
            sent = pulse;
            show.Clear();
            hide.Clear();
            foreach (Player player in PhotonNetwork.PlayerListOthers)
            {
                bool allowed = pulse > 0 && (HeartRate.share == 2 || HeartRate.share == 1 && Friends.IsPlayerFriend(player));
                bool knows = told.TryGetValue(player.ActorNumber, out float at);
                if (allowed && (!knows || changed || Time.unscaledTime > at + Again))
                {
                    told[player.ActorNumber] = Time.unscaledTime;
                    show.Add(player.ActorNumber);
                }
                else if (!allowed && knows)
                {
                    told.Remove(player.ActorNumber);
                    hide.Add(player.ActorNumber);
                }
            }
            if (show.Count > 0)
                Raise(new[] { Version, Pulse, (byte)Mathf.Clamp(pulse, 1, 255) }, show.ToArray(), false);
            if (hide.Count > 0)
                Raise(new byte[] { Version, Pulse, 0 }, hide.ToArray(), true);
            if (pulse == 0)
                told.Clear();
        }

        private static void Raise(byte[] packet, int[] actors, bool certain)
        {
            if (actors.Length > 0)
                PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, packet }, new RaiseEventOptions { TargetActors = actors }, certain ? SendOptions.SendReliable : SendOptions.SendUnreliable);
        }

        /// <summary>Puts your marker on the maps of your friends, or takes it away with null.</summary>
        public static void SendMark(Vector3? spot)
        {
            if (!InRoom || spot == null && !marked)
                return;
            Enter();
            marked = spot != null;
            if (marked)
                mark = spot.Value;
            else
            {
                hide.Clear();
                hide.AddRange(markTold);
                Raise(WriteMark(null), hide.ToArray(), true);
            }
            markTold.Clear();
        }

        // Also reaches friends who join later
        private static void TellMark()
        {
            show.Clear();
            foreach (int actor in Friends.GetAllNetworkActorNumbers())
                if (markTold.Add(actor))
                    show.Add(actor);
            Raise(WriteMark(mark), show.ToArray(), true);
        }

        internal static byte[] WriteMark(Vector3? spot)
        {
            if (spot == null)
                return new[] { Version, Unmark, (byte)0 };
            byte[] packet = new byte[14];
            (packet[0], packet[1]) = (Version, Mark);
            for (int i = 0; i < 3; i++)
                BitConverter.GetBytes(spot.Value[i]).CopyTo(packet, 2 + i * 4);
            return packet;
        }

        internal static bool ReadMark(byte[] packet, out Vector3 spot)
        {
            spot = default;
            if (packet.Length != 14)
                return false;
            for (int i = 0; i < 3; i++)
            {
                float value = BitConverter.ToSingle(packet, 2 + i * 4);
                if (!(Mathf.Abs(value) < Farthest))
                    return false;
                spot[i] = value;
            }
            return true;
        }

        public static int PulseOf(VRRig rig)
        {
            if (rig == null || rig.Creator == null || Peers.Count == 0 || !Peers.TryGetValue(rig.Creator.ActorNumber, out Peer peer) || Time.unscaledTime > peer.pulseAt + Forget)
                return 0;
            return peer.pulse;
        }

        public static void Receive(EventData data)
        {
            if (data.Code != Friends.FriendByte || !InRoom || !(data.CustomData is object[] args) || args.Length < 2 || !(args[0] is string command) || command != Command || !(args[1] is byte[] packet))
                return;
            Player sender = PhotonNetwork.CurrentRoom.GetPlayer(data.Sender);
            if (packet.Length < 3 || packet.Length > 14 || packet[0] != Version || sender == null || sender.IsLocal)
                return;
            Enter();
            if (!Peers.TryGetValue(data.Sender, out Peer peer))
            {
                if (Peers.Count >= MostPeers)
                    return;
                Peers[data.Sender] = peer = new Peer();
            }
            float now = Time.unscaledTime;
            if (now > peer.countAt + 1f)
                (peer.countAt, peer.packets) = (now, 0);
            if (++peer.packets > MostPackets)
                return;
            switch (packet[1])
            {
                case Pulse:
                    peer.pulse = packet[2] >= 30 && packet[2] <= 240 ? packet[2] : 0;
                    peer.pulseAt = now;
                    return;
                case Mark:
                    if (!Friends.IsPlayerFriend(sender) || !ReadMark(packet, out Vector3 spot))
                        return;
                    (peer.marked, peer.mark, peer.markAt) = (true, spot, now);
                    return;
                case Unmark:
                    peer.marked = false;
                    return;
            }
        }
    }
}
