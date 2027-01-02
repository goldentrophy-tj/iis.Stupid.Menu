/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbRedstoneLook.cs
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
    /// <summary>The models of the redstone blocks. The numbers are the ones of Minecraft's models, with z turned around.</summary>
    public static partial class VbRedstone
    {
        private static Vector4 Cut(float left, float top, float right, float bottom) => new Vector4(left, top, right, bottom);

        private static VbPart Clear(VbPart part, params Vector4[] uv)
        {
            part.clear = part.soft = true;
            part.uv = uv.Length == 0 ? null : uv.Length == 1 ? Enumerable.Repeat(uv[0], 6).ToArray() : uv;
            return part;
        }

        private static VbPart Tilt(VbPart part, float degrees, float x, float y, float z)
        {
            part.pivot = new Vector3(x, y, z);
            part.turn = VbPart.Euler(degrees, 0f, 0f);
            return part;
        }

        private static VbPart[] Join(params VbPart[][] lists) => lists.SelectMany(list => list).ToArray();

        /// <summary>A block that looks up, turned to each side.</summary>
        private static VbPart[][] FromUp(params VbPart[] up) => Enumerable.Range(0, 6).Select(side => side == 2 ? up : VbPart.Turned(up, side == 3 ? VbPart.Euler(180f, 0f, 0f) : VbPart.Euler(90f, 90f * turnOf[side], 0f))).ToArray();

        /// <summary>A thing that stands on the floor, turned to each side that it can hold on to, by turn and then floor, ceiling, wall.</summary>
        private static VbPart[][] Handles(VbPart[] floor) =>
            VbPart.Turns(floor).Concat(VbPart.Turns(VbPart.Turned(floor, VbPart.Euler(0f, 0f, 180f)))).Concat(VbPart.Turns(VbPart.Turned(floor, VbPart.Euler(-90f, 0f, 0f) * VbPart.Euler(0f, 180f, 0f)))).ToArray();

        private static void AddLooks()
        {
            void Look(byte id, Func<int, VbNear, VbPart[]> look, int tile, bool points = true)
            {
                VbBlock block = VbData.Blocks[id];
                block.look = look;
                block.face = (_, __) => tile;
                if (points)
                    block.reach = ReachOf(look);
            }

            DustLooks();
            const int stone = VbTiles.Shale, planks = VbTiles.Planks;

            VbPart Torch(float x, float z, bool lit, float top = 7f) => Clear(new VbPart(x, 2f, z, x + 2f, top, z + 2f, lit ? TorchOn : TorchOff), Cut(7f, 6f, 9f, 6f + top - 2f), Cut(7f, 6f, 9f, 6f + top - 2f), Cut(7f, 6f, 9f, 8f), Cut(7f, 13f, 9f, 15f), Cut(7f, 6f, 9f, 6f + top - 2f), Cut(7f, 6f, 9f, 6f + top - 2f));
            VbPart[] Standing(int tile) => new[]
            {
                Clear(new VbPart(7f, 0f, 7f, 9f, 10f, 9f, -1, -1, tile, tile, -1, -1), default, default, Cut(7f, 6f, 9f, 8f), Cut(7f, 13f, 9f, 15f), default, default),
                Clear(new VbPart(7f, 0f, 0f, 9f, 16f, 16f, tile, tile, -1, -1, -1, -1)),
                Clear(new VbPart(0f, 0f, 7f, 16f, 16f, 9f, -1, -1, -1, -1, tile, tile))
            };
            VbPart[] Leaning(int tile) => new[]
            {
                Tilt(Clear(new VbPart(7f, 3.5f, 15f, 9f, 13.5f, 17f, -1, -1, tile, tile, -1, -1), default, default, Cut(7f, 6f, 9f, 8f), Cut(7f, 13f, 9f, 15f), default, default), -22.5f, 8f, 3.5f, 16f),
                Tilt(Clear(new VbPart(7f, 3.5f, 8f, 9f, 19.5f, 24f, tile, tile, -1, -1, -1, -1), Cut(0f, 0f, 16f, 16f)), -22.5f, 8f, 3.5f, 16f),
                Tilt(Clear(new VbPart(0f, 3.5f, 15f, 16f, 19.5f, 17f, -1, -1, -1, -1, tile, tile), Cut(0f, 0f, 16f, 16f)), -22.5f, 8f, 3.5f, 16f)
            };
            VbPart[][] torches = new[] { TorchOn, TorchOff }.SelectMany(tile => new[] { Standing(tile) }.Concat(VbPart.Turns(Leaning(tile)))).ToArray();
            Look(VbData.RedstoneTorch, (meta, _) => torches[Math.Min(meta & 7, 4) + ((meta & 8) != 0 ? 5 : 0)], TorchOn, false);
            VbData.Blocks[VbData.RedstoneTorch].reach = meta => (meta & 7) == 0 ? Box(6f, 0f, 6f, 10f, 10f, 10f) : Turn(Box(5.5f, 3f, 11f, 10.5f, 13f, 16f), (meta & 7) - 1);

            VbPart Slab(int top) => new VbPart(0f, 0f, 0f, 16f, 2f, 16f, SmoothStone, SmoothStone, top, SmoothStone, SmoothStone, SmoothStone);
            VbPart[][][] repeaters = Enumerable.Range(0, 16).Select(state =>
            {
                bool on = (state & 4) != 0;
                float rear = 8f - 2f * (state & 3);
                return VbPart.Turns(Slab(on ? RepeaterTopOn : RepeaterTop), Torch(7f, 12f, on), (state & 8) != 0 ? new VbPart(2f, 2f, rear, 14f, 4f, rear + 2f, LockBar) { uv = new[] { Cut(6f, 7f, 8f, 9f), Cut(6f, 7f, 8f, 9f), Cut(2f, 7f, 14f, 9f), default, Cut(2f, 7f, 14f, 9f), Cut(2f, 7f, 14f, 9f) } } : Torch(7f, rear, on));
            }).ToArray();
            Look(VbData.Repeater, (meta, _) => repeaters[meta >> 2 & 15][meta & 3], SmoothStone);
            VbPart[][][] comparators = Enumerable.Range(0, 4).Select(state => VbPart.Turns(Slab((state & 2) != 0 ? ComparatorTopOn : ComparatorTop), Torch(4f, 3f, (state & 2) != 0), Torch(10f, 3f, (state & 2) != 0), Torch(7f, 12f, (state & 1) != 0, 4f))).ToArray();
            Look(VbData.Comparator, (meta, _) => comparators[meta >> 2 & 1 | (meta >> 3 != 0 ? 2 : 0)][meta & 3], SmoothStone);

            VbPart[] Stick(bool on)
            {
                Vector4 side = Cut(7f, 6f, 9f, 16f);
                VbPart stick = Tilt(Clear(new VbPart(7f, 1f, 7f, 9f, 11f, 9f, LeverStick), side, side, Cut(7f, 6f, 9f, 8f), default, side, side), on ? 45f : -45f, 8f, 1f, 8f);
                return new[] { new VbPart(5f, 0f, 4f, 11f, 3f, 12f, VbTiles.Rubble) { soft = true }, stick };
            }
            VbPart[][] levers = Handles(Stick(false)).Concat(Handles(Stick(true))).ToArray();
            Look(VbData.Lever, (meta, _) => levers[Math.Min(meta & 15, 11) + ((meta & 16) != 0 ? 12 : 0)], VbTiles.Rubble);
            foreach ((byte id, int tile) in new[] { (VbData.StoneButton, stone), (VbData.OakButton, planks) })
            {
                VbPart[][] buttons = new[] { 2f, 1f }.SelectMany(high => Handles(new[] { new VbPart(5f, 0f, 6f, 11f, high, 10f, tile) { soft = true } })).ToArray();
                Look(id, (meta, _) => buttons[Math.Min(meta & 15, 11) + ((meta & 16) != 0 ? 12 : 0)], tile);
            }
            foreach ((byte id, int tile) in new[] { (VbData.StonePlate, stone), (VbData.OakPlate, planks), (VbData.LightPlate, LightPlateTop), (VbData.HeavyPlate, HeavyPlateTop) })
            {
                VbPart[] up = { new VbPart(1f, 0f, 1f, 15f, 1f, 15f, tile) { soft = true } }, down = { new VbPart(1f, 0f, 1f, 15f, 0.5f, 15f, tile) { soft = true } };
                Look(id, (meta, _) => meta == 0 ? up : down, tile);
            }

            // Its picture is see-through, not only full of holes
            VbPart Thread(float from, float to, float y, float top) => new VbPart(from, y, 7.75f, to, y, 8.25f, -1, -1, WireString, WireString, -1, -1) { blend = true, soft = true, uv = Enumerable.Repeat(Cut(0f, top, 16f, top + 2f), 6).ToArray() };
            VbPart[] Hook(bool tied, bool pulled)
            {
                Vector4 wide = Cut(5f, 3f, 11f, 9f), rim = Cut(5f, 3f, 11f, 4f), low = Cut(5f, 8f, 11f, 9f);
                float y = tied && pulled ? 3.4f : pulled || tied ? 4.2f : 3.8f, z = tied || pulled ? 5.7f : 4.5f;
                VbPart ring = Clear(new VbPart(6.2f, y, z, 9.8f, y + 0.8f, z + 3.6f, HookRing), rim, low, wide, wide, rim, low);
                VbPart arm = new VbPart(7.4f, 5.2f, 2f, 8.8f, 6.8f, 6f, planks) { soft = true };
                if (!tied && !pulled)
                {
                    Tilt(ring, 45f, 8f, 6f, 10.8f);
                    Tilt(arm, -45f, 8f, 6f, 2f);
                }
                else if (pulled)
                    Tilt(arm, 22.5f, 8f, 6f, 2f);
                else
                    Tilt(ring, 22.5f, 8f, 4.2f, 9.3f);
                List<VbPart> parts = new List<VbPart> { new VbPart(6f, 1f, 0f, 10f, 9f, 2f, planks) { soft = true }, arm, ring };
                if (tied)
                {
                    float at = pulled ? 0.5f : 1.5f;
                    VbPart line = Thread(8.7f, 16f, at, 6f);
                    // It goes up to the ring from the edge of the cell
                    line.whole = VbPart.Euler(0f, -90f, 0f);
                    line.pivot = new Vector3(16f, 0f, 8f);
                    line.turn = VbPart.Euler(0f, 0f, -22.5f);
                    parts.Add(line);
                }
                return parts.ToArray();
            }
            VbPart[][] hooks = Enumerable.Range(0, 4).SelectMany(state => VbPart.Turns(VbPart.Turned(Hook((state & 1) != 0, (state & 2) != 0), VbPart.Euler(0f, 180f, 0f)))).ToArray();
            Look(VbData.TripwireHook, (meta, _) => hooks[meta & 15], planks, false);
            VbData.Blocks[VbData.TripwireHook].reach = meta => Turn(Box(5f, 0f, 10f, 11f, 10f, 16f), meta & 3);

            VbPart[][] strings = Enumerable.Range(0, 32).Select(key =>
            {
                float top = (key & 16) != 0 ? 2f : 0f;
                VbPart[] half = new[] { 8f, 12f }.Select(x => Thread(x, x + 4f, 1.5f, top)).ToArray();
                int ways = (key & 15) == 0 ? 5 : key & 15;
                return Enumerable.Range(0, 4).Where(turn => (ways >> turn & 1) != 0).SelectMany(turn => VbPart.Turned(half, VbPart.Euler(0f, 90f * turn - 90f, 0f))).ToArray();
            }).ToArray();
            Look(VbData.Tripwire, (meta, near) =>
            {
                int key = (meta & 2) != 0 ? 16 : 0;
                for (int turn = 0; turn < 4; turn++)
                {
                    Vector3Int way = VbWorld.Sides[spin[turn]];
                    ushort next = near(way.x, 0, way.z);
                    if ((byte)next == VbData.Tripwire || (byte)next == VbData.TripwireHook && (next >> 8 & 3) == turn)
                        key |= 1 << turn;
                }
                return strings[key];
            }, WireString, false);
            VbData.Blocks[VbData.Tripwire].reach = meta => (meta & 2) != 0 ? Box(0f, 0f, 0f, 16f, 3f, 16f) : Box(0f, 0f, 0f, 16f, 8f, 16f);

            VbPart[][] daylight = new[] { DaylightTop, DaylightTopInverted }.Select(top => new[] { new VbPart(0f, 0f, 0f, 16f, 6f, 16f, DaylightSide, DaylightSide, top, DaylightSide, DaylightSide, DaylightSide) }).ToArray();
            Look(VbData.DaylightDetector, (meta, _) => daylight[meta >> 4 & 1], DaylightSide);

            VbPart[][] observers = new[] { ObserverBack, ObserverBackOn }.SelectMany(back =>
            {
                VbPart[] cube = { new VbPart(0f, 0f, 0f, 16f, 16f, 16f, ObserverSide, ObserverSide, ObserverTop, ObserverTop, ObserverFront, back) };
                return Enumerable.Range(0, 6).Select(side => VbPart.Turned(cube, side == 2 ? VbPart.Euler(-90f, 0f, 0f) : side == 3 ? VbPart.Euler(90f, 0f, 0f) : VbPart.Euler(0f, 90f * turnOf[side], 0f)));
            }).ToArray();
            Look(VbData.Observer, (meta, _) => observers[(meta & 7) % 6 + ((meta & 8) != 0 ? 6 : 0)], ObserverFront, false);

            VbPart[][] heads = new[] { PistonFace, PistonFaceSticky }.SelectMany(face => FromUp(
                new VbPart(0f, 12f, 0f, 16f, 16f, 16f, PistonSide, PistonSide, face, PistonFace, PistonSide, PistonSide),
                new VbPart(6f, -4f, 6f, 10f, 12f, 10f, PistonArm, PistonArm, -1, -1, PistonArm, PistonArm) { uv = Enumerable.Repeat(Cut(0f, 0f, 4f, 16f), 6).ToArray() })).ToArray();
            Look(VbData.PistonHead, (meta, _) => heads[(meta & 7) % 6 + ((meta & 8) != 0 ? 6 : 0)], PistonSide);
            VbPart[][] bases = FromUp(new VbPart(0f, 0f, 0f, 16f, 12f, 16f, PistonSide, PistonSide, PistonInner, PistonBottom, PistonSide, PistonSide));
            foreach ((byte id, int face) in new[] { (VbData.Piston, PistonFace), (VbData.StickyPiston, PistonFaceSticky) })
            {
                VbPart[][] whole = FromUp(new VbPart(0f, 0f, 0f, 16f, 16f, 16f, PistonSide, PistonSide, face, PistonBottom, PistonSide, PistonSide));
                Look(id, (meta, _) => ((meta & 8) != 0 ? bases : whole)[(meta & 7) % 6], PistonSide);
            }

            VbPart[] slime = { new VbPart(3f, 3f, 3f, 13f, 13f, 13f, SlimeCube) { blend = true, soft = true }, new VbPart(0f, 0f, 0f, 16f, 16f, 16f, SlimeCube) { blend = true } };
            Look(VbData.SlimeBlock, (_, __) => slime, SlimeCube, false);
            VbPart[] honey = { new VbPart(1f, 1f, 1f, 15f, 15f, 15f, HoneySide, HoneySide, HoneyTop, HoneyBottom, HoneySide, HoneySide) { blend = true }, new VbPart(0f, 0f, 0f, 16f, 16f, 16f, HoneyBottom) { blend = true, soft = true } };
            Look(VbData.HoneyBlock, (_, __) => honey, HoneyTop, false);

            const int outside = HopperOutside;
            VbPart[] bowl =
            {
                new VbPart(0f, 10f, 0f, 16f, 11f, 16f, outside, outside, HopperInside, HopperInside, outside, outside),
                new VbPart(0f, 11f, 0f, 2f, 16f, 16f, outside, outside, HopperTop, -1, outside, outside),
                new VbPart(14f, 11f, 0f, 16f, 16f, 16f, outside, outside, HopperTop, -1, outside, outside),
                new VbPart(2f, 11f, 0f, 14f, 16f, 2f, -1, -1, HopperTop, -1, outside, outside),
                new VbPart(2f, 11f, 14f, 14f, 16f, 16f, -1, -1, HopperTop, -1, outside, outside),
                new VbPart(4f, 4f, 4f, 12f, 10f, 12f, outside, outside, -1, HopperInside, outside, outside)
            };
            VbPart[][] aside = VbPart.Turns(Join(bowl, new[] { new VbPart(6f, 4f, 12f, 10f, 8f, 16f, outside, outside, outside, HopperInside, outside, -1) }));
            VbPart[] below = Join(bowl, new[] { new VbPart(6f, 0f, 6f, 10f, 4f, 10f, outside, outside, -1, HopperInside, outside, outside) });
            Look(VbData.Hopper, (meta, _) => (meta & 6) == 2 || (meta & 7) > 5 ? below : aside[turnOf[meta & 7]], outside, false);

            foreach ((byte id, int tile) in new[] { (VbData.OakTrapdoor, OakTrapdoorTile), (VbData.IronTrapdoor, IronTrapdoorTile) })
            {
                Vector4 edge = Cut(0f, 13f, 16f, 16f), all = Cut(0f, 0f, 16f, 16f), end = Cut(13f, 0f, 16f, 16f);
                VbPart[][] shut = VbPart.Turns(new VbPart(0f, 0f, 0f, 16f, 3f, 16f, tile) { clear = true, uv = new[] { edge, edge, all, all, edge, edge } }), above = VbPart.Turns(new VbPart(0f, 13f, 0f, 16f, 16f, 16f, tile) { clear = true, uv = new[] { edge, edge, all, all, edge, edge } }),
                    open = VbPart.Turns(new VbPart(0f, 0f, 13f, 16f, 16f, 16f, tile) { clear = true, uv = new[] { end, end, edge, edge, all, all } });
                Look(id, (meta, _) => ((meta & 4) != 0 ? open : (meta & 8) != 0 ? above : shut)[meta & 3], tile);
            }

            VbPart Wood(float x0, float y0, float z0, float x1, float y1, float z1, bool soft) => new VbPart(x0, y0, z0, x1, y1, z1, planks) { soft = soft };
            VbPart[] posts = { Wood(0f, 5f, 7f, 2f, 16f, 9f, false), Wood(14f, 5f, 7f, 16f, 16f, 9f, false) };
            VbPart[][] gate = VbPart.Turns(Join(posts, new[] { Wood(6f, 6f, 7f, 10f, 15f, 9f, false), Wood(2f, 6f, 7f, 6f, 9f, 9f, false), Wood(2f, 12f, 7f, 6f, 15f, 9f, false), Wood(10f, 6f, 7f, 14f, 9f, 9f, false), Wood(10f, 12f, 7f, 14f, 15f, 9f, false) })),
                wide = VbPart.Turns(Join(posts, new[] { 0f, 14f }.SelectMany(x => new[] { Wood(x, 6f, 13f, x + 2f, 15f, 15f, true), Wood(x, 6f, 9f, x + 2f, 9f, 13f, true), Wood(x, 12f, 9f, x + 2f, 15f, 13f, true) }).ToArray()));
            Look(VbData.FenceGate, (meta, _) => ((meta & 4) != 0 ? wide : gate)[meta & 3], planks);

            Vector4 body = Cut(0f, 0f, 6f, 7f), ring2 = Cut(0f, 8f, 8f, 10f);
            VbPart[] bell =
            {
                new VbPart(5f, 6f, 5f, 11f, 13f, 11f, BellBody, BellBody, BellTop, -1, BellBody, BellBody) { uv = new[] { body, body, Cut(0f, 0f, 6f, 6f), default, body, body } },
                new VbPart(4f, 4f, 4f, 12f, 6f, 12f, BellBody, BellBody, BellTop, BellBottom, BellBody, BellBody) { uv = new[] { ring2, ring2, Cut(8f, 8f, 16f, 16f), Cut(0f, 0f, 8f, 8f), ring2, ring2 } }
            };
            VbPart Post(float x) => new VbPart(x, 0f, 6f, x + 2f, 16f, 10f, stone);
            VbPart[][] bells = VbPart.Turns(Join(bell, new[] { new VbPart(2f, 13f, 7f, 14f, 15f, 9f, BellBar), Post(0f), Post(14f) })).Concat(VbPart.Turns(Join(bell, new[] { new VbPart(7f, 13f, 7f, 9f, 16f, 9f, BellBar) })))
                .Concat(VbPart.Turns(VbPart.Turned(Join(bell, new[] { new VbPart(3f, 13f, 7f, 16f, 15f, 9f, BellBar) }), VbPart.Euler(0f, -90f, 0f)))).ToArray();
            Look(VbData.Bell, (meta, _) => bells[Math.Min(meta & 15, 11)], BellBody);
        }

        private static void DustLooks()
        {
            VbPart[][] lines = new VbPart[16][], climbs = new VbPart[16][];
            VbPart[] dots = new VbPart[16];
            VbPart[][] all = new VbPart[16 * 256][];
            for (int power = 0; power < 16; power++)
            {
                int line = DustLine0 + power, dot = DustDot0 + power;
                lines[power] = VbPart.Turns(Clear(new VbPart(0f, 0.25f, 8f, 16f, 0.25f, 16f, -1, -1, line, line, -1, -1))).Select(turned => turned[0]).ToArray();
                VbPart climb = Clear(new VbPart(0f, 0f, 15.75f, 16f, 16f, 15.75f, -1, -1, -1, -1, line, line));
                climb.even = true;
                climbs[power] = VbPart.Turns(climb).Select(turned => turned[0]).ToArray();
                dots[power] = Clear(new VbPart(0f, 0.25f, 0f, 16f, 0.25f, 16f, -1, -1, dot, dot, -1, -1));
                for (int key = 0; key < 256; key++)
                {
                    List<VbPart> parts = new List<VbPart>();
                    for (int turn = 0; turn < 4; turn++)
                    {
                        if ((key >> turn & 1) != 0)
                            parts.Add(lines[power][turn]);
                        if ((key >> turn & 17) == 17)
                            parts.Add(climbs[power][turn]);
                    }
                    if ((key & 15) != 5 && (key & 15) != 10)
                        parts.Add(dots[power]);
                    all[power << 8 | key] = parts.ToArray();
                }
            }
            VbBlock dust = VbData.Blocks[VbData.RedstoneWire];
            dust.look = (meta, near) =>
            {
                int shape = Shape(meta, near), key = 0;
                for (int turn = 0; turn < 4; turn++)
                    key |= (shape >> spin[turn] & 1) << turn | (shape >> spin[turn] + 8 & 1) << turn + 4;
                return all[(meta & 15) << 8 | key];
            };
            dust.face = (meta, _) => DustDot0 + (meta & 15);
            dust.reach = _ => Box(0f, 0f, 0f, 16f, 1f, 16f);
        }

        private static Bounds Box(float x0, float y0, float z0, float x1, float y1, float z1)
        {
            Bounds box = default;
            box.SetMinMax(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1));
            return box;
        }

        private static Bounds Turn(Bounds box, int turn) => new Bounds(VbPart.Euler(0f, 90f * turn, 0f) * (box.center - Vector3.one * 8f) + Vector3.one * 8f, (turn & 1) == 0 ? box.size : new Vector3(box.size.z, box.size.y, box.size.x));

        /// <summary>What you can point at is the box around all parts.</summary>
        private static Func<int, Bounds> ReachOf(Func<int, VbNear, VbPart[]> look)
        {
            Dictionary<int, Bounds> known = new Dictionary<int, Bounds>();
            return meta =>
            {
                if (known.TryGetValue(meta, out Bounds box))
                    return box;
                Vector3 middle = Vector3.one * 8f, from = Vector3.one * 16f, to = Vector3.zero;
                foreach (VbPart part in look(meta, nothing))
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 corner = new Vector3((i & 1) != 0 ? part.to.x : part.from.x, (i & 2) != 0 ? part.to.y : part.from.y, (i & 4) != 0 ? part.to.z : part.from.z);
                        corner = part.whole * (part.pivot + part.turn * (corner - part.pivot) - middle) + middle;
                        from = Vector3.Min(from, corner);
                        to = Vector3.Max(to, corner);
                    }
                box.SetMinMax(Vector3.Max(from, Vector3.zero), Vector3.Min(to, Vector3.one * 16f));
                return known[meta] = box;
            };
        }
    }
}
