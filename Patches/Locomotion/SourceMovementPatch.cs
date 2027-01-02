/*
 * ii's Stupid Menu  Patches/Locomotion/SourceMovementPatch.cs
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

using iiMenu.Modules.Classes.Body;
using iiMenu.Modules.Classes.Builders;
using iiMenu.Modules.Classes.Gels;
using iiMenu.Modules.Classes.Movement;
using GorillaLocomotion;
using HarmonyLib;
using iiMenu.Modules.Classes;

namespace iiMenu.Patches.Locomotion
{
    [HarmonyPatch(typeof(GTPlayer), "LateUpdate")]
    public class SourceMovementPatch
    {
        public static bool enabled;
        private static bool held;

        private static readonly AccessTools.FieldRef<GTPlayer, GTPlayer.HandState> LeftHand = AccessTools.FieldRefAccess<GTPlayer, GTPlayer.HandState>("leftHand");
        private static readonly AccessTools.FieldRef<GTPlayer, GTPlayer.HandState> RightHand = AccessTools.FieldRefAccess<GTPlayer, GTPlayer.HandState>("rightHand");

        public static void Prefix(GTPlayer __instance)
        {
            bool hold = enabled || HumanRig.HoldsHands || LucyGhost.Floating || WallRun.Running || Builds.Riding || PaintGels.Launching;
            if (hold || held)
                Set(__instance, hold);
            held = hold;
        }

        public static void Release()
        {
            if (GTPlayer.Instance != null)
                Set(GTPlayer.Instance, false);
        }

        private static void Set(GTPlayer player, bool holding)
        {
            LeftHand(player).isHolding = holding;
            RightHand(player).isHolding = holding;
        }
    }
}
