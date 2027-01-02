/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/PartyBomb.cs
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

namespace iiMenu.Modules.Classes.Minigames.Party
{
    public enum BombPart : byte { Cables, Runes, Pump, Levers, Signal, Crates }

    /// <summary>What the one at the bomb sees. It comes from one number, and says nothing about the answers.</summary>
    public sealed class PartyBomb
    {
        public static readonly string[] ColorNames = { "Red", "Blue", "Yellow", "Green", "White", "Black" };
        public static readonly string[] Labels = { "AIR", "OIL", "GAS", "ICE" };
        public static readonly string[] Cargo = { "Anvil", "Banana", "Clock", "Drum", "Feather", "Guitar", "Helmet", "Kettle", "Lantern", "Melon", "Pillow", "Trumpet" };
        public const int Runes = 12, Cables = 5, Switches = 5, Needles = 8, Flashes = 4, MostPumps = 9;

        public sealed class Part
        {
            public BombPart kind;
            /// <summary>Cables: color and 8 for stripes. Runes: four runes, then the lamp. Pump: color and label. Levers: needle. Signal: how many red and how many blue flashes. Crates: four things.</summary>
            public int[] face;
        }

        public readonly string plate;
        public readonly Part[] parts;
        public bool Even => (plate[plate.Length - 1] - '0') % 2 == 0;

        public PartyBomb(int seed, int count)
        {
            Random random = new Random(seed);
            plate = $"{(char)('A' + random.Next(26))}{random.Next(10)}-{random.Next(10)}{random.Next(10)}";
            int[] Some(int of, int take) => Enumerable.Range(0, of).OrderBy(_ => random.Next()).Take(take).ToArray();
            BombPart[] kinds = Some(6, 6).Select(kind => (BombPart)kind).ToArray();
            parts = new Part[count];
            for (int i = 0; i < count; i++)
            {
                Part part = parts[i] = new Part { kind = kinds[i % 6] };
                switch (part.kind)
                {
                    case BombPart.Cables: part.face = Enumerable.Range(0, Cables).Select(_ => random.Next(6) | (random.Next(3) == 0 ? 8 : 0)).ToArray(); break;
                    case BombPart.Runes: part.face = Some(Runes, 4).Append(random.Next(2)).ToArray(); break;
                    case BombPart.Pump: part.face = new[] { random.Next(5), random.Next(4) }; break;
                    case BombPart.Levers: part.face = new[] { random.Next(Needles) }; break;
                    case BombPart.Signal: part.face = new[] { random.Next(1, Flashes + 1), random.Next(1, Flashes + 1) }; break;
                    default: part.face = Some(Cargo.Length, 4); break;
                }
            }
        }
    }

    /// <summary>What only the others see. Another one is made for every bomb, so nobody can learn it by heart.</summary>
    public sealed class PartyManual
    {
        public static readonly string[] CableRules = { "Leave it", "Cut it", "Cut it if it has stripes", "Cut it if it is plain", "Cut it if the plate ends in an even number", "Cut it if the plate ends in an odd number", "Cut it if it is one of the top two", "Cut it if it is one of the bottom two" };

        /// <summary>A rule for each color.</summary>
        public readonly int[] cables;
        /// <summary>The order of all runes, for the amber and for the blue lamp.</summary>
        public readonly int[][] runes;
        /// <summary>How often to pump, for each color and label.</summary>
        public readonly int[,] pump;
        /// <summary>Which levers are up, one bit for each, for every place of the needle.</summary>
        public readonly int[] levers;
        /// <summary>The channel, for red and blue flashes.</summary>
        public readonly int[,] signal;
        /// <summary>In kilograms.</summary>
        public readonly int[] weights;

        public PartyManual(int seed)
        {
            Random random = new Random(seed);
            int[] Mixed(int from, int count) => Enumerable.Range(from, count).OrderBy(_ => random.Next()).ToArray();
            cables = Mixed(0, CableRules.Length).Take(6).ToArray();
            runes = new[] { Mixed(0, PartyBomb.Runes), Mixed(0, PartyBomb.Runes) };
            pump = new int[5, 4];
            for (int color = 0; color < 5; color++)
                for (int label = 0; label < 4; label++)
                    pump[color, label] = random.Next(1, PartyBomb.MostPumps + 1);
            levers = Mixed(1, 30).Take(PartyBomb.Needles).ToArray();
            signal = new int[PartyBomb.Flashes, PartyBomb.Flashes];
            for (int red = 0; red < PartyBomb.Flashes; red++)
                for (int blue = 0; blue < PartyBomb.Flashes; blue++)
                    signal[red, blue] = random.Next(1, 10);
            weights = Mixed(1, 60).Take(PartyBomb.Cargo.Length).ToArray();
        }

        public bool Cuts(PartyBomb bomb, int[] face, int cable)
        {
            switch (cables[face[cable] & 7])
            {
                case 0: return false;
                case 1: return true;
                case 2: return (face[cable] & 8) != 0;
                case 3: return (face[cable] & 8) == 0;
                case 4: return bomb.Even;
                case 5: return !bomb.Even;
                case 6: return cable < 2;
                default: return cable >= PartyBomb.Cables - 2;
            }
        }

        /// <summary>A bomb where nothing has to be cut would be done before it starts.</summary>
        public bool Fits(PartyBomb bomb) => bomb.parts.All(part => part.kind != BombPart.Cables || Enumerable.Range(0, PartyBomb.Cables).Any(cable => Cuts(bomb, part.face, cable)));

        /// <summary>The order the four buttons of Runes or Crates have to be pressed in.</summary>
        public int[] Order(PartyBomb.Part part) => part.kind == BombPart.Runes ?
            Enumerable.Range(0, 4).OrderBy(i => Array.IndexOf(runes[part.face[4]], part.face[i])).ToArray() :
            Enumerable.Range(0, 4).OrderBy(i => weights[part.face[i]]).ToArray();

        /// <summary>Uses one control of a part. state is what it looks like, and changes with it. 0 is nothing, 1 is solved and 2 is a mistake.</summary>
        public int Use(PartyBomb bomb, int index, int control, ref int state)
        {
            PartyBomb.Part part = bomb.parts[index];
            switch (part.kind)
            {
                case BombPart.Cables:
                    // One bit for each cable that is cut
                    if (control >= PartyBomb.Cables || (state & 1 << control) != 0)
                        return 0;
                    state |= 1 << control;
                    if (!Cuts(bomb, part.face, control))
                        return 2;
                    for (int i = 0; i < PartyBomb.Cables; i++)
                        if (Cuts(bomb, part.face, i) && (state & 1 << i) == 0)
                            return 0;
                    return 1;
                case BombPart.Runes:
                case BombPart.Crates:
                    // One bit for each button that is in
                    if (control >= 4 || (state & 1 << control) != 0)
                        return 0;
                    int down = state, pressed = Enumerable.Range(0, 4).Count(i => (down & 1 << i) != 0);
                    if (Order(part)[pressed] != control)
                    {
                        state = 0;
                        return 2;
                    }
                    state |= 1 << control;
                    return pressed == 3 ? 1 : 0;
                case BombPart.Pump:
                    if (control == 0)
                    {
                        state = Math.Min(state + 1, PartyBomb.MostPumps + 1);
                        return 0;
                    }
                    if (control != 1 || state == 0)
                        return 0;
                    if (state == pump[part.face[0], part.face[1]])
                        return 1;
                    state = 0;
                    return 2;
                case BombPart.Levers:
                    if (control < PartyBomb.Switches)
                    {
                        state ^= 1 << control;
                        return 0;
                    }
                    return control != PartyBomb.Switches ? 0 : state == levers[part.face[0]] ? 1 : 2;
                default:
                    if (control < 9)
                    {
                        state = control + 1;
                        return 0;
                    }
                    return control != 9 || state == 0 ? 0 : state == signal[part.face[0] - 1, part.face[1] - 1] ? 1 : 2;
            }
        }
    }
}
