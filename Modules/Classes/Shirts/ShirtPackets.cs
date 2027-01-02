/*
 * ii's Stupid Menu  Modules/Classes/Shirts/ShirtPackets.cs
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

using ExitGames.Client.Photon;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace iiMenu.Modules.Classes.Shirts
{
    /// <summary>What somebody wears, as it goes over the network. Only names are sent, never files.</summary>
    public sealed class ShirtOutfit
    {
        public const int MostShirts = 8, LongestName = 128;

        public readonly List<(string id, int color, byte fallback)> shirts = new List<(string, int, byte)>();
        public byte tagOffset;

        public bool Same(ShirtOutfit other) => other != null && tagOffset == other.tagOffset && shirts.SequenceEqual(other.shirts);

        public static bool IsColor(int color) => color == -1 || color >= 0 && color < 1 << 24 && (color & 255) <= 9 && (color >> 8 & 255) <= 9 && color >> 16 <= 9;
    }

    /// <summary>Our own packets, and those of GorillaShirts 2.4. Both only ever read into plain values and say no to everything else.</summary>
    public static class ShirtPackets
    {
        public enum Kind : byte { Hello = 1, State, Bye }

        private const byte Version = 1;
        private const int LargestPacket = 1200;

        public static byte[] Write(Kind kind, ShirtOutfit outfit)
        {
            using MemoryStream stream = new MemoryStream();
            using BinaryWriter writer = new BinaryWriter(stream);
            writer.Write(Version);
            writer.Write((byte)kind);
            if (kind != Kind.Bye)
            {
                writer.Write(outfit.tagOffset);
                long countAt = stream.Position;
                byte count = 0;
                writer.Write(count);
                foreach ((string id, int color, byte fallback) in outfit.shirts.Take(ShirtOutfit.MostShirts))
                {
                    if (stream.Length + Encoding.UTF8.GetByteCount(id) + 8 > LargestPacket)
                        break;
                    writer.Write(id);
                    writer.Write(color);
                    writer.Write(fallback);
                    count++;
                }
                stream.Position = countAt;
                writer.Write(count);
            }
            writer.Flush();
            return stream.ToArray();
        }

        public static bool Read(byte[] packet, out Kind kind, out ShirtOutfit outfit)
        {
            kind = 0;
            outfit = null;
            if (packet == null || packet.Length < 2 || packet.Length > LargestPacket || packet[0] != Version || packet[1] < (byte)Kind.Hello || packet[1] > (byte)Kind.Bye)
                return false;
            kind = (Kind)packet[1];
            if (kind == Kind.Bye)
                return packet.Length == 2;

            try
            {
                using MemoryStream stream = new MemoryStream(packet, 2, packet.Length - 2);
                using BinaryReader reader = new BinaryReader(stream);
                ShirtOutfit read = new ShirtOutfit { tagOffset = Math.Min(reader.ReadByte(), (byte)ShirtWearer.MostTagOffset) };
                int count = reader.ReadByte();
                if (count > ShirtOutfit.MostShirts)
                    return false;
                for (int i = 0; i < count; i++)
                {
                    string id = reader.ReadString();
                    int color = reader.ReadInt32();
                    byte fallback = reader.ReadByte();
                    if (!Add(read, id, color, fallback))
                        return false;
                }
                if (stream.Position != stream.Length)
                    return false;
                outfit = read;
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is FormatException || exception is ArgumentException || exception is OverflowException)
            {
                return false;
            }
        }

        private static bool Add(ShirtOutfit outfit, string id, int color, int fallback)
        {
            if (string.IsNullOrEmpty(id) || id.Length > ShirtOutfit.LongestName || outfit.shirts.Any(shirt => shirt.id == id))
                return false;
            outfit.shirts.Add((id, ShirtOutfit.IsColor(color) ? color : -1, (byte)(fallback >= 0 && fallback < ShirtFallbacks.Count ? fallback : 0)));
            return true;
        }

        public static Hashtable WriteMod(ShirtOutfit outfit) => new Hashtable
        {
            { "TagOffset", (int)outfit.tagOffset },
            { "Fallbacks", outfit.shirts.Select(shirt => (int)shirt.fallback).ToArray() },
            { "Colours", outfit.shirts.Select(shirt => shirt.color).ToArray() },
            { "Shirts", outfit.shirts.Select(shirt => shirt.id).ToArray() }
        };

        /// <summary>GorillaShirts only sends what it has, so anything that is missing stays as it was.</summary>
        public static bool ReadMod(object content, ShirtOutfit before, out ShirtOutfit outfit)
        {
            outfit = null;
            if (!(content is Hashtable table) || table.Count > 16)
                return false;

            ShirtOutfit read = new ShirtOutfit { tagOffset = before?.tagOffset ?? 0 };
            if (table.TryGetValue("TagOffset", out object offset) && offset is int tag)
                read.tagOffset = (byte)Math.Max(0, Math.Min(tag, ShirtWearer.MostTagOffset));
            int[] colors = table.TryGetValue("Colours", out object painted) ? painted as int[] : null, fallbacks = table.TryGetValue("Fallbacks", out object spare) ? spare as int[] : null;
            if (table.TryGetValue("Shirts", out object worn) && worn is string[] names)
            {
                for (int i = 0; i < names.Length && i < ShirtOutfit.MostShirts; i++)
                    Add(read, names[i], colors != null && i < colors.Length ? colors[i] : -1, fallbacks != null && i < fallbacks.Length ? fallbacks[i] : 0);
            }
            else if (before != null)
                read.shirts.AddRange(before.shirts);
            outfit = read;
            return true;
        }
    }

    /// <summary>Shirts of the Default pack that stand in for one you don't have, in the order GorillaShirts numbers them.</summary>
    public static class ShirtFallbacks
    {
        private static readonly string[] names = { null, "Longsleeve Shirt", "Turtleneck", "Tee Shirt", "Hoodie", "Overcoat", "Croptop", "Silly's Croptop", "Steady's Hoodie" };

        public static int Count => names.Length;
        public static string IdOf(int fallback) => fallback > 0 && fallback < names.Length ? "Default/" + names[fallback] : null;
    }
}
