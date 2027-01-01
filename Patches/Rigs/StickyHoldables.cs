/*
 * ii's Stupid Menu  Patches/Rigs/StickyHoldables.cs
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
using System.Collections.Generic;
using System.Reflection;

namespace iiMenu.Patches.Rigs
{
    public class StickyHoldables
    {
        public static bool enabled;

        [HarmonyPatch]
        public class Docking
        {
            private static IEnumerable<MethodBase> TargetMethods() => new MethodBase[]
            {
                AccessTools.DeclaredMethod(typeof(TransferrableObject), nameof(TransferrableObject.DropItemCleanup)),
                AccessTools.DeclaredMethod(typeof(Slingshot), nameof(Slingshot.DropItemCleanup))
            };

            private static void Prefix(TransferrableObject __instance, out TransferrableObject.PositionState __state) =>
                __state = __instance.currentState;

            private static void Postfix(TransferrableObject __instance, TransferrableObject.PositionState __state)
            {
                if (enabled && (__state == TransferrableObject.PositionState.InLeftHand || __state == TransferrableObject.PositionState.InRightHand) && __instance.IsMyItem())
                    __instance.currentState = __state;
            }
        }

        [HarmonyPatch(typeof(TransferrableObject), nameof(TransferrableObject.OnRelease))]
        public class Release
        {
            private static void Prefix(TransferrableObject __instance, out TransferrableObject.InterpolateState __state) =>
                __state = __instance.interpState;

            // Letting go cancels the move into the hand, which would leave a kept item stuck halfway
            private static void Postfix(TransferrableObject __instance, TransferrableObject.InterpolateState __state)
            {
                if (enabled && __instance.InHand() && __instance.IsMyItem())
                    __instance.interpState = __state;
            }
        }
    }
}
