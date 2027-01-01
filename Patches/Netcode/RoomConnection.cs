/*
 * ii's Stupid Menu  Patches/Netcode/RoomConnection.cs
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

using HarmonyLib;
using iiMenu.Libraries.Networking;
using iiMenu.Modules;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using InternalState = NetworkSystemPUN.InternalState;

namespace iiMenu.Patches.Netcode
{
    public class RoomConnection
    {
        [HarmonyPatch(typeof(NetworkSystemPUN), nameof(NetworkSystemPUN.ConnectToRoom))]
        public class ConnectToRoom
        {
            public static bool Prefix(string roomName, RoomConfig opts, int regionIndex = -1)
            {
                if (Manager.GetIndex("Anti Link").enabled)
                    iiMenu.Modules.Categories.Safety.ApplyAntiLink();

                if (Manager.GetIndex("Unlock Fan Club Subscription").enabled)
                {
                    if (opts.MaxPlayers == 20)
                        opts.MaxPlayers = 10;
                    if ((string)opts.CustomProps["fan_club"] == "true")
                        opts.CustomProps["fan_club"] = "false";
                }
                // Quest players without crossplay sit in PROTECTED rooms (ranked ones are tagged Quest), and the matchmaker filters on this tag
                if (Manager.GetIndex("Join Quest Rooms").enabled && opts.isPublic && opts.CustomProps != null && opts.CustomProps.ContainsKey("platform"))
                {
                    string tag = opts.CustomProps.ContainsKey("mmrTier") ? "Quest" : "PROTECTED";
                    opts.CustomProps["platform"] = tag;
                    if (opts.SearchFilter != null && opts.SearchFilter.ContainsKey("platform"))
                        opts.SearchFilter["platform"] = tag;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(NetworkSystemPUN), nameof(NetworkSystemPUN.MakeOrFindRoom))]
        public class FindRoom
        {
            public static bool quick;

            public static bool Prefix(NetworkSystemPUN __instance, string roomName, RoomConfig opts, int regionIndex, ref Task<NetJoinResult> __result)
            {
                // Following a friend already says which region to use
                if (regionIndex >= 0 || (!quick && !SinglePlayer.enabled && roomName != Rooms.rejoinRoom))
                    return true;

                __result = Find(__instance, roomName, opts);
                return false;
            }

            private static async Task<NetJoinResult> Find(NetworkSystemPUN network, string roomName, RoomConfig opts)
            {
                if (network.InRoom)
                    await network.InternalDisconnect();

                int known = quick || roomName == Rooms.rejoinRoom ? Rooms.RegionOf(roomName) : -1;
                IEnumerable<int> regions = Enumerable.Range(0, network.regionNames.Length);
                if (quick)
                    regions = regions.OrderBy(region => network.regionData[region].pingToRegion);

                foreach (int region in regions.OrderBy(region => region != known).ToArray())
                {
                    InternalState result = await TryRegion(network, roomName, opts, region);
                    if (Left(network))
                        return await FinishLeaving(network);

                    switch (result)
                    {
                        case InternalState.Searching_Joined:
                            Rooms.RememberRegion(roomName, region);
                            return NetJoinResult.Success;
                        case InternalState.Searching_JoinFailed_Full:
                            Rooms.RememberRegion(roomName, region);
                            return NetJoinResult.Failed_Full;
                        case InternalState.Searching_JoinFailed_Other:
                            Rooms.RememberRegion(roomName, region);
                            return NetJoinResult.Failed_Other;
                    }

                    if (region != known)
                        continue;

                    Rooms.RememberRegion(roomName, -1);
                    // No answer does not mean the room is gone, and going on could make a second one
                    if (result != InternalState.Searching_JoinFailed_NotFound)
                        return NetJoinResult.Failed_Other;
                }

                return await Create(network, roomName, opts);
            }

            private static async Task<InternalState> TryRegion(NetworkSystemPUN network, string roomName, RoomConfig opts, int region)
            {
                if (await Connect(network, opts, region))
                {
                    network.internalState = InternalState.Searching_Joining;
                    PhotonNetwork.JoinRoom(roomName);
                    await Until(() => Left(network) || network.internalState != InternalState.Searching_Joining);
                }

                InternalState result = network.internalState;
                if (result != InternalState.Searching_Joined && !Left(network) && PhotonNetwork.NetworkClientState != ClientState.Disconnected)
                {
                    network.internalState = InternalState.Searching_Disconnecting;
                    PhotonNetwork.Disconnect();
                    await Until(() => Left(network) || network.internalState == InternalState.Searching_Disconnected);
                }

                return result;
            }

            private static async Task<NetJoinResult> Create(NetworkSystemPUN network, string roomName, RoomConfig opts)
            {
                int region = opts.createRegionIndex >= 0 && opts.createRegionIndex < network.regionNames.Length ? opts.createRegionIndex : network.lowestPingRegionIndex;
                if (await Connect(network, opts, region))
                {
                    network.internalState = InternalState.Searching_Creating;
                    PhotonNetwork.CreateRoom(roomName, opts.ToPUNOpts());
                    await Until(() => Left(network) || network.internalState != InternalState.Searching_Creating);
                }

                if (Left(network))
                    return await FinishLeaving(network);

                return network.internalState == InternalState.Searching_Created ? NetJoinResult.FallbackCreated : NetJoinResult.Failed_Other;
            }

            private static async Task<bool> Connect(NetworkSystemPUN network, RoomConfig opts, int region)
            {
                network.internalState = InternalState.ConnectingToMaster;
                PhotonNetwork.PhotonServerSettings.AppSettings.FixedRegion = network.regionNames[region];
                network.currentRegionIndex = region;
                network.UpdateZoneInfo(opts.isPublic);
                PhotonNetwork.ConnectUsingSettings();
                await Until(() => Left(network) || network.internalState == InternalState.ConnectedToMaster);
                return !Left(network) && network.internalState == InternalState.ConnectedToMaster;
            }

            private static bool Left(NetworkSystemPUN network) =>
                network.netState != NetSystemState.Connecting;

            // The next join needs the login ticket that is still being renewed after leaving
            private static async Task<NetJoinResult> FinishLeaving(NetworkSystemPUN network)
            {
                await Until(() => network.netState != NetSystemState.Disconnecting &&
                    (network.nonceRefreshed || !(PhotonNetwork.AuthValues?.AuthPostData is Dictionary<string, object>)));
                return NetJoinResult.Failed_Other;
            }

            private static async Task Until(Func<bool> done)
            {
                float timeout = Time.realtimeSinceStartup + 10f;
                while (!done() && Time.realtimeSinceStartup < timeout)
                {
                    if (quick)
                        PhotonHandler.SendAsap = true;
                    await Task.Yield();
                }
            }
        }
    }
}
