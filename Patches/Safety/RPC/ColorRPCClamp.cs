/*
 * ii's Stupid Menu  Patches/Safety/RPC/ColorRPCClamp.cs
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
using Photon.Realtime;
using System;

namespace iiMenu.Patches.Safety.RPC
{
    /// <summary>
    /// Caps the color values of any outgoing RPC_InitializeNoobMaterial to 0..1
    /// before it is sent.
    ///
    /// Client-side color effects can push NaN, ±infinity or out-of-range values
    /// into the rig color. Those are fine locally, but sending them is what the
    /// server treats as a cheat and can flag the account. This clamp makes the
    /// send side safe no matter what a mod does, so no feature has to remember to
    /// sanitize before calling SendRPC.
    ///
    /// Non-finite values become 0 (matching the game's own ClampSafe on receive).
    /// </summary>
    [HarmonyPatch(typeof(PhotonNetwork), nameof(PhotonNetwork.RPC),
        typeof(PhotonView), typeof(string), typeof(RpcTarget), typeof(Player), typeof(bool), typeof(object[]))]
    public class ColorRPCClamp
    {
        private const string MethodName = "RPC_InitializeNoobMaterial";

        public static void Prefix(string methodName, object[] parameters)
        {
            if (methodName != MethodName || parameters == null || parameters.Length < 3)
                return;

            for (int i = 0; i < 3; i++)
            {
                if (parameters[i] is float f)
                    parameters[i] = Clamp(f);
            }
        }

        private static float Clamp(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                return 0f;
            if (value < 0f) return 0f;
            if (value > 1f) return 1f;
            return value;
        }
    }
}
