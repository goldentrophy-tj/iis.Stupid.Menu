/*
 * ii's Stupid Menu  Libraries/Interface/XboxGuide.cs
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
    // A menu styled after the Xbox 360 Guide: tab strips on either side, a white list in the middle and button hints along the bottom
    public class XboxGuide : MonoBehaviour
    {
        private const float Width = 1280f;
        private const float Height = 720f;
        private const float PanelWidth = 1080f;
        private const float PanelHeight = 500f;
        private const float StripWidth = 64f;
        private const float RowHeight = 55f;
        private const int VisibleRows = 9;

        private static readonly string[] TabNames = { "Mods", "Favorites", "Enabled", "Players", "Settings" };
        private static readonly string[] TabCategories = { "Main", "Favorite Mods", "Enabled Mods", "Players", "Settings" };
        private static readonly HashSet<string> TabEntries = new HashSet<string> { "Settings", "Players", "Favorite Mods", "Enabled Mods" };
        private static readonly Regex Tags = new Regex("<.*?>", RegexOptions.Compiled);

        private static readonly Color Light = new Color32(232, 236, 238, 255);
        private static readonly Color StripGray = new Color32(171, 183, 190, 255);
        private static readonly Color StripDark = new Color32(76, 87, 93, 255);
        private static readonly Color Separator = new Color32(199, 205, 209, 255);
        private static readonly Color RowText = new Color32(58, 65, 70, 255);
        private static readonly Color Hover = new Color32(205, 231, 211, 255);
        private static readonly Color Green = new Color32(95, 174, 60, 255);

        private static int activeTab;
        private static int firstRow;
        private static string lastCategory;

        private struct Hit
        {
            public RectTransform rect;
            public Action click;
            public Image background;
            public Color normal;
            public Color hover;
        }

        private readonly List<Hit> hits = new List<Hit>();
        private RectTransform root;
        private Transform content;
        private Transform canvasTransform;
        private TextMeshProUGUI clock;
        private Image cursor;
        private LineRenderer pointerLine;

        private string builtSignature;
        private float nextSignature;
        private List<Module> rows = new List<Module>();

        private Vector3 pointer;
        private bool pointerOnMenu;
        private bool clickPressed;
        private bool lastTrigger;
        private float scrollAccumulator;
        private int hovered = -1;

        private CursorLockMode previousLock;
        private bool previousVisible;

        public static GameObject CreateMenuObject() =>
            new GameObject("iiMenu_XboxGuide").AddComponent<XboxGuide>().gameObject;

        public static void Enable()
        {
            if (Manager.GetIndex("ImGui Menu")?.enabled == true)
                Manager.Toggle("ImGui Menu");

            if (Manager.GetIndex("Click GUI")?.enabled == true)
                Manager.Toggle("Click GUI");

            if (Manager.GetIndex("Dropdown Menu")?.enabled == true)
                Manager.Toggle("Dropdown Menu");

            if (Manager.GetIndex("LMAOBOX UI")?.enabled == true)
                Manager.Toggle("LMAOBOX UI");

            xboxGuideMenu = true;
            clickGUI = true;
            Frontend.Core.ReloadMenu();
        }

        public static void Disable()
        {
            xboxGuideMenu = false;

            if (Manager.GetIndex("Click GUI")?.enabled != true && !imGuiMenu && !dropdownMenu)
                clickGUI = false;

            Frontend.Core.ReloadMenu();
        }

        private void Awake()
        {
            bool vr = XRSettings.isDeviceActive;

            GameObject canvasObject = new GameObject("Canvas");
            canvasObject.transform.SetParent(transform, false);
            canvasTransform = canvasObject.transform;
            Canvas canvas = canvasObject.AddComponent<Canvas>();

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
                previousLock = Cursor.lockState;
                previousVisible = Cursor.visible;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = false;
            }

            root = NewRect("Root", canvasObject.transform, Vector2.zero, new Vector2(Width, Height));
            if (!vr)
                root.localScale = Vector3.one * Mathf.Min(Screen.width / (Width + 80f), Screen.height / (Height + 80f));

            Image dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, vr ? 0.55f : 0.45f);

            Label(root, doCustomName ? Frontend.Core.FormatMenuName(customMenuName) : menuName, new Vector2(-300f, 300f), new Vector2(640f, 60f), 40f, Color.white, TextAlignmentOptions.Left, FontStyles.Bold);
            clock = Label(root, "", new Vector2(450f, 300f), new Vector2(300f, 60f), 34f, Color.white, TextAlignmentOptions.Right, FontStyles.Bold);

            content = NewRect("Content", root, Vector2.zero, new Vector2(Width, Height));

            cursor = NewRect("Cursor", root, Vector2.zero, new Vector2(18f, 18f)).gameObject.AddComponent<Image>();
            cursor.sprite = ProfilePicture.Circle;
            cursor.color = Color.white;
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

            SyncTab();
            Rebuild();
        }

        private void OnDestroy()
        {
            if (!XRSettings.isDeviceActive)
            {
                Cursor.lockState = previousLock;
                Cursor.visible = previousVisible;
            }
        }

        private static void SyncTab()
        {
            string category = Manager.CurrentCategoryName;
            if (category == lastCategory)
                return;

            lastCategory = category;
            int match = Array.IndexOf(TabCategories, category);
            if (match >= 0)
                activeTab = match;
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
            return image;
        }

        private static TextMeshProUGUI Label(Transform parent, string text, Vector2 position, Vector2 size, float fontSize, Color color, TextAlignmentOptions alignment, FontStyles style = FontStyles.Normal)
        {
            TextMeshProUGUI label = NewRect("Label", parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            label.SafeSetFont(iiMenu.Frontend.Resources.Fonts.activeFont);
            label.text = text;
            label.fontSize = fontSize;
            label.color = color;
            label.fontStyle = style;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            return label;
        }

        private static string Clean(string text) => Tags.Replace(text ?? "", "");

        private List<Module> CurrentRows()
        {
            string category = Manager.CurrentCategoryName;
            IEnumerable<Module> list;

            switch (category)
            {
                case "Main":
                    list = Manager.modules["Main"].Where(module => module != null && !TabEntries.Contains(module.name));
                    break;
                case "Favorite Mods":
                    list = favorites.Select(Manager.GetIndex).Where(module => module != null);
                    break;
                case "Enabled Mods":
                case "Enabled Settings":
                    list = Manager.GetEnabledRows(category, includeBack: category == "Enabled Settings");
                    break;
                default:
                    list = Manager.modules.TryGetValue(category, out Module[] modules) ? modules.Where(module => module != null) : Enumerable.Empty<Module>();
                    break;
            }

            return list.ToList();
        }

        private string Signature()
        {
            unchecked
            {
                int hash = Manager.CurrentCategoryName.GetHashCode() * 31 + activeTab * 7 + firstRow;
                foreach (Module module in rows)
                    hash = hash * 31 + (module.RenderName?.GetHashCode() ?? 0) + (module.enabled ? 1 : 0);
                return hash + ":" + rows.Count;
            }
        }

        private void Rebuild()
        {
            foreach (Transform child in content)
                Destroy(child.gameObject);

            hits.Clear();
            rows = CurrentRows();
            firstRow = Mathf.Clamp(firstRow, 0, Mathf.Max(0, rows.Count - VisibleRows));

            float left = -PanelWidth / 2f;
            float right = PanelWidth / 2f;
            int count = TabNames.Length;
            float contentLeft = left + StripWidth * (activeTab + 1);
            float contentRight = right - StripWidth * (count - 1 - activeTab);
            float contentCenter = (contentLeft + contentRight) / 2f;
            float contentWidth = contentRight - contentLeft;
            float top = PanelHeight / 2f;

            Box(content, new Vector2(contentCenter, 0f), new Vector2(contentWidth, PanelHeight), Light);

            for (int tab = 0; tab < count; tab++)
            {
                bool active = tab == activeTab;
                float x = tab <= activeTab ? left + StripWidth * tab + StripWidth / 2f : right - StripWidth * (count - 1 - tab) - StripWidth / 2f;
                Color color = active ? Light : tab == activeTab + 1 ? StripDark : StripGray;

                Image strip = Box(content, new Vector2(x, 0f), new Vector2(StripWidth, PanelHeight), color);
                TextMeshProUGUI text = Label(strip.transform, TabNames[tab], Vector2.zero, new Vector2(PanelHeight - 20f, StripWidth - 8f), 30f,
                    active ? (Color)new Color32(120, 128, 133, 255) : tab == activeTab + 1 ? Color.white : (Color)new Color32(70, 80, 86, 255), TextAlignmentOptions.Center, FontStyles.Bold);
                text.rectTransform.localRotation = Quaternion.Euler(0f, 0f, tab < activeTab ? 90f : -90f);

                int target = tab;
                hits.Add(new Hit { rect = strip.rectTransform, click = () => SelectTab(target), background = active ? null : strip, normal = color, hover = Color.Lerp(color, Color.white, 0.25f) });
            }

            for (int i = 0; i < VisibleRows && firstRow + i < rows.Count; i++)
            {
                Module module = rows[firstRow + i];
                float y = top - RowHeight / 2f - RowHeight * i;

                Image row = Box(content, new Vector2(contentCenter, y), new Vector2(contentWidth, RowHeight), Light);
                Box(row.transform, new Vector2(0f, -RowHeight / 2f + 0.5f), new Vector2(contentWidth, 1.5f), Separator);

                Color text = module.label ? (Color)new Color32(130, 138, 143, 255) : RowText;
                Label(row.transform, Clean(module.RenderName), new Vector2(-24f, 0f), new Vector2(contentWidth - (module.incremental ? 260f : 150f), RowHeight), 28f, text, TextAlignmentOptions.Left);

                if (!module.label)
                {
                    if (module.incremental)
                    {
                        AddStep(row, module, false, contentWidth / 2f - 110f);
                        AddStep(row, module, true, contentWidth / 2f - 50f);
                        continue;
                    }

                    if (module.isTogglable)
                    {
                        Box(row.transform, new Vector2(contentWidth / 2f - 40f, 0f), new Vector2(30f, 30f), new Color32(120, 128, 133, 255));
                        Box(row.transform, new Vector2(contentWidth / 2f - 40f, 0f), new Vector2(26f, 26f), module.enabled ? Green : Color.white);
                    }
                    else if (Manager.modules.TryGetValue(module.name, out Module[] children))
                    {
                        Label(row.transform, (children.Length - 1).ToString(), new Vector2(contentWidth / 2f - 100f, 0f), new Vector2(80f, RowHeight), 26f, new Color32(110, 118, 123, 255), TextAlignmentOptions.Right);
                        Label(row.transform, ">", new Vector2(contentWidth / 2f - 40f, 0f), new Vector2(40f, RowHeight), 30f, new Color32(110, 118, 123, 255), TextAlignmentOptions.Center, FontStyles.Bold);
                    }

                    Module target = module;
                    hits.Add(new Hit { rect = row.rectTransform, click = () => Activate(target), background = row, normal = Light, hover = Hover });
                }
            }

            if (rows.Count > VisibleRows)
            {
                float track = PanelHeight - 16f;
                float thumb = track * VisibleRows / rows.Count;
                float travel = track - thumb;
                float thumbY = top - 8f - thumb / 2f - travel * firstRow / Mathf.Max(1, rows.Count - VisibleRows);
                Box(content, new Vector2(contentRight - 8f, 0f), new Vector2(5f, track), Separator);
                Box(content, new Vector2(contentRight - 8f, thumbY), new Vector2(5f, thumb), new Color32(110, 118, 123, 255));
            }

            float footerY = -PanelHeight / 2f - 50f;
            AddHint("A", "Select", -480f, footerY, new Color32(95, 174, 60, 255), null);
            AddHint("B", "Back", -300f, footerY, new Color32(217, 64, 47, 255), GoBack);
            AddHint("X", "Close", -130f, footerY, new Color32(47, 120, 196, 255), () => Frontend.Core.CloseMenu());
            AddHint("Y", "Home", 40f, footerY, new Color32(229, 184, 42, 255), GoHome);

            builtSignature = Signature();
        }

        private void AddStep(Image row, Module module, bool increment, float x)
        {
            Image button = Box(row.transform, new Vector2(x, 0f), new Vector2(46f, 40f), new Color32(120, 128, 133, 255));
            Label(button.transform, increment ? "+" : "-", Vector2.zero, new Vector2(46f, 40f), 36f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            hits.Add(new Hit { rect = button.rectTransform, click = () => Modules.Manager.ToggleIncremental(module.name, increment, false), background = button, normal = new Color32(120, 128, 133, 255), hover = Green });
        }

        private void AddHint(string letter, string text, float x, float y, Color color, Action click)
        {
            Image circle = Box(content, new Vector2(x, y), new Vector2(46f, 46f), color);
            circle.sprite = ProfilePicture.Circle;
            Label(circle.transform, letter, Vector2.zero, new Vector2(46f, 46f), 28f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            Label(content, text, new Vector2(x + 140f, y), new Vector2(200f, 46f), 30f, Color.white, TextAlignmentOptions.Left, FontStyles.Bold);

            if (click != null)
                hits.Add(new Hit { rect = circle.rectTransform, click = click, background = circle, normal = color, hover = Color.Lerp(color, Color.white, 0.3f) });
        }

        private void SelectTab(int tab)
        {
            activeTab = tab;
            firstRow = 0;
            lastCategory = TabCategories[tab];

            if (tab == 3)
                Modules.Categories.Settings.PlayersTab();
            else
                Manager.CurrentCategoryName = TabCategories[tab];

            Sounds.Play(Sounds.DefaultSounds["Button"]);
        }

        private void Activate(Module module)
        {
            string previous = Manager.CurrentCategoryName;
            Manager.Toggle(module.name, true, true);

            if (Manager.CurrentCategoryName != previous)
                firstRow = 0;
        }

        private void GoBack()
        {
            if (Manager.CurrentCategoryName != "Main" && !TabCategories.Contains(Manager.CurrentCategoryName))
                Manager.Toggle(Manager.modules[Manager.CurrentCategoryName][0].name, true, true);
            else
                GoHome();

            firstRow = 0;
        }

        private void GoHome()
        {
            activeTab = 0;
            firstRow = 0;
            lastCategory = "Main";
            Manager.CurrentCategoryName = "Main";
        }

        private void Update()
        {
            clock.text = DateTime.Now.ToString("h:mm tt");

            SyncTab();
            ReadInput();

            if (Time.unscaledTime > nextSignature)
            {
                nextSignature = Time.unscaledTime + 0.2f;
                rows = CurrentRows();
                if (Signature() != builtSignature)
                    Rebuild();
            }

            hovered = -1;
            for (int i = 0; i < hits.Count; i++)
            {
                Hit hit = hits[i];
                bool over = pointerOnMenu && hit.rect.rect.Contains(hit.rect.InverseTransformPoint(pointer));
                if (hit.background != null)
                    hit.background.color = over ? hit.hover : hit.normal;

                if (over)
                    hovered = i;
            }

            if (clickPressed && hovered >= 0)
            {
                Action click = hits[hovered].click;
                Sounds.Play(Sounds.DefaultSounds["Button"]);
                click?.Invoke();
                nextSignature = 0f;
            }

            int step = Mathf.RoundToInt(scrollAccumulator);
            if (step != 0)
            {
                scrollAccumulator -= step;
                int target = Mathf.Clamp(firstRow - step, 0, Mathf.Max(0, rows.Count - VisibleRows));
                if (target != firstRow)
                {
                    firstRow = target;
                    nextSignature = 0f;
                }
            }
        }

        private void ReadInput()
        {
            clickPressed = false;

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
            pointerOnMenu = true;
            clickPressed = mouse.leftButton.wasPressedThisFrame;
            float wheel = mouse.scroll.value.y;
            scrollAccumulator += (Mathf.Abs(wheel) >= 10f ? wheel / 120f : wheel) * 3f;

            cursor.gameObject.SetActive(true);
            cursor.rectTransform.position = pointer;
        }

        private void ReadPointer()
        {
            bool useLeft = rightHand || (bothHands && References.InputPoller.rightControllerSecondaryButton);

            var (_, _, _, forward, _) = useLeft ? Controllers.GetTrueLeftHand() : Controllers.GetTrueRightHand();
            Vector3 origin = useLeft ? References.LeftHand.position : References.RightHand.position;
            Vector3 direction = forward.normalized;
            Controllers.SmoothPointer("XboxGuide", ref origin, ref direction);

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
            clickPressed = trigger && !lastTrigger && pointerOnMenu;
            lastTrigger = trigger;

            if (pointerOnMenu)
                scrollAccumulator += Controllers.rightJoystick.y * Time.unscaledDeltaTime * 8f;
        }
    }
}
