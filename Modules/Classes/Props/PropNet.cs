/*
 * ii's Stupid Menu  Modules/Classes/Props/PropNet.cs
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

using iiMenu.Modules.Classes.Anime;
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
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Props
{
    /// <summary>Shows the prop mods to everyone in the room who has one of them on. Each player runs their own things, and the others only get copies that follow along.</summary>
    public static class PropNet
    {
        private const string Command = "props";
        private const byte Version = 1;
        private const int LargestPacket = 4096, MostPackets = 40, MostThings = 20, MostBreaks = 10;
        private const float SendInterval = 0.1f, Repeat = 1.5f, Forgotten = 5f, Farthest = 200f, MostPush = 25f, MostDamage = 2000f;

        // Unknown ones are skipped, so only add new ones at the end
        public enum Part : byte { Hello = 1, HelloBack, Bye, Look, Things, Gone, Lift, Carry, Release, Build, Poses, Broke, Poke, Drag }

        public const byte Boxed = 1, Lifted = 2, Gloves = 4;

        public sealed class Peer
        {
            public int actor;
            public VRRig rig;
            public byte look;
            public readonly List<PropThing> things = new List<PropThing>();
            public float since;
            public int packets, breaks;
        }

        private static readonly HashSet<string> mods = new HashSet<string>();
        private static readonly Dictionary<int, float> greeted = new Dictionary<int, float>();
        private static readonly Dictionary<int, (float since, int count)> counts = new Dictionary<int, (float, int)>();
        private static readonly List<ushort> gone = new List<ushort>(), broke = new List<ushort>();
        private static readonly Dictionary<PropThing, ToyHit> pokes = new Dictionary<PropThing, ToyHit>();
        private static int[] targets = Array.Empty<int>();
        private static string room;
        private static float sendAt, tidyAt;
        private static int frame;
        private static bool friendsOnly;
        private static byte look, sentLook;

        public static readonly Dictionary<int, Peer> Peers = new Dictionary<int, Peer>();
        public static readonly List<PropThing> Own = new List<PropThing>();

        public static bool FriendsOnly
        {
            set
            {
                if (friendsOnly == value)
                    return;
                if (mods.Count > 0)
                    Leave();
                friendsOnly = value;
                if (mods.Count > 0)
                    Greet();
            }
        }

        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;
        public static int Me => InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 0;

        #region Mods

        public static void Use(string mod)
        {
            ToyWorld.Use(mod);
            if (!mods.Add(mod) || mods.Count > 1)
                return;
            room = null;
            ManagerRegistry.NetworkingClient.EventReceived += Receive;
        }

        public static void Drop(string mod)
        {
            if (mods.Remove(mod) && mods.Count == 0)
            {
                ManagerRegistry.NetworkingClient.EventReceived -= Receive;
                Leave();
                Own.Clear();
                Hush();
                look = sentLook = 0;
            }
            ToyWorld.Drop(mod);
        }

        public static void Look(byte bit, bool on) => look = (byte)(on ? look | bit : look & ~bit);

        public static PropThing Add(PropKind kind, Vector3 position, Quaternion rotation, float size = 1f, ushort extra = 0)
        {
            PropThing thing = new PropThing { kind = kind, id = ToyNet.NextId(), position = position, rotation = rotation, size = size, extra = extra };
            Own.Add(thing);
            return thing;
        }

        public static void Remove(PropThing thing)
        {
            if (thing != null && Own.Remove(thing))
                gone.Add(thing.id);
        }

        private static void Hush()
        {
            gone.Clear();
            broke.Clear();
            pokes.Clear();
        }

        /// <summary>Call before Remove, so that others see it break.</summary>
        public static void Broke(ushort id) => broke.Add(id);

        /// <summary>You hit a prop of someone else. Its owner decides what that does.</summary>
        public static void Poke(PropThing thing, ToyHit hit)
        {
            if (pokes.TryGetValue(thing, out ToyHit before))
                (hit.damage, hit.push, hit.blast, hit.melee) = (hit.damage + before.damage, hit.push + before.push, hit.blast || before.blast, hit.melee && before.melee);
            pokes[thing] = hit;
        }

        public static void Drag(PropThing thing, Transform model, Vector3 velocity, bool letGo) => Tell(Part.Drag, writer =>
        {
            writer.Write(thing.id);
            writer.Write(letGo);
            ToyNet.Write(writer, model.position);
            ToyNet.Write(writer, model.rotation);
            ToyNet.SmallVector(writer, velocity);
        }, letGo, thing.actor);

        /// <summary>Call every frame for a thing in your hand. Others then see it in the hand of your gorilla.</summary>
        public static void Hold(PropThing thing, bool left, Transform model)
        {
            Transform hand = HandOf(References.LocalRig, left);
            Vector3 position = hand.InverseTransformPoint(model.position);
            Quaternion rotation = Quaternion.Inverse(hand.rotation) * model.rotation;
            if (position.sqrMagnitude > 1f)
                (position, rotation) = (Vector3.zero, Quaternion.identity);
            byte side = (byte)(left ? 1 : 2);
            bool fresh = thing.hand != side;
            // The hand of the rig is a frame behind, which would make it shake
            thing.position = fresh ? position : Vector3.Lerp(thing.position, position, 0.15f);
            thing.rotation = fresh ? rotation : Quaternion.Slerp(thing.rotation, rotation, 0.15f);
            thing.hand = side;
        }

        private static Transform HandOf(VRRig rig, bool left) => left ? rig.leftHandTransform : rig.rightHandTransform;

        #endregion

        #region Sending

        private static void Greet()
        {
            if (!InRoom)
                return;
            RaiseEventOptions options = friendsOnly ? new RaiseEventOptions { TargetActors = Friends.GetAllNetworkActorNumbers() } : new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            if (!friendsOnly || options.TargetActors.Length > 0)
                Raise(new[] { Version, (byte)Part.Hello }, options, true);
        }

        private static void Leave()
        {
            Send(targets, new[] { Version, (byte)Part.Bye }, true);
            foreach (int actor in Peers.Keys.ToArray())
                Forget(actor);
        }

        private static void Forget(int actor)
        {
            if (!Peers.TryGetValue(actor, out Peer peer))
                return;
            foreach (PropThing thing in peer.things)
                if (thing.model != null)
                    Object.Destroy(thing.model);
            Peers.Remove(actor);
            CardboardBox.Forget(actor);
            GravityGloves.Forget(actor);
            Fishing.Forget(actor);
            ToolGun.Forget(actor);
            Target();
        }

        private static void Target() => targets = Peers.Keys.ToArray();

        private static void Raise(byte[] packet, RaiseEventOptions options, bool certain) =>
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, packet }, options, certain ? SendOptions.SendReliable : SendOptions.SendUnreliable);

        private static void Send(int[] to, byte[] packet, bool certain)
        {
            if (InRoom && to.Length > 0)
                Raise(packet, new RaiseEventOptions { TargetActors = to }, certain);
        }

        /// <summary>To everyone, or to one player.</summary>
        public static void Tell(Part part, Action<BinaryWriter> write, bool certain, int only = 0)
        {
            if (targets.Length == 0 || only != 0 && !Peers.ContainsKey(only))
                return;
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(Version);
                writer.Write((byte)part);
                write(writer);
                Send(only != 0 ? new[] { only } : targets, stream.ToArray(), certain);
            }
        }

        private static void SendIds(Part part, List<ushort> ids)
        {
            if (ids.Count == 0)
                return;
            Tell(part, writer =>
            {
                writer.Write((byte)Mathf.Min(ids.Count, 255));
                foreach (ushort id in ids.Take(255))
                    writer.Write(id);
            }, true);
            ids.Clear();
        }

        private static readonly List<PropThing> due = new List<PropThing>();

        private static void SendAll()
        {
            if (look != sentLook)
            {
                sentLook = look;
                Tell(Part.Look, writer => writer.Write(look), true);
            }
            SendIds(Part.Broke, broke);
            SendIds(Part.Gone, gone);
            foreach (IGrouping<int, KeyValuePair<PropThing, ToyHit>> hits in pokes.GroupBy(pair => pair.Key.actor))
            {
                KeyValuePair<PropThing, ToyHit>[] some = hits.Take(MostThings).ToArray();
                Tell(Part.Poke, writer =>
                {
                    writer.Write((byte)some.Length);
                    foreach (KeyValuePair<PropThing, ToyHit> pair in some)
                    {
                        writer.Write(pair.Key.id);
                        ToyNet.Write(writer, pair.Value.point);
                        ToyNet.SmallVector(writer, Vector3.ClampMagnitude(pair.Value.push, MostPush));
                        ToyNet.Small(writer, Mathf.Clamp(pair.Value.damage, 0f, MostDamage));
                        writer.Write((byte)((pair.Value.blast ? 1 : 0) | (pair.Value.melee ? 2 : 0)));
                    }
                }, true, hits.Key);
            }
            pokes.Clear();

            due.Clear();
            float now = Time.unscaledTime;
            foreach (PropThing thing in Own)
                if (thing.Changed || now > thing.sentAt + Repeat)
                    due.Add(thing);
            // With more than fit, the ones that waited longest go first
            if (due.Count > MostThings)
            {
                due.Sort((a, b) => a.sentAt.CompareTo(b.sentAt));
                due.RemoveRange(MostThings, due.Count - MostThings);
            }
            foreach (PropThing thing in due)
                thing.Sent(now);
            if (due.Count > 0)
                Tell(Part.Things, writer =>
                {
                    writer.Write((byte)due.Count);
                    foreach (PropThing thing in due)
                        thing.Write(writer);
                }, false);
            ToolGun.Share();
        }

        #endregion

        /// <summary>Every prop mod calls this, and only the first one in a frame does something.</summary>
        public static void Update()
        {
            if (frame == Time.frameCount)
                return;
            frame = Time.frameCount;
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now != room)
            {
                room = now;
                foreach (int actor in Peers.Keys.ToArray())
                    Forget(actor);
                counts.Clear();
                greeted.Clear();
                Hush();
                Greet();
            }
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;

            if (Time.unscaledTime > sendAt)
            {
                sendAt = Time.unscaledTime + (mods.Count == 1 && PetFetch.Streams > 0 ? AnimeNet.Pace : SendInterval);
                if (targets.Length > 0)
                    SendAll();
                else
                {
                    Hush();
                    sentLook = look;
                }
            }
            if (Time.unscaledTime > tidyAt && InRoom)
                Tidy();
            if (Peers.Count == 0)
                return;
            foreach (Peer peer in Peers.Values)
                foreach (PropThing thing in peer.things)
                    Show(peer, thing);
            CardboardBox.ShowOthers();
            GravityGloves.ShowOthers();
            Fishing.ShowOthers();
            ToolGun.ShowOthers();
        }

        private static void Tidy()
        {
            tidyAt = Time.unscaledTime + 1f;
            foreach (int actor in targets)
            {
                Player player = PhotonNetwork.CurrentRoom.GetPlayer(actor);
                if (player == null || !Allowed(player))
                {
                    Forget(actor);
                    continue;
                }
                Peer peer = Peers[actor];
                peer.breaks = 0;
                peer.rig = Players.GetVRRigFromPlayer(player);
                for (int i = peer.things.Count - 1; i >= 0; i--)
                    if (Time.unscaledTime > peer.things[i].seenAt + Forgotten)
                        Lose(peer, i);
            }
        }

        private static void Lose(Peer peer, int index)
        {
            if (peer.things[index].model != null)
                Object.Destroy(peer.things[index].model);
            peer.things.RemoveAt(index);
        }

        private static void Show(Peer peer, PropThing thing)
        {
            if (thing.model == null)
                thing.model = thing.kind switch
                {
                    PropKind.Ball => PetFetch.BallModel(),
                    PropKind.Dot => PetFetch.DotModel(),
                    PropKind.Rod => Fishing.RodModel(),
                    PropKind.Bobber => Fishing.BobberModel(),
                    PropKind.Tool => ToolGun.GunModel(),
                    PropKind.Sandbox => SandboxProp.Copy(thing),
                    _ => FishModels.Make(thing.extra & 63)
                };
            if (thing.model == null)
                return;
            Transform model = thing.model.transform;
            if (thing.ledFrame >= Time.frameCount - 1)
                return;
            thing.track.Now(Time.deltaTime, out Vector3 position, out Quaternion rotation);
            if (thing.hand != 0 && peer.rig != null)
            {
                Transform hand = HandOf(peer.rig, thing.hand == 1);
                position = hand.TransformPoint(position);
                rotation = hand.rotation * rotation;
            }
            model.SetPositionAndRotation(position, rotation);
            model.localScale = Vector3.one * thing.size;
        }

        #region Hearing

        private static bool Allowed(Player player) => !friendsOnly || Friends.IsPlayerFriend(player);

        private static void Receive(EventData data)
        {
            if (data.Code != Friends.FriendByte || !InRoom || room != PhotonNetwork.CurrentRoom.Name || !(data.CustomData is object[] args) || args.Length < 2 || !(args[0] is string command) || command != Command || !(args[1] is byte[] packet))
                return;
            int sender = data.Sender;
            Player player = PhotonNetwork.CurrentRoom.GetPlayer(sender);
            if (packet.Length < 2 || packet.Length > LargestPacket || packet[0] != Version || sender == PhotonNetwork.LocalPlayer.ActorNumber || player == null || !Allowed(player))
                return;

            (float since, int count) = counts.TryGetValue(sender, out (float, int) before) ? before : (Time.unscaledTime, 0);
            if (Time.unscaledTime > since + 1f)
                (since, count) = (Time.unscaledTime, 0);
            counts[sender] = (since, count + 1);
            if (count > MostPackets)
                return;

            Part part = (Part)packet[1];
            switch (part)
            {
                case Part.Hello:
                case Part.HelloBack:
                    if (greeted.TryGetValue(sender, out float last) && Time.unscaledTime < last + 0.5f)
                        return;
                    greeted[sender] = Time.unscaledTime;
                    bool known = Peers.ContainsKey(sender);
                    if (!known)
                    {
                        Peers[sender] = new Peer { actor = sender, rig = Players.GetVRRigFromPlayer(player) };
                        Target();
                    }
                    if (part == Part.Hello)
                        Send(new[] { sender }, new[] { Version, (byte)Part.HelloBack }, true);
                    if (!known || part == Part.Hello)
                    {
                        Tell(Part.Look, writer => writer.Write(look), true, sender);
                        foreach (PropThing thing in Own)
                            thing.sentAt = -99f;
                        ToolGun.ShareAgain();
                    }
                    return;
                case Part.Bye:
                    Forget(sender);
                    return;
            }
            if (!Peers.TryGetValue(sender, out Peer peer) || !ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            try
            {
                using (MemoryStream stream = new MemoryStream(packet, 2, packet.Length - 2, false))
                using (BinaryReader reader = new BinaryReader(stream))
                    Read(peer, part, reader);
            }
            catch (Exception exception) when (exception is IOException || exception is System.IO.InvalidDataException)
            {
                if (Logs.ShouldLogRepeated("prop-packet", out int times))
                    Logs.LogError($"Bad prop packet (x{times}): {exception.Message}");
            }
        }

        /// <summary>Whether a player can have something at this place, so nobody puts things in your face from across the map.</summary>
        public static bool Near(Peer peer, Vector3 position) => peer.rig == null || (peer.rig.transform.position - position).sqrMagnitude < Farthest * Farthest;

        private static void Read(Peer peer, Part part, BinaryReader reader)
        {
            switch (part)
            {
                case Part.Look:
                    peer.look = reader.ReadByte();
                    break;
                case Part.Things:
                    for (int left = Mathf.Min(reader.ReadByte(), MostThings); left > 0; left--)
                        Heard(peer, PropThing.Read(reader));
                    break;
                case Part.Gone:
                    for (int left = reader.ReadByte(); left > 0; left--)
                    {
                        ushort id = reader.ReadUInt16();
                        int index = peer.things.FindIndex(thing => thing.id == id);
                        if (index >= 0)
                            Lose(peer, index);
                    }
                    break;
                case Part.Broke:
                    for (int left = reader.ReadByte(); left > 0; left--)
                    {
                        ushort id = reader.ReadUInt16();
                        int index = peer.things.FindIndex(thing => thing.id == id && thing.kind == PropKind.Sandbox);
                        if (index < 0)
                            continue;
                        if (peer.things[index].model != null && ++peer.breaks <= MostBreaks)
                            peer.things[index].model.GetComponent<SandboxProp>().Shatter(Vector3.zero);
                        Lose(peer, index);
                    }
                    break;
                case Part.Poke:
                    for (int left = Mathf.Min(reader.ReadByte(), MostThings); left > 0; left--)
                    {
                        ushort id = reader.ReadUInt16();
                        ToyHit hit = new ToyHit { point = ToyNet.ReadPoint(reader), push = Vector3.ClampMagnitude(ToyNet.ReadSmall(reader), MostPush), damage = ToyNet.ReadNumber(reader, 0f, MostDamage) };
                        byte flags = reader.ReadByte();
                        (hit.blast, hit.melee) = ((flags & 1) != 0, (flags & 2) != 0);
                        if (Near(peer, hit.point))
                            SandboxProp.PokedBy(id, hit);
                    }
                    break;
                case Part.Drag:
                {
                    ushort id = reader.ReadUInt16();
                    bool letGo = reader.ReadBoolean();
                    SandboxProp.DraggedBy(peer, id, ToyNet.ReadPoint(reader), ToyNet.ReadRotation(reader), ToyNet.ReadSmall(reader), letGo);
                    break;
                }
                case Part.Lift:
                    CardboardBox.LiftedBy(peer, reader.ReadBoolean());
                    break;
                case Part.Carry:
                case Part.Release:
                    PetFetch.CarriedBy(peer, reader.ReadUInt16(), ToyNet.ReadPoint(reader), part == Part.Release);
                    break;
                case Part.Build:
                    ToolGun.Built(peer, reader);
                    break;
                case Part.Poses:
                    ToolGun.Moved(peer, reader);
                    break;
            }
        }

        private static void Heard(Peer peer, PropThing heard)
        {
            if (heard == null || heard.hand == 0 && !Near(peer, heard.position))
                return;
            PropThing thing = peer.things.Find(one => one.id == heard.id);
            if (thing == null)
            {
                bool sandbox = heard.kind == PropKind.Sandbox;
                if (peer.things.Count(one => one.kind == PropKind.Sandbox == sandbox) >= (sandbox ? SandboxProp.MostAnywhere : MostThings))
                    return;
                heard.actor = peer.actor;
                peer.things.Add(thing = heard);
            }
            else if (thing.kind != heard.kind || (thing.kind == PropKind.Fish || thing.kind == PropKind.Sandbox) && (thing.extra & 63) != (heard.extra & 63))
            {
                if (thing.model != null)
                    Object.Destroy(thing.model);
                thing.model = null;
            }
            if (thing.hand != heard.hand)
                thing.track = default;
            (thing.kind, thing.hand, thing.extra, thing.position, thing.rotation, thing.size, thing.seenAt) = (heard.kind, heard.hand, heard.extra, heard.position, heard.rotation, heard.size, Time.unscaledTime);
            thing.track.Push(heard.position, heard.rotation);
        }

        #endregion
    }
}
