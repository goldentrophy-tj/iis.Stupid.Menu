/*
 * ii's Stupid Menu  Patches/Locomotion/LowFPSFix.cs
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
using UnityEngine;

namespace iiMenu.Patches.Locomotion
{
    [HarmonyPatch(typeof(GTPlayer), nameof(GTPlayer.StoreVelocities))]
    public class LowFPSFix
    {
        public static bool enabled;

        private const float LongFrame = 1.4f;
        private const float Hitch = 0.25f;

        private static readonly float[] durations = new float[32];
        private static float lastTime;

        // The game averages velocity over a number of frames, so the average reaches too far into the past at low FPS
        public static void Postfix(GTPlayer __instance)
        {
            Vector3[] history = __instance.velocityHistory;
            int size = history.Length;
            if (!enabled || __instance.debugMovement || size > durations.Length)
                return;

            int index = __instance.velocityIndex;
            float frame = __instance.tempRealTime - lastTime;
            lastTime = __instance.tempRealTime;
            durations[index] = frame;

            // The game counts frames over 0.1 seconds as 0.05 seconds, which makes their velocity too high
            if (frame > Hitch)
                history[index] = Vector3.zero;
            else if (frame > 0.1f)
                history[index] *= __instance.calcDeltaTime / frame;

            float normal = Time.fixedDeltaTime;
            bool slow = false;
            for (int i = 0; i < size; i++)
                slow |= durations[i] > normal * LongFrame;

            if (!slow)
                return;

            // Long frames hit peak hand speed more often, two extra frames keep jumps from getting faster than at full FPS
            float window = normal * (size + 2);
            float left = window;
            Vector3 total = Vector3.zero;
            for (int i = 0; i < size && left > 0f; i++)
            {
                int sample = (index - i + size) % size;
                float weight = Mathf.Min(durations[sample], left);
                total += history[sample] * weight;
                left -= weight;
            }

            __instance.averagedVelocity = total / (window - left);
        }
    }
}
