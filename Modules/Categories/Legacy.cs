/*
 * ii's Stupid Menu  Modules/Categories/Legacy.cs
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

using GorillaTag;
using Photon.Pun;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Modules.Classes;
using System.Linq;
using UnityEngine;
using static iiMenu.Core.Security;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Extensions.Players;
using static iiMenu.Libraries.Networking.LocalPlayer;
using static iiMenu.Modules.Classes.GunLibrary;

namespace iiMenu.Modules.Categories
{
    public static class Legacy
    {
        public static void ForceUnloadCustomMap()
        {
            VirtualStumpSerializer serializer = GetAllType<VirtualStumpSerializer>().FirstOrDefault();
            if (serializer == null)
                return;

            serializer.UnloadMapSynced();
            RPCProtection();
        }

        private static float unloadMapDelay;

        public static void UnloadMapGun()
        {
            GunLibrary.Target(_ =>
            {
                if (Time.time < unloadMapDelay)
                    return;

                unloadMapDelay = Time.time + 1f;
                ForceUnloadCustomMap();
            });
        }

        public static void UnloadMapAura()
        {
            if (!Networking.InRoom || Time.time < unloadMapDelay)
                return;

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig.IsLocal() || Vector3.Distance(rig.transform.position, References.LocalRig.transform.position) >= 4f)
                    continue;

                unloadMapDelay = Time.time + 1f;
                ForceUnloadCustomMap();
                break;
            }
        }

        private static float scDelay;

        public static void SizeChanger()
        {
            Movement.sizeScale = Mathf.Clamp(Movement.sizeScale, 0.1f, 10f);
            Movement.SizeChanger();
            Movement.sizeScale = Mathf.Clamp(Movement.sizeScale, 0.1f, 10f);

            if (Time.time > scDelay)
            {
                scDelay = Time.time + 1.01f;
                References.MyRigView.SendRPC("RPC_UpdateNativeSize", RpcTarget.Others, new object[] { Movement.sizeScale });
            }
        }

        public static void DisableSizeChanger()
        {
            Movement.DisableSizeChanger();
            References.MyRigView.SendRPC("RPC_UpdateNativeSize", RpcTarget.Others, new object[] { 1f });
        }

        public static void LongName() => ChangeName("ǄǄǄǄǄǄǄǄǄǄǄǄ");

        private static AngryBeeSwarm angryBeeSwarm;
        private static AngryBeeSwarm AngryBeeSwarm => angryBeeSwarm ??= GameObject.Find("Environment Objects/PersistentObjects_Prefab/Nowruz2024_PersistentObjects/AngryBeeSwarm/FloatingChaseBeeSwarm")?.GetComponent<AngryBeeSwarm>();

        public static void KillBees()
        {
            if (AngryBeeSwarm == null)
                return;

            AngryBeeSwarm.GetComponent<PhotonView>().OwnerActorNr = PhotonNetwork.LocalPlayer.ActorNumber;
            AngryBeeSwarm.Emerge(new Vector3(99999f, 99999f, 99999f), new Vector3(999f, 999f, 999f));
        }

        public static void AngerBees()
        {
            if (AngryBeeSwarm == null)
                return;

            AngryBeeSwarm.GetComponent<PhotonView>().OwnerActorNr = PhotonNetwork.LocalPlayer.ActorNumber;
            Vector3 target = References.HeadCollider.transform.position + new Vector3(0f, 3f, 0f);
            AngryBeeSwarm.Emerge(target, target);
        }

        public static void AngerBeesGun()
        {
            GunLibrary.Target(lockTarget =>
            {
                if (AngryBeeSwarm == null)
                    return;

                AngryBeeSwarm.GetComponent<PhotonView>().OwnerActorNr = PhotonNetwork.LocalPlayer.ActorNumber;
                Vector3 target = lockTarget.transform.position + new Vector3(0f, 3f, 0f);
                AngryBeeSwarm.Emerge(target, target);
            });
        }

        public static void AngerBeesAll()
        {
            if (AngryBeeSwarm == null)
                return;

            AngryBeeSwarm.GetComponent<PhotonView>().OwnerActorNr = PhotonNetwork.LocalPlayer.ActorNumber;
            foreach (VRRig rig in Players.ActiveRigs)
            {
                Vector3 target = rig.transform.position + new Vector3(0f, 3f, 0f);
                AngryBeeSwarm.Emerge(target, target);
            }
        }

        #region Exploit: Science Experiment balloon chain (content not present this build)

        private static float balloonDelay;

        /// <summary>
        /// ValidateLocalPlayerWaterBalloonHitRPC checks only
        /// playerId == LocalPlayer.ActorNumber. The validation chain
        /// ends with the target client self-reporting
        /// PlayerHitByWaterBalloonRPC to the master, clearing their
        /// touchedLiquid state. Science Experiment is not live in this
        /// build; kept for when it returns.
        /// </summary>
        private static void SendBalloon(VRRig target)
        {
            ScienceExperimentManager manager = UnityEngine.Object.FindObjectsByType<ScienceExperimentManager>(FindObjectsSortMode.None).FirstOrDefault();
            if (manager == null || target == null) return;

            NetPlayer targetPlayer = target.GetPlayer();
            manager.GetView.RPC("ValidateLocalPlayerWaterBalloonHitRPC", targetPlayer.GetPlayerRef(),
                targetPlayer.ActorNumber);
            iiMenu.Core.Security.RPCProtection();
        }

        public static void BalloonUnlavaGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (!GetGunInput(true) || Time.time < balloonDelay) return;
                balloonDelay = Time.time + 0.25f;
                SendBalloon(gunTarget);
            }, new GunLibrary.GunSettings { locks = true });
        }

        public static void BalloonUnlavaAll()
        {
            if (!Networking.InRoom || Time.time < balloonDelay) return;
            balloonDelay = Time.time + 0.5f;

            foreach (VRRig rig in Players.ActiveRigs.Where(r => !r.IsLocal()))
                SendBalloon(rig);
        }

        #endregion
    }
}

