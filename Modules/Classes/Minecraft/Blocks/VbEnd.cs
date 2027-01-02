/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Blocks/VbEnd.cs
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
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Blocks
{
    public static partial class VbData
    {
        public const byte EndStone = 192, EndStoneBricks = 193, EndPortalFrame = 194, EndPortal = 195, DragonEgg = 196, StoneBricks = 197, MossyStoneBricks = 198, CrackedStoneBricks = 199;
        public const ushort EnderEye = 950, EndCrystal = 951;

        static partial void AddEnd()
        {
            VbBlock Stone(byte id, string name, float hardness, int tile)
            {
                VbBlock block = Hard(Block(id, name, hardness * 1.5f, VbTool.Pick), 0);
                block.face = (_, __) => tile;
                return block;
            }
            Stone(EndStone, "End Stone", 3f, VbEnd.StoneFace);
            Items[EndStone].tab = "Natural Blocks";
            Stone(EndStoneBricks, "End Stone Bricks", 3f, VbEnd.StoneBricksFace);
            Make(EndStoneBricks, 4, false, (EndStone, 4));
            Stone(StoneBricks, "Stone Bricks", 1.5f, VbEnd.BricksFace);
            Make(StoneBricks, 4, false, (Shale, 4));
            Stone(MossyStoneBricks, "Mossy Stone Bricks", 1.5f, VbEnd.MossyFace);
            Stone(CrackedStoneBricks, "Cracked Stone Bricks", 1.5f, VbEnd.CrackedFace);
            Items[StoneBricks].cooked = CrackedStoneBricks;

            VbBlock frame = Block(EndPortalFrame, "End Portal Frame", -1f, VbTool.None, VbShape.Model);
            frame.look = (meta, _) => VbEnd.Frames[meta & 7];
            frame.high = 0.8125f;
            frame.shine = _ => 1;
            frame.sound = "stone";
            frame.aim = spot => VbWorld.Value(EndPortalFrame, spot.turn);
            frame.ask = (meta, held) => held?.id == EnderEye && (meta & 4) == 0 ? VbAsk.Takes : VbAsk.No;
            frame.hint = (meta, held) => held?.id == EnderEye && (meta & 4) == 0 ? "Put in" : null;
            frame.use = VbEnd.PutEye;
            frame.gone = (cell, _) => VbEnd.Shut(cell);
            Items[EndPortalFrame].tab = "Functional Blocks";

            VbBlock portal = Block(EndPortal, "End Portal", -1f, VbTool.None, VbShape.Model);
            portal.metas = VbEnd.Skies.Length;
            portal.look = (meta, _) => VbEnd.Skies[Math.Min(meta, VbEnd.Skies.Length - 1)];
            portal.passes = true;
            portal.light = 15;
            portal.drop = 0;
            portal.stays = VbEnd.Held;
            Items[EndPortal].tab = "";

            VbBlock egg = Block(DragonEgg, "Dragon Egg", 4.5f, VbTool.None, VbShape.Model);
            egg.metas = 1;
            egg.look = (_, __) => VbEnd.Egg;
            egg.light = 1;
            egg.falls = true;
            egg.sound = "stone";
            egg.ask = (_, __) => VbAsk.Yes;
            egg.use = VbEnd.Dodge;

            VbItem eye = Thing(EnderEye, "Eye of Ender");
            eye.tile = VbEnd.EyeIcon;
            eye.tab = "Tools & Utilities";
            Make(EnderEye, 1, false, (EnderPearl, 1), (BlazePowder, 1));
            VbItem crystal = Thing(EndCrystal, "End Crystal");
            crystal.tile = VbEnd.CrystalIcon;
            crystal.tab = "Combat";
            crystal.ask = (cell, map) => !map && VbEnd.Carries(cell) ? VbAsk.Takes : VbAsk.No;
            crystal.use = touch => touch.Paid && VbEnd.Carries(touch.cell) && VbEnd.PlaceCrystal(touch.cell);
            Make(EndCrystal, 1, true, (Glass, 7), (EnderEye, 1), (GhastTear, 1));
        }
    }

    /// <summary>The rules of the end portal, the shape of a stronghold and the ground of the End.</summary>
    public static class VbEnd
    {
        internal const int StoneFace = VbTiles.End + 0, StoneBricksFace = VbTiles.End + 1, FrameTop = VbTiles.End + 2, FrameSide = VbTiles.End + 3, EyeFace = VbTiles.End + 4, EggFace = VbTiles.End + 5,
            BricksFace = VbTiles.End + 7, MossyFace = VbTiles.End + 8, CrackedFace = VbTiles.End + 9, EyeIcon = VbTiles.End + 10, CrystalIcon = VbTiles.End + 11, SkyFace = VbTiles.End + 16;

        internal static readonly VbPart[][] Frames = MakeFrames();
        /// <summary>The stars of a portal go on over three by three cells.</summary>
        internal static readonly VbPart[][] Skies = MakeSkies();
        internal static readonly VbPart[] Egg =
        {
            new VbPart(6f, 15f, 6f, 10f, 16f, 10f, EggFace), new VbPart(5f, 14f, 5f, 11f, 15f, 11f, EggFace), new VbPart(4f, 13f, 4f, 12f, 14f, 12f, EggFace), new VbPart(3f, 11f, 3f, 13f, 13f, 13f, EggFace),
            new VbPart(2f, 8f, 2f, 14f, 11f, 14f, EggFace), new VbPart(1f, 3f, 1f, 15f, 8f, 15f, EggFace), new VbPart(2f, 1f, 2f, 14f, 3f, 14f, EggFace), new VbPart(3f, 0f, 3f, 13f, 1f, 13f, EggFace)
        };
        internal static readonly System.Random Dice = new System.Random();
        /// <summary>Puts a crystal on this block. Set by the part that has the creatures.</summary>
        internal static Func<Vector3Int, bool> PlaceCrystal = _ => false;
        /// <summary>A portal opened with this cell in its middle, on the host.</summary>
        internal static Action<Vector3Int> Opened = _ => { };
        /// <summary>The middle of the stronghold's portal for an eye that is thrown here, null while nobody knows one.</summary>
        internal static Func<Vector3, Vector3?> Hold = _ => null;
        /// <summary>An Enderman was at the first place and is at the second now.</summary>
        internal static Action<Vector3, Vector3> Blinked = (_, __) => { };

        private static VbPart[][] MakeFrames()
        {
            VbPart body = new VbPart(0f, 0f, 0f, 16f, 13f, 16f, FrameSide, FrameSide, FrameTop, StoneFace, FrameSide, FrameSide);
            VbPart[][] plain = VbPart.Turns(body), full = VbPart.Turns(body, new VbPart(4f, 13f, 4f, 12f, 16f, 12f, EyeFace));
            return new[] { plain[0], plain[1], plain[2], plain[3], full[0], full[1], full[2], full[3] };
        }

        private static VbPart[][] MakeSkies()
        {
            VbPart[][] skies = new VbPart[9][];
            for (int i = 0; i < 9; i++)
                skies[i] = new[] { new VbPart(0f, 11.9f, 0f, 16f, 12f, 16f, -1, -1, SkyFace + i, SkyFace + i, -1, -1) { glow = true, soft = true } };
            return skies;
        }

        private static int Mod(int value, int by) => (value % by + by) % by;
        internal static ushort Sky(Vector3Int cell) => VbWorld.Value(VbData.EndPortal, Mod(cell.x, 3) + 3 * Mod(cell.z, 3));
        internal static bool IsSky(Vector3Int cell) => VbWorld.Block(VbWorld.Get(cell)) == VbData.EndPortal;
        internal static bool Carries(Vector3Int cell) => VbWorld.Block(VbWorld.Get(cell)) is byte block && (block == VbData.Obsidian || block == VbData.Bedrock) && VbWorld.Get(cell + Vector3Int.up) == 0 && !VbWorld.MapSolid(cell + Vector3Int.up);

        #region The end portal
        internal static IEnumerable<Vector3Int> Ring(Vector3Int middle)
        {
            for (int turn = 0; turn < 4; turn++)
                for (int i = -1; i <= 1; i++)
                    yield return middle + VbData.Ahead(turn) * 2 + VbData.Ahead(turn + 1 & 3) * i;
        }

        /// <summary>The middle of the portal this frame belongs to, when all 12 are there, with their eyes or without.</summary>
        internal static bool Whole(Vector3Int frame, bool eyes, out Vector3Int middle)
        {
            for (int turn = 0; turn < 4; turn++)
                for (int i = -1; i <= 1; i++)
                {
                    middle = frame - VbData.Ahead(turn) * 2 - VbData.Ahead(turn + 1 & 3) * i;
                    bool whole = true;
                    foreach (Vector3Int cell in Ring(middle))
                        whole = whole && VbWorld.Block(VbWorld.Get(cell)) == VbData.EndPortalFrame && (!eyes || (VbWorld.Meta(VbWorld.Get(cell)) & 4) != 0);
                    if (whole)
                        return true;
                }
            middle = default;
            return false;
        }

        internal static bool PutEye(VbTouch touch)
        {
            ushort value = VbWorld.Get(touch.cell);
            if (touch.held != VbData.EnderEye || !touch.Paid || VbWorld.Block(value) != VbData.EndPortalFrame || (VbWorld.Meta(value) & 4) != 0)
                return false;
            VbWorld.Set(touch.cell, VbWorld.Value(VbData.EndPortalFrame, VbWorld.Meta(value) | 4));
            if (!Whole(touch.cell, true, out Vector3Int middle))
                return true;
            for (int i = 0; i < 9; i++)
            {
                Vector3Int cell = middle + new Vector3Int(i % 3 - 1, 0, i / 3 - 1);
                if (VbWorld.Get(cell) != 0)
                    VbWorld.Break(cell, true);
                VbWorld.Set(cell, Sky(cell));
            }
            Opened(middle);
            return true;
        }

        /// <summary>Without one of its frames a portal closes.</summary>
        internal static void Shut(Vector3Int frame)
        {
            for (int x = -2; x <= 2; x++)
                for (int z = -2; z <= 2; z++)
                    if (IsSky(frame + new Vector3Int(x, 0, z)))
                        VbWorld.Tell(frame + new Vector3Int(x, 0, z));
        }

        /// <summary>Each part of a portal needs another part or something firm at every side.</summary>
        internal static bool Held(Vector3Int cell, ushort _)
        {
            foreach (Vector3Int side in VbWorld.Sides)
                if (side.y == 0 && !IsSky(cell + side) && !VbWorld.Solid(cell + side))
                    return false;
            return true;
        }

        /// <summary>The dragon egg jumps away when it is touched.</summary>
        internal static bool Dodge(VbTouch touch)
        {
            ushort value = VbWorld.Get(touch.cell);
            for (int i = 0; i < 1000; i++)
            {
                Vector3Int to = touch.cell + new Vector3Int(Dice.Next(16) - Dice.Next(16), Dice.Next(8) - Dice.Next(8), Dice.Next(16) - Dice.Next(16));
                if (VbWorld.Get(to) != 0 || VbWorld.MapSolid(to) || !VbWorld.Solid(to + Vector3Int.down))
                    continue;
                if (!VbWorld.Set(to, value))
                    return false;
                VbWorld.Set(touch.cell, 0);
                VbWorld.Tell(touch.cell);
                return true;
            }
            return false;
        }
        #endregion

        #region The eye
        /// <summary>Where an eye that is thrown here flies to. Far away it only goes a part of the way and up, like in Minecraft.</summary>
        internal static Vector3 Aim(Vector3 from, Vector3 to)
        {
            const float far = 12f * VbWorld.Cell;
            Vector3 way = to - from;
            way.y = 0f;
            return way.magnitude > far ? from + way.normalized * far + Vector3.up * (8f * VbWorld.Cell) : to;
        }
        #endregion

        #region The stronghold
        /// <summary>The box a stronghold is in, before it is turned. The middle of its portal is at 0, 1, 0.</summary>
        internal static readonly Vector3Int Low = new Vector3Int(-5, -1, -20), High = new Vector3Int(5, 6, 5);
        // The portal room, the corridor, the store room next to it and the library
        private static readonly int[][] rooms = { new[] { -4, 0, -4, 4, 5, 4 }, new[] { -1, 0, -12, 1, 2, -5 }, new[] { 2, 0, -10, 4, 2, -8 }, new[] { -3, 0, -19, 3, 3, -13 } };

        private static bool InRoom(int x, int y, int z)
        {
            foreach (int[] room in rooms)
                if (x >= room[0] && x <= room[3] && y >= room[1] && y <= room[4] && z >= room[2] && z <= room[5])
                    return true;
            return false;
        }

        /// <summary>What a stronghold has in this cell. False is for ground that stays.</summary>
        internal static bool Inside(int x, int y, int z, int turn, out ushort value)
        {
            value = 0;
            uint luck = VbRealm.Hash(x, y, z, 30);
            byte brick = luck % 100 < 20 ? VbData.CrackedStoneBricks : luck % 100 < 50 ? VbData.MossyStoneBricks : VbData.StoneBricks;
            if (!InRoom(x, y, z))
            {
                // Edges and corners of the walls are never seen, so they stay ground
                if (!InRoom(x - 1, y, z) && !InRoom(x + 1, y, z) && !InRoom(x, y - 1, z) && !InRoom(x, y + 1, z) && !InRoom(x, y, z - 1) && !InRoom(x, y, z + 1))
                    return false;
                value = brick;
                return true;
            }
            int far = Math.Max(Math.Abs(x), Math.Abs(z));
            if (y == 0 && far <= 1)
                value = VbData.Magma;
            else if (y == 0 && (far == 2 || z == -3 && Math.Abs(x) <= 1))
                value = brick;
            else if (y == 1 && far == 2 && Math.Abs(x) != Math.Abs(z))
                value = VbWorld.Value(VbData.EndPortalFrame, (z == 2 ? 2 : x == 2 ? 3 : z == -2 ? 0 : 1) + turn & 3 | (luck % 10 == 0 ? 4 : 0));
            else if (Chest(x, y, z))
                value = VbWorld.Value(VbData.Crate, (x == 4 ? 1 : 2) + turn & 3);
            else if (z <= -14 && z >= -18 && Math.Abs(x) == 3 && y < 3)
                value = z % 2 == 0 ? VbData.Bookshelf : VbData.Planks;
            else if (y == 3 && z == 0 && Math.Abs(x) == 4)
                value = Lamp(x > 0 ? 0 : 1);
            else if (y == 2 && z == -7 && x == -1)
                value = Lamp(1);
            else if (y == 3 && x == 0 && (z == -15 || z == -18) || y == 2 && x == 3 && z == -9)
                value = VbWorld.Value(VbData.Lantern, 1);
            return true;

            ushort Lamp(int side)
            {
                Vector3Int way = Turned(VbWorld.Sides[side], turn);
                return VbWorld.Value(VbData.Torch, Array.IndexOf(VbWorld.Sides, way) + 1);
            }
        }

        internal static bool Chest(int x, int y, int z) => y == 0 && (x == 4 && z == -9 || x == 0 && z == -19);

        /// <summary>Every cell of a stronghold whose middle is here: what goes in after the ground is dug away, and 1 or 2 for a chest of the store room or the library.</summary>
        internal static List<(Vector3Int cell, ushort value, int chest)> Plan(Vector3Int at, int turn)
        {
            List<(Vector3Int, ushort, int)> plan = new List<(Vector3Int, ushort, int)>();
            for (int x = Low.x; x <= High.x; x++)
                for (int y = Low.y; y <= High.y; y++)
                    for (int z = Low.z; z <= High.z; z++)
                        if (Inside(x, y, z, turn, out ushort value))
                            plan.Add((at + Turned(new Vector3Int(x, y, z), turn), value, !Chest(x, y, z) ? 0 : z < -12 ? 2 : 1));
            return plan;
        }

        /// <summary>Turns a place around the middle of the portal the way a block turns.</summary>
        internal static Vector3Int Turned(Vector3Int at, int turn) => turn == 0 ? at : turn == 1 ? new Vector3Int(at.z, at.y, -at.x) : turn == 2 ? new Vector3Int(-at.x, at.y, -at.z) : new Vector3Int(-at.z, at.y, at.x);

        private static readonly (ushort id, int least, int most, int weight)[] store =
        {
            (VbData.EnderPearl, 1, 1, 10), (VbData.Emerald, 1, 3, 15), (VbData.Sunstone, 1, 3, 15), (VbData.IronBar, 1, 5, 50), (VbData.GoldIngot, 1, 3, 25), (VbData.RedstoneDust, 4, 9, 25), (VbData.Bread, 1, 3, 75), (VbData.Obsidian, 2, 4, 10),
            (VbData.ToolId(3, VbTool.Pick), 1, 1, 25), (VbData.ToolId(3, VbTool.Blade), 1, 1, 25), (VbData.ArmourId(2, VbWear.Chest), 1, 1, 25), (VbData.ArmourId(2, VbWear.Head), 1, 1, 25), (VbData.EnderEye, 1, 2, 15)
        }, shelf = { (VbData.Book, 1, 3, 100), (VbData.Paper, 2, 7, 100), (VbData.EnchantedBook, 1, 1, 60), (VbData.Ember, 1, 4, 50) };

        internal static void Fill(VbBox box, bool library)
        {
            (ushort id, int least, int most, int weight)[] table = library ? shelf : store;
            int all = 0;
            foreach ((_, _, _, int weight) in table)
                all += weight;
            for (int i = library ? Dice.Next(2, 11) : Dice.Next(3, 6); i > 0; i--)
            {
                int pick = Dice.Next(all), at = 0;
                while ((pick -= table[at].weight) >= 0)
                    at++;
                VbStack stack = new VbStack(table[at].id, Dice.Next(table[at].least, table[at].most + 1));
                if (stack.id == VbData.EnchantedBook)
                    stack.magic = VbMagic.Offers(Dice.Next(), new VbStack(VbData.Book), VbMagic.MostShelves)[2].magic;
                box.slots[Dice.Next(box.slots.Length)] = stack;
            }
        }
        #endregion

        #region The End
        internal const int Island = 52, Pillars = 10, LandsAt = 45, Deepest = -20, Highest = 34;
        private static readonly Vector2Int[] feet = { new Vector2Int(32, 11), new Vector2Int(20, 28), new Vector2Int(0, 34), new Vector2Int(-20, 28), new Vector2Int(-32, 11), new Vector2Int(-32, -11), new Vector2Int(-20, -28), new Vector2Int(0, -34), new Vector2Int(20, -28), new Vector2Int(32, -11) };
        /// <summary>Where the egg lands, over the portal that leads home.</summary>
        internal static readonly Vector3Int EggAt = new Vector3Int(0, 4, 0);

        /// <summary>The cell on top of a pillar, which its crystal stands on.</summary>
        internal static Vector3Int Pillar(int index) => new Vector3Int(feet[index].x, 14 + (int)((index * 7 + VbRealm.Hash(0, 0, 0, 31) % Pillars) % Pillars) * 2, feet[index].y);

        /// <summary>A cell of the portal that leads home.</summary>
        internal static bool Exit(int x, int y, int z) => y == 0 && x * x + z * z <= 6 && (x != 0 || z != 0);

        /// <summary>Height 0 is the first cell over the flat ground in the middle. The same on every PC.</summary>
        internal static ushort At(int x, int y, int z)
        {
            if (y < Deepest || y > Highest || Math.Abs(x) > Island + 6 || Math.Abs(z) > Island + 6)
                return 0;
            int round = x * x + z * z;
            if (round <= 12 && y >= -1)
            {
                if (y == -1 || y == 0 && round > 6 || x == 0 && z == 0 && y < EggAt.y)
                    return VbData.Bedrock;
                if (y == 2 && round == 1)
                    return VbWorld.Value(VbData.Torch, Array.IndexOf(VbWorld.Sides, new Vector3Int(-x, 0, -z)) + 1);
                return 0;
            }
            if (Math.Abs(x - LandsAt) <= 2 && Math.Abs(z) <= 2 && y >= -1)
                return y == -1 ? VbData.Obsidian : (ushort)0;
            if (y >= -4 && round > 850 && round < 1500)
                for (int i = 0; i < Pillars; i++)
                {
                    Vector3Int top = Pillar(i);
                    int wide = top.y > 24 ? 10 : 5;
                    if (y <= top.y && (x - top.x) * (x - top.x) + (z - top.z) * (z - top.z) <= wide)
                        return y == top.y && x == top.x && z == top.z ? VbData.Bedrock : y == top.y ? (ushort)0 : VbData.Obsidian;
                }
            if (y > 2)
                return 0;
            float from = (float)Math.Sqrt(round), rim = Island * (0.86f + 0.14f * Noise(x, z, 4, 32)), in01 = from / rim;
            if (in01 >= 1f)
                return 0;
            int high = from < 9f || Math.Abs(x - LandsAt) <= 4 && Math.Abs(z) <= 4 ? 0 : (int)(Noise(x, z, 3, 33) * 3.4f * Math.Min(1f, (1f - in01) * 6f));
            float deep = (float)Math.Sqrt(1f - in01 * in01) * 13f + Noise(x, z, 2, 34) * 5f * (1f - in01);
            return y < high && y >= -1f - deep ? VbData.EndStone : (ushort)0;
        }

        private static float Noise(int x, int z, int wide, int salt) => VbRealm.Noise(x, 0, z, wide, 0, salt) / 1023f;
        #endregion
    }

    internal sealed class VbEndRealm : VbRealm
    {
        /// <summary>The first free cell over the middle of the island.</summary>
        internal static readonly Vector3Int Middle = new Vector3Int(1664, 576, 1280);

        public VbEndRealm() : base("The End", new Vector3Int(1536, 512, 1152), new Vector3Int(1792, 640, 1408))
        {
            Sky = new Color(0.012f, 0.008f, 0.018f);
            Light = new Color(0.5f, 0.47f, 0.52f);
        }

        public override ushort At(int x, int y, int z) => VbEnd.At(x - Middle.x, y - Middle.y, z - Middle.z);
    }
}
