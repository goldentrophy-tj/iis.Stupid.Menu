/*
 * ii's Stupid Menu  Libraries/Networking/ObsRemote.cs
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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Valve.Newtonsoft.Json;
using Valve.Newtonsoft.Json.Linq;

namespace iiMenu.Libraries.Networking
{
    /// <summary>Controls OBS on this computer through the WebSocket server that is built into OBS 28 and newer.</summary>
    public static class ObsRemote
    {
        public enum Link { Off, Connecting, NoAnswer, ServerOff, WrongPassword, Ready }

        public class AudioInput
        {
            public string name;
            public bool muted;
            public float volume;
            public volatile float[] peaks = Array.Empty<float>();
        }

        public const float SilentDb = -100f;
        private const float SliderBottomDb = -60f;
        private const int NormalEvents = 4 | 8 | 64;
        private const int MeterEvents = 1 << 16;
        private const int AuthenticationFailed = 4009;

        public static volatile Link State;
        public static volatile bool Recording, Paused, Streaming;
        public static volatile string Scene = "";
        public static volatile string Message = "";

        /// <summary>Goes up when something other than the timers and the audio levels changed.</summary>
        public static int Version => version;

        private static int version;
        private static long recordTime, streamTime, recordRead, streamRead, messageTime;
        private static bool meters;
        private static CancellationTokenSource cts;
        private static ClientWebSocket socket;
        private static volatile AudioInput[] inputs = Array.Empty<AudioInput>();
        private static volatile string[] scenes = Array.Empty<string>();
        private static volatile string[] mainInputs = Array.Empty<string>();
        private static BlockingCollection<string> outgoing;

        public static AudioInput[] Inputs => inputs;
        public static bool Running => cts != null;
        public static TimeSpan RecordTime => Elapsed(recordTime, recordRead, Recording && !Paused);
        public static TimeSpan StreamTime => Elapsed(streamTime, streamRead, Streaming);
        public static bool MessageShown => Message.Length > 0 && Now - Interlocked.Read(ref messageTime) < 4000;

        private static long Now => Environment.TickCount & int.MaxValue;

        private static TimeSpan Elapsed(long time, long read, bool moving) =>
            TimeSpan.FromMilliseconds(time + (moving ? Math.Max(0, Now - read) : 0));

        public static void Start()
        {
            if (cts != null)
                return;

            State = Link.Connecting;
            cts = new CancellationTokenSource();
            CancellationToken token = cts.Token;
            Task.Run(() => ConnectLoop(token));
        }

        public static void Stop()
        {
            try { cts?.Cancel(); } catch { }
            try { socket?.Abort(); } catch { }
            cts = null;
            Forget(Link.Off);
        }

        /// <summary>The audio levels come in 20 times a second, so they are only asked for while they are on screen.</summary>
        public static void ShowMeters(bool on)
        {
            if (meters == on)
                return;

            meters = on;
            if (State == Link.Ready)
                Send(3, new JObject { ["eventSubscriptions"] = Subscriptions });
        }

        public static void ToggleRecord() => Request(Recording ? "StopRecord" : "StartRecord");
        public static void TogglePause() => Request("ToggleRecordPause");
        public static void ToggleStream() => Request(Streaming ? "StopStream" : "StartStream");
        public static void SaveReplay() => Request("SaveReplayBuffer");
        public static void ToggleMute(AudioInput input) => Request("SetInputMute", new JObject { ["inputName"] = input.name, ["inputMuted"] = !input.muted });

        public static void ChangeVolume(AudioInput input, float step)
        {
            float volume = input.volume + step;
            if (volume < SliderBottomDb)
                volume = step > 0f ? SliderBottomDb : SilentDb;
            volume = Math.Min(volume, Math.Max(0f, input.volume));

            input.volume = volume;
            Request("SetInputVolume", new JObject { ["inputName"] = input.name, ["inputVolumeDb"] = volume });
        }

        public static void ChangeScene(int step)
        {
            string[] list = scenes;
            if (list.Length == 0)
                return;

            int index = (Array.IndexOf(list, Scene) + step + list.Length) % list.Length;
            Request("SetCurrentProgramScene", new JObject { ["sceneName"] = list[index] });
        }

        private static int Subscriptions => NormalEvents | (meters ? MeterEvents : 0);

        private static void Changed() => Interlocked.Increment(ref version);

        private static void Forget(Link state)
        {
            State = state;
            Recording = Paused = Streaming = false;
            Scene = "";
            inputs = Array.Empty<AudioInput>();
            scenes = Array.Empty<string>();
            Changed();
        }

        private static void Show(string message)
        {
            Interlocked.Exchange(ref messageTime, Now);
            Message = message;
        }

        // OBS keeps the port and password of its server in this file
        private static JObject ReadSettings()
        {
            try
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "obs-studio", "plugin_config", "obs-websocket", "config.json");
                return File.Exists(path) ? JObject.Parse(File.ReadAllText(path)) : new JObject();
            }
            catch (Exception) { return new JObject(); }
        }

        private static async Task ConnectLoop(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                Link result = Link.NoAnswer;
                JObject settings = ReadSettings();
                ClientWebSocket ws = new ClientWebSocket();
                socket = ws;
                try
                {
                    await ws.ConnectAsync(new Uri($"ws://127.0.0.1:{settings.Value<int?>("server_port") ?? 4455}/"), token);
                    await Receive(ws, settings.Value<string>("server_password") ?? "", token);
                    if ((int?)ws.CloseStatus == AuthenticationFailed)
                        result = Link.WrongPassword;
                }
                catch (Exception)
                {
                    if (State != Link.Ready && settings.Value<bool?>("server_enabled") == false)
                        result = Link.ServerOff;
                }
                finally { ws.Dispose(); }

                if (token.IsCancellationRequested)
                    return;
                if (State != result)
                    Forget(result);

                try { await Task.Delay(3000, token); }
                catch (Exception) { return; }
            }
        }

        private static async Task Receive(ClientWebSocket ws, string password, CancellationToken token)
        {
            using BlockingCollection<string> queue = new BlockingCollection<string>();
            using CancellationTokenSource done = CancellationTokenSource.CreateLinkedTokenSource(token);
            outgoing = queue;
            Task sender = Task.Run(() => SendLoop(ws, queue, done.Token));
            try
            {
                byte[] buffer = new byte[16384];
                using MemoryStream message = new MemoryStream();
                while (ws.State == WebSocketState.Open)
                {
                    message.SetLength(0);
                    WebSocketReceiveResult part;
                    do
                    {
                        part = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                        if (part.MessageType == WebSocketMessageType.Close)
                            return;
                        message.Write(buffer, 0, part.Count);
                    } while (!part.EndOfMessage);

                    if (!token.IsCancellationRequested)
                        Handle(JObject.Parse(Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length)), password);
                }
            }
            finally
            {
                if (outgoing == queue)
                    outgoing = null;
                done.Cancel();
                await sender;
            }
        }

        private static async Task SendLoop(ClientWebSocket ws, BlockingCollection<string> queue, CancellationToken token)
        {
            try
            {
                long nextPoll = 0;
                while (!token.IsCancellationRequested)
                {
                    if (queue.TryTake(out string text, 250, token))
                        await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(text)), WebSocketMessageType.Text, true, token);

                    if (State == Link.Ready && Now > nextPoll)
                    {
                        nextPoll = Now + 1000;
                        ReadOutputs();
                    }
                }
            }
            catch (Exception) { }
        }

        private static void Send(int op, JObject data)
        {
            try { outgoing?.Add(new JObject { ["op"] = op, ["d"] = data }.ToString(Formatting.None)); }
            catch (Exception) { }
        }

        // The id carries the input a request was about, because OBS does not repeat it in the answer
        private static void Request(string type, JObject data = null, string id = "")
        {
            if (State != Link.Ready)
                return;

            JObject request = new JObject { ["requestType"] = type, ["requestId"] = id };
            if (data != null)
                request["requestData"] = data;
            Send(6, request);
        }

        private static void ReadOutputs()
        {
            Request("GetRecordStatus");
            Request("GetStreamStatus");
        }

        private static void ReadInput(string name)
        {
            JObject data = new JObject { ["inputName"] = name };
            Request("GetInputVolume", data, name);
            Request("GetInputMute", (JObject)data.DeepClone(), name);
        }

        private static void Handle(JObject message, string password)
        {
            JObject data = message["d"] as JObject ?? new JObject();
            switch (message.Value<int>("op"))
            {
                case 0:
                    JObject identify = new JObject { ["rpcVersion"] = 1, ["eventSubscriptions"] = Subscriptions };
                    if (data["authentication"] is JObject challenge)
                        identify["authentication"] = Hash(Hash(password + challenge.Value<string>("salt")) + challenge.Value<string>("challenge"));
                    Send(1, identify);
                    break;
                case 2:
                    if (State == Link.Ready)
                        break;
                    State = Link.Ready;
                    Changed();
                    Request("GetSpecialInputs");
                    Request("GetSceneList");
                    break;
                case 5:
                    HandleEvent(data.Value<string>("eventType"), data["eventData"] as JObject ?? new JObject());
                    break;
                case 7:
                    HandleResponse(data);
                    break;
            }
        }

        private static string Hash(string text)
        {
            using SHA256 sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(text)));
        }

        private static void HandleEvent(string type, JObject data)
        {
            switch (type)
            {
                case "InputVolumeMeters":
                    ReadMeters(data);
                    break;
                case "RecordStateChanged":
                case "StreamStateChanged":
                    ReadOutputs();
                    break;
                case "ReplayBufferSaved":
                    Show("Replay saved");
                    break;
                case "CurrentProgramSceneChanged":
                    Scene = data.Value<string>("sceneName") ?? "";
                    Changed();
                    break;
                case "SceneListChanged":
                case "SceneNameChanged":
                    Request("GetSceneList");
                    break;
                case "InputVolumeChanged":
                case "InputMuteStateChanged":
                    SetInput(data.Value<string>("inputName"), data);
                    break;
            }
        }

        private static void HandleResponse(JObject data)
        {
            string type = data.Value<string>("requestType");
            JObject status = data["requestStatus"] as JObject;
            if (status?.Value<bool>("result") != true)
            {
                if (type?.StartsWith("Get") == false)
                    Show(type == "SaveReplayBuffer" ? "Start the replay buffer in OBS first" : status?.Value<string>("comment") ?? "OBS could not do that");
                return;
            }

            JObject response = data["responseData"] as JObject ?? new JObject();
            switch (type)
            {
                case "GetRecordStatus":
                    bool recording = response.Value<bool>("outputActive"), paused = response.Value<bool>("outputPaused");
                    recordTime = response.Value<long?>("outputDuration") ?? 0;
                    recordRead = Now;
                    if (recording != Recording || paused != Paused)
                    {
                        Recording = recording;
                        Paused = paused;
                        Changed();
                    }
                    break;
                case "GetStreamStatus":
                    bool streaming = response.Value<bool>("outputActive");
                    streamTime = response.Value<long?>("outputDuration") ?? 0;
                    streamRead = Now;
                    if (streaming != Streaming)
                    {
                        Streaming = streaming;
                        Changed();
                    }
                    break;
                case "GetSceneList":
                    // OBS sends its scene list from the bottom up
                    scenes = (response["scenes"] as JArray ?? new JArray()).Select(scene => scene.Value<string>("sceneName")).Reverse().ToArray();
                    Scene = response.Value<string>("currentProgramSceneName") ?? "";
                    Changed();
                    break;
                case "GetSpecialInputs":
                    mainInputs = new[] { "desktop1", "desktop2", "mic1", "mic2", "mic3", "mic4" }.Select(slot => response.Value<string>(slot)).Where(name => name != null).ToArray();
                    inputs = Sort(inputs);
                    Changed();
                    break;
                case "GetInputVolume":
                case "GetInputMute":
                    SetInput(data.Value<string>("requestId"), response);
                    break;
            }
        }

        private static void SetInput(string name, JObject data)
        {
            AudioInput input = inputs.FirstOrDefault(entry => entry.name == name);
            if (input == null)
                return;

            input.volume = Math.Max(SilentDb, data.Value<float?>("inputVolumeDb") ?? input.volume);
            input.muted = data.Value<bool?>("inputMuted") ?? input.muted;
            Changed();
        }

        private static AudioInput[] Sort(IEnumerable<AudioInput> list) => list.OrderBy(input =>
        {
            int index = Array.IndexOf(mainInputs, input.name);
            return index < 0 ? int.MaxValue : index;
        }).ThenBy(input => input.name, StringComparer.OrdinalIgnoreCase).ToArray();

        private static void ReadMeters(JObject data)
        {
            Dictionary<string, float[]> levels = new Dictionary<string, float[]>();
            foreach (JToken input in data["inputs"] as JArray ?? new JArray())
                if (input.Value<string>("inputName") is string name)
                    // Every channel is its average, its peak and its peak before the volume slider
                    levels[name] = (input["inputLevelsMul"] as JArray ?? new JArray()).Select(channel => channel.Value<float>(1)).ToArray();

            AudioInput[] known = inputs;
            if (known.Length != levels.Count || known.Any(input => !levels.ContainsKey(input.name)))
            {
                string[] added = levels.Keys.Where(name => known.All(input => input.name != name)).ToArray();
                inputs = known = Sort(known.Where(input => levels.ContainsKey(input.name)).Concat(added.Select(name => new AudioInput { name = name })));
                foreach (string name in added)
                    ReadInput(name);
                Changed();
            }

            foreach (AudioInput input in known)
                input.peaks = levels[input.name];
        }
    }
}
