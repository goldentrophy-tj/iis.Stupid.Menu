/*
 * ii's Stupid Menu  Modules/Classes/Phone/PhoneLook.cs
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
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace iiMenu.Modules.Classes.Phone
{
    /// <summary>The settings of the phone, and the colors they stand for.</summary>
    public static class PhoneLook
    {
        public const int Smallest = 5, Biggest = 30, ThemeWallpaper = 1, PhotoWallpaper = 8;

        public static int Scale = 10, Case, Wallpaper, Ringtone, Spot, Zoom = 10;
        public static float Brightness = 1f, Volume = 1f;
        public static bool Vibrate = true;
        public const int LeastZoom = 5, MostZoom = 100;

        /// <summary>The FOV of a phone camera with the zoom on it.</summary>
        public static float Fov(float plain) => 2f * Mathf.Atan(Mathf.Tan(plain * 0.5f * Mathf.Deg2Rad) * 10f / Zoom) * Mathf.Rad2Deg;

        private static readonly (string name, Color32 color)[] cases =
        {
            ("Default", default), ("Black", ToyKit.Rgb(38, 40, 46)), ("White", ToyKit.Rgb(236, 238, 242)), ("Red", ToyKit.Rgb(206, 54, 52)), ("Orange", ToyKit.Rgb(236, 128, 42)), ("Yellow", ToyKit.Rgb(242, 202, 62)),
            ("Green", ToyKit.Rgb(74, 172, 92)), ("Mint", ToyKit.Rgb(150, 224, 196)), ("Blue", ToyKit.Rgb(58, 112, 220)), ("Purple", ToyKit.Rgb(132, 84, 208)), ("Pink", ToyKit.Rgb(244, 146, 188)), ("Gold", ToyKit.Rgb(214, 176, 104)),
            ("Menu Theme", default), ("Rainbow", default)
        };
        private static readonly (string name, Color32 top, Color32 bottom)[] wallpapers =
        {
            ("Dark", default, default), ("Menu Theme", default, default), ("Midnight", ToyKit.Rgb(18, 22, 66), ToyKit.Rgb(84, 44, 120)), ("Sunset", ToyKit.Rgb(72, 40, 116), ToyKit.Rgb(238, 122, 78)), ("Ocean", ToyKit.Rgb(12, 52, 96), ToyKit.Rgb(34, 152, 160)),
            ("Forest", ToyKit.Rgb(18, 48, 42), ToyKit.Rgb(92, 146, 74)), ("Candy", ToyKit.Rgb(196, 78, 138), ToyKit.Rgb(108, 98, 210)), ("Stars", ToyKit.Rgb(6, 8, 22), ToyKit.Rgb(30, 34, 72)), ("Newest Photo", default, default)
        };

        public static readonly string[] CaseNames = Array.ConvertAll(cases, one => one.name), WallpaperNames = Array.ConvertAll(wallpapers, one => one.name);
        public static readonly string[] RingtoneNames = { "Classic", "Chime", "Bounce", "Retro" }, SpotNames = { "In Front", "Left Hip", "Right Hip" };

        public static bool StockCase => Case == 0;
        public static bool RainbowCase => Case == cases.Length - 1;
        public static Color Rainbow => Color.HSVToRGB(Time.unscaledTime * 0.12f % 1f, 0.7f, 0.95f);
        public static Color CaseColor => RainbowCase ? Rainbow : Case == cases.Length - 2 ? ToyPlayer.PanelColor : (Color)cases[Case].color;

        /// <summary>Draws the wallpaper into the texture, with the round corners of the screen.</summary>
        public static void DrawWallpaper(Texture2D texture, int wallpaper)
        {
            int wide = texture.width, high = texture.height;
            (_, Color32 top, Color32 bottom) = wallpapers[wallpaper];
            Color32[] pixels = new Color32[wide * high];
            for (int y = 0; y < high; y++)
            {
                Color32 row = Color32.Lerp(bottom, top, y / (high - 1f));
                for (int x = 0; x < wide; x++)
                    pixels[y * wide + x] = row;
            }
            if (WallpaperNames[wallpaper] == "Stars")
            {
                Random random = new Random(7);
                for (int i = 0; i < 90; i++)
                {
                    int at = random.Next(1, high - 1) * wide + random.Next(1, wide - 1);
                    byte light = (byte)random.Next(120, 256);
                    pixels[at] = new Color32(light, light, 255, 255);
                    if (i % 6 == 0)
                        pixels[at + 1] = pixels[at - 1] = pixels[at + wide] = pixels[at - wide] = new Color32(130, 135, 190, 255);
                }
            }
            float corner = wide * 34f / 440f;
            for (int y = 0; y < high; y++)
                for (int x = 0; x < wide; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - (wide - 1) * 0.5f) - (wide * 0.5f - corner)), dy = Mathf.Max(0f, Mathf.Abs(y - (high - 1) * 0.5f) - (high * 0.5f - corner));
                    pixels[y * wide + x].a = (byte)(255f * Mathf.Clamp01(corner - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }
    }

    /// <summary>The body of a phone. The case is its own part, so it can have any color.</summary>
    public sealed class PhoneCase
    {
        public const float Width = 0.105f, High = 0.215f, Thick = 0.011f;
        public static readonly Vector3 ShotButton = new Vector3(Width * 0.505f, 0.08f, 0f);

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock tint;
        private Mesh mesh, stockCase, plainCase;
        private MeshFilter shell;
        private MeshRenderer shellRenderer;
        private Color painted = Color.clear;

        public void Build(Transform parent)
        {
            Color32 black = ToyKit.Rgb(24, 25, 29), glass = ToyKit.Rgb(10, 11, 14);
            mesh = Take(new ToyMesh().Box(new Vector3(0f, 0f, -Thick * 0.5f), new Vector3(Width * 0.97f, High * 0.985f, 0.001f), black).Box(new Vector3(0.024f, 0.077f, Thick * 0.5f + 0.001f), new Vector3(0.042f, 0.042f, 0.004f), black)
                .Tube(new Vector3(0.033f, 0.086f, Thick * 0.5f), new Vector3(0.033f, 0.086f, Thick * 0.5f + 0.005f), 0.008f, 0.008f, glass, 12).Tube(new Vector3(0.015f, 0.068f, Thick * 0.5f), new Vector3(0.015f, 0.068f, Thick * 0.5f + 0.005f), 0.008f, 0.008f, glass, 12)
                .Tube(new Vector3(0.015f, 0.087f, Thick * 0.5f), new Vector3(0.015f, 0.087f, Thick * 0.5f + 0.004f), 0.004f, 0.004f, ToyKit.Rgb(255, 246, 214), 8).Box(new Vector3(Width * 0.505f, 0.04f, 0f), new Vector3(0.002f, 0.03f, 0.004f), black).Box(ShotButton, new Vector3(0.002f, 0.018f, 0.004f), black)
                .Make("Model", parent), out _);
            stockCase = Take(Shell(ToyKit.Rgb(72, 76, 86), ToyKit.Rgb(46, 62, 92)).Make("Case", parent), out shell);
            plainCase = Shell(ToyKit.Rgb(214, 214, 214), ToyKit.Rgb(255, 255, 255)).Build();
            shellRenderer = shell.GetComponent<MeshRenderer>();
            tint = new MaterialPropertyBlock();
        }

        private static Mesh Take(GameObject made, out MeshFilter filter)
        {
            filter = made.GetComponent<MeshFilter>();
            return filter.sharedMesh;
        }

        private static ToyMesh Shell(Color32 rim, Color32 back) =>
            new ToyMesh().Box(Vector3.zero, new Vector3(Width, High, Thick), rim).Box(new Vector3(0f, 0f, Thick * 0.5f), new Vector3(Width * 0.97f, High * 0.985f, 0.001f), back);

        public void Paint(bool stock, Color color)
        {
            if (stock)
                color = Color.white;
            Mesh wanted = stock ? stockCase : plainCase;
            if (color == painted && shell.sharedMesh == wanted)
                return;
            painted = color;
            shell.sharedMesh = wanted;
            tint.SetColor(BaseColor, color);
            shellRenderer.SetPropertyBlock(stock ? null : tint);
        }

        public void Free()
        {
            foreach (Mesh one in new[] { mesh, stockCase, plainCase })
                if (one != null)
                    Object.Destroy(one);
        }
    }

    /// <summary>Every screen a phone can be on. The place in the list is what goes over the network, so new ones go at the end.</summary>
    public static class PhoneIcons
    {
        public const int Home = 0, Camera = 1, Photos = 2, Clock = 3, Music = 4, Light = 5, People = 6, Games = 7, Calculator = 8, Notes = 9, Paint = 10, Find = 11, Weather = 12, Room = 13, Settings = 14, Call = 15,
            Snake = 16, Flappy = 17, Merge = 18, Blocks = 19, Mines = 20, Breakout = 21, TicTacToe = 22, ConnectFour = 23;

        private static readonly Color dark = new Color(0.07f, 0.08f, 0.1f);

        public static readonly (string name, Color color)[] All =
        {
            ("Home", new Color(0.2f, 0.22f, 0.27f)), ("Camera", new Color(0.36f, 0.4f, 0.48f)), ("Photos", new Color(0.2f, 0.55f, 0.85f)), ("Clock", new Color(0.14f, 0.15f, 0.18f)), ("Music", new Color(0.86f, 0.26f, 0.42f)), ("Light", new Color(0.9f, 0.66f, 0.16f)),
            ("People", new Color(0.22f, 0.66f, 0.38f)), ("Games", new Color(0.48f, 0.34f, 0.82f)), ("Calculator", new Color(0.92f, 0.5f, 0.18f)), ("Notes", new Color(0.94f, 0.8f, 0.34f)), ("Paint", new Color(0.14f, 0.62f, 0.66f)), ("Find", new Color(0.16f, 0.4f, 0.3f)),
            ("Weather", new Color(0.3f, 0.6f, 0.9f)), ("Room", new Color(0.62f, 0.42f, 0.3f)), ("Settings", new Color(0.42f, 0.44f, 0.5f)), ("Call", new Color(0.22f, 0.66f, 0.38f)),
            ("Snake", new Color(0.24f, 0.56f, 0.26f)), ("Flappy", new Color(0.32f, 0.68f, 0.84f)), ("2048", new Color(0.86f, 0.62f, 0.3f)), ("Blocks", new Color(0.24f, 0.28f, 0.62f)), ("Mines", new Color(0.5f, 0.54f, 0.6f)), ("Breakout", new Color(0.72f, 0.26f, 0.36f)),
            ("Tic Tac Toe", new Color(0.2f, 0.5f, 0.62f)), ("Four in a Row", new Color(0.18f, 0.36f, 0.78f))
        };

        /// <summary>Where a page has to be for the icon in its top left corner to have this middle.</summary>
        public static Vector2 Center(ToyPanel panel, Vector2 middle, float scale) =>
            new Vector2(middle.x + (panel.size.x * 0.5f - 56f) * scale, -middle.y - (panel.size.y * 0.5f - 56f) * scale);

        /// <summary>The picture of an app, 112 pixels wide and high.</summary>
        public static void Draw(ToyPanel panel, Transform icon, int app, bool back = true)
        {
            Color color = All[app].color, white = Color.white;
            void Box(float x, float y, float wide, float high, Color paint, float corner = 4f, float turn = 0f) => panel.Box(icon, new Rect(x, y, wide, high), paint, corner, turn);

            if (back)
                Box(0f, 0f, 112f, 112f, color, 14f);
            switch (app)
            {
                case Home:
                    for (int i = 0; i < 9; i++)
                        Box(24f + i % 3 * 24f, 24f + i / 3 * 24f, 16f, 16f, white);
                    break;
                case Camera:
                    Box(22f, 36f, 68f, 48f, white, 10f);
                    Box(42f, 28f, 28f, 14f, white, 5f);
                    Box(41f, 44f, 30f, 30f, new Color(0.2f, 0.24f, 0.32f), 15f);
                    break;
                case Photos:
                    Box(20f, 28f, 72f, 56f, white, 9f);
                    Box(68f, 36f, 14f, 14f, new Color(1f, 0.75f, 0.2f), 7f);
                    Box(34f, 50f, 26f, 26f, new Color(0.25f, 0.65f, 0.4f), 2f, 45f);
                    break;
                case Clock:
                    Box(18f, 18f, 76f, 76f, white, 38f);
                    Box(53f, 28f, 6f, 30f, dark, 3f);
                    Box(54f, 53f, 26f, 6f, dark, 3f);
                    break;
                case Music:
                    Box(30f, 66f, 24f, 18f, white, 9f);
                    Box(64f, 60f, 24f, 18f, white, 9f);
                    Box(48f, 28f, 6f, 48f, white, 2f);
                    Box(82f, 22f, 6f, 48f, white, 2f);
                    Box(48f, 24f, 40f, 10f, white, 2f, 8f);
                    break;
                case Light:
                    Box(44f, 48f, 24f, 44f, white, 5f);
                    Box(36f, 26f, 40f, 24f, white, 6f);
                    Box(52f, 56f, 8f, 12f, color);
                    break;
                case People:
                    Box(20f, 24f, 72f, 52f, white, 16f);
                    Box(32f, 64f, 22f, 22f, white, 2f, 45f);
                    for (int i = 0; i < 3; i++)
                        Box(34f + i * 17f, 45f, 10f, 10f, color, 5f);
                    break;
                case Games:
                    Box(16f, 36f, 80f, 44f, white, 20f);
                    Box(28f, 54f, 24f, 8f, color, 2f);
                    Box(36f, 46f, 8f, 24f, color, 2f);
                    Box(64f, 58f, 11f, 11f, color, 5.5f);
                    Box(76f, 47f, 11f, 11f, color, 5.5f);
                    break;
                case Calculator:
                    Box(28f, 16f, 56f, 80f, white, 8f);
                    Box(35f, 24f, 42f, 16f, color, 3f);
                    for (int i = 0; i < 9; i++)
                        Box(35f + i % 3 * 15f, 48f + i / 3 * 14f, 11f, 10f, color, 3f);
                    break;
                case Notes:
                    Box(26f, 18f, 60f, 76f, white, 6f);
                    for (int i = 0; i < 4; i++)
                        Box(35f, 32f + i * 13f, i == 3 ? 26f : 42f, 6f, new Color(0.45f, 0.4f, 0.28f), 3f);
                    break;
                case Paint:
                    Box(52f, 14f, 14f, 56f, white, 5f, -35f);
                    Box(26f, 62f, 28f, 26f, new Color(1f, 0.56f, 0.3f), 12f, -35f);
                    break;
                case Find:
                    Box(18f, 18f, 76f, 76f, new Color(0.5f, 0.9f, 0.62f), 38f);
                    Box(24f, 24f, 64f, 64f, color, 32f);
                    Box(50f, 50f, 12f, 12f, white, 6f);
                    Box(68f, 36f, 11f, 11f, new Color(0.5f, 0.9f, 0.62f), 5.5f);
                    Box(34f, 62f, 11f, 11f, new Color(0.5f, 0.9f, 0.62f), 5.5f);
                    break;
                case Weather:
                    Box(50f, 18f, 40f, 40f, new Color(1f, 0.84f, 0.3f), 20f);
                    Box(18f, 54f, 72f, 30f, white, 15f);
                    Box(34f, 38f, 38f, 38f, white, 19f);
                    break;
                case Room:
                    Box(30f, 16f, 52f, 80f, white, 5f);
                    Box(66f, 54f, 9f, 9f, color, 4.5f);
                    break;
                case Settings:
                    for (int i = 0; i < 4; i++)
                        Box(48f, 16f, 16f, 80f, white, 3f, i * 45f);
                    Box(28f, 28f, 56f, 56f, white, 28f);
                    Box(43f, 43f, 26f, 26f, color, 13f);
                    break;
                case Call:
                    Box(34f, 30f, 14f, 58f, white, 7f, 35f);
                    Box(26f, 24f, 26f, 22f, white, 7f, 35f);
                    Box(58f, 68f, 26f, 22f, white, 7f, 35f);
                    Box(43f, 27f, 14f, 62f, white, 7f, 35f);
                    break;
                case Snake:
                    Box(22f, 70f, 66f, 16f, white, 8f);
                    Box(72f, 46f, 16f, 40f, white, 8f);
                    Box(34f, 46f, 54f, 16f, white, 8f);
                    Box(34f, 24f, 16f, 38f, white, 8f);
                    Box(62f, 24f, 14f, 14f, new Color(1f, 0.36f, 0.3f), 7f);
                    break;
                case Flappy:
                    Box(66f, 0f, 24f, 34f, new Color(0.4f, 0.78f, 0.34f), 2f);
                    Box(66f, 76f, 24f, 36f, new Color(0.4f, 0.78f, 0.34f), 2f);
                    Box(18f, 36f, 40f, 38f, new Color(0.36f, 0.24f, 0.18f), 18f);
                    Box(32f, 44f, 26f, 22f, new Color(0.86f, 0.66f, 0.5f), 10f);
                    Box(42f, 48f, 6f, 8f, dark, 3f);
                    break;
                case Merge:
                    Box(20f, 20f, 34f, 34f, white, 6f);
                    Box(58f, 20f, 34f, 34f, new Color(1f, 0.9f, 0.7f), 6f);
                    Box(20f, 58f, 34f, 34f, new Color(1f, 0.82f, 0.5f), 6f);
                    Box(58f, 58f, 34f, 34f, new Color(0.95f, 0.45f, 0.25f), 6f);
                    break;
                case Blocks:
                    for (int i = 0; i < 3; i++)
                        Box(17f + i * 26f, 58f, 24f, 24f, new Color(0.85f, 0.5f, 0.95f), 3f);
                    Box(43f, 32f, 24f, 24f, new Color(0.85f, 0.5f, 0.95f), 3f);
                    break;
                case Mines:
                    for (int i = 0; i < 4; i++)
                        Box(52f, 18f, 8f, 76f, dark, 3f, i * 45f);
                    Box(29f, 29f, 54f, 54f, dark, 27f);
                    Box(41f, 39f, 13f, 13f, white, 6.5f);
                    break;
                case Breakout:
                    for (int i = 0; i < 6; i++)
                        Box(16f + i % 3 * 28f, 20f + i / 3 * 16f, 24f, 12f, i < 3 ? new Color(1f, 0.75f, 0.3f) : new Color(0.5f, 0.85f, 1f), 3f);
                    Box(50f, 58f, 13f, 13f, white, 6.5f);
                    Box(32f, 84f, 48f, 9f, white, 4f);
                    break;
                case TicTacToe:
                    Box(43f, 20f, 6f, 72f, white, 3f);
                    Box(66f, 20f, 6f, 72f, white, 3f);
                    Box(21f, 42f, 72f, 6f, white, 3f);
                    Box(21f, 65f, 72f, 6f, white, 3f);
                    break;
                case ConnectFour:
                    for (int i = 0; i < 9; i++)
                        Box(20f + i % 3 * 26f, 20f + i / 3 * 26f, 20f, 20f, i == 2 || i == 4 || i == 6 ? new Color(1f, 0.8f, 0.25f) : i == 3 || i == 7 || i == 8 ? new Color(0.95f, 0.32f, 0.3f) : new Color(0.1f, 0.2f, 0.5f), 10f);
                    break;
            }
        }
    }

    /// <summary>The sounds of the phone that are not recordings, made the first time they are needed.</summary>
    public static class PhoneSounds
    {
        private const int Rate = 22050;
        private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        public static AudioClip Get(string name)
        {
            if (clips.TryGetValue(name, out AudioClip clip))
                return clip;
            float[] samples = Make(name);
            clip = AudioClip.Create($"iiMenu_Phone_{name}", samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clips[name] = clip;
        }

        public static float[] Make(string name)
        {
            switch (name)
            {
                case "ring0": return Tones(0f, 0.09f, 880f, 0f, 1108f, 0.1f, 880f, 0.2f, 1108f, 0.3f, 880f, 0.4f, 1108f, 0.5f, 880f, 0.6f, 1108f, 0.7f);
                case "ring1": return Tones(0f, 0.7f, 1318f, 0f, 1046f, 0.22f, 1174f, 0.44f, 784f, 0.66f);
                case "ring2": return Tones(0f, 0.22f, 523f, 0f, 659f, 0.14f, 784f, 0.28f, 1046f, 0.42f, 784f, 0.7f, 1046f, 0.84f);
                case "ring3": return Tones(1f, 0.1f, 660f, 0f, 660f, 0.14f, 660f, 0.35f, 523f, 0.56f, 660f, 0.7f, 784f, 0.98f);
                case "text": return Tones(0f, 0.25f, 1174f, 0f, 1568f, 0.09f);
                case "eat": return Tones(0.4f, 0.07f, 740f, 0f, 988f, 0.05f);
                case "hop": return Tones(0.3f, 0.06f, 520f, 0f, 700f, 0.03f);
                case "hit": return Tones(0.6f, 0.05f, 330f, 0f);
                case "good": return Tones(0.2f, 0.16f, 659f, 0f, 784f, 0.09f, 1046f, 0.18f);
                default: return Tones(0.6f, 0.2f, 392f, 0f, 330f, 0.16f, 262f, 0.32f);
            }
        }

        // Pairs of a pitch and when it starts. A harder sound is closer to a square wave, like an old handheld.
        private static float[] Tones(float hard, float length, params float[] notes)
        {
            float[] samples = new float[(int)((notes[notes.Length - 1] + length * 2f) * Rate)];
            for (int note = 0; note < notes.Length; note += 2)
            {
                int start = (int)(notes[note + 1] * Rate);
                for (int i = 0; i < length * 2f * Rate && start + i < samples.Length; i++)
                {
                    float time = i / (float)Rate, wave = Mathf.Sin(time * notes[note] * Mathf.PI * 2f);
                    wave = Mathf.Lerp(wave, Mathf.Sign(wave) * 0.5f, hard);
                    samples[start + i] += wave * 0.4f * Mathf.Min(1f, time * 300f) * Mathf.Exp(-time * 3f / length);
                }
            }
            for (int i = 0; i < samples.Length; i++)
                samples[i] = Mathf.Clamp(samples[i], -1f, 1f);
            return samples;
        }

        public static void Free()
        {
            foreach (AudioClip clip in clips.Values)
                Object.Destroy(clip);
            clips.Clear();
        }
    }
}
