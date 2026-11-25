/*
 * ii's Stupid Menu  Libraries/Core/Assets.cs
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
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using UnityEngine;
using UnityEngine.Networking;
using static iiMenu.Libraries.Core.Files;

namespace iiMenu.Libraries.Core
{
    public class Assets
    {
        private static AssetBundle assetBundle;
        private static void LoadAssetBundle()
        {
            Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"{PluginInfo.ClientResourcePath}.iimenu");
            if (stream != null)
                assetBundle = AssetBundle.LoadFromStream(stream);
            else
                Logs.LogError("Failed to load assetbundle");
        }

        public static T LoadObject<T>(string assetName) where T : Object
        {
            if (assetBundle == null)
                LoadAssetBundle();

            T gameObject = Object.Instantiate(assetBundle.LoadAsset<T>(assetName));
            return gameObject;
        }

        public static T LoadAsset<T>(string assetName) where T : Object
        {
            if (assetBundle == null)
                LoadAssetBundle();

            T gameObject = assetBundle.LoadAsset(assetName) as T;
            return gameObject;
        }

        public static readonly Dictionary<string, AudioClip> audioFilePool = new Dictionary<string, AudioClip>();

        public static void LoadSoundFromFile(string fileName, System.Action<AudioClip> onLoaded)
        {
            Coroutines.instance.StartCoroutine(Load());

            IEnumerator Load()
            {
                if (audioFilePool.TryGetValue(fileName, out var cached) && cached != null)
                {
                    onLoaded?.Invoke(cached);
                    yield break;
                }

                string filePath = $"{GetGamePath()}/{PluginInfo.BaseDirectory}/{fileName}";
                string url = $"file://{filePath}";
                var handler = new DownloadHandlerAudioClip(url, AudioType.UNKNOWN);

                using UnityWebRequest request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET, handler, null);

                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Logs.LogError($"Failed to load audio file '{fileName}': {request.error}\nPath: {url}");
                    onLoaded?.Invoke(null);
                    yield break;
                }

                AudioClip clip = handler.audioClip;

                if (clip != null)
                    audioFilePool[fileName] = clip;

                onLoaded?.Invoke(clip);
            }
        }

        private static readonly Dictionary<string, List<System.Action<AudioClip>>> soundDownloads = new Dictionary<string, List<System.Action<AudioClip>>>();
        public static void LoadSoundFromURL(string resourcePath, string fileName, System.Action<AudioClip> action = null)
        {
            string filePath = $"{PluginInfo.BaseDirectory}/{fileName}";

            // Already on disk: never hit the server again.
            if (File.Exists(filePath))
            {
                if (action != null)
                    LoadSoundFromFile(fileName, action);
                return;
            }

            // Already downloading: queue up instead of sending the same request again.
            if (soundDownloads.TryGetValue(fileName, out var waiting))
            {
                if (action != null)
                    waiting.Add(action);
                return;
            }

            soundDownloads[fileName] = new List<System.Action<AudioClip>>();
            if (action != null)
                soundDownloads[fileName].Add(action);

            Coroutines.instance.StartCoroutine(Load());

            IEnumerator Load()
            {
                yield return DownloadToFile(resourcePath, filePath, fileName);
                FinishSoundDownload(fileName);
            }
        }

        // Saves a download to disk through a .part file. Falls back to a buffered download when Unity cannot open the file itself (seen on Linux).
        private static IEnumerator DownloadToFile(string url, string filePath, string fileName)
        {
            string tempPath = Path.GetFullPath(filePath + ".part");

            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                bool streamToDisk = true;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(tempPath));
                    if (File.Exists(tempPath))
                        File.Delete(tempPath);

                    request.downloadHandler = new DownloadHandlerFile(tempPath) { removeFileOnAbort = true };
                }
                catch (System.Exception e)
                {
                    Logs.LogWarning($"Could not stream {fileName} to disk, buffering instead: {e.Message}");
                    streamToDisk = false;
                }

                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Logs.LogError($"Failed to download {fileName}: {request.error}");
                    yield break;
                }

                try
                {
                    if (!streamToDisk)
                        File.WriteAllBytes(tempPath, request.downloadHandler.data);

                    if (File.Exists(filePath))
                        File.Delete(filePath);
                    File.Move(tempPath, filePath);
                    Logs.Log("Downloaded " + fileName);
                }
                catch (System.Exception e)
                {
                    Logs.LogError($"Failed to save {fileName}: {e.Message}");
                }
            }
        }

        private static void FinishSoundDownload(string fileName)
        {
            List<System.Action<AudioClip>> callbacks = soundDownloads[fileName];
            soundDownloads.Remove(fileName);

            bool downloaded = File.Exists($"{PluginInfo.BaseDirectory}/{fileName}");
            foreach (System.Action<AudioClip> callback in callbacks)
            {
                if (downloaded)
                    LoadSoundFromFile(fileName, callback);
                else
                    callback(null);
            }
        }

        private static readonly HashSet<string> videoDownloads = new HashSet<string>();
        // Downloads once into the menu folder; every later call plays straight from disk.
        public static void LoadVideoFromURL(string resourcePath, string fileName, System.Action<string> onReady)
        {
            string filePath = $"{PluginInfo.BaseDirectory}/{fileName}";
            if (File.Exists(filePath))
            {
                onReady("file://" + Path.GetFullPath(filePath));
                return;
            }

            if (!videoDownloads.Add(fileName))
                return;

            Coroutines.instance.StartCoroutine(Load());

            IEnumerator Load()
            {
                Logs.Log("Downloading " + fileName);
                yield return DownloadToFile(resourcePath, filePath, fileName);

                videoDownloads.Remove(fileName);
                if (File.Exists(filePath))
                    onReady("file://" + Path.GetFullPath(filePath));
            }
        }

        public static readonly Dictionary<string, Texture2D> textureResourceDictionary = new Dictionary<string, Texture2D>();
        public static Texture2D LoadTextureFromResource(string resourcePath)
        {
            if (textureResourceDictionary.TryGetValue(resourcePath, out Texture2D existingTexture))
                return existingTexture;

            Texture2D texture = new Texture2D(2, 2);

            Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourcePath);
            if (stream != null)
            {
                byte[] fileData = new byte[stream.Length];

                stream.Read(fileData, 0, (int)stream.Length);
                texture.LoadImage(fileData);
            }
            else
                Logs.LogError("Failed to load texture from resource: " + resourcePath);

            textureResourceDictionary[resourcePath] = texture;

            return texture;
        }

        public static readonly Dictionary<string, Texture2D> textureUrlDictionary = new Dictionary<string, Texture2D>();
        public static Texture2D LoadTextureFromURL(string resourcePath, string fileName)
        {
            if (textureUrlDictionary.TryGetValue(resourcePath, out Texture2D existingTexture))
                return existingTexture;

            string filePath = $"{PluginInfo.BaseDirectory}/{fileName}";
            string directory = Path.GetDirectoryName(filePath);
            if (!Directory.Exists(directory))

                Directory.CreateDirectory(directory);

            if (!File.Exists(filePath))
            {
                Logs.Log("Downloading " + fileName);
                try
                {
                    using WebClient stream = new WebClient();
                    stream.DownloadFile(resourcePath, filePath);
                }
                catch (System.Exception e)
                {
                    Logs.LogError($"Failed to download {fileName}: {e.Message}");
                    try { File.Delete(filePath); } catch (System.Exception swallowed) { Logs.Debug(swallowed); }
                    return new Texture2D(2, 2); // not cached, so a later call retries
                }
            }

            Texture2D texture = LoadTextureFromFile(fileName);

            textureUrlDictionary[resourcePath] = texture;

            return texture;
        }

        public static readonly Dictionary<string, Texture2D> textureFileDirectory = new Dictionary<string, Texture2D>();
        public static Texture2D LoadTextureFromFile(string fileName)
        {
            if (textureFileDirectory.TryGetValue(fileName, out Texture2D existingTexture))
                return existingTexture;

            string filePath = $"{PluginInfo.BaseDirectory}/{fileName}";
            string directory = Path.GetDirectoryName(filePath);
            if (!Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            Texture2D texture = new Texture2D(2, 2);

            byte[] bytes = File.ReadAllBytes(filePath);
            texture.LoadImage(bytes);

            textureFileDirectory[fileName] = texture;

            return texture;
        }
    }
}
