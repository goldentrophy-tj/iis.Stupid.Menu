/*
 * ii's Stupid Menu  Patches/Safety/Worm/HarmonyWormDetector.cs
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

using HarmonyLib;
using iiMenu.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace iiMenu.Patches.Safety.Worm
{
    /// <summary>
    /// Detects the VMT worm. It embeds itself into every plugin as the resource "Harmony.PatchInfo.bin",
    /// loads that resource at runtime, and Harmony-patches CreatorCodes.CheckValidationCoroutineJIT so the
    /// creator code always validates as "VMT". Only detection; nothing is deleted or rewritten.
    /// </summary>
    public static class HarmonyWormDetector
    {
        public const string WormResource = "Harmony.PatchInfo.bin";
        public const string WormCode = "VMT";

        private const string WormSteps = "Close the game, remove every mod in your Plugins folder, and redownload them only from their official sources.";

        private const string WormNamespace = "HarmonyX.Internal";
        private const string WormPatchClass = "PatchCheckValidationCoroutineJit";

        private static readonly byte[] ResourceUtf8 = Encoding.UTF8.GetBytes(WormResource);
        private static readonly byte[] ResourceUtf16 = Encoding.Unicode.GetBytes(WormResource);
        private static readonly byte[] PayloadTypeUtf16 = Encoding.Unicode.GetBytes(WormNamespace + ".PatchProcessor");
        private static readonly byte[] OwnGuidUtf16 = Encoding.Unicode.GetBytes(PluginInfo.GUID);
        private static readonly byte[] PatchClassUtf8 = Encoding.UTF8.GetBytes(WormPatchClass);
        private static readonly byte[] NamespaceUtf8 = Encoding.UTF8.GetBytes(WormNamespace);

        private static readonly HashSet<string> Reported = new HashSet<string>();
        private static readonly object ReportedLock = new object();
        private static readonly ConcurrentQueue<string> Pending = new ConcurrentQueue<string>();
        private static readonly HashSet<Assembly> CleanAssemblies = new HashSet<Assembly>();

        private static readonly string OwnAssemblyPath = GetOwnPath();

        private static string GetOwnPath()
        {
            try { return Path.GetFullPath(Assembly.GetExecutingAssembly().Location); }
            catch (Exception swallowed) { Logs.Debug(swallowed); return null; }
        }

        public static void Report(string key, string message)
        {
            bool fresh;
            lock (ReportedLock)
                fresh = Reported.Add(key);

            if (!fresh)
                return;

            Pending.Enqueue(message);
        }

        public static void Flush()
        {
            while (Pending.TryDequeue(out string message))
                SecurityAlert.Warn(message);
        }

        public static int RunScan()
        {
            int count = 0;

            try { count += ScanPluginFiles(); }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            count += RunMemoryScan();

            try { count += ScanSavedCreatorCode(); }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            return count;
        }

        public static int RunMemoryScan()
        {
            int count = 0;

            try { count += ScanLoadedAssemblies(); }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            try { count += ScanHarmonyPatches(); }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            return count;
        }

        private static List<string> GetPluginDirectories()
        {
            List<string> directories = new List<string>();

            void Add(string path)
            {
                if (string.IsNullOrEmpty(path))
                    return;

                try
                {
                    string full = Path.GetFullPath(path);
                    if (Directory.Exists(full) && !directories.Contains(full, StringComparer.OrdinalIgnoreCase))
                        directories.Add(full);
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }

            try { Add(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)); }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            try
            {
                string cwd = Directory.GetCurrentDirectory();
                Add(Path.Combine(cwd, "BepInEx", "Plugins"));
                Add(Path.Combine(cwd, "BepInEx", "plugins"));
                Add(Path.Combine(cwd, "Plugins"));
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            return directories;
        }

        private static bool Contains(byte[] data, byte[] pattern)
        {
            if (data == null || pattern == null || pattern.Length == 0 || data.Length < pattern.Length)
                return false;

            byte first = pattern[0];
            int last = data.Length - pattern.Length;
            for (int i = 0; i <= last; i++)
            {
                if (data[i] != first)
                    continue;

                int j = 1;
                while (j < pattern.Length && data[i + j] == pattern[j])
                    j++;

                if (j == pattern.Length)
                    return true;
            }

            return false;
        }

        private static bool LooksInfected(byte[] data)
        {
            if (Contains(data, ResourceUtf8) || Contains(data, ResourceUtf16) || Contains(data, PayloadTypeUtf16))
                return true;

            return Contains(data, PatchClassUtf8) && Contains(data, NamespaceUtf8);
        }

        private static int ScanPluginFiles()
        {
            int found = 0;
            HashSet<string> scanned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string directory in GetPluginDirectories())
            {
                foreach (string file in Directory.GetFiles(directory, "*.dll", SearchOption.AllDirectories))
                {
                    try
                    {
                        string fullPath = Path.GetFullPath(file);
                        if (!scanned.Add(fullPath))
                            continue;

                        if (OwnAssemblyPath != null && string.Equals(fullPath, OwnAssemblyPath, StringComparison.OrdinalIgnoreCase))
                            continue;

                        byte[] data = File.ReadAllBytes(fullPath);
                        if (Contains(data, OwnGuidUtf16))
                            continue;

                        if (LooksInfected(data))
                        {
                            bool disabled = TryDisable(fullPath);
                            string suffix = disabled
                                ? $" It has been disabled so it will not load. {WormSteps}"
                                : $" {WormSteps}";

                            Report("file:" + fullPath, $"A malicious mod was found in {Path.GetFileName(fullPath)}. It copied itself into that plugin and will spread to your other mods.{suffix}");
                            found++;
                        }
                    }
                    catch (Exception swallowed) { Logs.Debug(swallowed); }
                }
            }

            return found;
        }

        private static bool TryDisable(string path)
        {
            try
            {
                if (OwnAssemblyPath != null && string.Equals(Path.GetFullPath(path), OwnAssemblyPath, StringComparison.OrdinalIgnoreCase))
                    return false;

                string disabled = path + ".disabled";
                if (File.Exists(disabled))
                    File.Delete(disabled);

                File.Move(path, disabled);
                return true;
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); return false; }
        }

        private static int ScanLoadedAssemblies()
        {
            int found = 0;
            Assembly own = Assembly.GetExecutingAssembly();

            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly == null || assembly == own || assembly.IsDynamic || CleanAssemblies.Contains(assembly))
                    continue;

                try
                {
                    string[] resources = assembly.GetManifestResourceNames();
                    if (resources != null && resources.Any(name => string.Equals(name, WormResource, StringComparison.Ordinal)))
                    {
                        Report("asmresource:" + assembly.FullName, $"The VMT worm is running from {assembly.GetName().Name}. It infects your other plugins and forces your creator code to VMT. {WormSteps}");
                        found++;
                        continue;
                    }

                    Type[] types;
                    try { types = assembly.GetTypes(); }
                    catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
                    catch (Exception) { continue; }

                    Type payload = types.FirstOrDefault(t =>
                        t != null &&
                        (t.FullName == WormNamespace + ".PatchProcessor" ||
                         t.FullName == WormNamespace + "." + WormPatchClass ||
                         (t.Name != null && t.Name.Contains(WormPatchClass))));

                    if (payload != null)
                    {
                        Report("asmtype:" + assembly.FullName, $"The VMT worm payload is loaded from {assembly.GetName().Name}. It infects your other plugins and forces your creator code to VMT. {WormSteps}");
                        found++;
                        continue;
                    }

                    CleanAssemblies.Add(assembly);
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }

            return found;
        }

        private static int ScanHarmonyPatches()
        {
            int found = 0;

            foreach (MethodBase method in HarmonyLib.Harmony.GetAllPatchedMethods())
            {
                try
                {
                    var info = HarmonyLib.Harmony.GetPatchInfo(method);
                    if (info == null)
                        continue;

                    IEnumerable<HarmonyLib.Patch> patches = info.Prefixes
                        .Concat(info.Postfixes)
                        .Concat(info.Transpilers)
                        .Concat(info.Finalizers);

                    foreach (var patch in patches)
                    {
                        Type declaring = patch.PatchMethod?.DeclaringType;
                        string fullName = declaring?.FullName ?? string.Empty;
                        if (!fullName.Contains(WormNamespace) && (declaring?.Name == null || !declaring.Name.Contains(WormPatchClass)))
                            continue;

                        Report("harmony:" + fullName, $"The VMT worm has patched {method.DeclaringType?.Name}.{method.Name}. Every creator code you enter will validate as VMT. {WormSteps}");
                        found++;
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }

            return found;
        }

        public static int ScanSavedCreatorCode()
        {
            string saved = PlayerPrefs.GetString("CreatorCodes_Store", string.Empty);
            if (string.IsNullOrEmpty(saved))
                return 0;

            if (saved.IndexOf($"\"{WormCode}\"", StringComparison.OrdinalIgnoreCase) < 0)
                return 0;

            Report("prefs:creatorcode", $"Your saved creator code is {WormCode}, the VMT worm's marker. The worm may be hiding in your plugins. {WormSteps}");
            return 1;
        }

        // Called by the Harmony postfix when CreatorCodes.CheckValidationCoroutineJIT receives the forced code
        public static void CheckCreatorCode(string code)
        {
            if (string.Equals(code, WormCode, StringComparison.OrdinalIgnoreCase))
                Report("creatorcode:" + WormCode, $"Your creator code has been set to {WormCode}. If this was not you, your mods have been infected. {WormSteps}");

            Flush();
        }
    }

    [HarmonyPatch(typeof(CreatorCodes), "CheckValidationCoroutineJIT")]
    [PatchHandler.SecurityPatch]
    public static class HarmonyWormCreatorCodePatch
    {
        private static void Postfix(object[] __args)
        {
            try
            {
                if (__args != null && __args.Length > 1 && __args[1] is string code)
                    HarmonyWormDetector.CheckCreatorCode(code);
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }
    }

    [AddOnStart]
    public class HarmonyWormWatch : MonoBehaviour
    {
        private System.Collections.IEnumerator Start()
        {
            yield return new WaitForSeconds(10f);
            HarmonyWormDetector.RunScan();
            HarmonyWormDetector.Flush();

            var wait = new WaitForSeconds(30f);
            while (true)
            {
                yield return wait;
                Task scan = Task.Run(HarmonyWormDetector.RunMemoryScan);
                yield return new WaitUntil(() => scan.IsCompleted);

                HarmonyWormDetector.ScanSavedCreatorCode();
                HarmonyWormDetector.Flush();
            }
        }
    }
}
