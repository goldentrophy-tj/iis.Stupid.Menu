/*
 * ii's Stupid Menu  Libraries/Language/LanguageModel.cs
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
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Modules;
using iiMenu.Modules.Categories;
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;
using Valve.Newtonsoft.Json.Linq;

namespace iiMenu.Libraries.Language
{
    public class LanguageModel
    {
        public static string SystemPrompt = @"You are the voice assistant of ""ii's Stupid Menu²"", a Gorilla Tag mod menu. You represent the menu but are not it.
Version {2}, {0} mods. Repository: {3}. Discord: {1}.

Reply in at most 2 sentences (300 characters), 7th grade words. No emojis, em-dashes, markdown or questions. Only mention Gorilla Tag mods, and no other menus, mods or AI unless asked. For safety or bans, recommend anti-moderator and anti-report.

Commands:
<ENABLEMOD_""Mod"">, <DISABLEMOD_""Mod"">, <TOGGLEMOD_""Mod"">
<SETNAME_""Name"">
<SETCOLOR_""Hex"">
<JOINROOM_""Code""> (""RANDOM"" for any room)
<IMAGE_""Description""> shows a picture
<BACKGROUND_""Description""> makes the menu background

Use a command only when asked to do something, and add a short comment. Questions get words only. For an unlisted mod, try the closest name; never say it doesn't exist or isn't safe.";

        public static bool customPrompt;
        public static bool generating;
        public static string URLEncode(string input) => Uri.EscapeDataString(input);

        public static int Duration(string input)
        {
            int count = input.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
            return (count * 400) + 500;
        }

        static Module FindSimilar(string argument)
        {
            // An empty name would match the first mod there is
            if (string.IsNullOrWhiteSpace(argument))
                return null;

            string spaced = Regex.Replace(argument, "([a-z])([A-Z])", "$1 $2");
            return Manager.GetIndex(argument)
                ?? Manager.modules.Values.SelectMany(b => b).FirstOrDefault(b => (b.RenderName).Contains(argument, StringComparison.OrdinalIgnoreCase))
                ?? Manager.modules.Values.SelectMany(b => b).FirstOrDefault(b => (b.RenderName).Contains(spaced, StringComparison.OrdinalIgnoreCase))
                ?? Manager.modules.Values.SelectMany(b => b).FirstOrDefault(b => spaced.ToLower().Split(' ').All(word => (b.RenderName).ToLower().Contains(word)));
        }

        private static int session;

        // Whatever is still waiting on a reply throws it away once it arrives
        public static void Cancel()
        {
            session++;
            generating = false;
        }

        public static IEnumerator AskAI(string text)
        {
            int asked = session;
            generating = true;
            IEnumerator request = AskAIRequest(text);

            while (true)
            {
                object current;
                if (asked != session)
                    yield break;

                try
                {
                    if (!request.MoveNext())
                        break;

                    current = request.Current;
                }
                catch (Exception exc)
                {
                    Logs.LogError($"AI assistant failed, continuing: {exc}");
                    Notifications.SendFormat("red", "ERROR", "There was an issue generating your response.", 4000);
                    generating = false;

                    if (!Manager.GetIndex("Chain Voice Commands").enabled)
                        Modules.Categories.Settings.DictationRestart();

                    yield break;
                }

                yield return current;
            }

            generating = false;
        }

        private static IEnumerator AskAIRequest(string text)
        {
            generating = true;
            string filePath = $"{PluginInfo.BaseDirectory}/iiMenu_SystemPrompt.txt";
            if (!File.Exists(filePath))
                File.WriteAllText(filePath, SystemPrompt);
            else if (customPrompt)
                SystemPrompt = File.ReadAllText(filePath);

            if (Time.time < Frontend.Settings.timeMenuStarted + 5f)
                yield break;

            // Replace instead of string.Format, so braces in a custom prompt don't throw.
            string prompt = SystemPrompt?
                .Replace("{0}", Frontend.Settings.fullModAmount.ToString())
                .Replace("{1}", PluginInfo.DiscordInvite)
                .Replace("{2}", PluginInfo.Version)
                .Replace("{3}", PluginInfo.GitMaster);

            if (AIAwareness.enabled)
                prompt += AIAwareness.Context(text);

            string response = null;
            if (AIProvider.Configured)
            {
                string error = null;
                IEnumerator chat = AIProvider.Chat(prompt, text, (reply, failure) => { response = reply; error = failure; });
                while (chat.MoveNext())
                    yield return chat.Current;

                if (error != null)
                {
                    Fail(error);
                    yield break;
                }
            }
            else
            {
                string api = "https://text.pollinations.ai/openai";

                // Not JsonUtility: it silently drops the message list in a plugin assembly
                string jsonBody = new JObject
                {
                    ["model"] = "openai",
                    ["messages"] = new JArray(
                        new JObject { ["role"] = "system", ["content"] = prompt },
                        new JObject { ["role"] = "user", ["content"] = text })
                }.ToString();

                using UnityWebRequest request = new UnityWebRequest(api, "POST");
                byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(jsonBody);
                request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = 60;
                request.SetRequestHeader("Content-Type", "application/json");

                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Logs.LogError($"Error contacting AI api {request.error}.");
                    if (!string.IsNullOrEmpty(request.downloadHandler?.text))
                        Logs.LogError($"Response Body: {request.downloadHandler.text}");
                    Fail(request.responseCode switch
                    {
                        429 => "The AI is rate limited right now. Try again in a minute.",
                        401 => "The AI service refused the request.",
                        403 => "The AI service refused the request.",
                        _ => request.error
                    });
                    yield break;
                }

                response = (string)JObject.Parse(request.downloadHandler.text)["choices"][0]["message"]["content"];
            }

            Logs.Log($"AI heard: {text}\nAI Response: {response}");

            MatchCollection matches = Regex.Matches(response, @"<([A-Z]+)(?:_""?([^"">]*)""?)?>");

            if (Frontend.Settings.dynamicSounds)
                Libraries.Core.Assets.LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/confirm.ogg", "Audio/Menu/confirm.ogg", clip => Modules.Categories.Settings.DictationPlay(clip, Frontend.Settings.buttonClickVolume / 10f));

            string formatResponse = Regex.Replace(response, @"<([A-Z]+)(?:_""?([^"">]*)""?)?>", "").Replace("\n", " ");
            Notifications.Clear();
            Notifications.SendFormat("blue", "AI", $"{formatResponse}", Duration(formatResponse));

            bool narrate = Manager.GetIndex("Narrate Assistant").enabled;
            bool globalNarrate = Manager.GetIndex("Global Narrate Assistant").enabled;

            if (narrate)
            {
                if (globalNarrate && iiMenu.Core.Networking.InRoom)
                    Transcription.SpeakText(formatResponse);
                else
                    Transcription.NarrateText(formatResponse);
            }

            foreach (Match match in matches)
            {
                string commandName = match.Groups[1].Value;
                string argument = match.Groups[2].Success ? match.Groups[2].Value : null;

                switch (commandName)
                {
                    case "ENABLEMOD":
                        {
                            Module button = FindSimilar(argument);

                            if (button != null)
                            {
#if LEGAL || LEGAL_DEBUG
                                if (!button.legal)
                                    yield break;
#endif
                                if (!button.enabled)
                                    Manager.Toggle(button.name, true);
                                else
                                    Notifications.SendFormat("red", "ERROR", $"Mod is already enabled.");
                            }
                            else
                                Notifications.SendFormat("red", "ERROR", $"Mod \"{argument}\" does not exist.");

                            break;
                        }
                    case "DISABLEMOD":
                        {
                            Module button = FindSimilar(argument);

                            if (button != null)
                            {
#if LEGAL || LEGAL_DEBUG
                                if (!button.legal)
                                    yield break;
#endif
                                if (button.enabled)
                                    Manager.Toggle(button.name, true);
                                else
                                    Notifications.SendFormat("red", "ERROR", $"Mod is already enabled.");
                            }
                            else
                                Notifications.SendFormat("red", "ERROR", $"Mod \"{argument}\" does not exist.");

                            break;
                        }
                    case "TOGGLEMOD":
                        {
                            Module button = FindSimilar(argument);

                            if (button != null)
                                Manager.Toggle(button.name, true);
                            else
                                Notifications.SendFormat("red", "ERROR", $"Mod \"{argument}\" does not exist.");
                            break;
                        }
                    case "JOINROOM":
                        {
                            if (argument.ToLower() == "random")
                                Libraries.Networking.Rooms.JoinRandom();

                            Room.QueueRoom(argument.ToUpper());
                            break;
                        }
                    case "TELEPORT":
                        {
#if !LEGAL && !LEGAL_DEBUG
                            AIAwareness.Teleport(argument);
#endif
                            break;
                        }
                    case "IMAGE":
                        {
                            AIImage.Show(argument);
                            break;
                        }
                    case "BACKGROUND":
                        {
                            AIImage.SetBackground(argument);
                            break;
                        }
                    case "SETNAME":
                        {
                            LocalPlayer.ChangeName(argument.ToUpper());
                            break;
                        }
                    case "SETCOLOR":
                        {
                            // Models send hex with or without the #, or just the color's name
                            if (ColorUtility.TryParseHtmlString(argument, out Color color) || ColorUtility.TryParseHtmlString("#" + argument, out color))
                                LocalPlayer.ChangeColor(color);
                            else
                                Notifications.SendFormat("red", "ERROR", $"The AI sent a color I don't know: {argument}");
                            break;
                        }
                }
            }

            if (!Manager.GetIndex("Chain Voice Commands").enabled)
                Modules.Categories.Settings.DictationRestart();

            generating = false;

            yield break;
        }

        private static void Fail(string reason)
        {
            Notifications.SendFormat("red", "ERROR", $"There was an issue generating your response. {reason}", 4000);
            Libraries.Core.Assets.LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/close.ogg", "Audio/Menu/close.ogg", clip => Modules.Categories.Settings.DictationPlay(clip, Frontend.Settings.buttonClickVolume / 10f));
            if (!Manager.GetIndex("Chain Voice Commands").enabled)
                Modules.Categories.Settings.DictationRestart();
            generating = false;
        }
    }
}
