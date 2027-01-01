/*
 * ii's Stupid Menu  Libraries/Networking/Serialization.cs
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

using ExitGames.Client.Photon;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using iiMenu.Modules;
using iiMenu.Patches.Netcode;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace iiMenu.Libraries.Networking
{
    public static class Serialization
    {
        public static Vector3 ServerSyncPos;
        public static Vector3 ServerSyncLeftHandPos;
        public static Vector3 ServerSyncRightHandPos;

        public static Vector3 ServerPos;
        public static Vector3 ServerLeftHandPos;
        public static Vector3 ServerRightHandPos;

        public static void OnSerialize()
        {
            ServerSyncPos = References.LocalRig?.transform.position ?? ServerSyncPos;
            ServerSyncLeftHandPos = References.LocalRig?.leftHand?.rigTarget?.transform.position ?? ServerSyncLeftHandPos;
            ServerSyncRightHandPos = References.LocalRig?.rightHand?.rigTarget?.transform.position ?? ServerSyncRightHandPos;

            if (References.LocalRig.justTeleportedSendsRemaining > 0)
                Coroutines.instance.StartCoroutine(NextFrameSetPos());
        }

        public static IEnumerator NextFrameSetPos()
        {
            var _serverPos = ServerSyncPos;
            var _serverLeftHandPos = ServerSyncLeftHandPos;
            var _serverRightHandPos = ServerSyncRightHandPos;
            yield return null;

            ServerPos = _serverPos;
            ServerLeftHandPos = _serverLeftHandPos;
            ServerRightHandPos = _serverRightHandPos;
        }

        public static readonly Dictionary<VRRig, int> playerPing = new Dictionary<VRRig, int>();
       
        public static void OnPlayerSerialize(VRRig rig) =>
            playerPing[rig] = Mathf.Max(0, 2 * rig.GetTruePing() - PhotonNetwork.GetPing());

        public static void MassSerialize(bool exclude = false, PhotonView[] viewFilter = null, int timeOffset = 0, float delay = 0f)
        {
            if (!iiMenu.Core.Networking.InRoom)
                return;

            viewFilter ??= Array.Empty<PhotonView>();

            NonAllocDictionary<int, PhotonView> photonViewList = PhotonNetwork.photonViewList;
            List<PhotonView> viewsToSerialize = new List<PhotonView>();

            List<int> filteredViewIDs = viewFilter.Select(view => view.ViewID).ToList();

            foreach (PhotonView photonView in photonViewList.Values)
            {
                if (!photonView.IsMine || photonView.Synchronization == ViewSynchronization.Off || !photonView.isActiveAndEnabled || PhotonNetwork.blockedSendingGroups.Contains(photonView.Group))
                    continue;

                if (exclude)
                {
                    if (!filteredViewIDs.Contains(photonView.ViewID))
                        viewsToSerialize.Add(photonView);
                }
                else
                {
                    if (filteredViewIDs.Contains(photonView.ViewID))
                        viewsToSerialize.Add(photonView);
                }
            }

            Dictionary<(bool reliable, byte group), List<object>> batches = new Dictionary<(bool, byte), List<object>>();
            foreach (PhotonView view in viewsToSerialize)
            {
                List<object> data = PhotonNetwork.OnSerializeWrite(view);
                if (data == null || data.Count == 0)
                    continue;

                var key = (view.Synchronization == ViewSynchronization.ReliableDeltaCompressed || view.mixedModeIsReliable, view.Group);
                if (!batches.TryGetValue(key, out List<object> updates))
                    batches[key] = updates = new List<object> { null, null };

                updates.Add(data);
                if (updates.Count < PhotonNetwork.ObjectsInOneUpdate)
                    continue;

                SendUpdates(updates, key.Item1, GroupOptions(key.Item2), timeOffset, delay);
                batches.Remove(key);
            }

            foreach (var batch in batches)
                SendUpdates(batch.Value, batch.Key.reliable, GroupOptions(batch.Key.group), timeOffset, delay);
        }

        private static RaiseEventOptions GroupOptions(byte group)
        {
            RaiseEventOptions shared = PhotonNetwork.serializeRaiseEvOptions;
            return new RaiseEventOptions
            {
                CachingOption = shared.CachingOption,
                Flags = shared.Flags,
                InterestGroup = group,
                TargetActors = shared.TargetActors,
                Receivers = shared.Receivers
            };
        }

        private static void SendUpdates(List<object> updates, bool reliable, RaiseEventOptions options, int timeOffset, float delay)
        {
            byte levelPrefix = PhotonNetwork.currentLevelPrefix;
            updates[0] = PhotonNetwork.ServerTimestamp + timeOffset;
            updates[1] = levelPrefix != 0 ? (object)levelPrefix : null;

            void Send()
            {
                ManagerRegistry.NetworkingClient.OpRaiseEvent(reliable ? Photon.Pun.PunEvent.SendSerializeReliable : Photon.Pun.PunEvent.SendSerialize, updates, options,
                    reliable ? SendOptions.SendReliable : SendOptions.SendUnreliable);

                if (Manager.GetIndex("Serialize Fix").enabled)
                {
                    var handler = Photon.Pun.PhotonHandler.Instance;
                    handler.nextSendTickCountOnSerialize = (int)(Time.realtimeSinceStartup * 1000f) + handler.UpdateIntervalOnSerialize - 8;
                }
            }

            if (delay <= 0f)
                Send();
            else
                Coroutines.instance.StartCoroutine(SerializationDelay(Send, delay));
        }

        // Snappy rig serialization: forces the remote rig to snap instead of
        // interpolating. Send the rig 4 m below its real position with the
        // just-teleported flag set, then immediately send it at the real position
        // with the flag set again. The large jump plus the flag makes receivers
        // teleport the rig straight to us.
        public static void SendSnappyRig(VRRig rig)
        {
            if (!iiMenu.Core.Networking.InRoom || rig == null || rig.netView == null)
                return;

            PhotonView view = rig.netView.GetView;
            if (view == null)
                return;

            Vector3 desired = rig.transform.position;
            try
            {
                rig.justTeleportedSendsRemaining = 3;
                rig.transform.position = desired - new Vector3(0f, 4f, 0f);
                SendSerialize(view);

                rig.justTeleportedSendsRemaining = 3;
                rig.transform.position = desired;
                SendSerialize(view);
            }
            finally
            {
                rig.transform.position = desired;
            }
        }

        public static void SendSerialize(PhotonView pv, RaiseEventOptions options = null, int timeOffset = 0, float delay = 0f)
        {
            if (!iiMenu.Core.Networking.InRoom)
                return;

            if (pv == null)
            {
                Logs.LogError("PhotonView is null. Cannot serialize.");
                return;
            }

            List<object> serializedData = PhotonNetwork.OnSerializeWrite(pv);
            if (serializedData == null || serializedData.Count == 0)
                return;

            PhotonNetwork.RaiseEventBatch raiseEventBatch = new PhotonNetwork.RaiseEventBatch();

            bool mixedReliable = pv.mixedModeIsReliable;
            raiseEventBatch.Reliable = pv.Synchronization == ViewSynchronization.ReliableDeltaCompressed || mixedReliable;
            raiseEventBatch.Group = pv.Group;

            IDictionary dictionary = PhotonNetwork.serializeViewBatches;

            PhotonNetwork.SerializeViewBatch serializeViewBatch = new PhotonNetwork.SerializeViewBatch(raiseEventBatch, 2);

            if (!dictionary.Contains(raiseEventBatch))
                dictionary[raiseEventBatch] = serializeViewBatch;

            serializeViewBatch.Add(serializedData);

            RaiseEventOptions sendOptions = PhotonNetwork.serializeRaiseEvOptions;
            RaiseEventOptions finalOptions = options != null ? new RaiseEventOptions
            {
                CachingOption = sendOptions.CachingOption,
                Flags = sendOptions.Flags,
                InterestGroup = sendOptions.InterestGroup,
                TargetActors = options.TargetActors,
                Receivers = options.Receivers
            } : sendOptions;

            SendUpdates(new List<object>(serializeViewBatch.ObjectUpdates), serializeViewBatch.Batch.Reliable, finalOptions, timeOffset, delay);

            serializeViewBatch.Clear();
        }

        public static IEnumerator SerializationDelay(Action action, float delay)        
        {
            yield return new WaitForSeconds(delay);
            action?.Invoke();
        }

        [RunOnLaunch(LaunchPriority.Serialization)]
        public static void Initialize()
        {
            RigSerialization.OnPlayerSerialize += OnPlayerSerialize;
        }
    }
}
