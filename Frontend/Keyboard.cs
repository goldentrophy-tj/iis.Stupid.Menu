/*
 * ii's Stupid Menu  Frontend/Keyboard.cs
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

using GorillaExtensions;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Frontend.Classes;
using iiMenu.Frontend.Colors;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Interface;
using iiMenu.Modules;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Libraries.Core.Assets;
using static iiMenu.Modules.Manager;
using ButtonCollider = iiMenu.Frontend.Classes.ButtonCollider;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Frontend
{
    public static class Keyboard
    {
        public static List<Key> lastPressedKeys = new List<Key>();
        public static readonly Dictionary<Key, (float, float)> keyPressedTimes = new Dictionary<Key, (float, float)>();
        public static readonly Key[] detectedKeys = {
            Key.A, Key.B, Key.C, Key.D, Key.E,
            Key.F, Key.G, Key.H, Key.I, Key.J,
            Key.K, Key.L, Key.M, Key.N, Key.O,
            Key.P, Key.Q, Key.R, Key.S, Key.T,
            Key.U, Key.V, Key.W, Key.X, Key.Y,
            Key.Z,

            Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3,
            Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7,
            Key.Digit8, Key.Digit9,

            Key.Comma, Key.Period, Key.Slash, Key.Backslash,
            Key.Minus, Key.Equals,Key.Semicolon, Key.Quote,
            Key.LeftBracket, Key.RightBracket, Key.Backquote,

            Key.Numpad0, Key.Numpad1, Key.Numpad2, Key.Numpad3,
            Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7,
            Key.Numpad8, Key.Numpad9, Key.NumpadPeriod, Key.NumpadDivide,
            Key.NumpadMultiply, Key.NumpadMinus, Key.NumpadPlus, Key.NumpadEquals,

            Key.Space, Key.Backspace, Key.Enter, Key.NumpadEnter,
            Key.Delete, Key.LeftArrow, Key.RightArrow, Key.Home, Key.End
        };

        private static readonly Dictionary<Key, string> symbolKeys = new Dictionary<Key, string>
        {
            { Key.Comma, "," }, { Key.Period, "." }, { Key.Slash, "/" }, { Key.Backslash, "\\" },
            { Key.Minus, "-" }, { Key.Equals, "=" }, { Key.Semicolon, ";" }, { Key.Quote, "'" },
            { Key.LeftBracket, "[" }, { Key.RightBracket, "]" }, { Key.Backquote, "`" }
        };

        private static readonly Dictionary<Key, string> numpadSymbolKeys = new Dictionary<Key, string>
        {
            { Key.NumpadPeriod, "." }, { Key.NumpadDivide, "/" }, { Key.NumpadMultiply, "*" },
            { Key.NumpadMinus, "-" }, { Key.NumpadPlus, "+" }, { Key.NumpadEquals, "=" }
        };

        private static readonly Dictionary<string, string> shiftMap = new Dictionary<string, string>
        {
            { "1", "!" }, { "2", "@" }, { "3", "#" }, { "4", "$" }, { "5", "%" },
            { "6", "^" }, { "7", "&" }, { "8", "*" }, { "9", "(" }, { "0", ")" },
            { "-", "_" }, { "=", "+" }, { "[", "{" }, { "]", "}" }, { "\\", "|" },
            { ";", ":" }, { "'", "\"" }, { ",", "<" }, { ".", ">" }, { "/", "?" },
            { "`", "~" }
        };

        [DllImport("user32.dll")]
        private static extern short GetKeyState(int virtualKey);

        private static bool CapsLockOn => (GetKeyState(0x14) & 1) != 0;

        private static string TypedText(Key key)
        {
            bool isShift = UnityInput.GetKey(Key.LeftShift) || UnityInput.GetKey(Key.RightShift);
            string keyName = key.ToString();

            if (keyName.Length == 1)
                return isShift ^ CapsLockOn ? keyName : keyName.ToLower();

            if (numpadSymbolKeys.TryGetValue(key, out string numpadSymbol))
                return numpadSymbol;

            if (keyName.StartsWith("Numpad"))
                return keyName.Replace("Numpad", "");

            if (!symbolKeys.TryGetValue(key, out string text))
                text = keyName.Replace("Digit", "");

            return isShift ? shiftMap[text] : text;
        }

        // Other code clears keyboardInput directly, so both positions are clamped to the text whenever they are read
        private static int caret;
        private static int selectionAnchor;
        private static float caretMovedTime;

        public static int Caret => Mathf.Clamp(caret, 0, keyboardInput?.Length ?? 0);
        public static int SelectionAnchor => Mathf.Clamp(selectionAnchor, 0, keyboardInput?.Length ?? 0);
        private static int SelectionStart => Mathf.Min(Caret, SelectionAnchor);
        private static int SelectionEnd => Mathf.Max(Caret, SelectionAnchor);
        private static bool HasSelection => Caret != SelectionAnchor;

        public static void MoveCaret(int position, bool select = false)
        {
            caret = position;
            if (!select)
                selectionAnchor = position;

            caretMovedTime = Time.time;
        }

        private static void ReplaceRange(int start, int end, string text)
        {
            text ??= "";
            keyboardInput = (keyboardInput ?? "").Remove(start, end - start).Insert(start, text);
            MoveCaret(start + text.Length);
        }

        public static void InsertText(string text) => ReplaceRange(SelectionStart, SelectionEnd, text);

        private const string DictationHook = "Keyboard";
        public static bool dictating;
        private static bool dictationDone;
        private static bool micLit;
        private static string dictated;
        private static string hypothesis;
        private static PromptData dictationPrompt;
        private static int dictationField;

        // The text box that was dictated into is gone, or another one took its place
        private static bool DictationLost => !inTextInput || menu == null || CurrentPrompt != dictationPrompt || (CurrentPrompt?.Field ?? -1) != dictationField;

        private static string Dictated => $"{dictated} {hypothesis}".Trim();

        private static void ToggleDictation()
        {
            if (dictating)
            {
                SpeechListener.Finish(DictationHook);
                return;
            }

            dictating = true;
            dictationDone = false;
            dictated = hypothesis = "";
            dictationPrompt = CurrentPrompt;
            dictationField = CurrentPrompt?.Field ?? -1;

            SpeechListener.Listen(DictationHook, new SpeechListener.Hook
            {
                Alone = true,
                Ready = () => Notifications.SendFormat("purple", "VOICE", "Listening...", 3000),
                Hypothesis = text => ShowDictation(dictated, text),
                Heard = text => ShowDictation($"{dictated} {text}".Trim(), ""),
                Finished = () => dictationDone = true,
                Failed = StopDictation
            });
        }

        private static void ShowDictation(string heard, string partial)
        {
            dictated = heard;
            hypothesis = partial;
            Notifications.SendLive("Voice", $"{"VOICE".FormatTag("green")} {Dictated}");
        }

        public static void StopDictation()
        {
            if (!dictating)
                return;

            dictating = dictationDone = false;
            dictationPrompt = null;
            SpeechListener.Stop(DictationHook);
        }

        private static void UpdateDictation()
        {
            if (dictating && DictationLost)
                StopDictation();
            else if (dictationDone)
            {
                string text = Dictated.TrimEnd('.');
                StopDictation();

                if (text.Length > 0)
                {
                    InsertDictation(text);
                    pageNumber = 0;

                    if (!clickGUI)
                        ReloadMenu();
                    else
                        Modules.Categories.Settings.UpdateSearch();
                }
            }

            if (micLit == dictating)
                return;

            micLit = dictating;
            if (KeyboardKey.keyLookupDictionary.TryGetValue("Mic", out var mic) && mic != null)
                SetKeyColor(mic, buttonColors[micLit ? 1 : 0]);
            else if (isKeyboardPc && !clickGUI)
                ReloadMenu();
        }

        private static void InsertDictation(string text)
        {
            string box = keyboardInput ?? "";
            if (SelectionStart > 0 && !char.IsWhiteSpace(box[SelectionStart - 1]))
                text = " " + text;
            if (SelectionEnd < box.Length && !char.IsWhiteSpace(box[SelectionEnd]))
                text += " ";

            InsertText(text);
        }

        private static void DeleteText(bool forward, bool word)
        {
            if (HasSelection)
                InsertText("");
            else if (forward)
                ReplaceRange(Caret, NextPosition(Caret, word), "");
            else
                ReplaceRange(PreviousPosition(Caret, word), Caret, "");
        }

        private static int PreviousPosition(int position, bool word)
        {
            string text = keyboardInput ?? "";
            if (word)
            {
                while (position > 0 && char.IsWhiteSpace(text[position - 1])) position--;
                while (position > 0 && !char.IsWhiteSpace(text[position - 1])) position--;
                return position;
            }

            if (position > 0) position--;
            if (position > 0 && char.IsLowSurrogate(text[position])) position--;
            return position;
        }

        private static int NextPosition(int position, bool word)
        {
            string text = keyboardInput ?? "";
            if (word)
            {
                while (position < text.Length && !char.IsWhiteSpace(text[position])) position++;
                while (position < text.Length && char.IsWhiteSpace(text[position])) position++;
                return position;
            }

            if (position < text.Length) position++;
            if (position < text.Length && char.IsLowSurrogate(text[position])) position++;
            return position;
        }

        public static void SelectWord(int position)
        {
            string text = keyboardInput ?? "";
            int start = Mathf.Clamp(position, 0, text.Length);
            int end = start;
            while (start > 0 && !char.IsWhiteSpace(text[start - 1])) start--;
            while (end < text.Length && !char.IsWhiteSpace(text[end])) end++;

            MoveCaret(start);
            MoveCaret(end, true);
        }

        private static void CopyText() =>
            GUIUtility.systemCopyBuffer = HasSelection ? keyboardInput[SelectionStart..SelectionEnd] : keyboardInput;

        /// <summary>The typed text as rich text, with the caret and the selection drawn in it. The caret always takes up space so the text does not shift when it blinks.</summary>
        public static string InputText(bool blink = true)
        {
            string text = Extensions.Strings.FollowMenuSettings(keyboardInput ?? "", false);
            string Part(int from, int to) => to > from ? $"<noparse>{text[from..to]}</noparse>" : "";

            int start = SelectionStart, end = SelectionEnd;
            bool visible = !blink || (Time.time - caretMovedTime) % 1f < 0.5f;
            string caretText = $"<alpha=#{(visible ? "FF" : "00")}>|<alpha=#FF>";

            if (start == end)
                return Part(0, start) + caretText + Part(start, text.Length);

            string selected = $"<mark=#3390FF80>{Part(start, end)}</mark>";
            return Part(0, start) + (Caret == start ? caretText + selected : selected + caretText) + Part(end, text.Length);
        }

        public static void EmergencyExit()
        {
            if (UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame != true || Prompts.EndFieldEdit())
                return;

            PromptData prompt = CurrentPrompt;

            if (isSearching)
                Toggle("Search");
            else if (inTextInput)
                Modules.Categories.Settings.DestroyKeyboard();

            if (prompt == null)
                return;

            // A lone button is only pressed when it dismisses, never when it opens or submits something
            var options = prompt.Options;
            if (options.Length > 1 || !prompt.IsText && options.Length == 1 && (options[0].Text == "Cancel" || options[0].Text == "Ok" || options[0].Text == "Done"))
                Toggle("PromptOption" + (options.Length - 1));
            else
                ClosePrompt(prompt);
        }

        public static void UpdateKeyboard()
        {
            UpdateDictation();

            if (VRKeyboard != null)
            {
                if (Vector3.Distance(VRKeyboard.transform.position, References.BodyCollider.transform.position) > menuScale && !leftSecondary)
                {
                    VRKeyboard.transform.position = References.BodyCollider.transform.position;
                    VRKeyboard.transform.rotation = References.BodyCollider.transform.rotation;
                }
            }

            if (!inTextInput || !isKeyboardPc)
            {
                lastPressedKeys.Clear();
                keyPressedTimes.Clear();
                if (UnityEngine.InputSystem.Keyboard.current?.anyKey.isPressed != true)
                    return;

                foreach (Key key in detectedKeys)
                {
                    if (UnityInput.GetKey(key))
                    {
                        lastPressedKeys.Add(key);
                    }
                }
                return;
            }

            List<Key> keysPressed = new List<Key>();
            foreach (Key key in detectedKeys)
            {
                if (UnityInput.GetKey(key))
                {
                    bool isRepeatFire = false;
                    if (keyPressedTimes.TryGetValue(key, out (float, float) delay))
                    {
                        float newDelay = Mathf.Max(delay.Item2 * 0.75f, 0.05f);

                        if (Time.time > delay.Item1)
                        {
                            keyPressedTimes[key] = (Time.time + newDelay, newDelay);
                            isRepeatFire = true;
                        }
                        else
                        {
                            keysPressed.Add(key);
                            continue;
                        }
                    }
                    else
                        keyPressedTimes[key] = (Time.time + 0.5f, 0.5f);

                    keysPressed.Add(key);

                    // Backspace, Delete and the arrows repeat while held (initial 0.5s delay, then decaying interval down to 0.05s); other keys keep edge-trigger behavior.
                    if (lastPressedKeys.Contains(key) && !(isRepeatFire && (key == Key.Backspace || key == Key.Delete || key == Key.LeftArrow || key == Key.RightArrow))) continue;

                    bool ctrl = UnityInput.GetKey(Key.LeftCtrl) || UnityInput.GetKey(Key.RightCtrl);
                    bool select = UnityInput.GetKey(Key.LeftShift) || UnityInput.GetKey(Key.RightShift);
                    bool textChanged = true;

                    if (key == Key.LeftArrow || key == Key.RightArrow || key == Key.Home || key == Key.End)
                    {
                        textChanged = false;
                        int position = key switch
                        {
                            Key.Home => 0,
                            Key.End => keyboardInput?.Length ?? 0,
                            Key.LeftArrow => HasSelection && !select && !ctrl ? SelectionStart : PreviousPosition(Caret, ctrl),
                            _ => HasSelection && !select && !ctrl ? SelectionEnd : NextPosition(Caret, ctrl)
                        };

                        if (select)
                            selectionAnchor = SelectionAnchor;

                        MoveCaret(position, select);
                    }
                    else if (ctrl)
                    {
                        switch (key)
                        {
                            case Key.A:
                                textChanged = false;
                                MoveCaret(0);
                                MoveCaret(keyboardInput?.Length ?? 0, true);
                                break;
                            case Key.C:
                                textChanged = false;
                                CopyText();
                                break;
                            case Key.M:
                                textChanged = false;
                                ToggleDictation();
                                break;
                            case Key.X:
                                CopyText();
                                if (HasSelection)
                                    InsertText("");
                                else
                                    keyboardInput = "";
                                break;
                            case Key.V:
                                InsertText(GUIUtility.systemCopyBuffer);
                                break;
                            case Key.Backspace:
                            case Key.Delete:
                                DeleteText(key == Key.Delete, true);
                                break;
                        }
                    }
                    else
                    {
                        switch (key)
                        {
                            case Key.Backspace:
                            case Key.Delete:
                                DeleteText(key == Key.Delete, false);
                                break;
                            case Key.Enter:
                            case Key.NumpadEnter:
                                HandleSearchOrPrompt();
                                break;
                            case Key.Space:
                                InsertText(" ");
                                break;
                            default:
                                InsertText(TypedText(key));
                                break;
                        }
                    }

                    if (pcKeyboardSounds)
                        References.LocalRig.PlayHandTapLocal(66, false, buttonClickVolume / 10f);

                    if (!textChanged)
                    {
                        // The color fields only draw their text when the menu is built
                        if (CurrentPrompt?.ColorChanged != null)
                            ReloadMenu();

                        continue;
                    }

                    pageNumber = 0;

                    if (!clickGUI)
                        ReloadMenu();
                    else
                        Modules.Categories.Settings.UpdateSearch();
                }
                else
                {
                    keyPressedTimes.Remove(key);
                }
            }

            lastPressedKeys = keysPressed;
        }
        private static void HandleSearchOrPrompt()
        {
            StopDictation();

            if (CurrentPrompt != null)
            {
                if (Prompts.EndFieldEdit()) return;
                if (CurrentPrompt.IsText) Toggle("PromptOption0");
                return;
            }
            if (isSearching)
            {
                List<Module> searchedMods = SearchModules();

                if (searchedMods.Count > 0)
                {
                    Module[] buttons = searchedMods.ToArray();
                    Module button = buttons[0];

                    if (button.incremental)
                        ToggleIncremental(button.name, !(UnityInput.GetKey(Key.LeftShift) || UnityInput.GetKey(Key.RightShift)));
                    else
                        Toggle(buttons[0].name, true);

                    if (clickGUI)
                        Modules.Categories.Settings.RefreshClickGUIButtons(button);
                }
            }
            else if (CurrentPrompt != null && CurrentPrompt.IsText)
            {
                Toggle("PromptOption0");
            }
        }

        public static void PressKeyboardKey(string key)
        {
            switch (key)
            {
                case "Enter":
                    HandleSearchOrPrompt();
                    return;

                case "Mic":
                    ToggleDictation();
                    return;

                case "Escape":
                    if (Prompts.EndFieldEdit()) return;
                    if (CurrentPrompt != null) Toggle("PromptOption" + (CurrentPrompt.Options.Length - 1));
                    else if (isSearching) Toggle("Search");
                    else { Modules.Categories.Settings.DestroyKeyboard(); ReloadMenu(); }
                    return;
                case "Space":
                    InsertText(" ");
                    break;
                case "Backspace":
                    DeleteText(false, false);
                    break;
                case "Shift":
                    shift = !shift;
                    break;
                case "CapsLock":
                    lockShift = !lockShift;

                    break;
                case "Clear":
                    keyboardInput = "";
                    break;
                case "Copy":
                    CopyText();
                    break;
                case "Paste":
                    InsertText(GUIUtility.systemCopyBuffer);
                    break;
                default:
                    bool isShifted = key.Length == 1 && char.IsLetter(key[0]) ? lockShift ^ shift : shift;
                    string keyStr = key.ToLower();
                    if (isShifted)
                    {
                        if (shiftMap.TryGetValue(keyStr, out var value))
                            InsertText(value);
                        else
                            InsertText(keyStr.ToUpper());
                    }
                    else
                        InsertText(keyStr.ToLower());
                    shift = false;
                    break;
            }
            if (KeyboardKey.keyLookupDictionary.TryGetValue("CapsLock", out var caps) && caps != null)
                SetKeyColor(caps, buttonColors[lockShift ? 1 : 0]);
            if (KeyboardKey.keyLookupDictionary.TryGetValue("Shift", out var shiftKey) && shiftKey != null)
                SetKeyColor(shiftKey, buttonColors[shift ? 1 : 0]);
            pageNumber = 0;
            if (!clickGUI)
                ReloadMenu();
        }

        // A key that already has its colors is rebound, so a dynamic gradient is applied again instead of being skipped
        private static void SetKeyColor(KeyboardKey key, ExtGradient gradient)
        {
            ObjectColors colors = key.gameObject.GetOrAddComponent<ObjectColors>();
            if (colors.targetRenderer != null)
                colors.Rebind(gradient);
            else
                colors.colors = gradient;
        }

        public static void AddSearchButton()
        {
            GameObject buttonObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!UnityInput.GetKey(Settings.KeyboardBind) && !isKeyboardPc)
                buttonObject.layer = 2;

            buttonObject.GetComponent<BoxCollider>().isTrigger = true;
            buttonObject.transform.parent = menuLayout;
            buttonObject.transform.localRotation = Quaternion.identity;

            buttonObject.transform.localScale = new Vector3(0.09f, 0.102f, 0.08f);
            float cornerY = templateSearchPos.HasValue ? 0f : Menu.NextCornerY(false);
            buttonObject.transform.localPosition = new Vector3(0.56f, cornerY, -0.58f - StretchLength);

            if (templateSearchPos.HasValue)
                buttonObject.transform.localPosition = new Vector3(0.56f, templateSearchPos.Value.x, templateSearchPos.Value.y);

            buttonObject.AddComponent<ButtonCollider>().relatedText = "Search";

            ObjectColors colorChanger = buttonObject.AddComponent<ObjectColors>();
            colorChanger.colors = buttonColors[isSearching ^ !swapButtonColors ? 0 : 1];

            if (joystickMenuSearching && joystickButtonSelected == PageSize)
            {
                joystickSelectedButton = "Search";

                ExtGradient gradient = colorChanger.colors.Clone();
                gradient.SetColor(0, Color.red);

                colorChanger.colors = gradient;
            }

            FollowMenuSettings(buttonObject, isSearching ^ !swapButtonColors);

            Image searchImage = new GameObject
            {
                transform =
                {
                    parent = canvasObj.transform
                }
            }.AddComponent<Image>();
            if (searchIcon == null)
                searchIcon = LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.search.png");

            if (searchMat == null)
                searchMat = new Material(searchImage.material);

            searchImage.material = searchMat;
            searchImage.material.SetTexture("_MainTex", searchIcon);
            searchImage.AddComponent<UIColors>().colors = textColors[isSearching ? 2 : 1];

            RectTransform imageTransform = searchImage.GetComponent<RectTransform>();
            imageTransform.localPosition = Vector3.zero;
            imageTransform.sizeDelta = new Vector2(.03f, .03f);

            imageTransform.localPosition = new Vector3(.064f, cornerY * 0.2991453f, (-0.58f - StretchLength) / 2.6f);

            if (templateSearchPos.HasValue)
                imageTransform.localPosition = new Vector3(.064f, templateSearchPos.Value.x * 0.3f, templateSearchPos.Value.y / 2.6f);

            imageTransform.localRotation = Quaternion.Euler(new Vector3(180f, 90f, 90f));

            FollowMenuSettings(searchImage);
        }

        public static bool pcKeyboardSounds = true;
        public static bool keyboardWithToggleButton;
        public static int characterDistance;
        public static bool joystickMenuSearching;
        public static bool disableSearchButton;

        public static bool isSearching;
        public static bool nonGlobalSearch;
        public static bool isKeyboardPc;
        public static bool inTextInput;
        public static string keyboardInput = "";
        public static TextMeshPro keyboardInputObject;
        public static Material searchMat;

        public static GameObject lKeyReference;
        public static SphereCollider lKeyCollider;

        public static GameObject rKeyReference;
        public static SphereCollider rKeyCollider;

        public static GameObject VRKeyboard;
        public static Texture2D searchIcon;

        public static bool shift;
        public static bool lockShift;

        public static bool lowercaseMode;
        public static bool uppercaseMode;

        public static string inputTextColor = "green";
    }
}
