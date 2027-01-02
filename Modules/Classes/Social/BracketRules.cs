/*
 * ii's Stupid Menu  Modules/Classes/Social/BracketRules.cs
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
using System.Text;

namespace iiMenu.Modules.Classes.Social
{
    /// <summary>A knockout bracket for 2 to 16 players or teams. Empty places let the other side go on by itself.</summary>
    public sealed class Bracket
    {
        public const int Most = 16, NameLength = 16, ScoreLength = 7;

        public struct Spot
        {
            /// <summary>False while the match that decides it has not been played.</summary>
            public bool Known;
            /// <summary>The place in Slots, or -1 for nobody.</summary>
            public int Slot;
        }

        /// <summary>The first round from top to bottom, null where there is nobody.</summary>
        public string[] Slots = new string[2];
        /// <summary>For each round and match which side won, or -1.</summary>
        public int[][] Wins = { new[] { -1 } };
        public string[][] Scores = { new string[1] };

        public int Rounds => Wins.Length;
        public int Count => Slots.Count(name => name != null);
        public bool Started => Wins.Any(round => round.Any(win => win >= 0));

        /// <summary>Where the best, second best and so on start, so they meet as late as possible and the empty places are spread out.</summary>
        private static int[] Order(int size)
        {
            List<int> seeds = new List<int> { 0 };
            while (seeds.Count < size)
            {
                int next = seeds.Count * 2;
                seeds = seeds.SelectMany(seed => new[] { seed, next - 1 - seed }).ToList();
            }
            int[] places = new int[size];
            for (int place = 0; place < size; place++)
                places[seeds[place]] = place;
            return places;
        }

        public static Bracket Make(IList<string> names)
        {
            int size = 2;
            while (size < names.Count && size < Most)
                size *= 2;
            Bracket bracket = new Bracket { Slots = new string[size] };
            bracket.Empty();
            int[] order = Order(size);
            for (int i = 0; i < names.Count && i < size; i++)
                bracket.Slots[order[i]] = names[i];
            return bracket;
        }

        private void Empty()
        {
            List<int[]> wins = new List<int[]>();
            for (int matches = Slots.Length / 2; matches > 0; matches /= 2)
                wins.Add(Enumerable.Repeat(-1, matches).ToArray());
            Wins = wins.ToArray();
            Scores = wins.Select(round => new string[round.Length]).ToArray();
        }

        /// <summary>The names in the order they were put in.</summary>
        public List<string> Names() => Order(Slots.Length).Select(place => Slots[place]).Where(name => name != null).ToList();

        public Spot At(int round, int match, int side)
        {
            if (round == 0)
            {
                int slot = match * 2 + side;
                return new Spot { Known = true, Slot = Slots[slot] != null ? slot : -1 };
            }
            return Winner(round - 1, match * 2 + side);
        }

        public Spot Winner(int round, int match)
        {
            Spot first = At(round, match, 0), second = At(round, match, 1);
            if (!first.Known || !second.Known)
                return default;
            if (first.Slot < 0)
                return second;
            if (second.Slot < 0)
                return first;
            return Wins[round][match] == 0 ? first : Wins[round][match] == 1 ? second : default;
        }

        public string Name(Spot spot) => spot.Known && spot.Slot >= 0 ? Slots[spot.Slot] : null;
        public string Champion => Count < 2 ? null : Name(Winner(Rounds - 1, 0));

        /// <summary>If both players are there, so somebody can win it.</summary>
        public bool Playable(int round, int match) => round >= 0 && round < Rounds && match >= 0 && match < Wins[round].Length && Name(At(round, match, 0)) != null && Name(At(round, match, 1)) != null;

        public bool SetWinner(int round, int match, int side, string score = null)
        {
            if (!Playable(round, match))
                return false;
            if (Wins[round][match] != side)
                ClearAfter(round, match);
            Wins[round][match] = side;
            Scores[round][match] = score;
            return true;
        }

        public void ClearMatch(int round, int match)
        {
            ClearAfter(round, match);
            Wins[round][match] = -1;
            Scores[round][match] = null;
        }

        /// <summary>Who went on has changed, so the matches played after that do not count anymore.</summary>
        private void ClearAfter(int round, int match)
        {
            while (++round < Rounds)
            {
                match /= 2;
                Wins[round][match] = -1;
                Scores[round][match] = null;
            }
        }

        /// <summary>Takes a player out. Whoever they would have played goes on. Returns false when they lost already, since that changes nothing.</summary>
        public bool Remove(int slot)
        {
            if (slot < 0 || slot >= Slots.Length || Slots[slot] == null || Lost(slot))
                return false;
            for (int round = 0, match = slot / 2; round < Rounds; round++, match /= 2)
            {
                Wins[round][match] = -1;
                Scores[round][match] = null;
            }
            Slots[slot] = null;
            return true;
        }

        public bool Lost(int slot)
        {
            for (int round = 0, match = slot / 2; round < Rounds; round++, match /= 2)
            {
                Spot winner = Winner(round, match);
                if (!winner.Known)
                    return false;
                if (winner.Slot != slot)
                    return true;
            }
            return false;
        }

        /// <summary>Adds somebody who came late. Returns this or a bigger bracket, or null when there is no fair place anymore.</summary>
        public Bracket Add(string name)
        {
            if (Count >= Most)
                return null;
            if (!Started)
                return Make(Names().Concat(new[] { name }).ToList());
            for (int slot = 0; slot < Slots.Length; slot++)
            {
                if (Slots[slot] != null || Slots[slot ^ 1] == null && slot % 2 == 1)
                    continue;
                // Somebody who already played the match after it can not be sent back
                bool open = true;
                for (int round = 1, match = slot / 4; round < Rounds && open; round++, match /= 2)
                    open = Wins[round][match] < 0;
                if (!open)
                    continue;
                Slots[slot] = name;
                return this;
            }
            return null;
        }

        /// <summary>The match between these two that can be played now, and whether they are the other way around.</summary>
        public bool Find(string left, string right, out int round, out int match, out bool turned)
        {
            bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
            for (round = 0; round < Rounds; round++)
                for (match = 0; match < Wins[round].Length; match++)
                {
                    if (Wins[round][match] >= 0 || !Playable(round, match))
                        continue;
                    string first = Name(At(round, match, 0)), second = Name(At(round, match, 1));
                    turned = Same(first, right) && Same(second, left);
                    if (turned || Same(first, left) && Same(second, right))
                        return true;
                }
            match = 0;
            turned = false;
            return false;
        }

        public string RoundName(int round)
        {
            int left = Rounds - round;
            return left == 1 ? "Final" : left == 2 ? "Semifinals" : left == 3 ? "Quarterfinals" : $"Round {round + 1}";
        }

        public string Summary()
        {
            StringBuilder text = new StringBuilder();
            for (int round = 0; round < Rounds; round++)
            {
                text.Append(round > 0 ? "\n" : "").Append(RoundName(round)).Append('\n');
                for (int match = 0; match < Wins[round].Length; match++)
                {
                    Spot first = At(round, match, 0), second = At(round, match, 1);
                    string one = Name(first), two = Name(second);
                    if (one == null && two == null && first.Known && second.Known)
                        continue;
                    text.Append(one ?? (first.Known ? "nobody" : "?")).Append(" - ").Append(two ?? (second.Known ? "nobody" : "?"));
                    string winner = Name(Winner(round, match));
                    if (winner != null)
                        text.Append(": ").Append(winner).Append(Scores[round][match] != null ? $" ({Scores[round][match]})" : "");
                    text.Append('\n');
                }
            }
            return text.ToString();
        }

        /// <summary>Makes a bracket from a file or a packet safe to use. False when it makes no sense at all.</summary>
        public bool Repair()
        {
            if (Slots == null || Slots.Length < 2 || Slots.Length > Most || (Slots.Length & (Slots.Length - 1)) != 0)
                return false;
            for (int i = 0; i < Slots.Length; i++)
            {
                string name = SocialText.Clean(Slots[i], NameLength);
                Slots[i] = name.Length > 0 ? name : null;
            }
            int[][] wins = Wins;
            string[][] scores = Scores;
            Empty();
            for (int round = 0; round < Rounds; round++)
                for (int match = 0; match < Wins[round].Length; match++)
                {
                    int win = wins != null && round < wins.Length && wins[round] != null && match < wins[round].Length ? wins[round][match] : -1;
                    if (win != 0 && win != 1 || !Playable(round, match))
                        continue;
                    string score = scores != null && round < scores.Length && scores[round] != null && match < scores[round].Length ? SocialText.Clean(scores[round][match], ScoreLength) : "";
                    Wins[round][match] = win;
                    Scores[round][match] = score.Length > 0 ? score : null;
                }
            return true;
        }

        public void Write(BinaryWriter packet)
        {
            packet.Write((byte)Slots.Length);
            foreach (string name in Slots)
                SocialText.Write(packet, name, NameLength);
            for (int round = 0; round < Rounds; round++)
                for (int match = 0; match < Wins[round].Length; match++)
                {
                    packet.Write((byte)(Wins[round][match] + 1));
                    SocialText.Write(packet, Scores[round][match], ScoreLength);
                }
        }

        /// <summary>Returns null for anything that is not a proper bracket.</summary>
        public static Bracket Read(BinaryReader packet)
        {
            int size = packet.ReadByte();
            if (size < 2 || size > Most || (size & (size - 1)) != 0)
                return null;
            Bracket bracket = new Bracket { Slots = new string[size] };
            bracket.Empty();
            for (int i = 0; i < size; i++)
                bracket.Slots[i] = SocialText.Read(packet, NameLength);
            for (int round = 0; round < bracket.Rounds; round++)
                for (int match = 0; match < bracket.Wins[round].Length; match++)
                {
                    bracket.Wins[round][match] = packet.ReadByte() - 1;
                    bracket.Scores[round][match] = SocialText.Read(packet, ScoreLength);
                }
            return bracket.Repair() ? bracket : null;
        }
    }
}
