/*
 * ii's Stupid Menu  Modules/Classes/Tables/TableBots.cs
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
using System.Diagnostics;
using System.Linq;

namespace iiMenu.Modules.Classes.Tables
{
    /// <summary>Picks moves for bots. Everything here only gets the view of one seat, so a bot knows what a player there would know.</summary>
    public static class TableBots
    {
        #region Battleship

        public static (int, int, int) Battleship(BattleshipRules game, int seat, Random luck)
        {
            if (game.Placing)
                return (5, 0, 0);
            int enemy = 1 - seat;
            int[] shots = game.Shots[enemy], score = new int[100];
            HashSet<int> done = new HashSet<int>(Enumerable.Range(enemy * 5, 5).Where(ship => game.Sunk[ship]).SelectMany(ship => BattleshipRules.Covered(ship, game.Cells[ship], game.Along[ship])));
            bool target = Enumerable.Range(0, 100).Any(cell => shots[cell] == 2 && !done.Contains(cell));

            // Every way the ships that are left could lie, and those through a hit count far more
            for (int ship = enemy * 5; ship < enemy * 5 + 5; ship++)
                for (int place = 0; !game.Sunk[ship] && place < 200; place++)
                {
                    int cell = place % 100, step = place < 100 ? 1 : 10, length = BattleshipRules.Lengths[ship % 5], hits = 0;
                    if ((step == 1 ? cell % 10 : cell / 10) + length > 10)
                        continue;
                    bool fits = true;
                    for (int i = 0; i < length && fits; i++)
                    {
                        fits = shots[cell + i * step] != 1 && !done.Contains(cell + i * step);
                        hits += shots[cell + i * step] == 2 ? 1 : 0;
                    }
                    for (int i = 0; fits && (hits > 0 || !target) && i < length; i++)
                        score[cell + i * step] += hits == 0 ? 1 : hits == 1 ? 10 : 100;
                }
            for (int cell = 0; cell < 100; cell++)
                if (shots[cell] != 0)
                    score[cell] = 0;
            int best = score.Max();
            int[] good = Enumerable.Range(0, 100).Where(cell => shots[cell] == 0 && score[cell] * 10 >= best * 7).ToArray();
            return (0, good[luck.Next(good.Length)], 0);
        }

        #endregion

        #region Monopoly

        private static IEnumerable<int> Group(int square) => Enumerable.Range(0, 40).Where(other => other != square && MonopolyRules.Squares[other].group == MonopolyRules.Squares[square].group);

        // Whether that seat owns every other square of the color
        private static bool Completes(MonopolyRules game, int square, int seat) => MonopolyRules.Squares[square].kind == MonopolyRules.Square.Street && Group(square).All(other => game.Owner[other] == seat);

        private static float Worth(MonopolyRules game, int square, int seat)
        {
            MonopolyRules.Deed deed = MonopolyRules.Squares[square];
            int others = Group(square).Count(other => game.Owner[other] == seat);
            float worth = deed.price * (deed.kind != MonopolyRules.Square.Street ? 1f + 0.35f * others : Completes(game, square, seat) ? 2.6f : others > 0 ? 1.3f : 1f);
            return game.Pledged[square] ? worth - MonopolyRules.Unpledge(square) : worth;
        }

        // What it hurts to hand someone the last square of a color
        private static float Danger(MonopolyRules game, int square, int to) => Completes(game, square, to) ? MonopolyRules.Squares[square].price * 0.8f : 0f;

        /// <summary>rested is false for squares nobody wants to hear about again yet, and null when this turn already had an offer.</summary>
        public static (int, int, int) Monopoly(MonopolyRules game, int seat, bool[] rested, Random luck)
        {
            int cash = game.Cash[seat];
            if (game.Want >= 0)
            {
                float gain = game.Money - Worth(game, game.Want, seat) - Danger(game, game.Want, game.Turn) + (game.Give >= 0 ? Worth(game, game.Give, seat) : 0f);
                return (gain > 0f && cash + game.Money >= 0 ? 12 : 13, 0, 0);
            }
            int[] own = Enumerable.Range(0, 40).Where(square => game.Owner[square] == seat).ToArray();
            if (game.Phase == MonopolyRules.Debt)
                return Raise(game, seat, own);

            int worst = Enumerable.Range(0, 40).Where(square => game.Owner[square] >= 0 && game.Owner[square] != seat).Select(square => game.Rent(square, 7)).DefaultIfEmpty(0).Max();
            int reserve = 60 + Math.Min(400, worst / 3), here = game.At[seat], price = MonopolyRules.Squares[here].price;
            if (game.Phase == MonopolyRules.Roll)
            {
                // Later on Jail is the safest place to be
                if (game.Jailed[seat] == 0 || worst > 200)
                    return (0, 0, 0);
                return (game.Passes[seat] > 0 ? 8 : cash >= 50 + reserve ? 7 : 0, 0, 0);
            }
            if (game.Phase == MonopolyRules.Buy)
            {
                bool matters = Enumerable.Range(0, game.Seats).Any(one => Completes(game, here, one));
                return (cash >= price + (matters ? 0 : reserve / 2) ? 1 : 2, 0, 0);
            }

            int build = own.Where(square => game.CanBuild(square, seat) && cash - MonopolyRules.Squares[square].build >= reserve)
                .OrderByDescending(square => (float)(MonopolyRules.Squares[square].rent[game.Houses[square] + 1] - MonopolyRules.Squares[square].rent[game.Houses[square]]) / MonopolyRules.Squares[square].build).DefaultIfEmpty(-1).First();
            if (build >= 0)
                return (4, build, 0);
            int back = own.Where(square => game.Pledged[square] && cash - MonopolyRules.Unpledge(square) >= reserve * 2).OrderByDescending(square => game.Whole(square, seat)).DefaultIfEmpty(-1).First();
            if (back >= 0)
                return (6, back, 0);
            if (rested != null && luck.Next(2) == 0)
            {
                (int want, int money) = Offer(game, seat, own, rested, cash - reserve);
                if (want >= 0)
                    return (11, want, money);
            }
            return (game.Again ? 0 : 3, 0, 0);
        }

        private static (int, int, int) Raise(MonopolyRules game, int seat, int[] own)
        {
            if (game.Cash[seat] >= game.Owed)
                return (9, 0, 0);
            if (game.Cash[seat] + own.Sum(square => game.Houses[square] * MonopolyRules.Squares[square].build / 2 + (game.Pledged[square] ? 0 : MonopolyRules.Squares[square].price / 2)) < game.Owed)
                return (10, 0, 0);
            int[] pledge = own.Where(square => !game.Pledged[square] && game.CanPledge(square, seat)).OrderBy(square => Worth(game, square, seat)).ToArray();
            int spare = pledge.Where(square => MonopolyRules.Squares[square].kind != MonopolyRules.Square.Street || !game.Whole(square, seat)).DefaultIfEmpty(-1).First();
            if (spare >= 0)
                return (6, spare, 0);
            int sell = own.Where(square => game.CanSell(square, seat)).OrderBy(square => MonopolyRules.Squares[square].price).DefaultIfEmpty(-1).First();
            return sell >= 0 ? (5, sell, 0) : pledge.Length > 0 ? (6, pledge[0], 0) : (10, 0, 0);
        }

        // Asks for the last square of a color, for money or for one of its own that the other can use more
        private static (int, int) Offer(MonopolyRules game, int seat, int[] own, bool[] rested, int most)
        {
            float best = 0f;
            (int, int) offer = (-1, 0);
            for (int want = 0; want < 40; want++)
            {
                int owner = game.Owner[want];
                if (owner < 0 || owner == seat || !rested[want] || !game.CanTrade(want) || !Completes(game, want, seat))
                    continue;
                float need = Worth(game, want, owner) + Danger(game, want, seat), gain = Worth(game, want, seat);
                foreach (int give in own.Where(square => game.CanTrade(square) && MonopolyRules.Squares[square].group != MonopolyRules.Squares[want].group).Prepend(-1))
                {
                    int money = Math.Max(0, (int)Math.Ceiling((need - (give < 0 ? 0f : Worth(game, give, owner))) / 10f + 1f) * 10);
                    float left = gain - money - (give < 0 ? 0f : Worth(game, give, seat) + Danger(game, give, owner));
                    if (money > most || left <= best)
                        continue;
                    best = left;
                    offer = (want + (give + 1 << 6), money);
                }
            }
            return offer;
        }

        #endregion

        #region Cards

        public static (int, int, int) Uno(UnoRules game, int seat, Random luck)
        {
            List<int> hand = game.Hand[seat];
            int color = Enumerable.Range(0, 4).OrderByDescending(one => hand.Count(card => card < 52 && card / 13 == one) * 4 + luck.Next(4)).First();
            if (game.Choosing)
                return (3, color, 0);
            if (Enumerable.Range(0, game.Seats).Any(one => one != seat && game.In[one] && game.Hand[one].Count == 1 && !game.Called[one]) && luck.Next(2) == 0)
                return (5, 0, 0);
            int[] fits = Enumerable.Range(0, hand.Count).Where(i => game.Fits(hand[i])).ToArray();
            if (fits.Length == 0)
                return (game.Drew ? 2 : 1, 0, 0);
            if (hand.Count == 2 && !game.Called[seat] && luck.Next(100) < 85)
                return (4, 0, 0);

            int next = seat;
            do
                next = (next + game.Way + game.Seats) % game.Seats;
            while (!game.In[next]);
            bool close = game.Hand[next].Count <= 2;
            float Score(int card)
            {
                float score = (float)luck.NextDouble();
                if (card >= 52)
                    return score + (close ? card == 53 ? 30f : 3f : -10f);
                int value = card % 13;
                return score + hand.Count(other => other < 52 && other / 13 == card / 13) * 2f + (value >= 10 ? close ? 20f : 3f : value * 0.2f);
            }
            return (0, fits.OrderByDescending(i => Score(hand[i])).First(), color);
        }

        public static (int, int, int) Blackjack(BlackjackRules game, int seat, Random luck)
        {
            List<int> hand = game.Hand[seat];
            int chips = game.Chips[seat];
            if (game.Phase == 0)
                return (0, Math.Min(chips, Math.Max(1, Math.Min(10, chips / 100 + luck.Next(-1, 3))) * BlackjackRules.Smallest), 0);
            int points = PlayingCards.Points(hand), house = PlayingCards.Points(new List<int> { game.Dealer[0] });
            // With an ace that still counts as 11, one more ten changes nothing
            bool soft = hand.Any(card => card % 13 == 12) && PlayingCards.Points(new List<int>(hand) { 8 }) == points, twice = hand.Count == 2 && chips >= game.Bet[seat], weak = house >= 4 && house <= 6;
            if (twice && (soft ? points >= 13 && points <= 18 && weak : points == 11 && house < 11 || points == 10 && house < 10 || points == 9 && house >= 3 && house <= 6))
                return (3, 0, 0);
            bool stand = soft ? points >= 19 || points == 18 && house < 9 : points >= 17 || points >= 13 && house <= 6 || points == 12 && weak;
            return (stand ? 2 : 1, 0, 0);
        }

        /// <summary>How often this hand wins against that many others who hold anything.</summary>
        private static float Chance(List<int> hand, List<int> board, int others, Random luck)
        {
            const int tries = 200;
            int[] rest = Enumerable.Range(0, 52).Where(card => !hand.Contains(card) && !board.Contains(card)).ToArray();
            List<int> cards = new List<int>(7);
            float won = 0f;
            for (int i = 0; i < tries; i++)
            {
                int used = 0, open = 5 - board.Count, best = 0, same = 1;
                for (; used < open + others * 2; used++)
                {
                    int other = luck.Next(used, rest.Length);
                    (rest[used], rest[other]) = (rest[other], rest[used]);
                }
                for (int player = 0; player <= others; player++)
                {
                    cards.Clear();
                    cards.AddRange(board);
                    for (int card = 0; card < open; card++)
                        cards.Add(rest[card]);
                    if (player == 0)
                        cards.AddRange(hand);
                    else
                    {
                        cards.Add(rest[open + player * 2 - 2]);
                        cards.Add(rest[open + player * 2 - 1]);
                    }
                    int value = PlayingCards.Best(cards);
                    if (player == 0)
                        best = value;
                    else if (value > best)
                    {
                        same = 0;
                        break;
                    }
                    else if (value == best)
                        same++;
                }
                won += same > 0 ? 1f / same : 0f;
            }
            return won / tries;
        }

        public static (int, int, int) Poker(PokerRules game, int seat, Random luck)
        {
            int others = Enumerable.Range(0, game.Seats).Count(one => one != seat && game.In[one] && !game.Folded[one] && game.Hand[one].Count > 0);
            int all = game.Bet[seat] + game.Chips[seat], call = Math.Min(game.High - game.Bet[seat], game.Chips[seat]);
            float chance = Chance(game.Hand[seat], game.Board, others, luck), fair = 1f / (others + 1), nerve = (float)luck.NextDouble();
            // Someone who puts in a lot rarely holds just anything
            float wary = chance - 0.15f * Math.Min(1f, call / (float)Math.Max(1, game.Pot)), odds = call / (float)(game.Pot + call);
            bool heavy = call * 3 > all;

            bool strong = wary > fair + (1f - fair) * (call > 0 ? 0.4f : 0.25f) && nerve < 0.75f, bluff = nerve > 0.95f && others < 3 && call <= PokerRules.Big;
            if ((strong || bluff) && game.CanRaise(seat))
            {
                int bet = Math.Max(game.High + game.Raise, game.High + (int)(game.Pot * (0.4f + luck.NextDouble() * 0.4f)) / 10 * 10);
                if (bet * 10 < all * 6)
                    return (2, bet, 0);
                if (chance > 0.75f)
                    return (2, all, 0);
            }
            return (call == 0 || wary > odds + (heavy ? 0.08f : 0f) || call <= PokerRules.Small && nerve < 0.8f ? 1 : 0, 0, 0);
        }

        /// <summary>heard is what everyone could hear so far, see FishRules.Heard.</summary>
        public static (int, int, int) Fish(FishRules game, int seat, int[] heard, Random luck)
        {
            int unknown = game.Left + Enumerable.Range(0, game.Seats).Where(one => one != seat).Sum(one => game.Hand[one].Count);
            float best = -1f;
            (int, int, int) ask = (0, 0, 0);
            foreach (IGrouping<int, int> rank in game.Hand[seat].GroupBy(card => card % 13))
                for (int other = 0; other < game.Seats; other++)
                {
                    if (other == seat || !game.In[other] || game.Hand[other].Count == 0)
                        continue;
                    int known = heard[other * 13 + rank.Key];
                    // Nobody remembers everything
                    if (luck.Next(100) < 15)
                        known = 0;
                    int could = known < 0 ? Math.Min(-1 - known, game.Hand[other].Count) : game.Hand[other].Count;
                    float chance = known > 0 ? 1f : 1f - (float)Math.Pow(1f - could / (float)unknown, 4 - rank.Count());
                    float score = chance * (1f + rank.Count() * 0.2f) + (float)luck.NextDouble() * 0.15f;
                    if (score <= best)
                        continue;
                    best = score;
                    ask = (0, rank.Key, other);
                }
            return ask;
        }

        #endregion
    }

    /// <summary>Looks a few moves ahead on its own copy of a board. Never touches the game itself, so it can run on any thread.</summary>
    public abstract class BoardSearch
    {
        private const int Deepest = 30, Longest = 500;
        protected const int Won = 1000000;
        /// <summary>The board after that many moves, then whatever else the game has to remember.</summary>
        protected readonly sbyte[][] boards = new sbyte[Deepest + 1][];
        /// <summary>The move in the lower 16 bits, above them how early to look at it.</summary>
        protected readonly int[][] moves = new int[Deepest + 1][];
        protected int depth, noise;
        private readonly int side;
        private readonly Random luck;
        private readonly string[] seen;
        private readonly Stopwatch clock = new Stopwatch();
        private bool late;
        private int nodes;

        /// <summary>The squares from a square to the edge, in 8 directions. The first 4 are straight.</summary>
        protected static readonly int[][] rays = MakeRays();

        private static int[][] MakeRays()
        {
            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 }, dy = { 0, 0, 1, -1, 1, -1, 1, -1 };
            int[][] made = new int[512][];
            for (int i = 0; i < 512; i++)
            {
                List<int> ray = new List<int>();
                for (int x = i / 8 % 8 + dx[i % 8], y = i / 64 + dy[i % 8]; x >= 0 && x < 8 && y >= 0 && y < 8; x += dx[i % 8], y += dy[i % 8])
                    ray.Add(y * 8 + x);
                made[i] = ray.ToArray();
            }
            return made;
        }

        protected BoardSearch(int[] board, int extra, int side, Random luck, string[] seen)
        {
            this.side = side;
            this.luck = luck;
            this.seen = seen;
            for (int i = 0; i <= Deepest; i++)
            {
                boards[i] = new sbyte[board.Length + extra];
                moves[i] = new int[256];
            }
            for (int i = 0; i < board.Length; i++)
                boards[0][i] = (sbyte)board[i];
        }

        protected abstract int Find(int ply, int side, bool loud);
        /// <summary>Plays onto the next board. Gives whose turn it is then, or -1 when it was not allowed.</summary>
        protected abstract int Play(int ply, int side, int move);
        protected abstract int Value(int ply, int side);
        /// <summary>The value for a side that can't move.</summary>
        protected abstract int Stuck(int ply, int side);
        protected abstract (int, int, int) Act(int move);
        protected virtual string Key(int ply, int side) => "";
        /// <summary>Loud moves have to be played.</summary>
        protected virtual bool Forced => false;

        protected sbyte[] Copy(int ply)
        {
            Buffer.BlockCopy(boards[ply], 0, boards[ply + 1], 0, boards[ply].Length);
            return boards[ply + 1];
        }

        public (int, int, int) Best()
        {
            clock.Start();
            List<(int move, int extra, int times)> roots = new List<(int, int, int)>();
            for (int i = 0, count = Find(0, side, false); i < count; i++)
            {
                int move = moves[0][i] & 65535, next = Play(0, side, move);
                if (next < 0)
                    continue;
                string key = seen.Length > 1 ? Key(1, next) : null;
                roots.Add((move, luck.Next(noise + 1), key == null ? 0 : seen.Count(one => one == key)));
            }
            int best = 0;
            for (int deep = 1; deep <= depth && roots.Count > 1; deep++)
            {
                int alpha = -Won * 2;
                for (int i = 0; i < roots.Count; i++)
                {
                    (int move, int extra, int times) = roots[i];
                    int next = Play(0, side, move);
                    int value = times > 1 ? 0 : next == side ? Search(1, side, deep - 1, alpha - extra, Won * 2) : -Search(1, next, deep - 1, -Won * 2, extra - alpha);
                    if (late)
                        break;
                    if (Math.Abs(value) < Won / 2)
                        value += extra - (times == 1 && value > 0 ? value / 4 : 0);
                    if (value <= alpha)
                        continue;
                    alpha = value;
                    best = i;
                }
                (roots[0], roots[best]) = (roots[best], roots[0]);
                best = 0;
                if (late || Math.Abs(alpha) > Won / 2)
                    break;
            }
            return Act(roots[0].move);
        }

        private int Search(int ply, int side, int depth, int alpha, int beta)
        {
            if ((++nodes & 511) == 0 && clock.ElapsedMilliseconds > Longest)
                late = true;
            if (late)
                return 0;
            if (ply == Deepest)
                return Value(ply, side);
            bool loud = depth <= 0, any = false;
            int count = Find(ply, side, loud), best = -Won * 2;
            if (loud && (count == 0 || !Forced))
            {
                best = Value(ply, side);
                if (count == 0 || best >= beta)
                    return best;
                alpha = Math.Max(alpha, best);
            }
            int[] list = moves[ply];
            for (int i = 0; i < count; i++)
            {
                int first = i;
                for (int other = i + 1; other < count; other++)
                    if (list[other] > list[first])
                        first = other;
                (list[i], list[first]) = (list[first], list[i]);
                int next = Play(ply, side, list[i] & 65535);
                if (next < 0)
                    continue;
                any = true;
                int value = next == side ? Search(ply + 1, side, depth - 1, alpha, beta) : -Search(ply + 1, next, depth - 1, -beta, -alpha);
                best = Math.Max(best, value);
                alpha = Math.Max(alpha, best);
                if (alpha >= beta)
                    break;
            }
            return any || loud ? best : Stuck(ply, side);
        }
    }

    public sealed class ChessSearch : BoardSearch
    {
        // After the board come the castling rights, the en passant square and where both kings are
        private const int Castle = 64, Passing = 65, King = 66;
        private static readonly int[] worth = { 0, 100, 320, 330, 500, 900, 0 };
        private static readonly int[][] knights = Enumerable.Range(0, 64).Select(from => Enumerable.Range(0, 64).Where(to => Math.Abs(from % 8 - to % 8) * Math.Abs(from / 8 - to / 8) == 2).ToArray()).ToArray();
        private static readonly int[] middle = Table(false), late = Table(true);

        // piece * 64 + square, good squares for each piece early and late in a game
        private static int[] Table(bool end)
        {
            int[] table = new int[13 * 64];
            for (int piece = 1; piece < 13; piece++)
                for (int square = 0; square < 64; square++)
                {
                    int kind = (piece - 1) % 6 + 1, x = square % 8, y = piece < 7 ? square / 8 : 7 - square / 8;
                    int center = 6 - (int)(Math.Abs(x - 3.5f) + Math.Abs(y - 3.5f)), files = 3 - (int)Math.Abs(x - 3.5f), good = 0;
                    if (kind == 1)
                        good = end ? y * y * 3 : x > 1 && x < 6 ? y * (files + 1) * 2 : y * 2 - (y > 1 ? 4 : 0);
                    if (kind == 2)
                        good = center * 6 - 15 - (y == 0 ? 10 : 0);
                    if (kind == 3)
                        good = center * 3 - (y == 0 ? 12 : 0);
                    if (kind == 4)
                        good = (y == 6 ? 20 : 0) + files * 2;
                    if (kind == 5)
                        good = center * (end ? 4 : 1);
                    if (kind == 6)
                        good = end ? center * 8 : y > 0 ? -20 - y * 15 : x == 6 || x == 2 ? 30 : x == 3 || x == 4 ? 0 : 10;
                    table[piece * 64 + square] = worth[kind] + good;
                }
            return table;
        }

        public ChessSearch(int[] board, int side, int castle, int passing, Random luck, string[] seen) : base(board, 4, side, luck, seen)
        {
            boards[0][Castle] = (sbyte)castle;
            boards[0][Passing] = (sbyte)passing;
            for (int one = 0; one < 2; one++)
                boards[0][King + one] = (sbyte)Array.IndexOf(board, one * 6 + 6);
            depth = board.Count(piece => piece != 0) <= 8 ? 5 : 3;
            noise = 20;
        }

        private static bool Attacked(sbyte[] board, int square, int by)
        {
            int first = by * 6, x = square % 8, behind = square + (by == 0 ? -8 : 8);
            if (behind >= 0 && behind < 64 && (x > 0 && board[behind - 1] == first + 1 || x < 7 && board[behind + 1] == first + 1))
                return true;
            foreach (int from in knights[square])
                if (board[from] == first + 2)
                    return true;
            for (int way = 0; way < 8; way++)
            {
                int[] ray = rays[square * 8 + way];
                for (int i = 0; i < ray.Length; i++)
                {
                    int piece = board[ray[i]];
                    if (piece == 0)
                        continue;
                    if (piece == first + 5 || piece == first + (way < 4 ? 4 : 3) || i == 0 && piece == first + 6)
                        return true;
                    break;
                }
            }
            return false;
        }

        protected override int Find(int ply, int side, bool loud)
        {
            sbyte[] board = boards[ply];
            int[] list = moves[ply];
            int count = 0;
            void Add(int from, int to, int bonus)
            {
                int taken = board[to] == 0 ? 0 : worth[(board[to] - 1) % 6 + 1] + 50 - ((board[from] - 1) % 6);
                list[count++] = from | to << 6 | Math.Max(1, taken + bonus) << 16;
            }
            for (int from = 0; from < 64; from++)
            {
                int piece = board[from] - side * 6;
                if (piece < 1 || piece > 6)
                    continue;
                if (piece == 1)
                {
                    int ahead = side == 0 ? 8 : -8, to = from + ahead, last = to < 8 || to > 55 ? 900 : 0;
                    if (board[to] == 0 && (!loud || last > 0))
                    {
                        Add(from, to, last);
                        if (from / 8 == (side == 0 ? 1 : 6) && board[to + ahead] == 0)
                            Add(from, to + ahead, 2);
                    }
                    for (int across = -1; across < 2; across += 2)
                        if (from % 8 + across >= 0 && from % 8 + across < 8 && (board[to + across] != 0 ? (board[to + across] - 1) / 6 != side : to + across == board[Passing]))
                            Add(from, to + across, last + 60);
                    continue;
                }
                if (piece == 2)
                {
                    foreach (int to in knights[from])
                        if (board[to] == 0 ? !loud : (board[to] - 1) / 6 != side)
                            Add(from, to, 3);
                    continue;
                }
                for (int way = piece == 3 ? 4 : 0; way < (piece == 4 ? 4 : 8); way++)
                    foreach (int to in rays[from * 8 + way])
                    {
                        if (board[to] == 0 ? !loud : (board[to] - 1) / 6 != side)
                            Add(from, to, 2);
                        if (board[to] != 0 || piece == 6)
                            break;
                    }
                if (piece != 6 || loud || from != side * 56 + 4 || (board[Castle] >> side * 2 & 3) == 0 || Attacked(board, from, 1 - side))
                    continue;
                if ((board[Castle] >> side * 2 & 1) != 0 && board[from + 1] == 0 && board[from + 2] == 0 && !Attacked(board, from + 1, 1 - side))
                    Add(from, from + 2, 10);
                if ((board[Castle] >> side * 2 & 2) != 0 && board[from - 1] == 0 && board[from - 2] == 0 && board[from - 3] == 0 && !Attacked(board, from - 1, 1 - side))
                    Add(from, from - 2, 10);
            }
            return count;
        }

        private static int Rights(int square) => square == 4 ? 12 : square == 60 ? 3 : square == 7 ? 14 : square == 0 ? 13 : square == 63 ? 11 : square == 56 ? 7 : 15;

        protected override int Play(int ply, int side, int move)
        {
            sbyte[] board = Copy(ply);
            int from = move & 63, to = move >> 6 & 63, piece = board[from], kind = piece - side * 6;
            if (kind == 1 && to == board[Passing])
                board[to + (side == 0 ? -8 : 8)] = 0;
            board[Passing] = (sbyte)(kind == 1 && Math.Abs(to - from) == 16 ? (from + to) / 2 : -1);
            board[from] = 0;
            board[to] = (sbyte)(kind == 1 && (to < 8 || to > 55) ? side * 6 + 5 : piece);
            if (kind == 6)
            {
                board[King + side] = (sbyte)to;
                if (Math.Abs(to - from) == 2)
                {
                    int corner = to > from ? from + 3 : from - 4;
                    board[(from + to) / 2] = board[corner];
                    board[corner] = 0;
                }
            }
            board[Castle] &= (sbyte)(Rights(from) & Rights(to));
            return Attacked(board, board[King + side], 1 - side) ? -1 : 1 - side;
        }

        protected override int Value(int ply, int side)
        {
            sbyte[] board = boards[ply];
            int early = 0, end = 0, big = 0, other = 0;
            for (int square = 0; square < 64; square++)
            {
                int piece = board[square];
                if (piece == 0)
                    continue;
                bool own = (piece - 1) / 6 == side;
                early += own ? middle[piece * 64 + square] : -middle[piece * 64 + square];
                end += own ? late[piece * 64 + square] : -late[piece * 64 + square];
                big += piece % 6 == 1 ? 0 : worth[(piece - 1) % 6 + 1];
                other += own ? 1 : 0;
            }
            int total = 0;
            for (int square = 0; square < 64; square++)
                total += board[square] != 0 ? 1 : 0;
            // Chases a lonely king to the edge, or it would never be mate
            if (other == 1)
                end -= Corner(board[King + side], board[King + 1 - side]);
            else if (total - other == 1)
                end += Corner(board[King + 1 - side], board[King + side]);
            int part = Math.Min(big, 6000);
            return (early * part + end * (6000 - part)) / 6000;
        }

        private static int Corner(int lonely, int hunter)
        {
            int x = lonely % 8, y = lonely / 8;
            return (Math.Max(3 - x, x - 4) + Math.Max(3 - y, y - 4)) * 20 + (14 - Math.Abs(x - hunter % 8) - Math.Abs(y - hunter / 8)) * 10;
        }

        protected override int Stuck(int ply, int side) => Attacked(boards[ply], boards[ply][King + side], 1 - side) ? ply - Won : 0;
        protected override (int, int, int) Act(int move) => (0, move & 63 | 5 << 6, move >> 6 & 63);

        // The same text as in ChessRules
        protected override string Key(int ply, int side)
        {
            sbyte[] board = boards[ply];
            int passing = board[Passing], pawn = passing + (side == 0 ? -8 : 8);
            if (passing >= 0 && !(passing % 8 > 0 && board[pawn - 1] == side * 6 + 1) && !(passing % 8 < 7 && board[pawn + 1] == side * 6 + 1))
                passing = -1;
            return string.Join(",", board.Take(64)) + side + board[Castle] + passing;
        }
    }

    public sealed class CheckersSearch : BoardSearch
    {
        // After the board comes the square of a piece that has to jump on
        private const int Chain = 64;

        public CheckersSearch(int[] board, int side, int chain, Random luck, string[] seen) : base(board, 1, side, luck, seen)
        {
            boards[0][Chain] = (sbyte)chain;
            depth = 6;
            noise = 8;
        }

        protected override bool Forced => true;

        // Directions 4 to 7 of the rays lead up, down, up and down
        private int Reach(sbyte[] board, int from, int side, bool take, int[] list, int count)
        {
            for (int way = 4; way < 8; way++)
            {
                if (board[from] % 2 != 0 && (way % 2 == 0) != (side == 0))
                    continue;
                int[] ray = rays[from * 8 + way];
                if (take ? ray.Length > 1 && board[ray[0]] != 0 && (board[ray[0]] - 1) / 2 != side && board[ray[1]] == 0 : ray.Length > 0 && board[ray[0]] == 0)
                    list[count++] = from | ray[take ? 1 : 0] << 6 | 1 << 16;
            }
            return count;
        }

        protected override int Find(int ply, int side, bool loud)
        {
            sbyte[] board = boards[ply];
            int count = 0;
            if (board[Chain] >= 0)
                return Reach(board, board[Chain], side, true, moves[ply], 0);
            for (int take = 1; take >= (loud ? 1 : 0) && count == 0; take--)
                for (int from = 0; from < 64; from++)
                    if (board[from] != 0 && (board[from] - 1) / 2 == side)
                        count = Reach(board, from, side, take == 1, moves[ply], count);
            return count;
        }

        protected override int Play(int ply, int side, int move)
        {
            sbyte[] board = Copy(ply);
            int from = move & 63, to = move >> 6 & 63;
            bool take = Math.Abs(from - to) > 9, crowned = board[from] % 2 != 0 && to / 8 == (side == 0 ? 7 : 0);
            board[to] = (sbyte)(board[from] + (crowned ? 1 : 0));
            board[from] = 0;
            if (take)
                board[(from + to) / 2] = 0;
            bool more = take && !crowned && Reach(board, to, side, true, moves[ply + 1], 0) > 0;
            board[Chain] = (sbyte)(more ? to : -1);
            return more ? side : 1 - side;
        }

        protected override int Value(int ply, int side)
        {
            sbyte[] board = boards[ply];
            int value = 0, count = 0;
            for (int square = 0; square < 64; square++)
            {
                int piece = board[square];
                if (piece == 0)
                    continue;
                int one = (piece - 1) / 2, y = one == 0 ? square / 8 : 7 - square / 8, center = 6 - (int)(Math.Abs(square % 8 - 3.5f) + Math.Abs(y - 3.5f));
                int worth = piece % 2 != 0 ? 100 + y * 3 + center + (y == 0 ? 8 : 0) : 160 + center * 3;
                value += one == side ? worth : -worth;
                count++;
            }
            // Whoever is ahead should trade
            return value + value * (24 - count) / 40;
        }

        protected override int Stuck(int ply, int side) => ply - Won;
        protected override (int, int, int) Act(int move) => (0, move & 63, move >> 6 & 63);
        // The same text as in CheckersRules
        protected override string Key(int ply, int side) => string.Join(",", boards[ply].Take(64)) + side;
    }

    public sealed class ConnectSearch : BoardSearch
    {
        // After the board comes the last disc
        private const int Last = 42;
        private static readonly int[][] lines = MakeLines();

        private static int[][] MakeLines()
        {
            int[] dx = { 1, 0, 1, 1 }, dy = { 0, 1, 1, -1 };
            return Enumerable.Range(0, 168).Where(i => i % 42 % 7 + dx[i / 42] * 3 < 7 && i % 42 / 7 + dy[i / 42] * 3 < 6 && i % 42 / 7 + dy[i / 42] * 3 >= 0)
                .Select(i => Enumerable.Range(0, 4).Select(far => i % 42 + far * (dx[i / 42] + dy[i / 42] * 7)).ToArray()).ToArray();
        }

        public ConnectSearch(int[] board, int side, int last, Random luck) : base(board, 1, side, luck, new string[0])
        {
            boards[0][Last] = (sbyte)last;
            depth = 6;
            noise = 5;
        }

        private static bool Four(sbyte[] board)
        {
            int last = board[Last];
            if (last < 0)
                return false;
            foreach (int[] line in lines)
                if (board[line[0]] == board[last] && board[line[1]] == board[last] && board[line[2]] == board[last] && board[line[3]] == board[last])
                    return true;
            return false;
        }

        protected override int Find(int ply, int side, bool loud)
        {
            int count = 0;
            if (!loud && !Four(boards[ply]))
                for (int column = 0; column < 7; column++)
                    if (boards[ply][35 + column] == 0)
                        moves[ply][count++] = column | 4 - Math.Abs(column - 3) << 16;
            return count;
        }

        protected override int Play(int ply, int side, int move)
        {
            sbyte[] board = Copy(ply);
            int cell = move;
            while (board[cell] != 0)
                cell += 7;
            board[cell] = (sbyte)(side + 1);
            board[Last] = (sbyte)cell;
            return 1 - side;
        }

        protected override int Value(int ply, int side)
        {
            sbyte[] board = boards[ply];
            if (Four(board))
                return ply - Won;
            int value = 0;
            foreach (int[] line in lines)
            {
                int own = 0, other = 0;
                foreach (int cell in line)
                {
                    own += board[cell] == side + 1 ? 1 : 0;
                    other += board[cell] == 2 - side ? 1 : 0;
                }
                if (own == 0 || other == 0)
                    value += own * own * own - other * other * other;
            }
            return value;
        }

        protected override int Stuck(int ply, int side) => Four(boards[ply]) ? ply - Won : 0;
        protected override (int, int, int) Act(int move) => (0, move, 0);
    }

    public sealed class ReversiSearch : BoardSearch
    {
        public ReversiSearch(int[] board, int side, Random luck) : base(board, 0, side, luck, new string[0])
        {
            int free = board.Count(piece => piece == 0);
            depth = free <= 8 ? free : 4;
            noise = 6;
        }

        private static bool Flips(sbyte[] board, int square, int way, int side)
        {
            int[] ray = rays[square * 8 + way];
            for (int i = 0; i < ray.Length; i++)
                if (board[ray[i]] != 2 - side)
                    return i > 0 && board[ray[i]] == side + 1;
            return false;
        }

        private static bool Can(sbyte[] board, int square, int side)
        {
            for (int way = 0; board[square] == 0 && way < 8; way++)
                if (Flips(board, square, way, side))
                    return true;
            return false;
        }

        private static int Count(sbyte[] board, int side)
        {
            int count = 0;
            for (int square = 0; square < 64; square++)
                count += Can(board, square, side) ? 1 : 0;
            return count;
        }

        // A corner is safe for good, and the squares next to a free one give it away
        private static int Spot(sbyte[] board, int square)
        {
            int x = square % 8, y = square / 8, cornerX = x < 4 ? 0 : 7, cornerY = y < 4 ? 0 : 7, dx = Math.Abs(x - cornerX), dy = Math.Abs(y - cornerY);
            if (dx + dy == 0)
                return 100;
            if (dx < 2 && dy < 2)
                return board[cornerY * 8 + cornerX] != 0 ? 5 : dx + dy == 2 ? -40 : -15;
            return dx == 0 || dy == 0 ? 6 : 0;
        }

        protected override int Find(int ply, int side, bool loud)
        {
            sbyte[] board = boards[ply];
            int count = 0;
            for (int square = 0; !loud && square < 64; square++)
                if (Can(board, square, side))
                    moves[ply][count++] = square | 100 + Spot(board, square) << 16;
            return count;
        }

        protected override int Play(int ply, int side, int move)
        {
            sbyte[] board = Copy(ply);
            for (int way = 0; way < 8; way++)
                if (Flips(boards[ply], move, way, side))
                    foreach (int square in rays[move * 8 + way])
                    {
                        if (board[square] == side + 1)
                            break;
                        board[square] = (sbyte)(side + 1);
                    }
            board[move] = (sbyte)(side + 1);
            return Any(board, 1 - side) || !Any(board, side) ? 1 - side : side;
        }

        private static bool Any(sbyte[] board, int side)
        {
            for (int square = 0; square < 64; square++)
                if (Can(board, square, side))
                    return true;
            return false;
        }

        protected override int Value(int ply, int side)
        {
            sbyte[] board = boards[ply];
            int own = Count(board, side), other = Count(board, 1 - side), value = (own - other) * 5;
            if (own + other == 0)
                return Stuck(ply, side);
            for (int square = 0; square < 64; square++)
                if (board[square] != 0)
                    value += board[square] == side + 1 ? Spot(board, square) : -Spot(board, square);
            return value;
        }

        protected override int Stuck(int ply, int side)
        {
            int lead = 0;
            for (int square = 0; square < 64; square++)
                lead += boards[ply][square] == side + 1 ? 1 : boards[ply][square] == 0 ? 0 : -1;
            return lead * 1000;
        }

        protected override (int, int, int) Act(int move) => (0, move, 0);
    }
}
