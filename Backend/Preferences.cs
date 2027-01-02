/*
 * ii's Stupid Menu  Backend/Preferences.cs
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

using Photon.Pun;
using iiMenu.Core;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Modules;
using iiMenu.Modules.Categories;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Valve.Newtonsoft.Json;
using static iiMenu.Core.Security;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Modules.Manager;
using Soundboard = iiMenu.Modules.Categories.Sound.Soundboard;

namespace iiMenu.Backend
{
    public static class Preferences
    {
        private const string FileName = "iiMenu_Preferences.json";
        private const string LegacyFileName = "iiMenu_Preferences.txt";
        internal static bool DisableAutoSave = false;

        private const int MinWriteIntervalMs = 250;

        public class SavedButtonState
        {
            public bool? enabled;
            public object value;
            public string rebindKey;
        }

        public class RgbColor
        {
            public byte r;
            public byte g;
            public byte b;

            public RgbColor() { }

            public RgbColor(Color c)
            {
                r = ToByte(c.r);
                g = ToByte(c.g);
                b = ToByte(c.b);
            }

            private static byte ToByte(float channel) =>
                (byte)Mathf.Clamp(Mathf.Round(channel * 255f), 0f, 255f);

            public Color32 ToColor32() => new Color32(r, g, b, 255);
        }

        public class CustomThemeData
        {
            public RgbColor[] background;
            public RgbColor[] buttonDisabled;
            public RgbColor[] buttonEnabled;
            public RgbColor textTitle;
            public RgbColor textDisabled;
            public RgbColor textEnabled;

            // Pre-multipoint save format; only read by Background/ButtonDisabled/ButtonEnabled below to migrate old saves.
            public RgbColor backgroundFirst, backgroundSecond;
            public RgbColor buttonDisabledFirst, buttonDisabledSecond;
            public RgbColor buttonEnabledFirst, buttonEnabledSecond;

            [JsonIgnore]
            public RgbColor[] Background => background ?? (backgroundFirst != null ? new[] { backgroundFirst, backgroundSecond } : null);
            [JsonIgnore]
            public RgbColor[] ButtonDisabled => buttonDisabled ?? (buttonDisabledFirst != null ? new[] { buttonDisabledFirst, buttonDisabledSecond } : null);
            [JsonIgnore]
            public RgbColor[] ButtonEnabled => buttonEnabled ?? (buttonEnabledFirst != null ? new[] { buttonEnabledFirst, buttonEnabledSecond } : null);
        }

        public class PreferencesData
        {
            public Dictionary<string, SavedButtonState> buttons = new Dictionary<string, SavedButtonState>();
            public List<string> favorites = new List<string>();
            public Dictionary<string, List<string>> customCategories = new Dictionary<string, List<string>>();
            public List<string> quickActions = new List<string>();
            public List<string> skipButtons = new List<string>();
            public List<string> warnedButtons = new List<string>();
            public List<string> shaderExtras = new List<string>();
            public Dictionary<string, List<string>> modBindings = new Dictionary<string, List<string>>();
            public Dictionary<string, string> sounds = new Dictionary<string, string>();
            public bool? disableLocalSoundboard;
            public string oldId;
            public CustomThemeData customTheme;
            public Dictionary<string, object> misc = new Dictionary<string, object>();
        }

        public static string JsonPath => Path.Combine(PluginInfo.BaseDirectory, FileName);
        public static string LegacyPath => Path.Combine(PluginInfo.BaseDirectory, LegacyFileName);

        private static PreferencesData _cache;

        private static readonly Stopwatch _writeClock = Stopwatch.StartNew();
        private static long _lastWriteMs = long.MinValue / 2;
        private static bool _writePending;

        private static readonly object _writerGate = new object();
        private static Task _writer = Task.CompletedTask;
        private static PreferencesData _queued;
        private static KeyValuePair<string, SavedButtonState>[] _queuedButtons;
        private static bool _writing;

        public static bool IsApplyingPreferences { get; private set; }

        public static void RunWithoutSaving(Action action)
        {
            if (action == null) return;

            bool previous = IsApplyingPreferences;
            IsApplyingPreferences = true;
            try { ReloadOnce(action); }
            finally
            {
                if (!previous)
                {
                    try { Modules.Categories.Presets.FinishShaderSettings(); }
                    catch (Exception e) { Logs.Log("Error applying shader settings: " + e.Message); }
                }
                IsApplyingPreferences = previous;
            }
        }

        private static PreferencesData BuildFullSnapshot()
        {
            var data = new PreferencesData();

            foreach (Module[] buttonList in Manager.modules.Values)
            {
                foreach (Module b in buttonList)
                {
                    if (b.detected || b.excludeFromSave || b.label)
                        continue;

                    var state = ToSavedState(b);
                    if (state != null)
                        data.buttons[b.name] = state;
                }
            }

            data.favorites = favorites.ToList();
            data.customCategories = Modules.Categories.CustomCategories.Export();
            data.quickActions = quickActions.ToList();
            data.skipButtons = skipButtons.ToList();
            data.warnedButtons = warnedButtons.ToList();
            data.shaderExtras = Modules.Categories.Presets.ShaderExtras.ToList();
            data.modBindings = ModBindings.ToDictionary(kv => kv.Key, kv => kv.Value);

            data.disableLocalSoundboard = Soundboard.disableLocalSoundboard;
            data.customTheme = Modules.Categories.Settings.ExportCustomTheme();
            data.oldId = Important.oldId ?? "";

            data.misc["pageButtonType"] = pageButtonType;
            data.misc["themeType"] = themeType;
            data.misc["fontCycle"] = fontCycle;
            data.misc["playTime"] = (int)MathF.Ceiling(playTime);
            data.misc["userId"] = PhotonNetwork.LocalPlayer?.UserId ?? "null";

            return data;
        }

        private static SavedButtonState ToSavedState(Module b)
        {
            bool hasValue = b.isSetting && b.value != null;
            bool hasRebind = !string.IsNullOrEmpty(b.rebindKey);
            bool hasEnabledInfo = b.isTogglable;

            return !hasEnabledInfo && !hasValue && !hasRebind
                ? null
                : new SavedButtonState
                {
                    enabled = (b.enabled || Modules.Classes.Minigames.MiniPause.IsPaused(b) && !Modules.Classes.Minigames.MiniPause.Lent(b)) && !b.borrowed,
                    value = b.value,
                    rebindKey = b.rebindKey
                };
        }

        // Everything but the buttons, which the worker rebuilds from an array: filling a dictionary costs too much on the main thread
        private static PreferencesData CopyForWriter(PreferencesData data) => new PreferencesData
        {
            buttons = data.buttons,
            favorites = data.favorites,
            customCategories = data.customCategories,
            quickActions = data.quickActions,
            skipButtons = data.skipButtons,
            warnedButtons = data.warnedButtons,
            shaderExtras = data.shaderExtras,
            modBindings = data.modBindings.ToDictionary(kv => kv.Key, kv => kv.Value?.ToList()),
            sounds = data.sounds,
            disableLocalSoundboard = data.disableLocalSoundboard,
            oldId = data.oldId,
            customTheme = data.customTheme,
            misc = data.misc
        };

        private static void WriteToDisk(PreferencesData data)
        {
            string temp = JsonPath + ".tmp";
            using (var stream = new FileStream(temp, FileMode.Create))
            using (var text = new StreamWriter(stream))
            {
                JsonSerializer.CreateDefault(new JsonSerializerSettings { Formatting = Formatting.Indented }).Serialize(text, data);
                text.Flush();
                stream.Flush(true);
            }

            if (!File.Exists(JsonPath))
            {
                File.Move(temp, JsonPath);
                return;
            }

            try { File.Replace(temp, JsonPath, null); }
            catch (Exception) { File.Copy(temp, JsonPath, true); }
        }

        private static void WriteQueued()
        {
            while (true)
            {
                PreferencesData data;
                KeyValuePair<string, SavedButtonState>[] buttons;
                lock (_writerGate)
                {
                    data = _queued;
                    buttons = _queuedButtons;
                    _queued = null;
                    _queuedButtons = null;
                    if (data == null)
                    {
                        _writing = false;
                        return;
                    }
                }

                try
                {
                    data.buttons = new Dictionary<string, SavedButtonState>(buttons);
                    WriteToDisk(data);
                }
                catch (Exception e) { Logs.Log("Error writing preferences: " + e.Message); }
            }
        }

        private static void FlushNow()
        {
            if (_cache == null) return;

            PreferencesData data = CopyForWriter(_cache);
            KeyValuePair<string, SavedButtonState>[] buttons = _cache.buttons.ToArray();
            lock (_writerGate)
            {
                _queued = data;
                _queuedButtons = buttons;
                if (!_writing)
                {
                    _writing = true;
                    _writer = Task.Run(WriteQueued);
                }
            }

            _lastWriteMs = _writeClock.ElapsedMilliseconds;
            _writePending = false;
        }

        private static void FinishWrites()
        {
            FlushPendingWrites();
            _writer.Wait();
        }

        private static void RequestWrite()
        {
            if (_cache == null || DisableAutoSave) return;

            long elapsed = _writeClock.ElapsedMilliseconds - _lastWriteMs;
            if (elapsed >= MinWriteIntervalMs)
            {
                FlushNow();
            }
            else
            {
                _writePending = true;
            }
        }

        public static void FlushPendingWrites()
        {
            if (_writePending)
                FlushNow();
        }

        public static void Save()
        {
            if (IsApplyingPreferences) return;

            try
            {
                _cache = BuildFullSnapshot();
                FlushNow();
            }
            catch (Exception e) { Logs.Log("Error saving preferences: " + e.Message); }
        }

        public static void SaveButton(Module b)
        {
            if (IsApplyingPreferences) return;
            if (b == null || b.detected || b.excludeFromSave)
                return;

            try
            {
                _cache ??= BuildFullSnapshot();

                var state = ToSavedState(b);
                if (state != null)
                    _cache.buttons[b.name] = state;
                else
                    _cache.buttons.Remove(b.name);

                RequestWrite();
            }
            catch (Exception e) { Logs.Log($"Error saving button '{b.name}': " + e.Message); }
        }

        public static void SaveCustomTheme(CustomThemeData theme)
        {
            if (IsApplyingPreferences) return;

            try
            {
                _cache ??= BuildFullSnapshot();
                _cache.customTheme = theme;
                FlushNow();
            }
            catch (Exception e) { Logs.Log("Error saving custom theme: " + e.Message); }
        }

        public static CustomThemeData GetCustomTheme() => _cache?.customTheme;

        public static string ExportToText() =>
            JsonConvert.SerializeObject(BuildFullSnapshot(), Formatting.None);

        public static string ExportPreset()
        {
            PreferencesData data = BuildFullSnapshot();
            data.misc.Remove("playTime");
            data.misc.Remove("userId");
            data.oldId = "";
            return JsonConvert.SerializeObject(data, Formatting.Indented);
        }

        public static void ImportFromText(string json)
        {
            try
            {
                var data = ParseJson(json);
                Apply(data);
                Save();
            }
            catch (Exception e) { Logs.Log("Error importing preferences from text: " + e.Message); }
        }

        private static PreferencesData savedData;
        private static DateTime savedDataTime;

        public static bool IsSavedEnabled(string buttonText)
        {
            try
            {
                if (File.Exists(JsonPath))
                {
                    DateTime written = File.GetLastWriteTimeUtc(JsonPath);
                    if (written != savedDataTime)
                    {
                        savedData = ParseJson(File.ReadAllText(JsonPath));
                        savedDataTime = written;
                    }

                    return savedData
                        ?.buttons?.TryGetValue(buttonText, out SavedButtonState state) == true && state.enabled == true;
                }

                if (File.Exists(LegacyPath))
                    return File.ReadLines(LegacyPath).First().Split(";;").Contains(buttonText);
            }
            catch (Exception e) { Logs.Log($"Error reading saved state of {buttonText}: {e.Message}"); }

            return false;
        }

        // Folders in the Gorilla Tag folder where other menus keep their preferences
        private static readonly string[] ExternalMenuFolders = { "SeralythMenu", "Poison", "Qubit" };

        /// <summary>The names of the other menus that have preferences that ImportExternal can read.</summary>
        public static string[] FindExternalMenus()
        {
            try
            {
                return ExternalMenuFolders
                    .Where(folder =>
                    {
                        string directory = Path.Combine(Files.GetGamePath(), folder);
                        return Directory.Exists(directory) && Directory.GetFiles(directory, "*Preferences*.json").Length > 0;
                    })
                    .ToArray();
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
                return Array.Empty<string>();
            }
        }

        /// <summary>
        /// Turns on every mod that was enabled in another menu and copies its layout settings.
        /// </summary>
        public static void ImportExternal()
        {
            try
            {
                var imported = new List<string>();
                int enabledMods = 0;

                foreach (string folder in ExternalMenuFolders)
                {
                    string directory = Path.Combine(Files.GetGamePath(), folder);
                    if (!Directory.Exists(directory))
                        continue;

                    foreach (string path in Directory.GetFiles(directory, "*Preferences*.json"))
                    {
                        int count = ImportExternalFile(path);
                        if (count < 0)
                            continue;

                        enabledMods += count;
                        imported.Add(folder);
                    }
                }

                if (imported.Count == 0)
                {
                    Notifications.SendFormat("red", "ERROR", $"No preferences found in {string.Join(", ", ExternalMenuFolders)}.");
                    return;
                }

                Save();
                Telemetry.RecordMigration();
                Notifications.SendFormat("green", "SUCCESS", $"Imported {enabledMods} mods from {string.Join(", ", imported.Distinct())}.");
            }
            catch (Exception exception)
            {
                Logs.LogError($"Error importing external preferences: {exception.Message}");
            }
        }

        /// <returns>The number of mods that were turned on, or -1 if the file couldn't be read.</returns>
        private static int ImportExternalFile(string path)
        {
            PreferencesData data;
            try
            {
                data = ParseJson(File.ReadAllText(path));
            }
            catch (Exception exception)
            {
                Logs.Log($"Could not read preferences at '{path}': {exception.Message}");
                return -1;
            }

            if (data == null)
                return -1;

            int enabledMods = 0;
            RunWithoutSaving(() =>
            {
                if (data.misc != null)
                {
                    if (data.misc.TryGetValue("pageButtonType", out object pageButtons)) pageButtonType = SafeInt(pageButtons, pageButtonType);
                    if (data.misc.TryGetValue("themeType", out object theme)) themeType = SafeInt(theme, themeType);
                    if (data.misc.TryGetValue("fontCycle", out object font)) fontCycle = SafeInt(font, fontCycle);
                }

                foreach (KeyValuePair<string, SavedButtonState> saved in data.buttons ?? new Dictionary<string, SavedButtonState>())
                {
                    Module module = Manager.GetIndex(saved.Key);
                    if (module == null || module.label || !module.isTogglable)
                        continue;

                    if (saved.Value.enabled == true && !module.enabled)
                    {
                        Toggle(module.name);
                        enabledMods++;
                    }
                }
            });

            Logs.Log($"Imported {enabledMods} mods from '{path}'.");
            return enabledMods;
        }

        private static readonly JsonSerializerSettings TolerantSettings = new JsonSerializerSettings
        {
            Error = (sender, args) =>
            {
                Logs.LogError($"Skipped bad preference at '{args.ErrorContext.Path}': {args.ErrorContext.Error.Message}");
                args.ErrorContext.Handled = true;
            }
        };

        private static PreferencesData ParseJson(string json) =>
            JsonConvert.DeserializeObject<PreferencesData>(json, TolerantSettings);

        private static void BackupCorruptPreferences()
        {
            try { File.Copy(JsonPath, JsonPath + ".corrupt", true); }
            catch (Exception e) { Logs.Log("Could not back up corrupt preferences: " + e.Message); }
        }

        /// <summary>Applies a config from someone else. The current preferences are saved to the Backups folder first.</summary>
        public static bool ImportShared(string json)
        {
            try
            {
                PreferencesData data = ParseJson(json);
                if (data?.buttons == null || data.buttons.Count == 0)
                    return false;

                data.misc = null;
                data.oldId = "";
                foreach (string name in data.buttons.Keys.Where(name => Manager.GetIndex(name) is Module module && (module.detected || module.warning)).ToArray())
                    data.buttons.Remove(name);

                Directory.CreateDirectory($"{PluginInfo.BaseDirectory}/Backups");
                File.WriteAllText($"{PluginInfo.BaseDirectory}/Backups/{CurrentTimestamp().Replace(":", ".")}.json", ExportToText());

                Apply(data);
                Save();
                return true;
            }
            catch (Exception e)
            {
                Logs.LogError("Error importing a shared config: " + e.Message);
                return false;
            }
        }

        public static void Load()
        {
            try
            {
                FinishWrites();

                if (!File.Exists(JsonPath))
                {
                    if (File.Exists(LegacyPath))
                    {
                        MigrateLegacy();
                        hasLoadedPreferences = true;
                        return;
                    }

                    hasLoadedPreferences = true;
                    return;
                }

                PreferencesData data = savedData != null && savedDataTime == File.GetLastWriteTimeUtc(JsonPath) ? savedData : null;
                savedData = null;
                savedDataTime = default;
                if (data == null)
                {
                    string json = File.ReadAllText(JsonPath);
                    try { data = ParseJson(json); }
                    catch
                    {
                        BackupCorruptPreferences();
                        throw;
                    }

                    if (data == null && !string.IsNullOrWhiteSpace(json))
                        BackupCorruptPreferences();
                }

                Apply(data);
            }
            catch (Exception e) { Logs.Log("Error loading preferences: " + e.Message); }

            hasLoadedPreferences = true;
        }

        private static void Apply(PreferencesData data)
        {
            if (data == null)
            {
                Logs.Log("preferences not found!");
                return;
            }

            var stale = new List<string>();
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var times = new List<(double time, string name)>();
            RunWithoutSaving(() =>
            {
                try { Modules.Categories.Settings.Panic(); }
                catch (Exception e) { Logs.Log("error resetting menu: " + e.Message); }

                Modules.Categories.Presets.ShaderExtras.Clear();
                Modules.Categories.Presets.ShaderExtras.UnionWith(data.shaderExtras ?? new List<string>());

                foreach (KeyValuePair<string, SavedButtonState> kv in data.buttons ?? new Dictionary<string, SavedButtonState>())
                {
                    Module b = Manager.GetIndex(kv.Key);
                    if (b == null)
                    {
                        Logs.LogError($"could not find button '{kv.Key}', so we just gonna remove it from preferences.");
                        stale.Add(kv.Key);
                        continue;
                    }

                    object previousValue = b.value;
                    double started = timer.Elapsed.TotalMilliseconds;
                    try
                    {
                        if (!string.IsNullOrEmpty(kv.Value.rebindKey))
                            b.rebindKey = kv.Value.rebindKey;

                        if (kv.Value.enabled == true && b.isTogglable && !b.enabled && !b.label)
                            Toggle(b.name);

                        if (b.isSetting && kv.Value.value != null)
                        {
                            b.value = kv.Value.value;
                            b.onValueChanged?.Invoke();
                        }
                    }
                    catch (Exception e)
                    {
                        b.value = previousValue;
                        Logs.Log($"Failed to restore button '{kv.Key}' (value type: {kv.Value?.value?.GetType().Name}, value: {kv.Value?.value}): {e.Message}");
                    }

                    times.Add((timer.Elapsed.TotalMilliseconds - started, b.name));
                }

                foreach (var key in stale)
                    data.buttons.Remove(key);

                try
                {
                    favorites.Clear();
                    favorites.AddRange(data.favorites ?? new List<string>());

                    quickActions.Clear();
                    quickActions.AddRange(data.quickActions ?? new List<string>());

                    skipButtons.Clear();
                    warnedButtons.Clear();
                    warnedButtons.AddRange(data.warnedButtons ?? new List<string>());
                    skipButtons.AddRange(data.skipButtons ?? new List<string>());
                }
                catch (Exception e) { Logs.Log("Error restoring favorites/quickActions/skipButtons: " + e.Message); }

                try { Modules.Categories.CustomCategories.Import(data.customCategories); }
                catch (Exception e) { Logs.Log("Error restoring custom categories: " + e.Message); }

                try
                {
                    ModBindings.Clear();
                    foreach (var kv in data.modBindings ?? new Dictionary<string, List<string>>())
                        ModBindings[kv.Key] = kv.Value;
                }
                catch (Exception e) { Logs.Log("Error restoring mod bindings: " + e.Message); }

                try
                {
                    if (data.disableLocalSoundboard.HasValue)
                        Soundboard.disableLocalSoundboard = data.disableLocalSoundboard.Value;

                    Module disableLocalBtn = Manager.GetIndex("Disable Local Soundboard");
                    if (disableLocalBtn != null)
                        disableLocalBtn.enabled = Soundboard.disableLocalSoundboard;
                }
                catch (Exception e) { Logs.Log("Error restoring sound settings: " + e.Message); }

                try
                {
                    if (!string.IsNullOrEmpty(data.oldId))
                        Important.oldId = data.oldId;
                }
                catch (Exception e) { Logs.Log("Error restoring oldId: " + e.Message); }

                try
                {
                    if (data.misc != null)
                    {
                        if (data.misc.TryGetValue("playTime", out object pt)) playTime = SafeInt(pt, (int)playTime);

                        if (data.misc.TryGetValue("userId", out object uid) && uid is string uidStr && !string.IsNullOrEmpty(uidStr) && uidStr != "null")
                            Important.oldId = uidStr;
                    }
                }
                catch (Exception e) { Logs.Log("Error restoring misc settings: " + e.Message); }

                try { Modules.Categories.Settings.ApplyMenuTemplate(Modules.Categories.Settings.menuTemplateIndex); }
                catch (Exception e) { Logs.Log("Error applying menu template: " + e.Message); }

                try
                {
                    if (data.customTheme != null && Manager.GetIndex("Custom Menu Theme")?.enabled == true)
                        Modules.Categories.Settings.ApplyTheme(data.customTheme);
                }
                catch (Exception e) { Logs.Log("Error applying custom theme: " + e.Message); }
            });

            Logs.Log($"Preferences applied in {timer.ElapsedMilliseconds} ms, slowest: " + string.Join(", ", times.OrderByDescending(entry => entry.time).Take(8).Select(entry => $"{entry.name} {entry.time:0} ms")));

            try
            {
                var liveSnapshot = BuildFullSnapshot();
                var merged = new PreferencesData
                {
                    buttons = new Dictionary<string, SavedButtonState>(liveSnapshot.buttons)
                };

                if (data.buttons != null)
                {
                    foreach (var kv in data.buttons)
                    {
                        if (Manager.GetIndex(kv.Key) != null && !merged.buttons.ContainsKey(kv.Key))
                            merged.buttons[kv.Key] = kv.Value;
                    }
                }

                merged.favorites = liveSnapshot.favorites;
                merged.customCategories = liveSnapshot.customCategories;
                merged.quickActions = liveSnapshot.quickActions;
                merged.warnedButtons = liveSnapshot.warnedButtons;
                merged.shaderExtras = liveSnapshot.shaderExtras;
                merged.skipButtons = liveSnapshot.skipButtons;
                merged.modBindings = liveSnapshot.modBindings;
                merged.sounds = liveSnapshot.sounds;
                merged.disableLocalSoundboard = liveSnapshot.disableLocalSoundboard;
                merged.customTheme = liveSnapshot.customTheme;
                merged.oldId = liveSnapshot.oldId;
                merged.misc = liveSnapshot.misc;

                _cache = merged;
            }
            catch (Exception e)
            {
                Logs.Log("Error applying preferences: " + e.Message);
            }
        }

        private static int SafeInt(object value, int fallback)
        {
            try { return Convert.ToInt32(value); }
            catch { return fallback; }
        }

        private static void MigrateLegacy()
        {
            try
            {
                Logs.Log("Migrating legacy preferences");

                string text = File.ReadAllText(LegacyPath);

                RunWithoutSaving(() => Modules.Categories.Settings.LoadPreferencesFromText(text));

                _cache = BuildFullSnapshot();
                FlushNow();
                FinishWrites();

                File.Move(LegacyPath, LegacyPath + ".migrated");
            }
            catch (Exception e) { Logs.Log("Error migrating legacy preferences: " + e.Message); }
        }

        public static IEnumerator DelayLoadPreferences()
        {
            yield return new WaitForSeconds(1);
            Modules.Categories.Settings.LoadPreferences();
        }
        public static bool hasLoadedPreferences;
        public static float loadPreferencesTime;
        public static float autoSaveDelay = Time.time + 60f;
        public static bool backupPreferences;
        public static int preferenceBackupCount;

        [RunOnLaunch(LaunchPriority.Preferences)]
        public static void LoadWithRetry()
        {
            loadPreferencesTime = Time.time;
            Application.quitting -= FinishWrites;
            Application.quitting += FinishWrites;
            try
            {
                Modules.Categories.Settings.LoadPreferences();
            }
            catch (Exception exc)
            {
                Logs.LogError(
                $"Error with Settings.LoadPreferences() at {exc.StackTrace}: {exc.Message}");

                Coroutines.instance.StartCoroutine(DelayLoadPreferences());
            }
        }

        public static void RetryLoad()
        {
            try
            {
                if (!hasLoadedPreferences && Time.time > loadPreferencesTime + 5f)
                {
                    loadPreferencesTime = Time.time;

                    try
                    {
                        Logs.Log("Loading preferences due to load errors");
                        Modules.Categories.Settings.LoadPreferences();
                    }
                    catch
                    {
                        Logs.Log("Could not load preferences");
                    }
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void BackupPeriodically()
        {
            try
            {
                if (_writePending && _writeClock.ElapsedMilliseconds - _lastWriteMs >= MinWriteIntervalMs)
                    FlushNow();

                if (Time.time > autoSaveDelay && !Lockdown)
                {
                    autoSaveDelay = Time.time + 60f;
                    if (backupPreferences)
                    {
                        if (preferenceBackupCount >= 5)
                        {
                            string path = $"{PluginInfo.BaseDirectory}/Backups/{CurrentTimestamp().Replace(":", ".")}.json";
                            PreferencesData data = CopyForWriter(BuildFullSnapshot());
                            Task.Run(() =>
                            {
                                try { File.WriteAllText(path, JsonConvert.SerializeObject(data, Formatting.None)); }
                                catch (Exception swallowed) { Logs.Debug(swallowed); }
                            });
                            preferenceBackupCount = 0;
                        }

                        preferenceBackupCount++;
                    }
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        [RunOnLaunch(LaunchPriority.DonationState)]
        public static void LoadDonationState()
        {
            acceptedDonations = Bootstrapper.FirstLaunch || File.Exists($"{PluginInfo.BaseDirectory}/iiMenu_HideDonationButton.txt");
        }
    }
}
