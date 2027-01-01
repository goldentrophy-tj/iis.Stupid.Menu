/*
 * ii's Stupid Menu  Patches/Netcode/ServerErrors.cs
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
using HarmonyLib;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using iiMenu.Modules;
using Photon.Pun;
using Photon.Realtime;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace iiMenu.Patches.Netcode
{
    /// <summary>Tells you why the server refused you or threw you out.</summary>
    public static class ServerErrors
    {
        private const short TooManyEvents = 253;
        private const string SpamGuard = "Anti RPC Spam";
        private static string AskedFile => $"{PluginInfo.BaseDirectory}/iiMenu_AskedAntiRPCSpam.txt";

        private static string reason;
        private static bool tooMuch;
        private static string lastShown;
        private static float shownAt;

        private static void Show(string error)
        {
            if (Frontend.Settings.disableServerErrorNotifications)
                return;
            if (error == lastShown && Time.realtimeSinceStartup - shownAt < 10f)
                return;
            lastShown = error;
            shownAt = Time.realtimeSinceStartup;
            Notifications.SendFormat("red", "SERVER", error);
        }

        private static string Text(string message, string fallback)
        {
            message = Strings.NoRichtextTags(message ?? "").Trim();
            return message.Length == 0 ? fallback : message.Length > 160 ? message.Substring(0, 160) + "..." : message;
        }

        private static string Text(DisconnectCause cause) => cause switch
        {
            DisconnectCause.ServerTimeout => "The server stopped hearing from you",
            DisconnectCause.ClientTimeout => "The server stopped responding",
            DisconnectCause.DisconnectByServerLogic => "The server kicked you",
            DisconnectCause.DisconnectByServerReasonUnknown => "The server kicked you without a reason",
            DisconnectCause.DisconnectByDisconnectMessage => "The server kicked you",
            DisconnectCause.DisconnectByOperationLimit => "Kicked for sending too much",
            DisconnectCause.MaxCcuReached => "The servers are full",
            DisconnectCause.InvalidAuthentication => "Invalid authentication",
            DisconnectCause.AuthenticationTicketExpired => "Your login expired",
            DisconnectCause.InvalidRegion => "This region is not available",
            DisconnectCause.DnsExceptionOnConnect => "Could not find the server",
            DisconnectCause.ExceptionOnConnect => "Could not connect to the server",
            _ => $"Disconnected: {cause}"
        };

        private static void AskAboutSpam()
        {
            if (!(Manager.GetIndex(SpamGuard) is { enabled: false }) || File.Exists(AskedFile))
                return;
            File.WriteAllText(AskedFile, "");
            Frontend.Prompts.Prompt("The server kicked you for sending too much. Do you want to turn on Anti RPC Spam? It stops events from being sent when there are too many.",
                ("Yes", () =>
                {
                    if (Manager.GetIndex(SpamGuard) is { enabled: false })
                        Manager.Toggle(SpamGuard);
                }), ("No", null));
        }

        [HarmonyPatch(typeof(NetworkSystemPUN), nameof(NetworkSystemPUN.OnJoinRoomFailed))]
        public class JoinFailed
        {
            public static void Prefix(short returnCode, string message)
            {
                if (returnCode != ErrorCode.GameDoesNotExist)
                    Show(Text(message, $"Could not join the room ({returnCode})"));
            }
        }

        [HarmonyPatch(typeof(NetworkSystemPUN), nameof(NetworkSystemPUN.OnCreateRoomFailed))]
        public class CreateFailed
        {
            public static void Prefix(short returnCode, string message) => Show(Text(message, $"Could not create the room ({returnCode})"));
        }

        [HarmonyPatch(typeof(NetworkSystem), nameof(NetworkSystem.CustomAuthenticationFailed))]
        public class LoginFailed
        {
            public static void Prefix(string debugMessage) => Show($"Custom authentication failed: {Text(debugMessage, "no reason given")}");
        }

        [HarmonyPatch(typeof(LoadBalancingClient), nameof(LoadBalancingClient.OnDisconnectMessageReceived))]
        public class Kicked
        {
            public static void Prefix(LoadBalancingClient __instance, DisconnectMessage obj)
            {
                if (__instance != PhotonNetwork.NetworkingClient)
                    return;
                tooMuch = obj.Code == TooManyEvents || (obj.DebugMessage ?? "").Contains("253");
                reason = $"{Text(obj.DebugMessage, tooMuch ? "Kicked for sending too much" : "The server kicked you")} ({obj.Code})";
            }
        }

        [HarmonyPatch(typeof(LoadBalancingClient), nameof(LoadBalancingClient.OnOperationResponse))]
        public class Refused
        {
            public static void Prefix(LoadBalancingClient __instance, OperationResponse operationResponse)
            {
                if (operationResponse.ReturnCode != ErrorCode.OperationLimitReached || __instance != PhotonNetwork.NetworkingClient)
                    return;
                tooMuch = true;
                reason = $"{Text(operationResponse.DebugMessage, "Kicked for sending too much")} ({operationResponse.OperationCode})";
            }
        }

        [HarmonyPatch(typeof(NetworkSystemPUN), nameof(NetworkSystemPUN.OnDisconnected))]
        public class Disconnected
        {
            public static void Prefix(DisconnectCause cause)
            {
                if (cause != DisconnectCause.None && cause != DisconnectCause.DisconnectByClientLogic)
                    Traffic.Dump($"{cause}, {reason ?? "no message"}");

                string known = reason;
                bool spam = tooMuch;
                reason = null;
                tooMuch = false;

                if (ApplicationQuittingState.IsQuitting || cause == DisconnectCause.None || cause == DisconnectCause.DisconnectByClientLogic || cause == DisconnectCause.CustomAuthenticationFailed)
                    return;
                Show(known ?? Text(cause));
                if (spam)
                    AskAboutSpam();
            }
        }

        /// <summary>What was sent in the last seconds, so a kick can be explained. Only codes and counts, nothing about who or where.</summary>
        [HarmonyPatch(typeof(PhotonPeer), nameof(PhotonPeer.SendOperation), typeof(byte), typeof(ParameterDictionary), typeof(SendOptions))]
        public static class Traffic
        {
            private const int Seconds = 10;
            private const int RaisedEvents = 256;
            private static bool master;
            private static int players;
            private static readonly Queue<(float time, int code)> sent = new Queue<(float, int)>();

            public static void Prefix(PhotonPeer __instance, byte operationCode, ParameterDictionary operationParameters)
            {
                if (__instance != PhotonNetwork.NetworkingClient?.LoadBalancingPeer)
                    return;

                // The room is already gone when the disconnect is reported
                if (PhotonNetwork.CurrentRoom != null)
                {
                    master = PhotonNetwork.IsMasterClient;
                    players = PhotonNetwork.CurrentRoom.PlayerCount;
                }

                int code = operationCode;
                if (operationCode == OperationCode.RaiseEvent && operationParameters != null && operationParameters.TryGetValue(ParameterCode.Code, out byte eventCode))
                    code = RaisedEvents + eventCode;

                float now = Time.realtimeSinceStartup;
                lock (sent)
                {
                    sent.Enqueue((now, code));
                    while (now - sent.Peek().time > Seconds)
                        sent.Dequeue();
                }
            }

            public static void Dump(string why)
            {
                (float time, string what)[] all;
                lock (sent)
                {
                    all = sent.Select(op => (op.time, op.code >= RaisedEvents ? $"253/{op.code - RaisedEvents}" : op.code.ToString())).ToArray();
                    sent.Clear();
                }

                float now = Time.realtimeSinceStartup;
                string perSecond = string.Join("\n", all.GroupBy(op => (int)(now - op.time)).OrderBy(second => second.Key).Select(second =>
                    $"-{second.Key}s: {second.Count()} ({string.Join(", ", second.GroupBy(op => op.what).OrderByDescending(kind => kind.Count()).Select(kind => $"{kind.Key} x{kind.Count()}"))})"));
                string enabled = string.Join(", ", Manager.modules.Where(category => category.Key != "Plugin Settings" && category.Key != "Temporary Category")
                    .SelectMany(category => category.Value).Where(module => module != null && module.enabled && !module.label).Select(module => module.name).Distinct());

                Core.Logs.LogWarning($"Disconnected: {why}\nMaster: {master}, players: {players}, sync rate: {PhotonNetwork.SerializationRate}, frame: {Time.unscaledDeltaTime:0.00}s\n{perSecond}\nLast: {string.Join(" ", all.Reverse().Take(30).Select(op => op.what))}\nOn: {enabled}");
            }
        }
    }
}
