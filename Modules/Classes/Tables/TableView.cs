/*
 * ii's Stupid Menu  Modules/Classes/Tables/TableView.cs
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
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Tables
{
    /// <summary>The meshes for everything that can lie on a table, by name.</summary>
    public static class TableArt
    {
        public const float CardWide = 0.07f, CardLong = 0.098f, Cell = 0.075f, Sea = 0.042f, Town = 0.74f, Lot = Town / 12.2f;
        public const float FrameBottom = 0.03f, FrameCell = 0.056f;

        private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        private static readonly Color32 ivory = ToyKit.Rgb(236, 222, 190), ebony = ToyKit.Rgb(62, 52, 52), red = ToyKit.Rgb(200, 48, 44), dark = ToyKit.Rgb(44, 44, 50), wood = ToyKit.Rgb(122, 76, 44), gold = ToyKit.Rgb(238, 190, 62), yellow = ToyKit.Rgb(244, 204, 48), white = ToyKit.Rgb(244, 244, 240);
        public static readonly Color32[] SeatColors = { ToyKit.Rgb(224, 62, 56), ToyKit.Rgb(58, 128, 232), ToyKit.Rgb(68, 184, 92), ToyKit.Rgb(244, 190, 46), ToyKit.Rgb(170, 88, 214), ToyKit.Rgb(246, 132, 50) };
        public static readonly Color32[] UnoColors = { ToyKit.Rgb(214, 48, 49), ToyKit.Rgb(240, 178, 20), ToyKit.Rgb(56, 158, 74), ToyKit.Rgb(36, 104, 196) };

        public static bool IsCard(string look) => look[0] == '#' || look[0] == '%';

        /// <summary># is the card deck and % the Uno deck. A hidden card is all back.</summary>
        public static string Card(int card, bool uno = false) => (uno ? "%" : "#") + (card == TablePack.Hidden ? 54 : card);

        public static Mesh MeshOf(string look)
        {
            if (!meshes.TryGetValue(look, out Mesh mesh) || mesh == null)
                meshes[look] = mesh = look[0] == '$' ? CasinoArt.MeshOf(look) : IsCard(look) ? CardMesh(int.Parse(look.Substring(1))) : look == "town" ? TownMesh() : Shape(look).Build();
            return mesh;
        }

        public static Material MaterialOf(string look)
        {
            if (look[0] == '$')
                return CasinoArt.MaterialOf(look);
            string sheet = look[0] == '#' ? "cards2" : look[0] == '%' ? "uno2" : look == "town" ? "monopoly2" : null;
            if (sheet != null)
            {
                if (!materials.TryGetValue(sheet, out Material printed) || printed == null)
                {
                    Texture2D texture = ToyPlayer.TableTexture(sheet);
                    texture.filterMode = FilterMode.Trilinear;
                    texture.anisoLevel = 8;
                    texture.wrapMode = TextureWrapMode.Clamp;
                    materials[sheet] = printed = new Material(ToyPlayer.UnlitShader) { color = Color.white, mainTexture = texture };
                }
                return printed;
            }
            if (!look.StartsWith("glow"))
                return ToyKit.Solid;
            if (!materials.TryGetValue(look, out Material glow) || glow == null)
            {
                materials[look] = glow = ToyKit.Blended(null, false);
                glow.color = look == "glowmove" || look == "glowring" ? new Color(0.25f, 0.95f, 0.45f, 0.55f) : look == "glowlast" || look == "glowlot" ? new Color(1f, 0.85f, 0.2f, 0.4f) : look == "glowcheck" ? new Color(1f, 0.15f, 0.1f, 0.65f) : new Color(1f, 1f, 1f, 0.4f);
            }
            return glow;
        }

        public static void Free()
        {
            foreach (Mesh mesh in meshes.Values)
                if (mesh != null)
                    Object.Destroy(mesh);
            foreach (Material material in materials.Values)
                if (material != null)
                    Object.Destroy(material);
            meshes.Clear();
            materials.Clear();
            DigitalArt.Free();
            CasinoArt.Free();
        }

        private static Mesh CardMesh(int face)
        {
            const float corner = 0.0055f, half = 0.0003f;
            const int steps = 4;
            List<Vector2> outline = new List<Vector2>();
            for (int side = 0; side < 4; side++)
            {
                Vector2 middle = new Vector2((side == 0 || side == 3 ? 1f : -1f) * (CardWide * 0.5f - corner), (side < 2 ? 1f : -1f) * (CardLong * 0.5f - corner));
                for (int i = 0; i <= steps; i++)
                {
                    float angle = (side + i / (float)steps) * Mathf.PI * 0.5f;
                    outline.Add(middle + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * corner);
                }
            }

            List<Vector3> points = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> triangles = new List<int>();
            void Side(int picture, float height)
            {
                int start = points.Count;
                foreach (Vector2 point in outline)
                {
                    points.Add(new Vector3(point.x, height, point.y));
                    float u = point.x / CardWide * (height > 0f ? 1f : -1f) + 0.5f, v = point.y / CardLong + 0.5f;
                    uvs.Add(new Vector2((picture % 10 + u) * 204f / 2048f, 1f - (picture / 10 + 1f - v) * 286f / 2048f));
                }
                for (int i = 1; i < outline.Count - 1; i++)
                    triangles.AddRange(height > 0f ? new[] { start, start + i + 1, start + i } : new[] { start, start + i, start + i + 1 });
            }
            Side(face, half);
            Side(54, -half);
            Mesh mesh = new Mesh { name = "iiMenu_Card" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh TownMesh()
        {
            const float half = Town * 0.5f;
            Mesh mesh = new Mesh { name = "iiMenu_Town" };
            mesh.SetVertices(new[] { new Vector3(-half, 0f, -half), new Vector3(-half, 0f, half), new Vector3(half, 0f, half), new Vector3(half, 0f, -half) });
            mesh.SetUVs(0, new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static ToyMesh Lathe(ToyMesh mesh, Color32 color, params float[] profile)
        {
            for (int i = 0; i + 3 < profile.Length; i += 2)
                mesh.Tube(Vector3.up * profile[i + 1], Vector3.up * profile[i + 3], profile[i], profile[i + 2], color, 18, caps: i + 5 >= profile.Length);
            return mesh;
        }

        private static ToyMesh Flat(ToyMesh mesh, float x, float z, float wide, float far, float height, Color32 color) =>
            mesh.Quad(new Vector3(x - wide, height, z - far), new Vector3(x - wide, height, z + far), new Vector3(x + wide, height, z + far), new Vector3(x + wide, height, z - far), color);

        private static ToyMesh Shape(string look)
        {
            ToyMesh mesh = new ToyMesh();
            int number = char.IsDigit(look[look.Length - 1]) ? int.Parse(new string(look.SkipWhile(letter => !char.IsDigit(letter)).ToArray())) : 0;
            switch (look.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9'))
            {
                case "table":
                    mesh.Tube(Vector3.down * 0.03f, Vector3.down * 0.004f, 0.545f, 0.565f, wood, 48);
                    mesh.Tube(Vector3.down * 0.004f, Vector3.up * 0.004f, 0.565f, 0.56f, wood, 48, caps: false);
                    for (int i = 0; i < 48; i++)
                    {
                        Vector3 a = Quaternion.Euler(0f, i * 7.5f, 0f) * Vector3.forward, b = Quaternion.Euler(0f, i * 7.5f + 7.5f, 0f) * Vector3.forward;
                        mesh.Quad(a * 0.56f + Vector3.up * 0.004f, b * 0.56f + Vector3.up * 0.004f, b * 0.535f + Vector3.up * 0.004f, a * 0.535f + Vector3.up * 0.004f, wood);
                        mesh.Quad(a * 0.535f + Vector3.up * 0.004f, b * 0.535f + Vector3.up * 0.004f, b * 0.53f - Vector3.up * 0.001f, a * 0.53f - Vector3.up * 0.001f, ToyKit.Rgb(92, 56, 32));
                        mesh.Tri(Vector3.down * 0.001f, a * 0.53f + Vector3.down * 0.001f, b * 0.53f + Vector3.down * 0.001f, ToyKit.Rgb(32, 104, 72));
                    }
                    return mesh;
                case "squares":
                    bool chess = number == 0;
                    Flat(mesh, 0f, 0f, Cell * 4.25f, Cell * 4.25f, 0.002f, chess ? ToyKit.Rgb(84, 50, 30) : ToyKit.Rgb(30, 30, 34));
                    for (int i = 0; i < 64; i++)
                        Flat(mesh, (i % 8 - 3.5f) * Cell, (i / 8 - 3.5f) * Cell, Cell * 0.5f, Cell * 0.5f, 0.0032f, (i % 8 + i / 8) % 2 == 0 ? chess ? ToyKit.Rgb(150, 98, 62) : ToyKit.Rgb(104, 112, 122) : chess ? ToyKit.Rgb(238, 214, 176) : ToyKit.Rgb(232, 218, 188));
                    return mesh;
                case "lawn":
                    Flat(mesh, 0f, 0f, Cell * 4.2f, Cell * 4.2f, 0.002f, ToyKit.Rgb(18, 58, 36));
                    for (int i = 0; i < 64; i++)
                        Flat(mesh, (i % 8 - 3.5f) * Cell, (i / 8 - 3.5f) * Cell, Cell * 0.48f, Cell * 0.48f, 0.0032f, ToyKit.Rgb(40, 132, 78));
                    return mesh;
                case "sea":
                    Flat(mesh, 0f, 0f, Sea * 5.25f, Sea * 5.25f, 0.001f, ToyKit.Rgb(200, 226, 240));
                    mesh.Box(Vector3.down * 0.004f, new Vector3(Sea * 10.5f, 0.009f, Sea * 10.5f), number == 0 ? ToyKit.Rgb(26, 70, 112) : ToyKit.Rgb(70, 38, 44));
                    for (int i = 0; i < 100; i++)
                        Flat(mesh, (i % 10 - 4.5f) * Sea, (i / 10 - 4.5f) * Sea, Sea * 0.475f, Sea * 0.475f, 0.0018f, number == 0 ? ToyKit.Rgb(44, 118, 184) : ToyKit.Rgb(36, 74, 110));
                    foreach (float side in new[] { -Sea * 3f, Sea * 3f })
                        if (number == 0)
                            mesh.Box(new Vector3(side, -0.005f, Sea * 5.8f), new Vector3(Sea, 0.006f, Sea * 1.2f), dark);
                        else
                            mesh.Tube(new Vector3(side, -0.008f, Sea * 1.5f), new Vector3(side, -0.234f, -0.126f), 0.005f, 0.005f, dark, 8);
                    return mesh;
                case "ship":
                    float length = (number / 10 + 1) * Sea, wide = Sea * 0.36f;
                    Color32 hull = number % 10 == 0 ? ToyKit.Rgb(128, 136, 146) : ToyKit.Rgb(128, 60, 52), deck = number % 10 == 0 ? ToyKit.Rgb(168, 176, 184) : ToyKit.Rgb(160, 84, 70);
                    float end = length * 0.5f - Sea * 0.1f, nose = end - Sea * 0.5f;
                    mesh.Box(new Vector3(-Sea * 0.25f, 0.007f, 0f), new Vector3(nose + end, 0.012f, wide * 2f), hull);
                    mesh.Quad(new Vector3(nose, 0.013f, -wide), new Vector3(nose, 0.013f, wide), new Vector3(end, 0.013f, 0f), new Vector3(end, 0.013f, 0f), deck);
                    mesh.Quad(new Vector3(nose, 0.001f, wide), new Vector3(nose, 0.013f, wide), new Vector3(end, 0.013f, 0f), new Vector3(end, 0.001f, 0f), hull);
                    mesh.Quad(new Vector3(end, 0.001f, 0f), new Vector3(end, 0.013f, 0f), new Vector3(nose, 0.013f, -wide), new Vector3(nose, 0.001f, -wide), hull);
                    // Between two spaces, so the pegs have room
                    float cabin = number / 10 % 2 == 0 ? -Sea * 0.5f : 0f;
                    mesh.Box(new Vector3(cabin, 0.018f, 0f), new Vector3(Sea * 0.5f, 0.012f, wide * 1.1f), deck);
                    mesh.Tube(new Vector3(cabin, 0.022f, 0f), new Vector3(cabin, 0.034f, 0f), 0.004f, 0.003f, dark, 6);
                    for (int i = 0; i <= number / 10; i += Math.Max(1, number / 10))
                        mesh.Tube(new Vector3(-length * 0.5f + (i + 0.5f) * Sea - 0.006f, 0.017f, 0f), new Vector3(-length * 0.5f + (i + 0.5f) * Sea + 0.006f, 0.019f, 0f), 0.0025f, 0.002f, dark, 6);
                    return mesh;
                case "peg":
                    return Lathe(mesh, number == 0 ? white : ToyKit.Rgb(236, 50, 40), 0.008f, 0.001f, 0.0085f, 0.012f, 0.005f, 0.017f, 0.0005f, 0.018f);
                case "chess":
                    int kind = (number - 1) % 6 + 1;
                    Color32 color = number <= 6 ? ivory : ebony;
                    float top = kind == 1 ? 0.028f : kind == 2 ? 0.024f : kind == 3 ? 0.05f : kind == 4 ? 0.04f : kind == 5 ? 0.064f : 0.07f, foot = kind == 1 ? 0.018f : 0.0225f;
                    Lathe(mesh, color, foot, 0f, foot, 0.005f, foot * 0.8f, 0.008f, foot * 0.85f, 0.011f, foot * 0.5f, 0.018f, foot * 0.4f, top, foot * 0.7f, top + 0.002f, foot * 0.62f, top + 0.005f, foot * 0.35f, top + 0.006f);
                    if (kind == 1)
                        mesh.Ball(Vector3.up * 0.041f, Vector3.one * 0.0115f, color, 8, 14);
                    if (kind == 2)
                    {
                        Vector2[] head = { new Vector2(-0.014f, 0.028f), new Vector2(-0.016f, 0.045f), new Vector2(-0.011f, 0.062f), new Vector2(-0.003f, 0.071f), new Vector2(0.0f, 0.078f), new Vector2(0.005f, 0.07f), new Vector2(0.02f, 0.057f), new Vector2(0.023f, 0.049f), new Vector2(0.016f, 0.045f), new Vector2(0.006f, 0.049f), new Vector2(0.013f, 0.036f), new Vector2(0.012f, 0.028f) };
                        Vector2 middle = new Vector2(-0.002f, 0.05f);
                        for (int i = 0; i < head.Length; i++)
                        {
                            Vector2 a = head[i], b = head[(i + 1) % head.Length];
                            foreach (float side in new[] { -1f, 1f })
                            {
                                Vector3 A = new Vector3(side * 0.0055f, a.y, a.x), B = new Vector3(side * 0.0055f, b.y, b.x), M = new Vector3(side * 0.0095f, middle.y, middle.x);
                                if (side > 0f)
                                    mesh.Tri(M, A, B, color);
                                else
                                    mesh.Tri(M, B, A, color);
                            }
                            mesh.Quad(new Vector3(-0.0055f, a.y, a.x), new Vector3(-0.0055f, b.y, b.x), new Vector3(0.0055f, b.y, b.x), new Vector3(0.0055f, a.y, a.x), color);
                        }
                        foreach (float side in new[] { -1f, 1f })
                            mesh.Ball(new Vector3(side * 0.0068f, 0.061f, 0.007f), Vector3.one * 0.0018f, number <= 6 ? ebony : ivory, 4, 6);
                    }
                    if (kind == 3)
                        Lathe(mesh, color, 0.006f, 0.055f, 0.0115f, 0.061f, 0.0105f, 0.068f, 0.005f, 0.077f, 0.0015f, 0.0795f).Ball(Vector3.up * 0.081f, Vector3.one * 0.003f, color, 5, 8).Box(new Vector3(0.00455f, 0.071f, 0f), new Vector3(0.0091f, 0.0016f, 0.007f), number <= 6 ? ebony : ivory);
                    if (kind == 4)
                    {
                        Lathe(mesh, color, 0.012f, 0.045f, 0.0155f, 0.052f, 0.0155f, 0.058f, 0.0005f, 0.0585f);
                        for (int i = 0; i < 6; i++)
                            mesh.At(Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 0.0125f + Vector3.up * 0.0605f, new Vector3(0f, i * 60f, 0f)).Box(Vector3.zero, new Vector3(0.009f, 0.007f, 0.006f), color);
                    }
                    if (kind == 5)
                    {
                        Lathe(mesh, color, 0.007f, 0.069f, 0.0145f, 0.084f, 0.009f, 0.085f, 0.0005f, 0.091f).Ball(Vector3.up * 0.093f, Vector3.one * 0.0035f, color, 5, 8);
                        for (int i = 0; i < 8; i++)
                            mesh.Ball(Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 0.0128f + Vector3.up * 0.0855f, Vector3.one * 0.003f, color, 4, 6);
                    }
                    if (kind == 6)
                        Lathe(mesh, color, 0.008f, 0.075f, 0.0145f, 0.091f, 0.011f, 0.094f, 0.0005f, 0.098f).Box(Vector3.up * 0.105f, new Vector3(0.0038f, 0.016f, 0.0038f), color).Box(Vector3.up * 0.1065f, new Vector3(0.0115f, 0.0038f, 0.0036f), color);
                    return mesh;
                case "man":
                    Color32 paint = number < 3 ? red : dark;
                    for (int layer = 0; layer < (number % 2 == 0 ? 2 : 1); layer++)
                        Lathe(mesh.At(Vector3.up * layer * 0.0125f), paint, 0.027f, 0f, 0.0285f, 0.003f, 0.0285f, 0.009f, 0.026f, 0.012f, 0.021f, 0.0121f, 0.02f, 0.0095f, 0.013f, 0.0096f, 0.012f, 0.0118f);
                    if (number % 2 == 0)
                        for (int i = 0; i < 5; i++)
                            mesh.At(Quaternion.Euler(0f, i * 72f, 0f) * Vector3.forward * 0.0125f + Vector3.up * 0.0235f, new Vector3(0f, i * 72f, 0f)).Tri(new Vector3(-0.007f, 0f, 0f), new Vector3(0f, 0.014f, 0f), new Vector3(0.007f, 0f, 0f), gold);
                    return mesh;
                case "stone":
                    Lathe(mesh, dark, 0.0285f, 0f, 0.0285f, 0.0015f, 0.026f, 0.004f, 0.022f, 0.0048f);
                    // Shading is for lying the way it is built, so the side that starts face down gets its own
                    mesh.Tube(Vector3.zero, Vector3.down * 0.0015f, 0.0285f, 0.0285f, ToyKit.Rgb(176, 176, 174), 18, true, false);
                    mesh.Tube(Vector3.down * 0.0015f, Vector3.down * 0.004f, 0.0285f, 0.026f, ToyKit.Rgb(206, 206, 203), 18, true, false);
                    return mesh.Tube(Vector3.down * 0.004f, Vector3.down * 0.0048f, 0.026f, 0.022f, white, 18, true);
                case "disc":
                    mesh.At(Vector3.zero, new Vector3(-90f, 0f, 0f));
                    foreach (float way in new[] { -1f, 1f })
                        Lathe(mesh, number == 1 ? red : yellow, 0.0248f, 0f, 0.0248f, way * 0.004f, 0.0216f, way * 0.006f, 0.0168f, way * 0.0061f, 0.0152f, way * 0.0045f, 0.0005f, way * 0.0046f);
                    return mesh;
                case "frame":
                    Color32 blue = ToyKit.Rgb(38, 86, 196);
                    const float hole = 0.0228f, thick = 0.009f, square = FrameCell * 0.5f;
                    for (int i = 0; i < 42; i++)
                    {
                        Vector3 center = new Vector3((i % 7 - 3f) * FrameCell, FrameBottom + (i / 7 + 0.5f) * FrameCell, 0f);
                        for (int step = 0; step < 16; step++)
                        {
                            Vector3 Edge(int at, bool outer)
                            {
                                float angle = at * Mathf.PI / 8f, x = Mathf.Cos(angle), y = Mathf.Sin(angle);
                                return new Vector3(x, y) * (outer ? square / Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) : hole);
                            }
                            Vector3 a = center + Edge(step, false), b = center + Edge(step + 1, false), c = center + Edge(step + 1, true), d = center + Edge(step, true), deep = Vector3.forward * thick;
                            mesh.Quad(a - deep, b - deep, c - deep, d - deep, blue);
                            mesh.Quad(a + deep, d + deep, c + deep, b + deep, blue);
                            mesh.Quad(a - deep, a + deep, b + deep, b - deep, ToyKit.Rgb(24, 58, 140));
                        }
                    }
                    foreach (float side in new[] { -1f, 1f })
                    {
                        mesh.Box(new Vector3(side * FrameCell * 3.6f, FrameBottom * 0.5f + FrameCell * 3f, 0f), new Vector3(FrameCell * 0.2f, FrameCell * 6f + FrameBottom, 0.026f), blue);
                        mesh.Box(new Vector3(side * FrameCell * 3.6f, 0.008f, 0f), new Vector3(FrameCell * 0.3f, 0.016f, 0.16f), blue);
                    }
                    return mesh.Box(new Vector3(0f, FrameBottom * 0.5f + 0.004f, 0f), new Vector3(FrameCell * 7f, FrameBottom - 0.008f, 0.024f), blue);
                case "framering":
                    for (int i = 0; i < 32; i++)
                    {
                        Vector3 a = Quaternion.Euler(0f, 0f, i * 11.25f) * Vector3.up, b = Quaternion.Euler(0f, 0f, i * 11.25f + 11.25f) * Vector3.up;
                        foreach (float way in new[] { -0.0105f, 0.0105f })
                            mesh.Quad(a * 0.0275f + Vector3.forward * way, b * 0.0275f + Vector3.forward * way, b * 0.0228f + Vector3.forward * way, a * 0.0228f + Vector3.forward * way, white, true);
                    }
                    return mesh;
                case "die":
                    mesh.Box(Vector3.up * 0.0175f, Vector3.one * 0.035f, white);
                    // The other sides follow from the top: opposite sides of a die add up to 7
                    int next = number == 1 || number == 6 ? 2 : 1, other = number == 3 || number == 4 ? 5 : next == 2 ? 3 : number == 2 || number == 5 ? 3 : 2;
                    Vector3[] euler = { Vector3.zero, new Vector3(-90f, 0f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0f, 0f, -90f) };
                    int[] faces = { number, next, 7 - next, other, 7 - other };
                    for (int face = 0; face < 5; face++)
                    {
                        mesh.At(Vector3.up * 0.0175f, euler[face]);
                        for (int spot = 0; spot < 9; spot++)
                        {
                            int value = faces[face];
                            bool on = spot == 4 ? value % 2 == 1 : spot == 0 || spot == 8 ? value > 1 : spot == 2 || spot == 6 ? value > 3 : (spot == 3 || spot == 5) && value == 6;
                            if (!on)
                                continue;
                            Vector3 at = new Vector3((spot % 3 - 1) * 0.0095f, 0.0178f, (spot / 3 - 1) * 0.0095f);
                            mesh.Quad(at + new Vector3(-0.003f, 0f, 0f), at + new Vector3(0f, 0f, 0.003f), at + new Vector3(0.003f, 0f, 0f), at + new Vector3(0f, 0f, -0.003f), dark);
                        }
                    }
                    return mesh;
                case "token":
                    Color32 shade = SeatColors[number];
                    Lathe(mesh, shade, 0.012f, 0f, 0.012f, 0.004f, 0.0005f, 0.0041f);
                    switch (number)
                    {
                        case 0:
                            for (int i = 0; i < 6; i++)
                            {
                                Vector3 Bend(int at) => new Vector3(0f, 0.022f + 0.016f * Mathf.Cos((at - 3) * 0.45f + Mathf.PI), 0.018f * Mathf.Sin((at - 3) * 0.45f)) + Vector3.up * 0.006f;
                                float Thick(int at) => at == 0 || at == 6 ? 0.002f : 0.0062f;
                                mesh.Tube(Bend(i), Bend(i + 1), Thick(i), Thick(i + 1), yellow, 8);
                            }
                            return mesh;
                        case 1:
                            return mesh.Ball(Vector3.up * 0.022f, new Vector3(0.012f, 0.013f, 0.0115f), ToyKit.Rgb(112, 80, 60), 8, 12).Ball(new Vector3(0f, 0.018f, -0.0075f), new Vector3(0.008f, 0.0065f, 0.006f), ToyKit.Rgb(206, 170, 140), 6, 10)
                                .Ball(new Vector3(-0.004f, 0.026f, -0.0095f), Vector3.one * 0.0025f, white, 5, 8).Ball(new Vector3(0.004f, 0.026f, -0.0095f), Vector3.one * 0.0025f, white, 5, 8).Ball(new Vector3(-0.012f, 0.023f, 0f), Vector3.one * 0.004f, shade, 5, 8).Ball(new Vector3(0.012f, 0.023f, 0f), Vector3.one * 0.004f, shade, 5, 8);
                        case 2:
                            return Lathe(mesh, shade, 0.0145f, 0.005f, 0.0145f, 0.007f, 0.0095f, 0.0085f, 0.0085f, 0.026f, 0.0005f, 0.0265f).Tube(Vector3.up * 0.0085f, Vector3.up * 0.013f, 0.0098f, 0.0096f, gold, 18, caps: false);
                        case 3:
                            Lathe(mesh, gold, 0.011f, 0.005f, 0.0125f, 0.017f, 0.01f, 0.0171f, 0.009f, 0.008f);
                            for (int i = 0; i < 6; i++)
                                mesh.At(Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 0.0118f + Vector3.up * 0.016f, new Vector3(0f, i * 60f, 0f)).Tri(new Vector3(-0.0058f, 0f, 0f), new Vector3(0f, 0.012f, 0f), new Vector3(0.0058f, 0f, 0f), gold).Ball(Vector3.up * 0.0125f, Vector3.one * 0.0022f, red, 4, 6);
                            return mesh;
                        case 4:
                            return mesh.Tri(new Vector3(-0.012f, 0.02f, 0f), new Vector3(0f, 0.02f, -0.01f), new Vector3(0f, 0.034f, 0f), shade).Tri(new Vector3(0f, 0.02f, -0.01f), new Vector3(0.012f, 0.02f, 0f), new Vector3(0f, 0.034f, 0f), shade).Tri(new Vector3(0.012f, 0.02f, 0f), new Vector3(0f, 0.02f, 0.01f), new Vector3(0f, 0.034f, 0f), shade).Tri(new Vector3(0f, 0.02f, 0.01f), new Vector3(-0.012f, 0.02f, 0f), new Vector3(0f, 0.034f, 0f), shade)
                                .Tri(new Vector3(0f, 0.02f, -0.01f), new Vector3(-0.012f, 0.02f, 0f), new Vector3(0f, 0.004f, 0f), shade).Tri(new Vector3(0.012f, 0.02f, 0f), new Vector3(0f, 0.02f, -0.01f), new Vector3(0f, 0.004f, 0f), shade).Tri(new Vector3(0f, 0.02f, 0.01f), new Vector3(0.012f, 0.02f, 0f), new Vector3(0f, 0.004f, 0f), shade).Tri(new Vector3(-0.012f, 0.02f, 0f), new Vector3(0f, 0.02f, 0.01f), new Vector3(0f, 0.004f, 0f), shade);
                        default:
                            mesh.Box(new Vector3(0f, 0.012f, 0f), new Vector3(0.014f, 0.009f, 0.028f), shade).Box(new Vector3(0f, 0.02f, -0.002f), new Vector3(0.012f, 0.008f, 0.014f), white, 0.9f, 0.7f);
                            foreach (float x in new[] { -0.0075f, 0.0075f })
                                foreach (float z in new[] { -0.009f, 0.009f })
                                    mesh.Tube(new Vector3(x - 0.0015f, 0.008f, z), new Vector3(x + 0.0015f, 0.008f, z), 0.0045f, 0.0045f, dark, 12);
                            return mesh;
                    }
                case "flag":
                    return mesh.Box(Vector3.up * 0.003f, new Vector3(Lot * 0.8f, 0.006f, 0.011f), number == 9 ? ToyKit.Rgb(120, 120, 120) : SeatColors[number]);
                case "house":
                    float big = number == 5 ? 1.7f : 1f;
                    Color32 wall = number == 5 ? ToyKit.Rgb(208, 44, 44) : ToyKit.Rgb(44, 156, 72);
                    float w = 0.0052f * (number == 5 ? 2.2f : 1f), h = 0.008f * big, l = 0.0055f;
                    mesh.Box(Vector3.up * h * 0.5f, new Vector3(w * 2f, h, l * 2f), wall);
                    mesh.Quad(new Vector3(-w, h, -l), new Vector3(-w, h + 0.005f, 0f), new Vector3(w, h + 0.005f, 0f), new Vector3(w, h, -l), wall).Quad(new Vector3(w, h, l), new Vector3(w, h + 0.005f, 0f), new Vector3(-w, h + 0.005f, 0f), new Vector3(-w, h, l), wall);
                    return mesh.Tri(new Vector3(-w, h, l), new Vector3(-w, h + 0.005f, 0f), new Vector3(-w, h, -l), wall).Tri(new Vector3(w, h, -l), new Vector3(w, h + 0.005f, 0f), new Vector3(w, h, l), wall);
                case "chip":
                    Color32 chip = number == 0 ? ToyKit.Rgb(210, 46, 46) : number == 1 ? ToyKit.Rgb(40, 100, 200) : number == 2 ? ToyKit.Rgb(40, 150, 80) : number == 4 ? ToyKit.Rgb(230, 130, 40) : number == 5 ? ToyKit.Rgb(120, 60, 170) : number == 6 ? ToyKit.Rgb(225, 180, 50) : dark;
                    Lathe(mesh, chip, 0.0175f, 0f, 0.0175f, 0.0045f, 0.0135f, 0.0046f, 0.0005f, 0.0047f);
                    for (int i = 0; i < 6; i++)
                        mesh.At(Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 0.0162f + Vector3.up * 0.0024f, new Vector3(0f, i * 60f, 0f)).Box(Vector3.zero, new Vector3(0.006f, 0.005f, 0.0036f), white);
                    return mesh;
                case "button":
                    Lathe(mesh, white, 0.016f, 0f, 0.016f, 0.005f, 0.013f, 0.0055f, 0.0005f, 0.0056f).Box(new Vector3(-0.005f, 0.0058f, 0f), new Vector3(0.003f, 0.001f, 0.017f), dark);
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 a = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward, b = Quaternion.Euler(0f, i * 22.5f + 22.5f, 0f) * Vector3.forward, middle = new Vector3(-0.0035f, 0.0063f, 0f);
                        mesh.Quad(middle + a * 0.0085f, middle + b * 0.0085f, middle + b * 0.0055f, middle + a * 0.0055f, dark);
                    }
                    return mesh;
                case "plank":
                    Color32[] planks = { ToyKit.Rgb(226, 186, 128), ToyKit.Rgb(216, 174, 116), ToyKit.Rgb(234, 196, 140), ToyKit.Rgb(208, 166, 108), ToyKit.Rgb(222, 180, 120), ToyKit.Rgb(230, 190, 134) };
                    return mesh.Box(Vector3.zero, new Vector3(TowerRules.Wide - 0.0008f, TowerRules.High - 0.0007f, TowerRules.Long - 0.0006f), planks[number]);
                case "arrow":
                    return mesh.Tube(Vector3.back * 0.011f, Vector3.forward * 0.009f, 0.0007f, 0.0007f, wood, 4).Tube(Vector3.forward * 0.009f, Vector3.forward * 0.014f, 0.002f, 0.0001f, dark, 4).Box(Vector3.back * 0.009f, new Vector3(0.0045f, 0.0004f, 0.005f), white);
                case "rock":
                    return mesh.Ball(Vector3.zero, Vector3.one * 0.0075f, ToyKit.Rgb(120, 120, 124), 5, 8);
                case "army":
                    return ArmyArt.Soldier(mesh, number % 10, number / 10);
                case "field":
                    return ArmyArt.Field(mesh);
                case "cabinet":
                    return DigitalArt.Cabinet(mesh, number);
                case "push":
                    return DigitalArt.Push(mesh, number);
                case "color":
                    return Lathe(mesh, UnoColors[number], 0.076f, 0f, 0.074f, 0.0012f, 0.0005f, 0.0013f);
                case "way":
                    for (int i = 0; i < 6; i++)
                    {
                        Vector3 Bow(float angle, float radius) => Quaternion.Euler(0f, i * 60f + 30f + angle * (number < 4 ? 1f : -1f), 0f) * new Vector3(0f, 0.001f, -radius);
                        void Piece(Vector3 a, Vector3 b, Vector3 c)
                        {
                            if (number < 4)
                                mesh.Tri(a, b, c, UnoColors[number % 4]);
                            else
                                mesh.Tri(a, c, b, UnoColors[number % 4]);
                        }
                        for (int part = 0; part < 4; part++)
                        {
                            float from = part * 6f - 18f, to = from + 6f;
                            Piece(Bow(from, 0.186f), Bow(to, 0.186f), Bow(to, 0.174f));
                            Piece(Bow(from, 0.186f), Bow(to, 0.174f), Bow(from, 0.174f));
                        }
                        Piece(Bow(6f, 0.202f), Bow(18f, 0.18f), Bow(6f, 0.158f));
                    }
                    return mesh;
                case "glowmove":
                    return Lathe(mesh, white, 0.015f, 0f, 0.015f, 0.0005f, 0.0005f, 0.0006f);
                case "glowring":
                    for (int i = 0; i < 32; i++)
                    {
                        Vector3 a = Quaternion.Euler(0f, i * 11.25f, 0f) * Vector3.forward, b = Quaternion.Euler(0f, i * 11.25f + 11.25f, 0f) * Vector3.forward;
                        mesh.Quad(a * 0.055f, b * 0.055f, b * 0.045f, a * 0.045f, white);
                    }
                    return mesh;
                case "glowlot":
                    return Flat(mesh, 0f, 0f, Lot * 0.5f, Lot * 0.8f, 0f, white);
                default:
                    return Flat(mesh, 0f, 0f, Cell * 0.5f, Cell * 0.5f, 0f, white);
            }
        }
    }

    /// <summary>What lies on one table. A game says where everything should be, and things glide there on their own.</summary>
    public sealed class TableView
    {
        public sealed class Thing
        {
            public int id;
            public string look;
            public Transform transform;
            public MeshRenderer renderer;
            public MeshFilter filter;
            public Vector3 place;
            public Quaternion turn;
            public float size, reach, waitUntil;
            public bool seen, take, still;
        }

        public struct Zone
        {
            public int id;
            public Vector3 center, half;
            public Quaternion turn;
            public bool tap;
        }

        private struct Wish
        {
            public int id;
            public string look;
            public Vector3 place;
            public Quaternion turn;
            public float size, reach;
            public bool take;
            public Vector3? from;
        }

        private readonly Transform root;
        private readonly Dictionary<int, Thing> things = new Dictionary<int, Thing>();
        private readonly List<Wish> wishes = new List<Wish>();
        private readonly List<TextMeshPro> labels = new List<TextMeshPro>();
        private readonly List<(Vector3 place, float size)> labelSpots = new List<(Vector3, float)>();
        private int labelCount;
        public readonly List<Zone> zones = new List<Zone>();

        public TableView(Transform root) => this.root = root;

        public Thing Find(int id)
        {
            if (!things.TryGetValue(id, out Thing thing))
                return null;
            // Whoever asks for it may move it
            thing.still = false;
            return thing;
        }

        public void Begin()
        {
            wishes.Clear();
            zones.Clear();
            labelSpots.Clear();
            labelCount = 0;
        }

        /// <summary>take is how far from it a hand can pick it up, 0 for never.</summary>
        public void Put(int id, string look, Vector3 place, Quaternion? turn = null, float take = 0f, float size = 1f, Vector3? from = null) =>
            wishes.Add(new Wish { id = id, look = look, place = place, turn = turn ?? Quaternion.identity, take = take > 0f, reach = take, size = size, from = from });

        public void Spot(int id, Vector3 center, Vector3 half, bool tap, Quaternion? turn = null) =>
            zones.Add(new Zone { id = id, center = center, half = half, tap = tap, turn = turn ?? Quaternion.identity });

        public void Label(Vector3 place, string text, float size, Color color)
        {
            if (labelCount == labels.Count)
            {
                TextMeshPro made = new GameObject("Label").AddComponent<TextMeshPro>();
                made.transform.SetParent(root, false);
                made.rectTransform.sizeDelta = new Vector2(1.2f, 0.4f);
                made.alignment = TextAlignmentOptions.Center;
                made.textWrappingMode = TextWrappingModes.NoWrap;
                labels.Add(made);
            }
            TextMeshPro label = labels[labelCount++];
            label.gameObject.SetActive(true);
            label.fontSize = size;
            ToyPlayer.StyleText(label, text);
            label.color = color;
            label.transform.localPosition = place;
            labelSpots.Add((place, size));
        }

        public void End()
        {
            foreach (Thing thing in things.Values)
                thing.seen = false;

            List<Wish> fresh = new List<Wish>();
            Dictionary<int, Thing> next = new Dictionary<int, Thing>();
            foreach (Wish wish in wishes)
            {
                if (things.TryGetValue(wish.id, out Thing same) && same.look == wish.look && !same.seen)
                    Give(same, wish, next);
                else
                    fresh.Add(wish);
            }
            // A piece that moved has a new id, so it is found again by how it looks. Cards can also turn over.
            for (int pass = 0; pass < 3 && fresh.Count > 0; pass++)
                for (int i = fresh.Count - 1; i >= 0; i--)
                {
                    Wish wish = fresh[i];
                    Thing best = null;
                    float nearest = float.MaxValue;
                    foreach (Thing thing in things.Values)
                    {
                        if (thing.seen || !(pass == 0 ? thing.look == wish.look : TableArt.IsCard(wish.look) && thing.look[0] == wish.look[0] && (pass == 2 || thing.id == wish.id)))
                            continue;
                        float distance = (thing.transform.localPosition - wish.place).sqrMagnitude;
                        if (distance >= nearest)
                            continue;
                        nearest = distance;
                        best = thing;
                    }
                    if (best == null)
                        continue;
                    Give(best, wish, next);
                    fresh.RemoveAt(i);
                }
            foreach (Wish wish in fresh)
            {
                GameObject made = new GameObject(wish.look);
                made.transform.SetParent(root, false);
                Thing thing = new Thing { transform = made.transform, filter = made.AddComponent<MeshFilter>(), renderer = made.AddComponent<MeshRenderer>() };
                thing.renderer.shadowCastingMode = ShadowCastingMode.Off;
                thing.renderer.receiveShadows = false;
                made.transform.localPosition = wish.from ?? wish.place;
                made.transform.localRotation = wish.turn;
                made.transform.localScale = Vector3.one * wish.size;
                Give(thing, wish, next);
            }
            foreach (Thing thing in things.Values)
                if (!thing.seen)
                    Object.Destroy(thing.transform.gameObject);
            things.Clear();
            foreach (KeyValuePair<int, Thing> pair in next)
                things[pair.Key] = pair.Value;
            for (int i = labelCount; i < labels.Count; i++)
                labels[i].gameObject.SetActive(false);
        }

        private static void Give(Thing thing, Wish wish, Dictionary<int, Thing> next)
        {
            if (thing.look != wish.look)
            {
                thing.look = wish.look;
                thing.filter.sharedMesh = TableArt.MeshOf(wish.look);
                thing.renderer.sharedMaterial = TableArt.MaterialOf(wish.look);
            }
            thing.seen = true;
            thing.still = false;
            thing.id = wish.id;
            if (thing.place != wish.place)
                thing.waitUntil = 0f;
            thing.place = wish.place;
            thing.turn = wish.turn;
            thing.size = wish.size;
            thing.take = wish.take;
            thing.reach = wish.reach;
            next[wish.id] = thing;
        }

        public void Glide(Func<int, bool> busy, int hoverA, int hoverB)
        {
            float blend = 1f - Mathf.Exp(-14f * Time.deltaTime);
            foreach (Thing thing in things.Values)
            {
                bool hover = thing.id == hoverA || thing.id == hoverB;
                if (thing.still && !hover)
                    continue;
                thing.still = false;
                if (busy(thing.id) || Time.unscaledTime < thing.waitUntil)
                    continue;
                float far = (thing.transform.localPosition - thing.place).magnitude, size = thing.size * (hover ? 1.12f : 1f);
                if (far < 0.0001f && Mathf.Abs(thing.transform.localScale.x - size) < 0.001f && Quaternion.Angle(thing.transform.localRotation, thing.turn) < 0.1f)
                {
                    thing.still = !hover;
                    continue;
                }
                Vector3 next = far < 0.0003f ? thing.place : Vector3.Lerp(thing.transform.localPosition, thing.place, blend);
                thing.transform.localPosition = next;
                thing.transform.localRotation = Quaternion.Slerp(thing.transform.localRotation, thing.turn, blend);
                thing.transform.localScale = Vector3.one * Mathf.Lerp(thing.transform.localScale.x, size, blend);
            }

            Quaternion look = Quaternion.Inverse(root.rotation);
            for (int i = 0; i < labelCount; i++)
            {
                Vector3 way = labels[i].transform.position - ToyPlayer.Camera.position;
                if (way.sqrMagnitude > 0.0001f)
                    labels[i].transform.localRotation = look * Quaternion.LookRotation(way);
            }
        }

        public Thing Nearest(Vector3 local)
        {
            Thing best = null;
            float nearest = float.MaxValue;
            foreach (Thing thing in things.Values)
            {
                if (!thing.take)
                    continue;
                Vector3 inside = Quaternion.Inverse(thing.transform.localRotation) * (local - thing.transform.localPosition) - (TableArt.IsCard(thing.look) ? Vector3.zero : Vector3.up * 0.03f);
                if (thing.look.StartsWith("ship", StringComparison.Ordinal))
                {
                    float end = thing.filter.sharedMesh.bounds.extents.x;
                    inside.x -= Mathf.Clamp(inside.x, -end, end);
                }
                float distance = inside.magnitude;
                if (distance > thing.reach || distance >= nearest)
                    continue;
                nearest = distance;
                best = thing;
            }
            return best;
        }

        public bool Touched(Vector3 local, float extra, out int id)
        {
            foreach (Zone zone in zones)
            {
                Vector3 inside = Quaternion.Inverse(zone.turn) * (local - zone.center);
                if (!zone.tap || Mathf.Abs(inside.x) > zone.half.x || Mathf.Abs(inside.y) > zone.half.y + extra || Mathf.Abs(inside.z) > zone.half.z)
                    continue;
                id = zone.id;
                return true;
            }
            id = -1;
            return false;
        }

        /// <summary>The place closest to where something was let go, or -1.</summary>
        public int Under(Vector3 local, float reach = 0.09f)
        {
            int best = -1;
            foreach (Zone zone in zones)
            {
                Vector3 way = local - zone.center;
                way.y *= 0.3f;
                if (way.magnitude >= reach)
                    continue;
                reach = way.magnitude;
                best = zone.id;
            }
            return best;
        }
    }
}
