/*
 * ii's Stupid Menu  Backend/Telemetry.cs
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

using ExitGames.Client.Photon;
using iiMenu.Core;
using iiMenu.Modules;
using iiMenu.Patches;
using Photon.Pun;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.XR;
using Valve.Newtonsoft.Json;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace iiMenu.Backend
{
    /// <summary>
    /// Anonymous usage, crash and low-FPS telemetry (see https://iidk.online/policy/ sections 1.7 and 1.8).
    /// Sends no user IDs, names, room codes or IP addresses. Turn it off with the "Disable Usage Telemetry" setting
    /// or an iiMenu_DisableTelemetry.txt file in the menu folder.
    ///
    /// While running it keeps the last 60 seconds of network events and menu actions and saves a session snapshot to disk every few
    /// seconds. A clean quit deletes the snapshot. If one is found at startup the previous session crashed or was killed, so it is
    /// sent with the Unity log from the "Crash!!!" marker onward.
    /// </summary>
    [AddOnStart]
    public class Telemetry : MonoBehaviour
    {
        #region Constants
        private static string Endpoint => ServerData.ServerEndpoint;
        private const float EventWindow = 60f;
        private const int MaxEvents = 600;
        private const int MaxLogBytes = 48 * 1024;
        private const float SnapshotInterval = 5f;
        private const float ReportInterval = 600f;
        private const float FirstReportDelay = 90f;
        private const float LowFpsThreshold = 8f;
        private const int LowFpsSeconds = 4;
        private const float LowFpsCooldown = 600f;
        private const int MaxLowFpsReports = 3;

        private static string Dir => $"{PluginInfo.BaseDirectory}/Telemetry";
        private static string SessionFile => $"{Dir}/session.json";
        private static string PendingFile => $"{Dir}/pending-report.json";
        private static string UpdateMarker => $"{Dir}/update-pending.txt";
        private static string InstallFile => $"{Dir}/install.id";
        private static string DisableFile => $"{PluginInfo.BaseDirectory}/iiMenu_DisableTelemetry.txt";
        #endregion

        #region Recording (callable from anywhere)
        [JsonConverter(typeof(EventRecordWriter))]
        private class EventRecord
        {
            public float t;
            public string kind, name, actor, args;
            public object[] parts;
            public bool local, master;
            public int argc, maxStr;
        }

        private class EventRecordWriter : JsonConverter
        {
            public override bool CanConvert(Type type) => type == typeof(EventRecord);
            public override bool CanRead => false;
            public override object ReadJson(JsonReader reader, Type type, object existing, JsonSerializer serializer) => throw new NotSupportedException();

            public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
            {
                var e = (EventRecord)value;
                if (e.args == null && e.parts != null) e.args = FormatArgs(e.parts);

                writer.WriteStartObject();
                writer.WritePropertyName("t"); writer.WriteValue(Math.Round(e.t, 2));
                writer.WritePropertyName("kind"); writer.WriteValue(e.kind);
                writer.WritePropertyName("name"); writer.WriteValue(e.name);
                writer.WritePropertyName("actor"); writer.WriteValue(e.actor);
                writer.WritePropertyName("local"); writer.WriteValue(e.local);
                writer.WritePropertyName("master"); writer.WriteValue(e.master);
                writer.WritePropertyName("argc"); writer.WriteValue(e.argc);
                writer.WritePropertyName("maxStr"); writer.WriteValue(e.maxStr);
                writer.WritePropertyName("args"); writer.WriteValue(e.args);
                writer.WriteEndObject();
            }
        }

        private static readonly object Gate = new object();
        private static readonly Queue<EventRecord> Events = new Queue<EventRecord>();
        private static readonly Queue<float> ErrorTimes = new Queue<float>();
        private static readonly List<KeyValuePair<float, string>> Toggles = new List<KeyValuePair<float, string>>();
        private static readonly Dictionary<string, int> ErrorCounts = new Dictionary<string, int>();
        private static readonly Dictionary<string, int> ModuleCounts = new Dictionary<string, int>();
        private static readonly Dictionary<string, int> PatchCounts = new Dictionary<string, int>();
        private static readonly Dictionary<string, int> EventTally = new Dictionary<string, int>();
        private static readonly List<Dictionary<string, string>> UpdateEvents = new List<Dictionary<string, string>>();
        private static readonly int[] PerfOpen = new int[3];
        private static readonly int[] PerfClosed = new int[3];

        // Telemetry is never allowed to cost the game time. Everything here either takes a lock for a few instructions or copies
        // a little state; building, serializing, saving and sending reports happens on worker threads. Unity's own clock only works on
        // the main thread, and errors can be logged from anywhere, so a stopwatch is used instead.
        private static readonly Stopwatch Stopwatch = Stopwatch.StartNew();
        private static float Clock => (float)Stopwatch.Elapsed.TotalSeconds;
        private static readonly object FileGate = new object();
        private static volatile bool quitting;

        private static bool Disabled => ServerData.DisableTelemetry;
        private static readonly Regex DigitRuns = new Regex(@"\d+", RegexOptions.Compiled);
        private static readonly Regex RichTags = new Regex(@"<[^>]*>", RegexOptions.Compiled);

        private static readonly Dictionary<string, string> ModuleNames = new Dictionary<string, string>();
        private static readonly Dictionary<string, string> RpcNames = new Dictionary<string, string>();

        private static string ModuleName(string name) =>
            Cached(ModuleNames, name, raw => Normalize(RichTags.Replace(raw, ""), 64));

        private static string RpcName(string name) =>
            string.IsNullOrEmpty(name) ? "rpc:unknown" : Cached(RpcNames, name, raw => "rpc:" + NormalizeUncached(raw, 56, false));

        private static string Cached(Dictionary<string, string> cache, string key, Func<string, string> make)
        {
            lock (cache)
                if (cache.TryGetValue(key, out string cached))
                    return cached;

            string result = make(key);
            if (key.Length <= 200)
                lock (cache)
                {
                    if (cache.Count > 3000) cache.Clear();
                    cache[key] = result;
                }

            return result;
        }

        private static readonly string[] CodeNames = new string[256];
        private static string CodeName(byte code) => CodeNames[code] ?? (CodeNames[code] = $"code:{code}");

        private static readonly Dictionary<string, string> NormalizeCache = new Dictionary<string, string>();

        private static string Normalize(string text, int max, bool stripDigits = false)
        {
            if (string.IsNullOrEmpty(text)) return "unknown";

            string cacheKey = text.Length <= 200 ? (stripDigits ? "1" : "0") + max + ":" + text : null;
            if (cacheKey != null)
                lock (NormalizeCache)
                    if (NormalizeCache.TryGetValue(cacheKey, out string cached))
                        return cached;

            string result = NormalizeUncached(text, max, stripDigits);
            if (cacheKey != null)
                lock (NormalizeCache)
                {
                    if (NormalizeCache.Count > 3000) NormalizeCache.Clear();
                    NormalizeCache[cacheKey] = result;
                }

            return result;
        }

        private static string NormalizeUncached(string text, int max, bool stripDigits)
        {
            int newline = text.IndexOfAny(new[] { '\r', '\n' });
            if (newline >= 0) text = text.Substring(0, newline);
            if (stripDigits) text = DigitRuns.Replace(text, "0"); // groups errors that only differ by a number
            text = ReplaceUnsafe(text).Trim();
            if (text.Length > max) text = text.Substring(0, max);
            return text.Length == 0 ? "unknown" : text;
        }

        private static bool IsSafe(char c) =>
            (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == ' ' || c == '.' || c == ':' ||
            c == '+' || c == '(' || c == ')' || c == '/' || c == '-' || c == '[' || c == ']';

        // Each run of other characters becomes one underscore
        private static string ReplaceUnsafe(string text)
        {
            int i = 0;
            while (i < text.Length && IsSafe(text[i])) i++;
            if (i == text.Length) return text;

            var result = new StringBuilder(text, 0, i, text.Length);
            bool inRun = false;
            for (; i < text.Length; i++)
            {
                bool safe = IsSafe(text[i]);
                if (safe) result.Append(text[i]);
                else if (!inRun) result.Append('_');
                inRun = !safe;
            }
            return result.ToString();
        }

        private static void Bump(Dictionary<string, int> map, string key, int cap)
        {
            lock (Gate)
            {
                if (!map.ContainsKey(key) && map.Count >= cap) return;
                map.TryGetValue(key, out int n);
                map[key] = n + 1;
            }
        }

        public static void RecordError(string message, bool stripDigits = true)
        {
            if (Disabled) return;
            lock (Gate) ErrorTimes.Enqueue(Clock);
            Bump(ErrorCounts, Normalize(message, 80, stripDigits), 100);
        }

        // Swallowed exceptions are keyed by type and source line, so the line number is kept
        public static void RecordError(Exception exception, string file, int line) =>
            RecordError($"{exception.GetType().Name} in {Path.GetFileName(file)}:{line}", false);

        public static void RecordPatchFailure(string patch)
        {
            if (!Disabled) Bump(PatchCounts, Normalize(patch, 80), 50);
        }

        // Which optional features this install has touched this session. Only a fixed list of names is ever sent, never what was done in them.
        // The server keeps one yes/no per install per day to work out what share of users use each feature.
        private static readonly HashSet<string> Features = new HashSet<string>();

        public static void RecordFeature(string feature)
        {
            if (Disabled || string.IsNullOrEmpty(feature)) return;
            lock (Gate) Features.Add(feature);
        }

        public static void RecordModule(string name, bool legacy = false, bool detected = false)
        {
            if (Disabled || string.IsNullOrEmpty(name) || name.StartsWith(Libraries.Networking.Friends.EmojiPrefix)) return;

            if (legacy) RecordFeature("legacy_used");
            if (detected) RecordFeature("detected_used");
            switch (name)
            {
                case "Friends": RecordFeature("friends_opened"); break;
                case "Achievements": RecordFeature("achievements_opened"); break;
                case "Legacy Mods": RecordFeature("legacy_opened"); break;
                case "Detected Mods": RecordFeature("detected_opened"); break;
                case "Settings": RecordFeature("settings_opened"); break;
            }

            string clean = ModuleName(name);
            Bump(ModuleCounts, clean, 400);
            lock (Gate)
            {
                Toggles.Add(new KeyValuePair<float, string>(Clock, clean));
                if (Toggles.Count > 60) Toggles.RemoveAt(0);
                Push(new EventRecord { t = Clock, kind = "module", name = clean, local = true });
            }
        }

        private static bool updatePromptRecorded;
        public static void RecordUpdatePrompted()
        {
            if (Disabled || updatePromptRecorded) return;
            updatePromptRecorded = true; // once per session, however often the prompt is reshown
            AddUpdateEvent("prompted", null);
        }

        public static void RecordUpdateStarted()
        {
            if (Disabled) return;
            AddUpdateEvent("started", null);
            Task.Run(() =>
            {
                try
                {
                    Directory.CreateDirectory(Dir);
                    File.WriteAllText(UpdateMarker, PluginInfo.Version);
                }
                catch { /* the funnel is best effort */ }
            });
        }

        private static void AddUpdateEvent(string kind, string step)
        {
            lock (Gate)
            {
                var entry = new Dictionary<string, string> { ["event"] = kind };
                if (step != null) entry["step"] = step;
                UpdateEvents.Add(entry);
            }
        }

        // Outgoing network events (RPCs and raw events) the menu or game sends
        public static void RecordSent(byte code, object content)
        {
            if (Disabled || code == 201 || code == 206 || code == 205 || code == 208) return;
            try
            {
                string name = CodeName(code);
                int argc = 0, maxStr = 0;
                object[] parts = null;
                if (code == 200 && content is Hashtable table)
                {
                    if (table.TryGetValue((byte)0, out object rpc) && rpc is string rpcName) name = RpcName(rpcName);
                    if (table.TryGetValue((byte)4, out object payload) && payload is object[] array) parts = Summarize(array, out argc, out maxStr);
                }
                lock (Gate) Push(new EventRecord { t = Clock, kind = "sent", name = name, local = true, argc = argc, maxStr = maxStr, parts = parts });
            }
            catch { /* never let telemetry affect networking */ }
        }

        private static void Push(EventRecord record)
        {
            Events.Enqueue(record);
            float cutoff = record.t - EventWindow;
            while (Events.Count > 0 && (Events.Count > MaxEvents || Events.Peek().t < cutoff)) Events.Dequeue();
        }

        // Types and sizes of RPC arguments. Strings are only reported by length so no text leaves the machine.
        // Numbers stay boxed here and are turned into text by FormatArgs on the worker that writes the report.
        private static object[] Summarize(object[] array, out int argc, out int maxStr)
        {
            argc = array.Length;
            maxStr = 0;
            object[] parts = argc == 0 ? Array.Empty<object>() : new object[Math.Min(argc, 5)];
            for (int i = 0; i < array.Length; i++)
            {
                object a = array[i];
                if (a is string str && str.Length > maxStr) maxStr = str.Length;
                if (i >= parts.Length) continue;

                if (a == null) parts[i] = "null";
                else if (a is string text) parts[i] = LengthName(text.Length);
                else if (a is bool flag) parts[i] = flag ? "true" : "false";
                else if (a is IConvertible && !(a is char) && !(a is DateTime)) parts[i] = a is ValueType ? a : Convert.ToString(a, System.Globalization.CultureInfo.InvariantCulture);
                else if (a is Vector3) parts[i] = "V3";
                else if (a is Quaternion) parts[i] = "Q";
                else parts[i] = a.GetType();
            }
            return parts;
        }

        private static readonly string[] LengthNames = new string[256];
        private static string LengthName(int length) =>
            length >= LengthNames.Length ? "s" + length : LengthNames[length] ?? (LengthNames[length] = "s" + length);

        private static string FormatArgs(object[] parts)
        {
            var joined = new StringBuilder();
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i] as string ?? (parts[i] is Type type ? type.Name : Convert.ToString(parts[i], System.Globalization.CultureInfo.InvariantCulture));
                if (i > 0) joined.Append(',');
                joined.Append(part, 0, Math.Min(part.Length, 16));
            }
            return joined.Length == 0 ? "unknown" : NormalizeUncached(joined.ToString(), 120, false);
        }
        #endregion

        #region Opt-out
        public static void SetDisabled(bool disabled)
        {
            ServerData.DisableTelemetry = disabled;
            Task.Run(() =>
            {
                try
                {
                    Directory.CreateDirectory(PluginInfo.BaseDirectory);
                    if (disabled)
                    {
                        File.WriteAllText(DisableFile, "Delete this file or turn off 'Disable Usage Telemetry' to enable usage and crash telemetry again.");
                        lock (FileGate) TryDelete(SessionFile);
                    }
                    else if (File.Exists(DisableFile))
                        File.Delete(DisableFile);
                }
                catch { /* ignore file errors */ }
            });
        }
        #endregion

        #region Session
        private static Telemetry instance;
        private static string installId;
        private static readonly Dictionary<int, string> ActorLabels = new Dictionary<int, string>();

        // Filled in by the startup worker. Reports start once it is done.
        private static volatile bool startupReady;
        private static volatile bool installIsNew;
        private static volatile bool migratedBefore;
        private static volatile string[] otherMenus = Array.Empty<string>();
        private static Recovery recovery;

        private bool subscribed;
        private float nextSnapshot, nextReport = FirstReportDelay;
        private float fpsWindowStart, fpsFrames, lastFpsAverage = 60f;
        private int lowSeconds, lowFpsReports;
        private float lastLowFpsReport = -LowFpsCooldown;
        private readonly Queue<float> fpsHistory = new Queue<float>();
        private bool syncedToggle, disabledCleanup;
        private volatile bool snapshotBusy;

        private void Awake()
        {
            instance = this;
            fpsWindowStart = Time.unscaledTime;

            // Unity APIs are main thread only, so the worker gets what it needs from here
            string logDirectory = Application.persistentDataPath;

            // All the disk work of starting up runs on a worker. The previous session's leftovers are read first, before this
            // session writes its own snapshot over them.
            Task.Run(() =>
            {
                try { Directory.CreateDirectory(Dir); } catch { return; }

                try
                {
                    installId = LoadInstallId();
                    installIsNew = DateTime.UtcNow - File.GetCreationTimeUtc(InstallFile) < TimeSpan.FromDays(7);
                    migratedBefore = File.Exists(MigratedFile);
                    otherMenus = Preferences.FindExternalMenus();

                    if (!Disabled)
                    {
                        EvaluateUpdate();
                        recovery = LoadRecovery(installId, logDirectory);
                    }
                }
                catch { /* best effort */ }
                finally { startupReady = true; }
            });

            StartCoroutine(PostRecovery());
        }

        private static string LoadInstallId()
        {
            try
            {
                if (File.Exists(InstallFile))
                {
                    string id = File.ReadAllText(InstallFile).Trim();
                    if (Regex.IsMatch(id, "^[A-Za-z0-9-]{8,64}$")) return id;
                }
                string created = Guid.NewGuid().ToString("N");
                File.WriteAllText(InstallFile, created);
                return created;
            }
            catch { return Guid.NewGuid().ToString("N"); }
        }

        // Decide whether the last update attempt worked: the menu version changed or it did not
        private static void EvaluateUpdate()
        {
            try
            {
                if (!File.Exists(UpdateMarker)) return;
                string previous = File.ReadAllText(UpdateMarker).Trim();
                File.Delete(UpdateMarker);
                if (previous == PluginInfo.Version) AddUpdateEvent("failed", "version unchanged");
                else AddUpdateEvent("completed", null);
            }
            catch { /* ignore */ }
        }

        private void OnApplicationQuit()
        {
            if (quitting) return;

            lock (FileGate)
            {
                quitting = true;
                if (Disabled || !startupReady) return;

                try
                {
                    // Clean exit: keep the totals for the next launch (a request cannot finish while the game closes), drop the crash snapshot
                    Directory.CreateDirectory(Dir);
                    File.WriteAllText(PendingFile, JsonConvert.SerializeObject(BuildReport(Capture(true, false))));
                    TryDelete(SessionFile);
                }
                catch { /* ignore */ }
            }
        }

        private void Update()
        {
            float now = Clock;

            // Make the settings toggle match an opt-out that came from the file
            if (!syncedToggle && now > 10f)
            {
                syncedToggle = true;
                Manager.GetIndex("Disable Usage Telemetry")?.SetEnabled(Disabled, false);
            }

            if (Disabled)
            {
                if (!disabledCleanup)
                {
                    disabledCleanup = true;
                    Task.Run(() => { lock (FileGate) TryDelete(SessionFile); });
                }
                return;
            }

            disabledCleanup = false;

            TrySubscribe();
            TrackFps();

            if (!startupReady) return;

            if (now >= nextSnapshot)
            {
                nextSnapshot = now + SnapshotInterval;
                WriteSnapshot();
            }

            if (now >= nextReport)
            {
                nextReport = now + ReportInterval;
                State state = Capture(true, false);
                StartCoroutine(Post("/telemetry", () => BuildReport(state), null));
            }
        }

        private void TrySubscribe()
        {
            if (subscribed || PhotonNetwork.NetworkingClient == null) return;
            PhotonNetwork.NetworkingClient.EventReceived += OnEvent;
            subscribed = true;
        }

        private void OnDestroy()
        {
            if (subscribed && PhotonNetwork.NetworkingClient != null)
                PhotonNetwork.NetworkingClient.EventReceived -= OnEvent;
        }
        #endregion

        #region Incoming events
        private static string ActorLabel(int actor)
        {
            if (!PhotonNetwork.InRoom) ActorLabels.Clear();
            if (!ActorLabels.TryGetValue(actor, out string label))
                ActorLabels[actor] = label = "P" + (ActorLabels.Count + 1);
            return label;
        }

        private static bool TryIndex(object index, out int i)
        {
            if (!(index is byte value)) return int.TryParse(index?.ToString(), out i);
            i = value;
            return true;
        }

        private static void OnEvent(EventData data)
        {
            if (Disabled) return;
            try
            {
                byte code = data.Code;
                if (code == 201 || code == 205 || code == 206 || code == 208) return; // serialization and housekeeping

                string name = CodeName(code);
                int argc = 0, maxStr = 0;
                object[] parts = null;

                if (code == 200 && data.CustomData is Hashtable table)
                {
                    if (table.TryGetValue((byte)0, out object rpc) && rpc is string rpcName) name = RpcName(rpcName);
                    else if (table.TryGetValue((byte)5, out object index) && TryIndex(index, out int i) && PhotonNetwork.PhotonServerSettings != null && i >= 0 && i < PhotonNetwork.PhotonServerSettings.RpcList.Count)
                        name = RpcName(PhotonNetwork.PhotonServerSettings.RpcList[i]);
                    if (table.TryGetValue((byte)4, out object payload) && payload is object[] array) parts = Summarize(array, out argc, out maxStr);
                }

                int sender = data.Sender;
                bool local = PhotonNetwork.LocalPlayer != null && sender == PhotonNetwork.LocalPlayer.ActorNumber;
                bool master = PhotonNetwork.MasterClient != null && sender == PhotonNetwork.MasterClient.ActorNumber;

                lock (Gate)
                {
                    Push(new EventRecord
                    {
                        t = Clock, kind = code == 200 ? "rpc" : "event", name = name,
                        actor = sender > 0 ? ActorLabel(sender) : "srv", local = local, master = master, argc = argc, maxStr = maxStr, parts = parts
                    });
                    if (!local) Bump(EventTally, name, 80);
                }
            }
            catch { /* ignore malformed events */ }
        }
        #endregion

        #region FPS
        private void TrackFps()
        {
            fpsFrames++;
            float elapsed = Time.unscaledTime - fpsWindowStart;
            if (elapsed < 1f) return;

            float fps = fpsFrames / elapsed;
            fpsFrames = 0;
            fpsWindowStart = Time.unscaledTime;
            lastFpsAverage = fps;

            fpsHistory.Enqueue(fps);
            while (fpsHistory.Count > 30) fpsHistory.Dequeue();

            int bucket = fps < 30f ? 0 : fps <= 60f ? 1 : 2;
            lock (Gate) (Frontend.Settings.menu != null ? PerfOpen : PerfClosed)[bucket]++;

            // Loading screens and a minimized game are not real problems
            bool counts = Application.isFocused && Clock > 60f && Time.timeScale > 0f;
            lowSeconds = counts && fps < LowFpsThreshold ? lowSeconds + 1 : 0;

            if (lowSeconds >= LowFpsSeconds && lowFpsReports < MaxLowFpsReports && Clock - lastLowFpsReport > LowFpsCooldown)
            {
                lowFpsReports++;
                lastLowFpsReport = Clock;
                lowSeconds = 0;
                if (startupReady)
                {
                    State state = Capture(false, true);
                    StartCoroutine(Post("/telemetry/crash", () => BuildCrashReport(state, "lowfps", null), null));
                }
            }
        }
        #endregion

        #region Reports
        private static string Store => Frontend.Settings.IsSteam ? "steam" : "quest";
        private static string Mode => XRSettings.isDeviceActive ? "vr" : "pc";

        private static object Tally(Dictionary<string, int> map, string key, int max) =>
            map.OrderByDescending(p => p.Value).Take(max).Select(p => new Dictionary<string, object> { [key] = p.Key, ["n"] = p.Value }).ToList();

        private static List<string> ActiveModules()
        {
            var list = new List<string>();
            foreach (var category in Manager.modules)
            {
                if (category.Key == "Plugin Settings" || category.Key == "Temporary Category") continue;
                foreach (Module module in category.Value)
                    if (module != null && module.enabled && !module.label && list.Count < 200)
                        list.Add(ModuleName(module.name));
            }
            return list;
        }

        private static string MigratedFile => $"{Dir}/migrated.txt";

        // The menu was used before: the preferences of another menu migrated into this one
        public static void RecordMigration()
        {
            if (Disabled) return;
            RecordFeature("migrated_prefs");
            migratedBefore = true;
            Task.Run(() =>
            {
                try { Directory.CreateDirectory(Dir); File.WriteAllText(MigratedFile, "1"); } catch { /* best effort */ }
            });
        }

        // Features touched so far, plus states that are true without any click: Menu Networking on, being a new install (under a
        // week old), the current theme, and whether this machine used or migrated from Qubit, Poison or Seralyth. Nothing here reads
        // the disk: the startup worker already did.
        private static List<string> FeatureList()
        {
            List<string> list;
            lock (Gate) list = new List<string>(Features);

            try
            {
                if (Manager.GetIndex("Menu Networking")?.enabled == true) list.Add("menu_networking");
                if (installIsNew) list.Add("new_install");

                string theme = Manager.GetIndex("Custom Menu Theme")?.enabled == true
                    ? "Custom"
                    : Frontend.Settings.themeType >= 0 && Frontend.Settings.themeType < Modules.Categories.Settings.Themes.Count
                        ? Modules.Categories.Settings.Themes[Frontend.Settings.themeType].Name
                        : null;
                if (!string.IsNullOrEmpty(theme)) list.Add("theme:" + Normalize(theme, 32));

                foreach (string folder in otherMenus)
                    switch (folder)
                    {
                        case "Qubit": list.Add("prev_qubit"); break;
                        case "Poison": list.Add("prev_poison"); break;
                        case "SeralythMenu": list.Add("prev_seralyth"); break;
                    }

                if (migratedBefore) list.Add("migrated_prefs");
            }
            catch { /* the list is best effort */ }
            return list;
        }

        // Everything a report needs, copied on the main thread (cheap) so the report itself can be built, serialized and saved anywhere.
        private class State
        {
            public float uptime;
            public double fpsMin;
            public string id, version, gameVersion, store, mode, platform;
            public Dictionary<string, int> errors, modules, patches, events;
            public List<Dictionary<string, string>> updates;
            public int[] perfOpen, perfClosed;
            public List<string> features, active;
            public EventRecord[] eventLog;
            public KeyValuePair<float, string>[] toggles;
            public int errorRate, patchErrors;
            public Dictionary<string, object> room, hardware;
            public long monoMb, gcMb, gpuMb;
        }

        private static Dictionary<string, object> hardwareCache;

        private State Capture(bool reset, bool forCrash)
        {
            float now = Clock;
            var state = new State
            {
                uptime = now, id = installId, version = Normalize(PluginInfo.Version, 24), gameVersion = Normalize(Application.version, 24),
                store = Store, mode = Mode, platform = PluginInfo.Platform, features = FeatureList(), active = ActiveModules(), patchErrors = PatchHandler.PatchErrors,
                fpsMin = fpsHistory.Count > 0 ? Math.Round(fpsHistory.Min(), 1) : lastFpsAverage
            };

            if (forCrash)
            {
                state.room = Room();
                state.hardware = hardwareCache ?? (hardwareCache = Hardware());
                state.monoMb = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / (1024 * 1024);
                state.gcMb = GC.GetTotalMemory(false) / (1024 * 1024);
                try { state.gpuMb = UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / (1024 * 1024); } catch { /* ignore */ }
            }

            lock (Gate)
            {
                state.errors = new Dictionary<string, int>(ErrorCounts);
                state.modules = new Dictionary<string, int>(ModuleCounts);
                state.patches = new Dictionary<string, int>(PatchCounts);
                state.events = new Dictionary<string, int>(EventTally);
                state.updates = UpdateEvents.ToList();
                state.perfOpen = (int[])PerfOpen.Clone();
                state.perfClosed = (int[])PerfClosed.Clone();

                if (forCrash)
                {
                    while (Events.Count > 0 && Events.Peek().t < now - EventWindow) Events.Dequeue();
                    while (ErrorTimes.Count > 0 && ErrorTimes.Peek() < now - 10f) ErrorTimes.Dequeue();

                    state.eventLog = Events.ToArray();
                    state.toggles = Toggles.Where(t => t.Key >= now - EventWindow).ToArray();
                    state.errorRate = ErrorTimes.Count;
                }

                if (reset)
                {
                    ErrorCounts.Clear(); ModuleCounts.Clear(); PatchCounts.Clear(); EventTally.Clear(); UpdateEvents.Clear();
                    Array.Clear(PerfOpen, 0, 3); Array.Clear(PerfClosed, 0, 3);
                }
            }

            return state;
        }

        private static Dictionary<string, object> BuildReport(State s) =>
            new Dictionary<string, object>
            {
                ["v"] = 1, ["install"] = s.id, ["version"] = s.version, ["gameVersion"] = s.gameVersion, ["store"] = s.store, ["platform"] = s.platform, ["mode"] = s.mode,
                ["errors"] = Tally(s.errors, "key", 50), ["modules"] = Tally(s.modules, "name", 400), ["features"] = s.features, ["patches"] = Tally(s.patches, "name", 50),
                ["events"] = Tally(s.events, "name", 40), ["active"] = s.active, ["updates"] = s.updates,
                ["perf"] = new Dictionary<string, int[]> { ["open"] = s.perfOpen, ["closed"] = s.perfClosed }
            };

        // Hardware never changes, so it is read once (these are main thread only Unity calls)
        private static Dictionary<string, object> Hardware()
        {
            long vram = 0;
            try { vram = SystemInfo.graphicsMemorySize; } catch { /* ignore */ }
            return new Dictionary<string, object>
            {
                ["os"] = Normalize(SystemInfo.operatingSystem, 60), ["cpu"] = Normalize(SystemInfo.processorType, 60), ["gpu"] = Normalize(SystemInfo.graphicsDeviceName, 60),
                ["gpuDriver"] = Normalize(SystemInfo.graphicsDeviceVersion, 80), ["headset"] = Normalize(XRSettings.loadedDeviceName, 40),
                ["ramMb"] = SystemInfo.systemMemorySize, ["vramMb"] = vram
            };
        }

        // The process lookup is the slow part of this, so it runs where the report is built
        private static Dictionary<string, object> Memory(State s)
        {
            long working = 0;
            try { using (Process p = Process.GetCurrentProcess()) working = p.WorkingSet64 / (1024 * 1024); } catch { /* ignore */ }
            return new Dictionary<string, object> { ["workingSetMb"] = working, ["monoMb"] = s.monoMb, ["gcMb"] = s.gcMb, ["gpuMb"] = s.gpuMb };
        }

        private static Dictionary<string, object> Room()
        {
            bool inRoom = PhotonNetwork.InRoom;
            return new Dictionary<string, object>
            {
                ["inRoom"] = inRoom, ["players"] = inRoom ? PhotonNetwork.CurrentRoom.PlayerCount : 0,
                ["gamemode"] = inRoom ? Normalize(iiMenu.Core.Networking.GameMode ?? "", 40) : "", ["region"] = inRoom ? Normalize(PhotonNetwork.CloudRegion ?? "", 12) : "",
                ["ping"] = inRoom ? PhotonNetwork.GetPing() : 0, ["master"] = inRoom && PhotonNetwork.IsMasterClient
            };
        }

        // The state a crash or low-FPS report carries. Written to disk repeatedly, so a crash still leaves the last copy behind.
        private static Dictionary<string, object> BuildCrashReport(State s, string kind, string log) =>
            new Dictionary<string, object>
            {
                ["v"] = 1, ["kind"] = kind, ["install"] = s.id, ["version"] = s.version, ["gameVersion"] = s.gameVersion,
                ["store"] = s.store, ["platform"] = s.platform, ["mode"] = s.mode, ["uptime"] = (int)s.uptime, ["fpsMin"] = s.fpsMin,
                ["patchErrors"] = s.patchErrors, ["errorRate"] = s.errorRate,
                ["hw"] = s.hardware, ["mem"] = Memory(s), ["room"] = s.room, ["modules"] = s.active,
                ["toggles"] = s.toggles.Select(t => new Dictionary<string, object> { ["t"] = Math.Round(t.Key, 2), ["name"] = t.Value }).ToList(),
                ["events"] = s.eventLog,
                ["log"] = log ?? ""
            };

        // The main thread only copies state. Building the report, writing it and moving the file happen on a worker.
        private void WriteSnapshot()
        {
            if (snapshotBusy) return;
            snapshotBusy = true;

            State state = Capture(false, true);
            Task.Run(() =>
            {
                try
                {
                    var snapshot = new Dictionary<string, object> { ["crash"] = BuildCrashReport(state, "unclean", ""), ["tally"] = BuildReport(state) };

                    lock (FileGate)
                    {
                        if (quitting || Disabled) return;

                        string temp = SessionFile + ".tmp";
                        using (var text = new StreamWriter(temp))
                            JsonSerializer.CreateDefault().Serialize(text, snapshot);
                        if (File.Exists(SessionFile)) File.Delete(SessionFile);
                        File.Move(temp, SessionFile);
                    }
                }
                catch { /* disk full or locked: skip this snapshot */ }
                finally { snapshotBusy = false; }
            });
        }
        #endregion

        #region Crash recovery
        // Unity moves the last run's log to Player-prev.log when the game starts
        private static string ReadCrashLog(string directory, out bool markerFound)
        {
            markerFound = false;
            try
            {
                string path = Path.Combine(directory, "Player-prev.log");
                if (!File.Exists(path)) return "";

                string text;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    text = reader.ReadToEnd();

                int marker = text.LastIndexOf("Crash!!!", StringComparison.Ordinal);
                if (marker >= 0)
                {
                    markerFound = true;
                    text = string.Join("\n", text.Substring(marker).Split('\n').Where(line => line.Trim().Length > 0 && !(line.Contains("SymType:") && line.Contains("(result:"))));
                }
                else
                {
                    string[] lines = text.Split('\n');
                    text = string.Join("\n", lines.Skip(Math.Max(0, lines.Length - 60)));
                }

                return Scrub(text.Length > MaxLogBytes ? text.Substring(0, MaxLogBytes) : text);
            }
            catch { return ""; }
        }

        // Bounded repeats only, so a strange log cannot make these backtrack for long (this runs on a worker, but still)
        private static readonly (Regex pattern, string replacement)[] ScrubRules =
        {
            (new Regex(@"[A-Za-z]:\\Users\\[^\\\s""'<>|]{1,64}", RegexOptions.IgnoreCase | RegexOptions.Compiled), @"C:\Users\<user>"),
            (new Regex(@"/(home|Users)/[^/\s""']{1,64}", RegexOptions.Compiled), "/$1/<user>"),
            (new Regex(@"(https?://[^\s?""'<>]{1,300})\?[^\s""'<>]*", RegexOptions.IgnoreCase | RegexOptions.Compiled), "$1?<query>"),
            (new Regex(@"[\w.+-]{1,64}@[\w-]{1,63}\.[\w.-]{1,128}", RegexOptions.Compiled), "<email>"),
            (new Regex(@"\b(?:\d{1,3}\.){3}\d{1,3}\b", RegexOptions.Compiled), "<ip>"),
            (new Regex(@"\b(?:[0-9a-fA-F]{1,4}:){3,7}[0-9a-fA-F]{1,4}\b", RegexOptions.Compiled), "<ip>"),
            (new Regex(@"\b7656119\d{10}\b", RegexOptions.Compiled), "<steamid>"),
        };

        private static readonly Regex HexId = new Regex(@"\b[0-9A-F]{14,16}\b", RegexOptions.Compiled);
        private static readonly Regex LongToken = new Regex(@"[A-Za-z0-9_-]{32,}", RegexOptions.Compiled);

        private static string Scrub(string text)
        {
            foreach ((Regex pattern, string replacement) in ScrubRules)
                text = pattern.Replace(text, replacement);

            // An id is a run of hex that has both a digit and a letter in it
            text = HexId.Replace(text, m => Regex.IsMatch(m.Value, "[0-9]") && Regex.IsMatch(m.Value, "[A-F]") ? "<id>" : m.Value);
            return LongToken.Replace(text, "<token>");
        }

        // What the last session left behind, read from disk and scrubbed on a worker
        private class Recovery
        {
            public Dictionary<string, object> pending, crash, tally;
        }

        private static Recovery LoadRecovery(string id, string logDirectory)
        {
            var result = new Recovery();

            if (File.Exists(PendingFile))
            {
                try { result.pending = JsonConvert.DeserializeObject<Dictionary<string, object>>(File.ReadAllText(PendingFile)); } catch { /* corrupt, drop it */ }
                if (result.pending != null) result.pending["install"] = id;
                else TryDelete(PendingFile);
            }

            if (!File.Exists(SessionFile)) return result;

            // The snapshot survived, so the last session did not exit cleanly
            Dictionary<string, object> snapshot = null;
            try { snapshot = JsonConvert.DeserializeObject<Dictionary<string, object>>(File.ReadAllText(SessionFile)); } catch { /* corrupt */ }
            lock (FileGate) TryDelete(SessionFile);
            if (snapshot == null || !snapshot.ContainsKey("crash")) return result;

            result.crash = JsonConvert.DeserializeObject<Dictionary<string, object>>(snapshot["crash"].ToString());
            string log = ReadCrashLog(logDirectory, out bool markerFound);
            result.crash["kind"] = markerFound ? "crash" : "unclean";
            result.crash["log"] = log;
            result.crash["install"] = id;

            if (snapshot.TryGetValue("tally", out object tally) && tally != null)
            {
                result.tally = JsonConvert.DeserializeObject<Dictionary<string, object>>(tally.ToString());
                result.tally["install"] = id;
            }

            return result;
        }

        private IEnumerator PostRecovery()
        {
            // Give the game a moment to finish loading before doing network work
            yield return new WaitForSecondsRealtime(20f);
            while (!startupReady) yield return null;
            if (Disabled || recovery == null) yield break;

            Recovery found = recovery;
            recovery = null;

            if (found.pending != null)
            {
                bool ok = false;
                yield return Post("/telemetry", () => found.pending, success => ok = success);
                if (ok) Task.Run(() => TryDelete(PendingFile));
            }

            if (found.crash != null)
                yield return Post("/telemetry/crash", () => found.crash, null);

            if (found.tally != null)
                yield return Post("/telemetry", () => found.tally, null);
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { /* ignore */ }
        }
        #endregion

        #region Network
        // The report is turned into JSON on a worker, and the request is sent by Unity's own asynchronous web request,
        // so the game only ever waits a frame at a time.
        private static IEnumerator Post(string path, Func<object> build, Action<bool> done)
        {
            if (Disabled) { done?.Invoke(false); yield break; }

            Task<byte[]> work = Task.Run(() => Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(build())));
            while (!work.IsCompleted) yield return null;

            if (work.IsFaulted || work.IsCanceled) { done?.Invoke(false); yield break; }

            using UnityWebRequest request = new UnityWebRequest(Endpoint + path, "POST");
            request.uploadHandler = new UploadHandlerRaw(work.Result);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = 20;
            yield return request.SendWebRequest();

            done?.Invoke(request.result == UnityWebRequest.Result.Success);
        }
        #endregion
    }
}
