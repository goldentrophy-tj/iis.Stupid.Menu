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
        CallFrame.Write(packet, kind, (ushort)sequence, new ArraySegment<byte>(Enumerable.Repeat((byte)sequence, length).ToArray()));
        return packet;
    }

    private static void Push(CallBuffer buffer, int sequence, byte kind = CallFrame.Talking) =>
        buffer.Push(Packet(sequence, kind), CallFrame.Header + 10);

    private static readonly byte[] into = new byte[CallFrame.MaxSize];

    // The sequence of what plays next, or -1 for lost and -2 for nothing yet
    private static int Pop(CallBuffer buffer) => buffer.Pop(into) switch
    {
        CallBuffer.Lost => -1,
        CallBuffer.Nothing => -2,
        _ => into[0]
    };

    private static void CheckBuffer()
    {
        CallBuffer buffer = new CallBuffer();
        Check(Pop(buffer) == -2, "empty");
        Push(buffer, 65535);
        Check(Pop(buffer) == -2, "one frame is held back");
        Push(buffer, 0);
        Push(buffer, 1);
        Check(Pop(buffer) == 255 && Pop(buffer) == 0 && Pop(buffer) == 1, "order over the wrap");

        buffer = new CallBuffer();
        foreach (int sequence in new[] { 10, 12, 11, 14 }) Push(buffer, sequence);
        Check(Pop(buffer) == 10 && Pop(buffer) == 11 && Pop(buffer) == 12, "out of order");
        Check(Pop(buffer) == -1 && Pop(buffer) == 14, "lost");
        Push(buffer, 13);
        Push(buffer, 15, CallFrame.LastOne);
        Check(Pop(buffer) == 15, "late frames are dropped, and the last one of a sentence does not wait");

        buffer = new CallBuffer();
        Push(buffer, 5);
        int polls = 1;
        while (Pop(buffer) == -2) polls++;
        Check(polls <= 2 * CallBuffer.PollsPerFrame, "a single frame plays after a moment");

        // A burst after the connection was stuck
        buffer = new CallBuffer();
        for (int i = 0; i < 40; i++) Push(buffer, i);
        Check(Pop(buffer) >= 37, "old audio is skipped");
        for (int i = 40; i < 110; i++) { Push(buffer, i); Check(Pop(buffer) != -1, "nothing of the skipped audio comes back"); }

        // A sender that is a bit too fast, for ten minutes
        buffer = new CallBuffer();
        int sent = 0, played = -1;
        for (int i = 0; i < 15000; i++)
        {
            Push(buffer, sent++);
            if (i % 50 == 0) Push(buffer, sent++);
            if (buffer.Pop(into) > 0) played = into[0];
            Check(i < 10 || (byte)((sent - 1) - played) <= 9, "the delay does not grow");
        }

        Push(buffer, sent + 5000);
        Push(buffer, sent + 5001);
        Check(Pop(buffer) == (byte)(sent + 5000), "a restarted sender");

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
        foreach ((int rate, int channels) in new[] { (48000, 1), (48000, 2), (44100, 1), (24000, 1), (16000, 1) })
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

        CallCapture full = new CallCapture();
        for (int i = 0; i < 1000; i++) full.Add(new float[960], 1, 48000);
        int left = 0;
        while (full.Take(new float[CallFrame.Samples])) left++;
        Check(left == 15, "frames nobody takes do not pile up");
    }

    private static float[] Tone(float volume, Random random) =>
        Enumerable.Range(0, CallFrame.Samples).Select(i => volume * (float)(random.NextDouble() * 2 - 1)).ToArray();

    private static void CheckGate()
    {
        Random random = new Random(2);
        CallGate gate = new CallGate();
        Check(!Enumerable.Range(0, 250).Any(i => gate.Speaking(new float[CallFrame.Samples])), "silence");
        int noisy = Enumerable.Range(0, 1000).Count(i => gate.Speaking(Tone(0.006f, random)));
        Check(noisy < 900, $"a noisy room is learned, {noisy} sent");
        Check(!gate.Speaking(Tone(0.006f, random)), "a noisy room");
        Check(Enumerable.Range(0, 1500).All(i => gate.Speaking(Tone(0.1f, random))), "a minute of talking is never cut");
        int tail = 0;
        while (gate.Speaking(Tone(0.002f, random))) tail++;
        Check(tail > 5 && tail < 12, $"tail {tail}");
    }

    private static void CheckOpus(string library)
    {
        NativeLibrary.SetDllImportResolver(typeof(OpusEncoder).Assembly, (name, assembly, path) => NativeLibrary.Load(library));

        using OpusEncoder encoder = new OpusEncoder(SamplingRate.Sampling24000, Channels.Mono, 24000, OpusApplicationType.Voip, Delay.Delay40ms) { UseInbandFEC = false, PacketLossPercentage = 0 };
        using OpusDecoder<float> decoder = new OpusDecoder<float>(SamplingRate.Sampling24000, Channels.Mono);
        Check(encoder.FrameSizePerChannel == CallFrame.Samples, "frame size");

        CallBuffer buffer = new CallBuffer();
        byte[] packet = new byte[CallFrame.MaxSize], play = new byte[CallFrame.MaxSize], other = new byte[CallFrame.MaxSize];
        List<float> heard = new List<float>();
        int bytes = 0, largest = 0, lost = 0;
        for (int i = 0; i < 500; i++)
        {
            float[] voice = new float[CallFrame.Samples];
            for (int s = 0; s < voice.Length; s++)
            {
                double time = (i * voice.Length + s) / (double)CallFrame.Rate;
                voice[s] = (float)(Enumerable.Range(1, 8).Sum(h => Math.Sin(2 * Math.PI * 150 * h * time) / h) * 0.12 * (1 + Math.Sin(2 * Math.PI * 3 * time)));
            }
            ArraySegment<byte> opus = encoder.Encode(voice);
            int count = CallFrame.Write(packet, CallFrame.Talking, (ushort)i, opus);
            bytes += count;
            largest = Math.Max(largest, count);
            if (i % 25 != 20) buffer.Push(packet, count);

            int length = buffer.Pop(play);
            if (length == CallBuffer.Nothing) continue;
            if (length == CallBuffer.Lost) lost++;
            FrameBuffer frame = length == CallBuffer.Lost ? default : new FrameBuffer(play, 0, length, default, null);
            heard.AddRange(decoder.DecodePacket(ref frame));
            (play, other) = (other, play);
        }

        double level = Math.Sqrt(heard.Average(s => (double)s * s));
        Console.WriteLine($"Opus: {bytes / 500} bytes a frame with the header, {largest} at most, {bytes / 20.0 / 1000:0.0} KB/s, {lost} lost, level {level:0.000}");
        Check(largest <= CallFrame.MaxSize && bytes / 500 < 160, "size");
        Check(lost > 10 && Math.Abs(heard.Count / (double)CallFrame.Samples - 498) < 6, $"length {heard.Count / CallFrame.Samples}");
        Check(level > 0.1 && level < 0.3 && heard.All(s => Math.Abs(s) < 1.5f), "level");

        // Broken Opus from someone else may throw, which the menu catches, but never more than that
        Random random = new Random(3);
        for (int i = 0; i < 20000; i++)
        {
            byte[] junk = new byte[random.Next(1, CallFrame.MaxSize - CallFrame.Header)];
            random.NextBytes(junk);
            FrameBuffer frame = new FrameBuffer(junk, 0, junk.Length, default, null);
            try { Check(decoder.DecodePacket(ref frame).Length <= 5760, "junk"); }
            catch (OpusException) { }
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
