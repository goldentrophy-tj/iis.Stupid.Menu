/*
 * ii's Stupid Menu  Modules/Categories/Sound/Soundboard.cs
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

using Photon.Voice.Unity;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Frontend.Classes;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Patches.Voice;
using System;
using System.Collections.Generic;
using System.Collections;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Valve.Newtonsoft.Json.Linq;
using static iiMenu.Core.Security;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Libraries.Audio.Sounds;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Libraries.Core.Assets;
using static iiMenu.Libraries.Core.Files;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

namespace iiMenu.Modules.Categories.Sound
{
    public static class Soundboard
    {
        #region Settings
        public static bool LegacySoundboard = false;
        public static bool LoopAudio = false;
        public static bool OverlapAudio = false;
        public static readonly Dictionary<string, Module[]> CachedButtons = new Dictionary<string, Module[]>();

        public static bool disableLocalSoundboard;
        #endregion

        public static int BindMode;
        private static bool lastBindPressed;
        public static readonly string[] BindModeNames = {
            "None", "A", "B", "X", "Y", "Left Grip", "Right Grip",
            "Left Trigger", "Right Trigger", "Left Joystick", "Right Joystick"
        };
        public static void LoadSoundboard(bool openCategory = true)
        {
            string key = Audio.Subdirectory ?? "";

            if (Soundboard.CachedButtons.TryGetValue(key, out Module[] buttons))
            {
                Manager.modules["Soundboard"] = buttons;

                if (openCategory)
                    Manager.CurrentCategoryName = "Soundboard";

                return;
            }

            string path = Path.Combine(PluginInfo.BaseDirectory, "Sounds", Audio.Subdirectory.TrimStart('/'));

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            List<Module> soundButtons = new List<Module>();

            if (Audio.Subdirectory != "")
            {
                soundButtons.Add(new Module
                {
                    name = "Exit Audio.Subdirectory",
                    displayName = "Exit " + Audio.Subdirectory.Split("/")[^1],
                    method = () =>
                    {
                        Audio.Subdirectory = RemoveLastDirectory(Audio.Subdirectory);
                        LoadSoundboard();
                    },
                    isTogglable = false,
                    toolTip = "Returns you back to the last folder."
                });
            }
            else
            {
                soundButtons.Add(new Module
                {
                    name = "Exit Soundboard",
                    method = () => Manager.CurrentCategoryName = "Sound Mods",
                    isTogglable = false,
                    toolTip = "Returns you back to the sound mods."
                });
            }

            string[] folders = Directory.GetDirectories(path);
            string[] files = Directory.GetFiles(path);

            soundButtons.AddRange(
                from folder in folders
                let relativePath = Path.GetRelativePath(path, folder)
                select new Module
                {
                    name = "SoundboardFolder" + relativePath.Hash(),
                    displayName = $"<sprite name=\"Folder\">  {relativePath}  ",
                    method = () => OpenFolder(relativePath),
                    isTogglable = false,
                    toolTip = "Opens the " + relativePath + " folder."
                });

            if (!VoiceRecorder.enabled)
                Notifications.SendFormat("red", "WARNING", $"You are using the legacy microphone system. Modern soundboard features will not be implemented.");

            foreach (string file in files)
            {
                string fileName = Path.GetRelativePath(path, file);
                string soundName = RemoveFileExtension(fileName).Replace("_", " ");
                string soundPath = Path.GetRelativePath(PluginInfo.BaseDirectory, file).Replace("\\", "/");

                string soundKey = "SoundboardSound" + soundName.Hash();

                if (!VoiceRecorder.enabled || Soundboard.LegacySoundboard)
                {
                    if (BindMode > 0)
                    {
                        soundButtons.Add(new Module
                        {
                            name = soundKey,
                            displayName = soundName,
                            method = () => PrepareBindAudio(soundPath),
                            disableMethod = Audio.StopAllSounds,
                            toolTip = $"Plays {soundName} through your microphone."
                        });
                    }
                    else
                    {
                        if (Soundboard.LoopAudio)
                        {
                            soundButtons.Add(new Module
                            {
                                name = soundKey,
                                displayName = soundName,
                                enableMethod = () => Fun.PlayAudio(soundPath),
                                disableMethod = Audio.StopAllSounds,
                                toolTip = $"Plays {soundName} through your microphone."
                            });
                        }
                        else
                        {
                            soundButtons.Add(new Module
                            {
                                name = soundKey,
                                displayName = soundName,
                                method = () => Fun.PlayAudio(soundPath),
                                isTogglable = false,
                                toolTip = $"Plays {soundName} through your microphone."
                            });
                        }
                    }
                }
                else if (VoiceRecorder.enabled && BindMode > 0)
                {
                    // Armed sounds listen for the bind every frame, so they play with the menu closed
                    soundButtons.Add(new Module
                    {
                        name = soundKey,
                        displayName = soundName,
                        method = () => PrepareModernBindAudio(soundPath, soundName.Hash()),
                        disableMethod = () => StopSoundboardSound(soundName.Hash()),
                        toolTip = $"Arms {soundName}. Press your sound binding to play it, even with the menu closed."
                    });
                }
                else if (VoiceRecorder.enabled)
                {
                    Module buttonInfo = null;
                    buttonInfo = new Module
                    {
                        name = soundKey,
                        displayName = soundName,
                        toolTip = $"Allows you to view {soundName}'s properties.",
                        method = () => LoadSoundProperties(soundName, soundPath, soundName.Hash()),
                        isTogglable = false
                    };

                    soundButtons.Add(buttonInfo);
                }
            }

            soundButtons.Add(new Module
            {
                name = "Stop All Sounds",
                method = Audio.StopAllSounds,
                isTogglable = false,
                toolTip = "Stops all currently playing sounds."
            });

            soundButtons.Add(new Module
            {
                name = "Open Sound Folder",
                aliases = new[] { "Open Soundboard Folder" },
                method = OpenSoundFolder,
                isTogglable = false,
                toolTip = "Opens a folder containing all of your sounds."
            });

            soundButtons.Add(new Module
            {
                name = "Reload Sounds",
                method = () =>
                {
                    Soundboard.CachedButtons.Clear();
                    LoadSoundboard();
                },
                isTogglable = false,
                toolTip = "Reloads all of your sounds."
            });

            soundButtons.Add(new Module
            {
                name = "Get More Sounds",
                method = () => LoadSoundLibrary(),
                isTogglable = false,
                toolTip = "Opens a public audio library, where you can download your own sounds."
            });

            soundButtons.Add(new Module
            {
                name = "Download Sound From Link",
                method = DownloadSoundFromLink,
                isTogglable = false,
                toolTip = "Downloads the audio of a YouTube, SoundCloud or other link into your sound folder. The tools it needs are downloaded the first time you use it."
            });

            soundButtons.Add(ButtonHelper.CreateNumeric("Change Soundboard Volume", 0, 100, Mathf.RoundToInt(Fun.soundboardVolumeIndex / 0.05f), Fun.ApplySoundboardVolume, v => (v * 0.05f).ToString(), "Changes the volume of your sounds.", overlapText: "Change Default Soundboard Volume"));
            soundButtons.Add(ButtonHelper.CreateNumeric("Change Soundboard Speed", 0, 100, Mathf.RoundToInt(Fun.soundboardSpeedIndex / 0.05f), Fun.ApplySoundboardSpeed, v => (v * 0.05f).ToString(), "Changes the speed of your sounds.", overlapText: "Change Default Soundboard Speed"));

            Soundboard.CachedButtons[key] = soundButtons.ToArray();
            Manager.modules["Soundboard"] = Soundboard.CachedButtons[key];

            if (openCategory)
                Manager.CurrentCategoryName = "Soundboard";
        }
        public static void OpenFolder(string folder)
        {
            Audio.Subdirectory = string.IsNullOrEmpty(Audio.Subdirectory) ? "/" + folder : Audio.Subdirectory.TrimEnd('/') + "/" + folder;

            LoadSoundboard();
        }
        public static void LoadSoundLibrary()
        {
            List<Module> soundbuttons = new List<Module>
            {
                new Module { name = "Exit Sound Library", method = () => LoadSoundboard(), isTogglable = false, toolTip = "Returns you back to the soundboard." },
                new Module { name = "MyInstants Browser", method = () => LoadMyInstants(), isTogglable = false, toolTip = "Browses and searches MyInstants for sounds to download." }
            };

            void Show()
            {
                Manager.modules["Sound Library"] = soundbuttons.ToArray();
                Manager.CurrentCategoryName = "Sound Library";
            }

            GetHttp($"{PluginInfo.ServerResourcePath}/Audio/Mods/Fun/Soundboard/SoundLibrary.json", json =>
            {
                JArray library = JArray.Parse(json);
                int index = 0;
                foreach (JToken audio in library.OrderBy(a => (string)a["name"], StringComparer.OrdinalIgnoreCase))
                {
                    index++;
                    string title = (string)audio["name"], file = (string)audio["file"];
                    soundbuttons.Add(new Module { name = "SoundboardDownload" + index, displayName = title, method = () => DownloadSound(title, $"{PluginInfo.ServerResourcePath}/Audio/Mods/Fun/Soundboard/Sounds/{file}"), isTogglable = false, toolTip = "Downloads " + title + " to your sound library." });
                }

                Show();
            }, ex =>
            {
                Notifications.SendFormat("red", "ERROR", "Failed to load the sound library: " + ex.Message);
                Show();
            });
        }

        public static int libraryPage = 1;
        public static void LoadMyInstants(int page = 1)
        {
            libraryPage = page;

            List<Module> soundbuttons = new List<Module>
            {
                new Module { name = "Exit MyInstants", method = () => LoadSoundLibrary(), isTogglable = false, toolTip = "Returns you back to the sound library." },
                new Module
                {
                    name = "Search Sound Library",
                    displayName = string.IsNullOrEmpty(Audio.librarySearchQuery) ? "Search" : $"Search: {Audio.librarySearchQuery}",
                    method = () => Prompt("Search for a sound on MyInstants.", true, ("Ok", () =>
                    {
                        Audio.librarySearchQuery = keyboardInput;
                        LoadMyInstants();
                    })),
                    isTogglable = false,
                    toolTip = "Searches MyInstants for a sound to download."
                }
            };

            void Show()
            {
                Manager.modules["Sound Library"] = soundbuttons.ToArray();
                Manager.CurrentCategoryName = "Sound Library";
            }

            string endpoint = string.IsNullOrEmpty(Audio.librarySearchQuery) ? "trending" : "search";
            string url = $"https://myinstants-api.page.gd/{endpoint}?page={page}" + (string.IsNullOrEmpty(Audio.librarySearchQuery) ? "" : $"&q={Uri.EscapeDataString(Audio.librarySearchQuery)}");

            GetHttp(url, body =>
            {
                JObject json = JObject.Parse(body);
                if ((int)json["status"] != 200)
                    throw new Exception(json["message"]?.ToString() ?? "Unknown error");

                int index = 0;
                foreach (JObject sound in json["data"].Cast<JObject>())
                {
                    index++;
                    string title = sound["title"].ToString();
                    string mp3 = sound["mp3"].ToString();
                    soundbuttons.Add(new Module { name = "SoundboardDownload" + index, displayName = title, method = () => DownloadSound(title, mp3), isTogglable = false, toolTip = "Downloads " + title + " to your sound library." });
                }

                if (page > 1)
                    soundbuttons.Add(new Module { name = "Previous Sound Library Page", method = () => LoadMyInstants(page - 1), isTogglable = false, toolTip = "Loads the previous page of sounds." });

                if ((bool?)json["has_next"] == true)
                    soundbuttons.Add(new Module { name = "Next Sound Library Page", method = () => LoadMyInstants(page + 1), isTogglable = false, toolTip = "Loads the next page of sounds." });

                Show();
            }, ex =>
            {
                Notifications.SendFormat("red", "ERROR", "Failed to load the sound library: " + ex.Message);
                Show();
            });
        }
        public static void LoadSoundProperties(string soundName, string soundPath, string hash)
        {
            Module playButton = null;
            Module pauseButton = null;
            Module durationButton = null;
            Module volumeButton = null;
            Module speedButton = null;

            float skipAmount = 1f;
            Module skipAmountButton = null;
            Module skipButton = null;

            bool isActive = Audio.activeSounds.ContainsKey(hash);
            string hashedName = soundName.Hash();

            void Play()
            {
                if (Soundboard.OverlapAudio)
                {
                    Fun.PlayAudio(soundPath);
                    playButton.SetEnabled(false);
                    return;
                }

                if (!Audio.activeSounds.ContainsKey(hash))
                {
                    playButton.displayName = "Stop";
                    PlaySoundboardSound(soundPath, hash, Soundboard.LoopAudio, BindMode > 0);

                    System.Collections.IEnumerator Reload()
                    {
                        while (!Audio.activeSounds.ContainsKey(hash))
                            yield return null;

                        LoadSoundProperties(soundName, soundPath, hash);
                        ReloadMenu();
                    }

                    Coroutines.instance.StartCoroutine(Reload());
                }
            }

            void Stop()
            {
                if (Audio.activeSounds.ContainsKey(hash))
                {
                    playButton.displayName = "Play";
                    StopSoundboardSound(hash);
                    LoadSoundProperties(soundName, soundPath, hash);
                    ReloadMenu();
                }
            }

            string FormatDuration(double totalSeconds)
            {
                if (totalSeconds < 0) totalSeconds = 0;

                int days = (int)(totalSeconds / 86400);
                int hours = (int)((totalSeconds % 86400) / 3600);
                int minutes = (int)((totalSeconds % 3600) / 60);
                int seconds = (int)(totalSeconds % 60);

                List<string> parts = new List<string>();

                if (days > 0) parts.Add($"{days} day{(days == 1 ? "" : "s")}");
                if (hours > 0) parts.Add($"{hours} hour{(hours == 1 ? "" : "s")}");
                if (minutes > 0) parts.Add($"{minutes} minute{(minutes == 1 ? "" : "s")}");
                if (seconds > 0 || parts.Count == 0) parts.Add($"{seconds} second{(seconds == 1 ? "" : "s")}");

                return string.Join(" ", parts);
            }

            playButton = new Module
            {
                name = $"Play or Pause SoundboardSound {hashedName}",
                toolTip = $"Plays or pauses the sound {soundName}.",
                displayName = isActive ? "Stop" : "Play",
                enableMethod = Play,
                disableMethod = Stop,
                enabled = isActive
            };

            durationButton = new Module
            {
                label = true,
                name = $"SoundboardSound {hashedName}'s Duration",
                displayName = $"Duration: Loading..",
                method = () =>
                {
                    try
                    {
                        durationButton.displayName = Audio.activeSounds.TryGetValue(hash, out var s) && s.Clip != null
                            ? $"Duration: {FormatDuration(s.Clip.CurrentTime)}"
                            : "Duration: N/A";
                    }
                    catch (Exception swallowed) { Logs.Debug(swallowed); }
                }
            };

            var list = new List<Module>
            {
                new Module
                {
                    name = $"Exit {soundName}'s Properties",
                    method = () => LoadSoundboard(),
                    isTogglable = false,
                    toolTip = "Returns you back to the soundboard."
                },
                playButton
            };

            if (Audio.activeSounds.TryGetValue(hash, out var sound) && sound.Clip != null)
            {
                pauseButton = new Module
                {
                    name = $"Pause SoundboardSound {hashedName}",
                    displayName = "Pause",
                    enableMethod = () =>
                    {
                        sound.Clip.Pause();
                        pauseButton.displayName = "Resume";
                    },
                    disableMethod = () =>
                    {
                        sound.Clip.Resume();
                        pauseButton.displayName = "Pause";
                    },
                    toolTip = $"Pauses or resumes the sound."
                };
                list.Add(pauseButton);
                list.Add(new Module
                {
                    name = $"Loop SoundboardSound {hashedName}",
                    displayName = "Loop",
                    enableMethod = () => sound.Clip.Looping = true,
                    disableMethod = () => sound.Clip.Looping = false,
                    toolTip = "Makes the song loop when it ends."
                });

                skipButton = new Module
                {
                    name = $"Skip SoundboardSound {hashedName}",
                    displayName = $"Skip {Strings.Bracket("green", $"{skipAmount:0.0}s")}",
                    enableMethod = () => sound.Clip.CurrentTime = Mathf.Clamp(sound.Clip.CurrentTime + skipAmount, 0, sound.Clip.Length),
                    disableMethod = () => sound.Clip.CurrentTime = Mathf.Clamp(sound.Clip.CurrentTime - skipAmount, 0, sound.Clip.Length),
                    incremental = true,
                    isTogglable = false,
                    toolTip = "Skips forward or backward in the sound by the skip amount."
                };

                list.Add(skipButton);
                list.Add(durationButton);
                list.Add(new Module
                {
                    label = true,
                    name = $"SoundboardSound {hashedName}'s Length",
                    displayName = $"Length: {FormatDuration(sound.Clip.Length)}"
                });

                volumeButton = ButtonHelper.CreateNumeric(
                    $"Change SoundboardSound {hashedName}'s Volume",
                    min: 0,
                    max: 200,
                    defaultValue: Mathf.RoundToInt(Mathf.Clamp(sound.Clip.Volume, 0, 10) / 0.05f),
                    apply: v => sound.Clip.Volume = v * 0.05f,
                    display: v => (v * 0.05f).ToString("F2"),
                    toolTip: "Changes the volume of the sound. Higher volumes will make the sound louder, while lower volumes will make it quieter.",
                    overlapText: "Change Volume");

                speedButton = ButtonHelper.CreateNumeric(
                    $"Change SoundboardSound {hashedName}'s Speed",
                    min: 0,
                    max: 100,
                    defaultValue: Mathf.RoundToInt(Mathf.Clamp(sound.Clip.Speed, 0, 5) / 0.05f),
                    apply: v => sound.Clip.Speed = v * 0.05f,
                    display: v => (v * 0.05f).ToString("F2"),
                    toolTip: "Changes the speed of the sound. Higher speeds will make the pitch higher, while lower speeds will make it lower.",
                    overlapText: "Change Speed");

                skipAmountButton = ButtonHelper.CreateNumeric(
                    $"Change Skip Amount SoundboardSound {hashedName}",
                    min: 0,
                    max: 60,
                    defaultValue: Mathf.RoundToInt(skipAmount / 0.5f),
                    apply: v =>
                    {
                        skipAmount = v * 0.5f;
                        skipButton.displayName = $"Skip Amount {Strings.Bracket("green", $"{skipAmount:0.0}s")}";
                    },
                    display: v => $"{v * 0.5f:0.0}s",
                    persist: false,
                    toolTip: "Changes how much time is skipped when you press the skip button.",
                    overlapText: "Skip Amount");

                list.Add(skipAmountButton);
                list.Add(volumeButton);
                list.Add(speedButton);
            }

            Manager.modules["Sound Properties"] = list.ToArray();
            Manager.CurrentCategoryName = "Sound Properties";
        }
        public static void DownloadSound(string name, string url)
        {
            if (name.Contains(".."))
                name = name.Replace("..", "");

            if (name.Contains(":"))
                return;

            string filename = Path.Combine("Sounds", Audio.Subdirectory.TrimStart('/'), $"{name}.{GetFileExtension(url)}");
            if (File.Exists($"{PluginInfo.BaseDirectory}/{filename}"))
                File.Delete($"{PluginInfo.BaseDirectory}/{filename}");

            audioFilePool.Remove(name);

            LoadSoundFromURL(url, filename, clip =>
            {
                if (clip == null)
                    return;

                Soundboard.CachedButtons.Remove(Audio.Subdirectory ?? "");
                if (Manager.CurrentCategoryName == "Soundboard")
                    LoadSoundboard();

                if (clip.length < 20f)
                    Play2DAudio(clip);
            });

            Notifications.SendFormat("green", "SUCCESS", "Successfully downloaded " + name + " to the soundboard.");
        }
        #region Download From Link
        private static bool linkBusy;
        private const string YtDlpUrl = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/";
        private const string FfmpegUrl = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";

        public static void DownloadSoundFromLink()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer)
            {
                Notifications.SendFormat("red", "ERROR", "Downloading from a link only works on Windows.");
                return;
            }

            if (linkBusy)
            {
                Notifications.SendFormat("red", "ERROR", "A link download is already running.");
                return;
            }

            Prompt("Type a link to a video or sound. Leave it empty to use the link in your clipboard.", true, ("Download", () =>
            {
                string link = string.IsNullOrWhiteSpace(keyboardInput) ? GUIUtility.systemCopyBuffer : keyboardInput;
                if (!Uri.TryCreate(link?.Trim(), UriKind.Absolute, out Uri uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                {
                    Notifications.SendFormat("red", "ERROR", "That is not a valid link.");
                    return;
                }

                Coroutines.instance.StartCoroutine(DownloadFromLink(uri.AbsoluteUri));
            }));
        }

        private static IEnumerator FetchText(string url, Action<string> done)
        {
            using UnityWebRequest request = UnityWebRequest.Get(url);
            request.timeout = 30;
            yield return request.SendWebRequest();
            done(request.result == UnityWebRequest.Result.Success ? request.downloadHandler.text : null);
        }

        private static bool HashMatches(string file, string expected)
        {
            using SHA256 sha = SHA256.Create();
            using FileStream stream = File.OpenRead(file);
            return string.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""), expected, StringComparison.OrdinalIgnoreCase);
        }

        // Both tools are checked against the checksum their publisher lists before they are ever run
        private static IEnumerator EnsureLinkTools(Action<bool> done)
        {
            string dir = Path.GetFullPath($"{PluginInfo.BaseDirectory}/Tools");
            string ytdlp = Path.Combine(dir, "yt-dlp.exe");
            string ffmpeg = Path.Combine(dir, "ffmpeg.exe");

            if (File.Exists(ytdlp) && File.Exists(ffmpeg))
            {
                done(true);
                yield break;
            }

            Directory.CreateDirectory(dir);
            Notifications.SendFormat("green", "INFO", "Downloading the tools for link downloads. This only happens once and can take a few minutes.");

            if (!File.Exists(ytdlp))
            {
                string sums = null;
                yield return FetchText(YtDlpUrl + "SHA2-256SUMS", text => sums = text);
                string expected = sums?.Split('\n').Select(line => line.Trim()).FirstOrDefault(line => line.EndsWith("  yt-dlp.exe"))?.Split(' ')[0];

                string temp = ytdlp + ".dl";
                if (expected != null)
                    yield return DownloadToFile(YtDlpUrl + "yt-dlp.exe", temp, "yt-dlp.exe", 600);

                if (expected == null || !File.Exists(temp) || !HashMatches(temp, expected))
                {
                    if (File.Exists(temp))
                        File.Delete(temp);

                    Notifications.SendFormat("red", "ERROR", "Could not download yt-dlp.");
                    done(false);
                    yield break;
                }

                File.Move(temp, ytdlp);
            }

            if (!File.Exists(ffmpeg))
            {
                string expected = null;
                yield return FetchText(FfmpegUrl + ".sha256", text => expected = text?.Trim().Split(' ')[0]);

                string zipPath = Path.Combine(dir, "ffmpeg.zip");
                if (!string.IsNullOrEmpty(expected))
                    yield return DownloadToFile(FfmpegUrl, zipPath, "ffmpeg.zip", 900);

                bool ok = false;
                try
                {
                    if (File.Exists(zipPath) && HashMatches(zipPath, expected))
                    {
                        using ZipArchive zip = ZipFile.OpenRead(zipPath);
                        ZipArchiveEntry entry = zip.Entries.FirstOrDefault(e => e.FullName.EndsWith("/bin/ffmpeg.exe"));
                        if (entry != null)
                        {
                            string temp = ffmpeg + ".tmp";
                            using (Stream input = entry.Open())
                            using (FileStream output = File.Create(temp))
                                input.CopyTo(output);

                            File.Move(temp, ffmpeg);
                            ok = true;
                        }
                    }
                }
                catch (Exception e)
                {
                    Logs.LogError("Could not unpack ffmpeg: " + e.Message);
                }

                if (File.Exists(zipPath))
                    File.Delete(zipPath);

                if (!ok)
                {
                    Notifications.SendFormat("red", "ERROR", "Could not download ffmpeg.");
                    done(false);
                    yield break;
                }
            }

            done(true);
        }

        private static IEnumerator DownloadFromLink(string link)
        {
            linkBusy = true;

            bool ready = false;
            yield return EnsureLinkTools(ok => ready = ok);
            if (!ready)
            {
                linkBusy = false;
                yield break;
            }

            string toolDir = Path.GetFullPath($"{PluginInfo.BaseDirectory}/Tools");
            string soundDir = Path.GetFullPath(Path.Combine(PluginInfo.BaseDirectory, "Sounds", (Audio.Subdirectory ?? "").TrimStart('/')));
            Directory.CreateDirectory(soundDir);

            StringBuilder log = new StringBuilder();
            DateTime started = DateTime.UtcNow.AddSeconds(-2);

            using Process process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = Path.Combine(toolDir, "yt-dlp.exe"),
                    Arguments = $"--no-config --no-playlist --no-progress --windows-filenames --max-filesize 100M --match-filter \"duration<=900\" --ffmpeg-location \"{toolDir}\" -x --audio-format mp3 -o \"{soundDir}\\%(title).80B.%(ext)s\" -- \"{link}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };

            void Collect(object sender, System.Diagnostics.DataReceivedEventArgs e)
            {
                if (e.Data == null) return;
                lock (log) log.AppendLine(e.Data);
            }

            process.OutputDataReceived += Collect;
            process.ErrorDataReceived += Collect;

            bool launched = false;
            try
            {
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                launched = true;
            }
            catch (Exception e)
            {
                Logs.LogError("Could not start yt-dlp: " + e.Message);
            }

            if (launched)
            {
                Notifications.SendFormat("green", "INFO", "Downloading the sound...");

                float startTime = Time.realtimeSinceStartup;
                while (!process.HasExited)
                {
                    if (Time.realtimeSinceStartup - startTime > 300f)
                    {
                        try { process.Kill(); } catch { }
                        break;
                    }
                    yield return null;
                }

                process.WaitForExit(2000);
            }

            string[] saved = Directory.GetFiles(soundDir, "*.mp3").Where(file => File.GetLastWriteTimeUtc(file) >= started).ToArray();
            linkBusy = false;

            if (saved.Length > 0)
            {
                Soundboard.CachedButtons.Remove(Audio.Subdirectory ?? "");
                if (Manager.CurrentCategoryName == "Soundboard")
                    LoadSoundboard();

                Notifications.SendFormat("green", "SUCCESS", "Downloaded " + Path.GetFileNameWithoutExtension(saved[0]) + " to the soundboard.");
                yield break;
            }

            string error;
            lock (log)
                error = log.ToString().Split('\n').Select(line => line.Trim()).LastOrDefault(line => line.StartsWith("ERROR:"));

            Logs.LogWarning("Link download failed: " + log);
            Notifications.SendFormat("red", "ERROR", error ?? "Nothing new was downloaded. It may already be in your library, or the video is over 15 minutes long.");
        }
        #endregion
        public static void PlaySoundboardSound(object file, string hash, bool loopAudio, bool bind)
        {
            bool[] bindings = {
                rightPrimary,
                rightSecondary,
                leftPrimary,
                leftSecondary,
                leftGrab,
                rightGrab,
                leftTrigger > 0.5f,
                rightTrigger > 0.5f,
                leftJoystickClick,
                rightJoystickClick
            };

            bool shouldPlay = true;
            if (bind && BindMode > 0)
            {
                bool bindPressed = bindings[BindMode - 1];
                shouldPlay = bindPressed && !lastBindPressed;
                lastBindPressed = bindPressed;
            }

            if (!shouldPlay)
                return;

            void Play(AudioClip clip)
            {
                if (clip == null)
                    return;

                if (!Audio.activeSounds.ContainsKey(hash))
                {
                    if (VoiceRecorder.enabled && Networking.InRoom)
                    {
                        var id = Voices.Get().AudioClip(clip, false);
                        Audio.activeSounds[hash] = new Audio.SoundData { Clip = id, AudioClip = clip };
                    }
                }

                var clips = Voices.Get().AudioClips;
                var keys = Audio.activeSounds.Keys.ToList();
            }

            if (file is string filePath)
                LoadSoundFromFile(filePath, Play);
            else if (file is AudioClip audioClip)
                Play(audioClip);
        }
        public static void StopSoundboardSound(string hash)
        {
            if (Audio.activeSounds.Any())
            {
                if (Audio.activeSounds.ContainsKey(hash))
                {
                    if (VoiceRecorder.enabled)
                        Voices.Get().StopAudioClip(Audio.activeSounds[hash].Clip);
                    Audio.activeSounds.Remove(hash);
                }
            }
        }
        private static readonly Dictionary<string, bool> bindHeld = new Dictionary<string, bool>();

        private static bool BindPressed() => BindMode > 0 && (new[] {
            rightPrimary, rightSecondary, leftPrimary, leftSecondary, leftGrab, rightGrab,
            leftTrigger > 0.5f, rightTrigger > 0.5f, leftJoystickClick, rightJoystickClick
        })[BindMode - 1];

        // Runs every frame while the sound is armed. Each sound tracks its own press so several can share one binding.
        public static void PrepareModernBindAudio(string file, string hash)
        {
            bool pressed = BindPressed();
            bindHeld.TryGetValue(hash, out bool wasPressed);
            bindHeld[hash] = pressed;

            if (!pressed || wasPressed)
                return;

            // A clip that already ended is still listed as active until it is stopped, so clear it before deciding
            if (Audio.activeSounds.TryGetValue(hash, out Audio.SoundData data) && data.Clip != null && !data.Clip.Looping && data.Clip.CurrentTime >= data.Clip.Length)
                StopSoundboardSound(hash);

            if (OverlapAudio)
                Fun.PlayAudio(file);
            else if (Audio.activeSounds.ContainsKey(hash))
                StopSoundboardSound(hash);
            else
                PlaySoundboardSound(file, hash, LoopAudio, false);
        }

        public static void PrepareBindAudio(string file)
        {
            bool[] bindings = {
                rightPrimary,
                rightSecondary,
                leftPrimary,
                leftSecondary,
                leftGrab,
                rightGrab,
                leftTrigger > 0.5f,
                rightTrigger > 0.5f,
                leftJoystickClick,
                rightJoystickClick
            };

            bool bindPressed = bindings[BindMode - 1];
            if (bindPressed && !lastBindPressed)
            {
                if (ManagerRegistry.NetworkSystem.VoiceConnection.PrimaryRecorder.SourceType == Recorder.InputSourceType.AudioClip)
                    Microphone.FixMicrophone();
                else
                    Fun.PlayAudio(file);
            }
            lastBindPressed = bindPressed;
        }
        public static void OpenSoundFolder()
        {
            string filePath = GetGamePath() + $"/{PluginInfo.BaseDirectory}/Sounds";
            Files.Start(filePath);
        }
        public static void ApplySoundBindings(int index)
        {
            BindMode = index;
            CachedButtons.Clear(); // the sound buttons are built differently per binding mode
        }
    }
}
