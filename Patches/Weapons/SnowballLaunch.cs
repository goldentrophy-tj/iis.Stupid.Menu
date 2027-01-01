/*
 * ii's Stupid Menu  Patches/Weapons/SnowballLaunch.cs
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

using HarmonyLib;
using iiMenu.Core;
using iiMenu.Extensions;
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

        // GrowingSnowballThrowable overrides PerformSnowballThrowAuthority, so patch both.
        private static IEnumerable<MethodBase> TargetMethods() => new MethodBase[]
        {
            AccessTools.Method(typeof(SnowballThrowable), "PerformSnowballThrowAuthority"),
            AccessTools.Method(typeof(GrowingSnowballThrowable), "PerformSnowballThrowAuthority"),
        };

        public static bool Prefix(SnowballThrowable __instance)
        {
            if (!enabled)
                return true;

            ProjectileEntry entry = GetAll()?.FirstOrDefault(e =>
            {
                e.Resolve();
                return (e.ThrowableLeft == __instance || e.ThrowableRight == __instance) && (e.Model == -1 || e.Model == __instance.randModelIndex);
            });
            if (entry == null)
                return true;

            bool leftHand = entry.ThrowableLeft == __instance;
            if (leftHand ? leftTrigger > 0.5f : rightTrigger > 0.5f)
                return true;

            Transform head = References.HeadCollider.transform;
            VRRig targetRig = Players.ActiveRigs
                .Where(rig => rig != null && !rig.isLocal)
                .OrderBy(rig => Vector3.Angle(head.forward, (rig.transform.position - head.position).normalized) + Vector3.Distance(head.position, rig.transform.position) * 0.1f)
                .FirstOrDefault();

            if (targetRig == null)
                return true;

            Vector3 position = __instance.transform.position;
            Vector3 velocity = SlingshotLaunch.CalcMinSpeed(position, targetRig, 0.5f);
            int size = __instance is GrowingSnowballThrowable growing ? growing.SizeLevel : -1;

            Projectile.SendProjectile(entry, position, velocity, null, size, null, leftHand ? ThrowableHand.Left : ThrowableHand.Right, true);
            __instance.LaunchSnowballLocal(position, velocity, __instance.transform.lossyScale.x, false, Color.white);
            __instance.SetSnowballActiveLocal(false);

            return false;
        }

        public static void Debug()
        {
            if (!enabled)
                return;

            SnowballThrowable left = Projectile.GetThrowableByHand(ThrowableHand.Left);
            SnowballThrowable right = Projectile.GetThrowableByHand(ThrowableHand.Right);

            bool leftHand = left != null && left.gameObject.activeSelf;
            if (!leftHand && (right == null || !right.gameObject.activeSelf))
                return;

            if (leftHand ? leftTrigger > 0.5f : rightTrigger > 0.5f)
                return;

            Transform head = References.HeadCollider.transform;
            VRRig targetRig = Players.ActiveRigs
                .Where(rig => rig != null && !rig.isLocal)
                .OrderBy(rig => Vector3.Angle(head.forward, (rig.transform.position - head.position).normalized) + Vector3.Distance(head.position, rig.transform.position) * 0.1f)
                .FirstOrDefault();

            if (targetRig == null)
                return;

            Visual.Visualize(PrimitiveType.Sphere, targetRig.headMesh.transform.position, Quaternion.identity, new Vector3(0.1f, 0.1f, 0.1f), Color.green, -91753, 0.1f);
        }
    }
}