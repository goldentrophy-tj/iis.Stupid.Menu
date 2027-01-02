/*
 * ii's Stupid Menu  Modules/Classes/Stream/ChatControl.cs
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

using iiMenu.Modules.Classes.Challenge;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace iiMenu.Modules.Classes.Stream
{
    /// <summary>Lets viewers of a stream vote in chat on the next effect, or pick one with a command.</summary>
    public static class ChatControl
    {
        private const string Owner = "chat";

        private enum Phase { Waiting, Voting }

        public static readonly string[] ModeNames = { "Votes", "Command" };

        public static int Choices = 4;
        public static float VoteTime = 30f, EffectTime = 45f, PauseTime = 20f;
        private static int mode;

        public static bool On { get; private set; }

        private static readonly ChatVotes votes = new ChatVotes();
        private static readonly List<Effect> options = new List<Effect>();
        private static readonly int[] counts = new int[ChatVotes.MaxChoices];
        private static Phase phase;
        private static float nextPhase;
        private static Effect last;
        private static string result;

        public static void SetMode(int index)
        {
            if (mode == index) return;
            mode = index;
            if (On) Restart();
        }

        public static void Enable()
        {
            On = true;
            Restart();
            StreamChat.Listen(message => votes.Hear(message.source + message.userId, message.text));
        }

        public static void Disable()
        {
            On = false;
            StreamChat.Listen(null);
            votes.Close();
            votes.Listen(null);
            options.Clear();
            ChallengeEffects.Release(Owner);
            EffectBoard.Changed();
        }

        /// <summary>Starts over, without an effect or a vote.</summary>
        public static void Restart()
        {
            if (!On) return;
            ChallengeEffects.Release(Owner);
            votes.Close();
            votes.Listen(mode == 1 ? ChallengeEffects.Runner.all.Select(effect => effect.Key) : null);
            options.Clear();
            phase = Phase.Waiting;
            nextPhase = Time.unscaledTime + 5f;
            last = null;
            result = null;
            EffectBoard.Changed();
        }

        public static void Update()
        {
            StreamChat.Keep();
            ChallengeEffects.Update();

            float now = Time.unscaledTime;
            if (mode == 1) ReadCommand(now);
            else if (now >= nextPhase)
            {
                if (phase == Phase.Voting) FinishVote(now);
                else OpenVote(now);
            }
            EffectBoard.Update();
        }

        private static void OpenVote(float now)
        {
            options.Clear();
            while (options.Count < Choices && Choice() is Effect effect)
                options.Add(effect);
            EffectBoard.Changed();

            if (options.Count < 2)
            {
                options.Clear();
                result = "There are not enough effects to vote on right now.";
                nextPhase = now + 5f;
                return;
            }

            phase = Phase.Voting;
            result = null;
            nextPhase = now + VoteTime;
            votes.Open(options.Count);
        }

        // The effect that just ran comes back only when there is nothing else
        private static Effect Choice() => ChallengeEffects.Pick(options.Append(last).ToList()) ?? ChallengeEffects.Pick(options);

        private static void FinishVote(float now)
        {
            votes.Close();
            int voters = votes.Count(counts);
            phase = Phase.Waiting;
            nextPhase = now + PauseTime;
            result = "Nobody voted.";

            if (voters > 0)
            {
                result = "The winner can not run right now.";
                // A tie is decided by chance, and when the winner can not start any more the next one does
                foreach (int i in Enumerable.Range(0, options.Count).Where(i => counts[i] > 0).OrderByDescending(i => counts[i]).ThenBy(_ => Random.value))
                    if (Run(options[i], now))
                    {
                        result = $"Chat picked {options[i].name}.";
                        break;
                    }
            }
            options.Clear();
            EffectBoard.Changed();
        }

        private static bool Run(Effect effect, float now)
        {
            if (effect.off || effect.moves && ChallengeEffects.PublicGame || !ChallengeEffects.Runner.Start(effect, Owner, now, EffectTime)) return false;
            last = effect;
            return true;
        }

        private static void ReadCommand(float now)
        {
            string key = votes.TakePick();
            if (key == null || now < nextPhase) return;

            Effect effect = ChallengeEffects.Runner.all.First(other => other.Key == key);
            if (Run(effect, now))
            {
                nextPhase = now + PauseTime;
                result = $"Chat picked {effect.name}.";
            }
            else result = $"{effect.name} can not run right now.";
            EffectBoard.Changed();
        }

        #region Board

        /// <summary>The choices of the vote that is on, or none.</summary>
        public static IReadOnlyList<Effect> Options => options;

        /// <summary>Fills in the votes and returns how many viewers voted.</summary>
        public static int ReadVotes(int[] into) => votes.Count(into);

        private static readonly List<Effect> examples = new List<Effect>();
        private static float nextExamples;

        public static void Describe(StringBuilder text)
        {
            float now = Time.unscaledTime;
            int left = Mathf.Max(0, Mathf.CeilToInt(nextPhase - now));

            if (StreamChat.Problem is string problem)
                text.Append("<color=#FFC857>").Append(StreamChatClient.Escape(problem)).Append("</color>\n");

            if (phase == Phase.Voting)
            {
                text.Append("<b>Vote in chat: type ");
                for (int i = 1; i <= options.Count; i++)
                    text.Append(i == 1 ? "" : i == options.Count ? " or " : ", ").Append(i);
                text.Append("</b>  ").Append(left).Append("s\n");
                return;
            }

            if (result != null) text.Append(result).Append('\n');
            if (mode == 0)
            {
                text.Append("Next vote in ").Append(left).Append("s\n");
                return;
            }

            if (left > 0)
            {
                text.Append("Next pick in ").Append(left).Append("s\n");
                return;
            }

            if (now >= nextExamples || examples.Count == 0 || examples.Any(effect => effect.Running))
            {
                nextExamples = now + 15f;
                examples.Clear();
                while (examples.Count < 4 && ChallengeEffects.Pick(examples) is Effect effect)
                    examples.Add(effect);
            }
            text.Append("<b>Type !effect and a name in chat</b>\nTry ").Append(string.Join(", ", examples.Select(effect => effect.name))).Append('\n');
        }

        #endregion
    }
}
