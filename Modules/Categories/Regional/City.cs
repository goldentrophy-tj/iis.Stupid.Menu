/*
 * ii's Stupid Menu  Modules/Categories/Regional/City.cs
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

using GorillaTagScripts.Subscription;
using Photon.Pun;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Entities;
using iiMenu.Modules.Classes;
using UnityEngine;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Modules.Classes.GunLibrary;
using Security = iiMenu.Core.Security;

namespace iiMenu.Modules.Categories.Regional
{
    public static class City
    {
        private static bool openOrClose;

        public static void SetBasementDoorState(bool open)
        {
            if (!Networking.InRoom) return;
            if (Time.time > Fun.spamDelay)
            {
                Fun.spamDelay = Time.time + 0.1f;

                GetObject("Environment Objects/LocalObjects_Prefab/CityToBasement/DungeonEntrance/DungeonDoor_Prefab").GetComponent<PhotonView>().RPC("ChangeDoorState", RpcTarget.AllViaServer, open ? GTDoor.DoorState.Opening : GTDoor.DoorState.Closing);
                Security.RPCProtection();
            }
        }
        public static void SetElevatorDoorState(bool open)
        {
            if (!Networking.InRoom) return;
            if (Time.time > Fun.spamDelay)
            {
                Fun.spamDelay = Time.time + 0.1f;

                GRElevatorManager.ElevatorButtonPressed(open ? GRElevator.ButtonType.Open : GRElevator.ButtonType.Close, ManagerRegistry.GRElevatorManager.currentLocation);
                Security.RPCProtection();
            }
        }
        public static void StoreFreeCosmeticEffectSpam() =>
            FreeCosmeticEffectSpam("City_Pretty/CosmeticsRoomAnchor/nicegorillastore_prefab/nicegorillastore_Layout_2_prefab/Dept_StoreEntrance/FreeCosmeticKiosk");

        public static void CityFreeCosmeticEffectSpam() =>
            FreeCosmeticEffectSpam("City_Pretty/12_11_VIM_Week/Claim Area/FreeCosmeticKiosk");

        private static void FreeCosmeticEffectSpam(string path)
        {
            if (!Networking.InRoom || References.LocalRig == null)
                return;

            if (!References.LocalRig.fxSettings.CanCallNow(13))
                return;

            FreeCosmeticKiosk kiosk = GetObject(path)?.GetComponent<FreeCosmeticKiosk>();
            if (kiosk == null)
                return;

            kiosk.TriggerCelebration(Networking.LocalPlayer);
            Security.RPCProtection();
        }

        public static void BasementDoorSpam()
        {
            if (!Networking.InRoom) return;
            if (Time.time > Fun.spamDelay)
            {
                Fun.spamDelay = Time.time + 0.05f;
                openOrClose = !openOrClose;
                PhotonView view = GetObject("Environment Objects/LocalObjects_Prefab/CityToBasement/DungeonEntrance/DungeonDoor_Prefab").GetComponent<PhotonView>();

                view.RPC("ChangeDoorState", RpcTarget.AllViaServer, openOrClose ? GTDoor.DoorState.Opening : GTDoor.DoorState.Closing);
                view.RPC("ChangeDoorState", RpcTarget.AllViaServer, GTDoor.DoorState.HeldOpen);
                Security.RPCProtection();
            }
        }
        public static void ElevatorDoorSpam()
        {
            if (Time.time > Fun.spamDelay)
            {
                Fun.delay = Time.time + 0.1f;
                openOrClose = !openOrClose;

                GRElevatorManager.ElevatorButtonPressed(openOrClose ? GRElevator.ButtonType.Open : GRElevator.ButtonType.Close, ManagerRegistry.GRElevatorManager.currentLocation);
                Security.RPCProtection();
            }
        }
        private static bool? wasNearElevator;

        /// <summary>
        /// Opens the ghost reactor elevator door when you walk up to it, and closes it when you walk away.
        /// </summary>
        public static void ElevatorProximitySensor()
        {
            GRElevatorManager manager = ManagerRegistry.GRElevatorManager;
            if (manager == null || !Networking.InRoom)
                return;

            if (!manager.elevatorByLocation.TryGetValue(GRElevatorManager.ElevatorLocation.GhostReactor, out GRElevator elevator))
                return;

            bool isNear = Vector3.Distance(References.BodyCollider.transform.position, elevator.transform.position) < 4f;
            if (isNear == wasNearElevator)
                return;

            wasNearElevator = isNear;
            GRElevatorManager.ElevatorButtonPressed(isNear ? GRElevator.ButtonType.Open : GRElevator.ButtonType.Close, GRElevatorManager.ElevatorLocation.GhostReactor);
            Security.RPCProtection();
        }

        public static void DisableElevatorProximitySensor() =>
            wasNearElevator = null;

        public static void SendElevatorTo(GRElevator.ButtonType destination)
        {
            if (!Networking.InRoom)
                return;

            GRElevatorManager manager = ManagerRegistry.GRElevatorManager;
            if (manager == null)
                return;

            if (Time.time > Fun.spamDelay)
            {
                Fun.spamDelay = Time.time + 0.25f;

                GRElevatorManager.ElevatorButtonPressed(destination, manager.currentLocation);
                Security.RPCProtection();
            }
        }

        public static void SendElevatorToMall() => SendElevatorTo(GRElevator.ButtonType.Mall);
        public static void SendElevatorToCity() => SendElevatorTo(GRElevator.ButtonType.City);
        public static void SendElevatorToGhostReactor() => SendElevatorTo(GRElevator.ButtonType.GhostReactor);
        public static void SendElevatorToMonkeBlocks() => SendElevatorTo(GRElevator.ButtonType.MonkeBlocks);
        public static void SendElevatorToGhostEntrance() => SendElevatorTo(GRElevator.ButtonType.GhostEntrance);
        public static void SendElevatorToFossilHunt() => SendElevatorTo(GRElevator.ButtonType.VIMExperience3);
        public static void SendElevatorToGravDash() => SendElevatorTo(GRElevator.ButtonType.VIMExperience4);
        public static void SendElevatorToOGBasement() => SendElevatorTo(GRElevator.ButtonType.VIMExperience2);

        /// <summary>
        /// Sends the lava map elevator by pressing its call button.
        /// </summary>
        public static void SendElevatorToLava()
        {
            GameObject button = GetObject("Environment Objects/05Maze_PersistentObjects/GhostReactorElevatorManager/VIMForestLavaElevator/HasVisualComponents/Buttons/Call Elevator Up/CallButton/Button");
            button?.GetComponent<GorillaPressableButton>().Click(true);
        }
    }
}
