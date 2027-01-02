/*
 * ii's Stupid Menu  Modules/Classes/Social/PlayerJournal.cs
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

using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using Valve.Newtonsoft.Json;
using static iiMenu.Frontend.Prompts;

namespace iiMenu.Modules.Classes.Social
{
    /// <summary>Counts what you do while it is on, and shows it with charts. It is one file on this computer and nothing is ever sent.</summary>
    public static class PlayerJournal
    {
        public const string User = "Player Journal";
        private const float SpeedTime = 0.1f, SlowTime = 1f, SaveTime = 30f, Width = 1180f, Height = 800f;
        // Faster than any mod moves you, so it is a teleport
        private const float MostSpeed = 200f;

        private static readonly string path = $"{PluginInfo.BaseDirectory}/iiMenu_Journal.json";
        private static JournalData data;
        private static JournalDay today;
        private static DateTime date;
        private static bool on, changed;
        private static float speedAt, slowAt, saveAt, drawAt, lastSpeed, lastSlow;
        private static Task writes = Task.CompletedTask;

        public static void Enable()
        {
            if (data == null)
            {
                try
                {
                    if (File.Exists(path))
                        data = JsonConvert.DeserializeObject<JournalData>(File.ReadAllText(path));
                }
                catch (Exception e)
                {
                    Logs.LogError($"Could not read the journal: {e.Message}");
                    try { File.Copy(path, path + ".broken", true); }
                    catch (Exception swallowed) { Logs.Debug(swallowed); }
                }
                data ??= new JournalData();
                data.Repair();
            }
            on = true;
            today = null;
            lastSpeed = 0f;
            lastSlow = Time.unscaledTime;
            saveAt = Time.unscaledTime + SaveTime;
            Application.quitting += Save;
        }

        public static void Disable()
        {
            on = false;
            Application.quitting -= Save;
            ClosePanel();
            Save();
            today = null;
        }

        private static JournalDay Today
        {
            get
            {
                if (today == null || DateTime.Now.Date != date)
                {
                    date = DateTime.Now.Date;
                    today = data.On(date);
                    changed = true;
                }
                return today;
            }
        }

        private static void Save()
        {
            if (!changed)
                return;
            changed = false;
            string text = JsonConvert.SerializeObject(data);
            writes = writes.ContinueWith(_ =>
            {
                try
                {
                    File.WriteAllText(path + ".tmp", text);
                    File.Copy(path + ".tmp", path, true);
                    File.Delete(path + ".tmp");
                }
                catch (Exception e) { Logs.LogError($"Could not save the journal: {e.Message}"); }
            }, TaskScheduler.Default);
            if (!on)
                writes.Wait(2000);
        }

        public static void Tagged(NetPlayer tagged, NetPlayer tagger)
        {
            if (!on || tagged == tagger)
                return;
            if (tagger.IsLocal)
                Today.TagsMade++;
            else if (tagged.IsLocal)
                Today.TagsTaken++;
            else
                return;
            changed = true;
        }

        public static void Used(string name)
        {
            if (!on || Manager.modules.Any(list => list.Key.EndsWith("Settings") && list.Value.Any(module => module.name == name)))
                return;
            name = Strings.ClearTags(name);
            Today.Mods[name] = (Today.Mods.TryGetValue(name, out int before) ? before : 0) + 1;
            changed = true;
        }

        public static void Update()
        {
            if (!ToyPlayer.Ready)
                return;
            float now = Time.unscaledTime;
            if (now >= speedAt)
            {
                speedAt = now + SpeedTime;
                // Counts once it lasted for two looks, so a single spike does not
                float speed = ToyPlayer.Velocity.magnitude, lasted = Mathf.Min(speed, lastSpeed);
                lastSpeed = speed;
                if (lasted > Today.BestSpeed && lasted < MostSpeed)
                {
                    Today.BestSpeed = lasted;
                    changed = true;
                }
            }
            if (now >= slowAt)
            {
                slowAt = now + SlowTime;
                CountTime(Mathf.Min(now - lastSlow, 5f));
                lastSlow = now;
            }
            if (now >= saveAt)
            {
                saveAt = now + SaveTime;
                Save();
            }
            if (panel == null)
                return;
            panel.Update();
            if (panel != null && now >= drawAt)
                Draw();
        }

        private static void CountTime(float seconds)
        {
            JournalDay day = Today;
            day.Seconds += seconds;
            if (References.LocalRig.zoneEntity != null && References.LocalRig.zoneEntity.currentZone != GTZone.none)
            {
                string map = AutoSetups.PlaceNow() ?? References.LocalRig.zoneEntity.currentZone.ToString();
                day.Maps[map] = (day.Maps.TryGetValue(map, out float before) ? before : 0f) + seconds;
            }
            foreach (NetPlayer friend in Friends.GetAllFriendsInRoom())
            {
                day.Friends.Add(friend.UserId);
                data.FriendNames[friend.UserId] = Players.CleanPlayerName(friend.NickName);
            }
            changed = true;
        }

        #region Page

        private static readonly string[] charts = { "Time", "Tags", "Speed" };
        private static readonly Color32 blue = new Color32(86, 156, 255, 255), orange = new Color32(240, 140, 60, 255), faint = new Color32(0, 0, 0, 90), red = new Color32(176, 62, 62, 255);
        private static SocialPanel panel;
        private static int chart;
        private static bool allTime;

        public static void Open()
        {
            ToyPlayer.TurnOn(User);
            if (!on || !ToyPlayer.Ready)
                return;
            if (panel == null)
            {
                ToyWorld.Use(User);
                panel = new SocialPanel("PlayerJournal", new Vector2(Width, Height), 0.8f);
                Draw();
            }
            panel.Summon();
        }

        private static void ClosePanel()
        {
            if (panel == null)
                return;
            panel.Remove();
            panel = null;
            ToyWorld.Drop(User);
        }

        public static void Clear() =>
            Prompt("Delete everything in your journal? This can't be undone.", ("Delete", () =>
            {
                data = new JournalData();
                today = null;
                changed = false;
                try { File.Delete(path); }
                catch (Exception e) { Logs.LogError($"Could not delete the journal: {e.Message}"); }
                Notifications.SendFormat("green", "JOURNAL", "Your journal is empty now.");
            }), ("Cancel", null));

        private static void Draw()
        {
            drawAt = Time.unscaledTime + 10f;
            DateTime day = DateTime.Now.Date;
            _ = Today;
            JournalDay[] week = data.Week(day);
            JournalDay sum = JournalData.Sum(allTime ? data.Days.Values : (IEnumerable<JournalDay>)week);

            Transform page = panel.Clear();
            ToyPanel board = panel.Panel;
            board.Text(page, new Rect(36f, 22f, 420f, 56f), User, 42f, TextAlignmentOptions.MidlineLeft);
            board.Button(page, new Rect(560f, 26f, 210f, 50f), "Last 7 Days", () => { allTime = false; drawAt = 0f; }, () => !allTime, 24f);
            board.Button(page, new Rect(784f, 26f, 210f, 50f), "All Time", () => { allTime = true; drawAt = 0f; }, () => allTime, 24f);
            board.Button(page, new Rect(Width - 82f, 26f, 54f, 50f), "X", ClosePanel, height: 28f, color: red);

            int streak = data.Streak(day);
            (string name, string value)[] tiles =
            {
                ("Days in a row", $"{streak} <size=55%>best {data.LongestStreak()}</size>"),
                ("Played", JournalData.Time(sum.Seconds)),
                ("Tags made", sum.TagsMade.ToString()),
                ("Times tagged", sum.TagsTaken.ToString()),
                ("Best speed", $"{sum.BestSpeed:0.0} <size=55%>m/s</size>"),
                ("Friends met", sum.Friends.Count.ToString())
            };
            for (int i = 0; i < tiles.Length; i++)
            {
                float x = 28f + i * 189f;
                board.Box(page, new Rect(x, 96f, 179f, 108f), faint, 16f);
                board.Text(page, new Rect(x + 12f, 104f, 155f, 30f), tiles[i].name, 20f);
                board.Text(page, new Rect(x + 8f, 136f, 163f, 58f), tiles[i].value, 42f);
            }

            board.Box(page, new Rect(28f, 220f, 1124f, 300f), faint, 18f);
            for (int i = 0; i < charts.Length; i++)
            {
                int index = i;
                board.Button(page, new Rect(44f + i * 130f, 234f, 120f, 42f), charts[i], () => { chart = index; drawAt = 0f; }, () => chart == index, 22f);
            }
            board.Text(page, new Rect(690f, 234f, 446f, 42f), chart == 0 ? "Hours and minutes played each day" : chart == 1 ? "<color=#569CFF>Tags made</color> and <color=#F08C3C>times tagged</color> each day" : "Best speed each day in m/s", 21f, TextAlignmentOptions.MidlineRight);
            DrawBars(board, page, week, day);

            string time = allTime ? "All time" : "Last 7 days";
            DrawList(board, page, 28f, "Maps", sum.Maps.OrderByDescending(map => map.Value).Select(map => (map.Key, JournalData.Time(map.Value), map.Value)));
            DrawList(board, page, 408f, "Favorite Mods", sum.Mods.OrderByDescending(mod => mod.Value).Select(mod => (mod.Key, $"{mod.Value}x", (float)mod.Value)));
            DrawList(board, page, 788f, "Friends", sum.Friends.Select(id => (data.FriendNames.TryGetValue(id, out string name) ? name : "Someone", data.Days.Values.Count(played => played.Friends.Contains(id)))).OrderByDescending(friend => friend.Item2).Select(friend => (friend.Item1, friend.Item2 == 1 ? "1 day" : $"{friend.Item2} days", (float)friend.Item2)));
            board.Text(page, new Rect(28f, 768f, 1124f, 24f), $"{time}. Counted on this computer while {User} is on.", 17f);
        }

        private static void DrawBars(ToyPanel board, Transform page, JournalDay[] week, DateTime today)
        {
            const float floor = 480f, tall = 158f;
            float First(JournalDay day) => day == null ? 0f : chart == 0 ? day.Seconds : chart == 1 ? day.TagsMade : day.BestSpeed;
            float Second(JournalDay day) => day == null || chart != 1 ? 0f : day.TagsTaken;
            float most = Mathf.Max(0.001f, week.Max(day => Mathf.Max(First(day), Second(day))));

            board.Box(page, new Rect(44f, floor, 1092f, 2f), new Color32(255, 255, 255, 90), 1f);
            for (int i = 0; i < 7; i++)
            {
                float middle = 44f + (i + 0.5f) * 156f;
                board.Text(page, new Rect(middle - 70f, floor + 6f, 140f, 28f), i == 6 ? "Today" : today.AddDays(i - 6).ToString("ddd"), 21f);
                int bars = chart == 1 ? 2 : 1;
                for (int bar = 0; bar < bars; bar++)
                {
                    float value = bar == 0 ? First(week[i]) : Second(week[i]), width = bars == 2 ? 50f : 76f;
                    if (value <= 0f)
                        continue;
                    float x = middle - (bars * width + (bars - 1) * 4f) * 0.5f + bar * (width + 4f), height = Mathf.Max(3f, value / most * tall);
                    board.Box(page, new Rect(x, floor - height, width, height), bar == 0 ? blue : orange, Mathf.Min(6f, height * 0.5f));
                    board.Text(page, new Rect(x - 20f, floor - height - 28f, width + 40f, 26f), chart == 0 ? JournalData.Time(value) : chart == 1 ? value.ToString("0") : value.ToString("0.0"), 20f);
                }
            }
        }

        private static void DrawList(ToyPanel board, Transform page, float x, string title, IEnumerable<(string name, string value, float amount)> rows)
        {
            board.Box(page, new Rect(x, 534f, 364f, 228f), faint, 18f);
            board.Text(page, new Rect(x + 16f, 540f, 332f, 34f), title, 24f, TextAlignmentOptions.MidlineLeft);
            (string name, string value, float amount)[] top = rows.Take(5).ToArray();
            for (int i = 0; i < top.Length; i++)
            {
                float y = 578f + i * 35f;
                board.Box(page, new Rect(x + 16f, y + 28f, Mathf.Max(4f, 332f * top[i].amount / Mathf.Max(top[0].amount, 0.001f)), 3f), blue, 1f);
                board.Text(page, new Rect(x + 16f, y, 236f, 28f), top[i].name, 20f, TextAlignmentOptions.MidlineLeft);
                board.Text(page, new Rect(x + 252f, y, 96f, 28f), top[i].value, 20f, TextAlignmentOptions.MidlineRight);
            }
            if (top.Length == 0)
                board.Text(page, new Rect(x + 16f, 590f, 332f, 40f), "Nothing yet", 20f);
        }

        #endregion
    }
}
