/*
 * ii's Stupid Menu  Libraries/Networking/Bots/Auth/MothershipAuth.cs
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
using System.Linq;
using Valve.Newtonsoft.Json.Linq;

namespace iiMenu.Libraries.Networking.Bots.Auth
{
    /// <summary>
    /// Mothership player auth (the step the game runs before PlayFab):
    ///   GET  /v2/player/client/auth/begin/STEAM     -> { Nonce }
    ///   Steam webapi ticket for that nonce
    ///   POST /v2/player/client/auth/complete/STEAM  -> Token + PlayerId
    /// The resulting token is required by CachePlayFabId and the Photon auth dict.
    /// </summary>
    public static class MothershipAuth
    {
        public sealed class BeginResult
        {
            public bool Ok;
            public string Nonce;
            public string Error;
        }

        public sealed class CompleteResult
        {
            public bool Ok;
            public string Token;
            public string PlayerId;
            public string Error;
        }

        private static readonly string SessionId = Guid.NewGuid().ToString();

        private static Dictionary<string, string> Headers(MothershipConfig cfg) => new Dictionary<string, string>
        {
            ["x-mothership-title-id"] = cfg.TitleId,
            ["x-mothership-env-id"] = cfg.EnvId,
            ["x-mothership-deployment-id"] = cfg.DeploymentId,
            ["x-mothership-session-id"] = SessionId,
            ["x-mothership-accept-language"] = "en"
        };

        public static IEnumerator Begin(MothershipConfig cfg, Action<BeginResult> done)
        {
            BeginResult result = null;
            yield return BotHttp.Get($"{cfg.Base}/v2/player/client/auth/begin/STEAM", Headers(cfg), response =>
            {
                if (string.IsNullOrEmpty(response.Text))
                {
                    result = new BeginResult { Error = response.Error ?? "empty response" };
                    return;
                }

                JObject json;
                try { json = JObject.Parse(response.Text); }
                catch { result = new BeginResult { Error = "invalid json" }; return; }

                if (!response.Ok)
                {
                    result = new BeginResult { Error = $"mothership begin {response.Status}" };
                    return;
                }

                string nonce = DeepFind(json, k => k.ToLowerInvariant() == "nonce");
                result = nonce != null
                    ? new BeginResult { Ok = true, Nonce = nonce }
                    : new BeginResult { Error = "no nonce in response" };
            });

            done?.Invoke(result ?? new BeginResult { Error = "no response" });
        }

        public static IEnumerator Complete(MothershipConfig cfg, string nonce, string ticketHex, Action<CompleteResult> done)
        {
            var body = new JObject { ["Nonce"] = nonce, ["SteamTicket"] = ticketHex };

            CompleteResult result = null;
            yield return BotHttp.Post($"{cfg.Base}/v2/player/client/auth/complete/STEAM", body.ToString(Valve.Newtonsoft.Json.Formatting.None), Headers(cfg), response =>
            {
                if (string.IsNullOrEmpty(response.Text))
                {
                    result = new CompleteResult { Error = response.Error ?? "empty response" };
                    return;
                }

                JObject json;
                try { json = JObject.Parse(response.Text); }
                catch { result = new CompleteResult { Error = "invalid json" }; return; }

                if (!response.Ok)
                {
                    result = new CompleteResult { Error = $"mothership complete {response.Status}" };
                    return;
                }

                string token = json.Value<string>("Token")
                               ?? DeepFind(json, k => new[] { "token", "access_token", "session_token" }.Contains(k.ToLowerInvariant()));
                string playerId = json.Value<string>("PlayerId")
                                  ?? DeepFind(json, k => new[] { "playerid", "player_id", "mothershipid", "mothership_id", "mothership_player_id", "mothershipplayerid" }.Contains(k.ToLowerInvariant()));

                result = token != null
                    ? new CompleteResult { Ok = true, Token = token, PlayerId = playerId }
                    : new CompleteResult { Error = "no token in response" };
            });

            done?.Invoke(result ?? new CompleteResult { Error = "no response" });
        }

        // Recursively finds the first string/number value whose key matches the predicate.
        private static string DeepFind(JToken token, Func<string, bool> keyPredicate, int depth = 0)
        {
            if (token == null || depth > 6)
                return null;

            if (token is JObject obj)
            {
                foreach (JProperty prop in obj.Properties())
                {
                    if (keyPredicate(prop.Name) && (prop.Value.Type == JTokenType.String || prop.Value.Type == JTokenType.Integer))
                        return prop.Value.ToString();
                }
                foreach (JProperty prop in obj.Properties())
                {
                    string found = DeepFind(prop.Value, keyPredicate, depth + 1);
                    if (found != null) return found;
                }
            }
            else if (token is JArray arr)
            {
                foreach (JToken item in arr)
                {
                    string found = DeepFind(item, keyPredicate, depth + 1);
                    if (found != null) return found;
                }
            }

            return null;
        }
    }

    /// <summary>Mothership endpoint settings, read from the running game.</summary>
    public sealed class MothershipConfig
    {
        public string Base;
        public string TitleId;
        public string EnvId;
        public string DeploymentId;
    }
}
