/*
 * ii's Stupid Menu  Patches/Safety/AntiCrash/TrafficLimiter.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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

namespace iiMenu.Patches.Safety.AntiCrash
{
    internal static class TrafficLimiter
    {
        private static readonly Dictionary<long, VoiceReceiveBudget> Buckets = new Dictionary<long, VoiceReceiveBudget>();
        private static readonly object Gate = new object();

        internal static bool Allow(byte channel, int sender, double rate, double capacity)
        {
            if (sender <= 0)
                return true;

            long key = ((long)channel << 32) | (uint)sender;
            VoiceReceiveBudget budget;

            lock (Gate)
            {
                if (!Buckets.TryGetValue(key, out budget))
                    Buckets[key] = budget = new VoiceReceiveBudget((int)capacity);
            }

            return budget.TryTake(rate, capacity);
        }
    }
}
