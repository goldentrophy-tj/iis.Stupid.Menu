/*
 * ii's Stupid Menu  Modules/Classes/Social/VoteRules.cs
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

namespace iiMenu.Modules.Classes.Social
{
    /// <summary>A question with two to four answers, and who picked what.</summary>
    public sealed class Ballot
    {
        public const int MostAnswers = 4, MostVoters = 32, MostSeconds = 120, QuestionLength = 80, AnswerLength = 24;

        public int Owner;
        public byte Id;
        public bool ReadyCheck;
        public string Question;
        public string[] Answers;
        public float Started, Ends;
        public bool Over;
        public readonly Dictionary<int, int> Picks = new Dictionary<int, int>();

        /// <summary>The cleaned answers, or null when there are not two to four different ones.</summary>
        public static string[] Split(string text)
        {
            string[] answers = (text ?? "").Split(',').Select(part => SocialText.Clean(part, AnswerLength)).Where(part => part.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            return answers.Length < 2 || answers.Length > MostAnswers ? null : answers;
        }

        public void Pick(int voter, int answer)
        {
            if (!Over && answer >= 0 && answer < Answers.Length && (Picks.ContainsKey(voter) || Picks.Count < MostVoters))
                Picks[voter] = answer;
        }

        public int Count(int answer) => Picks.Values.Count(pick => pick == answer);

        public string Result()
        {
            if (Picks.Count == 0)
                return "Nobody answered.";
            if (ReadyCheck)
                return Count(0) == Picks.Count ? $"All {Picks.Count} who answered are ready." : $"{Count(0)} of {Picks.Count} are ready.";
            int most = Answers.Select((_, index) => Count(index)).Max();
            string[] best = Answers.Where((_, index) => Count(index) == most).ToArray();
            return best.Length == 1 ? $"{best[0]} wins with {most} of {Picks.Count}." : $"It is a tie between {string.Join(" and ", best)}.";
        }

        public void Write(BinaryWriter packet, float now)
        {
            packet.Write(Id);
            packet.Write(ReadyCheck);
            packet.Write((byte)Math.Max(1f, Math.Min(MostSeconds, Ends - now)));
            SocialText.Write(packet, Question, QuestionLength);
            packet.Write((byte)Answers.Length);
            foreach (string answer in Answers)
                SocialText.Write(packet, answer, AnswerLength);
            packet.Write((byte)Picks.Count);
            foreach (KeyValuePair<int, int> pick in Picks)
            {
                packet.Write(pick.Key);
                packet.Write((byte)pick.Value);
            }
        }

        /// <summary>Returns null for anything that is not a proper question. Picks of players who are not here are dropped.</summary>
        public static Ballot Read(BinaryReader packet, int owner, float now, Func<int, bool> here)
        {
            Ballot ballot = new Ballot { Owner = owner, Started = now, Id = packet.ReadByte(), ReadyCheck = packet.ReadByte() == 1 };
            int seconds = packet.ReadByte();
            ballot.Question = SocialText.Read(packet, QuestionLength);
            int answers = packet.ReadByte();
            if (seconds < 1 || seconds > MostSeconds || ballot.Question.Length == 0 || answers < 2 || answers > MostAnswers)
                return null;
            ballot.Ends = now + seconds;
            ballot.Answers = new string[answers];
            for (int i = 0; i < answers; i++)
                if ((ballot.Answers[i] = SocialText.Read(packet, AnswerLength)).Length == 0)
                    return null;
            int picks = packet.ReadByte();
            if (picks > MostVoters)
                return null;
            for (int i = 0; i < picks; i++)
            {
                int voter = packet.ReadInt32(), answer = packet.ReadByte();
                if (here(voter))
                    ballot.Pick(voter, answer);
            }
            return ballot;
        }
    }

    /// <summary>Decides whose question is shown. One at a time, and nobody may ask again right away.</summary>
    public sealed class VoteRules
    {
        public const float AskAgain = 20f, AnyAgain = 5f;
        // A little less than what the one who asks has to wait, so delay on the way does not drop it
        private const float Slack = 4f, SameTime = 2f;

        private readonly Dictionary<string, float> asked = new Dictionary<string, float>();
        private float lastAny = float.NegativeInfinity;

        public Ballot Current { get; private set; }
        public bool Running => Current != null && !Current.Over;

        public float Wait(string id, float now) => asked.TryGetValue(id, out float last) ? Math.Max(0f, last + AskAgain - now) : 0f;

        /// <summary>Shows it when that is allowed now. The id is the account of who asks, so leaving and coming back does not help.</summary>
        public bool Take(Ballot ballot, string id, float now)
        {
            if (ballot == null)
                return false;
            if (Running)
            {
                // Two asked at the same moment: everyone keeps the one of the player who was here first
                if (Current.Owner == ballot.Owner || ballot.Owner > Current.Owner || now > Current.Started + SameTime)
                    return false;
            }
            else if (now < lastAny + AnyAgain)
                return false;
            if (asked.TryGetValue(id, out float last) && now < last + AskAgain - Slack)
                return false;
            if (asked.Count > 100)
                asked.Clear();
            asked[id] = lastAny = now;
            Current = ballot;
            return true;
        }

        public void Finish()
        {
            if (Current != null)
                Current.Over = true;
        }

        public void Drop() => Current = null;
    }
}
