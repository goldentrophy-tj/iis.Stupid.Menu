/*
 * ii's Stupid Menu  Modules/Categories/Safety.cs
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
using GorillaExtensions;
using GorillaGameModes;
using GorillaTagScripts.Builder;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Patches.Netcode;
using iiMenu.Patches.Safety.AntiBan;
using iiMenu.Patches.Safety.AntiCheat;
using Photon.Pun;
using Photon.Realtime;
using Photon.Voice.Unity;
using Valve.Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using static iiMenu.Extensions.Colors;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Extensions.Players;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Audio.Sounds;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Libraries.Networking.LocalPlayer;
using static iiMenu.Libraries.Networking.Serialization;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Microphone = iiMenu.Modules.Categories.Sound.Microphone;
using Random = UnityEngine.Random;
using Security = iiMenu.Core.Security;

namespace iiMenu.Modules.Categories
{
    public static class Safety
    {
        #region Settings
        private static bool antiOculusReportHooked;

        public static Vector3 deadPosition = Vector3.zero;
        public static Vector3 lvel = Vector3.zero;

        private static string previousNickName;

        public static float flushCooldown;

        private static float lastCacheClearedTime;

        public static int antiReportRangeIndex;
        public static float threshold = 0.35f;
        public static readonly string[] AntiReportRangeNames = { "Default", "Large", "Massive" };
        public static readonly float[] AntiReportRangeDistances = { 0.35f, 0.7f, 1.5f };

        public static bool smartAntiReport;
        public static int buttonClickTime;
        public static string buttonClickPlayer;

        private const float antiReportNametagRange = 0.5f;
        private static readonly string AntiReportFlagsPath = $"{PluginInfo.BaseDirectory}/AntiReportFlags.json";
        private static bool antiReportFlagsLoaded;
        private static bool antiReportFlagsLoadFailed;
        private static readonly HashSet<string> antiReportFlagged = new HashSet<string>();
        private const float antiReportLeaveWindow = 0.2f;
        private static readonly Dictionary<string, float> antiReportLastNear = new Dictionary<string, float>();
        private static readonly Dictionary<string, string> antiReportNames = new Dictionary<string, string>();
        private static readonly HashSet<string> antiReportRoomIds = new HashSet<string>();

        public static bool antiMute;

        public static VRRig reportRig;

        public static float antiReportDelay;

        public static float antiReportNotifyDelay;

        private static bool previousSpecial;

        private static float lastVol;
        private static float startSilenceTime = -1f;
        private static bool reloaded;

        private static Vector3 smoothedLeftHandPosition;
        private static Vector3 smoothedRightHandPosition;

        private static bool previouslyInLobby;

        private static readonly List<VRRig> nameSpoofRigs = new List<VRRig>();

        private static readonly List<VRRig> colorSpoofRigs = new List<VRRig>();

        public static readonly string[] namePrefix = {
            "EPIC", "EPIK", "REAL", "NOT", "SILLY", "LITTLE", "BIG", "MAYBE", "MONKE", "SUB2", "OG", "FUN", "FR", "NOT", "NOTA"
        };
        public static readonly string[] nameSuffix = {
            "GT", "VR", "LOL", "GTVR", "FAN", "XD", "LOL", "MONK", "YT", "NOT", "FR"
        };
        public static readonly string[] names = {
            "0", "SHIBA", "PBBV", "J3VU", "BEES", "NAMO", "MANGO", "FROSTY", "FRISH", "LEMMING",
            "BILLY", "TIMMY", "MINIGAMES", "JMANCURLY", "VMT", "ELLIOT", "POLAR", "3CLIPCE", "DAISY09",
            "SHARKPUPPET", "DUCKY", "EDDIE", "EDDY", "RAKZZ", "CASEOH", "SKETCH", "SKY", "RETURN",
            "WATERMELON", "CRAZY", "MONK", "MONKE", "MONKI", "MONKEY", "MONKIY", "GORILL", "GOORILA", "GORILLA",
            "REDBERRY", "FOX", "RUFUS", "TTT", "TTTPIG", "PPPTIG", "K9", "BTC", "TICKLETIPJR", "BANANA",
            "PEANUTBUTTER", "GHOSTMONKE", "STATUE", "TURBOALLEN", "NOVA", "LUNAR", "MOON", "SUN", "RANDOM", "UNKNOWN",
            "GLITCH", "BUG", "ERROR", "CODE", "HACKER", "MODDER", "INVIS", "INVISIBLE", "TAGGER", "UNTAGGED",
            "BLUE", "RED", "GREEN", "PURPLE", "YELLOW", "BLACK", "WHITE", "BROWN", "CYAN", "GRAY",
            "GREY", "BANNED", "LEMON", "PLUSHIE", "CHEETO", "TIKTOK", "YOUTUBE", "TWITCH", "DISCORD", "MODDER", "HACKER"
        };
        public static int rankIndex = 2;

        public static readonly string[] BadgeNames = { "Wood", "Rock", "Bronze", "Silver", "Gold", "Platinum", "Crystal", "Banana" };

        public static int targetElo = 4000;
        public static int targetBadge = 7;
        #endregion

        #region Methods
        public static void GeneralSafety()
        {
            if (!Manager.GetIndex($"Anti Report {Strings.Bracket("green", "Disconnect")}").enabled) AntiReportDisconnect();
            if (!Manager.GetIndex($"Anti Report {Strings.Bracket("green", "Anti Cheat")}").enabled) SendReport.AntiACReport = true;
            if (!Manager.GetIndex("Anti Moderator").enabled) AntiModerator();
            if (!Manager.GetIndex($"Anti Report {Strings.Bracket("green", "Oculus")}").enabled && !antiOculusReportHooked) { antiOculusReportHooked = true; EnableAntiOculusReport(); }
        }

        public static void DisableGeneral()
        {
            if (!Manager.GetIndex($"Anti Report {Strings.Bracket("green", "Anti Cheat")}").enabled) SendReport.AntiACReport = false;
            if (!Manager.GetIndex($"Anti Report {Strings.Bracket("green", "Oculus")}").enabled) DisableAntiOculusReport();
        }

        public static void NoFinger()
        {
            References.InputPoller.leftControllerGripFloat = 0f;
            References.InputPoller.rightControllerGripFloat = 0f;
            References.InputPoller.leftControllerIndexFloat = 0f;
            References.InputPoller.rightControllerIndexFloat = 0f;
            References.InputPoller.leftControllerPrimaryButton = false;
            References.InputPoller.leftControllerSecondaryButton = false;
            References.InputPoller.rightControllerPrimaryButton = false;
            References.InputPoller.rightControllerSecondaryButton = false;
            References.InputPoller.leftControllerPrimaryButtonTouch = false;
            References.InputPoller.leftControllerSecondaryButtonTouch = false;
            References.InputPoller.rightControllerPrimaryButtonTouch = false;
            References.InputPoller.rightControllerSecondaryButtonTouch = false;
        }

        public static void SetGamemodeButtonActive(bool active = true) =>
            GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/UI/ModeSelector_Group").SetActive(active);

        public static void FakeOculusMenu()
        {
            if (leftPrimary)
            {
                NoFinger();
                ManagerRegistry.ConnectedControllerHandler.leftHandFollower.UpdatePositionRotation();
                ManagerRegistry.ConnectedControllerHandler.rightHandFollower.UpdatePositionRotation();
            }

            Movement.SetHandEnabled(!leftPrimary);
        }

        public static void FakeReportMenu()
        {
            if (leftSecondary)
                NoFinger();

            References.Player.inOverlay = leftSecondary;
        }

        public static void FakeBrokenController()
        {
            Vector3 Position = leftPrimary ? References.LeftHand.position : References.RightHand.position;
            Quaternion Rotation = leftPrimary ? References.LeftHand.rotation : References.RightHand.rotation;

            References.Player.GetControllerTransform(true).position = References.Player.headCollider.transform.position + References.Player.headCollider.transform.up * (-0.5f * References.Player.scale);
            References.Player.GetControllerTransform(true).rotation = References.MainCamera.transform.rotation * Quaternion.Euler(-55f, 90f, 0f);

            References.Player.GetControllerTransform(false).position = Position;
            References.Player.GetControllerTransform(false).rotation = Rotation;

            References.InputPoller.leftControllerGripFloat = 0f;
            References.InputPoller.leftControllerIndexFloat = 0f;
            References.InputPoller.leftControllerPrimaryButton = false;
            References.InputPoller.leftControllerSecondaryButton = false;
            References.InputPoller.leftControllerPrimaryButtonTouch = false;
            References.InputPoller.leftControllerSecondaryButtonTouch = false;
        }
        public static void FakePowerOff()
        {
            if (leftJoystickClick)
            {
                if (deadPosition == Vector3.zero)
                {
                    deadPosition = References.Rigidbody.transform.position;
                    lvel = References.Rigidbody.linearVelocity;
                }
                References.LocalRig.enabled = false;
                References.Rigidbody.transform.position = deadPosition;
                References.Rigidbody.linearVelocity = lvel;
            }
            else
            {
                deadPosition = Vector3.zero;
                References.LocalRig.enabled = true;
            }
        }

        public static void FakeValveTracking()
        {
            if (rightJoystickClick)
                References.LocalRig.head.rigTarget.transform.rotation = Quaternion.identity;
        }

        public static void SpoofSupportPage() =>
            References.Computer.screenText.Set(
                References.Computer.screenText.stringBuilder.ToString()
                    .Replace("STEAM", "QUEST")
                    .Replace(References.Computer.buildDate,
                        $"{References.Computer.buildDate}\nBUILD CODE 4893\nMANAGED ACCOUNT: NO")
            );
        private static string SwapNameCharacters(string name)
        {
            char[] chars = name.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                switch (chars[i])
                {
                    case 'O': case 'o': chars[i] = '0'; break;
                    case '0': chars[i] = 'O'; break;
                    case 'G': case 'g': chars[i] = '6'; break;
                    case '6': chars[i] = 'G'; break;
                    case 'I': case 'i': case 'l': case 'L': chars[i] = '1'; break;
                    case '1': chars[i] = 'I'; break;
                    case 'S': case 's': chars[i] = '5'; break;
                    case '5': chars[i] = 'S'; break;
                    case 'Z': case 'z': chars[i] = '2'; break;
                    case '2': chars[i] = 'Z'; break;
                    case 'B': chars[i] = '8'; break;
                    case 'b': chars[i] = '8'; break;
                    case '8': chars[i] = 'B'; break;
                    case 'E': case 'e': chars[i] = '3'; break;
                    case '3': chars[i] = 'E'; break;
                    case 'T': case 't': chars[i] = '7'; break;
                    case '7': chars[i] = 'T'; break;
                    case 'A': case 'a': chars[i] = '4'; break;
                    case '4': chars[i] = 'A'; break;
                }
            }
            return new string(chars);
        }
        /// <summary>Swaps as few letters as it can for the name to be allowed, and gives a random name if no swap works.</summary>
        public static string LookalikeName(string name, out bool random)
        {
            random = false;
            if (CheckAutoBanListForName.CheckBanList(name))
                return name;

            string swapped = SwapNameCharacters(name);
            int[] swappable = Enumerable.Range(0, name.Length).Where(i => name[i] != swapped[i]).ToArray();

            // Trying every group of three on a very long name would freeze the game
            int most = Mathf.Min(swappable.Length, swappable.Length > 12 ? 1 : 3);
            for (int count = 1; count <= most; count++)
            {
                string found = TrySwaps(name.ToCharArray(), swapped, swappable, 0, count);
                if (found != null)
                    return found;
            }

            if (CheckAutoBanListForName.CheckBanList(swapped))
                return swapped;

            random = true;
            for (int i = 0; i < 10 && !CheckAutoBanListForName.CheckBanList(swapped); i++)
                swapped = iiMenu.Extensions.Random.RandomString(8);

            return swapped;
        }

        private static string TrySwaps(char[] chars, string swapped, int[] swappable, int start, int left)
        {
            if (left == 0)
            {
                string attempt = new string(chars);
                return CheckAutoBanListForName.CheckBanList(attempt) ? attempt : null;
            }

            for (int i = start; i <= swappable.Length - left; i++)
            {
                int index = swappable[i];
                char original = chars[index];
                chars[index] = swapped[index];

                string found = TrySwaps(chars, swapped, swappable, i + 1, left - 1);
                if (found != null)
                    return found;

                chars[index] = original;
            }

            return null;
        }

        public static string SafeName(string name)
        {
            string safeName = LookalikeName(name, out bool random);
            if (random)
                Notifications.SendFormat("red", "WARNING", $"Your name, {name}, is not allowed. It has been reset for your safety.");
            else if (safeName != name)
                Notifications.SendFormat("yellow", "WARNING", $"Your name, {name}, is not allowed. It has been changed to {safeName} for your safety.");

            return safeName;
        }
        public static void AntiNameBan()
        {
            string name = PhotonNetwork.LocalPlayer.NickName;
            if (name == previousNickName || References.Computer?.exactOneWeek == null)
                return;

            string safeName = SafeName(name);
            if (safeName != name)
                ChangeName(safeName);

            previousNickName = safeName;
        }
        public static void FlushRPCs()
        {
            if (Time.time > flushCooldown)
            {
                Security.RPCProtection();
                flushCooldown = Time.time + 5f;
                return;
            }
            Notifications.SendFormat("red", "ERROR", "You are not meant to spam Flush RPCs. Only call it once after you are done spamming RPCs.");
        }
        public static void AutoClearCache()
        {
            if (Time.time > lastCacheClearedTime)
            {
                lastCacheClearedTime = Time.time + 60f;
                GC.Collect();
            }
        }
        public static void ApplyAntiReportRange(int index) { antiReportRangeIndex = index; threshold = AntiReportRangeDistances[index]; }

        public static bool SmartAntiReport(NetPlayer linePlayer) =>
            smartAntiReport && linePlayer.UserId == buttonClickPlayer && Time.frameCount == buttonClickTime && PhotonNetwork.CurrentRoom.IsVisible && !PhotonNetwork.CurrentRoom.CustomProperties.ToString().Contains("MODDED");

        public static void EventReceived_SmartAntiReport(EventData data)
        {
            try
            {
                if (data.Code == Photon.Pun.PunEvent.RPC)
                {
                    string rpcName = PhotonNetwork.PhotonServerSettings.RpcList[int.Parse(((Hashtable)data.CustomData)[5].ToString())];
                    object[] args = (object[])((Hashtable)data.CustomData)[4];
                    if (rpcName == "RPC_PlayHandTap" && (int)args[0] == 67)
                    {
                        buttonClickTime = Time.frameCount;
                        buttonClickPlayer = ManagerRegistry.NetworkingClient.CurrentRoom.GetPlayer(data.Sender).UserId;
                    }
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public const string CrashHandlerName = "Disable Crash Handler";

        private static bool crashHandlerDisabled;

        public static void DisableCrashHandler()
        {
            if (crashHandlerDisabled)
                return;

            crashHandlerDisabled = true;
            try
            {
                string gameFolder = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath));
                foreach (System.Diagnostics.Process process in System.Diagnostics.Process.GetProcessesByName("UnityCrashHandler64"))
                {
                    try
                    {
                        if (Path.GetFullPath(process.MainModule.FileName).StartsWith(gameFolder, StringComparison.OrdinalIgnoreCase))
                            process.Kill();
                    }
                    catch (Exception swallowed) { Logs.Debug(swallowed); }
                }

                UnityEngine.CrashReportHandler.CrashReportHandler.enableCaptureExceptions = false;
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void EnableEventLogger() =>
            ManagerRegistry.NetworkingClient.EventReceived += EventReceived_EventLogger;

        public static void DisableEventLogger() =>
            ManagerRegistry.NetworkingClient.EventReceived -= EventReceived_EventLogger;

        private static void EventReceived_EventLogger(ExitGames.Client.Photon.EventData data)
        {
            // Serialization and housekeeping events fire constantly and would bury everything else
            if (data.Code == 201 || data.Code == 205 || data.Code == 206 || data.Code == 208)
                return;

            string sender = "Unknown player";
            try
            {
                Photon.Realtime.Player player = ManagerRegistry.NetworkingClient.CurrentRoom?.GetPlayer(data.Sender, false);
                if (player != null)
                    sender = player.NickName;
                else if (data.Sender <= 0)
                    sender = "Server";
            }
            catch { /* the room can disappear mid-event */ }

            string what = $"Event {data.Code}";
            string args = "";
            try
            {
                if (data.CustomData is ExitGames.Client.Photon.Hashtable table)
                {
                    if (data.Code == 200)
                    {
                        if (table.TryGetValue((byte)0, out object rpcName) && rpcName is string name)
                            what = "RPC " + name;
                        else if (table.TryGetValue((byte)5, out object rpcIndex) && int.TryParse(rpcIndex?.ToString(), out int index) &&
                                 index >= 0 && index < Photon.Pun.PhotonNetwork.PhotonServerSettings.RpcList.Count)
                            what = "RPC " + Photon.Pun.PhotonNetwork.PhotonServerSettings.RpcList[index];
                    }

                    if (table.TryGetValue((byte)4, out object payload) && payload is object[] array)
                        args = string.Join(", ", array.Select(element => element?.ToString() ?? "null"));
                }
                else if (data.CustomData is object[] plain)
                    args = string.Join(", ", plain.Select(element => element?.ToString() ?? "null"));
                else if (data.CustomData != null)
                    args = data.CustomData.ToString();
            }
            catch { args = "[Could not read arguments]"; }

            if (args.Length > 400)
                args = args.Substring(0, 400) + "...";

            Logs.Log(args.Length > 0 ? $"{what} by {sender} // {args}" : $"{what} by {sender}");
        }

        public static void EnableSmartAntiReport()
        {
            ManagerRegistry.NetworkingClient.EventReceived += EventReceived_SmartAntiReport;
            smartAntiReport = true;
        }

        public static void DisableSmartAntiReport()
        {
            ManagerRegistry.NetworkingClient.EventReceived -= EventReceived_SmartAntiReport;
            smartAntiReport = false;
        }

        public static void VisualizeAntiReport()
        {
            foreach (GorillaPlayerScoreboardLine line in Networking.LocalPlayer.GetScoreboardLines())
            {
                Transform report = line.reportButton.gameObject.transform;

                Visual.Visualize(PrimitiveType.Sphere, report.position, Quaternion.identity, new Vector3(threshold, threshold, threshold), Color.red, alpha: 0.1f);

                if (antiMute)
                    Visual.Visualize(PrimitiveType.Sphere, line.muteButton.gameObject.transform.position, Quaternion.identity, new Vector3(threshold, threshold, threshold), Color.red, -1, 0.1f);
            }
        }

        public static void LoadAntiReportFlags()
        {
            if (antiReportFlagsLoaded)
                return;

            try
            {
                if (File.Exists(AntiReportFlagsPath))
                    foreach (string id in JsonConvert.DeserializeObject<List<string>>(File.ReadAllText(AntiReportFlagsPath)) ?? new List<string>())
                        antiReportFlagged.Add(id);

                // Only now is the in-memory set a superset of the file, so saving cannot drop saved IDs.
                antiReportFlagsLoaded = true;
                antiReportFlagsLoadFailed = false;
            }
            catch (Exception swallowed)
            {
                antiReportFlagsLoadFailed = true;
                Logs.Debug(swallowed);
            }
        }

        private static void SaveAntiReportFlags()
        {
            LoadAntiReportFlags();

            // Never overwrite a file we have not read cleanly, or a read error would wipe the saved list.
            if (!antiReportFlagsLoaded || antiReportFlagsLoadFailed)
                return;

            try
            {
                Directory.CreateDirectory(PluginInfo.BaseDirectory);
                File.WriteAllText(AntiReportFlagsPath, JsonConvert.SerializeObject(antiReportFlagged.ToList(), Formatting.Indented));
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void AntiReportNametags()
        {
            LoadAntiReportFlags();

            if (Networking.InRoom)
            {
                HashSet<string> roomIds = antiReportRoomIds;
                roomIds.Clear();
                foreach (var np in ManagerRegistry.NetworkSystem.AllNetPlayers)
                {
                    if (np?.UserId == null)
                        continue;
                    roomIds.Add(np.UserId);
                    antiReportNames[np.UserId] = CleanPlayerName(np.NickName);
                }

                // Flag someone who left within the window after a hand was last near their report button.
                if (antiReportLastNear.Count > 0)
                    foreach (KeyValuePair<string, float> near in antiReportLastNear.ToList())
                    {
                        if (roomIds.Contains(near.Key))
                            continue;

                        if (Time.time - near.Value <= antiReportLeaveWindow)
                            FlagAntiReport(near.Key, antiReportNames.TryGetValue(near.Key, out string n) ? n : null);

                        // They left, so stop tracking them either way.
                        antiReportLastNear.Remove(near.Key);
                    }

                if (antiReportNames.Count > roomIds.Count)
                    foreach (string stale in antiReportNames.Keys.ToList())
                        if (!roomIds.Contains(stale))
                            antiReportNames.Remove(stale);

                List<VRRig> rigs = Players.ActiveRigs;
                handStamp++;
                foreach (GorillaPlayerScoreboardLine line in GorillaScoreboardTotalUpdater.allScoreboardLines)
                {
                    string subjectId = line.linePlayer?.UserId;
                    if (subjectId == null || !roomIds.Contains(subjectId) || line.reportButton == null)
                        continue;

                    Vector3 button = line.reportButton.transform.position;
                    for (int i = 0; i < rigs.Count; i++)
                    {
                        if (!HandNear(rigs[i], i, button, antiReportNametagRange))
                            continue;

                        // Record the latest moment any hand was near, so a stale touch expires after the window.
                        antiReportLastNear[subjectId] = Time.time;
                        break;
                    }
                }
            }

            Visual.RigTags("AntiReportTag", rig =>
            {
                string userId = GetPlayerFromVRRig(rig)?.UserId;
                return userId != null && antiReportFlagged.Contains(userId) ? "Anti Report" : null;
            }, _ => new Color(0.65f, 0.3f, 1f));
        }

        public static void DisableAntiReportNametags()
        {
            Visual.DisableRigTags("AntiReportTag");
            antiReportLastNear.Clear();
        }

        public static void FlagAntiReport(string userId, string displayName)
        {
            if (string.IsNullOrEmpty(userId))
                return;

            LoadAntiReportFlags();
            Notifications.SendFormat("purple", "ANTI-REPORT", $"{(string.IsNullOrEmpty(displayName) ? "A player" : displayName)} had anti report on, they have been disconnected.", 5000);
            if (antiReportFlagged.Add(userId))
                SaveAntiReportFlags();
        }

        private static readonly Dictionary<string, float> antiReportTriggerPending = new Dictionary<string, float>();
        private static readonly Dictionary<string, string> antiReportTriggerNames = new Dictionary<string, string>();

        // A player a Trigger Anti Report mod just reported: if they drop within 0.5s of the call, they had anti report.
        public static void MarkAntiReportTriggered(string userId, string displayName)
        {
            if (string.IsNullOrEmpty(userId) || userId == Networking.LocalPlayer?.UserId)
                return;

            antiReportTriggerPending[userId] = Time.time + 0.2f;
            antiReportTriggerNames[userId] = displayName;
        }

        public static void ProcessAntiReportTriggered()
        {
            if (antiReportTriggerPending.Count == 0)
                return;

            // If I am the one who left, everyone reads as gone. Drop the pending list instead of flagging them all.
            if (!Networking.InRoom)
            {
                antiReportTriggerPending.Clear();
                antiReportTriggerNames.Clear();
                return;
            }

            foreach (KeyValuePair<string, float> pending in antiReportTriggerPending.ToList())
            {
                if (Time.time > pending.Value)
                    // Window passed: they stayed (or the entry is stale), so never flag them.
                    RemoveTriggerPending(pending.Key);
                else if (GetPlayerFromID(pending.Key) == null)
                {
                    FlagAntiReport(pending.Key, antiReportTriggerNames.TryGetValue(pending.Key, out string name) ? name : null);
                    RemoveTriggerPending(pending.Key);
                }
            }
        }

        private static void RemoveTriggerPending(string userId)
        {
            antiReportTriggerPending.Remove(userId);
            antiReportTriggerNames.Remove(userId);
        }

        private struct HandPositions
        {
            public int stamp;
            public Vector3 right, left, rightSync, leftSync;
        }

        private static HandPositions[] handPositions = new HandPositions[20];
        private static int handStamp;

        // Hands are read once per handStamp, so raise it before checking buttons and after anything that can move players
        private static bool HandNear(VRRig vrrig, int index, in Vector3 position, float range)
        {
            if (index >= handPositions.Length)
                Array.Resize(ref handPositions, index * 2);

            ref HandPositions hands = ref handPositions[index];
            if (hands.stamp != handStamp)
            {
                if (vrrig == null)
                    return false;

                hands.right = vrrig.rightHandTransform.position;
                hands.left = vrrig.leftHandTransform.position;
                hands.rightSync = vrrig.rightHand.syncPos;
                hands.leftSync = vrrig.leftHand.syncPos;
                hands.stamp = handStamp;
            }

            float low = position.x - range - 0.01f, high = position.x + range + 0.01f;
            if ((hands.right.x < low || hands.right.x > high) && (hands.left.x < low || hands.left.x > high)
                && (hands.rightSync.x < low || hands.rightSync.x > high) && (hands.leftSync.x < low || hands.leftSync.x > high))
                return false;

            return Vector3.Distance(hands.right, position) < range
                || Vector3.Distance(hands.left, position) < range
                || Vector3.Distance(hands.rightSync, position) < range
                || Vector3.Distance(hands.leftSync, position) < range;
        }

        private static readonly Dictionary<string, HashSet<string>> reportCounts = new Dictionary<string, HashSet<string>>();

        // Lines that may still show a count, also after the mod was turned off while they were hidden
        private static readonly HashSet<GorillaPlayerScoreboardLine> countedLines = new HashSet<GorillaPlayerScoreboardLine>();

        private static TMPro.TMP_Text ReportText(GorillaPlayerScoreboardLine line) =>
            line.reportButton != null ? line.reportButton.GetComponentInChildren<TMPro.TMP_Text>() : null;

        public static void EnableReportCounter() =>
            ManagerRegistry.NetworkingClient.EventReceived += EventReceived_ReportCounter;

        public static void DisableReportCounter()
        {
            ManagerRegistry.NetworkingClient.EventReceived -= EventReceived_ReportCounter;
            reportCounts.Clear();

            foreach (GorillaPlayerScoreboardLine line in GorillaScoreboardTotalUpdater.allScoreboardLines)
            {
                TMPro.TMP_Text text = ReportText(line);
                if (text != null && text.text.StartsWith("REPORT (x"))
                    text.text = "REPORT";
            }
        }

        private static void EventReceived_ReportCounter(EventData data)
        {
            try
            {
                if (data.Code != Photon.Pun.PunEvent.RPC)
                    return;

                string rpcName = PhotonNetwork.PhotonServerSettings.RpcList[int.Parse(((Hashtable)data.CustomData)[5].ToString())];
                object[] args = (object[])((Hashtable)data.CustomData)[4];
                if (rpcName != "RPC_PlayHandTap" || (int)args[0] != 67)
                    return;

                VRRig reporter = Players.ActiveRigs.FirstOrDefault(rig => rig != null && !rig.isLocal && rig.GetPhotonPlayer()?.ActorNumber == data.Sender);
                string reporterId = reporter?.GetPlayer()?.UserId;
                if (reporterId == null)
                    return;

                Vector3 hand = ((bool)args[1] ? reporter.leftHandTransform : reporter.rightHandTransform).position;

                foreach (GorillaPlayerScoreboardLine line in GorillaScoreboardTotalUpdater.allScoreboardLines)
                {
                    string subjectId = line.linePlayer?.UserId;
                    if (subjectId == null || subjectId == reporterId || line.reportButton == null)
                        continue;

                    if (Vector3.Distance(hand, line.reportButton.transform.position) > 0.4f)
                        continue;

                    if (!reportCounts.TryGetValue(subjectId, out HashSet<string> reporters))
                        reportCounts[subjectId] = reporters = new HashSet<string>();

                    reporters.Add(reporterId);
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void ReportCounter()
        {
            if (!Networking.InRoom)
                reportCounts.Clear();

            if (reportCounts.Count == 0 && countedLines.Count == 0)
                return;

            foreach (GorillaPlayerScoreboardLine line in GorillaScoreboardTotalUpdater.allScoreboardLines)
            {
                string userId = line.linePlayer?.UserId;
                if (userId == null)
                    continue;

                int count = reportCounts.TryGetValue(userId, out HashSet<string> reporters) ? reporters.Count : 0;
                if (count == 0 && !countedLines.Contains(line))
                    continue;

                TMPro.TMP_Text text = ReportText(line);
                if (text == null)
                    continue;

                bool counted = text.text.StartsWith("REPORT (x");
                if (count > 0 && (counted || text.text == "REPORT"))
                {
                    text.text = $"REPORT (x{count})";
                    countedLines.Add(line);
                }
                else if (count == 0)
                {
                    if (counted)
                        text.text = "REPORT";

                    countedLines.Remove(line);
                }
            }
        }

        private static readonly Dictionary<string, HashSet<string>> reportReputation = new Dictionary<string, HashSet<string>>();
        private static readonly Dictionary<string, float> reportReputationFired = new Dictionary<string, float>();
        private static float lastReportReputationTime = -100f;

        public static void EnableReportReputationBot() =>
            ManagerRegistry.NetworkingClient.EventReceived += EventReceived_ReportReputation;

        public static void DisableReportReputationBot()
        {
            ManagerRegistry.NetworkingClient.EventReceived -= EventReceived_ReportReputation;
            reportReputation.Clear();
            reportReputationFired.Clear();
            lastReportReputationTime = -100f;
        }

        private static int ReportReputationReason(object raw)
        {
            if (raw == null)
                return -1;

            int reason;
            if (raw is GorillaPlayerLineButton.ButtonType type)
                reason = (int)type;
            else if (!int.TryParse(raw.ToString(), out reason))
                return -1;

            return reason >= 0 && reason <= 2 ? reason : -1;
        }

        private static void PruneReportReputation()
        {
            HashSet<string> present = new HashSet<string>();
            if (PhotonNetwork.CurrentRoom != null)
                foreach (Player player in PhotonNetwork.CurrentRoom.Players.Values)
                    if (!string.IsNullOrEmpty(player.UserId))
                        present.Add(player.UserId);

            foreach (string key in reportReputation.Keys.ToList())
            {
                int split = key.LastIndexOf(':');
                string subjectId = split > 0 ? key.Substring(0, split) : key;
                if (!present.Contains(subjectId))
                    reportReputation.Remove(key);
            }

            foreach (string key in reportReputationFired.Keys.ToList())
                if (Time.time - reportReputationFired[key] >= 300f)
                    reportReputationFired.Remove(key);
        }

        private static void EventReceived_ReportReputation(EventData data)
        {
            try
            {
                if (!Networking.InRoom)
                {
                    reportReputation.Clear();
                    reportReputationFired.Clear();
                    return;
                }

                if (data.Code != 50)
                    return;

                if (!(data.CustomData is object[] args) || args.Length < 3)
                    return;

                PruneReportReputation();

                string subjectId = args[0] as string;
                int reason = ReportReputationReason(args[1]);
                if (string.IsNullOrEmpty(subjectId) || reason < 0)
                    return;

                if (subjectId == PhotonNetwork.LocalPlayer.UserId)
                    return;

                Player reporter = PhotonNetwork.CurrentRoom?.GetPlayer(data.Sender, false);
                string reporterId = reporter?.UserId;
                if (string.IsNullOrEmpty(reporterId) || reporter.IsLocal || reporterId == subjectId)
                    return;

                string key = subjectId + ":" + reason;
                if (!reportReputation.TryGetValue(key, out HashSet<string> reporters))
                    reportReputation[key] = reporters = new HashSet<string>();

                reporters.Add(reporterId);
                if (reporters.Count < 2)
                    return;

                if (reportReputationFired.TryGetValue(key, out float fired) && Time.time - fired < 300f)
                    return;

                if (Time.time - lastReportReputationTime < 15f)
                    return;

                GorillaPlayerLineButton.ButtonType buttonType = reason == 0 ? GorillaPlayerLineButton.ButtonType.HateSpeech : reason == 1 ? GorillaPlayerLineButton.ButtonType.Cheating : GorillaPlayerLineButton.ButtonType.Toxicity;

                GorillaPlayerScoreboardLine line = Players.GetScoreboardLines(subjectId).FirstOrDefault();
                if (line != null && ((buttonType == GorillaPlayerLineButton.ButtonType.Cheating && line.reportedCheating) || (buttonType == GorillaPlayerLineButton.ButtonType.HateSpeech && line.reportedHateSpeech) || (buttonType == GorillaPlayerLineButton.ButtonType.Toxicity && line.reportedToxicity)))
                    return;

                string nickname = args[2] as string;
                if (string.IsNullOrEmpty(nickname))
                    nickname = line?.linePlayer?.NickName;
                if (string.IsNullOrEmpty(nickname))
                    nickname = "Player";
                if (nickname.Length > 12)
                    nickname = nickname[..12];

                GorillaPlayerScoreboardLine.ReportPlayer(subjectId, buttonType, nickname);
                reportReputationFired[key] = Time.time;
                lastReportReputationTime = Time.time;

                Notifications.SendFormat("purple", "REPORT REPUTATION", $"{nickname} was reported for {buttonType} alongside the others.");
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static bool rememberReporters;
        private static HashSet<string> knownReporters;
        private static readonly HashSet<string> warnedReporters = new HashSet<string>();
        private static readonly Dictionary<VRRig, Color> flaggedRigs = new Dictionary<VRRig, Color>();
        private static readonly Dictionary<GorillaPlayerScoreboardLine, Color> flaggedLines = new Dictionary<GorillaPlayerScoreboardLine, Color>();

        private static string ReportersPath => Path.Combine(PluginInfo.BaseDirectory, "ReportedBy.txt");

        private static HashSet<string> KnownReporters =>
            knownReporters ??= File.Exists(ReportersPath) ? new HashSet<string>(File.ReadAllLines(ReportersPath)) : new HashSet<string>();

        private static void RememberReporter(VRRig vrrig)
        {
            if (!rememberReporters || vrrig == null || vrrig.isLocal)
                return;

            string id = GetPlayerFromVRRig(vrrig)?.UserId;
            if (!string.IsNullOrEmpty(id) && KnownReporters.Add(id))
                File.WriteAllLines(ReportersPath, KnownReporters);
        }

        public static void FlagKnownReporters()
        {
            if (!Networking.InRoom)
            {
                ClearReporterFlags();
                warnedReporters.Clear();
                return;
            }

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (vrrig.isLocal) continue;

                NetPlayer player = GetPlayerFromVRRig(vrrig);
                if (player == null || !KnownReporters.Contains(player.UserId)) continue;

                if (!flaggedRigs.ContainsKey(vrrig))
                    flaggedRigs[vrrig] = vrrig.playerText1.color;
                vrrig.playerText1.color = Color.red;

                foreach (GorillaPlayerScoreboardLine line in player.GetScoreboardLines())
                {
                    if (!flaggedLines.ContainsKey(line))
                        flaggedLines[line] = line.playerName.color;
                    line.playerName.color = Color.red;
                }

                if (warnedReporters.Add(player.UserId))
                    Notifications.SendFormat("yellow", "WARNING", $"User {CleanPlayerName(player.NickName)} has previously reported you.");
            }
        }

        public static void ClearReporterFlags()
        {
            foreach (KeyValuePair<VRRig, Color> flagged in flaggedRigs)
                if (flagged.Key != null)
                    flagged.Key.playerText1.color = flagged.Value;

            foreach (KeyValuePair<GorillaPlayerScoreboardLine, Color> flagged in flaggedLines)
                if (flagged.Key != null)
                    flagged.Key.playerName.color = flagged.Value;

            flaggedRigs.Clear();
            flaggedLines.Clear();
        }

        public static void AntiReport(Action<VRRig, Vector3> onReport)
        {
            if (!Networking.InRoom) return;

            if (reportRig != null)
            {
                if (reportRig.IsLocal())
                    return;

                RememberReporter(reportRig);
                onReport?.Invoke(reportRig, reportRig.transform.position);
                reportRig = null;
                Achievements.Unlock(new Achievements.Achievement
                {
                    name = "Troublemaker",
                    description = "Evade a player report.",
                    icon = "Images/Achievements/troublemaker.png"
                });
                return;
            }

            handStamp++;
            foreach (GorillaPlayerScoreboardLine line in Networking.LocalPlayer.GetScoreboardLines())
            {
                Transform report = line.reportButton.transform;
                Vector3 reportPosition = report.position;
                Vector3? mutePosition = null;

                int index = -1;
                foreach (VRRig vrrig in Players.ActiveRigs)
                {
                    index++;
                    if (vrrig.isLocal)
                        continue;

                    if (!HandNear(vrrig, index, reportPosition, threshold) && !(antiMute && HandNear(vrrig, index, (mutePosition ??= line.muteButton.transform.position), threshold)))
                        continue;

                    if (smartAntiReport && !SmartAntiReport(line.linePlayer))
                        continue;

                    RememberReporter(vrrig);
                    onReport?.Invoke(vrrig, report.position);

                    handStamp++;
                    reportPosition = report.position;
                    mutePosition = null;
                }
            }
        }
        public static void AntiReportDisconnect()
        {
            AntiReport((vrrig, position) =>
            {
                ManagerRegistry.NetworkSystem.ReturnToSinglePlayer();
                Security.RPCProtection();

                if (!(Time.time > antiReportDelay)) return;
                antiReportDelay = Time.time + 1f;
                Notifications.SendFormat("purple", "ANTI-REPORT", GetPlayerFromVRRig(vrrig).NickName + " attempted to report you, you have been disconnected.");
            });
        }

        public static void AntiReportReconnect()
        {
            AntiReport((vrrig, position) =>
            {
                if (!(Time.time > antiReportDelay)) return;
                Room.Reconnect();
                Security.RPCProtection();

                antiReportDelay = Time.time + 1f;
                Notifications.SendFormat("purple", "ANTI-REPORT", GetPlayerFromVRRig(vrrig).NickName + " attempted to report you, you have been disconnected and will be reconnected shortly.");
            });
        }

        private static readonly List<float> masterSwitchTimes = new List<float>();
        private const int MasterSwitchLimit = 4;
        private const float MasterSwitchWindow = 3f;

        public static void EnableMasterSwitchProtection()
        {
            ManagerRegistry.NetworkSystem.OnMasterClientSwitchedEvent -= OnMasterSwitchedProtection;
            ManagerRegistry.NetworkSystem.OnMasterClientSwitchedEvent += OnMasterSwitchedProtection;
        }

        public static void DisableMasterSwitchProtection()
        {
            ManagerRegistry.NetworkSystem.OnMasterClientSwitchedEvent -= OnMasterSwitchedProtection;
            masterSwitchTimes.Clear();
        }

        private static void OnMasterSwitchedProtection(NetPlayer masterClient)
        {
            float now = Time.time;
            masterSwitchTimes.RemoveAll(time => now - time > MasterSwitchWindow);
            masterSwitchTimes.Add(now);

            if (masterSwitchTimes.Count < MasterSwitchLimit)
                return;

            masterSwitchTimes.Clear();
            ManagerRegistry.NetworkSystem.ReturnToSinglePlayer();
            Notifications.SendFormat("purple", "ANTI-CRASH", "The master client changed too many times in a row, you have been disconnected.");
        }

        public static void AntiReportJoinRandom()
        {
            AntiReport((vrrig, position) =>
            {
                if (!(Time.time > antiReportDelay)) return;

                Libraries.Networking.Rooms.JoinRandom();
                Security.RPCProtection();

                antiReportDelay = Time.time + 1f;
                Notifications.SendFormat("purple", "ANTI-REPORT", "" + GetPlayerFromVRRig(vrrig).NickName + " attempted to report you, you have been disconnected and will be reconnected shortly.");
            });
        }

        public static void EventReceived_AntiOculusReport(EventData data)
        {
            try
            {
                if (data.Code == Photon.Pun.PunEvent.RPC)
                {
                    var sender = ManagerRegistry.NetworkingClient.CurrentRoom.GetPlayer(data.Sender);
                    if (sender.IsLocal)
                        return;

                    string rpcName = PhotonNetwork.PhotonServerSettings.RpcList[int.Parse(((Hashtable)data.CustomData)[5].ToString())];
                    object[] args = (object[])((Hashtable)data.CustomData)[4];
                    if (rpcName == "RPC_PlayHandTap" && (int)args[0] == 67)
                    {
                        VRRig target = GetVRRigFromPlayer(sender);
                        if (Vector3.Distance(target.leftHandTransform.position, target.rightHandTransform.position) < 0.1f)
                            AntiReportFRT(ManagerRegistry.NetworkingClient.CurrentRoom.GetPlayer(data.Sender));
                    }
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void EnableAntiOculusReport() =>
            ManagerRegistry.NetworkingClient.EventReceived += EventReceived_AntiOculusReport;

        public static void DisableAntiOculusReport() =>
            ManagerRegistry.NetworkingClient.EventReceived -= EventReceived_AntiOculusReport;
        private static string notifyText;

        public static void AntiReportNotify()
        {
            if (!(Time.time > antiReportNotifyDelay)) return;

            notifyText = "";
            AntiReport((vrrig, position) =>
            {
                antiReportNotifyDelay = Time.time + 0.1f;

                if (notifyText == "")
                    notifyText = GetPlayerFromVRRig(vrrig).NickName;
                else
                {
                    if (notifyText.Contains("&"))
                        notifyText = GetPlayerFromVRRig(vrrig).NickName + ", " + notifyText;
                    else
                        notifyText += " & " + GetPlayerFromVRRig(vrrig).NickName;
                }
            });

            if (notifyText != "")
                Notifications.SendFormat("purple", "ANTI-REPORT", $"{notifyText} {(notifyText.Contains("&") || notifyText.Contains(",") ? "are" : "is")} reporting you.");
        }

        public static void AntiReportOverlay()
        {
            if (!(Time.time > antiReportNotifyDelay)) return;
            notifyText = null;
            AntiReport((vrrig, position) =>
            {
                if (notifyText == null)
                    notifyText = GetPlayerFromVRRig(vrrig).NickName;
                else
                {
                    if (notifyText.Contains("&"))
                        notifyText = GetPlayerFromVRRig(vrrig).NickName + ", " + notifyText;
                    else
                        notifyText += " & " + GetPlayerFromVRRig(vrrig).NickName;
                }
            });

            if (notifyText.IsNullOrEmpty())
                Notifications.information.Remove("Anti-Report");
            else
                Notifications.information["Anti-Report"] = notifyText;
        }

        public static void DisableMessageLimit()
        {
            DearLemmingController.instance.maxRetriesOnFail = int.MaxValue;
            DearLemmingController.instance.checkRetryCount = 0;
            DearLemmingController.instance.submitRetryCount = 0;
        }

        public static void AntiReportFRT(Player subject)
        {
            if (subject.IsLocal)
                return;

            reportRig = subject.VRRig();
        }

        private class CosmeticMarks
        {
            public bool guide, staff, special;
            public string title;
            public Dictionary<string, string> titles;
        }

        // Cosmetics() gives the same string until the player's cosmetics change
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<string, CosmeticMarks> cosmeticMarks =
            new System.Runtime.CompilerServices.ConditionalWeakTable<string, CosmeticMarks>();

        private static CosmeticMarks Marks(VRRig rig)
        {
            string cosmetics = rig.Cosmetics();
            if (!cosmeticMarks.TryGetValue(cosmetics, out CosmeticMarks marks))
                cosmeticMarks.Add(cosmetics, marks = new CosmeticMarks
                {
                    guide = cosmetics.Contains("LBAAK"),
                    staff = cosmetics.Contains("LBAAD") || cosmetics.Contains("LMAPY")
                });

            return marks;
        }

        private static bool HasSpecialCosmetic(VRRig rig, out string title)
        {
            CosmeticMarks marks = Marks(rig);
            Dictionary<string, string> titles = Visual.SpecialCosmetics;
            if (marks.titles != titles)
            {
                string cosmetics = rig.Cosmetics();
                marks.special = false;
                marks.title = null;
                foreach (KeyValuePair<string, string> cosmetic in titles)
                    if (cosmetics.Contains(cosmetic.Key))
                    {
                        marks.special = true;
                        marks.title = cosmetic.Value;
                        break;
                    }

                marks.titles = titles;
            }

            title = marks.title;
            return marks.special;
        }

        public static void AntiModerator()
        {
            foreach (var vrrig in Players.ActiveRigs)
            {
                CosmeticMarks marks = Marks(vrrig);
                if (!(!vrrig.isOfflineVRRig && marks.guide || marks.staff))
                    continue;

                try
                {
                    VRRig plr = vrrig;
                    NetPlayer player = GetPlayerFromVRRig(plr);
                    if (player != null)
                    {
                        string text = "Room: " + PhotonNetwork.CurrentRoom.Name;
                        float r = 0f;
                        float g = 0f;
                        float b = 0f;
                        try
                        {
                            r = plr.playerColor.r * 255;
                            g = plr.playerColor.r * 255;
                            b = plr.playerColor.r * 255;
                        }
                        catch { Logs.Log("Failed to log colors, rig most likely nonexistent"); }

                        try
                        {
                            text += "\n====================================\n";
                            text += string.Concat("Player Name: \"", player.NickName, "\", Player ID: \"", player.UserId, "\", Player Color: (R: ", r.ToString(), ", G: ", g.ToString(), ", B: ", b.ToString(), ")");
                        }
                        catch { Logs.Log("Failed to log player"); }

                        text += "\n====================================\n";
                        text += PluginInfo.GeneratedFileFooter;
                        string fileName = $"{PluginInfo.BaseDirectory}/" + player.NickName + " - Anti Moderator.txt";

                        File.WriteAllText(fileName, text);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
                ManagerRegistry.NetworkSystem.ReturnToSinglePlayer();
                Notifications.SendFormat("purple", "ANTI-MODERATOR", $"{vrrig.GetName()} is a moderator, you have been disconnected. Their player ID and room code have been saved to a file.");
            }
        }

        public static void AntiContentCreator()
        {
            foreach (var vrrig in Players.ActiveRigs)
            {
                if (vrrig.isOfflineVRRig || !HasSpecialCosmetic(vrrig, out _))
                    continue;

                try
                {
                    VRRig plr = vrrig;
                    NetPlayer player = GetPlayerFromVRRig(plr);
                    if (player != null)
                    {
                        string text = "Room: " + PhotonNetwork.CurrentRoom.Name;
                        float r = 0f;
                        float g = 0f;
                        float b = 0f;
                        try
                        {
                            r = plr.playerColor.r * 255;
                            g = plr.playerColor.r * 255;
                            b = plr.playerColor.r * 255;
                        }
                        catch { Logs.Log("Failed to log colors, rig most likely nonexistent"); }

                        try
                        {
                            text += "\n====================================\n";
                            text += string.Concat("Player Name: \"", player.NickName, "\", Player ID: \"", player.UserId, "\", Player Color: (R: ", r.ToString(), ", G: ", g.ToString(), ", B: ", b.ToString(), ")");
                        }
                        catch { Logs.Log("Failed to log player"); }

                        text += "\n====================================\n";
                        text += PluginInfo.GeneratedFileFooter;
                        string fileName = $"{PluginInfo.BaseDirectory}/" + player.NickName + " - Anti Content Creator.txt";

                        File.WriteAllText(fileName, text);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
                ManagerRegistry.NetworkSystem.ReturnToSinglePlayer();
                Notifications.SendFormat("purple", "ANTI-CONTENT CREATOR", $"{vrrig.GetName()} is a content creator, you have been disconnected. Their player ID and room code have been saved to a file.");
            }
        }
        public static void CosmeticNotifications()
        {
            VRRig specialRig = null;
            string specialCosmetic = null;

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (!(!rig.IsLocal()))
                    continue;

                if (HasSpecialCosmetic(rig, out specialCosmetic))
                {
                    specialRig = rig;
                    break;
                }
            }

            if (specialRig != null && !previousSpecial)
                Notifications.SendFormat($"#{specialRig.GetColor().ToHex()}", "COSMETIC", $"{specialRig.GetName()} has {specialCosmetic}.");

            previousSpecial = specialRig != null;
        }

        private static readonly HashSet<string> announcedPeople = new HashSet<string>();

        public static void KnownPersonNotifications()
        {
            if (!Networking.InRoom)
            {
                announcedPeople.Clear();
                return;
            }

            foreach (VRRig rig in Players.ActiveRigs)
            {
                string userId = rig.IsLocal() ? null : rig.Creator?.UserId;
                if (userId != null && Visual.VerifiedDictionary.TryGetValue(userId, out string name) && announcedPeople.Add(userId))
                    Notifications.SendFormat($"#{rig.GetColor().ToHex()}", "KNOWN", $"{name} is in your room as {rig.GetName().ClearTags()}.", 10000);
            }
        }

        public static void DisableKnownPersonNotifications() =>
            announcedPeople.Clear();

        public static void BypassAutomod()
        {
            GorillaTagger.moderationMutedTime = -1f;

            // These do not exist until the game has finished loading or while no voice connection is up.
            if (References.Computer != null && References.Computer.autoMuteType != "OFF")
            {
                References.Computer.autoMuteType = "OFF";
                PlayerPrefs.SetInt("autoMute", 0);
                PlayerPrefs.Save();
            }

            Recorder mic = ManagerRegistry.NetworkSystem?.VoiceConnection?.PrimaryRecorder;
            if (mic == null || References.LocalRig == null)
                return;

            if (mic.SourceType == Recorder.InputSourceType.AudioClip)
                return;

            float volume = 0f;
            GorillaSpeakerLoudness recorder = References.LocalRig.GetComponent<GorillaSpeakerLoudness>();
            if (recorder != null)
                volume = recorder.Loudness;

            if (volume == 0f)
            {
                if (lastVol != 0f)
                {
                    startSilenceTime = Time.time;
                    reloaded = false;
                }

                if (startSilenceTime > 0f && !reloaded && Time.time - startSilenceTime >= 0.25f)
                {
                    mic.RestartRecording(true);
                    reloaded = true;
                }
            }
            else
            {
                startSilenceTime = -1f;
                reloaded = false;
            }

            lastVol = volume;
        }

        public static void BypassModCheckers()
        {
            var player = PhotonNetwork.LocalPlayer;
            if (player == null) return;

            if (player.CustomProperties == null || player.CustomProperties.Count == 0) return;

            Hashtable toRemove = null;

            foreach (object keyObj in player.CustomProperties.Keys)
            {
                string key = keyObj?.ToString();
                if (key != null && !key.Equals(PlayerConfig.Player_HasDoneTutorial))
                    (toRemove ??= new Hashtable())[key] = null;
            }

            if (toRemove != null)
                player.SetCustomProperties(toRemove);
        }
        public static void AntiPredictions()
        {
            ViewSerialization.OverrideSerialization = () =>
            {
                MassSerialize(true, new[] { References.LocalRig.GetPhotonView() });

                Vector3 leftHandPosition = References.LocalRig.leftHand.rigTarget.localPosition;
                Vector3 rightHandPosition = References.LocalRig.rightHand.rigTarget.localPosition;

                smoothedLeftHandPosition = Vector3.Lerp(smoothedLeftHandPosition, leftHandPosition, 0.75f);
                smoothedRightHandPosition = Vector3.Lerp(smoothedRightHandPosition, rightHandPosition, 0.75f);

                References.LocalRig.leftHand.rigTarget.localPosition = smoothedLeftHandPosition;
                References.LocalRig.rightHand.rigTarget.localPosition = smoothedRightHandPosition;

                SendSerialize(References.LocalRig.GetPhotonView());

                References.LocalRig.leftHand.rigTarget.localPosition = leftHandPosition;
                References.LocalRig.rightHand.rigTarget.localPosition = rightHandPosition;

                return false;
            };
        }

        public static void ChangeIdentity()
        {
            string randomName = "gorilla";
            for (var i = 0; i < 4; i++)
                randomName += Random.Range(0, 9).ToString();

            ChangeName(randomName);

            byte randA = (byte)Random.Range(0, 255);
            byte randB = (byte)Random.Range(0, 255);
            byte randC = (byte)Random.Range(0, 255);
            ChangeColor(new Color32(randA, randB, randC, 255));
        }

        public static void ChangeIdentityRegular()
        {
            string prefix = Random.Range(0, 3) == 0 ? namePrefix[Random.Range(0, namePrefix.Length)] : "";
            string suffix = Random.Range(0, 3) == 0 ? nameSuffix[Random.Range(0, nameSuffix.Length)] : "";
            string fName = prefix + names[Random.Range(0, names.Length)] + suffix;
            ChangeName(fName.Length > 12 ? fName[..12] : fName);

            Color[] colors = {
                Color.cyan,
                Color.yellow,
                Color.blue,
                Color.gray,
                Color.black,
                Color.white,
                Color.magenta,
                Color.yellow,
                Color.green,
                new Color(1f, 0.5f, 1f, 255f),
                new Color(0f, 0.5f, 0f, 255f),
                new Color32(113, 0, 198, 255),
                new Color32(170, 198, 170, 255),
                new Color32(170, 170, 170, 255),
                new Color32(227, 170, 85, 255),
                new Color32(0, 226, 255, 255)
            };
            ChangeColor(colors[Random.Range(0, colors.Length)]);
        }

        public static void ChangeIdentityCustom()
        {
            string[] names = { "goldentrophy", "me" };
            Color[] colors = { new Color32(255, 128, 0, 255), Color.white };

            string fileName = $"{PluginInfo.BaseDirectory}/CustomIdentities.txt";
            if (File.Exists(fileName))
            {
                string[] data = File.ReadAllText(fileName).Split("\n");
                names = data[0].Split(";");
                colors = data[1].Split(";").Select(HexToColor).ToArray();
            }
            else
                File.WriteAllText(fileName, "iiMenu;me\nff8000;ffffff");

            string name = names[Random.Range(0, names.Length)];
            Color color = colors[Random.Range(0, colors.Length)];

            ChangeName(name.Length > 12 ? name[..12] : name);
            ChangeColor(color);
        }
        public static void ChangeIdentityOnDisconnect(Action identityType)
        {
            if (!Networking.InRoom && previouslyInLobby)
                identityType?.Invoke();

            previouslyInLobby = Networking.InRoom;
        }

        public static int pingSpoofValue = 200;
        public static void PingSpoof()
        {
            ViewSerialization.OverrideSerialization = () =>
            {
                MassSerialize(timeOffset: pingSpoofValue);
                return false;
            };
        }

        public static void NameSpoof()
        {
            nameSpoofRigs.RemoveAll(rig => !Players.ActiveRigs.Contains(rig));

            string archiveNickname = PhotonNetwork.NickName;
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig.isLocal) continue;
                if (!nameSpoofRigs.Contains(rig))
                {
                    VRRig randomRig = Players.ActiveRigs.Where(x => !x.IsLocal()).ToArray().GetRandomItem();
                    string fName = Extensions.Players.CleanPlayerName(randomRig.GetName());
                    ChangeName(fName.EnforceLength(12), true);

                    Color color = randomRig.GetColor();
                    References.MyRigView?.SendRPC("RPC_InitializeNoobMaterial", rig.GetPlayer(), (float)color.r, (float)color.g, (float)color.b);
                    Security.RPCProtection();
                    nameSpoofRigs.Add(rig);
                }
            }

            if (PhotonNetwork.NickName != archiveNickname)
                PhotonNetwork.NickName = archiveNickname;
        }
        public static void ColorSpoof()
        {
            colorSpoofRigs.RemoveAll(rig => !Players.ActiveRigs.Contains(rig));

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig.isLocal || colorSpoofRigs.Contains(rig)) continue;

                Color color = Players.ActiveRigs.Where(x => !x.IsLocal()).ToArray().GetRandomItem().playerColor;
                References.MyRigView?.SendRPC("RPC_InitializeNoobMaterial", rig.GetPlayer(), color.r, color.g, color.b);
                colorSpoofRigs.Add(rig);
            }
        }
        private static bool invertColorUsed;
        private static bool invertColorHeld;
        private static string invertColorRoom;

        public static void InvertColor()
        {
            if (!Networking.InRoom)
            {
                invertColorUsed = false;
                return;
            }

            string room = Networking.RoomName;
            if (room != invertColorRoom)
            {
                invertColorRoom = room;
                invertColorUsed = false;
            }

            bool pressed = rightTriggerPressed && !invertColorHeld;
            invertColorHeld = rightTriggerPressed;
            if (!pressed || invertColorUsed)
                return;

            if (References.Computer.IsVStumpRoomName(room))
            {
                Notifications.SendFormat("yellow", "INVERT", "You are in the stump.", 3000);
                return;
            }

            Color color = References.LocalRig.playerColor;
            ChangeColor(new Color(1f - color.r, 1f - color.g, 1f - color.b, color.a));
            invertColorUsed = true;
            Notifications.SendFormat("green", "INVERT", "Inverted your color.", 3000);
        }

        public static void ApplyRankedTier(int index)
        {
            rankIndex = index;
            Fun.targetRank = ((RankedProgressionManager.ERankedMatchmakingTier)index).ToString();
        }
        public static void ApplyBadgeTier(int index) => targetBadge = index;

        public static void OnlySerializeNecessary()
        {
            ViewSerialization.OverrideSerialization = () =>
            {
                SendSerialize(References.LocalRig.GetPhotonView());

                return false;
            };
        }
        public static void SteamDetector()
        {
            bool playerOnSteam = Players.ActiveRigs.Any(vrrig => !vrrig.IsLocal() && vrrig.IsSteam());
            if (playerOnSteam && !Important.lastSteam)
            {
                VRRig vrrig = Players.ActiveRigs.First(vrrig => !vrrig.IsLocal() && vrrig.IsSteam());
                Notifications.SendFormat("red", "STEAM", $"{vrrig.GetName()} is on Steam.");

                Libraries.Core.Assets.LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Mods/Safety/steam.ogg", "Audio/Mods/Safety/steam.ogg", clip => Play2DAudio(clip, buttonClickVolume / 10f));
            }

            Important.lastSteam = playerOnSteam;
        }

        private static string guardedRoom;

        public static void PublicRoomGuard()
        {
            if (!Networking.InRoom || ManagerRegistry.NetworkSystem.SessionIsPrivate)
            {
                guardedRoom = null;
                return;
            }

            if (guardedRoom == Networking.RoomName)
                return;

            guardedRoom = Networking.RoomName;
            string[] risky = Manager.modules.Values.SelectMany(list => list)
                .Where(module => module.enabled && module.isTogglable && (module.detected || module.warning))
                .Select(module => module.name).Distinct().ToArray();

            foreach (string name in risky)
                Manager.Toggle(name);

            if (risky.Length > 0)
                Notifications.SendFormat("yellow", "ROOM GUARD", $"This room is public. Turned off {string.Join(", ", risky)}.");
        }

        public static void DisablePublicRoomGuard() => guardedRoom = null;

        private const int ModHistoryLimit = 5000;
        private static readonly string modHistoryPath = $"{PluginInfo.BaseDirectory}/iiMenu_ModHistory.txt";
        private static bool modHistory;

        public static void EnableModHistory()
        {
            modHistory = true;
            if (!File.Exists(modHistoryPath)) return;

            string[] lines = File.ReadAllLines(modHistoryPath);
            if (lines.Length > ModHistoryLimit)
                File.WriteAllLines(modHistoryPath, lines.Skip(lines.Length - ModHistoryLimit));
        }

        public static void DisableModHistory() => modHistory = false;

        public static void RecordModUse(string name, string state)
        {
            if (!modHistory || iiMenu.Backend.Preferences.IsApplyingPreferences) return;

            try { File.AppendAllText(modHistoryPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} | {state} | {iiMenu.Extensions.Strings.ClearTags(name)}\n"); }
            catch (Exception e) { Logs.LogError($"Could not write the mod history: {e.Message}"); }
        }

        public static void OpenModHistory()
        {
            if (File.Exists(modHistoryPath))
                Files.Start(Path.Combine(Files.GetGamePath(), modHistoryPath));
            else
                Notifications.SendFormat("red", "ERROR", "There is no mod history yet. Turn on Mod History first.");
        }

        private static readonly string watchlistPath = $"{PluginInfo.BaseDirectory}/iiMenu_Watchlist.txt";
        private static HashSet<string> watchlist;
        private static float watchdogDelay;

        private static HashSet<string> LoadWatchlist()
        {
            if (watchlist != null) return watchlist;
            watchlist = File.Exists(watchlistPath)
                ? new HashSet<string>(File.ReadAllLines(watchlistPath).Where(line => !string.IsNullOrWhiteSpace(line)))
                : new HashSet<string>();
            return watchlist;
        }

        public static void WatchdogMarkAll()
        {
            HashSet<string> list = LoadWatchlist();
            foreach (Player player in PhotonNetwork.PlayerListOthers)
                list.Add(player.UserId);

            File.WriteAllLines(watchlistPath, list);
            Notifications.SendFormat("green", "WATCHDOG", $"Added {PhotonNetwork.PlayerListOthers.Length} players to the watchlist.");
        }

        public static void WatchdogClear()
        {
            watchlist = new HashSet<string>();
            if (File.Exists(watchlistPath))
                File.Delete(watchlistPath);

            Notifications.SendFormat("green", "WATCHDOG", "Cleared the watchlist.");
        }

        public static void WatchdogAutoLeave()
        {
            if (!Networking.InRoom || Time.time < watchdogDelay)
                return;

            HashSet<string> list = LoadWatchlist();
            if (list.Count == 0)
                return;

            foreach (Player player in PhotonNetwork.PlayerListOthers)
            {
                if (!list.Contains(player.UserId))
                    continue;

                watchdogDelay = Time.time + 5f;
                Notifications.SendFormat("red", "WATCHDOG", "A watched player is here. Leaving.");
                iiMenu.Libraries.Networking.Rooms.JoinRandom();
                break;
            }
        }

        private static bool micGateMuted;

        public static void MicSafetyGate()
        {
            if (!Networking.InRoom)
                return;

            bool reachable = false;
            List<VRRig> rigs = Players.ActiveRigs;
            handStamp++;
            foreach (GorillaPlayerScoreboardLine line in Networking.LocalPlayer.GetScoreboardLines())
            {
                Vector3 reportPos = line.reportButton.transform.position;
                for (int i = 0; i < rigs.Count && !reachable; i++)
                    reachable = HandNear(rigs[i], i, reportPos, threshold) && !rigs[i].IsLocal();
            }

            if (reachable && !micGateMuted)
            {
                micGateMuted = true;
                Microphone.MuteMicrophone(true);
            }
            else if (!reachable && micGateMuted)
            {
                micGateMuted = false;
                Microphone.MuteMicrophone(false);
            }
        }

        public static void DisableMicSafetyGate()
        {
            if (micGateMuted)
            {
                micGateMuted = false;
                Microphone.MuteMicrophone(false);
            }
        }

        #region Anti Microphone Spam

        private sealed class MicSpamState
        {
            public float baseline;
            public float baselineTime;
            public float spikeTime;
        }

        private static readonly Dictionary<string, MicSpamState> micSpamStates = new Dictionary<string, MicSpamState>();
        private static readonly HashSet<string> micSpamPresent = new HashSet<string>();
        private const float micSpamFactor = 3f;
        private const float micSpamFloor = 0.35f;
        private const float micSpamCeiling = 0.8f;
        private const float micSpamDuration = 3.5f;
        private const float micSpamBaselineTime = 2f;
        private const float micSpamBaselineSpeed = 0.25f;

        public static void AntiMicrophoneSpam()
        {
            if (!Networking.InRoom)
            {
                micSpamStates.Clear();
                return;
            }

            HashSet<string> present = micSpamPresent;
            present.Clear();
            bool left = false;
            float deltaTime = Time.deltaTime;

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig == null || rig.IsLocal())
                    continue;

                NetPlayer player = rig.GetPlayer();
                if (player == null || string.IsNullOrEmpty(player.UserId))
                    continue;

                present.Add(player.UserId);
                if (!micSpamStates.TryGetValue(player.UserId, out MicSpamState state))
                    micSpamStates[player.UserId] = state = new MicSpamState();

                GorillaSpeakerLoudness loudness = rig.GetComponent<GorillaSpeakerLoudness>();
                if (loudness == null || !loudness.IsSpeaking || loudness.LoudnessNormalized <= 0f)
                {
                    state.spikeTime = Mathf.Max(0f, state.spikeTime - deltaTime * 2f);
                    continue;
                }

                GorillaPlayerScoreboardLine line = player.GetScoreboardLines().FirstOrDefault();
                if (line == null || line.muteButton == null || line.muteButton.isOn || line.muteButton.isAutoOn)
                {
                    micSpamStates.Remove(player.UserId);
                    continue;
                }

                float level = loudness.LoudnessNormalized;
                bool spike = level >= micSpamCeiling || (state.baselineTime >= micSpamBaselineTime && level >= micSpamFloor && level >= state.baseline * micSpamFactor);

                if (spike)
                {
                    state.spikeTime += deltaTime;
                    if (state.spikeTime < micSpamDuration)
                        continue;

                    line.muteButton.isOn = true;
                    line.PressButton(true, GorillaPlayerLineButton.ButtonType.Mute);
                    micSpamStates.Remove(player.UserId);
                    Notifications.SendFormat("purple", "MIC SPAM", $"{player.NickName} was muted for microphone spam.");
                    continue;
                }

                state.spikeTime = Mathf.Max(0f, state.spikeTime - deltaTime * 2f);

                if (state.baselineTime < micSpamBaselineTime)
                {
                    state.baseline = (state.baseline * state.baselineTime + level * deltaTime) / (state.baselineTime + deltaTime);
                    state.baselineTime += deltaTime;
                }
                else
                    state.baseline += (level - state.baseline) * Mathf.Clamp01(micSpamBaselineSpeed * deltaTime);
            }

            foreach (KeyValuePair<string, MicSpamState> state in micSpamStates)
                if (!present.Contains(state.Key))
                    left = true;

            if (left)
                foreach (string userId in micSpamStates.Keys.Where(id => !present.Contains(id)).ToList())
                    micSpamStates.Remove(userId);
        }

        public static void DisableAntiMicrophoneSpam() =>
            micSpamStates.Clear();

        #endregion

        public static class AntiCheat
        {
            public static bool TimerCheck;
            public static bool FlyCheck;
            public static bool GravityCheck;
            public static bool ReportCheaters;
            public static bool NotifyOnce;
            public static bool ShowProgress;
            public static bool LongArmsCheck;
            public static bool SpeedCheck;
            public static bool TeleportCheck;
            public static bool WallWalkCheck;
            public static bool PhaseCheck;
            public static bool TagReachCheck;
            public static bool HandTeleportCheck;

            public static bool Dedupe;
            private static readonly Dictionary<string, float> lastNotified = new Dictionary<string, float>();

            public static bool ShouldNotify(string userId)
            {
                if (!Dedupe)
                    return true;

                string key = userId ?? "";
                if (lastNotified.TryGetValue(key, out float time) && Time.unscaledTime - time < 1f)
                    return false;

                lastNotified[key] = Time.unscaledTime;
                return true;
            }

            private static bool antiCheatEnabled;

            private abstract class AntiCheatCheck
            {
                public abstract string Name { get; }
                public abstract string Label { get; }
                public abstract float DecayTime { get; }
                public abstract int FailureCount { get; }
                public abstract bool Enabled { get; }
                public abstract bool Test(VRRig rig);

                // Swimming, surfacing and diving in move players in ways these checks read as cheating, and so do ropes, gliders, wind and launchers
                public virtual bool SkipAssisted => false;

                private static bool NearWater(VRRig rig) =>
                    Physics.CheckSphere(rig.syncPos, Mathf.Max(rig.scaleFactor, 0.1f) * 1.5f, References.Player.waterLayer, QueryTriggerInteraction.Collide);

                private static Collider[] nearby = new Collider[128];

                private static readonly Dictionary<VRRig, (double Checked, double Last)> assists = new Dictionary<VRRig, (double, double)>();

                private static bool IsAssisted(VRRig rig)
                {
                    if (rig.grabbedRopeIndex != -1 || rig.mountedMovingSurfaceId != -1 || rig.hoverboardVisual.IsHeld
                        || rig.leftHandLink.IsLinkActive() || rig.rightHandLink.IsLinkActive())
                        return true;

                    GameModeType mode = ManagerRegistry.GorillaGameManager.GameType();
                    if (mode == GameModeType.SuperInfect || mode == GameModeType.SuperCasual || mode == GameModeType.Custom || NearWater(rig))
                        return true;

                    int count;
                    while ((count = Physics.OverlapSphereNonAlloc(rig.syncPos, Mathf.Max(rig.scaleFactor, 0.1f) * 1.5f, nearby, Physics.AllLayers, QueryTriggerInteraction.Collide)) == nearby.Length)
                        nearby = new Collider[count * 2];

                    for (int i = 0; i < count; i++)
                    {
                        Collider collider = nearby[i];
                        if (collider.TryGetComponent(out ForceVolume _) || collider.TryGetComponent(out GliderWindVolume _)
                            || collider.TryGetComponent(out GorillaTag.Gravity.BasicGravityZone _) || collider.TryGetComponent(out GorillaTag.Gravity.GravityZoneProxy _)
                            || collider.GetComponentInParent<GliderHoldable>() != null || collider.GetComponentInParent<Ballista>() != null
                            || collider.GetComponentInParent<BuilderPieceBallista>() != null)
                            return true;
                    }

                    return false;
                }

                protected static double LastAssist(VRRig rig)
                {
                    double now = rig.velocityHistoryList[0].time;
                    if (!assists.TryGetValue(rig, out (double Checked, double Last) assist) || assist.Last > now)
                        assist = (double.MinValue, double.MinValue);

                    if (assist.Checked != now)
                        assists[rig] = assist = (now, IsAssisted(rig) ? now : assist.Last);

                    return assist.Last;
                }

                // Speed gained from a rope or launcher is kept until the player lands
                private static bool CarryingMomentum(VRRig rig)
                {
                    if (rig.velocityHistoryList == null || rig.velocityHistoryList.Count == 0)
                        return false;

                    double last = LastAssist(rig);
                    return rig.velocityHistoryList[0].time - last < 5d && rig.LastTouchedGroundAtNetworkTime < last + 0.5d;
                }

                private static readonly Dictionary<VRRig, (float Limit, float Time)> speedLimits = new Dictionary<VRRig, (float, float)>();

                // Players keep the speed of their last jump when their limit drops, so the highest recent limit counts
                protected static float SpeedLimit(VRRig rig)
                {
                    GameModeType mode = ManagerRegistry.GorillaGameManager.GameType();
                    float limit = mode == GameModeType.HuntDown || mode == GameModeType.Paintbrawl ? 8.5f : rig.GetMaxSpeed();
                    limit *= rig.scaleFactor * References.Player.nativeScaleMagnitudeAdjustmentFactor.Evaluate(rig.NativeScale);

                    if (speedLimits.TryGetValue(rig, out (float Limit, float Time) recent) && recent.Limit > limit && Time.time - recent.Time < 2f)
                        return recent.Limit;

                    speedLimits[rig] = (limit, Time.time);
                    return limit;
                }

                private static readonly HashSet<string> reportedCheaters = new HashSet<string>();
                private static readonly HashSet<string> notifiedCheaters = new HashSet<string>();
            private readonly Dictionary<string, (int Count, float Time)> failures = new Dictionary<string, (int, float)>();

                protected static bool TryGetVelocities(VRRig rig, out Vector3 latest, out Vector3 previous)
                {
                    latest = previous = Vector3.zero;

                    var history = rig.velocityHistoryList;
                    if (history == null || history.Count < 2)
                        return false;

                    latest = rig.LatestVelocity();
                    previous = history[1].vel;
                    return true;
                }

                protected static Vector3 AverageVelocity(CircularBuffer<VRRig.VelocityTime> history, int newest, int oldest)
                {
                    Vector3 travelled = Vector3.zero;
                    for (int i = newest; i < oldest; i++)
                        travelled += history[i].vel * (float)(history[i].time - history[i + 1].time);

                    return travelled / (float)(history[newest].time - history[oldest].time);
                }

                public void Evaluate(VRRig rig, NetPlayer player, string userId)
                {
                    if (!Enabled || (SkipAssisted && CarryingMomentum(rig)) || !Test(rig))
                        return;

                    failures.TryGetValue(userId, out (int Count, float Time) entry);
                    if (entry.Count > 0 && Time.time - entry.Time > DecayTime)
                        entry.Count = 0;

                    entry.Count++;
                    entry.Time = Time.time;
                    failures[userId] = entry;

                    if (entry.Count < FailureCount && !ShowProgress)
                        return;

                    string playerName = string.IsNullOrEmpty(player.NickName) ? "A player" : player.NickName.ClearTags();

                    if (ReportCheaters && entry.Count == FailureCount && reportedCheaters.Add(Name + ":" + userId))
                    {
                        string reportName = string.IsNullOrEmpty(playerName) ? "Player" : (playerName.Length > 12 ? playerName[..12] : playerName);
                        GorillaPlayerScoreboardLine.ReportPlayer(userId, GorillaPlayerLineButton.ButtonType.Cheating, reportName);
                    }

                    float progress = (float)Math.Min(entry.Count, FailureCount) / FailureCount;
                    Color flagColor = progress < 0.5f
                        ? Color.Lerp(Color.green, Color.yellow, progress * 2f)
                        : Color.Lerp(Color.yellow, Color.red, (progress - 0.5f) * 2f);
                    string flagTag = $"<color=grey>[</color><color=#{ColorToHex(flagColor)}>X</color><color=grey>]</color>";
                    string score = $"[{Math.Min(entry.Count, FailureCount)}{(entry.Count > FailureCount ? "+" : "")}/{FailureCount}]";

                    string notifyKey = Name + ":" + userId + ":" + Math.Min(entry.Count, FailureCount);
                    if ((!NotifyOnce || !notifiedCheaters.Contains(notifyKey)) && ShouldNotify(userId))
                    {
                        notifiedCheaters.Add(notifyKey);
                        Notifications.Send($"{flagTag} Player {playerName} failed check {Name} {score}");
                    }

                    if (entry.Count == FailureCount)
                        Logs.Log($"[Anti Cheat] {playerName} ({userId}) failed check {Name} ({Label}) {score}.");
                }

                public virtual void Reset() => failures.Clear();

                public static void ResetReports()
                {
                    reportedCheaters.Clear();
                    notifiedCheaters.Clear();
                    assists.Clear();
                    speedLimits.Clear();
                }
            }

            private class AntiCheatTimerCheck : AntiCheatCheck
            {
                public override string Name => "Timer";
                public override string Label => "serialization timer manipulation";
                public override float DecayTime => 60f;
                public override int FailureCount => 3;
                public override bool Enabled => TimerCheck;

                public override bool Test(VRRig rig)
                {
                    var history = rig.velocityHistoryList;
                    return history != null && history.Count > 1 && history[0].time - history[1].time < 0.09d;
                }
            }

            private class AntiCheatFlyUpCheck : AntiCheatCheck
            {
                public override string Name => "FlyUp";
                public override bool SkipAssisted => true;
                public override string Label => "flying";
                public override float DecayTime => 0.5f;
                public override int FailureCount => 10;
                public override bool Enabled => FlyCheck;

                public override bool Test(VRRig rig)
                {
                    if (!TryGetVelocities(rig, out Vector3 latest, out Vector3 previous))
                        return false;

                    // Climbing and jumping push upwards too, so only players who have been airborne for both samples count
                    if (rig.velocityHistoryList.Count < 3 || rig.LastTouchedGroundAtNetworkTime > rig.velocityHistoryList[2].time - 0.5d)
                        return false;

                    return latest.y - previous.y >= 0.2f * Mathf.Max(rig.scaleFactor, 1f) && Vector3.Distance(latest.X_Z(), previous.X_Z()) < 0.1f;
                }
            }

            private class AntiCheatFlyFastCheck : AntiCheatCheck
        {
            public override string Name => "FlyFast";
            public override bool SkipAssisted => true;
            public override string Label => "flying";
            public override float DecayTime => 1f;
            public override int FailureCount => 5;
            public override bool Enabled => FlyCheck;

            public override bool Test(VRRig rig)
            {
                if (!TryGetVelocities(rig, out Vector3 latest, out _))
                    return false;

                return latest.y > SpeedLimit(rig) * 1.1f + 0.5f;
            }
        }
        private class AntiCheatFlyGravityCheck : AntiCheatCheck
            {
                public override string Name => "FlyGravity";
                public override bool SkipAssisted => true;
                public override string Label => "flying";
                public override float DecayTime => 0.5f;
                public override int FailureCount => 10;
                public override bool Enabled => FlyCheck;

                public override bool Test(VRRig rig)
                {
                    if (!TryGetVelocities(rig, out Vector3 latest, out Vector3 previous))
                        return false;

                    return latest.y - previous.y < -1.3f * Mathf.Max(rig.scaleFactor, 1f);
                }
            }

            private class AntiCheatFlyAirCheck : AntiCheatCheck
            {
                public override string Name => "FlyAir";
                public override bool SkipAssisted => true;
                public override string Label => "flying";
                public override float DecayTime => 10f;
                public override int FailureCount => 3;
                public override bool Enabled => FlyCheck;

                public override bool Test(VRRig rig)
                {
                    if (!TryGetVelocities(rig, out Vector3 latest, out Vector3 previous))
                        return false;

                    return latest.y > previous.y &&
                        !Physics.CheckSphere(rig.syncPos, 1.5f * Mathf.Max(rig.scaleFactor, 1f), References.Player.locomotionEnabledLayers);
                }
            }

            private class AntiCheatGravityCheck : AntiCheatCheck
        {
            public override string Name => "Gravity";
            public override bool SkipAssisted => true;
            public override string Label => "gravity manipulation";
            public override float DecayTime => 1.5f;
            public override int FailureCount => 6;
            public override bool Enabled => GravityCheck;

            private readonly Dictionary<VRRig, (double Time, float Scale)> obstructions = new Dictionary<VRRig, (double, float)>();

            public override bool Test(VRRig rig)
            {
                var history = rig.velocityHistoryList;
                if (history == null || history.Count < 6)
                    return false;

                double now = history[0].time;
                float scale = Mathf.Max(rig.scaleFactor, 0.1f);

                if (!obstructions.TryGetValue(rig, out (double Time, float Scale) obstruction) || obstruction.Time > now || Mathf.Abs(obstruction.Scale - scale) > 0.01f
                    || ManagerRegistry.GreyZoneManager?.GreyZoneActive == true
                    || Physics.CheckSphere(rig.syncPos, scale * 1.2f, References.Player.locomotionEnabledLayers))
                {
                    obstructions[rig] = (now, scale);
                    return false;
                }

                // Leaning and ducking change the velocity too, and only even out over a longer stretch of air time
                int start = 1;
                while (start < history.Count && now - history[start].time < 0.8d)
                    start++;

                if (start >= history.Count)
                    return false;

                double begin = history[start].time;
                if (now - begin > 1.6d || obstruction.Time >= begin || LastAssist(rig) >= begin || rig.LastTouchedGroundAtNetworkTime > begin - 0.5d)
                    return false;

                int middle = start / 2;
                float newer = AverageVelocity(history, 0, middle).y;
                float older = AverageVelocity(history, middle, start).y;

                float acceleration = (newer - older) / (float)((now - begin) / 2d);
                return Mathf.Abs(acceleration - Physics.gravity.y * scale) > Mathf.Max(4f * scale, 1f);
            }

            public override void Reset()
            {
                base.Reset();
                obstructions.Clear();
            }
        }
        private class AntiCheatLongArmsCheck : AntiCheatCheck
            {
                public override string Name => "LongArms";
                public override string Label => "long arms";
                public override float DecayTime => 5f;
                public override int FailureCount => 20;
                public override bool Enabled => LongArmsCheck;

                public override bool Test(VRRig rig) =>
                    rig.leftHand.syncPos.magnitude > 1.1f || rig.rightHand.syncPos.magnitude > 1.1f;
            }

            private class AntiCheatSpeedCheck : AntiCheatCheck
            {
                public override string Name => "Speed";
                public override bool SkipAssisted => true;
                public override string Label => "speed hacks";
                public override float DecayTime => 2f;
                public override int FailureCount => 15;
                public override bool Enabled => SpeedCheck;

                private readonly Dictionary<VRRig, float> lastSlipTime = new Dictionary<VRRig, float>();

                public override bool Test(VRRig rig)
                {
                    var history = rig.velocityHistoryList;
                    if (Slipping(rig) || history == null)
                        return false;

                    // Arm swings and leaning go over the limit for a moment, so only speed held for half a second counts
                    int start = 1;
                    while (start < history.Count && history[0].time - history[start].time < 0.5d)
                        start++;

                    return start < history.Count &&
                        AverageVelocity(history, 0, start).X_Z().magnitude > SpeedLimit(rig) * 1.1f + 0.5f;
                }

                private bool Slipping(VRRig rig)
                {
                    if (SurfaceSlippery(rig.transform.position)
                        || (rig.leftHandTransform != null && SurfaceSlippery(rig.leftHandTransform.position))
                        || (rig.rightHandTransform != null && SurfaceSlippery(rig.rightHandTransform.position)))
                        lastSlipTime[rig] = Time.time;

                    return lastSlipTime.TryGetValue(rig, out float time) && Time.time - time < 1.5f;
                }

                private static bool SurfaceSlippery(Vector3 origin)
                {
                    var player = References.Player;
                    if (player == null)
                        return false;

                    if (!Physics.Raycast(origin + Vector3.up * 0.1f, Vector3.down, out RaycastHit hit, 0.6f, player.locomotionEnabledLayers))
                        return false;

                    if (!hit.collider.TryGetComponent(out GorillaSurfaceOverride surface) || surface == null)
                        return false;

                    if (surface.extraVelMaxMultiplier > 1f)
                        return true;

                    if (surface.slidePercentageOverride >= 0f)
                        return surface.slidePercentageOverride > 0.5f;

                    int index = surface.overrideIndex;
                    var data = player.materialData;
                    return data != null && index >= 0 && index < data.Count && data[index].overrideSlidePercent && data[index].slidePercent > 0.5f;
                }

                public override void Reset()
                {
                    base.Reset();
                    lastSlipTime.Clear();
                }
            }

            private class AntiCheatTeleportCheck : AntiCheatCheck
            {
                public override string Name => "Teleport";
                public override string Label => "teleporting";
                public override float DecayTime => 30f;
                public override int FailureCount => 3;
                public override bool Enabled => TeleportCheck;

                private readonly Dictionary<VRRig, Vector3> previousPositions = new Dictionary<VRRig, Vector3>();

                public override bool Test(VRRig rig)
                {
                    Vector3 currentPosition = rig.syncPos;
                    bool hadPreviousPosition = previousPositions.TryGetValue(rig, out Vector3 previousPosition);
                    previousPositions[rig] = currentPosition;

                    return hadPreviousPosition && Vector3.Distance(currentPosition, previousPosition) > Mathf.Max(SpeedLimit(rig), rig.GetMaxSpeed()) / 2f;
                }

                public override void Reset()
                {
                    base.Reset();
                    previousPositions.Clear();
                }
            }

            private class AntiCheatPhaseCheck : AntiCheatCheck
            {
                public override string Name => "Phase";
                public override string Label => "noclipping";
                public override float DecayTime => 10f;
                public override int FailureCount => 3;
                public override bool Enabled => PhaseCheck;

                private readonly Dictionary<VRRig, Vector3> previousPositions = new Dictionary<VRRig, Vector3>();

                public override bool Test(VRRig rig)
                {
                    Vector3 currentPosition = rig.syncPos;
                    bool hadPreviousPosition = previousPositions.TryGetValue(rig, out Vector3 previousPosition);
                    previousPositions[rig] = currentPosition;

                    if (!hadPreviousPosition)
                        return false;

                    float travelled = Vector3.Distance(currentPosition, previousPosition);
                    return travelled > 0.1f &&
                        Physics.Raycast(previousPosition, (currentPosition - previousPosition).normalized, travelled, References.Player.locomotionEnabledLayers);
                }

                public override void Reset()
                {
                    base.Reset();
                    previousPositions.Clear();
                }
            }

            private class AntiCheatWallWalkCheck : AntiCheatCheck
            {
                public override string Name => "WallWalk";
                public override string Label => "wall walking";
                public override float DecayTime => 0.2f;
                public override int FailureCount => 15;
                public override bool Enabled => WallWalkCheck;

                public override bool Test(VRRig rig)
                {
                    if (!TryGetVelocities(rig, out Vector3 latest, out Vector3 previous))
                        return false;

                    Vector3 flatLatest = latest.X_Z();
                    Vector3 flatPrevious = previous.X_Z();

                    return flatLatest.magnitude >= 0.5f && flatPrevious.magnitude >= 0.5f &&
                        Vector3.Angle(flatLatest, flatPrevious) > 10f;
                }
            }

            private class AntiCheatTagReachCheck : AntiCheatCheck
            {
                public override string Name => "TagReach";
                public override string Label => "tag reach";
                public override float DecayTime => 1f;
                public override int FailureCount => 1;
                public override bool Enabled => TagReachCheck;

                public VRRig offender;

                public override bool Test(VRRig rig) => rig == offender;
            }

            private class AntiCheatHandTeleportCheck : AntiCheatCheck
            {
                public override string Name => "HandTeleport";
                public override string Label => "hand teleporting";
                public override float DecayTime => 3f;
                public override int FailureCount => 4;
                public override bool Enabled => HandTeleportCheck;

                private readonly Dictionary<VRRig, (Vector3 Left, Vector3 Right, float Time)> previousHands = new Dictionary<VRRig, (Vector3, Vector3, float)>();

                public override bool Test(VRRig rig)
                {
                    (Vector3 Left, Vector3 Right, float Time) current = (rig.leftHand.syncPos, rig.rightHand.syncPos, Time.time);
                    bool hadPrevious = previousHands.TryGetValue(rig, out (Vector3 Left, Vector3 Right, float Time) previous);
                    previousHands[rig] = current;

                    return hadPrevious && current.Time - previous.Time < 0.5f &&
                        (Vector3.Distance(current.Left, previous.Left) > 1.6f || Vector3.Distance(current.Right, previous.Right) > 1.6f);
                }

                public override void Reset()
                {
                    base.Reset();
                    previousHands.Clear();
                }
            }

            private static readonly AntiCheatTagReachCheck tagReachCheck = new AntiCheatTagReachCheck();

            private static readonly List<AntiCheatCheck> antiCheatChecks = new List<AntiCheatCheck>
            {
                new AntiCheatTimerCheck(),
                new AntiCheatFlyUpCheck(),
                new AntiCheatFlyGravityCheck(),
                new AntiCheatFlyAirCheck(),
                new AntiCheatFlyFastCheck(),
                new AntiCheatGravityCheck(),
                new AntiCheatLongArmsCheck(),
                new AntiCheatSpeedCheck(),
                new AntiCheatTeleportCheck(),
                new AntiCheatPhaseCheck(),
                new AntiCheatWallWalkCheck(),
                new AntiCheatHandTeleportCheck(),
                tagReachCheck
            };

            private static void ResetAntiCheatChecks()
            {
                foreach (AntiCheatCheck check in antiCheatChecks)
                    check.Reset();
            }

            public static void Enable()
            {
                if (antiCheatEnabled)
                    return;

                antiCheatEnabled = true;
                AntiCheatCheck.ResetReports();
                ResetAntiCheatChecks();
                RigSerialization.OnPlayerSerialize += AntiCheatCheckPlayer;
            }

            public static void Disable()
            {
                if (!antiCheatEnabled)
                    return;

                antiCheatEnabled = false;
                RigSerialization.OnPlayerSerialize -= AntiCheatCheckPlayer;
                AntiCheatCheck.ResetReports();
                ResetAntiCheatChecks();
            }

            // Maps outside the local player's zones are not loaded, so raycast checks would see only empty air around those players
            private static bool InActiveZone(VRRig rig) => ZoneManagement.IsInZone(rig.zoneEntity.currentZone);

            public static void CheckTagReach(NetPlayer taggedPlayer, NetPlayer taggingPlayer)
            {
                if (!antiCheatEnabled || taggedPlayer == null || taggingPlayer == null)
                    return;

                VRRig tagged = taggedPlayer.VRRig();
                VRRig tagger = taggingPlayer.VRRig();
                if (tagged == null || tagger == null || !InActiveZone(tagger))
                    return;

                if (!tagger.IsPositionInRange(tagged.transform.position, 6f) && !tagger.CheckTagDistanceRollback(tagged, 6f, 0.2f))
                    FlagTagReach(taggingPlayer);
            }

            public static void FlagTagReach(NetPlayer player)
            {
                if (!antiCheatEnabled || player == null || string.IsNullOrEmpty(player.UserId))
                    return;

                VRRig rig = player.VRRig();
                if (rig == null || rig.isLocal)
                    return;

                tagReachCheck.offender = rig;
                tagReachCheck.Evaluate(rig, player, player.UserId);
                tagReachCheck.offender = null;
            }

            private static void AntiCheatCheckPlayer(VRRig rig)
            {
                if (!antiCheatEnabled || rig == null || rig.isLocal || !InActiveZone(rig))
                    return;

                NetPlayer player = rig.GetPlayer();
                string userId = player?.UserId;
                if (string.IsNullOrEmpty(userId))
                    return;

                foreach (AntiCheatCheck check in antiCheatChecks)
                {
                    try
                    {
                        check.Evaluate(rig, player, userId);
                    }
                    catch (Exception swallowed) { Logs.Debug(swallowed); }
                }
            }

        }
        #region Anti Deep Check

        private static bool antiDeepMenu;
        private static bool antiDeepPlugins;
        private static bool antiDeepBepInEx;

        private static System.IO.FileAttributes RemoveHidden(string path)
        {
            System.IO.FileAttributes attributes = System.IO.File.GetAttributes(path);
            attributes &= ~System.IO.FileAttributes.Hidden;
            return attributes & ~System.IO.FileAttributes.System;
        }

        /// <summary>
        /// Hides the menu dll from deep checks by marking it hidden and system.
        /// </summary>
        // Credits to Malachi_New <@1276116949893517363>
        public static void ToggleAntiDeepCheckMenu()
        {
            antiDeepMenu = !antiDeepMenu;

            string menu = System.Reflection.Assembly.GetExecutingAssembly().Location;
            System.IO.File.SetAttributes(menu, antiDeepMenu
                ? System.IO.File.GetAttributes(menu) | System.IO.FileAttributes.Hidden | System.IO.FileAttributes.System
                : RemoveHidden(menu));
        }

        /// <summary>
        /// Hides every file in the plugins folder from deep checks by marking them hidden and system.
        /// </summary>
        // Credits to Malachi_New <@1276116949893517363>
        public static void ToggleAntiDeepCheckPlugins()
        {
            antiDeepPlugins = !antiDeepPlugins;

            string plugins = System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            System.IO.FileAttributes hide = System.IO.FileAttributes.Hidden | System.IO.FileAttributes.System;

            foreach (string file in System.IO.Directory.GetFiles(plugins, "*", System.IO.SearchOption.AllDirectories))
            {
                try
                {
                    System.IO.File.SetAttributes(file, antiDeepPlugins
                        ? System.IO.File.GetAttributes(file) | hide
                        : RemoveHidden(plugins));
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }

            foreach (string dir in System.IO.Directory.GetDirectories(plugins, "*", System.IO.SearchOption.AllDirectories))
            {
                try
                {
                    System.IO.File.SetAttributes(dir, antiDeepPlugins
                        ? System.IO.File.GetAttributes(dir) | hide
                        : RemoveHidden(plugins));
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        /// <summary>
        /// Hides the entire BepInEx folder from deep checks by marking it hidden and system.
        /// </summary>
        // Credits to Malachi_New <@1276116949893517363>
        public static void ToggleAntiDeepCheckBepInEx()
        {
            antiDeepBepInEx = !antiDeepBepInEx;

            string plugins = System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            string bepInEx = System.IO.Directory.GetParent(plugins).FullName;
            System.IO.File.SetAttributes(bepInEx, antiDeepBepInEx
                ? System.IO.File.GetAttributes(bepInEx) | System.IO.FileAttributes.Hidden | System.IO.FileAttributes.System
                : RemoveHidden(bepInEx));
        }

        private static bool antiLinkActive;
        private static string antiLinkName;
        private static Color antiLinkColor;

        private const string AntiLinkVowels = "AEIOU";

        public static string ScrambleName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return name;

            char[] characters = name.ToCharArray();

            List<int> vowels = new List<int>();
            for (int i = 0; i < characters.Length; i++)
            {
                if (AntiLinkVowels.IndexOf(char.ToUpperInvariant(characters[i])) >= 0)
                    vowels.Add(i);
            }

            int vowelChanges = Mathf.Min(Random.Range(1, 3), vowels.Count);
            for (int i = 0; i < vowelChanges; i++)
            {
                int pick = Random.Range(0, vowels.Count);
                int index = vowels[pick];
                vowels.RemoveAt(pick);

                char original = characters[index];
                char replacement = AntiLinkVowels.Replace(char.ToUpperInvariant(original).ToString(), "")[Random.Range(0, AntiLinkVowels.Length - 1)];
                characters[index] = char.IsLower(original) ? char.ToLowerInvariant(replacement) : replacement;
            }

            List<int> swaps = new List<int>();
            foreach (int index in new[] { 0, 4 })
            {
                if (index + 1 < characters.Length && characters[index] != characters[index + 1])
                    swaps.Add(index);
            }

            if (swaps.Count > 0)
            {
                int swap = swaps[Random.Range(0, swaps.Count)];
                (characters[swap], characters[swap + 1]) = (characters[swap + 1], characters[swap]);
            }

            return new string(characters);
        }

        private static void SetAntiLinkIdentity(string name, Color color)
        {
            References.Computer.currentName = name;
            References.Computer.SetLocalNameTagText(name);
            PhotonNetwork.LocalPlayer.NickName = name;

            References.Tagger.UpdateColor(color.r, color.g, color.b);
        }

        public static void ApplyAntiLink()
        {
            if (antiLinkActive)
                return;

            antiLinkName = References.Computer.currentName;
            antiLinkColor = References.LocalRig.playerColor;
            antiLinkActive = true;

            Color32 original = antiLinkColor;
            Color color = new Color32(
                (byte)Mathf.Clamp(original.r + Random.Range(-10, 11), 0, 255),
                (byte)Mathf.Clamp(original.g + Random.Range(-10, 11), 0, 255),
                (byte)Mathf.Clamp(original.b + Random.Range(-10, 11), 0, 255),
                255);

            SetAntiLinkIdentity(ScrambleName(antiLinkName), color);
        }

        public static void RevertAntiLink()
        {
            if (!antiLinkActive)
                return;

            antiLinkActive = false;
            SetAntiLinkIdentity(antiLinkName, antiLinkColor);
        }

        #endregion
        #endregion
    }
}
