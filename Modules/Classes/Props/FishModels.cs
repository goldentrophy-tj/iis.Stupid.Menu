/*
 * ii's Stupid Menu  Modules/Classes/Props/FishModels.cs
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

using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace iiMenu.Modules.Classes.Props
{
    [Flags]
    public enum FishWater : byte { Lake = 1, Sea = 2, Cave = 4, All = 7 }

    public enum FishMarks : byte { None, Spots, Bars, Stripe, Patches, Waves, Net }
    public enum FishTail : byte { Fork, Fan, Moon, Point }

    [Flags]
    public enum FishExtra : byte { None = 0, Sword = 1, Hammer = 2, Lantern = 4, Whiskers = 8, Spikes = 16, Teeth = 32, Blind = 64, Scaleless = 128 }

    public sealed class FishKind
    {
        public string name;
        /// <summary>0 is common, 1 uncommon, 2 rare and 3 legendary.</summary>
        public int rarity;
        public FishWater water;
        /// <summary>The length in centimeters.</summary>
        public float least, most;
        // From the nose to the tail in even steps, as parts of the length
        public float[] top, bottom, wide;
        public Color32 back, side, belly, mark, fin;
        public FishMarks marks;
        public FishTail tail;
        public FishExtra extra;
        public float tailLong = 0.18f, tailHigh = 0.15f, eye = 0.022f, eyeAt = 0.11f, finStart = 0.35f, finEnd = 0.72f, finHigh = 0.07f, sideFin = 0.12f;
        public bool pointedFin;

        public bool Is(FishExtra one) => (extra & one) != 0;
    }

    /// <summary>The fish to catch. Every one is a smooth body of its own shape with a texture painted for it, and it bends while it swims.</summary>
    public static class FishModels
    {
        private static Color32 C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);
        private static float[] F(params float[] values) => values;

        // Saved and sent by their place here, so only add new ones at the end
        public static readonly FishKind[] All =
        {
            new FishKind { name = "Minnow", water = FishWater.Lake, least = 7f, most = 15f, top = F(0.005f, 0.055f, 0.08f, 0.085f, 0.07f, 0.045f, 0.03f), bottom = F(0.005f, 0.05f, 0.085f, 0.09f, 0.065f, 0.035f, 0.028f), wide = F(0.005f, 0.04f, 0.055f, 0.055f, 0.042f, 0.022f, 0.01f), back = C(96, 112, 84), side = C(196, 206, 198), belly = C(242, 244, 238), mark = C(58, 70, 62), fin = C(206, 204, 172), marks = FishMarks.Stripe, eye = 0.027f, finStart = 0.42f, finEnd = 0.58f, pointedFin = true },
            new FishKind { name = "Bluegill", water = FishWater.Lake, least = 12f, most = 32f, top = F(0.01f, 0.13f, 0.21f, 0.23f, 0.19f, 0.1f, 0.05f), bottom = F(0.01f, 0.1f, 0.18f, 0.2f, 0.17f, 0.08f, 0.05f), wide = F(0.008f, 0.06f, 0.08f, 0.075f, 0.055f, 0.028f, 0.012f), back = C(44, 74, 84), side = C(88, 130, 138), belly = C(240, 158, 62), mark = C(30, 54, 66), fin = C(70, 98, 96), marks = FishMarks.Bars, tail = FishTail.Fan, finStart = 0.3f, finEnd = 0.85f, finHigh = 0.1f },
            new FishKind { name = "Rainbow Trout", water = FishWater.Lake, least = 25f, most = 75f, top = F(0.01f, 0.065f, 0.095f, 0.1f, 0.085f, 0.055f, 0.04f), bottom = F(0.012f, 0.06f, 0.095f, 0.105f, 0.085f, 0.05f, 0.04f), wide = F(0.01f, 0.05f, 0.065f, 0.068f, 0.055f, 0.03f, 0.014f), back = C(82, 104, 62), side = C(226, 112, 128), belly = C(240, 236, 226), mark = C(36, 42, 32), fin = C(150, 134, 92), marks = FishMarks.Spots, tail = FishTail.Fan, finStart = 0.42f, finEnd = 0.58f, pointedFin = true },
            new FishKind { name = "Largemouth Bass", water = FishWater.Lake, least = 25f, most = 70f, top = F(0.02f, 0.09f, 0.14f, 0.15f, 0.125f, 0.07f, 0.045f), bottom = F(0.03f, 0.095f, 0.14f, 0.145f, 0.11f, 0.06f, 0.045f), wide = F(0.02f, 0.07f, 0.085f, 0.085f, 0.065f, 0.035f, 0.016f), back = C(64, 88, 44), side = C(138, 160, 84), belly = C(238, 236, 208), mark = C(42, 56, 34), fin = C(104, 116, 66), marks = FishMarks.Stripe, tail = FishTail.Fan, finStart = 0.32f, finEnd = 0.8f, finHigh = 0.085f },
            new FishKind { name = "Catfish", rarity = 1, water = FishWater.Lake | FishWater.Cave, least = 35f, most = 130f, top = F(0.03f, 0.08f, 0.1f, 0.095f, 0.075f, 0.055f, 0.04f), bottom = F(0.035f, 0.075f, 0.11f, 0.115f, 0.085f, 0.055f, 0.04f), wide = F(0.06f, 0.115f, 0.115f, 0.09f, 0.06f, 0.035f, 0.016f), back = C(62, 60, 58), side = C(112, 106, 96), belly = C(226, 216, 198), mark = C(44, 42, 42), fin = C(78, 72, 68), marks = FishMarks.Patches, tail = FishTail.Fork, extra = FishExtra.Whiskers | FishExtra.Scaleless, eye = 0.012f, eyeAt = 0.1f, finStart = 0.27f, finEnd = 0.38f, finHigh = 0.1f, pointedFin = true },
            new FishKind { name = "Koi", rarity = 1, water = FishWater.Lake, least = 30f, most = 85f, top = F(0.02f, 0.085f, 0.125f, 0.13f, 0.1f, 0.06f, 0.045f), bottom = F(0.015f, 0.075f, 0.115f, 0.12f, 0.095f, 0.055f, 0.045f), wide = F(0.015f, 0.07f, 0.095f, 0.092f, 0.07f, 0.04f, 0.018f), back = C(246, 240, 230), side = C(250, 246, 238), belly = C(252, 250, 246), mark = C(234, 84, 36), fin = C(246, 226, 210), marks = FishMarks.Patches, tail = FishTail.Fork, tailLong = 0.22f, tailHigh = 0.17f, eye = 0.016f, finStart = 0.34f, finEnd = 0.74f, finHigh = 0.09f, sideFin = 0.15f },
            new FishKind { name = "Pike", rarity = 2, water = FishWater.Lake, least = 50f, most = 140f, top = F(0.008f, 0.03f, 0.06f, 0.068f, 0.068f, 0.06f, 0.035f), bottom = F(0.012f, 0.035f, 0.06f, 0.07f, 0.068f, 0.055f, 0.035f), wide = F(0.025f, 0.038f, 0.05f, 0.052f, 0.048f, 0.034f, 0.014f), back = C(58, 78, 44), side = C(104, 126, 70), belly = C(236, 232, 204), mark = C(212, 214, 138), fin = C(158, 110, 62), marks = FishMarks.Spots, tail = FishTail.Fork, extra = FishExtra.Teeth, eye = 0.014f, eyeAt = 0.17f, finStart = 0.78f, finEnd = 0.93f, finHigh = 0.085f, sideFin = 0.08f },
            new FishKind { name = "Sardine", water = FishWater.Sea, least = 10f, most = 25f, top = F(0.006f, 0.05f, 0.07f, 0.075f, 0.06f, 0.035f, 0.022f), bottom = F(0.008f, 0.06f, 0.09f, 0.095f, 0.07f, 0.035f, 0.022f), wide = F(0.006f, 0.035f, 0.045f, 0.045f, 0.035f, 0.018f, 0.008f), back = C(40, 82, 118), side = C(184, 206, 218), belly = C(246, 248, 250), mark = C(36, 58, 82), fin = C(172, 186, 190), marks = FishMarks.Spots, eye = 0.026f, finStart = 0.44f, finEnd = 0.58f, pointedFin = true },
            new FishKind { name = "Mackerel", water = FishWater.Sea, least = 20f, most = 55f, top = F(0.006f, 0.05f, 0.075f, 0.08f, 0.065f, 0.032f, 0.014f), bottom = F(0.008f, 0.05f, 0.08f, 0.085f, 0.065f, 0.03f, 0.014f), wide = F(0.006f, 0.045f, 0.06f, 0.06f, 0.046f, 0.022f, 0.01f), back = C(36, 124, 122), side = C(196, 214, 214), belly = C(246, 248, 246), mark = C(16, 42, 56), fin = C(116, 142, 142), marks = FishMarks.Waves, tail = FishTail.Moon, finStart = 0.32f, finEnd = 0.46f, pointedFin = true },
            new FishKind { name = "Clownfish", rarity = 1, water = FishWater.Sea, least = 6f, most = 14f, top = F(0.015f, 0.11f, 0.165f, 0.17f, 0.14f, 0.08f, 0.055f), bottom = F(0.015f, 0.1f, 0.15f, 0.16f, 0.135f, 0.075f, 0.055f), wide = F(0.012f, 0.065f, 0.085f, 0.082f, 0.065f, 0.035f, 0.016f), back = C(226, 84, 20), side = C(250, 122, 32), belly = C(255, 160, 62), mark = C(252, 250, 246), fin = C(244, 116, 30), marks = FishMarks.Bars, tail = FishTail.Fan, tailHigh = 0.13f, eye = 0.026f, finStart = 0.3f, finEnd = 0.84f, finHigh = 0.08f, sideFin = 0.15f },
            new FishKind { name = "Blue Tang", rarity = 1, water = FishWater.Sea, least = 12f, most = 32f, top = F(0.02f, 0.15f, 0.22f, 0.225f, 0.185f, 0.1f, 0.045f), bottom = F(0.02f, 0.14f, 0.21f, 0.22f, 0.18f, 0.095f, 0.045f), wide = F(0.01f, 0.045f, 0.06f, 0.058f, 0.045f, 0.024f, 0.012f), back = C(24, 62, 196), side = C(38, 96, 236), belly = C(64, 128, 246), mark = C(14, 18, 56), fin = C(248, 208, 44), marks = FishMarks.Patches, tail = FishTail.Fan, tailHigh = 0.17f, extra = FishExtra.Scaleless, finStart = 0.24f, finEnd = 0.9f, finHigh = 0.06f },
            new FishKind { name = "Pufferfish", rarity = 1, water = FishWater.Sea, least = 12f, most = 45f, top = F(0.03f, 0.14f, 0.235f, 0.25f, 0.19f, 0.09f, 0.045f), bottom = F(0.03f, 0.16f, 0.28f, 0.3f, 0.23f, 0.09f, 0.045f), wide = F(0.03f, 0.15f, 0.25f, 0.27f, 0.2f, 0.08f, 0.02f), back = C(150, 116, 52), side = C(216, 184, 96), belly = C(252, 248, 236), mark = C(72, 54, 32), fin = C(240, 196, 76), marks = FishMarks.Spots, tail = FishTail.Fan, tailHigh = 0.1f, extra = FishExtra.Spikes | FishExtra.Scaleless, eye = 0.042f, eyeAt = 0.2f, finStart = 0.72f, finEnd = 0.86f, finHigh = 0.09f, sideFin = 0.13f },
            new FishKind { name = "Tuna", rarity = 1, water = FishWater.Sea, least = 60f, most = 190f, top = F(0.006f, 0.08f, 0.12f, 0.125f, 0.095f, 0.04f, 0.014f), bottom = F(0.01f, 0.08f, 0.125f, 0.13f, 0.095f, 0.038f, 0.014f), wide = F(0.008f, 0.075f, 0.1f, 0.1f, 0.075f, 0.032f, 0.016f), back = C(22, 38, 78), side = C(150, 170, 192), belly = C(238, 242, 246), mark = C(244, 204, 52), fin = C(236, 192, 48), marks = FishMarks.None, tail = FishTail.Moon, tailHigh = 0.2f, tailLong = 0.16f, extra = FishExtra.Scaleless, eye = 0.016f, finStart = 0.36f, finEnd = 0.48f, finHigh = 0.12f, pointedFin = true, sideFin = 0.17f },
            new FishKind { name = "Moray Eel", rarity = 1, water = FishWater.Sea | FishWater.Cave, least = 50f, most = 160f, top = F(0.012f, 0.045f, 0.058f, 0.052f, 0.045f, 0.032f, 0.012f), bottom = F(0.016f, 0.04f, 0.05f, 0.048f, 0.04f, 0.028f, 0.012f), wide = F(0.014f, 0.03f, 0.036f, 0.034f, 0.028f, 0.018f, 0.006f), back = C(108, 92, 34), side = C(158, 142, 58), belly = C(206, 194, 120), mark = C(54, 42, 22), fin = C(120, 106, 44), marks = FishMarks.Net, tail = FishTail.Point, tailLong = 0.06f, tailHigh = 0.02f, extra = FishExtra.Teeth | FishExtra.Scaleless, eye = 0.008f, eyeAt = 0.05f, finStart = 0.14f, finEnd = 0.99f, finHigh = 0.028f, sideFin = 0f },
            new FishKind { name = "Swordfish", rarity = 2, water = FishWater.Sea, least = 120f, most = 260f, top = F(0.008f, 0.06f, 0.085f, 0.08f, 0.06f, 0.03f, 0.012f), bottom = F(0.008f, 0.05f, 0.08f, 0.078f, 0.058f, 0.028f, 0.012f), wide = F(0.008f, 0.045f, 0.06f, 0.058f, 0.044f, 0.024f, 0.014f), back = C(46, 48, 74), side = C(116, 124, 152), belly = C(228, 230, 236), mark = C(40, 42, 62), fin = C(54, 54, 78), marks = FishMarks.None, tail = FishTail.Moon, tailHigh = 0.19f, tailLong = 0.15f, extra = FishExtra.Sword | FishExtra.Scaleless, eye = 0.018f, eyeAt = 0.07f, finStart = 0.17f, finEnd = 0.33f, finHigh = 0.18f, pointedFin = true, sideFin = 0.15f },
            new FishKind { name = "Hammerhead", rarity = 2, water = FishWater.Sea, least = 130f, most = 270f, top = F(0.012f, 0.04f, 0.075f, 0.085f, 0.06f, 0.034f, 0.02f), bottom = F(0.012f, 0.035f, 0.07f, 0.075f, 0.055f, 0.03f, 0.02f), wide = F(0.05f, 0.055f, 0.07f, 0.072f, 0.05f, 0.026f, 0.014f), back = C(110, 118, 122), side = C(150, 158, 160), belly = C(238, 240, 238), mark = C(90, 98, 102), fin = C(104, 112, 116), marks = FishMarks.None, tail = FishTail.Fork, tailHigh = 0.19f, tailLong = 0.2f, extra = FishExtra.Hammer | FishExtra.Scaleless, eye = 0.011f, eyeAt = 0.035f, finStart = 0.36f, finEnd = 0.5f, finHigh = 0.19f, pointedFin = true, sideFin = 0.18f },
            new FishKind { name = "Cave Tetra", water = FishWater.Cave, least = 5f, most = 12f, top = F(0.012f, 0.1f, 0.14f, 0.145f, 0.11f, 0.065f, 0.035f), bottom = F(0.015f, 0.1f, 0.155f, 0.15f, 0.1f, 0.055f, 0.035f), wide = F(0.01f, 0.055f, 0.07f, 0.065f, 0.045f, 0.024f, 0.01f), back = C(238, 190, 188), side = C(250, 214, 208), belly = C(255, 234, 228), mark = C(236, 140, 146), fin = C(250, 206, 200), marks = FishMarks.Stripe, extra = FishExtra.Blind, finStart = 0.42f, finEnd = 0.56f, pointedFin = true },
            new FishKind { name = "Glow Eel", rarity = 1, water = FishWater.Cave, least = 40f, most = 110f, top = F(0.01f, 0.032f, 0.042f, 0.042f, 0.036f, 0.024f, 0.008f), bottom = F(0.01f, 0.03f, 0.04f, 0.04f, 0.034f, 0.022f, 0.008f), wide = F(0.01f, 0.026f, 0.032f, 0.03f, 0.024f, 0.016f, 0.005f), back = C(22, 26, 54), side = C(34, 42, 84), belly = C(48, 62, 110), mark = C(92, 255, 226), fin = C(60, 190, 200), marks = FishMarks.Spots, tail = FishTail.Point, tailLong = 0.05f, tailHigh = 0.018f, extra = FishExtra.Scaleless, eye = 0.011f, eyeAt = 0.045f, finStart = 0.2f, finEnd = 0.99f, finHigh = 0.026f, sideFin = 0.05f },
            new FishKind { name = "Anglerfish", rarity = 2, water = FishWater.Cave, least = 20f, most = 90f, top = F(0.07f, 0.19f, 0.235f, 0.215f, 0.15f, 0.075f, 0.045f), bottom = F(0.15f, 0.25f, 0.265f, 0.22f, 0.15f, 0.075f, 0.045f), wide = F(0.13f, 0.205f, 0.21f, 0.17f, 0.105f, 0.05f, 0.018f), back = C(58, 44, 48), side = C(92, 70, 68), belly = C(116, 90, 82), mark = C(40, 30, 34), fin = C(84, 60, 58), marks = FishMarks.Patches, tail = FishTail.Fan, tailHigh = 0.13f, extra = FishExtra.Lantern | FishExtra.Teeth | FishExtra.Scaleless, eye = 0.022f, eyeAt = 0.16f, finStart = 0.66f, finEnd = 0.86f, finHigh = 0.09f, sideFin = 0.12f },
            new FishKind { name = "Banana Fish", rarity = 3, water = FishWater.All, least = 18f, most = 60f, top = F(0.02f, 0.06f, 0.1f, 0.125f, 0.13f, 0.11f, 0.075f), bottom = F(0.015f, 0.065f, 0.07f, 0.045f, 0.025f, 0f, -0.035f), wide = F(0.014f, 0.058f, 0.072f, 0.074f, 0.066f, 0.044f, 0.016f), back = C(246, 206, 40), side = C(255, 226, 74), belly = C(255, 240, 150), mark = C(112, 76, 32), fin = C(150, 180, 52), marks = FishMarks.Spots, tail = FishTail.Fork, extra = FishExtra.Scaleless, eye = 0.024f, finStart = 0.4f, finEnd = 0.66f, finHigh = 0.05f },
            new FishKind { name = "Golden Koi", rarity = 3, water = FishWater.Lake | FishWater.Cave, least = 40f, most = 110f, top = F(0.02f, 0.085f, 0.125f, 0.13f, 0.1f, 0.06f, 0.045f), bottom = F(0.015f, 0.075f, 0.115f, 0.12f, 0.095f, 0.055f, 0.045f), wide = F(0.015f, 0.07f, 0.095f, 0.092f, 0.07f, 0.04f, 0.018f), back = C(214, 146, 24), side = C(255, 200, 58), belly = C(255, 236, 150), mark = C(255, 250, 220), fin = C(255, 214, 96), marks = FishMarks.Net, tail = FishTail.Fork, tailLong = 0.28f, tailHigh = 0.2f, eye = 0.016f, finStart = 0.32f, finEnd = 0.76f, finHigh = 0.12f, sideFin = 0.18f }
        };

        public static readonly string[] Rarities = { "common", "uncommon", "rare", "legendary" };
        public static readonly Color[] RarityColors = { new Color(0.92f, 0.95f, 1f), new Color(0.45f, 1f, 0.55f), new Color(0.42f, 0.72f, 1f), new Color(1f, 0.82f, 0.25f) };

        private static readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();

        /// <summary>A fish one meter long, with its nose at +Z. Scale it to its real size.</summary>
        public static GameObject Make(int kind)
        {
            kind = Mathf.Clamp(kind, 0, All.Length - 1);
            GameObject made = new GameObject("iiMenu_Fish");
            made.transform.SetParent(ToyWorld.Root, false);
            Mesh mesh = Shape(All[kind], false).Make();
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Skin(kind, false);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            OwnedAssets.Track(made, mesh);
            made.AddComponent<FishBody>().Take(mesh, kind);
            return made;
        }

        private static float At(float[] values, float along)
        {
            float place = Mathf.Clamp01(along) * (values.Length - 1);
            int i = Mathf.Min((int)place, values.Length - 2);
            float t = i == 0 ? Mathf.Pow(place, 0.62f) : place - i, a = values[Mathf.Max(0, i - 1)], b = values[i], c = values[i + 1], d = values[Mathf.Min(values.Length - 1, i + 2)];
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);
        }

        #region Shape

        // Places on the texture. The body has the lower three quarters, and the strip above is for fins, the eye and plain colors
        private const float ScaleSize = 0.58f, BodyHigh = 0.75f, FinWide = 0.74f;

        internal sealed class Builder
        {
            public bool fine;
            public readonly List<Vector3> points = new List<Vector3>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<int> faces = new List<int>();

            public int Point(Vector3 point, Vector2 uv)
            {
                points.Add(point);
                uvs.Add(uv);
                return points.Count - 1;
            }

            public void Face(int a, int b, int c, int d, bool both = false)
            {
                faces.AddRange(new[] { a, b, c, a, c, d });
                if (both)
                    faces.AddRange(new[] { a, c, b, a, d, c });
            }

            /// <summary>A thin sheet between the line on the body and the line on the outside.</summary>
            public void Fin(Func<float, Vector3> root, Func<float, Vector3> edge, int steps = 10)
            {
                int rows = fine ? 8 : 3;
                steps *= fine ? 5 : 1;
                int start = points.Count;
                for (int i = 0; i <= steps; i++)
                    for (int row = 0; row <= rows; row++)
                    {
                        float along = i / (float)steps, out_ = row / (float)rows;
                        Vector3 from = root(along), way = edge(along) - from;
                        if (fine)
                        {
                            // The rays bend to the back and stick out a bit
                            way *= 1f - 0.03f * out_ * (1f - Mathf.Abs(Mathf.Sin(along * Mathf.PI * 15f)));
                            from.z += way.magnitude * 0.07f * Mathf.Sin(out_ * Mathf.PI);
                        }
                        Point(from + way * out_, new Vector2(Mathf.Lerp(0.01f, FinWide - 0.01f, along), Mathf.Lerp(BodyHigh + 0.015f, 0.985f, out_)));
                    }
                for (int i = 0; i < steps; i++)
                    for (int row = 0; row < rows; row++)
                    {
                        int a = start + i * (rows + 1) + row;
                        Face(a, a + 1, a + rows + 2, a + rows + 1, true);
                    }
            }

            /// <summary>A round thing of one color. 0 is dark, 1 the mark color, 2 the fin color and 3 is bright.</summary>
            public void Tube(Vector3 from, Vector3 to, float thick, float thin, int color, int sides = 6)
            {
                Vector2 uv = new Vector2(0.875f + 0.03125f + color % 2 * 0.0625f, 0.75f + 0.0625f + color / 2 * 0.125f);
                Quaternion turn = Quaternion.LookRotation(to - from);
                int start = points.Count;
                sides *= fine ? 3 : 1;
                for (int i = 0; i < sides; i++)
                {
                    Vector3 way = turn * (Quaternion.Euler(0f, 0f, i * 360f / sides) * Vector3.up);
                    Point(from + way * thick, uv);
                    Point(to + way * thin, uv);
                }
                for (int i = 0; i < sides; i++)
                {
                    int a = start + i * 2, b = start + (i + 1) % sides * 2;
                    Face(a, b, b + 1, a + 1, true);
                }
            }

            public void Ball(Vector3 middle, Vector3 radius, Vector3 out_, bool eye, int color = 3)
            {
                int rings = fine ? 18 : 7, sides = fine ? 32 : 12;
                Quaternion turn = Quaternion.LookRotation(out_);
                Vector2 plain = new Vector2(0.875f + 0.03125f + color % 2 * 0.0625f, 0.75f + 0.0625f + color / 2 * 0.125f);
                int start = points.Count;
                for (int ring = 0; ring <= rings; ring++)
                    for (int side = 0; side < sides; side++)
                    {
                        float down = Mathf.PI * ring / rings, around = Mathf.PI * 2f * side / sides, far = Mathf.Min(1f, down / (Mathf.PI * 0.5f)) * 0.48f;
                        Vector3 way = new Vector3(Mathf.Sin(down) * Mathf.Cos(around), Mathf.Sin(down) * Mathf.Sin(around), Mathf.Cos(down));
                        Point(middle + turn * Vector3.Scale(way, radius), eye ? new Vector2(0.8125f + Mathf.Cos(around) * far * 0.125f, 0.875f + Mathf.Sin(around) * far * 0.25f) : plain);
                    }
                for (int ring = 0; ring < rings; ring++)
                    for (int side = 0; side < sides; side++)
                    {
                        int next = (side + 1) % sides;
                        Face(start + ring * sides + side, start + (ring + 1) * sides + side, start + (ring + 1) * sides + next, start + ring * sides + next);
                    }
            }

            public Mesh Make()
            {
                Mesh mesh = new Mesh { name = "iiMenu_Fish" };
                mesh.SetVertices(points);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(faces, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        /// <summary>Fine is for a fish close to your eyes.</summary>
        internal static Builder Shape(FishKind fish, bool fine)
        {
            int Rings = fine ? 72 : 26, Sides = fine ? 48 : 16;
            Builder made = new Builder { fine = fine };
            float back = -0.5f + fish.tailLong, nose = fish.Is(FishExtra.Sword) ? 0.24f : 0.5f;
            float Z(float along) => Mathf.Lerp(nose, back, along);
            Vector3 Skin(float along, float around)
            {
                float top = At(fish.top, along), bottom = At(fish.bottom, along), wide = At(fish.wide, along);
                // The head is round at the front, not cut off
                float y = -Mathf.Cos(around), x = Mathf.Sin(around);
                return new Vector3(Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 0.9f) * wide, y > 0f ? y * top : y * bottom, Z(along));
            }

            for (int ring = 0; ring <= Rings; ring++)
            {
                float along = ring / (float)Rings;
                along = Mathf.Lerp(along, along * along, 0.35f);
                for (int side = 0; side < Sides; side++)
                {
                    float half = side / (Sides * 0.5f);
                    made.Point(Skin(along, side * Mathf.PI * 2f / Sides), new Vector2(along * 0.99f + 0.005f, (half <= 1f ? half : 2f - half) * (BodyHigh - 0.02f) + 0.01f));
                }
            }
            for (int ring = 0; ring < Rings; ring++)
                for (int side = 0; side < Sides; side++)
                {
                    int next = (side + 1) % Sides, a = ring * Sides;
                    made.Face(a + side, a + Sides + side, a + Sides + next, a + next);
                }
            int tip = made.Point(new Vector3(0f, (fish.top[0] - fish.bottom[0]) * 0.5f, nose + Mathf.Min(0.03f, (fish.top[0] + fish.bottom[0]) * 0.3f)), new Vector2(0.004f, 0.3f));
            for (int side = 0; side < Sides; side++)
                made.faces.AddRange(new[] { tip, side, (side + 1) % Sides });

            float Top(float along) => At(fish.top, along) * 0.93f;
            float Low(float along) => -At(fish.bottom, along) * 0.93f;
            // On the back
            made.Fin(t => new Vector3(0f, Top(Mathf.Lerp(fish.finStart, fish.finEnd, t)), Z(Mathf.Lerp(fish.finStart, fish.finEnd, t))), t =>
            {
                float along = Mathf.Lerp(fish.finStart, fish.finEnd, t), high = fish.finHigh * (fish.pointedFin ? Mathf.Lerp(1f, 0.12f, t) * Mathf.Min(1f, t * 9f + 0.15f) : Mathf.Pow(Mathf.Sin(Mathf.Clamp01(t * 0.97f + 0.02f) * Mathf.PI), 0.45f) * (1f + 0.07f * Mathf.Cos(t * 50f)));
                return new Vector3(0f, Top(along) + high, Z(along) - (fish.pointedFin ? high * 0.75f : high * 0.45f));
            }, 14);
            if (!fish.Is(FishExtra.Blind) && fish.pointedFin || fish.tail == FishTail.Fork || fish.tail == FishTail.Fan)
                made.Fin(t => new Vector3(0f, Low(Mathf.Lerp(0.68f, 0.84f, t)), Z(Mathf.Lerp(0.68f, 0.84f, t))), t =>
                {
                    float along = Mathf.Lerp(0.68f, 0.84f, t), high = Mathf.Min(fish.finHigh, 0.09f) * Mathf.Lerp(0.95f, 0.25f, t) * Mathf.Min(1f, t * 9f + 0.15f);
                    return new Vector3(0f, Low(along) - high, Z(along) - high * 0.8f);
                }, 8);

            float rootTop = At(fish.top, 1f), rootLow = -At(fish.bottom, 1f);
            made.Fin(t => new Vector3(0f, Mathf.Lerp(rootLow, rootTop, t), back + 0.012f), t =>
            {
                float across = t * 2f - 1f, far = Mathf.Abs(across);
                float long_ = fish.tail switch { FishTail.Fork => 0.48f + 0.52f * Mathf.Pow(far, 1.3f), FishTail.Moon => 0.22f + 0.78f * Mathf.Pow(far, 1.7f), FishTail.Fan => 1f - 0.17f * far * far, _ => 1f - 0.75f * far };
                // The upper half of the tail of a shark is longer
                if (fish.Is(FishExtra.Hammer) && across < 0f)
                    long_ *= 0.62f;
                return new Vector3(0f, (rootTop + rootLow) * 0.5f + across * fish.tailHigh * (fish.Is(FishExtra.Hammer) && across < 0f ? 0.6f : 1f), back - fish.tailLong * long_);
            }, 18);

            foreach (float side in new[] { -1f, 1f })
            {
                if (fish.sideFin > 0f)
                {
                    float at = fish.Is(FishExtra.Hammer) ? 0.3f : 0.29f, wide = At(fish.wide, at) * 0.93f, low = Low(at) * 0.35f;
                    bool stiff = fish.Is(FishExtra.Hammer) || fish.tail == FishTail.Moon;
                    made.Fin(t => new Vector3(side * wide, low - t * 0.02f, Z(at + t * 0.055f)), t => new Vector3(side * (wide + fish.sideFin * (stiff ? 0.85f : 0.55f) * Mathf.Lerp(1f, 0.45f, t)), low - fish.sideFin * Mathf.Lerp(0.12f, 0.5f, t), Z(at + t * 0.055f) - fish.sideFin * (0.75f - 0.25f * Mathf.Abs(t * 2f - 0.8f))), 7);
                    if (!stiff)
                        made.Fin(t => new Vector3(side * 0.012f, Low(0.42f + t * 0.06f), Z(0.42f + t * 0.06f)), t => new Vector3(side * (0.02f + fish.sideFin * 0.3f), Low(0.42f) - fish.sideFin * Mathf.Lerp(0.45f, 0.2f, t), Z(0.42f + t * 0.06f) - fish.sideFin * 0.4f), 5);
                }

                if (!fish.Is(FishExtra.Blind) && !fish.Is(FishExtra.Hammer))
                {
                    float up = At(fish.top, fish.eyeAt) * 0.32f, out_ = At(fish.wide, fish.eyeAt) * Mathf.Sqrt(1f - 0.32f * 0.32f);
                    made.Ball(new Vector3(side * (out_ - fish.eye * 0.3f), up, Z(fish.eyeAt)), new Vector3(fish.eye, fish.eye, fish.eye * 0.62f), new Vector3(side, 0.12f, 0.25f), true);
                }

                if (fish.Is(FishExtra.Whiskers))
                    foreach (Vector3 end in new[] { new Vector3(0.15f, 0.01f, -0.06f), new Vector3(0.07f, -0.11f, 0.03f), new Vector3(0.03f, -0.1f, 0.05f) })
                    {
                        Vector3 from = new Vector3(side * 0.04f, -0.01f, nose - 0.01f), to = from + Vector3.Scale(end, new Vector3(side, 1f, 1f));
                        Vector3 bend = (from + to) * 0.5f + new Vector3(side * 0.03f, 0.015f, 0.02f);
                        made.Tube(from, bend, 0.0045f, 0.003f, 0);
                        made.Tube(bend, to, 0.003f, 0.0008f, 0);
                    }

                if (fish.Is(FishExtra.Hammer))
                {
                    int parts = fine ? 20 : 6, around = fine ? 28 : 8;
                    // A flat wing on each side of the head, with the eye at its end
                    for (int i = 0; i < parts; i++)
                    {
                        float a = i / (float)parts, b = (i + 1f) / parts;
                        Vector3 One(float t) => new Vector3(side * (0.02f + t * 0.125f), 0.002f, nose - 0.012f - t * t * 0.045f);
                        for (int part = 0; part < around; part++)
                        {
                            float p = part * Mathf.PI * 2f / around, q = (part + 1) * Mathf.PI * 2f / around;
                            Vector3 Ring(float t, float angle) => One(t) + new Vector3(0f, Mathf.Sin(angle) * 0.0135f, Mathf.Cos(angle) * Mathf.Lerp(0.044f, 0.03f, t));
                            Vector2 Uv(float angle) => new Vector2(0.3f, (Mathf.Sin(angle) * 0.5f + 0.5f) * 0.66f + 0.03f);
                            made.Face(made.Point(Ring(a, p), Uv(p)), made.Point(Ring(b, p), Uv(p)), made.Point(Ring(b, q), Uv(q)), made.Point(Ring(a, q), Uv(q)), true);
                        }
                    }
                    made.Ball(new Vector3(side * 0.146f, 0.002f, nose - 0.055f), new Vector3(0.03f, 0.014f, 0.008f), new Vector3(side, 0f, 0f), false, 0);
                    made.Ball(new Vector3(side * 0.149f, 0.003f, nose - 0.052f), new Vector3(0.0125f, 0.0125f, 0.0085f), new Vector3(side, 0f, 0f), true);
                }

                if (fish.Is(FishExtra.Teeth))
                    for (int i = 0; i < 6; i++)
                    {
                        float along = 0.012f + i * 0.016f * (fish.Is(FishExtra.Lantern) ? 1.5f : 1f), tall = fish.Is(FishExtra.Lantern) ? 0.055f - i * 0.005f : 0.011f;
                        Vector3 gum = Skin(along, Mathf.PI * (fish.Is(FishExtra.Lantern) ? 0.44f : 0.42f));
                        gum.x *= side * 1.01f;
                        bool up = i % 2 == 0;
                        made.Tube(gum + Vector3.up * (up ? -tall * 0.35f : tall * 0.35f), gum + new Vector3(0f, up ? tall * 0.65f : -tall * 0.65f, 0.004f), tall * 0.13f, 0.0005f, 3, 5);
                    }
            }

            if (fish.Is(FishExtra.Sword))
                made.Tube(new Vector3(0f, 0.004f, nose - 0.02f), new Vector3(0f, 0.012f, 0.5f), 0.0105f, 0.0015f, 0, 8);
            if (fish.Is(FishExtra.Lantern))
            {
                Vector3 last = new Vector3(0f, Top(0.14f), Z(0.14f));
                foreach (Vector3 next in new[] { new Vector3(0f, 0.3f, 0.43f), new Vector3(0f, 0.335f, 0.52f), new Vector3(0f, 0.3f, 0.6f) })
                {
                    made.Tube(last, next, 0.008f, 0.006f, 0);
                    last = next;
                }
                made.Ball(last - Vector3.up * 0.022f, Vector3.one * 0.03f, Vector3.forward, false);
            }
            if (fish.Is(FishExtra.Spikes))
                for (int i = 0; i < 130; i++)
                {
                    float along = 0.14f + 0.66f * ((i + 0.5f) / 130f), around = i * 2.39996f;
                    Vector3 at = Skin(along, around), out_ = Vector3.Normalize(new Vector3(at.x, at.y, (0.47f - along) * 0.3f));
                    made.Tube(at - out_ * 0.004f, at + out_ * 0.035f, 0.0055f, 0.0005f, 2, 4);
                }

            return made;
        }

        #endregion

        #region Paint

        internal static Material Skin(int kind, bool fine)
        {
            int key = fine ? kind + All.Length : kind;
            if (materials.TryGetValue(key, out Material skin) && skin != null)
                return skin;
            FishKind fish = All[kind];
            skin = fine ? new Material(Skin(kind, false)) : new Material(ToyPlayer.UnlitShader) { color = fish.side, name = "iiMenu_Fish" };
            OwnedAssets.Track(ToyWorld.Root.gameObject, skin);
            Fill(skin, fish, kind, fine);
            return materials[key] = skin;
        }

        // Painting takes too long for one frame
        private static async void Fill(Material skin, FishKind fish, int kind, bool fine)
        {
            Color32[] pixels = await Task.Run(() => Paint(fish, kind, fine));
            if (skin == null || !ToyWorld.Exists)
                return;
            Texture2D texture = new Texture2D(fine ? 1024 : 512, fine ? 512 : 256, TextureFormat.RGBA32, true) { name = "iiMenu_" + fish.name, filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(true);
            texture.Compress(false);
            texture.Apply(false, true);
            OwnedAssets.Track(ToyWorld.Root.gameObject, texture);
            skin.mainTexture = texture;
            skin.color = Color.white;
        }

        private static float Soft(float from, float to, float value) => Mathf.SmoothStep(0f, 1f, (value - from) / (to - from));

        private static Color32[] Paint(FishKind fish, int seed, bool fine)
        {
            int Wide = fine ? 1024 : 512, High = Wide / 2;
            Color32[] pixels = new Color32[Wide * High];
            Random random = new Random(seed * 7919 + 3);
            float Roll(float least, float most) => least + (float)random.NextDouble() * (most - least);
            float shift = Roll(0f, 90f), longer = (1f - fish.tailLong) / Mathf.Max(0.12f, (At(fish.top, 0.45f) + At(fish.bottom, 0.45f)) * 1.35f);
            int body = (int)(High * BodyHigh);

            List<Vector3> spots = new List<Vector3>();
            bool puffer = fish.Is(FishExtra.Spikes), glows = fish.name == "Glow Eel", banana = fish.name == "Banana Fish", pike = fish.name == "Pike";
            if (fish.marks == FishMarks.Spots)
                for (int i = 0; i < (glows ? 40 : banana ? 26 : 150); i++)
                    spots.Add(new Vector3(Roll(banana ? 0.25f : pike ? 0.22f : 0.05f, 0.97f), glows ? 0.5f + Mathf.Sin(i * 0.9f) * 0.03f : Roll(puffer ? 0.55f : pike ? 0.3f : 0.5f, 0.98f), glows ? 0.02f : Roll(0.008f, puffer ? 0.045f : 0.02f)));
            if (glows)
                for (int i = 0; i < spots.Count; i++)
                    spots[i] = new Vector3(0.08f + i * 0.0225f, 0.47f, 0.016f);
            if (fish.name == "Sardine")
            {
                spots.Clear();
                for (int i = 0; i < 9; i++)
                    spots.Add(new Vector3(0.26f + i * 0.06f, 0.6f, 0.014f));
            }

            float gill = fish.Is(FishExtra.Scaleless) && !fish.Is(FishExtra.Whiskers) && !puffer ? 0.24f : 0.23f;
            bool eel = fish.tail == FishTail.Point;
            for (int y = 0; y < body; y++)
                for (int x = 0; x < Wide; x++)
                {
                    float u = x / (float)Wide, v = y / (float)body, wave = Mathf.PerlinNoise(u * 9f + shift, v * 4f);
                    Color color = Color.Lerp(fish.belly, fish.side, Soft(0.22f, 0.46f, v + (wave - 0.5f) * 0.1f));
                    color = Color.Lerp(color, fish.back, Soft(0.55f, 0.82f, v + (wave - 0.5f) * 0.12f));
                    if (fish.name == "Rainbow Trout")
                    {
                        // Only the band in the middle is pink
                        Color plain = Color.Lerp(C(206, 210, 196), fish.back, Soft(0.55f, 0.8f, v));
                        color = v > 0.3f ? Color.Lerp(plain, fish.side, (1f - Soft(0.04f, 0.15f, Mathf.Abs(v - 0.5f))) * 0.85f) : color;
                    }

                    float mark = 0f;
                    switch (fish.marks)
                    {
                        case FishMarks.Spots:
                            foreach (Vector3 spot in spots)
                                mark = Mathf.Max(mark, 1f - Soft(0.65f, 1.15f, new Vector2((u - spot.x) * longer, v - spot.y).magnitude / (spot.z * 2f)));
                            break;
                        case FishMarks.Bars when fish.name == "Clownfish":
                            float bulge = Mathf.Sin(v * Mathf.PI) * 0.022f;
                            float bar = Mathf.Min(Mathf.Abs(u - 0.27f - bulge) - 0.04f, Mathf.Min(Mathf.Abs(u - 0.58f - bulge * 1.5f) - 0.045f, Mathf.Abs(u - 0.93f) - 0.03f));
                            color = Color.Lerp(color, C(22, 16, 18), 1f - Soft(0.008f, 0.018f, bar));
                            mark = 1f - Soft(-0.004f, 0.004f, bar);
                            break;
                        case FishMarks.Bars:
                            mark = Soft(0.1f, 0.7f, Mathf.Sin(u * 42f + wave * 2f)) * Soft(0.35f, 0.6f, v) * Soft(0.24f, 0.32f, u) * 0.75f;
                            // The dark ear behind the gills
                            mark = Mathf.Max(mark, 1f - Soft(0.8f, 1.1f, new Vector2((u - 0.285f) * longer, v - 0.62f).magnitude / 0.07f));
                            break;
                        case FishMarks.Stripe:
                            mark = (1f - Soft(0.03f, 0.065f, Mathf.Abs(v - 0.52f - (wave - 0.5f) * 0.05f))) * Soft(0.14f, 0.24f, u) * (fish.Is(FishExtra.Blind) ? 0.4f : Mathf.Lerp(0.65f, 1f, Mathf.PerlinNoise(u * 24f, shift)));
                            break;
                        case FishMarks.Patches when fish.name == "Blue Tang":
                            float ring = new Vector2((u - 0.47f) * 1.25f, (v - 0.6f) * 1.1f).magnitude;
                            mark = Mathf.Max(1f - Soft(0.03f, 0.05f, Mathf.Abs(ring - 0.24f) - 0.015f), Soft(0.86f, 0.9f, v));
                            mark *= Soft(0.15f, 0.24f, u) * (1f - Soft(0.93f, 0.97f, u));
                            color = Color.Lerp(color, fish.fin, Soft(0.9f, 0.96f, u) * (1f - Soft(0.14f, 0.3f, Mathf.Abs(v - 0.5f))));
                            break;
                        case FishMarks.Patches:
                            float cloud = Mathf.PerlinNoise(u * 5f * Mathf.Max(0.7f, longer * 0.4f) + shift, v * 2.4f + 3f) + 0.15f * Mathf.PerlinNoise(u * 22f, v * 9f + shift);
                            mark = fish.name == "Koi" ? Soft(0.56f, 0.6f, cloud) * Soft(0.28f, 0.4f, v) : Soft(0.5f, 0.75f, cloud) * 0.6f * Soft(0.3f, 0.5f, v);
                            break;
                        case FishMarks.Waves:
                            mark = Soft(0.15f, 0.55f, Mathf.Sin(u * 88f + Mathf.Sin(v * 21f) * 1.5f + wave * 3f)) * Soft(0.53f, 0.6f, v);
                            break;
                        case FishMarks.Net:
                            float near = 9f, second = 9f;
                            Vector2 place = new Vector2(u * longer * 12f, v * 12f);
                            for (int cx = -1; cx <= 1; cx++)
                                for (int cy = -1; cy <= 1; cy++)
                                {
                                    Vector2 cell = new Vector2(Mathf.Floor(place.x) + cx, Mathf.Floor(place.y) + cy);
                                    float noise = Mathf.Abs(Mathf.Sin(cell.x * 127.1f + cell.y * 311.7f) * 43758.5f) % 1f, other = Mathf.Abs(Mathf.Sin(cell.x * 269.5f + cell.y * 183.3f) * 43758.5f) % 1f;
                                    float far = (cell + new Vector2(noise, other) - place).magnitude;
                                    if (far < near)
                                        (near, second) = (far, near);
                                    else
                                        second = Mathf.Min(second, far);
                                }
                            mark = eel ? 1f - Soft(0.1f, 0.24f, second - near) : 0f;
                            break;
                    }
                    color = Color.Lerp(color, fish.mark, mark);

                    if (!fish.Is(FishExtra.Scaleless) && u > gill)
                    {
                        float along = u * longer * 26f, across = v * 26f;
                        if (fine)
                        {
                            // Every scale lies over the ones behind it, so the first one that reaches here is on top
                            int column = Mathf.FloorToInt((along - ScaleSize) * 2f);
                            float reach = 1f, high = 0f, own = 0f;
                            for (int i = 0; i < 4; i++, column++)
                            {
                                float half = (column & 1) * 0.5f, middle = Mathf.Round(across - half) + half;
                                reach = new Vector2(along - column * 0.5f, across - middle).magnitude / ScaleSize;
                                high = across - middle;
                                own = Mathf.Abs(Mathf.Sin(column * 127.1f + middle * 311.7f) * 43758.5f) % 1f;
                                if (reach < 1f)
                                    break;
                            }
                            color *= Mathf.Lerp(0.72f, 1.1f, Soft(0.25f, 0.8f, reach)) * (0.94f + 0.12f * own) * (1f + high * 0.14f);
                            color *= 1f - 0.3f * Soft(0.92f, 1f, reach);
                            color = Color.Lerp(color, Color.white, (fish.rarity == 3 ? 0.3f : 0.2f) * (1f - Soft(0f, 0.12f, Mathf.Abs(reach - 0.8f))) * Soft(-0.1f, 0.35f, high) * Soft(0.2f, 0.6f, v));
                            if (Mathf.Abs(across - 14f) < 0.5f)
                                color *= Mathf.Lerp(0.72f, 1f, Soft(0.06f, 0.14f, new Vector2(along - Mathf.Floor(along) - 0.5f, (across - 14f) * 0.6f).magnitude));
                        }
                        else
                        {
                            // Each row of scales is half a scale further, and they lie over each other
                            float row = Mathf.Floor(across);
                            along += (row % 2f) * 0.5f;
                            Vector2 inside = new Vector2(along - Mathf.Floor(along), across - row - 0.5f);
                            float scale = Mathf.Sqrt(inside.x * inside.x + inside.y * inside.y * 1.6f);
                            color *= Mathf.Lerp(1.07f, 0.8f, Soft(0.6f, 1f, scale)) + (fish.rarity == 3 ? 0.12f : 0.04f) * (1f - scale);
                        }
                    }
                    else
                        color *= 0.97f + 0.06f * Mathf.PerlinNoise(u * 60f, v * 40f);

                    if (fish.Is(FishExtra.Hammer))
                        for (int i = 0; i < 5; i++)
                            color *= Mathf.Lerp(0.55f, 1f, Soft(0f, 0.005f, Mathf.Abs(u - 0.215f - i * 0.014f - v * 0.015f)) + Soft(0.12f, 0.16f, Mathf.Abs(v - 0.46f)));
                    else
                    {
                        float line = Mathf.Abs(u - gill - 0.045f * Mathf.Cos((v - 0.45f) * 4.2f) + 0.03f);
                        if (eel)
                            color *= Mathf.Lerp(0.4f, 1f, Mathf.Clamp01(new Vector2((u - 0.13f) * longer, v - 0.45f).magnitude / 0.06f));
                        else if (v > 0.12f && v < 0.84f)
                            color *= Mathf.Lerp(0.62f, 1f, Soft(0f, 0.012f, line));
                        if (fine && !eel && v > 0.1f && v < 0.86f)
                        {
                            // The gill cover is round and throws a shadow behind it
                            float behind = u - gill - 0.045f * Mathf.Cos((v - 0.45f) * 4.2f) + 0.03f, ends = Soft(0.1f, 0.2f, v) * (1f - Soft(0.76f, 0.86f, v));
                            color *= 1f + ends * (behind < 0f ? 0.16f * (1f - Soft(0f, 0.03f, Mathf.Abs(behind + 0.016f))) : -0.3f * (1f - Soft(0f, 0.04f, behind)));
                            float cheek = Mathf.Abs(u - gill * 0.72f - 0.03f * Mathf.Cos((v - 0.4f) * 5f) + 0.02f);
                            color *= 1f - 0.16f * (1f - Soft(0f, 0.008f, cheek)) * Soft(0.16f, 0.26f, v) * (1f - Soft(0.52f, 0.62f, v));
                        }
                    }

                    float mouthLong = fish.Is(FishExtra.Lantern) ? 0.15f : fish.Is(FishExtra.Teeth) ? 0.11f : fish.name == "Largemouth Bass" ? 0.13f : puffer ? 0.025f : 0.06f, mouthAt = (fish.Is(FishExtra.Lantern) ? 0.44f : 0.42f) - u * (fish.Is(FishExtra.Lantern) ? 0.3f : 0.5f);
                    if (u < mouthLong && !fish.Is(FishExtra.Hammer))
                        color *= Mathf.Lerp(0.25f, 1f, Soft(0f, fish.Is(FishExtra.Lantern) ? 0.05f : 0.022f, Mathf.Abs(v - mouthAt)));
                    if (fine && u < mouthLong * 1.15f && !fish.Is(FishExtra.Hammer))
                        color = Color.Lerp(color, Color.Lerp(fish.belly, Color.white, 0.3f), 0.4f * (1f - Soft(0f, 0.028f, Mathf.Abs(Mathf.Abs(v - mouthAt) - 0.05f))) * (1f - Soft(0.8f, 1.15f, u / mouthLong)));
                    if (banana)
                        color = Color.Lerp(color, C(96, 70, 32), 1f - Soft(0.015f, 0.05f, u));

                    // The maps have no lights for it, so a bit of light and a wet shine are part of the paint
                    float light = Mathf.Lerp(0.74f, 1f, Soft(0f, 0.55f, v)), shine = (1f - Soft(0f, 0.07f, Mathf.Abs(v - 0.72f))) * 0.16f * (0.6f + 0.4f * Mathf.PerlinNoise(u * 20f, 1f));
                    color = color * light + Color.white * shine;
                    if (glows)
                        color = Color.Lerp(color, fish.mark, mark);
                    color.a = 1f;
                    pixels[y * Wide + x] = color;
                }

            for (int y = body; y < High; y++)
                for (int x = 0; x < Wide; x++)
                {
                    float u = x / (float)Wide, v = (y - body) / (float)(High - body);
                    Color color;
                    if (u < FinWide)
                    {
                        float ray = Mathf.Abs(Mathf.Sin(u / FinWide * Mathf.PI * 15f));
                        color = (Color)fish.fin * Mathf.Lerp(0.68f, 1.05f, Soft(0.05f, 0.45f, ray)) * Mathf.Lerp(0.85f, 1.1f, v);
                        if (fine)
                        {
                            // The rays split on their way out, with thin skin between them
                            float split = Mathf.Abs(Mathf.Sin(u / FinWide * Mathf.PI * 45f)), seam = Mathf.Abs(Mathf.Sin(v * 40f + Mathf.Floor(u / FinWide * 15f) * 2f));
                            color *= 1f - 0.2f * (1f - Soft(0.04f, 0.4f, split)) * Soft(0.35f, 0.75f, v);
                            color = Color.Lerp(color, Color.white, 0.1f * Soft(0.6f, 1f, ray) * Soft(0.2f, 0.8f, v));
                            color *= 1f - 0.12f * (1f - Soft(0.05f, 0.3f, seam)) * (1f - Soft(0.1f, 0.3f, ray));
                            color *= 1f - 0.25f * Soft(0.94f, 1f, v);
                        }
                        color = Color.Lerp(fish.side, color, Soft(0f, 0.3f, v));
                        if (fish.name == "Clownfish")
                            color = Color.Lerp(color, C(22, 16, 18), Soft(0.82f, 0.88f, v));
                        else if (fish.name == "Blue Tang")
                            color = Color.Lerp(fish.fin, fish.mark, Soft(0.86f, 0.92f, v));
                        if (fish.Is(FishExtra.Scaleless) && fish.tail == FishTail.Fork && fish.Is(FishExtra.Hammer))
                            color = Color.Lerp(fish.side, fish.fin, v);
                    }
                    else if (u < 0.875f)
                    {
                        float far = new Vector2((u - 0.8125f) / 0.125f, v - 0.5f).magnitude * 2f;
                        bool bright = glows || fish.Is(FishExtra.Lantern);
                        color = far < 0.42f ? new Color(0.02f, 0.02f, 0.03f) : far < 0.47f ? new Color(0.15f, 0.11f, 0.05f) : far < 0.84f ? Color.Lerp(bright ? new Color(0.55f, 1f, 0.9f) : new Color(1f, 0.82f, 0.32f), new Color(0.72f, 0.48f, 0.14f), (far - 0.47f) * 1.6f) : (Color)fish.back * 0.45f;
                        if (fine)
                        {
                            float turn = Mathf.Atan2(v - 0.5f, (u - 0.8125f) / 0.125f);
                            if (far > 0.45f && far < 0.86f)
                                color *= (0.86f + 0.3f * Mathf.PerlinNoise(turn * 9f + 40f, far * 3f)) * Mathf.Lerp(1.12f, 0.8f, Soft(0.5f, 0.86f, far));
                            color *= 1f - 0.5f * (1f - Soft(0f, 0.06f, Mathf.Abs(far - 0.85f)));
                            color = Color.Lerp(color, Color.white, 0.35f * (1f - Soft(0.03f, 0.06f, Mathf.Abs(far - 0.62f))) * Soft(0.75f, 1f, Mathf.Cos(turn + 0.9f)));
                        }
                        if (new Vector2((u - 0.8125f) / 0.125f + 0.12f, v - 0.63f).magnitude < 0.065f)
                            color = Color.white;
                    }
                    else
                    {
                        int which = (u < 0.9375f ? 0 : 1) + (v < 0.5f ? 0 : 2);
                        color = which == 0 ? (Color)fish.back * 0.72f : which == 1 ? (Color)fish.mark : which == 2 ? Color.Lerp(fish.belly, fish.fin, 0.4f) : fish.Is(FishExtra.Lantern) ? new Color(0.78f, 1f, 0.9f) : new Color(0.97f, 0.96f, 0.9f);
                    }
                    color.a = 1f;
                    pixels[y * Wide + x] = color;
                }
            return pixels;
        }

        #endregion
    }

    /// <summary>Bends a fish from side to side. Set how wild it is.</summary>
    public sealed class FishBody : MonoBehaviour
    {
        public float wild = 0.5f;
        // In lengths of the fish, so a big one gets its details from further away
        private const float Near = 5f;
        private sealed class Look
        {
            public Mesh mesh;
            public Vector3[] rest, bent;
            public Material skin;

            public Look(Mesh mesh, Material skin)
            {
                this.mesh = mesh;
                this.skin = skin;
                rest = mesh.vertices;
                bent = new Vector3[rest.Length];
            }
        }

        private Look far, fine, shown;
        private int kind;
        private bool asked;
        private float phase;

        internal void Take(Mesh shape, int fish)
        {
            kind = fish;
            shown = far = new Look(shape, FishModels.Skin(fish, false));
            phase = UnityEngine.Random.value * 6f;
        }

        private void Update()
        {
            if (!ToyPlayer.Ready)
                return;
            float away = (transform.position - ToyPlayer.Head).magnitude, near = Near * transform.lossyScale.x + 0.4f * ToyPlayer.Scale;
            if (away < near && !asked)
                Sharpen();
            Look now = fine != null && away < (shown == fine ? near * 1.2f : near) ? fine : far;
            if (now != shown)
            {
                shown = now;
                GetComponent<MeshFilter>().sharedMesh = now.mesh;
                GetComponent<MeshRenderer>().sharedMaterial = now.skin;
                Bend(0f);
            }
            if (wild >= 0.01f && away < 30f)
                Bend(Time.deltaTime);
        }

        private async void Sharpen()
        {
            asked = true;
            FishModels.Builder made = await Task.Run(() => FishModels.Shape(FishModels.All[kind], true));
            if (this == null || !ToyWorld.Exists)
                return;
            fine = new Look(made.Make(), FishModels.Skin(kind, true));
            OwnedAssets.Track(gameObject, fine.mesh);
        }

        internal void Bend(float delta)
        {
            phase += delta * Mathf.Lerp(5f, 26f, wild);
            float strength = Mathf.Lerp(0.05f, 0.17f, wild);
            for (int i = 0; i < shown.rest.Length; i++)
            {
                Vector3 point = shown.rest[i];
                float back = 0.5f - point.z;
                point.x += Mathf.Sin(phase - back * 4.2f) * strength * (0.12f + back * back);
                shown.bent[i] = point;
            }
            shown.mesh.SetVertices(shown.bent);
        }
    }
}
