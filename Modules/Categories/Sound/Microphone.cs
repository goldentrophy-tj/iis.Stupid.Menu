/*
 * ii's Stupid Menu  Modules/Categories/Sound/Microphone.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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

using GorillaExtensions;
using Photon.Voice;
using Photon.Voice.Unity;
using Photon.Voice.Unity.UtilityScripts;
using POpusCodec.Enums;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Modules.Classes;
using iiMenu.Patches.Voice;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Windows.Speech;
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

            if (VoiceRecorder.enabled)
                Voices.Get().SamplingRate = samplingRate;

            Coroutines.instance.StartCoroutine(DelayReloadMicrophone());
        }
        public static void SetLowQualityMicrophone(bool on)
        {
            if (VoiceRecorder.enabled)
            {
                if (on)
                    Voices.Get().PostProcessors["LowQuality"] = CreateLowQualityProcessor();
                else
                    Voices.Get().PostProcessors.Remove("LowQuality");
            }

            SetMicrophoneQuality(on ? 6000 : 20000, 16000);
        }
        private static Action<float[]> CreateLowQualityProcessor()
        {
            const float targetRate = 4000f;
            const float levels = 16f;
            int channels = Voices.Get().Channels;
            float[] held = new float[channels];
            float[] lp = new float[channels];
            int[] holdCount = new int[channels];
            float lpCoef = 0f;
            int lpRate = 0;

            return buffer =>
            {
                int rate = Voices.Get().OutputRate;
                if (rate != lpRate)
                {
                    lpRate = rate;
                    lpCoef = 1f - Mathf.Exp(-2f * Mathf.PI * 1600f / rate);
                }

                int hold = Mathf.Max(1, Mathf.RoundToInt(rate / targetRate));

                for (int i = 0; i < buffer.Length; i += channels)
                {
                    for (int c = 0; c < channels && i + c < buffer.Length; c++)
                    {
                        lp[c] += lpCoef * (buffer[i + c] - lp[c]);

                        if (holdCount[c]++ >= hold)
                        {
                            holdCount[c] = 0;
                            held[c] = Mathf.Round(lp[c] * (levels * 0.5f)) / (levels * 0.5f);
                        }

                        buffer[i + c] = held[c];
                    }
                }
            };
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
        private static void ApplyBiquad(float[] buffer, Biquad[] filters)
        {
            int channels = Voices.Get().Channels;
            for (int i = 0; i < buffer.Length; i++)
                buffer[i] = filters[i % channels].Process(buffer[i]);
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
                        peak = Mathf.Max(peak, Mathf.Abs(buffer[i + c]));

                    env = peak + (env - peak) * (peak > env ? attack : release);

                    float wanted = env > 0.0001f ? targetRms / env : maxBoost;
                    wanted = Mathf.Clamp(wanted, 1f, maxBoost);
                    gainEnv = wanted + (gainEnv - wanted) * (wanted < gainEnv ? attack : release);

                    for (int c = 0; c < channels && i + c < buffer.Length; c++)
                    {
                        float v = buffer[i + c] * gainEnv;
                        buffer[i + c] = (float)Math.Tanh(v / ceiling) * ceiling;
                    }
                }
            };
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
        public static void MaskVoice()
        {
            Coroutines.instance.StartCoroutine(StartMaskVoice());
        }
        private static IEnumerator StartMaskVoice()
        {
            Module mod = Manager.GetIndex("Mask Voice");

            if (Application.platform != RuntimePlatform.WindowsPlayer)
            {
                Prompt("You must be on Windows 10 or greater for this mod to run.", ("Ok", () => mod.SetEnabled(false)));
                yield break;
            }

            if (Environment.OSVersion.Version.Major < 10)
            {
                Prompt("Your version of Windows is too old for this mod to run.", ("Ok", () => mod.SetEnabled(false)));
                yield break;
            }

            // Stop our own recognizer before counting the speech system, or a re-enable sees its own leftover.
            DisableMaskVoice();

            Module vc = Manager.GetIndex("Voice Commands");
            Module ai = Manager.GetIndex("AI Assistant");
            if (vc.enabled)
            {
                Prompt("You currently have Voice Commands enabled. These mods may overlap eachother. Would you like to disable it?", ("Yes", () => Manager.Toggle(vc.name, true)), ("No", () => mod.SetEnabled(false)));
                yield break;
            }
            if (ai.enabled)
            {
                Prompt("You can not use Mask Voice while you have another voice-related mod on.", ("Ok", () => mod.SetEnabled(false)));
                yield break;
            }

            // Stop/Dispose are async, so wait for the speech system to settle instead of rejecting on a lingering state.
            while (PhraseRecognitionSystem.Status != SpeechSystemStatus.Stopped)
            {
                if (!mod.enabled)
                    yield break;

                if (PhraseRecognitionSystem.Status == SpeechSystemStatus.Failed)
                {
                    Notifications.SendFormat("red", "ERROR", "Mask Voice could not start listening.", 4000);
                    mod.SetEnabled(false);
                    yield break;
                }

                yield return null;
            }

            if (!mod.enabled)
                yield break;

            DictationRecognizer recognizer = new DictationRecognizer();
            drec = recognizer;

            recognizer.DictationResult += (text, confidence) =>
            {
                if (drec != recognizer)
                    return;

                if (Settings.debugDictation)
                    Logs.Log($"Dictation result: {text}");
                Notifications.SendFormat("green", "VOICE", $"{text}");

                if (ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder != null)
                {
                    if (Networking.InRoom)
                        SpeakText(text, true);
                    else
                        NarrateText(text);
                }
                else
                    NarrateText(text);
            };
            recognizer.DictationComplete += (completionCause) =>
            {
                if (drec != recognizer)
                    return;

                // These do not fix themselves, so restarting would loop forever.
                if (completionCause == DictationCompletionCause.MicrophoneUnavailable
                    || completionCause == DictationCompletionCause.NetworkFailure
                    || completionCause == DictationCompletionCause.UnknownError)
                {
                    Notifications.SendFormat("red", "ERROR", "Mask Voice lost speech recognition. Check your microphone and internet connection.", 4000);
                    if (mod.enabled)
                        Manager.Toggle(mod.name, true);
                    return;
                }

                try { recognizer.Start(); }
                catch (Exception exc) { Logs.LogError($"Could not restart dictation: {exc}"); }
            };
            recognizer.DictationError += (error, hresult) =>
            {
                if (drec != recognizer)
                    return;

                if (Settings.debugDictation)
                    Logs.LogError($"Dictation error: {error}; HResult = {hresult}.");
                if (error.Contains("Dictation support is not enabled on this device"))
                {
                    DisableMaskVoice();
                    Notifications.SendFormat("red", "ERROR", $"Online Speech Recognition is not enabled on this device. Either open the menu to enable it, or check your internet connection.", 3000);
                    Prompt("Online Speech Recognition is not enabled on your device. Would you like to open the Settings page to enable it?", ("Yes", () => { Files.Start("ms-settings:privacy-speech"); Prompt("Once you enable Online Speech Recognition, turn this mod back on!", ("Ok", () => mod.SetEnabled(false))); }), ("No", () => Prompt("You will not be able to use this mod until you enable Online Speech Recognition.", ("Ok", () => mod.SetEnabled(false)))));
                }
            };
            recognizer.DictationHypothesis += (text) =>
            {
                if (drec != recognizer)
                    return;

                if (Settings.debugDictation)
                    Logs.Log($"Hypothesis: {text}");
                Notifications.Clear();
                Notifications.SendFormat("green", "VOICE", $"{text}");
            };

            try
            {
                recognizer.Start();
            }
            catch (Exception exc)
            {
                Logs.LogError($"Could not start Mask Voice dictation: {exc}");
                DisableMaskVoice();
                Notifications.SendFormat("red", "ERROR", "Mask Voice could not start listening.", 4000);
                if (mod.enabled)
                    Manager.Toggle(mod.name, true);
            }
        }
        public static void DisableMaskVoice()
        {
            DictationRecognizer recognizer = drec;
            drec = null;
            if (recognizer == null)
                return;

            try { recognizer.Stop(); } catch (Exception swallowed) { Logs.Debug(swallowed); }
            try { recognizer.Dispose(); } catch (Exception swallowed) { Logs.Debug(swallowed); }
        }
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
        public static DictationRecognizer drec;
        public static IEnumerator DelayReloadMicrophone()
        {
            yield return new WaitForSeconds(0.25f);
            ReloadMicrophone();
        }

    }
}
