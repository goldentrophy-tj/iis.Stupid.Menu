/*
 * ii's Stupid Menu  Libraries/Language/Translations.cs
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

using iiMenu.Core;
using iiMenu.Libraries.Core;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;
using Valve.Newtonsoft.Json;
using Valve.Newtonsoft.Json.Linq;
using static iiMenu.Extensions.Strings;

namespace iiMenu.Libraries.Language
{
    public class Translations
    {
        public static readonly Dictionary<string, float> waitingForTranslate = new Dictionary<string, float>();
        public static readonly Dictionary<string, string> translateCache = new Dictionary<string, string>();

        public static string language;

        public static string TranslateText(string input, Action<string> onTranslated = null)
        {
            if (translateCache.TryGetValue(input, out var text))
                return text;
            if (!waitingForTranslate.ContainsKey(input))
            {
                waitingForTranslate.Add(input, Time.time + 10f);
                Coroutines.instance.StartCoroutine(GetTranslation(input, onTranslated));
            }
            else
            {
                if (!(Time.time > waitingForTranslate[input])) return "Loading...";
                waitingForTranslate.Remove(input);

                waitingForTranslate.Add(input, Time.time + 10f);
                Coroutines.instance.StartCoroutine(GetTranslation(input, onTranslated));
            }

            return "Loading...";
        }

        public static IEnumerator GetTranslation(string text, Action<string> onTranslated = null)
        {
            if (string.IsNullOrEmpty(text))
                yield break;

            if (translateCache.TryGetValue(text, out var cached))
            {
                onTranslated?.Invoke(cached);
                yield break;
            }

            string fileName = GetSHA256(text) + ".txt";
            string directoryPath = $"{PluginInfo.BaseDirectory}/TranslationData{language.ToUpper()}";

            if (!Directory.Exists(directoryPath))
                Directory.CreateDirectory(directoryPath);

            string filePath = Path.Combine(directoryPath, fileName);
            string translation = null;

            if (!File.Exists(filePath))
            {
                // Tags of pictures do not survive a translation, so they are sent as {0}, {1} and put back afterwards
                List<string> sprites = new List<string>();
                string cleanText = Regex.Replace(text, @"<sprite[^>]*>", match => { sprites.Add(match.Value); return $"{{{sprites.Count - 1}}}"; }, RegexOptions.IgnoreCase);
                cleanText = Regex.Replace(cleanText, @"([""'$`\\])", "\\$1");
                cleanText = cleanText[..Mathf.Min(cleanText.Length, 4096)];

                string cleanLang = Regex.Replace(language, @"[^a-zA-Z0-9]", "");
                cleanLang = cleanLang[..Mathf.Min(cleanLang.Length, 6)];

                string url =
                    "https://translate.googleapis.com/translate_a/single" +
                    "?client=gtx" +
                    "&sl=auto" +
                    $"&tl={cleanLang}" +
                    "&dt=t" +
                    $"&q={UnityWebRequest.EscapeURL(cleanText)}";

                using UnityWebRequest request = UnityWebRequest.Get(url);

                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        var parsed = JsonConvert.DeserializeObject<List<object>>(request.downloadHandler.text);
                        var sentences = parsed[0] as JArray;

                        StringBuilder sb = new StringBuilder();

                        foreach (var sentence in sentences)
                            sb.Append(sentence[0]);

                        translation = sb.ToString();
                        for (int i = 0; i < sprites.Count; i++)
                        {
                            if (!translation.Contains($"{{{i}}}"))
                            {
                                translation = text;
                                break;
                            }

                            translation = translation.Replace($"{{{i}}}", sprites[i]);
                        }

                        // Persian translations come back with a stray < before brackets in tags
                        if (!text.Contains("<[") && !text.Contains("<]"))
                            translation = translation.Replace("<[", "[").Replace("<]", "]");

                        File.WriteAllText(filePath, translation);
                    }
                    catch (Exception e)
                    {
                        Logs.LogError($"Translation parse error: {e}");
                    }
                }
                else
                    Logs.LogError($"Translation request failed: {request.error}");
            }
            else
                translation = File.ReadAllText(filePath);

            if (string.IsNullOrEmpty(translation)) yield break;
            translateCache[text] = translation;
            onTranslated?.Invoke(translation);
        }

        /// <summary>Translates words of other players. They are kept neither on disk nor in memory. Gives null when it fails.</summary>
        public static IEnumerator TranslateUnsaved(string text, string code, Action<string> onDone)
        {
            WWWForm form = new WWWForm();
            form.AddField("q", text);
            using UnityWebRequest request = UnityWebRequest.Post($"https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl={code}&dt=t", form);
            request.timeout = 8;
            yield return request.SendWebRequest();

            string translation = null;
            if (request.result == UnityWebRequest.Result.Success)
                try
                {
                    if (JArray.Parse(request.downloadHandler.text)[0] is JArray sentences)
                        translation = string.Concat(sentences.Select(sentence => (string)sentence[0]));
                }
                catch (Exception e) { Logs.LogError($"Caption translation parse error: {e}"); }
            else
                Logs.LogWarning($"Caption translation failed: {request.error}");
            onDone(translation);
        }

        // Writes each text the way it is said in plain letters. Texts that could not be converted are left out.
        public static IEnumerator GetPronunciations(IEnumerable<string> texts, Dictionary<string, string> results)
        {
            string[] waiting = texts.Distinct().ToArray();
            for (int start = 0; start < waiting.Length; start += 100)
            {
                string[] batch = waiting.Skip(start).Take(100).ToArray();
                WWWForm form = new WWWForm();
                form.AddField("q", string.Join("\n|\n", batch.Select(text => text.Replace('|', ' '))));

                using UnityWebRequest request = UnityWebRequest.Post("https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=en&dt=rm", form);
                request.timeout = 10;
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Logs.LogWarning($"Pronunciation request failed: {request.error}");
                    continue;
                }

                try
                {
                    if (!(JArray.Parse(request.downloadHandler.text)[0] is JArray sentences))
                        continue;

                    string[] said = string.Concat(sentences.Select(sentence => (string)sentence[3])).Split('|');
                    if (said.Length != batch.Length)
                        continue;

                    for (int i = 0; i < batch.Length; i++)
                    {
                        string plain = new string(said[i].Normalize(NormalizationForm.FormD)
                            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).Trim();
                        if (plain.Length > 0)
                            results[batch[i]] = plain;
                    }
                }
                catch (Exception e) { Logs.LogError($"Pronunciation parse error: {e}"); }
            }
        }
    }
}
