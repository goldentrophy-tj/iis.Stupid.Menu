/*
 * ii's Stupid Menu  Modules/Classes/Stream/ChatVotes.cs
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

using System.Collections.Generic;
using System.Text;

namespace iiMenu.Modules.Classes.Stream
{
    /// <summary>Counts votes and reads the one command out of stream chat. Chat is only ever compared with fixed answers, nothing of it is kept or shown.</summary>
    public sealed class ChatVotes
    {
        public const int MaxChoices = 4;
        private const int MaxVoters = 50000;
        private const int MaxLength = 40;

        private readonly Dictionary<string, int> voters = new Dictionary<string, int>();
        private readonly int[] counts = new int[MaxChoices];
        private readonly HashSet<string> known = new HashSet<string>();
        private int choices;
        private bool commands;
        private string picked;

        public void Open(int howMany)
        {
            lock (voters)
            {
                voters.Clear();
                System.Array.Clear(counts, 0, counts.Length);
                choices = howMany;
            }
        }

        /// <summary>Stops counting. The counts stay until the next vote opens.</summary>
        public void Close()
        {
            lock (voters) choices = 0;
        }

        /// <summary>Starts to listen for "!effect name" with one of these plain names, or stops when it is null.</summary>
        public void Listen(IEnumerable<string> names)
        {
            lock (voters)
            {
                picked = null;
                commands = names != null;
                known.Clear();
                if (commands) known.UnionWith(names);
            }
        }

        /// <summary>The first effect that was asked for since the last call, or null.</summary>
        public string TakePick()
        {
            lock (voters)
            {
                string pick = picked;
                picked = null;
                return pick;
            }
        }

        public int Count(int[] into)
        {
            lock (voters)
            {
                counts.CopyTo(into, 0);
                return voters.Count;
            }
        }

        /// <summary>Takes one chat message, from any thread. The last vote of a viewer is the one that counts.</summary>
        public void Hear(string viewer, string text)
        {
            if (string.IsNullOrEmpty(viewer) || viewer.Length > 80 || string.IsNullOrEmpty(text) || text.Length > MaxLength) return;

            lock (voters)
            {
                if (commands)
                {
                    if (picked != null) return;
                    string name = Command(text);
                    if (name != null && known.Contains(name)) picked = name;
                    return;
                }

                int vote = Vote(text) - 1;
                if (vote < 0 || vote >= choices) return;
                if (voters.TryGetValue(viewer, out int old))
                {
                    if (old == vote) return;
                    counts[old]--;
                }
                else if (voters.Count >= MaxVoters) return;
                voters[viewer] = vote;
                counts[vote]++;
            }
        }

        /// <summary>Reads "2", "!2", "#2", "vote 2" and "!vote 2". Anything else is 0.</summary>
        public static int Vote(string text)
        {
            text = text.Trim();
            if (text.StartsWith("!")) text = text.Substring(1);
            if (text.StartsWith("vote ", System.StringComparison.OrdinalIgnoreCase)) text = text.Substring(5).TrimStart();
            if (text.StartsWith("#")) text = text.Substring(1);
            return text.Length == 1 && text[0] >= '1' && text[0] <= '9' ? text[0] - '0' : 0;
        }

        public static string Command(string text)
        {
            text = text.Trim();
            return text.StartsWith("!effect ", System.StringComparison.OrdinalIgnoreCase) ? Plain(text.Substring(8)) : null;
        }

        public static string Plain(string text)
        {
            StringBuilder plain = new StringBuilder();
            foreach (char c in text)
                if (c >= 'a' && c <= 'z' || c >= '0' && c <= '9') plain.Append(c);
                else if (c >= 'A' && c <= 'Z') plain.Append((char)(c + 32));
            return plain.ToString();
        }
    }
}
