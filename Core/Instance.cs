/*
 * ii's Stupid Menu  Core/Instance.cs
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
using iiMenu.Backend;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Categories;
using iiMenu.Patches;
using iiMenu.Patches.Terms;
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using static iiMenu.Backend.Preferences;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Settings;
using Console = iiMenu.Backend.Console;

namespace iiMenu.Core
{
    public enum LaunchPriority
    {
        Settings,
        Fonts,
        Details,
        DonationState,
        Rooms,
        Serialization,
        Visual,
        Scene,
        ModuleTags,
        Plugins,
        Sound,
        Macros,
        Preferences,
        PCControls,
        VanillaProps,
        Achievements,
        PatchReport,
    }

    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class RunOnLaunchAttribute : Attribute
    {
        public LaunchPriority? Priority { get; }

        public RunOnLaunchAttribute() { }

        public RunOnLaunchAttribute(LaunchPriority priority) =>
            Priority = priority;
    }

    public class Instance : MonoBehaviour
    {
        private const float IntegrityCheckIntervalSeconds = 120f;

        // One failing startup step must not stop the rest of the menu from loading.
        private static void Safe(string step, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Logs.LogError($"Startup step '{step}' failed, continuing: {ex}");
            }
        }

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            Safe("directories", CreateDirectories);
            Safe("awake patches", () => PatchHandler.PatchAll(true));
            Safe("background loading", () =>
            {
                AddOnStartAttribute.Scan();
                launchMethods = Task.Run(FindLaunchMethods);
                Domains.Prepare();
                iiMenu.Libraries.Core.Assets.PreloadAssetBundle();
            });
            Safe("terms of service", () => TermsOfService.enabled = Preferences.IsSavedEnabled(TermsOfService.ButtonName));
            Safe("mothership socket", () => iiMenu.Patches.Safety.DisableMothershipSocket.enabled = Preferences.IsSavedEnabled(iiMenu.Patches.Safety.DisableMothershipSocket.ButtonName));
            Safe("crash handler", () =>
            {
                if (Preferences.IsSavedEnabled(iiMenu.Modules.Categories.Safety.CrashHandlerName))
                    iiMenu.Modules.Categories.Safety.DisableCrashHandler();
            });
            Safe("telemetry flag", () =>
            {
                if (File.Exists($"{PluginInfo.BaseDirectory}/iiMenu_DisableTelemetry.txt"))
                    ServerData.DisableTelemetry = true;
            });
            Safe("player spawn hook", () => GorillaTagger.OnPlayerSpawned(LoadMenu));
        }

        private void CreateDirectories()
        {
            // The menu folder alone is not proof of a first launch: it is relative to the game's working directory, and it is lost
            // when that changes or something cleans it up. A marker in Unity's own data folder survives that.
            string launchMarker = null;
            try { launchMarker = Path.Combine(Application.persistentDataPath, "iiMenu_FirstLaunchDone.txt"); }
            catch (System.Exception swallowed) { Logs.Debug(swallowed); }
            Bootstrapper.FirstLaunch = !Directory.Exists(PluginInfo.BaseDirectory) && (launchMarker == null || !File.Exists(launchMarker));
            try { if (launchMarker != null && !File.Exists(launchMarker)) File.WriteAllText(launchMarker, "1"); }
            catch (System.Exception swallowed) { Logs.Debug(swallowed); }
            string[] existingDirectories =
            {
                "",
                "/Sounds",
                "/Plugins",
                "/Backups",
                "/Macros",
                "/Animations",
                "/TTS",
                "/PlayerInfo",
                "/CustomScripts",
                "/Friends",
                "/Friends/Messages",
                "/Achievements"
            };
            foreach (string dir in existingDirectories)
            {
                string target = $"{PluginInfo.BaseDirectory}{dir}";
                if (!Directory.Exists(target))
                    Directory.CreateDirectory(target);
            }
        }

        private void LoadMenu()
        {
            Safe("domains", () => Domains.Start(this));
            Safe("patches", () => PatchHandler.PatchAll());
            Coroutines coroutineManager = null;
            Safe("coroutines", () => coroutineManager = gameObject.AddComponent<Coroutines>());
            Safe("components", () => AddOnStartAttribute.Apply(gameObject, false));
            Safe("ducked volumes", iiMenu.Modules.Classes.Music.MusicDuck.Recover);
            Safe("console", Console.Initialize);
            Safe("search priorities", () => StartCoroutine(iiMenu.Modules.Manager.LoadSearchPriorities()));
            Safe("attached components", () => AddOnStartAttribute.Apply(gameObject, true));
            Safe("integrity loop", () => (coroutineManager != null ? (MonoBehaviour)coroutineManager : this).StartCoroutine(PatchIntegrityLoop()));
        }

        private static IEnumerator PatchIntegrityLoop()
        {
            var wait = new WaitForSeconds(IntegrityCheckIntervalSeconds);

            while (true)
            {
                if (PatchHandler.instance != null)
                {
                    try
                    {
                        PatchHandler.PatchIntegrityCheck();
                    }
                    catch (Exception ex)
                    {
                        Logs.LogError($"PatchIntegrityCheck threw: {ex}");
                    }
                }

                yield return wait;
            }
        }

        // Any external binary this menu launched must not outlive the game process.
        private static void ShutdownExternalProcesses()
        {
            try { ExternalPhotonBots.Shutdown(); } catch (Exception swallowed) { Logs.Debug(swallowed); }
            try { Libraries.QuickSongWS.QuickSong.StopServer(); } catch (Exception swallowed) { Logs.Debug(swallowed); }
            try { Libraries.QuickVoskWS.QuickVosk.StopServer(); } catch (Exception swallowed) { Logs.Debug(swallowed); }
            try { Modules.Classes.Cameras.VideoExport.Shutdown(); } catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        private void OnApplicationQuit() =>
            ShutdownExternalProcesses();

        public static void UnloadMenu()
        {
            ShutdownExternalProcesses();

            Preferences.RunWithoutSaving(Modules.Categories.Settings.Panic);

            iiMenu.Modules.Categories.Admin.DestroyStumpText();
            CustomBoards.CustomBoardsEnabled = false;
            CustomBoards.CustomBoardFonts = false;

            Rooms.Shutdown();

            if (Console.instance != null)
                Destroy(Console.instance.gameObject);

            if (Notifications.Instance != null)
            {
                Destroy(Notifications.Instance.canvas);
                Destroy(Notifications.arraylistText);
                Destroy(Notifications.notificationText);
                Destroy(Notifications.Instance.gameObject);
            }

            if (VRKeyboard != null)
            {
                Destroy(VRKeyboard);
                VRKeyboard = null;
            }

            if (CustomBoards.instance.motdTitle != null)
            {
                Destroy(CustomBoards.instance.motdTitle);
                CustomBoards.instance.motdTitle = null;
            }

            if (CustomBoards.instance.motdText != null)
            {
                Destroy(CustomBoards.instance.motdText);
                CustomBoards.instance.motdText = null;
            }

            if (CustomBoards.instance.changelogTitle != null)
            {
                Destroy(CustomBoards.instance.changelogTitle);
                CustomBoards.instance.changelogTitle = null;
            }

            if (CustomBoards.instance.changelogText != null)
            {
                Destroy(CustomBoards.instance.changelogText);
                CustomBoards.instance.changelogText = null;
            }

            if (menuBackground != null)
            {
                Destroy(menuBackground);
                menuBackground = null;
            }

            if (menu != null)
            {
                Destroy(menu);
                menu = null;
            }

            if (reference != null)
            {
                Destroy(reference);
                reference = null;
            }

            if (lKeyReference != null)
            {
                Destroy(lKeyReference);
                lKeyReference = null;
            }

            if (rKeyReference != null)
            {
                Destroy(rKeyReference);
                rKeyReference = null;
            }

            try
            {
                Visual.ClearLinePool();
                Visual.ClearNameTagPool();
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            HasLoaded = false;
            hasLoadedPreferences = false;
            loadPreferencesTime = -1;

            Lockdown = true;

            PatchHandler.UnpatchAll();

            if (Bootstrapper.Loader)
                Destroy(Bootstrapper.Loader);
        }

        public static void Launch()
        {
            if (Coroutines.instance == null)
                Logs.LogError("CoroutineManager instance is null on menu launch. Features may not function properly.");

            if (Notifications.Instance == null)
                Logs.LogError("NotificationManager instance is null on menu launch. Features may not function properly.");

            RunLaunchMethods();
        }

        private static Task<MethodInfo[]> launchMethods;

        private static MethodInfo[] FindLaunchMethods()
        {
            Type[] types;
            try
            {
                types = typeof(Instance).Assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                types = exception.Types.Where(type => type != null).ToArray();
            }

            return types
                .SelectMany(type => type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                .Where(method => method.IsDefined(typeof(RunOnLaunchAttribute), false))
                .OrderBy(method => (int?)method.GetCustomAttribute<RunOnLaunchAttribute>().Priority ?? int.MaxValue)
                .ToArray();
        }

        private static void RunLaunchMethods()
        {
            foreach (MethodInfo method in launchMethods?.Result ?? FindLaunchMethods())
            {
                if (method.GetParameters().Length > 0)
                {
                    Logs.LogError($"[RunOnLaunch] {method.DeclaringType?.Name}.{method.Name} takes parameters and was skipped.");
                    continue;
                }

                try
                {
                    method.Invoke(null, null);
                }
                catch (Exception exception)
                {
                    Logs.LogError($"[RunOnLaunch] {method.DeclaringType?.Name}.{method.Name} failed, continuing: {exception.InnerException ?? exception}");
                }
            }
        }
    }
}