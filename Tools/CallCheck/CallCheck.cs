/*
 * ii's Stupid Menu  Tools/CallCheck/CallCheck.cs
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

using iiMenu.Libraries.Audio;
using Photon.Voice;
using POpusCodec;
using POpusCodec.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

// Checks the audio of friend calls without the game or any sound:
// dotnet run --project Tools/CallCheck -- "<game>/Gorilla Tag_Data/Plugins/x86_64/opus_egpv.dll"
internal static class CallCheck
{
    private static int checks;

    private static void Check(bool ok, string what)
    {
        checks++;
        if (!ok) throw new Exception("Failed: " + what);
    }

    private static byte[] Packet(int sequence, byte kind = CallFrame.Talking, int length = 10)
    {
        byte[] packet = new byte[CallFrame.MaxSize];
        CallFrame.Write(packet, kind, 70, (ushort)sequence, new ArraySegment<byte>(Enumerable.Repeat((byte)sequence, length).Prepend((byte)0x50).ToArray()));
        return packet;
    }

    private static void Push(CallBuffer buffer, int sequence, byte kind = CallFrame.Talking) =>
        buffer.Push(Packet(sequence, kind), CallFrame.Header + 11);

    private static readonly byte[] into = new byte[CallFrame.MaxSize];

    // The sequence of what plays next, or -1 for lost and -2 for nothing yet
    private static int Pop(CallBuffer buffer) => buffer.Pop(into) switch
    {
        CallBuffer.Lost => -1,
        CallBuffer.Nothing => -2,
        _ => into[1]
    };

    private static int Start(CallBuffer buffer)
    {
        for (int i = 0; i < 10; i++)
        {
            int sequence = Pop(buffer);
            if (sequence != -2) return sequence;
        }
        return -2;
    }

    private static void CheckBuffer()
    {
        CallBuffer buffer = new CallBuffer();
        Check(Pop(buffer) == -2, "empty");
        Push(buffer, 65535);
        Check(Enumerable.Range(0, CallBuffer.PollsPerFrame).All(_ => Pop(buffer) == -2), "the first frame is held back");
        Push(buffer, 0);
        Push(buffer, 1);
        Check(Pop(buffer) == 255 && Pop(buffer) == 0 && Pop(buffer) == 1, "order over the wrap");

        buffer = new CallBuffer();
        foreach (int sequence in new[] { 10, 12, 11, 14 }) Push(buffer, sequence);
        Check(Start(buffer) == 10 && Pop(buffer) == 11 && Pop(buffer) == 12, "out of order");
        Check(Pop(buffer) == -1 && Pop(buffer) == 14, "lost");
        Push(buffer, 13);
        Push(buffer, 15, CallFrame.LastOne);
        Check(Pop(buffer) == 15, "late frames are dropped, and the last one of a sentence does not wait");

        buffer = new CallBuffer();
        Push(buffer, 5);
        Check(Start(buffer) == 5, "a single frame plays after a moment");
        Check(Pop(buffer) == -2, "nothing left");
        Push(buffer, 30);
        Check(Start(buffer) == 30, "what the server left out is not waited for");

        // A burst after the connection was stuck
        buffer = new CallBuffer();
        for (int i = 0; i < 40; i++) Push(buffer, i);
        Check(Start(buffer) >= 37, "old audio is skipped");
        for (int i = 40; i < 110; i++) { Push(buffer, i); Check(Pop(buffer) != -1, "nothing of the skipped audio comes back"); }

        // A sender that is a bit too fast, for ten minutes
        buffer = new CallBuffer();
        int sent = 0, played = -1;
        for (int i = 0; i < 15000; i++)
        {
            Push(buffer, sent++);
            if (i % 50 == 0) Push(buffer, sent++);
            if (buffer.Pop(into) > 0) played = into[1];
            Check(i < 10 || (byte)((sent - 1) - played) <= 9, "the delay does not grow");
        }

        Push(buffer, sent + 5000);
        Push(buffer, sent + 5001);
        Check(Pop(buffer) == (byte)(sent + 5000), "a restarted sender");

        // Without jitter two frames in one packet are 40 milliseconds away from running out, as much as one frame each
        foreach (int frames in new[] { 1, 2 })
        {
            buffer = new CallBuffer();
            byte[] packet = Packet(0);
            packet[CallFrame.Header] = (byte)(frames == 2 ? 0x52 : 0x50);
            int delay = 0, sequence = 0;
            for (int poll = 0, busy = 0; poll < 4000; poll++)
            {
                if (poll % (frames * CallBuffer.PollsPerFrame) == 0) { packet[2] = (byte)sequence; packet[3] = (byte)(sequence++ >> 8); buffer.Push(packet, 14); }
                if (busy-- > 0) continue;
                busy = 0;
                if (buffer.Pop(into) > 0) busy = frames * CallBuffer.PollsPerFrame - 1;
                else delay++;
            }
            Check(delay == CallBuffer.PollsPerFrame, $"{frames} frames a packet start after {delay} polls and never run out");
        }

        // Anything from the network, in random order
        Random random = new Random(1);
        for (int i = 0; i < 200000; i++)
        {
            byte[] packet = Packet(random.Next(65536), (byte)random.Next(256));
            buffer.Push(packet, random.Next(CallFrame.MaxSize + 1));
            buffer.Push(packet, 100000);
            Check(buffer.Pop(into) <= CallFrame.MaxSize - CallFrame.Header, "length");
        }

        byte[] steady = Packet(0);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) { steady[2] = (byte)i; steady[3] = (byte)(i >> 8); buffer.Push(steady, 14); buffer.Pop(into); }
        Check(GC.GetAllocatedBytesForCurrentThread() == before, "no garbage");
    }

    private static void CheckCapture()
    {
        foreach ((int rate, int channels) in new[] { (48000, 1), (48000, 2), (44100, 1), (24000, 1), (16000, 1), (16000, 2) })
        {
            CallCapture capture = new CallCapture();
            float[] frame = new float[CallFrame.Samples], chunk = new float[rate / 50 * channels];
            int taken = 0, crossings = 0, at = 0;
            float previous = 0f;
            for (int i = 0; i < 500; i++)
            {
                for (int s = 0; s < chunk.Length; s += channels, at++)
                    for (int c = 0; c < channels; c++)
                        chunk[s + c] = (float)Math.Sin(2 * Math.PI * 440 * at / rate) * 0.5f;
                capture.Add(chunk, channels, rate);
                while (capture.Take(frame))
                {
                    taken++;
                    foreach (float sample in frame)
                    {
                        if (previous <= 0f && sample > 0f) crossings++;
                        previous = sample;
                    }
                }
            }
            Check(Math.Abs(taken - 250) <= 1, $"{taken} frames from ten seconds at {rate}");
            Check(Math.Abs(crossings - 4400) < 30, $"pitch at {rate}: {crossings}");
        }

        // The same voice at another rate is the same, and what 16000 Hz cannot hold is gone instead of turning into another tone
        foreach ((int rate, int tone, double low, double high) in new[] { (48000, 3000, 0.97, 1.03), (44100, 3000, 0.97, 1.03), (24000, 3000, 0.97, 1.03), (16000, 3000, 0.99, 1.01), (48000, 11000, 0, 0.02), (44100, 11000, 0, 0.02), (24000, 11000, 0, 0.02) })
        {
            CallCapture capture = new CallCapture();
            capture.Add(Enumerable.Range(0, rate / 4).Select(i => (float)Math.Sin(2 * Math.PI * tone * (double)i / rate)).ToArray(), 1, rate);
            float[] frame = new float[CallFrame.Samples];
            capture.Take(frame);
            capture.Take(frame);
            double level = Level(frame) * Math.Sqrt(2), off = 0;
            for (int i = 1; i < frame.Length - 1; i++) off = Math.Max(off, Math.Abs(frame[i - 1] + frame[i + 1] - 2 * Math.Cos(2 * Math.PI * tone / CallFrame.Rate) * frame[i]));
            Check(level >= low && level <= high && (low == 0 || off < 0.02), $"{tone} Hz at {rate}: level {level:0.000}, {off:0.000} off");
        }

        CallCapture full = new CallCapture();
        for (int i = 0; i < 1000; i++) full.Add(new float[960], 1, 48000);
        int left = 0;
        while (full.Take(new float[CallFrame.Samples])) left++;
        Check(left == 15, "frames nobody takes do not pile up");
    }

    private static float[] Noise(float volume, Random random) =>
        Enumerable.Range(0, CallFrame.Samples).Select(i => volume * (float)(random.NextDouble() * 2 - 1)).ToArray();

    private static float[] Voice(float volume, int frame, int rate = CallFrame.Rate)
    {
        float[] voice = new float[rate / 25];
        for (int i = 0; i < voice.Length; i++)
        {
            double time = (frame * voice.Length + i) / (double)rate;
            voice[i] = (float)(Enumerable.Range(1, 8).Sum(h => Math.Sin(2 * Math.PI * 150 * h * time) / h) * volume * (1 + 0.8 * Math.Sin(2 * Math.PI * 3 * time)));
        }
        return voice;
    }

    private static void CheckGate()
    {
        Random random = new Random(2);
        CallGate gate = new CallGate();
        Check(!Enumerable.Range(0, 250).Any(i => gate.Speaking(new float[CallFrame.Samples])), "silence");
        Check(gate.Loudness == 1, "silence is not loud");
        int noisy = Enumerable.Range(0, 1000).Count(i => gate.Speaking(Noise(0.03f, random)));
        Check(noisy < 250, $"a noisy room is learned, {noisy} sent");
        Check(!gate.Speaking(Noise(0.03f, random)), "a noisy room");
        Check(Enumerable.Range(0, 1500).All(i => gate.Speaking(Voice(0.05f, i))), "a minute of talking is never cut");
        Check(gate.Loudness > 60 && gate.Loudness < 90, $"loudness {gate.Loudness}");
        int tail = 0;
        while (gate.Speaking(Noise(0.002f, random))) tail++;
        Check(tail > 3 && tail < 8, $"tail {tail}");

        for (int i = 0; i < 250; i++)
        {
            float[] click = Noise(0.001f, random);
            if (i % 4 == 0)
                for (int s = 0; s < 300; s++) click[200 + s] += (float)((random.NextDouble() * 2 - 1) * 0.3 * Math.Exp(-s / 40.0));
            Check(!gate.Speaking(click), "typing");
        }
        Check(gate.Speaking(Noise(0.05f, random)), "the start of a word that begins with a hiss");
        gate = new CallGate();
        Check(gate.Speaking(Voice(0.006f, 2)), "a quiet voice");
        float[] hum = Enumerable.Range(0, CallFrame.Samples).Select(i => 0.015f * (float)Math.Sin(2 * Math.PI * 125 * i / CallFrame.Rate)).ToArray();
        int humming = Enumerable.Range(0, 1500).Count(i => gate.Speaking(hum));
        Check(humming < 1200 && !gate.Speaking(hum), $"a hum is learned, {humming} sent");
    }

    [DllImport("opus_egpv")] private static extern IntPtr opus_decoder_create(int rate, int channels, out int error);
    [DllImport("opus_egpv")] private static extern int opus_decode_float(IntPtr decoder, byte[] data, int length, float[] pcm, int size, int fec);

    private static double Level(IEnumerable<float> samples) => Math.Sqrt(samples.Average(s => (double)s * s));

    private static void CheckOpus(string library)
    {
        foreach (System.Reflection.Assembly user in new[] { typeof(OpusEncoder).Assembly, typeof(CallCheck).Assembly })
            NativeLibrary.SetDllImportResolver(user, (name, assembly, path) => NativeLibrary.Load(library));

        using OpusEncoder encoder = new OpusEncoder(SamplingRate.Sampling16000, Channels.Mono, 16000, OpusApplicationType.Voip, Delay.Delay40ms) { UseInbandFEC = false, PacketLossPercentage = 0 };
        IntPtr decoder = opus_decoder_create(CallFrame.PlayRate, 1, out _);
        using OpusDecoder<float> firstMenus = new OpusDecoder<float>(SamplingRate.Sampling24000, Channels.Mono);
        Check(encoder.FrameSizePerChannel == CallFrame.Samples, "frame size");

        // The same as in the game: two frames in every packet, some of which are lost
        byte[] pair = new byte[CallFrame.MaxSize - CallFrame.Header];
        float[] pcm = new float[CallFrame.LongestPlayed];
        List<float> heard = new List<float>(), heardByFirst = new List<float>();
        int bytes = 0, largest = 0;
        for (int i = 0; i < 250; i++)
        {
            ArraySegment<byte> opus = encoder.Encode(Voice(0.12f, i * 2));
            int first = opus.Count;
            opus.CopyTo(pair, 0);
            opus = encoder.Encode(Voice(0.12f, i * 2 + 1));
            int count = CallFrame.Join(pair, first, opus);
            Check(count == first + opus.Count, "two frames in one packet");
            bytes += count + CallFrame.Header;
            largest = Math.Max(largest, count + CallFrame.Header);

            bool lost = i % 25 == 20;
            Check(opus_decode_float(decoder, lost ? null : pair, lost ? 0 : count, pcm, pcm.Length, 0) == pcm.Length, "length");
            if (!lost) heard.AddRange(pcm);

            FrameBuffer frame = new FrameBuffer(pair.ToArray(), 0, count, default, null);
            heardByFirst.AddRange(firstMenus.DecodePacket(ref frame));
        }

        Console.WriteLine($"Opus: {bytes / 250} bytes a packet with the header, {largest} at most, {bytes / 20.0 / 1000:0.0} KB/s, level {Level(heard):0.000}");
        Check(largest <= 230 && bytes / 250 < 190, "size");
        double spoken = Level(Enumerable.Range(0, 500).SelectMany(i => Voice(0.12f, i)));
        Check(Math.Abs(Level(heard) / spoken - 1) < 0.1 && heard.All(s => Math.Abs(s) < 1.5f), "level");
        Check(Math.Abs(Level(heardByFirst) / spoken - 1) < 0.1 && heardByFirst.Count == 249 * 1920, "the first menus with calls hear it too");

        using OpusEncoder firstEncoder = new OpusEncoder(SamplingRate.Sampling24000, Channels.Mono, 24000, OpusApplicationType.Voip, Delay.Delay40ms) { UseInbandFEC = false, PacketLossPercentage = 0 };
        IntPtr fresh = opus_decoder_create(CallFrame.PlayRate, 1, out _);
        heard.Clear();
        for (int i = 0; i < 100; i++)
        {
            ArraySegment<byte> opus = firstEncoder.Encode(Voice(0.12f, i, 24000));
            Check(opus.Count + CallFrame.Header <= CallFrame.MaxSize && opus_decode_float(fresh, opus.ToArray(), opus.Count, pcm, pcm.Length, 0) == CallFrame.PlayRate / 25, "a packet of the first menus");
            heard.AddRange(pcm.Take(CallFrame.PlayRate / 25));
        }
        Check(Math.Abs(Level(heard) / spoken - 1) < 0.1, "the first menus are heard");

        // The loudest noise still fits
        Random random = new Random(3);
        for (int i = 0; i < 200; i++)
        {
            ArraySegment<byte> opus = encoder.Encode(Noise(1f, random));
            Check(opus.Count * 2 <= pair.Length, $"{opus.Count} bytes of noise");
        }

        // Different kinds of packets, and sizes that do not fit, are never put together
        byte[] other = { 0x50, 1, 2 };
        pair[0] = 0x48;
        Check(CallFrame.Join(pair, 3, other) == 0 && CallFrame.Join(pair, 0, other) == 0 && CallFrame.Join(pair, 3, new byte[1]) == 0, "different packets");
        pair[0] = 0x50;
        Check(CallFrame.Join(pair, 290, other) == 0 && CallFrame.Join(pair, 200, Enumerable.Repeat((byte)0x50, 150).ToArray()) == 0, "too big");

        // Broken Opus from someone else is refused and never writes past the end
        for (int i = 0; i < 20000; i++)
        {
            byte[] junk = new byte[random.Next(1, CallFrame.MaxSize - CallFrame.Header)];
            random.NextBytes(junk);
            Check(opus_decode_float(fresh, junk, junk.Length, pcm, pcm.Length, 0) <= pcm.Length, "junk");
        }
    }

    private static void Main(string[] args)
    {
        CheckBuffer();
        CheckCapture();
        CheckGate();
        if (args.Length > 0) CheckOpus(args[0]);
        Console.WriteLine($"Call audio: {checks} checks passed{(args.Length > 0 ? "" : ", without Opus")}");
    }
}
