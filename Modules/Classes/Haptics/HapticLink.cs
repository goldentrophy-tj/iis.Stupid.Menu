/*
 * ii's Stupid Menu  Modules/Classes/Haptics/HapticLink.cs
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
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Valve.Newtonsoft.Json;

namespace iiMenu.Modules.Classes.Haptics
{
    /// <summary>Talks to the bHaptics Player on this PC over the WebSocket of their first SDK, which takes any app without an account or a key.</summary>
    public static class HapticLink
    {
        public enum Link { Off, Connecting, NoPlayer, Ready }

        private const int RetryMilliseconds = 10000, MostWaiting = 4;
        public const string Address = "ws://127.0.0.1:15881/v2/feedbacks?app_id=iis_Stupid_Menu&app_name=iis_Stupid_Menu";

        private static volatile Link state;
        private static volatile string[] devices = Array.Empty<string>();
        private static volatile BlockingCollection<string> outgoing;
        private static CancellationTokenSource cts;

        public static Link State => state;
        /// <summary>The positions of the gear that is turned on, with the names the Player uses for them.</summary>
        public static string[] Devices => devices;

        public static void Start()
        {
            if (cts != null)
                return;
            state = Link.Connecting;
            cts = new CancellationTokenSource();
            CancellationToken token = cts.Token;
            Task.Run(() => ConnectLoop(token));
        }

        public static void Stop()
        {
            cts?.Cancel();
            cts = null;
            outgoing = null;
            devices = Array.Empty<string>();
            state = Link.Off;
        }

        public static void Send(string message)
        {
            try { outgoing?.TryAdd(message); }
            catch (Exception) { }
        }

        private static async Task ConnectLoop(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                using (ClientWebSocket ws = new ClientWebSocket())
                    try
                    {
                        await ws.ConnectAsync(new Uri(Address), token);
                        await Talk(ws, token);
                    }
                    catch (Exception) { }

                if (token.IsCancellationRequested)
                    return;
                devices = Array.Empty<string>();
                state = Link.NoPlayer;
                try { await Task.Delay(RetryMilliseconds, token); }
                catch (Exception) { return; }
            }
        }

        private static async Task Talk(ClientWebSocket ws, CancellationToken token)
        {
            using BlockingCollection<string> queue = new BlockingCollection<string>(MostWaiting);
            using CancellationTokenSource done = CancellationTokenSource.CreateLinkedTokenSource(token);
            token.ThrowIfCancellationRequested();
            outgoing = queue;
            state = Link.Ready;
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
                        if (message.Length > 1 << 20)
                            return;
                    } while (!part.EndOfMessage);

                    string[] found = ReadDevices(Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length));
                    if (found != null && !token.IsCancellationRequested)
                        devices = found;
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
                foreach (string text in queue.GetConsumingEnumerable(token))
                    await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(text)), WebSocketMessageType.Text, true, token);
            }
            catch (Exception) { }
        }

        /// <summary>The gear in an answer of the Player, or null when it has none or makes no sense. It sends many of these, so this stops at the list.</summary>
        public static string[] ReadDevices(string answer)
        {
            try
            {
                using JsonTextReader reader = new JsonTextReader(new StringReader(answer));
                while (reader.Read())
                {
                    if (reader.TokenType != JsonToken.PropertyName || reader.Depth != 1 || (string)reader.Value != "ConnectedPositions")
                        continue;
                    if (!reader.Read() || reader.TokenType != JsonToken.StartArray)
                        return null;
                    List<string> found = new List<string>();
                    while (reader.Read() && reader.TokenType == JsonToken.String && found.Count < 32)
                        found.Add((string)reader.Value);
                    return reader.TokenType == JsonToken.EndArray ? found.ToArray() : null;
                }
            }
            catch (Exception) { }
            return null;
        }
    }
}
