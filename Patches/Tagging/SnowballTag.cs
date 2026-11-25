/*
 * ii's Stupid Menu  Patches/Tagging/SnowballTag.cs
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
using iiMenu.Extensions;
using iiMenu.Modules.Categories.Gamemode;
using UnityEngine;

namespace iiMenu.Patches.Tagging
{
    [HarmonyPatch(typeof(SlingshotProjectile), nameof(SlingshotProjectile.OnTriggerEnter))]
    public class SnowballTag
    {
        public static bool enabled;

        private static void Prefix(SlingshotProjectile __instance, Collider other)
        {
            if (!enabled || __instance.projectileOwner != NetworkSystem.Instance.LocalPlayer)
                return;

            VRRig target = other.GetComponentInParent<VRRig>();
            if (target != null && !target.IsLocal() && !target.IsTagged())
                Tag.SnowballTagPlayer(target);
        }
    }
}
