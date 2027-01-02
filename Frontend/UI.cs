/*
 * ii's Stupid Menu  Frontend/UI.cs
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

using Photon.Pun;
using iiMenu.Backend;
using iiMenu.Core;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Modules;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Settings;
using ButtonCollider = iiMenu.Frontend.Classes.ButtonCollider;

namespace iiMenu.Frontend
{
    [AddOnStart]
    public class UI : MonoBehaviour
    {
        public static UI Instance;
        public static Texture2D watermarkImage;

        private bool isOpen = true;
        private GameObject uiPrefab;
        private DesktopUI desktopOverlay;
        private PluginGUI pluginGUI;

        private void Awake()
        {
            Instance = this;
            isOpen = !File.Exists(hideGUIPath);
            uiPrefab = new GameObject("iiMenu_UI");
            AttachOverlay();
            uiPrefab.SetActive(isOpen);
            pluginGUI = gameObject.AddComponent<PluginGUI>();
            pluginGUI.enabled = false;
        }

        private void AttachOverlay()
        {
            desktopOverlay = DesktopUI.Attach(uiPrefab.transform);
            if (desktopOverlay == null)
                Logs.LogError("The ii's Stupid Menu^2 desktop interface could not load.");
        }

        private void Update()
        {
            pluginGUI.enabled = isOpen && Plugins.PluginList.Count > 0;
            if (uiPrefab == null) return;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard?.backslashKey.wasPressedThisFrame == true)
                ToggleGUI();
            uiPrefab.SetActive(isOpen);
            if (!isOpen || desktopOverlay == null) return;

            desktopOverlay.Refresh();
        }
        private readonly string hideGUIPath = $"{PluginInfo.BaseDirectory}/iiMenu_HideGUI.txt";
        private void ToggleGUI()
        {
            isOpen = !isOpen;

            try
            {
                if (isOpen)
                {
                    if (File.Exists(hideGUIPath))
                        File.Delete(hideGUIPath);
                }
                else
                {
                    if (!File.Exists(hideGUIPath))
                        File.WriteAllText(hideGUIPath, PluginInfo.GeneratedFileFooter);
                }
            }
            catch (System.Exception swallowed) { Logs.Debug(swallowed); }

            desktopOverlay?.HideCloseMessage();
        }

        public void DebugPrint(string text)
        {
            Logs.Log(text);
            if (desktopOverlay != null)
                desktopOverlay.DebugPrint(text);
        }

        public void HandleDebugCommand(string command)
        {
            if (string.IsNullOrWhiteSpace(command))
                return;

            string[] args = command.Split(' ');
            string commandName = args[0].ToLower();

            switch (commandName)
            {
                case "print":
                    {
                        DebugPrint(args.Skip(1).Join(" "));
                        break;
                    }
                case "admin":
                    {
                        string id = args.Length > 1 ? args[1] : PhotonNetwork.LocalPlayer?.UserId;
                        string name = args.Length > 2 ? args[2] : PhotonNetwork.LocalPlayer?.NickName;

                        if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(name))
                        {
                            
                            DebugPrint($"Added ({id}, {name}) to local administrators");
                        }

                        break;
                    }
                case "beta":
                    {
                        PluginInfo.BetaBuild = args.Length > 1 && args[1].ToLower() == "true";
                        DebugPrint($"PluginInfo.BetaBuild is now {PluginInfo.BetaBuild}");
                        break;
                    }
                case "telemetry":
                    {
                        ServerData.DisableTelemetry = args.Length < 2 || args[1] == "false";
                        DebugPrint($"Telemetry is now {(ServerData.DisableTelemetry ? "disabled" : "enabled")}");
                        break;
                    }
                case "lookup":
                    {
                        var id = args[1];
                        DebugPrint($"Getting user {id}");
                        Extensions.Players.GetCreationDate(id, (date) => DebugPrint($"User {id} with creationdate {date}"));
                        break;
                    }
                case "prompt":
                    {
                        MatchCollection matches = Regex.Matches(args.Skip(1).Join(" "), @"\[(.*?)\]");
                        List<string> results = matches.Select(matches => matches.Groups).SelectMany(group => group).Select(group => group.Value).ToList();

                        string promptText = results.Count > 1 ? results[1] : args.Length > 1 ? args[1] : "Prompt text";
                        string acceptText = results.Count > 3 ? results[3] : args.Length > 2 ? args[2] : "Accept";
                        string declineText = results.Count > 5 ? results[5] : args.Length > 3 ? args[3] : "Decline";

                        Prompt(promptText, (acceptText, () => DebugPrint("Prompt accepted")), (declineText, () => DebugPrint("Prompt declined")));
                        DebugPrint($"Prompted user {promptText} {acceptText} {declineText}");

                        break;
                    }
                case "exit":
                case "quit":
                case "close":
                    {
                        Application.Quit();
                        break;
                    }
                default:
                    {
                        DebugPrint($"Unknown command: '{commandName}'");
                        break;
                    }
            }
        }

        // Unity runs OnGUI several times per frame, so it only exists while a plugin could use it
        private class PluginGUI : MonoBehaviour
        {
            private void OnGUI() =>
                Plugins.ExecuteOnGUI();
        }

        public static void SyncMenuModes(bool onPC)
        {
            joystickMenu = Controllers.GamepadActive || (!onPC && Manager.GetIndex("Joystick Menu")?.enabled == true);
            watchMenu = !onPC && Manager.GetIndex("Watch Menu")?.enabled == true;
            physicalMenu = !onPC && Manager.GetIndex("Physical Menu")?.enabled == true;
        }

        // Runs before the menu is moved for this frame, so the click lands on the menu the way it was last drawn
        public static void ClickMenuOnPC()
        {
            if (!isOnPC || menu == null || TPC == null || reference == null || Mouse.current == null)
                return;

            bool pressed = Mouse.current.leftButton.isPressed;
            bool clicked = pressed && !isMouseDown;
            isMouseDown = pressed;

            if (!clicked)
            {
                reference.transform.position = new Vector3(999f, -999f, -999f);
                return;
            }

            Ray ray = TPC.ScreenPointToRay(Mouse.current.position.ReadValue());
            // The camera can move after physics last ran, and in first person your own body can be between it and the menu
            Physics.SyncTransforms();
            RaycastHit? hit = null;
            foreach (RaycastHit candidate in Physics.RaycastAll(ray, 512f, NoInvisLayerMask()))
                if ((!hit.HasValue || candidate.distance < hit.Value.distance) && (candidate.transform.IsChildOf(menu.transform) || candidate.transform.GetComponent<ButtonCollider>() != null))
                    hit = candidate;

            ButtonCollider collide = hit?.transform.GetComponent<ButtonCollider>();
            if (collide == null) return;

            collide.OnTriggerEnter(buttonCollider);
            buttonCooldown = -1f;
        }

        public static void PositionMenuOnPC(bool isKeyboardCondition)
        {
            if (isKeyboardCondition)
            {
                GetObject("Shoulder Camera")?.transform.Find("CM vcam1").gameObject.SetActive(false);
                if (TPC != null)
                {
                    isOnPC = true;

                    try
                    {
                        if (!XRSettings.isDeviceActive && PrivateUIRoom.GetInOverlay())
                            ManagerRegistry.PrivateUIRoom.ToggleLevelVisibility(true);

                    }
                    catch (System.Exception e)
                    {
                        Logs.LogError($"PC menu setup failed: {e}");
                    }

                    Vector3[] pcPositions = {
                        TPC?.transform.position ?? References.HeadCollider.transform.position,
                        new Vector3(10f, 10f, 10f),
                        new Vector3(10f, 10f, 10f),
                        new Vector3(-67.9299f, 11.9144f, -84.2019f),
                        new Vector3(-63f, 3.634f, -65f),
                        References.LocalRig.transform.position + References.LocalRig.transform.forward * 1.2f
                    };

                    TPC.transform.position = pcPositions[pcBackgroundIndex];
                    if (pcBackgroundIndex != 4 && pcBackgroundIndex != 0)
                        TPC.transform.rotation = Quaternion.identity;

                    if (pcBackgroundIndex == 5)
                    {
                        if (pcBackground == null)
                        {
                            pcBackground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            pcBackground.transform.localScale = new Vector3(10f, 10f, 0.01f);
                            pcBackground.transform.transform.position = TPC.transform.position + TPC.transform.forward;

                            OnMenuClosed -= DestroyPcBackground;
                            OnMenuClosed += DestroyPcBackground;
                        }

                        Color realcolor = menuBackgroundColor.GetCurrentColor();
                        pcBackground.GetComponent<Renderer>().material.color = new Color32((byte)(realcolor.r * 50), (byte)(realcolor.g * 50), (byte)(realcolor.b * 50), 255);
                    }

                    menu.transform.parent = TPC.transform;
                    menu.transform.position = TPC.transform.position + TPC.transform.forward * 0.5f;
                    menu.transform.rotation = clickGUI && !XRSettings.isDeviceActive ? Quaternion.identity : TPC.transform.rotation * MenuLayoutRotation;
                }
            }
            else
                isOnPC = false;
        }

        public static bool IsKeyboardCondition() =>
            UnityInput.GetKey(Settings.KeyboardBind) || (inTextInput && isKeyboardPc);

        public static bool IsKeyboardActive() =>
            UnityInput.GetKey(Settings.KeyboardBind) || isKeyboardPc;

        public static bool IsKeyboardToggled =>
            Settings.toggleButton && Settings.toggleButtonActive && iiMenu.Frontend.Keyboard.keyboardWithToggleButton;

        public static bool IsKeyboardHeld() =>
            UnityInput.GetKey(Settings.KeyboardBind) || (inTextInput && isKeyboardPc) || IsKeyboardToggled;

        public static void AimGunAtMouse(out RaycastHit hit, ref Vector3 direction, int? overrideLayerMask = null)
        {
            Ray ray = TPC.ScreenPointToRay(Mouse.current.position.ReadValue());
            Physics.Raycast(ray, out hit, 512f, overrideLayerMask ?? NoInvisLayerMask());
            direction = ray.direction;
        }

        public static bool IsMouseShooting() =>
            Mouse.current != null && Mouse.current.leftButton.isPressed;

        public static bool IsMouseGripping() =>
            Mouse.current != null && Mouse.current.rightButton.isPressed;

        public static Ray GetMouseRay() =>
            TPC.ScreenPointToRay(Mouse.current.position.ReadValue());

        public static bool IsMousePressed() =>
            Mouse.current != null && Mouse.current.leftButton.isPressed;
        public static bool isMouseDown;
        public static GameObject pcBackground;

        private static void DestroyPcBackground() => Destroy(pcBackground);
    }
}
