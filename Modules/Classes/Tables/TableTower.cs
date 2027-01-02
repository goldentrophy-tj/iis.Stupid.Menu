/*
 * ii's Stupid Menu  Modules/Classes/Tables/TableTower.cs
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
using System.Linq;

namespace iiMenu.Modules.Classes.Tables
{
    /// <summary>A tower of 54 blocks. Whoever has the turn runs the physics, the rules only hear how it ended.</summary>
    public sealed class TowerRules : TableRules
    {
        public const int Blocks = 54, Parts = 7, Floors = 60;
        /// <summary>Steps of a position in one unit of the table.</summary>
        public const float Fine = 50000f;
        public const float High = 0.02f, Wide = 0.033f, Long = 0.1f;

        /// <summary>Three numbers for where a block is and four for how it is turned.</summary>
        public readonly int[] Poses = new int[Blocks * Parts];
        public readonly int[] Floor = new int[Blocks], Spot = new int[Blocks];
        public readonly int[] Placed = new int[MostSeats];
        public int Round, Loser = -1;

        public override int Seats => 4;
        public override int Least => 1;
        // A bot pulls its block with the same physics as a person, so there is never an answer right away
        public override bool Thinking => true;
        /// <summary>The hand of a bot moves with the physics, and its turn ends when its block lies still.</summary>
        public override void Think(int seat) { }

        public override void Start()
        {
            Over = false;
            Loser = -1;
            Round++;
            Array.Clear(Placed, 0, Placed.Length);
            for (int i = 0; i < Blocks; i++)
            {
                Floor[i] = i / 3;
                Spot[i] = i % 3;
                bool across = Floor[i] % 2 == 1;
                float side = (Spot[i] - 1) * Wide;
                int at = i * Parts;
                Poses[at] = across ? 0 : Steps(side);
                Poses[at + 1] = Steps((Floor[i] + 0.5f) * High);
                Poses[at + 2] = across ? Steps(side) : 0;
                Poses[at + 3] = Poses[at + 5] = 0;
                Poses[at + 4] = across ? 23170 : 0;
                Poses[at + 6] = across ? 23170 : 32767;
            }
            Turn = First();
            Note = $"{Who(Turn)} pulls first";
        }

        private static int Steps(float value) => (int)Math.Round(value * Fine);

        /// <summary>The highest floor that has all three blocks. Only blocks under it may be taken.</summary>
        public int Top
        {
            get
            {
                int top = Floor.Max();
                return Floor.Count(floor => floor == top) == 3 ? top : top - 1;
            }
        }

        public bool Put(int seat, int block, int floor, int spot)
        {
            if (Over || seat != Turn || block < 0 || block >= Blocks || spot < 0 || spot > 2 || floor < 0 || floor >= Floors || Floor[block] >= Top)
                return false;
            int top = Top + 1;
            if (floor != top || Enumerable.Range(0, Blocks).Any(other => Floor[other] == floor && Spot[other] == spot))
                return false;
            Floor[block] = floor;
            Spot[block] = spot;
            Placed[seat]++;
            Round++;
            Turn = After(seat, next => true);
            Note = Playing == 1 ? $"{Placed[seat]} placed, {top + 1} floors high" : $"{Who(Turn)} pulls now, {top + 1} floors high";
            return true;
        }

        public bool Fall(int seat)
        {
            if (Over || seat != Turn)
                return false;
            Round++;
            Loser = seat;
            int before = After(seat, next => true, -1);
            if (Playing == 1)
            {
                Over = true;
                Turn = -1;
                Note = $"The tower fell after {Placed[seat]} blocks";
            }
            else
                Win(before, $", {Who(seat)} let the tower fall");
            return true;
        }

        public override bool Act(int seat, int kind, int a, int b)
        {
            if (Over || kind != 1 || !In[seat])
                return false;
            if (Playing == 1)
            {
                Over = true;
                Turn = -1;
                Note = $"Stopped after {Placed[seat]} blocks";
                return true;
            }
            In[seat] = false;
            if (Playing == 1)
                Win(First(), ", the others gave up");
            else if (seat == Turn)
                Idle(seat);
            return true;
        }

        public override void Idle(int seat)
        {
            if (seat != Turn)
                return;
            Round++;
            Turn = After(seat, next => true);
            Note = $"{Who(Turn)} pulls now";
        }

        protected override void Sync(TablePack pack, int viewer)
        {
            pack.Number(ref Round, 0, int.MaxValue);
            pack.Number(ref Loser, -1, MostSeats - 1);
            pack.Numbers(Placed, 0, 200);
            pack.Numbers(Floor, 0, Floors);
            pack.Numbers(Spot, 0, 2);
            pack.Numbers(Poses, short.MinValue, short.MaxValue);
        }
    }
}
