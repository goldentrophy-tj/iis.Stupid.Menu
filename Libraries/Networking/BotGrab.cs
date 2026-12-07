/*
 * ii's Stupid Menu  Libraries/Networking/BotGrab.cs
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
using iiMenu.Core;

namespace iiMenu.Libraries.Networking
{
    /// <summary>
    /// Pick up and throw bot physics, integrated on the main client.
    ///
    /// While the grab grip is held the bot cluster follows the right hand. On
    /// release the hand's velocity becomes the throw velocity, and gravity is
    /// integrated here each frame until the cluster lands. Only the resulting
    /// absolute position is sent to the bots, so the physics cost stays on the
    /// host and the bots just teleport to it.
    /// </summary>
    public static class BotGrab
    {
        public const int None = 0;
        public const int Held = 1;
        public const int Airborne = 2;

        public static bool InternalGrab;
        public static bool ExternalGrab;
        public static int ThrowPower = 10; // 1..20 -> 0.1x..2.0x hand speed
        public static int Gravity = 10;    // 1..30 -> scaled gravity

        public static int Mode { get; private set; }
        public static Vector3 Position { get; private set; }

        private static bool AnyEnabled => InternalGrab || ExternalGrab;

        private static Vector3 velocity;
        private static Vector3 lastHand;
        private static Vector3 handVel;
        private static float floorY;
        private static bool hasFloor;
        private static bool prevGrip;
        private static int lastFrame = -1;

        /// <summary>
        /// Advances the physics once per frame. Safe to call from more than one
        /// host tick: later calls in the same frame are ignored.
        /// </summary>
        public static void Tick()
        {
            if (lastFrame == Time.frameCount)
                return;
            lastFrame = Time.frameCount;

            if (!AnyEnabled || References.RightHand == null || References.InputPoller == null)
            {
                if (Mode != None) Reset();
                return;
            }

            Vector3 hand = References.RightHand.position;
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.1f);
            handVel = Vector3.Lerp(handVel, (hand - lastHand) / dt, 0.5f);
            lastHand = hand;

            bool grip = References.InputPoller.rightControllerGripFloat > 0.75f;

            if (grip)
            {
                Mode = Held;
                Position = hand;
                velocity = Vector3.zero;
                hasFloor = false;
            }
            else if (Mode == Held && prevGrip)
            {
                Mode = Airborne;
                velocity = handVel * Mathf.Clamp(ThrowPower, 1, 20) / 10f;
                floorY = GroundY(Position);
                hasFloor = true;
            }

            if (Mode == Airborne)
            {
                velocity.y -= Mathf.Clamp(Gravity, 1, 30) * 0.981f * dt;
                Position += velocity * dt;

                if (hasFloor && Position.y <= floorY)
                {
                    Position = new Vector3(Position.x, floorY, Position.z);
                    if (velocity.magnitude < 1f)
                    {
                        Mode = None;
                        velocity = Vector3.zero;
                    }
                    else
                    {
                        velocity = new Vector3(velocity.x * 0.45f, 0f, velocity.z * 0.45f);
                    }
                }
            }

            prevGrip = grip;
        }

        private static float GroundY(Vector3 from)
        {
            if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return from.y - 1f;
        }

        private static void Reset()
        {
            Mode = None;
            velocity = Vector3.zero;
            handVel = Vector3.zero;
            prevGrip = false;
            hasFloor = false;
        }
    }
}
