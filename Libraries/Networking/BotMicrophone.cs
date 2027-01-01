/*
 * ii's Stupid Menu  Libraries/Networking/BotMicrophone.cs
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

using System.Collections.Generic;
using System.Linq;
using iiMenu.Core;
using iiMenu.Libraries.Audio;
using UnityEngine;

namespace iiMenu.Libraries.Networking
{
    /// <summary>Collects what the photon bots should say as mono 16 bit audio: your voice, your soundboard or both.</summary>
    public sealed class BotMicrophone
    {
        /// <summary>True when soundboard sounds come out of the bots instead of out of you.</summary>
        public static bool TakesSoundboard =>
            ExternalPhotonBots.Enabled && ExternalPhotonBots.PlaySoundboard || PhotonBots.Enabled && PhotonBots.PlaySoundboard;

        private readonly string name;
        private readonly List<byte> pending = new List<byte>();
        private int rate;
        private bool copyVoice;
        private float phase, sum;
        private int summed;
        private bool detectVoice;
        private float threshold;
        private int holdMs, holdSamples;

        public BotMicrophone(string name) => this.name = name;

        /// <summary>Starts or keeps listening and returns the audio since the last call, or null when there is too little.</summary>
        public byte[] Listen(int sampleRate, bool voice)
        {
            var recorder = ManagerRegistry.NetworkSystem.VoiceConnection?.PrimaryRecorder;
            lock (pending)
            {
                copyVoice = voice;
                detectVoice = recorder != null && recorder.VoiceDetection;
                if (detectVoice)
                {
                    threshold = recorder.VoiceDetectionThreshold;
                    holdMs = recorder.VoiceDetectionDelayMs;
                }
                if (rate != sampleRate) pending.Clear();
                rate = sampleRate;
                Voices.OutputProcessors[name] = Tap;

                if (pending.Count < 640) return null;
                byte[] chunk = pending.ToArray();
                pending.Clear();
                return chunk;
            }
        }

        public void Stop()
        {
            Voices.OutputProcessors.Remove(name);
            lock (pending) pending.Clear();
        }

        private void Tap(float[] mix, float[] botsOnly)
        {
            Voices voices = Voices.Get();
            int channels = Mathf.Max(1, voices.Channels);
            float step = voices.OutputRate / (float)rate;

            lock (pending)
            {
                if (pending.Count > rate * 2)
                    pending.Clear();

                bool speaking = copyVoice && (!detectVoice || Speaking(mix, voices.OutputRate * channels));
                if (!speaking && !voices.AudioClips.Any(clip => clip.BotsOnly) && botsOnly.All(sample => sample == 0f))
                    return;

                for (int i = 0; i + channels <= mix.Length; i += channels)
                {
                    for (int c = 0; c < channels; c++)
                        sum += botsOnly[i + c] + (speaking ? mix[i + c] : 0f);
                    summed += channels;

                    phase += 1f;
                    if (phase < step) continue;
                    phase -= step;

                    short pcm = (short)(Mathf.Clamp(sum / summed, -1f, 1f) * 32767f);
                    sum = 0f;
                    summed = 0;
                    pending.Add((byte)pcm);
                    pending.Add((byte)(pcm >> 8));
                }
            }
        }

        // Works like the game's own voice detector, which only runs on what you send
        private bool Speaking(float[] mix, int samplesPerSecond)
        {
            foreach (float sample in mix)
            {
                if (sample > threshold)
                    holdSamples = (int)(samplesPerSecond * (long)holdMs / 1000);
                else if (holdSamples > 0)
                    holdSamples--;
            }
            return holdSamples > 0;
        }
    }
}
