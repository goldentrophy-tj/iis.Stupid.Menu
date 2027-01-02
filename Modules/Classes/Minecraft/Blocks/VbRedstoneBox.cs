/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbRedstoneBox.cs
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
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    public static partial class VbRedstone
    {
        /// <summary>If a hopper or dropper can put an item into a slot of this block: the side of the block it comes in at, the slot and the item. Null asks the block's holds.</summary>
        public static readonly Func<int, int, VbItem, bool>[] Enters = new Func<int, int, VbItem, bool>[256];
        /// <summary>If a hopper below can take this out of this slot. Null is always.</summary>
        public static readonly Func<int, VbItem, bool>[] Leaves = new Func<int, VbItem, bool>[256];
        /// <summary>What a dispenser does with an item: the cell in front of it, its side and one of the item. Gives what goes back into it, or null when it only throws the item out.</summary>
        public static readonly Dictionary<ushort, Func<Vector3Int, int, VbStack, VbStack?>> Dispenses = new Dictionary<ushort, Func<Vector3Int, int, VbStack, VbStack?>>();
        /// <summary>Shoots an arrow from a point this way.</summary>
        public static Action<Vector3, Vector3> Shoot = (_, __) => { };

        private const int HopperTime = 4;

        private static bool Same(VbStack a, VbStack b) => a.id == b.id && a.wear == b.wear && a.magic == b.magic;
        private static VbStack Some(VbStack stack, int count) => count <= 0 ? default : new VbStack(stack.id, count, stack.wear, stack.magic);

        /// <summary>Puts one of this item into the box in a cell, through this side of it.</summary>
        private static bool Insert(Vector3Int cell, int side, VbStack one)
        {
            VbBlock block = VbWorld.BlockAt(cell);
            if (block == null || block.slots == 0 || !(VbWorld.BoxAt(cell) is VbBox box))
                return false;
            VbItem item = one.Item;
            for (int i = 0; i < box.slots.Length; i++)
            {
                VbStack there = box.slots[i];
                if (!there.Empty && (!Same(there, one) || there.count >= item.stack) || !(Enters[block.id]?.Invoke(side, i, item) ?? block.holds?.Invoke(i, item) ?? true))
                    continue;
                // What lands in an empty hopper waits there as long as if that one had moved it
                if (block.id == VbData.Hopper && Array.TrueForAll(box.slots, slot => slot.Empty))
                    VbWorld.Later(cell, HopperTime);
                box.slots[i] = Some(one, (there.Empty ? 0 : there.count) + 1);
                VbWorld.TellBox(cell);
                return true;
            }
            return false;
        }

        #region Hoppers
        private static void HopperNear(Vector3Int cell)
        {
            int meta = VbWorld.Meta(VbWorld.Get(cell));
            bool off = Powered(cell);
            if (off != ((meta & 8) != 0))
                VbWorld.Set(cell, VbWorld.Value(VbData.Hopper, meta ^ 8));
            if (!off)
                VbWorld.Later(cell, 1);
        }

        private static Vector3Int? working;

        private static void HopperLater(Vector3Int cell)
        {
            working = cell;
            bool moved = Haul(cell);
            working = null;
            if (!moved)
                return;
            VbWorld.Later(cell, HopperTime);
            VbWorld.TellBox(cell);
        }

        private static bool Haul(Vector3Int cell)
        {
            int meta = VbWorld.Meta(VbWorld.Get(cell)), to = (meta & 7) % 6;
            if ((meta & 8) != 0 || !(VbWorld.BoxAt(cell) is VbBox box))
                return false;
            bool gives = false, takes = false;
            for (int i = 0; i < box.slots.Length && !gives; i++)
                if (!box.slots[i].Empty && Insert(cell + VbWorld.Sides[to], to ^ 1, Some(box.slots[i], 1)))
                {
                    box.slots[i] = Some(box.slots[i], box.slots[i].count - 1);
                    gives = true;
                }
            Vector3Int above = cell + Vector3Int.up;
            VbBlock source = VbWorld.BlockAt(above);
            if (source != null && source.slots > 0)
            {
                if (VbWorld.Boxes.TryGetValue(above, out VbBox from))
                    for (int i = 0; i < from.slots.Length && !takes; i++)
                        if (!from.slots[i].Empty && (Leaves[source.id]?.Invoke(i, from.slots[i].Item) ?? true) && Keep(box, Some(from.slots[i], 1)) == 1)
                        {
                            from.slots[i] = Some(from.slots[i], from.slots[i].count - 1);
                            takes = true;
                            VbWorld.TellBox(above);
                        }
            }
            else
                takes = Collect(cell, box);
            return gives || takes;
        }

        private static bool Collect(Vector3Int cell, VbBox box)
        {
            foreach (VbDrop drop in VbWorld.Drops.Values)
            {
                Vector3Int at = VbWorld.CellAt(drop.position);
                if (at != cell && at != cell + Vector3Int.up)
                    continue;
                int kept = Keep(box, drop.stack);
                if (kept == 0)
                    continue;
                VbStack rest = Some(drop.stack, drop.stack.count - kept);
                Vector3 place = drop.position;
                VbWorld.RemoveDrop(drop.id, 0);
                if (!rest.Empty)
                    VbWorld.AddDrop(rest, place);
                return true;
            }
            return false;
        }

        /// <summary>Puts as much of a stack as it can into a box. Gives how many.</summary>
        private static int Keep(VbBox box, VbStack stack)
        {
            int left = stack.count, most = stack.Item.stack;
            for (int i = 0; i < box.slots.Length && left > 0; i++)
            {
                VbStack there = box.slots[i];
                int had = there.Empty ? 0 : there.count, more = Math.Min(left, most - had);
                if (had > 0 && !Same(there, stack) || more <= 0)
                    continue;
                box.slots[i] = Some(stack, had + more);
                left -= more;
            }
            return stack.count - left;
        }

        /// <summary>Hoppers sleep while they have nothing to do. A box that changed wakes those around it.</summary>
        private static void OnBox(Vector3Int cell)
        {
            if (!VbWorld.Hosting)
                return;
            TellReaders(cell);
            Wake(cell);
            foreach (Vector3Int side in VbWorld.Sides)
                Wake(cell + side);
        }

        private static void Wake(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            if ((byte)value == VbData.Hopper && (value >> 8 & 8) == 0 && cell != working)
                VbWorld.Later(cell, 1);
        }
        #endregion

        #region Dispensers and droppers
        private static void DispenserNear(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            bool gets = Powered(cell) || GetsAbove(cell), had = (value >> 8 & 8) != 0;
            if (gets == had)
                return;
            if (gets)
                VbWorld.Later(cell, 2);
            VbWorld.Set(cell, (ushort)(value ^ 8 << 8));
        }

        private static void DispenserLater(Vector3Int cell)
        {
            if (!VbWorld.Boxes.TryGetValue(cell, out VbBox box))
                return;
            int slot = -1, seen = 0;
            for (int i = 0; i < box.slots.Length; i++)
                if (!box.slots[i].Empty && dice.Next(++seen) == 0)
                    slot = i;
            if (slot < 0)
                return;
            ushort value = VbWorld.Get(cell);
            int side = (value >> 8 & 7) % 6;
            Vector3Int front = cell + VbWorld.Sides[side];
            VbStack stack = box.slots[slot], one = Some(stack, 1), back = default;
            if ((byte)value == VbData.Dropper && VbWorld.BlockAt(front)?.slots > 0)
            {
                if (!Insert(front, side ^ 1, one))
                    return;
            }
            else if ((byte)value == VbData.Dispenser && Dispenses.TryGetValue(one.id, out Func<Vector3Int, int, VbStack, VbStack?> does) && does(front, side, one) is VbStack left)
                back = left;
            else
                VbWorld.AddDrop(one, VbWorld.Middle(cell) + (Vector3)VbWorld.Sides[side] * (0.7f * VbWorld.Cell));
            box.slots[slot] = Some(stack, stack.count - 1);
            if (!back.Empty)
            {
                if (box.slots[slot].Empty)
                    box.slots[slot] = back;
                else if (Keep(box, back) == 0)
                    VbWorld.AddDrop(back, VbWorld.Middle(front));
            }
            VbWorld.TellBox(cell);
        }

        private static void AddDispenses()
        {
            Dispenses[VbData.Thorn] = (front, side, _) =>
            {
                Shoot(VbWorld.Middle(front) - (Vector3)VbWorld.Sides[side] * (0.3f * VbWorld.Cell), VbWorld.Sides[side]);
                return default(VbStack);
            };
            VbStack? Pour(Vector3Int front, byte fluid) => VbWorld.Run(new VbAction { kind = VbAct.Place, cell = front, value = fluid }, 0) ? new VbStack(VbData.Bucket) : (VbStack?)null;
            Dispenses[VbData.WaterBucket] = (front, _, __) => Pour(front, VbData.Water);
            Dispenses[VbData.MagmaBucket] = (front, _, __) => Pour(front, VbData.Magma);
            Dispenses[VbData.Bucket] = (front, _, __) =>
            {
                ushort there = VbWorld.Get(front);
                if (there != VbData.Water && there != VbData.Magma)
                    return null;
                VbWorld.Break(front, false);
                return new VbStack(there == VbData.Water ? VbData.WaterBucket : VbData.MagmaBucket);
            };
            Dispenses[VbData.BlastKeg] = (front, _, __) =>
            {
                if (!VbWorld.Run(new VbAction { kind = VbAct.Place, cell = front, value = VbData.BlastKeg }, 0))
                    return null;
                VbWorld.Ignite(front, 4f);
                return default(VbStack);
            };
        }
        #endregion
    }
}
