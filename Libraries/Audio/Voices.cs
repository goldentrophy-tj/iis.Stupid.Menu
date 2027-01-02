/*
 * ii's Stupid Menu  Libraries/Audio/Voices.cs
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

using Photon.Voice;
using iiMenu.Core;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Libraries.Audio
{
    public class Voices : IAudioReader<float>
    {
        private int samplingRate = 48000;
        private int outputRate = 48000;
        private static float gain = 1f;
        private static float clipVolume = 1f;
        private static float pitch = 1f;
        private static float clipSpeed = 1f;

        private readonly int loopLength;
        private string currentDevice;
        public AudioClip microphoneClip;
        private int lastSamplePosition;

        private string error;

        private float[] rawMicrophoneData;
        private float[] microphoneBuffer;
        private float resamplePointer;

        private readonly object audioClipsLock = new object();

        public sealed class Clip
        {
            public Guid Id { get; set; }
            public AudioClip Source { get; set; }
            public float[] Samples;
            public int Channels;
            private double _samplePosition;
            public float Step { get; set; }
            public bool MuteMicrophone { get; set; }
            public float Volume { get; set; } = 1f;
            public float Speed { get; set; } = 1f;
            public bool IsPaused { get; set; }
            public bool Looping { get; set; }
            /// <summary>Where a looping sound goes back to, in seconds. What comes before only plays once.</summary>
            public float LoopStart { get; set; }
            /// <summary>Said by the photon bots instead of by you.</summary>
            public bool BotsOnly { get; set; }
            /// <summary>The mod already plays this sound for you, so you don't have to hear your microphone.</summary>
            public bool PlaysLocally { get; set; }
            public float Length => (Samples != null && Channels > 0)
                ? (float)(Samples.Length / Channels) / Instance.OutputRate
                : 0f;
            public float CurrentTime
            {
                get => (Samples != null && Channels > 0)
                    ? (float)(_samplePosition / (Samples.Length / Channels)) * Length
                    : 0f;
                set => Seek(value);
            }
            public double InternalPosition
            {
                get => _samplePosition;
                set => _samplePosition = value;
            }

            public void Pause() => IsPaused = true;

            public void Resume() => IsPaused = false;

            public void Seek(float seconds)
            {
                if (Samples == null || Channels <= 0) return;
                double targetSample = (double)seconds * Voices.Instance.OutputRate;
                int maxFrames = Samples.Length / Channels;
                _samplePosition = System.Math.Max(0d, System.Math.Min(targetSample, maxFrames));
            }
        }

        private readonly List<Clip> audioClips = new List<Clip>();
        private Clip[] clipSnapshot;

        private static bool muteMicrophone;

        public Voices(int loopLength = 1, string device = null)
        {
            this.loopLength = Mathf.Max(1, loopLength);
            Instance ??= this;
            StartRecording(device);
        }

        public IReadOnlyList<Clip> AudioClips
        {
            get
            {
                lock (audioClipsLock)
                {
                    return clipSnapshot ??= audioClips.ToArray();
                }
            }
        }

        public bool MuteMicrophone
        {
            get { return muteMicrophone; }
            set { muteMicrophone = value; }
        }

        public int SamplingRate
        {
            get { return samplingRate; }
            set
            {
                samplingRate = Mathf.Max(8000, value);
                RestartMicrophone();
            }
        }

        public int OutputRate
        {
            get { return outputRate; }
            set
            {
                outputRate = Mathf.Max(8000, value);
                RestartMicrophone();
            }
        }

        public float Gain
        {
            get { return gain; }
            set { gain = Mathf.Max(0f, value); }
        }

        public float ClipVolume
        {
            get { return clipVolume; }
            set { clipVolume = Mathf.Max(0f, value); }
        }

        public float Pitch
        {
            get => pitch;
            set => pitch = Mathf.Max(0.1f, value);
        }

        public float ClipSpeed
        {
            get => clipSpeed;
            set => clipSpeed = Mathf.Max(0.1f, value);
        }

        // Photon disposes this source on leaving a room, and the effects have to outlive it
        private static readonly Dictionary<string, Action<float[]>> postProcessors = new Dictionary<string, Action<float[]>>();
        public Dictionary<string, Action<float[]>> PostProcessors => postProcessors;

        /// <summary>Called with everything that is about to be sent, and with the clips that are only meant for the photon bots.</summary>
        public static readonly Dictionary<string, Action<float[], float[]>> OutputProcessors = new Dictionary<string, Action<float[], float[]>>();
        /// <summary>Called last, so what it adds is only sent by you and not by the photon bots.</summary>
        public static Action<float[]> LastProcessor;
        /// <summary>Called first and with nothing but your microphone, before every effect.</summary>
        public static Action<float[]> NoiseProcessor, BabbleProcessor;
        private float[] botBuffer;

        public bool PostProcessClip { get; set; }

        public int Channels => 2;
        public string Error => error;
        public string CurrentDevice => currentDevice;

        public static Voices Instance { get; private set; }

        public static Voices Get(int loopLength = 1, string device = null)
        {
            return Instance ??= new Voices(loopLength, device);
        }

        public bool StartRecording(string device = null)
        {
            error = null;

            if (Microphone.devices == null || Microphone.devices.Length == 0)
            {
                error = "No microphone devices found";
                Logs.LogWarning(error);
                return false;
            }

            if (string.IsNullOrEmpty(device))
                currentDevice = Microphone.devices[0];
            else
            {
                bool found = false;
                for (int i = 0; i < Microphone.devices.Length; i++)
                {
                    if (Microphone.devices[i] == device)
                    {
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    error = $"Microphone device '{device}' not found";
                    Logs.LogError(error);
                    return false;
                }

                currentDevice = device;
            }

            if (Microphone.IsRecording(currentDevice))
                Microphone.End(currentDevice);

            microphoneClip = Microphone.Start(currentDevice, true, loopLength, samplingRate);

            if (microphoneClip == null)
            {
                error = $"Failed to start microphone '{currentDevice}'";
                Logs.LogError(error);
                return false;
            }

            lastSamplePosition = 0;
            resamplePointer = 0f;
            return true;
        }

        public bool StopRecording()
        {
            if (!string.IsNullOrEmpty(currentDevice) && Microphone.IsRecording(currentDevice))
                Microphone.End(currentDevice);

            if (microphoneClip != null)
                UnityEngine.Object.Destroy(microphoneClip);

            microphoneClip = null;
            lastSamplePosition = 0;
            resamplePointer = 0f;
            return true;
        }

        public bool SwitchMicrophone(string device)
            => StopRecording() && StartRecording(device);

        public bool RestartMicrophone()
            => StopRecording() && StartRecording(currentDevice);

        public Clip AudioClip(AudioClip audioClip, bool disableMicrophone = false)
        {
            if (audioClip == null)
                return null;

            Guid id = Guid.NewGuid();
            int channels = Mathf.Max(1, audioClip.channels);
            float[] raw = new float[audioClip.samples * channels];
            audioClip.GetData(raw, 0);

            try
            {
                if (audioClip.frequency != OutputRate)
                    raw = Resample(raw, audioClip.frequency, OutputRate, channels);

                Clip clipState = new Clip
                {
                    Id = id,
                    Source = audioClip,
                    Samples = raw,
                    Channels = channels,
                    Step = 1f,
                    MuteMicrophone = disableMicrophone,
                    Volume = clipVolume,
                    Speed = clipSpeed,
                    Looping = iiMenu.Modules.Categories.Sound.Soundboard.LoopAudio
                };

                lock (audioClipsLock)
                {
                    audioClips.Add(clipState);
                    clipSnapshot = null;
                }

                return clipState;
            }
            catch (Exception e)
            {
                Logs.LogError($"Failed to insert audio clip: {e}");
                return null;
            }
        }

        public Clip GetAudioClip(Guid id)
        {
            lock (audioClipsLock)
            {
                foreach (Clip clip in audioClips)
                    if (clip.Id == id)
                        return clip;
                return null;
            }
        }

        public static float[] Resample(float[] source, int sourceRate, int targetRate, int channels)
        {
            if (source == null || source.Length == 0 || sourceRate <= 0 || sourceRate == targetRate)
                return source;

            int sourceSamples = Mathf.Max(1, source.Length / channels);
            float lengthInSeconds = (float)sourceSamples / sourceRate;
            int targetSamples = Mathf.Max(1, Mathf.RoundToInt(lengthInSeconds * targetRate));

            float[] target = new float[targetSamples * channels];

            if (sourceSamples == 1 || targetSamples == 1)
            {
                for (int c = 0; c < channels && c < target.Length; c++)
                    target[c] = source[Mathf.Clamp(c, 0, source.Length - 1)];
            }
            else
            {
                double ratio = (sourceSamples - 1d) / (targetSamples - 1d);

                for (int i = 0, o = 0; i < targetSamples; i++)
                {
                    double p = i * ratio;
                    int a = Math.Min((int)p, sourceSamples - 1);
                    int b = Math.Min(a + 1, sourceSamples - 1);
                    float t = (float)(p - a);

                    for (int c = 0, ia = a * channels, ib = b * channels; c < channels; c++)
                    {
                        float from = source[ia++];
                        target[o++] = from + (source[ib++] - from) * t;
                    }
                }
            }

            return target;
        }

        public bool StopAudioClip(Clip clip)
        {
            if (clip == null) return false;
            lock (audioClipsLock)
            {
                clipSnapshot = null;
                return audioClips.Remove(clip);
            }
        }

        public void StopAudioClips()
        {
            lock (audioClipsLock)
            {
                clipSnapshot = null;
                audioClips.Clear();
            }
        }

        /// <summary>For when nothing reads the microphone yet, so that what was said before is not sent later.</summary>
        public void DropUnread() =>
            lastSamplePosition = Microphone.GetPosition(currentDevice);

        public bool Read(float[] buffer)
        {
            if (buffer == null || buffer.Length == 0)
                return false;

            if (microphoneClip != null && !string.IsNullOrEmpty(currentDevice))
            {
                int outFrames = buffer.Length / Channels;
                int micChannels = Mathf.Max(1, microphoneClip.channels);
                int micFrames = microphoneClip.samples;

                if (microphoneBuffer == null || microphoneBuffer.Length != buffer.Length)
                    microphoneBuffer = new float[buffer.Length];

                int curFrame = Microphone.GetPosition(currentDevice);
                int lastFrame = lastSamplePosition;

                int available = curFrame < lastFrame
                    ? (micFrames - lastFrame) + curFrame
                    : (curFrame - lastFrame);

                float micHz = microphoneClip.frequency;
                float sourceStep = (micHz / outputRate) * pitch;

                int needed = Mathf.CeilToInt(outFrames * sourceStep) + 2;
                if (available < needed)
                    return false;

                // Only what this buffer uses, with room for how far the float position can drift. GetData wraps around the end
                int window = Math.Min((needed + outFrames / 64 + 1040) / 1024 * 1024, micFrames);
                if (rawMicrophoneData == null || rawMicrophoneData.Length != window * micChannels)
                    rawMicrophoneData = new float[window * micChannels];

                microphoneClip.GetData(rawMicrophoneData, lastFrame);

                bool muteMicForClip = false;
                lock (audioClipsLock)
                {
                    for (int i = 0; i < audioClips.Count; i++)
                    {
                        if (!audioClips[i].IsPaused && audioClips[i].MuteMicrophone)
                        {
                            muteMicForClip = true;
                            break;
                        }
                    }
                }

                float sourcePosition = lastFrame + resamplePointer;

                if (muteMicrophone || muteMicForClip)
                {
                    Array.Clear(microphoneBuffer, 0, microphoneBuffer.Length);
                    for (int i = 0; i < buffer.Length; i += Channels)
                        sourcePosition += sourceStep;
                }
                else if (micChannels == 1 && sourceStep == 1f && resamplePointer == 0f)
                {
                    float volume = gain;
                    for (int i = 0, frame = 0; i + 1 < microphoneBuffer.Length; i += 2, frame++)
                        microphoneBuffer[i] = microphoneBuffer[i + 1] = rawMicrophoneData[frame] * volume;
                    sourcePosition += outFrames;
                }
                else
                {
                    float volume = gain;
                    int right = micChannels == 1 ? 0 : 1;
                    for (int i = 0; i + 1 < microphoneBuffer.Length; i += 2)
                    {
                        int whole = (int)sourcePosition;
                        float frac = sourcePosition - whole;

                        int frame = (whole - lastFrame) % micFrames;
                        int a = frame * micChannels;
                        int b = (frame + 1 == micFrames ? 0 : frame + 1) * micChannels;

                        float from = rawMicrophoneData[a];
                        microphoneBuffer[i] = (from + (rawMicrophoneData[b] - from) * frac) * volume;
                        from = rawMicrophoneData[a + right];
                        microphoneBuffer[i + 1] = (from + (rawMicrophoneData[b + right] - from) * frac) * volume;

                        sourcePosition += sourceStep;
                    }
                }
                int usedFrames = Mathf.FloorToInt(sourcePosition) - lastFrame;
                lastSamplePosition = (lastFrame + usedFrames) % micFrames;
                resamplePointer = sourcePosition - Mathf.Floor(sourcePosition);

                NoiseProcessor?.Invoke(microphoneBuffer);
                BabbleProcessor?.Invoke(microphoneBuffer);
            }

            if (!PostProcessClip)
            {
                foreach (var postProcess in PostProcessors.Values)
                    postProcess?.Invoke(microphoneBuffer);
            }

            Array.Copy(microphoneBuffer, buffer, buffer.Length);

            if (botBuffer == null || botBuffer.Length != buffer.Length)
                botBuffer = new float[buffer.Length];
            else
                Array.Clear(botBuffer, 0, botBuffer.Length);

            lock (audioClipsLock)
            {
                for (int c = audioClips.Count - 1; c >= 0; c--)
                {
                    var clip = audioClips[c];
                    if (clip.IsPaused) continue;

                    float[] target = clip.BotsOnly ? botBuffer : buffer;
                    bool clipFinished = false;

                    float[] samples = clip.Samples;
                    int clipChannels = clip.Channels;
                    int maxFrames = samples.Length / clipChannels;
                    float volume = clip.Volume;
                    float speed = Math.Max(0.0001f, clip.Step * clip.Speed);
                    double position = clip.InternalPosition;
                    int rightSample = clipChannels == 1 ? 0 : 1;

                    for (int i = 0; i + 1 < target.Length; i += 2)
                    {
                        int index = (int)position;
                        if (index + 1 >= maxFrames)
                        {
                            if (clip.Looping)
                            {
                                position = Mathf.Clamp((int)(clip.LoopStart * OutputRate), 0, maxFrames - 1);
                                continue;
                            }

                            if (index < maxFrames)
                            {
                                target[i] += samples[index * clipChannels] * volume;
                                target[i + 1] += samples[index * clipChannels + rightSample] * volume;
                            }

                            clipFinished = true;
                            break;
                        }

                        float frac = (float)(position - index);
                        int a = index * clipChannels;
                        int b = a + clipChannels;

                        float from = samples[a];
                        target[i] += (from + (samples[b] - from) * frac) * volume;
                        from = samples[a + rightSample];
                        target[i + 1] += (from + (samples[b + rightSample] - from) * frac) * volume;

                        position += speed;
                    }

                    clip.InternalPosition = position;

                    if (clipFinished && !clip.Looping)
                    {
                        clipSnapshot = null;
                        audioClips.RemoveAt(c);
                    }
                }
            }

            if (PostProcessClip)
            {
                foreach (var postProcess in PostProcessors.Values)
                    postProcess?.Invoke(buffer);
            }

            for (int i = 0; i < buffer.Length; i++)
            {
                float sample = buffer[i];
                if (sample > 1f)
                    buffer[i] = 1f;
                else if (sample < -1f)
                    buffer[i] = -1f;
            }

            foreach (var process in OutputProcessors.Values)
                process(buffer, botBuffer);
            LastProcessor?.Invoke(buffer);

            return true;
        }

        public void Dispose()
        {
            StopRecording();
            StopAudioClips();

            if (ReferenceEquals(Instance, this))
                Instance = null;
        }
    }
}