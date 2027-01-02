/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbMusic.cs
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
    /// <summary>The jukebox with its discs, and the small things of a home.</summary>
    public static partial class VbData
    {
        public const byte Jukebox = 170, Campfire = 171, Lantern = 172, ItemFrame = 173, Bookshelf = 174, FlowerPot = 175, Barrel = 176;
        public const ushort FirstDisc = 600, Book = 616, Paper = 617;
        private const int JukeTop = VbTiles.Mechanics + 0, JukeSide = VbTiles.Mechanics + 1, FireLog = VbTiles.Mechanics + 2, FireLogLit = VbTiles.Mechanics + 3, FireFlame = VbTiles.Mechanics + 4, LanternSkin = VbTiles.Mechanics + 5,
            FrameBack = VbTiles.Mechanics + 6, FrameWood = VbTiles.Mechanics + 7, ShelfSide = VbTiles.Mechanics + 8, BarrelTop = VbTiles.Mechanics + 9, BarrelOpen = VbTiles.Mechanics + 10, BarrelSide = VbTiles.Mechanics + 11, BarrelBottom = VbTiles.Mechanics + 12,
            ChestLeft = VbTiles.Mechanics + 13, ChestRight = VbTiles.Mechanics + 14, ChestTopLeft = VbTiles.Mechanics + 15, ChestTopRight = VbTiles.Mechanics + 16, ChestInLeft = VbTiles.Mechanics + 17, ChestInRight = VbTiles.Mechanics + 18,
            PotSkin = VbTiles.Mechanics + 19, CampfireIcon = VbTiles.Mechanics + 20, LanternIcon = VbTiles.Mechanics + 21, FrameIcon = VbTiles.Mechanics + 22, PotIcon = VbTiles.Mechanics + 23, BookIcon = VbTiles.Mechanics + 24, PaperIcon = VbTiles.Mechanics + 25,
            Disc13Icon = VbTiles.Mechanics + 28, DiscCatIcon = VbTiles.Mechanics + 29, DiscBlocksIcon = VbTiles.Mechanics + 30, DiscChirpIcon = VbTiles.Mechanics + 31, DiscFarIcon = VbTiles.Mechanics + 32, DiscMallIcon = VbTiles.Mechanics + 33, DiscMellohiIcon = VbTiles.Mechanics + 34, DiscStalIcon = VbTiles.Mechanics + 35,
            DiscStradIcon = VbTiles.Mechanics + 36, DiscWardIcon = VbTiles.Mechanics + 37, Disc11Icon = VbTiles.Mechanics + 38, DiscWaitIcon = VbTiles.Mechanics + 39, DiscPigstepIcon = VbTiles.Mechanics + 40, DiscOthersideIcon = VbTiles.Mechanics + 41, Disc5Icon = VbTiles.Mechanics + 42;
        internal const int NotePicture = VbTiles.Mechanics + 26, SmokePicture = VbTiles.Mechanics + 27;

        static partial void AddMusic()
        {
            const string works = "Functional Blocks";
            VbBlock Home(byte id, string name, float hardness, VbTool tool, VbShape shape = VbShape.Cube)
            {
                VbBlock block = Block(id, name, hardness, tool, shape);
                Items[id].tab = works;
                block.metas = 1;
                return block;
            }

            VbBlock jukebox = Home(Jukebox, "Jukebox", 3f, VbTool.Axe);
            jukebox.metas = 2;
            jukebox.slots = 1;
            jukebox.holds = (_, item) => VbMusic.DiscOf(item.id) >= 0;
            jukebox.face = (_, side) => side == 2 ? JukeTop : JukeSide;
            jukebox.ask = (meta, held) => meta == 1 ? VbAsk.Yes : held != null && VbMusic.DiscOf(held.id) >= 0 ? VbAsk.Takes : VbAsk.No;
            jukebox.hint = (meta, held) => meta == 1 ? "Take the disc" : held != null && VbMusic.DiscOf(held.id) >= 0 ? "Play" : null;
            jukebox.use = VbMusic.UseJukebox;
            Items[Jukebox].fuel = 12f;
            for (int i = 0; i < VbMusic.Discs.Length; i++)
            {
                VbItem disc = Thing((ushort)(FirstDisc + i), $"Music Disc ({VbMusic.Discs[i].title})");
                disc.stack = 1;
                disc.tab = "Tools & Utilities";
                disc.tile = Disc13Icon + i;
            }

            VbBlock campfire = Home(Campfire, "Campfire", 3f, VbTool.Axe, VbShape.Model);
            campfire.metas = 8;
            campfire.slots = 4;
            campfire.high = 0.4375f;
            campfire.drop = Ember;
            campfire.loot = (_, __, ___) => new[] { new VbStack(Ember, 2) };
            campfire.shine = meta => VbMusic.Burns(meta) ? 15 : 0;
            campfire.reach = _ => new Bounds(new Vector3(8f, 3.5f, 8f), new Vector3(16f, 7f, 16f));
            campfire.aim = spot => VbWorld.Value(Campfire, spot.turn);
            campfire.holds = (_, __) => false;
            campfire.look = CampfireLook();
            campfire.ask = VbMusic.AskCampfire;
            campfire.hint = (meta, held) => VbMusic.AskCampfire(meta, held) == VbAsk.No ? null : VbMusic.Roasts(held) ? "Cook" : "Put it out";
            campfire.use = VbMusic.UseCampfire;
            campfire.near = cell => VbMusic.Warm(cell);
            campfire.later = (cell, _) => VbMusic.CookOnFire(cell);
            Items[Campfire].tile = CampfireIcon;

            VbBlock lantern = Hard(Home(Lantern, "Lantern", 5.25f, VbTool.Pick, VbShape.Model), 0);
            lantern.metas = 2;
            lantern.light = 15;
            lantern.reach = meta => new Bounds(new Vector3(8f, meta == 1 ? 5.5f : 4.5f, 8f), new Vector3(6f, 9f, 6f));
            lantern.look = LanternLook();
            lantern.aim = spot => VbWorld.Value(Lantern, spot.side == 3 || !VbWorld.Solid(spot.cell + Vector3Int.down) ? 1 : 0);
            lantern.stays = (cell, value) => VbWorld.Solid(cell + (VbWorld.Meta(value) == 1 ? Vector3Int.up : Vector3Int.down));
            Items[Lantern].tile = LanternIcon;

            VbBlock frame = Home(ItemFrame, "Item Frame", 0.1f, VbTool.None, VbShape.Model);
            frame.metas = 128;
            frame.slots = 1;
            frame.passes = true;
            frame.sound = "wood";
            frame.holds = (_, __) => false;
            VbPart[][] frames = FrameLook();
            frame.look = (meta, _) => frames[Math.Min(meta & 7, 5)];
            frame.reach = meta =>
            {
                Vector3 way = VbWorld.Sides[Math.Min(meta & 7, 5)], size = new Vector3(way.x != 0f ? 1f : 12f, way.y != 0f ? 1f : 12f, way.z != 0f ? 1f : 12f);
                return new Bounds(new Vector3(8f, 8f, 8f) - way * 7.5f, size);
            };
            frame.aim = spot => VbWorld.Value(ItemFrame, spot.side);
            frame.stays = (cell, value) => (VbWorld.Meta(value) & 7) < 6 && VbWorld.Solid(cell - VbWorld.Sides[VbWorld.Meta(value) & 7]);
            frame.ask = (meta, held) => (meta & 64) != 0 ? VbAsk.Yes : held != null ? VbAsk.Takes : VbAsk.No;
            frame.hint = (meta, held) => (meta & 64) != 0 ? "Turn" : held != null ? "Put in" : null;
            frame.use = VbMusic.UseFrame;
            Items[ItemFrame].tile = FrameIcon;

            VbBlock shelf = Home(Bookshelf, "Bookshelf", 2.25f, VbTool.Axe);
            Burns(shelf);
            shelf.face = (_, side) => side == 2 || side == 3 ? VbTiles.Planks : ShelfSide;
            shelf.loot = (_, __, ___) => new[] { new VbStack(Book, 3) };
            Items[Bookshelf].fuel = 12f;

            VbBlock pot = Home(FlowerPot, "Flower Pot", 0.1f, VbTool.None, VbShape.Model);
            pot.metas = VbMusic.Potted.Length + 1;
            pot.high = 0.375f;
            pot.sound = "stone";
            pot.reach = _ => new Bounds(new Vector3(8f, 3f, 8f), new Vector3(6f, 6f, 6f));
            VbPart[][] pots = Enumerable.Range(0, pot.metas).Select(PotLook).ToArray();
            pot.look = (meta, _) => pots[Math.Min(meta, pots.Length - 1)];
            pot.ask = (meta, held) => meta != 0 ? VbAsk.Yes : held != null && Array.IndexOf(VbMusic.Potted, held.id) >= 0 ? VbAsk.Takes : VbAsk.No;
            pot.hint = (meta, held) => meta != 0 ? "Take the plant" : held != null && Array.IndexOf(VbMusic.Potted, held.id) >= 0 ? "Plant" : null;
            pot.use = VbMusic.UsePot;
            pot.loot = (_, value, __) => VbWorld.Meta(value) == 0 ? new[] { new VbStack(FlowerPot) } : new[] { new VbStack(FlowerPot), new VbStack(VbMusic.Potted[VbWorld.Meta(value) - 1]) };
            Items[FlowerPot].tile = PotIcon;

            VbBlock barrel = Home(Barrel, "Barrel", 3.75f, VbTool.Axe);
            barrel.metas = 16;
            barrel.slots = VbWorld.CrateSlots;
            barrel.aim = spot => VbWorld.Value(Barrel, spot.pitch > 45f ? 2 : spot.pitch < -45f ? 3 : Array.IndexOf(VbWorld.Sides, Ahead(spot.turn ^ 2)));
            barrel.face = (meta, side) => side == (meta & 7) ? (meta & 8) != 0 ? BarrelOpen : BarrelTop : side == ((meta & 7) ^ 1) ? BarrelBottom : BarrelSide;
            barrel.hint = (_, __) => "Open";
            barrel.use = VbMusic.Peek;
            barrel.near = VbMusic.Settle;
            barrel.later = (cell, _) => VbMusic.Recount(cell);
            Items[Barrel].fuel = 12f;

            VbBlock chest = Blocks[Crate];
            VbPart[][][] halves = { ChestLook(true), ChestLook(false) };
            VbPart[][] openLeft = ChestLook(true, 80f), openRight = ChestLook(false, 80f);
            Func<int, VbNear, VbPart[]> single = chest.look;
            chest.metas = 32;
            chest.look = (meta, near) => meta >> 3 == 1 ? ((meta & 4) != 0 ? openLeft : halves[0])[meta & 3] : meta >> 3 == 2 ? ((meta & 4) != 0 ? openRight : halves[1])[meta & 3] : single(meta, near);
            chest.aim = VbMusic.AimChest;
            chest.placed = VbMusic.JoinChest;
            chest.near = VbMusic.Settle;
            chest.use = VbMusic.Peek;
            chest.later = (cell, _) => VbMusic.Recount(cell);

            VbRedstone.Reads[Jukebox] = VbRedstone.Reads[ItemFrame] = VbMusic.Signal;
            VbRedstone.Reads[Campfire] = _ => -1;
            VbRedstone.Leaves[Campfire] = VbRedstone.Leaves[ItemFrame] = (_, __) => false;
            VbRedstone.Leaves[Jukebox] = (_, __) => VbRedstone.SongOver();
            VbRedstone.Reads[Crate] = VbMusic.Fullness;
            VbRedstone.Weak[Jukebox] = (cell, _, __) => VbMusic.Plays(cell) ? 15 : 0;
            VbRedstone.Joins[Jukebox] = (_, __) => true;

            Thing(Book, "Book").tile = BookIcon;
            Thing(Paper, "Paper").tile = PaperIcon;

            Make(Jukebox, 1, true, (Planks, 8), (Sunstone, 1));
            Make(Campfire, 1, true, (Stick, 3), (Ember, 1), (Heartwood, 3));
            Make(Lantern, 1, true, (IronNugget, 8), (Torch, 1));
            Make(ItemFrame, 1, true, (Stick, 8), (Hide, 1));
            Make(Bookshelf, 1, true, (Planks, 6), (Book, 3));
            Make(Book, 1, false, (Paper, 3), (Hide, 1));
        }

        private static VbPart With(VbPart part, params Vector4[] uv)
        {
            part.uv = uv;
            return part;
        }

        private static Func<int, VbNear, VbPart[]> CampfireLook()
        {
            VbPart[] Build(bool lit)
            {
                int hot = lit ? FireLogLit : FireLog;
                Vector4 end = new Vector4(0f, 4f, 4f, 8f), bark = new Vector4(0f, 0f, 16f, 4f), back = new Vector4(16f, 0f, 0f, 4f), ember = new Vector4(0f, 4f, 16f, 8f);
                VbPart High(float z, bool front) => With(new VbPart(0f, 3f, z, 16f, 7f, z + 4f, FireLog, FireLog, FireLog, hot, hot, hot), end, end, bark, ember, front ? back : bark, front ? bark : back);
                // The low logs lie across, so they are made the other way and turned
                VbPart Low(float z, bool left)
                {
                    VbPart log = With(new VbPart(0f, 0f, z, 16f, 4f, z + 4f, FireLog, FireLog, FireLog, FireLog, left ? hot : FireLog, left ? FireLog : hot), end, end, bark, bark, left ? new Vector4(0f, 1f, 16f, 5f) : bark, left ? back : new Vector4(16f, 1f, 0f, 5f));
                    log.turn = VbPart.Euler(0f, 90f, 0f);
                    return log;
                }
                VbPart ash = With(new VbPart(0f, 0f, 5f, 16f, 1f, 11f, -1, -1, hot, FireLog, FireLog, FireLog), default, default, new Vector4(0f, 8f, 16f, 14f), new Vector4(0f, 8f, 16f, 14f), new Vector4(0f, 15f, 16f, 16f), new Vector4(0f, 15f, 16f, 16f));
                ash.turn = VbPart.Euler(0f, 90f, 0f);
                List<VbPart> parts = new List<VbPart> { Low(1f, false), Low(11f, true), High(11f, false), High(1f, true), ash };
                if (!lit)
                    return parts.ToArray();
                Vector4 all = new Vector4(0f, 0f, 16f, 16f);
                for (int i = 0; i < 2; i++)
                {
                    VbPart flame = With(new VbPart(-2.18f, 1f, 8f, 18.18f, 17f, 8f, FireFlame), all, all, all, all, all, all);
                    flame.turn = VbPart.Euler(0f, 45f + i * 90f, 0f);
                    flame.glow = flame.clear = flame.soft = true;
                    parts.Add(flame);
                }
                return parts.ToArray();
            }
            VbPart[][] lit = VbPart.Turns(Build(true)), cold = VbPart.Turns(Build(false));
            return (meta, _) => (VbMusic.Burns(meta) ? lit : cold)[meta & 3];
        }

        private static Func<int, VbNear, VbPart[]> LanternLook()
        {
            VbPart[] Build(float up)
            {
                Vector4 body = new Vector4(0f, 2f, 6f, 9f), lid = new Vector4(0f, 9f, 6f, 15f), neck = new Vector4(1f, 0f, 5f, 2f), cap = new Vector4(1f, 10f, 5f, 14f);
                VbPart Chain(float low, float high, float turn, float from, float to)
                {
                    Vector4 links = new Vector4(11f, from, 14f, to);
                    VbPart chain = With(new VbPart(6.5f, low, 8f, 9.5f, high, 8f, LanternSkin), links, links, links, links, links, links);
                    chain.turn = VbPart.Euler(0f, turn, 0f);
                    chain.clear = chain.soft = true;
                    return chain;
                }
                return new[]
                {
                    With(new VbPart(5f, up, 5f, 11f, 7f + up, 11f, LanternSkin), body, body, lid, lid, body, body),
                    With(new VbPart(6f, 7f + up, 6f, 10f, 9f + up, 10f, LanternSkin), neck, neck, cap, cap, neck, neck),
                    up == 0f ? Chain(9f, 11f, 45f, 1f, 3f) : Chain(11f, 15f, 45f, 1f, 5f),
                    up == 0f ? Chain(9f, 11f, 135f, 10f, 12f) : Chain(10f, 16f, 135f, 6f, 12f)
                };
            }
            VbPart[] stands = Build(0f), hangs = Build(1f);
            return (meta, _) => meta == 1 ? hangs : stands;
        }

        // Its back is at +z, and it looks along the side of the block it hangs on
        private static VbPart[][] FrameLook()
        {
            VbPart[] frame =
            {
                new VbPart(3f, 3f, 15.5f, 13f, 13f, 16f, FrameBack) { soft = true },
                new VbPart(2f, 2f, 15f, 14f, 3f, 16f, FrameWood) { soft = true },
                new VbPart(2f, 13f, 15f, 14f, 14f, 16f, FrameWood) { soft = true },
                new VbPart(2f, 3f, 15f, 3f, 13f, 16f, FrameWood) { soft = true },
                new VbPart(13f, 3f, 15f, 14f, 13f, 16f, FrameWood) { soft = true }
            };
            return Enumerable.Range(0, 6).Select(side => VbPart.Turned(frame, VbMusic.Facing(side))).ToArray();
        }

        private static VbPart[] PotLook(int meta)
        {
            List<VbPart> parts = new List<VbPart>
            {
                new VbPart(5f, 0f, 5f, 6f, 6f, 11f, PotSkin),
                new VbPart(10f, 0f, 5f, 11f, 6f, 11f, PotSkin),
                new VbPart(6f, 0f, 5f, 10f, 6f, 6f, PotSkin),
                new VbPart(6f, 0f, 10f, 10f, 6f, 11f, PotSkin),
                new VbPart(6f, 0f, 6f, 10f, 4f, 10f, -1, -1, VbTiles.Loam, PotSkin, -1, -1)
            };
            // The walls are the bottom six rows of the picture, and the rim is above them
            Vector4 side = new Vector4(5f, 10f, 11f, 16f), part = new Vector4(6f, 10f, 10f, 16f);
            parts[0].uv = parts[1].uv = new[] { side, side, default, default, new Vector4(5f, 10f, 6f, 16f), new Vector4(5f, 10f, 6f, 16f) };
            parts[2].uv = parts[3].uv = new[] { default, default, default, default, part, part };
            if (meta == 0)
                return parts.ToArray();
            ushort plant = VbMusic.Potted[meta - 1];
            if (plant == Cactus)
            {
                int spikes = Blocks[Cactus].face(0, 0);
                parts.Add(new VbPart(6f, 4f, 6f, 10f, 16f, 10f, spikes, spikes, Blocks[Cactus].face(0, 2), -1, spikes, spikes) { soft = true });
                return parts.ToArray();
            }
            Vector4 all = new Vector4(0f, 0f, 16f, 16f);
            int tile = plant == Truffle ? VbPlants.BrownMushroom : Items[plant].tile;
            for (int i = 0; i < 2; i++)
            {
                VbPart leaves = With(new VbPart(0.36f, 4f, 8f, 15.64f, 16f, 8f, tile), all, all, all, all, all, all);
                leaves.turn = VbPart.Euler(0f, 45f + i * 90f, 0f);
                leaves.clear = leaves.soft = true;
                parts.Add(leaves);
            }
            return parts.ToArray();
        }

        // Left and right are for who stands in front of it
        private static VbPart[][] ChestLook(bool left, float open = 0f)
        {
            int front = left ? ChestLeft : ChestRight, back = left ? ChestRight : ChestLeft, top = left ? ChestTopLeft : ChestTopRight, inside = left ? ChestInLeft : ChestInRight, outer = VbTiles.CrateSide;
            float x0 = left ? 1f : 0f, x1 = left ? 16f : 15f;
            int right = left ? -1 : outer, far = left ? outer : -1;
            Vector4 lid = new Vector4(x0, 1f, x1, 6f), behind = new Vector4(left ? 0f : 1f, 1f, left ? 15f : 16f, 6f), side = new Vector4(1f, 1f, 15f, 6f);
            VbPart Part(VbPart part)
            {
                part.pivot = new Vector3(8f, 9f, 15f);
                part.turn = open == 0f ? Quaternion.identity : VbPart.Euler(open, 0f, 0f);
                return part;
            }
            return VbPart.Turns(
                new VbPart(x0, 0f, 1f, x1, 10f, 15f, right, far, inside, top, back, front),
                Part(With(new VbPart(x0, 9f, 1f, x1, 14f, 15f, right, far, top, inside, back, front), side, side, default, default, behind, lid)),
                Part(new VbPart(left ? 15f : 0f, 7f, 0f, left ? 16f : 1f, 11f, 1f, VbTiles.Latch)));
        }
    }

    public static partial class VbRedstone
    {
        /// <summary>A hopper takes a disc only after its song.</summary>
        internal static bool SongOver() => working.HasValue && !VbMusic.Plays(working.Value + Vector3Int.up);
    }

    /// <summary>The rules of the jukebox, the campfire, the item frame and the chests.</summary>
    public static class VbMusic
    {
        /// <summary>In the order of their ids and of their signals, which are 1 to 15. File is in the Music folder, seconds are how long the song is in Minecraft.</summary>
        public static readonly (string file, string title, int seconds)[] Discs =
        {
            ("disc_13", "C418 - 13", 178), ("disc_cat", "C418 - cat", 185), ("disc_blocks", "C418 - blocks", 345), ("disc_chirp", "C418 - chirp", 185), ("disc_far", "C418 - far", 174), ("disc_mall", "C418 - mall", 197), ("disc_mellohi", "C418 - mellohi", 96), ("disc_stal", "C418 - stal", 150),
            ("disc_strad", "C418 - strad", 188), ("disc_ward", "C418 - ward", 251), ("disc_11", "C418 - 11", 71), ("disc_wait", "C418 - wait", 238), ("disc_pigstep", "Lena Raine - Pigstep", 149), ("disc_otherside", "Lena Raine - otherside", 195), ("disc_5", "Samuel Aberg - 5", 178)
        };
        /// <summary>The first 12 are the ones a creeper can drop.</summary>
        public const int FromCreepers = 12;
        private const int RoastTime = 30;
        private static readonly List<Vector3Int> found = new List<Vector3Int>();
        private static readonly Dictionary<(Vector3Int cell, int actor), long> lookers = new Dictionary<(Vector3Int, int), long>();

        #region The jukebox
        public static int DiscOf(ushort id) => id >= VbData.FirstDisc && id < VbData.FirstDisc + Discs.Length ? id - VbData.FirstDisc : -1;

        /// <summary>Which disc is in it, -1 for none. At is how many seconds it has played.</summary>
        public static int DiscIn(Vector3Int cell, out float at)
        {
            at = 0f;
            if (!VbWorld.Boxes.TryGetValue(cell, out VbBox box) || box.slots[0].Empty || VbWorld.Block(VbWorld.Get(cell)) != VbData.Jukebox)
                return -1;
            at = box.burn;
            return DiscOf(box.slots[0].id);
        }

        public static bool Plays(Vector3Int cell) => DiscIn(cell, out float at) is int disc && disc >= 0 && at < Discs[disc].seconds;

        /// <summary>What a comparator reads from a jukebox or an item frame.</summary>
        public static int Signal(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            int meta = VbWorld.Meta(value);
            return VbWorld.Block(value) == VbData.Jukebox ? DiscIn(cell, out _) + 1 : VbWorld.Block(value) == VbData.ItemFrame && (meta & 64) != 0 ? (meta >> 3 & 7) + 1 : 0;
        }

        /// <summary>Everyone counts how far the songs are, for who hosts next and who joins late.</summary>
        public static void Tick(float seconds)
        {
            found.Clear();
            foreach (KeyValuePair<Vector3Int, VbBox> pair in VbWorld.Boxes)
            {
                ushort value = VbWorld.Get(pair.Key);
                if (VbWorld.Block(value) != VbData.Jukebox)
                    continue;
                VbBox box = pair.Value;
                bool played = Plays(pair.Key);
                box.burn = box.slots[0].Empty ? 0f : Math.Min(999f, box.burn + seconds);
                if (VbWorld.Hosting && (played != Plays(pair.Key) || VbWorld.Meta(value) != (box.slots[0].Empty ? 0 : 1)))
                    found.Add(pair.Key);
            }
            foreach (Vector3Int cell in found)
            {
                VbWorld.Set(cell, VbWorld.Value(VbData.Jukebox, DiscIn(cell, out _) < 0 ? 0 : 1));
                VbWorld.Tell(cell);
            }
        }

        internal static bool UseJukebox(VbTouch touch)
        {
            if (!(VbWorld.BoxAt(touch.cell) is VbBox box))
                return false;
            bool full = !box.slots[0].Empty;
            if (full)
                VbWorld.AddDrop(box.slots[0], VbWorld.Middle(touch.cell + Vector3Int.up));
            else if (DiscOf(touch.held) < 0 || !touch.Paid)
                return false;
            box.slots[0] = full ? default : new VbStack(touch.held);
            box.burn = 0f;
            VbWorld.Set(touch.cell, VbWorld.Value(VbData.Jukebox, full ? 0 : 1));
            VbWorld.TellBox(touch.cell);
            // A disc that came while another one was in goes back
            return !full || touch.stack.Empty;
        }
        #endregion

        #region The campfire
        internal static bool Burns(int meta) => (meta & 4) == 0;
        internal static bool Roasts(VbItem item) => item != null && item.cooked != 0 && VbData.Item(item.cooked)?.food > 0;

        internal static VbAsk AskCampfire(int meta, VbItem held) =>
            Roasts(held) || Burns(meta) && held?.id == VbData.WaterBucket ? VbAsk.Takes : Burns(meta) && held != null && held.tool == VbTool.Spade ? VbAsk.Wears : VbAsk.No;

        internal static bool UseCampfire(VbTouch touch)
        {
            int meta = VbWorld.Meta(VbWorld.Get(touch.cell));
            VbItem held = VbData.Item(touch.held);
            VbAsk ask = AskCampfire(meta, held);
            if (ask == VbAsk.No || ask == VbAsk.Takes && !touch.Paid)
                return false;
            if (!Roasts(held))
            {
                VbWorld.Set(touch.cell, VbWorld.Value(VbData.Campfire, meta | 4));
                if (!touch.stack.Empty)
                    VbWorld.Give(touch.actor, new VbStack(VbData.Bucket));
                return true;
            }
            VbBox box = VbWorld.BoxAt(touch.cell);
            int slot = box == null ? -1 : Array.FindIndex(box.slots, stack => stack.Empty);
            if (slot < 0)
                return false;
            box.slots[slot] = new VbStack(touch.held);
            SetRoasted(box, slot, 0);
            VbWorld.TellBox(touch.cell);
            Warm(touch.cell);
            return true;
        }

        // Each of the four has its own 0 to 30 seconds. All of them are one number of up to 31^4, which a float keeps exactly
        private static int Roasted(VbBox box, int slot) => (int)(box.burn * 1024f) / Power(slot) % (RoastTime + 1);
        private static void SetRoasted(VbBox box, int slot, int seconds) => box.burn = ((int)(box.burn * 1024f) + (seconds - Roasted(box, slot)) * Power(slot)) / 1024f;
        private static int Power(int slot) => slot == 0 ? 1 : (RoastTime + 1) * Power(slot - 1);

        internal static void Warm(Vector3Int cell)
        {
            if (VbWorld.Boxes.TryGetValue(cell, out VbBox box) && !Array.TrueForAll(box.slots, stack => stack.Empty))
                VbWorld.Later(cell, 10);
        }

        internal static void CookOnFire(Vector3Int cell)
        {
            if (!VbWorld.Boxes.TryGetValue(cell, out VbBox box))
                return;
            bool lit = Burns(VbWorld.Meta(VbWorld.Get(cell)));
            for (int i = 0; i < box.slots.Length; i++)
            {
                if (box.slots[i].Empty)
                    continue;
                int done = Math.Max(0, Roasted(box, i) + (lit ? 1 : -2));
                if (done >= RoastTime)
                {
                    VbWorld.AddDrop(new VbStack(box.slots[i].Item.cooked), VbWorld.Middle(cell));
                    box.slots[i] = default;
                    done = 0;
                    VbWorld.TellBox(cell);
                }
                SetRoasted(box, i, done);
            }
            Warm(cell);
        }
        #endregion

        #region The item frame
        /// <summary>Turns something that looks along -z to look along this side.</summary>
        internal static Quaternion Facing(int side) => side == 2 ? VbPart.Euler(90f, 0f, 0f) : side == 3 ? VbPart.Euler(-90f, 0f, 0f) : VbPart.Euler(0f, side == 0 ? 270f : side == 1 ? 90f : side == 4 ? 180f : 0f, 0f);

        internal static bool UseFrame(VbTouch touch)
        {
            int meta = VbWorld.Meta(VbWorld.Get(touch.cell));
            if ((meta & 64) != 0)
            {
                VbWorld.Set(touch.cell, VbWorld.Value(VbData.ItemFrame, meta & 71 | (meta + 8 & 56)));
                return touch.stack.Empty;
            }
            if (touch.held == 0 || VbData.Item(touch.held) == null || !touch.Paid || !(VbWorld.BoxAt(touch.cell) is VbBox box))
                return false;
            box.slots[0] = touch.stack.Empty ? new VbStack(touch.held) : touch.stack;
            VbWorld.Set(touch.cell, VbWorld.Value(VbData.ItemFrame, meta & 7 | 64));
            VbWorld.TellBox(touch.cell);
            return true;
        }
        #endregion

        #region The flower pot
        /// <summary>What can be in a pot, and its meta is one more than the place here. Only add at the end.</summary>
        internal static readonly ushort[] Potted =
        {
            VbData.Dandelion, VbData.Poppy, VbData.Cornflower, VbData.OxeyeDaisy, VbData.AzureBluet, VbData.RedMushroom, VbData.Truffle,
            VbData.OakSapling, VbData.BirchSapling, VbData.SpruceSapling, VbData.JungleSapling, VbData.AcaciaSapling, VbData.DarkOakSapling, VbData.CherrySapling, VbData.Cactus
        };

        internal static bool UsePot(VbTouch touch)
        {
            int meta = VbWorld.Meta(VbWorld.Get(touch.cell)), plant = Array.IndexOf(Potted, touch.held);
            if (meta == 0 && (plant < 0 || !touch.Paid))
                return false;
            VbWorld.Set(touch.cell, VbWorld.Value(VbData.FlowerPot, meta == 0 ? plant + 1 : 0));
            if (meta != 0)
                VbWorld.Give(touch.actor, new VbStack(Potted[meta - 1]));
            return meta == 0 || touch.stack.Empty;
        }
        #endregion

        #region Chests and barrels
        /// <summary>The meta of a chest: 1 and 2 are its turn, 4 is open, 8 is the left half of a big one and 16 the right half.</summary>
        private static Vector3Int Partner(Vector3Int cell, int meta) => cell + VbData.Ahead((meta & 3) + (meta >> 3 == 1 ? 1 : 3) & 3);

        /// <summary>The cell with the first 27 slots, and the one with the others when it is a big chest.</summary>
        public static Vector3Int First(Vector3Int cell, out Vector3Int? second)
        {
            ushort value = VbWorld.Get(cell);
            int meta = VbWorld.Meta(value);
            second = null;
            if (VbWorld.Block(value) != VbData.Crate || !Joined(cell, meta))
                return cell;
            Vector3Int other = Partner(cell, meta);
            second = meta >> 3 == 1 ? other : cell;
            return meta >> 3 == 1 ? cell : other;
        }

        /// <summary>What a comparator reads from a chest. A big one counts as one box.</summary>
        internal static int Fullness(Vector3Int cell)
        {
            float full = 0f;
            int slots = 0;
            void Add(Vector3Int at)
            {
                bool there = VbWorld.Boxes.TryGetValue(at, out VbBox box);
                full = there ? VbRedstone.Full(box, full) : full;
                slots += there ? box.slots.Length : VbWorld.CrateSlots;
            }
            Add(First(cell, out Vector3Int? second));
            if (second.HasValue)
                Add(second.Value);
            return VbRedstone.Scale(full, slots);
        }

        private static bool Joined(Vector3Int cell, int meta)
        {
            int half = meta >> 3;
            if (half != 1 && half != 2)
                return false;
            ushort there = VbWorld.Get(Partner(cell, meta));
            return VbWorld.Block(there) == VbData.Crate && (VbWorld.Meta(there) & 27) == (meta & 3 | 3 - half << 3);
        }

        internal static ushort AimChest(VbSpot spot)
        {
            for (int half = 2; half > 0; half--)
                if (VbWorld.Get(Partner(spot.cell, spot.turn | half << 3)) is ushort there && VbWorld.Block(there) == VbData.Crate && (VbWorld.Meta(there) & 27) == spot.turn)
                    return VbWorld.Value(VbData.Crate, spot.turn | half << 3);
            return VbWorld.Value(VbData.Crate, spot.turn);
        }

        internal static void JoinChest(Vector3Int cell, ushort value)
        {
            int meta = VbWorld.Meta(value), half = meta >> 3;
            if (half != 1 && half != 2)
                return;
            Vector3Int other = Partner(cell, meta);
            ushort there = VbWorld.Get(other);
            if (VbWorld.Block(there) == VbData.Crate && (VbWorld.Meta(there) & 27) == (meta & 3))
                VbWorld.Set(other, VbWorld.Value(VbData.Crate, VbWorld.Meta(there) | 3 - half << 3));
        }

        internal static void Settle(Vector3Int cell)
        {
            ushort value = VbWorld.Get(cell);
            byte block = VbWorld.Block(value);
            int meta = VbWorld.Meta(value);
            if (block == VbData.Crate && meta >> 3 != 0 && !Joined(cell, meta))
                VbWorld.Set(cell, VbWorld.Value(block, meta & 7));
            if ((meta & (block == VbData.Barrel ? 8 : 4)) != 0 && !VbWorld.Waits(cell))
                VbWorld.Later(cell, 50);
        }

        /// <summary>Someone looks into it, or stops. Their game says it again every few seconds. Side 0 is looking and 1 is not.</summary>
        internal static bool Peek(VbTouch touch)
        {
            if (touch.held != 0 || touch.side > 1)
                return false;
            Vector3Int cell = First(touch.cell, out _);
            if (touch.side == 0)
                lookers[(cell, touch.actor)] = VbWorld.Now + 50;
            else
                lookers.Remove((cell, touch.actor));
            Recount(cell);
            return true;
        }

        internal static void Recount(Vector3Int cell)
        {
            Vector3Int first = First(cell, out Vector3Int? second);
            foreach ((Vector3Int, int) old in lookers.Where(pair => pair.Value <= VbWorld.Now || pair.Value > VbWorld.Now + 50).Select(pair => pair.Key).ToArray())
                lookers.Remove(old);
            bool open = lookers.Keys.Any(looker => looker.cell == first || looker.cell == second);
            Lid(first, open);
            if (second.HasValue)
                Lid(second.Value, open);
            if (open)
                VbWorld.Later(first, 10);
        }

        private static void Lid(Vector3Int cell, bool open)
        {
            ushort value = VbWorld.Get(cell);
            int bit = VbWorld.Block(value) == VbData.Barrel ? 8 : 4;
            VbWorld.Set(cell, VbWorld.Value(VbWorld.Block(value), VbWorld.Meta(value) & ~bit | (open ? bit : 0)));
        }
        #endregion
    }
}
