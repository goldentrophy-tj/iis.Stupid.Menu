/*
 * ii's Stupid Menu  Libraries/Interface/CustomBoards.cs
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
            SceneManager.sceneLoaded += SceneLoaded;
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
                    foreach (GorillaNetworkJoinTrigger joinTrigger in ManagerRegistry.PhotonNetworkController.allJoinTriggers)
                    {
                        try
                        {
                            JoinTriggerUI ui = joinTrigger.ui;
                            JoinTriggerUITemplate temp = ui.template;

                            if (_screenRed == null)
                            {
                                _screenRed = new Material(GameObj.FindShader("GorillaTag/UberShader"))
                                {
                                    color = new Color32(226, 73, 41, 255)
                                };
                            }

                            if (_screenBlack == null)
                            {
                                _screenBlack = new Material(GameObj.FindShader("GorillaTag/UberShader"))
                                {
                                    color = new Color32(39, 34, 28, 255)
                                };
                            }

                            temp.ScreenBG_AbandonPartyAndSoloJoin = _screenRed;
                            temp.ScreenBG_AlreadyInRoom = _screenBlack;
                            temp.ScreenBG_Error = _screenRed;
                        }
                        catch (Exception swallowed) { Logs.Debug(swallowed); }
                    }

                    var stumpChildren = ChildrenOf("Environment Objects/LocalObjects_Prefab/TreeRoom")
                                   .Where(x => x != null && x.name.Contains("UnityTempFile"))
                                   .ToList();

                    if (StumpLeaderboardIndex >= 0 && StumpLeaderboardIndex < stumpChildren.Count)
                    {
                        var stumpBoard = stumpChildren[StumpLeaderboardIndex];
                        if (stumpBoard != null && instance.stumpMaterial != null)
                            stumpBoard.GetComponent<Renderer>().material = instance.stumpMaterial;
                    }

                    var forestChildren = ChildrenOf("Environment Objects/LocalObjects_Prefab/Forest")
                        .Where(x => x != null && x.name.Contains("UnityTempFile"))
                        .ToList();

                    if (ForestLeaderboardIndex >= 0 && ForestLeaderboardIndex < forestChildren.Count)
                    {
                        var forestBoard = forestChildren[ForestLeaderboardIndex];
                        if (forestBoard != null && instance.forestMaterial != null)
                            forestBoard.GetComponent<Renderer>().material = instance.forestMaterial;
                    }

                    foreach (GameObject board in instance.objectBoards.Values)
                        Destroy(board);

                    instance.objectBoards.Clear();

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

        private static Material _screenRed;
        private static Material _screenBlack;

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
        public const int StumpLeaderboardIndex = 8;
        public const int ForestLeaderboardIndex = 7;

        public static bool motdTextDirty = true;
        public static string motdTemplate = "You are using build {0}. This menu was created by iiDk (@crimsoncauldron) on Discord. " +
            "This menu is completely free and open sourced, if you paid for this menu you have been scammed. " +
            "There are a total of <b>{1}</b> mods on this menu. " +
            "<color=red>I, iiDk, am not responsible for any bans using this menu.</color> " +
            "If you get banned while using this, it's your responsibility." +
            "\n\nCurrent menu status: <b>Loading...</b> - {4} users online" +
            "\nMade with <3 by the community." +
            "\n\n<alpha=128>{2} {0} {3}<alpha=255>";

        public Material forestMaterial;
        public Material stumpMaterial;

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

        private static void ApplyChangelogFont(TextMeshPro text)
        {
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

            if (changelogTitle == null)
                changelogTitle = CloneBoardText(CodeOfConductHeading);

            if (changelogText == null)
                changelogText = CloneBoardText(CodeOfConductBody);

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
            foreach (GameObject textObject in new[] { changelogTitle, changelogText })
            {
                TextMeshPro text = textObject.GetComponent<TextMeshPro>();
                if (text != null && text.color != changelogColor)
                    text.color = changelogColor;
            }

            bool styleChanged = changelogFont != activeFont || changelogFontStyle != activeFontStyle || changelogTextEnabled != CustomBoardTextEnabled || changelogUppercase != Frontend.Keyboard.uppercaseMode || changelogLowercase != Frontend.Keyboard.lowercaseMode;
            if (changelogShown && !changelogDirty && !styleChanged)
            {
                ApplyChangelogFont(changelogTitle.GetComponent<TextMeshPro>());
                ApplyChangelogFont(changelogText.GetComponent<TextMeshPro>());
                changelogTitle.GetComponent<TextMeshPro>().SafeSetText(cachedChangelogTitle);
                changelogText.GetComponent<TextMeshPro>().SafeSetText(cachedChangelog);
                return;
            }

            changelogShown = true;
            changelogFont = activeFont;
            changelogFontStyle = activeFontStyle;
            changelogTextEnabled = CustomBoardTextEnabled;
            changelogUppercase = Frontend.Keyboard.uppercaseMode;
            changelogLowercase = Frontend.Keyboard.lowercaseMode;

            TextMeshPro title = changelogTitle.GetComponent<TextMeshPro>();
            TextMeshPro body = changelogText.GetComponent<TextMeshPro>();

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
        private float nextFontPass;

        private string cachedMotdHeading;
        private string cachedMotdBody;
        private bool hasFoundAllBoards;
        private static List<GameObject> ChildrenOf(string path)
        {
            GameObject parent = GetObject(path);
            return parent == null ? new List<GameObject>() : parent.transform.Children().ToList();
        }

        public void ReloadBoards() =>
            hasFoundAllBoards = false;

        private void RebuildMotdText()
        {
            cachedMotdHeading = FollowMenuSettings($"Thanks for using {(doCustomName ? Frontend.Core.FormatMenuName(customMenuName) : menuName)}!");
            cachedMotdBody = FollowMenuSettings(string.Format(motdTemplate, PluginInfo.Version, fullModAmount, PluginInfo.BetaBuild ? "Beta" : "Release", PluginInfo.BuildTimestamp, Backend.ServerData.onlineUsers));
            motdTextDirty = false;
        }

        public void Update()
        {
            if (!hasFoundAllBoards)
            {
                try
                {
                    foreach (GameObject board in objectBoards.Values)
                        Destroy(board);

                    objectBoards.Clear();

                    var stumpChildren = ChildrenOf("Environment Objects/LocalObjects_Prefab/TreeRoom")
                       .Where(x => x != null && x.name.Contains("UnityTempFile"))
                       .ToList();

                    if (StumpLeaderboardIndex >= 0 && StumpLeaderboardIndex < stumpChildren.Count)
                    {
                        var stumpBoard = stumpChildren[StumpLeaderboardIndex];
                        if (stumpBoard != null)
                        {
                            if (stumpMaterial == null)
                                stumpMaterial = stumpBoard.GetComponent<Renderer>().material;

                            stumpBoard.GetComponent<Renderer>().sharedMaterial = BoardMaterial;
                        }
                    }

                    var forestChildren = ChildrenOf("Environment Objects/LocalObjects_Prefab/Forest")
                        .Where(x => x != null && x.name.Contains("UnityTempFile"))
                        .ToList();

                    if (ForestLeaderboardIndex >= 0 && ForestLeaderboardIndex < forestChildren.Count)
                    {
                        var forestBoard = forestChildren[ForestLeaderboardIndex];
                        if (forestBoard != null)
                        {
                            if (forestMaterial == null)
                                forestMaterial = forestBoard.GetComponent<Renderer>().material;

                            forestBoard.GetComponent<Renderer>().sharedMaterial = BoardMaterial;
                        }
                    }

                    foreach (GorillaNetworkJoinTrigger joinTrigger in ManagerRegistry.PhotonNetworkController.allJoinTriggers)
                    {
                        try
                        {
                            JoinTriggerUI ui = joinTrigger?.ui;
                            JoinTriggerUITemplate temp = ui?.template;
                            if (temp == null) continue; // some triggers have no UI yet

                            temp.ScreenBG_AbandonPartyAndSoloJoin = BoardMaterial;
                            temp.ScreenBG_AlreadyInRoom = BoardMaterial;
                            temp.ScreenBG_ChangingGameModeSoloJoin = BoardMaterial;
                            temp.ScreenBG_Error = BoardMaterial;
                            temp.ScreenBG_InPrivateRoom = BoardMaterial;
                            temp.ScreenBG_LeaveRoomAndGroupJoin = BoardMaterial;
                            temp.ScreenBG_LeaveRoomAndSoloJoin = BoardMaterial;
                            temp.ScreenBG_NotConnectedSoloJoin = BoardMaterial;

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

                    hasFoundAllBoards = true;
                }
                catch (Exception exc)
                {
                    Logs.LogError($"Error with board colors at {exc.StackTrace}: {exc.Message}");
                    hasFoundAllBoards = false;
                }
            }

            if (computerMonitor == null)
                computerMonitor = GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/TreeRoomInteractables/GorillaComputerObject/ComputerUI/monitor/monitorScreen");

            if (computerMonitor != null)
            {
                Renderer monitorRenderer = computerMonitor.GetComponent<Renderer>();
                if (monitorRenderer != null)
                    monitorRenderer.sharedMaterial = BoardMaterial;
            }

            try
            {
                do
                {
                BoardMaterial.color = CustomBoardsEnabled ? backgroundColor.GetCurrentColor() : (Color)new Color32(0, 59, 4, 255);

                if (motdTitle == null)
                {
                    GameObject motdObject = GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/motdHeadingText");
                    if (motdObject == null) break;
                    motdTitle = CloneBoardText("Environment Objects/LocalObjects_Prefab/TreeRoom/motdHeadingText");
                    motdObject.SetActive(false);
                }

                TextMeshPro motdHeadingText = motdTitle.GetComponent<TextMeshPro>();
                if (!textMeshPro.Contains(motdHeadingText))
                    textMeshPro.Add(motdHeadingText);

                if (motdTextDirty) RebuildMotdText();

                motdHeadingText.richText = true;
                motdHeadingText.SafeSetFontSize(100);
                motdHeadingText.SafeSetText(cachedMotdHeading);
                motdHeadingText.SafeSetFontStyle(activeFontStyle);
                motdHeadingText.SafeSetFont(activeFont);
                FollowMenuSettings(motdHeadingText, -4f);

                motdHeadingText.SafeSetText(FollowMenuSettings(motdHeadingText.text));

                motdHeadingText.color = textColors[0].GetCurrentColor();
                motdHeadingText.overflowMode = TextOverflowModes.Overflow;

                if (motdText == null)
                {
                    GameObject motdObject = GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/motdBodyText");
                    if (motdObject == null) break;
                    motdText = CloneBoardText("Environment Objects/LocalObjects_Prefab/TreeRoom/motdBodyText");
                    motdObject.SetActive(false);
                }

                TextMeshPro motdBodyText = motdText.GetComponent<TextMeshPro>();
                if (!textMeshPro.Contains(motdBodyText))
                    textMeshPro.Add(motdBodyText);

                motdBodyText.richText = true;
                motdBodyText.SafeSetFontSize(100);
                motdBodyText.color = textColors[0].GetCurrentColor();
                motdBodyText.SafeSetFontStyle(activeFontStyle);
                motdBodyText.SafeSetFont(activeFont);
                FollowMenuSettings(motdBodyText, -4f);

                if (motdTextDirty) RebuildMotdText();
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

                // Font/spacing changes rebuild TMP meshes, so they run at 4Hz instead of every frame.
                bool fontPass = CustomBoardFonts && Time.unscaledTime >= nextFontPass;
                if (fontPass) nextFontPass = Time.unscaledTime + 0.25f;

                foreach (TextMeshPro txt in textMeshPro)
                {
                    if (txt == null || !txt.isActiveAndEnabled) continue;

                    if (txt.color != targetColor)
                        txt.color = targetColor;

                    if (!CustomBoardFonts)
                    {
                        FollowMenuSettings(txt);
                        continue;
                    }

                    if (!fontPass) continue;

                    archiveGorillaTagFont ??= txt.font;
                    SetStockLocalizer(txt, false);

                    if (!characterDistanceArchive.ContainsKey(txt))
                        characterDistanceArchive[txt] = txt.characterSpacing;

                    // Pass 0 spacing directly: setting it afterwards fought FollowMenuSettings and rebuilt the mesh every frame.
                    FollowMenuSettings(txt, 0f);

                    txt.SafeSetFont(activeFont);
                    txt.SafeSetFontStyle(activeFontStyle);
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }
        #endregion

        #region Object Boards
        public readonly Dictionary<string, GameObject> objectBoards = new Dictionary<string, GameObject>();
        public List<GorillaNetworkJoinTrigger> triggers = new List<GorillaNetworkJoinTrigger>();
        public readonly List<TextMeshPro> textMeshPro = new List<TextMeshPro>();
        public GameObject computerMonitor;

        public void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!CustomBoardsEnabled) return;
            if (!BoardInformations.TryGetValue(scene.name, out var config)) return;

            CreateObjectBoard(scene.name, config.GameObjectPath, config.Position, config.Rotation, config.Scale);
        }

        public void CreateObjectBoard(string scene, string gameObject, Vector3? position = null, Vector3? rotation = null, Vector3? scale = null)
        {
            try
            {
                if (objectBoards.TryGetValue(scene, out GameObject existingBoard))
                {
                    if (existingBoard != null)
                        Destroy(existingBoard);

                    objectBoards.Remove(scene);
                }

                GameObject board = GameObject.CreatePrimitive(PrimitiveType.Plane);
                GameObject boardParent = GetObject(gameObject);
                if (boardParent == null)
                {
                    Destroy(board);
                    return;
                }

                board.transform.parent = boardParent.transform;
                board.transform.localPosition = position ?? new Vector3(-22.1964f, -34.9f, 0.57f);
                board.transform.localRotation = Quaternion.Euler(rotation ?? new Vector3(270f, 0f, 0f));
                board.transform.localScale = scale ?? new Vector3(21.6f, 2.4f, 22f);

                Destroy(board.GetComponent<Collider>());
                board.GetComponent<Renderer>().sharedMaterial = BoardMaterial;

                objectBoards.Add(scene, board);
            }
            catch (Exception e)
            {
                Logs.LogError($"Failed to create object board for scene {scene}: {e}");
            }
        }

        private readonly struct BoardInformation
        {
            public readonly string GameObjectPath;
            public readonly Vector3 Position;
            public readonly Vector3 Rotation;
            public readonly Vector3 Scale;

            public BoardInformation(string path, Vector3 pos, Vector3 rot, Vector3 scale)
            {
                GameObjectPath = path;
                Position = pos;
                Rotation = rot;
                Scale = scale;
            }
        }

        private static readonly Dictionary<string, BoardInformation> BoardInformations = new Dictionary<string, BoardInformation>
        {
            ["Canyon2"] = new BoardInformation(
                "Canyon/CanyonScoreboardAnchor/GorillaScoreBoard",
                new Vector3(-24.5019f, -28.7746f, 0.1f),
                new Vector3(270f, 0f, 0f),
                new Vector3(21.5946f, 1f, 22.1782f)
            ),
            ["Skyjungle"] = new BoardInformation(
                "skyjungle/UI/Scoreboard/GorillaScoreBoard",
                new Vector3(-21.2764f, -32.1928f, 0f),
                new Vector3(270.2987f, 0.2f, 359.9f),
                new Vector3(21.6f, 0.1f, 20.4909f)
            ),
            ["Mountain"] = new BoardInformation(
                "Mountain/MountainScoreboardAnchor/GorillaScoreBoard",
                Vector3.zero,
                Vector3.zero,
                Vector3.one
            ),
            ["Metropolis"] = new BoardInformation(
                "MetroMain/ComputerArea/Scoreboard/GorillaScoreBoard",
                new Vector3(-25.1f, -31f, 0.1502f),
                new Vector3(270.1958f, 0.2086f, 0f),
                new Vector3(21f, 102.9727f, 21.4f)
            ),
            ["Bayou"] = new BoardInformation(
                "BayouMain/ComputerArea/GorillaScoreBoardPhysical",
                new Vector3(-28.3419f, -26.851f, 0.3f),
                new Vector3(270f, 0f, 0f),
                new Vector3(21.3636f, 38f, 21f)
            ),
            ["Beach"] = new BoardInformation(
                "BeachScoreboardAnchor/GorillaScoreBoard",
                new Vector3(-22.1964f, -33.7126f, 0.1f),
                new Vector3(270.056f, 0f, 0f),
                new Vector3(21.2f, 2f, 21.6f)
            ),
            ["Cave"] = new BoardInformation(
                "Cave_Main_Prefab/CrystalCaveScoreboardAnchor/GorillaScoreBoard",
                new Vector3(-22.1964f, -33.7126f, 0.1f),
                new Vector3(270.056f, 0f, 0f),
                new Vector3(21.2f, 2f, 21.6f)
            ),
            ["Rotating"] = new BoardInformation(
                "RotatingPermanentEntrance/UI (1)/RotatingScoreboard/RotatingScoreboardAnchor/GorillaScoreBoard",
                new Vector3(-22.1964f, -33.7126f, 0.1f),
                new Vector3(270.056f, 0f, 0f),
                new Vector3(21.2f, 2f, 21.6f)
            ),
            ["MonkeBlocks"] = new BoardInformation(
                "Environment Objects/MonkeBlocksRoomPersistent/AtticScoreBoard/AtticScoreboardAnchor/GorillaScoreBoard",
                new Vector3(-22.1964f, -24.5091f, 0.57f),
                new Vector3(270.1856f, 0.1f, 0f),
                new Vector3(21.6f, 1.2f, 20.8f)
            ),
            ["Basement"] = new BoardInformation(
                "Basement/BasementScoreboardAnchor/GorillaScoreBoard/",
                new Vector3(-22.1964f, -24.5091f, 0.57f),
                new Vector3(270.1856f, 0.1f, 0f),
                new Vector3(21.6f, 1.2f, 20.8f)
            ),
            ["City"] = new BoardInformation(
                "City_Pretty/CosmeticsScoreboardAnchor/GorillaScoreBoard",
                new Vector3(-22.1964f, -34.9f, 0.57f),
                new Vector3(270f, 0f, 0f),
                new Vector3(21.6f, 2.4f, 22f)
            )
        };
        #endregion
    }
}
