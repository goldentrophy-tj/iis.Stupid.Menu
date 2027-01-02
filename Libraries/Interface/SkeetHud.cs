/*
 * ii's Stupid Menu  Libraries/Interface/SkeetHud.cs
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
using iiMenu.Modules;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

namespace iiMenu.Libraries.Interface
{
    public class SkeetHud : MonoBehaviour
    {
        private const float PanelWidth = 208f;
        private const float PadX = 9f;
        private const float RowStep = 15f;
        private const float RainbowHeight = 2f;
        private const float TopPad = 5f;
        private const float BottomPad = 7f;
        private const int RainbowSegments = 32;

        private static readonly Regex Tags = new Regex("<.*?>", RegexOptions.Compiled);

        private static Color PastelAccent() => Color.HSVToRGB(Mathf.Repeat(Time.unscaledTime / 2f, 1f), 0.3f, 1f);
        private static readonly Color PanelFill = new Color32(20, 20, 22, 214);
        private static readonly Color OuterEdge = new Color32(8, 8, 9, 255);
        private static readonly Color InnerEdge = new Color32(64, 64, 68, 255);
        private static readonly Color TitleText = new Color32(226, 226, 230, 255);
        private static readonly Color LabelText = new Color32(132, 132, 138, 255);
        private static readonly Color ValueText = new Color32(198, 198, 204, 255);

        private static Material uiMaterial;

        private Transform canvasTransform;
        private RectTransform root;
        private RectTransform outerBox;
        private RectTransform innerBox;
        private RectTransform bgBox;
        private RectTransform content;
        private Image[] rainbow;

        private TextMeshProUGUI fpsValue;
        private TextMeshProUGUI pingValue;
        private TextMeshProUGUI speedValue;
        private TextMeshProUGUI playersValue;

        private float baseHeight;
        private float activeTop;
        private float smoothDelta = 0.0111f;
        private float nextModuleScan;
        private float nextTelemetry;
        private string moduleSignature = "";
        private readonly List<GameObject> moduleRows = new List<GameObject>();
        private readonly List<Image> accentBoxes = new List<Image>();
        private readonly List<TextMeshProUGUI> accentLabels = new List<TextMeshProUGUI>();

        private static GameObject instance;

        public static void Enable()
        {
            if (instance == null)
                instance = new GameObject("iiMenu_SkeetHud").AddComponent<SkeetHud>().gameObject;
        }

        public static void Disable()
        {
            if (instance != null)
                Destroy(instance);
            instance = null;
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
                canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(PanelWidth, 720f);
                canvasObject.transform.localScale = Vector3.one * 0.001f;
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 2;
            }

            uiMaterial = new Material(GameObj.FindShader("UI/Default"));
            uiMaterial.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);

            root = NewRect("Root", canvasObject.transform, vr ? new Vector2(-PanelWidth / 2f, 360f) : new Vector2(16f, -16f), new Vector2(PanelWidth, 0f));

            outerBox = Box(root, OuterEdge).rectTransform;
            innerBox = Box(root, InnerEdge).rectTransform;
            bgBox = Box(root, PanelFill).rectTransform;

            content = NewRect("Content", root, new Vector2(PadX, -(RainbowHeight + TopPad)), new Vector2(PanelWidth - PadX * 2f, 0f));

            float contentWidth = PanelWidth - PadX * 2f;
            float y = 0f;

            Label(content, "ii's stupid menu", new Vector2(0f, y), contentWidth, 15f, TitleText, TextAlignmentOptions.TopLeft);
            y -= 19f;
            Divider(content, y, contentWidth);
            y -= 6f;

            fpsValue = TelemetryRow(content, "fps", ref y, contentWidth);
            pingValue = TelemetryRow(content, "ping", ref y, contentWidth);
            speedValue = TelemetryRow(content, "speed", ref y, contentWidth);
            playersValue = TelemetryRow(content, "players", ref y, contentWidth);

            Divider(content, y, contentWidth);
            y -= 6f;

            activeTop = y;
            baseHeight = RainbowHeight + TopPad + (-y);

            rainbow = new Image[RainbowSegments];
            float segWidth = PanelWidth / RainbowSegments;
            for (int i = 0; i < RainbowSegments; i++)
            {
                Image segment = Box(root, Color.white);
                RectTransform rect = segment.rectTransform;
                rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = new Vector2(segWidth * i, 0f);
                rect.sizeDelta = new Vector2(segWidth + 1f, RainbowHeight);
                rainbow[i] = segment;
            }

            Resize(baseHeight + BottomPad);
        }

        private void Update()
        {
            bool vr = XRSettings.isDeviceActive;
            if (vr && References.MainCamera != null)
            {
                Transform cam = References.MainCamera.transform;
                transform.position = cam.TransformPoint(new Vector3(-0.19f, 0.11f, 0.42f));
                transform.rotation = cam.rotation;
                transform.localScale = Vector3.one * 0.0006f;
            }

            smoothDelta = Mathf.Lerp(smoothDelta, Time.unscaledDeltaTime, 0.1f);
            if (Time.unscaledTime >= nextTelemetry)
            {
                nextTelemetry = Time.unscaledTime + 0.1f;
                fpsValue.text = Mathf.RoundToInt(1f / Mathf.Max(0.0001f, smoothDelta)).ToString();

                bool inRoom = iiMenu.Core.Networking.InRoom;
                pingValue.text = inRoom ? iiMenu.Core.Networking.Ping + "ms" : "-";
                playersValue.text = inRoom ? iiMenu.Core.Networking.PlayerCount.ToString() : "-";

                float speed = 0f;
                if (References.Rigidbody != null)
                {
                    Vector3 v = References.Rigidbody.linearVelocity;
                    speed = new Vector2(v.x, v.z).magnitude;
                }
                speedValue.text = speed.ToString("0.0");
            }

            float hue = Time.unscaledTime * 0.15f;
            for (int i = 0; i < rainbow.Length; i++)
                rainbow[i].color = Color.HSVToRGB(Mathf.Repeat(hue + i / (float)rainbow.Length, 1f), 0.3f, 1f);

            Color accent = PastelAccent();
            for (int i = 0; i < accentBoxes.Count; i++)
                if (accentBoxes[i] != null) accentBoxes[i].color = accent;
            for (int i = 0; i < accentLabels.Count; i++)
                if (accentLabels[i] != null) accentLabels[i].FadeColor(accent);

            if (Time.unscaledTime >= nextModuleScan)
            {
                nextModuleScan = Time.unscaledTime + 0.25f;
                RebuildModules();
            }
        }

        private void RebuildModules()
        {
            List<string> names = ActiveModules();
            string signature = string.Join("|", names);
            if (signature == moduleSignature)
                return;
            moduleSignature = signature;

            foreach (GameObject row in moduleRows)
                Destroy(row);
            moduleRows.Clear();
            accentBoxes.Clear();
            accentLabels.Clear();

            float contentWidth = PanelWidth - PadX * 2f;
            float y = activeTop;

            if (names.Count == 0)
            {
                GameObject empty = Label(content, "no modules active", new Vector2(0f, y), contentWidth, 13f, LabelText, TextAlignmentOptions.TopLeft).gameObject;
                moduleRows.Add(empty);
                y -= RowStep;
            }
            else
            {
                Color accent = PastelAccent();
                foreach (string name in names)
                {
                    Image bullet = Box(content, accent);
                    RectTransform brect = bullet.rectTransform;
                    brect.anchoredPosition = new Vector2(0f, y - 5f);
                    brect.sizeDelta = new Vector2(6f, 6f);
                    moduleRows.Add(bullet.gameObject);
                    accentBoxes.Add(bullet);

                    TextMeshProUGUI label = Label(content, name.ToLowerInvariant(), new Vector2(11f, y), contentWidth - 11f, 13f, accent, TextAlignmentOptions.TopLeft);
                    moduleRows.Add(label.gameObject);
                    accentLabels.Add(label);
                    y -= RowStep;
                }
            }

            Resize(baseHeight + (activeTop - y) + BottomPad);
        }

        private void Resize(float height)
        {
            root.sizeDelta = new Vector2(PanelWidth, height);

            outerBox.pivot = outerBox.anchorMin = outerBox.anchorMax = new Vector2(0f, 1f);
            outerBox.anchoredPosition = Vector2.zero;
            outerBox.sizeDelta = new Vector2(PanelWidth, height);

            innerBox.pivot = innerBox.anchorMin = innerBox.anchorMax = new Vector2(0f, 1f);
            innerBox.anchoredPosition = new Vector2(1f, -1f);
            innerBox.sizeDelta = new Vector2(PanelWidth - 2f, height - 2f);

            bgBox.pivot = bgBox.anchorMin = bgBox.anchorMax = new Vector2(0f, 1f);
            bgBox.anchoredPosition = new Vector2(2f, -2f);
            bgBox.sizeDelta = new Vector2(PanelWidth - 4f, height - 4f);
        }

        private static List<string> ActiveModules() =>
            Manager.modules
                .Where(entry => entry.Key != "Anti Cheat Checks")
                .SelectMany(entry => entry.Value)
                .Where(module => module != null && module.enabled && module.isTogglable && module.name != "Skeet HUD")
                .Select(module => Tags.Replace(module.RenderName ?? module.name, ""))
                .Distinct()
                .OrderBy(name => name)
                .ToList();

        private TextMeshProUGUI TelemetryRow(Transform parent, string label, ref float y, float width)
        {
            Label(parent, label, new Vector2(0f, y), width, 13f, LabelText, TextAlignmentOptions.TopLeft);
            TextMeshProUGUI value = Label(parent, "-", new Vector2(0f, y), width, 13f, ValueText, TextAlignmentOptions.TopRight);
            y -= RowStep;
            return value;
        }

        private static void Divider(Transform parent, float y, float width)
        {
            Image line = Box(parent, InnerEdge);
            line.rectTransform.anchoredPosition = new Vector2(0f, y);
            line.rectTransform.sizeDelta = new Vector2(width, 1f);
        }

        private static RectTransform NewRect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image Box(Transform parent, Color color)
        {
            Image image = NewRect("Box", parent, Vector2.zero, new Vector2(10f, 10f)).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            if (uiMaterial != null)
                image.material = uiMaterial;
            return image;
        }

        private static TextMeshProUGUI Label(Transform parent, string text, Vector2 position, float width, float fontSize, Color color, TextAlignmentOptions alignment)
        {
            TextMeshProUGUI label = NewRect("Label", parent, position, new Vector2(width, RowStep)).gameObject.AddComponent<TextMeshProUGUI>();
            label.SafeSetFont(iiMenu.Frontend.Resources.Fonts.activeFont);
            label.SafeSetFontStyle(iiMenu.Frontend.Resources.Fonts.activeFontStyle);
            label.text = text;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;

            Material outline = label.fontMaterial;
            iiMenu.Modules.Classes.OwnedAssets.Track(label.gameObject, label.fontMaterial);
            outline.EnableKeyword(TMPro.ShaderUtilities.Keyword_Outline);
            outline.SetFloat(TMPro.ShaderUtilities.ID_OutlineWidth, 0.1f);
            outline.SetColor(TMPro.ShaderUtilities.ID_OutlineColor, Color.black);
            outline.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);

            return label;
        }
    }
}
