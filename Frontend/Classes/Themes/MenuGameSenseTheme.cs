/*
 * ii's Stupid Menu  Frontend/Classes/Themes/MenuGameSenseTheme.cs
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

using iiMenu.Extensions;
using iiMenu.Frontend.Colors;
using iiMenu.Modules;
using System.Collections.Generic;
using UnityEngine;
using static iiMenu.Frontend.Settings;
using static iiMenu.Modules.Categories.Settings;

namespace iiMenu.Frontend.Classes
{
    public static class MenuGameSenseTheme
    {
        private const int WindowWidth = 192;

        public static bool Active
        {
            get
            {
                if (themeType < 0 || themeType >= Themes.Count)
                    return false;
                return Themes[themeType].Name == "GameSense" && Manager.GetIndex("Custom Menu Theme")?.enabled != true;
            }
        }

        private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<Texture2D, Material> materials = new Dictionary<Texture2D, Material>();

        private static bool mapped;
        private static float uy, uz, vy, vz, u0, v0;

        private static void LoadMapping()
        {
            if (mapped) return;

            GameObject probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = probe.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] vertices = cube.vertices;
            Vector2[] uvs = cube.uv;
            Vector3[] normals = cube.normals;
            Object.Destroy(probe);

            Vector2 Find(float y, float z)
            {
                for (int i = 0; i < vertices.Length; i++)
                    if (normals[i].x > 0.9f && Mathf.Abs(vertices[i].y - y) < 0.01f && Mathf.Abs(vertices[i].z - z) < 0.01f)
                        return uvs[i];
                return Vector2.zero;
            }

            Vector2 a = Find(-0.5f, -0.5f), b = Find(0.5f, -0.5f), c = Find(-0.5f, 0.5f);
            uy = b.x - a.x; vy = b.y - a.y;
            uz = c.x - a.x; vz = c.y - a.y;
            u0 = a.x + 0.5f * (uy + uz);
            v0 = a.y + 0.5f * (vy + vz);
            mapped = true;
        }

        private static Texture2D ToTexture(Color32[] source, float[] hueSrc, int sw, int sh)
        {
            LoadMapping();

            bool swap = Mathf.Abs(uz) > Mathf.Abs(uy);
            int tw = swap ? sh : sw, th = swap ? sw : sh;
            float det = uy * vz - uz * vy;
            Color32[] data = new Color32[tw * th];

            List<int> rx = hueSrc != null ? new List<int>() : null;
            List<int> ry = hueSrc != null ? new List<int>() : null;
            List<float> rh = hueSrc != null ? new List<float>() : null;

            for (int ty = 0; ty < th; ty++)
                for (int tx = 0; tx < tw; tx++)
                {
                    float du = (tx + 0.5f) / tw - u0, dv = (ty + 0.5f) / th - v0;
                    float y = (du * vz - uz * dv) / det, z = (uy * dv - du * vy) / det;

                    int px = Mathf.Clamp((int)((0.5f - y) * sw), 0, sw - 1);
                    int py = Mathf.Clamp((int)((0.5f - z) * sh), 0, sh - 1);
                    data[ty * tw + tx] = source[py * sw + px];

                    if (hueSrc != null && hueSrc[py * sw + px] >= 0f)
                    {
                        rx.Add(tx); ry.Add(ty); rh.Add(hueSrc[py * sw + px]);
                    }
                }

            Texture2D texture = new Texture2D(tw, th, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(data);
            texture.Apply(false, hueSrc == null);

            if (hueSrc != null && rx.Count > 0)
                rainbows[texture] = new RainbowData { px = rx.ToArray(), py = ry.ToArray(), hue = rh.ToArray() };

            return texture;
        }

        private static Color32 Hex(int rgb) => new Color32((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF), 255);

        private static Color32[] Layered(int w, int h, out float[] hue)
        {
            Color32[] p = new Color32[w * h];
            hue = new float[w * h];
            Color32 fill = Hex(0x101010);
            for (int i = 0; i < p.Length; i++) { p[i] = fill; hue[i] = -1f; }

            void Set(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < w && y < h) p[y * w + x] = c; }
            void Ring(int inset, int t, Color32 c)
            {
                for (int y = inset; y < h - inset; y++)
                    for (int x = inset; x < w - inset; x++)
                        if (x < inset + t || x >= w - inset - t || y < inset + t || y >= h - inset - t)
                            Set(x, y, c);
            }

            int tOuter = Mathf.Max(1, Mathf.RoundToInt(WindowWidth * 0.006f));
            int tMain = Mathf.Max(1, Mathf.RoundToInt(WindowWidth * 0.01f));
            int tSub = tOuter;
            int tRain = Mathf.Max(2, Mathf.RoundToInt(WindowWidth * 0.01f));

            int o = 0;
            Ring(o, tOuter, Hex(0x373737)); o += tOuter;
            Ring(o, tMain, Hex(0x262627)); o += tMain;
            Ring(o, tSub, Hex(0x050505)); o += tSub;

            int side = o;
            int span = Mathf.Max(1, w - 1 - 2 * side);
            for (int x = side; x < w - side; x++)
            {
                float hx = (x - side) / (float)span;
                Color32 c = Color.HSVToRGB(hx, 0.35f, 1f);
                for (int y = o; y < o + tRain; y++) { Set(x, y, c); hue[y * w + x] = hx; }
            }

            return p;
        }

        private static Color32[] Button(int w, int h)
        {
            Color32 top = Hex(0x1F2121), bot = Hex(0x181818);
            Color32[] p = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                Color32 col = Color32.Lerp(top, bot, h <= 1 ? 0f : (float)y / (h - 1));
                for (int x = 0; x < w; x++) p[y * w + x] = col;
            }

            void Set(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < w && y < h) p[y * w + x] = c; }
            void Ring(int inset, int t, Color32 c)
            {
                for (int y = inset; y < h - inset; y++)
                    for (int x = inset; x < w - inset; x++)
                        if (x < inset + t || x >= w - inset - t || y < inset + t || y >= h - inset - t)
                            Set(x, y, c);
            }

            int t = Mathf.Max(1, Mathf.RoundToInt(WindowWidth * 0.006f));
            Ring(0, t, Hex(0x050505));
            Ring(t, t, Hex(0x2C2C2C));
            return p;
        }

        private static Texture2D Get(string kind, int w, int h)
        {
            string key = $"{kind}|{w}x{h}";
            if (!textures.TryGetValue(key, out Texture2D texture) || texture == null)
            {
                float[] hue = null;
                Color32[] src = kind == "button" ? Button(w, h) : Layered(w, h, out hue);
                textures[key] = texture = ToTexture(src, hue, w, h);
            }
            return texture;
        }

        private static void Skin(Renderer renderer, Texture2D texture)
        {
            if (renderer == null) return;

            if (!materials.TryGetValue(texture, out Material material) || material == null)
            {
                material = new Material(GameObj.FindShader("Universal Render Pipeline/Unlit")) { color = Color.white, mainTexture = texture };
                materials[texture] = material;
            }

            renderer.enabled = true;
            renderer.sharedMaterial = material;
        }

        public static bool IsSkinned(Renderer renderer)
        {
            if (!Active || renderer == null)
                return false;

            Material material = renderer.sharedMaterial;
            return material != null && material.shader.name == "Universal Render Pipeline/Unlit"
                && material.mainTexture is Texture2D texture && textures.ContainsValue(texture);
        }

        // The skin textures already hold the theme's colors, so only a color from outside the theme may tint them
        public static Color Tint(ExtGradient colors) =>
            colors == menuBackgroundColor || colors == buttonColors[0] || colors == buttonColors[1] ? Color.white : colors.GetColor(0);

        private static int Pixels(float world, float perWorld) => Mathf.Max(5, Mathf.RoundToInt(world * perWorld));

        public static void Apply()
        {
            if (!Active || menuBackground == null)
                return;

            Vector3 bg = menuBackground.transform.lossyScale;
            float perWorld = WindowWidth / bg.y;

            Skin(menuBackground.GetComponent<Renderer>(), Get("window", WindowWidth, Pixels(bg.z, perWorld)));

            if (menuBackground.GetComponent<GameSenseRainbow>() == null)
                menuBackground.AddComponent<GameSenseRainbow>();

            if (menuLayout == null)
                return;

            foreach (ButtonCollider b in menuLayout.GetComponentsInChildren<ButtonCollider>(true))
            {
                Renderer renderer = b.GetComponent<Renderer>();
                if (renderer == null)
                    continue;

                bool page = b.relatedText == "PreviousPage" || b.relatedText == "NextPage";
                Vector3 s = b.transform.lossyScale;
                Skin(renderer, Get(page ? "panel" : "button", Pixels(s.y, perWorld), Pixels(s.z, perWorld)));
            }

            Transform searchBox = menuLayout.Find("SearchBox");
            if (searchBox != null)
            {
                Vector3 s = searchBox.lossyScale;
                Skin(searchBox.GetComponent<Renderer>(), Get("button", Pixels(s.y, perWorld), Pixels(s.z, perWorld)));
            }
        }

        internal class RainbowData
        {
            public int[] px;
            public int[] py;
            public float[] hue;
        }

        internal static readonly Dictionary<Texture2D, RainbowData> rainbows = new Dictionary<Texture2D, RainbowData>();

        internal class GameSenseRainbow : MonoBehaviour
        {
            private void Update()
            {
                float off = Time.time * 0.25f;
                foreach (KeyValuePair<Texture2D, RainbowData> kv in rainbows)
                {
                    Texture2D t = kv.Key;
                    if (t == null)
                        continue;

                    RainbowData d = kv.Value;
                    for (int i = 0; i < d.px.Length; i++)
                        t.SetPixel(d.px[i], d.py[i], Color.HSVToRGB(Mathf.Repeat(d.hue[i] + off, 1f), 0.35f, 1f));

                    t.Apply(false);
                }
            }
        }
    }
}
