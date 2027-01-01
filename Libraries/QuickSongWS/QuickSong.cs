/*
 * ii's Stupid Menu  Libraries/QuickSongWS/QuickSong.cs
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
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using Valve.Newtonsoft.Json;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Modules.Manager;

namespace iiMenu.Libraries.QuickSongWS
{
    public static class QuickSong
    {
        public static bool Installed { get; private set; }
        private static Process server;
        private static ClientWebSocket socket;
        private static int port;
        private static bool querying;

        public static string Title { get; private set; } = "Unknown";
        public static string Artist { get; private set; } = "Unknown";
        public static Texture2D Icon { get; private set; } = new Texture2D(2, 2);
        public static bool Paused { get; set; } = true;

        public static float StartTime { get; private set; }
        public static float EndTime { get; private set; }
        public static float ElapsedTime { get; set; }

        public static bool ValidData { get; private set; }
        public static float SampledPosition { get; private set; }
        private static string lastThumbnail;

        public static bool Running => server != null && !server.HasExited;

        public static bool EnsureServer()
        {
            if (server != null && !server.HasExited)
                return true;

            if (!File.Exists($"{PluginInfo.BaseDirectory}/QuickSong.exe"))
                return false;

            StartServer();
            return server != null;
        }

        public static void EnsureInstalled(string moduleName)
        {
            Installed = File.Exists($"{PluginInfo.BaseDirectory}/QuickSong.exe");
            if (!Installed)
                Prompt("This mod requires the \"QuickSong\" library. Would you like to automatically download it? (17.8mb)", ("Yes", () => Coroutines.instance.StartCoroutine(Download())), ("No", () => { if (moduleName != null) Toggle(moduleName); }));
        }

        private static IEnumerator Download()
        {
            using UnityWebRequest request = UnityWebRequest.Get(PluginInfo.GitMaster[..PluginInfo.GitMaster.LastIndexOf('/')] + "/QuickSongWS/releases/download/latest/QuickSong.exe");
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                File.WriteAllBytes($"{PluginInfo.BaseDirectory}/QuickSong.exe", request.downloadHandler.data);
                Notifications.SendFormat("green", "SUCCESS", $"Successfully downloaded QuickSong to {PluginInfo.BaseDirectory}/QuickSong.exe.");
            }
            else
                Notifications.SendFormat("red", "ERROR", $"Could not download QuickSong: {(request.error.IsNullOrEmpty() ? "Unknown error" : request.error)}");

            Installed = File.Exists($"{PluginInfo.BaseDirectory}/QuickSong.exe");
        }

        // Picks a random port from the dynamic range that is free and not a round number.
        private static int FindPort()
        {
            System.Random random = new System.Random();
            for (int i = 0; i < 100; i++)
            {
                int port = random.Next(49152, 65536);
                if (port % 100 == 0)
                    continue;

                try
                {
                    TcpListener probe = new TcpListener(IPAddress.Loopback, port);
                    probe.Start();
                    probe.Stop();
                    return port;
                }
                catch (SocketException) { }
            }

            return 0;
        }

        public static void StartServer()
        {
            StopServer();

            port = FindPort();
            if (port == 0)
            {
                Logs.LogError("Could not find a free port for QuickSong");
                return;
            }

            try
            {
                server = Process.Start(new ProcessStartInfo
                {
                    FileName = $"{Files.GetGamePath()}/{PluginInfo.BaseDirectory}/QuickSong.exe",
                    Arguments = $"-server {port}",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                Files.CloseWithGame(server);
            }
            catch (Exception e)
            {
                Logs.LogError($"Could not start QuickSong: {e.Message}");
            }
        }

        public static void StopServer()
        {
            try { socket?.Dispose(); } catch (Exception swallowed) { Logs.Debug(swallowed); }
            socket = null;

            try
            {
                if (server != null && !server.HasExited)
                    server.Kill();
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            server = null;
        }

        private static async Task<string> Query(string option)
        {
            if (socket == null || socket.State != WebSocketState.Open)
            {
                socket?.Dispose();
                socket = new ClientWebSocket();
                await socket.ConnectAsync(new Uri($"ws://localhost:{port}/"), CancellationToken.None);
            }

            await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(option)), WebSocketMessageType.Text, true, CancellationToken.None);

            byte[] buffer = new byte[16384];
            using MemoryStream reply = new MemoryStream();
            WebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                reply.Write(buffer, 0, result.Count);
            } while (!result.EndOfMessage);

            return Encoding.UTF8.GetString(reply.ToArray());
        }

        public static async Task UpdateDataAsync()
        {
            if (querying)
                return;

            querying = true;

            try
            {
                string output = await Query("-all");

                // With no session the reply is a plain sentence instead of JSON
                Dictionary<string, object> data = output.StartsWith("{") ? JsonConvert.DeserializeObject<Dictionary<string, object>>(output) : null;

                // Nothing is changed until both are known, or lyrics see the song swap for a few frames every poll
                string vlc = data != null && (string)data["Status"] == "Playing" ? null : await Task.Run(VlcTitle);
                if (vlc != null)
                {
                    ApplyVlc(vlc);
                    return;
                }

                Paused = true;
                Title = "Unknown";
                Artist = "Unknown";

                StartTime = 0f;
                EndTime = 0f;
                ElapsedTime = 0f;

                if (data == null)
                    return;

                Title = (string)data["Title"];
                Artist = (string)data["Artist"];

                StartTime = Convert.ToSingle(data["StartTime"]);
                EndTime = Convert.ToSingle(data["EndTime"]);
                ElapsedTime = Convert.ToSingle(data["ElapsedTime"]);

                Paused = (string)data["Status"] != "Playing";
                SampledPosition = ElapsedTime - StartTime;
                ValidData = true;

                string thumbnail = (string)data["ThumbnailBase64"];
                if (thumbnail != lastThumbnail)
                {
                    Icon.LoadImage(Convert.FromBase64String(thumbnail));
                    lastThumbnail = thumbnail;
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
            finally
            {
                querying = false;
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowExW(IntPtr parent, IntPtr after, string className, string windowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowTextW(IntPtr window, StringBuilder text, int length);

        // VLC 3 does not report to Windows, but its window is titled after what it has open.
        // Process.MainWindowTitle always returns "null" on Unity's Mono, so the windows are walked here.
        private static string VlcTitle()
        {
            const string suffix = " - VLC media player";
            StringBuilder text = new StringBuilder(512);
            IntPtr window = IntPtr.Zero;
            while ((window = FindWindowExW(IntPtr.Zero, window, null, null)) != IntPtr.Zero)
            {
                text.Clear();
                GetWindowTextW(window, text, text.Capacity);
                string title = text.ToString();
                if (title.EndsWith(suffix))
                    return title[..^suffix.Length];
            }

            return null;
        }

        private static void ApplyVlc(string name)
        {
            string extension = Path.GetExtension(name).ToLowerInvariant();
            if (extension is ".mp3" || extension is ".flac" || extension is ".wav" || extension is ".ogg" || extension is ".m4a" || extension is ".opus" || extension is ".mp4" || extension is ".mkv" || extension is ".webm")
                name = name[..^extension.Length];

            int split = name.IndexOf(" - ", StringComparison.Ordinal);
            Artist = split < 0 ? "" : name[..split].Trim();
            Title = split < 0 ? name : name[(split + 3)..].Trim();

            // The title says nothing about position or pausing
            StartTime = EndTime = ElapsedTime = SampledPosition = 0f;
            Paused = false;
            ValidData = true;
        }

        public static IEnumerator UpdateDataCoroutine(float delay = 0f)
        {
            yield return new WaitForSeconds(delay);

            _ = UpdateDataAsync();
            yield return null;
        }
    }
}
