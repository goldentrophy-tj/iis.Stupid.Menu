/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbBrewing.cs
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

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    public static partial class VbData
    {
        public const byte BrewingStand = 190, Cauldron = 191;
        public const ushort BlazeRod = 660, BlazePowder = 661, GhastTear = 662, MagmaCream = 663, SpiderEye = 664, FermentedSpiderEye = 665, GlisteringMelon = 666, RabbitFoot = 667, PhantomMembrane = 668, Pufferfish = 669,
            DragonBreath = 670, GlassBottle = 671, Potion = 672, SplashPotion = 673, LingeringPotion = 674, MilkBucket = 675, GlowstoneDust = 676;

        static partial void AddBrewing()
        {
            VbItem Add(ushort id, string name, int tile)
            {
                VbItem item = Thing(id, name);
                item.tile = tile;
                return item;
            }
            VbItem rod = Add(BlazeRod, "Blaze Rod", VbBrewing.BlazeRodItem);
            rod.fuel = 90f;
            rod.handle = true;
            Add(BlazePowder, "Blaze Powder", VbBrewing.BlazePowderItem);
            Add(GhastTear, "Ghast Tear", VbBrewing.GhastTearItem);
            Add(MagmaCream, "Magma Cream", VbBrewing.MagmaCreamItem);
            Add(SpiderEye, "Spider Eye", VbBrewing.SpiderEyeItem).food = 2;
            Add(FermentedSpiderEye, "Fermented Spider Eye", VbBrewing.FermentedEyeItem);
            Add(GlisteringMelon, "Glistering Melon Slice", VbBrewing.GlisteringMelonItem);
            Add(RabbitFoot, "Rabbit's Foot", VbBrewing.RabbitFootItem);
            Add(PhantomMembrane, "Phantom Membrane", VbBrewing.MembraneItem);
            Add(Pufferfish, "Pufferfish", VbBrewing.PufferfishItem).food = 1;
            Add(DragonBreath, "Dragon's Breath", VbBrewing.DragonBreathItem);
            Add(GlowstoneDust, "Glowstone Dust", VbBrewing.GlowstoneDustItem);
            VbItem milk = Add(MilkBucket, "Milk Bucket", VbBrewing.MilkBucketItem);
            milk.stack = 1;
            milk.leaves = Bucket;
            milk.tab = "Food & Drinks";

            VbItem bottle = Add(GlassBottle, "Glass Bottle", VbBrewing.GlassBottleItem);
            bottle.ask = (cell, map) => !map && VbWorld.Get(cell) == Water ? VbAsk.Takes : VbAsk.No;
            bottle.use = touch =>
            {
                if (!touch.Paid || VbWorld.Get(touch.cell) != Water)
                    return false;
                VbWorld.Give(touch.actor, new VbStack(Potion));
                return true;
            };
            ushort[] forms = { Potion, SplashPotion, LingeringPotion };
            string[] names = { "Potion", "Splash Potion", "Lingering Potion" };
            int[] tiles = { VbBrewing.PotionItem, VbBrewing.SplashItem, VbBrewing.LingeringItem };
            for (int i = 0; i < 3; i++)
            {
                VbItem potion = Add(forms[i], names[i], tiles[i]);
                potion.stack = 1;
                potion.tab = "Food & Drinks";
                if (i == 0)
                    potion.leaves = GlassBottle;
                else
                    potion.use = touch =>
                    {
                        if (touch.stack.Empty)
                            return false;
                        VbBrewing.TellBroke(VbWorld.Middle(touch.cell), touch.stack);
                        return true;
                    };
            }

            VbBlock stand = Hard(Block(BrewingStand, "Brewing Stand", 0.75f, VbTool.Pick, VbShape.Model), 0);
            VbPart[][] stands = VbBrewing.Stands();
            stand.look = (meta, _) => stands[meta & 7];
            stand.light = 1;
            stand.slots = 5;
            stand.holds = (slot, item) => slot < 3 ? VbBrewing.IsPotion(item.id) : slot == 3 ? VbBrewing.Ingredient(item.id) : item.id == BlazePowder;
            stand.near = cell => VbWorld.Later(cell, 1);
            stand.later = (cell, _) => VbBrewing.Work(cell);
            stand.hint = (_, __) => "Brew";
            Items[BrewingStand].tile = VbBrewing.StandItem;
            Items[BrewingStand].tab = "Functional Blocks";
            VbWorld.BoxChanged += VbBrewing.OnBox;
            VbRedstone.Enters[BrewingStand] = (side, slot, item) => (side == 2 ? slot == 3 : side != 3 && slot != 3) && stand.holds(slot, item);
            VbRedstone.Leaves[BrewingStand] = (slot, item) => slot < 3 || item.id == GlassBottle;

            VbBlock cauldron = Hard(Block(Cauldron, "Cauldron", 3f, VbTool.Pick, VbShape.Model), 0);
            VbPart[][] cauldrons = VbBrewing.Cauldrons();
            cauldron.look = (meta, _) => cauldrons[Math.Min(meta, VbBrewing.LavaFull)];
            cauldron.metas = VbBrewing.LavaFull + 1;
            cauldron.random = cell =>
            {
                int full = VbWorld.Meta(VbWorld.Get(cell));
                if (full < VbBrewing.LavaFull - 1 && VbRain.Falls(cell))
                    VbWorld.Set(cell, VbWorld.Value(Cauldron, full + 1));
            };
            cauldron.shine = meta => meta == VbBrewing.LavaFull ? 15 : 0;
            cauldron.ask = (meta, item) => item != null && VbBrewing.Dip(meta, item.id, VbBrewing.Hand().magic, out _, out _) ? VbAsk.Takes : VbAsk.No;
            cauldron.hint = (meta, item) => item == null || !VbBrewing.Dip(meta, item.id, VbBrewing.Hand().magic, out int to, out _) ? null : to == 0 || to < meta ? "Fill" : "Pour in";
            cauldron.use = touch =>
            {
                if (!touch.Paid || !VbBrewing.Dip(VbWorld.Meta(VbWorld.Get(touch.cell)), touch.held, touch.stack.magic, out int to, out ushort gives))
                    return false;
                VbWorld.Set(touch.cell, VbWorld.Value(Cauldron, to));
                VbWorld.Give(touch.actor, new VbStack(gives));
                return true;
            };
            Items[Cauldron].tile = VbBrewing.CauldronItem;
            Items[Cauldron].tab = "Functional Blocks";

            Blocks[Glowcap].loot = (_, __, ___) => new[] { new VbStack(GlowstoneDust, VbMagic.Dice.Next(2, 5)) };

            Make(BlazePowder, 2, false, (BlazeRod, 1));
            Make(MagmaCream, 1, false, (BlazePowder, 1), (Slimeball, 1));
            Make(FermentedSpiderEye, 1, false, (SpiderEye, 1), (Sugar, 1), (Truffle, 1));
            Make(GlisteringMelon, 1, true, (GoldNugget, 8), (MelonSlice, 1));
            Make(GlassBottle, 3, true, (Glass, 3));
            Make(BrewingStand, 1, true, (BlazeRod, 1), (Rubble, 3));
            Make(Cauldron, 1, true, (IronBar, 7));
            Make(Glowcap, 1, false, (GlowstoneDust, 4));
        }
    }

    /// <summary>The first ones last for a time, and the order is in saves. Healing and harming work at once.</summary>
    public enum VbEffect : byte
    {
        Speed, Slowness, Strength, Weakness, Poison, Regeneration, FireResistance, WaterBreathing, NightVision, Invisibility, JumpBoost, SlowFalling, Healing, Harming
    }

    /// <summary>The effects on a body. Without anything of the game, so the tests can run it.</summary>
    public sealed class VbEffects
    {
        public const int Timed = 12;
        public readonly float[] Left = new float[Timed];
        public readonly byte[] Level = new byte[Timed];

        /// <summary>The level it has now, 0 is none.</summary>
        public int Has(VbEffect effect) => Left[(int)effect] > 0f ? Level[(int)effect] : 0;
        public bool Any => Array.Exists(Left, left => left > 0f);

        /// <summary>A stronger one takes its place, the same one only when it lasts longer.</summary>
        // shortcut: Minecraft also keeps a weaker one that lasts longer for after, add that when it is missed
        public void Add(VbEffect effect, int level, float seconds)
        {
            int had = Has(effect), i = (int)effect;
            if (level < had || level == had && seconds <= Left[i])
                return;
            Level[i] = (byte)level;
            Left[i] = seconds;
        }

        public void Clear() => Array.Clear(Left, 0, Timed);

        /// <summary>Counts down. Gives how often poison and regeneration worked in this time.</summary>
        public void Tick(float seconds, out int poison, out int heal)
        {
            int Beats(VbEffect effect, float every)
            {
                float left = Left[(int)effect];
                if (left <= 0f)
                    return 0;
                every /= 1 << Level[(int)effect] - 1;
                return (int)Math.Ceiling(left / every) - (int)Math.Ceiling(Math.Max(0f, left - seconds) / every);
            }
            poison = Beats(VbEffect.Poison, 1.25f);
            heal = Beats(VbEffect.Regeneration, 2.5f);
            for (int i = 0; i < Timed; i++)
                Left[i] = Math.Max(0f, Left[i] - seconds);
        }

        public void Write(BinaryWriter to)
        {
            to.Write((byte)Left.Count(left => left > 0f));
            for (int i = 0; i < Timed; i++)
                if (Left[i] > 0f)
                {
                    to.Write((byte)i);
                    to.Write(Level[i]);
                    to.Write(Left[i]);
                }
        }

        public void Read(BinaryReader from)
        {
            for (int count = from.ReadByte(); count > 0; count--)
            {
                int i = from.ReadByte(), level = from.ReadByte();
                float left = from.ReadSingle();
                if (i >= Timed || level < 1 || level > 4 || !(left > 0f && left <= 480f))
                    throw new InvalidDataException("effects");
                Level[i] = (byte)level;
                Left[i] = left;
            }
        }
    }

    /// <summary>The rules of potions, brewing stands and cauldrons, like in Minecraft Java. What a potion is stands in bits of VbStack.magic that no enchantment has.</summary>
    public static class VbBrewing
    {
        // A potion's picture in another color is that many cells on: 0 is water, then one for each effect, and from 45 on the icons of the effects
        internal const int PotionItem = VbTiles.Mechanics + 96, SplashItem = VbTiles.Mechanics + 111, LingeringItem = VbTiles.Mechanics + 126, SpeedIcon = VbTiles.Mechanics + 141,
            BlazeRodItem = VbTiles.Mechanics + 153, BlazePowderItem = VbTiles.Mechanics + 154, GhastTearItem = VbTiles.Mechanics + 155, MagmaCreamItem = VbTiles.Mechanics + 156, SpiderEyeItem = VbTiles.Mechanics + 157, FermentedEyeItem = VbTiles.Mechanics + 158,
            GlisteringMelonItem = VbTiles.Mechanics + 159, RabbitFootItem = VbTiles.Mechanics + 160, MembraneItem = VbTiles.Mechanics + 161, PufferfishItem = VbTiles.Mechanics + 162, DragonBreathItem = VbTiles.Mechanics + 163, GlassBottleItem = VbTiles.Mechanics + 164,
            MilkBucketItem = VbTiles.Mechanics + 165, GlowstoneDustItem = VbTiles.Mechanics + 166, StandItem = VbTiles.Mechanics + 167, CauldronItem = VbTiles.Mechanics + 168, StandFace = VbTiles.Mechanics + 169, StandBase = VbTiles.Mechanics + 170,
            CauldronSide = VbTiles.Mechanics + 171, CauldronTop = VbTiles.Mechanics + 172, CauldronBottom = VbTiles.Mechanics + 173, CauldronInner = VbTiles.Mechanics + 174, Swirls = VbTiles.Mechanics + 175;

        private const int Shift = 54;
        internal const ulong Mask = 127ul << Shift;
        public const int Mundane = 1, Thick = 2, Awkward = 3, First = 4, Kinds = First + 14 * 3, LavaFull = 4;
        public const float BrewTime = 20f, Fuel = 20f, MostStrength = 6f;
        /// <summary>What you hold. Set by the part that has the bag.</summary>
        internal static Func<VbStack> Hand = () => default;
        /// <summary>A splash or lingering potion broke here. Everyone hears it from the host.</summary>
        internal static event Action<Vector3, VbStack> Broke;
        internal static void TellBroke(Vector3 point, VbStack potion) => Broke?.Invoke(point, potion);

        #region What a potion is
        private struct Sort
        {
            public string name, effect;
            /// <summary>Seconds, 0 when there is no such potion.</summary>
            public float normal, extended, strong;
            public int level;
            public bool bad;
            public Color32 color;
        }

        private const float Instant = 0.05f;
        private static Sort S(string name, string effect, float normal, float extended, float strong, byte r, byte g, byte b, bool bad = false, int level = 2) =>
            new Sort { name = name, effect = effect, normal = normal, extended = extended, strong = strong, color = new Color32(r, g, b, 255), bad = bad, level = level };

        // In the order of VbEffect
        private static readonly Sort[] sorts =
        {
            S("Swiftness", "Speed", 180f, 480f, 90f, 51, 235, 255),
            S("Slowness", "Slowness", 90f, 240f, 20f, 139, 175, 224, true, 4),
            S("Strength", "Strength", 180f, 480f, 90f, 255, 199, 0),
            S("Weakness", "Weakness", 90f, 240f, 0f, 72, 77, 72, true),
            S("Poison", "Poison", 45f, 90f, 21.6f, 135, 163, 99, true),
            S("Regeneration", "Regeneration", 45f, 90f, 22.5f, 205, 92, 171),
            S("Fire Resistance", "Fire Resistance", 180f, 480f, 0f, 255, 153, 0),
            S("Water Breathing", "Water Breathing", 180f, 480f, 0f, 152, 218, 192),
            S("Night Vision", "Night Vision", 180f, 480f, 0f, 194, 255, 102),
            S("Invisibility", "Invisibility", 180f, 480f, 0f, 246, 246, 246),
            S("Leaping", "Jump Boost", 180f, 480f, 90f, 253, 255, 132),
            S("Slow Falling", "Slow Falling", 90f, 240f, 0f, 243, 207, 185),
            S("Healing", "Instant Health", Instant, 0f, Instant, 248, 36, 35),
            S("Harming", "Instant Damage", Instant, 0f, Instant, 169, 101, 106, true)
        };

        public static bool IsPotion(ushort id) => id == VbData.Potion || id == VbData.SplashPotion || id == VbData.LingeringPotion;
        public static int KindOf(VbStack stack) => (int)((stack.magic & Mask) >> Shift);
        /// <summary>More is 0 for the normal one, 1 for the long one and 2 for the strong one.</summary>
        public static int Kind(VbEffect effect, int more = 0) => First + (int)effect * 3 + more;
        public static VbStack Make(ushort form, int kind) => new VbStack(form, 1, 0, (ulong)kind << Shift);

        public static bool Exists(int kind)
        {
            if (kind < First)
                return kind >= 0;
            return kind < Kinds && Seconds(kind) > 0f;
        }

        private static float Seconds(int kind)
        {
            Sort sort = sorts[(kind - First) / 3];
            return (kind - First) % 3 == 0 ? sort.normal : (kind - First) % 3 == 1 ? sort.extended : sort.strong;
        }

        /// <summary>If a potion can have these bits. Saves and packets are checked with it.</summary>
        internal static bool Real(ulong magic) => (magic & ~Mask) == 0 && Exists((int)(magic >> Shift));

        /// <summary>What it does to someone. False for water and for those without an effect.</summary>
        public static bool Does(VbStack stack, out VbEffect effect, out int level, out float seconds)
        {
            int kind = KindOf(stack);
            effect = default;
            level = 0;
            seconds = 0f;
            if (!IsPotion(stack.id) || kind < First || !Exists(kind))
                return false;
            effect = (VbEffect)((kind - First) / 3);
            level = (kind - First) % 3 == 2 ? sorts[(int)effect].level : 1;
            seconds = Seconds(kind);
            return true;
        }

        public static string NameOf(VbStack stack)
        {
            if (!IsPotion(stack.id))
                return stack.Item?.name;
            int kind = KindOf(stack);
            string form = stack.id == VbData.Potion ? "" : stack.id == VbData.SplashPotion ? "Splash " : "Lingering ";
            return kind == 0 ? form + "Water Bottle" : kind < First ? (kind == Mundane ? "Mundane " : kind == Thick ? "Thick " : "Awkward ") + form + "Potion" : form + "Potion of " + sorts[(kind - First) / 3].name;
        }

        private static readonly string[] numbers = { "", "", " II", " III", " IV" };
        public static string NameOf(VbEffect effect, int level) => sorts[(int)effect].effect + numbers[level];
        public static string TimeOf(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";
        public static bool Bad(VbEffect effect) => sorts[(int)effect].bad;
        public static Color32 ColorOf(VbEffect effect) => sorts[(int)effect].color;
        public static Color32 ColorOf(VbStack stack) => Does(stack, out VbEffect effect, out _, out _) ? ColorOf(effect) : new Color32(56, 93, 198, 255);

        /// <summary>The line under the name.</summary>
        public static string Line(VbStack stack) => !Does(stack, out VbEffect effect, out int level, out float seconds) ? "No Effects" :
            NameOf(effect, level) + (effect >= VbEffect.Healing ? "" : $" ({TimeOf(stack.id == VbData.LingeringPotion ? seconds * 0.25f : seconds)})");

        private const int LookShift = 10;
        /// <summary>An id that also says which picture of the item it is. Icons and models are kept by it. Every item id is below 1024.</summary>
        public static ushort Look(VbStack stack) => IsPotion(stack.id) ? (ushort)(stack.id | (Does(stack, out VbEffect effect, out _, out _) ? (int)effect + 1 : 0) << LookShift) : stack.id;
        public static ushort Icon(VbEffect effect) => (ushort)(VbData.Potion | SpeedIcon - PotionItem + (int)effect << LookShift);
        internal static ushort Id(ushort look) => (ushort)(look & (1 << LookShift) - 1);
        internal static int Offset(ushort look) => look >> LookShift;

        /// <summary>Everything that can be in a bottle, for the creative window.</summary>
        internal static IEnumerable<VbStack> All() => from form in new[] { VbData.Potion, VbData.SplashPotion, VbData.LingeringPotion } from kind in Enumerable.Range(0, Kinds) where Exists(kind) select Make(form, kind);
        #endregion

        #region The brewing stand
        private static readonly Dictionary<ushort, VbEffect> makes = new Dictionary<ushort, VbEffect>
        {
            [VbData.Sugar] = VbEffect.Speed, [VbData.BlazePowder] = VbEffect.Strength, [VbData.SpiderEye] = VbEffect.Poison, [VbData.GhastTear] = VbEffect.Regeneration, [VbData.MagmaCream] = VbEffect.FireResistance, [VbData.RabbitFoot] = VbEffect.JumpBoost, [VbData.GlisteringMelon] = VbEffect.Healing,
            [VbData.Pufferfish] = VbEffect.WaterBreathing, [VbData.GoldenCarrot] = VbEffect.NightVision, [VbData.PhantomMembrane] = VbEffect.SlowFalling
        };

        public static bool Ingredient(ushort id) => makes.ContainsKey(id) || id == VbData.NetherWart || id == VbData.RedstoneDust || id == VbData.GlowstoneDust || id == VbData.FermentedSpiderEye || id == VbData.BlastPowder || id == VbData.DragonBreath;

        /// <summary>What this makes of a bottle. Empty when nothing happens.</summary>
        public static VbStack Mix(ushort with, VbStack bottle)
        {
            if (bottle.Empty || !IsPotion(bottle.id))
                return default;
            int kind = KindOf(bottle);
            if (with == VbData.BlastPowder)
                return bottle.id == VbData.Potion ? Make(VbData.SplashPotion, kind) : default;
            if (with == VbData.DragonBreath)
                return bottle.id == VbData.SplashPotion ? Make(VbData.LingeringPotion, kind) : default;
            int to = 0;
            bool known = makes.TryGetValue(with, out VbEffect effect);
            if (kind == 0)
                to = with == VbData.NetherWart ? Awkward : with == VbData.GlowstoneDust ? Thick : with == VbData.FermentedSpiderEye ? Kind(VbEffect.Weakness) :
                    with == VbData.RedstoneDust || known && effect != VbEffect.WaterBreathing && effect != VbEffect.NightVision && effect != VbEffect.SlowFalling ? Mundane : 0;
            else if (kind == Awkward && known)
                to = Kind(effect);
            else if (kind >= First)
            {
                effect = (VbEffect)((kind - First) / 3);
                int more = (kind - First) % 3;
                if (more == 0 && (with == VbData.RedstoneDust || with == VbData.GlowstoneDust))
                    to = Kind(effect, with == VbData.RedstoneDust ? 1 : 2);
                else if (with == VbData.FermentedSpiderEye)
                    switch (effect)
                    {
                        case VbEffect.NightVision:
                            to = Kind(VbEffect.Invisibility, more);
                            break;
                        case VbEffect.Speed when more != 2:
                        case VbEffect.JumpBoost when more != 2:
                            to = Kind(VbEffect.Slowness, more);
                            break;
                        case VbEffect.Healing:
                        case VbEffect.Poison:
                            to = Kind(VbEffect.Harming, more == 2 ? 2 : 0);
                            break;
                    }
            }
            return to != 0 && Exists(to) ? Make(bottle.id, to) : default;
        }

        // The cook of a box goes up to VbWorld.CookTime in saves, so 20 seconds are that much
        private const float Step = 0.1f * VbWorld.CookTime / BrewTime;

        internal static void OnBox(Vector3Int cell)
        {
            if (VbWorld.Hosting && VbWorld.Block(VbWorld.Get(cell)) == VbData.BrewingStand)
                VbWorld.Later(cell, 1);
        }

        internal static void Work(Vector3Int cell)
        {
            if (!VbWorld.Boxes.TryGetValue(cell, out VbBox box))
                return;
            bool tell = false;
            if (box.burn < 0.5f && !box.slots[4].Empty)
            {
                box.burn = Fuel;
                box.slots[4] = box.slots[4].With(box.slots[4].count - 1);
                tell = true;
            }
            ushort with = box.slots[3].Empty ? (ushort)0 : box.slots[3].id;
            bool can = with != 0 && box.slots.Take(3).Any(bottle => !Mix(with, bottle).Empty);
            if (box.cook > 0f)
            {
                float before = box.cook;
                box.cook = can ? before + Step : 0f;
                // Once a second is enough for those who look at it
                tell |= !can || (int)(before / (Step * 10f)) != (int)(box.cook / (Step * 10f));
                if (box.cook >= VbWorld.CookTime - Step * 0.5f)
                {
                    box.cook = 0f;
                    tell = true;
                    for (int i = 0; i < 3; i++)
                        if (Mix(with, box.slots[i]) is VbStack made && !made.Empty)
                            box.slots[i] = made;
                    box.slots[3] = box.slots[3].With(box.slots[3].count - 1);
                    if (with == VbData.DragonBreath)
                    {
                        if (box.slots[3].Empty)
                            box.slots[3] = new VbStack(VbData.GlassBottle);
                        else
                            VbWorld.AddDrop(new VbStack(VbData.GlassBottle), VbWorld.Middle(cell));
                    }
                }
            }
            else if (can && box.burn >= 0.5f)
            {
                box.burn--;
                box.cook = Step;
                tell = true;
            }
            int bottles = (box.slots[0].Empty ? 0 : 1) | (box.slots[1].Empty ? 0 : 2) | (box.slots[2].Empty ? 0 : 4);
            if (VbWorld.Meta(VbWorld.Get(cell)) != bottles)
                VbWorld.Set(cell, VbWorld.Value(VbData.BrewingStand, bottles));
            if (box.cook > 0f)
                VbWorld.Later(cell, 1);
            if (tell)
                VbWorld.TellBox(cell);
        }

        internal static VbPart[][] Stands() => Enumerable.Range(0, 8).Select(bottles =>
        {
            const int face = StandFace;
            Vector4 side = new Vector4(7f, 2f, 9f, 16f), end = new Vector4(7f, 7f, 9f, 9f);
            List<VbPart> parts = new List<VbPart>
            {
                new VbPart(7f, 0f, 7f, 9f, 14f, 9f, face) { uv = new[] { side, side, end, end, side, side } },
                new VbPart(9f, 0f, 5f, 15f, 2f, 11f, StandBase), new VbPart(1f, 0f, 1f, 7f, 2f, 7f, StandBase), new VbPart(1f, 0f, 9f, 7f, 2f, 15f, StandBase)
            };
            for (int i = 0; i < 3; i++)
            {
                // The left half of the picture has the arm with a bottle, the right half without
                float far = (bottles & 1 << i) != 0 ? 0f : 16f;
                Vector4 from = new Vector4(far, 0f, 8f, 16f), back = new Vector4(8f, 0f, far, 16f);
                float x = i == 0 ? 8f : -0.41f;
                parts.Add(new VbPart(x, 0f, 8f, x + 8f, 16f, 8f, -1, -1, -1, -1, face, face)
                {
                    uv = new[] { side, side, side, side, i == 0 ? from : back, i == 0 ? back : from }, turn = VbPart.Euler(0f, i == 0 ? 0f : i == 1 ? -45f : 45f, 0f), clear = true, soft = true
                });
            }
            return parts.ToArray();
        }).ToArray();
        #endregion

        #region Cauldrons
        /// <summary>A bottle or bucket goes into a cauldron with this meta: 0 is empty, 3 is full of water and 4 is full of lava.</summary>
        internal static bool Dip(int meta, ushort id, ulong magic, out int to, out ushort gives)
        {
            to = meta;
            gives = 0;
            switch (id)
            {
                case VbData.GlassBottle when meta >= 1 && meta <= 3:
                    to--;
                    gives = VbData.Potion;
                    break;
                case VbData.Potion when meta < 3 && magic == 0:
                    to++;
                    gives = VbData.GlassBottle;
                    break;
                case VbData.Bucket when meta >= 3:
                    to = 0;
                    gives = meta == 3 ? VbData.WaterBucket : VbData.MagmaBucket;
                    break;
                case VbData.WaterBucket when meta != 3:
                    to = 3;
                    gives = VbData.Bucket;
                    break;
                case VbData.MagmaBucket when meta != LavaFull:
                    to = LavaFull;
                    gives = VbData.Bucket;
                    break;
            }
            return gives != 0;
        }

        internal static VbPart[][] Cauldrons()
        {
            const int side = CauldronSide, top = CauldronTop, low = CauldronBottom, inner = CauldronInner;
            VbPart Foot(float x0, float z0, float x1, float z1) => new VbPart(x0, 0f, z0, x1, 3f, z1, side, side, -1, low, side, side);
            VbPart[] empty =
            {
                new VbPart(0f, 3f, 0f, 2f, 16f, 16f, inner, side, top, inner, side, side), new VbPart(14f, 3f, 0f, 16f, 16f, 16f, side, inner, top, inner, side, side),
                new VbPart(2f, 3f, 0f, 14f, 16f, 2f, -1, -1, top, inner, inner, side), new VbPart(2f, 3f, 14f, 14f, 16f, 16f, -1, -1, top, inner, side, inner), new VbPart(2f, 3f, 2f, 14f, 4f, 14f, -1, -1, inner, inner, -1, -1),
                Foot(0f, 0f, 4f, 2f), Foot(0f, 2f, 2f, 4f), Foot(12f, 0f, 16f, 2f), Foot(14f, 2f, 16f, 4f), Foot(0f, 14f, 4f, 16f), Foot(0f, 12f, 2f, 14f), Foot(12f, 14f, 16f, 16f), Foot(14f, 12f, 16f, 14f)
            };
            return Enumerable.Range(0, LavaFull + 1).Select(level =>
            {
                float high = level == LavaFull ? 15f : 6f + level * 3f;
                return level == 0 ? empty : empty.Append(new VbPart(2f, 4f, 2f, 14f, high, 14f, -1, -1, level == LavaFull ? VbTiles.Magma : VbTiles.Water, -1, -1, -1) { soft = true, blend = level != LavaFull, glow = level == LavaFull }).ToArray();
            }).ToArray();
        }
        #endregion
    }
}
