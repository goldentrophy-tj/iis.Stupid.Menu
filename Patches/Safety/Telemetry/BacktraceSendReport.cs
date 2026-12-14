/*
 * ii's Stupid Menu  Patches/Safety/Telemetry/BacktraceSendReport.cs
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

using Backtrace.Unity;
using HarmonyLib;
using static iiMenu.Patches.PatchHandler;

namespace iiMenu.Patches.Safety.Telemetry
{
    /// <summary>
    /// Stops Backtrace crash uploads. SendReport is the one stable method every live report funnels
    /// through (all three Send overloads and unhandled-exception reports), so blocking here is reliable
    /// and does not depend on a compiler-generated lambda name that changes between builds.
    /// </summary>
    [PatchOnAwake]
    [HarmonyPatch(typeof(BacktraceClient), "SendReport")]
    public class BacktraceSendReport
    {
        private static bool Prefix() =>
            !TelemetryPatches.enabled;
    }
}