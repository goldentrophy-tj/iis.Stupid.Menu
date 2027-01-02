/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/VbBag.cs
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

using iiMenu.Modules.Classes.Minecraft.Blocks;
using System;
using System.Collections.Generic;
using System.IO;

namespace iiMenu.Modules.Classes.Minecraft
{
    /// <summary>What you carry in Minecraft. Nothing is made or lost here: what does not fit waits in Spill.</summary>
    public static class VbBag
    {
        public const int Size = 27, Bar = 9;
        private const byte Version = 2;
        private const int MostSpill = 128;

        /// <summary>The first nine are the hotbar.</summary>
        public static readonly VbStack[] Slots = new VbStack[Size];
        public static readonly VbStack[] Worn = new VbStack[3];
        /// <summary>Waits to go into the bag, or onto the ground when there is no room or you died.</summary>
        public static readonly List<VbStack> Spill = new List<VbStack>();
        /// <summary>What the finger or mouse is moving around in the bag.</summary>
        public static VbStack Carried;
        /// <summary>What lies in the window of an enchanting table, an anvil or a grindstone. It comes back when that closes.</summary>
        public static readonly VbStack[] Work = new VbStack[2];

        /// <summary>What is in every ender chest. Only you see it, so it is here and not in the world.</summary>
        public static readonly VbStack[] Ender = new VbStack[27];

        /// <summary>The other hand. It only ever holds what Other allows.</summary>
        public static readonly VbStack[] Off = new VbStack[1];
        public static bool Other(VbStack stack) => stack.Empty || stack.id == VbData.Shield || stack.id == VbData.Totem;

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

        private static bool Fits(VbStack there, VbStack stack) => !there.Empty && there.Stacks(stack) && there.count < stack.Item.stack;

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
                    slots[i] = stack.With(had + moved);
                    left -= moved;
                }
            return left > 0 ? stack.With(left) : default;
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

        /// <summary>How many there are for one need of a recipe.</summary>
        public static int Count(VbRecipe recipe, ushort need)
        {
            int count = 0;
            foreach (VbStack stack in Slots)
                if (recipe.Takes(need, stack))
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

        private static VbStack Less(VbStack stack, int count) => stack.count > count ? stack.With(stack.count - count) : default;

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
            return held.With(count);
        }

        /// <summary>Holds this, from the hotbar or the rest of the bag. Free makes one when there is none, and what was held goes to an empty slot.</summary>
        public static bool Pick(VbStack want, bool free)
        {
            if (Held.Stacks(want))
                return true;
            int at = Array.FindIndex(Slots, stack => stack.Stacks(want));
            if (at < 0 && !free)
                return false;
            if (at >= 0 && at < Bar)
            {
                Selected = at;
                return true;
            }
            if (at < 0)
            {
                if (!Held.Empty && Array.FindIndex(Slots, stack => stack.Empty) is int room && room >= 0)
                    Slots[room] = Held;
                Slots[selected] = want;
            }
            else
                (Slots[selected], Slots[at]) = (Slots[at], Slots[selected]);
            Tell();
            return true;
        }

        private static bool Rub(ref VbStack stack)
        {
            VbItem item = stack.Empty ? null : stack.Item;
            if (item == null || item.durability == 0 || !VbMagic.Wears(stack))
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
                if (!Worn[i].Empty && Worn[i].Item.armour > 0)
                    broke |= Rub(ref Worn[i]);
            Tell();
            return broke;
        }

        /// <summary>Wears one part of the armour a few times.</summary>
        public static void WearPart(int part, int times)
        {
            for (int i = 0; i < times; i++)
                Rub(ref Worn[part]);
            Tell();
        }

        /// <summary>Wears what is in the other hand. True when it broke.</summary>
        public static bool WearOff(int times)
        {
            bool broke = false;
            for (int i = 0; i < times && !broke; i++)
                broke = Rub(ref Off[0]);
            Tell();
            return broke;
        }

        /// <summary>Mending turns points into two uses each, on one of the things you hold and wear that need it. Gives back the points that are left.</summary>
        public static int Mend(int points)
        {
            while (points > 0)
            {
                List<int> torn = new List<int>();
                for (int i = -1; i <= Worn.Length; i++)
                    if ((i < 0 ? Held : i == Worn.Length ? Off[0] : Worn[i]) is VbStack stack && !stack.Empty && stack.wear > 0 && VbMagic.Level(stack.magic, VbSpell.Mending) > 0)
                        torn.Add(i);
                if (torn.Count == 0)
                    return points;
                int pick = torn[VbMagic.Dice.Next(torn.Count)];
                ref VbStack one = ref pick < 0 ? ref Slots[selected] : ref pick == Worn.Length ? ref Off[0] : ref Worn[pick];
                int mended = Math.Min(points * 2, one.wear);
                one.wear -= (ushort)mended;
                points -= (mended + 1) / 2;
                Tell();
            }
            return 0;
        }

        #region Crafting
        public static bool CanMake(VbRecipe recipe, bool bench)
        {
            if (recipe.bench && !bench)
                return false;
            foreach ((ushort id, int count) in recipe.needs)
                if (Count(recipe, id) < count)
                    return false;
            return true;
        }

        /// <summary>Makes it once, or changes nothing when something is missing or it would not fit.</summary>
        public static bool Make(VbRecipe recipe, bool bench)
        {
            if (!CanMake(recipe, bench))
                return false;
            VbStack[] after = (VbStack[])Slots.Clone();
            List<VbStack> back = new List<VbStack>();
            foreach ((ushort id, int count) in recipe.needs)
            {
                int left = count;
                for (int pass = 0; pass < 2; pass++)
                    for (int i = after.Length - 1; i >= 0 && left > 0; i--)
                        if (pass == 0 ? !after[i].Empty && after[i].id == id : recipe.Takes(id, after[i]))
                        {
                            int taken = Math.Min(left, after[i].count);
                            if (after[i].Item.leaves != 0)
                                back.Add(new VbStack(after[i].Item.leaves, taken));
                            after[i] = Less(after[i], taken);
                            left -= taken;
                        }
                if (left > 0)
                    return false;
            }
            if (!AddTo(after, recipe.makes).Empty)
                return false;
            foreach (VbStack stack in back)
                if (!AddTo(after, stack).Empty)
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
                Carried = slot.With(taken);
                slot = Less(slot, taken);
            }
            else if (slot.Empty || Fits(slot, Carried))
            {
                int had = slot.Empty ? 0 : slot.count, moved = Math.Min(one ? 1 : Carried.count, Carried.Item.stack - had);
                slot = Carried.With(had + moved);
                Carried = Less(Carried, moved);
            }
            else if (!one)
                (slot, Carried) = (Carried, slot);
            Tell();
        }

        public static void PressWorn(int part)
        {
            if (Carried.Empty || (int)Carried.Item.wear == part && (Worn[part].Empty || Carried.count == 1 && (Carried.Item.stack == 1 || Worn[part].id != Carried.id)))
                Press(ref Worn[part], Carried.count > 1);
        }

        public static void PressOff()
        {
            if (Other(Carried))
                Press(ref Off[0], false);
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
            VbStack taken = Carried.With(Math.Min(count, Carried.count));
            Carried = Less(Carried, taken.count);
            Tell();
            return taken;
        }

        public static void PutAway()
        {
            if (!Carried.Empty)
                Give(TakeCarried());
            for (int i = 0; i < Work.Length; i++)
                if (!Work[i].Empty)
                {
                    VbStack back = Work[i];
                    Work[i] = default;
                    Give(back);
                }
        }

        /// <summary>Everything goes into Spill.</summary>
        public static void Empty()
        {
            if (!Carried.Empty)
                Spill.Add(Carried);
            Carried = default;
            foreach (VbStack[] from in new[] { Slots, Worn, Off, Work })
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
            Array.Clear(Ender, 0, Ender.Length);
            Off[0] = default;
            Array.Clear(Work, 0, Work.Length);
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
            // Saves from before the other hand do not have the high bit
            to.Write((byte)(selected | (Off[0].Empty ? 0 : 128)));
            foreach (VbStack stack in Slots)
                VbWorld.WriteStack(to, stack);
            foreach (VbStack stack in Worn)
                VbWorld.WriteStack(to, stack);
            if (!Off[0].Empty)
                VbWorld.WriteStack(to, Off[0]);
            List<VbStack> rest = new List<VbStack>(Spill);
            if (!Carried.Empty)
                rest.Insert(0, Carried);
            foreach (VbStack stack in Work)
                if (!stack.Empty)
                    rest.Insert(0, stack);
            int count = Math.Min(rest.Count, MostSpill);
            to.Write((byte)count);
            for (int i = 0; i < count; i++)
                VbWorld.WriteStack(to, rest[i]);
            foreach (VbStack stack in Ender)
                VbWorld.WriteStack(to, stack);
            VbPlayer.Write(to);
        }

        /// <summary>Changes nothing when the data is broken. Throws InvalidDataException or EndOfStreamException then.</summary>
        public static void Read(BinaryReader from)
        {
            int version = from.ReadByte();
            if (version != 1 && version != Version)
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
            VbStack off = (chosen & 128) != 0 ? VbWorld.ReadStack(from) : default;
            chosen &= 127;
            if (!Other(off))
                throw new InvalidDataException("hand");
            int count = from.ReadByte();
            if (chosen >= Bar || count > MostSpill)
                throw new InvalidDataException("bag");
            List<VbStack> rest = new List<VbStack>();
            for (int i = 0; i < count; i++)
                rest.Add(VbWorld.ReadStack(from));
            VbStack[] ender = new VbStack[Ender.Length];
            for (int i = 0; i < ender.Length && version > 1; i++)
                ender[i] = VbWorld.ReadStack(from);
            VbPlayer.Read(from);

            slots.CopyTo(Slots, 0);
            ender.CopyTo(Ender, 0);
            worn.CopyTo(Worn, 0);
            Off[0] = off;
            Spill.Clear();
            foreach (VbStack stack in rest)
                if (!stack.Empty)
                    Spill.Add(stack);
            Carried = default;
            Array.Clear(Work, 0, Work.Length);
            selected = chosen;
            Tell();
        }
    }
}
