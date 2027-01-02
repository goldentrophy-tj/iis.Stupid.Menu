/*
 * ii's Stupid Menu  Modules/Classes/Hands/SpellNet.cs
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

using iiMenu.Modules.Classes.Toys;
using ExitGames.Client.Photon;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Networking;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Hands
{
    /// <summary>What one cast of a spell sends. Where it starts is not in it, that is always the head of whoever sent it.</summary>
    public struct SpellCast
    {
        public const byte Version = 1;
        public const int Size = 7;
        public const float Furthest = 30f;

        public Spell spell;
        public bool left;
        public float yaw, pitch, distance;

        public byte[] Write()
        {
            ushort around = (ushort)Mathf.RoundToInt(Mathf.Repeat(yaw, 360f) / 360f * 65535f);
            short up = (short)Mathf.RoundToInt(Mathf.Clamp(pitch, -90f, 90f) / 90f * 32767f);
            return new[] { Version, (byte)((byte)spell | (left ? 128 : 0)), (byte)around, (byte)(around >> 8), (byte)up, (byte)(up >> 8), (byte)Mathf.RoundToInt(Mathf.Clamp01(distance / Furthest) * 255f) };
        }

        public static bool Read(byte[] packet, out SpellCast cast)
        {
            cast = default;
            if (packet == null || packet.Length != Size || packet[0] != Version)
                return false;
            cast.spell = (Spell)(packet[1] & 127);
            cast.left = (packet[1] & 128) != 0;
            cast.yaw = (packet[2] | packet[3] << 8) / 65535f * 360f;
            cast.pitch = Mathf.Clamp((short)(packet[4] | packet[5] << 8) / 32767f, -1f, 1f) * 90f;
            cast.distance = packet[6] / 255f * Furthest;
            return cast.spell >= Spell.Shield && cast.spell <= Spell.Fire;
        }
    }

    /// <summary>Shows your spells to everyone who has Drawn Spells on too. Nobody ever answers, and without the mod a packet is thrown away.</summary>
    public static class SpellNet
    {
        private const string Command = "handsSpell";
        private const float Gap = 0.35f, SeenFrom = 40f;

        public static bool FriendsOnly;

        private static readonly Dictionary<int, float> nextAt = new Dictionary<int, float>();
        private static string room = "";

        private static bool InRoom => ManagerRegistry.NetworkSystem.InRoom && PhotonNetwork.InRoom;

        public static void Send(SpellCast cast)
        {
            if (!InRoom)
                return;
            RaiseEventOptions options = FriendsOnly ? new RaiseEventOptions { TargetActors = Friends.GetAllNetworkActorNumbers() } : new RaiseEventOptions { Receivers = ReceiverGroup.Others };
            if (!FriendsOnly || options.TargetActors.Length > 0)
                PhotonNetwork.RaiseEvent(Friends.FriendByte, new object[] { Command, cast.Write() }, options, SendOptions.SendReliable);
        }

        public static void Receive(EventData data)
        {
            if (!Spells.On || data.Code != Friends.FriendByte || !InRoom || !(data.CustomData is object[] args) || args.Length < 2 || !(args[0] is string command) || command != Command || !(args[1] is byte[] packet) || !SpellCast.Read(packet, out SpellCast cast))
                return;
            Player sender = PhotonNetwork.CurrentRoom.GetPlayer(data.Sender);
            if (sender == null || sender.IsLocal || FriendsOnly && !Friends.IsPlayerFriend(sender) || !ToyPlayer.Ready)
                return;
            if (room != PhotonNetwork.CurrentRoom.Name)
            {
                room = PhotonNetwork.CurrentRoom.Name;
                nextAt.Clear();
            }
            if (nextAt.TryGetValue(data.Sender, out float at) && Time.unscaledTime < at)
                return;
            nextAt[data.Sender] = Time.unscaledTime + Gap;
            VRRig rig = Players.GetVRRigFromPlayer(sender);
            if (rig != null && rig.headMesh != null && (rig.headMesh.transform.position - ToyPlayer.Head).sqrMagnitude < SeenFrom * SeenFrom)
                Spells.Cast(cast, rig);
        }
    }
}
