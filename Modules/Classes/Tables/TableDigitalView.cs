/*
 * ii's Stupid Menu  Modules/Classes/Tables/TableDigitalView.cs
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
using iiMenu.Libraries.Audio;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Tables
{
    public sealed partial class GameTable
    {
        private const int MainSpot = 101, LessSpot = 102, MoreSpot = 103;
        private int page;
        private DigitalScreen screen;

        private string Picker()
        {
            if (!mine)
                return $"{TableNet.NameOf(owner)} is picking a game";
            page = Mathf.Clamp(page, 0, TablePages.All.Count - 1);
            (string name, int[] games) = TablePages.All[page];
            for (int i = 0; i < games.Length; i++)
            {
                int game = games[i];
                Button(i, TableRules.Names[game], () => Pick(game));
            }
            bool more = page < TablePages.All.Count - 1;
            if (page > 0)
                Button(more ? 9 : 10, "Previous", () => { page--; dirty = true; });
            if (more)
                Button(10, "Next", () => { page++; dirty = true; });
            LockButton(11);
            return $"Pick a game\n{name}, page {page + 1} of {TablePages.All.Count}";
        }

        private void MoveScreen()
        {
            if (playing && shown is DigitalRules game)
                screen?.Update(game);
            else if (screen != null)
            {
                screen.Remove();
                screen = null;
            }
        }

        private string DrawDigital(DigitalRules game)
        {
            if (screen == null || screen.Kind != kind)
            {
                screen?.Remove();
                screen = DigitalScreen.Make(kind, game, root.transform);
            }
            screen.Draw(game);
            view.Put(900, "cabinet" + screen.Skin, Vector3.zero);

            if (Seat < 0)
                return null;
            bool live = game.Phase == DigitalRules.Live;
            string main = live ? game is VideoPokerRules ? "Draw" : game.CanStop ? "Cash Out" : null
                : game is SlotsRules ? "Spin" : game is CrashRules ? "Launch" : game is PlinkoRules ? "Drop" : game is DiceRules ? "Roll" : game is KenoRules ? "Draw" : game is VideoPokerRules ? "Deal" : game is CoinRules coin ? coin.Side == 0 ? "Flip Heads" : "Flip Tails" : "Play";
            if (main != null)
            {
                Button(0, main, () => Tap(MainSpot), true);
                Knob(MainSpot, live && !(game is VideoPokerRules) ? "push1" : "push0", 0f, 0.04f);
            }
            if (!live)
            {
                Button(1, "Bet Less", () => Tap(LessSpot));
                Button(2, "Bet More", () => Tap(MoreSpot));
                Knob(LessSpot, "push2", -0.17f, 0.028f);
                Knob(MoreSpot, "push3", 0.17f, 0.028f);
            }
            Options(game, live);
            return null;
        }

        private void Knob(int spot, string look, float x, float reach)
        {
            Quaternion lean = Quaternion.Euler(-8f, 0f, 0f);
            Vector3 at = new Vector3(x, 0.0225f, -0.285f);
            view.Put(spot, look, at, lean);
            view.Spot(spot, at + Vector3.up * 0.012f, new Vector3(reach, 0.012f, reach), true, lean);
        }

        private void Choice(int spot, string text, int action, int a, bool on = false) => Button(spot, text, () => Act(action, a), on);

        private void Screen(int spot, Rect area)
        {
            Vector3 center = DigitalScreen.Center + DigitalScreen.Lean * new Vector3((area.center.x - DigitalScreen.Wide * 0.5f) * DigitalScreen.Pixel, (DigitalScreen.High * 0.5f - area.center.y) * DigitalScreen.Pixel, 0f);
            view.Spot(spot, center, new Vector3(area.width * 0.5f * DigitalScreen.Pixel, 0.014f, area.height * 0.5f * DigitalScreen.Pixel), true, DigitalScreen.Lean * Quaternion.Euler(-90f, 0f, 0f));
        }

        private void Options(DigitalRules game, bool live)
        {
            switch (game)
            {
                case CrashRules crash when !live:
                    Choice(4, "Auto Less", DigitalRules.Set, crash.Auto - 1);
                    Choice(5, "Auto More", DigitalRules.Set, crash.Auto + 1);
                    Choice(6, "Auto Off", DigitalRules.Set, 0, crash.Auto == 0);
                    break;
                case MinesRules mines:
                    if (!live)
                    {
                        Choice(4, "Mines -1", DigitalRules.Set, mines.Count - 1);
                        Choice(5, "Mines +1", DigitalRules.Set, mines.Count + 1);
                        Choice(6, "Mines -5", DigitalRules.Set, Mathf.Max(1, mines.Count - 5));
                        Choice(7, "Mines +5", DigitalRules.Set, Mathf.Min(24, mines.Count + 5));
                        break;
                    }
                    for (int i = 0; i < 25; i++)
                        if (mines.Cells[i] == MinesRules.Closed)
                            Screen(i, MinesScreen.Tile(i));
                    break;
                case PlinkoRules plinko:
                    for (int i = 0; i < PlinkoRules.Risks.Length; i++)
                        Choice(4 + i, PlinkoRules.Risks[i], DigitalRules.Set, i, plinko.Risk == i);
                    break;
                case DiceRules dice:
                    Choice(3, dice.Up ? "Pick Under" : "Pick Over", DigitalRules.Pick, dice.Up ? 0 : 1);
                    Choice(4, "Chance -10", DigitalRules.Set, Mathf.Max(DiceRules.Fewest, dice.Chance - 10));
                    Choice(5, "Chance -1", DigitalRules.Set, dice.Chance - 1);
                    Choice(6, "Chance +1", DigitalRules.Set, dice.Chance + 1);
                    Choice(7, "Chance +10", DigitalRules.Set, Mathf.Min(DiceRules.Highest, dice.Chance + 10));
                    break;
                case HiLoRules hilo:
                    if (game.Phase != DigitalRules.Moving)
                        Choice(6, "Skip Card", DigitalRules.Set, 0);
                    if (!live)
                        break;
                    Choice(4, HiLoScreen.Says(hilo.Card, true), DigitalRules.Pick, 1);
                    Choice(5, HiLoScreen.Says(hilo.Card, false), DigitalRules.Pick, 0);
                    Screen(1, HiLoScreen.Up);
                    Screen(0, HiLoScreen.Down);
                    break;
                case KenoRules _:
                    Choice(4, "Add Random", DigitalRules.Set, 1);
                    Choice(5, "Clear", DigitalRules.Set, 0);
                    for (int i = 0; i < KenoRules.Spots; i++)
                        Screen(i, KenoScreen.Tile(i));
                    break;
                case VideoPokerRules poker when live:
                    for (int i = 0; i < 5; i++)
                    {
                        Choice(3 + i, poker.Held[i] ? $"Held {i + 1}" : $"Hold {i + 1}", DigitalRules.Pick, i, poker.Held[i]);
                        Screen(i, VideoPokerScreen.Place(i));
                    }
                    break;
                case LimboRules limbo:
                    Choice(4, "Target Less", DigitalRules.Set, limbo.Target - 1);
                    Choice(5, "Target More", DigitalRules.Set, limbo.Target + 1);
                    break;
                case CoinRules _:
                    for (int i = 0; i < 2; i++)
                    {
                        Choice(4 + i, i == 0 ? "Heads" : "Tails", live ? DigitalRules.Pick : DigitalRules.Go, i);
                        Screen(i, CoinScreen.Side(i));
                    }
                    break;
            }
            // The rest of the glass is one touch, so a sliding finger does not press every tile it meets
            Screen(-1, new Rect(0f, 0f, DigitalScreen.Wide, DigitalScreen.High));
        }

        private void TapDigital(DigitalRules game, int spot)
        {
            if (spot == MainSpot)
                Act(game.Phase == DigitalRules.Live ? DigitalRules.Cash : DigitalRules.Go, game.Phase != DigitalRules.Live && game is CoinRules coin ? coin.Side : 0);
            else if (spot == LessSpot || spot == MoreSpot)
                Act(spot == LessSpot ? DigitalRules.Less : DigitalRules.More);
            else if (spot >= 0)
                Act(game is CoinRules && game.Phase != DigitalRules.Live ? DigitalRules.Go : DigitalRules.Pick, spot);
        }
    }

    /// <summary>The pictures and cabinets of the machines, all painted in code.</summary>
    public static class DigitalArt
    {
        public const int Lemon = 0, Cherry = 1, Grape = 2, Banana = 3, Bell = 4, Gem = 5, Seven = 6, Star = 7, Bomb = 8, Rocket = 9, Monkey = 10, Boom = 11;
        public static readonly Color32[] Skins = { ToyKit.Rgb(214, 44, 52), ToyKit.Rgb(255, 122, 40), ToyKit.Rgb(30, 178, 166), ToyKit.Rgb(232, 72, 140), ToyKit.Rgb(52, 126, 240), ToyKit.Rgb(56, 172, 84), ToyKit.Rgb(238, 168, 36), ToyKit.Rgb(44, 78, 200), ToyKit.Rgb(120, 196, 60), ToyKit.Rgb(214, 158, 48) };
        private const int Size = 128, Across = 4;
        private static Texture2D icons;

        public static void Free()
        {
            if (icons != null)
                Object.Destroy(icons);
            icons = null;
        }

        public static void Show(RawImage image, int icon) => image.uvRect = new Rect(icon % Across / (float)Across, 1f - (icon / Across + 1f) / Across, 1f / Across, 1f / Across);

        /// <summary>The same sheet the cards on the table use.</summary>
        public static void ShowCard(RawImage image, int card)
        {
            int picture = card == TablePack.Hidden ? 54 : card;
            image.uvRect = new Rect(picture % 10 * 204f / 2048f, 1f - (picture / 10 + 1f) * 286f / 2048f, 204f / 2048f, 286f / 2048f);
        }

        public static ToyMesh Cabinet(ToyMesh mesh, int number)
        {
            Color32 skin = Skins[number % Skins.Length], dark = ToyKit.Rgb(34, 34, 44), steel = ToyKit.Rgb(96, 100, 116), lamp = ToyKit.Rgb(255, 226, 130);
            const float wide = DigitalScreen.Wide * DigitalScreen.Pixel, high = DigitalScreen.High * DigitalScreen.Pixel, edge = 0.016f;
            mesh.At(DigitalScreen.Center, new Vector3(DigitalScreen.Tilt, 0f, 0f));
            mesh.Box(new Vector3(0f, 0f, 0.034f), new Vector3(wide + 0.05f, high + 0.05f, 0.06f), dark, 0.94f, 0.94f);
            foreach (float side in new[] { -1f, 1f })
            {
                mesh.Box(new Vector3(side * (wide + edge) * 0.5f, 0f, 0f), new Vector3(edge, high + edge * 2f, 0.022f), skin);
                mesh.Box(new Vector3(0f, side * (high + edge) * 0.5f, 0f), new Vector3(wide, edge, 0.022f), skin);
                mesh.Tube(new Vector3(side * (wide * 0.5f + 0.022f), -high * 0.5f, 0f), new Vector3(side * (wide * 0.5f + 0.022f), high * 0.5f, 0f), 0.006f, 0.006f, lamp, 8, true);
            }
            mesh.Box(new Vector3(0f, high * 0.5f + 0.034f, 0.022f), new Vector3(wide * 0.72f, 0.036f, 0.05f), skin);
            for (int i = 0; i < 13; i++)
                mesh.Ball(new Vector3((i - 6) * wide * 0.054f, high * 0.5f + 0.034f, -0.004f), Vector3.one * 0.0062f, i % 2 == 0 ? lamp : ToyKit.Rgb(255, 255, 255), 5, 8, true);

            mesh.At(Vector3.zero);
            mesh.Box(new Vector3(0f, 0.022f, -0.015f), new Vector3(wide * 0.8f, 0.046f, 0.17f), dark);
            const float x = wide * 0.5f, front = -0.36f, back = -0.12f, low = 0.012f, top = 0.044f;
            Vector3 a = new Vector3(-x, low, front), b = new Vector3(-x, top, back), c = new Vector3(x, top, back), d = new Vector3(x, low, front);
            Vector3 down = Vector3.up * -0.001f;
            Vector3 Floor(Vector3 point) => new Vector3(point.x, down.y, point.z);
            mesh.Quad(a, b, c, d, dark);
            mesh.Quad(Floor(a), a, d, Floor(d), skin);
            mesh.Quad(Floor(b), b, a, Floor(a), skin);
            mesh.Quad(Floor(d), d, c, Floor(c), skin);
            mesh.Quad(Floor(c), c, b, Floor(b), dark);
            Vector3 On(float across, float along) => Vector3.Lerp(a, b, along) + Vector3.right * (across + x) + Vector3.up * 0.0008f;
            mesh.Quad(On(-x, 0f), On(-x, 0.03f), On(x, 0.03f), On(x, 0f), lamp, true);
            mesh.Quad(On(-x * 0.86f, 0.1f), On(-x * 0.86f, 0.58f), On(x * 0.86f, 0.58f), On(x * 0.86f, 0.1f), steel);
            return mesh;
        }

        /// <summary>0 starts, 1 stops, 2 and 3 are less and more.</summary>
        public static ToyMesh Push(ToyMesh mesh, int number)
        {
            float radius = number < 2 ? 0.036f : 0.024f;
            Color32 color = number == 0 ? ToyKit.Rgb(60, 200, 90) : number == 1 ? ToyKit.Rgb(255, 176, 40) : ToyKit.Rgb(236, 236, 240);
            mesh.Tube(Vector3.zero, Vector3.up * 0.005f, radius + 0.006f, radius + 0.004f, ToyKit.Rgb(24, 24, 30), 24);
            mesh.Tube(Vector3.up * 0.004f, Vector3.up * 0.013f, radius, radius * 0.94f, color, 24, caps: false);
            mesh.Tube(Vector3.up * 0.013f, Vector3.up * 0.016f, radius * 0.94f, radius * 0.74f, color, 24);
            Color32 mark = ToyKit.Rgb(34, 34, 44);
            if (number == 0)
                return mesh.Tri(new Vector3(-0.01f, 0.0165f, -0.015f), new Vector3(-0.01f, 0.0165f, 0.015f), new Vector3(0.016f, 0.0165f, 0f), mark);
            if (number == 1)
                return mesh.Box(Vector3.up * 0.0163f, new Vector3(0.024f, 0.001f, 0.024f), mark);
            mesh.Box(Vector3.up * 0.0163f, new Vector3(0.022f, 0.001f, 0.005f), mark);
            return number == 3 ? mesh.Box(Vector3.up * 0.0163f, new Vector3(0.005f, 0.001f, 0.022f), mark) : mesh;
        }

        #region Pictures

        private static Color[] pixels;
        private static int left, below;
        private static Task<Color[]> paint;

        /// <summary>Paints them on another thread, so they are there by the time a machine is.</summary>
        public static void Warm()
        {
            if (icons == null && paint == null)
                paint = Task.Run(PaintAll);
        }

        private static Color[] PaintAll()
        {
            pixels = new Color[Size * Across * Size * Across];
            for (int icon = 0; icon < 12; icon++)
            {
                left = icon % Across * Size;
                below = (Across - 1 - icon / Across) * Size;
                Paint(icon);
            }
            Color[] painted = pixels;
            pixels = null;
            return painted;
        }

        public static Texture2D Icons
        {
            get
            {
                if (icons != null)
                    return icons;
                Warm();
                Color[] painted = paint.Result;
                paint = null;
                icons = new Texture2D(Size * Across, Size * Across, TextureFormat.RGBA32, true) { name = "iiMenu_Digital", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
                icons.SetPixels(painted);
                icons.Apply(true, true);
                return icons;
            }
        }

        // Places go from -1 to 1, up is up. far is the distance to the edge, below 0 inside
        private static void Fill(Color color, Vector2 low, Vector2 high, Func<Vector2, float> far)
        {
            const float half = Size * 0.5f, soft = 1.2f / half;
            int x0 = Mathf.Max(0, (int)((low.x + 1f) * half) - 2), x1 = Mathf.Min(Size, (int)((high.x + 1f) * half) + 3), y0 = Mathf.Max(0, (int)((low.y + 1f) * half) - 2), y1 = Mathf.Min(Size, (int)((high.y + 1f) * half) + 3);
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    float over = Mathf.Clamp01(0.5f - far(new Vector2((x + 0.5f) / half - 1f, (y + 0.5f) / half - 1f)) / soft) * color.a;
                    if (over <= 0f)
                        continue;
                    ref Color pixel = ref pixels[(below + y) * Size * Across + left + x];
                    float alpha = over + pixel.a * (1f - over);
                    pixel = new Color((color.r * over + pixel.r * pixel.a * (1f - over)) / alpha, (color.g * over + pixel.g * pixel.a * (1f - over)) / alpha, (color.b * over + pixel.b * pixel.a * (1f - over)) / alpha, alpha);
                }
        }

        private static void Disc(Color color, float x, float y, float wide, float high, float turn = 0f)
        {
            Vector2 middle = new Vector2(x, y), reach = Vector2.one * Mathf.Max(wide, high);
            float cos = Mathf.Cos(turn * Mathf.Deg2Rad), sin = Mathf.Sin(turn * Mathf.Deg2Rad), small = Mathf.Min(wide, high);
            Fill(color, middle - reach, middle + reach, point =>
            {
                Vector2 at = point - middle;
                return (new Vector2((at.x * cos + at.y * sin) / wide, (at.y * cos - at.x * sin) / high).magnitude - 1f) * small;
            });
        }

        private static void Line(Color color, float thick, params float[] places)
        {
            for (int i = 0; i + 3 < places.Length; i += 2)
            {
                Vector2 a = new Vector2(places[i], places[i + 1]), b = new Vector2(places[i + 2], places[i + 3]), way = b - a, reach = Vector2.one * thick;
                Fill(color, Vector2.Min(a, b) - reach, Vector2.Max(a, b) + reach, point => (point - a - way * Mathf.Clamp01(Vector2.Dot(point - a, way) / way.sqrMagnitude)).magnitude - thick);
            }
        }

        private static void Area(Color color, float grow, params float[] places)
        {
            Vector2[] points = Enumerable.Range(0, places.Length / 2).Select(i => new Vector2(places[i * 2], places[i * 2 + 1])).ToArray();
            Fill(color, points.Aggregate(Vector2.Min) - Vector2.one * grow, points.Aggregate(Vector2.Max) + Vector2.one * grow, point =>
            {
                float nearest = float.MaxValue;
                bool inside = false;
                for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
                {
                    Vector2 a = points[i], way = points[j] - a, to = point - a;
                    nearest = Mathf.Min(nearest, (to - way * Mathf.Clamp01(Vector2.Dot(to, way) / way.sqrMagnitude)).sqrMagnitude);
                    if (a.y > point.y != points[j].y > point.y && point.x < way.x * to.y / way.y + a.x)
                        inside = !inside;
                }
                return Mathf.Sqrt(nearest) * (inside ? -1f : 1f) - grow;
            });
        }

        private static float[] Spikes(int count, float outer, float inner)
        {
            float[] places = new float[count * 4];
            for (int i = 0; i < count * 2; i++)
            {
                float angle = i * Mathf.PI / count, radius = i % 2 == 0 ? outer : inner;
                places[i * 2] = Mathf.Sin(angle) * radius;
                places[i * 2 + 1] = Mathf.Cos(angle) * radius;
            }
            return places;
        }

        private static void Paint(int icon)
        {
            Color ink = ToyKit.Rgb(48, 28, 34), shine = new Color(1f, 1f, 1f, 0.75f), leaf = ToyKit.Rgb(76, 176, 66);
            switch (icon)
            {
                case Lemon:
                    Disc(ink, 0f, 0f, 0.86f, 0.62f, 25f);
                    Disc(ink, 0.76f, 0.36f, 0.2f, 0.17f, 25f);
                    Disc(ToyKit.Rgb(250, 208, 40), 0.75f, 0.35f, 0.13f, 0.1f, 25f);
                    Disc(ToyKit.Rgb(250, 208, 40), 0f, 0f, 0.79f, 0.55f, 25f);
                    Disc(ToyKit.Rgb(255, 232, 104), -0.08f, 0.1f, 0.58f, 0.34f, 25f);
                    Disc(shine, -0.3f, 0.17f, 0.2f, 0.08f, 25f);
                    break;
                case Cherry:
                    Line(ink, 0.09f, -0.42f, -0.3f, -0.2f, 0.3f, 0.2f, 0.78f, 0.38f, 0.2f, 0.44f, -0.3f);
                    Line(leaf, 0.045f, -0.42f, -0.3f, -0.2f, 0.3f, 0.2f, 0.78f, 0.38f, 0.2f, 0.44f, -0.3f);
                    Disc(ink, 0.5f, 0.7f, 0.38f, 0.2f, -18f);
                    Disc(leaf, 0.5f, 0.7f, 0.32f, 0.14f, -18f);
                    foreach (float x in new[] { -0.45f, 0.45f })
                    {
                        Disc(ink, x, -0.44f, 0.45f, 0.44f);
                        Disc(ToyKit.Rgb(222, 34, 48), x, -0.44f, 0.38f, 0.37f);
                        Disc(shine, x - 0.13f, -0.28f, 0.1f, 0.07f, 30f);
                    }
                    break;
                case Grape:
                    Line(ink, 0.08f, 0f, 0.4f, 0.12f, 0.88f);
                    Disc(ink, 0.34f, 0.72f, 0.36f, 0.2f, 14f);
                    Disc(leaf, 0.34f, 0.72f, 0.3f, 0.14f, 14f);
                    float[] grapes = { -0.5f, 0.34f, 0f, 0.4f, 0.5f, 0.34f, -0.27f, -0.06f, 0.27f, -0.06f, 0f, -0.46f };
                    for (int layer = 0; layer < 2; layer++)
                        for (int i = 0; i < grapes.Length; i += 2)
                        {
                            Disc(layer == 0 ? ink : (Color)ToyKit.Rgb(144, 70, 200), grapes[i], grapes[i + 1] - 0.08f, layer == 0 ? 0.36f : 0.28f, layer == 0 ? 0.36f : 0.28f);
                            if (layer == 1)
                                Disc(shine, grapes[i] - 0.09f, grapes[i + 1] + 0.04f, 0.07f, 0.05f);
                        }
                    break;
                case Banana:
                    float[] peel = { 0.52f, 0.86f, 0.68f, 0.82f, 0.74f, 0.4f, 0.62f, -0.06f, 0.36f, -0.42f, 0f, -0.66f, -0.44f, -0.74f, -0.82f, -0.62f, -0.84f, -0.48f, -0.5f, -0.38f, -0.12f, -0.18f, 0.18f, 0.12f, 0.38f, 0.46f };
                    Area(ink, 0.07f, peel);
                    Area(ToyKit.Rgb(252, 212, 44), 0f, peel);
                    Line(ToyKit.Rgb(214, 158, 26), 0.03f, 0.6f, 0.44f, 0.44f, 0f, 0.14f, -0.32f, -0.26f, -0.54f, -0.66f, -0.58f);
                    Area(ToyKit.Rgb(110, 74, 36), 0f, 0.52f, 0.86f, 0.68f, 0.82f, 0.7f, 0.64f, 0.48f, 0.68f);
                    Area(ToyKit.Rgb(110, 74, 36), 0f, -0.82f, -0.62f, -0.84f, -0.48f, -0.72f, -0.46f, -0.7f, -0.64f);
                    break;
                case Bell:
                    float[] body = { -0.16f, 0.66f, 0.16f, 0.66f, 0.42f, 0.42f, 0.5f, -0.06f, 0.74f, -0.42f, -0.74f, -0.42f, -0.5f, -0.06f, -0.42f, 0.42f };
                    Disc(ink, 0f, 0.74f, 0.2f, 0.2f);
                    Disc(ink, 0f, -0.58f, 0.27f, 0.26f);
                    Area(ink, 0.08f, body);
                    Disc(ToyKit.Rgb(206, 130, 24), 0f, 0.74f, 0.12f, 0.12f);
                    Disc(ToyKit.Rgb(206, 130, 24), 0f, -0.6f, 0.19f, 0.18f);
                    Area(ToyKit.Rgb(250, 188, 40), 0f, body);
                    Area(ToyKit.Rgb(226, 150, 28), 0f, -0.74f, -0.42f, -0.62f, -0.24f, 0.62f, -0.24f, 0.74f, -0.42f);
                    Line(shine, 0.05f, -0.24f, 0.4f, -0.32f, -0.04f);
                    break;
                case Gem:
                    Area(ink, 0.07f, -0.5f, 0.6f, 0.5f, 0.6f, 0.86f, 0.18f, 0f, -0.78f, -0.86f, 0.18f);
                    Area(ToyKit.Rgb(40, 168, 226), 0f, -0.5f, 0.6f, 0.5f, 0.6f, 0.86f, 0.18f, 0f, -0.78f, -0.86f, 0.18f);
                    Area(ToyKit.Rgb(24, 128, 200), 0f, 0.36f, 0.18f, 0.86f, 0.18f, 0f, -0.78f);
                    Area(ToyKit.Rgb(112, 214, 248), 0f, -0.36f, 0.18f, 0.36f, 0.18f, 0f, -0.78f);
                    Area(ToyKit.Rgb(170, 236, 255), 0f, -0.5f, 0.6f, 0f, 0.6f, -0.36f, 0.18f);
                    Area(ToyKit.Rgb(214, 248, 255), 0f, 0f, 0.6f, 0.36f, 0.18f, -0.36f, 0.18f);
                    Area(ToyKit.Rgb(84, 196, 240), 0f, 0f, 0.6f, 0.5f, 0.6f, 0.36f, 0.18f);
                    break;
                case Seven:
                    float[] seven = { -0.6f, 0.76f, 0.64f, 0.76f, 0.64f, 0.42f, 0.1f, -0.78f, -0.36f, -0.78f, 0.14f, 0.36f, -0.6f, 0.36f };
                    Area(ink, 0.15f, seven);
                    Area(ToyKit.Rgb(255, 214, 84), 0.09f, seven);
                    Area(ToyKit.Rgb(220, 30, 44), 0f, seven);
                    Line(new Color(1f, 1f, 1f, 0.45f), 0.045f, -0.46f, 0.64f, 0.46f, 0.64f);
                    break;
                case Star:
                    Area(ink, 0.09f, Spikes(5, 0.84f, 0.42f));
                    Area(ToyKit.Rgb(255, 196, 36), 0.02f, Spikes(5, 0.84f, 0.42f));
                    Area(ToyKit.Rgb(255, 232, 120), 0f, Spikes(5, 0.6f, 0.3f));
                    Line(ToyKit.Rgb(190, 40, 52), 0.06f, -0.3f, 0.2f, -0.17f, -0.22f, 0f, 0.1f, 0.17f, -0.22f, 0.3f, 0.2f);
                    break;
                case Bomb:
                    Line(ToyKit.Rgb(196, 160, 110), 0.06f, 0.24f, 0.36f, 0.42f, 0.64f, 0.66f, 0.66f);
                    Disc(ToyKit.Rgb(255, 120, 30), 0.72f, 0.68f, 0.2f, 0.2f);
                    Disc(ToyKit.Rgb(255, 230, 110), 0.72f, 0.68f, 0.11f, 0.11f);
                    Disc(ToyKit.Rgb(18, 20, 28), -0.1f, -0.16f, 0.7f, 0.7f);
                    Disc(ToyKit.Rgb(62, 66, 84), -0.1f, -0.16f, 0.62f, 0.62f);
                    Disc(ToyKit.Rgb(40, 42, 56), -0.04f, -0.24f, 0.52f, 0.52f);
                    Disc(shine, -0.36f, 0.12f, 0.14f, 0.09f, 40f);
                    break;
                case Rocket:
                    Area(ToyKit.Rgb(255, 130, 30), 0f, -0.2f, -0.5f, 0.2f, -0.5f, 0f, -0.98f);
                    Area(ToyKit.Rgb(255, 226, 90), 0f, -0.11f, -0.5f, 0.11f, -0.5f, 0f, -0.78f);
                    Area(ink, 0.05f, -0.24f, -0.1f, -0.6f, -0.5f, -0.6f, -0.72f, -0.2f, -0.5f, 0.2f, -0.5f, 0.6f, -0.72f, 0.6f, -0.5f, 0.24f, -0.1f);
                    Area(ToyKit.Rgb(224, 48, 56), 0f, -0.24f, -0.1f, -0.6f, -0.5f, -0.6f, -0.72f, -0.2f, -0.5f, 0.2f, -0.5f, 0.6f, -0.72f, 0.6f, -0.5f, 0.24f, -0.1f);
                    Disc(ink, 0f, 0.14f, 0.38f, 0.82f);
                    Disc(ToyKit.Rgb(238, 240, 246), 0f, 0.14f, 0.32f, 0.76f);
                    Area(ToyKit.Rgb(224, 48, 56), 0f, -0.225f, 0.52f, -0.16f, 0.72f, 0f, 0.9f, 0.16f, 0.72f, 0.225f, 0.52f);
                    Area(ToyKit.Rgb(130, 136, 152), 0f, -0.2f, -0.44f, 0.2f, -0.44f, 0.16f, -0.56f, -0.16f, -0.56f);
                    Disc(ink, 0f, 0.2f, 0.18f, 0.18f);
                    Disc(ToyKit.Rgb(92, 190, 240), 0f, 0.2f, 0.13f, 0.13f);
                    break;
                case Monkey:
                    Color fur = ToyKit.Rgb(116, 74, 50), face = ToyKit.Rgb(240, 200, 156);
                    foreach (float x in new[] { -0.68f, 0.68f })
                    {
                        Disc(ink, x, 0.06f, 0.29f, 0.3f);
                        Disc(fur, x, 0.06f, 0.23f, 0.24f);
                        Disc(face, x, 0.06f, 0.13f, 0.14f);
                    }
                    Disc(ink, 0f, 0f, 0.7f, 0.76f);
                    Disc(fur, 0f, 0f, 0.64f, 0.7f);
                    Disc(face, -0.21f, 0.12f, 0.28f, 0.32f);
                    Disc(face, 0.21f, 0.12f, 0.28f, 0.32f);
                    Disc(face, 0f, -0.32f, 0.46f, 0.32f);
                    Disc(ink, -0.21f, 0.14f, 0.09f, 0.13f);
                    Disc(ink, 0.21f, 0.14f, 0.09f, 0.13f);
                    Disc(ink, -0.08f, -0.17f, 0.04f, 0.03f);
                    Disc(ink, 0.08f, -0.17f, 0.04f, 0.03f);
                    Line(ink, 0.03f, -0.24f, -0.36f, -0.1f, -0.45f, 0.1f, -0.45f, 0.24f, -0.36f);
                    break;
                case Boom:
                    Area(ToyKit.Rgb(200, 40, 30), 0f, Spikes(11, 0.96f, 0.62f));
                    Area(ToyKit.Rgb(255, 130, 30), 0f, Spikes(11, 0.74f, 0.46f));
                    Area(ToyKit.Rgb(255, 230, 110), 0f, Spikes(11, 0.46f, 0.26f));
                    break;
            }
        }

        #endregion
    }

    /// <summary>The rising line of Crash.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DigitalCurve : MaskableGraphic
    {
        private const int Steps = 40;
        private float seconds, across = 8f, height = 2f;

        public void Set(float time, Color shade)
        {
            time = Mathf.Max(0f, time);
            if (time == seconds && color == shade)
                return;
            seconds = time;
            across = Mathf.Max(8f, time);
            height = Mathf.Max(1f, (float)CrashRules.Height(time) - 1f);
            color = shade;
            SetVerticesDirty();
        }

        public Vector2 At(float time)
        {
            Rect area = rectTransform.rect;
            return new Vector2(area.xMin + area.width * 0.92f * time / across, area.yMin + area.height * 0.84f * ((float)CrashRules.Height(time) - 1f) / height);
        }

        public Vector2 Tip => At(seconds);
        public float Turn
        {
            get
            {
                Vector2 way = At(seconds + 0.05f) - At(seconds);
                return Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg - 90f;
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Color under = color, edge = color;
            under.a = 0.22f;
            edge.a = 0f;
            float floor = rectTransform.rect.yMin;
            for (int i = 0; i <= Steps; i++)
            {
                float time = seconds * i / Steps;
                Vector2 at = At(time), way = (At(time + 0.05f) - At(time - 0.05f)).normalized, side = new Vector2(-way.y, way.x);
                vh.AddVert(new Vector3(at.x, floor), edge, Vector4.zero);
                vh.AddVert(at, under, Vector4.zero);
                vh.AddVert(at + side * 7f, edge, Vector4.zero);
                vh.AddVert(at + side * 4.5f, color, Vector4.zero);
                vh.AddVert(at - side * 4.5f, color, Vector4.zero);
                vh.AddVert(at - side * 7f, edge, Vector4.zero);
                if (i == 0)
                    continue;
                int now = i * 6, last = now - 6;
                for (int strip = 0; strip < 5; strip++)
                    if (strip != 1)
                    {
                        vh.AddTriangle(last + strip, last + strip + 1, now + strip + 1);
                        vh.AddTriangle(last + strip, now + strip + 1, now + strip);
                    }
            }
        }
    }

    /// <summary>The glass of a machine. Draw is for a new state, Move for every frame in which something moves.</summary>
    public abstract class DigitalScreen
    {
        public const float Wide = 1000f, High = 640f, Pixel = 0.0006f, Tilt = 12f;
        public static readonly Vector3 Center = new Vector3(0f, 0.238f, -0.05f);
        public static readonly Quaternion Lean = Quaternion.Euler(Tilt, 0f, 0f);
        protected static readonly Color32 back = ToyKit.Rgb(17, 20, 34), box = ToyKit.Rgb(36, 41, 64), raised = ToyKit.Rgb(58, 65, 98), white = ToyKit.Rgb(244, 246, 252), dim = ToyKit.Rgb(162, 170, 196), good = ToyKit.Rgb(88, 226, 120), bad = ToyKit.Rgb(255, 92, 88), gold = ToyKit.Rgb(255, 206, 74);

        private ToyPanel panel;
        private TextMeshProUGUI chips, bet, message, odds;
        private readonly Dictionary<TMP_Text, string> written = new Dictionary<TMP_Text, string>();
        private int round = -1, phase;
        protected float began;
        /// <summary>still is for what stays put, and top has a canvas of its own, so what moves does not rebuild the rest.</summary>
        protected Transform still, top;

        public int Kind { get; private set; }
        public int Skin { get; private set; }
        protected Color32 Accent => DigitalArt.Skins[Skin];
        protected float Since => Time.unscaledTime - began;

        public static DigitalScreen Make(int kind, DigitalRules game, Transform table)
        {
            DigitalScreen screen = game is SlotsRules ? new SlotsScreen() : game is CrashRules ? new CrashScreen() : game is MinesRules ? new MinesScreen() : game is PlinkoRules ? new PlinkoScreen() : game is DiceRules ? new DiceScreen()
                : game is HiLoRules ? new HiLoScreen() : game is KenoRules ? new KenoScreen() : game is VideoPokerRules ? new VideoPokerScreen() : game is LimboRules ? new LimboScreen() : (DigitalScreen)new CoinScreen();
            screen.Kind = kind;
            screen.Skin = screen.Look;
            screen.panel = new ToyPanel("Screen", table, new Vector2(Wide, High), Wide * Pixel);
            screen.panel.root.localPosition = Center;
            screen.panel.root.localRotation = Lean;
            screen.still = screen.panel.Page("Still");
            screen.Box(screen.still, new Rect(0f, 0f, Wide, High), back, 10f);
            screen.top = screen.panel.Page("Top");
            screen.top.gameObject.AddComponent<Canvas>();
            screen.Write(screen.Text(screen.still, new Rect(28f, 14f, 420f, 60f), 46f, TextAlignmentOptions.Left, Color.Lerp(screen.Accent, white, 0.35f)), TableRules.Names[kind]);
            screen.chips = screen.Text(screen.still, new Rect(500f, 14f, 472f, 60f), 46f, TextAlignmentOptions.Right, gold);
            screen.Box(screen.still, new Rect(20f, 570f, 960f, 58f), box, 16f);
            screen.bet = screen.Text(screen.still, new Rect(40f, 570f, 230f, 58f), 36f, TextAlignmentOptions.Left, white);
            screen.message = screen.Text(screen.still, new Rect(270f, 570f, 460f, 58f), 40f, TextAlignmentOptions.Center, white);
            screen.odds = screen.Text(screen.still, new Rect(730f, 570f, 230f, 58f), 27f, TextAlignmentOptions.Right, dim);
            screen.Build();
            return screen;
        }

        public void Remove() => panel.Remove();

        public void Draw(DigitalRules game)
        {
            if (round != game.Round)
            {
                bool first = round < 0;
                round = game.Round;
                began = first && game.Phase == DigitalRules.Ready ? -100f : Time.unscaledTime;
            }
            bool ready = game.Phase == DigitalRules.Ready;
            if (ready && phase != DigitalRules.Ready && game.Won >= 0)
                Ended(game, panel.root.position);
            phase = game.Phase;
            Write(chips, $"{DigitalRules.Money(game.Chips)} chips");
            Write(bet, $"Bet {DigitalRules.Money(game.Stake)}");
            Write(odds, game.Odds);
            Write(message, !ready || game.Won < 0 ? "" : game.Won == 0 ? "No win" : game.Won < game.Stake ? $"{DigitalRules.Money(game.Won)} back" : $"Win {DigitalRules.Money(game.Won)}");
            message.color = game.Won > game.Stake ? good : white;
            Refresh(game);
            Move(game);
        }

        public void Update(DigitalRules game)
        {
            if (Moves(game))
                Move(game);
        }

        protected virtual void Ended(DigitalRules game, Vector3 at)
        {
            if (game.Won > game.Stake)
                Play("beep", at, 0.45f, 1.25f);
        }

        protected static void Play(string sound, Vector3 at, float volume, float pitch) => ToyWorld.Play(sound, at, volume, pitch, share: SharedSounds.Tables);
        protected void Tick(float pitch) => Play("click", panel.root.position, 0.3f, pitch);

        protected abstract int Look { get; }
        protected abstract void Build();
        protected virtual void Refresh(DigitalRules game) { }
        protected virtual void Move(DigitalRules game) { }
        protected virtual bool Moves(DigitalRules game) => game.Phase == DigitalRules.Moving;

        #region Parts

        protected Image Box(Transform page, Rect area, Color color, float corner = 14f) => panel.Box(page, area, color, corner);
        protected TextMeshProUGUI Text(Transform page, Rect area, float height, TextAlignmentOptions align = TextAlignmentOptions.Center, Color? color = null) => panel.Text(page, area, "", height, align, color ?? white);

        protected RawImage Icon(Transform page, Rect area, int icon)
        {
            RawImage image = panel.Picture(page, area, DigitalArt.Icons);
            DigitalArt.Show(image, icon);
            return image;
        }

        protected RawImage Card(Transform page, Rect area)
        {
            RawImage image = panel.Picture(page, area, TableArt.MaterialOf("#0").mainTexture);
            DigitalArt.ShowCard(image, TablePack.Hidden);
            return image;
        }

        protected void Write(TMP_Text text, string content)
        {
            if (written.TryGetValue(text, out string before) && before == content)
                return;
            written[text] = content;
            ToyPlayer.StyleText(text, content);
        }

        /// <summary>A number that changes while it is on its way, without making a string for it.</summary>
        protected static void Count(TMP_Text text, string form, float value) => text.SetText(form, value);

        /// <summary>A big number for Count, that always keeps its size.</summary>
        protected TextMeshProUGUI Figure(Rect area, float height)
        {
            TextMeshProUGUI text = Text(top, area, height);
            text.enableAutoSizing = false;
            text.overflowMode = TextOverflowModes.Overflow;
            return text;
        }

        /// <summary>A name with its value under it.</summary>
        protected TextMeshProUGUI Stat(Rect area, string name, Color? color = null)
        {
            Box(still, area, box);
            Write(Text(still, new Rect(area.x + 14f, area.y + 8f, area.width - 28f, area.height * 0.34f), 30f, TextAlignmentOptions.Center, dim), name);
            return Text(still, new Rect(area.x + 14f, area.y + area.height * 0.38f, area.width - 28f, area.height * 0.56f), 54f, TextAlignmentOptions.Center, color);
        }

        protected static void Put(Graphic part, float x, float y) => part.rectTransform.anchoredPosition = new Vector2(x, -y);

        /// <summary>The last results in a row.</summary>
        protected sealed class Trail
        {
            private readonly DigitalScreen screen;
            private readonly Image[] boxes;
            private readonly TextMeshProUGUI[] texts;

            public Trail(DigitalScreen screen, int count, Rect area)
            {
                this.screen = screen;
                boxes = new Image[count];
                texts = new TextMeshProUGUI[count];
                float step = area.width / count;
                for (int i = 0; i < count; i++)
                {
                    Rect place = new Rect(area.x + i * step + 4f, area.y, step - 8f, area.height);
                    boxes[i] = screen.Box(screen.still, place, box, 12f);
                    texts[i] = screen.Text(screen.still, new Rect(place.x + 6f, place.y, place.width - 12f, place.height), 28f);
                }
            }

            public void Show(int[] past, int over)
            {
                for (int i = 0; i < boxes.Length; i++)
                {
                    boxes[i].gameObject.SetActive(past[i] >= 0);
                    texts[i].color = past[i] >= over ? good : bad;
                    screen.Write(texts[i], past[i] < 0 ? "" : DigitalRules.Times(past[i]));
                }
            }
        }

        #endregion
    }

    public sealed class SlotsScreen : DigitalScreen
    {
        private const float Row = 152f, Column = 132f;
        private static readonly int[] symbols = { DigitalArt.Lemon, DigitalArt.Cherry, DigitalArt.Grape, DigitalArt.Banana, DigitalArt.Bell, DigitalArt.Gem, DigitalArt.Seven, DigitalArt.Star };
        private readonly RawImage[] icons = new RawImage[20];
        private readonly int[] shown = new int[5];
        private readonly Image[] marks = new Image[4];
        private readonly TextMeshProUGUI[] pays = new TextMeshProUGUI[24];
        private int level = -1, stopped = 5, line = -2;

        protected override int Look => 0;
        protected override bool Moves(DigitalRules game) => game.Phase == DigitalRules.Moving || game.Won > 0;

        protected override void Build()
        {
            for (int reel = 0; reel < 5; reel++)
            {
                Image window = Box(top, new Rect(24f + reel * Column, 92f, 126f, Row * 3f + 8f), ToyKit.Rgb(250, 244, 230), 12f);
                window.gameObject.AddComponent<RectMask2D>();
                for (int i = 0; i < 4; i++)
                    icons[reel * 4 + i] = Icon(window.transform, new Rect(7f, 0f, 112f, 112f), 0);
                shown[reel] = -1;
            }
            for (int i = 0; i < 4; i++)
                marks[i] = Box(top, new Rect(0f, 0f, 10f, 10f), ToyKit.Rgb(36, 92, 232), 5f);

            Box(still, new Rect(696f, 92f, 284f, 464f), box);
            for (int i = 0; i < 3; i++)
                Write(Text(still, new Rect(756f + i * 72f, 96f, 72f, 40f), 30f, color: dim), $"{i + 3}x");
            for (int row = 0; row < 8; row++)
            {
                Icon(still, new Rect(704f, 138f + row * 51f, 48f, 48f), symbols[7 - row]);
                for (int i = 0; i < 3; i++)
                    pays[row * 3 + i] = Text(still, new Rect(758f + i * 72f, 138f + row * 51f, 68f, 48f), 31f);
            }
        }

        protected override void Refresh(DigitalRules game)
        {
            if (level != game.Level)
                for (int i = 0; i < 24; i++)
                    Write(pays[i], DigitalRules.Money(SlotsRules.Pays[7 - i / 3][i % 3] * game.Stake / SlotsRules.Lines.Length));
            level = game.Level;
        }

        protected override void Move(DigitalRules game)
        {
            SlotsRules slots = (SlotsRules)game;
            bool moving = game.Phase == DigitalRules.Moving;
            int still = 0;
            for (int reel = 0; reel < 5; reel++)
            {
                float left = moving ? Mathf.Max(0f, 0.8f + reel * 0.34f - Since) : 0f, ahead = 9f * left * left, part = ahead - Mathf.Floor(ahead);
                int at = slots.Stops[reel] + (int)ahead;
                still += left > 0f ? 0 : 1;
                for (int i = 0; i < 4; i++)
                {
                    RawImage icon = icons[reel * 4 + i];
                    if (shown[reel] != at)
                        DigitalArt.Show(icon, symbols[SlotsRules.Strip[(at + i) % SlotsRules.Strip.Length]]);
                    Put(icon, 63f, (i - part + 0.5f) * Row + 4f);
                }
                shown[reel] = at;
            }
            if (still > stopped)
                Tick(0.8f + still * 0.08f);
            stopped = still;

            int wins = 0, now = -1, count = 0;
            if (!moving && game.Won > 0)
            {
                for (int i = 0; i < SlotsRules.Lines.Length; i++)
                    wins += slots.Worth(i, out _) > 0 ? 1 : 0;
                int turn = wins > 0 ? (int)(Time.unscaledTime / 0.9f) % wins : -1;
                for (int i = 0; i < SlotsRules.Lines.Length && now < 0; i++)
                    if (slots.Worth(i, out count) > 0 && turn-- == 0)
                        now = i;
            }
            float beat = 1f + 0.1f * Mathf.Sin(Time.unscaledTime * 9f);
            for (int reel = 0; reel < 5; reel++)
                for (int row = 0; row < 4; row++)
                {
                    float size = now >= 0 && reel < count && SlotsRules.Lines[now][reel] == row ? beat : 1f;
                    Transform icon = icons[reel * 4 + row].transform;
                    if (icon.localScale.x != size)
                        icon.localScale = Vector3.one * size;
                }
            if (line == now)
                return;
            line = now;
            for (int i = 0; i < 4; i++)
            {
                marks[i].gameObject.SetActive(now >= 0 && i < count - 1);
                if (now < 0)
                    continue;
                Vector2 a = Middle(i, SlotsRules.Lines[now][i]), b = Middle(i + 1, SlotsRules.Lines[now][i + 1]);
                Put(marks[i], (a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f);
                marks[i].rectTransform.sizeDelta = new Vector2((b - a).magnitude + 10f, 10f);
                marks[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            }
        }

        private static Vector2 Middle(int reel, int row) => new Vector2(24f + reel * Column + 63f, 96f + (row + 0.5f) * Row);
    }

    public sealed class CrashScreen : DigitalScreen
    {
        private DigitalCurve curve;
        private RawImage rocket;
        private TextMeshProUGUI height, under;
        private Trail trail;
        private int last = -1;

        protected override int Look => 1;
        protected override bool Moves(DigitalRules game) => game.Phase == DigitalRules.Live;

        protected override void Build()
        {
            trail = new Trail(this, 8, new Rect(20f, 88f, 960f, 46f));
            for (int i = 0; i < 5; i++)
                Box(still, new Rect(24f, 200f + i * 88f, 952f, 3f), box, 1f);
            RectTransform holder = new GameObject("Curve").AddComponent<RectTransform>();
            holder.SetParent(top, false);
            holder.anchorMin = holder.anchorMax = new Vector2(0f, 1f);
            holder.sizeDelta = new Vector2(952f, 400f);
            holder.anchoredPosition = new Vector2(500f, -354f);
            curve = holder.gameObject.AddComponent<DigitalCurve>();
            curve.raycastTarget = false;
            rocket = Icon(holder, new Rect(0f, 0f, 104f, 104f), DigitalArt.Rocket);
            height = Figure(new Rect(60f, 168f, 620f, 160f), 150f);
            under = Text(top, new Rect(60f, 330f, 620f, 56f), 40f, color: dim);
        }

        protected override void Refresh(DigitalRules game)
        {
            CrashRules crash = (CrashRules)game;
            bool live = game.Phase == DigitalRules.Live;
            if (live)
                began = Time.unscaledTime - crash.Elapsed / 1000f;
            trail.Show(crash.Past, 200);
            string auto = crash.Auto == 0 ? "Auto cash out is off" : $"Auto cash out at {DigitalRules.Times(CrashRules.Autos[crash.Auto])}";
            Write(under, live || crash.End < 0 ? auto : game.Rate > 0 ? $"Crashed later at {DigitalRules.Times(crash.End)}" : "Crashed");
            DigitalArt.Show(rocket, !live && crash.End >= 0 && game.Rate == 0 ? DigitalArt.Boom : DigitalArt.Rocket);
            last = -1;
        }

        protected override void Ended(DigitalRules game, Vector3 at)
        {
            base.Ended(game, at);
            if (game.Rate == 0)
                Play("explosion", at, 0.2f, 1.3f);
        }

        protected override void Move(DigitalRules game)
        {
            CrashRules crash = (CrashRules)game;
            bool live = game.Phase == DigitalRules.Live;
            int rate = live ? Mathf.Max(100, (int)Mathf.Min(DigitalRules.TopRate, 100f * (float)CrashRules.Height(Since))) : crash.End < 0 ? 100 : game.Rate > 0 ? game.Rate : crash.End;
            float seconds = live ? Since : (float)(Math.Log(rate / 100d) / Math.Log(CrashRules.Height(1d)));
            Color color = live || crash.End < 0 ? Accent : game.Rate > 0 ? good : bad;
            curve.Set(seconds, color);
            rocket.rectTransform.anchoredPosition = curve.Tip - curve.rectTransform.rect.min - new Vector2(0f, curve.rectTransform.rect.height);
            rocket.rectTransform.localRotation = Quaternion.Euler(0f, 0f, curve.Turn);
            if (rate == last)
                return;
            last = rate;
            height.color = live || crash.End < 0 ? (Color)white : color;
            Count(height, "{0:2}x", rate / 100f);
        }
    }

    public sealed class MinesScreen : DigitalScreen
    {
        private readonly Image[] tiles = new Image[25];
        private readonly RawImage[] icons = new RawImage[25];
        private TextMeshProUGUI mines, now, next;

        protected override int Look => 2;
        public static Rect Tile(int i) => new Rect(24f + i % 5 * 94f, 92f + (4 - i / 5) * 94f, 88f, 88f);

        protected override void Build()
        {
            for (int i = 0; i < 25; i++)
            {
                Rect area = Tile(i);
                tiles[i] = Box(still, area, raised);
                icons[i] = Icon(still, new Rect(area.x + 10f, area.y + 10f, 68f, 68f), DigitalArt.Gem);
            }
            mines = Stat(new Rect(516f, 92f, 460f, 146f), "Mines");
            now = Stat(new Rect(516f, 250f, 460f, 146f), "Cash out", gold);
            next = Stat(new Rect(516f, 408f, 460f, 146f), "Next safe tile");
        }

        protected override void Refresh(DigitalRules game)
        {
            MinesRules field = (MinesRules)game;
            bool live = game.Phase == DigitalRules.Live;
            for (int i = 0; i < 25; i++)
            {
                int cell = field.Cells[i];
                tiles[i].color = cell == MinesRules.Closed ? live ? Color.Lerp(raised, Accent, 0.45f) : (Color)raised : cell == MinesRules.Hit ? (Color)ToyKit.Rgb(170, 36, 40) : (Color)box;
                icons[i].gameObject.SetActive(cell != MinesRules.Closed);
                if (cell != MinesRules.Closed)
                    DigitalArt.Show(icons[i], cell == MinesRules.Safe ? DigitalArt.Gem : cell == MinesRules.Hit ? DigitalArt.Boom : DigitalArt.Bomb);
            }
            int opened = field.Opened, worth = MinesRules.Worth(field.Count, opened + 1);
            Write(mines, $"{field.Count}");
            Write(now, opened == 0 || game.Phase == DigitalRules.Ready && game.Won <= 0 ? "-" : $"{DigitalRules.Times(game.Rate)}, {DigitalRules.Money((int)Math.Min(DigitalRules.Most, game.Stake / 100L * game.Rate))}");
            Write(next, worth == 0 ? "-" : DigitalRules.Times(live ? worth : MinesRules.Worth(field.Count, 1)));
        }

        protected override void Ended(DigitalRules game, Vector3 at)
        {
            base.Ended(game, at);
            if (game.Won == 0)
                Play("explosion", at, 0.2f, 1.3f);
        }
    }

    public sealed class PlinkoScreen : DigitalScreen
    {
        private const float Step = 56f, Middle = 388f, First = 120f, Drop = 30f;
        private readonly Image[] buckets = new Image[PlinkoRules.Rows + 1];
        private readonly TextMeshProUGUI[] pays = new TextMeshProUGUI[PlinkoRules.Rows + 1];
        private Image ball;
        private TextMeshProUGUI risk, best, landed;
        private int row = -1;

        protected override int Look => 3;

        protected override void Build()
        {
            for (int y = 0; y < PlinkoRules.Rows; y++)
                for (int x = 0; x < y + 3; x++)
                    Box(still, new Rect(Middle + (x - (y + 2) * 0.5f) * Step - 6f, First + y * Drop - 6f, 12f, 12f), dim, 6f);
            for (int i = 0; i < buckets.Length; i++)
            {
                Rect area = new Rect(Middle + (i - 6) * Step - 26f, 484f, 52f, 66f);
                buckets[i] = Box(still, area, box, 10f);
                pays[i] = Text(still, new Rect(area.x + 2f, area.y, area.width - 4f, area.height), 27f, color: ToyKit.Rgb(24, 18, 26));
            }
            ball = Box(top, new Rect(0f, 0f, 30f, 30f), white, 15f);
            risk = Stat(new Rect(772f, 92f, 204f, 146f), "Risk");
            best = Stat(new Rect(772f, 250f, 204f, 146f), "Best");
            landed = Stat(new Rect(772f, 408f, 204f, 142f), "Landed", gold);
        }

        protected override void Refresh(DigitalRules game)
        {
            PlinkoRules plinko = (PlinkoRules)game;
            bool over = game.Phase == DigitalRules.Ready && game.Won >= 0;
            int landing = over ? PlinkoRules.Bucket(plinko.Path) : -1;
            for (int i = 0; i < buckets.Length; i++)
            {
                int worth = PlinkoRules.Worth(plinko.Risk, i);
                buckets[i].color = i == landing ? (Color)white : Color.Lerp(gold, bad, Mathf.Abs(i - 6) / 6f);
                Write(pays[i], worth % 100 == 0 ? $"{worth / 100}" : $"{worth / 100}.{worth / 10 % 10}");
            }
            Write(risk, PlinkoRules.Risks[plinko.Risk]);
            Write(best, $"{PlinkoRules.Worth(plinko.Risk, 0) / 100}x");
            Write(landed, over ? DigitalRules.Times(game.Rate) : "-");
        }

        protected override void Move(DigitalRules game)
        {
            PlinkoRules plinko = (PlinkoRules)game;
            bool moving = game.Phase == DigitalRules.Moving;
            float at = moving ? Mathf.Clamp(Since / (PlinkoRules.Fall - 0.15f) * (PlinkoRules.Rows + 1.5f) - 1f, -1f, PlinkoRules.Rows) : game.Won >= 0 ? PlinkoRules.Rows : -1f;
            int now = Mathf.FloorToInt(at);
            float part = at - now;
            if (now < 0)
            {
                Put(ball, Middle, Mathf.Lerp(94f, First - 21f, part * part));
                row = now;
                return;
            }
            float from = Side(plinko.Path, now), to = Side(plinko.Path, Mathf.Min(PlinkoRules.Rows, now + 1));
            float high = First + now * Drop - 21f;
            if (now >= PlinkoRules.Rows)
                Put(ball, from, 480f);
            else
                Put(ball, Mathf.Lerp(from, to, part), high + Mathf.Lerp(0f, now == PlinkoRules.Rows - 1 ? 480f - high : Drop, part) - Mathf.Sin(part * Mathf.PI) * 9f + (part * part - part) * 10f);
            if (now != row && moving)
                Tick(1.3f + now * 0.04f);
            row = now;
        }

        private static float Side(int path, int rows) => Middle + (PlinkoRules.Bucket(path, rows) - rows * 0.5f) * Step;
    }

    public sealed class DiceScreen : DigitalScreen
    {
        private const float Left = 60f, Long = 880f;
        private TextMeshProUGUI number, chance, pays, edge;
        private TextMeshProUGUI edgeName;
        private Image low, high, marker, knob;
        private int last = -1;

        protected override int Look => 4;

        protected override void Build()
        {
            low = Box(still, new Rect(Left, 330f, 10f, 44f), bad, 14f);
            high = Box(still, new Rect(Left, 330f, 10f, 44f), good, 14f);
            for (int i = 0; i < 5; i++)
                Write(Text(still, new Rect(Left + i * Long / 4f - 50f, 378f, 100f, 36f), 28f, color: dim), $"{i * 25}");
            knob = Box(still, new Rect(0f, 318f, 12f, 68f), white, 6f);
            number = Figure(new Rect(100f, 96f, 800f, 170f), 170f);
            marker = Box(top, new Rect(0f, 0f, 40f, 40f), gold, 6f);
            marker.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            edge = Stat(new Rect(24f, 424f, 306f, 132f), "");
            edgeName = edge.transform.parent.GetChild(edge.transform.GetSiblingIndex() - 1).GetComponent<TextMeshProUGUI>();
            chance = Stat(new Rect(347f, 424f, 306f, 132f), "Win chance");
            pays = Stat(new Rect(670f, 424f, 306f, 132f), "Pays", gold);
        }

        protected override void Refresh(DigitalRules game)
        {
            DiceRules dice = (DiceRules)game;
            float split = dice.Edge / 10000f * Long;
            Stretch(low, Left, split - 4f);
            Stretch(high, Left + split + 4f, Long - split - 4f);
            low.color = dice.Up ? bad : good;
            high.color = dice.Up ? good : bad;
            Put(knob, Left + split, 352f);
            Write(edgeName, dice.Up ? "Roll this or more" : "Roll less than");
            Write(edge, $"{dice.Edge / 100}.00");
            Write(chance, $"{dice.Chance}%");
            Write(pays, DigitalRules.Times(dice.Worth));
            last = -1;
        }

        private static void Stretch(Image bar, float x, float wide)
        {
            bar.rectTransform.sizeDelta = new Vector2(wide, 44f);
            Put(bar, x + wide * 0.5f, 352f);
        }

        protected override void Move(DigitalRules game)
        {
            DiceRules dice = (DiceRules)game;
            float left = game.Phase == DigitalRules.Moving ? Mathf.Clamp01(1f - Since / (DiceRules.Roll - 0.2f)) : 0f;
            // Slides over the bar and slows down onto the number
            float at = Mathf.PingPong(dice.Result / 10000f + left * left * 3f, 1f);
            int value = left > 0f ? Mathf.Min(9999, (int)(at * 10000f)) : dice.Result;
            Put(marker, Left + value / 10000f * Long, 304f);
            if (value == last)
                return;
            last = value;
            number.color = left > 0f || game.Won < 0 ? white : game.Won > 0 ? good : bad;
            Count(number, "{0:2}", value / 100f);
        }
    }

    public sealed class HiLoScreen : DigitalScreen
    {
        public static readonly Rect Up = new Rect(330f, 92f, 646f, 108f), Down = new Rect(330f, 210f, 646f, 108f);
        private RawImage card;
        private readonly RawImage[] past = new RawImage[8];
        private readonly Image[] guesses = new Image[2];
        private readonly TextMeshProUGUI[] names = new TextMeshProUGUI[2], pays = new TextMeshProUGUI[2];
        private TextMeshProUGUI now;

        protected override int Look => 5;
        protected override bool Moves(DigitalRules game) => Since < 0.4f;

        public static string Says(int card, bool up)
        {
            int rank = card % 13;
            return rank == 0 ? up ? "Higher" : "Same" : rank == 12 ? up ? "Same" : "Lower" : up ? "Higher or Same" : "Lower or Same";
        }

        protected override void Build()
        {
            card = Card(top, new Rect(46f, 96f, 240f, 336f));
            for (int i = 0; i < 2; i++)
            {
                Rect area = i == 1 ? Up : Down;
                guesses[i] = Box(still, area, raised);
                names[i] = Text(still, new Rect(area.x + 24f, area.y, 390f, area.height), 42f, TextAlignmentOptions.Left);
                pays[i] = Text(still, new Rect(area.x + 414f, area.y, 208f, area.height), 48f, TextAlignmentOptions.Right, gold);
            }
            Box(still, new Rect(330f, 328f, 646f, 100f), box);
            Write(Text(still, new Rect(354f, 328f, 260f, 100f), 36f, TextAlignmentOptions.Left, dim), "Cash out");
            now = Text(still, new Rect(560f, 328f, 392f, 100f), 48f, TextAlignmentOptions.Right, gold);
            for (int i = 0; i < 8; i++)
                past[i] = Card(still, new Rect(330f + i * 82f, 446f, 76f, 107f));
            Write(Text(still, new Rect(46f, 446f, 270f, 107f), 32f, TextAlignmentOptions.Left, dim), "Cards before");
        }

        protected override void Refresh(DigitalRules game)
        {
            HiLoRules hilo = (HiLoRules)game;
            bool live = game.Phase == DigitalRules.Live;
            for (int i = 0; i < 2; i++)
            {
                guesses[i].color = live ? Color.Lerp(raised, Accent, 0.5f) : (Color)box;
                Write(names[i], $"{Says(hilo.Card, i == 1)}, {HiLoRules.Chances(hilo.Card, i == 1) * 100 / 13}%");
                Write(pays[i], DigitalRules.Times(i == 1 ? hilo.Higher : hilo.Lower));
            }
            Write(now, live && hilo.Steps > 0 ? $"{DigitalRules.Times(game.Rate)}, {DigitalRules.Money((int)Math.Min(DigitalRules.Most, game.Stake / 100L * game.Rate))}" : "-");
            for (int i = 0; i < 8; i++)
            {
                past[i].gameObject.SetActive(hilo.Past[i] >= 0);
                if (hilo.Past[i] >= 0)
                    DigitalArt.ShowCard(past[i], hilo.Past[i]);
            }
        }

        protected override void Move(DigitalRules game)
        {
            float turn = Mathf.Clamp01(Since / 0.3f);
            DigitalArt.ShowCard(card, turn < 0.5f ? TablePack.Hidden : ((HiLoRules)game).Card);
            card.transform.localScale = new Vector3(Mathf.Max(0.02f, Mathf.Abs(Mathf.Cos(turn * Mathf.PI))), 1f, 1f);
        }
    }

    public sealed class KenoScreen : DigitalScreen
    {
        private readonly Image[] tiles = new Image[KenoRules.Spots];
        private readonly TextMeshProUGUI[] numbers = new TextMeshProUGUI[KenoRules.Spots], hits = new TextMeshProUGUI[KenoRules.Balls + 1], pays = new TextMeshProUGUI[KenoRules.Balls + 1];
        private int balls = -1;

        protected override int Look => 6;
        public static Rect Tile(int i) => new Rect(24f + i % 8 * 78f, 92f + i / 8 * 94f, 72f, 88f);

        protected override void Build()
        {
            for (int i = 0; i < tiles.Length; i++)
            {
                tiles[i] = Box(still, Tile(i), raised);
                numbers[i] = Text(still, Tile(i), 40f);
                Write(numbers[i], $"{i + 1}");
            }
            Box(still, new Rect(662f, 92f, 314f, 464f), box);
            Write(Text(still, new Rect(676f, 96f, 130f, 40f), 28f, TextAlignmentOptions.Left, dim), "Hits");
            Write(Text(still, new Rect(816f, 96f, 146f, 40f), 28f, TextAlignmentOptions.Right, dim), "Pays");
            for (int i = 0; i < hits.Length; i++)
            {
                hits[i] = Text(still, new Rect(676f, 136f + i * 38f, 130f, 38f), 33f, TextAlignmentOptions.Left);
                pays[i] = Text(still, new Rect(796f, 136f + i * 38f, 166f, 38f), 33f, TextAlignmentOptions.Right);
            }
        }

        protected override void Refresh(DigitalRules game) => balls = -1;

        protected override void Move(DigitalRules game)
        {
            KenoRules keno = (KenoRules)game;
            int now = game.Phase == DigitalRules.Moving ? Mathf.Clamp((int)(Since / (KenoRules.Show - 0.2f) * (KenoRules.Balls + 1)), 0, KenoRules.Balls) : KenoRules.Balls;
            if (now == balls)
                return;
            if (now > balls && balls >= 0)
                Tick(now > 0 && keno.Drawn[now - 1] >= 0 && keno.Picks[keno.Drawn[now - 1]] ? 1.7f : 1f);
            balls = now;
            int picked = keno.Picked, right = 0;
            for (int i = 0; i < tiles.Length; i++)
            {
                bool came = false;
                for (int ball = 0; ball < now; ball++)
                    came |= keno.Drawn[ball] == i;
                right += came && keno.Picks[i] ? 1 : 0;
                tiles[i].color = came ? keno.Picks[i] ? good : dim : keno.Picks[i] ? Accent : raised;
                numbers[i].color = came || keno.Picks[i] ? back : white;
            }
            for (int i = 0; i < hits.Length; i++)
            {
                bool used = picked > 0 && i <= picked;
                Write(hits[i], used ? $"{i}" : "");
                Write(pays[i], !used ? "" : KenoRules.Pays[picked][i] == 0 ? "-" : DigitalRules.Times(KenoRules.Pays[picked][i]));
                hits[i].color = pays[i].color = keno.Drawn[0] >= 0 && i == right ? gold : white;
            }
        }
    }

    public sealed class VideoPokerScreen : DigitalScreen
    {
        private readonly RawImage[] cards = new RawImage[5];
        private readonly GameObject[] holds = new GameObject[5];
        private readonly Image[] rows = new Image[9];
        private readonly TextMeshProUGUI[] pays = new TextMeshProUGUI[9];

        protected override int Look => 7;
        public static Rect Place(int i) => new Rect(40f + i * 186f, 304f, 176f, 247f);

        protected override void Build()
        {
            for (int i = 0; i < 9; i++)
            {
                Rect area = new Rect(24f + i % 3 * 320f, 90f + i / 3 * 66f, 312f, 60f);
                rows[i] = Box(still, area, box, 12f);
                Write(Text(still, new Rect(area.x + 14f, area.y, 196f, area.height), 28f, TextAlignmentOptions.Left), VideoPokerRules.Wins[9 - i]);
                pays[i] = Text(still, new Rect(area.x + 204f, area.y, 94f, area.height), 32f, TextAlignmentOptions.Right, gold);
            }
            for (int i = 0; i < 5; i++)
            {
                Rect area = Place(i);
                cards[i] = Card(top, area);
                Image tag = Box(top, new Rect(area.x + 28f, area.y + 98f, 120f, 50f), good, 16f);
                Write(Text(tag.transform, new Rect(0f, 0f, 120f, 50f), 36f, color: back), "Held");
                holds[i] = tag.gameObject;
            }
        }

        protected override bool Moves(DigitalRules game) => Since < 0.8f;

        protected override void Refresh(DigitalRules game)
        {
            int rank = VideoPokerRules.Rank(((VideoPokerRules)game).Hand);
            for (int i = 0; i < 9; i++)
            {
                rows[i].color = rank == 9 - i ? Accent : box;
                Write(pays[i], DigitalRules.Money((int)Math.Min(DigitalRules.Most, (long)VideoPokerRules.Pays[9 - i] * game.Stake)));
            }
        }

        // What is new turns over from left to right
        protected override void Move(DigitalRules game)
        {
            VideoPokerRules poker = (VideoPokerRules)game;
            int late = 0;
            for (int i = 0; i < 5; i++)
            {
                bool kept = poker.Held[i], live = game.Phase == DigitalRules.Live;
                float turn = kept || poker.Hand[i] == TablePack.Hidden ? 1f : Mathf.Clamp01((Since - late++ * 0.09f) / 0.25f);
                DigitalArt.ShowCard(cards[i], turn < 0.5f ? TablePack.Hidden : poker.Hand[i]);
                cards[i].transform.localScale = new Vector3(Mathf.Max(0.02f, Mathf.Abs(Mathf.Cos(turn * Mathf.PI))), 1f, 1f);
                Put(cards[i], Place(i).center.x, Place(i).center.y - (kept && live ? 8f : 0f));
                if (holds[i].activeSelf != kept)
                    holds[i].SetActive(kept);
            }
        }
    }

    public sealed class LimboScreen : DigitalScreen
    {
        private TextMeshProUGUI number, target, chance;
        private Trail trail;
        private int last = -1;

        protected override int Look => 8;

        protected override void Build()
        {
            trail = new Trail(this, 8, new Rect(20f, 88f, 960f, 46f));
            number = Figure(new Rect(0f, 160f, 1000f, 230f), 190f);
            target = Stat(new Rect(24f, 414f, 468f, 142f), "Target pays", gold);
            chance = Stat(new Rect(508f, 414f, 468f, 142f), "Win chance");
        }

        protected override void Refresh(DigitalRules game)
        {
            LimboRules limbo = (LimboRules)game;
            int goal = LimboRules.Targets[limbo.Target], percent = 990000 / goal;
            trail.Show(limbo.Past, goal);
            Write(target, DigitalRules.Times(goal));
            Write(chance, $"{percent / 100}.{(percent % 100).ToString("00")}%");
            last = -1;
        }

        protected override void Move(DigitalRules game)
        {
            LimboRules limbo = (LimboRules)game;
            bool moving = game.Phase == DigitalRules.Moving;
            float part = moving ? Mathf.Clamp01(Since / (LimboRules.Climb - 0.2f)) : 1f;
            int value = part >= 1f ? limbo.Result : (int)(100f * Mathf.Pow(limbo.Result / 100f, part));
            if (value == last)
                return;
            last = value;
            number.color = part < 1f || game.Won < 0 && !moving ? white : limbo.Result >= LimboRules.Targets[limbo.Target] ? good : bad;
            Count(number, "{0:2}x", value / 100f);
        }
    }

    public sealed class CoinScreen : DigitalScreen
    {
        private readonly Image[] sides = new Image[2], steps = new Image[CoinRules.Longest];
        private Image coin;
        private RawImage face;

        protected override int Look => 9;
        public static Rect Side(int i) => new Rect(i == 0 ? 40f : 740f, 130f, 220f, 270f);

        protected override void Build()
        {
            for (int i = 0; i < 2; i++)
            {
                Rect area = Side(i);
                sides[i] = Box(still, area, raised);
                Icon(still, new Rect(area.x + 40f, area.y + 24f, 140f, 140f), i == 0 ? DigitalArt.Monkey : DigitalArt.Banana);
                Write(Text(still, new Rect(area.x + 10f, area.y + 178f, 200f, 70f), 48f), i == 0 ? "Heads" : "Tails");
            }
            for (int i = 0; i < steps.Length; i++)
            {
                Rect area = new Rect(24f + i * 95.5f, 452f, 90f, 100f);
                steps[i] = Box(still, area, box, 12f);
                Write(Text(still, new Rect(area.x + 4f, area.y + 6f, 82f, 40f), 28f, color: dim), $"{i + 1}");
                int worth = CoinRules.Worth(i + 1);
                Write(Text(still, new Rect(area.x + 4f, area.y + 44f, 82f, 48f), 31f), worth < 10000 ? DigitalRules.Times(worth) : $"{worth / 100}x");
            }
            coin = Box(top, new Rect(0f, 0f, 270f, 270f), ToyKit.Rgb(196, 134, 26), 135f);
            Box(coin.transform, new Rect(10f, 10f, 250f, 250f), ToyKit.Rgb(255, 206, 74), 125f);
            Box(coin.transform, new Rect(28f, 28f, 214f, 214f), ToyKit.Rgb(240, 180, 48), 107f);
            face = Icon(coin.transform, new Rect(55f, 55f, 160f, 160f), DigitalArt.Monkey);
        }

        protected override void Refresh(DigitalRules game)
        {
            CoinRules flip = (CoinRules)game;
            for (int i = 0; i < 2; i++)
                sides[i].color = flip.Side == i && game.Round > 0 ? Accent : raised;
            for (int i = 0; i < steps.Length; i++)
                steps[i].color = i < flip.Streak ? (Color)ToyKit.Rgb(36, 128, 66) : i == flip.Streak && game.Phase != DigitalRules.Ready ? (Color)raised : (Color)box;
        }

        protected override void Move(DigitalRules game)
        {
            CoinRules flip = (CoinRules)game;
            float part = game.Phase == DigitalRules.Moving ? Mathf.Clamp01(Since / (CoinRules.Flip - 0.25f)) : 1f, turn = Mathf.Cos((1f - part) * Mathf.PI * 7f);
            int side = turn >= 0f ? flip.Face : 1 - flip.Face;
            DigitalArt.Show(face, side == 0 ? DigitalArt.Monkey : DigitalArt.Banana);
            coin.transform.localScale = new Vector3(1f, Mathf.Max(0.04f, Mathf.Abs(turn)), 1f);
            Put(coin, 500f, 280f - Mathf.Sin(part * Mathf.PI) * 50f);
        }
    }
}
