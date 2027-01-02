/*
 * ii's Stupid Menu  Frontend/Classes/Themes/MenuRetroTheme.cs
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

using iiMenu.Extensions;
using iiMenu.Frontend.Colors;
using iiMenu.Modules;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static iiMenu.Frontend.Settings;
using static iiMenu.Modules.Categories.Settings;

namespace iiMenu.Frontend.Classes.Themes
{
    public enum RetroStyle { None, Win98, WinXP, Win7 }

    public static class MenuRetroTheme
    {
        public const string Name98 = "Windows 98", NameXP = "Windows XP", Name7 = "Windows 7";

        public static RetroStyle Active
        {
            get
            {
                if (themeType < 0 || themeType >= Modules.Categories.Settings.Themes.Count)
                    return RetroStyle.None;

                switch (Modules.Categories.Settings.Themes[themeType].Name)
                {
                    case Name98: return RetroStyle.Win98;
                    case NameXP: return RetroStyle.WinXP;
                    case Name7: return RetroStyle.Win7;
                    default: return RetroStyle.None;
                }
            }
        }

        public static bool IsPixelStyle(RetroStyle style) => style == RetroStyle.Win98 || style == RetroStyle.WinXP;

        private const int WindowWidth = 192;
        private const float TrayFraction = 0.2f;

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

        private static Texture2D ToTexture(Pix pix)
        {
            LoadMapping();

            bool swap = Mathf.Abs(uz) > Mathf.Abs(uy);
            int tw = swap ? pix.h : pix.w, th = swap ? pix.w : pix.h;
            float det = uy * vz - uz * vy;
            Color32[] data = new Color32[tw * th];

            for (int ty = 0; ty < th; ty++)
                for (int tx = 0; tx < tw; tx++)
                {
                    float du = (tx + 0.5f) / tw - u0, dv = (ty + 0.5f) / th - v0;
                    float y = (du * vz - uz * dv) / det, z = (uy * dv - du * vy) / det;

                    int px = Mathf.Clamp((int)((0.5f - y) * pix.w), 0, pix.w - 1);
                    int py = Mathf.Clamp((int)((0.5f - z) * pix.h), 0, pix.h - 1);
                    data[ty * tw + tx] = pix.c[py * pix.w + px];
                }

            Texture2D texture = new Texture2D(tw, th, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(data);
            texture.Apply(false, true);
            return texture;
        }

        private sealed class Pix
        {
            public readonly int w, h;
            public readonly Color32[] c;
            public Color32 clear;

            public Pix(int w, int h, Color32 fill)
            {
                this.w = w; this.h = h;
                clear = default;
                c = new Color32[w * h];
                for (int i = 0; i < c.Length; i++) c[i] = fill;
            }

            public void Set(int x, int y, Color32 color)
            {
                if (x >= 0 && y >= 0 && x < w && y < h) c[y * w + x] = color;
            }

            public void Rect(int x, int y, int rw, int rh, Color32 color)
            {
                for (int j = y; j < y + rh; j++)
                    for (int i = x; i < x + rw; i++)
                        Set(i, j, color);
            }

            public void Frame(int x, int y, int rw, int rh, Color32 color)
            {
                for (int i = x; i < x + rw; i++) { Set(i, y, color); Set(i, y + rh - 1, color); }
                for (int j = y; j < y + rh; j++) { Set(x, j, color); Set(x + rw - 1, j, color); }
            }

            public void Gradient(int x, int y, int rw, int rh, Color32 from, Color32 to, bool vertical)
            {
                int span = Mathf.Max((vertical ? rh : rw) - 1, 1);
                for (int j = 0; j < rh; j++)
                    for (int i = 0; i < rw; i++)
                        Set(x + i, y + j, Color32.Lerp(from, to, (vertical ? j : i) / (float)span));
            }

            public void Clip(int x, int y, int rw, int rh, int radius, bool topOnly = false)
            {
                for (int r = 0; r < radius; r++)
                {
                    int cut = Mathf.Max(0, Mathf.RoundToInt(radius - Mathf.Sqrt(Mathf.Max(0f, radius * radius - (radius - r - 0.5f) * (radius - r - 0.5f)))));
                    for (int i = 0; i < cut; i++)
                    {
                        Set(x + i, y + r, clear);
                        Set(x + rw - 1 - i, y + r, clear);
                        if (!topOnly)
                        {
                            Set(x + i, y + rh - 1 - r, clear);
                            Set(x + rw - 1 - i, y + rh - 1 - r, clear);
                        }
                    }
                }
            }
        }

        private static Color32 Rgb(int r, int g, int b, int a = 255) => new Color32((byte)r, (byte)g, (byte)b, (byte)a);

        private static readonly Color32 Silver = Rgb(192, 192, 192), White = Rgb(255, 255, 255), Black = Rgb(0, 0, 0), Dark = Rgb(128, 128, 128), Light = Rgb(223, 223, 223);

        private static void Bevel98(Pix p, int x, int y, int w, int h, bool pressed, int thickness = 2)
        {
            Color32 outerTl = pressed ? Dark : White, outerBr = pressed ? White : Black;
            Color32 innerTl = pressed ? Black : Light, innerBr = pressed ? Light : Dark;

            for (int layer = 0; layer < thickness; layer++)
            {
                Color32 tl = layer == 0 ? outerTl : innerTl, br = layer == 0 ? outerBr : innerBr;
                int lx = x + layer, ly = y + layer, lw = w - layer * 2, lh = h - layer * 2;
                if (lw < 2 || lh < 2) break;

                for (int i = lx; i < lx + lw; i++) { p.Set(i, ly, tl); p.Set(i, ly + lh - 1, br); }
                for (int j = ly; j < ly + lh; j++) { p.Set(lx, j, tl); p.Set(lx + lw - 1, j, br); }
                p.Set(lx + lw - 1, ly, layer == 0 && !pressed ? Silver : tl);
                p.Set(lx, ly + lh - 1, layer == 0 && !pressed ? Silver : tl);
            }
        }

        private static void Glyph(Pix p, string kind, int x, int y, int w, int h, Color32 color)
        {
            int cx = x + w / 2, cy = y + h / 2, s = Mathf.Max(2, Mathf.Min(w, h) / 3);
            switch (kind)
            {
                case "min": p.Rect(cx - s, cy + s / 2, s * 2, Mathf.Max(1, s / 2), color); break;
                case "max": p.Frame(cx - s, cy - s, s * 2, s * 2, color); p.Rect(cx - s, cy - s, s * 2, 1, color); break;
                case "close":
                    for (int i = -s; i <= s; i++) { p.Set(cx + i, cy + i, color); p.Set(cx + i, cy - i, color); p.Set(cx + i + 1, cy + i, color); p.Set(cx + i + 1, cy - i, color); }
                    break;
            }
        }

        private static Pix Window98(int w, int h)
        {
            Pix p = new Pix(w, h, Silver);
            Bevel98(p, 0, 0, w, h, false);

            int barY = 3, barH = Mathf.Max(9, Mathf.RoundToInt(h * 0.1f));
            p.Gradient(3, barY, w - 6, barH, Rgb(0, 0, 128), Rgb(16, 132, 208), false);

            int cw = Mathf.Max(7, Mathf.RoundToInt(barH * 0.95f)), ch = barH - 4, cy = barY + 2;
            int closeX = w - 5 - cw, maxX = closeX - 2 - cw, minX = maxX - cw;
            foreach ((int x, string kind) in new[] { (minX, "min"), (maxX, "max"), (closeX, "close") })
            {
                p.Rect(x, cy, cw, ch, Silver);
                Bevel98(p, x, cy, cw, ch, false, 1);
                Glyph(p, kind, x, cy, cw, ch, Black);
            }

            return p;
        }

        private static Pix Button98(int w, int h, bool pressed)
        {
            Pix p = new Pix(w, h, Silver);

            if (pressed)
                for (int j = 2; j < h - 2; j++)
                    for (int i = 2; i < w - 2; i++)
                        if (((i + j) & 1) == 0)
                            p.Set(i, j, White);

            Bevel98(p, 0, 0, w, h, pressed);
            return p;
        }

        private static Pix Taskbar98(int w, int h)
        {
            Pix p = new Pix(w, h, Silver);
            for (int i = 0; i < w; i++) { p.Set(i, 0, Silver); p.Set(i, 1, White); }
            int tray = Mathf.RoundToInt(w * TrayFraction);
            Bevel98(p, w - tray - 3, 4, tray, h - 7, true, 1);
            return p;
        }

        private static Pix WindowXP(int w, int h)
        {
            Pix p = new Pix(w, h, Rgb(236, 233, 216));
            Color32 frame = Rgb(0, 84, 227);

            int barH = Mathf.Max(10, Mathf.RoundToInt(h * 0.105f));
            p.Rect(0, 0, w, h, frame);
            p.Gradient(0, 0, w, barH, Rgb(61, 149, 255), Rgb(0, 68, 205), true);
            for (int i = 0; i < w; i++) { p.Set(i, 0, Rgb(122, 175, 255)); p.Set(i, 1, Rgb(61, 149, 255)); }
            p.Rect(0, barH, w, h - barH, frame);

            int border = 3;
            p.Rect(border, barH, w - border * 2, h - barH - border, Rgb(236, 233, 216));
            p.Frame(border - 1, barH - 1, w - border * 2 + 2, h - barH - border + 2, Rgb(0, 40, 170));

            p.Frame(0, 0, w, h, Rgb(0, 0, 123));

            int cs = Mathf.Max(8, barH - 4), cy = 2;
            int closeX = w - 3 - cs, maxX = closeX - 1 - cs, minX = maxX - cs;
            foreach ((int x, string kind) in new[] { (minX, "min"), (maxX, "max"), (closeX, "close") })
            {
                bool close = kind == "close";
                p.Gradient(x, cy, cs, cs, close ? Rgb(233, 128, 98) : Rgb(105, 156, 255), close ? Rgb(190, 58, 28) : Rgb(32, 84, 226), true);
                p.Frame(x, cy, cs, cs, White);
                p.Clip(x, cy, cs, cs, 2);
                Glyph(p, kind, x, cy, cs, cs, White);
            }

            return p;
        }

        private static Pix ButtonXP(int w, int h, bool pressed)
        {
            Pix p = new Pix(w, h, Rgb(236, 233, 216)) { clear = Rgb(236, 233, 216) };
            Color32 border = Rgb(0, 60, 116);

            if (pressed)
            {
                p.Gradient(1, 1, w - 2, h - 2, Rgb(204, 224, 252), Rgb(172, 200, 240), true);
                p.Frame(2, 2, w - 4, h - 4, Rgb(160, 190, 235));
            }
            else
            {
                p.Gradient(1, 1, w - 2, h - 2, White, Rgb(214, 208, 197), true);
                p.Rect(1, h - 3, w - 2, 1, Rgb(226, 221, 211));
                p.Frame(2, 2, w - 4, h - 4, Rgb(250, 250, 248));
            }

            p.Frame(0, 0, w, h, border);
            p.Clip(0, 0, w, h, 3);
            return p;
        }

        private static Pix TaskbarXP(int w, int h)
        {
            Pix p = new Pix(w, h, Rgb(36, 94, 220));
            p.Gradient(0, 0, w, h, Rgb(36, 94, 220), Rgb(20, 68, 190), true);
            p.Rect(0, 0, w, 1, Rgb(88, 142, 244));
            p.Rect(0, 1, w, 1, Rgb(60, 116, 232));
            int tray = Mathf.RoundToInt(w * TrayFraction);
            p.Gradient(w - tray, 0, tray, h, Rgb(22, 150, 238), Rgb(12, 104, 206), true);
            p.Rect(w - tray, 0, 1, h, Rgb(8, 70, 170));
            return p;
        }

        private static Pix Window7(int w, int h)
        {
            Pix p = new Pix(w, h, default);
            int frame = 4, barH = Mathf.Max(11, Mathf.RoundToInt(h * 0.11f));

            p.Gradient(0, 0, w, h, Rgb(188, 212, 238, 226), Rgb(150, 182, 220, 226), true);
            p.Gradient(0, 0, w, barH, Rgb(214, 230, 246, 232), Rgb(170, 198, 230, 232), true);
            p.Rect(frame, barH, w - frame * 2, h - barH - frame, Rgb(246, 248, 252));
            p.Frame(frame - 1, barH - 1, w - frame * 2 + 2, h - barH - frame + 2, Rgb(112, 130, 158));
            p.Frame(0, 0, w, h, Rgb(48, 60, 82, 235));
            p.Frame(1, 1, w - 2, h - 2, Rgb(255, 255, 255, 150));

            int ch = Mathf.Max(7, barH - 5), cw = Mathf.Max(9, ch * 3 / 2), cy = 2;
            int closeX = w - 4 - cw * 3 / 2, maxX = closeX - cw, minX = maxX - cw;
            foreach ((int x, string kind) in new[] { (minX, "min"), (maxX, "max"), (closeX, "close") })
            {
                bool close = kind == "close";
                int bw = close ? cw * 3 / 2 : cw;
                p.Gradient(x, cy, bw, ch, close ? Rgb(236, 142, 124) : Rgb(236, 242, 250), close ? Rgb(184, 48, 30) : Rgb(180, 196, 220), true);
                p.Rect(x, cy + ch / 2, bw, 1, close ? Rgb(200, 70, 50) : Rgb(196, 208, 228));
                p.Frame(x, cy, bw, ch, Rgb(60, 72, 96));
                p.Clip(x, cy, bw, ch, 2);
                Glyph(p, kind, x, cy, bw, ch, close ? White : Rgb(40, 50, 70));
            }

            return p;
        }

        private static Pix Button7(int w, int h, bool pressed)
        {
            Pix p = new Pix(w, h, Rgb(246, 248, 252)) { clear = Rgb(246, 248, 252) };
            int half = h / 2;

            if (pressed)
            {
                p.Gradient(1, 1, w - 2, half, Rgb(222, 240, 252), Rgb(188, 222, 248), true);
                p.Gradient(1, 1 + half, w - 2, h - 2 - half, Rgb(164, 214, 244), Rgb(132, 192, 238), true);
                p.Frame(0, 0, w, h, Rgb(44, 98, 139));
                p.Frame(1, 1, w - 2, h - 2, Rgb(186, 226, 250));
            }
            else
            {
                p.Gradient(1, 1, w - 2, half, Rgb(244, 244, 244), Rgb(234, 234, 234), true);
                p.Gradient(1, 1 + half, w - 2, h - 2 - half, Rgb(220, 220, 220), Rgb(206, 206, 206), true);
                p.Frame(0, 0, w, h, Rgb(112, 112, 112));
                p.Frame(1, 1, w - 2, h - 2, Rgb(252, 252, 252));
            }

            p.Clip(0, 0, w, h, 2);
            return p;
        }

        private static Pix Taskbar7(int w, int h)
        {
            Pix p = new Pix(w, h, default);
            p.Gradient(0, 0, w, h, Rgb(56, 74, 104, 232), Rgb(14, 22, 38, 240), true);
            p.Rect(0, 0, w, 1, Rgb(190, 210, 240, 200));
            return p;
        }

        private static Pix Paint(RetroStyle style, string kind, int w, int h, bool pressed)
        {
            switch (style)
            {
                case RetroStyle.Win98:
                    return kind == "window" ? Window98(w, h) : kind == "taskbar" ? Taskbar98(w, h) : Button98(w, h, pressed);
                case RetroStyle.WinXP:
                    return kind == "window" ? WindowXP(w, h) : kind == "taskbar" ? TaskbarXP(w, h) : ButtonXP(w, h, pressed);
                default:
                    return kind == "window" ? Window7(w, h) : kind == "taskbar" ? Taskbar7(w, h) : Button7(w, h, pressed);
            }
        }

        private static Texture2D Get(RetroStyle style, string kind, int w, int h, bool pressed)
        {
            string key = $"{style}|{kind}|{w}x{h}|{pressed}";
            if (!textures.TryGetValue(key, out Texture2D texture) || texture == null)
                textures[key] = texture = ToTexture(Paint(style, kind, w, h, pressed));
            return texture;
        }

        private static void Skin(Renderer renderer, Texture2D texture, bool transparent)
        {
            if (renderer == null) return;

            if (!materials.TryGetValue(texture, out Material material) || material == null)
            {
                material = new Material(GameObj.FindShader("Universal Render Pipeline/Unlit")) { color = Color.white, mainTexture = texture };

                if (transparent)
                {
                    material.SetFloat("_Surface", 1);
                    material.SetFloat("_Blend", 0);
                    material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    material.SetFloat("_ZWrite", 0);
                    material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    material.renderQueue = 2990;
                }

                materials[texture] = material;
            }

            renderer.enabled = true;
            renderer.sharedMaterial = material;
        }

        private static int Pixels(float world, float perWorld) => Mathf.Max(5, Mathf.RoundToInt(world * perWorld));

        private class RetroClock : MonoBehaviour
        {
            private TMPro.TextMeshPro text;
            private int shown = -1;

            private void Start() => text = GetComponent<TMPro.TextMeshPro>();

            private void Update()
            {
                int minute = System.DateTime.Now.Hour * 60 + System.DateTime.Now.Minute;
                if (minute == shown || text == null) return;

                shown = minute;
                text.text = System.DateTime.Now.ToString("h:mm tt");
            }
        }

        public static Color TitleColor(RetroStyle style) => style == RetroStyle.Win7 ? new Color(0.05f, 0.08f, 0.15f) : Color.white;

        public static void Apply()
        {
            RetroStyle style = Active;
            if (style == RetroStyle.None || menuBackground == null || menuLayout == null)
                return;

            bool glass = style != RetroStyle.Win98;
            Vector3 bg = menuBackground.transform.lossyScale;
            float perWorld = WindowWidth / bg.y;

            Renderer bgRenderer = menuBackground.GetComponent<Renderer>();
            Skin(bgRenderer, Get(style, "window", WindowWidth, Pixels(bg.z, perWorld), false), false);

            foreach (ButtonCollider button in menuLayout.GetComponentsInChildren<ButtonCollider>(true))
            {
                Renderer renderer = button.GetComponent<Renderer>();
                if (renderer == null) continue;

                bool start = button.relatedText == "Search";
                Module module = Manager.GetIndex(button.relatedText);
                bool pressed = start ? Keyboard.isSearching : module != null && module.enabled;

                if (start)
                {
                    SkinStart(button, style, pressed);
                    continue;
                }

                Vector3 size = button.transform.lossyScale;
                Skin(renderer, Get(style, "button", Pixels(size.y, perWorld), Pixels(size.z, perWorld), pressed), false);
            }

            AddTaskbar(style, perWorld, glass);
            RecolorText(style);
        }

        private static void RecolorText(RetroStyle style)
        {
            if (canvasObj == null) return;

            ExtGradient dark = new ExtGradient { colors = ExtGradient.GetSolidGradient(Color.black) };
            foreach (UIColors ui in canvasObj.GetComponentsInChildren<UIColors>(true))
                if (title == null || ui.gameObject != title.gameObject)
                    ui.colors = dark;

            if (title == null) return;

            ExtGradient titleColors = new ExtGradient { colors = ExtGradient.GetSolidGradient(TitleColor(style)) };
            UIColors titleUi = title.GetComponent<UIColors>();
            if (titleUi != null)
                titleUi.colors = titleColors;
            else
                title.color = TitleColor(style);

            title.alignment = TextAlignmentOptions.Left;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            RectTransform rect = title.GetComponent<RectTransform>();
            bool win7 = style == RetroStyle.Win7;
            rect.sizeDelta = new Vector2(win7 ? 0.1f : 0.17f, 0.03f);
            rect.localPosition = new Vector3(rect.localPosition.x, win7 ? 0.082f : 0.05f, rect.localPosition.z);
        }

        private static void AddTaskbar(RetroStyle style, float perWorld, bool glass)
        {
            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(bar.GetComponent<Collider>());
            bar.name = "RetroTaskbar";
            bar.transform.SetParent(menuLayout, false);
            bar.transform.localRotation = Quaternion.identity;
            bar.transform.localScale = new Vector3(0.09f, menuBackground.transform.localScale.y, 0.13f);
            bar.transform.localPosition = new Vector3(0.55f, 0f, -0.58f - StretchLength);

            Vector3 size = bar.transform.lossyScale;
            Skin(bar.GetComponent<Renderer>(), Get(style, "taskbar", Pixels(size.y, perWorld), Pixels(size.z, perWorld), false), false);

            float half = menuBackground.transform.localScale.y / 2f;
            TMPro.TextMeshPro clock = new GameObject("RetroClock").AddComponent<TMPro.TextMeshPro>();
            clock.transform.SetParent(canvasObj.transform, false);
            clock.font = iiMenu.Frontend.Resources.Fonts.activeFont;
            clock.fontStyle = FontStyles.Normal;
            clock.richText = true;
            clock.fontSize = 1;
            clock.enableAutoSizing = true;
            clock.fontSizeMin = 0;
            clock.alignment = TextAlignmentOptions.Center;
            clock.color = style == RetroStyle.Win98 ? Color.black : Color.white;
            clock.gameObject.AddComponent<RetroClock>();

            RectTransform rect = clock.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(2f * half * TrayFraction * 0.69f / 2.6f * 0.8f, 0.024f);
            rect.localPosition = new Vector3(0.064f, -(half * (1f - TrayFraction / 2f)) * 0.69f / 2.6f, (-0.58f - StretchLength) / 2.6f);
            rect.localRotation = Quaternion.Euler(180f, 90f, 90f);

            if (hideTextOnCamera)
                rect.gameObject.layer = 19;
        }

        private static readonly Dictionary<RetroStyle, (string file, float aspect)> StartImages = new Dictionary<RetroStyle, (string, float)>
        {
            { RetroStyle.Win98, ("98", 54f / 22f) },
            { RetroStyle.WinXP, ("xp", 97f / 30f) },
            { RetroStyle.Win7, ("7", 1f) }
        };

        private static void SkinStart(ButtonCollider button, RetroStyle style, bool pressed)
        {
            (string file, float aspect) = StartImages[style];
            string name = $"{file}{(pressed ? "down" : "up")}.png";

            Texture2D source = iiMenu.Libraries.Core.Assets.LoadServerTexture($"Images/Themes/{name}");

            Vector3 scale = button.transform.localScale;
            Vector3 size = button.transform.lossyScale;
            if (style == RetroStyle.Win7)
            {
                float zRatio = 0.115f / scale.z;
                size.z *= zRatio;
                scale.z *= zRatio;
            }

            float yRatio = size.z * aspect / size.y;
            button.transform.localScale = new Vector3(scale.x, scale.y * yRatio, scale.z);

            Vector3 position = button.transform.localPosition;
            position.y = menuBackground.transform.localScale.y / 2f - scale.y * yRatio / 2f - 0.02f;
            button.transform.localPosition = position;

            if (source.width > 2 && !startTextures.TryGetValue(name, out Texture2D texture))
            {
                Color32[] pixels = source.GetPixels32();
                Pix pix = new Pix(source.width, source.height, default);
                for (int y = 0; y < source.height; y++)
                    for (int x = 0; x < source.width; x++)
                        pix.c[(source.height - 1 - y) * source.width + x] = pixels[y * source.width + x];

                startTextures[name] = texture = ToTexture(pix);
            }

            if (startTextures.TryGetValue(name, out texture))
                Skin(button.GetComponent<Renderer>(), texture, true);
            else if (!startPending)
            {
                startPending = true;
                iiMenu.Libraries.Core.Coroutines.instance.StartCoroutine(ReloadWhenStartLoads());
            }

            HideSearchIcon();
        }

        private static readonly Dictionary<string, Texture2D> startTextures = new Dictionary<string, Texture2D>();
        private static bool startPending;

        private static System.Collections.IEnumerator ReloadWhenStartLoads()
        {
            yield return new WaitForSeconds(2f);
            startPending = false;
            iiMenu.Frontend.Core.ReloadMenu();
        }

        private static void HideSearchIcon()
        {
            if (canvasObj == null) return;

            foreach (Image image in canvasObj.GetComponentsInChildren<Image>(true))
                if (image.material != null && image.material.GetTexture("_MainTex") == Keyboard.searchIcon)
                    image.gameObject.SetActive(false);
        }
    }
}
