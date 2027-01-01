/*
 * ii's Stupid Menu  Patches/Safety/RPC/DummyGuard.cs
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

using ExitGames.Client.Photon;
using ExitGames.Client.Photon.StructWrapping;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections;
using System.Collections.Generic;

namespace iiMenu.Patches.Safety.RPC
{
    /// <summary>
    /// Test dummies are players only on this PC. Their actor numbers and ids must never leave it, and neither must
    /// anything a gun mod does while it is aimed at one. Everything Photon sends goes through SendOperation.
    /// </summary>
    public static class DummyGuard
    {
        public const int FirstActor = 1780451000;
        private const int Range = 1000;
        private const string IdStart = "TestDummy-";

        private static readonly Dictionary<int, NetPlayer> players = new Dictionary<int, NetPlayer>();
        private static volatile bool any;

        /// <summary>The dummy a gun mod is aimed at right now, or 0. The voice and network threads keep sending.</summary>
        [ThreadStatic] public static int Aimed;

        /// <summary>The last dummy something was held back for, so it can react.</summary>
        public static volatile int Reached;

        public static bool Is(int actor) => actor >= FirstActor && actor < FirstActor + Range;
        public static NetPlayer Get(int actor) => players.TryGetValue(actor, out NetPlayer player) ? player : null;

        public static NetPlayer Add(int actor, string name)
        {
            PunNetPlayer player = new PunNetPlayer();
            player.InitPlayer(new Player(name, actor, false) { UserId = IdStart + (actor - FirstActor) });
            players[actor] = player;
            any = true;
            return player;
        }

        private static bool Practice
        {
            get
            {
                if (Aimed == 0)
                    return false;
                Reached = Aimed;
                return true;
            }
        }

        public static bool Mentions(object value, int depth)
        {
            switch (value)
            {
                case null:
                case byte[] _:
                    return false;
                case int number:
                    return Hit(number);
                case StructWrapper<int> wrapped:
                    return Hit(wrapped.value);
                case StructWrapper boxed:
                    return boxed.ttype == typeof(object) && Mentions(boxed.Box(), depth + 1);
                case string text:
                    return text.IndexOf(IdStart, StringComparison.Ordinal) >= 0;
                case Player player:
                    return Hit(player.ActorNumber);
                case NetPlayer player:
                    return Hit(player.ActorNumber);
            }

            if (depth > 8)
                return false;
            switch (value)
            {
                case int[] numbers:
                    foreach (int number in numbers)
                        if (Hit(number))
                            return true;
                    return false;
                case IDictionary table:
                    foreach (DictionaryEntry entry in table)
                        if (Mentions(entry.Key, depth + 1) || Mentions(entry.Value, depth + 1))
                            return true;
                    return false;
                case IList list when !(value is Array array) || !array.GetType().GetElementType().IsPrimitive:
                    for (int i = 0; i < list.Count; i++)
                        if (Mentions(list[i], depth + 1))
                            return true;
                    return false;
                default:
                    return false;
            }
        }

        private static bool Hit(int actor)
        {
            if (!Is(actor))
                return false;
            Reached = actor;
            return true;
        }

        [HarmonyPatch(typeof(PhotonNetwork), nameof(PhotonNetwork.RPC), typeof(PhotonView), typeof(string), typeof(RpcTarget), typeof(Player), typeof(bool), typeof(object[]))]
        public class Calls
        {
            // A dummy's view has no id
            public static bool Prefix(PhotonView view, Player player, object[] parameters) =>
                !any || !(Practice || view != null && view.ViewID == 0 || Mentions(player, 0) || Mentions(parameters, 0));
        }

        [HarmonyPatch(typeof(PhotonPeer), nameof(PhotonPeer.SendOperation), typeof(byte), typeof(ParameterDictionary), typeof(SendOptions))]
        public class Operations
        {
            public static bool Prefix(ParameterDictionary operationParameters)
            {
                if (!any)
                    return true;
                if (Practice)
                    return false;
                if (operationParameters != null)
                    foreach (KeyValuePair<byte, object> entry in operationParameters.paramDict)
                        if (Mentions(entry.Value, 0))
                            return false;
                return true;
            }
        }

        [HarmonyPatch(typeof(PhotonPeer), nameof(PhotonPeer.SendOperation), typeof(byte), typeof(Dictionary<byte, object>), typeof(SendOptions))]
        public class OldOperations
        {
            public static bool Prefix(Dictionary<byte, object> operationParameters) => !any || !Practice && !Mentions(operationParameters, 0);
        }

        // Code that looks a dummy up by number and finds nobody would send to everyone instead
        [HarmonyPatch(typeof(Room), nameof(Room.GetPlayer))]
        public class RoomLookup
        {
            public static void Postfix(int id, ref Player __result)
            {
                if (any && Is(id) && Get(id) is PunNetPlayer dummy)
                    __result = dummy.PlayerRef;
            }
        }

        [HarmonyPatch(typeof(NetworkSystemPUN), nameof(NetworkSystemPUN.GetPlayer), typeof(int))]
        public class SystemLookup
        {
            public static void Postfix(int PlayerID, ref NetPlayer __result)
            {
                if (any && Is(PlayerID))
                    __result = Get(PlayerID);
            }
        }
    }
}
