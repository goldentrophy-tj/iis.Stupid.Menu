/*
 * ii's Stupid Menu  Patches/Tagging/ScoreboardLines.cs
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

namespace iiMenu.Patches.Tagging
{
    [HarmonyPatch(typeof(GorillaPlayerScoreboardLine), nameof(GorillaPlayerScoreboardLine.UpdatePlayerText))]
    public class ScoreboardLines
    {
        public static bool enabled;

        private static int GetPing(VRRig rig)
        {
            int ping = rig.GetPing();
            return ping <= 150 ? 5 : ping <= 300 ? 4 : ping <= 450 ? 3 : ping <= 600 ? 2 : 1;
        }

        public static void Postfix(GorillaPlayerScoreboardLine __instance)
        {
            if (enabled && __instance.linePlayer != null)
            {
                string targetName = Players.CleanPlayerName(__instance.linePlayer.NickName) + " ERR";
                try
                {
                    VRRig rig = __instance.linePlayer.VRRig();
                    targetName = $"{Players.CleanPlayerName(__instance.linePlayer.NickName)}<size=50> <sprite name=\"{rig.GetPlatform()}\"> <sprite name=\"Ping{GetPing(rig)}\">{rig.GetFPS()}</size>";
                }
                catch (System.Exception swallowed) { iiMenu.Core.Logs.Debug(swallowed); }
                __instance.playerNameVisible = targetName;
            }
        }
    }

    [HarmonyPatch(typeof(GorillaPlayerScoreboardLine), nameof(GorillaPlayerScoreboardLine.ReportPlayer))]
    public class ReportedLines
    {
        public static void Postfix(string PlayerID, GorillaPlayerLineButton.ButtonType buttonType)
        {
            foreach (GorillaPlayerScoreboardLine line in GorillaScoreboardTotalUpdater.allScoreboardLines)
            {
                if (line == null || line.linePlayer?.UserId != PlayerID)
                    continue;

                line.reportedCheating |= buttonType == GorillaPlayerLineButton.ButtonType.Cheating;
                line.reportedToxicity |= buttonType == GorillaPlayerLineButton.ButtonType.Toxicity;
                line.reportedHateSpeech |= buttonType == GorillaPlayerLineButton.ButtonType.HateSpeech;
                line.reportButton.isOn = true;
                line.reportButton.UpdateColor();
                GorillaScoreboardTotalUpdater.instance?.UpdateLineState(line);
            }
        }
    }
}
