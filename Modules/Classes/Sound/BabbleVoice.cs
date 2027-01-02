/*
 * ii's Stupid Menu  Modules/Classes/Sound/BabbleVoice.cs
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
    /// <summary>
    /// Says a made up syllable for each one you say. Only the melody, loudness, timing and brightness of your voice are measured,
    /// none of its sound is passed on. The syllables are worked out while they play, so there are no recordings.
    /// </summary>
    public class BabbleVoice
    {
        private enum Start { Stop, Hum, Glide, Hiss }

        private struct Consonant
        {
            public Start start;
            public float first, second, noise;
        }

        private static readonly Consonant[] Consonants =
        {
            new Consonant { start = Start.Stop, first = 250, second = 800, noise = 900 },
            new Consonant { start = Start.Stop, first = 250, second = 1900, noise = 4200 },
            new Consonant { start = Start.Stop, first = 250, second = 2300, noise = 2100 },
            new Consonant { start = Start.Hum, first = 270, second = 950 },
            new Consonant { start = Start.Hum, first = 270, second = 1700 },
            new Consonant { start = Start.Glide, first = 300, second = 750 },
            new Consonant { start = Start.Glide, first = 280, second = 2400 },
            new Consonant { start = Start.Glide, first = 380, second = 1150 },
            new Consonant { start = Start.Hiss, first = 350, second = 1800, noise = 5200 },
            new Consonant { start = Start.Hiss, first = 350, second = 1900, noise = 2900 }
        };

        // From dark to bright
        private static readonly float[][] Vowels =
        {
            new[] { 330f, 870f, 2300f },
            new[] { 480f, 900f, 2500f },
            new[] { 800f, 1200f, 2600f },
            new[] { 700f, 1700f, 2500f },
            new[] { 500f, 1900f, 2600f },
            new[] { 300f, 2300f, 3000f }
        };

        private const float Middle = 290f;
        private const float Small = 1.2f;
        private const int Grain = 32;

        private struct Resonator
        {
            private float a, b, gain, one, two;

            public void Tune(float rate, float frequency, float width)
            {
                float radius = (float)Math.Exp(-Math.PI * width / rate);
                float angle = 2f * (float)Math.PI * Math.Min(frequency, rate * 0.45f) / rate;
                a = 2f * radius * (float)Math.Cos(angle);
                b = -radius * radius;
                gain = (1f - radius) * (float)Math.Sqrt(1f - 2f * radius * Math.Cos(2f * angle) + radius * radius);
            }

            public float Process(float sample)
            {
                float next = gain * sample + a * one + b * two + 1e-15f;
                two = one;
                one = next;
                return next;
            }
        }

        private readonly VoicePitch pitch;
        private readonly Biquad dark = new Biquad(), bright = new Biquad();
        private readonly int hop;
        private Resonator first, second, third, hiss;

        private int filled, silentHops = 100, syllableHops, beatHops = 16, sinceOnset, lastConsonant = -1, grain;
        private bool talking;
        private float level, darkLevel, brightLevel, voiceLevel, usualPitch = 160f, quietest, before, steady = 0.02f;
        private uint random = 2463534242;

        private Consonant consonant;
        private float[] vowel = Vowels[2];
        private int age = int.MaxValue / 2;
        private float phase, tone = Middle, toneGoal = Middle, loudness, loudnessGoal, voicing, hissing;

        public int Rate { get; }
        /// <summary>1 is a small cartoon voice, less is deeper.</summary>
        public float Height = 1f;

        public BabbleVoice(int rate)
        {
            Rate = rate;
            hop = rate / 100;
            pitch = new VoicePitch(rate);
            dark.LowPass(rate, 700, 0.707);
            bright.HighPass(rate, 1700, 0.707);
        }

        public void Process(float[] buffer)
        {
            for (int i = 0; i + 1 < buffer.Length; i += 2)
            {
                float sample = (buffer[i] + buffer[i + 1]) * 0.5f + 1e-9f;
                pitch.Add(sample);
                float low = dark.Process(sample), high = bright.Process(sample);
                level += sample * sample;
                darkLevel += low * low;
                brightLevel += high * high;
                if (++filled == hop)
                {
                    filled = 0;
                    Listen();
                }
                buffer[i] = buffer[i + 1] = Speak();
            }
        }

        private void Listen()
        {
            pitch.Find();
            level = (float)Math.Sqrt(level / hop);
            voiceLevel = Math.Max(voiceLevel * 0.9995f, voiceLevel + (level - voiceLevel) * (pitch.Strength > 0.6f ? 0.1f : 0f));

            // A fan can hum a tone too, but never changes
            steady = Math.Max(Math.Min(steady * 1.003f, level), 0.0005f);
            bool voiced = pitch.Strength > 0.6f && level > Math.Max(Math.Max(0.004f, steady * 2.5f), voiceLevel * 0.12f);
            silentHops = voiced ? 0 : silentHops + 1;
            talking = silentHops < 7;

            if (voiced)
            {
                usualPitch *= (float)Math.Pow(pitch.Pitch / usualPitch, 0.01);
                float melody = (float)Math.Pow(Math.Max(0.5f, Math.Min(pitch.Pitch / usualPitch, 2f)), 1.3);
                toneGoal = Middle * Height * melody;
                loudnessGoal = Math.Max(0.07f, Math.Min(level * 1.4f, 0.25f));
            }

            // Louder again after a quieter moment is where a new syllable starts
            quietest = Math.Min(quietest * 1.08f, level);
            sinceOnset++;
            syllableHops++;
            bool onset = voiced && level > quietest * 1.8f && level > before && sinceOnset > 7;
            if (onset)
            {
                if (sinceOnset < 35)
                    beatHops = Math.Max(12, Math.Min((beatHops * 2 + sinceOnset + 1) / 3, 22));
                sinceOnset = 0;
                quietest = level;
            }

            if (talking && voiced && (onset && syllableHops > 6 || syllableHops >= beatHops))
                NextSyllable();

            before = level;
            level = darkLevel = brightLevel = 0f;
        }

        private void NextSyllable()
        {
            float total = darkLevel + brightLevel + 1e-9f;
            float brightness = Math.Min(brightLevel / total * 6f, 1f);
            int pick = (int)(brightness * 3.99f) + (int)(Next() * 2.99f);
            vowel = Vowels[Math.Min(pick, Vowels.Length - 1)];

            int next = (int)(Next() * (Consonants.Length - 0.01f));
            if (next == lastConsonant)
                next = (next + 1) % Consonants.Length;
            lastConsonant = next;
            consonant = Consonants[next];
            syllableHops = 0;
            age = 0;
            grain = 0;
        }

        private float Next()
        {
            random ^= random << 13;
            random ^= random >> 17;
            random ^= random << 5;
            return random / 4294967296f;
        }

        private float Speak()
        {
            if (grain-- == 0)
            {
                grain = Grain - 1;
                Shape();
            }
            age++;

            float step = tone / Rate;
            phase += step;
            if (phase >= 1f) phase -= 1f;
            float saw = 2f * phase - 1f;
            if (phase < step)
            {
                float t = phase / step;
                saw -= t + t - t * t - 1f;
            }
            else if (phase > 1f - step)
            {
                float t = (phase - 1f) / step;
                saw -= t * t + t + t + 1f;
            }

            loudness += (loudnessGoal - loudness) * 0.002f;
            float voice = saw * voicing;
            float noise = hissing > 0.001f ? (Next() * 2f - 1f) * hissing : 0f;
            float sound = first.Process(voice) * 2.6f + second.Process(voice) * 1.9f + third.Process(voice) * 1.3f + hiss.Process(noise) * 1.6f;
            sound *= loudness * 2.2f;
            return sound / (1f + 0.5f * Math.Abs(sound));
        }

        private void Shape()
        {
            float time = age / (float)Rate;
            float end = beatHops * 0.01f;
            float lead = consonant.start == Start.Stop ? 0.022f : consonant.start == Start.Glide ? 0.012f : 0.045f;
            float move = Math.Max(0f, Math.Min((time - lead) / 0.04f, 1f));
            move = move * move * (3f - 2f * move);

            float voicingGoal, hissingGoal = 0f;
            if (!talking || time > end + 0.05f)
                voicingGoal = 0f;
            else if (time < lead)
            {
                voicingGoal = consonant.start == Start.Hum ? 0.45f : consonant.start == Start.Glide ? 0.5f : 0f;
                if (consonant.start == Start.Hiss || consonant.start == Start.Stop && time > lead - 0.01f)
                    hissingGoal = consonant.start == Start.Hiss ? 0.5f : 0.8f;
            }
            else
                voicingGoal = time > end - 0.03f ? 0.55f : 1f;

            float follow = 1f - (float)Math.Exp(-Grain / (Rate * 0.006f));
            voicing += (voicingGoal - voicing) * follow;
            hissing += (hissingGoal - hissing) * follow;
            tone += (toneGoal - tone) * (1f - (float)Math.Exp(-Grain / (Rate * 0.02f)));

            float small = Small * (float)Math.Pow(Height, 0.4);
            first.Tune(Rate, (consonant.first + (vowel[0] - consonant.first) * move) * small, 90f);
            second.Tune(Rate, (consonant.second + (vowel[1] - consonant.second) * move) * small, 120f);
            third.Tune(Rate, vowel[2] * small, 180f);
            hiss.Tune(Rate, Math.Max(consonant.noise, 500f), 900f);
        }
    }
}
