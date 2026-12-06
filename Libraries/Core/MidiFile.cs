/*
 * ii's Stupid Menu  Libraries/Core/MidiFile.cs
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
    /// A note to play: seconds from song start, MIDI note number, drum flag.
    /// </summary>
    public struct MidiNote
    {
        public double time;
        public int note;
        public bool drum;

        public MidiNote(double time, int note, bool drum)
        {
            this.time = time;
            this.note = note;
            this.drum = drum;
        }
    }

    /// <summary>
    /// A from-scratch Standard MIDI File (SMF) parser. No external libraries.
    /// Handles format 0/1, running status, tempo maps, note on/off and pitch
    /// bend (rendered as stepped chromatic slide notes).
    /// </summary>
    public static class MidiFile
    {
        private struct RawNote { public long tick; public int note; public bool drum; }
        private struct RawBend { public long tick; public int channel; public double semitones; }
        private struct NoteOnOff { public long tick; public int note; public int channel; public bool on; }

        private static int ReadVarLen(byte[] d, ref int p)
        {
            int value = 0;
            byte b;
            do
            {
                b = d[p++];
                value = (value << 7) | (b & 0x7F);
            } while ((b & 0x80) != 0);
            return value;
        }

        private static int ReadInt16(byte[] d, int p) => (d[p] << 8) | d[p + 1];

        private static int ReadInt32(byte[] d, int p) =>
            (d[p] << 24) | (d[p + 1] << 16) | (d[p + 2] << 8) | d[p + 3];

        /// <summary>Parse an SMF byte array into a time-sorted note list (seconds).</summary>
        public static List<MidiNote> Parse(byte[] data)
        {
            var notes = new List<MidiNote>();
            if (data == null || data.Length < 14)
                return notes;
            if (data[0] != 'M' || data[1] != 'T' || data[2] != 'h' || data[3] != 'd')
                return notes;

            int headerLen = ReadInt32(data, 4);
            int division = ReadInt16(data, 12);
            if (division <= 0)
                return notes; // SMPTE timecode unsupported

            int ticksPerBeat = division;

            var tempos = new List<KeyValuePair<long, int>>();
            var rawNotes = new List<RawNote>();
            var rawBends = new List<RawBend>();
            var onOffs = new List<NoteOnOff>();

            int pos = 8 + headerLen;
            while (pos + 8 <= data.Length)
            {
                if (data[pos] != 'M' || data[pos + 1] != 'T' || data[pos + 2] != 'r' || data[pos + 3] != 'k')
                {
                    pos++;
                    continue;
                }

                int trackLen = ReadInt32(data, pos + 4);
                int p = pos + 8;
                int end = p + trackLen;
                if (end > data.Length)
                    end = data.Length;

                long absTick = 0;
                byte runningStatus = 0;

                while (p < end)
                {
                    int delta = ReadVarLen(data, ref p);
                    absTick += delta;

                    byte status = data[p];
                    if (status < 0x80)
                    {
                        status = runningStatus;
                    }
                    else
                    {
                        p++;
                        if (status < 0xF0)
                            runningStatus = status;
                    }

                    if (status == 0xFF)
                    {
                        byte metaType = data[p++];
                        int metaLen = ReadVarLen(data, ref p);
                        if (metaType == 0x51 && metaLen == 3)
                        {
                            int tempo = (data[p] << 16) | (data[p + 1] << 8) | data[p + 2];
                            tempos.Add(new KeyValuePair<long, int>(absTick, tempo));
                        }
                        p += metaLen;
                        if (metaType == 0x2F)
                            break;
                    }
                    else if (status == 0xF0 || status == 0xF7)
                    {
                        int len = ReadVarLen(data, ref p);
                        p += len;
                    }
                    else
                    {
                        int cmd = status & 0xF0;
                        int channel = status & 0x0F;
                        if (cmd == 0xC0 || cmd == 0xD0)
                        {
                            p += 1;
                        }
                        else if (cmd == 0x90)
                        {
                            int note = data[p];
                            int vel = data[p + 1];
                            p += 2;
                            if (vel > 0)
                            {
                                rawNotes.Add(new RawNote { tick = absTick, note = note, drum = channel == 9 });
                                onOffs.Add(new NoteOnOff { tick = absTick, note = note, channel = channel, on = true });
                            }
                            else
                                onOffs.Add(new NoteOnOff { tick = absTick, note = note, channel = channel, on = false });
                        }
                        else if (cmd == 0x80)
                        {
                            int note = data[p];
                            p += 2;
                            onOffs.Add(new NoteOnOff { tick = absTick, note = note, channel = channel, on = false });
                        }
                        else if (cmd == 0xE0)
                        {
                            int lsb = data[p];
                            int msb = data[p + 1];
                            p += 2;
                            int value = ((msb << 7) | lsb) - 8192;
                            rawBends.Add(new RawBend { tick = absTick, channel = channel, semitones = value / 8192.0 * 2.0 });
                        }
                        else
                        {
                            p += 2;
                        }
                    }
                }

                pos = end;
            }

            tempos.Sort((a, b) => a.Key.CompareTo(b.Key));
            if (tempos.Count == 0 || tempos[0].Key != 0)
                tempos.Insert(0, new KeyValuePair<long, int>(0, 500000));

            double TickToSec(long tick)
            {
                double sec = 0;
                long curTick = 0;
                int curTempo = 500000;
                foreach (var t in tempos)
                {
                    if (t.Key > tick)
                        break;
                    sec += (double)(t.Key - curTick) / ticksPerBeat * (curTempo / 1_000_000.0);
                    curTick = t.Key;
                    curTempo = t.Value;
                }
                sec += (double)(tick - curTick) / ticksPerBeat * (curTempo / 1_000_000.0);
                return sec;
            }

            foreach (var n in rawNotes)
                notes.Add(new MidiNote(TickToSec(n.tick), n.note, n.drum));

            // Pitch-bend / glissando as stepped chromatic slide notes.
            var timeline = new List<(long tick, int kind, int a, int b, double semi)>();
            foreach (var n in onOffs)
                timeline.Add((n.tick, n.on ? 0 : 1, n.note, n.channel, 0));
            foreach (var b in rawBends)
                timeline.Add((b.tick, 2, b.channel, 0, b.semitones));
            timeline.Sort((x, y) => x.tick.CompareTo(y.tick));

            var active = new Dictionary<int, Dictionary<int, int>>();
            var lastBend = new Dictionary<int, double>();
            foreach (var e in timeline)
            {
                if (e.kind == 2)
                {
                    lastBend[e.a] = e.semi;
                    if (active.TryGetValue(e.a, out var held))
                    {
                        foreach (var kv in new List<KeyValuePair<int, int>>(held))
                        {
                            int target = kv.Key + (int)Math.Round(e.semi);
                            if (target != kv.Value && target >= 0 && target <= 127)
                            {
                                held[kv.Key] = target;
                                notes.Add(new MidiNote(TickToSec(e.tick), target, false));
                            }
                        }
                    }
                }
                else if (e.kind == 0)
                {
                    if (!active.TryGetValue(e.b, out var map))
                        active[e.b] = map = new Dictionary<int, int>();
                    double bend = lastBend.TryGetValue(e.b, out var s) ? s : 0;
                    map[e.a] = e.a + (int)Math.Round(bend);
                }
                else
                {
                    if (active.TryGetValue(e.b, out var map) && map.ContainsKey(e.a))
                        map.Remove(e.a);
                }
            }

            notes.Sort((a, b) => a.time.CompareTo(b.time));
            return notes;
        }
    }
}
