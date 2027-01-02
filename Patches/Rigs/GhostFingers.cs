/*
 * ii's Stupid Menu  Patches/Rigs/GhostFingers.cs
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
using HarmonyLib;
using iiMenu.Core;
using UnityEngine;

namespace iiMenu.Patches.Rigs
{
    /// <summary>
    /// Every button in the game is pressed by the one trigger collider per hand that follows the index fingertip of your rig.
    /// While your rig is disabled that collider follows the fingertip of the ghost rig instead, so the rig left behind presses nothing.
    /// </summary>
    public class GhostFingers
    {
        public static bool enabled = true;

        private static bool Active => enabled && References.LocalRig != null && !References.LocalRig.enabled;

        // The followed transform itself stays the same, the chests in the game look for your rig through it
        [HarmonyPatch(typeof(TransformFollow), "LateUpdate")]
        public class FollowGhost
        {
            public static void Postfix(TransformFollow __instance)
            {
                GorillaTagger tagger = References.Tagger;
                if (tagger == null)
                    return;

                GameObject hand = __instance.gameObject;
                bool left = hand == tagger.leftHandTriggerCollider;
                if ((left || hand == tagger.rightHandTriggerCollider) && Active)
                {
                    GetFingertip(left, out Vector3 position, out Quaternion rotation);
                    __instance.transform.SetPositionAndRotation(position, rotation);
                }
            }
        }

        // The sound of a press comes from the hand of the rig, which can be too far away to hear
        [HarmonyPatch(typeof(VRRig), "PlayHandTapLocal")]
        public class TapAtGhost
        {
            public static bool Prefix(VRRig __instance, int audioClipIndex, bool isLeftHand, float tapVolume)
            {
                if (!__instance.isLocal || __instance != References.LocalRig || !Active)
                    return true;

                var materials = References.Player.materialData;
                if (audioClipIndex < 0 || audioClipIndex >= materials.Count)
                    return true;

                GTPlayer.MaterialData material = materials[audioClipIndex];
                AudioClip clip = material.overrideAudio ? material.audio : materials[0].audio;
                if (clip == null)
                    return true;

                GameObject finger = isLeftHand ? References.Tagger.leftHandTriggerCollider : References.Tagger.rightHandTriggerCollider;
                AudioSource.PlayClipAtPoint(clip, finger.transform.position, Mathf.Clamp01(tapVolume));
                return false;
            }
        }

        private static void GetFingertip(bool left, out Vector3 position, out Quaternion rotation)
        {
            VRRig ghost = Frontend.Settings.GhostRig;
            float scale = References.Player.scale;
            if (ghost != null && ghost.isActiveAndEnabled)
            {
                (left ? ghost.leftIndex : ghost.rightIndex).fingerBone3.GetPositionAndRotation(out position, out rotation);

                // The ghost rig is parked far away until its first frame is posed
                if ((position - References.HeadCollider.transform.position).sqrMagnitude < 9f * scale * scale)
                    return;
            }

            // Without a visible ghost rig, pose the hand and index finger the way the game does in VRMap.MapMine and VRMapIndex.MapMyFinger
            VRRig rig = References.LocalRig;
            VRMap hand = left ? rig.leftHand : rig.rightHand;
            VRMapIndex index = left ? rig.leftIndex : rig.rightIndex;
            Transform follower = References.Player.GetHandFollower(left);
            float curl = 0.1f * ControllerInputPoller.TriggerTouch(index.vrTargetNode) + 0.9f * ControllerInputPoller.TriggerFloat(index.vrTargetNode);

            rotation = follower.rotation * Quaternion.Euler(hand.trackingRotationOffset);
            position = follower.position + rotation * hand.trackingPositionOffset * scale;

            Transform palm = index.fingerBone1.parent;
            Step(palm, palm.localRotation, scale, ref position, ref rotation);
            Step(index.fingerBone1, Quaternion.Lerp(index.startingAngle1Quat, index.closedAngle1Quat, curl), scale, ref position, ref rotation);
            Step(index.fingerBone2, Quaternion.Lerp(index.startingAngle2Quat, index.closedAngle2Quat, curl), scale, ref position, ref rotation);
            Step(index.fingerBone3, Quaternion.Lerp(index.startingAngle3Quat, index.closedAngle3Quat, curl), scale, ref position, ref rotation);
        }

        private static void Step(Transform bone, Quaternion turn, float scale, ref Vector3 position, ref Quaternion rotation)
        {
            position += rotation * bone.localPosition * scale;
            rotation *= turn;
        }
    }
}
