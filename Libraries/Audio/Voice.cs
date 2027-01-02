/*
 * ii's Stupid Menu  Libraries/Audio/Voice.cs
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
using iiMenu.Extensions;
using static iiMenu.Frontend.Prompts;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using static iiMenu.Libraries.QuickVoskWS.QuickVosk;
using iiMenu.Modules;
using Photon.Voice.Unity;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using Valve.Newtonsoft.Json;
using Valve.Newtonsoft.Json.Linq;
using System.Threading.Tasks;
using UnityEngine;
using static iiMenu.Extensions.Colors;
using static iiMenu.Extensions.Players;

namespace iiMenu.Libraries.Audio
{
    /// <summary>
    /// Remote voice library.
    /// 1. Capture what a player is saying (live frames or the buffered last few seconds).
    /// 2. Run any audio or WAV file through QuickVosk.
    /// 3. Run a player's buffered voice through QuickVosk.
    /// Voice Captions is built on top of this.
    /// </summary>
    public static class Voice
    {
        public static bool CaptionsEnabled;
        public static bool OverheadEnabled;
        public static bool ProfanityReports;
        public static bool ProfanityMutes;

        private static bool rawCapture;
        public static bool Capture { get => rawCapture; set => rawCapture = value; }
        private static bool Buffering => rawCapture || CaptionsEnabled || OverheadEnabled || ProfanityReports || ProfanityMutes;

        public static event Action<VRRig, float[], int> OnVoiceFrame;

        private const float SilenceGap = 0.75f;
        private const float MinAudioSeconds = 0.3f;
        private const float MinPeak = 0.02f;
        private const float MaxBufferSeconds = 15f;

        private static readonly ConcurrentQueue<(string UserId, string Name, string Color, string Text)> captions = new ConcurrentQueue<(string, string, string, string)>();
        private static readonly Dictionary<VRRig, VoiceBuffer> buffers = new Dictionary<VRRig, VoiceBuffer>();
        private static readonly object bufferLock = new object();

        private class VoiceBuffer
        {
            public readonly List<float> Samples = new List<float>();
            public int SampleRate = TargetSampleRate;
            public float LastFrameTime;
            public float Peak;

            public float[] Latest()
            {
                int count = Mathf.Min(Samples.Count, Mathf.RoundToInt(MaxBufferSeconds * SampleRate));
                float[] latest = new float[count];
                Samples.CopyTo(Samples.Count - count, latest, 0, count);
                return latest;
            }
        }

        #region Capture

        public static void ProcessFrame(Speaker speaker, float[] frame)
        {
            if (speaker == null || frame == null || frame.Length == 0)
                return;

            try
            {
                bool hasSubscribers = OnVoiceFrame != null;
                if (!Buffering && !hasSubscribers)
                    return;

                VRRig rig = speaker.GetComponentInParent<VRRig>();
                if (rig == null || rig.isLocal)
                    return;

                int sampleRate = TargetSampleRate;
                int channels = 1;

                var link = speaker.RemoteVoiceLink;
                if (link != null)
                {
                    sampleRate = link.Info.SamplingRate;
                    channels = Mathf.Max(1, link.Info.Channels);
                }

                float[] mono = Downmix(frame, channels);

                if (Buffering)
                {
                    lock (bufferLock)
                    {
                        if (!buffers.TryGetValue(rig, out VoiceBuffer buffer))
                        {
                            buffer = new VoiceBuffer { SampleRate = sampleRate };
                            buffers[rig] = buffer;
                        }

                        buffer.SampleRate = sampleRate;
                        buffer.Samples.AddRange(mono);
                        buffer.LastFrameTime = Time.time;

                        float peak = buffer.Peak;
                        for (int i = 0; i < mono.Length; i++)
                        {
                            float level = Mathf.Abs(mono[i]);
                            if (level > peak)
                                peak = level;
                        }
                        buffer.Peak = peak;

                        // Trimmed a second at a time, since every trim moves the whole buffer
                        int maxSamples = Mathf.RoundToInt(MaxBufferSeconds * sampleRate);
                        if (buffer.Samples.Count > maxSamples + sampleRate)
                            buffer.Samples.RemoveRange(0, buffer.Samples.Count - maxSamples);
                    }
                }

                if (hasSubscribers)
                    OnVoiceFrame?.Invoke(rig, mono, sampleRate);
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static bool TryGetVoice(VRRig rig, out float[] samples, out int sampleRate)
        {
            samples = null;
            sampleRate = TargetSampleRate;

            if (rig == null)
                return false;

            lock (bufferLock)
            {
                if (!buffers.TryGetValue(rig, out VoiceBuffer buffer) || buffer.Samples.Count == 0)
                    return false;

                samples = buffer.Latest();
                sampleRate = buffer.SampleRate;
                return true;
            }
        }

        public static bool TryTakeVoice(VRRig rig, out float[] samples, out int sampleRate)
        {
            samples = null;
            sampleRate = TargetSampleRate;

            if (rig == null)
                return false;

            lock (bufferLock)
            {
                if (!buffers.TryGetValue(rig, out VoiceBuffer buffer) || buffer.Samples.Count == 0)
                    return false;

                samples = buffer.Latest();
                sampleRate = buffer.SampleRate;
                buffer.Samples.Clear();
                buffer.Peak = 0f;
                return true;
            }
        }

        public static Task<string> TranscribeVoice(VRRig rig) =>
            TryGetVoice(rig, out float[] samples, out int sampleRate)
                ? TranscribeAudio(samples, sampleRate)
                : Task.FromResult<string>(null);

        private static float[] Downmix(float[] frame, int channels)
        {
            if (channels <= 1)
                return frame;

            int frames = frame.Length / channels;
            float[] mono = new float[frames];
            for (int i = 0; i < frames; i++)
            {
                float sum = 0f;
                for (int c = 0; c < channels; c++)
                    sum += frame[i * channels + c];
                mono[i] = sum / channels;
            }

            return mono;
        }

        #endregion

        #region Voice Captions

        public static void EnableCaptions()
        {
            CaptionsEnabled = true;
            EnsureProgramOrPrompt("Voice Captions");
        }

        public static void DisableCaptions()
        {
            CaptionsEnabled = false;
            ResetIfIdle();
        }

        public static void EnableOverhead()
        {
            OverheadEnabled = true;
            EnsureProgramOrPrompt("Overhead Captions");
        }

        public static void DisableOverhead()
        {
            OverheadEnabled = false;
            ResetIfIdle();
        }

        public static void EnableProfanityReporter()
        {
            ProfanityReports = true;
            EnsureProgramOrPrompt("Profanity Reporter");
        }

        public static void DisableProfanityReporter()
        {
            ProfanityReports = false;
            ResetIfIdle();
        }

        public static void EnableProfanityMuter()
        {
            ProfanityMutes = true;
            EnsureProgramOrPrompt("Profanity Muter");
        }

        public static void DisableProfanityMuter()
        {
            ProfanityMutes = false;
            ResetIfIdle();
        }

        public static void TickCaptions() => Tick();
        public static void TickProfanityReporter() => Tick();
        public static void TickProfanityMuter() => Tick();

        private static int lastTickFrame = -1;

        private static void Tick()
        {
            if (!Buffering || !ProgramExists)
                return;

            if (lastTickFrame == Time.frameCount)
                return;

            lastTickFrame = Time.frameCount;

            EnsureServer();
            FlushBuffers();

            while (captions.TryDequeue(out (string UserId, string Name, string Color, string Text) caption))
            {
                if (CaptionsEnabled)
                    Notifications.Send($"<color=grey>[</color><color=#{caption.Color}>{caption.Name}</color><color=grey>]</color> {caption.Text}");
                if (OverheadEnabled)
                    Modules.Classes.Access.OverheadCaptions.Heard(caption.UserId, caption.Text);
            }

            DrainModeration();
        }

        private static void EnsureProgramOrPrompt(string moduleName)
        {
            if (ProgramExists)
                return;

            Prompt("This mod requires the \"QuickVosk\" library. Would you like to automatically download it? (100mb)", ("Yes", () => Coroutines.instance.StartCoroutine(DownloadProgram())), ("No", () => Manager.Toggle(moduleName)));
        }

        private static void ResetIfIdle()
        {
            if (Buffering)
                return;

            StopServer();

            lock (bufferLock)
                buffers.Clear();

            while (captions.TryDequeue(out _)) { }

            lock (moderationLock)
            {
                profanityFlags.Clear();
                lastToxicityReports.Clear();
                lastMutes.Clear();
            }

            while (moderationActions.TryDequeue(out _)) { }
        }

        private static void FlushBuffers()
        {
            List<(VRRig Rig, string UserId, string Name, string Color, float[] Samples, int SampleRate)> ready = null;

            lock (bufferLock)
            {
                List<VRRig> stale = null;

                foreach (KeyValuePair<VRRig, VoiceBuffer> entry in buffers)
                {
                    VRRig rig = entry.Key;
                    VoiceBuffer buffer = entry.Value;

                    if (rig == null)
                    {
                        (stale ??= new List<VRRig>()).Add(rig);
                        continue;
                    }

                    if (Time.time - buffer.LastFrameTime < SilenceGap)
                        continue;

                    if (buffer.Samples.Count >= Mathf.RoundToInt(MinAudioSeconds * buffer.SampleRate) && buffer.Peak >= MinPeak)
                    {
                        NetPlayer player = rig.GetPlayer();
                        if (player != null)
                        {
                            string name = string.IsNullOrEmpty(player.NickName) ? "Player" : player.NickName.ClearTags();
                            (ready ??= new List<(VRRig, string, string, string, float[], int)>()).Add((rig, player.UserId, name, ColorToHex(rig.GetColor()), buffer.Latest(), buffer.SampleRate));
                        }
                    }

                    buffer.Samples.Clear();
                    buffer.Peak = 0f;
                }

                if (stale != null)
                    foreach (VRRig rig in stale)
                        buffers.Remove(rig);
            }

            if (ready == null)
                return;

            foreach ((VRRig Rig, string UserId, string Name, string Color, float[] Samples, int SampleRate) entry in ready)
            {
                string userId = entry.UserId;
                string name = entry.Name;
                string color = entry.Color;
                float[] samples = entry.Samples;
                int sampleRate = entry.SampleRate;

                _ = Task.Run(() => ProcessUtteranceAsync(userId, name, color, samples, sampleRate));
            }
        }

        #endregion

        #region Profanity

        private static readonly HttpClient profanityClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        private static readonly Dictionary<string, List<DateTime>> profanityFlags = new Dictionary<string, List<DateTime>>();
        private static readonly Dictionary<string, DateTime> lastToxicityReports = new Dictionary<string, DateTime>();
        private static readonly Dictionary<string, DateTime> lastMutes = new Dictionary<string, DateTime>();
        private static readonly object moderationLock = new object();
        private static readonly ConcurrentQueue<(string UserId, string Name, bool Mute, bool Report)> moderationActions = new ConcurrentQueue<(string, string, bool, bool)>();

        private static readonly string[] Slurs = new[]
        {
            "bmlnZ2Vy", "bmlnZ2E=", "ZmFnZ290", "ZmFn", "dHJhbm55", "cmV0YXJk", "cmV0YXJkZWQ=",
            "a2lrZQ==", "c3BpYw==", "Y2hpbms=", "d2V0YmFjaw==", "Y29vbg==", "ZHlrZQ=="
        }.Select(entry => Encoding.UTF8.GetString(Convert.FromBase64String(entry))).ToArray();

        private static async Task ProcessUtteranceAsync(string userId, string name, string color, float[] samples, int sampleRate)
        {
            string text = await TranscribeAudio(samples, sampleRate).ConfigureAwait(false);
            if (string.IsNullOrEmpty(text))
                return;

            if (CaptionsEnabled || OverheadEnabled)
                captions.Enqueue((userId, name, color, text));

            if (ProfanityReports || ProfanityMutes)
                await ModerateAsync(userId, name, text).ConfigureAwait(false);
        }

        private static async Task ModerateAsync(string userId, string name, string text)
        {
            if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(text))
                return;

            bool slur = ContainsSlur(text);
            bool profane = slur;

            try
            {
                using StringContent content = new StringContent(JsonConvert.SerializeObject(new Dictionary<string, string> { ["message"] = text }), Encoding.UTF8, "application/json");
                using HttpResponseMessage response = await profanityClient.PostAsync("https://vector.profanity.dev", content).ConfigureAwait(false);

                if (response.IsSuccessStatusCode)
                {
                    JObject json = JObject.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                    float score = json["score"]?.Value<float>() ?? 0f;
                    bool apiProfane = json["isProfanity"]?.Value<bool>() ?? false;
                    profane = profane || apiProfane || score >= 0.85f;
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            if (!profane)
                return;

            bool mute = false;
            bool report = false;
            DateTime now = DateTime.UtcNow;

            lock (moderationLock)
            {
                if (!profanityFlags.TryGetValue(userId, out List<DateTime> flags))
                    profanityFlags[userId] = flags = new List<DateTime>();

                flags.RemoveAll(time => (now - time).TotalMinutes >= 5d);
                flags.Add(now);

                if (slur || flags.Count >= 4)
                {
                    if (!lastToxicityReports.TryGetValue(userId, out DateTime lastReport) || (now - lastReport).TotalMinutes >= 5d)
                    {
                        lastToxicityReports[userId] = now;
                        report = ProfanityReports;
                    }
                }

                if (ProfanityMutes && (!lastMutes.TryGetValue(userId, out DateTime lastMute) || (now - lastMute).TotalSeconds >= 20d))
                {
                    lastMutes[userId] = now;
                    mute = true;
                }
            }

            if (mute || report)
                moderationActions.Enqueue((userId, name, mute, report));
        }

        private static bool ContainsSlur(string text)
        {
            string spaced = NormalizeSpeech(text, false);
            string compact = NormalizeSpeech(text, true);

            foreach (string slur in Slurs)
            {
                if (spaced.Contains(slur))
                    return true;

                if (slur.Length >= 5 && compact.Contains(slur))
                    return true;
            }

            return false;
        }

        private static string NormalizeSpeech(string text, bool compact)
        {
            StringBuilder builder = new StringBuilder(text.Length);

            foreach (char raw in text.ToLowerInvariant())
            {
                char mapped = raw;
                switch (raw)
                {
                    case '0': mapped = 'o'; break;
                    case '1': mapped = 'i'; break;
                    case '2': mapped = 'z'; break;
                    case '3': mapped = 'e'; break;
                    case '4': mapped = 'a'; break;
                    case '5': mapped = 's'; break;
                    case '6': mapped = 'g'; break;
                    case '7': mapped = 't'; break;
                    case '8': mapped = 'b'; break;
                    case '9': mapped = 'g'; break;
                    case '@': mapped = 'a'; break;
                    case '$': mapped = 's'; break;
                    case '!': mapped = 'i'; break;
                    case '|': mapped = 'i'; break;
                }

                if (mapped >= 'a' && mapped <= 'z')
                    builder.Append(mapped);
                else if (!compact && (mapped == ' ' || mapped == '-' || mapped == '_'))
                    builder.Append(' ');
            }

            return builder.ToString();
        }

        private static void DrainModeration()
        {
            while (moderationActions.TryDequeue(out (string UserId, string Name, bool Mute, bool Report) action))
            {
                if (action.Mute)
                {
                    GorillaPlayerScoreboardLine line = iiMenu.Extensions.Players.GetScoreboardLines(action.UserId).FirstOrDefault();

                    if (line != null && !line.muteButton.isOn)
                    {
                        line.muteButton.isOn = true;
                        line.PressButton(true, GorillaPlayerLineButton.ButtonType.Mute);
                        Notifications.Send($"<color=grey>[</color><color=purple>PROFANITY</color><color=grey>]</color> Muted {action.Name} for their language.");
                    }
                }

                if (action.Report)
                {
                    string reportName = string.IsNullOrEmpty(action.Name) ? "Player" : action.Name;
                    if (reportName.Length > 12)
                        reportName = reportName[..12];

                    GorillaPlayerScoreboardLine.ReportPlayer(action.UserId, GorillaPlayerLineButton.ButtonType.Toxicity, reportName);
                    Notifications.Send($"<color=grey>[</color><color=red>TOXICITY</color><color=grey>]</color> Reported {action.Name} for toxicity.");
                }
            }
        }

        #endregion
    }
}
