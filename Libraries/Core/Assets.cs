/*
 * ii's Stupid Menu  Libraries/Core/Assets.cs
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

using iiMenu.Core;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Networking;
using static iiMenu.Libraries.Core.Files;

namespace iiMenu.Libraries.Core
{
    public class Assets
    {
        private static AssetBundle assetBundle;
        private static AssetBundleCreateRequest bundleRequest;

        public static void PreloadAssetBundle()
        {
            Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"{PluginInfo.ClientResourcePath}.iimenu");
            if (stream != null)
                bundleRequest = AssetBundle.LoadFromStreamAsync(stream);
        }

        private static void LoadAssetBundle()
        {
            if (bundleRequest != null)
            {
                // Reading this before the load is done waits for it
                assetBundle = bundleRequest.assetBundle;
                bundleRequest = null;
                if (assetBundle != null)
                    return;
            }

            Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"{PluginInfo.ClientResourcePath}.iimenu");
            if (stream != null)
                assetBundle = AssetBundle.LoadFromStream(stream);
            else
                Logs.LogError("Failed to load assetbundle");
        }

        public static string HashFile(string filePath)
        {
            using Stream stream = File.OpenRead(filePath);
            using System.Security.Cryptography.MD5 md5 = System.Security.Cryptography.MD5.Create();
            return System.BitConverter.ToString(md5.ComputeHash(stream)).Replace("-", "");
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

        #region Server files

        public static string ServerUrl(string file) => $"{PluginInfo.ServerResourcePath}/{file}";

        /// <summary>
        /// Where a file of the server is saved: Resources/Server/a/b.c becomes iisStupidMenu/a/b.c. Null for a path that could leave the menu folder.
        /// Everything from Resources/Server goes through here or the LoadServer methods, so the two paths cannot differ.
        /// </summary>
        public static string ServerFile(string file)
        {
            if (!string.IsNullOrEmpty(file) && file.Split('/').All(part => part != "" && !part.EndsWith(".") && !part.EndsWith(" ") && part.All(c => c >= ' ' && !"\\:*?\"<>|".Contains(c))))
                return $"{PluginInfo.BaseDirectory}/{file}";

            Logs.LogError($"Not a path of a server file: {file}");
            return null;
        }

        public static void LoadServerSound(string file, System.Action<AudioClip> action = null)
        {
            string path = ServerFile(file);
            if (path == null)
            {
                action?.Invoke(null);
                return;
            }

            DeleteOldPetSound(file, path);
            LoadSoundFromURL(ServerUrl(file), file, action);
        }

        private static readonly Dictionary<string, Texture2D> serverTextures = new Dictionary<string, Texture2D>();
        public static Texture2D LoadServerTexture(string file, string query = "")
        {
            if (serverTextures.TryGetValue(file, out Texture2D ready))
                return ready;
            if (ServerFile(file) == null)
                return null;

            string url = ServerUrl(file) + query;
            Texture2D texture = LoadTextureFromURL(url, file);
            if (IsTextureReady(url))
                serverTextures[file] = texture;
            return texture;
        }

        public static void LoadServerVideo(string file, System.Action<string> onReady)
        {
            if (ServerFile(file) != null)
                LoadVideoFromURL(ServerUrl(file), file, onReady);
        }

        private static readonly HashSet<string> serverDownloads = new HashSet<string>();
        /// <summary>Downloads again when the file is there already. Callers that ask for the same file at the same time share one download.</summary>
        public static IEnumerator DownloadServerFile(string file, int timeoutSeconds = 60)
        {
            string path = ServerFile(file);
            if (path == null)
                yield break;

            if (serverDownloads.Add(file))
                Coroutines.instance.StartCoroutine(Download());
            while (serverDownloads.Contains(file))
                yield return null;

            IEnumerator Download()
            {
                yield return DownloadToFile(ServerUrl(file), path, file, timeoutSeconds);
                serverDownloads.Remove(file);
            }
        }

        // The start of the MD5 of each pet sound that was later replaced on the server under the same name
        private const string OldPetSounds =
            "0447A63F 0C803F02 0E36C33C 0F941C37 11537A20 115D4F8E 12807E00 17B5E1EB 18489573 1E16503E 22AD933A 272ECB97 2B57363B 2C184F61 2C34CBA9 2CCA026A 2F70BE10 30BE3466 31959CC8 330C3BC1 3544F414 " +
            "35584328 37E78426 3A3B9D86 3D067772 42617507 43244C0F 46C0C03E 4B269909 52A93EA1 5567BD45 59CB164E 5C6A9DCB 65903985 66ABA912 6BB53F55 712268D5 722BAE52 781C4704 7FC2DA55 826B7A04 83F28416 " +
            "8E13DE34 8F5F4AC4 90E6AC62 91A32859 959EB900 96B293F1 99FE8B50 9EA59460 9EF278CD A156859C A33E67A0 A3A176C4 A44CDC8C A89227C7 ACA5FFAA ADE1E939 AE47A46E B30E14EC B4ADB603 B704167C C0588E53 " +
            "C479503C C8CAD8E8 C9381D0D CABC6068 CDD1092D D0EC50F5 D3B327F3 D5D7E059 D6546B7C D9E3CB2A DAFA13BD DB112BB8 E13ACC21 E89E69E6 E96AFC8A ECF9BAA1 EF37DB95 F6DD0B73 FB6A020B FCB9C963";
        private static readonly HashSet<string> checkedPetSounds = new HashSet<string>();

        private static void DeleteOldPetSound(string file, string path)
        {
            if (!file.StartsWith("Audio/Mods/Toys/pet") || !checkedPetSounds.Add(file))
                return;

            try
            {
                if (File.Exists(path) && OldPetSounds.Contains(HashFile(path)[..8]))
                    File.Delete(path);
            }
            catch (System.Exception e) { Logs.LogWarning($"Could not replace {file}: {e.Message}"); }
        }

        #endregion

        public static readonly Dictionary<string, AudioClip> audioFilePool = new Dictionary<string, AudioClip>();

        /// <summary>Streaming decodes the clip while it plays, which loads long music at once and keeps it small in memory.</summary>
        public static void LoadSoundFromFile(string fileName, System.Action<AudioClip> onLoaded, bool stream = false)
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
                var handler = new DownloadHandlerAudioClip(url, AudioType.UNKNOWN) { streamAudio = stream };

                using UnityWebRequest request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET, handler, null);

                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Logs.LogError($"Failed to load audio file '{fileName}': {request.error}\nPath: {url}");
                    onLoaded?.Invoke(null);
                    yield break;
                }

                AudioClip clip = handler.audioClip;

                while (clip != null && clip.loadState == AudioDataLoadState.Loading)
                    yield return null;

                if (clip != null && clip.loadState == AudioDataLoadState.Failed)
                {
                    Logs.LogError($"Failed to decode audio file '{fileName}'");
                    clip = null;
                }

                if (clip != null)
                    audioFilePool[fileName] = clip;

                onLoaded?.Invoke(clip);
            }
        }

        private static readonly Dictionary<string, List<System.Action<AudioClip>>> soundDownloads = new Dictionary<string, List<System.Action<AudioClip>>>();
        public static void LoadSoundFromURL(string resourcePath, string fileName, System.Action<AudioClip> action = null, bool stream = false)
        {
            string filePath = $"{PluginInfo.BaseDirectory}/{fileName}";

            // Already on disk: never hit the server again.
            if (File.Exists(filePath))
            {
                if (action != null)
                    LoadSoundFromFile(fileName, action, stream);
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
                FinishSoundDownload(fileName, stream);
            }
        }

        // Saves a download to disk through a .part file. Falls back to a buffered download when Unity cannot open the file itself (seen on Linux).
        public static IEnumerator DownloadToFile(string url, string filePath, string fileName, int timeoutSeconds = 60)
        {
            string tempPath = Path.GetFullPath(filePath + ".part");

            string home = PluginInfo.ServerResourcePath;
            IEnumerable<string> sources = new[] { url };
            if (url.StartsWith(home + "/"))
                sources = sources.Concat(Domains.ResourceMirrors.Select(mirror => mirror + url[home.Length..]));

            foreach (string source in sources)
            {
                using (UnityWebRequest request = UnityWebRequest.Get(source))
                {
                    // Without a timeout an unreachable server keeps the request (and the caller) waiting forever.
                    request.timeout = timeoutSeconds;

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
                        request.downloadHandler.Dispose();
                        try { File.Delete(tempPath); }
                        catch (System.Exception swallowed) { Logs.Debug(swallowed); }
                        continue;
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

                    yield break;
                }
            }
        }

        private static void FinishSoundDownload(string fileName, bool stream)
        {
            List<System.Action<AudioClip>> callbacks = soundDownloads[fileName];
            soundDownloads.Remove(fileName);

            bool downloaded = File.Exists($"{PluginInfo.BaseDirectory}/{fileName}");
            foreach (System.Action<AudioClip> callback in callbacks)
            {
                if (downloaded)
                    LoadSoundFromFile(fileName, callback, stream);
                else
                    callback(null);
            }
        }

        private static readonly Dictionary<string, System.Action<string>> videoDownloads = new Dictionary<string, System.Action<string>>();
        // Downloads once into the menu folder; every later call plays straight from disk.
        public static void LoadVideoFromURL(string resourcePath, string fileName, System.Action<string> onReady)
        {
            string filePath = $"{PluginInfo.BaseDirectory}/{fileName}";
            if (File.Exists(filePath))
            {
                onReady("file://" + Path.GetFullPath(filePath));
                return;
            }

            if (videoDownloads.ContainsKey(fileName))
            {
                videoDownloads[fileName] += onReady;
                return;
            }

            videoDownloads[fileName] = onReady;
            Coroutines.instance.StartCoroutine(Load());

            IEnumerator Load()
            {
                Logs.Log("Downloading " + fileName);
                yield return DownloadToFile(resourcePath, filePath, fileName, 600);

                videoDownloads.Remove(fileName, out System.Action<string> ready);
                if (File.Exists(filePath))
                    ready("file://" + Path.GetFullPath(filePath));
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
        private static readonly HashSet<string> textureReady = new HashSet<string>();
        private static readonly HashSet<string> textureDownloads = new HashSet<string>();
        private static readonly Dictionary<string, float> textureRetryAt = new Dictionary<string, float>();
        private const float TextureRetrySeconds = 30f;
        private const int TextureTimeoutSeconds = 20;

        /// <summary>True once the image behind this URL has real pixels (it was on disk or finished downloading).</summary>
        public static bool IsTextureReady(string resourcePath) =>
            textureReady.Contains(resourcePath);

        /// <summary>
        /// Never blocks. Returns the texture right away; if the image still has to be downloaded the texture is a 2x2
        /// placeholder that is filled in place when the download finishes, so anything already using it updates by itself.
        /// A failed or timed out download is retried after a cooldown instead of freezing the game.
        /// </summary>
        private static readonly HashSet<string> serverIcons = new HashSet<string> { "discord", "heart", "home", "players", "mic", "micoff", "camflip", "quick0", "quick1" };

        public static Texture2D LoadIconTexture(string icon) =>
            serverIcons.Contains(icon)
                ? LoadServerTexture($"Images/Icons/{icon}.png")
                : LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.{icon}.png");

        public static Texture2D LoadTextureFromURL(string resourcePath, string fileName)
        {
            if (textureUrlDictionary.TryGetValue(resourcePath, out Texture2D existingTexture) && textureReady.Contains(resourcePath))
                return existingTexture;

            string filePath = $"{PluginInfo.BaseDirectory}/{fileName}";

            if (textureUrlDictionary.TryGetValue(resourcePath, out existingTexture))
            {
                if (!textureDownloads.Contains(resourcePath)
                    && (!textureRetryAt.TryGetValue(resourcePath, out float retryAt) || Time.time >= retryAt))
                {
                    if (File.Exists(filePath))
                        FinishTexture(existingTexture, resourcePath, filePath, fileName);
                    else
                        Coroutines.instance.StartCoroutine(DownloadTexture(existingTexture, resourcePath, filePath, fileName));
                }

                return existingTexture;
            }

            string directory = Path.GetDirectoryName(filePath);
            if (!Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            if (File.Exists(filePath))
            {
                Texture2D onDisk = LoadTextureFromFile(fileName);
                textureUrlDictionary[resourcePath] = onDisk;
                textureReady.Add(resourcePath);
                return onDisk;
            }

            Texture2D placeholder = new Texture2D(2, 2);
            textureUrlDictionary[resourcePath] = placeholder;
            Coroutines.instance.StartCoroutine(DownloadTexture(placeholder, resourcePath, filePath, fileName));
            return placeholder;
        }

        private static IEnumerator DownloadTexture(Texture2D target, string url, string filePath, string fileName)
        {
            textureDownloads.Add(url);
            Logs.Log("Downloading " + fileName);

            yield return DownloadToFile(url, filePath, fileName, TextureTimeoutSeconds);

            textureDownloads.Remove(url);

            if (File.Exists(filePath))
                FinishTexture(target, url, filePath, fileName);
            else
                textureRetryAt[url] = Time.time + TextureRetrySeconds;
        }

        // Fills the texture from the saved file. A file that is not an image (an error page) is deleted so it cannot stick.
        private static void FinishTexture(Texture2D target, string url, string filePath, string fileName)
        {
            try
            {
                if (target != null && target.LoadImage(File.ReadAllBytes(filePath)))
                {
                    textureFileDirectory[fileName] = target;
                    textureReady.Add(url);
                    return;
                }

                Logs.LogError($"{fileName} is not a valid image, deleting it.");
                File.Delete(filePath);
            }
            catch (System.Exception e)
            {
                Logs.LogError($"Failed to read {fileName}: {e.Message}");
            }

            textureRetryAt[url] = Time.time + TextureRetrySeconds;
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
