/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbVillage.cs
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
    /// <summary>Wool, mutton and the blocks villagers work at.</summary>
    public static partial class VbData
    {
        public const byte Wool = 220, Lectern = 221, SmithingTable = 222, FletchingTable = 223;
        public const ushort Mutton = 760, CookedMutton = 761;

        static partial void AddVillage()
        {
            const string works = "Functional Blocks";
            Burns(Block(Wool, "White Wool", 0.8f, VbTool.None));
            Blocks[Wool].face = (_, __) => VbVillage.WoolFace;
            Blocks[Wool].sound = "soft";
            Make(Wool, 1, false, (String, 4));
            Make(Bedroll, 1, true, (Planks, 3), (Wool, 3));

            void Table(byte id, string name, int top, int bottom, int front, int side)
            {
                Burns(Block(id, name, 2.5f, VbTool.Axe));
                Blocks[id].face = (_, which) => which == 2 ? top : which == 3 ? bottom : which > 3 ? front : side;
                Items[id].tab = works;
            }
            Table(SmithingTable, "Smithing Table", VbVillage.SmithTop, VbVillage.SmithBottom, VbVillage.SmithFront, VbVillage.SmithSide);
            Table(FletchingTable, "Fletching Table", VbVillage.FletchTop, VbPlants.BirchBoards, VbVillage.FletchFront, VbVillage.FletchSide);
            Make(SmithingTable, 1, true, (IronBar, 2), (Planks, 4));
            Make(FletchingTable, 1, true, (Flint, 2), (Planks, 4));

            const int slab = VbVillage.LecternBase, post = VbVillage.LecternPost, desk = VbVillage.LecternDesk;
            Vector4 edge = new Vector4(0f, 14f, 16f, 16f), low = new Vector4(0f, 6f, 16f, 8f), all = new Vector4(0f, 0f, 16f, 16f), board = new Vector4(0f, 0f, 16f, 13f), rim = new Vector4(0f, 0f, 13f, 4f), lip = new Vector4(0f, 0f, 16f, 4f);
            VbPart[][] lecterns = VbPart.Turns(
                new VbPart(0f, 0f, 0f, 16f, 2f, 16f, slab, slab, slab, VbTiles.Planks, slab, slab) { uv = new[] { low, low, all, all, low, edge } },
                new VbPart(4f, 2f, 4f, 12f, 15f, 12f, post, post, post, -1, VbVillage.LecternBack, VbVillage.LecternFront) { uv = new[] { new Vector4(0f, 0f, 8f, 13f), new Vector4(0f, 0f, 8f, 13f), all, all, new Vector4(0f, 0f, 8f, 13f), new Vector4(0f, 0f, 8f, 13f) } },
                new VbPart(0.0125f, 12f, 3f, 15.9875f, 16f, 16f, desk, desk, VbVillage.LecternTop, VbTiles.Planks, desk, desk) { turn = VbPart.Euler(-22.5f, 0f, 0f), uv = new[] { rim, rim, board, board, lip, lip } });
            VbBlock lectern = Block(Lectern, "Lectern", 2.5f, VbTool.Axe, VbShape.Model);
            Burns(lectern);
            lectern.metas = 4;
            lectern.look = (meta, _) => lecterns[meta & 3];
            lectern.aim = spot => VbWorld.Value(Lectern, spot.turn);
            Items[Lectern].tab = works;
            // Four slabs are two planks, and there are no slabs
            Make(Lectern, 1, true, (Planks, 2), (Bookshelf, 1));

            VbItem mutton = Thing(Mutton, "Raw Mutton"), cooked = Thing(CookedMutton, "Cooked Mutton");
            (mutton.tile, cooked.tile) = (VbVillage.MuttonItem, VbVillage.CookedMuttonItem);
            (mutton.food, cooked.food) = (2, 6);
            mutton.cooked = CookedMutton;
        }
    }

    /// <summary>One line in the window of a villager. The count of wants is the price right now.</summary>
    public sealed class VbTrade
    {
        public VbStack wants, also, gives;
        public byte price, uses, most, learn;
        public float moves;
        /// <summary>Goes up when it is sold out often and makes it dearer.</summary>
        public int demand;
        public bool Out => uses >= most;

        internal void Reprice() => wants.count = (byte)Mathf.Clamp(price + Mathf.Max(0, Mathf.FloorToInt(price * demand * moves)), 1, wants.Item.stack);

        public bool Pays(VbStack one, VbStack two) => one.id == wants.id && one.count >= wants.count && (also.Empty || two.id == also.id && two.count >= also.count);
    }

    /// <summary>What a villager offers. The host has it, and who trades with him gets a copy each time it changes.</summary>
    public sealed class VbShop
    {
        /// <summary>Id is the villager.</summary>
        public ushort id, learned;
        public byte job, level;
        public readonly List<VbTrade> trades = new List<VbTrade>();

        public void Write(BinaryWriter to)
        {
            to.Write(id);
            to.Write(learned);
            to.Write((byte)(job | level << 4));
            to.Write((byte)trades.Count);
            foreach (VbTrade trade in trades)
            {
                VbWorld.WriteStack(to, trade.wants);
                VbWorld.WriteStack(to, trade.also);
                VbWorld.WriteStack(to, trade.gives);
                to.Write(trade.price);
                to.Write(trade.uses);
                to.Write(trade.most);
                to.Write(trade.learn);
                to.Write((byte)Mathf.RoundToInt(trade.moves * 100f));
                to.Write((short)trade.demand);
            }
        }

        public static VbShop Read(BinaryReader from)
        {
            VbShop shop = new VbShop { id = from.ReadUInt16(), learned = from.ReadUInt16() };
            byte what = from.ReadByte(), count = from.ReadByte();
            (shop.job, shop.level) = ((byte)(what & 15), (byte)(what >> 4));
            if (shop.job == 0 || shop.job >= VbVillage.Jobs.Length || shop.level < 1 || shop.level > VbVillage.Levels.Length || count > VbVillage.Levels.Length * 2)
                throw new InvalidDataException("shop");
            for (int i = 0; i < count; i++)
            {
                VbTrade trade = new VbTrade { wants = VbWorld.ReadStack(from), also = VbWorld.ReadStack(from), gives = VbWorld.ReadStack(from), price = from.ReadByte(), uses = from.ReadByte(), most = from.ReadByte(), learn = from.ReadByte(), moves = from.ReadByte() / 100f, demand = from.ReadInt16() };
                if (trade.wants.Empty || trade.gives.Empty || trade.price == 0 || trade.uses > trade.most)
                    throw new InvalidDataException("trade");
                shop.trades.Add(trade);
            }
            return shop;
        }
    }

    /// <summary>The jobs of villagers and their trades, like in Minecraft Java.</summary>
    public static class VbVillage
    {
        internal const int WoolFace = VbTiles.Mechanics + 176, LecternBase = VbTiles.Mechanics + 177, LecternFront = VbTiles.Mechanics + 178, LecternBack = VbTiles.Mechanics + 179, LecternPost = VbTiles.Mechanics + 180, LecternDesk = VbTiles.Mechanics + 181, LecternTop = VbTiles.Mechanics + 182,
            SmithTop = VbTiles.Mechanics + 183, SmithFront = VbTiles.Mechanics + 184, SmithSide = VbTiles.Mechanics + 185, SmithBottom = VbTiles.Mechanics + 186, FletchTop = VbTiles.Mechanics + 187, FletchFront = VbTiles.Mechanics + 188, FletchSide = VbTiles.Mechanics + 189,
            MuttonItem = VbTiles.Mechanics + 190, CookedMuttonItem = VbTiles.Mechanics + 191, HeartPicture = VbTiles.Mechanics + 192;

        /// <summary>The order is in saves and packets.</summary>
        public static readonly string[] Jobs = { "Villager", "Farmer", "Librarian", "Toolsmith", "Cleric", "Fisherman", "Fletcher" }, Levels = { "Novice", "Apprentice", "Journeyman", "Expert", "Master" };
        private static readonly string[] works = { null, "Composter", "Lectern", "Smithing Table", "Brewing Stand", "Barrel", "Fletching Table" };
        /// <summary>Points a villager needs for each level.</summary>
        internal static readonly int[] Steps = { 0, 10, 70, 150, 250 };

        private enum Made : byte { Plain, Magic, Book }

        private struct Deal
        {
            public byte job, level, most, learn;
            public string wants, also, gives;
            public int price, extra, count;
            public float moves;
            public Made made;
        }

        private static Deal Buy(byte job, byte level, string what, int count, byte most, byte learn) => new Deal { job = job, level = level, wants = what, price = count, gives = "Emerald", count = 1, most = most, learn = learn, moves = 0.05f };
        private static Deal Sell(byte job, byte level, string what, int price, int count, byte most, byte learn, float moves = 0.05f, Made made = Made.Plain) => new Deal { job = job, level = level, wants = "Emerald", price = price, gives = what, count = count, most = most, learn = learn, moves = moves, made = made };
        private static Deal Change(byte job, byte level, string what, int count, string to, int gives, byte most, byte learn) => new Deal { job = job, level = level, wants = "Emerald", price = 1, also = what, extra = count, gives = to, count = gives, most = most, learn = learn, moves = 0.05f };
        private static Deal Magic(byte level, byte learn) => new Deal { job = 2, level = level, wants = "Emerald", price = 1, also = "Book", extra = 1, gives = "Enchanted Book", count = 1, most = 12, learn = learn, moves = 0.2f, made = Made.Book };

        // Those with something that does not exist here are left out
        private static readonly Deal[] deals =
        {
            Buy(1, 1, "Wheat", 20, 16, 2), Buy(1, 1, "Potato", 26, 16, 2), Buy(1, 1, "Carrot", 22, 16, 2), Buy(1, 1, "Beetroot", 15, 16, 2), Sell(1, 1, "Bread", 1, 6, 16, 1),
            Buy(1, 2, "Pumpkin", 6, 12, 10), Sell(1, 2, "Pumpkin Pie", 1, 4, 12, 5), Sell(1, 2, "Apple", 1, 4, 16, 5),
            Sell(1, 3, "Cookie", 3, 18, 12, 10), Buy(1, 3, "Melon", 4, 12, 20),
            Sell(1, 4, "Cake", 1, 1, 12, 15),
            Sell(1, 5, "Golden Carrot", 3, 3, 12, 30), Sell(1, 5, "Glistering Melon Slice", 4, 3, 12, 30),

            Buy(2, 1, "Paper", 24, 16, 2), Sell(2, 1, "Bookshelf", 9, 1, 12, 1), Magic(1, 1),
            Buy(2, 2, "Book", 4, 12, 10), Magic(2, 5), Sell(2, 2, "Lantern", 1, 1, 12, 5),
            Buy(2, 3, "Ink Sac", 5, 12, 20), Magic(3, 10), Sell(2, 3, "Glass", 1, 4, 12, 10),
            Buy(2, 4, "Book and Quill", 2, 12, 30), Magic(4, 15), Sell(2, 4, "Clock", 5, 1, 12, 15), Sell(2, 4, "Compass", 4, 1, 12, 15),
            Sell(2, 5, "Name Tag", 20, 1, 12, 30),

            Buy(3, 1, "Coal", 15, 16, 2), Sell(3, 1, "Stone Axe", 1, 1, 12, 1, 0.2f), Sell(3, 1, "Stone Shovel", 1, 1, 12, 1, 0.2f), Sell(3, 1, "Stone Pickaxe", 1, 1, 12, 1, 0.2f), Sell(3, 1, "Stone Hoe", 1, 1, 12, 1, 0.2f),
            Buy(3, 2, "Iron Ingot", 4, 12, 10), Sell(3, 2, "Bell", 36, 1, 12, 5, 0.2f),
            Buy(3, 3, "Flint", 30, 12, 20), Sell(3, 3, "Iron Axe", 1, 1, 3, 10, 0.2f, Made.Magic), Sell(3, 3, "Iron Shovel", 2, 1, 3, 10, 0.2f, Made.Magic), Sell(3, 3, "Iron Pickaxe", 3, 1, 3, 10, 0.2f, Made.Magic), Sell(3, 3, "Diamond Hoe", 4, 1, 3, 10, 0.2f),
            Buy(3, 4, "Diamond", 1, 12, 30), Sell(3, 4, "Diamond Axe", 12, 1, 3, 15, 0.2f, Made.Magic), Sell(3, 4, "Diamond Shovel", 5, 1, 3, 15, 0.2f, Made.Magic),
            Sell(3, 5, "Diamond Pickaxe", 13, 1, 3, 30, 0.2f, Made.Magic),

            Buy(4, 1, "Rotten Flesh", 32, 16, 2), Sell(4, 1, "Redstone Dust", 1, 2, 12, 1),
            Buy(4, 2, "Gold Ingot", 3, 12, 10), Sell(4, 2, "Lapis Lazuli", 1, 1, 12, 5),
            Buy(4, 3, "Rabbit's Foot", 2, 12, 20), Sell(4, 3, "Glowstone", 4, 1, 12, 10),
            Buy(4, 4, "Scute", 4, 12, 30), Buy(4, 4, "Glass Bottle", 9, 12, 30), Sell(4, 4, "Ender Pearl", 5, 1, 12, 15),
            Buy(4, 5, "Nether Wart", 22, 12, 30), Sell(4, 5, "Bottle o' Enchanting", 3, 1, 12, 30),

            Buy(5, 1, "String", 20, 16, 2), Buy(5, 1, "Coal", 10, 16, 2), Change(5, 1, "Raw Cod", 6, "Cooked Cod", 6, 16, 1), Sell(5, 1, "Bucket of Cod", 3, 1, 16, 1),
            Buy(5, 2, "Raw Cod", 15, 16, 10), Change(5, 2, "Raw Salmon", 6, "Cooked Salmon", 6, 16, 5), Sell(5, 2, "Campfire", 2, 1, 12, 5),
            Buy(5, 3, "Raw Salmon", 13, 16, 20), Sell(5, 3, "Fishing Rod", 3, 1, 3, 10, 0.2f, Made.Magic),
            Buy(5, 4, "Tropical Fish", 6, 12, 30),
            Buy(5, 5, "Pufferfish", 4, 12, 30), Buy(5, 5, "Oak Boat", 1, 12, 30),

            Buy(6, 1, "Stick", 32, 16, 2), Sell(6, 1, "Arrow", 1, 16, 12, 1), Change(6, 1, "Gravel", 10, "Flint", 10, 12, 1),
            Buy(6, 2, "Flint", 26, 12, 10), Sell(6, 2, "Bow", 2, 1, 12, 5),
            Buy(6, 3, "String", 14, 16, 20), Sell(6, 3, "Crossbow", 3, 1, 12, 10),
            Buy(6, 4, "Feather", 24, 16, 30), Sell(6, 4, "Bow", 2, 1, 3, 15, 0.05f, Made.Magic),
            Buy(6, 5, "Tripwire Hook", 8, 12, 30), Sell(6, 5, "Crossbow", 3, 1, 3, 15, 0.05f, Made.Magic)
        };

        private static readonly Dictionary<string, ushort> named = new Dictionary<string, ushort>();

        /// <summary>0 when there is no such item.</summary>
        internal static ushort Id(string name)
        {
            if (named.Count == 0)
                foreach (VbItem item in VbData.Items.Values.Where(item => item.tab != ""))
                    named[item.name] = item.id;
            return named.TryGetValue(name, out ushort id) ? id : (ushort)0;
        }

        private static bool Exists(Deal deal) => Id(deal.wants) != 0 && Id(deal.gives) != 0 && (deal.also == null || Id(deal.also) != 0);

        /// <summary>The job at this block, 0 for none.</summary>
        internal static int JobAt(byte block) => block == 0 ? 0 : Mathf.Max(0, Array.IndexOf(works, VbData.Blocks[block].name));

        #region Trading
        /// <summary>Shows a villager's trades to this player. Set by the part that knows the windows.</summary>
        internal static Action<int, VbShop> Show = (_, __) => { };

        internal static VbShop Start(ushort id, int job, int level, System.Random dice)
        {
            VbShop shop = new VbShop { id = id, job = (byte)job, learned = (ushort)Steps[level - 1] };
            while (shop.level < level)
                Rise(shop, dice);
            return shop;
        }

        internal static bool CanRise(VbShop shop) => shop.level < Levels.Length && shop.learned >= Steps[shop.level];

        /// <summary>The next level, with two more trades.</summary>
        internal static void Rise(VbShop shop, System.Random dice)
        {
            shop.level++;
            List<Deal> pool = deals.Where(deal => deal.job == shop.job && deal.level == shop.level && Exists(deal)).ToList();
            for (int i = 0; i < 2 && pool.Count > 0; i++)
            {
                int pick = dice.Next(pool.Count);
                shop.trades.Add(Roll(pool[pick], dice));
                pool.RemoveAt(pick);
            }
        }

        private static VbTrade Roll(Deal deal, System.Random dice)
        {
            VbTrade trade = new VbTrade { gives = new VbStack(Id(deal.gives), deal.count), most = deal.most, learn = deal.learn, moves = deal.moves };
            if (deal.also != null)
                trade.also = new VbStack(Id(deal.also), deal.extra);
            int price = deal.price;
            if (deal.made == Made.Magic)
            {
                int level = 5 + dice.Next(15);
                price += level;
                foreach ((VbSpell spell, int rank) in VbMagic.Pick(dice, trade.gives.Item, level))
                    trade.gives.magic = VbMagic.With(trade.gives.magic, spell, rank);
            }
            else if (deal.made == Made.Book)
            {
                VbSpell spell = (VbSpell)dice.Next(VbMagic.Spells);
                int rank = 1 + dice.Next(VbMagic.All[(int)spell].most);
                trade.gives = VbMagic.Book(spell, rank);
                price = (2 + dice.Next(5 + rank * 10) + 3 * rank) * (spell == VbSpell.Mending ? 2 : 1);
            }
            trade.price = (byte)Math.Min(price, 64);
            trade.wants = new VbStack(Id(deal.wants), trade.price);
            return trade;
        }

        /// <summary>Host only. What they paid has to be exactly the price.</summary>
        internal static bool Trade(VbShop shop, int which, VbStack paid, VbStack also, int actor)
        {
            if (which < 0 || which >= shop.trades.Count)
                return false;
            VbTrade trade = shop.trades[which];
            if (trade.Out || !trade.Pays(paid, also) || paid.count != trade.wants.count || also.count != trade.also.count)
                return false;
            trade.uses++;
            shop.learned = (ushort)Math.Min(shop.learned + trade.learn, 9999);
            VbWorld.Give(actor, trade.gives);
            return true;
        }

        internal static bool Sold(VbShop shop) => shop.trades.Any(trade => trade.uses > 0);

        internal static void Restock(VbShop shop)
        {
            foreach (VbTrade trade in shop.trades)
            {
                trade.demand = Mathf.Clamp(trade.demand + trade.uses - (trade.most - trade.uses), -9999, 9999);
                trade.uses = 0;
                trade.Reprice();
            }
        }
        #endregion

        #region What creatures eat
        private static readonly string[] meats = { "Raw Beef", "Steak", "Raw Mutton", "Cooked Mutton", "Raw Porkchop", "Cooked Porkchop", "Raw Chicken", "Cooked Chicken", "Raw Rabbit", "Cooked Rabbit", "Rotten Flesh" };

        internal static bool Meat(ushort id) => Array.IndexOf(meats, VbData.Item(id)?.name) >= 0;
        internal static bool Seeds(ushort id) => id == VbData.WheatSeeds || id == VbData.MelonSeeds || id == VbData.PumpkinSeeds || id == VbData.BeetrootSeeds;
        internal static bool Roots(ushort id) => id == VbData.Carrot || id == VbData.Potato || id == VbData.Beetroot;
        #endregion
    }
}
