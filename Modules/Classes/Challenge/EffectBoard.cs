/*
 * ii's Stupid Menu  Modules/Classes/Challenge/EffectBoard.cs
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

using iiMenu.Modules.Classes.Stream;
using iiMenu.Modules.Classes.Toys;
using System.Collections.Generic;
using System.Text;
using iiMenu.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static iiMenu.Frontend.Keyboard;

namespace iiMenu.Modules.Classes.Challenge
{
    /// <summary>Shows the challenge, the vote and the effects that are on, in the headset and on the computer screen.</summary>
    public static class EffectBoard
    {
        private const float Width = 620f, Row = 50f, Edge = 24f;

        public static readonly string[] CornerNames = { "Top Left", "Top Right", "Bottom Left", "Bottom Right", "Hidden" };

        public static int Place = HeadsetPanel.Front;
        public static float Size = 0.8f;
        public static int Corner = 2;

        private static readonly Color32 track = new Color32(0, 0, 0, 110);

        private sealed class View
        {
            public RectTransform area;
            public TextMeshProUGUI text, running;
            public readonly RectTransform[] rows = new RectTransform[ChatVotes.MaxChoices];
            public readonly Image[] bars = new Image[ChatVotes.MaxChoices];
            public readonly TextMeshProUGUI[] names = new TextMeshProUGUI[ChatVotes.MaxChoices];
        }

        private static readonly StringBuilder builder = new StringBuilder();
        private static readonly int[] counts = new int[ChatVotes.MaxChoices];
        private static HeadsetPanel panel;
        private static GameObject canvas;
        private static RectTransform sheet;
        private static View inHeadset, onScreen;
        private static int lastFrame;
        private static float nextDraw;

        /// <summary>Draws at the next update, or removes the board when nothing uses it any more.</summary>
        public static void Changed()
        {
            nextDraw = 0f;
            if (ChallengeMode.On || ChatControl.On) return;

            panel?.Destroy();
            panel = null;
            RemoveCanvas();
            inHeadset = null;
        }

        private static void RemoveCanvas()
        {
            if (canvas != null) Object.Destroy(canvas);
            canvas = null;
            onScreen = null;
        }

        public static void Update()
        {
            if (lastFrame == Time.frameCount || References.MainCamera == null) return;
            lastFrame = Time.frameCount;

            if (HeadsetPanel.InHeadset)
            {
                if (panel == null || !panel.Alive)
                {
                    panel = new HeadsetPanel("iiMenu_EffectBoard", new Vector2(Width, 300f), new Vector2(0.45f, -0.05f));
                    inHeadset = Build(panel.view);
                    nextDraw = 0f;
                }
                panel.Update(Place, Size, 0.7f, true);
            }

            if (Corner == CornerNames.Length - 1) RemoveCanvas();
            else if (canvas == null) BuildCanvas();

            if (Time.unscaledTime < nextDraw) return;
            nextDraw = Time.unscaledTime + 0.25f;
            Draw();
        }

        private static void BuildCanvas()
        {
            canvas = new GameObject("iiMenu_EffectScreen", typeof(Canvas), typeof(CanvasScaler));
            Object.DontDestroyOnLoad(canvas);
            Canvas made = canvas.GetComponent<Canvas>();
            made.renderMode = RenderMode.ScreenSpaceOverlay;
            made.sortingOrder = 2;
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            sheet = Box(canvas.transform, Back).rectTransform;
            onScreen = Build(sheet);
            onScreen.area.offsetMin = new Vector2(Edge, Edge);
            onScreen.area.offsetMax = new Vector2(-Edge, -Edge);
            nextDraw = 0f;
        }

        private static View Build(Transform parent)
        {
            View view = new View { area = new GameObject("Board", typeof(RectTransform)).GetComponent<RectTransform>() };
            view.area.SetParent(parent, false);
            view.area.anchorMin = Vector2.zero;
            view.area.anchorMax = Vector2.one;
            view.area.offsetMin = view.area.offsetMax = Vector2.zero;
            view.area.gameObject.layer = parent.gameObject.layer;

            view.text = Label(view.area);
            view.running = Label(view.area);
            for (int i = 0; i < view.rows.Length; i++)
            {
                Image row = Box(view.area, track);
                view.rows[i] = row.rectTransform;
                view.bars[i] = Box(row.transform, ToyPlayer.ButtonColor(false));
                view.names[i] = Label(row.transform);
                view.names[i].alignment = TextAlignmentOptions.MidlineLeft;
                Stretch(view.names[i].rectTransform, 1f);
                view.names[i].margin = new Vector4(14f, 0f, 14f, 0f);
            }
            return view;
        }

        private static Color Back
        {
            get
            {
                Color color = ToyPlayer.PanelColor;
                color.a = 0.85f;
                return color;
            }
        }

        private static Image Box(Transform parent, Color color)
        {
            Image image = new GameObject("Box", typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.gameObject.layer = parent.gameObject.layer;
            image.raycastTarget = false;
            image.color = color;
            return image;
        }

        private static TextMeshProUGUI Label(Transform parent)
        {
            TextMeshProUGUI label = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent, false);
            label.gameObject.layer = parent.gameObject.layer;
            label.raycastTarget = false;
            label.parseCtrlCharacters = false;
            label.alignment = TextAlignmentOptions.TopLeft;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.fontSize = 28f;
            return label;
        }

        private static void Stretch(RectTransform rect, float width)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = new Vector2(width, 1f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>Puts a part below the last one, over the full width, and returns where the next one starts.</summary>
        private static float Put(RectTransform rect, float top, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -top);
            rect.sizeDelta = new Vector2(0f, height);
            return top + height;
        }

        private static string Cased(StringBuilder text) => lowercaseMode ? text.ToString().ToLower() : uppercaseMode ? text.ToString().ToUpper() : text.ToString();

        private static void Write(TextMeshProUGUI label, string text)
        {
            HeadsetPanel.StyleText(label);
            if (label.text != text) label.text = text;
        }

        private static void Draw()
        {
            builder.Clear();
            if (ChallengeMode.On) ChallengeMode.Describe(builder);
            if (ChatControl.On) ChatControl.Describe(builder);
            string text = Cased(builder).TrimEnd('\n');

            builder.Clear();
            foreach (Effect effect in ChallengeEffects.Runner.all)
            {
                if (!effect.Running) continue;
                builder.Append("<color=#8FE0A8>").Append(effect.name).Append("</color>");
                float left = effect.Left(Time.unscaledTime);
                if (left > 0f) builder.Append("  ").Append(Mathf.CeilToInt(left)).Append('s');
                builder.Append('\n');
            }
            string running = Cased(builder).TrimEnd('\n');

            IReadOnlyList<Effect> options = ChatControl.Options;
            int voters = ChatControl.ReadVotes(counts);
            int most = 0;
            for (int i = 0; i < options.Count; i++) most = Mathf.Max(most, counts[i]);

            if (inHeadset != null && panel?.Alive == true)
                panel.Height = Fill(inHeadset, text, running, options, voters, most) + Edge * 2f;
            if (onScreen == null) return;

            sheet.GetComponent<Image>().color = Back;
            bool right = Corner % 2 == 1, bottom = Corner >= 2;
            Vector2 corner = new Vector2(right ? 1f : 0f, bottom ? 0f : 1f);
            sheet.anchorMin = sheet.anchorMax = sheet.pivot = corner;
            sheet.anchoredPosition = new Vector2(right ? -20f : 20f, bottom ? 20f : -20f);
            sheet.sizeDelta = new Vector2(Width, Fill(onScreen, text, running, options, voters, most) + Edge * 2f);
        }

        private static float Fill(View view, string text, string running, IReadOnlyList<Effect> options, int voters, int most)
        {
            Write(view.text, text);
            float top = Put(view.text.rectTransform, 0f, view.text.GetPreferredValues(text, Width - Edge * 2f, 0f).y);

            for (int i = 0; i < view.rows.Length; i++)
            {
                bool used = i < options.Count;
                if (view.rows[i].gameObject.activeSelf != used) view.rows[i].gameObject.SetActive(used);
                if (!used) continue;

                top = Put(view.rows[i], top + 8f, Row);
                Stretch(view.bars[i].rectTransform, voters > 0 ? (float)counts[i] / voters : 0f);
                view.bars[i].color = ToyPlayer.ButtonColor(counts[i] == most);
                builder.Clear();
                builder.Append("<b>").Append(i + 1).Append("</b>  ").Append(options[i].name).Append("<pos=84%>").Append(counts[i]);
                Write(view.names[i], Cased(builder));
            }

            Write(view.running, running);
            return running.Length == 0 ? top : Put(view.running.rectTransform, top + 12f, view.running.GetPreferredValues(running, Width - Edge * 2f, 0f).y);
        }
    }
}
