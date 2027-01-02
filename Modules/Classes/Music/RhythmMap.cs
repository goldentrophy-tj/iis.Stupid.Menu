/*
 * ii's Stupid Menu  Modules/Classes/Music/RhythmMap.cs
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

namespace iiMenu.Modules.Classes.Music
{
    public struct RhythmBlock
    {
        public float time;
        /// <summary>Hand 0 is left. Turn counts from straight up in eighths, clockwise.</summary>
        public byte hand, lane, row, turn;
    }

    /// <summary>Turns the notes of a song into blocks to cut. The same file always gives the same blocks, so friends can watch without being sent any.</summary>
    public static class RhythmMap
    {
        public static readonly string[] Names = { "Easy", "Normal", "Hard", "Expert" };
        private static readonly double[] gaps = { 0.62, 0.42, 0.28, 0.19 };
        public const int Most = 4000;
        private const byte Up = 0, Down = 4;

        private struct Beat
        {
            public double time, weight;
            public int pitch;
        }

        private static List<Beat> Beats(List<MidiNote> notes)
        {
            List<Beat> beats = new List<Beat>();
            foreach (MidiNote note in notes)
            {
                if (note.time < 0.0 || note.time > MusicSynth.LongestSong)
                    continue;
                if (beats.Count == 0 || note.time - beats[beats.Count - 1].time > 0.035)
                    beats.Add(new Beat { time = note.time, pitch = -1 });
                Beat beat = beats[beats.Count - 1];
                if (!note.drum)
                {
                    beat.weight += 1.0;
                    beat.pitch = Math.Max(beat.pitch, note.note);
                }
                else
                {
                    MusicSynth.Drum drum = MusicSynth.DrumFor(note.note);
                    beat.weight += drum == MusicSynth.Drum.Crash ? 2.0 : drum == MusicSynth.Drum.Kick || drum == MusicSynth.Drum.Snare ? 1.5 : 0.25;
                }
                beats[beats.Count - 1] = beat;
            }
            return beats;
        }

        public static RhythmBlock[] Make(List<MidiNote> notes, int difficulty)
        {
            double gap = gaps[difficulty];
            List<Beat> beats = Beats(notes);
            List<RhythmBlock> blocks = new List<RhythmBlock>();
            double last = -10.0, average = 66.0;
            double[] used = { -10.0, -10.0 };
            bool[] goesUp = new bool[2];
            int lastHand = 0, lastPitch = 66;

            for (int i = 0; i < beats.Count && blocks.Count < Most - 1;)
            {
                if (beats[i].time < last + gap)
                {
                    i++;
                    continue;
                }
                int best = i;
                for (int next = i + 1; next < beats.Count && beats[next].time <= beats[i].time + gap * 0.6; next++)
                    if (beats[next].weight > beats[best].weight + 0.4)
                        best = next;
                Beat beat = beats[best];
                i = best + 1;
                int pitch = beat.pitch < 0 ? lastPitch : beat.pitch;
                average += (pitch - average) * 0.08;

                for (int hand = 0; hand < 2; hand++)
                    if (beat.time - used[hand] > 1.6)
                        goesUp[hand] = false;

                bool both = difficulty > 0 && beat.weight >= 5.5 && beat.time - Math.Max(used[0], used[1]) > gap * 1.4;
                if (both)
                {
                    bool up = goesUp[0] && goesUp[1];
                    for (int hand = 0; hand < 2; hand++)
                    {
                        Add((float)beat.time, hand, 1 + hand, up ? 1 : 0, up ? Up : Down);
                        goesUp[hand] = !up;
                        used[hand] = beat.time;
                    }
                }
                else
                {
                    int hand = beat.time - last > gap * 2.5 && pitch != lastPitch ? pitch > lastPitch ? 1 : 0 : 1 - lastHand;
                    bool up = goesUp[hand], outer = Math.Abs(pitch - average) > 5.0;
                    int row = pitch > average + 3.0 ? 2 : pitch < average - 3.0 ? 0 : 1;
                    row = difficulty == 0 ? Math.Min(row, 1) : up ? Math.Max(row, 1) : Math.Min(row, 1);
                    int turn = up ? Up : Down;
                    if (difficulty > 1 && Math.Abs(pitch - lastPitch) > 4)
                        turn = (turn + (hand == 1 == up ? 1 : 7)) % 8;
                    Add((float)beat.time, hand, hand == 0 ? outer ? 0 : 1 : outer ? 3 : 2, row, turn);
                    goesUp[hand] = !up;
                    used[hand] = beat.time;
                    lastHand = hand;
                }
                last = beat.time;
                lastPitch = pitch;
            }
            return blocks.ToArray();

            void Add(float time, int hand, int lane, int row, int turn) =>
                blocks.Add(new RhythmBlock { time = time, hand = (byte)hand, lane = (byte)lane, row = (byte)row, turn = (byte)turn });
        }

        public const float WidestCut = 60f, LatestCut = 0.2f;

        /// <summary>50 for the hit, up to 30 for the direction and up to 20 for the moment.</summary>
        public static int Points(float degreesOff, float secondsOff) =>
            (int)Math.Round(50f + 30f * (1f - Math.Min(1f, Math.Abs(degreesOff) / WidestCut)) + 20f * (1f - Math.Min(1f, Math.Abs(secondsOff) / LatestCut)));

        public static int Multiplier(int combo) => combo < 10 ? 1 : combo < 25 ? 2 : combo < 50 ? 4 : 8;

        public static string Rank(float share) => share >= 0.9f ? "S" : share >= 0.8f ? "A" : share >= 0.65f ? "B" : share >= 0.5f ? "C" : "D";
    }

    /// <summary>Counts a game of Rhythm Blades.</summary>
    public sealed class RhythmRun
    {
        public int Score { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public int Cut { get; private set; }
        public int Done { get; private set; }
        private int raw;

        /// <summary>How much of the possible points there was so far, without the combo.</summary>
        public float Share => Done == 0 ? 0f : raw / (100f * Done);

        public void Hit(int points)
        {
            Done++;
            Cut++;
            raw += points;
            Score += points * RhythmMap.Multiplier(Combo);
            BestCombo = Math.Max(BestCombo, ++Combo);
        }

        public void Miss()
        {
            Done++;
            Combo = 0;
        }
    }
}
