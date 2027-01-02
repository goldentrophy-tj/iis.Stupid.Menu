/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbSigns.cs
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
using System.Text;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    public static partial class VbData
    {
        /// <summary>The wood is in the bits from 16 up. Below them a standing sign has one of 16 turns, and one on a wall the turn of who placed it.</summary>
        public const byte Sign = 188, WallSign = 189;
        /// <summary>One for each wood in the order of VbTrees. Oak has the id of the block.</summary>
        public const ushort FirstSign = 851;

        static partial void AddSigns()
        {
            string[] woods = { "Oak", "Birch", "Spruce", "Jungle", "Acacia", "Dark Oak", "Cherry" };
            VbPart[][] standing = new VbPart[VbTrees.Kinds * 16][], hanging = new VbPart[VbTrees.Kinds * 16][];
            for (int wood = 0; wood < VbTrees.Kinds; wood++)
            {
                VbPart[] stand = VbSigns.Board(wood, 28f / 3f, 22f / 3f, true), hang = VbSigns.Board(wood, 13f / 3f, 44f / 3f, false);
                for (int turn = 0; turn < 16; turn++)
                {
                    standing[wood << 4 | turn] = VbPart.Turned(stand, VbPart.Euler(0f, turn * 22.5f, 0f));
                    hanging[wood << 4 | turn] = VbPart.Turned(hang, VbPart.Euler(0f, (turn & 3) * 90f, 0f));
                }
            }
            VbBlock Board(byte id, VbPart[][] looks, Func<int, Bounds> reach)
            {
                VbBlock block = Block(id, "Oak Sign", 1f, VbTool.Axe, VbShape.Model);
                block.metas = VbTrees.Kinds * 16;
                block.passes = true;
                block.look = (meta, _) => looks[Math.Min(meta, looks.Length - 1)];
                block.face = (meta, _) => VbSigns.Boards + Math.Min(meta >> 4, VbTrees.Kinds - 1) * 2;
                block.reach = reach;
                block.item = meta => meta >> 4 == 0 ? Sign : (ushort)(FirstSign + (meta >> 4));
                block.ask = (_, held) => VbColors.Of(held) >= 0 ? VbAsk.Takes : VbAsk.No;
                block.hint = (_, held) => VbColors.Of(held) >= 0 ? "Dye" : "Edit";
                block.use = VbSigns.Dye;
                return block;
            }
            VbBlock sign = Board(Sign, standing, _ => new Bounds(new Vector3(8f, 8f, 8f), new Vector3(8f, 16f, 8f)));
            sign.stays = (cell, _) => VbWorld.Solid(cell + Vector3Int.down);
            sign.aim = spot => spot.side == 2 ? VbWorld.Value(Sign, Mathf.RoundToInt(spot.yaw / 22.5f) & 15) : spot.side == 3 ? (ushort)0 : VbWorld.Value(WallSign, spot.side == 0 ? 3 : spot.side == 1 ? 1 : spot.side == 4 ? 2 : 0);
            VbBlock wall = Board(WallSign, hanging, meta =>
            {
                Vector3 way = Ahead(meta & 3);
                return new Bounds(new Vector3(8f, 25f / 3f, 8f) + way * 7f, new Vector3(way.x != 0f ? 2f : 16f, 8f, way.z != 0f ? 2f : 16f));
            });
            Items.Remove(WallSign);
            wall.stays = (cell, value) => VbWorld.Solid(cell + Ahead(value >> 8 & 3));

            for (int wood = 0; wood < VbTrees.Kinds; wood++)
            {
                ushort id = sign.item(wood << 4);
                VbItem item = wood == 0 ? Items[Sign] : Thing(id, woods[wood] + " Sign");
                item.tile = VbSigns.SignItems + wood;
                item.stack = 16;
                item.fuel = 8f;
                item.tab = "Functional Blocks";
                item.meta = (byte)(wood << 4);
                item.places = Sign;
                Make(id, 3, true, (VbTrees.Plank(wood), 6), (Stick, 1));
            }
        }
    }

    /// <summary>What is written on signs. It is in the box of the cell.</summary>
    public static class VbSigns
    {
        internal const int Boards = VbTiles.Mechanics2 + 192, SignItems = VbTiles.Mechanics2 + 206;
        public const int Rows = 4, Wide = 15;
        private const int MostBytes = 255;

        public static bool Is(byte block) => block == VbData.Sign || block == VbData.WallSign;

        /// <summary>Each half of the board is 12 pixels wide in a picture of its own, and the edges and the post are next to the left one.</summary>
        internal static VbPart[] Board(int wood, float low, float near, bool post)
        {
            const float thick = 4f / 3f, half = 2f / 3f;
            int left = Boards + wood * 2, right = left + 1;
            Vector4 face = new Vector4(0f, 0f, 12f, 12f), edge = new Vector4(14f, 0f, 16f, 12f), cap = new Vector4(0f, 12f, 12f, 14f);
            List<VbPart> parts = new List<VbPart>
            {
                new VbPart(0f, low, near, 8f, low + 8f, near + thick, -1, left, left, left, right, left) { soft = true, uv = new[] { edge, edge, cap, cap, face, face } },
                new VbPart(8f, low, near, 16f, low + 8f, near + thick, left, -1, right, right, left, right) { soft = true, uv = new[] { edge, edge, cap, cap, face, face } }
            };
            if (post)
            {
                Vector4 stick = new Vector4(12f, 0f, 14f, 14f), foot = new Vector4(12f, 12f, 14f, 14f);
                parts.Add(new VbPart(8f - half, 0f, 8f - half, 8f + half, low, 8f + half, left, left, -1, left, left, left) { soft = true, uv = new[] { stick, stick, foot, foot, stick, stick } });
            }
            return parts.ToArray();
        }

        /// <summary>At most four rows, however it was written. Also for what others send.</summary>
        public static string Clean(string text)
        {
            StringBuilder all = new StringBuilder();
            int row = 0;
            foreach (string line in (text ?? "").Replace('|', '\n').Split('\n'))
            {
                string rest = new string(Array.FindAll(line.ToCharArray(), letter => !char.IsControl(letter))).Trim();
                do
                {
                    if (row == Rows)
                        return all.ToString().TrimEnd('\n');
                    int cut = rest.Length;
                    if (cut > Wide)
                    {
                        int space = rest.LastIndexOf(' ', Wide);
                        cut = space > 0 ? space : Wide;
                    }
                    all.Append(row++ == 0 ? "" : "\n").Append(rest, 0, cut);
                    rest = rest.Substring(cut).TrimStart();
                } while (rest.Length > 0);
            }
            return all.ToString().TrimEnd('\n');
        }

        internal static bool Write(Vector3Int cell, string text)
        {
            if (!Is(VbWorld.Block(VbWorld.Get(cell))) || !(VbWorld.BoxAt(cell) is VbBox box))
                return false;
            box.text = Clean(text);
            VbWorld.TellBox(cell);
            return true;
        }

        internal static bool Dye(VbTouch touch)
        {
            int color = VbColors.Of(VbData.Item(touch.held));
            if (color < 0 || !touch.Paid || !VbWorld.Boxes.TryGetValue(touch.cell, out VbBox box) || string.IsNullOrEmpty(box.text) || box.ink == color)
                return false;
            box.ink = (byte)color;
            VbWorld.TellBox(touch.cell);
            return true;
        }

        internal static void WriteText(BinaryWriter to, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text ?? "");
            int count = bytes.Length <= MostBytes ? bytes.Length : 0;
            to.Write((byte)count);
            to.Write(bytes, 0, count);
        }

        internal static string ReadText(BinaryReader from)
        {
            int count = from.ReadByte();
            byte[] bytes = from.ReadBytes(count);
            return bytes.Length == count ? Clean(Encoding.UTF8.GetString(bytes)) : throw new EndOfStreamException();
        }
    }
}
