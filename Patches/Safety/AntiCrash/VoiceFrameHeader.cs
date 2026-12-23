/*
 * ii's Stupid Menu  Patches/Safety/AntiCrash/VoiceFrameHeader.cs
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
using Photon.Voice;

namespace iiMenu.Patches.Safety.AntiCrash
{
    [HarmonyPatch(typeof(LoadBalancingTransport2), nameof(LoadBalancingTransport2.onVoiceFrameEvent))]
    public class VoiceFrameHeader
    {
        private const byte HeaderSize = 4;
        private const int MaxPayload = 500;
        private const int MinPayload = 2;
        private const double MaxFramesPerSecond = 160d;
        private const byte FrameBudgetChannel = 0;

        public static bool Prefix(object content0, int playerId, int localPlayerId)
        {
            if (!AntiCrashPatches.enabled)
                return true;

            byte[] buffer;
            int offset;
            int count;

            if (content0 is ByteArraySlice slice)
            {
                buffer = slice.Buffer;
                offset = slice.Offset;
                count = slice.Count;
            }
            else
            {
                buffer = content0 as byte[];
                if (buffer == null)
                    return false;
                offset = 0;
                count = buffer.Length;
            }

            bool allowed = playerId == localPlayerId ||
                TrafficLimiter.Allow(FrameBudgetChannel, playerId, MaxFramesPerSecond, MaxFramesPerSecond);

            int payload = count - HeaderSize;
            bool valid = allowed && buffer != null && offset >= 0 && count >= HeaderSize &&
                count <= MaxPayload && offset <= buffer.Length - count && buffer[offset] == HeaderSize &&
                (payload == 0
                    ? (buffer[offset + 3] & (byte)FrameFlags.EndOfStream) != 0
                    : payload >= MinPayload);

            if (!valid && content0 is ByteArraySlice rejected)
                rejected.Release();
            return valid;
        }
    }
}
