/*
 * ii's Stupid Menu  Modules/Classes/Gels/GelNet.cs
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

using iiMenu.Modules.Classes.Challenge;
using iiMenu.Modules.Classes.Toys;
using ExitGames.Client.Photon;
using GorillaGameModes;
using iiMenu.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Categories;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Gels
{
    /// <summary>
    /// Runs Hamster Ball, Paint Gels and Gravity Planets, and shows them to everyone in the room who has one of the three on.
    /// Nobody else gets more than one hello. Balls are only on or off here, how they roll is worked out from how the player moves.
    /// </summary>
    public sealed class GelNet : MonoBehaviour
    {
        private const string Command = "gels", World = "Gels";
        private const byte Version = 1, Hello = 1, HelloBack = 2, Bye = 3, Ball = 4, Bump = 5, Splats = 6, OldSplats = 7, Clear = 8, Planets = 9;
        private const int LargestPacket = 1024, MostPackets = 30, SplatsInPacket = 60;
        private const float SplatTick = 0.3f, SyncTick = 0.1f, NearEnough = 40f, FirstLook = 30f;
        private static readonly string[] sounds = { "splat", "splat2", "splat3", "boing", "roll", "spray" };

        private sealed class Peer
        {
            public bool met;
            public float since, countAt;
            public int packets;
            public readonly Queue<byte[]> behind = new Queue<byte[]>();
        }

        private static readonly HashSet<string> mods = new HashSet<string>();
        private static readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>();
        private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private static readonly List<byte> fresh = new List<byte>();
        private static GelNet instance;
        private static string room;
        private static float splatAt, syncAt, checkAt;
        private static bool friendsOnly, onlyMine;

        /// <summary>True in tag games in public rooms, where none of the three moves you.</summary>
        public static bool Blocked { get; private set; }
        public static int Me => InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 0;
        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;

        public static bool FriendsOnly { set => Change(ref friendsOnly, value); }
        public static bool OnlyMine { set => Change(ref onlyMine, value); }

        private static void Change(ref bool setting, bool value)
        {
            if (setting == value)
                return;
            if (instance != null)
                Leave();
            setting = value;
            if (instance != null)
                Greet();
        }

        #region Turning on and off

        public static void Use(string mod)
        {
            mods.Add(mod);
            if (instance != null)
                return;
            ToyWorld.Use(World);
            foreach (string sound in sounds)
                Libraries.Core.Assets.LoadServerSound($"Audio/Mods/Gels/{sound}.ogg", clip => clips[sound] = clip);
            instance = new GameObject("Gels").AddComponent<GelNet>();
            instance.transform.SetParent(ToyWorld.Root, false);
            room = null;
            checkAt = 0f;
            ManagerRegistry.NetworkingClient.EventReceived += Receive;
        }

        public static void Drop(string mod)
        {
            mods.Remove(mod);
            if (mods.Count > 0 || instance == null)
                return;
            ManagerRegistry.NetworkingClient.EventReceived -= Receive;
            Leave();
            PaintGels.Free();
            GravityPlanets.Free();
            HamsterBall.Free();
            DestroyImmediate(instance.gameObject);
            instance = null;
            Blocked = false;
            fresh.Clear();
            ToyWorld.Drop(World);
        }

        public static AudioClip Sound(string name) => clips.TryGetValue(name, out AudioClip clip) ? clip : null;

        public static void Play(string name, Vector3 at, float volume = 1f, float pitch = 1f)
        {
            AudioClip clip = Sound(name);
            if (clip != null)
                ToyWorld.Play(clip, at, volume, pitch, null);
        }

        #endregion

        #region Every frame

        private void Update()
        {
            if (!ToyPlayer.Ready)
                return;
            if (Time.unscaledTime > checkAt)
            {
                checkAt = Time.unscaledTime + 0.5f;
                Check();
            }
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now != room)
            {
                room = now;
                ForgetAll();
                Greet();
            }
            if (InRoom)
                Send();
            HamsterBall.Update();
            PaintGels.Update();
        }

        private void FixedUpdate()
        {
            if (!ToyPlayer.Ready)
                return;
            HamsterBall.FixedUpdate();
            PaintGels.FixedUpdate();
            GravityPlanets.FixedUpdate();
        }

        private static void Check()
        {
            bool blocked = ChallengeEffects.PublicGame && ManagerRegistry.GorillaGameManager != null && ManagerRegistry.GorillaGameManager.GameType() != GameModeType.Casual;
            if (blocked && !Blocked)
                Notifications.SendFormat("yellow", "WARNING", "Hamster Ball, Paint Gels and Gravity Planets wait until you leave this public tag game.");
            Blocked = blocked;
            if (!InRoom)
                return;
            foreach (int actor in peers.Keys.ToArray())
                if (PhotonNetwork.CurrentRoom.GetPlayer(actor) == null || !Allowed(actor))
                    Forget(actor);
        }

        #endregion

        #region Sending

        private static bool Allowed(int actor) => !friendsOnly || Friends.IsPlayerFriend(PhotonNetwork.CurrentRoom.GetPlayer(actor));

        private static void Raise(byte[] packet, RaiseEventOptions options) =>
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, packet }, options, SendOptions.SendReliable);

        private static void Share(byte[] packet)
        {
            if (InRoom && peers.Count > 0)
                Raise(packet, new RaiseEventOptions { TargetActors = peers.Keys.ToArray() });
        }

        private static void To(int actor, byte[] packet)
        {
            if (InRoom)
                Raise(packet, new RaiseEventOptions { TargetActors = new[] { actor } });
        }

        private static void Greet()
        {
            if (!InRoom)
                return;
            RaiseEventOptions options = friendsOnly ? new RaiseEventOptions { TargetActors = Friends.GetAllNetworkActorNumbers() } : new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            if (!friendsOnly || options.TargetActors.Length > 0)
                Raise(new[] { Version, Hello }, options);
        }

        private static void Leave()
        {
            Share(new[] { Version, Bye });
            ForgetAll();
        }

        private static void ForgetAll()
        {
            foreach (int actor in peers.Keys.ToArray())
                Forget(actor);
        }

        private static void Forget(int actor)
        {
            peers.Remove(actor);
            HamsterBall.Show(actor, false);
            PaintGels.RemoveAll(actor);
            GravityPlanets.Take(actor, null);
        }

        private static void Send()
        {
            if (Time.unscaledTime > splatAt)
            {
                splatAt = Time.unscaledTime + SplatTick;
                FlushSplats();
            }
            if (Time.unscaledTime < syncAt)
                return;
            syncAt = Time.unscaledTime + SyncTick;
            foreach (KeyValuePair<int, Peer> peer in peers)
                if (peer.Value.behind.Count > 0)
                    To(peer.Key, peer.Value.behind.Dequeue());
        }

        private static byte[] Packet(byte kind, List<byte> data, int from, int count)
        {
            byte[] packet = new byte[2 + count];
            packet[0] = Version;
            packet[1] = kind;
            data.CopyTo(from, packet, 2, count);
            return packet;
        }

        private static void FlushSplats()
        {
            for (int from = 0; from < fresh.Count; from += SplatsInPacket * GelPhysics.SplatSize)
                Share(Packet(Splats, fresh, from, Mathf.Min(SplatsInPacket * GelPhysics.SplatSize, fresh.Count - from)));
            fresh.Clear();
        }

        public static void SendSplat(Vector3 point, Vector3 normal, float radius, byte gel)
        {
            if (peers.Count == 0)
                return;
            byte[] splat = new byte[GelPhysics.SplatSize];
            GelPhysics.PutSplat(splat, 0, point, normal, radius, gel);
            fresh.AddRange(splat);
        }

        public static void SendClear()
        {
            FlushSplats();
            Share(new[] { Version, Clear });
        }

        public static void SendBall(bool on) => Share(new[] { Version, Ball, (byte)(on ? 1 : 0) });

        public static void SendBump(int actor, Vector3 push)
        {
            if (!peers.ContainsKey(actor))
                return;
            byte[] packet = new byte[2 + GelPhysics.PointSize];
            packet[0] = Version;
            packet[1] = Bump;
            GelPhysics.PutPoint(packet, 2, push);
            To(actor, packet);
        }

        public static void SendPlanets()
        {
            List<byte> data = GravityPlanets.Write();
            Share(Packet(Planets, data, 0, data.Count));
        }

        // Everything I have, for someone who was not there when it was made
        private static void CatchUp(int actor, Peer peer)
        {
            FlushSplats();
            peer.behind.Clear();
            if (HamsterBall.Riding)
                peer.behind.Enqueue(new[] { Version, Ball, (byte)1 });
            List<byte> data = GravityPlanets.Write();
            if (data.Count > 0)
                peer.behind.Enqueue(Packet(Planets, data, 0, data.Count));
            data = PaintGels.Write();
            for (int from = 0; from < data.Count; from += SplatsInPacket * GelPhysics.SplatSize)
                peer.behind.Enqueue(Packet(OldSplats, data, from, Mathf.Min(SplatsInPacket * GelPhysics.SplatSize, data.Count - from)));
        }

        #endregion

        #region Receiving

        private static void Receive(EventData data)
        {
            if (data.Code != Friends.FriendByte || !InRoom || room != PhotonNetwork.CurrentRoom.Name || !ToyPlayer.Ready || !(data.CustomData is object[] args) || args.Length < 2 || !(args[0] is string command) || command != Command || !(args[1] is byte[] packet))
                return;
            int sender = data.Sender;
            if (packet.Length < 2 || packet.Length > LargestPacket || packet[0] != Version || sender == Me || PhotonNetwork.CurrentRoom.GetPlayer(sender) == null || !Allowed(sender))
                return;
            byte kind = packet[1];
            if (!peers.TryGetValue(sender, out Peer peer))
            {
                if (kind != Hello && kind != HelloBack)
                    return;
                peers[sender] = peer = new Peer();
            }
            float now = Time.unscaledTime;
            if (now > peer.countAt + 1f)
                (peer.countAt, peer.packets) = (now, 0);
            if (++peer.packets > MostPackets)
                return;

            int size = packet.Length - 2;
            switch (kind)
            {
                case Hello:
                case HelloBack:
                    if (peer.met && now < peer.since + 2f)
                        return;
                    peer.met = true;
                    peer.since = now;
                    if (kind == Hello)
                        To(sender, new[] { Version, HelloBack });
                    CatchUp(sender, peer);
                    return;
                case Bye:
                    Forget(sender);
                    return;
                case Ball when size == 1:
                    HamsterBall.Show(sender, packet[2] == 1);
                    return;
                case Bump when size == GelPhysics.PointSize:
                    HamsterBall.Bumped(sender, GelPhysics.GetPoint(packet, 2));
                    return;
                case Clear:
                    PaintGels.RemoveAll(sender);
                    return;
                case Splats:
                case OldSplats:
                    if (onlyMine || size == 0 || size % GelPhysics.SplatSize != 0 || size > SplatsInPacket * GelPhysics.SplatSize || kind == OldSplats && now > peer.since + FirstLook)
                        return;
                    VRRig rig = Extensions.Players.GetVRRigFromPlayer(PhotonNetwork.CurrentRoom.GetPlayer(sender));
                    for (int at = 2; at < packet.Length; at += GelPhysics.SplatSize)
                    {
                        GelPhysics.GetSplat(packet, at, out Vector3 point, out Vector3 normal, out float radius, out byte gel);
                        if (kind == OldSplats ? gel != GelPhysics.Water : rig != null && (rig.transform.position - point).sqrMagnitude < NearEnough * NearEnough)
                            PaintGels.Paint(sender, point, normal, radius, gel);
                    }
                    return;
                case Planets:
                    if (!onlyMine && size % GelPhysics.PlanetSize == 0 && size <= GelPhysics.PlanetSize * GravityPlanets.Most)
                        GravityPlanets.Take(sender, packet);
                    return;
            }
        }

        #endregion
    }
}
