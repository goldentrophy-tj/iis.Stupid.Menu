/*
 * ii's Stupid Menu  Libraries/Networking/Bots/BotManager.cs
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

using System.Collections.Generic;
using iiMenu.Libraries.Core;
using UnityEngine;

namespace iiMenu.Libraries.Networking.Bots
{
    /// <summary>
    /// Keeps the BotApi registry in sync with the live bot systems and provides
    /// the per-bot adapters. Other mods never touch PhotonBots/ExternalPhotonBots
    /// directly; they use BotApi + IBot.
    /// </summary>
    public static class BotManager
    {
        private static readonly List<ManagedBot> internalBots = new List<ManagedBot>();
        private static readonly List<ManagedBot> externalBots = new List<ManagedBot>();

        /// <summary>Reconciles the registry with how many bots each system currently has.</summary>
        public static void Refresh()
        {
            Sync(internalBots, BotKind.Internal, PhotonBots.ConnectedCount);
            Sync(externalBots, BotKind.External, ExternalPhotonBots.Enabled ? Mathf.Max(0, ExternalPhotonBots.BotCount) : 0);
        }

        private static void Sync(List<ManagedBot> list, BotKind kind, int desired)
        {
            while (list.Count > desired)
            {
                ManagedBot bot = list[list.Count - 1];
                list.RemoveAt(list.Count - 1);
                BotApi.Unregister(bot);
            }

            while (list.Count < desired)
            {
                ManagedBot bot = new ManagedBot(kind, list.Count);
                list.Add(bot);
                BotApi.Register(bot);
            }
        }

        internal static void SetTarget(BotKind kind, int slot, Vector3 pos)
        {
            if (kind == BotKind.Internal) PhotonBots.SlotTargets[slot] = pos;
            else ExternalPhotonBots.SlotTargets[slot] = pos;
        }

        internal static void SetRotation(BotKind kind, int slot, Quaternion rot)
        {
            if (kind == BotKind.Internal) PhotonBots.SlotRotations[slot] = rot;
            else ExternalPhotonBots.SlotRotations[slot] = rot;
        }

        internal static void ClearTarget(BotKind kind, int slot)
        {
            if (kind == BotKind.Internal) { PhotonBots.SlotTargets.Remove(slot); PhotonBots.SlotRotations.Remove(slot); }
            else { ExternalPhotonBots.SlotTargets.Remove(slot); ExternalPhotonBots.SlotRotations.Remove(slot); }
        }

        internal static void Emote(BotKind kind, int slot, int index)
        {
            Modules.Categories.Movement.FortniteEmotes.ReadList();
            if (index < 0 || index >= EmoteLibrary.Emotes.Length) return;

            string id = EmoteLibrary.Emotes[index].id;
            if (kind == BotKind.Internal) { PhotonBots.Emote = id; PhotonBots.PlayEmote(); }
            else { ExternalPhotonBots.Emote = id; ExternalPhotonBots.PlayEmote(); }
        }

        internal static void StopEmote(BotKind kind)
        {
            if (kind == BotKind.Internal) PhotonBots.StopEmote();
            else ExternalPhotonBots.StopEmote();
        }
    }

    internal sealed class ManagedBot : IBot
    {
        public ManagedBot(BotKind kind, int slot)
        {
            Kind = kind;
            Slot = slot;
            Id = (kind == BotKind.Internal ? "internal-" : "external-") + slot;
        }

        public string Id { get; }
        public string Nickname { get; set; } = "";
        public BotKind Kind { get; }
        public int Slot { get; }
        public bool IsConnected => Kind == BotKind.Internal ? Slot < PhotonBots.ConnectedCount : ExternalPhotonBots.Enabled;

        public Vector3 Position { get; private set; }
        public Quaternion Rotation { get; private set; } = Quaternion.identity;

        public void MoveTo(Vector3 position)
        {
            Position = position;
            BotManager.SetTarget(Kind, Slot, position);
        }

        public void Teleport(Vector3 position) => MoveTo(position);

        public void LookAt(Vector3 target)
        {
            Vector3 dir = target - Position;
            if (dir.sqrMagnitude < 0.0001f) return;
            SetRotation(Quaternion.LookRotation(dir.normalized, Vector3.up));
        }

        public void SetRotation(Quaternion rotation)
        {
            Rotation = rotation;
            BotManager.SetRotation(Kind, Slot, rotation);
        }

        public void PlayEmote(int index) => BotManager.Emote(Kind, Slot, index);
        public void StopEmote() => BotManager.StopEmote(Kind);

        // Per-bot live voice is not yet carried by the current transports; the
        // global mic relay (CopyMicrophone) is used instead. Kept for API stability.
        public void Speak(byte[] pcm16kMono, bool loop = false) { }
        public void StopSpeaking() { }
        public void Mute(bool mute) { }

        public void SetGrab(Vector3? holdPosition)
        {
            if (holdPosition.HasValue) MoveTo(holdPosition.Value);
            else BotManager.ClearTarget(Kind, Slot);
        }

        public void Leave()
        {
            BotManager.ClearTarget(Kind, Slot);
            BotApi.Unregister(this);
        }
    }
}
