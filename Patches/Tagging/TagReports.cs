/*
 * ii's Stupid Menu  Patches/Tagging/TagReports.cs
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
using System.Collections.Generic;

namespace iiMenu.Patches.Tagging
{
    [HarmonyPatch(typeof(GorillaTagManager), nameof(GorillaTagManager.ReportTag))]
    public class TagReports
    {
        public static readonly List<NetPlayer> blacklistedPlayers = new List<NetPlayer>();
        public static readonly List<NetPlayer> invinciblePlayers = new List<NetPlayer>();

        public static bool Prefix(NetPlayer taggedPlayer, NetPlayer taggingPlayer)
        {
            return !blacklistedPlayers.Contains(taggingPlayer) && !invinciblePlayers.Contains(taggedPlayer) && !Modules.Classes.Fortnite.FortHealth.RefusesTag(taggedPlayer, taggingPlayer);
        }
    }

    [HarmonyPatch(typeof(GorillaTagger), "TryToTag",
        new[] { typeof(VRRig), typeof(UnityEngine.Vector3), typeof(bool), typeof(bool), typeof(float), typeof(NetPlayer), typeof(NetPlayer) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Out })]
    public class FortniteTouch
    {
        public static bool Prefix(VRRig rig, ref bool __result, out NetPlayer taggedPlayer, out NetPlayer touchedPlayer)
        {
            taggedPlayer = null;
            touchedPlayer = null;
            if (!Modules.Classes.Fortnite.FortHealth.BlocksTouch(rig))
                return true;
            touchedPlayer = rig.creator;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(GameModeSerializer), "BroadcastTag")]
    public class TagBroadcasts
    {
        public static void Postfix(NetPlayer taggedPlayer, NetPlayer taggingPlayer, PhotonMessageInfo info)
        {
            if (!info.Sender.IsMasterClient)
                return;

            Modules.Categories.Safety.AntiCheat.CheckTagReach(taggedPlayer, taggingPlayer);
            Modules.Categories.Visual.TagBroadcast(taggedPlayer, taggingPlayer);
        }
    }

    // The master client sends the broadcast to everyone else, so it never receives its own
    [HarmonyPatch(typeof(GorillaGameModes.GameMode), nameof(GorillaGameModes.GameMode.BroadcastTag))]
    public class OwnTagBroadcasts
    {
        public static void Postfix(NetPlayer taggedPlayer, NetPlayer taggingPlayer)
        {
            if (PhotonNetwork.IsMasterClient)
                Modules.Categories.Visual.TagBroadcast(taggedPlayer, taggingPlayer);
        }
    }

    // As master client the game rejects a far tag itself and never broadcasts it
    [HarmonyPatch(typeof(MonkeAgent), nameof(MonkeAgent.SendReport))]
    public class FarTagReports
    {
        public static void Postfix(string susReason, string susId)
        {
            if (susReason == "extremely far tag")
                Modules.Categories.Safety.AntiCheat.FlagTagReach(iiMenu.Extensions.Players.GetPlayerFromID(susId));
        }
    }
}
