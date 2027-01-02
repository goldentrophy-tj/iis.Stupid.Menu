/*
 * ii's Stupid Menu  Libraries/Interface/Notifications.cs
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

using iiMenu.Frontend.Classes.Themes;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Frontend.Classes;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Language;
using iiMenu.Modules;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static iiMenu.Extensions.Colors;
using static iiMenu.Extensions.Strings;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Audio.Transcription;

namespace iiMenu.Libraries.Interface
{
    [AddOnStart]
    public class Notifications : MonoBehaviour
    {
        public static Notifications Instance { get; private set; }

        public GameObject canvas;
        private GameObject mainCamera;

        public static string PreviousNotifi;

        public static readonly Dictionary<string, string> information = new Dictionary<string, string>();
        /// <summary>Hex colors for the lines that do not use the theme color.</summary>
        public static readonly Dictionary<string, string> informationColors = new Dictionary<string, string>();

        public static TextMeshProUGUI notificationText;
        public static TextMeshProUGUI arraylistText;
        public static TextMeshProUGUI informationText;

        private bool hasInitialized;
        public static bool noRichText;
        public static bool soundOnError;
        public static bool noPrefix;
        public static bool narrateNotifications;

        public static int NotifiCounter;
        private class NotificationEntry
        {
            public string RawText;
            public string BaseDisplay;
            public int Counter;
            public float ExpireTime;
            public string Key;
        }

        private static readonly List<NotificationEntry> activeNotifications = new List<NotificationEntry>();
        private const int MaxActiveNotifications = 30;
        private const int MaxNotificationsPerSecond = 15;
        private static float notificationWindowEnd;
        private static int notificationsInWindow;

        private void Start()
        {
            Instance = this;
            Logs.Log("Notifications loaded");
        }

        private void OnEnable()
        {
            Canvas.willRenderCanvases += FollowHead;
            Application.onBeforeRender += FollowHead;
        }

        private void OnDisable()
        {
            Canvas.willRenderCanvases -= FollowHead;
            Application.onBeforeRender -= FollowHead;
        }

        private void FollowHead()
        {
            if (canvas == null || mainCamera == null) return;

            Transform head = mainCamera.transform;
            canvas.transform.SetPositionAndRotation(head.TransformPoint(0f, 0f, 1.6f), head.rotation * Quaternion.Euler(0, 90, 0));
            canvas.transform.localScale = Vector3.one * (scaleWithPlayer ? References.Player.scale : 1f);
        }

        private void Init()
        {
            mainCamera = References.MainCamera.gameObject;

            GameObject canvasParent = new GameObject("iiMenu_NotificationParent");
            canvasParent.transform.position = mainCamera.transform.position;

            canvas = new GameObject("Canvas");
            canvas.AddComponent<Canvas>();
            canvas.AddComponent<CanvasScaler>();
            canvas.AddComponent<GraphicRaycaster>();

            Canvas canvasComponent = canvas.GetComponent<Canvas>();
            canvasComponent.enabled = true;
            canvasComponent.renderMode = RenderMode.WorldSpace;
            canvasComponent.worldCamera = mainCamera.GetComponent<Camera>();

            RectTransform canvasRect = canvas.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(5f, 5f);
            canvasRect.position = mainCamera.transform.position;

            canvas.transform.parent = canvasParent.transform;
            canvasRect.localPosition = new Vector3(0f, 0f, 1.6f);
            canvasRect.localScale = Vector3.one;

            Vector3 rotation = canvasRect.rotation.eulerAngles;
            rotation.y = -270f;
            canvasRect.rotation = Quaternion.Euler(rotation);

            notificationText = CreateText(canvas.transform, new Vector3(-1f, -1f, -0.5f),
                new Vector2(450f, 210f), 30, TextAlignmentOptions.BottomLeft);

            arraylistText = CreateText(canvas.transform, new Vector3(-1f, -1f, -0.5f),
                new Vector2(450f, 1000f), 20, TextAlignmentOptions.TopLeft);

            informationText = CreateText(canvas.transform, new Vector3(-1f, -1f, 0.5f),
                new Vector2(450f, 1000f), 30, TextAlignmentOptions.TopRight);

            StartCoroutine(SetShaderAfterInit());
        }

        private TextMeshProUGUI CreateText(Transform parent, Vector3 localPos, Vector2 size, int fontSize, TextAlignmentOptions anchor)
        {
            GameObject textObj = new GameObject { transform = { parent = parent } };
            TextMeshProUGUI text = textObj.AddComponent<TextMeshProUGUI>();

            text.SafeSetText("");
            text.fontSize = fontSize;
            text.SafeSetFont(AgencyFB);
            text.rectTransform.sizeDelta = size;
            text.alignment = anchor;
            text.overflowMode = anchor == TextAlignmentOptions.BottomLeft ? TextOverflowModes.Overflow : TextOverflowModes.Truncate;
            text.rectTransform.localScale = new Vector3(0.00333333333f, 0.00333333333f, 0.33333333f);
            text.rectTransform.localPosition = localPos;

            text.characterSpacing = -9f;

            return text;
        }

        // Bumped when a mod is toggled so each arraylist redraws right away instead of waiting for its timer.
        public static int arraylistVersion;
        private int seenArraylistVersion;
        private float updateArraylistTimer;
        private float updateArraylistColorTimer;
        private float updateInformationTimer;
        private float updateLookTimer;
        private int seenInformation;
        private bool seenLowercase, seenUppercase;
        private bool backdropsShown;
        private readonly SortedLines arraylistLines = new SortedLines();
        private readonly SortedLines informationLines = new SortedLines();
        private (TMP_FontAsset, int, (int, int, int), int, (int, bool, bool, float, Color), (bool, bool, bool), (bool, bool, bool, int)) seenLook;
        private void FixedUpdate()
        {
            try
            {
                if (!hasInitialized && References.MainCamera != null)
                {
                    Init();
                    hasInitialized = true;
                }

                if (canvas == null) return;

                UpdateNotificationExpiry();

                var look = (activeFont, (int)activeFontStyle, (arraylistScale, notificationScale, overlayScale), (int)MenuRetroTheme.Active,
                    (characterDistance, redactText, outlineText, textOutlineAmount, outlineColor), (underlineText, smallCapsText, strikethroughText),
                    (disableNotifications, flipNotifications, flipArraylist, arraylistVersion));
                if (Time.time > updateLookTimer || !look.Equals(seenLook))
                {
                    updateLookTimer = Time.time + 0.5f;
                    seenLook = look;
                    ApplyLook();
                }

                UpdateBackdrops();

                if (information.Count > 0)
                {
                    if (Time.time > updateInformationTimer || information.Count != seenInformation)
                    {
                        updateInformationTimer = Time.time + 0.1f;
                        seenInformation = information.Count;

                        Color targetColor = Manager.GetIndex("Button GUI Colors").enabled ? buttonColors[swapButtonColors ? 0 : 1].GetCurrentColor() : Manager.GetIndex("Swap GUI Colors").enabled ? buttonColors[1].GetCurrentColor() : backgroundColor.GetCurrentColor();
                        string keyColor = ColorToHex(targetColor);
                        string valueColor = ColorToHex(textColors[1].GetColor(0));

                        informationLines.Lines.Clear();
                        foreach (KeyValuePair<string, string> item in information)
                            informationLines.Lines.Add($"<color=#{(informationColors.TryGetValue(item.Key, out string ownColor) ? ownColor : keyColor)}>{item.Key}</color> <color=#{valueColor}>{item.Value}</color>");

                        informationText.SafeSetText(InCase(string.Join("\n", informationLines.Sort(informationText))));
                        informationText.color = Color.white;
                    }
                }
                else if (seenInformation != 0 || !informationText.text.IsNullOrEmpty())
                {
                    seenInformation = 0;
                    informationText.SafeSetText("");
                }

                if (showEnabledModsVR)
                {
                    if (Time.time > updateArraylistTimer || seenArraylistVersion != arraylistVersion)
                    {
                        seenArraylistVersion = arraylistVersion;
                        updateArraylistTimer = Time.time + (advancedArraylist ? 0.1f : 0.5f);
                        arraylistLines.Lines.Clear();
                        Module[] temporary = Manager.modules["Temporary Category"];
                        foreach (KeyValuePair<string, Module[]> categoryEntry in Manager.modules)
                        {
                            if (HideCategoryFromArraylist(categoryEntry.Key))
                                continue;
                            Module[] buttonList = categoryEntry.Value;
                            foreach (Module button in buttonList)
                            {
                                try
                                {
                                    if (button == null || !button.enabled || button.hideFromArraylist || temporary.Contains(button))
                                        continue;

                                    string buttonText = button.RenderName;

                                    if (inputTextColor != "green")
                                        buttonText = buttonText.Replace(" <color=grey>[</color><color=green>", " <color=grey>[</color><color=" + inputTextColor + ">");

                                    buttonText = FixTMProTags(buttonText);
                                    buttonText = FollowMenuSettings(buttonText);
                                    arraylistLines.Lines.Add(buttonText);
                                }
                                catch (Exception swallowed) { Logs.Debug(swallowed); }
                            }
                        }

                        string[] sortedMods = arraylistLines.Sort(arraylistText);

                        var sb = new System.Text.StringBuilder();
                        for (int i = 0; i < sortedMods.Length; i++)
                        {
                            if (advancedArraylist)
                                sb.Append(AdvancedArraylistLine(sortedMods[i], i, flipArraylist)).Append('\n');
                            else
                                sb.Append(sortedMods[i]).Append('\n');
                        }
                        arraylistText.SafeSetText(InCase(sb.ToString()));
                    }

                    // The gradient on the arraylist followed the (slower) list-rebuild cadence above;
                    // give it its own ~0.1s timer so the color itself always looks smooth.
                    if (Time.time > updateArraylistColorTimer || arraylistText.havePropertiesChanged)
                    {
                        updateArraylistColorTimer = Time.time + 0.1f;
                        // The advanced rows color themselves, and a tint on the text would also tint their bars and backings
                        arraylistText.FadeColor(advancedArraylist ? Color.white : Manager.GetIndex("Button GUI Colors").enabled ? buttonColors[swapButtonColors ? 0 : 1].GetCurrentColor() : Manager.GetIndex("Swap GUI Colors").enabled ? textColors[1].GetColor(0) : backgroundColor.GetCurrentColor());
                    }
                }
                else if (!arraylistText.text.IsNullOrEmpty())
                    arraylistText.SafeSetText("");

                if (seenLowercase != lowercaseMode || seenUppercase != uppercaseMode)
                {
                    seenLowercase = lowercaseMode;
                    seenUppercase = uppercaseMode;

                    foreach (TextMeshProUGUI text in new[] { arraylistText, notificationText, informationText })
                        if (!text.text.IsNullOrEmpty())
                            text.SafeSetText(InCase(text.text));
                }
            }
            catch (Exception e) { Logs.Log(e); }
        }

        private void ApplyLook()
        {
            canvas.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;

            try
            {
                arraylistText.SafeSetFont(activeFont);
                arraylistText.SafeSetFontStyle(LookStyle());
                arraylistText.SafeSetFontSize(arraylistScale);
                arraylistText.Chams();

                notificationText.SafeSetFont(activeFont);
                notificationText.SafeSetFontStyle(LookStyle());
                notificationText.SafeSetFontSize(notificationScale);
                notificationText.rectTransform.localPosition = new Vector3(-1f, disableNotifications ? -100f : -1f, flipNotifications ? 0.5f : -0.5f);
                notificationText.alignment = flipNotifications ? TextAlignmentOptions.BottomRight : TextAlignmentOptions.BottomLeft;
                notificationText.Chams();

                informationText.SafeSetFont(activeFont);
                informationText.SafeSetFontStyle(LookStyle());
                informationText.SafeSetFontSize(overlayScale);
                informationText.Chams();

                FollowMenuSettings(arraylistText);
                FollowMenuSettings(notificationText);
                FollowMenuSettings(informationText);
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            arraylistText.rectTransform.localPosition = new Vector3(-1f, -1f, flipArraylist ? 0.5f : -0.5f);
            arraylistText.alignment = flipArraylist ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;

            informationText.rectTransform.localPosition = new Vector3(-1f, -1f, flipArraylist ? -0.5f : 0.5f);
            informationText.alignment = flipArraylist ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.TopRight;

            canvas.layer = Manager.GetIndex("Hide Notifications on Camera").enabled ? 19 : 0;
        }

        // The style FollowMenuSettings ends up with, so the text is not laid out again for a style that is replaced right after
        private static FontStyles LookStyle()
        {
            FontStyles style = activeFontStyle & ~(FontStyles.Underline | FontStyles.SmallCaps | FontStyles.Strikethrough);
            if (MenuRetroTheme.IsPixelStyle(MenuRetroTheme.Active)) style &= ~FontStyles.Italic;
            if (underlineText) style |= FontStyles.Underline;
            if (smallCapsText) style |= FontStyles.SmallCaps;
            if (strikethroughText) style |= FontStyles.Strikethrough;
            return style;
        }

        private void UpdateBackdrops()
        {
            bool any = arraylistBackground || notificationBackground || infoBackground;
            if (!any && !backdropsShown) return;
            backdropsShown = any;

            try
            {
                Color backdropColor = Color.Lerp(Color.black, backgroundColor.GetCurrentColor(), 0.18f);
                backdropColor.a = 0.85f;
                Color borderColor = Color.Lerp(backgroundColor.GetCurrentColor(), Color.white, 0.3f);
                arraylistText.SetBackdrop(arraylistBackground, backdropColor, borderColor);
                notificationText.SetBackdrop(notificationBackground, backdropColor, borderColor);
                informationText.SetBackdrop(infoBackground, backdropColor, borderColor);
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        private static string InCase(string text)
        {
            if (lowercaseMode) text = text.ToLower();
            if (uppercaseMode) text = text.ToUpper();
            return text;
        }

        public static string AdvancedArraylistLine(string text, int index, bool flip)
        {
            string bar = $"<mark=#{ColorToHex(buttonColors[1].GetCurrentColor(index * -0.1f))}> </mark>";

            const string hidden = "<color=#00000000>.</color>";
            string body = $"<mark=#000000B3> <color=#{ColorToHex(textColors[1].GetCurrentColor())}>{text}</color> {hidden}</mark>";

            return flip ? body + bar : bar + body;
        }

        public static void Send(string notificationText, int clearTime = -1)
        {
            if (clearTime < 0)
                clearTime = notificationDecayTime;

            if (disableNotifications && !Manager.GetIndex("Conduct Notifications").enabled) return;

            // Anything a remote player can trigger ends up here, so a flood is dropped instead of drawn, played and narrated
            if (Time.unscaledTime >= notificationWindowEnd)
            {
                notificationWindowEnd = Time.unscaledTime + 1f;
                notificationsInWindow = 0;
            }
            if (++notificationsInWindow > MaxNotificationsPerSecond) return;

            try
            {
                if (translate)
                {
                    if (Translations.translateCache.ContainsKey(notificationText))
                        notificationText = Translations.TranslateText(notificationText);
                    else
                    {
                        Translations.TranslateText(notificationText, delegate { Send(notificationText, clearTime); });
                        return;
                    }
                }

                if (/*notificationSoundIndex != 0 && */(!soundOnError || notificationText.Contains("<color=red>ERROR</color>")) && Time.time > timeMenuStarted + 5f)
                    Sounds.Play(Sounds.DefaultSounds["Notification"], action: clip => Sounds.Play2DAudio(clip, buttonClickVolume / 10f), vibrate: false);

                if (inputTextColor != "green")
                    notificationText = notificationText.Replace("<color=green>", "<color=" + inputTextColor + ">");

                notificationText = FixTMProTags(notificationText);

                if (hideBrackets)
                    notificationText = notificationText.Replace("[", "").Replace("]", "");

                notificationText = notificationText.TrimEnd('\n', '\r');

                float expireTime = Time.time + (clearTime / 1000f);
                NotificationEntry lastEntry = activeNotifications.Count > 0 ? activeNotifications[^1] : null;

                if (lastEntry != null && PreviousNotifi == notificationText && stackNotifications)
                {
                    lastEntry.Counter++;
                    lastEntry.ExpireTime = expireTime;
                    NotifiCounter = lastEntry.Counter;
                }
                else
                {
                    NotifiCounter = 0;
                    PreviousNotifi = notificationText;

                    if (activeNotifications.Count >= MaxActiveNotifications)
                        activeNotifications.RemoveAt(0);

                    activeNotifications.Add(new NotificationEntry
                    {
                        RawText = notificationText,
                        BaseDisplay = notificationText,
                        Counter = 0,
                        ExpireTime = expireTime
                    });
                }

                RebuildNotificationText();

                if (narrateNotifications)
                    NarrateText(NoRichtextTags(noPrefix ? RemovePrefix(notificationText) : notificationText));
            }
            catch (Exception e)
            {
                Logs.LogError($"Notification failed.\nNotification: {notificationText}\nException: {e.Message}");
            }
        }

        public static void SendFormat(string color, string tag, string message, int clearTime = -1) =>
            Send($"{tag.FormatTag(color)} {message}", clearTime);

        public static void SendTip(string message)
        {
            if (!disableTips)
                SendFormat("yellow", "TIP", message, Mathf.Max(notificationDecayTime, 8000));
        }

        public static void PlayNotificationSound() =>
            Sounds.Play(Sounds.DefaultSounds["Notification"], action: clip => Sounds.Play2DAudio(clip, buttonClickVolume / 10f), vibrate: false);

        private static string pinnedText;

        // A line that stays under the other notifications until it is set to null
        public static void SetPinned(string text)
        {
            if (text != null)
                text = Style(text);

            if (pinnedText == text || notificationText == null)
                return;

            pinnedText = text;
            RebuildNotificationText();
        }

        private static string Style(string text)
        {
            if (inputTextColor != "green")
                text = text.Replace("<color=green>", "<color=" + inputTextColor + ">");

            text = FixTMProTags(text);

            return hideBrackets ? text.Replace("[", "").Replace("]", "") : text;
        }

        // For text that keeps changing, like live dictation: replaces the line with the same key, silently
        public static void SendLive(string key, string text)
        {
            if (disableNotifications || notificationText == null) return;

            text = Style(text);
            activeNotifications.RemoveAll(entry => entry.Key == key);
            activeNotifications.Add(new NotificationEntry
            {
                Key = key,
                RawText = text,
                BaseDisplay = text,
                ExpireTime = Time.time + Mathf.Max(notificationDecayTime, 3000) / 1000f
            });

            RebuildNotificationText();
        }

        public static void Clear()
        {
            activeNotifications.Clear();
            RebuildNotificationText();
        }

        public static void ClearPastNotifications(int amount)
        {
            if (activeNotifications.Count == 0)
                return;

            int removeCount = Math.Min(amount, activeNotifications.Count);
            activeNotifications.RemoveRange(0, removeCount);
            RebuildNotificationText();
        }

        private static void UpdateNotificationExpiry()
        {
            if (activeNotifications.Count == 0)
                return;

            bool changed = false;
            for (int i = activeNotifications.Count - 1; i >= 0; i--)
            {
                if (Time.time >= activeNotifications[i].ExpireTime)
                {
                    activeNotifications.RemoveAt(i);
                    changed = true;
                }
            }

            if (changed)
                RebuildNotificationText();
        }

        private static void RebuildNotificationText()
        {
            List<string> lines = new List<string>(activeNotifications.Count);
            foreach (NotificationEntry entry in activeNotifications)
            {
                lines.Add(entry.Counter > 0
                    ? $"{entry.BaseDisplay} <color=grey>(x{entry.Counter + 1})</color>"
                    : entry.BaseDisplay);
            }

            if (pinnedText != null)
                lines.Add(pinnedText);

            string combined = string.Join(Environment.NewLine, lines);

            if (noRichText)
                combined = NoRichtextTags(combined);

            notificationText.SafeSetText(InCase(combined));
            notificationText.richText = !noRichText;
        }

        private IEnumerator SetShaderAfterInit()
        {
            yield return null; yield return null; yield return null; yield return null; yield return null;

            notificationText.Chams();
            arraylistText.Chams();
            informationText.Chams();
        }

        private static readonly System.Text.RegularExpressions.Regex PrefixRegex =
            new System.Text.RegularExpressions.Regex(@"^<color=grey>\[</color><color=[^>]+>.*?</color><color=grey>\]</color> ", System.Text.RegularExpressions.RegexOptions.Compiled);

        private static string RemovePrefix(string text)
        {
            return string.IsNullOrEmpty(text) ? text : PrefixRegex.Replace(text, "");
        }

        public static void RoomJoined(string room)
        {
            if (!Frontend.Settings.disableRoomNotifications)
                SendFormat("blue", "JOIN ROOM", $"Room Code: {Libraries.Networking.Rooms.DisplayRoomName(room)}");
        }

        public static void RoomLeft(string room)
        {
            if (Frontend.Settings.clearNotificationsOnDisconnect)
                Clear();

            if (!Frontend.Settings.disableRoomNotifications)
                SendFormat("blue", "LEAVE ROOM", $"Room Code: {Libraries.Networking.Rooms.DisplayRoomName(room)}");
        }

        public static void MasterClientSwitched()
        {
            if (iiMenu.Core.Networking.IsMasterClient)
                SendFormat("purple", "MASTER", "You are now master client.");
        }

        public static void PlayerJoined(NetPlayer player)
        {
            if (player != iiMenu.Core.Networking.LocalPlayer && !Frontend.Settings.disablePlayerNotifications)
                SendFormat("green", "JOIN", $"Name: {Extensions.Players.CleanPlayerName(player.NickName)}");
        }

        public static void PlayerLeft(NetPlayer player)
        {
            if (player != iiMenu.Core.Networking.LocalPlayer && !Frontend.Settings.disablePlayerNotifications)
                SendFormat("red", "LEAVE", $"Name: {Extensions.Players.CleanPlayerName(player.NickName)}");
        }
    }

    public static class TextFade
    {
        // Setting TMP's color lays the whole text out again, so a fade only rewrites the vertex colors of the characters that use it
        public static void FadeColor(this TMP_Text tmp, Color color)
        {
            if (tmp == null) return;
            if (!TryFade(tmp, color))
                tmp.color = color;
        }

        public static void FadeColor(this Graphic graphic, Color color)
        {
            if (graphic is TMP_Text tmp)
                tmp.FadeColor(color);
            else
                graphic.color = color;
        }

        private static bool TryFade(TMP_Text tmp, Color32 color)
        {
            if (tmp.havePropertiesChanged || tmp.enableVertexGradient || tmp.overrideColorTags || !tmp.isActiveAndEnabled) return false;

            Color32 laidOut = tmp.color;
            if (laidOut.a != color.a) return false;

            TMP_TextInfo info = tmp.textInfo;
            if (info == null) return false;

            TMP_CharacterInfo[] characters = info.characterInfo;
            int count = Mathf.Min(info.characterCount, characters.Length);
            string text = null;
            int read = 0, tagged = 0;
            bool painted = false;
            for (int i = 0; i < count; i++)
            {
                ref TMP_CharacterInfo character = ref characters[i];
                if ((character.style & (FontStyles.Underline | FontStyles.Strikethrough)) != 0 || character.elementType != TMP_TextElementType.Character) return false;
                if (!character.isVisible || !Same(character.color, laidOut)) continue;

                Color32[] colors = info.meshInfo[character.materialReferenceIndex].colors32;
                int vertex = character.vertexIndex;
                if (!painted && Same(colors[vertex], color)) return true;

                // A tag with exactly this color can not be told apart, unless it is read from the text
                text ??= tmp.richText ? tmp.text : "";
                for (; read < character.index && read < text.Length; read++)
                {
                    if (text[read] != '<') continue;
                    if (string.CompareOrdinal(text, read, "<color=", 0, 7) == 0 || string.CompareOrdinal(text, read, "<#", 0, 2) == 0) tagged++;
                    else if (tagged > 0 && string.CompareOrdinal(text, read, "</color>", 0, 8) == 0) tagged--;
                }
                if (tagged > 0) return false;

                colors[vertex] = colors[vertex + 1] = colors[vertex + 2] = colors[vertex + 3] = color;
                painted = true;
            }

            if (painted)
                tmp.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
            return true;
        }

        private static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
    }

    // Lines sorted from wide to narrow. They are only measured and sorted again when they or the font changed
    internal sealed class SortedLines
    {
        public readonly List<string> Lines = new List<string>();
        private readonly List<string> seen = new List<string>();
        private readonly Dictionary<string, float> widths = new Dictionary<string, float>();
        private string[] sorted = new string[0];
        private (TMP_FontAsset, int, float, float) font;

        public string[] Sort(TMP_Text text)
        {
            var current = (text.font, (int)text.fontStyle, text.fontSize, text.characterSpacing);
            bool sameFont = current.Equals(font);
            if (sameFont && Lines.SequenceEqual(seen))
                return sorted;

            if (!sameFont || widths.Count > 500)
                widths.Clear();
            font = current;
            seen.Clear();
            seen.AddRange(Lines);

            return sorted = Lines
                .Select(line => (text: line, width: Width(text, NoRichtextTags(line))))
                .OrderByDescending(t => t.width)
                .Select(t => t.text)
                .ToArray();
        }

        private float Width(TMP_Text text, string line)
        {
            if (!widths.TryGetValue(line, out float width))
            {
                widths[line] = width = text.GetPreferredValues(line).x;
                // Measuring overwrites the character info of the text
                text.havePropertiesChanged = true;
            }
            return width;
        }
    }
}
