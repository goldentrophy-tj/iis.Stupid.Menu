/*
 * ii's Stupid Menu  Libraries/Interface/DropdownMenu.cs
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


using iiMenu.Modules.Classes.Gore;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Controls;
using iiMenu.Modules;
using iiMenu.Modules.Classes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using Valve.Newtonsoft.Json;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Libraries.Interface
{
    public class DropdownMenu : MonoBehaviour
    {
        private const float Width = 1280f;
        private const float Height = 720f;
        private const float WindowWidth = 196f;
        private const float HeaderHeight = 30f;
        private const float RowHeight = 32f;
        private const int MaxRows = 14;
        private const float Gap = 8f;

        private static readonly Regex Tags = new Regex("<.*?>", RegexOptions.Compiled);
        private static readonly Color Body = new Color32(16, 16, 16, 240);
        private static readonly Color Green = new Color32(76, 200, 90, 255);
        private static readonly Color Gray = new Color32(110, 110, 110, 255);
        private static readonly Color Button = new Color32(60, 60, 60, 255);
        private static readonly Color Clear = new Color(1f, 1f, 1f, 0f);
        private static readonly Color Highlight = new Color(1f, 1f, 1f, 0.12f);

        private class State
        {
            public string category;
            public Vector2 position;
            public bool collapsed;
            public bool child;
            public int first;
        }

        private struct Hit
        {
            public RectTransform rect;
            public Action click;
            public bool drag;
            public Image background;
            public TextMeshProUGUI marquee;
        }

        private class Window
        {
            public State state;
            public RectTransform rect;
            public Transform content;
            public RectTransform header;
            public List<Hit> hits = new List<Hit>();
            public List<Module> rows = new List<Module>();
            public string signature;
        }

        private static List<State> states;
        private static Vector2 pan;
        private static Sprite triangle;
        private static Texture2D headerTexture;
        private static readonly Color32[] headerPixels = new Color32[32];

        private readonly List<Window> windows = new List<Window>();
        private RectTransform root;
        private Transform canvasTransform;
        private Image cursor;
        private LineRenderer pointerLine;

        private Vector3 pointer;
        private bool pointerOnMenu;
        private bool pressed;
        private bool held;
        private bool lastHeld = true;
        private float scrollAccumulator;
        private float nextCheck;

        private Window dragging;
        private bool panning;
        private Vector2 lastLocal;

        public static GameObject CreateMenuObject() =>
            new GameObject("iiMenu_Dropdown").AddComponent<DropdownMenu>().gameObject;

        public static void Enable()
        {
            if (Manager.GetIndex("ImGui Menu")?.enabled == true)
                Manager.Toggle("ImGui Menu");

            if (Manager.GetIndex("Click GUI")?.enabled == true)
                Manager.Toggle("Click GUI");

            if (Manager.GetIndex("Xbox Guide Menu")?.enabled == true)
                Manager.Toggle("Xbox Guide Menu");

            if (Manager.GetIndex("LMAOBOX UI")?.enabled == true)
                Manager.Toggle("LMAOBOX UI");

            dropdownMenu = true;
            clickGUI = true;
            Frontend.Core.ReloadMenu();
        }

        public static void Disable()
        {
            dropdownMenu = false;

            if (Manager.GetIndex("Click GUI")?.enabled != true && !imGuiMenu && !xboxGuideMenu)
                clickGUI = false;

            Frontend.Core.ReloadMenu();
        }

        private static Sprite Triangle
        {
            get
            {
                if (triangle != null)
                    return triangle;

                const int size = 64;
                Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float half = (y / (float)size) * size / 2f;
                        float alpha = Mathf.Abs(x + 0.5f - size / 2f) <= half ? 1f : 0f;
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                    }

                texture.Apply();
                return triangle = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            }
        }

        private static Texture2D HeaderTexture
        {
            get
            {
                if (headerTexture == null)
                    headerTexture = new Texture2D(32, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

                return headerTexture;
            }
        }

        private static void UpdateHeaderTexture()
        {
            bool changed = headerTexture == null;
            for (int i = 0; i < 32; i++)
            {
                Color32 color = backgroundColor.GetCurrentColor(i / 31f);
                changed |= color.r != headerPixels[i].r || color.g != headerPixels[i].g || color.b != headerPixels[i].b || color.a != headerPixels[i].a;
                headerPixels[i] = color;
            }
            if (!changed) return;

            HeaderTexture.SetPixels32(headerPixels);
            HeaderTexture.Apply();
        }

        private static string SavePath => Path.Combine(PluginInfo.BaseDirectory, "iiMenu_Dropdown.json");

        private class SavedWindow
        {
            public string category;
            public float x;
            public float y;
            public bool collapsed;
            public bool child;
            public int first;
        }

        private class SavedLayout
        {
            public float panX;
            public float panY;
            public List<SavedWindow> windows = new List<SavedWindow>();
        }

        private static void Save()
        {
            try
            {
                SavedLayout layout = new SavedLayout
                {
                    panX = pan.x,
                    panY = pan.y,
                    windows = states.Select(state => new SavedWindow { category = state.category, x = state.position.x, y = state.position.y, collapsed = state.collapsed, child = state.child, first = state.first }).ToList()
                };

                File.WriteAllText(SavePath, JsonConvert.SerializeObject(layout, Formatting.Indented));
            }
            catch (Exception exception) { Logs.Debug(exception); }
        }

        private static bool Load()
        {
            try
            {
                if (!File.Exists(SavePath))
                    return false;

                SavedLayout layout = JsonConvert.DeserializeObject<SavedLayout>(File.ReadAllText(SavePath));
                if (layout?.windows == null)
                    return false;

                List<State> loaded = layout.windows
                    .Where(window => window.category != null && (Manager.modules.ContainsKey(window.category) || window.category == "Favorite Mods" || window.category == "Enabled Mods"))
                    .Select(window => new State { category = window.category, position = new Vector2(window.x, window.y), collapsed = window.collapsed, child = window.child, first = window.first })
                    .ToList();

                if (loaded.Count == 0)
                    return false;

                pan = new Vector2(layout.panX, layout.panY);
                states = loaded;
                return true;
            }
            catch (Exception exception)
            {
                Logs.Debug(exception);
                return false;
            }
        }

        private static void EnsureStates()
        {
            if (states != null || Load())
                return;

            states = new List<State>();
            string[] categories = Manager.modules["Main"]
                .Where(module => module != null && !module.label && (Manager.modules.ContainsKey(module.name) || module.name == "Favorite Mods" || module.name == "Enabled Mods" || module.name == "Players"))
                .Select(module => module.name)
                .ToArray();

            int columns = Mathf.Max(1, Mathf.FloorToInt((Width - 20f) / (WindowWidth + Gap)));
            for (int i = 0; i < categories.Length; i++)
                states.Add(new State
                {
                    category = categories[i],
                    collapsed = true,
                    position = new Vector2(-Width / 2f + 14f + i % columns * (WindowWidth + Gap), Height / 2f - 20f - i / columns * (HeaderHeight + Gap))
                });
        }

        private void Awake()
        {
            bool vr = XRSettings.isDeviceActive;

            GameObject canvasObject = new GameObject("Canvas");
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            iiMenu.Modules.Classes.Lighting.LightingOverlay.Track(canvasObject);
            canvasTransform = canvasObject.transform;

            if (vr)
            {
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(Width, Height);
                canvasObject.transform.localScale = Vector3.one * 0.001f;
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 1;
                MenuCursor.Hide(this);
            }

            root = new GameObject("Root", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(canvasObject.transform, false);
            root.sizeDelta = new Vector2(Width, Height);
            if (!vr)
                root.localScale = Vector3.one * Mathf.Min(Screen.width / Width, Screen.height / Height);
            else
                root.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);

            cursor = Box(root, Vector2.zero, new Vector2(18f, 18f), Color.white);
            cursor.sprite = ProfilePicture.Circle;
            cursor.rectTransform.anchorMin = cursor.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            cursor.gameObject.SetActive(false);

            if (vr)
            {
                pointerLine = new GameObject("Pointer").AddComponent<LineRenderer>();
                pointerLine.transform.SetParent(transform, false);
                pointerLine.material = new Material(GameObj.FindShader("GUI/Text Shader"));
                pointerLine.useWorldSpace = true;
                pointerLine.positionCount = 2;
                pointerLine.startWidth = pointerLine.endWidth = 0.01f;
            }

            Modules.Categories.Settings.RefreshPlayerButtons();
            EnsureStates();

            foreach (State state in states)
                AddWindow(state);
        }

        private void OnDestroy()
        {
            Save();

            MenuCursor.Restore(this);
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x + width / 2f, -(y + height / 2f));
        }

        private static Image Box(Transform parent, Vector2 topLeft, Vector2 size, Color color)
        {
            RectTransform rect = new GameObject("Box", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            Place(rect, topLeft.x, topLeft.y, size.x, size.y);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI Label(Transform parent, string text, float x, float y, float width, float height, float size, Color color, TextAlignmentOptions alignment)
        {
            RectTransform rect = new GameObject("Label", typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            Place(rect, x, y, width, height);
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.SafeSetFont(iiMenu.Frontend.Resources.Fonts.activeFont);
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            return label;
        }

        private static string Clean(string text) => Tags.Replace(text ?? "", "");

        private static List<Module> RowsFor(string category)
        {
            if (category == GoreMods.Category && !GoreMods.Accepted)
                return new List<Module>();

            switch (category)
            {
                case "Favorite Mods":
                    return Manager.FavoriteRows().ToList();
                case "Enabled Mods":
                case "Enabled Settings":
                    return Manager.GetEnabledRows(category, includeBack: false).ToList();
                default:
                    return Manager.modules.TryGetValue(category, out Module[] modules)
                        ? modules.Skip(category == "Main" ? 0 : 1).Where(module => module != null).ToList()
                        : new List<Module>();
            }
        }

        private void AddWindow(State state)
        {
            RectTransform rect = new GameObject("Window_" + state.category, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(root, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0f, 1f);

            Window window = new Window { state = state, rect = rect, content = rect };
            windows.Add(window);
            Build(window);
            cursor.transform.SetAsLastSibling();
        }

        private string Signature(Window window)
        {
            unchecked
            {
                State state = window.state;
                int hash = state.category.GetHashCode() * 31 + (state.collapsed ? 1 : 0) + state.first * 7;
                foreach (Module module in window.rows.Skip(state.first).Take(MaxRows))
                    hash = hash * 31 + (module.RenderName?.GetHashCode() ?? 0) + (module.enabled ? 1 : 0);
                return hash + ":" + window.rows.Count;
            }
        }

        private void Build(Window window)
        {
            State state = window.state;
            foreach (Transform child in window.rect)
                Destroy(child.gameObject);

            window.hits.Clear();
            window.rows = RowsFor(state.category);
            state.first = Mathf.Clamp(state.first, 0, Mathf.Max(0, window.rows.Count - MaxRows));

            int shown = state.collapsed ? 0 : Mathf.Min(MaxRows, window.rows.Count - state.first);
            float height = HeaderHeight + (shown > 0 ? shown * RowHeight + 6f : 0f);

            window.rect.sizeDelta = new Vector2(WindowWidth, height);
            window.rect.anchoredPosition = state.position + pan;

            if (shown > 0)
                Box(window.rect, new Vector2(0f, HeaderHeight), new Vector2(WindowWidth, height - HeaderHeight), Body);

            RawImage head = new GameObject("Header", typeof(RectTransform)).AddComponent<RawImage>();
            head.rectTransform.SetParent(window.rect, false);
            Place(head.rectTransform, 0f, 0f, WindowWidth, HeaderHeight);
            head.texture = HeaderTexture;
            head.raycastTarget = false;
            window.header = head.rectTransform;
            window.hits.Add(new Hit { rect = head.rectTransform, drag = true });

            Image arrow = Box(head.transform, new Vector2(10f, 9f), new Vector2(14f, 12f), Color.white);
            arrow.sprite = Triangle;
            arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, state.collapsed ? 90f : 0f);

            Label(head.transform, state.category, 28f, 0f, WindowWidth - (state.child ? 58f : 32f), HeaderHeight, 14f, Color.white, TextAlignmentOptions.Center);

            Image collapse = Box(head.transform, Vector2.zero, new Vector2(34f, HeaderHeight), Clear);
            window.hits.Add(new Hit { rect = collapse.rectTransform, click = () => { state.collapsed = !state.collapsed; window.signature = null; } });

            if (state.child)
            {
                Label(head.transform, "x", WindowWidth - 28f, 0f, 24f, HeaderHeight, 18f, Color.white, TextAlignmentOptions.Center);
                Image close = Box(head.transform, new Vector2(WindowWidth - 30f, 0f), new Vector2(30f, HeaderHeight), Clear);
                window.hits.Add(new Hit { rect = close.rectTransform, click = () => CloseWindow(window) });
            }

            for (int i = 0; i < shown; i++)
                BuildRow(window, window.rows[state.first + i], HeaderHeight + 3f + i * RowHeight);

            if (shown > 0 && window.rows.Count > MaxRows)
            {
                float track = shown * RowHeight;
                float thumb = Mathf.Max(20f, track * MaxRows / window.rows.Count);
                float travel = track - thumb;
                float offset = travel * state.first / Mathf.Max(1, window.rows.Count - MaxRows);
                Box(window.rect, new Vector2(WindowWidth - 4f, HeaderHeight + 3f + offset), new Vector2(3f, thumb), Gray);
            }

            window.signature = Signature(window);
        }

        private void BuildRow(Window window, Module module, float y)
        {
            Image row = Box(window.rect, new Vector2(0f, y), new Vector2(WindowWidth, RowHeight), Clear);
            bool isCategory = !module.isTogglable && !module.label && Manager.modules.ContainsKey(module.name) && !module.incremental;
            float reserved = module.incremental ? 74f : isCategory ? 40f : 12f;

            Box(row.transform, new Vector2(8f, 5f), new Vector2(3f, RowHeight - 10f), module.enabled && module.isTogglable ? Green : Gray);

            Color text = module.label ? Gray : module.enabled && module.isTogglable ? Color.white : (Color)new Color32(205, 205, 205, 255);
            float labelWidth = WindowWidth - 20f - reserved;
            RectTransform clip = new GameObject("Clip", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            clip.SetParent(row.transform, false);
            Place(clip, 20f, 0f, labelWidth, RowHeight);
            TextMeshProUGUI name = Label(clip, Clean(module.RenderName), 0f, 0f, labelWidth, RowHeight, 14f, text, TextAlignmentOptions.MidlineLeft);

            if (module.label || module.incremental)
                window.hits.Add(new Hit { rect = row.rectTransform, background = row, marquee = name });

            if (module.label)
                return;

            if (module.incremental)
            {
                AddStep(window, row, module, false, WindowWidth - 66f);
                AddStep(window, row, module, true, WindowWidth - 34f);
                return;
            }

            if (isCategory)
            {
                Image box = Box(row.transform, new Vector2(WindowWidth - 32f, 4f), new Vector2(24f, RowHeight - 8f), Button);
                Image icon = Box(box.transform, new Vector2(6f, 7f), new Vector2(12f, 10f), Color.white);
                icon.sprite = Triangle;
                icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }

            Module target = module;
            window.hits.Add(new Hit { rect = row.rectTransform, background = row, marquee = name, click = () => Activate(window, target, isCategory) });
        }

        private void AddStep(Window window, Image row, Module module, bool increment, float x)
        {
            Image button = Box(row.transform, new Vector2(x, 4f), new Vector2(26f, RowHeight - 8f), Button);
            Label(button.transform, increment ? "+" : "-", 0f, 0f, 26f, RowHeight - 8f, 18f, Color.white, TextAlignmentOptions.Center);
            window.hits.Add(new Hit { rect = button.rectTransform, click = () => Modules.Manager.ToggleIncremental(module.name, increment, false, category: window.state.category) });
        }

        private void Activate(Window window, Module module, bool isCategory)
        {
            if (!isCategory)
            {
                Manager.Toggle(module.name, true, true, window.state.category);
                return;
            }

            State existing = states.FirstOrDefault(state => state.category == module.name);
            if (existing != null)
            {
                if (existing.child)
                    RemoveState(existing);
                return;
            }

            if (module.name == GoreMods.Category && !GoreMods.Accepted)
            {
                GoreMods.Ask(module.name, () => Activate(window, module, true));
                return;
            }

            State child = new State { category = module.name, child = true, position = window.state.position + new Vector2(WindowWidth + Gap, 0f) };
            states.Add(child);
            AddWindow(child);
        }

        private void CloseWindow(Window window)
        {
            RemoveState(window.state);
        }

        private void RemoveState(State state)
        {
            states.Remove(state);
            Window window = windows.FirstOrDefault(candidate => candidate.state == state);
            if (window == null)
                return;

            windows.Remove(window);
            Destroy(window.rect.gameObject);
        }

        private Window WindowAt(Vector3 point)
        {
            for (int i = windows.Count - 1; i >= 0; i--)
                if (windows[i].rect.rect.Contains(windows[i].rect.InverseTransformPoint(point)))
                    return windows[i];

            return null;
        }

        private void Update()
        {
            ReadInput();
            UpdateHeaderTexture();

            Vector2 local = root.InverseTransformPoint(pointer);
            Window under = pointerOnMenu ? WindowAt(pointer) : null;

            if (pressed && pointerOnMenu)
            {
                lastLocal = local;
                if (under != null)
                {
                    windows.Remove(under);
                    windows.Add(under);
                    under.rect.SetAsLastSibling();
                    cursor.transform.SetAsLastSibling();

                    for (int i = under.hits.Count - 1; i >= 0; i--)
                    {
                        Hit hit = under.hits[i];
                        if (!hit.rect.rect.Contains(hit.rect.InverseTransformPoint(pointer)))
                            continue;

                        if (hit.drag)
                            dragging = under;
                        else if (hit.click != null)
                        {
                            Sounds.Play(Sounds.DefaultSounds["Button"]);
                            hit.click.Invoke();
                            nextCheck = 0f;
                            Save();
                        }

                        break;
                    }
                }
                else
                    panning = true;
            }

            if (!held)
            {
                if (dragging != null || panning)
                    Save();

                dragging = null;
                panning = false;
            }

            if (held && (dragging != null || panning))
            {
                Vector2 delta = local - lastLocal;
                lastLocal = local;

                if (dragging != null)
                {
                    dragging.state.position += delta;
                    dragging.rect.anchoredPosition = dragging.state.position + pan;
                }
                else
                {
                    pan += delta;
                    foreach (Window window in windows)
                        window.rect.anchoredPosition = window.state.position + pan;
                }
            }

            TextMeshProUGUI hovered = null;
            foreach (Window window in windows)
                foreach (Hit hit in window.hits)
                    if (hit.background != null)
                    {
                        bool over = window == under && dragging == null && hit.rect.rect.Contains(hit.rect.InverseTransformPoint(pointer));
                        hit.background.color = over ? Highlight : Clear;
                        if (over)
                            hovered = hit.marquee;
                    }

            UpdateMarquee(hovered);

            int step = Mathf.RoundToInt(scrollAccumulator);
            if (step != 0)
            {
                scrollAccumulator -= step;
                if (under != null)
                {
                    int target = Mathf.Clamp(under.state.first - step, 0, Mathf.Max(0, under.rows.Count - MaxRows));
                    if (target != under.state.first)
                    {
                        under.state.first = target;
                        nextCheck = 0f;
                    }
                }
                else if (pointerOnMenu)
                {
                    pan.x += step * 80f;
                    foreach (Window window in windows)
                        window.rect.anchoredPosition = window.state.position + pan;
                }
            }

            if (Time.unscaledTime > nextCheck)
            {
                nextCheck = Time.unscaledTime + 0.2f;
                foreach (Window window in windows.ToList())
                {
                    window.rows = RowsFor(window.state.category);
                    if (Signature(window) != window.signature)
                        Build(window);
                }
            }
        }

        private const float MarqueeSpeed = 45f;
        private const float MarqueeHold = 3f;
        private const float MarqueeRest = 1f;

        private TextMeshProUGUI marqueeLabel;
        private float marqueeStart, marqueeView, marqueeFull, marqueeHeight;

        private void ResetMarquee()
        {
            if (marqueeLabel == null)
                return;

            marqueeLabel.overflowMode = TextOverflowModes.Ellipsis;
            marqueeLabel.rectTransform.sizeDelta = new Vector2(marqueeView, marqueeHeight);
            marqueeLabel.rectTransform.anchoredPosition = new Vector2(marqueeView / 2f, marqueeLabel.rectTransform.anchoredPosition.y);
        }

        private void UpdateMarquee(TextMeshProUGUI target)
        {
            if (target != marqueeLabel)
            {
                ResetMarquee();
                marqueeLabel = target;
                marqueeStart = Time.unscaledTime;

                if (target == null)
                    return;

                marqueeView = target.rectTransform.sizeDelta.x;
                marqueeHeight = target.rectTransform.sizeDelta.y;
                marqueeFull = Mathf.Ceil(target.GetPreferredValues(target.text).x) + 2f;

                if (marqueeFull <= marqueeView)
                    return;

                target.overflowMode = TextOverflowModes.Overflow;
                target.rectTransform.sizeDelta = new Vector2(marqueeFull, marqueeHeight);
            }

            if (marqueeLabel == null || marqueeFull <= marqueeView)
                return;

            float distance = marqueeFull - marqueeView;
            float travel = distance / MarqueeSpeed;
            float time = (Time.unscaledTime - marqueeStart) % (travel * 2f + MarqueeHold + MarqueeRest);

            float offset = time < travel ? distance * time / travel
                : time < travel + MarqueeHold ? distance
                : time < travel * 2f + MarqueeHold ? distance * (1f - (time - travel - MarqueeHold) / travel)
                : 0f;

            marqueeLabel.rectTransform.anchoredPosition = new Vector2(marqueeFull / 2f - offset, marqueeLabel.rectTransform.anchoredPosition.y);
        }

        private void ReadInput()
        {
            pressed = false;

            if (XRSettings.isDeviceActive)
                ReadPointer();
            else
                ReadMouse();

            pressed = held && !lastHeld;
            lastHeld = held;
        }

        private void ReadMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
                return;

            pointer = mouse.position.value;
            pointerOnMenu = true;
            held = mouse.leftButton.isPressed;

            float wheel = mouse.scroll.value.y;
            scrollAccumulator += (Mathf.Abs(wheel) >= 10f ? wheel / 120f : wheel) * 3f;

            cursor.gameObject.SetActive(true);
            cursor.rectTransform.position = pointer;
        }

        private void ReadPointer()
        {
            bool useLeft = Frontend.VR.UsesRightHand();

            var (_, _, _, forward, _) = useLeft ? Controllers.GetTrueLeftHand() : Controllers.GetTrueRightHand();
            Vector3 origin = useLeft ? References.LeftHand.position : References.RightHand.position;
            Vector3 direction = forward.normalized;
            Controllers.SmoothPointer("DropdownMenu", ref origin, ref direction);

            Vector3 toViewer = References.MainCamera.transform.position - transform.position;
            canvasTransform.localRotation = Vector3.Dot(toViewer, transform.forward) > 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;

            Vector3 end = origin + direction * 3f;
            pointerOnMenu = false;

            Plane plane = new Plane(root.forward, root.position);
            if (plane.Raycast(new Ray(origin, direction), out float distance))
            {
                Vector3 hit = origin + direction * distance;
                Vector3 local = root.InverseTransformPoint(hit);

                if (Mathf.Abs(local.x) <= Width / 2f && Mathf.Abs(local.y) <= Height / 2f)
                {
                    pointerOnMenu = true;
                    pointer = hit;
                    end = hit;
                    cursor.gameObject.SetActive(true);
                    cursor.rectTransform.localPosition = new Vector3(local.x, local.y, 0f);
                }
            }

            if (!pointerOnMenu)
                cursor.gameObject.SetActive(false);

            pointerLine.startColor = backgroundColor.GetCurrentColor();
            pointerLine.endColor = backgroundColor.GetCurrentColor(0.5f);
            pointerLine.SetPosition(0, origin);
            pointerLine.SetPosition(1, end);

            held = (useLeft ? Controllers.leftTrigger : Controllers.rightTrigger) > 0.5f && pointerOnMenu;
            scrollAccumulator += pointerOnMenu ? (useLeft ? Controllers.leftJoystick.y : Controllers.rightJoystick.y) * Time.unscaledDeltaTime * 8f : 0f;
        }
    }
}
