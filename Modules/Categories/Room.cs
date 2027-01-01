/*
 * ii's Stupid Menu  Modules/Categories/Room.cs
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

using GorillaNetworking;
using Photon.Pun;
using iiMenu.Core;
using System.IO;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static iiMenu.Extensions.Random;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Libraries.Networking.Rooms;
using static iiMenu.Modules.Categories.Overpowered;

namespace iiMenu.Modules.Categories
{
    public static class Room
    {
        #region Methods
        private const int RoomHistoryLimit = 30;
        private static readonly string roomHistoryPath = $"{PluginInfo.BaseDirectory}/iiMenu_RoomHistory.txt";
        private static List<string> roomHistory;

        private static List<string> LoadRoomHistory() =>
            roomHistory ??= File.Exists(roomHistoryPath) ? new List<string>(File.ReadAllLines(roomHistoryPath)) : new List<string>();

        public static void RecordRoom(string roomName)
        {
            try
            {
                List<string> rooms = LoadRoomHistory();
                rooms.RemoveAll(entry => entry.EndsWith("|" + roomName));
                rooms.Insert(0, $"{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}|{roomName}");
                if (rooms.Count > RoomHistoryLimit)
                    rooms.RemoveRange(RoomHistoryLimit, rooms.Count - RoomHistoryLimit);

                File.WriteAllLines(roomHistoryPath, rooms);
            }
            catch (Exception e) { Logs.LogError($"Could not save the room history: {e.Message}"); }
        }

        public static void ShowRoomHistory()
        {
            List<Module> buttons = new List<Module>
            {
                new Module { name = "Exit Room History", method =() => Manager.CurrentCategoryName = "Room Mods", isTogglable = false, toolTip = "Returns you back to the room mods." },
                new Module { name = "Clear Room History", method = ClearRoomHistory, isTogglable = false, toolTip = "Forgets every room you were in." }
            };

            foreach (string entry in LoadRoomHistory())
            {
                int split = entry.IndexOf('|');
                if (split < 0 || !long.TryParse(entry[..split], out long time)) continue;

                string roomName = entry[(split + 1)..];
                string joined = DateTimeOffset.FromUnixTimeSeconds(time).LocalDateTime.ToString("MMM d, h:mm tt");
                buttons.Add(new Module { name = "RoomHistory" + buttons.Count, displayName = $"{DisplayRoomName(roomName)} <color=grey>{joined}</color>", method =() => JoinRoom(roomName), isTogglable = false, toolTip = $"Joins the room you were in on {joined}." });
            }

            Manager.modules["Temporary Category"] = buttons.ToArray();
            Manager.CurrentCategoryName = "Temporary Category";
        }

        private static void ClearRoomHistory()
        {
            LoadRoomHistory().Clear();
            File.Delete(roomHistoryPath);
            ShowRoomHistory();
        }

        public static void KickNetTriggers()
        {
            if (!iiMenu.Core.Networking.InRoom) return;

            PhotonNetwork.CurrentRoom.IsVisible = true;
            GameObject triggers = iiMenu.Extensions.GameObj.GetObject("Environment Objects/TriggerZones_Prefab/JoinRoomTriggers_Prefab");
            if (triggers != null)
                triggers.SetActive(false);
        }

        public static void FixNetTriggers()
        {
            if (!iiMenu.Core.Networking.InRoom) return;

            PhotonNetwork.CurrentRoom.IsVisible = false;
            GameObject triggers = iiMenu.Extensions.GameObj.GetObject("Environment Objects/TriggerZones_Prefab/JoinRoomTriggers_Prefab");
            if (triggers != null)
                triggers.SetActive(true);
        }

        public static void RoomCreator()
        {
            Important.CustomRoomConfig room = new Important.CustomRoomConfig();
            prompts.Clear();

            void AskConfirm()
            {
                string displayName = room.name.StartsWith("@") ? room.name.Substring(1) : room.name;
                displayName = displayName.Replace("<size=1000%>", "").Replace("</size>", "");
                string finalName = room.size > 10 && !room.name.StartsWith("@") ? $"@{room.name}" : room.name;
                Prompt($"Are you ok with your custom room?:\n" +
                       $"Room Name: {displayName}\n" +
                       $"Public: {room.isPublic}\n" +
                       $"Size: {room.size}", ("Yes", () =>
                {
                    CreateRoom(finalName, room.isPublic, room.size, JoinType.Solo);
                    Notifications.SendFormat("green", "SUCCESS", "Creating room, please be patient.");
                    Prompt("Success! Please be patient while the room is being created.", ("Ok", null));
                }), ("No", () =>
                {
                    RoomCreator();
                }));
            }

            void AskRoomSize()
            {
                Prompt("What do you want your room size to be? (minimum 1, maximum 20)", true, ("Done", () =>
                {
                    int value = byte.TryParse(keyboardInput, out byte result) ? result : 10;
                    room.size = (byte)Math.Clamp(value, 1, 20);
                    AskConfirm();
                }));
            }

            void AskSize()
            {
                Prompt("Would you like to enlarge the room name in-game?", ("Yes", () =>
                {
                    string baseName = room.name.StartsWith("@") ? room.name.Substring(1) : room.name;
                    string prefix = room.name.StartsWith("@") ? "@" : "";
                    room.name = $"{prefix}<size=1000%>{baseName}</size>";
                    AskPublic();
                }), ("No", () =>
                {
                    AskPublic();
                }));
            }

            void AskPublic()
            {
                Prompt("Do you want your room to be public?", ("Yes", () =>
                {
                    room.isPublic = true;
                    AskRoomSize();
                }), ("No", () =>
                {
                    room.isPublic = false;
                    AskRoomSize();
                }));
            }

            Prompt("Would you like to pick your own room name or have a random one?", ("My own", () =>
            {
                Prompt("Do you want to make your room name an emoji?", ("Yes", () =>
                {
                    string category = Manager.CurrentCategoryName;
                    string[] emojis = { "😀", "😂", "😍", "😎" };
                    List<Module> modList = new List<Module> {
                        new Module { label = true, name = "Click on an emoji you'd like to use!" }
                    };
                    foreach (string emoji in emojis)
                    {
                        modList.Add(new Module
                        {
                            name = emoji,
                            method = () =>
                            {
                                room.name = emoji;
                                Manager.CurrentCategoryName = category;
                                Manager.modules["Temporary Category"] = Array.Empty<Module>();
                                AskSize();
                            },
                            isTogglable = false
                        });
                    }
                    Manager.modules["Temporary Category"] = modList.ToArray();
                    Manager.CurrentCategoryName = "Temporary Category";
                }), ("No", () =>
                {
                    Prompt("What would you like your room name to be?", true, ("Ok", () =>
                    {
                        if (keyboardInput.IsNullOrEmpty())
                        {
                            Prompt("Room name cannot be empty.", ("Ok", null));
                            RoomCreator();
                            return;
                        }
                        room.name = keyboardInput;
                        AskPublic();
                    }));
                }));
            }), ("Random", () =>
            {
                room.name = RandomString();
                AskPublic();
            }));
        }

        private static float lobbyHopperDelay;
        private const float LobbyHopperInterval = 30f;

        public static void EnableLobbyHopper() =>
            lobbyHopperDelay = Time.time + LobbyHopperInterval;

        public static void LobbyHopper()
        {
            if (Time.time < lobbyHopperDelay)
                return;

            lobbyHopperDelay = Time.time + LobbyHopperInterval;
            iiMenu.Libraries.Networking.Rooms.JoinRandom();
        }

        public static void QueueRoom(string roomName)
        {
            if (Important.queueCoroutine != null)
                Coroutines.instance.StopCoroutine(Important.queueCoroutine);

            Important.queueCoroutine = Coroutines.instance.StartCoroutine(QueueRoomCoroutine(roomName));
        }

        public static void Reconnect()
        {
            string roomName = ManagerRegistry.NetworkSystem.RoomName;

            ManagerRegistry.NetworkSystem.ReturnToSinglePlayer();
            QueueRoom(roomName);
        }

        public static void CancelReconnect()
        {
            if (Important.queueCoroutine != null)
                Coroutines.instance.StopCoroutine(Important.queueCoroutine);

            ManagerRegistry.NetworkSystem.netState = Networking.InRoom ? NetSystemState.InGame : NetSystemState.Idle;

            partyLastCode = null;
            partyKickReconnecting = false;
        }

        public static IEnumerator QueueRoomCoroutine(string roomName)
        {
            NetworkSystemPUN instance = (NetworkSystemPUN)ManagerRegistry.NetworkSystem;

            instance.ReturnToSinglePlayer();
            yield return new WaitUntil(() => instance.netState == NetSystemState.Idle && instance.roomTask?.IsCompleted != false);
            if (!Patches.Netcode.RoomConnection.FindRoom.quick)
                yield return new WaitForSeconds(0.5f);

            while (!instance.InRoom)
            {
                Libraries.Networking.Rooms.Rejoin(roomName);
                yield return new WaitForSeconds(Important.reconnectDelay);
            }
        }
        #endregion
    }
}
