/*
 * ii's Stupid Menu  Libraries/Audio/CallFrames.cs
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

namespace iiMenu.Libraries.Audio
{
    /// <summary>What a frame of call audio looks like: kind, place in the call (how loud it is on the way to the server), sequence (2 bytes), Opus.</summary>
    public static class CallFrame
    {
        public const int Rate = 16000, Samples = Rate / 25, Header = 4, MaxSize = 300;
        // Opus turns the 16000 Hz into this on its own, which sounds better than stretching it afterwards
        public const int PlayRate = 48000, LongestPlayed = PlayRate / 25 * 2;
        public const byte Talking = 1, LastOne = 2;

        public static int Write(byte[] packet, byte kind, byte loudness, ushort sequence, ArraySegment<byte> opus)
        {
            packet[0] = kind;
            packet[1] = loudness;
            packet[2] = (byte)sequence;
            packet[3] = (byte)(sequence >> 8);
            Buffer.BlockCopy(opus.Array, opus.Offset, packet, Header, opus.Count);
            return Header + opus.Count;
        }

        /// <summary>Makes one Opus packet out of the one in the buffer and the one after it. Returns its length, or 0 when they do not fit together.</summary>
        public static int Join(byte[] first, int length, ArraySegment<byte> second)
        {
            // Both start with the same byte, whose lowest bits say how many there are. Two of them need the length of the first
            int size = length + second.Count;
            if (length < 2 || second.Count < 2 || length - 1 > 251 || size > first.Length || first[0] != second.Array[second.Offset])
                return 0;

            Buffer.BlockCopy(first, 1, first, 2, length - 1);
            first[0] |= 2;
            first[1] = (byte)(length - 1);
            Buffer.BlockCopy(second.Array, second.Offset + 1, first, length + 1, second.Count - 1);
            return size;
        }
    }

    /// <summary>Puts the frames of one person back in order and holds back just enough of them to survive a bad connection.</summary>
    public sealed class CallBuffer
    {
        public const int Nothing = 0, Lost = -1;
        /// <summary>How often Pop is called for each 40 milliseconds while it has nothing. Everything held back is counted in these.</summary>
        public const int PollsPerFrame = 4;
        private const int Slots = 64, LeastHeld = PollsPerFrame, MostHeld = 5 * PollsPerFrame, Extra = 4 * PollsPerFrame, CalmFrames = 125;

        private readonly byte[][] frames = new byte[Slots][];
        private readonly int[] lengths = new int[Slots];
        private readonly bool[] last = new bool[Slots];
        private ushort next, newest;
        private bool started, playing, ended;
        private int held = LeastHeld, waited, calm, polls;

        public CallBuffer()
        {
            for (int i = 0; i < Slots; i++)
                frames[i] = new byte[CallFrame.MaxSize];
        }

        private int Waiting => started ? (short)(newest - next) + 1 : 0;

        public void Push(byte[] packet, int count)
        {
            int length = count - CallFrame.Header;
            if (length <= 0 || count > CallFrame.MaxSize)
                return;

            ushort sequence = (ushort)(packet[2] | packet[3] << 8);
            lock (frames)
            {
                int ahead = (short)(sequence - next);
                if (!started || ahead >= Slots || ahead < -Slots)
                {
                    Array.Clear(lengths, 0, Slots);
                    started = true;
                    next = sequence;
                    newest = (ushort)(sequence - 1);
                }
                else if (ahead < 0)
                    return;
                // The server leaves people out while too many talk, which is not something to wait for
                else if (!playing && Waiting <= 0)
                    next = sequence;

                int slot = sequence % Slots;
                Buffer.BlockCopy(packet, CallFrame.Header, frames[slot], 0, length);
                lengths[slot] = length;
                last[slot] = packet[0] == CallFrame.LastOne;
                if (!last[slot])
                    polls = (packet[CallFrame.Header] & 3) == 0 ? PollsPerFrame : 2 * PollsPerFrame;
                if ((short)(sequence - newest) > 0)
                    newest = sequence;
            }
        }

        /// <summary>Copies the next frame and returns its length, Lost when it never came or Nothing when there is nothing to play yet.</summary>
        public int Pop(byte[] into)
        {
            lock (frames)
            {
                int waiting = Waiting;
                if (waiting <= 0)
                {
                    // Running out in the middle of talking means the connection needs more held back
                    if (playing && !ended)
                        held = Math.Min(held + PollsPerFrame, MostHeld);
                    playing = false;
                    waited = calm = 0;
                    return Nothing;
                }

                if (!playing)
                {
                    if (!last[newest % Slots] && waited++ < held)
                        return Nothing;
                    playing = true;
                }

                // A connection that was stuck sends everything at once. Only the newest part of it is played
                if (waiting * polls > held + Extra)
                    for (; waiting * polls > held + polls; waiting--)
                        lengths[next++ % Slots] = 0;

                int slot = next++ % Slots;
                int length = lengths[slot];
                lengths[slot] = 0;
                ended = length > 0 && last[slot];

                if (++calm >= CalmFrames)
                {
                    calm = 0;
                    held = Math.Max(held - PollsPerFrame, LeastHeld);
                }

                if (length == 0)
                    return Lost;
                Buffer.BlockCopy(frames[slot], 0, into, 0, length);
                return length;
            }
        }
    }

    /// <summary>Turns microphone samples into mono frames that another thread takes out.</summary>
    public sealed class CallCapture
    {
        private const int Frames = 16, Taps = 32;
        private readonly float[][] frames = new float[Frames][];
        private readonly float[] history = new float[Taps];
        private float[][] filters;
        private int first, ready, filled, phase, newest, filterRate, filterStep;

        public CallCapture()
        {
            for (int i = 0; i < Frames; i++)
                frames[i] = new float[CallFrame.Samples];
        }

        /// <summary>Returns true when a frame is ready.</summary>
        public bool Add(float[] samples, int channels, int rate)
        {
            lock (frames)
            {
                if (rate != filterRate)
                    MakeFilters(rate);

                for (int i = 0; i + channels <= samples.Length; i += channels)
                {
                    float sum = 0f;
                    for (int c = 0; c < channels; c++)
                        sum += samples[i + c];
                    newest = (newest + 1) % Taps;
                    history[newest] = sum / channels;

                    phase += CallFrame.Rate;
                    while (phase >= rate)
                    {
                        phase -= rate;
                        float[] filter = filters[phase / filterStep];
                        float sample = 0f;
                        for (int t = 0; t < Taps; t++)
                            sample += history[(newest - t + Taps) % Taps] * filter[t];

                        frames[(first + ready) % Frames][filled] = sample;
                        if (++filled < CallFrame.Samples)
                            continue;

                        filled = 0;
                        // The last one is always being written to, so the oldest is given up when nobody takes them
                        if (ready < Frames - 1) ready++;
                        else first = (first + 1) % Frames;
                    }
                }
                return ready > 0;
            }
        }

        // One set of weights for every place a new sample can have between two old ones. What 16000 Hz cannot hold would be heard as a wrong tone
        private void MakeFilters(int rate)
        {
            int step = rate;
            for (int rest = CallFrame.Rate; rest > 0;)
                (step, rest) = (rest, step % rest);

            filterRate = rate;
            filterStep = step;
            phase = 0;
            filters = new float[CallFrame.Rate / step][];
            double cutoff = rate > CallFrame.Rate ? 0.92 * CallFrame.Rate / rate : 1;
            for (int place = 0; place < filters.Length; place++)
            {
                double[] weights = new double[Taps];
                double total = 0;
                for (int t = 0; t < Taps; t++)
                {
                    double away = t - (Taps / 2 - 1) - place * step / (double)CallFrame.Rate, angle = Math.PI * away * cutoff;
                    weights[t] = (Math.Abs(angle) < 1e-9 ? 1 : Math.Sin(angle) / angle) * (0.5 + 0.5 * Math.Cos(Math.PI * away / (Taps / 2)));
                    total += weights[t];
                }
                filters[place] = Array.ConvertAll(weights, weight => (float)(weight / total));
            }
        }

        public bool Take(float[] into)
        {
            lock (frames)
            {
                if (ready == 0)
                    return false;
                Array.Copy(frames[first], into, into.Length);
                first = (first + 1) % Frames;
                ready--;
                return true;
            }
        }
    }

    /// <summary>Decides which frames have a voice in them, and keeps going for a moment after the last one.</summary>
    public sealed class CallGate
    {
        private const int TailFrames = 6, Parts = 4, HighestPitch = CallFrame.Rate / 400, LowestPitch = CallFrame.Rate / 70;
        private const float LowestLevel = 0.003f, HissLevel = 0.004f, VoicedAbove = 0.55f;
        private float noise = LowestLevel;
        private int tail;

        /// <summary>How loud the last frame was in decibels, from 1 to 100.</summary>
        public byte Loudness { get; private set; }

        public bool Speaking(float[] frame)
        {
            // A click is over within a part of the frame, and a voice is not
            float energy = 0f, quietest = float.MaxValue;
            int length = frame.Length / Parts;
            for (int part = 0; part < Parts; part++)
            {
                float sum = 0f;
                for (int i = part * length; i < (part + 1) * length; i++)
                    sum += frame[i] * frame[i];
                energy += sum;
                quietest = Math.Min(quietest, sum);
            }

            float level = (float)Math.Sqrt(energy / frame.Length), steady = (float)Math.Sqrt(quietest / length);
            Loudness = (byte)Math.Max(1, Math.Min(100, 100 + 20 * Math.Log10(level + 1e-6f)));

            bool above = level > Math.Max(noise * 2f, LowestLevel);
            bool voiced = above && Voiced(frame, energy);
            // A hum sounds like a voice that never stops, so it is learned too but much slower
            noise = level < noise ? level : Math.Min(Math.Max(noise, 0.001f) * (voiced ? 1.002f : 1.01f), level);

            if (voiced || steady > Math.Max(noise * 2.5f, tail > 0 ? LowestLevel : HissLevel))
                tail = TailFrames;
            else if (tail > 0)
                tail--;
            return tail > 0;
        }

        // A voice repeats itself at its pitch, which noise, keys and breathing do not
        private static bool Voiced(float[] frame, float energy)
        {
            for (int lag = HighestPitch; lag <= LowestPitch; lag++)
            {
                float same = 0f, first = 0f, second = 0f;
                for (int i = lag; i < frame.Length; i++)
                {
                    same += frame[i] * frame[i - lag];
                    first += frame[i] * frame[i];
                    second += frame[i - lag] * frame[i - lag];
                }
                if (same > VoicedAbove * (float)Math.Sqrt(first * second) && first > energy * 0.1f)
                    return true;
            }
            return false;
        }
    }
}
