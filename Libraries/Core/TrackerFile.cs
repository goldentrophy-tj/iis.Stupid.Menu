/*
 * ii's Stupid Menu  Libraries/Core/TrackerFile.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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

namespace iiMenu.Libraries.Core
{
    /// <summary>
    /// Extracts note onsets (time in seconds, MIDI-like note number) from tracker
    /// modules so they can be played by the same engine as Standard MIDI Files.
    /// Supports FastTracker II .xm, ProTracker-family .mod, Impulse Tracker .it
    /// (and OpenMPT .mptm, which shares the IT layout), Scream Tracker 3 .s3m and
    /// OctaMED MMD0/1 .med. Samples are ignored; only the pattern note data is used.
    /// </summary>
    public static class TrackerFile
    {
        // ProTracker periods for octave 0..2 (C-0..B-2), used to recover a note
        // number from the MOD effect cell.
        private static readonly int[] ModPeriods =
        {
            1712,1616,1524,1440,1356,1280,1208,1140,1076,1016,960,907,
            856,808,762,720,678,640,604,570,538,508,480,453,
            428,404,381,360,339,320,302,285,269,254,240,226
        };

        public static List<MidiNote> Parse(byte[] data)
        {
            var notes = new List<MidiNote>();
            if (data == null)
                return notes;

            try
            {
                // Standard MIDI Files are handled by MidiFile; skip them here.
                if (data.Length >= 4 && data[0] == 'M' && data[1] == 'T' && data[2] == 'h' && data[3] == 'd')
                    return notes;

                if (StartsWith(data, "Extended Module"))
                    return ParseXM(data);

                // Impulse Tracker / OpenMPT .it and .mptm
                if (StartsWith(data, "IMPM"))
                    return ParseIT(data);

                // Scream Tracker 3
                if (data.Length >= 48 && StartsWith(data, "SCRM", 44) && data[29] == 0x10)
                    return ParseS3M(data);

                // OctaMED MMD0/MMD1
                if (StartsWith(data, "MMD0") || StartsWith(data, "MMD1"))
                    return ParseMED(data);

                // ProTracker family (.mod)
                if (data.Length >= 1084)
                {
                    string sig = Ascii(data, 1080, 4);
                    if (IsTrackerSignature(sig))
                        return ParseMOD(data, ChannelsFromSignature(sig));
                }

                return notes;
            }
            catch (Exception)
            {
                return notes;
            }
        }

        #region IT / MPTM

        private static List<MidiNote> ParseIT(byte[] d)
        {
            var notes = new List<MidiNote>();

            int ordnum = ReadU16LE(d, 32);
            int insnum = ReadU16LE(d, 34);
            int smpnum = ReadU16LE(d, 36);
            int patnum = ReadU16LE(d, 38);
            int speed = d[50];
            int bpm = d[51];
            if (speed <= 0) speed = 6;
            if (bpm < 32) bpm = 125;

            const int orderBase = 192;
            int insPtrBase = orderBase + ordnum;
            int smpPtrBase = insPtrBase + insnum * 4;
            int patPtrBase = smpPtrBase + smpnum * 4;

            double time = 0.0;
            var mask = new byte[64];

            for (int order = 0; order < ordnum && order < 256; order++)
            {
                int pattern = d[orderBase + order];
                if (pattern >= patnum || pattern == 254 || pattern == 255)
                    continue;

                int po = ReadU32LE(d, patPtrBase + pattern * 4);
                if (po <= 0 || po + 8 > d.Length)
                {
                    time += RowSeconds(speed, bpm) * 64.0;
                    continue;
                }

                int len = ReadU16LE(d, po);
                int rows = ReadU16LE(d, po + 2);

                int p = po + 8;
                int end = po + 8 + len;
                if (end > d.Length) end = d.Length;
                Array.Clear(mask, 0, mask.Length);

                int row = 0;
                while (row < rows && p < end)
                {
                    int b = d[p++];
                    if (b == 0)
                    {
                        time += RowSeconds(speed, bpm);
                        row++;
                        continue;
                    }

                    int c = (b - 1) & 63;
                    if ((b & 0x80) != 0 && p < end)
                        mask[c] = (byte)(d[p++] & 0x0F);

                    int note = -1;
                    if ((mask[c] & 0x01) != 0 && p < end)
                    {
                        int nb = d[p++];
                        if (nb <= 119) // 254 cut, 255 off, >119 fade
                            note = nb;
                    }
                    if ((mask[c] & 0x02) != 0) p++; // instrument
                    if ((mask[c] & 0x04) != 0) p++; // volume
                    if ((mask[c] & 0x08) != 0 && p + 1 < end)
                    {
                        int fx = d[p++];
                        int fxp = d[p++];
                        if (fx == 1 && fxp > 0) speed = fxp;      // A: set speed
                        else if (fx == 20 && fxp >= 32) bpm = fxp; // T: set tempo
                    }

                    if (note >= 0)
                        notes.Add(new MidiNote(time, 12 + note, false));
                }
            }

            notes.Sort((a, b) => a.time.CompareTo(b.time));
            return notes;
        }

        #endregion

        #region S3M

        private static List<MidiNote> ParseS3M(byte[] d)
        {
            var notes = new List<MidiNote>();

            int ordnum = ReadU16LE(d, 32);
            int insnum = ReadU16LE(d, 34);
            int patnum = ReadU16LE(d, 36);
            int speed = d[49];
            int bpm = d[50];
            if (speed <= 0) speed = 6;
            if (bpm < 32) bpm = 125;

            const int orderBase = 96;
            int insParapBase = orderBase + ordnum;
            int patParapBase = insParapBase + insnum * 2;

            double time = 0.0;

            for (int order = 0; order < ordnum && order < 256; order++)
            {
                int pattern = d[orderBase + order];
                if (pattern >= 0xFE || pattern >= patnum)
                    continue;

                int po = ReadU16LE(d, patParapBase + pattern * 2) * 16;
                if (po <= 0 || po + 2 > d.Length)
                {
                    time += RowSeconds(speed, bpm) * 64.0;
                    continue;
                }

                int len = ReadU16LE(d, po) - 2;
                int p = po + 2;
                int end = po + 2 + len;
                if (end > d.Length) end = d.Length;

                int row = 0;
                while (row < 64 && p < end)
                {
                    int b = d[p++];
                    if (b == 0) // end of row
                    {
                        time += RowSeconds(speed, bpm);
                        row++;
                        continue;
                    }

                    int note = -1;
                    if ((b & 0x20) != 0 && p + 1 < end)
                    {
                        int n = d[p++];
                        p++; // instrument
                        if (n != 255 && n != 254)
                        {
                            int octave = (n >> 4) & 0x0F;
                            int low = n & 0x0F;
                            if (low >= 1 && low <= 12)
                                note = octave * 12 + (low - 1) + 12;
                        }
                    }
                    if ((b & 0x40) != 0 && p < end) p++; // volume
                    if ((b & 0x80) != 0 && p + 1 < end)
                    {
                        int fx = d[p++];
                        int fxp = d[p++];
                        if (fx == 1) speed = fxp;                    // A: set speed
                        else if (fx == 20 && fxp >= 0x20) bpm = fxp; // T: set tempo
                    }

                    if (note >= 0)
                        notes.Add(new MidiNote(time, note, false));
                }
            }

            notes.Sort((a, b) => a.time.CompareTo(b.time));
            return notes;
        }

        #endregion

        #region MED

        private static readonly int[] MedTemposCompat = { 195, 97, 65, 49, 39, 32, 28, 24, 22, 20 };
        private static readonly int[] MedTempos8Ch = { 179, 164, 152, 141, 131, 123, 116, 110, 104, 99 };

        private static int ConvertMedTempo(int tempo, bool bpmOn, bool med8)
        {
            if (tempo > 0)
            {
                if (med8)
                {
                    int t = tempo > 10 ? 10 : tempo;
                    return MedTempos8Ch[t - 1];
                }
                if (tempo <= 10 && !bpmOn)
                    return MedTemposCompat[tempo - 1];
            }
            return tempo;
        }

        // OctaMED MMD0/MMD1. Big-endian pointers. Time is scaled by the MED
        // time factor exactly the way libxmp does (4/bpmlen when not in BPM mode).
        private static List<MidiNote> ParseMED(byte[] d)
        {
            var notes = new List<MidiNote>();

            int song = ReadBE32(d, 8);
            int blockarr = ReadBE32(d, 16);
            if (song <= 0 || song + 788 > d.Length)
                return notes;

            int numblocks = ReadBE16(d, song + 504);
            int songlen = ReadBE16(d, song + 506);
            if (songlen <= 0 || songlen > 256)
                songlen = Math.Min(256, Math.Max(0, songlen));

            int deftempo = ReadBE16(d, song + 764);
            int playtransp = (sbyte)d[song + 766];
            int flags = d[song + 767];
            int flags2 = d[song + 768];
            int tempo2 = d[song + 769];

            bool med8 = (flags & 0x40) != 0;
            bool bpmOn = (flags2 & 0x20) != 0;
            int bpmlen = 1 + (flags2 & 0x1F);

            int bpm = ConvertMedTempo(deftempo, bpmOn, med8);
            int speed = tempo2 <= 0 ? 6 : tempo2;
            double timeFactor = bpmOn ? 1.0 : 4.0 / bpmlen;

            double time = 0.0;

            for (int order = 0; order < songlen; order++)
            {
                int block = d[song + 508 + order];
                if (block >= numblocks)
                    continue;

                int blockOffset = ReadBE32(d, blockarr + block * 4);
                if (blockOffset == 0 || blockOffset + 8 > d.Length)
                {
                    time += MedRowSeconds(speed, bpm, timeFactor) * 64.0;
                    continue;
                }

                int numtracks = ReadBE16(d, blockOffset);
                int lines = ReadBE16(d, blockOffset + 2);
                int rows = lines + 1;
                if (rows < 1) rows = 1;
                if (numtracks < 1) numtracks = 1;

                int data = blockOffset + 8;
                if (data + rows * numtracks * 4 > d.Length)
                    break;

                for (int r = 0; r < rows; r++)
                {
                    for (int k = 0; k < numtracks; k++)
                    {
                        int off = data + (r * numtracks + k) * 4;
                        int nb = d[off] & 0x7F;
                        int fxt = d[off + 2];
                        int fxp = d[off + 3];

                        if (nb != 0)
                        {
                            int midi = nb + 12 + playtransp;
                            if (midi >= 0 && midi <= 127)
                                notes.Add(new MidiNote(time, midi, false));
                        }

                        if (fxt == 0x0F && fxp >= 0x20 && fxp <= 0xE0) // F: set tempo (BPM); ignore sentinels like 0x00/0xF8/0xFF
                            bpm = fxp;
                    }

                    time += MedRowSeconds(speed, bpm, timeFactor);
                }
            }

            notes.Sort((a, b) => a.time.CompareTo(b.time));
            return notes;
        }

        private static double MedRowSeconds(int speed, int bpm, double timeFactor) =>
            bpm <= 0 ? 0.0 : speed * (2.5 / bpm) * timeFactor;

        #endregion

        #region MOD

        private static List<MidiNote> ParseMOD(byte[] d, int channels)
        {
            var notes = new List<MidiNote>();
            int songLength = d[950];
            if (songLength <= 0 || songLength > 128)
                songLength = songLength <= 0 ? 1 : 128;

            int patternSize = 64 * channels * 4;
            const int patternBase = 1084;

            int speed = 6;
            int bpm = 125;
            double time = 0.0;

            for (int order = 0; order < songLength; order++)
            {
                int pattern = d[952 + order];
                int patternStart = patternBase + pattern * patternSize;
                if (patternStart < 0 || patternStart + patternSize > d.Length)
                    continue;

                for (int row = 0; row < 64; row++)
                {
                    int newSpeed = speed, newBpm = bpm;
                    bool changed = false;

                    for (int ch = 0; ch < channels; ch++)
                    {
                        int cell = patternStart + (row * channels + ch) * 4;
                        int b0 = d[cell], b1 = d[cell + 1], b2 = d[cell + 2], b3 = d[cell + 3];

                        int period = ((b0 & 0x0F) << 8) | b1;
                        int effect = b2 & 0x0F;
                        int param = b3;

                        if (period > 0)
                        {
                            int index = PeriodToIndex(period);
                            if (index >= 0)
                                notes.Add(new MidiNote(time, 48 + index, false));
                        }

                        if (effect == 0x0F && param > 0)
                        {
                            if (param < 0x20) { newSpeed = param; changed = true; }
                            else { newBpm = param; changed = true; }
                        }
                    }

                    if (changed) { speed = newSpeed; bpm = newBpm; }
                    time += RowSeconds(speed, bpm);
                }
            }

            notes.Sort((a, b) => a.time.CompareTo(b.time));
            return notes;
        }

        private static int PeriodToIndex(int period)
        {
            int best = -1, bestDist = int.MaxValue;
            for (int i = 0; i < ModPeriods.Length; i++)
            {
                int dist = Math.Abs(ModPeriods[i] - period);
                if (dist < bestDist) { bestDist = dist; best = i; }
            }
            return best;
        }

        private static bool IsTrackerSignature(string sig)
        {
            if (string.IsNullOrEmpty(sig) || sig.Length < 4)
                return false;

            switch (sig)
            {
                case "M.K.": case "M!K!": case "M&K!": case "N.T.":
                case "FLT4": case "FLT8": case "EXO4": case "EXO8":
                case "OCTA": case "OKTA": case "CD81": case "CD61":
                case "4CHN": case "6CHN": case "8CHN":
                case "4CH ": case "6CH ": case "8CH ":
                    return true;
            }

            if ((sig[0] >= '0' && sig[0] <= '9') && (sig[1] >= '0' && sig[1] <= '9') &&
                (sig[2] == 'C') && (sig[3] == 'H' || sig[3] == 'N'))
                return true;

            return false;
        }

        private static int ChannelsFromSignature(string sig)
        {
            if (sig == null || sig.Length < 4)
                return 4;

            switch (sig)
            {
                case "FLT8": case "OCTA": case "OKTA": case "EXO8":
                case "CD81": case "8CHN": case "8CH ":
                    return 8;
                case "6CHN": case "6CH ": case "CD61":
                    return 6;
            }

            if (sig[2] == 'C' && (sig[3] == 'H' || sig[3] == 'N') &&
                sig[0] >= '0' && sig[0] <= '9' && sig[1] >= '0' && sig[1] <= '9')
            {
                int count = (sig[0] - '0') * 10 + (sig[1] - '0');
                if (count > 0 && count <= 64)
                    return count;
            }

            return 4;
        }

        #endregion

        #region XM

        private struct XmPattern
        {
            public int rows;
            public List<KeyValuePair<int, int>> notes; // (row, midi note)
            public Dictionary<int, KeyValuePair<int, int>> tempo; // row -> (speed, bpm)
        }

        private static List<MidiNote> ParseXM(byte[] d)
        {
            var notes = new List<MidiNote>();

            int headerSize = ReadU32LE(d, 60);
            int songLength = ReadU16LE(d, 64);
            int channels = ReadU16LE(d, 68);
            int patternCount = ReadU16LE(d, 70);
            int speed = ReadU16LE(d, 76);
            int bpm = ReadU16LE(d, 78);

            if (songLength <= 0 || songLength > 256) songLength = 256;
            if (channels <= 0 || channels > 64) channels = Math.Max(1, Math.Min(64, channels));
            if (speed <= 0) speed = 6;
            if (bpm <= 0) bpm = 125;
            if (headerSize < 4) headerSize = 4;

            var patterns = new List<XmPattern>();
            int cursor = 60 + headerSize;

            for (int p = 0; p < patternCount; p++)
            {
                if (cursor + 9 > d.Length)
                    break;

                int patternHeaderLength = ReadU32LE(d, cursor);
                int rows = ReadU16LE(d, cursor + 5);
                int dataSize = ReadU16LE(d, cursor + 7);
                if (patternHeaderLength < 9) patternHeaderLength = 9;

                int dataStart = cursor + patternHeaderLength;
                int dataEnd = dataStart + dataSize;
                if (dataStart < 0 || dataEnd > d.Length) dataEnd = d.Length;

                var pattern = new XmPattern
                {
                    rows = rows,
                    notes = new List<KeyValuePair<int, int>>(),
                    tempo = new Dictionary<int, KeyValuePair<int, int>>()
                };

                int dp = dataStart;
                for (int row = 0; row < rows && dp < dataEnd; row++)
                {
                    for (int ch = 0; ch < channels && dp < dataEnd; ch++)
                    {
                        int note = 0;
                        int effect = 0;
                        int param = 0;

                        int b0 = d[dp];
                        if ((b0 & 0x80) != 0)
                        {
                            int mask = b0;
                            dp++;
                            if ((mask & 0x01) != 0 && dp < dataEnd) note = d[dp++];
                            if ((mask & 0x02) != 0) dp++;
                            if ((mask & 0x04) != 0) dp++;
                            if ((mask & 0x08) != 0 && dp < dataEnd) effect = d[dp++];
                            if ((mask & 0x10) != 0 && dp < dataEnd) param = d[dp++];
                        }
                        else
                        {
                            note = b0;
                            dp++; // instrument
                            dp++; // volume
                            if (dp < dataEnd) effect = d[dp];
                            dp++;
                            if (dp < dataEnd) param = d[dp];
                            dp++;
                        }

                        if (note >= 1 && note <= 96)
                            pattern.notes.Add(new KeyValuePair<int, int>(row, 12 + (note - 1)));

                        if (effect == 0x0F && param > 0)
                        {
                            if (param < 0x20)
                                pattern.tempo[row] = new KeyValuePair<int, int>(param, bpm);
                            else
                                pattern.tempo[row] = new KeyValuePair<int, int>(speed, param);
                        }
                    }
                }

                patterns.Add(pattern);
                cursor += patternHeaderLength + dataSize;
            }

            double time = 0.0;
            const int orderTableOffset = 80;
            for (int order = 0; order < songLength; order++)
            {
                int patternIndex = d[orderTableOffset + order];
                if (patternIndex >= patterns.Count)
                    continue;

                XmPattern pattern = patterns[patternIndex];
                var byRow = new Dictionary<int, List<int>>();
                foreach (var kv in pattern.notes)
                {
                    if (!byRow.TryGetValue(kv.Key, out var list))
                        byRow[kv.Key] = list = new List<int>();
                    list.Add(kv.Value);
                }

                for (int row = 0; row < pattern.rows; row++)
                {
                    if (byRow.TryGetValue(row, out var rowNotes))
                        foreach (int midi in rowNotes)
                            notes.Add(new MidiNote(time, midi, false));

                    if (pattern.tempo.TryGetValue(row, out var tempo))
                    {
                        speed = tempo.Key;
                        bpm = tempo.Value;
                    }

                    time += RowSeconds(speed, bpm);
                }
            }

            notes.Sort((a, b) => a.time.CompareTo(b.time));
            return notes;
        }

        #endregion

        #region Helpers

        private static double RowSeconds(int speed, int bpm) =>
            bpm <= 0 ? 0.0 : speed * 2.5 / bpm;

        private static bool StartsWith(byte[] d, string text) => StartsWith(d, text, 0);

        private static bool StartsWith(byte[] d, string text, int offset)
        {
            if (d.Length < offset + text.Length) return false;
            for (int i = 0; i < text.Length; i++)
                if (d[offset + i] != (byte)text[i])
                    return false;
            return true;
        }

        private static string Ascii(byte[] d, int offset, int length)
        {
            if (offset < 0 || offset + length > d.Length) return "";
            char[] chars = new char[length];
            for (int i = 0; i < length; i++)
                chars[i] = (char)d[offset + i];
            return new string(chars);
        }

        private static int ReadU16LE(byte[] d, int p) =>
            (p + 1 < d.Length) ? (d[p] | (d[p + 1] << 8)) : 0;

        private static int ReadU32LE(byte[] d, int p) =>
            (p + 3 < d.Length) ? (d[p] | (d[p + 1] << 8) | (d[p + 2] << 16) | (d[p + 3] << 24)) : 0;

        private static int ReadBE16(byte[] d, int p) =>
            (p + 1 < d.Length) ? ((d[p] << 8) | d[p + 1]) : 0;

        private static int ReadBE32(byte[] d, int p) =>
            (p + 3 < d.Length) ? ((d[p] << 24) | (d[p + 1] << 16) | (d[p + 2] << 8) | d[p + 3]) : 0;

        #endregion
    }
}
