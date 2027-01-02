/*
 * ii's Stupid Menu  Modules/Classes/Phone/PhoneNet.cs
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
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Phone
{
    public enum PhoneCall : byte { None, Calling, Ringing, Talking }

    /// <summary>Where a phone is. Held phones are sent by hand, so they stay in the hand others see.</summary>
    public enum PhonePlace : byte { World, LeftHand, RightHand, LeftHip, RightHip }

    /// <summary>What others see of a phone.</summary>
    public struct PhoneShown : IEquatable<PhoneShown>
    {
        /// <summary>The mount is the side the clip is on: 0 none, 1 left, 2 right.</summary>
        public byte scale, app, mount;
        public Color32 color;
        public bool stock, rainbow, ringing, lamp;

        public bool Equals(PhoneShown other) =>
            scale == other.scale && app == other.app && color.r == other.color.r && color.g == other.color.g && color.b == other.color.b && stock == other.stock && rainbow == other.rainbow && ringing == other.ringing && lamp == other.lamp && mount == other.mount;
    }

    public sealed class PhonePerson
    {
        public int actor, unread;
        public string name;
        public readonly List<(bool mine, string text)> messages = new List<(bool, string)>();
        public PhoneShown shown = new PhoneShown { scale = 10, stock = true };
        public bool posed;
        public PhonePlace place;
        public Vector3 position, velocity;
        public Quaternion rotation = Quaternion.identity;
        public float posedAt;
    }

    /// <summary>What a phone gets told about.</summary>
    public interface IPhoneScreen
    {
        void Left(PhonePerson person);
        void Texted(PhonePerson person, string text);
        void CallChanged(string note);
        void Offered(PhonePerson person);
        void PhotoStep(string note);
        void PhotoCame(PhonePerson person, byte[] photo);
        void Invited(PhonePerson person, bool drop);
        void DuelChanged(string note);
    }

    /// <summary>Everything phones say to each other: who is there, texts, calls, photos and games. It never trusts what comes in.</summary>
    public sealed class PhoneLink
    {
        private enum Packet : byte { Hello = 1, HelloBack, Bye, Pose = 10, Shown, Text, Ring, Answer, HangUp, Offer, Reply, Chunk, Cancel, Invite, Accept, Move, Quit }

        public const int MostText = 120, MostPhoto = 40000;
        private const byte Version = 1;
        private const int LargestPacket = 1400, MostPackets = 90, ChunkSize = 1000, MostMessages = 40;
        private const float RingTime = 30f, OfferTime = 30f, StuckTime = 15f;

        private readonly Action<int[], byte[], bool> raise;
        private readonly Func<int, string> nameOf;
        private readonly Func<int, bool> allowed, blocked;
        private readonly Func<int> me;
        private readonly Func<float> clock;

        private readonly Dictionary<int, PhonePerson> people = new Dictionary<int, PhonePerson>();
        private readonly HashSet<int> shunned = new HashSet<int>();
        private readonly Dictionary<int, float> greeted = new Dictionary<int, float>();
        private readonly Dictionary<(int, Packet), (float left, float at)> budgets = new Dictionary<(int, Packet), (float, float)>();
        private readonly Dictionary<int, (float since, int count)> counts = new Dictionary<int, (float, int)>();
        private readonly List<PhonePerson> order = new List<PhonePerson>();
        private float tidyAt, textAt;

        public IPhoneScreen screen;

        /// <summary>Goes up whenever the list of people or what is known of them changes.</summary>
        public int Changes { get; private set; }
        public IReadOnlyList<PhonePerson> People => order;
        public IEnumerable<int> Shunned => shunned;

        /// <summary>raise sends to these people, or to everyone when there are none given.</summary>
        public PhoneLink(Action<int[], byte[], bool> raise, Func<int> me, Func<int, string> nameOf, Func<int, bool> allowed, Func<int, bool> blocked, Func<float> clock)
        {
            this.raise = raise;
            this.me = me;
            this.nameOf = nameOf;
            this.allowed = allowed;
            this.blocked = blocked;
            this.clock = clock;
        }

        public PhonePerson Find(int actor) => people.TryGetValue(actor, out PhonePerson person) ? person : null;

        #region People

        public void Join() => raise(null, new[] { Version, (byte)Packet.Hello }, true);

        public void Leave()
        {
            if (order.Count > 0)
                raise(order.Select(person => person.actor).ToArray(), new[] { Version, (byte)Packet.Bye }, true);
            Reset();
        }

        /// <summary>Forgets everyone, for when the room is a different one.</summary>
        public void Reset()
        {
            foreach (PhonePerson person in order.ToArray())
                Forget(person.actor);
            shunned.Clear();
            greeted.Clear();
            budgets.Clear();
            counts.Clear();
            Changes++;
        }

        private void Forget(int actor)
        {
            if (!people.TryGetValue(actor, out PhonePerson person))
                return;
            people.Remove(actor);
            order.Remove(person);
            Changes++;
            if (Call != PhoneCall.None && CallWith == actor)
                EndCall($"{person.name} left");
            if (outgoing != null && outgoing.actor == actor)
                StopSending($"{person.name} left");
            if (incoming != null && incoming.actor == actor)
                StopGetting(incoming.accepted ? $"{person.name} left" : null);
            if (invite.actor == actor)
                invite = default;
            if (asked.actor == actor)
                asked = default;
            if (DuelWith == actor)
                EndDuel($"{person.name} left");
            screen?.Left(person);
        }

        public void Block(int actor)
        {
            if (people.ContainsKey(actor))
                Send(actor, true, Packet.Bye);
            Forget(actor);
            shunned.Add(actor);
            Changes++;
        }

        public void Unblock(int actor)
        {
            shunned.Remove(actor);
            Changes++;
            raise(new[] { actor }, new[] { Version, (byte)Packet.Hello }, true);
        }

        public void Update()
        {
            float now = clock();
            if (outgoing != null)
                SendPhoto(now);
            if (now < tidyAt)
                return;
            tidyAt = now + 0.5f;

            for (int i = order.Count - 1; i >= 0; i--)
                if (!allowed(order[i].actor))
                    Forget(order[i].actor);
            shunned.RemoveWhere(actor => !allowed(actor));
            if ((Call == PhoneCall.Calling || Call == PhoneCall.Ringing) && now > CallSince + RingTime)
                HangUp("No answer");
            if (incoming != null && now > incoming.at + (incoming.accepted ? StuckTime : OfferTime))
            {
                SendId(incoming.actor, Packet.Cancel, incoming.id);
                StopGetting(incoming.accepted ? "The photo did not arrive" : null);
            }
            if (invite.actor != 0 && now > invite.at + RingTime)
            {
                invite = default;
                screen?.DuelChanged("No answer");
            }
            if (asked.actor != 0 && now > asked.at + RingTime)
                asked = default;
        }

        #endregion

        #region Sending

        private void Send(int actor, bool certain, Packet packet, params byte[] rest)
        {
            byte[] all = new byte[rest.Length + 2];
            all[0] = Version;
            all[1] = (byte)packet;
            rest.CopyTo(all, 2);
            raise(new[] { actor }, all, certain);
        }

        private void SendId(int actor, Packet packet, ushort id, params byte[] rest) => Send(new[] { actor }, true, packet, writer =>
        {
            writer.Write(id);
            writer.Write(rest);
        });

        private void Send(int[] actors, bool certain, Packet packet, Action<BinaryWriter> write)
        {
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(Version);
                writer.Write((byte)packet);
                write(writer);
                raise(actors, stream.ToArray(), certain);
            }
        }

        private int[] Everyone()
        {
            int[] actors = new int[order.Count];
            for (int i = 0; i < actors.Length; i++)
                actors[i] = order[i].actor;
            return actors;
        }

        private PhonePlace place;
        private Vector3 position, velocity;
        private Quaternion rotation = Quaternion.identity;
        private PhoneShown shown;
        private float poseAt, shownAt;

        /// <summary>Call it every frame. It only sends when something changed, and once in a while for those who missed it.</summary>
        public void Tell(PhonePlace place, Vector3 position, Quaternion rotation, Vector3 velocity, PhoneShown shown)
        {
            float now = clock();
            bool moved = place != this.place, shifted = (position - this.position).sqrMagnitude > 0.0001f || Quaternion.Angle(rotation, this.rotation) > 2f;
            if (order.Count > 0 && (moved || now > poseAt + (shifted ? 0.1f : 2f)))
            {
                (this.place, this.position, this.rotation, this.velocity) = (place, position, rotation, velocity);
                poseAt = now;
                Send(Everyone(), moved, Packet.Pose, WritePose);
            }
            if (!shown.Equals(this.shown) && now > shownAt + 0.3f)
            {
                this.shown = shown;
                shownAt = now;
                if (order.Count > 0)
                    Send(Everyone(), true, Packet.Shown, WriteShown);
            }
        }

        private void WritePose(BinaryWriter writer)
        {
            writer.Write((byte)place);
            Write(writer, position);
            for (int i = 0; i < 4; i++)
                writer.Write((short)(Mathf.Clamp(rotation[i], -1f, 1f) * 32767f));
            Write(writer, velocity);
        }

        private void WriteShown(BinaryWriter writer)
        {
            writer.Write(shown.scale);
            writer.Write(shown.app);
            writer.Write(shown.color.r);
            writer.Write(shown.color.g);
            writer.Write(shown.color.b);
            writer.Write((byte)((shown.stock ? 1 : 0) | (shown.rainbow ? 2 : 0) | (shown.ringing ? 4 : 0) | (shown.lamp ? 8 : 0)));
            writer.Write(shown.mount);
        }

        private static void Write(BinaryWriter writer, Vector3 value)
        {
            writer.Write(value.x);
            writer.Write(value.y);
            writer.Write(value.z);
        }

        public static string Clean(string text)
        {
            StringBuilder clean = new StringBuilder();
            foreach (char letter in Strings.NoRichtextTags(text ?? ""))
                if (!char.IsControl(letter) && !char.IsSurrogate(letter) && clean.Length < MostText)
                    clean.Append(letter);
            return clean.ToString().Trim();
        }

        public bool Text(int actor, string text)
        {
            PhonePerson person = Find(actor);
            text = Clean(text);
            if (person == null || text.Length == 0 || clock() < textAt)
                return false;
            textAt = clock() + 0.4f;
            Send(new[] { actor }, true, Packet.Text, writer => writer.Write(text));
            Keep(person, true, text);
            return true;
        }

        private void Keep(PhonePerson person, bool mine, string text)
        {
            person.messages.Add((mine, text));
            if (person.messages.Count > MostMessages)
                person.messages.RemoveAt(0);
            Changes++;
        }

        public void Seen(PhonePerson person)
        {
            if (person.unread == 0)
                return;
            person.unread = 0;
            Changes++;
        }

        #endregion

        #region Calls

        public PhoneCall Call { get; private set; }
        public int CallWith { get; private set; }
        public float CallSince { get; private set; }

        public void Ring(int actor)
        {
            if (Call != PhoneCall.None || Find(actor) == null)
                return;
            SetCall(PhoneCall.Calling, actor);
            Send(actor, true, Packet.Ring);
        }

        public void Answer()
        {
            if (Call != PhoneCall.Ringing)
                return;
            Send(CallWith, true, Packet.Answer);
            SetCall(PhoneCall.Talking, CallWith);
        }

        public void HangUp(string note = "Call ended")
        {
            if (Call == PhoneCall.None)
                return;
            Send(CallWith, true, Packet.HangUp, 0);
            EndCall(note);
        }

        private void SetCall(PhoneCall call, int with)
        {
            Call = call;
            CallWith = with;
            CallSince = clock();
            screen?.CallChanged(null);
        }

        private void EndCall(string note)
        {
            Call = PhoneCall.None;
            CallWith = 0;
            screen?.CallChanged(note);
        }

        #endregion

        #region Photos

        private sealed class Transfer
        {
            public int actor, done;
            public ushort id;
            public byte[] data;
            public bool accepted;
            public float at;
        }

        private Transfer outgoing, incoming;
        private byte lastId;

        // Everyone counts for themselves, so the number of the person is part of it
        private ushort NewId() => (ushort)((me() & 255) << 8 | ++lastId);

        public bool Sending => outgoing != null;
        public float Progress => outgoing != null ? outgoing.done / (float)outgoing.data.Length : incoming != null ? incoming.done / (float)incoming.data.Length : 0f;

        public string Offer(int actor, byte[] photo)
        {
            if (Find(actor) == null)
                return "They are not here anymore";
            if (outgoing != null)
                return "Another photo is still being sent";
            if (photo == null || photo.Length == 0 || photo.Length > MostPhoto)
                return "This photo is too big";
            outgoing = new Transfer { actor = actor, id = NewId(), data = photo, at = clock() };
            Send(new[] { actor }, true, Packet.Offer, writer =>
            {
                writer.Write(outgoing.id);
                writer.Write((ushort)photo.Length);
            });
            return null;
        }

        public void TakePhoto(bool yes)
        {
            if (incoming == null || incoming.accepted)
                return;
            SendId(incoming.actor, Packet.Reply, incoming.id, (byte)(yes ? 1 : 0));
            incoming.accepted = yes;
            incoming.at = clock();
            if (!yes)
                incoming = null;
        }

        // Ten small pieces a second, so a photo never gets in the way of the game
        private void SendPhoto(float now)
        {
            if (!outgoing.accepted)
            {
                if (now < outgoing.at + OfferTime)
                    return;
                SendId(outgoing.actor, Packet.Cancel, outgoing.id);
                StopSending("No answer");
                return;
            }
            if (now < outgoing.at)
                return;
            outgoing.at = now + 0.1f;
            int from = outgoing.done, count = Mathf.Min(ChunkSize, outgoing.data.Length - from);
            Send(new[] { outgoing.actor }, true, Packet.Chunk, writer =>
            {
                writer.Write(outgoing.id);
                writer.Write((ushort)from);
                writer.Write(outgoing.data, from, count);
            });
            outgoing.done += count;
            if (outgoing.done >= outgoing.data.Length)
                StopSending("Photo sent");
        }

        private void StopSending(string note)
        {
            outgoing = null;
            screen?.PhotoStep(note);
        }

        private void StopGetting(string note)
        {
            incoming = null;
            screen?.PhotoStep(note);
        }

        /// <summary>The size a JPEG says it has, so one that would unpack to something huge is never opened.</summary>
        public static bool SmallPicture(byte[] file, int most)
        {
            if (file == null || file.Length < 12 || file[0] != 255 || file[1] != 216)
                return false;
            for (int at = 2; at + 9 < file.Length;)
            {
                if (file[at] != 255)
                    return false;
                int marker = file[at + 1], length = file[at + 2] << 8 | file[at + 3];
                if (marker >= 192 && marker <= 194)
                {
                    int high = file[at + 5] << 8 | file[at + 6], wide = file[at + 7] << 8 | file[at + 8];
                    return high > 0 && wide > 0 && high <= most && wide <= most;
                }
                if (length < 2)
                    return false;
                at += 2 + length;
            }
            return false;
        }

        #endregion

        #region Games

        private (int actor, bool drop, ushort id, float at) invite, asked;
        private ushort duelId;

        public PhoneBoard Duel { get; private set; }
        public int DuelWith { get; private set; }
        public int DuelSide { get; private set; }
        public int Inviting => invite.actor;

        public void Invite(int actor, bool drop)
        {
            if (Find(actor) == null || invite.actor != 0)
                return;
            invite = (actor, drop, NewId(), clock());
            SendId(actor, Packet.Invite, invite.id, (byte)(drop ? 1 : 0));
        }

        public void AcceptInvite(bool yes)
        {
            if (asked.actor == 0)
                return;
            (int actor, bool drop, ushort id, _) = asked;
            asked = default;
            SendId(actor, yes ? Packet.Accept : Packet.Quit, id);
            if (yes)
                StartDuel(actor, drop, id, 2);
        }

        private void StartDuel(int with, bool drop, ushort id, int side)
        {
            invite = asked = default;
            if (Duel != null && DuelWith != with)
                QuitDuel();
            Duel = new PhoneBoard(drop);
            DuelWith = with;
            DuelSide = side;
            duelId = id;
            screen?.DuelChanged(null);
        }

        public bool Move(int move)
        {
            if (Duel == null || Duel.Turn != DuelSide || !Duel.Play(move))
                return false;
            SendId(DuelWith, Packet.Move, duelId, (byte)Duel.Moves, (byte)move);
            return true;
        }

        public void QuitDuel()
        {
            if (invite.actor != 0)
                SendId(invite.actor, Packet.Quit, invite.id);
            invite = default;
            if (Duel == null)
                return;
            SendId(DuelWith, Packet.Quit, duelId);
            Duel = null;
            DuelWith = 0;
        }

        private void EndDuel(string note)
        {
            Duel = null;
            DuelWith = 0;
            screen?.DuelChanged(note);
        }

        #endregion

        #region Hearing

        // Everyone can only do each thing so often. What is over is dropped.
        private bool Budget(int sender, Packet packet, float burst, float perSecond)
        {
            float now = clock();
            (float left, float at) = budgets.TryGetValue((sender, packet), out (float, float) before) ? before : (burst, now);
            left = Mathf.Min(burst, left + (now - at) * perSecond);
            bool fine = left >= 1f;
            budgets[(sender, packet)] = (fine ? left - 1f : left, now);
            return fine;
        }

        private static bool Read(BinaryReader reader, float most, out Vector3 value)
        {
            value = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            return Mathf.Abs(value.x) <= most && Mathf.Abs(value.y) <= most && Mathf.Abs(value.z) <= most;
        }

        public void Receive(int sender, byte[] packet)
        {
            if (packet == null || packet.Length < 2 || packet.Length > LargestPacket || packet[0] != Version || !allowed(sender))
                return;
            (float since, int count) = counts.TryGetValue(sender, out (float, int) before) ? before : (clock(), 0);
            if (clock() > since + 1f)
                (since, count) = (clock(), 0);
            counts[sender] = (since, count + 1);
            if (count >= MostPackets)
                return;

            Packet what = (Packet)packet[1];
            if (blocked(sender))
            {
                if ((what == Packet.Hello || what == Packet.HelloBack) && shunned.Add(sender))
                    Changes++;
                return;
            }
            if (what == Packet.Hello || what == Packet.HelloBack)
            {
                Greeted(sender, what == Packet.Hello);
                return;
            }
            if (!people.TryGetValue(sender, out PhonePerson person))
                return;
            try
            {
                using (MemoryStream stream = new MemoryStream(packet, 2, packet.Length - 2, false))
                using (BinaryReader reader = new BinaryReader(stream))
                    Hear(person, what, reader, packet.Length - 2);
            }
            catch (Exception exception) when (exception is IOException || exception is ArgumentException || exception is FormatException)
            {
            }
        }

        private void Greeted(int sender, bool answer)
        {
            if (greeted.TryGetValue(sender, out float last) && clock() < last + 0.5f)
                return;
            greeted[sender] = clock();
            if (!people.ContainsKey(sender))
            {
                people[sender] = new PhonePerson { actor = sender, name = nameOf(sender) };
                order.Add(people[sender]);
                Changes++;
            }
            if (answer)
                Send(sender, true, Packet.HelloBack);
            int[] only = { sender };
            Send(only, true, Packet.Shown, WriteShown);
            Send(only, true, Packet.Pose, WritePose);
        }

        private void Hear(PhonePerson person, Packet what, BinaryReader reader, int length)
        {
            int sender = person.actor;
            switch (what)
            {
                case Packet.Bye:
                    Forget(sender);
                    return;

                case Packet.Pose:
                {
                    if (!Budget(sender, what, 15f, 15f))
                        return;
                    byte place = reader.ReadByte();
                    if (place > (byte)PhonePlace.RightHip || !Read(reader, place == 0 ? 20000f : 3f, out Vector3 position))
                        return;
                    Quaternion rotation = new Quaternion(reader.ReadInt16() / 32767f, reader.ReadInt16() / 32767f, reader.ReadInt16() / 32767f, reader.ReadInt16() / 32767f);
                    float size = Quaternion.Dot(rotation, rotation);
                    if (size < 0.5f || size > 1.5f || !Read(reader, 60f, out Vector3 velocity))
                        return;
                    person.place = (PhonePlace)place;
                    person.position = position;
                    person.rotation = rotation.normalized;
                    person.velocity = velocity;
                    person.posedAt = clock();
                    person.posed = true;
                    return;
                }

                case Packet.Shown:
                {
                    if (!Budget(sender, what, 6f, 5f))
                        return;
                    PhoneShown seen = new PhoneShown { scale = reader.ReadByte(), app = reader.ReadByte(), color = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), 255) };
                    byte flags = reader.ReadByte();
                    if (seen.scale < PhoneLook.Smallest || seen.scale > PhoneLook.Biggest || seen.app >= PhoneIcons.All.Length)
                        return;
                    (seen.stock, seen.rainbow, seen.ringing, seen.lamp) = ((flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0, (flags & 8) != 0);
                    if (reader.BaseStream.Position < reader.BaseStream.Length)
                        seen.mount = (byte)Mathf.Min(reader.ReadByte(), 2);
                    person.shown = seen;
                    return;
                }

                case Packet.Text:
                    if (!Budget(sender, what, 6f, 1.5f))
                        return;
                    string text = Clean(reader.ReadString());
                    if (text.Length == 0)
                        return;
                    person.unread++;
                    Keep(person, false, text);
                    screen?.Texted(person, text);
                    return;

                case Packet.Ring:
                    if (Call == PhoneCall.Calling && CallWith == sender)
                    {
                        SetCall(PhoneCall.Talking, sender);
                        Send(sender, true, Packet.Answer);
                    }
                    else if (Call != PhoneCall.None || !Budget(sender, what, 2f, 0.1f))
                    {
                        if (CallWith != sender)
                            Send(sender, true, Packet.HangUp, 1);
                    }
                    else
                        SetCall(PhoneCall.Ringing, sender);
                    return;

                case Packet.Answer:
                    if (Call == PhoneCall.Calling && CallWith == sender)
                        SetCall(PhoneCall.Talking, sender);
                    return;

                case Packet.HangUp:
                    if (Call != PhoneCall.None && CallWith == sender)
                        EndCall(length > 0 && reader.ReadByte() == 1 ? $"{person.name} is busy" : Call == PhoneCall.Calling ? $"{person.name} did not answer" : "Call ended");
                    return;

                case Packet.Offer:
                {
                    ushort id = reader.ReadUInt16();
                    int size = reader.ReadUInt16();
                    if (size == 0 || size > MostPhoto)
                        return;
                    if (incoming != null || !Budget(sender, what, 2f, 0.1f))
                    {
                        SendId(sender, Packet.Reply, id, 2);
                        return;
                    }
                    incoming = new Transfer { actor = sender, id = id, data = new byte[size], at = clock() };
                    screen?.Offered(person);
                    return;
                }

                case Packet.Reply:
                    if (outgoing == null || outgoing.accepted || outgoing.actor != sender || reader.ReadUInt16() != outgoing.id)
                        return;
                    byte answer = reader.ReadByte();
                    if (answer != 1)
                    {
                        StopSending(answer == 2 ? $"{person.name} is busy" : $"{person.name} did not want the photo");
                        return;
                    }
                    outgoing.accepted = true;
                    outgoing.at = clock();
                    screen?.PhotoStep(null);
                    return;

                case Packet.Chunk:
                {
                    if (incoming == null || !incoming.accepted || incoming.actor != sender || reader.ReadUInt16() != incoming.id)
                        return;
                    int from = reader.ReadUInt16(), size = length - 4;
                    if (from != incoming.done || size != Mathf.Min(ChunkSize, incoming.data.Length - from))
                    {
                        SendId(sender, Packet.Cancel, incoming.id);
                        StopGetting("The photo did not arrive");
                        return;
                    }
                    incoming.done += reader.Read(incoming.data, from, size);
                    incoming.at = clock();
                    if (incoming.done < incoming.data.Length)
                        return;
                    byte[] photo = incoming.data;
                    incoming = null;
                    if (SmallPicture(photo, 1024))
                        screen?.PhotoCame(person, photo);
                    else
                        screen?.PhotoStep("The photo did not arrive");
                    return;
                }

                case Packet.Cancel:
                {
                    ushort id = reader.ReadUInt16();
                    if (incoming != null && incoming.actor == sender && incoming.id == id)
                        StopGetting(incoming.accepted ? "The photo did not arrive" : null);
                    else if (outgoing != null && outgoing.actor == sender && outgoing.id == id)
                        StopSending("The photo did not arrive");
                    return;
                }

                case Packet.Invite:
                {
                    ushort id = reader.ReadUInt16();
                    bool drop = reader.ReadByte() == 1;
                    // Both asked at once. The invite of the lower number counts, or they would end up in two different games.
                    if (invite.actor == sender)
                    {
                        if (sender > me())
                            return;
                        asked = (sender, drop, id, clock());
                        AcceptInvite(true);
                        return;
                    }
                    if (asked.actor != 0 && asked.actor != sender || !Budget(sender, what, 4f, 0.2f))
                    {
                        SendId(sender, Packet.Quit, id);
                        return;
                    }
                    asked = (sender, drop, id, clock());
                    screen?.Invited(person, drop);
                    return;
                }

                case Packet.Accept:
                {
                    ushort id = reader.ReadUInt16();
                    if (invite.actor == sender && id == invite.id)
                        StartDuel(sender, invite.drop, id, 1);
                    else
                        SendId(sender, Packet.Quit, id);
                    return;
                }

                case Packet.Move:
                    if (Duel == null || DuelWith != sender || reader.ReadUInt16() != duelId || reader.ReadByte() != Duel.Moves + 1 || Duel.Turn == DuelSide || !Duel.Play(reader.ReadByte()))
                        return;
                    screen?.DuelChanged(null);
                    return;

                case Packet.Quit:
                {
                    ushort id = reader.ReadUInt16();
                    if (Duel != null && DuelWith == sender && id == duelId)
                        EndDuel($"{person.name} left the game");
                    else if (invite.actor == sender && id == invite.id)
                    {
                        invite = default;
                        screen?.DuelChanged($"{person.name} does not want to play");
                    }
                    else if (asked.actor == sender && id == asked.id)
                    {
                        asked = default;
                        screen?.DuelChanged(null);
                    }
                    return;
                }
            }
        }

        public bool Asked => asked.actor != 0;
        public bool Offering => incoming != null && !incoming.accepted;

        #endregion
    }

    /// <summary>Carries the packets of the phone between people in the room who have Phone on. Nobody else gets more than one hello.</summary>
    public static class PhoneNet
    {
        private const string Command = "phone";

        private static readonly Dictionary<int, PhoneGhost> ghosts = new Dictionary<int, PhoneGhost>();
        private static HashSet<string> blocked;
        private static string room;
        private static bool on, friendsOnly, off;

        public static readonly PhoneLink Link = new PhoneLink(Raise, () => InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 0, NameOf, Allowed, IsBlocked, () => Time.unscaledTime);

        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;
        private static string BlockedFile => $"{ToyPhone.DataFolder}/Blocked.txt";
        public static bool Off => off;

        public static bool FriendsOnly
        {
            set => Change(() => friendsOnly = value);
        }

        public static bool Disabled
        {
            set => Change(() => off = value);
        }

        private static void Change(Action change)
        {
            if (on)
                Link.Leave();
            change();
            if (on)
                room = null;
        }

        public static void Enable()
        {
            on = true;
            room = null;
            ManagerRegistry.NetworkingClient.EventReceived += Receive;
        }

        public static void Disable()
        {
            on = false;
            ManagerRegistry.NetworkingClient.EventReceived -= Receive;
            Link.Leave();
            foreach (PhoneGhost ghost in ghosts.Values)
                ghost.Remove();
            ghosts.Clear();
        }

        public static void Update()
        {
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now != room)
            {
                room = now;
                Link.Reset();
                if (InRoom && !off)
                    Link.Join();
            }
            if (off)
                return;
            Link.Update();
            for (int i = 0; i < Link.People.Count; i++)
            {
                PhonePerson person = Link.People[i];
                if (!person.posed)
                    continue;
                if (!ghosts.TryGetValue(person.actor, out PhoneGhost ghost))
                    ghosts[person.actor] = ghost = new PhoneGhost();
                ghost.Update(person, RigOf(person.actor));
            }
        }

        /// <summary>Phones on a waist follow it once everybody has moved.</summary>
        public static void Follow()
        {
            foreach (PhonePerson person in Link.People)
                if (ghosts.TryGetValue(person.actor, out PhoneGhost ghost))
                    ghost.Hang(person, RigOf(person.actor));
        }

        /// <summary>The phone of someone who left goes away.</summary>
        public static void Left(int actor)
        {
            if (!ghosts.TryGetValue(actor, out PhoneGhost ghost))
                return;
            ghost.Remove();
            ghosts.Remove(actor);
        }

        private static Player PlayerOf(int actor) => InRoom ? PhotonNetwork.CurrentRoom.GetPlayer(actor) : null;

        public static VRRig RigOf(int actor)
        {
            Player player = PlayerOf(actor);
            return player == null ? null : Players.GetVRRigFromPlayer(player);
        }

        public static string NameOf(int actor)
        {
            Player player = PlayerOf(actor);
            string name = player == null ? "" : Players.CleanPlayerName(player.NickName ?? "").Trim();
            return name.Length == 0 ? "Someone" : name;
        }

        private static bool Allowed(int actor)
        {
            Player player = PlayerOf(actor);
            return player != null && !off && (!friendsOnly || Friends.IsPlayerFriend(player));
        }

        #region Blocking

        private static HashSet<string> Blocked
        {
            get
            {
                if (blocked != null)
                    return blocked;
                try { blocked = new HashSet<string>(File.Exists(BlockedFile) ? File.ReadAllLines(BlockedFile) : new string[0]); }
                catch (IOException exception)
                {
                    Logs.LogError($"Could not read who is blocked on the phone: {exception.Message}");
                    blocked = new HashSet<string>();
                }
                return blocked;
            }
        }

        private static bool IsBlocked(int actor) => Blocked.Count > 0 && PlayerOf(actor)?.UserId is string id && Blocked.Contains(id);

        public static void Block(int actor, bool block)
        {
            string id = PlayerOf(actor)?.UserId;
            if (string.IsNullOrEmpty(id))
                return;
            if (block)
                Blocked.Add(id);
            else
                Blocked.Remove(id);
            ToyPhone.Store("Blocked.txt", string.Join("\n", Blocked));
            if (block)
                Link.Block(actor);
            else
                Link.Unblock(actor);
        }

        #endregion

        private static void Raise(int[] targets, byte[] packet, bool certain)
        {
            if (!InRoom || off)
                return;
            if (targets == null && friendsOnly)
                targets = Friends.GetAllNetworkActorNumbers();
            if (targets != null && targets.Length == 0)
                return;
            RaiseEventOptions options = targets == null ? new RaiseEventOptions { Receivers = ReceiverGroup.Others } : new RaiseEventOptions { TargetActors = targets };
            PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, packet }, options, certain ? SendOptions.SendReliable : SendOptions.SendUnreliable);
        }

        private static void Receive(EventData data)
        {
            if (data.Code == Friends.FriendByte && !off && InRoom && room == PhotonNetwork.CurrentRoom.Name && data.CustomData is object[] args && args.Length >= 2 && args[0] is string command && command == Command && args[1] is byte[] packet)
                Link.Receive(data.Sender, packet);
        }
    }

    /// <summary>The phone of someone else. You can see it, but not use it.</summary>
    public sealed class PhoneGhost
    {
        private readonly PhoneCase body = new PhoneCase();
        private readonly PhoneMount mount = new PhoneMount();
        private readonly Transform holder, icons;
        private readonly ToyPanel panel;
        private readonly TextMeshProUGUI label;
        private readonly MeshRenderer glow;
        private readonly Dictionary<int, GameObject> pages = new Dictionary<int, GameObject>();
        private int shownApp = -1;
        private float ringAt;
        private bool placed;

        public PhoneGhost()
        {
            holder = new GameObject("iiMenu_PhoneOf").transform;
            holder.SetParent(ToyWorld.Root, false);
            body.Build(holder);
            panel = ToyPhone.MakePanel(holder);
            Transform back = panel.Page("Back");
            panel.Box(back, new Rect(0f, 0f, panel.size.x, panel.size.y), new Color(0.07f, 0.08f, 0.1f), 34f);
            label = panel.Text(back, new Rect(20f, 540f, panel.size.x - 40f, 90f), "", 54f, color: Color.white);
            icons = panel.Page("Icons");
            glow = ToyKit.Quad("Lamp", holder, ToyKit.Glow);
            glow.transform.localPosition = ToyPhone.LampAt;
            glow.transform.localScale = Vector3.one * 0.05f;
            glow.enabled = false;
        }

        public void Update(PhonePerson person, VRRig rig)
        {
            bool here = rig != null && Place(person, rig);
            if (holder.gameObject.activeSelf != here)
                holder.gameObject.SetActive(here);
            if (!here)
            {
                placed = false;
                return;
            }

            PhoneShown shown = person.shown;
            holder.localScale = Vector3.one * (shown.scale * 0.1f * rig.scaleFactor);
            body.Paint(shown.stock, shown.rainbow ? PhoneLook.Rainbow : (Color)shown.color);
            glow.enabled = shown.lamp;
            if (shown.app != shownApp)
                Show(shown.app);
            if (shown.ringing && Time.time > ringAt)
            {
                ringAt = Time.time + 2f;
                ToyWorld.Play(PhoneSounds.Get("ring0"), holder.position, 0.35f * PhoneLook.Volume, 1f, null);
            }
        }

        public void Hang(PhonePerson person, VRRig rig)
        {
            int hip = person.place == PhonePlace.LeftHip ? 1 : person.place == PhonePlace.RightHip ? 2 : 0;
            mount.Show(rig, hip > 0 ? hip : person.shown.mount, rig == null ? 1f : person.shown.scale * 0.1f * rig.scaleFactor, hip > 0 ? holder : null);
        }

        private bool Place(PhonePerson person, VRRig rig)
        {
            Vector3 position = person.position;
            Quaternion rotation = person.rotation;
            float scale = rig.scaleFactor;
            if (person.place == PhonePlace.LeftHand || person.place == PhonePlace.RightHand)
            {
                if (!ToyPlayer.RigHand(rig, person.place == PhonePlace.LeftHand, out Vector3 hand, out Quaternion turn))
                    return false;
                holder.SetPositionAndRotation(hand + turn * position * scale, turn * rotation);
                return placed = true;
            }

            if (person.place != PhonePlace.World)
                return placed = true;
            Transform head = rig.headMesh.transform;
            if ((position - head.position).sqrMagnitude > 10000f)
                return false;

            position += person.velocity * Mathf.Min(Time.unscaledTime - person.posedAt, 0.12f);
            float blend = placed && (holder.position - position).sqrMagnitude < 9f ? 1f - Mathf.Exp(-16f * Time.deltaTime) : 1f;
            holder.SetPositionAndRotation(Vector3.Lerp(holder.position, position, blend), Quaternion.Slerp(holder.rotation, rotation, blend));
            return placed = true;
        }

        private void Show(int app)
        {
            if (pages.TryGetValue(shownApp, out GameObject before))
                before.SetActive(false);
            shownApp = app;
            if (!pages.TryGetValue(app, out GameObject page))
            {
                Transform icon = panel.Page(PhoneIcons.All[app].name);
                icon.SetParent(icons, false);
                icon.localScale = Vector3.one * 2f;
                ((RectTransform)icon).anchoredPosition = PhoneIcons.Center(panel, new Vector2(panel.size.x * 0.5f, 410f), 2f);
                PhoneIcons.Draw(panel, icon, app);
                pages[app] = page = icon.gameObject;
            }
            page.SetActive(true);
            ToyPlayer.StyleText(label, PhoneIcons.All[app].name);
        }

        public void Remove()
        {
            body.Free();
            mount.Free();
            if (holder != null)
                Object.Destroy(holder.gameObject);
        }
    }
}
