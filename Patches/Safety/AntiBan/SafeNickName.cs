/*
 * ii's Stupid Menu  Patches/Safety/AntiBan/SafeNickName.cs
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
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace iiMenu.Patches.Safety.AntiBan
{
    [HarmonyPatch(typeof(Player), nameof(Player.NickName), MethodType.Setter)]
    public class SafeNickName
    {
        public static void Prefix(Player __instance, ref string value)
        {
            if (!BanPatches.enabled || __instance != PhotonNetwork.LocalPlayer)
                return;

            string safeName = Modules.Categories.Safety.SafeName(value);
            if (safeName == value)
                return;

            value = safeName;

            References.Computer.currentName = safeName;
            References.Computer.savedName = safeName;
            PlayerPrefs.SetString("playerName", safeName);
            PlayerPrefs.Save();

            if (References.LocalRig != null)
                References.Computer.SetLocalNameTagText(safeName);
        }
    }
}
