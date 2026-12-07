/*
 * ii's Stupid Menu  Libraries/Networking/Bots/Auth/PlayFabAuth.cs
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
using Valve.Newtonsoft.Json.Linq;

namespace iiMenu.Libraries.Networking.Bots.Auth
{
    /// <summary>
    /// PlayFab LoginWithSteam, mirroring PlayFabAuthenticator.AuthenticateWithPlayFab.
    /// Gives a SessionTicket + PlayFabId for the bot account, used by the Photon
    /// custom auth and the CachePlayFabId call.
    /// </summary>
    public static class PlayFabAuth
    {
        private const string Sdk = "UnitySDK-2.87.200602";

        public sealed class Result
        {
            public bool Ok;
            public string SessionTicket;
            public string PlayFabId;
            public bool NewlyCreated;
            public string Error;
        }

        public static IEnumerator LoginWithSteam(string titleId, string steamTicketHex, Action<Result> done)
        {
            string url = $"https://{titleId}.playfabapi.com/Client/LoginWithSteam?sdk={Sdk}";

            var body = new JObject
            {
                ["TitleId"] = titleId,
                ["SteamTicket"] = steamTicketHex,
                ["CreateAccount"] = true
            };

            var headers = new Dictionary<string, string>
            {
                ["X-PlayFabSDK"] = Sdk,
                ["X-ReportErrorAsSuccess"] = "true"
            };

            Result result = null;
            yield return BotHttp.Post(url, body.ToString(Valve.Newtonsoft.Json.Formatting.None), headers, response =>
            {
                result = Parse(response);
            });

            done?.Invoke(result ?? new Result { Error = "no response" });
        }

        private static Result Parse(BotHttp.Response response)
        {
            if (string.IsNullOrEmpty(response.Text))
                return new Result { Error = response.Error ?? "empty response" };

            JObject json;
            try { json = JObject.Parse(response.Text); }
            catch { return new Result { Error = "invalid json: " + Trim(response.Text) }; }

            int code = json.Value<int?>("code") ?? -1;
            if (!response.Ok || code != 200)
                return new Result { Error = json.Value<string>("errorMessage") ?? response.Error ?? $"PlayFab {response.Status}" };

            JToken data = json["data"];
            return new Result
            {
                Ok = true,
                SessionTicket = data?.Value<string>("SessionTicket"),
                PlayFabId = data?.Value<string>("PlayFabId"),
                NewlyCreated = data?.Value<bool?>("NewlyCreated") ?? false
            };
        }

        private static string Trim(string s) => s.Length <= 200 ? s : s.Substring(0, 200);
    }
}
