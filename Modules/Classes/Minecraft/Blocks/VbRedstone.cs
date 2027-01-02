/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbRedstone.cs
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


using iiMenu.Modules.Classes.Gore;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    public static partial class VbData
    {
        public const byte RedstoneWire = 65, RedstoneTorch = 66, Repeater = 67, Comparator = 68, RedstoneBlock = 69, Lever = 70, StoneButton = 71, OakButton = 72, StonePlate = 73, OakPlate = 74, LightPlate = 75, HeavyPlate = 76, TripwireHook = 77, Tripwire = 78, Target = 79, DaylightDetector = 80, Observer = 81,
            RedstoneLamp = 82, Piston = 83, StickyPiston = 84, PistonHead = 85, SlimeBlock = 86, HoneyBlock = 87, Dispenser = 88, Dropper = 89, Hopper = 90, IronDoor = 91, OakTrapdoor = 92, IronTrapdoor = 93, FenceGate = 94, NoteBlock = 95, Bell = 96;
        public const ushort String = 450, Slimeball = 451;
        private const string RedstoneTab = "Redstone Blocks";

        static partial void AddRedstone()
        {
            void Find(ushort id, string name, int tile, string tab = null)
            {
                VbItem item = Thing(id, name);
                item.tile = tile;
                item.tab = tab;
            }
            Find(String, "String", VbRedstone.StringItem, RedstoneTab);
            Find(Slimeball, "Slimeball", VbRedstone.SlimeballItem);

            // Hardness is Minecraft's times 1.5, which makes it the seconds by hand
            VbBlock Part(byte id, string name, float hardness, VbTool tool, int metas, VbShape shape = VbShape.Model, int icon = 0, bool passes = false)
            {
                VbBlock block = Block(id, name, Math.Max(0.1f, hardness * 1.5f), tool, shape);
                block.metas = metas;
                block.passes = passes;
                Items[id].tile = icon;
                Items[id].tab = RedstoneTab;
                return block;
            }
            Part(RedstoneWire, "Redstone Wire", 0f, VbTool.None, 32, icon: VbRedstone.DustDot15, passes: true).drop = RedstoneDust;
            Items[RedstoneDust].places = RedstoneWire;
            Items[RedstoneDust].tab = RedstoneTab;
            Part(RedstoneTorch, "Redstone Torch", 0f, VbTool.None, 16, icon: VbRedstone.TorchOn, passes: true).shine = meta => (meta & 8) == 0 ? 7 : 0;
            Part(Repeater, "Redstone Repeater", 0f, VbTool.None, 64, icon: VbRedstone.RepeaterItem, passes: true);
            Part(Comparator, "Redstone Comparator", 0f, VbTool.None, 128, icon: VbRedstone.ComparatorItem, passes: true);
            Hard(Part(RedstoneBlock, "Block of Redstone", 5f, VbTool.Pick, 1, VbShape.Cube), 0).face = (_, __) => VbRedstone.RedstoneCube;
            Part(Lever, "Lever", 0.5f, VbTool.None, 32, icon: VbRedstone.LeverStick, passes: true);
            Part(StoneButton, "Stone Button", 0.5f, VbTool.Pick, 32, passes: true);
            Part(OakButton, "Oak Button", 0.5f, VbTool.Axe, 32, passes: true);
            Hard(Part(StonePlate, "Stone Pressure Plate", 0.5f, VbTool.Pick, 2, passes: true), 0);
            Part(OakPlate, "Oak Pressure Plate", 0.5f, VbTool.Axe, 2, passes: true);
            Hard(Part(LightPlate, "Light Weighted Pressure Plate", 0.5f, VbTool.Pick, 16, passes: true), 0);
            Hard(Part(HeavyPlate, "Heavy Weighted Pressure Plate", 0.5f, VbTool.Pick, 16, passes: true), 0);
            Part(TripwireHook, "Tripwire Hook", 0f, VbTool.None, 16, icon: VbRedstone.HookRing, passes: true);
            Part(Tripwire, "Tripwire", 0f, VbTool.None, 4, icon: VbRedstone.WireString, passes: true).drop = String;
            Items[String].places = Tripwire;
            Part(Target, "Target", 0.5f, VbTool.Blade, 16, VbShape.Cube).face = (_, side) => side == 2 || side == 3 ? VbRedstone.TargetTop : VbRedstone.TargetSide;
            Part(DaylightDetector, "Daylight Detector", 0.2f, VbTool.Axe, 32).high = 0.375f;
            Hard(Part(Observer, "Observer", 3f, VbTool.Pick, 16), 0);
            VbBlock lamp = Part(RedstoneLamp, "Redstone Lamp", 0.3f, VbTool.None, 2, VbShape.Cube);
            lamp.face = (meta, _) => meta == 1 ? VbRedstone.LampOn : VbRedstone.LampOff;
            lamp.shine = meta => meta == 1 ? 15 : 0;
            Part(Piston, "Piston", 1.5f, VbTool.Pick, 16);
            Part(StickyPiston, "Sticky Piston", 1.5f, VbTool.Pick, 16);
            Part(PistonHead, "Piston Head", 1.5f, VbTool.Pick, 16).drop = 0;
            Part(SlimeBlock, "Slime Block", 0f, VbTool.None, 1).sound = "soft";
            Part(HoneyBlock, "Honey Block", 0f, VbTool.None, 1).sound = "soft";
            Blocks[HoneyBlock].high = 0.9375f;
            VbBlock Box(byte id, string name, int slots, int front, int up)
            {
                VbBlock block = Hard(Part(id, name, 3.5f, VbTool.Pick, 16, VbShape.Cube), 0);
                block.slots = (byte)slots;
                block.face = (meta, side) => side == (meta & 7) ? side == 2 || side == 3 ? up : front : side == 2 || side == 3 || (meta & 6) == 2 ? VbTiles.KilnTop : VbTiles.KilnSide;
                return block;
            }
            Box(Dispenser, "Dispenser", 9, VbRedstone.DispenserFront, VbRedstone.DispenserFrontUp);
            Box(Dropper, "Dropper", 9, VbRedstone.DropperFront, VbRedstone.DropperFrontUp);
            Hard(Part(Hopper, "Hopper", 3f, VbTool.Pick, 16, icon: VbRedstone.HopperItem), 0).slots = 5;
            VbBlock door = Hard(Part(IronDoor, "Iron Door", 5f, VbTool.Pick, 32, VbShape.Door, VbRedstone.IronDoorItem), 0);
            door.face = (meta, _) => (meta & 8) != 0 ? VbRedstone.IronDoorTop : VbRedstone.IronDoorBottom;
            door.pair = Blocks[Door].pair;
            Burns(Part(OakTrapdoor, "Oak Trapdoor", 3f, VbTool.Axe, 32));
            Hard(Part(IronTrapdoor, "Iron Trapdoor", 5f, VbTool.Pick, 32), 0);
            Burns(Part(FenceGate, "Oak Fence Gate", 2f, VbTool.Axe, 16));
            Burns(Part(NoteBlock, "Note Block", 0.8f, VbTool.Axe, 128, VbShape.Cube));
            Blocks[NoteBlock].face = (_, __) => VbRedstone.NoteCube;
            Hard(Part(Bell, "Bell", 5f, VbTool.Pick, 64, icon: VbRedstone.BellItem), 0);
            foreach (byte id in new[] { RedstoneWire, Tripwire, PistonHead })
                Items[id].tab = "";
            Items[OakButton].fuel = 5f;
            foreach (byte id in new[] { OakPlate, OakTrapdoor, FenceGate, NoteBlock, DaylightDetector })
                Items[id].fuel = Items[Planks].fuel;
            Blocks[BlastKeg].near = cell =>
            {
                if (VbRedstone.Powered(cell))
                    VbWorld.Ignite(cell, 4f);
            };

            Make(RedstoneTorch, 1, false, (RedstoneDust, 1), (Stick, 1));
            Make(Repeater, 1, true, (RedstoneTorch, 2), (RedstoneDust, 1), (Shale, 3));
            Make(Comparator, 1, true, (RedstoneTorch, 3), (Quartz, 1), (Shale, 3));
            Make(RedstoneBlock, 1, true, (RedstoneDust, 9));
            Make(RedstoneDust, 9, false, (RedstoneBlock, 1));
            Make(Lever, 1, false, (Stick, 1), (Rubble, 1));
            Make(StoneButton, 1, false, (Shale, 1));
            Make(OakButton, 1, false, (Planks, 1));
            Make(StonePlate, 1, false, (Shale, 2));
            Make(OakPlate, 1, false, (Planks, 2));
            Make(LightPlate, 1, false, (GoldIngot, 2));
            Make(HeavyPlate, 1, false, (IronBar, 2));
            Make(TripwireHook, 2, true, (IronBar, 1), (Stick, 1), (Planks, 1));
            Make(Target, 1, true, (RedstoneDust, 4), (Thatch, 1));
            Make(Observer, 1, true, (Rubble, 6), (RedstoneDust, 2), (Quartz, 1));
            Make(RedstoneLamp, 1, true, (RedstoneDust, 4), (Glowcap, 1));
            Make(Piston, 1, true, (Planks, 3), (Rubble, 4), (IronBar, 1), (RedstoneDust, 1));
            Make(StickyPiston, 1, false, (Slimeball, 1), (Piston, 1));
            Make(SlimeBlock, 1, true, (Slimeball, 9));
            Make(Slimeball, 9, false, (SlimeBlock, 1));
            Make(Dispenser, 1, true, (Rubble, 7), (Slinger, 1), (RedstoneDust, 1));
            Make(Dropper, 1, true, (Rubble, 7), (RedstoneDust, 1));
            Make(Hopper, 1, true, (IronBar, 5), (Crate, 1));
            Make(IronDoor, 3, true, (IronBar, 6));
            Make(OakTrapdoor, 2, true, (Planks, 6));
            Make(IronTrapdoor, 1, false, (IronBar, 4));
            Make(FenceGate, 1, true, (Stick, 4), (Planks, 2));
            Make(NoteBlock, 1, true, (Planks, 8), (RedstoneDust, 1));
            VbRedstone.Add();
        }
    }

    public static partial class VbRedstone
    {
        internal const int DustDot0 = VbTiles.Redstone + 0, DustDot1 = VbTiles.Redstone + 1, DustDot2 = VbTiles.Redstone + 2, DustDot3 = VbTiles.Redstone + 3, DustDot4 = VbTiles.Redstone + 4, DustDot5 = VbTiles.Redstone + 5, DustDot6 = VbTiles.Redstone + 6, DustDot7 = VbTiles.Redstone + 7,
            DustDot8 = VbTiles.Redstone + 8, DustDot9 = VbTiles.Redstone + 9, DustDot10 = VbTiles.Redstone + 10, DustDot11 = VbTiles.Redstone + 11, DustDot12 = VbTiles.Redstone + 12, DustDot13 = VbTiles.Redstone + 13, DustDot14 = VbTiles.Redstone + 14, DustDot15 = VbTiles.Redstone + 15,
            DustLine0 = VbTiles.Redstone + 16, DustLine1 = VbTiles.Redstone + 17, DustLine2 = VbTiles.Redstone + 18, DustLine3 = VbTiles.Redstone + 19, DustLine4 = VbTiles.Redstone + 20, DustLine5 = VbTiles.Redstone + 21, DustLine6 = VbTiles.Redstone + 22, DustLine7 = VbTiles.Redstone + 23,
            DustLine8 = VbTiles.Redstone + 24, DustLine9 = VbTiles.Redstone + 25, DustLine10 = VbTiles.Redstone + 26, DustLine11 = VbTiles.Redstone + 27, DustLine12 = VbTiles.Redstone + 28, DustLine13 = VbTiles.Redstone + 29, DustLine14 = VbTiles.Redstone + 30, DustLine15 = VbTiles.Redstone + 31,
            TorchOn = VbTiles.Redstone + 32, TorchOff = VbTiles.Redstone + 33, RepeaterTop = VbTiles.Redstone + 34, RepeaterTopOn = VbTiles.Redstone + 35, ComparatorTop = VbTiles.Redstone + 36, ComparatorTopOn = VbTiles.Redstone + 37, SmoothStone = VbTiles.Redstone + 38, LockBar = VbTiles.Redstone + 39,
            RedstoneCube = VbTiles.Redstone + 40, LeverStick = VbTiles.Redstone + 41, LightPlateTop = VbTiles.Redstone + 42, HeavyPlateTop = VbTiles.Redstone + 43, HookRing = VbTiles.Redstone + 44, WireString = VbTiles.Redstone + 45, TargetTop = VbTiles.Redstone + 46, TargetSide = VbTiles.Redstone + 47,
            DaylightTop = VbTiles.Redstone + 48, DaylightTopInverted = VbTiles.Redstone + 49, DaylightSide = VbTiles.Redstone + 50, ObserverFront = VbTiles.Redstone + 51, ObserverBack = VbTiles.Redstone + 52, ObserverBackOn = VbTiles.Redstone + 53, ObserverSide = VbTiles.Redstone + 54, ObserverTop = VbTiles.Redstone + 55,
            LampOff = VbTiles.Redstone + 56, LampOn = VbTiles.Redstone + 57, PistonFace = VbTiles.Redstone + 58, PistonFaceSticky = VbTiles.Redstone + 59, PistonSide = VbTiles.Redstone + 60, PistonBottom = VbTiles.Redstone + 61, PistonInner = VbTiles.Redstone + 62, PistonArm = VbTiles.Redstone + 63,
            SlimeCube = VbTiles.Redstone + 64, HoneyTop = VbTiles.Redstone + 65, HoneyBottom = VbTiles.Redstone + 66, HoneySide = VbTiles.Redstone + 67, DispenserFront = VbTiles.Redstone + 68, DispenserFrontUp = VbTiles.Redstone + 69, DropperFront = VbTiles.Redstone + 70, DropperFrontUp = VbTiles.Redstone + 71,
            HopperOutside = VbTiles.Redstone + 72, HopperTop = VbTiles.Redstone + 73, HopperInside = VbTiles.Redstone + 74, IronDoorTop = VbTiles.Redstone + 75, IronDoorBottom = VbTiles.Redstone + 76, OakTrapdoorTile = VbTiles.Redstone + 77, IronTrapdoorTile = VbTiles.Redstone + 78, NoteCube = VbTiles.Redstone + 79,
            BellBody = VbTiles.Redstone + 80, BellTop = VbTiles.Redstone + 81, BellBottom = VbTiles.Redstone + 82, BellBar = VbTiles.Redstone + 83,
            RepeaterItem = VbTiles.Redstone + 84, ComparatorItem = VbTiles.Redstone + 85, StringItem = VbTiles.Redstone + 86, SlimeballItem = VbTiles.Redstone + 87, HopperItem = VbTiles.Redstone + 88, IronDoorItem = VbTiles.Redstone + 89, BellItem = VbTiles.Redstone + 90;

        internal static void Add()
        {
            VbBlock Of(byte id) => VbData.Blocks[id];
            void Uses(byte id, string hint, Func<Vector3Int, bool> use)
            {
                Of(id).ask = (_, __) => VbAsk.Yes;
                Of(id).hint = (_, __) => hint;
                Of(id).use = touch => use(touch.cell);
            }
            Conducts[VbData.SlimeBlock] = true;
            Conducts[VbData.RedstoneBlock] = Conducts[VbData.BlastKeg] = Conducts[VbData.Glowcap] = false;

            VbBlock dust = Of(VbData.RedstoneWire);
            dust.stays = (cell, _) => Holds(cell, 3) || IdAt(cell + Vector3Int.down) == VbData.Hopper;
            dust.near = DustNear;
            dust.placed = (cell, _) => Corners(cell);
            dust.gone = (cell, value) =>
            {
                pointed.Remove(cell);
                Corners(cell);
                Spread(cell);
            };
            dust.ask = (_, held) => held == null ? VbAsk.Yes : VbAsk.No;
            dust.use = touch =>
            {
                origin = touch.cell;
                return touch.held == 0 && Shape(16, around) == 0 && VbWorld.Set(touch.cell, (ushort)(VbWorld.Get(touch.cell) ^ 16 << 8));
            };
            Weak[VbData.RedstoneWire] = Strong[VbData.RedstoneWire] = DustPower;

            VbBlock torch = Of(VbData.RedstoneTorch);
            torch.aim = spot =>
            {
                int side = Against(spot, true);
                if (side < 0 || side == 2)
                    side = Sturdy(spot.cell + Vector3Int.down, 2, true) ? 3 : -1;
                return side < 0 || side != 3 && !Sturdy(spot.cell + VbWorld.Sides[side], side ^ 1) ? (ushort)0 : VbWorld.Value(VbData.RedstoneTorch, side == 3 ? 0 : turnOf[side] + 1);
            };
            torch.stays = (cell, value) => (value >> 8 & 7) < 5 && Holds(cell, TorchSide(value >> 8), TorchSide(value >> 8) == 3);
            torch.near = TorchNear;
            torch.later = (cell, _) => TorchLater(cell);
            torch.placed = (cell, value) => Glow(cell, value >> 8);
            torch.gone = (cell, _) =>
            {
                foreach (Vector3Int side in VbWorld.Sides)
                    VbWorld.Tell(cell + side);
            };
            Weak[VbData.RedstoneTorch] = (_, meta, side) => (meta & 8) == 0 && side != TorchSide(meta) ? 15 : 0;
            Strong[VbData.RedstoneTorch] = (_, meta, side) => (meta & 8) == 0 && side == 2 ? 15 : 0;

            VbBlock repeater = Of(VbData.Repeater), comparator = Of(VbData.Comparator);
            repeater.aim = spot => VbWorld.Value(VbData.Repeater, spot.turn);
            repeater.near = RepeaterNear;
            repeater.later = (cell, _) => RepeaterLater(cell);
            Uses(VbData.Repeater, "Delay", cell =>
            {
                int meta = VbWorld.Meta(VbWorld.Get(cell));
                return VbWorld.Set(cell, VbWorld.Value(VbData.Repeater, meta & ~12 | (meta + 4 & 12)));
            });
            Weak[VbData.Repeater] = Strong[VbData.Repeater] = (_, meta, side) => (meta & 16) != 0 && side == spin[meta & 3] ? 15 : 0;
            comparator.aim = spot => VbWorld.Value(VbData.Comparator, spot.turn);
            comparator.near = ComparatorNear;
            comparator.later = (cell, _) => ComparatorLater(cell);
            Uses(VbData.Comparator, "Mode", cell => VbWorld.Set(cell, (ushort)(VbWorld.Get(cell) ^ 4 << 8)));
            Weak[VbData.Comparator] = Strong[VbData.Comparator] = (_, meta, side) => side == spin[meta & 3] ? meta >> 3 : 0;
            foreach (VbBlock block in new[] { repeater, comparator })
            {
                block.stays = (cell, _) => Holds(cell, 3);
                block.gone = (cell, value) => VbWorld.Tell(cell + VbWorld.Sides[spin[value >> 8 & 3]]);
            }
            Joins[VbData.Repeater] = (meta, side) => side == spin[meta & 3] || side == (spin[meta & 3] ^ 1);

            Weak[VbData.RedstoneBlock] = (_, __, ___) => 15;
            foreach (byte id in new[] { VbData.Lever, VbData.StoneButton, VbData.OakButton })
            {
                VbBlock block = Of(id);
                int tenths = id == VbData.StoneButton ? 10 : 15;
                block.aim = spot => HandleAim(id, spot);
                block.stays = (cell, value) => (value >> 8 & 12) < 12 && Holds(cell, HandleSide(value >> 8));
                block.gone = (cell, value) => VbWorld.Tell(cell + VbWorld.Sides[HandleSide(value >> 8)]);
                Weak[id] = (_, meta, __) => (meta & 16) != 0 ? 15 : 0;
                Strong[id] = (_, meta, side) => (meta & 16) != 0 && side == HandleSide(meta) ? 15 : 0;
                if (id == VbData.Lever)
                {
                    Uses(id, "Switch", Toggle);
                    continue;
                }
                Uses(id, "Press", cell => Press(cell, tenths));
                block.near = cell => HandleNear(cell, tenths);
                block.later = (cell, _) => HandleBack(cell);
            }

            for (byte id = VbData.StonePlate; id <= VbData.HeavyPlate; id++)
            {
                VbBlock block = Of(id);
                bool weighs = id >= VbData.LightPlate;
                block.stays = (cell, _) => Holds(cell, 3, true);
                block.near = StepNear;
                block.later = (cell, _) => Feel(cell);
                block.gone = (cell, _) => VbWorld.Tell(cell + Vector3Int.down);
                Weak[id] = (_, meta, __) => weighs ? meta : meta * 15;
                Strong[id] = (_, meta, side) => side != 3 ? 0 : weighs ? meta : meta * 15;
            }
            VbBlock hook = Of(VbData.TripwireHook), wire = Of(VbData.Tripwire);
            hook.aim = spot =>
            {
                int side = Against(spot);
                return side < 0 || side == 2 || side == 3 ? (ushort)0 : VbWorld.Value(VbData.TripwireHook, turnOf[side]);
            };
            hook.stays = (cell, value) => Holds(cell, spin[value >> 8 & 3]);
            hook.near = HookNear;
            hook.later = (cell, _) => Hook(cell, false);
            hook.gone = HookGone;
            Weak[VbData.TripwireHook] = (_, meta, __) => (meta & 8) != 0 ? 15 : 0;
            Strong[VbData.TripwireHook] = (_, meta, side) => (meta & 8) != 0 && side == spin[meta & 3] ? 15 : 0;
            wire.near = StepNear;
            wire.later = (cell, _) => Feel(cell);
            wire.gone = WireGone;
            wire.loot = (cell, _, held) =>
            {
                if (held?.name == "Shears")
                    sheared = cell;
                return new[] { new VbStack(VbData.String) };
            };

            Weak[VbData.Target] = (_, meta, __) => meta;
            // The arrows of players tell how well they hit in side
            Of(VbData.Target).use = touch => touch.held == VbData.Thorn && Light(touch.cell, touch.side, 10);
            Of(VbData.Target).near = cell =>
            {
                if (VbWorld.Get(cell) >> 8 != 0)
                    VbWorld.Later(cell, 10);
            };
            Of(VbData.Target).later = (cell, _) => VbWorld.Set(cell, VbData.Target);
            Of(VbData.DaylightDetector).near = cell => VbWorld.Later(cell, 10);
            Of(VbData.DaylightDetector).later = (cell, _) => DaylightLater(cell);
            Uses(VbData.DaylightDetector, "Invert", cell =>
            {
                VbWorld.Set(cell, (ushort)(VbWorld.Get(cell) ^ 16 << 8));
                DaylightLater(cell);
                return true;
            });
            Weak[VbData.DaylightDetector] = (_, meta, __) => meta & 15;
            Of(VbData.Observer).aim = spot => VbWorld.Value(VbData.Observer, Looks(spot));
            Of(VbData.Observer).near = ObserverNear;
            Of(VbData.Observer).later = (cell, _) => ObserverLater(cell);
            Of(VbData.Observer).gone = (cell, value) => VbWorld.Tell(cell + VbWorld.Sides[(value >> 8 & 7) % 6 ^ 1]);
            Weak[VbData.Observer] = Strong[VbData.Observer] = (_, meta, side) => (meta & 8) != 0 && side == (meta & 7 ^ 1) ? 15 : 0;
            Joins[VbData.Observer] = (meta, side) => side == (meta & 7 ^ 1);
            foreach (byte id in new[] { VbData.Comparator, VbData.RedstoneTorch, VbData.RedstoneBlock, VbData.Lever, VbData.StoneButton, VbData.OakButton, VbData.StonePlate, VbData.OakPlate, VbData.LightPlate, VbData.HeavyPlate, VbData.TripwireHook, VbData.Target, VbData.DaylightDetector })
                Joins[id] = (_, __) => true;
            Pushes[VbData.DaylightDetector] = Pushes[VbData.PistonHead] = Pushes[VbData.Jukebox] = Pushes[VbData.Obsidian] = Pushes[VbData.EnchantingTable] = VbPush.Stays;

            Of(VbData.RedstoneLamp).near = LampNear;
            Of(VbData.RedstoneLamp).later = (cell, _) => LampLater(cell);
            foreach (byte id in new[] { VbData.Piston, VbData.StickyPiston })
            {
                Of(id).aim = spot => VbWorld.Value(id, Looks(spot) ^ 1);
                Of(id).near = PistonNear;
                Of(id).later = (cell, _) => PistonLater(cell);
            }
            VbBlock head = Of(VbData.PistonHead);
            head.aim = _ => 0;
            head.stays = (cell, value) =>
            {
                ushort body = VbWorld.Get(cell - VbWorld.Sides[(value >> 8 & 7) % 6]);
                return (byte)body == ((value >> 8 & 8) != 0 ? VbData.StickyPiston : VbData.Piston) && body >> 8 == (value >> 8 & 7 | 8);
            };
            head.loot = (_, __, ___) => Array.Empty<VbStack>();
            head.gone = (cell, value) =>
            {
                Vector3Int body = cell - VbWorld.Sides[(value >> 8 & 7) % 6];
                if ((IdAt(body) == VbData.Piston || IdAt(body) == VbData.StickyPiston) && VbWorld.Get(body) >> 8 == (value >> 8 & 7 | 8))
                    VbWorld.Break(body, !VbWorld.Creative);
            };

            foreach (byte id in new[] { VbData.Dispenser, VbData.Dropper })
            {
                Of(id).aim = spot => VbWorld.Value(id, Looks(spot) ^ 1);
                Of(id).near = DispenserNear;
                Of(id).later = (cell, _) => DispenserLater(cell);
            }
            AddDispenses();
            Of(VbData.Hopper).aim = spot =>
            {
                int side = spot.against != spot.cell ? spot.side ^ 1 : Against(spot);
                return VbWorld.Value(VbData.Hopper, side < 0 || side == 2 ? 3 : side);
            };
            Of(VbData.Hopper).near = HopperNear;
            Of(VbData.Hopper).later = (cell, _) => HopperLater(cell);
            Enters[VbData.Kiln] = (side, slot, item) => side == 2 ? slot == 0 : slot == 1 && item.fuel > 0f;
            Leaves[VbData.Kiln] = (slot, item) => slot == 2 || slot == 1 && item.id == VbData.Bucket;

            Of(VbData.Door).near = Of(VbData.IronDoor).near = cell => DoorNear(cell, 16);
            Of(VbData.IronDoor).stays = (cell, value) => (value >> 8 & 8) != 0 || Holds(cell, 3);
            Of(VbData.IronDoor).aim = spot => VbWorld.Value(VbData.IronDoor, spot.turn);
            foreach (byte id in new[] { VbData.OakTrapdoor, VbData.IronTrapdoor })
            {
                Of(id).aim = spot =>
                {
                    int side = spot.against != spot.cell ? spot.side ^ 1 : Against(spot);
                    bool wall = side >= 0 && side != 2 && side != 3;
                    bool top = wall ? Mathf.Repeat(spot.point.y / VbWorld.Cell, 1f) > 0.5f : side == 2;
                    return VbWorld.Value(id, (wall ? turnOf[side] : spot.turn) | (top ? 8 : 0));
                };
                Of(id).near = cell => DoorNear(cell, 16);
                Of(id).open = meta => (meta & 4) != 0;
            }
            Of(VbData.FenceGate).aim = spot => VbWorld.Value(VbData.FenceGate, spot.turn);
            Of(VbData.FenceGate).near = cell => DoorNear(cell, 8);
            Of(VbData.FenceGate).open = meta => (meta & 4) != 0;
            Uses(VbData.OakTrapdoor, "Open", cell => VbWorld.Set(cell, (ushort)(VbWorld.Get(cell) ^ 4 << 8)));
            Uses(VbData.FenceGate, "Open", null);
            // It opens away from who opens it
            Of(VbData.FenceGate).use = touch =>
            {
                int meta = VbWorld.Meta(VbWorld.Get(touch.cell)) ^ 4;
                return VbWorld.Set(touch.cell, VbWorld.Value(VbData.FenceGate, (meta & 4) != 0 && touch.side == spin[meta & 3] ? meta ^ 2 : meta));
            };
            Of(VbData.OakTrapdoor).hint = Of(VbData.FenceGate).hint = (meta, _) => (meta & 4) != 0 ? "Close" : "Open";

            Of(VbData.NoteBlock).near = NoteNear;
            Uses(VbData.NoteBlock, "Tune", Tune);
            Of(VbData.Bell).aim = spot =>
            {
                int side = Against(spot, true);
                return side < 0 ? (ushort)0 : VbWorld.Value(VbData.Bell, side == 3 ? spot.turn : side == 2 ? spot.turn | 4 : turnOf[side] | 8);
            };
            Of(VbData.Bell).stays = (cell, value) => (value >> 8 & 12) < 12 && Holds(cell, HandleSide(value >> 8), true);
            Of(VbData.Bell).near = BellNear;
            Uses(VbData.Bell, "Ring", cell => VbWorld.Set(cell, (ushort)(VbWorld.Get(cell) ^ 32 << 8)));
            AddLooks();
            Listen();
        }
    }
}
