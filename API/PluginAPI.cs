/*
 * ii's Stupid Menu  API/PluginAPI.cs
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

using iiMenu.Core;
using Photon.Pun;
using Valve.Newtonsoft.Json;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Interface;
using iiMenu.Modules;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Module = iiMenu.Modules.Module;

/*
 * STABLE PLUGIN API (namespace iiMenu.API)
 *
 * Plugins must only touch types in this namespace. Everything else in the menu is internal
 * and may change in any release.
 *
 * Rules:
 *   - Additive changes only: new members, new optional parameters, new types.
 *   - Never rename, remove or change the signature of anything here. Deprecate with [Obsolete] instead.
 *   - Any addition bumps PluginApi.Version, so plugins can declare the minimum they need.
 */

namespace iiMenu.API
{
    public static class PluginApi
    {
        /// <summary>Current API version. Plugins declare the version they were built against.</summary>
        public const int Version = 1;
    }

    /// <summary>Marks the plugin entry class. The class must derive from <see cref="PluginBase"/>.</summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class PluginAttribute : Attribute
    {
        public string Name { get; }
        public string Description { get; }

        /// <summary>Minimum <see cref="PluginApi.Version"/> the plugin needs.</summary>
        public int ApiVersion { get; set; } = 1;

        public PluginAttribute(string name, string description = "")
        {
            Name = name;
            Description = description;
        }
    }

    /// <summary>A button. Fields are plain on purpose: set what you need in an object initializer.</summary>
    public sealed class PluginButton
    {
        public string Name;
        /// <summary>Text shown on the button. Defaults to <see cref="Name"/>. Rich text allowed.</summary>
        public string Label;
        public string Tooltip = "This button doesn't have a tooltip.";

        /// <summary>true: toggles on/off. false: runs <see cref="OnClick"/> once per press.</summary>
        public bool Toggle = true;

        /// <summary>Toggle buttons: runs every frame while enabled.</summary>
        public Action OnTick;
        /// <summary>Non-toggle buttons: runs once when pressed.</summary>
        public Action OnClick;
        /// <summary>Toggle buttons: runs once when switched on.</summary>
        public Action OnEnabled;
        /// <summary>Toggle buttons: runs once when switched off.</summary>
        public Action OnDisabled;

        internal Module Module;

        /// <summary>Whether a toggle button is currently on. Settable once the button has been added.</summary>
        public bool Enabled
        {
            get => Module != null && Module.enabled;
            set { if (Module != null) Module.enabled = value; }
        }

        /// <summary>Changes the displayed text after the button was added.</summary>
        public void SetLabel(string label)
        {
            Label = label;
            if (Module != null) Module.displayName = label;
        }
    }

    /// <summary>Controller input, wrapped so plugins don't depend on menu internals.</summary>
    public static class PluginInput
    {
        public static float LeftTrigger => Controllers.leftTrigger;
        public static float RightTrigger => Controllers.rightTrigger;
        public static bool LeftGrab => Controllers.leftGrab;
        public static bool RightGrab => Controllers.rightGrab;
    }

    /// <summary>Read-only snapshot of any button in the menu (menu's own or other plugins').</summary>
    public sealed class ButtonInfo
    {
        public string Name { get; internal set; }
        public string Label { get; internal set; }
        public string Tooltip { get; internal set; }
        public string Category { get; internal set; }
        public bool Toggle { get; internal set; }
        public bool Enabled { get; internal set; }

        internal static ButtonInfo From(string category, Module m) => new ButtonInfo
        {
            Name = m.name, Label = m.RenderName, Tooltip = m.toolTip,
            Category = category, Toggle = m.isTogglable, Enabled = m.enabled
        };
    }

    /// <summary>Read-only facts about the current game session.</summary>
    public static class PluginGame
    {
        public static bool InRoom => PhotonNetwork.InRoom;
        public static string RoomName => PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name : null;
        public static int PlayerCount => PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.PlayerCount : 0;
        public static bool IsMasterClient => PhotonNetwork.IsMasterClient;
    }

    /// <summary>
    /// Persistent per-plugin key/value storage, saved to iisStupidMenu/Plugins/Data/&lt;plugin&gt;.json.
    /// Values must be JSON-serializable (numbers, strings, bools, simple arrays).
    /// </summary>
    public sealed class PluginSettings
    {
        private readonly string path;
        private readonly Dictionary<string, object> data;

        internal PluginSettings(string pluginName)
        {
            string dir = Path.Combine(PluginInfo.BaseDirectory, "Plugins", "Data");
            Directory.CreateDirectory(dir);
            string safe = string.Concat(pluginName.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            path = Path.Combine(dir, safe + ".json");

            try { data = File.Exists(path) ? JsonConvert.DeserializeObject<Dictionary<string, object>>(File.ReadAllText(path)) : null; }
            catch (Exception e) { Logs.Log($"Could not read settings for {pluginName}: {e.Message}"); }
            data ??= new Dictionary<string, object>();
        }

        public bool Has(string key) => data.ContainsKey(key);

        /// <summary>Returns the stored value, or <paramref name="fallback"/> if missing or the wrong type.</summary>
        public T Get<T>(string key, T fallback = default)
        {
            if (!data.TryGetValue(key, out object value) || value == null) return fallback;
            try { return value is T t ? t : JsonConvert.DeserializeObject<T>(JsonConvert.SerializeObject(value)); }
            catch { return fallback; }
        }

        /// <summary>Stores a value and saves immediately.</summary>
        public void Set<T>(string key, T value)
        {
            data[key] = value;
            Save();
        }

        public void Remove(string key)
        {
            if (data.Remove(key)) Save();
        }

        private void Save()
        {
            try { File.WriteAllText(path, JsonConvert.SerializeObject(data, Formatting.Indented)); }
            catch (Exception e) { Logs.LogError($"Could not save plugin settings {path}: {e.Message}"); }
        }
    }

    /// <summary>
    /// Per-plugin handle to the menu. Everything added through it is tracked and removed
    /// automatically when the plugin is disabled or reloaded, so plugins need no cleanup code.
    /// </summary>
    public sealed class PluginContext
    {
        private readonly string pluginName;
        private readonly List<(string Category, Module Module)> buttons = new List<(string, Module)>();
        private readonly List<string> categories = new List<string>();

        private readonly List<Action<string>> categoryHandlers = new List<Action<string>>();
        private readonly Action categoryRelay;

        internal PluginContext(string pluginName)
        {
            this.pluginName = pluginName;
            Settings = new PluginSettings(pluginName);
            categoryRelay = () =>
            {
                foreach (var handler in categoryHandlers.ToArray())
                    try { handler(Manager.CurrentCategoryName); }
                    catch (Exception e) { LogError($"Error in CategoryChanged handler: {e}"); }
            };
        }

        /// <summary>Persistent storage for this plugin.</summary>
        public PluginSettings Settings { get; }

        /// <summary>Raised with the new category name whenever the menu changes category. Unsubscribed automatically on disable.</summary>
        public event Action<string> CategoryChanged
        {
            add { if (categoryHandlers.Count == 0) Manager.OnCategoryChanged += categoryRelay; categoryHandlers.Add(value); }
            remove { categoryHandlers.Remove(value); if (categoryHandlers.Count == 0) Manager.OnCategoryChanged -= categoryRelay; }
        }

        /// <summary>Finds any button by name, or null.</summary>
        public ButtonInfo GetButton(string name)
        {
            Module m = Manager.GetIndex(name);
            if (m == null) return null;
            string category = Manager.modules.FirstOrDefault(kv => kv.Value.Contains(m)).Key;
            return ButtonInfo.From(category, m);
        }

        /// <summary>All category names.</summary>
        public string[] GetCategories() => Manager.modules.Keys.ToArray();

        /// <summary>Snapshots of every button in a category (empty if it doesn't exist).</summary>
        public ButtonInfo[] GetButtons(string category) =>
            Manager.modules.TryGetValue(category, out var list)
                ? list.Select(m => ButtonInfo.From(category, m)).ToArray()
                : new ButtonInfo[0];

        public bool IsEnabled(string buttonName) => Manager.GetIndex(buttonName)?.enabled ?? false;

        /// <summary>Turns a toggle button on or off, running its normal enable/disable logic. Returns false if not found or not a toggle.</summary>
        public bool SetEnabled(string buttonName, bool enabled)
        {
            Module m = Manager.GetIndex(buttonName);
            if (m == null || !m.isTogglable) return false;
            if (m.enabled != enabled) Manager.Toggle(m);
            return true;
        }

        public void Log(object message) => Logs.Log($"[{pluginName}] {message}");
        public void LogError(object message) => Logs.LogError($"[{pluginName}] {message}");

        public void Notify(string message) => Notifications.Send(message);
        public void Notify(string color, string tag, string message) => Notifications.SendFormat(color, tag, message);

        public string CurrentCategory
        {
            get => Manager.CurrentCategoryName;
            set => Manager.CurrentCategoryName = value;
        }

        /// <summary>Adds a button to an existing category (e.g. "Main", "Movement Mods") or one you created.</summary>
        public PluginButton AddButton(string category, PluginButton button)
        {
            if (button == null) throw new ArgumentNullException(nameof(button));
            if (string.IsNullOrEmpty(button.Name)) throw new ArgumentException("Button needs a Name.", nameof(button));
            if (!Manager.modules.ContainsKey(category))
                throw new ArgumentException($"Category '{category}' does not exist.", nameof(category));

            Module module = new Module
            {
                name = button.Name,
                displayName = button.Label,
                toolTip = button.Tooltip,
                isTogglable = button.Toggle,
                method = Guard(button.Toggle ? button.OnTick : button.OnClick, button.Name),
                enableMethod = Guard(button.OnEnabled, button.Name),
                disableMethod = Guard(button.OnDisabled, button.Name)
            };

            Manager.AddModule(category, module);
            button.Module = module;
            buttons.Add((category, module));
            return button;
        }

        /// <summary>
        /// Creates a category with an exit button, and a button in <paramref name="parent"/> that opens it.
        /// Returns the category name; pass it to <see cref="AddButton"/>.
        /// </summary>
        public string AddCategory(string name, string parent = "Main", string tooltip = null)
        {
            if (Manager.modules.ContainsKey(name))
                throw new InvalidOperationException($"Category '{name}' already exists.");

            Manager.AddCategory(name);
            categories.Add(name);

            AddButton(parent, new PluginButton
            {
                Name = name,
                Tooltip = tooltip ?? $"Opens {name}.",
                Toggle = false,
                OnClick = () => Manager.CurrentCategoryName = name
            });
            AddButton(name, new PluginButton
            {
                Name = "Exit " + name,
                Tooltip = "Returns you back.",
                Toggle = false,
                OnClick = () => Manager.CurrentCategoryName = parent
            });
            return name;
        }

        private Action Guard(Action action, string buttonName)
        {
            if (action == null) return null;
            return () =>
            {
                try { action(); }
                catch (Exception e) { LogError($"Error in button '{buttonName}': {e}"); }
            };
        }

        internal void Cleanup()
        {
            foreach (var (category, module) in buttons)
            {
                if (!Manager.modules.TryGetValue(category, out var list)) continue;
                if (module.enabled) { module.enabled = false; try { module.disableMethod?.Invoke(); } catch { /* plugin is going away */ } }
                Manager.RemoveModule(category, module.name);
            }
            foreach (string category in categories)
                Manager.RemoveCategory(category);

            if (categoryHandlers.Count > 0) Manager.OnCategoryChanged -= categoryRelay;
            categoryHandlers.Clear();
            buttons.Clear();
            categories.Clear();
        }
    }

    /// <summary>
    /// Base class for plugins. Derive, add <see cref="PluginAttribute"/>, override what you need.
    /// New hooks are only ever added as virtual no-op methods, so old plugins keep working.
    /// </summary>
    public abstract class PluginBase
    {
        /// <summary>Set by the menu before <see cref="OnEnable"/>.</summary>
        public PluginContext Menu { get; internal set; }

        /// <summary>Plugin enabled (also at game start). Add your buttons/categories here.</summary>
        public virtual void OnEnable() { }
        /// <summary>Plugin disabled or reloaded. Buttons/categories are removed for you; only clean up your own state.</summary>
        public virtual void OnDisable() { }
        /// <summary>Every frame, before the mods run.</summary>
        public virtual void Update() { }
        /// <summary>Every frame the menu UI is open (IMGUI). Not for gameplay logic.</summary>
        public virtual void OnGUI() { }
    }
}
