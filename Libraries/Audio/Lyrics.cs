/*
 * ii's Stupid Menu  Libraries/Audio/Lyrics.cs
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

using iiMenu.Patches.Safety.AntiBan;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Language;
using iiMenu.Modules;
using iiMenu.Libraries.QuickSongWS;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using Valve.Newtonsoft.Json.Linq;
using static iiMenu.Libraries.Networking.LocalPlayer;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Libraries.Audio
{
    public static class Lyrics
    {
        public class Word
        {
            public string Text;
            public float Start;
        }

        public class Line
        {
            public string Text;
            public float Start;
            public float End = -1f;
            public readonly List<Word> Words = new List<Word>();
        }

        private static List<Line> lines = new List<Line>();
        private static string track, trackArtist, trackTitle;
        private static float position;
        private static float lastSample = -1f;
        private static float nextPoll;
        private static int lastTick = -1;
        private static float nextNameChange;
        private static string nameBeforeLyrics;
        private static float lastLyricTime;
        private static string lastName;
        private static Line nameLine;
        private static readonly Queue<(string Text, float Due)> nameWords = new Queue<(string Text, float Due)>();

        private static void Tick()
        {
            if (lastTick == Time.frameCount)
                return;

            lastTick = Time.frameCount;

            if (!QuickSong.EnsureServer())
                return;

            if (Time.time > nextPoll)
            {
                nextPoll = Time.time + 1f;
                _ = QuickSong.UpdateDataAsync();
            }

            if (!QuickSong.ValidData)
                return;

            if (track == null || QuickSong.Artist != trackArtist || QuickSong.Title != trackTitle)
            {
                trackArtist = QuickSong.Artist;
                trackTitle = QuickSong.Title;
                string current = track = $"{trackArtist}\n{trackTitle}";
                lines = new List<Line>();
                nameLine = null;
                nameWords.Clear();
                lastSample = -1f;
                Coroutines.instance.StartCoroutine(Fetch(QuickSong.Artist, QuickSong.Title, QuickSong.EndTime - QuickSong.StartTime, () => current == track, found => lines = found));
            }

            // Windows only reports the position now and then, so keep our own clock between reports
            float sample = QuickSong.SampledPosition;
            if (!Mathf.Approximately(sample, lastSample))
            {
                lastSample = sample;
                position = sample;
            }
            else if (!QuickSong.Paused)
                position += Time.unscaledDeltaTime;
        }

        /// <summary>The lines of what plays on this PC and where it is, for mods that show them their own way.</summary>
        public static List<Line> Playing(out string artist, out string title, out float at, out bool paused)
        {
            Tick();
            artist = trackArtist;
            title = trackTitle;
            at = position;
            paused = QuickSong.Paused;
            return lines;
        }

        public static IEnumerator Fetch(string artist, string title, float duration, Func<bool> wanted, Action<List<Line>> done)
        {
            if (string.IsNullOrEmpty(title) || title == "Unknown")
                yield break;

            title = Regex.Replace(title, @"\([^)]*\)|\[[^\]]*\]", "").Trim();
            artist = artist.Replace(" - Topic", "").Trim();

            // Videos and local files are often titled "Artist - Song", or the other way around, with a useless artist
            List<(string Track, string Artist)> attempts = new List<(string, string)> { (title, artist) };
            string[] parts = title.Split(new[] { " - " }, 2, StringSplitOptions.None);
            if (parts.Length == 2)
            {
                attempts.Add((parts[1], parts[0]));
                attempts.Add((parts[0], parts[1]));
            }
            else if (artist.Length > 0)
                attempts.Add((artist, title));

            List<string> queries = attempts.Select(attempt => $"track_name={Uri.EscapeDataString(attempt.Track)}" + (attempt.Artist.Length > 0 ? $"&artist_name={Uri.EscapeDataString(attempt.Artist)}" : "")).ToList();
            queries.Add($"q={Uri.EscapeDataString(title)}");

            foreach (string query in queries)
            {
                using UnityWebRequest request = UnityWebRequest.Get($"https://lrclib.net/api/search?{query}");
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success || !wanted())
                    yield break;

                List<Line> chosen;
                try
                {
                    float Off(JToken result) => duration > 0f ? Mathf.Abs(((float?)result["duration"] ?? 0f) - duration) : 0f;

                    var found = JArray.Parse(request.downloadHandler.text)
                        .Where(result => Off(result) <= 10f)
                        .SelectMany(result => new[] { ParseLyricsFile((string)result["lyricsfile"]), ParseSynced((string)result["syncedLyrics"]) }
                            .Select(parsed => (Result: result, Lines: parsed, Length: parsed.Sum(line => line.Text.Length))))
                        .Where(candidate => candidate.Length > 0)
                        .ToList();

                    if (found.Count == 0)
                        continue;

                    // Some word timed copies are missing whole verses, so those lose to a complete line timed one
                    int longest = found.Max(candidate => candidate.Length);
                    chosen = found
                        .Where(candidate => candidate.Length >= longest * 0.85f)
                        .OrderByDescending(candidate => Off(candidate.Result) <= 3f)
                        .ThenByDescending(candidate => candidate.Lines.Any(line => line.Words.Count > 0))
                        .ThenBy(candidate => Off(candidate.Result))
                        .First().Lines;
                }
                catch (Exception swallowed)
                {
                    Logs.Debug(swallowed);
                    continue;
                }

                yield return Pronounce(chosen);
                if (wanted())
                    done(chosen);
                yield break;
            }
        }

        // Fonts without Japanese and the like would only show boxes
        private static IEnumerator Pronounce(List<Line> parsed)
        {
            bool Unreadable(string text) => text.Any(c => char.IsLetter(c) && !activeFont.HasCharacter(c, true, true));

            List<Line> foreign = parsed.Where(line => Unreadable(line.Text)).ToList();
            List<Word> words = foreign.SelectMany(line => line.Words).Where(word => Unreadable(word.Text)).ToList();
            if (foreign.Count == 0)
                yield break;

            Dictionary<string, string> said = new Dictionary<string, string>();
            yield return Translations.GetPronunciations(foreign.Select(line => line.Text).Concat(words.Select(word => word.Text)), said);

            foreach (Line line in foreign)
                line.Text = said.GetValueOrDefault(line.Text, line.Text);
            foreach (Word word in words)
                word.Text = said.GetValueOrDefault(word.Text, word.Text);
        }

        private static List<Line> ParseLyricsFile(string file)
        {
            List<Line> parsed = new List<Line>();
            if (string.IsNullOrEmpty(file))
                return parsed;

            Word word = null;
            foreach (string raw in file.Split('\n'))
            {
                Match match = Regex.Match(raw.TrimEnd('\r'), @"^( *)(- )?(text|start_ms|end_ms): (.*)$");
                if (!match.Success)
                    continue;

                int indent = match.Groups[1].Length;
                bool starts = match.Groups[2].Success;
                string key = match.Groups[3].Value;
                string value = Unquote(match.Groups[4].Value);

                if (starts && indent == 0)
                {
                    parsed.Add(new Line { Text = value.Trim() });
                    word = null;
                }
                else if (parsed.Count == 0)
                    continue;
                else if (starts)
                {
                    word = new Word { Text = value.Trim() };
                    parsed[^1].Words.Add(word);
                }
                else if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float milliseconds))
                {
                    bool ofWord = indent > 2 && word != null;
                    if (key == "start_ms" && ofWord)
                        word.Start = milliseconds / 1000f;
                    else if (key == "start_ms")
                        parsed[^1].Start = milliseconds / 1000f;
                    else if (key == "end_ms" && !ofWord)
                        parsed[^1].End = milliseconds / 1000f;
                }
            }

            return parsed;
        }

        private static string Unquote(string value)
        {
            value = value.Trim();
            if (value.Length > 1 && value[0] == '\'' && value[^1] == '\'')
                return value[1..^1].Replace("''", "'");

            if (value.Length > 1 && value[0] == '"' && value[^1] == '"')
                return value[1..^1].Replace("\\\"", "\"").Replace("\\\\", "\\");

            return value;
        }

        private static List<Line> ParseSynced(string synced)
        {
            List<Line> parsed = new List<Line>();
            foreach (Match match in Regex.Matches(synced ?? "", @"^\[(\d+):(\d+(?:\.\d+)?)\](.*)$", RegexOptions.Multiline))
                parsed.Add(new Line
                {
                    Start = int.Parse(match.Groups[1].Value) * 60f + float.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture),
                    Text = match.Groups[3].Value.Trim()
                });

            return parsed;
        }

        private static (Line Line, float End) CurrentLine()
        {
            int index = lines.FindLastIndex(line => line.Start <= position);
            if (index < 0)
                return (null, 0f);

            Line line = lines[index];
            float next = index + 1 < lines.Count ? lines[index + 1].Start : line.Start + 5f;
            float end = line.End > line.Start ? line.End : next;

            return position > end + 3f || line.Text.Length == 0 ? (null, 0f) : (line, end);
        }

        private static Line builtLine;
        private static int builtWords;
        private static string builtText;

        // Word timed songs build the line up word by word, the rest show the whole line
        private static string CurrentText()
        {
            Line line = CurrentLine().Line;
            if (line == null)
                return null;

            if (line.Words.Count == 0)
                return line.Text;

            int started = 0;
            foreach (Word word in line.Words)
                if (word.Start <= position)
                    started++;

            if (line != builtLine || started != builtWords)
            {
                builtLine = line;
                builtWords = started;
                builtText = string.Join(" ", line.Words.Where(word => word.Start <= position).Select(word => word.Text));
            }
            return builtText;
        }

        public static void Enable(string moduleName)
        {
            QuickSong.EnsureInstalled(moduleName);
            track = null;
            lastName = null;
            nameLine = null;
            nameWords.Clear();
        }

        public static void Release()
        {
            if (!Manager.GetIndex("Media Integration").enabled)
                QuickSong.StopServer();
        }

        public static void ShowLyrics()
        {
            Tick();

            string text = QuickSong.Paused ? null : CurrentText();
            Notifications.SetPinned(string.IsNullOrEmpty(text) ? null : $"{"LYRICS".FormatTag("green")} {text}");
        }

        public static void HideLyrics()
        {
            Notifications.SetPinned(null);
            Release();
        }

        // Every word of a line is queued so a fast one is delayed, never skipped
        private static void QueueNameWords()
        {
            (Line line, float end) = CurrentLine();
            if (line == null || line == nameLine)
                return;

            bool joined = nameLine == null;
            if (!joined && line.Start < nameLine.Start)
                nameWords.Clear();

            nameLine = line;

            string[] words = line.Words.Count > 0 ? line.Words.Select(word => word.Text).ToArray() : line.Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            // No word timing, so spread them until the next line, with a longer wait after a comma. The cap is for long instrumental parts
            float Weight(string word) => word.TrimEnd('"', '\'', ')').EndsWith(",") ? 1.5f : 1f;
            float pace = Mathf.Min((end - line.Start) / Mathf.Max(words.Sum(Weight), 1f), 1f);
            float spread = line.Start;

            for (int i = 0; i < words.Length; i++)
            {
                float due = line.Words.Count > 0 ? line.Words[i].Start : spread;
                spread += pace * Weight(words[i]);
                if (!joined || due >= position - 0.3f)
                    nameWords.Enqueue((words[i], due));
            }
        }

        public static bool SkipBannedWords;

        public static void CycleName()
        {
            Tick();

            QueueNameWords();

            if (Time.time > lastLyricTime + 5f)
                RestoreName();

            if (QuickSong.Paused || Time.time < nextNameChange || nameWords.Count == 0 || nameWords.Peek().Due > position)
                return;

            string word = nameWords.Dequeue().Text;

            // Accents are split off so the plain letter is kept
            string name = new string(word.Normalize(NormalizationForm.FormD).ToUpperInvariant()
                .Where(c => c >= 'A' && c <= 'Z' || c >= '0' && c <= '9').Take(12).ToArray());

            // Lyrics swear, and a banned name gets you banned
            if (name.Length == 0)
                return;

            if (SkipBannedWords && !CheckAutoBanListForName.CheckBanList(name))
            {
                lastLyricTime = Time.time;
                return;
            }

            name = Modules.Categories.Safety.LookalikeName(name, out _);

            // A repeated word still counts as the song going on
            lastLyricTime = Time.time;
            if (name == lastName)
                return;

            nameBeforeLyrics ??= References.Computer.savedName;
            lastName = name;
            nextNameChange = Time.time + 0.1f;
            ChangeName(name);
        }

        private static void RestoreName()
        {
            if (nameBeforeLyrics == null)
                return;

            ChangeName(nameBeforeLyrics);
            nameBeforeLyrics = null;
            lastName = null;
        }

        public static void StopNameCycle()
        {
            RestoreName();
            Release();
        }

        private class SkyText
        {
            public TextMeshPro Label;
            public float Angle;
            public float Scale;
            public float Born;
            public float Ended = -1f;
        }

        private const float SkyFadeSeconds = 3f;
        private static readonly List<SkyText> sky = new List<SkyText>();
        private static Line skyLine;

        public static void ShowSkyLyrics()
        {
            Tick();

            Line line = QuickSong.Paused ? skyLine : CurrentLine().Line;
            if (line != skyLine)
            {
                if (skyLine != null && sky.Count > 0)
                    sky[^1].Ended = Time.time;

                skyLine = line;
                if (line != null)
                    sky.Add(SpawnSkyText());
            }

            for (int i = sky.Count - 1; i >= 0; i--)
            {
                SkyText entry = sky[i];
                float fade = entry.Ended < 0f ? 1f : 1f - (Time.time - entry.Ended) / SkyFadeSeconds;
                if (fade <= 0f || entry.Label == null)
                {
                    if (entry.Label != null)
                        Object.Destroy(entry.Label.gameObject);

                    sky.RemoveAt(i);
                    continue;
                }

                TextMeshPro label = entry.Label;
                if (entry.Ended < 0f && !QuickSong.Paused)
                {
                    string text = CurrentText() ?? "";
                    text = lowercaseMode ? text.ToLower() : uppercaseMode ? text.ToUpper() : text;
                    label.SafeSetText(text);
                }

                label.SafeSetFont(activeFont);
                label.SafeSetFontStyle(activeFontStyle);
                FollowMenuSettings(label);
                label.Chams();

                Color color = textColors[1].GetCurrentColor();
                color.a = fade;
                label.color = color;

                label.transform.localScale = Vector3.one * (entry.Scale * Mathf.SmoothStep(0.15f, 1f, (Time.time - entry.Born) / 0.6f));
            }
        }

        private static SkyText SpawnSkyText()
        {
            // Take the direction furthest from the lines still in the air, picking randomly among the clear ones
            float Clearance(float angle) => sky.Count == 0 ? 180f : sky.Min(entry => Mathf.Abs(Mathf.DeltaAngle(angle, entry.Angle)));

            float offset = UnityEngine.Random.Range(0f, 30f);
            List<float> angles = Enumerable.Range(0, 12).Select(i => i * 30f + offset).ToList();
            float needed = Mathf.Min(90f, angles.Max(Clearance));
            List<float> clear = angles.Where(angle => Clearance(angle) >= needed).ToList();
            float chosen = clear[UnityEngine.Random.Range(0, clear.Count)];

            float scale = References.Player.scale;
            Vector3 head = References.HeadCollider.transform.position;
            Vector3 position = head + (Quaternion.Euler(0f, chosen, 0f) * Vector3.forward * UnityEngine.Random.Range(9f, 13f)
                + Vector3.up * UnityEngine.Random.Range(2f, 6f)) * scale;

            TextMeshPro label = new GameObject("iiMenu_SkyLyric").AddComponent<TextMeshPro>();
            label.fontSize = 14f;
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.sizeDelta = new Vector2(12f, 8f);
            label.transform.position = position;
            label.transform.rotation = Quaternion.LookRotation(position - head);
            label.transform.localScale = Vector3.zero;

            return new SkyText { Label = label, Angle = chosen, Scale = scale, Born = Time.time };
        }

        public static void HideSkyLyrics()
        {
            foreach (SkyText entry in sky.Where(entry => entry.Label != null))
                Object.Destroy(entry.Label.gameObject);

            sky.Clear();
            skyLine = null;
            Release();
        }
    }
}
