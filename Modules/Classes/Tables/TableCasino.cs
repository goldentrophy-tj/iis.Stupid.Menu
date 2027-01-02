/*
 * ii's Stupid Menu  Modules/Classes/Tables/TableCasino.cs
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

namespace iiMenu.Modules.Classes.Tables
{
    /// <summary>Everyone bets on spots of the table and against the house. The chips are only for playing.</summary>
    public abstract class CasinoRules : TableRules
    {
        public const int Most = 100000000, MostSpots = 40;
        public const int PlaceBet = 0, TakeBet = 1, ClearBets = 2, GetReady = 3, SameBets = 4, Raise = 5, Fold = 6;
        private static readonly int[] coins = { 5, 25, 100, 500 };

        public override int Seats => 6;
        public override int Least => 1;
        protected abstract int Spots { get; }
        /// <summary>The chips a player can bet with. Every bet is a multiple of the first.</summary>
        public virtual int[] Coins => coins;
        /// <summary>With less than this you can't play a round.</summary>
        protected virtual int Needed => Coins[0];

        public readonly int[] Chips = new int[MostSeats], Won = new int[MostSeats], Again = new int[MostSeats];
        public readonly bool[] Ready = new bool[MostSeats];
        public readonly int[][] Bets = new int[MostSeats][];
        private readonly int[][] last = new int[MostSeats][];
        /// <summary>0 betting, 1 playing, 2 paid.</summary>
        public int Phase;
        /// <summary>Counts up with every round, and how much is left of the wheel or dice moving, in tenths of a second.</summary>
        public int Round, Clock;

        protected CasinoRules()
        {
            for (int seat = 0; seat < MostSeats; seat++)
            {
                Bets[seat] = new int[Spots];
                last[seat] = new int[Spots];
            }
        }

        public override bool Betting => Phase == 0;
        public override bool Waiting(int seat) => In[seat] && (Phase == 0 ? !Ready[seat] : Phase == 1 && Decides(seat));

        /// <summary>What a spot is called and what it pays.</summary>
        public abstract string Describe(int spot);
        /// <summary>What a spot pays now that the result is known. 0 loses and less gets the bet back.</summary>
        public virtual (int times, int per) Odds(int spot) => (0, 1);
        protected virtual string Ask => "Place your bets";
        /// <summary>The bets are closed and a round starts.</summary>
        protected abstract void Begin();
        /// <summary>Goes on after a pause in a round, until it calls Finish.</summary>
        protected abstract void Step();
        protected abstract void Table(TablePack pack, int viewer);
        protected virtual bool Decides(int seat) => false;
        protected virtual bool Decide(int seat, bool raise) => false;
        protected virtual void Clean() { }
        /// <summary>The most that can still be put on a spot, 0 when it is closed.</summary>
        protected virtual int Room(int seat, int spot) => Most;
        protected virtual int Unit(int spot) => Coins[0];
        /// <summary>Bets that have to stay until they are won or lost.</summary>
        public virtual bool Stuck(int seat, int spot) => false;
        /// <summary>Bets go back to the player after every round, or stay on the table.</summary>
        protected virtual bool Stay => false;

        public int Total(int seat)
        {
            int total = 0;
            foreach (int bet in Bets[seat])
                total += bet;
            return total;
        }

        public override void Start()
        {
            Over = false;
            for (int seat = 0; seat < Seats; seat++)
                Welcome(seat, In[seat]);
            Reopen();
        }

        public override void Welcome(int seat) => Welcome(seat, true);

        private void Welcome(int seat, bool plays)
        {
            In[seat] = plays;
            Chips[seat] = 500;
            Won[seat] = Again[seat] = 0;
            Ready[seat] = false;
            Array.Clear(Bets[seat], 0, Spots);
            Array.Clear(last[seat], 0, Spots);
        }

        public override void Next()
        {
            Pause = 0f;
            if (Phase == 1)
                Step();
            else
                Reopen();
        }

        private void Reopen()
        {
            Pause = 0f;
            Phase = 0;
            Turn = -1;
            List<string> broke = new List<string>();
            for (int seat = 0; seat < Seats; seat++)
            {
                Ready[seat] = false;
                for (int spot = 0; spot < Spots && !Stay; spot++)
                    Back(seat, spot);
                if (In[seat] && Chips[seat] + Total(seat) < Needed)
                {
                    Chips[seat] = 500;
                    broke.Add(Who(seat));
                }
            }
            Clean();
            Note = (broke.Count > 0 ? $"Out of chips, back to 500: {string.Join(", ", broke)}. " : "") + Ask;
        }

        private void Go()
        {
            int[] playing = Enumerable.Range(0, Seats).Where(seat => In[seat]).ToArray();
            if (playing.Length == 0 || playing.Any(seat => !Ready[seat]))
                return;
            if (playing.All(seat => Total(seat) == 0))
            {
                Reopen();
                Note = "Nobody bet. " + Note;
                return;
            }
            foreach (int seat in playing)
            {
                Won[seat] = 0;
                if (Stay || Total(seat) == 0)
                    continue;
                Array.Copy(Bets[seat], last[seat], Spots);
                Again[seat] = Total(seat);
            }
            Phase = 1;
            Round = Round % 200 + 1;
            Begin();
        }

        protected void Finish(string note, float seconds = 6f)
        {
            Phase = 2;
            Pause = seconds;
            Note = note;
        }

        /// <summary>Pays every bet by its odds.</summary>
        protected void Settle()
        {
            for (int seat = 0; seat < Seats; seat++)
                for (int spot = 0; spot < Spots; spot++)
                {
                    if (Bets[seat][spot] == 0)
                        continue;
                    (int times, int per) = Odds(spot);
                    if (times > 0)
                        Pay(seat, spot, times, per);
                    else if (times == 0)
                        Lose(seat, spot);
                }
        }

        private void Give(int seat, long amount) => Chips[seat] = (int)Math.Min(Most, Chips[seat] + amount);

        // The bet itself stays next to what it won, like on a real table
        protected void Pay(int seat, int spot, int times, int per = 1)
        {
            long won = (long)Bets[seat][spot] * times / per;
            Give(seat, won);
            Won[seat] = (int)Math.Min(int.MaxValue, Won[seat] + won);
        }

        protected void Lose(int seat, int spot)
        {
            Won[seat] -= Bets[seat][spot];
            Bets[seat][spot] = 0;
        }

        protected void Back(int seat, int spot)
        {
            Give(seat, Bets[seat][spot]);
            Bets[seat][spot] = 0;
        }

        protected void Put(int seat, int spot, int amount)
        {
            Chips[seat] -= amount;
            Bets[seat][spot] += amount;
        }

        /// <summary>The legal amount closest to what somebody wants to put on a spot, or 0.</summary>
        public int Fit(int seat, int spot, int wanted)
        {
            int unit = Unit(spot), room = Math.Min(Math.Min(Chips[seat], Most - Total(seat)), Room(seat, spot));
            if (room < unit || Bets[seat][spot] == 0 && Bets[seat].Count(bet => bet > 0) >= MostSpots)
                return 0;
            return Math.Min((Math.Min(wanted, room) + unit - 1) / unit * unit, room / unit * unit);
        }

        public override bool Act(int seat, int kind, int a, int b)
        {
            if (seat < 0 || seat >= Seats || !In[seat])
                return false;
            if (Phase != 0)
                return (kind == Raise || kind == Fold) && Phase == 1 && Decides(seat) && Decide(seat, kind == Raise);
            if (Ready[seat])
                return false;
            switch (kind)
            {
                case PlaceBet:
                    if (a < 0 || a >= Spots || b <= 0 || Fit(seat, a, b) != b)
                        return false;
                    Put(seat, a, b);
                    return true;
                case TakeBet:
                    if (a < 0 || a >= Spots || Bets[seat][a] == 0 || Stuck(seat, a))
                        return false;
                    Back(seat, a);
                    return true;
                case ClearBets:
                    int before = Chips[seat];
                    for (int spot = 0; spot < Spots; spot++)
                        if (!Stuck(seat, spot))
                            Back(seat, spot);
                    return Chips[seat] != before;
                case GetReady:
                    Ready[seat] = true;
                    Go();
                    return true;
                case SameBets:
                    if (Again[seat] == 0 || Again[seat] > Chips[seat] || Total(seat) > 0)
                        return false;
                    for (int spot = 0; spot < Spots; spot++)
                        if (last[seat][spot] > 0 && Fit(seat, spot, last[seat][spot]) == last[seat][spot])
                            Put(seat, spot, last[seat][spot]);
                    return Total(seat) > 0;
            }
            return false;
        }

        public override void Idle(int seat)
        {
            if (Phase == 1)
            {
                Act(seat, Fold, 0, 0);
                return;
            }
            // Whoever left is out of the game, so the next rounds don't wait for them
            if (Phase != 0 || !In[seat])
                return;
            In[seat] = false;
            Array.Clear(Bets[seat], 0, Spots);
            Go();
        }

        /// <summary>A spot a bot would like to bet on, which may be closed.</summary>
        protected abstract int Like(int seat);
        protected virtual int Likes => 3;
        protected virtual bool Risks(int seat) => true;

        public override void Think(int seat)
        {
            if (!Waiting(seat))
                return;
            if (Phase == 1)
            {
                if (!Act(seat, Risks(seat) ? Raise : Fold, 0, 0))
                    Act(seat, Fold, 0, 0);
                return;
            }
            int placed = Bets[seat].Count(bet => bet > 0);
            bool more = placed < Likes && Luck.Next(placed + 1) == 0;
            for (int i = 0; i < 6 && more; i++)
            {
                int spot = Like(seat), amount = Fit(seat, spot, Math.Max(Coins[0], Chips[seat] / Luck.Next(12, 40)));
                if (Bets[seat][spot] == 0 && amount > 0 && amount <= Math.Max(40, Chips[seat] / 5) && Act(seat, PlaceBet, spot, amount))
                    return;
            }
            Act(seat, GetReady, 0, 0);
        }

        protected override void Sync(TablePack pack, int viewer)
        {
            pack.Number(ref Phase, 0, 2);
            pack.Number(ref Round, 0, 200);
            Clock = pack.Reading ? 0 : Math.Max(0, Math.Min(200, (int)(Pause * 10f)));
            pack.Number(ref Clock, 0, 200);
            pack.Flags(Ready);
            pack.Numbers(Chips, 0, Most);
            pack.Numbers(Again, 0, Most);
            pack.Numbers(Won, int.MinValue, int.MaxValue);
            for (int seat = 0; seat < Seats; seat++)
            {
                int count = pack.Reading ? 0 : Bets[seat].Count(bet => bet > 0), at = 0;
                pack.Number(ref count, 0, Math.Min(MostSpots, Spots));
                if (pack.Reading)
                    Array.Clear(Bets[seat], 0, Spots);
                for (int i = 0; i < count; i++)
                {
                    while (!pack.Reading && Bets[seat][at] == 0)
                        at++;
                    pack.Number(ref at, 0, Spots - 1);
                    pack.Number(ref Bets[seat][at], 1, Most);
                    at++;
                }
            }
            Table(pack, viewer);
        }

        protected static void Cards(TablePack pack, List<int> cards, bool visible, int most)
        {
            pack.Cards(cards, visible, 52);
            if (cards.Count > most)
                throw new InvalidDataException("Too many cards in a table packet");
        }

        /// <summary>Takes a card, from a fresh stack when too few are left for a round.</summary>
        protected int Deal(List<int> deck, int decks, int least)
        {
            if (deck.Count < least)
            {
                deck.Clear();
                for (int i = 0; i < decks; i++)
                    deck.AddRange(PlayingCards.Deck());
                Shuffle(deck);
            }
            return Take(deck);
        }
    }

    public sealed class RouletteRules : CasinoRules
    {
        public const float Seconds = 9f;
        /// <summary>The numbers around the wheel, clockwise.</summary>
        public static readonly int[] Wheel = { 0, 32, 15, 19, 4, 21, 2, 25, 17, 34, 6, 27, 13, 36, 11, 30, 8, 23, 10, 5, 24, 16, 33, 1, 20, 14, 31, 9, 22, 18, 29, 7, 28, 12, 35, 3, 26 };
        private static readonly int[] reds = { 1, 3, 5, 7, 9, 12, 14, 16, 18, 19, 21, 23, 25, 27, 30, 32, 34, 36 };
        /// <summary>Every bet with the middle of its spot, in half squares from the middle of the 1. The 3 is at y 4, the lines below the 1 at -1.</summary>
        public static readonly (int x, int y, int[] covers)[] Layout = MakeLayout();

        public int Result = -1, Before = -1;
        protected override int Spots => Layout.Length;
        public static bool Red(int number) => Array.IndexOf(reds, number) >= 0;

        private static (int, int, int[])[] MakeLayout()
        {
            List<(int, int, int[])> spots = new List<(int, int, int[])> { (-2, 2, new[] { 0 }) };
            // A spot between squares covers all of the squares it touches
            for (int x = -1; x < 23; x++)
                for (int y = -1; y < 5; y++)
                    spots.Add((x, y, Enumerable.Range(0, 37).Where(number => number == 0 ? x == -1 : Math.Abs((number - 1) / 3 * 2 - x) < 2 && (y < 0 || Math.Abs((number - 1) % 3 * 2 - y) < 2)).ToArray()));
            int[] all = Enumerable.Range(1, 36).ToArray();
            for (int i = 0; i < 3; i++)
            {
                int which = i;
                spots.Add((24, i * 2, all.Where(number => (number - 1) % 3 == which).ToArray()));
                spots.Add((i * 8 + 3, -3, all.Where(number => (number - 1) / 12 == which).ToArray()));
            }
            Func<int, bool>[] halves = { number => number < 19, number => number % 2 == 0, Red, number => !Red(number), number => number % 2 == 1, number => number > 18 };
            for (int i = 0; i < 6; i++)
                spots.Add((i * 4 + 1, -5, all.Where(halves[i]).ToArray()));
            return spots.ToArray();
        }

        public static string Color(int number) => number == 0 ? "green" : Red(number) ? "red" : "black";

        public override string Describe(int spot)
        {
            (int x, int y, int[] covers) = Layout[spot];
            string[] halves = { "1 to 18", "Even", "Red", "Black", "Odd", "19 to 36" };
            string name = y == -5 ? halves[x / 4] : y == -3 ? $"{covers[0]} to {covers[11]}" : x == 24 ? $"Column of the {covers[11]}" : string.Join(" ", covers);
            return $"{name}, pays {36 / covers.Length - 1} to 1";
        }

        public override (int times, int per) Odds(int spot) => (Array.IndexOf(Layout[spot].covers, Result) >= 0 ? 36 / Layout[spot].covers.Length - 1 : 0, 1);

        protected override void Begin()
        {
            Before = Result;
            Result = Luck.Next(37);
            Pause = Seconds;
            Note = "No more bets, the ball is rolling";
        }

        protected override void Step()
        {
            Settle();
            Finish($"{Result} {Color(Result)}");
        }

        protected override void Table(TablePack pack, int viewer)
        {
            pack.Number(ref Result, -1, 36);
            pack.Number(ref Before, -1, 36);
        }

        protected override int Like(int seat) => Luck.Next(3) == 0 ? Luck.Next(Spots) : Spots - 1 - Luck.Next(12);
    }

    public sealed class CrapsRules : CasinoRules
    {
        public const int Pass = 0, DontPass = 1, Come = 2, DontCome = 3, Field = 4, Place = 5, PassOdds = 11, DontOdds = 12, ComeAt = 13, ComeOdds = 19, DontAt = 25, DontAtOdds = 31;
        public const float Seconds = 3f;
        public static readonly int[] Numbers = { 4, 5, 6, 8, 9, 10 };

        public int Point, Shooter = -1, A = 1, B = 6;
        protected override int Spots => 37;
        protected override bool Stay => true;
        protected override string Ask => Point > 0 ? $"The point is {Point}, {Who(Shooter)} rolls" : $"First roll, {Who(Shooter)} rolls. Bet on Pass or Don't Pass";

        public override void Start()
        {
            Point = 0;
            Shooter = First();
            base.Start();
        }

        protected override void Clean()
        {
            if (Shooter < 0 || !In[Shooter])
                Shooter = Math.Max(0, After(Math.Max(0, Shooter), seat => true));
        }

        public override void Idle(int seat)
        {
            base.Idle(seat);
            if (Phase != 0 || !In.Any(one => one))
                return;
            Clean();
            Note = Ask;
        }

        private static int Which(int spot) => spot < ComeAt ? spot - Place : (spot - ComeAt) % 6;
        /// <summary>What a bet against a 7 pays on a number at the true odds.</summary>
        private static (int times, int per) True(int which) => which == 0 || which == 5 ? (2, 1) : which == 1 || which == 4 ? (3, 2) : (6, 5);
        private static (int times, int per) Placed(int which) => which == 0 || which == 5 ? (9, 5) : which == 1 || which == 4 ? (7, 5) : (7, 6);

        public override string Describe(int spot)
        {
            string Name((int times, int per) pays) => $"{pays.times} to {pays.per}";
            switch (spot)
            {
                case Pass:
                    return "Pass Line, pays 1 to 1. First roll: 7 or 11 wins, 2, 3 or 12 loses. Then the point has to come before a 7";
                case DontPass:
                    return "Don't Pass, pays 1 to 1. First roll: 2 or 3 wins, 7 or 11 loses, 12 is a tie. Then a 7 has to come before the point";
                case Come:
                    return "Come, a Pass bet that starts with the next roll";
                case DontCome:
                    return "Don't Come, a Don't Pass bet that starts with the next roll";
                case Field:
                    return "Field, one roll: 3, 4, 9, 10, 11 pay 1 to 1, 2 pays 2 to 1, 12 pays 3 to 1";
                case PassOdds:
                    return "Odds behind Pass, pays 2 to 1 on 4 and 10, 3 to 2 on 5 and 9, 6 to 5 on 6 and 8";
                case DontOdds:
                    return "Odds behind Don't Pass, pays 1 to 2 on 4 and 10, 2 to 3 on 5 and 9, 5 to 6 on 6 and 8";
            }
            int which = Which(spot), number = Numbers[which];
            (int times, int per) = True(which);
            if (spot < ComeAt)
                return $"Place {number}, pays {Name(Placed(which))} when it comes before a 7. Off on the first roll";
            if (spot < ComeOdds)
                return $"Come bet on {number}, pays 1 to 1";
            if (spot < DontAt)
                return $"Odds behind Come on {number}, pays {Name((times, per))}";
            return spot < DontAtOdds ? $"Don't Come bet on {number}, pays 1 to 1" : $"Odds behind Don't Come on {number}, pays {Name((per, times))}";
        }

        protected override int Room(int seat, int spot)
        {
            int[] bets = Bets[seat];
            // 3, 4 or 5 times the bet by number, so that the odds always win 6 times as much
            int Behind(int flat, int which) => (int)Math.Min(Most, (long)bets[flat] * (which < 3 ? which + 3 : 8 - which)) - bets[spot];
            int Against(int flat) => (int)Math.Min(Most, (long)bets[flat] * 6) - bets[spot];
            int point = Array.IndexOf(Numbers, Point);
            if (spot == Pass || spot == DontPass)
                return Point == 0 ? Most : 0;
            if (spot == Come || spot == DontCome)
                return Point > 0 ? Most : 0;
            if (spot == PassOdds)
                return Point > 0 ? Behind(Pass, point) : 0;
            if (spot == DontOdds)
                return Point > 0 ? Against(DontPass) : 0;
            if (spot < ComeAt)
                return Most;
            if (spot >= ComeOdds && spot < DontAt)
                return Behind(spot - 6, Which(spot));
            return spot >= DontAtOdds ? Against(spot - 6) : 0;
        }

        // Every bet can be paid without a rest
        protected override int Unit(int spot)
        {
            int which = spot == PassOdds || spot == DontOdds ? Array.IndexOf(Numbers, Point) : Which(spot);
            bool six = which == 2 || which == 3, five = which == 1 || which == 4;
            if (spot >= Place && spot < PassOdds)
                return six ? 6 : 5;
            if (spot == PassOdds || spot >= ComeOdds && spot < DontAt)
                return five ? 10 : 5;
            if (spot == DontOdds || spot >= DontAtOdds)
                return six ? 6 : five ? 15 : 10;
            return 5;
        }

        public override bool Stuck(int seat, int spot) => Point > 0 && (spot == Pass || spot == DontPass) || spot >= ComeAt && spot < ComeOdds || spot >= DontAt && spot < DontAtOdds;

        protected override void Begin()
        {
            Clean();
            A = Luck.Next(1, 7);
            B = Luck.Next(1, 7);
            Pause = Seconds;
            Note = $"{Who(Shooter)} throws the dice";
        }

        protected override void Step()
        {
            int roll = A + B;
            for (int seat = 0; seat < Seats; seat++)
                Roll(seat, roll);

            string note = $"{A} and {B}, {roll}";
            if (Point == 0)
            {
                note += roll == 7 || roll == 11 ? ". Pass wins" : roll == 2 || roll == 3 || roll == 12 ? ". Craps, Pass loses" : " is the point";
                Point = Array.IndexOf(Numbers, roll) >= 0 ? roll : 0;
            }
            else if (roll == Point)
            {
                note += ". The point was made, Pass wins";
                Point = 0;
            }
            else if (roll == 7)
            {
                note += ". Seven out, Pass loses";
                Point = 0;
                Shooter = Math.Max(0, After(Shooter, seat => true));
            }
            Finish(note, 3f);
        }

        private void Roll(int seat, int roll)
        {
            int[] bets = Bets[seat];
            bool first = Point == 0, craps = roll == 2 || roll == 3 || roll == 12, natural = roll == 7 || roll == 11;
            int point = Array.IndexOf(Numbers, roll);

            if (roll == 7 || roll > 4 && roll < 9)
                Lose(seat, Field);
            else
                Pay(seat, Field, roll == 2 ? 2 : roll == 12 ? 3 : 1);

            for (int which = 0; which < 6; which++)
            {
                (int times, int per) = True(which);
                bool hit = which == point;
                if (!hit && roll != 7)
                    continue;
                if (!first && hit)
                    Pay(seat, Place + which, Placed(which).times, Placed(which).per);
                else if (!first)
                    Lose(seat, Place + which);

                if (hit)
                {
                    Pay(seat, ComeAt + which, 1);
                    // Come odds don't count on a first roll
                    if (!first)
                        Pay(seat, ComeOdds + which, times, per);
                    Lose(seat, DontAt + which);
                    Lose(seat, DontAtOdds + which);
                }
                else
                {
                    Lose(seat, ComeAt + which);
                    if (!first)
                        Lose(seat, ComeOdds + which);
                    Pay(seat, DontAt + which, 1);
                    Pay(seat, DontAtOdds + which, per, times);
                }
                foreach (int spot in new[] { ComeAt, ComeOdds, DontAt, DontAtOdds })
                    Back(seat, spot + which);
            }

            if (natural)
            {
                Pay(seat, Come, 1);
                Back(seat, Come);
                Lose(seat, DontCome);
            }
            else if (craps)
            {
                Lose(seat, Come);
                if (roll != 12)
                    Pay(seat, DontCome, 1);
                Back(seat, DontCome);
            }
            else
            {
                bets[ComeAt + point] += bets[Come];
                bets[DontAt + point] += bets[DontCome];
                bets[Come] = bets[DontCome] = 0;
            }

            if (first)
            {
                if (natural)
                {
                    Pay(seat, Pass, 1);
                    Lose(seat, DontPass);
                }
                else if (craps)
                {
                    Lose(seat, Pass);
                    if (roll != 12)
                        Pay(seat, DontPass, 1);
                }
            }
            else if (roll == Point || roll == 7)
            {
                (int times, int per) = True(Array.IndexOf(Numbers, Point));
                bool made = roll == Point;
                if (made)
                {
                    Pay(seat, Pass, 1);
                    Pay(seat, PassOdds, times, per);
                    Lose(seat, DontPass);
                    Lose(seat, DontOdds);
                }
                else
                {
                    Lose(seat, Pass);
                    Lose(seat, PassOdds);
                    Pay(seat, DontPass, 1);
                    Pay(seat, DontOdds, per, times);
                }
                Back(seat, PassOdds);
                Back(seat, DontOdds);
            }
        }

        protected override void Table(TablePack pack, int viewer)
        {
            pack.Number(ref Point, 0, 10);
            if (pack.Reading && Point > 0 && Array.IndexOf(Numbers, Point) < 0)
                throw new InvalidDataException("Bad point in a table packet");
            pack.Number(ref Shooter, -1, MostSeats - 1);
            pack.Number(ref A, 1, 6);
            pack.Number(ref B, 1, 6);
        }

        protected override int Likes => 5;
        protected override int Like(int seat)
        {
            if (Point == 0)
                return Bets[seat][Pass] + Bets[seat][DontPass] > 0 ? Field : Luck.Next(5) == 0 ? DontPass : Pass;
            int[] good = { PassOdds, PassOdds, DontOdds, Place + 2, Place + 3, Come, ComeOdds + Luck.Next(6) };
            return good[Luck.Next(good.Length)];
        }
    }

    public sealed class BaccaratRules : CasinoRules
    {
        // A bet on the banker pays 19 to 20, so everything goes in steps of 20
        private static readonly int[] coins = { 20, 40, 100, 500 };
        public override int[] Coins => coins;
        protected override int Spots => 3;
        public readonly List<int> Player = new List<int>(), Banker = new List<int>();
        private readonly List<int> deck = new List<int>();

        private static int Worth(int card) => card % 13 == 12 ? 1 : card % 13 < 8 ? card % 13 + 2 : 0;
        public static int Points(List<int> cards) => cards.Sum(card => card < 52 ? Worth(card) : 0) % 10;

        public override string Describe(int spot) => spot == 0 ? "Player, pays 1 to 1" : spot == 1 ? "Banker, pays 19 to 20" : "Tie, pays 8 to 1";

        public override (int times, int per) Odds(int spot)
        {
            int winner = Math.Sign(Points(Player) - Points(Banker));
            if (winner == 0)
                return (spot == 2 ? 8 : -1, 1);
            return spot == 0 ? (winner > 0 ? 1 : 0, 1) : spot == 1 ? (winner < 0 ? 19 : 0, 20) : (0, 1);
        }

        protected override void Clean()
        {
            Player.Clear();
            Banker.Clear();
        }

        protected override void Begin()
        {
            Clean();
            Player.Add(Deal(deck, 8, 60));
            Pause = 1f;
            Note = "No more bets";
        }

        private bool BankerDraws()
        {
            int points = Points(Banker);
            if (Player.Count == 2)
                return points < 6;
            int third = Worth(Player[2]);
            return points < 3 || points == 3 && third != 8 || points == 4 && third > 1 && third < 8 || points == 5 && third > 3 && third < 8 || points == 6 && (third == 6 || third == 7);
        }

        protected override void Step()
        {
            int player = Points(Player), banker = Points(Banker);
            List<int> next = null;
            if (Player.Count < 2 || Banker.Count < 2)
                next = Player.Count > Banker.Count ? Banker : Player;
            else if (Player.Count > 2 || Banker.Count > 2 || player < 8 && banker < 8)
                next = Player.Count == 2 && Banker.Count == 2 && player < 6 ? Player : Banker.Count == 2 && BankerDraws() ? Banker : null;
            if (next == null)
            {
                Settle();
                Finish($"{(player > banker ? "Player wins" : banker > player ? "Banker wins" : "Tie")}, {Math.Max(player, banker)} to {Math.Min(player, banker)}");
                return;
            }
            next.Add(Deal(deck, 8, 1));
            Pause = Player.Count + Banker.Count < 4 ? 0.7f : 1.6f;
            Note = $"Player has {Points(Player)}, banker has {Points(Banker)}";
        }

        protected override void Table(TablePack pack, int viewer)
        {
            Cards(pack, Player, true, 3);
            Cards(pack, Banker, true, 3);
        }

        protected override int Likes => 1;
        protected override int Like(int seat) => Luck.Next(12) == 0 ? 2 : Luck.Next(2);
    }

    public sealed class SicBoRules : CasinoRules
    {
        public const int Small = 0, Big = 1, Odd = 2, Even = 3, Triple = 4, AnyTriple = 10, Double = 11, Sum = 17, Pair = 31, Single = 46;
        public const float Seconds = 5f;
        private static readonly int[] sums = { 60, 30, 17, 12, 8, 6, 6, 6, 6, 8, 12, 17, 30, 60 };
        /// <summary>The 15 pairs of two different dice.</summary>
        public static readonly (int a, int b)[] Pairs = Enumerable.Range(1, 6).SelectMany(a => Enumerable.Range(a + 1, 6 - a).Select(b => (a, b))).ToArray();

        public readonly int[] Dice = { 1, 2, 3 };
        protected override int Spots => 52;

        private int Count(int value) => Dice.Count(die => die == value);
        public static int Pays(int spot) => spot < Triple ? 1 : spot < AnyTriple ? 180 : spot == AnyTriple ? 30 : spot < Sum ? 10 : spot < Pair ? sums[spot - Sum] : spot < Single ? 5 : 1;

        public override string Describe(int spot)
        {
            string name = spot == Small ? "Small, 4 to 10 without a triple" : spot == Big ? "Big, 11 to 17 without a triple" : spot == Odd ? "Odd without a triple" : spot == Even ? "Even without a triple"
                : spot < AnyTriple ? $"Three {spot - Triple + 1}s" : spot == AnyTriple ? "Any triple" : spot < Sum ? $"Two {spot - Double + 1}s" : spot < Pair ? $"A sum of {spot - Sum + 4}" : spot < Single ? $"{Pairs[spot - Pair].a} and {Pairs[spot - Pair].b}" : $"At least one {spot - Single + 1}";
            return spot < Single ? $"{name}, pays {Pays(spot)} to 1" : $"{name}, pays 1 to 1 for each";
        }

        public override (int times, int per) Odds(int spot)
        {
            int sum = Dice.Sum();
            bool triple = Dice[0] == Dice[1] && Dice[1] == Dice[2];
            if (spot >= Single)
                return (Count(spot - Single + 1), 1);
            bool won = spot == Small ? !triple && sum < 11 : spot == Big ? !triple && sum > 10 : spot == Odd ? !triple && sum % 2 == 1 : spot == Even ? !triple && sum % 2 == 0
                : spot < AnyTriple ? Count(spot - Triple + 1) == 3 : spot == AnyTriple ? triple : spot < Sum ? Count(spot - Double + 1) > 1 : spot < Pair ? sum == spot - Sum + 4 : Count(Pairs[spot - Pair].a) > 0 && Count(Pairs[spot - Pair].b) > 0;
            return (won ? Pays(spot) : 0, 1);
        }

        protected override void Begin()
        {
            for (int i = 0; i < 3; i++)
                Dice[i] = Luck.Next(1, 7);
            Pause = Seconds;
            Note = "No more bets, the dice are being shaken";
        }

        protected override void Step()
        {
            Settle();
            int sum = Dice.Sum();
            Finish($"{Dice[0]}, {Dice[1]} and {Dice[2]}, {sum}" + (Dice[0] == Dice[1] && Dice[1] == Dice[2] ? ". A triple" : sum < 11 ? ". Small" : ". Big"));
        }

        protected override void Table(TablePack pack, int viewer) => pack.Numbers(Dice, 1, 6);
        protected override int Like(int seat) => Luck.Next(2) == 0 ? Luck.Next(4) : Luck.Next(3) == 0 ? Single + Luck.Next(6) : Luck.Next(Spots);
    }

    public sealed class ThreeCardRules : CasinoRules
    {
        public const int Ante = 0, PairPlus = 1, Play = 2;
        protected override int Spots => 3;
        protected override int Needed => 10;
        public static readonly string[] HandNames = { "a high card", "a pair", "a flush", "a straight", "three of a kind", "a straight flush" };
        private static readonly int[] plus = { 0, 1, 4, 6, 30, 40 }, bonus = { 0, 0, 0, 1, 4, 5 };

        public readonly List<int>[] Hand = Hands();
        public readonly List<int> Dealer = new List<int>();
        /// <summary>0 not decided, 1 plays, 2 folded.</summary>
        public readonly int[] Choice = new int[MostSeats];
        private readonly List<int> deck = new List<int>();

        /// <summary>Higher is better, and the hand name is the value shifted by 12.</summary>
        public static int Value(List<int> cards)
        {
            int[] ranks = cards.Select(card => card % 13).OrderByDescending(rank => rank).ToArray();
            bool flush = cards.All(card => card / 13 == cards[0] / 13), low = ranks[0] == 12 && ranks[1] == 1 && ranks[2] == 0;
            if (low || ranks[0] == ranks[1] + 1 && ranks[1] == ranks[2] + 1)
                return (flush ? 5 : 3) << 12 | (low ? 1 : ranks[0]);
            if (ranks[0] == ranks[2])
                return 4 << 12 | ranks[0];
            if (ranks[0] == ranks[1] || ranks[1] == ranks[2])
                return 1 << 12 | ranks[1] << 4 | (ranks[0] == ranks[1] ? ranks[2] : ranks[0]);
            return (flush ? 2 << 12 : 0) | ranks[0] << 8 | ranks[1] << 4 | ranks[2];
        }

        /// <summary>The dealer needs a queen or better to play.</summary>
        public static bool Opens(int value) => value >= 10 << 8;

        public override string Describe(int spot) => spot == Ante ? "Ante, pays 1 to 1. A straight or better pays a bonus" : spot == PairPlus ? "Pair Plus. Pair 1, flush 4, straight 6, three of a kind 30, straight flush 40 to 1" : "Play, pays 1 to 1 when you beat the dealer";

        // Nobody can put in so much that they can't pay to play
        protected override int Room(int seat, int spot) => spot == Ante ? (Chips[seat] - Bets[seat][Ante]) / 2 : spot == PairPlus ? Chips[seat] - Bets[seat][Ante] : 0;
        protected override bool Decides(int seat) => Bets[seat][Ante] > 0 && Choice[seat] == 0;

        protected override void Clean()
        {
            Dealer.Clear();
            for (int seat = 0; seat < Seats; seat++)
            {
                Hand[seat].Clear();
                Choice[seat] = 0;
            }
        }

        protected override void Begin()
        {
            Clean();
            deck.Clear();
            for (int i = 0; i < 3; i++)
            {
                for (int seat = 0; seat < Seats; seat++)
                    if (Total(seat) > 0)
                        Hand[seat].Add(Deal(deck, 1, 1));
                Dealer.Add(Deal(deck, 1, 1));
            }
            Note = "Look at your cards, then play or fold";
            Check();
        }

        protected override bool Decide(int seat, bool raise)
        {
            if (raise && Chips[seat] < Bets[seat][Ante])
                return false;
            if (raise)
                Put(seat, Play, Bets[seat][Ante]);
            Choice[seat] = raise ? 1 : 2;
            Note = $"{Who(seat)} {(raise ? "plays" : "folds")}";
            Check();
            return true;
        }

        private void Check()
        {
            if (!Enumerable.Range(0, Seats).Any(Decides))
                Pause = 1f;
        }

        protected override void Step()
        {
            int house = Value(Dealer);
            for (int seat = 0; seat < Seats; seat++)
            {
                if (Hand[seat].Count == 0)
                    continue;
                int value = Value(Hand[seat]), kind = value >> 12;
                if (Choice[seat] == 2)
                {
                    Lose(seat, Ante);
                    Lose(seat, PairPlus);
                    continue;
                }
                if (kind > 0)
                    Pay(seat, PairPlus, plus[kind]);
                else
                    Lose(seat, PairPlus);
                Pay(seat, Ante, bonus[kind]);
                if (!Opens(house))
                    Pay(seat, Ante, 1);
                else if (value > house)
                {
                    Pay(seat, Ante, 1);
                    Pay(seat, Play, 1);
                }
                else if (value < house)
                {
                    Lose(seat, Ante);
                    Lose(seat, Play);
                }
            }
            Finish(Opens(house) ? $"The dealer has {HandNames[house >> 12]}" : "The dealer has less than a queen, antes win and play bets go back", 8f);
        }

        protected override void Table(TablePack pack, int viewer)
        {
            pack.Numbers(Choice, 0, 2);
            for (int seat = 0; seat < Seats; seat++)
                Cards(pack, Hand[seat], seat == viewer || Phase == 2 && Choice[seat] != 2, 3);
            Cards(pack, Dealer, Phase == 2, 3);
            if (Phase == 2 && Dealer.Count != 3)
                throw new InvalidDataException("A dealer without cards in a table packet");
        }

        protected override int Likes => 2;
        protected override int Like(int seat) => Bets[seat][Ante] == 0 ? Ante : PairPlus;
        // Queen, 6 and 4 is the worst hand that is worth playing
        protected override bool Risks(int seat) => Value(Hand[seat]) >= (10 << 8 | 4 << 4 | 2);
    }

    public sealed class WarRules : CasinoRules
    {
        public const int Bet = 0, Tie = 1, War = 2;
        // Giving up costs half of the bet
        private static readonly int[] coins = { 10, 50, 100, 500 };
        public override int[] Coins => coins;
        protected override int Spots => 3;

        public readonly List<int>[] Hand = Hands();
        public readonly List<int> Dealer = new List<int>();
        /// <summary>0 not decided, 1 goes to war, 2 gave up.</summary>
        public readonly int[] Choice = new int[MostSeats];
        private readonly List<int> deck = new List<int>();

        private bool Ties(int seat) => Hand[seat].Count > 0 && Bets[seat][Bet] > 0 && Hand[seat][0] % 13 == Dealer[0] % 13;

        public override string Describe(int spot) => spot == Bet ? "Bet on a higher card than the dealer, pays 1 to 1" : spot == Tie ? "Tie, the same card as the dealer pays 10 to 1" : "War, pays 1 to 1";
        protected override int Room(int seat, int spot) => spot == War ? 0 : Most;
        protected override bool Decides(int seat) => Dealer.Count == 1 && Choice[seat] == 0 && Ties(seat);

        protected override void Clean()
        {
            Dealer.Clear();
            for (int seat = 0; seat < Seats; seat++)
            {
                Hand[seat].Clear();
                Choice[seat] = 0;
            }
        }

        protected override void Begin()
        {
            Clean();
            for (int seat = 0; seat < Seats; seat++)
                if (Total(seat) > 0)
                    Hand[seat].Add(Deal(deck, 6, 40));
            Dealer.Add(Deal(deck, 6, 1));
            for (int seat = 0; seat < Seats; seat++)
            {
                if (Hand[seat].Count == 0)
                    continue;
                int ahead = Hand[seat][0] % 13 - Dealer[0] % 13;
                if (ahead == 0)
                    Pay(seat, Tie, 10);
                else
                {
                    Lose(seat, Tie);
                    if (ahead > 0)
                        Pay(seat, Bet, 1);
                    else
                        Lose(seat, Bet);
                }
            }
            Note = $"The dealer has {Called(Dealer[0])}";
            if (Enumerable.Range(0, Seats).Any(Decides))
                Note += ". A tie: go to war or give up half of the bet";
            else
                Finish(Note, 5f);
        }

        private static string Called(int card) => $"{(card % 13 == 12 || card % 13 == 6 ? "an" : "a")} {PlayingCards.Ranks[card % 13]}";

        protected override bool Decide(int seat, bool raise)
        {
            if (raise && Chips[seat] < Bets[seat][Bet])
                return false;
            Choice[seat] = raise ? 1 : 2;
            Note = $"{Who(seat)} {(raise ? "goes to war" : "gives up")}";
            if (raise)
                Put(seat, War, Bets[seat][Bet]);
            else
            {
                int half = Bets[seat][Bet] / 2;
                Bets[seat][Bet] -= half;
                Won[seat] -= half;
            }
            if (!Enumerable.Range(0, Seats).Any(Decides))
                Pause = 1.2f;
            return true;
        }

        protected override void Step()
        {
            if (!Choice.Any(choice => choice == 1))
            {
                Finish(Note, 4f);
                return;
            }
            for (int i = 0; i < 3; i++)
                Deal(deck, 6, 1);
            for (int seat = 0; seat < Seats; seat++)
                if (Choice[seat] == 1)
                    Hand[seat].Add(Deal(deck, 6, 1));
            Dealer.Add(Deal(deck, 6, 1));
            for (int seat = 0; seat < Seats; seat++)
            {
                if (Choice[seat] != 1)
                    continue;
                // Only the second bet wins, the first one goes back
                if (Hand[seat][1] % 13 >= Dealer[1] % 13)
                    Pay(seat, War, 1);
                else
                {
                    Lose(seat, Bet);
                    Lose(seat, War);
                }
            }
            Finish($"In the war the dealer has {Called(Dealer[1])}");
        }

        protected override void Table(TablePack pack, int viewer)
        {
            pack.Numbers(Choice, 0, 2);
            for (int seat = 0; seat < Seats; seat++)
                Cards(pack, Hand[seat], true, 2);
            Cards(pack, Dealer, true, 2);
        }

        protected override int Likes => Luck.Next(8) == 0 ? 2 : 1;
        protected override int Like(int seat) => Bets[seat][Bet] == 0 ? Bet : Tie;
    }

    public sealed class BigSixRules : CasinoRules
    {
        public const float Seconds = 9f;
        public static readonly int[] Pays = { 1, 2, 5, 10, 20, 45, 45 };
        public static readonly string[] SpotNames = { "1", "2", "5", "10", "20", "Banana", "Monke" };
        /// <summary>The spots around the wheel, clockwise.</summary>
        public static readonly int[] Wheel = "501020103010201041012010301601020103010201042012010301".Select(letter => letter - '0').ToArray();

        public int Result = -1, Before = -1;
        protected override int Spots => 7;

        public override string Describe(int spot) => $"{SpotNames[spot]}, pays {Pays[spot]} to 1";
        public override (int times, int per) Odds(int spot) => (Result >= 0 && Wheel[Result] == spot ? Pays[spot] : 0, 1);

        protected override void Begin()
        {
            Before = Result;
            Result = Luck.Next(Wheel.Length);
            Pause = Seconds;
            Note = "No more bets, the wheel is spinning";
        }

        protected override void Step()
        {
            Settle();
            Finish($"The wheel stopped on {SpotNames[Wheel[Result]]}, pays {Pays[Wheel[Result]]} to 1");
        }

        protected override void Table(TablePack pack, int viewer)
        {
            pack.Number(ref Result, -1, Wheel.Length - 1);
            pack.Number(ref Before, -1, Wheel.Length - 1);
        }

        protected override int Like(int seat) => Math.Min(Luck.Next(7), Luck.Next(7));
    }
}
