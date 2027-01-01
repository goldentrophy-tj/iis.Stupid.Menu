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

using HarmonyLib;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace iiMenu.Extensions
{
    public static class TextMeshPro
    {
        private static Sprite roundedSprite;
        private static Material backdropMaterial;

        public static Material BackdropMaterial()
        {
            if (backdropMaterial == null)
            {
                backdropMaterial = new Material(Canvas.GetDefaultCanvasMaterial());
                backdropMaterial.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            }

            return backdropMaterial;
        }

        public static Sprite RoundedSprite()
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

        private static readonly Dictionary<TMP_Text, (Image border, Image fill)> backdrops = new Dictionary<TMP_Text, (Image border, Image fill)>();

        public static void SetBackdrop(this TMP_Text tmp, bool enabled, Color fill, Color border)
        {
            if (tmp == null)
                return;

            backdrops.TryGetValue(tmp, out (Image border, Image fill) images);
            bool visible = enabled && !string.IsNullOrEmpty(tmp.text) && tmp.gameObject.activeInHierarchy;

            if (images.border == null)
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

                backdrops[tmp] = images = (outer, innerImage);
            }

            Image borderImage = images.border;
            Image fillImage = images.fill;

            if (borderImage.enabled != visible)
            {
                borderImage.enabled = visible;
                fillImage.enabled = visible;
            }

            if (!visible)
                return;

            Bounds bounds = tmp.textBounds;
            RectTransform rect = borderImage.rectTransform;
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

        private static readonly AccessTools.FieldRef<TMP_Text, Color> fontColor = AccessTools.FieldRefAccess<TMP_Text, Color>("m_fontColor");
        private static readonly AccessTools.FieldRef<TMP_Text, TMP_TextProcessingStack<Color32>> colorStack = AccessTools.FieldRefAccess<TMP_Text, TMP_TextProcessingStack<Color32>>("m_colorStack");
        private static readonly AccessTools.FieldRef<TMP_Text, bool> convertToLinear = AccessTools.FieldRefAccess<TMP_Text, bool>("m_ConvertToLinearSpace");
        private static readonly Func<Color32, Color32> gammaToLinear = AccessTools.MethodDelegate<Func<Color32, Color32>>(AccessTools.Method(typeof(TMPro_ExtensionMethods), "GammaToLinear", new[] { typeof(Color32) }));

        // Setting TMP_Text.color lays the whole text out again, this only recolors the letters that no tag has colored
        public static void SafeSetColor(this TMP_Text tmp, Color color)
        {
            if (tmp == null || tmp.color == color)
                return;

            if (!TryRecolor(tmp, color))
                tmp.color = color;
        }

        private static bool TryRecolor(TMP_Text tmp, Color color)
        {
            const FontStyles lines = FontStyles.Underline | FontStyles.Strikethrough | FontStyles.Highlight;

            Color32 from = tmp.color;
            Color32 to = color;
            TMP_TextInfo info = tmp.textInfo;
            if (tmp.havePropertiesChanged || tmp.enableVertexGradient || from.a != to.a || info.characterCount == 0 || !tmp.isActiveAndEnabled)
                return false;

            // The color the text was built with tells its own letters from tagged ones, unless it is a color that tags use
            Color32 built = colorStack(tmp).itemStack[0];
            if (IsPrimary(built.r) && IsPrimary(built.g) && IsPrimary(built.b))
                return false;

            if (from.r != to.r || from.g != to.g || from.b != to.b)
            {
                Color32 vertex = convertToLinear(tmp) ? gammaToLinear(to) : to;
                TMP_CharacterInfo[] characters = info.characterInfo;
                for (int i = 0; i < info.characterCount; i++)
                {
                    ref TMP_CharacterInfo character = ref characters[i];
                    if ((character.style & lines) != 0)
                        return false;

                    if (!character.isVisible)
                        continue;

                    if (character.elementType != TMP_TextElementType.Character)
                        return false;

                    if (character.color.r != built.r || character.color.g != built.g || character.color.b != built.b)
                        continue;

                    Color32[] colors = info.meshInfo[character.materialReferenceIndex].colors32;
                    int index = character.vertexIndex;
                    vertex.a = colors[index].a;
                    colors[index] = colors[index + 1] = colors[index + 2] = colors[index + 3] = vertex;
                }

                tmp.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
            }

            fontColor(tmp) = color;
            return true;
        }

        private static bool IsPrimary(byte channel) =>
            channel == 0 || channel == 128 || channel == 255;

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

            // Reading fontMaterial measures the font again and marks the text as changed
            Material shared = tmp.fontSharedMaterial;
            if (shared != null && shared.shader == TmpShader)
                return;

            var mat = tmp.fontMaterial;
            if (mat != null && mat.shader != TmpShader)
            {
                mat.shader = TmpShader;
                Modules.Classes.OwnedAssets.Track(tmp.gameObject, mat);
            }
        }
    }
}
