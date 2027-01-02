/*
 * ii's Stupid Menu  Frontend/Prompts.cs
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

using iiMenu.Modules.Classes;
using iiMenu.Frontend.Colors;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using static iiMenu.Extensions.Strings;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Audio.Sounds;
using static iiMenu.Libraries.Core.Assets;
using static iiMenu.Libraries.Core.Files;
using ButtonCollider = iiMenu.Frontend.Classes.ButtonCollider;
using MenuColorPicker = iiMenu.Frontend.Classes.MenuColorPicker;

namespace iiMenu.Frontend
{
    public static class Prompts
    {
        public static void RenderPrompt()
        {
            TextMeshPro promptText = new GameObject
            {
                transform =
                {
                    parent = canvasObj.transform
                }
            }.AddComponent<TextMeshPro>();
            promptText.font = activeFont;
            promptText.text = CurrentPrompt.Message;

            string promptImageUrl = ExtractPromptImage(CurrentPrompt.Message);
            if (promptImageUrl != null)
                promptText.text = promptText.text.Replace($"<{promptImageUrl}>", "");

            promptText.text = FollowMenuSettings(promptText.text, true);

            promptText.fontSize = 1;
            promptText.lineSpacing = 0.8f;
            promptText.AddComponent<UIColors>().colors = textColors[0];

            promptText.richText = true;
            promptText.fontStyle = activeFontStyle;
            promptText.alignment = TextAlignmentOptions.Center;
            promptText.enableAutoSizing = true;
            promptText.fontSizeMin = 0;
            RectTransform component = promptText.GetComponent<RectTransform>();
            float extra = (OptionRows - 1) * OptionRowStep * 0.3825f;
            component.sizeDelta = new Vector2(0.28f, (CurrentPrompt.IsText ? 0.25f : 0.28f) - extra);

            component.localPosition = new Vector3(0.06f, 0f, (CurrentPrompt.IsText ? -0.025f : 0f) + extra / 2f);
            component.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            Texture picture = CurrentPrompt.Picture;
            if (promptImageUrl != null || picture != null)
            {
                string fileName = promptImageUrl?.Split("/")[^1];
                string fileExtension = GetFileExtension(fileName);

                Image promptImage = new GameObject
                {
                    transform =
                    {
                        parent = canvasObj.transform
                    }
                }.AddComponent<Image>();

                component.sizeDelta = new Vector2(component.sizeDelta.x, 0.03f);
                component.localPosition = new Vector3(0.06f, 0f, 0.1f);

                if (promptMat == null)
                    promptMat = new Material(promptImage.material);

                promptImage.material = promptMat;

                RectTransform imageTransform = promptImage.GetComponent<RectTransform>();
                imageTransform.localPosition = Vector3.zero;
                imageTransform.sizeDelta = Vector2.one * Mathf.Max(0.05f, 0.2f - extra);

                imageTransform.localPosition = new Vector3(0.06f, 0f, (promptText.text.IsNullOrEmpty() ? 0f : -0.03f) + extra / 2f);
                imageTransform.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

                FollowMenuSettings(promptImage);

                if (picture != null)
                {
                    float side = imageTransform.sizeDelta.y, aspect = picture.width / (float)picture.height;
                    float wide = Mathf.Min(0.27f, side * aspect);
                    imageTransform.sizeDelta = new Vector2(wide, wide / aspect);
                    promptImage.material.SetTexture("_MainTex", picture);
                    promptImage.material.color = Color.white;
                }

                string serverFile = promptImageUrl?.StartsWith(PluginInfo.ServerResourcePath + "/") == true ? promptImageUrl.Substring(PluginInfo.ServerResourcePath.Length + 1) : null;
                switch (fileExtension)
                {
                    case "png":
                    case "jpg":
                        {
                            promptImage.material.SetTexture("_MainTex", serverFile != null ? LoadServerTexture(serverFile) : LoadTextureFromURL(promptImageUrl, $"Images/Prompts/{fileName}"));
                            promptImage.material.color = Color.white;
                        }
                        break;
                    case "mp4":
                    case "webm":
                    case "mov":
                        {
                            promptVideoPlayer = new GameObject("iiMenu_PromptVideoPlayer").AddComponent<VideoPlayer>();
                            promptVideoPlayer.playOnAwake = false;
                            promptVideoPlayer.isLooping = true;

                            VideoPlayer pendingPlayer = promptVideoPlayer;
                            void Play(string path)
                            {
                                if (pendingPlayer == null) return;
                                pendingPlayer.url = path;
                                pendingPlayer.Play();
                            }
                            if (serverFile != null)
                                LoadServerVideo(serverFile, Play);
                            else
                                LoadVideoFromURL(promptImageUrl, $"Videos/Prompts/{fileName}", Play);

                            RenderTexture rt = new RenderTexture(192, 144, 0);
                            rt.Create();

                            promptVideoPlayer.targetTexture = rt;
                            OwnedAssets.Track(promptVideoPlayer.gameObject, rt);

                            promptImage.material = promptMat;
                            promptImage.material.color = Color.white;
                            promptImage.material.SetTexture("_MainTex", rt);
                        }
                        break;
                    case "mat":
                        {
                            promptImage.material = promptMaterial;
                            break;
                        }
                }
            }

            FollowMenuSettings(promptText);

            if (CurrentPrompt.ColorChanged != null)
            {
                component.sizeDelta = new Vector2(0.27f, 0.028f);
                component.localPosition = new Vector3(0.06f, 0f, 0.35f * 0.3825f);
                RenderColorPicker();
            }

            joystickButtonSelected %= CurrentPrompt.Options.Length;
            RenderPromptOptions();
        }

        private static int OptionRows => (CurrentPrompt.Options.Length + 1) / 2;
        private static float OptionRowStep => Mathf.Min(0.1f, 0.7f / OptionRows);

        private static void RenderPromptOptions()
        {
            int count = CurrentPrompt.Options.Length;
            float height = OptionRowStep * 0.8f;

            for (int i = 0; i < count; i++)
            {
                bool wide = i == count - 1 && i % 2 == 0;
                float width = wide ? 0.9f : 0.4375f;
                float y = wide ? 0f : i % 2 == 0 ? 0.2375f : -0.2375f;
                float z = -0.43f + (OptionRows - 1 - i / 2) * OptionRowStep;
                string option = "PromptOption" + i;

                GameObject button = GameObject.CreatePrimitive(PrimitiveType.Cube);

                if (!UnityInput.GetKey(Settings.KeyboardBind) && !(inTextInput && isKeyboardPc))
                    button.layer = 2;

                button.GetComponent<BoxCollider>().isTrigger = true;
                button.transform.parent = menuLayout;
                button.transform.localRotation = Quaternion.identity;
                button.transform.localScale = new Vector3(0.09f, width, height);
                button.transform.localPosition = new Vector3(0.56f, y, z);

                button.AddComponent<ButtonCollider>().relatedText = option;

                if (lastClickedName != option)
                {
                    ObjectColors colorChanger = button.AddComponent<ObjectColors>();
                    colorChanger.colors = buttonColors[0];

                    if (joystickMenu && joystickButtonSelected == i)
                    {
                        joystickSelectedButton = option;

                        ExtGradient gradient = colorChanger.colors.Clone();
                        gradient.SetColor(0, Color.red);

                        colorChanger.colors = gradient;
                    }
                }
                else
                    Coroutines.instance.StartCoroutine(ButtonClick(i, button.GetComponent<Renderer>()));

                TextMeshPro text = new GameObject { transform = { parent = canvasObj.transform } }.AddComponent<TextMeshPro>();
                text.font = activeFont;
                text.fontStyle = activeFontStyle;
                text.text = FollowMenuSettings(CurrentPrompt.Options[i].Text, true);
                text.fontSize = 1;
                text.alignment = TextAlignmentOptions.Center;
                text.enableAutoSizing = true;
                text.fontSizeMin = 0;
                text.overflowMode = TextOverflowModes.Truncate;

                text.AddComponent<UIColors>().colors = textColors[1];

                RectTransform textRect = text.GetComponent<RectTransform>();
                textRect.sizeDelta = new Vector2(width * 0.3f * 0.92f, Mathf.Min(0.03f, height * 0.3825f));

                if (noAutoSizeText)
                    textRect.sizeDelta = new Vector2(9f, 0.015f * overflowTextScale);

                if (hideTextOnCamera)
                    textRect.gameObject.layer = 19;

                textRect.localPosition = new Vector3(0.064f, y * 0.3f, z * 0.3825f);
                textRect.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

                FollowMenuSettings(text);
                FollowMenuSettings(button);
            }
        }

        public static string ExtractPromptImage(string input)
        {
            if (string.IsNullOrEmpty(input))
                return null;

            var match = Regex.Match(input, @"<(?<url>https?://[^>]+)>");
            return match.Success ? match.Groups["url"].Value : null;
        }

        public class PromptData
        {
            public bool IsText;
            public string Message;
            public string Text;

            public (string Text, Action Action)[] Options;

            public Texture Picture;
            public Action<Color> ColorChanged;
            public float Hue;
            public float Saturation;
            public float Lightness;
            public int Field = -1;
        }

        public static List<PromptData> prompts = new List<PromptData>();
        public static PromptData CurrentPrompt
        {
            get
            {
                return prompts.Count > 0 ? prompts[0] : null;
            }
        }

        public static Material promptMaterial;

        private static void EndSearchForPrompt()
        {
            isSearching = false;
            Modules.Categories.Settings.DestroyKeyboard();
            keyboardInput = "";
            pageNumber = 0;
        }

        public static void ClosePrompt(PromptData prompt)
        {
            bool shown = prompt == CurrentPrompt;
            if (prompts.Remove(prompt) && shown && menu != null)
                ReloadMenu();
        }

        public static void Prompt(string title, params (string Text, Action Action)[] options) =>
            Prompt(title, false, options);

        public static void Prompt(string title, bool textInput, params (string Text, Action Action)[] options)
        {
            EndSearchForPrompt();
            prompts.Add(new PromptData { Message = title, IsText = textInput, Options = options.Length > 0 ? options : new (string, Action)[] { ("Ok", null) } });

            if (menu != null && prompts.Count <= 1)
                ReloadMenu();
        }

        public static void Prompt(string title, string text, params (string Text, Action Action)[] options)
        {
            EndSearchForPrompt();
            prompts.Add(new PromptData { Message = title, IsText = true, Text = text, Options = options });

            if (menu != null && prompts.Count <= 1)
                ReloadMenu();
        }

        public static void Prompt(string title, Texture picture, params (string Text, Action Action)[] options)
        {
            EndSearchForPrompt();
            prompts.Add(new PromptData { Message = title, Picture = picture, Options = options });

            if (menu != null && prompts.Count <= 1)
                ReloadMenu();
        }

        public static void Prompt(string title, Color color, Action<Color> changed, params (string Text, Action Action)[] options)
        {
            Color.RGBToHSV(color, out float hue, out float saturation, out float value);
            float lightness = value * (1f - saturation / 2f);
            float edge = Mathf.Min(lightness, 1f - lightness);

            EndSearchForPrompt();
            prompts.Add(new PromptData { Message = title, Options = options, ColorChanged = changed, Hue = hue, Saturation = edge <= 0.001f ? 1f : Mathf.Clamp01((value - lightness) / edge), Lightness = lightness });

            if (menu != null && prompts.Count <= 1)
                ReloadMenu();
        }

        private static Color FromHSL(float hue, float saturation, float lightness)
        {
            float value = lightness + saturation * Mathf.Min(lightness, 1f - lightness);
            return Color.HSVToRGB(hue, value <= 0f ? 0f : 2f * (1f - lightness / value), value);
        }

        private static Texture2D fieldTexture;
        private static Texture2D barTexture;
        private static Texture2D ringTexture;
        private static Texture2D knobTexture;

        private static Texture2D NewTexture(int width, int height) =>
            new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

        private static void Paint(Texture2D texture, float radius, Func<float, float, Color> color)
        {
            int width = texture.width, height = texture.height;
            Color[] pixels = new Color[width * height];

            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float dx = Mathf.Max(radius - (x + 0.5f), (x + 0.5f) - (width - radius), 0f);
                    float dy = Mathf.Max(radius - (y + 0.5f), (y + 0.5f) - (height - radius), 0f);

                    Color pixel = color(x / (width - 1f), y / (height - 1f));
                    pixel.a *= Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    pixels[y * width + x] = pixel;
                }

            texture.SetPixels(pixels);
            texture.Apply();
        }

        private static void BuildCircles()
        {
            if (ringTexture != null)
                return;

            ringTexture = NewTexture(64, 64);
            Paint(ringTexture, 32f, (u, v) =>
            {
                float distance = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
                return distance > 0.9f ? Color.black : distance > 0.65f ? Color.white : distance > 0.55f ? Color.black : Color.clear;
            });

            knobTexture = NewTexture(64, 64);
            Paint(knobTexture, 32f, (u, v) => Color.white);
        }

        private static RawImage PickerImage(Texture2D texture, float x, float y, float z, float width, float height)
        {
            RawImage image = new GameObject { transform = { parent = canvasObj.transform } }.AddComponent<RawImage>();
            image.texture = texture;

            RectTransform rect = image.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(width * 0.3f, height * 0.3825f);
            rect.localPosition = new Vector3(x, y * 0.3f, z * 0.3825f);
            rect.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            if (hideTextOnCamera)
                image.gameObject.layer = 19;

            FollowMenuSettings(image);
            return image;
        }

        private static TextMeshPro PickerLabel(string value, float z, TextAlignmentOptions alignment)
        {
            TextMeshPro text = new GameObject { transform = { parent = canvasObj.transform } }.AddComponent<TextMeshPro>();
            text.font = activeFont;
            text.fontStyle = activeFontStyle;
            text.text = value;
            text.fontSize = 1;
            text.alignment = alignment;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0;
            text.AddComponent<UIColors>().colors = textColors[0];

            RectTransform rect = text.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(0.9f * 0.3f, 0.018f);
            rect.localPosition = new Vector3(0.062f, 0f, z * 0.3825f);
            rect.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            if (hideTextOnCamera)
                text.gameObject.layer = 19;

            FollowMenuSettings(text);
            return text;
        }

        private static MenuColorPicker PickerArea(float z, float height)
        {
            GameObject area = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!UnityInput.GetKey(Settings.KeyboardBind))
                area.layer = 2;

            UnityEngine.Object.Destroy(area.GetComponent<Renderer>());
            area.GetComponent<BoxCollider>().isTrigger = true;
            area.transform.parent = menuLayout;
            area.transform.localRotation = Quaternion.identity;
            area.transform.localScale = new Vector3(0.09f, 0.9f, height);
            area.transform.localPosition = new Vector3(0.56f, 0f, z);
            return area.AddComponent<MenuColorPicker>();
        }

        private static readonly string[] FieldNames = { "Hex", "R", "G", "B" };
        public static int fieldClosedFrame;

        private static Color PickedColor(PromptData prompt) =>
            FromHSL(prompt.Hue, prompt.Saturation, prompt.Lightness);

        private static string FieldValue(Color color, int field)
        {
            Color32 value = color;
            return field == 0 ? $"{value.r:X2}{value.g:X2}{value.b:X2}" : (field == 1 ? value.r : field == 2 ? value.g : value.b).ToString();
        }

        private static void SetPicked(PromptData prompt, Color color)
        {
            Color.RGBToHSV(color, out float hue, out float saturation, out float value);
            float lightness = value * (1f - saturation / 2f);
            float edge = Mathf.Min(lightness, 1f - lightness);

            if (saturation > 0.001f && value > 0.001f)
                prompt.Hue = hue;

            prompt.Saturation = edge <= 0.001f ? 1f : Mathf.Clamp01((value - lightness) / edge);
            prompt.Lightness = lightness;
        }

        private static void ApplyTypedColor(PromptData prompt)
        {
            if (prompt.Field < 0 || string.IsNullOrEmpty(keyboardInput))
                return;

            Color32 color = PickedColor(prompt);
            if (prompt.Field == 0)
            {
                string hex = keyboardInput.TrimStart('#');
                if (hex.Length != 6 || !ColorUtility.TryParseHtmlString("#" + hex, out Color parsed))
                    return;

                color = parsed;
            }
            else
            {
                if (!byte.TryParse(keyboardInput, out byte channel))
                    return;

                if (prompt.Field == 1) color.r = channel;
                else if (prompt.Field == 2) color.g = channel;
                else color.b = channel;
            }

            if (color.Equals((Color32)PickedColor(prompt)))
                return;

            SetPicked(prompt, color);
            prompt.ColorChanged(color);
        }

        public static void EditField(int field)
        {
            PromptData prompt = CurrentPrompt;
            if (prompt?.ColorChanged == null)
                return;

            prompt.Field = field;
            prompt.IsText = true;

            if (!inTextInput)
                Modules.Categories.Settings.SpawnKeyboard();

            keyboardInput = "";
            ReloadMenu();
        }

        public static bool EndFieldEdit()
        {
            PromptData prompt = CurrentPrompt;
            if (prompt?.ColorChanged == null || prompt.Field < 0)
                return false;

            prompt.Field = -1;
            prompt.IsText = false;
            fieldClosedFrame = Time.frameCount;

            Modules.Categories.Settings.DestroyKeyboard();
            keyboardInput = "";
            ReloadMenu();
            return true;
        }

        private static TextMeshPro PickerField(int field, float y, float z, float width, bool editing)
        {
            GameObject button = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!UnityInput.GetKey(Settings.KeyboardBind) && !(inTextInput && isKeyboardPc))
                button.layer = 2;

            button.GetComponent<BoxCollider>().isTrigger = true;
            button.transform.parent = menuLayout;
            button.transform.localRotation = Quaternion.identity;
            button.transform.localScale = new Vector3(0.09f, width, 0.07f);
            button.transform.localPosition = new Vector3(0.56f, y, z);
            button.AddComponent<ButtonCollider>().relatedText = "ColorField" + field;
            button.AddComponent<ObjectColors>().colors = buttonColors[editing ? 1 : 0];
            FollowMenuSettings(button);

            TextMeshPro text = PickerLabel("", z, TextAlignmentOptions.Center);
            text.GetComponent<UIColors>().colors = textColors[editing ? 2 : 1];
            text.rectTransform.sizeDelta = new Vector2(width * 0.3f * 0.9f, 0.022f);
            text.rectTransform.localPosition = new Vector3(0.064f, y * 0.3f, z * 0.3825f);
            return text;
        }

        private static void RenderColorPicker()
        {
            const float fieldZ = 0.09f, fieldHeight = 0.4f, barZ = -0.215f, width = 0.9f;
            PromptData prompt = CurrentPrompt;
            ApplyTypedColor(prompt);
            BuildCircles();

            fieldTexture ??= NewTexture(192, 129);
            barTexture ??= NewTexture(256, 8);

            PickerImage(fieldTexture, 0.06f, 0f, fieldZ, width, fieldHeight);
            PickerImage(barTexture, 0.06f, 0f, barZ, width, 0.025f);
            RawImage ring = PickerImage(ringTexture, 0.061f, 0f, fieldZ, 0.07f, 0.07f * 0.3f / 0.3825f);
            RawImage knob = PickerImage(knobTexture, 0.061f, 0f, barZ, 0.065f, 0.065f * 0.3f / 0.3825f);

            PickerLabel(FollowMenuSettings("Saturation", true), -0.165f, TextAlignmentOptions.MidlineLeft);
            TextMeshPro percent = PickerLabel("", -0.165f, TextAlignmentOptions.MidlineRight);

            float[] fieldY = { 0.285f, 0.015f, -0.175f, -0.365f };
            TextMeshPro[] fields = new TextMeshPro[FieldNames.Length];
            for (int i = 0; i < fields.Length; i++)
                fields[i] = PickerField(i, fieldY[i], -0.31f, i == 0 ? 0.33f : 0.17f, prompt.Field == i);

            void Refresh(bool field, bool bar)
            {
                if (field)
                    Paint(fieldTexture, 4f, (u, v) => FromHSL(u, prompt.Saturation, v));

                if (bar)
                    Paint(barTexture, 4f, (u, v) => FromHSL(prompt.Hue, u, prompt.Lightness));

                ring.rectTransform.localPosition = new Vector3(0.061f, (0.5f - prompt.Hue) * width * 0.3f, (fieldZ + (prompt.Lightness - 0.5f) * fieldHeight) * 0.3825f);
                knob.rectTransform.localPosition = new Vector3(0.061f, (0.5f - prompt.Saturation) * width * 0.3f, barZ * 0.3825f);
                percent.text = Mathf.RoundToInt(prompt.Saturation * 100f) + "%";

                for (int i = 0; i < fields.Length; i++)
                {
                    string value = prompt.Field != i ? FieldValue(PickedColor(prompt), i) : InputText(false);
                    fields[i].text = $"{FieldNames[i]} {value}";
                }
            }

            Refresh(true, true);

            PickerArea(fieldZ, fieldHeight).picked = (u, v) =>
            {
                if (Mathf.Approximately(u, prompt.Hue) && Mathf.Approximately(v, prompt.Lightness))
                    return;

                prompt.Hue = u;
                prompt.Lightness = v;
                keyboardInput = "";
                Refresh(false, true);
                prompt.ColorChanged(FromHSL(prompt.Hue, prompt.Saturation, prompt.Lightness));
            };

            MenuColorPicker saturation = PickerArea(barZ, 0.08f);
            saturation.saturationBar = true;
            saturation.picked = (u, _) =>
            {
                if (Mathf.Approximately(u, prompt.Saturation))
                    return;

                prompt.Saturation = u;
                keyboardInput = "";
                Refresh(true, false);
                prompt.ColorChanged(FromHSL(prompt.Hue, prompt.Saturation, prompt.Lightness));
            };
        }

        public static void SelectOption(int index)
        {
            if (CurrentPrompt == null || index < 0 || index >= CurrentPrompt.Options.Length)
                return;

            Libraries.Interface.Notifications.Clear();
            if (inTextInput)
                Modules.Categories.Settings.DestroyKeyboard();

            Action action = CurrentPrompt.Options[index].Action;
            Modules.Categories.Settings.StopCurrentPrompt();
            action?.Invoke();
        }

        private static string versionArchive;
        public static void UpdatePrompt(string newVersion = null)
        {
            LoadServerSound("Audio/Menu/Notifications/win7-exc.ogg", clip => Play2DAudio(clip, buttonClickVolume / 10f));

            versionArchive ??= newVersion;
            Backend.Telemetry.RecordUpdatePrompted();
            Prompt($"A new version is available ({versionArchive}). Would you like to update?", ("Yes", Modules.Categories.Settings.UpdateMenu), ("No", null));
        }
        public static VideoPlayer promptVideoPlayer;
        public static Material promptMat;
    }
}
