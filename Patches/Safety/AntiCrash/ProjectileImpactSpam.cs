/*
 * ii's Stupid Menu  Patches/Safety/AntiCrash/ProjectileImpactSpam.cs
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

using HarmonyLib;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace iiMenu.Patches.Safety.AntiCrash
{
    [HarmonyPatch]
    public class ProjectileImpactSpam
    {
        private const int MaxImpactsPerFrame = 2;
        private static int impactFrame;
        private static int impactsThisFrame;

        public static IEnumerable<MethodBase> TargetMethods()
        {
            string[] names = { "OnCollisionEnter", "OnCollisionStay", "OnTriggerEnter", "SpawnImpactEffect" };
            foreach (string name in names)
            {
                MethodBase method = AccessTools.Method(typeof(SlingshotProjectile), name);
                if (method != null)
                    yield return method;
            }
        }

        public static bool Prefix(SlingshotProjectile __instance, MethodBase __originalMethod)
        {
            if (!AntiCrashPatches.enabled)
                return true;

            if (__instance.particleLaunched && __instance.isDeactivating)
                return false;

            if (__originalMethod.Name != "SpawnImpactEffect")
                return true;

            if (impactFrame != Time.frameCount)
            {
                impactFrame = Time.frameCount;
                impactsThisFrame = 0;
            }

            return ++impactsThisFrame <= MaxImpactsPerFrame;
        }
    }
}
