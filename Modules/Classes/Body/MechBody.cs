/*
 * ii's Stupid Menu  Modules/Classes/Body/MechBody.cs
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

using UnityEngine;

namespace iiMenu.Modules.Classes.Body
{
    /// <summary>
    /// Where every gorilla of the mech goes. One hangs under the pilot as the chest, and one is bolted to each side
    /// of it as an arm: its back is the upper arm, and both of its own arms together are the forearm and claw.
    /// </summary>
    public static class MechBody
    {
        public const float Reach = UpperArm + Forearm;

        private const float UpperArm = 0.42f;
        private const float Forearm = 0.7f;
        private const float ChestDrop = 0.42f;
        private const float ShoulderWidth = 0.5f;
        private const float OpenClaw = 0.2f;
        private const float ClosedClaw = 0.04f;
        private const float WristRoll = 100f;

        private static Vector3 Side(bool left) => left ? Vector3.left : Vector3.right;

        /// <summary>The pilot's own arms hold on to the chest.</summary>
        public static void HoldOn(ref HumanBody.Rig pilot, Quaternion chest)
        {
            HumanBody.Arm Arm(HumanBody.Rig rig, bool left) => HumanBody.Reach(rig, left,
                rig.position + chest * (Side(left) * 0.3f + new Vector3(0f, -0.3f, 0.22f)),
                chest * Vector3.forward, Vector3.down, chest * (Side(left) + Vector3.back));

            pilot.left = Arm(pilot, true);
            pilot.right = Arm(pilot, false);
        }

        public static HumanBody.Rig Chest(Vector3 pilot, Quaternion rotation)
        {
            HumanBody.Rig rig = new HumanBody.Rig { position = pilot + rotation * Vector3.down * ChestDrop, rotation = rotation, head = HumanBody.TuckedHead };
            HumanBody.Arm Arm(bool left) => HumanBody.Reach(rig, left, Socket(rig, left), rotation * Side(left), rotation * Vector3.down, rotation * new Vector3(0f, 1f, -0.5f));

            rig.left = Arm(true);
            rig.right = Arm(false);
            return rig;
        }

        /// <summary>Where an arm of the mech is bolted on.</summary>
        public static Vector3 Socket(HumanBody.Rig chest, bool left) => chest.position + chest.rotation * Side(left) * ShoulderWidth;

        /// <summary>An arm of the mech that reaches for a point. The claw rolls with the wrist and closes with the grip.</summary>
        public static HumanBody.Rig Limb(HumanBody.Rig chest, bool left, Vector3 target, Quaternion wrist, float grip)
        {
            Vector3 socket = Socket(chest, left);
            Vector3 way = target - socket;
            float distance = Mathf.Clamp(way.magnitude, Forearm - UpperArm + 0.05f, Reach - 0.01f);
            way = way.sqrMagnitude < 0.0001f ? chest.rotation * Vector3.forward : way.normalized;

            Vector3 bend = Vector3.ProjectOnPlane(chest.rotation * (Side(left) * 0.7f + new Vector3(0f, -0.5f, -0.5f)), way).normalized;
            float along = (UpperArm * UpperArm + distance * distance - Forearm * Forearm) / (2f * distance);
            Vector3 elbow = socket + way * along + bend * Mathf.Sqrt(Mathf.Max(0f, UpperArm * UpperArm - along * along));
            Vector3 hand = socket + way * distance;

            Vector3 up = (elbow - socket).normalized;
            Vector3 forearm = (hand - elbow).normalized;
            HumanBody.Rig rig = new HumanBody.Rig
            {
                position = elbow,
                rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(forearm - bend * 0.3f, up), up),
                head = HumanBody.TuckedHead
            };

            Vector3 across = Vector3.ProjectOnPlane(rig.rotation * Vector3.right, forearm).normalized;
            float roll = Vector3.SignedAngle(across, Vector3.ProjectOnPlane(wrist * Vector3.right, forearm), forearm);
            across = Quaternion.AngleAxis(Mathf.Clamp(roll, -WristRoll, WristRoll), forearm) * across;

            float gap = Mathf.Lerp(OpenClaw, ClosedClaw, grip);
            rig.left = HumanBody.Reach(rig, true, hand - across * gap, forearm, across, -across);
            rig.right = HumanBody.Reach(rig, false, hand + across * gap, forearm, -across, across);
            return rig;
        }
    }
}
