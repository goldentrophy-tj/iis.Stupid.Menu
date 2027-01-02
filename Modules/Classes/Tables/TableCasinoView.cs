/*
 * ii's Stupid Menu  Modules/Classes/Tables/TableCasinoView.cs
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
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Tables
{
    /// <summary>One place to bet on. Chips lie at chip, which leaves the print readable.</summary>
    public readonly struct CasinoSpot
    {
        public readonly int bet;
        public readonly Vector2 middle, half, chip;
        public readonly bool touch;

        public CasinoSpot(int bet, float x, float z, float wide, float far, float chipX = 0f, float chipZ = 0f, bool touch = true)
        {
            this.bet = bet;
            middle = new Vector2(x, z);
            half = new Vector2(wide, far);
            chip = middle + new Vector2(chipX, chipZ);
            this.touch = touch;
        }
    }

    /// <summary>What the casino games are played on. Every look starts with $, and $ink is the print of a table as one mesh.</summary>
    public static class CasinoArt
    {
        public const float Line = 0.001f, Cloth = 0.0022f, Print = 0.0034f, Square = 0.0525f, Row = 0.062f, FirstX = -0.28875f, FirstZ = -0.244f;
        public const float WheelSize = 0.24f, Pocket = 0.133f, Track = 0.216f, Ball = 0.0065f, Step = 360f / 37f, Slice = 360f / 54f;
        public static readonly Vector3 Wheel = new Vector3(0f, 0f, 0.225f), BigWheel = new Vector3(0f, 0.255f, 0.29f), Tray = new Vector3(0f, 0f, 0.16f);
        public static readonly Quaternion Lean = Quaternion.Euler(8f, 0f, 0f);

        private static readonly Dictionary<string, Material> prints = new Dictionary<string, Material>();
        private static readonly Dictionary<Type, CasinoSpot[]> spots = new Dictionary<Type, CasinoSpot[]>();
        private static readonly Color32 white = ToyKit.Rgb(236, 236, 228), felt = ToyKit.Rgb(24, 90, 62), red = ToyKit.Rgb(186, 34, 38), black = ToyKit.Rgb(30, 30, 34), green = ToyKit.Rgb(22, 132, 70), blue = ToyKit.Rgb(34, 70, 140), wood = ToyKit.Rgb(112, 66, 36), dark = ToyKit.Rgb(70, 40, 24), gold = ToyKit.Rgb(222, 176, 70), ink = ToyKit.Rgb(0, 0, 0);
        private static readonly Color32[] slices = { ToyKit.Rgb(240, 200, 60), ToyKit.Rgb(48, 112, 210), ToyKit.Rgb(150, 74, 190), ToyKit.Rgb(44, 146, 76), ToyKit.Rgb(204, 48, 48), ToyKit.Rgb(250, 236, 130), ToyKit.Rgb(110, 72, 48) };

        public static string NameOf(CasinoRules game) => game is RouletteRules ? "roulette" : game is CrapsRules ? "craps" : game is BaccaratRules ? "baccarat" : game is SicBoRules ? "sicbo" : game is ThreeCardRules ? "three" : game is WarRules ? "war" : "six";
        /// <summary>Every seat has its own spots, the others share one table.</summary>
        public static bool Apart(CasinoRules game) => game is ThreeCardRules || game is WarRules;

        public static void Free()
        {
            foreach (Material material in prints.Values)
                if (material != null)
                    Object.Destroy(material);
            prints.Clear();
        }

        #region Spots

        public static CasinoSpot[] Spots(CasinoRules game)
        {
            if (!spots.TryGetValue(game.GetType(), out CasinoSpot[] made))
                spots[game.GetType()] = made = Make(game).ToArray();
            return made;
        }

        /// <summary>The first one a finger is in counts, so the lines come before the squares.</summary>
        private static IEnumerable<CasinoSpot> Make(CasinoRules game)
        {
            switch (game)
            {
                case RouletteRules _:
                    IEnumerable<int> order = Enumerable.Range(0, RouletteRules.Layout.Length).OrderByDescending(i => RouletteRules.Layout[i].y < -1 || i == 0 ? 0 : (RouletteRules.Layout[i].x & 1) + (RouletteRules.Layout[i].y & 1));
                    return order.Select(i =>
                    {
                        (int x, int y, int[] covers) = RouletteRules.Layout[i];
                        float across = FirstX + x * Square * 0.5f;
                        if (y < -1)
                            return new CasinoSpot(i, across, y == -3 ? -0.2975f : -0.3425f, Square * (y == -3 ? 2f : 1f), 0.0225f, y == -3 ? Square : Square * 0.62f);
                        if (i == 0)
                            return new CasinoSpot(i, across, FirstZ + Row, Square * 0.5f, Row * 1.5f, 0f, -Row * 0.5f);
                        return new CasinoSpot(i, across, y < 0 ? FirstZ - Row * 0.5f : FirstZ + y * Row * 0.5f, (x & 1) == 1 ? 0.0095f : Square * 0.5f, (y & 1) == 1 ? 0.0095f : Row * 0.5f);
                    });
                case CrapsRules _:
                    List<CasinoSpot> craps = new List<CasinoSpot>
                    {
                        new CasinoSpot(CrapsRules.Pass, 0f, -0.3455f, 0.315f, 0.0225f, -0.28f), new CasinoSpot(CrapsRules.PassOdds, -0.24f, -0.3455f, 0f, 0f, touch: false),
                        new CasinoSpot(CrapsRules.DontPass, 0f, -0.299f, 0.315f, 0.019f, -0.28f), new CasinoSpot(CrapsRules.DontOdds, -0.24f, -0.299f, 0f, 0f, touch: false),
                        new CasinoSpot(CrapsRules.Field, 0f, -0.2525f, 0.315f, 0.0225f, -0.28f), new CasinoSpot(CrapsRules.DontCome, -0.21f, -0.2025f, 0.105f, 0.0225f, -0.07f), new CasinoSpot(CrapsRules.Come, 0.105f, -0.2025f, 0.21f, 0.0225f, -0.175f)
                    };
                    for (int i = 0; i < 6; i++)
                    {
                        float x = (i - 2.5f) * 0.105f;
                        craps.Add(new CasinoSpot(CrapsRules.DontAtOdds + i, x, -0.0625f, 0.0525f, 0.0175f, 0.036f));
                        craps.Add(new CasinoSpot(CrapsRules.DontAt + i, x - 0.036f, -0.0625f, 0f, 0f, touch: false));
                        craps.Add(new CasinoSpot(CrapsRules.ComeOdds + i, x, -0.11f, 0.0525f, 0.03f, 0.036f));
                        craps.Add(new CasinoSpot(CrapsRules.ComeAt + i, x - 0.036f, -0.11f, 0f, 0f, touch: false));
                        craps.Add(new CasinoSpot(CrapsRules.Place + i, x, -0.1575f, 0.0525f, 0.0175f, 0.036f));
                    }
                    return craps;
                case BaccaratRules _:
                    return new[] { new CasinoSpot(0, 0f, -0.2925f, 0.31f, 0.0475f), new CasinoSpot(1, 0f, -0.1925f, 0.31f, 0.0475f), new CasinoSpot(2, 0f, -0.1125f, 0.31f, 0.0275f) };
                case SicBoRules _:
                    List<CasinoSpot> dice = new List<CasinoSpot>();
                    for (int i = 0; i < 4; i++)
                        dice.Add(new CasinoSpot(i, i % 2 == 0 ? -0.32f : 0.32f, i < 2 ? -0.0975f : -0.1475f, 0.055f, 0.025f, 0.036f));
                    // Odd is on the left under Small, Even on the right under Big
                    for (int i = 0; i < 6; i++)
                    {
                        dice.Add(new CasinoSpot(SicBoRules.Double + i, i < 3 ? -0.2425f + i * 0.045f : 0.1525f + (i - 3) * 0.045f, -0.1225f, 0.0225f, 0.05f, 0f, -0.033f));
                        dice.Add(new CasinoSpot(SicBoRules.Triple + i, (i - 2.5f) * 0.26f / 6f, -0.0975f, 0.13f / 6f, 0.025f, 0f, -0.012f));
                        dice.Add(new CasinoSpot(SicBoRules.Single + i, (i - 2.5f) * 0.125f, -0.325f, 0.0625f, 0.0275f, 0.03f));
                    }
                    dice.Add(new CasinoSpot(SicBoRules.AnyTriple, 0f, -0.1475f, 0.13f, 0.025f, 0.105f));
                    for (int i = 0; i < 14; i++)
                        dice.Add(new CasinoSpot(SicBoRules.Sum + i, (i - 6.5f) * 0.75f / 14f, -0.2025f, 0.375f / 14f, 0.03f, 0f, -0.014f));
                    for (int i = 0; i < 15; i++)
                        dice.Add(new CasinoSpot(SicBoRules.Pair + i, (i - 7) * 0.05f, -0.265f, 0.025f, 0.0325f, 0f, -0.016f));
                    return dice;
                case ThreeCardRules _:
                case WarRules _:
                    return new[] { new CasinoSpot(0, 0f, -0.27f, 0.034f, 0.034f), new CasinoSpot(1, -0.085f, -0.27f, 0.034f, 0.034f), new CasinoSpot(2, 0.085f, -0.27f, 0.034f, 0.034f, touch: false) };
                default:
                    return Enumerable.Range(0, 7).Select(i => new CasinoSpot(i, (i - 3) * 0.1f, -0.26f, 0.05f, 0.075f, 0f, -0.052f));
            }
        }

        #endregion

        #region Shapes

        private static Vector3 Around(float angle, float radius, float height) => new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * radius, height, Mathf.Cos(angle * Mathf.Deg2Rad) * radius);

        private static void Flat(ToyMesh mesh, float x, float z, float wide, float far, float height, Color32 color) =>
            mesh.Quad(new Vector3(x - wide, height, z - far), new Vector3(x - wide, height, z + far), new Vector3(x + wide, height, z + far), new Vector3(x + wide, height, z - far), color);

        private static void Field(ToyMesh mesh, CasinoSpot spot, Color32 color)
        {
            const float line = 0.0009f;
            Flat(mesh, spot.middle.x, spot.middle.y, spot.half.x + line, spot.half.y + line, Line, white);
            Flat(mesh, spot.middle.x, spot.middle.y, spot.half.x - line, spot.half.y - line, Cloth, color);
        }

        /// <summary>Part of a ring that faces up, from one angle to the next.</summary>
        private static void Ring(ToyMesh mesh, float inner, float innerHeight, float outer, float outerHeight, Color32 color, float from = 0f, float to = 360f, int parts = 60)
        {
            for (int i = 0; i < parts; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)parts), b = Mathf.Lerp(from, to, (i + 1f) / parts);
                mesh.Quad(Around(a, inner, innerHeight), Around(a, outer, outerHeight), Around(b, outer, outerHeight), Around(b, inner, innerHeight), color);
            }
        }

        private static void Pips(ToyMesh mesh, float x, float z, float size, int value)
        {
            Flat(mesh, x, z, size, size, Print, white);
            for (int spot = 0; spot < 9; spot++)
                if (spot == 4 ? value % 2 == 1 : spot == 0 || spot == 8 ? value > 1 : spot == 2 || spot == 6 ? value > 3 : (spot == 3 || spot == 5) && value == 6)
                {
                    float across = x + (spot % 3 - 1) * size * 0.55f, up = z + (1 - spot / 3) * size * 0.55f, dot = size * 0.26f;
                    mesh.Quad(new Vector3(across - dot, Print + 0.0008f, up), new Vector3(across, Print + 0.0008f, up + dot), new Vector3(across + dot, Print + 0.0008f, up), new Vector3(across, Print + 0.0008f, up - dot), value == 1 || value == 4 ? red : black);
                }
        }

        private static ToyMesh Chip(ToyMesh mesh, Color32 color, float height)
        {
            mesh.Tube(Vector3.up * height, Vector3.up * (height + 0.0045f), 0.0175f, 0.0175f, color, 16);
            for (int i = 0; i < 6; i++)
            {
                Vector3 way = Around(i * 60f, 1f, 0f), side = Around(i * 60f + 90f, 0.003f, 0f), low = Vector3.up * (height + 0.0002f), high = Vector3.up * (height + 0.0047f);
                mesh.Quad(way * 0.0177f - side + low, way * 0.0177f - side + high, way * 0.0177f + side + high, way * 0.0177f + side + low, white);
                mesh.Quad(way * 0.0177f + side + high, way * 0.0177f - side + high, way * 0.0125f - side + high, way * 0.0125f + side + high, white);
            }
            return mesh;
        }

        public static Mesh MeshOf(string look)
        {
            if (look.StartsWith("$ink"))
                return Ink(look);
            ToyMesh mesh = new ToyMesh();
            string name = look.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
            int number = name.Length < look.Length ? int.Parse(look.Substring(name.Length)) : 0;
            switch (name)
            {
                case "$glow":
                    Flat(mesh, 0f, 0f, number / 10000 / 10000f, number % 10000 / 10000f, 0f, white);
                    break;
                case "$stack":
                    for (int i = 0; i < number % 10; i++)
                        Chip(mesh, TableArt.SeatColors[number / 10], i * 0.005f);
                    break;
                case "$roulette":
                    foreach (CasinoSpot spot in Spots(new RouletteRules()))
                    {
                        (int x, int y, int[] covers) = RouletteRules.Layout[spot.bet];
                        if (covers.Length == 1)
                            Field(mesh, spot, covers[0] == 0 ? green : RouletteRules.Red(covers[0]) ? red : black);
                        else if (y < -1 || x == 24)
                            Field(mesh, spot, y == -5 && x == 9 ? red : y == -5 && x == 13 ? black : felt);
                    }
                    break;
                case "$craps":
                    foreach (CasinoSpot spot in Spots(new CrapsRules()).Where(spot => spot.touch))
                        Field(mesh, spot, spot.bet == CrapsRules.Field ? ToyKit.Rgb(30, 104, 74) : spot.bet == CrapsRules.Come ? ToyKit.Rgb(140, 40, 42) : spot.bet == CrapsRules.DontPass || spot.bet == CrapsRules.DontCome || spot.bet >= CrapsRules.DontAt ? ToyKit.Rgb(18, 66, 48) : spot.bet >= CrapsRules.ComeOdds ? blue : felt);
                    break;
                case "$puck":
                    mesh.Tube(Vector3.zero, Vector3.up * 0.006f, 0.021f, 0.021f, number == 1 ? white : black, 20).Tube(Vector3.up * 0.006f, Vector3.up * 0.0062f, 0.018f, 0.018f, number == 1 ? ToyKit.Rgb(250, 250, 246) : ToyKit.Rgb(46, 46, 52), 20);
                    break;
                case "$baccarat":
                    foreach (CasinoSpot spot in Spots(new BaccaratRules()))
                        Field(mesh, spot, spot.bet == 0 ? blue : spot.bet == 1 ? red : green);
                    foreach (float side in new[] { -0.17f, 0.17f })
                        Field(mesh, new CasinoSpot(0, side, 0.055f, 0.135f, 0.06f), felt);
                    break;
                case "$sicbo":
                    foreach (CasinoSpot spot in Spots(new SicBoRules()))
                    {
                        Field(mesh, spot, spot.bet < 4 ? spot.bet % 2 == 0 ? blue : red : spot.bet >= SicBoRules.Single ? ToyKit.Rgb(70, 40, 92) : spot.bet >= SicBoRules.Pair ? felt : spot.bet >= SicBoRules.Sum ? ToyKit.Rgb(18, 66, 48) : ToyKit.Rgb(110, 34, 36));
                        float x = spot.middle.x, z = spot.middle.y;
                        if (spot.bet >= SicBoRules.Single)
                            Pips(mesh, x - 0.03f, z, 0.017f, spot.bet - SicBoRules.Single + 1);
                        else if (spot.bet >= SicBoRules.Pair)
                        {
                            Pips(mesh, x - 0.0115f, z + 0.015f, 0.0095f, SicBoRules.Pairs[spot.bet - SicBoRules.Pair].a);
                            Pips(mesh, x + 0.0115f, z + 0.015f, 0.0095f, SicBoRules.Pairs[spot.bet - SicBoRules.Pair].b);
                        }
                        else if (spot.bet >= SicBoRules.Double && spot.bet < SicBoRules.Sum)
                            for (int i = 0; i < 2; i++)
                                Pips(mesh, x, z + 0.032f - i * 0.028f, 0.0115f, spot.bet - SicBoRules.Double + 1);
                        else if (spot.bet >= SicBoRules.Triple && spot.bet < SicBoRules.AnyTriple)
                            Pips(mesh, x - 0.009f, z + 0.011f, 0.0095f, spot.bet - SicBoRules.Triple + 1);
                    }
                    Ring(mesh.At(Tray), 0f, 0.0025f, 0.095f, 0.0025f, ToyKit.Rgb(120, 30, 34));
                    Ring(mesh, 0.095f, 0.0025f, 0.1f, 0.006f, gold);
                    Ring(mesh, 0.1f, 0.006f, 0.106f, 0f, gold);
                    break;
                case "$cup":
                    mesh.Tube(Vector3.zero, Vector3.up * 0.075f, 0.076f, 0.066f, black, 28).Tube(Vector3.up * 0.075f, Vector3.up * 0.09f, 0.066f, 0.045f, black, 28);
                    foreach (float height in new[] { 0.004f, 0.066f })
                        mesh.Tube(Vector3.up * height, Vector3.up * (height + 0.006f), 0.0775f - height * 0.13f, 0.0768f - height * 0.13f, gold, 28, caps: false);
                    mesh.Ball(Vector3.up * 0.096f, new Vector3(0.013f, 0.012f, 0.013f), gold);
                    break;
                case "$three":
                case "$war":
                    for (int seat = 0; seat < CasinoRules.MostSeats; seat++)
                        foreach (CasinoSpot spot in Spots(name == "$war" ? (CasinoRules)new WarRules() : new ThreeCardRules()))
                        {
                            mesh.At(Quaternion.Euler(0f, seat * 60f, 0f) * new Vector3(spot.middle.x, 0f, spot.middle.y));
                            Ring(mesh, 0f, Line, 0.034f, Line, white, parts: 32);
                            Ring(mesh, 0f, Cloth, 0.0322f, Cloth, spot.bet == 1 ? ToyKit.Rgb(18, 66, 48) : felt, parts: 32);
                        }
                    break;
                case "$six":
                    foreach (CasinoSpot spot in Spots(new BigSixRules()))
                        Field(mesh, spot, slices[spot.bet]);
                    break;
                case "$bowl":
                    mesh.Tube(Vector3.zero, Vector3.up * 0.034f, WheelSize, WheelSize, wood, 60, caps: false);
                    Ring(mesh, 0.226f, 0.036f, WheelSize, 0.034f, ToyKit.Rgb(146, 92, 52));
                    Ring(mesh, 0.205f, 0.024f, 0.226f, 0.033f, dark);
                    mesh.Tube(Vector3.up * 0.033f, Vector3.up * 0.036f, 0.226f, 0.226f, dark, 60, caps: false);
                    Ring(mesh, 0.182f, 0.016f, 0.205f, 0.024f, wood);
                    for (int i = 0; i < 8; i++)
                        mesh.At(Around(i * 45f + 22.5f, 0.196f, 0.0215f), new Vector3(-20f, i * 45f + 22.5f, 0f)).Box(Vector3.zero, i % 2 == 0 ? new Vector3(0.004f, 0.004f, 0.014f) : new Vector3(0.014f, 0.004f, 0.004f), gold);
                    break;
                case "$rotor":
                    for (int i = 0; i < 37; i++)
                    {
                        float from = (i - 0.5f) * Step, to = from + Step;
                        Color32 color = RouletteRules.Wheel[i] == 0 ? green : RouletteRules.Red(RouletteRules.Wheel[i]) ? red : black;
                        Ring(mesh, 0.148f, 0.013f, 0.181f, 0.016f, color, from, to, 2);
                        Ring(mesh, 0.118f, 0.006f, 0.148f, 0.006f, color, from, to, 2);
                        mesh.At(Around(from, Pocket, 0.0095f), new Vector3(0f, from, 0f)).Box(Vector3.zero, new Vector3(0.0014f, 0.007f, 0.03f), gold);
                        mesh.At(Vector3.zero);
                    }
                    mesh.Tube(Vector3.up * 0.006f, Vector3.up * 0.013f, 0.148f, 0.148f, dark, 60, caps: false);
                    Ring(mesh, 0.03f, 0.03f, 0.118f, 0.013f, wood);
                    mesh.Tube(Vector3.up * 0.006f, Vector3.up * 0.013f, 0.118f, 0.118f, dark, 60, caps: false);
                    mesh.Tube(Vector3.up * 0.02f, Vector3.up * 0.036f, 0.034f, 0.018f, gold, 20).Tube(Vector3.up * 0.036f, Vector3.up * 0.056f, 0.009f, 0.007f, gold, 14).Ball(Vector3.up * 0.06f, Vector3.one * 0.01f, gold, 6, 12);
                    for (int i = 0; i < 4; i++)
                        mesh.Tube(Vector3.up * 0.046f, Around(i * 90f, 0.042f, 0.046f), 0.0035f, 0.0028f, gold, 8).Ball(Around(i * 90f, 0.044f, 0.046f), Vector3.one * 0.006f, gold, 5, 8);
                    break;
                case "$ball":
                    mesh.Ball(Vector3.zero, Vector3.one * Ball, ToyKit.Rgb(250, 250, 250), 8, 12);
                    break;
                case "$stand":
                    mesh.Box(BigWheel + new Vector3(0f, -BigWheel.y + 0.007f, 0.045f), new Vector3(0.26f, 0.016f, 0.09f), wood).Box(new Vector3(0f, 0.13f, BigWheel.z + 0.045f), new Vector3(0.036f, 0.26f, 0.02f), wood);
                    mesh.Box(new Vector3(0f, 0.38f, BigWheel.z + 0.06f), new Vector3(0.022f, 0.25f, 0.012f), wood);
                    Vector3 pivot = BigWheel + Lean * new Vector3(0f, 0.244f, 0f);
                    mesh.Tube(pivot + Vector3.back * 0.012f, new Vector3(0f, pivot.y, BigWheel.z + 0.06f), 0.006f, 0.006f, gold, 12);
                    break;
                case "$flap":
                    mesh.Tri(new Vector3(-0.007f, 0.004f, -0.006f), new Vector3(0.007f, 0.004f, -0.006f), new Vector3(0f, -0.04f, -0.006f), ToyKit.Rgb(250, 90, 60), true).Tube(Vector3.back * 0.012f, Vector3.back * 0.004f, 0.008f, 0.008f, gold, 12);
                    break;
                case "$bigwheel":
                    Vector3 On(float angle, float radius) => new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * radius, Mathf.Cos(angle * Mathf.Deg2Rad) * radius, 0f);
                    for (int i = 0; i < 54; i++)
                    {
                        float a = (i - 0.5f) * Slice, b = a + Slice;
                        mesh.Quad(On(a, 0.1f), On(a, 0.2f), On(b, 0.2f), On(b, 0.1f), slices[BigSixRules.Wheel[i]]);
                        mesh.Quad(On(a, 0.2f), On(a, 0.212f), On(b, 0.212f), On(b, 0.2f), wood);
                        mesh.Quad(On(a, 0.212f), On(a, 0.212f) + Vector3.forward * 0.012f, On(b, 0.212f) + Vector3.forward * 0.012f, On(b, 0.212f), dark);
                        mesh.Tri(Vector3.back * 0.002f, On(a, 0.1f), On(b, 0.1f), i % 2 == 0 ? red : ToyKit.Rgb(150, 26, 30));
                        mesh.Tri(Vector3.forward * 0.012f, On(b, 0.212f) + Vector3.forward * 0.012f, On(a, 0.212f) + Vector3.forward * 0.012f, dark);
                        mesh.Tube(On(a, 0.206f), On(a, 0.206f) + Vector3.back * 0.008f, 0.0018f, 0.0014f, gold, 6);
                    }
                    mesh.Tube(Vector3.zero, Vector3.back * 0.012f, 0.03f, 0.024f, gold, 24);
                    break;
            }
            return mesh.Build();
        }

        #endregion

        #region Print

        public static Material MaterialOf(string look)
        {
            if (look.StartsWith("$ink"))
                return prints[look];
            if (!look.StartsWith("$glow"))
                return ToyKit.Solid;
            if (!prints.TryGetValue("$glow", out Material glow) || glow == null)
            {
                prints["$glow"] = glow = ToyKit.Blended(null, false);
                glow.color = new Color(1f, 0.9f, 0.3f, 0.45f);
                glow.renderQueue--;
            }
            return glow;
        }

        // shortcut: keeps the font it was made with until the mod is turned off, build it again on a font change if that bothers anyone
        private static Mesh Ink(string look)
        {
            // Text Mesh Pro rounds small sizes, so it writes big and is scaled down here
            const float small = 0.01f;
            TextMeshPro writer = new GameObject("Ink").AddComponent<TextMeshPro>();
            writer.renderer.enabled = false;
            writer.alignment = TextAlignmentOptions.Center;
            writer.textWrappingMode = TextWrappingModes.NoWrap;
            writer.enableAutoSizing = true;
            writer.fontSizeMin = 1f;
            List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
            List<Vector4> letters = new List<Vector4>();
            List<Vector2> extra = new List<Vector2>();
            List<Color32> colors = new List<Color32>();
            List<int> triangles = new List<int>();

            void Write(string text, Vector3 at, Quaternion turn, float wide, float high, Color32 color)
            {
                writer.rectTransform.sizeDelta = new Vector2(wide, high) / small;
                writer.fontSizeMax = high / small * 9f;
                writer.color = color;
                ToyPlayer.StyleText(writer, text);
                writer.ForceMeshUpdate(true);
                TMP_MeshInfo info = writer.textInfo.meshInfo[0];
                int start = points.Count, count = writer.textInfo.characterInfo.Take(writer.textInfo.characterCount).Count(letter => letter.isVisible && letter.materialReferenceIndex == 0) * 4;
                for (int i = 0; i < count; i++)
                {
                    points.Add(at + turn * (info.vertices[i] * small));
                    normals.Add(turn * Vector3.back);
                    Vector4 letter = info.uvs0[i];
                    letter.w *= small;
                    letters.Add(letter);
                    extra.Add(info.uvs2[i]);
                    colors.Add(info.colors32[i]);
                }
                for (int i = 0; i < count / 4 * 6; i++)
                    triangles.Add(start + info.triangles[i]);
            }
            void Lay(string text, float x, float z, float wide, float high, Color32? color = null) => Write(text, new Vector3(x, Print, z), Quaternion.Euler(90f, 0f, 0f), wide, high, color ?? white);

            switch (look.Substring(4))
            {
                case "roulette":
                    string[] halves = { "1 TO 18", "EVEN", "RED", "BLACK", "ODD", "19 TO 36" };
                    foreach (CasinoSpot spot in Spots(new RouletteRules()))
                    {
                        (int x, int y, int[] covers) = RouletteRules.Layout[spot.bet];
                        if (covers.Length == 1)
                            Lay(covers[0].ToString(), spot.middle.x, spot.middle.y, 0.044f, 0.032f);
                        else if (y == -5)
                            Lay(halves[x / 4], spot.middle.x - 0.012f, spot.middle.y, 0.066f, 0.024f);
                        else if (y == -3)
                            Lay(x == 3 ? "1ST 12" : x == 11 ? "2ND 12" : "3RD 12", spot.middle.x, spot.middle.y, 0.1f, 0.026f);
                        else if (x == 24)
                            Lay("2 TO 1", spot.middle.x, spot.middle.y, 0.044f, 0.02f);
                    }
                    break;
                case "rotor":
                    for (int i = 0; i < 37; i++)
                        Write(RouletteRules.Wheel[i].ToString(), Around(i * Step, 0.1645f, 0.0162f), Quaternion.Euler(90f, i * Step + 180f, 0f), 0.023f, 0.022f, white);
                    break;
                case "craps":
                    Lay("PASS LINE", 0f, -0.3455f, 0.3f, 0.034f);
                    Lay("DON'T PASS   12 IS A TIE", 0f, -0.299f, 0.3f, 0.022f);
                    Lay("FIELD   2 pays double   3   4   9   10   11   12 pays triple", 0.02f, -0.2525f, 0.5f, 0.024f);
                    Lay("DON'T COME", -0.19f, -0.2025f, 0.12f, 0.022f);
                    Lay("COME", 0.105f, -0.2025f, 0.3f, 0.034f);
                    for (int i = 0; i < 6; i++)
                    {
                        float x = (i - 2.5f) * 0.105f;
                        Lay(i == 2 ? "SIX" : i == 4 ? "NINE" : CrapsRules.Numbers[i].ToString(), x, -0.11f, 0.05f, i % 2 == 0 && i > 0 ? 0.026f : 0.046f, gold);
                        Lay("DON'T", x, -0.0625f, 0.044f, 0.013f);
                        Lay("PLACE", x - 0.012f, -0.1575f, 0.05f, 0.015f);
                    }
                    break;
                case "puck0":
                case "puck1":
                    Write(look == "$inkpuck1" ? "ON" : "OFF", Vector3.up * 0.0072f, Quaternion.Euler(90f, 0f, 0f), 0.03f, 0.02f, look == "$inkpuck1" ? ink : white);
                    break;
                case "baccarat":
                    Lay("PLAYER", -0.205f, -0.283f, 0.18f, 0.046f);
                    Lay("PAYS 1 TO 1", -0.205f, -0.322f, 0.18f, 0.016f);
                    Lay("BANKER", -0.205f, -0.183f, 0.18f, 0.046f);
                    Lay("PAYS 19 TO 20", -0.205f, -0.222f, 0.18f, 0.016f);
                    Lay("TIE   8 TO 1", -0.205f, -0.1125f, 0.18f, 0.034f);
                    Lay("PLAYER", -0.17f, 0.129f, 0.2f, 0.022f);
                    Lay("BANKER", 0.17f, 0.129f, 0.2f, 0.022f);
                    break;
                case "sicbo":
                    foreach (CasinoSpot spot in Spots(new SicBoRules()))
                    {
                        float x = spot.middle.x, z = spot.middle.y;
                        if (spot.bet < 4)
                        {
                            Lay(spot.bet == 0 ? "SMALL" : spot.bet == 1 ? "BIG" : spot.bet == 2 ? "ODD" : "EVEN", x - 0.014f, z + (spot.bet < 2 ? 0.006f : 0f), 0.07f, 0.022f);
                            if (spot.bet < 2)
                                Lay(spot.bet == 0 ? "4 TO 10" : "11 TO 17", x - 0.014f, z - 0.013f, 0.07f, 0.012f);
                        }
                        else if (spot.bet >= SicBoRules.Triple && spot.bet < SicBoRules.AnyTriple)
                            Lay("x3", x + 0.0105f, z + 0.011f, 0.018f, 0.018f);
                        else if (spot.bet == SicBoRules.AnyTriple)
                            Lay("ANY TRIPLE   30 TO 1", x - 0.018f, z, 0.2f, 0.022f);
                        else if (spot.bet >= SicBoRules.Sum && spot.bet < SicBoRules.Pair)
                        {
                            Lay((spot.bet - SicBoRules.Sum + 4).ToString(), x, z + 0.011f, 0.046f, 0.03f);
                            Lay($"{SicBoRules.Pays(spot.bet)}:1", x, z - 0.017f, 0.044f, 0.018f, gold);
                        }
                    }
                    Lay("DOUBLE  10 TO 1", -0.1975f, -0.059f, 0.13f, 0.018f, gold);
                    Lay("TRIPLE  180 TO 1", 0f, -0.059f, 0.2f, 0.018f, gold);
                    Lay("DOUBLE  10 TO 1", 0.1975f, -0.059f, 0.13f, 0.018f, gold);
                    Lay("TWO DICE  5 TO 1          ONE DIE  1 TO 1 FOR EACH", 0f, -0.365f, 0.5f, 0.018f, gold);
                    break;
                case "three":
                case "war":
                    string[] names = look == "$inkwar" ? new[] { "BET", "TIE", "WAR" } : new[] { "ANTE", "PAIR PLUS", "PLAY" };
                    foreach (CasinoSpot spot in Spots(look == "$inkwar" ? (CasinoRules)new WarRules() : new ThreeCardRules()))
                        for (int seat = 0; seat < CasinoRules.MostSeats; seat++)
                        {
                            Quaternion side = Quaternion.Euler(0f, seat * 60f, 0f);
                            Write(names[spot.bet], side * new Vector3(spot.middle.x, Print, spot.middle.y - 0.044f), side * Quaternion.Euler(90f, 0f, 0f), 0.075f, 0.015f, white);
                        }
                    break;
                case "six":
                    foreach (CasinoSpot spot in Spots(new BigSixRules()))
                    {
                        Color32 color = spot.bet == 0 || spot.bet == 5 ? ink : white;
                        Lay(BigSixRules.SpotNames[spot.bet].ToUpper(), spot.middle.x, spot.middle.y + 0.045f, 0.088f, spot.bet < 5 ? 0.05f : 0.026f, color);
                        Lay($"{BigSixRules.Pays[spot.bet]} TO 1", spot.middle.x, spot.middle.y + 0.005f, 0.08f, 0.02f, color);
                    }
                    break;
                case "bigwheel":
                    for (int i = 0; i < 54; i++)
                    {
                        int bet = BigSixRules.Wheel[i];
                        Quaternion turn = Quaternion.Euler(0f, 0f, -i * Slice);
                        Write(BigSixRules.SpotNames[bet].ToUpper(), turn * new Vector3(0f, bet < 5 ? 0.184f : 0.15f, -0.0015f), bet < 5 ? turn : turn * Quaternion.Euler(0f, 0f, 90f), bet < 5 ? 0.021f : 0.08f, bet < 5 ? 0.024f : 0.018f, bet == 0 || bet == 5 ? ink : white);
                    }
                    break;
            }

            prints[look] = new Material(writer.fontSharedMaterial);
            Object.Destroy(writer.gameObject);
            Mesh mesh = new Mesh { name = "iiMenu_Ink" };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, letters);
            mesh.SetUVs(1, extra);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        #endregion
    }

    public sealed partial class GameTable
    {
        private int coin, about = -1, castRound = -1, tick;
        private float castUntil;
        private bool casting, taking;

        private void ForgetCasino()
        {
            coin = 0;
            about = castRound = -1;
            casting = taking = false;
        }

        private string CasinoExtra(CasinoRules game, int seat)
        {
            if (!game.In[seat])
                return "\nnext round";
            int bet = game.Total(seat), won = game.Won[seat];
            string text = $"\n{game.Chips[seat]}" + (game.Phase == 2 && won != 0 ? won > 0 ? $", won {won}" : $", lost {-won}" : bet > 0 ? $", bet {bet}" : "") + (game.Phase == 0 && game.Ready[seat] ? ", ready" : "");
            if (game is ThreeCardRules three && three.Hand[seat].Count == 3)
                return text + (three.Choice[seat] == 2 ? "\nfolded" : three.Hand[seat][0] < 52 ? "\n" + ThreeCardRules.HandNames[ThreeCardRules.Value(three.Hand[seat]) >> 12] : three.Choice[seat] == 1 ? "\nplays" : "");
            return text;
        }

        private string DrawCasino(CasinoRules game, string text)
        {
            if (game.Round != castRound)
            {
                castRound = game.Round;
                casting = game.Phase == 1 && game.Clock > 0;
                castUntil = Time.unscaledTime + game.Clock * 0.1f;
            }

            bool apart = CasinoArt.Apart(game);
            int me = Seat >= 0 && game.In[Seat] ? Seat : -1;
            Quaternion front = SeatTurn(panelSeat);
            string name = CasinoArt.NameOf(game);
            view.Put(900, "$" + name, Vector3.zero, apart ? Quaternion.identity : front);
            view.Put(901, "$ink" + name, Vector3.zero, apart ? Quaternion.identity : front);

            CasinoSpot[] spots = CasinoArt.Spots(game);
            bool open = me >= 0 && game.Phase == 0 && !game.Ready[me];
            for (int i = 0; i < spots.Length; i++)
            {
                CasinoSpot spot = spots[i];
                int piled = 0;
                for (int seat = 0; seat < game.Seats; seat++)
                {
                    int bet = game.Bets[seat][spot.bet];
                    if (bet == 0)
                        continue;
                    Vector3 at = new Vector3(spot.chip.x, CasinoArt.Cloth, spot.chip.y);
                    if (apart)
                    {
                        Chips(5000 + seat * 100 + spot.bet * 20, bet, SeatTurn(seat) * at);
                        continue;
                    }
                    float size = 0.62f;
                    if (game is BaccaratRules)
                    {
                        at.x = -0.075f + seat * 0.07f;
                        size = 1f;
                    }
                    else
                        at.y += piled * 0.005f * size;
                    int count = bet < 10 ? 1 : bet < 25 ? 2 : bet < 100 ? 3 : bet < 500 ? 4 : 5;
                    piled += count;
                    view.Put(6000 + spot.bet * 6 + seat, $"$stack{seat * 10 + count}", front * at, front, size: size);
                }
                if (!apart && me >= 0 && game.Bets[me][spot.bet] > 0)
                    view.Label(front * (game is BaccaratRules ? new Vector3(-0.075f + me * 0.07f, 0.042f, spot.chip.y) : new Vector3(spot.chip.x, piled * 0.0031f + 0.016f, spot.chip.y)), game.Bets[me][spot.bet].ToString(), 0.13f, Color.white);
                Vector3 middle = new Vector3(spot.middle.x, CasinoArt.Cloth, spot.middle.y);
                if (game.Phase == 2 && Mathf.Min(spot.half.x, spot.half.y) > 0.012f && game.Odds(spot.bet).times > 0)
                    view.Put(7000 + i, $"$glow{Mathf.RoundToInt(spot.half.x * 10000f) * 10000 + Mathf.RoundToInt(spot.half.y * 10000f)}", front * (middle + Vector3.up * 0.0006f), front);
                if (open && spot.touch)
                    view.Spot(i, SeatTurn(apart ? me : panelSeat) * middle, new Vector3(spot.half.x, 0.014f, spot.half.y), true, SeatTurn(apart ? me : panelSeat));
            }

            switch (game)
            {
                case RouletteRules roulette:
                    Quaternion turned = front * Quaternion.Euler(0f, WheelTurn(roulette.Result), 0f);
                    view.Put(902, "$bowl", front * CasinoArt.Wheel, front);
                    view.Put(903, "$rotor", front * CasinoArt.Wheel, turned);
                    view.Put(904, "$inkrotor", front * CasinoArt.Wheel, turned);
                    view.Put(905, "$ball", front * (CasinoArt.Wheel + BallAt(180f, CasinoArt.Pocket)), front);
                    if (roulette.Result >= 0 && roulette.Phase != 1)
                        view.Label(front * (CasinoArt.Wheel + Vector3.up * 0.13f), $"{roulette.Result} {RouletteRules.Color(roulette.Result)}", 0.3f, Color.white);
                    break;
                case CrapsRules craps:
                    int point = Array.IndexOf(CrapsRules.Numbers, craps.Point);
                    Vector3 puck = front * new Vector3(point < 0 ? -0.35f : (point - 2.5f) * 0.105f, CasinoArt.Cloth, point < 0 ? -0.11f : -0.021f);
                    view.Put(906 + (point < 0 ? 0 : 2), point < 0 ? "$puck0" : "$puck1", puck, front);
                    view.Put(907 + (point < 0 ? 0 : 2), point < 0 ? "$inkpuck0" : "$inkpuck1", puck, front);
                    for (int i = 0; i < 2; i++)
                        view.Put(910 + i, "die" + (i == 0 ? craps.A : craps.B), front * DiceAt(craps, i), front * DiceTurn(craps.Round, i));
                    if (craps.Phase == 2)
                        view.Label(front * new Vector3(0f, 0.12f, 0.17f), (craps.A + craps.B).ToString(), 0.4f, Color.white);
                    break;
                case SicBoRules sicBo:
                    for (int i = 0; i < 3; i++)
                        view.Put(910 + i, "die" + sicBo.Dice[i], front * DiceAt(sicBo, i), front * DiceTurn(sicBo.Round, i));
                    view.Put(913, "$cup", front * cupSide, front);
                    if (sicBo.Phase == 2)
                        view.Label(front * (CasinoArt.Tray + Vector3.up * 0.13f), sicBo.Dice.Sum().ToString(), 0.4f, Color.white);
                    break;
                case BaccaratRules baccarat:
                    DrawBaccarat(baccarat, front);
                    break;
                case ThreeCardRules three:
                    DrawThree(three, front);
                    break;
                case WarRules war:
                    DrawWar(war, front);
                    break;
                case BigSixRules six:
                    Quaternion lean = front * CasinoArt.Lean, stopped = lean * Quaternion.Euler(0f, 0f, SixTurn(six.Result));
                    view.Put(914, "$stand", Vector3.zero, front);
                    view.Put(915, "$bigwheel", front * CasinoArt.BigWheel, stopped);
                    view.Put(916, "$inkbigwheel", front * CasinoArt.BigWheel, stopped);
                    view.Put(917, "$flap", front * (CasinoArt.BigWheel + CasinoArt.Lean * new Vector3(0f, 0.244f, 0f)), lean);
                    break;
            }

            if (Seat < 0)
                return null;
            if (me < 0)
                return text + ". You're in from the next round";
            if (game.Phase == 1 && game.Waiting(me))
            {
                bool war = game is WarRules;
                int price = game.Bets[me][0];
                if (game.Chips[me] >= price)
                    Button(0, war ? $"War {price}" : $"Play {price}", () => Act(CasinoRules.Raise), true);
                Button(1, war ? "Give Up" : "Fold", () => Act(CasinoRules.Fold));
                return war ? "A tie. Bet the same again and go to war, or give up half of your bet" : "Play to go against the dealer, or fold and lose your ante";
            }
            if (game.Phase != 0)
                return null;
            if (game.Ready[me])
                return "Waiting for the others";

            int mine = game.Total(me);
            bool wait = Enumerable.Range(0, game.Seats).Any(seat => seat != me && game.Waiting(seat));
            string go = game is CrapsRules ? "Roll" : game is SicBoRules ? "Shake" : game is RouletteRules || game is BigSixRules ? "Spin" : "Deal";
            Button(0, mine == 0 ? "Sit Out" : wait ? "Ready" : go, () => { about = -1; Act(CasinoRules.GetReady); }, mine > 0);
            if (mine == 0 && game.Again[me] > 0 && game.Again[me] <= game.Chips[me])
                Button(1, "Same Bets", () => Act(CasinoRules.SameBets));
            taking &= mine > 0;
            if (mine > 0)
            {
                Button(2, "Take Back", () => { taking = !taking; dirty = true; }, taking);
                Button(3, "Clear", () => { taking = false; Act(CasinoRules.ClearBets); });
            }
            for (int i = 0; i < 4; i++)
            {
                int which = i;
                Button(4 + i, game.Coins[i].ToString(), () => { coin = which; taking = false; dirty = true; }, !taking && coin == i);
            }
            if (taking)
                return "Touch your chips to take them back";
            if (about >= 0)
                return game.Describe(about) + (game.Fit(me, about, 1) == 0 ? ". Closed for you now" : "");
            return text + (apart ? ". Touch a circle in front of you" : ". Touch the table to bet");
        }

        private void Bet(CasinoRules game, int index)
        {
            CasinoSpot[] spots = CasinoArt.Spots(game);
            if (Seat < 0 || index < 0 || index >= spots.Length)
                return;
            int spot = spots[index].bet;
            // The line itself is closed after the first roll, chips go behind it then
            if (game is CrapsRules craps && craps.Point > 0 && spot <= CrapsRules.DontPass)
                spot += CrapsRules.PassOdds;
            about = spot;
            dirty = true;
            int amount = taking ? game.Bets[Seat][spot] : game.Fit(Seat, spot, game.Coins[coin]);
            if (amount == 0)
                return;
            ToyWorld.Play("click", root.transform.position, 0.4f, 1.2f, SharedSounds.Tables);
            if (taking)
                Act(CasinoRules.TakeBet, spot);
            else
                Act(CasinoRules.PlaceBet, spot, amount);
        }

        #region Cards

        private void Row(int id, List<int> cards, Vector3 at, Quaternion side, float step, Vector3 from)
        {
            for (int i = 0; i < cards.Count; i++)
                view.Put(id + i, TableArt.Card(cards[i]), side * (at + new Vector3((i - (cards.Count - 1) * 0.5f) * step, i * 0.001f, 0f)), side, from: from);
        }

        private void DrawBaccarat(BaccaratRules game, Quaternion front)
        {
            Vector3 shoe = front * new Vector3(0f, Felt, 0.27f);
            Pile(3500, 52, false, shoe);
            for (int side = 0; side < 2; side++)
            {
                List<int> cards = side == 0 ? game.Player : game.Banker;
                Vector3 middle = new Vector3(side == 0 ? -0.17f : 0.17f, CasinoArt.Cloth + 0.001f, 0.055f);
                for (int i = 0; i < cards.Count; i++)
                    view.Put(3400 + side * 10 + i, TableArt.Card(cards[i]), front * (middle + new Vector3(i < 2 ? -0.09f + i * 0.076f : 0.082f, 0f, 0f)), front * Quaternion.Euler(0f, i < 2 ? 0f : 90f, 0f), from: shoe);
                if (cards.Count > 0)
                    view.Label(front * (middle + new Vector3(0f, 0.1f, 0.04f)), $"{BaccaratRules.Points(cards)}", 0.34f, Color.white);
            }
        }

        private void DrawThree(ThreeCardRules game, Quaternion front)
        {
            Vector3 deck = front * new Vector3(0.185f, Felt, 0.02f);
            Pile(3500, 40, false, deck);
            Row(3400, game.Dealer, new Vector3(0f, 0.001f, 0.02f), front, 0.077f, deck);
            if (game.Phase == 2)
            {
                int value = ThreeCardRules.Value(game.Dealer);
                view.Label(front * new Vector3(0f, 0.045f, 0.08f), $"Dealer: {ThreeCardRules.HandNames[value >> 12]}" + (ThreeCardRules.Opens(value) ? "" : ", too low to play"), 0.22f, Color.white);
            }
            for (int seat = 0; seat < game.Seats; seat++)
                if (game.Choice[seat] == 2 || game.Hand[seat].Count == 0)
                    continue;
                else if (seat == Seat && game.Phase == 1)
                    Fan(seat, game.Hand[seat], 0f, deck);
                else
                    Row(HandId(seat, 0), game.Hand[seat], new Vector3(0f, 0.001f, -0.4f), SeatTurn(seat), game.Phase == 2 ? 0.074f : 0.04f, deck);
        }

        private void DrawWar(WarRules game, Quaternion front)
        {
            Vector3 deck = front * new Vector3(0.17f, Felt, 0.03f);
            Pile(3500, 52, false, deck);
            Row(3400, game.Dealer, new Vector3(0f, 0.001f, 0.02f), front, 0.077f, deck);
            if (game.Dealer.Count > 0)
                view.Label(front * new Vector3(0f, 0.045f, 0.08f), "Dealer", 0.22f, Color.white);
            for (int seat = 0; seat < game.Seats; seat++)
                Row(HandId(seat, 0), game.Hand[seat], new Vector3(0f, 0.001f, -0.4f), SeatTurn(seat), 0.077f, deck);
        }

        #endregion

        #region Wheels and dice

        private static readonly Vector3 cupSide = new Vector3(0.26f, 0f, 0.2f);

        // The pocket that won stops on the side of the player
        private static float WheelTurn(int result) => 180f - Mathf.Max(0, Array.IndexOf(RouletteRules.Wheel, result)) * CasinoArt.Step;
        private static float SixTurn(int result) => Mathf.Max(0, result) * CasinoArt.Slice;

        private static Vector3 BallAt(float angle, float radius)
        {
            float height = radius > 0.205f ? Mathf.Lerp(0.024f, 0.033f, (radius - 0.205f) / 0.021f) : radius > 0.182f ? Mathf.Lerp(0.016f, 0.024f, (radius - 0.182f) / 0.023f) : radius > 0.148f ? 0.0145f : 0.006f;
            return Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius + Vector3.up * (height + CasinoArt.Ball);
        }

        private static float Chance(int round, int which) => Mathf.Repeat((round + 1) * 0.618f * (which + 1.37f), 1f) - 0.5f;
        private static Vector3 DiceAt(CasinoRules game, int which) => game is SicBoRules
            ? CasinoArt.Tray + Quaternion.Euler(0f, which * 120f + Chance(game.Round, 5) * 90f, 0f) * new Vector3(0f, 0.0026f, 0.034f)
            : new Vector3((which - 0.5f) * 0.12f + Chance(game.Round, which) * 0.05f, Felt, 0.17f + Chance(game.Round, which + 2) * 0.12f);
        private static Quaternion DiceTurn(int round, int which) => Quaternion.Euler(0f, Chance(round, which + 7) * 170f, 0f);

        /// <summary>Moves the wheel, the ball or the dice. It only depends on how much time is left, so everybody sees the same.</summary>
        private void Cast()
        {
            if (!casting)
                return;
            float left = Mathf.Max(0f, castUntil - Time.unscaledTime);
            casting = left > 0f;
            Quaternion front = SeatTurn(panelSeat);
            switch (shown)
            {
                case RouletteRules game:
                    SpinRoulette(game, front, left);
                    break;
                case CrapsRules game:
                    ThrowDice(game, front, left);
                    break;
                case SicBoRules game:
                    ShakeDice(game, front, left);
                    break;
                case BigSixRules game:
                    SpinSix(game, front, left);
                    break;
                default:
                    casting = false;
                    break;
            }
        }

        private void Move(int id, Vector3 at, Quaternion turn)
        {
            TableView.Thing thing = view.Find(id);
            if (thing == null)
                return;
            thing.transform.localPosition = at;
            thing.transform.localRotation = turn;
        }

        private void Tick(int count, string sound, float loud)
        {
            if (count != tick && casting)
                ToyWorld.Play(sound, root.transform.position, loud, 1.3f, SharedSounds.Tables);
            tick = count;
        }

        private void SpinRoulette(RouletteRules game, Quaternion front, float left)
        {
            float end = WheelTurn(game.Result), part = left / RouletteRules.Seconds, turn = end - (720f + Mathf.Repeat(end - WheelTurn(game.Before), 360f)) * part * part;
            Move(903, front * CasinoArt.Wheel, front * Quaternion.Euler(0f, turn, 0f));
            Move(904, front * CasinoArt.Wheel, front * Quaternion.Euler(0f, turn, 0f));

            // The ball runs the other way, drops off the track and hops into its pocket a moment before the wheel stops
            float free = Mathf.Max(0f, left - 1.5f), angle = turn + 180f - end + 22f * free * free;
            float radius = free > 2.6f ? CasinoArt.Track : free > 1.2f ? Mathf.Lerp(0.168f, CasinoArt.Track, (free - 1.2f) / 1.4f) : Mathf.Lerp(CasinoArt.Pocket, 0.168f, free / 1.2f);
            Vector3 ball = BallAt(angle, radius) + Vector3.up * (free < 2f ? Mathf.Abs(Mathf.Sin(free * 7f)) * 0.009f * free : 0f);
            float start = Mathf.Clamp01((RouletteRules.Seconds - left) / 0.6f);
            if (start < 1f)
                ball = Vector3.Lerp(BallAt(180f, CasinoArt.Pocket), ball, start) + Vector3.up * (Mathf.Sin(start * Mathf.PI) * 0.06f);
            Move(905, front * (CasinoArt.Wheel + ball), front);
            Tick(free < 2f ? Mathf.FloorToInt(free * 7f / Mathf.PI) : -1, "click", 0.2f);
        }

        private void SpinSix(BigSixRules game, Quaternion front, float left)
        {
            float end = SixTurn(game.Result), part = left / BigSixRules.Seconds, turns = 1440f + Mathf.Repeat(SixTurn(game.Before) - end, 360f), turn = end + turns * part * part;
            Quaternion lean = front * CasinoArt.Lean;
            Move(915, front * CasinoArt.BigWheel, lean * Quaternion.Euler(0f, 0f, turn));
            Move(916, front * CasinoArt.BigWheel, lean * Quaternion.Euler(0f, 0f, turn));
            // The flap bends with every pin that passes under it
            float pins = turn / CasinoArt.Slice + 0.5f, bend = (1f - Mathf.Repeat(pins, 1f)) * 24f * Mathf.Clamp01(2f * turns * part / BigSixRules.Seconds / 15f);
            Move(917, front * (CasinoArt.BigWheel + CasinoArt.Lean * new Vector3(0f, 0.244f, 0f)), lean * Quaternion.Euler(0f, 0f, bend));
            Tick(Mathf.FloorToInt(pins), "click", 0.12f);
        }

        // Dice turn around their middle, but their own zero is at the bottom
        private void Tumble(int id, Vector3 at, Quaternion turn, float hop)
        {
            const float half = 0.0175f;
            float reach = half * (Mathf.Abs((turn * Vector3.right).y) + Mathf.Abs((turn * Vector3.up).y) + Mathf.Abs((turn * Vector3.forward).y));
            Move(id, at + Vector3.up * (reach + hop) - turn * Vector3.up * half, turn);
        }

        private void ThrowDice(CrapsRules game, Quaternion front, float left)
        {
            float fly = Mathf.Max(0f, left - 0.8f) / (CrapsRules.Seconds - 0.8f), hop = Mathf.Abs(Mathf.Sin(fly * Mathf.PI * 2.5f)) * 0.15f * fly;
            Quaternion shooter = SeatTurn(Mathf.Max(0, game.Shooter));
            for (int i = 0; i < 2; i++)
            {
                Vector3 land = front * DiceAt(game, i), hand = shooter * new Vector3((i - 0.5f) * 0.05f, Felt, -0.44f), way = land - hand;
                Vector3 axis = Vector3.Cross(Vector3.up, way).normalized;
                Quaternion turn = Quaternion.AngleAxis(-fly * fly * (840f + i * 170f), axis) * Quaternion.AngleAxis(fly * fly * (260f - i * 480f), Vector3.up) * front * DiceTurn(game.Round, i);
                Tumble(910 + i, Vector3.Lerp(land, hand, fly * fly), turn, hop);
            }
            Tick(Mathf.FloorToInt(fly * 2.5f), "bounce", 0.3f);
        }

        private void ShakeDice(SicBoRules game, Quaternion front, float left)
        {
            const float lift = 1.3f, cover = 0.6f;
            float age = SicBoRules.Seconds - left;
            Vector3 over = CasinoArt.Tray + Vector3.up * 0.003f, at = over;
            if (age < cover)
                at = Vector3.Lerp(cupSide, over, age / cover) + Vector3.up * (Mathf.Sin(age / cover * Mathf.PI) * 0.09f);
            else if (left < lift)
                at = left > lift * 0.5f ? over + Vector3.up * ((lift - left) / lift * 0.26f) : Vector3.Lerp(cupSide, over + Vector3.up * 0.13f, left / lift * 2f);
            else
            {
                float strength = Mathf.Min(1f, (left - lift) * 4f);
                at += new Vector3(Mathf.Sin(left * 31f) * 0.012f, Mathf.Abs(Mathf.Sin(left * 23f)) * 0.006f, Mathf.Cos(left * 27f) * 0.009f) * strength;
                Tick(Mathf.FloorToInt(left * 7f), "bounce", 0.2f);
            }
            Move(913, front * at, front * Quaternion.Euler(0f, left * 40f * Mathf.Min(1f, left), 0f));
            // The new dice are only there once the cup covers them
            for (int i = 0; i < 3; i++)
                if (view.Find(910 + i) is TableView.Thing die)
                    die.transform.localScale = age < cover ? Vector3.zero : Vector3.one;
        }

        #endregion
    }
}
