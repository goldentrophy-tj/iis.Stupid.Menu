/*
 * ii's Stupid Menu  Modules/Classes/Props/PropThing.cs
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
using System.IO;
using UnityEngine;

namespace iiMenu.Modules.Classes.Props
{
    // Sent as numbers, so only add new ones at the end
    public enum PropKind : byte { Ball, Dot, Rod, Bobber, Fish, Tool, Sandbox }

    /// <summary>Moves a copy evenly from one packet to the next.</summary>
    public struct PropTrack
    {
        private const float Blend = 0.13f;
        private Vector3 at, to;
        private Quaternion turn, turnTo;
        private float left, heardAt;
        private bool started;

        public void Push(Vector3 position, Quaternion rotation, float jump = 8f)
        {
            if (!started || (position - at).sqrMagnitude > jump * jump)
                (at, turn, started) = (position, rotation, true);
            float gap = Time.unscaledTime - heardAt;
            (to, turnTo, left, heardAt) = (position, rotation, gap < 0.9f ? Mathf.Max(Blend, gap * 1.25f) : Blend, Time.unscaledTime);
        }

        public void Now(float delta, out Vector3 position, out Quaternion rotation)
        {
            float along = left <= delta ? 1f : delta / left;
            left -= delta;
            position = at = Vector3.Lerp(at, to, along);
            rotation = turn = Quaternion.Slerp(turn, turnTo, along);
        }
    }

    /// <summary>One thing of the prop mods that others see: a ball, a dot, a rod, a fish or a prop of the sandbox.</summary>
    public sealed class PropThing
    {
        public PropKind kind;
        public ushort id, extra;
        /// <summary>0 is in the world, 1 and 2 are in the left and the right hand of its owner.</summary>
        public byte hand;
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity;
        public float size = 1f;

        /// <summary>Everything from here on is only used on this computer.</summary>
        public int actor;
        public GameObject model;
        public PropTrack track;
        public float seenAt, sentAt = -99f;
        /// <summary>Somebody here decides where it is shown, until the frame after this one.</summary>
        public int ledFrame = -9;
        private Vector3 sentPosition;
        private Quaternion sentRotation = Quaternion.identity;
        private ushort sentExtra;
        private byte sentHand;

        public bool Changed => sentExtra != extra || sentHand != hand || (position - sentPosition).sqrMagnitude > 0.000025f || Quaternion.Angle(rotation, sentRotation) > 1.5f;

        public void Sent(float now) => (sentAt, sentPosition, sentRotation, sentExtra, sentHand) = (now, position, rotation, extra, hand);

        public void Write(BinaryWriter writer)
        {
            writer.Write(id);
            writer.Write((byte)kind);
            writer.Write(hand);
            writer.Write(extra);
            ToyNet.Write(writer, position);
            ToyNet.Write(writer, rotation);
            ToyNet.Small(writer, size);
        }

        /// <summary>Gives null for a kind this version does not know.</summary>
        public static PropThing Read(BinaryReader reader)
        {
            PropThing thing = new PropThing { id = reader.ReadUInt16(), kind = (PropKind)reader.ReadByte(), hand = reader.ReadByte(), extra = reader.ReadUInt16(), position = ToyNet.ReadPoint(reader), rotation = ToyNet.ReadRotation(reader), size = ToyNet.ReadNumber(reader, 0.02f, 6f) };
            if (thing.hand > 2)
                throw new System.IO.InvalidDataException("Bad hand in a prop packet");
            if (thing.hand != 0 && thing.position.sqrMagnitude > 1f)
                thing.position = Vector3.zero;
            return thing.kind > PropKind.Sandbox || thing.kind == PropKind.Sandbox && (thing.extra & 63) >= PropDesign.All.Length ? null : thing;
        }
    }
}
