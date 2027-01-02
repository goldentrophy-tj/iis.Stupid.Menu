/*
 * ii's Stupid Menu  Modules/Categories/Sound/Microphone.cs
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

using iiMenu.Modules.Classes.Sound;
using GorillaExtensions;
using Photon.Voice;
using Photon.Voice.Unity;
using Photon.Voice.Unity.UtilityScripts;
using HarmonyLib;
using POpusCodec.Enums;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Modules.Classes;
using iiMenu.Patches.Voice;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static iiMenu.Extensions.Players;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Libraries.Audio.Transcription;
using static iiMenu.Modules.Classes.GunLibrary;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Categories.Sound
{
    public static class Microphone
    {
        public static void SelfMute() => References.LocalRig.voiceAudio.mute = true;
        public static void DisableSelfMute() => References.LocalRig.voiceAudio.mute = false;
        public static void FixMicrophone()
        {
            if (!Networking.InRoom)
                return;
            if (VoiceRecorder.enabled)
            {
                if (Audio.activeSounds != null)
                {
                    var keys = new HashSet<string>(Audio.activeSounds.Keys);

                    foreach (var row in Manager.modules.Values)
                    {
                        foreach (var button in row)
                        {
                            if (keys.Contains(button.name))
                                button.SetEnabled(false);
                        }
                    }

                    Audio.activeSounds.Clear();
                }
                Voices.Get().StopAudioClips();
            }
            else
            {
            }
            ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.SourceType = Recorder.InputSourceType.Microphone;
            ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.AudioClip = null;
            ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.RestartRecording(true);
            ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.DebugEchoMode = false;
        }
        public static void SetMicrophoneQuality(int bitrate, int samplingRate)
        {
            if (!Networking.InRoom)
                return;

            if (!ManagerRegistry.NetworkSystem.LocalRecorder)
                return;

            Recorder mic = ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder;

            if (samplingRate != 16000 && samplingRate != 24000)
                samplingRate = 16000;

            if (mic.SamplingRate == (SamplingRate)samplingRate && mic.Bitrate == bitrate)
                return;

            mic.SamplingRate = (SamplingRate)samplingRate;
            mic.Bitrate = bitrate;

            if (mic.IsRecording)
                Coroutines.instance.StartCoroutine(DelayReloadMicrophone());
        }
        public static void SetLowQualityMicrophone(bool on)
        {
            if (!on)
            {
                Voices.Get().PostProcessors.Remove("LowQuality");
                return;
            }

            if (!VoiceRecorder.enabled)
            {
                Notifications.SendFormat("red", "ERROR", "Low Quality Microphone does not work with the Legacy Microphone system.", 4000);
                Manager.GetIndex("Low Quality Microphone").SetEnabled(false);
                return;
            }

            BadMp3 encoder = new BadMp3(Voices.Get().OutputRate);
            Voices.Get().PostProcessors["LowQuality"] = buffer => encoder.Process(buffer, Voices.Get().Channels);
            SetMicrophoneQuality(20000, 16000);
        }
        public static void SetStandaloneMicrophone(bool on)
        {
            if (!on)
            {
                Voices.Get().PostProcessors.Remove("Standalone");
                return;
            }

            if (!VoiceRecorder.enabled)
            {
                Notifications.SendFormat("red", "ERROR", "Standalone Microphone does not work with the Legacy Microphone system.", 4000);
                Manager.GetIndex("Standalone Microphone").SetEnabled(false);
                return;
            }

            StandaloneMic[] sides = { new StandaloneMic(Voices.Get().OutputRate), null };
            Voices.Get().PostProcessors["Standalone"] = buffer =>
            {
                // Most microphones are mono, so the right side is only worked out once it is different
                if (sides[1] == null && !SameSides(buffer))
                    sides[1] = sides[0].Copy();

                for (int i = 0; i + 1 < buffer.Length; i += 2)
                {
                    float left = sides[0].Process(buffer[i]);
                    buffer[i + 1] = sides[1] == null ? left : sides[1].Process(buffer[i + 1]);
                    buffer[i] = left;
                }
            };
        }
        public static readonly string[] NoiseRemovalNames = { "Light", "Strong" };
        private static bool strongNoiseRemoval = true;
        public static void ApplyNoiseRemovalStrength(int index)
        {
            strongNoiseRemoval = index == 1;
            if (Voices.NoiseProcessor != null)
                SetNoiseRemoval(true);
        }
        public static void SetNoiseRemoval(bool on)
        {
            Voices.NoiseProcessor = null;
            if (!on) return;

            if (!VoiceRecorder.enabled)
            {
                Notifications.SendFormat("red", "ERROR", "Microphone Noise Removal does not work with the Legacy Microphone system.", 4000);
                Manager.GetIndex("Microphone Noise Removal").SetEnabled(false);
                return;
            }

            NoiseRemoval removal = null;
            Voices.NoiseProcessor = buffer =>
            {
                int rate = Voices.Instance.OutputRate;
                if (removal == null || removal.Rate != rate)
                    removal = new NoiseRemoval(rate, strongNoiseRemoval);
                removal.Process(buffer);
            };
        }
        private static float babbleHeight = 1f;
        public static readonly string[] BabblePitchNames = { "Deep", "Low", "Normal", "High" };
        public static void ApplyBabblePitch(int index) => babbleHeight = new[] { 0.5f, 0.75f, 1f, 1.35f }[index];
        public static void SetBabbleVoice(bool on)
        {
            Voices.BabbleProcessor = null;
            if (!on) return;

            if (!VoiceRecorder.enabled)
            {
                Notifications.SendFormat("red", "ERROR", "Babble Voice does not work with the Legacy Microphone system.", 4000);
                Manager.GetIndex("Babble Voice").SetEnabled(false);
                return;
            }

            BabbleVoice babble = null;
            Voices.BabbleProcessor = buffer =>
            {
                int rate = Voices.Instance.OutputRate;
                if (babble == null || babble.Rate != rate)
                    babble = new BabbleVoice(rate);
                babble.Height = babbleHeight;
                babble.Process(buffer);
            };
        }
        private static bool SameSides(float[] buffer)
        {
            for (int i = 0; i + 1 < buffer.Length; i += 2)
                if (buffer[i] != buffer[i + 1])
                    return false;
            return true;
        }
        // Tuned until recordings of Steam players measured the same as recordings of Quest players
        public class StandaloneMic
        {
            private const float Rumble = 200f;
            private const float Split = 4000f;
            private const float Ceiling = 6200f;
            private const float Sibilance = 0.7f;
            private const float Quietest = 0.2f;
            private const float Threshold = 0.12f;
            private const int Taps = 87;

            private Biquad rumbleA = new Biquad(), rumbleB = new Biquad(), split = new Biquad(), ceilingA = new Biquad(), ceilingB = new Biquad();
            private readonly float attack, release, forget;
            private readonly float[] kernel = new float[Taps + 1];
            private float[] history = new float[Taps * 2 + 1];
            private float highs, loudest;
            private int position;

            public StandaloneMic(int rate)
            {
                double cutoff = 7800.0 / rate, sum = 0;
                for (int i = 0; i < Taps; i++)
                {
                    int n = i - Taps / 2;
                    double angle = 2 * Math.PI * (i + 1) / (Taps + 1);
                    double tap = (n == 0 ? 2 * cutoff : Math.Sin(2 * Math.PI * cutoff * n) / (Math.PI * n)) * (0.54 - 0.46 * Math.Cos(angle));
                    kernel[i] = (float)tap;
                    sum += tap;
                }
                for (int i = 0; i < Taps; i++)
                    kernel[i] /= (float)sum;

                rumbleA.HighPass(rate, Rumble, 0.541);
                rumbleB.HighPass(rate, Rumble, 1.307);
                split.LowPass(rate, Split, 0.707);
                ceilingA.LowPass(rate, Ceiling, 0.541);
                ceilingB.LowPass(rate, Ceiling, 1.307);
                attack = (float)Math.Exp(-1.0 / (0.002 * rate));
                release = (float)Math.Exp(-1.0 / (0.03 * rate));
                forget = (float)Math.Exp(-1.0 / (2.0 * rate));
            }

            public StandaloneMic Copy()
            {
                StandaloneMic copy = (StandaloneMic)MemberwiseClone();
                copy.rumbleA = rumbleA.Copy();
                copy.rumbleB = rumbleB.Copy();
                copy.split = split.Copy();
                copy.ceilingA = ceilingA.Copy();
                copy.ceilingB = ceilingB.Copy();
                copy.history = (float[])history.Clone();
                return copy;
            }

            public float Process(float sample)
            {
                sample = rumbleB.Process(rumbleA.Process(sample));
                float low = split.Process(sample);
                float high = sample - low;

                float level = high < 0f ? -high : high;
                highs = level + (highs - level) * (level > highs ? attack : release);
                float loud = sample < 0f ? -sample : sample;
                loudest *= forget;
                if (loud > loudest)
                    loudest = loud;

                float open = highs / (loudest * Threshold + 0.0001f);
                if (open > 1f)
                    open = 1f;
                high *= Sibilance * (Quietest + (1f - Quietest) * open);
                return RemoveHiss(ceilingB.Process(ceilingA.Process(low + high)));
            }

            // Photon keeps every third sample, which folds anything above 8 kHz back down as hiss
            private float RemoveHiss(float sample)
            {
                history[position] = history[position + Taps] = sample;
                if (++position == Taps)
                    position = 0;

                // The last kernel value is a zero that fills up the vectors
                return Dot(history, position, kernel, 0, Taps + 1);
            }
        }
        // The Mono of the game turns this vector type into SSE. The count has to be a multiple of 8
        private static unsafe float Dot(float[] a, int startA, float[] b, int startB, int count)
        {
            fixed (float* x = &a[startA], y = &b[startB])
            {
                System.Numerics.Vector4 low = System.Numerics.Vector4.Zero, high = System.Numerics.Vector4.Zero;
                for (int i = 0; i < count; i += 8)
                {
                    low += *(System.Numerics.Vector4*)(x + i) * *(System.Numerics.Vector4*)(y + i);
                    high += *(System.Numerics.Vector4*)(x + i + 4) * *(System.Numerics.Vector4*)(y + i + 4);
                }
                low += high;
                return low.X + low.Y + low.Z + low.W;
            }
        }
        // Same steps as a low bitrate MP3: MDCT, drop the quiet bands, round off what is left
        public class BadMp3
        {
            private const int Frame = 576;
            private const int BandSize = 6;
            private const float Cutoff = 4500f;

            private readonly int bins;
            private readonly float[] basis;
            private readonly float[] input = new float[Frame * 2];
            private readonly float[] output = new float[Frame * 2];
            private readonly float[] spectrum;
            private int position;

            public BadMp3(int rate)
            {
                bins = Math.Min(Frame, (int)(Cutoff / (rate / 2f) * Frame)) / BandSize * BandSize;
                spectrum = new float[bins];
                basis = new float[bins * Frame * 2];
                double scale = Math.Sqrt(2.0 / Frame);
                for (int k = 0; k < bins; k++)
                    for (int n = 0; n < Frame * 2; n++)
                        basis[k * Frame * 2 + n] = (float)(scale * Math.Sin(Math.PI / (Frame * 2) * (n + 0.5))
                            * Math.Cos(Math.PI / Frame * (n + 0.5 + Frame / 2.0) * (k + 0.5)));
            }

            public void Process(float[] buffer, int channels)
            {
                for (int i = 0; i + channels <= buffer.Length; i += channels)
                {
                    float mono = 0f;
                    for (int c = 0; c < channels; c++)
                        mono += buffer[i + c];

                    input[Frame + position] = mono / channels;
                    for (int c = 0; c < channels; c++)
                        buffer[i + c] = output[position];

                    if (++position == Frame)
                    {
                        position = 0;
                        Encode();
                    }
                }
            }

            private void Encode()
            {
                const int size = Frame * 2;
                float peak = 0f;
                for (int k = 0; k < bins; k++)
                {
                    float sum = Dot(input, 0, basis, k * size, size);
                    spectrum[k] = sum;
                    peak = Math.Max(peak, Math.Abs(sum));
                }

                Array.Copy(input, Frame, input, 0, Frame);
                Array.Copy(output, Frame, output, 0, Frame);
                Array.Clear(output, Frame, Frame);

                for (int band = 0; band < bins; band += BandSize)
                {
                    float loudest = 0f;
                    for (int k = band; k < band + BandSize; k++)
                        loudest = Math.Max(loudest, Math.Abs(spectrum[k]));

                    if (loudest <= peak * 0.08f)
                        continue;

                    float step = loudest;
                    for (int k = band; k < band + BandSize; k++)
                    {
                        float value = (float)Math.Round(spectrum[k] / step) * step;
                        if (value == 0f)
                            continue;

                        for (int n = 0, b = k * size; n < size; n++, b++)
                            output[n] += value * basis[b];
                    }
                }
            }
        }
        public static void SetMicrophoneAmplification(float gain)
        {
            if (VoiceRecorder.enabled)
            {
                Voices.Get().Gain = gain;
                return;
            }

            if (!Networking.InRoom)
                return;

            Recorder mic = ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder;

            if (gain > 1f)
            {
                MicAmplifier microphoneAmplifier = mic.gameObject.GetOrAddComponent<MicAmplifier>();
                microphoneAmplifier.AmplificationFactor = gain;
                microphoneAmplifier.BoostValue = gain;
            }
            else
            {
                MicAmplifier microphoneAmplifier = mic.gameObject.GetComponent<MicAmplifier>();
                if (microphoneAmplifier != null)
                {
                    microphoneAmplifier.enabled = false;
                    Object.Destroy(microphoneAmplifier);
                }
            }

            Coroutines.instance.StartCoroutine(DelayReloadMicrophone());
        }
        public class Biquad
        {
            private float b0, b1, b2, a1, a2, z1, z2;

            public Biquad Copy() => (Biquad)MemberwiseClone();

            public bool Same(Biquad other) => b0 == other.b0 && b1 == other.b1 && b2 == other.b2 && a1 == other.a1 && a2 == other.a2 && z1 == other.z1 && z2 == other.z2;

            public void CopyState(Biquad other)
            {
                z1 = other.z1;
                z2 = other.z2;
            }

            public void Process(float[] buffer, int start, int step)
            {
                float b0 = this.b0, b1 = this.b1, b2 = this.b2, a1 = this.a1, a2 = this.a2, z1 = this.z1, z2 = this.z2;
                for (int i = start; i < buffer.Length; i += step)
                {
                    float x = buffer[i];
                    float y = b0 * x + z1;
                    z1 = b1 * x - a1 * y + z2;
                    z2 = b2 * x - a2 * y;
                    buffer[i] = y;
                }
                this.z1 = z1;
                this.z2 = z2;
            }

            public float Process(float x)
            {
                float y = b0 * x + z1;
                z1 = b1 * x - a1 * y + z2;
                z2 = b2 * x - a2 * y;
                return y;
            }

            private void Set(double B0, double B1, double B2, double A0, double A1, double A2)
            {
                b0 = (float)(B0 / A0); b1 = (float)(B1 / A0); b2 = (float)(B2 / A0);
                a1 = (float)(A1 / A0); a2 = (float)(A2 / A0);
            }

            public void LowPass(double fs, double f, double q)
            {
                double w = 2 * Math.PI * f / fs, cs = Math.Cos(w), al = Math.Sin(w) / (2 * q);
                Set((1 - cs) / 2, 1 - cs, (1 - cs) / 2, 1 + al, -2 * cs, 1 - al);
            }

            public void HighPass(double fs, double f, double q)
            {
                double w = 2 * Math.PI * f / fs, cs = Math.Cos(w), al = Math.Sin(w) / (2 * q);
                Set((1 + cs) / 2, -1 - cs, (1 + cs) / 2, 1 + al, -2 * cs, 1 - al);
            }

            public void LowShelf(double fs, double f, double db)
            {
                if (f < 20 || f > fs * 0.45 || Math.Abs(db) < 0.05) { Reset(); return; }
                double A = Math.Pow(10, db / 40), w = 2 * Math.PI * f / fs, cs = Math.Cos(w), sA = Math.Sqrt(A);
                double al = Math.Sin(w) / 2 * Math.Sqrt(2);
                Set(A * ((A + 1) - (A - 1) * cs + 2 * sA * al), 2 * A * ((A - 1) - (A + 1) * cs), A * ((A + 1) - (A - 1) * cs - 2 * sA * al),
                    (A + 1) + (A - 1) * cs + 2 * sA * al, -2 * ((A - 1) + (A + 1) * cs), (A + 1) + (A - 1) * cs - 2 * sA * al);
            }

            public void HighShelf(double fs, double f, double db)
            {
                if (f < 20 || f > fs * 0.45 || Math.Abs(db) < 0.05) { Reset(); return; }
                double A = Math.Pow(10, db / 40), w = 2 * Math.PI * f / fs, cs = Math.Cos(w), sA = Math.Sqrt(A);
                double al = Math.Sin(w) / 2 * Math.Sqrt(2);
                Set(A * ((A + 1) + (A - 1) * cs + 2 * sA * al), -2 * A * ((A - 1) + (A + 1) * cs), A * ((A + 1) + (A - 1) * cs - 2 * sA * al),
                    (A + 1) - (A - 1) * cs + 2 * sA * al, 2 * ((A - 1) - (A + 1) * cs), (A + 1) - (A - 1) * cs - 2 * sA * al);
            }

            public void Reset()
            {
                b0 = 1f; b1 = b2 = a1 = a2 = z1 = z2 = 0f;
            }
        }
        public static int MicrophoneBass;
        public static int MicrophoneTreble;
        private static readonly Biquad[] bassFilters = { new Biquad(), new Biquad() };
        private static readonly Biquad[] trebleFilters = { new Biquad(), new Biquad() };
        public static void SetMicrophoneBass(int db)
        {
            MicrophoneBass = db;
            ApplyMicrophoneEq();
        }
        public static void SetMicrophoneTreble(int db)
        {
            MicrophoneTreble = db;
            ApplyMicrophoneEq();
        }
        private static void ApplyMicrophoneEq()
        {
            if (!VoiceRecorder.enabled)
                return;

            int rate = Voices.Get().SamplingRate;
            for (int c = 0; c < bassFilters.Length; c++)
            {
                bassFilters[c].LowShelf(rate, 200, MicrophoneBass);
                trebleFilters[c].HighShelf(rate, Math.Min(6000, rate * 0.3), MicrophoneTreble);
            }

            if (MicrophoneBass != 0)
                Voices.Get().PostProcessors["Bass"] = buffer => ApplyBiquad(buffer, bassFilters);
            else
                Voices.Get().PostProcessors.Remove("Bass");

            if (MicrophoneTreble != 0)
                Voices.Get().PostProcessors["Treble"] = buffer => ApplyBiquad(buffer, trebleFilters);
            else
                Voices.Get().PostProcessors.Remove("Treble");
        }
        private static int lowPassPower = 5;
        private static readonly double[] lowPassStages = { 0.510, 0.601, 0.900, 2.563 };
        private static readonly Biquad[][] lowPassFilters =
        {
            new[] { new Biquad(), new Biquad() },
            new[] { new Biquad(), new Biquad() },
            new[] { new Biquad(), new Biquad() },
            new[] { new Biquad(), new Biquad() }
        };
        public static double LowPassCutoff(int power) => 6500 * Math.Pow(500.0 / 6500, (power - 1) / 9.0);
        public static void SetMicrophoneLowPassPower(int power)
        {
            lowPassPower = power;
            if (Manager.GetIndex("Microphone Low Pass")?.enabled == true)
                SetMicrophoneLowPass(true);
        }
        public static void SetMicrophoneLowPass(bool on)
        {
            if (!on)
            {
                Voices.Get().PostProcessors.Remove("LowPass");
                return;
            }

            if (!VoiceRecorder.enabled)
            {
                Notifications.SendFormat("red", "ERROR", "Microphone Low Pass does not work with the Legacy Microphone system.", 4000);
                Manager.GetIndex("Microphone Low Pass").SetEnabled(false);
                return;
            }

            for (int stage = 0; stage < lowPassFilters.Length; stage++)
                foreach (Biquad filter in lowPassFilters[stage])
                    filter.LowPass(Voices.Get().OutputRate, LowPassCutoff(lowPassPower), lowPassStages[stage]);

            Voices.Get().PostProcessors["LowPass"] = buffer =>
            {
                foreach (Biquad[] filters in lowPassFilters)
                    ApplyBiquad(buffer, filters);
            };
        }
        private static void ApplyBiquad(float[] buffer, Biquad[] filters)
        {
            bool same = filters[0].Same(filters[1]) && SameSides(buffer);
            filters[0].Process(buffer, 0, 2);
            if (!same)
            {
                filters[1].Process(buffer, 1, 2);
                return;
            }

            filters[1].CopyState(filters[0]);
            for (int i = 0; i + 1 < buffer.Length; i += 2)
                buffer[i + 1] = buffer[i];
        }
        public static void SetMicrophoneLimiter(bool on)
        {
            if (!VoiceRecorder.enabled)
            {
                if (on)
                {
                    Notifications.SendFormat("red", "ERROR", "Microphone Limiter does not work with the Legacy Microphone system.", 4000);
                    Manager.GetIndex("Microphone Limiter").SetEnabled(false);
                }
                return;
            }

            if (!on)
            {
                Voices.Get().PostProcessors.Remove("Limiter");
                return;
            }

            if (Voices.Get().PostProcessors.ContainsKey("Limiter"))
                return;

            int rate = Voices.Get().SamplingRate;
            int channels = Voices.Get().Channels;
            float attack = Mathf.Exp(-1f / (0.005f * rate));
            float release = Mathf.Exp(-1f / (0.120f * rate));
            const float targetRms = 0.12f;
            const float maxBoost = 6f;
            const float ceiling = 0.95f;
            float env = 0f;
            float gainEnv = 1f;

            Voices.Get().PostProcessors["Limiter"] = buffer =>
            {
                for (int i = 0; i < buffer.Length; i += channels)
                {
                    float peak = 0f;
                    for (int c = 0; c < channels && i + c < buffer.Length; c++)
                    {
                        float level = buffer[i + c];
                        if (level < 0f)
                            level = -level;
                        if (level > peak)
                            peak = level;
                    }

                    env = peak + (env - peak) * (peak > env ? attack : release);

                    float wanted = env > 0.0001f ? targetRms / env : maxBoost;
                    if (wanted < 1f)
                        wanted = 1f;
                    else if (wanted > maxBoost)
                        wanted = maxBoost;
                    gainEnv = wanted + (gainEnv - wanted) * (wanted < gainEnv ? attack : release);

                    for (int c = 0; c < channels && i + c < buffer.Length; c++)
                    {
                        float v = buffer[i + c] * gainEnv;
                        // Tanh written out, which is four times faster here
                        buffer[i + c] = (float)(1d - 2d / (Math.Exp(2f * (v / ceiling)) + 1d)) * ceiling;
                    }
                }
            };
        }
        // The game's own value, from its VoiceSettings asset
        public static float voiceThreshold = 0.07f;
        private static float mediaVolume = 1f;
        public static void SetMediaVolume(int value) => mediaVolume = value / 10f;

        public static void EnableMediaPassthrough()
        {
            if (!VoiceRecorder.enabled)
            {
                Notifications.SendFormat("red", "ERROR", "Media Passthrough does not work with the Legacy Microphone system.", 4000);
                Manager.GetIndex("Media Passthrough").SetEnabled(false);
                return;
            }

            MediaCapture.Acquire("Passthrough");
            Voices.Get().PostProcessors["Media"] = buffer => MediaCapture.Mix(buffer, Voices.Get().OutputRate, mediaVolume);
        }

        public static void DisableMediaPassthrough()
        {
            MediaCapture.Release("Passthrough");
            Voices.Get().PostProcessors.Remove("Media");
        }

        public static void MuteMicrophone(bool mute)
        {
            if (VoiceRecorder.enabled)
                Voices.Get().MuteMicrophone = mute;
            else
            {
                if (!Networking.InRoom)
                    return;
                Recorder mic = ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder;
                if (mic.IsRecording != mute)
                    return;
                mic.IsRecording = !mute;
            }
        }
        public static void SetDebugEchoMode(bool value)
        {
            if (!Networking.InRoom)
                return;
            if (ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder != null && ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.IsRecording)
                ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.DebugEchoMode = value;
        }
        public static void CopyVoiceGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        if (VoiceRecorder.enabled)
                        {
                            VoiceSpeaker.enabled = true;
                            VoiceSpeaker.targetSpeaker = lockTarget.gameObject.GetComponent<GorillaSpeakerLoudness>().speaker;
                            if (!Voices.Get().PostProcessors.ContainsKey("CopyVoice"))
                            {
                                float readPos = 0f;

                                Voices.Get().PostProcessors["CopyVoice"] = buffer =>
                                {
                                    var vm = Voices.Get();
                                    int channels = vm.Channels;

                                    float sourceRate = (VoiceSpeaker.targetSpeaker != null && VoiceSpeaker.targetSpeaker.RemoteVoiceLink.Info.SamplingRate > 0)
                                                       ? VoiceSpeaker.targetSpeaker.RemoteVoiceLink.Info.SamplingRate
                                                       : 24000;

                                    float ratio = sourceRate / vm.OutputRate;

                                    lock (VoiceSpeaker.locked)
                                    {
                                        if (VoiceSpeaker.SampleQueue.Count < (sourceRate * 0.04f))
                                        {
                                            Array.Clear(buffer, 0, buffer.Length);
                                            return;
                                        }

                                        for (int i = 0; i < buffer.Length; i += channels)
                                        {
                                            int idxA = (int)readPos;
                                            int idxB = idxA + 1;

                                            if (idxB < VoiceSpeaker.SampleQueue.Count)
                                            {
                                                float t = readPos - idxA;
                                                float sample = Mathf.Lerp(VoiceSpeaker.SampleQueue[idxA], VoiceSpeaker.SampleQueue[idxB], t);

                                                for (int c = 0; c < channels; c++)
                                                {
                                                    int targetIndex = i + c;
                                                    if (targetIndex < buffer.Length)
                                                    {
                                                        buffer[targetIndex] = sample;
                                                    }
                                                }

                                                readPos += ratio;
                                            }
                                            else
                                            {
                                                for (int c = 0; c < channels; c++)
                                                {
                                                    if (i + c < buffer.Length) buffer[i + c] = 0f;
                                                }
                                            }
                                        }

                                        int consumed = (int)readPos;
                                        if (consumed > 0)
                                        {
                                            VoiceSpeaker.SampleQueue.RemoveRange(0, Math.Min(consumed, VoiceSpeaker.SampleQueue.Count));
                                            readPos -= consumed;
                                        }
                                    }
                                };
                            }
                        }
                        else
                        {
                            if (Time.time > copyVoiceGunDelay)
                            {
                                copyVoiceGunDelay = Time.time + 0.5f;

                                gunLocked = true;
                                lockTarget = gunTarget;

                                VoiceSpeaker.enabled = true;

                                VoiceSpeaker.targetSpeaker = lockTarget.gameObject.GetComponent<GorillaSpeakerLoudness>().speaker;

                                VoiceRecorder.enabled = !Manager.GetIndex("Legacy Microphone").enabled;

                                Voices.Get().PostProcessors["CopyVoice"] = null;

                                factory?.Dispose();

                                factory = new LoopbackFactory();

                                ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.SourceType = Recorder.InputSourceType.Factory;
                                ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.InputFactory = () =>
                                {
                                    return factory;
                                };
                                Coroutines.instance.StartCoroutine(DelayReloadMicrophone());
                            }
                        }

                        ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.DebugEchoMode = true;
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                        gunLocked = false;
                    if (factory != null || Voices.Get().PostProcessors.ContainsKey("CopyVoice"))
                        DisableCopyVoice();
                }
            });
        }
        public static void DisableCopyVoice()
        {
            factory?.Dispose();

            Voices.Get().PostProcessors.Remove("CopyVoice");

            VoiceSpeaker.enabled = false;

            FixMicrophone();

            VoiceRecorder.enabled = !Manager.GetIndex("Legacy Microphone").enabled;

            ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.DebugEchoMode = false;
        }
        public static void SaveNarration(string text)
        {
            string path = $"{PluginInfo.BaseDirectory}/Sounds/Narrations";
            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);
            Coroutines.instance.StartCoroutine(TranscribeText(text, (audio) =>
            {
                Prompt("The narration has been saved in your Soundboard!", true, ("Ok", null));
            }, text, path));
        }
        public const string VoiceJammerProcessor = "VoiceJammer";
        private static readonly System.Random jammerRandom = new System.Random();

        public static void EnableVoiceJammer() =>
            Voices.Get().PostProcessors[VoiceJammerProcessor] = JamVoice;

        public static void DisableVoiceJammer()
        {
            Voices.Get().PostProcessors.Remove(VoiceJammerProcessor);
            if (FaceTracking.Enabled) return;
            ForceJammerChannels(ForceChannels.NoForce);

            if (!Manager.GetIndex("High Quality Microphone").enabled)
                SetMicrophoneQuality(20000, 16000);
        }

        // Opus downmixes to mono below this bitrate, and MonkeAgentVoice rejects anything above it.
        public static void VoiceJammer()
        {
            if (!Manager.GetIndex("High Quality Microphone").enabled)
                SetMicrophoneQuality(30000, 16000);

            ForceJammerChannels(ForceChannels.Stereo);
        }

        private static LocalVoice forcedVoice;
        private static ForceChannels forcedChannels;

        private static void ForceJammerChannels(ForceChannels channels)
        {
            if (!Networking.InRoom || !VoiceRecorder.enabled || !ManagerRegistry.NetworkSystem.LocalRecorder)
                return;

            // Called every frame, and the encoder of a voice never changes
            LocalVoice voice = ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.voice;
            if (voice == forcedVoice && channels == forcedChannels)
                return;

            Traverse encoder = Traverse.Create(ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder).Field("voice").Field("encoder").Field("encoder");
            if (encoder.GetValue() != null)
            {
                encoder.Property("ForceChannels").SetValue(channels);
                forcedVoice = voice;
                forcedChannels = channels;
            }
        }

        // The microphone is stereo here: static is added to the left and taken from the right, so a mono mix cancels it.
        private static void JamVoice(float[] buffer)
        {
            if (buffer == null || buffer.Length < 2)
                return;

            float power = 0f;
            for (int i = 0; i + 1 < buffer.Length; i += 2)
            {
                float voice = (buffer[i] + buffer[i + 1]) * 0.5f;
                power += voice * voice;
            }

            float loudness = Mathf.Sqrt(power / (buffer.Length / 2));
            if (loudness < 0.01f)
                return;

            // Evenly spread noise needs a peak of 1.732 times the voice's level to sound as loud.
            float peak = loudness * 1.732f;
            for (int i = 0; i + 1 < buffer.Length; i += 2)
            {
                float voice = (buffer[i] + buffer[i + 1]) * 0.5f;
                float room = Mathf.Max(0f, 1f - Mathf.Abs(voice));
                float noise = Mathf.Clamp(((float)jammerRandom.NextDouble() * 2f - 1f) * peak, -room, room);

                buffer[i] = voice + noise;
                buffer[i + 1] = voice - noise;
            }
        }

        /// <summary>
        /// The game picks everyone's face from how loud their voice is. This hides a tone in your voice that is as loud as the
        /// face you are making. It is flipped between the ears, so it cancels out where the voice is played as mono.
        /// </summary>
        public static class FaceTracking
        {
            private const float ToneFrequency = 100f;
            private const float MouthOpen = 0.08f;
            private const float MouthWide = 0.6f;
            private const float BlinkTime = 0.25f;
            private const float SpeechTail = 0.3f;
            private const float ClosingTime = 0.25f;
            private const float ClosedLoudness = 0.0008f;
            private const float ScreamLoudness = 0.25f;

            // The game's faces from quiet to loud, without the ones that frown. The last face also shuts the eyes.
            private static readonly int[] OpenFaces = { 1, 2, 4, 5, 7, 8 };

            public static bool Enabled { get; private set; }
            public static float Sensitivity = 1f;

            /// <summary>True while your microphone has to keep sending, however quiet it is.</summary>
            public static bool Sending => Enabled && (Time.unscaledTime < sendUntil || Time.unscaledTime < speakUntil);

            private static float loudness, lastPeak, sendUntil, speakUntil, eyesShutAt, startedAt;
            private static double phase;
            private static int face;
            private static bool eyesShut, warned;

            public static void Enable()
            {
                Enabled = true;
                warned = false;
                startedAt = Time.unscaledTime;
                loudness = lastPeak = sendUntil = speakUntil = 0f;
                face = -1;
                Voices.LastProcessor = AddTone;
            }

            public static void Disable()
            {
                Enabled = false;
                Voices.LastProcessor = null;
                FaceTracker.Close();
                if (Voices.Get().PostProcessors.ContainsKey(VoiceJammerProcessor)) return;

                ForceJammerChannels(ForceChannels.NoForce);
                if (Manager.GetIndex("High Quality Microphone").enabled)
                    SetMicrophoneQuality(30000, 24000);
                else
                    SetMicrophoneQuality(20000, 16000);
            }

            public static void Update()
            {
                // At any other quality Opus throws away the difference between the ears, and the tone with it.
                SetMicrophoneQuality(30000, 16000);
                ForceJammerChannels(ForceChannels.Stereo);

                bool found = FaceTracker.Read(out float mouth, out float eyes);
                if (!warned && (!VoiceRecorder.enabled || !found && Time.unscaledTime > startedAt + 5f))
                {
                    warned = true;
                    Notifications.SendFormat("yellow", "FACE", VoiceRecorder.enabled
                        ? "No face tracking found. In Virtual Desktop, turn on Forward tracking data to PC in the Streaming tab. In Steam Link, set the OSC Port to Custom."
                        : "Face Tracking does not work with Legacy Microphone.");
                }

                warned |= found;

                loudness = found ? LoudnessFor(mouth * Sensitivity, eyes) : 0f;
                if (loudness > 0f)
                    sendUntil = Time.unscaledTime + ClosingTime;
            }

            private static float LoudnessFor(float mouth, float eyes)
            {
                if (eyes < (eyesShut ? 0.45f : 0.6f))
                {
                    eyesShut = false;
                    eyesShutAt = Time.unscaledTime;
                }
                else
                    eyesShut = true;

                float step = (MouthWide - MouthOpen) / OpenFaces.Length;
                float exact = (mouth - MouthOpen) / step;
                if (exact < face - 0.3f || exact > face + 1.3f)
                    face = Mathf.Clamp(Mathf.FloorToInt(exact), -1, OpenFaces.Length - 1);

                if (face < 0) return 0f;
                if (eyesShut && Time.unscaledTime > eyesShutAt + BlinkTime) return ScreamLoudness;

                MouthFlapLevel level = References.LocalRig.myMouthFlap.mouthFlapLevels[OpenFaces[face]];
                return (level.minRequiredVolume + level.maxRequiredVolume) / 2f;
            }

            private static void AddTone(float[] buffer)
            {
                foreach (float sample in buffer)
                    if (Mathf.Abs(sample) > voiceThreshold)
                    {
                        speakUntil = Time.unscaledTime + SpeechTail;
                        break;
                    }

                if (Time.unscaledTime < speakUntil || Time.unscaledTime >= sendUntil)
                {
                    lastPeak = 0f;
                    return;
                }

                // A sine is 2 / pi as loud on average as it is at its peak.
                float peak = Mathf.Max(loudness, ClosedLoudness) * Mathf.PI / 2f;
                double turn = 2d * Math.PI * ToneFrequency / Voices.Get().OutputRate;
                for (int i = 0; i + 1 < buffer.Length; i += 2)
                {
                    float tone = (float)Math.Sin(phase) * Mathf.Lerp(lastPeak, peak, 8f * i / buffer.Length);
                    buffer[i] = tone;
                    buffer[i + 1] = -tone;
                    phase = (phase + turn) % (2d * Math.PI);
                }
                lastPeak = peak;
            }
        }

        private const string MaskVoiceHook = "Mask Voice";

        public static void MaskVoice()
        {
            Module mod = Manager.GetIndex("Mask Voice");

            if (Application.platform != RuntimePlatform.WindowsPlayer)
            {
                Prompt("You must be on Windows 10 or greater for this mod to run.", ("Ok", () => mod.SetEnabled(false)));
                return;
            }

            if (Environment.OSVersion.Version.Major < 10)
            {
                Prompt("Your version of Windows is too old for this mod to run.", ("Ok", () => mod.SetEnabled(false)));
                return;
            }

            SpeechListener.Listen(MaskVoiceHook, new SpeechListener.Hook
            {
                Heard = text =>
                {
                    Notifications.SendLive("Voice", $"{"VOICE".FormatTag("green")} {text}");

                    if (ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder != null && Networking.InRoom)
                        SpeakText(text, true);
                    else
                        NarrateText(text);
                },
                Hypothesis = text => Notifications.SendLive("Voice", $"{"VOICE".FormatTag("green")} {text}"),
                Failed = () =>
                {
                    if (mod.enabled)
                        Manager.Toggle(mod.name, true);
                }
            });
        }
        public static void DisableMaskVoice() =>
            SpeechListener.Stop(MaskVoiceHook);
        public static void ReloadMicrophone()
        {
            Recorder recorder = ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder;
            if (!VoiceRecorder.enabled && recorder.SourceType != Recorder.InputSourceType.Microphone)
                recorder.SourceType = Recorder.InputSourceType.Microphone;
            recorder.RestartRecording(true);
            if (VoiceRecorder.enabled)
                Voices.Get().RestartMicrophone();
        }
        public class LoopbackFactory : IAudioReader<float>
        {
            private readonly Queue<float> buffer = new Queue<float>();

            public void Feed(float[] data)
            {
                foreach (var sample in data)
                    buffer.Enqueue(sample);
            }

            public bool Read(float[] bufferOut)
            {
                if (buffer.Count < bufferOut.Length)
                    return false;

                for (int i = 0; i < bufferOut.Length; i++)
                    bufferOut[i] = buffer.Dequeue();

                return true;
            }

            public int SamplingRate => 16000;
            public int Channels => 1;
            public string Error => null;

            public void Dispose() =>
                buffer.Clear();
        }
        public static LoopbackFactory factory;
        private static float copyVoiceGunDelay;
        public static IEnumerator DelayReloadMicrophone()
        {
            yield return new WaitForSeconds(0.25f);
            ReloadMicrophone();
        }

    }
}
