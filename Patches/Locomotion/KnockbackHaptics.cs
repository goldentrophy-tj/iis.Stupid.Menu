/*
 * ii's Stupid Menu  Patches/Locomotion/KnockbackHaptics.cs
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

using iiMenu.Modules.Classes.Haptics;
using GorillaLocomotion;
using HarmonyLib;
using iiMenu.Modules.Classes;
using UnityEngine;

namespace iiMenu.Patches.Locomotion
{
    [HarmonyPatch(typeof(GTPlayer), nameof(GTPlayer.ApplyKnockback))]
    public class KnockbackHaptics
    {
        public static void Postfix(Vector3 direction, float speed, bool __runOriginal)
        {
            if (__runOriginal)
                HapticSuit.Launched(direction * speed);
        }
    }

    [HarmonyPatch(typeof(GTPlayer), nameof(GTPlayer.DoLaunch))]
    public class LaunchHaptics
    {
        public static void Postfix(Vector3 velocity, bool __runOriginal)
        {
            if (__runOriginal)
                HapticSuit.Launched(velocity);
        }
    }
}
