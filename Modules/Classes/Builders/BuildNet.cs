/*
 * ii's Stupid Menu  Modules/Classes/Builders/BuildNet.cs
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
using iiMenu.Libraries.Networking;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Builders
{
    /// <summary>Tells the others in the room who have a builders mod on what you placed. Only changes are sent, and someone who comes later gets everything once.</summary>
    public static class BuildNet
    {
        private const string Command = "builders";
        private const byte Version = 1, Hello = 1, HelloBack = 2, Bye = 3, Put = 4, Gone = 5, Look = 6, Turn = 7, Fire = 8, Score = 9;
        private const int LargestPacket = 2600, MostPackets = 30, MostThings = 80, MostUsers = 30;
        private const float SendInterval = 0.12f, CannonReach = 7f;

        public const byte HasPogo = 1, NailLeft = 2, NailRight = 4, Grinds = 8;

        private static readonly Dictionary<int, byte> users = new Dictionary<int, byte>();
        private static readonly Dictionary<int, float> greeted = new Dictionary<int, float>(), scored = new Dictionary<int, float>();
        private static readonly Dictionary<int, (float since, int count)> counts = new Dictionary<int, (float, int)>();
        private static readonly HashSet<ushort> changed = new HashSet<ushort>(), gone = new HashSet<ushort>();
        private static string room;
        private static float tidyAt, sendAt;
        private static bool on, friendsOnly;
        private static byte look, toldLook;
        private static BuildThing turned;

        public static Dictionary<int, byte> Users => users;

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
                    Greet();
            }
        }

        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;

        public static void Enable()
        {
            on = true;
            room = null;
            look = toldLook = 0;
            ManagerRegistry.NetworkingClient.EventReceived += Receive;
        }

        public static void Disable()
        {
            on = false;
            ManagerRegistry.NetworkingClient.EventReceived -= Receive;
            Leave();
            changed.Clear();
            gone.Clear();
            turned = null;
        }

        #region Sending

        public static void Changed(BuildThing thing) => changed.Add(thing.record.id);

        public static void Removed(BuildThing thing)
        {
            changed.Remove(thing.record.id);
            gone.Add(thing.record.id);
        }

        /// <summary>What others see in your hands.</summary>
        public static void Show(byte part, bool shown) => look = (byte)(shown ? look | part : look & ~part);

        public static void Turned(BuildThing cannon) => turned = cannon;

        public static void Fired(BuildThing cannon, float fuse) => Send(Everyone(), Pack(Fire, writer =>
        {
            Name(writer, cannon);
            writer.Write((byte)Mathf.RoundToInt(fuse * 10f));
        }));

        public static void Scored(Vector3 place, int points) => Send(Everyone(), Pack(Score, writer =>
        {
            ToyNet.Write(writer, place);
            writer.Write((byte)points);
        }));

        private static int[] Everyone() => users.Keys.ToArray();

        // The same thing is "yours" for you and has your number for everyone else
        private static void Name(BinaryWriter writer, BuildThing thing)
        {
            writer.Write(thing.Mine ? PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 0 : thing.owner);
            writer.Write(thing.record.id);
        }

        private static BuildThing Named(BinaryReader reader)
        {
            int owner = reader.ReadInt32();
            return Builds.Find(owner == PhotonNetwork.LocalPlayer.ActorNumber ? 0 : owner == 0 ? -1 : owner, reader.ReadUInt16());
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
            Send(Everyone(), new[] { Version, Bye });
            foreach (int user in Everyone())
                Forget(user);
        }

        private static void Forget(int user)
        {
            users.Remove(user);
            Builds.Left(user);
        }

        private static void Raise(byte[] packet, RaiseEventOptions options) =>
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, packet }, options, SendOptions.SendReliable);

        private static void Send(int[] targets, byte[] packet)
        {
            if (InRoom && targets.Length > 0)
                Raise(packet, new RaiseEventOptions { TargetActors = targets });
        }

        private static byte[] Pack(byte kind, Action<BinaryWriter> write)
        {
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(Version);
                writer.Write(kind);
                write(writer);
                return stream.ToArray();
            }
        }

        private static void Tell(int[] targets, List<BuildThing> things)
        {
            if (things.Count > 0)
                Send(targets, Pack(Put, writer =>
                {
                    writer.Write((byte)things.Count);
                    foreach (BuildThing thing in things)
                        thing.record.Write(writer);
                }));
        }

        private static void TellLook(int[] targets) => Send(targets, new[] { Version, Look, look });

        public static void Update()
        {
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now != room)
            {
                room = now;
                foreach (int user in Everyone())
                    Forget(user);
                counts.Clear();
                greeted.Clear();
                scored.Clear();
                Greet();
            }

            if (Time.unscaledTime > sendAt && (changed.Count + gone.Count > 0 || look != toldLook || turned != null))
            {
                sendAt = Time.unscaledTime + SendInterval;
                if (users.Count > 0)
                {
                    int[] targets = Everyone();
                    if (changed.Count > 0)
                        Tell(targets, Builds.All.Where(thing => thing.Mine && changed.Contains(thing.record.id)).Take(MostThings).ToList());
                    if (gone.Count > 0)
                        Send(targets, Pack(Gone, writer =>
                        {
                            writer.Write((byte)Mathf.Min(gone.Count, 255));
                            foreach (ushort id in gone.Take(255))
                                writer.Write(id);
                        }));
                    if (look != toldLook)
                        TellLook(targets);
                    if (turned != null)
                        Send(targets, Pack(Turn, writer =>
                        {
                            Name(writer, turned);
                            ToyNet.Small(writer, turned.record.to.x);
                            ToyNet.Small(writer, turned.record.to.y);
                        }));
                }
                toldLook = look;
                turned = null;
                changed.Clear();
                gone.Clear();
            }

            if (Time.unscaledTime < tidyAt || !InRoom)
                return;
            tidyAt = Time.unscaledTime + 1f;
            foreach (int user in Everyone())
                if (PhotonNetwork.CurrentRoom.GetPlayer(user) == null || !Allowed(user))
                    Forget(user);
        }

        #endregion

        #region Receiving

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

            switch (packet[1])
            {
                case Hello:
                case HelloBack:
                    if (greeted.TryGetValue(sender, out float last) && Time.unscaledTime < last + 0.5f || !users.ContainsKey(sender) && users.Count >= MostUsers)
                        return;
                    greeted[sender] = Time.unscaledTime;
                    bool known = users.ContainsKey(sender);
                    if (!known)
                        users[sender] = 0;
                    int[] back = { sender };
                    if (packet[1] == Hello)
                        Send(back, new[] { Version, HelloBack });
                    if (known && packet[1] != Hello)
                        return;
                    Tell(back, Builds.All.Where(thing => thing.Mine).ToList());
                    if (look != 0)
                        TellLook(back);
                    return;
                case Bye:
                    Forget(sender);
                    return;
            }
            if (!users.ContainsKey(sender) || !ToyPlayer.Ready || !Builds.On)
                return;
            try
            {
                using (MemoryStream stream = new MemoryStream(packet, 2, packet.Length - 2, false))
                using (BinaryReader reader = new BinaryReader(stream))
                    Read(packet[1], sender, reader, since, count);
            }
            catch (Exception exception) when (exception is IOException || exception is System.IO.InvalidDataException)
            {
                if (Logs.ShouldLogRepeated("builders-packet", out int times))
                    Logs.LogError($"Bad builders packet (x{times}): {exception.Message}");
            }
        }

        private static void Read(byte kind, int sender, BinaryReader reader, float since, int count)
        {
            switch (kind)
            {
                case Put:
                case Gone:
                    int things = reader.ReadByte();
                    counts[sender] = (since, count + 1 + things / 8);
                    for (int i = 0; i < things; i++)
                        if (kind == Put)
                            Builds.Seen(sender, BuildRecord.Read(reader));
                        else
                            Builds.Lost(sender, reader.ReadUInt16());
                    return;
                case Look:
                    users[sender] = reader.ReadByte();
                    return;
                case Turn:
                    BuildThing aimed = Named(reader);
                    Vector3 way = BuildRecord.Aimed(ToyNet.ReadNumber(reader, 0f, 360f), ToyNet.ReadNumber(reader, 0f, 90f));
                    if (aimed?.cannon != null && Beside(sender, aimed))
                        aimed.cannon.Turn(way);
                    return;
                case Fire:
                    BuildThing fired = Named(reader);
                    float fuse = Mathf.Min(reader.ReadByte() * 0.1f, CannonPart.LongFuse);
                    if (fired?.cannon != null && Beside(sender, fired))
                        fired.cannon.Light(fuse);
                    return;
                case Score:
                    Vector3 place = ToyNet.ReadPoint(reader);
                    int points = Mathf.Min(reader.ReadByte(), 100);
                    VRRig rig = Rig(sender);
                    if (rig == null || (rig.transform.position - place).magnitude > 12f || scored.TryGetValue(sender, out float last) && Time.unscaledTime < last + 1f)
                        return;
                    scored[sender] = Time.unscaledTime;
                    HumanCannon.ShowScore(place, points, Mathf.Clamp(rig.scaleFactor, 0.05f, 5f));
                    return;
            }
        }

        private static VRRig Rig(int actor) => iiMenu.Extensions.Players.GetVRRigFromPlayer(PhotonNetwork.CurrentRoom.GetPlayer(actor));

        private static bool Beside(int actor, BuildThing thing)
        {
            VRRig rig = Rig(actor);
            return rig != null && (rig.transform.position - thing.record.from).magnitude < CannonReach * Mathf.Max(1f, thing.record.size);
        }

        #endregion
    }
}
