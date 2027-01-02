/*
 * ii's Stupid Menu  Modules/Classes/Minigames/MiniRooms.cs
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

using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames
{
    /// <summary>A house of square rooms with doorways. From every spot another one can be seen, so bots get everywhere.</summary>
    public static class MiniRooms
    {
        public const float Room = 7f, High = 3.2f, Door = 1.9f;

        private struct Look
        {
            public Color32 wall, trim, floor, rug, wood;
        }

        private static Look L(int wall, int trim, int floor, int rug, int wood) => new Look { wall = C(wall), trim = C(trim), floor = C(floor), rug = C(rug), wood = C(wood) };
        private static Color32 C(int rgb) => new Color32((byte)(rgb / 1000000), (byte)(rgb / 1000 % 1000), (byte)(rgb % 1000), 255);

        // Red, green and blue as three decimal numbers of three digits
        private static readonly Look[] old =
        {
            L(92034040, 196160096, 88060044, 130040044, 104066040), L(40070056, 190156092, 80056042, 50094074, 112074046),
            L(46054086, 198170112, 74056046, 62074120, 96062040), L(98078056, 206176120, 84064048, 138108066, 88054034), L(70044074, 190150110, 78058046, 104064112, 108070044)
        };
        private static readonly Look[] bright =
        {
            L(226120064, 246214150, 190150104, 176070048, 140080040), L(70150140, 232224190, 110140130, 36100110, 200150090), L(112140070, 226206130, 130124080, 74098050, 120090060),
            L(190096132, 250216210, 150110120, 130056096, 90060080), L(90120180, 230230240, 104116140, 52076130, 170170180), L(210176080, 90070050, 166140100, 150110050, 106070040)
        };

        public static MiniArena Build(System.Random random, int side, bool painted)
        {
            float half = side * Room * 0.5f;
            MiniArena arena = new MiniArena { floor = -6f, reach = half * 1.42f + 2f, height = 14f };
            Look[] looks = painted ? bright : old;
            Color32 outer = painted ? new Color32(70, 74, 86, 255) : new Color32(52, 44, 42, 255), lamp = new Color32(255, 226, 170, 255);
            MiniStuff Use(MiniStuff stuff) => painted ? MiniStuff.Plain : stuff;
            arena.Of(Use(MiniStuff.Rock)).Box(Vector3.down * 0.55f, new Vector3(half * 2f + 0.6f, 1f, half * 2f + 0.6f), outer);

            bool[,] east = new bool[side, side], north = new bool[side, side];
            Carve(random, side, east, north);
            Look[] of = new Look[side * side];
            for (int z = 0; z < side; z++)
                for (int x = 0; x < side; x++)
                    of[z * side + x] = looks[random.Next(looks.Length)];

            for (int z = 0; z < side; z++)
                for (int x = 0; x < side; x++)
                {
                    Look look = of[z * side + x];
                    Vector3 middle = new Vector3((x + 0.5f) * Room - half, 0f, (z + 0.5f) * Room - half);
                    arena.Of(Use(MiniStuff.Planks)).Box(middle + Vector3.down * 0.05f, new Vector3(Room, 0.1f, Room), painted ? look.floor : Color32.Lerp(look.floor, look.wood, 0.7f)).Of(Use(MiniStuff.Fabric)).Box(middle + Vector3.up * 0.01f, new Vector3(3.4f, 0.02f, 2.6f), look.rug, 0f, true).Box(middle + Vector3.up * 0.015f, new Vector3(2.9f, 0.02f, 2.1f), look.trim, 0f, true).Box(middle + Vector3.up * 0.02f, new Vector3(2.7f, 0.02f, 1.9f), look.rug, 0f, true);
                    if (painted)
                        arena.Box(middle + Vector3.up * (High + 0.35f), new Vector3(0.5f, 0.12f, 0.5f), lamp, 45f, true, true);
                    else
                    {
                        arena.Of(MiniStuff.Wood, 0.02f).Box(middle + Vector3.up * (High + 0.1f), new Vector3(Room - 0.02f, 0.2f, 0.22f), look.wood, 0f, true).Box(middle + Vector3.up * (High + 0.1f), new Vector3(0.22f, 0.19f, Room - 0.02f), look.wood, 0f, true);
                        arena.Model("lamp", () => MiniFurniture.HangingLamp(0.32f), middle + Vector3.up * (High - 0.62f));
                        arena.lamps.Add((middle + Vector3.up * (High - 0.7f), 4.6f));
                    }
                    arena.spawns.Insert(random.Next(arena.spawns.Count + 1), middle);
                    arena.spots.Add(middle);

                    // Each side of a wall has the color of the room it is in
                    Wall(arena, random, middle, 0, x < side - 1 && east[x, z], look, painted);
                    Wall(arena, random, middle, 1, z < side - 1 && north[x, z], look, painted);
                    Wall(arena, random, middle, 2, x > 0 && east[x - 1, z], look, painted);
                    Wall(arena, random, middle, 3, z > 0 && north[x, z - 1], look, painted);
                    if (x < side - 1 && east[x, z])
                        arena.spots.Add(middle + Vector3.right * Room * 0.5f);
                    if (z < side - 1 && north[x, z])
                        arena.spots.Add(middle + Vector3.forward * Room * 0.5f);

                    for (int corner = 0; corner < 4; corner++)
                        Fill(arena, random, middle, corner % 2 == 0 ? 1f : -1f, corner < 2 ? 1f : -1f, look, painted);
                }
            arena.Of(Use(MiniStuff.Stone));
            foreach (float way in new[] { -1f, 1f })
                arena.Box(new Vector3(way * (half + 0.15f), High * 0.5f, 0f), new Vector3(0.3f, High + 0.1f, half * 2f + 0.6f), outer).Box(new Vector3(0f, High * 0.5f, way * (half + 0.15f)), new Vector3(half * 2f, High + 0.1f, 0.3f), outer);
            return arena.Of(Use(MiniStuff.Wood), 0.02f).Stand(new Vector3(0f, 7.5f, -half - 4f), 14f, 6f);
        }

        /// <summary>Every room can be reached, and about half of the other walls have a doorway too.</summary>
        private static void Carve(System.Random random, int side, bool[,] east, bool[,] north)
        {
            bool[,] seen = new bool[side, side];
            List<(int x, int z)> open = new List<(int, int)> { (0, 0) };
            seen[0, 0] = true;
            while (open.Count > 0)
            {
                int pick = random.Next(3) == 0 ? random.Next(open.Count) : open.Count - 1, turn = random.Next(4);
                (int x, int z) = open[pick];
                bool went = false;
                for (int i = 0; i < 4 && !went; i++)
                {
                    int way = (turn + i) % 4, nextX = x + (way == 0 ? 1 : way == 2 ? -1 : 0), nextZ = z + (way == 1 ? 1 : way == 3 ? -1 : 0);
                    if (nextX < 0 || nextZ < 0 || nextX >= side || nextZ >= side || seen[nextX, nextZ])
                        continue;
                    seen[nextX, nextZ] = went = true;
                    if (way % 2 == 0)
                        east[Mathf.Min(x, nextX), z] = true;
                    else
                        north[x, Mathf.Min(z, nextZ)] = true;
                    open.Add((nextX, nextZ));
                }
                if (!went)
                    open.RemoveAt(pick);
            }
            for (int x = 0; x < side; x++)
                for (int z = 0; z < side; z++)
                {
                    east[x, z] |= random.Next(2) == 0;
                    north[x, z] |= random.Next(2) == 0;
                }
        }

        private static void Wall(MiniArena arena, System.Random random, Vector3 middle, int way, bool open, Look look, bool painted)
        {
            bool across = way % 2 == 1;
            Vector3 to = way == 0 ? Vector3.right : way == 1 ? Vector3.forward : way == 2 ? Vector3.left : Vector3.back, along = across ? Vector3.right : Vector3.forward;
            Vector3 Size(float wide, float tall, float deep) => across ? new Vector3(wide, tall, deep) : new Vector3(deep, tall, wide);
            Vector3 At(float side, float up, float into = 0.05f) => middle + to * (Room * 0.5f - into) + along * side + Vector3.up * up;
            float yaw = across ? to.z > 0f ? 0f : 180f : to.x * 90f;
            void Part(float side, float wide)
            {
                if (!painted)
                {
                    Color32 wood = Color32.Lerp(look.wood, look.trim, 0.25f);
                    arena.Of(MiniStuff.Paper).Box(At(side, (High + 1f) * 0.5f), Size(wide, High - 1f, 0.1f), Color32.Lerp(look.wall, look.trim, 0.22f)).Of(MiniStuff.Wood).Box(At(side, 0.5f), Size(wide, 1f, 0.1f), wood);
                    arena.Of(MiniStuff.Wood, 0.012f).Box(At(side, 0.09f, 0.065f), Size(wide, 0.18f, 0.13f), look.wood, 0f, true).Box(At(side, 1f, 0.07f), Size(wide, 0.07f, 0.14f), look.wood, 0f, true).Box(At(side, High - 0.06f, 0.08f), Size(wide, 0.12f, 0.16f), look.trim, 0f, true);
                    int panels = Mathf.Max(1, Mathf.RoundToInt(wide / 0.95f));
                    for (int i = 0; i < panels; i++)
                        arena.Box(At(side + ((i + 0.5f) / panels - 0.5f) * wide, 0.58f, 0.103f), Size(wide / panels - 0.16f, 0.6f, 0.03f), wood, 0f, true);
                    return;
                }
                arena.Box(At(side, High * 0.5f), Size(wide, High, 0.1f), look.wall).Box(At(side, 0.1f, 0.06f), Size(wide, 0.2f, 0.12f), look.trim, 0f, true).Box(At(side, High - 0.05f, 0.07f), Size(wide, 0.1f, 0.14f), look.trim, 0f, true);
            }

            if (open)
            {
                float wide = (Room - Door) * 0.5f;
                Part((Door + wide) * 0.5f, wide);
                Part(-(Door + wide) * 0.5f, wide);
                if (painted)
                    arena.Box(At(0f, High - 0.35f), Size(Door, 0.7f, 0.1f), look.trim);
                else
                {
                    arena.Of(MiniStuff.Paper).Box(At(0f, High - 0.35f), Size(Door, 0.7f, 0.1f), Color32.Lerp(look.wall, look.trim, 0.22f)).Of(MiniStuff.Wood, 0.015f).Box(At(0f, High - 0.06f, 0.08f), Size(Door, 0.12f, 0.16f), look.trim, 0f, true).Box(At(0f, High - 0.66f, 0.08f), Size(Door + 0.3f, 0.15f, 0.17f), look.trim, 0f, true);
                    foreach (float side in new[] { -1f, 1f })
                        arena.Box(At(side * (Door * 0.5f + 0.06f), (High - 0.7f) * 0.5f, 0.08f), Size(0.14f, High - 0.7f, 0.17f), look.trim, 0f, true);
                }
                return;
            }
            Part(0f, Room);
            int kind = random.Next(4);
            if (!painted)
            {
                // A picture, a window or a shelf
                int seed = (int)(middle.x * 3f + middle.z * 7f) & 3;
                if (kind == 1)
                    arena.Of(MiniStuff.Hidden).Box(At(0f, 1.1f, 0.35f), Size(2.4f, 2.2f, 0.5f), look.wood).Model(MiniFurniture.Key("books" + seed, look.wood), () => MiniFurniture.Bookcase(2.4f, 2.2f, 0.5f, look.wood, seed), At(0f, 0f, 0.35f), yaw);
                else if (kind != 3)
                    arena.Model("painting" + (seed + way) % 3, () => MiniFurniture.Painting(1.6f, 1.15f, (seed + way) % 3), At(0f, 1.95f, 0.1f), yaw);
                else
                    foreach (float side in new[] { -1f, 1f })
                        arena.Model("wall lamp", MiniFurniture.WallLamp, At(side * 1.1f, 1.8f, 0.1f), yaw);
                return;
            }
            // Big plain shapes, so a few strokes of paint can match them
            if (kind == 0)
                for (int i = 0; i < 4; i++)
                    arena.Box(At(i * 1.5f - 2.25f, High * 0.5f, 0.105f), Size(0.75f, High - 0.3f, 0.02f), look.rug, 0f, true);
            else if (kind == 1)
                arena.Box(At(0f, 0.75f, 0.105f), Size(Room - 0.2f, 1.1f, 0.02f), look.rug, 0f, true).Box(At(0f, 1.38f, 0.11f), Size(Room - 0.2f, 0.16f, 0.03f), look.trim, 0f, true);
            else if (kind == 2)
                for (int i = 0; i < 10; i++)
                    arena.Box(At(i % 5 * 1.3f - 2.6f, 0.75f + i / 5 * 1.3f, 0.105f), Size(0.65f, 0.65f, 0.02f), i % 2 == 0 ? look.trim : look.rug, 0f, true);
            else
                arena.Box(At(-1.7f, 1.5f, 0.105f), Size(2.2f, 2f, 0.02f), look.trim, 0f, true).Box(At(1.6f, 1.2f, 0.105f), Size(2f, 1.7f, 0.02f), look.rug, 0f, true);
        }

        private static void Fill(MiniArena arena, System.Random random, Vector3 middle, float sx, float sz, Look look, bool painted)
        {
            Vector3 At(float x, float y, float z) => middle + new Vector3(sx * x, y, sz * z);
            if (!painted)
            {
                arena.Of(MiniStuff.Hidden);
                Color32 dark = Color32.Lerp(look.wood, look.trim, 0.2f);
                switch (random.Next(7))
                {
                    case 0:
                        arena.Box(At(2.7f, 0.5f, 2.7f), new Vector3(1.1f, 1f, 1.1f), look.wood).Model(MiniFurniture.Key("chest", dark, look.rug), () => MiniFurniture.Chest(dark, look.rug), At(2.7f, 0f, 2.7f), sz > 0f ? 0f : 180f);
                        arena.lamps.Add((At(2.7f, 1.7f, 2.7f), 2.2f));
                        return;
                    case 1:
                        arena.Box(At(2.5f, 0.42f, 2.9f), new Vector3(1.7f, 0.5f, 0.8f), look.rug).Box(At(2.5f, 0.75f, 3.2f), new Vector3(1.7f, 0.9f, 0.25f), look.rug).Model(MiniFurniture.Key("sofa", look.rug, look.wood), () => MiniFurniture.Sofa(1.75f, look.rug, look.wood), At(2.5f, 0f, 2.9f), sz > 0f ? 0f : 180f);
                        return;
                    case 2:
                        arena.Round(At(2.8f, 0.3f, 2.8f), 0.7f, 0.6f, look.trim).Round(At(2.8f, 0.95f, 2.8f), 0.9f, 0.7f, look.trim, MiniShape.Hex).Model(MiniFurniture.Key("plant", look.rug), () => MiniFurniture.Plant(look.rug), At(2.8f, 0f, 2.8f), middle.x * 40f);
                        return;
                    case 3:
                        arena.Box(At(3f, 1f, 2.6f), new Vector3(0.7f, 2f, 1.5f), look.wood).Model(MiniFurniture.Key("cabinet", dark, look.rug), () => MiniFurniture.Cabinet(1.5f, 2f, 0.7f, dark, look.rug), At(3f, 0f, 2.6f), sx * 90f);
                        return;
                    case 4:
                        arena.Round(At(2.6f, 0.72f, 2.6f), 1.3f, 0.1f, look.wood).Round(At(2.6f, 0.35f, 2.6f), 0.25f, 0.7f, look.trim).Model(MiniFurniture.Key("table", dark), () => MiniFurniture.RoundTable(dark, look.wood), At(2.6f, 0f, 2.6f), middle.z * 30f);
                        return;
                }
                return;
            }
            switch (random.Next(9))
            {
                case 0:
                    arena.Box(At(2.7f, 0.5f, 2.7f), new Vector3(1.1f, 1f, 1.1f), look.wood).Box(At(2.7f, 1.05f, 2.7f), new Vector3(1.2f, 0.1f, 1.2f), look.trim);
                    return;
                case 1:
                    arena.Box(At(2.5f, 0.42f, 2.9f), new Vector3(1.7f, 0.5f, 0.8f), look.rug).Box(At(2.5f, 0.75f, 3.2f), new Vector3(1.7f, 0.9f, 0.25f), look.rug).Box(At(2.5f, 0.1f, 2.9f), new Vector3(1.5f, 0.2f, 0.6f), look.wood);
                    return;
                case 2:
                    arena.Round(At(2.8f, 0.3f, 2.8f), 0.7f, 0.6f, look.trim).Round(At(2.8f, 0.95f, 2.8f), 0.9f, 0.7f, new Color32(58, 110, 62, 255), MiniShape.Hex).Round(At(2.8f, 1.45f, 2.8f), 0.55f, 0.5f, new Color32(74, 130, 72, 255), MiniShape.Hex);
                    return;
                case 3:
                    arena.Box(At(3f, 1f, 2.6f), new Vector3(0.7f, 2f, 1.5f), look.wood).Box(At(2.64f, 1f, 2.6f), new Vector3(0.04f, 1.8f, 0.05f), look.trim, 0f, true);
                    return;
                case 4:
                    arena.Round(At(2.6f, 0.72f, 2.6f), 1.3f, 0.1f, look.wood).Round(At(2.6f, 0.35f, 2.6f), 0.25f, 0.7f, look.trim);
                    return;
            }
        }
    }
}