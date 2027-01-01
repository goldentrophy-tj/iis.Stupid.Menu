/*
 * ii's Stupid Menu  Frontend/DesktopUI.cs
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

using Photon.Pun;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Frontend.Classes;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Modules;
using iiMenu.Modules.Categories;
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static iiMenu.Extensions.Strings;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Audio.Sounds;
using static iiMenu.Libraries.Core.Assets;

namespace iiMenu.Frontend
{

    public sealed class DesktopUI : MonoBehaviour
    {
        public static Texture2D watermarkImage;

        private GameObject uiPrefab;
        private GameObject debugUI;
        private GameObject templateLine;

        private Image watermark;
        private TextMeshProUGUI versionLabel;
        private TextMeshProUGUI roomStatus;
        private TextMeshProUGUI arraylist;
        private Image controlBackground;

        private TMP_InputField r, g, b, textInput;
        private readonly List<TextMeshProUGUI> textObjects = new List<TextMeshProUGUI>();
        private readonly List<Image> imageObjects = new List<Image>();

        private float uiUpdateDelay;

        // Left-side layout of the bottom text, saved so it can be mirrored to the right when the watermark is off.
        private struct TextLayout { public Vector2 anchorMin, anchorMax, pivot, position; public TextAlignmentOptions alignment; }
        private TextLayout versionLayout, roomLayout;
        private bool? textOnRight;
        private int seenArraylistVersion;
        private bool lastInRoom;
        private string lastRoomName;
        private bool focusedOnDebug;
        private float lookDelay, versionDelay;
        private (TMP_FontAsset, int, int, bool, bool, float, Color) seenLook;
        private bool backdropsShown, panelsOutlined, listShown;
        private readonly SortedLines listLines = new SortedLines();

        public static DesktopUI Attach(Transform parent)
        {
            GameObject instance = null;
            try
            {
                instance = LoadObject<GameObject>("UI");
                instance.transform.SetParent(parent, false);
                var overlay = instance.AddComponent<DesktopUI>();
                overlay.Bind();
                return overlay;
            }
            catch (Exception exception)
            {
                if (instance != null) Destroy(instance);
                Logs.LogError("Desktop interface failed to load: " + exception);
                return null;
            }
        }

        private void Bind()
        {
            uiPrefab = gameObject;
            Transform canvas = uiPrefab.transform.Find("Canvas");
            if (canvas == null) return;

            foreach (Graphic graphic in canvas.GetComponentsInChildren<Graphic>(true)) graphic.material = null;

            watermark = canvas.Find("Watermark")?.GetComponent<Image>();
            versionLabel = canvas.Find("VersionLabel")?.GetComponent<TextMeshProUGUI>();
            roomStatus = canvas.Find("RoomStatus")?.GetComponent<TextMeshProUGUI>();
            arraylist = canvas.Find("Arraylist")?.GetComponent<TextMeshProUGUI>();
            controlBackground = canvas.Find("ControlUI")?.GetComponent<Image>();

            debugUI = canvas.Find("DebugUI")?.gameObject;
            if (debugUI != null)
            {
                debugUI.AddComponent<UIDragWindow>();
                debugUI.SetActive(false);
            }
            templateLine = debugUI?.transform.Find("Lines/Line")?.gameObject;
            templateLine?.SetActive(false);

            r = canvas.Find("ControlUI/R")?.GetComponent<TMP_InputField>();
            g = canvas.Find("ControlUI/G")?.GetComponent<TMP_InputField>();
            b = canvas.Find("ControlUI/B")?.GetComponent<TMP_InputField>();
            textInput = canvas.Find("ControlUI/TextInput")?.GetComponent<TMP_InputField>();

            if (textInput != null)
                textInput.text = "goldentrophy";

            Button queueButton = canvas.Find("ControlUI/QueueButton")?.GetComponent<Button>();
            queueButton?.onClick.AddListener(() => Room.QueueRoom(textInput?.text ?? ""));

            Button joinButton = canvas.Find("ControlUI/JoinButton")?.GetComponent<Button>();
            joinButton?.onClick.AddListener(() => Rooms.JoinRoom(textInput?.text ?? ""));

            Button colorButton = canvas.Find("ControlUI/ColorButton")?.GetComponent<Button>();
            colorButton?.onClick.AddListener(() =>
            {
                if (byte.TryParse(r?.text, out byte red) &&
                    byte.TryParse(g?.text, out byte green) &&
                    byte.TryParse(b?.text, out byte blue))
                    LocalPlayer.ChangeColor(new Color32(red, green, blue, 255));
            });

            Button nameButton = canvas.Find("ControlUI/NameButton")?.GetComponent<Button>();
            nameButton?.onClick.AddListener(() => LocalPlayer.ChangeName(textInput?.text ?? ""));

            TMP_InputField debugInput = debugUI?.transform.Find("TextInput")?.GetComponent<TMP_InputField>();
            if (debugInput != null)
            {
                debugInput.onSelect.AddListener(_ => focusedOnDebug = true);
                debugInput.onDeselect.AddListener(_ => focusedOnDebug = false);
                debugInput.onEndEdit.AddListener(text =>
                {
                    if (focusedOnDebug && !string.IsNullOrEmpty(debugInput.text))
                        UI.Instance?.HandleDebugCommand(text);
                    debugInput.text = string.Empty;
                });
            }

            textObjects.AddRange(new[]
            {
                canvas.Find("ControlUI/TextInput/Text Area/Text")?.GetComponent<TextMeshProUGUI>(),
                canvas.Find("ControlUI/R/Text Area/Text")?.GetComponent<TextMeshProUGUI>(),
                canvas.Find("ControlUI/G/Text Area/Text")?.GetComponent<TextMeshProUGUI>(),
                canvas.Find("ControlUI/B/Text Area/Text")?.GetComponent<TextMeshProUGUI>(),
                canvas.Find("ControlUI/QueueButton/Text")?.GetComponent<TextMeshProUGUI>(),
                canvas.Find("ControlUI/JoinButton/Text")?.GetComponent<TextMeshProUGUI>(),
                canvas.Find("ControlUI/ColorButton/Text")?.GetComponent<TextMeshProUGUI>(),
                canvas.Find("ControlUI/NameButton/Text")?.GetComponent<TextMeshProUGUI>(),
                canvas.Find("HideMessage")?.GetComponent<TextMeshProUGUI>()
            }.Where(textObject => textObject != null));

            imageObjects.AddRange(new[]
            {
                canvas.Find("ControlUI/TextInput")?.GetComponent<Image>(),
                canvas.Find("ControlUI/R")?.GetComponent<Image>(),
                canvas.Find("ControlUI/G")?.GetComponent<Image>(),
                canvas.Find("ControlUI/B")?.GetComponent<Image>(),
                canvas.Find("ControlUI/QueueButton")?.GetComponent<Image>(),
                canvas.Find("ControlUI/JoinButton")?.GetComponent<Image>(),
                canvas.Find("ControlUI/ColorButton")?.GetComponent<Image>(),
                canvas.Find("ControlUI/NameButton")?.GetComponent<Image>(),
                debugUI?.transform.Find("TextInput")?.GetComponent<Image>(),
                debugUI?.transform.Find("Lines")?.GetComponent<Image>()
            }.Where(imageObject => imageObject != null));

            if (versionLabel != null) versionLayout = SaveLayout(versionLabel);
            if (roomStatus != null) roomLayout = SaveLayout(roomStatus);

            if (watermark != null) watermark.material = new Material(watermark.material);
            watermarkImage = LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.icon.png");

            if (!Bootstrapper.FirstLaunch)
                canvas.Find("HideMessage")?.gameObject.SetActive(false);
        }

        // The "press backslash" hint only matters until the UI has been closed once.
        public void HideCloseMessage() =>
            uiPrefab?.transform.Find("Canvas/HideMessage")?.gameObject.SetActive(false);

        private static TextLayout SaveLayout(TextMeshProUGUI text)
        {
            RectTransform rect = text.rectTransform;
            return new TextLayout { anchorMin = rect.anchorMin, anchorMax = rect.anchorMax, pivot = rect.pivot, position = rect.anchoredPosition, alignment = text.alignment };
        }

        private static void ApplyLayout(TextMeshProUGUI text, TextLayout layout, bool mirror)
        {
            RectTransform rect = text.rectTransform;
            rect.anchorMin = mirror ? new Vector2(1f - layout.anchorMax.x, layout.anchorMin.y) : layout.anchorMin;
            rect.anchorMax = mirror ? new Vector2(1f - layout.anchorMin.x, layout.anchorMax.y) : layout.anchorMax;
            rect.pivot = mirror ? new Vector2(1f - layout.pivot.x, layout.pivot.y) : layout.pivot;
            rect.anchoredPosition = mirror ? new Vector2(-layout.position.x, layout.position.y) : layout.position;
            text.alignment = mirror ? TextAlignmentOptions.BottomRight : layout.alignment;
        }

        private static void ApplyTextOutline(TMP_Text text)
        {
            if (text == null) return;

            text.SafeSetCharacterSpacing(-8f + characterDistance - (redactText ? 3f : 0f));

            Material material = text.fontSharedMaterial;
            if (material == null || !material.HasProperty(ShaderUtilities.ID_OutlineWidth) || !material.HasProperty(ShaderUtilities.ID_OutlineColor)) return;

            float width = outlineText ? 0.2f * textOutlineAmount : 0f;
            if (!Mathf.Approximately(text.outlineWidth, width))
                text.outlineWidth = width;

            if (outlineText && text.outlineColor != outlineColor)
                text.outlineColor = outlineColor;
        }

        private static void ApplyLook(TMP_Text text)
        {
            text.SafeSetFont(activeFont);
            text.SafeSetFontStyle(activeFontStyle);
            ApplyTextOutline(text);
        }

        private static void ApplyPanelOutline(Graphic graphic, Color color)
        {
            if (graphic == null) return;

            UnityEngine.UI.Outline outline = graphic.GetComponent<UnityEngine.UI.Outline>();
            if (!outlineMenu)
            {
                if (outline != null) outline.enabled = false;
                return;
            }

            if (outline == null)
            {
                outline = graphic.gameObject.AddComponent<UnityEngine.UI.Outline>();
                outline.effectDistance = new Vector2(2f, -2f);
                outline.useGraphicAlpha = false;
            }

            outline.enabled = true;
            if (outline.effectColor != color)
                outline.effectColor = color;
        }

        public void ToggleDebug()
        {
            if (debugUI == null) return;
            if (debugUI.activeSelf)
                debugUI.SetActive(false);
            else
            {
                if (dynamicSounds)
                    LoadSoundFromURL($"{PluginInfo.ServerResourcePath}/Audio/Menu/console.ogg", "Audio/Menu/console.ogg", clip => clip.Play(buttonClickVolume / 10f));
                debugUI.SetActive(true);
            }
        }

        public void DebugPrint(string text)
        {
            if (debugUI == null || templateLine == null || !debugUI.activeSelf) return;
            Transform lines = debugUI.transform.Find("Lines");
            if (lines == null) return;

            GameObject line = Instantiate(templateLine, lines, false);
            line.SetActive(true);

            TextMeshProUGUI lineText = line.GetComponent<TextMeshProUGUI>();
            if (lineText != null) lineText.text = text;

            if (lines.childCount > 14) Destroy(lines.GetChild(1).gameObject);
        }

        public void Refresh()
        {
            if (uiPrefab == null) return;

            if (UnityEngine.InputSystem.Keyboard.current?.backquoteKey.wasPressedThisFrame == true)
                ToggleDebug();

            Color guiColor = Manager.GetIndex("Button GUI Colors").enabled
                ? buttonColors[swapButtonColors ? 0 : 1].GetCurrentColor()
                : Manager.GetIndex("Swap GUI Colors").enabled
                    ? textColors[1].GetCurrentColor()
                    : backgroundColor.GetCurrentColor();

            if (watermark != null)
            {
                watermark.color = guiColor;
                watermark.gameObject.SetActive(!disableWatermark && !hidePCWatermark);
            }

            if (controlBackground != null) controlBackground.rectTransform.localScale = Vector3.one * pcUIScale[0];
            if (arraylist != null) arraylist.rectTransform.localScale = Vector3.one * pcUIScale[1];
            if (roomStatus != null) roomStatus.rectTransform.localScale = Vector3.one * pcUIScale[2];
            if (versionLabel != null) versionLabel.rectTransform.localScale = Vector3.one * pcUIScale[3];
            if (watermark != null) watermark.rectTransform.localScale = Vector3.one * pcUIScale[4];
            if (debugUI != null) debugUI.transform.localScale = Vector3.one * pcUIScale[5];

            if (textOnRight != disableWatermark)
            {
                textOnRight = disableWatermark;
                if (versionLabel != null) ApplyLayout(versionLabel, versionLayout, disableWatermark);
                if (roomStatus != null) ApplyLayout(roomStatus, roomLayout, disableWatermark);
            }

            if (versionLabel != null) versionLabel.gameObject.SetActive(!hidePCWatermark);
            if (roomStatus != null) roomStatus.gameObject.SetActive(!hidePCRoomStatus);
            if (arraylist != null) arraylist.gameObject.SetActive(!hidePCArraylist);
            if (controlBackground != null) controlBackground.gameObject.SetActive(!hidePCControls);

            if (listShown == hidePCArraylist)
            {
                listShown = !hidePCArraylist;
                uiUpdateDelay = 0f;
            }

            var look = (activeFont, (int)activeFontStyle, characterDistance, redactText, outlineText, textOutlineAmount, outlineColor);
            if (Time.time > lookDelay || !look.Equals(seenLook))
            {
                lookDelay = Time.time + 0.5f;
                seenLook = look;

                ApplyLook(versionLabel);
                ApplyLook(roomStatus);
                ApplyLook(arraylist);
                foreach (var textObject in textObjects)
                    ApplyLook(textObject);
            }

            versionLabel.FadeColor(guiColor);
            roomStatus.FadeColor(guiColor);
            arraylist.FadeColor(guiColor);

            if (controlBackground != null && !hidePCControls) controlBackground.color = menuBackgroundColor.GetCurrentColor();

            Color textColor = textColors[1].GetCurrentColor();
            foreach (var textObject in textObjects)
                if (textObject != null && textObject.isActiveAndEnabled)
                    textObject.FadeColor(textColors[1].epileptic ? textColors[1].GetCurrentColor() : textColor);

            if (arraylistBackground || infoBackground || backdropsShown)
            {
                backdropsShown = arraylistBackground || infoBackground;

                Color backdropColor = Color.Lerp(Color.black, backgroundColor.GetCurrentColor(), 0.18f);
                backdropColor.a = 0.85f;
                Color borderColor = Color.Lerp(backgroundColor.GetCurrentColor(), Color.white, 0.3f);
                arraylist.SetBackdrop(arraylistBackground, backdropColor, borderColor);
                roomStatus.SetBackdrop(infoBackground, backdropColor, borderColor);
                versionLabel.SetBackdrop(infoBackground, backdropColor, borderColor);
            }

            Color imageColor = buttonColors[0].GetCurrentColor();
            foreach (var imageObject in imageObjects)
                if (imageObject != null && imageObject.isActiveAndEnabled)
                    imageObject.color = buttonColors[0].epileptic ? buttonColors[0].GetCurrentColor() : imageColor;

            if (outlineMenu || panelsOutlined)
            {
                panelsOutlined = outlineMenu;

                Color panelOutline = outlineMenuGradient?.GetCurrentColor() ?? buttonColors[1].GetCurrentColor();
                ApplyPanelOutline(controlBackground, panelOutline);
                foreach (var imageObject in imageObjects)
                    ApplyPanelOutline(imageObject, panelOutline);
            }

            if (watermark != null)
                watermark.transform.rotation = Quaternion.Euler(0f, 0f, rockWatermark ? Mathf.Sin(Time.time * 2f) * 10f : 0f);

            if (Time.time > versionDelay)
            {
                versionDelay = Time.time + 0.1f;
                versionLabel?.SafeSetText(FollowMenuSettings("Build") + " " + PluginInfo.Version + "\n" + PluginInfo.DiscordInvite.Replace("https://", ""));
                versionLabel.FadeColor(guiColor);
            }

            bool inRoom = Networking.InRoom;
            string roomName = inRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (inRoom != lastInRoom || roomName != lastRoomName)
            {
                lastInRoom = inRoom;
                lastRoomName = roomName;
                roomStatus.SafeSetText(FollowMenuSettings(!inRoom ? "Not connected to room" : "Connected to room ") + Libraries.Networking.Rooms.DisplayRoomName(roomName));
                roomStatus.FadeColor(guiColor);
            }

            if (debugUI != null && debugUI.activeSelf)
            {
                Image debugImage = debugUI.GetComponent<Image>();
                if (debugImage != null) debugImage.color = backgroundColor.GetCurrentColor();

                List<TextMeshProUGUI> debugTextObjects = new List<TextMeshProUGUI>
                {
                    debugUI.transform.Find("Title")?.GetComponent<TextMeshProUGUI>(),
                    debugUI.transform.Find("TextInput/Text Area/Text")?.GetComponent<TextMeshProUGUI>(),
                    debugUI.transform.Find("TextInput/Text Area/Placeholder")?.GetComponent<TextMeshProUGUI>()
                }.Where(textObject => textObject != null).ToList();

                Transform lines = debugUI.transform.Find("Lines");
                if (lines != null) debugTextObjects.AddRange(lines.GetComponentsInChildren<TextMeshProUGUI>());

                foreach (var textObject in debugTextObjects)
                {
                    textObject.color = textColors[1].GetCurrentColor();
                    textObject.SafeSetFont(activeFont);
                    textObject.SafeSetFontStyle(activeFontStyle);
                    ApplyTextOutline(textObject);
                }

                TextMeshProUGUI title = debugUI.transform.Find("Title")?.GetComponent<TextMeshProUGUI>();
                if (title != null) title.color = textColors[0].GetCurrentColor();
            }

            if (!(Time.time > uiUpdateDelay || seenArraylistVersion != iiMenu.Libraries.Interface.Notifications.arraylistVersion)) return;

            Texture2D watermarkTexture = customWatermark ?? watermarkImage;
            if (watermark != null && watermarkTexture != null && (watermark.sprite == null || watermark.sprite.texture == null || watermark.sprite.texture != watermarkTexture))
                watermark.sprite = Sprite.Create(watermarkTexture, new Rect(0, 0, watermarkTexture.width, watermarkTexture.height), new Vector2(0.5f, 0.5f), 100f);

            if (flipArraylist)
            {
                if (controlBackground != null)
                {
                    controlBackground.rectTransform.anchoredPosition = new Vector2(10f, -10f);
                    controlBackground.rectTransform.anchorMin = new Vector2(0f, 1f);
                    controlBackground.rectTransform.anchorMax = new Vector2(0f, 1f);
                }
                if (arraylist != null)
                {
                    arraylist.rectTransform.anchoredPosition = new Vector2(-837.5001f, -523f);
                    arraylist.rectTransform.anchorMin = new Vector2(1f, 1f);
                    arraylist.rectTransform.anchorMax = new Vector2(1f, 1f);
                    arraylist.alignment = TextAlignmentOptions.TopRight;
                }
            }
            else
            {
                if (controlBackground != null)
                {
                    controlBackground.rectTransform.anchoredPosition = new Vector2(-250f, -10f);
                    controlBackground.rectTransform.anchorMin = new Vector2(1f, 1f);
                    controlBackground.rectTransform.anchorMax = new Vector2(1f, 1f);
                }
                if (arraylist != null)
                {
                    arraylist.rectTransform.anchoredPosition = new Vector2(837.5001f, -523f);
                    arraylist.rectTransform.anchorMin = new Vector2(0f, 1f);
                    arraylist.rectTransform.anchorMax = new Vector2(0f, 1f);
                    arraylist.alignment = TextAlignmentOptions.TopLeft;
                }
            }

            uiUpdateDelay = Time.time + (advancedArraylist ? 0.1f : 0.5f);
            seenArraylistVersion = iiMenu.Libraries.Interface.Notifications.arraylistVersion;

            if (arraylist == null || hidePCArraylist) return;

            listLines.Lines.Clear();
            foreach (KeyValuePair<string, Module[]> category in Manager.modules)
            {
                if (category.Key == "Temporary Category" || HideCategoryFromArraylist(category.Key)
                    || (hideMacros && category.Key.Contains("Macro"))) continue;

                foreach (Module button in category.Value)
                {
                    try
                    {
                        if (button == null || !button.enabled || button.hideFromArraylist || button.label) continue;

                        string buttonText = button.RenderName;
                        if (inputTextColor != "green")
                            buttonText = buttonText.Replace(" <color=grey>[</color><color=green>", " <color=grey>[</color><color=" + inputTextColor + ">");

                        buttonText = FixTMProTags(buttonText);
                        buttonText = FollowMenuSettings(buttonText);
                        listLines.Lines.Add(buttonText);
                    }
                    catch (Exception swallowed) { Logs.Debug(swallowed); }
                }
            }

            string[] sortedMods = listLines.Sort(arraylist);

            var modListText = new System.Text.StringBuilder();
            for (int i = 0; i < sortedMods.Length; i++)
            {
                if (advancedArraylist)
                    modListText.Append(Libraries.Interface.Notifications.AdvancedArraylistLine(sortedMods[i], i, flipArraylist)).Append('\n');
                else
                    modListText.Append(sortedMods[i]).Append('\n');
            }

            arraylist.SafeSetText(modListText.ToString());
            arraylist.FadeColor(guiColor);
        }
    }
}
