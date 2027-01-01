/*
 * ii's Stupid Menu  Backend/ServerData.cs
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

using Photon.Pun;
using Photon.Realtime;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Frontend;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Modules;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Valve.Newtonsoft.Json;
using Valve.Newtonsoft.Json.Linq;

namespace iiMenu.Backend
{
    public class ServerData : MonoBehaviour
    {
        #region Configuration
        public static readonly bool ServerDataEnabled = true;
        public static bool DisableTelemetry = false;

        public static string ServerEndpoint => PluginInfo.ServerAPI;
        public static string ServerDataEndpoint => $"{ServerEndpoint}/serverdata";
        public static string ServerWebsocket
        {
            get
            {
                string baseUrl = PluginInfo.ServerAPI.TrimEnd('/');
                if (baseUrl.StartsWith("https://"))
                    return "wss://" + baseUrl.Substring("https://".Length) + "/";
                if (baseUrl.StartsWith("http://"))
                    return "ws://" + baseUrl.Substring("http://".Length) + "/";
                return "wss://" + baseUrl + "/";
            }
        }

        public static string AssetURL => PluginInfo.GitMaster[..PluginInfo.GitMaster.LastIndexOf('/')] + "/Console/raw/branch/master/ServerData";

        #endregion

        #region Server Data Code
        private static ServerData instance;

        private static readonly List<string> DisabledModsLabelled = new List<string>();
        private static readonly List<string> DetectedModsLabelled = new List<string>();
        private static readonly List<string> WarningModsLabelled = new List<string>();

        private static float DataLoadTime = -1f;
        private static float ReloadTime = -1f;
        private static float AuthTimeout = -1f;

        private static int LoadAttempts;

        private static bool BetaBuildWarning;
        private static bool HashChecked;
        public static bool OutdatedVersion;

        private static bool GivenPateronMods;

        private static string LastPollAnswered;

        private static string CurrentPoll = "What goes well with cheeseburgers?";
        private static string OptionA = "Fries";
        private static string OptionB = "Chips";

        public void Awake()
        {
            instance = this;

            if (!ServerDataEnabled)
            {
                enabled = false;
                return;
            }

            DataLoadTime = Time.time + 5f;
            AuthTimeout = Time.time + 30f;

            ManagerRegistry.NetworkSystem.OnJoinedRoomEvent += OnJoinRoom;

            ManagerRegistry.NetworkSystem.OnPlayerJoined += UpdatePlayerCount;
            ManagerRegistry.NetworkSystem.OnPlayerLeft += UpdatePlayerCount;

            if (File.Exists($"{PluginInfo.BaseDirectory}/LastPollAnswered.txt"))
                LastPollAnswered = File.ReadAllText($"{PluginInfo.BaseDirectory}/LastPollAnswered.txt");
        }

        // Wait for full authentication (connected to master), but do not block forever:
        // after 30 seconds load the data anyway even if the player never authenticated.
        private static bool ReadyToLoad =>
            References.Computer.isConnectedToMaster || (AuthTimeout > 0f && Time.time >= AuthTimeout);

        public void Update()
        {
            if (DataLoadTime > 0f && Time.time > DataLoadTime && ReadyToLoad)
            {
                DataLoadTime = Time.time + 5f;

                LoadAttempts++;
                if (LoadAttempts >= PluginInfo.ServerMirrors.Length * 3)
                {
                    Console.Log("Server data could not be loaded");
                    DataLoadTime = -1f;
                    return;
                }

                Console.Log("Attempting to load web data");
                instance.StartCoroutine(RefreshServerData());
            }

            if (ReloadTime > 0f)
            {
                if (Time.time > ReloadTime)
                {
                    ReloadTime = Time.time + 30f;
                    instance.StartCoroutine(RefreshServerData());
                }
            }
            else
            {
                if (ReadyToLoad)
                    ReloadTime = Time.time + 5f;
            }
        }

        private IEnumerator RefreshServerData()
        {
            yield return LoadServerData();
            yield return GetiiMenuCCU();
            yield return GetReportData();
        }

        public static void OnJoinRoom()
        {
            ManagerRegistry.NetworkSystem.PlayerListOthers.ForEach(p => ShouldWeReport(p.GetPlayer()));
        }

        public static void ShouldWeReport(Player player)
        {
            if (!reportData.TryGetValue(player.UserId, out var entry))
                return;

            lock (entry.reportedIn)
            {
                if (!entry.reportedIn.Add(ManagerRegistry.NetworkSystem.RoomName))
                    return;

                GorillaPlayerScoreboardLine.ReportPlayer(
                    player.UserId,
                    entry.ButtonType,
                    player.NickName
                );
            }
        }

        public static string CleanString(string input, int maxLength = 12)
        {
            if (input == null) return "";

            input = new string(Array.FindAll(input.ToCharArray(), Utils.IsASCIILetterOrDigit));

            if (input.Length > maxLength)
                input = input[..(maxLength - 1)];

            input = input.ToUpper();
            return input;
        }

        public static string NoASCIIStringCheck(string input, int maxLength = 12)
        {
            if (input.Length > maxLength)
                input = input[..(maxLength - 1)];

            input = input.ToUpper();
            return input;
        }

        // Accepts 3 or 4 part versions (8.4.0 or 2.0.0.0). A missing fourth part counts as 0. Returns -1 for anything else.
        public static long VersionToNumber(string version)
        {
            string[] parts = (version ?? "").Split('.');
            if (parts.Length < 3 || parts.Length > 4)
                return -1;

            long number = 0;
            for (int i = 0; i < 4; i++)
            {
                int part = 0;
                if (i < parts.Length && (!int.TryParse(parts[i], out part) || part < 0 || part > 9999))
                    return -1;
                number = number * 10000 + part;
            }
            return number;
        }

        private static IEnumerator CheckMenuHash()
        {
            string path = System.Reflection.Assembly.GetExecutingAssembly().Location;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                yield break;

            string url = $"{ServerEndpoint}/sha/{PluginInfo.Version}";
#if LEGAL
            url += "/legal";
#endif

            using UnityWebRequest request = UnityWebRequest.Get(url);
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
                yield break;

            string expected = request.downloadHandler.text.Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(expected, "^[0-9a-fA-F]{64}$"))
                yield break;

            var hashing = System.Threading.Tasks.Task.Run(() =>
            {
                using var sha = System.Security.Cryptography.SHA256.Create();
                return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "");
            });
            yield return new WaitUntil(() => hashing.IsCompleted);

            if (hashing.IsFaulted)
            {
                Console.Log($"Could not hash the menu: {hashing.Exception.GetBaseException().Message}");
                yield break;
            }

            if (string.Equals(hashing.Result, expected, StringComparison.OrdinalIgnoreCase))
                yield break;

            Console.Log("Menu does not match the official release");
            Console.SendNotification($"{Strings.Bracket("red", "WARNING")} You are using a modified version of the menu. If you are unaware of this, you may be infected. Reinstall your menu from the official source.", 10000);
            Libraries.Audio.Sounds.PlayDanger();
        }

        public static IEnumerator LoadServerData()
        {
            using (UnityWebRequest request = UnityWebRequest.Get(ServerDataEndpoint))
            {
                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Console.Log($"Failed to load server data:\nError: {request.error}\nResult: {request.result}\nResponse Code: {request.responseCode}\nBody (if any): {request.downloadHandler?.text}");

                    // Try the next mirror on the following attempt instead of giving up on this one.
                    if (PluginInfo.RotateServerMirror())
                        Console.Log($"Switching to server mirror {PluginInfo.ServerAPI}");

                    yield break;
                }

                string json = request.downloadHandler.text;
                DataLoadTime = -1f;

                JObject data = JObject.Parse(json);

                PluginInfo.DiscordInvite = (string)data["discord-invite"];
                if (data["git-master"] != null)
                    PluginInfo.GitMaster = (string)data["git-master"];
                if (data["donate-master"] != null)
                    PluginInfo.DonateMaster = (string)data["donate-master"];
                if (CustomBoards.motdTemplate != (string)data["motd"])
                {
                    CustomBoards.motdTextDirty = true;
                    CustomBoards.motdTemplate = (string)data["motd"];
                }

                CustomBoards.changelogChecked = true;
                string changelogs = (string)data["changelogs"];
                if (changelogs != null && CustomBoards.changelogTemplate != changelogs)
                {
                    CustomBoards.changelogTemplate = changelogs;
                    CustomBoards.changelogDirty = true;
                }

                string minimumVersion = (string)data["min-version"];
                string version = (string)data["menu-version"];
                bool shownPrompt = false;

                if (!PluginInfo.BetaBuild && !HashChecked)
                {
                    HashChecked = true;
                    Coroutines.instance.StartCoroutine(CheckMenuHash());
                }

                if (PluginInfo.BetaBuild)
                {
                    if (!BetaBuildWarning)
                    {
                        BetaBuildWarning = true;
                        Console.Log("User is on beta build");
                        Console.SendNotification($"{Strings.Bracket("red", "WARNING")} You are using a testing build of the menu. Be warned that there may be bugs and issues that could cause crashes, data loss, or other unexpected behavior.", 10000);
                    }
                }
                else if (VersionToNumber(PluginInfo.Version) < VersionToNumber(minimumVersion))
                {
                    if (!OutdatedVersion)
                    {
                        OutdatedVersion = true;
                        Console.Log("Version is severely outdated");
                        References.Computer.GeneralFailureMessage("Please update your menu. For safety purposes, you have been blocked from joining rooms.");
                        if (Networking.InRoom)
                            ManagerRegistry.NetworkSystem.ReturnToSinglePlayer();
                        Console.SendNotification($"{Strings.Bracket("red", "OUTDATED")} You are using a severely outdated version of the menu. Please update your menu if available. For safety purposes, you have been blocked from joining rooms.", 10000);
                        Prompts.UpdatePrompt(version);
                    }
                }
                else if (VersionToNumber(version) > VersionToNumber(PluginInfo.Version))
                {
                    if (!OutdatedVersion)
                    {
                        OutdatedVersion = true;
                        Console.Log("Version is outdated");
                        Console.SendNotification($"{Strings.Bracket("red", "OUTDATED")} You are using an outdated version of the menu. Please update to version {version}.", 10000);
                        Prompts.UpdatePrompt(version);
                        shownPrompt = true;
                    }
                }

                if (Patreon.instance != null)
                {
                    Patreon.instance.PatreonMembers.Clear();
                    Patreon.MembersChanged();
                    JArray members = data["patreon"] as JArray;
                    foreach (var member in members ?? new JArray())
                    {
                        string userId = member["user-id"].ToString();
                        string tierName = member["tier"].ToString();
                        string iconURL = member["photo"].ToString();
                        string colorHex = member["color"]?.ToString();

                        Color color = (!string.IsNullOrEmpty(colorHex) && ColorUtility.TryParseHtmlString(colorHex, out var parsedColor))
                            ? parsedColor
                            : Color.white;

                        Patreon.instance.PatreonMembers.Add(new Patreon.PatreonMembership(userId, tierName, iconURL, color));
                    }

                    if (!GivenPateronMods && !string.IsNullOrEmpty(PhotonNetwork.LocalPlayer.UserId))
                    {
                        var membership = Patreon.instance.PatreonMembers.FirstOrDefault(m => m.UserId == PhotonNetwork.LocalPlayer.UserId);
                        if (!string.IsNullOrEmpty(membership.UserId))
                        {
                            GivenPateronMods = true;
                            Patreon.SetupPatreonMods(membership.TierName);
                        }
                    }
                }

                CurrentPoll = (string)data["poll"];
                OptionA = (string)data["option-a"];
                OptionB = (string)data["option-b"];

                if (!Bootstrapper.FirstLaunch && LastPollAnswered != CurrentPoll)
                {
                    if (!shownPrompt)
                    {
                        Telemetry.RecordFeature("poll_shown");
                        Prompts.Prompt(CurrentPoll, (OptionA, () => Coroutines.instance.StartCoroutine(SendVote("a-votes"))), (OptionB, () => Coroutines.instance.StartCoroutine(SendVote("b-votes"))));
                        Console.SendNotification($"{Strings.Bracket("green", "POLL")} A new poll is available.", 10000);
                    }

                    LastPollAnswered = CurrentPoll;
                    File.WriteAllText($"{PluginInfo.BaseDirectory}/LastPollAnswered.txt", CurrentPoll);
                }

                JArray disabledMods = data["disabled-mods"] as JArray;
                foreach (var disabledMod in disabledMods ?? new JArray())
                {
                    string disabledModName = disabledMod.ToString();
                    if (DisabledModsLabelled.Contains(disabledModName)) continue;
                    Module button = Manager.GetIndex(disabledModName);
                    if (button != null)
                    {
                        string overlapText = button.RenderName;

                        button.displayName = overlapText + $" {Strings.Bracket("red", "Disabled")}";
                        {
                            button.isTogglable = false;
                            button.SetEnabled(false);

                            button.method = delegate { Console.SendNotification($"{Strings.Bracket("red", "ERROR")} This mod is currently disabled, as it is detected."); };
                            button.enableMethod = button.method;
                            button.disableMethod = button.method;
                        }
                    }
                    DisabledModsLabelled.Add(disabledModName);
                }

                JArray detectedMods = data["detected-mods"] as JArray;
                foreach (var detectedMod in detectedMods ?? new JArray())
                {
                    string detectedModName = detectedMod.ToString();
                    if (DetectedModsLabelled.Contains(detectedModName)) continue;
                    Module button = Manager.GetIndex(detectedModName);
                    if (button != null)
                    {
                        if (button.enabled && !button.detected && !Settings.allowDetected)
                            Manager.Toggle(button.name, false, true);

                        string overlapText = button.RenderName;
                        button.detected = true;
                    }
                    DetectedModsLabelled.Add(detectedModName);
                }
                Manager.MoveDetectedModules();

                JArray warningMods = data["warning-mods"] as JArray;
                foreach (var warningMod in warningMods ?? new JArray())
                {
                    string warningModName = warningMod.ToString();
                    if (WarningModsLabelled.Contains(warningModName)) continue;
                    Module button = Manager.GetIndex(warningModName);
                    if (button != null)
                        button.warning = true;
                    WarningModsLabelled.Add(warningModName);
                }

                JObject aprilFools = data["april_fools"] as JObject;
                foreach (var prop in aprilFools?.Properties() ?? Enumerable.Empty<JProperty>())
                {
                    if ((bool)prop.Value)
                        Frontend.Settings.annoyingMode = prop.Name == "annoying" && (bool)prop.Value;
                }
            }

            yield return null;
        }

        public static void UpdatePlayerCount(NetPlayer Player) =>
            ManagerRegistry.NetworkSystem.PlayerListOthers.ForEach(p => ShouldWeReport(p.GetPlayer()));
        #endregion

        #region Menu Specific
        // A ban message shows on every launch while the ban lasts, so the same ban is only reported once.
        // Digits are dropped before hashing because the message carries a countdown that changes each time.
        private const int BanReportWindowDays = 14;
        private static string reportedBanHash;
        private static string BanMarkerPath => $"{PluginInfo.BaseDirectory}/Telemetry/last-ban.txt";

        private static string BanHash(string error)
        {
            string normalized = System.Text.RegularExpressions.Regex.Replace((error ?? "").ToLowerInvariant(), @"\d+|\s+", " ").Trim();
            using var sha = System.Security.Cryptography.SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(normalized))).Replace("-", "");
        }

        private static bool BanAlreadyReported(string hash)
        {
            if (reportedBanHash == hash) return true;
            try
            {
                if (!File.Exists(BanMarkerPath)) return false;
                string[] parts = File.ReadAllText(BanMarkerPath).Trim().Split('|');
                return parts.Length == 2 && parts[0] == hash && long.TryParse(parts[1], out long when) &&
                       DateTimeOffset.UtcNow.ToUnixTimeSeconds() - when < BanReportWindowDays * 86400L;
            }
            catch { return false; }
        }

        public static IEnumerator ReportFailureMessage(string error)
        {
            if (DisableTelemetry)
                yield break;

            List<string> enabledMods = new List<string>();

            foreach (KeyValuePair<string, Module[]> categoryEntry in Manager.modules)
            {
                Module[] category = categoryEntry.Value;
                enabledMods.AddRange(from button in category where button.enabled && !categoryEntry.Key.Contains("Settings") select NoASCIIStringCheck(Strings.NoRichtextTags(button.RenderName), 128));
            }

            Achievements.Unlock(new Achievements.Achievement
            {
                name = "Purgatory",
                description = "Get banned with the menu.",
                icon = "Images/Achievements/banned.png"
            });

            string banHash = BanHash(error);
            if (BanAlreadyReported(banHash))
                yield break;
            reportedBanHash = banHash; // set now so a second message in the same frame cannot slip through

            using UnityWebRequest request = new UnityWebRequest(ServerEndpoint + "/reportban", "POST");

            string json = JsonConvert.SerializeObject(new Dictionary<string, object>
            {
                ["error"] = NoASCIIStringCheck(error, 512),
                ["version"] = PluginInfo.Version,
                ["data"] = enabledMods
            });

            byte[] raw = Encoding.UTF8.GetBytes(json);

            request.uploadHandler = new UploadHandlerRaw(raw);
            request.SetRequestHeader("Content-Type", "application/json");

            request.downloadHandler = new DownloadHandlerBuffer();
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                reportedBanHash = null; // let the next launch retry
                yield break;
            }

            string markerText = $"{banHash}|{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    Directory.CreateDirectory($"{PluginInfo.BaseDirectory}/Telemetry");
                    File.WriteAllText(BanMarkerPath, markerText);
                }
                catch { /* the in-memory guard still covers this session */ }
            });

            yield return new WaitForSeconds(5f);
            Notifications.SendFormat("purple", "AD", "Got banned? Purchase Phantom! Get access with one plan and generate accounts whenever you need them, without buying alts one by one. https://phantomalts.site", 10000);
        }

        public static IEnumerator SendVote(string category)
        {
            Telemetry.RecordFeature("poll_answered");
            using UnityWebRequest request = new UnityWebRequest($"{ServerEndpoint}/vote", "POST");

            string json = JsonConvert.SerializeObject(new Dictionary<string, object> { ["option"] = category });

            byte[] raw = Encoding.UTF8.GetBytes(json);

            request.uploadHandler = new UploadHandlerRaw(raw);
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("X-Iis-Key", Libraries.Networking.Friends.FriendKey);

            request.downloadHandler = new DownloadHandlerBuffer();
            yield return request.SendWebRequest();

            string responseText = request.downloadHandler?.text;
            if (string.IsNullOrEmpty(responseText)) yield break;
            try
            {
                Dictionary<string, object> responseJson = JsonConvert.DeserializeObject<Dictionary<string, object>>(responseText);

                int avotes = Convert.ToInt32(responseJson["a-votes"]);
                int bvotes = Convert.ToInt32(responseJson["b-votes"]);

                int total = avotes + bvotes;

                string result;
                if (total > 0)
                {
                    double aPercent = (double)avotes / total * 100;
                    double bPercent = (double)bvotes / total * 100;

                    result = $"Total Votes: {total}\n{OptionA}: {aPercent:F2}%\n{OptionB}: {bPercent:F2}%";
                }
                else
                    result = "No votes yet.";

                Prompts.Prompt(result, ("Ok", null));
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static int onlineUsers = 0;
        private IEnumerator GetiiMenuCCU()
        {
            using UnityWebRequest request = new UnityWebRequest($"{ServerEndpoint}/usercount", "GET")
            {
                downloadHandler = new DownloadHandlerBuffer()
            };

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
                yield break;
            try
            {
                string responseText = request.downloadHandler.text;
                JObject json = JObject.Parse(responseText);

                int newOnlineUsers = json["users"]?.Value<int>() ?? 0;
                if (newOnlineUsers != onlineUsers)
                {
                    onlineUsers = newOnlineUsers;
                    CustomBoards.motdTextDirty = true;
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static readonly Dictionary<string, ReportEntry> reportData = new Dictionary<string, ReportEntry>();
        public class ReportEntry
        {
            public string KnownAs;
            public string Reason;
            public GorillaPlayerLineButton.ButtonType ButtonType;
            public string Actor;
            public HashSet<string> reportedIn = new HashSet<string>();
        }

        private IEnumerator GetReportData()
        {
            using UnityWebRequest request = UnityWebRequest.Get($"{ServerEndpoint}/reportdata");

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
                yield break;

            try
            {
                Dictionary<string, ReportEntry> loaded = new Dictionary<string, ReportEntry>();
                JObject json = JObject.Parse(request.downloadHandler.text);

                if (json["report"] is JObject report)
                {
                    foreach (var item in report.Properties())
                    {
                        if (!(item.Value is JObject value)) continue;

                        ReportEntry entry = new ReportEntry
                        {
                            KnownAs = value["known-as"].ToString() ?? "Unknown",
                            Reason = value["reason"].ToString() ?? "No reason found",
                            ButtonType = Enum.TryParse(value["ButtonType"]?.ToString(), out GorillaPlayerLineButton.ButtonType buttonType) ? buttonType : GorillaPlayerLineButton.ButtonType.Cheating,
                            Actor = value["actor"].ToString() ?? "Unknown"
                        };

                        if (reportData.TryGetValue(item.Name, out var existing))
                            entry.reportedIn = existing.reportedIn;

                        loaded[item.Name] = entry;
                    }
                }

                reportData.Clear();
                foreach (KeyValuePair<string, ReportEntry> entry in loaded)
                    reportData[entry.Key] = entry.Value;

                if (Networking.InRoom)
                    ManagerRegistry.NetworkSystem.PlayerListOthers.ForEach(p => ShouldWeReport(p.GetPlayer()));
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }
        #endregion
    }
}
