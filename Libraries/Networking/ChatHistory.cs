/*
 * ii's Stupid Menu  Libraries/Networking/ChatHistory.cs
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

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Valve.Newtonsoft.Json.Linq;

namespace iiMenu.Libraries.Networking
{
    // A chat file is {"messages":[display lines],"details":[...]}. Older versions only know "messages" and leave "details" as it is.
    public static class ChatHistory
    {
        private const int MaxMessages = 200;
        private const string Padding = "        ";

        private class Entry
        {
            public string Text;
            public string Cid;
            public long Id;
            public long Time;
        }

        private static List<Entry> Load(string path)
        {
            List<Entry> entries = new List<Entry>();
            if (!File.Exists(path))
                return entries;

            JObject json = JObject.Parse(File.ReadAllText(path));
            JArray details = json["details"] as JArray ?? new JArray();
            int next = 0;

            foreach (string text in json["messages"]?.ToObject<List<string>>() ?? new List<string>())
            {
                // An older version may have added lines at the end or dropped them from the start, so the two lists are matched by text
                int found = next;
                while (found < details.Count && (string)details[found]["text"] != text)
                    found++;

                if (found == details.Count)
                {
                    entries.Add(new Entry { Text = text });
                    continue;
                }

                JToken detail = details[found];
                entries.Add(new Entry { Text = text, Cid = (string)detail["cid"], Id = (long?)detail["id"] ?? 0, Time = (long?)detail["time"] ?? 0 });
                next = found + 1;
            }

            return entries;
        }

        private static void Save(string path, List<Entry> entries)
        {
            if (entries.Count > MaxMessages)
                entries.RemoveRange(0, entries.Count - MaxMessages);

            File.WriteAllText(path, new JObject
            {
                ["messages"] = new JArray(entries.Select(entry => entry.Text)),
                ["details"] = new JArray(entries.Where(entry => entry.Time != 0).Select(entry => new JObject
                {
                    ["text"] = entry.Text,
                    ["cid"] = entry.Cid,
                    ["id"] = entry.Id,
                    ["time"] = entry.Time
                }))
            }.ToString());
        }

        public static void Add(string path, string text, string cid, long id, long time)
        {
            List<Entry> entries = Load(path);
            entries.Add(new Entry { Text = text, Cid = cid, Id = id, Time = time != 0 ? time : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() });
            Save(path, entries);
        }

        // A line without details was written by an older version, so only its side, and its text after the name, can be compared
        private static bool IsSameLine(string line, bool own, string message)
        {
            if (line.StartsWith(Padding, StringComparison.Ordinal) != own)
                return false;

            int start = line.IndexOf("]</color> ", StringComparison.Ordinal);
            if (start < 0)
                return false;

            string text = line.Substring(start + "]</color> ".Length);
            if (!own && text.EndsWith(Padding, StringComparison.Ordinal))
                text = text.Substring(0, text.Length - Padding.Length);

            return (text.Length > 500 ? text.Substring(0, 500) : text) == message;
        }

        // Returns whether the lines to show changed
        public static bool Merge(string path, JArray history, Func<JToken, (string Color, string Message)> clean, Func<bool, string, string, string> format)
        {
            if (history == null || history.Count == 0)
                return false;

            List<Entry> entries = Load(path);
            List<string> before = entries.Select(entry => entry.Text).ToList();
            List<Entry> missing = new List<Entry>();
            bool dirty = false;

            // Newest first, so a repeated text is matched with its latest line
            foreach (JToken data in history.Reverse())
            {
                (string color, string message) = clean(data);
                if (message == null)
                    continue;

                bool own = (bool)data["own"];
                long id = (long)data["id"], time = (long)data["time"];
                string cid = (string)data["cid"];

                // The time is compared too, because IDs start over if the server's database is ever replaced
                if (entries.Any(entry => entry.Id == id && entry.Time == time))
                    continue;

                dirty = true;
                Entry known = (cid != null ? entries.FindLast(entry => entry.Cid == cid) : null)
                    ?? entries.FindLast(entry => entry.Time == 0 && IsSameLine(entry.Text, own, message));

                if (known == null)
                    missing.Add(new Entry { Text = format(own, color, message), Cid = cid, Id = id, Time = time });
                else
                {
                    known.Id = id;
                    known.Time = time;
                }
            }

            if (!dirty)
                return false;

            // Lines without a time stay behind the line they followed
            long last = 0;
            List<(Entry Entry, long Time)> ordered = entries.Select(entry => (entry, last = entry.Time != 0 ? entry.Time : last)).ToList();
            missing.Reverse();
            ordered.AddRange(missing.Select(entry => (entry, entry.Time)));
            entries = ordered.OrderBy(pair => pair.Time).Select(pair => pair.Entry).ToList();

            Save(path, entries);
            return !before.SequenceEqual(entries.Select(entry => entry.Text));
        }
    }
}
