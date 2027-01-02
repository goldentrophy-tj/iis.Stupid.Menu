/*
 * ii's Stupid Menu  Modules/Classes/Sound/VoicePitch.cs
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
using static iiMenu.Modules.Categories.Sound.Microphone;

namespace iiMenu.Modules.Classes.Sound
{
    /// <summary>Finds the pitch of a voice from the last 40 ms of it, and how sure that is.</summary>
    public class VoicePitch
    {
        private const float Lowest = 70f;
        private const float Highest = 500f;

        private readonly Biquad highs = new Biquad(), lowsA = new Biquad(), lowsB = new Biquad();
        private readonly int keep, shortest, longest, window;
        private readonly float rate;
        private readonly float[] heard;
        private readonly float[] match;
        private int skipped;

        /// <summary>In Hz, and the last one found while nothing is voiced.</summary>
        public float Pitch { get; private set; } = 160f;
        /// <summary>From 0 for noise to 1 for a clear tone.</summary>
        public float Strength { get; private set; }

        public VoicePitch(int sampleRate)
        {
            keep = Math.Max(1, sampleRate / 4000);
            rate = sampleRate / (float)keep;
            shortest = (int)(rate / Highest);
            longest = (int)(rate / Lowest) + 1;
            window = (int)(rate * 0.026f);
            heard = new float[window + longest + 1];
            match = new float[longest + 2];
            highs.HighPass(sampleRate, 75, 0.707);
            lowsA.LowPass(sampleRate, 900, 0.541);
            lowsB.LowPass(sampleRate, 900, 1.307);
        }

        public void Add(float sample)
        {
            sample = lowsB.Process(lowsA.Process(highs.Process(sample + 1e-9f)));
            if (++skipped < keep) return;
            skipped = 0;
            Array.Copy(heard, 1, heard, 0, heard.Length - 1);
            heard[heard.Length - 1] = sample;
        }

        public void Find()
        {
            int start = heard.Length - window;
            float power = 1e-9f;
            for (int i = start; i < heard.Length; i++)
                power += heard[i] * heard[i];

            float best = 0f;
            for (int lag = shortest - 1; lag <= longest; lag++)
            {
                float same = 0f, other = 1e-9f;
                for (int i = start; i < heard.Length; i++)
                {
                    float before = heard[i - lag];
                    same += heard[i] * before;
                    other += before * before;
                }
                match[lag] = same / (float)Math.Sqrt(power * other);
                if (lag >= shortest && lag < longest && match[lag] > best)
                    best = match[lag];
            }

            Strength = best;
            if (best < 0.5f) return;

            // Every multiple of the right length fits as well, so the shortest good one counts
            for (int lag = shortest; lag < longest; lag++)
            {
                float here = match[lag], left = match[lag - 1], right = match[lag + 1];
                if (here < best * 0.87f || here < left || here < right) continue;

                float curve = left - 2f * here + right;
                Pitch = rate / (lag + (curve < 0f ? 0.5f * (left - right) / curve : 0f));
                return;
            }
        }
    }
}
