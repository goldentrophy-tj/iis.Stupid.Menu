/*
 * ii's Stupid Menu  Libraries/Networking/Bots/BotApi.cs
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

using System;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Libraries.Networking.Bots
{
    public enum BotKind
    {
        Internal,
        External
    }

    /// <summary>
    /// One bot, as seen by other mods. This is the stable surface: every bot
    /// system in the menu (and any future in-process SteamKit transport) is
    /// driven through these calls, so a mod can move, pose, emote, speak and
    /// grab a bot without knowing which transport backs it.
    /// </summary>
    public interface IBot
    {
        string Id { get; }
        string Nickname { get; set; }
        BotKind Kind { get; }
        int Slot { get; }
        bool IsConnected { get; }

        Vector3 Position { get; }
        Quaternion Rotation { get; }

        void MoveTo(Vector3 position);
        void Teleport(Vector3 position);
        void LookAt(Vector3 target);
        void SetRotation(Quaternion rotation);

        void PlayEmote(int index);
        void StopEmote();

        /// <summary>Relays 16 kHz mono s16 little-endian PCM through the bot's voice.</summary>
        void Speak(byte[] pcm16kMono, bool loop = false);
        void StopSpeaking();
        void Mute(bool mute);

        /// <summary>Holds the bot at a world position (like a hand grab), or releases with null.</summary>
        void SetGrab(Vector3? holdPosition);

        void Leave();
    }

    public sealed class BotSpawnOptions
    {
        public BotKind Kind = BotKind.Internal;
        public string Room;
        public string Nickname = "bot{RAND(4)}";
        public int Count = 1;
        // External only:
        public string AccountUser;
        public string AccountPassword;
        public string SharedSecret;
    }

    /// <summary>
    /// Public entry point for driving bots from any mod. Holds the live registry
    /// and fires join/leave events. Feature code lives in the bot systems; this
    /// only routes calls, so adding a capability means extending IBot once.
    /// </summary>
    public static class BotApi
    {
        public static event Action<IBot> OnBotJoined;
        public static event Action<IBot> OnBotLeft;

        private static readonly List<IBot> bots = new List<IBot>();

        public static IReadOnlyList<IBot> Bots => bots;

        public static IBot[] Find(BotKind kind)
        {
            List<IBot> result = new List<IBot>();
            for (int i = 0; i < bots.Count; i++)
                if (bots[i].Kind == kind)
                    result.Add(bots[i]);
            return result.ToArray();
        }

        public static IBot Get(string id)
        {
            for (int i = 0; i < bots.Count; i++)
                if (bots[i].Id == id)
                    return bots[i];
            return null;
        }

        // ---- registry plumbing (called by the transports) ----
        internal static void Register(IBot bot)
        {
            if (bot == null || bots.Contains(bot))
                return;
            bots.Add(bot);
            try { OnBotJoined?.Invoke(bot); } catch { }
        }

        internal static void Unregister(IBot bot)
        {
            if (bot == null || !bots.Remove(bot))
                return;
            try { OnBotLeft?.Invoke(bot); } catch { }
        }

        internal static void Clear(BotKind kind)
        {
            for (int i = bots.Count - 1; i >= 0; i--)
                if (bots[i].Kind == kind)
                    Unregister(bots[i]);
        }

        // ---- helpers over the whole set ----

        /// <summary>Moves every bot of the given kind to the matching position (index-aligned).</summary>
        public static void MoveAllTo(BotKind kind, Vector3[] positions)
        {
            IBot[] set = Find(kind);
            int n = Mathf.Min(set.Length, positions?.Length ?? 0);
            for (int i = 0; i < n; i++)
                set[i].MoveTo(positions[i]);
        }

        /// <summary>Arranges every bot of the given kind evenly around a circle and keeps them there.</summary>
        public static void OrbitAll(BotKind kind, Vector3 center, float radius, float degreesPerSecond)
        {
            IBot[] set = Find(kind);
            float t = Time.time * degreesPerSecond * Mathf.Deg2Rad;
            for (int i = 0; i < set.Length; i++)
            {
                float a = t + Mathf.PI * 2f * i / Mathf.Max(1, set.Length);
                set[i].MoveTo(center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Mathf.Max(0.5f, radius));
            }
        }

        public static void DespawnAll(BotKind kind)
        {
            IBot[] set = Find(kind);
            for (int i = 0; i < set.Length; i++)
                set[i].Leave();
            Clear(kind);
        }

        /// <summary>
        /// Starts a bot set. Internal bots are hosted from this client; external
        /// bots launch the engine. Per-bot control goes through the returned IBots.
        /// </summary>
        public static void Spawn(BotSpawnOptions options)
        {
            if (options == null) return;

            if (options.Kind == BotKind.Internal)
            {
                PhotonBots.Enable();
                return;
            }

            ExternalPhotonBots.BotCount = Mathf.Clamp(options.Count, 1, 10);
            if (!string.IsNullOrEmpty(options.Room)) ExternalPhotonBots.Room = options.Room;
            if (!string.IsNullOrEmpty(options.Nickname)) ExternalPhotonBots.Nickname = options.Nickname;
            ExternalPhotonBots.Enable();
        }

        public static void DespawnAll()
        {
            DespawnAll(BotKind.Internal);
            DespawnAll(BotKind.External);
        }
    }
}
