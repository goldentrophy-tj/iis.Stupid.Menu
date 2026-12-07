/*
 * ii's Stupid Menu  Libraries/Core/NugetLoader.cs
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

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using UnityEngine;
using static iiMenu.Frontend.Prompts;
using Logs = iiMenu.Core.Logs;

namespace iiMenu.Libraries.Core
{
    /// <summary>
    /// Fetches a NuGet package at runtime instead of using a PackageReference.
    /// Downloads the .nupkg from nuget.org, extracts its lib DLLs into a cache
    /// folder, and loads them with Assembly.LoadFrom so dependencies resolve from
    /// the same folder. Prompts before the first download of each package.
    ///
    /// URL shape (nuget flat container):
    ///   https://api.nuget.org/v3-flatcontainer/{id}/{version}/{id}.{version}.nupkg
    /// </summary>
    public static class NugetLoader
    {
        // Preferred lib TFMs, best first. The first one present in the package wins.
        private static readonly string[] PreferredFrameworks =
        {
            "netstandard2.0", "netstandard2.1", "net472", "net471", "net462", "net461", "net45", "net40", "net6.0", "net8.0"
        };

        private static readonly HashSet<string> asked = new HashSet<string>();
        private static readonly Dictionary<string, Assembly> cache = new Dictionary<string, Assembly>();

        public static string DependenciesDir => $"{PluginInfo.BaseDirectory}/Dependencies";

        /// <summary>
        /// Ensures a package is downloaded and its main DLL loaded, then calls
        /// onReady with the assembly. Prompts once before downloading. Safe to call
        /// repeatedly: cached assemblies return immediately, and a declined prompt
        /// is remembered for the session.
        /// </summary>
        public static void Ensure(string packageId, string version, string mainDll, Action<Assembly> onReady)
        {
            if (onReady == null)
                return;

            string packageDir = Path.Combine(DependenciesDir, $"{packageId}.{version}");
            string dllPath = Path.Combine(packageDir, mainDll);

            if (cache.TryGetValue(dllPath, out Assembly cached))
            {
                onReady(cached);
                return;
            }

            if (File.Exists(dllPath))
            {
                onReady(Load(dllPath));
                return;
            }

            if (asked.Contains(packageId + version))
                return;

            asked.Add(packageId + version);

            Prompt(
                $"External Photon Bots needs the {packageId} library to run. Download it now (~1-2 MB)?",
                Accept: () => Coroutines.instance.StartCoroutine(Download(packageId, version, mainDll, packageDir, dllPath, onReady)),
                Decline: () => { asked.Remove(packageId + version); },
                AcceptButton: "Download",
                DeclineButton: "No");
        }

        private static IEnumerator Download(string packageId, string version, string mainDll, string packageDir, string dllPath, Action<Assembly> onReady)
        {
            string id = packageId.ToLowerInvariant();
            string url = $"https://api.nuget.org/v3-flatcontainer/{id}/{version}/{id}.{version}.nupkg";
            string nupkgPath = Path.Combine(packageDir, $"{id}.{version}.nupkg");

            Directory.CreateDirectory(packageDir);

            yield return Assets.DownloadToFile(url, nupkgPath, $"{packageId}.{version}.nupkg", 120);

            if (!File.Exists(nupkgPath))
            {
                Logs.LogError($"NugetLoader: download of {packageId} {version} failed");
                asked.Remove(packageId + version);
                yield break;
            }

            bool extracted = false;
            Exception error = null;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    Extract(packageDir, nupkgPath);
                    extracted = true;
                }
                catch (Exception e)
                {
                    error = e;
                }
            });

            while (!extracted && error == null)
                yield return null;

            try { File.Delete(nupkgPath); } catch { }

            if (error != null)
            {
                Logs.LogError($"NugetLoader: could not extract {packageId} {version}: {error.Message}");
                asked.Remove(packageId + version);
                yield break;
            }

            if (!File.Exists(dllPath))
            {
                Logs.LogError($"NugetLoader: {mainDll} not found in {packageId} {version}");
                asked.Remove(packageId + version);
                yield break;
            }

            onReady(Load(dllPath));
        }

        // Extracts every DLL from the best matching lib/<tfm>/ folder so the
        // package's own dependencies sit beside the main DLL and resolve.
        private static void Extract(string packageDir, string nupkgPath)
        {
            using (ZipArchive archive = ZipFile.OpenRead(nupkgPath))
            {
                string chosen = ChooseFramework(archive);
                if (chosen == null)
                    throw new InvalidOperationException("package has no lib/ DLLs");

                string prefix = "lib/" + chosen + "/";
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (!entry.FullName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (!entry.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string target = Path.Combine(packageDir, entry.Name);
                    entry.ExtractToFile(target, true);
                }
            }
        }

        private static string ChooseFramework(ZipArchive archive)
        {
            var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                if (!entry.FullName.StartsWith("lib/", StringComparison.OrdinalIgnoreCase))
                    continue;
                string rest = entry.FullName.Substring(4);
                int slash = rest.IndexOf('/');
                if (slash > 0)
                    present.Add(rest.Substring(0, slash));
            }

            foreach (string tfm in PreferredFrameworks)
                if (present.Contains(tfm))
                    return tfm;

            foreach (string tfm in present)
                return tfm;

            return null;
        }

        private static Assembly Load(string dllPath)
        {
            if (cache.TryGetValue(dllPath, out Assembly cached))
                return cached;

            Assembly assembly = Assembly.LoadFrom(dllPath);
            cache[dllPath] = assembly;
            Logs.Log($"NugetLoader: loaded {Path.GetFileName(dllPath)} {assembly.GetName().Version}");
            return assembly;
        }
    }
}
