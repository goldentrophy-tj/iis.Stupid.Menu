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
    /// <summary>What a frame of call audio looks like: kind, place in the call, sequence (2 bytes), Opus.</summary>
    public static class CallFrame
    {
        public const int Rate = 24000, Samples = Rate / 25, Header = 4, MaxSize = 400;
        public const byte Talking = 1, LastOne = 2;

        public static int Write(byte[] packet, byte kind, ushort sequence, ArraySegment<byte> opus)
        {
            packet[0] = kind;
            packet[1] = 0;
            packet[2] = (byte)sequence;
            packet[3] = (byte)(sequence >> 8);
            Buffer.BlockCopy(opus.Array, opus.Offset, packet, Header, opus.Count);
            return Header + opus.Count;
        }
    }

    /// <summary>Puts the frames of one person back in order and holds back just enough of them to survive a bad connection.</summary>
    public sealed class CallBuffer
    {
        public const int Nothing = 0, Lost = -1;
        /// <summary>How often Pop is called for each frame while it has nothing.</summary>
        public const int PollsPerFrame = 4;
        private const int Slots = 64, LeastHeld = 2, MostHeld = 6, Extra = 3, CalmFrames = 250;

        private readonly byte[][] frames = new byte[Slots][];
        private readonly int[] lengths = new int[Slots];
        private readonly bool[] last = new bool[Slots];
        private ushort next, newest;
        private bool started, playing, ended;
        private int held = LeastHeld, waited, calm;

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

                int slot = sequence % Slots;
                Buffer.BlockCopy(packet, CallFrame.Header, frames[slot], 0, length);
                lengths[slot] = length;
                last[slot] = packet[0] == CallFrame.LastOne;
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
                        held = Math.Min(held + 1, MostHeld);
                    playing = false;
                    waited = calm = 0;
                    return Nothing;
                }

                if (!playing)
                {
                    if (waiting < held && !last[newest % Slots] && ++waited < held * PollsPerFrame)
                        return Nothing;
                    playing = true;
                }

                // A connection that was stuck sends everything at once. Only the newest part of it is played
                if (waiting > held + Extra)
                    for (; waiting > held; waiting--)
                        lengths[next++ % Slots] = 0;

                int slot = next++ % Slots;
                int length = lengths[slot];
                lengths[slot] = 0;
                ended = length > 0 && last[slot];

                if (++calm >= CalmFrames)
                {
                    calm = 0;
                    held = Math.Max(held - 1, LeastHeld);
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
        private const int Frames = 16;
        private readonly float[][] frames = new float[Frames][];
        private int first, ready, filled, phase, summed;
        private float sum;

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
                for (int i = 0; i + channels <= samples.Length; i += channels)
                {
                    for (int c = 0; c < channels; c++)
                        sum += samples[i + c];
                    summed += channels;

                    phase += CallFrame.Rate;
                    if (phase < rate)
                        continue;

                    float sample = sum / summed;
                    sum = 0f;
                    summed = 0;
                    for (; phase >= rate; phase -= rate)
                    {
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
        private const int TailFrames = 10;
        private const float LowestLevel = 0.003f, HighestLevel = 0.015f;
        private float noise = LowestLevel;
        private int tail;

        public bool Speaking(float[] frame)
        {
            float energy = 0f;
            foreach (float sample in frame)
                energy += sample * sample;
            float level = (float)Math.Sqrt(energy / frame.Length);

            noise = level < noise ? level : Math.Min(Math.Max(noise, 0.0001f) * 1.005f, level);
            if (level > Math.Min(Math.Max(noise * 3f, LowestLevel), HighestLevel))
                tail = TailFrames;
            else if (tail > 0)
                tail--;
            return tail > 0;
        }
    }
}
