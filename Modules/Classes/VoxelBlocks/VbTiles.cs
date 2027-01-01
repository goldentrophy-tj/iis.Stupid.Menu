/*
 * ii's Stupid Menu  Modules/Classes/VoxelBlocks/VbTiles.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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
using System.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes
{
    /// <summary>Paints every tile and item picture of VoxelBlocks by code. All of them are layers of one texture array.</summary>
    public static class VbTiles
    {
        public const int Size = 32;
        internal const int Loam = 0, Moss = 1, Shale = 2, Rubble = 3, Basalt = 4, Silt = 5, Bark = 6, Rings = 7, Planks = 8, Fronds = 9, Copper = 10, Iron = 11, EmberSeam = 12, Sunstone = 13, BenchTop = 14, BenchSide = 15, KilnFront = 16, KilnLit = 17, KilnSide = 18, CrateSide = 19, CrateTop = 20, Flame = 21, DoorTop = 22, DoorBottom = 23, KegSide = 24, KegTop = 25, Water = 26, Magma = 27, Glass = 28, Brick = 29, CapTop = 30, CapSide = 31, ThatchSide = 32, ThatchTop = 33, BedTop = 34, BedSide = 35, Cracks = 36, CrackStages = 6, FirstItem = 42;

        private sealed class Book
        {
            public readonly List<Color32[]> tiles = new List<Color32[]>();
            public readonly Dictionary<ushort, int> items = new Dictionary<ushort, int>();
        }

        private static Task<Book> painting;
        private static Texture2DArray atlas;
        private static readonly Dictionary<ushort, Sprite> icons = new Dictionary<ushort, Sprite>();

        /// <summary>Starts to paint on another thread.</summary>
        public static void Load() => painting ??= Task.Run(PaintAll);
        internal static bool Ready => painting != null && painting.IsCompleted;

        private static Book Pages
        {
            get
            {
                Load();
                return painting.Result;
            }
        }

        internal static Color32[] Pixels(int tile) => Pages.tiles[tile];
        internal static int Tiles => Pages.tiles.Count;

        /// <summary>The layer with the flat picture of an item, or -1 when it is drawn as a block.</summary>
        internal static int ItemTile(ushort id) => Pages.items.TryGetValue(id, out int tile) ? tile : -1;

        internal static Texture2DArray Atlas
        {
            get
            {
                if (atlas != null)
                    return atlas;
                Book book = Pages;
                atlas = new Texture2DArray(Size, Size, book.tiles.Count, TextureFormat.RGBA32, true, false) { name = "iiMenu_VoxelBlocks", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point, anisoLevel = 4 };
                for (int i = 0; i < book.tiles.Count; i++)
                    atlas.SetPixels32(book.tiles[i], i);
                atlas.Apply(true, true);
                return atlas;
            }
        }

        public static Sprite Icon(ushort id)
        {
            if (icons.TryGetValue(id, out Sprite sprite) && sprite != null)
                return sprite;
            if (VbData.Item(id) == null)
                return null;
            int tile = ItemTile(id), size = tile >= 0 ? Size : 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "iiMenu_VbIcon", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(tile >= 0 ? Pixels(tile) : BlockPicture((byte)id));
            texture.Apply(false, true);
            return icons[id] = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
        }

        public static void Free()
        {
            foreach (Sprite sprite in icons.Values)
                if (sprite != null)
                {
                    Object.Destroy(sprite.texture);
                    Object.Destroy(sprite);
                }
            icons.Clear();
            if (atlas != null)
                Object.Destroy(atlas);
            atlas = null;
            painting = null;
        }

        /// <summary>The layer on one side of a block. Sides are numbered like VbWorld.Sides.</summary>
        internal static int Face(byte block, int meta, int side)
        {
            bool cap = side == 2 || side == 3;
            switch (block)
            {
                case VbData.Loam: return Loam;
                case VbData.MossLoam: return Moss;
                case VbData.Shale: return Shale;
                case VbData.Rubble: return Rubble;
                case VbData.Basalt: return Basalt;
                case VbData.Silt: return Silt;
                case VbData.Heartwood: return cap ? Rings : Bark;
                case VbData.Fronds: return Fronds;
                case VbData.CopperVein: return Copper;
                case VbData.IronVein: return Iron;
                case VbData.EmberSeam: return EmberSeam;
                case VbData.SunstoneVein: return Sunstone;
                case VbData.Workbench: return side == 2 ? BenchTop : side == 3 ? Planks : BenchSide;
                case VbData.Kiln: return side == Front(meta & 3) ? (meta & 4) != 0 ? KilnLit : KilnFront : KilnSide;
                case VbData.Crate: return cap ? CrateTop : CrateSide;
                case VbData.Torch: return Bark;
                case VbData.Door: return (meta & 8) != 0 ? DoorTop : DoorBottom;
                case VbData.BlastKeg: return cap ? KegTop : KegSide;
                case VbData.Water: return Water;
                case VbData.Magma: return Magma;
                case VbData.Glass: return Glass;
                case VbData.Brick: return Brick;
                case VbData.Glowcap: return side == 2 ? CapTop : CapSide;
                case VbData.Thatch: return cap ? ThatchTop : ThatchSide;
                case VbData.Bedroll: return side == 2 ? BedTop : BedSide;
                default: return Planks;
            }
        }

        /// <summary>The side that looks at a player who placed it with this turn: 0 looks along +z, 1 along +x, 2 along -z, 3 along -x.</summary>
        internal static int Front(int turn) => turn == 0 ? 5 : turn == 1 ? 1 : turn == 2 ? 4 : 0;

        private static Color32[] BlockPicture(byte id)
        {
            const int wide = 64;
            Color32[] picture = new Color32[wide * wide];
            Color32[] top = Pixels(Face(id, 0, 2)), left = Pixels(Face(id, 0, 5)), right = Pixels(Face(id, 0, 0));
            float high = VbData.Blocks[id].shape == VbShape.Slab ? 9f : 30f;
            for (int y = 0; y < wide; y++)
                for (int x = 0; x < wide; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f, a = (px - 32f) / 30f, b = (py - (17f + high)) / 15f;
                    float u = (a + b + 1f) * 0.5f, v = (b - a + 1f) * 0.5f;
                    if (u >= 0f && u < 1f && v >= 0f && v < 1f)
                        picture[y * wide + x] = Lit(top, u, v, 1f);
                    else if (Mathf.Abs(a) < 1f)
                    {
                        float up = py - (2f + 15f * Mathf.Abs(a));
                        if (up >= 0f && up < high)
                            picture[y * wide + x] = Lit(a < 0f ? left : right, a < 0f ? a + 1f : a, up / 30f, a < 0f ? 0.62f : 0.8f);
                    }
                }
            return picture;
        }

        private static Color32 Lit(Color32[] tile, float u, float v, float light)
        {
            Color32 color = tile[(int)(v * Size) * Size + (int)(u * Size)];
            return new Color32((byte)(color.r * light), (byte)(color.g * light), (byte)(color.b * light), color.a);
        }

        #region Brushes
        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int mixed = x * 374761393 + y * 668265263 + seed * 1274126177;
                mixed = (mixed ^ (mixed >> 13)) * 1103515245;
                mixed = (mixed ^ (mixed >> 15)) * 668265263;
                return ((mixed ^ (mixed >> 16)) & 65535) / 65535f;
            }
        }

        private static int Wrap(int value, int period) => (value % period + period) % period;

        /// <summary>Smooth noise that repeats after this many steps in each direction.</summary>
        private static float Noise(float x, float y, int wide, int high, int seed)
        {
            int left = Mathf.FloorToInt(x), low = Mathf.FloorToInt(y);
            float u = x - left, v = y - low;
            u = u * u * (3f - 2f * u);
            v = v * v * (3f - 2f * v);
            int x0 = Wrap(left, wide), x1 = Wrap(left + 1, wide), y0 = Wrap(low, high), y1 = Wrap(low + 1, high);
            return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, seed), Hash(x1, y0, seed), u), Mathf.Lerp(Hash(x0, y1, seed), Hash(x1, y1, seed), u), v);
        }

        private static float Cloud(int x, int y, int steps, int seed) =>
            Noise(x * steps / 32f, y * steps / 32f, steps, steps, seed) * 0.55f + Noise(x * steps / 16f, y * steps / 16f, steps * 2, steps * 2, seed + 1) * 0.3f + Hash(x, y, seed + 2) * 0.15f;

        private struct Stone
        {
            /// <summary>From 0 in the middle to 0.5 and more at the edge.</summary>
            public float near, edge, x, y;
            public float tone;
        }

        /// <summary>The closest of the scattered points, for stones, leaves and clumps.</summary>
        private static Stone Scatter(float x, float y, int wide, int high, int seed, float loose = 0.8f)
        {
            x *= wide / 32f;
            y *= high / 32f;
            int left = Mathf.FloorToInt(x), low = Mathf.FloorToInt(y);
            Stone best = new Stone { near = 9f };
            float second = 9f;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int cx = Wrap(left + i, wide), cy = Wrap(low + j, high);
                    float dx = left + i + 0.5f + (Hash(cx, cy, seed) - 0.5f) * loose - x, dy = low + j + 0.5f + (Hash(cx, cy, seed + 1) - 0.5f) * loose - y;
                    float far = Mathf.Sqrt(dx * dx + dy * dy);
                    if (far < best.near)
                    {
                        second = best.near;
                        best = new Stone { near = far, x = -dx, y = -dy, tone = Hash(cx, cy, seed + 2) };
                    }
                    else if (far < second)
                        second = far;
                }
            best.edge = second - best.near;
            return best;
        }

        private static Color C(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

        /// <summary>Goes through the colors in flat steps with a soft edge between them, like paint.</summary>
        private static Color Ramp(float value, params Color[] colors)
        {
            value = Mathf.Clamp01(value) * (colors.Length - 1);
            int step = Mathf.Min((int)value, colors.Length - 2);
            return Color.Lerp(colors[step], colors[step + 1], Mathf.SmoothStep(0f, 1f, (value - step - 0.3f) / 0.4f));
        }

        private static Color Shade(Color color, float light) => new Color(color.r * light, color.g * light, color.b * light, color.a);

        private static Color32[] Tile(Func<int, int, Color> paint)
        {
            Color32[] pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    pixels[y * Size + x] = paint(x, y);
            return pixels;
        }
        #endregion

        #region Blocks
        private static Book PaintAll()
        {
            Book book = new Book();
            List<Color32[]> all = book.tiles;

            all.Add(Tile(LoamAt));
            all.Add(Tile(MossAt));
            all.Add(Tile(ShaleAt));
            all.Add(Tile(RubbleAt));
            all.Add(Tile(BasaltAt));
            all.Add(Tile((x, y) =>
            {
                float ripple = Mathf.Sin((y + 2.2f * Mathf.Sin(x * Mathf.PI / 16f) + 1.2f * Mathf.Sin(x * Mathf.PI / 8f + 1f)) * Mathf.PI / 4f) * 0.5f + 0.5f;
                return Ramp(ripple * 0.5f + Cloud(x, y, 6, 50) * 0.55f, C(139, 120, 88), C(163, 143, 106), C(184, 164, 124), C(203, 185, 145));
            }));
            all.Add(Tile(BarkAt));
            all.Add(Tile(RingsAt));
            all.Add(Tile((x, y) => BoardAt(x, y, 4, 80)));
            all.Add(Leaves());
            all.Add(Tile((x, y) => OreAt(x, y, 100, C(208, 116, 62), C(246, 176, 112), C(70, 158, 138))));
            all.Add(Tile((x, y) => OreAt(x, y, 113, C(176, 138, 122), C(232, 208, 192), C(132, 74, 60))));
            all.Add(Tile(EmberAt));
            all.Add(Tile(SunstoneAt));
            all.Add(Tile((x, y) =>
            {
                int rim = Mathf.Min(Mathf.Min(x, 31 - x), Mathf.Min(y, 31 - y));
                if (rim < 3)
                    return Shade(BarkAt(y, x), rim == 2 ? 0.7f : 1.1f);
                float away = Mathf.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f));
                Color board = Shade(BoardAt(x, y, 3, 84), 1.08f);
                return Mathf.Abs(away - 9f) < 0.8f || Mathf.Abs(away - 4f) < 0.7f || away < 9f && away > 4f && (Mathf.Abs(x - 15.5f) < 0.6f || Mathf.Abs(y - 15.5f) < 0.6f) ? Shade(board, 0.5f) : board;
            }));
            all.Add(Tile((x, y) =>
            {
                if (y > 25)
                    return Shade(BoardAt(x, y, 1, 84), y == 26 ? 0.65f : 1.15f);
                if (x < 5 || x > 26)
                    return Shade(BarkAt(x, y), x == 4 || x == 27 ? 0.7f : 1.1f);
                if (y > 15)
                    return y == 25 || y == 16 || x == 5 || x == 26 ? Shade(BoardAt(x, y, 1, 88), 0.5f) : Mathf.Abs(x - 15.5f) < 2.6f && Mathf.Abs(y - 20.5f) < 1.6f ? C(214, 158, 74) : Shade(BoardAt(x, y, 1, 88), 0.95f);
                return Shade(BoardAt(x, y, 4, 90), 0.55f);
            }));
            all.Add(Tile((x, y) => KilnAt(x, y, false)));
            all.Add(Tile((x, y) => KilnAt(x, y, true)));
            all.Add(Tile((x, y) => ClayAt(x, y)));
            all.Add(Tile((x, y) => CrateAt(x, y, false)));
            all.Add(Tile((x, y) => CrateAt(x, y, true)));
            all.Add(Tile((x, y) =>
            {
                float heat = 1f - y / 31f + (Noise(x / 4f, y / 6f, 8, 8, 130) - 0.5f) * 0.6f;
                return Ramp(heat, C(236, 110, 34), C(252, 160, 52), C(255, 208, 102), C(255, 242, 186));
            }));
            all.Add(Tile((x, y) => DoorAt(x, y, true)));
            all.Add(Tile((x, y) => DoorAt(x, y, false)));
            all.Add(Tile((x, y) =>
            {
                if (y >= 5 && y <= 8 || y >= 23 && y <= 26)
                    return Ramp(Hash(x, y, 140) * 0.35f + (y == 8 || y == 26 ? 0.65f : y == 5 || y == 23 ? 0f : 0.35f), C(62, 74, 72), C(92, 108, 102), C(132, 150, 138));
                float away = Mathf.Abs(x - 15.5f) + Mathf.Abs(y - 15.5f);
                if (away < 5.5f)
                    return away < 3f ? C(255, 196, 92) : C(222, 104, 44);
                return Shade(BoardAt(y, x, 4, 141), x % 8 == 0 ? 0.6f : 0.92f);
            }));
            all.Add(Tile((x, y) =>
            {
                float away = Mathf.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f));
                if (away < 2.2f)
                    return C(236, 214, 164);
                if (away < 4f)
                    return C(58, 36, 26);
                return Mathf.Abs(away - 12.5f) < 1.4f ? Ramp(Hash(x, y, 143), C(74, 88, 84), C(122, 140, 130)) : Shade(BoardAt(x, y, 4, 142), away > 13.5f ? 0.6f : 0.85f);
            }));
            all.Add(Tile((x, y) =>
            {
                Stone wave = Scatter(x + 1.5f * Mathf.Sin(y * Mathf.PI / 8f), y, 4, 4, 150);
                Color color = Ramp(Cloud(x, y, 4, 153) * 0.5f + Mathf.Clamp01(1f - wave.edge * 4f) * 0.55f, C(18, 92, 96), C(24, 116, 116), C(42, 146, 138), C(110, 204, 184));
                color.a = 0.72f;
                return color;
            }));
            all.Add(Tile((x, y) =>
            {
                Stone crust = Scatter(x + 1.5f * Mathf.Sin(y * Mathf.PI / 8f), y + Mathf.Sin(x * Mathf.PI / 8f), 4, 4, 160);
                return Ramp(crust.edge * 1.35f - 0.08f + (Cloud(x, y, 8, 163) - 0.5f) * 0.3f, C(255, 222, 122), C(250, 156, 48), C(214, 84, 26), C(130, 40, 24), C(84, 30, 24));
            }));
            all.Add(Tile((x, y) =>
            {
                int rim = Mathf.Min(Mathf.Min(x, 31 - x), Mathf.Min(y, 31 - y)), corner = Mathf.Min(x, 31 - x) + Mathf.Min(y, 31 - y);
                if (rim < 2 || corner < 7)
                    return Ramp(Hash(x, y, 170) * 0.4f + (rim == 0 ? 0f : 0.5f), C(70, 110, 98), C(112, 160, 140), C(168, 212, 188));
                int streak = Wrap(x - y, 32);
                Color pane = C(176, 232, 214);
                pane.a = streak > 3 && streak < 7 || streak == 9 ? 0.42f : 0.13f;
                return pane;
            }));
            all.Add(Tile((x, y) =>
            {
                int row = y / 8, along = Wrap(x + (row % 2) * 7 + (row == 2 ? 3 : 0), 32), at = along % 16, up = y % 8;
                if (up == 0 || at == 0)
                    return Ramp(Hash(x, y, 180), C(66, 70, 50), C(88, 98, 64));
                float tone = Hash(along / 16, row, 181) * 0.5f + Cloud(x, y, 8, 182) * 0.5f;
                return Shade(Ramp(tone, C(134, 72, 48), C(160, 90, 58), C(184, 112, 72)), up == 7 || at == 1 ? 1.12f : up == 1 || at == 15 ? 0.8f : 1f);
            }));
            all.Add(Tile((x, y) =>
            {
                Stone spot = Scatter(x, y, 3, 3, 190, 0.5f);
                return spot.near < 0.14f + spot.tone * 0.16f ? C(214, 255, 236) : Ramp(Cloud(x, y, 6, 193) * 0.8f + Mathf.Clamp01(0.5f - spot.near) * 0.4f, C(22, 120, 112), C(34, 158, 142), C(58, 196, 172));
            }));
            all.Add(Tile((x, y) =>
            {
                float skirt = 17f + 2.5f * Mathf.Sin(x * Mathf.PI / 8f) + Mathf.Sin(x * Mathf.PI / 4f);
                if (y > skirt)
                {
                    Stone spot = Scatter(x, y, 3, 3, 195, 0.5f);
                    return spot.near < 0.2f ? C(200, 250, 230) : Shade(Ramp(Cloud(x, y, 6, 193), C(22, 120, 112), C(34, 158, 142), C(58, 196, 172)), y > 29 ? 1.15f : 1f);
                }
                if (y > skirt - 2f)
                    return C(14, 74, 72);
                return Ramp(Mathf.Abs(Wrap(x, 4) - 1.5f) / 2f * 0.7f + y / 32f * 0.4f, C(150, 222, 196), C(96, 178, 156), C(48, 118, 108));
            }));
            all.Add(Tile((x, y) => StrawAt(x, y)));
            all.Add(Tile((x, y) => Shade(StrawAt(y, x), 1.08f)));
            all.Add(Tile((x, y) =>
            {
                if (y > 22)
                    return Ramp(Cloud(x, y, 6, 210) * 0.6f + (y > 29 || x < 2 || x > 29 ? 0f : 0.35f), C(176, 160, 128), C(206, 192, 158), C(230, 220, 190));
                bool stripe = y % 11 < 2;
                return Shade(stripe ? C(214, 150, 66) : Ramp(Cloud(x, y, 6, 213), C(50, 92, 70), C(64, 112, 82), C(78, 130, 94)), y == 22 ? 0.6f : (x + y) % 2 == 0 ? 1.05f : 0.95f);
            }));
            all.Add(Tile((x, y) => y > 7 ? C(64, 112, 82) : Shade(y > 3 ? C(70, 120, 88) : StrawAt(x, y), y == 4 ? 0.6f : 1f)));
            for (int stage = 0; stage < CrackStages; stage++)
                all.Add(CracksAt(stage));

            foreach (VbItem item in VbData.Items.Values)
                if (item.id > 255 || item.id == VbData.Torch || item.id == VbData.Ladder || item.id == VbData.Door)
                {
                    book.items[item.id] = all.Count;
                    all.Add(new Canvas(item).Done());
                }
            return book;
        }

        private static Color LoamAt(int x, int y)
        {
            Stone pebble = Scatter(x, y, 5, 5, 13);
            float root = Mathf.Abs(Noise(x / 8f, y / 8f, 4, 4, 16) - 0.5f);
            if (pebble.tone > 0.72f && pebble.near < 0.24f)
                return pebble.y > 0f ? C(134, 112, 86) : C(98, 80, 62);
            return Shade(Ramp(Cloud(x, y, 6, 10), C(60, 40, 29), C(78, 53, 37), C(96, 67, 46), C(112, 80, 54)), root < 0.025f ? 1.25f : 1f);
        }

        private static Color MossAt(int x, int y)
        {
            Stone clump = Scatter(x, y, 5, 5, 20, 0.9f);
            if (clump.edge < 0.09f && clump.tone < 0.6f)
                return Shade(LoamAt(x, y), 0.8f);
            float light = 0.5f + (clump.y - clump.x) * 0.55f + (Hash(x, y, 23) - 0.5f) * 0.45f + (clump.tone - 0.5f) * 0.25f;
            return Ramp(light, C(34, 62, 34), C(50, 86, 42), C(72, 112, 50), C(102, 142, 62), C(144, 174, 82));
        }

        private static Color ShaleAt(int x, int y)
        {
            float bent = y + 1.6f * Mathf.Sin(x * Mathf.PI / 16f) + 1.1f * Mathf.Sin(x * Mathf.PI / 8f + 2f);
            int layer = Wrap(Mathf.FloorToInt(bent / 5.34f), 6);
            float up = Mathf.Repeat(bent, 5.34f), tone = Hash(layer, 3, 30) * 0.4f + Cloud(x, y, 6, 31) * 0.55f;
            float split = Mathf.Abs(Wrap(x + (int)(Hash(layer, 5, 30) * 32f), 32) - 16f);
            return Shade(Ramp(tone, C(76, 88, 90), C(94, 108, 108), C(112, 126, 122), C(130, 142, 134)), up < 1f || split < 0.6f ? 0.72f : up > 4.3f ? 1.13f : 1f);
        }

        private static Color RubbleAt(int x, int y)
        {
            Stone stone = Scatter(x, y, 4, 4, 40);
            if (stone.edge < 0.12f)
                return Ramp(Hash(x, y, 43), C(42, 50, 44), C(58, 72, 50));
            float light = 0.45f + (stone.y - stone.x) * 0.5f + (stone.tone - 0.5f) * 0.3f + (Hash(x, y, 44) - 0.5f) * 0.25f;
            return Ramp(light, C(74, 84, 84), C(98, 110, 106), C(122, 134, 126), C(148, 158, 146));
        }

        private static Color BasaltAt(int x, int y)
        {
            Stone column = Scatter(x, y + 8f * Hash(x / 8, 0, 48), 4, 2, 45, 0.5f);
            float light = Cloud(x, y, 6, 46) * 0.7f + column.tone * 0.3f;
            return Shade(Ramp(light, C(34, 38, 46), C(44, 50, 58), C(56, 64, 70), C(70, 80, 84)), column.edge < 0.1f ? 0.6f : column.x < -0.3f ? 1.2f : 1f);
        }

        private static Color BarkAt(int x, int y)
        {
            float warp = x + 2f * Mathf.Sin(y * Mathf.PI / 16f) + 1.5f * (Noise(x / 8f, y / 8f, 4, 4, 60) - 0.5f);
            float ridge = Mathf.Abs(Mathf.Repeat(warp, 5.334f) / 5.334f - 0.5f) * 2f;
            int strip = Wrap(Mathf.FloorToInt(warp / 5.334f), 6);
            bool gap = Wrap(y + (int)(Hash(strip, 1, 61) * 32f), 16) < 1;
            if (ridge > 0.86f && Hash(strip, y / 7, 62) > 0.86f)
                return C(226, 148, 52);
            return Shade(Ramp(1f - ridge + (Cloud(x, y, 8, 63) - 0.5f) * 0.6f, C(50, 32, 24), C(78, 50, 34), C(108, 71, 46), C(136, 93, 60)), gap ? 0.7f : 1f);
        }

        private static Color RingsAt(int x, int y)
        {
            float dx = x - 15.5f, dy = y - 15.5f, away = Mathf.Sqrt(dx * dx + dy * dy) + (Noise(x / 8f, y / 8f, 4, 4, 70) - 0.5f) * 2.5f;
            if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) > 13f)
                return Shade(BarkAt(x, y), 0.85f);
            if (away < 2.6f)
                return C(232, 150, 64);
            return Ramp(Mathf.Repeat(away, 3.2f) / 3.2f * 0.8f + Hash(x, y, 72) * 0.25f, C(206, 156, 98), C(188, 134, 80), C(156, 104, 62));
        }

        private static Color BoardAt(int x, int y, int boards, int seed)
        {
            int high = 32 / boards, board = y / high, up = y % high;
            float grain = Noise((x + board * 11) / 8f, y * 1.3f, 4, 64, seed) * 0.6f + Noise((x + board * 5) / 3.2f, y / 1f, 10, 32, seed + 1) * 0.4f;
            int end = (int)(Hash(board, 7, seed) * 32f);
            Color color = Ramp(grain * 0.75f + Hash(board, 3, seed) * 0.3f, C(126, 84, 50), C(150, 103, 62), C(172, 122, 76), C(192, 142, 92));
            return Shade(color, up == 0 ? 0.55f : boards > 1 && x == end ? 0.62f : up == high - 1 ? 1.1f : 1f);
        }

        private static Color OreAt(int x, int y, int seed, Color main, Color bright, Color rim)
        {
            Stone lump = Scatter(x, y, 4, 4, seed, 0.7f);
            float big = 0.12f + lump.tone * 0.3f, edge = lump.near + (Hash(x, y, seed + 5) - 0.5f) * 0.05f;
            if (lump.tone < 0.3f || edge > big + 0.1f)
                return ShaleAt(x, y);
            if (edge > big)
                return Color.Lerp(rim, Shade(ShaleAt(x, y), 0.6f), 0.45f);
            return lump.y - lump.x > 0.12f ? bright : lump.y - lump.x < -0.14f ? Shade(main, 0.72f) : main;
        }

        private static Color EmberAt(int x, int y)
        {
            float vein = Mathf.Abs(Noise(x / 8f, y / 8f, 4, 4, 121) - 0.5f) * (0.7f + Noise(x / 4f, y / 4f, 8, 8, 122));
            if (vein < 0.03f)
                return C(255, 196, 92);
            if (vein < 0.065f)
                return C(232, 106, 38);
            return vein < 0.13f ? C(48, 38, 38) : Shade(ShaleAt(x, y), 0.8f);
        }

        private static Color SunstoneAt(int x, int y)
        {
            Stone gem = Scatter(x, y, 3, 3, 111, 0.55f);
            float dx = gem.x * 10.7f, dy = gem.y * 10.7f, lean = (gem.tone - 0.5f) * 1.2f, across = Mathf.Abs(dx - dy * lean) * 1.5f + Mathf.Abs(dy) * 0.75f, big = 2.6f + gem.tone * 2.2f;
            if (across > big + 1.2f)
                return Shade(ShaleAt(x, y), 0.9f);
            if (across > big)
                return C(92, 58, 34);
            return dx - dy * lean < -0.4f ? C(255, 236, 150) : dy > 0f ? C(250, 190, 70) : C(214, 134, 44);
        }

        private static Color ClayAt(int x, int y)
        {
            Stone lump = Scatter(x, y, 4, 4, 125, 0.5f);
            return Shade(Ramp(Cloud(x, y, 6, 128) * 0.6f + lump.tone * 0.45f, C(112, 82, 66), C(136, 101, 80), C(158, 121, 96), C(178, 142, 114)), lump.edge < 0.1f ? 0.62f : lump.y > 0.25f ? 1.1f : 1f);
        }

        private static Color KilnAt(int x, int y, bool burning)
        {
            float dx = (x - 15.5f) / 10f, dy = (y - 5f) / 16f, arch = dy < 0f ? Mathf.Max(Mathf.Abs(dx), y < 3 ? 2f : 0f) : Mathf.Sqrt(dx * dx + dy * dy);
            if (arch > 1.28f)
                return ClayAt(x, y);
            if (arch > 1f)
                return Ramp(Hash(x / 3, y / 3, 129) * 0.6f + Hash(x, y, 127) * 0.4f, C(80, 88, 84), C(106, 114, 106), C(132, 138, 126));
            if (!burning)
                return y < 7 ? Ramp(Hash(x, y, 126), C(50, 42, 40), C(84, 72, 66)) : Shade(C(38, 28, 28), 1f - dy * 0.5f);
            return Ramp(1.1f - dy * 0.95f - Mathf.Abs(dx) * 0.4f + (Noise(x / 3.2f, y / 5.334f, 10, 6, 124) - 0.5f) * 0.9f, C(72, 26, 22), C(188, 62, 26), C(246, 138, 42), C(255, 206, 98), C(255, 244, 190));
        }

        private static Color CrateAt(int x, int y, bool top)
        {
            int rim = Mathf.Min(Mathf.Min(x, 31 - x), Mathf.Min(y, 31 - y));
            if (rim < 4)
                return Shade(BarkAt(y, x), rim == 3 ? 0.6f : rim == 0 ? 0.85f : 1.15f);
            if (!top && y > 18 && y < 21)
                return C(44, 30, 24);
            float away = Mathf.Abs(x - 15.5f) + Mathf.Abs(y - 19.5f);
            if (!top && away < 5f)
                return away < 2.2f ? C(120, 236, 204) : away < 3.4f ? C(38, 140, 124) : C(206, 150, 74);
            // woven strips
            bool over = (x / 4 + y / 4) % 2 == 0;
            int part = over ? y % 4 : x % 4;
            return Shade(Ramp(Hash(over ? x / 2 : x, over ? y : y / 2, 133) * 0.5f + 0.25f, C(150, 108, 62), C(176, 132, 78), C(200, 158, 98)), part == 0 ? 0.55f : part == 3 ? 1.06f : 0.92f);
        }

        private static Color DoorAt(int x, int y, bool top)
        {
            int rim = Mathf.Min(x, 31 - x);
            if (top)
                rim = Mathf.Min(rim, 31 - y);
            if (rim < 3)
                return Shade(BarkAt(x, y), rim == 2 ? 0.6f : 1.15f);
            if (top)
            {
                float dx = x - 15.5f, dy = y - 14f, away = Mathf.Sqrt(dx * dx + dy * dy);
                if (away < 7f)
                    return Mathf.Abs(dx) < 0.7f || Mathf.Abs(dy) < 0.6f ? C(96, 62, 42) : Ramp(Cloud(x, y, 6, 145) * 0.5f + (dy - dx) * 0.05f + 0.3f, C(34, 110, 104), C(62, 166, 148), C(140, 224, 198));
                if (away < 9f)
                    return C(104, 68, 44);
            }
            else
            {
                if (y > 23 && y < 29 && x > 24 && x < 28)
                    return C(226, 166, 78);
                if (y > 4 && y < 9)
                    return Ramp(Hash(x, y, 146) * 0.4f + (y == 8 ? 0.6f : 0.1f), C(70, 84, 80), C(104, 120, 112), C(140, 156, 144));
            }
            return Shade(BoardAt(y, x, 4, 147), 0.82f);
        }

        private static Color StrawAt(int x, int y)
        {
            float strand = Noise(x * 1f, y / 8f + Hash(x, 1, 200), 32, 4, 201) * 0.6f + Noise(x / 2f, y / 4f, 16, 8, 202) * 0.4f;
            Color color = Ramp(strand * 1.3f - 0.15f, C(112, 86, 40), C(148, 117, 56), C(182, 148, 74), C(212, 180, 100));
            return Shade(color, y % 16 == 3 ? 0.55f : y % 16 == 4 ? 1.1f : 1f);
        }

        private static Color32[] Leaves()
        {
            Color[] pixels = new Color[Size * Size];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = Ramp(Hash(i % Size, i / Size, 90), C(20, 40, 26), C(30, 56, 32));
            for (int leaf = 0; leaf < 64; leaf++)
            {
                float cx = Hash(leaf, 1, 91) * 32f, cy = Hash(leaf, 2, 91) * 32f, angle = Hash(leaf, 3, 91) * Mathf.PI * 2f, tone = Hash(leaf, 4, 91) * 0.4f + leaf / 64f * 0.45f;
                float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                for (int y = -6; y <= 6; y++)
                    for (int x = -6; x <= 6; x++)
                    {
                        float along = (x * cos + y * sin) / 5f, side = (-x * sin + y * cos) / 2.3f, half = (1f - along * along) * (1f - along * 0.35f);
                        if (Mathf.Abs(along) > 1f || Mathf.Abs(side) > half)
                            continue;
                        float light = tone + (Mathf.Abs(side) < 0.25f ? 0.22f : side * cos > 0f ? 0.08f : -0.12f);
                        pixels[Wrap((int)cy + y, Size) * Size + Wrap((int)cx + x, Size)] = Ramp(light, C(34, 66, 36), C(50, 92, 44), C(74, 120, 54), C(110, 152, 68), C(160, 190, 96));
                    }
            }
            return Array.ConvertAll(pixels, color => (Color32)color);
        }

        private static Color32[] CracksAt(int stage)
        {
            float[] depth = new float[Size * Size];
            for (int arm = 0; arm < 7; arm++)
            {
                float angle = arm * 0.9f + Hash(arm, 1, 220) * 0.6f, x = 16f, y = 16f, length = (stage + 1f) / CrackStages * (12f + Hash(arm, 2, 220) * 10f);
                for (float step = 0f; step < length; step += 0.5f)
                {
                    angle += (Hash(arm, (int)step, 221) - 0.5f) * 0.5f;
                    x += Mathf.Cos(angle) * 0.5f;
                    y += Mathf.Sin(angle) * 0.5f;
                    int px = (int)x, py = (int)y;
                    if (px < 0 || py < 0 || px >= Size || py >= Size)
                        break;
                    depth[py * Size + px] = 1f;
                    if (step < length * 0.45f && px + 1 < Size)
                        depth[py * Size + px + 1] = 1f;
                }
            }
            return Tile((x, y) =>
            {
                if (depth[y * Size + x] > 0f)
                    return new Color(0.06f, 0.05f, 0.05f, 0.85f);
                bool lip = y < Size - 1 && depth[(y + 1) * Size + x] > 0f;
                return new Color(0.95f, 0.95f, 0.85f, lip ? 0.3f : 0f);
            });
        }
        #endregion

        #region Items
        /// <summary>One item picture. It has hard edges, because the model in the hand is cut out along them.</summary>
        private sealed class Canvas
        {
            private readonly Color[] pixels = new Color[Size * Size];
            private static readonly (Color light, Color dark)[] metals =
            {
                (C(206, 158, 102), C(126, 84, 50)), (C(138, 150, 144), C(62, 72, 74)), (C(246, 170, 104), C(158, 78, 44)), (C(224, 226, 214), C(122, 128, 126)), (C(255, 226, 124), C(206, 122, 42))
            };
            private static readonly (Color light, Color dark) wood = (C(160, 110, 68), C(88, 56, 38)), cord = (C(214, 196, 150), C(146, 122, 84)), hide = (C(178, 132, 88), C(110, 74, 48)), steel = (C(212, 216, 204), C(110, 118, 116));

            public Canvas(VbItem item)
            {
                if (item.tool != VbTool.None)
                    DrawTool(item.tool, metals[item.tier]);
                else if (item.wear != VbWear.None)
                    Armour(item.wear, item.tier == 0 ? hide : metals[item.tier + 1]);
                else
                    Thing(item.id);
            }

            private void DrawTool(VbTool tool, (Color, Color) metal)
            {
                switch (tool)
                {
                    case VbTool.Pick:
                        Line(5, 5, 22, 22, 1.6f, 1.6f, wood);
                        // one long thorn that bends over the top and a short blunt end
                        Line(21, 23, 27, 17, 2.8f, 2.4f, metal);
                        Line(27, 17, 28.5f, 8, 2.4f, 0.5f, metal);
                        Line(21, 23, 15, 27, 2.8f, 2.2f, metal);
                        Line(19, 19, 23, 23, 2.3f, 2.3f, cord);
                        break;
                    case VbTool.Axe:
                        Line(5, 5, 25, 25, 1.6f, 1.6f, wood);
                        Shape(metal, 17, 23, 23, 17, 30, 15, 30.5f, 21, 28, 27, 22, 30.5f, 16, 30);
                        Line(18, 18, 21, 21, 2.3f, 2.3f, cord);
                        break;
                    case VbTool.Spade:
                        Line(4, 4, 20, 20, 1.6f, 1.6f, wood);
                        Shape(metal, 16, 21, 21, 16, 27, 19, 30, 30, 19, 27);
                        Line(19, 19, 27, 27, 0.8f, 0.5f, (metal.Item1, metal.Item1));
                        break;
                    default:
                        Line(4, 4, 10, 10, 1.7f, 1.7f, wood);
                        Line(6.5f, 13.5f, 13.5f, 6.5f, 1.3f, 1.3f, cord);
                        // a leaf shaped blade
                        Shape(metal, 9, 12, 12, 9, 22, 13, 29, 20, 30, 30, 20, 29, 13, 22);
                        Line(11, 11, 27, 27, 0.8f, 0.4f, (metal.Item2, metal.Item2));
                        break;
                }
            }

            private void Armour(VbWear wear, (Color light, Color dark) cloth)
            {
                switch (wear)
                {
                    case VbWear.Head:
                        Shape(cloth, 4, 7, 6, 20, 12, 27, 20, 27, 26, 20, 28, 7, 22, 4, 20, 14, 12, 14, 10, 4);
                        Line(16, 27, 16, 17, 1.2f, 0.9f, (cloth.dark, cloth.dark));
                        Ball(16, 20, 2, 2, 0, (C(150, 240, 214), C(40, 140, 124)));
                        break;
                    case VbWear.Chest:
                        Shape(cloth, 3, 22, 9, 28, 13, 25, 19, 25, 23, 28, 29, 22, 25, 16, 25, 3, 7, 3, 7, 16);
                        Line(8, 12, 24, 12, 1f, 1f, (cloth.dark, cloth.dark));
                        Line(16, 24, 16, 4, 0.7f, 0.7f, (cloth.dark, cloth.dark));
                        Ball(16, 12, 2, 2, 0, cord);
                        break;
                    default:
                        for (int side = 0; side < 2; side++)
                        {
                            float x = side * 15f;
                            Shape(cloth, x + 3, 5, x + 2, 24, x + 7, 28, x + 13, 25, x + 12, 5);
                            Line(x + 3, 10, x + 12, 10, 1f, 1f, cord);
                            Line(x + 3, 20, x + 12, 20, 1f, 1f, cord);
                        }
                        break;
                }
            }

            private void Thing(ushort id)
            {
                (Color, Color) copper = metals[2], iron = (C(220, 200, 188), C(136, 92, 78)), cream = (C(244, 234, 206), C(182, 162, 124));
                switch (id)
                {
                    case VbData.Torch:
                        Line(9, 3, 16, 18, 2f, 2.2f, wood);
                        Ball(18, 22, 6, 7.5f, -0.3f, (C(252, 168, 60), C(226, 92, 34)));
                        Ball(17.5f, 20.5f, 3, 4, -0.3f, (C(255, 246, 196), C(255, 204, 92)));
                        break;
                    case VbData.Ladder:
                        for (int rung = 0; rung < 4; rung++)
                            Line(7, 6 + rung * 7, 25, 5 + rung * 7 + rung % 2 * 2, 1.4f, 1.4f, wood);
                        Line(8, 2, 9, 30, 1.9f, 1.7f, wood);
                        Line(24, 2, 23, 30, 1.9f, 1.7f, wood);
                        for (int rung = 0; rung < 4; rung++)
                        {
                            Ball(8.5f, 6 + rung * 7, 2.2f, 1.2f, 0.4f, cord);
                            Ball(23.5f, 6 + rung * 7, 2.2f, 1.2f, -0.4f, cord);
                        }
                        break;
                    case VbData.Door:
                        Shape(wood, 8, 1, 8, 27, 12, 31, 20, 31, 24, 27, 24, 1);
                        Shape((C(192, 142, 92), C(132, 90, 56)), 10, 3, 10, 26, 13, 29, 19, 29, 22, 26, 22, 3);
                        Ball(16, 22, 4, 4, 0, (C(150, 232, 206), C(40, 130, 118)));
                        Ball(20.5f, 13, 1.3f, 1.3f, 0, cord);
                        break;
                    case VbData.Stick:
                        Line(5, 4, 17, 15, 1.9f, 1.7f, wood);
                        Line(17, 15, 27, 28, 1.7f, 1.2f, wood);
                        Line(16, 15, 11, 21, 1.2f, 0.9f, wood);
                        Ball(10, 22, 2.6f, 1.5f, 0.9f, (C(144, 186, 84), C(70, 112, 50)));
                        break;
                    case VbData.Ember:
                        Shape((C(104, 78, 70), C(40, 30, 32)), 5, 9, 11, 4, 22, 5, 28, 13, 24, 24, 14, 27, 6, 20);
                        Line(10, 9, 15, 15, 1.3f, 1.5f, (C(255, 214, 120), C(238, 116, 40)));
                        Line(15, 15, 13, 23, 1.4f, 0.8f, (C(255, 214, 120), C(238, 116, 40)));
                        Line(15, 15, 24, 14, 1.4f, 0.8f, (C(255, 214, 120), C(238, 116, 40)));
                        break;
                    case VbData.Flint:
                        Shape((C(142, 154, 150), C(56, 64, 70)), 6, 6, 15, 4, 25, 13, 27, 28, 16, 23, 8, 15);
                        Line(13, 7, 25, 25, 0.6f, 0.9f, (C(188, 198, 190), C(150, 162, 156)));
                        break;
                    case VbData.RawCopper: Lumps(copper, (C(104, 190, 166), C(48, 124, 108))); break;
                    case VbData.RawIron: Lumps(iron, (C(168, 104, 80), C(110, 60, 46))); break;
                    case VbData.CopperBar: Bar(copper); break;
                    case VbData.IronBar: Bar(steel); break;
                    case VbData.Sunstone:
                        Shape((C(255, 232, 140), C(222, 136, 44)), 11, 3, 21, 4, 24, 17, 17, 30, 9, 18);
                        Shape((C(255, 250, 208), C(255, 222, 122)), 11, 3, 15, 5, 16, 17, 17, 30, 9, 18);
                        Shape((C(250, 190, 76), C(190, 104, 40)), 21, 4, 27, 3, 29, 10, 24, 17);
                        Shape((C(255, 232, 140), C(222, 136, 44)), 3, 4, 9, 2, 10, 11, 6, 15);
                        break;
                    case VbData.Hide:
                        Shape(hide, 3, 5, 8, 9, 7, 18, 2, 26, 9, 25, 15, 29, 22, 25, 30, 27, 25, 18, 26, 9, 29, 3, 21, 6, 15, 3, 10, 6);
                        Shape((C(206, 166, 118), C(156, 114, 76)), 11, 11, 11, 20, 16, 23, 22, 20, 21, 11, 16, 9);
                        break;
                    case VbData.RawMeat: Meat((C(232, 128, 116), C(168, 62, 68)), (C(250, 214, 194), C(220, 160, 146))); break;
                    case VbData.RoastMeat: Meat((C(196, 122, 66), C(112, 60, 36)), (C(232, 184, 118), C(176, 118, 68))); break;
                    case VbData.Tuft:
                        Ball(11, 13, 7, 6, 0, cream);
                        Ball(21, 14, 7, 6.5f, 0, cream);
                        Ball(16, 20, 7.5f, 6.5f, 0, cream);
                        Line(13, 12, 18, 15, 0.8f, 0.6f, (C(198, 182, 146), C(198, 182, 146)));
                        Line(18, 21, 22, 19, 0.8f, 0.6f, (C(198, 182, 146), C(198, 182, 146)));
                        break;
                    case VbData.Truffle:
                        Ball(15, 14, 11, 9.5f, 0.2f, (C(142, 104, 84), C(64, 42, 40)));
                        Ball(21, 20, 6, 5, 0.2f, (C(160, 120, 96), C(84, 56, 50)));
                        for (int spot = 0; spot < 9; spot++)
                            Ball(7 + Hash(spot, 1, 230) * 17f, 8 + Hash(spot, 2, 230) * 13f, 1.2f, 1f, 0f, (C(206, 172, 138), C(170, 134, 106)));
                        break;
                    case VbData.Stew:
                        Shape(wood, 3, 17, 6, 8, 12, 3, 20, 3, 26, 8, 29, 17);
                        Ball(16, 17.5f, 13, 4.5f, 0, (C(190, 136, 86), C(120, 78, 48)));
                        Ball(16, 18, 10.5f, 3.2f, 0, (C(204, 130, 62), C(160, 88, 42)));
                        Ball(12, 18.5f, 2.6f, 1.6f, 0, (C(142, 104, 84), C(84, 56, 50)));
                        Ball(19, 18, 2.4f, 1.5f, 0, (C(232, 184, 118), C(176, 118, 68)));
                        Line(15, 24, 17, 30, 0.9f, 0.5f, (C(236, 234, 220), C(236, 234, 220)));
                        break;
                    case VbData.BlastPowder:
                        Shape((C(128, 118, 112), C(56, 50, 54)), 3, 5, 9, 12, 14, 19, 18, 18, 24, 11, 29, 5, 22, 3, 9, 3);
                        for (int spark = 0; spark < 14; spark++)
                            Ball(7 + Hash(spark, 1, 231) * 18f, 4 + Hash(spark, 2, 231) * 9f, 0.8f, 0.8f, 0f, spark % 2 == 0 ? (C(255, 190, 88), C(238, 116, 40)) : (C(214, 204, 176), C(184, 164, 124)));
                        break;
                    case VbData.Thorn:
                        Line(5, 5, 20, 20, 2.1f, 1.7f, (C(126, 156, 84), C(62, 92, 50)));
                        Line(18, 18, 30, 30, 3.2f, 0.3f, (C(236, 222, 180), C(150, 116, 78)));
                        Line(9, 9, 4, 13, 1.5f, 0.5f, (C(168, 200, 104), C(84, 124, 60)));
                        Line(9, 9, 13, 4, 1.5f, 0.5f, (C(168, 200, 104), C(84, 124, 60)));
                        break;
                    case VbData.Bucket: Pail(null); break;
                    case VbData.WaterBucket: Pail((C(122, 214, 194), C(30, 126, 124))); break;
                    case VbData.MagmaBucket: Pail((C(255, 220, 120), C(226, 92, 34))); break;
                    case VbData.Berries:
                        Line(16, 29, 15, 20, 1f, 0.8f, wood);
                        Line(16, 26, 23, 19, 0.9f, 0.7f, wood);
                        Ball(22, 27, 5, 2.4f, 0.3f, (C(144, 186, 84), C(70, 112, 50)));
                        Ball(10, 15, 5, 5, 0, (C(178, 110, 206), C(88, 42, 118)));
                        Ball(22, 15, 5, 5, 0, (C(178, 110, 206), C(88, 42, 118)));
                        Ball(16, 8, 5.5f, 5.5f, 0, (C(206, 132, 224), C(104, 50, 134)));
                        break;
                    case VbData.Slinger:
                        Line(5, 4, 15, 16, 2f, 2.1f, wood);
                        Line(15, 16, 13, 29, 2f, 1.4f, wood);
                        Line(15, 16, 28, 17, 2f, 1.4f, wood);
                        Line(13, 28, 25, 27, 0.8f, 1f, cord);
                        Line(27, 17, 25, 27, 0.8f, 1f, cord);
                        Ball(24.5f, 26.5f, 2.8f, 2.8f, 0, hide);
                        break;
                    case VbData.AncientHeart:
                        // a knotted seed with light in its cracks
                        Ball(16, 15, 11, 12, 0, (C(126, 84, 62), C(52, 32, 32)));
                        Line(16, 26, 12, 31, 1.6f, 0.8f, wood);
                        Line(17, 26, 22, 30, 1.6f, 0.8f, wood);
                        Ball(16, 14, 5, 6, 0, (C(222, 255, 236), C(44, 176, 152)));
                        Line(16, 20, 18, 25, 1.1f, 0.6f, (C(110, 232, 200), C(44, 176, 152)));
                        Line(20, 12, 25, 10, 1.1f, 0.6f, (C(110, 232, 200), C(44, 176, 152)));
                        Line(12, 11, 7, 8, 1.1f, 0.6f, (C(110, 232, 200), C(44, 176, 152)));
                        break;
                }
            }

            private void Lumps((Color, Color) main, (Color, Color) rim)
            {
                Ball(11, 11, 8, 7, 0.3f, main);
                Ball(21, 13, 7.5f, 8, -0.2f, main);
                Ball(15, 20, 7.5f, 6.5f, 0.1f, main);
                Ball(21, 20, 2.6f, 2, 0.4f, rim);
                Ball(9, 9, 2.4f, 1.8f, 0f, rim);
                Ball(18, 9, 1.8f, 1.5f, 0f, rim);
            }

            private void Bar((Color light, Color dark) metal)
            {
                // two cast rods that are tied together
                Line(6, 13, 21, 26, 3.4f, 3.4f, metal);
                Line(11, 6, 26, 19, 3.4f, 3.4f, metal);
                Ball(21.5f, 26.5f, 2, 2, 0, (metal.light, metal.light));
                Ball(26.5f, 19.5f, 2, 2, 0, (metal.light, metal.light));
                Line(11, 20.5f, 19, 11, 1.3f, 1.3f, cord);
            }

            private void Meat((Color, Color) flesh, (Color, Color) fat)
            {
                Shape(flesh, 4, 9, 9, 4, 19, 4, 27, 11, 29, 21, 24, 27, 16, 24, 11, 19, 5, 17);
                Line(10, 6, 21, 7, 0.9f, 0.9f, fat);
                Line(21, 7, 27, 15, 0.9f, 0.9f, fat);
                Ball(21, 20, 3.6f, 3, 0.5f, (C(248, 238, 214), C(196, 176, 140)));
                Line(10, 12, 16, 16, 0.9f, 0.6f, fat);
            }

            private void Pail((Color, Color)? inside)
            {
                Line(5, 20, 9, 29, 0.9f, 0.9f, cord);
                Line(9, 29, 23, 29, 0.9f, 0.9f, cord);
                Line(23, 29, 27, 20, 0.9f, 0.9f, cord);
                Shape(steel, 4, 20, 8, 3, 24, 3, 28, 20);
                Line(6.5f, 11, 25.5f, 11, 0.9f, 0.9f, wood);
                Ball(16, 20, 12.5f, 4.2f, 0, steel);
                Ball(16, 20, 10.5f, 3, 0, inside ?? (C(70, 78, 78), C(40, 46, 48)));
            }

            private void Put(int x, int y, float light, (Color light, Color dark) colors)
            {
                if (x >= 0 && y >= 0 && x < Size && y < Size)
                    pixels[y * Size + x] = Ramp(light + (Hash(x, y, 240) - 0.5f) * 0.16f, colors.dark, Color.Lerp(colors.dark, colors.light, 0.55f), colors.light);
            }

            private void Line(float x0, float y0, float x1, float y1, float from, float to, (Color light, Color dark) colors)
            {
                float dx = x1 - x0, dy = y1 - y0, length = Mathf.Sqrt(dx * dx + dy * dy);
                dx /= length;
                dy /= length;
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float px = x + 0.5f - x0, py = y + 0.5f - y0, along = Mathf.Clamp(px * dx + py * dy, 0f, length), wide = Mathf.Lerp(from, to, along / length);
                        float ox = px - dx * along, oy = py - dy * along;
                        if (ox * ox + oy * oy <= wide * wide)
                            Put(x, y, 0.5f + (oy - ox) / wide * 0.45f, colors);
                    }
            }

            private void Ball(float cx, float cy, float wide, float high, float turn, (Color light, Color dark) colors)
            {
                float cos = Mathf.Cos(turn), sin = Mathf.Sin(turn);
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float px = x + 0.5f - cx, py = y + 0.5f - cy, a = (px * cos + py * sin) / wide, b = (-px * sin + py * cos) / high;
                        if (a * a + b * b <= 1f)
                            Put(x, y, 0.55f + (b - a) * 0.5f, colors);
                    }
            }

            private void Shape((Color light, Color dark) colors, params float[] points)
            {
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f, edge = 99f, lit = 0f;
                        bool inside = false;
                        for (int i = 0, j = points.Length - 2; i < points.Length; j = i, i += 2)
                        {
                            float ax = points[j], ay = points[j + 1], bx = points[i], by = points[i + 1];
                            if (ay > py != by > py && px < (bx - ax) * (py - ay) / (by - ay) + ax)
                                inside = !inside;
                            float dx = bx - ax, dy = by - ay, along = Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy));
                            float ox = ax + dx * along - px, oy = ay + dy * along - py, away = Mathf.Sqrt(ox * ox + oy * oy);
                            if (away < edge)
                            {
                                edge = away;
                                lit = (oy - ox) / Mathf.Max(away, 0.01f);
                            }
                        }
                        if (inside)
                            Put(x, y, 0.5f + (py - px) * 0.008f + lit * 0.4f * Mathf.Clamp01(1f - edge / 3f), colors);
                    }
            }

            public Color32[] Done()
            {
                Color32[] done = new Color32[pixels.Length];
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                    {
                        Color color = pixels[y * Size + x];
                        if (color.a > 0f)
                        {
                            done[y * Size + x] = color;
                            continue;
                        }
                        foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                            if (x + dx >= 0 && y + dy >= 0 && x + dx < Size && y + dy < Size && pixels[(y + dy) * Size + x + dx].a > 0f)
                            {
                                Color near = Shade(pixels[(y + dy) * Size + x + dx], 0.34f);
                                done[y * Size + x] = new Color(near.r, near.g, near.b, 1f);
                                break;
                            }
                    }
                // Mipmaps mix in what is next to the picture
                for (int pass = 0; pass < 6; pass++)
                {
                    Color32[] before = (Color32[])done.Clone();
                    for (int i = 0; i < done.Length; i++)
                        if (before[i].a == 0 && before[i].r + before[i].g + before[i].b == 0)
                            foreach (int step in new[] { 1, -1, Size, -Size })
                                if (i + step >= 0 && i + step < done.Length && before[i + step].r + before[i + step].g + before[i + step].b > 0)
                                {
                                    done[i] = new Color32(before[i + step].r, before[i + step].g, before[i + step].b, 0);
                                    break;
                                }
                }
                return done;
            }
        }
        #endregion
    }
}
