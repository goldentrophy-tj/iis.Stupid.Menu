/*
 * ii's Stupid Menu  Modules/Classes/Training/TagSpeedPractice.cs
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

using GorillaGameModes;
using iiMenu.Core;
using iiMenu.Libraries.Interface;
using Photon.Pun;
using UnityEngine;

namespace iiMenu.Modules.Classes.Training
{
    /// <summary>Gives you the speed a round of infection would, for a number of players you pick. Only works while nobody else is there.</summary>
    public static class TagSpeedPractice
    {
        private const string Line = "Practice";
        public static int Players = 10, Tagged = 1;
        public static bool Tagger;

        private static (bool, int, int, bool, float, float) shown;

        private static bool Alone =>
            Networking.InRoom && ManagerRegistry.NetworkSystem.SessionIsPrivate && PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom.PlayerCount == 1;

        /// <summary>The same result as GorillaTagManager.LocalPlayerSpeed. The top speed of a runner never changes there.</summary>
        public static void Speeds(int players, int tagged, bool tagger, int threshold, float slowLimit, float slowPower, float fastLimit, float fastPower, out float limit, out float power)
        {
            if (players < threshold)
            {
                (limit, power) = tagger ? (fastLimit, fastPower) : (slowLimit, slowPower);
                return;
            }
            tagged = Mathf.Clamp(tagged, 1, tagger ? players : players - 1);
            float share = tagger ? (players - tagged) / (float)(players - 1) : (tagged - 1) / (float)(players - 1) * 0.9f;
            limit = tagger ? slowLimit + (fastLimit - slowLimit) * share : slowLimit;
            power = slowPower + (fastPower - slowPower) * share;
        }

        public static void Update()
        {
            GorillaTagManager rules = Alone ? GameMode.GetGameModeInstance(GameModeType.Infection) as GorillaTagManager : null;
            if (rules == null)
            {
                Show(default, "only works alone in a private room");
                return;
            }
            Speeds(Players, Tagged, Tagger, rules.infectedModeThreshold, rules.slowJumpLimit, rules.slowJumpMultiplier, rules.fastJumpLimit, rules.fastJumpMultiplier, out float limit, out float power);
            References.Player.maxJumpSpeed = limit;
            References.Player.jumpMultiplier = power;
            (bool, int, int, bool, float, float) now = (true, Players, Tagged, Tagger, limit, power);
            if (now != shown || !Notifications.information.ContainsKey(Line))
                Show(now, $"{(Tagger ? "tagger" : "runner")}, {(Players < rules.infectedModeThreshold ? 1 : Mathf.Min(Tagged, Tagger ? Players : Players - 1))} of {Players} tagged, {limit:F2} m/s, x{power:F2}");
        }

        private static void Show((bool, int, int, bool, float, float) now, string text)
        {
            shown = now;
            Notifications.information[Line] = text;
        }

        // The game sets both speeds again every frame, so there is nothing else to put back
        public static void Disable() => Notifications.information.Remove(Line);
    }
}
