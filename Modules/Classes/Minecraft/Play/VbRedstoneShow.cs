/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Play/VbRedstoneShow.cs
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
using iiMenu.Modules.Classes.Minecraft.Mobs;
using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Play
{
    /// <summary>What redstone needs from the game: where bodies are, the sun, arrows, and what everybody hears.</summary>
    public static class VbRedstoneShow
    {
        // Notes go as far as in Minecraft, 48 blocks
        private const float Hear = 16f * VbWorld.Cell, HearNotes = 48f * VbWorld.Cell;

        public static void Enable()
        {
            VbWorld.Changed += OnChanged;
            VbRedstone.Bodies = Bodies;
            VbRedstone.Sky = cell => (VbMesh.SkyLevel(cell + Vector3Int.up), VbTime.On ? Mathf.Repeat(VbTime.Ticks / VbTime.Day - 0.25f, 1f) : VbMobs.Night ? 0.5f : 0f);
            VbRedstone.MapHere = cell => ToyPlayer.Ready && (VbWorld.Middle(cell) - ToyPlayer.Head).sqrMagnitude < 30f * 30f;
            VbRedstone.Shoot = VbMobs.ShootFrom;
            VbRedstone.Moved = Carry;
            VbHud.AddRedstone();
        }

        public static void Disable()
        {
            VbWorld.Changed -= OnChanged;
            VbRedstone.Bodies = _ => { };
            VbRedstone.Sky = _ => (15, 0f);
            VbRedstone.MapHere = _ => true;
            VbRedstone.Shoot = (_, __) => { };
            VbRedstone.Moved = (_, __) => { };
        }

        #region Bodies
        private static void Bodies(List<(int who, Bounds box)> to)
        {
            if (ToyPlayer.Ready && VbPlayer.Alive)
                Add(to, VbWorld.Me(), ToyPlayer.Head, ToyPlayer.HandTransform(true).position, ToyPlayer.HandTransform(false).position, ToyPlayer.Scale);
            VbNet.Rigs((actor, rig, head, scale) =>
            {
                if (ToyPlayer.RigHand(rig, true, out Vector3 left, out _) && ToyPlayer.RigHand(rig, false, out Vector3 right, out _))
                    Add(to, actor, head, left, right, scale);
            });
            foreach (VbMob mob in VbMobs.All)
                if (mob.Sort.side != VbMobSide.Thing && !mob.Dying)
                    to.Add((-1 - mob.Id, new Bounds(mob.Center, new Vector3(mob.Sort.radius * 2f, mob.Sort.height, mob.Sort.radius * 2f))));
        }

        /// <summary>A gorilla walks on its hands, so they press plates like its body does.</summary>
        private static void Add(List<(int who, Bounds box)> to, int actor, Vector3 head, Vector3 left, Vector3 right, float scale)
        {
            to.Add((actor, new Bounds(head + Vector3.down * (0.2f * scale), new Vector3(0.24f, 0.55f, 0.24f) * scale)));
            to.Add((actor, new Bounds(left, Vector3.one * (0.12f * scale))));
            to.Add((actor, new Bounds(right, Vector3.one * (0.12f * scale))));
        }

        /// <summary>A mob in the way of what a piston moves goes with it.</summary>
        private static void Carry(List<Vector3Int> cells, Vector3Int way)
        {
            foreach (VbMob mob in VbMobs.All)
                foreach (Vector3Int cell in cells)
                    if (new Bounds(VbWorld.Middle(cell + way), Vector3.one * (VbWorld.Cell * 0.98f)).Intersects(new Bounds(mob.Center, new Vector3(mob.Sort.radius * 2f, mob.Sort.height, mob.Sort.radius * 2f))))
                    {
                        if (!VbMobs.Full(VbWorld.CellAt(mob.Center + (Vector3)way * VbWorld.Cell)))
                            mob.Position += (Vector3)way * VbWorld.Cell;
                        break;
                    }
        }
        #endregion

        #region Sounds
        private static void OnChanged(Vector3Int cell, ushort before, ushort now)
        {
            byte id = VbWorld.Block(now);
            if (id != VbWorld.Block(before) || id < VbData.RedstoneWire && id != VbData.Door || id > VbData.Bell)
                return;
            int meta = now >> 8, flipped = (before ^ now) >> 8;
            float away = (VbWorld.Middle(cell) - ToyPlayer.Head).sqrMagnitude;
            if (away > (id == VbData.NoteBlock || id == VbData.Bell ? HearNotes * HearNotes : Hear * Hear))
                return;
            void Play(string name, float volume, float pitch) => VbSounds.Play(name, VbWorld.Middle(cell), volume, pitch);
            bool On(int bit) => (meta & bit) != 0;
            bool Turned(int bit) => (flipped & bit) != 0;
            switch (id)
            {
                case VbData.Lever when Turned(16):
                    Play("click", 0.3f, On(16) ? 0.6f : 0.5f);
                    break;
                case VbData.StoneButton when Turned(16):
                    Play("click", 0.3f, On(16) ? 0.6f : 0.5f);
                    break;
                case VbData.OakButton when Turned(16):
                    Play("click_wood", 0.3f, On(16) ? 0.6f : 0.5f);
                    break;
                case VbData.StonePlate:
                    Play("click", 0.3f, meta != 0 ? 0.6f : 0.5f);
                    break;
                case VbData.OakPlate:
                    Play("click_wood", 0.3f, meta != 0 ? 0.8f : 0.7f);
                    break;
                case VbData.LightPlate:
                case VbData.HeavyPlate:
                    if (before >> 8 == 0 || meta == 0)
                        Play("click", 0.3f, meta != 0 ? 0.9f : 0.75f);
                    break;
                case VbData.TripwireHook when Turned(8):
                    Play("click", 0.4f, On(8) ? 0.6f : 0.5f);
                    break;
                case VbData.TripwireHook when Turned(4):
                    Play("click", 0.4f, On(4) ? 0.7f : 1.2f);
                    break;
                case VbData.Comparator when Turned(4):
                    Play("click", 0.3f, On(4) ? 0.55f : 0.5f);
                    break;
                case VbData.Dispenser when Turned(8) && On(8):
                case VbData.Dropper when Turned(8) && On(8):
                    Play("click", 0.5f, 1f);
                    break;
                case VbData.Piston when Turned(8):
                case VbData.StickyPiston when Turned(8):
                    Play(On(8) ? "piston_out" : "piston_in", 0.5f, UnityEngine.Random.Range(0.6f, 0.85f));
                    break;
                case VbData.IronDoor when Turned(4) && !On(8):
                    Play(On(4) ? "iron_door_open" : "iron_door_close", 0.8f, 0f);
                    break;
                case VbData.IronTrapdoor when Turned(4):
                    Play(On(4) ? "iron_trapdoor_open" : "iron_trapdoor_close", 0.8f, 0f);
                    break;
                case VbData.OakTrapdoor when Turned(4):
                    Play("trapdoor", 0.8f, 0f);
                    break;
                case VbData.FenceGate when Turned(4):
                    Play("gate", 0.8f, 0f);
                    break;
                case VbData.Bell when Turned(32):
                    Play("bell_ring", 1f, 1f);
                    break;
                case VbData.NoteBlock when Turned(64) || Turned(32) && On(32):
                    // Java Edition needs air above it
                    if (VbWorld.Get(cell + Vector3Int.up) == 0 && !VbWorld.MapSolid(cell + Vector3Int.up))
                        Play("note_" + VbRedstone.Instruments[VbRedstone.Instrument(VbWorld.Get(cell + Vector3Int.down))], 1f, Mathf.Pow(2f, ((meta & 31) - 12) / 12f));
                    break;
            }
        }
        #endregion
    }

    public static partial class VbHud
    {
        internal static void AddRedstone()
        {
            void Add(byte block, string title, int slots, int wide, float x, float y)
            {
                Windows[block] = (title, left =>
                {
                    VbWorld.Boxes.TryGetValue(firstBox, out VbBox inside);
                    for (int i = 0; i < slots; i++)
                    {
                        int slot = i;
                        Slot(left + x + i % wide * 18f, Top + y + i / wide * 18f, inside != null && i < inside.slots.Length ? inside.slots[i] : default, one => PressBox(slot, one));
                    }
                });
                VbData.Blocks[block].opens = cell =>
                {
                    OpenBox(cell);
                    return true;
                };
            }
            Add(VbData.Dispenser, "Dispenser", 9, 3, 61f, 16f);
            Add(VbData.Dropper, "Dropper", 9, 3, 61f, 16f);
            Add(VbData.Hopper, "Item Hopper", 5, 5, 43f, 34f);
        }
    }
}
