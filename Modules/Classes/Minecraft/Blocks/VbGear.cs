/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbGear.cs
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
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    public static partial class VbData
    {
        public const byte Snow = 230;
        /// <summary>RodOut is only how a fishing rod looks while its line is out.</summary>
        public const ushort FishingRod = 730, Shield = 731, Elytra = 732, FireworkRocket = 733, Totem = 734, Snowball = 735, Egg = 736, EnderPearl = 737, FlintAndSteel = 738, Shears = 739,
            RawCod = 740, CookedCod = 741, RawSalmon = 742, CookedSalmon = 743, TropicalFish = 744, RodOut = 745;

        static partial void AddGear()
        {
            VbItem Gear(ushort id, string name, int tile, string tab, int stack = 1, int durability = 0)
            {
                VbItem item = Thing(id, name);
                item.tile = tile;
                item.tab = tab;
                item.stack = (byte)stack;
                item.durability = (ushort)durability;
                return item;
            }
            const string tools = "Tools & Utilities", combat = "Combat", dishes = "Food & Drinks";
            Gear(FishingRod, "Fishing Rod", VbGear.RodIcon, tools, 1, 64).handle = true;
            Gear(RodOut, "Cast Fishing Rod", VbGear.RodOutIcon, "", 1, 64).handle = true;
            Gear(Shield, "Shield", VbGear.ShieldIcon, combat, 1, 336);
            Gear(Elytra, "Elytra", VbGear.ElytraIcon, tools, 1, 432).wear = VbWear.Chest;
            Gear(FireworkRocket, "Firework Rocket", VbGear.RocketIcon, tools, 64);
            Gear(Totem, "Totem of Undying", VbGear.TotemIcon, combat);
            Gear(Snowball, "Snowball", VbGear.SnowballIcon, combat, 16);
            Hard(Block(Snow, "Snow Block", 0.3f, VbTool.Spade), 0).drop = Snowball;
            Blocks[Snow].loot = (_, __, ___) => new[] { new VbStack(Snowball, 4) };
            Blocks[Snow].face = (_, __) => VbGear.SnowFace;
            Blocks[Snow].sound = "snow";
            Items[Snow].tab = "Natural Blocks";
            Make(Snow, 1, false, (Snowball, 4));
            Gear(Egg, "Egg", VbGear.EggIcon, combat, 16);
            Gear(EnderPearl, "Ender Pearl", VbGear.PearlIcon, tools, 16);
            Gear(FlintAndSteel, "Flint and Steel", VbGear.FlintIcon, tools, 1, 64);
            Gear(Shears, "Shears", VbGear.ShearsIcon, tools, 1, 238);

            VbItem Fish(ushort id, string name, int tile, int food)
            {
                VbItem item = Gear(id, name, tile, dishes, 64);
                item.food = food;
                return item;
            }
            Fish(RawCod, "Raw Cod", VbGear.CodIcon, 2).cooked = CookedCod;
            Fish(CookedCod, "Cooked Cod", VbGear.CookedCodIcon, 5);
            Fish(RawSalmon, "Raw Salmon", VbGear.SalmonIcon, 2).cooked = CookedSalmon;
            Fish(CookedSalmon, "Cooked Salmon", VbGear.CookedSalmonIcon, 6);
            Fish(TropicalFish, "Tropical Fish", VbGear.TropicalIcon, 1);

            Make(FishingRod, 1, true, (Stick, 3), (String, 2));
            Make(Shield, 1, true, (Planks, 6), (IronBar, 1));
            Make(FireworkRocket, 3, false, (Paper, 1), (BlastPowder, 1));
            Make(FlintAndSteel, 1, false, (IronBar, 1), (Flint, 1));
            Make(Shears, 1, false, (IronBar, 2));
            VbMagic.Menders[Shield] = Planks;

            Items[FireworkRocket].ask = (_, __) => VbGear.Gliding() ? VbAsk.No : VbAsk.Takes;
            Items[FireworkRocket].use = touch => touch.Paid && VbGear.Launch(VbWorld.Middle(touch.cell) + (Vector3)VbWorld.Sides[touch.side] * (VbWorld.Cell * 0.6f), touch.actor);

            VbBlock fire = Blocks[Campfire];
            Func<int, VbItem, VbAsk> ask = fire.ask;
            Func<int, VbItem, string> hint = fire.hint;
            Func<VbTouch, bool> use = fire.use;
            fire.ask = (meta, held) => VbGear.Relights(meta, held) ? VbAsk.Wears : ask(meta, held);
            fire.hint = (meta, held) => VbGear.Relights(meta, held) ? "Light" : hint(meta, held);
            fire.use = touch =>
            {
                ushort value = VbWorld.Get(touch.cell);
                if (!VbGear.Relights(VbWorld.Meta(value), Item(touch.held)))
                    return use(touch);
                VbSounds.Play("flint", VbWorld.Middle(touch.cell), 0.7f);
                return VbWorld.Set(touch.cell, VbWorld.Value(Campfire, VbWorld.Meta(value) & ~4));
            };
        }
    }

    /// <summary>The rules of fishing, gliding and thrown things, with the numbers of Minecraft Java. Speeds are in blocks for each of its 20 ticks a second.</summary>
    public static class VbGear
    {
        internal const int RodIcon = VbTiles.Mechanics2 + 64, RodOutIcon = VbTiles.Mechanics2 + 65, ShieldIcon = VbTiles.Mechanics2 + 66, ElytraIcon = VbTiles.Mechanics2 + 67, RocketIcon = VbTiles.Mechanics2 + 68, TotemIcon = VbTiles.Mechanics2 + 69,
            SnowballIcon = VbTiles.Mechanics2 + 70, EggIcon = VbTiles.Mechanics2 + 71, PearlIcon = VbTiles.Mechanics2 + 72, FlintIcon = VbTiles.Mechanics2 + 73, ShearsIcon = VbTiles.Mechanics2 + 74,
            CodIcon = VbTiles.Mechanics2 + 75, CookedCodIcon = VbTiles.Mechanics2 + 76, SalmonIcon = VbTiles.Mechanics2 + 77, CookedSalmonIcon = VbTiles.Mechanics2 + 78, TropicalIcon = VbTiles.Mechanics2 + 79,
            ShieldFront = VbTiles.Mechanics2 + 81, ShieldFrontLow = VbTiles.Mechanics2 + 82, ShieldBack = VbTiles.Mechanics2 + 83, ShieldBackLow = VbTiles.Mechanics2 + 84, ShieldGrip = VbTiles.Mechanics2 + 85,
            WingTop = VbTiles.Mechanics2 + 86, WingLow = VbTiles.Mechanics2 + 87, BobberPicture = VbTiles.Mechanics2 + 88, BubblePicture = VbTiles.Mechanics2 + 89, SparkPicture = VbTiles.Mechanics2 + 90, CrumbPicture = VbTiles.Mechanics2 + 91,
            SnowFace = VbTiles.Mechanics2 + 92, BlastPictures = VbTiles.Mechanics2 + 96, PoofPictures = VbTiles.Mechanics2 + 112;
        internal const int BlastFrames = 16, PoofFrames = 8;

        /// <summary>How many metres a second one block a tick is.</summary>
        internal const float Unit = 20f * VbWorld.Cell;
        internal const float ThrowSpeed = 1.5f, CastSpeed = 1.1f, LineLength = 32f;
        internal static readonly System.Random Dice = new System.Random();

        /// <summary>What flies, by the number that everyone gets told. From FirstCatch on it is something on its way from the water to who fished it.</summary>
        internal const int Bobber = 1, Snow = 2, EggShot = 3, Pearl = 4, Rocket = 5, FirstCatch = 6;
        internal static readonly ushort[] Flying =
        {
            0, VbData.FishingRod, VbData.Snowball, VbData.Egg, VbData.EnderPearl, VbData.FireworkRocket,
            VbData.RawCod, VbData.RawSalmon, VbData.TropicalFish, VbData.Pufferfish, VbData.ArmourId(0, VbWear.Arms), VbData.Hide, VbData.Bone, VbData.String, VbData.FishingRod, VbData.Bowl, VbData.Stick, VbData.TripwireHook, VbData.Slinger, VbData.EnchantedBook, VbData.InkSac
        };

        /// <summary>The height of the map's own water at this point, or not a number. Set by the part that can look at the map.</summary>
        internal static Func<Vector3, float> MapWater = _ => float.NaN;
        internal static Func<bool> Gliding = () => false;
        /// <summary>Sends a rocket up from here for this player.</summary>
        internal static Func<Vector3, int, bool> Launch = (_, __) => false;

        /// <summary>What everyone gets to see of you, and what you know of the others by actor number: 1 wears wings or 2 glides, and 3 times 1 or 2 for a shield in the left or right hand, 3 or 4 when it is up.</summary>
        internal static int Mine;
        /// <summary>Instead of what someone wears.</summary>
        internal const int Dead = 15;
        /// <summary>Another player died.</summary>
        internal static Action<int> Died = _ => { };
        internal static readonly Dictionary<int, int> Others = new Dictionary<int, int>();

        internal static bool Relights(int meta, VbItem held) => held?.id == VbData.FlintAndSteel && !VbMusic.Burns(meta);
        /// <summary>Shears cut leaves 15 times as fast as a hand.</summary>
        internal static bool Cuts(VbBlock block, VbItem held) => held?.id == VbData.Shears && (block.leafy || block.id == VbData.Fronds);

        #region Gliding
        /// <summary>One tick of gliding. Look has the length 1.</summary>
        internal static Vector3 Glide(Vector3 speed, Vector3 look)
        {
            float flat = Mathf.Sqrt(look.x * look.x + look.z * look.z), fast = Mathf.Sqrt(speed.x * speed.x + speed.z * speed.z), lift = flat * flat;
            speed.y += 0.08f * (-1f + lift * 0.75f);
            if (flat > 0f)
            {
                float x = look.x / flat, z = look.z / flat;
                if (speed.y < 0f)
                {
                    float gain = speed.y * -0.1f * lift;
                    speed += new Vector3(x * gain, gain, z * gain);
                }
                if (look.y > 0f)
                {
                    float climb = fast * look.y * 0.04f;
                    speed += new Vector3(-x * climb, climb * 3.2f, -z * climb);
                }
                speed.x += (x * fast - speed.x) * 0.1f;
                speed.z += (z * fast - speed.z) * 0.1f;
            }
            return new Vector3(speed.x * 0.99f, speed.y * 0.98f, speed.z * 0.99f);
        }

        /// <summary>One tick of a rocket behind you.</summary>
        internal static Vector3 Boost(Vector3 speed, Vector3 look) => speed + look * 0.1f + (look * 1.5f - speed) * 0.5f;
        /// <summary>How many ticks a rocket with one gunpowder burns.</summary>
        internal static int BurnTime() => 20 + Dice.Next(6) + Dice.Next(7);
        /// <summary>The damage of flying into a wall, where this much of the speed is gone at once.</summary>
        internal static float Crash(float lost) => Mathf.Max(0f, lost * 10f - 3f);
        #endregion

        #region Water
        /// <summary>How high the water is here, or not a number when there is none.</summary>
        internal static float Surface(Vector3 at)
        {
            Vector3Int cell = VbWorld.CellAt(at);
            if (VbWorld.Block(VbWorld.Get(cell)) != VbData.Water)
                cell = VbWorld.CellAt(at + Vector3.down * 0.1f);
            ushort value = VbWorld.Get(cell);
            if (VbWorld.Block(value) != VbData.Water)
                return MapWater(at);
            for (int i = 0; i < 64 && VbWorld.Block(VbWorld.Get(cell + Vector3Int.up)) == VbData.Water; i++)
                value = VbWorld.Get(cell += Vector3Int.up);
            int far = VbWorld.Meta(value);
            return (cell.y + 0.875f * (far == 7 ? 1f : 1f - far / 8f)) * VbWorld.Cell;
        }

        /// <summary>Open water is 5 by 5 cells and as far down as one below the bobber and two above it, and only there is treasure.</summary>
        internal static bool OpenWater(Vector3Int cell)
        {
            bool above = false;
            for (int y = -1; y <= 2; y++)
            {
                int layer = 0;
                for (int x = -2; x <= 2; x++)
                    for (int z = -2; z <= 2; z++)
                    {
                        int one = Fills(cell + new Vector3Int(x, y, z));
                        if (one == 0 || layer != 0 && one != layer)
                            return false;
                        layer = one;
                    }
                if (layer == 1 ? above : y == -1)
                    return false;
                above |= layer == 2;
            }
            return true;
        }

        /// <summary>1 still water, 2 air and 0 something else.</summary>
        private static int Fills(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            if (value != 0)
                return value == VbData.Water ? 1 : 0;
            Vector3 middle = VbWorld.Middle(cell);
            return MapWater(middle) > middle.y ? 1 : VbWorld.MapSolid(cell) ? 0 : 2;
        }
        #endregion

        #region Knockback
        /// <summary>The push of a normal hit, in meters a second. It is also the most that one lifts.</summary>
        internal const float HitPush = 0.4f * Unit;

        /// <summary>The speed after a hit, which pushes by its strength in blocks a tick. Standing still on the ground is a small fall in Minecraft.</summary>
        internal static Vector3 Knock(Vector3 speed, bool grounded, Vector3 way, float strength)
        {
            way.y = 0f;
            if (!(strength > 0f) || way.sqrMagnitude < 0.0001f)
                return speed;
            way = way.normalized * (strength * Unit);
            float high = grounded ? Mathf.Min(HitPush, (Mathf.Abs(speed.y) < 0.1f ? -0.0784f * Unit : speed.y) * 0.5f + strength * Unit) : speed.y;
            return new Vector3(speed.x * 0.5f + way.x, high, speed.z * 0.5f + way.z);
        }
        #endregion

        #region What is in the water
        // What does not exist here is left out of each table: lily pads, rotten flesh, water bottles, name tags, saddles and nautilus shells
        private static readonly (ushort id, int weight)[] fish = { (VbData.RawCod, 60), (VbData.RawSalmon, 25), (VbData.TropicalFish, 2), (VbData.Pufferfish, 13) },
            junk = { (VbData.ArmourId(0, VbWear.Arms), 10), (VbData.Hide, 10), (VbData.Bone, 10), (VbData.String, 5), (VbData.FishingRod, 2), (VbData.Bowl, 10), (VbData.Stick, 5), (VbData.TripwireHook, 10), (VbData.InkSac, 1) },
            treasure = { (VbData.Slinger, 1), (VbData.FishingRod, 1), (VbData.EnchantedBook, 1) };

        internal static VbStack Catch(bool open)
        {
            int roll = Dice.Next(open ? 100 : 95);
            bool rich = roll >= 95;
            (ushort id, int weight)[] table = roll < 85 ? fish : rich ? treasure : junk;
            int pick = Dice.Next(table.Sum(one => one.weight)), at = 0;
            while ((pick -= table[at].weight) >= 0)
                at++;
            VbStack stack = new VbStack(table[at].id, table[at].id == VbData.InkSac ? 10 : 1);
            if (stack.id == VbData.EnchantedBook)
                stack.magic = Enchanted(VbData.Book);
            else if (stack.id == VbData.Slinger)
                stack.magic = Enchanted(stack.id);
            if (stack.Item.durability > 0)
                stack.wear = (ushort)(stack.Item.durability * (1f - (float)Dice.NextDouble() * (rich ? 0.25f : 0.9f)));
            return stack;
        }

        private static ulong Enchanted(ushort id) => VbMagic.Offers(Dice.Next(), new VbStack(id), VbMagic.MostShelves)[2].magic;
        #endregion
    }
}
