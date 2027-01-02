/*
 * ii's Stupid Menu  Patches/Terms/TermsOfService.cs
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
using System.Threading.Tasks;

namespace iiMenu.Patches.Terms
{
    public class TermsOfService
    {
        public const string ButtonName = "Accept TOS";
        public static bool enabled;

        [HarmonyPatch(typeof(LegalAgreements), nameof(LegalAgreements.Update))]
        public class Update
        {
            private static bool Prefix(LegalAgreements __instance)
            {
                if (enabled)
                {
                    References.InputPoller.leftControllerPrimary2DAxis.y = -1f;
                    __instance.scrollSpeed = 10f;
                    __instance._maxScrollSpeed = 10f;
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(ModIOTermsOfUse_v1), nameof(ModIOTermsOfUse_v1.PostUpdate))]
        public class PostUpdateModIO
        {
            private static bool Prefix(ModIOTermsOfUse_v1 __instance)
            {
                if (enabled)
                {
                    __instance.TurnPage(999);
                    References.InputPoller.leftControllerPrimary2DAxis.y = -1f;
                    __instance.holdTime = 0.1f;
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(AgeSlider), nameof(AgeSlider.PostUpdate))]
        public class PostUpdateAgeSlider
        {
            private static bool Prefix(AgeSlider __instance)
            {
                if (enabled)
                {
                    __instance._currentAge = 21;
                    __instance.holdTime = 0.1f;
                    return false;
                }
                return true;
            }
        }

        [HarmonyPatch(typeof(PrivateUIRoom), nameof(PrivateUIRoom.StartOverlay))]
        public class StartOverlay
        {
            private static bool Prefix() =>
                !enabled;
        }

        // Closing an overlay that was never opened would give the headset camera layers that were never saved
        [HarmonyPatch(typeof(PrivateUIRoom), nameof(PrivateUIRoom.StopOverlay))]
        public class StopOverlay
        {
            private static bool Prefix() =>
                PrivateUIRoom.GetInOverlay();
        }

        [HarmonyPatch(typeof(KIDManager), nameof(KIDManager.UseKID))]
        public class UseKID
        {
            private static bool Prefix(ref Task<bool> __result)
            {
                if (!enabled)
                    return true;

                __result = Task.FromResult(false);
                return false;
            }
        }
    }
}
