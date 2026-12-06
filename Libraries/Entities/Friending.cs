/*
 * ii's Stupid Menu  Libraries/Entities/Friending.cs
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

using Photon.Pun;
using iiMenu.Core;
using System.Linq;
using UnityEngine;
using static iiMenu.Extensions.GameObj;

namespace iiMenu.Libraries.Entities
{
    /// <summary>
    /// Exploits the friending station. The master normally only broadcasts
    /// NotifyClientsFriendRequestReadyRPC after both players press the button and the confirmation timer
    /// finishes, but that RPC has no master-client check. Sending it ourselves makes every client at the
    /// station immediately send its friend request, so the pair becomes friends without pressing anything.
    /// </summary>
    public static class Friending
    {
        public static bool forceFriendEnabled;
        private static float nextForceFriend;

        public static FriendingStation NearestStation()
        {
            VRRig local = References.LocalRig;
            if (local == null)
                return null;

            return GetAllType<FriendingStation>()
                .OrderBy(station => Vector3.Distance(station.transform.position, local.transform.position))
                .FirstOrDefault();
        }

        public static void ForceFriend()
        {
            if (!forceFriendEnabled || !iiMenu.Core.Networking.InRoom)
                return;

            if (Time.time < nextForceFriend)
                return;
            nextForceFriend = Time.time + 0.5f;

            if (FriendingManager.Instance == null)
                return;

            FriendingStation station = NearestStation();
            if (station == null)
                return;

            FriendingManager.Instance.photonView.RPC("NotifyClientsFriendRequestReadyRPC", RpcTarget.All, station.Zone);
        }
    }
}
