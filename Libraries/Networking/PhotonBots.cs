/*
 * ii's Stupid Menu  Libraries/Networking/PhotonBots.cs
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
using iiMenu.Modules.Classes.Body;
using Photon.Pun;
using Photon.Realtime;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Entities;
using iiMenu.Libraries.Networking.Bots;
using iiMenu.Modules.Categories;
using iiMenu.Modules.Classes;
using iiMenu.Patches.Netcode;
using iiMenu.Patches.Rigs;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.XR;
using static iiMenu.Extensions.Random;
using FortniteEmotes = iiMenu.Modules.Categories.Movement.FortniteEmotes;
using Logs = iiMenu.Core.Logs;
using Manager = iiMenu.Modules.Manager;
using Module = iiMenu.Modules.Module;

namespace iiMenu.Libraries.Networking
{
    /// <summary>One hand tap that a bot plays for the player.</summary>
    [Serializable]
    public class BotTap
    {
        public int sound, rpcIndex;
        public float volume, delay;
    }

    /// <summary>One projectile that a bot launches for the player.</summary>
    [Serializable]
    public class BotShot
    {
        public Vector3 position, velocity;
        public int throwable, model, size, hand, limit;
        public byte r, g, b;
        public string snowball;
        public int[] targets;
        public float cooldown;
    }

    public static class PhotonBots
    {
        public const int Port = 17321;
        private const string MicProcessor = "PhotonBotsMic";
        private const string LevelProcessor = "PhotonBotsLevel";

        public static readonly string[] ModeNames = { "Idle", "Follow", "Orbit", "Walk Towards" };

        public static int Mode;
        public static int Radius = 3;
        public static int OrbitSpeed = 3;
        public static int WalkSpeed = 4;
        public static bool CopyMicrophone;
        public static bool PlaySoundboard;
        public static bool MicVisualizer;
        public static int VisualizerStrength = 5;
        public static bool TakeTurns;
        public static bool SpamHandTaps;
        public static int TapDelay = 2;
        public static bool JoinSoundSpam;
        public static bool AutoJoinRoom = true;
        public static bool LowPowerBots = true;
        public static bool LimitBotFps = true;
        public static string Emote;
        public static int EmoteVolume = 5;
        public static int MicVolume = 10;
        public static int SerializationRate = 10;
        public static bool SnappySerialization;
        public static bool SpinBot;
        public static int SpinSpeed = 10;
        private static float spinAngle;

        // Per-slot overrides used by BotApi (IBot.MoveTo / LookAt). Keyed by slot index.
        public static readonly Dictionary<int, Vector3> SlotTargets = new Dictionary<int, Vector3>();
        public static readonly Dictionary<int, Quaternion> SlotRotations = new Dictionary<int, Quaternion>();

        private static Vector3[] BuildSlotTargets()
        {
            if (SlotTargets.Count == 0) return null;
            int max = 0;
            foreach (int k in SlotTargets.Keys) if (k > max) max = k;
            Vector3[] arr = new Vector3[max + 1];
            for (int i = 0; i <= max; i++)
                arr[i] = SlotTargets.TryGetValue(i, out Vector3 v) ? v : new Vector3(float.NaN, 0f, 0f);
            return arr;
        }

        private static Quaternion[] BuildSlotRotations()
        {
            if (SlotRotations.Count == 0) return null;
            int max = 0;
            foreach (int k in SlotRotations.Keys) if (k > max) max = k;
            Quaternion[] arr = new Quaternion[max + 1];
            for (int i = 0; i <= max; i++)
                arr[i] = SlotRotations.TryGetValue(i, out Quaternion q) ? q : Quaternion.identity;
            return arr;
        }
        public static bool SpazArms;
        public static bool SpazRig;
        public static bool JumpscareMe;
        private static string emoteId;
        private static int emoteSeq, tpSeq;
        private static volatile float currentMicLevel;

        public static bool Enabled { get; private set; }
        public static bool IsMain => XRSettings.isDeviceActive;
        public static int ConnectedCount { get; private set; }

        // The host/bot role, decided once when the feature is enabled and never re-evaluated. Re-reading
        // XRSettings every tick let the role flip mid-session, and a flatscreen client that started as a
        // "bot" ran Optimize(), which culls every camera and black-screens the player's own client.
        private static bool isHost;

        [Serializable]
        private class State
        {
            public Vector3 pos;
            public Vector3 forward;
            public Vector3 aimPos;
            public Vector3 aim;
            public Vector3 head;
            public Vector3 headForward;
            public int mode, radius, orbitSpeed, walkSpeed, tapDelay, tapSound;
            public string emote;
            public int emoteSeq, tpSeq, emoteVolume, micVolume;
            public float micLevel;
            public int[] grabModes;
            public Vector3[] grabPoses;
            public Quaternion[] grabRots;
            public int serializationRate;
            public bool snappy;
            public bool spin;
            public Vector3[] slotTargets;
            public Quaternion[] slotRotations;
            public bool takeTurns, tap;
            public bool mic, spazArms, spazRig, jumpscare;
            public string room, customServer;
        }

        public static bool CanSendShots => Enabled && isHost && ConnectedCount > 0;
        public static bool SendShot(BotShot shot) => CanSendShots && Host.SendShot(shot);

        public static void SendTap(int sound, float volume) =>
            Host.SendTap(new BotTap { sound = sound, volume = volume, delay = iiMenu.Modules.Categories.Sound.Audio.SoundSpamDelay });

        public static void SendLegs(HumanRig.LegsPacket legs) =>
            Host.Broadcast("{\"t\":\"legs\",\"d\":" + Files.ToJson(legs) + "}");

        [Serializable]
        private class SyncJoin
        {
            public string room;
            public long at;
        }

        [Serializable]
        private class Slot
        {
            public int i, n;
        }

        // Sent by a bot so the host knows which player it is
        [Serializable]
        private class Identity
        {
            public int actor;
            public string room;
        }

        private static readonly ConcurrentQueue<string> incoming = new ConcurrentQueue<string>();

        #region Lifecycle
        public static void Enable()
        {
            if (Enabled) return;
            Enabled = true;

            // The VR client always hosts. A flatscreen client only joins as a bot when a host is already
            // listening, so a lone PC client hosts itself instead of driving (and black-screening) itself.
            isHost = IsMain || !HostReachable();

            if (isHost)
                Host.Start();
            else
                Bot.Start();
        }

        // True when another client on this machine is already hosting the control socket.
        private static bool HostReachable()
        {
            try
            {
                using (TcpClient probe = new TcpClient())
                {
                    Task connect = probe.ConnectAsync(IPAddress.Loopback, Port);
                    if (!connect.Wait(250)) return false;
                    return probe.Connected;
                }
            }
            catch { return false; }
        }

        public static void Disable()
        {
            if (!Enabled) return;
            Enabled = false;
            ConnectedCount = 0;

            Host.Stop();
            Bot.Stop();
            RemoveMicProcessors();

            while (incoming.TryDequeue(out _)) { }
            SetStatus(null);
        }

        public static void Tick()
        {
            BotManager.Refresh();
            if (!Enabled) return;

            if (isHost)
                Host.Tick();
            else
                Bot.Tick();
        }

        public static void JoinMyRoom() => Host.Room = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name : null;
        public static void SyncJoinMyRoom()
        {
            if (!PhotonNetwork.InRoom) return;

            Host.Broadcast("{\"t\":\"sync\",\"d\":" + JsonUtility.ToJson(new SyncJoin { room = PhotonNetwork.CurrentRoom.Name, at = DateTime.UtcNow.AddSeconds(3).Ticks }) + "}");
        }

        public static void PlayEmote() => FortniteEmotes.Need(() =>
        {
            emoteId = Emote ?? FortniteEmotes.SelectedId;
            emoteSeq++;
        });

        public static void StopEmote()
        {
            emoteId = null;
            emoteSeq++;
        }

        public static void TeleportBotsToMe() => tpSeq++;

        public static void DisconnectBots() => Host.Broadcast("{\"t\":\"leave\"}");

        private static void SetStatus(string text)
        {
            Module status = Manager.GetIndex("Internal Photon Bots Status");
            if (status != null)
                status.displayName = text ?? "Internal Photon Bots are off";
        }

        private static void RemoveMicProcessors()
        {
            Voices voices = Voices.Get();
            voices.PostProcessors.Remove(MicProcessor);
            Voices.OutputProcessors.Remove(LevelProcessor);
        }

        // Feeds the microphone visualizer: a smoothed, normalized loudness of the
        // local player's mic, pushed to the bots so they can bob with your voice.
        private static void SampleMicLevel(float[] buffer, float[] botsOnly)
        {
            float sum = 0f;
            for (int i = 0; i < buffer.Length; i++) sum += buffer[i] * buffer[i];
            float rms = buffer.Length > 0 ? Mathf.Sqrt(sum / buffer.Length) : 0f;
            currentMicLevel = Mathf.Lerp(currentMicLevel, Mathf.Clamp01(rms * 4f), 0.4f);
        }
        #endregion

        #region Frames
        private static byte[] Frame(byte opcode, byte[] payload, int length)
        {
            byte[] header;
            if (length < 126)
                header = new[] { (byte)(0x80 | opcode), (byte)length };
            else if (length < 65536)
                header = new[] { (byte)(0x80 | opcode), (byte)126, (byte)(length >> 8), (byte)length };
            else
                header = new byte[] { (byte)(0x80 | opcode), 127, 0, 0, 0, 0, (byte)(length >> 24), (byte)(length >> 16), (byte)(length >> 8), (byte)length };

            byte[] frame = new byte[header.Length + length];
            Buffer.BlockCopy(header, 0, frame, 0, header.Length);
            if (length > 0)
                Buffer.BlockCopy(payload, 0, frame, header.Length, length);
            return frame;
        }

        private static async Task<bool> ReadExact(Stream stream, byte[] buffer, int count, CancellationToken token)
        {
            int read = 0;
            while (read < count)
            {
                int n = await stream.ReadAsync(buffer, read, count - read, token);
                if (n <= 0) return false;
                read += n;
            }
            return true;
        }
        #endregion

        #region Main client
        private static class Host
        {
            private class Connection
            {
                public TcpClient client;
                public NetworkStream stream;
                public volatile Identity identity;
                public readonly SemaphoreSlim writeLock = new SemaphoreSlim(1, 1);
            }

            private static TcpListener listener;
            private static CancellationTokenSource cts;
            private static readonly List<Connection> connections = new List<Connection>();
            private static float nextSend;
            private static int lastCount = -1;
            private static readonly BotMicrophone botMicrophone = new BotMicrophone("PhotonBotsHost");

            public static string Room;

            public static void Start()
            {
                try
                {
                    cts = new CancellationTokenSource();
                    listener = new TcpListener(IPAddress.Loopback, Port);
                    listener.Start(8);
                    _ = AcceptLoop(cts.Token);
                    Logs.Log($"Internal Photon Bots: listening on 127.0.0.1:{Port}");
                }
                catch (Exception e)
                {
                    listener = null;
                    Logs.LogError($"Internal Photon Bots: could not listen on port {Port} (another main client may be running): {e.Message}");
                }
            }

            public static void Stop()
            {
                try { cts?.Cancel(); } catch { }
                try { listener?.Stop(); } catch { }
                listener = null;

                lock (connections)
                {
                    foreach (Connection connection in connections)
                        try { connection.client.Close(); } catch { }
                    connections.Clear();
                }

                lastCount = -1;
                botMicrophone.Stop();
                BotGrab.Internal.Clear();
            }

            private static async Task AcceptLoop(CancellationToken token)
            {
                try
                {
                    while (!token.IsCancellationRequested)
                    {
                        TcpClient client = await listener.AcceptTcpClientAsync();
                        _ = Handle(client, token);
                    }
                }
                catch (Exception) { }
            }

            private static async Task Handle(TcpClient client, CancellationToken token)
            {
                Connection connection = new Connection { client = client };
                try
                {
                    client.NoDelay = true;
                    connection.stream = client.GetStream();

                    if (!await Handshake(connection.stream, token))
                    {
                        client.Close();
                        return;
                    }

                    lock (connections)
                    {
                        if (connections.Count >= 16)
                        {
                            client.Close();
                            return;
                        }
                        connections.Add(connection);
                    }

                    lastCount = -1;

                    byte[] header = new byte[8];
                    byte[] mask = new byte[4];
                    while (!token.IsCancellationRequested)
                    {
                        if (!await ReadExact(connection.stream, header, 2, token)) break;

                        int opcode = header[0] & 0x0F;
                        bool masked = (header[1] & 0x80) != 0;
                        ulong length = (ulong)(header[1] & 0x7F);
                        if (length == 126)
                        {
                            if (!await ReadExact(connection.stream, header, 2, token)) break;
                            length = (ulong)((header[0] << 8) | header[1]);
                        }
                        else if (length == 127)
                        {
                            if (!await ReadExact(connection.stream, header, 8, token)) break;
                            length = 0;
                            for (int i = 0; i < 8; i++) length = (length << 8) | header[i];
                        }

                        if (length > 65536) break;

                        if (masked && !await ReadExact(connection.stream, mask, 4, token)) break;

                        byte[] payload = new byte[length];
                        if (length > 0 && !await ReadExact(connection.stream, payload, (int)length, token)) break;

                        if (masked)
                            for (int i = 0; i < payload.Length; i++) payload[i] ^= mask[i % 4];

                        if (opcode == 0x8) break;
                        if (opcode == 0x1)
                            try { connection.identity = JsonUtility.FromJson<Identity>(Encoding.UTF8.GetString(payload)); }
                            catch (ArgumentException) { }
                        if (opcode == 0x9) _ = Send(connection, Frame(0xA, payload, payload.Length), true);
                    }
                }
                catch (Exception) { }
                finally
                {
                    lock (connections) connections.Remove(connection);
                    lastCount = -1;
                    try { client.Close(); } catch { }
                }
            }

            private static async Task<bool> Handshake(Stream stream, CancellationToken token)
            {
                StringBuilder request = new StringBuilder();
                byte[] one = new byte[1];
                while (request.Length < 4096)
                {
                    if (!await ReadExact(stream, one, 1, token)) return false;
                    request.Append((char)one[0]);
                    if (request.Length >= 4 && request.ToString(request.Length - 4, 4) == "\r\n\r\n") break;
                }

                string text = request.ToString();
                string key = null;
                bool hasOrigin = false;
                foreach (string line in text.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int colon = line.IndexOf(':');
                    if (colon <= 0) continue;
                    string name = line.Substring(0, colon).Trim().ToLowerInvariant();
                    if (name == "sec-websocket-key") key = line.Substring(colon + 1).Trim();
                    else if (name == "origin") hasOrigin = true;
                }

                if (key == null || hasOrigin)
                {
                    byte[] refuse = Encoding.ASCII.GetBytes("HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                    await stream.WriteAsync(refuse, 0, refuse.Length, token);
                    return false;
                }

                string accept;
                using (SHA1 sha = SHA1.Create())
                    accept = Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));

                byte[] response = Encoding.ASCII.GetBytes($"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {accept}\r\n\r\n");
                await stream.WriteAsync(response, 0, response.Length, token);
                return true;
            }

            private static async Task Send(Connection connection, byte[] frame, bool wait = false)
            {
                if (!await connection.writeLock.WaitAsync(wait ? 200 : 0)) return;
                try { await connection.stream.WriteAsync(frame, 0, frame.Length); }
                catch (Exception) { try { connection.client.Close(); } catch { } }
                finally { connection.writeLock.Release(); }
            }

            private static void SendAll(byte[] frame)
            {
                Connection[] snapshot;
                lock (connections) snapshot = connections.ToArray();
                foreach (Connection connection in snapshot)
                    _ = Send(connection, frame);
            }

            public static void Broadcast(string json)
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                SendAll(Frame(0x1, bytes, bytes.Length));
            }

            private static readonly Dictionary<int, Queue<float>> shotTimes = new Dictionary<int, Queue<float>>();
            private static int nextShooter;

            public static bool SendShot(BotShot shot)
            {
                Connection[] snapshot;
                lock (connections) snapshot = connections.ToArray();

                for (int i = 0; i < snapshot.Length; i++)
                {
                    int slot = (nextShooter + i) % snapshot.Length;
                    if (!shotTimes.TryGetValue(slot, out Queue<float> times))
                        shotTimes[slot] = times = new Queue<float>();

                    while (times.Count > 0 && Time.unscaledTime >= times.Peek() + shot.cooldown) times.Dequeue();
                    if (times.Count >= shot.limit) continue;

                    times.Enqueue(Time.unscaledTime);
                    nextShooter = slot + 1;
                    byte[] bytes = Encoding.UTF8.GetBytes("{\"t\":\"fire\",\"d\":" + JsonUtility.ToJson(shot) + "}");
                    _ = Send(snapshot[slot], Frame(0x1, bytes, bytes.Length), true);
                    return true;
                }

                return false;
            }

            private static int nextTapper;

            public static void SendTap(BotTap tap)
            {
                Connection[] snapshot;
                lock (connections) snapshot = connections.ToArray();
                if (snapshot.Length == 0) return;

                byte[] bytes = Encoding.UTF8.GetBytes("{\"t\":\"tap\",\"d\":" + JsonUtility.ToJson(tap) + "}");
                _ = Send(snapshot[nextTapper++ % snapshot.Length], Frame(0x1, bytes, bytes.Length), true);
            }

            private static void SendSlots()
            {
                Connection[] snapshot;
                lock (connections) snapshot = connections.ToArray();

                for (int i = 0; i < snapshot.Length; i++)
                {
                    byte[] bytes = Encoding.UTF8.GetBytes("{\"t\":\"slot\",\"d\":" + JsonUtility.ToJson(new Slot { i = i, n = snapshot.Length }) + "}");
                    _ = Send(snapshot[i], Frame(0x1, bytes, bytes.Length), true);
                }
            }

            public static void Tick()
            {
                BotGrab.Tick();

                int count;
                lock (connections) count = connections.Count;
                ConnectedCount = count;

                if (count != lastCount)
                {
                    lastCount = count;
                    SendSlots();
                }

                string roomName = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name : null;
                lock (connections)
                    BotGrab.Internal.SetBots(roomName, connections.Select(c => c.identity?.room == roomName ? c.identity.actor : 0).ToArray());

                SetStatus(listener == null
                    ? "Port in use, is another main client running?"
                    : count == 0 ? "No bots connected, launch the menu on PC" : $"{count} bot{(count == 1 ? "" : "s")} connected");

                Voices voices = Voices.Get();
                if (MicVisualizer || CopyMicrophone)
                    Voices.OutputProcessors[LevelProcessor] = SampleMicLevel;
                else
                {
                    Voices.OutputProcessors.Remove(LevelProcessor);
                    currentMicLevel = 0f;
                }

                if ((CopyMicrophone || PlaySoundboard) && count > 0)
                {
                    byte[] chunk = botMicrophone.Listen(16000, CopyMicrophone);
                    if (chunk != null)
                        SendAll(Frame(0x2, chunk, chunk.Length));
                }
                else
                    botMicrophone.Stop();

                if (Time.unscaledTime < nextSend || count == 0) return;
                nextSend = Time.unscaledTime + 0.05f;

                Transform hand = References.RightHand;
                Vector3 forward = References.HeadCollider.transform.forward;
                forward.y = 0f;

                State state = new State
                {
                    pos = References.BodyCollider.transform.position,
                    forward = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward,
                    head = References.HeadCollider.transform.position,
                    headForward = References.HeadCollider.transform.forward,
                    emote = emoteId, emoteSeq = emoteSeq, tpSeq = tpSeq,
                    emoteVolume = EmoteVolume, micVolume = MicVolume,
                    micLevel = currentMicLevel,
                    spazArms = SpazArms, spazRig = SpazRig, jumpscare = JumpscareMe,
                    aimPos = hand.position,
                    aim = hand.forward,
                    mode = Mode, radius = Radius, orbitSpeed = OrbitSpeed, walkSpeed = WalkSpeed,
                    takeTurns = TakeTurns,
                    tap = SpamHandTaps, tapDelay = TapDelay, tapSound = iiMenu.Modules.Categories.Sound.Audio.soundId,
                    mic = CopyMicrophone || PlaySoundboard,
                    grabModes = BotGrab.Internal.Modes(),
                    grabPoses = BotGrab.Internal.Positions(),
                    grabRots = BotGrab.Internal.Rotations(),
                    serializationRate = SerializationRate,
                    snappy = SnappySerialization,
                    spin = SpinBot,
                    slotTargets = BuildSlotTargets(),
                    slotRotations = BuildSlotRotations(),
                    room = Room ?? (AutoJoinRoom && PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name : null),
                    customServer = CustomServers.Enabled ? CustomServers.Address : null
                };

                Room = null;
                Broadcast("{\"t\":\"state\",\"d\":" + JsonUtility.ToJson(state) + "}");
            }
        }
        #endregion

        #region Bot client
        private static class Bot
        {
            private static ClientWebSocket socket;
            private static CancellationTokenSource cts;
            private static volatile bool connected;

            private static State state;
            private static Slot slot = new Slot { i = 0, n = 1 };
            private static HumanRig.LegsPacket legs;
            private static float legsArrived, nextLegsColor;
            private static bool legsPending, playingLegs;
            private static long tapTurn;
            private static bool leftTap;
            private static float nextJoin;
            private static float nextOptimize;
            private static bool optimized, lowApplied, fpsApplied;
            private static int savedQuality, savedVSync, savedFps;
            private static float savedVolume;
            private static bool savedBackground;
            private static readonly Dictionary<Camera, int> cameraMasks = new Dictionary<Camera, int>();
            private static Camera[] cameraBuffer = new Camera[8];
            private static volatile float micGain = 1f;
            private static bool optionsSynced;
            private static int lastEmoteSeq, lastTpSeq;
            private static bool spazRigApplied;
            private static int rigOverride;
            private static bool tilted;
            private static float nextIdentity;
            private static SyncJoin pendingSync;
            private static int appliedSerializationRate = -1;
            private static float nextSnappy;

            private static readonly List<float> micQueue = new List<float>();
            private static float readPos;
            private static bool micPlaying;

            public static void Start()
            {
                cts = new CancellationTokenSource();
                _ = ConnectLoop(cts.Token);
            }

            public static void Stop()
            {
                try { cts?.Cancel(); } catch { }
                try { socket?.Abort(); } catch { }

                socket = null;
                connected = false;
                state = null;
                Untilt();
                CustomServers.StopFollowing();
                Restore();
                lock (micQueue) micQueue.Clear();
            }

            private static async Task ConnectLoop(CancellationToken token)
            {
                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        socket = new ClientWebSocket();
                        await socket.ConnectAsync(new Uri($"ws://127.0.0.1:{Port}/"), token);
                        connected = true;
                        await Receive(socket, token);
                    }
                    catch (Exception) { }

                    connected = false;
                    try { socket?.Abort(); } catch { }

                    try { await Task.Delay(2000, token); }
                    catch (Exception) { return; }
                }
            }

            private static async Task Receive(ClientWebSocket ws, CancellationToken token)
            {
                byte[] buffer = new byte[16384];
                List<byte> message = new List<byte>();

                while (ws.State == WebSocketState.Open && !token.IsCancellationRequested)
                {
                    message.Clear();
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                        if (result.MessageType == WebSocketMessageType.Close) return;
                        for (int i = 0; i < result.Count; i++) message.Add(buffer[i]);
                        if (message.Count > 1 << 20) return;
                    } while (!result.EndOfMessage);

                    if (result.MessageType == WebSocketMessageType.Text)
                        incoming.Enqueue(Encoding.UTF8.GetString(message.ToArray()));
                    else
                        QueueAudio(message);
                }
            }

            private static void QueueAudio(List<byte> pcm)
            {
                lock (micQueue)
                {
                    for (int i = 0; i + 1 < pcm.Count; i += 2)
                        micQueue.Add((short)(pcm[i] | (pcm[i + 1] << 8)) / 32768f);

                    if (micQueue.Count > 16000 * 0.4f)
                    {
                        micQueue.RemoveRange(0, micQueue.Count - (int)(16000 * 0.15f));
                        readPos = 0f;
                    }
                }
            }

            private static void PlayMicrophone(float[] buffer)
            {
                Voices voices = Voices.Get();
                int channels = Mathf.Max(1, voices.Channels);
                float ratio = 16000f / voices.OutputRate;

                lock (micQueue)
                {
                    if (!micPlaying && micQueue.Count >= 960) micPlaying = true;
                    if (micPlaying && micQueue.Count < 2) micPlaying = false;

                    for (int i = 0; i + channels <= buffer.Length; i += channels)
                    {
                        float sample = 0f;
                        int a = (int)readPos;
                        if (micPlaying && a + 1 < micQueue.Count)
                        {
                            sample = Mathf.Lerp(micQueue[a], micQueue[a + 1], readPos - a);
                            readPos += ratio;
                        }

                        sample *= micGain;
                        for (int c = 0; c < channels; c++) buffer[i + c] = sample;
                    }

                    int consumed = Mathf.Min((int)readPos, micQueue.Count);
                    if (consumed > 0)
                    {
                        micQueue.RemoveRange(0, consumed);
                        readPos -= consumed;
                    }
                }
            }

            private static void Handle(string text)
            {
                try
                {
                    int kindStart = text.IndexOf("\"t\":\"", StringComparison.Ordinal) + 5;
                    if (kindStart < 5) return;
                    string kind = text.Substring(kindStart, text.IndexOf('"', kindStart) - kindStart);

                    int dataStart = text.IndexOf("\"d\":", StringComparison.Ordinal);
                    string data = dataStart >= 0 ? text.Substring(dataStart + 4, text.Length - dataStart - 5) : null;

                    switch (kind)
                    {
                        case "state": state = JsonUtility.FromJson<State>(data); break;
                        case "legs":
                            HumanRig.LegsPacket next = Files.FromJson<HumanRig.LegsPacket>(data);
                            if (next.part != slot.i) break;
                            legs = next;
                            legsArrived = Time.unscaledTime;
                            legsPending = true;
                            break;
                        case "fire": Fire(JsonUtility.FromJson<BotShot>(data)); break;
                        case "tap": waitingTap = JsonUtility.FromJson<BotTap>(data); break;
                        case "slot": slot = JsonUtility.FromJson<Slot>(data); break;
                        case "sync":
                            pendingSync = JsonUtility.FromJson<SyncJoin>(data);
                            if (PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom.Name != pendingSync.room)
                                ManagerRegistry.NetworkSystem.ReturnToSinglePlayer();
                            break;
                        case "leave":
                            if (PhotonNetwork.InRoom) ManagerRegistry.NetworkSystem.ReturnToSinglePlayer();
                            break;
                    }
                }
                catch (Exception e) { Logs.Debug(e); }
            }

            private static void Optimize()
            {
                if (!optimized)
                {
                    optimized = true;
                    savedQuality = QualitySettings.GetQualityLevel();
                    savedVSync = QualitySettings.vSyncCount;
                    savedFps = Application.targetFrameRate;
                    savedVolume = AudioListener.volume;
                    savedBackground = Application.runInBackground;
                    Application.runInBackground = true;
                }

                if (LimitBotFps)
                {
                    fpsApplied = true;
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = 30;
                }
                else if (fpsApplied)
                {
                    fpsApplied = false;
                    QualitySettings.vSyncCount = savedVSync;
                    Application.targetFrameRate = savedFps;
                }

                if (LowPowerBots)
                {
                    if (!lowApplied)
                    {
                        lowApplied = true;
                        QualitySettings.SetQualityLevel(0, false);
                    }

                    QualitySettings.shadows = ShadowQuality.Disable;
                    QualitySettings.lodBias = 0.25f;
                    QualitySettings.pixelLightCount = 0;
                    QualitySettings.globalTextureMipmapLimit = 3;
                    AudioListener.volume = 0f;

                    if (cameraBuffer.Length < Camera.allCamerasCount)
                        cameraBuffer = new Camera[Camera.allCamerasCount];

                    int count = Camera.GetAllCameras(cameraBuffer);
                    for (int i = 0; i < count; i++)
                    {
                        if (!cameraMasks.ContainsKey(cameraBuffer[i]))
                            cameraMasks[cameraBuffer[i]] = cameraBuffer[i].cullingMask;

                        cameraBuffer[i].cullingMask = 0;
                    }
                }
                else if (lowApplied)
                    RestoreRendering();
            }

            private static void RestoreRendering()
            {
                lowApplied = false;
                QualitySettings.SetQualityLevel(savedQuality, false);
                AudioListener.volume = savedVolume;

                foreach (KeyValuePair<Camera, int> camera in cameraMasks)
                    if (camera.Key != null)
                        camera.Key.cullingMask = camera.Value;

                cameraMasks.Clear();
            }

            private static void Restore()
            {
                if (!optimized)
                    return;

                optimized = false;
                if (lowApplied)
                    RestoreRendering();

                if (fpsApplied)
                {
                    fpsApplied = false;
                    QualitySettings.vSyncCount = savedVSync;
                    Application.targetFrameRate = savedFps;
                }

                Application.runInBackground = savedBackground;
            }

            public static void Tick()
            {
                if (Time.unscaledTime >= nextOptimize)
                {
                    nextOptimize = Time.unscaledTime + 2f;
                    Optimize();
                }

                while (incoming.TryDequeue(out string text))
                    Handle(text);

                SetStatus(connected ? "Connected to the main client" : "Looking for the main client...");

                State s = state;
                Voices voices = Voices.Get();
                if (connected && Time.unscaledTime >= nextIdentity)
                {
                    nextIdentity = Time.unscaledTime + 1f;
                    Identity identity = new Identity();
                    if (PhotonNetwork.InRoom && !playingLegs)
                    {
                        identity.actor = PhotonNetwork.LocalPlayer.ActorNumber;
                        identity.room = PhotonNetwork.CurrentRoom.Name;
                    }
                    _ = socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(JsonUtility.ToJson(identity))), WebSocketMessageType.Text, true, cts.Token);
                }

                if (!connected || s == null)
                {
                    Untilt();
                    voices.PostProcessors.Remove(MicProcessor);
                    return;
                }

                if (s.mic) voices.PostProcessors[MicProcessor] = PlayMicrophone;
                else voices.PostProcessors.Remove(MicProcessor);

                if (CustomServers.Follow(s.customServer))
                    nextJoin = Time.unscaledTime + 1.5f;

                if (pendingSync != null)
                {
                    if (DateTime.UtcNow.Ticks >= pendingSync.at)
                    {
                        if (!PhotonNetwork.InRoom || PhotonNetwork.CurrentRoom.Name != pendingSync.room)
                            Rooms.JoinRoom(pendingSync.room);

                        pendingSync = null;
                        nextJoin = Time.unscaledTime + 8f;
                    }
                }
                else
                    JoinRoom(s);

                if (!PhotonNetwork.InRoom || References.LocalRig == null || References.Player == null)
                {
                    Untilt();
                    return;
                }

                ApplyOptions(s);
                if (PlayLegs())
                    return;

                Move(s);

                if (s.snappy && Time.unscaledTime >= nextSnappy)
                {
                    nextSnappy = Time.unscaledTime + 1f / Mathf.Clamp(s.serializationRate, 10, 30);
                    Serialization.SendSnappyRig(References.LocalRig);
                }

                if (s.spin && !tilted && References.LocalRig != null)
                {
                    spinAngle = (spinAngle + Mathf.Clamp(SpinSpeed, 1, 20) * 28f * Time.deltaTime) % 360f;
                    References.LocalRig.transform.rotation = Quaternion.Euler(0f, spinAngle, 0f);
                }

                Tap(s);
                OverrideRig(s);
            }

            private static void JoinRoom(State s)
            {
                if (string.IsNullOrEmpty(s.room) || Time.unscaledTime < nextJoin) return;
                if (PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom.Name == s.room) return;

                if (PhotonNetwork.InRoom)
                {
                    ManagerRegistry.NetworkSystem.ReturnToSinglePlayer();
                    nextJoin = Time.unscaledTime + 1.5f;
                    return;
                }

                nextJoin = Time.unscaledTime + 8f;
                Rooms.JoinRoom(s.room);
            }

            private static void ApplyOptions(State s)
            {
                micGain = Mathf.Clamp(s.micVolume, 0, 20) / 10f;
                FortniteEmotes.SetVolume(s.emoteVolume);

                int rate = Mathf.Clamp(s.serializationRate, 10, 30);
                if (rate != appliedSerializationRate)
                {
                    appliedSerializationRate = rate;
                    PhotonNetwork.SerializationRate = rate;
                }

                if (!optionsSynced)
                {
                    optionsSynced = true;
                    lastEmoteSeq = s.emoteSeq;
                    lastTpSeq = s.tpSeq;
                }

                if (s.emoteSeq != lastEmoteSeq)
                {
                    lastEmoteSeq = s.emoteSeq;
                    if (!string.IsNullOrEmpty(s.emote))
                        FortniteEmotes.PlayRemote(s.emote);
                    else
                        FortniteEmotes.StopCurrent();
                }

                if (s.tpSeq != lastTpSeq)
                {
                    lastTpSeq = s.tpSeq;
                    int n = Mathf.Max(1, slot.n);
                    Vector3 right = Vector3.Cross(Vector3.up, s.forward);
                    LocalPlayer.TeleportPlayer(s.pos + right * ((slot.i - (n - 1) / 2f) * 0.8f));
                }

                if (s.spazRig != spazRigApplied)
                {
                    spazRigApplied = s.spazRig;
                    Rig.SetBodyPatch(s.spazRig, Torso.PoseMode.SpazRig);
                }
            }

            // Our rig is the legs of the main client's human rig, or a part of its mech, for as long as they keep coming in.
            private static bool PlayLegs()
            {
                VRRig rig = References.LocalRig;
                if (legs == null || legs.part != slot.i || Time.unscaledTime > legsArrived + 0.5f)
                {
                    if (playingLegs)
                    {
                        playingLegs = false;
                        if (ViewSerialization.OverrideSerialization == HumanRig.HoldBackOwnRig)
                            ViewSerialization.OverrideSerialization = null;
                        GorillaIK.playerIK?.ResetIKData();
                        rig.enabled = true;
                    }
                    return false;
                }

                playingLegs = true;
                rig.enabled = false;
                ViewSerialization.OverrideSerialization ??= HumanRig.HoldBackOwnRig;

                if (Vector3.Distance(References.BodyCollider.transform.position, legs.pose.position) > 5f)
                    LocalPlayer.TeleportPlayer(legs.pose.position);

                Color color = new Color(legs.r, legs.g, legs.b);
                Color mine = rig.playerColor;
                if (Time.unscaledTime > nextLegsColor && Mathf.Abs(mine.r - color.r) + Mathf.Abs(mine.g - color.g) + Mathf.Abs(mine.b - color.b) > 0.03f)
                {
                    nextLegsColor = Time.unscaledTime + 5f;
                    LocalPlayer.ChangeColor(color);
                }

                if (LocalPlayer.ChangingColor)
                    return true;

                HumanRig.Pose(rig, legs.pose);
                if (legsPending)
                {
                    legsPending = false;
                    Serialization.SendSerialize(rig.GetPhotonView());
                }
                return true;
            }

            private static void OverrideRig(State s)
            {
                VRRig rig = References.LocalRig;
                if (FortniteEmotes.IsPlaying)
                    return;

                int want = s.jumpscare ? 2 : s.spazArms ? 1 : 0;
                if (want == 0)
                {
                    if (rigOverride != 0)
                        rig.enabled = true;

                    rigOverride = 0;
                    return;
                }

                rigOverride = want;
                rig.enabled = false;

                if (want == 1)
                {
                    rig.transform.position = References.BodyCollider.transform.position + new Vector3(0f, 0.15f, 0f);
                    rig.transform.rotation = References.BodyCollider.transform.rotation;
                    rig.head.rigTarget.transform.rotation = References.HeadCollider.transform.rotation;

                    rig.leftHand.rigTarget.transform.rotation = RandomQuaternion();
                    rig.rightHand.rigTarget.transform.rotation = RandomQuaternion();

                    rig.leftHand.rigTarget.transform.position = References.LeftHand.position + rig.leftHand.rigTarget.transform.forward * 3f;
                    rig.rightHand.rigTarget.transform.position = References.RightHand.position + rig.rightHand.rigTarget.transform.forward * 3f;
                    return;
                }

                Vector3 spot = s.head + s.headForward * UnityEngine.Random.Range(0.1f, 0.5f);
                Quaternion look = Quaternion.LookRotation((s.head - spot).normalized, Vector3.up);
                Vector3 side = Vector3.Cross(Vector3.up, s.headForward).normalized;

                rig.transform.position = spot;
                rig.transform.rotation = look;
                rig.head.rigTarget.transform.rotation = look;

                rig.leftHand.rigTarget.transform.position = s.head + side * -0.2f;
                rig.rightHand.rigTarget.transform.position = s.head + side * 0.2f;
                rig.leftHand.rigTarget.transform.rotation = look * Quaternion.Euler(0f, 180f, 0f);
                rig.rightHand.rigTarget.transform.rotation = look * Quaternion.Euler(0f, 180f, 0f);
            }

            private static void Move(State s)
            {
                int n = Mathf.Max(1, slot.n);
                Vector3 current = References.LocalRig.transform.position;
                Vector3 target = current;
                Vector3 right = Vector3.Cross(Vector3.up, s.forward);

                // BotApi per-slot override (sent from the host) wins over grab and modes.
                if (s.slotTargets != null && slot.i < s.slotTargets.Length)
                {
                    Vector3 st = s.slotTargets[slot.i];
                    if (!float.IsNaN(st.x))
                    {
                        LocalPlayer.TeleportPlayer(st, true);
                        if (s.slotRotations != null && slot.i < s.slotRotations.Length && References.LocalRig != null)
                            References.LocalRig.transform.rotation = s.slotRotations[slot.i];
                        return;
                    }
                }

                if (s.grabModes != null && slot.i < s.grabModes.Length && s.grabModes[slot.i] != 0)
                {
                    LocalPlayer.TeleportPlayer(s.grabPoses[slot.i], true);
                    tilted = true;
                    References.LocalRig.enabled = false;
                    References.LocalRig.transform.rotation = s.grabRots[slot.i];
                    return;
                }
                Untilt();

                switch (s.mode)
                {
                    case 1:
                        target = s.pos - s.forward * Mathf.Max(1, s.radius) + right * ((slot.i - (n - 1) / 2f) * 1f);
                        break;
                    case 2:
                        float angle = Time.time * s.orbitSpeed * 0.5f + Mathf.PI * 2f * slot.i / n;
                        target = s.pos + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Mathf.Max(1, s.radius);
                        target.y = s.pos.y;
                        break;
                    case 3:
                        Vector3 flat = s.pos - current;
                        flat.y = 0f;
                        if (flat.magnitude > 1.2f)
                            target = current + flat.normalized * Mathf.Min(flat.magnitude, s.walkSpeed * Time.deltaTime);
                        break;
                    default:
                        break;
                }

                bool bob = MicVisualizer && s.micLevel > 0.005f;
                if (s.mode == 0 && !bob)
                    return;

                if (s.mode == 3)
                    target.y = current.y;
                else
                    target = Vector3.Lerp(current, target, 1f - Mathf.Exp(-8f * Time.deltaTime));

                if (bob)
                    target.y += s.micLevel * Mathf.Max(1, VisualizerStrength) * 0.2f;

                LocalPlayer.TeleportPlayer(target, s.mode == 3);
            }

            private static void Untilt()
            {
                if (!tilted) return;
                tilted = false;
                if (References.LocalRig != null)
                    References.LocalRig.enabled = true;
            }

            // True once per delay. The bots share the computer clock, so their slot alone decides who goes when.
            private static bool Turn(State s, float delay, ref long last)
            {
                double phase = s.takeTurns ? (double)slot.i / Mathf.Max(1, slot.n) : 0;
                long turn = (long)Math.Floor(DateTime.UtcNow.Ticks / (double)TimeSpan.TicksPerSecond / delay - phase);
                if (turn == last) return false;
                last = turn;
                return true;
            }

            private static void Tap(State s)
            {
                if (!PhotonNetwork.InRoom || Time.unscaledTime < nextTap) return;

                if (waitingTap != null)
                    SendHandTap(waitingTap.sound, waitingTap.volume);
                else if (s.tap && Turn(s, Mathf.Max(iiMenu.Modules.Categories.Sound.Audio.SoundSpamDelay, Mathf.Max(1, s.tapDelay) / 10f), ref tapTurn))
                    SendHandTap(s.tapSound, 0.1f);
                waitingTap = null;
            }

            private static BotTap waitingTap;
            private static float nextTap;

            private static void SendHandTap(int sound, float volume)
            {
                nextTap = Time.unscaledTime + iiMenu.Modules.Categories.Sound.Audio.SoundSpamDelay;

                leftTap = !leftTap;
                References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.All, sound, leftTap, volume);
                iiMenu.Core.Security.RPCProtection();
            }

            private static void Fire(BotShot shot)
            {
                if (playingLegs || !PhotonNetwork.InRoom || References.LocalRig == null || References.Player == null) return;

                ThrowableProjectiles.ProjectileEntry entry = ThrowableProjectiles.GetAll().FirstOrDefault(e => e.ThrowableIndex == shot.throwable && (e.Model == -1 || e.Model == shot.model));
                if (entry == null) return;

                Projectile.SendProjectile(entry, shot.position, shot.velocity, new Color32(shot.r, shot.g, shot.b, 255), shot.size,
                    shot.targets?.Length > 0 ? new RaiseEventOptions { TargetActors = shot.targets } : null, (ThrowableProjectiles.ThrowableHand)shot.hand);
            }
        }
        #endregion
    }
}
