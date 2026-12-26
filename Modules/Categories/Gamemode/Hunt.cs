/*
 * ii's Stupid Menu  Modules/Categories/Gamemode/Hunt.cs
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

using GorillaExtensions;
using GorillaGameModes;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using iiMenu.Modules.Classes;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static iiMenu.Extensions.Players;
using Object = UnityEngine.Object;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Categories.Gamemode
{
    public static class Hunt
    {
        private static bool InHunt() =>
            Networking.InRoom && ManagerRegistry.GorillaGameManager.GameType() == GameModeType.HuntDown;

        public static void HuntTargetOverlay()
        {
            if (!InHunt())
            {
                Notifications.information.Remove("Hunt Target");
                Notifications.information.Remove("Hunted By");
                return;
            }

            GorillaHuntManager hunt = ManagerRegistry.GorillaHuntManager;
            NetPlayer target = hunt.GetTargetOf(Networking.LocalPlayer);
            NetPlayer hunter = Players.ActiveRigs
                .Where(rig => !rig.isLocal)
                .Select(GetPlayerFromVRRig)
                .FirstOrDefault(p => hunt.GetTargetOf(p) == Networking.LocalPlayer);

            Notifications.information["Hunt Target"] = target != null ? target.NickName : "None";
            Notifications.information["Hunted By"] = hunter != null ? hunter.NickName : "None";
        }

        public static void DisableHuntTargetOverlay()
        {
            Notifications.information.Remove("Hunt Target");
            Notifications.information.Remove("Hunted By");
        }

        public static void GetHuntTargetGun()
        {
            GunLibrary.Target(gunTarget =>
            {
                if (!InHunt())
                {
                    Notifications.SendFormat("red", "ERROR", "You are not in a hunt gamemode.");
                    return;
                }

                NetPlayer owner = GetPlayerFromVRRig(gunTarget);
                GorillaHuntManager hunt = ManagerRegistry.GorillaHuntManager;

                NetPlayer theirTarget = hunt.GetTargetOf(owner);
                NetPlayer theirHunter = Players.ActiveRigs
                    .Where(rig => !rig.isLocal && GetPlayerFromVRRig(rig) != owner)
                    .Select(GetPlayerFromVRRig)
                    .FirstOrDefault(p => hunt.GetTargetOf(p) == owner);

                Notifications.SendFormat("green", "HUNT", $"{owner.NickName}'s target: {(theirTarget != null ? theirTarget.NickName : "None")}. Hunted by: {(theirHunter != null ? theirHunter.NickName : "None")}.");
            });
        }

        public static void HuntTargetNameTags()
        {
            if (!InHunt())
            {
                DisableHuntTargetNameTags();
                return;
            }

            GorillaHuntManager hunt = ManagerRegistry.GorillaHuntManager;
            NetPlayer myTarget = hunt.GetTargetOf(Networking.LocalPlayer);

            Visual.RigTags("HuntTag", rig =>
            {
                if (rig.isLocal)
                    return null;

                NetPlayer owner = GetPlayerFromVRRig(rig);
                if (owner == myTarget)
                    return "TARGET";

                return hunt.GetTargetOf(owner) == Networking.LocalPlayer ? "HUNTING YOU" : null;
            }, rig => GetPlayerFromVRRig(rig) == myTarget ? Color.green : Color.red);
        }

        public static void DisableHuntTargetNameTags() =>
            Visual.DisableRigTags("HuntTag");
    }
}
