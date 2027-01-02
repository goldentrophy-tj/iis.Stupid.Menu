/*
 * ii's Stupid Menu  Modules/Classes/Tables/TableBoards.cs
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

using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Tables
{
    /// <summary>How each game looks on the table, and what your hands do in it.</summary>
    public sealed partial class GameTable
    {
        private const float Cell = TableArt.Cell, Sea = TableArt.Sea, Top = 0.0035f, Felt = -0.0005f;
        private static readonly string[] promotions = { "Knight", "Bishop", "Rook", "Queen" };
        private int promotion = 3, raise, picked = -1, offered = -1, money;
        private bool trading;

        /// <summary>Whether others can see what you are holding.</summary>
        private bool Shares => !(shown is BattleshipRules);

        private void Forget()
        {
            promotion = 3;
            raise = money = 0;
            picked = offered = -1;
            trading = false;
            ForgetCasino();
        }

        private int HeldThing => grips[0].id >= 0 ? grips[0].id : grips[1].id;
        private static Vector3 Square(int square, float height = Top) => new Vector3((square % 8 - 3.5f) * Cell, height, (square / 8 - 3.5f) * Cell);
        private static readonly Vector3 half = new Vector3(Cell * 0.46f, 0.014f, Cell * 0.46f);

        private string Draw(string text)
        {
            switch (shown)
            {
                case ChessRules chess:
                    return DrawChess(chess);
                case CheckersRules checkers:
                    return DrawCheckers(checkers);
                case ConnectRules connect:
                    return DrawConnect(connect);
                case ReversiRules reversi:
                    return DrawReversi(reversi, text);
                case BattleshipRules battleship:
                    return DrawBattleship(battleship, text);
                case MonopolyRules monopoly:
                    return DrawMonopoly(monopoly, text);
                case UnoRules uno:
                    return DrawUno(uno);
                case BlackjackRules blackjack:
                    return DrawBlackjack(blackjack);
                case PokerRules poker:
                    return DrawPoker(poker, text);
                case FishRules fish:
                    return DrawFish(fish, text);
                case DeckRules deck:
                    return DrawDeck(deck, text);
                case TowerRules game:
                    return DrawTower(game);
                case ArmyRules game:
                    return DrawArmies(game);
                case DigitalRules digital:
                    return DrawDigital(digital);
                case CasinoRules casino:
                    return DrawCasino(casino, text);
            }
            return null;
        }

        /// <summary>Written under the name of a seat.</summary>
        private string Extra(int seat)
        {
            switch (shown)
            {
                case ChessRules _:
                    return seats[1 - seat] == -1 ? "" : seat == 0 ? "\nWhite" : "\nBlack";
                case MonopolyRules monopoly:
                    return monopoly.Out[seat] ? "\nBankrupt" : $"\n{monopoly.Cash[seat]}" + (monopoly.Jailed[seat] > 0 ? ", in Jail" : "");
                case UnoRules uno:
                    return seat == Seat ? "" : uno.Hand[seat].Count == 1 ? uno.Called[seat] ? "\nUno!" : "\n1 card" : $"\n{uno.Hand[seat].Count} cards";
                case BlackjackRules blackjack:
                    return Stake(blackjack, seat);
                case PokerRules poker:
                    if (!poker.In[seat])
                        return "";
                    if (poker.Hand[seat].Count == 0)
                        return "\nOut of chips";
                    return (poker.Chips[seat] == 0 && poker.Turn >= 0 ? "\nAll in" : $"\n{poker.Chips[seat]}") + (poker.Folded[seat] ? ", folded" : poker.Bet[seat] > 0 ? $", bet {poker.Bet[seat]}" : "");
                case FishRules fish:
                    return $"\n{fish.Books[seat]} set" + (fish.Books[seat] == 1 ? "" : "s");
                case ReversiRules reversi:
                    return $"\n{reversi.Count(seat)} {(seat == 0 ? "black" : "white")}";
                case ConnectRules _:
                    return seat == 0 ? "\nRed" : "\nYellow";
                case TowerRules game:
                    return game.In[seat] ? $"\n{game.Placed[seat]} placed" : "\nOut";
                case ArmyRules game:
                    return $"\n{game.Won[seat]} won" + (game.Phase == ArmyRules.Placing && game.Ready[seat] ? ", ready" : "");
                case DigitalRules digital:
                    return $"\n{DigitalRules.Money(digital.Chips)} chips";
                case CasinoRules casino:
                    return CasinoExtra(casino, seat);
                default:
                    return "";
            }
        }

        private void GiveUp()
        {
            if (Seat >= 0 && !shown.Over)
                Careful(3, "Give Up", () => Act(1));
        }

        private void Marks(int from, int to)
        {
            if (from >= 0)
                view.Put(500, "glowlast", Square(from, 0.004f));
            if (to >= 0)
                view.Put(501, "glowlast", Square(to, 0.004f));
        }

        private void Targets(List<int> squares)
        {
            foreach (int square in squares)
            {
                view.Put(600 + square, "glowmove", Square(square, 0.0045f));
                view.Spot(square, Square(square), half, false);
            }
        }

        private string DrawChess(ChessRules game)
        {
            view.Put(900, "squares0", Vector3.zero);
            Marks(game.From, game.To);
            for (int side = 0; side < 2; side++)
                if (game.Check(side))
                    view.Put(502 + side, "glowcheck", Square(Array.IndexOf(game.Board, side * 6 + 6), 0.004f));
            for (int i = 0; i < 64; i++)
                if (game.Board[i] != 0)
                    view.Put(i, "chess" + game.Board[i], Square(i), Quaternion.Euler(0f, ChessRules.SideOf(game.Board[i]) * 180f, 0f), !game.Over && game.Turn == Playing && ChessRules.SideOf(game.Board[i]) == game.Turn ? 0.05f : 0f);
            if (HeldThing >= 0 && HeldThing < 64)
            {
                List<int> moves = game.Moves(HeldThing);
                Targets(moves);
                foreach (int square in moves.Where(square => game.Board[square] != 0))
                    view.Put(700 + square, "glowring", Square(square, 0.0045f), size: 0.66f);
            }
            if (Seat >= 0 && !game.Over)
                Button(0, "Pawn To " + promotions[promotion], () => { promotion = (promotion + 1) % 4; dirty = true; });
            GiveUp();
            return Seat >= 0 && !game.Over && seats[1 - Seat] == -1 ? game.Note + ". You play both sides" : null;
        }

        private string DrawCheckers(CheckersRules game)
        {
            view.Put(900, "squares1", Vector3.zero);
            Marks(game.From, game.To);
            bool turn = !game.Over && game.Turn == Playing, must = false;
            for (int i = 0; i < 64; i++)
            {
                if (game.Board[i] == 0)
                    continue;
                List<int> moves = turn && CheckersRules.SideOf(game.Board[i]) == game.Turn ? game.Moves(i) : new List<int>();
                view.Put(i, "man" + game.Board[i], Square(i), null, moves.Count > 0 ? 0.05f : 0f);
                if (!moves.Any(to => Mathf.Abs(to - i) > 9))
                    continue;
                must = true;
                view.Put(700 + i, "glowring", Square(i, 0.0045f), size: 0.66f);
            }
            if (HeldThing >= 0 && HeldThing < 64)
                Targets(game.Moves(HeldThing));
            GiveUp();
            if (!turn)
                return null;
            return (seats[1 - Seat] == -1 ? game.Note : game.Turn == 0 ? "Your turn, you are red" : "Your turn, you are black") + (must ? "\nYou have to jump with a piece in a green ring" : "");
        }

        private static Vector3 Slot(int cell) => new Vector3((cell % 7 - 3) * TableArt.FrameCell, TableArt.FrameBottom + (cell / 7 + 0.5f) * TableArt.FrameCell, 0f);

        private string DrawConnect(ConnectRules game)
        {
            view.Put(900, "frame", Vector3.zero);
            bool turn = !game.Over && game.Turn == Playing;
            for (int i = 0; i < 42; i++)
                if (game.Board[i] != 0)
                    view.Put(i, "disc" + game.Board[i], Slot(i), from: Slot(i % 7 + 42));
            foreach (int cell in game.Over ? game.Four() : new List<int> { game.To })
                if (cell >= 0)
                    view.Put(500 + cell, "framering", Slot(cell));
            for (int column = 0; turn && column < 7; column++)
                if (game.Board[35 + column] == 0)
                {
                    Vector3 above = Slot(column + 42);
                    view.Put(700 + column, "glowmove", above, Quaternion.Euler(90f, 0f, 0f));
                    view.Spot(column, above, new Vector3(TableArt.FrameCell * 0.43f, TableArt.FrameCell * 0.5f, 0.045f), true);
                }
            // The 0 keeps the disc to carry apart from the ones in the frame, those only ever fall down their column
            if (game.Turn == 0 || game.Turn == 1)
                view.Put(800 + game.Turn, "disc0" + (game.Turn + 1), SeatTurn(seats[game.Turn] != -1 ? game.Turn : 1 - game.Turn) * new Vector3(0.33f, 0.026f, -0.2f), null, turn ? 0.08f : 0f);
            GiveUp();
            return turn ? game.Note + ". Touch a green dot or carry a disc there" : null;
        }

        private string DrawReversi(ReversiRules game, string text)
        {
            bool turn = !game.Over && game.Turn == Playing;
            view.Put(900, "lawn", Vector3.zero);
            for (int i = 0; i < 64; i++)
            {
                if (game.Board[i] != 0)
                {
                    Quaternion side = Quaternion.Euler(game.Board[i] == 1 ? 0f : 180f, 0f, 0f);
                    // High enough that the edge stays above the board while it turns over
                    if (view.Find(i) is TableView.Thing stone && stone.look == "stone" && stone.turn != side)
                        stone.transform.localPosition += Vector3.up * 0.09f;
                    view.Put(i, "stone", Square(i, 0.0085f), side, from: Square(i, 0.1f));
                }
                else if (turn && game.Flips(i, game.Turn).Count > 0)
                {
                    view.Put(600 + i, "glowmove", Square(i, 0.0045f));
                    view.Spot(i, Square(i), half, true);
                }
            }
            if (game.To >= 0)
                view.Put(501, "glowlast", Square(game.To, 0.0036f));
            // The whole board is one touch, so a hand sliding over it does not press every dot it meets
            if (Seat >= 0)
                view.Spot(-1, Vector3.up * Top, new Vector3(Cell * 4.2f, half.y, Cell * 4.2f), true);
            GiveUp();
            return turn ? text + ". Touch a green dot" : null;
        }

        #region Battleship

        private static readonly Vector3 ownSea = new Vector3(0f, 0.01f, -0.25f), farSea = new Vector3(0f, 0.207f, 0.1f);
        private static readonly Quaternion upright = Quaternion.Euler(-68f, 0f, 0f);
        private static Vector3 Wave(int cell, float height = 0.002f) => new Vector3((cell % 10 - 4.5f) * Sea, height, (cell / 10 - 4.5f) * Sea);

        private bool Along(int ship) => Mathf.Abs((view.Find(ship).transform.localRotation * Vector3.right).z) > 0.7f;

        // You see your own ships lying in front of you and what you shot at standing behind them, like in the real game
        private string DrawBattleship(BattleshipRules game, string text)
        {
            int seat = Seat >= 0 ? Seat : panelSeat;
            Quaternion side = SeatTurn(seat);
            for (int which = 0; which < 2; which++)
            {
                int whose = which == 0 ? seat : 1 - seat;
                Vector3 center = which == 0 ? ownSea : farSea;
                Quaternion lean = which == 0 ? Quaternion.identity : upright;
                Vector3 On(Vector3 local) => side * (center + lean * local);
                view.Put(900 + which, "sea" + which, side * center, side * lean);
                if (game.Last >= 0 && whose == game.Turn)
                    view.Put(500, "glowlast", On(Wave(game.Last, 0.003f)), side * lean, size: Sea * 0.95f / Cell);

                HashSet<int> decks = new HashSet<int>();
                for (int ship = whose * 5; ship < whose * 5 + 5; ship++)
                {
                    int cell = game.Cells[ship], length = BattleshipRules.Lengths[ship % 5];
                    if (cell < 0)
                        continue;
                    decks.UnionWith(BattleshipRules.Covered(ship, cell, game.Along[ship]));
                    bool along = game.Along[ship], move = game.Placing && whose == Seat && !game.Ready[whose];
                    Vector3 middle = (Wave(cell) + Wave(cell + (length - 1) * (along ? 10 : 1))) * 0.5f;
                    view.Put(ship, "ship" + ((length - 1) * 10 + (game.Sunk[ship] ? 1 : 0)), On(middle), side * lean * Quaternion.Euler(0f, along ? -90f : 0f, 0f), move ? 0.06f : 0f);
                }
                for (int cell = 0; cell < 100; cell++)
                {
                    int shot = game.Shots[whose][cell];
                    if (shot > 0)
                        view.Put(1000 + which * 100 + cell, "peg" + (shot - 1), On(Wave(cell, decks.Contains(cell) ? 0.014f : 0.002f)), side * lean, from: side * new Vector3(0f, 0.4f, -0.1f));
                    else if (which == 1 && !game.Placing && !game.Over && game.Turn == Seat && Seat >= 0)
                        view.Spot(cell, On(Wave(cell)), new Vector3(Sea * 0.46f, 0.012f, Sea * 0.46f), true, side * lean);
                }
            }
            // Their name at the seat is hidden behind the upright board
            view.Label(side * new Vector3(0f, 0.445f, 0.19f), $"{Name(1 - seat)}'s ships", 0.28f, game.Waiting(1 - seat) ? new Color(1f, 0.9f, 0.35f) : Color.white);
            if (game.Over)
                return null;
            if (!game.Placing)
            {
                GiveUp();
                return game.Turn == Seat ? text + ". Touch the upright board to shoot" : game.Last >= 0 ? text + $". {Name(game.Turn)} shoots now" : null;
            }
            if (Seat < 0)
                return "The players are placing their ships";
            if (game.Ready[Seat])
                return $"Waiting for {Name(1 - Seat)}";
            Button(0, "Ready", () => Act(5), true);
            Button(1, "Random", () => Act(4));
            return "Move your ships with trigger, A or X turns one. Then press Ready";
        }

        #endregion

        #region Monopoly

        private static Vector3 Lot(int square, float inward, float across = 0f)
        {
            int along = square % 10;
            const float edge = TableArt.Town * 0.5f, lot = TableArt.Lot;
            float x = along == 0 ? edge - lot * 0.8f : edge - lot * 1.6f - (along - 0.5f) * lot;
            return Quaternion.Euler(0f, square / 10 * 90f, 0f) * new Vector3(x + across, Top, inward - edge);
        }

        // The corner of the Jail has a strip for visitors around the cell
        private static Vector3 InJail(int spot, bool alone) => Lot(10, TableArt.Lot * 1.02f + (alone ? 0f : (spot / 2 - 1) * 0.024f), 0.0135f + (alone ? 0f : (spot % 2 - 0.5f) * 0.03f));
        private static Vector3 Visiting(int spot) => spot < 3 ? Lot(10, 0.014f, spot == 0 ? -0.003f : spot == 1 ? 0.029f : -0.035f) : Lot(10, 0.04f + (spot - 3) * 0.024f, -0.035f);

        private string DrawMonopoly(MonopolyRules game, string text)
        {
            const float lot = TableArt.Lot;
            if (trading && (picked < 0 || game.Turn != Seat || game.Want >= 0 || !game.CanTrade(picked) || game.Owner[picked] == Seat))
            {
                trading = false;
                offered = -1;
            }
            view.Put(900, "town", Vector3.up * 0.002f);
            for (int i = 0; i < 40; i++)
            {
                Quaternion side = Quaternion.Euler(0f, i / 10 * 90f, 0f);
                view.Spot(i, Lot(i, lot * 0.8f), new Vector3(i % 10 == 0 ? lot * 0.75f : lot * 0.46f, 0.014f, lot * 0.75f), true, side);
                if (game.Owner[i] >= 0)
                    view.Put(1100 + i, "flag" + (game.Pledged[i] ? 9 : game.Owner[i]), Lot(i, -0.0065f) + Vector3.down * 0.002f, side);
                if (game.Houses[i] == 5)
                    view.Put(1200 + i * 5, "house5", Lot(i, lot * 1.42f), side);
                else
                    for (int house = 0; house < game.Houses[i]; house++)
                        view.Put(1200 + i * 5 + house, "house1", Lot(i, lot * 1.42f, (house - 1.5f) * 0.0135f), side);
            }
            int[] marked = { picked, offered, game.Want, game.Give };
            for (int i = 0; i < marked.Length; i++)
                if (marked[i] >= 0 && Array.IndexOf(marked, marked[i]) == i)
                {
                    bool corner = marked[i] % 10 == 0;
                    view.Put(1500 + i, corner ? "glowlast" : "glowlot", Lot(marked[i], lot * 0.8f) + Vector3.up * 0.0008f, Quaternion.Euler(0f, marked[i] / 10 * 90f, 0f), size: corner ? lot * 1.6f / Cell : 1f);
                }

            for (int seat = 0; seat < game.Seats; seat++)
                if (game.In[seat] && !game.Out[seat])
                {
                    int[] here = Enumerable.Range(0, game.Seats).Where(other => game.In[other] && !game.Out[other] && game.At[other] == game.At[seat] && game.Jailed[other] > 0 == game.Jailed[seat] > 0).ToArray();
                    int spot = Array.IndexOf(here, seat);
                    bool alone = here.Length == 1;
                    Vector3 stand = game.Jailed[seat] > 0 ? InJail(spot, alone) : game.At[seat] == 10 ? Visiting(spot) : Lot(game.At[seat], lot * (alone ? 0.75f : 0.4f + spot / 2 * 0.42f), alone ? 0f : (spot % 2 - 0.5f) * 0.03f);
                    view.Put(seat, "token" + seat, stand, size: alone && game.At[seat] != 10 ? 1.25f : 1f);
                    view.Put(1600 + seat, "flag" + seat, SeatTurn(seat) * new Vector3(0f, Felt, -0.5f), SeatTurn(seat), size: 1.6f);
                }
            Quaternion front = SeatTurn(Seat >= 0 ? Seat : panelSeat);
            view.Put(910, "die" + game.DiceA, front * new Vector3(-0.03f, Top, -0.18f), front * Quaternion.Euler(0f, 20f + game.DiceA * 31f, 0f));
            view.Put(911, "die" + game.DiceB, front * new Vector3(0.03f, Top, -0.17f), front * Quaternion.Euler(0f, -10f - game.DiceB * 23f, 0f));

            MonopolyRules.Deed deed = picked >= 0 ? MonopolyRules.Squares[picked] : null;
            int about = picked >= 0 ? picked : game.Want >= 0 ? game.Want : game.Phase == MonopolyRules.Buy && game.Turn >= 0 ? game.At[game.Turn] : -1;
            if (about >= 0)
                view.Label(front * new Vector3(0f, 0.075f, -0.07f), Describe(game, about, MonopolyRules.Squares[about]), 0.2f, ToyKit.Rgb(24, 28, 30));
            if (Seat < 0 || !game.In[Seat] || game.Out[Seat] || game.Over)
                return null;

            if (game.Want >= 0)
            {
                if (game.Owner[game.Want] == Seat)
                {
                    Button(0, "Accept", () => Act(12), true);
                    Button(1, "Refuse", () => Act(13));
                }
                else if (game.Turn == Seat)
                    Button(0, "Take Back", () => Act(13));
                return null;
            }

            if (trading)
            {
                money = Mathf.Clamp(money, -game.Cash[game.Owner[picked]], game.Cash[Seat]);
                Button(0, "-100", () => { money -= 100; dirty = true; });
                Button(1, "-10", () => { money -= 10; dirty = true; });
                Button(2, "+10", () => { money += 10; dirty = true; });
                Button(3, "+100", () => { money += 100; dirty = true; });
                Button(4, "Offer", () => { Act(11, picked + (offered + 1 << 6), money); trading = false; offered = -1; dirty = true; }, true);
                Button(5, "Cancel", () => { trading = false; offered = -1; dirty = true; });
                string give = offered < 0 ? money > 0 ? money.ToString() : "nothing" : MonopolyRules.Squares[offered].name + (money > 0 ? $" and {money}" : "");
                return $"You get {deed.name}{(money < 0 ? $" and {-money}" : "")}, you give {give}{(offered < 0 ? ". Touch one of your own to add it" : "")}";
            }

            if (game.Turn == Seat)
            {
                int price = MonopolyRules.Squares[game.At[Seat]].price;
                if (game.Phase == MonopolyRules.Roll)
                {
                    Button(0, "Roll", () => Act(0), true);
                    if (game.Jailed[Seat] > 0 && game.Cash[Seat] >= 50)
                        Button(1, "Pay 50", () => Act(7));
                    if (game.Jailed[Seat] > 0 && game.Passes[Seat] > 0)
                        Button(2, "Use Card", () => Act(8));
                }
                if (game.Phase == MonopolyRules.Buy)
                {
                    Button(0, $"Buy {price}", () => Act(1), game.Cash[Seat] >= price);
                    Button(1, "Don't Buy", () => Act(2));
                }
                if (game.Phase == MonopolyRules.Free)
                    Button(0, game.Again ? "Roll Again" : "Done", () => Act(game.Again ? 0 : 3), true);
                if (game.Phase == MonopolyRules.Debt)
                {
                    Button(0, $"Pay {game.Owed}", () => Act(9), game.Cash[Seat] >= game.Owed);
                    Careful(1, "Bankrupt", () => Act(10));
                }
            }
            if (picked < 0)
                return text + (game.Turn != Seat || game.Phase == MonopolyRules.Buy ? "" : game.Phase == MonopolyRules.Debt ? ". Touch a square of yours" : ". Touch a square to see it");
            int square = picked;
            if (game.CanBuild(square, Seat) && game.Phase != MonopolyRules.Debt)
                Button(4, $"Build {deed.build}", () => Act(4, square));
            if (game.CanSell(square, Seat))
                Button(5, $"Sell {deed.build / 2}", () => Act(5, square));
            if (game.CanPledge(square, Seat))
                Button(6, game.Pledged[square] ? $"Buy Back {MonopolyRules.Unpledge(square)}" : $"Mortgage {deed.price / 2}", () => Act(6, square));
            if (game.Turn == Seat && game.CanTrade(square) && game.Owner[square] != Seat)
                Button(4, "Trade", () => { trading = true; offered = -1; money = deed.price; dirty = true; });
            Button(7, "Close", () => { picked = -1; dirty = true; });
            return null;
        }

        private string Describe(MonopolyRules game, int square, MonopolyRules.Deed deed)
        {
            switch (deed.kind)
            {
                case MonopolyRules.Square.Go:
                    return "Go\nGet 200 as you pass";
                case MonopolyRules.Square.Chest:
                case MonopolyRules.Square.Chance:
                    return $"{deed.name}\nLand here to draw a card";
                case MonopolyRules.Square.Tax:
                    return $"{deed.name}\nPay {deed.price}";
                case MonopolyRules.Square.Jail:
                    return "Jail\nLand here and you are just visiting\nGet out with a double, 50 or a card";
                case MonopolyRules.Square.Parking:
                    return "Free Parking\nNothing happens here";
                case MonopolyRules.Square.GoToJail:
                    return "Go To Jail\nYou go to Jail and get no 200";
            }
            string name = deed.name + "\n" + (game.Owner[square] < 0 ? $"For sale, {deed.price}" : $"Owned by {Name(game.Owner[square])}" + (game.Pledged[square] ? ", mortgaged" : ""));
            if (deed.kind == MonopolyRules.Square.Street)
                return $"{name}\nRent {deed.rent[0]}, whole color {deed.rent[0] * 2}\nHouses {deed.rent[1]}, {deed.rent[2]}, {deed.rent[3]}, {deed.rent[4]}\nHotel {deed.rent[5]}\nEach building costs {deed.build}";
            return name + (deed.kind == MonopolyRules.Square.Rail ? "\nRent 25, or 50, 100, 200\nwith 2, 3, 4 minecarts" : "\nRent is the roll x4, or x10 with both");
        }

        #endregion

        #region Cards

        private static int HandId(int seat, int index) => 2000 + seat * 200 + index;

        /// <summary>Your cards stand in front of you, everyone else only sees the backs.</summary>
        private void Fan(int seat, List<int> cards, float take, Vector3 from)
        {
            Quaternion side = SeatTurn(seat);
            float step = Mathf.Min(0.045f, 0.5f / Mathf.Max(1, cards.Count));
            for (int i = 0; i < cards.Count; i++)
            {
                float across = i - (cards.Count - 1) * 0.5f, bend = across / Mathf.Max(6f, cards.Count);
                view.Put(HandId(seat, i), TableArt.Card(cards[i]), side * (new Vector3(across * step, 0.105f, -0.5f) + Quaternion.Euler(-62f, 0f, 0f) * new Vector3(0f, i * 0.0011f, -bend * bend * 0.05f)), side * Quaternion.Euler(-62f, 0f, 0f) * Quaternion.Euler(0f, bend * 24f, 0f), seat == Seat ? take : 0f, from: from);
            }
        }

        private static readonly Vector3 stock = new Vector3(-0.055f, 0f, 0f);

        private void Pile(int id, int count, bool uno, Vector3 at)
        {
            for (int i = 0; i < Mathf.Min(16, (count + 3) / 4); i++)
                view.Put(id + i, TableArt.Card(TablePack.Hidden, uno), at + Vector3.up * (i * 0.0016f + 0.001f), Quaternion.Euler(0f, i * 37 % 5 - 2f, 0f));
        }

        // Your own big hand stands in rows, and what you can play sticks out
        private void UnoFan(UnoRules game, int seat)
        {
            List<int> cards = game.Hand[seat];
            Quaternion side = SeatTurn(seat), lean = Quaternion.Euler(-62f, 0f, 0f);
            bool turn = seat == Seat && !game.Over && game.Turn == seat && !game.Choosing;
            int rows = seat == Seat ? Mathf.Clamp((cards.Count + 9) / 10, 1, 3) : 1, wide = (cards.Count + rows - 1) / rows;
            float step = Mathf.Min(0.05f, 0.5f / Mathf.Max(1, wide));
            for (int i = 0; i < cards.Count; i++)
            {
                int row = i / wide, spot = i % wide, count = Mathf.Min(wide, cards.Count - row * wide);
                bool fits = turn && game.Fits(cards[i]);
                float across = spot - (count - 1) * 0.5f, bend = across / Mathf.Max(6f, wide);
                Vector3 at = new Vector3(across * step, 0.105f, -0.5f) + lean * new Vector3(0f, spot * 0.001f + row * 0.013f, (rows - 1 - row) * 0.055f - bend * bend * 0.05f + (fits ? 0.015f : 0f));
                view.Put(HandId(seat, i), TableArt.Card(cards[i], true), side * at, side * lean * Quaternion.Euler(0f, bend * 24f, 0f), turn ? 0.07f : 0f, from: stock);
            }
        }

        private string DrawUno(UnoRules game)
        {
            Pile(3500, game.Left, true, stock + Vector3.up * Felt);
            view.Put(910, "color" + game.Color, new Vector3(0.06f, 0f, 0f));
            view.Put(911, TableArt.Card(game.Top, true), new Vector3(0.06f, 0.003f, 0f), SeatTurn(panelSeat) * Quaternion.Euler(0f, 12f, 0f));
            view.Put(912, "way" + (game.Color + (game.Way > 0 ? 0 : 4)), Vector3.zero);
            view.Label(new Vector3(0f, 0.09f, 0f), game.Choosing ? "Wild" : UnoRules.Colors[game.Color], 0.24f, Color.white);
            for (int seat = 0; seat < game.Seats; seat++)
                UnoFan(game, seat);
            if (game.Over)
                return null;

            string note = Fill(game.Note) + "\n";
            bool turn = game.Turn == Seat;
            if (!turn)
                note += $"Waiting for {Name(game.Turn)}";
            if (Seat < 0 || !game.In[Seat])
                return note;
            if (turn && game.Choosing)
            {
                for (int i = 0; i < 4; i++)
                {
                    int color = i;
                    Button(i, UnoRules.Colors[i], () => Act(3, color));
                }
                return "Which color?";
            }
            if (turn)
            {
                bool any = game.Hand[Seat].Any(game.Fits);
                note += game.Drew ? "Play the card you drew, or pass" : any ? "Your turn, play a raised card or draw" : "Your turn, nothing fits, draw a card";
                if (!game.Drew && game.Hand[Seat].Contains(53) && !game.Fits(53))
                    note += $"\n+4 only works with no {UnoRules.Colors[game.Color].ToLower()} cards in your hand";
                Button(0, game.Drew ? "Pass" : "Draw", () => Act(game.Drew ? 2 : 1), !any);
                if (!game.Drew)
                    view.Spot(1, stock + Vector3.up * 0.02f, new Vector3(0.035f, 0.03f, 0.05f), true);
            }
            if (game.Hand[Seat].Count <= 2 && !game.Called[Seat])
                Button(1, "Uno!", () => Act(4), true);
            Button(2, "Catch", () => Act(5));
            return note;
        }

        private void Chips(int id, int amount, Vector3 at)
        {
            int count = 0;
            int[] worth = { 1000, 500, 100, 50, 25, 10, 5 }, looks = { 6, 5, 3, 2, 1, 0, 4 };
            for (int i = 0; i < worth.Length; i++)
                for (; amount >= worth[i] && count < 18; amount -= worth[i])
                    view.Put(id + count, "chip" + looks[i], at + Vector3.up * (count++ * 0.005f), Quaternion.Euler(0f, count * 47f, 0f));
        }

        private static string Stake(BlackjackRules game, int seat)
        {
            if (!game.In[seat])
                return "\nnext round";
            int bet = game.Bet[seat], points = PlayingCards.Points(game.Hand[seat]), won = game.Paid(seat) - bet;
            if (bet <= 0)
                return $"\n{game.Chips[seat]}" + (bet == 0 ? ", sitting out" : "");
            return $"\n{game.Chips[seat]}, " + (game.Phase < 2 ? $"bet {bet}" : won > 0 ? $"won {won}" : won < 0 ? $"lost {-won}" : "tie, bet back")
                + (points == 0 ? "" : points > 21 ? $"\nover with {points}" : BlackjackRules.Natural(game.Hand[seat]) ? "\nblackjack" : $"\n{points} points");
        }

        private string DrawBlackjack(BlackjackRules game)
        {
            Quaternion mine = SeatTurn(panelSeat);
            Vector3 shoe = mine * new Vector3(0.18f, Felt, 0.02f);
            float step = Mathf.Min(0.05f, 0.25f / Mathf.Max(1, game.Dealer.Count));
            Pile(3500, 52, false, shoe);
            for (int i = 0; i < game.Dealer.Count; i++)
                view.Put(3400 + i, TableArt.Card(game.Dealer[i]), mine * new Vector3((i - (game.Dealer.Count - 1) * 0.5f) * step - 0.03f, 0.001f + i * 0.001f, 0.01f), mine, from: shoe);
            if (game.Dealer.Count > 0)
                view.Label(mine * new Vector3(-0.03f, 0.1f, 0f), $"Dealer {PlayingCards.Points(game.Dealer.Where(card => card < 52).ToList())}", 0.2f, Color.white);
            for (int seat = 0; seat < game.Seats; seat++)
            {
                Quaternion side = SeatTurn(seat);
                for (int i = 0; i < game.Hand[seat].Count; i++)
                    view.Put(HandId(seat, i), TableArt.Card(game.Hand[seat][i]), side * new Vector3((i - (game.Hand[seat].Count - 1) * 0.5f) * 0.03f, 0.001f + i * 0.001f, -0.36f - i * 0.004f), side, from: shoe);
                Chips(4000 + seat * 20, game.Bet[seat], side * new Vector3(0f, Felt, -0.255f));
            }
            int me = Seat;
            if (me < 0)
                return null;
            if (!game.In[me])
                return "You're in from the next round";
            if (game.Phase == 0 && game.Bet[me] < 0)
            {
                int[] bets = { 10, 50, 100 };
                for (int i = 0; i < 3; i++)
                {
                    int bet = bets[i];
                    if (game.Chips[me] >= bet)
                        Button(i, $"Bet {bet}", () => Act(0, bet));
                }
                Button(3, "All In", () => Act(0, game.Chips[me]));
                Button(4, "Sit Out", () => Act(0, 0));
            }
            else if (game.Phase == 0)
                return "Waiting for the other bets";
            if (game.Phase == 1 && game.Turn == me)
            {
                Button(0, "Hit", () => Act(1));
                Button(1, "Stand", () => Act(2));
                if (game.Hand[me].Count == 2 && game.Chips[me] >= game.Bet[me])
                    Button(2, "Double", () => Act(3));
                return "Your turn: get closer to 21 than the dealer";
            }
            return null;
        }

        private string DrawPoker(PokerRules game, string text)
        {
            Quaternion mine = SeatTurn(panelSeat);
            Vector3 deck = mine * new Vector3(0f, Felt, 0.14f);
            Pile(3500, 40, false, deck);
            for (int i = 0; i < game.Board.Count; i++)
                view.Put(3400 + i, TableArt.Card(game.Board[i]), mine * new Vector3((i - 2f) * 0.077f, 0.0005f, 0f), mine, from: deck);
            if (game.Turn >= 0)
            {
                view.Label(mine * new Vector3(0f, 0.19f, 0.14f), $"Pot {game.Pot}", 0.22f, Color.white);
                Chips(4200, game.Pot, mine * new Vector3(0f, Felt, -0.2f));
            }
            for (int seat = 0; seat < game.Seats; seat++)
            {
                if (!game.In[seat])
                    continue;
                Quaternion side = SeatTurn(seat);
                if (seat == Seat && !game.Folded[seat])
                    Fan(seat, game.Hand[seat], 0f, deck);
                else
                    for (int i = 0; i < game.Hand[seat].Count && !game.Folded[seat]; i++)
                        view.Put(HandId(seat, i), TableArt.Card(game.Hand[seat][i]), side * new Vector3((i - 0.5f) * (game.Shown ? 0.076f : 0.045f), 0.001f + i * 0.001f, -0.42f), side, from: deck);
                Chips(4000 + seat * 20, game.Bet[seat], side * new Vector3(-0.09f, Felt, -0.32f));
                if (seat == game.Button)
                    view.Put(920, "button", side * new Vector3(0.1f, Felt, -0.34f), mine);
            }
            int me = Seat;
            if (me >= 0 && !game.In[me])
                return text + ". You're in from the next game";
            if (me < 0 || game.Turn != me)
            {
                raise = 0;
                return null;
            }

            int all = game.Bet[me] + game.Chips[me], least = Mathf.Min(all, game.High + game.Raise), call = Mathf.Min(game.High - game.Bet[me], game.Chips[me]);
            raise = Mathf.Clamp(raise, least, all);
            if (call > 0)
                Button(0, "Fold", () => Act(0));
            Button(1, call > 0 ? $"Call {call}" : "Check", () => Act(1), true);
            text += ". Your turn";
            if (!game.CanRaise(me))
                return text;
            Button(3, "All In", () => { Act(2, all); raise = 0; });
            if (least == all)
                return text;
            Button(2, raise == all ? $"All In {all}" : game.High == 0 ? $"Bet {raise}" : $"Raise To {raise}", () => { Act(2, raise); raise = 0; });
            Button(4, "-100", () => { raise -= 100; dirty = true; });
            Button(5, "-20", () => { raise -= 20; dirty = true; });
            Button(6, "+20", () => { raise += 20; dirty = true; });
            Button(7, "+100", () => { raise += 100; dirty = true; });
            return text;
        }

        private string DrawFish(FishRules game, string text)
        {
            Pile(3500, game.Left, false, Vector3.up * Felt);
            bool turn = !game.Over && game.Turn == Seat && Seat >= 0;
            for (int seat = 0; seat < game.Seats; seat++)
            {
                Fan(seat, game.Hand[seat], turn ? 0.07f : 0f, Vector3.zero);
                int[] ranks = Enumerable.Range(0, 13).Where(rank => game.Owner[rank] == seat).ToArray();
                int each = ranks.Length > 4 ? 1 : 4;
                for (int i = 0; i < ranks.Length; i++)
                    for (int suit = 4 - each; suit < 4; suit++)
                        view.Put(4000 + ranks[i] * 4 + suit, TableArt.Card(suit * 13 + ranks[i]), SeatTurn(seat) * new Vector3((i - (ranks.Length - 1) * 0.5f) * Mathf.Min(0.06f, 0.26f / ranks.Length) + (suit - 1.5f) * 0.002f, 0.001f + (each == 1 ? i : suit) * 0.0008f, -0.32f - (suit - 1.5f) * 0.004f), SeatTurn(seat), size: 0.75f);
                if (!turn || seat == Seat || !game.In[seat] || game.Hand[seat].Count == 0 || HeldThing < 0)
                    continue;
                Vector3 at = SeatTurn(seat) * new Vector3(0f, 0.002f, -0.17f);
                view.Put(700 + seat, "glowring", at);
                view.Spot(seat, at, Vector3.one * 0.06f, false);
            }
            if (game.Over)
                return null;
            return text + (turn ? ".\nYour turn. Drop a card on a ring to ask that player for it" : $".\n{Name(game.Turn)}'s turn");
        }

        private string DrawDeck(DeckRules game, string text)
        {
            float[] height = new float[DeckRules.Count];
            List<int> under = new List<int>(), lying = Enumerable.Range(0, DeckRules.Count).Where(card => game.Holder[card] < 0).OrderBy(card => game.Order[card]).ToList();
            // A finger inside a pile still takes the card on top
            HashSet<(int, int)> covered = new HashSet<(int, int)>();
            HashSet<int> free = new HashSet<int>(Enumerable.Reverse(lying).Where(card => Busy(card) || covered.Add((game.X[card], game.Z[card]))));
            foreach (int card in lying)
            {
                float top = 0.0005f;
                foreach (int other in under)
                    if (Mathf.Abs(game.X[other] - game.X[card]) < 100 && Mathf.Abs(game.Z[other] - game.Z[card]) < 100)
                        top = Mathf.Max(top, height[other] + 0.0007f);
                height[card] = top;
                under.Add(card);
                Quaternion turn = SeatTurn(game.Angle[card]);
                view.Put(card, TableArt.Card(game.Face[card]), new Vector3(game.X[card] / 1000f, top, game.Z[card] / 1000f), game.Up[card] || game.Face[card] == TablePack.Hidden ? turn : turn * Quaternion.Euler(0f, 0f, 180f), Seat >= 0 && free.Contains(card) ? 0.055f : 0f);
            }
            for (int seat = 0; seat < game.Seats; seat++)
            {
                int[] cards = Enumerable.Range(0, DeckRules.Count).Where(card => game.Holder[card] == seat).OrderBy(card => game.Order[card]).ToArray();
                Quaternion side = SeatTurn(seat), lean = Quaternion.Euler(-62f, 0f, 0f);
                float step = Mathf.Min(0.045f, 0.5f / Mathf.Max(1, cards.Length));
                for (int i = 0; i < cards.Length; i++)
                {
                    float across = i - (cards.Length - 1) * 0.5f, bend = across / Mathf.Max(6f, cards.Length);
                    // A card that will land face up sticks out
                    Vector3 slide = lean * new Vector3(0f, i * 0.0011f, (game.Up[cards[i]] ? 0.02f : 0f) - bend * bend * 0.05f);
                    view.Put(cards[i], TableArt.Card(game.Face[cards[i]]), side * (new Vector3(across * step, 0.105f, -0.5f) + slide), side * lean * Quaternion.Euler(0f, bend * 24f, 0f), seat == Seat ? 0.07f : 0f);
                }
            }
            if (Seat < 0)
                return null;
            Careful(0, "Shuffle All", () => Act(3));
            Button(1, "Deal One", () => Act(4));
            return game.Note == "Shuffled" ? "Trigger takes a card, grip takes the pile, A or X flips. Bring cards to you to hide them" : text + ".\nTrigger: one card, grip: pile, A or X: flip";
        }

        #endregion

        #region What hands do

        private IEnumerable<int> Follow(Grip grip) => grip.pile && shown is DeckRules deck && grip.id < DeckRules.Count ? deck.Pile(grip.id) : Enumerable.Empty<int>();

        private void Drop(int id, bool pile, Vector3 at, int spot)
        {
            switch (shown)
            {
                case ChessRules _:
                    if (spot >= 0 && Mathf.Abs(at.x - Square(spot).x) < Cell * 0.5f && Mathf.Abs(at.z - Square(spot).z) < Cell * 0.5f)
                        Act(0, id + (promotion + 2 << 6), spot);
                    break;
                case CheckersRules _:
                    if (spot >= 0 && new Vector2(at.x - Square(spot).x, at.z - Square(spot).z).magnitude < Cell * 0.75f)
                        Act(0, id, spot);
                    break;
                case ConnectRules _:
                    if (spot >= 0 && Mathf.Abs(at.x - Slot(spot).x) < TableArt.FrameCell * 0.5f)
                        Act(0, spot);
                    break;
                case BattleshipRules game:
                    if (Seat < 0 || id >= 10)
                        break;
                    Vector3 local = Quaternion.Inverse(SeatTurn(Seat)) * at - ownSea;
                    if (Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.z)) > Sea * 5.25f)
                        break;
                    bool along = Along(id);
                    float back = (BattleshipRules.Lengths[id % 5] - 1) * 0.5f;
                    int column = Mathf.RoundToInt(local.x / Sea + 4.5f - (along ? 0f : back)), row = Mathf.RoundToInt(local.z / Sea + 4.5f - (along ? back : 0f));
                    Act(2, id % 5, (along ? 100 : 0) + Mathf.Clamp(row, 0, 9) * 10 + Mathf.Clamp(column, 0, 9));
                    break;
                case ArmyRules game:
                    DropArmy(game, id, at);
                    break;
                case UnoRules _:
                    if (new Vector2(at.x, at.z).magnitude < 0.32f)
                        Act(0, id - HandId(Seat, 0), -1);
                    break;
                case FishRules game:
                    int index = id - HandId(Seat, 0);
                    if (spot >= 0 && index >= 0 && index < game.Hand[Seat].Count)
                        Act(0, game.Hand[Seat][index] % 13, spot);
                    break;
                case DeckRules game:
                    if (Seat < 0)
                        break;
                    Vector3 toMe = Quaternion.Inverse(SeatTurn(Seat)) * at;
                    if (toMe.z < -0.45f && Mathf.Abs(toMe.x) < 0.32f)
                    {
                        if (game.Holder[id] < 0)
                            Act(1, id, pile ? 1 : 0);
                    }
                    else
                        Act(pile && game.Holder[id] < 0 ? 5 : 0, id, DeckRules.Place(Mathf.RoundToInt(Mathf.Clamp(at.x, -0.48f, 0.48f) * 1000f), Mathf.RoundToInt(Mathf.Clamp(at.z, -0.48f, 0.48f) * 1000f)));
                    break;
            }
        }

        private void Tap(int spot)
        {
            switch (shown)
            {
                case ConnectRules _:
                case BattleshipRules _:
                    Act(0, spot);
                    break;
                case ReversiRules _:
                    if (spot >= 0)
                        Act(0, spot);
                    break;
                case UnoRules _:
                    Act(1);
                    break;
                case DigitalRules digital:
                    TapDigital(digital, spot);
                    break;
                case CasinoRules casino:
                    Bet(casino, spot);
                    break;
                case ArmyRules _:
                    Act(0, spot, soldier + 1);
                    break;
                case MonopolyRules game:
                    if (!trading)
                        picked = picked == spot ? -1 : spot;
                    else if (game.Owner[spot] == Seat && game.CanTrade(spot))
                        offered = offered == spot ? -1 : spot;
                    dirty = true;
                    break;
            }
        }

        private void Turn(int id, bool pile)
        {
            if (shown is BattleshipRules && id < 10)
            {
                if (id == grips[0].id || id == grips[1].id)
                    view.Find(id).transform.localRotation = SeatTurn(Seat) * Quaternion.Euler(0f, Along(id) ? 0f : -90f, 0f);
                else
                    Act(3, id % 5);
            }
            if (shown is DeckRules && id < DeckRules.Count)
                Act(pile ? 6 : 2, id);
        }

        #endregion
    }
}
