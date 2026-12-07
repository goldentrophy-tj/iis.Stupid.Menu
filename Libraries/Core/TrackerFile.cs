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
    /// Supports FastTracker II .xm and ProTracker-family .mod modules, including
    /// the TakeTracker ".tk" variants and any file whose magic identifies it as one.
    /// Samples are ignored; only the pattern note data is used.
    /// </summary>
    public static class TrackerFile
    {
        // ProTracker periods for octave 1..3 (C-1..B-3), used to recover a note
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

                // FastTracker II / .xm
                if (StartsWith(data, "Extended Module"))
                    return ParseXM(data);

                // ProTracker family / .mod / TakeTracker .tk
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
                    time += speed * 2.5 / bpm;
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

            // NNCH / NNCN (e.g. 10CH, 16CN) and TakeTracker TDZr.
            if ((sig[0] >= '0' && sig[0] <= '9') && (sig[1] >= '0' && sig[1] <= '9') &&
                (sig[2] == 'C') && (sig[3] == 'H' || sig[3] == 'N'))
                return true;

            if (sig.StartsWith("TDZ") && sig[3] >= '1' && sig[3] <= '9')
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

            if (sig.StartsWith("TDZ") && sig[3] >= '1' && sig[3] <= '9')
                return sig[3] - '0';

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

                    time += speed * 2.5 / bpm;
                }
            }

            notes.Sort((a, b) => a.time.CompareTo(b.time));
            return notes;
        }

        #endregion

        #region Helpers

        private static bool StartsWith(byte[] d, string text)
        {
            if (d.Length < text.Length) return false;
            for (int i = 0; i < text.Length; i++)
                if (d[i] != (byte)text[i])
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

        #endregion
    }
}
