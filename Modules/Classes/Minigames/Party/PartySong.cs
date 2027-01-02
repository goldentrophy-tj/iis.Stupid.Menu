/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/PartySong.cs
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

using iiMenu.Libraries.Core;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames.Party
{
    /// <summary>A song as a small list of notes that everyone turns into sound on their own computer.</summary>
    public static class PartySong
    {
        // Two bytes a note: the time since the last one in hundredths of a second, then the key, with 128 added for drums. 255 and 0 only waits.
        public const int MostBytes = 7000, Rate = 22050;
        public const float Longest = 150f;
        private const float Shortest = 6f;

        /// <summary>The song of the MIDI folder that you picked, or null. Only the host uses it.</summary>
        public static Func<byte[]> Mine;

        #region Own songs

        private sealed class Tune
        {
            public float beat;
            /// <summary>One bar for each chord: the key of the bass and the other notes of the chord above it.</summary>
            public int[][] chords;
            /// <summary>Sixteen steps for each bar, a letter is a step on the scale and a dot is silence.</summary>
            public string[] melody;
            /// <summary>What the letters a to g are, from the key up.</summary>
            public int[] scale;
            public int key;
            public string bass, kick, snare, hat, stab;
        }

        private static readonly int[] named = { -3, -1, 0, 2, 4, 5, 7 }, blues = { 0, 3, 5, 6, 7, 10, 12 };

        public static readonly string[] Names = { "Banana Bounce", "Canopy Groove", "Night Swing" };

        private static readonly Tune[] tunes =
        {
            new Tune
            {
                beat = 0.46f, scale = named, key = 72,
                chords = new[] { new[] { 36, 60, 64, 67 }, new[] { 43, 59, 62, 67 }, new[] { 45, 60, 64, 69 }, new[] { 41, 60, 65, 69 } },
                melody = new[] { "c..ce..gg..e.c..", "b..bd..gf.e.d...", "a..ac..ee..c.a.b", "c.c.a.f.g...e.d.", "e..eg..cc..g.e..", "d..dg..bb.a.g...", "a.g.e.c.a.b.c.e.", "f.f.a.g.e.d.c..." },
                bass = "x...x.x.x...x.x.", kick = "x...x...x...x...", snare = "....x.......x...", hat = "..x...x...x...x.", stab = "..x...x...x...x."
            },
            new Tune
            {
                beat = 0.54f, scale = named, key = 72,
                chords = new[] { new[] { 33, 57, 60, 64 }, new[] { 38, 57, 62, 65 }, new[] { 41, 57, 60, 65 }, new[] { 40, 56, 59, 64 } },
                melody = new[] { "e.....d.c..a....", "f...e.d.....a...", "c..c..d.e...c...", "b..d..e.........", "a..c..e.g..e....", "f..e..d.c..d....", "c.d.e.g.a...g.e.", "e.d.b..........." },
                bass = "x..x..x...x.x...", kick = "x..x....x.x.....", snare = "....x.......x..x", hat = "x.xxx.x.x.xxx.x.", stab = "....x..x....x..."
            },
            new Tune
            {
                beat = 0.4f, scale = blues, key = 67,
                chords = new[] { new[] { 31, 58, 62, 65 }, new[] { 31, 58, 62, 65 }, new[] { 36, 58, 60, 64 }, new[] { 38, 57, 60, 66 } },
                melody = new[] { "a.b.c...e..c.b.a", "....f.e.c.b.a...", "c..c..e.f.e.c...", "b.a.f...........", "a...a.b.c.d.e...", "f...e.c.b...a...", "g..f..e.c..b..a.", "a...a..........." },
                bass = "x...x...x...x.x.", kick = "x.......x.......", snare = "....x.......x...", hat = "x..xx..xx..xx..x", stab = "......x.......x."
            }
        };

        public static byte[] Own(int song)
        {
            Tune tune = tunes[song];
            List<MidiNote> notes = new List<MidiNote>();
            float step = tune.beat / 4f;
            for (int bar = 0; bar < 16; bar++)
            {
                int[] chord = tune.chords[bar % 4];
                // The first four bars build up, and the drums break before it starts again
                bool melody = bar >= 4, drums = bar >= 2 && bar != 15;
                for (int i = 0; i < 16; i++)
                {
                    double at = (bar * 16 + i) * step;
                    void Add(string pattern, int key, bool drum)
                    {
                        if (pattern[i] == 'x')
                            notes.Add(new MidiNote(at, key, drum));
                    }
                    Add(tune.bass, chord[0] + (i % 8 == 6 ? 12 : 0), false);
                    if (bar >= 1)
                        for (int n = 1; n < 4; n++)
                            Add(tune.stab, chord[n], false);
                    Add(tune.kick, 36, true);
                    if (drums)
                    {
                        Add(tune.snare, 38, true);
                        Add(tune.hat, 42, true);
                    }
                    else if (bar == 15)
                        Add("........x.x.xxxx", 38, true);
                    char letter = tune.melody[bar % 8][i];
                    if (melody && letter != '.')
                        notes.Add(new MidiNote(at, tune.key + tune.scale[letter - 'a'], false));
                }
            }
            return Pack(notes, 64f * tune.beat);
        }

        public static float Beat(int song) => tunes[song].beat;

        #endregion

        #region Notes

        /// <summary>length 0 takes the time of the last note. Long songs are cut off.</summary>
        public static byte[] Pack(List<MidiNote> notes, float length = 0f)
        {
            List<byte> bytes = new List<byte>();
            int last = 0;
            double start = notes.Count > 0 && length == 0f ? notes[0].time : 0d;
            bool Wait(int until)
            {
                while (until - last > 254 && bytes.Count < MostBytes - 2)
                {
                    bytes.Add(255);
                    bytes.Add(0);
                    last += 255;
                }
                return bytes.Count < MostBytes - 2;
            }
            HashSet<int> now = new HashSet<int>();
            int moment = -1;
            foreach (MidiNote note in notes)
            {
                double time = note.time - start;
                if (!(time >= 0d) || time > Longest || note.note < 0 || note.note > 127)
                    continue;
                int at = (int)Math.Round(time * 100d), key = note.note | (note.drum ? 128 : 0);
                if (at != moment)
                    now.Clear();
                moment = at;
                // The same key twice only makes it louder, and more than eight at once is mud
                if (now.Count >= 8 || !now.Add(key))
                    continue;
                if (!Wait(at))
                    break;
                bytes.Add((byte)(at - last));
                bytes.Add((byte)key);
                last = at;
            }
            if (length > 0f)
            {
                int end = (int)Math.Round(length * 100f);
                while (end > last && bytes.Count < MostBytes)
                {
                    // A wait that is not a whole one is written as a silent key
                    bytes.Add((byte)Math.Min(255, end - last));
                    bytes.Add(0);
                    last += Math.Min(255, end - last);
                }
            }
            return bytes.ToArray();
        }

        public static float LengthOf(byte[] song)
        {
            int time = 0;
            for (int i = 0; i + 1 < song.Length; i += 2)
                time += song[i];
            return Mathf.Clamp(time * 0.01f, Shortest, Longest + 3f);
        }

        /// <summary>Tells one song from another.</summary>
        public static int Check(byte[] song)
        {
            uint sum = 2166136261;
            foreach (byte part in song)
                sum = unchecked((sum ^ part) * 16777619);
            return unchecked((int)sum);
        }

        #endregion

        #region Sound

        /// <summary>The whole song as one loop without a gap. Takes a moment, so not on the main thread.</summary>
        public static float[] Render(byte[] song)
        {
            int length = Mathf.Max(1, Mathf.RoundToInt(LengthOf(song) * Rate)), time = 0;
            float[] sound = new float[length];
            System.Random noise = new System.Random(7);
            for (int i = 0; i + 1 < song.Length; i += 2)
            {
                time += song[i];
                int key = song[i + 1] & 127;
                if (key == 0)
                    continue;
                int at = (int)(time * 0.01f * Rate);
                if ((song[i + 1] & 128) != 0)
                    Drum(sound, at, key, noise);
                else
                    Key(sound, at, key);
            }
            float most = 0f;
            for (int i = 0; i < length; i++)
                most = Math.Max(most, Math.Abs(sound[i] = (float)Math.Tanh(sound[i])));
            if (most > 0f)
                for (int i = 0; i < length; i++)
                    sound[i] *= 0.85f / most;
            return sound;
        }

        private static void Key(float[] sound, int at, int key)
        {
            bool low = key < 50;
            double step = 440d * Math.Pow(2d, (key - 69) / 12d) / Rate, phase = 0d;
            float fall = low ? 5f : 6.5f, loud = low ? 0.42f : key > 64 ? 0.22f : 0.13f;
            int length = (int)(Rate * (low ? 0.55f : 0.5f));
            float smooth = 0f, dark = Math.Min(0.9f, (float)(step * (low ? 14d : 22d)));
            for (int i = 0; i < length; i++)
            {
                float age = (float)i / Rate, fade = Math.Min(1f, age * 250f) * (float)Math.Exp(-fall * age) * Math.Min(1f, (length - i) / 400f);
                phase += step;
                phase -= Math.Floor(phase);
                float wave = low ? (float)(Math.Abs(phase * 4d - 2d) - 1d) * 1.2f + (float)Math.Sin(phase * Math.PI * 2d) * 0.5f : (float)(phase < 0.35d ? 0.8d : -0.43d) + (float)Math.Sin(phase * Math.PI * 4d) * 0.2f;
                smooth += (wave - smooth) * dark;
                sound[(at + i) % sound.Length] += smooth * fade * loud;
            }
        }

        private static void Drum(float[] sound, int at, int key, System.Random noise)
        {
            bool kick = key <= 36, snare = key > 36 && key <= 40, tom = key == 41 || key == 43 || key == 45 || key == 47 || key == 48 || key == 50;
            float fall = kick ? 13f : snare ? 20f : tom ? 11f : key == 46 || key == 49 || key == 57 ? 12f : 55f;
            int length = (int)(Rate * Math.Min(0.45f, 5f / fall));
            double phase = 0d;
            float last = 0f;
            for (int i = 0; i < length; i++)
            {
                float age = (float)i / Rate, fade = (float)Math.Exp(-fall * age) * Math.Min(1f, (length - i) / 200f), hiss = (float)noise.NextDouble() * 2f - 1f, high = hiss - last;
                last = hiss;
                phase += (kick ? 46d + 110d * Math.Exp(-32d * age) : snare ? 185d : 90d + (key - 41) * 9d + 50d * Math.Exp(-20d * age)) / Rate;
                float body = (float)Math.Sin(phase * Math.PI * 2d);
                sound[(at + i) % sound.Length] += fade * (kick ? body * 0.85f : snare ? body * 0.22f + hiss * 0.3f : tom ? body * 0.5f : high * 0.11f);
            }
        }

        #endregion
    }
}
