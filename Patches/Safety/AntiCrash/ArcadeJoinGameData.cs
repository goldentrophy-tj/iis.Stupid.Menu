/*
 * ii's Stupid Menu  Patches/Safety/AntiCrash/ArcadeJoinGameData.cs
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

using System;
using HarmonyLib;
using Photon.Pun;

namespace iiMenu.Patches.Safety.AntiCrash
{
    // Crash: a spoofed master sends an anchorFrameTimestamp ~2e9 frames in the past,
    // so JoinGameInProgress catches up ~2 billion frames on the main thread and freezes.
    [HarmonyPatch(typeof(ArcadeMachine), "ArcadeGame_JoinGameData_RPC")]
    public class ArcadeJoinGameData
    {
        public static bool Prefix(double anchorFrameTimestamp) =>
            Math.Abs(PhotonNetwork.Time - anchorFrameTimestamp) <= 300.0;
    }
}
