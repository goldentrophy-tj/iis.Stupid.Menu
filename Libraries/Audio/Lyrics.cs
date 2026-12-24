/*
 * ii's Stupid Menu  Libraries/Audio/Lyrics.cs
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
using iiMenu.Libraries.QuickSongWS;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;
using Valve.Newtonsoft.Json.Linq;
using static iiMenu.Libraries.Networking.LocalPlayer;

namespace iiMenu.Libraries.Audio
{
    public static class Lyrics
    {
        private class Word
        {
            public string Text;
            public float Start;
        }

        private class Line
        {
            public string Text;
            public float Start;
            public float End = -1f;
            public readonly List<Word> Words = new List<Word>();
        }

        private static List<Line> lines = new List<Line>();
        private static string track;
        private static float position;
        private static float lastSample = -1f;
        private static float nextPoll;
        private static int lastTick = -1;
        private static float nextNameChange;
        private static string lastName;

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

            string current = $"{QuickSong.Artist}\n{QuickSong.Title}";
            if (current != track)
            {
                track = current;
                lines = new List<Line>();
                lastSample = -1f;
                Coroutines.instance.StartCoroutine(Fetch(current, QuickSong.Artist, QuickSong.Title, QuickSong.EndTime - QuickSong.StartTime));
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

        private static IEnumerator Fetch(string key, string artist, string title, float duration)
        {
            if (string.IsNullOrEmpty(title) || title == "Unknown")
                yield break;

            title = Regex.Replace(title, @"\([^)]*\)|\[[^\]]*\]", "").Trim();
            artist = artist.Replace(" - Topic", "").Trim();

            using UnityWebRequest request = UnityWebRequest.Get($"https://lrclib.net/api/search?track_name={Uri.EscapeDataString(title)}&artist_name={Uri.EscapeDataString(artist)}");
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success || key != track)
                yield break;

            try
            {
                float Off(JToken result) => duration > 0f ? Mathf.Abs(((float?)result["duration"] ?? 0f) - duration) : 0f;

                JToken best = JArray.Parse(request.downloadHandler.text)
                    .Where(result => (!string.IsNullOrEmpty((string)result["lyricsfile"]) || !string.IsNullOrEmpty((string)result["syncedLyrics"])) && Off(result) <= 10f)
                    .OrderByDescending(result => Off(result) <= 3f)
                    .ThenByDescending(result => (bool?)result["hasWordSync"] ?? false)
                    .ThenBy(Off)
                    .FirstOrDefault();

                if (best == null)
                    yield break;

                List<Line> parsed = ParseLyricsFile((string)best["lyricsfile"]);
                lines = parsed.Count > 0 ? parsed : ParseSynced((string)best["syncedLyrics"]);
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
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

        // Word timed songs build the line up word by word, the rest show the whole line
        private static string CurrentText()
        {
            Line line = CurrentLine().Line;
            if (line == null)
                return null;

            return line.Words.Count == 0 ? line.Text : string.Join(" ", line.Words.Where(word => word.Start <= position).Select(word => word.Text));
        }

        private static string CurrentWord()
        {
            (Line line, float end) = CurrentLine();
            if (line == null)
                return null;

            if (line.Words.Count > 0)
                return line.Words.LastOrDefault(word => word.Start <= position)?.Text;

            // No word timing, so spread the words evenly over the line
            string[] words = line.Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
                return null;

            float progress = Mathf.InverseLerp(line.Start, end, position);
            return words[Mathf.Min((int)(progress * words.Length), words.Length - 1)];
        }

        public static void Enable(string moduleName)
        {
            QuickSong.EnsureInstalled(moduleName);
            track = null;
            lastName = null;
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

        public static void CycleName()
        {
            Tick();

            if (QuickSong.Paused || Time.time < nextNameChange)
                return;

            string name = new string((CurrentWord() ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).Take(12).ToArray());
            if (name.Length == 0 || name == lastName)
                return;

            lastName = name;
            nextNameChange = Time.time + 0.3f;
            ChangeName(name);
        }
    }
}
