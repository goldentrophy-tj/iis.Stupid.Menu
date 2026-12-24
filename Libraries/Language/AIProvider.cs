/*
 * ii's Stupid Menu  Libraries/Language/AIProvider.cs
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
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Valve.Newtonsoft.Json;
using Valve.Newtonsoft.Json.Linq;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;

namespace iiMenu.Libraries.Language
{
    public static class AIProvider
    {
        private const string FileHeader = "// DO NOT SHARE THIS FILE. It holds your AI API key: anyone who gets it can use your AI account and spend your money.\n";
        private const int HistoryLimit = 40;
        private const int ToolTurns = 6;

        public static readonly string[] ReasoningLevels = { "Off", "Low", "High", "Max" };
        private const string ReasoningKey = "iiMenu_AIReasoning";

        public static int ReasoningLevel => Mathf.Clamp(PlayerPrefs.GetInt(ReasoningKey, 0), 0, ReasoningLevels.Length - 1);

        public static void ApplyReasoningLevel(int index) =>
            PlayerPrefs.SetInt(ReasoningKey, index);

        private const string ScriptGuide = @"Script code is C# statements only: no classes, methods, using lines or return.
on_enable runs once when turned on, update runs every frame, on_disable runs once when turned off. Pass an empty string for unused ones.
Each of the three is compiled on its own. A variable declared in one does not exist in the others, and variables in update reset every frame. Keep values with ScriptApi.Set(""timer"", 0f) and ScriptApi.Get<float>(""timer""). Never use a name you did not declare in that same piece.
Already imported: System, System.Linq, System.Collections.Generic, UnityEngine. Write UnityEngine.Random, not Random.
Available:
References.Rigidbody (the player's body; set .linearVelocity or call .AddForce(v, ForceMode.VelocityChange))
References.HeadCollider, References.BodyCollider, References.LeftHand, References.RightHand (use .transform.position or .position; hands are Transforms)
References.LocalRig (the player's VRRig)
Controllers.leftTrigger, Controllers.rightTrigger (float 0 to 1), Controllers.leftGrab, rightGrab, leftPrimary, rightPrimary, leftSecondary, rightSecondary (bool), Controllers.leftJoystick, rightJoystick (Vector2)
LocalPlayer.TeleportPlayer(position)
Players.ActiveRigs (every VRRig in the room, rig.transform.position, rig.GetName())
Time.time, Time.deltaTime, Physics.Raycast
ScriptApi.Notify(""text""), ScriptApi.Disable()
Example update that bounces while the right trigger is held: if (Controllers.rightTrigger > 0.5f && Time.time > ScriptApi.Get<float>(""next"")) { ScriptApi.Set(""next"", Time.time + 0.6f); References.Rigidbody.linearVelocity = new Vector3(References.Rigidbody.linearVelocity.x, 6f, References.Rigidbody.linearVelocity.z); }";

        private static readonly string[] Features = { "AI Memory", "AI Script Writing", "AI Code Execution" };
        private static readonly string[] FallbackModels = { "claude-fable-5-2", "claude-fable-5-1", "claude-opus-5-6", "claude-opus-5-5", "claude-opus-5", "claude-sonnet-5-6", "claude-sonnet-5-5" };
        private static readonly List<JObject> history = new List<JObject>();
        private const float HistoryIdleSeconds = 300f;
        private static float lastChat;

        private static string SettingsPath => $"{PluginInfo.BaseDirectory}/AISettings.json";
        private static string MemoryPath => $"{PluginInfo.BaseDirectory}/AIMemory.txt";

        public static bool Configured => Load() != null;

        private static JObject Load()
        {
            try
            {
                if (!File.Exists(SettingsPath))
                    return null;

                JObject data = JObject.Parse(string.Join("\n", File.ReadAllLines(SettingsPath).Where(line => !line.TrimStart().StartsWith("//"))));
                return string.IsNullOrEmpty((string)data["provider"]) || string.IsNullOrEmpty((string)data["url"]) || string.IsNullOrEmpty((string)data["model"]) ? null : data;
            }
            catch (Exception e)
            {
                Logs.LogError($"Could not read the AI settings: {e.Message}");
                return null;
            }
        }

        public static void Setup() =>
            Prompt("All requests are made from your own PC straight to the provider you pick. Your API key stays private: it is only saved on this computer and only sent to that provider.",
                ("Continue", PickProvider), ("Cancel", null));

        private static void PickProvider() =>
            Prompt("Which provider do you want to use?",
                ("Anthropic", () => PickAnthropicModel()),
                ("OpenAI", () => AskText("What OpenAI model do you want to use?", model => AskKey("openai", "https://api.openai.com/v1/chat/completions", model))),
                ("Custom", () => AskText("What is the base URL of your OpenAI compatible API? (usually ends in /v1)", AskCustomModel)),
                ("Cancel", null));

        private static void PickAnthropicModel()
        {
            void Pick(string model) => AskKey("anthropic", "https://api.anthropic.com/v1/messages", model);

            Prompt("What Claude model do you want to use?",
                ("Opus 5.6", () => Pick("claude-opus-5-6")),
                ("Sonnet 5.6", () => Pick("claude-sonnet-5-6")),
                ("Haiku 5.5", () => Pick("claude-haiku-5-5")),
                ("Other", () => AskText("What is the model ID?", Pick)),
                ("Cancel", null));
        }

        private static void AskCustomModel(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri parsed) || parsed.Scheme != Uri.UriSchemeHttps && !(parsed.Scheme == Uri.UriSchemeHttp && parsed.IsLoopback))
            {
                Prompt("That URL can't be used. It has to start with https:// (http:// only works for localhost).", ("Ok", null));
                return;
            }

            url = url.TrimEnd('/');
            if (!url.EndsWith("/chat/completions"))
                url += "/chat/completions";

            AskText("What model do you want to use?", model => AskKey("custom", url, model));
        }

        private static void AskKey(string provider, string url, string model)
        {
            void Done(string key)
            {
                if (key.Any(char.IsWhiteSpace) || key.Length == 0 && provider != "custom")
                {
                    Prompt("That doesn't look like an API key. Nothing was saved.", ("Ok", null));
                    return;
                }

                Save(provider, url, model, key);
            }

            if (provider == "custom")
                Prompt("Does your API need a key?", ("Yes", () => AskText("Copy your API key, then press Paste.", Done)), ("No", () => Done("")), ("Cancel", null));
            else
                AskText("Copy your API key, then press Paste.", Done);
        }

        internal static void AskText(string title, Action<string> done)
        {
            void Submit(string value)
            {
                value = (value ?? "").Trim();
                if (value.Length == 0)
                    Prompt("Nothing was entered, so nothing was saved.", ("Ok", null));
                else
                    done(value);
            }

            Prompt(title,
                ("Paste", () => Submit(GUIUtility.systemCopyBuffer)),
                ("Type", () => Prompt(title, true, ("Done", () => Submit(keyboardInput)), ("Cancel", null))),
                ("Cancel", null));
        }

        private static void Save(string provider, string url, string model, string key)
        {
            try
            {
                Directory.CreateDirectory(PluginInfo.BaseDirectory);
                File.WriteAllText(SettingsPath, FileHeader + new JObject
                {
                    ["provider"] = provider,
                    ["url"] = url,
                    ["model"] = model,
                    ["key"] = key
                }.ToString());
            }
            catch (Exception e)
            {
                Logs.LogError($"Could not save the AI settings: {e.Message}");
                Notifications.SendFormat("red", "ERROR", "Could not save your AI settings.", 4000);
                return;
            }

            history.Clear();
            Notifications.SendFormat("yellow", "AI", "Saved. Testing the connection...", 3000);
            Coroutines.instance.StartCoroutine(Test());
        }

        private static IEnumerator Test()
        {
            JObject config = Load();
            JObject body = new JObject
            {
                ["model"] = config["model"],
                ["messages"] = new JArray(new JObject { ["role"] = "user", ["content"] = "Reply with OK." })
            };
            if ((string)config["provider"] == "anthropic")
                body["max_tokens"] = 1000;

            return Send(config, body, (data, error) =>
            {
                if (error == null)
                    Notifications.SendFormat("green", "AI", "Your AI provider is connected.", 4000);
                else
                    Prompt($"The test request failed: <noparse>{Shorten(error, 200)}</noparse>\nDo you want to set it up again?", ("Yes", Setup), ("No", null));
            });
        }

        public static void Require(string feature)
        {
            if (Configured)
                return;

            Manager.GetIndex(feature).enabled = false;
            Prompt($"{feature} needs a provider hooked up first. Would you like to set one up?", ("Yes", Setup), ("No", null));
        }

        public static void Remove() =>
            Prompt("Remove your AI provider and delete the saved API key?", ("Remove", () =>
            {
                File.Delete(SettingsPath);
                history.Clear();
                foreach (string feature in Features)
                    Manager.GetIndex(feature).SetEnabled(false);
                Notifications.SendFormat("green", "AI", "Provider removed. The assistant uses the free service again.", 4000);
            }), ("Cancel", null));

        public static void ClearConversation()
        {
            history.Clear();
            Notifications.SendFormat("green", "AI", "Conversation cleared.", 3000);
        }

        public static void ForgetMemories() =>
            Prompt("Delete everything the AI remembers about you?", ("Delete", () => File.Delete(MemoryPath)), ("Cancel", null));

        public static IEnumerator Chat(string system, string text, Action<string, string> done)
        {
            JObject config = Load();
            bool anthropic = (string)config["provider"] == "anthropic";

            system += "\n\nYou are running on the user's own AI provider. Ignore the sentence and character limits when the user wants a conversation or an explanation, and you may ask questions. Reply in plain text.";
            if (Enabled("AI Memory") && File.Exists(MemoryPath))
                system += "\n\nThings you remembered about the user:\n" + File.ReadAllText(MemoryPath);

            system += "\n\nAnswer as fast as possible. Teleporting, mods, name, color, rooms and pictures are done with the <COMMAND> text in your first reply, never with a tool.";
            if (Enabled("AI Code Execution"))
                system += " Only use run_code when the user asks you to run code. Never use it to test, explore, or check on a script.";
            if (Enabled("AI Script Writing"))
                system += "\n\n# Scripts\nTo fix or change a script, call read_script, then edit_script. Do not write a second copy.\n" + ScriptGuide + "\nGorillaTagger, ControllerInputPoller and GetComponent<Rigidbody>() are wrong here: use References and Controllers.";

            // A chat left alone for a while starts over
            if (Time.realtimeSinceStartup - lastChat > HistoryIdleSeconds)
                history.Clear();
            lastChat = Time.realtimeSinceStartup;

            JArray messages = new JArray(history.Select(message => message.DeepClone()));
            if (!anthropic)
                messages.AddFirst(new JObject { ["role"] = "system", ["content"] = system });
            messages.Add(new JObject { ["role"] = "user", ["content"] = text });

            JArray tools = Tools(anthropic);
            StringBuilder reply = new StringBuilder();

            int turn;
            for (turn = 0; turn < ToolTurns; turn++)
            {
                JObject body = new JObject { ["model"] = config["model"], ["messages"] = messages };
                if (anthropic)
                {
                    body["max_tokens"] = 16000;
                    body["system"] = system;
                    if (FallbackModels.Contains((string)config["model"]))
                        body["fallbacks"] = "default";
                }
                if (tools.Count > 0)
                    body["tools"] = tools;
                if (!anthropic)
                    body["reasoning_effort"] = ReasoningLevel == 0 ? "none" : ReasoningLevels[ReasoningLevel].ToLower();

                JObject data = null;
                string error = null;
                float sent = Time.realtimeSinceStartup;
                IEnumerator send = Send(config, body, (d, e) => { data = d; error = e; });
                while (send.MoveNext())
                    yield return send.Current;
                Logs.Log($"AI request {turn + 1} took {Time.realtimeSinceStartup - sent:F1}s");

                // Not every provider knows reasoning_effort
                if (error != null && body["reasoning_effort"] != null && error.IndexOf("reasoning", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    body.Remove("reasoning_effort");
                    send = Send(config, body, (d, e) => { data = d; error = e; });
                    while (send.MoveNext())
                        yield return send.Current;
                }

                if (error != null)
                {
                    done(null, error);
                    yield break;
                }

                List<(string id, string name, JObject input)> calls = new List<(string, string, JObject)>();
                if (anthropic)
                {
                    if ((string)data["stop_reason"] == "refusal")
                    {
                        done(null, "The model declined that request.");
                        yield break;
                    }

                    JArray content = (JArray)data["content"];
                    foreach (JToken block in content)
                        if ((string)block["type"] == "thinking")
                            ShowThought((string)block["thinking"]);

                    foreach (JToken block in content)
                        if ((string)block["type"] == "text")
                            reply.Append((string)block["text"]).Append(' ');

                    if ((string)data["stop_reason"] != "tool_use")
                        break;

                    messages.Add(new JObject { ["role"] = "assistant", ["content"] = content });
                    foreach (JToken block in content)
                        if ((string)block["type"] == "tool_use")
                            calls.Add(((string)block["id"], (string)block["name"], block["input"] as JObject));
                }
                else
                {
                    JObject message = data.SelectToken("choices[0].message") as JObject;
                    if (message == null)
                    {
                        done(null, "Unreadable response.");
                        yield break;
                    }

                    ShowThought((string)(message["reasoning_content"] ?? message["reasoning"]));
                    reply.Append((string)message["content"]).Append(' ');
                    if (!(message["tool_calls"] is JArray requested) || requested.Count == 0)
                        break;

                    messages.Add(message);
                    foreach (JToken call in requested)
                    {
                        JObject input = null;
                        try { input = JObject.Parse((string)call["function"]["arguments"]); }
                        catch (Exception e) { Logs.LogError($"Bad AI tool arguments: {e.Message}"); }
                        calls.Add(((string)call["id"], (string)call["function"]["name"], input));
                    }
                }

                JArray results = new JArray();
                foreach ((string id, string name, JObject input) in calls)
                {
                    string result = null;
                    ShowStep($"Running {name}");
                    IEnumerator tool = RunTool(name, input, value => result = value);
                    while (tool.MoveNext())
                        yield return tool.Current;
                    Logs.Log($"AI tool {name}: {Shorten(input?.ToString(Formatting.None) ?? "", 400)} => {Shorten(result ?? "", 400)}");

                    if (anthropic)
                        results.Add(new JObject { ["type"] = "tool_result", ["tool_use_id"] = id, ["content"] = result });
                    else
                        messages.Add(new JObject { ["role"] = "tool", ["tool_call_id"] = id, ["content"] = result });
                }

                if (anthropic)
                    messages.Add(new JObject { ["role"] = "user", ["content"] = results });
            }

            string answer = reply.ToString().Trim();
            if (answer.Length == 0)
                answer = turn == ToolTurns ? "I couldn't finish that." : "Done.";

            // Only plain text is kept, so trimming old turns never invalidates thinking blocks.
            history.Add(new JObject { ["role"] = "user", ["content"] = text });
            history.Add(new JObject { ["role"] = "assistant", ["content"] = answer });
            lastChat = Time.realtimeSinceStartup;
            while (history.Count > HistoryLimit)
                history.RemoveRange(0, 2);

            done(answer, null);
        }

        private static IEnumerator Send(JObject config, JObject body, Action<JObject, string> done)
        {
            using UnityWebRequest request = new UnityWebRequest((string)config["url"], "POST");
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body.ToString(Formatting.None)));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.redirectLimit = 0;
            request.timeout = 90;
            request.SetRequestHeader("Content-Type", "application/json");

            string key = (string)config["key"];
            if ((string)config["provider"] == "anthropic")
            {
                request.SetRequestHeader("x-api-key", key);
                request.SetRequestHeader("anthropic-version", "2026-10-21");
                if (body["fallbacks"] != null)
                    request.SetRequestHeader("anthropic-beta", "server-side-fallback-2026-07-01");
            }
            else if (!string.IsNullOrEmpty(key))
                request.SetRequestHeader("Authorization", $"Bearer {key}");

            yield return request.SendWebRequest();

            JObject data = null;
            try { data = JObject.Parse(request.downloadHandler.text); }
            catch (Exception e) { Logs.LogError($"Unreadable AI response: {e.Message}"); }

            if (request.result != UnityWebRequest.Result.Success || data == null)
            {
                string message = data?.SelectToken("error.message")?.ToString() ?? request.error ?? "Unreadable response.";
                Logs.LogError($"AI request failed ({request.responseCode}): {message}");
                done(null, message);
            }
            else
                done(data, null);
        }

        private static bool Enabled(string feature) =>
            Manager.GetIndex(feature).enabled;

        private static JArray Tools(bool anthropic)
        {
            JArray tools = new JArray();

            void Add(string name, string description, params string[] fields)
            {
                JObject schema = new JObject
                {
                    ["type"] = "object",
                    ["properties"] = new JObject(fields.Select(field => new JProperty(field, new JObject { ["type"] = "string" }))),
                    ["required"] = new JArray(fields)
                };

                tools.Add(anthropic
                    ? new JObject { ["name"] = name, ["description"] = description, ["input_schema"] = schema }
                    : new JObject { ["type"] = "function", ["function"] = new JObject { ["name"] = name, ["description"] = description, ["parameters"] = schema } });
            }

            if (Enabled("AI Memory"))
                Add("remember", "Save one short fact about the user for future conversations.", "fact");

            if (Enabled("AI Script Writing"))
            {
                Add("write_script", "Save a new menu script the user can turn on in the Script Settings category. Compile errors are returned so you can fix them and try again. Follow the Scripts rules.", "name", "description", "on_enable", "update", "on_disable");
                Add("list_scripts", "Names of the saved menu scripts.");
                Add("read_script", "Read a saved script. Do this before editing one.", "name");
                Add("edit_script", "Replace a saved script's description and code. Send all three pieces, including unchanged ones. Same code rules as write_script.", "name", "description", "on_enable", "update", "on_disable");
                Add("delete_script", "Delete a saved script. Only when the user asks.", "name");
            }

            if (Enabled("AI Code Execution"))
                Add("run_code", "Run C# statements inside the game once, after the user approves them. Call ScriptApi.Return(value) to get a value back.", "code");

            return tools;
        }

        private static IEnumerator RunTool(string name, JObject input, Action<string> done)
        {
            string Field(string field) => (string)input?[field] ?? "";

            if (name == "remember" && Enabled("AI Memory"))
            {
                File.AppendAllText(MemoryPath, "- " + Field("fact").Replace("\n", " ") + "\n");
                done("Saved.");
            }
            else if ((name == "write_script" || name == "edit_script") && Enabled("AI Script Writing"))
            {
                string errors = null;
                IEnumerator check = Scripts.Check(new[] { Field("on_enable"), Field("update"), Field("on_disable") }, value => errors = value);
                while (check.MoveNext())
                    yield return check.Current;

                if (errors != null)
                    done("Not saved, it does not compile. Fix it and call the tool again.\n" + errors);
                else if (name == "write_script")
                {
                    string file = Scripts.Create(Field("name"), Field("description"), Field("on_enable"), Field("update"), Field("on_disable"));
                    Notifications.SendFormat("green", "AI", $"Wrote the script {file}. Turn it on in Script Settings.", 5000);
                    done($"Saved as {file}. It is off until the user turns it on.");
                }
                else
                {
                    string result = Scripts.Edit(Field("name"), Field("description"), Field("on_enable"), Field("update"), Field("on_disable"));
                    Notifications.SendFormat("green", "AI", result, 5000);
                    done(result);
                }
            }
            else if (name == "list_scripts" && Enabled("AI Script Writing"))
                done(Scripts.Names());
            else if (name == "read_script" && Enabled("AI Script Writing"))
                done(Scripts.Read(Field("name")));
            else if (name == "delete_script" && Enabled("AI Script Writing"))
            {
                string result = Scripts.Delete(Field("name"));
                Notifications.SendFormat("yellow", "AI", result, 5000);
                done(result);
            }
            else if (name == "run_code" && Enabled("AI Code Execution"))
            {
                string code = Field("code");
                File.WriteAllText($"{PluginInfo.BaseDirectory}/AILastCode.txt", code);

                string preview = Shorten(code, 500).Replace("</noparse>", "");
                if (code.Length > 500)
                    preview += "\n(full code is in AILastCode.txt)";

                Notifications.SendFormat("yellow", "AI", "Open the menu to approve or deny the code.", 5000);
                bool? allowed = null;
                // Enter picks the first option and Escape the last, so neither may be Run.
                Prompt($"The AI wants to run this code:\n<noparse>{preview}</noparse>",
                    ("Don't run", () => allowed = false), ("Run", () => allowed = true), ("Cancel", () => allowed = false));

                while (allowed == null)
                    yield return null;

                if (allowed != true)
                {
                    done("The user did not allow this code to run.");
                    yield break;
                }

                IEnumerator run = Scripts.Execute(code, done);
                while (run.MoveNext())
                    yield return run.Current;
            }
            else
                done("That tool is turned off.");
        }

        private static void ShowThought(string thought)
        {
            if (string.IsNullOrWhiteSpace(thought))
                return;

            Logs.Log($"AI thinking: {thought}");

            thought = thought.Trim().Replace("\n", " ");
            ShowStep(thought.Length > 200 ? "..." + thought[^200..] : thought);
        }

        private static void ShowStep(string text) =>
            Notifications.SendLive("Thinking", $"{"THINKING".FormatTag("grey")} {text.Replace("<", "(").Replace(">", ")")}");

        private static string Shorten(string text, int length) =>
            text.Length > length ? text[..length] + "..." : text;
    }
}
