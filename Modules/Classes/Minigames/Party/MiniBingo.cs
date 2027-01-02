/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/MiniBingo.cs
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
using System.IO;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames.Party
{
    public sealed class MiniBingo : PartyMode
    {
        private const byte Tap = 1;
        private const byte NoteSaw = MiniMatch.OwnNotes, NoteTapped = MiniMatch.OwnNotes + 1, NoteUndone = MiniMatch.OwnNotes + 2;
        private const float TapPause = 3f;

        /// <summary>What the menu of the host can see by itself. They are the first of the squares, in this order.</summary>
        public enum Sight : byte
        {
            Tag, TagTwo, Everyone, NewRound, Join, Leave, JoinLeave, BigFall, High, Talk, Quiet, ThreeTalk, HighFive, Group, Alone, Still, Wave, BothHands, Spin, Fast, Color, Huddle, Bow, Sky, Count
        }

        // Things that happen, never what someone is like
        private static readonly string[] squares =
        {
            "Someone gets tagged", "Two tags in 5 seconds", "Everyone is tagged", "A new round starts", "Someone joins", "Someone leaves", "Someone joins and leaves within a minute", "Someone falls a long way", "Someone is very high up", "Someone talks for 10 seconds",
            "Nobody talks for 20 seconds", "Three people talk at once", "Two people high five", "Five people in one spot", "Someone is far from everyone", "Someone stands still for 30 seconds", "Someone waves", "Someone holds both hands up", "Someone spins around", "Someone goes really fast",
            "Someone changes color", "Two people put their heads together", "Someone looks at the floor", "Someone looks at the sky",

            "Someone sings", "Someone laughs out loud", "Someone plays music", "Someone falls in lava or water", "Someone makes a monkey noise", "Someone says good game", "Someone tells a joke", "Someone asks for the code", "Someone counts down", "Someone asks who is tagged",
            "Someone throws a snowball", "Someone uses an elevator", "Someone asks what time it is", "Someone talks about food", "A pet or sibling can be heard", "Someone says one more round", "Someone does a dance", "Someone plays hide and seek", "Someone goes to another map",
            "Someone asks to be friends", "Someone thanks someone", "Someone hits a wall in real life", "Someone pretends to be a ghost", "Someone talks about a movie", "Someone shows off a cosmetic", "Someone asks how to do a trick", "Someone plays a drum or keyboard", "Someone talks about the weather",
            "Someone says let's go", "Someone makes a robot voice", "Someone tries to climb a wall", "Someone hides in a tree", "Someone eats or drinks", "Someone says be right back", "Someone counts players", "Someone hums", "A phone rings", "Someone is stuck somewhere",
            "Someone says hello to everyone", "Someone says goodbye"
        };

        private static readonly MiniOption[] choices =
        {
            new MiniOption("Card", 1, "3 by 3", "4 by 4", "5 by 5"),
            new MiniOption("To win", 0, "One line", "Two lines", "Full card"),
            new MiniOption("Squares", 0, "All", "Seen by the menu"),
            new MiniOption("Time", 1, "10 min", "20 min", "40 min")
        };

        private readonly Dictionary<int, int> marks = new Dictionary<int, int>();
        private readonly Dictionary<int, float> tapped = new Dictionary<int, float>();
        private readonly Dictionary<int, int[]> made = new Dictionary<int, int[]>();
        private int deal;

        public override string Name => "Lobby Bingo";
        public override string Rules => "Everyone gets a card with things that happen in lobbies. Play on as usual. The menu marks what it sees, tap the rest when you see or hear it.";
        public override MiniOption[] Options => choices;
        public override bool Bots => false;
        public override bool JoinsLate => true;
        public override bool Stays => true;
        public override float Length => new[] { 600f, 1200f, 2400f }[Option(3)];

        public int Size => Option(0) + 3;
        public int MarksOf(MiniPlayer player) => player != null && marks.TryGetValue(player.actor, out int found) ? found : 0;
        public static string Square(int square) => squares[square];
        public static int Squares => squares.Length;
        /// <summary>The middle of a card with a middle is free.</summary>
        public bool Free(int place) => Size % 2 == 1 && place == Size * Size / 2;
        public static bool SeenByMenu(int square) => square < (int)Sight.Count;

        public override MiniArena Build(System.Random random, int players) => new MiniArena();

        /// <summary>The squares on the card of this player. Everyone can work out every card.</summary>
        public int[] CardOf(int actor)
        {
            if (made.TryGetValue(actor, out int[] card))
                return card;
            System.Random random = new System.Random(unchecked(deal + actor * 7919));
            int count = Size * Size, sights = (int)Sight.Count;
            int[] Shuffled(int from, int to) => Enumerable.Range(from, to - from).OrderBy(_ => random.Next()).ToArray();
            int seen = Option(2) == 1 ? count : count / 2;
            List<int> picked = Shuffled(0, sights).Take(seen).Concat(Shuffled(sights, squares.Length)).Take(count).ToList();
            card = picked.OrderBy(_ => random.Next()).ToArray();
            // There is one sight too few for the biggest card, so the odd one goes below the free middle
            int odd = System.Array.FindIndex(card, square => !SeenByMenu(square));
            if (Option(2) == 1 && odd >= 0)
                (card[odd], card[count / 2]) = (card[count / 2], card[odd]);
            return made[actor] = card;
        }

        #region Host
        public override void Begin()
        {
            deal = Match.Random.Next();
            marks.Clear();
            made.Clear();
            tapped.Clear();
        }

        /// <summary>The menu of the host saw something happen.</summary>
        public void Saw(Sight sight)
        {
            if (!Match.Hosting || Match.Phase != MiniPhase.Playing || sight >= Sight.Count)
                return;
            bool marked = false;
            foreach (MiniPlayer player in Match.Roster)
            {
                int place = player.In ? System.Array.IndexOf(CardOf(player.actor), (int)sight) : -1;
                if (place < 0 || Free(place) || (MarksOf(player) & 1 << place) != 0)
                    continue;
                marks[player.actor] = MarksOf(player) | 1 << place;
                marked = true;
            }
            if (!marked)
                return;
            Match.Note(NoteSaw, 0, 0, (int)sight);
            Count();
        }

        protected override void Did(MiniPlayer from, byte what, BinaryReader reader)
        {
            int place = reader.ReadByte();
            if (what != Tap || !from.In || place >= Size * Size || Free(place))
                return;
            int square = CardOf(from.actor)[place], before = MarksOf(from);
            if (SeenByMenu(square))
                return;
            bool undo = (before & 1 << place) != 0;
            // So nobody fills a whole card in one go
            if (!undo && tapped.TryGetValue(from.actor, out float last) && Match.Clock < last + TapPause)
                return;
            if (!undo)
                tapped[from.actor] = Match.Clock;
            marks[from.actor] = before ^ 1 << place;
            Match.Note(undo ? NoteUndone : NoteTapped, from.actor, 0, square);
            Count();
        }

        private void Count()
        {
            List<MiniPlayer> won = new List<MiniPlayer>();
            foreach (MiniPlayer player in Match.Roster)
            {
                if (!player.In)
                    continue;
                int marked = Marked(MarksOf(player)), lines = Lines(MarksOf(player));
                player.points = marked;
                if (Option(1) == 2 ? marked == Size * Size : lines > Option(1))
                    won.Add(player);
            }
            Match.Changed();
            if (won.Count > 0)
                Match.EndRound(won.ToArray());
        }

        public override void Gone(MiniPlayer player)
        {
            base.Gone(player);
            marks.Remove(player.actor);
        }

        public override void Spawned(MiniPlayer player)
        {
            base.Spawned(player);
            Count();
        }
        #endregion

        #region Card
        private bool On(int mark, int x, int y) => Free(y * Size + x) || (mark & 1 << y * Size + x) != 0;

        private int Marked(int mark) => Enumerable.Range(0, Size * Size).Count(place => On(mark, place % Size, place / Size));

        private IEnumerable<int> LineCounts(int mark)
        {
            int size = Size;
            for (int i = 0; i < size; i++)
            {
                yield return Enumerable.Range(0, size).Count(n => On(mark, n, i));
                yield return Enumerable.Range(0, size).Count(n => On(mark, i, n));
            }
            yield return Enumerable.Range(0, size).Count(n => On(mark, n, n));
            yield return Enumerable.Range(0, size).Count(n => On(mark, size - 1 - n, n));
        }

        private int Lines(int mark) => LineCounts(mark).Count(count => count == Size);

        public void Press(int place) => Match.Act(writer =>
        {
            writer.Write(Tap);
            writer.Write((byte)place);
        });
        #endregion

        public override void Write(BinaryWriter writer)
        {
            writer.Write(deal);
            MiniPlayer[] marked = Match.Roster.Where(player => MarksOf(player) != 0).ToArray();
            writer.Write((byte)marked.Length);
            foreach (MiniPlayer player in marked)
            {
                writer.Write((ushort)player.actor);
                writer.Write(MarksOf(player));
            }
        }

        public override void Read(BinaryReader reader)
        {
            int sentDeal = reader.ReadInt32(), count = reader.ReadByte();
            MiniMatch.Check(count <= MiniMatch.MostPlayers + MiniMatch.MostBots);
            Dictionary<int, int> sent = new Dictionary<int, int>();
            for (int i = 0; i < count; i++)
                sent[reader.ReadUInt16()] = reader.ReadInt32() & (1 << Size * Size) - 1;
            if (sentDeal != deal)
                made.Clear();
            deal = sentDeal;
            marks.Clear();
            foreach (KeyValuePair<int, int> mark in sent)
                marks[mark.Key] = mark.Value;
        }

        public override string Status(MiniPlayer me)
        {
            if (me == null)
                return "";
            int left = Option(1) == 2 ? Size * Size - Marked(MarksOf(me)) : Size - LineCounts(MarksOf(me)).Where(count => count < Size).DefaultIfEmpty().Max();
            return left == 1 ? "1 more square to go" : $"{left} more squares to go";
        }

        public override string Note(byte code, string a, string b, int number)
        {
            if (number < 0 || number >= squares.Length)
                return null;
            return code == NoteSaw ? $"Seen: {squares[number]}" : code == NoteTapped ? $"{a} marked: {squares[number]}" : code == NoteUndone ? $"{a} took back: {squares[number]}" : null;
        }

        public override string NoteSound(byte code) => code == NoteUndone ? null : "click";
        public override string Points(MiniPlayer player) => $"{player.points} squares";
    }
}
