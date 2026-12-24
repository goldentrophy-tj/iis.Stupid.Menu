/*
 * ii's Stupid Menu  Libraries/Interface/Notifications.cs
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

using iiMenu.Core;
using iiMenu.Extensions;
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
        private void FixedUpdate()
        {
            try
            {
                if (!hasInitialized && References.MainCamera != null)
                {
                    Init();
                    hasInitialized = true;
                }

                canvas.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;

                canvas.transform.position = mainCamera.transform.TransformPoint(0f, 0f, 1.6f);
                canvas.transform.rotation = mainCamera.transform.rotation * Quaternion.Euler(0, 90, 0);
                canvas.transform.localScale = Vector3.one * (scaleWithPlayer ? References.Player.scale : 1f);

                UpdateNotificationExpiry();

                try
                {
                    arraylistText.SafeSetFont(activeFont);
                    arraylistText.SafeSetFontStyle(activeFontStyle);
                    arraylistText.SafeSetFontSize(arraylistScale);
                    arraylistText.Chams();

                    notificationText.SafeSetFont(activeFont);
                    notificationText.SafeSetFontStyle(activeFontStyle);
                    notificationText.SafeSetFontSize(notificationScale);
                    notificationText.rectTransform.localPosition = new Vector3(-1f, disableNotifications ? -100f : -1f, flipNotifications ? 0.5f : -0.5f);
                    notificationText.alignment = flipNotifications ? TextAlignmentOptions.BottomRight : TextAlignmentOptions.BottomLeft;
                    notificationText.Chams();

                    informationText.SafeSetFont(activeFont);
                    informationText.SafeSetFontStyle(activeFontStyle);
                    informationText.SafeSetFontSize(overlayScale);
                    informationText.Chams();

                    FollowMenuSettings(arraylistText);
                    FollowMenuSettings(notificationText);
                    FollowMenuSettings(informationText);

                    Color backdropColor = Color.Lerp(Color.black, backgroundColor.GetCurrentColor(), 0.18f);
                    backdropColor.a = 0.85f;
                    Color borderColor = Color.Lerp(backgroundColor.GetCurrentColor(), Color.white, 0.3f);
                    arraylistText.SetBackdrop(arraylistBackground, backdropColor, borderColor);
                    notificationText.SetBackdrop(notificationBackground, backdropColor, borderColor);
                    informationText.SetBackdrop(infoBackground, backdropColor, borderColor);
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }

                arraylistText.rectTransform.localPosition = new Vector3(-1f, -1f, flipArraylist ? 0.5f : -0.5f);
                arraylistText.alignment = flipArraylist ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;

                informationText.rectTransform.localPosition = new Vector3(-1f, -1f, flipArraylist ? -0.5f : 0.5f);
                informationText.alignment = flipArraylist ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.TopRight;

                if (information.Count > 0)
                {
                    Color targetColor = Manager.GetIndex("Button GUI Colors").enabled ? buttonColors[swapButtonColors ? 0 : 1].GetCurrentColor() : Manager.GetIndex("Swap GUI Colors").enabled ? buttonColors[1].GetCurrentColor() : backgroundColor.GetCurrentColor();

                    List<string> statsLines = information
                        .Select(item => $"<color=#{ColorToHex(targetColor)}>{item.Key}</color> <color=#{ColorToHex(textColors[1].GetColor(0))}>{item.Value}</color>")
                        .Select(line => (text: line, width: informationText.GetPreferredValues(NoRichtextTags(line)).x))
                        .OrderByDescending(t => t.width)
                        .Select(t => t.text)
                        .ToList();

                    informationText.SafeSetText(string.Join("\n", statsLines));
                    informationText.color = Color.white;
                }
                else if (!informationText.text.IsNullOrEmpty())
                    informationText.SafeSetText("");

                if (showEnabledModsVR)
                {
                    if (Time.time > updateArraylistTimer || seenArraylistVersion != arraylistVersion)
                    {
                        seenArraylistVersion = arraylistVersion;
                        updateArraylistTimer = Time.time + (advancedArraylist ? 0.1f : 0.5f);
                        List<string> enabledMods = new List<string>();
                        foreach (KeyValuePair<string, Module[]> categoryEntry in Manager.modules)
                        {
                            if (HideCategoryFromArraylist(categoryEntry.Key))
                                continue;
                            Module[] buttonList = categoryEntry.Value;
                            foreach (Module button in buttonList)
                            {
                                try
                                {
                                    if (Manager.modules["Temporary Category"].Contains(button) || button.hideFromArraylist)
                                        continue;

                                    if (!button.enabled) continue;
                                    string buttonText = button.RenderName;

                                    if (inputTextColor != "green")
                                        buttonText = buttonText.Replace(" <color=grey>[</color><color=green>", " <color=grey>[</color><color=" + inputTextColor + ">");

                                    buttonText = FixTMProTags(buttonText);
                                    buttonText = FollowMenuSettings(buttonText);
                                    enabledMods.Add(buttonText);
                                }
                                catch (Exception swallowed) { Logs.Debug(swallowed); }
                            }
                        }

                        string[] sortedMods = enabledMods
                            .Select(s => (text: s, width: arraylistText.GetPreferredValues(NoRichtextTags(s)).x))
                            .OrderByDescending(t => t.width)
                            .Select(t => t.text)
                            .ToArray();

                        var sb = new System.Text.StringBuilder();
                        for (int i = 0; i < sortedMods.Length; i++)
                        {
                            if (advancedArraylist)
                                sb.Append(AdvancedArraylistLine(sortedMods[i], i, flipArraylist)).Append('\n');
                            else
                                sb.Append(sortedMods[i]).Append('\n');
                        }
                        arraylistText.SafeSetText(sb.ToString());
                    }

                    // The gradient on the arraylist followed the (slower) list-rebuild cadence above;
                    // give it its own ~0.1s timer so the color itself always looks smooth.
                    if (Time.time > updateArraylistColorTimer)
                    {
                        updateArraylistColorTimer = Time.time + 0.1f;
                        // The advanced rows color themselves, and a tint on the text would also tint their bars and backings
                        arraylistText.color = advancedArraylist ? Color.white : Manager.GetIndex("Button GUI Colors").enabled ? buttonColors[swapButtonColors ? 0 : 1].GetCurrentColor() : Manager.GetIndex("Swap GUI Colors").enabled ? textColors[1].GetColor(0) : backgroundColor.GetCurrentColor();
                    }
                }
                else if (!arraylistText.text.IsNullOrEmpty())
                    arraylistText.SafeSetText("");

                if (lowercaseMode)
                {
                    if (!arraylistText.text.IsNullOrEmpty())
                        arraylistText.SafeSetText(arraylistText.text.ToLower());

                    if (!notificationText.text.IsNullOrEmpty())
                        notificationText.SafeSetText(notificationText.text.ToLower());

                    if (!informationText.text.IsNullOrEmpty())
                        informationText.SafeSetText(informationText.text.ToLower());
                }

                if (uppercaseMode)
                {
                    if (!arraylistText.text.IsNullOrEmpty())
                        arraylistText.SafeSetText(arraylistText.text.ToUpper());

                    if (!notificationText.text.IsNullOrEmpty())
                        notificationText.SafeSetText(notificationText.text.ToUpper());

                    if (!informationText.text.IsNullOrEmpty())
                        informationText.SafeSetText(informationText.text.ToUpper());
                }

                canvas.layer = Manager.GetIndex("Hide Notifications on Camera").enabled ? 19 : 0;
            }
            catch (Exception e) { Logs.Log(e); }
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

                if (lowercaseMode)
                    Notifications.notificationText.SafeSetText(Notifications.notificationText.text.ToLower());

                if (uppercaseMode)
                    Notifications.notificationText.SafeSetText(Notifications.notificationText.text.ToUpper());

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

            notificationText.SafeSetText(combined);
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
}
