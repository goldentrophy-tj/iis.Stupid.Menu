/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbFarm.cs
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

using iiMenu.Modules.Classes.Minecraft.Mobs;
using iiMenu.Modules.Classes.Minecraft.Blocks;
using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    public static partial class VbData
    {
        /// <summary>The egg of a creature is this and its VbMobKind.</summary>
        public const ushort SpawnEgg = 1000;
        private const int EggIcons = VbTiles.End + 224;

        static partial void AddEggs()
        {
            for (int i = 0; i < VbMobSort.All.Length; i++)
            {
                VbMobSort sort = VbMobSort.All[i];
                if (sort.side == VbMobSide.Thing || sort.side == VbMobSide.Boss)
                    continue;
                VbItem egg = Thing((ushort)(SpawnEgg + i), sort.name + " Spawn Egg");
                egg.tile = EggIcons + i;
                egg.tab = "Spawn Eggs";
            }
        }
    }
}

namespace iiMenu.Modules.Classes.Minecraft.Mobs
{
    /// <summary>Using creatures: feeding, breeding, shearing and taming. Times are those of Minecraft, in seconds.</summary>
    public sealed partial class VbMob
    {
        // Bits of Marks, which are in saves and packets. Refused flips each time it did not work
        internal const int BabyMark = 1, TameMark = 2, SitMark = 4, AngryMark = 8, LoveMark = 16, RefusedMark = 32, ShornMark = 64;
        private const int JobShift = 8, LevelShift = 12;
        private const float LoveTime = 30f, RestTime = 300f, GrowTime = 1200f, LoveReach = 4f;

        public ushort Marks { get; internal set; }
        /// <summary>What was already shown of Marks, -1 before the first time.</summary>
        internal int seenMarks = -1;
        public bool Baby => Has(BabyMark);
        public bool Tame => Has(TameMark);
        internal bool Sits => Has(SitMark);
        internal bool Angry => Has(AngryMark);
        internal bool InLove => Has(LoveMark);
        internal bool Shorn => Has(ShornMark);
        internal int Job => Marks >> JobShift & 15;
        internal int Level => (Marks >> LevelShift & 7) + 1;
        /// <summary>The health it has when nothing hurt it.</summary>
        internal float Most => Kind == VbMobKind.Wolf && Tame ? 40f : Kind == VbMobKind.MagmaCube && Baby ? 4f : Sort.health;
        internal static bool Sane(VbMobKind kind, int marks)
        {
            int more = marks >> JobShift;
            switch (kind)
            {
                case VbMobKind.Villager: return (more & 15) < VbVillage.Jobs.Length && marks >> LevelShift < VbVillage.Levels.Length;
                case VbMobKind.Cat: return more < VbCat.Coats.Length && (marks & (AngryMark | ShornMark | 128)) == 0;
                case VbMobKind.Slime: return more < 3 && (marks & 255) == 0;
                case VbMobKind.SnowGolem: return (marks & ~ShornMark) == 0;
                case VbMobKind.IronGolem: return marks == 0;
                default: return more == 0;
            }
        }

        /// <summary>How big it is next to a grown one.</summary>
        internal static float Scale(VbMobKind kind, int marks) => kind == VbMobKind.Slime ? 1f / (1 << (marks >> JobShift & 3)) : (marks & BabyMark) != 0 ? 0.5f : 1f;

        private bool Has(int mark) => (Marks & mark) != 0;
        private void Mark(int mark, bool on) => Marks = (ushort)(on ? Marks | mark : Marks & ~mark);

        private VbMob mate;
        private float loveUntil, calmAt, grownAt, together, kinAt;

        private bool Breeds => Kind == VbMobKind.Cow || Kind == VbMobKind.Pig || Kind == VbMobKind.Chicken || Kind == VbMobKind.Sheep || Tames;
        private bool Tames => Kind == VbMobKind.Wolf || Kind == VbMobKind.Cat;

        private bool Eats(ushort id)
        {
            switch (Kind)
            {
                case VbMobKind.Cow:
                case VbMobKind.Sheep: return id == VbData.Wheat;
                case VbMobKind.Pig: return VbVillage.Roots(id);
                case VbMobKind.Chicken: return VbVillage.Seeds(id);
                case VbMobKind.Wolf: return Tame && VbVillage.Meat(id);
                case VbMobKind.Cat: return Tame && VbCat.Likes(id);
                default: return false;
            }
        }

        /// <summary>What using it with this does, and what the hint says. The player's own game asks, the host decides.</summary>
        internal VbAsk Ask(VbItem held, out string hint)
        {
            ushort id = held?.id ?? 0;
            hint = null;
            if (Dying)
                return VbAsk.No;
            if (Breeds && id == VbData.SpawnEgg + (int)Kind)
            {
                hint = "Spawn a baby";
                return VbAsk.Takes;
            }
            if (Kind == VbMobKind.Villager)
            {
                hint = Job == 0 ? null : "Trade";
                return Job == 0 ? VbAsk.No : VbAsk.Yes;
            }
            if ((Kind == VbMobKind.Sheep || Kind == VbMobKind.SnowGolem) && held?.name == "Shears")
            {
                hint = Shorn || Baby ? null : "Shear";
                return Shorn || Baby ? VbAsk.No : VbAsk.Wears;
            }
            if (Kind == VbMobKind.IronGolem && id == VbData.IronBar && Health < Most)
            {
                hint = "Repair";
                return VbAsk.Takes;
            }
            if (!Tame && (Kind == VbMobKind.Wolf && id == VbData.Bone && !Angry || Kind == VbMobKind.Cat && VbCat.Likes(id)))
            {
                hint = "Tame";
                return VbAsk.Takes;
            }
            if (Eats(id) && (!InLove || Health < Most))
            {
                hint = "Feed";
                return VbAsk.Takes;
            }
            if (!Tames || !Tame)
                return VbAsk.No;
            hint = Sits ? "Stand up" : "Sit";
            return VbAsk.Yes;
        }

        /// <summary>Host only. False gives the item back.</summary>
        internal bool Use(VbAction action, int actor)
        {
            if (Dying || Gone)
                return false;
            VbItem held = VbData.Item(action.value);
            switch (Ask(held, out _))
            {
                case VbAsk.Takes:
                    return (VbWorld.Creative || action.stack.id == action.value && action.stack.count == 1) && (held.id == VbData.SpawnEgg + (int)Kind ? Bear(Position) : Kind == VbMobKind.IronGolem ? Repair() : Tames && !Tame ? Befriend(actor) : Feed(held));
                case VbAsk.Wears:
                    Shear();
                    return true;
                case VbAsk.Yes when Kind == VbMobKind.Villager:
                    return Serve(actor);
                case VbAsk.Yes when Owns(actor):
                    Mark(SitMark, !Sits);
                    hunting = false;
                    prey = null;
                    return true;
                default:
                    return false;
            }
        }

        private bool Feed(VbItem food)
        {
            if (Tames && Health < Most)
            {
                Health = Mathf.Min(Most, Health + food.food * (Kind == VbMobKind.Cat ? 1f : 2f));
                VbSounds.Play("eat", Center, 0.5f);
                return true;
            }
            if (Baby)
                grownAt = VbMobs.Now + (grownAt - VbMobs.Now) * 0.9f;
            else if (InLove || VbMobs.Now < calmAt)
                return false;
            else
            {
                Mark(LoveMark, true);
                loveUntil = VbMobs.Now + LoveTime;
                Mark(SitMark, false);
            }
            VbSounds.Play("eat", Center, 0.5f);
            return true;
        }

        private void Shear()
        {
            Mark(ShornMark, true);
            VbSounds.Play("shear", Center, 0.8f);
            if (Kind == VbMobKind.SnowGolem)
                VbWorld.AddDrop(new VbStack(VbData.CarvedPumpkin), Center + Vector3.up * (Sort.height * 0.4f));
            else
                Drop(VbData.Wool, 1, 3);
        }

        /// <summary>Growing up, staying with the grown ones, and finding someone when it is in love. True while it is busy with that.</summary>
        private bool Family(float seconds)
        {
            if (Baby)
            {
                if (VbMobs.Now >= grownAt)
                    Mark(BabyMark, false);
                else if (!Scared && !Tame)
                {
                    if (VbMobs.Now >= kinAt)
                    {
                        kinAt = VbMobs.Now + 2f;
                        mate = Nearest(other => !other.Baby);
                    }
                    if (mate != null && !mate.Gone && (mate.Position - Position).sqrMagnitude > 2.25f)
                        return Seek(mate.Position, Sort.speed * 1.2f, seconds);
                }
                return false;
            }
            if (!InLove)
                return false;
            if (VbMobs.Now >= loveUntil)
            {
                Mark(LoveMark, false);
                return false;
            }
            if (Scared || hunting)
                return false;
            if (mate == null || mate.Gone || mate.Dying || !mate.InLove || mate.Baby)
            {
                together = 0f;
                if (VbMobs.Now < kinAt)
                    return false;
                kinAt = VbMobs.Now + 0.5f;
                mate = Nearest(other => other.InLove && !other.Baby);
                if (mate == null)
                    return false;
            }
            Vector3 way = mate.Position - Position;
            Face(way);
            if (Flat(way).magnitude > Sort.radius * 2f + 0.15f)
                Seek(mate.Position, Sort.speed, seconds);
            together += seconds;
            if (together < 3f || way.sqrMagnitude > 2.25f)
                return true;
            VbMob other = mate;
            foreach (VbMob one in new[] { this, other })
            {
                one.Mark(LoveMark, false);
                one.mate = null;
                one.calmAt = VbMobs.Now + RestTime;
            }
            Bear((Position + other.Position) * 0.5f, VbMobs.Chance(0.5f) ? other : this);
            return true;
        }

        private bool Bear(Vector3 at, VbMob like = null)
        {
            if (!(VbMobs.Spawn(Kind, at, Facing) is VbMob child))
                return false;
            if (Kind == VbMobKind.Cat)
                child.Marks = (ushort)((like ?? this).Coat << JobShift);
            child.Mark(BabyMark, true);
            child.grownAt = VbMobs.Now + GrowTime;
            if (Tame)
            {
                child.Mark(TameMark, true);
                child.Health = child.Most;
                (child.owner, child.mine) = (owner, mine);
            }
            return true;
        }

        private VbMob Nearest(Func<VbMob, bool> which)
        {
            VbMob best = null;
            float near = LoveReach * LoveReach;
            foreach (VbMob other in VbMobs.All)
            {
                float away = (other.Position - Position).sqrMagnitude;
                if (other == this || other.Kind != Kind || other.Dying || away >= near || !which(other))
                    continue;
                near = away;
                best = other;
            }
            return best;
        }

        #region Saving
        /// <summary>The ones that do not belong to a monster stay in the world.</summary>
        internal static void WriteAll(BinaryWriter to)
        {
            VbMob[] all = VbMobs.All.Where(mob => mob.Sort.side == VbMobSide.Passive && !mob.Dying).Take(VbMobs.MostClient).ToArray();
            to.Write((byte)all.Length);
            foreach (VbMob mob in all)
            {
                mob.State.Write(to);
                to.Write(Mathf.Clamp(mob.grownAt - VbMobs.Now, 0f, GrowTime));
                to.Write(Mathf.Clamp(mob.calmAt - VbMobs.Now, 0f, RestTime));
                // shortcut: the wolves of others are yours after loading, save the user id when they should find their owner again
                to.Write(mob.shop != null);
                mob.shop?.Write(to);
            }
        }

        /// <summary>Throws InvalidDataException or EndOfStreamException when it is broken.</summary>
        internal static void ReadAll(BinaryReader from)
        {
            int count = from.ReadByte();
            for (int i = 0; i < count; i++)
            {
                VbMobState state = VbMobState.Read(from);
                float grows = from.ReadSingle(), rests = from.ReadSingle();
                VbShop shop = from.ReadBoolean() ? VbShop.Read(from) : null;
                if (VbMobSort.All[(int)state.kind].side != VbMobSide.Passive || !(grows >= 0f && grows <= GrowTime && rests >= 0f && rests <= RestTime))
                    throw new InvalidDataException("mob");
                if (!(VbMobs.Spawn(state.kind, state.position, state.facing) is VbMob mob))
                    continue;
                mob.Marks = (ushort)(state.marks & ~(LoveMark | AngryMark));
                mob.Health = state.health / 255f * mob.Most;
                mob.grownAt = VbMobs.Now + grows;
                mob.calmAt = VbMobs.Now + rests;
                mob.mine = mob.Tame;
                if (shop == null || mob.Job != shop.job)
                    continue;
                shop.id = mob.Id;
                mob.shop = shop;
            }
        }
        #endregion
    }
}
