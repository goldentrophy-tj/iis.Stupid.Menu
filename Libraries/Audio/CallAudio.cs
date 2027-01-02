/*
 * ii's Stupid Menu  Libraries/Audio/CallAudio.cs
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

using iiMenu.Core;
using iiMenu.Libraries.Networking;
using iiMenu.Patches.Voice;
using Photon.Voice;
using Photon.Voice.Unity;
using POpusCodec;
using POpusCodec.Enums;
using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using Microphone = UnityEngine.Microphone;

namespace iiMenu.Libraries.Audio
{
    /// <summary>The sound of friend calls. Nothing in here exists or touches the microphone outside of an answered call.</summary>
    public static class CallAudio
    {
        private const int Bitrate = 16000;
        public const int Places = 8;

        public static volatile float Volume = 1f;

        private static readonly CallVoice[] voices = new CallVoice[Places];
        private static Worker worker;
        private static Voices ownVoices;
        private static AudioClip microphone;
        private static float[] chunk;
        private static int cursor;
        private static RecorderTap tap;
        private static LocalVoice tapped;

        public static CallVoice AddVoice(int place)
        {
            GameObject holder = new GameObject("iiMenu_CallVoice");
            UnityEngine.Object.DontDestroyOnLoad(holder);
            holder.AddComponent<AudioSource>();
            return voices[place] = holder.AddComponent<CallVoice>();
        }

        public static void RemoveVoice(int place, CallVoice voice)
        {
            if (voices[place] == voice)
                voices[place] = null;
            if (voice != null)
                UnityEngine.Object.Destroy(voice.gameObject);
        }

        /// <summary>Called by the socket with what the server sent, which is from the person in the place it says.</summary>
        public static void Receive(byte[] packet, int count)
        {
            if (count > CallFrame.Header && packet[1] < Places)
                voices[packet[1]]?.Hear(packet, count);
        }

        /// <summary>Starts or keeps sending the microphone. Returns false when the game or the menu has it muted.</summary>
        public static bool Listen(bool muted)
        {
            Recorder recorder = ManagerRegistry.NetworkSystem.LocalRecorder;
            bool open = recorder == null || recorder.TransmitEnabled;
            open &= !iiMenu.Modules.Manager.GetIndex("Mute Microphone").enabled;
            muted |= !open;

            worker ??= new Worker();

            // The legacy microphone belongs to the game, which cannot share it. What it sends to the lobby is used instead
            if (!VoiceRecorder.enabled && (ManagerRegistry.NetworkSystem.InRoom || recorder?.InputSource != null))
            {
                ReleaseVoices(recorder);
                Tap(recorder?.voice, muted);
                return open;
            }

            Tap(null, false);
            if (Voices.Instance == null)
                ownVoices = Voices.Get();
            if (Voices.Instance == ownVoices && recorder?.InputSource != ownVoices)
                ownVoices.DropUnread();
            ReadMicrophone(muted);
            return open;
        }

        public static void Stop()
        {
            if (worker == null)
                return;

            worker.Stop();
            worker = null;
            Tap(null, false);
            ReleaseVoices(ManagerRegistry.NetworkSystem.LocalRecorder);
            microphone = null;
            chunk = null;
        }

        private static void ReleaseVoices(Recorder recorder)
        {
            // The game may be using it by now
            if (ownVoices != null && Voices.Instance == ownVoices && recorder?.InputSource != ownVoices)
                ownVoices.Dispose();
            ownVoices = null;
        }

        // Reads next to the game's own reading of the same recording, so the lobby hears the same as without a call
        private static void ReadMicrophone(bool muted)
        {
            AudioClip clip = Voices.Instance.microphoneClip;
            if (clip == null)
                return;

            string device = Voices.Instance.CurrentDevice;
            int position = Microphone.GetPosition(device);
            if (clip != microphone)
            {
                microphone = clip;
                cursor = position;
                chunk = new float[clip.frequency / 50 * clip.channels];
                return;
            }

            int frames = chunk.Length / clip.channels;
            for (int waiting = (position - cursor + clip.samples) % clip.samples; waiting >= frames; waiting -= frames)
            {
                clip.GetData(chunk, cursor);
                cursor = (cursor + frames) % clip.samples;
                if (muted)
                    Array.Clear(chunk, 0, chunk.Length);
                worker.Add(chunk, clip.channels, clip.frequency);
            }
        }

        private static void Tap(LocalVoice voice, bool muted)
        {
            if (tapped != voice)
            {
                if (tapped is LocalVoiceFramed<float> oldFloats)
                    lock (oldFloats.processors) oldFloats.processors.Remove(tap);
                else if (tapped is LocalVoiceFramed<short> oldShorts)
                    lock (oldShorts.processors) oldShorts.processors.Remove(tap);

                tapped = voice;
                tap = voice == null ? null : new RecorderTap(worker, voice.Info);
                if (voice is LocalVoiceFramed<float> floats)
                    floats.AddPostProcessor(tap);
                else if (voice is LocalVoiceFramed<short> shorts)
                    shorts.AddPostProcessor(tap);
            }

            if (tap != null)
                tap.muted = muted;
        }

        private sealed class RecorderTap : IProcessor<float>, IProcessor<short>
        {
            private readonly Worker worker;
            private readonly int channels, rate;
            private float[] copy = new float[0];
            public volatile bool muted;

            public RecorderTap(Worker worker, VoiceInfo info)
            {
                this.worker = worker;
                channels = Math.Max(1, info.Channels);
                rate = info.SamplingRate;
            }

            public float[] Process(float[] buf)
            {
                if (!muted)
                    worker.Add(buf, channels, rate);
                return buf;
            }

            public short[] Process(short[] buf)
            {
                if (muted)
                    return buf;
                if (copy.Length != buf.Length)
                    copy = new float[buf.Length];
                for (int i = 0; i < buf.Length; i++)
                    copy[i] = buf[i] / 32768f;
                worker.Add(copy, channels, rate);
                return buf;
            }

            public void Dispose() { }
        }

        /// <summary>Finds the voice in the microphone, compresses it and hands it to the socket, all on its own thread.</summary>
        private sealed class Worker
        {
            private readonly CallCapture capture = new CallCapture();
            private readonly AutoResetEvent ready = new AutoResetEvent(false);
            private volatile bool running = true;

            public Worker() =>
                new Thread(Run) { IsBackground = true, Name = "iiMenu calls" }.Start();

            public void Add(float[] samples, int channels, int rate)
            {
                if (capture.Add(samples, channels, rate))
                    ready.Set();
            }

            public void Stop()
            {
                running = false;
                ready.Set();
            }

            private void Run()
            {
                try
                {
                    CallGate gate = new CallGate();
                    float[] frame = new float[CallFrame.Samples], before = new float[CallFrame.Samples];
                    byte[] pair = new byte[CallFrame.MaxSize - CallFrame.Header];
                    bool talking = false;
                    ushort sequence = 0;
                    int paired = 0;
                    byte loudest = 0;

                    using OpusEncoder encoder = new OpusEncoder(SamplingRate.Sampling16000, Channels.Mono, Bitrate, OpusApplicationType.Voip, Delay.Delay40ms)
                    {
                        UseInbandFEC = false,
                        PacketLossPercentage = 0
                    };

                    void Flush(byte kind)
                    {
                        if (paired > 0)
                            Friends.FriendWebSocket.Instance?.SendAudio(kind, loudest, sequence++, new ArraySegment<byte>(pair, 0, paired));
                        paired = loudest = 0;
                    }

                    // Two frames go out together, because every message costs about as much as the audio in it
                    void Send(float[] samples, bool end)
                    {
                        ArraySegment<byte> opus = encoder.Encode(samples);
                        int both = CallFrame.Join(pair, paired, opus);
                        if (both == 0)
                        {
                            Flush(CallFrame.Talking);
                            if (opus.Count <= pair.Length)
                                Buffer.BlockCopy(opus.Array, opus.Offset, pair, 0, paired = opus.Count);
                        }
                        else
                            paired = both;

                        loudest = Math.Max(loudest, gate.Loudness);
                        if (both > 0 || end)
                            Flush(end ? CallFrame.LastOne : CallFrame.Talking);
                    }

                    while (running)
                    {
                        // Push to talk stops the legacy microphone without a last frame
                        if (!ready.WaitOne(500))
                        {
                            talking = false;
                            paired = 0;
                        }

                        while (running && capture.Take(frame))
                        {
                            bool speaking = gate.Speaking(frame);
                            // The start of a word is often too quiet to notice
                            if (speaking && !talking)
                                Send(before, false);
                            if (speaking || talking)
                                Send(frame, !speaking);

                            talking = speaking;
                            (frame, before) = (before, frame);
                        }
                    }
                }
                catch (Exception e) { Logs.LogError($"Call microphone stopped: {e.Message}"); }
            }
        }
    }

    /// <summary>Plays one person in the call.</summary>
    public class CallVoice : MonoBehaviour
    {
        private readonly CallBuffer buffer = new CallBuffer();
        private readonly byte[] packet = new byte[CallFrame.MaxSize];
        private readonly float[] samples = new float[CallFrame.LongestPlayed];
        private OpusDecoder<float> decoder;
        private AudioSource source;
        private int sampleCount, at;
        private float position, from, to;
        private volatile float step;
        private volatile bool talking;

        public bool Talking => talking;

        private void Awake()
        {
            decoder = new OpusDecoder<float>(SamplingRate.Sampling48000, Channels.Mono);
            source = GetComponent<AudioSource>();
            source.spatialBlend = 0f;
            source.priority = 0;
            source.loop = true;
            source.playOnAwake = false;
        }

        private void Update()
        {
            step = CallFrame.PlayRate / (float)AudioSettings.outputSampleRate;
            if (source.isPlaying)
                return;

            // A clip that was made before the audio restarted never plays again
            if (source.clip != null)
                Destroy(source.clip);
            source.clip = AudioClip.Create("Call", CallFrame.PlayRate, 1, CallFrame.PlayRate, false);
            source.Play();
        }

        private void OnDestroy()
        {
            lock (buffer)
            {
                decoder?.Dispose();
                decoder = null;
            }
            if (source != null && source.clip != null)
                Destroy(source.clip);
        }

        public void Hear(byte[] data, int count) =>
            buffer.Push(data, count);

        private void OnAudioFilterRead(float[] data, int channels)
        {
            lock (buffer)
            {
                if (decoder == null)
                    return;

                for (int i = 0; i + channels <= data.Length; i += channels)
                {
                    for (position += step; position >= 1f; position--)
                    {
                        from = to;
                        to = Next();
                    }

                    float sample = Math.Max(-1f, Math.Min(1f, (from + (to - from) * position) * CallAudio.Volume));
                    for (int c = 0; c < channels; c++)
                        data[i + c] = sample;
                }
            }
        }

        private float Next()
        {
            if (at >= sampleCount)
                Decode();
            return samples[at++];
        }

        private unsafe void Decode()
        {
            int length = buffer.Pop(packet), decoded = 0;
            talking = length != CallBuffer.Nothing;
            if (talking)
            {
                // The decoder itself would play one packet behind
                try
                {
                    fixed (byte* opus = packet)
                        decoded = Wrapper.opus_decode_float(decoder._handle, length == CallBuffer.Lost ? IntPtr.Zero : (IntPtr)opus, Math.Max(length, 0), samples, samples.Length, 0);
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }

            at = 0;
            sampleCount = decoded;
            if (decoded > 0)
                return;
            sampleCount = CallFrame.PlayRate / 25 / CallBuffer.PollsPerFrame;
            Array.Clear(samples, 0, sampleCount);
        }
    }
}
