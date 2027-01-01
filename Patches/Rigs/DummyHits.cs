/*
 * ii's Stupid Menu  Patches/Rigs/DummyHits.cs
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

using GorillaGameModes;
using HarmonyLib;
using iiMenu.Modules.Classes;
using UnityEngine;

namespace iiMenu.Patches.Rigs
{
    /// <summary>Shows on a test dummy what the game would send to a real player.</summary>
    public class DummyHits
    {
        [HarmonyPatch(typeof(GameMode), nameof(GameMode.ReportTag), typeof(NetPlayer))]
        public class ReportTag
        {
            public static bool Prefix(NetPlayer player)
            {
                TestDummy dummy = DummyRig.Of(player);
                dummy?.Tag();
                return dummy == null;
            }
        }

        [HarmonyPatch(typeof(RoomSystem), nameof(RoomSystem.LaunchPlayer))]
        public class LaunchPlayer
        {
            public static bool Prefix(NetPlayer player, Vector3 velocity)
            {
                TestDummy dummy = DummyRig.Of(player);
                dummy?.Knock(dummy.Center, velocity);
                return dummy == null;
            }
        }

        [HarmonyPatch(typeof(RoomSystem), nameof(RoomSystem.HitPlayer))]
        public class HitPlayer
        {
            public static bool Prefix(NetPlayer player, Vector3 direction, float strength)
            {
                TestDummy dummy = DummyRig.Of(player);
                dummy?.Knock(dummy.Center, direction.normalized * strength);
                return dummy == null;
            }
        }

        // The game would tell everyone about the splash. The dummy takes the hit from its own trigger
        [HarmonyPatch(typeof(SlingshotProjectile), nameof(SlingshotProjectile.OnTriggerEnter))]
        public class Projectile
        {
            public static bool Prefix(SlingshotProjectile __instance, Collider other)
            {
                if (TestDummy.Standing.Count == 0 || other.GetComponentInParent<TestDummy>() == null)
                    return true;
                if (__instance.particleLaunched)
                    __instance.Deactivate();
                return false;
            }
        }
    }
}
