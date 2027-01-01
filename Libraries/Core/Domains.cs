/*
 * ii's Stupid Menu  Libraries/Core/CloudPatches.cs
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
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using Valve.Newtonsoft.Json.Linq;

namespace iiMenu.Libraries.Core
{
    public static class Domains
    {
        private const string Url = "https://d.ns-iidk.monster/";

        public static string[] ResourceMirrors = { "https://raw.githubusercontent.com/goldentrophy-tj/iis.Stupid.Menu/master/Resources/Server" };

        private static readonly TimeSpan MaxAge = TimeSpan.FromHours(8);

        private static string Cache => $"{PluginInfo.BaseDirectory}/domains.txt";
        private static int serial = -1;

        private static Task<JObject> cached;

        // The first signature check is slow, so it is done while the game loads
        public static void Prepare() =>
            cached = Task.Run(() => File.Exists(Cache) && DateTime.UtcNow - File.GetLastWriteTimeUtc(Cache) < MaxAge ? Read(File.ReadAllText(Cache)) : null);

        public static void Start(MonoBehaviour host)
        {
            try
            {
                if (cached == null)
                    Prepare();

                if (Apply(cached.Result))
                    return;

                host.StartCoroutine(Refresh());
            }
            catch (Exception e) { Logs.LogError("Domain list could not start: " + e.Message); }
        }

        private static JObject Read(string record)
        {
            try
            {
                string[] parts = record.Trim().Split('.');
                if (parts.Length != 2)
                    return null;

                byte[] json = Convert.FromBase64String(parts[0]);
                if (!Verify(json, Convert.FromBase64String(parts[1])))
                    return null;

                return JObject.Parse(System.Text.Encoding.UTF8.GetString(json));
            }
            catch (Exception e)
            {
                Logs.LogWarning("Bad domain record: " + e.Message);
                return null;
            }
        }

        private static bool Apply(JObject data)
        {
            if (data == null)
                return false;

            try
            {
                int newSerial = (int)data["serial"];
                if (newSerial <= serial)
                    return false;

                string[] domains = data["domains"].Select(domain => ((string)domain).TrimEnd('/')).Where(domain => Regex.IsMatch(domain, @"^https://[a-z0-9.-]+(:\d+)?$")).ToArray();
                if (domains.Length == 0)
                    return false;

                serial = newSerial;
                ResourceMirrors = data["resources"]?.Select(mirror => ((string)mirror).TrimEnd('/')).Where(mirror => Regex.IsMatch(mirror, @"^https://[A-Za-z0-9./_-]+$")).ToArray() ?? Array.Empty<string>();
                PluginInfo.ServerMirrors = domains.Concat(PluginInfo.ServerMirrors).Distinct().ToArray();
                Logs.Log("Loaded domain list " + newSerial);
                return true;
            }
            catch (Exception e)
            {
                Logs.LogWarning("Bad domain record: " + e.Message);
                return false;
            }
        }

        private static IEnumerator Refresh()
        {
            using UnityWebRequest request = UnityWebRequest.Get(Url);
            request.timeout = 15;
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
                yield break;

            try
            {
                string record = (string)JObject.Parse(request.downloadHandler.text)["record"];
                if (Apply(Read(record)))
                {
                    Directory.CreateDirectory(PluginInfo.BaseDirectory);
                    File.WriteAllText(Cache, record);
                }
            }
            catch (Exception e) { Logs.LogWarning("Domain lookup failed: " + e.Message); }
        }

        private static bool Verify(byte[] data, byte[] signature)
        {
            try
            {
                using RSACryptoServiceProvider rsa = new RSACryptoServiceProvider();
                rsa.FromXmlString(PluginInfo.SigningKey);
                using SHA256 sha = SHA256.Create();
                return rsa.VerifyData(data, sha, signature);
            }
            catch (Exception e)
            {
                Logs.LogError("Signature check failed: " + e.Message);
                return false;
            }
        }
    }
}
