/*
 * ii's Stupid Menu  Modules/Classes/HeadsetBattery.cs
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

using iiMenu.Libraries.Interface;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.XR;
using Valve.VR;
using static iiMenu.Frontend.Settings;
using CommonUsages = UnityEngine.XR.CommonUsages;

namespace iiMenu.Modules.Classes
{
    /// <summary>Battery levels of the headset and controllers in percent, or Unknown when the headset doesn't report them.</summary>
    public static class HeadsetBattery
    {
        public const int Unknown = -1;
        private const float PollSeconds = 20f;

        public static int LowLevel = 20;

        private static readonly string[] names = { "Headset", "Left controller", "Right controller" };
        private static readonly int[] levels = { Unknown, Unknown, Unknown };
        private static readonly bool[] warned = new bool[3];
        private static bool charging, openVRMissing, ovrMissing;
        private static float nextPoll;
        private static string text = "";

        public static string Text
        {
            get
            {
                Poll();
                return text;
            }
        }

        private static void Poll()
        {
            if (Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + PollSeconds;
            levels[0] = levels[1] = levels[2] = Unknown;
            charging = false;

            if (XRSettings.isDeviceActive)
            {
                if (IsSteam)
                {
                    if (!openVRMissing)
                        try { ReadOpenVR(); }
                        catch { openVRMissing = true; }
                }
                else
                {
                    if (!ovrMissing)
                        try { ReadOVR(); }
                        catch { ovrMissing = true; }

                    for (int i = 0; i < 3; i++)
                        if (levels[i] == Unknown)
                            levels[i] = InputDevices.GetDeviceAtXRNode(i == 0 ? XRNode.Head : i == 1 ? XRNode.LeftHand : XRNode.RightHand).TryGetFeatureValue(CommonUsages.batteryLevel, out float level) ? Percent(level) : Unknown;
                }
            }
            text = Format(levels[0], levels[1], levels[2], charging);
        }

        // An empty battery can't answer, so zero only ever means that nothing was reported
        private static int Percent(float level) => level > 0f && level <= 1f ? Mathf.Clamp(Mathf.RoundToInt(level * 100f), 1, 100) : Unknown;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ReadOpenVR()
        {
            CVRSystem system = OpenVR.System;
            if (system == null) return;

            for (int i = 0; i < 3; i++)
            {
                uint device = i == 0 ? OpenVR.k_unTrackedDeviceIndex_Hmd : system.GetTrackedDeviceIndexForControllerRole(i == 1 ? ETrackedControllerRole.LeftHand : ETrackedControllerRole.RightHand);
                if (device == OpenVR.k_unTrackedDeviceIndexInvalid || !system.IsTrackedDeviceConnected(device)) continue;

                ETrackedPropertyError error = ETrackedPropertyError.TrackedProp_Success;
                if (!system.GetBoolTrackedDeviceProperty(device, ETrackedDeviceProperty.Prop_DeviceProvidesBatteryStatus_Bool, ref error) || error != ETrackedPropertyError.TrackedProp_Success) continue;

                float level = system.GetFloatTrackedDeviceProperty(device, ETrackedDeviceProperty.Prop_DeviceBatteryPercentage_Float, ref error);
                if (error != ETrackedPropertyError.TrackedProp_Success) continue;
                levels[i] = Percent(level);

                if (i == 0)
                    charging = system.GetBoolTrackedDeviceProperty(device, ETrackedDeviceProperty.Prop_DeviceIsCharging_Bool, ref error) && error == ETrackedPropertyError.TrackedProp_Success;
            }
        }

        // The suggested SystemInfo battery is the one of the PC
#pragma warning disable CS0618
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ReadOVR()
        {
            if (!OVRPlugin.initialized) return;

            OVRPlugin.BatteryStatus status = OVRPlugin.batteryStatus;
            if (status != OVRPlugin.BatteryStatus.Unknown)
            {
                levels[0] = Percent(OVRPlugin.batteryLevel);
                charging = status == OVRPlugin.BatteryStatus.Charging;
            }
            levels[1] = Percent(OVRInput.GetControllerBatteryPercentRemaining(OVRInput.Controller.LTouch) / 100f);
            levels[2] = Percent(OVRInput.GetControllerBatteryPercentRemaining(OVRInput.Controller.RTouch) / 100f);
        }
#pragma warning restore CS0618

        public static string Format(int headset, int left, int right, bool plugged)
        {
            if (headset == Unknown && left == Unknown && right == Unknown) return "Not reported";
            string result = headset == Unknown ? "" : headset + "%" + (plugged ? " charging" : "");
            if (left != Unknown) result += $" L {left}%";
            if (right != Unknown) result += $" R {right}%";
            return result.Trim();
        }

        public static void WarnLow()
        {
            Poll();
            for (int i = 0; i < 3; i++)
            {
                if (levels[i] == Unknown) continue;
                if (levels[i] > LowLevel + 5 || i == 0 && charging) warned[i] = false;
                else if (levels[i] <= LowLevel && !warned[i])
                {
                    warned[i] = true;
                    Notifications.SendFormat("yellow", "BATTERY", $"{names[i]} battery is at {levels[i]}%.", 8000);
                }
            }
        }

        public static void ResetWarnings() => System.Array.Clear(warned, 0, warned.Length);
    }
}
