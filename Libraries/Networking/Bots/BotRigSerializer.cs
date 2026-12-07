/*
 * ii's Stupid Menu  Libraries/Networking/Bots/BotRigSerializer.cs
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

using UnityEngine;

namespace iiMenu.Libraries.Networking.Bots
{
    /// <summary>
    /// Builds the serialized VRRig body for a headless in-process bot.
    ///
    /// A bot has no real VRRig to serialize, so its network body is assembled by
    /// hand. This reuses the game's own BitPackUtils (from the referenced
    /// Assembly-CSharp), so the packed values match the live client exactly — the
    /// JS engine had to reimplement these; here they come straight from the game.
    ///
    /// Field order mirrors VRRig.OnSerializeWrite: headRotation, rotation,
    /// usingNewIK, rightHandLong, leftHandLong, position, handPosition,
    /// packedFields, packedCompetitiveData.
    /// </summary>
    public static class BotRigSerializer
    {
        /// <summary>
        /// Packs one bot body at a world position facing a yaw. Bones are placed at
        /// fixed neutral offsets around the body so the rig reads as a normal idle
        /// player, not a T-pose or a collapsed pile.
        /// </summary>
        public static object[] BuildBody(Vector3 position, float yawDegrees, bool justTeleported = false)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDegrees, 0f);

            int headRotation = BitPackUtils.PackQuaternionForNetwork(rot);
            int bodyRotation = headRotation;
            long rightHand = BitPackUtils.PackHandPosRotForNetwork(new Vector3(0.18f, 0.9f, 0.15f), rot);
            long leftHand = BitPackUtils.PackHandPosRotForNetwork(new Vector3(-0.18f, 0.9f, 0.15f), rot);
            long packedPos = BitPackUtils.PackWorldPosForNetwork(position);

            // bit 8 (256) is the just-teleported flag; mirrors VRRig.SerializeWriteShared.
            int packedFields = justTeleported ? 256 : 0;

            return new object[]
            {
                headRotation,
                bodyRotation,
                true,              // usingNewIK
                bodyRotation,
                (short)0,          // leftUpperArmRotation
                (short)0,          // rightUpperArmRotation
                rightHand,
                leftHand,
                packedPos,
                (int)0,            // handPosition
                packedFields,
                (long)0            // packedCompetitiveData
            };
        }

        /// <summary>Unpacks a body's world position (index 8 of the serialized array).</summary>
        public static bool TryGetPosition(object[] body, out Vector3 position)
        {
            position = Vector3.zero;
            if (body == null || body.Length < 9 || !(body[8] is long packed))
                return false;
            position = BitPackUtils.UnpackWorldPosFromNetwork(packed);
            return true;
        }
    }
}
