/*
 * ii's Stupid Menu  Modules/Classes/Match/MatchReferee.cs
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
using System.Text;

namespace iiMenu.Modules.Classes.Matches
{
    public enum MatchPhase { Idle, Waiting, Grace, Live, Finished }
    public enum MatchPause { None, Manual, PlayerLeft, Interrupted }
    public enum MatchNote { Log, Info, Warning, Result }

    public sealed class MatchTeam
    {
        public string Name;
        public int[] Color;
        public int Score;
    }

    public sealed class MatchRound
    {
        public int Number;
        public int Winner;
        public string Text;
    }

    /// <summary>Everything the scoreboard shows. The referee has no copy of its own, so a manual edit is what it counts on from.</summary>
    public sealed class MatchState
    {
        public MatchTeam[] Teams = NewTeams();
        public int Round = 1;
        public float Elapsed;
        public bool Running;
        public Dictionary<string, int> Assigned = new Dictionary<string, int>();

        public MatchPhase Phase;
        public MatchPause Pause;
        public float Grace;
        public int Taggers;
        /// <summary>How long the first team survived, or -1 when it has not played this round yet.</summary>
        public float FirstTime = -1f;
        public List<MatchRound> History = new List<MatchRound>();

        public static MatchTeam[] NewTeams() => new[]
        {
            new MatchTeam { Name = "Red", Color = new[] { 214, 48, 49 } },
            new MatchTeam { Name = "Blue", Color = new[] { 40, 110, 220 } }
        };

        /// <summary>Makes a state read from a file safe to use. A round that was being played is lost, the score is not.</summary>
        public void Repair()
        {
            MatchTeam[] defaults = NewTeams();
            if (Teams?.Length != 2) Teams = defaults;
            for (int i = 0; i < 2; i++)
            {
                Teams[i] ??= defaults[i];
                if (string.IsNullOrWhiteSpace(Teams[i].Name)) Teams[i].Name = defaults[i].Name;
                if (Teams[i].Color?.Length != 3) Teams[i].Color = defaults[i].Color;
            }

            Assigned ??= new Dictionary<string, int>();
            foreach (string id in new List<string>(Assigned.Keys))
                if (Assigned[id] != 0 && Assigned[id] != 1) Assigned.Remove(id);
            History ??= new List<MatchRound>();
            History.RemoveAll(entry => entry == null);
            Round = Math.Max(1, Round);
            Taggers = Taggers == 1 ? 1 : 0;
            if (!(Elapsed >= 0f)) Elapsed = 0f;
            Running = false;
            Grace = 0f;

            if (Phase == MatchPhase.Grace || Phase == MatchPhase.Live) Phase = MatchPhase.Waiting;
            Pause = Phase == MatchPhase.Waiting ? MatchPause.Interrupted : MatchPause.None;
        }
    }

    public sealed class MatchRules
    {
        public float RoundSeconds = 180f;
        public int Rounds = 5;
        public float GraceSeconds = 10f;
        /// <summary>Both teams survive once per round and the longer time wins. Off: tagging everyone in time wins.</summary>
        public bool BestTime = true;
        public bool Overtime = true;
        public bool PauseOnLeave = true;
        /// <summary>Players per team, or 0 to only want both teams to be the same size.</summary>
        public int TeamSize;
        /// <summary>Seconds of standing still before a warning, or 0 for never.</summary>
        public float IdleSeconds = 20f;
        public bool ZoneWarnings = true;
    }

    public struct MatchPlayer
    {
        public string Id;
        public string Name;
        public bool Tagged;
        public bool Placed;
        public float X, Y, Z;
        public int Zone;
    }

    /// <summary>Runs a scrim from who is tagged and who is in the room. Knows nothing about the game or Unity.</summary>
    public sealed class MatchReferee
    {
        private const float IdleDistance = 0.5f;
        private const float AwaySeconds = 3f;
        private const float CountSeconds = 2f;
        private const float UnsupportedSeconds = 3f;

        private sealed class Track
        {
            public string Name;
            public bool Seen, Present, Tagged, Placed;
            public float X, Y, Z;
            public int Zone;
            public float AnchorX, AnchorY, AnchorZ;
            public float Still, Away;
        }

        public MatchState State;
        public readonly MatchRules Rules;

        /// <summary>What happened, and what to say out loud about it (null for nothing).</summary>
        public Action<MatchNote, string, string> Said;

        private readonly Dictionary<string, Track> tracks = new Dictionary<string, Track>();
        private readonly HashSet<string> outs = new HashSet<string>();
        private readonly HashSet<string> missing = new HashSet<string>();
        private readonly List<string> joined = new List<string>();
        private readonly List<string> left = new List<string>();
        private readonly int[] present = new int[2];
        private readonly int[] tagged = new int[2];

        private string room, mode;
        private bool first = true, fresh, forced, reset;
        private int everyoneTagged, survivors, startedTagged;
        private int lastCount, homeZone;
        private float countStable, unsupported;
        private int countSeen = -1;
        private bool countChecked;

        public MatchReferee(MatchState state, MatchRules rules)
        {
            State = state;
            Rules = rules;
        }

        public bool Active => State.Phase == MatchPhase.Waiting || InRound;
        public bool InRound => State.Phase == MatchPhase.Grace || State.Phase == MatchPhase.Live;
        public bool Paused => State.Pause != MatchPause.None;
        public int Present(int team) => present[team];
        public int TaggedIn(int team) => tagged[team];

        private int Runners => 1 - State.Taggers;
        private string Name(int team) => State.Teams[team].Name;
        private void Note(MatchNote note, string text, string speech = null) => Said?.Invoke(note, text, speech);

        public static string Clock(float seconds, bool tenths = false)
        {
            seconds = Math.Max(0f, seconds);
            if (!tenths)
            {
                int whole = (int)seconds;
                return $"{whole / 60}:{whole % 60:00}";
            }

            int parts = (int)Math.Round(seconds * 10f);
            return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}.{2}", parts / 600, parts / 10 % 60, parts % 10);
        }

        public string Score => $"{Name(0)} {State.Teams[0].Score}, {Name(1)} {State.Teams[1].Score}";

        #region Controls

        public void Start()
        {
            if (Active) return;
            if (State.Phase == MatchPhase.Finished) Reset();

            State.Phase = MatchPhase.Waiting;
            State.Pause = MatchPause.None;
            State.Running = false;
            State.Elapsed = 0f;
            State.FirstTime = -1f;
            Forget();
            room = mode = null;
            fresh = true;

            string rule = Rules.BestTime ? "best survival time wins the round" : "tagging everyone in time wins the round";
            Note(MatchNote.Info, $"Match started: {Name(0)} against {Name(1)}, {Rules.Rounds} rounds, {rule}.", $"{Name(0)} against {Name(1)}. {Name(State.Taggers)} tags first.");
        }

        /// <summary>Scores, rounds and the timer go back to zero. Names, colors and players stay.</summary>
        public void Reset()
        {
            State.Teams[0].Score = State.Teams[1].Score = 0;
            State.Round = 1;
            State.Elapsed = State.Grace = 0f;
            State.Running = false;
            State.Phase = MatchPhase.Idle;
            State.Pause = MatchPause.None;
            State.Taggers = 0;
            State.FirstTime = -1f;
            State.History.Clear();
            outs.Clear();
            missing.Clear();
        }

        /// <summary>Pauses or resumes the match, or only the timer when no match is on or the referee is off.</summary>
        public void ToggleTimer(bool match = true)
        {
            if (match && Active)
            {
                if (Paused) Resume("The match goes on.");
                else PauseMatch(MatchPause.Manual, MatchNote.Info, "Time out.", "Time out.");
                return;
            }

            if (!State.Running && State.Elapsed >= Rules.RoundSeconds) State.Elapsed = 0f;
            State.Running ^= true;
        }

        /// <summary>Puts the timer back to zero. A round that is being played has to be played again.</summary>
        public void ResetTimer()
        {
            if (InRound) CancelRound("The round will be played again.", false, "This round will be played again.");
            State.Elapsed = 0f;
            State.Running = false;
        }

        public void SwapSides()
        {
            if (InRound) CancelRound("The sides were swapped during the round.", false, null);
            State.Taggers = Runners;
            State.FirstTime = -1f;
            Note(MatchNote.Info, $"{Name(State.Taggers)} tags next.", $"{Name(State.Taggers)} tags next.");
        }

        /// <summary>Starts the next round right away, for when the game itself did not restart.</summary>
        public void ForceRound()
        {
            if (State.Phase != MatchPhase.Waiting || room == null || mode == null) return;
            State.Pause = MatchPause.None;
            BeginRound();
            forced = true;
        }

        /// <summary>For when the referee is turned off. The match can be resumed later.</summary>
        public void Suspend()
        {
            if (InRound) CancelRound("Auto-Ref was turned off during the round.", false, null);
            if (Active) State.Pause = MatchPause.Interrupted;
            State.Running = false;
        }

        #endregion

        #region Tick

        /// <param name="room">Name of the room, or null outside of one.</param>
        /// <param name="mode">Name of the game mode, or null when nobody can be tagged in it.</param>
        /// <param name="rocks">Only one player is it at a time.</param>
        /// <param name="gameOver">The game ended its own round.</param>
        public void Tick(float dt, string room, string mode, bool rocks, bool gameOver, List<MatchPlayer> players)
        {
            dt = Math.Max(0f, dt);
            reset = false;

            if (!Active)
            {
                Follow(players);
                first = false;
                Advance(dt);
                return;
            }

            if (room != this.room)
            {
                bool had = this.room != null;
                this.room = room;
                Forget();
                if (had) Interrupt(room == null ? "You left the room." : "You changed rooms.");
            }
            if (room == null) return;

            if (mode != this.mode)
            {
                bool had = this.mode != null;
                this.mode = mode;
                unsupported = 0f;
                if (had && InRound) Interrupt("The game mode changed.");
            }
            if (mode == null)
            {
                bool warned = unsupported >= UnsupportedSeconds;
                unsupported += dt;
                if (!warned && unsupported >= UnsupportedSeconds)
                    Note(MatchNote.Warning, "Auto-Ref needs a game mode with tagging, like Infection.");
                return;
            }

            Follow(players);
            if (reset) fresh = true;
            CheckPeople();
            first = false;
            CheckCounts(dt);

            switch (State.Phase)
            {
                case MatchPhase.Waiting:
                    if (!Paused && !gameOver && fresh && everyoneTagged > 0 && survivors > 0 && tagged[Runners] <= 1 && present[0] > 0 && present[1] > 0)
                        BeginRound();
                    break;

                case MatchPhase.Grace:
                    TickGrace(dt);
                    break;

                case MatchPhase.Live:
                    TickLive(dt, rocks, gameOver);
                    break;
            }
        }

        /// <summary>Moves a timer that no match is using.</summary>
        public void Advance(float dt)
        {
            if (!State.Running) return;
            State.Elapsed += dt;
            if (State.Elapsed < Rules.RoundSeconds) return;
            State.Elapsed = Rules.RoundSeconds;
            State.Running = false;
            Note(MatchNote.Info, "Time is up.", "Time is up.");
        }

        /// <summary>Counts who is here and who is tagged, for the scoreboard and the rules.</summary>
        public void Follow(List<MatchPlayer> players)
        {
            joined.Clear();
            left.Clear();
            foreach (Track track in tracks.Values) track.Seen = false;

            foreach (MatchPlayer player in players)
            {
                if (string.IsNullOrEmpty(player.Id)) continue;
                if (!tracks.TryGetValue(player.Id, out Track track))
                    tracks[player.Id] = track = new Track();

                if (!track.Present) joined.Add(player.Id);
                else if (track.Tagged && !player.Tagged) reset = true;

                track.Seen = track.Present = true;
                track.Name = player.Name;
                track.Tagged = player.Tagged;
                track.Placed = player.Placed;
                track.X = player.X;
                track.Y = player.Y;
                track.Z = player.Z;
                track.Zone = player.Zone;
            }

            present[0] = present[1] = tagged[0] = tagged[1] = everyoneTagged = survivors = 0;
            foreach (KeyValuePair<string, Track> pair in tracks)
            {
                Track track = pair.Value;
                if (!track.Seen)
                {
                    if (track.Present) left.Add(pair.Key);
                    track.Present = track.Tagged = false;
                    continue;
                }

                if (track.Tagged) everyoneTagged++;
                if (!State.Assigned.TryGetValue(pair.Key, out int team)) continue;

                present[team]++;
                if (track.Tagged) tagged[team]++;
                if (team == Runners && !track.Tagged && !(State.Phase == MatchPhase.Live && outs.Contains(pair.Key))) survivors++;
            }
        }

        private void Forget()
        {
            tracks.Clear();
            outs.Clear();
            missing.Clear();
            first = true;
            countSeen = -1;
        }

        private void Interrupt(string reason)
        {
            if (InRound) CancelRound(reason, true, null, Paused ? MatchNote.Warning : MatchNote.Log);
            if (!Paused) PauseMatch(MatchPause.Interrupted, MatchNote.Warning, $"{reason} The match is paused.", "The match is paused.");
        }

        private void CheckPeople()
        {
            if (first) return;

            foreach (string id in joined)
            {
                bool back = missing.Remove(id);
                if (back) Note(MatchNote.Info, $"{tracks[id].Name} is back.");
                else if (InRound) Note(MatchNote.Warning, $"{tracks[id].Name} joined during the round.", "Someone joined during the round.");
            }

            if (State.Pause == MatchPause.PlayerLeft && missing.Count == 0)
                Resume("Everyone is back.");

            foreach (string id in left)
            {
                if (!InRound || !State.Assigned.ContainsKey(id)) continue;
                missing.Add(id);
                if (Rules.PauseOnLeave && !Paused)
                    PauseMatch(MatchPause.PlayerLeft, MatchNote.Warning, $"{tracks[id].Name} left during the round. The match is paused.", "A player left. The match is paused.");
                else
                    Note(MatchNote.Warning, $"{tracks[id].Name} left during the round.", "A player left.");
            }
        }

        // Waits for the number to settle, so putting players on teams one by one is not a warning each
        private void CheckCounts(float dt)
        {
            if (State.Phase == MatchPhase.Live) return;

            int seen = present[0] * 1000 + present[1];
            if (seen != countSeen)
            {
                countSeen = seen;
                countStable = 0f;
                countChecked = false;
                return;
            }

            countStable += dt;
            if (countChecked || countStable < CountSeconds) return;
            countChecked = true;

            if (present[0] == 0 || present[1] == 0)
                Note(MatchNote.Warning, $"{Name(present[0] == 0 ? 0 : 1)} has no players here. Put players on teams first.", "A team has no players.");
            else if (Rules.TeamSize > 0 ? present[0] != Rules.TeamSize || present[1] != Rules.TeamSize : present[0] != present[1])
                Note(MatchNote.Warning, $"Wrong number of players: {present[0]} on {Name(0)}, {present[1]} on {Name(1)}" + (Rules.TeamSize > 0 ? $", should be {Rules.TeamSize} each." : "."), "Wrong number of players.");
        }

        #endregion

        #region Rounds

        private void BeginRound()
        {
            State.Phase = MatchPhase.Grace;
            State.Grace = Rules.GraceSeconds;
            State.Elapsed = 0f;
            State.Running = true;
            outs.Clear();
            missing.Clear();
            fresh = forced = false;
            lastCount = int.MaxValue;

            string round = $"Round {State.Round}" + (State.FirstTime >= 0f ? ", second half" : "");
            Note(MatchNote.Info, $"{round}: {Name(State.Taggers)} tags, {Name(Runners)} runs.", Rules.GraceSeconds >= 8f ? $"{round}. {Name(State.Taggers)} tags." : null);
        }

        private void TickGrace(float dt)
        {
            if (reset && !forced)
            {
                CancelRound("The game restarted during the countdown.", true, null, MatchNote.Info);
                return;
            }
            if (survivors == 0 && !forced && present[Runners] > 0)
            {
                CancelRound($"Everyone on {Name(Runners)} was tagged before the round began.", false, "Too early. The round will start again.");
                return;
            }
            if (Paused) return;

            State.Grace -= dt;
            int count = (int)Math.Ceiling(State.Grace);
            if (count < lastCount)
            {
                if (count == 5 && Rules.GraceSeconds >= 8f) Note(MatchNote.Log, "Round starting.", "Round starting in");
                else if (count >= 1 && count <= 3) Note(MatchNote.Log, count.ToString(), count.ToString());
                lastCount = count;
            }

            if (State.Grace <= 0f) GoLive();
        }

        private void GoLive()
        {
            if (survivors == 0)
            {
                CancelRound($"Nobody on {Name(Runners)} is left to run.", false, null);
                return;
            }

            State.Phase = MatchPhase.Live;
            State.Elapsed = -Math.Min(0f, State.Grace);
            State.Grace = 0f;
            lastCount = int.MaxValue;
            startedTagged = 0;
            homeZone = CommonZone();
            Note(MatchNote.Log, "Go.", "Go!");

            foreach (KeyValuePair<string, Track> pair in tracks)
            {
                Track track = pair.Value;
                Anchor(track);
                track.Away = 0f;
                if (!track.Present || !State.Assigned.TryGetValue(pair.Key, out int team)) continue;

                if (team == State.Taggers && !track.Tagged)
                    Note(MatchNote.Warning, $"{track.Name} is on {Name(team)}, which tags, but is not tagged.", "Someone on the tagging team is not tagged.");
                else if (team == Runners && track.Tagged)
                {
                    outs.Add(pair.Key);
                    startedTagged++;
                    Note(MatchNote.Warning, $"{track.Name} is tagged, but {Name(team)} runs this round.", "A tagged player is on the wrong team.");
                }
            }
        }

        private void TickLive(float dt, bool rocks, bool gameOver)
        {
            foreach (KeyValuePair<string, Track> pair in tracks)
            {
                if (!pair.Value.Tagged || !State.Assigned.TryGetValue(pair.Key, out int team) || team != Runners || !outs.Add(pair.Key)) continue;
                Note(MatchNote.Log, $"{pair.Value.Name} was tagged at {Clock(State.Elapsed, true)}.");
            }

            if (survivors > 0 && reset && !rocks && everyoneTagged <= 1)
            {
                CancelRound("The game restarted during the round.", true, "The game restarted. The round will be played again.");
                return;
            }
            if (Paused) return;

            if (present[Runners] == 0)
            {
                PauseMatch(missing.Count > 0 ? MatchPause.PlayerLeft : MatchPause.Manual, MatchNote.Warning, $"Everyone on {Name(Runners)} left. The match is paused.", "The match is paused.");
                return;
            }
            if (survivors == 0)
            {
                EndHalf(true);
                return;
            }

            float before = Rules.RoundSeconds - State.Elapsed;
            State.Elapsed += dt;
            float now = Rules.RoundSeconds - State.Elapsed;
            if (now <= 0f || gameOver)
            {
                State.Elapsed = Math.Min(State.Elapsed, Rules.RoundSeconds);
                EndHalf(false);
                return;
            }

            if (Rules.RoundSeconds > 90f && before > 60f && now <= 60f) Note(MatchNote.Log, "One minute left.", "One minute left.");
            if (Rules.RoundSeconds >= 30f && before > 10f && now <= 10f) Note(MatchNote.Log, "Ten seconds left.", "Ten seconds left.");
            CheckBehaviour(dt);
        }

        private void EndHalf(bool everyone)
        {
            State.Running = false;
            float time = State.Elapsed;
            string survived = everyone ? $"{Name(Runners)} was tagged in {Clock(time, true)}" : $"{Name(Runners)} survived all {Clock(time, true)}";
            if (startedTagged > 0) survived += $" ({startedTagged} started tagged)";

            if (!Rules.BestTime)
            {
                FinishRound(everyone ? State.Taggers : Runners, survived + ".");
                return;
            }

            if (State.FirstTime < 0f)
            {
                State.FirstTime = time;
                State.Taggers = Runners;
                State.Phase = MatchPhase.Waiting;
                fresh = reset;
                Note(MatchNote.Result, $"{survived}. Sides swap.", $"{Name(State.Taggers)} survived {Spoken(time)}. Sides swap.");
                return;
            }

            // The tag state only arrives about ten times a second, so closer than that is a tie
            double early = Math.Round(State.FirstTime, 1), late = Math.Round(time, 1);
            int winner = late > early ? Runners : early > late ? State.Taggers : -1;
            string text = $"{Name(State.Taggers)} survived {Clock(State.FirstTime, true)}, {survived}.";
            FinishRound(winner, text);
        }

        private void FinishRound(int winner, string text)
        {
            if (winner >= 0) State.Teams[winner].Score++;
            State.History.Add(new MatchRound { Number = State.Round, Winner = winner, Text = text });
            Note(MatchNote.Log, text);

            string result = winner >= 0 ? $"{Name(winner)} wins round {State.Round}. {Score}." : $"Round {State.Round} is a tie. {Score}.";
            string spoken = winner >= 0 ? $"{Name(winner)} wins the round." : "The round is a tie.";
            State.Taggers = Runners;
            State.FirstTime = -1f;

            int lead = Math.Abs(State.Teams[0].Score - State.Teams[1].Score);
            // With one team tagging per round, extra rounds come in pairs so both teams get to run
            int remaining = State.Round <= Rules.Rounds ? Rules.Rounds - State.Round : Rules.BestTime ? 0 : (State.Round - Rules.Rounds) % 2;
            bool tied = lead == 0 && remaining == 0;

            if (lead > remaining || (tied && !Rules.Overtime))
            {
                State.Phase = MatchPhase.Finished;
                string end = lead == 0 ? "The match is a tie." : $"{Name(State.Teams[0].Score > State.Teams[1].Score ? 0 : 1)} wins the match.";
                Note(MatchNote.Result, $"{result} {end}", $"{spoken} {end} {Score}.");
                return;
            }

            State.Phase = MatchPhase.Waiting;
            fresh = reset;
            State.Round++;
            Note(MatchNote.Result, result + (tied ? " Overtime." : ""), $"{spoken} {Score}." + (tied ? " Overtime." : ""));
        }

        private void CancelRound(string reason, bool ready, string speech, MatchNote note = MatchNote.Warning)
        {
            State.Phase = MatchPhase.Waiting;
            State.Running = false;
            State.Grace = 0f;
            State.Elapsed = 0f;
            fresh = ready;
            Note(note, reason, speech);
        }

        private void PauseMatch(MatchPause pause, MatchNote note, string text, string speech)
        {
            State.Pause = pause;
            State.Running = false;
            Note(note, text, speech);
        }

        private void Resume(string text)
        {
            State.Pause = MatchPause.None;
            State.Running = InRound;
            Note(MatchNote.Info, text, text);
        }

        #endregion

        #region Hints

        private void CheckBehaviour(float dt)
        {
            foreach (KeyValuePair<string, Track> pair in tracks)
            {
                Track track = pair.Value;
                if (!track.Present || !track.Placed || !State.Assigned.ContainsKey(pair.Key)) continue;

                float x = track.X - track.AnchorX, y = track.Y - track.AnchorY, z = track.Z - track.AnchorZ;
                if (x * x + y * y + z * z > IdleDistance * IdleDistance) Anchor(track);
                else
                {
                    bool warned = track.Still >= Rules.IdleSeconds;
                    track.Still += dt;
                    if (Rules.IdleSeconds > 0f && !warned && track.Still >= Rules.IdleSeconds)
                        Note(MatchNote.Warning, $"{track.Name} has not moved for {Rules.IdleSeconds:0} seconds.", "A player is standing still.");
                }

                if (track.Zone == homeZone) track.Away = 0f;
                else
                {
                    bool warned = track.Away >= AwaySeconds;
                    track.Away += dt;
                    if (Rules.ZoneWarnings && !warned && track.Away >= AwaySeconds)
                        Note(MatchNote.Warning, $"{track.Name} is not on the map of the match.", "A player left the map.");
                }
            }
        }

        private static void Anchor(Track track)
        {
            track.AnchorX = track.X;
            track.AnchorY = track.Y;
            track.AnchorZ = track.Z;
            track.Still = 0f;
        }

        private int CommonZone()
        {
            Dictionary<int, int> counts = new Dictionary<int, int>();
            int best = 0, most = 0;
            foreach (KeyValuePair<string, Track> pair in tracks)
            {
                if (!pair.Value.Present || !pair.Value.Placed || !State.Assigned.ContainsKey(pair.Key)) continue;
                counts.TryGetValue(pair.Value.Zone, out int count);
                counts[pair.Value.Zone] = ++count;
                if (count <= most) continue;
                most = count;
                best = pair.Value.Zone;
            }
            return best;
        }

        #endregion

        private static string Spoken(float seconds)
        {
            int whole = (int)Math.Round(seconds);
            string rest = whole % 60 == 1 ? "1 second" : $"{whole % 60} seconds";
            if (whole < 60) return rest;
            string minutes = whole / 60 == 1 ? "1 minute" : $"{whole / 60} minutes";
            return whole % 60 == 0 ? minutes : $"{minutes} {rest}";
        }

        public string Summary()
        {
            StringBuilder text = new StringBuilder();
            text.Append($"{Name(0)} {State.Teams[0].Score} - {State.Teams[1].Score} {Name(1)}");
            if (State.Phase != MatchPhase.Finished) text.Append(Active ? $" (round {State.Round} of {Rules.Rounds})" : "");
            foreach (MatchRound round in State.History)
                text.Append($"\nRound {round.Number}: {(round.Winner >= 0 ? Name(round.Winner) + " wins" : "tie")}. {round.Text}");
            return text.ToString();
        }
    }
}
