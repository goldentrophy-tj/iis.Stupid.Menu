/*
 * ii's Stupid Menu  Patches/Safety/AntiCrash/VoiceReceiveGuard.cs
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

using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Photon.Voice;

namespace iiMenu.Patches.Safety.AntiCrash
{
    [HarmonyPatch(typeof(PhotonTransportProtocol), nameof(PhotonTransportProtocol.onVoiceEvent))]
    internal static class VoiceEnvelopeGuard
    {
        internal const int MaxStreamsPerPlayer = 2;
        private const double MaxControlEventsPerSecond = 30d;
        private const byte ControlBudgetChannel = 1;

        internal static bool Prefix(object content0, int playerId, bool isLocalPlayer)
        {
            if (!AntiCrashPatches.enabled) return true;
            if (!isLocalPlayer && !TrafficLimiter.Allow(ControlBudgetChannel, playerId, MaxControlEventsPerSecond, MaxControlEventsPerSecond))
                return false;
            if (!(content0 is object[] envelope) || envelope.Length < 3 || envelope.Length > 4 ||
                !(envelope[0] is byte stream) || !(envelope[1] is byte number)) return false;

            if (stream != 0)
                return envelope[2] is byte[] audio && audio.Length <= 500 &&
                       (envelope.Length == 3 || envelope[3] is FrameFlags || envelope[3] is byte);

            if (number == 2)
                return envelope[2] is byte[] removed && removed.Length > 0 && removed.Length <= MaxStreamsPerPlayer;
            if (number != 1 || !(envelope[2] is object[] entries) ||
                entries.Length == 0 || entries.Length > MaxStreamsPerPlayer) return false;
            foreach (object entry in entries)
            {
                if (!(entry is Dictionary<byte, object> fields) ||
                    !fields.TryGetValue(1, out object id) || !(id is byte voiceId) || voiceId == 0 ||
                    !fields.TryGetValue(11, out object seq) || !(seq is byte) ||
                    !fields.TryGetValue(12, out object codec) ||
                    !(codec is Codec || codec is int) ||
                    !fields.TryGetValue(10, out object view) || !(view is int viewId) || viewId <= 0)
                    return false;

                for (byte key = 2; key <= 9; key++)
                {
                    if (fields.TryGetValue(key, out object value) ? !(value is int) : key <= 5)
                        return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(VoiceClient), nameof(VoiceClient.onVoiceInfo))]
    internal static class VoiceStreamCountGuard
    {
        private static readonly ConditionalWeakTable<Dictionary<byte, RemoteVoice>, VoiceReceiveBudget> Starts =
            new ConditionalWeakTable<Dictionary<byte, RemoteVoice>, VoiceReceiveBudget>();

        internal static bool Prefix(VoiceClient __instance, int playerId, byte voiceId)
        {
            if (!AntiCrashPatches.enabled) return true;
            return playerId > 0 && voiceId != 0 &&
                   (!__instance.remoteVoices.TryGetValue(playerId, out var streams) ||
                    (streams.Count < VoiceEnvelopeGuard.MaxStreamsPerPlayer && !streams.ContainsKey(voiceId) &&
                     Starts.GetValue(streams, _ => new VoiceReceiveBudget(4)).TryTake(1, 4)));
        }
    }

    internal sealed class VoiceReceiveBudget
    {
        private double tokens;
        private long last = Stopwatch.GetTimestamp();

        internal VoiceReceiveBudget(int initialTokens) { tokens = initialTokens; }

        internal bool TryTake(double perSecond, double capacity)
        {
            lock (this)
            {
                long now = Stopwatch.GetTimestamp();
                double seconds = (now - last) / (double)Stopwatch.Frequency;
                last = now;
                tokens = System.Math.Min(capacity, tokens + seconds * perSecond);
                if (tokens < 1) return false;
                tokens--;
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(VoiceClient), nameof(VoiceClient.onFrame))]
    internal static class VoiceStreamFrameGuard
    {
        private static readonly ConditionalWeakTable<RemoteVoice, VoiceReceiveBudget> Budgets =
            new ConditionalWeakTable<RemoteVoice, VoiceReceiveBudget>();
        internal static bool Prefix(VoiceClient __instance, int playerId, byte voiceId, bool isLocalPlayer)
        {
            if (!AntiCrashPatches.enabled || isLocalPlayer) return true;
            if (!__instance.remoteVoices.TryGetValue(playerId, out var streams) ||
                !streams.TryGetValue(voiceId, out RemoteVoice stream) || !VoiceInfoCrash.IsSupportedVoice(stream.Info))
                return false;

            var budget = Budgets.GetValue(stream, _ => new VoiceReceiveBudget(8));
            double framesPerSecond = 1000000.0 / stream.Info.FrameDurationUs;
            return budget.TryTake(framesPerSecond * 1.1, 8 + framesPerSecond * 0.25);
        }
    }
}
