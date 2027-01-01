/*
 * ii's Stupid Menu  Libraries/Networking/MenuNetworking.cs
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
using iiMenu.Modules;
using iiMenu.Frontend.Colors;
using Photon.Pun;
using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Libraries.Networking
{
    /// <summary>
    /// Shares a compact copy of the local menu through the player's custom properties (iisStupidMenu) and draws the
    /// menus of other users on their hands. Everything read from other players is untrusted: it is length-capped,
    /// stripped of rich text and clamped before it is used.
    /// </summary>
    [AddOnStart]
    public class MenuNetworking : MonoBehaviour
    {
        public const string PropertyKey = "iisStupidMenu";

        // Set by the Menu Networking mod. Off by default: nothing is sent or read until it is on.
        public static bool Enabled;

        private const int MaxButtons = 16;
        private const int MaxQuickActions = 8;
        private const int MaxNameLength = 32;
        private const int MaxButtonLength = 24;
        private const float SendInterval = 1f;

        // Filled by Menu.CreateMenu with the buttons of the page that is being drawn.
        private static string[] pageNames = Array.Empty<string>();
        private static int pageEnabled;
        private static int pageLabels;

        public static void CapturePage(Module[] buttons)
        {
            if (buttons == null)
            {
                pageNames = Array.Empty<string>();
                pageEnabled = pageLabels = 0;
                return;
            }

            int count = Mathf.Min(buttons.Length, MaxButtons);
            pageNames = new string[count];
            pageEnabled = pageLabels = 0;

            for (int i = 0; i < count; i++)
            {
                Module button = buttons[i];
                pageNames[i] = button == null ? "" : Clean(button.RenderName, MaxButtonLength);

                if (button == null) continue;
                if (button.label) pageLabels |= 1 << i;
                else if (button.enabled) pageEnabled |= 1 << i;
            }
        }

        // No rich text, no line breaks, capped. Used on everything that is sent and everything that is received.
        private static string Clean(string input, int length)
        {
            if (string.IsNullOrEmpty(input)) return "";

            input = Strings.NoRichtextTags(input).Replace("\n", " ").Replace("\r", " ");
            return input.Length > length ? input.Substring(0, length) : input;
        }

        #region Sending

        private string lastSignature;
        private float nextSend;
        private float nextCheck;
        private bool wasSharing;

        private static string HexColor(Frontend.Colors.ExtGradient gradient) =>
            ColorUtility.ToHtmlStringRGBA(gradient.GetColor(0));

        private static string BuildPreferences()
        {
            int flags = 0;
            void Flag(int bit, bool value) { if (value) flags |= 1 << bit; }

            Flag(0, Frontend.VR.UsesRightHand());
            Flag(1, flipMenu);
            Flag(2, thinMenu);
            Flag(3, stretchMenuSize);
            Flag(4, lockButtonSize);
            Flag(5, checkMode);
            Flag(6, hideTitle);
            Flag(7, noPageNumber);
            Flag(8, disableFpsCounter);
            Flag(9, scaleWithPlayer);
            Flag(10, wristMenu);
            Flag(11, oneHand || joystickMenu || barkMenu);
            Flag(12, dynamicGradients);
            Flag(13, outlineMenu);
            Flag(14, roundMenu);
            Flag(15, animatedTitle);
            Flag(16, disableDisconnectButton);
            Flag(17, disablePageButtons || pageScrolling);
            Flag(18, swapButtonColors);
            Flag(19, scrollingGradients);
            Flag(20, horizontalGradients);
            Flag(21, loopGradients);
            Flag(22, slowFadeColors);
            Flag(23, outlineText);
            Flag(24, redactText);
            Flag(25, disableWatermark);
            Flag(26, rockWatermark);
            Flag(27, backgroundColor.transparent);
            Flag(28, Frontend.Keyboard.disableSearchButton);
            Flag(29, disableReturnButton);
            Flag(30, homeButton);
            Flag(31, enableDebugButton);

            return string.Join(";",
                flags.ToString(CultureInfo.InvariantCulture),
                _pageSize.ToString(CultureInfo.InvariantCulture),
                buttonOffset.ToString(CultureInfo.InvariantCulture),
                menuScale.ToString("0.##", CultureInfo.InvariantCulture),
                HexColor(menuBackgroundColor),
                HexColor(buttonColors[0]),
                HexColor(buttonColors[1]),
                HexColor(textColors[0]),
                HexColor(textColors[1]),
                HexColor(textColors[2]),
                pageButtonType.ToString(CultureInfo.InvariantCulture),
                roundingAmount.ToString("0.##", CultureInfo.InvariantCulture),
                menuOutlineAmount.ToString("0.##", CultureInfo.InvariantCulture),
                EncodeGradient(outlineMenuGradient),
                EncodeGradient(menuBackgroundColor),
                EncodeGradient(buttonColors[0]),
                EncodeGradient(buttonColors[1]),
                EncodeGradient(textColors[0]),
                EncodeGradient(textColors[1]),
                EncodeGradient(textColors[2]),
                menuThickness.ToString("0.##", CultureInfo.InvariantCulture),
                textOutlineAmount.ToString("0.##", CultureInfo.InvariantCulture),
                menuShape.ToString(CultureInfo.InvariantCulture),
                (transparentMenu ? menuAlpha : 1f).ToString("0.##", CultureInfo.InvariantCulture),
                Frontend.Keyboard.characterDistance.ToString(CultureInfo.InvariantCulture),
                ColorUtility.ToHtmlStringRGBA(outlineColor),
                fontCycle.ToString(CultureInfo.InvariantCulture),
                iiMenu.Modules.Categories.Settings.fontStyleType.ToString(CultureInfo.InvariantCulture),
                innerOutline || themeType == 32 ? "1" : "0");
        }

        // "n", "r" (rainbow) or "p" (pastel rainbow), then the colors of the gradient.
        private static string EncodeGradient(ExtGradient gradient)
        {
            if (gradient == null) return "";

            char mode = dynamicGradients ? 'n' : gradient.rainbow ? 'r' : gradient.pastelRainbow ? 'p' : 'n';
            List<string> colors = new List<string>();

            if (!dynamicGradients && mode == 'n' && (gradient.epileptic || gradient.copyRigColor || gradient.customColor != null))
            {
                string flat = HexColor(gradient);
                colors.Add(flat);
                colors.Add(flat);
            }
            else
                for (int i = 0; i < gradient.colors.Length && i < 8; i++)
                {
                    Color color = gradient.colors[i].color;
                    if (gradient.transparent) color.a = 0f;
                    colors.Add(ColorUtility.ToHtmlStringRGBA(color));
                }

            return mode + ":" + string.Join("|", colors);
        }

        private static void SetShared(Hashtable value)
        {
            try
            {
                PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { PropertyKey, value } });
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        private void SendState()
        {
            // Spoofing to a vanilla player hides the menu, so the menu must not announce itself either.
            bool sharing = Enabled && PhotonNetwork.InRoom && !Patches.Netcode.PropertyOverrides.enabled;

            if (!sharing)
            {
                if (wasSharing && PhotonNetwork.InRoom)
                    SetShared(null);

                wasSharing = false;
                lastSignature = null;
                return;
            }

            if (Time.time < nextCheck) return;
            nextCheck = Time.time + 0.25f;

            bool open = menu != null && menuLayout != null;
            Hashtable state = new Hashtable { { "version", PluginInfo.Version }, { "open", open } };
            string signature = PluginInfo.Version + open;

            if (open)
            {
                string preferences = BuildPreferences();
                string category = Clean(Modules.Manager.CurrentCategoryName, MaxNameLength);
                int page = pageScrolling ? pageOffset : pageNumber;
                string buttons = string.Join("\n", pageNames);
                string name = doCustomName ? Clean(customMenuName, MaxNameLength) : "";

                state["page"] = page;
                state["pages"] = Modules.Manager.LastPage + 1;
                state["cat"] = category;
                state["btn"] = buttons;
                state["on"] = pageEnabled;
                state["lb"] = pageLabels;
                state["prefs"] = preferences;
                state["hl"] = leftHomeButton ? 1 : 0;
                state["name"] = name;

                // Up to eight quick actions: their names, and which of them are on
                List<string> quickNames = new List<string>();
                int quickEnabled = 0;
                foreach (string action in quickActions)
                {
                    if (quickNames.Count >= MaxQuickActions) break;

                    Module quick = Modules.Manager.GetIndex(action);
                    if (quick == null) continue;

                    if (quick.enabled) quickEnabled |= 1 << quickNames.Count;
                    quickNames.Add(Clean(quick.RenderName, MaxButtonLength));
                }

                string quickList = string.Join("\n", quickNames);
                state["qa"] = quickList;
                state["qon"] = quickEnabled;

                signature += $"|{page}|{category}|{buttons}|{pageEnabled}|{pageLabels}|{preferences}|{name}|{quickList}|{quickEnabled}|{leftHomeButton}";
            }

            // A fresh join always sends, and so does the first state after the mod is turned back on.
            if (wasSharing && signature == lastSignature) return;
            if (Time.time < nextSend) return;

            nextSend = Time.time + SendInterval;
            lastSignature = signature;
            wasSharing = true;

            SetShared(state);
        }

        #endregion

        #region Receiving

        private class RemoteMenu
        {
            public GameObject root;
            public Transform layout;
            public TextMeshPro title;
            public TextMeshPro fps;
            public Hashtable source;
            public readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();
            public readonly List<KeyValuePair<Renderer, ExtGradient>> animatedCubes = new List<KeyValuePair<Renderer, ExtGradient>>();
            public readonly List<KeyValuePair<TextMeshPro, ExtGradient>> animatedTexts = new List<KeyValuePair<TextMeshPro, ExtGradient>>();
            public readonly List<Material> scrollingMaterials = new List<Material>();
            public readonly List<Texture2D> textures = new List<Texture2D>();
            public float rounding = 1f;
            public float alpha = 1f;
            public TMP_FontAsset font;
            public FontStyles fontStyle;
            public Transform watermark;
            public readonly List<Mesh> meshes = new List<Mesh>();
            public float textOutlineAmount = 1f;
            public float spacing = -8f;
            public Color textOutlineColor = Color.black;
            public float outlineAmount = 1f;
            public int animatedTitleLength = -1;
            public VRRig rig;
            public float builtAt;

            public string template;
            public string category;
            public int page;
            public int pages;
            public int flags;
            public float scale;
            public bool Has(int bit) => (flags & (1 << bit)) != 0;

            public void Destroy()
            {
                if (root != null) UnityEngine.Object.Destroy(root);
                foreach (Material material in materials.Values)
                    if (material != null) UnityEngine.Object.Destroy(material);

                foreach (Texture2D texture in textures)
                    if (texture != null) UnityEngine.Object.Destroy(texture);

                foreach (Mesh mesh in meshes)
                    if (mesh != null) UnityEngine.Object.Destroy(mesh);

                meshes.Clear();
                textures.Clear();
                scrollingMaterials.Clear();

                materials.Clear();
            }
        }

        private static readonly Dictionary<VRRig, RemoteMenu> remoteMenus = new Dictionary<VRRig, RemoteMenu>();
        private static readonly List<VRRig> staleRigs = new List<VRRig>();
        private static readonly HashSet<VRRig> seenRigs = new HashSet<VRRig>();
        private float nextScan;

        private static readonly HashSet<VRRig> menuUsers = new HashSet<VRRig>();
        private static readonly Dictionary<VRRig, GameObject> icons = new Dictionary<VRRig, GameObject>();
        private static readonly Dictionary<VRRig, Color> iconTints = new Dictionary<VRRig, Color>();
        private static Material iconMaterial;
        private static MaterialPropertyBlock iconBlock;
        public static bool IndicatorsEnabled = true;

        private static void UpdateIcons()
        {
            staleRigs.Clear();
            foreach (KeyValuePair<VRRig, GameObject> pair in icons)
                if (!IndicatorsEnabled || pair.Key == null || pair.Value == null || !menuUsers.Contains(pair.Key))
                    staleRigs.Add(pair.Key);

            foreach (VRRig rig in staleRigs)
            {
                if (icons[rig] != null) UnityEngine.Object.Destroy(icons[rig]);
                icons.Remove(rig);
                iconTints.Remove(rig);
            }

            if (!IndicatorsEnabled) return;

            foreach (VRRig rig in menuUsers)
            {
                if (rig == null) continue;

                if (!icons.TryGetValue(rig, out GameObject icon))
                {
                    icon = Modules.Classes.GlobalScale.Register(GameObject.CreatePrimitive(PrimitiveType.Cube));
                    UnityEngine.Object.Destroy(icon.GetComponent<Collider>());

                    if (iconMaterial == null)
                    {
                        iconMaterial = new Material(GameObj.FindShader("Universal Render Pipeline/Unlit"))
                        {
                            mainTexture = Libraries.Core.Assets.LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.icon.png")
                        };

                        iconMaterial.SetFloat("_Surface", 1);
                        iconMaterial.SetFloat("_Blend", 0);
                        iconMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                        iconMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                        iconMaterial.SetFloat("_ZWrite", 0);
                        iconMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        iconMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    }

                    icon.GetComponent<Renderer>().sharedMaterial = iconMaterial;
                    icons.Add(rig, icon);
                }

                icon.transform.localScale = new Vector3(0.4f, 0.4f, 0.01f) * (rig.scaleFactor * Modules.Categories.Visual.indicatorScale);
                icon.transform.position = Modules.Categories.Visual.GetIndicatorPosition(rig);
                icon.transform.LookAt(References.HeadCollider.transform.position);
                // Same rock as the PC watermark: 10 degrees at Time.time * 2
                icon.transform.Rotate(0f, 0f, Mathf.Sin(Time.time * 2f) * 10f, Space.Self);

                // The material is shared, so the player color goes on per renderer
                iconBlock ??= new MaterialPropertyBlock();
                Color tint = rig.playerColor;
                tint.a = 1f;
                if (iconTints.TryGetValue(rig, out Color shown) && shown.Equals(tint)) continue;

                iconTints[rig] = tint;
                Renderer iconRenderer = icon.GetComponent<Renderer>();
                iconRenderer.GetPropertyBlock(iconBlock);
                iconBlock.SetColor("_BaseColor", tint);
                iconBlock.SetColor("_Color", tint);
                iconRenderer.SetPropertyBlock(iconBlock);
            }
        }

        private void ScanPlayers()
        {
            if (!Enabled || !PhotonNetwork.InRoom)
            {
                menuUsers.Clear();
                ClearRemoteMenus();
                return;
            }

            seenRigs.Clear();
            menuUsers.Clear();

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig == null || rig.isLocal) continue;

                Photon.Realtime.Player player = rig.GetPhotonPlayer();
                if (player?.CustomProperties == null ||
                    !player.CustomProperties.TryGetValue(PropertyKey, out object value) ||
                    !(value is Hashtable table))
                    continue;

                menuUsers.Add(rig);

                if (!(table.TryGetValue("open", out object open) && open is bool isOpen && isOpen))
                    continue;

                seenRigs.Add(rig);

                if (remoteMenus.TryGetValue(rig, out RemoteMenu existing) && ReferenceEquals(existing.source, table))
                    continue;

                // A legitimate menu sends at most once a second. Faster than that is someone making this client rebuild a whole menu over and over.
                if (existing != null && Time.time < existing.builtAt + SendInterval)
                    continue;

                if (existing != null)
                    existing.Destroy();

                try
                {
                    RemoteMenu built = Build(table);
                    built.rig = rig;
                    built.builtAt = Time.time;
                    remoteMenus[rig] = built;
                }
                catch (Exception swallowed)
                {
                    remoteMenus.Remove(rig);
                    Logs.Debug(swallowed);
                }
            }

            staleRigs.Clear();
            foreach (VRRig rig in remoteMenus.Keys)
                if (rig == null || !seenRigs.Contains(rig))
                    staleRigs.Add(rig);

            foreach (VRRig rig in staleRigs)
            {
                remoteMenus[rig].Destroy();
                remoteMenus.Remove(rig);
            }
        }

        private static void ClearRemoteMenus()
        {
            if (remoteMenus.Count == 0) return;

            foreach (RemoteMenu remote in remoteMenus.Values)
                remote.Destroy();

            remoteMenus.Clear();
        }

        private static string ReadString(Hashtable table, string key, int length) =>
            table.TryGetValue(key, out object value) && value is string text ? Clean(text, length) : "";

        // The button list is joined with line breaks, which Clean would turn into spaces and leave one giant "button".
        // Split first, then clean each name on its own.
        private static string[] ReadLines(Hashtable table, string key, int totalLength)
        {
            if (!(table.TryGetValue(key, out object value) && value is string text))
                return Array.Empty<string>();

            if (text.Length > totalLength)
                text = text.Substring(0, totalLength);

            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
                lines[i] = Clean(lines[i], MaxButtonLength);

            return lines;
        }

        private static int ReadInt(Hashtable table, string key, int min, int max, int fallback) =>
            table.TryGetValue(key, out object value) && value is int number ? Mathf.Clamp(number, min, max) : fallback;

        private static Color ParseColor(string[] fields, int index, Color fallback) =>
            index < fields.Length && ColorUtility.TryParseHtmlString("#" + fields[index], out Color color) ? color : fallback;

        private static ExtGradient ParseGradient(string[] fields, int index)
        {
            if (index >= fields.Length) return null;

            string field = fields[index];
            if (field.Length < 3 || field[1] != ':') return null;

            List<GradientColorKey> keys = new List<GradientColorKey>();
            string[] hexes = field.Substring(2).Split('|');
            for (int i = 0; i < hexes.Length && i < 8; i++)
                if (ColorUtility.TryParseHtmlString("#" + hexes[i], out Color color))
                    keys.Add(new GradientColorKey(color, 0f));

            if (keys.Count == 0) return null;
            if (keys.Count == 1) keys.Add(keys[0]);

            for (int i = 0; i < keys.Count; i++)
                keys[i] = new GradientColorKey(keys[i].color, (float)i / (keys.Count - 1));

            return new ExtGradient
            {
                rainbow = field[0] == 'r',
                pastelRainbow = field[0] == 'p',
                colors = keys.ToArray()
            };
        }

        // What Dynamic Gradients draws: the gradient as a texture across the object, optionally scrolling
        private static Material GetGradientMaterial(RemoteMenu remote, ExtGradient gradient)
        {
            GradientColorKey[] points = gradient.colors;
            if (!remote.Has(21) && points.Length > 2)
            {
                points = points[..^1];
                float span = points[^1].time;
                if (span > 0f)
                    for (int i = 0; i < points.Length; i++)
                        points[i] = new GradientColorKey(points[i].color, points[i].time / span);
            }

            bool transparent = false;
            foreach (GradientColorKey point in points)
                transparent |= point.color.a < 0.99f;

            int key = 17;
            foreach (GradientColorKey point in points)
                key = key * 31 + ((Color32)point.color).GetHashCode();

            key = key * 31 + (remote.Has(20) ? 1 : 0);
            if (remote.materials.TryGetValue(key, out Material cached))
                return cached;

            Gradient evaluation = new Gradient();
            evaluation.colorKeys = points;

            const int size = 64;
            Texture2D texture = new Texture2D(size, size);
            Color[] pixels = new Color[size * size];
            for (int a = 0; a < size; a++)
            {
                Color line = evaluation.Evaluate(a / (float)size);
                for (int b = 0; b < size; b++)
                    pixels[remote.Has(20) ? a * size + b : b * size + a] = line;
            }

            texture.SetPixels(pixels);
            texture.Apply();
            remote.textures.Add(texture);

            transparent |= remote.alpha < 0.99f;
            Material material = new Material(GetMaterial(remote, new Color(1f, 1f, 1f, transparent ? Mathf.Min(0.5f, remote.alpha) : 1f))) { color = new Color(1f, 1f, 1f, remote.alpha), mainTexture = texture };
            remote.materials[key] = material;

            if (remote.Has(19))
                remote.scrollingMaterials.Add(material);

            return material;
        }

        private static Color Sample(ExtGradient gradient, Color fallback) =>
            gradient == null ? fallback : gradient.GetCurrentColor();

        private static Material GetMaterial(RemoteMenu remote, Color color)
        {
            int key = ((Color32)color).r | ((Color32)color).g << 8 | ((Color32)color).b << 16 | ((Color32)color).a << 24;
            if (remote.materials.TryGetValue(key, out Material cached))
                return cached;

            Material material = new Material(GameObj.FindShader("Universal Render Pipeline/Unlit")) { color = color };

            if (color.a < 0.99f)
            {
                material.SetFloat("_Surface", 1);
                material.SetFloat("_Blend", 0);
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }

            remote.materials[key] = material;
            return material;
        }

        // With Outline Menu a slightly bigger cube sits behind, and with Round Menu both use the rounded mesh. Same as the real menu.
        private static GameObject AddCube(RemoteMenu remote, Vector3 position, Vector3 scale, Color color, ExtGradient gradient = null, Color? outlineColor = null, ExtGradient outlineGradient = null, Mesh shape = null)
        {
            if (remote.Has(13))
                CreateCube(remote, position, scale + new Vector3(-0.01f, 0.01f, 0.0075f) * remote.outlineAmount, 0.024f, outlineColor ?? color, outlineGradient, shape);

            return CreateCube(remote, position, scale, 0.02f, color, gradient, shape);
        }

        private static GameObject CreateCube(RemoteMenu remote, Vector3 position, Vector3 scale, float bevel, Color color, ExtGradient gradient, Mesh shape = null)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.Destroy(cube.GetComponent<BoxCollider>());

            cube.transform.SetParent(remote.layout, false);
            cube.transform.localPosition = position;

            if (remote.Has(14))
            {
                bevel *= remote.rounding;
                cube.transform.localScale = Vector3.one;
                cube.GetComponent<MeshFilter>().sharedMesh = Frontend.Core.GetRoundedMenuMesh(scale.x / 2f, scale.y / 2f, scale.z / 2f, bevel * 1.275f, bevel);
            }
            else
            {
                cube.transform.localScale = scale;
                if (shape != null)
                    cube.GetComponent<MeshFilter>().sharedMesh = shape;
            }

            Style(remote, cube.GetComponent<Renderer>(), color, gradient);
            return cube;
        }

        private static void Style(RemoteMenu remote, Renderer renderer, Color color, ExtGradient gradient)
        {
            bool moving = gradient != null && !gradient.IsFlat();

            if (moving && remote.Has(12))
                renderer.sharedMaterial = GetGradientMaterial(remote, gradient);
            else
            {
                Color flat = Sample(gradient, color);
                flat.a = Mathf.Min(flat.a, remote.alpha);
                renderer.sharedMaterial = GetMaterial(remote, flat);
                if (moving)
                    remote.animatedCubes.Add(new KeyValuePair<Renderer, ExtGradient>(renderer, gradient));
            }
        }

        // The extra lines inside the background that Inner Outline draws: one rounded ring with Round Menu, otherwise four strips
        private static void AddInnerOutline(RemoteMenu remote, GameObject background, Vector3 backgroundScale, Color color, ExtGradient gradient)
        {
            GameObject Piece(Transform parent, Vector3 position, Vector3 scale)
            {
                GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(piece.GetComponent<BoxCollider>());
                piece.transform.SetParent(parent, false);
                piece.transform.localPosition = position;
                piece.transform.localScale = scale;
                Style(remote, piece.GetComponent<Renderer>(), color, gradient);
                return piece;
            }

            float amount = remote.outlineAmount;

            if (remote.Has(14))
            {
                GameObject ring = Piece(remote.layout, background.transform.localPosition, Vector3.one);
                Mesh mesh = Frontend.Menu.BuildRingMesh(backgroundScale.x * 0.5125f, backgroundScale.y * 0.4873f, backgroundScale.z / 2f - 0.01f, 0.0065f * backgroundScale.y * amount, 0.005f * amount);
                remote.meshes.Add(mesh);
                ring.GetComponent<MeshFilter>().sharedMesh = mesh;
                return;
            }

            Piece(background.transform, new Vector3(0f, -(0.4873125f - 0.00325f * amount), 0f), new Vector3(1.025f, 0.0065f * amount, 0.98f));
            Piece(background.transform, new Vector3(0f, 0.4873125f - 0.00325f * amount, 0f), new Vector3(1.025f, 0.0065f * amount, 0.98f));
            Piece(background.transform, new Vector3(0f, 0f, -0.4875f), new Vector3(1.025f, 0.968125f, 0.005f));
            Piece(background.transform, new Vector3(0f, 0f, 0.4875f), new Vector3(1.025f, 0.968125f, 0.005f));
        }

        private static Texture2D watermarkTexture;
        private static readonly Dictionary<string, Texture2D> iconTextures = new Dictionary<string, Texture2D>();

        private static void AddIcon(RemoteMenu remote, Transform canvas, string icon, Vector3 position, Color color, ExtGradient gradient)
        {
            if (!iconTextures.TryGetValue(icon, out Texture2D texture) || texture == null)
                iconTextures[icon] = texture = iiMenu.Libraries.Core.Assets.LoadIconTexture(icon);

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.Destroy(quad.GetComponent<MeshCollider>());
            quad.transform.SetParent(canvas, false);
            quad.transform.localPosition = position;
            quad.transform.localScale = new Vector3(0.03f, 0.03f, 1f);
            quad.transform.localRotation = Quaternion.Euler(180f, 90f, 90f);

            Renderer renderer = quad.GetComponent<Renderer>();
            Material material = new Material(GetMaterial(remote, new Color(1f, 1f, 1f, 0.5f))) { color = color, mainTexture = texture };
            remote.materials[remote.materials.Count + 1000004 + remote.animatedCubes.Count] = material;
            renderer.sharedMaterial = material;

            if (gradient != null && !gradient.IsFlat())
                remote.animatedCubes.Add(new KeyValuePair<Renderer, ExtGradient>(renderer, gradient));
        }

        private static TextMeshPro AddText(Transform canvas, string text, Vector3 position, Vector2 size, Color color, RemoteMenu remote = null, ExtGradient gradient = null)
        {
            TextMeshPro label = new GameObject("Text").AddComponent<TextMeshPro>();
            label.transform.SetParent(canvas, false);

            label.font = remote != null && remote.font != null ? remote.font : activeFont;
            label.fontStyle = remote != null ? remote.fontStyle : activeFontStyle;
            label.richText = false;
            label.text = text;
            label.color = color;
            label.fontSize = 1;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 0;

            if (remote != null)
            {
                label.characterSpacing = remote.spacing;

                Material fontMaterial = label.fontSharedMaterial;
                if (remote.Has(23) && fontMaterial != null && fontMaterial.HasProperty(ShaderUtilities.ID_OutlineWidth) && fontMaterial.HasProperty(ShaderUtilities.ID_OutlineColor))
                {
                    label.outlineWidth = 0.2f * remote.textOutlineAmount;
                    label.outlineColor = remote.textOutlineColor;
                    iiMenu.Modules.Classes.OwnedAssets.Track(label.gameObject, label.fontMaterial);
                }
            }

            RectTransform rect = label.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.localPosition = position;
            rect.localRotation = Quaternion.Euler(180f, 90f, 90f);

            if (gradient != null && remote != null)
            {
                label.color = Sample(gradient, color);
                if (!gradient.IsFlat())
                    remote.animatedTexts.Add(new KeyValuePair<TextMeshPro, ExtGradient>(label, gradient));
            }

            return label;
        }

        // Mirrors Menu.CreateMenu: same layout object, same sizes, same positions, so it matches the real menu.
        private static RemoteMenu Build(Hashtable table)
        {
            string[] prefs = ReadString(table, "prefs", 900).Split(';');
            int flagsValue = prefs.Length > 0 && int.TryParse(prefs[0], out int parsedFlags) ? parsedFlags : 0;
            int pageSize = prefs.Length > 1 && int.TryParse(prefs[1], out int parsedSize) ? Mathf.Clamp(parsedSize, 1, 30) : 8;
            int offsetRows = prefs.Length > 2 && int.TryParse(prefs[2], out int parsedOffset) ? Mathf.Clamp(parsedOffset, 0, 8) : 0;
            float scale = prefs.Length > 3 && float.TryParse(prefs[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedScale) ? Mathf.Clamp(parsedScale, 0.25f, 2f) : 1f;

            Color background = ParseColor(prefs, 4, new Color32(255, 128, 0, 128));
            Color buttonOff = ParseColor(prefs, 5, new Color32(170, 85, 0, 255));
            Color buttonOn = ParseColor(prefs, 6, new Color32(85, 42, 0, 255));
            Color titleText = ParseColor(prefs, 7, new Color32(255, 190, 125, 255));
            Color textOff = ParseColor(prefs, 8, titleText);
            Color textOn = ParseColor(prefs, 9, titleText);

            int pageButtons = prefs.Length > 10 && int.TryParse(prefs[10], out int parsedPageButtons) ? parsedPageButtons : 1;
            float rounding = prefs.Length > 11 && float.TryParse(prefs[11], NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedRounding) ? Mathf.Clamp(parsedRounding, 0f, 5f) : 1f;
            float outlineAmount = prefs.Length > 12 && float.TryParse(prefs[12], NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedOutline) ? Mathf.Clamp(parsedOutline, 0f, 5f) : 1f;

            float Number(int index, float min, float max, float fallback) =>
                prefs.Length > index && float.TryParse(prefs[index], NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedNumber) ? Mathf.Clamp(parsedNumber, min, max) : fallback;

            float thickness = Number(20, 0.1f, 10f, 1f);
            float textOutlineAmount = Number(21, 0f, 5f, 1f);
            int shapeIndex = (int)Number(22, 0f, 20f, 0f);
            float alpha = Number(23, 0f, 1f, 1f);
            float characterDistance = Number(24, -20f, 20f, 0f);

            bool dynamic = true;
            ExtGradient outlineGradient = dynamic ? ParseGradient(prefs, 13) : null;
            ExtGradient backgroundGradient = dynamic ? ParseGradient(prefs, 14) : null;
            ExtGradient buttonOffGradient = dynamic ? ParseGradient(prefs, 15) : null;
            ExtGradient buttonOnGradient = dynamic ? ParseGradient(prefs, 16) : null;
            ExtGradient titleGradient = dynamic ? ParseGradient(prefs, 17) : null;
            ExtGradient textOffGradient = dynamic ? ParseGradient(prefs, 18) : null;
            ExtGradient textOnGradient = dynamic ? ParseGradient(prefs, 19) : null;

            RemoteMenu remote = new RemoteMenu
            {
                source = table,
                flags = flagsValue,
                scale = scale,
                template = ReadString(table, "name", MaxNameLength),
                category = ReadString(table, "cat", MaxNameLength),
                page = ReadInt(table, "page", 0, 999, 0),
                pages = ReadInt(table, "pages", 1, 999, 1),
                rounding = rounding,
                outlineAmount = outlineAmount,
                alpha = alpha,
                textOutlineAmount = textOutlineAmount,
                spacing = -8f + characterDistance - (((flagsValue >> 24) & 1) != 0 ? 3f : 0f),
                textOutlineColor = ParseColor(prefs, 25, Color.black),
                font = Frontend.Resources.Fonts.GetFont((int)Number(26, 0f, 14f, -1f)) ?? activeFont,
                fontStyle = Frontend.Resources.Fonts.GetFontStyle((int)Number(27, 0f, 3f, 0f))
            };

            bool innerOutlineOn = Number(28, 0f, 1f, 0f) > 0.5f;

            bool swapColors = remote.Has(18);

            bool thin = remote.Has(2);
            bool stretch = remote.Has(3);
            float stretchLength = stretch ? (pageSize - 8) * 0.1f : 0f;
            float distance = stretch ? 0.1f : 0.8f / pageSize;
            float buttonSize = remote.Has(4) ? 0.1f : distance;

            remote.root = new GameObject("iiMenu_RemoteMenu");
            remote.layout = new GameObject("Layout").transform;
            remote.layout.SetParent(remote.root.transform, false);
            remote.layout.localRotation = MenuLayoutRotation;
            remote.layout.localScale = new Vector3(0.1f * thickness, 0.3f, 0.3825f);
            remote.layout.localPosition = MenuLayoutRotation * new Vector3(0.055f * (1f - thickness), 0f, 0f);

            Vector3 backgroundScale = thin ? new Vector3(0.1f, 1f, 1f) : new Vector3(0.1f, 1.5f, 1f);
            backgroundScale.z += stretchLength;
            GameObject backgroundObject = AddCube(remote, new Vector3(0.5f, 0f, -stretchLength / 2f), backgroundScale, background, backgroundGradient, buttonOff, outlineGradient ?? buttonOffGradient,
                shapeIndex > 0 ? Frontend.Menu.GetMenuShapeMesh(shapeIndex) : null);

            if (innerOutlineOn)
                AddInnerOutline(remote, backgroundObject, backgroundScale, buttonOn, buttonOnGradient);

            Transform canvas = new GameObject("Canvas").transform;
            canvas.SetParent(remote.layout, false);
            canvas.localScale = new Vector3(1f / (0.1f * thickness), 1f / 0.3f, 1f / 0.3825f);
            canvas.localPosition = new Vector3(0.605f * (thickness - 1f) / thickness, 0f, 0f);

            if (!remote.Has(6))
                remote.title = AddText(canvas, "", new Vector3(0.06f, 0f, 0.165f), new Vector2(0.28f, 0.05f), titleText, remote, titleGradient);

            if (!remote.Has(8))
                remote.fps = AddText(canvas, "", new Vector3(0.06f, 0f, remote.Has(6) ? 0.175f : 0.135f), new Vector2(0.28f, 0.02f), titleText, remote, titleGradient);

            string[] names = ReadLines(table, "btn", MaxButtons * (MaxButtonLength + 1));
            int enabledMask = ReadInt(table, "on", 0, int.MaxValue, 0);
            int labelMask = ReadInt(table, "lb", 0, int.MaxValue, 0);

            for (int i = 0; i < names.Length && i < MaxButtons; i++)
            {
                if (names[i].Length == 0) continue;

                float offset = (i + offsetRows) * distance;
                bool isLabel = (labelMask & (1 << i)) != 0;
                bool isEnabled = (enabledMask & (1 << i)) != 0;

                if (!isLabel)
                    AddCube(remote,
                        new Vector3(0.56f, 0f, 0.28f - offset),
                        thin ? new Vector3(0.09f, 0.9f, buttonSize * 0.8f) : new Vector3(0.09f, 1.3f, buttonSize * 0.8f),
                        isEnabled ? buttonOn : buttonOff,
                        isEnabled ? buttonOnGradient : buttonOffGradient,
                        isEnabled ? buttonOff : buttonOn,
                        outlineGradient ?? (isEnabled ? buttonOffGradient : buttonOnGradient));

                AddText(canvas, names[i],
                    new Vector3(0.064f, 0f, 0.111f - offset / 2.6f),
                    new Vector2(0.2f, 0.03f * (buttonSize / 0.1f)),
                    isEnabled ? textOn : textOff, remote, isEnabled ? textOnGradient : textOffGradient);
            }

            // Disconnect sits above the first row, and the page buttons follow the layout the user picked.
            Color pageFill = swapColors ? buttonOn : buttonOff;
            Color pageOutline = swapColors ? buttonOff : buttonOn;
            ExtGradient pageFillGradient = swapColors ? buttonOnGradient : buttonOffGradient;
            ExtGradient pageOutlineGradient = outlineGradient ?? (swapColors ? buttonOffGradient : buttonOnGradient);

            void SpecialButton(string label, Vector3 scale, Vector3 position, Vector3 textPosition, Vector2? textSize = null)
            {
                AddCube(remote, position, scale, pageFill, pageFillGradient, pageOutline, pageOutlineGradient);
                string icon = label == "Search" ? "search" : label == "Info" ? "debug" : label == "Return" ? "return" : label == "Home" ? "home" : null;
                if (icon != null)
                {
                    AddIcon(remote, canvas, icon, textPosition, textOff, textOffGradient);
                    return;
                }

                AddText(canvas, label, textPosition, textSize ?? new Vector2(0.2f, 0.03f), textOff, remote, textOffGradient);
            }

            Vector3 rowScale = thin ? new Vector3(0.09f, 0.9f, buttonSize * 0.8f) : new Vector3(0.09f, 1.3f, buttonSize * 0.8f);

            if (!remote.Has(16))
                SpecialButton("Disconnect", rowScale, new Vector3(0.56f, 0f, 0.28f + 0.3f), new Vector3(0.064f, 0f, 0.111f + 0.3f / 2.6f), new Vector2(0.2f, 0.03f * (buttonSize / 0.1f)));

            // Quick actions follow disconnect, one row each
            float quickOffset = remote.Has(16) ? -0.3f : -0.3f - distance;
            string[] quickNames = ReadLines(table, "qa", MaxQuickActions * (MaxButtonLength + 1));
            int quickMask = ReadInt(table, "qon", 0, int.MaxValue, 0);
            for (int i = 0; i < quickNames.Length && i < MaxQuickActions; i++)
            {
                if (quickNames[i].Length == 0) continue;

                bool quickOn = (quickMask & (1 << i)) != 0;
                AddCube(remote, new Vector3(0.56f, 0f, 0.28f - quickOffset), rowScale, quickOn ? buttonOn : buttonOff,
                    quickOn ? buttonOnGradient : buttonOffGradient, quickOn ? buttonOff : buttonOn, outlineGradient ?? (quickOn ? buttonOffGradient : buttonOnGradient));
                AddText(canvas, quickNames[i], new Vector3(0.064f, 0f, 0.111f - quickOffset / 2.6f), new Vector2(0.2f, 0.03f * (buttonSize / 0.1f)),
                    quickOn ? textOn : textOff, remote, quickOn ? textOnGradient : textOffGradient);
                quickOffset -= distance;
            }

            Vector3 cornerScale = new Vector3(0.09f, 0.102f, 0.08f);
            float cornerZ = -0.58f - stretchLength;
            int leftCorner = 0, rightCorner = 0;

            void CornerButton(string label, bool left)
            {
                float inset = (thin ? 0.45f : 0.7f) - 0.16f * (left ? leftCorner++ : rightCorner++);
                float y = left ? inset : -inset;
                SpecialButton(label, cornerScale, new Vector3(0.56f, y, cornerZ), new Vector3(0.064f, y * 0.2991453f, cornerZ / 2.6f), new Vector2(0.03f, 0.03f));
            }

            bool away = remote.category != "Main" && remote.category.Length > 0;

            if (!remote.Has(28))
                CornerButton("Search", false);

            if (!remote.Has(29) && away)
                CornerButton("Return", false);

            if (remote.Has(30) && away)
                CornerButton("Home", ReadInt(table, "hl", 0, 1, 0) == 1);

            if (remote.Has(31))
                CornerButton("Info", true);

            // The build label and watermark face backwards and stay on the back of the menu as it gets thicker
            if (!remote.Has(27))
            {
                float backShift = 0.0155f * (thickness - 1f);

                TextMeshPro build = AddText(canvas, "Build " + ReadString(table, "version", 16),
                    thin ? new Vector3(0.04f - backShift, 0f, -0.17f - stretchLength / 2.6f) : new Vector3(0.04f - backShift, 0.07f, -0.17f - stretchLength / 2.6f),
                    new Vector2(0.28f, 0.02f), titleText, remote, titleGradient);
                build.alignment = TextAlignmentOptions.Right;
                build.rectTransform.localRotation = Quaternion.Euler(0f, 90f, 90f);

                if (!remote.Has(25))
                {
                    watermarkTexture ??= iiMenu.Libraries.Core.Assets.LoadTextureFromResource($"{PluginInfo.ClientResourcePath}.icon.png");

                    GameObject watermark = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    UnityEngine.Object.Destroy(watermark.GetComponent<MeshCollider>());
                    watermark.transform.SetParent(canvas, false);
                    watermark.transform.localPosition = new Vector3(0.04f - backShift, 0f, 0f);
                    watermark.transform.localScale = new Vector3(0.15f, 0.15f, 1f);
                    watermark.transform.localRotation = Quaternion.Euler(0f, 90f, 90f);

                    Renderer watermarkRenderer = watermark.GetComponent<Renderer>();
                    Material watermarkMaterial = new Material(GetMaterial(remote, new Color(1f, 1f, 1f, 0.5f))) { color = Color.white, mainTexture = watermarkTexture };
                    remote.materials[remote.materials.Count + 1000003] = watermarkMaterial;
                    watermarkRenderer.sharedMaterial = watermarkMaterial;

                    if (titleGradient != null && !titleGradient.IsFlat())
                        remote.animatedCubes.Add(new KeyValuePair<Renderer, ExtGradient>(watermarkRenderer, titleGradient));
                    else
                        watermarkMaterial.color = titleText;

                    if (remote.Has(26))
                        remote.watermark = watermark.transform;
                }
            }

            if (!remote.Has(17))
            {
                bool hideTitle = remote.Has(6);
                switch (pageButtons)
                {
                    case 1:
                        SpecialButton("<", new Vector3(0.09f, 0.2f, 0.9f + stretchLength), new Vector3(0.56f, thin ? 0.65f : 0.9f, -stretchLength / 2f), new Vector3(0.064f, thin ? 0.195f : 0.267f, -stretchLength / 2f / 2.6f));
                        SpecialButton(">", new Vector3(0.09f, 0.2f, 0.9f + stretchLength), new Vector3(0.56f, thin ? -0.65f : -0.9f, -stretchLength / 2f), new Vector3(0.064f, thin ? -0.195f : -0.267f, -stretchLength / 2f / 2.6f));
                        break;

                    case 2:
                        SpecialButton("<", rowScale, new Vector3(0.56f, 0f, 0.28f - distance * (offsetRows - 2)), new Vector3(0.064f, 0f, 0.109f - distance * (offsetRows - 2) / 2.55f));
                        SpecialButton(">", rowScale, new Vector3(0.56f, 0f, 0.28f - distance * (offsetRows - 1)), new Vector3(0.064f, 0f, 0.109f - distance * (offsetRows - 1) / 2.55f));
                        break;

                    case 5:
                        SpecialButton("<", new Vector3(0.09f, hideTitle ? 0.1f : 0.3f, 0.05f), new Vector3(0.56f, (thin ? 0.299f : 0.499f) + (hideTitle ? 0.1f : 0f), 0.355f + (hideTitle ? 0.1f : 0f)), new Vector3(0.064f, (thin ? 0.09f : 0.15f) + (hideTitle ? 0.035f : 0f), 0.135f + (hideTitle ? 0.0375f : 0f)));
                        SpecialButton(">", new Vector3(0.09f, hideTitle ? 0.1f : 0.3f, 0.05f), new Vector3(0.56f, (thin ? -0.299f : -0.499f) - (hideTitle ? 0.1f : 0f), 0.355f + (hideTitle ? 0.1f : 0f)), new Vector3(0.064f, (thin ? -0.09f : -0.15f) - (hideTitle ? 0.035f : 0f), 0.135f + (hideTitle ? 0.0375f : 0f)));
                        break;

                    case 6:
                        {
                            Vector3 previousPosition = new Vector3(0.56f, thin ? 0.450f : 0.7f, -0.58f - stretchLength);
                            Vector3 previousText = new Vector3(0.064f, thin ? 0.35f / 2.6f : 0.54444444444f / 2.6f, (-0.58f - stretchLength) / 2.7f);
                            SpecialButton("<", new Vector3(0.09f, 0.102f, 0.08f), previousPosition, previousText, new Vector2(0.03f, 0.03f));
                            SpecialButton(">", new Vector3(0.09f, 0.102f, 0.08f), previousPosition - new Vector3(0f, 0.16f, 0f), previousText - new Vector3(0f, 0.0475f, 0f), new Vector2(0.03f, 0.03f));
                            break;
                        }
                }
            }

            RefreshLabels(remote, null);
            return remote;
        }

        private static string FormatName(RemoteMenu remote, VRRig rig)
        {
            if (remote.template.Length == 0)
                return "ii's Stupid Menu²";

            string name = remote.template;
            name = name.Replace("{page}", (remote.page + 1).ToString());
            name = name.Replace("{pages}", remote.pages.ToString());
            name = name.Replace("{category}", remote.category);
            name = name.Replace("{version}", ReadString(remote.source, "version", 16));
            name = name.Replace("{fps}", rig == null ? "0" : rig.GetFPS().ToString());
            name = name.Replace("{name}", rig == null ? "" : Clean(rig.GetName(), 12));
            return name;
        }

        private static void RefreshLabels(RemoteMenu remote, VRRig rig)
        {
            if (remote.title != null && !remote.Has(15))
                remote.title.text = FormatName(remote, rig) + (remote.Has(7) ? "" : $" {remote.page + 1}");

            if (remote.fps != null)
                remote.fps.text = rig == null ? "FPS: 0" : $"FPS: {rig.GetFPS()}";
        }

        private static void Position(VRRig rig, RemoteMenu remote)
        {
            Transform root = remote.root.transform;
            Transform head = rig.head.rigTarget;

            if (remote.Has(10)) // wrist menu: floats above the hand, facing the head
            {
                VRMap hand = remote.Has(0) ? rig.rightHand : rig.leftHand;
                root.position = hand.rigTarget.position + new Vector3(0f, 0.3f, 0f);
                root.LookAt(head.position);
                root.rotation = Quaternion.Euler(root.rotation.eulerAngles + new Vector3(-90f, 0f, -90f));
            }
            else if (remote.Has(11)) // one hand / joystick / bark: floats in front of the face
            {
                root.position = head.TransformPoint(new Vector3(0f, -0.1f, 0.5f));
                root.LookAt(head.position);
                root.rotation = Quaternion.Euler(root.rotation.eulerAngles + new Vector3(-90f, 0f, -90f));
            }
            else
            {
                VRMap hand = remote.Has(0) ? rig.rightHand : rig.leftHand;
                // rigTarget carries the avatar's hand offset; undo it to get the controller's rotation the real menu uses.
                Quaternion handRotation = hand.rigTarget.rotation * Quaternion.Inverse(Quaternion.Euler(hand.trackingRotationOffset));

                root.position = hand.rigTarget.position;
                root.rotation = remote.Has(0)
                    ? Quaternion.Euler(handRotation.eulerAngles + new Vector3(0f, 0f, 180f))
                    : handRotation;

                if (remote.Has(1))
                    root.rotation = Quaternion.Euler(root.rotation.eulerAngles + new Vector3(0f, 0f, 180f));
            }

            root.rotation *= Quaternion.Inverse(MenuLayoutRotation);
            root.localScale = Vector3.one * (remote.scale * (remote.Has(9) ? rig.scaleFactor : 1f));
        }

        #endregion

        private float nextLabelRefresh;

        private void Update()
        {
            try
            {
                SendState();

                if (Time.time >= nextScan)
                {
                    nextScan = Time.time + 0.25f;
                    ScanPlayers();
                }

                if (Time.time >= nextLabelRefresh)
                {
                    nextLabelRefresh = Time.time + 0.5f;
                    foreach (KeyValuePair<VRRig, RemoteMenu> pair in remoteMenus)
                        if (pair.Key != null)
                            RefreshLabels(pair.Value, pair.Key);
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        // After the rigs have moved this frame, so the menu does not trail behind the hand.
        private static readonly MaterialPropertyBlock cubeBlock = new MaterialPropertyBlock();
        private float nextAnimate;

        private void Animate()
        {
            if (Time.time < nextAnimate) return;
            nextAnimate = Time.time + 0.05f;

            foreach (KeyValuePair<VRRig, RemoteMenu> pair in remoteMenus)
            {
                RemoteMenu remote = pair.Value;
                if (remote.root == null) continue;

                foreach (KeyValuePair<Renderer, ExtGradient> cube in remote.animatedCubes)
                {
                    if (cube.Key == null) continue;

                    Color color = cube.Value.GetCurrentColor();
                    color.a = Mathf.Min(color.a, remote.alpha);
                    cubeBlock.SetColor("_BaseColor", color);
                    cubeBlock.SetColor("_Color", color);
                    cube.Key.SetPropertyBlock(cubeBlock);
                }

                if (remote.watermark != null)
                    remote.watermark.localRotation = Quaternion.Euler(0f, 90f, 90f - Mathf.Sin(Time.time * 2f) * 10f);

                if (remote.scrollingMaterials.Count > 0)
                {
                    float offset = remote.Has(22) ? Time.time / 10f : Time.time;
                    foreach (Material material in remote.scrollingMaterials)
                        if (material != null)
                            material.SetVector("_BaseMap_ST", new Vector4(1f, 1f, offset, offset));
                }

                foreach (KeyValuePair<TextMeshPro, ExtGradient> label in remote.animatedTexts)
                    if (label.Key != null)
                        label.Key.color = label.Value.GetCurrentColor();

                if (remote.title != null && remote.Has(15))
                {
                    string target = Strings.NoRichtextTags(FormatName(remote, pair.Key));
                    int length = (int)Mathf.PingPong(Time.time / 0.25f, target.Length);
                    if (length != remote.animatedTitleLength)
                    {
                        remote.animatedTitleLength = length;
                        remote.title.text = length > 0 ? target.Substring(0, length) : "";
                    }
                }
            }
        }

        private void LateUpdate()
        {
            try { UpdateIcons(); }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            try { Animate(); }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            foreach (KeyValuePair<VRRig, RemoteMenu> pair in remoteMenus)
            {
                if (pair.Key == null || pair.Value.root == null) continue;

                try { Position(pair.Key, pair.Value); }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        private void OnDestroy() =>
            ClearRemoteMenus();
    }
}
