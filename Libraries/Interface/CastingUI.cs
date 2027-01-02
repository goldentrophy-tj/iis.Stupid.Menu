/*
 * ii's Stupid Menu  Libraries/Interface/CastingUI.cs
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

using iiMenu.Modules.Classes.Cameras;
using iiMenu.Modules.Classes.Lighting;
using iiMenu.Modules.Classes.Matches;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Networking;
using iiMenu.Modules;
using iiMenu.Modules.Categories;
using iiMenu.Modules.Classes;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using TextMeshPro = iiMenu.Extensions.TextMeshPro;
using static iiMenu.Frontend.Settings;
using static iiMenu.Frontend.Resources.Fonts;

namespace iiMenu.Libraries.Interface
{
    /// <summary>The desktop side of the casting mod: a control window, and overlays for whoever is watching the screen.</summary>
    [DefaultExecutionOrder(32000)]
    public sealed class CastingUI : MonoBehaviour
    {
        private const float Width = 860f;
        private const float Height = 650f;
        private const float RailWidth = 170f;
        private const float PageWidth = Width - RailWidth - 48f;
        private const float Row = 42f;
        private const float Gap = 8f;

        private static readonly Color Tagged = new Color32(255, 110, 40, 255);
        private static readonly Color Good = new Color32(90, 220, 120, 255);
        private static readonly Color Bad = new Color32(255, 80, 80, 255);

        private static Casting.Config Config => Casting.config;

        private Canvas canvas;
        private RectTransform overlay, tagLayer;
        private CanvasGroup overlayGroup, window;
        private bool open = true;
        private float openness;
        private int page;
        private EventSystem ownEvents;

        private readonly List<RectTransform> pages = new List<RectTransform>();
        private readonly List<(Graphic graphic, Func<Color> color)> tints = new List<(Graphic, Func<Color>)>();
        private readonly List<Label> labels = new List<Label>();
        private readonly List<(Image outer, RectTransform fill, Image inside)> boxes = new List<(Image, RectTransform, Image)>();
        private readonly List<(string name, RectTransform rect, Func<bool> visible)> widgets = new List<(string, RectTransform, Func<bool>)>();
        private float nextText, nextStyle, nextSlow;

        private List<VRRig> tagged = new List<VRRig>();
        private float lavaDistance;
        private List<string> targetMods = new List<string>();
        private VRRig shownTarget;
        private float cardPunch;

        private sealed class Label
        {
            public TMP_Text Text;
            public Func<string> Source;
            public bool Translate;
            public string Shown;
        }

        #region Colors

        private static Color Solid(Color color, float least)
        {
            color.a = Mathf.Max(color.a, least);
            return color;
        }

        private static Color PanelColor() => Solid(backgroundColor.GetCurrentColor(), 0.9f);
        private static Color CardColor() => Solid(buttonColors[0].GetCurrentColor(), 0.9f);
        private static Color AccentColor() => Solid(buttonColors[1].GetCurrentColor(), 0.95f);
        private static Color StatusColor() => Color.Lerp(AccentColor(), Color.black, 0.45f);
        private static Color TitleColor() => Solid(textColors[0].GetCurrentColor(), 1f);
        private static Color TextColor() => Solid(textColors[1].GetCurrentColor(), 1f);
        private static Color ActiveTextColor() => Solid(textColors[2].GetCurrentColor(), 1f);
        private static Color OutlineColor() => Solid((OutlineMenuColor ?? buttonColors[1]).GetCurrentColor(), 1f);
        private static Color FaintColor()
        {
            Color color = TextColor();
            color.a = 0.85f;
            return color;
        }

        private static Color DistanceColor(float meters) => meters < 5f ? Bad : meters < 10f ? Tagged : Good;

        #endregion

        #region Building blocks

        private static RectTransform NewRect(string name, Transform parent, float x, float y, float width, float height)
        {
            RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static void Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = Vector2.one * -inset;
        }

        // The outline is the outer picture showing around the edge of the fill
        private RectTransform Box(string name, Transform parent, float x, float y, float width, float height, Func<Color> color, bool outlined = true)
        {
            RectTransform rect = NewRect(name, parent, x, y, width, height);
            Image outer = rect.gameObject.AddComponent<Image>();
            outer.raycastTarget = false;
            outer.enabled = false;
            if (outlined) tints.Add((outer, OutlineColor));

            Image fill = new GameObject("Fill", typeof(RectTransform)).AddComponent<Image>();
            fill.rectTransform.SetParent(rect, false);
            Stretch(fill.rectTransform);
            tints.Add((fill, color));
            boxes.Add((outlined ? outer : null, fill.rectTransform, fill));
            return rect;
        }

        private TextMeshProUGUI Text(Transform parent, float x, float y, float width, float height, float size, Func<string> source, Func<Color> color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Left, bool translate = true)
        {
            TextMeshProUGUI text = NewRect("Text", parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            text.enableAutoSizing = true;
            text.fontSizeMin = 6f;
            text.fontSizeMax = size;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.richText = false;
            text.raycastTarget = false;
            if (color != null) tints.Add((text, color));

            Label label = new Label { Text = text, Source = source, Translate = translate };
            labels.Add(label);
            Style(text);
            Refresh(label);
            return text;
        }

        private static void Style(TMP_Text text)
        {
            text.SafeSetFont(activeFont);
            text.SafeSetFontStyle(activeFontStyle);
            Frontend.Core.FollowMenuSettings(text);
        }

        private static void Refresh(Label label)
        {
            string text = label.Source?.Invoke();
            if (text == null) return;
            text = Strings.FollowMenuSettings(text, label.Translate);
            if (label.Shown == text) return;
            label.Shown = text;
            label.Text.text = text;
        }

        private sealed class Press : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
        {
            public Action Clicked;
            public Func<bool> On;
            private bool over, down;
            private float hover, push, on;

            public Color Color() => Lighten(UnityEngine.Color.Lerp(CardColor(), AccentColor(), on), hover * 0.14f);
            public Color Label() => UnityEngine.Color.Lerp(TextColor(), ActiveTextColor(), on);
            public float Amount => on;

            private static Color Lighten(Color color, float amount)
            {
                Color lighter = UnityEngine.Color.Lerp(color, UnityEngine.Color.white, amount);
                lighter.a = color.a;
                return lighter;
            }

            private void OnEnable() => on = On != null && On() ? 1f : 0f;
            private void OnDisable() => over = down = false;

            private void Update()
            {
                float step = 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime);
                hover = Mathf.Lerp(hover, over ? 1f : 0f, step);
                push = Mathf.Lerp(push, down ? 1f : 0f, step);
                on = Mathf.Lerp(on, On != null && On() ? 1f : 0f, step);
                transform.localScale = Vector3.one * (1f + hover * 0.012f - push * 0.045f);
            }

            public void OnPointerEnter(PointerEventData data) => over = true;
            public void OnPointerExit(PointerEventData data) => over = false;
            public void OnPointerDown(PointerEventData data) => down = true;
            public void OnPointerUp(PointerEventData data) => down = false;
            public void OnPointerClick(PointerEventData data)
            {
                if (data.button == PointerEventData.InputButton.Left)
                    Clicked?.Invoke();
            }
        }

        private Press Button(Transform parent, float x, float y, float width, float height, Func<string> text, Action clicked, Func<bool> on = null,
            float size = 20f, TextAlignmentOptions alignment = TextAlignmentOptions.Center, bool translate = true)
        {
            Press press = null;
            RectTransform rect = Box("Button", parent, x, y, width, height, () => press.Color());
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x + width / 2f, -y - height / 2f);
            press = rect.gameObject.AddComponent<Press>();
            press.Clicked = clicked;
            press.On = on;
            if (text != null)
                Text(rect, 12f, 0f, width - 24f, height, size, text, () => press.Label(), alignment, translate);
            return press;
        }

        private Press Button(Transform parent, float x, float y, float width, float height, string text, Action clicked, Func<bool> on = null, float size = 20f) =>
            Button(parent, x, y, width, height, () => text, clicked, on, size);

        private void Switch(Transform parent, float x, float y, float width, string text, Func<bool> on, Action clicked)
        {
            Press press = null;
            RectTransform rect = Box("Switch", parent, x, y, width, Row, CardColor);
            press = rect.gameObject.AddComponent<Press>();
            press.Clicked = clicked;
            press.On = on;
            Text(rect, 14f, 0f, width - 84f, Row, 19f, () => text, TextColor);

            RectTransform track = Round(rect, width - 58f, Row / 2f - 11f, 44f, 22f, () => Color.Lerp(Color.Lerp(CardColor(), Color.black, 0.45f), TextColor(), press.Amount));
            RectTransform knob = Round(track, 3f, 3f, 16f, 16f, () => Color.Lerp(TextColor(), StatusColor(), press.Amount));
            knob.gameObject.AddComponent<Follow>().Move = () => knob.anchoredPosition = new Vector2(3f + 22f * press.Amount, -3f);
        }

        private sealed class Follow : MonoBehaviour
        {
            public Action Move;
            private void LateUpdate() => Move?.Invoke();
        }

        private RectTransform Round(Transform parent, float x, float y, float width, float height, Func<Color> color)
        {
            Image image = NewRect("Round", parent, x, y, width, height).gameObject.AddComponent<Image>();
            image.sprite = TextMeshPro.RoundedSprite();
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 24f / Mathf.Min(width, height);
            image.raycastTarget = false;
            tints.Add((image, color));
            return image.rectTransform;
        }

        private sealed class Drag : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
        {
            public Action<float> Moved;
            private void Send(PointerEventData data)
            {
                RectTransform rect = (RectTransform)transform;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, data.position, data.pressEventCamera, out Vector2 point))
                    Moved?.Invoke(Mathf.InverseLerp(rect.rect.xMin, rect.rect.xMax, point.x));
            }
            public void OnPointerDown(PointerEventData data) => Send(data);
            public void OnDrag(PointerEventData data) => Send(data);
            public void OnPointerUp(PointerEventData data) => Casting.Save();
        }

        private void Slider(Transform parent, float x, float y, float width, string name, float min, float max, float step, Func<float> get, Action<float> set, Func<float, string> show)
        {
            RectTransform rect = Box("Slider", parent, x, y, width, 58f, CardColor);
            Text(rect, 14f, 6f, width * 0.6f, 24f, 18f, () => name, TextColor);
            Text(rect, width * 0.6f, 6f, width * 0.4f - 14f, 24f, 18f, () => show(get()), TitleColor, TextAlignmentOptions.Right, false);

            RectTransform hit = NewRect("Hit", rect, 14f, 32f, width - 28f, 20f);
            hit.gameObject.AddComponent<Image>().color = Color.clear;
            hit.gameObject.AddComponent<Drag>().Moved = amount =>
            {
                set(Mathf.Clamp(Mathf.Round(Mathf.Lerp(min, max, amount) / step) * step, min, max));
                nextText = 0f;
            };

            float length = width - 28f;
            Round(hit, 0f, 7f, length, 6f, () => Color.Lerp(CardColor(), Color.black, 0.45f));
            RectTransform fill = Round(hit, 0f, 7f, length, 6f, AccentColor);
            RectTransform knob = Round(hit, 0f, 2f, 16f, 16f, TextColor);
            float shown = -1f;
            knob.gameObject.AddComponent<Follow>().Move = () =>
            {
                float goal = Mathf.InverseLerp(min, max, get());
                shown = shown < 0f ? goal : Mathf.Lerp(shown, goal, 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime));
                fill.sizeDelta = new Vector2(Mathf.Max(6f, length * shown), 6f);
                knob.anchoredPosition = new Vector2((length - 16f) * shown, -2f);
            };
        }

        private TMP_InputField Input(Transform parent, float x, float y, float width, string placeholder, string value, Action<string> changed, int limit)
        {
            RectTransform rect = Box("Input", parent, x, y, width, Row, () => Color.Lerp(CardColor(), Color.black, 0.3f));
            RectTransform area = NewRect("Text Area", rect, 14f, 4f, width - 28f, Row - 8f);
            area.gameObject.AddComponent<RectMask2D>();

            TextMeshProUGUI hint = Text(area, 0f, 0f, width - 28f, Row - 8f, 19f, () => placeholder, FaintColor);
            TextMeshProUGUI text = NewRect("Text", area, 0f, 0f, width - 28f, Row - 8f).gameObject.AddComponent<TextMeshProUGUI>();
            Stretch(hint.rectTransform);
            Stretch(text.rectTransform);
            text.fontSize = 19f;
            text.alignment = TextAlignmentOptions.Left;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.richText = false;
            tints.Add((text, TextColor));
            labels.Add(new Label { Text = text });
            Style(text);

            TMP_InputField input = rect.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = hint;
            input.richText = false;
            input.characterLimit = limit;
            input.targetGraphic = rect.Find("Fill").GetComponent<Image>();
            input.transition = Selectable.Transition.None;
            input.SetTextWithoutNotify(value);
            input.onValueChanged.AddListener(changed.Invoke);
            input.onEndEdit.AddListener(_ => Casting.Save());
            return input;
        }

        private RectTransform Scroll(Transform parent, float x, float y, float width, float height)
        {
            RectTransform view = NewRect("Scroll", parent, x, y, width, height);
            view.gameObject.AddComponent<Image>().color = Color.clear;
            view.gameObject.AddComponent<RectMask2D>();
            RectTransform content = NewRect("Content", view, 0f, 0f, width, 0f);

            ScrollRect scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = view;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 30f;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            return content;
        }

        private RectTransform Widget(string name, float x, float y, float width, float height, Vector2 anchor, Func<bool> visible, Func<Color> color = null)
        {
            RectTransform rect = Box(name, overlay, x, y, width, height, color ?? (() => { Color panel = PanelColor(); panel.a = 0.85f; return panel; }));
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = new Vector2(x, y);
            if (Config.windows.TryGetValue(SaveName(name), out float[] saved) && saved?.Length == 2)
                rect.anchoredPosition = new Vector2(saved[0], saved[1]);
            rect.gameObject.AddComponent<Frontend.Classes.UIDragWindow>();
            widgets.Add((name, rect, visible));
            return rect;
        }

        private static void Flip(string module)
        {
            if (Manager.GetIndex(module) != null)
                Manager.Toggle(module);
        }

        private static bool IsOn(string module) => Manager.GetIndex(module)?.enabled == true;

        #endregion

        private void Awake()
        {
            GameObject holder = new GameObject("Canvas");
            holder.transform.SetParent(transform, false);
            canvas = holder.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -1;
            CanvasScaler scaler = holder.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            holder.AddComponent<GraphicRaycaster>();
            Modules.Classes.Lighting.LightingOverlay.Track(holder);

            tagLayer = NewRect("Nametags", holder.transform, 0f, 0f, 0f, 0f);
            Stretch(tagLayer);
            tagMask = tagLayer.gameObject.AddComponent<RectMask2D>();
            overlay = NewRect("Overlay", holder.transform, 0f, 0f, 0f, 0f);
            Stretch(overlay);
            overlayGroup = overlay.gameObject.AddComponent<CanvasGroup>();

            shownFrame = CameraFrame.mode;
            BuildLeaderboard();
            BuildScoreboard();
            BuildLava();
            BuildCard();
            BuildMiniMap();
            BuildWindow(holder.transform);
            SetPage(0);
            Notifications.SendFormat("green", "CASTING", "Press <color=green>C</color> on your keyboard to show or hide the casting window.");
        }

        #region Window

        private static readonly string[] PageNames = { "Camera", "Players", "Overlays", "Scoreboard", "Room", "Maps", "World", "Player Info", "Paths", "Tools" };

        private void BuildWindow(Transform parent)
        {
            RectTransform rect = Box("Window", parent, 0f, 0f, Width, Height, PanelColor);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Config.windows.TryGetValue("Window", out float[] saved) && saved?.Length == 2 ? new Vector2(saved[0], saved[1]) : new Vector2(-200f, 0f);
            rect.gameObject.AddComponent<Frontend.Classes.UIDragWindow>();
            window = rect.gameObject.AddComponent<CanvasGroup>();
            widgets.Add(("Window", rect, null));

            Text(rect, 20f, 14f, 400f, 36f, 28f, () => "Casting Mod", TitleColor);
            Text(rect, Width - 330f, 18f, 262f, 28f, 17f, () => $"{Casting.ViewNames[(int)Config.view]} | {Casting.NameOf(Casting.Target)}", FaintColor, TextAlignmentOptions.Right, false);
            Button(rect, Width - 52f, 16f, 34f, 34f, "X", () => SetOpen(false), null, 18f);

            for (int i = 0; i < PageNames.Length; i++)
            {
                int index = i;
                Button(rect, 16f, 66f + i * (Row + Gap), RailWidth, Row, () => PageNames[index], () => SetPage(index), () => page == index, 19f, TextAlignmentOptions.Left);
                RectTransform area = NewRect(PageNames[i], rect, RailWidth + 32f, 66f, PageWidth, Height - 82f);
                area.gameObject.AddComponent<CanvasGroup>();
                pages.Add(area);
            }

            Text(rect, 16f, Height - 60f, RailWidth, 20f, 14f, () => "C  Show or hide", FaintColor);
            Text(rect, 16f, Height - 38f, RailWidth, 20f, 14f, () => "0-9  Pick a player", FaintColor);

            BuildCameraPage(pages[0]);
            BuildPlayersPage(pages[1]);
            BuildOverlaysPage(pages[2]);
            BuildScoreboardPage(pages[3]);
            BuildRoomPage(pages[4]);
            BuildMapsPage(pages[5]);
            BuildWorldPage(pages[6]);
            BuildInfoPage(pages[7]);
            BuildPathsPage(pages[8]);
            BuildToolsPage(pages[9]);
        }

        private const float Half = (PageWidth - Gap) / 2f;

        private void SetPage(int index)
        {
            page = index;
            for (int i = 0; i < pages.Count; i++)
                pages[i].gameObject.SetActive(i == index);
            pages[index].GetComponent<CanvasGroup>().alpha = 0f;
            nextText = 0f;
        }

        private void BuildCameraPage(Transform area)
        {
            for (int i = 0; i < Casting.ViewNames.Length; i++)
            {
                int index = i;
                float width = (PageWidth - Gap * 3f) / 4f;
                Button(area, i % 4 * (width + Gap), i / 4 * (Row + Gap), width, Row, () => Casting.ViewNames[index], () =>
                {
                    if (index == (int)Casting.View.Path)
                    {
                        CameraPaths.Play();
                        return;
                    }
                    Config.view = (Casting.View)index;
                    Casting.Save();
                }, () => (int)Config.view == index, 18f);
            }

            float y = 2f * (Row + Gap);
            Slider(area, 0f, y, PageWidth, "Field Of View", Casting.MinFov, Casting.MaxFov, 1f, () => Config.fov, v => Config.fov = Mathf.RoundToInt(v), v => v.ToString("0"));
            y += 58f + Gap;
            Slider(area, 0f, y, Half, "Near Clip", Casting.MinNearClip, Casting.MaxNearClip, 1f, () => Config.nearClip, v => Config.nearClip = Mathf.RoundToInt(v), v => v.ToString("0") + " cm");
            Slider(area, Half + Gap, y, Half, "Smoothing", 0f, Casting.MaxSmoothing, 1f, () => Config.smoothing, v => Config.smoothing = Mathf.RoundToInt(v), v => v.ToString("0"));
            y += 58f + Gap;
            for (int i = 0; i < 3; i++)
            {
                int axis = i;
                float width = (PageWidth - Gap * 2f) / 3f;
                Slider(area, i * (width + Gap), y, width, "Offset " + "XYZ"[i], -5f, 5f, 0.05f, () => Config.offset[axis], v => Config.offset[axis] = v, v => v.ToString("0.00", CultureInfo.InvariantCulture));
            }
            y += 58f + Gap;
            Switch(area, 0f, y, Half, "Roll Lock", () => Config.rollLock, () => Change(() => Config.rollLock ^= true));
            Switch(area, Half + Gap, y, Half, "Third Person Body Lock", () => Config.bodyLock, () => Change(() => Config.bodyLock ^= true));
            y += Row + Gap;
            Switch(area, 0f, y, Half, "Snappy Smoothing", () => Config.snappySmoothing, () => Change(() => Config.snappySmoothing ^= true));
            Switch(area, Half + Gap, y, Half, "Auto Director", () => AutoDirector.enabled, () => Flip("Auto Director"));
            y += Row + Gap + 6f;
            Text(area, 4f, y, PageWidth, 22f, 15f, () => "P swaps First and Third Person. Offsets move the Third Person camera.", FaintColor);
            Text(area, 4f, y + 24f, PageWidth, 22f, 15f, () => "Free Cam: WASD, Space and Ctrl to move, Shift for speed, hold right click to look.", FaintColor);
            Text(area, 4f, y + 48f, PageWidth, 22f, 15f, () => "Drone: WASD to lean, Space and Ctrl to climb, Left and Right to turn, Shift for speed.", FaintColor);
        }

        private RectTransform pathContent;
        private readonly List<GameObject> pathButtons = new List<GameObject>();
        private int shownPaths = -1;
        private string pathName = "", replaceName;

        private void BuildPathsPage(Transform area)
        {
            float third = (PageWidth - Gap * 2f) / 3f, y = 0f;
            Button(area, 0f, y, third, Row, "Drop Point", CameraPaths.Drop, null, 18f);
            Button(area, third + Gap, y, third, Row, "Replace Point", CameraPaths.Replace, null, 18f);
            Button(area, (third + Gap) * 2f, y, third, Row, "Delete Point", CameraPaths.Delete, null, 18f);
            y += Row + Gap;
            Button(area, 0f, y, 60f, Row, "<", () => CameraPaths.Select(-1));
            Text(area, 60f, y, Half - 120f, Row, 19f, () => CameraPaths.Points.Count == 0 ? "No points" : $"Point {CameraPaths.Selected + 1} of {CameraPaths.Points.Count}", TitleColor, TextAlignmentOptions.Center);
            Button(area, Half - 60f, y, 60f, Row, ">", () => CameraPaths.Select(1));
            Button(area, Half + Gap, y, Half, Row, () => CameraPaths.Playing ? "Stop" : "Play", CameraPaths.Toggle, () => CameraPaths.Playing);
            y += Row + Gap;
            Slider(area, 0f, y, Half, "Path Length", 1f, 120f, 0.5f, () => CameraCurve.Length(CameraPaths.Points, false, 0f), CameraPaths.SetLength, v => v.ToString("0.0", CultureInfo.InvariantCulture) + " s");
            Slider(area, Half + Gap, y, Half, "Path Speed", 0f, CameraPaths.Speeds.Length - 1, 1f, () => CameraPaths.speed, v => Set("Change Path Speed", v), v => CameraPaths.Speeds[Mathf.RoundToInt(v)].ToString("0.##", CultureInfo.InvariantCulture) + "x");
            y += 58f + Gap;
            Switch(area, 0f, y, Half, "Loop", () => CameraPaths.loop, () => Flip("Loop Path"));
            Switch(area, Half + Gap, y, Half, "Smooth Start And End", () => CameraPaths.ease, () => Flip("Disable Smooth Path Ends"));
            y += Row + Gap;
            Switch(area, 0f, y, Half, "Play With Replay", () => CameraPaths.withReplay, () => Flip("Play Path With Replay"));
            Switch(area, Half + Gap, y, Half, "Show Points On Screen", () => CameraPaths.showOnScreen, () => Flip("Show Path On Screen"));
            y += Row + Gap;
            Button(area, 0f, y, Half, Row, "Even Out Speed", CameraPaths.EvenOut);
            Button(area, Half + Gap, y, Half, Row, "Clear Points", CameraPaths.Clear);
            y += Row + Gap;
            Input(area, 0f, y, Half, "Path name", pathName, text => { pathName = text; replaceName = null; }, 40);
            Button(area, Half + Gap, y, Half, Row, () => replaceName != null ? "Press Again To Replace" : "Save Path", () =>
            {
                if (string.IsNullOrWhiteSpace(pathName) || CameraPaths.Points.Count == 0) return;
                if (replaceName == null && CameraPaths.Exists(pathName))
                {
                    replaceName = pathName;
                    nextText = 0f;
                    return;
                }
                replaceName = null;
                CameraPaths.Save(pathName);
            });
            y += Row + Gap;
            Text(area, 4f, y, PageWidth, 20f, 14f, () => "K drops, J replaces, Delete removes, comma and period pick a point, L plays.", FaintColor);
            y += 26f;
            pathContent = Scroll(area, 0f, y, PageWidth, Height - 82f - y);
        }

        private void SyncPaths()
        {
            if (shownPaths == CameraPaths.Version) return;
            shownPaths = CameraPaths.Version;

            foreach (GameObject old in pathButtons)
                if (old != null) Forget(old.transform);
            pathButtons.Clear();

            float width = (PageWidth - Gap * 2f) / 3f;
            for (int i = 0; i < CameraPaths.Saved.Count; i++)
            {
                string name = CameraPaths.Saved[i];
                pathButtons.Add(Button(pathContent, i % 3 * (width + Gap), i / 3 * (Row + Gap), width, Row, () => name, () => CameraPaths.Load(name), () => CameraPaths.Name == name, 17f, translate: false).gameObject);
            }
            pathContent.sizeDelta = new Vector2(PageWidth, Mathf.CeilToInt(CameraPaths.Saved.Count / 3f) * (Row + Gap));
        }

        private static void Set(string module, float value) => Manager.GetIndex(module)?.setSlider(Mathf.RoundToInt(value));

        private void BuildToolsPage(Transform area)
        {
            Button(area, 0f, 0f, Half, Row, () => CameraPhotos.Countdown > 0 ? $"Photo in {CameraPhotos.Countdown}" : "Take Photo", CameraPhotos.Take, () => CameraPhotos.Countdown > 0);
            Button(area, Half + Gap, 0f, Half, Row, "Open Photos Folder", CameraPhotos.OpenFolder);
            float y = Row + Gap;
            Slider(area, 0f, y, Half, "Photo Timer", 0f, CameraPhotos.TimerNames.Length - 1, 1f, () => CameraPhotos.timer, v => Set("Change Photo Timer", v), v => CameraPhotos.TimerNames[Mathf.RoundToInt(v)]);
            Slider(area, Half + Gap, y, Half, "Shortest Shot", 2f, 15f, 1f, () => AutoDirector.shortestShot, v => Set("Change Director Shot Length", v), v => v.ToString("0") + " s");
            y += 58f + Gap;
            Slider(area, 0f, y, Half, "Picture Frame", 0f, CameraFrame.Names.Length - 1, 1f, () => CameraFrame.mode, v => Set("Change Camera Frame", v), v => CameraFrame.Names[Mathf.RoundToInt(v)]);
            Switch(area, Half + Gap, y + 8f, Half, "Resize Window To Frame", () => CameraFrame.resizeWindow, () => Flip("Resize Window To Frame"));
            y += 58f + Gap;
            Switch(area, 0f, y, Half, "Green Screen", () => GreenScreen.Active, () => Flip("Green Screen"));
            Switch(area, Half + Gap, y, Half, "Only Me", () => GreenScreen.who == 1, () => Set("Change Green Screen Players", 1 - GreenScreen.who));
            y += Row + Gap;
            Slider(area, 0f, y, PageWidth, "Green Screen Color", 0f, GreenScreen.ColorNames.Length - 1, 1f, () => GreenScreen.color, v => Set("Change Green Screen Color", v), v => GreenScreen.ColorNames[Mathf.RoundToInt(v)]);
            y += 58f + Gap;
            Slider(area, 0f, y, Half, "Drone Speed", 3f, 30f, 1f, () => DroneCamera.speed, v => Set("Change Drone Speed", v), v => v.ToString("0") + " m/s");
            Slider(area, Half + Gap, y, Half, "Drone Camera Tilt", 0f, 9f, 1f, () => DroneCamera.cameraTilt / 5f, v => Set("Change Drone Camera Tilt", v), v => (v * 5f).ToString("0"));
            y += 58f + Gap;
            Switch(area, 0f, y, Half, "Fly Drone With VR Joysticks", () => DroneCamera.vrSticks, () => Flip("Drone VR Joysticks"));
            Text(area, 4f, y + Row + Gap, PageWidth, 22f, 15f, () => "O takes a photo. On a gamepad the left stick climbs and turns, the right stick leans.", FaintColor);
        }

        private RectMask2D tagMask;
        private int shownFrame;
        private string SaveName(string name) => shownFrame == 0 || name == "Window" ? name : $"{name} {CameraFrame.Names[shownFrame]}";

        // The overlays live inside the picture. A narrow picture gets smaller overlays instead of cut off ones.
        private void FitFrame()
        {
            if (shownFrame != CameraFrame.mode)
            {
                SavePositions();
                shownFrame = CameraFrame.mode;
                foreach ((string name, RectTransform rect, _) in widgets)
                {
                    if (name == "Window") continue;
                    if (Config.windows.TryGetValue(SaveName(name), out float[] saved) && saved?.Length == 2)
                        rect.anchoredPosition = new Vector2(saved[0], saved[1]);
                    else if (homes.TryGetValue(name, out Vector2 home))
                        rect.anchoredPosition = home;
                }
            }

            Rect frame = CameraFrame.Area;
            Vector2 screen = ((RectTransform)canvas.transform).rect.size;
            Vector2 size = Vector2.Scale(screen, frame.size);
            float scale = Mathf.Clamp(size.x / 960f, 0.4f, 1f);

            overlay.anchorMin = overlay.anchorMax = frame.center;
            overlay.anchoredPosition = Vector2.zero;
            overlay.sizeDelta = size / scale;
            overlay.localScale = Vector3.one * scale;
            tagMask.padding = new Vector4(frame.xMin * screen.x, frame.yMin * screen.y, (1f - frame.xMax) * screen.x, (1f - frame.yMax) * screen.y);
        }

        private static void Change(Action change)
        {
            change();
            Casting.Save();
        }

        private void BuildOverlaysPage(Transform area)
        {
            (string name, Func<bool> on, Action flip)[] rows =
            {
                ("Leaderboard", () => Config.leaderboard, () => Config.leaderboard ^= true),
                ("Scoreboard", () => Config.scoreboard, () => Config.scoreboard ^= true),
                ("Mini Map", () => Config.miniMap, () => Config.miniMap ^= true),
                ("Closest Lava", () => Config.closestLava, () => Config.closestLava ^= true),
                ("Nametags", () => Config.nametags, () => Config.nametags ^= true),
                ("Player Card", () => Config.playerCard, () => Config.playerCard ^= true)
            };

            for (int i = 0; i < rows.Length; i++)
            {
                (string name, Func<bool> on, Action flip) = rows[i];
                Switch(area, i % 2 * (Half + Gap), i / 2 * (Row + Gap), Half, name, on, () => Change(flip));
            }

            float y = 3f * (Row + Gap);
            Button(area, 0f, y, PageWidth, Row, "Reset Positions", ResetPositions);
            Text(area, 4f, y + Row + Gap, PageWidth, 22f, 15f, () => "Drag any overlay while this window is open to move it.", FaintColor);
        }

        private readonly Dictionary<string, Vector2> homes = new Dictionary<string, Vector2>();

        private void ResetPositions()
        {
            foreach ((string name, RectTransform rect, _) in widgets)
            {
                if (homes.TryGetValue(name, out Vector2 home))
                    rect.anchoredPosition = home;
            }
            Config.windows.Clear();
            Casting.Save();
        }

        public void SavePositions()
        {
            if (Config == null) return;
            foreach ((string name, RectTransform rect, _) in widgets)
                Config.windows[SaveName(name)] = new[] { rect.anchoredPosition.x, rect.anchoredPosition.y };
        }

        private void BuildScoreboardPage(Transform area)
        {
            for (int i = 0; i < 2; i++)
            {
                int team = i;
                float x = i * (Half + Gap);
                Input(area, x, 0f, Half, "Team " + (i + 1), Config.teams[i], text => Config.teams[team] = text, 24);
                Text(area, x, Row + Gap, Half, 90f, 70f, () => Config.scores[team].ToString(), TitleColor, TextAlignmentOptions.Center, false);
                float width = (Half - Gap) / 2f;
                Button(area, x, Row + 106f, width, Row, "-", () => Score(team, -1), null, 28f);
                Button(area, x + width + Gap, Row + 106f, width, Row, "+", () => Score(team, 1), null, 28f);
            }

            float y = Row * 2f + 106f + Gap;
            Button(area, 0f, y, Half, Row, () => Casting.TimerRunning ? "Stop Timer" : "Start Timer", Casting.ToggleTimer, () => Casting.TimerRunning);
            Button(area, Half + Gap, y, Half, Row, "Reset Scores", () => { Config.scores[0] = Config.scores[1] = 0; Casting.Save(); });
            y += Row + Gap;
            Switch(area, 0f, y, PageWidth, "Show Scoreboard", () => Config.scoreboard, () => Change(() => Config.scoreboard ^= true));
            Text(area, 4f, y + Row + Gap, PageWidth, 22f, 15f, () => "V starts and stops the timer. It counts down from 10 seconds first.", FaintColor);
        }

        private void Score(int team, int change)
        {
            Config.scores[team] = Mathf.Clamp(Config.scores[team] + change, 0, 999);
            Casting.Save();
            nextText = 0f;
        }

        private string roomName = "";

        private void BuildRoomPage(Transform area)
        {
            RectTransform card = Box("Card", area, 0f, 0f, PageWidth, 84f, CardColor);
            Text(card, 16f, 10f, PageWidth - 32f, 34f, 26f, () => iiMenu.Core.Networking.InRoom ? Photon.Pun.PhotonNetwork.CurrentRoom?.Name ?? "" : "Not in a room", TitleColor, translate: false);
            Text(card, 16f, 46f, PageWidth - 32f, 26f, 17f, () => iiMenu.Core.Networking.InRoom ? $"{iiMenu.Core.Networking.PlayerCount} players, {iiMenu.Core.Networking.Ping} ms" : "Type a code below to join one.", TextColor);

            Input(area, 0f, 84f + Gap, PageWidth, "Room code", roomName, text => roomName = text, 12);
            float y = 84f + Row + Gap * 2f;
            Button(area, 0f, y, Half, Row, () => string.IsNullOrWhiteSpace(roomName) ? "Join Room" : $"Join {roomName.Trim().ToUpper()}", () =>
            {
                string code = new string(roomName.Where(char.IsLetterOrDigit).ToArray()).ToUpper();
                if (code.Length > 0) Rooms.JoinRoom(code);
            });
            Button(area, Half + Gap, y, Half, Row, "Leave Room", () => ManagerRegistry.NetworkSystem.ReturnToSinglePlayer());
            y += Row + Gap;
            Switch(area, 0f, y, PageWidth, "Anti AFK Kick", () => IsOn("Anti AFK"), () => Flip("Anti AFK"));
        }

        private void BuildMapsPage(Transform area)
        {
            Switch(area, 0f, 0f, PageWidth, "Zero Gravity", () => IsOn("Zero Gravity"), () => Flip("Zero Gravity"));
            RectTransform content = Scroll(area, 0f, Row + Gap, PageWidth, Height - 82f - Row - Gap);

            int count = 0;
            float width = (PageWidth - Gap * 2f) / 3f;
            foreach (KeyValuePair<string, GTZone> map in Movement.AllMaps())
            {
                Button(content, count % 3 * (width + Gap), count / 3 * (Row + Gap), width, Row, map.Key, () => Movement.TeleportToMap(map.Value), null, 17f);
                count++;
            }
            content.sizeDelta = new Vector2(PageWidth, Mathf.CeilToInt(count / 3f) * (Row + Gap));
        }

        private void BuildWorldPage(Transform area)
        {
            string[] times = ManagerRegistry.BetterDayNightManager?.dayNightLightmapNames;
            int last = Mathf.Max(1, (times?.Length ?? 10) - 1);

            Slider(area, 0f, 0f, PageWidth, "Time Of Day", 0f, last, 1f,
                () => Casting.HeldTime >= 0 ? Casting.HeldTime : ManagerRegistry.BetterDayNightManager?.currentTimeIndex ?? 0,
                v => Casting.HoldTime(Mathf.RoundToInt(v)),
                v => TimeName(Mathf.RoundToInt(v)));
            float y = 58f + Gap;
            Button(area, 0f, y, PageWidth, Row, "Use Game Time", Casting.ReleaseTime, () => Casting.HeldTime < 0);
            y += Row + Gap;
            Button(area, 0f, y, Half, Row, "Rain", () => { if (IsOn("Clear Weather")) Flip("Clear Weather"); Flip("Rainy Weather"); }, () => IsOn("Rainy Weather"));
            Button(area, Half + Gap, y, Half, Row, "Clear", () => { if (IsOn("Rainy Weather")) Flip("Rainy Weather"); Flip("Clear Weather"); }, () => IsOn("Clear Weather"));
            y += Row + Gap;
            Text(area, 4f, y, PageWidth, 22f, 15f, () => "Only you see these changes. Press Rain or Clear again to go back to normal weather.", FaintColor);
        }

        private static string TimeName(int index)
        {
            string[] times = ManagerRegistry.BetterDayNightManager?.dayNightLightmapNames;
            string name = times != null && index < times.Length ? times[index] ?? "" : "";
            name = name.ToLowerInvariant();
            foreach ((string key, string shown) in new[] { ("sunrise", "Sunrise"), ("10am", "10 AM"), ("3pm", "3 PM"), ("sunset", "Sunset"), ("night", "Night") })
                if (name.Contains(key)) return shown;
            return "Noon";
        }

        private RectTransform playerContent;
        private readonly List<PlayerRow> playerRows = new List<PlayerRow>();

        private void BuildPlayersPage(Transform area)
        {
            float tools = 58f + Row + Gap * 2f;
            playerContent = Scroll(area, 0f, 0f, PageWidth, Height - 82f - tools);
            float y = Height - 82f - tools + Gap;
            Slider(area, 0f, y, PageWidth, "Player Smoothing", 0.02f, 1f, 0.005f, () => Config.rigSmoothingAmount, v => Config.rigSmoothingAmount = v, v => v.ToString("0.000", CultureInfo.InvariantCulture));
            y += 58f + Gap;
            Switch(area, 0f, y, Half, "Custom Player Smoothing", () => Config.rigSmoothing, () => Change(() => Config.rigSmoothing ^= true));
            Switch(area, Half + Gap, y, Half, "WASD Fly", () => IsOn("WASD Fly"), () => Flip("WASD Fly"));
        }

        private void BuildInfoPage(Transform area)
        {
            (string name, Func<string> value)[] rows =
            {
                ("Name", () => Casting.NameOf(Casting.Target)),
                ("Player ID", () => Casting.Target?.GetPlayer()?.UserId ?? "Not in a room"),
                ("Platform", () => Platform(Casting.Target)),
                ("FPS", () => Fps(Casting.Target).ToString()),
                ("Color", () => { Color c = Casting.Target.playerColor; return $"{Mathf.RoundToInt(c.r * 9f)} {Mathf.RoundToInt(c.g * 9f)} {Mathf.RoundToInt(c.b * 9f)}"; }),
                ("Tagged", () => tagged.Contains(Casting.Target) ? "Yes" : "No"),
                ("Speed", () => Casting.Target.LatestVelocity().magnitude.ToString("0.0", CultureInfo.InvariantCulture) + " m/s")
            };

            for (int i = 0; i < rows.Length; i++)
            {
                RectTransform row = Box("Row", area, 0f, i * (36f + 6f), PageWidth, 36f, CardColor);
                (string name, Func<string> value) = rows[i];
                Text(row, 14f, 0f, 160f, 36f, 18f, () => name, TextColor);
                Text(row, 180f, 0f, PageWidth - 194f, 36f, 18f, value, TitleColor, TextAlignmentOptions.Right, false);
            }

            float y = rows.Length * 42f;
            RectTransform mods = Box("Mods", area, 0f, y, PageWidth, Height - 82f - y, CardColor);
            Text(mods, 14f, 8f, PageWidth - 28f, 26f, 18f, () => "Installed Mods", TextColor);
            TextMeshProUGUI list = Text(mods, 14f, 38f, PageWidth - 28f, Height - 82f - y - 48f, 18f, () => targetMods.Count == 0 ? "None found" : string.Join(", ", targetMods), TitleColor, TextAlignmentOptions.TopLeft, false);
            list.textWrappingMode = TextWrappingModes.Normal;
        }

        #endregion

        #region Overlays

        private static string Platform(VRRig rig)
        {
            if (rig == null || rig.GetPlayer() == null) return "Unknown";
            Players.PlatformType platform = rig.GetPlatform();
            return platform == Players.PlatformType.Quest ? "Quest" : platform == Players.PlatformType.Steam ? "Steam" : platform == Players.PlatformType.Unknown ? "Unknown" : "PC";
        }

        private static int Fps(VRRig rig)
        {
            if (rig == null) return 0;
            return rig == References.LocalRig ? Mathf.RoundToInt(1f / Mathf.Max(0.001f, Time.smoothDeltaTime)) : rig.GetFPS();
        }

        private sealed class PlayerRow
        {
            public VRRig Rig;
            public RectTransform Rect;
            public float Shown = -1f;
        }

        private RectTransform leaderboard;
        private readonly List<PlayerRow> boardRows = new List<PlayerRow>();

        private void BuildLeaderboard() =>
            leaderboard = Widget("Leaderboard", 24f, 0f, 270f, 60f, new Vector2(0f, 0.5f), () => Config.leaderboard && Casting.Roster.Count > 0);

        // Rows are kept per slot and slide to their place, so someone leaving does not make the list jump
        private void SyncRows(List<PlayerRow> rows, Transform parent, float width, float height, float top, float inset, bool wide)
        {
            for (int i = rows.Count - 1; i >= 0; i--)
            {
                if (Casting.Roster.Contains(rows[i].Rig)) continue;
                Forget(rows[i].Rect);
                rows.RemoveAt(i);
            }

            for (int i = 0; i < Casting.Roster.Count; i++)
            {
                VRRig rig = Casting.Roster[i];
                PlayerRow row = rows.Find(entry => entry.Rig == rig);
                if (row == null)
                {
                    row = new PlayerRow { Rig = rig };
                    Press press = Button(parent, inset, 0f, width, height, (Func<string>)null, () => { Casting.Target = rig; nextText = 0f; }, () => Casting.Target == rig);
                    row.Rect = (RectTransform)press.transform;
                    Round(row.Rect, 10f, (height - 18f) / 2f, 18f, 18f, () => tagged.Contains(rig) ? Tagged : rig.playerColor);
                    Text(row.Rect, 36f, 0f, 24f, height, 16f, () => Casting.Roster.IndexOf(rig).ToString(), FaintColor, TextAlignmentOptions.Left, false);
                    Text(row.Rect, 60f, 0f, wide ? width * 0.45f : width - 70f, height, 18f, () => Casting.NameOf(rig), press.Label, TextAlignmentOptions.Left, false);
                    if (wide)
                        Text(row.Rect, width * 0.5f, 0f, width * 0.5f - 14f, height, 16f, () => $"{(tagged.Contains(rig) ? "Tagged, " : "")}{Platform(rig)}, {Fps(rig)} FPS", FaintColor, TextAlignmentOptions.Right, false);
                    rows.Add(row);
                }

                float goal = top + i * (height + 5f);
                row.Shown = row.Shown < 0f ? goal : Mathf.Lerp(row.Shown, goal, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
                row.Rect.anchoredPosition = new Vector2(inset + width / 2f, -row.Shown - height / 2f);
            }
        }

        private void Forget(Transform root)
        {
            tints.RemoveAll(entry => entry.graphic == null || entry.graphic.transform.IsChildOf(root));
            labels.RemoveAll(entry => entry.Text == null || entry.Text.transform.IsChildOf(root));
            boxes.RemoveAll(entry => entry.fill == null || entry.fill.IsChildOf(root));
            Destroy(root.gameObject);
        }

        private readonly float[] scorePunch = new float[2];
        private readonly int[] shownScores = { -1, -1 };

        private void BuildScoreboard()
        {
            RectTransform board = Widget("Scoreboard", 0f, -24f, 640f, 92f, new Vector2(0.5f, 1f), () => Config.scoreboard && !MatchBoard.Shown);
            for (int i = 0; i < 2; i++)
            {
                int team = i;
                bool left = i == 0;
                Text(board, left ? 20f : 496f, 0f, 124f, 92f, 24f, () => string.IsNullOrWhiteSpace(Config.teams[team]) ? "Team " + (team + 1) : Config.teams[team], TitleColor, left ? TextAlignmentOptions.Left : TextAlignmentOptions.Right, false)
                    .textWrappingMode = TextWrappingModes.Normal;
                RectTransform box = Box("Score", board, left ? 152f : 408f, 14f, 80f, 64f, AccentColor);
                TextMeshProUGUI score = Text(box, 0f, 0f, 80f, 64f, 44f, () => Config.scores[team].ToString(), ActiveTextColor, TextAlignmentOptions.Center, false);
                score.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                score.rectTransform.anchoredPosition = new Vector2(40f, -32f);
                score.gameObject.AddComponent<Follow>().Move = () =>
                {
                    if (shownScores[team] != Config.scores[team])
                    {
                        scorePunch[team] = shownScores[team] < 0 ? 0f : 1f;
                        shownScores[team] = Config.scores[team];
                    }
                    scorePunch[team] = Mathf.Lerp(scorePunch[team], 0f, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
                    score.transform.localScale = Vector3.one * (1f + scorePunch[team] * 0.5f);
                };
            }

            // Written every frame, so it does not go through the slower text refresh
            TextMeshProUGUI timer = Text(board, 240f, 12f, 160f, 44f, 36f, null, () => Casting.TimerRunning && Casting.Timer < 0f ? Tagged : TitleColor(), TextAlignmentOptions.Center, false);
            timer.gameObject.AddComponent<Follow>().Move = () => timer.SafeSetText(Strings.FollowMenuSettings(Casting.Timer.ToString("0.00", CultureInfo.InvariantCulture), false));
            Text(board, 240f, 56f, 160f, 24f, 16f, () => "Last " + Casting.LastTime.ToString("0.00", CultureInfo.InvariantCulture), FaintColor, TextAlignmentOptions.Center);
        }

        private void BuildLava()
        {
            RectTransform rect = Widget("Closest Lava", 0f, 170f, 330f, 46f, new Vector2(0.5f, 0f), () => Config.closestLava, StatusColor);
            Text(rect, 16f, 0f, 298f, 46f, 21f, () =>
                    tagged.Contains(Casting.Target) ? "Tagged" :
                    float.IsInfinity(lavaDistance) ? "Nobody is tagged" :
                    $"Lava {lavaDistance.ToString("0.0", CultureInfo.InvariantCulture)} m away",
                () => tagged.Contains(Casting.Target) ? Tagged : float.IsInfinity(lavaDistance) ? TextColor() : DistanceColor(lavaDistance), TextAlignmentOptions.Center);
        }

        private void BuildCard()
        {
            RectTransform card = Widget("Player Card", 0f, 32f, 520f, 116f, new Vector2(0.5f, 0f), () => Config.playerCard);
            RectTransform strip = Round(card, 14f, 14f, 10f, 88f, () => Casting.Target.playerColor);
            Text(card, 42f, 14f, 330f, 48f, 38f, () => Casting.NameOf(Casting.Target), TitleColor, TextAlignmentOptions.Left, false);
            Text(card, 42f, 66f, 330f, 30f, 19f, () => $"{Platform(Casting.Target)}, {Fps(Casting.Target)} FPS", TextColor, TextAlignmentOptions.Left, false);
            RectTransform badge = Box("Badge", card, 388f, 34f, 112f, 48f, () => tagged.Contains(Casting.Target) ? Tagged : CardColor());
            Text(badge, 6f, 0f, 100f, 48f, 21f, () => tagged.Contains(Casting.Target) ? "Tagged" : "Safe", () => tagged.Contains(Casting.Target) ? Color.white : TextColor(), TextAlignmentOptions.Center);

            card.gameObject.AddComponent<Follow>().Move = () =>
            {
                if (shownTarget != Casting.Target)
                {
                    shownTarget = Casting.Target;
                    cardPunch = 1f;
                    nextText = nextSlow = 0f;
                }
                cardPunch = Mathf.Lerp(cardPunch, 0f, 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime));
                card.localScale = Vector3.one * (1f + cardPunch * 0.05f);
                strip.sizeDelta = new Vector2(10f, 88f * (1f - cardPunch));
            };
        }

        #endregion

        #region Mini map

        private const float MapSize = 270f;
        private const float MapReach = 14f;
        private Camera mapCamera;
        private RenderTexture mapTexture;
        private RectTransform mapDots;
        private float nextMap;
        private readonly Dictionary<VRRig, RectTransform> dots = new Dictionary<VRRig, RectTransform>();

        private void BuildMiniMap()
        {
            RectTransform rect = Widget("Mini Map", -24f, 24f, MapSize + 16f, MapSize + 16f, new Vector2(1f, 0f), () => Config.miniMap);
            RectTransform picture = NewRect("Map", rect, 8f, 8f, MapSize, MapSize);
            mapTexture = new RenderTexture(384, 384, 24);
            RawImage image = picture.gameObject.AddComponent<RawImage>();
            image.texture = mapTexture;
            image.raycastTarget = false;
            picture.gameObject.AddComponent<RectMask2D>();
            mapDots = NewRect("Dots", picture, 0f, 0f, MapSize, MapSize);

            mapCamera = new GameObject("Casting_MiniMap").AddComponent<Camera>();
            mapCamera.transform.SetParent(transform, false);
            mapCamera.enabled = false;
            LightingPass.plainCameras.Add(mapCamera);
            mapCamera.orthographic = true;
            mapCamera.orthographicSize = MapReach;
            mapCamera.nearClipPlane = 0.1f;
            mapCamera.farClipPlane = 80f;
            mapCamera.clearFlags = CameraClearFlags.SolidColor;
            mapCamera.backgroundColor = Color.black;
            mapCamera.stereoTargetEye = StereoTargetEyeMask.None;
            mapCamera.targetTexture = mapTexture;
            UniversalAdditionalCameraData data = mapCamera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.allowXRRendering = false;
        }

        private void UpdateMiniMap()
        {
            if (!Config.miniMap || mapCamera == null) return;

            // Starts just above the player's head, so roofs and tree tops are not in the way
            Vector3 center = Casting.HeadOf(Casting.Target);
            if (Time.unscaledTime >= nextMap)
            {
                nextMap = Time.unscaledTime + 0.1f;
                mapCamera.cullingMask = TPC.cullingMask & ~((1 << 1) | (1 << 19));
                mapCamera.transform.SetPositionAndRotation(center + Vector3.up * 5f, Quaternion.LookRotation(Vector3.down, Vector3.forward));
                mapCamera.Render();
            }

            gone.Clear();
            foreach (VRRig rig in dots.Keys)
                if (!Casting.Roster.Contains(rig))
                    gone.Add(rig);
            foreach (VRRig rig in gone)
            {
                Forget(dots[rig]);
                dots.Remove(rig);
            }

            Vector3 from = mapCamera.transform.position;
            foreach (VRRig rig in Casting.Roster)
            {
                if (!dots.TryGetValue(rig, out RectTransform dot))
                {
                    dot = Round(mapDots, 0f, 0f, 16f, 16f, () => Color.black);
                    dot.pivot = new Vector2(0.5f, 0.5f);
                    Round(dot, 2f, 2f, 12f, 12f, () => tagged.Contains(rig) ? Tagged : rig.playerColor);
                    dots[rig] = dot;
                }

                Vector3 offset = (Casting.HeadOf(rig) - from) / MapReach * (MapSize / 2f);
                float limit = MapSize / 2f - 10f;
                dot.anchoredPosition = new Vector2(MapSize / 2f + Mathf.Clamp(offset.x, -limit, limit), -MapSize / 2f + Mathf.Clamp(offset.z, -limit, limit));
                dot.localScale = Vector3.one * (rig == Casting.Target ? 1.35f : 1f);
            }
        }

        #endregion

        #region Nametags

        private sealed class Tag
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public bool Blocked;
        }

        private readonly List<VRRig> gone = new List<VRRig>();
        private readonly Dictionary<VRRig, Tag> tags = new Dictionary<VRRig, Tag>();
        private float nextSight;

        private void UpdateNametags()
        {
            gone.Clear();
            foreach (VRRig rig in tags.Keys)
                if (!Config.nametags || !Casting.Roster.Contains(rig))
                    gone.Add(rig);
            foreach (VRRig rig in gone)
            {
                Forget(tags[rig].Rect);
                tags.Remove(rig);
            }
            if (!Config.nametags) return;

            bool look = Time.unscaledTime >= nextSight;
            if (look) nextSight = Time.unscaledTime + 0.1f;

            foreach (VRRig rig in Casting.Roster)
            {
                if (!tags.TryGetValue(rig, out Tag tag))
                {
                    tag = new Tag { Rect = Box("Tag", tagLayer, 0f, 0f, 190f, 54f, () => { Color color = StatusColor(); color.a = 0.8f; return color; }) };
                    tag.Rect.anchorMin = tag.Rect.anchorMax = Vector2.zero;
                    tag.Rect.pivot = new Vector2(0.5f, 0f);
                    tag.Group = tag.Rect.gameObject.AddComponent<CanvasGroup>();
                    tag.Group.blocksRaycasts = false;
                    tag.Group.alpha = 0f;
                    Round(tag.Rect, 8f, 8f, 6f, 38f, () => tagged.Contains(rig) ? Tagged : rig.playerColor);
                    Text(tag.Rect, 22f, 4f, 160f, 27f, 21f, () => Casting.NameOf(rig), TitleColor, TextAlignmentOptions.Left, false);
                    Text(tag.Rect, 22f, 30f, 160f, 19f, 14f, () => $"{Platform(rig)}, {Fps(rig)} FPS", () => { int fps = Fps(rig); return fps > 72 ? Good : fps > 60 ? Tagged : Bad; }, TextAlignmentOptions.Left, false);
                    tags[rig] = tag;
                }

                Vector3 head = Casting.HeadOf(rig);
                float scale = rig == References.LocalRig ? References.Player.scale : rig.scaleFactor;
                Vector3 screen = TPC.WorldToScreenPoint(head + Vector3.up * (0.42f * scale));
                float distance = Vector3.Distance(Casting.Position, head);
                bool visible = screen.z > 0.1f && !(rig == Casting.Target && Config.view == Casting.View.FirstPerson);

                if (look)
                    tag.Blocked = Physics.Linecast(Casting.Position, head, References.Player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore);

                float goal = visible ? tag.Blocked ? 0.3f : 1f : 0f;
                tag.Group.alpha = visible ? Mathf.Lerp(tag.Group.alpha, goal, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime)) : 0f;
                if (!visible) continue;

                tag.Rect.anchoredPosition = new Vector2(screen.x, screen.y) / canvas.scaleFactor;
                tag.Rect.localScale = Vector3.one * Mathf.Clamp(5f / Mathf.Max(distance, 0.1f), 0.45f, 1.15f);
            }
        }

        #endregion

        private void SetOpen(bool value)
        {
            open = value;
            if (!open)
            {
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                SavePositions();
                Casting.Save();
            }
        }

        private void EnsureEvents()
        {
            if (!open || EventSystem.current != null) return;
            ownEvents = new GameObject("Casting_Events").AddComponent<EventSystem>();
            ownEvents.transform.SetParent(transform, false);
            ownEvents.gameObject.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private void LateUpdate()
        {
            if (Config == null || Casting.Roster.Count == 0 || TPC == null) return;

            if (homes.Count == 0)
                foreach ((string name, Vector2 home) in new[]
                {
                    ("Window", new Vector2(-200f, 0f)), ("Leaderboard", new Vector2(24f, 0f)), ("Scoreboard", new Vector2(0f, -24f)),
                    ("Closest Lava", new Vector2(0f, 170f)), ("Player Card", new Vector2(0f, 32f)), ("Mini Map", new Vector2(-24f, 24f))
                })
                    homes[name] = home;

            if (!Casting.Typing && UnityInput.GetKeyDown(Key.C))
                SetOpen(!open);
            EnsureEvents();

            openness = Mathf.Lerp(openness, open ? 1f : 0f, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            window.alpha = openness;
            window.blocksRaycasts = window.interactable = open;
            window.transform.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, openness);
            window.gameObject.SetActive(open || openness > 0.01f);
            overlayGroup.blocksRaycasts = open;
            CanvasGroup shown = pages[page].GetComponent<CanvasGroup>();
            shown.alpha = Mathf.Lerp(shown.alpha, 1f, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));

            foreach ((_, RectTransform rect, Func<bool> visible) in widgets)
            {
                if (visible != null && rect.gameObject.activeSelf != visible())
                    rect.gameObject.SetActive(visible());
            }

            if (Time.unscaledTime >= nextSlow)
            {
                nextSlow = Time.unscaledTime + 0.1f;
                tagged = Casting.TaggedRigs();
                lavaDistance = Casting.TaggedDistance(Casting.Target, tagged);
            }

            FitFrame();
            leaderboard.sizeDelta = new Vector2(270f, Casting.Roster.Count * 35f + 15f);
            if (Config.leaderboard)
                SyncRows(boardRows, leaderboard, 250f, 30f, 10f, 10f, false);
            if (open && page == 8)
                SyncPaths();
            if (open && page == 1)
            {
                SyncRows(playerRows, playerContent, PageWidth, 38f, 0f, 0f, true);
                playerContent.sizeDelta = new Vector2(PageWidth, Casting.Roster.Count * 43f);
            }

            UpdateMiniMap();
            UpdateNametags();
            UpdateLook();
        }

        private void UpdateLook()
        {
            if (Time.unscaledTime >= nextStyle)
            {
                nextStyle = Time.unscaledTime + 0.5f;
                targetMods = page == 7 && open ? Casting.ModsOf(Casting.Target) : targetMods;
                foreach (Label label in labels)
                    Style(label.Text);
            }

            if (Time.unscaledTime >= nextText)
            {
                nextText = Time.unscaledTime + 0.15f;
                foreach (Label label in labels)
                {
                    if (label.Text.isActiveAndEnabled)
                        Refresh(label);
                }
            }

            float rounding = roundMenu ? roundingAmount : 0f;
            float outline = outlineMenu ? 2f * menuOutlineAmount : 0f;
            foreach ((Image outer, RectTransform fill, Image inside) in boxes)
            {
                Shape(inside, rounding);
                if (outer == null) continue;
                Shape(outer, rounding);
                if (outer.enabled != outline > 0f) outer.enabled = outline > 0f;
                Vector2 inset = Vector2.one * outline;
                if (fill.offsetMin != inset)
                {
                    fill.offsetMin = inset;
                    fill.offsetMax = -inset;
                }
            }

            foreach ((Graphic graphic, Func<Color> color) in tints)
            {
                if (graphic.isActiveAndEnabled)
                    graphic.FadeColor(color());
            }
        }

        private static void Shape(Image image, float rounding)
        {
            Sprite sprite = rounding > 0.05f ? TextMeshPro.RoundedSprite() : null;
            if (image.sprite != sprite)
            {
                image.sprite = sprite;
                image.type = sprite == null ? Image.Type.Simple : Image.Type.Sliced;
            }
            if (sprite != null)
                image.pixelsPerUnitMultiplier = 1f / rounding;
        }

        private void OnApplicationQuit()
        {
            SavePositions();
            Casting.Save();
        }

        private void OnDestroy()
        {
            LightingPass.plainCameras.Remove(mapCamera);
            SavePositions();
            if (mapTexture != null)
            {
                mapTexture.Release();
                Destroy(mapTexture);
            }
        }
    }
}
