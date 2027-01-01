/*
 * ii's Stupid Menu  Libraries/Core/Plugins.cs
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

using iiMenu.API;
using iiMenu.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Modules;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Collections;
using UnityEngine.Networking;
using Valve.Newtonsoft.Json.Linq;
using System.Reflection;
using static iiMenu.Core.Security;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Libraries.Core.Files;
using Module = iiMenu.Modules.Module;

namespace iiMenu.Libraries.Core
{
    public class Plugins
    {
        public class Plugin
        {
            public string FileName;
            public bool Enabled;

            public string Name;
            public string Description;

            public Assembly Assembly;

            // Set for plugins using the stable iiMenu.API; null for legacy reflection plugins.
            public PluginBase Instance;
            public PluginContext Context;
        }

        private class PluginHooks
        {
            public MethodInfo OnEnable;
            public MethodInfo OnDisable;
            public Action[] OnGUI;
            public Action[] Update;
        }

        public static readonly List<Plugin> PluginList = new List<Plugin>();
        public static void LoadPlugins()
        {
            Manager.modules["Plugin Settings"] = new[] { new Module { name = "Exit Plugin Settings", method = () => Manager.CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings menu." } };

            if (PluginList.Count > 0)
            {
                foreach (var plugin in PluginList.Where(plugin => plugin.Enabled))
                    DisablePlugin(plugin);
            }

            cacheHooks.Clear();
            cacheAssembly.Clear();
            PluginList.Clear();

            if (!Directory.Exists($"{PluginInfo.BaseDirectory}/Plugins"))
                Directory.CreateDirectory($"{PluginInfo.BaseDirectory}/Plugins");

            string[] disabledPlugins = { };
            if (!File.Exists($"{PluginInfo.BaseDirectory}/Plugins/DisabledPlugins.txt"))
                File.WriteAllText($"{PluginInfo.BaseDirectory}/Plugins/DisabledPlugins.txt", "");
            else
            {
                string text = File.ReadAllText($"{PluginInfo.BaseDirectory}/Plugins/DisabledPlugins.txt");
                if (text.Length > 1)
                    disabledPlugins = text
                        .Split('\n')
                        .Select(line => line.Trim())
                        .Where(line => line.Length > 0)
                        .ToArray();
            }

            string[] files = Directory.GetFiles($"{PluginInfo.BaseDirectory}/Plugins");
            foreach (string file in files)
            {
                try
                {
                    if (!GetFileExtension(file).Equals("dll", StringComparison.OrdinalIgnoreCase)) continue;
                    string pluginName = file.Replace($"{PluginInfo.BaseDirectory}/Plugins/", "");

                    Assembly assembly = GetAssembly(file);

                    Plugin plugin = new Plugin()
                    {
                        FileName = pluginName,
                        Assembly = assembly,
                        Enabled = !disabledPlugins.Contains(pluginName)
                    };

                    if (!TryCreateApiPlugin(plugin))
                    {
                        string[] pluginData = GetPluginInfo(assembly);
                        plugin.Name = pluginData[0];
                        plugin.Description = pluginData[1];
                    }

                    if (plugin.Enabled)
                        EnablePlugin(plugin);

                    PluginList.Add(plugin);
                }
                catch (Exception e) { Logs.Log("Error with loading plugin " + file + ": " + e); }
            }

            foreach (Plugin plugin in PluginList)
            {
                try
                {
                    Manager.AddModule("Plugin Settings", new Module { name = plugin.FileName, displayName = (plugin.Enabled ? iiMenu.Extensions.Strings.Bracket("green", "ON") : iiMenu.Extensions.Strings.Bracket("red", "OFF")) + " " + plugin.Name, method = () => TogglePlugin(plugin), isTogglable = false, toolTip = plugin.Description });
                }
                catch (Exception e) { Logs.Log("Error with enabling plugin " + plugin.Name + ": " + e); }
            }

            Manager.AddModule("Plugin Settings", new Module { name = "Open Plugins Folder", method = OpenPluginsFolder, isTogglable = false, toolTip = "Opens a folder containing all of your plugins." });
            Manager.AddModule("Plugin Settings", new Module { name = "Reload Plugins", method = ReloadPlugins, isTogglable = false, toolTip = "Reloads all of your plugins." });
            Manager.AddModule("Plugin Settings", new Module { name = "Get More Plugins", method = LoadPluginLibrary, isTogglable = false, toolTip = "Opens a public plugin library, where you can download your own plugins." });
        }

        private static string SanitizeFileName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            string cleaned = new string(name.Where(c => !invalid.Contains(c)).ToArray());
            cleaned = cleaned.Replace("..", "");
            return cleaned;
        }

        private const long MaxPluginBytes = 25 * 1024 * 1024;

        public static void DownloadPlugin(string name, string url, string sha256)
        {
            sha256 = sha256?.Trim();
            if (string.IsNullOrEmpty(sha256) || sha256.Length != 64)
            {
                Logs.Log($"Refused to download plugin '{name}': library entry has no valid SHA-256.");
                Notifications.SendFormat("red", "FAILED", "Refused to download " + name + ": no checksum.");
                return;
            }

            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri) || uri.Scheme != Uri.UriSchemeHttps)
            {
                Logs.Log($"Refused to download plugin '{name}': URL is not a valid HTTPS address ({url}).");
                Notifications.SendFormat("red", "FAILED", "Refused to download " + name + ": invalid or insecure URL.");
                return;
            }

            string filename = SanitizeFileName(uri.Segments[^1]);
            if (string.IsNullOrWhiteSpace(filename) || !filename.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            {
                Logs.Log($"Refused to download plugin '{name}': resolved filename '{filename}' is not a valid dll name.");
                Notifications.SendFormat("red", "FAILED", "Refused to download " + name + ": invalid file.");
                return;
            }

            string destination = Path.Combine($"{PluginInfo.BaseDirectory}/Plugins", filename);

            Coroutines.instance.StartCoroutine(DownloadPluginRoutine(name, uri, destination, sha256));
        }

        private static IEnumerator DownloadPluginRoutine(string name, Uri uri, string destination, string sha256)
        {
            byte[] data;

            using (UnityWebRequest request = UnityWebRequest.Get(uri))
            {
                request.timeout = 30;
                UnityWebRequestAsyncOperation operation = request.SendWebRequest();

                while (!operation.isDone)
                {
                    if ((long)request.downloadedBytes > MaxPluginBytes)
                    {
                        request.Abort();
                        Logs.Log("Error downloading plugin " + name + ": Plugin exceeds the size limit.");
                        Notifications.SendFormat("red", "FAILED", "Could not download " + name + ".");
                        yield break;
                    }
                    yield return null;
                }

                if (request.result != UnityWebRequest.Result.Success || (long)request.downloadedBytes > MaxPluginBytes)
                {
                    Logs.Log("Error downloading plugin " + name + ": " + request.error);
                    Notifications.SendFormat("red", "FAILED", "Could not download " + name + ".");
                    yield break;
                }

                data = request.downloadHandler.data;
            }

            try
            {
                string actual = BitConverter.ToString(System.Security.Cryptography.SHA256.Create().ComputeHash(data)).Replace("-", "");
                if (!actual.Equals(sha256, StringComparison.OrdinalIgnoreCase))
                {
                    Logs.Log($"Refused plugin '{name}': SHA-256 mismatch (expected {sha256}, got {actual}).");
                    Notifications.SendFormat("red", "FAILED", "Refused " + name + ": checksum mismatch.");
                    yield break;
                }

                // Write to a temp file first so a failed write never destroys the existing plugin.
                string temp = destination + ".tmp";
                File.WriteAllBytes(temp, data);
                if (File.Exists(destination))
                    File.Delete(destination);
                File.Move(temp, destination);
            }
            catch (Exception e)
            {
                Logs.Log("Error downloading plugin " + name + ": " + e);
                Notifications.SendFormat("red", "FAILED", "Could not download " + name + ".");
                yield break;
            }

            LoadPlugins();
            Notifications.SendFormat("green", "SUCCESS", "Successfully downloaded " + name + " to your plugins.");
        }

        public static void TogglePlugin(Plugin plugin)
        {
            if (plugin.Enabled)
                DisablePlugin(plugin);
            else
                EnablePlugin(plugin);

            plugin.Enabled = !plugin.Enabled;

            string disabledPluginsString = PluginList.Where(p => !p.Enabled).Select(p => p.FileName).Aggregate("", (current, disabledPlugin) => current + (disabledPlugin + "\n"));

            File.WriteAllText($"{PluginInfo.BaseDirectory}/Plugins/DisabledPlugins.txt", disabledPluginsString);

            Manager.GetIndex(plugin.FileName).displayName = (plugin.Enabled ? iiMenu.Extensions.Strings.Bracket("green", "ON") : iiMenu.Extensions.Strings.Bracket("red", "OFF")) + " " + plugin.Name;
        }

        public static void ExecuteUpdate()
        {
            for (int i = 0; i < PluginList.Count; i++)
            {
                Plugin plugin = PluginList[i];
                if (!plugin.Enabled)
                    continue;

                try
                {
                    if (plugin.Instance != null)
                        plugin.Instance.Update();
                    else
                        foreach (Action update in ResolveHooks(plugin.Assembly).Update)
                            update();
                }
                catch (Exception e) { Logs.Log("Error with Update() with plugin " + plugin.Name + ": " + e); }
            }
        }

        public static void ExecuteOnGUI()
        {
            for (int i = 0; i < PluginList.Count; i++)
            {
                Plugin plugin = PluginList[i];
                if (!plugin.Enabled)
                    continue;

                try
                {
                    if (plugin.Instance != null)
                        plugin.Instance.OnGUI();
                    else
                        foreach (Action draw in ResolveHooks(plugin.Assembly).OnGUI)
                            draw();
                }
                catch (Exception e) { Logs.Log("Error with OnGUI() with plugin " + plugin.Name + ": " + e); }
            }
        }

        private static readonly Dictionary<string, Assembly> cacheAssembly = new Dictionary<string, Assembly>();
        private static Assembly GetAssembly(string dllName)
        {
            if (cacheAssembly.TryGetValue(dllName, out var assembly))
                return assembly;

            Assembly loaded = Assembly.Load(File.ReadAllBytes(dllName.Replace("/", "\\")));
            cacheAssembly.Add(dllName, loaded);
            return loaded;
        }

        private static string[] GetPluginInfo(Assembly assembly)
        {
            foreach (Type type in assembly.GetTypes())
            {
                FieldInfo name = type.GetField("Name", BindingFlags.Public | BindingFlags.Static);
                FieldInfo description = type.GetField("Description", BindingFlags.Public | BindingFlags.Static);
                if (name != null && description != null)
                    return new[] { (string)name.GetValue(null), (string)description.GetValue(null) };
            }

            return new[] { "null", "null" };
        }

        private static readonly Dictionary<Assembly, PluginHooks> cacheHooks = new Dictionary<Assembly, PluginHooks>();
        private static Action Bind(MethodInfo method) =>
            method.ReturnType == typeof(void) && method.GetParameters().Length == 0 && !method.ContainsGenericParameters
                ? (Action)Delegate.CreateDelegate(typeof(Action), method)
                : () => method.Invoke(null, null);

        private static PluginHooks ResolveHooks(Assembly assembly)
        {
            if (cacheHooks.TryGetValue(assembly, out var cached))
                return cached;

            Type[] types = assembly.GetTypes();

            PluginHooks hooks = new PluginHooks
            {
                OnEnable = types
                    .Select(type => type.GetMethod("OnEnable", BindingFlags.Public | BindingFlags.Static))
                    .FirstOrDefault(method => method != null),
                OnDisable = types
                    .Select(type => type.GetMethod("OnDisable", BindingFlags.Public | BindingFlags.Static))
                    .FirstOrDefault(method => method != null),
                OnGUI = types
                    .Select(type => type.GetMethod("OnGUI", BindingFlags.Public | BindingFlags.Static))
                    .Where(method => method != null)
                    .Select(Bind)
                    .ToArray(),
                Update = types
                    .Select(type => type.GetMethod("Update", BindingFlags.Public | BindingFlags.Static))
                    .Where(method => method != null)
                    .Select(Bind)
                    .ToArray()
            };

            cacheHooks.Add(assembly, hooks);
            return hooks;
        }

        // Finds the PluginBase entry class. Returns false for legacy plugins; a rejected API plugin stays disabled.
        private static bool TryCreateApiPlugin(Plugin plugin)
        {
            Type type = plugin.Assembly.GetTypes().FirstOrDefault(t => !t.IsAbstract && typeof(PluginBase).IsAssignableFrom(t));
            if (type == null) return false;

            PluginAttribute info = type.GetCustomAttribute<PluginAttribute>();
            plugin.Name = info?.Name ?? type.Name;
            plugin.Description = info?.Description ?? "";

            if (info != null && info.ApiVersion > PluginApi.Version)
            {
                Logs.Log($"Plugin {plugin.Name} needs plugin API v{info.ApiVersion}, this menu has v{PluginApi.Version}. Update the menu.");
                plugin.Description = $"Needs a newer menu (API v{info.ApiVersion}). " + plugin.Description;
                plugin.Enabled = false;
                return true;
            }

            plugin.Instance = (PluginBase)Activator.CreateInstance(type);
            plugin.Context = new PluginContext(plugin.Name);
            plugin.Instance.Menu = plugin.Context;
            return true;
        }

        private static void EnablePlugin(Plugin plugin)
        {
            try
            {
                if (plugin.Instance != null)
                    plugin.Instance.OnEnable();
                else
                    ResolveHooks(plugin.Assembly).OnEnable?.Invoke(null, null);
            }
            catch (Exception e) { Logs.Log($"Error invoking OnEnable() on {plugin.Name}: {e}"); }
        }

        private static void DisablePlugin(Plugin plugin)
        {
            try
            {
                if (plugin.Instance != null)
                    plugin.Instance.OnDisable();
                else
                    ResolveHooks(plugin.Assembly).OnDisable?.Invoke(null, null);
            }
            catch (Exception e) { Logs.Log($"Error invoking OnDisable() on {plugin.Name}: {e}"); }
            finally { plugin.Context?.Cleanup(); }
        }

        #region Menu Integration
        public static void ReloadPlugins()
        {
            Dictionary<string, bool> snapshot = PluginList.ToDictionary(p => p.FileName, p => p.Enabled);

            LoadPlugins();

            foreach (Plugin plugin in PluginList)
                if (snapshot.TryGetValue(plugin.FileName, out bool wasEnabled) && plugin.Enabled != wasEnabled)
                    TogglePlugin(plugin);

            if (isSearching)
                Modules.Categories.Settings.Search();

            Manager.CurrentCategoryName = "Main";
        }

        public static void OpenPluginsFolder() =>
            Files.Start(GetGamePath() + $"/{PluginInfo.BaseDirectory}/Plugins");

        public static void LoadPluginLibrary() =>
            GetHttp($"{PluginInfo.ServerResourcePath}/Plugins/PluginLibrary.json", json =>
            {
                JArray plugins = JArray.Parse(json);

                List<Module> buttonInfos = new List<Module> { new Module { name = "Exit Plugin Library", method = () => Manager.CurrentCategoryName = "Plugin Settings", isTogglable = false, toolTip = "Returns you back to the plugin settings." } };
                int index = 0;

                foreach (JToken plugin in plugins.OrderBy(p => (string)p["name"], StringComparer.OrdinalIgnoreCase))
                {
                    index++;
                    string name = (string)plugin["name"], url = (string)plugin["url"], hash = (string)plugin["sha256"];
                    buttonInfos.Add(new Module { name = "PluginDownload" + index, displayName = name, method = () => DownloadPlugin(name, url, hash), isTogglable = false, toolTip = (string)plugin["description"] });
                }

                Manager.modules["Temporary Category"] = buttonInfos.ToArray();
                Manager.CurrentCategoryName = "Temporary Category";
            }, e => Notifications.SendFormat("red", "ERROR", "Failed to load the plugin library: " + e.Message));

        [RunOnLaunch(LaunchPriority.Plugins)]
        #endregion

        public static void Initialize()
        {
            try
            {
                LoadPlugins();
            }
            catch (Exception exc)
            {
                Logs.LogError(
                $"Error with PluginManager.LoadPlugins() at {exc.StackTrace}: {exc.Message}");
            }
        }
    }
}