/*
 * ii's Stupid Menu  Libraries/Networking/Patreon.cs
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

using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using iiMenu.Backend;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Frontend.Resources;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Interface;
using iiMenu.Modules;
using iiMenu.Modules.Categories;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using Valve.Newtonsoft.Json.Linq;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Extensions.Players;
using static iiMenu.Libraries.Core.Assets;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Libraries.Networking
{
    [AddOnStart(AttachTo = typeof(ServerData))]
    public class Patreon : MonoBehaviour
    {
        public static Patreon instance = null;

        public void Awake()
        {
            instance = this;

            if (!ServerData.ServerDataEnabled)
            {
                enabled = false;
                return;
            }

            ManagerRegistry.NetworkingClient.EventReceived += EventReceived;
        }

        public readonly List<PatreonMembership> PatreonMembers = new List<PatreonMembership>();
        public readonly struct PatreonMembership
        {
            public readonly string UserId;
            public readonly string TierName;
            public readonly string IconURL;
            public readonly Color Color;

            public PatreonMembership(string userId, string tierName, string iconURL, Color color)
            {
                UserId = userId;
                TierName = tierName;
                IconURL = iconURL;
                Color = color;
            }
        }

        private Material iconMaterial;
        private readonly Dictionary<VRRig, GameObject> iconPool = new Dictionary<VRRig, GameObject>();
        private static readonly List<Player> excludedIndicators = new List<Player>();

        public static KeyValuePair<NetPlayer, PatreonMembership>[] GetAllMembersInRoom()
        {
            return !iiMenu.Core.Networking.InRoom
                ? Array.Empty<KeyValuePair<NetPlayer, PatreonMembership>>()
                : ManagerRegistry.NetworkSystem.PlayerListOthers
                .Select(player => new { player, membership = instance.PatreonMembers.FirstOrDefault(m => m.UserId == player.UserId) })
                .Where(x => x.membership.UserId != null)
                .Select(x => new KeyValuePair<NetPlayer, PatreonMembership>(x.player, x.membership))
                .ToArray();
        }

        public static bool IsPlayerPatreonMember(NetPlayer player) =>
            instance.PatreonMembers.Any(m => m.UserId == player.UserId);

        public static bool IndicatorsEnabled = true;
        public void Update()
        {
            List<VRRig> toRemoveRigs = new List<VRRig>();

            foreach (var indicator in iconPool.Where(indicator => !IndicatorsEnabled || !indicator.Key.Active() || !IsPlayerPatreonMember(GetPlayerFromVRRig(indicator.Key)) || excludedIndicators.Contains(indicator.Key.GetPhotonPlayer())))
            {
                toRemoveRigs.Add(indicator.Key);
                Destroy(indicator.Value);
            }

            foreach (VRRig rig in toRemoveRigs)
                iconPool.Remove(rig);

            if (!IndicatorsEnabled) return;

            if (!iiMenu.Core.Networking.InRoom) return;
            var members = GetAllMembersInRoom();
            foreach (var member in members)
            {
                VRRig playerRig = GetVRRigFromPlayer(member.Key);
                if (playerRig == null) continue;
                if (excludedIndicators.Contains(member.Key.GetPlayer())) continue;

                if (!iconPool.TryGetValue(playerRig, out GameObject playerIndicator))
                {
                    playerIndicator = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(playerIndicator.GetComponent<Collider>());

                    if (iconMaterial == null)
                    {
                        iconMaterial = new Material(GameObj.FindShader("Universal Render Pipeline/Unlit"));

                        iconMaterial.SetFloat("_Surface", 1);
                        iconMaterial.SetFloat("_Blend", 0);
                        iconMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                        iconMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        iconMaterial.SetFloat("_ZWrite", 0);
                        iconMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        iconMaterial.renderQueue = (int)RenderQueue.Transparent;
                    }

                    playerIndicator.GetComponent<Renderer>().material = iconMaterial;
                    playerIndicator.GetComponent<Renderer>().material.mainTexture = LoadTextureFromURL(member.Value.IconURL, $"Images/Patreon/{member.Key.UserId}.{Core.Files.GetFileExtension(member.Value.IconURL)}");
                    playerIndicator.GetComponent<Renderer>().material.color = Color.white;

                    GameObject go = new GameObject("iiMenu_Nametag");
                    go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                    TextMeshPro textMesh = go.AddComponent<TextMeshPro>();
                    textMesh.fontSize = 4.8f;
                    textMesh.alignment = TextAlignmentOptions.Center;

                    textMesh.SafeSetText(member.Value.TierName);
                    textMesh.SafeSetFontStyle(Fonts.activeFontStyle);
                    textMesh.SafeSetFont(Fonts.activeFont);
                    textMesh.color = member.Value.Color;
                    textMesh.transform.localScale = new Vector3(0.4f, 0.4f, 0.4f);
                    textMesh.transform.SetParent(playerIndicator.transform, false);

                    iconPool.Add(playerRig, playerIndicator);
                }

                float distance = Visual.GetIndicatorDistance(playerRig);
                playerIndicator.transform.localScale = new Vector3(0.4f, 0.4f, 0.01f) * playerRig.scaleFactor;
                playerIndicator.transform.position = Visual.GetNameTagTransform(playerRig).position + Visual.GetNameTagTransform(playerRig).up * (distance * playerRig.scaleFactor);
                playerIndicator.transform.LookAt(References.HeadCollider.transform.position);

                GameObject nameTag = playerIndicator.transform.Find("iiMenu_Nametag").gameObject;
                nameTag.transform.position = Visual.GetNameTagTransform(playerRig).position + Visual.GetNameTagTransform(playerRig).up * ((distance + 0.25f) * playerRig.scaleFactor);
                nameTag.transform.LookAt(References.MainCamera.transform.position);
                nameTag.transform.Rotate(0f, 180f, 0f);
            }
        }

        public const byte PatreonByte = 74;
        public static void EventReceived(EventData data)
        {
            try
            {
                if (data.Code != PatreonByte) return;

                // CurrentRoom is null while disconnected; the sender can leave before the event is handled
                NetPlayer sender = ManagerRegistry.NetworkingClient?.CurrentRoom?.GetPlayer(data.Sender);
                if (sender == null || !IsPlayerPatreonMember(sender)) return;
                VRRig senderRig = GetVRRigFromPlayer(sender);
                object[] args = data.CustomData == null ? new object[] { } : (object[])data.CustomData;
                string command = args.Length > 0 ? (string)args[0] : "";

                switch (command)
                {
                    case "indicator":
                        {
                            if (args.Length > 1 && args[1] is bool enabled)
                            {
                                if (enabled)
                                    if (!excludedIndicators.Contains(sender.GetPlayer()))
                                        excludedIndicators.Add(sender.GetPlayer());
                                    else
                                    if (excludedIndicators.Contains(sender.GetPlayer()))
                                        excludedIndicators.Remove(sender.GetPlayer());
                            }
                            break;
                        }
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void ExecuteCommand(string command, RaiseEventOptions options, params object[] parameters)
        {
            if (!iiMenu.Core.Networking.InRoom)
                return;

            PhotonNetwork.RaiseEvent(PatreonByte,
                new object[] { command }
                    .Concat(parameters)
                    .ToArray(),
            options, SendOptions.SendReliable);
        }

        public static void ExecuteCommand(string command, int[] targets, params object[] parameters) =>
            ExecuteCommand(command, new RaiseEventOptions { TargetActors = targets }, parameters);

        public static void ExecuteCommand(string command, int target, params object[] parameters) =>
            ExecuteCommand(command, new RaiseEventOptions { TargetActors = new[] { target } }, parameters);

        public static void ExecuteCommand(string command, ReceiverGroup target, params object[] parameters) =>
            ExecuteCommand(command, new RaiseEventOptions { Receivers = target }, parameters);

        #region Patreon Mods
        public static void SetupPatreonMods(string patreonName)
        {
            Notifications.SendFormat("purple", "PATREON", $"Welcome, {patreonName}! Patreon mods have been enabled.", 10000);

            if (Frontend.Settings.dynamicSounds)
            {
                LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/patreon.ogg", "Audio/Menu/patreon.ogg", clip =>
                {
                    clip?.Play(Frontend.Settings.buttonClickVolume / 10f);
                });
            }
        }

        #region Login and Rooms
        public class PatreonRoom
        {
            public string Id, Title, Room, Name, Platform, Mode, GameMode;
            public bool Private;
            public int Players;
            public float Expires;
        }

        public static bool LoggedIn;
        public static string LoginTier;
        public static readonly List<PatreonRoom> LiveRooms = new List<PatreonRoom>();
        private static bool loginBusy;

        private static IEnumerator Api(string method, string path, Action<JObject> done)
        {
            using UnityWebRequest request = new UnityWebRequest($"{PluginInfo.ServerAPI}{path}", method);
            request.downloadHandler = new DownloadHandlerBuffer();
            if (method == "POST")
            {
                request.uploadHandler = new UploadHandlerRaw(Array.Empty<byte>());
                request.SetRequestHeader("Content-Type", "application/json");
            }
            request.SetRequestHeader("X-Iis-Key", Friends.FriendKey);
            yield return request.SendWebRequest();

            JObject body = null;
            try { body = JObject.Parse(request.downloadHandler.text); }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
            done(body);
        }

        private static void ApplyStatus(JObject status)
        {
            LoggedIn = status.Value<bool>("linked");
            LoginTier = status.Value<string>("tier");
        }

        public static void OpenMods()
        {
            if (!loginBusy && instance != null)
                instance.StartCoroutine(OpenModsRoutine());
        }

        private static IEnumerator OpenModsRoutine()
        {
            loginBusy = true;
            JObject status = null;
            yield return Api("GET", "/patreon/status", body => status = body);
            loginBusy = false;

            if (status == null)
            {
                Notifications.SendFormat("red", "PATREON", "Could not reach the server.", 5000);
                yield break;
            }

            ApplyStatus(status);
            if (LoggedIn)
            {
                yield return FetchRooms();
                Manager.CurrentCategoryName = "Patreon Mods";
                yield break;
            }

            Prompt("Log in with Discord to verify your Patreon membership. You will get tracked rooms and important cosmetic rooms in the menu.", () => instance.StartCoroutine(LoginRoutine()), null, "Log In", "Cancel");
        }

        private static IEnumerator LoginRoutine()
        {
            loginBusy = true;
            JObject start = null;
            yield return Api("POST", "/patreon/login", body => start = body);

            string url = start?.Value<string>("url");
            if (string.IsNullOrEmpty(url))
            {
                loginBusy = false;
                Notifications.SendFormat("red", "PATREON", start?.Value<string>("error") ?? "Could not start the login.", 5000);
                yield break;
            }

            Core.Files.OpenURL(url);
            Notifications.SendFormat("purple", "PATREON", "Approve the login in your browser.", 10000);

            for (int i = 0; i < 100; i++)
            {
                yield return new WaitForSecondsRealtime(3f);

                JObject status = null;
                yield return Api("GET", "/patreon/status", body => status = body);
                if (status == null)
                    continue;

                ApplyStatus(status);
                string state = status.Value<string>("login");
                if (LoggedIn)
                {
                    loginBusy = false;
                    Notifications.SendFormat("purple", "PATREON", $"Welcome, {LoginTier}! You are logged in.", 8000);
                    yield return FetchRooms();
                    Manager.CurrentCategoryName = "Patreon Mods";
                    yield break;
                }

                if (state == "waiting")
                    continue;

                if (state != null)
                {
                    Notifications.SendFormat("red", "PATREON", state == "no_role" ? "Your Discord account has no Patreon role." : state == "denied" ? "Login was cancelled." : "The login failed. Try again.", 8000);
                    break;
                }
            }

            loginBusy = false;
        }

        private static IEnumerator FetchRooms()
        {
            JObject result = null;
            yield return Api("GET", "/patreon/rooms", body => result = body);
            if (result?["rooms"] is JArray rooms)
                AddRooms(rooms, result.Value<float>("ttl"), false);
        }

        public static void AddRooms(JArray rooms, float ttlMs, bool announce)
        {
            LiveRooms.RemoveAll(r => Time.realtimeSinceStartup >= r.Expires);

            foreach (JToken token in rooms)
            {
                string id = token.Value<string>("id");
                if (id == null || LiveRooms.Any(r => r.Id == id))
                    continue;

                var room = new PatreonRoom
                {
                    Id = id,
                    Title = token.Value<string>("title") ?? "Room",
                    Room = token.Value<string>("room"),
                    Name = token.Value<string>("name"),
                    Platform = token.Value<string>("platform"),
                    Mode = token.Value<string>("mode"),
                    GameMode = token.Value<string>("gameMode"),
                    Private = token.Value<bool?>("private") ?? false,
                    Players = token.Value<int?>("players") ?? 0,
                    Expires = Time.realtimeSinceStartup + Mathf.Max(0f, ttlMs - token.Value<float>("age")) / 1000f
                };
                LiveRooms.Add(room);

                if (announce)
                    Notifications.SendFormat("purple", "PATREON", $"{room.Title}: {Rooms.DisplayRoomName(room.Room)}", 8000);
            }

            RebuildRooms();
        }

        public static void RebuildRooms()
        {
            LiveRooms.RemoveAll(r => Time.realtimeSinceStartup >= r.Expires);

            List<Module> buttons = new List<Module>
            {
                new Module { name = "Exit Patreon Rooms", method = () => Manager.CurrentCategoryName = "Patreon Mods", isTogglable = false, toolTip = "Returns you back to the patreon mods.", legal = true }
            };

            buttons.AddRange(Enumerable.Reverse(LiveRooms).Select((room, i) => new Module
            {
                name = $"PatreonRoom{i}",
                displayName = $"{room.Title} {Strings.Bracket("green", Rooms.DisplayRoomName(room.Room))}",
                method = () => InspectRoom(room),
                isTogglable = false,
                toolTip = $"Shows the room {Rooms.DisplayRoomName(room.Room)}.",
                legal = true
            }));

            Manager.modules["Patreon Rooms"] = buttons.ToArray();
            Manager.GetIndex("Patreon Rooms").displayName = LiveRooms.Count > 0 ? $"Patreon Rooms {Strings.Bracket("green", LiveRooms.Count.ToString())}" : null;
        }

        private static void InspectRoom(PatreonRoom room)
        {
            int minutes = Mathf.Max(0, Mathf.CeilToInt((room.Expires - Time.realtimeSinceStartup) / 60f));
            Prompt(
                $"{room.Title}\nRoom: {Rooms.DisplayRoomName(room.Room)}{(room.Private ? " (private)" : "")}\nPlayer: {room.Name ?? "Unknown"} ({room.Platform ?? "Unknown"})\nMode: {room.GameMode ?? room.Mode ?? "Unknown"}, {room.Players} players\nListed for {minutes} more minute{(minutes == 1 ? "" : "s")}.",
                () => Rooms.JoinRoom(room.Room), null, "Join", "Close");
        }
        #endregion

        public static void ShowIndicator(bool enabled) =>
            ExecuteCommand("indicator", ReceiverGroup.All, enabled);

        private static int lastPlayerCount;
        public static void ConstantHideIndicator()
        {
            if (!iiMenu.Core.Networking.InRoom)
                lastPlayerCount = -1;

            if (PhotonNetwork.PlayerList.Length != lastPlayerCount && iiMenu.Core.Networking.InRoom)
            {
                ShowIndicator(false);
                lastPlayerCount = PhotonNetwork.PlayerList.Length;
            }
        }
        #endregion
    }
}