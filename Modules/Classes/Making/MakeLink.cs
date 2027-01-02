/*
 * ii's Stupid Menu  Modules/Classes/Making/MakeLink.cs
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

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace iiMenu.Modules.Classes.Making
{
    /// <summary>What a record in a packet is. They are sent as numbers, so only add new ones.</summary>
    public enum MakeKind : byte
    {
        Hello = 1, HelloBack, Bye,
        Stroke = 10, StrokeGone, PenClear,
        Spray = 20, Stencil, SprayClear,
        Print = 30, PrintGone, PrintMove, Photo,
        Sign = 40,
        Board = 50, BoardPlace, BoardOrder, CardAsk,
        Note = 60, NoteGone
    }

    /// <summary>
    /// Carries what people make between them. Everything waits in one line and leaves in small packets, so a big drawing never gets in the way of the game.
    /// It only knows numbers of people, so it can be tested without the game.
    /// </summary>
    public sealed class MakeLink
    {
        public const int Largest = 1150, Farthest = 20000;
        private const byte Version = 1;
        private const int MostPackets = 50, MostWaiting = 4000, Tries = 3;
        private const float Gap = 0.1f, ToldGap = 5f;

        private readonly Action<int[], byte[], bool> raise;
        private readonly Func<int, bool> allowed;
        private readonly Func<float> clock;
        private readonly Action<int> joined, left;
        private readonly Action<int, MakeKind, BinaryReader> heard;

        private readonly List<int> people = new List<int>();
        private readonly Dictionary<int, (int tries, float at)> greets = new Dictionary<int, (int, float)>();
        private readonly Dictionary<int, float> owed = new Dictionary<int, float>(), told = new Dictionary<int, float>();
        private readonly Dictionary<int, (float since, int count)> counts = new Dictionary<int, (float, int)>();
        private readonly Queue<(int to, byte[] record)> waiting = new Queue<(int, byte[])>();
        private readonly MemoryStream packet = new MemoryStream();
        private readonly List<int> gone = new List<int>();
        private float sendAt;
        private int[] everyone = Array.Empty<int>();

        public IReadOnlyList<int> People => people;
        public int Waiting => waiting.Count;

        public MakeLink(Action<int[], byte[], bool> raise, Func<int, bool> allowed, Func<float> clock, Action<int> joined, Action<int> left, Action<int, MakeKind, BinaryReader> heard)
        {
            this.raise = raise;
            this.allowed = allowed;
            this.clock = clock;
            this.joined = joined;
            this.left = left;
            this.heard = heard;
        }

        public void Reset()
        {
            for (int i = people.Count - 1; i >= 0; i--)
                Drop(people[i]);
            greets.Clear();
            owed.Clear();
            told.Clear();
            counts.Clear();
            waiting.Clear();
        }

        private void Drop(int actor)
        {
            if (!people.Remove(actor))
                return;
            everyone = people.ToArray();
            owed.Remove(actor);
            left(actor);
        }

        /// <summary>Looks who is here. Only says hello while you make something, and stops after a few tries.</summary>
        public void Meet(IReadOnlyList<int> room, bool active)
        {
            gone.Clear();
            foreach (int actor in people)
                if (!Contains(room, actor) || !allowed(actor))
                    gone.Add(actor);
            foreach (int actor in gone)
            {
                if (Contains(room, actor))
                    raise(new[] { actor }, Single(MakeKind.Bye), true);
                Drop(actor);
                greets.Remove(actor);
            }
            if (!active)
                return;
            float now = clock();
            for (int i = 0; i < room.Count; i++)
            {
                int actor = room[i];
                if (people.Contains(actor) || !allowed(actor))
                    continue;
                (int tries, float at) = greets.TryGetValue(actor, out (int, float) before) ? before : (0, 0f);
                if (tries >= Tries || tries > 0 && now < at)
                    continue;
                greets[actor] = (tries + 1, now + 6f * (tries + 1));
                raise(new[] { actor }, Single(MakeKind.Hello), true);
            }
        }

        /// <summary>Someone may see you again, so they get a new hello.</summary>
        public void Again(int actor) => greets.Remove(actor);

        private static bool Contains(IReadOnlyList<int> list, int value)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == value)
                    return true;
            return false;
        }

        #region Sending

        private static byte[] Record(MakeKind kind, Action<BinaryWriter> write)
        {
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write((ushort)0);
                writer.Write((byte)kind);
                write?.Invoke(writer);
                byte[] record = stream.ToArray();
                if (record.Length + 1 > Largest)
                    throw new ArgumentException($"{kind} is too big to send");
                record[0] = (byte)(record.Length - 2);
                record[1] = (byte)((record.Length - 2) >> 8);
                return record;
            }
        }

        private static byte[] Single(MakeKind kind, Action<BinaryWriter> write = null)
        {
            byte[] record = Record(kind, write), all = new byte[record.Length + 1];
            all[0] = Version;
            record.CopyTo(all, 1);
            return all;
        }

        /// <summary>Waits in line, and always arrives in this order. To 0 is for everyone who is there.</summary>
        public void Send(MakeKind kind, Action<BinaryWriter> write = null, int to = 0)
        {
            if (people.Count == 0 || to != 0 && !people.Contains(to))
                return;
            if (waiting.Count >= MostWaiting)
            {
                // Far too much at once: start over with everything as it is now
                waiting.Clear();
                foreach (int actor in people)
                    owed[actor] = clock() + ToldGap;
                return;
            }
            waiting.Enqueue((to, Record(kind, write)));
        }

        /// <summary>Goes out right away. Only for places that are sent again and again, or what does not fit in line.</summary>
        public void SendNow(MakeKind kind, Action<BinaryWriter> write, bool certain = false, int to = 0)
        {
            if (people.Count > 0 && (to == 0 || people.Contains(to)))
                raise(to == 0 ? everyone : new[] { to }, Single(kind, write), certain);
        }

        public void Update()
        {
            float now = clock();
            if (owed.Count > 0)
            {
                gone.Clear();
                foreach (KeyValuePair<int, float> pair in owed)
                    if (now >= pair.Value)
                        gone.Add(pair.Key);
                foreach (int actor in gone)
                {
                    owed.Remove(actor);
                    told[actor] = now;
                    joined(actor);
                }
            }
            if (waiting.Count == 0 || now < sendAt)
                return;
            sendAt = now + Gap;

            packet.SetLength(0);
            packet.WriteByte(Version);
            int target = waiting.Peek().to;
            while (waiting.Count > 0 && waiting.Peek().to == target && packet.Length + waiting.Peek().record.Length <= Largest)
            {
                byte[] record = waiting.Dequeue().record;
                packet.Write(record, 0, record.Length);
            }
            if (target == 0 ? people.Count > 0 : people.Contains(target))
                raise(target == 0 ? everyone : new[] { target }, packet.ToArray(), true);
        }

        #endregion

        #region Hearing

        public void Receive(int sender, byte[] bytes)
        {
            if (bytes == null || bytes.Length < 4 || bytes.Length > Largest + 300 || bytes[0] != Version || !allowed(sender))
                return;
            float now = clock();
            (float since, int count) = counts.TryGetValue(sender, out (float, int) before) ? before : (now, 0);
            if (now > since + 1f)
                (since, count) = (now, 0);
            counts[sender] = (since, count + 1);
            if (count >= MostPackets)
                return;

            for (int at = 1; at + 3 <= bytes.Length;)
            {
                int length = bytes[at] | bytes[at + 1] << 8;
                if (length < 1 || at + 2 + length > bytes.Length)
                    return;
                Hear(sender, (MakeKind)bytes[at + 2], bytes, at + 3, length - 1);
                at += 2 + length;
            }
        }

        private void Hear(int sender, MakeKind kind, byte[] bytes, int from, int length)
        {
            if (kind == MakeKind.Hello || kind == MakeKind.HelloBack)
            {
                if (!people.Contains(sender))
                {
                    people.Add(sender);
                    everyone = people.ToArray();
                }
                if (owed.ContainsKey(sender))
                    return;
                owed[sender] = told.TryGetValue(sender, out float last) ? Mathf.Max(clock(), last + ToldGap) : clock();
                if (kind == MakeKind.Hello)
                    raise(new[] { sender }, Single(MakeKind.HelloBack), true);
                return;
            }
            if (!people.Contains(sender))
                return;
            if (kind == MakeKind.Bye)
            {
                Drop(sender);
                greets[sender] = (Tries, 0f);
                return;
            }
            try
            {
                using (MemoryStream stream = new MemoryStream(bytes, from, length, false))
                using (BinaryReader reader = new BinaryReader(stream))
                    heard(sender, kind, reader);
            }
            catch (Exception exception) when (exception is IOException || exception is InvalidDataException || exception is ArgumentException || exception is FormatException)
            {
            }
        }

        #endregion

        #region Numbers

        public static void Write(BinaryWriter writer, Vector3 value)
        {
            writer.Write(value.x);
            writer.Write(value.y);
            writer.Write(value.z);
        }

        public static Vector3 ReadPlace(BinaryReader reader)
        {
            Vector3 value = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            if (!(Mathf.Abs(value.x) <= Farthest) || !(Mathf.Abs(value.y) <= Farthest) || !(Mathf.Abs(value.z) <= Farthest))
                throw new InvalidDataException("Too far away");
            return value;
        }

        private const float Step = 0.002f;
        public const float Span = Step * 32000f;

        /// <summary>A place close to another one, in steps of 2 mm.</summary>
        public static void WriteNear(BinaryWriter writer, Vector3 value, Vector3 from)
        {
            for (int i = 0; i < 3; i++)
                writer.Write((short)Mathf.RoundToInt(Mathf.Clamp((value[i] - from[i]) / Step, -32000f, 32000f)));
        }

        public static Vector3 ReadNear(BinaryReader reader, Vector3 from) =>
            from + new Vector3(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16()) * Step;

        public static void Write(BinaryWriter writer, Quaternion value)
        {
            for (int i = 0; i < 4; i++)
                writer.Write((short)(Mathf.Clamp(value[i], -1f, 1f) * 32767f));
        }

        public static Quaternion ReadTurn(BinaryReader reader)
        {
            Quaternion value = new Quaternion(reader.ReadInt16() / 32767f, reader.ReadInt16() / 32767f, reader.ReadInt16() / 32767f, reader.ReadInt16() / 32767f);
            float size = Mathf.Sqrt(Quaternion.Dot(value, value));
            if (size < 0.7f || size > 1.3f)
                throw new InvalidDataException("Not a rotation");
            return new Quaternion(value.x / size, value.y / size, value.z / size, value.w / size);
        }

        public static void WriteWay(BinaryWriter writer, Vector3 way)
        {
            for (int i = 0; i < 3; i++)
                writer.Write((sbyte)Mathf.RoundToInt(Mathf.Clamp(way[i], -1f, 1f) * 127f));
        }

        public static Vector3 ReadWay(BinaryReader reader)
        {
            Vector3 way = new Vector3(reader.ReadSByte(), reader.ReadSByte(), reader.ReadSByte());
            if (way.sqrMagnitude < 100f)
                throw new InvalidDataException("Not a direction");
            return way / Mathf.Sqrt(way.sqrMagnitude);
        }

        public static float ReadSize(BinaryReader reader, float least, float most)
        {
            float size = reader.ReadSingle();
            if (!(size >= least * 0.99f) || !(size <= most * 1.01f))
                throw new InvalidDataException("Bad size");
            return Mathf.Clamp(size, least, most);
        }

        #endregion
    }
}
