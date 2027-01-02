/*
 * ii's Stupid Menu  Patches/Tagging/GameModeTagging.cs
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

using GorillaGameModes;
using HarmonyLib;
using iiMenu.Core;
using iiMenu.Libraries.Audio;
using System;
using System.Collections.Generic;
using UnityEngine;
using static iiMenu.Libraries.Core.Assets;
using static iiMenu.Libraries.Networking.GameModes;

namespace iiMenu.Patches.Tagging
{
    [HarmonyPatch(typeof(GameMode), nameof(GameMode.ReportTag))]
    public class GameModeTagging
    {
        public static readonly List<NetPlayer> taggedPlayers = new List<NetPlayer>();

        public static bool enabled;
        public static float tagDelay;
        public static int tagCount;
        public static NetPlayer lastTagged;
        public static float lastTaggedAt;

        private static void PlaySound(string name) =>
            LoadServerSound($"Audio/Mods/Fun/TagSounds/{name}.ogg", clip => SharedSounds.Play(clip, Frontend.Settings.buttonClickVolume / 10f, SharedSounds.TagSounds));

        [HarmonyPriority(Priority.First)]
        public static void Prefix(NetPlayer player)
        {
            Modules.Classes.Gore.TagRip.Reported(player);
            if (player == null || InfectedList().Contains(player))
                return;
            lastTagged = player;
            lastTaggedAt = Time.time;
        }

        public static void Postfix(NetPlayer player)
        {
            if (enabled && Networking.InRoom)
            {
                if (Time.time > tagDelay)
                {
                    taggedPlayers.Clear();
                    tagCount = 0;
                }

                if (!taggedPlayers.Contains(player))
                {
                    taggedPlayers.Add(player);
                    tagCount = Math.Min(tagCount + 1, 7);
                    tagDelay = Time.time + 10f;

                    switch (tagCount)
                    {
                        case 1:
                            if (InfectedList().Count <= 1)
                                PlaySound("firstblood");

                            break;
                        case 2:
                            PlaySound("doublekill");
                            break;
                        case 3:
                            PlaySound("triplekill");
                            break;
                        case 4:
                            PlaySound("killingspree");
                            break;
                        case 5:
                            PlaySound("wickedsick");
                            break;
                        case 6:
                            PlaySound("monsterkill");
                            break;
                        case 7:
                            PlaySound("rampage");
                            break;
                    }
                }
            }
        }
    }
}
