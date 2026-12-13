/*
 * ii's Stupid Menu  Core/Security.cs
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

using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Net;
using UnityEngine.Networking;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace iiMenu.Core
{
    public static class Security
    {
        /// <summary>
        /// Sends an RPC event as if it happened <paramref name="timeOffset"/> milliseconds earlier (or later) on the server clock.
        /// </summary>
        public static bool SendTimedRPC(PhotonView photonView, int timeOffset, string method, RaiseEventOptions options, params object[] parameters)
        {
            if (photonView != null && parameters != null && !string.IsNullOrEmpty(method))
            {
                Hashtable rpcData = new Hashtable
                {
                    { 0, photonView.ViewID },
                    { 2, PhotonNetwork.ServerTimestamp + timeOffset },
                    { 3, method },
                    { 4, parameters }
                };

                if (photonView.Prefix > 0)
                    rpcData[1] = (short)photonView.Prefix;

                if (PhotonNetwork.PhotonServerSettings.RpcList.Contains(method))
                    rpcData[5] = (byte)PhotonNetwork.PhotonServerSettings.RpcList.IndexOf(method);

                if (options.Receivers == ReceiverGroup.All || (options.TargetActors != null && options.TargetActors.Contains(Networking.LocalPlayer.ActorNumber)))
                {
                    if (options.Receivers == ReceiverGroup.All)
                        options.Receivers = ReceiverGroup.Others;

                    if (options.TargetActors != null && options.TargetActors.Contains(Networking.LocalPlayer.ActorNumber))
                        options.TargetActors = options.TargetActors.Where(id => id != Networking.LocalPlayer.ActorNumber).ToArray();

                    PhotonNetwork.ExecuteRpc(rpcData, PhotonNetwork.LocalPlayer);
                }
                else
                {
                    ManagerRegistry.NetworkingClient.LoadBalancingPeer.OpRaiseEvent(Photon.Pun.PunEvent.RPC, rpcData, options, new SendOptions
                    {
                        Reliability = true,
                        DeliveryMode = DeliveryMode.ReliableUnsequenced,
                        Encrypt = false
                    });
                }
            }
            return false;
        }

        public static void RPCProtection()
        {
            if (!Networking.InRoom)
                return;

            try
            {
                ManagerRegistry.MonkeAgent.rpcErrorMax = int.MaxValue;
                ManagerRegistry.MonkeAgent.rpcCallLimit = int.MaxValue;
                ManagerRegistry.MonkeAgent.logErrorMax = int.MaxValue;
                ManagerRegistry.MonkeAgent.userRPCCalls.Clear();

                PhotonNetwork.MaxResendsBeforeDisconnect = int.MaxValue;
                PhotonNetwork.QuickResends = int.MaxValue;

                PhotonNetwork.SendAllOutgoingCommands();
            }
            catch { Logs.Log("RPC protection failed, are you in a lobby?"); }
        }

        /// <summary>
        /// Downloads the given URL's raw output as a string without blocking the main thread. Must be called from the main thread.
        /// A throw inside onSuccess is passed to onError.
        /// </summary>
        public static void GetHttp(string url, Action<string> onSuccess, Action<Exception> onError = null) =>
            iiMenu.Libraries.Core.Coroutines.instance.StartCoroutine(GetHttpRoutine(url, onSuccess, onError));

        private static IEnumerator GetHttpRoutine(string url, Action<string> onSuccess, Action<Exception> onError)
        {
            using UnityWebRequest request = UnityWebRequest.Get(url);
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                onError?.Invoke(new Exception(request.error));
                yield break;
            }

            try { onSuccess(request.downloadHandler.text); }
            catch (Exception e) { onError?.Invoke(e); }
        }

        public static string CurrentTimestamp()
        {
            DateTime utcNow = DateTime.UtcNow;
            return utcNow.ToString("o");
        }
    }
}
