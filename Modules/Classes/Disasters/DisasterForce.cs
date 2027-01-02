/*
 * ii's Stupid Menu  Modules/Classes/Disasters/DisasterForce.cs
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

namespace iiMenu.Modules.Classes.Disasters
{
    /// <summary>The math that moves the player. Every step is the exact answer for its length, so a throw is the same at every frame rate.</summary>
    public static class DisasterForce
    {
        public const float Gravity = 9.8f, Terminal = 17f, Fastest = 26f;

        public static bool Good(float number) => number > -100000f && number < 100000f;
        public static bool Good(Vector3 way) => Good(way.x) && Good(way.y) && Good(way.z);

        /// <summary>Drag of moving air or water. Terminal is the speed of air from below that just holds a player up.</summary>
        public static Vector3 Flow(Vector3 velocity, Vector3 air, float delta, float terminal = Terminal)
        {
            Vector3 gap = air - velocity;
            float rate = Gravity / (terminal * terminal) * gap.magnitude * delta;
            return velocity + gap * (rate / (1f + rate));
        }

        /// <summary>Keeps what was added from going over the limit, without slowing down someone who was already faster.</summary>
        public static Vector3 Limit(Vector3 before, Vector3 after, float scale)
        {
            if (!Good(before))
                return Vector3.zero;
            if (!Good(after))
                return before;
            return Vector3.ClampMagnitude(after, Mathf.Max(before.magnitude, Fastest * Mathf.Clamp(scale, 0.4f, 2f)));
        }

        /// <summary>A vortex around an upright axis: round and round, in near the ground and up in the middle. Away is the way from the axis, height is 0 at the ground and 1 at the top.</summary>
        public static Vector3 Vortex(Vector3 away, float height, float core, float fastest)
        {
            away.y = 0f;
            float distance = away.magnitude, near = distance / Mathf.Max(core, 0.01f);
            Vector3 outward = distance > 0.001f ? away / distance : Vector3.zero;
            float turn = fastest * 2f * near / (1f + near * near);
            float pull = turn * Mathf.Lerp(1.15f, -0.3f, Mathf.Clamp01(height * 1.5f));
            float lift = fastest * 0.95f / (1f + 0.6f * near * near * near) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.95f, height)));
            return Vector3.Cross(outward, Vector3.up) * turn - outward * pull + Vector3.up * lift;
        }

        /// <summary>How hard a blast is at a distance, 1 close to it and 0 from its reach on.</summary>
        public static float Falloff(float distance, float reach)
        {
            float left = Mathf.Clamp01(1f - distance / Mathf.Max(reach, 0.01f));
            return left * left * (3f - 2f * left);
        }
    }
}
