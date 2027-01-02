/*
 * ii's Stupid Menu  Libraries/Networking/WebInterface.cs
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

using iiMenu.Frontend.Classes.Themes;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Frontend.Classes;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Modules;
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Valve.Newtonsoft.Json;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Libraries.Networking
{
    public static class WebInterface
    {
        private static readonly string[] Assets = { "index.html", "style.css", "app.js" };

        private static readonly Dictionary<string, (string type, byte[] data)> files = new Dictionary<string, (string, byte[])>();
        private static readonly ConcurrentQueue<Action> mainThread = new ConcurrentQueue<Action>();

        private static TcpListener listener;
        private static Coroutine pump;
        private static int generation;
        private static bool enabled;
        private static string key = "";
        private static volatile string menuJson = "{\"categories\":[]}";
        private static volatile string stateJson = "{}";

        public static void Enable()
        {
            if (enabled) return;

            enabled = true;
            int mine = ++generation;
            pump = Coroutines.instance.StartCoroutine(Pump());
            Task.Run(() => Start(mine));
        }

        public static void Disable()
        {
            if (!enabled) return;

            enabled = false;
            generation++;

            try { listener?.Stop(); } catch { /* already closed */ }
            listener = null;

            if (pump != null && Coroutines.instance != null)
                Coroutines.instance.StopCoroutine(pump);
            pump = null;

            while (mainThread.TryDequeue(out _)) { }
            Notifications.SendFormat("purple", "WEB", "Web Interface stopped.");
        }

        private static string Download(string name)
        {
            string local = $"{PluginInfo.BaseDirectory}/WebInterface/{name}";
            if (File.Exists(local))
                return File.ReadAllText(local);

            // Runs on a worker thread, so the request is started on the main thread and awaited here.
            TaskCompletionSource<string> result = new TaskCompletionSource<string>();
            mainThread.Enqueue(() => iiMenu.Core.Security.GetHttp($"{PluginInfo.ServerResourcePath}/WebInterface/{name}", result.SetResult, e => result.SetException(e)));
            return result.Task.GetAwaiter().GetResult();
        }

        private static string ContentType(string name) =>
            name.EndsWith(".html") ? "text/html; charset=utf-8" : name.EndsWith(".css") ? "text/css; charset=utf-8" : "application/javascript; charset=utf-8";

        private static void Start(int mine)
        {
            try
            {
                foreach (string asset in Assets)
                    files["/" + asset] = (ContentType(asset), Encoding.UTF8.GetBytes(Download(asset)));

                files["/"] = files["/index.html"];

                byte[] random = new byte[16];
                using (RandomNumberGenerator generator = RandomNumberGenerator.Create())
                    generator.GetBytes(random);
                key = BitConverter.ToString(random).Replace("-", "").ToLowerInvariant();

                TcpListener server = new TcpListener(IPAddress.Any, 0);
                server.Start();

                if (mine != generation)
                {
                    server.Stop();
                    return;
                }

                listener = server;
                int port = ((IPEndPoint)server.LocalEndpoint).Port;
                string url = $"http://{LocalAddress()}:{port}/?t={key}";

                new Thread(() => Accept(server, mine)) { IsBackground = true, Name = "WebInterface" }.Start();

                mainThread.Enqueue(() =>
                {
                    Notifications.SendFormat("purple", "WEB", $"Web Interface is running at <color=green>{url}</color>, open it on any device on this network.");
                    try { Application.OpenURL(url); }
                    catch (Exception exception) { Logs.Log($"Could not open the web interface: {exception.Message}"); }
                });
            }
            catch (Exception exception)
            {
                Logs.Log($"Web interface failed to start: {exception}");
                mainThread.Enqueue(() =>
                {
                    Notifications.SendFormat("red", "ERROR", "Web Interface failed to start: " + exception.Message);
                    enabled = false;
                    Manager.GetIndex("Web Interface")?.SetEnabled(false);
                });
            }
        }

        private static string LocalAddress()
        {
            string fallback = "127.0.0.1";

            foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus != OperationalStatus.Up || adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                    continue;

                foreach (UnicastIPAddressInformation info in adapter.GetIPProperties().UnicastAddresses)
                {
                    if (info.Address.AddressFamily != AddressFamily.InterNetwork)
                        continue;

                    string text = info.Address.ToString();
                    if (text.StartsWith("192.168."))
                        return text;

                    if (text.StartsWith("10.") || text.StartsWith("172."))
                        fallback = text;
                }
            }

            return fallback;
        }

        private const int MaxConnections = 8;
        private static int openConnections;

        private static void Accept(TcpListener server, int mine)
        {
            while (mine == generation)
            {
                try
                {
                    TcpClient client = server.AcceptTcpClient();
                    if (Interlocked.Increment(ref openConnections) > MaxConnections)
                    {
                        Interlocked.Decrement(ref openConnections);
                        client.Close();
                        continue;
                    }

                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        try { Handle(client); }
                        finally { Interlocked.Decrement(ref openConnections); }
                    });
                }
                catch
                {
                    return;
                }
            }
        }

        private static string Header(Dictionary<string, string> headers, string name) =>
            headers.TryGetValue(name, out string value) ? value : "";

        private static bool KeyMatches(string given)
        {
            if (given == null || given.Length != key.Length) return false;

            int difference = 0;
            for (int i = 0; i < key.Length; i++)
                difference |= given[i] ^ key[i];

            return difference == 0;
        }

        private static void Handle(TcpClient client)
        {
            using (client)
            {
                try
                {
                    client.ReceiveTimeout = 4000;
                    client.SendTimeout = 4000;
                    NetworkStream stream = client.GetStream();

                    byte[] buffer = new byte[16384];
                    int length = 0;
                    System.Diagnostics.Stopwatch deadline = System.Diagnostics.Stopwatch.StartNew();
                    // The read timeout is per read, so a client sending one byte at a time would hold this thread forever without this
                    while (length < buffer.Length && deadline.ElapsedMilliseconds < 5000)
                    {
                        int read = stream.Read(buffer, length, buffer.Length - length);
                        if (read <= 0) break;
                        length += read;
                        if (Encoding.ASCII.GetString(buffer, Math.Max(0, length - read - 3), Math.Min(length, read + 3)).Contains("\r\n\r\n")) break;
                    }

                    string[] lines = Encoding.ASCII.GetString(buffer, 0, length).Split(new[] { "\r\n" }, StringSplitOptions.None);
                    string[] request = lines[0].Split(' ');
                    if (request.Length < 2) return;

                    Dictionary<string, string> headers = new Dictionary<string, string>();
                    foreach (string line in lines.Skip(1))
                    {
                        int colon = line.IndexOf(':');
                        if (colon > 0) headers[line.Substring(0, colon).Trim().ToLowerInvariant()] = line.Substring(colon + 1).Trim();
                    }

                    string method = request[0], target = request[1];
                    int mark = target.IndexOf('?');
                    string path = mark < 0 ? target : target.Substring(0, mark);
                    Dictionary<string, string> query = new Dictionary<string, string>();
                    if (mark >= 0)
                        foreach (string pair in target.Substring(mark + 1).Split('&'))
                        {
                            int equals = pair.IndexOf('=');
                            if (equals > 0) query[pair.Substring(0, equals)] = Uri.UnescapeDataString(pair.Substring(equals + 1).Replace('+', ' '));
                        }

                    if (path.StartsWith("/api/"))
                    {
                        if (!KeyMatches(Header(headers, "x-key")))
                        {
                            Respond(stream, 401, "text/plain", "Unauthorized");
                            return;
                        }

                        Api(stream, method, path, query);
                        return;
                    }

                    if (method == "GET" && files.TryGetValue(path, out var file))
                        Respond(stream, 200, file.type, file.data);
                    else
                        Respond(stream, 404, "text/plain", "Not found");
                }
                catch (Exception exception)
                {
                    Logs.Debug(exception);
                }
            }
        }

        private static void Api(NetworkStream stream, string method, string path, Dictionary<string, string> query)
        {
            query.TryGetValue("name", out string name);

            switch (method + " " + path)
            {
                case "GET /api/menu":
                    Respond(stream, 200, "application/json", menuJson);
                    return;

                case "GET /api/state":
                    Respond(stream, 200, "application/json", stateJson);
                    return;

                case "POST /api/toggle":
                    if (string.IsNullOrEmpty(name)) break;
                    mainThread.Enqueue(() => Manager.Toggle(name));
                    Respond(stream, 200, "application/json", "{\"ok\":true}");
                    return;

                case "POST /api/step":
                    if (string.IsNullOrEmpty(name)) break;
                    bool up = !query.TryGetValue("dir", out string dir) || dir != "-1";
                    mainThread.Enqueue(() => Manager.ToggleIncremental(name, up));
                    Respond(stream, 200, "application/json", "{\"ok\":true}");
                    return;
            }

            Respond(stream, 400, "text/plain", "Bad request");
        }

        private static void Respond(NetworkStream stream, int status, string type, string body) =>
            Respond(stream, status, type, Encoding.UTF8.GetBytes(body));

        private static void Respond(NetworkStream stream, int status, string type, byte[] body)
        {
            string reason = status == 200 ? "OK" : status == 401 ? "Unauthorized" : status == 404 ? "Not Found" : "Bad Request";
            byte[] head = Encoding.ASCII.GetBytes(
                $"HTTP/1.1 {status} {reason}\r\nContent-Type: {type}\r\nContent-Length: {body.Length}\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n");

            stream.Write(head, 0, head.Length);
            stream.Write(body, 0, body.Length);
        }

        private static IEnumerator Pump()
        {
            float nextState = 0f, nextMenu = 0f;

            while (enabled)
            {
                while (mainThread.TryDequeue(out Action action))
                {
                    try { action(); }
                    catch (Exception exception) { Logs.Debug(exception); }
                }

                if (Time.unscaledTime >= nextMenu && files.Count > 0)
                {
                    nextMenu = Time.unscaledTime + 5f;
                    BuildMenu();
                }

                if (Time.unscaledTime >= nextState)
                {
                    nextState = Time.unscaledTime + 0.25f;
                    stateJson = BuildState();
                }

                yield return null;
            }
        }

        private static readonly HashSet<string> Hidden = new HashSet<string> { "Main", "Temporary Category" };

        private static void BuildMenu()
        {
            var categories = new List<(string name, List<(string n, string d, string t, bool g, bool l, bool i, bool w, bool x)> mods)>();

            foreach (KeyValuePair<string, Module[]> category in Manager.modules)
            {
                if (Hidden.Contains(category.Key)) continue;

                var mods = category.Value
                    .Where(m => m != null && !m.master)
                    .Select(m => (m.name, m.RenderName, m.toolTip ?? "", m.isTogglable, m.label, m.incremental, m.warning, m.detected))
                    .ToList();

                if (mods.Count > 0)
                    categories.Add((category.Key, mods));
            }

            Task.Run(() =>
            {
                try
                {
                    menuJson = JsonConvert.SerializeObject(new Dictionary<string, object>
                    {
                        ["categories"] = categories.Select(category => new Dictionary<string, object>
                        {
                            ["name"] = category.name,
                            ["mods"] = category.mods.Select(m => new
                            {
                                m.n,
                                d = Strings.NoRichtextTags(m.d),
                                t = Strings.NoRichtextTags(m.t),
                                m.g,
                                m.l,
                                m.i,
                                m.w,
                                m.x
                            })
                        })
                    });
                }
                catch (Exception exception) { Logs.Debug(exception); }
            });
        }

        private static string Hex(Color color) => "#" + ColorUtility.ToHtmlStringRGB(color);

        private static string BuildState()
        {
            string retro;
            switch (MenuRetroTheme.Active)
            {
                case RetroStyle.Win98: retro = "98"; break;
                case RetroStyle.WinXP: retro = "xp"; break;
                case RetroStyle.Win7: retro = "7"; break;
                default: retro = ""; break;
            }

            var enabledMods = new List<string>();
            foreach (Module[] list in Manager.modules.Values)
                foreach (Module m in list)
                    if (m != null && m.enabled && !enabledMods.Contains(m.name))
                        enabledMods.Add(m.name);

            return JsonConvert.SerializeObject(new Dictionary<string, object>
            {
                ["enabled"] = enabledMods,
                ["theme"] = new Dictionary<string, object>
                {
                    ["retro"] = retro,
                    ["background"] = Hex(backgroundColor.GetCurrentColor()),
                    ["menu"] = Hex(menuBackgroundColor.GetCurrentColor()),
                    ["button"] = Hex(buttonColors[0].GetCurrentColor()),
                    ["buttonOn"] = Hex(buttonColors[1].GetCurrentColor()),
                    ["text"] = Hex(textColors[0].GetCurrentColor()),
                    ["buttonText"] = Hex(textColors[1].GetCurrentColor())
                },
                ["title"] = "ii's Stupid Menu"
            });
        }
    }
}
