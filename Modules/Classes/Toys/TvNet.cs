/*
 * ii's Stupid Menu  Modules/Classes/Toys/TvNet.cs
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
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Classes.Emulators;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Toys
{
    public enum TvKind : byte { Desktop, Emulator }

    /// <summary>A picture in blocks of 16 by 16 pixels. Strips of blocks travel as JPEGs without their header, which is the same for every strip.</summary>
    internal static class TvPicture
    {
        public const int Block = 16, MostBlocks = 256, MostInStrip = 64;
        private const int Fewest = 4, Most = 32, Wanted = 220;

        private static readonly int[] qualities = { 75, 50, 34, 22, 14 };
        private static readonly byte[][] heads = new byte[qualities.Length][];

        public static int Levels => qualities.Length;

        public static void Grid(float aspect, out int columns, out int rows)
        {
            rows = Mathf.Clamp(Mathf.RoundToInt(Mathf.Sqrt(Wanted / aspect)), Fewest, Most);
            columns = Mathf.Clamp(Mathf.RoundToInt(rows * aspect), Fewest, Mathf.Min(Most, MostBlocks / rows));
        }

        public static bool Fits(int columns, int rows) => columns >= Fewest && rows >= Fewest && columns <= Most && rows <= Most && columns * rows <= MostBlocks;

        private static byte[] Encode(byte[] pixels, int count, int level) =>
            ImageConversion.EncodeArrayToJPG(pixels, GraphicsFormat.R8G8B8A8_SRGB, (uint)(count * Block), Block, 0, qualities[level]);

        private static byte[] Head(int level)
        {
            if (heads[level] != null)
                return heads[level];
            byte[] file = Encode(new byte[Block * Block * 4], 1, level);
            for (int at = 2;; at += 2 + (file[at + 2] << 8 | file[at + 3]))
                if (file[at + 1] == 218)
                {
                    Array.Resize(ref file, at + 2 + (file[at + 2] << 8 | file[at + 3]));
                    return heads[level] = file;
                }
        }

        /// <summary>The strip is where the data starts and how long it is, in the JPEG that comes back.</summary>
        public static byte[] Pack(byte[] pixels, int count, int level, out int from, out int length)
        {
            byte[] file = Encode(pixels, count, level);
            from = Head(level).Length;
            length = file.Length - from - 2;
            return file;
        }

        /// <summary>Puts the header back, and takes nothing that could mean more than the pixels of this strip.</summary>
        public static byte[] Unpack(byte[] data, int from, int length, int count, int level)
        {
            for (int i = from; i < from + length; i++)
                if (data[i] == 255 && (i + 1 == from + length || data[i + 1] != 0))
                    return null;
            byte[] head = Head(level), file = new byte[head.Length + length + 2];
            head.CopyTo(file, 0);
            for (int at = 2; at < head.Length; at += 2 + (head[at + 2] << 8 | head[at + 3]))
                if (head[at + 1] == 192 || head[at + 1] == 193)
                    (file[at + 7], file[at + 8]) = ((byte)(count * Block >> 8), (byte)(count * Block));
            Buffer.BlockCopy(data, from, file, head.Length, length);
            (file[file.Length - 2], file[file.Length - 1]) = (255, 217);
            return file;
        }
    }

    /// <summary>Turns what a TV shows into packets. Only the blocks that changed go out, and the next picture is taken once the last one is sent.</summary>
    internal sealed class TvCast
    {
        private const int Goal = 2900, Noise = 6000, Least = 160;
        private const float GrabEvery = 0.1f, Settled = 1f, Stale = 15f;

        private readonly Queue<byte[]> ready = new Queue<byte[]>();
        private readonly float[] perBlock = { 60f, 45f, 35f, 28f, 22f };
        private readonly byte[] packing = new byte[TvLink.Room];
        private readonly int[] changed = new int[TvPicture.MostBlocks], calm = new int[TvPicture.MostBlocks];
        private readonly byte[] strip = new byte[TvPicture.MostBlocks * TvPicture.Block * TvPicture.Block * 4];
        private readonly Action encode;
        private readonly Action<AsyncGPUReadbackRequest> read;
        private RenderTexture small;
        private byte[] pixels, known;
        private byte[] doubts;
        private float[] sentAt;
        private int used, level, turn;
        private float grabAt, grabbedAt;
        private bool full, disposed, force = true;
        private volatile bool busy;

        public Vector3 position, toldPosition;
        public Quaternion rotation, toldRotation;
        public float scale, aspect, toldScale, toldAspect, toldAt = -99f;
        public Texture picture;
        public bool toldLit;
        public int columns, rows;
        public ushort number;
        /// <summary>Goes up until the TV shows itself again.</summary>
        public int idle;

        public TvCast()
        {
            encode = Encode;
            read = Read;
        }

        /// <summary>Everything goes out again, for someone who has nothing yet.</summary>
        public void Restart()
        {
            force = true;
            if (!busy)
                ready.Clear();
        }

        public bool Waiting => !busy && ready.Count > 0;

        public byte[] Next(out bool last)
        {
            byte[] next = ready.Dequeue();
            last = ready.Count == 0;
            return next;
        }

        public void Update(float now)
        {
            if (busy)
                return;
            if (picture == null)
            {
                Restart();
                return;
            }
            if (ready.Count > 0 || now < grabAt)
                return;
            TvPicture.Grid(aspect, out int newColumns, out int newRows);
            if (small == null || newColumns != columns || newRows != rows)
            {
                if (small != null)
                    Object.Destroy(small);
                (columns, rows) = (newColumns, newRows);
                small = new RenderTexture(columns * TvPicture.Block, rows * TvPicture.Block, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                pixels = new byte[small.width * small.height * 4];
                known = new byte[pixels.Length];
                doubts = new byte[columns * rows];
                sentAt = new float[columns * rows];
                force = true;
            }
            grabAt = now + GrabEvery;
            grabbedAt = now;
            full = force;
            force = false;
            busy = true;
            Graphics.Blit(picture, small);
            AsyncGPUReadback.Request(small, 0, TextureFormat.RGBA32, read);
        }

        private void Read(AsyncGPUReadbackRequest request)
        {
            if (disposed || request.hasError)
            {
                force |= full;
                busy = false;
                return;
            }
            request.GetData<byte>().CopyTo(pixels);
            Task.Run(encode);
        }

        private void Encode()
        {
            try
            {
                int count = 0, still = 0, blocks = columns * rows;
                for (int i = 0; i < blocks; i++)
                {
                    int block = (i + turn) % blocks;
                    if (full || Differs(block))
                        changed[count++] = block;
                    else if (grabbedAt > sentAt[block] + (doubts[block] == 2 ? 0f : doubts[block] == 1 ? Settled : Stale))
                        calm[still++] = block;
                }
                used = 0;
                if (count > 0)
                {
                    level = Mathf.Max(0, level - 1);
                    Gather(changed, 0, count);
                    while (level < TvPicture.Levels - 1 && Measure(count) > Goal)
                        level++;
                    Pack(count);
                }
                // What is left of the last packet makes blocks sharp that stopped moving, which also replaces what got lost
                Polish(still);
                Flush();
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not send a TV picture: {exception}");
                force = true;
            }
            busy = false;
        }

        private int Measure(int count)
        {
            TvPicture.Pack(strip, count, level, out _, out int length);
            perBlock[level] = length / (float)count;
            return length + count;
        }

        private bool Differs(int block)
        {
            int wide = columns * TvPicture.Block, from = (block / columns * wide + block % columns) * TvPicture.Block * 4, sum = 0;
            for (int y = 0; y < TvPicture.Block; y++, from += wide * 4)
            {
                for (int i = from; i < from + TvPicture.Block * 4; i += 4)
                {
                    int red = pixels[i] - known[i], green = pixels[i + 1] - known[i + 1], blue = pixels[i + 2] - known[i + 2];
                    sum += red * red + green * green + blue * blue;
                }
                if (sum > Noise)
                    return true;
            }
            return false;
        }

        // The blocks side by side, as one wide picture
        private void Gather(int[] list, int from, int count)
        {
            const int Line = TvPicture.Block * 4;
            for (int i = 0; i < count; i++)
                for (int y = 0; y < TvPicture.Block; y++)
                    Buffer.BlockCopy(pixels, Place(list[from + i], y), strip, (y * count + i) * Line, Line);
        }

        private int Place(int block, int line) => ((block / columns * TvPicture.Block + line) * columns + block % columns) * TvPicture.Block * 4;

        private void Pack(int count)
        {
            for (int at = 0; at < count;)
            {
                int taken = Add(changed, at, count - at, level);
                if (taken == 0)
                    Flush();
                for (int i = at; i < at + taken; i++)
                    Sent(changed[i], 2);
                at += taken;
            }
        }

        private void Polish(int count)
        {
            for (int at = 0; at < count;)
            {
                int taken = Add(calm, at, count - at, 0);
                if (taken == 0)
                    return;
                for (int i = at; i < at + taken; i++)
                    Sent(calm[i], (byte)Mathf.Max(doubts[calm[i]] - 1, 0));
                turn = calm[at + taken - 1] + 1;
                at += taken;
            }
        }

        private void Sent(int block, byte doubt)
        {
            doubts[block] = doubt;
            sentAt[block] = grabbedAt;
            for (int y = 0; y < TvPicture.Block; y++)
                Buffer.BlockCopy(pixels, Place(block, y), known, Place(block, y), TvPicture.Block * 4);
        }

        /// <summary>Puts as many blocks as fit into the packet. Zero when it has no room left.</summary>
        private int Add(int[] list, int from, int left, int quality)
        {
            int room = packing.Length - used;
            if (used > 0 && room < Least)
                return 0;
            int count = Mathf.Clamp((int)((room - 4) / (perBlock[quality] + 1f)), 1, Mathf.Min(left, TvPicture.MostInStrip));
            while (true)
            {
                Gather(list, from, count);
                byte[] file = TvPicture.Pack(strip, count, quality, out int start, out int length);
                perBlock[quality] = Mathf.Lerp(perBlock[quality], length / (float)count, 0.5f);
                int size = 4 + count + length;
                if (size > room)
                {
                    if (count == 1)
                        return used > 0 ? 0 : throw new System.IO.InvalidDataException("A block does not fit into a packet");
                    count = Mathf.Clamp((int)(count * (room * 0.95f / size)), 1, count - 1);
                    continue;
                }
                packing[used++] = (byte)quality;
                packing[used++] = (byte)count;
                packing[used++] = (byte)length;
                packing[used++] = (byte)(length >> 8);
                for (int i = 0; i < count; i++)
                    packing[used++] = (byte)list[from + i];
                Buffer.BlockCopy(file, start, packing, used, length);
                used += length;
                return count;
            }
        }

        private void Flush()
        {
            if (used == 0)
                return;
            if (ready.Count == 0)
                number++;
            ready.Enqueue(packing.AsSpan(0, used).ToArray());
            used = 0;
        }

        public void Remove()
        {
            disposed = true;
            if (small != null)
                Object.Destroy(small);
        }
    }

    /// <summary>The TV of a friend as it came in.</summary>
    public sealed class TvView
    {
        private const float Patience = 0.5f;

        private readonly int[] blocks = new int[TvPicture.MostInStrip];
        private Texture2D strip;
        private int columns, rows;
        private ushort number;
        private bool started, dirty;
        private float dirtyAt;

        public Vector3 position;
        public Quaternion rotation;
        public float scale, aspect, heardAt;
        public bool lit;
        public Texture2D Picture { get; private set; }

        public void Read(byte[] packet, BinaryReader reader, float now)
        {
            Vector3 newPosition = ToyNet.ReadPoint(reader);
            Quaternion newRotation = ToyNet.ReadRotation(reader);
            float newScale = ToyNet.ReadNumber(reader, 0.02f, 8f), newAspect = ToyNet.ReadNumber(reader, 0.25f, 4f);
            int newColumns = reader.ReadByte(), newRows = reader.ReadByte(), flags = reader.ReadByte();
            ushort newNumber = reader.ReadUInt16();
            int late = (short)(number - newNumber);
            if (started && late > 0 && late < 200)
                return;

            (position, rotation, scale, aspect, heardAt, lit) = (newPosition, newRotation, newScale, newAspect, now, (flags & 2) != 0);
            if (reader.BaseStream.Position == packet.Length || !TvPicture.Fits(newColumns, newRows))
                return;
            if (dirty && newNumber != number)
                Show();
            started = true;
            number = newNumber;
            if (Picture == null || newColumns != columns || newRows != rows)
            {
                if (Picture != null)
                    Object.Destroy(Picture);
                (columns, rows) = (newColumns, newRows);
                Picture = new Texture2D(columns * TvPicture.Block, rows * TvPicture.Block, TextureFormat.RGB24, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
                Picture.GetRawTextureData<byte>().AsSpan().Clear();
                dirty = true;
            }

            while (reader.BaseStream.Position < packet.Length)
            {
                int level = reader.ReadByte(), count = reader.ReadByte(), length = reader.ReadUInt16();
                if (level >= TvPicture.Levels || count == 0 || count > blocks.Length || reader.BaseStream.Position + count + length > packet.Length)
                    break;
                bool fine = length > 0;
                for (int i = 0; i < count; i++)
                    fine &= (blocks[i] = reader.ReadByte()) < columns * rows;
                int from = (int)reader.BaseStream.Position;
                byte[] file = fine ? TvPicture.Unpack(packet, from, length, count, level) : null;
                if (file == null)
                    break;
                reader.BaseStream.Position = from + length;
                Draw(file, count);
            }
            if (!dirty)
                dirtyAt = now;
            dirty = true;
            if ((flags & 1) != 0)
                Show();
        }

        private void Draw(byte[] file, int count)
        {
            const int Line = TvPicture.Block * 3;
            if (strip == null)
                strip = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (!strip.LoadImage(file, false) || strip.width != count * TvPicture.Block || strip.height != TvPicture.Block || strip.format != TextureFormat.RGB24)
                return;
            NativeArray<byte> from = strip.GetRawTextureData<byte>(), to = Picture.GetRawTextureData<byte>();
            for (int i = 0; i < count; i++)
                for (int y = 0; y < TvPicture.Block; y++)
                    NativeArray<byte>.Copy(from, (y * count + i) * Line, to, ((blocks[i] / columns * TvPicture.Block + y) * columns + blocks[i] % columns) * Line, Line);
        }

        private void Show()
        {
            dirty = false;
            Picture.Apply(true);
        }

        /// <summary>A picture whose end got lost is shown without it.</summary>
        public void Update(float now)
        {
            if (dirty && now > dirtyAt + Patience)
                Show();
        }

        public void Remove()
        {
            if (Picture != null)
                Object.Destroy(Picture);
            if (strip != null)
                Object.Destroy(strip);
        }
    }

    /// <summary>Who watches your TVs and whose you watch. A friend who wants to see them asks every few seconds, and nothing is sent without that.</summary>
    public sealed class TvLink
    {
        private enum Packet : byte { Watch = 1, Unwatch, Screen, Gone }

        private const byte Version = 1;
        private const int LargestPacket = 1000, Header = 32, MostPackets = 25, MostWatchers = 10, MostViews = 4;
        private const float SendEvery = 0.1f, AskEvery = 3f, AskedFor = 10f, Silence = 5f, RestEvery = 1f;
        internal const int Room = LargestPacket - Header;

        private readonly Action<int[], byte[], bool> raise;
        private readonly Func<int, bool> allowed;
        private readonly Func<int[]> friends;
        private readonly Func<float> clock;

        private readonly TvCast[] casts = new TvCast[Enum.GetValues(typeof(TvKind)).Length];
        private readonly Dictionary<int, float> watchers = new Dictionary<int, float>();
        private readonly Dictionary<(int actor, TvKind kind), TvView> views = new Dictionary<(int, TvKind), TvView>();
        private readonly Dictionary<int, (float since, int count)> counts = new Dictionary<int, (float, int)>();
        private readonly List<int> leaving = new List<int>();
        private readonly List<(int actor, TvKind kind)> lost = new List<(int, TvKind)>();
        private readonly MemoryStream buffer = new MemoryStream();
        private readonly BinaryWriter writer;
        private int[] targets = Array.Empty<int>();
        private float sendAt, askAt, checkAt;
        private int turn;
        private bool sharing, watching;

        public IReadOnlyDictionary<(int actor, TvKind kind), TvView> Views => views;
        public bool Active => sharing || watching;

        /// <summary>raise sends to these people and no one else, allowed says who is a friend and friends gives all of them in the room.</summary>
        public TvLink(Action<int[], byte[], bool> raise, Func<int, bool> allowed, Func<int[]> friends, Func<float> clock)
        {
            (this.raise, this.allowed, this.friends, this.clock) = (raise, allowed, friends, clock);
            writer = new BinaryWriter(buffer);
        }

        public int Watching(TvKind kind) => casts[(int)kind] != null ? targets.Length : 0;

        public void Share(bool on)
        {
            sharing = on;
            if (on)
                return;
            for (int i = 0; i < casts.Length; i++)
                Hide((TvKind)i);
            watchers.Clear();
            targets = Array.Empty<int>();
        }

        public void Watch(bool on)
        {
            watching = on;
            askAt = 0f;
            if (on)
                return;
            int[] all = friends();
            if (all.Length > 0)
                raise(all, new[] { Version, (byte)Packet.Unwatch }, true);
            RemoveViews();
        }

        /// <summary>Forgets everyone, for when the room is a different one.</summary>
        public void Reset()
        {
            watchers.Clear();
            targets = Array.Empty<int>();
            counts.Clear();
            askAt = 0f;
            RemoveViews();
        }

        private void RemoveViews()
        {
            foreach (TvView view in views.Values)
                view.Remove();
            views.Clear();
        }

        /// <summary>Call it every frame while the TV is there. Without a picture friends see it turned off.</summary>
        public void Show(TvKind kind, Transform stand, float aspect, Texture picture)
        {
            if (!sharing)
                return;
            TvCast cast = casts[(int)kind] ??= new TvCast();
            (cast.position, cast.rotation, cast.scale, cast.aspect, cast.picture) = (stand.position, stand.rotation, stand.localScale.x, Mathf.Clamp(aspect, 0.25f, 4f), picture);
            cast.idle = 0;
        }

        public void Hide(TvKind kind)
        {
            TvCast cast = casts[(int)kind];
            if (cast == null)
                return;
            casts[(int)kind] = null;
            cast.Remove();
            if (targets.Length > 0)
                raise(targets, new[] { Version, (byte)Packet.Gone, (byte)kind }, true);
        }

        public void Update()
        {
            float now = clock();
            bool check = now >= checkAt;
            if (check)
            {
                checkAt = now + SendEvery;
                Check(now);
            }
            for (int i = 0; i < casts.Length; i++)
                if (casts[i] != null && ++casts[i].idle > 30)
                    Hide((TvKind)i);
            if (targets.Length > 0)
            {
                foreach (TvCast cast in casts)
                    cast?.Update(now);
                if (now >= sendAt)
                    Send(now);
            }
            if (watching && now >= askAt)
            {
                askAt = now + AskEvery;
                int[] all = friends();
                if (all.Length > 0)
                    raise(all, new[] { Version, (byte)Packet.Watch }, false);
            }

            foreach (KeyValuePair<(int actor, TvKind kind), TvView> view in views)
                if (now > view.Value.heardAt + Silence || check && !allowed(view.Key.actor))
                    lost.Add(view.Key);
                else
                    view.Value.Update(now);
            foreach ((int actor, TvKind kind) in lost)
                Drop(actor, kind);
            lost.Clear();
        }

        private void Check(float now)
        {
            foreach (KeyValuePair<int, float> watcher in watchers)
                if (now > watcher.Value + AskedFor || !allowed(watcher.Key))
                    leaving.Add(watcher.Key);
            foreach (int actor in leaving)
                watchers.Remove(actor);
            if (leaving.Count > 0)
                targets = watchers.Keys.ToArray();
            leaving.Clear();
        }

        private void Drop(int actor, TvKind kind)
        {
            if (views.TryGetValue((actor, kind), out TvView view))
                view.Remove();
            views.Remove((actor, kind));
        }

        // One packet at a time for everyone together, ten times a second at most, whatever happens on the screens
        private void Send(float now)
        {
            for (int i = 0; i < casts.Length; i++)
            {
                int index = (turn + i) % casts.Length;
                TvCast cast = casts[index];
                if (cast == null)
                    continue;
                bool lit = cast.picture != null, picture = lit && cast.Waiting;
                bool moved = (cast.position - cast.toldPosition).sqrMagnitude > 0.00001f || Quaternion.Angle(cast.rotation, cast.toldRotation) > 0.5f || cast.scale != cast.toldScale || cast.aspect != cast.toldAspect || lit != cast.toldLit;
                if (!picture && !moved && now < cast.toldAt + RestEvery)
                    continue;

                (cast.toldPosition, cast.toldRotation, cast.toldScale, cast.toldAspect, cast.toldLit, cast.toldAt) = (cast.position, cast.rotation, cast.scale, cast.aspect, lit, now);
                turn = index + 1;
                sendAt = Mathf.Max(sendAt + SendEvery, now);
                bool last = false;
                byte[] body = picture ? cast.Next(out last) : null;
                buffer.SetLength(0);
                writer.Write(Version);
                writer.Write((byte)Packet.Screen);
                writer.Write((byte)index);
                ToyNet.Write(writer, cast.position);
                ToyNet.Write(writer, cast.rotation);
                ToyNet.Small(writer, cast.scale);
                ToyNet.Small(writer, cast.aspect);
                writer.Write((byte)cast.columns);
                writer.Write((byte)cast.rows);
                writer.Write((byte)((last ? 1 : 0) | (lit ? 2 : 0)));
                writer.Write(cast.number);
                if (picture)
                    writer.Write(body);
                raise(targets, buffer.ToArray(), false);
                return;
            }
        }

        public void Receive(int sender, byte[] packet)
        {
            if (packet.Length < 2 || packet.Length > LargestPacket || packet[0] != Version || !allowed(sender))
                return;
            float now = clock();
            (float since, int count) = counts.TryGetValue(sender, out (float, int) before) ? before : (now, 0);
            if (now > since + 1f)
                (since, count) = (now, 0);
            counts[sender] = (since, count + 1);
            if (count >= MostPackets)
                return;

            switch ((Packet)packet[1])
            {
                case Packet.Watch:
                    if (!sharing || !watchers.ContainsKey(sender) && watchers.Count >= MostWatchers)
                        return;
                    bool known = watchers.ContainsKey(sender);
                    watchers[sender] = now;
                    if (known)
                        return;
                    targets = watchers.Keys.ToArray();
                    foreach (TvCast cast in casts)
                        cast?.Restart();
                    return;
                case Packet.Unwatch:
                    if (watchers.Remove(sender))
                        targets = watchers.Keys.ToArray();
                    return;
                case Packet.Gone:
                    if (packet.Length == 3)
                        Drop(sender, (TvKind)packet[2]);
                    return;
                case Packet.Screen:
                    if (watching && packet.Length >= Header && packet[2] < casts.Length)
                        Screen(sender, (TvKind)packet[2], packet, now);
                    return;
            }
        }

        private void Screen(int sender, TvKind kind, byte[] packet, float now)
        {
            bool known = views.TryGetValue((sender, kind), out TvView view);
            if (!known && views.Count >= MostViews)
                return;
            view ??= new TvView();
            using MemoryStream stream = new MemoryStream(packet, false) { Position = 3 };
            using BinaryReader reader = new BinaryReader(stream);
            try
            {
                view.Read(packet, reader, now);
                views[(sender, kind)] = view;
            }
            catch (Exception exception) when (exception is IOException || exception is System.IO.InvalidDataException)
            {
                if (!known)
                    view.Remove();
            }
        }
    }

    /// <summary>Shows your TVs to friends in the room who ask for it, and theirs to you. Only looking, nobody can touch the TV of someone else.</summary>
    public static class TvNet
    {
        private const string Command = "tv", User = "Friend TVs";

        private static readonly TvLink link = new TvLink(Raise, Allowed, Friends.GetAllNetworkActorNumbers, () => Time.unscaledTime);
        private static readonly Dictionary<(int actor, TvKind kind), TvGhost> ghosts = new Dictionary<(int, TvKind), TvGhost>();
        private static readonly List<(int actor, TvKind kind)> old = new List<(int, TvKind)>();
        private static string room;
        private static int told;
        private static bool toldDesktop;
        private static float tellAt;

        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;
        private static bool Allowed(int actor) => InRoom && PhotonNetwork.CurrentRoom.GetPlayer(actor) is Player player && !player.IsLocal && Friends.IsPlayerFriend(player);

        /// <summary>True while a friend watches this TV of yours.</summary>
        public static bool Watched(TvKind kind) => link.Watching(kind) > 0;

        public static void Show(TvKind kind, Transform stand, float aspect, Texture picture) => link.Show(kind, stand, aspect, picture);
        public static void Hide(TvKind kind) => link.Hide(kind);

        public static void Share(bool on)
        {
            link.Share(on);
            told = 0;
        }

        public static void Watch(bool on)
        {
            link.Watch(on);
            Ghosts();
        }

        public static void Update()
        {
            if (!link.Active)
                return;
            string now = InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (now != room)
            {
                room = now;
                link.Reset();
            }
            if (InRoom)
                link.Update();
            Tell();
            Ghosts();
        }

        private static void Tell()
        {
            bool desktop = Watched(TvKind.Desktop);
            int count = Mathf.Max(link.Watching(TvKind.Desktop), link.Watching(TvKind.Emulator));
            if (count == told && desktop == toldDesktop || Time.unscaledTime < tellAt)
                return;
            (told, toldDesktop, tellAt) = (count, desktop, Time.unscaledTime + 3f);
            string who = count == 1 ? "1 friend" : $"{count} friends";
            if (count == 0)
                Notifications.SendFormat("green", "NETWORK TV", "Nobody is watching your TV anymore.");
            else if (desktop)
                Notifications.SendFormat("yellow", "NETWORK TV", $"{who} can see your PC screen now.");
            else
                Notifications.SendFormat("green", "NETWORK TV", $"{who} can see your Emulator TV now.");
        }

        private static void Ghosts()
        {
            foreach (KeyValuePair<(int actor, TvKind kind), TvGhost> ghost in ghosts)
                if (!link.Views.TryGetValue(ghost.Key, out TvView view) || ghost.Value.Outdated(view))
                    old.Add(ghost.Key);
            foreach ((int, TvKind) one in old)
            {
                ghosts[one].Remove();
                ghosts.Remove(one);
            }
            old.Clear();

            foreach (KeyValuePair<(int actor, TvKind kind), TvView> view in link.Views)
            {
                Player player = PhotonNetwork.CurrentRoom?.GetPlayer(view.Key.actor);
                if (player == null)
                    continue;
                if (!ghosts.TryGetValue(view.Key, out TvGhost ghost))
                {
                    ToyWorld.Use(User);
                    ghosts[view.Key] = ghost = new TvGhost(view.Key.kind, view.Value.aspect, Players.CleanPlayerName(player.NickName ?? "").Trim());
                }
                ghost.Update(view.Value, Players.GetVRRigFromPlayer(player));
            }
            if (ghosts.Count == 0 && ToyWorld.Uses(User))
                ToyWorld.Drop(User);
        }

        private static void Raise(int[] targets, byte[] packet, bool certain)
        {
            if (InRoom)
                PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, packet }, new RaiseEventOptions { TargetActors = targets }, certain ? SendOptions.SendReliable : SendOptions.SendUnreliable);
        }

        public static void Receive(EventData data)
        {
            if (link.Active && data.Code == Friends.FriendByte && InRoom && room == PhotonNetwork.CurrentRoom.Name && data.CustomData is object[] args && args.Length >= 2 && args[0] is string command && command == Command && args[1] is byte[] packet)
                link.Receive(data.Sender, packet);
        }
    }

    /// <summary>The TV of a friend in the world.</summary>
    internal sealed class TvGhost
    {
        private readonly float aspect, madeAt = Time.unscaledTime;
        private readonly GameObject stand;
        private readonly Material material;
        private bool placed;

        public TvGhost(TvKind kind, float aspect, string owner)
        {
            this.aspect = aspect;
            stand = new GameObject("iiMenu_TVOf");
            stand.transform.SetParent(ToyWorld.Root, false);
            material = new Material(ToyPlayer.UnlitShader);
            float bar;
            if (kind == TvKind.Desktop)
                ToyTV.Model(stand.transform, aspect, material, out bar);
            else
            {
                MeshRenderer screen = EmulatorTV.Model(stand.transform, material, out bar);
                EmulatorTV.Fit(screen.transform, aspect, 1f);
            }
            ToyPanel panel = new ToyPanel("Owner", stand.transform, new Vector2(1400f, 110f), 0.9f);
            panel.root.localPosition = new Vector3(0f, bar, -0.001f);
            TextMeshProUGUI label = panel.Text(panel.Page("Name"), new Rect(Vector2.zero, panel.size), "", 70f, color: Color.white);
            ToyPlayer.StyleText(label, $"{(owner.Length == 0 ? "Someone" : owner)}'s {(kind == TvKind.Desktop ? "Desktop" : "Emulator")} TV", false);
        }

        /// <summary>A new shape needs a new model, but never more than one a second.</summary>
        public bool Outdated(TvView view) => stand == null || Mathf.Abs(view.aspect - aspect) > 0.01f && Time.unscaledTime > madeAt + 1f;

        public void Update(TvView view, VRRig rig)
        {
            bool here = rig != null && (view.position - rig.headMesh.transform.position).sqrMagnitude < 10000f;
            if (stand.activeSelf != here)
                stand.SetActive(here);
            if (!here)
            {
                placed = false;
                return;
            }
            Transform tv = stand.transform;
            float blend = placed && (tv.position - view.position).sqrMagnitude < 9f ? 1f - Mathf.Exp(-16f * Time.deltaTime) : 1f;
            placed = true;
            tv.SetPositionAndRotation(Vector3.Lerp(tv.position, view.position, blend), Quaternion.Slerp(tv.rotation, view.rotation, blend));
            tv.localScale = Vector3.one * Mathf.Lerp(tv.localScale.x, view.scale, blend);
            bool on = view.lit && view.Picture != null;
            material.mainTexture = on ? view.Picture : null;
            material.color = on ? Color.white : new Color(0.05f, 0.05f, 0.06f);
        }

        public void Remove()
        {
            if (stand != null)
                Object.Destroy(stand);
            Object.Destroy(material);
        }
    }
}
