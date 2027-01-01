/*
 * ii's Stupid Menu  ExternalMenus.cs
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

using BepInEx.Bootstrap;
using iiMenu.Backend;
using iiMenu.Core;
using iiMenu.Modules;
using iiMenu.Modules.Classes;
using Module = iiMenu.Modules.Module;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace iiMenu.Libraries.Core
{
    public class ExternalMenus : MonoBehaviour
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        private const int Rows = 8;

        private static int index;
        private static bool computerInterfaceDone;
        private static bool bananaOSDone;
        private static ExternalMenus runner;

        // Bridges stay enabled by default; the "Disable Bridge Menus" mod turns this off.
        public static bool BridgesEnabled = true;

        private static readonly Dictionary<string, Assembly> bridges = new Dictionary<string, Assembly>();
        private static readonly HashSet<string> fetching = new HashSet<string>();
        private static readonly HashSet<string> failed = new HashSet<string>();

        [RunOnLaunch(LaunchPriority.Plugins)]
        public static void Launch()
        {
            GameObject runner = new GameObject("iiMenu_ExternalMenus");
            DontDestroyOnLoad(runner);
            runner.AddComponent<ExternalMenus>();
        }

        private void Start()
        {
            runner = this;
            AppDomain.CurrentDomain.AssemblyResolve += (_, args) =>
            {
                string name = new AssemblyName(args.Name).Name;
                return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(assembly => assembly.GetName().Name == name);
            };

            StartCoroutine(Inject());
        }

        private static IEnumerator Inject()
        {
            Task search = Task.Run(() =>
            {
                FindType("ComputerInterface.Behaviors.Main");
                FindType("BananaOS.MonkeWatch");
            });
            while (!search.IsCompleted)
                yield return null;

            // Never inject before preferences are loaded: a saved "Disable Bridge Menus"
            // must be applied to BridgesEnabled first, or a bridge could load against
            // the user's choice.
            for (int i = 0; i < 300 && !(computerInterfaceDone && bananaOSDone); i++)
            {
                yield return new WaitForSeconds(1f);

                if (!Preferences.hasLoadedPreferences)
                    continue;

                if (!BridgesEnabled)
                    continue;

                if (!computerInterfaceDone)
                    computerInterfaceDone = Attempt("ComputerInterface", "ComputerInterface.Behaviors.Main", InjectComputerInterface);

                if (!bananaOSDone)
                    bananaOSDone = Attempt("BananaOS", "BananaOS.MonkeWatch", InjectBananaOS);
            }
        }

        private static bool Attempt(string bridge, string hostType, Func<Assembly, bool> inject)
        {
            try
            {
                if (FindType(hostType) == null)
                    return false;

                if (failed.Contains(bridge))
                    return true;

                if (!bridges.TryGetValue(bridge, out Assembly assembly))
                {
                    if (fetching.Add(bridge))
                        runner.StartCoroutine(FetchBridge(bridge));

                    return false;
                }

                return inject(assembly);
            }
            catch (Exception e)
            {
                Logs.LogError($"{bridge} menu support failed: {e}");
                return true;
            }
        }

        private static readonly Dictionary<string, int> missing = new Dictionary<string, int>();

        private static Type FindType(string name)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            if (missing.TryGetValue(name, out int searched) && searched == assemblies.Length)
                return null;

            foreach (Assembly assembly in assemblies)
            {
                if (assembly.IsDynamic)
                    continue;

                Type type = assembly.GetType(name, false);
                if (type != null)
                    return type;
            }

            missing[name] = assemblies.Length;
            return null;
        }

        private static string ExpectedHash(string file) => BridgeHashes.Get(file);

        private static bool HashMatches(byte[] data, string expected)
        {
            using SHA256 sha = SHA256.Create();
            return string.Equals(BitConverter.ToString(sha.ComputeHash(data)).Replace("-", ""), expected, StringComparison.OrdinalIgnoreCase);
        }

        private static IEnumerator FetchBridge(string bridge)
        {
            string file = $"{bridge}.dll";
            string expected = ExpectedHash(file);
            if (expected == null)
            {
                failed.Add(bridge);
                yield break;
            }

            string path = $"{PluginInfo.BaseDirectory}/Bridges/{file}";
            if (!File.Exists(path) || !HashMatches(File.ReadAllBytes(path), expected))
            {
                yield return Assets.DownloadToFile($"{PluginInfo.ServerResourcePath}/Bridges/{file}", path, file);

                if (!File.Exists(path) || !HashMatches(File.ReadAllBytes(path), expected))
                {
                    if (File.Exists(path))
                        File.Delete(path);

                    Logs.LogError($"{bridge} menu support skipped: could not get a bridge matching this menu version");
                    failed.Add(bridge);
                    yield break;
                }
            }

            try
            {
                bridges[bridge] = LoadBridge(File.ReadAllBytes(path));
            }
            catch (Exception e)
            {
                Logs.LogError($"{bridge} menu support failed: {e}");
                failed.Add(bridge);
            }
        }

        private static Assembly LoadBridge(byte[] data)
        {
            Assembly assembly = Assembly.Load(data);
            Type link = assembly.GetTypes().First(type => type.Name == "Link");
            link.GetField("Render").SetValue(null, (Func<string>)Render);
            link.GetField("Move").SetValue(null, (Action<int>)Move);
            link.GetField("Select").SetValue(null, (Action)Select);
            link.GetField("Back").SetValue(null, (Func<bool>)Back);
            link.GetField("Reset").SetValue(null, (Action)(() => index = 0));
            return assembly;
        }

        private static bool InjectComputerInterface(Assembly bridge)
        {
            Type main = FindType("ComputerInterface.Behaviors.Main");
            object singleton = main.GetProperty("Singleton", Any)?.GetValue(null);
            object mainMenu = singleton == null ? null : main.GetField("_mainMenuView", Any)?.GetValue(singleton);
            if (mainMenu == null)
                return false;

            Type view = mainMenu.GetType();
            IList entries = view.GetField("_viewEntries", Any)?.GetValue(mainMenu) as IList;
            IDictionary plugins = view.GetField("_plugins", Any)?.GetValue(mainMenu) as IDictionary;
            if (entries == null || entries.Count == 0 || plugins == null)
                return false;

            object entry = Activator.CreateInstance(bridge.GetTypes().First(type => type.Name == "MenuEntry"));
            entries.Add(entry);
            plugins[entry] = Chainloader.PluginInfos[PluginInfo.GUID];
            view.GetMethod("FilterViewEntries", Any).Invoke(mainMenu, null);
            return true;
        }

        private static bool InjectBananaOS(Assembly bridge)
        {
            Type page = bridge.GetTypes().First(type => type.Name == "MenuPage");
            Type watch = FindType("BananaOS.MonkeWatch");
            watch.GetMethod("RegisterPage", Any).Invoke(null, new object[] { page });

            Component instance = watch.GetField("Instance", Any).GetValue(null) as Component;
            if (instance == null)
                return true;

            IList pages = watch.GetField("watchPages", Any).GetValue(instance) as IList;
            if (pages.Cast<object>().Any(existing => existing.GetType() == page))
                return true;

            Component menuPage = instance.gameObject.AddComponent(page);
            pages.Add(menuPage);
            page.BaseType.GetMethod("OnPostModSetup", Any).Invoke(menuPage, null);

            object mainMenu = pages.Cast<object>().FirstOrDefault(existing => existing.GetType().FullName == "BananaOS.Pages.MainMenu");
            if (mainMenu != null)
            {
                (mainMenu.GetType().GetField("screenPageDict", Any).GetValue(null) as IDictionary).Clear();
                mainMenu.GetType().GetMethod("OnPostModSetup", Any).Invoke(mainMenu, null);
            }

            return true;
        }

        private static void Move(int direction)
        {
            int count = Manager.modules[Manager.CurrentCategoryName].Length;
            index = (index + direction + count) % count;
        }

        private static void Select()
        {
            Module[] list = Manager.modules[Manager.CurrentCategoryName];
            if (index >= list.Length)
                return;

            Module module = list[index];
            string category = Manager.CurrentCategoryName;

            if (module.isTogglable || GoreMods.Blocked(module))
                Manager.Toggle(module.name);
            else if (!Manager.IsLocked(module))
                module.method?.Invoke();

            if (category != Manager.CurrentCategoryName)
                index = 0;
        }

        private static bool Back()
        {
            if (Manager.CurrentCategoryName == "Main")
                return false;

            Manager.CurrentCategoryName = "Main";
            index = 0;
            return true;
        }

        private static string Render()
        {
            Module[] list = Manager.modules[Manager.CurrentCategoryName];
            index = Math.Min(index, list.Length - 1);

            int start = Math.Max(0, Math.Min(index - Rows / 2, list.Length - Rows));
            StringBuilder text = new StringBuilder();
            text.AppendLine($"<color=yellow>==</color> {Manager.CurrentCategoryName} <color=yellow>==</color>");

            for (int i = start; i < Math.Min(list.Length, start + Rows); i++)
            {
                string name = list[i].isTogglable && list[i].enabled ? $"<color=green>{list[i].RenderName}</color>" : list[i].RenderName;
                text.AppendLine(i == index ? $"<color=yellow>></color> {name}" : $"  {name}");
            }

            text.AppendLine($"{index + 1}/{list.Length}");
            return text.ToString();
        }
    }
}
