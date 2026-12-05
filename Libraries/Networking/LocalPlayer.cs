/*
 * ii's Stupid Menu  Libraries/Networking/LocalPlayer.cs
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

using GorillaNetworking;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using iiMenu.Modules;
using iiMenu.Modules.Categories;
using iiMenu.Patches.Netcode;
using Photon.Pun;
using System.Collections;
using System.Linq;
using UnityEngine;
using static iiMenu.Core.Security;
using static iiMenu.Extensions.Vectors;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Settings;
using static MelonLoader.Modules.MelonModule;
using static Mono.Security.X509.X520;

namespace iiMenu.Libraries.Networking
{
    public static class LocalPlayer
    {
        public static string NickName
        {
            get => PhotonNetwork.LocalPlayer.NickName;
            set => PhotonNetwork.LocalPlayer.NickName = value;
        }

        public static string UserId
        {
            get => PhotonNetwork.LocalPlayer.UserId;
        }

        public static int ActorNumber
        {
            get => PhotonNetwork.LocalPlayer.ActorNumber;
        }

        public static void SnapIfInstantTeleport()
        {
            if (Manager.GetIndex("Instant Teleport").enabled)
            {
                Vector3 rigPos = References.LocalRig.transform.position;
                References.LocalRig.transform.position = rigPos - (Vector3.up * 16f);
                References.LocalRig.justTeleportedSendsRemaining = 3;
                Serialization.SendSerialize(References.LocalRig.GetPhotonView());
                References.LocalRig.transform.position = rigPos;
                References.LocalRig.justTeleportedSendsRemaining = 3;
                Serialization.SendSerialize(References.LocalRig.GetPhotonView());
                RPCProtection();
            }
        }

        public static void TeleportPlayer(Vector3 pos, bool keepVelocity = false)
        {
            References.Player.TeleportTo(World2Player(pos), References.Player.transform.rotation, keepVelocity);
            References.LocalRig.transform.position = pos;

            SnapIfInstantTeleport();

            closePosition = Vector3.zero;
            Movement.lastPosition = Vector3.zero;
            if (VRKeyboard == null) return;
            VRKeyboard.transform.position = References.BodyCollider.transform.position;
            VRKeyboard.transform.rotation = References.BodyCollider.transform.rotation;
        }

        public static void TeleportPlayer(Transform transform, bool matchDestinationRotation = true, bool maintainVelocity = true)
        {
            References.Player.TeleportTo(transform, matchDestinationRotation, maintainVelocity);
            SnapIfInstantTeleport();

            closePosition = Vector3.zero;
            Movement.lastPosition = Vector3.zero;
            if (VRKeyboard == null) return;
            VRKeyboard.transform.position = References.BodyCollider.transform.position;
            VRKeyboard.transform.rotation = References.BodyCollider.transform.rotation;
        }

        public static void SetRotation(Quaternion rotation) =>
            SetRotation(rotation.y);

        public static void SetRotation(float rotation) =>
           References.Player.Turn(rotation - References.Player.mainCamera.transform.eulerAngles.y);

        public static void ChangeName(string PlayerName, bool noColor = false)
        {
            if (!noColor)
            {
                try
                {
                    if (!References.Computer.friendJoinCollider.playerIDsCurrentlyTouching.Contains(PhotonNetwork
                            .LocalPlayer.UserId) &&
                        !CosmeticWardrobeProximityDetector.IsUserNearWardrobe(PhotonNetwork.LocalPlayer.ActorNumber)) return;
                    References.MyRigView?.SendRPC("RPC_InitializeNoobMaterial", RpcTarget.All, References.LocalRig.playerColor.r, References.LocalRig.playerColor.g, References.LocalRig.playerColor.b);
                }
                catch (System.Exception swallowed) { Logs.Debug(swallowed); }
            }
            References.Computer.currentName = PlayerName;

            References.Computer.SetLocalNameTagText(References.Computer.currentName);
            References.Computer.savedName = References.Computer.currentName;
            PlayerPrefs.SetString("playerName", References.Computer.currentName);
            PlayerPrefs.Save();

            PhotonNetwork.LocalPlayer.NickName = PlayerName;
            RPCProtection();
        }

        private static Coroutine colorChangeCoroutine = null;
        public static IEnumerator ChangeColorCoroutine(Color color, object target = null)
        {
            Vector3 rigPosition = References.LocalRig.transform.position;
            SphereCollider collider = CosmeticWardrobeProximityDetector.wardrobeNearbyDetection
                .OrderBy(x => Vector3.Distance(
                    References.LocalRig.rigContainer.HeadCollider.transform.position,
                    x.transform.position))
                .FirstOrDefault();

            if (collider != null)
            {
                References.LocalRig.transform.position = collider.transform.position;
                References.LocalRig.justTeleportedSendsRemaining = 3;
                Serialization.SendSerialize(References.LocalRig.GetPhotonView());
            }
            RPCProtection();

            yield return null; yield return null;

            try
            {
                switch (target)
                {
                    case null:
                        References.MyRigView?.SendRPC("RPC_InitializeNoobMaterial", RpcTarget.All, color.r, color.g, color.b);
                        break;
                    case NetPlayer player:
                        References.MyRigView?.SendRPC("RPC_InitializeNoobMaterial", player, color.r, color.g, color.b);
                        break;
                    case RpcTarget targets:
                        References.MyRigView?.SendRPC("RPC_InitializeNoobMaterial", targets, color.r, color.g, color.b);
                        break;
                }

                References.LocalRig.transform.position = rigPosition;
                References.LocalRig.justTeleportedSendsRemaining = 3;
                Serialization.SendSerialize(References.LocalRig.GetPhotonView());

                RPCProtection();
            }
            catch (System.Exception swallowed) { Logs.Debug(swallowed); }

            colorChangeCoroutine = null;
            yield break;
        }

        public static void ChangeColor(Color color, object target = null)
        {
            PlayerPrefs.SetFloat("redValue", Mathf.Clamp(color.r, 0f, 1f));
            PlayerPrefs.SetFloat("greenValue", Mathf.Clamp(color.g, 0f, 1f));
            PlayerPrefs.SetFloat("blueValue", Mathf.Clamp(color.b, 0f, 1f));

            References.Tagger.UpdateColor(color.r, color.g, color.b);
            PlayerPrefs.Save();

            bool needsToTeleport =
               !GorillaComputer.instance.friendJoinCollider.playerIDsCurrentlyTouching.Contains(LocalPlayer.UserId)
               && !CosmeticWardrobeProximityDetector.IsUserNearWardrobe(LocalPlayer.ActorNumber);

            if (needsToTeleport)
            {
                if (colorChangeCoroutine != null)
                    return;

                colorChangeCoroutine = Coroutines.instance.StartCoroutine(ChangeColorCoroutine(color, target));
                return;
            }

            try
            {
                switch (target)
                {
                    case null:
                        References.MyRigView?.SendRPC("RPC_InitializeNoobMaterial", RpcTarget.All, color.r, color.g, color.b);
                        break;
                    case NetPlayer player:
                        References.MyRigView?.SendRPC("RPC_InitializeNoobMaterial", player, color.r, color.g, color.b);
                        break;
                    case RpcTarget targets:
                        References.MyRigView?.SendRPC("RPC_InitializeNoobMaterial", targets, color.r, color.g, color.b);
                        break;
                }

                RPCProtection();
            }
            catch (System.Exception swallowed) { Logs.Debug(swallowed); }
        }
    }
}
