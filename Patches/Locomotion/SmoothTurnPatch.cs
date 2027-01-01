/*
 * ii's Stupid Menu  Patches/Locomotion/SmoothTurnPatch.cs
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

using HarmonyLib;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;

namespace iiMenu.Patches.Locomotion
{
    [HarmonyPatch(typeof(GorillaSnapTurn), nameof(GorillaSnapTurn.Tick))]
    public class SmoothTurnPatch
    {
        public static bool dynamicSpeed;

        private const float StickStart = 0.2f;
        private const float StickFull = 0.95f;
        private const float LongestFrame = 0.1f;

        public static void Prefix(GorillaSnapTurn __instance, out (float amount, float deadZone)? __state)
        {
            __state = null;
            if (!(dynamicSpeed || LowFPSFix.enabled) || __instance.turnType != "SMOOTH")
                return;

            __state = (__instance.m_TurnAmount, __instance.m_DeadZone);

            // The game turns by the same angle every frame, so it turns slower at low FPS
            if (LowFPSFix.enabled)
                __instance.m_TurnAmount *= Mathf.Max(1f, Mathf.Min(Time.unscaledDeltaTime, LongestFrame) / Time.fixedDeltaTime);

            if (dynamicSpeed)
            {
                __instance.m_DeadZone = StickStart;
                __instance.m_TurnAmount *= Mathf.InverseLerp(StickStart, StickFull, Push(__instance));
            }
        }

        public static void Finalizer(GorillaSnapTurn __instance, (float amount, float deadZone)? __state)
        {
            if (__state == null)
                return;

            __instance.m_TurnAmount = __state.Value.amount;
            __instance.m_DeadZone = __state.Value.deadZone;
        }

        private static float Push(GorillaSnapTurn turn)
        {
            float push = 0f;
            foreach (var controller in turn.m_Controllers)
            {
                if (controller == null || !controller.enableInputActions)
                    continue;

                if (controller.controllerNode == XRNode.RightHand)
                    push = Mathf.Max(push, Mathf.Abs(ControllerInputPoller.instance.rightControllerPrimary2DAxis.x));
                else if (controller.controllerNode == XRNode.LeftHand)
                    push = Mathf.Max(push, Mathf.Abs(ControllerInputPoller.instance.leftControllerPrimary2DAxis.x));
            }
            return push;
        }
    }
}
