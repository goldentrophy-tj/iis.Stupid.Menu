/*
 * ii's Stupid Menu  Modules/Classes/Movement/MoveNet.cs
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
using iiMenu.Extensions;
using iiMenu.Libraries.Networking;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Movement
{
    /// <summary>
    /// Shows wingsuits, ground pounds and headpats to everyone in the room who has one of these mods or Network Headpats And Wingsuits on.
    /// Nobody ever answers a packet, so nobody can use this to find out who has the menu.
    /// </summary>
    public static class MoveNet
    {
        private const string Command = "moves", User = "MoveNet";
        private const byte Version = 1;
        private const byte Look = 1, Pound = 2, Pat = 3;
        private const byte HasSuit = 1, NoPatting = 2;
        private const int MostPackets = 12;
        private const float Tick = 0.5f, PoundGap = 0.5f, PatGap = 0.3f, NearEnough = 1.2f, SeenFrom = 40f, Linger = 5f, NewVisit = 8f;

        private sealed class Peer
        {
            public byte look;
            public WingCloth cloth;
            public int packets;
            public float countAt, poundAt, patAt, feltAt = -99f;
        }

        public static bool Suit, Pounds, Pats, FriendsOnly, NoPats, Watching;

        private static bool Seeing => Watching || Suit || Pounds || Pats;

        private static readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>();
        private static readonly Dictionary<int, byte> told = new Dictionary<int, byte>();
        private static readonly List<int> show = new List<int>(), hide = new List<int>(), left = new List<int>();
        private static string room = "";
        private static float tickAt, patAt, poundAt, effectsUntil;
        private static bool worldUsed;

        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;
        private static bool Allowed(Player player) => player != null && (!FriendsOnly || Friends.IsPlayerFriend(player));

        #region Sending

        public static void Update()
        {
            byte look = !Suit && !Pounds && !Pats ? (byte)0 : (byte)((Suit ? HasSuit : 0) | (NoPats ? NoPatting : 0));
            if (look == 0 && told.Count == 0 && peers.Count == 0 && !worldUsed || Time.unscaledTime < tickAt)
                return;
            tickAt = Time.unscaledTime + Tick;

            Enter();
            if (InRoom)
            {
                Tell(look);
                Watch();
            }
            if (!worldUsed || Time.time < effectsUntil)
                return;
            foreach (Peer peer in peers.Values)
                if (peer.cloth != null)
                    return;
            worldUsed = false;
            ToyWorld.Drop(User);
        }

        private static void Enter()
        {
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now == room)
                return;
            room = now;
            told.Clear();
            foreach (Peer peer in peers.Values)
                peer.cloth?.Remove();
            peers.Clear();
        }

        // Also reaches everyone who joins later, and takes it back from people who are not allowed to see it anymore
        private static void Tell(byte look)
        {
            show.Clear();
            hide.Clear();
            foreach (Player player in PhotonNetwork.PlayerListOthers)
            {
                byte want = Allowed(player) ? look : (byte)0;
                if ((told.TryGetValue(player.ActorNumber, out byte had) ? had : 0) == want)
                    continue;
                told[player.ActorNumber] = want;
                (want == 0 ? hide : show).Add(player.ActorNumber);
            }
            if (show.Count > 0)
                Raise(new[] { Version, Look, look }, new RaiseEventOptions { TargetActors = show.ToArray() }, true);
            if (hide.Count > 0)
                Raise(new[] { Version, Look, (byte)0 }, new RaiseEventOptions { TargetActors = hide.ToArray() }, true);
            if (look == 0)
                told.Clear();
        }

        private static void Raise(byte[] packet, RaiseEventOptions options, bool certain) =>
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, packet }, options, certain ? SendOptions.SendReliable : SendOptions.SendUnreliable);

        private static void Share(byte[] packet)
        {
            RaiseEventOptions options = FriendsOnly ? new RaiseEventOptions { TargetActors = Friends.GetAllNetworkActorNumbers() } : new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            if (!FriendsOnly || options.TargetActors.Length > 0)
                Raise(packet, options, false);
        }

        public static void SendPound(float power)
        {
            if (!InRoom || Time.unscaledTime < poundAt)
                return;
            poundAt = Time.unscaledTime + PoundGap * 1.1f;
            Share(new[] { Version, Pound, (byte)Mathf.RoundToInt(Mathf.Clamp01(power) * 255f) });
        }

        public static void SendPat(VRRig rig)
        {
            int actor = InRoom && rig.Creator != null ? rig.Creator.ActorNumber : 0;
            if (actor <= 0 || Time.unscaledTime < patAt)
                return;
            patAt = Time.unscaledTime + PatGap * 1.1f;
            byte[] packet = { Version, Pat, 0, 0, 0, 0 };
            BitConverter.GetBytes(actor).CopyTo(packet, 2);
            Share(packet);
        }

        /// <summary>Only known while they have one of these mods on. Without one, their menu ignores the pat.</summary>
        public static bool RefusesPats(VRRig rig) => rig.Creator != null && peers.TryGetValue(rig.Creator.ActorNumber, out Peer peer) && (peer.look & NoPatting) != 0;

        #endregion

        #region Receiving

        private static void World(float seconds)
        {
            effectsUntil = Mathf.Max(effectsUntil, Time.time + seconds);
            if (worldUsed)
                return;
            worldUsed = true;
            ToyWorld.Use(User);
        }

        private static void Watch()
        {
            left.Clear();
            foreach (KeyValuePair<int, Peer> pair in peers)
            {
                Player player = PhotonNetwork.CurrentRoom.GetPlayer(pair.Key);
                Peer peer = pair.Value;
                VRRig rig = Seeing && Allowed(player) && (peer.look & HasSuit) != 0 && ToyPlayer.Ready ? Players.GetVRRigFromPlayer(player) : null;
                if (peer.cloth != null && peer.cloth.rig != rig)
                {
                    peer.cloth.Remove();
                    peer.cloth = null;
                }
                if (peer.cloth == null && rig != null)
                {
                    World(Linger);
                    peer.cloth = new WingCloth(rig);
                }
                if (player == null)
                    left.Add(pair.Key);
            }
            foreach (int actor in left)
            {
                peers.Remove(actor);
                told.Remove(actor);
            }
        }

        public static void Receive(EventData data)
        {
            if (data.Code != Friends.FriendByte || !InRoom || !(data.CustomData is object[] args) || args.Length < 2 || !(args[0] is string command) || command != Command || !(args[1] is byte[] packet))
                return;
            Player sender = PhotonNetwork.CurrentRoom.GetPlayer(data.Sender);
            if (packet.Length < 3 || packet.Length > 6 || packet[0] != Version || sender == null || sender.IsLocal)
                return;

            Enter();
            if (!peers.TryGetValue(data.Sender, out Peer peer))
                peers[data.Sender] = peer = new Peer();
            // Only told once, so it is kept for when you want to see it
            if (packet[1] == Look)
            {
                peer.look = packet[2];
                return;
            }
            if (!Seeing || !Allowed(sender) || !ToyPlayer.Ready)
                return;
            float now = Time.unscaledTime;
            if (now > peer.countAt + 1f)
                (peer.countAt, peer.packets) = (now, 0);
            if (++peer.packets > MostPackets)
                return;

            switch (packet[1])
            {
                case Pound:
                    if (now < peer.poundAt)
                        return;
                    peer.poundAt = now + PoundGap;
                    ShowPound(Players.GetVRRigFromPlayer(sender), packet[2] / 255f);
                    return;
                case Pat:
                    if (now < peer.patAt || packet.Length != 6)
                        return;
                    peer.patAt = now + PatGap;
                    ShowPat(peer, sender, BitConverter.ToInt32(packet, 2));
                    return;
            }
        }

        private static bool Close(VRRig rig) => rig != null && rig.headMesh != null && (rig.headMesh.transform.position - ToyPlayer.Head).sqrMagnitude < SeenFrom * SeenFrom;

        private static void ShowPound(VRRig rig, float power)
        {
            float scale = rig == null ? 0f : Mathf.Clamp(rig.scaleFactor, 0.05f, 5f);
            if (!Close(rig) || !Physics.Raycast(rig.transform.position, Vector3.down, out RaycastHit ground, 4f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                return;
            World(Linger);
            GroundPound.Impact(ground.point, ground.normal, power, scale, true);
        }

        private static void ShowPat(Peer peer, Player sender, int actor)
        {
            bool mine = actor == PhotonNetwork.LocalPlayer.ActorNumber;
            Player target = mine ? PhotonNetwork.LocalPlayer : PhotonNetwork.CurrentRoom.GetPlayer(actor);
            VRRig from = Players.GetVRRigFromPlayer(sender), rig = mine ? References.LocalRig : target == null ? null : Players.GetVRRigFromPlayer(target);
            if (from == null || from == rig || !Close(rig) || mine && NoPats)
                return;
            // The hand has to be there, as far as everybody can see
            Vector3 top = Headpats.Top(rig);
            float reach = NearEnough * Mathf.Clamp(Mathf.Max(from.scaleFactor, rig.scaleFactor), 0.05f, 5f);
            if ((from.leftHandTransform.position - top).sqrMagnitude > reach * reach && (from.rightHandTransform.position - top).sqrMagnitude > reach * reach)
                return;
            World(Linger);
            if (!mine)
            {
                Headpats.Show(rig, true);
                return;
            }
            bool announce = Time.unscaledTime > peer.feltAt + NewVisit;
            peer.feltAt = Time.unscaledTime;
            Headpats.Felt(Players.CleanPlayerName(sender.NickName), announce);
        }

        #endregion
    }
}
