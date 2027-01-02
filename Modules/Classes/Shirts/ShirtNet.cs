/*
 * ii's Stupid Menu  Modules/Classes/Shirts/ShirtNet.cs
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
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Shirts
{
    /// <summary>
    /// Shows your shirts to people with this menu, and to people with the GorillaShirts mod in the way that mod does it.
    /// It never puts a mod name on your player, and only sends the GorillaShirts message to people who have that mod.
    /// </summary>
    public static class ShirtNet
    {
        private const string Command = "shirts", ModProperty = "GorillaShirtsFeb26";
        private const byte ModEvent = 176;
        private const float SendEvery = 1f, DressEvery = 0.5f;

        private sealed class Peer
        {
            public int actor, packets;
            public bool menu;
            public ShirtOutfit outfit;
            public bool dirty;
            public float countAt, dressAt;
            public VRRig rig;
            public ShirtWearer wearer;
        }

        private static readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>();
        private static readonly HashSet<int> told = new HashSet<int>();
        private static readonly List<int> leaving = new List<int>();
        private static int modId;
        private static string room = "";
        private static float sendAt, tickAt;
        private static bool on, off, friendsOnly, noMod, hideOthers, changed;

        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;

        public static bool Off
        {
            set => Change(() => off = value);
        }

        public static bool FriendsOnly
        {
            set => Change(() => friendsOnly = value);
        }

        public static bool NoMod
        {
            set => Change(() => noMod = value);
        }

        public static bool HideOthers
        {
            set
            {
                hideOthers = value;
                Refresh();
            }
        }

        private static void Change(Action change)
        {
            if (on)
                Leave();
            change();
            room = "";
        }

        public static void Enable()
        {
            on = true;
            room = "";
            modId = StaticHash.Compute("GorillaShirts".GetStaticHash());
            ManagerRegistry.NetworkingClient.EventReceived += Receive;
        }

        public static void Disable()
        {
            on = false;
            ManagerRegistry.NetworkingClient.EventReceived -= Receive;
            Leave();
        }

        /// <summary>Your own shirts are different now.</summary>
        public static void Changed() => changed = true;

        /// <summary>The list of shirts you have is different now.</summary>
        public static void Refresh()
        {
            foreach (Peer peer in peers.Values)
                peer.dirty = true;
        }

        private static void Leave()
        {
            if (InRoom && room == PhotonNetwork.CurrentRoom.Name && !off)
            {
                int[] menu = peers.Values.Where(peer => peer.menu).Select(peer => peer.actor).ToArray();
                if (menu.Length > 0)
                    Raise(menu, ShirtPackets.Kind.Bye, null);
                if (told.Count > 0)
                    RaiseMod(told.ToArray(), new ShirtOutfit());
            }
            Forget();
        }

        private static void Forget()
        {
            foreach (Peer peer in peers.Values)
                peer.wearer?.Remove();
            peers.Clear();
            told.Clear();
        }

        public static void Update()
        {
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            float time = Time.unscaledTime;
            if (now != room)
            {
                room = now;
                Forget();
                // The rigs of a new room need a moment
                sendAt = tickAt = time + 2f;
                greeting = true;
            }
            foreach (Peer peer in peers.Values)
                Show(peer, time);
            if (now.Length == 0 || off)
                return;

            if (time > tickAt)
            {
                tickAt = time + 1f;
                Meet();
            }
            if (time < sendAt || !changed && !greeting)
                return;

            sendAt = time + SendEvery;
            ShirtOutfit outfit = CustomShirts.Outfit;
            if (greeting)
                Raise(friendsOnly ? Friends.GetAllNetworkActorNumbers() : null, ShirtPackets.Kind.Hello, outfit);
            else
            {
                int[] menu = peers.Values.Where(peer => peer.menu).Select(peer => peer.actor).ToArray();
                if (menu.Length > 0)
                    Raise(menu, ShirtPackets.Kind.State, outfit);
                if (told.Count > 0)
                    RaiseMod(told.ToArray(), outfit);
            }
            greeting = changed = false;
        }

        private static bool greeting;

        private static void Meet()
        {
            leaving.Clear();
            foreach (int actor in peers.Keys)
                if (PhotonNetwork.CurrentRoom.GetPlayer(actor) == null)
                    leaving.Add(actor);
            foreach (int actor in leaving)
            {
                peers[actor].wearer?.Remove();
                peers.Remove(actor);
                told.Remove(actor);
            }

            if (noMod)
                return;
            List<int> fresh = null;
            foreach (Player player in PhotonNetwork.PlayerListOthers)
                if (!told.Contains(player.ActorNumber) && player.CustomProperties.ContainsKey(ModProperty) && Allowed(player))
                    (fresh ??= new List<int>()).Add(player.ActorNumber);
            if (fresh == null)
                return;
            told.UnionWith(fresh);
            if (CustomShirts.Outfit.shirts.Count > 0)
                RaiseMod(fresh.ToArray(), CustomShirts.Outfit);
        }

        private static bool Allowed(Player player) => player != null && !player.IsLocal && (!friendsOnly || Friends.IsPlayerFriend(player));

        private static void Show(Peer peer, float time)
        {
            if (peer.outfit == null)
                return;
            Player player = PhotonNetwork.CurrentRoom?.GetPlayer(peer.actor);
            VRRig rig = player == null ? null : Players.GetVRRigFromPlayer(player);
            if (rig != peer.rig)
            {
                peer.wearer?.Remove();
                peer.wearer = null;
                peer.rig = rig;
                peer.dirty = true;
            }
            if (rig == null)
                return;

            if (peer.dirty && time > peer.dressAt)
            {
                peer.dirty = false;
                peer.dressAt = time + DressEvery;
                peer.wearer ??= ShirtWearer.On(rig);
                peer.wearer?.Wear(hideOthers ? Enumerable.Empty<ShirtPick>() : peer.outfit.shirts.Select(shirt => new ShirtPick { shirt = CustomShirts.Find(shirt.id, shirt.fallback), color = shirt.color }));
                peer.wearer?.SetTagOffset(peer.outfit.tagOffset);
            }
            peer.wearer?.Tick();
        }

        private static void Raise(int[] targets, ShirtPackets.Kind kind, ShirtOutfit outfit)
        {
            if (targets != null && targets.Length == 0)
                return;
            RaiseEventOptions options = targets == null ? new RaiseEventOptions { Receivers = ReceiverGroup.Others } : new RaiseEventOptions { TargetActors = targets };
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, ShirtPackets.Write(kind, outfit) }, options, SendOptions.SendReliable);
        }

        private static void RaiseMod(int[] targets, ShirtOutfit outfit) =>
            PhotonNetwork.RaiseEvent(ModEvent, new object[] { modId, ShirtPackets.WriteMod(outfit) }, new RaiseEventOptions { TargetActors = targets }, SendOptions.SendReliable);

        private static void Receive(EventData data)
        {
            bool mod = data.Code == ModEvent;
            if (off || !mod && data.Code != Friends.FriendByte || !InRoom || room != PhotonNetwork.CurrentRoom.Name || !(data.CustomData is object[] args) || args.Length < 2)
                return;
            if (mod ? noMod || !(args[0] is int id) || id != modId : !(args[0] is string command) || command != Command)
                return;
            Player player = PhotonNetwork.CurrentRoom.GetPlayer(data.Sender);
            if (!Allowed(player))
                return;

            if (!peers.TryGetValue(data.Sender, out Peer peer))
                peers[data.Sender] = peer = new Peer { actor = data.Sender };
            if (Time.unscaledTime > peer.countAt + 5f)
            {
                peer.countAt = Time.unscaledTime;
                peer.packets = 0;
            }
            if (++peer.packets > 20)
                return;

            ShirtOutfit outfit;
            if (mod)
            {
                if (!ShirtPackets.ReadMod(args[1], peer.outfit, out outfit))
                    return;
            }
            else
            {
                if (!ShirtPackets.Read(args[1] as byte[], out ShirtPackets.Kind kind, out outfit))
                    return;
                if (kind == ShirtPackets.Kind.Hello && !peer.menu)
                    Raise(new[] { data.Sender }, ShirtPackets.Kind.State, CustomShirts.Outfit);
                peer.menu = kind != ShirtPackets.Kind.Bye;
                outfit ??= new ShirtOutfit();
            }
            if (outfit.Same(peer.outfit))
                return;
            peer.outfit = outfit;
            peer.dirty = true;
        }
    }
}
