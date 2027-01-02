/*
 * ii's Stupid Menu  Modules/Classes/Music/MusicNet.cs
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

namespace iiMenu.Modules.Classes.Music
{
    /// <summary>One of the music mods, as the others in the room see it.</summary>
    public abstract class MusicPart
    {
        public abstract byte Bit { get; }
        /// <summary>Someone turned the same mod on, so send them how things are.</summary>
        public abstract void Joined(int actor);
        public abstract void Left(int actor);
        public abstract void Receive(int sender, byte kind, BinaryReader reader);
    }

    /// <summary>Where something stands.</summary>
    public struct MusicPlace
    {
        public Vector3 position;
        public Quaternion rotation;
        public float scale;

        public MusicPlace(Transform from)
        {
            position = from.position;
            rotation = from.rotation;
            scale = from.localScale.x;
        }

        public void Write(BinaryWriter writer)
        {
            writer.Write(position.x);
            writer.Write(position.y);
            writer.Write(position.z);
            for (int i = 0; i < 4; i++)
                writer.Write((short)Mathf.RoundToInt(rotation[i] * 32000f));
            writer.Write(scale);
        }

        public static MusicPlace Read(BinaryReader reader)
        {
            MusicPlace place = new MusicPlace { position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()) };
            for (int i = 0; i < 4; i++)
                place.rotation[i] = reader.ReadInt16() / 32000f;
            place.scale = reader.ReadSingle();
            float length = Quaternion.Dot(place.rotation, place.rotation);
            // Comparisons with NaN are never true
            if (!(place.position.sqrMagnitude < 1e8f) || !(length > 0.8f && length < 1.2f) || !(place.scale >= 0.02f && place.scale <= 50f))
                throw new System.IO.InvalidDataException("place");
            place.rotation.Normalize();
            return place;
        }
    }

    /// <summary>Finds the others in the room who have the same music mods on and carries packets between them. Songs are only ever named by a hash. Nobody else gets more than one hello per mod.</summary>
    public static class MusicNet
    {
        private const string Command = "music";
        private const byte Version = 1, Hello = 1, HelloBack = 2, Bye = 3;
        private const int LargestPacket = 1024, MostPackets = 50;

        private static readonly List<MusicPart> parts = new List<MusicPart>();
        private static readonly Dictionary<int, byte> users = new Dictionary<int, byte>();
        private static readonly Dictionary<int, float> answered = new Dictionary<int, float>();
        private static readonly Dictionary<int, (float since, int count)> counts = new Dictionary<int, (float, int)>();
        private static string room;
        private static float tidyAt;
        private static int updatedFrame = -1;
        private static bool friendsOnly;

        public static bool FriendsOnly
        {
            set
            {
                if (friendsOnly == value)
                    return;
                if (parts.Count > 0)
                    Leave();
                friendsOnly = value;
                if (parts.Count > 0)
                    Greet();
            }
        }

        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;
        private static byte Mine
        {
            get
            {
                byte bits = 0;
                foreach (MusicPart part in parts)
                    bits |= part.Bit;
                return bits;
            }
        }

        /// <summary>A clock that is the same for everyone in the room, in milliseconds. It wraps around.</summary>
        public static int Clock => InRoom ? PhotonNetwork.ServerTimestamp : Environment.TickCount;
        public static float Since(int moment) => unchecked(Clock - moment) / 1000f;

        public static string NameOf(int actor)
        {
            Player player = InRoom ? PhotonNetwork.CurrentRoom.GetPlayer(actor) : null;
            return player == null ? "Someone" : Players.CleanPlayerName(player.NickName);
        }

        public static VRRig RigOf(int actor)
        {
            foreach (VRRig rig in Players.ActiveRigs)
                if (rig != null && !rig.isLocal && rig.GetPlayer()?.ActorNumber == actor)
                    return rig;
            return null;
        }

        /// <summary>Something may only be moved by its owner when they are next to it.</summary>
        public static bool CanReach(int actor, Vector3 position)
        {
            VRRig rig = RigOf(actor);
            return rig != null && Vector3.Distance(rig.transform.position, position) < 8f * Mathf.Max(1f, rig.scaleFactor);
        }

        public static void Use(MusicPart part)
        {
            if (parts.Contains(part))
                return;
            if (parts.Count == 0)
            {
                room = null;
                ManagerRegistry.NetworkingClient.EventReceived += Receive;
            }
            parts.Add(part);
            if (room != null)
                Greet();
        }

        public static void Drop(MusicPart part)
        {
            if (!parts.Contains(part))
                return;
            foreach (KeyValuePair<int, byte> user in users)
                if ((user.Value & part.Bit) != 0)
                    part.Left(user.Key);
            parts.Remove(part);
            if (parts.Count > 0)
            {
                Greet();
                return;
            }
            ManagerRegistry.NetworkingClient.EventReceived -= Receive;
            Leave();
            counts.Clear();
            answered.Clear();
            room = null;
        }

        private static void Greet()
        {
            if (!InRoom)
                return;
            RaiseEventOptions options = friendsOnly ? new RaiseEventOptions { TargetActors = Friends.GetAllNetworkActorNumbers() } : new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            if (!friendsOnly || options.TargetActors.Length > 0)
                Raise(new[] { Version, Hello, Mine }, options, true);
        }

        private static void Leave()
        {
            if (InRoom && users.Count > 0)
                Raise(new[] { Version, Bye }, new RaiseEventOptions { TargetActors = users.Keys.ToArray() }, true);
            foreach (int user in users.Keys.ToArray())
                Know(user, 0);
        }

        private static void Know(int user, byte bits)
        {
            users.TryGetValue(user, out byte before);
            if (bits == 0)
                users.Remove(user);
            else
                users[user] = bits;
            foreach (MusicPart part in parts)
            {
                bool had = (before & part.Bit) != 0, has = (bits & part.Bit) != 0;
                if (had && !has)
                    part.Left(user);
                else if (has && !had)
                    part.Joined(user);
            }
        }

        private static void Raise(byte[] packet, RaiseEventOptions options, bool certain) =>
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, packet }, options, certain ? SendOptions.SendReliable : SendOptions.SendUnreliable);

        /// <summary>Target -1 is everyone who has this mod on.</summary>
        public static void Send(MusicPart part, int target, bool certain, byte kind, Action<BinaryWriter> write)
        {
            if (!InRoom)
                return;
            int[] targets = users.Where(user => (user.Value & part.Bit) != 0 && (target < 0 || user.Key == target)).Select(user => user.Key).ToArray();
            if (targets.Length == 0)
                return;
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(Version);
                writer.Write((byte)10);
                writer.Write(part.Bit);
                writer.Write(kind);
                write(writer);
                Raise(stream.ToArray(), new RaiseEventOptions { TargetActors = targets }, certain);
            }
        }

        public static void Update()
        {
            if (updatedFrame == Time.frameCount)
                return;
            updatedFrame = Time.frameCount;
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now != room)
            {
                room = now;
                foreach (int user in users.Keys.ToArray())
                    Know(user, 0);
                counts.Clear();
                answered.Clear();
                Greet();
            }
            if (Time.unscaledTime < tidyAt || !InRoom)
                return;
            tidyAt = Time.unscaledTime + 1f;
            foreach (int user in users.Keys.ToArray())
                if (PhotonNetwork.CurrentRoom.GetPlayer(user) == null || !Allowed(user))
                    Know(user, 0);
        }

        private static bool Allowed(int actor) => !friendsOnly || Friends.IsPlayerFriend(PhotonNetwork.CurrentRoom.GetPlayer(actor));

        private static void Receive(EventData data)
        {
            if (data.Code != Friends.FriendByte || !InRoom || room != PhotonNetwork.CurrentRoom.Name || !(data.CustomData is object[] args) || args.Length < 2 || !(args[0] is string command) || command != Command || !(args[1] is byte[] packet))
                return;
            int sender = data.Sender;
            if (packet.Length < 2 || packet.Length > LargestPacket || packet[0] != Version || sender == PhotonNetwork.LocalPlayer.ActorNumber || PhotonNetwork.CurrentRoom.GetPlayer(sender) == null || !Allowed(sender))
                return;

            (float since, int count) = counts.TryGetValue(sender, out (float, int) before) ? before : (Time.unscaledTime, 0);
            if (Time.unscaledTime > since + 1f)
                (since, count) = (Time.unscaledTime, 0);
            counts[sender] = (since, count + 1);
            if (count > MostPackets)
                return;

            try
            {
                switch (packet[1])
                {
                    case Hello:
                    case HelloBack:
                        if (packet.Length < 3)
                            return;
                        if (packet[1] == Hello && !(answered.TryGetValue(sender, out float last) && Time.unscaledTime < last + 0.5f))
                        {
                            answered[sender] = Time.unscaledTime;
                            Raise(new[] { Version, HelloBack, Mine }, new RaiseEventOptions { TargetActors = new[] { sender } }, true);
                        }
                        Know(sender, packet[2]);
                        return;
                    case Bye:
                        Know(sender, 0);
                        return;
                }
                if (packet.Length < 4 || !users.TryGetValue(sender, out byte bits) || (bits & packet[2]) == 0)
                    return;
                foreach (MusicPart part in parts)
                    if (part.Bit == packet[2])
                        using (MemoryStream stream = new MemoryStream(packet, 4, packet.Length - 4, false))
                        using (BinaryReader reader = new BinaryReader(stream))
                        {
                            part.Receive(sender, packet[3], reader);
                            return;
                        }
            }
            catch (Exception e)
            {
                if (Logs.ShouldLogRepeated("music-packet", out int times))
                    Logs.LogError($"Bad music packet (x{times}): {e.Message}");
            }
        }
    }
}
