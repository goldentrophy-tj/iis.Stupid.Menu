/*
 * ii's Stupid Menu  Modules/Classes/Social/SetupKeeper.cs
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

namespace iiMenu.Modules.Classes.Social
{
    /// <summary>Turns mods on for as long as they are wanted. A mod that was on already, or that you touched since, is yours and stays how you left it.</summary>
    public sealed class SetupKeeper
    {
        public enum State { Off, Lent, Yours, Busy }

        private readonly Func<string, State> look;
        private readonly Func<string, bool> turnOn;
        private readonly Action<string> turnOff;
        private readonly Dictionary<string, bool> held = new Dictionary<string, bool>();

        public readonly List<string> TurnedOn = new List<string>(), TurnedOff = new List<string>();

        public SetupKeeper(Func<string, State> look, Func<string, bool> turnOn, Action<string> turnOff) =>
            (this.look, this.turnOn, this.turnOff) = (look, turnOn, turnOff);

        /// <summary>If the mod is on because of this, and not because of you.</summary>
        public bool Holds(string mod) => held.TryGetValue(mod, out bool lent) && lent;
        public bool Idle => held.Count == 0;

        /// <summary>Returns true when something was turned on or off.</summary>
        public bool Update(ICollection<string> wanted)
        {
            TurnedOn.Clear();
            TurnedOff.Clear();

            foreach (string mod in held.Keys.ToArray())
            {
                if (held[mod] && look(mod) != State.Lent)
                    held[mod] = false;
                if (wanted.Contains(mod))
                    continue;
                bool lent = held[mod];
                held.Remove(mod);
                if (!lent)
                    continue;
                turnOff(mod);
                TurnedOff.Add(mod);
            }

            foreach (string mod in wanted)
            {
                if (held.ContainsKey(mod))
                    continue;
                State state = look(mod);
                if (state == State.Busy)
                    continue;
                if (state != State.Off)
                    held[mod] = false;
                else
                {
                    held[mod] = true;
                    if (turnOn(mod))
                        TurnedOn.Add(mod);
                    else
                        held[mod] = false;
                }
            }
            return TurnedOn.Count + TurnedOff.Count > 0;
        }
    }
}
