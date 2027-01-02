/*
 * ii's Stupid Menu  Modules/Classes/Computer/ComputerTerminal.cs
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
using iiMenu.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using ExtGradient = iiMenu.Frontend.Colors.ExtGradient;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Computer
{
    /// <summary>What every computer shows right now.</summary>
    public sealed class ComputerView
    {
        public const int RowCount = 8;

        public struct Row
        {
            public string Text;
            public string Value;
            public bool On;

            public Row(string text, string value = null, bool on = false)
            {
                Text = text;
                Value = value;
                On = on;
            }
        }

        public string Title = "";
        public string Status = "";
        public string Footer = "";
        public string Body = "";
        public TMP_FontAsset BodyFont;
        public int FirstRow;
        public int Selected = -1;
        public readonly List<Row> Rows = new List<Row>();
    }

    /// <summary>
    /// The menu's screen and keyboard on top of one of the game's computers. Everything is measured from the game's own
    /// keys and screen text, so it fits every computer in every map.
    /// </summary>
    public sealed class ComputerTerminal
    {
        private const float KeyStep = 0.05f;
        private const float KeySize = 0.043f;
        private const float KeyDepth = 0.02f;
        private const float KeyTravel = 0.009f;
        private const float ScreenHeight = 0.344f;
        private const float Pixel = 0.001f;
        private const float RowHeight = 0.0295f;
        private const float RowTop = 0.118f;
        private const float Edge = 0.02f;
        private const float BezelDepth = 0.019f;
        private const float CasingFront = 0.015f;
        private const int InteractableLayer = 18;

        // Name, label, middle of the key counted in key steps from the 1 key, and how many steps wide it is.
        private static readonly (string name, string label, float x, float y, float width)[] layout = Layout().ToArray();

        private static IEnumerable<(string, string, float, float, float)> Layout()
        {
            string[] lines = { "1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM" };
            for (int row = 0; row < lines.Length; row++)
                for (int i = 0; i < lines[row].Length; i++)
                    yield return (lines[row][i].ToString(), lines[row][i].ToString(), i + row * 0.5f, row, 1f);

            string[] left = { "Home", "Mods", "Room", "Mail" };
            for (int i = 0; i < left.Length; i++)
                yield return (left[i], left[i], -1.4f, i, 1.5f);

            for (int i = 1; i <= 4; i++)
                yield return ($"Option{i}", $"Option {i}", 13f, i - 1, 1.9f);

            yield return ("Delete", "Delete", 10.65f, 0f, 1.9f);
            yield return ("Back", "Back", 10.9f, 1f, 1.4f);
            yield return ("Enter", "Enter", 10.65f, 2f, 1.9f);
            yield return ("Space", "Space", 4f, 4f, 5f);
            yield return ("Up", ">", 9.9f, 3f, 1f);
            yield return ("Left", "<", 8.9f, 4f, 1f);
            yield return ("Down", ">", 9.9f, 4f, 1f);
            yield return ("Right", ">", 10.9f, 4f, 1f);
        }

        public readonly GorillaComputerTerminal Game;

        private readonly Action<string, bool> press;
        private readonly List<GameObject> hiddenParts = new List<GameObject>();
        private readonly List<(TMP_Text text, int color)> labels = new List<(TMP_Text, int)>();
        private readonly bool[] rowLit = new bool[ComputerView.RowCount];
        private readonly GameObject[] rowsOff = new GameObject[ComputerView.RowCount];
        private readonly GameObject[] rowsOn = new GameObject[ComputerView.RowCount];
        private readonly TMP_Text[] rowTexts = new TMP_Text[ComputerView.RowCount];
        private readonly TMP_Text[] rowValues = new TMP_Text[ComputerView.RowCount];

        private GameObject root;
        private Transform cursor;
        private TMP_Text title, status, footer, body;
        private Vector3 rootPosition;
        private Quaternion rootRotation;
        private bool monitorWasOn;
        private bool originalHidden;

        public ComputerTerminal(GorillaComputerTerminal game, Action<string, bool> press)
        {
            Game = game;
            this.press = press;
        }

        public static bool Fits(GorillaComputerTerminal game) =>
            game.myScreenText != null && game.myFunctionText != null && Keys(game).Count >= 40;

        private static Dictionary<GorillaKeyboardBindings, Transform> Keys(GorillaComputerTerminal game)
        {
            Dictionary<GorillaKeyboardBindings, Transform> keys = new Dictionary<GorillaKeyboardBindings, Transform>();
            foreach (GorillaKeyboardButton key in game.GetComponentsInChildren<GorillaKeyboardButton>(true))
                keys[key.Binding] = key.transform;
            return keys;
        }

        public bool Shown => root != null && root.activeSelf;

        public bool Show(bool shown)
        {
            if (shown == Shown) return false;

            if (shown && root == null)
                Build();

            root.SetActive(shown);
            HideOriginal(shown);
            return shown;
        }

        public void Remove()
        {
            if (root != null)
                Object.Destroy(root);
            root = null;
            labels.Clear();
            if (Game != null)
                HideOriginal(false);
        }

        private void HideOriginal(bool hide)
        {
            if (hide == originalHidden) return;
            originalHidden = hide;

            if (!hide)
            {
                if (Game.monitorMesh != null)
                    Game.monitorMesh.enabled = monitorWasOn;
                foreach (GameObject part in hiddenParts.Where(part => part != null))
                    part.SetActive(true);
                hiddenParts.Clear();
                return;
            }

            if (Game.monitorMesh != null)
            {
                monitorWasOn = Game.monitorMesh.enabled;
                Game.monitorMesh.enabled = false;
            }

            IEnumerable<GameObject> parts = Game.GetComponentsInChildren<GorillaKeyboardButton>().Select(key => key.gameObject)
                .Append(Game.myScreenText.gameObject).Append(Game.myFunctionText.gameObject);
            foreach (GameObject part in parts.Where(part => part.activeSelf).ToArray())
            {
                part.SetActive(false);
                hiddenParts.Add(part);
            }
        }

        private void Build()
        {
            root = new GameObject("iiMenu_Computer");
            root.transform.SetPositionAndRotation(Game.transform.position, Game.transform.rotation);
            rootPosition = Vector3.zero;
            rootRotation = Quaternion.identity;

            BuildKeyboard();
            BuildScreen();
        }

        /// <summary>Some maps move their computers around.</summary>
        public void Follow()
        {
            root.transform.SetPositionAndRotation(Game.transform.position + Game.transform.rotation * rootPosition, Game.transform.rotation * rootRotation);

            for (int i = 0; i < tints.Length; i++)
                tints[i] = textColors[i].GetCurrentColor();
            foreach ((TMP_Text text, int color) in labels)
                Tint(text, color);
            for (int i = 0; i < ComputerView.RowCount; i++)
            {
                Tint(rowTexts[i], rowLit[i] ? 2 : 1);
                Tint(rowValues[i], rowLit[i] ? 2 : 1);
            }
        }

        private static readonly Color[] tints = new Color[3];

        private static void Tint(TMP_Text text, int index)
        {
            Color color = textColors[index].epileptic ? textColors[index].GetCurrentColor() : tints[index];
            if (text.color != color)
                text.color = color;
        }

        private Transform Holder(string name, Vector3 position, Quaternion rotation, float scale)
        {
            Transform holder = new GameObject(name).transform;
            holder.SetParent(root.transform, false);
            holder.SetPositionAndRotation(position, rotation);
            holder.localScale = Vector3.one * scale;
            return holder;
        }

        private static Transform Child(Transform parent, string name, Vector3 position)
        {
            Transform child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        private static Transform Canvas(Transform parent, float z)
        {
            GameObject canvas = new GameObject("Canvas", typeof(RectTransform));
            canvas.transform.SetParent(parent, false);
            canvas.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            canvas.transform.localPosition = new Vector3(0f, 0f, z);
            canvas.transform.localScale = Vector3.one * Pixel;
            return canvas.transform;
        }

        private TMP_Text Label(Transform canvas, Vector2 position, Vector2 size, float fontSize, TextAlignmentOptions alignment, int color = -1, string text = "")
        {
            GameObject element = new GameObject("Text", typeof(RectTransform));
            element.transform.SetParent(canvas, false);
            TextMeshProUGUI label = element.AddComponent<TextMeshProUGUI>();
            label.rectTransform.anchoredPosition = position / Pixel;
            label.rectTransform.sizeDelta = size / Pixel;
            label.SafeSetFont(activeFont);
            label.SafeSetFontStyle(activeFontStyle);
            label.richText = true;
            label.text = text;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Truncate;
            label.enableAutoSizing = true;
            label.fontSizeMin = 1f;
            label.fontSizeMax = fontSize;
            FollowMenuSettings(label);
            if (color >= 0)
                labels.Add((label, color));
            return label;
        }

        /// <summary>The front is a normal menu piece. The rest is plain, or a deep casing would have sides in the outline color.</summary>
        private static void Casing(Transform parent, Vector3 front, Vector2 size, float depth, ExtGradient color)
        {
            ThemedBox(parent, front + Vector3.forward * CasingFront / 2f, size, CasingFront, false, color);
            ThemedPiece(parent, front + Vector3.forward * (depth + CasingFront) / 2f, size, depth - CasingFront, color ?? buttonColors[0]);
        }

        private void BuildKeyboard()
        {
            Dictionary<GorillaKeyboardBindings, Transform> keys = Keys(Game);
            Vector3 one = keys[GorillaKeyboardBindings.one].position;
            Vector3 along = keys[GorillaKeyboardBindings.zero].position - one;
            Vector3 toYou = keys[GorillaKeyboardBindings.Z].position - keys[GorillaKeyboardBindings.two].position;
            float scale = along.magnitude / (KeyStep * 9f);

            Vector3 into = Vector3.Cross(along, -toYou);
            Quaternion rotation = Quaternion.LookRotation(into, Vector3.Cross(into, along));
            Transform keyboard = Holder("Keyboard", one, rotation, scale);
            Casing(keyboard, new Vector3(0.302f, -0.1f, -0.002f), new Vector2(0.87f, 0.28f), 0.14f, backgroundColor);

            foreach (var key in layout)
            {
                Vector2 size = new Vector2(KeySize + (key.width - 1f) * KeyStep, KeySize);
                Transform holder = Child(keyboard, key.name, new Vector3(key.x * KeyStep, -key.y * KeyStep, -0.002f - KeyDepth / 2f));
                holder.gameObject.layer = InteractableLayer;

                BoxCollider box = holder.gameObject.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(size.x, size.y, KeyDepth + 0.01f);

                Transform top = Child(holder, "Up", Vector3.zero);
                ThemedBox(top, Vector3.zero, size, KeyDepth, false, outlineRoom: KeyStep - KeySize - 0.002f);

                TMP_Text label = Label(Canvas(holder, -KeyDepth / 2f - 0.0015f), Vector2.zero, size - Vector2.one * 0.006f, key.label.Length == 1 ? 26f : 15f, TextAlignmentOptions.Center, 1, key.label);
                if (key.name == "Up" || key.name == "Down")
                    label.transform.localRotation = Quaternion.Euler(0f, 0f, key.name == "Up" ? 90f : -90f);

                holder.gameObject.AddComponent<ComputerKey>().Setup(key.name, size, top.gameObject, label.transform.parent, press);
            }
        }

        private void BuildScreen()
        {
            Transform screen = Game.myScreenText.transform;
            Vector3[] corners = new Vector3[4];
            Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
            foreach (TMP_Text text in new TMP_Text[] { Game.myScreenText, Game.myFunctionText })
            {
                text.rectTransform.GetWorldCorners(corners);
                foreach (Vector3 corner in corners)
                {
                    Vector3 local = Quaternion.Inverse(screen.rotation) * (corner - screen.position);
                    low = Vector3.Min(low, local);
                    high = Vector3.Max(high, local);
                }
            }

            float scale = (high.y - low.y) / ScreenHeight;
            float width = (high.x - low.x) / scale;
            Vector3 middle = screen.position + screen.rotation * new Vector3((low.x + high.x) / 2f, (low.y + high.y) / 2f, low.z - BezelDepth * scale);
            Transform monitor = Holder("Monitor", middle, screen.rotation, scale);

            Casing(monitor, new Vector3(0f, -0.005f, -0.005f), new Vector2(width + 0.18f, ScreenHeight + 0.15f), 0.2f, null);
            ThemedBox(monitor, new Vector3(0f, 0f, -0.007f), new Vector2(width + 0.06f, ScreenHeight + 0.03f), 0.012f, false, backgroundColor);

            float inner = width + 0.06f - Edge * 2f;
            Transform canvas = Canvas(monitor, -0.0205f);
            title = Label(canvas, new Vector2(-inner * 0.175f, 0.157f), new Vector2(inner * 0.65f, 0.034f), 28f, TextAlignmentOptions.Left, 0);
            status = Label(canvas, new Vector2(inner * 0.33f, 0.157f), new Vector2(inner * 0.34f, 0.024f), 15f, TextAlignmentOptions.Right, 0);
            footer = Label(canvas, new Vector2(0f, -0.166f), new Vector2(inner, 0.022f), 16f, TextAlignmentOptions.Center, 0);
            body = Label(canvas, new Vector2(0f, -0.009f), new Vector2(inner, 0.284f), 21f, TextAlignmentOptions.TopLeft, 0);

            for (int i = 0; i < ComputerView.RowCount; i++)
            {
                Vector3 position = new Vector3(0f, RowTop - i * (RowHeight + 0.005f), -0.0155f);
                Vector2 size = new Vector2(inner, RowHeight);
                rowsOff[i] = Child(monitor, "Row", position).gameObject;
                rowsOn[i] = Child(monitor, "Row", position).gameObject;
                ThemedBox(rowsOff[i].transform, Vector3.zero, size, 0.008f, false, outlineRoom: 0.003f);
                ThemedBox(rowsOn[i].transform, Vector3.zero, size, 0.008f, true, outlineRoom: 0.003f);

                rowTexts[i] = Label(canvas, new Vector2(-inner * 0.12f + 0.012f, position.y), new Vector2(inner * 0.74f, RowHeight - 0.004f), 20f, TextAlignmentOptions.Left);
                rowTexts[i].spriteAsset = ButtonSpriteSheet;
                rowValues[i] = Label(canvas, new Vector2(inner * 0.37f - 0.006f, position.y), new Vector2(inner * 0.23f, RowHeight - 0.004f), 16f, TextAlignmentOptions.Right);
            }

            cursor = Child(monitor, "Cursor", Vector3.zero);
            ThemedPiece(cursor, Vector3.zero, new Vector2(0.005f, RowHeight), 0.0095f, textColors[1]);
            cursor.localPosition = new Vector3(-inner / 2f + 0.0035f, 0f, 0f);
        }

        public void Render(ComputerView view)
        {
            title.SafeSetText(view.Title);
            status.SafeSetText(view.Status);
            footer.SafeSetText(view.Footer);

            body.SafeSetFont(view.BodyFont != null ? view.BodyFont : activeFont);
            body.SafeSetFontStyle(view.BodyFont != null ? FontStyles.Normal : activeFontStyle);
            body.textWrappingMode = view.BodyFont != null ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
            body.SafeSetText(view.Body);

            for (int i = 0; i < ComputerView.RowCount; i++)
            {
                int index = i - view.FirstRow;
                bool used = index >= 0 && index < view.Rows.Count;
                ComputerView.Row row = used ? view.Rows[index] : default;
                rowLit[i] = row.On;
                rowsOff[i].SetActive(used && !row.On);
                rowsOn[i].SetActive(used && row.On);
                rowTexts[i].SafeSetText(row.Text ?? "");
                rowValues[i].SafeSetText(row.Value ?? "");
            }

            bool selected = view.Selected >= 0 && view.Selected < view.Rows.Count;
            cursor.gameObject.SetActive(selected);
            if (selected)
                cursor.localPosition = new Vector3(cursor.localPosition.x, RowTop - (view.Selected + view.FirstRow) * (RowHeight + 0.005f), -0.0165f);
        }

        /// <summary>A key that goes down while it is pressed.</summary>
        public sealed class ComputerKey : MonoBehaviour
        {
            private const float Cooldown = 0.1f;
            private static float nextPress;

            private string key;
            private Vector2 size;
            private GameObject up, down;
            private Transform label;
            private Vector3 labelRest;
            private Action<string, bool> press;

            public void Setup(string name, Vector2 keySize, GameObject raised, Transform text, Action<string, bool> pressed)
            {
                key = name;
                size = keySize;
                up = raised;
                label = text;
                labelRest = text.localPosition;
                press = pressed;
            }

            private void OnTriggerEnter(Collider other)
            {
                GorillaTriggerColliderHandIndicator hand = other.GetComponentInParent<GorillaTriggerColliderHandIndicator>();
                if (hand == null || Time.unscaledTime < nextPress) return;
                nextPress = Time.unscaledTime + Cooldown;

                Push(true);
                CancelInvoke(nameof(Release));
                Invoke(nameof(Release), 0.12f);
                press(key, hand.isLeftHand);
            }

            private void OnDisable()
            {
                CancelInvoke(nameof(Release));
                Release();
            }

            private void Release() => Push(false);

            public void Push(bool pushed)
            {
                if (pushed && down == null)
                {
                    down = Child(transform, "Down", new Vector3(0f, 0f, KeyTravel)).gameObject;
                    ThemedBox(down.transform, Vector3.zero, size, KeyDepth, true, outlineRoom: KeyStep - KeySize - 0.002f);
                }

                up.SetActive(!pushed);
                if (down != null)
                    down.SetActive(pushed);
                label.localPosition = labelRest + (pushed ? Vector3.forward * KeyTravel : Vector3.zero);
            }
        }
    }
}
