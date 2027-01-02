/*
 * ii's Stupid Menu  Modules/Classes/Sound/NoiseRemoval.cs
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
using System.Numerics;

namespace iiMenu.Modules.Classes.Sound
{
    /// <summary>
    /// Takes noise out of a stereo microphone. Steady noise is measured per frequency and taken away from the spectrum (log MMSE),
    /// and what has no voice in it, like breathing and typing between words, is closed off by a gate.
    /// </summary>
    public class NoiseRemoval
    {
        private const float Quietest = 0.015f;

        private readonly int size, hop, half, top;
        private readonly float[] window, left, right, outLeft, outRight, real, imaginary, cos, sin;
        private readonly int[] swap;
        private readonly float[] power, smooth, lowest, nextLowest, noise, speech, clean, gains;
        private readonly VoicePitch pitch;
        private readonly float floor, floorLog, closed, attack, release;
        private readonly int lowestHops, holdHops, letterHops;
        private readonly bool gated;

        private int filled, hops, unequal, holding, loudHops;
        private float gate, voiceLevel, last;

        /// <summary>How far what comes out is behind, in samples.</summary>
        public int Delay => size;
        public int Rate { get; }

        public NoiseRemoval(int rate, bool gated)
        {
            Rate = rate;
            this.gated = gated;
            size = 256;
            while (size < rate * 0.021f)
                size *= 2;
            // Longer windows need more of them to follow a voice
            bool slow = size > rate / 40;
            hop = size / (slow ? 4 : 2);
            half = size / 2;
            // Nothing above 12 kHz is ever sent, at best it folds back down as hiss
            top = Math.Min(half, (int)(12000L * size / rate));

            window = new float[size];
            for (int i = 0; i < size; i++)
                window[i] = (slow ? 0.70710678f : 1f) * (float)Math.Sin(Math.PI * (i + 0.5) / size);

            left = new float[size];
            right = new float[size];
            outLeft = new float[size];
            outRight = new float[size];
            real = new float[size];
            imaginary = new float[size];
            cos = new float[half];
            sin = new float[half];
            for (int i = 0; i < half; i++)
            {
                cos[i] = (float)Math.Cos(2 * Math.PI * i / size);
                sin[i] = (float)Math.Sin(2 * Math.PI * i / size);
            }
            swap = new int[size];
            for (int i = 1; i < size; i++)
                swap[i] = swap[i / 2] / 2 + (i % 2) * half;

            power = new float[half + 1];
            smooth = new float[half + 1];
            lowest = new float[half + 1];
            nextLowest = new float[half + 1];
            noise = new float[half + 1];
            speech = new float[half + 1];
            clean = new float[half + 1];
            gains = new float[half + 1];
            pitch = new VoicePitch(rate);

            float hopSeconds = hop / (float)rate;
            floor = gated ? 0.17f : 0.2f;
            floorLog = (float)Math.Log(floor);
            closed = 0.02f;
            attack = (float)Math.Exp(-hopSeconds / 0.006f);
            release = (float)Math.Exp(-hopSeconds / 0.05f);
            lowestHops = (int)(0.7f / hopSeconds);
            holdHops = (int)(0.16f / hopSeconds);
            letterHops = (int)Math.Ceiling((0.019f + size / (float)rate) / hopSeconds);
            voiceLevel = Quietest;
            gate = gated ? closed : 1f;
        }

        public void Process(float[] buffer)
        {
            for (int i = 0; i + 1 < buffer.Length; i += 2)
            {
                float a = buffer[i], b = buffer[i + 1];
                left[size - hop + filled] = a;
                right[size - hop + filled] = b;
                if (a != b)
                    unequal = size * 2;
                else if (unequal > 0)
                    unequal--;

                buffer[i] = outLeft[filled];
                // The effects after this one are twice as fast with two equal sides
                buffer[i + 1] = unequal > 0 ? outRight[filled] : outLeft[filled];

                if (++filled < hop) continue;
                filled = 0;
                Step();
            }
        }

        private void Step()
        {
            // One complex transform does both sides, the left as the real part and the right as the imaginary part
            float loud = 0f;
            for (int i = 0; i < size; i++)
            {
                int to = swap[i];
                real[to] = left[i] * window[i];
                imaginary[to] = right[i] * window[i];
                loud += left[i] * left[i] + right[i] * right[i];
            }
            Array.Copy(left, hop, left, 0, size - hop);
            Array.Copy(right, hop, right, 0, size - hop);
            Array.Copy(outLeft, hop, outLeft, 0, size - hop);
            Array.Copy(outRight, hop, outRight, 0, size - hop);
            Array.Clear(outLeft, size - hop, hop);
            Array.Clear(outRight, size - hop, hop);

            // A muted microphone says nothing about the noise
            if (loud > 1e-9f)
            {
                Transform();
                FindGains();
                for (int k = 0; k < size; k++)
                {
                    float gain = gains[k <= half ? k : size - k] / size;
                    real[k] *= gain;
                    imaginary[k] *= -gain;
                }
                for (int k = 1; k < size; k++)
                {
                    int to = swap[k];
                    if (to <= k) continue;
                    (real[k], real[to]) = (real[to], real[k]);
                    (imaginary[k], imaginary[to]) = (imaginary[to], imaginary[k]);
                }
                Transform();
                for (int i = 0; i < size; i++)
                {
                    outLeft[i] += real[i] * window[i];
                    outRight[i] -= imaginary[i] * window[i];
                }
            }

            if (gated)
                Gate();
        }

        private void FindGains()
        {
            power[0] = real[0] * real[0] + imaginary[0] * imaginary[0];
            for (int k = 1; k <= top; k++)
                power[k] = 0.5f * (real[k] * real[k] + imaginary[k] * imaginary[k] + real[size - k] * real[size - k] + imaginary[size - k] * imaginary[size - k]);

            bool first = hops == 0;
            bool renew = ++hops % lowestHops == 0;
            for (int k = 0; k <= top; k++)
            {
                float here = power[k] + 1e-12f;
                float around = 0.25f * power[Math.Max(k - 1, 0)] + 0.5f * here + 0.25f * power[Math.Min(k + 1, top)] + 1e-12f;
                if (first)
                    smooth[k] = lowest[k] = nextLowest[k] = noise[k] = around;

                // The quietest moment of the last second is the noise, and it is only learned while nothing stands out of it
                smooth[k] = 0.8f * smooth[k] + 0.2f * around;
                lowest[k] = Math.Min(lowest[k], smooth[k]);
                nextLowest[k] = Math.Min(nextLowest[k], smooth[k]);
                if (renew)
                {
                    lowest[k] = nextLowest[k];
                    nextLowest[k] = smooth[k];
                }
                speech[k] = 0.2f * speech[k] + (smooth[k] > 4.5f * lowest[k] ? 0.8f : 0f);
                float learn = 0.94f + 0.06f * speech[k];
                noise[k] = learn * noise[k] + (1f - learn) * here;

                float ratio = Math.Min(here / noise[k], 1000f);
                float before = clean[k] / noise[k];
                float prior = Math.Max(0.92f * before + 0.08f * Math.Max(ratio - 1f, 0f), 0.003f);
                float wiener = prior / (1f + prior);
                float v = wiener * ratio;
                // Without noise around there is nothing to weigh up
                float gain = wiener;
                if (v < 8f)
                {
                    float present = 1f / (1f + 0.3f * (1f + prior) * Exp(-v));
                    gain = Math.Min(Exp(present * (Log(wiener) + 0.5f * Integral(v)) + (1f - present) * floorLog), 1f);
                }

                clean[k] = gain * gain * here;
                gains[k] = Math.Max(gain, floor);
            }
        }

        // The exponential integral, close enough for a gain
        private static float Integral(float v)
        {
            if (v < 0.1f) return -1.003f * Log(v + 1e-10f) - 0.6f;
            if (v < 1f) return -0.6705f * Log(v) + 0.166f;
            return Exp(-1.1973f * v - 0.5987f);
        }

        // Within a quarter of a decibel, which a gain has to spare, and ten times as fast
        private static unsafe float Exp(float x)
        {
            int bits = (int)(12102203f * Math.Max(x, -80f)) + 1064866805;
            return *(float*)&bits;
        }

        private static unsafe float Log(float x) => (*(int*)&x - 1064866805) * 8.262958e-8f;

        private void Gate()
        {
            float level = 0f, hiss = 0f;
            for (int i = 0; i < hop; i++)
            {
                float sample = (outLeft[i] + outRight[i]) * 0.5f;
                pitch.Add(sample);
                level += sample * sample;
                hiss += (sample - last) * (sample - last);
                last = sample;
            }
            level = (float)Math.Sqrt(level / hop);
            hiss = (float)Math.Sqrt(hiss / hop);
            pitch.Find();

            float center = hiss / (level + 1e-9f) * Rate / 6.28f;
            voiceLevel = Math.Max(voiceLevel * 0.9998f, Quietest);
            bool voiced = center < 2600f && (pitch.Strength > 0.6f && level > voiceLevel * 0.06f || holding > 0 && pitch.Strength > 0.45f && level > voiceLevel * 0.1f);
            if (voiced && level > voiceLevel)
                voiceLevel += (level - voiceLevel) * 0.2f;

            // Letters like S have no pitch. They are louder than breathing and longer than a key
            loudHops = level > voiceLevel * 0.2f && center > 3000f ? loudHops + 1 : 0;
            if (voiced || loudHops >= letterHops)
                holding = holdHops;
            else if (holding > 0)
                holding--;

            float from = gate;
            float goal = holding > 0 ? 1f : closed;
            gate = goal + (gate - goal) * (goal > gate ? attack : release);
            float step = (gate - from) / hop;
            for (int i = 0; i < hop; i++)
            {
                from += step;
                outLeft[i] *= from;
                outRight[i] *= from;
            }
        }

        private unsafe void Transform()
        {
            fixed (float* re = real, im = imaginary, c = cos, s = sin)
            {
                for (int a = 0; a < size; a += 2)
                {
                    float x = re[a + 1], y = im[a + 1];
                    re[a + 1] = re[a] - x;
                    im[a + 1] = im[a] - y;
                    re[a] += x;
                    im[a] += y;
                }
                for (int a = 0; a < size; a += 4)
                {
                    float x = re[a + 2], y = im[a + 2], z = im[a + 3], w = -re[a + 3];
                    re[a + 2] = re[a] - x;
                    im[a + 2] = im[a] - y;
                    re[a] += x;
                    im[a] += y;
                    re[a + 3] = re[a + 1] - z;
                    im[a + 3] = im[a + 1] - w;
                    re[a + 1] += z;
                    im[a + 1] += w;
                }

                // The Mono of the game turns this vector type into SSE
                float* turnC = stackalloc float[half], turnS = stackalloc float[half];
                for (int length = 4, turn = size / 8; length < size; length *= 2, turn /= 2)
                {
                    for (int j = 0; j < length; j++)
                    {
                        turnC[j] = c[j * turn];
                        turnS[j] = s[j * turn];
                    }
                    for (int a = 0; a < size; a += length * 2)
                        for (int j = 0; j < length; j += 4)
                        {
                            Vector4* topRe = (Vector4*)(re + a + j), topIm = (Vector4*)(im + a + j);
                            Vector4* lowRe = (Vector4*)(re + a + j + length), lowIm = (Vector4*)(im + a + j + length);
                            Vector4 cosine = *(Vector4*)(turnC + j), sine = *(Vector4*)(turnS + j);
                            Vector4 x = *lowRe * cosine + *lowIm * sine, y = *lowIm * cosine - *lowRe * sine;
                            Vector4 oldRe = *topRe, oldIm = *topIm;
                            *lowRe = oldRe - x;
                            *lowIm = oldIm - y;
                            *topRe = oldRe + x;
                            *topIm = oldIm + y;
                        }
                }
            }
        }
    }
}
