/*
 * ii's Stupid Menu  Patches/Voice/AntiMute.cs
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

using HarmonyLib;
using Photon.Realtime;
using Photon.Voice;
using Photon.Voice.Unity;
using System.Collections.Generic;
using System.Linq;

namespace iiMenu.Patches.Voice
{
    [HarmonyPatch(typeof(LoadBalancingTransport), nameof(LoadBalancingTransport.SendVoicesInfo))]
    public static class AntiMute
    {
        public static bool enabled;

        private static object[] BuildVoicesInfo(IEnumerable<LocalVoice> voicesToSend)
        {
            object[] infos = new object[voicesToSend.Count()];
            object[] packet = { (byte)0, (byte)1, infos };
            int index = 0;
            foreach (LocalVoice localVoice in voicesToSend)
            {
                infos[index++] = new Dictionary<byte, object>
                {
                    { (byte)1, localVoice.ID },
                    { (byte)12, localVoice.Info.Codec },
                    { (byte)2, localVoice.Info.SamplingRate },
                    { (byte)3, localVoice.Info.Channels },
                    { (byte)4, localVoice.Info.FrameDurationUs },
                    { (byte)5, localVoice.Info.Bitrate },
                    { (byte)6, localVoice.Info.Width },
                    { (byte)7, localVoice.Info.Height },
                    { (byte)8, localVoice.Info.FPS },
                    { (byte)9, localVoice.Info.KeyFrameInt },
                    { (byte)10, localVoice.Info.UserData },
                    { (byte)11, localVoice.EvNumber }
                };
            }
            return packet;
        }

        public static bool Prefix(LoadBalancingTransport __instance, IEnumerable<LocalVoice> voices)
        {
            if (!enabled || __instance.CurrentRoom == null)
                return true;

            IEnumerable<Player> recipients = __instance.CurrentRoom.Players.Values.Where(q => !q.IsLocal);

            foreach (IGrouping<Codec, LocalVoice> grouping in from v in voices group v by v.Info.Codec)
            {
                foreach (Player player in recipients)
                {
                    __instance.OpRaiseEvent(202, BuildVoicesInfo(grouping), new RaiseEventOptions
                    {
                        TargetActors = new[] { player.ActorNumber },
                    }, new SendOptions
                    {
                        Reliability = true,
                        Channel = __instance.photonChannelForCodec(grouping.Key)
                    });
                }
            }

            return false;
        }
    }
}
