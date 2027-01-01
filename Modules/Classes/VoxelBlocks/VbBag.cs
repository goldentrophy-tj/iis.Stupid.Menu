/*
 * ii's Stupid Menu  Modules/Classes/VoxelBlocks/VbBag.cs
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
using System.IO;

namespace iiMenu.Modules.Classes
{
    /// <summary>What you carry in VoxelBlocks. Nothing is made or lost here: what does not fit waits in Spill.</summary>
    public static class VbBag
    {
        public const int Size = 27, Bar = 9;
        private const byte Version = 1;
        private const int MostSpill = 128;

        /// <summary>The first nine are the hotbar.</summary>
        public static readonly VbStack[] Slots = new VbStack[Size];
        public static readonly VbStack[] Worn = new VbStack[3];
        /// <summary>Waits to go into the bag, or onto the ground when there is no room or you died.</summary>
        public static readonly List<VbStack> Spill = new List<VbStack>();
        /// <summary>What the finger or mouse is moving around in the bag.</summary>
        public static VbStack Carried;

        public static event Action Changed;
        public static void Tell() => Changed?.Invoke();

        private static int selected;
        public static int Selected
        {
            get => selected;
            set
            {
                value = (value % Bar + Bar) % Bar;
                if (value == selected)
                    return;
                selected = value;
                Tell();
            }
        }

        public static VbStack Held => Slots[selected];
        public static VbItem HeldItem => Held.Empty ? null : Held.Item;

        public static int Armour
        {
            get
            {
                int sum = 0;
                foreach (VbStack stack in Worn)
                    if (!stack.Empty)
                        sum += stack.Item.armour;
                return sum;
            }
        }

        private static bool Fits(VbStack there, VbStack stack) => !there.Empty && there.id == stack.id && there.wear == stack.wear && there.count < stack.Item.stack;

        /// <summary>How many more of it there is room for.</summary>
        public static int Room(VbStack stack)
        {
            VbItem item = stack.Item;
            if (item == null)
                return 0;
            int room = 0;
            foreach (VbStack there in Slots)
                room += there.Empty ? item.stack : Fits(there, stack) ? item.stack - there.count : 0;
            return room;
        }

        private static VbStack AddTo(VbStack[] slots, VbStack stack)
        {
            VbItem item = stack.Item;
            if (stack.Empty || item == null)
                return default;
            int left = stack.count;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < slots.Length && left > 0; i++)
                {
                    if (pass == 0 ? !Fits(slots[i], stack) : !slots[i].Empty)
                        continue;
                    int had = slots[i].Empty ? 0 : slots[i].count, moved = Math.Min(left, item.stack - had);
                    slots[i] = new VbStack(stack.id, had + moved, stack.wear);
                    left -= moved;
                }
            return left > 0 ? new VbStack(stack.id, left, stack.wear) : default;
        }

        /// <summary>Gives back what there was no room for.</summary>
        public static VbStack Add(VbStack stack)
        {
            VbStack left = AddTo(Slots, stack);
            Tell();
            return left;
        }

        public static void Give(VbStack stack)
        {
            VbStack left = Add(stack);
            if (!left.Empty)
                Spill.Add(left);
        }

        public static int Count(ushort id)
        {
            int count = 0;
            foreach (VbStack stack in Slots)
                if (!stack.Empty && stack.id == id)
                    count += stack.count;
            return count;
        }

        private static bool TakeFrom(VbStack[] slots, ushort id, int count)
        {
            for (int i = slots.Length - 1; i >= 0 && count > 0; i--)
                if (!slots[i].Empty && slots[i].id == id)
                {
                    int taken = Math.Min(count, slots[i].count);
                    slots[i] = Less(slots[i], taken);
                    count -= taken;
                }
            return count == 0;
        }

        private static VbStack Less(VbStack stack, int count) => stack.count > count ? new VbStack(stack.id, stack.count - count, stack.wear) : default;

        /// <summary>Takes all of it or nothing.</summary>
        public static bool Take(ushort id, int count)
        {
            if (Count(id) < count)
                return false;
            TakeFrom(Slots, id, count);
            Tell();
            return true;
        }

        public static VbStack TakeHeld(int count = 1)
        {
            VbStack held = Held;
            if (held.Empty)
                return default;
            count = Math.Min(count, held.count);
            Slots[selected] = Less(held, count);
            Tell();
            return new VbStack(held.id, count, held.wear);
        }

        private static bool Rub(ref VbStack stack)
        {
            VbItem item = stack.Empty ? null : stack.Item;
            if (item == null || item.durability == 0)
                return false;
            stack.wear++;
            if (stack.wear < item.durability)
                return false;
            stack = default;
            return true;
        }

        /// <summary>One use of the held tool. True when that was the last one.</summary>
        public static bool WearHeld()
        {
            bool broke = Rub(ref Slots[selected]);
            Tell();
            return broke;
        }

        /// <summary>One hit on the armour. True when a part of it broke.</summary>
        public static bool WearWorn()
        {
            bool broke = false;
            for (int i = 0; i < Worn.Length; i++)
                broke |= Rub(ref Worn[i]);
            Tell();
            return broke;
        }

        #region Crafting
        public static bool CanMake(VbRecipe recipe, bool bench)
        {
            if (recipe.bench && !bench)
                return false;
            foreach ((ushort id, int count) in recipe.needs)
                if (Count(id) < count)
                    return false;
            return true;
        }

        /// <summary>Makes it once, or changes nothing when something is missing or it would not fit.</summary>
        public static bool Make(VbRecipe recipe, bool bench)
        {
            if (!CanMake(recipe, bench))
                return false;
            VbStack[] after = (VbStack[])Slots.Clone();
            foreach ((ushort id, int count) in recipe.needs)
                if (!TakeFrom(after, id, count))
                    return false;
            if (!AddTo(after, recipe.makes).Empty)
                return false;
            after.CopyTo(Slots, 0);
            Tell();
            return true;
        }
        #endregion

        #region Moving things around
        /// <summary>Takes, puts, adds or swaps. One takes half and puts a single one.</summary>
        public static void Press(ref VbStack slot, bool one)
        {
            if (Carried.Empty)
            {
                if (slot.Empty)
                    return;
                int taken = one ? (slot.count + 1) / 2 : slot.count;
                Carried = new VbStack(slot.id, taken, slot.wear);
                slot = Less(slot, taken);
            }
            else if (slot.Empty || Fits(slot, Carried))
            {
                int had = slot.Empty ? 0 : slot.count, moved = Math.Min(one ? 1 : Carried.count, Carried.Item.stack - had);
                slot = new VbStack(Carried.id, had + moved, Carried.wear);
                Carried = Less(Carried, moved);
            }
            else if (!one)
                (slot, Carried) = (Carried, slot);
            Tell();
        }

        public static void PressWorn(int part)
        {
            if (Carried.Empty || (int)Carried.Item.wear == part)
                Press(ref Worn[part], false);
        }

        /// <summary>Puts the held armour on and takes the old part in the hand.</summary>
        public static bool WearHeldArmour()
        {
            VbItem item = HeldItem;
            if (item == null || item.wear == VbWear.None)
                return false;
            (Slots[selected], Worn[(int)item.wear]) = (Worn[(int)item.wear], Slots[selected]);
            Tell();
            return true;
        }

        public static VbStack TakeCarried(int count = 255)
        {
            VbStack taken = new VbStack(Carried.id, Math.Min(count, Carried.count), Carried.wear);
            Carried = Less(Carried, taken.count);
            Tell();
            return taken;
        }

        public static void PutAway()
        {
            if (!Carried.Empty)
                Give(TakeCarried());
        }

        /// <summary>Everything goes into Spill.</summary>
        public static void Empty()
        {
            if (!Carried.Empty)
                Spill.Add(Carried);
            Carried = default;
            foreach (VbStack[] from in new[] { Slots, Worn })
                for (int i = 0; i < from.Length; i++)
                {
                    if (!from[i].Empty)
                        Spill.Add(from[i]);
                    from[i] = default;
                }
            Tell();
        }

        /// <summary>An empty bag and a fresh body, for a new world.</summary>
        public static void Clear()
        {
            Array.Clear(Slots, 0, Size);
            Array.Clear(Worn, 0, Worn.Length);
            Spill.Clear();
            Carried = default;
            selected = 0;
            VbPlayer.Reset();
            Tell();
        }
        #endregion

        /// <summary>The bag and how you are.</summary>
        public static void Write(BinaryWriter to)
        {
            to.Write(Version);
            to.Write((byte)selected);
            foreach (VbStack stack in Slots)
                VbWorld.WriteStack(to, stack);
            foreach (VbStack stack in Worn)
                VbWorld.WriteStack(to, stack);
            List<VbStack> rest = new List<VbStack>(Spill);
            if (!Carried.Empty)
                rest.Insert(0, Carried);
            int count = Math.Min(rest.Count, MostSpill);
            to.Write((byte)count);
            for (int i = 0; i < count; i++)
                VbWorld.WriteStack(to, rest[i]);
            VbPlayer.Write(to);
        }

        /// <summary>Changes nothing when the data is broken. Throws InvalidDataException or EndOfStreamException then.</summary>
        public static void Read(BinaryReader from)
        {
            if (from.ReadByte() != Version)
                throw new InvalidDataException("bag version");
            int chosen = from.ReadByte();
            VbStack[] slots = new VbStack[Size], worn = new VbStack[3];
            for (int i = 0; i < Size; i++)
                slots[i] = VbWorld.ReadStack(from);
            for (int i = 0; i < worn.Length; i++)
            {
                worn[i] = VbWorld.ReadStack(from);
                if (!worn[i].Empty && (int)worn[i].Item.wear != i)
                    throw new InvalidDataException("armour");
            }
            int count = from.ReadByte();
            if (chosen >= Bar || count > MostSpill)
                throw new InvalidDataException("bag");
            List<VbStack> rest = new List<VbStack>();
            for (int i = 0; i < count; i++)
                rest.Add(VbWorld.ReadStack(from));
            VbPlayer.Read(from);

            slots.CopyTo(Slots, 0);
            worn.CopyTo(Worn, 0);
            Spill.Clear();
            foreach (VbStack stack in rest)
                if (!stack.Empty)
                    Spill.Add(stack);
            Carried = default;
            selected = chosen;
            Tell();
        }
    }
}
