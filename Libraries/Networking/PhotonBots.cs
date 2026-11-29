/*
 * ii's Stupid Menu  Libraries/Networking/PhotonBots.cs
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
using ExitGames.Client.Photon;
using Photon.Pun;
using iiMenu.Core;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Entities;
using iiMenu.Modules.Categories;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.XR;
using Logs = iiMenu.Core.Logs;
using Manager = iiMenu.Modules.Manager;
using Module = iiMenu.Modules.Module;

namespace iiMenu.Libraries.Networking
{
    /// <summary>
    /// Extra game clients controlled by one main client. The main client (the one in VR) hosts a websocket on 127.0.0.1,
    /// every other client with the menu (PC) connects to it as a bot. The main client streams its position, aim, settings and
    /// microphone, and the bots follow, orbit, walk, launch projectiles or repeat the microphone from that.
    /// </summary>
    public static class PhotonBots
    {
        public const int Port = 17321;
        private const string MicProcessor = "PhotonBotsMic";

        public static readonly string[] ModeNames = { "Idle", "Follow", "Orbit", "Walk Towards" };

        // Settings, on the main client. They ride along with every state message, so bots never keep their own
        public static int Mode;
        public static int Radius = 3;
        public static int OrbitSpeed = 3;
        public static int WalkSpeed = 4;
        public static int FireDelay = 5; // tenths of a second
        public static bool CopyMicrophone;
        public static bool LaunchProjectiles;
        public static bool AutoJoinRoom = true;

        public static bool Enabled { get; private set; }
        public static bool IsMain => XRSettings.isDeviceActive;

        [Serializable]
        private class State
        {
            public Vector3 pos;
            public Vector3 forward;
            public Vector3 aimPos;
            public Vector3 aim;
            public int mode, radius, orbitSpeed, walkSpeed, fireDelay, projectile;
            public bool fire, mic;
            public string room;
        }

        [Serializable]
        private class SyncJoin
        {
            public string room;
            public long at; // UTC ticks, every client reads the same clock on this machine
        }

        [Serializable]
        private class Slot
        {
            public int i, n;
        }

        // Anything that touches Unity or the game is handled on the main thread, so the socket threads only queue text
        private static readonly ConcurrentQueue<string> incoming = new ConcurrentQueue<string>();

        #region Lifecycle
        public static void Enable()
        {
            if (Enabled) return;
            Enabled = true;

            if (IsMain)
                Host.Start();
            else
                Bot.Start();
        }

        public static void Disable()
        {
            if (!Enabled) return;
            Enabled = false;

            Host.Stop();
            Bot.Stop();
            RemoveMicProcessors();

            while (incoming.TryDequeue(out _)) { }
            SetStatus(null);
        }

        public static void Tick()
        {
            if (!Enabled) return;

            if (IsMain)
                Host.Tick();
            else
                Bot.Tick();
        }

        // Sent once with the next state, so the bots go to this room and then stay free to move on
        public static void JoinMyRoom() => Host.Room = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name : null;
        // Every bot leaves its room now, then all of them join at the same instant
        public static void SyncJoinMyRoom()
        {
            if (!PhotonNetwork.InRoom) return;

            Host.Broadcast("{\"t\":\"sync\",\"d\":" + JsonUtility.ToJson(new SyncJoin { room = PhotonNetwork.CurrentRoom.Name, at = DateTime.UtcNow.AddSeconds(3).Ticks }) + "}");
        }

        public static void DisconnectBots() => Host.Broadcast("{\"t\":\"leave\"}");

        private static void SetStatus(string text)
        {
            Module status = Manager.GetIndex("Photon Bots Status");
            if (status != null)
                status.displayName = text ?? "Photon Bots are off";
        }

        private static void RemoveMicProcessors()
        {
            Voices voices = Voices.Get();
            voices.PostProcessors.Remove(MicProcessor);
        }
        #endregion

        #region Frames
        // Minimal RFC 6455 framing: the host only needs to send frames and read (masked) frames from a bot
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
                public readonly SemaphoreSlim writeLock = new SemaphoreSlim(1, 1);
            }

            private static TcpListener listener;
            private static CancellationTokenSource cts;
            private static readonly List<Connection> connections = new List<Connection>();
            private static float nextSend;
            private static int lastCount = -1;
            // Audio the microphone tap collected (16 kHz mono, 16 bit) waiting to be sent from the main thread
            private static readonly List<byte> pendingAudio = new List<byte>();
            private static float micPhase;

            public static string Room;

            public static void Start()
            {
                try
                {
                    cts = new CancellationTokenSource();
                    listener = new TcpListener(IPAddress.Loopback, Port);
                    listener.Start(8);
                    _ = AcceptLoop(cts.Token);
                    Logs.Log($"Photon Bots: listening on 127.0.0.1:{Port}");
                }
                catch (Exception e)
                {
                    listener = null;
                    Logs.LogError($"Photon Bots: could not listen on port {Port} (another main client may be running): {e.Message}");
                }
            }

            public static void Stop()
            {
                try { cts?.Cancel(); } catch { /* already stopped */ }
                try { listener?.Stop(); } catch { /* already stopped */ }
                listener = null;

                lock (connections)
                {
                    foreach (Connection connection in connections)
                        try { connection.client.Close(); } catch { /* already closed */ }
                    connections.Clear();
                }

                lastCount = -1;
                lock (pendingAudio) pendingAudio.Clear();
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
                catch (Exception) { /* listener stopped */ }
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

                    lastCount = -1; // everyone gets their slot again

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

                        if (length > 65536) break; // bots only ever send tiny messages

                        if (masked && !await ReadExact(connection.stream, mask, 4, token)) break;

                        byte[] payload = new byte[length];
                        if (length > 0 && !await ReadExact(connection.stream, payload, (int)length, token)) break;

                        if (opcode == 0x8) break;
                        if (opcode == 0x9) _ = Send(connection, Frame(0xA, payload, payload.Length), true);
                    }
                }
                catch (Exception) { /* connection dropped */ }
                finally
                {
                    lock (connections) connections.Remove(connection);
                    lastCount = -1;
                    try { client.Close(); } catch { /* already closed */ }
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

                // A web page can open sockets to localhost too, and browsers always send an Origin. The bots never do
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

            // A bot that cannot keep up simply misses a frame: only the newest state matters
            private static async Task Send(Connection connection, byte[] frame, bool wait = false)
            {
                if (!await connection.writeLock.WaitAsync(wait ? 200 : 0)) return;
                try { await connection.stream.WriteAsync(frame, 0, frame.Length); }
                catch (Exception) { try { connection.client.Close(); } catch { /* already closed */ } }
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

            // The microphone as it leaves this client, on the audio thread
            private static void TapMicrophone(float[] buffer)
            {
                Voices voices = Voices.Get();
                int channels = Mathf.Max(1, voices.Channels);
                float step = voices.OutputRate / 16000f;

                lock (pendingAudio)
                {
                    if (pendingAudio.Count > 16000 * 2) // a second of backlog means nobody is listening
                        pendingAudio.Clear();

                    for (int i = 0; i + channels <= buffer.Length; i += channels)
                    {
                        micPhase += 1f;
                        if (micPhase < step) continue;
                        micPhase -= step;

                        float sample = 0f;
                        for (int c = 0; c < channels; c++) sample += buffer[i + c];
                        short pcm = (short)(Mathf.Clamp(sample / channels, -1f, 1f) * 32767f);
                        pendingAudio.Add((byte)pcm);
                        pendingAudio.Add((byte)(pcm >> 8));
                    }
                }
            }

            public static void Tick()
            {
                int count;
                lock (connections) count = connections.Count;

                if (count != lastCount)
                {
                    lastCount = count;
                    SendSlots();
                }

                SetStatus(listener == null
                    ? "Port in use, is another main client running?"
                    : count == 0 ? "No bots connected, launch the menu on PC" : $"{count} bot{(count == 1 ? "" : "s")} connected");

                Voices voices = Voices.Get();
                if (CopyMicrophone && count > 0)
                {
                    voices.PostProcessors[MicProcessor] = TapMicrophone;

                    byte[] chunk = null;
                    lock (pendingAudio)
                    {
                        if (pendingAudio.Count >= 640)
                        {
                            chunk = pendingAudio.ToArray();
                            pendingAudio.Clear();
                        }
                    }

                    if (chunk != null)
                        SendAll(Frame(0x2, chunk, chunk.Length));
                }
                else
                {
                    voices.PostProcessors.Remove(MicProcessor);
                    lock (pendingAudio) pendingAudio.Clear();
                }

                if (Time.unscaledTime < nextSend || count == 0) return;
                nextSend = Time.unscaledTime + 0.05f;

                Transform hand = References.RightHand;
                Vector3 forward = References.HeadCollider.transform.forward;
                forward.y = 0f;

                State state = new State
                {
                    pos = References.BodyCollider.transform.position,
                    forward = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward,
                    aimPos = hand.position,
                    aim = hand.forward,
                    mode = Mode, radius = Radius, orbitSpeed = OrbitSpeed, walkSpeed = WalkSpeed, fireDelay = FireDelay,
                    projectile = Projectile.ProjectileMode,
                    fire = LaunchProjectiles,
                    mic = CopyMicrophone,
                    room = Room ?? (AutoJoinRoom && PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name : null)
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
            private static float nextFire;
            private static float nextJoin;
            private static SyncJoin pendingSync;

            // Microphone from the main client, 16 kHz mono, waiting for the audio thread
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
                try { cts?.Cancel(); } catch { /* already stopped */ }
                try { socket?.Abort(); } catch { /* already closed */ }

                socket = null;
                connected = false;
                state = null;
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
                    catch (Exception) { /* the main client is not up yet */ }

                    connected = false;
                    try { socket?.Abort(); } catch { /* already closed */ }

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

                    if (micQueue.Count > 16000 * 0.4f) // behind by now, skip ahead instead of lagging forever
                    {
                        micQueue.RemoveRange(0, micQueue.Count - (int)(16000 * 0.15f));
                        readPos = 0f;
                    }
                }
            }

            // Replaces what this client's microphone would send with the main client's, on the audio thread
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
                    // {"t":"kind","d":{...}} or {"t":"leave"}
                    int kindStart = text.IndexOf("\"t\":\"", StringComparison.Ordinal) + 5;
                    if (kindStart < 5) return;
                    string kind = text.Substring(kindStart, text.IndexOf('"', kindStart) - kindStart);

                    int dataStart = text.IndexOf("\"d\":", StringComparison.Ordinal);
                    string data = dataStart >= 0 ? text.Substring(dataStart + 4, text.Length - dataStart - 5) : null;

                    switch (kind)
                    {
                        case "state": state = JsonUtility.FromJson<State>(data); break;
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

            public static void Tick()
            {
                while (incoming.TryDequeue(out string text))
                    Handle(text);

                SetStatus(connected ? "Connected to the main client" : "Looking for the main client...");

                State s = state;
                Voices voices = Voices.Get();
                if (!connected || s == null)
                {
                    voices.PostProcessors.Remove(MicProcessor);
                    return;
                }

                if (s.mic) voices.PostProcessors[MicProcessor] = PlayMicrophone;
                else voices.PostProcessors.Remove(MicProcessor);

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
                    return;

                Move(s);
                Fire(s);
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

            private static void Move(State s)
            {
                int n = Mathf.Max(1, slot.n);
                Vector3 current = References.LocalRig.transform.position;
                Vector3 target = current;
                Vector3 right = Vector3.Cross(Vector3.up, s.forward);

                switch (s.mode)
                {
                    case 1: // Follow: a row behind the main client, one arm's reach apart
                        target = s.pos - s.forward * Mathf.Max(1, s.radius) + right * ((slot.i - (n - 1) / 2f) * 1f);
                        break;
                    case 2: // Orbit: spread evenly around, turning with the speed setting
                        float angle = Time.time * s.orbitSpeed * 0.5f + Mathf.PI * 2f * slot.i / n;
                        target = s.pos + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Mathf.Max(1, s.radius);
                        target.y = s.pos.y;
                        break;
                    case 3: // Walk Towards: straight at them at walking speed, stopping a step away
                        Vector3 flat = s.pos - current;
                        flat.y = 0f;
                        if (flat.magnitude > 1.2f)
                            target = current + flat.normalized * Mathf.Min(flat.magnitude, s.walkSpeed * Time.deltaTime);
                        break;
                    default:
                        return;
                }

                if (s.mode == 3)
                    target.y = current.y; // gravity stays in charge
                else
                    target = Vector3.Lerp(current, target, 1f - Mathf.Exp(-8f * Time.deltaTime));

                LocalPlayer.TeleportPlayer(target, s.mode == 3);
            }

            private static void Fire(State s)
            {
                if (!s.fire || Time.unscaledTime < nextFire) return;
                nextFire = Time.unscaledTime + Mathf.Max(1, s.fireDelay) / 10f;

                Projectile.ProjectileMode = s.projectile;
                ThrowableProjectiles.ProjectileEntry entry = ThrowableProjectiles.GetPreferredProjectileEntry();
                if (entry == null) return;

                Vector3 velocity = References.Player.RigidbodyVelocity + s.aim.normalized * Projectile.ShootStrength;
                Projectile.SendProjectile(entry, References.LocalRig.rightHandTransform.position, velocity, Projectile.CalculateProjectileColor());
            }
        }
        #endregion
    }
}
