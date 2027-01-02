/*
 * ii's Stupid Menu  Modules/Classes/Movement/CursorArm.cs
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

namespace iiMenu.Modules.Classes.Movement
{
    /// <summary>Where a hand led by the cursor goes. Positions are measured from the head, before the player's scale.</summary>
    public class CursorArm
    {
        public enum Phase { Idle, Reaching, Holding, Returning }

        public const float Shortest = 0.2f, Longest = 1f;
        // As fast as a hard real swing
        public const float MaxSpeed = 7f;
        private const float ReachSpeed = 15f, ReturnTime = 0.2f, Press = 0.15f, LostAfter = 0.1f, Grip = 0.005f;

        public Phase phase;
        public Vector3 offset;
        public float blend;
        private Vector3 from;
        private float radius, untouched, push;

        private static bool Finite(Vector3 value) => float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);

        /// <summary>The same rule the game uses for its own hand physics after a lag spike.</summary>
        public static float Delta(float seconds) => seconds > 0.1f ? 0.05f : Mathf.Max(0f, seconds);

        /// <summary>How far along the ray it leaves a ball around the head, or where it is closest to the head if it misses.</summary>
        public static float Exit(Vector3 origin, Vector3 direction, float radius)
        {
            float middle = -Vector3.Dot(origin, direction);
            float inside = radius * radius - (origin + direction * middle).sqrMagnitude;
            return middle + Mathf.Sqrt(Mathf.Max(0f, inside));
        }

        /// <summary>The closest the ray comes to the head, where looking for surfaces starts.</summary>
        public static float Nearest(Vector3 origin, Vector3 direction) => Mathf.Max(0f, -Vector3.Dot(origin, direction));

        public void Take(Vector3 hand)
        {
            phase = Phase.Reaching;
            offset = hand;
            untouched = LostAfter;
            push = 0f;
        }

        public void LetGo()
        {
            if (phase != Phase.Reaching && phase != Phase.Holding)
                return;
            phase = Phase.Returning;
            from = offset;
            blend = 0f;
        }

        public void Extend(float amount)
        {
            radius = Mathf.Clamp(radius + amount, Shortest, Longest);
            push = Mathf.Max(0f, push + amount);
        }

        /// <param name="surface">How far along the ray the first surface is.</param>
        public void Follow(Vector3 origin, Vector3 direction, float reach, float surface, bool touching, Vector3 touchPoint, Vector3 touchNormal, float delta)
        {
            float furthest = Exit(origin, direction, reach);
            float free = Mathf.Min(furthest, surface);
            float freeRadius = (origin + direction * free).magnitude;
            untouched = touching ? 0f : untouched + delta;
            // Starts on the surface, so taking the hand never pushes. After that it only gets longer while nothing is touched.
            if (phase == Phase.Reaching)
                radius = Mathf.Min(reach, freeRadius);
            else if (untouched >= LostAfter)
                radius = Mathf.Min(reach, Mathf.Max(radius, freeRadius + Grip));

            float along = Exit(origin, direction, Mathf.Min(radius, reach));
            float facing = Vector3.Dot(touchNormal, direction);
            // Sliding the cursor over a wall drags along it instead of leaving it on a curve
            if (untouched < LostAfter && facing < -0.05f)
            {
                float flat = Vector3.Dot(touchNormal, touchPoint - origin) / facing;
                // Leans in by a part of how far it slides, or the hand would leave the surface halfway
                flat += Press * (origin + direction * flat - touchPoint).magnitude / -facing;
                // On a floor the swing may push you up. On a wall it climbs, and only the scroll wheel pushes you off.
                bool floor = touchNormal.y > 0.5f;
                along = floor ? Mathf.Max(along, Mathf.Min(flat, furthest)) : Mathf.Clamp(flat + push, 0f, furthest);
                if (!floor)
                    radius = (origin + direction * along).magnitude;
            }
            push = Mathf.MoveTowards(push, 0f, MaxSpeed * delta);

            Vector3 target = Vector3.ClampMagnitude(origin + direction * along, reach);
            if (!Finite(target))
                return;
            offset = Vector3.MoveTowards(offset, target, (phase == Phase.Reaching ? ReachSpeed : MaxSpeed) * delta);
            if (phase == Phase.Reaching && offset == target)
                phase = Phase.Holding;
        }

        public void Return(Vector3 rest, float delta)
        {
            blend = Mathf.Min(1f, blend + delta / ReturnTime);
            offset = Vector3.Lerp(from, rest, Mathf.SmoothStep(0f, 1f, blend));
            if (blend >= 1f)
                phase = Phase.Idle;
        }
    }
}
