/*
 * ii's Stupid Menu  Patches/Netcode/ViewSerialization.cs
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
using iiMenu.Core;
using iiMenu.Libraries.Networking;
using System;

namespace iiMenu.Patches.Netcode
{
    // Update ServerSyncPos after the rig is written, so manual SendSerialize calls update it too.
    [HarmonyPatch(typeof(PhotonNetwork), nameof(PhotonNetwork.OnSerializeWrite))]
    public class SerializeWritePosSync
    {
        public static void Postfix(PhotonView view)
        {
            VRRig rig = References.LocalRig;
            if (rig != null && rig.netView != null && rig.netView.GetView == view)
                Serialization.OnSerialize();
        }
    }

    [HarmonyPatch(typeof(PhotonNetwork), nameof(PhotonNetwork.RunViewUpdate))]
    public class ViewSerialization
    {
        public static event Action OnSerialize;

        public static Func<bool> OverrideSerialization;

        public static bool Prefix()
        {
            if (!Networking.InRoom)
                return true;

            try
            {
                OnSerialize?.Invoke();
            }
            catch (Exception e)
            {
                Logs.LogError($"Error in ViewSerialization.OnSerialize: {e}");
            }

            if (OverrideSerialization == null)
                return true;

            try
            {
                return OverrideSerialization();
            }
            catch (Exception e)
            {
                Logs.LogError($"Error in ViewSerialization.OverrideSerialization: {e}");
                return false;
            }
        }
    }
}
