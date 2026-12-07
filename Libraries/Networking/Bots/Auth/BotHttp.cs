/*
 * ii's Stupid Menu  Libraries/Networking/Bots/Auth/BotHttp.cs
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
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace iiMenu.Libraries.Networking.Bots.Auth
{
    /// <summary>
    /// Minimal coroutine HTTP helper for the bot auth chain. Every request mirrors
    /// the game's Unity client identity, because the real backend rejects callers
    /// that do not look like UnityWebRequest.
    /// </summary>
    public static class BotHttp
    {
        public const string UnityUserAgent = "UnityPlayer/6000.2.9f1 (UnityWebRequest/1.0, libcurl/8.10.1-DEV)";
        public const string UnityVersion = "6000.2.9f1";

        public sealed class Response
        {
            public long Status;
            public bool Ok;
            public string Text;
            public string Error;

            public bool TryJson<T>(out T value)
            {
                value = default;
                if (string.IsNullOrEmpty(Text)) return false;
                try { value = Valve.Newtonsoft.Json.JsonConvert.DeserializeObject<T>(Text); return true; }
                catch { return false; }
            }
        }

        public static IEnumerator Post(string url, string jsonBody, Dictionary<string, string> headers, Action<Response> done, int timeoutSeconds = 30)
        {
            byte[] raw = Encoding.UTF8.GetBytes(jsonBody ?? "{}");
            using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(raw);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = timeoutSeconds;
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("User-Agent", UnityUserAgent);
                request.SetRequestHeader("X-Unity-Version", UnityVersion);

                if (headers != null)
                    foreach (KeyValuePair<string, string> h in headers)
                        if (!string.IsNullOrEmpty(h.Value))
                            request.SetRequestHeader(h.Key, h.Value);

                yield return request.SendWebRequest();

                done?.Invoke(new Response
                {
                    Status = request.responseCode,
                    Ok = request.result == UnityWebRequest.Result.Success,
                    Text = request.downloadHandler?.text,
                    Error = request.error
                });
            }
        }

        public static IEnumerator Get(string url, Dictionary<string, string> headers, Action<Response> done, int timeoutSeconds = 30)
        {
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = timeoutSeconds;
                request.SetRequestHeader("User-Agent", UnityUserAgent);
                request.SetRequestHeader("X-Unity-Version", UnityVersion);

                if (headers != null)
                    foreach (KeyValuePair<string, string> h in headers)
                        if (!string.IsNullOrEmpty(h.Value))
                            request.SetRequestHeader(h.Key, h.Value);

                yield return request.SendWebRequest();

                done?.Invoke(new Response
                {
                    Status = request.responseCode,
                    Ok = request.result == UnityWebRequest.Result.Success,
                    Text = request.downloadHandler?.text,
                    Error = request.error
                });
            }
        }
    }
}
