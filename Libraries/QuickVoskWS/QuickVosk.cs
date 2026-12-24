/*
 * ii's Stupid Menu  Libraries/QuickVoskWS/QuickVosk.cs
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
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace iiMenu.Libraries.QuickVoskWS
{
    public static class QuickVosk
    {
        private const string ProgramName = "QuickVosk.exe";
        public const int TargetSampleRate = 16000;

        private static readonly string ProgramPath = $"{PluginInfo.BaseDirectory}/{ProgramName}";

        public static bool ProgramExists => File.Exists(ProgramPath);

        private static Process server;
        private static ClientWebSocket socket;
        private static int port;
        private static float nextServerStart;
        private static readonly SemaphoreSlim transcribeLock = new SemaphoreSlim(1, 1);
        public static async Task<string> TranscribeFile(string path)
        {
            if (string.IsNullOrEmpty(path))
                return null;

            EnsureServer();

            await transcribeLock.WaitAsync().ConfigureAwait(false);

            try
            {
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    try
                    {
                        if (socket == null || socket.State != WebSocketState.Open)
                        {
                            socket?.Dispose();
                            socket = new ClientWebSocket();
                            await socket.ConnectAsync(new Uri($"ws://localhost:{port}/"), CancellationToken.None).ConfigureAwait(false);
                        }

                        await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(path)), WebSocketMessageType.Text, true, CancellationToken.None).ConfigureAwait(false);

                        byte[] buffer = new byte[4096];
                        using (MemoryStream reply = new MemoryStream())
                        {
                            WebSocketReceiveResult result;
                            do
                            {
                                result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None).ConfigureAwait(false);
                                reply.Write(buffer, 0, result.Count);
                            } while (!result.EndOfMessage);

                            return Encoding.UTF8.GetString(reply.ToArray());
                        }
                    }
                    catch (Exception swallowed)
                    {
                        Logs.Debug(swallowed);
                        socket?.Dispose();
                        socket = null;
                        await Task.Delay(400).ConfigureAwait(false);
                    }
                }

                return null;
            }
            finally
            {
                transcribeLock.Release();
            }
        }

        public static async Task<string> TranscribeAudio(float[] samples, int sampleRate)
        {
            if (samples == null || samples.Length == 0)
                return null;

            string path = null;

            try
            {
                float[] resampled = Resample(samples, sampleRate, TargetSampleRate);
                byte[] pcm = ToPcm16(resampled);

                path = Path.Combine(Path.GetTempPath(), $"iiMenu_Voice_{Guid.NewGuid():N}.wav");
                WriteWav(path, pcm, TargetSampleRate);

                string text = await TranscribeFile(path).ConfigureAwait(false);
                return CleanTranscript(text);
            }
            catch (Exception swallowed)
            {
                Logs.Debug(swallowed);
                return null;
            }
            finally
            {
                if (path != null)
                {
                    try { File.Delete(path); } catch (Exception swallowed) { Logs.Debug(swallowed); }
                }
            }
        }

        private static string CleanTranscript(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return null;

            // Whisper writes non-speech sounds as [BLANK_AUDIO], (wind blowing) or *coughs*.
            text = System.Text.RegularExpressions.Regex.Replace(text, @"\[[^\]]*\]|\([^)]*\)|\*[^*]*\*", "").Trim();
            if (text.Length < 2 || text == "File not found" || text == "Could not transcribe audio")
                return null;

            if (!char.IsUpper(text[0]))
                text = char.ToUpperInvariant(text[0]) + text.Substring(1);

            return text;
        }

        public static void EnsureServer()
        {
            if (!ProgramExists)
                return;

            if (Time.time > nextServerStart && (server == null || server.HasExited))
                StartServer();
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

        public static IEnumerator DownloadProgram()
        {
            using UnityWebRequest request = UnityWebRequest.Get(PluginInfo.GitMaster[..PluginInfo.GitMaster.LastIndexOf('/')] + "/QuickVoskWS/releases/download/latest/QuickVosk.exe");
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                File.WriteAllBytes(ProgramPath, request.downloadHandler.data);
                Notifications.SendFormat("green", "SUCCESS", $"Successfully downloaded QuickVosk to {ProgramPath}.");
            }
            else
                Notifications.SendFormat("red", "ERROR", $"Could not download QuickVosk: {(request.error.IsNullOrEmpty() ? "Unknown error" : request.error)}");
        }

        private static void StartServer()
        {
            StopServer();

            port = FindPort();
            if (port == 0)
            {
                Logs.LogError("Could not find a free port for QuickVosk");
                nextServerStart = Time.time + 5f;
                return;
            }

            nextServerStart = Time.time + 5f;

            try
            {
                server = Process.Start(new ProcessStartInfo
                {
                    FileName = $"{Files.GetGamePath()}/{PluginInfo.BaseDirectory}/{ProgramName}",
                    Arguments = $"-server {port}",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                Files.CloseWithGame(server);
            }
            catch (Exception e)
            {
                Logs.LogError($"Could not start QuickVosk: {e.Message}");
            }
        }

        private static int FindPort()
        {
            System.Random random = new System.Random();
            for (int i = 0; i < 100; i++)
            {
                int candidate = random.Next(49152, 65536);
                if (candidate % 100 == 0)
                    continue;

                try
                {
                    TcpListener probe = new TcpListener(IPAddress.Loopback, candidate);
                    probe.Start();
                    probe.Stop();
                    return candidate;
                }
                catch (SocketException) { }
            }

            return 0;
        }

        private static float[] Resample(float[] input, int from, int to)
        {
            if (input == null || input.Length == 0)
                return Array.Empty<float>();

            if (from == to)
                return input;

            int outputLength = Mathf.Max(1, Mathf.RoundToInt(input.Length * (float)to / from));
            float[] output = new float[outputLength];
            float step = (float)from / to;

            for (int i = 0; i < outputLength; i++)
            {
                float position = i * step;
                int a = (int)position;
                int b = Mathf.Min(a + 1, input.Length - 1);
                output[i] = Mathf.Lerp(input[a], input[b], position - a);
            }

            return output;
        }

        private static byte[] ToPcm16(float[] samples)
        {
            byte[] data = new byte[samples.Length * sizeof(short)];

            for (int i = 0; i < samples.Length; i++)
            {
                short sample = (short)(Mathf.Clamp(samples[i], -1f, 1f) * short.MaxValue);
                data[i * 2] = (byte)(sample & 0xff);
                data[i * 2 + 1] = (byte)((sample >> 8) & 0xff);
            }

            return data;
        }

        private static void WriteWav(string path, byte[] pcmData, int sampleRate)
        {
            using FileStream stream = new FileStream(path, FileMode.Create);
            using BinaryWriter writer = new BinaryWriter(stream);

            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + pcmData.Length);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));

            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);

            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(pcmData.Length);
            writer.Write(pcmData);
        }
    }
}
