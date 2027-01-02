/*
 * ii's Stupid Menu  Modules/Classes/Builders/BuildRecord.cs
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

namespace iiMenu.Modules.Classes.Builders
{
    public enum BuildKind : byte { Nail, Zipline, Rail, Cannon, Target }

    /// <summary>One placed thing the way it is sent to others.</summary>
    public struct BuildRecord
    {
        public const int Kinds = 5, Bytes = 31;
        public const float Smallest = 0.05f, Biggest = 5f, ShortestLine = 0.8f, LongestZipline = 90f, LongestRail = 40f;

        public BuildKind kind;
        public ushort id;
        public float size;
        /// <summary>A nail has its place and the way out of the wall, a zipline and a rail both ends, a target its middle and normal, and a cannon its foot and its yaw and pitch.</summary>
        public Vector3 from, to;

        public static int Most(BuildKind kind) => kind switch
        {
            BuildKind.Nail => 40,
            BuildKind.Zipline => 12,
            BuildKind.Rail => 24,
            _ => 1
        };

        public static float Longest(BuildKind kind) => kind == BuildKind.Zipline ? LongestZipline : LongestRail;

        public static bool Line(BuildKind kind) => kind == BuildKind.Zipline || kind == BuildKind.Rail;

        public void Write(BinaryWriter writer)
        {
            writer.Write((byte)kind);
            writer.Write(id);
            ToyNet.Small(writer, size);
            ToyNet.Write(writer, from);
            if (Line(kind))
                ToyNet.Write(writer, to);
            else
                ToyNet.SmallVector(writer, to);
        }

        /// <summary>Throws when the packet is broken.</summary>
        public static BuildRecord Read(BinaryReader reader)
        {
            BuildRecord record = new BuildRecord { kind = (BuildKind)reader.ReadByte(), id = reader.ReadUInt16(), size = ToyNet.ReadNumber(reader, Smallest, Biggest), from = ToyNet.ReadPoint(reader) };
            if ((int)record.kind >= Kinds)
                throw new InvalidDataException("Bad kind of thing");
            record.to = Line(record.kind) ? ToyNet.ReadPoint(reader) : ToyNet.ReadSmall(reader);
            if (Line(record.kind))
            {
                float length = Vector3.Distance(record.from, record.to);
                if (length < ShortestLine * Smallest || length > Longest(record.kind) * 1.01f)
                    throw new InvalidDataException("Bad length");
            }
            else if (record.kind == BuildKind.Cannon)
                record.to = Aimed(record.to.x, record.to.y);
            else
                record.to = record.to.sqrMagnitude > 0.01f ? record.to.normalized : Vector3.up;
            return record;
        }

        public static Vector3 Aimed(float yaw, float pitch) => new Vector3(Mathf.Repeat(yaw, 360f), Mathf.Clamp(pitch, 5f, 85f));
    }
}
