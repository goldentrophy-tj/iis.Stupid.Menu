/*
 * ii's Stupid Menu  Modules/Classes/Music/MusicSinging.cs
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

namespace iiMenu.Modules.Classes.Music
{
    /// <summary>Finds the note someone sings in 16 kHz microphone samples.</summary>
    public sealed class SingPitch
    {
        public const int Rate = 16000, Step = 800;
        private const int Window = 1024, Longest = Rate / 70, Shortest = Rate / 1000;
        private const float Quietest = 0.012f, Unclear = 0.18f;

        private readonly float[] recent = new float[Window + Longest], ordered = new float[Window + Longest], difference = new float[Longest];
        private int at, since;

        /// <summary>Calls heard once per 50 ms with the note, or 0 when nobody sings.</summary>
        public void Feed(short[] samples, Action<float> heard)
        {
            foreach (short sample in samples)
            {
                recent[at] = sample / 32768f;
                at = (at + 1) % recent.Length;
                if (++since < Step)
                    continue;
                since = 0;
                heard(Find());
            }
        }

        private float Find()
        {
            Array.Copy(recent, at, ordered, 0, recent.Length - at);
            Array.Copy(recent, 0, ordered, recent.Length - at, at);
            float energy = 0f;
            for (int i = Longest; i < ordered.Length; i++)
                energy += ordered[i] * ordered[i];
            if (Math.Sqrt(energy / Window) < Quietest)
                return 0f;

            float sum = 0f;
            for (int lag = 1; lag < Longest; lag++)
            {
                float off = 0f;
                for (int i = 0; i < Window; i++)
                {
                    float gap = ordered[i] - ordered[i + lag];
                    off += gap * gap;
                }
                sum += off;
                difference[lag] = sum > 0f ? off * lag / sum : 1f;
            }
            for (int lag = Shortest; lag < Longest - 1; lag++)
            {
                if (difference[lag] > Unclear)
                    continue;
                while (lag < Longest - 2 && difference[lag + 1] < difference[lag])
                    lag++;
                float before = difference[lag - 1], now = difference[lag], after = difference[lag + 1], bend = before - 2f * now + after;
                float exact = lag + (bend > 1e-6f ? 0.5f * (before - after) / bend : 0f);
                return (float)(69.0 + 12.0 * Math.Log(Rate / exact / 440.0, 2.0));
            }
            return 0f;
        }
    }

    /// <summary>Lyrics have no melody in them, so points are for singing when a line is on, starting on time and holding notes instead of talking.</summary>
    public sealed class SingScore
    {
        private const float Early = 0.3f;
        private float start, end, firstAt;
        private int heard, voiced, steady;
        private bool open;
        private readonly Queue<float> last = new Queue<float>();
        private double total;

        public int Lines { get; private set; }
        public int LastLine { get; private set; }
        public int Points => Lines == 0 ? 0 : (int)Math.Round(10000.0 * total / Lines);

        /// <summary>A line only counts when it was there from its start.</summary>
        public void Begin(float lineStart, float lineEnd, int words)
        {
            Finish();
            open = true;
            start = lineStart;
            end = Math.Min(lineEnd, lineStart + Math.Max(1f, words * 0.6f + 0.6f));
            firstAt = -1f;
            heard = voiced = steady = 0;
            last.Clear();
        }

        public void Hear(float at, float note)
        {
            if (!open || at < start - Early)
                return;
            if (at > end)
            {
                Finish();
                return;
            }
            heard++;
            if (note <= 0f)
            {
                last.Clear();
                return;
            }
            voiced++;
            if (firstAt < 0f)
                firstAt = at;
            float[] before = last.ToArray();
            Array.Sort(before);
            if (before.Length > 2 && Math.Abs(note - before[before.Length / 2]) < 0.7f)
                steady++;
            last.Enqueue(note);
            if (last.Count > 5)
                last.Dequeue();
        }

        public void Finish()
        {
            if (!open)
                return;
            open = false;
            if (heard < 5)
                return;
            double sung = Math.Min(1.0, voiced / (heard * 0.6));
            double onTime = firstAt < 0f ? 0.0 : 1.0 - Math.Min(1.0, Math.Max(0.0, Math.Abs(firstAt - start) - 0.25) / 0.75);
            double held = voiced < 4 ? 0.0 : Math.Min(1.0, steady / (voiced * 0.7));
            double line = sung < 0.1 ? 0.0 : 0.35 * sung + 0.25 * onTime * sung + 0.4 * held * sung;
            Lines++;
            LastLine = (int)Math.Round(100.0 * line);
            total += line;
        }

        public static string Word(int line) => line >= 85 ? "Perfect" : line >= 65 ? "Great" : line >= 40 ? "Good" : line >= 15 ? "Okay" : "Missed";
    }
}
