/*
 * ii's Stupid Menu  Patches/Rigs/ColorInitialization.cs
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
using iiMenu.Backend;
using iiMenu.Core;
using iiMenu.Extensions;

namespace iiMenu.Patches.Rigs
{
    [HarmonyPatch(typeof(VRRig), nameof(VRRig.InitializeNoobMaterial))]
    public class ColorInitialization
    {
        public static bool Prefix(VRRig __instance, float red, float green, float blue, PhotonMessageInfoWrapped info)
        {
            NetPlayer player = Players.GetPlayerFromVRRig(__instance) ?? null;
            if (player != null && Console.ShouldBypassChecks(player))
            {
                if (info.senderID == ManagerRegistry.NetworkSystem.GetOwningPlayerID(__instance.rigSerializer.gameObject))
                    __instance.InitializeNoobMaterialLocal(red, green, blue);

                return false;
            }

            return true;
        }
    }
}
