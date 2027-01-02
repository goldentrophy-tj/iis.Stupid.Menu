/*
 * ii's Stupid Menu  Modules/Classes/Movement/MovePhysics.cs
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
    /// <summary>The math of Wingsuit and Wall Run, for a player of normal size. It gives the same result at any frame rate.</summary>
    public static class MovePhysics
    {
        /// <summary>The speed a wingsuit settles at with level arms.</summary>
        public const float Cruise = 9f;

        private const float SmallStep = 1f / 240f;
        private const float Wing = 20f / (Cruise * Cruise), Drag = 0.07f, LiftSlope = 4.7f, Plate = 1.2f, Fin = 0.13f;
        private const float Trim = -0.14f, StallStart = 0.26f, StallEnd = 0.42f, NoseDrop = 0.6f, Slack = 0.3f, Fastest = 50f;

        /// <param name="forward">Where the arms point, level with the ground.</param>
        /// <param name="pitch">In radians, up is positive.</param>
        /// <param name="bank">In radians, right is positive.</param>
        /// <param name="open">0 with folded arms and 1 with spread ones.</param>
        /// <returns>How much the wings are stalling, from 0 to 1.</returns>
        public static float Glide(ref Vector3 velocity, Vector3 forward, float pitch, float bank, float open, Vector3 gravity, float delta)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(delta / SmallStep));
            float step = delta / steps, stall = 0f;
            for (int i = 0; i < steps; i++)
            {
                Vector3 half = velocity + Air(velocity, forward, pitch, bank, open, gravity, out stall) * (step * 0.5f);
                velocity += Air(half, forward, pitch, bank, open, gravity, out stall) * step;
            }
            return stall * open;
        }

        private static Vector3 Air(Vector3 velocity, Vector3 forward, float pitch, float bank, float open, Vector3 gravity, out float stall)
        {
            stall = 0f;
            float speed = velocity.magnitude;
            if (speed < 0.01f || open <= 0f)
                return gravity;
            Vector3 way = velocity / speed, right = Vector3.Cross(Vector3.up, forward);
            float pressure = Wing * open * speed * Mathf.Min(speed, Fastest);

            float chord = Trim + pitch, attack = chord - Climb(way, forward);
            // Without air over it the nose falls, which is what gets you out of a stall again
            if (attack > StallStart)
                chord -= (attack - StallStart) * NoseDrop;
            Vector3 normal = Vector3.up * Mathf.Cos(chord) - forward * Mathf.Sin(chord);
            normal = normal * Mathf.Cos(bank) + right * Mathf.Sin(bank);

            float into = -Vector3.Dot(way, normal), angle = Mathf.Asin(Mathf.Clamp(into, -1f, 1f)), size = Mathf.Abs(angle);
            stall = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(StallStart, StallEnd, size));
            float lift = Mathf.Lerp(Mathf.Min(LiftSlope * Mathf.Sin(size), Plate), Plate * Mathf.Sin(size), stall);

            // Cloth that gets wind from above folds, so spread arms don't stop you from jumping
            if (angle < 0f)
                lift *= Slack;

            // The body turns the nose into the wind, so you end up flying where your arms point
            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z), side = Vector3.Cross(Vector3.up, flat);
            float turn = Mathf.Clamp(Vector3.Dot(flat, right), -Fastest, Fastest) * -Fin * open;

            return gravity + normal * (pressure * lift * Mathf.Sign(angle)) - way * (pressure * Drag) + side * turn;
        }

        private static float Climb(Vector3 way, Vector3 forward) => Mathf.Atan2(way.y, Mathf.Max(Vector3.Dot(way, forward), 0.01f));

        private const float Settle = 2.6f, Hold = 9f, Tire = 0.07f;
        public const float RunGap = 0.45f;

        /// <summary>Keeps you at the wall and lets you slide down, slowly at first and faster the longer you run.</summary>
        public static void Run(ref Vector3 velocity, Vector3 normal, float gap, float seconds, float delta)
        {
            Vector3 along = Vector3.ProjectOnPlane(velocity, normal);
            along.y = 0f;
            along *= Mathf.Exp(-Tire * delta);

            const float first = 0.25f, more = 0.55f;
            // The slide speed keeps growing, and this is the exact result of following it
            float slide(float time) => -(first + more * (time - 1f / Settle));
            float fall = slide(seconds + delta) + (velocity.y - slide(seconds)) * Mathf.Exp(-Settle * delta);

            float pull = (RunGap - gap) * (1f - Mathf.Exp(-Hold * delta)) / delta;
            velocity = along + Vector3.up * fall + new Vector3(normal.x, 0f, normal.z).normalized * Mathf.Clamp(pull, -2f, 2f);
        }
    }
}
