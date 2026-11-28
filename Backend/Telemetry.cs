/*
 * ii's Stupid Menu  Backend/Telemetry.cs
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
        private const string Endpoint = ServerData.ServerEndpoint;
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
        private class EventRecord
        {
            public float t;
            public string kind, name, actor, args;
            public bool local, master;
            public int argc, maxStr;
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

        private static bool Disabled => ServerData.DisableTelemetry;
        private static readonly Regex DigitRuns = new Regex(@"\d+", RegexOptions.Compiled);
        private static readonly Regex UnsafeChars = new Regex(@"[^A-Za-z0-9_ .:+()/\-]+", RegexOptions.Compiled);

        private static string Normalize(string text, int max, bool stripDigits = false)
        {
            if (string.IsNullOrEmpty(text)) return "unknown";
            int newline = text.IndexOfAny(new[] { '\r', '\n' });
            if (newline >= 0) text = text.Substring(0, newline);
            if (stripDigits) text = DigitRuns.Replace(text, "0"); // groups errors that only differ by a number
            text = UnsafeChars.Replace(text, "_").Trim();
            if (text.Length > max) text = text.Substring(0, max);
            return text.Length == 0 ? "unknown" : text;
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
            lock (Gate) ErrorTimes.Enqueue(Time.realtimeSinceStartup);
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
            if (Disabled || string.IsNullOrEmpty(name)) return;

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

            string clean = Normalize(name, 64);
            Bump(ModuleCounts, clean, 400);
            lock (Gate)
            {
                Toggles.Add(new KeyValuePair<float, string>(Time.realtimeSinceStartup, clean));
                if (Toggles.Count > 60) Toggles.RemoveAt(0);
                Push(new EventRecord { t = Time.realtimeSinceStartup, kind = "module", name = clean, local = true });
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
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(UpdateMarker, PluginInfo.Version);
            }
            catch { /* the funnel is best effort */ }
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
                string name = $"code:{code}";
                int argc = 0, maxStr = 0;
                string args = null;
                if (code == 200 && content is Hashtable table)
                {
                    if (table.TryGetValue((byte)0, out object rpc) && rpc is string rpcName) name = "rpc:" + Normalize(rpcName, 56);
                    if (table.TryGetValue((byte)4, out object payload) && payload is object[] array) Summarize(array, out argc, out maxStr, out args);
                }
                lock (Gate) Push(new EventRecord { t = Time.realtimeSinceStartup, kind = "sent", name = name, local = true, argc = argc, maxStr = maxStr, args = args });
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
        private static void Summarize(object[] array, out int argc, out int maxStr, out string args)
        {
            argc = array?.Length ?? 0;
            maxStr = 0;
            var parts = new List<string>();
            if (array != null)
                for (int i = 0; i < array.Length; i++)
                {
                    object a = array[i];
                    string part;
                    if (a == null) part = "null";
                    else if (a is string str) { part = "s" + str.Length; if (str.Length > maxStr) maxStr = str.Length; }
                    else if (a is bool flag) part = flag ? "true" : "false";
                    else if (a is IConvertible && !(a is char) && !(a is DateTime)) part = Convert.ToString(a, System.Globalization.CultureInfo.InvariantCulture);
                    else if (a is Vector3) part = "V3";
                    else if (a is Quaternion) part = "Q";
                    else part = a.GetType().Name;
                    if (i < 5) parts.Add(part.Length > 16 ? part.Substring(0, 16) : part);
                }
            args = Normalize(string.Join(",", parts), 120);
        }
        #endregion

        #region Opt-out
        public static void SetDisabled(bool disabled)
        {
            ServerData.DisableTelemetry = disabled;
            try
            {
                Directory.CreateDirectory(PluginInfo.BaseDirectory);
                if (disabled)
                {
                    File.WriteAllText(DisableFile, "Delete this file or turn off 'Disable Usage Telemetry' to enable usage and crash telemetry again.");
                    if (File.Exists(SessionFile)) File.Delete(SessionFile);
                }
                else if (File.Exists(DisableFile))
                    File.Delete(DisableFile);
            }
            catch { /* ignore file errors */ }
        }
        #endregion

        #region Session
        private static Telemetry instance;
        private static string installId;
        private static readonly Dictionary<int, string> ActorLabels = new Dictionary<int, string>();

        private bool subscribed;
        private float nextSnapshot, nextReport = FirstReportDelay;
        private float fpsWindowStart, fpsFrames, lastFpsAverage = 60f;
        private int lowSeconds, lowFpsReports;
        private float lastLowFpsReport = -LowFpsCooldown;
        private readonly Queue<float> fpsHistory = new Queue<float>();
        private bool syncedToggle, shuttingDown;

        private void Awake()
        {
            instance = this;
            try { Directory.CreateDirectory(Dir); } catch { return; }

            installId = LoadInstallId();
            if (Disabled) return;

            EvaluateUpdate();
            StartCoroutine(RecoverPreviousSession());
            fpsWindowStart = Time.unscaledTime;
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
            if (shuttingDown) return;
            shuttingDown = true;
            if (Disabled) return;

            try
            {
                // Clean exit: keep the totals for the next launch (a request cannot finish while the game closes), drop the crash snapshot
                Directory.CreateDirectory(Dir);
                File.WriteAllText(PendingFile, JsonConvert.SerializeObject(BuildReport(true)));
                if (File.Exists(SessionFile)) File.Delete(SessionFile);
            }
            catch { /* ignore */ }
        }

        private void Update()
        {
            float now = Time.realtimeSinceStartup;

            // Make the settings toggle match an opt-out that came from the file
            if (!syncedToggle && now > 10f)
            {
                syncedToggle = true;
                Manager.GetIndex("Disable Usage Telemetry")?.SetEnabled(Disabled, false);
            }

            if (Disabled)
            {
                try { if (File.Exists(SessionFile)) File.Delete(SessionFile); } catch { /* ignore */ }
                return;
            }

            TrySubscribe();
            TrackFps();

            if (now >= nextSnapshot)
            {
                nextSnapshot = now + SnapshotInterval;
                WriteSnapshot();
            }

            if (now >= nextReport)
            {
                nextReport = now + ReportInterval;
                StartCoroutine(Post("/telemetry", BuildReport(true), null));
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

        private static void OnEvent(EventData data)
        {
            if (Disabled) return;
            try
            {
                byte code = data.Code;
                if (code == 201 || code == 205 || code == 206 || code == 208) return; // serialization and housekeeping

                string name = $"code:{code}";
                int argc = 0, maxStr = 0;
                string args = null;

                if (code == 200 && data.CustomData is Hashtable table)
                {
                    if (table.TryGetValue((byte)0, out object rpc) && rpc is string rpcName) name = "rpc:" + Normalize(rpcName, 56);
                    else if (table.TryGetValue((byte)5, out object index) && int.TryParse(index?.ToString(), out int i) && PhotonNetwork.PhotonServerSettings != null && i >= 0 && i < PhotonNetwork.PhotonServerSettings.RpcList.Count)
                        name = "rpc:" + Normalize(PhotonNetwork.PhotonServerSettings.RpcList[i], 56);
                    if (table.TryGetValue((byte)4, out object payload) && payload is object[] array) Summarize(array, out argc, out maxStr, out args);
                }

                int sender = data.Sender;
                bool local = PhotonNetwork.LocalPlayer != null && sender == PhotonNetwork.LocalPlayer.ActorNumber;
                bool master = PhotonNetwork.MasterClient != null && sender == PhotonNetwork.MasterClient.ActorNumber;

                lock (Gate)
                {
                    Push(new EventRecord
                    {
                        t = Time.realtimeSinceStartup, kind = code == 200 ? "rpc" : "event", name = name,
                        actor = sender > 0 ? ActorLabel(sender) : "srv", local = local, master = master, argc = argc, maxStr = maxStr, args = args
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
            bool counts = Application.isFocused && Time.realtimeSinceStartup > 60f && Time.timeScale > 0f;
            lowSeconds = counts && fps < LowFpsThreshold ? lowSeconds + 1 : 0;

            if (lowSeconds >= LowFpsSeconds && lowFpsReports < MaxLowFpsReports && Time.realtimeSinceStartup - lastLowFpsReport > LowFpsCooldown)
            {
                lowFpsReports++;
                lastLowFpsReport = Time.realtimeSinceStartup;
                lowSeconds = 0;
                StartCoroutine(Post("/telemetry/crash", BuildCrashReport("lowfps", null), null));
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
                        list.Add(Normalize(module.name, 64));
            }
            return list;
        }

        // Which other menus left preferences on this machine, read once. Only a yes/no per menu is ever sent.
        private static string[] otherMenus;
        private static string MigratedFile => $"{Dir}/migrated.txt";

        // The menu was used before: the preferences of another menu migrated into this one
        public static void RecordMigration()
        {
            if (Disabled) return;
            RecordFeature("migrated_prefs");
            try { Directory.CreateDirectory(Dir); File.WriteAllText(MigratedFile, "1"); } catch { /* best effort */ }
        }

        // Features touched so far, plus states that are true without any click: Menu Networking on, being a new install (under a
        // week old), the current theme, and whether this machine used or migrated from Qubit, Poison or Seralyth.
        private static List<string> FeatureList()
        {
            var list = new List<string>(Features);
            try
            {
                if (Manager.GetIndex("Menu Networking")?.enabled == true) list.Add("menu_networking");
                if (DateTime.UtcNow - File.GetCreationTimeUtc(InstallFile) < TimeSpan.FromDays(7)) list.Add("new_install");

                string theme = Manager.GetIndex("Custom Menu Theme")?.enabled == true
                    ? "Custom"
                    : Frontend.Settings.themeType >= 0 && Frontend.Settings.themeType < Modules.Categories.Settings.Themes.Count
                        ? Modules.Categories.Settings.Themes[Frontend.Settings.themeType].Name
                        : null;
                if (!string.IsNullOrEmpty(theme)) list.Add("theme:" + Normalize(theme, 32));

                if (otherMenus == null) otherMenus = Preferences.FindExternalMenus();
                foreach (string folder in otherMenus)
                    switch (folder)
                    {
                        case "Qubit": list.Add("prev_qubit"); break;
                        case "Poison": list.Add("prev_poison"); break;
                        case "SeralythMenu": list.Add("prev_seralyth"); break;
                    }

                if (File.Exists(MigratedFile)) list.Add("migrated_prefs");
            }
            catch { /* the list is best effort */ }
            return list;
        }

        private Dictionary<string, object> BuildReport(bool reset)
        {
            lock (Gate)
            {
                var report = new Dictionary<string, object>
                {
                    ["v"] = 1, ["install"] = installId, ["version"] = Normalize(PluginInfo.Version, 24), ["gameVersion"] = Normalize(Application.version, 24),
                    ["store"] = Store, ["mode"] = Mode,
                    ["errors"] = Tally(ErrorCounts, "key", 50), ["modules"] = Tally(ModuleCounts, "name", 400), ["features"] = FeatureList(), ["patches"] = Tally(PatchCounts, "name", 50),
                    ["events"] = Tally(EventTally, "name", 40), ["active"] = ActiveModules(), ["updates"] = UpdateEvents.ToList(),
                    ["perf"] = new Dictionary<string, int[]> { ["open"] = (int[])PerfOpen.Clone(), ["closed"] = (int[])PerfClosed.Clone() }
                };

                if (reset)
                {
                    ErrorCounts.Clear(); ModuleCounts.Clear(); PatchCounts.Clear(); EventTally.Clear(); UpdateEvents.Clear();
                    Array.Clear(PerfOpen, 0, 3); Array.Clear(PerfClosed, 0, 3);
                }
                return report;
            }
        }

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

        private static Dictionary<string, object> Memory()
        {
            long working = 0, gpu = 0;
            try { using (Process p = Process.GetCurrentProcess()) working = p.WorkingSet64 / (1024 * 1024); } catch { /* ignore */ }
            try { gpu = UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / (1024 * 1024); } catch { /* ignore */ }
            return new Dictionary<string, object>
            {
                ["workingSetMb"] = working, ["monoMb"] = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / (1024 * 1024),
                ["gcMb"] = GC.GetTotalMemory(false) / (1024 * 1024), ["gpuMb"] = gpu
            };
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
        private Dictionary<string, object> BuildCrashReport(string kind, string log)
        {
            float now = Time.realtimeSinceStartup;
            lock (Gate)
            {
                while (Events.Count > 0 && Events.Peek().t < now - EventWindow) Events.Dequeue();
                while (ErrorTimes.Count > 0 && ErrorTimes.Peek() < now - 10f) ErrorTimes.Dequeue();

                return new Dictionary<string, object>
                {
                    ["v"] = 1, ["kind"] = kind, ["install"] = installId, ["version"] = Normalize(PluginInfo.Version, 24), ["gameVersion"] = Normalize(Application.version, 24),
                    ["store"] = Store, ["mode"] = Mode, ["uptime"] = (int)now,
                    ["fpsMin"] = fpsHistory.Count > 0 ? Math.Round(fpsHistory.Min(), 1) : lastFpsAverage,
                    ["patchErrors"] = PatchHandler.PatchErrors, ["errorRate"] = ErrorTimes.Count,
                    ["hw"] = Hardware(), ["mem"] = Memory(), ["room"] = Room(), ["modules"] = ActiveModules(),
                    ["toggles"] = Toggles.Where(t => t.Key >= now - EventWindow).Select(t => new Dictionary<string, object> { ["t"] = Math.Round(t.Key, 2), ["name"] = t.Value }).ToList(),
                    ["events"] = Events.Select(e => new Dictionary<string, object>
                    {
                        ["t"] = Math.Round(e.t, 2), ["kind"] = e.kind, ["name"] = e.name, ["actor"] = e.actor, ["local"] = e.local, ["master"] = e.master,
                        ["argc"] = e.argc, ["maxStr"] = e.maxStr, ["args"] = e.args
                    }).ToList(),
                    ["log"] = log ?? ""
                };
            }
        }

        private void WriteSnapshot()
        {
            try
            {
                var snapshot = new Dictionary<string, object> { ["crash"] = BuildCrashReport("unclean", ""), ["tally"] = BuildReport(false) };
                string temp = SessionFile + ".tmp";
                File.WriteAllText(temp, JsonConvert.SerializeObject(snapshot));
                if (File.Exists(SessionFile)) File.Delete(SessionFile);
                File.Move(temp, SessionFile);
            }
            catch { /* disk full or locked: skip this snapshot */ }
        }
        #endregion

        #region Crash recovery
        // Unity moves the last run's log to Player-prev.log when the game starts
        private static string ReadCrashLog(out bool markerFound)
        {
            markerFound = false;
            try
            {
                string path = Path.Combine(Application.persistentDataPath, "Player-prev.log");
                if (!File.Exists(path)) return "";

                string text;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    text = reader.ReadToEnd();

                int marker = text.LastIndexOf("Crash!!!", StringComparison.Ordinal);
                if (marker >= 0)
                {
                    markerFound = true;
                    text = text.Substring(marker);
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

        private static readonly (Regex pattern, string replacement)[] ScrubRules =
        {
            (new Regex(@"[A-Za-z]:\\Users\\[^\\\s""'<>|]+", RegexOptions.IgnoreCase | RegexOptions.Compiled), @"C:\Users\<user>"),
            (new Regex(@"/(home|Users)/[^/\s""']+", RegexOptions.Compiled), "/$1/<user>"),
            (new Regex(@"(https?://[^\s?""'<>]+)\?[^\s""'<>]*", RegexOptions.IgnoreCase | RegexOptions.Compiled), "$1?<query>"),
            (new Regex(@"[\w.+-]+@[\w-]+\.[\w.-]+", RegexOptions.Compiled), "<email>"),
            (new Regex(@"\b(?:\d{1,3}\.){3}\d{1,3}\b", RegexOptions.Compiled), "<ip>"),
            (new Regex(@"\b(?:[0-9a-fA-F]{1,4}:){3,7}[0-9a-fA-F]{1,4}\b", RegexOptions.Compiled), "<ip>"),
            (new Regex(@"\b7656119\d{10}\b", RegexOptions.Compiled), "<steamid>"),
            (new Regex(@"\b(?=[0-9A-F]*[0-9])(?=[0-9A-F]*[A-F])[0-9A-F]{14,16}\b", RegexOptions.Compiled), "<id>"),
            (new Regex(@"\b[A-Za-z0-9_-]{32,}\b", RegexOptions.Compiled), "<token>")
        };

        private static string Scrub(string text)
        {
            foreach ((Regex pattern, string replacement) in ScrubRules)
                text = pattern.Replace(text, replacement);
            return text;
        }

        private IEnumerator RecoverPreviousSession()
        {
            // Give the game a moment to finish loading before doing disk and network work
            yield return new WaitForSecondsRealtime(20f);
            if (Disabled) yield break;

            if (File.Exists(PendingFile))
            {
                Dictionary<string, object> pending = null;
                try { pending = JsonConvert.DeserializeObject<Dictionary<string, object>>(File.ReadAllText(PendingFile)); } catch { /* corrupt, drop it */ }
                if (pending != null) pending["install"] = installId;
                bool ok = pending == null;
                if (pending != null) yield return Post("/telemetry", pending, success => ok = success);
                if (ok) TryDelete(PendingFile);
            }

            if (!File.Exists(SessionFile)) yield break;

            // The snapshot survived, so the last session did not exit cleanly
            Dictionary<string, object> snapshot = null;
            try { snapshot = JsonConvert.DeserializeObject<Dictionary<string, object>>(File.ReadAllText(SessionFile)); } catch { /* corrupt */ }
            TryDelete(SessionFile);
            if (snapshot == null || !snapshot.ContainsKey("crash")) yield break;

            Dictionary<string, object> crash = JsonConvert.DeserializeObject<Dictionary<string, object>>(snapshot["crash"].ToString());
            string log = ReadCrashLog(out bool markerFound);
            crash["kind"] = markerFound ? "crash" : "unclean";
            crash["log"] = log;
            crash["install"] = installId;
            yield return Post("/telemetry/crash", crash, null);

            if (snapshot.TryGetValue("tally", out object tally) && tally != null)
            {
                var tallyReport = JsonConvert.DeserializeObject<Dictionary<string, object>>(tally.ToString());
                tallyReport["install"] = installId;
                yield return Post("/telemetry", tallyReport, null);
            }
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { /* ignore */ }
        }
        #endregion

        #region Network
        private static IEnumerator Post(string path, object payload, Action<bool> done)
        {
            if (Disabled) { done?.Invoke(false); yield break; }

            string json;
            try { json = JsonConvert.SerializeObject(payload); }
            catch { done?.Invoke(false); yield break; }

            using UnityWebRequest request = new UnityWebRequest(Endpoint + path, "POST");
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = 20;
            yield return request.SendWebRequest();

            done?.Invoke(request.result == UnityWebRequest.Result.Success);
        }
        #endregion
    }
}
