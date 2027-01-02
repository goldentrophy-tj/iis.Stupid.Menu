/*
 * ii's Stupid Menu  Modules/Classes/Disasters/DisasterPlayer.cs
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

using iiMenu.Modules.Classes.Challenge;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Disasters
{
    /// <summary>Everything that disasters do to your own body. Nobody else is ever moved.</summary>
    public static class DisasterPlayer
    {
        private const float HoldSpeed = 15f, GripHoldSpeed = 24f, ThrownSeconds = 15f, LostSeconds = 2.5f;

        public static bool Disabled, Ragdolls;

        /// <summary>0 behind a wall or inside, 1 out in the open. Smooth.</summary>
        public static float Exposed { get; private set; } = 1f;
        /// <summary>1 with nothing over your head.</summary>
        public static float Open { get; private set; } = 1f;
        /// <summary>The wind where you are after walls and roofs, in meters per second.</summary>
        public static Vector3 Wind { get; private set; }

        private static float exposedGoal = 1f, openGoal = 1f, lookAt, slipUntil, thrownUntil, fellAt, safeAt, buzzAt;
        private static Vector3 safe, kick;
        private static bool hasSafe;

        /// <summary>False while something else holds you, or when it would be unfair in a legal build.</summary>
        public static bool Moves
        {
            get
            {
#if LEGAL || LEGAL_DEBUG
                if (ChallengeEffects.PublicGame)
                    return false;
#endif
                return !Disabled && ToyPlayer.Ready && !ToyPlayer.InSpace && !References.Rigidbody.isKinematic;
            }
        }

        public static void Reset()
        {
            Exposed = Open = exposedGoal = openGoal = 1f;
            Wind = kick = Vector3.zero;
            hasSafe = false;
            lookAt = slipUntil = thrownUntil = fellAt = safeAt = 0f;
        }

        /// <summary>Call before the hands are worked out, so a slip counts in the same frame.</summary>
        public static void Update(float delta)
        {
            if (!ToyPlayer.Ready)
                return;
            if (Time.time > lookAt)
            {
                lookAt = Time.time + 0.1f;
                Look();
            }
            Exposed = Mathf.MoveTowards(Exposed, exposedGoal, delta * 3f);
            Open = Mathf.MoveTowards(Open, openGoal, delta * 3f);
            if (!Moves)
                return;
            if (Time.time < slipUntil)
                References.Player.SetMaximumSlipThisFrame();
            Recover();
        }

        private static void Look()
        {
            Vector3 head = ToyPlayer.Head;
            float scale = ToyPlayer.Scale;
            float roof = Physics.Raycast(head, Vector3.up, out RaycastHit above, 30f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? above.distance : 99f;
            openGoal = Mathf.InverseLerp(2f, 30f, roof);
            Vector3 from = -Wind;
            from.y = 0f;
            if (from.sqrMagnitude < 1f)
            {
                exposedGoal = Mathf.Lerp(0.4f, 1f, openGoal);
                return;
            }
            from.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, from) * (0.5f * scale);
            float clear = 0f;
            for (int i = -1; i <= 1; i++)
                clear += Physics.Raycast(head + side * i, from, out RaycastHit wall, 8f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? wall.distance / 8f * 0.6f : 1f;
            exposedGoal = clear / 3f * Mathf.Lerp(0.5f, 1f, openGoal);
        }

        public static void FixedStep(List<Disaster> disasters, float delta)
        {
            Vector3 head = ToyPlayer.Ready ? ToyPlayer.Head : Vector3.zero, air = Vector3.zero;
            foreach (Disaster one in disasters)
                air += one.Wind(head);
            if (!DisasterForce.Good(air))
                air = Vector3.zero;
            Wind = air;
            if (!Moves)
            {
                kick = Vector3.zero;
                return;
            }

            // An open spot behind a wall still gets what goes up or comes around it
            air = new Vector3(air.x * Exposed, air.y * Mathf.Lerp(Open, 1f, 0.15f) * Mathf.Lerp(Exposed, 1f, 0.4f), air.z * Exposed);
            Rigidbody body = References.Rigidbody;
            Vector3 before = body.linearVelocity, after = before;
            float speed = air.magnitude;
            if (speed > 1f)
                after = Vector3.Lerp(after, DisasterForce.Flow(after, air, delta), Mathf.InverseLerp(1f, 5f, speed));
            bool grips = ToyPlayer.Grip(true) || ToyPlayer.Grip(false);
            if (speed > (grips ? GripHoldSpeed : HoldSpeed))
                Slip(0.15f);
            foreach (Disaster one in disasters)
                after = one.Push(after, delta);
            after += kick;
            kick = Vector3.zero;
            after = DisasterForce.Limit(before, after, ToyPlayer.Scale);
            if (after == before)
                return;
            body.linearVelocity = after;
            float change = (after - before).magnitude / Mathf.Max(delta, 0.001f);
            if (change > 6f && Time.time > buzzAt)
            {
                buzzAt = Time.time + 0.1f;
                float buzz = Mathf.Clamp01(change / 60f);
                ToyPlayer.Vibrate(true, buzz, 0.1f);
                ToyPlayer.Vibrate(false, buzz, 0.1f);
            }
            if (change > 8f)
                thrownUntil = Time.time + ThrownSeconds;
        }

        /// <summary>Makes your hands lose their hold for a moment.</summary>
        public static void Slip(float seconds)
        {
            slipUntil = Mathf.Max(slipUntil, Time.time + seconds);
            thrownUntil = Time.time + ThrownSeconds;
        }

        /// <summary>One hard push, in meters per second. It takes you off the ground.</summary>
        public static void Kick(Vector3 velocity, float slip = 0.35f)
        {
            if (!Moves || !DisasterForce.Good(velocity))
                return;
            kick = Vector3.ClampMagnitude(kick + velocity, DisasterForce.Fastest);
            if (velocity.magnitude < 2f)
                return;
            Slip(slip);
            References.Player.ApplyKnockback(Vector3.up, 0f, true);
        }

        public static void Shake(Vector3 from, float strength, float reach)
        {
            if (!Disabled)
                ToyWorld.Shake(from, strength, reach);
        }

        /// <summary>A blast that throws you away from it. A wall in between takes most of it. Returns how hard it was, from 0 to 1.</summary>
        public static float Blast(Vector3 from, float speed, float reach, float fallSeconds = 0f)
        {
            if (!ToyPlayer.Ready)
                return 0f;
            Vector3 away = ToyPlayer.Head - from;
            float hard = DisasterForce.Falloff(away.magnitude, reach);
            if (hard > 0f && Physics.Raycast(from + Vector3.up * 0.3f, away, away.magnitude - 0.3f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                hard *= 0.3f;
            if (hard < 0.02f)
                return 0f;
            Kick((away.normalized + Vector3.up * 0.5f).normalized * (speed * hard));
            if (Ragdolls && Moves && fallSeconds > 0f && hard > 0.35f)
                ToyPlayer.Fall(fallSeconds);
            return hard;
        }

        // Whoever is blown out of the map comes back to where they last stood
        private static void Recover()
        {
            if (Time.time < safeAt)
                return;
            safeAt = Time.time + 0.25f;
            Vector3 head = ToyPlayer.Head;
            bool floor = Physics.Raycast(head, Vector3.down, out RaycastHit hit, 120f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            if (floor)
            {
                fellAt = 0f;
                if (hit.distance < 2f * ToyPlayer.Scale && ToyPlayer.Velocity.sqrMagnitude < 36f)
                {
                    safe = head;
                    hasSafe = true;
                }
                return;
            }
            if (Time.time > thrownUntil || !hasSafe)
                return;
            if (fellAt == 0f)
                fellAt = Time.time;
            else if (Time.time > fellAt + LostSeconds)
            {
                fellAt = 0f;
                ToyPlayer.Carry(safe, Vector3.zero);
            }
        }
    }
}
