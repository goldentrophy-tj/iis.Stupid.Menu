/*
 * ii's Stupid Menu  Libraries/Language/AIImage.cs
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
using iiMenu.Modules;
using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Valve.Newtonsoft.Json.Linq;
using static iiMenu.Frontend.Prompts;
using Object = UnityEngine.Object;

namespace iiMenu.Libraries.Language
{
    public static class AIImage
    {
        private const string DefaultUrl = "https://image.pollinations.ai/prompt/{prompt}?width=512&height=512&nologo=true&safe=true";

        private static string SettingsPath => $"{PluginInfo.BaseDirectory}/AIImage.json";
        private static GameObject picture;

        public static void Show(string prompt) =>
            Coroutines.instance.StartCoroutine(Generate(prompt, (bytes, texture) =>
            {
                if (picture != null)
                    Object.Destroy(picture);

                Transform head = References.HeadCollider.transform;
                Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
                float scale = References.Player.scale;

                picture = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.Destroy(picture.GetComponent<Collider>());
                picture.transform.position = head.position + forward * (1.5f * scale);
                picture.transform.rotation = Quaternion.LookRotation(forward);
                picture.transform.localScale = new Vector3(1f, (float)texture.height / texture.width, 1f) * (0.8f * scale);

                Material material = picture.GetComponent<Renderer>().material;
                material.shader = GameObj.FindShader("Universal Render Pipeline/Unlit");
                material.color = Color.white;
                material.mainTexture = texture;

                Object.Destroy(picture, 30f);
            }));

        public static void SetBackground(string prompt) =>
            Coroutines.instance.StartCoroutine(Generate(prompt, (bytes, texture) =>
            {
                string path = $"{PluginInfo.BaseDirectory}/CustomBackground.png";
                string backup = $"{PluginInfo.BaseDirectory}/CustomBackground.old.png";
                if (File.Exists(path) && !File.Exists(backup))
                    File.Copy(path, backup);

                File.WriteAllBytes(path, bytes);

                Module mod = Manager.GetIndex("Custom Menu Background");
                if (mod.enabled)
                    Modules.Categories.Settings.CustomMenuBackground();
                else
                    Manager.Toggle(mod.name, true);

                iiMenu.Frontend.Core.ReloadMenu();
            }));

        // A URL with {prompt} in it is fetched as it is, anything else is treated as an OpenAI style image API
        private static IEnumerator Generate(string prompt, Action<byte[], Texture2D> done)
        {
            string url = DefaultUrl, key = null, model = null;
            try
            {
                if (File.Exists(SettingsPath))
                {
                    JObject settings = JObject.Parse(File.ReadAllText(SettingsPath));
                    url = (string)settings["url"] ?? DefaultUrl;
                    key = (string)settings["key"];
                    model = (string)settings["model"];
                }
            }
            catch (Exception e) { Logs.LogError($"Could not read the image API settings: {e.Message}"); }

            Notifications.SendFormat("blue", "AI", "Making your picture...", 5000);

            bool template = url.Contains("{prompt}");
            using UnityWebRequest request = template
                ? UnityWebRequest.Get(url.Replace("{prompt}", Uri.EscapeDataString(prompt)))
                : new UnityWebRequest(url, "POST")
                {
                    uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(new JObject { ["model"] = model, ["prompt"] = prompt, ["n"] = 1 }.ToString())),
                    downloadHandler = new DownloadHandlerBuffer()
                };

            request.timeout = 90;
            if (!template)
                request.SetRequestHeader("Content-Type", "application/json");
            if (!string.IsNullOrEmpty(key))
                request.SetRequestHeader("Authorization", $"Bearer {key}");

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Logs.LogError($"Image API failed: {request.error} {request.downloadHandler?.text}");
                Notifications.SendFormat("red", "ERROR", $"Could not make the picture: {request.error}", 4000);
                yield break;
            }

            byte[] bytes = request.downloadHandler.data;
            if (!template)
            {
                string link = null;
                try
                {
                    JToken image = JObject.Parse(request.downloadHandler.text)["data"][0];
                    link = (string)image["url"];
                    bytes = link == null ? Convert.FromBase64String((string)image["b64_json"]) : null;
                }
                catch (Exception e)
                {
                    Logs.LogError($"Unexpected image API reply: {e.Message}");
                    bytes = null;
                }

                if (link != null)
                {
                    using UnityWebRequest download = UnityWebRequest.Get(link);
                    download.timeout = 60;
                    yield return download.SendWebRequest();
                    if (download.result == UnityWebRequest.Result.Success)
                        bytes = download.downloadHandler.data;
                }
            }

            Texture2D texture = new Texture2D(2, 2);
            if (bytes == null || !texture.LoadImage(bytes))
            {
                Object.Destroy(texture);
                Notifications.SendFormat("red", "ERROR", "The image API did not send back a picture.", 4000);
                yield break;
            }

            done(bytes, texture);
        }

        public static void Setup() =>
            AIProvider.AskText("What is the image API URL? Put {prompt} where the description goes, or use an OpenAI style images/generations URL.", url =>
            {
                url = url.Trim();
                if (!url.StartsWith("https://") && !url.StartsWith("http://localhost"))
                {
                    Prompt("That URL can't be used. It has to start with https:// (http:// only works for localhost).", ("Ok", null));
                    return;
                }

                void AskModel(string key)
                {
                    if (url.Contains("{prompt}"))
                        Save(url, key, null);
                    else
                        AIProvider.AskText("What image model do you want to use?", model => Save(url, key, model));
                }

                Prompt("Does this API need a key?",
                    ("Yes", () => AIProvider.AskText("Copy your API key, then press Paste.", AskModel)),
                    ("No", () => AskModel(null)),
                    ("Cancel", null));
            });

        private static void Save(string url, string key, string model)
        {
            Directory.CreateDirectory(PluginInfo.BaseDirectory);
            File.WriteAllText(SettingsPath, new JObject { ["url"] = url, ["key"] = key, ["model"] = model }.ToString());
            Notifications.SendFormat("green", "AI", "Image API saved. Do not share AIImage.json, it holds your key.", 5000);
        }

        public static void Reset()
        {
            File.Delete(SettingsPath);
            Notifications.SendFormat("green", "AI", "Back to the default image API.", 3000);
        }
    }
}
