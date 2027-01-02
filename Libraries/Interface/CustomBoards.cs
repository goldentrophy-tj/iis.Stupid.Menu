/*
 * ii's Stupid Menu  Libraries/Interface/CustomBoards.cs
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

using GorillaNetworking;
using iiMenu.Core;
using iiMenu.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Extensions.Strings;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Libraries.Interface
{
    [AddOnStart]
    public class CustomBoards : MonoBehaviour
    {
        public static CustomBoards instance;
        public void Awake()
        {
            instance = this;
            SceneManager.sceneUnloaded += SceneUnloaded;
        }

        private static bool _customBoardsEnabled = true;
        public static bool CustomBoardsEnabled
        {
            get => _customBoardsEnabled;
            set
            {
                _customBoardsEnabled = value;

                if (value)
                {
                    instance.ReloadBoards();
                    instance.motdTitle.SetActive(true);
                    instance.motdText.SetActive(true);

                    GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/motdBodyText")?.SetActive(false);
                    GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/motdHeadingText")?.SetActive(false);
                }
                else
                {
                    instance.RestoreBoards();

                    instance.motdTitle.SetActive(false);
                    instance.motdText.SetActive(false);
                    instance.RestoreChangelogBoard();

                    GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/motdHeadingText")?.SetActive(true);
                    GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/motdBodyText")?.SetActive(true);
                }
            }
        }

        private static readonly Dictionary<TextMeshPro, float> characterDistanceArchive = new Dictionary<TextMeshPro, float>();

        private static bool _customBoardFonts;
        public static bool CustomBoardFonts
        {
            get => _customBoardFonts;
            set
            {
                if (!value && _customBoardFonts)
                {
                    foreach (TextMeshPro txt in instance.textMeshPro)
                    {
                        if (txt == null) continue;

                        SetStockLocalizer(txt, true);
                        if (!txt.isActiveAndEnabled) continue;

                        txt.SafeSetFont(instance.archiveGorillaTagFont);
                        txt.SafeSetFontStyle(FontStyles.Normal);

                        if (characterDistanceArchive.TryGetValue(txt, out float charDistance))
                            txt.characterSpacing = charDistance;
                    }

                    characterDistanceArchive.Clear();
                }

                _customBoardFonts = value;
            }
        }

        private static void SetStockLocalizer(TextMeshPro text, bool enabled)
        {
            LocalizedText localized = text.GetComponent<LocalizedText>();
            if (localized != null && localized.enabled != enabled)
                localized.enabled = enabled;
        }

        public static bool CustomBoardTextEnabled = true;
        private static Material _boardMaterial = new Material(GameObj.FindShader("GorillaTag/UberShader"));
        public static Material BoardMaterial
        {
            get => _boardMaterial;
            set
            {
                if (value == null)
                    value = new Material(GameObj.FindShader("GorillaTag/UberShader"));

                _boardMaterial = value;
                instance.ReloadBoards();
            }
        }

        #region Game Boards
        public static bool motdTextDirty = true;
        public static string motdTemplate = "You are using build {0}. This menu was created by iiDk (@crimsoncauldron) on Discord. " +
            "This menu is completely free and open sourced, if you paid for this menu you have been scammed. " +
            "There are a total of <b>{1}</b> mods on this menu. " +
            "<color=red>I, iiDk, am not responsible for any bans using this menu.</color> " +
            "If you get banned while using this, it's your responsibility." +
            "\n\nCurrent menu status: <b>Loading...</b> - {4} users online" +
            "\nMade with <3 by the community." +
            "\n\n<alpha=128>{2} {0} {3}<alpha=255>";

        public GameObject motdTitle;
        public GameObject motdText;

        public static string changelogTemplate;
        public static bool changelogDirty = true;
        public static bool changelogChecked;

        public GameObject changelogTitle;
        public GameObject changelogText;
        private string cachedChangelog;
        private string cachedChangelogTitle;
        private bool changelogShown;
        private float nextChangelogPass;
        private TMP_FontAsset changelogFont;
        private FontStyles changelogFontStyle;
        private bool changelogTextEnabled;
        private bool changelogUppercase, changelogLowercase;
        private TextMeshPro changelogTitleText, changelogBodyText;

        private const string CodeOfConductHeading = "Environment Objects/LocalObjects_Prefab/TreeRoom/CodeOfConductHeadingText";
        private const string CodeOfConductBody = "Environment Objects/LocalObjects_Prefab/TreeRoom/COCBodyText_TitleData";

        private const string WelcomeHeading = "Environment Objects/LocalObjects_Prefab/TreeRoom/WelcomeToGorilllaTagHeadingText";
        private const string WelcomeBody = "Environment Objects/LocalObjects_Prefab/TreeRoom/HeadOutside";

        private static void SetBoardTextsActive(bool active)
        {
            GetObject(CodeOfConductHeading)?.SetActive(active);
            GetObject(CodeOfConductBody)?.SetActive(active);
            GetObject(WelcomeHeading)?.SetActive(active);
            GetObject(WelcomeBody)?.SetActive(active);
        }

        private static string RenderDiff(string diff)
        {
            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            foreach (string raw in diff.Replace("\r", "").Split('\n'))
            {
                string line = raw.TrimEnd();
                if (line.StartsWith("```"))
                    continue;

                if (line.StartsWith("+"))
                    builder.Append("<color=#4ade80>").Append(line).Append("</color>");
                else if (line.StartsWith("-"))
                    builder.Append("<color=#f87171>").Append(line).Append("</color>");
                else
                    builder.Append(line);

                builder.Append('\n');
            }

            return builder.ToString().TrimEnd('\n');
        }

        private GameObject CloneBoardText(string path)
        {
            GameObject original = GetObject(path);
            if (original == null)
                return null;

            GameObject clone = Instantiate(original, original.transform.parent);
            PlayFabTitleDataTextDisplay display = clone.GetComponent<PlayFabTitleDataTextDisplay>();
            if (display != null)
                display.enabled = false;

            // The game's LocalizedText puts the stock font, spacing and text back whenever it refreshes
            foreach (LocalizedText localized in clone.GetComponentsInChildren<LocalizedText>(true))
            {
                localized.enabled = false;
                Destroy(localized);
            }

            return clone;
        }

        private static void MatchBoardText(TextMeshPro target, TextMeshPro source, bool tall)
        {
            Transform t = target.transform;
            Transform o = source.transform;
            t.SetPositionAndRotation(o.position, o.rotation);
            t.localScale = o.localScale;

            RectTransform targetRect = target.rectTransform;
            RectTransform sourceRect = source.rectTransform;
            targetRect.pivot = sourceRect.pivot;
            targetRect.sizeDelta = sourceRect.sizeDelta;

            target.alignment = source.alignment;
            target.enableAutoSizing = true;
            target.fontSizeMin = 0f;
            target.fontSizeMax = source.fontSize;
            target.margin = tall ? new Vector4(source.margin.x, source.margin.y, source.margin.z, 40f) : source.margin;
            if (!tall)
                target.textWrappingMode = TextWrappingModes.NoWrap;
        }

        private void PlaceChangelogTexts(TextMeshPro title, TextMeshPro body)
        {
            TextMeshPro heading = GetObject(WelcomeHeading)?.GetComponent<TextMeshPro>();
            TextMeshPro description = GetObject(WelcomeBody)?.GetComponent<TextMeshPro>();
            if (heading == null || description == null)
                return;

            MatchBoardText(title, heading, false);
            MatchBoardText(body, description, true);
        }

        private void ApplyChangelogFont(TextMeshPro text)
        {
            if (boardStyleChanged)
                text.SafeSetFontStyle(activeFontStyle);
            text.SafeSetFont(activeFont);
            FollowMenuSettings(text, -4f);
        }

        private void RestoreChangelogBoard()
        {
            if (!changelogShown)
                return;

            changelogShown = false;
            changelogTitle?.SetActive(false);
            changelogText?.SetActive(false);
            SetBoardTextsActive(true);
        }

        private void UpdateChangelogBoard()
        {
            bool show = CustomBoardsEnabled && (!string.IsNullOrEmpty(changelogTemplate) || !changelogChecked);
            if (!show)
            {
                RestoreChangelogBoard();
                return;
            }

            if (changelogTitle == null && boardPass)
            {
                boardStyleChanged = true;
                changelogTitle = CloneBoardText(CodeOfConductHeading);
                changelogTitleText = changelogTitle != null ? changelogTitle.GetComponent<TextMeshPro>() : null;
            }

            if (changelogText == null && boardPass)
            {
                boardStyleChanged = true;
                changelogText = CloneBoardText(CodeOfConductBody);
                changelogBodyText = changelogText != null ? changelogText.GetComponent<TextMeshPro>() : null;
            }

            if (changelogTitle == null || changelogText == null)
                return;

            if (!changelogShown || Time.unscaledTime >= nextChangelogPass)
            {
                nextChangelogPass = Time.unscaledTime + 1f;
                SetBoardTextsActive(false);
                changelogTitle.SetActive(true);
                changelogText.SetActive(true);
            }

            Color changelogColor = CustomBoardTextEnabled ? textColors[0].GetCurrentColor() : Color.white;
            changelogTitleText.SafeSetColor(changelogColor);
            changelogBodyText.SafeSetColor(changelogColor);

            bool styleChanged = changelogFont != activeFont || changelogFontStyle != activeFontStyle || changelogTextEnabled != CustomBoardTextEnabled || changelogUppercase != Frontend.Keyboard.uppercaseMode || changelogLowercase != Frontend.Keyboard.lowercaseMode;
            if (changelogShown && !changelogDirty && !styleChanged)
            {
                if (boardPass)
                {
                    ApplyChangelogFont(changelogTitleText);
                    ApplyChangelogFont(changelogBodyText);
                }

                changelogTitleText.SafeSetText(cachedChangelogTitle);
                changelogBodyText.SafeSetText(cachedChangelog);
                return;
            }

            changelogShown = true;
            changelogFont = activeFont;
            changelogFontStyle = activeFontStyle;
            changelogTextEnabled = CustomBoardTextEnabled;
            changelogUppercase = Frontend.Keyboard.uppercaseMode;
            changelogLowercase = Frontend.Keyboard.lowercaseMode;

            TextMeshPro title = changelogTitleText;
            TextMeshPro body = changelogBodyText;

            foreach (TextMeshPro text in new[] { title, body })
            {
                text.richText = true;
                text.color = CustomBoardTextEnabled ? textColors[0].GetCurrentColor() : Color.white;
                ApplyChangelogFont(text);
            }

            PlaceChangelogTexts(title, body);

            if (changelogDirty)
            {
                cachedChangelog = string.IsNullOrEmpty(changelogTemplate) ? "Loading changelogs..." : RenderDiff(changelogTemplate);
                changelogDirty = false;
            }

            cachedChangelogTitle = FollowMenuSettings("Changelog");
            title.SafeSetText(cachedChangelogTitle);
            body.SafeSetText(cachedChangelog);
        }

        private TMP_FontAsset archiveGorillaTagFont;
        private float nextBoardPass;
        private bool boardPass;
        private int boardStyle;
        private bool boardStyleChanged;
        private int activeTexts;

        private TextMeshPro motdHeadingText;
        private TextMeshPro motdBodyText;
        private string cachedMotdHeading;
        private string shownMotdHeading;
        private string cachedMotdBody;
        private bool hasFoundAllBoards;

        public void ReloadBoards()
        {
            hasFoundAllBoards = false;
            nextBoardPass = 0f;
        }

        private static int BoardStyle() =>
            HashCode.Combine(
                HashCode.Combine(activeFont, (int)activeFontStyle, CustomBoardFonts, CustomBoardsEnabled, outlineText, textOutlineAmount, outlineColor),
                HashCode.Combine(Frontend.Keyboard.characterDistance, (int)Frontend.Classes.Themes.MenuRetroTheme.Active, redactText, underlineText, smallCapsText, strikethroughText),
                HashCode.Combine(Frontend.Keyboard.uppercaseMode, Frontend.Keyboard.lowercaseMode, translate));

        private void RebuildMotdText()
        {
            cachedMotdHeading = FollowMenuSettings($"Thanks for using {(doCustomName ? Frontend.Core.FormatMenuName(customMenuName) : menuName)}!");
            cachedMotdBody = FollowMenuSettings(string.Format(motdTemplate, PluginInfo.Version, fullModAmount, PluginInfo.BetaBuild ? "Beta" : "Release", PluginInfo.BuildTimestamp, Backend.ServerData.onlineUsers));
            motdTextDirty = false;
            shownMotdHeading = FollowMenuSettings(cachedMotdHeading);
        }

        public void Update()
        {
            int style = BoardStyle();
            boardStyleChanged = style != boardStyle;
            boardPass = boardStyleChanged || Time.unscaledTime >= nextBoardPass;
            if (boardPass)
            {
                boardStyle = style;
                nextBoardPass = Time.unscaledTime + 0.25f;
            }

            if (!hasFoundAllBoards && boardPass)
            {
                try
                {
                    foreach (GorillaNetworkJoinTrigger joinTrigger in ManagerRegistry.PhotonNetworkController.allJoinTriggers)
                    {
                        try
                        {
                            JoinTriggerUI ui = joinTrigger?.ui;
                            JoinTriggerUITemplate temp = ui?.template;
                            if (temp == null) continue; // some triggers have no UI yet

                            if (CustomBoardsEnabled)
                                ColorJoinScreens(temp);

                            TextMeshPro text = ui.screenText;
                            if (text != null && !textMeshPro.Contains(text))
                                textMeshPro.Add(text);
                        }
                        catch (Exception swallowed) { Logs.Debug(swallowed); }
                    }
                    ManagerRegistry.PhotonNetworkController.UpdateTriggerScreens();

                    string[] objectsWithTMPro = {
                            "Environment Objects/LocalObjects_Prefab/TreeRoom/CodeOfConductHeadingText",
                            "Environment Objects/LocalObjects_Prefab/TreeRoom/COCBodyText_TitleData",
                            "Environment Objects/LocalObjects_Prefab/TreeRoom/Data",
                            "Environment Objects/LocalObjects_Prefab/TreeRoom/FunctionSelect",
                            "Environment Objects/LocalObjects_Prefab/TreeRoom/HeadOutside",
                            "Environment Objects/LocalObjects_Prefab/TreeRoom/WelcomeToGorilllaTagHeadingText"
                        };
                    foreach (string objectName in objectsWithTMPro)
                    {
                        GameObject obj = GetObject(objectName);
                        if (obj != null)
                        {
                            TextMeshPro text = obj.GetComponent<TextMeshPro>();
                            if (text != null && !textMeshPro.Contains(text))
                                textMeshPro.Add(text);
                        }
                        else
                            Logs.Log("Could not find " + objectName);
                    }

                    GameObject forestScoreboard = GetObject("Environment Objects/LocalObjects_Prefab/Forest/ForestScoreboardAnchor/GorillaScoreBoard");
                    Transform forestTransform = forestScoreboard != null ? forestScoreboard.transform : null;
                    for (int i = 0; forestTransform != null && i < forestTransform.childCount; i++)
                    {
                        GameObject v = forestTransform.GetChild(i).gameObject;
                        if ((!v.name.Contains("Board Text") && !v.name.Contains("Scoreboard_OfflineText")) || !v.name.Contains("Weather Controls Status") ||
                            !v.activeSelf) continue;
                        TextMeshPro text = v.GetComponent<TextMeshPro>();
                        if (text != null && !textMeshPro.Contains(text))
                            textMeshPro.Add(text);
                    }

                    if (CustomBoardsEnabled)
                        ColorBoards();

                    hasFoundAllBoards = true;
                }
                catch (Exception exc)
                {
                    Logs.LogError($"Error with board colors at {exc.StackTrace}: {exc.Message}");
                    hasFoundAllBoards = false;
                }
            }

            if (CustomBoardsEnabled && pendingBoards.Count > 0)
                CreateObjectBoard(pendingBoards.Dequeue());

            try
            {
                do
                {
                Color boardColor = CustomBoardsEnabled ? backgroundColor.GetCurrentColor() : (Color)new Color32(0, 59, 4, 255);
                if (BoardMaterial.color != boardColor)
                    BoardMaterial.color = boardColor;

                if (motdTitle == null)
                {
                    if (!boardPass) break;
                    GameObject motdObject = GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/motdHeadingText");
                    if (motdObject == null) break;
                    motdTitle = CloneBoardText("Environment Objects/LocalObjects_Prefab/TreeRoom/motdHeadingText");
                    motdHeadingText = motdTitle.GetComponent<TextMeshPro>();
                    boardStyleChanged = true;
                    motdObject.SetActive(false);
                }

                if (motdTextDirty) RebuildMotdText();

                // Color, spacing and outline of both texts are set with the other board texts below
                if (boardPass)
                {
                    if (!textMeshPro.Contains(motdHeadingText))
                        textMeshPro.Add(motdHeadingText);

                    shownMotdHeading = FollowMenuSettings(cachedMotdHeading);
                    motdHeadingText.richText = true;
                    motdHeadingText.SafeSetFontSize(100);
                    if (boardStyleChanged)
                        motdHeadingText.SafeSetFontStyle(activeFontStyle);
                    motdHeadingText.SafeSetFont(activeFont);
                    motdHeadingText.overflowMode = TextOverflowModes.Overflow;
                }

                motdHeadingText.SafeSetText(shownMotdHeading);

                if (motdText == null)
                {
                    if (!boardPass) break;
                    GameObject motdObject = GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/motdBodyText");
                    if (motdObject == null) break;
                    if (CustomBoardsEnabled)
                        ColorBoardBehind("Environment Objects/LocalObjects_Prefab/TreeRoom/motdBodyText");
                    motdText = CloneBoardText("Environment Objects/LocalObjects_Prefab/TreeRoom/motdBodyText");
                    motdBodyText = motdText.GetComponent<TextMeshPro>();
                    boardStyleChanged = true;
                    motdObject.SetActive(false);
                }

                if (boardPass)
                {
                    if (!textMeshPro.Contains(motdBodyText))
                        textMeshPro.Add(motdBodyText);

                    motdBodyText.richText = true;
                    motdBodyText.SafeSetFontSize(100);
                    if (boardStyleChanged)
                        motdBodyText.SafeSetFontStyle(activeFontStyle);
                    motdBodyText.SafeSetFont(activeFont);
                }

                motdBodyText.SafeSetText(cachedMotdBody);
                } while (false);
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            try { UpdateChangelogBoard(); }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            try
            {
                Color targetColor = textColors[0].GetCurrentColor();

                if (!CustomBoardsEnabled || !CustomBoardTextEnabled)
                    targetColor = Color.white;

                int active = 0;
                for (int i = 0; i < textMeshPro.Count; i++)
                {
                    TextMeshPro txt = textMeshPro[i];
                    if (txt == null || !txt.isActiveAndEnabled) continue;

                    active = active * 31 + i + 1;
                    txt.SafeSetColor(targetColor);
                }

                // Font/spacing changes rebuild TMP meshes, so they run at 4Hz instead of every frame.
                if (!boardPass && active == activeTexts) return;
                activeTexts = active;

                foreach (TextMeshPro txt in textMeshPro)
                {
                    if (txt == null || !txt.isActiveAndEnabled) continue;

                    if (!CustomBoardFonts)
                    {
                        FollowMenuSettings(txt);
                        continue;
                    }

                    archiveGorillaTagFont ??= txt.font;
                    SetStockLocalizer(txt, false);

                    if (!characterDistanceArchive.ContainsKey(txt))
                        characterDistanceArchive[txt] = txt.characterSpacing;

                    // Pass 0 spacing directly: setting it afterwards fought FollowMenuSettings and rebuilt the mesh every frame.
                    bool motd = txt == motdHeadingText || txt == motdBodyText;
                    FollowMenuSettings(txt, motd ? -4f : 0f);
                    if (motd) continue;

                    txt.SafeSetFont(activeFont);
                    txt.SafeSetFontStyle(activeFontStyle);
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }
        #endregion

        #region Object Boards
        private static readonly Queue<GorillaScoreBoard> pendingBoards = new Queue<GorillaScoreBoard>();
        private readonly Dictionary<GorillaScoreBoard, Renderer> objectBoards = new Dictionary<GorillaScoreBoard, Renderer>();
        private readonly Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();
        private readonly Dictionary<JoinTriggerUITemplate, Material[]> originalScreens = new Dictionary<JoinTriggerUITemplate, Material[]>();
        public List<GorillaNetworkJoinTrigger> triggers = new List<GorillaNetworkJoinTrigger>();
        public readonly List<TextMeshPro> textMeshPro = new List<TextMeshPro>();

        private void SceneUnloaded(Scene scene)
        {
            foreach (GorillaScoreBoard board in objectBoards.Keys.Where(board => board == null).ToArray())
                objectBoards.Remove(board);

            foreach (Renderer board in originalMaterials.Keys.Where(board => board == null).ToArray())
                originalMaterials.Remove(board);
        }

        private void ColorBoards()
        {
            foreach (Renderer board in objectBoards.Values.Concat(originalMaterials.Keys))
            {
                if (board != null)
                    board.sharedMaterial = BoardMaterial;
            }

            foreach (GorillaScoreBoard scoreboard in GorillaScoreboardTotalUpdater.allScoreboards)
                AddScoreboard(scoreboard);

            foreach (GorillaComputerTerminal terminal in FindObjectsByType<GorillaComputerTerminal>(FindObjectsSortMode.None))
                AddMonitor(terminal);

            ColorBoardBehind("Environment Objects/LocalObjects_Prefab/TreeRoom/motdBodyText");
            ColorBoardBehind(WelcomeBody);
        }

        private void RestoreBoards()
        {
            foreach (KeyValuePair<JoinTriggerUITemplate, Material[]> screens in originalScreens)
                SetJoinScreens(screens.Key, screens.Value);

            originalScreens.Clear();

            foreach (KeyValuePair<Renderer, Material[]> board in originalMaterials)
            {
                if (board.Key != null)
                    board.Key.sharedMaterials = board.Value;
            }

            originalMaterials.Clear();

            foreach (Renderer board in objectBoards.Values)
            {
                if (board != null)
                    Destroy(board.gameObject);
            }

            objectBoards.Clear();
            pendingBoards.Clear();
            ManagerRegistry.PhotonNetworkController.UpdateTriggerScreens();
        }

        private void ColorJoinScreens(JoinTriggerUITemplate template)
        {
            if (!originalScreens.ContainsKey(template))
                originalScreens[template] = new[]
                {
                    template.ScreenBG_AbandonPartyAndSoloJoin,
                    template.ScreenBG_AlreadyInRoom,
                    template.ScreenBG_ChangingGameModeSoloJoin,
                    template.ScreenBG_Error,
                    template.ScreenBG_InPrivateRoom,
                    template.ScreenBG_LeaveRoomAndGroupJoin,
                    template.ScreenBG_LeaveRoomAndSoloJoin,
                    template.ScreenBG_NotConnectedSoloJoin
                };

            SetJoinScreens(template, Enumerable.Repeat(BoardMaterial, 8).ToArray());
        }

        private static void SetJoinScreens(JoinTriggerUITemplate template, Material[] materials)
        {
            template.ScreenBG_AbandonPartyAndSoloJoin = materials[0];
            template.ScreenBG_AlreadyInRoom = materials[1];
            template.ScreenBG_ChangingGameModeSoloJoin = materials[2];
            template.ScreenBG_Error = materials[3];
            template.ScreenBG_InPrivateRoom = materials[4];
            template.ScreenBG_LeaveRoomAndGroupJoin = materials[5];
            template.ScreenBG_LeaveRoomAndSoloJoin = materials[6];
            template.ScreenBG_NotConnectedSoloJoin = materials[7];
        }

        public static void AddScoreboard(GorillaScoreBoard scoreboard)
        {
            if (CustomBoardsEnabled)
                pendingBoards.Enqueue(scoreboard);
        }

        public static void AddMonitor(GorillaComputerTerminal terminal)
        {
            if (CustomBoardsEnabled && instance != null && terminal.monitorMesh != null)
                instance.ColorRenderer(terminal.monitorMesh);
        }

        private void ColorRenderer(Renderer board)
        {
            if (board.sharedMaterial == BoardMaterial)
                return;

            originalMaterials[board] = board.sharedMaterials;
            board.sharedMaterial = BoardMaterial;
        }

        private void ColorBoardBehind(string textPath)
        {
            TextMeshPro text = GetObject(textPath)?.GetComponent<TextMeshPro>();
            if (text == null)
                return;

            Vector3 center = text.transform.TransformPoint(text.rectTransform.rect.center);
            Renderer board = null;
            float smallest = float.MaxValue;
            foreach (Transform sibling in text.transform.parent)
            {
                if (!sibling.TryGetComponent(out MeshRenderer renderer) || sibling.TryGetComponent(out TMP_Text _))
                    continue;

                Bounds bounds = renderer.bounds;
                float volume = bounds.size.x * bounds.size.y * bounds.size.z;
                if (volume >= smallest || !bounds.Contains(center))
                    continue;

                board = renderer;
                smallest = volume;
            }

            if (board != null)
                ColorRenderer(board);
        }

        private void CreateObjectBoard(GorillaScoreBoard scoreboard)
        {
            if (scoreboard == null || objectBoards.ContainsKey(scoreboard) || scoreboard.GetComponentInParent<GorillaMetaReport>(true) != null)
                return;

            Rect rect = FindScreen(scoreboard.transform);
            GameObject board = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Destroy(board.GetComponent<Collider>());

            board.transform.SetParent(scoreboard.transform, false);
            board.transform.localPosition = new Vector3(rect.center.x, rect.center.y, 0.1f);
            board.transform.localRotation = Quaternion.Euler(270f, 0f, 0f);
            board.transform.localScale = new Vector3(rect.width / 10f, 1f, rect.height / 10f);

            Renderer renderer = board.GetComponent<Renderer>();
            renderer.sharedMaterial = BoardMaterial;
            objectBoards[scoreboard] = renderer;
        }

        private static Rect FindScreen(Transform scoreboard)
        {
            Transform searched = null;
            Transform parent = scoreboard;
            for (int i = 0; i < 4 && parent != null; i++)
            {
                if (FindScreen(scoreboard, parent, searched, 3, out Rect rect))
                    return rect;

                searched = parent;
                parent = parent.parent;
            }

            // Most screens are merged into the map mesh, this one fits inside the frame of all of them
            return Rect.MinMaxRect(-130f, -140f, 86f, 75.4f);
        }

        private static bool FindScreen(Transform scoreboard, Transform parent, Transform searched, int depth, out Rect rect)
        {
            if (parent.TryGetComponent(out MeshRenderer renderer) && !renderer.isPartOfStaticBatch && parent.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
            {
                Bounds mesh = filter.sharedMesh.bounds;
                Matrix4x4 matrix = scoreboard.worldToLocalMatrix * parent.localToWorldMatrix;
                Vector3 center = matrix.MultiplyPoint3x4(mesh.center);
                Vector3 x = matrix.GetColumn(0) * mesh.size.x;
                Vector3 y = matrix.GetColumn(1) * mesh.size.y;
                Vector3 z = matrix.GetColumn(2) * mesh.size.z;
                Vector3 size = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));

                rect = new Rect(center.x - size.x / 2f, center.y - size.y / 2f, size.x, size.y);
                if (Mathf.Abs(center.x + 22f) < 15f && Mathf.Abs(center.y + 31f) < 15f && Mathf.Abs(center.z) < 4f &&
                    size.x > 180f && size.x < 250f && size.y > 180f && size.y < 250f && size.z < 8f)
                    return true;
            }

            rect = default;
            if (depth == 0)
                return false;

            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child != searched && FindScreen(scoreboard, child, null, depth - 1, out rect))
                    return true;
            }

            return false;
        }
        #endregion
    }
}
