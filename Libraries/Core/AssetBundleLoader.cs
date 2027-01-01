/*
 * ii's Stupid Menu  Libraries/Core/AssetBundleLoader.cs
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

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using iiMenu.Libraries.Interface;
using UnityEngine;
using static iiMenu.Frontend.Prompts;
using Logs = iiMenu.Core.Logs;

namespace iiMenu.Libraries.Core
{
    /// <summary>
    /// Fetches external AssetBundles at runtime and hands back the loaded bundle. A mod that ships content
    /// (models, sounds, prefabs) on its own server downloads it once to disk, then loads it with
    /// AssetBundle.LoadFromFile. Concurrent requests for the same bundle share one download, a loaded bundle
    /// stays cached until <see cref="Unload"/>, and a bundle that fails <c>validate</c> is deleted so the next
    /// call re-downloads it.
    ///
    /// Mods should not open their own UnityWebRequest or manage the prompt; call <see cref="Ensure"/>.
    /// The same file path may be requested from many places every frame; it is safe and cheap.
    /// </summary>
    public static class AssetBundleLoader
    {
        private static readonly Dictionary<string, AssetBundle> bundles = new Dictionary<string, AssetBundle>();
        private static readonly HashSet<string> downloading = new HashSet<string>();
        private static readonly HashSet<string> asked = new HashSet<string>();
        private static readonly Dictionary<string, List<Action<AssetBundle>>> pending = new Dictionary<string, List<Action<AssetBundle>>>();

        /// <summary>Shared cache folder for new bundles. Existing mods may keep their own path.</summary>
        public static string BundleDir => $"{PluginInfo.BaseDirectory}/AssetBundles";

        /// <summary>Convenience path for a bundle stored in the shared <see cref="BundleDir"/>.</summary>
        public static string PathFor(string fileName) => $"{BundleDir}/{fileName}";

        /// <summary>True once the bundle file is on disk (downloaded), whether or not it is loaded yet.</summary>
        public static bool IsDownloaded(string filePath) =>
            !string.IsNullOrEmpty(filePath) && File.Exists(filePath);

        /// <summary>True while the bundle is loaded in memory.</summary>
        public static bool IsLoaded(string filePath) =>
            bundles.TryGetValue(filePath, out AssetBundle bundle) && bundle != null;

        /// <summary><see cref="Ensure"/> for a bundle under Resources/Server, like "AssetBundles/human". It is saved under the same path.</summary>
        public static void EnsureServer(string file, string label, Action<AssetBundle> onReady,
            int timeoutSeconds = 120, Func<AssetBundle, bool> validate = null, bool optional = false) =>
            Ensure(Assets.ServerUrl(file), Assets.ServerFile(file), label, onReady, timeoutSeconds, validate, optional);

        /// <summary>
        /// Ensures the bundle is on disk and loaded, then calls onReady with it (or null on failure).
        /// A cached bundle returns immediately. A downloaded but invalid bundle is deleted and re-downloaded.
        /// The user is asked once before downloading (declining is remembered for the session); pass a
        /// <paramref name="validate"/> to reject a bundle whose contents are not what the mod expects.
        /// </summary>
        public static void Ensure(string url, string filePath, string label, Action<AssetBundle> onReady,
            int timeoutSeconds = 120, Func<AssetBundle, bool> validate = null, bool optional = false)
        {
            if (onReady == null || string.IsNullOrEmpty(filePath))
                return;

            if (bundles.TryGetValue(filePath, out AssetBundle cached) && cached != null)
            {
                onReady(cached);
                return;
            }

            if (IsDownloaded(filePath))
            {
                AssetBundle onDisk = Load(filePath, validate);
                if (onDisk != null)
                {
                    onReady(onDisk);
                    return;
                }
                // Invalid bundle was deleted; allow a fresh prompt and fall through to re-download.
                asked.Remove(filePath);
            }

            if (downloading.Contains(filePath))
            {
                if (!pending.TryGetValue(filePath, out List<Action<AssetBundle>> queue))
                    pending[filePath] = queue = new List<Action<AssetBundle>>();
                queue.Add(onReady);
                return;
            }

            if (asked.Contains(filePath))
                return;

            asked.Add(filePath);
            pending[filePath] = new List<Action<AssetBundle>> { onReady };

            if (string.IsNullOrEmpty(label))
            {
                StartDownload(url, filePath, timeoutSeconds, validate);
                return;
            }

            Coroutines.instance.StartCoroutine(AskAndDownload(url, filePath, label, timeoutSeconds, validate, optional));
        }

        /// <summary>
        /// Loads an already-downloaded bundle from disk. Returns null (and deletes the file) if it is missing
        /// or fails <paramref name="validate"/>. Does no network work; use <see cref="Ensure"/> to download first.
        /// </summary>
        public static AssetBundle Load(string filePath, Func<AssetBundle, bool> validate = null)
        {
            if (bundles.TryGetValue(filePath, out AssetBundle cached) && cached != null)
                return cached;

            if (!IsDownloaded(filePath))
                return null;

            AssetBundle bundle = null;
            try
            {
                bundle = AssetBundle.LoadFromFile(Path.GetFullPath(filePath));
                if (bundle != null && (validate == null || validate(bundle)))
                {
                    bundles[filePath] = bundle;
                    Logs.Log($"AssetBundleLoader: loaded {Path.GetFileName(filePath)}");
                    return bundle;
                }

                Logs.LogError($"AssetBundleLoader: {Path.GetFileName(filePath)} is not a valid bundle");
            }
            catch (Exception e)
            {
                Logs.LogError($"AssetBundleLoader: could not load {Path.GetFileName(filePath)}: {e.Message}");
            }

            if (bundle != null)
                bundle.Unload(true);
            try { File.Delete(filePath); } catch (Exception swallowed) { Logs.Debug(swallowed); }
            return null;
        }

        /// <summary>Loads an asset out of an already-downloaded bundle. Returns null on miss.</summary>
        public static T GetAsset<T>(string filePath, string assetName) where T : UnityEngine.Object
        {
            AssetBundle bundle = Load(filePath);
            if (bundle == null)
                return null;

            try
            {
                return bundle.LoadAsset<T>(assetName);
            }
            catch (Exception e)
            {
                Logs.LogError($"AssetBundleLoader: could not load asset '{assetName}': {e.Message}");
                return null;
            }
        }

        /// <summary>Instantiates a prefab/object out of a downloaded bundle. Returns null on miss.</summary>
        public static T Instantiate<T>(string filePath, string assetName) where T : UnityEngine.Object
        {
            T asset = GetAsset<T>(filePath, assetName);
            return asset == null ? null : UnityEngine.Object.Instantiate(asset);
        }

        /// <summary>
        /// Cancels a pending prompt/ask so a later Ensure can prompt again. An already accepted download is
        /// not stopped. Use this when the mod that requested the bundle is turned off.
        /// </summary>
        public static void Forget(string filePath) =>
            asked.Remove(filePath);

        /// <summary>
        /// Unloads a loaded bundle and drops it from the cache. The next Ensure reloads it from disk.
        /// Pass false for unloadAllLoadedObjects to keep objects that are still in use alive.
        /// </summary>
        public static void Unload(string filePath, bool unloadAllLoadedObjects = true)
        {
            if (!bundles.TryGetValue(filePath, out AssetBundle bundle))
                return;

            bundles.Remove(filePath);

            if (bundle != null)
                bundle.Unload(unloadAllLoadedObjects);
        }

        private static IEnumerator AskAndDownload(string url, string filePath, string label, int timeoutSeconds, Func<AssetBundle, bool> validate, bool optional)
        {
            var callbacks = pending[filePath];
            bool Current() => pending.TryGetValue(filePath, out var active) && active == callbacks;
            long size = -1;
            using (UnityEngine.Networking.UnityWebRequest head = UnityEngine.Networking.UnityWebRequest.Head(url))
            {
                head.timeout = 10;
                yield return head.SendWebRequest();
                if (!Current()) yield break;
                if (!asked.Contains(filePath))
                {
                    pending.Remove(filePath);
                    yield break;
                }
                // Optional effects can render locally when their server asset hasn't been published.
                if (optional && head.responseCode == 404)
                {
                    Finish(filePath, null);
                    yield break;
                }
                if (head.result == UnityEngine.Networking.UnityWebRequest.Result.Success &&
                    long.TryParse(head.GetResponseHeader("Content-Length"), out long length) && length > 0)
                    size = length;
            }

            bool accepted = false;
            Prompt($"Download the {label}?{FormatSize(size)}", ("Download", () => accepted = true),
                ("No", () => { if (Current()) asked.Remove(filePath); }));

            while (!accepted && Current() && asked.Contains(filePath))
                yield return null;

            if (!Current()) yield break;
            if (!accepted || !asked.Contains(filePath))
            {
                if (optional) Finish(filePath, null);
                else pending.Remove(filePath);
                yield break;
            }

            StartDownload(url, filePath, timeoutSeconds, validate);
        }

        private static string FormatSize(long bytes) =>
            bytes <= 0 ? "" : bytes >= 1048576 ? $" ({bytes / 1048576f:0.0} MB)" : $" ({bytes / 1024f:0} KB)";

        private static void StartDownload(string url, string filePath, int timeoutSeconds, Func<AssetBundle, bool> validate)
        {
            downloading.Add(filePath);

            if (!pending.ContainsKey(filePath))
                pending[filePath] = new List<Action<AssetBundle>>();

            Coroutines.instance.StartCoroutine(Download(url, filePath, timeoutSeconds, validate));
        }

        private static IEnumerator Download(string url, string filePath, int timeoutSeconds, Func<AssetBundle, bool> validate)
        {
            string fileName = Path.GetFileName(filePath);

            try
            {
                string directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);
            }
            catch (Exception e)
            {
                Logs.LogError($"AssetBundleLoader: could not create bundle folder: {e.Message}");
            }

            Notifications.SendFormat("yellow", "DOWNLOAD", $"Downloading {fileName}...");
            yield return Assets.DownloadToFile(url, filePath, fileName, timeoutSeconds);

            AssetBundle bundle = IsDownloaded(filePath) ? Load(filePath, validate) : null;
            if (bundle == null)
                Logs.LogError($"AssetBundleLoader: download of {fileName} failed");

            Finish(filePath, bundle);
        }

        private static void Finish(string filePath, AssetBundle bundle)
        {
            downloading.Remove(filePath);
            if (bundle == null)
                asked.Remove(filePath);

            if (pending.TryGetValue(filePath, out List<Action<AssetBundle>> queue))
            {
                pending.Remove(filePath);
                foreach (Action<AssetBundle> callback in queue)
                    callback?.Invoke(bundle);
            }

        }
    }
}
