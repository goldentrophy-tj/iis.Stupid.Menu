/*
 * ii's Stupid Menu  Modules/Classes/Match/MatchBoard.cs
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

using iiMenu.Modules.Classes.Cameras;
using iiMenu.Modules.Classes.Social;
using GorillaGameModes;
using GorillaTagScripts;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Modules.Categories;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Valve.Newtonsoft.Json;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Matches
{
    /// <summary>The two team scoreboard on the computer screen, and what connects the referee to the game, the menu and the voice.</summary>
    public static class MatchBoard
    {
        private const float TickTime = 0.05f;
        private const int NameLimit = 16;

        public static readonly MatchRules Rules = new MatchRules();
        public static readonly string[] ThemeNames = { "Menu", "Broadcast", "Dark", "Light" };
        public static readonly string[] PlaceNames = { "Top", "Top Left", "Top Right", "Bottom", "Bottom Left", "Bottom Right" };

        public static int theme, place;
        public static float scale = 1f;
        public static bool countUp;
        public static bool voice = true, voiceToMicrophone;
        public static float voiceVolume = 0.5f;

        private static readonly string statePath = $"{PluginInfo.BaseDirectory}/iiMenu_Match.json";
        private static readonly string logFolder = $"{PluginInfo.BaseDirectory}/Matches";

        private static MatchReferee referee;
        private static bool refereeOn, scoreboardOn;
        private static int lastFrame = -10;
        private static float nextTick, pending;

        public static bool Shown => canvas != null;

        private static MatchReferee Referee
        {
            get
            {
                if (referee != null) return referee;

                MatchState state = null;
                try
                {
                    if (File.Exists(statePath))
                        state = JsonConvert.DeserializeObject<MatchState>(File.ReadAllText(statePath), new JsonSerializerSettings { ObjectCreationHandling = ObjectCreationHandling.Replace });
                }
                catch (Exception exc) { Logs.LogError($"Could not read the match: {exc.Message}"); }

                state ??= new MatchState();
                state.Repair();
                return referee = new MatchReferee(state, Rules) { Said = Announce };
            }
        }

        private static MatchState State => Referee.State;

        /// <summary>The name a team was given in Match Settings, or null while it still has the one it comes with.</summary>
        public static string GivenName(int team) => State.Teams[team].Name != MatchState.NewTeams()[team].Name ? State.Teams[team].Name : null;

        #region Update

        public static void Scoreboard()
        {
            scoreboardOn = true;
            Tick();
            Draw();
        }

        public static void DisableScoreboard()
        {
            scoreboardOn = false;
            if (canvas != null)
                Object.Destroy(canvas);
            canvas = null;
            Stop();
        }

        public static void AutoRef()
        {
            if (!refereeOn)
            {
                refereeOn = true;
                if (Referee.Active) State.Running = false;
            }
            Tick();
            UpdateVoice();
        }

        public static void DisableAutoRef()
        {
            Referee.Suspend();
            refereeOn = false;
            StopVoice();
            Stop();
        }

        private static void Stop()
        {
            if (!refereeOn && !scoreboardOn) State.Running = false;
            Save();
        }

        private static void Tick()
        {
            if (lastFrame == Time.frameCount) return;
            if (lastFrame == Time.frameCount - 1) pending += Time.unscaledDeltaTime;
            lastFrame = Time.frameCount;

            UpdateKeys();
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + TickTime;

            ReadPlayers();
            if (refereeOn)
                Referee.Tick(pending, Networking.InRoom ? Networking.RoomName : null, mode, rocks, gameOver, players);
            else
            {
                Referee.Follow(players);
                Referee.Advance(pending);
            }
            pending = 0f;

            if (State.Running && Time.unscaledTime >= nextRunningSave) changed = true;
            if (changed && Time.unscaledTime >= nextSave) Save();
        }

        private static readonly List<MatchPlayer> players = new List<MatchPlayer>();
        private static readonly Dictionary<string, string> cleanNames = new Dictionary<string, string>();
        private static string mode;
        private static GameModeType modeType;
        private static bool rocks, gameOver;

        private static void ReadPlayers()
        {
            players.Clear();
            GorillaTagManager game = Networking.InRoom ? ManagerRegistry.GorillaGameManager as GorillaTagManager : null;
            // Its frozen players are not in the tagged list, so a round could never end
            if (game is GorillaFreezeTagManager) game = null;

            if (game == null) mode = null;
            else
            {
                GameModeType type = game.GameType();
                if (mode == null || type != modeType || rocks != game.isCurrentlyTag)
                    mode = type + (game.isCurrentlyTag ? " with one tagger" : "");
                modeType = type;
                rocks = game.isCurrentlyTag;
            }
            gameOver = game is GorillaTagCompetitiveManager ranked && ranked.GetCurrentGameState() == GorillaTagCompetitiveManager.GameState.PostRound;

            if (!Networking.InRoom) return;

            foreach (NetPlayer player in Networking.NetPlayers)
            {
                if (player == null || string.IsNullOrEmpty(player.UserId)) continue;

                MatchPlayer entry = new MatchPlayer
                {
                    Id = player.UserId,
                    Name = CleanName(player.NickName),
                    Tagged = game != null && (game.isCurrentlyTag ? game.currentIt == player : game.currentInfected.Contains(player))
                };

                VRRig rig = Players.GetVRRigFromPlayer(player);
                if (rig != null && rig.headMesh != null)
                {
                    Vector3 head = rig.headMesh.transform.position;
                    entry.Placed = true;
                    entry.X = head.x;
                    entry.Y = head.y;
                    entry.Z = head.z;
                    entry.Zone = rig.zoneEntity != null ? (int)rig.zoneEntity.currentZone : (int)GTZone.none;
                }
                players.Add(entry);
            }
        }

        private static string CleanName(string name)
        {
            name ??= "";
            if (cleanNames.TryGetValue(name, out string clean)) return clean;
            if (cleanNames.Count > 200) cleanNames.Clear();
            clean = Strings.NoRichtextTags(name).Trim();
            return cleanNames[name] = clean.Length > 0 ? clean : "Someone";
        }

        #endregion

        #region Controls

        private static void UpdateKeys()
        {
            if (Casting.Typing) return;

            bool shift = UnityInput.GetKey(Key.LeftShift) || UnityInput.GetKey(Key.RightShift);
            if (UnityInput.GetKeyDown(Key.F5))
            {
                if (refereeOn && State.Phase == MatchPhase.Idle) StartMatch();
                else if (refereeOn && State.Phase == MatchPhase.Finished) Tell("The match is over. Reset it to play another one.");
                else ToggleTimer();
            }
            if (UnityInput.GetKeyDown(Key.F6)) ResetTimer();
            if (UnityInput.GetKeyDown(Key.F7)) AddScore(0, shift ? -1 : 1);
            if (UnityInput.GetKeyDown(Key.F8)) AddScore(1, shift ? -1 : 1);
            if (UnityInput.GetKeyDown(Key.F9)) AddRound(shift ? -1 : 1);
        }

        private static void Tell(string text) => Notifications.SendFormat("green", "MATCH", text);

        public static void StartMatch()
        {
            if (!refereeOn)
            {
                Notifications.SendFormat("red", "ERROR", "Turn on Auto-Ref first.");
                return;
            }
            if (Referee.Active)
            {
                Tell("A match is already on.");
                return;
            }

            logPath = null;
            Referee.Start();
            PrepareVoice();
            changed = true;
        }

        public static void ToggleTimer()
        {
            Referee.ToggleTimer(refereeOn);
            changed = true;
            if (!refereeOn || !Referee.Active)
                Tell(State.Running ? "The timer is running." : "The timer is stopped.");
        }

        public static void ResetTimer()
        {
            Referee.ResetTimer();
            changed = true;
            Tell("The timer is back to zero.");
        }

        public static void ResetMatch()
        {
            Referee.Reset();
            logPath = null;
            changed = true;
            Tell("The scores, rounds and timer are back to zero.");
        }

        public static void StartRound()
        {
            if (!refereeOn || State.Phase != MatchPhase.Waiting)
            {
                Notifications.SendFormat("red", "ERROR", "Start a match with Auto-Ref first.");
                return;
            }
            Referee.ForceRound();
            changed = true;
        }

        public static void SwapSides()
        {
            Referee.SwapSides();
            changed = true;
            if (!refereeOn) Tell($"{State.Teams[State.Taggers].Name} tags next.");
        }

        public static void AddScore(int team, int amount)
        {
            State.Teams[team].Score = Mathf.Clamp(State.Teams[team].Score + amount, 0, 999);
            changed = true;
            Tell(Referee.Score);
        }

        public static void AddRound(int amount)
        {
            State.Round = Mathf.Clamp(State.Round + amount, 1, 99);
            changed = true;
            Tell($"Round {State.Round}.");
        }

        public static void EditName(int team) =>
            Prompt($"What should {State.Teams[team].Name} be called?", true, ("Done", () =>
            {
                string name = Strings.NoRichtextTags(keyboardInput).Trim();
                if (name.Length > NameLimit) name = name[..NameLimit].TrimEnd();
                if (name.Length == 0) return;
                State.Teams[team].Name = name;
                Edited();
            }), ("Cancel", null));

        public static void EditColor(int team) =>
            Prompt($"Pick the color of {State.Teams[team].Name}.", TeamColor(team), color =>
            {
                Color32 picked = color;
                State.Teams[team].Color = new int[] { picked.r, picked.g, picked.b };
                Edited();
            }, ("Done", null));

        /// <summary>Names the teams for the next match. Not while one is being played.</summary>
        public static bool SetTeams(string left, string right)
        {
            if (Referee.Active)
            {
                Notifications.SendFormat("red", "ERROR", "Finish or reset the match that is on first.");
                return false;
            }
            Referee.Reset();
            logPath = null;
            State.Teams[0].Name = left;
            State.Teams[1].Name = right;
            Edited();
            return true;
        }

        private static void Edited()
        {
            changed = true;
            drawnState = 0;
        }

        private static string TeamOf(string id) =>
            State.Assigned.TryGetValue(id, out int team) ? $"<color=#{ColorUtility.ToHtmlStringRGB(TeamColor(team))}>{State.Teams[team].Name}</color>" : "<color=grey>No Team</color>";

        private static void NextTeam(string id)
        {
            if (!State.Assigned.TryGetValue(id, out int team)) State.Assigned[id] = 0;
            else if (team == 0) State.Assigned[id] = 1;
            else State.Assigned.Remove(id);
            changed = true;
        }

        private static float gunDelay;

        public static void TeamGun() =>
            GunLibrary.Target(rig =>
            {
                string id = rig.GetPlayer()?.UserId;
                if (Time.time < gunDelay || string.IsNullOrEmpty(id)) return;
                gunDelay = Time.time + 0.5f;
                NextTeam(id);
                Tell($"{CleanName(rig.GetName())}: {TeamOf(id)}");
            });

        public static void ShowTeams()
        {
            List<Module> buttons = new List<Module>
            {
                new Module { name = "Exit Match Teams", method =() => Manager.CurrentCategoryName = "Match Settings", isTogglable = false, toolTip = "Returns you back to the match settings.", legal = true }
            };

            if (Networking.InRoom)
            {
                foreach (NetPlayer player in Networking.NetPlayers)
                {
                    string id = player?.UserId;
                    if (string.IsNullOrEmpty(id)) continue;

                    string name = CleanName(player.NickName);
                    Module button = new Module { name = "MatchTeam" + buttons.Count, displayName = $"{name}: {TeamOf(id)}", isTogglable = false, toolTip = $"Puts {name} on the next team.", legal = true };
                    button.method = () =>
                    {
                        NextTeam(id);
                        button.displayName = $"{name}: {TeamOf(id)}";
                    };
                    buttons.Add(button);
                }
            }
            else
                buttons.Add(new Module { name = "Not in a room", label = true, legal = true });

            Manager.modules["Temporary Category"] = buttons.ToArray();
            Manager.CurrentCategoryName = "Temporary Category";
        }

        public static void ClearTeams()
        {
            State.Assigned.Clear();
            changed = true;
            Tell("Nobody is on a team now.");
        }

        public static void CopySummary()
        {
            GUIUtility.systemCopyBuffer = Referee.Summary();
            Tell("Copied the match summary.");
        }

        public static void OpenLogs()
        {
            if (Directory.Exists(logFolder))
                Files.Start(Path.Combine(Files.GetGamePath(), logFolder));
            else
                Notifications.SendFormat("red", "ERROR", "There are no match logs yet.");
        }

        #endregion

        #region Files

        private static Task writes = Task.CompletedTask;
        private static string logPath;
        private static bool changed;
        private static float nextSave, nextRunningSave;

        private static void Write(string path, string text, bool append) =>
            writes = writes.ContinueWith(_ =>
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    if (append) File.AppendAllText(path, text);
                    else File.WriteAllText(path, text);
                }
                catch (Exception exc) { Logs.LogError($"Could not write {path}: {exc.Message}"); }
            }, TaskScheduler.Default);

        private static void Save()
        {
            changed = false;
            nextSave = Time.unscaledTime + 1f;
            nextRunningSave = Time.unscaledTime + 10f;
            Write(statePath, JsonConvert.SerializeObject(State, Formatting.Indented), false);
        }

        private static void Announce(MatchNote note, string text, string speech)
        {
            changed = true;
            if (!refereeOn) return;

            if (note != MatchNote.Log)
                Notifications.SendFormat(note == MatchNote.Warning ? "yellow" : "green", "AUTO-REF", text);

            logPath ??= $"{logFolder}/{DateTime.Now:yyyy-MM-dd HH-mm-ss}.txt";
            string line = $"[{DateTime.Now:HH:mm:ss}] {(note == MatchNote.Warning ? "Warning: " : "")}{text}\n";
            if (State.Phase == MatchPhase.Finished && note == MatchNote.Result) line += $"\n{Referee.Summary()}\n";
            Write(logPath, line, true);

            if (voice && speech != null) Speak(speech);
            if (note == MatchNote.Result && State.Phase == MatchPhase.Finished) ScrimBrackets.MatchOver(State.Teams[0].Name, State.Teams[1].Name, State.Teams[0].Score, State.Teams[1].Score);
        }

        #endregion

        #region Voice

        private static readonly Queue<(string text, float expires)> lines = new Queue<(string, float)>();
        private static AudioSource speaker;
        private static float quietAt, loadedBy;
        private static int request;
        private static Coroutine preparing;

        private static void Speak(string text)
        {
            // A countdown is only worth hearing on time, so it cuts off whatever is being said
            bool now = text.Length == 1 || text == "Go!";
            if (now)
            {
                lines.Clear();
                request++;
                quietAt = loadedBy = 0f;
            }
            lines.Enqueue((text, Time.unscaledTime + (now ? 0.8f : 12f)));
        }

        private static void UpdateVoice()
        {
            float time = Time.unscaledTime;
            if (lines.Count == 0 || time < quietAt || time < loadedBy) return;

            (string text, float expires) = lines.Dequeue();
            if (time > expires) return;

            loadedBy = Mathf.Min(expires, time + 8f);
            int asked = ++request;
            Coroutines.instance.StartCoroutine(Transcription.TranscribeText(text, clip =>
            {
                if (asked != request) return;
                loadedBy = 0f;
                if (clip == null || !refereeOn || !voice || Time.unscaledTime > expires) return;

                if (speaker == null)
                {
                    speaker = new GameObject("iiMenu_MatchVoice").AddComponent<AudioSource>();
                    speaker.spatialBlend = 0f;
                }
                speaker.Stop();
                speaker.clip = clip;
                speaker.volume = voiceVolume;
                speaker.Play();
                quietAt = Time.unscaledTime + clip.length;

                if (voiceToMicrophone && Networking.InRoom)
                    Fun.PlayAudio(clip);
            }));
        }

        // Loaded one by one before the first round, so the countdown is not late
        private static void PrepareVoice()
        {
            if (!voice) return;
            if (preparing != null) Coroutines.instance.StopCoroutine(preparing);
            preparing = Coroutines.instance.StartCoroutine(Prepare(new[] { "Round starting in", "3", "2", "1", "Go!", $"{State.Teams[0].Name} wins the round.", $"{State.Teams[1].Name} wins the round." }));
        }

        private static IEnumerator Prepare(string[] texts)
        {
            foreach (string text in texts)
                yield return Transcription.TranscribeText(text, null);
            preparing = null;
        }

        private static void StopVoice()
        {
            request++;
            lines.Clear();
            quietAt = loadedBy = 0f;
            if (preparing != null) Coroutines.instance.StopCoroutine(preparing);
            preparing = null;
            if (speaker != null) Object.Destroy(speaker.gameObject);
            speaker = null;
        }

        #endregion

        #region Overlay

        private const float SideWidth = 300f, ScoreWidth = 90f, ClockWidth = 200f, BarHeight = 64f, StripHeight = 30f;
        private const float BoardWidth = (SideWidth + ScoreWidth) * 2f + ClockWidth;
        private const float Slant = 14f;

        private sealed class Side
        {
            public SlantedImage panel, stripe, box, strip;
            public TextMeshProUGUI name, score, info;
        }

        private static GameObject canvas;
        private static RectTransform root;
        private static readonly Side[] sides = new Side[2];
        private static SlantedImage clockPanel, roundPanel;
        private static TextMeshProUGUI clock, round;
        private static int drawnTheme, drawnClock, drawnState;
        private static float nextDraw, nextStyle;

        private static readonly Color DarkColor = new Color32(20, 20, 24, 255);
        private static readonly Color LightColor = new Color32(240, 240, 243, 255);
        private static readonly Color WarmColor = new Color32(240, 140, 40, 255);

        private static Color TeamColor(int team)
        {
            int[] color = State.Teams[team].Color;
            return new Color32((byte)Mathf.Clamp(color[0], 0, 255), (byte)Mathf.Clamp(color[1], 0, 255), (byte)Mathf.Clamp(color[2], 0, 255), 255);
        }

        private static Color Readable(Color back) =>
            back.r * 0.299f + back.g * 0.587f + back.b * 0.114f > 0.6f ? DarkColor : Color.white;

        private static Color Solid(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        private static void Draw()
        {
            if (canvas == null || drawnTheme != theme) Build();
            if (Time.unscaledTime < nextDraw) return;
            nextDraw = Time.unscaledTime + TickTime;

            bool top = place < 3;
            float side = place % 3 == 0 ? 0.5f : place % 3 == 1 ? 0f : 1f;
            Rect frame = CameraFrame.Area;
            root.pivot = new Vector2(side, top ? 1f : 0f);
            root.anchorMin = root.anchorMax = frame.min + Vector2.Scale(frame.size, root.pivot);
            root.anchoredPosition = new Vector2((0.5f - side) * 48f, top ? place == 2 ? -24f - Important.MinimapSpace : -24f : 24f);
            root.localScale = Vector3.one * Mathf.Max(0.1f, Mathf.Min(scale, (((RectTransform)canvas.transform).rect.width * frame.width - 48f) / root.rect.width));

            DrawColors();
            DrawTexts();
        }

        private static void DrawColors()
        {
            Color back = theme == 0 ? backgroundColor.GetCurrentColor() : theme == 3 ? LightColor : DarkColor;
            Color text = theme == 0 ? textColors[0].GetCurrentColor() : Readable(back);
            Color faint = Color.Lerp(back, Color.black, theme == 3 ? 0.08f : 0.3f);

            for (int i = 0; i < 2; i++)
            {
                Side side = sides[i];
                Color team = TeamColor(i);
                bool filled = theme == 1;

                side.panel.color = Solid(filled ? team : back, 0.95f);
                side.stripe.color = filled ? Color.Lerp(team, Color.white, 0.5f) : team;
                side.box.color = Solid(filled ? Color.Lerp(team, Color.black, 0.35f) : team, 1f);
                side.strip.color = Solid(faint, 0.85f);
                side.name.color = filled ? Readable(team) : text;
                side.score.color = Readable(side.box.color);
                side.info.color = text;
            }

            clockPanel.color = Solid(back, 0.95f);
            roundPanel.color = Solid(faint, 0.85f);
            clock.color = refereeOn && State.Phase == MatchPhase.Grace ? WarmColor : text;
            round.color = text;
        }

        private static void DrawTexts()
        {
            bool restyle = Time.unscaledTime >= nextStyle;
            if (restyle) nextStyle = Time.unscaledTime + 1f;

            bool grace = State.Phase == MatchPhase.Grace;
            float time = grace ? State.Grace : countUp ? State.Elapsed : Rules.RoundSeconds - State.Elapsed;
            time = Mathf.Max(0f, time);
            bool tenths = !grace && !countUp && time < 10f && State.Elapsed > 0f;
            int shown = tenths ? -1 - Mathf.RoundToInt(time * 10f) : countUp && !grace ? Mathf.FloorToInt(time) : Mathf.CeilToInt(time);
            if (restyle || shown != drawnClock)
            {
                drawnClock = shown;
                Visual.TabWrite(clock, tenths ? MatchReferee.Clock(time, true) : MatchReferee.Clock(shown), false);
            }

            MatchTeam left = State.Teams[0], right = State.Teams[1];
            int counts = Referee.Present(0) | (Referee.Present(1) << 6) | (Referee.TaggedIn(0) << 12) | (Referee.TaggedIn(1) << 18) | (State.Taggers << 24) | (refereeOn ? 1 << 25 : 0);
            int state = HashCode.Combine(left.Score, right.Score, State.Round, State.Phase, State.Pause, counts, State.FirstTime, Rules.Rounds);
            if (!restyle && state == drawnState) return;
            drawnState = state;

            for (int i = 0; i < 2; i++)
            {
                Visual.TabWrite(sides[i].name, State.Teams[i].Name, false);
                Visual.TabWrite(sides[i].score, State.Teams[i].Score.ToString(), false);

                int here = Referee.Present(i), tagged = Referee.TaggedIn(i);
                string role = refereeOn && Referee.Active ? State.Taggers == i ? "Tagging: " : "Running: " : "";
                Visual.TabWrite(sides[i].info, here == 0 ? "" : $"{role}{here - tagged} left, {tagged} tagged");
            }
            Visual.TabWrite(round, RoundText());
        }

        private static string RoundText()
        {
            string name = State.Round > Rules.Rounds ? "Overtime" : $"Round {State.Round} of {Rules.Rounds}";
            if (State.Phase == MatchPhase.Finished) return "Final";
            if (!refereeOn || !Referee.Active) return name;

            string number = State.Round > Rules.Rounds ? "Overtime" : $"Round {State.Round}";
            if (Referee.Paused) return $"{number}, paused";
            if (State.Phase == MatchPhase.Waiting) return $"{number}, waiting";
            if (State.Phase == MatchPhase.Grace) return $"{number}, get ready";
            return State.FirstTime >= 0f ? $"{number}, beat {MatchReferee.Clock(State.FirstTime, true)}" : name;
        }

        private static void Build()
        {
            if (canvas != null) Object.Destroy(canvas);
            canvas = Important.DesktopCanvas("iiMenu_MatchScoreboard");
            drawnTheme = theme;
            nextDraw = nextStyle = 0f;

            root = Visual.TabRect(canvas.transform, "Board", 0f, 0f, BoardWidth, BarHeight + StripHeight);
            float slant = theme == 1 ? Slant : 0f;

            for (int i = 0; i < 2; i++)
            {
                bool first = i == 0;
                float lean = first ? slant : -slant;
                float panelX = first ? 0f : BoardWidth - SideWidth, boxX = first ? SideWidth : BoardWidth - SideWidth - ScoreWidth;
                TextAlignmentOptions align = first ? TextAlignmentOptions.Left : TextAlignmentOptions.Right;

                sides[i] = new Side
                {
                    panel = Panel(panelX, 0f, SideWidth, BarHeight, lean, lean),
                    stripe = Panel(first ? 0f : BoardWidth - 8f, 0f, 8f, BarHeight, lean, lean),
                    box = Panel(boxX, 0f, ScoreWidth, BarHeight, lean, lean),
                    strip = Panel(panelX, BarHeight, SideWidth, StripHeight, 0f, 0f),
                    name = Label(panelX + 26f, 0f, SideWidth - 52f, BarHeight, 34f, align),
                    score = Label(boxX, 0f, ScoreWidth, BarHeight, 46f, TextAlignmentOptions.Center),
                    info = Label(panelX + 20f, BarHeight, SideWidth - 40f, StripHeight, 19f, align)
                };
            }

            float middle = SideWidth + ScoreWidth;
            clockPanel = Panel(middle, 0f, ClockWidth, BarHeight, slant, -slant);
            roundPanel = Panel(middle, BarHeight, ClockWidth, StripHeight, 0f, 0f);
            clock = Label(middle + 14f, 0f, ClockWidth - 28f, BarHeight, 46f, TextAlignmentOptions.Center);
            round = Label(middle + 6f, BarHeight, ClockWidth - 12f, StripHeight, 19f, TextAlignmentOptions.Center);
        }

        private static SlantedImage Panel(float x, float y, float width, float height, float slantLeft, float slantRight)
        {
            SlantedImage panel = Visual.TabRect(root, "Panel", x, y, width, height).gameObject.AddComponent<SlantedImage>();
            panel.slantLeft = slantLeft;
            panel.slantRight = slantRight;
            panel.raycastTarget = false;
            return panel;
        }

        private static TextMeshProUGUI Label(float x, float y, float width, float height, float size, TextAlignmentOptions alignment)
        {
            TextMeshProUGUI text = Visual.TabText(root, x, y, width, height, size, alignment);
            text.enableAutoSizing = true;
            text.fontSizeMin = 10f;
            text.fontSizeMax = size;
            text.raycastTarget = false;
            return text;
        }

        #endregion
    }
}
