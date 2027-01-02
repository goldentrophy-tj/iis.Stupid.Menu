/*
 * ii's Stupid Menu  Modules/Classes/Hands/HandPoses.cs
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

using GorillaGameModes;
using GorillaLocomotion;
using HarmonyLib;
using iiMenu.Core;
using iiMenu.Extensions;
using Photon.Pun;
using System.Collections.Generic;
using System.Reflection.Emit;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace iiMenu.Modules.Classes.Hands
{
    /// <summary>The one place where the hand mods change the poses and buttons of your controllers, before the game reads them.</summary>
    public static class HandPoses
    {
        private static readonly bool[] forced = new bool[2], wasForced = new bool[2];
        private static float checkedAt = -1f;
        private static bool realTag;

        /// <summary>In a public room where people play a game mode, that is not modded.</summary>
        public static bool RealTag
        {
            get
            {
                if (Time.unscaledTime < checkedAt)
                    return realTag;
                checkedAt = Time.unscaledTime + 1f;
                realTag = false;
                if (!PhotonNetwork.InRoom || ManagerRegistry.NetworkSystem.SessionIsPrivate || ManagerRegistry.GorillaGameManager == null)
                    return false;
                GameModeType mode = ManagerRegistry.GorillaGameManager.GameType();
                realTag = mode != GameModeType.Casual && mode != GameModeType.SuperCasual && mode != GameModeType.Custom && mode != GameModeType.None
                    && !(PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue("gameMode", out object name) && name is string text && text.Contains("MODDED"));
                return realTag;
            }
        }

        /// <summary>The game ignores hands it can't track, unless they are forced.</summary>
        public static void Force(bool left, bool on)
        {
            ConnectedControllerHandler handler = ManagerRegistry.ConnectedControllerHandler;
            int side = left ? 0 : 1;
            if (forced[side] == on || handler == null)
                return;
            forced[side] = on;
            if (on)
                wasForced[side] = left ? handler.overrideLeftEnable : handler.overrideRightEnable;
            bool valid = on || wasForced[side];
            if (left)
                handler.overrideLeftEnable = valid;
            else
                handler.overrideRightEnable = valid;
            handler.UpdateControllerStates();
        }

        private static bool SideOf(Transform transform, out bool left)
        {
            left = false;
            if (References.Player == null || References.Tagger == null)
                return false;
            left = transform == References.LeftHand;
            return left || transform == References.RightHand;
        }

        // Runs in Update and again right before the frame is drawn, because the headset has a newer pose by then
#pragma warning disable CS0618 // The game still uses it
        [HarmonyPatch(typeof(XRBaseController), "ApplyControllerState")]
        public static class Track
        {
            private static void Postfix(XRBaseController __instance, XRInteractionUpdateOrder.UpdatePhase updatePhase)
            {
                if (!SteadyHands.On && !OneController.On || !SideOf(__instance.transform, out bool left))
                    return;
                if (SteadyHands.On)
                    SteadyHands.Track(left, __instance.transform, updatePhase == XRInteractionUpdateOrder.UpdatePhase.Dynamic);
                if (OneController.On)
                    OneController.Track(left);
            }
        }
#pragma warning restore CS0618

        // The hands you walk with have their own, weaker filter or none
        [HarmonyPatch(typeof(GTPlayer), nameof(GTPlayer.LateUpdate))]
        public static class Walk
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix()
            {
                if (SteadyHands.On)
                    SteadyHands.BeginWalking();
            }

            [HarmonyPriority(Priority.First)]
            private static void Postfix()
            {
                if (SteadyHands.On)
                    SteadyHands.EndWalking();
            }
        }

        // Between the game reading the buttons and working out what counts as pressed
        [HarmonyPatch(typeof(ControllerInputPoller), nameof(ControllerInputPoller.LateUpdate))]
        public static class Buttons
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                List<CodeInstruction> code = new List<CodeInstruction>(instructions);
                int last = code.FindIndex(one => one.opcode == OpCodes.Ldflda && one.operand is System.Reflection.FieldInfo field && field.Name == nameof(ControllerInputPoller.headRotation));
                int end = last < 0 ? -1 : code.FindIndex(last, one => one.opcode == OpCodes.Pop);
                if (end < 0)
                {
                    Logs.LogError("The hand mods can't find where the game reads the buttons");
                    return code;
                }
                code.InsertRange(end + 1, new[] { new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Buttons), nameof(Read))) });
                return code;
            }

            private static void Read(ControllerInputPoller poller)
            {
                if (ToggleGrip.On)
                    ToggleGrip.Read(poller);
                if (OneController.On)
                    OneController.Read(poller);
            }
        }
    }
}
