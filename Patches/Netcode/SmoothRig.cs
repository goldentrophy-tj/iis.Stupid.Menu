/*
 * ii's Stupid Menu  Patches/Netcode/SmoothRig.cs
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
using iiMenu.Core;
using iiMenu.Modules;
using Photon.Pun;
using System.Collections.Generic;

namespace iiMenu.Patches.Netcode
{
    public static class SmoothRig
    {
        public const int RigRate = 30;
        public const int BaseRate = 10;

        public static int Tick;
        private static Module module;

        public static bool Active => (module ??= Manager.GetIndex("Smooth Rig")).enabled;
    }

    [HarmonyPatch(typeof(PhotonNetwork), nameof(PhotonNetwork.RunViewUpdate))]
    public class SmoothRigTick
    {
        public static void Postfix() =>
            SmoothRig.Tick++;
    }

    [HarmonyPatch(typeof(PhotonNetwork), nameof(PhotonNetwork.OnSerializeWrite))]
    public class SmoothRigThrottle
    {
        public static bool Prefix(PhotonView view, ref List<object> __result)
        {
            if (!SmoothRig.Active || SmoothRig.Tick % (SmoothRig.RigRate / SmoothRig.BaseRate) == 0)
                return true;

            VRRig rig = References.LocalRig;
            if (rig != null && rig.netView != null && rig.netView.GetView == view)
                return true;

            __result = null;
            return false;
        }
    }
}
