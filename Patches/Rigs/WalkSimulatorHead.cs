/*
 * ii's Stupid Menu  Patches/Rigs/WalkSimulatorHead.cs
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

using BepInEx.Bootstrap;
using HarmonyLib;
using iiMenu.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace iiMenu.Patches.Rigs
{
    /// <summary>
    /// WalkSimulator aims its camera with the rig's head and writes over that head every frame, so mods that pose the
    /// rig move the camera and lose their pose. This gives it your real look direction instead, and feeds that to the
    /// rig the way a headset would. Nothing here is patched when WalkSimulator is not installed.
    /// </summary>
    public class WalkSimulatorHead
    {
        private static Type headDriver;
        private static Type HeadDriver => headDriver ??= FindType("WalkSimulator.Rigging.HeadDriver");

        private static Type inputHandler;
        private static Type InputHandler => inputHandler ??= FindType("WalkSimulator.InputHandler");

        private static Type FindType(string name) => Chainloader.PluginInfos.Values
            .Where(plugin => plugin.Instance != null)
            .Select(plugin => plugin.Instance.GetType().Assembly.GetType(name))
            .FirstOrDefault(type => type != null);

        private static FieldInfo turn;
        private static PropertyInfo lockCursor;
        private static bool relockCursor;

        private static bool MenuOnPC => Frontend.Settings.menu != null && Frontend.Settings.isOnPC;

        private static Transform look;
        private static Transform previousTarget;

        private static MethodInfo Find(string method) =>
            HeadDriver == null ? null : AccessTools.DeclaredMethod(HeadDriver, method);

        [RunOnLaunch]
        public static void Warn()
        {
            if (HeadDriver != null)
                Notifications.SendFormat("yellow", "WARNING", "You have WalkSimulator installed. Some rig mods that use your hands may not work right while it is controlling you.", 10000);
        }

        [HarmonyPatch]
        public class LateUpdate
        {
            public static bool Prepare() => Find("LateUpdate") != null;
            public static MethodBase TargetMethod()
            {
                turn = AccessTools.Field(HeadDriver, "turn");
                lockCursor = AccessTools.Property(HeadDriver, "LockCursor");
                return Find("LateUpdate");
            }

            // WalkSimulator locks the cursor and turns you with the mouse, so the menu could not be clicked in first person
            private static bool FreeMouse(object driver)
            {
                if (turn == null || lockCursor == null)
                    return false;

                if (!MenuOnPC)
                {
                    if (relockCursor)
                    {
                        relockCursor = false;
                        lockCursor.SetValue(driver, true);
                    }

                    return false;
                }

                if ((bool)lockCursor.GetValue(driver))
                {
                    // A menu style that draws its own cursor has already freed and hidden the real one
                    bool visible = Cursor.lockState != CursorLockMode.None || Cursor.visible;
                    relockCursor = true;
                    lockCursor.SetValue(driver, false);
                    Cursor.visible = visible;
                }

                if (!(bool)turn.GetValue(driver))
                    return false;

                turn.SetValue(driver, false);
                return true;
            }

            public static void Prefix(object __instance, out (Quaternion Rotation, bool StoppedTurning) __state)
            {
                Transform head = GorillaTagger.Instance.offlineVRRig.head.rigTarget;
                __state = (head.rotation, FreeMouse(__instance));
                head.rotation = References.HeadCollider.transform.rotation;
            }

            public static void Postfix(object __instance, (Quaternion Rotation, bool StoppedTurning) __state)
            {
                if (__state.StoppedTurning)
                    turn.SetValue(__instance, true);

                VRRig rig = GorillaTagger.Instance.offlineVRRig;
                rig.head.rigTarget.rotation = __state.Rotation;

                if (look == null)
                {
                    look = new GameObject("iiMenu_WalkSimulatorLook").transform;
                    look.SetParent(References.HeadCollider.transform, false);
                }

                look.position = rig.mainCamera.transform.position;
                if (rig.head.overrideTarget != look)
                {
                    previousTarget = rig.head.overrideTarget;
                    rig.head.overrideTarget = look;
                }
            }
        }

        [HarmonyPatch]
        public class OnDisable
        {
            public static bool Prepare() => Find("OnDisable") != null;
            public static MethodBase TargetMethod() => Find("OnDisable");

            public static void Postfix()
            {
                relockCursor = false;

                VRMap head = GorillaTagger.Instance?.offlineVRRig?.head;
                if (head != null && look != null && head.overrideTarget == look)
                    head.overrideTarget = previousTarget;
            }
        }

        // Typing in the menu would otherwise walk, emote and switch cameras
        [HarmonyPatch]
        public class Update
        {
            public static bool Prepare() => InputHandler != null && AccessTools.DeclaredMethod(InputHandler, "Update") != null;
            public static MethodBase TargetMethod() => AccessTools.DeclaredMethod(InputHandler, "Update");

            public static bool Prefix()
            {
                if (!MenuOnPC || !Frontend.Keyboard.inTextInput || !Frontend.Keyboard.isKeyboardPc)
                    return true;

                AccessTools.Field(InputHandler, "inputDirection")?.SetValue(null, Vector3.zero);
                AccessTools.Field(InputHandler, "inputDirectionNoY")?.SetValue(null, Vector3.zero);
                return false;
            }
        }
    }
}
