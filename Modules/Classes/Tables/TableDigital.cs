/*
 * ii's Stupid Menu  Modules/Classes/Tables/TableDigital.cs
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
    /// <summary>The pages of the list of games. Everything with a screen comes after the games you play with real pieces.</summary>
    public static class TablePages
    {
        public const int Spots = 11;
        public static readonly List<(string name, int[] games)> All = Build();

        private static List<(string, int[])> Build()
        {
            int[] kinds = Enumerable.Range(0, TableRules.Names.Length).ToArray();
            (string name, List<int> games)[] groups =
            {
                ("Table Games", kinds.Where(kind => !(TableRules.Make(kind) is DigitalRules)).ToList()),
                ("Digital Casino", kinds.Where(kind => TableRules.Make(kind) is DigitalRules).ToList())
            };
            List<(string, int[])> pages = new List<(string, int[])>();
            for (int group = 0; group < groups.Length; group++)
                for (List<int> left = groups[group].games; left.Count > 0;)
                {
                    int room = Spots - (pages.Count > 0 ? 1 : 0);
                    if (left.Count > room || groups.Skip(group + 1).Any(other => other.games.Count > 0))
                        room--;
                    int count = Math.Min(room, left.Count);
                    pages.Add((groups[group].name, left.Take(count).ToArray()));
                    left.RemoveRange(0, count);
                }
            return pages;
        }
    }

    /// <summary>A machine for one player. Chips are counted in hundredths, so a payout is never rounded.</summary>
    public abstract class DigitalRules : TableRules
    {
        public const int Go = 0, Cash = 1, Less = 2, More = 3, Set = 4, Pick = 5;
        public const int Ready = 0, Live = 1, Moving = 2;
        public const int Fresh = 50000, Most = 2000000000, TopRate = 100000;
        public static readonly int[] Bets = { 5, 10, 25, 50, 100, 250, 500, 1000 };

        // What you have goes with you from one machine to the next
        private static int bank = Fresh;
        private int paid;

        public int Phase, Level = 1, Chips = Fresh, Won = -1, Rate;
        /// <summary>Changes with everything that starts to move.</summary>
        public int Round;

        public override int Seats => 1;
        public override int Least => 1;
        public int Stake => Bets[Level] * 100;
        public bool CanMore => Level < Bets.Length - 1 && Bets[Level + 1] * 100 <= Chips;
        /// <summary>What comes back in the long run, in hundredths of a percent.</summary>
        public virtual int Return => 9800;
        public virtual string Odds => $"Returns {Return / 100}.{Return / 10 % 10}%";
        public virtual bool CanStop => Phase == Live;

        public static void Reset() => bank = Fresh;
        public static string Money(int hundredths) => hundredths / 100 + (hundredths % 100 == 0 ? "" : "." + (hundredths % 100).ToString("00"));
        public static string Times(int rate) => rate / 100 + "." + (rate % 100).ToString("00") + "x";

        protected virtual void SetUp() { }
        protected virtual bool Fits(int a) => a == 0;
        protected abstract void Begin(int a);
        protected virtual void Stop() => Pay(Rate);
        protected virtual bool Choose(int kind, int a) => false;
        protected abstract void Share(TablePack pack);

        public override void Start()
        {
            Over = false;
            Turn = 0;
            Phase = Ready;
            Won = -1;
            Rate = 0;
            // The last bet can have been left behind on another machine
            Chips = bank = bank < Bets[0] * 100 ? Fresh : bank;
            Lower();
            SetUp();
            Note = "Choose your bet";
        }

        public sealed override bool Act(int seat, int kind, int a, int b)
        {
            if (seat != 0 || b != 0)
                return false;
            switch (kind)
            {
                case Go:
                    if (Phase != Ready || Chips < Stake || !Fits(a))
                        return false;
                    bank = Chips -= Stake;
                    Won = -1;
                    Rate = 0;
                    Move();
                    Begin(a);
                    return true;
                case Cash:
                    if (a != 0 || !CanStop)
                        return false;
                    Stop();
                    return true;
                case Less:
                case More:
                    if (a != 0 || Phase != Ready || !(kind == Less ? Level > 0 : CanMore))
                        return false;
                    Level += kind == Less ? -1 : 1;
                    return true;
                default:
                    return Choose(kind, a);
            }
        }

        protected void Move() => Round = (Round + 1) % 250;

        /// <summary>The end of a round, shown once whatever moves has stopped.</summary>
        protected void Pay(int rate, float wait = 0f)
        {
            Rate = rate;
            paid = (int)Math.Min(Most, (long)Bets[Level] * rate);
            bank = (int)Math.Min(Most, (long)bank + paid);
            Phase = Moving;
            Pause = wait;
            if (wait <= 0f)
                Settle();
        }

        public override void Next() => Settle();

        protected virtual void Settle()
        {
            Pause = 0f;
            Phase = Ready;
            Won = paid;
            Chips = bank;
            Note = Won == 0 ? "No win" : Won < Stake ? $"Got {Money(Won)} back" : $"Won {Money(Won)}";
            if (bank < Bets[0] * 100)
            {
                Chips = bank = Fresh;
                Note += ". Out of chips, back to 500";
            }
            Lower();
        }

        private void Lower()
        {
            while (Level > 0 && Stake > Chips)
                Level--;
        }

        protected sealed override void Sync(TablePack pack, int viewer)
        {
            pack.Number(ref Phase, Ready, Moving);
            pack.Number(ref Level, 0, Bets.Length - 1);
            pack.Number(ref Chips, 0, Most);
            pack.Number(ref Round, 0, 249);
            pack.Number(ref Won, -1, Most);
            pack.Number(ref Rate, 0, TopRate * 20);
            Share(pack);
        }

        /// <summary>A multiplier that reaches any x with a chance of 0.99 / x.</summary>
        protected int Fair(int most) => (int)Math.Min(most, Math.Floor(99d / (1d - Luck.NextDouble())));

        protected static void Remember(int[] list, int value)
        {
            Array.Copy(list, 0, list, 1, list.Length - 1);
            list[0] = value;
        }
    }

    public sealed class SlotsRules : DigitalRules
    {
        public const float Spin = 2.4f;
        public const int Wild = 7;
        // Every reel is this strip, and each place on it is as likely as any other
        public static readonly int[] Strip = { 3, 4, 1, 6, 2, 1, 4, 0, 2, 7, 0, 2, 3, 1, 0, 6, 1, 0, 5, 1, 4, 3, 2, 1, 3, 0, 4, 1, 5, 2, 0, 3, 2, 0, 5 };
        /// <summary>For 3, 4 and 5 in a row, in bets on one line.</summary>
        public static readonly int[][] Pays =
        {
            new[] { 8, 25, 75 }, new[] { 8, 25, 75 }, new[] { 10, 40, 100 }, new[] { 15, 60, 200 }, new[] { 25, 100, 400 }, new[] { 50, 200, 1000 }, new[] { 100, 500, 2000 }, new[] { 200, 1000, 5000 }
        };
        public static readonly int[][] Lines =
        {
            new[] { 1, 1, 1, 1, 1 }, new[] { 0, 0, 0, 0, 0 }, new[] { 2, 2, 2, 2, 2 }, new[] { 0, 1, 2, 1, 0 }, new[] { 2, 1, 0, 1, 2 },
            new[] { 0, 0, 1, 2, 2 }, new[] { 2, 2, 1, 0, 0 }, new[] { 1, 0, 0, 0, 1 }, new[] { 1, 2, 2, 2, 1 }, new[] { 1, 0, 1, 2, 1 }
        };
        public readonly int[] Stops = { 0, 7, 14, 21, 28 };

        public override int Return => 9562;
        public int At(int reel, int row) => Strip[(Stops[reel] + row) % Strip.Length];

        /// <summary>What a line pays from the left, and how many symbols of it count.</summary>
        public static int Worth(int a, int b, int c, int d, int e, out int count)
        {
            int symbol = Wild, wilds = 0, same = 0;
            bool leading = true, going = true;
            for (int i = 0; i < 5 && going; i++)
            {
                int at = i == 0 ? a : i == 1 ? b : i == 2 ? c : i == 3 ? d : e;
                if (at != Wild)
                {
                    if (symbol == Wild)
                        symbol = at;
                    leading = false;
                }
                going = at == Wild || at == symbol;
                if (going)
                    same++;
                if (going && leading)
                    wilds++;
            }
            int line = same > 2 ? Pays[symbol][same - 3] : 0, star = wilds > 2 ? Pays[Wild][wilds - 3] : 0;
            count = star > line ? wilds : same;
            return Math.Max(line, star);
        }

        public int Worth(int line, out int count)
        {
            int[] rows = Lines[line];
            return Worth(At(0, rows[0]), At(1, rows[1]), At(2, rows[2]), At(3, rows[3]), At(4, rows[4]), out count);
        }

        protected override void Begin(int a)
        {
            for (int reel = 0; reel < Stops.Length; reel++)
                Stops[reel] = Luck.Next(Strip.Length);
            Note = "Spinning";
            // A bet is spread over 10 lines
            Pay(Enumerable.Range(0, Lines.Length).Sum(line => Worth(line, out _)) * 10, Spin);
        }

        protected override void Share(TablePack pack) => pack.Numbers(Stops, 0, Strip.Length - 1);
    }

    public sealed class CrashRules : DigitalRules
    {
        public static readonly int[] Autos = { 0, 120, 150, 200, 300, 500, 1000, 2500, 10000 };
        public int Auto, Elapsed, End = -1;
        public readonly int[] Past = Enumerable.Repeat(-1, 8).ToArray();
        private int point;
        private double time;

        public override int Return => 9900;
        public static double Height(double seconds) => Math.Exp(0.1155 * seconds);
        private static int At(double seconds) => (int)Math.Min(TopRate, 100d * Height(seconds));

        protected override void SetUp() => End = -1;

        protected override void Begin(int a)
        {
            point = Fair(TopRate);
            time = Elapsed = 0;
            End = -1;
            Phase = Live;
            Note = "Cash out before it crashes";
        }

        public override bool Tick(float delta)
        {
            if (Phase != Live)
                return false;
            time += delta;
            Elapsed = (int)(time * 1000d);
            int now = At(time), auto = Autos[Auto];
            if (auto > 0 && now >= auto && point >= auto)
                Finish(auto);
            else if (now > point)
                Finish(0);
            else if (now >= TopRate)
                Finish(TopRate);
            return Phase != Live;
        }

        protected override void Stop() => Finish(At(time));

        private void Finish(int rate)
        {
            End = Math.Max(100, point);
            Remember(Past, End);
            Pay(rate);
            if (rate == 0)
                Note = Note.Replace("No win", $"Crashed at {Times(End)}");
            else
                Note += $" at {Times(rate)}";
        }

        protected override bool Choose(int kind, int a)
        {
            if (kind != Set || Phase != Ready || a < 0 || a >= Autos.Length)
                return false;
            Auto = a;
            return true;
        }

        protected override void Share(TablePack pack)
        {
            pack.Number(ref Auto, 0, Autos.Length - 1);
            pack.Number(ref Elapsed, 0, 1000000);
            pack.Number(ref End, -1, TopRate);
            pack.Numbers(Past, -1, TopRate);
        }
    }

    public sealed class MinesRules : DigitalRules
    {
        public const int Closed = 0, Safe = 1, Mine = 2, Hit = 3;
        public readonly int[] Cells = new int[25];
        public int Count = 3;
        private readonly bool[] mines = new bool[25];

        public int Opened => Cells.Count(cell => cell == Safe);
        public override bool CanStop => Phase == Live && Opened > 0;
        // The payouts are rounded down to a hundredth
        public override string Odds => "Returns 97 to 98%";

        /// <summary>What you get for this many safe tiles, or 0 when there are not that many.</summary>
        public static int Worth(int mines, int opened)
        {
            double rate = 98d;
            for (int i = 0; i < opened; i++)
            {
                if (25 - mines - i <= 0)
                    return 0;
                rate *= (25d - i) / (25d - mines - i);
            }
            return (int)Math.Min(TopRate * 20, rate + 1e-7);
        }

        protected override void SetUp() => Array.Clear(Cells, 0, 25);

        protected override void Begin(int a)
        {
            Array.Clear(Cells, 0, 25);
            List<int> order = Enumerable.Range(0, 25).ToList();
            Shuffle(order);
            for (int i = 0; i < 25; i++)
                mines[order[i]] = i < Count;
            Phase = Live;
            Note = "Touch a tile";
        }

        protected override void Stop() => Finish(Rate);

        private void Finish(int rate)
        {
            for (int i = 0; i < 25; i++)
                if (mines[i] && Cells[i] == Closed)
                    Cells[i] = Mine;
            Pay(rate);
        }

        protected override bool Choose(int kind, int a)
        {
            if (kind == Set && Phase == Ready && a > 0 && a < 25)
            {
                Count = a;
                Array.Clear(Cells, 0, 25);
                Won = -1;
                return true;
            }
            if (kind != Pick || Phase != Live || a < 0 || a >= 25 || Cells[a] != Closed)
                return false;
            if (mines[a])
            {
                Cells[a] = Hit;
                Finish(0);
                return true;
            }
            Cells[a] = Safe;
            Rate = Worth(Count, Opened);
            Note = $"{Opened} safe, {Times(Rate)}";
            if (Rate >= TopRate || Opened == 25 - Count)
                Finish(Rate);
            return true;
        }

        protected override void Share(TablePack pack)
        {
            pack.Numbers(Cells, Closed, Hit);
            pack.Number(ref Count, 1, 24);
        }
    }

    public sealed class PlinkoRules : DigitalRules
    {
        public const int Rows = 12;
        public const float Fall = 3f;
        public static readonly string[] Risks = { "Low", "Medium", "High" };
        private static readonly int[][] rates =
        {
            new[] { 1000, 300, 160, 140, 110, 100, 50 }, new[] { 3300, 1100, 400, 200, 110, 60, 30 }, new[] { 17000, 2400, 810, 200, 70, 20, 20 }
        };
        public int Risk = 1;
        /// <summary>One bit for each row, set when the ball goes right.</summary>
        public int Path;

        public override int Return => Risk == 2 ? 9912 : Risk == 1 ? 9899 : 9898;
        public static int Worth(int risk, int bucket) => rates[risk][Math.Min(bucket, Rows - bucket)];

        public static int Bucket(int path, int rows = Rows)
        {
            int right = 0;
            for (int row = 0; row < rows; row++)
                right += path >> row & 1;
            return right;
        }

        protected override void Begin(int a)
        {
            Path = Luck.Next(1 << Rows);
            Note = "Falling";
            Pay(Worth(Risk, Bucket(Path)), Fall);
        }

        protected override bool Choose(int kind, int a)
        {
            if (kind != Set || Phase != Ready || a < 0 || a >= Risks.Length)
                return false;
            Risk = a;
            Won = -1;
            return true;
        }

        protected override void Share(TablePack pack)
        {
            pack.Number(ref Risk, 0, Risks.Length - 1);
            pack.Number(ref Path, 0, (1 << Rows) - 1);
        }
    }

    public sealed class DiceRules : DigitalRules
    {
        public const float Roll = 1.1f;
        public const int Fewest = 2, Highest = 97;
        /// <summary>Percent to win.</summary>
        public int Chance = 50;
        public bool Up = true;
        public int Result = 5000;

        public int Worth => 9900 / Chance;
        public override int Return => Chance * Worth;
        /// <summary>Between the numbers that win and the ones that lose, out of 10000.</summary>
        public int Edge => Up ? 10000 - Chance * 100 : Chance * 100;

        protected override void Begin(int a)
        {
            Result = Luck.Next(10000);
            Note = "Rolling";
            Pay((Up ? Result >= Edge : Result < Edge) ? Worth : 0, Roll);
        }

        protected override bool Choose(int kind, int a)
        {
            if (Phase != Ready)
                return false;
            if (kind == Set && a >= Fewest && a <= Highest)
                Chance = a;
            else if (kind == Pick && (a == 0 || a == 1))
                Up = a == 1;
            else
                return false;
            Won = -1;
            return true;
        }

        protected override void Share(TablePack pack)
        {
            pack.Number(ref Chance, Fewest, Highest);
            pack.Flag(ref Up);
            pack.Number(ref Result, 0, 9999);
        }
    }

    public sealed class HiLoRules : DigitalRules
    {
        public int Card = 20, Steps, Higher, Lower;
        public readonly int[] Past = Enumerable.Repeat(-1, 8).ToArray();
        private double fair = 1d;

        public override bool CanStop => Phase == Live && Steps > 0;
        public override string Odds => "Returns 97 to 98%";

        /// <summary>How many of the 13 ranks win. The lowest and highest card can also be guessed to come again.</summary>
        public static int Chances(int card, bool up)
        {
            int rank = card % 13;
            return up ? rank == 0 ? 12 : 13 - rank : rank == 12 ? 12 : rank + 1;
        }

        private static bool Wins(int rank, int next, bool up) => up ? rank == 0 ? next > 0 : next >= rank : rank == 12 ? next < 12 : next <= rank;
        private int Worth(bool up) => (int)Math.Min(TopRate * 20, 98d * fair * 13d / Chances(Card, up) + 1e-7);

        private void Count()
        {
            Higher = Worth(true);
            Lower = Worth(false);
        }

        protected override void SetUp()
        {
            Card = Luck.Next(52);
            for (int i = 0; i < Past.Length; i++)
                Past[i] = -1;
            Steps = 0;
            fair = 1d;
            Count();
        }

        protected override void Begin(int a)
        {
            Steps = 0;
            fair = 1d;
            Count();
            Phase = Live;
            Note = "Higher or lower?";
        }

        protected override bool Choose(int kind, int a)
        {
            if (a < 0 || a > 1 || !(kind == Pick ? Phase == Live : kind == Set && a == 0 && Phase != Moving))
                return false;
            int before = Card;
            Remember(Past, Card);
            Card = Luck.Next(52);
            Move();
            if (kind == Pick)
            {
                if (!Wins(before % 13, Card % 13, a == 1))
                {
                    Pay(0);
                    return true;
                }
                Steps++;
                Rate = a == 1 ? Higher : Lower;
                fair *= 13d / Chances(before, a == 1);
                Note = $"Right, {Times(Rate)}";
            }
            else
                Won = -1;
            Count();
            if (Rate >= TopRate)
                Pay(Rate);
            return true;
        }

        protected override void Settle()
        {
            base.Settle();
            fair = 1d;
            Count();
        }

        protected override void Share(TablePack pack)
        {
            pack.Number(ref Card, 0, 51);
            pack.Number(ref Steps, 0, 200);
            pack.Number(ref Higher, 0, TopRate * 20);
            pack.Number(ref Lower, 0, TopRate * 20);
            pack.Numbers(Past, -1, 51);
        }
    }

    public sealed class KenoRules : DigitalRules
    {
        public const int Spots = 40, Balls = 10;
        public const float Show = 2.8f;
        /// <summary>By how many you picked, then by how many of them came.</summary>
        public static readonly int[][] Pays =
        {
            new[] { 0 }, new[] { 0, 392 }, new[] { 0, 170, 570 }, new[] { 0, 100, 220, 2000 }, new[] { 0, 0, 200, 880, 9000 }, new[] { 0, 0, 130, 420, 1800, 30000 },
            new[] { 0, 0, 100, 250, 750, 7000, 50000 }, new[] { 0, 0, 100, 160, 400, 2000, 15000, 80000 }, new[] { 0, 0, 0, 200, 400, 1200, 5500, 40000, 90000 },
            new[] { 0, 0, 0, 150, 300, 600, 2500, 15000, 60000, 100000 }, new[] { 0, 0, 0, 120, 210, 400, 1500, 8000, 40000, 80000, 100000 }
        };
        private static readonly int[] returns = { 9800, 9800, 9827, 9838, 9818, 9814, 9823, 9826, 9883, 9803, 9816 };
        public readonly bool[] Picks = new bool[Spots];
        public readonly int[] Drawn = Enumerable.Repeat(-1, Balls).ToArray();

        public int Picked => Picks.Count(pick => pick);
        public int Hits => Drawn.Count(ball => ball >= 0 && Picks[ball]);
        public override int Return => returns[Math.Min(Balls, Picked)];

        protected override bool Fits(int a) => a == 0 && Picked > 0;

        private void Clear()
        {
            for (int i = 0; i < Balls; i++)
                Drawn[i] = -1;
            Won = -1;
        }

        protected override void Begin(int a)
        {
            List<int> balls = Enumerable.Range(0, Spots).ToList();
            Shuffle(balls);
            balls.CopyTo(0, Drawn, 0, Balls);
            Note = "Drawing";
            Pay(Pays[Picked][Hits], Show);
        }

        protected override bool Choose(int kind, int a)
        {
            if (Phase != Ready)
                return false;
            if (kind == Pick && a >= 0 && a < Spots && (Picks[a] || Picked < Balls))
                Picks[a] = !Picks[a];
            else if (kind == Set && a == 0)
                Array.Clear(Picks, 0, Spots);
            else if (kind == Set && a == 1 && Picked < Balls)
            {
                int[] free = Enumerable.Range(0, Spots).Where(spot => !Picks[spot]).ToArray();
                Picks[free[Luck.Next(free.Length)]] = true;
            }
            else
                return false;
            Clear();
            Note = Picked == 0 ? "Touch up to 10 numbers" : $"{Picked} picked";
            return true;
        }

        protected override void SetUp() => Clear();

        public override void Start()
        {
            base.Start();
            Note = "Touch up to 10 numbers";
        }

        protected override void Share(TablePack pack)
        {
            pack.Flags(Picks);
            pack.Numbers(Drawn, -1, Spots - 1);
        }
    }

    /// <summary>Jacks or Better, 9 for a full house and 6 for a flush.</summary>
    public sealed class VideoPokerRules : DigitalRules
    {
        public static readonly string[] Wins = { "", "Jacks or Better", "Two Pair", "Three of a Kind", "Straight", "Flush", "Full House", "Four of a Kind", "Straight Flush", "Royal Flush" };
        public static readonly int[] Pays = { 0, 1, 2, 3, 4, 6, 9, 25, 50, 800 };
        public readonly List<int> Hand = Enumerable.Repeat(TablePack.Hidden, 5).ToList();
        public readonly bool[] Held = new bool[5];

        public override int Return => 9954;

        public static int Rank(List<int> hand)
        {
            if (hand.Count != 5 || hand.Contains(TablePack.Hidden))
                return 0;
            int best = PlayingCards.Best(hand), name = best >> 20;
            if (name == 8)
                return (best & 15) == 12 ? 9 : 8;
            return name > 1 ? name : name == 1 && (best >> 12 & 15) >= 9 ? 1 : 0;
        }

        protected override void SetUp()
        {
            for (int i = 0; i < 5; i++)
                Hand[i] = TablePack.Hidden;
            Array.Clear(Held, 0, 5);
        }

        protected override void Begin(int a)
        {
            List<int> deck = PlayingCards.Deck();
            Shuffle(deck);
            for (int i = 0; i < 5; i++)
                Hand[i] = deck[i];
            Array.Clear(Held, 0, 5);
            Phase = Live;
            Note = "Hold what you want to keep";
        }

        protected override void Stop()
        {
            List<int> deck = PlayingCards.Deck().Except(Hand).ToList();
            Shuffle(deck);
            for (int i = 0; i < 5; i++)
                if (!Held[i])
                    Hand[i] = Take(deck);
            Move();
            int rank = Rank(Hand);
            Pay(Pays[rank] * 100);
            if (rank > 0)
                Note = $"{Wins[rank]}. {Note}";
        }

        protected override bool Choose(int kind, int a)
        {
            if (kind != Pick || Phase != Live || a < 0 || a >= 5)
                return false;
            Held[a] = !Held[a];
            return true;
        }

        protected override void Share(TablePack pack)
        {
            pack.Cards(Hand, true, 52);
            if (Hand.Count != 5)
                throw new InvalidDataException("Bad hand in a table packet");
            pack.Flags(Held);
        }
    }

    public sealed class LimboRules : DigitalRules
    {
        public const float Climb = 1.2f;
        public static readonly int[] Targets = { 110, 125, 150, 200, 300, 500, 1000, 2500, 5000, 10000, 50000, 100000 };
        public int Target = 3, Result = 100;
        public readonly int[] Past = Enumerable.Repeat(-1, 8).ToArray();

        public override int Return => 9900;

        protected override void Begin(int a)
        {
            Result = Math.Max(100, Fair(TopRate * 10));
            Note = "Climbing";
            Pay(Result >= Targets[Target] ? Targets[Target] : 0, Climb);
        }

        protected override void Settle()
        {
            base.Settle();
            Remember(Past, Result);
        }

        protected override bool Choose(int kind, int a)
        {
            if (kind != Set || Phase != Ready || a < 0 || a >= Targets.Length)
                return false;
            Target = a;
            Won = -1;
            return true;
        }

        protected override void Share(TablePack pack)
        {
            pack.Number(ref Target, 0, Targets.Length - 1);
            pack.Number(ref Result, 100, TopRate * 10);
            pack.Numbers(Past, -1, TopRate * 10);
        }
    }

    public sealed class CoinRules : DigitalRules
    {
        public const float Flip = 1.4f;
        public const int Longest = 10;
        public int Side, Face, Streak;

        public override bool CanStop => Phase == Live && Streak > 0;
        public static int Worth(int streak) => 98 << streak;

        protected override void SetUp() => Streak = 0;
        protected override bool Fits(int a) => a == 0 || a == 1;

        protected override void Begin(int a)
        {
            Streak = 0;
            Throw(a);
        }

        private void Throw(int side)
        {
            Side = side;
            Face = Luck.Next(2);
            Phase = Moving;
            Pause = Flip;
            Note = side == 0 ? "Heads it is" : "Tails it is";
        }

        public override void Next()
        {
            Pause = 0f;
            if (Face != Side)
            {
                Streak = 0;
                Pay(0);
                return;
            }
            Streak++;
            Rate = Worth(Streak);
            Phase = Live;
            Note = $"{Streak} in a row, {Times(Rate)}";
            if (Streak == Longest)
                Pay(Rate);
        }

        protected override bool Choose(int kind, int a)
        {
            if (kind != Pick || Phase != Live || a < 0 || a > 1)
                return false;
            Move();
            Throw(a);
            return true;
        }

        protected override void Share(TablePack pack)
        {
            pack.Number(ref Side, 0, 1);
            pack.Number(ref Face, 0, 1);
            pack.Number(ref Streak, 0, Longest);
        }
    }
}
