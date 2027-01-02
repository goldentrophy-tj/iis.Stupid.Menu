/*
 * ii's Stupid Menu  Backend/Console.cs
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

using iiMenu.Modules.Classes.Gore;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using iiMenu.Modules;
using iiMenu.Modules.Classes;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Valve.Newtonsoft.Json;
using Module = iiMenu.Modules.Module;
using Args = System.Collections.Generic.Dictionary<string, object>;

namespace iiMenu.Backend
{
    /// <summary>
    /// Stub for console itself
    /// </summary>
    public class Console : MonoBehaviour
    {
        public static Console instance;
        public void Awake() => instance = this;

        public static bool DisableMenu
        {
            get => Frontend.Settings.Lockdown;
            set => Frontend.Settings.Lockdown = value;
        }

        public static void SendNotification(string text, int sendTime = 1000) =>
            Notifications.Send(text, sendTime);

        public static void Log(string text) =>
            Logs.Log(text);

        public static void EnableMod(string mod, bool enable)
        {
            if (mod.StartsWith("PromptOption"))
                return;

            Module button = Manager.GetIndex(mod);
            if (button == null)
                return;

            if (Manager.IsLocked(button))
                return;

            if (!button.isTogglable && !GoreMods.Blocked(button))
                button.method.Invoke();
            else if (button.enabled != enable)
                Manager.Toggle(mod);
        }

        public static void ToggleMod(string mod)
        {
            if (mod.StartsWith("PromptOption"))
                return;

            Manager.Toggle(mod);
        }

        #region ConsoleU commands
        // Menu-side call shape kept so the admin mods read the same. Each call is translated to a ConsoleU command
        // (https://gtconsole.space/docs/commands). The server checks permissions; unsupported commands are logged and skipped.
        public static void ExecuteCommand(string command, ReceiverGroup target, params object[] parameters) =>
            Run(command, target == ReceiverGroup.Others ? "@others" : null, parameters); // Others is everyone in the room except you

        public static void ExecuteCommand(string command, int target, params object[] parameters) =>
            Run(command, UserIdOf(target), parameters);

        public static void ExecuteCommand(string command, int[] targets, params object[] parameters)
        {
            foreach (int target in targets)
                ExecuteCommand(command, target, parameters);
        }

        public static void ExecuteCommand(string command, RaiseEventOptions options, params object[] parameters)
        {
            if (options.TargetActors != null)
                ExecuteCommand(command, options.TargetActors, parameters);
            else
                Run(command, null, parameters);
        }

        private static string UserIdOf(int actorNumber) =>
            PhotonNetwork.CurrentRoom?.GetPlayer(actorNumber)?.UserId;

        private static object V3(object value)
        {
            Vector3 v = (Vector3)value;
            return new Args { ["x"] = Mathf.Clamp(v.x, -10000f, 10000f), ["y"] = Mathf.Clamp(v.y, -10000f, 10000f), ["z"] = Mathf.Clamp(v.z, -10000f, 10000f) };
        }

        private static float F(object value) => Convert.ToSingle(value);

        private static void Run(string command, string target, object[] a)
        {
            if (!Networking.InRoom)
                return;

            string cmd;
            object args = null;

            switch (command)
            {
                case "kick":
                case "silkick":
                    cmd = "kick";
                    if (a.Length > 0 && a[0] is string kickId) target = kickId;
                    break;
                case "kickall": cmd = "kickall"; break;
                case "crash": cmd = "crash"; break;
                case "block": cmd = "block"; break;
                case "isusing": cmd = "isusing"; break;
                case "unmuteall": cmd = "unmuteall"; break;
                case "muteall": cmd = "muteall"; break;
                case "mute":
                case "unmute":
                    cmd = command;
                    args = new Args { ["id"] = (string)a[0] };
                    break;
                case "nocone":
                    // about yourself only: hides (true) or shows (false) your menu indicator to other players. Any user may send it.
                    cmd = "nocone";
                    args = new Args { ["hide"] = a.Length < 1 || (bool)a[0] };
                    break;
                case "sleep": cmd = "sleep"; args = new Args { ["ms"] = Mathf.Clamp(Convert.ToInt32(a[0]), 1, 10000) }; break;
                case "vel": cmd = "vel"; args = new Args { ["vec"] = V3(a[0]) }; break;
                case "tp": cmd = "tp"; args = new Args { ["pos"] = V3(a[0]) }; break;
                case "tpnv": cmd = "tp_nv"; args = new Args { ["pos"] = V3(a[0]) }; break;
                case "strike": cmd = "strike"; args = new Args { ["pos"] = V3(a[0]) }; break;
                case "scale": cmd = "scale"; args = new Args { ["value"] = Mathf.Clamp(F(a[0]), 0.1f, 10f) }; break;
                case "notify": cmd = "notify"; args = new Args { ["text"] = ((string)a[0]).Length > 200 ? ((string)a[0])[..200] : (string)a[0] }; break;
                case "togglemenu": cmd = "togglemenu"; args = new Args { ["on"] = (bool)a[0] }; break;
                case "join": cmd = "join"; args = new Args { ["roomCode"] = (string)a[0] }; break;
                case "laser": cmd = "laser"; args = new Args { ["show"] = (bool)a[0], ["rightHand"] = (bool)a[1] }; break;
                case "toggle": cmd = "mod.toggle"; args = new Args { ["name"] = (string)a[0] }; break;
                case "forceenable": cmd = "mod.set"; args = new Args { ["name"] = (string)a[0], ["value"] = a.Length < 2 || (bool)a[1] }; break;
                case "vibrate":
                    cmd = "vibrate";
                    args = new Args { ["hand"] = Convert.ToInt32(a[0]) == 1 ? "left" : Convert.ToInt32(a[0]) == 2 ? "right" : "both", ["seconds"] = Mathf.Clamp(F(a[1]), 0f, 5f) };
                    break;
                case "controller":
                    cmd = "controller";
                    string key = ((string)a[0]).Substring(1).ToLowerInvariant();
                    args = new Args { ["button"] = key == "stick" ? "thumbstick" : key, ["value"] = Mathf.Clamp01(F(a[1])), ["duration"] = Mathf.Clamp(F(a[2]), 0f, 10f) };
                    break;
                case "lr":
                    cmd = "line";
                    args = new Args
                    {
                        ["from"] = V3(a[5]),
                        ["to"] = V3(a[6]),
                        ["color"] = new Args { ["r"] = Mathf.Clamp01(F(a[0])), ["g"] = Mathf.Clamp01(F(a[1])), ["b"] = Mathf.Clamp01(F(a[2])), ["a"] = Mathf.Clamp01(F(a[3])) },
                        ["width"] = Mathf.Clamp(F(a[4]), 0.001f, 10f),
                        ["ttl"] = Mathf.Clamp(F(a[7]), 0.1f, 30f)
                    };
                    break;
                default:
                    Log($"Console command '{command}' has no ConsoleU equivalent");
                    return;
            }

            ConsoleU.Loader.ExecuteCommand(cmd, args == null ? null : JsonConvert.SerializeObject(args), target, error =>
            {
                if (error != null)
                    SendNotification($"{Strings.Bracket("red", "CONSOLE")} {cmd}: {error}", 3000);
            });
        }
        #endregion

        public static bool IsAdmin => ConsoleU.Loader.IsLocalAdmin;

        private static bool adminPanelAdded;
        public static void SetupAdminPanel(string role)
        {
            if (adminPanelAdded)
                return;
            adminPanelAdded = true;

            List<Module> buttons = Manager.modules["Main"].ToList();
            buttons.Add(new Module { name = "Admin Mods", method = () => Manager.CurrentCategoryName = "Admin Mods", isTogglable = false, toolTip = "Opens the admin mods. ConsoleU checks your permissions.", legal = true });
            Manager.modules["Main"] = buttons.ToArray();

            Notifications.SendFormat("purple", role == "staff" ? "STAFF" : "ADMIN", "Admin mods have been enabled.", 10000);

            if (Frontend.Settings.dynamicSounds)
                Libraries.Audio.Sounds.Play("Admin", global: true, vibrate: false);
        }

        public static void LoadConsole() =>
            GorillaTagger.OnPlayerSpawned(() => LoadConsoleImmediately());

        public static GameObject LoadConsoleImmediately()
        {
            string ConsoleGUID = "iiMenu_Console";
            GameObject ConsoleObject = GameObject.Find(ConsoleGUID) ?? new GameObject(ConsoleGUID);
            ConsoleObject.AddComponent<Console>();

            ConsoleObject.AddComponent<ServerData>();

            ConsoleU.Loader.OnNotify = text => SendNotification($"{Strings.Bracket("red", "ANNOUNCE")} " + text, 5000);
            ConsoleU.Loader.OnToggleMenu = state => DisableMenu = state;
            ConsoleU.Loader.OnModSet = EnableMod;
            ConsoleU.Loader.OnModToggle = ToggleMod;
            ConsoleU.Loader.OnCosmetic = cosmetic => Log($"Console cosmetic: {cosmetic}");
            ConsoleU.Loader.OnLocalAdmin = SetupAdminPanel;
            ConsoleU.Loader.OnUsersChanged = Modules.Categories.Admin.OnMenuUsersChanged;
            ConsoleU.Loader.Load();

            return ConsoleObject;
        }

        public static void Initialize() =>
            LoadConsoleImmediately();
    }
}
