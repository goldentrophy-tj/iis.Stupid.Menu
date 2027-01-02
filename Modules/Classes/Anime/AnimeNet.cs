/*
 * ii's Stupid Menu  Modules/Classes/Anime/AnimeNet.cs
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

using iiMenu.Modules.Classes.Pets;
using iiMenu.Modules.Classes.Props;
using iiMenu.Modules.Classes.Toys;
using ExitGames.Client.Photon;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Categories;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Anime
{
    /// <summary>Small things of the anime mods that others see and hear too. They are sent as numbers, so only add new ones at the end.</summary>
    public enum AnimeSight : byte { Throw, Stretch, Punch, Launch, Snap, Write, Heartbeat, HeartAttack }

    /// <summary>
    /// Shows anime mods and pets to everyone in the room who has an anime mod of this menu on, and lets them pet and carry each other's pets.
    /// Only looks and sounds are shared here. A pet is always run by its owner, and whoever carries it only streams where it is.
    /// </summary>
    public static class AnimeNet
    {
        private const string Command = "anime", User = "AnimeNet";
        private const byte Version = 1;
        private const int LargestPacket = 1024, MostPackets = 60, MostThings = 16, MostPets = 6, MostEffects = 24, MostMoments = 8, MostSights = 10, NoTouch = -128, MostWaiting = 12;
        private const float SendInterval = 0.1f, Blend = 0.125f, Quiet = 1f, Silence = 3.5f, SeenFrom = 40f, BigSeenFrom = 200f, LoanSeconds = 60f, LoanSilence = 1.5f, Reach = 4f, WorldStays = 6f, MostMessages = 400f;

        // Every packet is the version, one of these, and what belongs to it. Unknown ones are skipped, so only add new ones at the end
        private enum Part : byte { Hello = 1, Bye, State, Gone, Moment, Sight, Say, Blast, Stroke, Ask, Grant, Carry, Release, End, Bundle }
        private enum Stick : byte { None, Body, Hands, Left, Right }

        private struct Track
        {
            private Vector3 at, to;
            private Quaternion turn, turnTo;
            private float left;

            public Vector3 Goal => to;

            public void Push(Vector3 from, Quaternion turnFrom, Vector3 position, Quaternion rotation, float gap = 0f) =>
                (at, turn, to, turnTo, left) = (from, turnFrom, position, rotation, gap < 0.9f ? Mathf.Max(Blend, gap * 1.25f) : Blend);

            // Even steps over a bit more than one packet, so the legs see one speed and not ten bursts a second
            public void Now(float delta, out Vector3 position, out Quaternion rotation)
            {
                float along = left <= delta ? 1f : delta / left;
                left -= delta;
                position = at = Vector3.Lerp(at, to, along);
                rotation = turn = Quaternion.Slerp(turn, turnTo, along);
            }
        }

        private sealed class Remote
        {
            public Peer peer;
            public ushort id;
            public AnimeKind kind;
            public AnimeThing thing;
            public Track track;
            public Color tint;
            public Vector3 looseWay, offset;
            public Stick stick;
            public float size, seenAt, away, looseUntil, puffAt;
            public byte jump, spot;
            public bool naps, open, near, stuck, grows;
            public bool IsPet => petKinds[(byte)kind];
        }

        private sealed class Peer
        {
            public int actor;
            public VRRig rig;
            /// <summary>On is that they told you they are here, and told is that you told them.</summary>
            public bool on, told, friend;
            /// <summary>What they said with their hello, and what you said with yours. Old versions say nothing.</summary>
            public byte hello, toldHello;
            public readonly List<Remote> things = new List<Remote>();
            public int packets, moments, sights, made;
            public float heardAt = -99f, countAt, petAt = -99f, askAt = -99f, goneAt = -99f, bigAt = -99f, blastAt = -99f, domainAt = -99f;
            public ushort gone, domain;
        }

        private sealed class Sent
        {
            public AnimeThing thing;
            public ushort id;
            public Vector3 position, last;
            public Quaternion rotation;
            public float size, quietAt;
            public Color32 tint;
            public byte flags, jump, sentJump, spot;
            public sbyte touch;
        }

        private sealed class Loan
        {
            public int actor;
            public AnimeThing thing;
            public Track track;
            public float since, heardAt;
            public bool moved;
        }

        /// <summary>A pet of someone else in your hands. Mode is 0 for both hands around it, 1 for the left hand and 2 for the right.</summary>
        private sealed class Grabbed
        {
            public Remote pet;
            public int mode;
            public bool granted, handle;
            public float askedAt, sendAt, facing, grip;
            public Vector3 hold, swing;
            public Quaternion turn, wrist;
        }

        private sealed class Waiting
        {
            public Part part;
            public int to;
            public byte[] packet;
            public bool certain;
            public float at;
        }

        public static bool FriendsOnly, Sharing = true;

        private static readonly string[] mods =
        {
            "Aura", "Attack", "SpiritBomb", "InstantTransmission", "Domain", "Purple", "BlackFlash", "Slashes", "Ninja", "Rubber", "Haki", "Explosion", "DeathNote", "ShinigamiEyes", "Pixiu", "Menacing", "Water", "Pet Fetch"
        };
        private static readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>();
        private static readonly List<Sent> sent = new List<Sent>();
        private static readonly List<Remote> ranked = new List<Remote>();
        private static readonly List<int> leaving = new List<int>(), greet = new List<int>(), bye = new List<int>();
        private static readonly List<Waiting> waiting = new List<Waiting>();
        private static readonly MemoryStream buffer = new MemoryStream();
        private static readonly BinaryWriter writer = new BinaryWriter(buffer);
        private static readonly Categories.Anime.Swing[] hands = { new Categories.Anime.Swing(true), new Categories.Anime.Swing(false) };
        private static readonly bool[] grips = new bool[2], petKinds = PetKinds();
        private static int[] targets = Array.Empty<int>();
        private static string room = "";
        private static float tickAt, rankAt, sendAt, onUntil, wideUntil, touchedAt = -99f, strokeAt, buzzAt, strangerBigAt, worldUntil;
        private static bool on, wide, greeted, worldUsed, resend, watching, playing, bundles, spoke;
        private static sbyte touch;
        private static Loan loan;
        private static Grabbed grabbed;

        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;

        /// <summary>True while someone else carries your pet.</summary>
        public static bool Lent => loan != null;

        private static bool[] PetKinds()
        {
            bool[] made = new bool[256];
            foreach (AnimeKind kind in Categories.Anime.petKinds)
                made[(byte)kind] = true;
            return made;
        }

        private static bool Active(Peer peer) => on && peer.on && peer.told && (wide || peer.friend);

        /// <summary>Friends also send their anime mods with the other toys, for old versions of the menu. Those are not shown twice.</summary>
        public static bool Shows(int actor) => peers.TryGetValue(actor, out Peer peer) && Active(peer);

        // A hello says that bundles are understood, and whether that player has an anime mod on or only answers a friend
        private const byte Bundles = 1, Lively = 2;
        private static byte HelloByte => (byte)(Bundles | (Time.unscaledTime < wideUntil ? Lively : 0));

        /// <summary>How long to wait between packets. Everything of anime and pets shares ten a second, and less in a room where many send.</summary>
        public static float Pace
        {
            get
            {
                int senders = 1;
                foreach (Peer peer in peers.Values)
                    if (Time.unscaledTime < peer.heardAt + 2f)
                        senders++;
                return Mathf.Max(SendInterval, senders * (1 + targets.Length) / MostMessages) * (1 + (ToyNet.CarriesAnime ? 1 : 0) + PetFetch.Streams);
            }
        }

        /// <summary>True when all of these get your anime mods from here, so they are not sent with the other toys too.</summary>
        public static bool Covers(int[] actors)
        {
            foreach (int actor in actors)
                if (!peers.TryGetValue(actor, out Peer peer) || !Active(peer) || (peer.hello & Bundles) == 0)
                    return false;
            return true;
        }

        private static bool OfPets(AnimeMoment moment) => moment == AnimeMoment.Love || moment >= AnimeMoment.CoreHello && moment <= AnimeMoment.CoreThrown;

        #region Finding each other

        /// <summary>Shows the anime mods of others without having one on yourself.</summary>
        public static void Watch(bool watch)
        {
            watching = watch;
            if (!watch)
                onUntil = wideUntil = 0f;
        }

        public static void Update()
        {
            Enter();
            bool can = ToyNet.Enabled && InRoom && ToyPlayer.Ready;
            float now = Time.unscaledTime;
            playing = Uses();
            if (can && (playing || watching))
                onUntil = wideUntil = now + 2f;
            // A friend with an anime mod on gets an answer, so they do not send everything twice. It only shows with an anime mod or Network Anime on
            if (can && (ToyWorld.Uses(ToyNet.User) || FriendPlays()))
                onUntil = now + 2f;
            bool wasOn = on, wasWide = wide;
            on = can && now < onUntil;
            wide = on && !FriendsOnly && now < wideUntil;
            if (InRoom && (now > tickAt || on != wasOn || wide != wasWide))
            {
                tickAt = now + 1f;
                if (on || peers.Count > 0)
                    Meet();
            }
            if (!on)
            {
                LeaveWorld();
                return;
            }

            WatchJumps();
            KeepLoan();
            Show();
            if (now < sendAt)
                return;
            SendTick();
            sendAt = Mathf.Max(sendAt, now + Pace);
        }

        private static bool FriendPlays()
        {
            foreach (Peer peer in peers.Values)
                if (peer.friend && peer.on && (peer.hello & Lively) != 0)
                    return true;
            return false;
        }

        private static bool Uses()
        {
            foreach (string mod in mods)
                if (ToyWorld.Uses(mod))
                    return true;
            return false;
        }

        private static void Enter()
        {
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now == room)
                return;
            room = now;
            EndLoan(Vector3.zero, false);
            foreach (Peer peer in peers.Values)
                Forget(peer);
            peers.Clear();
            sent.Clear();
            waiting.Clear();
            targets = Array.Empty<int>();
            on = wide = greeted = false;
            tickAt = 0f;
        }

        // Everyone gets one hello when your first anime mod is turned on in a room. After that only people who said hello themselves hear from you
        private static void Meet()
        {
            leaving.Clear();
            foreach (Peer peer in peers.Values)
            {
                Player player = PhotonNetwork.CurrentRoom.GetPlayer(peer.actor);
                if (player == null)
                {
                    leaving.Add(peer.actor);
                    continue;
                }
                peer.friend = Friends.IsPlayerFriend(player);
                peer.rig = Players.GetVRRigFromPlayer(player);
            }
            foreach (int actor in leaving)
            {
                if (loan?.actor == actor)
                    EndLoan(Vector3.zero, false);
                Forget(peers[actor]);
                peers.Remove(actor);
            }

            if (on)
                foreach (int actor in Friends.GetAllNetworkActorNumbers())
                    if (!peers.ContainsKey(actor))
                        peers[actor] = new Peer { actor = actor, friend = true };
            byte hello = HelloByte;
            greet.Clear();
            bye.Clear();
            if (wide && !greeted)
            {
                greeted = true;
                Begin(Part.Hello);
                writer.Write(hello);
                Raise(new RaiseEventOptions { Receivers = ReceiverGroup.Others }, true);
                foreach (Peer peer in peers.Values)
                    (peer.told, peer.toldHello) = (true, hello);
            }

            int count = 0;
            foreach (Peer peer in peers.Values)
            {
                bool want = on && (wide || peer.friend);
                if (want != peer.told || want && hello != peer.toldHello)
                {
                    peer.told = want;
                    peer.toldHello = hello;
                    (want ? greet : bye).Add(peer.actor);
                    resend = true;
                }
                if (Active(peer))
                {
                    count++;
                    continue;
                }
                if (loan?.actor == peer.actor)
                    EndLoan(Vector3.zero, false);
                Forget(peer);
            }

            targets = count == 0 ? Array.Empty<int>() : new int[count];
            bundles = true;
            foreach (Peer peer in peers.Values)
                if (Active(peer))
                {
                    targets[--count] = peer.actor;
                    bundles &= (peer.hello & Bundles) != 0;
                }

            Greet(greet, Part.Hello);
            Greet(bye, Part.Bye);
        }

        private static void Greet(List<int> actors, Part part)
        {
            if (actors.Count == 0)
                return;
            Begin(part);
            if (part == Part.Hello)
                writer.Write(HelloByte);
            Raise(new RaiseEventOptions { TargetActors = actors.ToArray() }, true);
        }

        private static void Forget(Peer peer)
        {
            foreach (Remote remote in peer.things)
                Drop(remote);
            peer.things.Clear();
            LeaveWorld();
        }

        private static void Drop(Remote remote)
        {
            if (grabbed?.pet == remote)
                grabbed = null;
            AnimeFx.Remove(ref remote.thing);
        }

        private static void World()
        {
            worldUsed = true;
            worldUntil = Time.unscaledTime + WorldStays;
            ToyWorld.Use(User);
        }

        private static void LeaveWorld()
        {
            if (!worldUsed || on && (ExplosionFx.Busy || Time.unscaledTime < worldUntil))
                return;
            foreach (Peer peer in peers.Values)
                foreach (Remote remote in peer.things)
                    if (remote.thing != null)
                        return;
            worldUsed = false;
            ToyWorld.Drop(User);
        }

        #endregion

        #region Sending

        private static void Begin(Part part)
        {
            buffer.SetLength(0);
            writer.Write(Version);
            writer.Write((byte)part);
        }

        private static void Raise(RaiseEventOptions options, bool certain, byte[] packet = null)
        {
            sendAt = Mathf.Max(sendAt, Time.unscaledTime) + SendInterval;
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, packet ?? buffer.ToArray() }, options, certain ? SendOptions.SendReliable : SendOptions.SendUnreliable);
        }

        private static void SendAll(bool certain) => Send(0, certain);

        /// <summary>Waits for the next packet, and goes to everyone when the target is 0.</summary>
        private static void Send(int target, bool certain)
        {
            Part part = (Part)buffer.GetBuffer()[1];
            if (targets.Length == 0)
                return;
            // Only the newest place of a carried pet counts
            if (part == Part.Carry || part == Part.Stroke)
                waiting.RemoveAll(one => one.part == part && one.to == target);
            waiting.Add(new Waiting { part = part, to = target, packet = buffer.ToArray(), certain = certain, at = Time.unscaledTime });
            if (waiting.Count <= MostWaiting)
                return;
            int least = 0;
            for (int i = 1; i < waiting.Count; i++)
                if (Weight(waiting[i].part) < Weight(waiting[least].part))
                    least = i;
            waiting.RemoveAt(least);
        }

        private static int Weight(Part part)
        {
            switch (part)
            {
                case Part.Stroke:
                    return 0;
                case Part.Sight:
                    return 1;
                case Part.Say:
                    return 2;
                case Part.Moment:
                case Part.Blast:
                case Part.Carry:
                    return 3;
                default:
                    return 4;
            }
        }

        private static bool Directed(Part part) => part >= Part.Stroke && part <= Part.End;

        // One packet with everything. While someone with an old version listens, the things that happen once take turns with the state
        private static void SendTick()
        {
            DropGone();
            waiting.RemoveAll(one => Weight(one.part) < 4 && Time.unscaledTime > one.at + 1f);
            if (targets.Length == 0)
            {
                waiting.Clear();
                return;
            }
            RaiseEventOptions options = new RaiseEventOptions { TargetActors = targets };
            if (!bundles)
            {
                spoke = !spoke && waiting.Count > 0;
                if (spoke)
                {
                    Waiting one = waiting[0];
                    waiting.RemoveAt(0);
                    if (one.to != 0)
                        options.TargetActors = new[] { one.to };
                    Raise(options, one.certain, one.packet);
                    return;
                }
                Begin(Part.State);
                WriteThings();
                if (buffer.Length > 2)
                    Raise(options, false);
                return;
            }

            bool certain = false;
            Begin(Part.Bundle);
            foreach (Waiting one in waiting)
            {
                bool directed = Directed(one.part);
                writer.Write((byte)(one.packet.Length - 2 + (directed ? 4 : 0)));
                writer.Write((byte)one.part);
                if (directed)
                    writer.Write(one.to);
                writer.Write(one.packet, 2, one.packet.Length - 2);
                certain |= one.certain;
            }
            waiting.Clear();
            writer.Write((byte)0);
            long head = buffer.Length;
            WriteThings();
            if (buffer.Length > head || head > 3)
                Raise(options, certain);
        }

        private static void Pose(Vector3 position, Quaternion rotation)
        {
            ToyNet.Write(writer, position);
            ToyNet.Write(writer, rotation);
        }

        /// <summary>Call when your own pet is rubbed, so the others see it lean into the hand.</summary>
        public static void Touched(AnimeThing pet, Vector3 hand)
        {
            touch = Side(pet, hand);
            touchedAt = Time.unscaledTime;
        }

        private static sbyte Side(AnimeThing pet, Vector3 hand) =>
            (sbyte)Mathf.Clamp(Vector3.Dot(hand - pet.Position, pet.Rotation * Vector3.right) / Mathf.Max(pet.Size, 0.01f) * 1000f, -100f, 100f);

        private static Vector3 HandOf(AnimeThing pet, sbyte side) => pet.Position + pet.Rotation * new Vector3(Mathf.Clamp(side, -100, 100) * 0.001f, 0.2f, 0f) * pet.Size;

        public static void Moment(AnimeMoment moment, Vector3 position, Quaternion rotation, float size)
        {
            if (!on || targets.Length == 0)
                return;
            Begin(Part.Moment);
            writer.Write((byte)moment);
            Pose(position, rotation);
            ToyNet.Small(writer, size);
            SendAll(true);
        }

        /// <summary>Shows one of the small things here and for everyone else.</summary>
        public static void Share(AnimeSight sight, Vector3 position, Vector3 way = default, float size = 1f)
        {
            See(sight, position, way, size, SharedSounds.Anime);
            if (!on || targets.Length == 0)
                return;
            Begin(Part.Sight);
            writer.Write((byte)sight);
            ToyNet.Write(writer, position);
            ToyNet.SmallVector(writer, way);
            ToyNet.Small(writer, size);
            SendAll(true);
        }

        /// <summary>One of the lines of Anime.Spoken over your head.</summary>
        public static void Say(int line)
        {
            if (!on || targets.Length == 0)
                return;
            Begin(Part.Say);
            writer.Write((byte)line);
            SendAll(true);
        }

        /// <summary>What an explosion looks like. Friends already get it with the other toys.</summary>
        public static void Blast(Vector3 position, float radius, bool big)
        {
            if (!on || targets.Length == 0)
                return;
            Begin(Part.Blast);
            ToyNet.Write(writer, position);
            ToyNet.Small(writer, radius);
            writer.Write(big);
            SendAll(true);
        }

        // A portal or a call back to you is not walked, so the others must not slide it there either
        private static void WatchJumps()
        {
            foreach (Sent one in sent)
            {
                if ((one.thing.Position - one.last).magnitude > Mathf.Max(1.2f * Mathf.Max(1f, one.thing.Size), 60f * Time.deltaTime))
                    one.jump++;
                one.last = one.thing.Position;
            }
        }

        private static void DropGone()
        {
            for (int i = sent.Count - 1; i >= 0; i--)
            {
                bool still = false;
                for (int own = 0; own < AnimeFx.Own.Count; own++)
                    still |= AnimeFx.Own[own] == sent[i].thing;
                if (still)
                    continue;
                if (targets.Length > 0)
                {
                    Begin(Part.Gone);
                    writer.Write(sent[i].id);
                    SendAll(true);
                }
                sent.RemoveAt(i);
            }
        }

        // What an eye would not see is left for the packet that goes out every second anyway
        private static bool Still(Sent one, AnimeThing thing, Color32 tint) =>
            (one.position - thing.Position).sqrMagnitude < 0.0001f * thing.Size * thing.Size && Mathf.Abs(Quaternion.Dot(one.rotation, thing.Rotation)) > 0.99996f && Mathf.Abs(one.size - thing.Size) <= 0.01f * thing.Size
            && Mathf.Abs(one.tint.r - tint.r) + Mathf.Abs(one.tint.g - tint.g) + Mathf.Abs(one.tint.b - tint.b) < 24;

        private static void WriteThings()
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < AnimeFx.Own.Count; i++)
            {
                AnimeThing thing = AnimeFx.Own[i];
                if (!thing.Alive)
                    continue;
                Sent one = null;
                foreach (Sent known in sent)
                    if (known.thing == thing)
                        one = known;
                if (one == null)
                {
                    if (sent.Count >= MostThings)
                        continue;
                    sent.Add(one = new Sent { thing = thing, id = thing.Id, last = thing.Position });
                }
                bool pet = petKinds[(byte)thing.Kind];
                byte spot = (byte)(pet ? PetPerch.Spot : 0);
                Color32 tint = pet ? (Color32)Categories.Anime.PetTint : default;
                byte flags = (byte)(pet ? (Categories.Anime.PetNaps ? 1 : 0) | (Sharing ? 2 : 0) : 0);
                sbyte side = pet && now < touchedAt + 0.2f ? touch : (sbyte)NoTouch;
                if (!resend && now < one.quietAt && one.spot == spot && one.flags == flags && one.touch == side && one.jump == one.sentJump && Still(one, thing, tint))
                    continue;
                (one.position, one.rotation, one.size, one.tint, one.flags, one.touch, one.spot, one.sentJump, one.quietAt) = (thing.Position, thing.Rotation, thing.Size, tint, flags, side, spot, one.jump, now + Quiet);
                Record(one, pet);
            }
            resend = false;
        }

        private static void Record(Sent one, bool pet)
        {
            long start = buffer.Position;
            // How long the rest is, so a later version can put more behind it
            writer.Write((byte)0);
            writer.Write(one.id);
            writer.Write((byte)one.thing.Kind);
            Pose(one.position, one.rotation);
            ToyNet.Small(writer, one.size);
            writer.Write(one.jump);
            if (pet)
            {
                writer.Write(one.flags);
                writer.Write(one.tint.r);
                writer.Write(one.tint.g);
                writer.Write(one.tint.b);
                writer.Write(one.touch);
                writer.Write(one.spot);
            }
            buffer.GetBuffer()[start] = (byte)(buffer.Position - start - 1);
        }

        #endregion

        #region Receiving

        public static void Receive(EventData data)
        {
            if (data.Code != Friends.FriendByte || !InRoom || !(data.CustomData is object[] args) || args.Length < 2 || !(args[0] is string command) || command != Command || !(args[1] is byte[] packet))
                return;
            int sender = data.Sender;
            if (packet.Length < 2 || packet.Length > LargestPacket || packet[0] != Version || sender == PhotonNetwork.LocalPlayer.ActorNumber)
                return;
            Player player = PhotonNetwork.CurrentRoom.GetPlayer(sender);
            if (player == null)
                return;
            Enter();

            Part part = (Part)packet[1];
            if (!peers.TryGetValue(sender, out Peer peer))
            {
                if (part != Part.Hello)
                    return;
                peers[sender] = peer = new Peer { actor = sender, friend = Friends.IsPlayerFriend(player), rig = Players.GetVRRigFromPlayer(player) };
            }
            // Never dropped by a flood, since they only set one flag
            if (part == Part.Hello || part == Part.Bye)
            {
                peer.hello = part == Part.Hello && packet.Length > 2 ? packet[2] : (byte)0;
                if (peer.on == (part == Part.Hello))
                    return;
                peer.on = !peer.on;
                resend = true;
                // Many can say hello at once, and they get one answer together
                tickAt = Mathf.Min(tickAt, Time.unscaledTime + 0.2f);
                return;
            }
            if (Time.unscaledTime > peer.countAt + 1f)
            {
                peer.countAt = Time.unscaledTime;
                peer.packets = peer.moments = peer.sights = peer.made = 0;
            }
            if (++peer.packets > MostPackets || !Active(peer) || !playing && !watching)
                return;

            peer.heardAt = Time.unscaledTime;
            try
            {
                using (MemoryStream stream = new MemoryStream(packet, 2, packet.Length - 2, false))
                using (BinaryReader reader = new BinaryReader(stream))
                    Read(peer, part, reader);
            }
            catch (Exception e)
            {
                if (Logs.ShouldLogRepeated("anime-packet", out int times))
                    Logs.LogError($"Bad anime packet (x{times}): {e.Message}");
            }
        }

        private static void Read(Peer peer, Part part, BinaryReader reader)
        {
            switch (part)
            {
                case Part.State:
                    ReadThings(peer, reader);
                    return;
                case Part.Bundle:
                    ReadBundle(peer, reader);
                    return;
                case Part.Moment:
                    ReadMoment(peer, reader);
                    return;
                case Part.Sight:
                    AnimeSight sight = (AnimeSight)reader.ReadByte();
                    Vector3 at = ToyNet.ReadPoint(reader), way = Vector3.ClampMagnitude(ToyNet.ReadSmall(reader), 1f);
                    float large = ToyNet.ReadNumber(reader, 0.05f, 6f);
                    if (++peer.sights > MostSights || !Near(peer, at, 150f))
                        return;
                    World();
                    See(sight, at, way, large, null);
                    return;
                case Part.Say:
                    int line = reader.ReadByte();
                    if (line >= Categories.Anime.Spoken.Length || ++peer.sights > MostSights || peer.rig == null)
                        return;
                    World();
                    Color color = line < 3 ? new Color(1f, 0.55f, 0.25f) : line == 3 ? new Color(1f, 0.3f, 0.1f) : Color.white;
                    ToyWorld.Say(peer.rig.headMesh.transform.position + Vector3.up * (0.6f * Mathf.Clamp(peer.rig.scaleFactor, 0.05f, 6f)), Categories.Anime.Spoken[line], color, line == 3 ? 1.6f : 1f);
                    return;
                case Part.Blast:
                    ReadBlast(peer, reader);
                    return;
                default:
                    ReadPet(peer, part, reader);
                    return;
            }
        }

        private static void ReadThings(Peer peer, BinaryReader reader)
        {
            System.IO.Stream stream = reader.BaseStream;
            while (stream.Position < stream.Length)
            {
                int length = reader.ReadByte();
                long next = stream.Position + length;
                if (length < 26 || next > stream.Length)
                    return;
                ReadThing(peer, reader, length);
                stream.Position = next;
            }
        }

        private static void ReadBundle(Peer peer, BinaryReader reader)
        {
            System.IO.Stream stream = reader.BaseStream;
            for (int count = 0, length = reader.ReadByte(); length != 0; length = reader.ReadByte())
            {
                Part part = (Part)reader.ReadByte();
                long next = stream.Position + length;
                if (++count > MostWaiting || next > stream.Length)
                    return;
                bool mine = !Directed(part) || reader.ReadInt32() == PhotonNetwork.LocalPlayer.ActorNumber;
                if (mine && part > Part.State && part < Part.Bundle)
                    Read(peer, part, reader);
                stream.Position = next;
            }
            ReadThings(peer, reader);
        }

        // Only what it looks like. It never pushes you, and nothing of yours gets hit
        private static void ReadBlast(Peer peer, BinaryReader reader)
        {
            Vector3 center = ToyNet.ReadPoint(reader);
            float radius = ToyNet.ReadNumber(reader, 0.5f, 10f);
            bool big = reader.ReadBoolean();
            if (peer.friend || Time.unscaledTime < peer.blastAt || !Near(peer, center, BigSeenFrom))
                return;
            peer.blastAt = Time.unscaledTime + 0.4f;
            World();
            if (!ExplosionFx.Covers(center))
                ToyWorld.Flames(center, radius, big && BigFrom(peer, 2f), null);
        }

        /// <summary>Shaking the screen and filling the view is fine from a friend, but a stranger only gets to do it now and then.</summary>
        private static bool BigFrom(Peer peer, float seconds)
        {
            float now = Time.unscaledTime;
            if (peer.friend)
                return true;
            if (now < peer.bigAt || now < strangerBigAt)
                return false;
            peer.bigAt = now + seconds;
            strangerBigAt = now + 0.7f;
            return true;
        }

        private static bool Near(Peer peer, Vector3 position, float reach) =>
            peer.rig != null && (peer.rig.transform.position - position).magnitude < reach * Mathf.Clamp(peer.rig.scaleFactor, 1f, 6f);

        private static Remote Find(Peer peer, ushort id)
        {
            foreach (Remote remote in peer.things)
                if (remote.id == id)
                    return remote;
            return null;
        }

        private static void ReadThing(Peer peer, BinaryReader reader, int length)
        {
            ushort id = reader.ReadUInt16();
            byte code = reader.ReadByte();
            AnimeKind kind = (AnimeKind)code;
            Vector3 position = ToyNet.ReadPoint(reader);
            Quaternion rotation = ToyNet.ReadRotation(reader);
            float size = ToyNet.ReadNumber(reader, 0f, kind == AnimeKind.Rubber ? 60f : 6f), now = Time.unscaledTime;
            byte jump = reader.ReadByte();
            bool pet = petKinds[code];
            if (!Enum.IsDefined(typeof(AnimeKind), kind) || pet && length < 31 || id == peer.gone && now < peer.goneAt + 5f)
                return;
            if (kind == AnimeKind.Circles)
            {
                size = Mathf.Min(size, 1f);
                rotation = ExplosionFx.Pack(Mathf.Clamp(ExplosionFx.Unpack(rotation), 0.05f, 6f));
            }
            bool domain = AnimeFx.IsDomain(kind);
            if (domain)
                size = 1f;

            Remote remote = Find(peer, id);
            if (remote == null)
            {
                for (int i = peer.things.Count - 1; i >= 0; i--)
                    if (pet && peer.things[i].IsPet || domain && AnimeFx.IsDomain(peer.things[i].kind))
                    {
                        Drop(peer.things[i]);
                        peer.things.RemoveAt(i);
                    }
                // A domain takes the map away, so a stranger can't open one after another or far from where they are
                if (peer.things.Count >= MostThings || ++peer.made > 20 || domain && !peer.friend && (now < peer.domainAt && id != peer.domain || !Near(peer, position, 50f)))
                    return;
                if (domain)
                    (peer.domain, peer.domainAt) = (id, now + 6f);
                peer.things.Add(remote = new Remote { peer = peer, id = id, kind = kind, jump = jump, size = size });
                remote.track.Push(position, rotation, position, rotation);
                remote.stick = StickOf(peer, kind, position, rotation, size);
                rankAt = 0f;
            }
            else if (remote.kind != kind)
                return;

            bool shown = remote.near && remote.thing != null && remote.thing.Alive && remote.jump == jump && (position - remote.thing.Position).sqrMagnitude < 900f;
            remote.track.Push(shown ? remote.thing.Position : position, shown ? remote.thing.Rotation : rotation, position, rotation, now - remote.seenAt);
            remote.grows = size > remote.size;
            remote.size = size;
            remote.jump = jump;
            remote.seenAt = now;
            Learn(remote, position - Grown(kind, rotation, size));
            if (!pet)
                return;

            byte flags = reader.ReadByte();
            remote.naps = (flags & 1) != 0;
            remote.open = (flags & 2) != 0;
            remote.tint = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), 255);
            sbyte side = reader.ReadSByte();
            if (side != NoTouch && shown)
                remote.thing.Pet?.Touch(HandOf(remote.thing, side));
            byte spot = length > 31 ? reader.ReadByte() : (byte)0;
            remote.spot = spot > 3 ? (byte)0 : spot;
        }

        private static void ReadMoment(Peer peer, BinaryReader reader)
        {
            AnimeMoment moment = (AnimeMoment)reader.ReadByte();
            Vector3 position = ToyNet.ReadPoint(reader);
            Quaternion rotation = ToyNet.ReadRotation(reader);
            float size = ToyNet.ReadNumber(reader, 0.05f, moment == AnimeMoment.Haki ? 12f : 6f);
            if (!Enum.IsDefined(typeof(AnimeMoment), moment) || ++peer.moments > MostMoments)
                return;

            if (OfPets(moment))
            {
                // Only next to one of their own pets, so nobody can fill the room with hearts
                foreach (Remote remote in peer.things)
                    if (remote.IsPet && remote.near && remote.thing != null && remote.thing.Alive && (position - remote.track.Goal).magnitude < 4f * Mathf.Max(1f, size))
                    {
                        AnimeFx.Play(moment, position + remote.thing.Position - remote.track.Goal, rotation, size, true);
                        return;
                    }
                return;
            }

            if (!Near(peer, position, BigSeenFrom))
                return;
            switch (moment)
            {
                case AnimeMoment.Explosion:
                    size = Mathf.Min(size, 1f);
                    rotation = ExplosionFx.Pack(Mathf.Clamp(ExplosionFx.Unpack(rotation), 0.05f, peer.friend ? 6f : 3f));
                    if (!BigFrom(peer, 4f))
                        return;
                    break;
                case AnimeMoment.Haki:
                    if (!peer.friend && !Near(peer, position, Reach) || !BigFrom(peer, 1.8f))
                        return;
                    break;
                case AnimeMoment.DomainOpen:
                    if (!BigFrom(peer, 1.2f))
                        return;
                    break;
            }
            World();
            AnimeFx.Play(moment, position, rotation, size, true);
        }

        private static void See(AnimeSight sight, Vector3 position, Vector3 way, float size, string share)
        {
            switch (sight)
            {
                case AnimeSight.Throw:
                    ToyWorld.Play("launcher", position, 1f, 0.5f, share: share);
                    return;
                case AnimeSight.Stretch:
                    ToyWorld.Play("stretch", position, 0.8f, 1f, share: share);
                    for (int line = 0; line < 9; line++)
                    {
                        Vector3 start = position + Random.insideUnitSphere * (0.28f * size);
                        ToyWorld.Trace(start, start + way * (Random.Range(1.5f, 4f) * size), new Color(1f, 1f, 1f, 0.6f), 0.01f, 0.22f);
                    }
                    return;
                case AnimeSight.Punch:
                    ToyWorld.Play("thud", position, 1f, 0.8f, share: share);
                    ToyWorld.Sparks(position, -way, new Color(0.85f, 0.8f, 0.7f), 12, 4f);
                    ToyWorld.Shake(position, 0.5f, 12f);
                    return;
                case AnimeSight.Launch:
                    ToyWorld.Play("twang", position, 1f, 0.6f, share: share);
                    return;
                case AnimeSight.Snap:
                    ToyWorld.Play("twang", position, 0.6f, 1.2f, share: share);
                    ToyWorld.Puff(position, Vector3.up * 0.3f, new Color(0.95f, 0.95f, 0.95f, 0.5f), 0.22f * size, 0.4f);
                    return;
                case AnimeSight.Write:
                    ToyWorld.Play("scribble", position, 0.5f, 1f, share: share);
                    return;
                case AnimeSight.Heartbeat:
                    ToyWorld.Play("heartbeat", position, 0.8f, 1f, share: share);
                    return;
                case AnimeSight.HeartAttack:
                    ToyWorld.Say(position, "Heart attack", new Color(0.8f, 0.05f, 0.05f), 1.2f);
                    return;
            }
        }

        private static void ReadPet(Peer peer, Part part, BinaryReader reader)
        {
            ushort id = reader.ReadUInt16();
            AnimeThing own = Categories.Anime.OwnPet;
            bool mine = own != null && own.Alive && own.Id == id, carries = mine && loan != null && loan.actor == peer.actor && loan.thing == own;
            switch (part)
            {
                case Part.Gone:
                    Remote lost = Find(peer, id);
                    peer.gone = id;
                    peer.goneAt = Time.unscaledTime;
                    if (lost == null)
                        return;
                    Drop(lost);
                    peer.things.Remove(lost);
                    return;
                case Part.Stroke:
                    sbyte side = reader.ReadSByte();
                    if (mine && Sharing && Near(peer, own.Position, Reach + own.Size))
                        Categories.Anime.PetStroked(HandOf(own, side));
                    return;
                case Part.Ask:
                    if (!mine || !Sharing || loan != null || Categories.Anime.PetBusy || Time.unscaledTime < peer.askAt || !Near(peer, own.Position, Reach + own.Size))
                        return;
                    peer.askAt = Time.unscaledTime + 0.5f;
                    loan = new Loan { actor = peer.actor, thing = own, since = Time.unscaledTime, heardAt = Time.unscaledTime };
                    loan.track.Push(own.Position, own.Rotation, own.Position, own.Rotation);
                    Categories.Anime.PetLent();
                    Begin(Part.Grant);
                    writer.Write(id);
                    Send(peer.actor, true);
                    return;
                case Part.Grant:
                    if (grabbed != null && grabbed.pet.peer == peer && grabbed.pet.id == id)
                        grabbed.granted = true;
                    else
                        LetGo(peer.actor, id, Vector3.zero);
                    return;
                case Part.Carry:
                    Vector3 position = ToyNet.ReadPoint(reader);
                    Quaternion rotation = ToyNet.ReadRotation(reader);
                    if (!carries || !Near(peer, position, Reach + own.Size))
                        return;
                    loan.heardAt = Time.unscaledTime;
                    loan.moved = true;
                    bool far = (position - own.Position).sqrMagnitude > 64f;
                    loan.track.Push(far ? position : own.Position, own.Rotation, position, rotation);
                    return;
                case Part.Release:
                    Vector3 way = ToyNet.ReadSmall(reader);
                    if (carries)
                        EndLoan(way, false);
                    return;
                case Part.End:
                    if (grabbed != null && grabbed.granted && grabbed.pet.peer == peer && grabbed.pet.id == id)
                        PutDown(Vector3.zero, false);
                    return;
            }
        }

        #endregion

        #region Lending your pet

        private static void KeepLoan()
        {
            float now = Time.unscaledTime;
            if (loan != null && (Categories.Anime.OwnPet != loan.thing || !loan.thing.Alive || !Sharing || now > loan.heardAt + LoanSilence || now > loan.since + LoanSeconds))
                EndLoan(Vector3.zero, true);
        }

        /// <summary>Puts your pet where the one who carries it holds it.</summary>
        public static void FollowHolder(AnimeThing pet, float size)
        {
            loan.track.Now(Time.deltaTime, out Vector3 position, out Quaternion rotation);
            pet.Set(position, rotation, size);
        }

        /// <summary>You grabbed your pet out of someone's hands.</summary>
        public static void TakeBack()
        {
            Loan last = loan;
            loan = null;
            TellEnd(last);
        }

        private static void TellEnd(Loan last)
        {
            if (!peers.ContainsKey(last.actor))
                return;
            Begin(Part.End);
            writer.Write(last.thing.Id);
            Send(last.actor, true);
        }

        private static void EndLoan(Vector3 way, bool tell)
        {
            if (loan == null)
                return;
            Loan last = loan;
            loan = null;
            if (tell)
                TellEnd(last);
            if (Categories.Anime.OwnPet != last.thing || !last.thing.Alive || !ToyWorld.Exists || !ToyPlayer.Ready)
                return;
            if (last.moved && !tell)
                last.thing.Set(last.track.Goal, last.thing.Rotation, last.thing.Size);
            Categories.Anime.PetLetGo(way);
        }

        #endregion

        #region Showing theirs

        // What they wear or hold is put where their gorilla is drawn here, so it does not trail behind them
        private static Stick StickOf(Peer peer, AnimeKind kind, Vector3 position, Quaternion rotation, float size)
        {
            switch (kind)
            {
                case AnimeKind.Eyes:
                case AnimeKind.Menacing:
                case AnimeKind.AuraBlue:
                case AnimeKind.AuraBeast:
                case AnimeKind.AuraGod:
                case AnimeKind.AuraGodBlue:
                case AnimeKind.AuraFour:
                    return Stick.Body;
                case AnimeKind.KameCharge:
                case AnimeKind.KameBeam:
                case AnimeKind.BlackCharge:
                case AnimeKind.BlackBeam:
                case AnimeKind.SpecialCharge:
                case AnimeKind.SpecialBeam:
                case AnimeKind.Purple:
                    return Stick.Hands;
                // The same balls fly once they are thrown, and then they are turned the way they go
                case AnimeKind.Blue when rotation != Quaternion.identity:
                case AnimeKind.Red when rotation != Quaternion.identity:
                    return Stick.None;
                case AnimeKind.Blue:
                case AnimeKind.Red:
                case AnimeKind.Rasengan:
                case AnimeKind.Chidori:
                case AnimeKind.Water:
                case AnimeKind.Rubber:
                case AnimeKind.Staff:
                case AnimeKind.Note:
                    Vector3 start = position - Grown(kind, rotation, size);
                    if (!ToyPlayer.RigHand(peer.rig, true, out Vector3 left, out _) || !ToyPlayer.RigHand(peer.rig, false, out Vector3 right, out _))
                        return Stick.None;
                    return (start - left).sqrMagnitude < (start - right).sqrMagnitude ? Stick.Left : Stick.Right;
                default:
                    return Stick.None;
            }
        }

        // A stretched arm is placed by its fist, and only the other end is at their hand
        private static Vector3 Grown(AnimeKind kind, Quaternion rotation, float size) => kind == AnimeKind.Rubber ? rotation * Vector3.forward * size : Vector3.zero;

        private static bool Anchor(Remote remote, out Vector3 at)
        {
            at = default;
            VRRig rig = remote.peer.rig;
            if (rig == null || remote.stick == Stick.None)
                return false;
            if (remote.stick == Stick.Body)
            {
                at = rig.headMesh.transform.position;
                return true;
            }
            if (remote.stick != Stick.Hands)
                return ToyPlayer.RigHand(rig, remote.stick == Stick.Left, out at, out _);
            if (!ToyPlayer.RigHand(rig, true, out Vector3 left, out _) || !ToyPlayer.RigHand(rig, false, out Vector3 right, out _))
                return false;
            at = (left + right) * 0.5f;
            return true;
        }

        private static void Learn(Remote remote, Vector3 position)
        {
            bool was = remote.stuck;
            // With their rig turned off the real place is somewhere else
            remote.stuck = Anchor(remote, out Vector3 at) && (position - at).magnitude < 1.5f * Mathf.Clamp(remote.peer.rig.scaleFactor, 0.2f, 6f);
            if (remote.stuck)
                remote.offset = was ? Vector3.Lerp(remote.offset, position - at, 0.35f) : position - at;
        }

        private static readonly Comparison<Remote> byDistance = (a, b) => a.away.CompareTo(b.away);

        private static float RangeOf(AnimeKind kind)
        {
            switch (kind)
            {
                case AnimeKind.KameBeam:
                case AnimeKind.BlackBeam:
                case AnimeKind.SpecialBeam:
                case AnimeKind.PurpleShot:
                case AnimeKind.SpiritBomb:
                case AnimeKind.Circles:
                case AnimeKind.Void:
                case AnimeKind.Shrine:
                case AnimeKind.Mahito:
                    return BigSeenFrom;
                default:
                    return SeenFrom;
            }
        }

        // Every pet is a lot of triangles, so only the closest few are drawn and moved
        private static void Rank()
        {
            ranked.Clear();
            foreach (Peer peer in peers.Values)
                for (int i = peer.things.Count - 1; i >= 0; i--)
                {
                    Remote remote = peer.things[i];
                    if (Time.unscaledTime > remote.seenAt + Silence)
                    {
                        Drop(remote);
                        peer.things.RemoveAt(i);
                        continue;
                    }
                    remote.away = grabbed?.pet == remote ? 0f : (remote.track.Goal - ToyPlayer.Head).magnitude / Mathf.Max(1f, remote.size) * (remote.near ? 0.8f : 1f);
                    ranked.Add(remote);
                }

            ranked.Sort(byDistance);
            int pets = 0, effects = 0;
            foreach (Remote remote in ranked)
            {
                // Those with a prop mod on already get the ball and the dot from PropNet
                bool twin = (remote.kind == AnimeKind.Ball || remote.kind == AnimeKind.Dot) && PropNet.Peers.ContainsKey(remote.peer.actor);
                bool near = !twin && remote.away < RangeOf(remote.kind) && (remote.IsPet ? pets++ < MostPets : remote.peer.friend || effects++ < MostEffects);
                bool made = remote.thing != null && remote.thing.Alive;
                if (near && !made)
                {
                    // A new model is a lot of work, so nobody gets to ask for many of them at once
                    near = !remote.IsPet || Time.unscaledTime > remote.peer.petAt + 0.4f;
                    if (near)
                        Make(remote);
                }
                else if (made && remote.near != near)
                {
                    if (remote.IsPet)
                        remote.thing.Shown = near;
                    else if (!near)
                        AnimeFx.Remove(ref remote.thing);
                }
                remote.near = near;
            }
            LeaveWorld();
        }

        private static void Make(Remote remote)
        {
            World();
            if (remote.IsPet)
            {
                remote.peer.petAt = Time.unscaledTime;
                ToyKit.Warm("purr", "click");
            }
            Place(remote, 0f, out Vector3 position, out Quaternion rotation, out float size);
            remote.thing = AnimeFx.Spawn(remote.kind, position, rotation, size, true);
        }

        private static void Place(Remote remote, float delta, out Vector3 position, out Quaternion rotation, out float size)
        {
            remote.track.Now(delta, out position, out rotation);
            size = remote.thing == null ? remote.size : Mathf.Lerp(remote.thing.Size, remote.size, 1f - Mathf.Exp(-14f * delta));
            if (!remote.stuck || !Anchor(remote, out Vector3 at))
                return;
            if (remote.kind == AnimeKind.Eyes)
                rotation = remote.peer.rig.headMesh.transform.rotation;
            position = at + remote.offset + Grown(remote.kind, rotation, size);
        }

        private static void Show()
        {
            if (Time.unscaledTime > rankAt)
            {
                rankAt = Time.unscaledTime + 0.5f;
                Rank();
            }
            if (ranked.Count == 0)
                return;

            hands[0].Track();
            hands[1].Track();
            Hold();
            for (int i = 0; i < ranked.Count; i++)
            {
                Remote remote = ranked[i];
                AnimeThing thing = remote.thing;
                if (!remote.near || thing == null || !thing.Alive)
                    continue;
                bool holding = grabbed != null && grabbed.pet == remote && grabbed.granted;
                if (!holding && Time.unscaledTime < remote.looseUntil)
                {
                    // Keeps falling here until the owner has heard that you let go
                    remote.looseWay += Physics.gravity * Time.deltaTime;
                    thing.Lead(thing.Position + remote.looseWay * Time.deltaTime, thing.Rotation, remote.size);
                    remote.track.Push(thing.Position, thing.Rotation, remote.track.Goal, thing.Rotation);
                }
                else if (!holding && remote.spot != 0 && remote.peer.rig != null)
                {
                    PetPerch.Put(thing, remote.peer.rig, remote.spot, Mathf.Lerp(thing.Size, remote.size, 1f - Mathf.Exp(-14f * Time.deltaTime)));
                    remote.track.Push(thing.Position, thing.Rotation, thing.Position, thing.Rotation);
                }
                else if (!holding)
                {
                    Place(remote, Time.deltaTime, out Vector3 position, out Quaternion rotation, out float size);
                    thing.Lead(position, rotation, size);
                }
                if (remote.kind == AnimeKind.SpiritBomb && remote.grows && Time.unscaledTime > remote.puffAt)
                {
                    remote.puffAt = Time.unscaledTime + 0.03f;
                    Vector3 from = thing.Position + Random.onUnitSphere * (thing.Size + 4f);
                    ToyWorld.Puff(from, (thing.Position - from) * 1.6f, new Color(0.6f, 0.9f, 1f, 0.9f), 0.18f, 0.6f);
                }
                if (thing.Pet == null)
                    continue;
                thing.Pet.Naps = remote.naps;
                thing.Pet.Paint(remote.tint);
                if (Touchable(remote) && grabbed?.pet != remote)
                    Rub(remote);
            }
        }

        #endregion

        #region Touching theirs

        // Only watching never takes your hands
        private static bool Touchable(Remote remote) => remote.open && (playing || remote.peer.friend);

        private static void Rub(Remote remote)
        {
            AnimeThing pet = remote.thing;
            float size = pet.Size, scale = ToyPlayer.Scale;
            Vector3 top = pet.Position + pet.Rotation * new Vector3(0f, 0.32f, 0.1f) * size, rump = pet.Position + pet.Rotation * new Vector3(0f, 0.17f, -0.13f) * size, back = top - rump;
            for (int i = 0; i < 2; i++)
            {
                ToyPlayer.Hand(i == 0, out Vector3 hand, out _);
                Vector3 fur = rump + back * Mathf.Clamp01(Vector3.Dot(hand - rump, back) / Mathf.Max(back.sqrMagnitude, 0.0001f));
                if (Vector3.Distance(hand, fur) > Mathf.Max(0.22f * size, 0.1f * scale) || hands[i].Speed < 0.12f)
                    continue;
                pet.Pet.Touch(hand);
                if (Time.unscaledTime > buzzAt)
                {
                    buzzAt = Time.unscaledTime + 0.04f;
                    ToyPlayer.Vibrate(i == 0, 0.15f, 0.05f);
                }
                if (Time.unscaledTime < strokeAt)
                    continue;
                strokeAt = Time.unscaledTime + 0.2f;
                Begin(Part.Stroke);
                writer.Write(remote.id);
                writer.Write(Side(pet, hand));
                Send(remote.peer.actor, false);
            }
        }

        private static void Hold()
        {
            bool left = ToyPlayer.Grip(true), right = ToyPlayer.Grip(false), pressedLeft = left && !grips[0], pressedRight = right && !grips[1];
            (grips[0], grips[1]) = (left, right);
            if (grabbed == null)
            {
                if ((pressedLeft || pressedRight) && !Categories.Anime.PetHeld)
                    Reachable(pressedLeft, pressedRight, left && right);
                return;
            }

            Remote remote = grabbed.pet;
            AnimeThing pet = remote.thing;
            float scale = ToyPlayer.Scale, size = remote.size, delta = Time.deltaTime;
            ToyPlayer.Hand(true, out Vector3 leftAt, out Quaternion leftTurn);
            ToyPlayer.Hand(false, out Vector3 rightAt, out Quaternion rightTurn);
            Vector3 between = rightAt - leftAt, moving = ToyPlayer.Velocity + (grabbed.mode == 0 ? (hands[0].Velocity + hands[1].Velocity) * 0.5f : hands[grabbed.mode - 1].Velocity);
            if (Categories.Anime.PetHeld || pet == null || !pet.Alive || (grabbed.mode == 1 ? !left : grabbed.mode == 2 ? !right : !left || !right || between.magnitude > 0.65f * Mathf.Max(scale, size)))
            {
                PutDown(Vector3.ClampMagnitude(moving, 6f * scale), true);
                return;
            }
            if (!grabbed.granted)
            {
                if (Time.unscaledTime > grabbed.askedAt + 1f)
                    grabbed = null;
                return;
            }

            if (grabbed.grip == 0f)
                for (int i = 1; i < 3; i++)
                    if (grabbed.mode == 0 || grabbed.mode == i)
                        ToyPlayer.Vibrate(i == 1, 0.4f, 0.08f);
            grabbed.grip = Mathf.MoveTowards(grabbed.grip, 1f, delta * 5f);
            grabbed.swing = Vector3.Lerp(grabbed.swing, Vector3.ClampMagnitude(Vector3.ProjectOnPlane(moving, Vector3.up) / scale * 0.25f, grabbed.mode == 0 ? 0.8f : 0.3f), 1f - Mathf.Exp(-6f * delta));
            Vector3 spot = grabbed.mode == 0 ? (leftAt + rightAt) * 0.5f : grabbed.mode == 1 ? leftAt : rightAt, hold;
            Quaternion wrist = (grabbed.mode == 1 ? leftTurn : rightTurn) * grabbed.wrist, turn;
            if (grabbed.handle)
            {
                // Always tipped a bit, that is how the others see that it is held
                Vector3 up = wrist * Vector3.up, axis = Vector3.Cross(Vector3.up, up);
                float tilt = Vector3.Angle(Vector3.up, up);
                turn = tilt < 9f ? Quaternion.AngleAxis(9f - tilt, axis.sqrMagnitude > 0.0001f ? axis : wrist * Vector3.left) * wrist : wrist;
                hold = grabbed.hold;
            }
            else if (grabbed.mode == 0)
            {
                Vector3 side = between.sqrMagnitude > 0.0001f ? between.normalized * grabbed.facing : pet.Rotation * Vector3.right, spine = Vector3.ProjectOnPlane(Vector3.up + grabbed.swing, side);
                if (spine.sqrMagnitude < 0.01f)
                    spine = Vector3.ProjectOnPlane(pet.Rotation * new Vector3(0f, 0.56f, 0.83f), side);
                turn = Quaternion.LookRotation(Vector3.Cross(side, spine), spine) * Quaternion.Euler(pet.Pet.RibsTilt, 0f, 0f);
                hold = pet.Pet.Ribs;
            }
            else
            {
                float spin = 2f * Mathf.Atan2(wrist.y, wrist.w) * Mathf.Rad2Deg;
                turn = Quaternion.FromToRotation(Vector3.up, Vector3.up + grabbed.swing) * Quaternion.Euler(0f, spin, 0f) * grabbed.turn * Quaternion.Euler(pet.Pet.ScruffTilt, 0f, 0f);
                hold = pet.Pet.ScruffPoint;
            }
            turn = Quaternion.Slerp(pet.Rotation, turn, 1f - Mathf.Exp(-(grabbed.handle ? 24f : 16f) * delta));
            pet.Lead(Vector3.Lerp(pet.Position, spot - turn * hold * size, grabbed.grip), turn, size);
            if (Time.unscaledTime > grabbed.sendAt)
                SendCarry(false);
        }

        private static void SendCarry(bool certain)
        {
            grabbed.sendAt = Time.unscaledTime + SendInterval;
            Begin(Part.Carry);
            writer.Write(grabbed.pet.id);
            Pose(grabbed.pet.thing.Position, grabbed.pet.thing.Rotation);
            Send(grabbed.pet.peer.actor, certain);
        }

        private static void Reachable(bool pressedLeft, bool pressedRight, bool both)
        {
            float scale = ToyPlayer.Scale;
            ToyPlayer.Hand(true, out Vector3 leftAt, out Quaternion leftTurn);
            ToyPlayer.Hand(false, out Vector3 rightAt, out Quaternion rightTurn);
            foreach (Remote remote in ranked)
            {
                AnimeThing pet = remote.thing;
                if (!remote.near || !Touchable(remote) || pet?.Pet == null || !pet.Alive)
                    continue;
                float size = pet.Size;
                if (both && !pet.Pet.HasHandles)
                {
                    Vector3 ribs = pet.Position + pet.Rotation * pet.Pet.Ribs * size, across = pet.Rotation * Vector3.right;
                    float leftSide = Vector3.Dot(leftAt - ribs, across), rightSide = Vector3.Dot(rightAt - ribs, across);
                    if (leftSide * rightSide < 0f && Mathf.Max(Vector3.Distance(leftAt, ribs), Vector3.Distance(rightAt, ribs)) < Mathf.Max(0.28f * size, 0.14f * scale))
                    {
                        Ask(new Grabbed { pet = remote, facing = Mathf.Sign(rightSide) });
                        return;
                    }
                }
                for (int mode = 1; mode < 3; mode++)
                {
                    if (!(mode == 1 ? pressedLeft : pressedRight))
                        continue;
                    Vector3 hand = mode == 1 ? leftAt : rightAt;
                    Quaternion wrist = Quaternion.Inverse(mode == 1 ? leftTurn : rightTurn);
                    if (pet.Pet.HasHandles)
                    {
                        if (!pet.Pet.Grab(hand, Mathf.Max(0.07f * size, 0.1f * scale), out Vector3 hold, out Quaternion pose))
                            continue;
                        Ask(new Grabbed { pet = remote, mode = mode, handle = true, hold = hold, wrist = wrist * pose });
                        return;
                    }
                    Vector3 scruff = pet.Pet.Scruff, facing = Vector3.ProjectOnPlane(pet.Rotation * Vector3.forward, Vector3.up);
                    if (Vector3.Distance(hand, scruff) > Mathf.Max(0.16f * size, 0.13f * scale) || hand.y < scruff.y - 0.03f * size)
                        continue;
                    Ask(new Grabbed { pet = remote, mode = mode, wrist = wrist, turn = facing.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(facing) : Quaternion.identity });
                    return;
                }
            }
        }

        private static void Ask(Grabbed wanted)
        {
            grabbed = wanted;
            grabbed.askedAt = Time.unscaledTime;
            Begin(Part.Ask);
            writer.Write(grabbed.pet.id);
            Send(grabbed.pet.peer.actor, true);
        }

        private static void PutDown(Vector3 way, bool tell)
        {
            Remote remote = grabbed.pet;
            bool shown = remote.thing != null && remote.thing.Alive;
            if (grabbed.granted && tell)
            {
                if (shown && grabbed.grip > 0f)
                {
                    SendCarry(true);
                    remote.looseWay = way;
                    remote.looseUntil = Time.unscaledTime + 0.25f;
                }
                LetGo(remote.peer.actor, remote.id, way);
            }
            else if (shown)
                remote.track.Push(remote.thing.Position, remote.thing.Rotation, remote.track.Goal, remote.thing.Rotation);
            grabbed = null;
        }

        private static void LetGo(int actor, ushort id, Vector3 way)
        {
            Begin(Part.Release);
            writer.Write(id);
            ToyNet.SmallVector(writer, way);
            Send(actor, true);
        }

        #endregion
    }
}
