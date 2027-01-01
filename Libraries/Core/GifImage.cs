/*
 * ii's Stupid Menu  Libraries/Core/GifImage.cs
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

using iiMenu.Core;
using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace iiMenu.Libraries.Core
{
    /// <summary>Plays a GIF on one texture. Only the current and the next frame are kept in memory.</summary>
    public sealed class GifImage
    {
        public readonly Texture2D Texture;

        private readonly GifDecoder decoder;
        private Task<bool> next;
        private float showNextAt;

        public static bool IsGif(string path)
        {
            using (FileStream file = File.OpenRead(path))
                return file.ReadByte() == 'G' && file.ReadByte() == 'I' && file.ReadByte() == 'F';
        }

        public GifImage(string path)
        {
            decoder = new GifDecoder(File.ReadAllBytes(path));
            decoder.Next();
            Texture = new Texture2D(decoder.Width, decoder.Height, TextureFormat.RGBA32, true);
            Show();
        }

        private void Show()
        {
            Texture.SetPixelData(decoder.Pixels, 0);
            Texture.Apply(true);
            showNextAt = Time.unscaledTime + decoder.Delay;
            next = Task.Run(decoder.Next);
        }

        public void Update()
        {
            if (next == null || !next.IsCompleted || Time.unscaledTime < showNextAt) return;

            if (next.IsFaulted)
                Logs.LogError($"GIF stopped playing: {next.Exception?.InnerException?.Message}");

            if (next.IsFaulted || !next.Result)
                next = null;
            else
                Show();
        }
    }

    public sealed class GifDecoder
    {
        private const int MaxSize = 2048;

        public readonly int Width, Height;
        public float Delay { get; private set; }

        /// <summary>RGBA, bottom row first, like a Unity texture.</summary>
        public readonly byte[] Pixels;

        private readonly byte[] data;
        private readonly byte[] canvas;
        private readonly int globalColors = -1, globalCount, start;
        private readonly short[] prefix = new short[4096];
        private readonly byte[] suffix = new byte[4096], stack = new byte[4097];

        private int position, frames, disposal, disposeX, disposeY, disposeWidth, disposeHeight;
        private byte[] restore;

        public GifDecoder(byte[] file)
        {
            data = file;
            if (data.Length < 13 || data[0] != 'G' || data[1] != 'I' || data[2] != 'F')
                throw new InvalidDataException("not a GIF");

            Width = Short(6);
            Height = Short(8);
            if (Width == 0 || Height == 0 || Width > MaxSize || Height > MaxSize)
                throw new InvalidDataException($"{Width}x{Height} is not supported, the most is {MaxSize}x{MaxSize}");

            start = 13;
            if ((data[10] & 0x80) != 0)
            {
                globalColors = start;
                globalCount = 2 << (data[10] & 7);
                start += globalCount * 3;
            }

            position = start;
            canvas = new byte[Width * Height * 4];
            Pixels = new byte[canvas.Length];
        }

        private int Short(int at) => data[at] | data[at + 1] << 8;

        /// <summary>Draws the next frame and starts over after the last one. False when there is only one.</summary>
        public bool Next()
        {
            int delay = 0, transparent = -1, nextDisposal = 0;

            while (true)
            {
                if (position + 10 > data.Length || (data[position] != 0x21 && data[position] != 0x2C))
                {
                    if (frames == 0) throw new InvalidDataException("the GIF has no images");
                    if (frames == 1) return false;
                    position = start;
                    frames = disposal = 0;
                    Array.Clear(canvas, 0, canvas.Length);
                    continue;
                }

                if (data[position] == 0x2C) break;

                if (data[position + 1] == 0xF9)
                {
                    int flags = data[position + 3];
                    nextDisposal = flags >> 2 & 7;
                    delay = Short(position + 4);
                    transparent = (flags & 1) != 0 ? data[position + 6] : -1;
                }
                position += 2;
                SkipBlocks();
            }

            Dispose();
            int x = Short(position + 1), y = Short(position + 3), width = Short(position + 5), height = Short(position + 7);
            byte packed = data[position + 9];
            position += 10;

            int colors = globalColors, count = globalCount;
            if ((packed & 0x80) != 0)
            {
                colors = position;
                count = 2 << (packed & 7);
                position += count * 3;
            }

            disposal = nextDisposal;
            disposeX = x;
            disposeY = y;
            disposeWidth = width;
            disposeHeight = height;
            if (disposal == 3)
                restore = (byte[])canvas.Clone();

            Draw(x, y, width, height, (packed & 0x40) != 0, colors, count, transparent);
            frames++;

            // Browsers also slow down GIFs that ask for no delay
            Delay = delay <= 1 ? 0.1f : delay / 100f;

            for (int row = 0; row < Height; row++)
                Buffer.BlockCopy(canvas, row * Width * 4, Pixels, (Height - 1 - row) * Width * 4, Width * 4);
            return true;
        }

        private void SkipBlocks()
        {
            while (position < data.Length && data[position] != 0)
                position += data[position] + 1;
            position++;
        }

        private void Dispose()
        {
            if (disposal == 3)
                Buffer.BlockCopy(restore, 0, canvas, 0, canvas.Length);
            else if (disposal == 2)
            {
                int width = Math.Min(disposeWidth, Width - disposeX);
                for (int row = disposeY; width > 0 && row < Math.Min(disposeY + disposeHeight, Height); row++)
                    Array.Clear(canvas, (row * Width + disposeX) * 4, width * 4);
            }
        }

        private void Draw(int x, int y, int width, int height, bool interlaced, int colors, int count, int transparent)
        {
            if (position >= data.Length) return;
            int minimum = data[position++];
            if (minimum < 1 || minimum > 11 || colors < 0 || colors + count * 3 > data.Length)
                throw new InvalidDataException("the GIF is damaged");

            int clear = 1 << minimum, end = clear + 1, size = minimum + 1, free = clear + 2, previous = -1;
            int bits = 0, bitCount = 0, block = 0, column = 0, row = 0, pass = 0, step = interlaced ? 8 : 1;
            byte first = 0;
            for (int i = 0; i < clear; i++)
                suffix[i] = (byte)i;

            while (row < height)
            {
                while (bitCount < size)
                {
                    if (block == 0)
                    {
                        if (position >= data.Length || data[position] == 0)
                        {
                            position++;
                            return;
                        }
                        block = data[position++];
                    }
                    if (position >= data.Length) return;
                    bits |= data[position++] << bitCount;
                    bitCount += 8;
                    block--;
                }

                int code = bits & (1 << size) - 1;
                bits >>= size;
                bitCount -= size;

                if (code == end) break;
                if (code == clear)
                {
                    size = minimum + 1;
                    free = clear + 2;
                    previous = -1;
                    continue;
                }
                if (code > free || (code == free && previous < 0))
                    throw new InvalidDataException("the GIF is damaged");

                int top = 0, walk = code;
                if (code == free)
                {
                    stack[top++] = first;
                    walk = previous;
                }
                while (walk > end)
                {
                    stack[top++] = suffix[walk];
                    walk = prefix[walk];
                }
                first = suffix[walk];
                stack[top++] = first;

                if (previous >= 0 && free < 4096)
                {
                    prefix[free] = (short)previous;
                    suffix[free++] = first;
                    if (free == 1 << size && size < 12) size++;
                }
                previous = code;

                while (top > 0 && row < height)
                {
                    int index = stack[--top];
                    int atX = x + column, atY = y + row;
                    if (index != transparent && index < count && atX < Width && atY < Height)
                    {
                        int from = colors + index * 3, to = (atY * Width + atX) * 4;
                        canvas[to] = data[from];
                        canvas[to + 1] = data[from + 1];
                        canvas[to + 2] = data[from + 2];
                        canvas[to + 3] = 255;
                    }

                    if (++column < width) continue;
                    column = 0;
                    row += step;
                    while (interlaced && row >= height && pass < 3)
                    {
                        pass++;
                        row = 8 >> pass;
                        step = pass == 1 ? 8 : 16 >> pass;
                    }
                }
            }

            position += block;
            SkipBlocks();
        }
    }
}
