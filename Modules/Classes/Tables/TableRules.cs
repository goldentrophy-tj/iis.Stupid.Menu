/*
 * ii's Stupid Menu  Modules/Classes/Tables/TableRules.cs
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
using System.Threading.Tasks;

namespace iiMenu.Modules.Classes.Tables
{
    /// <summary>Reads or writes a game with the same code, so both sides always agree on the order.</summary>
    public sealed class TablePack
    {
        public const int Hidden = 255;
        private readonly BinaryWriter writer;
        private readonly BinaryReader reader;

        public TablePack(BinaryWriter writer) => this.writer = writer;
        public TablePack(BinaryReader reader) => this.reader = reader;
        public bool Reading => reader != null;

        public void Number(ref int value, int least, int most)
        {
            bool small = least >= -1 && most <= 254;
            if (writer != null)
            {
                if (small)
                    writer.Write((byte)(value + 1));
                else
                    writer.Write(value);
                return;
            }
            int read = small ? reader.ReadByte() - 1 : reader.ReadInt32();
            if (read < least || read > most)
                throw new InvalidDataException("Bad number in a table packet");
            value = read;
        }

        public void Flag(ref bool value)
        {
            if (writer != null)
                writer.Write(value);
            else
                value = reader.ReadBoolean();
        }

        public void Numbers(int[] values, int least, int most)
        {
            for (int i = 0; i < values.Length; i++)
                Number(ref values[i], least, most);
        }

        public void Flags(bool[] values)
        {
            for (int i = 0; i < values.Length; i++)
                Flag(ref values[i]);
        }

        public void Card(ref int card, bool visible, int kinds)
        {
            if (writer != null)
            {
                writer.Write((byte)(visible ? card : Hidden));
                return;
            }
            card = reader.ReadByte();
            if (card >= kinds && card != Hidden)
                throw new InvalidDataException("Bad card in a table packet");
        }

        public void Cards(List<int> cards, bool visible, int kinds)
        {
            int count = cards.Count;
            Number(ref count, 0, 200);
            if (reader != null)
            {
                cards.Clear();
                for (int i = 0; i < count; i++)
                    cards.Add(0);
            }
            for (int i = 0; i < count; i++)
            {
                int card = cards[i];
                Card(ref card, visible, kinds);
                cards[i] = card;
            }
        }

        public void Text(ref string text)
        {
            if (writer != null)
                writer.Write(text ?? "");
            else
            {
                text = reader.ReadString().Replace("<", "").Replace(">", "");
                if (text.Length > 200)
                    text = text.Substring(0, 200);
            }
        }
    }

    /// <summary>The rules of one game. Only the owner of the table runs them, everyone else gets what they are allowed to see.</summary>
    public abstract class TableRules
    {
        public const int MostSeats = 6;
        private static readonly Func<TableRules>[] all =
        {
            () => new ChessRules(), () => new CheckersRules(), () => new ConnectRules(), () => new ReversiRules(), () => new BattleshipRules(), () => new MonopolyRules(),
            () => new UnoRules(), () => new BlackjackRules(), () => new PokerRules(), () => new FishRules(), () => new DeckRules(),
            () => new RouletteRules(), () => new CrapsRules(), () => new BaccaratRules(), () => new SicBoRules(), () => new ThreeCardRules(), () => new WarRules(), () => new BigSixRules(),
            () => new SlotsRules(), () => new CrashRules(), () => new MinesRules(), () => new PlinkoRules(), () => new DiceRules(), () => new HiLoRules(), () => new KenoRules(), () => new VideoPokerRules(), () => new LimboRules(), () => new CoinRules(),
            () => new TowerRules(), () => new ArmyRules()
        };
        public static readonly string[] Names = { "Chess", "Checkers", "Connect Four", "Reversi", "Battleship", "Monopoly", "Uno", "Blackjack", "Texas Hold'em", "Go Fish", "Deck of Cards", "Roulette", "Craps", "Baccarat", "Sic Bo", "Three Card Poker", "Casino War", "Big Six",
            "Slots", "Crash", "Mines", "Plinko", "Dice", "Hi-Lo", "Keno", "Video Poker", "Limbo", "Coin Flip",
            "Block Tower", "Tiny Armies" };

        public static TableRules Make(int kind) => kind >= 0 && kind < all.Length ? all[kind]() : null;

        public abstract int Seats { get; }
        public virtual int Least => 2;
        /// <summary>Nothing is hidden, so one person can move for an empty seat too.</summary>
        public virtual bool Open => false;

        public readonly bool[] In = new bool[MostSeats];
        public int Turn = -1;
        public bool Over;
        /// <summary>{0} to {5} stand for the names of the players.</summary>
        public string Note = "";
        /// <summary>Seconds until Next is called.</summary>
        public float Pause;
        public Random Luck = new Random();

        public abstract void Start();
        public abstract bool Act(int seat, int kind, int a, int b);
        protected abstract void Sync(TablePack pack, int viewer);

        /// <summary>Plays something harmless for a seat nobody sits in.</summary>
        public virtual void Idle(int seat) { }
        /// <summary>Plays one sensible legal move for a bot in that seat.</summary>
        public virtual void Think(int seat) => Idle(seat);
        public virtual void Next() { }
        /// <summary>For games that run on their own clock. True when others have to hear about it.</summary>
        public virtual bool Tick(float delta) => false;
        /// <summary>Seats that have to do something now.</summary>
        public virtual bool Waiting(int seat) => !Over && seat == Turn;
        /// <summary>Whether bets are open, so that someone new can join.</summary>
        public virtual bool Betting => false;
        /// <summary>Lets someone in between rounds.</summary>
        public virtual void Welcome(int seat) { }

        public void Pack(TablePack pack, int viewer)
        {
            pack.Flags(In);
            pack.Number(ref Turn, -1, MostSeats - 1);
            pack.Flag(ref Over);
            pack.Text(ref Note);
            Sync(pack, viewer);
        }

        protected static string Who(int seat) => "{" + seat + "}";

        protected int After(int seat, Func<int, bool> fits, int way = 1)
        {
            for (int i = 1; i <= Seats; i++)
            {
                int next = ((seat + way * i) % Seats + Seats) % Seats;
                if (In[next] && fits(next))
                    return next;
            }
            return -1;
        }

        protected int First() => After(Seats - 1, seat => true);
        protected int Playing => In.Count(one => one);

        protected void Win(int seat, string how)
        {
            Over = true;
            Turn = -1;
            Note = $"{Who(seat)} wins{how}";
        }

        protected void Draw(string why)
        {
            Over = true;
            Turn = -1;
            Note = $"Draw{why}";
        }

        protected void Shuffle(List<int> cards)
        {
            for (int i = cards.Count - 1; i > 0; i--)
            {
                int other = Luck.Next(i + 1);
                (cards[i], cards[other]) = (cards[other], cards[i]);
            }
        }

        protected static List<int>[] Hands()
        {
            List<int>[] hands = new List<int>[MostSeats];
            for (int i = 0; i < hands.Length; i++)
                hands[i] = new List<int>();
            return hands;
        }

        protected static int Take(List<int> cards)
        {
            int card = cards[cards.Count - 1];
            cards.RemoveAt(cards.Count - 1);
            return card;
        }

        #region Bots

        private Task<(int kind, int a, int b)> search;
        private byte[] searched;

        /// <summary>A bot is still working out its move in the background. Think has to be called again until it is played.</summary>
        public virtual bool Thinking => search != null;

        private byte[] Copy(int viewer)
        {
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                Pack(new TablePack(writer), viewer);
                return stream.ToArray();
            }
        }

        /// <summary>Looks for a move on another thread, and plays it in a later Think if the game is still the same by then. pick gets the game like that seat sees it, so a bot can't look at anything else.</summary>
        protected void Search<T>(int seat, Func<T, Random, (int kind, int a, int b)> pick) where T : TableRules, new()
        {
            if (search != null && !search.IsCompleted)
                return;
            byte[] now = Copy(seat);
            if (search == null || !searched.SequenceEqual(now))
            {
                int seed = Luck.Next();
                searched = now;
                search = Task.Run(() =>
                {
                    T view = new T();
                    using (MemoryStream stream = new MemoryStream(now, false))
                    using (BinaryReader reader = new BinaryReader(stream))
                        view.Pack(new TablePack(reader), seat);
                    return pick(view, new Random(seed));
                });
                return;
            }
            Task<(int kind, int a, int b)> done = search;
            search = null;
            if (done.IsFaulted || !Act(seat, done.Result.kind, done.Result.a, done.Result.b))
                Idle(seat);
        }

        #endregion
    }

    /// <summary>Two players, one board, nothing hidden.</summary>
    public abstract class BoardRules : TableRules
    {
        public override int Seats => 2;
        public override int Least => 1;
        public override bool Open => true;
        public int From = -1, To = -1;

        public override void Start()
        {
            In[0] = In[1] = true;
            Turn = 0;
            Over = false;
            From = To = -1;
            SetUp();
        }

        protected abstract void SetUp();
        protected abstract bool Play(int seat, int a, int b);

        public override bool Act(int seat, int kind, int a, int b)
        {
            if (Over)
                return false;
            if (kind == 1)
            {
                Win(1 - seat, ", the other side gave up");
                return true;
            }
            return kind == 0 && seat == Turn && Play(seat, a, b);
        }

        // Only for a bot that has no better idea
        public override void Idle(int seat)
        {
            for (int i = 0, first = Luck.Next(4096); i < 4096; i++)
                if (Act(seat, 0, (first + i & 4095) >> 6, first + i & 63))
                    return;
        }
    }

    public sealed class ChessRules : BoardRules
    {
        // 1 to 6 are the white pawn, knight, bishop, rook, queen and king. 7 to 12 are the black ones.
        public readonly int[] Board = new int[64];
        private int castle, passing, quiet;
        private readonly List<string> seen = new List<string>();
        private static readonly int[] straight = { 1, 0, -1, 0, 0, 1, 0, -1 }, slanted = { 1, 1, 1, -1, -1, 1, -1, -1 }, jumps = { 1, 2, 2, 1, -1, 2, -2, 1, 1, -2, 2, -1, -1, -2, -2, -1 };

        public static int SideOf(int piece) => piece == 0 ? -1 : (piece - 1) / 6;

        protected override void SetUp()
        {
            int[] back = { 4, 2, 3, 5, 6, 3, 2, 4 };
            Array.Clear(Board, 0, 64);
            for (int i = 0; i < 8; i++)
            {
                Board[i] = back[i];
                Board[8 + i] = 1;
                Board[48 + i] = 7;
                Board[56 + i] = back[i] + 6;
            }
            castle = 15;
            passing = -1;
            quiet = 0;
            seen.Clear();
            seen.Add(Position);
            Note = "White to move";
        }

        protected override void Sync(TablePack pack, int viewer)
        {
            pack.Numbers(Board, 0, 12);
            pack.Number(ref castle, 0, 15);
            pack.Number(ref passing, -1, 63);
            pack.Number(ref From, -1, 63);
            pack.Number(ref To, -1, 63);
        }

        private bool Attacked(int square, int by)
        {
            int x = square % 8, y = square / 8;
            int At(int dx, int dy) => x + dx >= 0 && x + dx < 8 && y + dy >= 0 && y + dy < 8 ? Board[(y + dy) * 8 + x + dx] : 0;
            int first = by * 6, behind = by == 0 ? -1 : 1;
            if (At(-1, behind) == first + 1 || At(1, behind) == first + 1)
                return true;
            for (int i = 0; i < 16; i += 2)
                if (At(jumps[i], jumps[i + 1]) == first + 2)
                    return true;
            for (int i = 0; i < 8; i += 2)
            {
                if (At(straight[i], straight[i + 1]) == first + 6 || At(slanted[i], slanted[i + 1]) == first + 6)
                    return true;
                for (int kind = 0; kind < 2; kind++)
                {
                    int[] ways = kind == 0 ? straight : slanted;
                    for (int far = 1; far < 8; far++)
                    {
                        int piece = At(ways[i] * far, ways[i + 1] * far);
                        if (piece == 0)
                            continue;
                        if (piece == first + 5 || piece == first + (kind == 0 ? 4 : 3))
                            return true;
                        break;
                    }
                }
            }
            return false;
        }

        public override void Think(int seat)
        {
            string[] before = seen.ToArray();
            Search<ChessRules>(seat, (view, luck) => new ChessSearch(view.Board, seat, view.castle, view.passing, luck, before).Best());
        }

        private string Position => string.Join(",", Board) + Turn + castle + passing;

        public bool Check(int side) => Attacked(Array.IndexOf(Board, side * 6 + 6), 1 - side);

        public List<int> Moves(int from)
        {
            List<int> moves = new List<int>();
            int piece = Board[from], side = SideOf(piece), x = from % 8, y = from / 8;
            if (piece == 0)
                return moves;

            // True when a sliding piece can go on past it
            bool Try(int dx, int dy, bool take = true, bool empty = true)
            {
                int tx = x + dx, ty = y + dy;
                if (tx < 0 || tx > 7 || ty < 0 || ty > 7)
                    return false;
                int to = ty * 8 + tx, there = Board[to];
                bool enPassant = there == 0 && !empty && to == passing;
                if (there == 0 ? !empty && !enPassant : !take || SideOf(there) == side)
                    return false;
                if (Safe(from, to, side))
                    moves.Add(to);
                return there == 0;
            }

            int kind = (piece - 1) % 6 + 1;
            if (kind == 1)
            {
                int ahead = side == 0 ? 1 : -1;
                if (Board[from + ahead * 8] == 0)
                {
                    Try(0, ahead, false);
                    if (y == (side == 0 ? 1 : 6))
                        Try(0, ahead * 2, false);
                }
                Try(-1, ahead, true, false);
                Try(1, ahead, true, false);
            }
            if (kind == 2)
                for (int i = 0; i < 16; i += 2)
                    Try(jumps[i], jumps[i + 1]);
            if (kind == 3 || kind == 5)
                for (int i = 0; i < 8; i += 2)
                    for (int far = 1; Try(slanted[i] * far, slanted[i + 1] * far); far++) { }
            if (kind == 4 || kind == 5)
                for (int i = 0; i < 8; i += 2)
                    for (int far = 1; Try(straight[i] * far, straight[i + 1] * far); far++) { }
            if (kind != 6)
                return moves;

            for (int i = 0; i < 8; i += 2)
            {
                Try(straight[i], straight[i + 1]);
                Try(slanted[i], slanted[i + 1]);
            }
            int home = side * 56 + 4;
            if (from != home || Attacked(from, 1 - side))
                return moves;
            if ((castle & 1 << side * 2) != 0 && Board[home + 1] == 0 && Board[home + 2] == 0 && !Attacked(home + 1, 1 - side) && !Attacked(home + 2, 1 - side))
                moves.Add(home + 2);
            if ((castle & 2 << side * 2) != 0 && Board[home - 1] == 0 && Board[home - 2] == 0 && Board[home - 3] == 0 && !Attacked(home - 1, 1 - side) && !Attacked(home - 2, 1 - side))
                moves.Add(home - 2);
            return moves;
        }

        private bool Safe(int from, int to, int side)
        {
            int piece = Board[from], there = Board[to];
            int extra = (piece - 1) % 6 == 0 && to == passing ? to + (side == 0 ? -8 : 8) : -1, taken = extra >= 0 ? Board[extra] : 0;
            Board[from] = 0;
            Board[to] = piece;
            if (extra >= 0)
                Board[extra] = 0;
            bool safe = !Check(side);
            if (extra >= 0)
                Board[extra] = taken;
            Board[from] = piece;
            Board[to] = there;
            return safe;
        }

        /// <summary>Moves without asking if it is allowed. best is 2 to 5, what a pawn turns into.</summary>
        public void Push(int from, int to, int best)
        {
            int piece = Board[from], side = SideOf(piece), kind = (piece - 1) % 6 + 1;
            quiet = kind == 1 || Board[to] != 0 ? 0 : quiet + 1;
            if (kind == 1 && to == passing)
                Board[to + (side == 0 ? -8 : 8)] = 0;
            passing = kind == 1 && Math.Abs(to - from) == 16 ? (from + to) / 2 : -1;
            if (kind == 6 && Math.Abs(to - from) == 2)
            {
                int corner = to > from ? from + 3 : from - 4;
                Board[(from + to) / 2] = Board[corner];
                Board[corner] = 0;
            }
            Board[to] = kind == 1 && (to < 8 || to > 55) ? side * 6 + best : piece;
            Board[from] = 0;
            foreach (int square in new[] { from, to })
                castle &= square == 4 ? ~3 : square == 60 ? ~12 : square == 7 ? ~1 : square == 0 ? ~2 : square == 63 ? ~4 : square == 56 ? ~8 : ~0;
            Turn = 1 - side;
        }

        protected override bool Play(int seat, int a, int b)
        {
            int from = a & 63, best = a >> 6;
            if (a < 0 || b < 0 || b > 63 || SideOf(Board[from]) != seat || !Moves(from).Contains(b))
                return false;
            Push(from, b, best >= 2 && best <= 5 ? best : 5);
            From = from;
            To = b;

            // Only a real chance to take en passant makes it another position
            if (passing >= 0 && !Enumerable.Range(0, 64).Any(square => Board[square] == Turn * 6 + 1 && Moves(square).Contains(passing)))
                passing = -1;
            string position = Position;
            if (quiet == 0)
                seen.Clear();
            seen.Add(position);

            bool check = Check(Turn), stuck = !Enumerable.Range(0, 64).Any(square => SideOf(Board[square]) == Turn && Moves(square).Count > 0);
            int[] left = Enumerable.Range(0, 64).Where(square => Board[square] % 6 != 0).ToArray();
            bool dead = left.Length == 1 && Board[left[0]] % 6 == 2 || left.All(square => Board[square] % 6 == 3 && (square % 8 + square / 8 + left[0] % 8 + left[0] / 8) % 2 == 0);
            if (stuck && check)
                Win(seat, " by checkmate");
            else if (stuck)
                Draw(" by stalemate");
            else if (quiet >= 100)
                Draw(", 50 moves without a capture or pawn move");
            else if (seen.Count(one => one == position) >= 3)
                Draw(", same position 3 times");
            else if (dead)
                Draw(", nobody can win anymore");
            else
                Note = (Turn == 0 ? "White to move" : "Black to move") + (check ? ", check" : "");
            return true;
        }
    }

    public sealed class CheckersRules : BoardRules
    {
        // 1 and 2 are a man and a king of the first player, 3 and 4 of the second
        public readonly int[] Board = new int[64];
        private int chain = -1, quiet;
        private readonly List<string> seen = new List<string>();

        public static int SideOf(int piece) => piece == 0 ? -1 : (piece - 1) / 2;

        protected override void SetUp()
        {
            for (int i = 0; i < 64; i++)
                Board[i] = (i % 8 + i / 8) % 2 != 0 ? 0 : i < 24 ? 1 : i >= 40 ? 3 : 0;
            chain = -1;
            quiet = 0;
            seen.Clear();
            Note = "Red to move";
        }

        protected override void Sync(TablePack pack, int viewer)
        {
            pack.Numbers(Board, 0, 4);
            pack.Number(ref chain, -1, 63);
            pack.Number(ref From, -1, 63);
            pack.Number(ref To, -1, 63);
        }

        public override void Think(int seat)
        {
            string[] before = seen.ToArray();
            Search<CheckersRules>(seat, (view, luck) => new CheckersSearch(view.Board, seat, view.chain, luck, before).Best());
        }

        private List<int> Reach(int from, bool take)
        {
            List<int> moves = new List<int>();
            int piece = Board[from], side = SideOf(piece), x = from % 8, y = from / 8, far = take ? 2 : 1;
            for (int dx = -1; dx <= 1; dx += 2)
                for (int dy = -1; dy <= 1; dy += 2)
                {
                    int tx = x + dx * far, ty = y + dy * far;
                    if (tx < 0 || tx > 7 || ty < 0 || ty > 7 || Board[ty * 8 + tx] != 0 || piece % 2 != 0 && dy != (side == 0 ? 1 : -1))
                        continue;
                    if (!take || SideOf(Board[(y + dy) * 8 + x + dx]) == 1 - side)
                        moves.Add(ty * 8 + tx);
                }
            return moves;
        }

        public List<int> Moves(int from)
        {
            int side = SideOf(Board[from]);
            if (side < 0 || chain >= 0 && from != chain)
                return new List<int>();
            bool must = Enumerable.Range(0, 64).Any(square => SideOf(Board[square]) == side && Reach(square, true).Count > 0);
            return Reach(from, must);
        }

        protected override bool Play(int seat, int a, int b)
        {
            if (a < 0 || a > 63 || SideOf(Board[a]) != seat || !Moves(a).Contains(b))
                return false;
            bool take = Math.Abs(a - b) > 9, crowned = Board[a] % 2 != 0 && b / 8 == (seat == 0 ? 7 : 0);
            quiet = take || Board[a] % 2 != 0 ? 0 : quiet + 1;
            Board[b] = Board[a] + (crowned ? 1 : 0);
            Board[a] = 0;
            if (take)
                Board[(a + b) / 2] = 0;
            From = a;
            To = b;

            chain = take && !crowned && Reach(b, true).Count > 0 ? b : -1;
            if (chain >= 0)
            {
                Note = Turn == 0 ? "Red jumps again" : "Black jumps again";
                return true;
            }
            Turn = 1 - seat;
            string position = string.Join(",", Board) + Turn;
            if (quiet == 0)
                seen.Clear();
            seen.Add(position);
            if (!Board.Any(piece => SideOf(piece) == Turn))
                Win(seat, ", every piece is taken");
            else if (!Enumerable.Range(0, 64).Any(square => SideOf(Board[square]) == Turn && Moves(square).Count > 0))
                Win(seat, ", the other side can't move");
            else if (quiet >= 80)
                Draw(", 40 moves each without a capture");
            else if (seen.Count(one => one == position) >= 3)
                Draw(", same position 3 times");
            else
                Note = Turn == 0 ? "Red to move" : "Black to move";
            return true;
        }
    }

    public sealed class ConnectRules : BoardRules
    {
        public readonly int[] Board = new int[42];

        protected override void SetUp()
        {
            Array.Clear(Board, 0, 42);
            Note = "Red to drop";
        }

        protected override void Sync(TablePack pack, int viewer)
        {
            pack.Numbers(Board, 0, 2);
            pack.Number(ref To, -1, 41);
        }

        public override void Think(int seat) => Search<ConnectRules>(seat, (view, luck) => new ConnectSearch(view.Board, seat, view.To, luck).Best());

        protected override bool Play(int seat, int a, int b)
        {
            if (a < 0 || a > 6)
                return false;
            int row = 0;
            while (row < 6 && Board[row * 7 + a] != 0)
                row++;
            if (row == 6)
                return false;
            To = row * 7 + a;
            Board[To] = seat + 1;
            Turn = 1 - seat;
            if (Four().Count > 0)
                Win(seat, " with four in a row");
            else if (!Board.Contains(0))
                Draw(", the board is full");
            else
                Note = Turn == 0 ? "Red to drop" : "Yellow to drop";
            return true;
        }

        /// <summary>The cells that won the game with the last disc, or none.</summary>
        public List<int> Four()
        {
            List<int> four = new List<int>();
            for (int way = 0; To >= 0 && way < 4; way++)
            {
                int dx = way == 3 ? 0 : 1, dy = way == 3 ? 1 : way - 1;
                List<int> line = new List<int> { To };
                foreach (int side in new[] { -1, 1 })
                    for (int x = To % 7 + dx * side, y = To / 7 + dy * side; x >= 0 && x < 7 && y >= 0 && y < 6 && Board[y * 7 + x] == Board[To]; x += dx * side, y += dy * side)
                        line.Add(y * 7 + x);
                if (line.Count >= 4)
                    four.AddRange(line);
            }
            return four.Distinct().ToList();
        }
    }

    public sealed class ReversiRules : BoardRules
    {
        public readonly int[] Board = new int[64];

        protected override void SetUp()
        {
            Array.Clear(Board, 0, 64);
            Board[27] = Board[36] = 1;
            Board[28] = Board[35] = 2;
            Note = "Black to place";
        }

        protected override void Sync(TablePack pack, int viewer)
        {
            pack.Numbers(Board, 0, 2);
            pack.Number(ref To, -1, 63);
        }

        public override void Think(int seat) => Search<ReversiRules>(seat, (view, luck) => new ReversiSearch(view.Board, seat, luck).Best());

        public List<int> Flips(int square, int seat)
        {
            List<int> flips = new List<int>();
            if (Board[square] != 0)
                return flips;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0)
                        continue;
                    List<int> line = new List<int>();
                    int x = square % 8 + dx, y = square / 8 + dy;
                    for (; x >= 0 && x < 8 && y >= 0 && y < 8 && Board[y * 8 + x] == 2 - seat; x += dx, y += dy)
                        line.Add(y * 8 + x);
                    if (x >= 0 && x < 8 && y >= 0 && y < 8 && Board[y * 8 + x] == seat + 1)
                        flips.AddRange(line);
                }
            return flips;
        }

        private bool Can(int seat) => Enumerable.Range(0, 64).Any(square => Flips(square, seat).Count > 0);
        public int Count(int seat) => Board.Count(piece => piece == seat + 1);

        protected override bool Play(int seat, int a, int b)
        {
            if (a < 0 || a > 63)
                return false;
            List<int> flips = Flips(a, seat);
            if (flips.Count == 0)
                return false;
            Board[a] = seat + 1;
            foreach (int square in flips)
                Board[square] = seat + 1;
            To = a;

            Turn = Can(1 - seat) ? 1 - seat : seat;
            string score = $" {Math.Max(Count(0), Count(1))} to {Math.Min(Count(0), Count(1))}" + (Board.Contains(0) ? ", nobody can move" : "");
            if (Turn == seat && !Can(seat))
            {
                if (Count(0) == Count(1))
                    Draw(score);
                else
                    Win(Count(0) > Count(1) ? 0 : 1, score);
            }
            else
                Note = (Turn != seat ? "" : seat == 0 ? "White can't move. " : "Black can't move. ") + (Turn == 0 ? "Black to place" : "White to place") + (Turn == seat ? " again" : "");
            return true;
        }
    }

    public sealed class BattleshipRules : TableRules
    {
        public static readonly int[] Lengths = { 5, 4, 3, 3, 2 };
        public override int Seats => 2;

        // Ships are 10 for two seats with 5 each: the cell of the front, and if it lies along the numbers
        public readonly int[] Cells = new int[10];
        public readonly bool[] Along = new bool[10], Ready = new bool[2], Sunk = new bool[10];
        /// <summary>0 not tried, 1 water, 2 hit.</summary>
        public readonly int[][] Shots = { new int[100], new int[100] };
        public bool Placing;
        public int Last = -1;

        public override void Start()
        {
            In[0] = In[1] = true;
            Placing = true;
            Over = false;
            Turn = Last = -1;
            Note = "Place your ships, then press Ready";
            for (int seat = 0; seat < 2; seat++)
            {
                Ready[seat] = false;
                Array.Clear(Shots[seat], 0, 100);
                Scatter(seat);
            }
            Array.Clear(Sunk, 0, 10);
        }

        protected override void Sync(TablePack pack, int viewer)
        {
            pack.Flag(ref Placing);
            pack.Flags(Ready);
            pack.Flags(Sunk);
            pack.Number(ref Last, -1, 99);
            for (int i = 0; i < 10; i++)
            {
                int cell = viewer == i / 5 || Sunk[i] || Over ? Cells[i] : -1;
                pack.Number(ref cell, -1, 99);
                bool along = cell >= 0 && Along[i];
                pack.Flag(ref along);
                if (!pack.Reading)
                    continue;
                Cells[i] = cell;
                Along[i] = along;
            }
            pack.Numbers(Shots[0], 0, 2);
            pack.Numbers(Shots[1], 0, 2);
        }

        public static IEnumerable<int> Covered(int ship, int cell, bool along)
        {
            for (int i = 0; i < Lengths[ship % 5]; i++)
                yield return cell + i * (along ? 10 : 1);
        }

        private bool Fits(int ship, int cell, bool along)
        {
            int length = Lengths[ship % 5];
            if (cell < 0 || cell > 99 || (along ? cell / 10 : cell % 10) + length > 10)
                return false;
            HashSet<int> covered = new HashSet<int>(Covered(ship, cell, along));
            for (int other = ship / 5 * 5; other < ship / 5 * 5 + 5; other++)
                if (other != ship && Cells[other] >= 0 && Covered(other, Cells[other], Along[other]).Any(covered.Contains))
                    return false;
            return true;
        }

        private void Scatter(int seat)
        {
            for (int i = 0; i < 5; i++)
                Cells[seat * 5 + i] = -1;
            for (int i = 0; i < 5; i++)
            {
                int ship = seat * 5 + i, cell;
                bool along;
                do
                {
                    cell = Luck.Next(100);
                    along = Luck.Next(2) == 0;
                }
                while (!Fits(ship, cell, along));
                Cells[ship] = cell;
                Along[ship] = along;
            }
        }

        public override bool Waiting(int seat) => !Over && (Placing ? !Ready[seat] : seat == Turn);
        public override void Think(int seat) => Search<BattleshipRules>(seat, (view, luck) => TableBots.Battleship(view, seat, luck));

        public override void Idle(int seat)
        {
            if (Placing)
            {
                Act(seat, 5, 0, 0);
                return;
            }
            int[] untried = Enumerable.Range(0, 100).Where(cell => Shots[1 - seat][cell] == 0).ToArray();
            Act(seat, 0, untried[Luck.Next(untried.Length)], 0);
        }

        public override bool Act(int seat, int kind, int a, int b)
        {
            if (Over)
                return false;
            if (kind == 1)
            {
                Win(1 - seat, ", the other side gave up");
                return true;
            }
            if (Placing)
            {
                if (Ready[seat])
                    return false;
                if (kind == 2 || kind == 3)
                {
                    // A move is the cell of the front, and 100 more to lie along the numbers
                    if (a < 0 || a > 4 || kind == 2 && (b < 0 || b > 199))
                        return false;
                    int ship = seat * 5 + a, from = kind == 2 ? b % 100 : Cells[ship], length = Lengths[a];
                    bool along = kind == 2 ? b > 99 : !Along[ship];
                    // Turns around its middle, or around another part when something is in the way
                    foreach (int pivot in Enumerable.Range(0, kind == 2 ? 1 : length).OrderBy(i => Math.Abs(i * 2 - length)))
                    {
                        int row = from / 10 + (along ? -pivot : pivot), column = from % 10 + (along ? pivot : -pivot);
                        // A ship hanging over the edge is pushed back in
                        int cell = Math.Min(Math.Max(row, 0), along ? 10 - length : 9) * 10 + Math.Min(Math.Max(column, 0), along ? 9 : 10 - length);
                        if (!Fits(ship, cell, along))
                            continue;
                        Cells[ship] = cell;
                        Along[ship] = along;
                        return true;
                    }
                    return false;
                }
                if (kind == 4)
                {
                    Scatter(seat);
                    return true;
                }
                if (kind != 5)
                    return false;
                Ready[seat] = true;
                if (Ready[1 - seat])
                {
                    Placing = false;
                    Turn = Luck.Next(2);
                    Note = $"{Who(Turn)} shoots first";
                }
                return true;
            }

            if (kind != 0 || seat != Turn || a < 0 || a > 99 || Shots[1 - seat][a] != 0)
                return false;
            int enemy = 1 - seat;
            Last = a;
            int struck = -1;
            for (int ship = enemy * 5; ship < enemy * 5 + 5; ship++)
                if (Covered(ship, Cells[ship], Along[ship]).Contains(a))
                    struck = ship;
            Shots[enemy][a] = struck >= 0 ? 2 : 1;
            Turn = enemy;
            if (struck < 0)
                Note = $"{Who(seat)} missed";
            else if (Covered(struck, Cells[struck], Along[struck]).All(cell => Shots[enemy][cell] == 2))
            {
                Sunk[struck] = true;
                Note = $"{Who(seat)} sank the ship with {Lengths[struck % 5]} spaces";
                if (Enumerable.Range(enemy * 5, 5).All(ship => Sunk[ship]))
                    Win(seat, ", every ship is sunk");
            }
            else
                Note = $"{Who(seat)} hit something";
            return true;
        }
    }

    public sealed class UnoRules : TableRules
    {
        // color * 13 + 0 to 9, 10 skip, 11 reverse, 12 draw two. 52 is wild and 53 is wild draw four.
        public const int Kinds = 54;
        public override int Seats => 6;
        public readonly List<int>[] Hand = Hands();
        private readonly List<int> deck = new List<int>(), used = new List<int>();
        public readonly bool[] Called = new bool[MostSeats];
        public static readonly string[] Colors = { "Red", "Yellow", "Green", "Blue" };
        public int Top, Color, Way, Left, Drawn;
        /// <summary>The player drew a card and can play it or pass.</summary>
        public bool Drew;
        /// <summary>The player has to say a color.</summary>
        public bool Choosing;

        public override void Start()
        {
            deck.Clear();
            used.Clear();
            for (int color = 0; color < 4; color++)
                for (int value = 0; value < 13; value++)
                    for (int copy = 0; copy < (value == 0 ? 1 : 2); copy++)
                        deck.Add(color * 13 + value);
            for (int i = 0; i < 4; i++)
            {
                deck.Add(52);
                deck.Add(53);
            }
            Shuffle(deck);
            for (int seat = 0; seat < Seats; seat++)
            {
                Hand[seat].Clear();
                Called[seat] = false;
                if (In[seat])
                    Give(seat, 7);
            }
            int first = deck.FindIndex(card => card < 52 && card % 13 < 10);
            Top = deck[first];
            deck.RemoveAt(first);
            Color = Top / 13;
            Way = 1;
            Drew = Choosing = Over = false;
            Left = deck.Count;
            Turn = First();
            Note = $"{Who(Turn)} starts";
        }

        protected override void Sync(TablePack pack, int viewer)
        {
            for (int seat = 0; seat < Seats; seat++)
                pack.Cards(Hand[seat], seat == viewer, Kinds);
            pack.Flags(Called);
            pack.Number(ref Top, 0, 53);
            pack.Number(ref Color, 0, 3);
            pack.Number(ref Way, -1, 1);
            pack.Number(ref Left, 0, 200);
            pack.Flag(ref Drew);
            pack.Flag(ref Choosing);
            pack.Card(ref Drawn, Drew && viewer == Turn, Kinds);
        }

        private void Give(int seat, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (deck.Count == 0)
                {
                    deck.AddRange(used);
                    used.Clear();
                    Shuffle(deck);
                }
                if (deck.Count == 0)
                    break;
                Hand[seat].Add(Drawn = Take(deck));
            }
            Hand[seat].Sort();
            Called[seat] = false;
            Left = deck.Count;
        }

        /// <summary>Whether whoever's turn it is can play this card. A drawn card is the only one left to play, and a draw four needs a hand without the color.</summary>
        public bool Fits(int card)
        {
            if (Drew && card != Drawn)
                return false;
            if (card == 53)
                return !Hand[Turn].Any(one => one < 52 && one / 13 == Color);
            return card == 52 || card / 13 == Color || Top < 52 && card % 13 == Top % 13;
        }

        // Only the player before could be caught until now
        private void TooLate(int seat)
        {
            for (int i = 0; i < Seats; i++)
                if (i != seat && Hand[i].Count == 1)
                    Called[i] = true;
        }

        private void Pass(int steps = 1)
        {
            Drew = Choosing = false;
            for (int i = 0; i < steps; i++)
                Turn = After(Turn, seat => true, Way);
        }

        public override bool Act(int seat, int kind, int a, int b)
        {
            if (Over)
                return false;
            if (kind == 4)
            {
                if (Hand[seat].Count > 2 || Hand[seat].Count == 0 || Called[seat])
                    return false;
                Called[seat] = true;
                Note = $"{Who(seat)} says Uno!";
                return true;
            }
            if (kind == 5)
            {
                int forgot = Enumerable.Range(0, Seats).Where(one => one != seat && In[one] && Hand[one].Count == 1 && !Called[one]).DefaultIfEmpty(-1).First();
                if (forgot < 0)
                    return false;
                Give(forgot, 2);
                Note = $"{Who(seat)} caught {Who(forgot)} not saying Uno, 2 cards";
                return true;
            }
            if (seat != Turn)
                return false;

            if (Choosing)
            {
                if (kind != 3 || a < 0 || a > 3)
                    return false;
                Color = a;
                Finish(seat);
                return true;
            }
            if (kind == 1 && !Drew)
            {
                TooLate(seat);
                int before = Hand[seat].Count;
                Give(seat, 1);
                Note = $"{Who(seat)} drew a card";
                if (Hand[seat].Count > before && Fits(Drawn))
                    Drew = true;
                else
                    Pass();
                return true;
            }
            if (kind == 2 && Drew)
            {
                Note = $"{Who(seat)} passed";
                Pass();
                return true;
            }
            if (kind != 0 || a < 0 || a >= Hand[seat].Count || !Fits(Hand[seat][a]))
                return false;

            TooLate(seat);
            used.Add(Top);
            Top = Hand[seat][a];
            Hand[seat].RemoveAt(a);
            if (Hand[seat].Count > 1)
                Called[seat] = false;
            if (Top < 52)
                Color = Top / 13;
            else if (b >= 0 && b < 4)
                Color = b;
            else if (Hand[seat].Count > 0)
            {
                Choosing = true;
                Note = $"{Who(seat)} picks a color";
                return true;
            }
            Finish(seat);
            return true;
        }

        private void Finish(int seat)
        {
            if (Hand[seat].Count == 0)
            {
                Win(seat, " with no cards left");
                Choosing = Drew = false;
                return;
            }
            int value = Top == 53 ? 13 : Top == 52 ? -1 : Top % 13, next = After(seat, one => true, value == 11 ? -Way : Way);
            Note = $"{Who(seat)} {(value == 11 ? "reversed" : Top >= 52 ? "picked " + Colors[Color].ToLower() : "played")}, {Hand[seat].Count} left";
            if (value == 11)
                Way = -Way;
            if (value == 12 || value == 13)
            {
                Give(next, value == 12 ? 2 : 4);
                Note = $"{Who(next)} takes {(value == 12 ? 2 : 4)} cards and is skipped" + (value == 13 ? $", color is {Colors[Color].ToLower()}" : "");
            }
            if (value == 10)
                Note = $"{Who(next)} is skipped";
            // With two players a reverse skips, like the real rules
            Pass(value == 10 || value >= 12 || value == 11 && Playing == 2 ? 2 : 1);
        }

        public override void Idle(int seat)
        {
            if (Choosing)
                Act(seat, 3, Luck.Next(4), 0);
            else
                Act(seat, Drew ? 2 : 1, 0, 0);
        }

        public override void Think(int seat) => Search<UnoRules>(seat, (view, luck) => TableBots.Uno(view, seat, luck));
    }

    public static class PlayingCards
    {
        // suit * 13 + rank, where rank 0 is a two and 12 is an ace. 52 and 53 are jokers.
        public const int Kinds = 54;
        public static readonly string[] Ranks = { "2", "3", "4", "5", "6", "7", "8", "9", "10", "Jack", "Queen", "King", "Ace" };

        public static List<int> Deck() => Enumerable.Range(0, 52).ToList();

        public static int Points(List<int> cards)
        {
            int points = 0, aces = 0;
            foreach (int card in cards)
            {
                if (card >= 52)
                    continue;
                int rank = card % 13;
                points += rank == 12 ? 11 : Math.Min(rank + 2, 10);
                aces += rank == 12 ? 1 : 0;
            }
            for (; points > 21 && aces > 0; aces--)
                points -= 10;
            return points;
        }

        public static readonly string[] HandNames = { "a high card", "a pair", "two pairs", "three of a kind", "a straight", "a flush", "a full house", "four of a kind", "a straight flush" };

        /// <summary>The best five of these cards. Higher is better, and the hand name is the value shifted by 20.</summary>
        public static int Best(List<int> cards)
        {
            int best = 0;
            int[] ranks = new int[13];
            int[] suits = new int[4];
            int[] bits = new int[4];
            foreach (int card in cards)
            {
                ranks[card % 13]++;
                suits[card / 13]++;
                bits[card / 13] |= 1 << card % 13;
            }

            int Straight(int mask)
            {
                for (int top = 12; top >= 4; top--)
                    if ((mask >> top - 4 & 31) == 31)
                        return top;
                return (mask & 4111) == 4111 ? 3 : -1;
            }
            int High(int count, Func<int, bool> fits)
            {
                int value = 0;
                for (int rank = 12; rank >= 0 && count > 0; rank--)
                    if (fits(rank))
                    {
                        value = value << 4 | rank;
                        count--;
                    }
                return value;
            }
            int Top(int copies, int not = -1)
            {
                for (int rank = 12; rank >= 0; rank--)
                    if (ranks[rank] >= copies && rank != not)
                        return rank;
                return -1;
            }

            int all = bits[0] | bits[1] | bits[2] | bits[3], flush = Array.FindIndex(suits, count => count >= 5);
            int four = Top(4), three = Top(3), pair = Top(2), straight = Straight(all);
            if (flush >= 0 && Straight(bits[flush]) >= 0)
                return 8 << 20 | Straight(bits[flush]);
            if (four >= 0)
                return 7 << 20 | four << 4 | High(1, rank => ranks[rank] > 0 && rank != four);
            if (three >= 0 && Top(2, three) >= 0)
                return 6 << 20 | three << 4 | Top(2, three);
            if (flush >= 0)
                return 5 << 20 | High(5, rank => (bits[flush] >> rank & 1) != 0);
            if (straight >= 0)
                return 4 << 20 | straight;
            if (three >= 0)
                return 3 << 20 | three << 8 | High(2, rank => ranks[rank] > 0 && rank != three);
            int second = pair >= 0 ? Top(2, pair) : -1;
            if (second >= 0)
                return 2 << 20 | pair << 8 | second << 4 | High(1, rank => ranks[rank] > 0 && rank != pair && rank != second);
            if (pair >= 0)
                return 1 << 20 | pair << 12 | High(3, rank => ranks[rank] > 0 && rank != pair);
            best = High(5, rank => ranks[rank] > 0);
            return best;
        }
    }

    public sealed class BlackjackRules : TableRules
    {
        public override int Seats => 6;
        public override int Least => 1;
        public readonly List<int>[] Hand = Hands();
        public readonly List<int> Dealer = new List<int>();
        private readonly List<int> deck = new List<int>();
        public readonly int[] Chips = new int[MostSeats], Bet = new int[MostSeats];
        /// <summary>0 betting, 1 playing, 2 paid.</summary>
        public int Phase;
        public const int Smallest = 10;

        public override void Start()
        {
            Over = false;
            for (int seat = 0; seat < Seats; seat++)
                Chips[seat] = 500;
            Next();
        }

        public override void Next()
        {
            Pause = 0f;
            Phase = 0;
            Turn = -1;
            Dealer.Clear();
            List<string> broke = new List<string>();
            for (int seat = 0; seat < Seats; seat++)
            {
                Hand[seat].Clear();
                Bet[seat] = -1;
                if (In[seat] && Chips[seat] < Smallest)
                {
                    Chips[seat] = 500;
                    broke.Add(Who(seat));
                }
            }
            Note = (broke.Count > 0 ? $"Out of chips, back to 500: {string.Join(", ", broke)}. " : "") + "Place your bets";
        }

        protected override void Sync(TablePack pack, int viewer)
        {
            pack.Number(ref Phase, 0, 2);
            for (int seat = 0; seat < Seats; seat++)
                pack.Cards(Hand[seat], true, 52);
            List<int> shown = new List<int>(Dealer);
            if (shown.Count > 1 && Phase != 2 && !pack.Reading)
                shown[1] = TablePack.Hidden;
            pack.Cards(shown, true, 52);
            if (pack.Reading)
            {
                Dealer.Clear();
                Dealer.AddRange(shown);
            }
            pack.Numbers(Chips, 0, int.MaxValue);
            pack.Numbers(Bet, -1, int.MaxValue);
        }

        public override bool Waiting(int seat) => Phase == 0 ? Bet[seat] < 0 : seat == Turn;

        public override bool Betting => Phase == 0;

        /// <summary>Lets someone in between rounds.</summary>
        public override void Welcome(int seat)
        {
            In[seat] = true;
            Chips[seat] = 500;
            Bet[seat] = -1;
        }

        private int Draw()
        {
            if (deck.Count == 0)
            {
                for (int i = 0; i < 2; i++)
                    deck.AddRange(PlayingCards.Deck());
                Shuffle(deck);
            }
            return Take(deck);
        }

        // A dealer with blackjack shows it before anyone plays
        private bool Plays(int seat) => Bet[seat] > 0 && PlayingCards.Points(Hand[seat]) < 21 && !Natural(Dealer);

        /// <summary>What a seat gets back once the dealer is done, its bet included.</summary>
        public int Paid(int seat)
        {
            int points = PlayingCards.Points(Hand[seat]), house = PlayingCards.Points(Dealer);
            bool natural = Natural(Hand[seat]), houseNatural = Natural(Dealer);
            if (Bet[seat] <= 0 || points > 21 || houseNatural && !natural)
                return 0;
            // 3 to 2, rounded up to the smallest chip
            if (natural && !houseNatural)
                return Bet[seat] + (Bet[seat] * 3 + 9) / 10 * 5;
            return house > 21 || points > house ? Bet[seat] * 2 : points == house ? Bet[seat] : 0;
        }

        public override bool Act(int seat, int kind, int a, int b)
        {
            if (Phase == 0)
            {
                if (kind != 0 || Bet[seat] >= 0 || a != 0 && (a < Smallest || a > Chips[seat]))
                    return false;
                Bet[seat] = a;
                Chips[seat] -= a;
                if (Enumerable.Range(0, Seats).Any(one => In[one] && Bet[one] < 0))
                    return true;
                if (!Bet.Any(bet => bet > 0))
                {
                    Next();
                    Note = "Nobody bet, place your bets";
                    return true;
                }
                if (deck.Count < 40)
                    deck.Clear();
                for (int i = 0; i < 2; i++)
                {
                    for (int one = 0; one < Seats; one++)
                        if (Bet[one] > 0)
                            Hand[one].Add(Draw());
                    Dealer.Add(Draw());
                }
                Phase = 1;
                Turn = Seats - 1;
                Step();
                return true;
            }
            if (Phase != 1 || seat != Turn)
                return false;
            if (kind == 3)
            {
                if (Hand[seat].Count != 2 || Chips[seat] < Bet[seat])
                    return false;
                Chips[seat] -= Bet[seat];
                Bet[seat] *= 2;
            }
            else if (kind != 1 && kind != 2)
                return false;
            if (kind != 2)
                Hand[seat].Add(Draw());
            if (kind != 1 || !Plays(seat))
                Step(PlayingCards.Points(Hand[seat]) > 21 ? $"{Who(seat)} went over. " : "");
            return true;
        }

        private void Step(string before = "")
        {
            int next = Enumerable.Range(dealt ? Turn + 1 : 0, dealt ? Seats - Turn - 1 : Seats).Where(Plays).DefaultIfEmpty(-1).First();
            dealt = next >= 0;
            if (next >= 0)
            {
                Turn = next;
                Note = $"{before}{Who(next)} to play";
                return;
            }

            Turn = -1;
            Phase = 2;
            if (Enumerable.Range(0, Seats).Any(seat => Bet[seat] > 0 && PlayingCards.Points(Hand[seat]) <= 21 && !Natural(Hand[seat])))
                while (PlayingCards.Points(Dealer) < 17)
                    Dealer.Add(Draw());
            int house = PlayingCards.Points(Dealer);
            for (int seat = 0; seat < Seats; seat++)
                Chips[seat] += Paid(seat);
            Note = before + (house > 21 ? $"The dealer went over with {house}" : Natural(Dealer) ? "The dealer has blackjack" : $"The dealer has {house}");
            Pause = 6f;
        }

        private bool dealt;
        public static bool Natural(List<int> cards) => cards.Count == 2 && PlayingCards.Points(cards) == 21;

        public override void Idle(int seat)
        {
            // Whoever left is out of the game, so the next rounds don't wait for them
            if (Phase == 0)
                In[seat] = false;
            Act(seat, Phase == 0 ? 0 : 2, 0, 0);
        }

        public override void Think(int seat) => Search<BlackjackRules>(seat, (view, luck) => TableBots.Blackjack(view, seat, luck));
    }

    public sealed class PokerRules : TableRules
    {
        public const int Small = 10, Big = 20;
        public override int Seats => 6;
        public readonly List<int>[] Hand = Hands();
        public readonly List<int> Board = new List<int>();
        private readonly List<int> deck = new List<int>();
        public readonly int[] Chips = new int[MostSeats], Bet = new int[MostSeats];
        private readonly int[] total = new int[MostSeats];
        public readonly bool[] Folded = new bool[MostSeats];
        private readonly bool[] acted = new bool[MostSeats];
        public int Button = -1, High, Raise, Pot;
        private int blind = -1;
        public bool Shown;

        public override void Start()
        {
            for (int seat = 0; seat < Seats; seat++)
                Chips[seat] = In[seat] ? 1000 : 0;
            Button = Luck.Next(Seats);
            blind = -1;
            Over = false;
            Next();
        }

        private bool Dealt(int seat) => In[seat] && Hand[seat].Count > 0 && !Folded[seat];

        // Going all in for less than a full raise does not let those who already acted raise again
        public bool CanRaise(int seat) => Bet[seat] + Chips[seat] > High && (!acted[seat] || High - Bet[seat] >= Raise) && After(seat, other => other != seat && Dealt(other) && Chips[other] > 0) >= 0;

        public override void Next()
        {
            Pause = 0f;
            int[] left = Enumerable.Range(0, Seats).Where(seat => In[seat] && Chips[seat] > 0).ToArray();
            if (left.Length == 1)
            {
                Win(left[0], " all the chips");
                return;
            }
            Shown = false;
            deck.Clear();
            deck.AddRange(PlayingCards.Deck());
            Shuffle(deck);
            Board.Clear();
            for (int seat = 0; seat < Seats; seat++)
            {
                Hand[seat].Clear();
                Bet[seat] = total[seat] = 0;
                acted[seat] = false;
                Folded[seat] = !(In[seat] && Chips[seat] > 0);
                if (Folded[seat])
                    continue;
                Hand[seat].Add(Take(deck));
                Hand[seat].Add(Take(deck));
            }
            Button = After(Button, Dealt);
            // Down to two players, nobody pays the big blind twice in a row
            if (left.Length == 2 && After(Button, Dealt) == blind)
                Button = blind;
            int small = left.Length == 2 ? Button : After(Button, Dealt), big = After(small, Dealt);
            blind = big;
            Put(small, Small);
            Put(big, Big);
            High = Raise = Big;
            Turn = big;
            Note = $"New hand, the blinds are {Small} and {Big}";
            Step();
        }

        private void Put(int seat, int amount)
        {
            amount = Math.Min(amount, Chips[seat]);
            Chips[seat] -= amount;
            Bet[seat] += amount;
            total[seat] += amount;
            Pot = total.Sum();
        }

        protected override void Sync(TablePack pack, int viewer)
        {
            for (int seat = 0; seat < Seats; seat++)
                pack.Cards(Hand[seat], seat == viewer || Shown && !Folded[seat], 52);
            pack.Cards(Board, true, 52);
            pack.Flags(Folded);
            pack.Flags(acted);
            pack.Numbers(Chips, 0, int.MaxValue);
            pack.Numbers(Bet, 0, int.MaxValue);
            pack.Number(ref Button, 0, 5);
            pack.Number(ref High, 0, int.MaxValue);
            pack.Number(ref Raise, 0, int.MaxValue);
            pack.Number(ref Pot, 0, int.MaxValue);
            pack.Flag(ref Shown);
        }

        public override bool Act(int seat, int kind, int a, int b)
        {
            if (Over || seat != Turn)
                return false;
            if (kind == 0)
            {
                Folded[seat] = true;
                Note = $"{Who(seat)} folded";
            }
            else if (kind == 1)
            {
                Note = Bet[seat] == High ? $"{Who(seat)} checked" : $"{Who(seat)} called";
                Put(seat, High - Bet[seat]);
                if (Chips[seat] == 0)
                    Note += " and is all in";
            }
            else if (kind == 2)
            {
                int all = Bet[seat] + Chips[seat];
                if (!CanRaise(seat) || a <= High || a > all || a < High + Raise && a != all)
                    return false;
                if (a >= High + Raise)
                {
                    Raise = a - High;
                    for (int i = 0; i < Seats; i++)
                        acted[i] = false;
                }
                Put(seat, a - Bet[seat]);
                Note = a == all ? $"{Who(seat)} is all in" : $"{Who(seat)} {(High == 0 ? "bet" : "raised to")} {a}";
                High = a;
            }
            else
                return false;
            acted[seat] = true;
            Step();
            return true;
        }

        private void Step()
        {
            if (Enumerable.Range(0, Seats).Count(Dealt) == 1)
            {
                int winner = After(0, Dealt);
                Chips[winner] += Pot;
                Note = $"{Who(winner)} wins {Pot}, everyone else folded";
                Finish(4f);
                return;
            }

            while (true)
            {
                int able = Enumerable.Range(0, Seats).Count(seat => Dealt(seat) && Chips[seat] > 0);
                int most = able > 1 ? High : Enumerable.Range(0, Seats).Where(Dealt).Max(seat => Bet[seat]);
                int next = After(Turn, seat => Dealt(seat) && Chips[seat] > 0 && (Bet[seat] < most || !acted[seat] && able > 1));
                if (next >= 0)
                {
                    Turn = next;
                    return;
                }
                for (int seat = 0; seat < Seats; seat++)
                {
                    Bet[seat] = 0;
                    acted[seat] = false;
                }
                High = 0;
                Raise = Big;
                if (Board.Count == 5)
                    break;
                for (int i = Board.Count == 0 ? 3 : 1; i > 0; i--)
                    Board.Add(Take(deck));
                Turn = Button;
            }

            Shown = true;
            int[] value = Enumerable.Range(0, Seats).Select(seat => Dealt(seat) ? PlayingCards.Best(Hand[seat].Concat(Board).ToList()) : -1).ToArray();
            int[] order = Enumerable.Range(1, Seats).Select(i => (Button + i) % Seats).Where(Dealt).ToArray();
            List<(int[] winners, int amount)> pots = new List<(int[], int)>();
            int below = 0;
            // Someone all in can only win as much from each player as they put in
            foreach (int layer in order.Select(seat => total[seat]).Distinct().OrderBy(amount => amount).ToArray())
            {
                int pot = total.Sum(amount => Math.Max(0, Math.Min(amount, layer) - below)), best = order.Where(seat => total[seat] >= layer).Max(seat => value[seat]);
                bool back = total.Count(amount => amount > below) == 1;
                int[] winners = order.Where(seat => total[seat] >= layer && value[seat] == best).ToArray();
                below = layer;
                // Chips that can't be split go to whoever sits first after the dealer
                for (int i = 0; i < winners.Length; i++)
                    Chips[winners[i]] += pot / winners.Length + (i < pot % winners.Length ? 1 : 0);
                if (back)
                    continue;
                if (pots.Count > 0 && pots[pots.Count - 1].winners.SequenceEqual(winners))
                    pots[pots.Count - 1] = (winners, pots[pots.Count - 1].amount + pot);
                else
                    pots.Add((winners, pot));
            }
            Note = string.Join(". ", pots.Select((pot, i) => $"{string.Join(" and ", pot.winners.Select(Who))} {(pot.winners.Length > 1 ? "split" : "won")} {(i > 0 ? "the side pot of " : "")}{pot.amount} with {PlayingCards.HandNames[value[pot.winners[0]] >> 20]}"));
            Finish(9f);
        }

        private void Finish(float seconds)
        {
            Turn = -1;
            Pause = seconds;
            for (int seat = 0; seat < Seats; seat++)
                Bet[seat] = total[seat] = 0;
        }

        public override void Idle(int seat) => Act(seat, Bet[seat] == High ? 1 : 0, 0, 0);

        public override void Think(int seat) => Search<PokerRules>(seat, (view, luck) => TableBots.Poker(view, seat, luck));
    }

    public sealed class FishRules : TableRules
    {
        public override int Seats => 6;
        public readonly List<int>[] Hand = Hands();
        private readonly List<int> pond = new List<int>();
        public readonly int[] Books = new int[MostSeats];
        /// <summary>Who laid down all four of each rank, or -1.</summary>
        public readonly int[] Owner = new int[13];
        /// <summary>seat * 13 + rank, what everyone could hear so far. 1 for holding that rank, 0 when nobody can know, -1 for not, and one less for every card drawn since. Only the owner of the table has it, for the bots.</summary>
        public readonly int[] Heard = new int[MostSeats * 13];
        public int Left;

        public override void Start()
        {
            pond.Clear();
            pond.AddRange(PlayingCards.Deck());
            Shuffle(pond);
            Over = false;
            Turn = First();
            Note = $"{Who(Turn)} asks first";
            for (int i = 0; i < Owner.Length; i++)
                Owner[i] = -1;
            Array.Clear(Heard, 0, Heard.Length);
            for (int seat = 0; seat < Seats; seat++)
            {
                Hand[seat].Clear();
                Books[seat] = 0;
                for (int i = 0; In[seat] && i < (Playing <= 3 ? 7 : 5); i++)
                    Hand[seat].Add(Take(pond));
                Sort(seat);
            }
            Settle();
        }

        protected override void Sync(TablePack pack, int viewer)
        {
            for (int seat = 0; seat < Seats; seat++)
                pack.Cards(Hand[seat], seat == viewer, 52);
            pack.Numbers(Books, 0, 13);
            pack.Numbers(Owner, -1, MostSeats - 1);
            pack.Number(ref Left, 0, 52);
        }

        private void Sort(int seat)
        {
            Hand[seat].Sort((one, other) => (one % 13 * 4 + one / 13).CompareTo(other % 13 * 4 + other / 13));
            foreach (int rank in Hand[seat].GroupBy(card => card % 13).Where(group => group.Count() == 4).Select(group => group.Key).ToArray())
            {
                Hand[seat].RemoveAll(card => card % 13 == rank);
                Books[seat]++;
                Owner[rank] = seat;
                for (int one = 0; one < Seats; one++)
                    Heard[one * 13 + rank] = -1;
                Note += $". {Who(seat)} has all four {PlayingCards.Ranks[rank]}s";
            }
        }

        private void Draw(int seat)
        {
            Hand[seat].Add(Take(pond));
            for (int rank = 0; rank < 13; rank++)
                Heard[seat * 13 + rank] -= Heard[seat * 13 + rank] < 0 ? 1 : 0;
        }

        public override bool Act(int seat, int kind, int a, int b)
        {
            if (Over || kind != 0 || seat != Turn || a < 0 || a > 12 || b < 0 || b >= Seats || b == seat || !In[b] || Hand[b].Count == 0 || !Hand[seat].Any(card => card % 13 == a))
                return false;
            List<int> given = Hand[b].Where(card => card % 13 == a).ToList();
            string rank = PlayingCards.Ranks[a];
            bool again = given.Count > 0;
            Heard[seat * 13 + a] = 1;
            Heard[b * 13 + a] = -1;
            if (again)
            {
                Hand[b].RemoveAll(card => card % 13 == a);
                Hand[seat].AddRange(given);
                Note = $"{Who(seat)} asked {Who(b)} for {rank}s and got {new[] { "one", "two", "three" }[given.Count - 1]}";
            }
            else
            {
                Note = $"{Who(seat)} asked {Who(b)} for {rank}s. Go fish" + (pond.Count > 0 ? "" : ", but no cards are left");
                if (pond.Count > 0)
                {
                    Draw(seat);
                    again = Hand[seat][Hand[seat].Count - 1] % 13 == a;
                    if (again)
                        Note += $", and got one";
                }
            }
            Sort(seat);
            if (!again)
                Turn = After(seat, one => true);
            Settle();
            return true;
        }

        private void Settle()
        {
            for (int seat = 0; seat < Seats; seat++)
                if (In[seat] && Hand[seat].Count == 0 && pond.Count > 0)
                    Draw(seat);
            Left = pond.Count;
            int[] holding = Enumerable.Range(0, Seats).Where(seat => In[seat] && Hand[seat].Count > 0).ToArray();
            if (holding.Length < 2)
            {
                int most = Books.Max();
                int[] best = Enumerable.Range(0, Seats).Where(seat => In[seat] && Books[seat] == most).ToArray();
                Win(best[0], $" with {most} sets");
                if (best.Length > 1)
                    Note = $"{string.Join(" and ", best.Select(Who))} tie with {most} sets";
                return;
            }
            if (Hand[Turn].Count == 0)
                Turn = After(Turn, seat => Hand[seat].Count > 0);
        }

        public override void Idle(int seat)
        {
            int[] others = Enumerable.Range(0, Seats).Where(one => one != seat && Hand[one].Count > 0).ToArray();
            if (others.Length > 0)
                Act(seat, 0, Hand[seat][Luck.Next(Hand[seat].Count)] % 13, others[Luck.Next(others.Length)]);
        }

        public override void Think(int seat)
        {
            int[] heard = (int[])Heard.Clone();
            Search<FishRules>(seat, (view, luck) => TableBots.Fish(view, seat, heard, luck));
        }
    }

    /// <summary>A deck with no rules. Cards lie anywhere, face up or down, or in someone's hand.</summary>
    public sealed class DeckRules : TableRules
    {
        public const int Count = 54, Edge = 465;
        public override int Seats => 6;
        public override int Least => 1;
        /// <summary>X and Z are in thousandths of the table.</summary>
        public readonly int[] Face = new int[Count], X = new int[Count], Z = new int[Count], Angle = new int[Count], Holder = new int[Count], Order = new int[Count];
        public readonly bool[] Up = new bool[Count];
        private int top;

        public static int Place(int x, int z) => (x + 2048) << 12 | z + 2048;

        public override void Start()
        {
            for (int i = 0; i < Seats; i++)
                In[i] = true;
            Over = false;
            Gather();
        }

        private void Gather()
        {
            List<int> faces = Enumerable.Range(0, Count).ToList();
            Shuffle(faces);
            for (int i = 0; i < Count; i++)
            {
                Face[i] = faces[i];
                X[i] = Z[i] = Angle[i] = 0;
                Holder[i] = -1;
                Order[i] = i;
                Up[i] = false;
            }
            top = Count;
            Note = "Shuffled";
        }

        protected override void Sync(TablePack pack, int viewer)
        {
            pack.Flags(Up);
            pack.Numbers(Holder, -1, 5);
            pack.Numbers(Order, 0, int.MaxValue);
            pack.Numbers(Angle, 0, 5);
            for (int i = 0; i < Count; i++)
            {
                pack.Card(ref Face[i], Holder[i] < 0 ? Up[i] : Holder[i] == viewer, PlayingCards.Kinds);
                int place = Place(X[i], Z[i]);
                pack.Number(ref place, 0, 1 << 25);
                X[i] = Math.Max(-Edge, Math.Min(Edge, (place >> 12) - 2048));
                Z[i] = Math.Max(-Edge, Math.Min(Edge, (place & 4095) - 2048));
            }
        }

        // Only the owner has top, so nobody's name lights up for this
        public override bool Waiting(int seat) => top > 0 && Holder.Contains(seat);

        public override void Idle(int seat)
        {
            List<int> cards = Enumerable.Range(0, Count).Where(card => Holder[card] == seat).OrderBy(card => Order[card]).ToList();
            foreach (int card in cards)
                Up[card] = false;
            double turn = seat * Math.PI / 3;
            Lay(cards, seat, Place((int)(-360 * Math.Sin(turn)), (int)(-360 * Math.Cos(turn))));
            Note = $"Seat {seat + 1} is empty, its cards are back on the table";
        }

        /// <summary>Everything lying exactly where this card lies, lowest first.</summary>
        public List<int> Pile(int card) => Holder[card] >= 0 ? new List<int> { card } :
            Enumerable.Range(0, Count).Where(other => Holder[other] < 0 && X[other] == X[card] && Z[other] == Z[card]).OrderBy(other => Order[other]).ToList();

        private void Lay(List<int> cards, int seat, int place)
        {
            int x = (place >> 12) - 2048, z = (place & 4095) - 2048, angle = seat;
            double far = Math.Max(1, Math.Sqrt((double)x * x + (double)z * z) / Edge);
            x = (int)(x / far);
            z = (int)(z / far);
            int near = Enumerable.Range(0, Count).Where(other => Holder[other] < 0 && !cards.Contains(other) && Math.Abs(X[other] - x) < 25 && Math.Abs(Z[other] - z) < 25)
                .OrderBy(other => Math.Abs(X[other] - x) + Math.Abs(Z[other] - z)).DefaultIfEmpty(-1).First();
            if (near >= 0)
            {
                x = X[near];
                z = Z[near];
                angle = Angle[near];
            }
            foreach (int card in cards)
            {
                X[card] = x;
                Z[card] = z;
                Angle[card] = angle;
                Holder[card] = -1;
                Order[card] = top++;
            }
        }

        public override bool Act(int seat, int kind, int a, int b)
        {
            if (kind == 3)
            {
                Gather();
                Note = $"{Who(seat)} shuffled";
                return true;
            }
            if (kind == 4)
            {
                List<int> deck = Pile(Enumerable.Range(0, Count).Where(card => Holder[card] < 0).GroupBy(card => (X[card], Z[card])).OrderByDescending(pile => pile.Count()).Select(pile => pile.First()).DefaultIfEmpty(0).First());
                if (Holder[deck[0]] >= 0)
                    return false;
                // b has one bit for every seat somebody sits in
                for (int one = 0; one < Seats && deck.Count > 0; one++)
                    if ((b >> one & 1) != 0)
                        Hold(Take(deck), one);
                Note = $"{Who(seat)} dealt a card to everyone";
                return true;
            }
            if (a < 0 || a >= Count || Holder[a] >= 0 && Holder[a] != seat)
                return false;
            switch (kind)
            {
                case 0:
                    Lay(new List<int> { a }, seat, b);
                    return true;
                case 1:
                    foreach (int card in b == 1 ? Pile(a) : new List<int> { a })
                        Hold(card, seat);
                    return true;
                case 2:
                    Up[a] = !Up[a];
                    return true;
                case 5:
                    Lay(Pile(a), seat, b);
                    return true;
                case 6:
                    List<int> pile = Pile(a);
                    pile.Reverse();
                    foreach (int card in pile)
                    {
                        Up[card] = !Up[card];
                        Order[card] = top++;
                    }
                    return true;
                default:
                    return false;
            }
        }

        private void Hold(int card, int seat)
        {
            Holder[card] = seat;
            Up[card] = false;
            Order[card] = top++;
        }
    }

    public sealed class MonopolyRules : TableRules
    {
        public enum Square : byte { Go, Street, Chest, Tax, Rail, Chance, Jail, Power, Parking, GoToJail }

        public sealed class Deed
        {
            public string name;
            public Square kind;
            public int group = -1, price, build;
            public int[] rent;
        }

        private static Deed Plain(string name, Square kind, int price = 0) => new Deed { name = name, kind = kind, price = price };
        private static Deed Rail(string name) => new Deed { name = name, kind = Square.Rail, group = 8, price = 200 };
        private static Deed Power(string name) => new Deed { name = name, kind = Square.Power, group = 9, price = 150 };
        private static Deed Street(string name, int group, int price, params int[] rent) => new Deed { name = name, kind = Square.Street, group = group, price = price, build = (group / 2 + 1) * 50, rent = rent };

        public static readonly Deed[] Squares =
        {
            Plain("Go", Square.Go), Street("Stump", 0, 60, 2, 10, 30, 90, 160, 250), Plain("Community Chest", Square.Chest), Street("Tutorial", 0, 60, 4, 20, 60, 180, 320, 450), Plain("Shiny Rock Tax", Square.Tax, 200),
            Rail("Forest Minecart"), Street("Forest", 1, 100, 6, 30, 90, 270, 400, 550), Plain("Chance", Square.Chance), Street("Treehouse", 1, 100, 6, 30, 90, 270, 400, 550), Street("Canopy", 1, 120, 8, 40, 100, 300, 450, 600),
            Plain("Jail", Square.Jail), Street("Cave", 2, 140, 10, 50, 150, 450, 625, 750), Power("Crystal Power"), Street("Crystals", 2, 140, 10, 50, 150, 450, 625, 750), Street("Mines", 2, 160, 12, 60, 180, 500, 700, 900),
            Rail("Cave Minecart"), Street("Canyon", 3, 180, 14, 70, 200, 550, 750, 950), Plain("Community Chest", Square.Chest), Street("Cliffs", 3, 180, 14, 70, 200, 550, 750, 950), Street("Desert", 3, 200, 16, 80, 220, 600, 800, 1000),
            Plain("Free Parking", Square.Parking), Street("City", 4, 220, 18, 90, 250, 700, 875, 1050), Plain("Chance", Square.Chance), Street("Arcade", 4, 220, 18, 90, 250, 700, 875, 1050), Street("Mall", 4, 240, 20, 100, 300, 750, 925, 1100),
            Rail("City Minecart"), Street("Beach", 5, 260, 22, 110, 330, 800, 975, 1150), Street("Reef", 5, 260, 22, 110, 330, 800, 975, 1150), Power("Water Works"), Street("Bayou", 5, 280, 24, 120, 360, 850, 1025, 1200),
            Plain("Go To Jail", Square.GoToJail), Street("Mountain", 6, 300, 26, 130, 390, 900, 1100, 1275), Street("Ski Lift", 6, 300, 26, 130, 390, 900, 1100, 1275), Plain("Community Chest", Square.Chest), Street("Ice Peak", 6, 320, 28, 150, 450, 1000, 1200, 1400),
            Rail("Sky Minecart"), Plain("Chance", Square.Chance), Street("Clouds", 7, 350, 35, 175, 500, 1100, 1300, 1500), Plain("Cosmetics Tax", Square.Tax, 100), Street("Sky Jungle", 7, 400, 50, 200, 600, 1400, 1700, 2000)
        };

        // What it says, then what it does: money to get or pay, a square to go to, or something special
        private static readonly (string text, char what, int amount)[] chances =
        {
            ("Go straight to Go", 'g', 0), ("Take a trip to Mall", 'g', 24), ("Take a trip to Cave", 'g', 11), ("Take a trip to Sky Jungle", 'g', 39), ("Ride the Forest Minecart", 'g', 5), ("Slip back 3 spaces", 'b', 3), ("Go to Jail", 'j', 0),
            ("Keep this to get out of Jail", 'f', 0), ("Your ghost trolling video blew up, get 150", 'm', 150), ("You won a race, get 50", 'm', 50), ("Caught speeding on a hoverboard, pay 15", 'm', -15), ("Buy everyone a banana, pay 50 each", 'e', -50),
            ("Fix your buildings, pay 25 a house and 100 a hotel", 'h', 25)
        };
        private static readonly (string text, char what, int amount)[] chests =
        {
            ("Go straight to Go", 'g', 0), ("The bank messed up, get 200", 'm', 200), ("Doctor for your sore arms, pay 50", 'm', -50), ("You sold old shiny rocks, get 50", 'm', 50), ("Keep this to get out of Jail", 'f', 0), ("Go to Jail", 'j', 0),
            ("It is your birthday, get 10 from everyone", 'e', 10), ("Holiday money, get 100", 'm', 100), ("Refund, get 20", 'm', 20), ("New hat, pay 100", 'm', -100), ("You got second place in a tag contest, get 10", 'm', 10), ("You found a gift, get 100", 'm', 100),
            ("Storm damage, pay 40 a house and 115 a hotel", 'h', 40)
        };

        public const int Roll = 0, Buy = 1, Free = 2, Debt = 3;
        public override int Seats => 6;
        public readonly int[] Cash = new int[MostSeats], At = new int[MostSeats], Jailed = new int[MostSeats], Passes = new int[MostSeats], Owner = new int[40], Houses = new int[40];
        public readonly bool[] Pledged = new bool[40], Out = new bool[MostSeats];
        public int Phase, DiceA = 1, DiceB = 1, Owed, OwedTo = -1, Want = -1, Give = -1, Money;
        private int doubles;
        // For the bots: how many turns there were, when the last offer was made, and until when nobody asks for a square again
        private int turns, offered;
        private readonly int[] rest = new int[40];

        public override void Start()
        {
            turns = 0;
            offered = -1;
            Array.Clear(rest, 0, 40);
            for (int seat = 0; seat < Seats; seat++)
            {
                Cash[seat] = In[seat] ? 1500 : 0;
                At[seat] = Jailed[seat] = Passes[seat] = 0;
                Out[seat] = !In[seat];
            }
            for (int i = 0; i < 40; i++)
            {
                Owner[i] = -1;
                Houses[i] = 0;
                Pledged[i] = false;
            }
            Over = false;
            Phase = Roll;
            Want = Give = OwedTo = -1;
            Owed = doubles = Money = 0;
            Turn = First();
            Note = $"{Who(Turn)} rolls first";
        }

        protected override void Sync(TablePack pack, int viewer)
        {
            pack.Numbers(Cash, 0, int.MaxValue);
            pack.Numbers(At, 0, 39);
            pack.Numbers(Jailed, 0, 3);
            pack.Numbers(Passes, 0, 200);
            pack.Numbers(Owner, -1, 5);
            pack.Numbers(Houses, 0, 5);
            pack.Flags(Pledged);
            pack.Flags(Out);
            pack.Number(ref Phase, 0, 3);
            pack.Number(ref DiceA, 1, 6);
            pack.Number(ref DiceB, 1, 6);
            pack.Number(ref Owed, 0, int.MaxValue);
            pack.Number(ref OwedTo, -1, 5);
            pack.Number(ref Want, -1, 39);
            pack.Number(ref Give, -1, 39);
            pack.Number(ref Money, int.MinValue, int.MaxValue);
            pack.Number(ref doubles, 0, 2);
        }

        public override bool Waiting(int seat) => !Over && (Want >= 0 ? seat == Owner[Want] : seat == Turn);

        private static IEnumerable<int> Group(int group) => Enumerable.Range(0, 40).Where(i => Squares[i].group == group);
        public bool Whole(int square, int seat) => Group(Squares[square].group).All(i => Owner[i] == seat);
        private bool Built(int square) => Squares[square].kind == Square.Street && Group(Squares[square].group).Any(i => Houses[i] > 0);

        public bool CanBuild(int square, int seat) => Squares[square].kind == Square.Street && Owner[square] == seat && Whole(square, seat) && Houses[square] < 5 && Cash[seat] >= Squares[square].build &&
            Group(Squares[square].group).All(i => !Pledged[i] && Houses[i] >= Houses[square]);
        public bool CanSell(int square, int seat) => Owner[square] == seat && Houses[square] > 0 && Group(Squares[square].group).All(i => Houses[i] <= Houses[square]);
        public static int Unpledge(int square) => Squares[square].price * 11 / 20;
        public bool CanPledge(int square, int seat) => Owner[square] == seat && !Built(square) && (!Pledged[square] || Cash[seat] >= Unpledge(square));
        public bool CanTrade(int square) => square >= 0 && square < 40 && Owner[square] >= 0 && !Built(square);

        public int Rent(int square, int dice)
        {
            Deed deed = Squares[square];
            int owner = Owner[square];
            if (owner < 0 || Pledged[square])
                return 0;
            int count = Group(deed.group).Count(i => Owner[i] == owner);
            if (deed.kind == Square.Rail)
                return 25 << count - 1;
            if (deed.kind == Square.Power)
                return dice * (count == 2 ? 10 : 4);
            return deed.rent[Houses[square]] * (Houses[square] == 0 && Whole(square, owner) ? 2 : 1);
        }

        private bool Pay(int from, int to, int amount)
        {
            if (Cash[from] < amount)
            {
                Owed = amount;
                OwedTo = to;
                Phase = Debt;
                Note += $". Sell or mortgage to pay {amount}";
                return false;
            }
            Cash[from] -= amount;
            if (to >= 0)
                Cash[to] += amount;
            return true;
        }

        private void Lock(int seat)
        {
            At[seat] = 10;
            Jailed[seat] = 3;
            doubles = 0;
            Phase = Free;
        }

        private void Go(int seat, int square)
        {
            if (square < At[seat])
            {
                Cash[seat] += 200;
                Note += ", got 200 for passing Go";
            }
            At[seat] = square;
            Land(seat);
        }

        private void Land(int seat)
        {
            int square = At[seat];
            Deed deed = Squares[square];
            Phase = Free;
            switch (deed.kind)
            {
                case Square.Street:
                case Square.Rail:
                case Square.Power:
                    if (Owner[square] < 0)
                    {
                        Note += $" and landed on {deed.name}";
                        Phase = Buy;
                    }
                    else if (Owner[square] != seat)
                    {
                        int rent = Rent(square, DiceA + DiceB);
                        Note += rent > 0 ? $", {rent} rent to {Who(Owner[square])} for {deed.name}" : $" and landed on {deed.name}, mortgaged";
                        Pay(seat, Owner[square], rent);
                    }
                    else
                        Note += $" and is home at {deed.name}";
                    break;
                case Square.Tax:
                    Note += $", {deed.name}: pay {deed.price}";
                    Pay(seat, -1, deed.price);
                    break;
                case Square.GoToJail:
                    Note += " and goes to Jail";
                    Lock(seat);
                    break;
                case Square.Chance:
                    Read(seat, chances[Luck.Next(chances.Length)]);
                    break;
                case Square.Chest:
                    Read(seat, chests[Luck.Next(chests.Length)]);
                    break;
                case Square.Jail:
                    Note += " and is just visiting Jail";
                    break;
                default:
                    Note += $" and is at {deed.name}";
                    break;
            }
        }

        private void Read(int seat, (string text, char what, int amount) card)
        {
            Note += $", {Squares[At[seat]].name}: {card.text}";
            int houses = Enumerable.Range(0, 40).Where(i => Owner[i] == seat).Sum(i => Houses[i] == 5 ? 0 : Houses[i]), hotels = Enumerable.Range(0, 40).Count(i => Owner[i] == seat && Houses[i] == 5);
            switch (card.what)
            {
                case 'g':
                    Go(seat, card.amount);
                    break;
                case 'b':
                    At[seat] = (At[seat] - card.amount + 40) % 40;
                    Land(seat);
                    break;
                case 'j':
                    Lock(seat);
                    break;
                case 'f':
                    Passes[seat]++;
                    break;
                case 'h':
                    int fix = houses * card.amount + hotels * (card.amount + 75);
                    Note += $", {fix} in total";
                    Pay(seat, -1, fix);
                    break;
                case 'm':
                    if (card.amount > 0)
                        Cash[seat] += card.amount;
                    else
                        Pay(seat, -1, -card.amount);
                    break;
                case 'e':
                    for (int other = 0; other < Seats; other++)
                    {
                        if (other == seat || Out[other])
                            continue;
                        // Paying everyone never puts anyone in debt, they just give what they have
                        int from = card.amount > 0 ? other : seat, amount = Math.Min(Math.Abs(card.amount), Cash[from]);
                        Pay(from, from == seat ? other : seat, amount);
                    }
                    break;
            }
        }

        private void End()
        {
            doubles = 0;
            turns++;
            Turn = After(Turn, seat => !Out[seat]);
            Phase = Roll;
            Note += Jailed[Turn] > 0 ? $". {Who(Turn)} is in Jail and needs a double" : $". {Who(Turn)} to roll";
        }

        // Never hides what the player whose turn it is still has to deal with
        private void Did(int seat, string text)
        {
            if (seat == Turn || Phase == Roll)
                Note = text + (Phase == Debt ? $". {Who(Turn)} has to pay {Owed}" : Phase == Roll ? $". {Who(Turn)} to roll" : "");
        }

        /// <summary>After a double you roll again.</summary>
        public bool Again => doubles > 0;

        private void Bankrupt(int seat, int to)
        {
            int cash = Cash[seat];
            for (int i = 0; i < 40; i++)
            {
                if (Owner[i] != seat)
                    continue;
                cash += Houses[i] * Squares[i].build / 2;
                Houses[i] = 0;
                Owner[i] = to;
                Pledged[i] &= to >= 0;
            }
            if (to >= 0)
            {
                Cash[to] += cash;
                Passes[to] += Passes[seat];
            }
            Cash[seat] = Passes[seat] = Owed = 0;
            OwedTo = Want = Give = -1;
            Money = 0;
            Out[seat] = true;
            int[] left = Enumerable.Range(0, Seats).Where(one => !Out[one]).ToArray();
            if (left.Length == 1)
            {
                Win(left[0], ", everyone else is bankrupt");
                return;
            }
            Note = $"{Who(seat)} is bankrupt" + (to >= 0 ? $", {Who(to)} gets everything" : "");
            End();
        }

        private string Deal(int owner) => $"{Squares[Want].name}{(Money < 0 ? $" and {-Money}" : "")} from {Who(owner)} for {(Give >= 0 ? Squares[Give].name + (Money > 0 ? $" and {Money}" : "") : Money > 0 ? Money.ToString() : "nothing")}";

        public override bool Act(int seat, int kind, int a, int b)
        {
            if (Over || Out[seat])
                return false;
            bool square = a >= 0 && a < 40;
            if (kind == 10)
            {
                if (seat != Turn || Phase != Debt)
                    return false;
                Bankrupt(seat, OwedTo);
                return true;
            }

            if (Want >= 0)
            {
                int owner = Owner[Want];
                if (kind == 13 && (seat == owner || seat == Turn))
                    Did(Turn, seat == owner ? $"{Who(seat)} said no to the trade" : $"{Who(seat)} took back the offer");
                else if (kind == 12 && seat == owner && Cash[Turn] >= Money && Cash[seat] >= -Money)
                {
                    Cash[Turn] -= Money;
                    Cash[seat] += Money;
                    Owner[Want] = Turn;
                    if (Give >= 0)
                        Owner[Give] = seat;
                    Did(Turn, $"{Who(Turn)} got {Deal(seat)}");
                }
                else
                    return false;
                Want = Give = -1;
                Money = 0;
                return true;
            }

            if (kind == 4 && square && Phase != Debt && CanBuild(a, seat))
            {
                Cash[seat] -= Squares[a].build;
                Houses[a]++;
                Did(seat, $"{Who(seat)} built on {Squares[a].name}");
                return true;
            }
            if (kind == 5 && square && CanSell(a, seat))
            {
                Cash[seat] += Squares[a].build / 2;
                Houses[a]--;
                Did(seat, $"{Who(seat)} sold a building on {Squares[a].name}");
                return true;
            }
            if (kind == 6 && square && CanPledge(a, seat))
            {
                Cash[seat] += Pledged[a] ? -Unpledge(a) : Squares[a].price / 2;
                Pledged[a] = !Pledged[a];
                Did(seat, $"{Who(seat)} {(Pledged[a] ? "mortgaged" : "bought back")} {Squares[a].name}");
                return true;
            }
            if (seat != Turn)
                return false;

            if (kind == 11 && CanTrade(a & 63) && Owner[a & 63] != seat && a >= 0)
            {
                int give = (a >> 6) - 1;
                if (give >= 0 && (!CanTrade(give) || Owner[give] != seat) || give >= 40 || b > Cash[seat] || b < -Cash[Owner[a & 63]])
                    return false;
                Want = a & 63;
                Give = give;
                Money = b;
                offered = turns;
                rest[Want] = turns + Playing * 5;
                Note = $"{Who(seat)} wants {Deal(Owner[Want])}";
                return true;
            }

            if (Phase == Free && Again && kind == 0)
                Phase = Roll;
            switch (Phase)
            {
                case Roll:
                    if (Jailed[seat] > 0 && (kind == 7 && Cash[seat] >= 50 || kind == 8 && Passes[seat] > 0))
                    {
                        if (kind == 7)
                            Cash[seat] -= 50;
                        else
                            Passes[seat]--;
                        Jailed[seat] = 0;
                        Did(seat, $"{Who(seat)} {(kind == 7 ? "paid 50" : "used a card")} and left Jail");
                        return true;
                    }
                    if (kind != 0)
                        return false;
                    DiceA = Luck.Next(6) + 1;
                    DiceB = Luck.Next(6) + 1;
                    bool twins = DiceA == DiceB;
                    Note = $"{Who(seat)} rolled {DiceA + DiceB}" + (twins ? " with a double" : "");
                    if (Jailed[seat] > 0)
                    {
                        Jailed[seat]--;
                        if (!twins && Jailed[seat] > 0)
                        {
                            Note += " and stays in Jail";
                            Phase = Free;
                            return true;
                        }
                        Note += twins ? ", left Jail" : ", third try, pays 50 to leave Jail";
                        // Third try, so the way out is paid for even if that takes a sale
                        if (!twins && !Pay(seat, -1, 50))
                        {
                            Jailed[seat] = 1;
                            return true;
                        }
                        Jailed[seat] = 0;
                    }
                    else if (twins && ++doubles == 3)
                    {
                        Note += ", third double in a row, off to Jail";
                        Lock(seat);
                        return true;
                    }
                    else if (!twins)
                        doubles = 0;
                    Go(seat, (At[seat] + DiceA + DiceB) % 40);
                    return true;
                case Buy:
                    if (kind == 1 && Cash[seat] >= Squares[At[seat]].price)
                    {
                        Cash[seat] -= Squares[At[seat]].price;
                        Owner[At[seat]] = seat;
                        Note = $"{Who(seat)} bought {Squares[At[seat]].name}";
                    }
                    else if (kind != 2)
                        return false;
                    else
                        Note = $"{Who(seat)} did not buy {Squares[At[seat]].name}";
                    Phase = Free;
                    return true;
                case Debt:
                    if (kind != 9 || Cash[seat] < Owed)
                        return false;
                    Phase = Free;
                    Pay(seat, OwedTo, Owed);
                    Note = $"{Who(seat)} paid {Owed}" + (OwedTo >= 0 ? $" to {Who(OwedTo)}" : "");
                    Owed = 0;
                    OwedTo = -1;
                    if (Jailed[seat] > 0)
                    {
                        // The third try in Jail had to be paid for first, now the roll counts
                        Jailed[seat] = 0;
                        Note += " and left Jail";
                        Go(seat, (At[seat] + DiceA + DiceB) % 40);
                    }
                    return true;
                default:
                    if (kind != 3)
                        return false;
                    if (doubles > 0)
                    {
                        Phase = Roll;
                        Note += $". {Who(seat)} rolls again";
                    }
                    else
                        End();
                    return true;
            }
        }

        public override void Idle(int seat)
        {
            if (Want >= 0)
                Act(seat, 13, 0, 0);
            else if (Phase == Debt)
                Act(seat, Cash[seat] >= Owed ? 9 : 10, 0, 0);
            else
                Act(seat, Phase == Roll ? 0 : Phase == Buy ? 2 : 3, 0, 0);
        }

        public override void Think(int seat)
        {
            bool[] rested = offered == turns ? null : rest.Select(until => until <= turns).ToArray();
            Search<MonopolyRules>(seat, (view, luck) => TableBots.Monopoly(view, seat, rested, luck));
        }
    }
}
