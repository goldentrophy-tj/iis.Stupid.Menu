/*
 * ii's Stupid Menu  Modules/Classes/Flags/FlagArt.cs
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
using System.IO.Compression;

namespace iiMenu.Modules.Classes.Flags
{
    /// <summary>A pixel drawing for a flag or a cape, and the short text it is saved and sent as.</summary>
    public sealed class FlagArt
    {
        public const int Colors = 15, Cells = 64 * 48, Longest = 1000;
        public const int AsFlag = 1, AsCape = 2;
        private const byte Version = 1, Raw = 0, Packed = 1, PackedRows = 2;
        private const string Letters = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz!#$%&()*+-./:;=?@^_`{|}";

        public bool tall;
        /// <summary>The color of cell 1 is at 0. Cell 0 is a hole.</summary>
        public readonly int[] palette = { 0x1C1C22, 0xF4F4EE, 0x8C8C96, 0xB4202C, 0xE8862A, 0xF5CE42, 0x4CA83C, 0x1E6440, 0x46BEDC, 0x2858BE, 0x5A34A0, 0xE678B4, 0x6E4628, 0xC8965A, 0xF0C8A0 };
        /// <summary>Row after row from the top left.</summary>
        public readonly byte[] cells = new byte[Cells];

        public int Wide => tall ? 48 : 64;
        public int High => tall ? 64 : 48;

        #region Text

        /// <summary>Never longer than Longest. What has too much detail for that loses the colors that are the most alike.</summary>
        public string Encode(int mode, out int lost)
        {
            lost = 0;
            byte[] now = (byte[])cells.Clone();
            int[] count = new int[Colors + 1];
            foreach (byte cell in now)
                count[cell]++;
            while (true)
            {
                string text = Write(mode, now, count);
                if (text.Length <= Longest)
                    return text;

                long best = long.MaxValue;
                int from = 0, into = 0;
                for (int i = 1; i <= Colors; i++)
                    for (int j = 1; j <= Colors; j++)
                    {
                        if (i == j || count[i] == 0 || count[j] < count[i])
                            continue;
                        long cost = (long)count[i] * Apart(palette[i - 1], palette[j - 1]);
                        if (cost < best)
                            (best, from, into) = (cost, i, j);
                    }
                for (int i = 0; i < now.Length; i++)
                    if (now[i] == from)
                        now[i] = (byte)into;
                count[into] += count[from];
                count[from] = 0;
                lost++;
            }
        }

        private string Write(int mode, byte[] now, int[] count)
        {
            bool holes = count[0] > 0;
            byte[] place = new byte[Colors + 1];
            List<byte> bytes = new List<byte> { Version, 0, 0 };
            int values = holes ? 1 : 0;
            for (int i = 1; i <= Colors; i++)
                if (count[i] > 0)
                {
                    place[i] = (byte)values++;
                    int color = palette[i - 1];
                    bytes.AddRange(new[] { (byte)(color >> 16), (byte)(color >> 8), (byte)color });
                }
            bytes[2] = (byte)values;

            byte[] plain = new byte[Cells], rows = new byte[Cells];
            for (int i = 0; i < Cells; i++)
            {
                plain[i] = place[now[i]];
                rows[i] = (byte)(i < Wide ? plain[i] : plain[i] ^ plain[i - Wide]);
            }
            byte[] best = Bits(plain, values);
            byte method = Raw;
            foreach ((byte kind, byte[] from) in new[] { (Packed, plain), (PackedRows, rows) })
            {
                byte[] small = Squeeze(from);
                if (small.Length < best.Length)
                    (best, method) = (small, kind);
            }
            bytes[1] = (byte)(mode & 3 | (tall ? 4 : 0) | (holes ? 8 : 0) | method << 4);
            bytes.AddRange(best);
            return ToText(bytes.ToArray());
        }

        /// <summary>False for anything that is not a drawing. Works on text from strangers, and never makes more than one drawing worth of data.</summary>
        public static bool Decode(string text, out FlagArt art, out int mode)
        {
            art = null;
            mode = 0;
            if (text == null || text.Length == 0 || text.Length > Longest || !ToBytes(text, out byte[] bytes) || bytes.Length < 3 || bytes[0] != Version || bytes[1] >> 4 > PackedRows)
                return false;
            bool holes = (bytes[1] & 8) != 0;
            int values = bytes[2], colors = values - (holes ? 1 : 0), start = 3 + colors * 3;
            if (values == 0 || colors > Colors || bytes.Length < start)
                return false;

            FlagArt read = new FlagArt { tall = (bytes[1] & 4) != 0 };
            for (int i = 0; i < colors; i++)
                read.palette[i] = bytes[3 + i * 3] << 16 | bytes[4 + i * 3] << 8 | bytes[5 + i * 3];
            int method = bytes[1] >> 4;
            if (method == Raw ? !Unbits(bytes, start, values, read.cells) : !Unsqueeze(bytes, start, read.cells))
                return false;
            for (int i = 0; i < Cells; i++)
            {
                if (method == PackedRows && i >= read.Wide)
                    read.cells[i] ^= read.cells[i - read.Wide];
                if (read.cells[i] >= values)
                    return false;
            }
            if (!holes)
                for (int i = 0; i < Cells; i++)
                    read.cells[i]++;
            art = read;
            mode = bytes[1] & 3;
            return true;
        }

        private static int BitsFor(int values)
        {
            int bits = 0;
            while (1 << bits < values)
                bits++;
            return bits;
        }

        private static byte[] Bits(byte[] from, int values)
        {
            int bits = BitsFor(values);
            byte[] packed = new byte[Cells * bits / 8];
            for (int i = 0; i < Cells * bits; i++)
                packed[i >> 3] |= (byte)((from[i / bits] >> i % bits & 1) << (i & 7));
            return packed;
        }

        private static bool Unbits(byte[] from, int start, int values, byte[] into)
        {
            int bits = BitsFor(values);
            if (from.Length - start != Cells * bits / 8)
                return false;
            for (int i = 0; i < Cells * bits; i++)
                into[i / bits] |= (byte)((from[start + (i >> 3)] >> (i & 7) & 1) << i % bits);
            return true;
        }

        private static byte[] Squeeze(byte[] from)
        {
            using (MemoryStream stream = new MemoryStream())
            {
                using (DeflateStream deflate = new DeflateStream(stream, CompressionLevel.Optimal))
                    deflate.Write(from, 0, from.Length);
                return stream.ToArray();
            }
        }

        private static bool Unsqueeze(byte[] from, int start, byte[] into)
        {
            try
            {
                using (MemoryStream stream = new MemoryStream(from, start, from.Length - start, false))
                using (DeflateStream deflate = new DeflateStream(stream, CompressionMode.Decompress))
                {
                    int done = 0;
                    while (done < into.Length)
                    {
                        int got = deflate.Read(into, done, into.Length - done);
                        if (got <= 0)
                            return false;
                        done += got;
                    }
                    return true;
                }
            }
            catch (Exception exception) when (exception is IOException || exception is InvalidDataException || exception is NotSupportedException)
            {
                return false;
            }
        }

        // Five letters for every four bytes, and one more letter than bytes for the rest
        private static string ToText(byte[] bytes)
        {
            char[] text = new char[bytes.Length / 4 * 5 + (bytes.Length % 4 > 0 ? bytes.Length % 4 + 1 : 0)];
            for (int i = 0, at = 0; i < bytes.Length; i += 4)
            {
                int count = Math.Min(4, bytes.Length - i);
                uint value = 0;
                for (int j = 0; j < count; j++)
                    value = value << 8 | bytes[i + j];
                for (int j = count; j >= 0; j--, value /= 85)
                    text[at + j] = Letters[(int)(value % 85)];
                at += count + 1;
            }
            return new string(text);
        }

        private static bool ToBytes(string text, out byte[] bytes)
        {
            bytes = null;
            if (text.Length % 5 == 1)
                return false;
            byte[] read = new byte[text.Length / 5 * 4 + Math.Max(0, text.Length % 5 - 1)];
            for (int i = 0, at = 0; i < text.Length; i += 5)
            {
                int count = Math.Min(5, text.Length - i) - 1;
                ulong value = 0;
                for (int j = 0; j <= count; j++)
                {
                    int letter = Letters.IndexOf(text[i + j]);
                    if (letter < 0)
                        return false;
                    value = value * 85 + (ulong)letter;
                }
                if (value >> count * 8 != 0)
                    return false;
                for (int j = count - 1; j >= 0; j--, value >>= 8)
                    read[at + j] = (byte)value;
                at += count;
            }
            bytes = read;
            return true;
        }

        #endregion

        private static int Apart(int one, int two)
        {
            int red = (one >> 16) - (two >> 16), green = (one >> 8 & 255) - (two >> 8 & 255), blue = (one & 255) - (two & 255);
            return red * red * 3 + green * green * 4 + blue * blue * 2;
        }

        /// <summary>Finds the best colors for a picture that already has the right size. Below zero is a hole.</summary>
        public static FlagArt From(int[] colors, bool tall)
        {
            FlagArt art = new FlagArt { tall = tall };
            int[] away = new int[Cells];
            int used = 0, next = Array.FindIndex(colors, color => color >= 0);
            for (int i = 0; i < Cells; i++)
                away[i] = int.MaxValue;
            // Starts with the colors that are the furthest apart, so a picture with few colors keeps them exactly
            while (next >= 0 && used < Colors)
            {
                art.palette[used++] = colors[next];
                int most = 0, last = next;
                next = -1;
                for (int i = 0; i < Cells; i++)
                {
                    if (colors[i] < 0)
                        continue;
                    away[i] = Math.Min(away[i], Apart(colors[i], colors[last]));
                    if (away[i] > most)
                        (most, next) = (away[i], i);
                }
            }
            for (int round = 0; round < 12; round++)
            {
                long[] sum = new long[Colors * 4];
                for (int i = 0; i < Cells; i++)
                {
                    if (colors[i] < 0)
                        continue;
                    int best = 0;
                    for (int j = 1; j < used; j++)
                        if (Apart(colors[i], art.palette[j]) < Apart(colors[i], art.palette[best]))
                            best = j;
                    art.cells[i] = (byte)(best + 1);
                    sum[best * 4] += colors[i] >> 16;
                    sum[best * 4 + 1] += colors[i] >> 8 & 255;
                    sum[best * 4 + 2] += colors[i] & 255;
                    sum[best * 4 + 3]++;
                }
                for (int j = 0; j < used; j++)
                    if (sum[j * 4 + 3] > 0)
                        art.palette[j] = (int)(sum[j * 4] / sum[j * 4 + 3]) << 16 | (int)(sum[j * 4 + 1] / sum[j * 4 + 3]) << 8 | (int)(sum[j * 4 + 2] / sum[j * 4 + 3]);
            }
            return art;
        }

        /// <summary>What you have before you draw: a red cape with a golden edge and a banana.</summary>
        public static FlagArt Fresh()
        {
            FlagArt art = new FlagArt { tall = true };
            for (int i = 0; i < Cells; i++)
            {
                int x = i % 48, y = i / 48, at = x - 4, edge = Math.Min(Math.Min(x, 47 - x), Math.Min(y, 63 - y));
                double outer = (at - 20) * (at - 20) + (y - 28) * (y - 28), inner = (at - 16) * (at - 16) + (y - 21) * (y - 21);
                bool banana = outer < 256 && inner > 210, line = outer < 324 && inner > 160;
                art.cells[i] = (byte)(edge < 2 || edge == 3 ? 6 : banana ? y < 21 || at < 9 ? 13 : 6 : line ? 1 : 4);
            }
            return art;
        }
    }
}
