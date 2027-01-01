/*
 * ii's Stupid Menu  Patches/Netcode/SinglePlayer.cs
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
using Photon.Pun;
using Photon.Realtime;
using System.Threading.Tasks;

namespace iiMenu.Patches.Netcode
{
    [HarmonyPatch(typeof(NetworkSystemPUN), nameof(NetworkSystemPUN.InternalDisconnect))]
    public class SinglePlayer
    {
        public static bool enabled;

        private static bool Prefix(NetworkSystemPUN __instance, ref Task __result)
        {
            if (!enabled || PhotonNetwork.NetworkClientState == ClientState.Disconnected || PhotonNetwork.NetworkClientState == ClientState.PeerCreated)
                return true;

            __result = InternalDisconnect(__instance);
            return false;
        }

        private static async Task InternalDisconnect(NetworkSystemPUN instance)
        {
            instance.internalState = NetworkSystemPUN.InternalState.Internal_Disconnecting;
            PhotonNetwork.Disconnect();
            Task<bool> disconnected = instance.WaitForStateCheck(NetworkSystemPUN.InternalState.Internal_Disconnected);

            // The game also waits for a new login ticket before telling anything that the room was left
            while (PhotonNetwork.NetworkClientState != ClientState.Disconnected && !disconnected.IsCompleted)
                await Task.Yield();

            instance.UpdatePlayers();
            instance.SinglePlayerStarted();
            await disconnected;
        }
    }
}
