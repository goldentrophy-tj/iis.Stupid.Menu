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
using iiMenu.Modules.Classes;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using Valve.Newtonsoft.Json.Linq;
using static iiMenu.Frontend.Keyboard;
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
            MembersChanged();

            if (!ServerData.ServerDataEnabled)
            {
                enabled = false;
                return;
            }

            ManagerRegistry.NetworkingClient.EventReceived += EventReceived;

            RefreshStatus();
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
        private readonly List<VRRig> staleRigs = new List<VRRig>();
        private static readonly List<Player> excludedIndicators = new List<Player>();

        public static KeyValuePair<NetPlayer, PatreonMembership>[] GetAllMembersInRoom()
        {
            if (!iiMenu.Core.Networking.InRoom || instance.PatreonMembers.Count == 0)
                return Array.Empty<KeyValuePair<NetPlayer, PatreonMembership>>();

            List<KeyValuePair<NetPlayer, PatreonMembership>> found = null;
            foreach (NetPlayer player in ManagerRegistry.NetworkSystem.PlayerListOthers)
            {
                int index = MemberIndex(player.UserId);
                if (index >= 0)
                    (found ??= new List<KeyValuePair<NetPlayer, PatreonMembership>>()).Add(new KeyValuePair<NetPlayer, PatreonMembership>(player, instance.PatreonMembers[index]));
            }

            return found == null ? Array.Empty<KeyValuePair<NetPlayer, PatreonMembership>>() : found.ToArray();
        }

        private static int MemberIndex(string userId)
        {
            if (userId == null)
                return -1;

            if (memberIndexes == null)
            {
                memberIndexes = new Dictionary<string, int>();
                for (int i = 0; i < instance.PatreonMembers.Count; i++)
                    memberIndexes.TryAdd(instance.PatreonMembers[i].UserId, i);
            }

            return memberIndexes.TryGetValue(userId, out int index) ? index : -1;
        }

        private static Dictionary<string, int> memberIndexes;
        internal static void MembersChanged() => memberIndexes = null;

        public static bool IsPlayerPatreonMember(NetPlayer player) =>
            MemberIndex(player.UserId) >= 0;

        public static bool PatreonModsEnabled = true;
        public void Update()
        {
            UpdateSigns();

            if (iconPool.Count > 0)
            {
                staleRigs.Clear();
                foreach (KeyValuePair<VRRig, GameObject> indicator in iconPool)
                {
                    if (PatreonModsEnabled && indicator.Key.Active() && IsPlayerPatreonMember(GetPlayerFromVRRig(indicator.Key)) && !excludedIndicators.Contains(indicator.Key.GetPhotonPlayer()))
                        continue;

                    staleRigs.Add(indicator.Key);
                    Destroy(indicator.Value);
                }

                foreach (VRRig rig in staleRigs)
                    iconPool.Remove(rig);
            }

            if (!PatreonModsEnabled) return;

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
                playerIndicator.transform.localScale = new Vector3(0.4f, 0.4f, 0.01f) * (playerRig.scaleFactor * Visual.indicatorScale);
                Transform anchor = Visual.GetNameTagTransform(playerRig);
                Vector3 anchorPosition = anchor.position;
                Vector3 anchorUp = anchor.up;
                playerIndicator.transform.position = anchorPosition + anchorUp * (distance * playerRig.scaleFactor);
                playerIndicator.transform.LookAt(References.HeadCollider.transform.position);

                Transform nameTag = playerIndicator.transform.GetChild(0);
                nameTag.position = anchorPosition + anchorUp * ((distance + 0.25f * Visual.indicatorScale) * playerRig.scaleFactor);
                nameTag.LookAt(References.MainCamera.transform.position);
                nameTag.Rotate(0f, 180f, 0f);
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
                                if (!enabled)
                                    excludedIndicators.Remove(sender.GetPlayer());
                                else if (!excludedIndicators.Contains(sender.GetPlayer()))
                                    excludedIndicators.Add(sender.GetPlayer());
                            }
                            break;
                        }
                    case "sign":
                        {
                            if (args.Length > 1 && args[1] is bool holding)
                            {
                                if (holding)
                                    signOwners.Add(sender.GetPlayer());
                                else
                                    signOwners.Remove(sender.GetPlayer());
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
            public string Id, Who;
            public float Expires;
        }

        public static bool LoggedIn;
        public static bool TrackerUnlocked;
        public static string LoginTier;
        public static readonly List<PatreonRoom> LiveRooms = new List<PatreonRoom>();
        private static bool loginBusy;
        private static float lastRequest;

        private static IEnumerator Api(string method, string path, Action<JObject> done, string payload = null)
        {
            using UnityWebRequest request = new UnityWebRequest($"{PluginInfo.ServerAPI}{path}", method);
            request.downloadHandler = new DownloadHandlerBuffer();
            if (method == "POST")
            {
                request.uploadHandler = new UploadHandlerRaw(payload == null ? Array.Empty<byte>() : System.Text.Encoding.UTF8.GetBytes(payload));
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
            TrackerUnlocked = LoggedIn && status.Value<bool>("tracker");
            LoginTier = status.Value<string>("tier");
        }

        public static void OpenMods()
        {
            if (loginBusy || instance == null)
                return;

            // Set the category here, not in the coroutine: the menu redraws once the button's method returns, so a name
            // set after a network round-trip would land on a page that was already drawn.
            if (LoggedIn)
                Manager.CurrentCategoryName = "Patreon Mods";

            instance.StartCoroutine(OpenModsRoutine(LoggedIn));
        }

        /// <summary>Re-reads the login without prompting. Called at startup so saved Patreon mods know if they may run.</summary>
        public static void RefreshStatus()
        {
            if (instance != null)
                instance.StartCoroutine(RefreshStatusRoutine());
        }

        private static IEnumerator RefreshStatusRoutine()
        {
            JObject status = null;
            yield return Api("GET", "/patreon/status", body => status = body);
            if (status != null)
                ApplyStatus(status);
        }

        /// <summary>
        /// Called when someone clicks a Patreon module without a verified login. Asks them to log in
        /// instead of silently doing nothing, so search results and quick actions are covered too.
        /// </summary>
        public static void RequireLogin() =>
            RequestAccess(null);

        /// <summary>
        /// Runs granted once the player is logged in. Checks the server first if we never did, and asks
        /// for a login (retrying granted after it succeeds) if they are not a member.
        /// </summary>
        public static void RequestAccess(Action granted)
        {
            if (LoggedIn)
            {
                granted?.Invoke();
                return;
            }

            if (instance == null || Time.realtimeSinceStartup - lastRequest < 5f)
                return;

            lastRequest = Time.realtimeSinceStartup;
            instance.StartCoroutine(RequestAccessRoutine(granted));
        }

        private static IEnumerator RequestAccessRoutine(Action granted)
        {
            JObject status = null;
            yield return Api("GET", "/patreon/status", body => status = body);

            if (status == null)
            {
                Notifications.SendFormat("red", "PATREON", "Could not reach the server.", 5000);
                yield break;
            }

            ApplyStatus(status);
            if (LoggedIn)
            {
                granted?.Invoke();
                yield break;
            }

            Notifications.SendFormat("red", "PATREON", "This mod requires a Patreon login.");
            Prompt("Log in with Discord to verify your Patreon membership and use Patreon mods.", ("Log In", () => instance.StartCoroutine(LoginRoutine(granted))), ("Cancel", null));
        }


        private static void ShowMods()
        {
            Manager.CurrentCategoryName = "Patreon Mods";
            Frontend.Core.SoftReloadMenu();
        }

        private static IEnumerator OpenModsRoutine(bool opened)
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
                if (!opened)
                    ShowMods();

                yield return FetchRooms();
                yield break;
            }

            if (opened && Manager.CurrentCategoryName == "Patreon Mods")
            {
                Manager.CurrentCategoryName = "Main";
                Frontend.Core.SoftReloadMenu();
            }

            Prompt("Log in with Discord to verify your Patreon membership. You will get tracked rooms and important cosmetic rooms in the menu.", ("Log In", () => instance.StartCoroutine(LoginRoutine())), ("Cancel", null));
        }

        private static IEnumerator LoginRoutine(Action granted = null)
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
                    if (granted != null)
                        granted();
                    else
                        ShowMods();
                    yield break;
                }

                if (state == "waiting")
                    continue;

                if (state != null)
                {
                    Notifications.SendFormat("red", "PATREON", state == "no_role" ? "Your Discord account has no Patreon role."
                        : state == "denied" ? "Login was cancelled."
                        : state == "not_linked" ? "Run /link in the Discord server with your user ID first, then log in."
                        : "The login failed. Try again.", 8000);
                    break;
                }
            }

            loginBusy = false;
        }

        /// <summary>
        /// Opens the tracker. Rooms arrive as "who was found" only; the room code is asked for
        /// one button press at a time, so the tracker cannot be used as a free room lookup.
        /// </summary>
        public static void OpenTracker()
        {
            if (LoggedIn && !TrackerUnlocked)
            {
                Notifications.SendFormat("red", "PATREON", "The Player Tracker needs The Cooler Supporter tier or higher.", 8000);
                return;
            }
            RequestAccess(() =>
            {
                // Same reason as OpenMods: the category has to change during the press, before the menu redraws.
                // RebuildRooms first so the category exists even when no rooms have arrived yet.
                RebuildRooms();
                Manager.CurrentCategoryName = "Player Tracker";
                Frontend.Core.SoftReloadMenu();
                instance.StartCoroutine(OpenTrackerRoutine());
            });
        }

        private static IEnumerator OpenTrackerRoutine()
        {
            yield return FetchRooms();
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
                    Who = token.Value<string>("who") ?? "Unknown",
                    Expires = Time.realtimeSinceStartup + Mathf.Max(0f, ttlMs - token.Value<float>("age")) / 1000f
                };
                LiveRooms.Add(room);

                if (announce)
                    Notifications.SendFormat("purple", "PATREON", $"{room.Who} was found. Open the Player Tracker for room info.", 8000);
            }

            RebuildRooms();
        }

        public static void RebuildRooms()
        {
            LiveRooms.RemoveAll(r => Time.realtimeSinceStartup >= r.Expires);

            List<Module> buttons = new List<Module>
            {
                new Module { name = "Exit Player Tracker", method = () => Manager.CurrentCategoryName = "Patreon Mods", isTogglable = false, toolTip = "Returns you back to the patreon mods.", legal = true }
            };

            buttons.AddRange(Enumerable.Reverse(LiveRooms).Select((room, i) => new Module
            {
                name = $"PatreonRoom{i}",
                displayName = room.Who,
                method = () => InspectRoom(room),
                isTogglable = false,
                toolTip = "Asks for the room this player was found in.",
                legal = true
            }));

            Manager.modules["Player Tracker"] = buttons.ToArray();

            Module trackerButton = Manager.GetIndex("Player Tracker");
            if (trackerButton != null)
                trackerButton.displayName = LiveRooms.Count > 0 ? $"Player Tracker {Strings.Bracket("green", LiveRooms.Count.ToString())}" : null;

            if (Manager.CurrentCategoryName == "Player Tracker")
                Frontend.Core.SoftReloadMenu();
        }

        private static void InspectRoom(PatreonRoom room)
        {
            if (instance == null)
                return;

            instance.StartCoroutine(InspectRoomRoutine(room));
        }

        private static IEnumerator InspectRoomRoutine(PatreonRoom room)
        {
            JObject result = null;
            yield return Api("POST", "/patreon/roominfo", body => result = body, "{\"id\":\"" + room.Id + "\"}");

            if (result == null)
            {
                Notifications.SendFormat("red", "PATREON", "Could not reach the server.", 5000);
                yield break;
            }

            string error = result.Value<string>("error");
            if (error != null)
            {
                int retry = result.Value<int?>("retry") ?? 0;
                Notifications.SendFormat("red", "PATREON", retry > 0 ? $"{error} Try again in {retry}s." : error, 5000);
                yield break;
            }

            string code = result.Value<string>("room");
            if (string.IsNullOrEmpty(code))
            {
                Notifications.SendFormat("red", "PATREON", "That room is no longer listed.", 5000);
                yield break;
            }

            int minutes = Mathf.Max(0, Mathf.CeilToInt((result.Value<float?>("expires") ?? 0f) / 60000f));
            int players = result.Value<int?>("players") ?? 0;
            Prompt($"{result.Value<string>("who") ?? room.Who}\nRoom: {Rooms.DisplayRoomName(code)}{(result.Value<bool?>("private") == true ? " (private)" : "")}\nMode: {result.Value<string>("gameMode") ?? result.Value<string>("mode") ?? "Unknown"}, {players} players", ("Join", () => Rooms.JoinRoom(code)), ("Close", null));
        }

        public static readonly List<string> TrackerResults = new List<string>();
        public static string TrackerResultsTitle;
        private static float lastTrackerRequest = -100f;
        private static bool trackerBusy;

        private static string JsonEscape(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "";

            System.Text.StringBuilder builder = new System.Text.StringBuilder(value.Length);
            foreach (char c in value)
            {
                switch (c)
                {
                    case '\\': builder.Append("\\\\"); break;
                    case '"': builder.Append("\\\""); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                            builder.Append("\\u").Append(((int)c).ToString("x4"));
                        else
                            builder.Append(c);
                        break;
                }
            }
            return builder.ToString();
        }

        private static string TrackerPayload(string action, string q) =>
            string.IsNullOrEmpty(q)
                ? $"{{\"action\":\"{JsonEscape(action)}\"}}"
                : $"{{\"action\":\"{JsonEscape(action)}\",\"q\":\"{JsonEscape(q)}\"}}";

        public static void OpenTrackerMenu()
        {
            if (LoggedIn && !TrackerUnlocked)
            {
                Notifications.SendFormat("red", "PATREON", "The Player Tracker needs The Cooler Supporter tier or higher.", 8000);
                return;
            }
            RequestAccess(() =>
            {
                // Same reason as OpenTracker: build the category before the menu redraws into it, or the redraw
                // walks a category that does not exist yet.
                RebuildTrackerResults();
                Manager.CurrentCategoryName = "Tracker";
                Frontend.Core.SoftReloadMenu();
            });
        }

        public static void RebuildTrackerResults()
        {
            List<Module> buttons = new List<Module>
            {
                new Module { name = "Exit Tracker", method = () => Manager.CurrentCategoryName = "Patreon Mods", isTogglable = false, toolTip = "Returns you back to the patreon mods.", legal = true }
            };

            for (int i = 0; i < TrackerResults.Count; i++)
            {
                int index = i;
                buttons.Add(new Module
                {
                    name = $"TrackerResult{i}",
                    displayName = TrackerResults[i],
                    method = () => ShowTrackerResult(index),
                    isTogglable = false,
                    toolTip = "Shows the full tracker result.",
                    legal = true
                });
            }

            buttons.Add(new Module { name = "Clear Results", method = ClearTrackerResults, isTogglable = false, toolTip = "Clears the tracker results.", legal = true });
            buttons.Add(new Module { name = "Cosmetic Lookup", method = TrackerCosmetic, isTogglable = false, toolTip = "Looks up who owns a cosmetic by its code.", legal = true });
            buttons.Add(new Module { name = "ID Lookup", method = TrackerId, isTogglable = false, toolTip = "Looks up a player by their user ID.", legal = true });
            buttons.Add(new Module { name = "Nickname Lookup", method = TrackerNick, isTogglable = false, toolTip = "Looks up players by nickname.", legal = true });
            buttons.Add(new Module { name = "DB Lookup", method = TrackerDb, isTogglable = false, toolTip = "Pulls a player's full tracker profile by user ID.", legal = true });
            buttons.Add(new Module { name = "Room Lookup", method = TrackerRoom, isTogglable = false, toolTip = "Looks up who was seen in a room by its code.", legal = true });
            buttons.Add(new Module { name = "All Rooms", method = TrackerRooms, isTogglable = false, toolTip = "Lists the tracked and important rooms.", legal = true });
            buttons.Add(new Module { name = "Track User", method = TrackerTrack, isTogglable = false, toolTip = "Tracks a player so you are told when they are found in a room. The King tier only.", legal = true });
            buttons.Add(new Module { name = "Untrack User", method = TrackerUntrack, isTogglable = false, toolTip = "Stops tracking a player. The King tier only.", legal = true });
            buttons.Add(new Module { name = "My Tracks", method = TrackerMyTracks, isTogglable = false, toolTip = "Lists the players you are tracking. The King tier only.", legal = true });
            buttons.Add(new Module { name = "Player History Gun", method = TrackerDbGun, toolTip = "Points at a player and pulls their full tracker profile.", legal = true });

            Manager.modules["Tracker"] = buttons.ToArray();

            if (Manager.CurrentCategoryName == "Tracker")
                Frontend.Core.SoftReloadMenu();
        }

        private static void ClearTrackerResults()
        {
            TrackerResults.Clear();
            TrackerResultsTitle = null;
            RebuildTrackerResults();
        }

        private static void ShowTrackerResult(int index)
        {
            if (index < 0 || index >= TrackerResults.Count)
                return;

            Prompt(string.IsNullOrEmpty(TrackerResultsTitle) ? TrackerResults[index] : $"{TrackerResultsTitle}\n\n{TrackerResults[index]}", ("Done", null));
        }

        public static void TrackerQuery(string action, string q, string displayTitle = null)
        {
            if (instance == null)
                return;

            q = q?.Trim();
            if (action != "rooms" && action != "tracks" && string.IsNullOrEmpty(q))
            {
                Notifications.SendFormat("red", "TRACKER", "You must enter something to search for.", 4000);
                return;
            }

            if (action == "cosmetic")
            {
                q = q.ToUpper();
                if (!q.EndsWith("."))
                    q += ".";
            }
            else if (action == "id" || action == "db" || action == "room")
                q = q.ToUpper();

            instance.StartCoroutine(TrackerQueryRoutine(action, q, displayTitle));
        }

        private static IEnumerator TrackerQueryRoutine(string action, string q, string displayTitle)
        {
            if (trackerBusy || Time.realtimeSinceStartup - lastTrackerRequest < 3f)
            {
                Notifications.SendFormat("red", "TRACKER", "Slow down.", 3000);
                yield break;
            }

            trackerBusy = true;
            lastTrackerRequest = Time.realtimeSinceStartup;
            JObject result = null;
            yield return Api("POST", "/patreon/tracker", body => result = body, TrackerPayload(action, q));
            trackerBusy = false;

            if (result == null)
            {
                Notifications.SendFormat("red", "TRACKER", "Could not reach the server.", 6000);
                yield break;
            }

            string error = result.Value<string>("error");
            if (error != null)
            {
                int retry = result.Value<int?>("retry") ?? 0;
                Notifications.SendFormat("red", "TRACKER", retry > 0 ? $"{error} Try again in {retry}s." : error, 6000);
                yield break;
            }

            TrackerResults.Clear();
            TrackerResultsTitle = result.Value<string>("title") ?? displayTitle;
            string text = result.Value<string>("text");
            if (!string.IsNullOrEmpty(text))
            {
                foreach (string line in text.Split('\n'))
                {
                    string row = line.TrimEnd('\r');
                    if (row.Length > 0)
                        TrackerResults.Add(row);
                }
            }

            Manager.CurrentCategoryName = "Tracker";
            RebuildTrackerResults();
        }

        public static void TrackerCosmetic() =>
            Prompt("What cosmetic code would you like to look up?", true, ("Search", () => TrackerQuery("cosmetic", keyboardInput)), ("Cancel", null));

        public static void TrackerNick() =>
            Prompt("What nickname would you like to look up?", true, ("Search", () => TrackerQuery("nick", keyboardInput)), ("Cancel", null));

        public static void TrackerId() =>
            Prompt("What user ID would you like to look up?", true, ("Search", () => TrackerQuery("id", keyboardInput)), ("Cancel", null));

        public static void TrackerDb() =>
            Prompt("What user ID would you like the full profile for?", true, ("Search", () => TrackerQuery("db", keyboardInput)), ("Cancel", null));

        public static void TrackerRoom() =>
            Prompt("What room code would you like to look up?", true, ("Search", () => TrackerQuery("room", keyboardInput)), ("Cancel", null));

        public static void TrackerRooms() =>
            TrackerQuery("rooms", null);

        public static void TrackerTrack() =>
            Prompt("What user ID would you like to track?", true, ("Track", () => TrackerQuery("track", keyboardInput)), ("Cancel", null));

        public static void TrackerUntrack() =>
            Prompt("What user ID would you like to untrack?", true, ("Untrack", () => TrackerQuery("untrack", keyboardInput)), ("Cancel", null));

        public static void TrackerMyTracks() =>
            TrackerQuery("tracks", null);

        public static void TrackerDbGun()
        {
            if (instance == null)
                return;

            GunLibrary.Target(lockTarget =>
            {
                if (trackerBusy || Time.realtimeSinceStartup - lastTrackerRequest < 3f)
                    return;

                var player = lockTarget.GetPlayer();
                if (player == null || string.IsNullOrEmpty(player.UserId))
                    return;

                Notifications.SendFormat("purple", "TRACKER", $"Looking up {player.NickName}.");
                TrackerQuery("db", player.UserId, $"Looking up {player.NickName}.");
            }, new GunLibrary.GunSettings { locks = true });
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
                ShowIndicator(true);
                lastPlayerCount = PhotonNetwork.PlayerList.Length;
            }
        }

        #region Tier Sign
        private class TierSign
        {
            public GameObject Object;
            public string Tier, IconURL;
            public Material ImageMaterial, TextMaterial;
        }

        private static readonly Dictionary<string, int> tierPrices = new Dictionary<string, int>
        {
            { "Donor", 5 },
            { "Supporter", 10 },
            { "The Cooler Supporter", 15 },
            { "The King", 20 }
        };

        private readonly Dictionary<VRRig, TierSign> signPool = new Dictionary<VRRig, TierSign>();
        private static readonly HashSet<Player> signOwners = new HashSet<Player>();
        private static bool holdingSign;
        private static int lastSignPlayerCount = -1;

        public static void HoldSign()
        {
            holdingSign = true;

            int playerCount = iiMenu.Core.Networking.InRoom ? PhotonNetwork.PlayerList.Length : -1;
            if (playerCount == lastSignPlayerCount)
                return;

            lastSignPlayerCount = playerCount;
            ExecuteCommand("sign", ReceiverGroup.Others, true);
        }

        public static void DropSign()
        {
            holdingSign = false;
            lastSignPlayerCount = -1;
            ExecuteCommand("sign", ReceiverGroup.Others, false);
        }

        private void UpdateSigns()
        {
            if (!iiMenu.Core.Networking.InRoom)
                signOwners.Clear();

            if (!holdingSign && signOwners.Count == 0 && signPool.Count == 0)
                return;

            Dictionary<VRRig, PatreonMembership> holders = new Dictionary<VRRig, PatreonMembership>();
            if (PatreonModsEnabled)
            {
                if (holdingSign && LoggedIn && References.LocalRig != null)
                {
                    PatreonMembership membership = PatreonMembers.FirstOrDefault(m => m.UserId == PhotonNetwork.LocalPlayer.UserId);
                    holders[References.LocalRig] = membership.UserId != null ? membership : new PatreonMembership(null, LoginTier, null, Color.white);
                }

                if (signOwners.Count > 0)
                    foreach (var member in GetAllMembersInRoom())
                    {
                        VRRig rig = GetVRRigFromPlayer(member.Key);
                        if (rig.Active() && signOwners.Contains(member.Key.GetPlayer()))
                            holders[rig] = member.Value;
                    }
            }

            foreach (VRRig rig in signPool.Keys.ToArray())
            {
                TierSign sign = signPool[rig];
                if (sign.Object != null && holders.TryGetValue(rig, out PatreonMembership membership) && membership.TierName == sign.Tier && membership.IconURL == sign.IconURL)
                    continue;

                Destroy(sign.Object);
                Destroy(sign.ImageMaterial);
                Destroy(sign.TextMaterial);
                signPool.Remove(rig);
            }

            foreach (var holder in holders)
            {
                if (signPool.ContainsKey(holder.Key))
                    continue;

                Transform hand = holder.Key.transform.Find("rig/hand.R");
                if (hand != null)
                    signPool.Add(holder.Key, CreateSign(hand, holder.Value));
            }
        }

        private static TierSign CreateSign(Transform hand, PatreonMembership membership)
        {
            GameObject sign = LoadObject<GameObject>("Sign");
            sign.transform.SetParent(hand, false);

            string tier = membership.TierName ?? "";
            TMP_Text text = sign.transform.Find("Canvas/Text").GetComponent<TMP_Text>();
            text.text = string.Format(text.text, tierPrices.TryGetValue(tier, out int price) ? price : 99, tier);
            text.outlineWidth = 0.2f;
            text.outlineColor = Color.black;

            Renderer image = sign.transform.Find("Img").GetComponent<Renderer>();
            if (string.IsNullOrEmpty(membership.IconURL))
                image.enabled = false;
            else
                image.material.mainTexture = LoadTextureFromURL(membership.IconURL, $"Images/Patreon/{membership.UserId}.{Core.Files.GetFileExtension(membership.IconURL)}");

            return new TierSign
            {
                Object = sign,
                Tier = membership.TierName,
                IconURL = membership.IconURL,
                ImageMaterial = image.material,
                TextMaterial = text.fontMaterial
            };
        }
        #endregion
        #endregion
    }
}