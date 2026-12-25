/*
 * ii's Stupid Menu  Patches/Safety/AntiCheat/SendReport.cs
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
using Photon.Pun;
using iiMenu.Libraries.Interface;
using UnityEngine;
using static iiMenu.Patches.PatchHandler;

namespace iiMenu.Patches.Safety.AntiCheat
{
    [SecurityPatch]
    [HarmonyPatch(typeof(MonkeAgent), nameof(MonkeAgent.SendReport))]
    public class SendReport
    {
        public static bool AntiCheatSelf;
        public static bool AntiCheatAll;
        public static bool AntiCheatReasonHide;
        public static bool AntiACReport;
        public static bool AntiReportQuit;
        public static bool AllowReports;

        private static bool Prefix(string susReason, string susId, string susNick)
        {
            if (susReason.ToLower() == "empty rig")
                return false;

            Libraries.Core.MovementRecorder.Flag(susId);

            if (AntiReportQuit && susId == PhotonNetwork.LocalPlayer.UserId)
                Application.Quit();

            if ((AntiCheatSelf && susId == PhotonNetwork.LocalPlayer.UserId || AntiCheatAll) && Modules.Categories.Safety.AntiCheat.ShouldNotify(susId))
            {
                if (susId == PhotonNetwork.LocalPlayer.UserId)
                    Notifications.SendFormat("green", "ANTI-CHEAT", $"You have been reported for {(AntiCheatReasonHide ? "hidden reason" : susReason)}.");
                else
                {
                    if (AntiCheatAll)
                        Notifications.SendFormat("green", "ANTI-CHEAT", $"{susNick} was reported for {(AntiCheatReasonHide ? "hidden reason" : susReason)}.");
                }
            }

            if (AntiACReport)
            {
                Modules.Categories.Safety.AntiReportFRT(PhotonNetwork.LocalPlayer);
                Notifications.Clear();
                Notifications.SendFormat("purple", "ANTI-REPORT", "The anti cheat attempted to report you, you have been disconnected.");
            }

            return AllowReports;
        }
    }
}
