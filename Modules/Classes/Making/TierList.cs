/*
 * ii's Stupid Menu  Modules/Classes/Making/TierList.cs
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

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Making
{
    public sealed class TierCard
    {
        public string name = "", cosmetic = "";
        /// <summary>A picture from your disk. It is never sent.</summary>
        public string file;
    }

    /// <summary>The cards and which row they are in. Whoever owns the board decides, others ask.</summary>
    public sealed class TierList
    {
        public const int MostCards = 60, MostName = 24, Tray = 6, Rows = 7, MostId = 24;
        public static readonly string[] RowNames = { "S", "A", "B", "C", "D", "F" };

        public string title = "";
        public byte serial;
        public readonly List<TierCard> cards = new List<TierCard>();
        public readonly List<byte>[] rows = Enumerable.Range(0, Rows).Select(_ => new List<byte>()).ToArray();
        private int expected;

        /// <summary>False while a part of it is still on the way.</summary>
        public bool Whole => cards.Count == expected;

        public void Fill(string title, IEnumerable<TierCard> from)
        {
            this.title = title;
            serial++;
            cards.Clear();
            cards.AddRange(from.Take(MostCards));
            expected = cards.Count;
            Reset();
        }

        public void Reset()
        {
            foreach (List<byte> row in rows)
                row.Clear();
            for (int i = 0; i < cards.Count; i++)
                rows[Tray].Add((byte)i);
        }

        public bool Move(int card, int row, int place)
        {
            if (card < 0 || card >= cards.Count || row < 0 || row >= Rows)
                return false;
            int from = Array.FindIndex(rows, one => one.Contains((byte)card)), before = from < 0 ? -1 : rows[from].IndexOf((byte)card);
            if (from < 0)
                return false;
            rows[from].RemoveAt(before);
            rows[row].Insert(Mathf.Clamp(place, 0, rows[row].Count), (byte)card);
            return true;
        }

        /// <summary>Squares as big as they can be for this many cards, in lines from the top left.</summary>
        public static float Fit(Vector2 area, int count, float most)
        {
            for (float size = most; size > 20f; size -= 2f)
                if (Mathf.Floor(area.x / size) * Mathf.Floor(area.y / size) >= count)
                    return size;
            return 20f;
        }

        public static Rect Spot(Rect area, float size, int index)
        {
            int line = Mathf.Max(1, (int)(area.width / size));
            return new Rect(area.x + index % line * size, area.y + index / line * size, size, size);
        }

        /// <summary>Which place in a row a card goes to when it is let go here.</summary>
        public static int PlaceAt(Rect area, float size, int count, Vector2 spot)
        {
            int line = Mathf.Max(1, (int)(area.width / size)), x = Mathf.Clamp(Mathf.RoundToInt((spot.x - area.x) / size), 0, line), y = Mathf.Max(0, (int)((spot.y - area.y) / size));
            return Mathf.Clamp(y * line + x, 0, count);
        }

        /// <summary>One card on each line of a text file. Empty lines and lines that start with # are left out.</summary>
        public static List<TierCard> Lines(string text, Func<string, int, string> clean) =>
            text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0 && line[0] != '#').Select(line => clean(line, MostName)).Where(line => line.Length > 0).Distinct().Take(MostCards).Select(line => new TierCard { name = line }).ToList();

        #region Packets

        private const int PerRecord = 16;

        /// <summary>The writers for everything about the cards, in the order they have to arrive.</summary>
        public IEnumerable<(MakeKind, Action<BinaryWriter>)> Pack()
        {
            int first = 0;
            do
            {
                int from = first;
                yield return (MakeKind.Board, writer =>
                {
                    writer.Write(serial);
                    writer.Write((byte)cards.Count);
                    writer.Write((byte)from);
                    writer.Write(title);
                    for (int i = from; i < Mathf.Min(from + PerRecord, cards.Count); i++)
                    {
                        writer.Write(cards[i].name);
                        writer.Write(cards[i].cosmetic);
                    }
                });
                first += PerRecord;
            }
            while (first < cards.Count);
            yield return (MakeKind.BoardOrder, WriteOrder);
        }

        public void WriteOrder(BinaryWriter writer)
        {
            writer.Write(serial);
            foreach (List<byte> row in rows)
            {
                writer.Write((byte)row.Count);
                foreach (byte card in row)
                    writer.Write(card);
            }
        }

        public bool Read(BinaryReader reader, Func<string, int, string> filter)
        {
            byte number = reader.ReadByte();
            int count = reader.ReadByte(), first = reader.ReadByte();
            string name = filter(reader.ReadString(), 40);
            if (count > MostCards || first > count)
                return false;
            if (first == 0)
            {
                serial = number;
                title = name;
                expected = count;
                cards.Clear();
                foreach (List<byte> row in rows)
                    row.Clear();
            }
            else if (number != serial || first != cards.Count || count != expected)
                return false;
            for (int i = first; i < Mathf.Min(first + PerRecord, count); i++)
            {
                string card = filter(reader.ReadString(), MostName), cosmetic = reader.ReadString();
                cards.Add(new TierCard { name = card.Length == 0 ? "Card" : card, cosmetic = cosmetic.Length <= MostId ? cosmetic : "" });
            }
            if (Whole)
                Reset();
            return true;
        }

        public bool ReadOrder(BinaryReader reader)
        {
            if (reader.ReadByte() != serial || !Whole)
                return false;
            List<byte>[] next = new List<byte>[Rows];
            HashSet<byte> seen = new HashSet<byte>();
            for (int row = 0; row < Rows; row++)
            {
                next[row] = new List<byte>();
                int count = reader.ReadByte();
                for (int i = 0; i < count; i++)
                {
                    byte card = reader.ReadByte();
                    if (card >= cards.Count || !seen.Add(card))
                        return false;
                    next[row].Add(card);
                }
            }
            if (seen.Count != cards.Count)
                return false;
            for (int row = 0; row < Rows; row++)
            {
                rows[row].Clear();
                rows[row].AddRange(next[row]);
            }
            return true;
        }

        #endregion
    }
}
