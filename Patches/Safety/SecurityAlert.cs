/*
 * ii's Stupid Menu  Patches/Safety/SecurityAlert.cs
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

using iiMenu.Core;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Interface;
using System.Collections.Concurrent;

namespace iiMenu.Patches.Safety
{
    public static class SecurityAlert
    {
        public const string Tag = "MALWARE";

        private static readonly ConcurrentQueue<(string message, int clearTime)> waiting = new ConcurrentQueue<(string message, int clearTime)>();

        // Blocked requests can come from any thread, and Unity only takes notifications and sounds on the main one
        public static void Warn(string message, int clearTime = 10000)
        {
            Logs.LogError($"[{Tag}] {message}");
            waiting.Enqueue((message, clearTime));
        }

        public static void Show()
        {
            if (waiting.IsEmpty)
                return;

            while (waiting.TryDequeue(out var alert))
                Notifications.SendFormat("red", Tag, alert.message, alert.clearTime);

            Sounds.PlayDanger();
        }
    }
}
