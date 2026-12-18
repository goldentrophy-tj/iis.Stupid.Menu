/*
 * ii's Stupid Menu  Patches/Safety/AntiCheat/NoCalibrationCube.cs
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

using GorillaNetworking;
using HarmonyLib;
using static iiMenu.Patches.PatchHandler;

namespace iiMenu.Patches.Safety.AntiCheat
{
    // CalibrationCube scans every loaded assembly from Start (via OnCollisionExit(null)) and leaves
    // GorillaComputer.includeUpdatedServerSynchTest flagged when it sees an unexpected one. Patched on
    // awake so the scan never runs, while Awake/RecalibrateSize stay intact so height calibration
    // still works.
    [SecurityPatch]
    [PatchOnAwake]
    [HarmonyPatch(typeof(CalibrationCube))]
    public class NoCalibrationCube
    {
        [HarmonyPatch(nameof(CalibrationCube.Start))]
        [HarmonyPrefix]
        private static bool StartPrefix() =>
            false;

        [HarmonyPatch(nameof(CalibrationCube.OnCollisionExit))]
        [HarmonyPrefix]
        private static bool OnCollisionExitPrefix()
        {
            if (GorillaComputer.instance != null)
                GorillaComputer.instance.includeUpdatedServerSynchTest = 0;
            return false;
        }

        [HarmonyPatch(nameof(CalibrationCube.OnCollisionEnter))]
        [HarmonyPrefix]
        private static bool OnCollisionEnterPrefix() =>
            false;

        [HarmonyPatch(nameof(CalibrationCube.OnTriggerEnter))]
        [HarmonyPrefix]
        private static bool OnTriggerEnterPrefix() =>
            false;

        [HarmonyPatch(nameof(CalibrationCube.OnTriggerExit))]
        [HarmonyPrefix]
        private static bool OnTriggerExitPrefix() =>
            false;
    }

    // Belt and suspenders: force the flag clean at the moment the request is built, in case the
    // prefab default is nonzero and the scan never ran to reset it.
    [SecurityPatch]
    [PatchOnAwake]
    [HarmonyPatch(typeof(GorillaServer), nameof(GorillaServer.ReturnCurrentVersion))]
    public class NoCalibrationSignal
    {
        private static void Prefix(ReturnCurrentVersionRequest request)
        {
            if (request != null)
                request.UpdatedSynchTest = 0;
        }
    }
}
