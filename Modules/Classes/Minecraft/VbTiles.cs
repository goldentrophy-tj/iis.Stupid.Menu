/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/VbTiles.cs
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
using iiMenu.Core;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using MenuAssets = iiMenu.Libraries.Core.Assets;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Minecraft
{
    /// <summary>Every tile and item picture of Minecraft. All of them are layers of one texture array: first the cells of blocks.png, then those of items.png and of the other pages.</summary>
    public static class VbTiles
    {
        public const int Size = 16;
        private const int Wide = 16, High = 8, Items = Wide * High;
        /// <summary>Where the 256 cells of each page start. Every one is a picture of 256x256 with tiles and items.</summary>
        internal const int Ores = 256, Redstone = 512, Plants = 768, Mechanics = 1024, Mechanics2 = 1280, Nether = 1536, End = 1792, Layers = 2048;

        // Cells are counted from the top left, 16 in a row
        internal const int Loam = 0, Moss = 1, MossSide = 2, Shale = 3, Rubble = 4, Basalt = 5, Silt = 6, Bark = 7, Rings = 8, Planks = 9, Fronds = 10, Glass = 11, Brick = 12, ThatchSide = 13, ThatchTop = 14,
            Copper = 16, Iron = 17, EmberSeam = 18, Sunstone = 19,
            BenchTop = 32, BenchFront = 33, BenchSide = 34, KilnFront = 35, KilnLit = 36, KilnSide = 37, KilnTop = 38, CrateSide = 39, CrateTop = 40, KegSide = 41, KegTop = 42, CapTop = 43, CapSide = 44,
            DoorTop = 48, DoorBottom = 49, BedTop = 50, BedSide = 51, TorchStick = 52, Water = 53, Magma = 54, Ladder = 55, Latch = 56, BedFootTop = 57, BedFootSide = 58, BedHeadEnd = 59, BedFootEnd = 60, BedLeg = 61, BedUnder = 62, CrateIn = 63,
            Cracks = 64, CrackStages = 10;
        // In items.png materials start at cell 0 in the order of their ids, and tools and armour have one row for each tier
        private const int FirstTool = 32, FirstArmour = 40, FlatBlocks = 112;

        // The parts of hud.png in pixels from the top left: column, row, width, height
        internal static readonly RectInt Hotbar = new RectInt(0, 0, 182, 22), Selected = new RectInt(184, 0, 24, 23), OffHand = new RectInt(210, 0, 29, 24),
            XpBack = new RectInt(0, 24, 182, 5), Xp = new RectInt(0, 30, 182, 5), BossBack = new RectInt(0, 36, 182, 5), Boss = new RectInt(0, 42, 182, 5),
            UseBack = new RectInt(184, 26, 16, 4), Use = new RectInt(184, 32, 16, 4), White = new RectInt(202, 26, 4, 4),
            HeartBack = new RectInt(0, 48, 9, 9), HeartBackBlink = new RectInt(10, 48, 9, 9), Heart = new RectInt(20, 48, 9, 9), HeartHalf = new RectInt(30, 48, 9, 9), HeartBlink = new RectInt(40, 48, 9, 9), HeartHalfBlink = new RectInt(50, 48, 9, 9),
            FoodBack = new RectInt(60, 48, 9, 9), Food = new RectInt(70, 48, 9, 9), FoodHalf = new RectInt(80, 48, 9, 9), ArmourBack = new RectInt(90, 48, 9, 9), Armour = new RectInt(100, 48, 9, 9), ArmourHalf = new RectInt(110, 48, 9, 9),
            Bubble = new RectInt(120, 48, 9, 9), BubblePop = new RectInt(130, 48, 9, 9),
            Window = new RectInt(0, 60, 32, 32), Tooltip = new RectInt(34, 60, 32, 32), Slot = new RectInt(68, 60, 18, 18), BigSlot = new RectInt(88, 60, 26, 26), Recipe = new RectInt(116, 60, 25, 25), RecipeMissing = new RectInt(143, 60, 25, 25),
            NoHood = new RectInt(170, 60, 16, 16), NoVest = new RectInt(188, 60, 16, 16), NoBracers = new RectInt(206, 60, 16, 16), NoShield = new RectInt(224, 60, 16, 16),
            Button = new RectInt(0, 94, 20, 20), ButtonHover = new RectInt(22, 94, 20, 20), ButtonOff = new RectInt(44, 94, 20, 20),
            PageBack = new RectInt(66, 94, 12, 17), PageBackHover = new RectInt(80, 94, 12, 17), PageNext = new RectInt(94, 94, 12, 17), PageNextHover = new RectInt(108, 94, 12, 17),
            Arrow = new RectInt(122, 94, 24, 17), ArrowFull = new RectInt(148, 94, 24, 17), ArrowSmall = new RectInt(174, 94, 16, 13), Flame = new RectInt(192, 94, 14, 14), FlameFull = new RectInt(208, 94, 14, 14),
            Portrait = new RectInt(0, 116, 51, 72), Book = new RectInt(54, 116, 32, 32),
            TabTop = new RectInt(88, 116, 26, 32), TabTopOn = new RectInt(116, 116, 26, 32), TabLow = new RectInt(144, 116, 26, 32), TabLowOn = new RectInt(172, 116, 26, 32),
            TabTopLeft = new RectInt(88, 150, 26, 32), TabTopRight = new RectInt(116, 150, 26, 32), TabLowLeft = new RectInt(144, 150, 26, 32), TabLowRight = new RectInt(172, 150, 26, 32),
            Scroller = new RectInt(200, 116, 12, 15), ScrollerOff = new RectInt(214, 116, 12, 15), Destroy = new RectInt(228, 116, 18, 18), Search = new RectInt(200, 150, 16, 16),
            Offer = new RectInt(0, 190, 108, 19), OfferOff = new RectInt(0, 210, 108, 19), OfferHover = new RectInt(0, 230, 108, 19),
            Level1 = new RectInt(110, 190, 16, 16), Level2 = new RectInt(128, 190, 16, 16), Level3 = new RectInt(146, 190, 16, 16), Level1Off = new RectInt(110, 208, 16, 16), Level2Off = new RectInt(128, 208, 16, 16), Level3Off = new RectInt(146, 208, 16, 16),
            NoArrow = new RectInt(164, 190, 28, 21), Hammer = new RectInt(194, 190, 30, 30), NoLapis = new RectInt(226, 190, 16, 16), TableBook = new RectInt(226, 208, 30, 22), Plus = new RectInt(194, 222, 13, 13), Runes = new RectInt(110, 238, 104, 16),
            Coil = new RectInt(210, 26, 27, 20), Heater = new RectInt(210, 48, 20, 6), BrewFuel = new RectInt(232, 48, 18, 4), Brew = new RectInt(201, 31, 9, 28), BrewBack = new RectInt(78, 150, 9, 28), NoPowder = new RectInt(239, 26, 16, 16), NoBottle = new RectInt(200, 168, 16, 16),
            Pipes = new RectInt(224, 78, 29, 25), BubblesBack = new RectInt(218, 150, 12, 29), Bubbles = new RectInt(232, 150, 12, 29), EffectFrame = new RectInt(52, 150, 24, 24), EffectPlate = new RectInt(52, 176, 12, 12);
        internal const int HudSize = 256;
        private const string HudFile = "Images/Mods/Minecraft/hud.png";

        private static readonly string[] files = { "Images/Mods/Minecraft/blocks.png", "Images/Mods/Minecraft/items.png", "Images/Mods/Minecraft/ores.png", "Images/Mods/Minecraft/redstone.png", "Images/Mods/Minecraft/plants.png", "Images/Mods/Minecraft/mechanics.png", "Images/Mods/Minecraft/mechanics2.png", "Images/Mods/Minecraft/nether.png", "Images/Mods/Minecraft/end.png" };
        private const int Steps = 5;
        private static Color32[][] small;
        private static readonly Color32[][] tiles = new Color32[Layers][];
        private static readonly Dictionary<ushort, Sprite> icons = new Dictionary<ushort, Sprite>();
        private static Texture2DArray atlas;
        private static Task<Color32[][]> making;
        private static Texture2D hud;
        private static bool loading, ready, hudLoading;

        /// <summary>Starts to load the pictures. They are read from disk again every time, so an edited file shows up.</summary>
        public static void Load()
        {
            if (loading || ready)
                return;
            loading = hudLoading = true;
            foreach (string file in files)
                Forget(file);
            Forget(HudFile);
        }

        internal static bool Loading => loading;

        /// <summary>False until both pictures are there. Only for the main thread.</summary>
        internal static bool Ready
        {
            get
            {
                if (loading)
                    Read();
                return ready;
            }
        }

        private static void Read()
        {
            string file = null;
            try
            {
                if (making != null)
                {
                    if (!making.IsCompleted)
                        return;
                    small = making.Result;
                    making = null;
                    ready = true;
                    loading = false;
                    return;
                }
                bool there = true;
                foreach (string name in files)
                {
                    file = name;
                    MenuAssets.LoadTextureFromURL(Url(name), name);
                    there &= MenuAssets.textureFileDirectory.ContainsKey(name);
                }
                if (!there)
                    return;
                Color32[][] pages = new Color32[files.Length][];
                for (int page = 0; page < files.Length; page++)
                {
                    file = files[page];
                    Texture2D picture = MenuAssets.textureFileDirectory[file];
                    int high = page < 2 ? High : High * 2;
                    if (picture.width != Wide * Size || picture.height != high * Size)
                        throw new FormatException($"it has to be a picture of {Wide * Size}x{high * Size} pixels");
                    pages[page] = picture.GetPixels32();
                }
                // Too slow for one frame, so it is cut on another thread
                making = Task.Run(() => Make(pages));
            }
            catch (Exception e)
            {
                making = null;
                loading = false;
                Complain(file, e);
            }
            foreach (string name in files)
                Forget(name);
        }

        private static void Complain(string file, Exception e) => Logs.LogError($"Minecraft can not use {file}: {e.Message}. Fix or delete it, then turn Minecraft off and on.");

        /// <summary>Null while it is not there yet. Only for the main thread.</summary>
        internal static Texture2D Hud
        {
            get
            {
                if (hudLoading)
                    ReadHud();
                return hud;
            }
        }

        private static void ReadHud()
        {
            try
            {
                MenuAssets.LoadTextureFromURL(Url(HudFile), HudFile);
                if (!MenuAssets.textureFileDirectory.TryGetValue(HudFile, out Texture2D picture))
                    return;
                if (picture.width != HudSize || picture.height != HudSize)
                    throw new FormatException($"it has to be a picture of {HudSize}x{HudSize} pixels");
                Color32[] pixels = picture.GetPixels32();
                hud = new Texture2D(HudSize, HudSize, TextureFormat.RGBA32, false) { name = "iiMenu_VbHudParts", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                hud.SetPixels32(pixels);
                hud.Apply(false, true);
            }
            catch (Exception e)
            {
                Complain(HudFile, e);
            }
            hudLoading = false;
            Forget(HudFile);
        }

        private static string Url(string file) => $"{PluginInfo.ServerResourcePath}/{file}";

        private static void Forget(string file)
        {
            if (!MenuAssets.textureFileDirectory.TryGetValue(file, out Texture2D picture))
                return;
            MenuAssets.textureFileDirectory.Remove(file);
            MenuAssets.textureUrlDictionary.Remove(Url(file));
            Object.Destroy(picture);
        }

        /// <summary>One picture with 16 layers in a row from the bottom up, first in full size and then each half as big as before.</summary>
        private static Color32[][] Make(Color32[][] pages)
        {
            Color32[][] cut = new Color32[Steps][];
            for (int step = 0; step < Steps; step++)
                cut[step] = new Color32[Layers * (Size >> step) * (Size >> step)];
            for (int page = 0; page < pages.Length; page++)
                for (int high = pages[page].Length / (Wide * Size * Size), cell = 0; cell < Wide * high; cell++)
                {
                    Color32[] tile = new Color32[Size * Size];
                    int from = (high - 1 - cell / Wide) * Size * Wide * Size + cell % Wide * Size, layer = (page < 2 ? page * Items : (page - 1) * 256) + cell;
                    for (int y = 0; y < Size; y++)
                        Array.Copy(pages[page], from + y * Wide * Size, tile, y * Size, Size);
                    Spread(tile);
                    for (int y = 0; y < Size; y++)
                        Array.Copy(tile, y * Size, cut[0], At(layer) + y * Wide * Size, Size);
                }
            float[] bright = new float[256];
            for (int i = 0; i < 256; i++)
                bright[i] = i <= 10 ? i / 255f / 12.92f : Mathf.Pow((i / 255f + 0.055f) / 1.055f, 2.4f);
            for (int step = 1; step < Steps; step++)
            {
                int row = Wide * Size >> step;
                Color32[] big = cut[step - 1], now = cut[step];
                for (int i = 0; i < now.Length; i++)
                {
                    int first = i / row * row * 4 + i % row * 2;
                    Color32 a = big[first], b = big[first + 1], c = big[first + row * 2], d = big[first + row * 2 + 1];
                    byte Mix(byte w, byte x, byte y, byte z)
                    {
                        float light = (bright[w] + bright[x] + bright[y] + bright[z]) * 0.25f;
                        return (byte)((light <= 0.0031308f ? light * 12.92f : 1.055f * Mathf.Pow(light, 1f / 2.4f) - 0.055f) * 255f + 0.5f);
                    }
                    now[i] = new Color32(Mix(a.r, b.r, c.r, d.r), Mix(a.g, b.g, c.g, d.g), Mix(a.b, b.b, c.b, d.b), (byte)((a.a + b.a + c.a + d.a + 2) / 4));
                }
            }
            return cut;
        }

        /// <summary>Mipmaps mix in what is next to a picture, so its colors go on under the clear pixels.</summary>
        private static void Spread(Color32[] tile)
        {
            bool[] done = Array.ConvertAll(tile, color => color.a > 0);
            if (!Array.Exists(done, here => here) || Array.TrueForAll(done, here => here))
                return;
            bool[] before = new bool[done.Length];
            bool more = true;
            for (int pass = 0; more && pass < Size; pass++)
            {
                done.CopyTo(before, 0);
                more = false;
                for (int i = 0; i < tile.Length; i++)
                {
                    if (before[i])
                        continue;
                    int x = i % Size, near = x > 0 && before[i - 1] ? i - 1 : x < Size - 1 && before[i + 1] ? i + 1 : i >= Size && before[i - Size] ? i - Size : i < tile.Length - Size && before[i + Size] ? i + Size : -1;
                    if (near < 0)
                        continue;
                    tile[i] = new Color32(tile[near].r, tile[near].g, tile[near].b, 0);
                    done[i] = more = true;
                }
            }
        }

        private static readonly VbNear alone = (_, __, ___) => 0;

        /// <summary>The layer its broken pieces are cut from.</summary>
        internal static int Bits(ushort value)
        {
            VbBlock block = VbData.Blocks[VbWorld.Block(value)];
            if (block?.look != null)
                foreach (VbPart part in block.look(VbWorld.Meta(value), alone))
                    foreach (int tile in part.tiles)
                        if (tile >= 0)
                            return tile;
            return Mathf.Max(0, Face(VbWorld.Block(value), VbWorld.Meta(value), VbWorld.Block(value) == VbData.MossLoam ? 3 : 0));
        }

        /// <summary>Also for other threads.</summary>
        internal static Color32[] Pixels(int tile) => tiles[tile] ??= Copy(tile);

        private static Color32[] Copy(int tile)
        {
            Color32[] copy = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                Array.Copy(small[0], At(tile) + y * Wide * Size, copy, y * Size, Size);
            return copy;
        }

        private static int At(int layer) => layer / Wide * Size * Wide * Size + layer % Wide * Size;

        /// <summary>The layer with the flat picture of an item, or -1 when it is drawn as a block. Takes what VbBrewing.Look gives too.</summary>
        internal static int ItemTile(ushort id)
        {
            int other = VbBrewing.Offset(id);
            id = VbBrewing.Id(id);
            switch (id)
            {
                case VbData.Torch: return Items + FlatBlocks;
                case VbData.Ladder: return Items + FlatBlocks + 1;
                case VbData.Door: return Items + FlatBlocks + 2;
            }
            VbItem item = VbData.Item(id);
            if (item?.tile > 0)
                return item.tile + other;
            if (item == null || id < VbData.Stick || item.meta != 0)
                return -1;
            return Items + (item.tool != VbTool.None ? FirstTool + item.tier * Wide + (int)item.tool : item.wear != VbWear.None ? FirstArmour + item.tier * Wide + (int)item.wear : id - VbData.Stick);
        }

        internal static Texture2DArray Atlas
        {
            get
            {
                if (atlas != null || !ready)
                    return atlas;
                // Filling the layers from here takes 100 ms, and the graphics card copies them from one picture at once
                Texture2D sheet = new Texture2D(Wide * Size, Layers / Wide * Size, TextureFormat.RGBA32, Steps, false);
                for (int step = 0; step < Steps; step++)
                    sheet.SetPixelData(small[step], step);
                sheet.Apply(false, true);
                atlas = new Texture2DArray(Size, Size, Layers, TextureFormat.RGBA32, Steps, false, true) { name = "iiMenu_Minecraft", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point, anisoLevel = 4 };
                for (int step = 0; step < Steps; step++)
                    for (int i = 0, size = Size >> step; i < Layers; i++)
                        Graphics.CopyTexture(sheet, 0, step, i % Wide * size, i / Wide * size, size, size, atlas, i, step, 0, 0);
                Object.Destroy(sheet);
                small = new[] { small[0] };
                return atlas;
            }
        }

        private static int flicker;

        /// <summary>Shows the next picture of the flames, 20 in a second like in Minecraft.</summary>
        internal static void Flicker()
        {
            int frame = (int)(Time.time * 20f) % VbFire.Frames + 1;
            if (atlas == null || frame == flicker || VbFire.All.Count == 0)
                return;
            flicker = frame;
            for (int step = 0; step < Steps; step++)
                Graphics.CopyTexture(atlas, VbFire.Flame + frame, step, atlas, VbFire.Flame, step);
        }

        /// <summary>Null while the pictures are not there yet.</summary>
        public static Sprite Icon(ushort id)
        {
            if (icons.TryGetValue(id, out Sprite sprite) && sprite != null)
                return sprite;
            if (!Ready || VbData.Item(VbBrewing.Id(id)) == null)
                return null;
            int tile = ItemTile(id), size = tile >= 0 ? Size : 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "iiMenu_VbIcon", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(tile >= 0 ? Pixels(tile) : VbMesh.Picture(VbData.Shown(VbBrewing.Id(id))));
            texture.Apply(false, true);
            return icons[id] = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
        }

        private const int ShineSteps = 16;
        private static readonly Dictionary<(ushort id, int step), Sprite> shining = new Dictionary<(ushort, int), Sprite>();

        /// <summary>The picture of an enchanted item at this moment, with the shimmer that runs over it. Every step of it is only made once.</summary>
        internal static Sprite Shiny(ushort id)
        {
            (ushort, int) at = (id, (int)(Time.time * 8f) % ShineSteps);
            if (shining.TryGetValue(at, out Sprite sprite) && sprite != null)
                return sprite;
            int tile = Ready && VbData.Item(id) != null ? ItemTile(id) : -1;
            if (tile < 0)
                return Icon(id);
            const int size = Size * 2;
            Color32[] plain = Pixels(tile), streaks = Pixels(VbMagic.Glint), pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Color32 color = plain[y / 2 * Size + x / 2], light = streaks[(y / 2 + at.Item2) % Size * Size + (x / 2 + Size - at.Item2) % Size];
                    byte Add(byte a, byte b) => (byte)Math.Min(255, a + b * light.a / 255);
                    pixels[y * size + x] = new Color32(Add(color.r, light.r), Add(color.g, light.g), Add(color.b, light.b), color.a);
                }
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "iiMenu_VbIcon", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return shining[at] = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
        }

        public static void Free()
        {
            foreach (Sprite sprite in shining.Values)
                if (sprite != null)
                {
                    Object.Destroy(sprite.texture);
                    Object.Destroy(sprite);
                }
            shining.Clear();
            foreach (Sprite sprite in icons.Values)
                if (sprite != null)
                {
                    Object.Destroy(sprite.texture);
                    Object.Destroy(sprite);
                }
            icons.Clear();
            if (atlas != null)
                Object.Destroy(atlas);
            if (hud != null)
                Object.Destroy(hud);
            atlas = null;
            hud = null;
            Array.Clear(tiles, 0, tiles.Length);
            small = null;
            making = null;
            loading = ready = hudLoading = false;
        }

        /// <summary>The layer on one side of a block. Sides are numbered like VbWorld.Sides.</summary>
        internal static int Face(byte block, int meta, int side)
        {
            bool cap = side == 2 || side == 3;
            if (VbData.Blocks[block]?.face is Func<int, int, int> face)
                return face(meta, side);
            switch (block)
            {
                case VbData.Loam: return Loam;
                case VbData.MossLoam: return side == 2 ? Moss : side == 3 ? Loam : MossSide;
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
                case VbData.Workbench: return side == 2 ? BenchTop : side == 3 ? Planks : side < 2 ? BenchSide : BenchFront;
                case VbData.Kiln: return cap ? KilnTop : side == Front(meta & 3) ? (meta & 4) != 0 ? KilnLit : KilnFront : KilnSide;
                case VbData.Crate: return cap ? CrateTop : CrateSide;
                case VbData.Torch: return TorchStick;
                case VbData.Door: return (meta & 8) != 0 ? DoorTop : DoorBottom;
                case VbData.BlastKeg: return cap ? KegTop : KegSide;
                case VbData.Water: return Water;
                case VbData.Magma: return Magma;
                case VbData.Glass: return Glass;
                case VbData.Brick: return Brick;
                case VbData.Glowcap: return side == 2 ? CapTop : CapSide;
                case VbData.Thatch: return cap ? ThatchTop : ThatchSide;
                case VbData.Ladder: return Ladder;
                case VbData.Bedroll: return BedTop;
                default: return Planks;
            }
        }

        /// <summary>The side that looks at a player who placed it with this turn: 0 looks along +z, 1 along +x, 2 along -z, 3 along -x.</summary>
        internal static int Front(int turn) => turn == 0 ? 5 : turn == 1 ? 1 : turn == 2 ? 4 : 0;
    }
}
