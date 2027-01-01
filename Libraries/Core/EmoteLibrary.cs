/*
 * ii's Stupid Menu  Libraries/Core/EmoteLibrary.cs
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
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using Logs = iiMenu.Core.Logs;
using Object = UnityEngine.Object;

namespace iiMenu.Libraries.Core
{
    /// <summary>
    /// Every Fortnite emote of a game version, from the emote server. The list is refreshed when it is opened,
    /// an emote downloads the first time it is played, and everything stays on disk and works without the server.
    /// </summary>
    public static class EmoteLibrary
    {
        private const string Server = "https://fn.iidk.online";
        private const int KeepSounds = 8;

        public sealed class Emote
        {
            public string id, name, motion, sound, icon;
            public float intro, loop;
            public float? soundLoop;
        }

        public sealed class Index
        {
            public string version;
            public Emote[] emotes;
        }

        public sealed class Page
        {
            public string title, letter, icons;
            public Emote[] emotes;
        }

        public sealed class Wheel
        {
            public Page[] pages;
        }

        public static Emote[] Emotes = Array.Empty<Emote>();
        public static string[] Versions = Array.Empty<string>();
        public static EmoteMotion.Bone[] Rig;

        /// <summary>The chosen game version, or null for the newest one.</summary>
        public static string Version;

        internal static readonly List<(string hash, AudioClip clip)> sounds = new List<(string, AudioClip)>();

        private static string PathFor(string file) => $"{PluginInfo.BaseDirectory}/Emotes/{file}";
        private static string VersionFile(string file) => $"v/{(Versions.Contains(Version) ? Version : Versions.FirstOrDefault())}/{file}";
        private static string IndexFile => VersionFile("index.json");

        public static Emote Find(string id) => string.IsNullOrEmpty(id) ? null : Array.Find(Emotes, emote => emote.id == id);

        private static void ReadRig()
        {
            Versions = Read<string[]>("versions.json") ?? Versions;
            Rig = Read<EmoteMotion.Bone[]>("rig.json") ?? Rig;
        }

        public static void ReadDisk()
        {
            ReadRig();
            Emotes = Read<Index>(IndexFile)?.emotes ?? Array.Empty<Emote>();
        }

        private static T Read<T>(string file) where T : class
        {
            string path = PathFor(file);
            if (!File.Exists(path))
                return null;

            try { return Files.FromJson<T>(File.ReadAllText(path)); }
            catch (Exception e)
            {
                Logs.LogError($"The emote file {file} is damaged: {e.Message}");
                return null;
            }
        }

        /// <summary>Downloads the newest list, then calls done with whether there are emotes to play.</summary>
        public static void Refresh(Action<bool> done = null)
        {
            Coroutines.instance.StartCoroutine(Load());

            IEnumerator Load()
            {
                yield return Download("versions.json");
                yield return Download("rig.json");
                ReadRig();
                if (Versions.Length > 0)
                    yield return Download(IndexFile);

                string file = IndexFile;
                Task<Index> read = Task.Run(() => Read<Index>(file));
                while (!read.IsCompleted)
                    yield return null;

                Emotes = read.Result?.emotes ?? Array.Empty<Emote>();
                done?.Invoke(Rig != null && Emotes.Length > 0);
            }
        }

        /// <summary>The emotes sorted into pages of eight. Called right away with the pages on disk, and again with the newest ones, null when there are none.</summary>
        public static void GetPages(Action<Page[], bool> ready)
        {
            Coroutines.instance.StartCoroutine(Load());

            IEnumerator Load()
            {
                ReadRig();
                ready(Read<Wheel>(VersionFile("wheel.json"))?.pages, false);
                yield return Download("versions.json");
                yield return Download("rig.json");
                ReadRig();
                if (Versions.Length > 0)
                    yield return Download(VersionFile("wheel.json"));

                ready(Rig == null ? null : Read<Wheel>(VersionFile("wheel.json"))?.pages, true);
            }
        }

        /// <summary>A picture of the emote server that the caller destroys. Null when it could not be downloaded.</summary>
        public static void GetPicture(string hash, Action<Texture2D> ready)
        {
            Coroutines.instance.StartCoroutine(Load());

            IEnumerator Load()
            {
                string file = "f/" + Path.GetFileName(hash);
                if (!File.Exists(PathFor(file)))
                    yield return Download(file);

                Texture2D picture = null;
                if (File.Exists(PathFor(file)))
                {
                    picture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                    if (!picture.LoadImage(File.ReadAllBytes(PathFor(file)), true))
                    {
                        Object.Destroy(picture);
                        picture = null;
                        File.Delete(PathFor(file));
                    }
                }

                ready(picture);
            }
        }

        private static IEnumerator Download(string file) =>
            Assets.DownloadToFile($"{Server}/{file}", PathFor(file), file, 20);

        /// <summary>Gets an emote ready to play. The motion is null when it could not be downloaded, the sound when it has none.</summary>
        public static void Get(Emote emote, Action<EmoteMotion, AudioClip> ready)
        {
            Coroutines.instance.StartCoroutine(Load());

            IEnumerator Load()
            {
                string motionFile = "f/" + Path.GetFileName(emote.motion);
                if (!File.Exists(PathFor(motionFile)))
                    yield return Download(motionFile);

                EmoteMotion motion = null;
                if (File.Exists(PathFor(motionFile)))
                {
                    Task<EmoteMotion> read = Task.Run(() => new EmoteMotion(File.ReadAllBytes(PathFor(motionFile))));
                    while (!read.IsCompleted)
                        yield return null;

                    if (read.IsFaulted)
                    {
                        Logs.LogError($"Could not read the emote {emote.name}: {read.Exception.InnerException.Message}");
                        File.Delete(PathFor(motionFile));
                    }
                    else
                        motion = read.Result;
                }

                AudioClip sound = null;
                if (motion != null && !string.IsNullOrEmpty(emote.sound))
                    yield return LoadSound(Path.GetFileName(emote.sound), clip => sound = clip);

                ready(motion, sound);
            }
        }

        private static IEnumerator LoadSound(string hash, Action<AudioClip> loaded)
        {
            AudioClip cached = sounds.Find(entry => entry.hash == hash).clip;
            if (cached != null)
            {
                loaded(cached);
                yield break;
            }

            string path = PathFor("f/" + hash);
            if (!File.Exists(path))
                yield return Download("f/" + hash);
            if (!File.Exists(path))
                yield break;

            using UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(new Uri(Path.GetFullPath(path)).AbsoluteUri, AudioType.OGGVORBIS);
            yield return request.SendWebRequest();

            AudioClip clip = request.result == UnityWebRequest.Result.Success ? DownloadHandlerAudioClip.GetContent(request) : null;
            if (clip == null || clip.samples == 0)
            {
                Logs.LogError($"Could not read the emote sound {hash}: {request.error}");
                File.Delete(path);
                yield break;
            }

            sounds.Add((hash, clip));
            if (sounds.Count > KeepSounds)
            {
                Object.Destroy(sounds[0].clip);
                sounds.RemoveAt(0);
            }

            loaded(clip);
        }

        /// <summary>A sound that plays its intro once, then repeats the rest without a gap for as long as it is played.</summary>
        public static AudioClip Endless(AudioClip sound, float loopStart)
        {
            int channels = sound.channels, length = sound.samples;
            int start = Mathf.Clamp(Mathf.RoundToInt(loopStart * sound.frequency), 0, length - 1);
            float[] samples = new float[length * channels];
            sound.GetData(samples, 0);

            int position = 0;
            return AudioClip.Create(sound.name, sound.frequency * 3600, channels, sound.frequency, true, data =>
            {
                for (int i = 0; i < data.Length; i += channels)
                {
                    for (int channel = 0; channel < channels; channel++)
                        data[i + channel] = samples[position * channels + channel];
                    if (++position >= length)
                        position = start;
                }
            }, moved => position = moved < length ? moved : start + (moved - start) % (length - start));
        }
    }
}
