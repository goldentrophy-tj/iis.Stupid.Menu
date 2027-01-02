/*
 * ii's Stupid Menu  Libraries/Controls/Controllers.cs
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

using GorillaLocomotion;
using iiMenu.Core;
using iiMenu.Modules;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using Valve.VR;
using CommonUsages = UnityEngine.XR.CommonUsages;

namespace iiMenu.Libraries.Controls
{
    public static class Controllers
    {
        public static bool leftPrimary;
        public static bool leftSecondary;
        public static bool rightPrimary;
        public static bool rightSecondary;
        public static bool leftGrab;
        public static bool rightGrab;
        public static float leftTrigger;
        public static float rightTrigger;
        public static bool leftTriggerPressed;
        public static bool rightTriggerPressed;

        public static Vector2 leftJoystick = Vector2.zero;
        public static Vector2 rightJoystick = Vector2.zero;
        public static bool leftJoystickClick;
        public static bool rightJoystickClick;

        public static Vector2 gamepadMove;
        public static Vector2 gamepadLook;
        public static float gamepadVertical;
        public static bool gamepadSprint;
        public static bool gamepadJump;

        private static Module gamepadModule;

        private static bool gamepadUnavailable;
        private static bool steamUnavailable;
        private static bool openVRUnavailable;

        public static bool GamepadActive
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            get =>
            !gamepadUnavailable && !Modules.Classes.Emulators.EmulatorTV.Holding && Gamepad.current != null && (gamepadModule ??= Manager.GetIndex("Gamepad Support"))?.enabled == true;
        }

        private static Vector2 Larger(Vector2 a, Vector2 b) =>
            b.sqrMagnitude > a.sqrMagnitude ? b : a;

        private static Vector2 ApplyDeadzone(Vector2 value) =>
            value.sqrMagnitude < 0.0225f ? Vector2.zero : value;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PollGamepad()
        {
            Gamepad pad = Gamepad.current;

            leftJoystick = Larger(Larger(leftJoystick, pad.leftStick.ReadValue()), pad.dpad.ReadValue());
            rightJoystick = Larger(rightJoystick, pad.rightStick.ReadValue());
            gamepadMove = ApplyDeadzone(pad.leftStick.ReadValue());
            gamepadLook = ApplyDeadzone(pad.rightStick.ReadValue());
            gamepadVertical = pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
            gamepadSprint = pad.leftStickButton.isPressed;
            gamepadJump = pad.buttonSouth.isPressed;
            leftJoystickClick |= pad.leftStickButton.isPressed;
            rightJoystickClick |= pad.rightStickButton.isPressed;

            leftTrigger = Mathf.Max(leftTrigger, pad.leftTrigger.ReadValue());
            rightTrigger = Mathf.Max(rightTrigger, pad.rightTrigger.ReadValue());
            leftTriggerPressed = leftTrigger >= 0.5f;
            rightTriggerPressed = rightTrigger >= 0.5f;

            leftGrab |= pad.leftShoulder.isPressed;
            rightGrab |= pad.rightShoulder.isPressed;

            rightPrimary |= pad.buttonSouth.isPressed;
            rightSecondary |= pad.buttonEast.isPressed;
            leftPrimary |= pad.buttonWest.isPressed;
            leftSecondary |= pad.buttonNorth.isPressed;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void PollSteamVR()
        {
            leftJoystick = SteamVR_Actions.gorillaTag_LeftJoystick2DAxis.GetAxis(SteamVR_Input_Sources.LeftHand);
            rightJoystick = SteamVR_Actions.gorillaTag_RightJoystick2DAxis.GetAxis(SteamVR_Input_Sources.RightHand);

            leftJoystickClick = SteamVR_Actions.gorillaTag_LeftJoystickClick.GetState(SteamVR_Input_Sources.LeftHand);
            rightJoystickClick = SteamVR_Actions.gorillaTag_RightJoystickClick.GetState(SteamVR_Input_Sources.RightHand);
        }

        private static bool keysDown;

        private static bool PcKey(Modules.Categories.Settings.ControllerBinding binding) =>
            keysDown && UnityInput.GetKey(Modules.Categories.Settings.pcBindings[binding]);

        public static void Poll()
        {
            ControllerInputPoller poller = References.InputPoller;
            if (poller == null)
                return;

            // Most frames nobody touches the keyboard, and then no single key has to be read
            keysDown = UnityEngine.InputSystem.Keyboard.current?.anyKey.isPressed == true && !(Frontend.Keyboard.inTextInput && Frontend.Keyboard.isKeyboardPc);

            rightPrimary = poller.rightControllerPrimaryButton || PcKey(Modules.Categories.Settings.ControllerBinding.RightPrimaryButton);
            rightSecondary = poller.rightControllerSecondaryButton || PcKey(Modules.Categories.Settings.ControllerBinding.RightSecondaryButton);
            leftPrimary = poller.leftControllerPrimaryButton || PcKey(Modules.Categories.Settings.ControllerBinding.LeftPrimaryButton);
            leftSecondary = poller.leftControllerSecondaryButton || PcKey(Modules.Categories.Settings.ControllerBinding.LeftSecondaryButton);
            leftGrab = poller.leftGrab || PcKey(Modules.Categories.Settings.ControllerBinding.LeftGrip);
            rightGrab = poller.rightGrab || PcKey(Modules.Categories.Settings.ControllerBinding.RightGrip);
            leftTrigger = ControllerInputPoller.TriggerFloat(XRNode.LeftHand);
            rightTrigger = ControllerInputPoller.TriggerFloat(XRNode.RightHand);
            if (Modules.Classes.Hands.ToggleGrip.On && Frontend.Settings.menu != null)
                Modules.Classes.Hands.ToggleGrip.OnlyReal(ref leftGrab, ref rightGrab, ref leftTrigger, ref rightTrigger);
            leftTriggerPressed = leftTrigger >= 0.5f;
            rightTriggerPressed = rightTrigger >= 0.5f;

            if (PcKey(Modules.Categories.Settings.ControllerBinding.LeftTrigger))
                leftTrigger = 1f;

            if (PcKey(Modules.Categories.Settings.ControllerBinding.RightTrigger))
                rightTrigger = 1f;

            if (Frontend.Settings.IsSteam)
            {
                if (!steamUnavailable)
                {
                    try { PollSteamVR(); }
                    catch (TypeLoadException) { steamUnavailable = true; }
                }
            }
            else
            {
                poller.leftControllerDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out leftJoystick);
                poller.rightControllerDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out rightJoystick);

                poller.leftControllerDevice.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out leftJoystickClick);
                poller.rightControllerDevice.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out rightJoystickClick);
            }

            bool arrowKeysPressed = keysDown && (UnityInput.GetKey(Key.UpArrow) || UnityInput.GetKey(Key.DownArrow) || UnityInput.GetKey(Key.LeftArrow) || UnityInput.GetKey(Key.RightArrow));
            bool leftOverride = PcKey(Modules.Categories.Settings.ControllerBinding.LeftOverride);

            if (arrowKeysPressed)
            {
                Vector2 direction = new Vector2((UnityInput.GetKey(Key.RightArrow) ? 1f : 0f) + (UnityInput.GetKey(Key.LeftArrow) ? -1f : 0f), (UnityInput.GetKey(Key.UpArrow) ? 1f : 0f) + (UnityInput.GetKey(Key.DownArrow) ? -1f : 0f));
                if (leftOverride)
                    rightJoystick = direction;
                else
                    leftJoystick = direction;
            }

            if (PcKey(Modules.Categories.Settings.ControllerBinding.JoystickClick))
            {
                if (leftOverride)
                    rightJoystickClick = true;
                else
                    leftJoystickClick = true;
            }

            gamepadMove = gamepadLook = Vector2.zero;
            gamepadVertical = 0f;
            gamepadSprint = gamepadJump = false;

            if (!gamepadUnavailable)
            {
                try
                {
                    if (GamepadActive)
                        PollGamepad();
                }
                catch (TypeLoadException)
                {
                    gamepadUnavailable = true;
                }
            }
        }

        public enum ControllerType
        {
            Unknown,
            Quest2,
            Quest3,
            ValveIndex,
            VIVE,
            SteamFrame
        }

        private static readonly Dictionary<bool, ControllerInfo> controllerInfo = new Dictionary<bool, ControllerInfo>
        {
            { true, new ControllerInfo { type = ControllerType.Unknown, dataCacheTime = -1f } },
            { false, new ControllerInfo { type = ControllerType.Unknown, dataCacheTime = -1f } }
        };

        private static readonly Dictionary<string, ControllerType> controllerNames = new Dictionary<string, ControllerType>
        {
            { "quest2", ControllerType.Quest2 },
            { "quest3", ControllerType.Quest3 },
            { "knuckles", ControllerType.ValveIndex },
            { "vive", ControllerType.VIVE },
            { "frame", ControllerType.SteamFrame }
        };

        private struct ControllerInfo
        {
            public ControllerType type;
            public float dataCacheTime;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string GetOpenVRControllerType(bool left)
        {
            CVRSystem system = OpenVR.System;
            if (system == null)
                return null;

            uint index = system.GetTrackedDeviceIndexForControllerRole(left ? ETrackedControllerRole.LeftHand : ETrackedControllerRole.RightHand);
            if (index == OpenVR.k_unTrackedDeviceIndexInvalid)
                return null;

            StringBuilder type = new StringBuilder(64);
            ETrackedPropertyError error = ETrackedPropertyError.TrackedProp_Success;
            system.GetStringTrackedDeviceProperty(index, ETrackedDeviceProperty.Prop_ControllerType_String, type, 64, ref error);

            return error == ETrackedPropertyError.TrackedProp_Success ? type.ToString() : null;
        }

        public static ControllerType GetControllerType(bool left)
        {
            try
            {
                if (!XRSettings.isDeviceActive)
                    return ControllerType.Unknown;

                var controller = left
                    ? References.InputPoller.leftControllerDevice
                    : References.InputPoller.rightControllerDevice;

                if (controllerInfo.TryGetValue(left, out var info) && !(Time.time > info.dataCacheTime + 1f))
                    return info.type;
                var controllerName = controller.name;
                var controllerType = ControllerType.Unknown;

                foreach (var kvp in controllerNames)
                {
                    if (controllerName.IndexOf(kvp.Key, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    controllerType = kvp.Value;
                    break;
                }

                // the frame shows up under whatever name steamvr feels like, the controller type is the only thing valve promises
                if (Frontend.Settings.IsSteam && !openVRUnavailable)
                {
                    try
                    {
                        if (GetOpenVRControllerType(left) == "frame_controller")
                            controllerType = ControllerType.SteamFrame;
                    }
                    catch { openVRUnavailable = true; }
                }

                info = new ControllerInfo
                {
                    type = controllerType,
                    dataCacheTime = Time.time
                };
                controllerInfo[left] = info;

                return info.type;
            }
            catch
            {
                return ControllerType.Unknown;
            }
        }

        public static ControllerType GetLeftControllerType() => GetControllerType(true);

        public static ControllerType GetRightControllerType() => GetControllerType(false);

        public static (Vector3 position, Quaternion rotation, Vector3 up, Vector3 forward, Vector3 right) GetTrueHandPosition(bool left)
        {
            Transform controllerTransform = left ? References.LeftHand : References.RightHand;
            GTPlayer.HandState handState = left ? References.Player.LeftHand : References.Player.RightHand;

            Quaternion rot = controllerTransform.rotation * handState.handRotOffset;
            return (controllerTransform.position + controllerTransform.rotation * (handState.handOffset * References.Player.scale), rot, rot * Vector3.up, rot * Vector3.forward, rot * Vector3.right);
        }

        public static (Vector3 position, Quaternion rotation, Vector3 up, Vector3 forward, Vector3 right)
            GetTrueLeftHand() => GetTrueHandPosition(true);

        public static (Vector3 position, Quaternion rotation, Vector3 up, Vector3 forward, Vector3 right)
            GetTrueRightHand() => GetTrueHandPosition(false);

        private static readonly System.Collections.Generic.Dictionary<string, (Vector3 origin, Vector3 direction, float lastTime)> smoothedPointers =
            new System.Collections.Generic.Dictionary<string, (Vector3, Vector3, float)>();

        public static void SmoothPointer(string key, ref Vector3 origin, ref Vector3 direction)
        {
            direction.Normalize();

            if (!Frontend.Settings.smoothPointer)
            {
                smoothedPointers.Remove(key);
                return;
            }

            float now = Time.unscaledTime;
            if (smoothedPointers.TryGetValue(key, out var previous) && now - previous.lastTime < 0.25f)
            {
                float blend = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 18f);
                origin = Vector3.Lerp(previous.origin, origin, blend);
                direction = Vector3.Slerp(previous.direction, direction, blend);
            }

            smoothedPointers[key] = (origin, direction, now);
        }
    }
}