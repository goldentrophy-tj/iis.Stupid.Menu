/*
 * ii's Stupid Menu  Modules/Classes/Social/JournalData.cs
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
using System.Globalization;
using System.Linq;

namespace iiMenu.Modules.Classes.Social
{
    public sealed class JournalDay
    {
        public float Seconds, BestSpeed;
        public int TagsMade, TagsTaken;
        public Dictionary<string, float> Maps = new Dictionary<string, float>();
        public Dictionary<string, int> Mods = new Dictionary<string, int>();
        public HashSet<string> Friends = new HashSet<string>();

        public void Add(JournalDay other)
        {
            Seconds += other.Seconds;
            BestSpeed = Math.Max(BestSpeed, other.BestSpeed);
            TagsMade += other.TagsMade;
            TagsTaken += other.TagsTaken;
            foreach (KeyValuePair<string, float> map in other.Maps)
                Maps[map.Key] = (Maps.TryGetValue(map.Key, out float before) ? before : 0f) + map.Value;
            foreach (KeyValuePair<string, int> mod in other.Mods)
                Mods[mod.Key] = (Mods.TryGetValue(mod.Key, out int before) ? before : 0) + mod.Value;
            Friends.UnionWith(other.Friends);
        }
    }

    /// <summary>What you did on each day, and what is worked out from it.</summary>
    public sealed class JournalData
    {
        public Dictionary<string, JournalDay> Days = new Dictionary<string, JournalDay>();
        public Dictionary<string, string> FriendNames = new Dictionary<string, string>();

        public static string Key(DateTime day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        /// <summary>Makes data read from a file safe to use.</summary>
        public void Repair()
        {
            Days = (Days ?? new Dictionary<string, JournalDay>()).Where(day => day.Value != null && DateTime.TryParseExact(day.Key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)).ToDictionary(day => day.Key, day => day.Value);
            FriendNames ??= new Dictionary<string, string>();
            foreach (JournalDay day in Days.Values)
            {
                day.Maps ??= new Dictionary<string, float>();
                day.Mods ??= new Dictionary<string, int>();
                day.Friends ??= new HashSet<string>();
            }
        }

        public JournalDay On(DateTime day)
        {
            string key = Key(day);
            if (!Days.TryGetValue(key, out JournalDay found))
                Days[key] = found = new JournalDay();
            return found;
        }

        /// <summary>The last seven days, today last. Days you did not play are null.</summary>
        public JournalDay[] Week(DateTime today) =>
            Enumerable.Range(-6, 7).Select(back => Days.TryGetValue(Key(today.AddDays(back)), out JournalDay day) ? day : null).ToArray();

        public static JournalDay Sum(IEnumerable<JournalDay> days)
        {
            JournalDay sum = new JournalDay();
            foreach (JournalDay day in days)
                if (day != null)
                    sum.Add(day);
            return sum;
        }

        /// <summary>Days in a row up to today. A day that has not been played yet does not break it until it is over.</summary>
        public int Streak(DateTime today)
        {
            DateTime day = Days.ContainsKey(Key(today)) ? today : today.AddDays(-1);
            int count = 0;
            while (Days.ContainsKey(Key(day)))
            {
                count++;
                day = day.AddDays(-1);
            }
            return count;
        }

        public int LongestStreak()
        {
            int longest = 0, count = 0;
            DateTime last = DateTime.MinValue;
            foreach (DateTime day in Days.Keys.Select(key => DateTime.ParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture)).OrderBy(day => day))
            {
                count = count > 0 && day == last.AddDays(1) ? count + 1 : 1;
                last = day;
                longest = Math.Max(longest, count);
            }
            return longest;
        }

        public static string Time(float seconds)
        {
            int minutes = (int)(seconds / 60f);
            return minutes < 60 ? $"{minutes}m" : $"{minutes / 60}h {minutes % 60}m";
        }
    }
}
