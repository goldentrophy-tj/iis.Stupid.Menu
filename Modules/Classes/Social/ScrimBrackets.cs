/*
 * ii's Stupid Menu  Modules/Classes/Social/ScrimBrackets.cs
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

using iiMenu.Modules.Classes.Matches;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using Valve.Newtonsoft.Json;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Social
{
    /// <summary>A bracket board for an evening of scrims. Yours is saved and shown to others with this on, and only you can change it.</summary>
    public static class ScrimBrackets
    {
        public const string User = "Scrim Brackets";
        private const byte Whole = 0, Gone = 1;
        private const int MostShared = 4;
        private const float Width = 1280f, Height = 860f;

        private static readonly string path = $"{PluginInfo.BaseDirectory}/iiMenu_Bracket.json";
        private static readonly Color32 green = new Color32(62, 158, 84, 255), red = new Color32(176, 62, 62, 255), gold = new Color32(255, 208, 84, 255), dark = new Color32(0, 0, 0, 110), line = new Color32(150, 156, 170, 200), blue = new Color32(56, 104, 176, 255), grey = new Color32(70, 74, 86, 255);

        private static readonly Part part = new Part();
        private static readonly Dictionary<int, (Bracket bracket, string name, bool gone)> shared = new Dictionary<int, (Bracket, string, bool)>();
        private static Bracket mine;
        private static bool on, loaded, dirty, draw;
        private static float sendAt;
        /// <summary>Whose bracket is on the board, 0 for yours.</summary>
        private static int shown;
        private static (int round, int match) picked = (-1, -1);
        private static SocialPanel panel;

        public static void Enable()
        {
            on = true;
            Load();
            SocialNet.Enable(SocialNet.Bracket, part);
        }

        public static void Disable()
        {
            on = false;
            SocialNet.Disable(SocialNet.Bracket);
            Close();
            shared.Clear();
            shown = 0;
        }

        private static void Load()
        {
            if (loaded)
                return;
            loaded = true;
            try
            {
                if (File.Exists(path))
                    mine = JsonConvert.DeserializeObject<Bracket>(File.ReadAllText(path), new JsonSerializerSettings { ObjectCreationHandling = ObjectCreationHandling.Replace });
            }
            catch (Exception e) { Logs.LogError($"Could not read the bracket: {e.Message}"); }
            if (mine?.Repair() != true)
                mine = null;
        }

        /// <summary>Saves your bracket, shows it again and sends it to the others.</summary>
        private static void Changed()
        {
            dirty = draw = true;
            shown = 0;
            try
            {
                if (mine != null)
                    File.WriteAllText(path, JsonConvert.SerializeObject(mine));
                else
                    File.Delete(path);
            }
            catch (Exception e) { Logs.LogError($"Could not save the bracket: {e.Message}"); }
        }

        public static void Update()
        {
            SocialNet.Update();
            if (dirty && Time.unscaledTime >= sendAt)
            {
                dirty = false;
                sendAt = Time.unscaledTime + 1f;
                Send(0);
            }
            if (panel == null || !ToyPlayer.Ready)
                return;
            panel.Update();
            if (panel != null && draw)
                Draw();
        }

        private static void Send(int target)
        {
            if (mine != null)
                SocialNet.Send(SocialNet.Bracket, target, Whole, mine.Write);
            else if (target == 0)
                SocialNet.Send(SocialNet.Bracket, 0, Gone, _ => { });
        }

        private sealed class Part : ISocialPart
        {
            public void Joined(int actor) => Send(actor);

            // Theirs stays on your board, so the evening can go on without them
            public void Left(int actor)
            {
                if (shared.TryGetValue(actor, out (Bracket bracket, string name, bool gone) entry))
                    shared[actor] = (entry.bracket, entry.name, true);
                draw = true;
            }

            public void NewRoom()
            {
                shared.Clear();
                shown = 0;
                draw = true;
            }

            public void Receive(int sender, byte kind, BinaryReader packet)
            {
                if (kind == Gone)
                {
                    shared.Remove(sender);
                    if (shown == sender)
                        shown = 0;
                    draw = true;
                    return;
                }
                Bracket bracket = kind == Whole ? Bracket.Read(packet) : null;
                if (bracket == null)
                    return;
                bool known = shared.ContainsKey(sender);
                if (!known && shared.Count >= MostShared)
                {
                    int old = shared.Where(entry => entry.Value.gone).Select(entry => entry.Key).FirstOrDefault();
                    if (old == 0)
                        return;
                    shared.Remove(old);
                    if (shown == old)
                        shown = 0;
                }
                string name = SocialNet.NameOf(sender);
                shared[sender] = (bracket, name, false);
                if (!known)
                {
                    if (mine == null && shown == 0)
                        shown = sender;
                    Notifications.SendFormat("purple", "BRACKETS", $"{name} shares a bracket. Open the Bracket Board to see it.");
                }
                draw = true;
            }
        }

        #region Changing it

        private static void Tell(string text) => Notifications.SendFormat("green", "BRACKETS", text);

        private static bool On
        {
            get
            {
                ToyPlayer.TurnOn(User);
                return on;
            }
        }

        private static string Fresh(string name)
        {
            name = SocialText.Clean(name, Bracket.NameLength);
            return name.Length == 0 || mine != null && mine.Slots.Any(other => string.Equals(other, name, StringComparison.OrdinalIgnoreCase)) ? null : name;
        }

        private static void Add(IEnumerable<string> names)
        {
            int added = 0;
            string refused = null;
            foreach (string wanted in names)
            {
                string name = Fresh(wanted);
                if (name == null)
                    continue;
                Bracket next = mine == null ? Bracket.Make(new[] { name }) : mine.Add(name);
                if (next == null)
                {
                    refused = name;
                    break;
                }
                mine = next;
                added++;
            }
            if (added > 0)
            {
                picked = (-1, -1);
                Changed();
            }
            if (refused != null)
                ToyPlayer.Error(mine.Count >= Bracket.Most ? $"A bracket has at most {Bracket.Most} players or teams." : $"There is no fair place left for {refused}. Rename somebody who left, or make a new bracket.");
            else if (added == 0)
                ToyPlayer.Error("There was no new name to add.");
            else
                Tell(added == 1 ? "Added 1 to the bracket." : $"Added {added} to the bracket.");
        }

        public static void AddNames()
        {
            if (On)
                Prompt("Who plays? Write players or teams with commas between them.", true, ("Add", () => Add(keyboardInput.Split(','))), ("Cancel", null));
        }

        public static void AddRoom()
        {
            if (!On)
                return;
            if (!SocialNet.InRoom)
                ToyPlayer.Error("You are not in a room.");
            else
                Add(Networking.NetPlayers.Where(player => player != null).Select(player => player.NickName));
        }

        public static void Shuffle()
        {
            if (!On || !Has())
                return;
            void Mix()
            {
                mine = Bracket.Make(mine.Names().OrderBy(_ => Random.value).ToList());
                picked = (-1, -1);
                Changed();
            }
            if (mine.Started)
                Prompt("Shuffling throws away the results so far.", ("Shuffle", Mix), ("Cancel", null));
            else
                Mix();
        }

        private static bool Has()
        {
            if (mine == null)
                ToyPlayer.Error("You have no bracket yet. Add players first.");
            return mine != null;
        }

        public static void Delete()
        {
            if (On && Has())
                Prompt("Delete your bracket and its results?", ("Delete", () =>
                {
                    mine = null;
                    picked = (-1, -1);
                    Changed();
                }), ("Cancel", null));
        }

        public static void Copy()
        {
            if (!On || (ShownBracket ?? mine) == null && !Has())
                return;
            GUIUtility.systemCopyBuffer = (ShownBracket ?? mine).Summary();
            Tell("Copied the bracket.");
        }

        public static void ShowPlayers()
        {
            if (!On || !Has())
                return;
            List<Module> rows = new List<Module> { new Module { name = "ExitBracketPlayers", displayName = "Exit Bracket Players", method = () => Manager.CurrentCategoryName = "Scrim Bracket Settings", isTogglable = false, toolTip = "Returns you back to the bracket settings.", legal = true } };
            for (int i = 0; i < mine.Slots.Length; i++)
            {
                int slot = i;
                string name = mine.Slots[i];
                if (name != null)
                    rows.Add(new Module { name = "BracketPlayer" + i, displayName = name + (mine.Lost(i) ? " <color=grey>out</color>" : ""), method = () => EditPlayer(slot), isTogglable = false, toolTip = "Renames this player or team, or takes them out.", legal = true });
            }
            Manager.modules["Temporary Category"] = rows.ToArray();
            Manager.CurrentCategoryName = "Temporary Category";
        }

        private static void EditPlayer(int slot)
        {
            Bracket edited = mine;
            string before = mine.Slots[slot];
            Prompt($"What should {before} be called? To swap somebody in for them, write the new name.", before, ("Rename", () =>
            {
                string name = SocialText.Clean(keyboardInput, Bracket.NameLength);
                bool same = string.Equals(name, before, StringComparison.OrdinalIgnoreCase);
                if (mine != edited || name.Length == 0 || !same && Fresh(name) == null)
                {
                    ToyPlayer.Error("That name is empty or taken.");
                    return;
                }
                mine.Slots[slot] = name;
                Changed();
                ShowPlayers();
            }), ("Take Out", () =>
            {
                if (mine != edited)
                    return;
                if (!mine.Remove(slot))
                {
                    ToyPlayer.Error($"{before} is out already.");
                    return;
                }
                Changed();
                ShowPlayers();
            }), ("Cancel", null));
        }

        /// <summary>Auto-Ref finished a match between these two teams.</summary>
        public static void MatchOver(string left, string right, int leftScore, int rightScore)
        {
            if (!on || mine == null || !mine.Find(left, right, out int round, out int match, out bool turned))
                return;
            if (leftScore == rightScore)
            {
                Tell($"{left} against {right} was a tie. Pick who goes on at the Bracket Board.");
                return;
            }
            bool first = leftScore > rightScore != turned;
            mine.SetWinner(round, match, first ? 0 : 1, turned ? $"{rightScore}-{leftScore}" : $"{leftScore}-{rightScore}");
            Changed();
            Tell(mine.Champion != null ? $"{mine.Champion} wins the bracket." : $"{(first != turned ? left : right)} goes on in the bracket.");
        }

        #endregion

        #region Board

        private static Bracket ShownBracket => shown == 0 ? mine : shared.TryGetValue(shown, out (Bracket bracket, string name, bool gone) entry) ? entry.bracket : null;

        public static void Open()
        {
            if (!On || !ToyPlayer.Ready)
                return;
            if (panel == null)
            {
                ToyWorld.Use(User);
                panel = new SocialPanel("BracketBoard", new Vector2(Width, Height), 1f);
                Draw();
            }
            panel.Summon(0.8f);
        }

        private static void Close()
        {
            if (panel == null)
                return;
            panel.Remove();
            panel = null;
            ToyWorld.Drop(User);
        }

        private static void Next()
        {
            List<int> all = shared.Keys.OrderBy(actor => actor).ToList();
            if (mine != null)
                all.Insert(0, 0);
            if (all.Count > 0)
                shown = all[(all.IndexOf(shown) + 1) % all.Count];
            picked = (-1, -1);
            draw = true;
        }

        private static void TakeOver()
        {
            Bracket theirs = ShownBracket;
            if (shown == 0 || theirs == null)
                return;
            int from = shown;
            void Take()
            {
                mine = theirs;
                shared.Remove(from);
                picked = (-1, -1);
                Changed();
            }
            if (mine != null)
                Prompt("This replaces your own bracket.", ("Take Over", Take), ("Cancel", null));
            else
                Take();
        }

        private static void Draw()
        {
            draw = false;
            Bracket bracket = ShownBracket;
            Transform page = panel.Clear();
            ToyPanel board = panel.Panel;
            bool own = shown == 0;
            string title = own ? User : $"Bracket of {shared[shown].name}";
            board.Text(page, new Rect(36f, 20f, 480f, 54f), title, 38f, TextAlignmentOptions.MidlineLeft);
            if (shared.Count > (mine != null ? 0 : 1))
                board.Button(page, new Rect(Width - 320f, 24f, 220f, 48f), "Next Bracket", Next, height: 24f);
            board.Button(page, new Rect(Width - 82f, 24f, 54f, 48f), "X", Close, height: 28f, color: red);
            if (bracket == null)
            {
                board.Text(page, new Rect(140f, 360f, Width - 280f, 50f), "No bracket yet. Add players or teams in the Scrim Bracket Settings.", 30f);
                return;
            }

            string champion = bracket.Champion;
            if (champion != null)
                board.Text(page, new Rect(530f, 20f, 420f, 54f), $"{champion} wins", 36f, color: gold);

            const float top = 128f, floor = 760f, left = 32f;
            float column = (Width - left * 2f) / bracket.Rounds, wide = Mathf.Min(column - 46f, 300f);
            for (int round = 0; round < bracket.Rounds; round++)
            {
                float x = left + round * column + (column - wide - 46f) * 0.5f;
                int matches = bracket.Wins[round].Length;
                float space = (floor - top) / matches, tall = Mathf.Min(space - 10f, 84f);
                board.Text(page, new Rect(x, 88f, wide, 32f), bracket.RoundName(round), 23f);
                for (int match = 0; match < matches; match++)
                {
                    float middle = top + (match + 0.5f) * space;
                    if (round + 1 < bracket.Rounds)
                    {
                        float next = left + (round + 1) * column + (column - wide - 46f) * 0.5f, turn = (x + wide + next) * 0.5f, target = top + (match / 2 * 2 + 1f) * space;
                        board.Box(page, new Rect(x + wide, middle - 1.5f, turn - x - wide, 3f), line, 1f);
                        board.Box(page, new Rect(turn - 1.5f, Mathf.Min(middle, target) - 1.5f, 3f, Mathf.Abs(target - middle) + 3f), line, 1f);
                        if (match % 2 == 0)
                            board.Box(page, new Rect(turn, target - 1.5f, next - turn, 3f), line, 1f);
                    }
                    DrawMatch(board, page, bracket, round, match, new Rect(x, middle - tall * 0.5f, wide, tall), own);
                }
            }

            if (!own)
            {
                bool gone = shared[shown].gone;
                board.Text(page, new Rect(36f, 786f, 800f, 50f), gone ? $"{shared[shown].name} is gone. You can go on with this bracket." : $"Only {shared[shown].name} can change this bracket.", 24f, TextAlignmentOptions.MidlineLeft);
                if (gone)
                    board.Button(page, new Rect(Width - 260f, 782f, 224f, 56f), "Take Over", TakeOver, height: 26f, color: green);
                return;
            }
            (int at, int which) = picked;
            if (!bracket.Playable(at, which))
            {
                board.Text(page, new Rect(36f, 786f, Width - 72f, 50f), "Press a match to pick who won or to put it on the Match Scoreboard.", 24f);
                return;
            }
            string one = bracket.Name(bracket.At(at, which, 0)), two = bracket.Name(bracket.At(at, which, 1));
            board.Button(page, new Rect(36f, 782f, 330f, 56f), $"{one} wins", () => Win(0), height: 25f, color: green);
            board.Button(page, new Rect(380f, 782f, 330f, 56f), $"{two} wins", () => Win(1), height: 25f, color: green);
            board.Button(page, new Rect(724f, 782f, 200f, 56f), "Clear Result", () =>
            {
                mine.ClearMatch(picked.round, picked.match);
                Changed();
            }, height: 25f, color: red);
            board.Button(page, new Rect(938f, 782f, 306f, 56f), "Put on Scoreboard", () =>
            {
                if (MatchBoard.SetTeams(one, two))
                    Tell($"The next match is {one} against {two}. Auto-Ref puts the winner here.");
            }, height: 25f, color: blue);
        }

        private static void Win(int side)
        {
            if (mine == null || !mine.SetWinner(picked.round, picked.match, side))
                return;
            Changed();
            if (mine.Champion != null)
                Tell($"{mine.Champion} wins the bracket.");
        }

        private static void DrawMatch(ToyPanel board, Transform page, Bracket bracket, int round, int match, Rect area, bool own)
        {
            bool playable = bracket.Playable(round, match);
            if (own && picked == (round, match))
                board.Box(page, new Rect(area.x - 4f, area.y - 4f, area.width + 8f, area.height + 8f), gold, 12f);
            if (own && playable)
                board.Button(page, area, "", () =>
                {
                    picked = (round, match);
                    draw = true;
                }, color: grey);
            else
                board.Box(page, area, dark, 10f);

            Bracket.Spot winner = bracket.Winner(round, match);
            float half = area.height * 0.5f;
            for (int side = 0; side < 2; side++)
            {
                Bracket.Spot spot = bracket.At(round, match, side);
                string name = bracket.Name(spot);
                bool won = name != null && winner.Known && winner.Slot == spot.Slot, lost = name != null && winner.Known && !won;
                Rect row = new Rect(area.x + 8f, area.y + side * half + 3f, area.width - 16f, half - 6f);
                if (won)
                    board.Box(page, row, green, 8f);
                board.Text(page, new Rect(row.x + 10f, row.y, row.width - 76f, row.height), name ?? (spot.Known ? "-" : ""), Mathf.Min(26f, half * 0.72f), TextAlignmentOptions.MidlineLeft, lost ? (Color)new Color32(150, 154, 166, 255) : Color.white);
                string[] score = bracket.Scores[round][match]?.Split('-');
                if (score?.Length == 2)
                    board.Text(page, new Rect(row.xMax - 62f, row.y, 52f, row.height), score[side], Mathf.Min(26f, half * 0.72f), TextAlignmentOptions.MidlineRight, Color.white);
            }
        }

        #endregion
    }
}
