/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortNet.cs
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
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using static iiMenu.Modules.Classes.Toys.ToyNet;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Fortnite
{
    /// <summary>Makes one game out of the Fortnite mods for everyone in the room who has this on. Everybody runs their own things and says what happens to them. Whoever gets hit decides if that counts.</summary>
    public static class FortNet
    {
        private const string Command = "fortnite";
        private const byte Version = 1, Hello = 1, HelloBack = 2, Bye = 3, Data = 4;
        private const float Interval = 0.1f, StatusEvery = 2f, Silence = 12f, SyncAgain = 10f;
        private const int LargestPacket = 1400, FullPacket = 1000, SyncPacket = 360, MostPackets = 25, MostQueued = 2000;
        private const int MostPads = 20, MostFlying = 8, MostGrenades = 12, MostDrops = 60, MostChests = 2000;
        private const byte Pickaxe = 200, FirstCar = 210;

        private enum Part : byte
        {
            Status = 1, Input,
            Fired = 10, Launched, Boom, Reload, Hit, Died, Splash,
            Piece = 20, PieceEdit, PieceGone, PieceHealth, Door, PieceHit,
            Pad = 30, PadGone, PadFired, Grenade, GrenadeBoom,
            Car = 40, CarGone, CarHit, CarFill,
            Swing = 50, Strike,
            ChestAsk = 60, ChestOpened, ChestFilled, ChestsNow, Drop, DropAsk, DropTaken, ChestPlaces
        }

        /// <summary>How much of something someone may still do. It fills up again over time.</summary>
        private struct Allowance
        {
            private float left, at;

            public float Take(float wanted, float most, float perSecond)
            {
                float now = Time.unscaledTime;
                left = at == 0f ? most : Mathf.Min(most, left + (now - at) * perSecond);
                at = Mathf.Max(now, 0.001f);
                float taken = Mathf.Min(wanted, left);
                left -= taken;
                return taken;
            }

            /// <summary>All of it or nothing.</summary>
            public bool Try(float wanted, float most, float perSecond)
            {
                Take(0f, most, perSecond);
                if (left < wanted)
                    return false;
                left -= wanted;
                return true;
            }
        }

        private sealed class Peer
        {
            public int actor;
            public string name;
            public readonly FortPlayer player = new FortPlayer();
            public float heardAt, joinedAt, rigAt, satAt = -9f, inputAt, hitAt = -99f, boomAt = -9f, chestsAt, wreckAt = -9f, fedAt = -9f;
            public Vector3 boom, wreck;
            public string held;
            public int look = -1;
            public byte grip;
            public bool chests;
            public GameObject item;
            public Allowance effects, statuses, swaps, paints, builds, doors, launches, throws, splashes, damage, damageToThings, things, fills, asks, rules, drops, places;
            public readonly Dictionary<byte, Allowance> weapons = new Dictionary<byte, Allowance>();
            public readonly Dictionary<ushort, (byte gun, float at)> flying = new Dictionary<ushort, (byte, float)>();
            public readonly Dictionary<ushort, (FortGrenadeKind kind, float at)> grenades = new Dictionary<ushort, (FortGrenadeKind, float)>();
            public readonly HashSet<ushort> goneCars = new HashSet<ushort>();
        }

        private static readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>();
        private static readonly Dictionary<int, (float since, int count)> counts = new Dictionary<int, (float, int)>();
        private static readonly Dictionary<int, float> greeted = new Dictionary<int, float>(), asked = new Dictionary<int, float>(), synced = new Dictionary<int, float>();
        private static readonly Dictionary<int, int> bad = new Dictionary<int, int>();
        private static readonly HashSet<int> answers = new HashSet<int>(), asks = new HashSet<int>();
        private static readonly Dictionary<int, float> waiting = new Dictionary<int, float>();
        private static readonly List<int> old = new List<int>();
        private static readonly List<ushort> oldIds = new List<ushort>();

        private static readonly Queue<byte[]> certain = new Queue<byte[]>(), loose = new Queue<byte[]>();
        private static readonly MemoryStream packet = new MemoryStream(), message = new MemoryStream();
        private static readonly BinaryWriter packing = new BinaryWriter(packet), writing = new BinaryWriter(message);
        private static readonly HashSet<ushort> damaged = new HashSet<ushort>();
        private static readonly Dictionary<ushort, FortCarState> sentCars = new Dictionary<ushort, FortCarState>();

        private static readonly Queue<ushort> syncPieces = new Queue<ushort>(), syncPads = new Queue<ushort>(), syncDrops = new Queue<ushort>(), syncChests = new Queue<ushort>();
        private static int[] syncTo = Array.Empty<int>();
        private static readonly Queue<int> syncZones = new Queue<int>();
        // Where the chests are by zone, worked out here and told by the host
        private static readonly Dictionary<int, List<FortSpots.Spot>> found = new Dictionary<int, List<FortSpots.Spot>>(), told = new Dictionary<int, List<FortSpots.Spot>>();
        private static (int, int) placesOf;
        private static bool syncTurn, syncRules, chestsWere;
        private static float chestsAt = -99f;
        // What you asked for and when. Nobody can give you anything else
        private static readonly Dictionary<ushort, float> askedChests = new Dictionary<ushort, float>();
        private static readonly Dictionary<(int, ushort), float> askedDrops = new Dictionary<(int, ushort), float>();

        private static int[] targets = Array.Empty<int>();
        private static byte[] sentStatus = Array.Empty<byte>();
        private static float sendAt, statusAt, answerAt, joinAt = -9f, tidyAt, satAt = -9f, inputAt, enteredAt;
        private static FortCarInput sentInput;
        private static Allowance pushes;
        private static string room;
        private static bool on, friendsOnly, wantsHello, gripHeld;

        public static bool FriendsOnly
        {
            set
            {
                if (friendsOnly == value)
                    return;
                if (on)
                    Leave();
                friendsOnly = value;
                wantsHello = true;
            }
        }

        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;
        private static bool Allowed(int actor) => !friendsOnly || Friends.IsPlayerFriend(PhotonNetwork.CurrentRoom.GetPlayer(actor));

        #region On and off
        public static void Enable()
        {
            on = true;
            room = null;
            Fort.Set("Networking", true);
            ManagerRegistry.NetworkingClient.EventReceived += Receive;
            Listen(true);
        }

        public static void Disable()
        {
            on = false;
            ManagerRegistry.NetworkingClient.EventReceived -= Receive;
            Listen(false);
            Leave();
            NewRoom("");
            Fort.Set("Networking", false);
            // What the others had is gone, so nothing needs the models any more
            if (!Fort.Building)
                FortPieces.Clear();
        }

        private static void Listen(bool listen)
        {
            Fort.PlayerHit -= OnPlayerHit;
            FortPieces.Placed -= OnPiece;
            FortPieces.Edited -= OnPieceEdited;
            FortPieces.DoorMoved -= OnDoor;
            FortPieces.Damaged -= OnPieceDamaged;
            FortPieces.Removed -= OnPieceGone;
            FortPieces.HitOther -= OnPieceHit;
            FortGuns.Fired -= OnFired;
            FortGuns.Launched -= OnLaunched;
            FortGuns.Exploded -= OnBoom;
            FortGuns.Reloaded -= OnReload;
            FortPads.Placed -= OnPad;
            FortPads.Removed -= OnPadGone;
            FortPads.Fired -= OnPadFired;
            FortPads.Thrown -= OnThrown;
            FortPads.Exploded -= OnGrenadeBoom;
            FortCars.Removed -= OnCarRemoved;
            FortCars.Exploded -= OnCarExploded;
            FortCars.Refueled -= OnCarFill;
            FortCars.Seated -= OnSeated;
            FortCars.HitOther -= OnCarHit;
            FortHealth.Eliminated -= OnDied;
            FortHealth.SplashThrown -= OnSplash;
            FortMining.Swung -= OnSwing;
            FortMining.Struck -= OnStrike;
            FortChests.Asked -= OnChestAsk;
            FortChests.Opened -= OnChestOpened;
            FortChests.Refilled -= OnChestFilled;
            FortChests.Found -= OnFound;
            FortLoot.Dropped -= OnDrop;
            FortLoot.Asked -= OnDropAsk;
            FortLoot.Taken -= OnDropTaken;
            FortChests.Host = Me;
            if (!listen)
                return;
            Fort.PlayerHit += OnPlayerHit;
            FortPieces.Placed += OnPiece;
            FortPieces.Edited += OnPieceEdited;
            FortPieces.DoorMoved += OnDoor;
            FortPieces.Damaged += OnPieceDamaged;
            FortPieces.Removed += OnPieceGone;
            FortPieces.HitOther += OnPieceHit;
            FortGuns.Fired += OnFired;
            FortGuns.Launched += OnLaunched;
            FortGuns.Exploded += OnBoom;
            FortGuns.Reloaded += OnReload;
            FortPads.Placed += OnPad;
            FortPads.Removed += OnPadGone;
            FortPads.Fired += OnPadFired;
            FortPads.Thrown += OnThrown;
            FortPads.Exploded += OnGrenadeBoom;
            FortCars.Removed += OnCarRemoved;
            FortCars.Exploded += OnCarExploded;
            FortCars.Refueled += OnCarFill;
            FortCars.Seated += OnSeated;
            FortCars.HitOther += OnCarHit;
            FortHealth.Eliminated += OnDied;
            FortHealth.SplashThrown += OnSplash;
            FortMining.Swung += OnSwing;
            FortMining.Struck += OnStrike;
            FortChests.Asked += OnChestAsk;
            FortChests.Opened += OnChestOpened;
            FortChests.Refilled += OnChestFilled;
            FortChests.Found += OnFound;
            FortLoot.Dropped += OnDrop;
            FortLoot.Asked += OnDropAsk;
            FortLoot.Taken += OnDropTaken;
            FortChests.Host = Host;
        }

        private static readonly Func<int> Me = () => Fort.Me, Host = FindHost;

        /// <summary>The one with the lowest number of those who have the chests on. That stays the same when others join.</summary>
        private static int FindHost()
        {
            int host = Fort.Me;
            foreach (Peer peer in peers.Values)
                if (peer.chests && peer.actor < host)
                    host = peer.actor;
            return host;
        }

        public static void Update()
        {
            Fort.Tick();
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;

            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now != room)
            {
                NewRoom(now);
                wantsHello = true;
                enteredAt = Time.unscaledTime;
            }
            if (Fort.Chests != chestsWere)
            {
                chestsWere = Fort.Chests;
                chestsAt = Time.unscaledTime;
            }
            Tidy();
            foreach (Peer peer in peers.Values)
                Show(peer);
            // Without the car mod nothing else moves the cars of the others
            if (!Fort.Car)
                for (int i = FortCars.All.Count - 1; i >= 0; i--)
                    FortCars.All[i].Tick(Time.deltaTime);
            Doors();
            Flush();
        }

        // Otherwise you could be locked in by someone when you only have the networking on
        private static void Doors()
        {
            bool grip = ToyPlayer.Grip(true), pressed = grip && !gripHeld;
            gripHeld = grip;
            if (!pressed || Fort.Building || !Fort.GripFree)
                return;
            ToyPlayer.Hand(true, out Vector3 hand, out _);
            if (FortPieces.UseDoor(hand))
                Fort.TakeGrip("Door");
        }

        private static void NewRoom(string name)
        {
            room = name;
            foreach (int actor in peers.Keys.ToArray())
                Forget(actor);
            counts.Clear();
            greeted.Clear();
            asked.Clear();
            synced.Clear();
            bad.Clear();
            found.Clear();
            told.Clear();
            answers.Clear();
            asks.Clear();
            Empty();
        }

        private static void Empty()
        {
            certain.Clear();
            loose.Clear();
            damaged.Clear();
            sentCars.Clear();
            syncPieces.Clear();
            syncPads.Clear();
            syncDrops.Clear();
            syncChests.Clear();
            syncZones.Clear();
            syncRules = false;
            askedChests.Clear();
            askedDrops.Clear();
            waiting.Clear();
            syncTo = Array.Empty<int>();
            sentStatus = Array.Empty<byte>();
        }

        private static void Leave()
        {
            if (InRoom && targets.Length > 0)
                Raise(new[] { Version, Bye }, targets, true);
            foreach (int actor in peers.Keys.ToArray())
                Forget(actor);
            Empty();
        }

        private static void Tidy()
        {
            if (Time.unscaledTime < tidyAt || !InRoom)
                return;
            tidyAt = Time.unscaledTime + 1f;
            old.Clear();
            foreach (Peer peer in peers.Values)
            {
                if (PhotonNetwork.CurrentRoom.GetPlayer(peer.actor) == null || !Allowed(peer.actor) || Time.unscaledTime > peer.heardAt + Silence)
                    old.Add(peer.actor);
                // Their last word on the wheel may have been lost, and then the car would drive on forever
                foreach (FortCar car in FortCars.All)
                    if (car.Mine && car.Others[0] == peer.actor && Time.unscaledTime > peer.inputAt + 1f)
                        car.input = default;
                foreach (KeyValuePair<ushort, (byte, float at)> flight in peer.flying)
                    if (Time.unscaledTime > flight.Value.at + 17f)
                        oldIds.Add(flight.Key);
                foreach (ushort id in oldIds)
                    peer.flying.Remove(id);
                oldIds.Clear();
                foreach (KeyValuePair<ushort, (FortGrenadeKind, float at)> grenade in peer.grenades)
                    if (Time.unscaledTime > grenade.Value.at + 11f)
                        oldIds.Add(grenade.Key);
                foreach (ushort id in oldIds)
                    peer.grenades.Remove(id);
                oldIds.Clear();
            }
            foreach (int actor in old)
                Forget(actor);
        }

        private static Peer Meet(int actor)
        {
            if (peers.TryGetValue(actor, out Peer peer))
                return peer;
            peers[actor] = peer = new Peer { actor = actor, heardAt = Time.unscaledTime, joinedAt = Time.unscaledTime };
            peer.player.actor = actor;
            FindRig(peer);
            Fort.Players[actor] = peer.player;
            targets = peers.Keys.ToArray();
            statusAt = 0f;
            return peer;
        }

        private static void Forget(int actor)
        {
            answers.Remove(actor);
            asks.Remove(actor);
            waiting.Remove(actor);
            if (!peers.TryGetValue(actor, out Peer peer))
                return;
            peers.Remove(actor);
            targets = peers.Keys.ToArray();
            Fort.Players.Remove(actor);
            FortBars.Hide(peer.player.rig);
            if (peer.item != null)
                Object.Destroy(peer.item);
            FortPieces.RemoveFrom(actor);
            FortGuns.RemoveFrom(actor);
            FortPads.RemoveFrom(actor);
            FortLoot.RemoveFrom(actor);
            FortCars.RemoveFrom(actor);
            FortHealth.RemoveFrom(actor);
            FortMining.RemoveFrom(actor);
        }

        private static void FindRig(Peer peer)
        {
            peer.rigAt = Time.unscaledTime + 1f;
            Player player = PhotonNetwork.CurrentRoom.GetPlayer(peer.actor);
            peer.player.rig = player == null ? null : Players.GetVRRigFromPlayer(player);
            peer.name = player == null ? "Someone" : Players.CleanPlayerName(player.NickName ?? "");
        }
        #endregion

        #region What you see of the others
        private static void Show(Peer peer)
        {
            FortPlayer player = peer.player;
            if (Time.unscaledTime > peer.rigAt)
                FindRig(peer);
            VRRig rig = player.rig;
            if (rig != null && player.healthOn)
                FortBars.Show(rig, player.health, player.shield, player.alive);
            if (peer.held == null)
                return;

            bool shown = player.alive & ToyPlayer.RigHand(rig, false, out Vector3 hand, out Quaternion rotation);
            float scale = rig != null ? rig.scaleFactor : 1f;
            Vector3 left = default;
            bool twoHands = shown && peer.grip != 0 && ToyPlayer.RigHand(rig, true, out left, out _);
            FortGuns.Follow(peer.actor, shown, hand, rotation, twoHands, left, scale);
            if (peer.item == null)
                return;
            if (peer.item.activeSelf != shown)
                peer.item.SetActive(shown);
            peer.item.transform.SetPositionAndRotation(hand + rotation * Vector3.forward * (0.05f * scale), rotation);
            peer.item.transform.localScale = Vector3.one * scale;
        }

        private static void Take(Peer peer, string item)
        {
            bool gun = item != null && FortGuns.GunOf(item, out _) != null;
            if (peer.held == item && (item == null || gun || peer.item != null))
                return;
            peer.held = item;
            FortGuns.Show(peer.actor, gun ? item : null, ToyWorld.Root);
            if (peer.item != null)
                Object.Destroy(peer.item);
            peer.item = null;
            // The models of heals and pads come with the mod they belong to, so it needs to be on here too
            if (item == null || gun || !Fort.Items.TryGetValue(item, out FortItemDef def) || def.model == null)
                return;
            peer.item = new GameObject("iiMenu_FortHeld");
            peer.item.transform.SetParent(ToyWorld.Root, false);
            def.model(peer.item.transform);
        }
        #endregion

        #region Sending
        private static void Raise(byte[] bytes, int[] to, bool reliable) =>
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, bytes }, to == null ? new RaiseEventOptions { Receivers = ReceiverGroup.Others } : new RaiseEventOptions { TargetActors = to }, reliable ? SendOptions.SendReliable : SendOptions.SendUnreliable);

        /// <summary>The only place that sends while this is on, and it sends one event at most each time. So there are never more than 10 in a second.</summary>
        private static void Flush()
        {
            float now = Time.unscaledTime;
            if (now < sendAt || !InRoom)
                return;
            sendAt = now + Interval;

            if (wantsHello && now > joinAt + 2f)
            {
                wantsHello = false;
                joinAt = now;
                int[] to = friendsOnly ? Friends.GetAllNetworkActorNumbers() : null;
                if (to == null || to.Length > 0)
                    Raise(new[] { Version, Hello }, to, true);
                return;
            }
            if (answers.Count + asks.Count > 0 && now > answerAt)
            {
                answerAt = now + 0.5f;
                HashSet<int> to = answers.Count > 0 ? answers : asks;
                Raise(new[] { Version, to == answers ? HelloBack : Hello }, to.ToArray(), true);
                to.Clear();
                return;
            }
            if (targets.Length == 0)
            {
                certain.Clear();
                loose.Clear();
                damaged.Clear();
                return;
            }
            syncTurn = !syncTurn;
            if (syncTurn && Sync(now))
                return;

            packet.SetLength(0);
            packing.Write(Version);
            packing.Write(Data);
            foreach (ushort id in damaged)
                if (FortPieces.Find(Fort.Me, id) is FortPiece piece)
                {
                    Begin(Part.PieceHealth);
                    writing.Write(id);
                    writing.Write(Whole(piece.health));
                    End(true);
                }
            damaged.Clear();
            bool reliable = Pack(certain);
            reliable |= PackStatus(now);
            // Parked cars are said again along with it
            PackCars(statusAt == now + StatusEvery);
            PackInput(now);
            Pack(loose);
            loose.Clear();
            if (packet.Length > 2)
                Raise(packet.ToArray(), targets, reliable);
        }

        private static bool Pack(Queue<byte[]> from)
        {
            bool any = false;
            while (from.Count > 0 && packet.Length + from.Peek().Length <= FullPacket)
            {
                packing.Write(from.Dequeue());
                any = true;
            }
            return any;
        }

        private static void Begin(Part part)
        {
            message.SetLength(0);
            writing.Write((byte)part);
        }

        /// <summary>Things that have to arrive wait for the next packet with room. Effects are dropped instead.</summary>
        private static void End(bool must)
        {
            if (targets.Length > 0 && (must ? certain : loose).Count < MostQueued)
                (must ? certain : loose).Enqueue(message.ToArray());
        }

        private static bool PackStatus(float now)
        {
            Begin(Part.Status);
            bool combat = Fort.Mode == FortMode.Combat && Fort.Alive;
            string held = combat ? Fort.Held?.def.id : null;
            FortCar car = FortCars.Riding;
            writing.Write((byte)((Fort.Health ? 1 : 0) | (Fort.Alive ? 2 : 0) | (combat && FortGuns.TwoHands ? 4 : 0) | (Fort.Chests ? 8 : 0)));
            writing.Write((byte)(FortMining.Current + 1));
            writing.Write((ushort)(car != null ? car.Owner : 0));
            writing.Write(car != null ? car.Id : (ushort)0);
            writing.Write((byte)Mathf.Max(0, FortCars.Seat));
            byte[] name = held == null || held.Length > 32 ? Array.Empty<byte>() : Encoding.ASCII.GetBytes(held);
            writing.Write((byte)name.Length);
            writing.Write(name);
            writing.Write((ushort)FortChests.Round);
            writing.Write((byte)FortChests.Count);
            int important = (int)message.Length;
            writing.Write((byte)Mathf.CeilToInt(Mathf.Clamp(Fort.MyHealth, 0f, 100f)));
            writing.Write((byte)Mathf.CeilToInt(Mathf.Clamp(Fort.MyShield, 0f, 100f)));

            byte[] bytes = message.GetBuffer();
            int length = (int)message.Length;
            bool same = sentStatus.Length == length, reliable = !same;
            for (int i = 0; i < length && !reliable; i++)
                if (sentStatus[i] != bytes[i])
                {
                    same = false;
                    reliable = i < important;
                }
            if (same && now < statusAt || packet.Length + length > LargestPacket)
                return false;
            statusAt = now + StatusEvery;
            if (!same)
                sentStatus = message.ToArray();
            packing.Write(bytes, 0, length);
            return reliable;
        }

        private static void PackCars(bool again)
        {
            foreach (FortCar car in FortCars.All)
            {
                if (!car.Mine || packet.Length > FullPacket + 200)
                    continue;
                FortCarState state = car.State;
                bool known = sentCars.TryGetValue(car.Id, out FortCarState sent);
                if (known && !again && (state.position - sent.position).sqrMagnitude < 0.0004f && Quaternion.Angle(state.rotation, sent.rotation) < 1f &&
                    Mathf.Abs(state.steer - sent.steer) < 1f && Mathf.Abs(state.health - sent.health) < 1f && state.running == sent.running && state.horn == sent.horn && state.braking == sent.braking && state.skidding == sent.skidding)
                    continue;
                sentCars[car.Id] = state;
                Begin(Part.Car);
                writing.Write(car.Id);
                writing.Write((byte)car.Kind);
                Write(writing, state.position);
                Write(writing, state.rotation);
                SmallVector(writing, state.velocity);
                writing.Write((sbyte)Mathf.Clamp(state.steer, -90f, 90f));
                Small(writing, state.rpm);
                writing.Write((byte)Mathf.Clamp(state.fuel, 0f, 100f));
                writing.Write(Whole(state.health));
                writing.Write(state.gear);
                writing.Write((byte)((state.running ? 1 : 0) | (state.boosting ? 2 : 0) | (state.braking ? 4 : 0) | (state.skidding ? 8 : 0) | (state.horn ? 16 : 0)));
                packing.Write(message.GetBuffer(), 0, (int)message.Length);
            }
        }

        private static void PackInput(float now)
        {
            FortCar car = FortCars.Riding;
            if (car == null || car.Mine || FortCars.Seat != 0)
                return;
            FortCarInput input = FortCars.Read();
            if (now < inputAt + 0.3f && Mathf.Abs(input.steer - sentInput.steer) < 0.02f && Mathf.Abs(input.gas - sentInput.gas) < 0.02f && input.drift == sentInput.drift && input.boost == sentInput.boost && input.horn == sentInput.horn)
                return;
            sentInput = input;
            inputAt = now;
            Begin(Part.Input);
            writing.Write((ushort)car.Owner);
            writing.Write(car.Id);
            writing.Write((sbyte)(Mathf.Clamp(input.steer, -1f, 1f) * 100f));
            writing.Write((sbyte)(Mathf.Clamp(input.gas, -1f, 1f) * 100f));
            writing.Write((byte)((input.drift ? 1 : 0) | (input.boost ? 2 : 0) | (input.horn ? 4 : 0)));
            packing.Write(message.GetBuffer(), 0, (int)message.Length);
        }

        /// <summary>Everything you have, in small packets for those who just came. Everyone who comes at about the same time shares them.</summary>
        private static bool Sync(float now)
        {
            if (syncPieces.Count + syncPads.Count + syncDrops.Count + syncChests.Count + syncZones.Count == 0 && !syncRules)
            {
                // They need to know you first, or they do not listen
                if (answers.Count > 0)
                    return false;
                syncTo = waiting.Where(one => now > one.Value).Select(one => one.Key).ToArray();
                if (syncTo.Length == 0)
                    return false;
                foreach (int actor in syncTo)
                {
                    waiting.Remove(actor);
                    synced[actor] = now;
                }
                sentCars.Clear();
                foreach (FortPiece piece in FortPieces.All)
                    if (piece.Mine)
                        syncPieces.Enqueue(piece.id);
                foreach (FortPad pad in FortPads.Pads)
                    if (pad != null && pad.Mine)
                        syncPads.Enqueue(pad.Id);
                if (Fort.Chests)
                {
                    syncRules = true;
                    if (FindHost() == Fort.Me)
                        foreach (int zone in Places().Keys)
                            syncZones.Enqueue(zone);
                    foreach (FortDrop drop in FortLoot.Drops)
                        if (drop.owner == Fort.Me)
                            syncDrops.Enqueue(drop.id);
                    // Everyone tells, since the one who comes may be the new host. They only listen to who was host before them
                    foreach (ushort id in FortChests.OpenSince.Keys)
                        syncChests.Enqueue(id);
                }
            }
            int[] to = syncTo.Where(peers.ContainsKey).ToArray();
            if (to.Length == 0)
            {
                syncPieces.Clear();
                syncPads.Clear();
                syncDrops.Clear();
                syncChests.Clear();
                syncZones.Clear();
                syncRules = false;
                return false;
            }

            packet.SetLength(0);
            packing.Write(Version);
            packing.Write(Data);
            if (syncRules || syncChests.Count > 0)
            {
                syncRules = false;
                Begin(Part.ChestsNow);
                writing.Write((ushort)FortChests.Round);
                writing.Write((byte)FortChests.Count);
                int count = Mathf.Min(syncChests.Count, 80);
                writing.Write((byte)count);
                for (int i = 0; i < count; i++)
                {
                    ushort id = syncChests.Dequeue();
                    writing.Write(id);
                    writing.Write(Whole(FortChests.OpenSince.TryGetValue(id, out float at) ? Time.time - at : 0f));
                }
                packing.Write(message.GetBuffer(), 0, (int)message.Length);
            }
            else if (syncZones.Count > 0)
            {
                int zone = syncZones.Dequeue();
                if (Places().TryGetValue(zone, out List<FortSpots.Spot> spots))
                {
                    WritePlaces(zone, spots);
                    packing.Write(message.GetBuffer(), 0, (int)message.Length);
                }
            }
            while (syncDrops.Count > 0 && packet.Length < SyncPacket)
            {
                ushort id = syncDrops.Dequeue();
                foreach (FortDrop drop in FortLoot.Drops)
                    if (drop.owner == Fort.Me && drop.id == id)
                    {
                        WriteDrop(drop);
                        packing.Write(message.GetBuffer(), 0, (int)message.Length);
                    }
            }
            while (syncPieces.Count + syncPads.Count > 0 && packet.Length < SyncPacket)
                if (syncPieces.Count > 0)
                {
                    FortPiece piece = FortPieces.Find(Fort.Me, syncPieces.Dequeue());
                    if (piece == null)
                        continue;
                    WritePiece(piece);
                    packing.Write(message.GetBuffer(), 0, (int)message.Length);
                    if (piece.door == 0)
                        continue;
                    WriteDoor(piece);
                    packing.Write(message.GetBuffer(), 0, (int)message.Length);
                }
                else
                {
                    ushort id = syncPads.Dequeue();
                    foreach (FortPad pad in FortPads.Pads)
                        if (pad != null && pad.Mine && pad.Id == id)
                        {
                            WritePad(id, pad.Kind, pad.transform.position, pad.transform.rotation);
                            packing.Write(message.GetBuffer(), 0, (int)message.Length);
                        }
                }
            if (packet.Length <= 2)
                return false;
            Raise(packet.ToArray(), to, true);
            return true;
        }

        private static ushort Whole(float number) => (ushort)Mathf.Clamp(Mathf.CeilToInt(number), 0, 60000);
        #endregion

        #region Things you do
        private static byte CodeOf(string weapon)
        {
            int gun = Array.IndexOf(FortGuns.Ids, weapon);
            if (gun >= 0)
                return (byte)gun;
            int car = Array.FindIndex(FortCarKind.All, kind => kind.name == weapon);
            return car >= 0 ? (byte)(FirstCar + car) : Pickaxe;
        }

        private static void OnPlayerHit(VRRig rig, FortHit hit)
        {
            foreach (Peer peer in peers.Values)
            {
                if (peer.player.rig != rig || !peer.player.healthOn || !peer.player.alive || !(hit.damage > 0f))
                    continue;
                peer.hitAt = Time.unscaledTime;
                Begin(Part.Hit);
                writing.Write((ushort)peer.actor);
                writing.Write((ushort)(FortCars.HitDriver > 0 ? FortCars.HitDriver : Fort.Me));
                writing.Write(CodeOf(hit.weapon));
                Small(writing, hit.damage);
                SmallVector(writing, hit.push);
                writing.Write((byte)((hit.head ? 1 : 0) | (hit.blast ? 2 : 0)));
                End(true);
                return;
            }
        }

        private static void WritePiece(FortPiece piece)
        {
            Begin(Part.Piece);
            writing.Write(piece.id);
            writing.Write((byte)((int)piece.mat | piece.turn << 2));
            writing.Write(piece.shape.index);
            WriteCell(piece.cell);
            writing.Write(Whole(piece.health));
            writing.Write((byte)Mathf.Clamp(piece.age * 8f, 0f, 255f));
        }

        private static void WriteCell(Vector3Int cell)
        {
            writing.Write((short)cell.x);
            writing.Write((short)cell.y);
            writing.Write((short)cell.z);
        }

        private static void WriteDoor(FortPiece piece)
        {
            Begin(Part.Door);
            writing.Write((ushort)piece.owner);
            writing.Write(piece.id);
            writing.Write((sbyte)piece.door);
        }

        private static void OnPiece(FortPiece piece)
        {
            WritePiece(piece);
            End(true);
        }

        private static void OnPieceEdited(FortPiece piece)
        {
            Begin(Part.PieceEdit);
            writing.Write(piece.id);
            writing.Write((byte)piece.turn);
            writing.Write(piece.shape.index);
            WriteCell(piece.cell);
            End(true);
        }

        private static void OnDoor(FortPiece piece)
        {
            WriteDoor(piece);
            End(true);
        }

        private static void OnPieceDamaged(FortPiece piece) => damaged.Add(piece.id);

        private static void OnPieceGone(FortPiece piece) => Id(Part.PieceGone, piece.id);

        private static void Id(Part part, ushort id)
        {
            Begin(part);
            writing.Write(id);
            End(true);
        }

        private static void OnPieceHit(FortPiece piece, FortHit hit)
        {
            Begin(Part.PieceHit);
            writing.Write((ushort)piece.owner);
            writing.Write(piece.id);
            writing.Write(Whole(hit.structure));
            End(true);
        }

        private static void OnFired(string item, Vector3 muzzle, Vector3 way)
        {
            Begin(Part.Fired);
            writing.Write(CodeOf(item));
            Write(writing, muzzle);
            SmallVector(writing, way);
            End(false);
        }

        private static void OnLaunched(ushort id, string item, Vector3 from, Vector3 velocity)
        {
            Begin(Part.Launched);
            writing.Write(id);
            writing.Write(CodeOf(item));
            Write(writing, from);
            SmallVector(writing, velocity);
            End(true);
        }

        private static void OnBoom(ushort id, Vector3 point)
        {
            Begin(Part.Boom);
            writing.Write(id);
            Write(writing, point);
            End(true);
        }

        private static void OnReload(string item, float seconds)
        {
            Begin(Part.Reload);
            Small(writing, seconds);
            End(false);
        }

        private static void WritePad(ushort id, FortPadKind kind, Vector3 position, Quaternion rotation)
        {
            Begin(Part.Pad);
            writing.Write(id);
            writing.Write((byte)kind);
            Write(writing, position);
            Write(writing, rotation);
        }

        private static void OnPad(ushort id, FortPadKind kind, Vector3 position, Quaternion rotation)
        {
            WritePad(id, kind, position, rotation);
            End(true);
        }

        private static void OnPadGone(ushort id) => Id(Part.PadGone, id);

        private static void OnPadFired(int owner, ushort id)
        {
            Begin(Part.PadFired);
            writing.Write((ushort)owner);
            writing.Write(id);
            End(false);
        }

        private static void OnThrown(ushort id, FortGrenadeKind kind, Vector3 from, Vector3 velocity)
        {
            Begin(Part.Grenade);
            writing.Write(id);
            writing.Write((byte)kind);
            Write(writing, from);
            SmallVector(writing, velocity);
            End(true);
        }

        private static void OnGrenadeBoom(ushort id, FortGrenadeKind kind, Vector3 point)
        {
            Begin(Part.GrenadeBoom);
            writing.Write(id);
            Write(writing, point);
            End(true);
        }

        private static void CarGone(FortCar car, bool exploded)
        {
            sentCars.Remove(car.Id);
            Begin(Part.CarGone);
            writing.Write(car.Id);
            writing.Write(exploded);
            End(true);
        }

        private static void OnCarRemoved(FortCar car) => CarGone(car, false);
        private static void OnCarExploded(FortCar car) => CarGone(car, true);

        private static void OnCarHit(FortCar car, FortHit hit)
        {
            Begin(Part.CarHit);
            writing.Write((ushort)car.Owner);
            writing.Write(car.Id);
            writing.Write(Whole(hit.structure));
            SmallVector(writing, car.transform.InverseTransformPoint(hit.point));
            SmallVector(writing, hit.push);
            writing.Write(hit.blast);
            End(true);
        }

        private static void OnCarFill(FortCar car)
        {
            Begin(Part.CarFill);
            writing.Write((ushort)car.Owner);
            writing.Write(car.Id);
            End(true);
        }

        private static void OnSeated(FortCar car, int seat, bool sat) => satAt = Time.unscaledTime;

        private static void OnDied(Vector3 body, int killer, bool tag)
        {
            Begin(Part.Died);
            writing.Write((ushort)Mathf.Max(0, killer));
            Write(writing, body);
            End(true);
            FeedLine(NameOf(Fort.Me), killer == Fort.Me ? 0 : killer);
        }

        private static void OnSplash(ushort id, Vector3 from, Vector3 velocity)
        {
            Begin(Part.Splash);
            Write(writing, from);
            SmallVector(writing, velocity);
            End(true);
        }

        private static void OnSwing(bool animated)
        {
            Begin(Part.Swing);
            writing.Write(animated);
            End(false);
        }

        private static void OnStrike(FortStrike strike)
        {
            Begin(Part.Strike);
            Write(writing, strike.point);
            SmallVector(writing, strike.normal);
            writing.Write(strike.surface);
            writing.Write(strike.critical);
            writing.Write(strike.broke);
            End(false);
        }

        private static void OnChestAsk(ushort id)
        {
            askedChests[id] = Time.unscaledTime;
            Id(Part.ChestAsk, id);
        }

        private static void OnChestOpened(ushort id, int actor)
        {
            Begin(Part.ChestOpened);
            writing.Write(id);
            writing.Write((ushort)actor);
            End(true);
        }

        private static void OnChestFilled(ushort id) => Id(Part.ChestFilled, id);

        /// <summary>The places that were found, without those of a round that is over.</summary>
        private static Dictionary<int, List<FortSpots.Spot>> Places()
        {
            (int, int) now = (FortChests.Round, FortChests.Count);
            if (placesOf != now)
            {
                placesOf = now;
                found.Clear();
                told.Clear();
            }
            return found;
        }

        private static void OnFound(GTZone zone, List<FortSpots.Spot> spots)
        {
            Places()[(int)zone] = new List<FortSpots.Spot>(spots);
            if (FindHost() != Fort.Me)
                Compare((int)zone);
            else if ((int)zone < 64 && spots.Count <= 60)
            {
                WritePlaces((int)zone, spots);
                End(true);
            }
        }

        private static void WritePlaces(int zone, List<FortSpots.Spot> spots)
        {
            Begin(Part.ChestPlaces);
            writing.Write((ushort)FortChests.Round);
            writing.Write((byte)FortChests.Count);
            writing.Write((byte)zone);
            writing.Write((byte)Mathf.Min(60, spots.Count));
            for (int i = 0; i < spots.Count && i < 60; i++)
            {
                writing.Write(spots[i].id);
                Write(writing, spots[i].position);
                writing.Write((byte)(Mathf.Repeat(spots[i].yaw, 360f) / 360f * 255f));
            }
        }

        /// <summary>The maps are nearly always the same for everyone, and then nothing has to move. Otherwise the chests go where the host has them.</summary>
        private static void Compare(int zone)
        {
            if (!Places().TryGetValue(zone, out List<FortSpots.Spot> own) || !told.TryGetValue(zone, out List<FortSpots.Spot> theirs))
                return;
            bool same = own.Count == theirs.Count;
            for (int i = 0; i < own.Count && same; i++)
                same = own[i].id == theirs[i].id && (own[i].position - theirs[i].position).sqrMagnitude < 0.09f;
            if (same)
                return;
            found[zone] = theirs;
            FortChests.SetSpots((GTZone)zone, new List<FortSpots.Spot>(theirs));
        }

        /// <summary>If they are at that chest. When you are not on its map you can not know.</summary>
        private static bool AtChest(Peer peer, ushort id)
        {
            if (!Places().TryGetValue(id >> 10, out List<FortSpots.Spot> spots))
                return true;
            foreach (FortSpots.Spot spot in spots)
                if (spot.id == id)
                    return Near(peer, spot.position, 8f);
            return false;
        }

        private static void WriteDrop(FortDrop drop)
        {
            Begin(Part.Drop);
            writing.Write(drop.id);
            writing.Write((byte)drop.kind);
            writing.Write(drop.type);
            writing.Write((ushort)Mathf.Clamp(drop.count, 1, 999));
            writing.Write((byte)Mathf.Clamp(drop.loaded, 0, 255));
            byte[] name = drop.kind != FortLootKind.Item || drop.item == null || drop.item.Length > 32 ? Array.Empty<byte>() : Encoding.ASCII.GetBytes(drop.item);
            writing.Write((byte)name.Length);
            writing.Write(name);
            Write(writing, drop.position);
            SmallVector(writing, drop.velocity);
        }

        private static void OnDrop(FortDrop drop)
        {
            WriteDrop(drop);
            End(true);
        }

        private static void OnDropAsk(int owner, ushort id)
        {
            askedDrops[(owner, id)] = Time.unscaledTime;
            Begin(Part.DropAsk);
            writing.Write((ushort)owner);
            writing.Write(id);
            End(true);
        }

        private static void OnDropTaken(int owner, ushort id, int by)
        {
            Begin(Part.DropTaken);
            writing.Write(id);
            writing.Write((ushort)Mathf.Max(0, by));
            End(true);
        }

        private static bool Asked<T>(Dictionary<T, float> list, T what) => list.TryGetValue(what, out float at) && list.Remove(what) && Time.unscaledTime < at + 5f;

        private static string NameOf(int actor) =>
            peers.TryGetValue(actor, out Peer peer) ? peer.name : InRoom && actor == Fort.Me ? Players.CleanPlayerName(PhotonNetwork.LocalPlayer.NickName ?? "") : null;

        private static void FeedLine(string victim, int killer)
        {
            string by = killer > 0 ? NameOf(killer) : null;
            Fort.Feed(by == null ? $"{victim} was eliminated" : $"{by} eliminated {victim}");
        }
        #endregion

        #region Hearing from others
        // Nothing in here can be trusted, anyone can send anything
        private static void Receive(EventData data)
        {
            if (data.Code != Friends.FriendByte || !InRoom || room != PhotonNetwork.CurrentRoom.Name || !ToyPlayer.Ready || !ToyWorld.Exists ||
                !(data.CustomData is object[] args) || args.Length != 2 || !(args[0] is string command) || command != Command || !(args[1] is byte[] bytes))
                return;
            int sender = data.Sender;
            if (bytes.Length < 2 || bytes.Length > LargestPacket || bytes[0] != Version || sender == Fort.Me || bad.TryGetValue(sender, out int strikes) && strikes >= 5 || PhotonNetwork.CurrentRoom.GetPlayer(sender) == null)
                return;

            float now = Time.unscaledTime;
            (float since, int count) = counts.TryGetValue(sender, out (float, int) before) ? before : (now, 0);
            if (now > since + 1f)
                (since, count) = (now, 0);
            counts[sender] = (since, count + 1);
            if (count >= MostPackets || !Allowed(sender))
                return;

            switch (bytes[1])
            {
                case Hello:
                case HelloBack:
                    if (greeted.TryGetValue(sender, out float last) && now < last + 1f)
                        return;
                    greeted[sender] = now;
                    bool known = peers.ContainsKey(sender);
                    Meet(sender).heardAt = now;
                    if (bytes[1] == Hello)
                        answers.Add(sender);
                    if ((!known || bytes[1] == Hello) && !waiting.ContainsKey(sender))
                        waiting[sender] = Mathf.Max(now + 0.7f, synced.TryGetValue(sender, out float at) ? at + SyncAgain : 0f);
                    return;
                case Bye:
                    Forget(sender);
                    return;
                case Data:
                    break;
                default:
                    return;
            }
            if (!peers.TryGetValue(sender, out Peer peer))
            {
                // Someone who went quiet for a while and is back
                if (!asked.TryGetValue(sender, out float askedAt) || now > askedAt + 5f)
                {
                    asked[sender] = now;
                    asks.Add(sender);
                }
                return;
            }
            peer.heardAt = now;
            try
            {
                using (MemoryStream stream = new MemoryStream(bytes, 2, bytes.Length - 2, false))
                using (BinaryReader reader = new BinaryReader(stream))
                    while (stream.Position < stream.Length)
                    {
                        Part part = (Part)reader.ReadByte();
                        // Your own health and being thrown around are about you, the rest is not
                        Fort.Guest = part != Part.Hit && part != Part.PieceHit && part != Part.CarHit;
                        Read(peer, part, reader);
                    }
                Fort.Guest = false;
            }
            catch (Exception e)
            {
                Fort.Guest = false;
                bad[sender] = (bad.TryGetValue(sender, out int already) ? already : 0) + 1;
                if (Logs.ShouldLogRepeated("fort-packet", out int times))
                    Logs.LogError($"Bad Fortnite packet (x{times}): {e.Message}");
            }
        }

        private static bool Near(Peer peer, Vector3 point, float reach) =>
            peer.player.rig != null && (peer.player.rig.transform.position - point).sqrMagnitude < reach * reach;

        /// <summary>The dead can not hurt anything, and in infection the tagged can not either.</summary>
        private static bool Fights(Peer peer) => peer.player.alive && !Fort.IsTagged(peer.player.rig);

        private static bool Effect(Peer peer) => peer.effects.Try(1f, 50f, 40f);

        private static void Read(Peer peer, Part part, BinaryReader reader)
        {
            int actor = peer.actor;
            float now = Time.unscaledTime;
            switch (part)
            {
                case Part.Status:
                    ReadStatus(peer, reader);
                    return;
                case Part.Input:
                {
                    int owner = reader.ReadUInt16();
                    ushort id = reader.ReadUInt16();
                    float steer = Mathf.Clamp(reader.ReadSByte() / 100f, -1f, 1f), gas = Mathf.Clamp(reader.ReadSByte() / 100f, -1f, 1f);
                    byte flags = reader.ReadByte();
                    if (owner != Fort.Me)
                        return;
                    peer.inputAt = now;
                    FortCars.Steer(id, actor, new FortCarInput { steer = steer, gas = gas, drift = (flags & 1) != 0, boost = (flags & 2) != 0, horn = (flags & 4) != 0 });
                    return;
                }

                case Part.Fired:
                {
                    byte gun = reader.ReadByte();
                    Vector3 muzzle = ReadPoint(reader), way = ReadSmall(reader);
                    if (gun < FortGuns.Ids.Length && Near(peer, muzzle, 6f) && way.sqrMagnitude > 0.5f && way.sqrMagnitude < 2f && peer.player.alive && Effect(peer))
                        FortGuns.Fire(actor, FortGuns.Ids[gun], muzzle, way.normalized);
                    return;
                }
                case Part.Launched:
                {
                    ushort id = reader.ReadUInt16();
                    byte gun = reader.ReadByte();
                    Vector3 from = ReadPoint(reader), velocity = Vector3.ClampMagnitude(ReadSmall(reader), 230f);
                    if (gun >= FortGuns.Ids.Length || !Near(peer, from, 6f) || velocity.sqrMagnitude < 1f || !peer.player.alive || peer.flying.Count >= MostFlying || peer.flying.ContainsKey(id) || !peer.launches.Try(1f, 4f, 1.5f))
                        return;
                    if (FortGuns.GunOf(FortGuns.Ids[gun], out _).flight == FortFlight.Bullet)
                        return;
                    // Snipers never say that they landed
                    if (FortGuns.GunOf(FortGuns.Ids[gun], out _).flight != FortFlight.Sniper)
                        peer.flying[id] = (gun, now);
                    FortGuns.Launch(actor, id, FortGuns.Ids[gun], from, velocity);
                    return;
                }
                case Part.Boom:
                {
                    ushort id = reader.ReadUInt16();
                    Vector3 point = ReadPoint(reader);
                    if (!peer.flying.Remove(id) || !Near(peer, point, 300f))
                        return;
                    peer.boom = point;
                    peer.boomAt = now;
                    FortGuns.Explode(actor, id, point);
                    return;
                }
                case Part.Reload:
                {
                    float seconds = ReadNumber(reader, 0.1f, 10f);
                    if (Effect(peer))
                        FortGuns.Reload(actor, seconds);
                    return;
                }
                case Part.Hit:
                    ReadHit(peer, reader);
                    return;
                case Part.Died:
                {
                    int killer = reader.ReadUInt16();
                    Vector3 body = ReadPoint(reader);
                    if (!peer.player.healthOn || now < peer.fedAt + 1.5f)
                        return;
                    peer.fedAt = now;
                    peer.player.alive = false;
                    peer.player.health = peer.player.shield = 0f;
                    if (Near(peer, body, 15f))
                        FortHealth.ShowElimination(body);
                    // You only get the credit when you did something to them
                    if (killer == actor || killer == Fort.Me && now > peer.hitAt + 15f && (FortCars.Riding == null || FortCars.Seat != 0))
                        killer = 0;
                    FeedLine(peer.name, killer);
                    if (killer != 0 && killer == Fort.Me)
                        Fort.TellEliminated(peer.name);
                    return;
                }
                case Part.Splash:
                {
                    Vector3 from = ReadPoint(reader), velocity = Vector3.ClampMagnitude(ReadSmall(reader), 45f);
                    if (Near(peer, from, 6f) && peer.splashes.Try(1f, 3f, 1f))
                        FortHealth.ThrowSplash(actor, from, velocity);
                    return;
                }

                case Part.Piece:
                    ReadPiece(peer, reader);
                    return;
                case Part.PieceEdit:
                {
                    ushort id = reader.ReadUInt16();
                    int turn = reader.ReadByte() & 3;
                    byte shape = reader.ReadByte();
                    Vector3Int cell = ReadCell(reader);
                    FortPiece piece = FortPieces.Find(actor, id);
                    if (piece == null || shape >= FortGrid.Shapes.Count || FortGrid.Shapes[shape].kind != piece.shape.kind || (cell - piece.cell).sqrMagnitude > 1 || !peer.builds.Try(1f, 300f, 150f))
                        return;
                    FortPiece there = FortPieces.At(FortGrid.Slot(piece.shape.kind, cell, turn));
                    if (there == null || there == piece)
                        FortPieces.Edit(actor, id, shape, cell, turn);
                    return;
                }
                case Part.PieceGone:
                    FortPieces.Remove(actor, reader.ReadUInt16());
                    return;
                case Part.PieceHealth:
                {
                    ushort id = reader.ReadUInt16();
                    float health = Mathf.Max(1f, reader.ReadUInt16());
                    if (peer.paints.Try(1f, 1000f, 1000f))
                        FortPieces.SetHealth(actor, id, health);
                    return;
                }
                case Part.Door:
                {
                    int owner = reader.ReadUInt16();
                    ushort id = reader.ReadUInt16();
                    int door = reader.ReadSByte();
                    if (peer.doors.Try(1f, 40f, 5f))
                        FortPieces.SetDoor(owner, id, door);
                    return;
                }
                case Part.PieceHit:
                {
                    int owner = reader.ReadUInt16();
                    ushort id = reader.ReadUInt16();
                    float structure = reader.ReadUInt16();
                    if (owner != Fort.Me || !Fights(peer) || !(FortPieces.Find(owner, id) is FortPiece piece) || !Near(peer, piece.Center, 250f))
                        return;
                    structure = peer.damageToThings.Take(Mathf.Min(structure, 420f), 8000f, 4000f);
                    if (structure > 0f)
                        FortPieces.Hurt(id, new FortHit { structure = structure, from = actor, point = piece.Center });
                    return;
                }

                case Part.Pad:
                {
                    ushort id = reader.ReadUInt16();
                    byte kind = reader.ReadByte();
                    Vector3 position = ReadPoint(reader);
                    Quaternion rotation = ReadRotation(reader);
                    int count = 0;
                    foreach (FortPad pad in FortPads.Pads)
                        if (pad != null && pad.Owner == actor)
                            count++;
                    // Only what somebody already had can be far away from them
                    if (kind <= (byte)FortPadKind.Launch && count < MostPads && (now < peer.joinedAt + 20f || Near(peer, position, 15f)) && peer.things.Try(1f, 40f, 5f))
                        FortPads.Place(actor, id, (FortPadKind)kind, position, rotation);
                    return;
                }
                case Part.PadGone:
                    FortPads.Remove(actor, reader.ReadUInt16());
                    return;
                case Part.PadFired:
                {
                    int owner = reader.ReadUInt16();
                    ushort id = reader.ReadUInt16();
                    if (Effect(peer))
                        FortPads.Fire(owner, id);
                    return;
                }
                case Part.Grenade:
                {
                    ushort id = reader.ReadUInt16();
                    byte kind = reader.ReadByte();
                    Vector3 from = ReadPoint(reader), velocity = Vector3.ClampMagnitude(ReadSmall(reader), 45f);
                    if (kind > (byte)FortGrenadeKind.Impulse || !Near(peer, from, 6f) || peer.grenades.Count >= MostGrenades || peer.grenades.ContainsKey(id) || !peer.throws.Try(1f, 3f, 2f))
                        return;
                    peer.grenades[id] = ((FortGrenadeKind)kind, now);
                    FortPads.Throw(actor, id, (FortGrenadeKind)kind, from, velocity);
                    return;
                }
                case Part.GrenadeBoom:
                {
                    ushort id = reader.ReadUInt16();
                    Vector3 point = ReadPoint(reader);
                    if (!peer.grenades.TryGetValue(id, out (FortGrenadeKind kind, float at) grenade) || !Near(peer, point, 200f))
                        return;
                    peer.grenades.Remove(id);
                    FortPads.Explode(actor, id, grenade.kind, point);
                    return;
                }

                case Part.Car:
                    ReadCar(peer, reader);
                    return;
                case Part.CarGone:
                {
                    ushort id = reader.ReadUInt16();
                    bool exploded = reader.ReadBoolean();
                    if (peer.goneCars.Count > 64)
                        peer.goneCars.Clear();
                    peer.goneCars.Add(id);
                    FortCar car = FortCars.Find(actor, id);
                    if (car == null)
                        return;
                    if (exploded)
                    {
                        peer.wreck = car.transform.position;
                        peer.wreckAt = now;
                        FortCars.Explode(actor, id);
                    }
                    else
                        FortCars.Remove(actor, id);
                    return;
                }
                case Part.CarHit:
                {
                    int owner = reader.ReadUInt16();
                    ushort id = reader.ReadUInt16();
                    float structure = reader.ReadUInt16();
                    Vector3 local = Vector3.ClampMagnitude(ReadSmall(reader), 2f), push = Vector3.ClampMagnitude(ReadSmall(reader), 12f);
                    bool blast = reader.ReadBoolean();
                    if (owner != Fort.Me || !Fights(peer) || !(FortCars.Find(owner, id) is FortCar car) || !Near(peer, car.Center, 250f) || !Effect(peer))
                        return;
                    structure = peer.damageToThings.Take(Mathf.Min(structure, 420f), 8000f, 4000f);
                    FortCars.Hurt(id, new FortHit { structure = structure, point = car.transform.TransformPoint(local), push = push, blast = blast, from = actor });
                    return;
                }
                case Part.CarFill:
                {
                    int owner = reader.ReadUInt16();
                    ushort id = reader.ReadUInt16();
                    if (owner == Fort.Me && FortCars.Find(owner, id) is FortCar car && Array.IndexOf(car.Others, actor) >= 0 && peer.fills.Try(1f, 1f, 0.2f))
                        FortCars.Fill(id);
                    return;
                }

                case Part.Swing:
                {
                    bool animated = reader.ReadBoolean();
                    if (Effect(peer))
                        FortMining.Swing(actor, animated);
                    return;
                }
                case Part.Strike:
                {
                    FortStrike strike = new FortStrike { point = ReadPoint(reader), normal = ReadSmall(reader), surface = reader.ReadByte(), critical = reader.ReadByte(), broke = reader.ReadBoolean() };
                    if (strike.surface > FortStrike.Nothing || !Near(peer, strike.point, 8f) || !Effect(peer))
                        return;
                    strike.normal = Vector3.ClampMagnitude(strike.normal, 1f);
                    FortMining.Strike(actor, strike);
                    return;
                }
                case Part.ChestAsk:
                {
                    ushort id = reader.ReadUInt16();
                    if (Fort.Chests && peer.chests && peer.player.alive && FortChests.OpenSince.Count < MostChests && peer.asks.Try(1f, 10f, 1f) && AtChest(peer, id))
                        FortChests.Decide(id, actor);
                    return;
                }
                case Part.ChestOpened:
                {
                    ushort id = reader.ReadUInt16();
                    int by = reader.ReadUInt16();
                    if (FindHost() != actor || FortChests.OpenSince.Count >= MostChests || !peer.rules.Try(1f, 100f, 10f))
                        return;
                    // The loot comes out where you are, so only of a chest you wanted yourself
                    FortChests.Open(id, by != Fort.Me || Asked(askedChests, id) ? by : -1);
                    return;
                }
                case Part.ChestFilled:
                {
                    ushort id = reader.ReadUInt16();
                    if (FindHost() == actor)
                        FortChests.Close(id);
                    return;
                }
                case Part.ChestsNow:
                {
                    int round = reader.ReadUInt16(), count = reader.ReadByte(), open = reader.ReadByte();
                    // Whoever has the chests on for longer knows what is open, even when you are the host from now on
                    bool listen = Fort.Chests && peer.chests && (FindHost() == actor || FindHost() == Fort.Me && now < Mathf.Max(chestsAt, enteredAt) + 15f);
                    if (listen)
                        Rules(peer, round, count);
                    for (int i = 0; i < open; i++)
                    {
                        ushort id = reader.ReadUInt16();
                        float since = reader.ReadUInt16();
                        if (!listen || FortChests.Round != round || FortChests.OpenSince.ContainsKey(id) || FortChests.OpenSince.Count >= MostChests || !peer.rules.Try(1f, 100f, 10f))
                            continue;
                        FortChests.Open(id, -1);
                        FortChests.OpenSince[id] = Time.time - since;
                    }
                    return;
                }
                case Part.ChestPlaces:
                {
                    int round = reader.ReadUInt16(), count = reader.ReadByte(), zone = reader.ReadByte(), many = reader.ReadByte();
                    List<FortSpots.Spot> spots = new List<FortSpots.Spot>();
                    HashSet<ushort> ids = new HashSet<ushort>();
                    for (int i = 0; i < many; i++)
                    {
                        FortSpots.Spot spot = new FortSpots.Spot { id = reader.ReadUInt16(), position = ReadPoint(reader), yaw = reader.ReadByte() / 255f * 360f };
                        if (spot.id >> 10 == zone && ids.Add(spot.id))
                            spots.Add(spot);
                    }
                    if (many > 60 || !Fort.Chests || FindHost() != actor || round != FortChests.Round || count != FortChests.Count || !Enum.IsDefined(typeof(GTZone), (GTZone)zone) || !peer.places.Try(1f, 6f, 0.5f))
                        return;
                    Places();
                    told[zone] = spots;
                    Compare(zone);
                    return;
                }
                case Part.Drop:
                {
                    ushort id = reader.ReadUInt16();
                    byte kind = reader.ReadByte(), type = reader.ReadByte();
                    int count = Mathf.Clamp(reader.ReadUInt16(), 1, 999), loaded = reader.ReadByte(), length = reader.ReadByte(), already = 0;
                    if (length > 32)
                        throw new System.IO.InvalidDataException("Item name too long");
                    string item = length == 0 ? null : Encoding.ASCII.GetString(reader.ReadBytes(length));
                    Vector3 position = ReadPoint(reader), velocity = Vector3.ClampMagnitude(ReadSmall(reader), 15f);
                    foreach (FortDrop drop in FortLoot.Drops)
                        if (drop.owner == actor)
                            already++;
                    // Too many would push yours out
                    if (FortLoot.Drops.Count >= 100)
                        return;
                    if (kind == (byte)FortLootKind.Mats)
                        count = Mathf.Min(count, Fort.MostMats);
                    else if (kind == (byte)FortLootKind.Item)
                    {
                        if (item == null || !Fort.Items.TryGetValue(item, out FortItemDef def))
                            return;
                        count = Mathf.Min(count, def.stack);
                    }
                    if (peer.chests && kind <= (byte)FortLootKind.Mats && already < MostDrops && (now < peer.joinedAt + 20f || now < chestsAt + 20f || Near(peer, position, 12f)) && peer.drops.Try(1f, 60f, 6f))
                        FortLoot.Place(actor, id, (FortLootKind)kind, item, type, count, loaded, position, velocity);
                    return;
                }
                case Part.DropAsk:
                {
                    int owner = reader.ReadUInt16();
                    ushort id = reader.ReadUInt16();
                    if (owner != Fort.Me || !peer.chests || !peer.player.alive || !peer.asks.Try(1f, 10f, 4f))
                        return;
                    foreach (FortDrop drop in FortLoot.Drops)
                        if (drop.owner == owner && drop.id == id)
                        {
                            if (Near(peer, drop.position, 8f))
                                FortLoot.Answer(id, actor);
                            return;
                        }
                    return;
                }
                case Part.DropTaken:
                {
                    ushort id = reader.ReadUInt16();
                    int by = reader.ReadUInt16();
                    FortLoot.Take(actor, id, by != 0 && (by != Fort.Me || Asked(askedDrops, (actor, id))) ? by : -1);
                    return;
                }
                default:
                    throw new System.IO.InvalidDataException($"No part {part}");
            }
        }

        private static void Rules(Peer peer, int round, int count)
        {
            // Everybody has to look for new places, which takes a while
            if ((round != FortChests.Round || count != FortChests.Count) && count >= 1 && count <= 60 && peer.swaps.Try(2f, 8f, 4f))
                FortChests.SetRules(round, count);
        }

        private static void ReadStatus(Peer peer, BinaryReader reader)
        {
            byte flags = reader.ReadByte();
            int look = reader.ReadByte() - 1, carOwner = reader.ReadUInt16();
            ushort carId = reader.ReadUInt16();
            int seat = reader.ReadByte(), length = reader.ReadByte();
            byte[] name = reader.ReadBytes(length);
            int round = reader.ReadUInt16(), chests = reader.ReadByte();
            byte health = reader.ReadByte(), shield = reader.ReadByte();
            if (length > 32)
                throw new System.IO.InvalidDataException("Item name too long");
            if (!peer.statuses.Try(1f, 30f, 20f))
                return;

            FortPlayer player = peer.player;
            player.healthOn = (flags & 1) != 0;
            player.alive = !player.healthOn || (flags & 2) != 0;
            player.health = player.alive ? Mathf.Min(health, 100f) : 0f;
            player.shield = player.alive ? Mathf.Min(shield, 100f) : 0f;
            if (!player.healthOn)
                FortBars.Hide(player.rig);
            peer.grip = (byte)(flags & 4);
            bool hasChests = (flags & 8) != 0;
            // They could not take your loot and open chests before
            if (hasChests && !peer.chests && !waiting.ContainsKey(peer.actor))
                waiting[peer.actor] = synced.TryGetValue(peer.actor, out float at) ? at + SyncAgain : Time.unscaledTime;
            float now = Time.unscaledTime, mine = Mathf.Max(chestsAt, enteredAt) + 15f;
            if (hasChests && !peer.chests)
                peer.chestsAt = now;
            peer.chests = hasChests;
            // Someone who only just turned them on can be the host, but has to hear from you first which round it is
            int host = hasChests && Fort.Chests ? FindHost() : 0;
            if (host == peer.actor && (now < mine || now > peer.chestsAt + 5f) || host == Fort.Me && now < mine && round > FortChests.Round)
                Rules(peer, round, chests);
            if (look >= FortMining.LookNames.Length)
                look = -1;
            string held = length == 0 ? null : Encoding.ASCII.GetString(name);
            // They say it again every 2 seconds, so one that comes too fast is only late
            if (look == peer.look && held == peer.held || peer.swaps.Try(1f, 8f, 4f))
            {
                peer.look = look;
                FortMining.Equip(peer.actor, look);
                Take(peer, held);
            }
            Seat(peer, carOwner, carId, seat);
        }

        /// <summary>Everyone keeps saying where they sit, so it comes out right for those who join later or missed it.</summary>
        private static void Seat(Peer peer, int owner, ushort id, int seat)
        {
            FortCar car = owner == 0 ? null : FortCars.Find(owner, id);
            if (car == null || seat >= car.Others.Length)
            {
                FortCars.Stand(peer.actor);
                return;
            }
            if (car.Others[seat] == peer.actor || !Near(peer, car.Center, 10f))
                return;
            float now = Time.unscaledTime;
            bool mine = FortCars.Riding == car && FortCars.Seat == seat;
            int there = mine ? Fort.Me : car.Others[seat];
            // When two sit down at once the lower actor number gets it, and nobody can be pushed out later
            if (there >= 0 && (there < peer.actor || now > (mine ? satAt : peers.TryGetValue(there, out Peer other) ? other.satAt : -9f) + 1.5f))
                return;
            peer.satAt = now;
            FortCars.Sit(owner, id, seat, peer.actor);
        }

        private static Vector3Int ReadCell(BinaryReader reader) => new Vector3Int(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16());

        private static void ReadPiece(Peer peer, BinaryReader reader)
        {
            ushort id = reader.ReadUInt16();
            byte look = reader.ReadByte(), shape = reader.ReadByte();
            Vector3Int cell = ReadCell(reader);
            float health = reader.ReadUInt16(), age = reader.ReadByte() / 8f, now = Time.unscaledTime;
            int mat = look & 3, turn = look >> 2 & 3;
            if (mat > (int)FortMat.Metal || shape >= FortGrid.Shapes.Count || FortPieces.Find(peer.actor, id) != null || !peer.builds.Try(1f, 300f, 150f))
                return;
            int count = 0;
            foreach (FortPiece piece in FortPieces.All)
                if (piece.owner == peer.actor)
                    count++;
            if (count >= FortPieces.Most)
                return;
            // Two people can build the same thing at once, but nobody can build over what already stood there
            FortPiece there = FortPieces.At(FortGrid.Slot(FortGrid.Shapes[shape].kind, cell, turn));
            if (there != null && Time.time > there.placedAt + 3f && now > peer.joinedAt + 15f && now > enteredAt + 15f)
                return;
            FortPieces.Place(peer.actor, id, (FortMat)mat, shape, cell, turn, Mathf.Clamp(health, 1f, FortGrid.MaxHealth((FortMat)mat, FortGrid.Shapes[shape].size)), age);
        }

        private static void ReadCar(Peer peer, BinaryReader reader)
        {
            ushort id = reader.ReadUInt16();
            byte kind = reader.ReadByte();
            FortCarState state = new FortCarState { position = ReadPoint(reader), rotation = ReadRotation(reader), velocity = Vector3.ClampMagnitude(ReadSmall(reader), 40f), steer = Mathf.Clamp(reader.ReadSByte(), -60, 60), rpm = ReadNumber(reader, 0f, 1.5f), fuel = Mathf.Min(reader.ReadByte(), 100) };
            float health = reader.ReadUInt16();
            state.gear = reader.ReadByte();
            byte flags = reader.ReadByte();
            if (kind >= FortCarKind.All.Length || peer.goneCars.Contains(id))
                return;
            state.health = Mathf.Min(health, FortCarKind.All[kind].health);
            state.running = (flags & 1) != 0;
            state.boosting = (flags & 2) != 0;
            state.braking = (flags & 4) != 0;
            state.skidding = (flags & 8) != 0;
            state.horn = (flags & 16) != 0;

            FortCar car = FortCars.Find(peer.actor, id);
            if (car == null)
            {
                if (peer.things.Try(1f, 40f, 5f))
                    FortCars.Place(peer.actor, id, kind, state.position, state.rotation);
            }
            // A car that jumps does not take you along
            else if (car == FortCars.Riding && (car.transform.position - state.position).sqrMagnitude > 64f)
                FortCars.Leave();
            FortCars.SetState(peer.actor, id, state);
        }

        private static void ReadHit(Peer peer, BinaryReader reader)
        {
            int victim = reader.ReadUInt16(), attacker = reader.ReadUInt16();
            byte weapon = reader.ReadByte();
            float damage = ReadNumber(reader, 0f, 500f), now = Time.unscaledTime;
            Vector3 push = ReadSmall(reader);
            byte flags = reader.ReadByte();
            if (victim != Fort.Me || !Fort.Health || !Fort.Alive || !Fights(peer) || peer.player.rig == null || !(damage > 0f))
                return;

            Vector3 me = ToyPlayer.Head;
            bool head = (flags & 1) != 0, blast = (flags & 2) != 0;
            float most, perSecond, reach;
            string name;
            FortGun gun = weapon < FortGuns.Ids.Length ? FortGuns.GunOf(FortGuns.Ids[weapon], out int index) : FortGuns.GunOf(null, out index);
            if (gun != null)
            {
                name = FortGuns.Ids[weapon];
                most = gun.cap != null ? gun.cap[index] : gun.damage[index] * (head ? gun.head : 1f);
                perSecond = gun.rate * gun.burst;
                blast = gun.flight == FortFlight.Rocket || gun.flight == FortFlight.Grenade;
                reach = gun.flight == FortFlight.Sniper ? 700f : gun.Reach * Fort.World + 10f;
                // Something of theirs has to have gone off next to you
                if (blast && (now > peer.boomAt + 1f || (peer.boom - me).sqrMagnitude > 16f))
                    return;
            }
            else if (weapon == Pickaxe)
            {
                name = "Pickaxe";
                most = 20f;
                perSecond = 1.8f;
                reach = 5f;
                blast = false;
            }
            else if (weapon >= FirstCar && weapon < FirstCar + FortCarKind.All.Length)
            {
                name = FortCarKind.All[weapon - FirstCar].name;
                most = 80f;
                perSecond = 2f;
                reach = 1000f;
                if (!CarNear(peer, me, now, ref attacker))
                    return;
            }
            else
                return;
            if (weapon < FirstCar || blast)
                attacker = peer.actor;
            if (!Near(peer, me, reach))
                return;

            Allowance allowance = peer.weapons.TryGetValue(weapon, out Allowance before) ? before : default;
            damage = allowance.Take(Mathf.Min(damage, most), most * Mathf.Max(1f, perSecond * 0.5f), most * perSecond * 1.2f);
            peer.weapons[weapon] = allowance;
            damage = peer.damage.Take(damage, 450f, 450f);
            if (damage < 0.5f)
                return;

            // Bullets only nudge, like in the game. Blasts, pickaxes and cars really move you
            push = Vector3.ClampMagnitude(gun != null && !blast ? push * 0.2f : push, 12f);
            float force = push.magnitude;
            if (force > 0.01f && FortCars.Riding == null)
                ToyPlayer.Push(push * (pushes.Take(force, 14f, 10f) / force));
            Fort.HurtMe(new FortHit { damage = damage, point = me, push = push, head = head, blast = blast, pickaxe = weapon == Pickaxe, from = attacker, weapon = name });
        }

        /// <summary>If a car of theirs is next to you, or was until it blew up. The one at the wheel gets the credit.</summary>
        private static bool CarNear(Peer peer, Vector3 me, float now, ref int attacker)
        {
            foreach (FortCar car in FortCars.All)
                if (car.Owner == peer.actor && (car.transform.position - me).sqrMagnitude < 64f)
                {
                    if (attacker != car.Others[0] || !peers.TryGetValue(attacker, out Peer driver))
                        attacker = peer.actor;
                    else if (!Fights(driver))
                        return false;
                    return true;
                }
            attacker = peer.actor;
            return now < peer.wreckAt + 1f && (peer.wreck - me).sqrMagnitude < 36f;
        }
        #endregion
    }
}
