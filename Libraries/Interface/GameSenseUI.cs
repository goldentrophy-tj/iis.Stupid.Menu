/*
 * ii's Stupid Menu  Libraries/Interface/GameSenseUI.cs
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
    public class GameSenseUI : MonoBehaviour
    {
        private const float Width = 1280f;
        private const float Height = 960f;
        private const float RailWidth = 104f;
        private const float RowStep = 40f;
        private const int RowsPerColumn = 22;

        private static float SegTop => Height / 2f - 30f;
        private static float SegBot => -Height / 2f + 22f;
        private static float SegCY => (SegTop + SegBot) / 2f;
        private static float SegH => SegTop - SegBot;
        private static float IconX => -Width / 2f + RailWidth / 2f;
        private static float SepX => -Width / 2f + RailWidth;

        private static readonly Regex Tags = new Regex("<.*?>", RegexOptions.Compiled);
        private static readonly Color LeftBackground = new Color32(13, 13, 13, 255);
        private static readonly Color RightBackground = new Color32(16, 16, 16, 255);
        private static readonly Color PanelInner = new Color32(23, 23, 23, 255);
        private static readonly Color PanelOutline = new Color32(41, 41, 41, 255);
        private static readonly Color Separator = new Color32(80, 80, 80, 255);

        private static readonly (string icon, string category)[] RailTabs =
        {
            ("rage", "Gamemode Mods"),
            ("antiaim", "Rig Mods"),
            ("legit", "Projectile Mods"),
            ("visual", "Visual Mods"),
            ("misc", "Main"),
            ("skins", "Fun Mods"),
            ("players", "Players"),
            ("config", "Settings")
        };

        private static Material uiMaterial;
        private static Material rightMaterial;
        private static Material innerMaterial;
        private static readonly Dictionary<string, Texture2D> iconCache = new Dictionary<string, Texture2D>();

        private enum Role { Tab, Mod, Nav }

        private struct Hit
        {
            public Rect bounds;
            public Action click;
            public Role role;
            public bool selected;
            public bool togglable;
            public Module module;
            public TextMeshProUGUI label;
            public Image box;
            public Image highlight;
            public RawImage icon;
        }

        private readonly List<Hit> hits = new List<Hit>();
        private RectTransform root;
        private Transform content;
        private Transform canvasTransform;
        private Image cursor;
        private LineRenderer pointerLine;
        private Image[] topLine;

        private string builtSignature;
        private float nextSignature;
        private int firstRow;

        private Vector3 pointer;
        private Vector2 pointerLocal;
        private bool pointerOnMenu;
        private bool inputDown;
        private bool clickLatched = true;
        private float scrollAccumulator;
        private int hovered = -1;

        public static GameObject CreateMenuObject() =>
            new GameObject("iiMenu_GameSenseUI").AddComponent<GameSenseUI>().gameObject;

        public static void Enable()
        {
            foreach (string mode in new[] { "ImGui Menu", "Click GUI", "Dropdown Menu", "Xbox Guide Menu", "LMAOBOX UI" })
                if (Manager.GetIndex(mode)?.enabled == true)
                    Manager.Toggle(mode);

            gamesenseMenu = true;
            clickGUI = true;
            Frontend.Core.ReloadMenu();
        }

        public static void Disable()
        {
            gamesenseMenu = false;

            if (Manager.GetIndex("Click GUI")?.enabled != true && !imGuiMenu && !xboxGuideMenu && !dropdownMenu && !lmaoboxMenu)
                clickGUI = false;

            Frontend.Core.ReloadMenu();
        }

        private static Color Accent(float offset = 0f) => Color.HSVToRGB(Mathf.Repeat(offset + Time.unscaledTime / 2f, 1f), 0.3f, 1f);

        private void Awake()
        {
            bool vr = XRSettings.isDeviceActive;

            GameObject canvasObject = new GameObject("Canvas");
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            iiMenu.Modules.Classes.LightingOverlay.Track(canvasObject);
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

            rightMaterial = new Material(uiMaterial) { color = RightBackground };
            innerMaterial = new Material(uiMaterial) { color = PanelInner };

            root = NewRect("Root", canvasObject.transform, Vector2.zero, new Vector2(Width, Height));
            if (!vr)
                root.localScale = Vector3.one * Mathf.Min(Screen.width / (Width + 80f), Screen.height / (Height + 80f));

            Box(root, Vector2.zero, new Vector2(Width, Height), LeftBackground);
            Box(root, new Vector2((SepX + Width / 2f) / 2f, 0f), new Vector2(Width / 2f - SepX, Height), Color.white).material = rightMaterial;
            LayeredFrame(root, Width, Height);

            topLine = new Image[32];
            float lineInset = 10f;
            float segWidth = (Width - 2f * lineInset) / topLine.Length;
            for (int i = 0; i < topLine.Length; i++)
                topLine[i] = Box(root, new Vector2(-Width / 2f + lineInset + segWidth * (i + 0.5f), Height / 2f - 13f), new Vector2(segWidth + 1f, 6f), Color.white);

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

            if (!RailTabs.Any(tab => tab.category == Manager.CurrentCategoryName))
                Manager.CurrentCategoryName = "Main";

            Rebuild();
        }

        private void OnDestroy()
        {
            MenuCursor.Restore(this);
        }

        private static Texture2D Icon(string name)
        {
            if (iconCache.TryGetValue(name, out Texture2D texture) && texture != null)
                return texture;
            texture = iiMenu.Libraries.Core.Assets.LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Themes/GameSense/{name}.png", $"Images/Themes/GameSense/{name}.png");
            iconCache[name] = texture;
            return texture;
        }

        private static string Clean(string text) => Tags.Replace(text ?? "", "");

        private IEnumerable<Module> CategoryRows(string category)
        {
            Module[] raw;
            if (category == "Favorite Mods")
                raw = Manager.FavoriteRows();
            else if (Manager.IsEnabledCategory(category))
                raw = Manager.GetEnabledRows(category).ToArray();
            else if (!Manager.modules.TryGetValue(category, out raw))
                return Enumerable.Empty<Module>();
            return raw.Where(m => m != null && !m.RenderName.StartsWith("Exit", StringComparison.OrdinalIgnoreCase) && m.name != "DebugMenuName" && m.name != "DebugColor");
        }

        private string Signature()
        {
            unchecked
            {
                int hash = (Manager.CurrentCategoryName.GetHashCode() * 31 + firstRow) * 31 + Strings.FollowMenuSettings(CleanCategory(Manager.CurrentCategoryName)).GetHashCode();
                foreach (Module module in CategoryRows(Manager.CurrentCategoryName))
                    hash = hash * 31 + Strings.FollowMenuSettings(Clean(module.RenderName)).GetHashCode() + (module.enabled ? 7 : 0);
                return hash + "|" + TextSettingsSignature();
            }
        }

        private static string TextSettingsSignature() => string.Join("|",
            iiMenu.Frontend.Resources.Fonts.activeFont?.GetInstanceID(), iiMenu.Frontend.Resources.Fonts.activeFontStyle,
            Frontend.Keyboard.characterDistance, outlineText, textOutlineAmount, outlineColor, underlineText, smallCapsText, strikethroughText, redactText);

        private void Rebuild()
        {
            foreach (Transform child in content)
                Destroy(child.gameObject);
            hits.Clear();

            BuildRail();
            BuildContent();

            builtSignature = Signature();
        }

        private void BuildRail()
        {
            string current = Manager.CurrentCategoryName;
            float step = SegH / RailTabs.Length;
            float top = SegTop - step / 2f;

            for (int i = 0; i < RailTabs.Length; i++)
            {
                (string iconName, string category) = RailTabs[i];
                float y = top - step * i;
                bool selected = current == category || (category == "Main" && !RailTabs.Any(t => t.category == current));

                if (selected)
                    BuildSelectedTab(y, step * 0.62f);

                RectTransform area = NewRect("Tab", content, new Vector2(IconX, y), new Vector2(RailWidth, step));

                RawImage icon = NewRect("Icon", area, Vector2.zero, new Vector2(62f, 62f)).gameObject.AddComponent<RawImage>();
                icon.texture = Icon(iconName);
                icon.material = uiMaterial;
                icon.raycastTarget = false;

                string target = category;
                hits.Add(new Hit { bounds = new Rect(IconX - RailWidth / 2f, y - step / 2f, RailWidth, step), role = Role.Tab, selected = selected, icon = icon, click = () => Navigate(target) });
            }
        }

        private void BuildSelectedTab(float y, float height)
        {
            float left = -Width / 2f + 8f;
            float top = Height / 2f - 16f;
            float bottom = -Height / 2f + 8f;
            float tabTop = y + height / 2f;
            float tabBottom = y - height / 2f;
            float width = SepX + 1f - left;
            float centerX = left + width / 2f;

            Box(content, new Vector2(centerX, y), new Vector2(width, height), Color.white).material = rightMaterial;
            Box(content, new Vector2(centerX, tabTop), new Vector2(width, 2f), Separator);
            Box(content, new Vector2(centerX, tabBottom), new Vector2(width, 2f), Separator);
            Box(content, new Vector2(SepX, (top + tabTop) / 2f), new Vector2(2f, top - tabTop), Separator);
            Box(content, new Vector2(SepX, (bottom + tabBottom) / 2f), new Vector2(2f, tabBottom - bottom), Separator);
        }

        private void BuildContent()
        {
            string category = Manager.CurrentCategoryName;
            List<Module> rows = CategoryRows(category).ToList();

            float px0 = SepX + 10f;
            float px1 = Width / 2f - 14f;
            float panelW = px1 - px0;
            float panelCX = (px0 + px1) / 2f;

            RectTransform panel = NewRect("Panel", content, new Vector2(panelCX, SegCY), new Vector2(panelW, SegH));
            Box(panel, Vector2.zero, new Vector2(panelW, SegH), Color.white).material = innerMaterial;
            Frame(panel, panelW, SegH, PanelOutline, 2f);

            string title = CleanCategory(category);
            float legendLeft = -panelW / 2f + 30f;
            TextMeshProUGUI legend = Label(panel, title, new Vector2(legendLeft + 150f, SegH / 2f - 1f), new Vector2(300f, 24f), 17f, new Color(0.72f, 0.72f, 0.72f), TextAlignmentOptions.Left);
            float legendW = Mathf.Min(legend.preferredWidth, 300f);
            Box(panel, new Vector2(legendLeft + legendW / 2f, SegH / 2f - 1f), new Vector2(legendW + 10f, 2f), Color.white).material = innerMaterial;
            legend.transform.SetAsLastSibling();

            int capacity = RowsPerColumn * 2;
            firstRow = Mathf.Clamp(firstRow, 0, Mathf.Max(0, rows.Count - capacity));

            float colGap = 36f;
            float columnWidth = (panelW - 3f * colGap) / 2f;
            float[] columnX = { px0 + colGap, px0 + 2f * colGap + columnWidth };
            float rowTop = SegTop - 44f;

            for (int slot = 0; slot < capacity && firstRow + slot < rows.Count; slot++)
            {
                Module module = rows[firstRow + slot];
                int column = slot / RowsPerColumn;
                int line = slot % RowsPerColumn;
                float x = columnX[column];
                float y = rowTop - RowStep * line;

                RectTransform area = NewRect("Row", content, new Vector2(x + columnWidth / 2f, y), new Vector2(columnWidth, RowStep));
                Image highlight = Box(area, Vector2.zero, new Vector2(columnWidth, RowStep), Color.white);
                highlight.enabled = false;
                float areaCX = x + columnWidth / 2f;

                if (module.label)
                {
                    Label(area, Clean(module.RenderName), Vector2.zero, new Vector2(columnWidth - 24f, RowStep), 19f, new Color(0.72f, 0.72f, 0.75f), TextAlignmentOptions.Left);
                    continue;
                }

                if (module.incremental)
                {
                    float iw = columnWidth - 90f;
                    TextMeshProUGUI stepName = Label(area, Clean(module.RenderName), new Vector2(-columnWidth / 2f + 12f + iw / 2f, 0f), new Vector2(iw, RowStep), 19f, Color.white, TextAlignmentOptions.Left);
                    AddStep(area, module, stepName, areaCX, columnWidth / 2f - 58f, y, false);
                    AddStep(area, module, stepName, areaCX, columnWidth / 2f - 26f, y, true);
                    continue;
                }

                bool check = module.isTogglable;
                Image box = null;
                if (check)
                {
                    box = Box(area, new Vector2(-columnWidth / 2f + 12f, 0f), new Vector2(13f, 13f), Color.white);
                    box.enabled = true;
                }

                float nameX = -columnWidth / 2f + (check ? 32f : 12f);
                float nameW = columnWidth - (check ? 44f : 24f);
                TextMeshProUGUI name = Label(area, Clean(module.RenderName), new Vector2(nameX + nameW / 2f, 0f), new Vector2(nameW, RowStep), 19f, Color.white, TextAlignmentOptions.Left);

                Module target = module;
                Role role = check ? Role.Mod : Role.Nav;
                hits.Add(new Hit { bounds = new Rect(x, y - RowStep / 2f, columnWidth, RowStep), role = role, togglable = check, module = module, label = name, box = box, highlight = highlight, click = () => Activate(target) });
            }

            if (rows.Count > capacity)
            {
                float track = SegH - 20f;
                float thumb = track * capacity / rows.Count;
                float travel = track - thumb;
                float thumbY = SegCY + track / 2f - thumb / 2f - travel * firstRow / Mathf.Max(1, rows.Count - capacity);
                Box(content, new Vector2(px1 - 12f, SegCY), new Vector2(4f, track), new Color32(40, 40, 44, 255));
                Box(content, new Vector2(px1 - 12f, thumbY), new Vector2(4f, thumb), Accent());
            }
        }

        private void AddStep(RectTransform area, Module module, TextMeshProUGUI label, float rowCenterX, float localX, float y, bool increment)
        {
            Box(area, new Vector2(localX, 0f), new Vector2(26f, RowStep - 6f), new Color32(32, 32, 32, 255));
            Label(area, "", new Vector2(localX, 0f), new Vector2(26f, RowStep), 20f, Color.white, TextAlignmentOptions.Center).text = increment ? "+" : "-";
            hits.Add(new Hit { bounds = new Rect(rowCenterX + localX - 13f, y - (RowStep - 6f) / 2f, 26f, RowStep - 6f), role = Role.Mod, module = module, label = label, click = () => Manager.ToggleIncremental(module.name, increment, false) });
        }

        private static string CleanCategory(string category)
        {
            string name = Clean(category);
            if (name.EndsWith(" Mods", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 5);
            return name.ToUpperInvariant();
        }

        private void Navigate(string category)
        {
            Manager.CurrentCategoryName = category;
            firstRow = 0;
            nextSignature = 0f;
        }

        private void Activate(Module module)
        {
            string previous = Manager.CurrentCategoryName;
            Manager.Toggle(module.name, true, true);
            if (Manager.CurrentCategoryName != previous)
                firstRow = 0;
            nextSignature = 0f;
        }

        private void Update()
        {
            ReadInput();

            if (Time.unscaledTime > nextSignature)
            {
                nextSignature = Time.unscaledTime + 0.2f;
                if (Manager.CurrentCategoryName == "Players")
                    Modules.Categories.Settings.RefreshPlayerButtons();
                if (Signature() != builtSignature)
                    Rebuild();
            }

            Color accent = Accent();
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
                    case Role.Tab:
                        if (hit.icon != null)
                            hit.icon.color = (hit.selected || over) ? Color.white : new Color(0.55f, 0.55f, 0.58f);
                        if (hit.box != null)
                            hit.box.color = accent;
                        break;
                    case Role.Mod:
                        if (hit.box != null)
                            hit.box.color = hit.module.enabled ? accent : (Color)new Color32(32, 32, 36, 255);
                        if (hit.label != null)
                            hit.label.color = hit.module.enabled ? Color.white : new Color(0.5f, 0.5f, 0.53f);
                        if (hit.highlight != null)
                        {
                            hit.highlight.enabled = over;
                            hit.highlight.color = new Color(accent.r, accent.g, accent.b, 0.12f);
                        }
                        break;
                    case Role.Nav:
                        if (hit.label != null)
                            hit.label.color = over ? accent : new Color(0.72f, 0.72f, 0.75f);
                        if (hit.highlight != null)
                        {
                            hit.highlight.enabled = over;
                            hit.highlight.color = new Color(accent.r, accent.g, accent.b, 0.12f);
                        }
                        break;
                }
            }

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
                List<Module> rows = CategoryRows(Manager.CurrentCategoryName).ToList();
                int target = Mathf.Clamp(firstRow - step * RowsPerColumn, 0, Mathf.Max(0, rows.Count - RowsPerColumn * 2));
                if (target != firstRow)
                {
                    firstRow = target;
                    nextSignature = 0f;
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
            Controllers.SmoothPointer("GameSenseUI", ref origin, ref direction);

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

            pointerLine.startColor = Accent();
            pointerLine.endColor = Accent(0.5f);
            pointerLine.SetPosition(0, origin);
            pointerLine.SetPosition(1, end);

            bool trigger = (useLeft ? Controllers.leftTrigger : Controllers.rightTrigger) > 0.5f;
            inputDown = trigger && pointerOnMenu;

            if (pointerOnMenu)
                scrollAccumulator += (useLeft ? Controllers.leftJoystick.y : Controllers.rightJoystick.y) * Time.unscaledDeltaTime * 8f;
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
            image.raycastTarget = false;
            return image;
        }

        private static void Frame(Transform parent, float w, float h, Color color, float t = 1f)
        {
            Box(parent, new Vector2(0f, h / 2f - t / 2f), new Vector2(w, t), color);
            Box(parent, new Vector2(0f, -h / 2f + t / 2f), new Vector2(w, t), color);
            Box(parent, new Vector2(-w / 2f + t / 2f, 0f), new Vector2(t, h), color);
            Box(parent, new Vector2(w / 2f - t / 2f, 0f), new Vector2(t, h), color);
        }

        private static void LayeredFrame(Transform parent, float w, float h)
        {
            Frame(parent, w, h, new Color32(55, 55, 55, 255), 2f);
            Frame(parent, w - 4f, h - 4f, new Color32(38, 38, 38, 255), 4f);
            Frame(parent, w - 12f, h - 12f, new Color32(5, 5, 5, 255), 2f);
        }

        private static TextMeshProUGUI Label(Transform parent, string text, Vector2 position, Vector2 size, float fontSize, Color color, TextAlignmentOptions alignment)
        {
            TextMeshProUGUI label = NewRect("Label", parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            label.SafeSetFont(iiMenu.Frontend.Resources.Fonts.activeFont);
            label.SafeSetFontStyle(iiMenu.Frontend.Resources.Fonts.activeFontStyle);
            label.text = Strings.FollowMenuSettings(text);
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            Frontend.Core.FollowMenuSettings(label);

            Material outline = label.fontMaterial;
            iiMenu.Modules.Classes.OwnedAssets.Track(label.gameObject, label.fontMaterial);
            outline.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);

            return label;
        }
    }
}
