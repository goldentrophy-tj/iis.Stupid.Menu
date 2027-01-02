/*
 * ii's Stupid Menu  Modules/Classes/Flags/FlagRecord.cs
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
using System.Text;
using UnityEngine;

namespace iiMenu.Modules.Classes.Flags
{
    /// <summary>One flag the way it is sent to others. For held and worn flags foot and turn are measured from the hand or the body.</summary>
    public struct FlagRecord
    {
        public const int MostFlags = 32, LongestCode = 12;
        public const float Smallest = 0.02f, Biggest = 6f, Longest = 24f;

        public ushort id;
        public FlagState state;
        public bool left;
        public string code;
        public Color32 color;
        public float aspect, size, length;
        public Vector3 foot, normal, velocity, spin;
        public Quaternion turn;

        public void Write(BinaryWriter writer)
        {
            writer.Write(id);
            writer.Write((byte)((int)state | (left ? 128 : 0)));
            writer.Write((byte)code.Length);
            writer.Write(Encoding.ASCII.GetBytes(code));
            writer.Write(color.r);
            writer.Write(color.g);
            writer.Write(color.b);
            ToyNet.Small(writer, aspect);
            ToyNet.Small(writer, size);
            ToyNet.Small(writer, length);
            ToyNet.Write(writer, foot);
            ToyNet.Write(writer, turn);
            ToyNet.SmallVector(writer, normal);
            if (state != FlagState.Flying)
                return;
            ToyNet.SmallVector(writer, velocity);
            ToyNet.SmallVector(writer, spin);
        }

        /// <summary>Throws when the packet is broken.</summary>
        public static FlagRecord Read(BinaryReader reader)
        {
            FlagRecord record = new FlagRecord { id = reader.ReadUInt16() };
            byte kind = reader.ReadByte();
            record.left = (kind & 128) != 0;
            record.state = (FlagState)(kind & 127);
            int count = reader.ReadByte();
            if (record.state > FlagState.Lying || count > LongestCode)
                throw new InvalidDataException("Bad flag");
            byte[] code = reader.ReadBytes(count);
            if (code.Length != count)
                throw new EndOfStreamException();
            foreach (byte letter in code)
                if (letter != '-' && (letter < '0' || letter > '9') && (letter < 'a' || letter > 'z'))
                    throw new InvalidDataException("Bad flag code");
            record.code = Encoding.ASCII.GetString(code);
            record.color = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), 255);
            record.aspect = ToyNet.ReadNumber(reader, 0.4f, 3f);
            record.size = ToyNet.ReadNumber(reader, Smallest, Biggest);
            record.length = ToyNet.ReadNumber(reader, Smallest, Longest);
            record.foot = ToyNet.ReadPoint(reader);
            record.turn = ToyNet.ReadRotation(reader);
            Vector3 normal = ToyNet.ReadSmall(reader);
            record.normal = normal.sqrMagnitude > 0.01f ? normal.normalized : Vector3.up;
            if (record.state <= FlagState.Worn && record.foot.sqrMagnitude > 1600f)
                throw new InvalidDataException("A flag too far from its hand");
            if (record.state != FlagState.Flying)
                return record;
            record.velocity = Vector3.ClampMagnitude(ToyNet.ReadSmall(reader), 60f);
            record.spin = Vector3.ClampMagnitude(ToyNet.ReadSmall(reader), 25f);
            return record;
        }
    }
}
