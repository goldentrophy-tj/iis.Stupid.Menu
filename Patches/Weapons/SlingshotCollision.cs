/*
 * ii's Stupid Menu  Patches/Weapons/SlingshotCollision.cs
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
using System;
using UnityEngine;

namespace iiMenu.Patches.Weapons
{
    [HarmonyPatch(typeof(SlingshotProjectile), nameof(SlingshotProjectile.OnCollisionEnter))]
    public class SlingshotCollision
    {
        public static event Action<SlingshotProjectile, Collision> OnCollisionEnterEvent;

        private static void Prefix(SlingshotProjectile __instance, Collision collision)
        {
            if (__instance != null && !__instance.dontDestroyOnHit && __instance.particleLaunched)
                OnCollisionEnterEvent?.Invoke(__instance, collision);
        }
    }
}
