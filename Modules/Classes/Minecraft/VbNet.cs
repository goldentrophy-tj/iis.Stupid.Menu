/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/VbNet.cs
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

using iiMenu.Modules.Classes.Minecraft.Blocks;
using iiMenu.Modules.Classes.Minecraft.Mobs;
using iiMenu.Modules.Classes.Toys;
using ExitGames.Client.Photon;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using System.IO;
using InvalidDataException = System.IO.InvalidDataException;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft
{
    /// <summary>Makes one Minecraft world for everyone in the room who is on the same map and has this on. One of them hosts and is the only one who changes it. All have a full copy, so the next one goes on when the host leaves.</summary>
    public static class VbNet
    {
        private const string Command = "minecraft";
        private const byte Version = 9, Hello = 1, HelloBack = 2, Bye = 3, Data = 4;
        private const float Interval = 0.1f, StatusEvery = 2f, Silence = 12f, LookFor = 3f, SyncAgain = 10f, SyncWait = 25f, CheckEvery = 5f;
        private const int LargestPacket = 1400, FullPacket = 1000, PieceSize = 1000, MostQueued = 2000, MostActs = 200;
        private const int BlobChunks = 12, BlobFrom = 12 * 1024, MostBlob = 32 * 1024, SealedCells = 250, OnlyDug = 1 << 15;
        private const float SlingerDamage = 8f, SwingPower = 1.5f, DigSlack = 0.65f, NearMe = 4f, LitSpeed = 16f;

        private enum Part : byte
        {
            Status = 1,
            Cells = 10, Box, Drop, Gone, Given, Hurt, Blast, Lit, Mobs, Check,
            SyncStart = 20, Piece, SyncEnd, Broke,
            Act = 30,
            Vehicles = 40,
            Shop = 50
        }

        private enum State : byte { Looking, Waiting, Syncing, Guest, Hosting }

        /// <summary>How much of something someone may still do. It fills up again over time.</summary>
        private struct Allowance
        {
            private float left, at;

            public bool Try(float wanted, float most, float perSecond)
            {
                float now = Time.unscaledTime;
                left = at == 0f ? most : Mathf.Min(most, left + (now - at) * perSecond);
                at = Mathf.Max(now, 0.001f);
                if (left < wanted)
                    return false;
                left -= wanted;
                return true;
            }
        }

        private sealed class Peer
        {
            public int actor, host = -1, before = -1;
            public uint map;
            public bool inWorld, hosting, creative, hunted, live, stale, dud, knownStatus, knownMobs;
            public ushort statusSeq, mobSeq;
            public float heardAt, rigAt, syncedAt = -99f, dugUntil;
            public VRRig rig;
            public Allowance acts, places, drops, pours, lights, hits, mobs, hurts, blasts, rides;
            public bool OnMap => map == VbNet.map && map != 0;
        }

        private static readonly Dictionary<int, Peer> peers = new Dictionary<int, Peer>();
        private static readonly Dictionary<int, Allowance> packets = new Dictionary<int, Allowance>();
        private static readonly Dictionary<int, float> greeted = new Dictionary<int, float>(), asked = new Dictionary<int, float>();
        private static readonly Dictionary<int, int> bad = new Dictionary<int, int>();
        private static readonly HashSet<int> answers = new HashSet<int>(), asks = new HashSet<int>();
        /// <summary>Who went quiet while they were in the world you host. What changed since then did not reach them.</summary>
        private static readonly HashSet<int> missed = new HashSet<int>();
        private static readonly List<int> old = new List<int>();

        private static readonly Queue<byte[]> certain = new Queue<byte[]>(), acts = new Queue<byte[]>();
        private static readonly MemoryStream packet = new MemoryStream(), message = new MemoryStream();
        private static readonly BinaryWriter packing = new BinaryWriter(packet), writing = new BinaryWriter(message);

        // Only where something changed is kept. What is there gets read when it is sent, so it is always the newest
        private static readonly Queue<Vector3Int> dirty = new Queue<Vector3Int>(), dirtyBoxes = new Queue<Vector3Int>();
        private static readonly HashSet<Vector3Int> dirtySet = new HashSet<Vector3Int>(), dirtyBoxSet = new HashSet<Vector3Int>(), again = new HashSet<Vector3Int>();
        private static readonly Queue<VbLit> lits = new Queue<VbLit>();
        private static readonly Dictionary<ushort, (VbMobState state, float at)> sentMobs = new Dictionary<ushort, (VbMobState, float)>();

        private static readonly Queue<Vector3Int> syncChunks = new Queue<Vector3Int>(), syncBoxes = new Queue<Vector3Int>();
        private static readonly Queue<int> syncDrops = new Queue<int>();
        private static int[] syncTo = Array.Empty<int>();
        private static byte[] blob;
        private static int blobAt;
        private static bool syncing, syncTurn;

        // A piece of the world that is coming in
        private static readonly MemoryStream coming = new MemoryStream();
        /// <summary>Blocks that wait until you are out of the way.</summary>
        private static readonly Dictionary<Vector3Int, ushort> held = new Dictionary<Vector3Int, ushort>();
        private static readonly Dictionary<Vector3Int, float> placed = new Dictionary<Vector3Int, float>();
        private static readonly List<Vector3Int> touched = new List<Vector3Int>(), near = new List<Vector3Int>();
        private static readonly Queue<Vector3Int> open = new Queue<Vector3Int>();
        private static readonly HashSet<Vector3Int> seen = new HashSet<Vector3Int>();

        private static State state;
        private static int[] targets = Array.Empty<int>();
        private static byte[] sentStatus = Array.Empty<byte>();
        private static ulong sum;
        private static uint map;
        private static string room, mapName = "";
        private static ushort statusSeq, mobSeq;
        private static int checkFails, mobFrom, vehicleFrom;
        private static float sendAt, statusAt, answerAt, joinAt = -9f, tidyAt, lookUntil, stateAt, lostAt, checkAt, ignoreChecks, heldAt;
        private static bool on, friendsOnly, wantsHello, giving, toldVersion;
        private static Action<int, VbStack> give;

        private static bool off;

        public static bool Off
        {
            get => off;
            set
            {
                off = value;
                if (value)
                    Disable();
                else if (VbGame.On)
                    Enable();
            }
        }

        /// <summary>Who may change the world while you host it: 0 everyone, 1 friends, 2 only you.</summary>
        public static int Permission;
        /// <summary>Actor number of who runs the world. That is you when you play alone.</summary>
        public static int Host { get; private set; }

        public static bool FriendsOnly
        {
            get => friendsOnly;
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

        /// <summary>The world of someone else is on its way.</summary>
        internal static bool Joining => on && (state == State.Waiting || state == State.Syncing);

        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;
        private static bool Allowed(int actor) => !friendsOnly || IsFriend(actor);
        private static bool IsFriend(int actor) => PhotonNetwork.CurrentRoom.GetPlayer(actor) is Player player && Friends.IsPlayerFriend(player);
        private static readonly Func<int> Me = () => on && InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 0;
        private static readonly Action<int, VbStack> GiveTo = Hand;

        #region On and off
        public static void Enable()
        {
            if (on)
                return;
            on = true;
            room = null;
            if (VbWorld.Give != GiveTo)
                give = VbWorld.Give;
            VbWorld.Give = GiveTo;
            VbWorld.Me = Me;
            VbWorld.SendToHost = Ask;
            VbMobs.OtherPlayers = AddPlayers;
            ManagerRegistry.NetworkingClient.EventReceived += Receive;
        }

        public static void Disable()
        {
            if (!on)
                return;
            ManagerRegistry.NetworkingClient.EventReceived -= Receive;
            Leave();
            Listen(false);
            NewRoom("");
            on = false;
            map = 0;
            mapName = "";
            if (VbWorld.Give == GiveTo)
                VbWorld.Give = give;
            VbWorld.Me = () => 0;
            VbWorld.SendToHost = null;
            VbMobs.OtherPlayers = null;
        }

        private static void Listen(bool listen)
        {
            VbWorld.Changed -= OnChanged;
            VbWorld.DugChanged -= OnDug;
            VbWorld.Filled -= OnFilled;
            VbWorld.Cleared -= OnCleared;
            VbWorld.BoxChanged -= OnBox;
            VbWorld.DropAdded -= OnDrop;
            VbWorld.DropGone -= OnDropGone;
            VbWorld.Exploded -= OnBlast;
            VbTnt.Changed -= OnLit;
            VbMobs.HurtPlayer -= OnHurt;
            VbBrewing.Broke -= OnBroke;
            if (!listen)
                return;
            VbWorld.Changed += OnChanged;
            VbWorld.DugChanged += OnDug;
            VbWorld.Filled += OnFilled;
            VbWorld.Cleared += OnCleared;
            VbWorld.BoxChanged += OnBox;
            VbWorld.DropAdded += OnDrop;
            VbWorld.DropGone += OnDropGone;
            VbWorld.Exploded += OnBlast;
            VbTnt.Changed += OnLit;
            VbMobs.HurtPlayer += OnHurt;
            VbBrewing.Broke += OnBroke;
            sum = 0;
            foreach (VbChunk chunk in VbWorld.Chunks.Values)
                sum ^= SumOf(chunk);
        }

        public static void Update()
        {
            if (!on || !ToyPlayer.Ready)
                return;
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now != room)
            {
                NewRoom(now);
                wantsHello = true;
            }
            string there = VbGame.On && now != "" ? VbSave.Map : "";
            if (there != mapName)
            {
                Listen(there != "");
                Depart();
                mapName = there;
                map = there == "" ? 0 : Hash(there);
            }
            Tidy();
            if (map != 0)
            {
                Decide();
                Release();
            }
            Flush();
        }

        private static uint Hash(string text)
        {
            uint hash = 2166136261;
            foreach (char letter in text)
                hash = (hash ^ letter) * 16777619;
            return hash == 0 ? 1 : hash;
        }

        private static ulong Mix(Vector3Int cell, ushort value) => value == 0 ? 0 : Mix(cell.x, cell.y, cell.z, value);

        private static ulong Mix(int x, int y, int z, ushort value)
        {
            ulong mixed = (ushort)x | (ulong)(ushort)y << 16 | (ulong)(ushort)z << 32 | (ulong)value << 48;
            mixed = (mixed ^ mixed >> 30) * 0xbf58476d1ce4e5b9;
            mixed = (mixed ^ mixed >> 27) * 0x94d049bb133111eb;
            return mixed ^ mixed >> 31;
        }

        /// <summary>What the events of a cell leave in the sum besides what is there now: what its realm had, or that the map was dug.</summary>
        private static ulong Before(Vector3Int cell, bool dug) => VbRealm.Of(cell) is VbRealm realm ? Mix(cell, realm.At(cell.x, cell.y, cell.z)) : dug ? Mix(cell, VbWorld.DugBit) : 0;

        private static ulong SumOf(VbChunk chunk, bool blocks = true)
        {
            ulong all = 0;
            Vector3Int start = chunk.at * VbChunk.Size;
            bool map = VbRealm.Of(start) == null;
            for (int i = 0; i < VbChunk.Cells; i++)
            {
                if (chunk.filled == 0 && (chunk.holes == 0 || chunk.dug[i >> 6] == 0))
                {
                    i |= 63;
                    continue;
                }
                bool dug = chunk.Dug(i);
                if (blocks && chunk.cells[i] != 0 || dug && !map)
                    all ^= Mix(chunk.CellOf(i), chunk.cells[i]) ^ Before(chunk.CellOf(i), dug);
                else if (dug)
                    all ^= Mix(start.x + (i & 15), start.y + (i >> 4 & 15), start.z + (i >> 8), VbWorld.DugBit);
            }
            return all;
        }

        private static void NewRoom(string name)
        {
            room = name;
            toldVersion = false;
            foreach (int actor in peers.Keys.ToArray())
                Forget(actor);
            packets.Clear();
            greeted.Clear();
            asked.Clear();
            bad.Clear();
            answers.Clear();
            asks.Clear();
            Depart();
        }

        private static void Leave()
        {
            if (InRoom && targets.Length > 0)
                Raise(new[] { Version, Bye }, targets, true);
            foreach (int actor in peers.Keys.ToArray())
                Forget(actor);
            Depart();
        }

        /// <summary>Out of the shared world and back to your own.</summary>
        private static void Depart()
        {
            while (acts.Count > 0)
                Refund(acts.Dequeue());
            certain.Clear();
            EmptyChanges();
            held.Clear();
            placed.Clear();
            missed.Clear();
            sentMobs.Clear();
            coming.SetLength(0);
            lostAt = ignoreChecks = 0f;
            checkFails = 0;
            foreach (Peer peer in peers.Values)
            {
                peer.live = peer.stale = peer.dud = false;
                peer.syncedAt = -99f;
            }
            Look();
            if (!VbSave.Visiting)
                return;
            VbMobs.Clear();
            VbSave.EndVisit();
        }

        private static void Look()
        {
            state = State.Looking;
            stateAt = Time.unscaledTime;
            lookUntil = stateAt + LookFor;
            VbWorld.Hosting = true;
            Host = Me();
        }

        private static void EmptyChanges()
        {
            dirty.Clear();
            dirtySet.Clear();
            dirtyBoxes.Clear();
            dirtyBoxSet.Clear();
            lits.Clear();
            EndSync();
        }

        private static void EndSync()
        {
            syncing = false;
            syncTo = Array.Empty<int>();
            syncChunks.Clear();
            syncBoxes.Clear();
            syncDrops.Clear();
            again.Clear();
            blob = null;
        }

        private static void Tidy()
        {
            if (Time.unscaledTime < tidyAt || !InRoom)
                return;
            tidyAt = Time.unscaledTime + 1f;
            old.Clear();
            foreach (Peer peer in peers.Values)
                if (PhotonNetwork.CurrentRoom.GetPlayer(peer.actor) == null || !Allowed(peer.actor) || Time.unscaledTime > peer.heardAt + Silence)
                    old.Add(peer.actor);
            foreach (int actor in old)
            {
                Forget(actor);
                // Two games that froze for long enough would both wait for the other one forever
                wantsHello |= PhotonNetwork.CurrentRoom.GetPlayer(actor) != null;
            }
            if (sentMobs.Count > 200)
                sentMobs.Clear();
            if (placed.Count > 100)
                placed.Clear();
        }

        private static Peer Meet(int actor)
        {
            if (peers.TryGetValue(actor, out Peer peer))
                return peer;
            peers[actor] = peer = new Peer { actor = actor, heardAt = Time.unscaledTime, stale = missed.Remove(actor) };
            Logs.Log($"Minecraft found player {actor}");
            targets = peers.Keys.ToArray();
            return peer;
        }

        private static void Forget(int actor)
        {
            answers.Remove(actor);
            asks.Remove(actor);
            VbGear.Others.Remove(actor);
            VbPumpkin.Others.Remove(actor);
            if (!peers.TryGetValue(actor, out Peer peer))
                return;
            if (peer.live && state == State.Hosting)
                missed.Add(actor);
            peers.Remove(actor);
            targets = peers.Keys.ToArray();
        }

        private static bool HeadOf(Peer peer, out Vector3 head, out float scale)
        {
            if (peer.rig == null || Time.unscaledTime > peer.rigAt)
            {
                peer.rigAt = Time.unscaledTime + 1f;
                Player player = PhotonNetwork.CurrentRoom.GetPlayer(peer.actor);
                peer.rig = player == null ? null : Players.GetVRRigFromPlayer(player);
            }
            head = default;
            scale = 1f;
            if (peer.rig == null || peer.rig.headMesh == null)
                return false;
            head = peer.rig.headMesh.transform.position;
            scale = Mathf.Clamp(peer.rig.scaleFactor, 0.05f, 4f);
            return true;
        }

        internal static VRRig RigOf(int actor) => peers.TryGetValue(actor, out Peer peer) && HeadOf(peer, out _, out _) ? peer.rig : null;

        private static Vector3 LookOf(Peer peer) => VbPumpkin.Others.Contains(peer.actor) ? default : peer.rig.headMesh.transform.forward;

        private static void AddPlayers(List<VbTarget> to)
        {
            if (state != State.Hosting)
                return;
            foreach (Peer peer in peers.Values)
                if (peer.hunted && Following(peer) && HeadOf(peer, out Vector3 head, out _))
                    to.Add(new VbTarget(peer.actor, head, false, LookOf(peer)));
        }

        /// <summary>Everyone else in the world you host.</summary>
        internal static void Rigs(Action<int, VRRig, Vector3, float> see)
        {
            if (state != State.Hosting)
                return;
            foreach (Peer peer in peers.Values)
                if (Following(peer) && HeadOf(peer, out Vector3 head, out float scale))
                    see(peer.actor, peer.rig, head, scale);
        }
        #endregion

        #region Who hosts
        /// <summary>True when this is so for everyone in the world you host.</summary>
        internal static bool All(Func<int, bool> test) => test(Me()) && peers.Values.All(peer => !Following(peer) || test(peer.actor));

        private static bool Following(Peer peer) => peer.OnMap && peer.live && !peer.stale && peer.inWorld && peer.host == Host;

        /// <summary>A host stays the host until they leave. Then the one with the lowest number who is in the same world goes on. When two worlds meet, the lower number wins.</summary>
        private static void Decide()
        {
            float now = Time.unscaledTime;
            Peer claims = null;
            foreach (Peer peer in peers.Values)
                if (peer.OnMap && peer.hosting && !peer.dud && (claims == null || peer.actor < claims.actor))
                    claims = peer;
            Peer host = peers.TryGetValue(Host, out Peer there) && there.OnMap && there.hosting && !there.dud ? there : null;
            if (host != null && (state == State.Syncing || state == State.Guest))
                VbWorld.Creative = host.creative;

            switch (state)
            {
                case State.Looking:
                    if (claims != null)
                        Follow(claims);
                    else if (now > lookUntil)
                        Claim();
                    return;
                case State.Waiting:
                    if (host != null && now < stateAt + SyncWait)
                        return;
                    if (host != null)
                        host.dud = true;
                    Look();
                    return;
                case State.Syncing:
                    if (host != null && now < stateAt + SyncWait)
                        return;
                    Depart();
                    if (host != null)
                        host.dud = true;
                    return;
                case State.Guest:
                    if (host != null)
                    {
                        lostAt = 0f;
                        return;
                    }
                    if (lostAt == 0f)
                        lostAt = now;
                    if (claims != null)
                    {
                        if (claims.before != Host)
                        {
                            Follow(claims);
                            return;
                        }
                        // They go on with the same world that you have
                        Host = claims.actor;
                        lostAt = 0f;
                        return;
                    }
                    int ahead = 0, me = Me();
                    foreach (Peer peer in peers.Values)
                        if (peer.OnMap && peer.inWorld && peer.host == Host && peer.actor < me)
                            ahead++;
                    if (now > lostAt + 0.3f + ahead * LookFor)
                        Claim();
                    return;
                case State.Hosting:
                    if (claims != null && claims.actor < Me())
                    {
                        Follow(claims);
                        return;
                    }
                    foreach (Peer peer in peers.Values)
                        if (peer.OnMap && peer.inWorld && peer.host == Host && !peer.stale)
                            peer.live = true;
                    return;
            }
        }

        private static void Claim()
        {
            foreach (Peer peer in peers.Values)
            {
                peer.live = state == State.Guest && peer.OnMap && peer.inWorld && peer.host == Host;
                peer.stale = false;
            }
            EmptyChanges();
            missed.Clear();
            sentMobs.Clear();
            state = State.Hosting;
            stateAt = Time.unscaledTime;
            Host = Me();
            VbWorld.Hosting = true;
            lostAt = statusAt = 0f;
            checkAt = stateAt + 1f;
            while (acts.Count > 0)
                Refund(acts.Dequeue());
        }

        private static void Follow(Peer peer)
        {
            EmptyChanges();
            certain.Clear();
            state = State.Waiting;
            stateAt = Time.unscaledTime;
            Host = peer.actor;
            Logs.Log($"Minecraft joins the world of player {Host}");
            lostAt = statusAt = 0f;
        }
        #endregion

        #region What changes here
        private static bool Tells
        {
            get
            {
                if (state == State.Hosting)
                    foreach (Peer peer in peers.Values)
                        if (peer.live && peer.OnMap)
                            return true;
                return false;
            }
        }

        private static void OnChanged(Vector3Int cell, ushort before, ushort now)
        {
            sum ^= Mix(cell, before) ^ Mix(cell, now);
            if (!Tells)
                return;
            if (dirtySet.Add(cell))
                dirty.Enqueue(cell);
            if (blob != null)
                again.Add(cell);
        }

        private static void OnDug(Vector3Int cell, bool now) => OnChanged(cell, 0, VbWorld.DugBit);

        // Only worlds that are opened come like this, and then everyone is sent all of it anyway
        private static void OnFilled(VbChunk chunk)
        {
            sum ^= SumOf(chunk, false);
        }

        private static void OnCleared()
        {
            sum = 0;
            if (state != State.Hosting)
                return;
            // Another world is open now, so everyone needs all of it
            EmptyChanges();
            byte[][] personal = certain.Where(one => one[0] == (byte)Part.Given || one[0] == (byte)Part.Hurt || one[0] == (byte)Part.Shop).ToArray();
            certain.Clear();
            foreach (byte[] one in personal)
                certain.Enqueue(one);
            foreach (Peer peer in peers.Values)
            {
                peer.live = false;
                peer.stale = true;
                peer.syncedAt = -99f;
            }
        }

        private static void OnBox(Vector3Int cell)
        {
            if (Tells && dirtyBoxSet.Add(cell))
                dirtyBoxes.Enqueue(cell);
        }

        private static void WriteDrop(VbDrop drop)
        {
            Begin(Part.Drop);
            writing.Write(drop.id);
            VbWorld.WriteStack(writing, drop.stack);
            Write(drop.position);
            writing.Write(Mathf.Clamp(drop.age, 0f, VbWorld.DropLife));
        }

        private static void OnDrop(VbDrop drop)
        {
            if (!Tells)
                return;
            WriteDrop(drop);
            End();
        }

        private static void OnDropGone(int id, int actor)
        {
            if (!Tells)
                return;
            Begin(Part.Gone);
            writing.Write(id);
            writing.Write(actor);
            End();
        }

        private static void OnBlast(Vector3 center, float reach, float damage)
        {
            if (!Tells)
                return;
            Begin(Part.Blast);
            Write(center);
            writing.Write(reach);
            writing.Write(damage);
            End();
        }

        private static void OnBroke(Vector3 point, VbStack potion)
        {
            if (!Tells)
                return;
            Begin(Part.Broke);
            Write(point);
            VbWorld.WriteStack(writing, potion);
            End();
        }

        private static void OnLit(VbLit one)
        {
            if (Tells && !lits.Contains(one))
                lits.Enqueue(one);
        }

        private static void OnHurt(int actor, float damage, string cause, Vector3 push)
        {
            if (state != State.Hosting || actor == Me() || !peers.ContainsKey(actor))
                return;
            Begin(Part.Hurt);
            writing.Write(actor);
            writing.Write(damage);
            Write(push);
            writing.Write(VbSave.Clean(cause));
            End();
        }

        internal static void Tell(int actor, VbShop shop)
        {
            if (state != State.Hosting || actor == Me() || !peers.ContainsKey(actor))
                return;
            Begin(Part.Shop);
            writing.Write(actor);
            shop.Write(writing);
            End();
        }

        // VbPlayer may have wrapped this or be wrapped by it, so it must not go in circles
        private static void Hand(int actor, VbStack stack)
        {
            if (on && actor != Me())
            {
                if (state != State.Hosting || stack.Empty || !peers.ContainsKey(actor))
                    return;
                Begin(Part.Given);
                writing.Write(actor);
                VbWorld.WriteStack(writing, stack);
                End();
                return;
            }
            if (giving)
                return;
            giving = true;
            try
            {
                give?.Invoke(actor, stack);
            }
            finally
            {
                giving = false;
            }
        }

        /// <summary>What you want from the host.</summary>
        private static void Ask(VbAction action)
        {
            if (state != State.Guest || acts.Count >= MostActs)
            {
                VbWorld.GiveBack(action, Me());
                return;
            }
            if (action.kind == VbAct.Place)
                placed[action.cell] = Time.unscaledTime;
            Begin(Part.Act);
            WriteAction(action);
            // shortcut: a stack that is on its way when the host leaves is lost, add answers to actions if that ever matters
            acts.Enqueue(message.ToArray());
        }

        private static void Refund(byte[] act)
        {
            VbAction action = ReadAction(new BinaryReader(new MemoryStream(act, 1, act.Length - 1)));
            VbWorld.GiveBack(action, Me());
        }

        private static void WriteAction(VbAction action)
        {
            int has = (action.value != 0 ? 1 : 0) | (!action.stack.Empty ? 2 : 0) | (action.id != 0 ? 4 : 0) | (action.amount != 0f ? 8 : 0) | (action.point != default ? 16 : 0) | (action.push != default ? 32 : 0) | (action.magic != 0 ? 64 : 0) | (!string.IsNullOrEmpty(action.text) ? 128 : 0);
            writing.Write((byte)action.kind);
            writing.Write((byte)has);
            WriteCell(action.cell);
            if ((has & 1) != 0)
                writing.Write(action.value);
            if ((has & 2) != 0)
                VbWorld.WriteStack(writing, action.stack);
            if ((has & 4) != 0)
                writing.Write(action.id);
            if ((has & 8) != 0)
                writing.Write(action.amount);
            if ((has & 16) != 0)
                Write(action.point);
            if ((has & 32) != 0)
                Write(action.push);
            if ((has & 64) != 0)
                writing.Write(action.magic);
            if ((has & 128) != 0)
                VbSigns.WriteText(writing, action.text);
        }

        private static VbAction ReadAction(BinaryReader from)
        {
            VbAction action = new VbAction { kind = (VbAct)from.ReadByte() };
            int has = from.ReadByte();
            if (action.kind < VbAct.Break || action.kind > VbAct.Write)
                throw new InvalidDataException("action");
            action.cell = ReadCell(from);
            if ((has & 1) != 0)
                action.value = from.ReadUInt16();
            if ((has & 2) != 0)
                action.stack = VbWorld.ReadStack(from);
            if ((has & 4) != 0)
                action.id = from.ReadInt32();
            if ((has & 8) != 0)
                action.amount = VbSave.Number(from, 0f, 1000f);
            if ((has & 16) != 0)
                action.point = VbSave.Place(from);
            if ((has & 32) != 0)
                action.push = ReadPush(from);
            if ((has & 64) != 0 && !VbMagic.Real(new VbStack(action.value, 1, 0, action.magic = from.ReadUInt64())))
                throw new InvalidDataException("enchantments");
            if ((has & 128) != 0)
                action.text = VbSigns.ReadText(from);
            return action;
        }
        #endregion

        #region Sending
        private static void Raise(byte[] bytes, int[] to, bool reliable) =>
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, bytes }, to == null ? new RaiseEventOptions { Receivers = ReceiverGroup.Others } : new RaiseEventOptions { TargetActors = to }, reliable ? SendOptions.SendReliable : SendOptions.SendUnreliable);

        private static void Begin(Part part)
        {
            message.SetLength(0);
            writing.Write((byte)part);
        }

        private static void End()
        {
            if (certain.Count < MostQueued)
                certain.Enqueue(message.ToArray());
        }

        private static void Pack() => packing.Write(message.GetBuffer(), 0, (int)message.Length);

        private static void StartPacket()
        {
            packet.SetLength(0);
            packing.Write(Version);
            packing.Write(Data);
        }

        private static void Write(Vector3 point)
        {
            writing.Write(point.x);
            writing.Write(point.y);
            writing.Write(point.z);
        }

        private static void WriteCell(Vector3Int cell)
        {
            writing.Write((short)cell.x);
            writing.Write((short)cell.y);
            writing.Write((short)cell.z);
        }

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
                return;
            }
            StartPacket();
            if (PackStatus(now, out bool news))
            {
                Raise(packet.ToArray(), targets, news);
                return;
            }
            if (state == State.Guest)
            {
                // When the host is gone it waits for the next one
                while (lostAt == 0f && acts.Count > 0 && packet.Length + acts.Peek().Length <= FullPacket)
                    packing.Write(acts.Dequeue());
                if (packet.Length > 2)
                    Raise(packet.ToArray(), new[] { Host }, true);
                return;
            }
            if (state != State.Hosting)
                return;
            syncTurn = !syncTurn;
            if ((syncTurn || dirty.Count + certain.Count + dirtyBoxes.Count == 0) && Sync(now))
                return;
            PackData(now);
        }

        /// <summary>Goes along with the slept seconds, which are always less: this player wears a pumpkin.</summary>
        private const int Masked = 1 << 15;

        private static bool PackStatus(float now, out bool news)
        {
            Begin(Part.Status);
            writing.Write((byte)((state >= State.Guest ? 1 : 0) | (state == State.Hosting ? 2 : 0) | (VbWorld.Creative ? 4 : 0) | (VbGame.On && VbPlayer.Alive && !VbPlayer.IsCreative && !VbPlayer.Hidden ? 8 : 0) | VbGear.Mine << 4));
            writing.Write(map);
            writing.Write(Host);
            writing.Write((ushort)(VbWorld.Slept | (VbPumpkin.Mine ? Masked : 0)));
            news = statusAt == 0f || !message.GetBuffer().AsSpan(0, (int)message.Length).SequenceEqual(sentStatus);
            if (!news && now < statusAt)
                return false;
            statusAt = now + StatusEvery;
            sentStatus = message.ToArray();
            Pack();
            packing.Write(++statusSeq);
            return true;
        }

        private static void PackData(float now)
        {
            int[] to = peers.Values.Where(peer => peer.OnMap && !peer.hosting).Select(peer => peer.actor).ToArray();
            if (to.Length == 0)
            {
                certain.Clear();
                return;
            }
            StartPacket();
            PackLits();
            while (certain.Count > 0 && packet.Length + certain.Peek().Length <= FullPacket)
                packing.Write(certain.Dequeue());
            PackCells();
            for (int i = dirtyBoxes.Count; i > 0 && packet.Length < FullPacket; i--)
            {
                Vector3Int cell = dirtyBoxes.Dequeue();
                // Its block has to be there first
                if (dirtySet.Contains(cell))
                {
                    dirtyBoxes.Enqueue(cell);
                    continue;
                }
                dirtyBoxSet.Remove(cell);
                if (WriteBox(cell))
                    Pack();
            }
            if (now > checkAt && !syncing && dirty.Count == 0 && Tells)
            {
                checkAt = now + CheckEvery;
                Begin(Part.Check);
                writing.Write(sum);
                Pack();
            }
            bool reliable = packet.Length > 2;
            reliable |= PackVehicles(now);
            reliable |= PackMobs(now);
            if (packet.Length > 2)
                Raise(packet.ToArray(), to, reliable);
        }

        /// <summary>At most half a packet, so a long chain does not hold up everything else.</summary>
        private static void PackLits()
        {
            if (lits.Count == 0)
                return;
            Begin(Part.Lit);
            writing.Write((byte)0);
            byte count = 0;
            for (; lits.Count > 0 && message.Length + 21 <= FullPacket / 2; count++)
            {
                VbLit one = lits.Dequeue();
                writing.Write(one.id);
                writing.Write((byte)(one.gone ? 255 : Mathf.Clamp(one.left, 0, 254)));
                if (one.gone)
                    continue;
                Write(one.Position);
                for (int axis = 0; axis < 3; axis++)
                    writing.Write((short)(Mathf.Clamp(one.speed[axis], -LitSpeed, LitSpeed) * 2000f));
            }
            message.GetBuffer()[1] = count;
            Pack();
        }

        private static void PackCells()
        {
            while (dirty.Count > 0 && packet.Length + 12 <= FullPacket)
            {
                Vector3Int chunk = VbWorld.ChunkOf(dirty.Peek());
                Begin(Part.Cells);
                WriteCell(chunk);
                writing.Write((byte)0);
                byte count = 0;
                while (dirty.Count > 0 && count < 255 && packet.Length + message.Length + 4 <= FullPacket && VbWorld.ChunkOf(dirty.Peek()) == chunk)
                {
                    Vector3Int cell = dirty.Dequeue();
                    dirtySet.Remove(cell);
                    // Most of what changes at once is only dug, and that fits into the index
                    ushort whole = VbWorld.GetWhole(cell);
                    writing.Write((ushort)(VbChunk.Index(cell) | (whole == VbWorld.DugBit ? OnlyDug : 0)));
                    if (whole != VbWorld.DugBit)
                        writing.Write(whole);
                    count++;
                }
                message.GetBuffer()[7] = count;
                Pack();
            }
        }

        private static bool WriteBox(Vector3Int cell)
        {
            if (!VbWorld.Boxes.TryGetValue(cell, out VbBox box))
                return false;
            Begin(Part.Box);
            WriteCell(cell);
            VbSave.WriteBox(writing, box);
            return true;
        }

        private static bool PackMobs(float now)
        {
            int most = Math.Min(60, (LargestPacket - 100 - (int)packet.Length) / VbMobState.Size), count = 0, all = VbMobs.All.Count;
            bool reliable = false;
            if (most <= 0 || all == 0 || !Tells)
                return false;
            Begin(Part.Mobs);
            writing.Write(++mobSeq);
            writing.Write((byte)0);
            mobFrom = (mobFrom + 1) % all;
            for (int i = 0; i < all && count < most; i++)
            {
                VbMobState mob = VbMobs.All[(mobFrom + i) % all].State;
                bool known = sentMobs.TryGetValue(mob.id, out (VbMobState state, float at) sent), dies = mob.pose == VbMobPose.Dying && (!known || sent.state.pose != VbMobPose.Dying);
                if (known && !dies && now < sent.at + (Same(mob, sent.state) ? 2f : 0.19f))
                    continue;
                sentMobs[mob.id] = (mob, now);
                mob.Write(writing);
                reliable |= dies;
                count++;
            }
            if (count == 0)
                return false;
            message.GetBuffer()[3] = (byte)count;
            Pack();
            return reliable;
        }

        /// <summary>Those that someone rides go out every time, the others that move every second time.</summary>
        private static bool PackVehicles(float now)
        {
            int all = VbVehicles.All.Count, gone = Math.Min(VbVehicles.Gone.Count, 20), most = Math.Min(20, (LargestPacket - 200 - (int)packet.Length - gone * 2) / VbRideState.Size), count = 0;
            if (!Tells)
                VbVehicles.Gone.Clear();
            if (most <= 0 || all + gone == 0 || !Tells)
                return false;
            Begin(Part.Vehicles);
            writing.Write((ushort)VbVehicles.Stamp);
            writing.Write((byte)0);
            writing.Write((byte)gone);
            for (int i = 0; i < gone; i++)
                writing.Write(VbVehicles.Gone[i]);
            VbVehicles.Gone.RemoveRange(0, gone);
            vehicleFrom = all == 0 ? 0 : (vehicleFrom + 1) % all;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < all && count < most; i++)
                {
                    VbVehicle one = VbVehicles.All[(vehicleFrom + i) % all];
                    VbRideState state = one.State, sent = one.sent;
                    bool rest = state.first == sent.first && state.second == sent.second && state.lit == sent.lit && state.left == sent.left && state.right == sent.right && state.harm <= sent.harm && (state.position - sent.position).sqrMagnitude < 1e-6f && Mathf.Abs(Mathf.DeltaAngle(state.facing, sent.facing)) < 0.1f;
                    if (one.Empty == (pass == 0) || now < one.sentAt + (rest ? 2f : one.Empty ? 0.15f : 0.05f))
                        continue;
                    one.sent = state;
                    one.sentAt = now;
                    state.Write(writing);
                    count++;
                }
            if (count + gone == 0)
                return false;
            message.GetBuffer()[3] = (byte)count;
            Pack();
            return gone > 0;
        }

        private static bool Same(VbMobState one, VbMobState two) =>
            one.kind == two.kind && one.pose == two.pose && one.health == two.health && one.marks == two.marks && (one.position - two.position).sqrMagnitude < 0.002f && Mathf.Abs(one.facing - two.facing) < 3f;

        /// <summary>The whole world in small packets for those who came. Everyone who comes at about the same time shares them.</summary>
        private static bool Sync(float now)
        {
            if (!syncing)
            {
                syncTo = peers.Values.Where(peer => peer.OnMap && !peer.hosting && (!peer.inWorld || peer.stale) && peer.host == Host && now > peer.syncedAt + SyncAgain).Select(peer => peer.actor).ToArray();
                if (syncTo.Length == 0)
                    return false;
                syncing = true;
                foreach (int actor in syncTo)
                {
                    peers[actor].live = true;
                    peers[actor].stale = false;
                    peers[actor].syncedAt = now;
                }
                List<Vector3Int> heads = new List<Vector3Int>();
                foreach (int actor in syncTo)
                    if (HeadOf(peers[actor], out Vector3 head, out _))
                        heads.Add(VbWorld.ChunkOf(VbWorld.CellAt(head)));
                foreach (Vector3Int at in VbWorld.Chunks.Keys.OrderBy(at => heads.Count == 0 ? 0 : heads.Min(head => (head - at).sqrMagnitude)))
                    syncChunks.Enqueue(at);
                foreach (Vector3Int cell in VbWorld.Boxes.Keys)
                    syncBoxes.Enqueue(cell);
                foreach (int id in VbWorld.Drops.Keys)
                    syncDrops.Enqueue(id);
                StartPacket();
                Begin(Part.SyncStart);
                writing.Write(VbRealm.Seed);
                Pack();
                Raise(packet.ToArray(), syncTo, true);
                return true;
            }
            int[] to = syncTo.Where(actor => peers.TryGetValue(actor, out Peer peer) && peer.OnMap && peer.host == Host).ToArray();
            if (to.Length == 0)
            {
                EndSync();
                return false;
            }
            StartPacket();
            if (blob == null && syncChunks.Count > 0)
                MakeBlob();
            if (blob != null)
            {
                int size = Math.Min(PieceSize, blob.Length - blobAt);
                Begin(Part.Piece);
                writing.Write(blobAt + size == blob.Length);
                writing.Write((ushort)size);
                writing.Write(blob, blobAt, size);
                Pack();
                blobAt += size;
                if (blobAt == blob.Length)
                {
                    // What changed since it was made would be undone by it, so that is said again
                    blob = null;
                    foreach (Vector3Int cell in again)
                        if (dirtySet.Add(cell))
                            dirty.Enqueue(cell);
                    again.Clear();
                }
                Raise(packet.ToArray(), to, true);
                return true;
            }
            for (int i = syncBoxes.Count; i > 0 && packet.Length < FullPacket; i--)
            {
                Vector3Int cell = syncBoxes.Dequeue();
                if (dirtySet.Contains(cell))
                    syncBoxes.Enqueue(cell);
                else if (WriteBox(cell))
                    Pack();
            }
            while (syncDrops.Count > 0 && packet.Length < FullPacket)
                if (VbWorld.Drops.TryGetValue(syncDrops.Dequeue(), out VbDrop drop))
                {
                    WriteDrop(drop);
                    Pack();
                }
            if (syncBoxes.Count + syncDrops.Count == 0)
            {
                packing.Write((byte)Part.SyncEnd);
                foreach (int actor in to)
                    peers[actor].syncedAt = now;
                sentMobs.Clear();
                EndSync();
                VbTnt.All.ForEach(OnLit);
            }
            if (packet.Length <= 2)
                return false;
            Raise(packet.ToArray(), to, true);
            return true;
        }

        private static void MakeBlob()
        {
            using MemoryStream raw = new MemoryStream();
            using BinaryWriter to = new BinaryWriter(raw);
            for (int i = 0; i < BlobChunks && raw.Length < BlobFrom && syncChunks.Count > 0;)
                if (VbWorld.Chunks.TryGetValue(syncChunks.Dequeue(), out VbChunk chunk))
                {
                    VbWorld.WriteChunk(to, chunk);
                    i++;
                }
            again.Clear();
            blobAt = 0;
            blob = raw.Length == 0 ? null : VbSave.Deflate(raw.ToArray());
        }
        #endregion

        #region Hearing from others
        // Nothing in here can be trusted, anyone can send anything
        private static void Receive(EventData data)
        {
            if (data.Code != Friends.FriendByte || !InRoom || room != PhotonNetwork.CurrentRoom.Name || !ToyPlayer.Ready ||
                !(data.CustomData is object[] args) || args.Length != 2 || !(args[0] is string command) || command != Command || !(args[1] is byte[] bytes))
                return;
            int sender = data.Sender;
            if (bytes.Length < 2 || bytes.Length > LargestPacket || sender == Me() || bad.TryGetValue(sender, out int strikes) && strikes >= 5 || PhotonNetwork.CurrentRoom.GetPlayer(sender) == null)
                return;
            if (bytes[0] != Version)
            {
                if (toldVersion || !Allowed(sender))
                    return;
                toldVersion = true;
                Logs.LogWarning($"Player {sender} has Minecraft version {bytes[0]}, this is {Version}");
                Notifications.SendFormat("yellow", "MINECRAFT", "Someone here has a different menu version, so you can't share a world. Both of you need the newest one.", 9000);
                return;
            }

            float now = Time.unscaledTime;
            packets.TryGetValue(sender, out Allowance most);
            // After a hitch everything of some seconds comes at once
            bool fine = most.Try(1f, 150f, 15f);
            packets[sender] = most;
            if (!fine || !Allowed(sender))
                return;

            switch (bytes[1])
            {
                case Hello:
                case HelloBack:
                    if (greeted.TryGetValue(sender, out float last) && now < last + 1f)
                        return;
                    greeted[sender] = now;
                    Peer met = Meet(sender);
                    met.heardAt = now;
                    statusAt = 0f;
                    if (bytes[1] != Hello)
                        return;
                    met.knownStatus = met.knownMobs = false;
                    answers.Add(sender);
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
            touched.Clear();
            try
            {
                try
                {
                    using (MemoryStream stream = new MemoryStream(bytes, 2, bytes.Length - 2, false))
                    using (BinaryReader reader = new BinaryReader(stream))
                        while (stream.Position < stream.Length)
                            Read(peer, (Part)reader.ReadByte(), reader);
                }
                finally
                {
                    MakeRoom();
                }
            }
            catch (Exception e) when (e is InvalidDataException || e is IOException)
            {
                bad[sender] = (bad.TryGetValue(sender, out int already) ? already : 0) + 1;
                if (bad[sender] >= 5)
                    Forget(sender);
                if (Logs.ShouldLogRepeated("minecraft-packet", out int times))
                    Logs.LogError($"Bad Minecraft packet (x{times}): {e.Message}");
            }
            catch (Exception e)
            {
                if (Logs.ShouldLogRepeated("minecraft-error", out int times))
                    Logs.LogError($"Could not use a Minecraft packet (x{times}): {e}");
            }
        }

        private static Vector3Int ReadCell(BinaryReader from) => new Vector3Int(from.ReadInt16(), from.ReadInt16(), from.ReadInt16());
        private static Vector3 ReadPush(BinaryReader from) => new Vector3(VbSave.Number(from, -100f, 100f), VbSave.Number(from, -100f, 100f), VbSave.Number(from, -100f, 100f));
        private static bool Newer(ushort one, ushort two) => (short)(one - two) > 0;

        private static void Read(Peer peer, Part part, BinaryReader from)
        {
            if (part == Part.Status)
            {
                ReadStatus(peer, from);
                return;
            }
            if (part == Part.Act)
            {
                VbAction action = ReadAction(from);
                if (state == State.Hosting && peer.acts.Try(1f, 60f, 20f))
                    RunFor(peer, action);
                return;
            }
            // Everything else only counts from the host of the world you are in
            bool host = peer.actor == Host && peer.OnMap && state != State.Hosting && state != State.Looking, world = host && state != State.Waiting;
            switch (part)
            {
                case Part.SyncStart:
                    int seed = from.ReadInt32();
                    if (host)
                        StartWorld(seed);
                    return;
                case Part.Piece:
                {
                    bool last = from.ReadBoolean();
                    int size = from.ReadUInt16();
                    byte[] bytes = from.ReadBytes(size);
                    if (size == 0 || bytes.Length != size)
                        throw new InvalidDataException("piece");
                    if (!host || state != State.Syncing)
                        return;
                    if (coming.Length + size > MostBlob + 1024)
                        throw new InvalidDataException("pieces");
                    stateAt = Time.unscaledTime;
                    coming.Write(bytes, 0, size);
                    if (last)
                        ReadBlob();
                    return;
                }
                case Part.SyncEnd:
                    if (!host || state != State.Syncing)
                        return;
                    state = State.Guest;
                    statusAt = 0f;
                    Notifications.SendFormat("green", "MINECRAFT", "You are in someone else's world now. Yours is kept.");
                    return;
                case Part.Cells:
                {
                    Vector3Int chunk = ReadCell(from);
                    int count = from.ReadByte();
                    for (int i = 0; i < count; i++)
                    {
                        int index = from.ReadUInt16();
                        ushort value = (index & OnlyDug) != 0 ? VbWorld.DugBit : from.ReadUInt16();
                        index &= ~OnlyDug;
                        if (index >= VbChunk.Cells || !VbSave.Sane((ushort)(value & ~VbWorld.DugBit)))
                            throw new InvalidDataException("cell");
                        if (!world)
                            continue;
                        Vector3Int cell = chunk * VbChunk.Size + new Vector3Int(index & 15, index >> 4 & 15, index >> 8 & 15);
                        held.Remove(cell);
                        VbWorld.SetWhole(cell, value);
                        touched.Add(cell);
                    }
                    return;
                }
                case Part.Box:
                {
                    Vector3Int cell = ReadCell(from);
                    VbBox box = VbSave.ReadBox(from);
                    if (!world || !(VbWorld.BoxAt(cell) is VbBox there) || there.slots.Length != box.slots.Length)
                        return;
                    there.slots = box.slots;
                    there.text = box.text;
                    there.ink = box.ink;
                    there.burn = box.burn;
                    there.cook = box.cook;
                    VbWorld.TellBox(cell);
                    return;
                }
                case Part.Drop:
                {
                    VbDrop drop = new VbDrop { id = from.ReadInt32(), stack = VbWorld.ReadStack(from), position = VbSave.Place(from), age = VbSave.Number(from, 0f, VbWorld.DropLife) };
                    if (drop.stack.Empty || drop.id <= 0 || drop.id > 1000000000)
                        throw new InvalidDataException("drop");
                    if (world && !VbWorld.Drops.ContainsKey(drop.id) && VbWorld.Drops.Count < VbWorld.MostDrops)
                        VbWorld.PutDrop(drop);
                    return;
                }
                case Part.Gone:
                {
                    int id = from.ReadInt32(), actor = from.ReadInt32();
                    if (world)
                        VbWorld.RemoveDrop(id, actor);
                    return;
                }
                case Part.Given:
                {
                    int actor = from.ReadInt32();
                    VbStack stack = VbWorld.ReadStack(from);
                    if (host && actor == Me() && !stack.Empty)
                        VbWorld.Give(actor, stack);
                    return;
                }
                case Part.Shop:
                {
                    int actor = from.ReadInt32();
                    VbShop shop = VbShop.Read(from);
                    if (world && actor == Me())
                        VbVillage.Show(actor, shop);
                    return;
                }
                case Part.Hurt:
                {
                    int actor = from.ReadInt32();
                    float damage = VbSave.Number(from, 0f, 1000f);
                    Vector3 push = ReadPush(from);
                    string cause = ReadText(from);
                    if (world && actor == Me() && peer.hurts.Try(1f, 6f, 4f))
                        VbPlayer.Hurt(Mathf.Min(damage, 15f), cause, Vector3.ClampMagnitude(push, 12f));
                    return;
                }
                case Part.Blast:
                {
                    Vector3 center = VbSave.Place(from);
                    float reach = VbSave.Number(from, 0f, 1000f), damage = VbSave.Number(from, 0f, 1000f);
                    if (world && peer.blasts.Try(1f, 60f, 40f))
                        VbWorld.TellBlast(center, Mathf.Min(reach, 8f), Mathf.Min(damage, 40f));
                    return;
                }
                case Part.Broke:
                {
                    Vector3 point = VbSave.Place(from);
                    VbStack potion = VbWorld.ReadStack(from);
                    if (!VbBrewing.IsPotion(potion.id))
                        throw new InvalidDataException("potion");
                    if (world && peer.blasts.Try(1f, 20f, 8f))
                        VbBrewing.TellBroke(point, potion);
                    return;
                }
                case Part.Lit:
                {
                    int count = from.ReadByte();
                    for (int i = 0; i < count; i++)
                    {
                        ushort id = from.ReadUInt16();
                        int left = from.ReadByte();
                        Vector3 at = left == 255 ? default : VbSave.Place(from), speed = left == 255 ? default : new Vector3(from.ReadInt16(), from.ReadInt16(), from.ReadInt16()) / 2000f;
                        if (world)
                            VbTnt.Apply(id, left == 255 ? -1 : left, at, speed);
                    }
                    return;
                }
                case Part.Mobs:
                {
                    ushort seq = from.ReadUInt16();
                    int count = from.ReadByte();
                    bool use = world && (!peer.knownMobs || Newer(seq, peer.mobSeq));
                    if (use)
                    {
                        peer.knownMobs = true;
                        peer.mobSeq = seq;
                    }
                    for (int i = 0; i < count; i++)
                    {
                        VbMobState mob = VbMobState.Read(from);
                        if (use)
                            VbMobs.Apply(mob);
                    }
                    return;
                }
                case Part.Vehicles:
                {
                    ushort tick = from.ReadUInt16();
                    int count = from.ReadByte(), gone = from.ReadByte();
                    for (int i = 0; i < gone; i++)
                    {
                        ushort id = from.ReadUInt16();
                        if (world)
                            VbVehicles.ApplyGone(id);
                    }
                    bool use = world && VbVehicles.Follow(peer.actor, tick);
                    for (int i = 0; i < count; i++)
                    {
                        VbRideState state = VbRideState.Read(from);
                        if (use)
                            VbVehicles.Apply(state, Time.unscaledTime);
                    }
                    return;
                }
                case Part.Check:
                {
                    ulong theirs = from.ReadUInt64();
                    if (!host || state != State.Guest || Time.unscaledTime < ignoreChecks)
                        return;
                    ulong mine = sum;
                    foreach (KeyValuePair<Vector3Int, ushort> one in held)
                        mine ^= Mix(one.Key, VbWorld.Get(one.Key)) ^ Mix(one.Key, one.Value);
                    if (theirs == mine)
                    {
                        checkFails = 0;
                        return;
                    }
                    // Something got lost, so it all comes again. Less and less often if that does not help
                    ignoreChecks = Time.unscaledTime + 60f * checkFails++;
                    state = State.Waiting;
                    stateAt = Time.unscaledTime;
                    statusAt = 0f;
                    return;
                }
                default:
                    throw new InvalidDataException("part");
            }
        }

        // BinaryWriter puts the length in front, which is one byte for texts this short
        private static string ReadText(BinaryReader from)
        {
            int length = from.ReadByte();
            byte[] bytes = length > 127 ? null : from.ReadBytes(length);
            return bytes?.Length == length ? VbSave.Clean(System.Text.Encoding.UTF8.GetString(bytes)) : throw new InvalidDataException("text");
        }

        private static void ReadStatus(Peer peer, BinaryReader from)
        {
            byte flags = from.ReadByte();
            uint where = from.ReadUInt32();
            int host = from.ReadInt32();
            ushort slept = from.ReadUInt16(), seq = from.ReadUInt16();
            bool masked = (slept & Masked) != 0;
            slept = (ushort)(slept & ~Masked);
            if (slept >= 1200)
                throw new InvalidDataException("status");
            if (peer.knownStatus && !Newer(seq, peer.statusSeq))
                return;
            peer.knownStatus = true;
            peer.statusSeq = seq;
            bool hosting = (flags & 2) != 0;
            if (hosting && !peer.hosting)
                peer.before = peer.map == where && peer.inWorld ? peer.host : -1;
            if (peer.map != where)
                Logs.Log($"Minecraft player {peer.actor} is on {(where == map ? "this map" : "another map")}");
            peer.map = where;
            peer.host = host;
            peer.inWorld = (flags & 1) != 0;
            peer.hosting = hosting;
            if (hosting && peer.OnMap && peer.actor == Host && state != State.Hosting)
                VbWorld.Slept = slept;
            peer.creative = (flags & 4) != 0;
            peer.hunted = (flags & 8) != 0;
            bool died = flags >> 4 == VbGear.Dead && VbGear.Others.TryGetValue(peer.actor, out int had) && had != VbGear.Dead;
            VbGear.Others[peer.actor] = flags >> 4;
            if (masked)
                VbPumpkin.Others.Add(peer.actor);
            else
                VbPumpkin.Others.Remove(peer.actor);
            if (died && peer.OnMap)
            {
                VbGear.Died(peer.actor);
                VbMobs.Forget(peer.actor);
            }
            if (!peer.OnMap)
                peer.live = false;
        }

        private static void StartWorld(int seed)
        {
            VbSave.StartVisit();
            state = State.Syncing;
            stateAt = Time.unscaledTime;
            coming.SetLength(0);
            held.Clear();
            VbWorld.Hosting = false;
            VbMobs.Clear();
            VbWorld.Clear();
            VbRealm.Sow(seed);
        }

        private static void ReadBlob()
        {
            byte[] packed = coming.ToArray();
            coming.SetLength(0);
            byte[] raw = VbSave.Inflate(packed, 0, packed.Length, MostBlob);
            using MemoryStream stream = new MemoryStream(raw);
            using BinaryReader from = new BinaryReader(stream);
            Vector3Int middle = VbWorld.CellAt(ToyPlayer.Head);
            int reach = Mathf.CeilToInt(NearMe / VbWorld.Cell) + VbChunk.Size / 2;
            for (int count = 0; stream.Position < stream.Length; count++)
            {
                VbChunk chunk = VbWorld.ReadChunk(from);
                if (count >= BlobChunks || !VbSave.Sane(chunk))
                    throw new InvalidDataException("chunks");
                if (VbWorld.Chunks.ContainsKey(chunk.at))
                    VbWorld.Apply(chunk);
                else
                    VbSave.Fill(chunk);
                Vector3Int off = chunk.at * VbChunk.Size + Vector3Int.one * (VbChunk.Size / 2) - middle;
                if (Math.Abs(off.x) <= reach && Math.Abs(off.y) <= reach && Math.Abs(off.z) <= reach)
                    for (int i = 0; i < VbChunk.Cells; i++)
                        if (chunk.cells[i] != 0)
                            touched.Add(chunk.CellOf(i));
            }
        }
        #endregion

        #region What the host allows
        private static void RunFor(Peer peer, VbAction action)
        {
            if (!MayRun(peer, ref action))
            {
                VbWorld.GiveBack(action, peer.actor);
                return;
            }
            VbWorld.Run(action, peer.actor);
            if (action.kind != VbAct.Break && action.kind != VbAct.Mine && action.kind != VbAct.Place)
                return;
            // Something loose may have come down on you
            Vector3Int head = VbWorld.CellAt(ToyPlayer.Head);
            for (int x = -1; x <= 1; x++)
                for (int y = -3; y <= 1; y++)
                    for (int z = -1; z <= 1; z++)
                    {
                        Vector3Int cell = head + new Vector3Int(x, y, z);
                        if (VbWorld.BlockAt(cell)?.falls == true && Inside(cell, ToyPlayer.Head, ToyPlayer.Scale))
                            VbWorld.Break(cell, true);
                    }
        }

        private static bool MayRun(Peer peer, ref VbAction action)
        {
            if (!Following(peer) || !HeadOf(peer, out Vector3 head, out float scale))
                return false;
            // Hitting back and opening doors is always allowed, or they could not get out
            bool rides = action.kind == VbAct.Vehicle && (action.value & 7) <= (int)VbRideAct.Steer;
            if (action.kind != VbAct.HitMob && action.kind != VbAct.Use && !rides && (Permission >= 2 || Permission == 1 && !IsFriend(peer.actor)))
                return false;
            float reach = 6f * Mathf.Max(1f, scale);
            Vector3Int cell = action.cell;
            bool free = VbWorld.Creative, close = VbWorld.InReach(cell) && Near(head, VbWorld.Middle(cell), reach);
            switch (action.kind)
            {
                case VbAct.Break:
                case VbAct.Mine:
                {
                    VbBlock block = action.kind == VbAct.Break ? VbWorld.BlockAt(cell) : action.id > 0 && action.id < 256 ? VbData.Blocks[action.id] : null;
                    float time = free ? 0.1f : VbData.DigTime(block, VbData.Item(action.value), action.magic) * DigSlack, now = Time.unscaledTime;
                    if (!close || block == null || time < 0f)
                        return false;
                    // Packets come in bunches, so a bit of it may be early
                    float done = Mathf.Max(peer.dugUntil, now - Mathf.Max(time, 0.5f)) + time;
                    if (done > now + 0.3f)
                        return false;
                    peer.dugUntil = done;
                    return true;
                }
                case VbAct.Place:
                    return close && MayPlace(peer, action, free);
                case VbAct.Use:
                    return close && ((VbWorld.Meta(VbWorld.Get(cell)) & 4) == 0 || !Occupied(cell));
                case VbAct.BoxPut:
                case VbAct.BoxTake:
                    return close || VbVehicles.IsBox(cell) && VbVehicles.Find(cell.x) is VbVehicle { kind: VbRideKind.ChestCart } chest && Near(head, chest.Position, reach);
                case VbAct.Vehicle:
                    return MayRide(peer, ref action, head, reach);
                case VbAct.Apply:
                    bool target = VbWorld.Block(VbWorld.Get(cell)) == VbData.Target && action.value == VbData.Thorn;
                    // Thrown potions break further away, where nothing else is
                    target |= (action.value == VbData.SplashPotion || action.value == VbData.LingeringPotion) && VbWorld.Open(VbWorld.Get(cell));
                    return (close || target && VbWorld.InReach(cell) && Near(head, VbWorld.Middle(cell), reach * 8f)) && action.id >= 0 && action.id < (target ? 16 : 6) && (action.stack.Empty || action.stack.id == action.value && action.stack.count == 1) && peer.places.Try(1f, 15f, 8f);
                case VbAct.Write:
                    return close && peer.places.Try(1f, 15f, 8f);
                case VbAct.Scoop:
                    return close && action.stack.count == 1;
                case VbAct.Throw:
                    return Near(head, action.point, 2f * Mathf.Max(1f, scale)) && (action.stack.Empty ? free || action.value == VbData.FishingRod : action.stack.id == action.value && action.stack.count == 1) && peer.places.Try(1f, 15f, 8f);
                case VbAct.Ignite:
                    return close && peer.lights.Try(1f, 8f, 1f);
                case VbAct.PickUp:
                    return VbWorld.Drops.TryGetValue(action.id, out VbDrop drop) && Near(head, drop.position, reach);
                case VbAct.Drop:
                    return !action.stack.Empty && Near(head, action.point, reach) && peer.drops.Try(1f, 40f, 4f);
                case VbAct.HitMob:
                {
                    VbMob mob = VbMobs.Find(action.id);
                    bool shot = action.value == VbData.Slinger;
                    if (mob == null || !Near(head, mob.Center, shot ? 90f : reach + mob.Sort.radius) || !peer.hits.Try(1f, 3f, 3f))
                        return false;
                    action.amount = Mathf.Min(action.amount, shot ? SlingerDamage * VbMagic.Pull(action.magic) : VbMagic.Level(action.magic, VbSpell.Thorns) > 0 ? VbMagic.ThornDamage : ((VbData.Item(action.value)?.damage ?? 1f) + VbBrewing.MostStrength + VbMobs.Edge(action.magic, mob.Kind)) * SwingPower);
                    action.push = Vector3.ClampMagnitude(action.push, 5f + 5f * VbMagic.Push(action.magic));
                    return true;
                }
                case VbAct.UseMob:
                case VbAct.Trade:
                    return VbMobs.Find(action.id) is VbMob used && Near(head, used.Center, reach + used.Sort.radius) && peer.places.Try(1f, 15f, 8f);
                case VbAct.SpawnMob:
                    return (free || action.stack.count == 1 && action.stack.id == VbData.SpawnEgg + action.id) && Near(head, action.point, 16f) && peer.mobs.Try(1f, 4f, 0.5f);
                default:
                    return false;
            }
        }

        private static bool MayRide(Peer peer, ref VbAction action, Vector3 head, float reach)
        {
            VbRideAct act = (VbRideAct)(action.value & 7);
            if (act == VbRideAct.Out || act == VbRideAct.Steer)
                return true;
            if (!(VbVehicles.Find(action.id) is VbVehicle one) || !Near(head, one.Position, reach) || !peer.rides.Try(1f, 8f, 6f))
                return false;
            action.amount = Mathf.Min(action.amount, (VbData.Item((ushort)(action.value >> 3))?.damage ?? 1f) * SwingPower);
            return action.stack.Empty || act == VbRideAct.Fuel && action.stack.count == 1;
        }

        private static bool MayPlace(Peer peer, VbAction action, bool free)
        {
            VbBlock block = VbData.Blocks[VbWorld.Block(action.value)];
            int meta = VbWorld.Meta(action.value);
            if (block == null || block.id == VbData.EndPortal || !free && block.hardness < 0f && block.shape != VbShape.Fluid || !peer.places.Try(1f, 15f, 8f))
                return false;
            int costs = block.item != null ? block.item(meta) : block.shape != VbShape.Fluid ? block.id : block.id == VbData.Water ? VbData.WaterBucket : VbData.MagmaBucket;
            if (action.stack.Empty ? !free : action.stack.id != costs && (block.item != null || action.stack.Item?.places != block.id) || action.stack.count != 1)
                return false;
            // A double slab is made of two
            if (block.use == VbBuild.Double && meta >> 4 == 2)
                return false;
            switch (block.shape)
            {
                case VbShape.Fluid:
                    return meta == 0 && peer.pours.Try(1f, 6f, 0.5f);
                case VbShape.Torch:
                case VbShape.Ladder:
                    return meta >= 1 && meta <= VbWorld.Sides.Length && VbWorld.Solid(action.cell + VbWorld.Sides[meta - 1]);
            }
            if (!VbSave.Sane(action.value) || block.aim == null && meta > 3 || block.stays != null && !block.stays(action.cell, action.value))
                return false;
            Vector3Int cell = action.cell;
            if (!block.Solid)
                return true;
            if (block.falls)
                for (int i = 0; i < 64 && VbWorld.Open(VbWorld.Get(cell + Vector3Int.down)) && !VbWorld.MapSolid(cell + Vector3Int.down); i++)
                    cell += Vector3Int.down;
            bool door = block.shape == VbShape.Door;
            if (Occupied(cell) || Occupied(action.cell) || block.pair != null && Occupied(block.pair(cell, action.value).cell))
                return false;
            if (door)
                return true;
            if (Seals(ToyPlayer.Head, cell))
                return false;
            foreach (Peer other in peers.Values)
                if (other != peer && other.OnMap && HeadOf(other, out Vector3 head, out _) && Seals(head, cell))
                    return false;
            return true;
        }

        private static bool Occupied(Vector3Int cell)
        {
            if (Inside(cell, ToyPlayer.Head, ToyPlayer.Scale))
                return true;
            foreach (Peer peer in peers.Values)
                if (peer.OnMap && HeadOf(peer, out Vector3 head, out float scale) && Inside(cell, head, scale))
                    return true;
            return false;
        }

        private static bool Near(Vector3 one, Vector3 two, float reach) => (one - two).sqrMagnitude <= reach * reach;
        #endregion

        #region Keeping players free
        /// <summary>If this head, or the body under it, is in the cell.</summary>
        internal static bool Inside(Vector3Int cell, Vector3 head, float scale)
        {
            Vector3 middle = VbWorld.Middle(cell);
            for (int i = 0; i < 4; i++)
            {
                Vector3 off = head + Vector3.down * (i * 0.16f * scale) - middle;
                for (int axis = 0; axis < 3; axis++)
                    off[axis] = Mathf.Max(0f, Mathf.Abs(off[axis]) - VbWorld.Cell * 0.5f);
                if (off.sqrMagnitude < 0.15f * 0.15f * scale * scale)
                    return true;
            }
            return false;
        }

        private static bool Walls(Vector3Int cell) => VbWorld.BlockAt(cell) is VbBlock block && block.Solid && block.shape != VbShape.Door;

        private static bool Seals(Vector3 head, Vector3Int with) => Near(head, VbWorld.Middle(with), NearMe) && Sealed(head, with) && !Sealed(head, null);

        /// <summary>True when the space around this head is small and has no way out. Doors are one.</summary>
        private static bool Sealed(Vector3 head, Vector3Int? with)
        {
            Vector3Int start = VbWorld.CellAt(head);
            open.Clear();
            seen.Clear();
            open.Enqueue(start);
            seen.Add(start);
            while (open.Count > 0)
            {
                Vector3Int cell = open.Dequeue();
                foreach (Vector3Int side in VbWorld.Sides)
                {
                    Vector3Int next = cell + side;
                    if (next == with || seen.Contains(next) || Walls(next) || VbWorld.MapSolid(next))
                        continue;
                    if (seen.Count >= SealedCells)
                        return false;
                    seen.Add(next);
                    open.Enqueue(next);
                }
            }
            return true;
        }

        /// <summary>What the host just said may be right where you are, or close you in. Those blocks wait.</summary>
        private static void MakeRoom()
        {
            if (touched.Count == 0 || VbWorld.Hosting)
                return;
            Vector3 head = ToyPlayer.Head;
            near.Clear();
            foreach (Vector3Int cell in touched)
            {
                if (!Near(head, VbWorld.Middle(cell), NearMe) || VbWorld.BlockAt(cell)?.Solid != true)
                    continue;
                if (Inside(cell, head, ToyPlayer.Scale))
                {
                    held[cell] = VbWorld.Get(cell);
                    VbWorld.Set(cell, 0);
                }
                // What you put there yourself may close you in
                else if (Walls(cell) && !(placed.TryGetValue(cell, out float at) && Time.unscaledTime < at + 5f))
                    near.Add(cell);
            }
            touched.Clear();
            if (near.Count == 0 || !Sealed(head, null))
                return;
            ushort[] were = near.Select(VbWorld.Get).ToArray();
            foreach (Vector3Int cell in near)
                VbWorld.Set(cell, 0);
            bool still = Sealed(head, null);
            for (int i = 0; i < were.Length; i++)
                if (still)
                    VbWorld.Set(near[i], were[i]);
                else if (were[i] != 0)
                    held[near[i]] = were[i];
        }

        private static void Release()
        {
            if (held.Count == 0 || Time.unscaledTime < heldAt)
                return;
            heldAt = Time.unscaledTime + 0.5f;
            Vector3 head = ToyPlayer.Head;
            int tries = 0;
            foreach (KeyValuePair<Vector3Int, ushort> one in held.ToArray())
            {
                if (Inside(one.Key, head, ToyPlayer.Scale * 1.3f))
                    continue;
                bool wall = VbData.Blocks[VbWorld.Block(one.Value)].shape != VbShape.Door && Near(head, VbWorld.Middle(one.Key), NearMe);
                if (wall && (++tries > 8 || Seals(head, one.Key)))
                    continue;
                held.Remove(one.Key);
                if (VbWorld.Get(one.Key) == 0)
                    VbWorld.Set(one.Key, one.Value);
            }
        }
        #endregion
    }
}
