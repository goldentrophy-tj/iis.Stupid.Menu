/*
 * ii's Stupid Menu  Libraries/Interface/LmaoboxUI.cs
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


using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Controls;
using iiMenu.Modules;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Libraries.Interface
{
    // A menu styled after LMAOBOX: category list down the left, two columns of mods on the right,
    // a dynamic gradient line across the top and the hovered mod's tooltip in the bottom right.
    public class LmaoboxUI : MonoBehaviour
    {
        private const float Width = 1280f;
        private const float Height = 720f;
        private const float CategoryStep = 36f;
        private const float RowStep = 26f;
        private const int RowsPerColumn = 23;

        private static readonly Regex Tags = new Regex("<.*?>", RegexOptions.Compiled);
        private static readonly Color Panel = new Color32(12, 12, 14, 255);

        private static int firstRow;
        private static int categoryFirst;
        private int categoryCapacity;
        private int categoryCount;
        private static Material uiMaterial;

        private enum Role { Category, Config, Mod }

        private struct Hit
        {
            public RectTransform rect;
            public Rect bounds;
            public Action click;
            public Role role;
            public bool selected;
            public bool togglable;
            public Module module;
            public TextMeshProUGUI label;
            public TextMeshProUGUI value;
            public Image accentLine;
            public Image highlight;
        }

        private readonly List<Hit> hits = new List<Hit>();
        private RectTransform root;
        private Transform content;
        private Transform canvasTransform;
        private Image cursor;
        private LineRenderer pointerLine;
        private Image[] topLine;
        private TextMeshProUGUI tooltip;

        private string builtSignature;
        private float nextSignature;
        private string shownTip;
        private List<Module> rows = new List<Module>();

        private Vector3 pointer;
        private Vector2 pointerLocal;
        private bool pointerOnMenu;
        private bool inputDown;
        private bool clickLatched = true;
        private float scrollAccumulator;
        private int hovered = -1;

        public static GameObject CreateMenuObject() =>
            new GameObject("iiMenu_LmaoboxUI").AddComponent<LmaoboxUI>().gameObject;

        public static void Enable()
        {
            if (Manager.GetIndex("ImGui Menu")?.enabled == true)
                Manager.Toggle("ImGui Menu");

            if (Manager.GetIndex("Click GUI")?.enabled == true)
                Manager.Toggle("Click GUI");

            if (Manager.GetIndex("Dropdown Menu")?.enabled == true)
                Manager.Toggle("Dropdown Menu");

            if (Manager.GetIndex("Xbox Guide Menu")?.enabled == true)
                Manager.Toggle("Xbox Guide Menu");

            if (Manager.GetIndex("GameSense Menu")?.enabled == true)
                Manager.Toggle("GameSense Menu");

            lmaoboxMenu = true;
            clickGUI = true;
            Frontend.Core.ReloadMenu();
        }

        public static void Disable()
        {
            lmaoboxMenu = false;

            if (Manager.GetIndex("Click GUI")?.enabled != true && !imGuiMenu && !xboxGuideMenu && !dropdownMenu)
                clickGUI = false;

            Frontend.Core.ReloadMenu();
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

            uiMaterial = new Material(GameObj.FindShader("UI/Default"));
            uiMaterial.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);

            root = NewRect("Root", canvasObject.transform, Vector2.zero, new Vector2(Width, Height));
            if (!vr)
                root.localScale = Vector3.one * Mathf.Min(Screen.width / (Width + 80f), Screen.height / (Height + 80f));

            Box(root, Vector2.zero, new Vector2(Width, Height), Panel);

            topLine = new Image[24];
            float segWidth = Width / topLine.Length;
            for (int i = 0; i < topLine.Length; i++)
                topLine[i] = Box(root, new Vector2(-Width / 2f + segWidth * (i + 0.5f), Height / 2f - 6f), new Vector2(segWidth + 1f, 12f), Color.white);

            tooltip = Label(root, "", new Vector2(Width / 2f - 20f - 575f, -Height / 2f + 34f), new Vector2(1150f, 40f), 26f, Color.white, TextAlignmentOptions.Right);

            content = NewRect("Content", root, Vector2.zero, new Vector2(Width, Height));

            cursor = NewRect("Cursor", root, Vector2.zero, new Vector2(18f, 18f)).gameObject.AddComponent<Image>();
            cursor.sprite = ProfilePicture.Circle;
            cursor.color = Color.white;
            cursor.material = uiMaterial;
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

            if (Manager.CurrentCategoryName == "Main")
            {
                List<Module> categories = Categories();
                Module start = categories.FirstOrDefault(category => category.name == "Room Mods") ?? categories.FirstOrDefault();
                if (start != null)
                    Manager.CurrentCategoryName = start.name;
            }

            Rebuild();
        }

        private void OnDestroy()
        {
            MenuCursor.Restore(this);
        }

        private static RectTransform NewRect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image Box(Transform parent, Vector2 position, Vector2 size, Color color)
        {
            Image image = NewRect("Box", parent, position, size).gameObject.AddComponent<Image>();
            image.color = color;
            if (uiMaterial != null)
                image.material = uiMaterial;
            return image;
        }

        private static TextMeshProUGUI Label(Transform parent, string text, Vector2 position, Vector2 size, float fontSize, Color color, TextAlignmentOptions alignment)
        {
            TextMeshProUGUI label = NewRect("Label", parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            label.SafeSetFont(iiMenu.Frontend.Resources.Fonts.activeFont);
            label.SafeSetFontStyle(iiMenu.Frontend.Resources.Fonts.activeFontStyle);
            label.text = text;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;

            Material outline = label.fontMaterial;
            iiMenu.Modules.Classes.OwnedAssets.Track(label.gameObject, label.fontMaterial);
            outline.EnableKeyword(TMPro.ShaderUtilities.Keyword_Outline);
            outline.SetFloat(TMPro.ShaderUtilities.ID_OutlineWidth, 0.15f);
            outline.SetColor(TMPro.ShaderUtilities.ID_OutlineColor, Color.black);
            outline.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);

            return label;
        }

        private static string Clean(string text) => Tags.Replace(text ?? "", "");

        private static string CategoryName(Module module)
        {
            string name = Clean(module.RenderName);
            if (name.EndsWith(" Mods", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 5);
            return name.ToUpperInvariant();
        }

        private static List<Module> Categories() =>
            Manager.modules.TryGetValue("Main", out Module[] main)
                ? main.Where(module => module != null && module.name != "Settings" && Manager.modules.ContainsKey(module.name)).ToList()
                : new List<Module>();

        private List<Module> CurrentRows()
        {
            string category = Manager.CurrentCategoryName;
            IEnumerable<Module> source = Frontend.Core.GetModules();

            if (Manager.modules.TryGetValue(category, out Module[] raw) && raw.Length > 0
                && Categories().Any(entry => entry.name == category))
            {
                Module back = raw[0];
                source = source.Where(module => module != back);
            }

            return source.Where(module => module != null && module.name != category).ToList();
        }

        private string Signature()
        {
            unchecked
            {
                int hash = Manager.CurrentCategoryName.GetHashCode() * 31 + firstRow;
                hash = hash * 31 + categoryFirst;
                foreach (Module module in rows)
                    hash = hash * 31 + (module.RenderName?.GetHashCode() ?? 0);
                return hash + ":" + rows.Count;
            }
        }

        private void Rebuild()
        {
            foreach (Transform child in content)
                Destroy(child.gameObject);

            hits.Clear();
            rows = CurrentRows();

            int capacity = RowsPerColumn * 2;
            firstRow = Mathf.Clamp(firstRow, 0, Mathf.Max(0, rows.Count - capacity));

            BuildCategories();
            BuildRows(capacity);

            builtSignature = Signature();
        }

        private void BuildCategories()
        {
            float x = -Width / 2f + 160f;
            float top = Height / 2f - 60f;
            string current = Manager.CurrentCategoryName;

            List<Module> categories = Categories();
            categoryCount = categories.Count;
            float step = CategoryStep;
            float available = Height - 150f;
            int capacity = Mathf.Max(1, Mathf.FloorToInt(available / step));
            categoryCapacity = capacity;
            categoryFirst = Mathf.Clamp(categoryFirst, 0, Mathf.Max(0, categoryCount - capacity));

            for (int slot = 0; slot < capacity && categoryFirst + slot < categoryCount; slot++)
            {
                Module category = categories[categoryFirst + slot];
                float y = top - step * slot;

                RectTransform area = NewRect("Category", content, new Vector2(x, y), new Vector2(300f, step));
                Image line = Box(area, new Vector2(-150f, 0f), new Vector2(6f, step - 4f), Color.white);
                line.enabled = false;

                TextMeshProUGUI label = Label(area, CategoryName(category), new Vector2(14f, 0f), new Vector2(280f, step), 24f, Color.white, TextAlignmentOptions.Left);

                Module target = category;
                hits.Add(new Hit { rect = area, bounds = new Rect(x - 150f, y - step / 2f, 300f, step), role = Role.Category, selected = current == category.name, module = category, label = label, accentLine = line, click = () => Navigate(target) });
            }

            if (categoryCount > capacity)
            {
                float trackTop = top + step / 2f;
                float trackHeight = capacity * step;
                float thumb = trackHeight * capacity / categoryCount;
                float travel = trackHeight - thumb;
                float thumbY = trackTop - thumb / 2f - travel * categoryFirst / Mathf.Max(1, categoryCount - capacity);
                Box(content, new Vector2(x + 165f, trackTop - trackHeight / 2f), new Vector2(4f, trackHeight), new Color32(40, 40, 44, 255));
                Box(content, new Vector2(x + 165f, thumbY), new Vector2(4f, thumb), Accent());
            }

            float configY = -Height / 2f + 38f;
            RectTransform configArea = NewRect("Configs", content, new Vector2(x, configY), new Vector2(300f, 32f));
            TextMeshProUGUI configLabel = Label(configArea, "CONFIGS", new Vector2(14f, 0f), new Vector2(280f, 32f), 22f, Color.white, TextAlignmentOptions.Left);
            hits.Add(new Hit { rect = configArea, bounds = new Rect(x - 150f, configY - 16f, 300f, 32f), role = Role.Config, label = configLabel, click = () => { Manager.CurrentCategoryName = "Settings"; firstRow = 0; } });
        }

        private void BuildRows(int capacity)
        {
            float[] columnX = { -90f, 350f };
            float columnWidth = 420f;
            float top = Height / 2f - 60f;

            for (int slot = 0; slot < capacity && firstRow + slot < rows.Count; slot++)
            {
                Module module = rows[firstRow + slot];
                int column = slot / RowsPerColumn;
                int line = slot % RowsPerColumn;
                float x = columnX[column];
                float y = top - RowStep * line;

                RectTransform area = NewRect("Row", content, new Vector2(x, y), new Vector2(columnWidth, RowStep));
                Image highlight = Box(area, Vector2.zero, new Vector2(columnWidth, RowStep), Color.white);
                highlight.enabled = false;

                float nameWidth = columnWidth - 110f;
                TextMeshProUGUI name = Label(area, Clean(module.RenderName).ToUpperInvariant(), new Vector2(-columnWidth / 2f + 10f + nameWidth / 2f, 0f), new Vector2(nameWidth, RowStep), 20f, Color.white, TextAlignmentOptions.Left);

                if (module.label)
                    continue;

                if (module.incremental)
                {
                    AddStep(area, module, name, false, x, columnWidth / 2f - 62f, y);
                    AddStep(area, module, name, true, x, columnWidth / 2f - 30f, y);
                    continue;
                }

                string value = RowValue(module);
                TextMeshProUGUI valueLabel = null;
                if (!string.IsNullOrEmpty(value))
                    valueLabel = Label(area, value, new Vector2(columnWidth / 2f - 10f - 75f, 0f), new Vector2(150f, RowStep), 20f, Color.white, TextAlignmentOptions.Right);

                Module target = module;
                hits.Add(new Hit { rect = area, bounds = new Rect(x - columnWidth / 2f, y - RowStep / 2f, columnWidth, RowStep), role = Role.Mod, togglable = module.isTogglable, module = module, label = name, value = valueLabel, highlight = highlight, click = () => Activate(target) });
            }

            if (rows.Count > capacity)
            {
                float track = Height - 120f;
                float thumb = track * capacity / rows.Count;
                float travel = track - thumb;
                float thumbY = Height / 2f - 60f - thumb / 2f - travel * firstRow / Mathf.Max(1, rows.Count - capacity);
                Box(content, new Vector2(Width / 2f - 18f, 0f), new Vector2(4f, track), new Color32(40, 40, 44, 255));
                Box(content, new Vector2(Width / 2f - 18f, thumbY), new Vector2(4f, thumb), Accent());
            }
        }

        private void AddStep(RectTransform area, Module module, TextMeshProUGUI label, bool increment, float rowCenterX, float localX, float y)
        {
            Box(area, new Vector2(localX, 0f), new Vector2(26f, RowStep - 4f), new Color32(32, 32, 36, 255));
            Label(area, increment ? "+" : "-", new Vector2(localX, 0f), new Vector2(26f, RowStep), 20f, Color.white, TextAlignmentOptions.Center);
            hits.Add(new Hit { rect = area, bounds = new Rect(rowCenterX + localX - 13f, y - (RowStep - 4f) / 2f, 26f, RowStep - 4f), role = Role.Mod, module = module, label = label, click = () => Manager.ToggleIncremental(module.name, increment, false) });
        }

        private static string RowValue(Module module)
        {
            if (module.label || module.incremental)
                return "";

            if (module.isTogglable)
                return module.enabled ? "ON" : "OFF";

            if (Manager.modules.TryGetValue(module.name, out Module[] children))
                return (children.Length - 1).ToString();

            return "";
        }

        private static Color Accent(float offset = 0f) => buttonColors[swapButtonColors ? 0 : 1].GetCurrentColor(offset);

        private static void TextColors(out Color on, out Color off)
        {
            on = textColors[0].GetCurrentColor();
            off = textColors[1].GetCurrentColor();

            if (ApproximatelyEqual(on, off))
                off = new Color(off.r * 0.3f, off.g * 0.3f, off.b * 0.3f, off.a);
        }

        private static bool ApproximatelyEqual(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.02f && Mathf.Abs(a.g - b.g) < 0.02f && Mathf.Abs(a.b - b.b) < 0.02f;

        private void Navigate(Module category)
        {
            Manager.CurrentCategoryName = category.name;
            firstRow = 0;
        }

        private void Activate(Module module)
        {
            string previous = Manager.CurrentCategoryName;
            Manager.Toggle(module.name, true, true);

            if (Manager.CurrentCategoryName != previous)
                firstRow = 0;
        }

        private void Update()
        {
            ReadInput();

            bool countRows = Time.unscaledTime > nextSignature;
            if (countRows)
            {
                nextSignature = Time.unscaledTime + 0.2f;
                if (Manager.CurrentCategoryName == "Players")
                    Modules.Categories.Settings.RefreshPlayerButtons();
                rows = CurrentRows();
                if (Signature() != builtSignature)
                    Rebuild();
            }

            Color accent = Accent();
            Color plain = textColors[1].GetCurrentColor();
            TextColors(out Color onColor, out Color offColor);

            for (int i = 0; i < topLine.Length; i++)
                topLine[i].color = Accent(i / (float)topLine.Length);

            hovered = -1;
            for (int i = 0; i < hits.Count; i++)
            {
                Hit hit = hits[i];
                bool over = pointerOnMenu && hit.bounds.Contains(pointerLocal);
                if (over)
                    hovered = i;

                switch (hit.role)
                {
                    case Role.Category:
                        if (hit.label != null)
                            hit.label.FadeColor(hit.selected ? accent : plain);
                        if (hit.accentLine != null)
                        {
                            hit.accentLine.enabled = over;
                            hit.accentLine.color = accent;
                        }
                        break;
                    case Role.Config:
                        if (hit.label != null)
                            hit.label.FadeColor(accent);
                        break;
                    case Role.Mod:
                        Color modColor = hit.togglable ? (hit.module.enabled ? onColor : offColor) : offColor;
                        if (hit.label != null)
                            hit.label.FadeColor(modColor);
                        if (hit.value != null)
                        {
                            if (hit.togglable || countRows)
                                hit.value.text = RowValue(hit.module);
                            hit.value.FadeColor(modColor);
                        }
                        if (hit.highlight != null)
                        {
                            hit.highlight.enabled = over;
                            hit.highlight.color = new Color(accent.r, accent.g, accent.b, 0.9f);
                        }
                        break;
                }
            }

            string tip = hovered >= 0 ? hits[hovered].module?.toolTip : null;
            if (!ReferenceEquals(tip, shownTip))
            {
                shownTip = tip;
                tooltip.text = Clean(tip).ToUpperInvariant();
            }
            tooltip.FadeColor(accent);

            if (!inputDown)
                clickLatched = false;

            if (inputDown && !clickLatched && hovered >= 0)
            {
                clickLatched = true;
                Action click = hits[hovered].click;
                Sounds.Play(Sounds.DefaultSounds["Button"]);
                click?.Invoke();
                nextSignature = 0f;
            }

            int step = Mathf.RoundToInt(scrollAccumulator);
            if (step != 0)
            {
                scrollAccumulator -= step;
                if (pointerLocal.x < -Width / 2f + 330f)
                {
                    int target = Mathf.Clamp(categoryFirst - step, 0, Mathf.Max(0, categoryCount - categoryCapacity));
                    if (target != categoryFirst)
                    {
                        categoryFirst = target;
                        nextSignature = 0f;
                    }
                }
                else
                {
                    int target = Mathf.Clamp(firstRow - step * RowsPerColumn, 0, Mathf.Max(0, rows.Count - RowsPerColumn * 2));
                    if (target != firstRow)
                    {
                        firstRow = target;
                        nextSignature = 0f;
                    }
                }
            }
        }

        private void ReadInput()
        {
            inputDown = false;

            if (XRSettings.isDeviceActive)
                ReadPointer();
            else
                ReadMouse();
        }

        private void ReadMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
                return;

            pointer = mouse.position.value;
            Vector3 local = root.InverseTransformPoint(new Vector3(pointer.x, pointer.y, 0f));
            pointerLocal = new Vector2(local.x, local.y);
            pointerOnMenu = Mathf.Abs(local.x) <= Width / 2f && Mathf.Abs(local.y) <= Height / 2f;
            inputDown = mouse.leftButton.isPressed;
            float wheel = mouse.scroll.value.y;
            scrollAccumulator += (Mathf.Abs(wheel) >= 10f ? wheel / 120f : wheel) * 3f;

            cursor.gameObject.SetActive(true);
            cursor.rectTransform.localPosition = new Vector3(local.x, local.y, 0f);
        }

        private void ReadPointer()
        {
            bool useLeft = Frontend.VR.UsesRightHand();

            var (_, _, _, forward, _) = useLeft ? Controllers.GetTrueLeftHand() : Controllers.GetTrueRightHand();
            Vector3 origin = useLeft ? References.LeftHand.position : References.RightHand.position;
            Vector3 direction = forward.normalized;
            Controllers.SmoothPointer("LmaoboxUI", ref origin, ref direction);

            Camera camera = References.MainCamera;
            if (camera != null && canvasTransform != null)
            {
                Vector3 toViewer = camera.transform.position - transform.position;
                canvasTransform.localRotation = Vector3.Dot(toViewer, transform.forward) > 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            }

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
                    pointerLocal = new Vector2(local.x, local.y);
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

            bool trigger = (useLeft ? Controllers.leftTrigger : Controllers.rightTrigger) > 0.5f;
            inputDown = trigger && pointerOnMenu;

            if (pointerOnMenu)
                scrollAccumulator += (useLeft ? Controllers.leftJoystick.y : Controllers.rightJoystick.y) * Time.unscaledDeltaTime * 8f;
        }
    }
}
