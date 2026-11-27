/*
 * ii's Stupid Menu  Libraries/Audio/VoiceControl.cs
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
using Photon.Realtime;
using Photon.Voice;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Modules.Classes;
using System.Collections.Generic;
using UnityEngine;
using WebSocketSharp;
using static iiMenu.Extensions.Players;
using static iiMenu.Modules.Classes.GunLibrary;

namespace iiMenu.Libraries.Audio
{
    /// <summary>
    /// Spoofs Photon Voice RPC events to mute or deafen other players.
    /// </summary>
    public static class VoiceControl
    {
        public static void MuteTarget(object target)
        {
            RaiseEventOptions raiseOptions = new RaiseEventOptions();

            if (target is ReceiverGroup group)
                raiseOptions.Receivers = group;
            else if (target is int[] actors)
                raiseOptions.TargetActors = actors;
            else if (target is RaiseEventOptions options)
                raiseOptions = options;
            else
                return;

            SendOptions sendOptions = new SendOptions
            {
                Reliability = false,
                Channel = 0
            };

            Dictionary<byte, object> voiceData = new Dictionary<byte, object>
            {
                { 1, 255 },
                { 2, Voices.Get().SamplingRate },
                { 3, 2 },
                { 4, 20000 },
                { 5, 30000 },
                { 10, null },
                { 11, (byte)0 },
                { 12, Codec.AudioOpus }
            };

            object[] eventData =
            {
                (byte)0,
                (byte)1,
                new object[] { voiceData }
            };

            ManagerRegistry.PhotonVoiceNetwork.Client.OpRaiseEvent(
                Photon.Voice.VoiceEvent.Code,
                eventData,
                raiseOptions,
                sendOptions
            );
        }

        public static void ServerMuteAll()
        {
            for (int i = 0; i < 2; i++)
                MuteTarget(ReceiverGroup.All);
        }

        private static float lastVoiceCrash;
        // Thanks 1564244116798447688/Muck/zackxbt.gov for help with finding

        public static void CrashTarget(object target, int rigViewId)
        {
            if (Time.time - lastVoiceCrash < 0.5f)
                return;
            lastVoiceCrash = Time.time;

            RaiseEventOptions raiseOptions = new RaiseEventOptions();

            if (target is ReceiverGroup group)
                raiseOptions.Receivers = group;
            else if (target is int[] actors)
                raiseOptions.TargetActors = actors;
            else if (target is RaiseEventOptions options)
                raiseOptions = options;
            else
                return;

            SendOptions sendOptions = new SendOptions
            {
                Reliability = true,
                Channel = 0
            };

            ManagerRegistry.PhotonVoiceNetwork.Client.OpRaiseEvent(
                Photon.Voice.VoiceEvent.Code,
                new object[] { (byte)0, (byte)2, new byte[] { 0 } },
                raiseOptions,
                sendOptions
            );

            Dictionary<byte, object> voiceData = new Dictionary<byte, object>
            {
                { 1, (byte)0 },         // vid
                { 2, 24000 },           // sr
                { 3, 2 },               // c
                { 4, UnityEngine.Random.Range(1000000,24000000) },    // fd
                { 5, 30000 },           // br
                { 10, rigViewId },      // ud
                { 11, (byte)0 },        // ev
                { 12, Codec.AudioOpus } // c
            };

            object[] eventData =
            {
                (byte)0,
                (byte)1,
                new object[] { voiceData }
            };

            ManagerRegistry.PhotonVoiceNetwork.Client.OpRaiseEvent(
                Photon.Voice.VoiceEvent.Code,
                eventData,
                raiseOptions,
                sendOptions
            );
        }

        // Detected
        public static void VoiceCrashGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    for (int i = 0; i < 2; i++)
                        CrashTarget(new int[] { lockTarget.GetPlayer().ActorNumber }, lockTarget.GetPhotonView().ViewID);
                }

                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                    {
                        gunLocked = false;
                        References.LocalRig.enabled = true;
                    }
                }
            });
        }

        // Detected
        public static void VoiceCrashAll()
        {
            for (int i = 0; i < 2; i++)
                CrashTarget(ReceiverGroup.Others, References.LocalRig.GetPhotonView().ViewID);
        }

        public static void DeafenGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    for (int i = 0; i < 2; i++)
                        MuteTarget(new int[] { lockTarget.GetPlayer().ActorNumber });
                }

                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                    {
                        gunLocked = false;
                        References.LocalRig.enabled = true;
                    }
                }
            });
        }

        public static void DeafenAll()
        {
            for (int i = 0; i < 2; i++)
                MuteTarget(ReceiverGroup.Others);
        }
    }
}
