/*
 * ii's Stupid Menu  Patches/Safety/AntiCrash/VoiceInfoCrash.cs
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

using HarmonyLib;
using Photon.Voice;

namespace iiMenu.Patches.Safety.AntiCrash
{
    [HarmonyPatch(typeof(VoiceClient), nameof(VoiceClient.onVoiceInfo))]
    public class VoiceInfoCrash
    {
       
        private const int MaxSamplingRate = 24000;
        private const int MaxBitrate = 30000;

        public static bool Prefix(VoiceInfo info)
        {
            if (!AntiCrashPatches.enabled)
                return true;

            if (info.SamplingRate < 8000 || info.SamplingRate > MaxSamplingRate ||
                info.Bitrate > MaxBitrate || !(info.UserData is int viewId) || viewId <= 0)
                return false;

            if (info.Channels < 1 || info.Channels > 2)
                return false;

            if (info.FrameDurationUs < 2500 || info.FrameDurationUs > 60000)
                return false;

            if (info.Codec == Codec.AudioOpus)
            {
                if (info.Bitrate <= 0)
                    return false;

                switch ((OpusCodec.FrameDuration)info.FrameDurationUs)
                {
                    case OpusCodec.FrameDuration.Frame2dot5ms:
                    case OpusCodec.FrameDuration.Frame5ms:
                    case OpusCodec.FrameDuration.Frame10ms:
                    case OpusCodec.FrameDuration.Frame20ms:
                    case OpusCodec.FrameDuration.Frame40ms:
                    case OpusCodec.FrameDuration.Frame60ms:
                        return true;
                    default:
                        return false;
                }
            }

            return true;
        }
    }
}
