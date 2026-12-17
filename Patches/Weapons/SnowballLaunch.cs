/*
 * ii's Stupid Menu  Patches/Weapons/SnowballLaunch.cs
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
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Entities;
using iiMenu.Modules.Categories;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Libraries.Entities.ThrowableProjectiles;

namespace iiMenu.Patches.Weapons
{
    [HarmonyPatch]
    public class SnowballLaunch
    {
        public static bool enabled;

        // GrowingSnowballThrowable overrides LaunchSnowballLocal, so patch both; it is the local launch that spawns the visible projectile.
        private static IEnumerable<MethodBase> TargetMethods() => new MethodBase[]
        {
            AccessTools.Method(typeof(SnowballThrowable), "LaunchSnowballLocal", new[] { typeof(Vector3), typeof(Vector3), typeof(float), typeof(bool), typeof(Color) }),
            AccessTools.Method(typeof(GrowingSnowballThrowable), "LaunchSnowballLocal", new[] { typeof(Vector3), typeof(Vector3), typeof(float), typeof(bool), typeof(Color) }),
        };

        public static void Prefix(SnowballThrowable __instance, Vector3 location, ref Vector3 velocity)
        {
            if (!enabled)
                return;

            ProjectileEntry entry = GetAll()?.FirstOrDefault(e => e.ThrowableLeft == __instance || e.ThrowableRight == __instance);
            bool leftHand = entry != null && entry.ThrowableLeft == __instance;
            if (entry != null && (leftHand ? leftTrigger > 0.5f : rightTrigger > 0.5f))
                return;

            Transform head = References.HeadCollider.transform;
            VRRig targetRig = Players.ActiveRigs
                .Where(rig => rig != null && !rig.isLocal)
                .OrderBy(rig => Vector3.Angle(head.forward, (rig.transform.position - head.position).normalized) + Vector3.Distance(head.position, rig.transform.position) * 0.1f)
                .FirstOrDefault();

            if (targetRig == null)
                return;

            velocity = SlingshotLaunch.CalcMinSpeed(location, targetRig);
        }
    }
}