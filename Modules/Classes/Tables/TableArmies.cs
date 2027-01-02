/*
 * ii's Stupid Menu  Modules/Classes/Tables/TableArmies.cs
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
using System.Linq;

namespace iiMenu.Modules.Classes.Tables
{
    /// <summary>One battle. Whole numbers only and always in the same order, so everyone who knows the armies and the seed sees the same fight.</summary>
    public sealed class ArmyBattle
    {
        public const int Cell = 1000, Wide = 12, Rows = 5, Cells = Wide * Rows, Size = Wide * Cell, Longest = 2400, PerSecond = 20;

        public sealed class Kind
        {
            public string name;
            public int price, health, power, reach, speed, rest, body, blast;
        }

        public const int Clubber = 0, Spear = 1, Shield = 2, Archer = 3, Bomber = 4, Rider = 5, Catapult = 6, Giant = 7;

        public static readonly Kind[] Kinds =
        {
            new Kind { name = "Clubber", price = 50, health = 90, power = 18, reach = 900, speed = 75, rest = 16, body = 320 },
            new Kind { name = "Spear", price = 80, health = 105, power = 27, reach = 1700, speed = 62, rest = 22, body = 320 },
            new Kind { name = "Shield", price = 100, health = 330, power = 18, reach = 950, speed = 60, rest = 18, body = 380 },
            new Kind { name = "Archer", price = 100, health = 80, power = 40, reach = 7000, speed = 55, rest = 22, body = 300 },
            new Kind { name = "Bomber", price = 120, health = 120, power = 170, reach = 800, speed = 115, rest = 1, body = 320, blast = 2000 },
            new Kind { name = "Rider", price = 220, health = 240, power = 40, reach = 1150, speed = 160, rest = 16, body = 450 },
            new Kind { name = "Catapult", price = 300, health = 150, power = 120, reach = 9000, speed = 30, rest = 60, body = 500, blast = 1700 },
            new Kind { name = "Giant", price = 550, health = 1000, power = 62, reach = 1500, speed = 45, rest = 34, body = 750, blast = 1100 }
        };

        public struct Unit
        {
            public int kind, side, x, y, health, wait, target, ran, struck;
        }

        public struct Shot
        {
            public int kind, side, fromX, fromY, toX, toY, start, land, target;
        }

        public readonly Unit[] Units;
        public readonly List<Shot> Shots = new List<Shot>();
        public int Tick;
        public bool Over;
        /// <summary>-1 for a draw.</summary>
        public int Winner = -1;
        private readonly int[] hurt, moveX, moveY;
        private uint luck;

        public ArmyBattle(int[][] armies, int seed)
        {
            luck = (uint)seed;
            List<Unit> units = new List<Unit>();
            for (int cell = 0; cell < Cells; cell++)
                for (int side = 0; side < 2; side++)
                    if (armies[side][cell] > 0)
                    {
                        Place(side, cell, out int x, out int y);
                        int kind = armies[side][cell] - 1;
                        units.Add(new Unit { kind = kind, side = side, x = x, y = y, health = Kinds[kind].health, target = -1, struck = -1000 });
                    }
            Units = units.ToArray();
            hurt = new int[Units.Length];
            moveX = new int[Units.Length];
            moveY = new int[Units.Length];
            Finish();
        }

        /// <summary>The first row is the one closest to the middle. Side 1 sits across and sees everything turned around.</summary>
        public static void Place(int side, int cell, out int x, out int y)
        {
            x = cell % Wide * Cell + Cell / 2;
            y = (Rows - 1 - cell / Wide) * Cell + Cell / 2;
            if (side == 1)
                (x, y) = (Size - x, Size - y);
        }

        public static int Root(int value)
        {
            if (value < 2)
                return Math.Max(0, value);
            int root = value, next = (root + 1) / 2;
            while (next < root)
                (root, next) = (next, (next + value / next) / 2);
            return root;
        }

        private int Luck(int most)
        {
            luck = luck * 1664525u + 1013904223u;
            return (int)((luck >> 16) % (uint)most);
        }

        private int Nearest(int x, int y, int side, int within)
        {
            int best = -1, nearest = within;
            for (int i = 0; i < Units.Length; i++)
            {
                if (Units[i].side == side || Units[i].health <= 0)
                    continue;
                int dx = Units[i].x - x, dy = Units[i].y - y, away = dx * dx + dy * dy;
                if (away >= nearest)
                    continue;
                nearest = away;
                best = i;
            }
            return best;
        }

        private void Blast(int x, int y, int side, int radius, int power)
        {
            for (int i = 0; i < Units.Length; i++)
            {
                if (Units[i].side == side || Units[i].health <= 0)
                    continue;
                int dx = Units[i].x - x, dy = Units[i].y - y, away = Root(dx * dx + dy * dy);
                if (away < radius)
                    hurt[i] += power - power * away / (radius * 2);
            }
        }

        public void Step()
        {
            if (Over)
                return;
            Tick++;
            Array.Clear(hurt, 0, hurt.Length);
            Array.Clear(moveX, 0, moveX.Length);
            Array.Clear(moveY, 0, moveY.Length);

            for (int i = 0; i < Units.Length; i++)
            {
                ref Unit unit = ref Units[i];
                if (unit.health <= 0)
                    continue;
                if (unit.wait > 0)
                    unit.wait--;
                if (unit.target < 0 || Units[unit.target].health <= 0 || (Tick + i) % 8 == 0)
                    unit.target = Nearest(unit.x, unit.y, unit.side, int.MaxValue);
                if (unit.target < 0)
                    continue;

                Kind kind = Kinds[unit.kind];
                Unit enemy = Units[unit.target];
                int dx = enemy.x - unit.x, dy = enemy.y - unit.y, away = Root(dx * dx + dy * dy);
                if (away > kind.reach)
                {
                    moveX[i] = dx * kind.speed / away;
                    moveY[i] = dy * kind.speed / away;
                    unit.ran++;
                    continue;
                }
                if (unit.wait > 0)
                    continue;

                int power = kind.power * (90 + Luck(21)) / 100;
                unit.wait = kind.rest + Luck(4);
                unit.struck = Tick;
                if (unit.kind == Archer || unit.kind == Catapult)
                    Shots.Add(new Shot { kind = unit.kind, side = unit.side, fromX = unit.x, fromY = unit.y, toX = enemy.x, toY = enemy.y, start = Tick, land = Tick + 4 + away / (unit.kind == Archer ? 450 : 300), target = unit.target });
                else if (unit.kind == Bomber)
                {
                    Blast(unit.x, unit.y, unit.side, kind.blast, power);
                    hurt[i] += unit.health;
                }
                else if (kind.blast > 0)
                    Blast(enemy.x, enemy.y, unit.side, kind.blast, power);
                else
                    hurt[unit.target] += unit.kind == Rider && unit.ran > 20 ? power * 3 : unit.kind == Spear && enemy.kind == Rider ? power * 3 : power;
                unit.ran = 0;
            }

            for (int i = Shots.Count - 1; i >= 0; i--)
            {
                Shot shot = Shots[i];
                if (shot.land > Tick)
                    continue;
                Shots.RemoveAt(i);
                Kind kind = Kinds[shot.kind];
                if (kind.blast > 0)
                {
                    Blast(shot.toX, shot.toY, shot.side, kind.blast, kind.power);
                    continue;
                }
                int hit = Nearest(shot.toX, shot.toY, shot.side, 700 * 700);
                if (hit >= 0)
                    hurt[hit] += Units[hit].kind == Shield ? kind.power / 4 : kind.power;
            }

            for (int i = 0; i < Units.Length; i++)
                for (int j = i + 1; Units[i].health > 0 && j < Units.Length; j++)
                {
                    if (Units[j].health <= 0)
                        continue;
                    int apart = Kinds[Units[i].kind].body + Kinds[Units[j].kind].body, dx = Units[j].x - Units[i].x, dy = Units[j].y - Units[i].y;
                    if (Math.Abs(dx) >= apart || Math.Abs(dy) >= apart || dx * dx + dy * dy >= apart * apart)
                        continue;
                    int away = Root(dx * dx + dy * dy);
                    if (away == 0)
                        (dx, dy, away) = (Units[i].side == 0 ? 1 : -1, 0, 1);
                    int push = Math.Min(120, (apart - away) / 2), mine = Kinds[Units[i].kind].body, theirs = Kinds[Units[j].kind].body;
                    int first = push * theirs * theirs / (mine * mine + theirs * theirs) * 2, second = push * mine * mine / (mine * mine + theirs * theirs) * 2;
                    moveX[i] -= dx * first / away;
                    moveY[i] -= dy * first / away;
                    moveX[j] += dx * second / away;
                    moveY[j] += dy * second / away;
                }

            for (int i = 0; i < Units.Length; i++)
            {
                if (Units[i].health <= 0)
                    continue;
                Units[i].x = Math.Min(Size - 200, Math.Max(200, Units[i].x + moveX[i]));
                Units[i].y = Math.Min(Size - 200, Math.Max(200, Units[i].y + moveY[i]));
                Units[i].health = Math.Max(0, Units[i].health - hurt[i]);
            }
            Finish();
        }

        private void Finish()
        {
            int[] left = new int[2];
            foreach (Unit unit in Units)
                if (unit.health > 0)
                    left[unit.side] += Kinds[unit.kind].price * unit.health / Kinds[unit.kind].health + 1;
            Over = left[0] == 0 || left[1] == 0 || Tick >= Longest;
            if (Over)
                Winner = left[0] == left[1] ? -1 : left[0] > left[1] ? 0 : 1;
        }

        /// <summary>The same number on two computers means the same fight so far.</summary>
        public uint Hash()
        {
            uint hash = 2166136261u;
            void Add(int value) => hash = (hash ^ (uint)value) * 16777619u;
            Add(Tick);
            Add((int)luck);
            foreach (Unit unit in Units)
            {
                Add(unit.x);
                Add(unit.y);
                Add(unit.health);
                Add(unit.wait);
                Add(unit.target);
            }
            foreach (Shot shot in Shots)
                Add(shot.toX * 31 + shot.toY + shot.land);
            return hash;
        }
    }

    public sealed class ArmyRules : TableRules
    {
        public const int Placing = 0, Fighting = 1, Result = 2, Goal = 3;
        private const int Buy = 0, Quit = 1, Swap = 2, Sell = 3, Clear = 4, Fill = 5, Go = 6;

        /// <summary>What stands on every cell of both sides, 0 for nothing and else a kind plus 1.</summary>
        public readonly int[][] Army = { new int[ArmyBattle.Cells], new int[ArmyBattle.Cells] };
        public readonly int[][] Last = { new int[ArmyBattle.Cells], new int[ArmyBattle.Cells] };
        public readonly bool[] Ready = new bool[2];
        public readonly int[] Won = new int[2];
        public int Phase, Round, Seed, Clock;
        private ArmyBattle battle;
        private float time;

        public override int Seats => 2;
        public int Coins => 400 + Round * 300;
        public static int Price(int thing) => thing > 0 ? ArmyBattle.Kinds[thing - 1].price : 0;
        public int Left(int seat) => Coins - Army[seat].Sum(Price);
        public override bool Waiting(int seat) => !Over && Phase == Placing && seat < 2 && !Ready[seat];

        public override void Start()
        {
            Over = false;
            Turn = -1;
            Round = 0;
            for (int i = 0; i < 2; i++)
            {
                Won[i] = 0;
                Array.Clear(Army[i], 0, ArmyBattle.Cells);
                Array.Clear(Last[i], 0, ArmyBattle.Cells);
            }
            Place();
        }

        private void Place()
        {
            Round++;
            Phase = Placing;
            battle = null;
            Clock = 0;
            Ready[0] = Ready[1] = false;
            Note = $"Round {Round}. Place your army";
        }

        public override bool Act(int seat, int kind, int a, int b)
        {
            if (Over || seat > 1)
                return false;
            if (kind == Quit)
            {
                Win(1 - seat, ", the other side gave up");
                return true;
            }
            if (Phase != Placing)
                return false;
            if (kind == Go)
            {
                if (Army[seat].All(thing => thing == 0))
                    return false;
                Ready[seat] = !Ready[seat];
                if (Ready[0] && Ready[1])
                    Fight();
                return true;
            }
            if (Ready[seat])
                return false;

            int[] army = Army[seat];
            bool Inside(int cell) => cell >= 0 && cell < army.Length;
            switch (kind)
            {
                case Buy:
                    if (!Inside(a) || b < 1 || b > ArmyBattle.Kinds.Length || army[a] == b || Left(seat) + Price(army[a]) < Price(b))
                        return false;
                    army[a] = b;
                    return true;
                case Swap:
                    if (!Inside(a) || !Inside(b) || a == b || army[a] == 0)
                        return false;
                    (army[a], army[b]) = (army[b], army[a]);
                    return true;
                case Sell:
                    if (!Inside(a) || army[a] == 0)
                        return false;
                    army[a] = 0;
                    return true;
                case Clear:
                    Array.Clear(army, 0, army.Length);
                    return true;
                case Fill:
                    Muster(army, Coins, a);
                    return true;
            }
            return false;
        }

        /// <summary>Buys a whole army. The same number always gives the same one.</summary>
        public static void Muster(int[] army, int coins, int seed)
        {
            Array.Clear(army, 0, army.Length);
            uint luck = (uint)seed * 2654435761u + 1u;
            int Pick(int most)
            {
                luck = luck * 1664525u + 1013904223u;
                return (int)((luck >> 16) % (uint)most);
            }

            int[] likes = { Pick(8), Pick(8), Pick(8) };
            for (int tries = 0; tries < 400 && coins >= 50; tries++)
            {
                int kind = tries < 60 ? likes[Pick(3)] : Pick(8);
                if (ArmyBattle.Kinds[kind].price > coins)
                    continue;
                int row = kind == ArmyBattle.Catapult || kind == ArmyBattle.Archer ? 3 + Pick(2) : kind == ArmyBattle.Shield || kind == ArmyBattle.Giant ? Pick(2) : Pick(3);
                int cell = row * ArmyBattle.Wide + 2 + Pick(8);
                if (army[cell] != 0)
                    continue;
                army[cell] = kind + 1;
                coins -= ArmyBattle.Kinds[kind].price;
            }
        }

        private void Fight()
        {
            Phase = Fighting;
            Seed = Luck.Next();
            time = 0f;
            battle = new ArmyBattle(Army, Seed);
            Note = "Fight!";
        }

        // This clock only decides when a step is due, never what happens in it
        public override bool Tick(float delta)
        {
            if (Phase != Fighting || Over || battle == null)
                return false;
            time += Math.Min(delta, 0.25f);
            while (time > 1f / ArmyBattle.PerSecond && !battle.Over)
            {
                time -= 1f / ArmyBattle.PerSecond;
                battle.Step();
            }
            Clock = battle.Tick;
            if (!battle.Over)
                return false;

            for (int i = 0; i < 2; i++)
                Array.Copy(Army[i], Last[i], ArmyBattle.Cells);
            Phase = Result;
            Note = battle.Winner < 0 ? "Nobody is left standing" : $"{Who(battle.Winner)} wins round {Round}";
            if (battle.Winner >= 0 && ++Won[battle.Winner] == Goal)
                Win(battle.Winner, $" the war {Goal} to {Won[1 - battle.Winner]}");
            else
                Pause = 5f;
            return true;
        }

        public override void Next() => Place();

        public override void Idle(int seat)
        {
            if (Army[seat].All(thing => thing == 0))
                Muster(Army[seat], Coins, Luck.Next());
            Act(seat, Go, 0, 0);
        }

        public override void Think(int seat)
        {
            if (Left(seat) < 50 && Army[seat].Any(thing => thing != 0))
                Act(seat, Go, 0, 0);
            else
                Search<ArmyRules>(seat, (game, luck) => (Fill, game.Plan(seat, luck), 0));
        }

        /// <summary>Tries a few armies against what the other side had last round, and some it could have now.</summary>
        private int Plan(int seat, Random luck)
        {
            int best = 0, most = int.MinValue;
            for (int i = 0; i < 8; i++)
            {
                int seed = luck.Next(), score = 0;
                int[][] armies = { new int[ArmyBattle.Cells], new int[ArmyBattle.Cells] };
                Muster(armies[seat], Coins, seed);
                for (int other = 0; other < 3; other++)
                {
                    if (other > 0 || Last[1 - seat].All(thing => thing == 0))
                        Muster(armies[1 - seat], Coins, luck.Next());
                    else
                        Array.Copy(Last[1 - seat], armies[1 - seat], ArmyBattle.Cells);
                    ArmyBattle trial = new ArmyBattle(armies, other);
                    while (!trial.Over)
                        trial.Step();
                    score += trial.Winner == seat ? other == 0 ? 2 : 1 : 0;
                }
                if (score > most)
                    (best, most) = (seed, score);
            }
            return best;
        }

        protected override void Sync(TablePack pack, int viewer)
        {
            pack.Number(ref Phase, 0, 2);
            pack.Number(ref Round, 1, 250);
            pack.Number(ref Seed, int.MinValue, int.MaxValue);
            pack.Number(ref Clock, 0, ArmyBattle.Longest);
            pack.Flags(Ready);
            pack.Numbers(Won, 0, Goal);
            for (int side = 0; side < 2; side++)
            {
                bool seen = Phase != Placing || viewer == side;
                pack.Flag(ref seen);
                for (int i = 0; i < ArmyBattle.Cells; i++)
                {
                    int thing = seen ? Army[side][i] : 0;
                    if (seen)
                        pack.Number(ref thing, 0, ArmyBattle.Kinds.Length);
                    if (pack.Reading)
                        Army[side][i] = thing;
                    pack.Number(ref Last[side][i], 0, ArmyBattle.Kinds.Length);
                }
            }
        }
    }
}
