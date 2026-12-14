/*
 * ii's Stupid Menu  Patches/Safety/AntiCrash/VoiceFrameQueueCap.cs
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
    [HarmonyPatch(typeof(RemoteVoice), nameof(RemoteVoice.receiveFrame))]
    public class VoiceFrameQueueCap
    {
        private const int MaxQueuedFrames = 128;

        public static bool Prefix(RemoteVoice __instance)
        {
            if (!AntiCrashPatches.enabled)
                return true;

            var queue = __instance.frameQueue;
            if (queue == null)
                return true;

            lock (queue)
                return queue.Count < MaxQueuedFrames;
        }
    }
}
