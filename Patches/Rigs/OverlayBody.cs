/*
 * ii's Stupid Menu  Patches/Rigs/OverlayBody.cs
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

using GorillaLocomotion;
using HarmonyLib;
using iiMenu.Core;
using iiMenu.Libraries.Controls;
using UnityEngine;

namespace iiMenu.Patches.Rigs
{
    /// <summary>
    /// The game hides your body and puts both hands in front of your belly while the Steam overlay is open, and everyone else sees those hands.
    /// Only what is shown changes here. Your hands still can't push, press or tap anything until the overlay closes.
    /// </summary>
    [HarmonyPatch(typeof(VRRig), nameof(VRRig.PostTick))]
    public class OverlayBody
    {
        public static bool enabled;

        public static void Postfix(VRRig __instance)
        {
            if (!enabled || !__instance.isOfflineVRRig)
                return;
            GTPlayer player = GTPlayer.Instance;
            if (!player.inOverlay || !References.Tagger.isGameOverlayActive)
                return;

            SkinnedMeshRenderer body = __instance.bodyRenderer.ActiveBody;
            if (body != null)
                body.enabled = true;
            Move(__instance.leftHand, player, true);
            Move(__instance.rightHand, player, false);
        }

        private static void Move(VRMap hand, GTPlayer player, bool left)
        {
            if (hand.overrideTarget == null || hand.handholdOverrideTarget != null)
                return;
            Vector3 head = player.headCollider.transform.position, real = Controllers.GetTrueHandPosition(left).position;
            real = head + Vector3.ClampMagnitude(real - head, player.maxArmLength * player.scale);
            hand.rigTarget.position += real - hand.overrideTarget.position;
        }
    }
}
