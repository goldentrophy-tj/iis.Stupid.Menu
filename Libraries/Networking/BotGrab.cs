/*
 * ii's Stupid Menu  Libraries/Networking/BotGrab.cs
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

using System.Collections.Generic;
using System.Linq;
using Photon.Pun;
using UnityEngine;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Controls;

namespace iiMenu.Libraries.Networking
{
    /// <summary>
    /// Pick up and throw bot physics, integrated on the main client.
    ///
    /// Gripping next to a bot holds that bot, and it follows the hand in position
    /// and rotation. On release the hand's velocity and spin become the throw, and
    /// gravity is integrated here each frame until the bot lands. Only the resulting
    /// absolute pose is sent to the bots, so the physics cost stays on the host and
    /// the bots just teleport to it.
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

        public sealed class Body
        {
            public int mode;
            public Vector3 position;
            public Quaternion rotation;
            internal Vector3 velocity, spin, offset;
            internal Quaternion turn;
            internal float airTime;
        }

        /// <summary>The bots of one transport, by slot.</summary>
        public sealed class Set
        {
            internal readonly Dictionary<int, int> actors = new Dictionary<int, int>();
            internal readonly Dictionary<int, Body> bodies = new Dictionary<int, Body>();
            internal string room;

            public bool Moving => bodies.Values.Any(b => b.mode != None);

            /// <summary>Which player in which room each slot is, 0 for a slot that can't be grabbed.</summary>
            public void SetBots(string roomName, int[] slotActors)
            {
                room = roomName;
                actors.Clear();
                for (int i = 0; i < slotActors.Length; i++)
                    if (slotActors[i] > 0)
                        actors[i] = slotActors[i];
            }

            public void Clear()
            {
                actors.Clear();
                bodies.Clear();
            }

            public int[] Modes() => Slots(b => b.mode);
            public Vector3[] Positions() => Slots(b => b.position);
            public Quaternion[] Rotations() => Slots(b => b.rotation);

            private T[] Slots<T>(System.Func<Body, T> get)
            {
                if (bodies.Count == 0) return null;
                T[] array = new T[bodies.Keys.Max() + 1];
                foreach (KeyValuePair<int, Body> body in bodies)
                    array[body.Key] = get(body.Value);
                return array;
            }
        }

        public static readonly Set Internal = new Set();
        public static readonly Set External = new Set();

        private class Hand
        {
            public Body body;
            public bool gripped;
            public Vector3 lastPosition, velocity, spin;
            public Quaternion lastRotation = Quaternion.identity;
        }

        // The middle of a rig is at its neck
        private const float StandHeight = 0.75f;
        private const float WallDistance = 0.3f;
        private const float MaxAirTime = 10f;
        private const float Reach = 0.6f;

        private static readonly Hand right = new Hand();
        private static readonly Hand left = new Hand();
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

            if (!InternalGrab) Internal.bodies.Clear();
            if (!ExternalGrab) External.bodies.Clear();

            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.1f);
            UpdateHand(right, References.RightHand, Controllers.rightGrab, dt);
            UpdateHand(left, References.LeftHand, Controllers.leftGrab, dt);

            foreach (Body body in Internal.bodies.Values.Concat(External.bodies.Values))
                if (body.mode == Airborne)
                    Fly(body, dt);
        }

        private static void UpdateHand(Hand hand, Transform transform, bool grip, float dt)
        {
            if (transform == null)
            {
                hand.body = null;
                return;
            }

            Vector3 position = transform.position;
            Quaternion rotation = transform.rotation;
            hand.velocity = Vector3.Lerp(hand.velocity, (position - hand.lastPosition) / dt, 0.5f);

            (rotation * Quaternion.Inverse(hand.lastRotation)).ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f)
                angle -= 360f;
            hand.spin = Vector3.Lerp(hand.spin, axis * (angle / dt), 0.5f);

            hand.lastPosition = position;
            hand.lastRotation = rotation;

            if (!grip)
            {
                if (hand.body != null)
                {
                    hand.body.mode = Airborne;
                    hand.body.airTime = 0f;
                    hand.body.velocity = hand.velocity * Mathf.Clamp(ThrowPower, 1, 20) / 10f;
                    hand.body.spin = hand.spin;
                    hand.body = null;
                }
            }
            else if (!hand.gripped)
                hand.body = Grab(position, rotation);
            hand.gripped = grip;

            if (hand.body != null)
            {
                hand.body.mode = Held;
                hand.body.position = position + rotation * hand.body.offset;
                hand.body.rotation = rotation * hand.body.turn;
            }
        }

        private static Body Grab(Vector3 position, Quaternion rotation)
        {
            float best = Reach * References.Player.scale;
            Set found = null;
            int slot = 0;
            VRRig target = null;

            foreach (Set set in new[] { Internal, External })
            {
                if (!(set == Internal ? InternalGrab : ExternalGrab) || !PhotonNetwork.InRoom || set.room != PhotonNetwork.CurrentRoom.Name)
                    continue;

                foreach (KeyValuePair<int, int> bot in set.actors)
                {
                    if (set.bodies.TryGetValue(bot.Key, out Body taken) && (taken == right.body || taken == left.body))
                        continue;

                    VRRig rig = PhotonNetwork.CurrentRoom.GetPlayer(bot.Value)?.VRRig();
                    if (rig == null)
                        continue;

                    float distance = Vector3.Distance(position, rig.transform.position - rig.transform.up * (0.3f * rig.scaleFactor));
                    if (distance > best)
                        continue;

                    best = distance;
                    found = set;
                    slot = bot.Key;
                    target = rig;
                }
            }

            if (found == null)
                return null;

            Quaternion inverse = Quaternion.Inverse(rotation);
            return found.bodies[slot] = new Body
            {
                offset = inverse * (target.transform.position - position),
                turn = inverse * target.transform.rotation
            };
        }

        private static void Fly(Body body, float dt)
        {
            body.airTime += dt;
            body.velocity.y -= Mathf.Clamp(Gravity, 1, 30) * 0.981f * dt;
            body.rotation = Quaternion.AngleAxis(body.spin.magnitude * dt, body.spin.normalized) * body.rotation;

            LayerMask mask = References.Player.locomotionEnabledLayers;
            if (Physics.Raycast(body.position, body.velocity, out RaycastHit wall, body.velocity.magnitude * dt + WallDistance, mask, QueryTriggerInteraction.Ignore) && wall.normal.y < 0.7f)
            {
                body.velocity = Vector3.Reflect(body.velocity, wall.normal) * 0.5f;
                body.spin *= 0.5f;
            }

            Vector3 next = body.position + body.velocity * dt;
            float drop = Mathf.Max(0f, body.position.y - next.y);
            if (body.velocity.y <= 0f && Physics.Raycast(new Vector3(next.x, body.position.y, next.z), Vector3.down, out RaycastHit floor, StandHeight + drop, mask, QueryTriggerInteraction.Ignore))
            {
                next.y = floor.point.y + StandHeight;
                body.velocity = new Vector3(body.velocity.x * 0.6f, body.velocity.y * -0.3f, body.velocity.z * 0.6f);
                body.spin *= 0.5f;
                if (body.velocity.magnitude < 1f)
                    body.mode = None;
            }

            body.position = next;
            if (body.airTime > MaxAirTime)
                body.mode = None;
        }
    }
}
