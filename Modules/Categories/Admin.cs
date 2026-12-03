/*
 * ii's Stupid Menu  Modules/Categories/Admin.cs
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
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Modules.Classes;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static iiMenu.Core.Security;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Extensions.Players;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Modules.Categories.Experimental;
using static iiMenu.Modules.Classes.GunLibrary;
using Console = iiMenu.Backend.Console;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Categories
{
    public static class Admin
    {
        #region Settings
        public static float FindUserTime;

        private static float adminEventDelay;

        private static float jumpscareDelay;

        private static readonly Dictionary<VRRig, Coroutine> freezePool = new Dictionary<VRRig, Coroutine>();

        private static bool lastInRoom2;
        private static int lastPlayerCount2 = -1;

        private static float stdell;
        private static VRRig thestrangled;
        private static VRRig thestrangledleft;

        private static float lastnetscale = 1f;
        private static float scalenetdel;
        private static int lastplayercount;




        private static float thingdeb;

        private static bool lastLasering;
        private static float laserKickDelay;

        private static float beamDelay;

        #endregion

        #region Methods
        public static void AdminKickGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                adminEventDelay = Time.time + 0.1f;
                Console.ExecuteCommand("kick", ReceiverGroup.All, GetPlayerFromVRRig(gunTarget).UserId);
            }, new GunLibrary.GunSettings { when = () => Time.time > adminEventDelay });
        }
        public static void AdminKickAll()
        {
            // ReceiverGroup.All and Others both reach the sender's own client too, so name everyone else.
            int[] others = PhotonNetwork.PlayerListOthers.Select(p => p.ActorNumber).ToArray();
            if (others.Length > 0)
                Console.ExecuteCommand("kickall", others);
        }

        private static readonly Dictionary<VRRig, GameObject> menuUserTags = new Dictionary<VRRig, GameObject>();
        private static float nextUserRequest;
        private static int lastUserPlayerCount = -1;

        private static float beaconUntil;

        // Asks Console who in the room uses the menu. When the answer comes back, each of them gets the old red beam,
        // a notification and a tap, like the original Get Menu Users.
        public static void GetMenuUsers()
        {
            beaconUntil = Time.time + 8f;
            ConsoleU.Loader.RequestUsers();
        }

        public static void OnMenuUsersChanged()
        {
            if (Time.time > beaconUntil)
                return;

            beaconUntil = 0f;
            string modName = ConsoleU.Loader.GetTenantName();
            Dictionary<string, string> users = ConsoleU.Loader.GetUsers();
            int found = 0;

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig == null || rig.isLocal || rig.Creator == null || rig.Creator.UserId == null || !users.ContainsKey(rig.Creator.UserId))
                    continue;

                found++;
                MenuUserBeacon(rig, modName);
            }

            if (found == 0)
                Notifications.SendFormat("purple", "ADMIN", "Nobody else in this room is using " + (string.IsNullOrEmpty(modName) ? "the menu" : modName) + ".", 3000);
        }
        public static bool HideStumpThankYou;
        private static bool showStumpUsers;
        private static float nextStumpUserRefresh;
        private static TextMeshPro conductBoard;

        public static void ConsoleOnConduct() => showStumpUsers = true;
        public static void DisableConsoleOnConduct() => showStumpUsers = false;
        private static string conductStatusSource;
        private static string conductStatus = "<color=red>Loading...</color>";

        private static void UpdateStumpText()
        {
            if (!showStumpUsers && HideStumpThankYou)
            {
                if (conductBoard != null) conductBoard.gameObject.SetActive(false);
                return;
            }
            if (conductBoard == null)
            {
                GameObject textObject = new GameObject("Floating Menu Status");
                textObject.transform.SetPositionAndRotation(new Vector3(-66.73882f, 12.23802f, -82.57173f), new Quaternion(0.004942146f, 0.7706961f, 0.005957781f, -0.6371559f));
                conductBoard = textObject.AddComponent<TextMeshPro>();
                conductBoard.font = activeFont;
                conductBoard.fontSize = 1.75f;
                conductBoard.alignment = TMPro.TextAlignmentOptions.Center;
                conductBoard.richText = true;
                conductBoard.color = Color.white;
                conductBoard.rectTransform.sizeDelta = new Vector2(3.5f, 1.2f);
                conductBoard.overflowMode = TMPro.TextOverflowModes.Overflow;

            }

            conductBoard.gameObject.SetActive(true);

            if (activeFont != null && conductBoard.font != activeFont)
                conductBoard.font = activeFont;

            bool followMenuTheme = Manager.GetIndex("Follow Menu Theme").enabled;

            Color stumpTextColor = followMenuTheme
                ? backgroundColor.GetCurrentColor()
                : textColors[0].GetCurrentColor();

            if (Visual.TransparentVisuals)
                stumpTextColor.a = Visual.visualAlpha;

            conductBoard.color = stumpTextColor;
            conductBoard.fontStyle = activeFontStyle;

            iiMenu.Frontend.Core.FollowMenuSettings(conductBoard);
            if (showStumpUsers)
            {
                if (PhotonNetwork.InRoom && ConsoleU.Loader.IsLocalAdmin && Time.unscaledTime >= nextStumpUserRefresh)
                {
                    nextStumpUserRefresh = Time.unscaledTime + 5f;
                    ConsoleU.Loader.RequestUsers();
                }
                static string Label(string value) => (value ?? "").Replace("<", "‹").Replace(">", "›");
                var text = new System.Text.StringBuilder("<b>Menu Users</b>\n\n");
                int listedUsers = 1;
                text.Append(Label(PhotonNetwork.LocalPlayer?.NickName)).Append(" - ").AppendLine(Label(PluginInfo.Name));
                if (PhotonNetwork.InRoom)
                {
                    var users = ConsoleU.Loader.GetUsers();
                    string menu = ConsoleU.Loader.GetTenantName();
                    if (string.IsNullOrEmpty(menu)) menu = PluginInfo.Name;
                    foreach (var player in PhotonNetwork.PlayerList)
                        if (!player.IsLocal && !string.IsNullOrEmpty(player.UserId) && users.ContainsKey(player.UserId))
                        {
                            text.Append(Label(player.NickName)).Append(" - ").AppendLine(Label(menu));
                            listedUsers++;
                        }
                }
                text.Append("\nListed menu users: ").Append(listedUsers);
                string result = text.ToString();
                if (conductBoard.text != result) conductBoard.text = result;
                return;
            }

            string source = CustomBoards.motdTemplate ?? "";
            if (source != conductStatusSource)
            {
                conductStatusSource = source;

                string plain = System.Text.RegularExpressions.Regex.Replace(source, "<[^>]*>", "");

                var match = System.Text.RegularExpressions.Regex.Match(
                    plain,
                    @"Current menu status:\s*([^\r\n]+)",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase
                );

                string status = match.Success
                    ? match.Groups[1].Value.Split(new[] { " - " }, StringSplitOptions.None)[0].Trim()
                    : "Unavailable";

                string statusColor;

                if (status.IndexOf("Not Functional", StringComparison.OrdinalIgnoreCase) >= 0
                    || status.IndexOf("Broke", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    statusColor = "red";
                }
                else if (status.IndexOf("Functional", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    statusColor = "green";
                }
                else
                {
                    statusColor = "yellow";
                }

                status = status.Replace("<", "‹").Replace(">", "›");

                conductStatus = $"<color={statusColor}>{status}</color>";
            }

            string thankYouText = $"Thanks for using {(doCustomName ? Frontend.Core.FormatMenuName(customMenuName) : menuName)}!\n\nMenu status: " + conductStatus
                + "\nMenu users online: " + iiMenu.Backend.ServerData.onlineUsers;

            if (conductBoard.text != thankYouText)
                conductBoard.text = thankYouText;
        }

        [AddOnStart]
        public class ConductTextFacingCamera : MonoBehaviour
        {
            private void LateUpdate()
            {
                UpdateStumpText();

                if (conductBoard == null || !conductBoard.gameObject.activeSelf)
                    return;

                Camera camera = References.MainCamera;
                if (camera == null)
                    return;

                Vector3 direction = conductBoard.transform.position - camera.transform.position;

                direction.y = 0f;

                if (direction.sqrMagnitude > 0.0001f)
                {
                    conductBoard.transform.rotation = Quaternion.LookRotation(
                        direction.normalized,
                        Vector3.up);
                }
            }
        }
                    
            public static void DestroyStumpText()
        {
            if (conductBoard != null)
            {
                conductBoard.gameObject.SetActive(false);
                Object.Destroy(conductBoard.gameObject);
            }
            conductBoard = null;
            conductStatusSource = null;
        }
        private static void MenuUserBeacon(VRRig rig, string modName)
        {
            Notifications.SendFormat("purple", "ADMIN", rig.Creator.NickName + " is using " + (string.IsNullOrEmpty(modName) ? "the menu" : modName) + ".", 3000);
            References.LocalRig.PlayHandTapLocal(29, false, 99999f);
            References.LocalRig.PlayHandTapLocal(29, true, 99999f);

            GameObject line = new GameObject("Line");
            LineRenderer liner = line.AddComponent<LineRenderer>();
            liner.startColor = Color.red; liner.endColor = Color.red; liner.startWidth = 0.25f; liner.endWidth = 0.25f; liner.positionCount = 2; liner.useWorldSpace = true;
            liner.SetPosition(0, rig.transform.position + new Vector3(0f, 9999f, 0f));
            liner.SetPosition(1, rig.transform.position - new Vector3(0f, 9999f, 0f));
            liner.material.shader = GameObj.FindShader("GUI/Text Shader");
            Object.Destroy(line, 3f);
        }

        public static void AutoGetMenuUsersOnJoin() =>
            ConsoleU.Loader.RequestUsers();

        private static Dictionary<string, string> RefreshMenuUsers()
        {
            int count = PhotonNetwork.InRoom ? PhotonNetwork.PlayerList.Length : -1;
            if (count != lastUserPlayerCount || Time.time > nextUserRequest)
            {
                lastUserPlayerCount = count;
                nextUserRequest = Time.time + 10f;
                if (count > 0)
                    ConsoleU.Loader.RequestUsers();
            }

            return ConsoleU.Loader.GetUsers();
        }

        public static void MenuUserTracers()
        {
            Dictionary<string, string> users = RefreshMenuUsers();

            if (Visual.DoPerformanceCheck())
                return;

            bool followMenuTheme = Manager.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = Visual.TransparentVisuals;
            float lineWidth = Visual.tracerWidth * (scaleWithPlayer ? References.Player.scale : 1f);
            Color menuColor = backgroundColor.GetCurrentColor();

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig == null || rig.isLocal || rig.Creator == null || rig.Creator.UserId == null || !users.TryGetValue(rig.Creator.UserId, out string role))
                    continue;

                Color lineColor = role == "staff" ? Color.red : role == "admin" ? new Color(1f, 0.5f, 0f) : rig.playerColor;

                if (followMenuTheme)
                    lineColor = menuColor;

                if (transparentTheme)
                    lineColor.a = Visual.visualAlpha;

                LineRenderer line = Visual.GetLineRender();
                line.startColor = lineColor;
                line.endColor = lineColor;
                line.startWidth = lineWidth;
                line.endWidth = lineWidth;
                line.SetPosition(0, References.RightHand.position);
                line.SetPosition(1, rig.transform.position);
            }
        }

        public static void MenuUserNameTags()
        {
            Dictionary<string, string> users = RefreshMenuUsers();
            Dictionary<string, string> userMods = ConsoleU.Loader.GetUserMods();

            foreach (KeyValuePair<VRRig, GameObject> tag in menuUserTags.ToList())
            {
                if (tag.Key == null || !Players.ActiveRigs.Contains(tag.Key) || tag.Key.Creator == null || !users.ContainsKey(tag.Key.Creator.UserId ?? ""))
                {
                    Object.Destroy(tag.Value);
                    menuUserTags.Remove(tag.Key);
                }
            }

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig == null || rig.isLocal || rig.Creator == null || rig.Creator.UserId == null || !users.TryGetValue(rig.Creator.UserId, out string role))
                    continue;

                if (!menuUserTags.TryGetValue(rig, out GameObject tag))
                {
                    tag = new GameObject("iiMenu_MenuUserTag");
                    TextMeshPro text = tag.AddComponent<TextMeshPro>();
                    text.alignment = TMPro.TextAlignmentOptions.Center;
                    text.fontSize = 4.8f;
                    menuUserTags[rig] = tag;
                }

                TextMeshPro tmp = tag.GetComponent<TextMeshPro>();
                tmp.text = userMods != null && userMods.TryGetValue(rig.Creator.UserId, out string theirMod) && !string.IsNullOrEmpty(theirMod) ? theirMod : "Menu User";
                if (role == "staff" || role == "admin")
                    tmp.text += "\n<size=60%>" + (role == "staff" ? "Console Staff" : "Console Admin") + "</size>";
                tmp.color = rig.playerColor;
                tmp.fontStyle = activeFontStyle;
                tmp.font = activeFont;

                if (Visual.nameTagChams)
                    tmp.Chams();

                tag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * rig.scaleFactor;
                tag.transform.position = Visual.GetNameTagPosition(rig);
                tag.transform.LookAt(References.MainCamera.transform.position);
                tag.transform.Rotate(0f, 180f, 0f);
            }
        }

        //credits @.kingofcode1 (1519954787775549480)

        public static void DisableMenuUserNameTags()
        {
            foreach (GameObject tag in menuUserTags.Values)
                Object.Destroy(tag);

            menuUserTags.Clear();
            lastUserPlayerCount = -1;
        }

        public static void AdminCrashGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                adminEventDelay = Time.time + 0.1f;
                Console.ExecuteCommand("crash", GetPlayerFromVRRig(gunTarget).ActorNumber);
            }, new GunLibrary.GunSettings { when = () => Time.time > adminEventDelay });
        }

        public static void AdminCrashAll() =>
            Console.ExecuteCommand("crash", ReceiverGroup.Others);

        public static void AdminLagSpikeGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                adminEventDelay = Time.time + 0.5f;
                Console.ExecuteCommand("sleep", GetPlayerFromVRRig(gunTarget).ActorNumber, 1000);
            }, new GunLibrary.GunSettings { when = () => Time.time > adminEventDelay });
        }

        public static void AdminLagGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > adminEventDelay)
                    {
                        adminEventDelay = Time.time + 0.1f;
                        Console.ExecuteCommand("sleep", lockTarget.GetPlayer().ActorNumber, 50);
                        RPCProtection();
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    gunLocked = false;
                }
            });
        }

        public static void AdminLagSpikeAll() =>
            Console.ExecuteCommand("sleep", ReceiverGroup.Others, 1000);

        public static void AdminLagAll()
        {
            if (Time.time > adminEventDelay)
            {
                adminEventDelay = Time.time + 0.1f;
                Console.ExecuteCommand("sleep", ReceiverGroup.Others, 50);
                RPCProtection();
            }
        }

        public static void AdminGiveFlyGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > adminEventDelay)
                    {
                        if (lockTarget.rightThumb.calcT > 0.5f)
                        {
                            adminEventDelay = Time.time + 0.1f;
                            Console.ExecuteCommand("vel", lockTarget.GetPlayer().ActorNumber, lockTarget.headMesh.transform.forward * Movement._flySpeed);
                            RPCProtection();
                        }
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    gunLocked = false;
                }
            });
        }
        public static void AdminGiveTriggerFlyGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > adminEventDelay)
                    {
                        if (lockTarget.rightIndex.calcT > 0.5f)
                        {
                            adminEventDelay = Time.time + 0.1f;
                            Console.ExecuteCommand("vel", lockTarget.GetPlayer().ActorNumber, lockTarget.headMesh.transform.forward * Movement._flySpeed);
                            RPCProtection();
                        }
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    gunLocked = false;
                }
            });
        }
        public static void AdminGiveSpeedGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > adminEventDelay)
                    {
                        adminEventDelay = Time.time + 0.2f;
                        Console.ExecuteCommand("vel", lockTarget.GetPlayer().ActorNumber, (lockTarget.bodyTransform.position - speedLastVel) * 6f);
                        speedLastVel = lockTarget.bodyTransform.position;
                        RPCProtection();
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        speedLastVel = gunTarget.bodyTransform.position;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    gunLocked = false;
                }
            });
        }

        public static void AdminGiveLowGravity()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    if (Time.time > adminEventDelay)
                    {
                        adminEventDelay = Time.time + 0.2f;
                        Console.ExecuteCommand("vel", lockTarget.GetPlayer().ActorNumber, (lockTarget.bodyTransform.position - speedLastVel) * 5f + Vector3.up * 0.5f);
                        speedLastVel = lockTarget.bodyTransform.position;
                        RPCProtection();
                    }
                }
                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        speedLastVel = gunTarget.bodyTransform.position;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    gunLocked = false;
                }
            });
        }

        public static void AdminVibrateGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                adminEventDelay = Time.time + 0.2f;
                Console.ExecuteCommand("vibrate", GetPlayerFromVRRig(gunTarget).ActorNumber, 3, 1f);
            }, new GunLibrary.GunSettings { when = () => Time.time > adminEventDelay });
        }

        public static void AdminVibrateAll() =>
            Console.ExecuteCommand("vibrate", ReceiverGroup.Others, 3, 1f);

        public static void AdminBMuteGun(bool mute)
        {
            GunLibrary.Target(gunTarget =>
            {
                adminEventDelay = Time.time + 0.5f;
                Console.ExecuteCommand(mute ? "mute" : "unmute", ReceiverGroup.All, GetPlayerFromVRRig(gunTarget).UserId);
            }, new GunLibrary.GunSettings { when = () => Time.time > adminEventDelay });
        }

        public static void AdminBlockGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                adminEventDelay = Time.time + 5f;
                Console.ExecuteCommand("block", GetPlayerFromVRRig(gunTarget).ActorNumber, 300L);
            }, new GunLibrary.GunSettings { when = () => Time.time > adminEventDelay });
        }

        public static void AdminABlockGun(bool Silent)
        {
            GunLibrary.Target(gunTarget =>
            {
                adminEventDelay = Time.time + 5f;
                Console.ExecuteCommand("notify", ReceiverGroup.All, GetPlayerFromVRRig(gunTarget).NickName + " has been blocked" + (Silent ? "" : " by " + "an admin") + ".");
                Console.ExecuteCommand("block", GetPlayerFromVRRig(gunTarget).ActorNumber, 300L);
                RPCProtection();
            }, new GunLibrary.GunSettings { when = () => Time.time > adminEventDelay });
        }

        public static void AdminBMuteAll(bool mute) =>
            Console.ExecuteCommand(mute ? "muteall" : "unmuteall", ReceiverGroup.All);

        public static void AdminButtonPressGun(string key)
        {
            GunLibrary.Target(gunTarget =>
            {
                adminEventDelay = Time.time + 0.8f;
                Console.ExecuteCommand("controller", GetPlayerFromVRRig(gunTarget).ActorNumber, key, 1f, 1f);
                RPCProtection();
            }, new GunLibrary.GunSettings { when = () => Time.time > adminEventDelay });
        }

        public static void FlipMenuGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                adminEventDelay = Time.time + 0.1f;
                Console.ExecuteCommand("toggle", GetPlayerFromVRRig(gunTarget).ActorNumber, "Right Hand");
            }, new GunLibrary.GunSettings { when = () => Time.time > adminEventDelay });
        }

        public static void AdminEnableGun(bool enable, string mod)
        {
            GunLibrary.Target(gunTarget =>
            {
                adminEventDelay = Time.time + 0.1f;
                Console.ExecuteCommand("forceenable", GetPlayerFromVRRig(gunTarget).ActorNumber, mod, enable);
            }, new GunLibrary.GunSettings { when = () => Time.time > adminEventDelay });
        }
        public static void AdminJumpscareGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                jumpscareDelay = Time.time + 0.2f;
                Console.ExecuteCommand("toggle", GetPlayerFromVRRig(gunTarget).ActorNumber, "Jumpscare");
            }, new GunLibrary.GunSettings { when = () => Time.time > jumpscareDelay });
        }

        public static void AdminJumpscareAll() =>
            Console.ExecuteCommand("toggle", ReceiverGroup.Others, "Jumpscare");
        public static void AdminMute()
        {
            if (leftTrigger > 0.5f && !muted)
            {
                Console.ExecuteCommand("forceenable", ReceiverGroup.Others, "Mute Microphone", true);
                muted = true;
            }
            else if (leftTrigger < 0.5f && muted)
            {
                Console.ExecuteCommand("forceenable", ReceiverGroup.Others, "Mute Microphone", false);
                muted = false;
            }
        }

        public static void AdminFreezeGun(bool freeze)
        {
            GunLibrary.Target(gunTarget =>
            {
                adminEventDelay = Time.time + 0.1f;
                switch (freeze)
                {
                    case true when !freezePool.ContainsKey(gunTarget):
                        freezePool.Add(gunTarget, Coroutines.instance.StartCoroutine(FreezeCoroutine(gunTarget)));
                        break;
                    case false when freezePool.ContainsKey(gunTarget):
                        Coroutines.instance.StopCoroutine(freezePool[gunTarget]);
                        Console.ExecuteCommand("forceenable", GetPlayerFromVRRig(gunTarget).ActorNumber, "Zero Gravity", false);
                        freezePool.Remove(gunTarget);
                        break;
                }
            }, new GunLibrary.GunSettings { when = () => Time.time > adminEventDelay });
        }

        public static void AdminTeleportGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                adminEventDelay = Time.time + 0.1f;
                Console.ExecuteCommand("tp", ReceiverGroup.Others, NewPointer.transform.position);
            }, new GunLibrary.GunSettings { when = () => Time.time > adminEventDelay });
        }

        public static void AdminFlingGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                adminEventDelay = Time.time + 0.1f;
                Console.ExecuteCommand("vel", GetPlayerFromVRRig(gunTarget).ActorNumber, new Vector3(0f, 50f, 0f));
            }, new GunLibrary.GunSettings { when = () => Time.time > adminEventDelay });
        }

        public static void AdminLockdownGun(bool enable)
        {
            GunLibrary.Target(gunTarget =>
            {
                adminEventDelay = Time.time + 0.1f;
                Console.ExecuteCommand("togglemenu", GetPlayerFromVRRig(gunTarget).ActorNumber, enable);
            }, new GunLibrary.GunSettings { when = () => Time.time > adminEventDelay });
        }

        public static void AdminLockdownAll(bool enable)
        {
            if (Networking.InRoom && (!lastInRoom2 || PhotonNetwork.PlayerList.Length != lastPlayerCount2))
                Console.ExecuteCommand("togglemenu", ReceiverGroup.Others, enable);

            lastInRoom2 = Networking.InRoom;
            lastPlayerCount2 = PhotonNetwork.PlayerList.Length;
            if (!Networking.InRoom)
                lastPlayerCount2 = -1;
        }

        public static void AdminStrangle()
        {
            if (leftGrab)
            {
                if (thestrangledleft == null)
                {
                    foreach (var rig in Players.ActiveRigs.Where(rig => !rig.isLocal).Where(rig => Vector3.Distance(rig.headMesh.transform.position, References.LeftHand.position) < 0.2f))
                    {
                        thestrangledleft = rig;
                        if (Networking.InRoom)
                            References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.All, 89, true, 999999f);
                        else
                            References.LocalRig.PlayHandTapLocal(89, true, 999999f);
                    }
                }
                else
                {
                    if (Time.time > stdell)
                    {
                        stdell = Time.time + 0.05f;
                        Console.ExecuteCommand("tp", GetPlayerFromVRRig(thestrangledleft).ActorNumber, References.LeftHand.position);
                    }
                }
            }
            else
            {
                if (thestrangledleft != null)
                {
                    try
                    {
                        Console.ExecuteCommand("tp", GetPlayerFromVRRig(thestrangledleft).ActorNumber, References.LeftHand.position);
                        Console.ExecuteCommand("vel", GetPlayerFromVRRig(thestrangledleft).ActorNumber, References.Player.LeftHand.velocityTracker.GetAverageVelocity(true, 0));
                    }
                    catch (Exception swallowed) { Logs.Debug(swallowed); }
                    thestrangledleft = null;
                    if (Networking.InRoom)
                        References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.All, 89, true, 999999f);
                    else
                        References.LocalRig.PlayHandTapLocal(89, true, 999999f);
                }
            }

            if (rightGrab)
            {
                if (thestrangled == null)
                {
                    foreach (var rig in Players.ActiveRigs.Where(rig => !rig.isLocal).Where(rig => Vector3.Distance(rig.headMesh.transform.position, References.RightHand.position) < 0.2f))
                    {
                        thestrangled = rig;
                        if (Networking.InRoom)
                            References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.All, 89, false, 999999f);
                        else
                            References.LocalRig.PlayHandTapLocal(89, false, 999999f);
                    }
                }
                else
                {
                    if (Time.time > adminEventDelay)
                    {
                        adminEventDelay = Time.time + 0.05f;
                        Console.ExecuteCommand("tp", GetPlayerFromVRRig(thestrangled).ActorNumber, References.RightHand.position);
                    }
                }
            }
            else
            {
                if (thestrangled != null)
                {
                    try
                    {
                        Console.ExecuteCommand("tp", GetPlayerFromVRRig(thestrangled).ActorNumber, References.RightHand.position);
                        Console.ExecuteCommand("vel", GetPlayerFromVRRig(thestrangled).ActorNumber, References.Player.RightHand.velocityTracker.GetAverageVelocity(true, 0));
                    }
                    catch (Exception swallowed) { Logs.Debug(swallowed); }
                    thestrangled = null;
                    if (Networking.InRoom)
                        References.MyRigView?.SendRPC("RPC_PlayHandTap", RpcTarget.All, 89, false, 999999f);
                    else
                        References.LocalRig.PlayHandTapLocal(89, false, 999999f);
                }
            }
        }

        public static void AdminNetworkScale()
        {
            if (Time.time > scalenetdel && (!Mathf.Approximately(lastnetscale, References.LocalRig.scaleFactor) || PhotonNetwork.PlayerList.Length != lastplayercount))
            {
                Console.ExecuteCommand("scale", ReceiverGroup.All, References.LocalRig.scaleFactor);
                scalenetdel = Time.time + 0.05f;
                lastnetscale = References.LocalRig.scaleFactor;
                lastplayercount = PhotonNetwork.PlayerList.Length;
            }
        }

        public static void UnAdminNetworkScale() =>
            Console.ExecuteCommand("scale", ReceiverGroup.All, 1f);

        public static void LightningGun()
        {
            GunLibrary.Point(NewPointer =>
            {
                adminEventDelay = Time.time + 0.1f;
                Console.ExecuteCommand("strike", ReceiverGroup.All, NewPointer.transform.position);
            }, new GunLibrary.GunSettings { when = () => Time.time > adminEventDelay });
        }

        public static void LightningAura()
        {
            if (Time.time > adminEventDelay)
            {
                adminEventDelay = Time.time + 0.05f;
                Console.ExecuteCommand("strike", ReceiverGroup.All, References.HeadCollider.transform.position + new Vector3(MathF.Cos((float)Time.frameCount / 30), 1f, MathF.Sin((float)Time.frameCount / 30)));
            }
        }

        public static void LightningRain()
        {
            if (Time.time > adminEventDelay)
            {
                adminEventDelay = Time.time + 0.1f;
                if (!Physics.Raycast(References.HeadCollider.transform.position + new Vector3(Random.Range(-10f, 10f), 10f, Random.Range(-10f, 10f)), Vector3.down, out var Ray, 512f, NoInvisLayerMask()) || Ray.collider == null)
                    return;

                VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                if (gunTarget && !gunTarget.IsLocal())
                {
                    adminEventDelay = Time.time + 0.1f;
                    Console.ExecuteCommand("kick", ReceiverGroup.All, GetPlayerFromVRRig(gunTarget).UserId);
                }
                else
                    Console.ExecuteCommand("strike", ReceiverGroup.All, Ray.point);
            }
        }
        public static void EnableNoAdminIndicator()
        {
            Console.ExecuteCommand("nocone", ReceiverGroup.All, true);
            lastplayercount = -1;
        }

        public static void NoAdminIndicator()
        {
            if (!Networking.InRoom)
                lastplayercount = -1;

            if (PhotonNetwork.PlayerList.Length != lastplayercount && Networking.InRoom)
            {
                Console.ExecuteCommand("nocone", ReceiverGroup.All, true);
                lastplayercount = PhotonNetwork.PlayerList.Length;
            }
        }

        public static void AdminIndicatorBack() =>
            Console.ExecuteCommand("nocone", ReceiverGroup.All, false);

        public static void AdminPunchMod()
        {
            if (Time.time > thingdeb)
            {
                foreach (VRRig rig in Players.ActiveRigs)
                {
                    bool leftHand = Vector3.Distance(References.LeftHand.position, rig.headMesh.transform.position) < 0.25f;
                    bool rightHand = Vector3.Distance(References.RightHand.position, rig.headMesh.transform.position) < 0.25f;

                    if (!rig.isLocal && (leftHand || rightHand))
                    {
                        Vector3 vel = rightHand ? References.Player.RightHand.velocityTracker.GetAverageVelocity(true, 0) : References.Player.LeftHand.velocityTracker.GetAverageVelocity(true, 0);

                        Console.ExecuteCommand("vel", rig.GetPlayer().ActorNumber, vel);
                        thingdeb = Time.time + 0.1f;
                    }
                }
            }
        }

        public static void JoinGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                adminEventDelay = Time.time + 0.1f;
                Console.ExecuteCommand("join", GetPlayerFromVRRig(gunTarget).ActorNumber, targetRoom.ToUpper());
            }, new GunLibrary.GunSettings { when = () => Time.time > adminEventDelay });
        }

        public static void JoinAll() =>
            PromptText("What room would you like the users to join?", () => Console.ExecuteCommand("join", ReceiverGroup.Others, keyboardInput.ToUpper()), null, "Done", "Cancel");
        public static void GetTargetNotification()
        {
            PromptText("What notification would you like to send?", () =>
            {
                targetNotification = keyboardInput;
                Manager.GetIndex("NotifLabel").displayName = "Notif: " + keyboardInput;
            }, null, "Done", "Cancel");
        }

        public static void NotifySelf() =>
            Console.ExecuteCommand("notify", PhotonNetwork.LocalPlayer.ActorNumber, targetNotification);

        public static void NotifyGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                adminEventDelay = Time.time + 0.1f;
                Console.ExecuteCommand("notify", GetPlayerFromVRRig(gunTarget).ActorNumber, targetNotification);
            }, new GunLibrary.GunSettings { when = () => Time.time > adminEventDelay });
        }

        public static void NotifyAll() =>
            Console.ExecuteCommand("notify", ReceiverGroup.All, targetNotification);

        public static void AdminLaser()
        {
            if (leftPrimary || rightPrimary)
            {
                Vector3 dir = rightPrimary ? References.LocalRig.rightHandTransform.right : -References.LocalRig.leftHandTransform.right;
                Vector3 startPos = (rightPrimary ? References.LocalRig.rightHandTransform.position : References.LocalRig.leftHandTransform.position) + dir * 0.1f;
                if (Time.time > laserKickDelay && Physics.Raycast(startPos + dir / 3f, dir, out var Ray, 512f, NoInvisLayerMask()) && Ray.collider != null)
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        laserKickDelay = Time.time + 0.25f; // one kick request at a time, not one per frame
                        Console.ExecuteCommand("silkick", ReceiverGroup.All, GetPlayerFromVRRig(gunTarget).UserId);
                    }
                }
                if (Time.time > adminEventDelay)
                {
                    adminEventDelay = Time.time + 0.1f;
                    Console.ExecuteCommand("laser", ReceiverGroup.All, true, rightPrimary);
                }
            }
            bool isLasering = leftPrimary || rightPrimary;
            if (lastLasering && !isLasering)
                Console.ExecuteCommand("laser", ReceiverGroup.All, false, false);

            lastLasering = isLasering;
        }
        public static void AdminBeam()
        {
            if (rightTrigger > 0.5f && Time.time > beamDelay)
            {
                beamDelay = Time.time + 0.05f;
                float h = Time.frameCount / 180f % 1f;
                Color color = Color.HSVToRGB(h, 1f, 1f);
                Console.ExecuteCommand("lr", ReceiverGroup.All, color.r, color.g, color.b, color.a, 0.5f, References.HeadCollider.transform.position + new Vector3(0f, 0.5f, 0f), References.HeadCollider.transform.position + new Vector3(Mathf.Cos((float)Time.frameCount / 30) * 100f, 0.5f, Mathf.Sin((float)Time.frameCount / 30) * 100f), 0.1f);
            }
        }
        public static void FlyAllUsing()
        {
            if (Time.time > adminEventDelay)
            {
                adminEventDelay = Time.time + 0.05f;
                Console.ExecuteCommand("vel", ReceiverGroup.Others, new Vector3(0f, 10f, 0f));
            }
        }

        public static void AdminBringGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                adminEventDelay = Time.time + 0.1f;
                Console.ExecuteCommand("tpnv", GetPlayerFromVRRig(gunTarget).ActorNumber, References.HeadCollider.transform.position + new Vector3(0f, 1.5f, 0f));
            }, new GunLibrary.GunSettings { when = () => Time.time > adminEventDelay });
        }

        public static void BringAllUsing()
        {
            if (Time.time > adminEventDelay)
            {
                adminEventDelay = Time.time + 0.05f;
                Console.ExecuteCommand("tpnv", ReceiverGroup.Others, References.HeadCollider.transform.position + new Vector3(0f, 1.5f, 0f));
            }
        }

        public static void BringHandAllUsing()
        {
            if (Time.time > adminEventDelay)
            {
                adminEventDelay = Time.time + 0.05f;
                Console.ExecuteCommand("tpnv", ReceiverGroup.Others, Controllers.GetTrueRightHand().position + Controllers.GetTrueRightHand().forward);
            }
        }

        public static void BringHeadAllUsing()
        {
            if (Time.time > adminEventDelay)
            {
                adminEventDelay = Time.time + 0.05f;
                Console.ExecuteCommand("tpnv", ReceiverGroup.Others, References.HeadCollider.transform.position + References.HeadCollider.transform.forward);
            }
        }

        public static void OrbitAllUsing()
        {
            if (Time.time > adminEventDelay)
            {
                adminEventDelay = Time.time + 0.05f;
                Console.ExecuteCommand("tpnv", ReceiverGroup.Others, References.HeadCollider.transform.position + new Vector3(Mathf.Cos(Time.frameCount / 20f), 0.5f, Mathf.Sin(Time.frameCount / 20f)));
            }
        }

        private static IEnumerator FreezeCoroutine(VRRig rig)
        {
            Console.ExecuteCommand("forceenable", rig.GetPlayer().ActorNumber, "Zero Gravity", true);
            Vector3 pos = rig.transform.position;
            while (Players.ActiveRigs.Contains(rig))
            {
                Console.ExecuteCommand("tp", rig.GetPlayer().ActorNumber, pos);
                yield return new WaitForSeconds(0.1f);
            }
        }
        #endregion
    }
}
