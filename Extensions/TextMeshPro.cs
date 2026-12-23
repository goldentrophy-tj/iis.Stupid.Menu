/*
 * ii's Stupid Menu  Extensions/TextMeshPro.cs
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
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace iiMenu.Extensions
{
    public static class TextMeshPro
    {
        private static Sprite roundedSprite;
        private static Material backdropMaterial;

        private static Material BackdropMaterial()
        {
            if (backdropMaterial == null)
            {
                backdropMaterial = new Material(Canvas.GetDefaultCanvasMaterial());
                backdropMaterial.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            }

            return backdropMaterial;
        }

        private static Sprite RoundedSprite()
        {
            if (roundedSprite != null)
                return roundedSprite;

            const int size = 32;
            const float radius = 12f;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(radius - distance + 0.5f)));
                }
            }
            texture.Apply();

            return roundedSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        public static void SetBackdrop(this TMP_Text tmp, bool enabled, Color fill, Color border)
        {
            if (tmp == null)
                return;

            Transform existing = tmp.transform.Find("Backdrop");
            bool visible = enabled && !string.IsNullOrEmpty(tmp.text) && tmp.gameObject.activeInHierarchy;

            if (existing == null)
            {
                if (!visible)
                    return;

                GameObject backdrop = new GameObject("Backdrop");
                backdrop.transform.SetParent(tmp.transform, false);

                Image outer = backdrop.AddComponent<Image>();
                outer.sprite = RoundedSprite();
                outer.type = Image.Type.Sliced;
                outer.raycastTarget = false;
                outer.material = BackdropMaterial();

                Canvas canvas = backdrop.AddComponent<Canvas>();
                canvas.overrideSorting = true;
                canvas.sortingOrder = -1;

                GameObject inner = new GameObject("Fill");
                inner.transform.SetParent(backdrop.transform, false);
                Image innerImage = inner.AddComponent<Image>();
                innerImage.sprite = RoundedSprite();
                innerImage.type = Image.Type.Sliced;
                innerImage.raycastTarget = false;
                innerImage.material = BackdropMaterial();

                RectTransform innerRect = (RectTransform)inner.transform;
                innerRect.anchorMin = Vector2.zero;
                innerRect.anchorMax = Vector2.one;
                innerRect.offsetMin = new Vector2(2f, 2f);
                innerRect.offsetMax = new Vector2(-2f, -2f);

                existing = backdrop.transform;
            }

            Image borderImage = existing.GetComponent<Image>();
            Image fillImage = existing.Find("Fill").GetComponent<Image>();

            if (borderImage.enabled != visible)
            {
                borderImage.enabled = visible;
                fillImage.enabled = visible;
            }

            if (!visible)
                return;

            Bounds bounds = tmp.textBounds;
            RectTransform rect = (RectTransform)existing;
            rect.anchorMin = rect.anchorMax = tmp.rectTransform.pivot;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = bounds.center;
            rect.sizeDelta = new Vector2(bounds.size.x + 24f, bounds.size.y + 14f);
            borderImage.color = border;
            fillImage.color = fill;
        }

        public static void SafeSetText(this TMP_Text tmp, string text)
        {
            if (tmp == null)
                return;

            if (tmp.text != text)
                tmp.text = text;
        }

        public static void SafeSetFont(this TMP_Text tmp, TMP_FontAsset font)
        {
            if (tmp == null)
                return;

            if (font == null)
                return;

            if (tmp.font == null || tmp.font.hashCode != font.hashCode)
            {
                tmp.font = font;
                tmp.fontSharedMaterial = font.material;
            }
        }

        public static void SafeSetFontSize(this TMP_Text tmp, float size)
        {
            if (tmp == null)
                return;

            if (Math.Abs(tmp.fontSize - size) > 0.01f)
                tmp.fontSize = size;
        }

        public static void SafeSetFontStyle(this TMP_Text tmp, FontStyles style)
        {
            if (tmp == null)
                return;

            if (tmp.fontStyle != style)
                tmp.fontStyle = style;
        }

        public static void SafeSetCharacterSpacing(this TMP_Text tmp, float targetSpacing)
        {
            if (tmp == null)
                return;

            if (!Mathf.Approximately(tmp.characterSpacing, targetSpacing))
                tmp.characterSpacing = targetSpacing;
        }

        public static void SafeSetWrappingMode(this TMP_Text tmp, TextWrappingModes mode)
        {
            if (tmp == null)
                return;
            if (tmp.textWrappingMode != mode)
                tmp.textWrappingMode = mode;
        }

        public static void SafeSetOverflowMode(this TMP_Text tmp, TextOverflowModes mode)
        {
            if (tmp == null)
                return;
            if (tmp.overflowMode != mode)
                tmp.overflowMode = mode;
        }
        public static void SafeSetAlignment(this TMP_Text tmp, TextAlignmentOptions mode)
        {
            if (tmp == null)
                return;
            if (tmp.alignment != mode)
                tmp.alignment = mode;
        }

        private static Shader _tmpShader;
        public static Shader TmpShader
        {
            get
            {
                if (_tmpShader == null)
                    _tmpShader = iiMenu.Libraries.Core.Assets.LoadAsset<Shader>("TMP_SDF-Mobile Overlay");

                return _tmpShader;
            }
        }

        public static void Chams(this TMP_Text tmp)
        {
            if (tmp == null)
                return;

            var mat = tmp.fontMaterial;
            if (mat != null && mat.shader != TmpShader)
                mat.shader = TmpShader;
        }
    }
}
