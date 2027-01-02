/*
 * ii's Stupid Menu  Modules/Classes/Music/MusicSynth.cs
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
    /// <summary>Makes the sounds of the instruments out of numbers, so no recordings are needed.</summary>
    public static class MusicSynth
    {
        public const int Rate = 24000;
        public const double LongestSong = 600;
        public const float ThereminLoopPitch = 880f, ThereminLow = 130.81f, ThereminHigh = 2093f;

        public enum Drum : byte { Kick, Snare, Hat, OpenHat, HighTom, MiddleTom, FloorTom, Crash, Ride, Block }
        public const int Drums = 10;

        public static double Frequency(double note) => 440.0 * Math.Pow(2.0, (note - 69.0) / 12.0);

        /// <summary>A plucked string: a burst of noise that goes around in a loop as long as one wave and gets softer each time.</summary>
        public static float[] Pluck(int note)
        {
            double loop = Rate / Frequency(note) - 0.5;
            int whole = (int)loop;
            double part = loop - whole;
            if (part < 0.1)
            {
                whole--;
                part++;
            }
            float allPass = (float)((1.0 - part) / (1.0 + part));
            float[] line = new float[whole];
            Random random = new Random(note);
            float soft = 0f, mean = 0f;
            for (int i = 0; i < whole; i++)
            {
                soft += ((float)random.NextDouble() * 2f - 1f - soft) * 0.55f;
                line[i] = soft;
                mean += soft / whole;
            }
            for (int i = 0; i < whole; i++)
                line[i] -= mean;

            float keep = (float)Math.Pow(0.001, 1.0 / (Frequency(note) * (4.2 - Math.Max(0, note - 52) * 0.05)));
            float[] made = new float[(int)(Rate * 2.6f)];
            float last = 0f, passedIn = 0f, passedOut = 0f;
            for (int i = 0, at = 0; i < made.Length; i++)
            {
                float now = line[at];
                made[i] = now;
                float average = (now + last) * 0.5f * keep;
                last = now;
                passedOut = allPass * average + passedIn - allPass * passedOut;
                passedIn = average;
                line[at] = passedOut;
                if (++at == whole)
                    at = 0;
            }
            return Finish(made, 0.17f, 0.3f);
        }

        /// <summary>A struck string with a clear pitch, for songs made out of notes.</summary>
        public static float[] Piano(int note)
        {
            double frequency = Frequency(note), ring = 1.1 * Math.Pow(2.0, (60 - note) / 26.0);
            float[] made = new float[(int)(Rate * Math.Min(2.4, ring * 3.0))];
            for (int part = 1; part <= 9 && frequency * part < Rate * 0.45; part++)
            {
                double step = 2.0 * Math.PI * frequency * part / Rate, strength = Math.Pow(part, -1.25) * (part % 7 == 0 ? 0.2 : 1.0);
                double fade = Math.Exp(-1.0 / (Rate * ring / (1.0 + 0.45 * (part - 1))));
                for (int i = 0; i < made.Length; i++, strength *= fade)
                    made[i] += (float)(strength * Math.Sin(step * i));
            }
            return Finish(made, 0.17f, 0.25f);
        }

        /// <summary>One wave after the other without a seam. Playing it faster or slower gives every other pitch.</summary>
        public static float[] ThereminLoop()
        {
            // 880 waves in one second fit exactly
            float[] made = new float[Rate];
            for (int i = 0; i < made.Length; i++)
            {
                double at = 2.0 * Math.PI * ThereminLoopPitch * i / Rate;
                made[i] = (float)(0.42 * (Math.Sin(at) + 0.28 * Math.Sin(at * 2.0) + 0.14 * Math.Sin(at * 3.0) + 0.05 * Math.Sin(at * 4.0)));
            }
            return made;
        }

        /// <summary>The closer the hand is to the rod, the higher. Both are from 0 to 1.</summary>
        public static float ThereminPitch(float closeness) =>
            (float)(ThereminLow * Math.Pow(ThereminHigh / ThereminLow, Math.Min(1f, Math.Max(0f, closeness))));

        public static float[] Hit(Drum drum)
        {
            switch (drum)
            {
                case Drum.Kick: return Skin(155, 48, 0.035, 0.16, 0.5, 0.18f);
                case Drum.HighTom: return Skin(260, 175, 0.05, 0.17, 0.6, 0.1f);
                case Drum.MiddleTom: return Skin(195, 130, 0.05, 0.2, 0.7, 0.1f);
                case Drum.FloorTom: return Skin(130, 82, 0.05, 0.26, 0.9, 0.1f);
                case Drum.Hat: return Metal(0.035, 0.16, 7000, 0.35f);
                case Drum.OpenHat: return Metal(0.22, 0.7, 6500, 0.35f);
                case Drum.Crash: return Metal(0.65, 2.2, 3800, 0.55f);
                case Drum.Ride: return Metal(0.5, 1.6, 5000, 0.12f);
                case Drum.Block: return Skin(900, 820, 0.01, 0.035, 0.15, 0.05f);
                default: return Snare();
            }
        }

        private static float[] Skin(double from, double to, double bend, double ring, double seconds, float click)
        {
            float[] made = new float[(int)(Rate * seconds)];
            Random random = new Random((int)from);
            double turn = 0.0;
            for (int i = 0; i < made.Length; i++)
            {
                double at = (double)i / Rate;
                turn += 2.0 * Math.PI * (to + (from - to) * Math.Exp(-at / bend)) / Rate;
                made[i] = (float)(Math.Sin(turn) * Math.Exp(-at / ring) + click * (random.NextDouble() * 2.0 - 1.0) * Math.Exp(-at / 0.006));
            }
            return Finish(made, 0.2f, 0.12f);
        }

        private static float[] Snare()
        {
            float[] made = new float[(int)(Rate * 0.4)];
            Random random = new Random(2);
            float low = 0f;
            for (int i = 0; i < made.Length; i++)
            {
                double at = (double)i / Rate;
                float noise = (float)random.NextDouble() * 2f - 1f;
                low += (noise - low) * 0.3f;
                made[i] = (float)((noise - low) * 0.9 * Math.Exp(-at / 0.085) + (Math.Sin(2.0 * Math.PI * 186.0 * at) + 0.6 * Math.Sin(2.0 * Math.PI * 331.0 * at)) * 0.55 * Math.Exp(-at / 0.055));
            }
            return Finish(made, 0.2f, 0.12f);
        }

        // Square waves that don't fit together sound like metal
        private static readonly double[] metal = { 2054.0, 3046.0, 3695.0, 5225.0, 5401.0, 8003.0 };

        private static float[] Metal(double ring, double seconds, double above, float noise)
        {
            float[] made = new float[(int)(Rate * seconds)];
            Random random = new Random((int)above);
            double keep = Math.Exp(-2.0 * Math.PI * above / Rate);
            double low = 0.0, low2 = 0.0;
            for (int i = 0; i < made.Length; i++)
            {
                double at = (double)i / Rate, raw = noise * (random.NextDouble() * 2.0 - 1.0) * 6.0;
                foreach (double one in metal)
                    raw += Math.Sin(2.0 * Math.PI * one * at + 1.5 * Math.Sin(2.0 * Math.PI * one * 0.73 * at));
                low = raw + (low - raw) * keep;
                double high = raw - low;
                low2 = high + (low2 - high) * keep;
                made[i] = (float)((high - low2) * Math.Exp(-at / ring));
            }
            return Finish(made, 0.12f, 0.06f);
        }

        // All sounds come out about as loud as each other, without clicks at the start and the end
        private static float[] Finish(float[] made, float level, float over)
        {
            int count = Math.Min(made.Length, (int)(Rate * over)), fade = Math.Min(made.Length / 4, Rate / 40), rise = Rate / 1000;
            double energy = 0.0;
            float peak = 0f;
            for (int i = 0; i < made.Length; i++)
            {
                if (i < count)
                    energy += made[i] * made[i];
                peak = Math.Max(peak, Math.Abs(made[i]));
            }
            float gain = level / (float)Math.Sqrt(energy / count + 1e-12);
            bool loud = peak * gain > 0.95f;
            for (int i = 0; i < made.Length; i++)
                made[i] = (loud ? 0.95f * (float)Math.Tanh(made[i] * gain / 0.95f) : made[i] * gain) * Math.Min(1f, (float)i / rise) * Math.Min(1f, (float)(made.Length - 1 - i) / fade);
            return made;
        }

        public static Drum DrumFor(int note)
        {
            switch (note)
            {
                case 35: case 36: return Drum.Kick;
                case 38: case 39: case 40: return Drum.Snare;
                case 42: case 44: case 54: case 69: case 70: case 80: return Drum.Hat;
                case 46: case 81: return Drum.OpenHat;
                case 48: case 50: case 60: case 65: return Drum.HighTom;
                case 45: case 47: case 61: case 62: case 63: case 66: return Drum.MiddleTom;
                case 41: case 43: case 64: return Drum.FloorTom;
                case 49: case 52: case 55: case 57: return Drum.Crash;
                case 51: case 53: case 59: return Drum.Ride;
                default: return note < 35 ? Drum.Kick : Drum.Block;
            }
        }

        /// <summary>Plays all notes into one long recording. Takes a while, so not for the main thread.</summary>
        public static float[] Render(List<MidiNote> notes)
        {
            double end = 0.0;
            foreach (MidiNote note in notes)
                if (note.time <= LongestSong)
                    end = Math.Max(end, note.time);
            float[] song = new float[(int)((end + 2.5) * Rate)];
            Dictionary<int, float[]> made = new Dictionary<int, float[]>();
            HashSet<(int, int)> played = new HashSet<(int, int)>();
            foreach (MidiNote note in notes)
            {
                if (!(note.time >= 0.0 && note.time <= LongestSong) || note.note < 0 || note.note > 127)
                    continue;
                int key = note.drum ? -1 - (int)DrumFor(note.note) : Math.Min(108, Math.Max(24, note.note));
                int start = (int)(note.time * Rate);
                if (!played.Add((start / 48, key)))
                    continue;
                if (!made.TryGetValue(key, out float[] sound))
                    made[key] = sound = key < 0 ? Hit((Drum)(-1 - key)) : Piano(key);
                float volume = key < 0 ? 0.55f : 0.5f;
                int count = Math.Min(sound.Length, song.Length - start);
                for (int i = 0; i < count; i++)
                    song[start + i] += sound[i] * volume;
            }
            for (int i = 0; i < song.Length; i++)
                song[i] = (float)Math.Tanh(song[i]);
            return song;
        }
    }
}
