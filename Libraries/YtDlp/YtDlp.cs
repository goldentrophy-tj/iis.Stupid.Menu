/*
 * ii's Stupid Menu  Libraries/YtDlp/YtDlp.cs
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
using static iiMenu.Libraries.Core.Assets;
using iiMenu.Libraries.Interface;
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace iiMenu.Libraries.YtDlp
{
    public static class YtDlp
    {
        private const string YtDlpUrl = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/";
        private const string FfmpegUrl = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";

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
            string ffmpeg = FfmpegPath;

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
                bool ready = false;
                yield return DownloadFfmpeg(ok => ready = ok);
                done(ready);
                yield break;
            }

            done(true);
        }

        /// <summary>Where ffmpeg is once it was downloaded.</summary>
        public static string FfmpegPath => Path.GetFullPath($"{PluginInfo.BaseDirectory}/Tools/ffmpeg.exe");

        public static IEnumerator DownloadFfmpeg(Action<bool> done)
        {
            string ffmpeg = FfmpegPath, dir = Path.GetDirectoryName(ffmpeg);
            if (!File.Exists(ffmpeg))
            {
                Directory.CreateDirectory(dir);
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

        // Saves the sound behind a link into the folder as an mp3. Everything yt-dlp prints goes into the log.
        public static IEnumerator Download(string link, string soundDir, StringBuilder log, Action<bool> done)
        {
            bool ready = false;
            yield return EnsureLinkTools(ok => ready = ok);
            if (!ready)
            {
                done(false);
                yield break;
            }

            string toolDir = Path.GetFullPath($"{PluginInfo.BaseDirectory}/Tools");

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

            done(true);
        }
    }
}
