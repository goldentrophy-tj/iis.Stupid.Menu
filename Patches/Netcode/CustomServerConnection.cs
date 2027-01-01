/*
 * ii's Stupid Menu  Patches/Netcode/CustomServerConnection.cs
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

using GorillaNetworking;
using HarmonyLib;
using iiMenu.Libraries.Networking;
using Photon.Pun;
using Photon.Realtime;
using PlayFab;
using PlayFab.CloudScriptModels;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;

namespace iiMenu.Patches.Netcode
{
    public class CustomServerConnection
    {
        private static readonly HashSet<string> customAddresses = new HashSet<string>();

        [HarmonyPatch(typeof(LoadBalancingClient), nameof(LoadBalancingClient.GetNameServerAddress))]
        public class Address
        {
            public static bool Prefix(ref string __result)
            {
                if (!CustomServers.Enabled)
                    return true;

                __result = CustomServers.Address;
                customAddresses.Add(__result);
                return false;
            }
        }

        // Goes by the address being talked to, not the toggle, so a switch halfway through a connection can't send the real login
        [HarmonyPatch]
        public class Login
        {
            public static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(LoadBalancingPeer), nameof(LoadBalancingPeer.OpAuthenticate));
                yield return AccessTools.Method(typeof(LoadBalancingPeer), nameof(LoadBalancingPeer.OpAuthenticateOnce));
            }

            public static void Prefix(LoadBalancingPeer __instance, ref AuthenticationValues authValues)
            {
                if (__instance.ServerAddress != null && customAddresses.Contains(__instance.ServerAddress))
                    authValues = new AuthenticationValues { AuthType = CustomAuthenticationType.Custom, AuthGetParameters = "key=" + CustomServers.Key };
            }
        }

        [HarmonyPatch(typeof(GorillaComputer), nameof(GorillaComputer.GeneralFailureMessage))]
        public class Failure
        {
            public static bool Prefix(string failMessage, GorillaComputer.FailureScreen kind) =>
                CustomServers.ShouldShowFailure(failMessage, kind);
        }

        [HarmonyPatch(typeof(HowManyMonke), nameof(HowManyMonke.FetchThisMany))]
        public class PlayerCount
        {
            public static bool Prefix(ref Task<int> __result)
            {
                if (!CustomServers.Enabled)
                    return true;

                __result = Task.FromResult(CustomServers.PlayerCount);
                return false;
            }
        }

        // PlayFab has never heard of a custom server's user ids, and the game keeps a player's cosmetics hidden until it answers
        [HarmonyPatch(typeof(PlayerCosmeticsSystem), nameof(PlayerCosmeticsSystem.NewCosmeticsPath))]
        public class CosmeticLookup
        {
            private const string Owned = "{\"Slingshot\":null}";

            public static bool Prefix()
            {
                if (!CustomServers.Enabled)
                    return true;

                while (PlayerCosmeticsSystem.playersToLookUp.Count > 0)
                {
                    NetPlayer player = PlayerCosmeticsSystem.playersToLookUp.Dequeue();
                    if (!player.InRoom)
                        continue;

                    if (!PlayerCosmeticsSystem.userCosmeticCallback.TryGetValue(player.ActorNumber, out IUserCosmeticsCallback rig))
                    {
                        PlayerCosmeticsSystem.userCosmeticsWaiting[player.ActorNumber] = Owned;
                        continue;
                    }

                    // An unchanged answer is refused twice before it is taken
                    rig.PendingUpdate = false;
                    for (int i = 0; i < 3 && !rig.OnGetUserCosmetics(Owned); i++) { }
                }

                return false;
            }
        }

        // The game knows the local player by their real id, so their own voice coming back was thrown away
        [HarmonyPatch(typeof(MonkeAgentVoice), nameof(MonkeAgentVoice.FindPUNPlayer))]
        public class OwnVoice
        {
            public static void Postfix(string id, ref NetPlayer __result)
            {
                if (__result == null && CustomServers.Enabled && id != null && id == PhotonNetwork.LocalPlayer.UserId)
                    __result = NetworkSystem.Instance.LocalPlayer;
            }
        }

        // Without a game login there is no ticket to refresh, and the game would wait for one forever
        [HarmonyPatch(typeof(NetworkSystem), nameof(NetworkSystem.RefreshNonce))]
        public class Ticket
        {
            public static bool Prefix(ref Task __result)
            {
                if (!CustomServers.Enabled || PhotonNetwork.AuthValues?.AuthPostData is Dictionary<string, object>)
                    return true;

                __result = Task.CompletedTask;
                return false;
            }
        }

        // Banned players have no PlayFab login, and the game throws or waits forever when it asks for anything
        private static readonly PlayFabError unavailable = new PlayFabError { Error = PlayFabErrorCode.ServiceUnavailable, ErrorMessage = "Not available on custom servers" };

        [HarmonyPatch(typeof(PlayFabCloudScriptAPI), nameof(PlayFabCloudScriptAPI.ExecuteFunction))]
        public class CloudFunction
        {
            public static bool Prefix(ExecuteFunctionRequest request, Action<ExecuteFunctionResult> resultCallback, Action<PlayFabError> errorCallback)
            {
                if (!CustomServers.Enabled)
                    return true;

                switch (request.FunctionName)
                {
                    // These send custom server rooms and user ids, which mean nothing to PlayFab
                    case "ShouldUserAutomutePlayer":
                    case "BroadcastMyRoomV2":
                    case "Gorillanalytics":
                        resultCallback?.Invoke(new ExecuteFunctionResult { FunctionName = request.FunctionName, FunctionResult = "{}" });
                        return false;
                }

                if (PlayFabCloudScriptAPI.IsEntityLoggedIn())
                    return true;

                errorCallback?.Invoke(unavailable);
                return false;
            }
        }

        [HarmonyPatch]
        public class PlayerData
        {
            public static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(PlayFabClientAPI), nameof(PlayFabClientAPI.GetUserData));
                yield return AccessTools.Method(typeof(PlayFabClientAPI), nameof(PlayFabClientAPI.GetSharedGroupData));
            }

            public static bool Prefix(Action<PlayFabError> errorCallback)
            {
                if (!CustomServers.Enabled || PlayFabClientAPI.IsClientLoggedIn())
                    return true;

                errorCallback?.Invoke(unavailable);
                return false;
            }
        }

        // Searches PlayFab for a friend's room for 15 seconds, and custom server rooms are never there
        [HarmonyPatch(typeof(NetworkSystemPUN), nameof(NetworkSystemPUN.JoinFriendsRoom))]
        public class FollowFriend
        {
            public static bool Prefix(ref Task __result)
            {
                if (!CustomServers.Enabled)
                    return true;

                __result = Task.CompletedTask;
                return false;
            }
        }

        // Keeps custom server matches off the real ranked servers, which can also kick you when they don't know the match
        [HarmonyPatch]
        public class RankedMatch
        {
            public static IEnumerable<MethodBase> TargetMethods()
            {
                Type api = typeof(GorillaTagCompetitiveServerApi);
                yield return AccessTools.Method(api, nameof(GorillaTagCompetitiveServerApi.RequestCreateMatchId));
                yield return AccessTools.Method(api, nameof(GorillaTagCompetitiveServerApi.RequestValidateMatchJoin));
                yield return AccessTools.Method(api, nameof(GorillaTagCompetitiveServerApi.RequestPingRoom));
                yield return AccessTools.Method(api, nameof(GorillaTagCompetitiveServerApi.RequestSubmitMatchScores), new[] { typeof(string), typeof(List<RankedMultiplayerScore.PlayerScore>) });
            }

            public static bool Prefix() =>
                !CustomServers.Enabled;
        }
    }
}
