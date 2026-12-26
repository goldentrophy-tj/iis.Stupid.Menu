/*
 * ii's Stupid Menu  Modules/Categories/Visual.cs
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

using GameObjectScheduling;
using GorillaExtensions;
using GorillaGameModes;
using GorillaNetworking;
using GorillaTag.Rendering;
using GorillaTagScripts;
using HarmonyLib;
using Photon.Pun;
using iiMenu.Core;
using iiMenu.Libraries.Audio;
using iiMenu.Extensions;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Categories.Gamemode;
using iiMenu.Modules.Classes;
using iiMenu.Patches.Rigs;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TextCore;
using UnityEngine.UI;
using UnityEngine.XR;
using WebSocketSharp;
using static iiMenu.Extensions.Colors;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Extensions.Players;
using static iiMenu.Extensions.Strings;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Libraries.Core.Assets;
using static iiMenu.Libraries.Networking.GameModes;
using static iiMenu.Libraries.Networking.Serialization;
using static iiMenu.Modules.Classes.GunLibrary;
using Object = UnityEngine.Object;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Categories
{
    public class Visual
    {
        private static Module followThemeModule;

        private static GameObject urpGlass;
        public static void CrystalBallVision()
        {
            if (urpGlass == null)
            {
                urpGlass = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(urpGlass.GetComponent<Collider>());
                urpGlass.transform.SetParent(GorillaTagger.Instance.headCollider.transform, false);
                urpGlass.transform.localPosition = new Vector3(0f, 0f, 0.25f);
                urpGlass.transform.localScale = new Vector3(10f, 10f, 0f);
                urpGlass.GetComponent<Renderer>().material.shader = GameObj.FindShader("GorillaTag/URPScryGlass");
                urpGlass.GetComponent<Renderer>().material.color = Color.clear;
            }
        }

        public static void DisableCrystalBallVision()
        {
            if (urpGlass != null)
                Object.Destroy(urpGlass);
        }

        private static bool ThemeFollowed => (followThemeModule ??= Manager.GetIndex("Follow Menu Theme")).enabled;

        private static Color ThemedColor(Color color, float worldHeight)
        {
            if (ThemeFollowed && Frontend.Settings.dynamicGradients && !backgroundColor.IsFlat())
            {
                color = backgroundColor.GetCurrentColor(1f - Mathf.Repeat(worldHeight * 0.25f, 1f));
                if (TransparentVisuals)
                    color.a = visualAlpha;

                return color;
            }

            return ThemedColor(color);
        }

        private static Color ThemedColor(Color color)
        {
            if (ThemeFollowed)
                color = backgroundColor.GetCurrentColor();

            if (TransparentVisuals)
                color.a = visualAlpha;

            return color;
        }

        public static bool globalScale;

        private class GlobalScaleEntry
        {
            public GameObject Object;
            public LineRenderer Line;
            public bool Checked;
            public Vector3 BaseScale;
            public Vector3 AppliedScale;
            public float BaseStart;
            public float BaseEnd;
            public float AppliedStart;
            public float AppliedEnd;
            public bool Applied;
        }

        private class GlobalScaleUpdater : MonoBehaviour
        {
            private void LateUpdate() =>
                ApplyGlobalScale();
        }

        private static readonly List<GlobalScaleEntry> globalScaleEntries = new List<GlobalScaleEntry>();
        private static readonly HashSet<Transform> globalScaleTransforms = new HashSet<Transform>();
        private static GlobalScaleUpdater globalScaleUpdater;

        public static GameObject RegisterVisual(GameObject visual)
        {
            if (globalScaleUpdater == null)
            {
                GameObject updaterObject = new GameObject("iiMenu_GlobalScale");
                Object.DontDestroyOnLoad(updaterObject);
                globalScaleUpdater = updaterObject.AddComponent<GlobalScaleUpdater>();
            }

            globalScaleEntries.Add(new GlobalScaleEntry { Object = visual });
            globalScaleTransforms.Add(visual.transform);
            return visual;
        }

        private static bool HasRegisteredParent(Transform visual)
        {
            for (Transform parent = visual.parent; parent != null; parent = parent.parent)
                if (globalScaleTransforms.Contains(parent))
                    return true;

            return false;
        }

        public static void ApplyGlobalScale()
        {
            if (globalScaleEntries.RemoveAll(entry => entry.Object == null) > 0)
                globalScaleTransforms.RemoveWhere(transform => transform == null);

            Vector3 head = References.HeadCollider.transform.position;

            foreach (GlobalScaleEntry entry in globalScaleEntries)
            {
                if (!entry.Object.activeInHierarchy || HasRegisteredParent(entry.Object.transform))
                    continue;

                if (!entry.Checked)
                {
                    entry.Line = entry.Object.GetComponent<LineRenderer>();
                    entry.Checked = true;
                }

                if (entry.Line != null)
                {
                    LineRenderer line = entry.Line;

                    if (entry.Applied && (line.startWidth != entry.AppliedStart || line.endWidth != entry.AppliedEnd))
                        entry.Applied = false;

                    if (!entry.Applied)
                    {
                        entry.BaseStart = line.startWidth;
                        entry.BaseEnd = line.endWidth;
                    }

                    if (!globalScale)
                    {
                        if (entry.Applied)
                        {
                            line.startWidth = entry.BaseStart;
                            line.endWidth = entry.BaseEnd;
                            entry.Applied = false;
                        }

                        continue;
                    }

                    if (line.positionCount < 2)
                        continue;

                    entry.AppliedStart = entry.BaseStart * Mathf.Max(Vector3.Distance(head, line.GetPosition(0)), 0.05f);
                    entry.AppliedEnd = entry.BaseEnd * Mathf.Max(Vector3.Distance(head, line.GetPosition(line.positionCount - 1)), 0.05f);

                    line.startWidth = entry.AppliedStart;
                    line.endWidth = entry.AppliedEnd;
                    entry.Applied = true;
                }
                else
                {
                    Transform visual = entry.Object.transform;

                    if (entry.Applied && visual.localScale != entry.AppliedScale)
                        entry.Applied = false;

                    if (!entry.Applied)
                        entry.BaseScale = visual.localScale;

                    if (!globalScale)
                    {
                        if (entry.Applied)
                        {
                            visual.localScale = entry.BaseScale;
                            entry.Applied = false;
                        }

                        continue;
                    }

                    entry.AppliedScale = entry.BaseScale * Mathf.Max(Vector3.Distance(head, visual.position), 0.05f);
                    visual.localScale = entry.AppliedScale;
                    entry.Applied = true;
                }
            }
        }

        private static LineRenderer CreateTracerLine()
        {
            LineRenderer line = RegisterVisual(new GameObject("LineObject")).AddComponent<LineRenderer>();
            if (smoothLines)
            {
                line.numCapVertices = 10;
                line.numCornerVertices = 5;
            }

            line.material.shader = GameObj.FindShader("GUI/Text Shader");
            line.startWidth = 0.025f;
            line.endWidth = 0.025f;
            line.positionCount = 25;
            line.useWorldSpace = true;
            return line;
        }

        // Set by the Change Tracer Thickness and Change Visual Transparency settings
        public static float tracerWidth = 0.025f;
        public static float visualAlpha = 1f;
        public static bool TransparentVisuals => visualAlpha < 0.999f;

        public static void ApplyTracerThickness(int steps) => tracerWidth = steps * 0.0025f;
        public static void ApplyVisualTransparency(int tenths) => visualAlpha = tenths / 10f;
        public static float breadcrumbLength = 10f;
        public static void ApplyBreadcrumbLength(int seconds) => breadcrumbLength = seconds;

        private static void StyleTracer(LineRenderer line, Color color)
        {
            float width = tracerWidth;
            line.startWidth = width;
            line.endWidth = width;

            line.startColor = color;
            line.endColor = color;
        }

        public static GameObject CreateNameTag(string name)
        {
            GameObject nameTag = RegisterVisual(new GameObject(name));
            nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);

            TextMeshPro text = nameTag.AddComponent<TextMeshPro>();
            text.fontSize = 4.8f;
            text.alignment = TextAlignmentOptions.Center;

            return nameTag;
        }

        private static void StyleNameTag(TextMeshPro tmp, VRRig vrrig)
        {
            tmp.color = ThemedColor(vrrig.GetColor(), vrrig.transform.position.y);
            tmp.SafeSetFontStyle(activeFontStyle);
            tmp.SafeSetFont(activeFont);
        }

        public static void PlaceNameTag(GameObject nameTag, TextMeshPro tmp, VRRig vrrig)
        {
            if (nameTagChams)
                tmp.Chams();

            nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * vrrig.scaleFactor;

            nameTag.transform.position = GetNameTagPosition(vrrig);
            nameTag.transform.LookAt(References.MainCamera.transform.position);
            nameTag.transform.Rotate(0f, 180f, 0f);
        }

        private static readonly List<VRRig> staleRigBuffer = new List<VRRig>();

        public static void PruneRigObjects(Dictionary<VRRig, GameObject> pool)
        {
            if (pool.Count == 0) return;

            staleRigBuffer.Clear();
            foreach (VRRig rig in pool.Keys)
                if (!Players.IsActiveRig(rig))
                    staleRigBuffer.Add(rig);

            foreach (VRRig rig in staleRigBuffer)
            {
                if (pool.TryGetValue(rig, out GameObject tag))
                    Object.Destroy(tag);

                pool.Remove(rig);
            }
        }

        private static GameObject CreateBox()
        {
            GameObject box = RegisterVisual(GameObject.CreatePrimitive(PrimitiveType.Cube));
            Object.Destroy(box.GetComponent<BoxCollider>());

            box.transform.localScale = new Vector3(0.5f, 0.5f, 0f);
            box.GetComponent<Renderer>().material.shader = GameObj.FindShader("GUI/Text Shader");
            return box;
        }

        private static GameObject CreateHollowBox(VRRig vrrig)
        {
            GameObject box = RegisterVisual(GameObject.CreatePrimitive(PrimitiveType.Cube));
            box.transform.position = vrrig.transform.position;
            Object.Destroy(box.GetComponent<BoxCollider>());
            box.transform.localScale = new Vector3(0.5f, 0.5f, 0f);
            box.transform.LookAt(References.HeadCollider.transform.position);

            Renderer boxRenderer = box.GetComponent<Renderer>();
            boxRenderer.enabled = false;
            boxRenderer.material.shader = GameObj.FindShader("GUI/Text Shader");

            float thickness = 0.1f * tracerWidth / 0.025f;
            float length = 1f + thickness;

            AddBoxEdge(box, boxRenderer, new Vector3(0f, 0.5f, 0f), new Vector3(1f, thickness, 1f));
            AddBoxEdge(box, boxRenderer, new Vector3(0f, -0.5f, 0f), new Vector3(length, thickness, 1f));
            AddBoxEdge(box, boxRenderer, new Vector3(0.5f, 0f, 0f), new Vector3(thickness, length, 1f));
            AddBoxEdge(box, boxRenderer, new Vector3(-0.5f, 0f, 0f), new Vector3(thickness, length, 1f));

            return box;
        }

        private static void AddBoxEdge(GameObject box, Renderer boxRenderer, Vector3 position, Vector3 scale)
        {
            GameObject edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            edge.transform.SetParent(box.transform);
            edge.transform.localPosition = position;
            Object.Destroy(edge.GetComponent<BoxCollider>());
            edge.transform.localScale = scale;
            edge.transform.localRotation = Quaternion.identity;
            edge.AddComponent<ClampColor>().targetRenderer = boxRenderer;
        }

        #region Types
        public class SkinnedWireframeRenderer : MonoBehaviour
        {
            public SkinnedMeshRenderer skinnedMeshRenderer;
            public Mesh lineMesh;
            public MeshFilter meshFilter;
            public MeshRenderer meshRenderer;
            public GameObject wireframeObj;
            public Color Color
            {
                get => meshRenderer.sharedMaterial.color;
                set => meshRenderer.material.color = value;
            }

            void Awake()
            {
                skinnedMeshRenderer = GetComponent<SkinnedMeshRenderer>();

                wireframeObj = new GameObject("Wireframe");
                wireframeObj.transform.SetParent(transform, false);

                meshFilter = wireframeObj.AddComponent<MeshFilter>();
                meshRenderer = wireframeObj.AddComponent<MeshRenderer>();
                meshRenderer.material = new Material(GameObj.FindShader("GUI/Text Shader"))
                {
                    color = Color.green
                };

                lineMesh = new Mesh();
                meshFilter.mesh = lineMesh;
            }

            private Mesh bakedMesh;
            private readonly List<Vector3> vertexBuffer = new List<Vector3>();
            private bool edgesBuilt;
            private int nextBake;

            public iiMenu.Frontend.Colors.ExtGradient gradient;
            public float alpha = 1f;
            private float minY, heightRange = 1f;
            private readonly List<Color32> colorBuffer = new List<Color32>();
            private readonly Color32[] lookup = new Color32[32];
            private bool hadColors;

            private void ApplyGradient()
            {
                if (gradient == null)
                {
                    if (hadColors)
                    {
                        colorBuffer.Clear();
                        for (int i = 0; i < vertexBuffer.Count; i++)
                            colorBuffer.Add(new Color32(255, 255, 255, 255));
                        lineMesh.SetColors(colorBuffer);
                        hadColors = false;
                    }
                    return;
                }

                for (int i = 0; i < lookup.Length; i++)
                {
                    Color c = gradient.GetCurrentColor(1f - i / (float)(lookup.Length - 1));
                    c.a = alpha;
                    lookup[i] = c;
                }

                colorBuffer.Clear();
                for (int i = 0; i < vertexBuffer.Count; i++)
                    colorBuffer.Add(lookup[Mathf.Clamp((int)((vertexBuffer[i].y - minY) / heightRange * (lookup.Length - 1)), 0, lookup.Length - 1)]);

                lineMesh.SetColors(colorBuffer);
                hadColors = true;
            }

            private void BuildEdges()
            {
                int[] triangles = bakedMesh.triangles;
                HashSet<long> seen = new HashSet<long>();
                List<int> edges = new List<int>(triangles.Length * 2);

                for (int i = 0; i < triangles.Length; i += 3)
                {
                    for (int j = 0; j < 3; j++)
                    {
                        int a = triangles[i + j];
                        int b = triangles[i + (j + 1) % 3];
                        if (a > b) { int t = a; a = b; b = t; }

                        if (seen.Add(((long)a << 32) | (uint)b))
                        {
                            edges.Add(a);
                            edges.Add(b);
                        }
                    }
                }

                minY = float.MaxValue;
                float maxY = float.MinValue;
                foreach (Vector3 v in vertexBuffer)
                {
                    if (v.y < minY) minY = v.y;
                    if (v.y > maxY) maxY = v.y;
                }
                heightRange = Mathf.Max(maxY - minY, 0.001f);

                lineMesh.Clear();
                lineMesh.indexFormat = bakedMesh.vertexCount > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                lineMesh.SetVertices(vertexBuffer);
                lineMesh.SetIndices(edges, MeshTopology.Lines, 0);
                edgesBuilt = true;
            }

            void LateUpdate()
            {
                if (Time.frameCount < nextBake)
                    return;

                float distance = References.HeadCollider != null ? Vector3.Distance(transform.position, References.HeadCollider.transform.position) : 0f;
                nextBake = Time.frameCount + (distance < 12f ? 1 : distance < 25f ? 2 : 3);

                if (bakedMesh == null)
                    bakedMesh = new Mesh();

                skinnedMeshRenderer.BakeMesh(bakedMesh);
                bakedMesh.GetVertices(vertexBuffer);

                if (!edgesBuilt)
                    BuildEdges();
                else
                    lineMesh.SetVertices(vertexBuffer);

                ApplyGradient();
            }

            void OnDestroy()
            {
                if (bakedMesh != null)
                    Destroy(bakedMesh);

                if (lineMesh != null)
                {
                    Destroy(lineMesh);
                    lineMesh = null;
                }

                if (wireframeObj != null)
                {
                    Destroy(wireframeObj);
                    wireframeObj = null;
                }

                if (meshRenderer != null && meshRenderer.material != null)
                {
                    Destroy(meshRenderer.material);
                    meshRenderer.material = null;
                }
            }
        }
        #endregion

        #region Settings
        public static readonly Dictionary<(long, float, PrimitiveType), GameObject> visualizePool = new Dictionary<(long, float, PrimitiveType), GameObject>();

        public static float debugUpdateTimer;

        private static readonly Dictionary<TimeOfDayDependentAudio, float> ambientObjects = new Dictionary<TimeOfDayDependentAudio, float>();

        private static readonly Dictionary<GameLightingManager, bool> fullbrightManagers = new Dictionary<GameLightingManager, bool>();
        private static float fullbrightDelay;

        private static float removeBlindfoldDelay;

        private static TMP_SpriteAsset _infoSpriteAsset;
        private static readonly string[] InfoSpriteImages = { "steam", "meta", "oculus", "pc", "ping1", "ping2", "ping3", "ping4", "ping5" };

        // The sheet packs the images once, so it is only built after every one of them has downloaded.
        private static bool InfoSpriteImagesReady()
        {
            bool ready = true;
            foreach (string image in InfoSpriteImages)
            {
                string url = $"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/{image}.png";
                LoadTextureFromURL(url, $"Images/Mods/Visuals/{image}.png");
                ready &= IsTextureReady(url);
            }

            return ready;
        }
        public static TMP_SpriteAsset InfoSprites
        {
            get
            {
                if (_infoSpriteAsset == null && InfoSpriteImagesReady())
                {
                    _infoSpriteAsset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                    _infoSpriteAsset.name = "iiMenu_InfoSprites";

                    var textureList = new List<Texture2D>();
                    var spriteDataList = new List<(string name, int index)>();

                    void AddSprite(string name, Texture2D tex)
                    {
                        spriteDataList.Add((name, textureList.Count));
                        textureList.Add(tex);
                    }

                    AddSprite("Steam", LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/steam.png", "Images/Mods/Visuals/steam.png"));
                    AddSprite("Quest", LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/meta.png", "Images/Mods/Visuals/meta.png"));
                    AddSprite("Rift", LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/oculus.png", "Images/Mods/Visuals/oculus.png"));
                    AddSprite("PC", LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/pc.png", "Images/Mods/Visuals/pc.png"));
                    for (int i = 1; i <= 5; i++)
                        AddSprite($"Ping{i}", LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/ping{i}.png", $"Images/Mods/Visuals/ping{i}.png"));

                    int maxSize = 512;
                    Texture2D spriteSheet = new Texture2D(maxSize, maxSize);
                    Rect[] rects = spriteSheet.PackTextures(textureList.ToArray(), 2, maxSize);

                    _infoSpriteAsset.spriteSheet = spriteSheet;
                    _infoSpriteAsset.material = new Material(GameObj.FindShader("TextMeshPro/Sprite"))
                    {
                        mainTexture = spriteSheet
                    };

                    _infoSpriteAsset.spriteInfoList = new List<TMP_Sprite>();
                    Traverse.Create(_infoSpriteAsset).Field("m_Version").SetValue("1.1.0");

                    _infoSpriteAsset.spriteGlyphTable.Clear();
                    for (int i = 0; i < spriteDataList.Count; i++)
                    {
                        var rect = rects[i];

                        var glyph = new TMP_SpriteGlyph
                        {
                            index = (uint)i,
                            metrics = new GlyphMetrics(
                                width: rect.width * spriteSheet.width,
                                height: rect.height * spriteSheet.height,
                                bearingX: -(rect.width * spriteSheet.width) / 2f,
                                bearingY: rect.height * spriteSheet.height * 0.8f,
                                advance: rect.width * spriteSheet.width
                            ),
                            glyphRect = new GlyphRect(
                                x: (int)(rect.x * spriteSheet.width),
                                y: (int)(rect.y * spriteSheet.height),
                                width: (int)(rect.width * spriteSheet.width),
                                height: (int)(rect.height * spriteSheet.height)
                            ),
                            scale = 1f,
                            atlasIndex = 0
                        };
                        _infoSpriteAsset.spriteGlyphTable.Add(glyph);
                    }

                    _infoSpriteAsset.spriteCharacterTable.Clear();
                    for (int i = 0; i < spriteDataList.Count; i++)
                    {
                        var (name, _) = spriteDataList[i];

                        var character = new TMP_SpriteCharacter(0xFFFE, _infoSpriteAsset.spriteGlyphTable[i])
                        {
                            name = name,
                            scale = 1f,
                            glyphIndex = (uint)i
                        };
                        _infoSpriteAsset.spriteCharacterTable.Add(character);
                    }

                    _infoSpriteAsset.UpdateLookupTables();
                }
                return _infoSpriteAsset;
            }
        }

        public static bool infoWatchMenuName;
        public static bool infoWatchTime;
        public static bool infoWatchClip;
        public static bool infoWatchFPS;
        public static bool infoWatchCode;

        public static Material oldSkyMat;

        public static TrailRenderer trailRenderer;

        private static Material tapMat;
        private static Texture2D tapTxt;
        private static Texture2D warningTxt;

        public static List<object[]> handTaps = new List<object[]>();
        public static bool PerformanceVisuals;

        public static float PerformanceModeStep = 0.2f;
        public static int PerformanceModeStepIndex = 2;

        public static float PerformanceVisualDelay;
        public static int DelayChangeStep;

        public static readonly Dictionary<string, GameObject> labelDictionary = new Dictionary<string, GameObject>();
        public static readonly Dictionary<bool, List<int>> labelDistances = new Dictionary<bool, List<int>>();

        public static string OverallPlaytime;
        private static float playtime;

        private static float startTime;
        private static float endTime;
        private static bool lastWasTagged;

        private static GameObject visualizerObject;
        private static GameObject visualizerOutline;

        private static GameObject headPos;
        private static GameObject leftHandPos;
        private static GameObject rightHandPos;

        private static readonly Dictionary<VRRig, LineRenderer> predictions = new Dictionary<VRRig, LineRenderer>();

        private static readonly Dictionary<VRRig, GameObject> hitboxESP = new Dictionary<VRRig, GameObject>();

        public static readonly Dictionary<SlingshotProjectile, LineRenderer> trajectoryPool = new Dictionary<SlingshotProjectile, LineRenderer>();
        public static LineRenderer localTrajectoryLine;

        public static readonly Dictionary<VRRig, List<int>> ntDistanceList = new Dictionary<VRRig, List<int>>();

        private static int optimizeChangeStep;
        private static float optimizeDelay;

        private static readonly Dictionary<VRRig, GameObject> nametags = new Dictionary<VRRig, GameObject>();
        public static bool nameTagChams;
        public static bool anchorNameTag;
        public static bool selfNameTag;

        private static readonly Dictionary<VRRig, GameObject> velnametags = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, GameObject> fpsNametags = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, GameObject> targetFPSNameTags = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, GameObject> questScoreNametags = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, GameObject> idNameTags = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, GameObject> platformTags = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, GameObject> kidNameTags = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, GameObject> subNameTags = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, GameObject> creationDateTags = new Dictionary<VRRig, GameObject>();
        private static readonly Dictionary<VRRig, GameObject> cosmeticCreationDateTags = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, GameObject> pingNameTags = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, GameObject> turnNameTags = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, GameObject> taggedNameTags = new Dictionary<VRRig, GameObject>();

        public static readonly Dictionary<string, string> modDictionary = new Dictionary<string, string> {
            { "genesis", "Genesis" },
            { "HP_Left", "Holdable Pad" },
            { "GrateVersion", "Grate" },
            { "void", "Void" },
            { "BANANAOS", "Banana OS" },
            { "GC", "Gorilla Craft" },
            { "CarName", "Gorilla Vehicles" },
            { "6p72ly3j85pau2g9mda6ib8px", "CCM V2" },
            { "FPS-Nametags for Zlothy", "FPS Tags" },
            { "cronos", "Cronos" },
            { "ORBIT", "Orbit" },
            { "Violet On Top", "Violet" },
            { "MP25", "Monke Phone" },
            { "GorillaWatch", "Gorilla Watch" },
            { "InfoWatch", "Gorilla Info Watch" },
            { "BananaPhone", "Banana Phone" },
            { "Vivid", "Vivid" },
            { "RGBA", "Custom Cosmetics" },
            { "cheese is gouda", "Whos Icheating" },
            { "shirtversion", "Gorilla Shirts" },
            { "gpronouns", "Gorilla Pronouns" },
            { "gfaces", "Gorilla Faces" },
            { "monkephone", "Monke Phone" },
            { "pmversion", "Player Models" },
            { "gtrials", "Gorilla Trials" },
            { "msp", "Monke Smartphone" },
            { "gorillastats", "Gorilla Stats" },
            { "using gorilladrift", "Gorilla Drift" },
            { "monkehavocversion", "Monke Havoc" },
            { "tictactoe", "Tic Tac Toe" },
            { "ccolor", "Index" },
            { "imposter", "Gorilla Among Us" },
            { "spectapeversion", "Spec Tape" },
            { "cats", "Cats" },
            { "made by biotest05 :3", "Dogs" },
            { "fys cool magic mod", "Fys Magic Mod" },
            { "colour", "Custom Cosmetics" },
            { "chainedtogether", "Chained Together" },
            { "goofywalkversion", "Goofy Walk" },
            { "void_menu_open", "Void" },
            { "violetpaiduser", "Violet Paid" },
            { "violetfree", "Violet Free" },
            { "obsidianmc", "Obsidian.Lol" },
            { "dark", "Shiba GT Dark" },
            { "hidden menu", "Hidden" },
            { "oblivionuser", "Oblivion" },
            { "eyerock reborn", "Eye Rock" },
            { "asteroidlite", "Asteroid Lite" },
            { "elux", "Elux" },
            { "cokecosmetics", "Coke Cosmetx" },
            { "GFaces", "G Faces" },
            { "github.com/maroon-shadow/SimpleBoards", "Simple Boards" },
            { "ObsidianMC", "Obsidian" },
            { "GTrials", "G Trials" },
            { "github.com/ZlothY29IQ/GorillaMediaDisplay", "Gorilla Media Display" },
            { "github.com/ZlothY29IQ/TooMuchInfo", "Too Much Info" },
            { "github.com/ZlothY29IQ/RoomUtils-IW", "Room Utils IW" },
            { "github.com/ZlothY29IQ/MonkeClick", "Monke Click" },
            { "github.com/ZlothY29IQ/MonkeClick-CI", "Monke Click CI" },
            { "github.com/ZlothY29IQ/MonkeRealism", "Monke Realism" },
            { "MediaPad", "Media Pad" },
            { "GorillaCinema", "Gorilla Cinema" },
            { "ChainedTogetherActive", "Chained Together" },
            { "GPronouns", "G Pronouns" },
            { "CSVersion", "Custom Skin" },
            { "github.com/ZlothY29IQ/Zloth-RecRoomRig", "Zloth Rec Room Rig" },
            { "ShirtProperties", "Shirts Old" },
            { "GorillaShirts", "Shirts" },
            { "GS", "Old Shirts" },
            { "6XpyykmrCthKhFeUfkYGxv7xnXpoe2", "CCM V2" },
            { "Body Tracking", "Body Track Old" },
            { "Body Estimation", "Han Body Est" },
            { "Gorilla Track", "Body Track" },
            { "CustomMaterial", "Custom Cosmetics" },
            { "I like cheese", "Rec Room Rig" },
            { "EmoteWheel", "Fortnite Emote Wheel" },
            { "untitled", "Untitled" },
            { "BoyDoILoveInformation Public", "BoyDoILoveInformation" },
            { "DTAOI", "DTAOI" },
            { "GorillaShop", "GorillaShop" },
            { "Fusioned", "Fusioned" },
            { "y u lookin in here weirdo", "Malachi Menu Reborn" },
            { "ØƦƁƖƬ", "Orbit" },
            { "Atlas", "Atlas" },
            { "WalkSimulator", "WalkSimulator" },
            { "VioletFreeUser", "Violet Free" },
            { "ElixirMenu", "Elixir" },
            { "Elixir", "Elixir" },
            { "MistUser", "Mist" },
            { "Euphoric", "Euphoria" },
            { "CurrentEmote", "Vortex Emotes" },
            { "Explicit", "Explicit Menu" },
            { "envision build transform flourish", "Envision" },
            { "https://chqser.lol/", "Chqser" },
            { "y u lookin in here wei", "Malachi" },
            { "Track Track Track Sahur", "Track Track Track Sahur Tracker" },
            { "R3_MENU", "R3 Menu" },
            { "ZlothYDances", "ZlothY Dances" },
            { "1y u lookin in here weirdo", "Malachi Menu" },
            { "UsingGalacticMenu", "Galactic Menu" },
            { "AtlasNetworkedConsent", "Atlas" },
            { "ShizukuModMenu", "Shizuku Menu" },
            { "Chud menu", "Chud Menu" },
            { "Stop using mods that promote harassment", "Resurgence Menu" },
            { "Femboy Client", "Femboy Client" },
            { "Seralyth NetworkMenu", "Seralyth Fork" },
            { "Lexi's WalkSimulator", "Lexi's Walksim" },
            { "Skidalyth NetworkMenu", "Skidalyth Fork" },
            { "67ur actually so weird for making a mod checker LMAO get a life kid9.0.6", "Mod Spoofer" },
            { "WhoIsThatMonke", "WhoIsThatMonke Recode" },
            { "WhoIsThatMonke Version", "WhoIsThatMonke" },
            { "GorillaNametags", "GNametags" },
            { "DeeTags", "Dee Tags" },
            { "Boy Do I Love Information", "BDILI" },
            { "NametagsPlusPlus", "Nametags++" },
            { "Dingus", "dingus" },
            { "Graze Heath System", "Health System" },
            { "Gorilla Track Packed", "Gorilla Track" },
            { "drowsiiiGorillaInfoBoard", "GInfo Board" },
            { "MonkeCosmetics::Material", "Monke Cosmetics" },
            { "github.com/arielthemonke/GorillaCraftAutoBuilder", "GCraft Auto Builder" },
            { "usinggphys", "GPhys" },
            { "Gorilla Track 2.3.0", "GTrack" },
            { "GorillaTorsoEstimator", "Torso Estimation" },
            { "silliness", "Silliness" },
            { "DTASLOI", "DTASLOI" },
            { "GorillaChatBox", "Gorilla Chat Box" },
            { "fallmonke_prop", "Fall Monke" },
            { "GorillaShirtsFeb26", "GorillaShirts26" },
            { "BarkVersion", "Bark" },
            { "github.com/DeezVrOfficial/FortniteEmoteWheel", "Deez's FortniteEmoteWheel" },
            { "Deez's Nametags", "Deez's Nametags" },
            { "FN_Vertex", "Fancy Nametags" },
            { "github.com/DeezVrOfficial/GorillaMedia", "Deez's Gorilla Media" },
            { "iiStupidMenu", "ii's Stupid Menu" },
            { "67ur actually so weird for making a mod checker LMAO get a life kid9.1.5", "Malachi Menu" }
        };

        private static readonly Dictionary<VRRig, GameObject> modNameTags = new Dictionary<VRRig, GameObject>();

        public static readonly Dictionary<string, string> specialCosmetics = new Dictionary<string, string>
        {
            { "LBAAD.", "Administrator" },
            { "LBAAK.", "Forest Guide" },
            { "LBADE.", "Finger Painter" },
            { "LBAGS.", "Illustrator" },
            { "LMAPY.", "Forest Guide" },
            { "LBANI.", "AA Creator" },
            { "LBARJ.", "GT Winner" },
            { "LMAWP.", "Gold Lemming" }
        };

        private static readonly Dictionary<VRRig, GameObject> cosmeticNameTags = new Dictionary<VRRig, GameObject>();

        public static readonly Dictionary<string, string> verifiedDictionary = new Dictionary<string, string>
        {
            { "9DBC90CF7449EF64", "StyledSnail" },
            { "33FFCE29A8DB5BB", "Jmancurly?" },
            { "6FE5FF4D5DF68843", "Pine" },
            { "52529F0635BE0CDF", "PapaSmurf" },
            { "BAC5807405123060", "britishmonke" },
            { "A6FFC7318E1301AF", "jmancurly" },
            { "3B9FD2EEF24ACB3", "VMT" },
            { "33FFA45DBFD33B01", "will" },
            { "D6971CA01F82A975", "Elliot" },
            { "7FB16B1EDEB71A4C", "Elliot" },
            { "636D8846E76C9B5A", "Clown" },
            { "65CB0CCF1AED2BF", "Ethyb" },
            { "48437FE432DE48BE", "Rose" },
            { "61AD990FF3A423B7", "Boda 1" },
            { "AAB44BFD0BA34829", "Boda 2" },
            { "6713DA80D2E9BFB5", "AHauntedArmy" },
            { "B4A3FF01312B55B1", "Pluto" },
            { "339E0D392565DC39", "kishark" },
            { "F08CE3118F9E793E", "TurboAlligator" },
            { "5380BEF3DA4A857D", "Tuxedo" },
            { "D6E20BE9655C798", "TTTPIG 1" },
            { "71AA09D13C0F408D", "TTTPIG 2" },
            { "1D6E20BE9655C798", "TTTPIG 3" },
            { "22A7BCEFFD7A0BBA", "TTTPIG 4" },
            { "C3878B068886F6C3", "ZZEN" },
            { "6F79BE7CB34642AC", "CodyO'Quinn" },
            { "5AA1231973BE8A62", "Apollo" },
            { "7F31BEEC604AE189", "ElectronicWall 1" },
            { "42C809327652ECDD", "ElectronicWall 2" },
            { "ECDE8A2FF8510934", "Antoca" },
            { "80279945E7D3B57D", "Jolyne" },
            { "7E44E8337DF02CC1", "Nunya" },
            { "DE601BC40DB68CE0", "Graic" },
            { "F5B5C64914C13B83", "HatGirl" },
            { "660814E013F31EFA", "HOLLOWZZGT" },
            { "2E408ED946D55D51", "Haunted" },
            { "D345FE394607F946", "Bzzz the 18th" },
            { "498D4C2F23853B37", "POGTROLL" },
            { "BC9764E1EADF8BE0", "Circuit" },
            { "D0CB396539676DD8", "FrogIlla" },
            { "A1A99D33645E4A94", "STEAMVRAVTS / YEAT" },
            { "CBCCBBB6C28A94CF", "PTMstar" },
            { "6DC06EEFFE9DBD39", "Lucio" },
            { "4ACA3C76B334B17F", "Wihz" },
            { "571776944B6162F1", "CubCub" },
            { "FB5FCEBC4A0E0387", "PepsiDee" },
            { "8ED59EACCDC6BA86", "PepsiDee?" },
            { "645222265FB972B", "Chaotic Asriel" },
            { "BC99FA914F506AB8", "Lemming 1" },
            { "3A16560CA65A51DE", "Lemming 2" },
            { "59F3FE769DE93AB9", "Lemming 3" },
            { "EE9FB127CF7DBBD5", "NOTMARK" },
            { "54DCB69545BE0800", "Biffbish" },
            { "A04005517920EB0", "K9" },
            { "ABD60175B46E45C5", "Saltwater" },
            { "964C4A68F65A804C", "YottaBite" },
            { "8FECBBC89D69575E", "KyleTheScientist" },
            { "4D5EB238C8253D04", "Person" },
            { "8B047CEF4F695F3A", "AlecVR" },
            { "E5883BD27F60F99A", "AlecVR?" },
            { "70EEBA9507E8381E", "H4KPY?" },
            { "911691C9FEB63D9F", "H4KPY?" },
            { "D322FC7F6A9875DB", "DecalFree" },
            { "FBE1690495D63A05", "Azora" },
            { "3509A9A428FCD55C", "Polar" },
            { "3F179DCC75FECA1", "Polar" },
            { "450EE31CA7FBDE4C", "ProximusVR" },
            { "180E486699D14963", "Legion" },
            { "AC67B4E838EFB5D3", "PartyMonkeyGT" },
            { "4BB02313F55AA741", "Mosa?" },
            { "E61FD8B23F3264C0", "Authority" },
            { "36B456067A5E1453", "Lofiat" },
            { "FC8CB7FED6EFDC81", "CJVR" },
            { "6C85D07DC2586DC9", "Arctrie" },
            { "22CDF30B107A9BDB", "Durag" },
            { "1940CCB76316556F", "Genet1c" },
            { "6B4FB3EF97A8BB71", "Crisp" },
            { "17BCC7B56F88287A", "Vortex" },
            { "2D35DBED9A3BE6A0", "Tortise" },
            { "2D7D32651E93866", "Graze" },
            { "B4E45E48C5CE0656", "ZBR" },
            { "F7EE771EB6794ABE", "OfficialLemon" },
            { "36FD11C9FB61E50B", "Cryptik" },
            { "28579AFACDE1FB19", "Pepsi Dee" },
            { "8A062E735BBC89ED", "GLTCH" },
            { "A100E9E6C4D91E75", "Mycrafts 1" },
            { "7952F9E08FEF8E83", "Mycrafts 2" },
            { "10E12F25533C13F2", "Kirpi4" },
            { "10621E029A675705", "AA_Mike" },
            { "F8FF7B812B0B2F72", "Foggy" },
            { "1E8298E1E1F40CB2", "Faaduu" },
            { "289C8FAD58A09D6D", "Pixel" },
            { "172E4982BEE4A8AD", "H4KPY" },
            { "A339740A8ED97FC2", "Coffeeperson" },
            { "502575B001FE6FCD", "Mikeyourman" },
            { "7DC729B66A15F9DE", "TrumpGT" },
            { "10D31D3BDCCE5B1F", "Deezey" },
            { "5CCCAA8A225A468B", "furina" },
            { "2FB3C7950D2159AF", "CLYDE" },
            { "378D7E14A11734FF", "ERIK1515" },
            { "FD39927817389160", "FOOJ" },
            { "184F12FF07A0BC9E", "CHAOSVR" },
            { "A2EADA9BE5CF6238", "MANJO" },
            { "6790C05198B8F76B", "ITZTAPU" },
            { "F5A7710573B60137", "ZEEP" },
            { "DF64F7147DDA2783", "EddieGt" },
            { "D1E4A70539D65788", "Horizon" },
            { "CCB1C711632603E2", "The Doctor" },
            { "7C0234D9AAEA2D04", "StarBoyVR" },
            { "C8D2B81BCA39663D", "The Great Aqua" },
            { "D2E5322571FBE776", "ZoomMeta" },
            { "24654A0098DEC89", "Zellix" },
            { "6DC3706AB3CDCD71", "Ghosty" },
            { "E5C93C594117714D", "OliverSage" },
            { "CCE1DFF266E49868", "MooseVR" },
            { "93F1FB8CA70CEC7A", "Archie" },
            { "62AF723065924DDF", "Jawdat" },
            { "49711FD5F83DE549", "Juan" },
            { "37A90E7453C556DE", "Shroom" },
            { "D51261E11BBA1099", "FishTaco" },
            { "592FBBCDBED74C11", "Goat" },
            { "1F4C2B7569C0A633", "Razzle" },
            { "6E1B5925485E2540", "TBM Jay" },
            { "35019113279BF26C", "Waterman" },
            { "F1A846A0B44E9C69", "Cat Craze" },
            { "D1B352029BB4F9E3", "Zellix" },
            { "BF1D6517C14FAD3D", "Lucid" },
            { "9B72392CE6DCE55E", "RJ The Shade" },
            { "213A9CA002C907D6", "ElectronicWall 3" }
        };

        private static readonly Dictionary<VRRig, GameObject> verifiedNameTags = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, GameObject> crashedNameTags = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, GameObject> compactNameTags = new Dictionary<VRRig, GameObject>();
        private static readonly Dictionary<VRRig, GameObject> compactTagBackgrounds = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, GameObject> minecraftNameTags = new Dictionary<VRRig, GameObject>();
        private static readonly Dictionary<VRRig, GameObject> minecraftTagBackgrounds = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, GameObject> castingNameTags = new Dictionary<VRRig, GameObject>();

        public static string _leavesName;

        public static string LeavesName
        {
            get
            {
                if (_leavesName == null)
                {
                    var forest = GetObject("Environment Objects/LocalObjects_Prefab/Forest");

                    _leavesName = forest
                        .GetComponentsInChildren<Transform>(true)
                        .Where(t =>
                            t.name.StartsWith("UnityTempFile") &&
                            t.parent != null &&
                            t.parent == forest.transform)
                        .GroupBy(t => t.name)
                        .Where(g => g.Count() == 3)
                        .OrderByDescending(g => g.First().GetSiblingIndex())
                        .FirstOrDefault()?.Key ?? "UnityTempFile";
                }
                return _leavesName;
            }
        }

        public static readonly List<GameObject> leaves = new List<GameObject>();

        public static readonly List<GameObject> cosmetics = new List<GameObject>();

        public static readonly List<Renderer> disabledRenderers = new List<Renderer>();

        public static readonly Dictionary<VRRig, Coroutine> rigLerpCoroutines = new Dictionary<VRRig, Coroutine>();

        private static readonly Dictionary<VRRig, GameObject> cosmeticIndicators = new Dictionary<VRRig, GameObject>();
        private static readonly Dictionary<string, Texture2D> cosmeticTextures = new Dictionary<string, Texture2D>();
        private static Material cosmeticMat;

        private static Material platformMat;
        private static Material platformEspMat;

        private static readonly Dictionary<VRRig, GameObject> platformIndicators = new Dictionary<VRRig, GameObject>();

        private static Material voiceMat;
        private static Material voiceEspMat;
        private static Texture2D voiceTxt;

        private static readonly Dictionary<VRRig, GameObject> voiceIndicators = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, GameObject> gripIndicators = new Dictionary<VRRig, GameObject>();
        private static Material gripEspMat;
        private static Texture2D gripTxt;

        private static GameObject l;
        private static GameObject r;

        private static readonly Dictionary<VRRig, List<LineRenderer>> boneESP = new Dictionary<VRRig, List<LineRenderer>>();
        public static readonly int[] bones = {
            4, 3, 5, 4, 19, 18, 20, 19, 3, 18, 21, 20, 22, 21, 25, 21, 29, 21, 31, 29, 27, 25, 24, 22, 6, 5, 7, 6, 10, 6, 14, 6, 16, 14, 12, 10, 9, 7
        };

        private static readonly Dictionary<VRRig, SkinnedWireframeRenderer> wireframes = new Dictionary<VRRig, SkinnedWireframeRenderer>();

        public static readonly List<VRRig> convertedRigs = new List<VRRig>();

        public static Shader uberChams;

        private static readonly Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();

        private static readonly Dictionary<VRRig, GameObject> boxESP = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, GameObject> hollowBoxESP = new Dictionary<VRRig, GameObject>();

        private static readonly Dictionary<VRRig, TrailRenderer> breadcrumbs = new Dictionary<VRRig, TrailRenderer>();

        static GameObject LeftSphere;
        static GameObject RightSphere;

        private static readonly List<TextMeshPro> nameTagPool = new List<TextMeshPro>();

        private static GameObject nameTagHolder;

        public static bool isNameTagQueued;

        private static readonly List<LineRenderer> linePool = new List<LineRenderer>();

        private static GameObject lineRenderHolder;

        public static bool isLineRenderQueued = false;
        #endregion

        #region Methods
        public static void Visualize(PrimitiveType shape, Vector3 position, Quaternion rotation, Vector3 scale, Color color, long? indexId = null, float alpha = 0.25f, float rangeKeyComponent = 0f)
        {
            long index = indexId ?? BitPackUtils.PackWorldPosForNetwork(position);
            var key = (index, rangeKeyComponent, shape);

            if (!visualizePool.TryGetValue(key, out GameObject visualizeGO))
            {
                visualizeGO = GameObject.CreatePrimitive(shape);
                Object.Destroy(visualizeGO.GetComponent<Collider>());
                visualizePool.Add(key, visualizeGO);
            }

            visualizeGO.SetActive(true);

            visualizeGO.transform.position = position;
            visualizeGO.transform.localScale = scale;
            visualizeGO.transform.rotation = rotation;

            if (Manager.GetIndex("Hidden on Camera").enabled)
                visualizeGO.layer = 19;

            Renderer visualizeRenderer = visualizeGO.GetComponent<Renderer>();
            Color clr = color;
            clr.a = alpha;
            visualizeRenderer.material.shader = GameObj.FindShader("GUI/Text Shader");
            visualizeRenderer.material.color = clr;
        }

        public static void ToggleSnow(bool enable)
        {
            GameObject snowObject = GetObject("Environment Objects/LocalObjects_Prefab/Forest/Environment/WeatherDayNight").transform.Find("snow").gameObject;
            snowObject.SetActive(enable);
            snowObject.transform.position += Vector3.one * (enable ? 0.001f : -0.001f);
            snowObject.GetComponent<TimeOfDayDependentAudio>().enabled = !enable;
            snowObject.transform.Find("snow partic").gameObject.SetActive(enable);
        }

        public static void WeatherChange(bool rain)
        {
            for (int i = 0; i < ManagerRegistry.BetterDayNightManager.weatherCycle.Length; i++)
                ManagerRegistry.BetterDayNightManager.weatherCycle[i] = rain ? BetterDayNightManager.WeatherType.Raining : BetterDayNightManager.WeatherType.None;
        }

        public static void DisableFog() =>
            ManagerRegistry.ZoneShaderSettings.SetGroundFogValue(Color.clear, 0f, 0f, 0f);

        public static void EnableFog() =>
            ManagerRegistry.ZoneShaderSettings.SetGroundFogValue(new Color(0.9569f, 0.6941f, 0.502f, 0.1216f), 40f, 10f, 40f);

        public static void DisableAmbience()
        {
            foreach (TimeOfDayDependentAudio ambientObject in GetAllType<TimeOfDayDependentAudio>())
            {
                if (ambientObject.currentVolume != 0 && !ambientObjects.ContainsKey(ambientObject))
                {
                    ambientObjects.Add(ambientObject, ambientObject.currentVolume);
                    ambientObject.currentVolume = 0f;
                }
            }
        }

        public static void EnableAmbience()
        {
            foreach (KeyValuePair<TimeOfDayDependentAudio, float> pair in ambientObjects)
                pair.Key.currentVolume = pair.Value;

            ambientObjects.Clear();
        }

        public static void ResetFog() =>
            ManagerRegistry.ZoneShaderSettings.CopySettings(ZoneShaderSettings.defaultsInstance);

        private static LightingDriver lightingDriver;

        public static void EnableShaders()
        {
            if (lightingDriver == null)
            {
                GameObject lightingObject = new GameObject("Lighting_Driver");
                Object.DontDestroyOnLoad(lightingObject);
                lightingDriver = lightingObject.AddComponent<LightingDriver>();
            }
        }

        public static void DisableShaders()
        {
            if (lightingDriver != null)
                Object.Destroy(lightingDriver.gameObject);

            lightingDriver = null;
        }

        public static void ApplyLightingBounce(int value)
        {
            LightingDriver.Bounce = value * 0.05f;
            LightingDriver.ApplySettings();
        }

        public static void ApplyLightingReflection(int value)
        {
            LightingDriver.Reflection = value * 0.05f;
            LightingDriver.ApplySettings();
        }

        public static void ApplyLightingSteps(int value)
        {
            LightingDriver.Steps = value;
            LightingDriver.ApplySettings();
        }

        public static void ApplyLightingAperture(int value)
        {
            LightingDriver.Blur = value * 0.5f;
            LightingDriver.ApplySettings();
        }

        public static void ApplyLightingFocus(int value)
        {
            LightingDriver.Focus = value * 0.1f;
            LightingDriver.ApplySettings();
        }

        public static void ApplyLightingExposure(int value)
        {
            LightingDriver.Exposure = (value - 100) * 0.02f;
            LightingDriver.ApplySettings();
        }

        public static void ApplyLightingSaturation(int value)
        {
            LightingDriver.Saturation = value * 0.01f;
            LightingDriver.ApplySettings();
        }

        public static void ApplyLightingFinish(int value)
        {
            LightingDriver.ReferenceFinish = value * 0.01f;
            LightingDriver.ApplySettings();
        }

        public static void ApplyLightingShadowStrength(int value)
        {
            LightingDriver.ShadowStrength = value * 0.01f;
            LightingDriver.ApplySettings();
        }

        public static void ApplyLightingShadowWidth(int value)
        {
            LightingDriver.ShadowWidth = value * 0.01f;
            LightingDriver.ApplySettings();
        }

        public static void ApplyLightingView(int value)
        {
            LightingDriver.ViewMode = Mathf.Clamp(value, LightingDriver.ViewDesktop, LightingDriver.ViewCombined);
        }

        private static WetWorldDriver wetWorldDriver;
        public static void EnableWetWorld() =>
            wetWorldDriver = new GameObject("WetWorld_Driver").AddComponent<WetWorldDriver>();

        public static void DisableWetWorld()
        {
            if (wetWorldDriver != null)
                Object.Destroy(wetWorldDriver.gameObject);

            wetWorldDriver = null;
        }

        private static RigGlowDriver rigGlowDriver;
        public static void EnableRigGlow() =>
            rigGlowDriver = new GameObject("RigGlow_Driver").AddComponent<RigGlowDriver>();

        public static void DisableRigGlow()
        {
            if (rigGlowDriver != null)
                Object.Destroy(rigGlowDriver.gameObject);

            rigGlowDriver = null;
        }

        private static RayTracingDriver rayTracingDriver;
        public static void EnableRayTracing() =>
            rayTracingDriver = new GameObject("RayTracing_Driver").AddComponent<RayTracingDriver>();

        public static void DisableRayTracing()
        {
            if (rayTracingDriver != null)
                Object.Destroy(rayTracingDriver.gameObject);

            rayTracingDriver = null;
        }

        private static OGTexturesDriver ogTexturesDriver;
        public static void EnableOGTextures() =>
            ogTexturesDriver = new GameObject("OGTextures_Driver").AddComponent<OGTexturesDriver>();

        public static void DisableOGTextures()
        {
            if (ogTexturesDriver != null)
                Object.Destroy(ogTexturesDriver.gameObject);

            ogTexturesDriver = null;
        }

        public static void SpawnLightning() =>
            ManagerRegistry.LightningManager.DoLightningStrike();

        public static float GetTimeUntilNextLightningStrike()
        {
            if (ManagerRegistry.LightningManager.lightningTimestampsRealtime == null ||
                ManagerRegistry.LightningManager.lightningTimestampsRealtime.Count == 0 ||
                ManagerRegistry.LightningManager.nextLightningTimestampIndex < 0 ||
                ManagerRegistry.LightningManager.nextLightningTimestampIndex >= ManagerRegistry.LightningManager.lightningTimestampsRealtime.Count)
                return -1f;

            float nextStrikeTime = ManagerRegistry.LightningManager.lightningTimestampsRealtime[ManagerRegistry.LightningManager.nextLightningTimestampIndex];
            float timeUntilStrike = nextStrikeTime - Time.realtimeSinceStartup;

            return timeUntilStrike < 0f ? 0f : timeUntilStrike;
        }

        public static void StrikeTimeOverlay()
        {
            float timeUntilStrike = GetTimeUntilNextLightningStrike();
            if (timeUntilStrike < 0f)
            {
                Notifications.information.Remove("Lightning");
                return;
            }
            Notifications.information["Lightning"] = $"{timeUntilStrike:F1}s";
        }

        // One buffer reused by the entity ESP mods, so they do not allocate a new list every frame
        private static readonly List<GameEntity> entityBuffer = new List<GameEntity>();

        private static List<GameEntity> FilterEntities(IEnumerable<GameEntity> source, Func<GameEntity, bool> match)
        {
            entityBuffer.Clear();
            foreach (GameEntity entity in source)
                if (entity != null && match(entity))
                    entityBuffer.Add(entity);

            return entityBuffer;
        }

        public static void CoreESP()
        {
            if (!Networking.InRoom)
                return;

            Color coreESPColor = ThemedColor(new Color(0.41f, 0.05f, 0.70f));

            int coreType = Fun.ObjectByName["GhostReactorCollectibleCore"];
            List<GameEntity> cores = FilterEntities(ManagerRegistry.GameEntityManager.entities, entity => entity.typeId == coreType);
            if (cores.Count <= 0)
                return;

            for (int i = 0; i < cores.Count; i++)
            {
                Transform corePosition = cores[i].transform;
                Visualize(PrimitiveType.Sphere, corePosition.position, corePosition.rotation, corePosition.lossyScale, coreESPColor, i + 29875, coreESPColor.a);
            }
        }

        public static void CritterESP()
        {
            if (!Networking.InRoom)
                return;

            Color critterESPColor = ThemedColor(Color.green);

            List<CrittersPawn> actors = ManagerRegistry.CrittersManager.crittersPawns;
            if (actors.Count <= 0)
                return;

            for (int i = 0; i < actors.Count; i++)
            {
                Transform transform = actors[i].transform;
                Visualize(PrimitiveType.Sphere, transform.position, transform.rotation, transform.lossyScale, critterESPColor, i - 192398, critterESPColor.a);
            }
        }

        public static void CreatureESP()
        {
            if (!Networking.InRoom)
                return;

            Color critterESPColor = ThemedColor(Color.green);

            ThrowableBug[] bugs = GetAllType<ThrowableBug>();
            if (bugs.Length <= 0)
                return;

            for (int i = 0; i < bugs.Length; i++)
            {
                Transform transform = bugs[i].transform;
                Visualize(PrimitiveType.Sphere, transform.position, transform.rotation, transform.lossyScale, critterESPColor, i - 201782, critterESPColor.a);
            }

            int index = 0;
            foreach (CrittersPawn critter in ManagerRegistry.CrittersManager.crittersPawns.Where(critter => critter != null))
            {
                Visualize(PrimitiveType.Sphere, critter.transform.position, critter.transform.rotation, critter.transform.lossyScale, critterESPColor, index - 201882, critterESPColor.a);
                index++;
            }

            index = 0;
            foreach (TransferrableBall ball in GetAllType<TransferrableBall>())
            {
                Visualize(PrimitiveType.Sphere, ball.transform.position, ball.transform.rotation, ball.transform.lossyScale, critterESPColor, index - 201982, critterESPColor.a);
                index++;
            }
        }

        public static void EnemyESP()
        {
            if (!Networking.InRoom)
                return;

            Color coreESPColor = ThemedColor(new Color(0.41f, 0.05f, 0.70f));

            List<GameEntity> enemies = FilterEntities(ManagerRegistry.GameEntityManager.entities, entity => entity.gameObject.name.IndexOf("enemy", StringComparison.OrdinalIgnoreCase) >= 0);
            if (enemies.Count <= 0)
                return;

            for (int i = 0; i < enemies.Count; i++)
            {
                Transform enemy = enemies[i].transform;
                Visualize(PrimitiveType.Sphere, enemy.position, enemy.rotation, enemy.lossyScale, coreESPColor, i + 451980, coreESPColor.a);
            }
        }

        public static void LucyESP()
        {
            if (!Networking.InRoom)
                return;

            HalloweenGhostChaser lucy = Overpowered.Lucy;
            if (lucy == null)
                return;

            Color lucyColor = ThemedColor(lucy.isSummoned ? new Color(0.75f, 0.1f, 0.1f) : new Color(0.6f, 0.8f, 1f));
            Visualize(PrimitiveType.Sphere, lucy.transform.position, lucy.transform.rotation, Vector3.one * 0.75f, lucyColor, 778293, lucyColor.a);
        }

        public static void LucyOverlay()
        {
            HalloweenGhostChaser lucy = Overpowered.Lucy;
            if (lucy == null)
            {
                DisableLucyOverlay();
                return;
            }

            string state = lucy.currentState switch
            {
                HalloweenGhostChaser.ChaseState.Dormant => "Dormant",
                HalloweenGhostChaser.ChaseState.InitialRise => "Rising",
                HalloweenGhostChaser.ChaseState.Gong => "Gong",
                HalloweenGhostChaser.ChaseState.Chasing => "Chasing",
                HalloweenGhostChaser.ChaseState.Grabbing => "Grabbing",
                _ => "Unknown"
            };

            Notifications.information["Lucy"] = $"{state} | {lucy.currentSpeed:F1}m/s | {lucy.targetPlayer?.NickName ?? "Nobody"}";
        }

        public static void DisableLucyOverlay() =>
            Notifications.information.Remove("Lucy");

        public static void ResourceESP()
        {
            if (!Networking.InRoom)
                return;

            Color coreESPColor = ThemedColor(Color.green);

            List<GameEntity> resources = FilterEntities(ManagerRegistry.GameEntityManager.entities, entity => entity.gameObject.name.Contains("Resource"));
            if (resources.Count <= 0)
                return;

            for (int i = 0; i < resources.Count; i++)
            {
                Transform resource = resources[i].transform;
                Visualize(PrimitiveType.Sphere, resource.position, resource.rotation, resource.lossyScale, coreESPColor, i + 451961280, coreESPColor.a);
            }
        }
        private static readonly string[] LogMethods = { "Log", "LogError", "LogException", "LogWarning", "LogFormat", "LogErrorFormat", "LogWarningFormat" };
        private static HarmonyLib.Harmony fpsBoostPatches;
        private static Action fpsBoostRestore;
        private static readonly Dictionary<string, GameObject> findCache = new Dictionary<string, GameObject>();
        private static Action<Transform, Transform> setParent;

        private static readonly List<Camera> boostCameras = new List<Camera>();
        private static readonly List<ParticleSystem> boostParticles = new List<ParticleSystem>();
        private static readonly List<Renderer> boostParticleRenderers = new List<Renderer>();
        private static readonly Dictionary<Animator, AnimatorCullingMode> boostAnimators = new Dictionary<Animator, AnimatorCullingMode>();
        private static readonly List<Renderer> boostCosmetics = new List<Renderer>();
        private static readonly List<Renderer> boostRendererBuffer = new List<Renderer>();
        private static float boostSceneSweep;
        private static float boostCosmeticSweep;

        public static void UpdateFPSBoost()
        {
            if (Time.unscaledTime > boostCosmeticSweep)
            {
                boostCosmeticSweep = Time.unscaledTime + 0.5f;
                HideFarCosmetics();
            }

            if (Time.unscaledTime > boostSceneSweep)
            {
                boostSceneSweep = float.MaxValue;
                SweepScene();
            }
        }

        // The new zone's objects are still loading when the event fires
        private static void OnBoostZoneChange(ZoneData[] zones) =>
            boostSceneSweep = Time.unscaledTime + 3f;

        private static void HideFarCosmetics()
        {
            ShowRenderers(boostCosmetics);

            Vector3 head = GorillaTagger.Instance.headCollider.transform.position;
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig == null || rig.isLocal || !rig.initializedCosmetics || (rig.transform.position - head).sqrMagnitude < 15f * 15f)
                    continue;

                foreach (GameObject cosmetic in rig.cosmetics.Concat(rig.overrideCosmetics))
                {
                    if (cosmetic == null || !cosmetic.activeInHierarchy)
                        continue;

                    cosmetic.GetComponentsInChildren(true, boostRendererBuffer);
                    foreach (Renderer renderer in boostRendererBuffer)
                    {
                        renderer.forceRenderingOff = true;
                        boostCosmetics.Add(renderer);
                    }
                }
            }
        }

        private static void ShowRenderers(List<Renderer> renderers)
        {
            foreach (Renderer renderer in renderers)
            {
                if (renderer != null)
                    renderer.forceRenderingOff = false;
            }

            renderers.Clear();
        }

        private static void SweepScene()
        {
            // Root cameras are skipped so the menu's own preview and spectate cameras keep working
            foreach (Camera camera in Camera.allCameras)
            {
                if (camera.targetTexture == null || camera.transform.parent == null)
                    continue;

                camera.enabled = false;
                boostCameras.Add(camera);
            }

            foreach (ParticleSystem particles in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                if (particles.isPlaying)
                {
                    particles.Pause(false);
                    boostParticles.Add(particles);
                }

                if (particles.TryGetComponent(out ParticleSystemRenderer renderer) && !renderer.forceRenderingOff)
                {
                    renderer.forceRenderingOff = true;
                    boostParticleRenderers.Add(renderer);
                }
            }

            foreach (Animator animator in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))
            {
                // Animators that move colliders are left alone, or doors and platforms would stop off screen
                if (boostAnimators.ContainsKey(animator) || animator.cullingMode != AnimatorCullingMode.AlwaysAnimate || animator.GetComponentInChildren<Collider>(true) != null)
                    continue;

                boostAnimators[animator] = animator.cullingMode;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
        }

        private static void RestoreSweeps()
        {
            foreach (Camera camera in boostCameras)
            {
                if (camera != null)
                    camera.enabled = true;
            }

            foreach (ParticleSystem particles in boostParticles)
            {
                if (particles != null && particles.isPaused)
                    particles.Play(false);
            }

            foreach (var pair in boostAnimators)
            {
                if (pair.Key != null)
                    pair.Key.cullingMode = pair.Value;
            }

            ShowRenderers(boostParticleRenderers);
            ShowRenderers(boostCosmetics);

            boostCameras.Clear();
            boostParticles.Clear();
            boostAnimators.Clear();
            boostSceneSweep = 0f;
            boostCosmeticSweep = 0f;
        }

        public static void EnableFPSBoost()
        {
            DisableFPSBoost();

            fpsBoostPatches = new HarmonyLib.Harmony($"{PluginInfo.GUID}.fpsboost");
            setParent ??= AccessTools.MethodDelegate<Action<Transform, Transform>>(AccessTools.PropertySetter(typeof(Transform), "parentInternal"));

            foreach (System.Reflection.MethodInfo method in AccessTools.GetDeclaredMethods(typeof(Debug)))
                if (LogMethods.Contains(method.Name)
                    && method.GetParameters().All(parameter => parameter.ParameterType != typeof(LogType)))
                    Boost(method, nameof(SkipLog));

            Boost(AccessTools.Method(typeof(GameObject), "Find", new[] { typeof(string) }), nameof(FindPrefix), nameof(FindPostfix));
            Boost(AccessTools.Method(typeof(TextGenerator), "ValidatedSettings"), nameof(ValidatedSettingsPrefix));
            Boost(AccessTools.PropertySetter(typeof(Transform), "parent"), nameof(ParentPrefix));

            ApplyFPSBoostSettings();
            ZoneManagement.OnZoneChange += OnBoostZoneChange;
        }

        public static void DisableFPSBoost()
        {
            fpsBoostPatches?.UnpatchSelf();
            fpsBoostPatches = null;
            findCache.Clear();
            ZoneManagement.OnZoneChange -= OnBoostZoneChange;
            RestoreSweeps();

            fpsBoostRestore?.Invoke();
            fpsBoostRestore = null;
        }

        private static void Boost(System.Reflection.MethodBase original, string prefix, string postfix = null)
        {
            try
            {
                fpsBoostPatches.Patch(original,
                    new HarmonyMethod(typeof(Visual), prefix) { priority = Priority.First },
                    postfix == null ? null : new HarmonyMethod(typeof(Visual), postfix));
            }
            catch (Exception e) { Logs.LogError($"FPS Boost could not patch {original?.Name ?? prefix}: {e.Message}"); }
        }

        private static void ApplyFPSBoostSettings()
        {
            int frameRate = Application.targetFrameRate, level = QualitySettings.GetQualityLevel(), antiAliasing = QualitySettings.antiAliasing;
            int particles = QualitySettings.particleRaycastBudget, pixelLights = QualitySettings.pixelLightCount, maximumLod = QualitySettings.maximumLODLevel;
            UnityEngine.ShadowQuality shadows = QualitySettings.shadows;
            AnisotropicFiltering filtering = QualitySettings.anisotropicFiltering;
            bool reflections = QualitySettings.realtimeReflectionProbes, crossFade = QualitySettings.enableLODCrossFade;
            float lodBias = QualitySettings.lodBias;

            fpsBoostRestore = () =>
            {
                Application.targetFrameRate = frameRate;
                QualitySettings.SetQualityLevel(level);
                QualitySettings.antiAliasing = antiAliasing;
                QualitySettings.shadows = shadows;
                QualitySettings.particleRaycastBudget = particles;
                QualitySettings.pixelLightCount = pixelLights;
                QualitySettings.anisotropicFiltering = filtering;
                QualitySettings.realtimeReflectionProbes = reflections;
                QualitySettings.lodBias = lodBias;
                QualitySettings.enableLODCrossFade = crossFade;
                QualitySettings.maximumLODLevel = maximumLod;
            };

            Application.targetFrameRate = -1;
            QualitySettings.SetQualityLevel(1);
            QualitySettings.antiAliasing = 0;
            QualitySettings.shadows = UnityEngine.ShadowQuality.Disable;
            QualitySettings.particleRaycastBudget = 0;
            QualitySettings.pixelLightCount = 0;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
            QualitySettings.realtimeReflectionProbes = false;
            QualitySettings.lodBias = 0f;
            QualitySettings.enableLODCrossFade = false;
            QualitySettings.maximumLODLevel = 0;

            foreach (Camera camera in Camera.allCameras)
            {
                bool msaa = camera.allowMSAA, hdr = camera.allowHDR;
                float farClip = camera.farClipPlane, focus = camera.focusDistance;
                UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
                bool postProcessing = data.renderPostProcessing;
                fpsBoostRestore += () =>
                {
                    if (camera == null)
                        return;

                    camera.allowMSAA = msaa;
                    camera.allowHDR = hdr;
                    camera.farClipPlane = farClip;
                    camera.focusDistance = focus;
                    data.renderPostProcessing = postProcessing;
                };

                camera.allowMSAA = false;
                camera.allowHDR = false;
                camera.farClipPlane = 50f;
                camera.focusDistance = 1f;
                data.renderPostProcessing = false;
            }

            float eyeScale = UnityEngine.XR.XRSettings.eyeTextureResolutionScale;
            fpsBoostRestore += () => UnityEngine.XR.XRSettings.eyeTextureResolutionScale = eyeScale;
            UnityEngine.XR.XRSettings.eyeTextureResolutionScale = 0.8f;

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)
            {
                int samples = pipeline.msaaSampleCount;
                bool pipelineHdr = pipeline.supportsHDR, depth = pipeline.supportsCameraDepthTexture, opaque = pipeline.supportsCameraOpaqueTexture;
                float shadowDistance = pipeline.shadowDistance;
                fpsBoostRestore += () =>
                {
                    pipeline.msaaSampleCount = samples;
                    pipeline.supportsHDR = pipelineHdr;
                    pipeline.supportsCameraDepthTexture = depth;
                    pipeline.supportsCameraOpaqueTexture = opaque;
                    pipeline.shadowDistance = shadowDistance;
                };

                pipeline.msaaSampleCount = 1;
                pipeline.supportsHDR = false;
                pipeline.supportsCameraDepthTexture = false;
                pipeline.supportsCameraOpaqueTexture = false;
                pipeline.shadowDistance = 0f;
            }

            Camera shoulder = GorillaTagger.Instance.thirdPersonCamera.GetComponentInChildren<Camera>(true);
            if (shoulder == null || !shoulder.enabled)
                return;

            if (UnityEngine.XR.XRSettings.isDeviceActive)
            {
                shoulder.enabled = false;
                fpsBoostRestore += () =>
                {
                    if (shoulder != null)
                        shoulder.enabled = true;
                };
                return;
            }

            // The VR camera has to stay enabled or Camera.main goes null, so it draws nothing and draws first
            Camera headset = GorillaTagger.Instance.mainCamera.GetComponent<Camera>();
            if (headset == null || headset == shoulder)
                return;

            int mask = headset.cullingMask;
            CameraClearFlags clearFlags = headset.clearFlags;
            float order = headset.depth;
            fpsBoostRestore += () =>
            {
                if (headset == null)
                    return;

                headset.cullingMask = mask;
                headset.clearFlags = clearFlags;
                headset.depth = order;
            };

            headset.cullingMask = 0;
            headset.clearFlags = CameraClearFlags.SolidColor;
            headset.depth = shoulder.depth - 1f;
        }

        private static bool SkipLog() => false;

        private static bool FindPrefix(string name, ref GameObject __result)
        {
            if (!findCache.TryGetValue(name, out GameObject cached) || cached == null || !cached.activeInHierarchy)
                return true;

            __result = cached;
            return false;
        }

        private static void FindPostfix(string name, GameObject __result)
        {
            if (__result == null)
                return;

            if (findCache.Count >= 512)
                findCache.Clear();
            findCache[name] = __result;
        }

        private static bool ValidatedSettingsPrefix(TextGenerationSettings settings, ref TextGenerationSettings __result)
        {
            if (settings.font == null || !settings.font.dynamic)
            {
                if (settings.fontSize != 0 || settings.fontStyle > FontStyle.Normal)
                {
                    settings.fontSize = 0;
                    settings.fontStyle = FontStyle.Normal;
                }

                if (settings.resizeTextForBestFit)
                    settings.resizeTextForBestFit = settings.font != null;
            }

            __result = settings;
            return false;
        }

        private static bool ParentPrefix(Transform __instance, Transform value)
        {
            setParent(__instance, value);
            return false;
        }

        public static void SetFullbrightStatus(bool fullBright)
        {
            if (fullBright)
            {
                BrightenLightmaps();

                if (Time.time < fullbrightDelay)
                    return;

                fullbrightDelay = Time.time + 0.5f;

                foreach (GameLightingManager lightingManager in GetAllType<GameLightingManager>())
                {
                    if (lightingManager == null)
                        continue;

                    if (!fullbrightManagers.ContainsKey(lightingManager))
                        fullbrightManagers[lightingManager] = lightingManager.customVertexLightingEnabled;

                    lightingManager.SetCustomDynamicLightingEnabled(false);
                }
            }
            else
            {
                foreach (KeyValuePair<GameLightingManager, bool> pair in fullbrightManagers)
                {
                    if (pair.Key != null && pair.Value)
                        pair.Key.SetCustomDynamicLightingEnabled(true);
                }

                fullbrightManagers.Clear();
                fullbrightDelay = 0f;
                RestoreLightmaps();
            }
        }

        private static readonly Dictionary<int, (Texture2D color, Texture2D direction)> fullbrightLightmaps = new Dictionary<int, (Texture2D, Texture2D)>();

        // The day/night cycle blends two lightmap sets and keeps the second one in lightmapDir, so both are replaced.
        private static void BrightenLightmaps()
        {
            LightmapData[] lightmaps = LightmapSettings.lightmaps;
            Texture2D white = Texture2D.whiteTexture;
            bool changed = false;

            for (int i = 0; i < lightmaps.Length; i++)
            {
                LightmapData data = lightmaps[i];
                if (data.lightmapColor == white)
                    continue;

                fullbrightLightmaps[i] = (data.lightmapColor, data.lightmapDir);
                data.lightmapColor = white;
                if (data.lightmapDir != null)
                    data.lightmapDir = white;
                changed = true;
            }

            if (changed)
                LightmapSettings.lightmaps = lightmaps;
        }

        private static void RestoreLightmaps()
        {
            LightmapData[] lightmaps = LightmapSettings.lightmaps;
            foreach (KeyValuePair<int, (Texture2D color, Texture2D direction)> pair in fullbrightLightmaps)
            {
                if (pair.Key >= lightmaps.Length || lightmaps[pair.Key].lightmapColor != Texture2D.whiteTexture)
                    continue;

                lightmaps[pair.Key].lightmapColor = pair.Value.color;
                lightmaps[pair.Key].lightmapDir = pair.Value.direction;
            }

            LightmapSettings.lightmaps = lightmaps;
            fullbrightLightmaps.Clear();

            if (BetterDayNightManager.instance != null)
                BetterDayNightManager.instance.RequestRepopulateLightmaps();
        }
        private static bool timeFrozen;
        private static bool lastFreezeTrigger;
        public static int timeFreezeHand;
        public static readonly string[] TimeFreezeHandNames = { "Right", "Left" };
        public static void ApplyTimeFreezeHand(int index) => timeFreezeHand = index;
        private static readonly List<VRRig> frozenRigs = new List<VRRig>();
        private static readonly Dictionary<VRRig, float> freezeTagDelay = new Dictionary<VRRig, float>();

        public static bool IsFrozenByTimeFreeze(VRRig rig) =>
            timeFrozen && rig != null && frozenRigs.Contains(rig);

        public static void TimeFreeze()
        {
            bool trigger = (timeFreezeHand == 0 ? rightTrigger : leftTrigger) > 0.5f;
            if (trigger && !lastFreezeTrigger)
                SetTimeFreeze(!timeFrozen);
            lastFreezeTrigger = trigger;

            if (!timeFrozen)
                return;

            if (!Networking.InRoom)
            {
                SetTimeFreeze(false);
                return;
            }

            ApplyGreyZone(true);
            frozenRigs.RemoveAll(rig => rig == null || !Players.ActiveRigs.Contains(rig));

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig == null || rig.IsLocal() || frozenRigs.Contains(rig))
                    continue;

                rig.enabled = false;
                frozenRigs.Add(rig);
            }

            if (!References.LocalRig.IsTagged())
                return;

            foreach (VRRig rig in frozenRigs.ToArray())
            {
                if (Vector3.Distance(References.LeftHand.position, rig.headMesh.transform.position) < 0.45f ||
                    Vector3.Distance(References.RightHand.position, rig.headMesh.transform.position) < 0.45f)
                    TimeFreezeTagFrozen(rig);
            }
        }

        public static void TimeFreezeTagFrozen(VRRig rig)
        {
            if (!IsFrozenByTimeFreeze(rig) || rig.IsTagged() || !References.LocalRig.IsTagged())
                return;

            if (freezeTagDelay.TryGetValue(rig, out float next) && Time.time < next)
                return;

            freezeTagDelay[rig] = Time.time + 0.5f;

            if (PhotonNetwork.IsMasterClient)
                AddInfected(rig.GetPlayer());
            else
                Coroutines.instance.StartCoroutine(FreezeTagRoutine(rig));
        }

        private static IEnumerator FreezeTagRoutine(VRRig rig)
        {
            rig.enabled = true;

            for (int i = 0; i < 5; i++)
                yield return null;

            if (rig != null && !rig.IsTagged())
                yield return Gamemode.Tag.InstantTagCoroutine(rig);

            if (timeFrozen && rig != null && frozenRigs.Contains(rig))
                rig.enabled = false;
        }

        private static void SetTimeFreeze(bool active)
        {
            timeFrozen = active;

            if (!active)
            {
                foreach (VRRig rig in frozenRigs)
                {
                    if (rig != null && Players.ActiveRigs.Contains(rig))
                        rig.enabled = true;
                }

                frozenRigs.Clear();
                freezeTagDelay.Clear();
            }

            ApplyGreyZone(active);
        }

        private static void ApplyGreyZone(bool active)
        {
            GreyZoneManager manager = ManagerRegistry.GreyZoneManager;
            if (manager == null)
                return;

            if (active)
            {
                manager.greyZoneActive = true;
                manager.photonConnectedDuringActivation = Networking.InRoom;
                manager.greyZoneActivationTime = Networking.InRoom ? PhotonNetwork.Time : Time.time;
            }
            else
            {
                manager.greyZoneActive = false;
                manager.ForceStopGreyZone();
            }
        }

        public static void DisableTimeFreeze()
        {
            SetTimeFreeze(false);
            lastFreezeTrigger = false;
        }

        public static void RemoveBlindfold()
        {
            if (Networking.InRoom && Time.time > removeBlindfoldDelay)
            {
                removeBlindfoldDelay = Time.time + 0.5f;
                GameObject mainCamera = GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/Main Camera");
                int childCount = mainCamera.transform.childCount;
                for (int i = 0; i < childCount; i++)
                {
                    GameObject v = mainCamera.transform.GetChild(i).gameObject;
                    if (v.name == "PropHunt_Blindfold_ForCameras_Prefab(Clone)")
                        Object.Destroy(v);
                }
            }
        }

        public static void LeaderboardInfo()
        {
            foreach (GorillaScoreBoard scoreboard in GorillaScoreboardTotalUpdater.allScoreboards)
            {
                scoreboard.boardText.richText = true;
                scoreboard.boardText.spriteAsset ??= InfoSprites;
            }
        }

        public static void InstantiateWatch()
        {
            GameObject mainwatch = References.LocalRig.transform.Find("rig/hand.L/huntcomputer (1)").gameObject;
            GameObject watch = Object.Instantiate(mainwatch,
                rightHand ? References.LocalRig.transform.Find("rig/hand.R").transform
                          : References.LocalRig.transform.Find("rig/hand.L").transform, false);

            Object.DestroyImmediate(watch.GetComponent<GorillaHuntComputer>());

            Transform anchor = watch.transform.Find("HuntWatch_ScreenLocal/Canvas/Anchor");
            anchor.Find("Hat").gameObject.SetActive(false);
            anchor.Find("Face").gameObject.SetActive(false);
            anchor.Find("Material").gameObject.SetActive(false);
            anchor.Find("Right Hand").gameObject.SetActive(false);
            anchor.Find("Left Hand").gameObject.SetActive(false);

            GameObject shell = watch.transform.Find("HuntWatch_ScreenLocal").gameObject;

            if (rightHand)
            {
                shell.transform.localRotation = Quaternion.Euler(0f, 140f, 0f);
                shell.transform.parent.localPosition += new Vector3(0.025f, 0f, 0f);
                shell.transform.localPosition += new Vector3(0.025f, 0f, -0.035f);
            }

            GameObject textObject = anchor.Find("Text").gameObject;
            Object.DestroyImmediate(textObject.GetComponent<Text>());

            TextMeshProUGUI tmp = textObject.AddComponent<TextMeshProUGUI>();
            tmp.SafeSetFont(activeFont);
            tmp.SafeSetFontStyle(activeFontStyle);
            tmp.SafeSetFontSize(10);
            tmp.SafeSetWrappingMode(TextWrappingModes.Normal);
            tmp.SafeSetOverflowMode(TextOverflowModes.Truncate);

            Watches.Add(new WatchInfo
            {
                gameObject = watch,
                text = tmp,
                shell = shell,
                indicator = anchor.Find("Left Hand").gameObject.GetComponent<Image>()
            });
        }

        public static void WatchOn() =>
            Watches[1].gameObject.SetActive(true);
        private static bool watchTextMissingLogged;

        public static void WatchStep()
        {
            if (Watches.Count < 2)
                return;

            TextMeshProUGUI tmp = Watches[1].text;

            if (tmp)
            {
                bool defaultWatch = !infoWatchMenuName && !infoWatchTime && !infoWatchClip && !infoWatchFPS && !infoWatchCode;

                string watchText = "";

                if (infoWatchMenuName || defaultWatch)
                    watchText = (doCustomName ? NoRichtextTags(Frontend.Core.FormatMenuName(customMenuName)) : "ii's Stupid Menu²") + "\n<color=grey>";
                else if (!infoWatchMenuName && !defaultWatch)
                    watchText = "<color=grey>";

                if (infoWatchFPS || defaultWatch)
                    watchText += lastDeltaTime + " FPS\n";

                if (infoWatchTime || defaultWatch)
                    watchText += DateTime.Now.ToString("hh:mm tt") + "\n";

                if (infoWatchCode)
                    watchText += (Networking.InRoom ? PhotonNetwork.CurrentRoom.Name : "Not in room") + "\n";

                if (infoWatchClip)
                {
                    string clip = GUIUtility.systemCopyBuffer;
                    watchText += "Clip: " + (clip.Length > 20 ? clip[..20] : clip) + "\n";
                }

                watchText += "</color>";
                tmp.SafeSetText(lowercaseMode ? watchText.ToLower() : uppercaseMode ? watchText.ToUpper() : watchText);
            }
            else if (!watchTextMissingLogged)
            {
                watchTextMissingLogged = true;
                Logs.LogError("Watch text component not found");
            }
        }

        public static void WatchOff() =>
             Watches[1].gameObject.SetActive(false);
        public static void DoCustomSkyboxColor()
        {
            GameObject sky = GetObject("Environment Objects/LocalObjects_Prefab/Standard Sky");
            oldSkyMat = sky.GetComponent<Renderer>().material;
        }

        public static void CustomSkyboxColor() =>
            GetObject("Environment Objects/LocalObjects_Prefab/Standard Sky").GetComponent<Renderer>().material = CustomBoards.BoardMaterial;

        public static void UnCustomSkyboxColor()
        {
            GameObject sky = GetObject("Environment Objects/LocalObjects_Prefab/Standard Sky");
            sky.GetComponent<Renderer>().material = oldSkyMat;
        }
        public static void DrawGun()
        {
            GunLibrary.Aim(GunData =>
            {
                GameObject NewPointer = GunData.NewPointer;

                if (trailRenderer == null)
                {
                    GameObject trailHolder = new GameObject("iiMenu_DrawGunTrail");

                    trailRenderer = trailHolder.AddComponent<TrailRenderer>();
                    trailRenderer.startWidth = 0.1f;
                    trailRenderer.endWidth = 0.1f;

                    trailRenderer.minVertexDistance = 0.05f;

                    trailRenderer.material.shader = GameObj.FindShader("GUI/Text Shader");
                    trailRenderer.time = float.PositiveInfinity;

                    trailRenderer.startColor = Color.black;
                    trailRenderer.endColor = Color.black;

                    if (smoothLines)
                    {
                        trailRenderer.numCapVertices = 10;
                        trailRenderer.numCornerVertices = 5;
                    }
                }

                trailRenderer.emitting = GetGunInput(true);
                trailRenderer.gameObject.transform.position = NewPointer.transform.position;
            }, new GunLibrary.GunSettings { layerMask = References.Player.locomotionEnabledLayers });
        }

        public static void DisableDrawGun()
        {
            if (trailRenderer != null)
                Object.Destroy(trailRenderer.gameObject);

            trailRenderer = null;
        }

        public static void OnHandTapGamesenseRing(VRRig rig, Vector3 position)
        {
            if (rig.isLocal)
                return;

            if (Vector3.Distance(References.BodyCollider.transform.position, position) > 20f)
                return;

            bool fmt = Manager.GetIndex("Follow Menu Theme").enabled;
            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;
            bool tt = TransparentVisuals;

            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(cube.GetComponent<Collider>());
            if (hoc) cube.layer = 19;

            if (tapMat == null)
            {
                tapMat = new Material(GameObj.FindShader("Universal Render Pipeline/Unlit"));
                tapMat.SetFloat("_Surface", 1);
                tapMat.SetFloat("_Blend", 0);
                tapMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                tapMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                tapMat.SetFloat("_ZWrite", 0);
                tapMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                tapMat.renderQueue = (int)RenderQueue.Transparent;
            }

            if (tapTxt == null) tapTxt = LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/footstep.png", "footstep.png");
            if (warningTxt == null) warningTxt = LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/warning.png", "warning.png");

            Renderer renderer = cube.GetComponent<Renderer>();
            renderer.material = tapMat;
            renderer.material.mainTexture = (References.LocalRig.IsTagged() == rig.IsTagged()) ? tapTxt : warningTxt;
            if (renderer.material.mainTexture == tapTxt || renderer.material.mainTexture == warningTxt)
            {
                renderer.material.mainTextureScale = new Vector2(1f, -1f);
                renderer.material.mainTextureOffset = new Vector2(0f, 1f);
            }

            Color targetColor = rig.GetColor();
            if (fmt) targetColor = backgroundColor.GetCurrentColor();
            if (tt) targetColor = new Color(targetColor.r, targetColor.g, targetColor.b, visualAlpha);
            renderer.material.color = targetColor;

            handTaps.Add(new object[] { rig, position, Time.time, cube, targetColor });
        }

        public static void GamesenseRing()
        {
            for (int i = handTaps.Count - 1; i >= 0; i--)
            {
                object[] ringData = handTaps[i];
                Vector3 worldPos = (Vector3)ringData[1];
                float timestamp = (float)ringData[2];
                GameObject obj = (GameObject)ringData[3];
                Color baseColor = (Color)ringData[4];

                float age = Time.time - timestamp;

                if (age > 1f || obj == null)
                {
                    if (obj != null) Object.Destroy(obj);
                    handTaps.RemoveAt(i);
                    continue;
                }

                float x = Vector3.Dot((worldPos - References.MainCamera.transform.position).normalized, References.MainCamera.transform.right);
                float y = Vector3.Dot((worldPos - References.MainCamera.transform.position).normalized, References.MainCamera.transform.up);

                Vector2 dir = new Vector2(x, y);

                obj.transform.position = References.MainCamera.transform.position + References.MainCamera.transform.forward * 0.5f
                                           + (References.MainCamera.transform.right * dir.x + References.MainCamera.transform.up * dir.y) * 0.2f;
                obj.transform.rotation = Quaternion.LookRotation(obj.transform.position - References.MainCamera.transform.position, References.MainCamera.transform.up);
                obj.transform.localScale = new Vector3(0.05f, 0.05f, 0.01f);

                float alpha = Mathf.Clamp01(1f - age);
                obj.GetComponent<Renderer>().material.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
            }
        }

        public static void DisableGamesenseRing()
        {
            foreach (var ringData in handTaps)
            {
                GameObject obj = (GameObject)ringData[3];
                if (obj != null) Object.Destroy(obj);
            }

            handTaps.Clear();

            HandTaps.OnHandTap -= OnHandTapGamesenseRing;
        }
        public static void ApplyPerformanceModeVisualStep(int index)
        {
            PerformanceModeStepIndex = index;
            PerformanceModeStep = index / 10f;
        }
        public static float GetLabelDistance(bool leftHand)
        {
            if (!labelDistances.TryGetValue(leftHand, out List<int> frames))
            {
                frames = new List<int> { Time.frameCount };
                labelDistances[leftHand] = frames;
                return 0.2f;
            }

            if (frames[0] == Time.frameCount)
            {
                frames.Add(Time.frameCount);
                return 0.1f + Time.frameCount * 0.1f;
            }

            frames.Clear();
            frames.Add(Time.frameCount);
            return 0.1f + frames.Count * 0.1f;
        }

        public static void GetLabel(string codeName, bool leftHand, string text, Color color)
        {
            if (!labelDictionary.TryGetValue(codeName, out GameObject go))
            {
                go = RegisterVisual(new GameObject(codeName));
                if (Manager.GetIndex("Hidden Labels").enabled)
                    go.layer = 19;

                go.transform.localScale = Vector3.one * (0.25f * (scaleWithPlayer ? References.Player.scale : 1f));

                labelDictionary.Add(codeName, go);
            }

            go.SetActive(true);

            TextMeshPro TextMeshPro = go.GetOrAddComponent<TextMeshPro>();
            TextMeshPro.color = color;
            TextMeshPro.fontSize = 2.4f;
            TextMeshPro.SafeSetFontStyle(activeFontStyle);
            TextMeshPro.SafeSetFont(activeFont);
            TextMeshPro.alignment = TextAlignmentOptions.Center;

            TextMeshPro.SafeSetText(text);

            go.transform.position = (leftHand ? References.LeftHand : References.RightHand).position + Vector3.up * (GetLabelDistance(leftHand) * (scaleWithPlayer ? References.Player.scale : 1f));
            go.transform.LookAt(References.MainCamera.transform.position);
            go.transform.Rotate(0f, 180f, 0f);
        }
        public static void UpdatePlaytime()
        {
            Coroutines.instance.StartCoroutine(Updateplaytime());
        }
        private static IEnumerator Updateplaytime()
        {
            playtime += Time.deltaTime;

            TimeSpan time = TimeSpan.FromSeconds(playtime);
            OverallPlaytime = $"{time.Hours:D2}:{time.Minutes:D2}:{time.Seconds:D2}";
            yield return new WaitForSeconds(0.1f);
        }

        public static void ExtraRoomInfo(bool? overlapInRoom = null)
        {
            var customProps = (overlapInRoom ?? Networking.InRoom) ? ManagerRegistry.NetworkSystem.CurrentRoom?.CustomProps : null;
            if (customProps != null)
            {
                customProps.TryGetValue("platform", out var platform);
                customProps.TryGetValue("language", out var language);
                customProps.TryGetValue("mmrTier", out var mmrTier);

                Notifications.information["Language"] = language?.ToString() ?? "Unknown";
                Notifications.information["Platform"] = platform?.ToString() ?? "Unknown";
                if (mmrTier != null)
                    Notifications.information["MMR Tier"] = mmrTier.ToString();
                else
                    Notifications.information.Remove("MMR Tier");
            }
            else
            {
                Notifications.information.Remove("Language");
                Notifications.information.Remove("Platform");
                Notifications.information.Remove("MMR Tier");
            }
        }

        public static void VelocityLabel()
        {
            if (DoPerformanceCheck())
                return;

            GetLabel
            (
                "Velocity",
                false,
                $"{References.Rigidbody.linearVelocity.magnitude:F1}m/s",
                References.Rigidbody.linearVelocity.magnitude >= References.Player.maxJumpSpeed ? Color.green : Color.white
            );
        }

        private static string FormatTimer(int seconds)
        {
            int minutes = seconds / 60;
            int remainingSeconds = seconds % 60;

            string timeString = $"{minutes:D2}:{remainingSeconds:D2}";

            return timeString;
        }
        public static void TimeLabel()
        {
            if (DoPerformanceCheck())
                return;

            if (Networking.InRoom)
            {
                bool isThereTagged = InfectedList().Count > 0;

                if (isThereTagged)
                {
                    bool playerIsTagged = References.LocalRig.IsTagged();
                    switch (playerIsTagged)
                    {
                        case true when !lastWasTagged:
                            endTime = Time.time - startTime;
                            break;
                        case false when lastWasTagged:
                            startTime = Time.time;
                            break;
                    }

                    lastWasTagged = playerIsTagged;

                    GetLabel
                    (
                        "Time",
                        false,
                        FormatTimer(Mathf.FloorToInt(playerIsTagged ? endTime : Time.time - startTime)),
                        playerIsTagged ? Color.green : Color.white
                    );
                }
                else
                    startTime = Time.time;
            }
        }

        public static void PingOverlay()
        {
            VRRig masterRig = PhotonNetwork.MasterClient?.VRRig();
            if (!Networking.InRoom || PhotonNetwork.IsMasterClient || masterRig == null || !playerPing.ContainsKey(masterRig))
            {
                Notifications.information["Ping"] = PhotonNetwork.GetPing() + "ms";
                return;
            }

            Notifications.information["Ping"] = (masterRig.GetPing() + PhotonNetwork.GetPing()) + "ms";
        }

        public static void NearbyTaggerOverlay()
        {
            if (DoPerformanceCheck())
                return;
            float closest = float.MaxValue;
            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (vrrig.IsTagged() != References.LocalRig.IsTagged())
                {
                    float dist = Vector3.Distance(References.HeadCollider.transform.position, vrrig.headMesh.transform.position);
                    if (dist < closest)
                        closest = dist;
                }
            }
            if (!Mathf.Approximately(closest, float.MaxValue))
                Notifications.information["Nearby"] = $"{closest:F1}m";
            else
                Notifications.information.Remove("Nearby");
        }

        public static void InfoOverlayGun()
        {
            GunLibrary.Aim(GunData =>
            {
                RaycastHit Ray = GunData.Ray;

                if (gunLocked && lockTarget != null)
                {
                    Notifications.information["Name"] = lockTarget.GetName();
                    Notifications.information["Color"] = lockTarget.GetColor().ToRGBString();
                    Notifications.information["ID"] = lockTarget.GetPlayer().UserId;
                    Notifications.information["Platform"] = lockTarget.GetPlatform().ToString();
                    Notifications.information["Ping"] = lockTarget.GetPing().ToString();
                    Notifications.information["FPS"] = lockTarget.fps.ToString();
                    string lockTargetCreationDate = lockTarget.GetCreationDate();
                    if (lockTargetCreationDate == "Error")
                        Notifications.information.Remove("Creation Date");
                    else
                        Notifications.information["Creation Date"] = lockTargetCreationDate;
                    Notifications.information["Turn"] = $"{lockTarget.turnType.ToTitleCase()} {lockTarget.turnFactor}";
                }

                if (GetGunInput(true))
                {
                    VRRig gunTarget = Ray.collider?.GetComponentInParent<VRRig>();
                    if (gunTarget && !gunTarget.IsLocal())
                    {
                        gunLocked = true;
                        lockTarget = gunTarget;
                    }
                }
            }, new GunLibrary.GunSettings
            {
                onIdle = () =>
                {
                    if (gunLocked)
                    {
                        Notifications.information.Remove("Name");
                        Notifications.information.Remove("Color");
                        Notifications.information.Remove("ID");
                        Notifications.information.Remove("Platform");
                        Notifications.information.Remove("Ping");
                        Notifications.information.Remove("FPS");
                        Notifications.information.Remove("Creation Date");
                        Notifications.information.Remove("Turn");
                    }
                }
            });
        }

        public static void EnableDebugHUD()
        {
            DebugHudStats debugStats = References.MainCamera.transform.Find("DebugCanvas").GetComponent<DebugHudStats>();

            debugStats._builder = new StringBuilder();
            debugStats._drawCallsRecorder = ProfilerRecorder.StartNew(
                ProfilerCategory.Render,
                "Draw Calls Count"
            );
            debugStats._trisRecorder = ProfilerRecorder.StartNew(
                ProfilerCategory.Render,
                "Tris Count"
            );

            debugStats.gameObject.SetActive(true);
            debugStats.text.gameObject.SetActive(true);

            debugStats.enabled = true;
        }

        public static void DisableDebugHUD()
        {
            DebugHudStats debugStats = References.MainCamera.transform.Find("DebugCanvas").GetComponent<DebugHudStats>();
            debugStats.gameObject.SetActive(false);
        }

        public static void NearbyTaggerLabel()
        {
            if (DoPerformanceCheck())
                return;

            if (!References.LocalRig.IsTagged())
            {
                float closest = float.MaxValue;
                foreach (VRRig vrrig in Players.ActiveRigs)
                {
                    if (vrrig.IsTagged() != References.LocalRig.IsTagged())
                    {
                        float dist = Vector3.Distance(References.HeadCollider.transform.position, vrrig.headMesh.transform.position);
                        if (dist < closest)
                            closest = dist;
                    }
                }

                if (!Mathf.Approximately(closest, float.MaxValue))
                {
                    Color colorn = Color.green;

                    if (closest < 30f)
                        colorn = Color.yellow;

                    if (closest < 20f)
                        colorn = new Color32(255, 90, 0, 255);

                    if (closest < 10f)
                        colorn = Color.red;

                    GetLabel("NearbyTagger", true, $"{closest:F1}m", colorn);
                }
            }
        }

        public static void LastLabel()
        {
            if (DoPerformanceCheck())
                return;

            if (Networking.InRoom)
            {
                bool isThereTagged = InfectedList().Count > 0;
                int left = PhotonNetwork.PlayerList.Length - InfectedList().Count;

                if (isThereTagged)
                {
                    GetLabel
                    (
                        "LastLabel",
                        true,
                        left + " left",
                        left <= 1 && !References.LocalRig.IsTagged() ? Color.green : Color.white
                    );
                }
            }
        }

        public static void FakeUnbanSelf()
        {
            ManagerRegistry.PhotonNetworkController.UpdateTriggerScreens();
            ManagerRegistry.GorillaScoreboardTotalUpdater.ClearOfflineFailureText();
            References.Computer.screenText.DisableFailedState();
            References.Computer.functionSelectText.DisableFailedState();
        }
        private static GameObject[] CreateVisualizerDiscs(int renderQueue)
        {
            GameObject[] discs = new GameObject[2];
            for (int i = 0; i < discs.Length; i++)
            {
                discs[i] = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.Destroy(discs[i].GetComponent<Collider>());

                Material material = discs[i].GetComponent<Renderer>().material;
                material.shader = GameObj.FindShader("GUI/Text Shader");
                material.renderQueue = renderQueue + i;
            }

            return discs;
        }

        // The outline is first in the queue, so the fill draws over it even through walls
        private static void UpdateVisualizerDiscs(GameObject outline, GameObject fill, float size)
        {
            Physics.Raycast(References.BodyCollider.transform.position - new Vector3(0f, 0.2f, 0f), Vector3.down, out var Ray, 512f, References.Player.locomotionEnabledLayers);

            outline.GetComponent<Renderer>().material.color = buttonColors[0].GetCurrentColor();
            fill.GetComponent<Renderer>().material.color = backgroundColor.GetCurrentColor();

            outline.transform.position = fill.transform.position = Ray.point;
            outline.transform.rotation = fill.transform.rotation = Quaternion.identity;
            outline.transform.localScale = new Vector3(size + 0.05f, 0.001f, size + 0.05f);
            fill.transform.localScale = new Vector3(size, 0.001f, size);

            outline.GetComponent<Renderer>().enabled = fill.GetComponent<Renderer>().enabled = size > 0.05f;
        }

        public static void CreateAudioVisualizer()
        {
            GameObject[] discs = CreateVisualizerDiscs(3002);
            visualizerOutline = discs[0];
            visualizerObject = discs[1];
        }

        public static void AudioVisualizer()
        {
            GorillaSpeakerLoudness recorder = References.LocalRig.GetComponent<GorillaSpeakerLoudness>();
            UpdateVisualizerDiscs(visualizerOutline, visualizerObject, (recorder != null ? recorder.Loudness : 0f) * 16f);
        }

        public static void DestroyAudioVisualizer()
        {
            Object.Destroy(visualizerObject);
            Object.Destroy(visualizerOutline);
        }

        private static GameObject[] mediaDiscs;
        private static float mediaSize;

        public static void CreateMediaVisualizer()
        {
            MediaCapture.Acquire("Visualizer");
            mediaDiscs = CreateVisualizerDiscs(3000);
        }

        public static void MediaVisualizer()
        {
            mediaSize = Mathf.Lerp(mediaSize, Mathf.Min(MediaCapture.Level * 12f, 4f), Time.deltaTime * 20f);
            UpdateVisualizerDiscs(mediaDiscs[0], mediaDiscs[1], mediaSize);
        }

        public static void DestroyMediaVisualizer()
        {
            MediaCapture.Release("Visualizer");
            foreach (GameObject disc in mediaDiscs ?? Array.Empty<GameObject>())
                Object.Destroy(disc);
        }
        public static void ShowServerPosition()
        {
            if (headPos == null)
            {
                headPos = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(headPos.GetComponent<Collider>());
                headPos.transform.localScale = new Vector3(0.3f, 0.3f, 0.3f);
            }

            if (leftHandPos == null)
            {
                leftHandPos = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(leftHandPos.GetComponent<Collider>());
                leftHandPos.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);
            }

            if (rightHandPos == null)
            {
                rightHandPos = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(rightHandPos.GetComponent<Collider>());
                rightHandPos.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);
            }

            headPos.transform.position = ServerPos;
            leftHandPos.transform.position = ServerLeftHandPos;
            rightHandPos.transform.position = ServerRightHandPos;
        }

        public static void ShowScheduledObjects()
        {
            foreach (GameObjectScheduler scheduledObject in GetAllType<GameObjectScheduler>())
            {
                scheduledObject.gameObject.SetActive(true);
                foreach (GameObject gameObject in scheduledObject.scheduledGameObject)
                    gameObject.SetActive(true);
                foreach (Transform child in scheduledObject.gameObject.transform)
                    child.gameObject.SetActive(true);
                scheduledObject.enabled = false;
            }
        }

        public static void DisableShowServerPosition()
        {
            if (headPos != null)
                Object.Destroy(headPos);

            if (leftHandPos != null)
                Object.Destroy(leftHandPos);

            if (rightHandPos != null)
                Object.Destroy(rightHandPos);
        }
        public static void JumpPredictions()
        {
            List<VRRig> toRemove = new List<VRRig>();

            foreach (var lines in predictions.Where(lines => !Players.ActiveRigs.Contains(lines.Key)))
            {
                toRemove.Add(lines.Key);
                Object.Destroy(lines.Value.gameObject);
            }

            foreach (VRRig rig in toRemove)
                predictions.Remove(rig);

            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;

            foreach (var rig in Players.ActiveRigs)
            {
                if (!(!rig.isLocal))
                    continue;

                if (!predictions.TryGetValue(rig, out LineRenderer Line))
                {
                    Line = CreateTracerLine();
                    predictions.Add(rig, Line);
                }

                if (hoc)
                    Line.gameObject.layer = 19;

                Color color = rig.GetColor();

                color = ThemedColor(color, rig.transform.position.y);

                StyleTracer(Line, color);

                Vector3 position = rig.syncPos;
                Vector3 velocity = rig.LatestVelocity();

                if (velocity.magnitude < 1.5f)
                    continue;

                DrawTrajectory(position, velocity, Line);
            }
        }

        public static void DisableJumpPredictions()
        {
            foreach (KeyValuePair<VRRig, LineRenderer> pred in predictions)
                Object.Destroy(pred.Value.gameObject);

            predictions.Clear();
        }
        public static void HitboxPredictions()
        {
            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;

            PruneRigObjects(hitboxESP);

            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                if (!hitboxESP.TryGetValue(vrrig, out GameObject box))
                {
                    box = RegisterVisual(GameObject.CreatePrimitive(PrimitiveType.Capsule));
                    Object.Destroy(box.GetComponent<BoxCollider>());

                    box.transform.localScale = new Vector3(0.5f, 0.5f, 0f);
                    box.GetComponent<Renderer>().material.shader = GameObj.FindShader("GUI/Text Shader");

                    hitboxESP.Add(vrrig, box);
                }

                Color color = vrrig.playerColor;
                color = ThemedColor(color, vrrig.transform.position.y);
                if (hoc)
                    box.layer = 19;

                Vector3 velocity = vrrig.LatestVelocity();

                box.GetComponent<Renderer>().enabled = velocity.magnitude > 1f;
                box.GetComponent<Renderer>().material.color = color;

                box.transform.position = vrrig.transform.position + (velocity * 0.5f);
            }
        }

        public static void DisableHitboxPredictions()
        {
            foreach (KeyValuePair<VRRig, GameObject> box in hitboxESP)
                Object.Destroy(box.Value);

            hitboxESP.Clear();
        }

        public static void PaintbrawlTrajectories()
        {
            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;

            List<SlingshotProjectile> toRemoveTrajectories = new List<SlingshotProjectile>();
            foreach (KeyValuePair<SlingshotProjectile, LineRenderer> key in trajectoryPool)
            {
                if (!key.Value.gameObject.activeSelf)
                {
                    toRemoveTrajectories.Add(key.Key);
                    Object.Destroy(key.Value.gameObject);
                }
                else
                    key.Value.gameObject.SetActive(false);
            }

            foreach (SlingshotProjectile item in toRemoveTrajectories)
                trajectoryPool.Remove(item);

            void LoopProjectileArray(LoopingArray<ProjectileTracker.ProjectileInfo> projectileArray)
            {
                if (projectileArray == null || projectileArray.Length <= 0) return;
                for (int index = 0; index < projectileArray.Length; index++)
                {
                    SlingshotProjectile projectileInstance = projectileArray[index].projectileInstance;
                    if (projectileInstance == null || !projectileInstance.gameObject.activeSelf) continue;

                    if ((References.LocalRig.GetSlingshot() as Slingshot).dummyProjectile && (References.LocalRig.GetSlingshot() as Slingshot).dummyProjectile.GetComponent<SlingshotProjectile>() == projectileInstance) continue;

                    if (!trajectoryPool.TryGetValue(projectileInstance, out LineRenderer Line))
                    {
                        Line = CreateTracerLine();
                        trajectoryPool.Add(projectileInstance, Line);
                    }

                    Line.gameObject.SetActive(true);

                    if (hoc)
                        Line.gameObject.layer = 19;

                    Color color = projectileInstance.teamColor;

                    color = ThemedColor(color);

                    StyleTracer(Line, color);

                    Vector3 position = projectileInstance.transform.position;
                    Vector3 velocity = projectileInstance.projectileRigidbody.linearVelocity;

                    Vector3 gravity = Physics.gravity + (projectileInstance.forceComponent?.force ?? Vector3.zero);

                    DrawTrajectory(position, velocity, Line, NoInvisLayerMask(), gravity);
                }
            }

            foreach (LoopingArray<ProjectileTracker.ProjectileInfo> projectileArray in ProjectileTracker.m_playerProjectiles.Values)
                LoopProjectileArray(projectileArray);

            LoopProjectileArray(ProjectileTracker.m_localProjectiles);

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig.IsLocal()) continue;

                Slingshot playerSlingshot = rig.GetSlingshot() as Slingshot;
                if (playerSlingshot != null)
                {
                    if (playerSlingshot.InDrawingState() && playerSlingshot.dummyProjectile != null)
                    {
                        SlingshotProjectile projectileInstance = playerSlingshot.dummyProjectile.GetComponent<SlingshotProjectile>();
                        if (projectileInstance == null || !projectileInstance.gameObject.activeSelf) continue;

                        if (!trajectoryPool.TryGetValue(projectileInstance, out LineRenderer Line))
                        {
                            Line = CreateTracerLine();
                            trajectoryPool.Add(projectileInstance, Line);
                        }

                        Line.gameObject.SetActive(true);

                        if (hoc)
                            Line.gameObject.layer = 19;

                        Color color = rig.GetColor();

                        color = ThemedColor(color, rig.transform.position.y);

                        StyleTracer(Line, color);

                        Vector3 position = playerSlingshot.GetTrueLaunchPosition();
                        Vector3 velocity = playerSlingshot.GetNetworkedLaunchVelocity();

                        Vector3 gravity = Physics.gravity + (projectileInstance.forceComponent?.force ?? Vector3.zero);

                        DrawTrajectory(position, velocity, Line, NoInvisLayerMask(), gravity);
                    }
                }
            }

            if (localTrajectoryLine != null)
            {
                if (!localTrajectoryLine.gameObject.activeSelf)
                {
                    localTrajectoryLine = null;
                    Object.Destroy(localTrajectoryLine.gameObject);
                }
                else
                    localTrajectoryLine.gameObject.SetActive(false);
            }

            Slingshot localSlingshot = References.LocalRig.GetSlingshot() as Slingshot;
            if (localSlingshot == null || !localSlingshot.InDrawingState())
                return;

            if (localTrajectoryLine == null)
            {
                GameObject LineObject = RegisterVisual(new GameObject("LineObject"));
                localTrajectoryLine = LineObject.AddComponent<LineRenderer>();
                if (smoothLines)
                {
                    localTrajectoryLine.numCapVertices = 10;
                    localTrajectoryLine.numCornerVertices = 5;
                }
                localTrajectoryLine.material.shader = GameObj.FindShader("GUI/Text Shader");
                localTrajectoryLine.startWidth = 0.025f;
                localTrajectoryLine.endWidth = 0.025f;
                localTrajectoryLine.positionCount = 25;
                localTrajectoryLine.useWorldSpace = true;
            }

            localTrajectoryLine.gameObject.SetActive(true);

            if (hoc)
                localTrajectoryLine.gameObject.layer = 19;

            Color localColor = References.LocalRig.GetColor();

            localColor = ThemedColor(localColor);

            float localWidth = tracerWidth;
            localTrajectoryLine.startWidth = localWidth;
            localTrajectoryLine.endWidth = localWidth;

            localTrajectoryLine.startColor = localColor;
            localTrajectoryLine.endColor = localColor;

            Vector3 localPosition = localSlingshot.GetTrueLaunchPosition();
            Vector3 localVelocity = localSlingshot.GetLaunchVelocity();

            DrawTrajectory(localPosition, localVelocity, localTrajectoryLine, NoInvisLayerMask(), Vector3.down * 10.79f);
        }

        public static void DisablePaintbrawlTrajectories()
        {
            foreach (KeyValuePair<SlingshotProjectile, LineRenderer> pred in trajectoryPool)
                Object.Destroy(pred.Value.gameObject);

            trajectoryPool.Clear();

            if (localTrajectoryLine != null)
            {
                Object.Destroy(localTrajectoryLine.gameObject);
                localTrajectoryLine = null;
            }
        }

        public static void DrawTrajectory(Vector3 position, Vector3 velocity, LineRenderer lineRenderer, int? overrideLayerMask = null, Vector3? overrideGravity = null)
        {
            lineRenderer.enabled = true;

            int stepCount = 25;
            Vector3[] points = new Vector3[stepCount];

            VRRig hitPlayer = null;
            int i;
            for (i = 0; i < stepCount; i++)
            {
                points[i] = position;

                Vector3 nextVelocity = velocity + (overrideGravity ?? Physics.gravity) * 0.1f;
                Vector3 nextPosition = position + velocity * 0.1f;

                if (i >= 1 && Physics.Raycast(position, nextPosition - position, out RaycastHit hit, (nextPosition - position).magnitude, overrideLayerMask ?? References.Player.locomotionEnabledLayers))
                {
                    points[i] = hit.point;
                    i++;

                    VRRig raycastTarget = hit.collider.GetComponentInParent<VRRig>();
                    if (raycastTarget)
                        hitPlayer = raycastTarget;

                    break;
                }

                position = nextPosition;
                velocity = nextVelocity;
            }

            Color lineColor = lineRenderer.startColor;

            if (hitPlayer != null)
            {
                lineColor = hitPlayer.IsLocal() ? Color.red : Color.green;
            }

            lineRenderer.startColor = lineColor;
            lineRenderer.endColor = lineColor;

            Vector3[] finalPoints = new Vector3[i];
            Array.Copy(points, finalPoints, i);

            lineRenderer.positionCount = finalPoints.Length;
            lineRenderer.SetPositions(finalPoints);
        }

        public static void SetFOV(float fov) => References.MainCamera.fieldOfView = fov;
        public static void ResetFOV() => References.MainCamera.fieldOfView = 90f;

        public static void VisualizeNetworkTriggers()
        {
            GameObject triggers = GetObject("Environment Objects/TriggerZones_Prefab/JoinRoomTriggers_Prefab");
            for (int i = 0; i < triggers.transform.childCount; i++)
            {
                try
                {
                    Transform child = triggers.transform.GetChild(i);
                    if (child.gameObject.activeSelf)
                        Visualize(PrimitiveType.Cube, child.position, child.rotation, child.lossyScale, Color.red);
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void VisualizeWindBarriers()
        {
            foreach (ForceVolume wind in GetAllType<ForceVolume>())
            {
                try
                {
                    Visualize(PrimitiveType.Cube, wind.transform.position, wind.transform.rotation, wind.transform.lossyScale, Color.blue);
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void VisualizeMapTriggers()
        {
            GameObject triggers = GetObject("Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab");
            for (int i = 0; i < triggers.transform.childCount; i++)
            {
                try
                {
                    Transform child = triggers.transform.GetChild(i);
                    if (child.gameObject.activeSelf)
                        Visualize(PrimitiveType.Cube, child.position, child.rotation, child.lossyScale, backgroundColor.GetCurrentColor());
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }
        public static float GetTagDistance(VRRig rig)
        {
            if (ntDistanceList.ContainsKey(rig))
            {
                if (ntDistanceList[rig][0] == Time.frameCount)
                {
                    ntDistanceList[rig].Add(Time.frameCount);
                    return (0.25f + ntDistanceList[rig].Count * 0.15f) * rig.scaleFactor;
                }

                ntDistanceList[rig].Clear();
                ntDistanceList[rig].Add(Time.frameCount);
                return (0.25f + ntDistanceList[rig].Count * 0.15f) * rig.scaleFactor;
            }

            ntDistanceList.Add(rig, new List<int> { Time.frameCount });
            return 0.4f * rig.scaleFactor;
        }
        public static bool NameTagOptimize()
        {
            if (Time.time < optimizeDelay)
            {
                if (Time.frameCount != optimizeChangeStep)
                    return false;
            }
            else
            {
                optimizeDelay = Time.time + (PerformanceVisuals ? PerformanceVisualDelay : 0.1f);
                optimizeChangeStep = Time.frameCount;
            }

            return true;
        }
        public static Vector3 GetNameTagPosition(VRRig rig)
        {
            Transform anchor = anchorNameTag ? rig.transform : rig.headMesh.transform;
            return anchor.position + anchor.up * GetTagDistance(rig);
        }
        public static Transform GetNameTagTransform(VRRig rig)
        {
            return anchorNameTag ? rig.transform : rig.headMesh.transform;
        }

        private static readonly Dictionary<VRRig, List<int>> indicatorDistanceList = new Dictionary<VRRig, List<int>>();
        public static float GetIndicatorDistance(VRRig rig)
        {
            if (indicatorDistanceList.ContainsKey(rig))
            {
                if (indicatorDistanceList[rig][0] == Time.frameCount)
                {
                    indicatorDistanceList[rig].Add(Time.frameCount);
                    return (0.3f + indicatorDistanceList[rig].Count * 0.5f);
                }

                indicatorDistanceList[rig].Clear();
                indicatorDistanceList[rig].Add(Time.frameCount);
                return (0.3f + indicatorDistanceList[rig].Count * 0.5f);
            }

            indicatorDistanceList.Add(rig, new List<int> { Time.frameCount });
            return 0.8f;
        }

        public static Vector3 GetIndicatorPosition(VRRig rig)
        {
            Transform anchor = GetNameTagTransform(rig);
            return anchor.position + anchor.up * (GetIndicatorDistance(rig) * rig.scaleFactor);
        }

        private static readonly Dictionary<VRRig, GameObject> playerCards = new Dictionary<VRRig, GameObject>();
        private static readonly Dictionary<VRRig, GameObject> gorillawareBoxes = new Dictionary<VRRig, GameObject>();
        private static readonly Lazy<Material> cardMaterial = new Lazy<Material>(() => new Material(GameObj.FindShader("Sprites/Default")));
        private static readonly Lazy<Material> cardBoxMaterial = new Lazy<Material>(() => new Material(GameObj.FindShader("GUI/Text Shader")));

        private static LineRenderer CardStroke(Transform parent, string name, float width, params Vector3[] points)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.sharedMaterial = cardMaterial.Value;
            line.useWorldSpace = false;
            line.alignment = LineAlignment.TransformZ;
            line.widthMultiplier = width;
            line.numCornerVertices = 3;
            line.positionCount = points.Length;
            line.SetPositions(points);
            return line;
        }

        private static GameObject CreateGorillawareBox()
        {
            var box = RegisterVisual(new GameObject("Gorillaware Box ESP"));
            var frame = CardStroke(box.transform, "Frame", 0.012f, new Vector2(-0.34f, -0.38f), new Vector2(-0.34f, 0.38f),
                new Vector2(0.34f, 0.38f), new Vector2(0.34f, -0.38f));
            frame.loop = true;
            frame.sharedMaterial = cardBoxMaterial.Value;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    CardStroke(frame.transform, "Corner", 0.022f, new Vector2(x * 0.29f, y * 0.42f),
                        new Vector2(x * 0.38f, y * 0.42f), new Vector2(x * 0.38f, y * 0.33f)).sharedMaterial = cardBoxMaterial.Value;
            return box;
        }

        private static GameObject CreatePlayerCard()
        {
            var card = RegisterVisual(new GameObject("Player Card"));
            Transform root = card.transform;
            var border = CardStroke(root, "Border", 0.32f, new Vector2(-0.46f, 0.60f), new Vector2(0.46f, 0.60f));
            var panel = CardStroke(root, "Panel", 0.304f, new Vector3(-0.46f, 0.60f, -0.002f), new Vector3(0.46f, 0.60f, -0.002f));
            border.numCapVertices = panel.numCapVertices = 8;
            panel.sortingOrder = 1;
            var label = new GameObject("Label").AddComponent<TextMeshPro>();
            label.transform.SetParent(root, false);
            label.transform.localPosition = new Vector3(0f, 0.60f, -0.008f);
            label.rectTransform.sizeDelta = new Vector2(0.82f, 0.27f);
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 0.3f;
            label.fontSizeMax = 1.1f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.GetComponent<Renderer>().sortingOrder = 3;

            var flame = CardStroke(root, "Fire", 0.012f, new Vector2(-0.03f, 0.01f), new Vector2(-0.015f, 0f),
                new Vector2(0f, 0.055f), new Vector2(0.035f, 0.01f), new Vector2(0.038f, -0.015f),
                new Vector2(0.02f, -0.035f), new Vector2(-0.01f, -0.04f), new Vector2(-0.033f, -0.02f));
            flame.loop = true;
            flame.transform.localPosition = new Vector3(0.48f, 0.65f, -0.008f);
            flame.startColor = new Color32(255, 105, 48, 255);
            flame.endColor = new Color32(255, 208, 90, 255);
            flame.sortingOrder = 3;
            var dot = CardStroke(root, "Player Color", 0.048f, new Vector3(-0.48f, 0.65f, -0.008f), new Vector3(-0.479f, 0.65f, -0.008f));
            dot.numCapVertices = 8;
            dot.sortingOrder = 2;
            var badge = CardStroke(root, "Distance", 0.10f, new Vector3(-0.095f, 0.54f, -0.004f), new Vector3(0.095f, 0.54f, -0.004f));
            badge.numCapVertices = 5;
            badge.startColor = badge.endColor = new Color32(255, 255, 255, 35);
            badge.sortingOrder = 2;
            return card;
        }

        internal static void PlayerCards(bool enabled) => UpdateGorillaware(enabled, boxes: false);
        internal static void GorillawareBoxESP(bool enabled) => UpdateGorillaware(enabled, boxes: true);

        private static void UpdateGorillaware(bool enabled, bool boxes)
        {
            var pool = boxes ? gorillawareBoxes : playerCards;
            if (!enabled)
            {
                foreach (var overlay in pool.Values)
                    Object.Destroy(overlay);
                pool.Clear();
                return;
            }

            PruneRigObjects(pool);
            Transform camera = References.MainCamera.transform;
            Color start = backgroundColor.GetCurrentColor();
            Color end = backgroundColor.GetCurrentColor(0.5f);
            foreach (var rig in Players.ActiveRigs)
            {
                if (rig.isLocal) continue;
                if (!pool.TryGetValue(rig, out var overlay))
                    pool.Add(rig, overlay = boxes ? CreateGorillawareBox() : CreatePlayerCard());

                Transform root = overlay.transform;
                root.position = rig.headMesh.transform.position - Vector3.up * (0.23f * rig.scaleFactor);
                root.rotation = Quaternion.LookRotation(root.position - camera.position, camera.up);
                root.localScale = Vector3.one * rig.scaleFactor;
                var bounds = new Bounds(Vector3.zero, new Vector3(0.68f, 0.76f, 0f));
                bounds.Encapsulate(new Bounds(root.InverseTransformPoint(rig.leftHandTransform.position), Vector3.one * 0.18f));
                bounds.Encapsulate(new Bounds(root.InverseTransformPoint(rig.rightHandTransform.position), Vector3.one * 0.18f));
                root.position = root.TransformPoint(new Vector3(bounds.center.x, bounds.max.y - 0.38f, 0f));
                if (boxes)
                {
                    var frame = root.GetChild(0).GetComponent<LineRenderer>();
                    frame.transform.localPosition = Vector3.up * (0.38f - bounds.extents.y);
                    frame.transform.localScale = new Vector3(bounds.size.x / 0.68f, bounds.size.y / 0.76f, 1f);
                    frame.startColor = start;
                    frame.endColor = end;
                    foreach (Transform corner in frame.transform)
                    {
                        var line = corner.GetComponent<LineRenderer>();
                        line.startColor = start;
                        line.endColor = end;
                    }
                    continue;
                }
                var panel = root.GetChild(1).GetComponent<LineRenderer>();
                panel.startColor = Color.Lerp(Color.black, start, 0.23f);
                panel.endColor = Color.Lerp(Color.black, end, 0.42f);
                var label = root.GetChild(2).GetComponent<TextMeshPro>();
                label.SafeSetFont(activeFont);
                var name = CleanPlayerName(rig.GetPlayer().NickName);
                float meters = Vector3.Distance(camera.position, rig.headMesh.transform.position);
                label.SafeSetText($"<b><noparse>{name}</noparse></b>\n<size=78%>{meters:F1} m</size>");
                root.GetChild(3).gameObject.SetActive(rig.IsTagged());
                var dot = root.GetChild(4).GetComponent<LineRenderer>();
                dot.startColor = dot.endColor = rig.GetColor();
            }
        }

        private static readonly Dictionary<VRRig, GameObject> fortniteNameTags = new Dictionary<VRRig, GameObject>();
        private static Material fortniteNameTagMaterial;

        public static void FortniteNameTags()
        {
            PruneRigObjects(fortniteNameTags);
            if (References.MainCamera == null) return;

            foreach (var rig in Players.ActiveRigs)
            {
                if (rig.isLocal && !selfNameTag)
                {
                    if (fortniteNameTags.TryGetValue(rig, out GameObject hiddenTag))
                        hiddenTag.SetActive(false);
                    continue;
                }

                bool created = !fortniteNameTags.TryGetValue(rig, out GameObject tag);
                if (created)
                {
                    tag = CreateNameTag("iiMenu_FortniteNameTag");
                    fortniteNameTags.Add(rig, tag);
                    TextMeshPro text = tag.GetComponent<TextMeshPro>();
                    text.SafeSetFont(activeFont);
                    text.SafeSetFontStyle(activeFontStyle);
                    text.fontSize = 3.6f;
                    text.color = Color.white;
                    text.textWrappingMode = TextWrappingModes.NoWrap;
                    text.overflowMode = TextOverflowModes.Overflow;
                    text.richText = true;
                    if (fortniteNameTagMaterial == null)
                    {
                        fortniteNameTagMaterial = new Material(text.fontSharedMaterial);
                        fortniteNameTagMaterial.SetColor(ShaderUtilities.ID_OutlineColor, new Color(0f, 0f, 0f, 0.85f));
                        fortniteNameTagMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.12f);
                        fortniteNameTagMaterial.EnableKeyword("UNDERLAY_ON");
                        fortniteNameTagMaterial.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.75f));
                        fortniteNameTagMaterial.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.5f);
                        fortniteNameTagMaterial.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.5f);
                        fortniteNameTagMaterial.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.25f);
                    }
                    text.fontSharedMaterial = fortniteNameTagMaterial;
                    text.extraPadding = true;
                    text.UpdateMeshPadding();
                }

                tag.SetActive(true);
                TextMeshPro tmp = tag.GetComponent<TextMeshPro>();
                if (created || NameTagOptimize())
                {
                    var player = GetPlayerFromVRRig(rig);
                    string playerName = CleanPlayerName(player?.NickName ?? "Player", 24)
                        .Replace("\n", " ").Replace("\r", " ");
                    tmp.SafeSetText($"<color=#59CBE8>•</color>  {playerName}");
                }
                PlaceNameTag(tag, tmp, rig);
            }
        }

        public static void DisableFortniteNameTags()
        {
            foreach (GameObject tag in fortniteNameTags.Values)
                Object.Destroy(tag);
            fortniteNameTags.Clear();
            if (fortniteNameTagMaterial != null)
                Object.Destroy(fortniteNameTagMaterial);
            fortniteNameTagMaterial = null;
        }

        public static void NameTags()
        {
            PruneRigObjects(nametags);

            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal || selfNameTag))
                    continue;

                if (!nametags.ContainsKey(vrrig))
                {
                    nametags.Add(vrrig, CreateNameTag("iiMenu_Nametag"));
                }

                GameObject nameTag = nametags[vrrig];
                TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                if (NameTagOptimize())
                {
                    tmp.SafeSetText(CleanPlayerName(GetPlayerFromVRRig(vrrig).NickName));
                    StyleNameTag(tmp, vrrig);
                }

                PlaceNameTag(nameTag, tmp, vrrig);
            }
        }

        public static void DisableNameTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in nametags)
                Object.Destroy(nametag.Value);

            nametags.Clear();
        }
        public static void VelocityTags()
        {
            PruneRigObjects(velnametags);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!velnametags.ContainsKey(vrrig))
                        {
                            velnametags.Add(vrrig, CreateNameTag("iiMenu_Veltag"));
                        }

                        GameObject nameTag = velnametags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            tmp.SafeSetText($"{vrrig.LatestVelocity().magnitude:F1}m/s");
                            StyleNameTag(tmp, vrrig);
                        }
                        PlaceNameTag(nameTag, tmp, vrrig);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void DisableVelocityTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in velnametags)
                Object.Destroy(nametag.Value);

            velnametags.Clear();
        }
        public static void FPSTags()
        {
            PruneRigObjects(fpsNametags);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!fpsNametags.ContainsKey(vrrig))
                        {
                            fpsNametags.Add(vrrig, CreateNameTag("iiMenu_FPStag"));
                        }

                        GameObject nameTag = fpsNametags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            tmp.SafeSetText($"{vrrig.GetFPS()} FPS");
                            StyleNameTag(tmp, vrrig);
                        }
                        PlaceNameTag(nameTag, tmp, vrrig);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }
        public static void DisableFPSTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in fpsNametags)
                Object.Destroy(nametag.Value);

            fpsNametags.Clear();
        }
        public static void QuestScoreTags()
        {
            PruneRigObjects(questScoreNametags);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!questScoreNametags.ContainsKey(vrrig))
                        {
                            questScoreNametags.Add(vrrig, CreateNameTag("iiMenu_QuestScoretag"));
                        }

                        GameObject nameTag = questScoreNametags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            tmp.SafeSetText($"Quest Score: {vrrig.currentQuestScore}");
                            StyleNameTag(tmp, vrrig);
                        }
                        PlaceNameTag(nameTag, tmp, vrrig);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }
        public static void DisableQuestScoreTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in questScoreNametags)
                Object.Destroy(nametag.Value);

            questScoreNametags.Clear();
        }
        public static void TargetFPSTags()
        {
            PruneRigObjects(targetFPSNameTags);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!targetFPSNameTags.ContainsKey(vrrig))
                        {
                            targetFPSNameTags.Add(vrrig, CreateNameTag("iiMenu_FPStag"));
                        }

                        GameObject nameTag = targetFPSNameTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            tmp.SafeSetText($"Target FPS: {vrrig.GetTargetFPS()}");
                            StyleNameTag(tmp, vrrig);
                        }
                        PlaceNameTag(nameTag, tmp, vrrig);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void DisableTargetFPSTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in targetFPSNameTags)
                Object.Destroy(nametag.Value);

            targetFPSNameTags.Clear();
        }
        public static void IDTags()
        {
            PruneRigObjects(idNameTags);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!idNameTags.ContainsKey(vrrig))
                        {
                            idNameTags.Add(vrrig, CreateNameTag("iiMenu_IDtag"));
                        }

                        GameObject nameTag = idNameTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            tmp.SafeSetText(GetPlayerFromVRRig(vrrig).UserId);
                            StyleNameTag(tmp, vrrig);
                        }
                        PlaceNameTag(nameTag, tmp, vrrig);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void DisableIDTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in idNameTags)
                Object.Destroy(nametag.Value);

            idNameTags.Clear();
        }
        private static readonly Dictionary<VRRig, GameObject> shinyRockTags = new Dictionary<VRRig, GameObject>();

        public static void ShinyRockTags()
        {
            PruneRigObjects(shinyRockTags);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!shinyRockTags.ContainsKey(vrrig))
                            shinyRockTags.Add(vrrig, CreateNameTag("iiMenu_ShinyRockTag"));

                        GameObject nameTag = shinyRockTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            tmp.SafeSetText($"{vrrig.GetShinyRocks()}SR");
                            StyleNameTag(tmp, vrrig);
                        }
                        PlaceNameTag(nameTag, tmp, vrrig);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void DisableShinyRockTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in shinyRockTags)
                Object.Destroy(nametag.Value);

            shinyRockTags.Clear();
        }

        public static void PlatformTags()
        {
            PruneRigObjects(platformTags);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!platformTags.ContainsKey(vrrig))
                        {
                            platformTags.Add(vrrig, CreateNameTag("iiMenu_PlatformTag"));
                        }

                        GameObject nameTag = platformTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            tmp.SafeSetText($"{vrrig.GetPlatform()}");
                            StyleNameTag(tmp, vrrig);
                        }
                        PlaceNameTag(nameTag, tmp, vrrig);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void DisablePlatformTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in platformTags)
                Object.Destroy(nametag.Value);

            platformTags.Clear();
        }
        public static void KIDNameTags()
        {
            List<KeyValuePair<VRRig, GameObject>> kidNameTagsCopy = kidNameTags.ToList();
            foreach (KeyValuePair<VRRig, GameObject> nametag in kidNameTagsCopy)
            {
                if (!Players.ActiveRigs.Contains(nametag.Key))
                {
                    Object.Destroy(nametag.Value);
                    kidNameTags.Remove(nametag.Key);
                }
                else
                {
                    if (!nametag.Key.IsKIDRestricted())
                    {
                        Object.Destroy(nametag.Value);
                        kidNameTags.Remove(nametag.Key);
                    }
                }
            }

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!kidNameTags.ContainsKey(vrrig))
                        {
                            if (vrrig.IsKIDRestricted())
                            {
                                GameObject go = RegisterVisual(new GameObject("iiMenu_Kidtag"));
                                go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                                TextMeshPro TextMeshPro = go.GetOrAddComponent<TextMeshPro>();
                                TextMeshPro.fontSize = 4.8f;
                                TextMeshPro.alignment = TextAlignmentOptions.Center;
                                TextMeshPro.color = new Color32(56, 126, 138, 255);
                                TextMeshPro.SafeSetText("k-ID Restricted");

                                TextMeshPro.SafeSetFontStyle(activeFontStyle);
                                TextMeshPro.SafeSetFont(activeFont);

                                kidNameTags.Add(vrrig, go);
                            }
                        }

                        if (kidNameTags.TryGetValue(vrrig, out GameObject nameTag))
                        {
                            TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();
                            PlaceNameTag(nameTag, tmp, vrrig);
                        }
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void DisableKIDNameTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in kidNameTags)
                Object.Destroy(nametag.Value);

            kidNameTags.Clear();
        }
        public static void SubscriberNameTags()
        {
            List<KeyValuePair<VRRig, GameObject>> subNameTagsCopy = subNameTags.ToList();
            foreach (KeyValuePair<VRRig, GameObject> nametag in subNameTagsCopy)
            {
                if (!Players.ActiveRigs.Contains(nametag.Key))
                {
                    Object.Destroy(nametag.Value);
                    subNameTags.Remove(nametag.Key);
                }
                else
                {
                    if (SubscriptionManager.GetSubscriptionDetails(nametag.Key).tier <= 0)
                    {
                        Object.Destroy(nametag.Value);
                        subNameTags.Remove(nametag.Key);
                    }
                }
            }

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!subNameTags.ContainsKey(vrrig))
                        {
                            var subDetails = SubscriptionManager.GetSubscriptionDetails(vrrig);
                            if (subDetails.tier > 0)
                            {
                                GameObject go = RegisterVisual(new GameObject("iiMenu_SubscriberTag"));
                                go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                                TextMeshPro TextMeshPro = go.GetOrAddComponent<TextMeshPro>();
                                TextMeshPro.fontSize = 4.8f;
                                TextMeshPro.alignment = TextAlignmentOptions.Center;
                                TextMeshPro.color = SubscriptionManager.SUBSCRIBER_NAME_COLOR;
                                TextMeshPro.SafeSetText($"VIM Subscriber");

                                TextMeshPro.SafeSetFontStyle(activeFontStyle);
                                TextMeshPro.SafeSetFont(activeFont);

                                subNameTags.Add(vrrig, go);
                            }
                        }

                        if (subNameTags.TryGetValue(vrrig, out GameObject nameTag))
                        {
                            TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();
                            PlaceNameTag(nameTag, tmp, vrrig);
                        }
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void DisableSubscriberNameTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in subNameTags)
                Object.Destroy(nametag.Value);

            subNameTags.Clear();
        }
        private static readonly Dictionary<VRRig, bool> tooMuchInfoRigs = new Dictionary<VRRig, bool>();
        private static float tooMuchInfoDelay;

        public static void TooMuchInfo()
        {
            if (Time.time < tooMuchInfoDelay)
                return;

            tooMuchInfoDelay = Time.time + 0.25f;

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (vrrig.isLocal || vrrig.Creator == null)
                        continue;

                    if (!tooMuchInfoRigs.ContainsKey(vrrig))
                        tooMuchInfoRigs[vrrig] = vrrig.playerText1.richText;

                    vrrig.playerText1.richText = true;
                    vrrig.playerText1.text = TooMuchInfoText(vrrig);
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void DisableTooMuchInfo()
        {
            foreach (KeyValuePair<VRRig, bool> pair in tooMuchInfoRigs)
            {
                try
                {
                    pair.Key.playerText1.richText = pair.Value;
                    pair.Key.UpdateName();
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }

            tooMuchInfoRigs.Clear();
            tooMuchInfoDelay = 0f;
        }

        private static string TooMuchInfoText(VRRig rig)
        {
            NetPlayer creator = rig.Creator;
            string created = Players.GetCreationDate(creator.UserId, format: "MMM dd, yyyy HH:mm").ToUpper();
            Color color = rig.playerColor;

            List<string> lines = new List<string>
            {
                "",
                "",
                "",
                creator.NickName.ClearTags(),
                "ID " + creator.UserId,
                created,
                $"COLOR <color=red>{Math.Round(color.r * 255)}</color> <color=green>{Math.Round(color.g * 255)}</color> <color=blue>{Math.Round(color.b * 255)}</color>",
                rig.GetPlatform().ToString().ToUpper()
            };

            string cosmetics = string.Join(", ", specialCosmetics
                .Where(cosmetic => rig.Cosmetics().Contains(cosmetic.Key))
                .Select(cosmetic => cosmetic.Value.ToUpper()));
            if (cosmetics.Length > 0)
                lines.Add(cosmetics);

            HashSet<string> properties = new HashSet<string>(creator.GetPlayerRef().CustomProperties.Keys.Select(key => key.ToString().ToLower()));
            List<string> mods = modDictionary.Where(mod => properties.Contains(mod.Key.ToLower())).Select(mod => mod.Value.ToUpper()).ToList();
            if (rig.cosmeticSet.items.Any(item => !item.isNullItem && !rig.Cosmetics().Contains(item.itemName)))
                mods.Add("<color=green>COSMETX</color>");
            if (mods.Count > 0)
                lines.Add("MODS " + string.Join(", ", mods));

            NetPlayer tagger = PhotonNetwork.CurrentRoom?.GetPlayer(rig.taggedById);
            if (tagger != null)
                lines.Add("TAGGED BY " + tagger.NickName.ClearTags());

            lines.Add("FPS " + rig.GetFPS());
            lines.Add(rig.turnType == "NONE" ? "NONE" : rig.turnType + " " + rig.turnFactor);

            return string.Join("\n", lines);
        }

        public static void CreationDateTags()
        {
            PruneRigObjects(creationDateTags);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!creationDateTags.ContainsKey(vrrig))
                        {
                            creationDateTags.Add(vrrig, CreateNameTag("iiMenu_CreationTag"));
                        }

                        GameObject nameTag = creationDateTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            string vrrigCreationDate = GetCreationDate(GetPlayerFromVRRig(vrrig).UserId);
                            tmp.SafeSetText(vrrigCreationDate == "Error" ? "" : vrrigCreationDate);
                            StyleNameTag(tmp, vrrig);
                        }
                        PlaceNameTag(nameTag, tmp, vrrig);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void CosmeticCreationDateTags()
        {
            PruneRigObjects(cosmeticCreationDateTags);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!cosmeticCreationDateTags.ContainsKey(vrrig))
                        {
                            cosmeticCreationDateTags.Add(vrrig, CreateNameTag("iiMenu_CosmeticCreationTag"));
                        }

                        GameObject nameTag = cosmeticCreationDateTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            string vrrigCosmeticCreationDate = vrrig.GetCosmeticBasedCreationDate();
                            tmp.SafeSetText(vrrigCosmeticCreationDate == "Error" ? "" : vrrigCosmeticCreationDate);
                            StyleNameTag(tmp, vrrig);
                        }
                        PlaceNameTag(nameTag, tmp, vrrig);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void DisableCosmeticCreationDateTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in cosmeticCreationDateTags)
                Object.Destroy(nametag.Value);

            cosmeticCreationDateTags.Clear();
        }

        public static void DisableCreationDateTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in creationDateTags)
                Object.Destroy(nametag.Value);

            creationDateTags.Clear();
        }
        private static readonly Dictionary<VRRig, GameObject> systemFlagNameTags = new Dictionary<VRRig, GameObject>();

        public static void SystemFlagTags()
        {
            PruneRigObjects(systemFlagNameTags);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!systemFlagNameTags.ContainsKey(vrrig))
                        {
                            systemFlagNameTags.Add(vrrig, CreateNameTag("iiMenu_SystemFlagtag"));
                        }

                        GameObject nameTag = systemFlagNameTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            SystemProperties flags = vrrig.rigContainer.PlayerStats.SystemPropertiesFlags;
                            tmp.SafeSetText(flags == 0 ? "No Flags" : flags.ToString());
                            StyleNameTag(tmp, vrrig);
                        }
                        PlaceNameTag(nameTag, tmp, vrrig);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void DisableSystemFlagTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in systemFlagNameTags)
                Object.Destroy(nametag.Value);

            systemFlagNameTags.Clear();
        }

        public static void PingTags()
        {
            PruneRigObjects(pingNameTags);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!pingNameTags.ContainsKey(vrrig))
                        {
                            pingNameTags.Add(vrrig, CreateNameTag("iiMenu_Pingtag"));
                        }

                        GameObject nameTag = pingNameTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            tmp.SafeSetText($"{vrrig.GetPing()}ms");
                            StyleNameTag(tmp, vrrig);
                        }
                        PlaceNameTag(nameTag, tmp, vrrig);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void DisablePingTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in pingNameTags)
                Object.Destroy(nametag.Value);

            pingNameTags.Clear();
        }
        public static void TurnTags()
        {
            PruneRigObjects(turnNameTags);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!turnNameTags.ContainsKey(vrrig))
                        {
                            turnNameTags.Add(vrrig, CreateNameTag("iiMenu_Turntag"));
                        }

                        string turnType = vrrig.turnType;
                        int turnFactor = vrrig.turnFactor;

                        GameObject nameTag = turnNameTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            tmp.SafeSetText(turnType == "NONE" ? "None" : Strings.ToTitleCase(turnType) + " " + turnFactor);
                            StyleNameTag(tmp, vrrig);
                        }
                        PlaceNameTag(nameTag, tmp, vrrig);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void DisableTurnTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in turnNameTags)
                Object.Destroy(nametag.Value);

            turnNameTags.Clear();
        }
        public static void TaggedTags()
        {
            PruneRigObjects(taggedNameTags);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!taggedNameTags.ContainsKey(vrrig))
                        {
                            taggedNameTags.Add(vrrig, CreateNameTag("iiMenu_Taggedtag"));
                        }

                        GameObject nameTag = taggedNameTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            if (vrrig.IsTagged())
                            {
                                int taggedById = vrrig.taggedById;
                                NetPlayer tagger = ManagerRegistry.NetworkingClient.CurrentRoom.GetPlayer(taggedById);

                                if (tagger != null)
                                    tmp.SafeSetText("Tagged by " + tagger?.NickName);
                            }
                            else
                                tmp.SafeSetText("");

                            StyleNameTag(tmp, vrrig);
                        }
                        PlaceNameTag(nameTag, tmp, vrrig);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void DisableTaggedTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in taggedNameTags)
                Object.Destroy(nametag.Value);

            taggedNameTags.Clear();
        }
        public static void ModTags()
        {
            PruneRigObjects(modNameTags);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!modNameTags.ContainsKey(vrrig))
                        {
                            modNameTags.Add(vrrig, CreateNameTag("iiMenu_Modtag"));
                        }

                        GameObject nameTag = modNameTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            string specialMods = GetModTagText(vrrig);

                            tmp.SafeSetText(specialMods);

                            StyleNameTag(tmp, vrrig);
                            if (nameTagChams)
                                tmp.Chams();
                        }

                        if (!string.IsNullOrEmpty(tmp.text))
                        {
                            nameTag.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f) * vrrig.scaleFactor;

                            nameTag.transform.position = GetNameTagPosition(vrrig);
                            nameTag.transform.LookAt(References.MainCamera.transform.position);
                            nameTag.transform.Rotate(0f, 180f, 0f);
                        }
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        // Names of detected mods on a player, or null when none are found.
        public static string GetModTagText(VRRig vrrig)
        {
            static bool IsIgnoredProperty(string key) =>
                string.Equals(key, "didtutorial", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(key, "mothershipid", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(key, "gtfcexpirationtime", StringComparison.OrdinalIgnoreCase);
            string specialMods = null;
            Dictionary<string, object> customProps = new Dictionary<string, object>();
            foreach (DictionaryEntry dictionaryEntry in vrrig.GetPhotonPlayer().CustomProperties)
            {
                string key = dictionaryEntry.Key.ToString();
                if (!IsIgnoredProperty(key))
                    customProps[key.ToLower()] = dictionaryEntry.Value;
            }

            foreach (var mod in modDictionary.Where(mod => customProps.ContainsKey(mod.Key.ToLower())))
            {
                if (specialMods == null)
                    specialMods = mod.Value;
                else
                {
                    if (specialMods.Contains("&"))
                        specialMods = mod.Value + ", " + specialMods;
                    else
                        specialMods += " & " + mod.Value;
                }
            }

            if (vrrig.GetPhotonPlayer().CustomProperties.ContainsKey(MenuNetworking.PropertyKey))
                specialMods = specialMods == null ? "ii's Stupid Menu" : specialMods + " & ii's Stupid Menu";

            CosmeticsController.CosmeticSet cosmeticSet = vrrig.cosmeticSet;
            if (cosmeticSet.items.Any(cosmetic => !cosmetic.isNullItem && !vrrig.Cosmetics().Contains(cosmetic.itemName)))
            {
                if (specialMods == null)
                    specialMods = "Cosmetx";
                else
                {
                    if (specialMods.Contains("&"))
                        specialMods = "Cosmetx, " + specialMods;
                    else
                        specialMods += " & Cosmetx";
                }
            }

            if (VanillaPropsBaseline.IsLoaded)
            {
                foreach (string unknownKey in VanillaPropsBaseline.FindUnknownKeys(vrrig.GetPhotonPlayer().CustomProperties))
                {
                    if (IsIgnoredProperty(unknownKey))
                        continue;

                    string flag = $"Unknown:{unknownKey}";
                    specialMods = specialMods == null ? flag : specialMods + ", " + flag;
                }
            }

            return specialMods;
        }

        public static void CaptureVanillaProps()
        {
            if (VanillaPropsBaseline.Capture())
                Notifications.SendFormat("green", "SUCCESS", "Captured vanilla custom properties baseline. Mod Name Tags will now flag unknown props.");
            else
                Notifications.SendFormat("red", "ERROR", "Failed to capture vanilla props. Join a room first and ensure no spoofers are active.");
        }

        public static void DisableModTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in modNameTags)
                Object.Destroy(nametag.Value);

            modNameTags.Clear();
        }
        public static void CosmeticTags()
        {
            PruneRigObjects(cosmeticNameTags);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if ((!vrrig.isLocal || selfNameTag) && cosmetics == null)
                    {
                        if (!cosmeticNameTags.ContainsKey(vrrig))
                        {
                            cosmeticNameTags.Add(vrrig, CreateNameTag("iiMenu_Modtag"));
                        }

                        GameObject nameTag = cosmeticNameTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();
                        if (NameTagOptimize())
                        {
                            string cosmetics = null;
                            foreach (var cosmetic in specialCosmetics.Where(cosmetic => vrrig.Cosmetics().Contains(cosmetic.Key)))
                            {
                                if (cosmetics == null)
                                    cosmetics = cosmetic.Value;
                                else
                                {
                                    if (cosmetics.Contains("&"))
                                        cosmetics = cosmetic.Value + ", " + cosmetics;
                                    else
                                        cosmetics += " & " + cosmetic.Value;
                                }
                            }

                            tmp.SafeSetText(cosmetics);

                            StyleNameTag(tmp, vrrig);
                        }
                        PlaceNameTag(nameTag, tmp, vrrig);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void DisableCosmeticTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in cosmeticNameTags)
                Object.Destroy(nametag.Value);

            cosmeticNameTags.Clear();
        }
        public static void VerifiedTags()
        {
            PruneRigObjects(verifiedNameTags);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!verifiedNameTags.ContainsKey(vrrig))
                        {
                            string userId = GetPlayerFromVRRig(vrrig).UserId;
                            if (verifiedDictionary.TryGetValue(userId, out string name))
                            {
                                GameObject go = RegisterVisual(new GameObject("iiMenu_Verifiedtag"));
                                go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                                TextMeshPro TextMeshPro = go.GetOrAddComponent<TextMeshPro>();
                                TextMeshPro.fontSize = 4.8f;
                                TextMeshPro.alignment = TextAlignmentOptions.Center;
                                TextMeshPro.SafeSetText(name);

                                verifiedNameTags.Add(vrrig, go);
                            }
                        }

                        if (verifiedNameTags.TryGetValue(vrrig, out GameObject nameTag))
                        {
                            TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();
                            tmp.color = ThemedColor(vrrig.GetColor(), vrrig.transform.position.y);
                            if (NameTagOptimize())
                            {
                                tmp.SafeSetFontStyle(activeFontStyle);
                                tmp.SafeSetFont(activeFont);
                            }
                            PlaceNameTag(nameTag, tmp, vrrig);
                        }
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void DisableVerifiedTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in verifiedNameTags)
                Object.Destroy(nametag.Value);

            verifiedNameTags.Clear();
        }
        public static void CrashedTags()
        {
            PruneRigObjects(crashedNameTags);

            staleRigBuffer.Clear();
            foreach (VRRig tagged in crashedNameTags.Keys)
                if (tagged.GetTruePing() <= 500)
                    staleRigBuffer.Add(tagged);

            foreach (VRRig recovered in staleRigBuffer)
            {
                Object.Destroy(crashedNameTags[recovered]);
                crashedNameTags.Remove(recovered);
            }

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!crashedNameTags.ContainsKey(vrrig))
                        {
                            int crashPower = vrrig.GetTruePing();
                            bool crashed = crashPower > 500;

                            if (crashed)
                            {
                                Color crashedColor = Color.yellow;
                                if (crashPower > 5000)
                                    crashedColor = Color.black;
                                else if (crashPower > 2500)
                                    crashedColor = Color.red;
                                else if (crashPower > 1500)
                                    crashedColor = new Color32(255, 128, 0, 255);

                                GameObject go = RegisterVisual(new GameObject("iiMenu_Crashedtag"));
                                go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);
                                TextMeshPro TextMeshPro = go.GetOrAddComponent<TextMeshPro>();
                                TextMeshPro.fontSize = 4.8f;
                                TextMeshPro.alignment = TextAlignmentOptions.Center;
                                TextMeshPro.color = crashedColor;
                                TextMeshPro.SafeSetText("Lagging");

                                TextMeshPro.SafeSetFontStyle(activeFontStyle);
                                TextMeshPro.SafeSetFont(activeFont);

                                crashedNameTags.Add(vrrig, go);
                            }
                        }

                        if (crashedNameTags.TryGetValue(vrrig, out GameObject nameTag))
                        {
                            double crashPower = Math.Abs(vrrig.velocityHistoryList[0].time * 1000 - PhotonNetwork.ServerTimestamp);

                            Color crashedColor = Color.yellow;
                            if (crashPower > 2500)
                                crashedColor = Color.red;
                            else if (crashPower > 1500)
                                crashedColor = new Color32(255, 128, 0, 255);

                            TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();
                            tmp.color = crashedColor;
                            PlaceNameTag(nameTag, tmp, vrrig);
                        }
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void DisableCrashedTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in crashedNameTags)
                Object.Destroy(nametag.Value);

            crashedNameTags.Clear();
        }

        public static string GetPrettyPlatform(VRRig vrrig)
        {
            Players.PlatformType platform = vrrig.GetPlatform();

            return platform switch
            {
                Players.PlatformType.Rift => "<color=#00FFFF>Rift</color>",
                Players.PlatformType.Steam => "<color=blue>Steam</color>",
                Players.PlatformType.Quest => "<color=green>Quest</color>",
                _ => platform.ToString(),
            };
        }

        public static string GetPrettyPing(VRRig vrrig)
        {
            int ping = vrrig.GetPing();

            return ping < 300 ? $"<color=green>{ping}</color>" : ping < 1000 ? $"<color=yellow>{ping}</color>" : $"<color=red>{ping}</color>";
        }

        public static string GetPrettyFPS(VRRig vrrig, bool target = false)
        {
            int fps = target ? vrrig.GetTargetFPS() : vrrig.GetFPS();

            return fps < 30 ? $"<color=red>{fps}</color>" : fps < 60 ? $"<color=yellow>{fps}</color>" : $"<color=green>{fps}</color>";
        }

        public static void CompactTags()
        {
            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;
            int tagLayer = hoc ? 19 : 0;

            List<KeyValuePair<VRRig, GameObject>> nametagsCopy = compactNameTags.ToList();
            foreach (var nametag in nametagsCopy.Where(nametag => !Players.ActiveRigs.Contains(nametag.Key)))
            {
                Object.Destroy(nametag.Value);
                if (compactTagBackgrounds.TryGetValue(nametag.Key, out GameObject staleBackground))
                    Object.Destroy(staleBackground);
                compactNameTags.Remove(nametag.Key);
                compactTagBackgrounds.Remove(nametag.Key);
            }

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.IsLocal() || selfNameTag)
                    {
                        bool hasTag = compactNameTags.TryGetValue(vrrig, out GameObject existingText) && existingText != null;
                        bool hasBackground = compactTagBackgrounds.TryGetValue(vrrig, out GameObject existingBackground) && existingBackground != null;
                        if (!hasTag || !hasBackground)
                        {
                            if (compactNameTags.TryGetValue(vrrig, out GameObject brokenText) && brokenText != null)
                                Object.Destroy(brokenText);
                            if (compactTagBackgrounds.TryGetValue(vrrig, out GameObject brokenBackground) && brokenBackground != null)
                                Object.Destroy(brokenBackground);
                            compactNameTags.Remove(vrrig);
                            compactTagBackgrounds.Remove(vrrig);

                            GameObject textContainer = RegisterVisual(new GameObject("iiMenu_vrctag_text"));

                            GameObject infoTag = new GameObject("infotag");
                            infoTag.transform.parent = textContainer.transform;
                            infoTag.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                            infoTag.transform.localScale = Vector3.one;
                            TextMeshPro infoMesh = infoTag.AddComponent<TextMeshPro>();
                            infoMesh.fontSize = 2.4f;
                            infoMesh.alignment = TextAlignmentOptions.Center;
                            infoMesh.color = Color.white;
                            infoMesh.richText = true;

                            GameObject nameTag = new GameObject("nametag");
                            nameTag.transform.parent = textContainer.transform;
                            nameTag.transform.localPosition = Vector3.zero;
                            nameTag.transform.localScale = Vector3.one;
                            TextMeshPro nameMesh = nameTag.AddComponent<TextMeshPro>();
                            nameMesh.fontSize = 3.2f;
                            nameMesh.alignment = TextAlignmentOptions.Center;
                            nameMesh.richText = true;

                            GameObject bgContainer = RegisterVisual(new GameObject("iiMenu_vrctag_background"));

                            GameObject infoBg = new GameObject("infobg");
                            infoBg.transform.parent = bgContainer.transform;
                            infoBg.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                            infoBg.transform.localScale = Vector3.one;
                            infoBg.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                            LineRenderer rendererInfo = infoBg.AddComponent<LineRenderer>();
                            rendererInfo.material.shader = nameTagChams ? LoadAsset<Shader>("Chams") : GameObj.FindShader("Sprites/Default");
                            rendererInfo.material.color = new Color(0.2f, 0.2f, 0.2f, 0.6f);
                            rendererInfo.numCapVertices = 10;
                            rendererInfo.numCornerVertices = 5;
                            rendererInfo.useWorldSpace = false;
                            rendererInfo.positionCount = 2;
                            rendererInfo.startWidth = 0.05f;
                            rendererInfo.endWidth = 0.05f;
                            rendererInfo.sortingOrder = -1;

                            GameObject nameBg = new GameObject("namebg");
                            nameBg.transform.parent = bgContainer.transform;
                            nameBg.transform.localPosition = Vector3.zero;
                            nameBg.transform.localScale = Vector3.one;
                            nameBg.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                            LineRenderer rendererName = nameBg.AddComponent<LineRenderer>();
                            rendererName.material.shader = nameTagChams ? LoadAsset<Shader>("Chams") : GameObj.FindShader("Sprites/Default");
                            rendererName.material.color = new Color(0.2f, 0.2f, 0.2f, 0.6f);
                            rendererName.numCapVertices = 10;
                            rendererName.numCornerVertices = 5;
                            rendererName.useWorldSpace = false;
                            rendererName.positionCount = 2;
                            rendererName.startWidth = 0.1f;
                            rendererName.endWidth = 0.1f;
                            rendererName.sortingOrder = -1;

                            compactNameTags[vrrig] = textContainer;
                            compactTagBackgrounds[vrrig] = bgContainer;
                        }

                        GameObject textCont = compactNameTags[vrrig];
                        GameObject bgCont = compactTagBackgrounds[vrrig];

                        Transform infoTextTr = textCont.transform.Find("infotag");
                        Transform nameTextTr = textCont.transform.Find("nametag");
                        Transform infoBgTr = bgCont.transform.Find("infobg");
                        Transform nameBgTr = bgCont.transform.Find("namebg");

                        if (infoTextTr == null || nameTextTr == null || infoBgTr == null || nameBgTr == null)
                        {
                            Object.Destroy(textCont);
                            Object.Destroy(bgCont);
                            compactNameTags.Remove(vrrig);
                            compactTagBackgrounds.Remove(vrrig);
                            continue;
                        }

                        textCont.layer = tagLayer;
                        bgCont.layer = tagLayer;
                        infoTextTr.gameObject.layer = tagLayer;
                        nameTextTr.gameObject.layer = tagLayer;
                        infoBgTr.gameObject.layer = tagLayer;
                        nameBgTr.gameObject.layer = tagLayer;

                        List<string> infoParts = new List<string>();

                        if (vrrig.GetTruePing() > 2500 && !vrrig.IsLocal())
                            infoParts.Add("[<color=red>Unresponsive</color>]");

                        string compactCreationDate = GetCreationDate(vrrig.GetPlayer().UserId, null, "MMM dd, yyyy");
                        if (compactCreationDate != "Error")
                            infoParts.Add($"[<color=#00FFFF>{compactCreationDate}</color>]");

                        infoParts.Add($"[{GetPrettyPlatform(vrrig)}]");
                        infoParts.Add($"[Ping: {GetPrettyPing(vrrig)}]");
                        infoParts.Add($"[FPS: {GetPrettyFPS(vrrig)}/{GetPrettyFPS(vrrig, true)}]");

                        if (vrrig.IsVIMSubscriber())
                            infoParts.Add("[<color=yellow>VIM Subscriber</color>]");

                        if (vrrig.GetPlayer().IsMasterClient)
                            infoParts.Add("[<color=#00FFFF>Master</color>]");

                        string tagText = string.Join(" | ", infoParts);

                        TextMeshPro tm = infoTextTr.GetComponent<TextMeshPro>();
                        if (NameTagOptimize())
                        {
                            tm.SafeSetText(tagText);
                            tm.SafeSetFontStyle(activeFontStyle);
                            tm.SafeSetFont(activeFont);
                        }
                        if (nameTagChams)
                            tm.Chams();

                        float textWidth = tm.GetPreferredValues(NoRichtextTags(tagText)).x * 0.65f;
                        float bgHeight = textWidth + 0.15f;

                        string playerName = CleanPlayerName(vrrig.GetPlayer().NickName);
                        TextMeshPro nameTm = nameTextTr.GetComponent<TextMeshPro>();

                        if (NameTagOptimize())
                        {
                            nameTm.SafeSetText(playerName);
                            nameTm.SafeSetFontStyle(activeFontStyle);
                            nameTm.SafeSetFont(activeFont);
                        }
                        if (nameTagChams)
                            nameTm.Chams();
                        nameTm.color = ThemedColor(vrrig.playerColor, vrrig.transform.position.y);

                        float nameTextWidth = nameTm.GetPreferredValues(playerName).x * 0.5f;
                        float nameBgHeight = nameTextWidth + 0.2f;

                        Color nameBgColor = DarkenColor(vrrig.playerColor);
                        nameBgColor.a = 0.6f;
                        nameBgTr.GetComponent<LineRenderer>().material.color = nameBgColor;

                        float finalScale = 0.15f * vrrig.scaleFactor;
                        textCont.transform.localScale = new Vector3(finalScale, finalScale, finalScale);
                        bgCont.transform.localScale = new Vector3(finalScale, finalScale, finalScale);

                        LineRenderer infoRenderer = infoBgTr.GetComponent<LineRenderer>();
                        infoRenderer.startWidth = 0.05f * vrrig.scaleFactor;
                        infoRenderer.endWidth = 0.05f * vrrig.scaleFactor;
                        infoRenderer.SetPosition(0, new Vector3(0f, -bgHeight, 0f));
                        infoRenderer.SetPosition(1, new Vector3(0f, bgHeight, 0f));

                        LineRenderer nameRenderer = nameBgTr.GetComponent<LineRenderer>();
                        nameRenderer.startWidth = 0.1f * vrrig.scaleFactor;
                        nameRenderer.endWidth = 0.1f * vrrig.scaleFactor;
                        nameRenderer.SetPosition(0, new Vector3(0f, -nameBgHeight, 0f));
                        nameRenderer.SetPosition(1, new Vector3(0f, nameBgHeight, 0f));

                        Vector3 tagPosition = GetNameTagPosition(vrrig);

                        textCont.transform.position = tagPosition;
                        textCont.transform.LookAt(References.MainCamera.transform.position);
                        textCont.transform.Rotate(0f, 180f, 0f);

                        bgCont.transform.SetPositionAndRotation(tagPosition + textCont.transform.forward * 0.01f, textCont.transform.rotation);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void DisableCompactTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in compactNameTags)
                Object.Destroy(nametag.Value);

            foreach (KeyValuePair<VRRig, GameObject> background in compactTagBackgrounds)
                Object.Destroy(background.Value);

            compactNameTags.Clear();
            compactTagBackgrounds.Clear();
        }

        public static void MinecraftTags()
        {
            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;

            List<KeyValuePair<VRRig, GameObject>> tagCopy = minecraftNameTags.ToList();
            foreach (var tag in tagCopy.Where(tag => !Players.ActiveRigs.Contains(tag.Key)))
            {
                Object.Destroy(tag.Value);
                Object.Destroy(minecraftTagBackgrounds[tag.Key]);
                minecraftNameTags.Remove(tag.Key);
                minecraftTagBackgrounds.Remove(tag.Key);
            }

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (vrrig.isLocal && !selfNameTag)
                    continue;

                if (!minecraftNameTags.ContainsKey(vrrig))
                {
                    GameObject tagContainer = RegisterVisual(new GameObject("iiMenu_MinecraftTag"));
                    if (hoc)
                        tagContainer.layer = 19;

                    GameObject textobj = new GameObject("text");
                    textobj.transform.SetParent(tagContainer.transform, false);
                    TextMeshPro text = textobj.AddComponent<TextMeshPro>();
                    text.fontSize = 2.6f;
                    text.alignment = TextAlignmentOptions.Center;
                    text.color = Color.white;
                    text.richText = false;

                    GameObject background = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.Destroy(background.GetComponent<Collider>());
                    background.name = "bg";
                    background.transform.SetParent(tagContainer.transform, false);
                    background.transform.localPosition = new Vector3(0, 0, 0.01f);
                    background.GetComponent<Renderer>().material.shader = GameObj.FindShader("GUI/Text Shader");
                    background.GetComponent<Renderer>().material.color = new Color32(0, 0, 0, 128);

                    minecraftNameTags.Add(vrrig, tagContainer);
                    minecraftTagBackgrounds.Add(vrrig, background);
                }

                GameObject container = minecraftNameTags[vrrig];
                GameObject bg = minecraftTagBackgrounds[vrrig];

                TextMeshPro tmp = container.transform.Find("text").GetComponent<TextMeshPro>();

                if (NameTagOptimize())
                {
                    tmp.SafeSetText(CleanPlayerName(GetPlayerFromVRRig(vrrig).NickName));
                    tmp.SafeSetFontStyle(FontStyles.Normal);
                    tmp.SafeSetFont(Minecraft);
                    tmp.margin = Vector4.zero;
                }
                if (nameTagChams)
                    tmp.Chams();

                Vector2 size = tmp.textBounds.size;
                float paddingX = 0.1f;
                float paddingY = 0.03f;

                bg.transform.localScale = new Vector3(size.x + paddingX, size.y + paddingY, 1f);
                bg.transform.localPosition = new Vector3(tmp.textBounds.center.x, tmp.textBounds.center.y, 0.01f);

                container.transform.localScale = new Vector3(0.3f, 0.3f, 0.3f) * vrrig.scaleFactor;

                Vector3 tagPosition = GetNameTagPosition(vrrig);
                container.transform.position = tagPosition;
                container.transform.LookAt(References.MainCamera.transform.position);
                container.transform.Rotate(0f, 180f, 0f);

                container.layer = hoc ? 19 : container.layer;
                bg.layer = hoc ? 19 : bg.layer;
            }
        }

        public static void DisableMinecraftTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> tag in minecraftNameTags)
                Object.Destroy(tag.Value);

            foreach (KeyValuePair<VRRig, GameObject> bg in minecraftTagBackgrounds)
                Object.Destroy(bg.Value);

            minecraftNameTags.Clear();
            minecraftTagBackgrounds.Clear();
        }

        public static void CastingTags()
        {
            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;

            PruneRigObjects(castingNameTags);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                try
                {
                    if (!vrrig.isLocal || selfNameTag)
                    {
                        if (!castingNameTags.ContainsKey(vrrig))
                        {
                            GameObject go = RegisterVisual(new GameObject("iiMenu_CastingTag"));
                            go.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);

                            TextMeshPro text = go.AddComponent<TextMeshPro>();
                            text.fontSize = 4.8f;
                            text.alignment = TextAlignmentOptions.Center;
                            text.richText = true;

                            text.spriteAsset = InfoSprites;

                            castingNameTags.Add(vrrig, go);
                        }

                        GameObject nameTag = castingNameTags[vrrig];
                        TextMeshPro tmp = nameTag.GetOrAddComponent<TextMeshPro>();

                        nameTag.layer = hoc ? 19 : 0;

                        if (NameTagOptimize())
                        {
                            string sprite = $"<size=120%><sprite name=\"{vrrig.GetPlatform()}\"></size>";
                            string playerName = CleanPlayerName(GetPlayerFromVRRig(vrrig).NickName);

                            tmp.SafeSetText($"{sprite}<space=-0.2em>{playerName}");

                            tmp.color = Color.white;

                            tmp.SafeSetFontStyle(activeFontStyle);
                            tmp.SafeSetFont(activeFont);
                        }

                        PlaceNameTag(nameTag, tmp, vrrig);
                    }
                }
                catch (Exception swallowed) { Logs.Debug(swallowed); }
            }
        }

        public static void DisableCastingTags()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in castingNameTags)
                Object.Destroy(nametag.Value);

            castingNameTags.Clear();
        }

        public static void FixRigColors()
        {
            foreach (var vrrig in Players.ActiveRigs.Where(vrrig => vrrig.mainSkin.sharedMaterial.name.Contains("gorilla_body") && vrrig.mainSkin.sharedMaterial.shader == GameObj.FindShader("GorillaTag/UberShader")))
                vrrig.mainSkin.material.color = vrrig.playerColor;
        }
        public static void EnableRemoveLeaves()
        {
            GameObject Forest = GetObject("Environment Objects/LocalObjects_Prefab/Forest");
            if (Forest != null)
            {
                for (int i = 0; i < Forest.transform.childCount; i++)
                {
                    GameObject v = Forest.transform.GetChild(i).gameObject;
                    if (v.name.Contains(LeavesName))
                    {
                        v.SetActive(false);
                        leaves.Add(v);
                    }
                }
            }

            GameObject RankedForest = GetObject("RankedMain/Ranked_Layout/Ranked_Forest_prefab");
            if (RankedForest != null)
            {
                for (int i = 0; i < RankedForest.transform.childCount; i++)
                {
                    GameObject v = RankedForest.transform.GetChild(i).gameObject;
                    if (v.name.Contains(LeavesName))
                    {
                        v.SetActive(false);
                        leaves.Add(v);
                    }
                }
            }
        }

        public static void DisableRemoveLeaves()
        {
            foreach (GameObject l in leaves)
                l.SetActive(true);

            leaves.Clear();
        }

        public static void EnableStreamerRemoveLeaves()
        {
            GameObject Forest = GetObject("Environment Objects/LocalObjects_Prefab/Forest");
            if (Forest != null)
            {
                for (int i = 0; i < Forest.transform.childCount; i++)
                {
                    GameObject v = Forest.transform.GetChild(i).gameObject;
                    if (v.name.Contains(LeavesName))
                    {
                        v.layer = 21;
                        leaves.Add(v);
                    }
                }
            }

            GameObject RankedForest = GetObject("RankedMain/Ranked_Layout/Ranked_Forest_prefab");
            if (RankedForest != null)
            {
                for (int i = 0; i < RankedForest.transform.childCount; i++)
                {
                    GameObject v = RankedForest.transform.GetChild(i).gameObject;
                    if (v.name.Contains(LeavesName))
                    {
                        v.layer = 21;
                        leaves.Add(v);
                    }
                }
            }
        }

        public static void DisableStreamerRemoveLeaves()
        {
            foreach (GameObject l in leaves)
                l.layer = 0;

            leaves.Clear();
        }
        public static void DisableCosmetics()
        {
            try
            {
                Transform HeadCosmetics = References.LocalRig.mainCamera.transform.Find("HeadCosmetics");
                Transform Head = References.LocalRig.transform.Find("rig/head");
                foreach (GameObject Cosmetic in References.LocalRig.cosmetics)
                {
                    if (Cosmetic.activeSelf && (Cosmetic.transform.parent == HeadCosmetics || Cosmetic.transform.parent == Head))
                    {
                        cosmetics.Add(Cosmetic);
                        Cosmetic.SetActive(false);
                    }
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void EnableCosmetics()
        {
            foreach (GameObject c in cosmetics)
                c.SetActive(true);

            cosmetics.Clear();
        }
        public static void Xray()
        {
            if (rightTrigger > 0.5f)
            {
                if (disabledRenderers.Count <= 0)
                {
                    foreach (Renderer renderer in GetAllType<Renderer>().Where(rend => rend != null && rend.gameObject != null && !(rend is SkinnedMeshRenderer) && rend.enabled && rend.gameObject.activeSelf))
                    {
                        renderer.enabled = false;
                        disabledRenderers.Add(renderer);
                    }
                }
            }
            else
            {
                if (disabledRenderers.Count > 0)
                {
                    foreach (Renderer renderer in disabledRenderers.Where(rend => rend != null && rend.gameObject != null))
                        renderer.enabled = true;

                    disabledRenderers.Clear();
                }
            }
        }

        public static void NoSmoothRigs()
        {
            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                vrrig.lerpValueBody = 2f;
                vrrig.lerpValueFingers = 1f;
            }
        }

        public static void ReSmoothRigs()
        {
            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                vrrig.lerpValueBody = References.LocalRig.lerpValueBody;
                vrrig.lerpValueFingers = References.LocalRig.lerpValueFingers;
            }
        }
        public static IEnumerator LerpRig(VRRig rig)
        {
            Quaternion headStartRot = rig.head.rigTarget.localRotation;

            Vector3 syncStartPos = rig.transform.position;
            Quaternion syncStartRot = rig.transform.rotation;

            Vector3 leftHandStartPos = rig.leftHand.rigTarget.localPosition;
            Quaternion leftHandStartRot = rig.leftHand.rigTarget.localRotation;

            Vector3 rightHandStartPos = rig.rightHand.rigTarget.localPosition;
            Quaternion rightHandStartRot = rig.rightHand.rigTarget.localRotation;

            float startTime = Time.time;
            float length = 1f / PhotonNetwork.SerializationRate;

            while (Time.time < startTime + length)
            {
                float t = (Time.time - startTime) / length;

                rig.head.rigTarget.localRotation = Quaternion.Lerp(headStartRot, rig.head.syncRotation, t);

                rig.transform.position = Vector3.Lerp(syncStartPos, rig.syncPos, t);
                rig.transform.rotation = Quaternion.Lerp(syncStartRot, rig.syncRotation, t);

                rig.leftHand.rigTarget.localPosition = Vector3.Lerp(leftHandStartPos, rig.leftHand.syncPos, t);
                rig.leftHand.rigTarget.localRotation = Quaternion.Lerp(leftHandStartRot, rig.leftHand.syncRotation, t);

                rig.rightHand.rigTarget.localPosition = Vector3.Lerp(rightHandStartPos, rig.rightHand.syncPos, t);
                rig.rightHand.rigTarget.localRotation = Quaternion.Lerp(rightHandStartRot, rig.rightHand.syncRotation, t);

                yield return null;
            }

            rigLerpCoroutines.Remove(rig);
        }

        public static void BetterRigLerping(VRRig rig)
        {
            if (rigLerpCoroutines.TryGetValue(rig, out Coroutine coroutine))
                Coroutines.instance.StopCoroutine(coroutine);

            rigLerpCoroutines[rig] = Coroutines.instance.StartCoroutine(LerpRig(rig));
        }
        public static void CosmeticIndicators()
        {
            PruneRigObjects(cosmeticIndicators);

            List<(string codename, string name)> cosmetics = new List<(string codename, string name)>
            {
                ("LBAAD.", "admin"),
                ("LBAAK.", "stick"),
                ("LMAPY.", "forestguide"),
                ("LBADE.", "fingerpainter"),
                ("LBAGS.", "illustrator"),
                ("LBANI.", "aa"),
                ("LBARJ.", "gtwinner"),
                ("LMAWP.", "goldlemming")
            };

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                string currentCosmetic = null;
                foreach (var (codename, name) in cosmetics)
                {
                    if (vrrig.Cosmetics().Contains(codename))
                    {
                        currentCosmetic = name;
                        break;
                    }
                }

                if (!vrrig.isLocal && currentCosmetic != null)
                {
                    if (!cosmeticIndicators.TryGetValue(vrrig, out GameObject indicator))
                    {
                        indicator = RegisterVisual(GameObject.CreatePrimitive(PrimitiveType.Cube));
                        Object.Destroy(indicator.GetComponent<Collider>());

                        if (cosmeticMat == null)
                            cosmeticMat = new Material(LoadAsset<Shader>("Chams"));
                        indicator.GetComponent<Renderer>().material = cosmeticMat;
                        cosmeticIndicators.Add(vrrig, indicator);
                    }

                    if (!cosmeticTextures.TryGetValue(currentCosmetic, out Texture2D texture))
                    {
                        texture = LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/{currentCosmetic}.png", $"Images/Mods/Visuals/{currentCosmetic}.png");
                        cosmeticTextures.Add(currentCosmetic, texture);
                    }

                    indicator.GetComponent<Renderer>().material.mainTexture = texture;

                    indicator.transform.localScale = new Vector3(0.5f, 0.5f, 0.01f) * vrrig.scaleFactor;
                    indicator.transform.position = GetIndicatorPosition(vrrig);
                    indicator.transform.LookAt(References.HeadCollider.transform.position);
                }
                else if (currentCosmetic == null && cosmeticIndicators.TryGetValue(vrrig, out GameObject staleIndicator))
                {
                    Object.Destroy(staleIndicator);
                    cosmeticIndicators.Remove(vrrig);
                }
            }
        }

        public static void DisableCosmeticIndicators()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in cosmeticIndicators)
                Object.Destroy(nametag.Value);

            cosmeticIndicators.Clear();
        }

        private static Texture2D GetPlatformTexture(VRRig rig)
        {
            return rig.GetPlatform() switch
            {
                Players.PlatformType.Steam => LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/steam.png", "Images/Mods/Visuals/steam.png"),
                Players.PlatformType.Quest => LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/meta.png", "Images/Mods/Visuals/meta.png"),
                Players.PlatformType.Rift => LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/oculus.png", "Images/Mods/Visuals/oculus.png"),
                Players.PlatformType.PC => LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/pc.png", "Images/Mods/Visuals/pc.png"),
                _ => LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/unknown.png", "Images/Mods/Visuals/unknown.png"),
            };
        }

        public static void PlatformIndicators()
        {
            PruneRigObjects(platformIndicators);

            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal || selfNameTag))
                    continue;

                if (!platformIndicators.TryGetValue(vrrig, out GameObject indicator))
                {
                    indicator = RegisterVisual(GameObject.CreatePrimitive(PrimitiveType.Cube));
                    Object.Destroy(indicator.GetComponent<Collider>());

                    if (platformMat == null)
                    {
                        platformMat = new Material(GameObj.FindShader("Universal Render Pipeline/Unlit"));

                        platformMat.SetFloat("_Surface", 1);
                        platformMat.SetFloat("_Blend", 0);
                        platformMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                        platformMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        platformMat.SetFloat("_ZWrite", 0);
                        platformMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        platformMat.renderQueue = (int)RenderQueue.Transparent;
                    }
                    indicator.GetComponent<Renderer>().material = platformMat;
                    platformIndicators.Add(vrrig, indicator);
                }

                Material indicatorMaterial = indicator.GetComponent<Renderer>().material;
                indicatorMaterial.mainTexture = GetPlatformTexture(vrrig);
                indicatorMaterial.color = vrrig.GetColor();

                indicator.transform.localScale = new Vector3(0.5f, 0.5f, 0.01f) * vrrig.scaleFactor;
                indicator.transform.position = GetIndicatorPosition(vrrig);
                indicator.transform.LookAt(References.HeadCollider.transform.position);
            }
        }

        public static void PlatformESP()
        {
            PruneRigObjects(platformIndicators);

            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal || selfNameTag))
                    continue;

                if (!platformIndicators.TryGetValue(vrrig, out GameObject indicator))
                {
                    indicator = RegisterVisual(GameObject.CreatePrimitive(PrimitiveType.Quad));
                    Object.Destroy(indicator.GetComponent<Collider>());

                    indicator.GetComponent<Renderer>().material.shader = GameObj.FindShader("GUI/Text Shader");

                    if (platformEspMat == null)
                        platformEspMat = new Material(GameObj.FindShader("GUI/Text Shader"));

                    indicator.GetComponent<Renderer>().material = platformEspMat;
                    platformIndicators.Add(vrrig, indicator);
                }

                Material indicatorMaterial = indicator.GetComponent<Renderer>().material;
                indicatorMaterial.mainTexture = GetPlatformTexture(vrrig);
                indicatorMaterial.color = vrrig.GetColor();

                indicator.transform.localScale = new Vector3(0.5f, 0.5f, 0.01f) * vrrig.scaleFactor;
                indicator.transform.position = GetIndicatorPosition(vrrig);
                indicator.transform.LookAt(References.HeadCollider.transform.position);
            }
        }

        public static void DisablePlatformIndicators()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in platformIndicators)
                Object.Destroy(nametag.Value);

            platformIndicators.Clear();
        }
        public static void VoiceIndicators()
        {
            PruneRigObjects(voiceIndicators);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (!vrrig.isLocal || selfNameTag)
                {
                    float size = 0f;
                    GorillaSpeakerLoudness recorder = vrrig.GetComponent<GorillaSpeakerLoudness>();
                    if (recorder != null)
                        size = recorder.Loudness * 3f;

                    if (size > 0f)
                    {
                        if (!voiceIndicators.TryGetValue(vrrig, out GameObject volIndicator))
                        {
                            volIndicator = RegisterVisual(GameObject.CreatePrimitive(PrimitiveType.Cube));
                            Object.Destroy(volIndicator.GetComponent<Collider>());

                            if (voiceMat == null)
                            {
                                voiceMat = new Material(GameObj.FindShader("Universal Render Pipeline/Unlit"));

                                if (voiceTxt == null)
                                    voiceTxt = LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/speak.png", $"Images/Mods/Visuals/speak.png");

                                voiceMat.mainTexture = voiceTxt;

                                voiceMat.SetFloat("_Surface", 1);
                                voiceMat.SetFloat("_Blend", 0);
                                voiceMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                                voiceMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                                voiceMat.SetFloat("_ZWrite", 0);
                                voiceMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                                voiceMat.renderQueue = (int)RenderQueue.Transparent;
                            }
                            volIndicator.GetComponent<Renderer>().material = voiceMat;
                            voiceIndicators.Add(vrrig, volIndicator);
                        }

                        volIndicator.GetComponent<Renderer>().material.color = vrrig.GetColor();
                        volIndicator.transform.localScale = new Vector3(size, size, 0.01f) * vrrig.scaleFactor;
                        volIndicator.transform.position = GetIndicatorPosition(vrrig);
                        volIndicator.transform.LookAt(References.HeadCollider.transform.position);
                    }
                    else
                    {
                        if (voiceIndicators.TryGetValue(vrrig, out GameObject existing))
                        {
                            Object.Destroy(existing);
                            voiceIndicators.Remove(vrrig);
                        }
                    }
                }
            }
        }

        public static void VoiceESP()
        {
            PruneRigObjects(voiceIndicators);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (!vrrig.isLocal)
                {
                    float size = vrrig.GetRecorderLoudness() * 3f;
                    if (size > 0f)
                    {
                        if (!voiceIndicators.TryGetValue(vrrig, out GameObject volIndicator))
                        {
                            volIndicator = RegisterVisual(GameObject.CreatePrimitive(PrimitiveType.Quad));
                            Object.Destroy(volIndicator.GetComponent<Collider>());

                            if (voiceEspMat == null)
                                voiceEspMat = new Material(GameObj.FindShader("GUI/Text Shader"));

                            if (voiceTxt == null)
                                voiceTxt = LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/speak.png", $"Images/Mods/Visuals/speak.png");

                            voiceEspMat.mainTexture = voiceTxt;

                            volIndicator.GetComponent<Renderer>().material = voiceEspMat;
                            voiceIndicators.Add(vrrig, volIndicator);
                        }

                        volIndicator.GetComponent<Renderer>().material.color = vrrig.GetColor();
                        volIndicator.transform.localScale = new Vector3(size, size, 0.01f) * vrrig.scaleFactor;
                        volIndicator.transform.position = GetIndicatorPosition(vrrig);
                        volIndicator.transform.LookAt(References.HeadCollider.transform.position);
                    }
                    else
                    {
                        if (voiceIndicators.TryGetValue(vrrig, out GameObject existing))
                        {
                            Object.Destroy(existing);
                            voiceIndicators.Remove(vrrig);
                        }
                    }
                }
            }
        }

        public static void DisableVoiceIndicators()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in voiceIndicators)
                Object.Destroy(nametag.Value);

            voiceIndicators.Clear();
        }

        private static readonly Dictionary<VRRig, GameObject> speechBubbles = new Dictionary<VRRig, GameObject>();
        private static Material bubbleMat;
        private static Texture2D bubbleTxt;

        public static void SpeechBubbleIndicators()
        {
            PruneRigObjects(speechBubbles);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (vrrig.isLocal && !selfNameTag)
                    continue;

                if (vrrig.GetRecorderLoudness() > 0f)
                {
                    if (!speechBubbles.TryGetValue(vrrig, out GameObject bubble))
                    {
                        bubble = RegisterVisual(GameObject.CreatePrimitive(PrimitiveType.Cube));
                        Object.Destroy(bubble.GetComponent<Collider>());

                        if (bubbleMat == null)
                        {
                            bubbleMat = new Material(GameObj.FindShader("Universal Render Pipeline/Unlit"));

                            if (bubbleTxt == null)
                                bubbleTxt = LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/tf2bubble.png", "Images/Mods/Visuals/tf2bubble.png");

                            bubbleMat.mainTexture = bubbleTxt;

                            bubbleMat.SetFloat("_Surface", 1);
                            bubbleMat.SetFloat("_Blend", 0);
                            bubbleMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                            bubbleMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                            bubbleMat.SetFloat("_ZWrite", 0);
                            bubbleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                            bubbleMat.renderQueue = (int)RenderQueue.Transparent;
                        }
                        bubble.GetComponent<Renderer>().material = bubbleMat;
                        speechBubbles.Add(vrrig, bubble);
                    }

                    bubble.transform.localScale = new Vector3(0.35f, 0.35f, 0.01f) * vrrig.scaleFactor;
                    bubble.transform.position = GetIndicatorPosition(vrrig);
                    bubble.transform.LookAt(References.HeadCollider.transform.position);
                }
                else if (speechBubbles.TryGetValue(vrrig, out GameObject existing))
                {
                    Object.Destroy(existing);
                    speechBubbles.Remove(vrrig);
                }
            }
        }

        public static void DisableSpeechBubbles()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in speechBubbles)
                Object.Destroy(nametag.Value);

            speechBubbles.Clear();
        }

        private static GameObject tf2HudCanvas;
        private class TabStats
        {
            public float score;
            public int tags, jukes, lastStanding;
            public bool threatened;
            public float jukeCheckAt;
        }

        private class TabRow
        {
            public RectTransform rect;
            public Image background;
            public RawImage avatar, platform;
            public TextMeshProUGUI name, score;
            public Image[] bars = new Image[4];
            public VRRig rig;
        }

        private class TabTeam
        {
            public RectTransform rect;
            public Image bar;
            public RawImage icon;
            public TextMeshProUGUI title, count, score, nameColumn, scoreColumn;
            public readonly List<TabRow> rows = new List<TabRow>();
        }

        private const float TabWidth = 1476f, TabHeight = 1018f, TabJukeRange = 3f;

        private static readonly Dictionary<string, TabStats> tabStats = new Dictionary<string, TabStats>();
        private static string tabRoom, tabLastSurvivor;

        private static GameObject tabCanvas;
        private static RectTransform tabRoot, tabCursor;
        private static LineRenderer tabPointer;
        private static TabTeam tabLeft, tabRight;
        private static GameObject tabDetails;
        private static TextMeshProUGUI tabDetailName, tabDetailStats;
        private static RenderTexture tabViewTexture;
        private static Camera tabViewCamera;
        private static Material tabMaterial;
        private static VRRig tabHovered;
        private static bool tabShown, tabCursorWasVisible;
        private static CursorLockMode tabCursorLock;

        private static TabStats TabStatsFor(string userId)
        {
            if (!tabStats.TryGetValue(userId, out TabStats stats))
                tabStats[userId] = stats = new TabStats();
            return stats;
        }

        public static void TabMenuTag(NetPlayer tagger)
        {
            if (Manager.GetIndex("TF2 Tab Menu")?.enabled == true && tagger?.UserId != null)
                TabStatsFor(tagger.UserId).tags++;
        }

        public static void Tf2TabMenu()
        {
            if (!Networking.InRoom || ManagerRegistry.GorillaGameManager == null)
            {
                SetTabShown(false);
                return;
            }

            if (tabRoom != PhotonNetwork.CurrentRoom.Name)
            {
                tabRoom = PhotonNetwork.CurrentRoom.Name;
                tabStats.Clear();
                tabLastSurvivor = null;
            }

            TrackTabStats();

            bool held = XRSettings.isDeviceActive
                ? leftJoystickClick
                : !inTextInput && UnityInput.GetKey(UnityEngine.InputSystem.Key.Tab);

            SetTabShown(held);
            if (held)
                DrawTabMenu();
        }

        private static void TrackTabStats()
        {
            List<NetPlayer> infected = InfectedList();
            List<VRRig> rigs = Players.ActiveRigs.Where(rig => rig != null && rig.GetPlayer()?.UserId != null).ToList();
            List<VRRig> taggedRigs = rigs.Where(rig => infected.Contains(rig.GetPlayer())).ToList();

            foreach (VRRig rig in rigs)
            {
                TabStats stats = TabStatsFor(rig.GetPlayer().UserId);
                bool tagged = taggedRigs.Contains(rig);
                stats.score = Mathf.Max(0f, stats.score + (tagged ? -Time.deltaTime : Time.deltaTime));

                if (tagged)
                {
                    stats.threatened = false;
                    stats.jukeCheckAt = 0f;
                    continue;
                }

                bool near = taggedRigs.Any(other => Vector3.Distance(other.transform.position, rig.transform.position) <= TabJukeRange);
                if (stats.threatened && !near)
                    stats.jukeCheckAt = Time.time + 0.5f;
                stats.threatened = near;

                // The infected list can arrive after the tagger has already moved away, so the juke counts a moment later
                if (stats.jukeCheckAt > 0f && Time.time >= stats.jukeCheckAt)
                {
                    stats.jukes++;
                    stats.jukeCheckAt = 0f;
                }
            }

            bool infection = ManagerRegistry.GorillaGameManager is GorillaTagManager tagManager && !tagManager.isCurrentlyTag;
            List<VRRig> survivors = rigs.Where(rig => !taggedRigs.Contains(rig)).ToList();
            if (!infection || survivors.Count != 1 || rigs.Count < 3)
            {
                if (survivors.Count > 1)
                    tabLastSurvivor = null;
                return;
            }

            string survivor = survivors[0].GetPlayer().UserId;
            if (tabLastSurvivor != survivor)
            {
                tabLastSurvivor = survivor;
                TabStatsFor(survivor).lastStanding++;
            }
        }

        private static RectTransform TabRect(Transform parent, string name, float x, float y, float width, float height)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static Image TabBox(Transform parent, float x, float y, float width, float height, Color color)
        {
            Image image = TabRect(parent, "Box", x, y, width, height).gameObject.AddComponent<Image>();
            image.material = tabMaterial;
            image.color = color;
            return image;
        }

        private static RawImage TabPicture(Transform parent, float x, float y, float width, float height, Texture texture)
        {
            RawImage image = TabRect(parent, "Picture", x, y, width, height).gameObject.AddComponent<RawImage>();
            image.material = tabMaterial;
            image.texture = texture;
            return image;
        }

        private static TextMeshProUGUI TabText(Transform parent, float x, float y, float width, float height, float size, TextAlignmentOptions alignment)
        {
            TextMeshProUGUI text = TabRect(parent, "Text", x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            text.fontSize = size;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.richText = false;
            return text;
        }

        // Applied on every write, so changing a font setting shows up while the text is on screen. Player names are never translated
        private static void TabWrite(TextMeshProUGUI text, string value, bool translateText = true)
        {
            text.SafeSetFont(activeFont);
            text.SafeSetFontStyle(activeFontStyle);
            text.text = Extensions.Strings.FollowMenuSettings(value, translateText);
            Frontend.Core.FollowMenuSettings(text);
            text.fontMaterial.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
        }

        private static Texture2D TabImage(string name) =>
            LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/{name}.png", $"Images/Mods/Visuals/{name}.png");

        // Laid out in the left team's coordinates. The right team is mirrored, with its icon on the outside edge
        private static TabTeam BuildTabTeam(bool right)
        {
            TabTeam team = new TabTeam { rect = TabRect(tabRoot, right ? "Right" : "Left", 0f, 0f, 720f, TabHeight) };
            team.rect.localPosition = Vector3.zero;

            TabBox(team.rect, right ? 92f : 152f, 50f, 500f, 98f, Color.white);
            team.bar = TabBox(team.rect, right ? 96f : 152f, 54f, 492f, 90f, Color.white);
            TabBox(team.rect, right ? 588f : 20f, right ? 22f : 14f, 134f, right ? 124f : 132f, Color.white);
            team.icon = TabPicture(team.rect, right ? 591f : 23f, right ? 25f : 17f, 128f, right ? 118f : 126f, null);

            float textX = right ? 260f : 194f;
            TextAlignmentOptions side = right ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
            team.title = TabText(team.rect, textX, 56f, 300f, 54f, 50f, side);
            team.count = TabText(team.rect, textX, 106f, 300f, 30f, 24f, side);
            team.score = TabText(team.rect, right ? 118f : 440f, 60f, 190f, 78f, 62f, right ? TextAlignmentOptions.Left : TextAlignmentOptions.Right);

            team.nameColumn = TabText(team.rect, 156f, 162f, 200f, 20f, 16f, TextAlignmentOptions.Left);
            team.scoreColumn = TabText(team.rect, 500f, 162f, 96f, 20f, 16f, TextAlignmentOptions.Right);
            TabBox(team.rect, 36f, 182f, 684f, 2f, new Color32(215, 205, 190, 255));
            return team;
        }

        private static void BuildTabMenu()
        {
            tabMaterial = new Material(GameObj.FindShader("UI/Default"));
            tabMaterial.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);

            tabCanvas = new GameObject("iiMenu_TF2TabMenu") { layer = 5 };
            Canvas canvas = tabCanvas.AddComponent<Canvas>();
            if (XRSettings.isDeviceActive)
            {
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(TabWidth, TabHeight);
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 2;
            }

            tabRoot = TabRect(tabCanvas.transform, "Root", 0f, 0f, TabWidth, TabHeight);
            tabRoot.anchorMin = tabRoot.anchorMax = tabRoot.pivot = new Vector2(0.5f, 0.5f);
            tabRoot.anchoredPosition = Vector2.zero;

            TabBox(tabRoot, 22f, 96f, 1436f, 916f, new Color32(216, 204, 180, 255));
            TabBox(tabRoot, 25f, 99f, 1430f, 910f, new Color32(42, 38, 35, 245));

            tabLeft = BuildTabTeam(false);
            tabRight = BuildTabTeam(true);

            tabDetails = TabRect(tabRoot, "Details", 0f, 0f, TabWidth, TabHeight).gameObject;
            tabViewTexture = new RenderTexture(256, 320, 16, RenderTextureFormat.ARGB32);
            TabPicture(tabDetails.transform, 50f, 780f, 184f, 224f, tabViewTexture);
            TabBox(tabDetails.transform, 260f, 848f, 1080f, 60f, new Color32(216, 204, 180, 255));
            TabBox(tabDetails.transform, 263f, 851f, 1074f, 54f, new Color32(42, 38, 35, 255));
            tabDetailName = TabText(tabDetails.transform, 278f, 852f, 1040f, 52f, 40f, TextAlignmentOptions.Left);
            tabDetailStats = TabText(tabDetails.transform, 278f, 925f, 1040f, 60f, 30f, TextAlignmentOptions.Center);
            tabDetailStats.richText = true;

            GameObject cameraObject = new GameObject("iiMenu_TF2TabCamera");
            tabViewCamera = cameraObject.AddComponent<Camera>();
            tabViewCamera.targetTexture = tabViewTexture;
            tabViewCamera.clearFlags = CameraClearFlags.SolidColor;
            tabViewCamera.backgroundColor = new Color32(62, 56, 51, 255);
            tabViewCamera.fieldOfView = 40f;
            tabViewCamera.nearClipPlane = 0.05f;
            tabViewCamera.farClipPlane = 2f;
            tabViewCamera.cullingMask &= ~(1 << 5);
            tabViewCamera.depth = -50f;

            tabCursor = TabBox(tabRoot, 0f, 0f, 14f, 14f, Color.white).rectTransform;
            tabCursor.GetComponent<Image>().sprite = ProfilePicture.Circle;
            tabCursor.pivot = new Vector2(0.5f, 0.5f);

            if (XRSettings.isDeviceActive)
            {
                tabPointer = new GameObject("iiMenu_TF2TabPointer").AddComponent<LineRenderer>();
                tabPointer.material = new Material(GameObj.FindShader("GUI/Text Shader"));
                tabPointer.useWorldSpace = true;
                tabPointer.positionCount = 2;
                tabPointer.startWidth = tabPointer.endWidth = 0.005f;
                tabPointer.startColor = tabPointer.endColor = Color.white;
            }
        }

        private static void SetTabShown(bool shown)
        {
            if (shown && tabCanvas == null)
                BuildTabMenu();

            if (tabCanvas == null)
                return;

            if (shown != tabShown && !XRSettings.isDeviceActive)
            {
                if (shown)
                {
                    tabCursorWasVisible = Cursor.visible;
                    tabCursorLock = Cursor.lockState;
                }
                else
                {
                    Cursor.visible = tabCursorWasVisible;
                    Cursor.lockState = tabCursorLock;
                }
            }

            tabShown = shown;
            tabCanvas.SetActive(shown);
            tabPointer?.gameObject.SetActive(shown);
            if (!shown)
            {
                tabHovered = null;
                tabViewCamera.enabled = false;
            }
        }

        private static void FillTabTeam(TabTeam team, List<VRRig> rigs, string title, string image, Color color, Color nameColor, float x)
        {
            team.rect.anchoredPosition = new Vector2(x, 0f);
            TabWrite(team.nameColumn, "Name");
            TabWrite(team.scoreColumn, "Score");
            TabWrite(team.title, title);
            TabWrite(team.count, rigs.Count == 1 ? "1 player" : $"{rigs.Count} players");
            team.bar.color = color;
            team.icon.texture = TabImage(image);

            rigs = rigs.OrderByDescending(rig => TabStatsFor(rig.GetPlayer().UserId).score).ToList();
            TabWrite(team.score, Mathf.RoundToInt(rigs.Sum(rig => TabStatsFor(rig.GetPlayer().UserId).score)).ToString(), false);

            while (team.rows.Count < rigs.Count)
            {
                TabRow created = new TabRow { rect = TabRect(team.rect, "Row", 36f, 0f, 684f, 40f) };
                created.background = created.rect.gameObject.AddComponent<Image>();
                created.background.material = tabMaterial;
                created.platform = TabPicture(created.rect, 8f, 6f, 28f, 28f, null);
                created.avatar = TabPicture(created.rect, 76f, 4f, 32f, 32f, TabImage("furmat"));
                created.name = TabText(created.rect, 120f, 0f, 340f, 40f, 24f, TextAlignmentOptions.Left);
                created.score = TabText(created.rect, 464f, 0f, 96f, 40f, 24f, TextAlignmentOptions.Right);
                for (int i = 0; i < 4; i++)
                    created.bars[i] = TabBox(created.rect, 640f + i * 8f, 26f - i * 6f, 6f, 8f + i * 6f, Color.green);
                team.rows.Add(created);
            }

            float step = Mathf.Min(51f, 580f / Mathf.Max(rigs.Count, 1));
            for (int i = 0; i < team.rows.Count; i++)
            {
                TabRow row = team.rows[i];
                row.rect.gameObject.SetActive(i < rigs.Count);
                if (i >= rigs.Count)
                {
                    row.rig = null;
                    continue;
                }

                VRRig rig = rigs[i];
                row.rig = rig;
                row.rect.anchoredPosition = new Vector2(36f, -(186f + i * step));
                row.rect.localScale = new Vector3(1f, Mathf.Min(1f, step / 42f), 1f);
                row.background.color = rig == tabHovered ? new Color32(150, 140, 128, 220)
                    : rig.isLocal ? new Color32(120, 112, 102, 220) : new Color32(30, 27, 25, 180);
                row.platform.texture = GetPlatformTexture(rig);
                row.avatar.color = rig.playerColor;
                TabWrite(row.name, rig.GetPlayer().NickName, false);
                row.name.color = row.score.color = nameColor;
                TabWrite(row.score, Mathf.RoundToInt(TabStatsFor(rig.GetPlayer().UserId).score).ToString(), false);

                int ping = rig.isLocal ? PhotonNetwork.GetPing() : rig.GetPing();
                int strength = ping < 80 ? 4 : ping < 150 ? 3 : ping < 250 ? 2 : 1;
                for (int bar = 0; bar < 4; bar++)
                    row.bars[bar].color = bar < strength ? new Color32(40, 210, 60, 255) : new Color32(70, 70, 70, 255);
            }
        }

        private static void DrawTabMenu()
        {
            if (XRSettings.isDeviceActive)
            {
                Transform view = References.MainCamera.transform;
                float scale = scaleWithPlayer ? References.Player.scale : 1f;
                tabCanvas.transform.SetPositionAndRotation(view.TransformPoint(0f, -0.12f * scale, 1.2f), view.rotation);
                tabCanvas.transform.localScale = Vector3.one * 0.0009f * scale;
            }
            else
            {
                tabRoot.anchoredPosition = new Vector2(0f, -35f);
                tabRoot.localScale = Vector3.one * Mathf.Min(Screen.width / TabWidth, Screen.height / TabHeight) * 0.9f;
            }

            UpdateTabHover();

            GorillaTagManager tagManager = ManagerRegistry.GorillaGameManager as GorillaTagManager;
            GameModeType mode = ManagerRegistry.GorillaGameManager.GameType();
            bool teams = tagManager != null && (mode == GameModeType.Infection || mode == GameModeType.InfectionCompetitive ||
                mode == GameModeType.SuperInfect || mode == GameModeType.FreezeTag);
            bool rocks = teams && tagManager.isCurrentlyTag;

            List<NetPlayer> infected = InfectedList();
            List<VRRig> rigs = Players.ActiveRigs.Where(rig => rig != null && rig.GetPlayer()?.UserId != null).ToList();
            List<VRRig> tagged = teams ? rigs.Where(rig => infected.Contains(rig.GetPlayer())).ToList() : new List<VRRig>();

            FillTabTeam(tabLeft, rigs.Except(tagged).ToList(), "MONKES", "furmat", new Color32(160, 160, 160, 255), new Color32(225, 225, 225, 255), teams ? 0f : 368f);

            tabRight.rect.gameObject.SetActive(teams);
            if (teams)
                FillTabTeam(tabRight, tagged, rocks ? "ROCKS" : "LAVAS", rocks ? "rock" : "lava",
                    rocks ? new Color32(190, 55, 55, 255) : new Color32(255, 118, 8, 255),
                    rocks ? new Color32(255, 80, 80, 255) : new Color32(255, 140, 50, 255), 736f);

            UpdateTabDetails();
        }

        private static void UpdateTabHover()
        {
            Vector2? screen = null;
            Vector3? world = null;

            if (XRSettings.isDeviceActive)
            {
                var (_, _, _, forward, _) = GetTrueRightHand();
                Vector3 origin = References.RightHand.position;
                Vector3 end = origin + forward.normalized * 1.5f;
                Plane plane = new Plane(tabRoot.forward, tabRoot.position);
                if (plane.Raycast(new Ray(origin, forward.normalized), out float distance) && distance < 3f)
                    world = end = origin + forward.normalized * distance;

                tabPointer.SetPosition(0, origin);
                tabPointer.SetPosition(1, end);
            }
            else if (UnityEngine.InputSystem.Mouse.current != null)
            {
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
                screen = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
            }

            tabCursor.gameObject.SetActive(world.HasValue);
            if (world.HasValue)
            {
                tabCursor.position = world.Value;
                tabCursor.SetAsLastSibling();
            }

            // The details stay up while the pointer is between rows, so they do not flicker
            foreach (TabRow row in tabLeft.rows.Concat(tabRight.rows))
            {
                if (row.rig == null || !row.rect.gameObject.activeInHierarchy)
                    continue;

                bool over = screen.HasValue
                    ? RectTransformUtility.RectangleContainsScreenPoint(row.rect, screen.Value, null)
                    : world.HasValue && row.rect.rect.Contains(row.rect.InverseTransformPoint(world.Value));

                if (over)
                    tabHovered = row.rig;
            }
        }

        private static void UpdateTabDetails()
        {
            bool visible = tabHovered != null && tabHovered.headMesh != null && tabHovered.GetPlayer()?.UserId != null;
            tabDetails.SetActive(visible);
            tabViewCamera.enabled = visible;
            if (!visible)
                return;

            TabStats stats = TabStatsFor(tabHovered.GetPlayer().UserId);
            TabWrite(tabDetailName, tabHovered.GetPlayer().NickName, false);
            // Each piece is styled on its own, so redact and the case settings leave the color tags intact
            string Stat(string label, int value) =>
                $"{Extensions.Strings.FollowMenuSettings(label)} <color=#40c040>{Extensions.Strings.FollowMenuSettings(value.ToString(), false)}</color>";
            TabWrite(tabDetailStats, "", false);
            tabDetailStats.text = $"{Stat("Tags:", stats.tags)}          {Stat("Jukes:", stats.jukes)}          {Stat("LMS:", stats.lastStanding)}";

            Transform head = tabHovered.headMesh.transform;
            Vector3 forward = head.forward;
            forward.y = 0f;
            float size = tabHovered.scaleFactor;
            tabViewCamera.transform.position = head.position + forward.normalized * (1.2f * size) - Vector3.up * (0.1f * size);
            tabViewCamera.transform.LookAt(head.position - Vector3.up * (0.2f * size));
        }

        public static void DisableTf2TabMenu()
        {
            SetTabShown(false);

            if (tabViewCamera != null)
                Object.Destroy(tabViewCamera.gameObject);
            if (tabViewTexture != null)
                Object.Destroy(tabViewTexture);
            if (tabPointer != null)
                Object.Destroy(tabPointer.gameObject);
            if (tabCanvas != null)
                Object.Destroy(tabCanvas);
            if (tabMaterial != null)
                Object.Destroy(tabMaterial);

            tabCanvas = null;
            tabPointer = null;
            tabLeft = tabRight = null;
            tabStats.Clear();
            tabRoom = null;
        }

        private const float FeedLifetime = 6f;
        private const int FeedLimit = 5;

        private static readonly List<(GameObject row, float expires)> feedRows = new List<(GameObject, float)>();
        private static GameObject feedCanvas;
        private static RectTransform feedList;
        private static Material feedMaterial;
        private static Sprite feedSprite;

        public static void TagBroadcast(NetPlayer tagged, NetPlayer tagger)
        {
            if (tagged == null || tagger == null)
                return;

            TabMenuTag(tagger);
            if (Manager.GetIndex("TF2 Killfeed")?.enabled == true)
                AddFeedRow(tagger, tagged);
        }

        private static Sprite FeedSprite()
        {
            if (feedSprite != null)
                return feedSprite;

            const int size = 32, radius = 8;
            Texture2D mask = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(radius - (x + 0.5f), x + 0.5f - (size - radius), 0f);
                    float dy = Mathf.Max(radius - (y + 0.5f), y + 0.5f - (size - radius), 0f);
                    mask.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f)));
                }

            mask.Apply();
            return feedSprite = Sprite.Create(mask, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * radius);
        }

        private static void EnsureFeed()
        {
            if (feedCanvas != null)
                return;

            feedMaterial = new Material(GameObj.FindShader("UI/Default"));
            feedMaterial.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);

            feedCanvas = new GameObject("iiMenu_TF2Killfeed");
            Canvas canvas = feedCanvas.AddComponent<Canvas>();
            if (XRSettings.isDeviceActive)
            {
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1000f, 1000f);
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 1;
                CanvasScaler scaler = feedCanvas.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 1f;
            }

            feedList = new GameObject("List", typeof(RectTransform)).GetComponent<RectTransform>();
            feedList.SetParent(feedCanvas.transform, false);
            feedList.anchorMin = feedList.anchorMax = feedList.pivot = Vector2.one;
            feedList.anchoredPosition = XRSettings.isDeviceActive ? new Vector2(-140f, -240f) : new Vector2(-24f, -24f);
        }

        private static void AddFeedRow(NetPlayer tagger, NetPlayer tagged)
        {
            EnsureFeed();

            bool included = tagger.IsLocal || tagged.IsLocal;
            bool rocks = ManagerRegistry.GorillaGameManager is GorillaTagManager tagManager && tagManager.isCurrentlyTag;
            Color taggerColor = rocks ? new Color32(190, 55, 55, 255) : new Color32(220, 100, 0, 255);
            Color taggedColor = included ? new Color32(110, 110, 110, 255) : new Color32(200, 200, 200, 255);

            Image background = TabBox(feedList, 0f, 0f, 100f, 38f, included ? new Color32(254, 239, 186, 255) : new Color32(45, 45, 45, 179));
            background.material = feedMaterial;
            background.sprite = FeedSprite();
            background.type = Image.Type.Sliced;
            RectTransform row = background.rectTransform;
            row.anchorMin = row.anchorMax = row.pivot = Vector2.one;

            TextMeshProUGUI first = TabText(row, 14f, 0f, 260f, 38f, 24f, TextAlignmentOptions.Left);
            TabWrite(first, tagger.NickName, false);
            first.color = taggerColor;
            float firstWidth = Mathf.Min(first.preferredWidth, 260f);

            string icon = included ? "tagkillfeed-dark" : "tagkillfeed-white";
            RawImage picture = TabPicture(row, 24f + firstWidth, 4f, 30f, 30f,
                LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/{icon}.png", $"Images/Mods/Visuals/{icon}.png"));
            picture.material = feedMaterial;

            TextMeshProUGUI second = TabText(row, 64f + firstWidth, 0f, 260f, 38f, 24f, TextAlignmentOptions.Left);
            TabWrite(second, tagged.NickName, false);
            second.color = taggedColor;

            row.sizeDelta = new Vector2(78f + firstWidth + Mathf.Min(second.preferredWidth, 260f), 38f);

            feedRows.Add((row.gameObject, Time.time + FeedLifetime));
            while (feedRows.Count > FeedLimit)
            {
                Object.Destroy(feedRows[0].row);
                feedRows.RemoveAt(0);
            }
        }

        public static void Tf2Killfeed()
        {
            if (feedCanvas == null)
                return;

            if (XRSettings.isDeviceActive)
            {
                Transform view = References.MainCamera.transform;
                float scale = scaleWithPlayer ? References.Player.scale : 1f;
                feedCanvas.transform.SetPositionAndRotation(view.TransformPoint(0f, 0f, 1.6f * scale), view.rotation);
                feedCanvas.transform.localScale = Vector3.one * 0.001f * scale;
            }

            for (int i = feedRows.Count - 1; i >= 0; i--)
                if (Time.time >= feedRows[i].expires)
                {
                    Object.Destroy(feedRows[i].row);
                    feedRows.RemoveAt(i);
                }

            for (int i = 0; i < feedRows.Count; i++)
                ((RectTransform)feedRows[i].row.transform).anchoredPosition = new Vector2(0f, -i * 46f);
        }

        public static void DisableTf2Killfeed()
        {
            if (feedCanvas != null)
                Object.Destroy(feedCanvas);
            if (feedMaterial != null)
                Object.Destroy(feedMaterial);

            feedCanvas = null;
            feedRows.Clear();
        }

        private static readonly List<GameObject> tf2SpeakRows = new List<GameObject>();
        private static Texture2D tf2SpeakTxt;
        public static bool tf2HudDebug;
        private static Material tf2UiMat;

        private static Material Tf2UiMaterial()
        {
            if (tf2UiMat == null)
            {
                tf2UiMat = new Material(GameObj.FindShader("UI/Default"));
                tf2UiMat.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            }
            return tf2UiMat;
        }

        private static void Tf2TextMaterial(TextMeshProUGUI tmp)
        {
            Material mat = tmp.fontMaterial;
            mat.DisableKeyword(ShaderUtilities.Keyword_Outline);
            mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0f);
            mat.SetFloat("_ZTestMode", (float)CompareFunction.Always);
            mat.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
        }

        private static void EnsureTf2Hud()
        {
            if (tf2HudCanvas != null)
                return;

            tf2HudCanvas = new GameObject("iiMenu_TF2SpeakHud");
            Canvas canvas = tf2HudCanvas.AddComponent<Canvas>();
            tf2HudCanvas.AddComponent<CanvasScaler>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = References.MainCamera;

            RectTransform rect = tf2HudCanvas.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(1000f, 1000f);
        }

        private static GameObject CreateTf2Row()
        {
            GameObject row = new GameObject("tf2row");
            row.transform.SetParent(tf2HudCanvas.transform, false);
            RectTransform rrect = row.AddComponent<RectTransform>();
            rrect.anchorMin = rrect.anchorMax = rrect.pivot = new Vector2(1f, 0f);
            rrect.sizeDelta = new Vector2(300f, 56f);

            Image bg = row.AddComponent<Image>();
            bg.color = Color.white;
            bg.material = Tf2UiMaterial();

            GameObject iconObj = new GameObject("icon");
            iconObj.transform.SetParent(row.transform, false);
            RawImage icon = iconObj.AddComponent<RawImage>();
            icon.texture = tf2SpeakTxt;
            icon.material = Tf2UiMaterial();
            RectTransform irect = icon.rectTransform;
            irect.anchorMin = irect.anchorMax = irect.pivot = new Vector2(0f, 0.5f);
            irect.sizeDelta = new Vector2(44f, 44f);
            irect.anchoredPosition = new Vector2(10f, 0f);

            GameObject nameObj = new GameObject("name");
            nameObj.transform.SetParent(row.transform, false);
            TextMeshProUGUI tmp = nameObj.AddComponent<TextMeshProUGUI>();
            tmp.SafeSetFont(activeFont);
            tmp.fontSize = 28;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Left;
            RectTransform trect = tmp.rectTransform;
            trect.anchorMin = new Vector2(0f, 0f);
            trect.anchorMax = new Vector2(1f, 1f);
            trect.offsetMin = new Vector2(64f, 0f);
            trect.offsetMax = new Vector2(-8f, 0f);

            return row;
        }

        public static void TF2SpeakingHud()
        {
            Camera cam = References.MainCamera;
            if (cam == null)
                return;

            if (tf2SpeakTxt == null)
                tf2SpeakTxt = LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/tf2speak.png", "Images/Mods/Visuals/tf2speak.png");

            EnsureTf2Hud();

            tf2HudCanvas.transform.position = cam.transform.TransformPoint(0f, 0f, 1.6f);
            tf2HudCanvas.transform.rotation = cam.transform.rotation;
            tf2HudCanvas.transform.localScale = Vector3.one * 0.001f * (scaleWithPlayer ? References.Player.scale : 1f);

            List<(string name, Color color)> speakers = new List<(string, Color)>();
            if (tf2HudDebug)
            {
                speakers.Add(("Gorilla", Color.red));
                speakers.Add(("Gorilla", Color.blue));
            }
            else
            {
                foreach (VRRig vrrig in Players.ActiveRigs)
                {
                    if (vrrig.isLocal)
                        continue;
                    if (vrrig.GetRecorderLoudness() > 0f)
                        speakers.Add((CleanPlayerName(vrrig.GetPlayer()?.NickName ?? ""), vrrig.GetColor()));
                }
            }

            while (tf2SpeakRows.Count < speakers.Count)
                tf2SpeakRows.Add(CreateTf2Row());

            for (int i = 0; i < tf2SpeakRows.Count; i++)
            {
                GameObject row = tf2SpeakRows[i];
                bool active = i < speakers.Count;
                if (row.activeSelf != active)
                    row.SetActive(active);
                if (!active)
                    continue;

                Color rowColor = speakers[i].color;
                Color contrast = rowColor.grayscale > 0.5f ? Color.black : Color.white;

                TextMeshProUGUI label = row.GetComponentInChildren<TextMeshProUGUI>();
                label.SafeSetFont(activeFont);
                label.SafeSetFontStyle(activeFontStyle);
                Tf2TextMaterial(label);
                label.color = contrast;
                label.SafeSetText(speakers[i].name);

                RawImage rowIcon = row.GetComponentInChildren<RawImage>();
                if (rowIcon != null)
                    rowIcon.color = contrast;

                row.GetComponent<Image>().color = rowColor;
                row.GetComponent<RectTransform>().anchoredPosition = new Vector2(-20f, 20f + i * 64f);
            }
        }

        public static void DisableTF2SpeakingHud()
        {
            tf2HudDebug = false;
            foreach (GameObject row in tf2SpeakRows)
                Object.Destroy(row);
            tf2SpeakRows.Clear();

            if (tf2UiMat != null)
            {
                Object.Destroy(tf2UiMat);
                tf2UiMat = null;
            }

            if (tf2HudCanvas != null)
            {
                Object.Destroy(tf2HudCanvas);
                tf2HudCanvas = null;
            }
        }

        public static void GripESP()
        {
            PruneRigObjects(gripIndicators);

            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (vrrig.IsLocal())
                    continue;

                bool grabbable = vrrig.IsLeftHandGrabbable() || vrrig.IsRightHandGrabbable();

                if (!gripIndicators.TryGetValue(vrrig, out GameObject gripIcon) || gripIcon == null)
                {
                    gripIcon = RegisterVisual(GameObject.CreatePrimitive(PrimitiveType.Quad));
                    Object.Destroy(gripIcon.GetComponent<Collider>());

                    if (gripEspMat == null)
                    {
                        gripEspMat = new Material(GameObj.FindShader("Sprites/Default"));

                        if (nameTagChams)
                        {
                            gripEspMat.SetInt("_SrcBlend", (int)BlendMode.One);
                            gripEspMat.SetInt("_DstBlend", (int)BlendMode.Zero);
                            gripEspMat.SetInt("_ZWrite", 0);
                            gripEspMat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                            gripEspMat.renderQueue = (int)RenderQueue.Overlay;
                        }

                        if (gripTxt == null)
                            gripTxt = LoadTextureFromURL($"{PluginInfo.ServerResourcePath}/Images/Mods/Visuals/grip.png", $"Images/Mods/Visuals/grip.png");

                        gripEspMat.mainTexture = gripTxt;
                    }

                    gripIcon.GetComponent<Renderer>().material = gripEspMat;
                    gripIndicators.Add(vrrig, gripIcon);
                }

                Renderer renderer = gripIcon.GetComponent<Renderer>();
                renderer.enabled = grabbable;

                if (grabbable)
                {
                    renderer.material.color = vrrig.GetColor();
                    gripIcon.transform.localScale = new Vector3(0.5f, 0.5f, 0.01f) * vrrig.scaleFactor;
                    gripIcon.transform.position = GetIndicatorPosition(vrrig);
                    gripIcon.transform.LookAt(References.HeadCollider.transform.position);
                }
            }
        }

        public static void DisableGripESP()
        {
            foreach (KeyValuePair<VRRig, GameObject> nametag in gripIndicators)
                Object.Destroy(nametag.Value);
            gripIndicators.Clear();
        }

        private static void UpdateLimbColor()
        {
            Color color = References.LocalRig.GetColor();

            l.GetComponent<Renderer>().material.color = color;
            r.GetComponent<Renderer>().material.color = color;
        }

        public static void StartNoLimb()
        {
            l = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(l.GetComponent<SphereCollider>());

            l.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);

            r = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(r.GetComponent<SphereCollider>());

            r.transform.localScale = new Vector3(0.1f, 0.1f, 0.1f);

            UpdateLimbColor();
        }

        public static void NoLimbMode()
        {
            l.transform.position = Controllers.GetTrueLeftHand().position;
            r.transform.position = Controllers.GetTrueRightHand().position;
            References.LocalRig.mainSkin.material.shader = GameObj.FindShader("GUI/Text Shader");
            References.LocalRig.mainSkin.material.color = new Color(References.LocalRig.mainSkin.sharedMaterial.color.r, References.LocalRig.mainSkin.sharedMaterial.color.g, References.LocalRig.mainSkin.sharedMaterial.color.b, 0f);
            UpdateLimbColor();
        }

        public static void EndNoLimb()
        {
            Object.Destroy(l);
            Object.Destroy(r);

            References.LocalRig.mainSkin.material.shader = GameObj.FindShader("GorillaTag/UberShader");
            References.LocalRig.mainSkin.material.color = new Color(References.LocalRig.mainSkin.sharedMaterial.color.r, References.LocalRig.mainSkin.sharedMaterial.color.g, References.LocalRig.mainSkin.sharedMaterial.color.b, 1f);
        }

        public static void CasualBoneESP()
        {
            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;

            List<VRRig> toRemove = new List<VRRig>();

            foreach (var boness in boneESP.Where(boness => !Players.ActiveRigs.Contains(boness.Key)))
            {
                toRemove.Add(boness.Key);

                foreach (LineRenderer renderer in boness.Value)
                    Object.Destroy(renderer);
            }

            foreach (VRRig rig in toRemove)
                boneESP.Remove(rig);

            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                if (!boneESP.TryGetValue(vrrig, out List<LineRenderer> Lines))
                {
                    Lines = new List<LineRenderer>();

                    LineRenderer LineHead = vrrig.head.rigTarget.gameObject.GetOrAddComponent<LineRenderer>();
                    if (smoothLines)
                    {
                        LineHead.numCapVertices = 10;
                        LineHead.numCornerVertices = 5;
                    }
                    LineHead.material.shader = GameObj.FindShader("GUI/Text Shader");
                    Lines.Add(LineHead);

                    for (int i = 0; i < 19; i++)
                    {
                        LineRenderer Line = vrrig.mainSkin.bones[bones[i * 2]].gameObject.GetOrAddComponent<LineRenderer>();
                        if (smoothLines)
                        {
                            Line.numCapVertices = 10;
                            Line.numCornerVertices = 5;
                        }
                        Line.material.shader = GameObj.FindShader("GUI/Text Shader");
                        Lines.Add(Line);
                    }

                    boneESP.Add(vrrig, Lines);
                }

                LineRenderer liner = Lines[0];

                Color color = vrrig.playerColor;
                color = ThemedColor(color, vrrig.transform.position.y);
                if (hoc)
                    liner.gameObject.layer = 19;

                liner.startWidth = tracerWidth;
                liner.endWidth = tracerWidth;

                liner.startColor = color;
                liner.endColor = color;

                liner.SetPosition(0, vrrig.head.rigTarget.transform.position + new Vector3(0f, 0.16f, 0f));
                liner.SetPosition(1, vrrig.head.rigTarget.transform.position - new Vector3(0f, 0.4f, 0f));

                for (int i = 0; i < 19; i++)
                {
                    liner = Lines[i + 1];

                    if (hoc)
                        liner.gameObject.layer = 19;

                    liner.startWidth = tracerWidth;
                    liner.endWidth = tracerWidth;

                    liner.startColor = color;
                    liner.endColor = color;

                    liner.material.shader = GameObj.FindShader("GUI/Text Shader");

                    liner.SetPosition(0, vrrig.mainSkin.bones[bones[i * 2]].position);
                    liner.SetPosition(1, vrrig.mainSkin.bones[bones[i * 2 + 1]].position);
                }
            }
        }

        public static void InfectionBoneESP()
        {
            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;
            bool selfTagged = References.LocalRig.IsTagged();

            List<VRRig> toRemove = new List<VRRig>();

            foreach (var boness in boneESP.Where(boness => !Players.ActiveRigs.Contains(boness.Key)))
            {
                toRemove.Add(boness.Key);

                foreach (LineRenderer renderer in boness.Value)
                    Object.Destroy(renderer);
            }

            foreach (VRRig rig in toRemove)
                boneESP.Remove(rig);

            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                if (!boneESP.TryGetValue(vrrig, out List<LineRenderer> Lines))
                {
                    Lines = new List<LineRenderer>();

                    LineRenderer LineHead = vrrig.head.rigTarget.gameObject.GetOrAddComponent<LineRenderer>();
                    if (smoothLines)
                    {
                        LineHead.numCapVertices = 10;
                        LineHead.numCornerVertices = 5;
                    }
                    LineHead.material.shader = GameObj.FindShader("GUI/Text Shader");
                    Lines.Add(LineHead);

                    for (int i = 0; i < 19; i++)
                    {
                        LineRenderer Line = vrrig.mainSkin.bones[bones[i * 2]].gameObject.GetOrAddComponent<LineRenderer>();
                        if (smoothLines)
                        {
                            Line.numCapVertices = 10;
                            Line.numCornerVertices = 5;
                        }
                        Line.material.shader = GameObj.FindShader("GUI/Text Shader");
                        Lines.Add(Line);
                    }

                    boneESP.Add(vrrig, Lines);
                }

                LineRenderer liner = Lines[0];

                bool playerTagged = vrrig.IsTagged();
                Color color = selfTagged ? vrrig.playerColor : vrrig.GetColor();

                color = ThemedColor(color, vrrig.transform.position.y);
                if (hoc)
                    liner.gameObject.layer = 19;

                liner.startWidth = tracerWidth;
                liner.endWidth = tracerWidth;

                liner.startColor = color;
                liner.endColor = color;

                liner.enabled = (selfTagged ? !playerTagged : playerTagged) || InfectedList().Count <= 0;

                liner.SetPosition(0, vrrig.head.rigTarget.transform.position + new Vector3(0f, 0.16f, 0f));
                liner.SetPosition(1, vrrig.head.rigTarget.transform.position - new Vector3(0f, 0.4f, 0f));

                for (int i = 0; i < 19; i++)
                {
                    liner = Lines[i + 1];

                    if (hoc)
                        liner.gameObject.layer = 19;

                    liner.startWidth = tracerWidth;
                    liner.endWidth = tracerWidth;

                    liner.startColor = color;
                    liner.endColor = color;

                    liner.material.shader = GameObj.FindShader("GUI/Text Shader");

                    liner.enabled = (selfTagged ? !playerTagged : playerTagged) || InfectedList().Count <= 0;

                    liner.SetPosition(0, vrrig.mainSkin.bones[bones[i * 2]].position);
                    liner.SetPosition(1, vrrig.mainSkin.bones[bones[i * 2 + 1]].position);
                }
            }
        }

        public static void HuntBoneESP()
        {
            if (!Networking.InRoom || ManagerRegistry.GorillaGameManager == null || ManagerRegistry.GorillaGameManager.GameType() != GameModeType.HuntDown)
                return;

            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;

            List<VRRig> toRemove = new List<VRRig>();
            GorillaHuntManager hunt = ManagerRegistry.GorillaHuntManager;
            NetPlayer target = hunt.GetTargetOf(Networking.LocalPlayer);

            foreach (var boness in boneESP.Where(boness => !Players.ActiveRigs.Contains(boness.Key)))
            {
                toRemove.Add(boness.Key);

                foreach (LineRenderer renderer in boness.Value)
                    Object.Destroy(renderer);
            }

            foreach (VRRig rig in toRemove)
                boneESP.Remove(rig);

            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                if (!boneESP.TryGetValue(vrrig, out List<LineRenderer> Lines))
                {
                    Lines = new List<LineRenderer>();

                    LineRenderer LineHead = vrrig.head.rigTarget.gameObject.GetOrAddComponent<LineRenderer>();
                    if (smoothLines)
                    {
                        LineHead.numCapVertices = 10;
                        LineHead.numCornerVertices = 5;
                    }
                    LineHead.material.shader = GameObj.FindShader("GUI/Text Shader");
                    Lines.Add(LineHead);

                    for (int i = 0; i < 19; i++)
                    {
                        LineRenderer Line = vrrig.mainSkin.bones[bones[i * 2]].gameObject.GetOrAddComponent<LineRenderer>();
                        if (smoothLines)
                        {
                            Line.numCapVertices = 10;
                            Line.numCornerVertices = 5;
                        }
                        Line.material.shader = GameObj.FindShader("GUI/Text Shader");
                        Lines.Add(Line);
                    }

                    boneESP.Add(vrrig, Lines);
                }

                LineRenderer liner = Lines[0];

                NetPlayer owner = GetPlayerFromVRRig(vrrig);
                NetPlayer theirTarget = hunt.GetTargetOf(owner);
                Color color = owner == target ? vrrig.GetColor() : theirTarget == Networking.LocalPlayer ? Color.red : Color.clear;

                color = ThemedColor(color, vrrig.transform.position.y);
                if (hoc)
                    liner.gameObject.layer = 19;

                liner.startWidth = tracerWidth;
                liner.endWidth = tracerWidth;

                liner.startColor = color;
                liner.endColor = color;

                liner.enabled = owner == target || theirTarget == Networking.LocalPlayer;

                liner.SetPosition(0, vrrig.head.rigTarget.transform.position + new Vector3(0f, 0.16f, 0f));
                liner.SetPosition(1, vrrig.head.rigTarget.transform.position - new Vector3(0f, 0.4f, 0f));

                for (int i = 0; i < 19; i++)
                {
                    liner = Lines[i + 1];

                    if (hoc)
                        liner.gameObject.layer = 19;

                    liner.startWidth = tracerWidth;
                    liner.endWidth = tracerWidth;

                    liner.startColor = color;
                    liner.endColor = color;

                    liner.material.shader = GameObj.FindShader("GUI/Text Shader");

                    liner.enabled = owner == target || theirTarget == Networking.LocalPlayer;

                    liner.SetPosition(0, vrrig.mainSkin.bones[bones[i * 2]].position);
                    liner.SetPosition(1, vrrig.mainSkin.bones[bones[i * 2 + 1]].position);
                }
            }
        }

        public static void DisableBoneESP()
        {
            foreach (var renderer in boneESP.SelectMany(bones => bones.Value))
                Object.Destroy(renderer);

            boneESP.Clear();
        }

        public static void CasualSkeletonESP()
        {
            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                vrrig.skeleton.renderer.enabled = true;
                vrrig.skeleton.renderer.material.shader = GameObj.FindShader("GUI/Text Shader");
                vrrig.skeleton.renderer.material.color = vrrig.playerColor;
                if (Manager.GetIndex("Follow Menu Theme").enabled) { vrrig.skeleton.renderer.material.color = backgroundColor.GetCurrentColor(); }
                if (TransparentVisuals) { vrrig.skeleton.renderer.material.color = new Color(vrrig.skeleton.renderer.material.color.r, vrrig.skeleton.renderer.material.color.g, vrrig.skeleton.renderer.material.color.b, visualAlpha); }
            }
        }

        public static void InfectionSkeletonESP()
        {
            bool isInfectedPlayers = false;
            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (vrrig.IsTagged())
                {
                    isInfectedPlayers = true;
                    break;
                }
            }
            if (isInfectedPlayers)
            {
                if (!References.LocalRig.IsTagged())
                {
                    foreach (VRRig vrrig in Players.ActiveRigs)
                    {
                        if (vrrig.IsTagged() && !vrrig.isLocal)
                        {
                            vrrig.skeleton.renderer.enabled = true;
                            vrrig.mainSkin.material.shader = GameObj.FindShader("GUI/Text Shader");
                            vrrig.skeleton.renderer.material.color = vrrig.GetColor();
                            if (Manager.GetIndex("Follow Menu Theme").enabled) { vrrig.skeleton.renderer.material.color = backgroundColor.GetCurrentColor(); }
                            if (TransparentVisuals) { vrrig.skeleton.renderer.material.color = new Color(vrrig.skeleton.renderer.material.color.r, vrrig.skeleton.renderer.material.color.g, vrrig.skeleton.renderer.material.color.b, visualAlpha); }
                        }
                        else
                        {
                            vrrig.skeleton.renderer.enabled = false;
                            vrrig.skeleton.renderer.material.shader = GameObj.FindShader("GorillaTag/UberShader");
                            if (vrrig.skeleton.renderer.sharedMaterial.name.Contains("gorilla_body"))
                                vrrig.skeleton.renderer.material.color = vrrig.playerColor;
                        }
                    }
                }
                else
                {
                    foreach (var vrrig in Players.ActiveRigs)
                    {
                        if (!(!vrrig.IsTagged() && !vrrig.isLocal))
                            continue;

                        vrrig.skeleton.renderer.enabled = true;
                        vrrig.skeleton.renderer.material.shader = GameObj.FindShader("GUI/Text Shader");
                        vrrig.skeleton.renderer.material.color = vrrig.playerColor;
                        if (Manager.GetIndex("Follow Menu Theme").enabled) { vrrig.skeleton.renderer.material.color = backgroundColor.GetCurrentColor(); }
                        if (TransparentVisuals) { vrrig.skeleton.renderer.material.color = new Color(vrrig.skeleton.renderer.sharedMaterial.color.r, vrrig.skeleton.renderer.sharedMaterial.color.g, vrrig.skeleton.renderer.sharedMaterial.color.b, visualAlpha); }
                    }
                }
            }
            else
            {
                foreach (var vrrig in Players.ActiveRigs)
                {
                    if (!(!vrrig.isLocal))
                        continue;

                    vrrig.skeleton.renderer.enabled = true;
                    vrrig.skeleton.renderer.material.shader = GameObj.FindShader("GUI/Text Shader");
                    if (vrrig.skeleton.renderer.sharedMaterial.name.Contains("gorilla_body"))
                        vrrig.skeleton.renderer.material.color = vrrig.playerColor;
                }
            }
        }

        public static void HuntSkeletonESP()
        {
            if (!Networking.InRoom || ManagerRegistry.GorillaGameManager == null || ManagerRegistry.GorillaGameManager.GameType() != GameModeType.HuntDown)
                return;

            GorillaHuntManager sillyComputer = ManagerRegistry.GorillaHuntManager;
            NetPlayer target = sillyComputer.GetTargetOf(PhotonNetwork.LocalPlayer);
            foreach (NetPlayer player in PhotonNetwork.PlayerList)
            {
                VRRig vrrig = GetVRRigFromPlayer(player);
                if (player == target)
                {
                    vrrig.skeleton.renderer.enabled = true;
                    vrrig.skeleton.renderer.material.shader = GameObj.FindShader("GUI/Text Shader");
                    vrrig.skeleton.renderer.material.color = vrrig.playerColor;
                    if (Manager.GetIndex("Follow Menu Theme").enabled) { vrrig.skeleton.renderer.material.color = backgroundColor.GetCurrentColor(); }
                    if (TransparentVisuals) { vrrig.skeleton.renderer.material.color = new Color(vrrig.skeleton.renderer.sharedMaterial.color.r, vrrig.skeleton.renderer.sharedMaterial.color.g, vrrig.skeleton.renderer.sharedMaterial.color.b, visualAlpha); }
                }
                else
                {
                    if (sillyComputer.GetTargetOf(player) == (NetPlayer)PhotonNetwork.LocalPlayer)
                    {
                        vrrig.skeleton.renderer.enabled = true;
                        vrrig.skeleton.renderer.material.shader = GameObj.FindShader("GUI/Text Shader");
                        vrrig.skeleton.renderer.material.color = Color.red;
                        if (TransparentVisuals) { vrrig.skeleton.renderer.material.color = new Color(vrrig.skeleton.renderer.sharedMaterial.color.r, vrrig.skeleton.renderer.sharedMaterial.color.g, vrrig.skeleton.renderer.sharedMaterial.color.b, visualAlpha); }
                    }
                    else
                    {
                        vrrig.skeleton.renderer.enabled = false;
                        vrrig.skeleton.renderer.material.shader = GameObj.FindShader("GorillaTag/UberShader");
                        if (vrrig.skeleton.renderer.sharedMaterial.name.Contains("gorilla_body"))
                            vrrig.skeleton.renderer.material.color = vrrig.playerColor;
                    }
                }
            }
        }

        public static void DisableSkeletonESP()
        {
            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                vrrig.skeleton.renderer.enabled = false;
                vrrig.skeleton.renderer.material.shader = GameObj.FindShader("GorillaTag/UberShader");
                if (vrrig.skeleton.renderer.sharedMaterial.name.Contains("gorilla_body"))
                    vrrig.skeleton.renderer.material.color = vrrig.playerColor;
            }
        }
        public static void CasualWireframeESP()
        {
            List<VRRig> toRemove = new List<VRRig>();

            foreach (var lines in wireframes.Where(lines => !Players.ActiveRigs.Contains(lines.Key)))
            {
                toRemove.Add(lines.Key);
                Object.Destroy(lines.Value);
            }

            foreach (VRRig rig in toRemove)
                wireframes.Remove(rig);

            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;

            foreach (var rig in Players.ActiveRigs)
            {
                if (!(!rig.isLocal))
                    continue;

                if (!wireframes.TryGetValue(rig, out SkinnedWireframeRenderer wireframe))
                {
                    wireframe = rig.mainSkin.AddComponent<SkinnedWireframeRenderer>();
                    wireframes.Add(rig, wireframe);
                }

                if (hoc)
                    wireframe.wireframeObj.layer = 19;

                Color color = rig.GetColor();

                color = ThemedColor(color, rig.transform.position.y);

                wireframe.meshRenderer.material.color = color;
                wireframe.gradient = ThemeFollowed && Frontend.Settings.dynamicGradients && !backgroundColor.IsFlat() ? backgroundColor : null;
                wireframe.alpha = color.a;

                Vector3 toTarget = rig.transform.position - References.HeadCollider.transform.position;
                float angle = Vector3.Angle(References.HeadCollider.transform.forward, toTarget);

                bool enabled = angle <= References.MainCamera.fieldOfView / 1.75f;
                enabled &= Vector3.Distance(rig.transform.position, References.HeadCollider.transform.position) < 35f && Vector3.Distance(rig.headMesh.transform.position, References.HeadCollider.transform.position) < 35f && Vector3.Distance(rig.leftHandTransform.position, References.HeadCollider.transform.position) < 35f && Vector3.Distance(rig.rightHandTransform.position, References.HeadCollider.transform.position) < 35f;

                wireframe.enabled = enabled;
                wireframe.meshRenderer.enabled = enabled;

                if (!enabled)
                {
                    FixRigMaterialESPColors(rig);

                    rig.mainSkin.material.shader = GameObj.FindShader("GUI/Text Shader");
                    rig.mainSkin.material.color = color;
                }
                else
                {
                    rig.mainSkin.material.shader = GameObj.FindShader("GorillaTag/UberShader");
                    if (rig.mainSkin.sharedMaterial.name.Contains("gorilla_body"))
                        rig.mainSkin.material.color = rig.playerColor;
                }
            }
        }

        public static void InfectionWireframeESP()
        {
            List<VRRig> toRemove = new List<VRRig>();

            foreach (var lines in wireframes.Where(lines => !Players.ActiveRigs.Contains(lines.Key)))
            {
                toRemove.Add(lines.Key);
                Object.Destroy(lines.Value);
            }

            foreach (VRRig rig in toRemove)
                wireframes.Remove(rig);

            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;
            bool selfTagged = References.LocalRig.IsTagged();

            foreach (var rig in Players.ActiveRigs)
            {
                if (!(!rig.isLocal))
                    continue;

                if (!wireframes.TryGetValue(rig, out SkinnedWireframeRenderer wireframe))
                {
                    wireframe = rig.mainSkin.AddComponent<SkinnedWireframeRenderer>();
                    wireframes.Add(rig, wireframe);
                }

                bool playerTagged = rig.IsTagged();
                Color color = selfTagged ? rig.playerColor : rig.GetColor();

                color = ThemedColor(color, rig.transform.position.y);
                if (hoc)
                    wireframe.wireframeObj.layer = 19;

                wireframe.meshRenderer.material.color = color;
                wireframe.gradient = ThemeFollowed && Frontend.Settings.dynamicGradients && !backgroundColor.IsFlat() ? backgroundColor : null;
                wireframe.alpha = color.a;

                bool enabled = (selfTagged ? !playerTagged : playerTagged) || InfectedList().Count <= 0;

                Vector3 toTarget = rig.transform.position - References.HeadCollider.transform.position;
                float angle = Vector3.Angle(References.HeadCollider.transform.forward, toTarget);

                enabled &= angle <= References.MainCamera.fieldOfView / 1.75f;
                enabled &= Vector3.Distance(rig.transform.position, References.HeadCollider.transform.position) < 35f && Vector3.Distance(rig.headMesh.transform.position, References.HeadCollider.transform.position) < 35f && Vector3.Distance(rig.leftHandTransform.position, References.HeadCollider.transform.position) < 35f && Vector3.Distance(rig.rightHandTransform.position, References.HeadCollider.transform.position) < 35f;

                wireframe.enabled = enabled;
                wireframe.meshRenderer.enabled = enabled;

                if (!enabled)
                {
                    FixRigMaterialESPColors(rig);

                    rig.mainSkin.material.shader = GameObj.FindShader("GUI/Text Shader");
                    rig.mainSkin.material.color = color;
                }
                else
                {
                    rig.mainSkin.material.shader = GameObj.FindShader("GorillaTag/UberShader");
                    if (rig.mainSkin.sharedMaterial.name.Contains("gorilla_body"))
                        rig.mainSkin.material.color = rig.playerColor;
                }
            }
        }

        public static void HuntWireframeESP()
        {
            if (!Networking.InRoom || ManagerRegistry.GorillaGameManager == null || ManagerRegistry.GorillaGameManager.GameType() != GameModeType.HuntDown)
                return;

            List<VRRig> toRemove = new List<VRRig>();

            foreach (var lines in wireframes.Where(lines => !Players.ActiveRigs.Contains(lines.Key)))
            {
                toRemove.Add(lines.Key);
                Object.Destroy(lines.Value);
            }

            foreach (VRRig rig in toRemove)
                wireframes.Remove(rig);

            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;

            GorillaHuntManager hunt = ManagerRegistry.GorillaHuntManager;
            NetPlayer target = hunt.GetTargetOf(Networking.LocalPlayer);

            foreach (var rig in Players.ActiveRigs)
            {
                if (!(!rig.isLocal))
                    continue;

                if (!wireframes.TryGetValue(rig, out SkinnedWireframeRenderer wireframe))
                {
                    wireframe = rig.mainSkin.AddComponent<SkinnedWireframeRenderer>();
                    wireframes.Add(rig, wireframe);
                }

                NetPlayer owner = rig.GetPlayer();
                NetPlayer theirTarget = hunt.GetTargetOf(owner);

                Color color = owner == target ? rig.GetColor() : theirTarget == Networking.LocalPlayer ? Color.red : Color.clear;

                color = ThemedColor(color, rig.transform.position.y);
                if (hoc)
                    wireframe.wireframeObj.layer = 19;

                wireframe.meshRenderer.material.color = color;
                wireframe.gradient = ThemeFollowed && Frontend.Settings.dynamicGradients && !backgroundColor.IsFlat() ? backgroundColor : null;
                wireframe.alpha = color.a;

                bool enabled = owner == target || theirTarget == Networking.LocalPlayer;

                Vector3 toTarget = rig.transform.position - References.HeadCollider.transform.position;
                float angle = Vector3.Angle(References.HeadCollider.transform.forward, toTarget);

                enabled &= angle <= References.MainCamera.fieldOfView / 1.75f;
                enabled &= Vector3.Distance(rig.transform.position, References.HeadCollider.transform.position) < 35f && Vector3.Distance(rig.headMesh.transform.position, References.HeadCollider.transform.position) < 35f && Vector3.Distance(rig.leftHandTransform.position, References.HeadCollider.transform.position) < 35f && Vector3.Distance(rig.rightHandTransform.position, References.HeadCollider.transform.position) < 35f;

                wireframe.enabled = enabled;
                wireframe.meshRenderer.enabled = enabled;

                if (!enabled)
                {
                    FixRigMaterialESPColors(rig);

                    rig.mainSkin.material.shader = GameObj.FindShader("GUI/Text Shader");
                    rig.mainSkin.material.color = color;
                }
                else
                {
                    rig.mainSkin.material.shader = GameObj.FindShader("GorillaTag/UberShader");
                    if (rig.mainSkin.sharedMaterial.name.Contains("gorilla_body"))
                        rig.mainSkin.material.color = rig.playerColor;
                }
            }
        }

        public static void DisableWireframeESP()
        {
            foreach (KeyValuePair<VRRig, SkinnedWireframeRenderer> pred in wireframes)
            {
                pred.Key.mainSkin.sharedMaterial.shader = GameObj.FindShader("GorillaTag/UberShader");
                Object.Destroy(pred.Value);
            }

            wireframes.Clear();
        }
        public static void FixRigMaterialESPColors(VRRig rig)
        {
            if (!convertedRigs.Contains(rig))
            {
                convertedRigs.Add(rig);

                rig.mainSkin.sharedMesh.colors32 = Enumerable.Repeat((Color32)Color.white, rig.mainSkin.sharedMesh.colors32.Length).ToArray();
                rig.mainSkin.sharedMesh.colors = Enumerable.Repeat(Color.white, rig.mainSkin.sharedMesh.colors.Length).ToArray();
            }
        }

        private static void UpdateChamsShader(Material target, Material src, Color color, bool isFace = false)
        {
            if (!uberChams)
                uberChams = LoadAsset<Shader>("UberChams");

            target.shader = uberChams;
            Texture2DArray atlas = src.GetTexture("_BaseMap_Atlas") as Texture2DArray;
            float slice = src.GetFloat("_BaseMap_AtlasSlice");
            target.SetTexture("_BaseMap_Atlas", atlas);
            target.SetFloat("_BaseMap_AtlasSlice", slice);
            if (src.HasProperty("_BaseMap_ST"))
            {
                Vector4 st = src.GetVector("_BaseMap_ST");
                target.SetVector("_BaseMap_ST", st);
            }
            if (isFace)
            {
                target.SetFloat("_UseMouthMap", 1.0f);
                if (src.HasProperty("_MouthMap"))
                {
                    Texture mouthTex = src.GetTexture("_MouthMap");
                    if (mouthTex != null)
                        target.SetTexture("_MouthMap", mouthTex);
                }
                if (src.HasProperty("_MouthMap_ST"))
                {
                    Vector4 mouthST = src.GetVector("_MouthMap_ST");
                    target.SetVector("_MouthMap_ST", mouthST);
                }
            }
            else
            {
                target.SetFloat("_UseMouthMap", 0f);
            }
            target.SetColor("_Color", color);
        }

        // Starter list of staff and event item identifiers, add whatever else counts as rare
        private static readonly string[] RareCosmeticIds = { "LBAAD.", "LBAAK.", "LMAPY.", "LBADE.", "LBAGS.", "LBANI." };

        public static void CosmeticChams() =>
            ApplyCosmeticChams(null);

        public static void RareCosmeticChams() =>
            ApplyCosmeticChams(RareCosmeticIds);

        private static void ApplyCosmeticChams(string[] itemIds)
        {
            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal && vrrig.initializedCosmetics))
                    continue;

                foreach (GameObject cosmetic in vrrig.cosmetics)
                {
                    if (cosmetic == null || !cosmetic.activeInHierarchy)
                        continue;

                    if (itemIds != null && !itemIds.Any(id => cosmetic.name.Contains(id)))
                        continue;

                    foreach (Renderer renderer in cosmetic.GetComponentsInChildren<Renderer>())
                    {
                        if (originalMaterials.ContainsKey(renderer))
                            continue;

                        Material[] originals = renderer.sharedMaterials.Select(material => new Material(material)).ToArray();
                        originalMaterials[renderer] = originals;

                        Material[] chams = renderer.materials;
                        for (int i = 0; i < chams.Length; i++)
                            UpdateChamsShader(chams[i], originals[i], chams[i].color);

                        renderer.materials = chams;
                    }
                }
            }
        }

        public static void DisableCosmeticChams()
        {
            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                foreach (GameObject cosmetic in vrrig.cosmetics)
                {
                    if (cosmetic == null)
                        continue;

                    foreach (Renderer renderer in cosmetic.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!originalMaterials.TryGetValue(renderer, out Material[] originals))
                            continue;

                        renderer.materials = originals.Select(material => new Material(material)).ToArray();
                        originalMaterials.Remove(renderer);
                    }
                }
            }
        }

        public static void Chams()
        {
            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal && vrrig.colorInitialized && vrrig.initializedCosmetics && vrrig.mainSkin.material.shader.name != "Custom/UberChams"))
                    continue;

                if (!uberChams)
                    uberChams = LoadAsset<Shader>("UberChams");

                static void updateShader(Material target, Material src, Color color, bool isFace = false) =>
                    UpdateChamsShader(target, src, color, isFace);

                SkinnedMeshRenderer bodyRenderer = vrrig.mainSkin;
                if (!originalMaterials.ContainsKey(bodyRenderer))
                {
                    Material[] originals = new Material[bodyRenderer.sharedMaterials.Length];
                    for (int i = 0; i < bodyRenderer.sharedMaterials.Length; i++)
                        originals[i] = new Material(bodyRenderer.materials[i]);
                    originalMaterials[bodyRenderer] = originals;
                }

                Material[] materials = bodyRenderer.materials;
                for (int i = 0; i < materials.Length; i++)
                    updateShader(materials[i], i == 0 ? vrrig.materialsToChangeTo[vrrig.setMatIndex] : originalMaterials[bodyRenderer][i], materials[i].color);
                bodyRenderer.materials = materials;

                Renderer faceRenderer = vrrig.myMouthFlap.targetFaceRenderer;
                if (!originalMaterials.ContainsKey(faceRenderer))
                    originalMaterials[faceRenderer] = new[] { new Material(faceRenderer.material) };
                Material[] faceMaterials = faceRenderer.materials;
                for (int i = 0; i < faceMaterials.Length; i++)
                    updateShader(faceMaterials[i], originalMaterials[faceRenderer][Math.Min(i, originalMaterials[faceRenderer].Length - 1)], Color.white, true);
                faceRenderer.materials = faceMaterials;

                if (Manager.GetIndex("Show Cosmetics").enabled)
                {
                    foreach (GameObject obj in vrrig.cosmetics)
                    {
                        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
                        foreach (Renderer renderer in renderers)
                        {
                            if (!originalMaterials.ContainsKey(renderer))
                            {
                                Material[] originals = new Material[renderer.sharedMaterials.Length];
                                for (int i = 0; i < renderer.sharedMaterials.Length; i++)
                                    originals[i] = new Material(renderer.sharedMaterials[i]);
                                originalMaterials[renderer] = originals;
                            }

                            Material[] chams = renderer.materials;
                            Material[] src = originalMaterials[renderer];
                            for (int i = 0; i < chams.Length; i++)
                                updateShader(chams[i], src[Math.Min(i, src.Length - 1)], chams[i].color);
                            renderer.materials = chams;
                        }
                    }
                }
            }
        }

        public static void DisableShaderChams()
        {
            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (!vrrig.isLocal)
                {
                    SkinnedMeshRenderer bodyRenderer = vrrig.mainSkin;
                    if (originalMaterials.ContainsKey(bodyRenderer))
                    {
                        Material[] restoredMaterials = new Material[originalMaterials[bodyRenderer].Length];
                        for (int i = 0; i < restoredMaterials.Length; i++)
                            restoredMaterials[i] = new Material(originalMaterials[bodyRenderer][i]);
                        bodyRenderer.materials = restoredMaterials;
                        originalMaterials.Remove(bodyRenderer);
                    }

                    Renderer faceRenderer = vrrig.myMouthFlap.targetFaceRenderer;
                    if (originalMaterials.ContainsKey(faceRenderer))
                    {
                        faceRenderer.material = new Material(originalMaterials[faceRenderer][0]);
                        originalMaterials.Remove(faceRenderer);
                    }

                    foreach (GameObject obj in vrrig.cosmetics)
                    {
                        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
                        foreach (Renderer renderer in renderers)
                        {
                            if (originalMaterials.ContainsKey(renderer))
                            {
                                Material[] restoredMaterials = new Material[originalMaterials[renderer].Length];
                                for (int i = 0; i < restoredMaterials.Length; i++)
                                    restoredMaterials[i] = new Material(originalMaterials[renderer][i]);
                                renderer.materials = restoredMaterials;
                                originalMaterials.Remove(renderer);
                            }
                        }
                    }
                }
            }
        }

        public static void CasualChams()
        {
            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                FixRigMaterialESPColors(vrrig);

                vrrig.mainSkin.material.shader = GameObj.FindShader("GUI/Text Shader");
                vrrig.mainSkin.material.color = vrrig.playerColor;
                if (Manager.GetIndex("Follow Menu Theme").enabled) { vrrig.mainSkin.material.color = backgroundColor.GetCurrentColor(); }
                if (TransparentVisuals) { vrrig.mainSkin.material.color = new Color(vrrig.mainSkin.material.color.r, vrrig.mainSkin.material.color.g, vrrig.mainSkin.material.color.b, visualAlpha); }
            }
        }

        public static void InfectionChams()
        {
            bool isInfectedPlayers = false;
            foreach (VRRig vrrig in Players.ActiveRigs)
            {
                if (vrrig.IsTagged())
                {
                    isInfectedPlayers = true;
                    break;
                }
            }
            if (isInfectedPlayers)
            {
                if (!References.LocalRig.IsTagged())
                {
                    foreach (VRRig vrrig in Players.ActiveRigs)
                    {
                        if (vrrig.IsTagged() && !vrrig.isLocal)
                        {
                            FixRigMaterialESPColors(vrrig);

                            vrrig.mainSkin.material.shader = GameObj.FindShader("GUI/Text Shader");
                            vrrig.mainSkin.material.color = vrrig.GetColor();
                            if (Manager.GetIndex("Follow Menu Theme").enabled) { vrrig.mainSkin.material.color = backgroundColor.GetCurrentColor(); }
                            if (TransparentVisuals) { vrrig.mainSkin.material.color = new Color(vrrig.mainSkin.material.color.r, vrrig.mainSkin.material.color.g, vrrig.mainSkin.material.color.b, visualAlpha); }
                        }
                        else
                        {
                            vrrig.mainSkin.material.shader = GameObj.FindShader("GorillaTag/UberShader");
                            if (vrrig.mainSkin.sharedMaterial.name.Contains("gorilla_body"))
                                vrrig.mainSkin.material.color = vrrig.playerColor;
                        }
                    }
                }
                else
                {
                    foreach (var vrrig in Players.ActiveRigs)
                    {
                        if (!(!vrrig.IsTagged() && !vrrig.isLocal))
                            continue;

                        FixRigMaterialESPColors(vrrig);

                        vrrig.mainSkin.material.shader = GameObj.FindShader("GUI/Text Shader");
                        vrrig.mainSkin.material.color = vrrig.playerColor;
                        if (Manager.GetIndex("Follow Menu Theme").enabled) { vrrig.mainSkin.material.color = backgroundColor.GetCurrentColor(); }
                        if (TransparentVisuals) { vrrig.mainSkin.material.color = new Color(vrrig.mainSkin.material.color.r, vrrig.mainSkin.material.color.g, vrrig.mainSkin.material.color.b, visualAlpha); }
                    }
                }
            }
            else
            {
                foreach (var vrrig in Players.ActiveRigs)
                {
                    if (!(!vrrig.isLocal))
                        continue;

                    FixRigMaterialESPColors(vrrig);

                    vrrig.mainSkin.material.shader = GameObj.FindShader("GUI/Text Shader");
                    if (vrrig.mainSkin.sharedMaterial.name.Contains("gorilla_body"))
                        vrrig.mainSkin.material.color = vrrig.playerColor;
                }
            }
        }

        public static void HuntChams()
        {
            if (!Networking.InRoom || ManagerRegistry.GorillaGameManager == null || ManagerRegistry.GorillaGameManager.GameType() != GameModeType.HuntDown)
                return;

            GorillaHuntManager sillyComputer = ManagerRegistry.GorillaHuntManager;
            NetPlayer target = sillyComputer.GetTargetOf(PhotonNetwork.LocalPlayer);
            foreach (NetPlayer player in PhotonNetwork.PlayerList)
            {
                VRRig vrrig = GetVRRigFromPlayer(player);
                if (player == target)
                {
                    FixRigMaterialESPColors(vrrig);

                    vrrig.mainSkin.material.shader = GameObj.FindShader("GUI/Text Shader");
                    vrrig.mainSkin.material.color = vrrig.playerColor;
                    if (Manager.GetIndex("Follow Menu Theme").enabled) { vrrig.mainSkin.material.color = backgroundColor.GetCurrentColor(); }
                    if (TransparentVisuals) { vrrig.mainSkin.material.color = new Color(vrrig.mainSkin.material.color.r, vrrig.mainSkin.material.color.g, vrrig.mainSkin.material.color.b, visualAlpha); }
                }
                else
                {
                    if (sillyComputer.GetTargetOf(player) == (NetPlayer)PhotonNetwork.LocalPlayer)
                    {
                        vrrig.mainSkin.material.shader = GameObj.FindShader("GUI/Text Shader");
                        vrrig.mainSkin.material.color = Color.red;
                        if (TransparentVisuals) { vrrig.mainSkin.material.color = new Color(vrrig.mainSkin.material.color.r, vrrig.mainSkin.material.color.g, vrrig.mainSkin.material.color.b, visualAlpha); }
                    }
                    else
                    {
                        vrrig.mainSkin.material.shader = GameObj.FindShader("GorillaTag/UberShader");
                        if (vrrig.mainSkin.sharedMaterial.name.Contains("gorilla_body"))
                            vrrig.mainSkin.material.color = vrrig.playerColor;
                    }
                }
            }
        }

        public static void DisableChams()
        {
            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                foreach (Material mat in vrrig.mainSkin.sharedMaterials)
                    mat.shader = GameObj.FindShader("GorillaTag/UberShader");
                if (vrrig.mainSkin.sharedMaterial.name.Contains("gorilla_body"))
                    vrrig.mainSkin.material.color = vrrig.playerColor;
            }
        }
        public static void CasualBoxESP()
        {
            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;

            PruneRigObjects(boxESP);

            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                if (!boxESP.TryGetValue(vrrig, out GameObject box))
                {
                    box = CreateBox();

                    boxESP.Add(vrrig, box);
                }

                Color color = vrrig.playerColor;
                color = ThemedColor(color, vrrig.transform.position.y);
                if (hoc)
                    box.layer = 19;

                box.GetComponent<Renderer>().material.color = color;

                box.transform.position = vrrig.transform.position;
                box.transform.LookAt(References.HeadCollider.transform.position);
            }
        }

        public static void InfectionBoxESP()
        {
            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;
            bool selfTagged = References.LocalRig.IsTagged();

            PruneRigObjects(boxESP);

            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                if (!boxESP.TryGetValue(vrrig, out GameObject box))
                {
                    box = CreateBox();

                    boxESP.Add(vrrig, box);
                }

                Color color = selfTagged ? vrrig.playerColor : vrrig.GetColor();
                color = ThemedColor(color, vrrig.transform.position.y);
                if (hoc)
                    box.layer = 19;

                box.GetComponent<Renderer>().material.color = color;

                bool playerTagged = vrrig.IsTagged();
                box.SetActive((selfTagged ? !playerTagged : playerTagged) || InfectedList().Count <= 0);

                box.transform.position = vrrig.transform.position;
                box.transform.LookAt(References.HeadCollider.transform.position);
            }
        }

        public static void HuntBoxESP()
        {
            if (!Networking.InRoom || ManagerRegistry.GorillaGameManager == null || ManagerRegistry.GorillaGameManager.GameType() != GameModeType.HuntDown)
                return;

            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;

            GorillaHuntManager hunt = ManagerRegistry.GorillaHuntManager;
            NetPlayer target = hunt.GetTargetOf(Networking.LocalPlayer);

            PruneRigObjects(boxESP);

            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                if (!boxESP.TryGetValue(vrrig, out GameObject box))
                {
                    box = CreateBox();

                    boxESP.Add(vrrig, box);
                }

                NetPlayer owner = GetPlayerFromVRRig(vrrig);
                NetPlayer theirTarget = hunt.GetTargetOf(owner);

                Color color = owner == target ? vrrig.GetColor() : theirTarget == Networking.LocalPlayer ? Color.red : Color.clear;
                color = ThemedColor(color, vrrig.transform.position.y);
                if (hoc)
                    box.layer = 19;

                box.GetComponent<Renderer>().material.color = color;

                box.SetActive(owner == target || theirTarget == Networking.LocalPlayer);

                box.transform.position = vrrig.transform.position;
                box.transform.LookAt(References.HeadCollider.transform.position);
            }
        }

        public static void DisableBoxESP()
        {
            foreach (KeyValuePair<VRRig, GameObject> box in boxESP)
                Object.Destroy(box.Value);

            boxESP.Clear();
        }
        public static class PlayerOutlines
        {
            public static float Thickness = 1f;
            private static readonly Dictionary<VRRig, PlayerOutlineRenderer> outlines = new Dictionary<VRRig, PlayerOutlineRenderer>();
            internal static AssetBundle bundle;

            public static void Update()
            {
                if (bundle == null)
                {
                    using var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream($"{PluginInfo.ClientResourcePath}.playeroutlines");
                    if (stream != null)
                    {
                        using var bytes = new System.IO.MemoryStream();
                        stream.CopyTo(bytes);
                        bundle = AssetBundle.LoadFromMemory(bytes.ToArray());
                    }
                    if (bundle == null)
                    {
                        Manager.GetIndex("Player Outlines").enabled = false;
                        throw new InvalidOperationException("Could not load the player outline shaders.");
                    }
                }

                foreach (VRRig rig in outlines.Keys.Where(rig => rig == null || !Players.ActiveRigs.Contains(rig)).ToArray())
                {
                    if (outlines[rig] != null)
                    {
                        outlines[rig].enabled = false;
                        Object.Destroy(outlines[rig]);
                    }
                    outlines.Remove(rig);
                }

                foreach (VRRig rig in Players.ActiveRigs)
                {
                    if (rig == null || rig.isLocal || rig.mainSkin == null)
                        continue;

                    if (!outlines.TryGetValue(rig, out PlayerOutlineRenderer outline) || outline == null)
                    {
                        outline = rig.mainSkin.gameObject.AddComponent<PlayerOutlineRenderer>();
                        outlines[rig] = outline;
                    }
                    outline.rig = rig;
                }
            }

            public static void Disable()
            {
                foreach (PlayerOutlineRenderer outline in outlines.Values)
                    if (outline != null)
                    {
                        outline.enabled = false;
                        Object.Destroy(outline);
                    }
                outlines.Clear();
            }
        }

        public class PlayerOutlineRenderer : MonoBehaviour
        {
            public VRRig rig;
            private SkinnedMeshRenderer skin;
            private Mesh sourceMesh;
            private Mesh mesh;
            private Mesh bakedMesh;
            private Material maskMaterial;
            private Material outlineMaterial;
            private GameObject root;
            private int[] normalGroups;
            private Vector3[] normalSums;
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector3> normals = new List<Vector3>();
            private readonly List<Color32> colors = new List<Color32>();
            private readonly Color32[] gradientColors = new Color32[32];

            private void Awake()
            {
                skin = GetComponent<SkinnedMeshRenderer>();

                mesh = new Mesh
                {
                    name = "Player Outline Silhouette"
                };

                bakedMesh = new Mesh
                {
                    name = "Player Outline Baked Mesh"
                };

                mesh.MarkDynamic();
                bakedMesh.MarkDynamic();

                maskMaterial = new Material(
                    PlayerOutlines.bundle.LoadAsset<Shader>(
                        "Assets/Shaders/PlayerOutlineMask.shader"
                    )
                );

                outlineMaterial = new Material(
                    PlayerOutlines.bundle.LoadAsset<Shader>(
                        "Assets/Shaders/PlayerOutline.shader"
                    )
                );

                root = new GameObject("Player Outline");
                root.transform.SetParent(transform, false);

                CreateRenderer("Silhouette Mask", maskMaterial);
                CreateRenderer("Outer Border", outlineMaterial);

                root.SetActive(false);
            }

            private void CreateRenderer(string name, Material material)
            {
                GameObject obj = new GameObject(name);
                obj.transform.SetParent(root.transform, false);
                obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = obj.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.allowOcclusionWhenDynamic = false;
            }

            private void BuildNormalGroups()
            {
                sourceMesh = skin.sharedMesh;
                Vector3[] positions = sourceMesh.vertices;
                normalGroups = new int[positions.Length];
                var groups = new Dictionary<Vector3Int, int>();
                for (int i = 0; i < positions.Length; i++)
                {
                    Vector3Int key = Vector3Int.RoundToInt(positions[i] * 100000f);
                    if (!groups.TryGetValue(key, out int group))
                        groups[key] = group = groups.Count;
                    normalGroups[i] = group;
                }
                normalSums = new Vector3[groups.Count];
                Material[] masks = Enumerable.Repeat(maskMaterial, sourceMesh.subMeshCount).ToArray();
                Material[] borders = Enumerable.Repeat(outlineMaterial, sourceMesh.subMeshCount).ToArray();
                root.transform.GetChild(0).GetComponent<MeshRenderer>().sharedMaterials = masks;
                root.transform.GetChild(1).GetComponent<MeshRenderer>().sharedMaterials = borders;
            }

            private void LateUpdate()
            {
                bool visible = rig != null && skin != null && skin.sharedMesh != null && skin.enabled && skin.gameObject.activeInHierarchy;
                root.SetActive(visible);
                if (!visible) return;

                int layer = Manager.GetIndex("Hidden on Camera").enabled ? 19 : 0;
                root.layer = layer;
                for (int i = 0; i < root.transform.childCount; i++)
                    root.transform.GetChild(i).gameObject.layer = layer;

                if (sourceMesh != skin.sharedMesh)
                    BuildNormalGroups();

                skin.BakeMesh(mesh);
                mesh.GetVertices(vertices);
                mesh.GetNormals(normals);
                Array.Clear(normalSums, 0, normalSums.Length);
                for (int i = 0; i < normals.Count; i++)
                    normalSums[normalGroups[i]] += normals[i];
                for (int i = 0; i < normals.Count; i++)
                    normals[i] = normalSums[normalGroups[i]].normalized;
                mesh.SetNormals(normals);

                Color color = ThemedColor(rig.GetColor(), rig.transform.position.y);
                bool gradient = ThemeFollowed && Frontend.Settings.dynamicGradients && !backgroundColor.IsFlat();
                outlineMaterial.color = gradient ? Color.white : color;
                outlineMaterial.SetFloat("_Width", 1.5f * PlayerOutlines.Thickness);
                colors.Clear();
                float minY = mesh.bounds.min.y;
                float height = Mathf.Max(mesh.bounds.size.y, 0.001f);
                if (gradient)
                    for (int i = 0; i < gradientColors.Length; i++)
                    {
                        Color sample = backgroundColor.GetCurrentColor(1f - i / (float)(gradientColors.Length - 1));
                        sample.a = color.a;
                        gradientColors[i] = sample;
                    }
                foreach (Vector3 vertex in vertices)
                    colors.Add(gradient
                        ? gradientColors[Mathf.Clamp((int)((vertex.y - minY) / height * (gradientColors.Length - 1)), 0, gradientColors.Length - 1)]
                        : new Color32(255, 255, 255, 255));
                mesh.SetColors(colors);
                Bounds bounds = mesh.bounds;
                bounds.Expand(0.15f);
                mesh.bounds = bounds;
            }

            private void OnEnable()
            {
                RenderPipelineManager.beginCameraRendering += BeginOutlineCamera;
                Camera.onPreCull += BeginBuiltinOutlineCamera;
            }

            private void BeginOutlineCamera(ScriptableRenderContext context, Camera camera)
            {
                if (camera == null || maskMaterial == null || outlineMaterial == null) return;
                bool stereo = camera.stereoEnabled;
                var mode = UnityEngine.XR.XRSettings.stereoRenderingMode;
                SetStereoKeywords(maskMaterial, stereo, mode);
                SetStereoKeywords(outlineMaterial, stereo, mode);
            }

            private void BeginBuiltinOutlineCamera(Camera camera)
            {
                if (GraphicsSettings.currentRenderPipeline == null)
                    BeginOutlineCamera(default, camera);
            }

            private static void SetStereoKeywords(Material material, bool stereo, UnityEngine.XR.XRSettings.StereoRenderingMode mode)
            {
                if (stereo && mode == UnityEngine.XR.XRSettings.StereoRenderingMode.SinglePassInstanced)
                    material.EnableKeyword("IIMENU_STEREO_INSTANCING");
                else
                    material.DisableKeyword("IIMENU_STEREO_INSTANCING");
                if (stereo && mode == UnityEngine.XR.XRSettings.StereoRenderingMode.SinglePassMultiview)
                    material.EnableKeyword("IIMENU_STEREO_MULTIVIEW");
                else
                    material.DisableKeyword("IIMENU_STEREO_MULTIVIEW");
            }

            private void OnDisable()
            {
                RenderPipelineManager.beginCameraRendering -= BeginOutlineCamera;
                Camera.onPreCull -= BeginBuiltinOutlineCamera;
                if (root != null) root.SetActive(false);
            }

            private void OnDestroy()
            {
                Object.Destroy(root);
                Object.Destroy(maskMaterial);
                Object.Destroy(outlineMaterial);
                Object.Destroy(mesh);
                Object.Destroy(bakedMesh);
            }
        }
        public static class StarOfDavidESP
        {
            public static float Thickness = 1f;
            private static readonly Dictionary<VRRig, GameObject> stars = new Dictionary<VRRig, GameObject>();
            private static Material material;

            public static void Update()
            {
                PruneRigObjects(stars);
                Camera camera = References.MainCamera;
                if (camera == null) return;
                bool hiddenOnCamera = Manager.GetIndex("Hidden on Camera").enabled;
                if (material == null)
                    material = new Material(GameObj.FindShader("GUI/Text Shader"));

                foreach (VRRig rig in Players.ActiveRigs)
                {
                    if (rig == null || rig.isLocal) continue;
                    if (!stars.TryGetValue(rig, out GameObject star) || star == null)
                    {
                        star = new GameObject("Star of David ESP");
                        stars[rig] = star;
                        for (int triangle = 0; triangle < 2; triangle++)
                        {
                            var child = new GameObject(triangle == 0 ? "Upper Triangle" : "Lower Triangle");
                            child.transform.SetParent(star.transform, false);
                            var line = child.AddComponent<LineRenderer>();
                            line.sharedMaterial = material;
                            line.useWorldSpace = false;
                            line.loop = true;
                            line.positionCount = 3;
                            line.widthMultiplier = 0.018f * Thickness;
                            line.numCornerVertices = 3;
                            line.shadowCastingMode = ShadowCastingMode.Off;
                            line.receiveShadows = false;
                            for (int vertex = 0; vertex < 3; vertex++)
                            {
                                float angle = (90f + triangle * 180f + vertex * 120f) * Mathf.Deg2Rad;
                                line.SetPosition(vertex, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * 0.6f);
                            }
                        }
                    }

                    star.transform.SetPositionAndRotation(rig.transform.position, camera.transform.rotation);
                    star.transform.localScale = Vector3.one * rig.scaleFactor;
                    star.layer = hiddenOnCamera ? 19 : 0;
                    Color color = ThemedColor(rig.playerColor);
                    for (int i = 0; i < star.transform.childCount; i++)
                    {
                        Transform triangle = star.transform.GetChild(i);
                        triangle.gameObject.layer = star.layer;
                        var line = triangle.GetComponent<LineRenderer>();
                        line.startColor = line.endColor = color;
                        line.widthMultiplier = 0.018f * Thickness;
                    }
                }
            }

            public static void Disable()
            {
                foreach (GameObject star in stars.Values)
                    if (star != null) Object.Destroy(star);
                stars.Clear();
                Object.Destroy(material);
                material = null;
            }
        }

        public static void CasualHollowBoxESP()
        {
            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;

            PruneRigObjects(hollowBoxESP);

            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                if (!hollowBoxESP.TryGetValue(vrrig, out GameObject box))
                {
                    box = CreateHollowBox(vrrig);

                    hollowBoxESP.Add(vrrig, box);
                }

                Color color = vrrig.playerColor;
                color = ThemedColor(color, vrrig.transform.position.y);
                if (hoc)
                    box.layer = 19;

                box.GetComponent<Renderer>().material.color = color;

                box.transform.position = vrrig.transform.position;
                box.transform.LookAt(References.HeadCollider.transform.position);
            }
        }

        public static void HollowInfectionBoxESP()
        {
            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;
            bool selfTagged = References.LocalRig.IsTagged();

            PruneRigObjects(hollowBoxESP);

            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                if (!hollowBoxESP.TryGetValue(vrrig, out GameObject box))
                {
                    box = CreateHollowBox(vrrig);

                    hollowBoxESP.Add(vrrig, box);
                }

                Color color = selfTagged ? vrrig.playerColor : vrrig.GetColor();
                color = ThemedColor(color, vrrig.transform.position.y);
                if (hoc)
                    box.layer = 19;

                box.GetComponent<Renderer>().material.color = color;

                bool playerTagged = vrrig.IsTagged();
                box.SetActive((selfTagged ? !playerTagged : playerTagged) || InfectedList().Count <= 0);

                box.transform.position = vrrig.transform.position;
                box.transform.LookAt(References.HeadCollider.transform.position);
            }
        }

        public static void HollowHuntBoxESP()
        {
            if (!Networking.InRoom || ManagerRegistry.GorillaGameManager == null || ManagerRegistry.GorillaGameManager.GameType() != GameModeType.HuntDown)
                return;

            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;

            GorillaHuntManager hunt = ManagerRegistry.GorillaHuntManager;
            NetPlayer target = hunt.GetTargetOf(Networking.LocalPlayer);

            PruneRigObjects(hollowBoxESP);

            foreach (var vrrig in Players.ActiveRigs)
            {
                if (!(!vrrig.isLocal))
                    continue;

                if (!hollowBoxESP.TryGetValue(vrrig, out GameObject box))
                {
                    box = CreateHollowBox(vrrig);

                    hollowBoxESP.Add(vrrig, box);
                }

                NetPlayer owner = GetPlayerFromVRRig(vrrig);
                NetPlayer theirTarget = hunt.GetTargetOf(owner);

                Color color = owner == target ? vrrig.GetColor() : theirTarget == Networking.LocalPlayer ? Color.red : Color.clear;
                color = ThemedColor(color, vrrig.transform.position.y);
                if (hoc)
                    box.layer = 19;

                box.GetComponent<Renderer>().material.color = color;
                box.SetActive(owner == target || theirTarget == Networking.LocalPlayer);

                box.transform.position = vrrig.transform.position;
                box.transform.LookAt(References.HeadCollider.transform.position);
            }
        }

        public static void DisableHollowBoxESP()
        {
            foreach (KeyValuePair<VRRig, GameObject> box in hollowBoxESP)
                Object.Destroy(box.Value);

            hollowBoxESP.Clear();
        }
        public static void CasualBreadcrumbs()
        {
            List<VRRig> toRemove = new List<VRRig>();

            foreach (var lines in breadcrumbs.Where(lines => !Players.ActiveRigs.Contains(lines.Key)))
            {
                toRemove.Add(lines.Key);
                Object.Destroy(lines.Value);
            }

            foreach (VRRig rig in toRemove)
                breadcrumbs.Remove(rig);

            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;

            foreach (var rig in Players.ActiveRigs)
            {
                if (!(!rig.isLocal))
                    continue;

                if (!breadcrumbs.TryGetValue(rig, out TrailRenderer trail))
                {
                    trail = rig.head.rigTarget.gameObject.GetOrAddComponent<TrailRenderer>();

                    trail.minVertexDistance = 0.05f;

                    if (smoothLines)
                    {
                        trail.numCapVertices = 10;
                        trail.numCornerVertices = 5;
                    }

                    trail.material.shader = GameObj.FindShader("GUI/Text Shader");
                    trail.time = breadcrumbLength;

                    breadcrumbs.Add(rig, trail);
                }

                trail.startWidth = tracerWidth;
                trail.endWidth = tracerWidth;

                if (hoc)
                    trail.gameObject.layer = 19;

                Color color = rig.GetColor();

                color = ThemedColor(color, rig.transform.position.y);

                trail.startColor = color;
                trail.endColor = color;
            }
        }

        public static void InfectionBreadcrumbs()
        {
            List<VRRig> toRemove = new List<VRRig>();

            foreach (var lines in breadcrumbs.Where(lines => !Players.ActiveRigs.Contains(lines.Key)))
            {
                toRemove.Add(lines.Key);
                Object.Destroy(lines.Value);
            }

            foreach (VRRig rig in toRemove)
                breadcrumbs.Remove(rig);

            if (References.LocalRig == null)
                return;

            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;
            bool selfTagged = References.LocalRig.IsTagged();

            foreach (var rig in Players.ActiveRigs)
            {
                if (rig == null || rig.head == null || !(!rig.isLocal))
                    continue;

                if (!breadcrumbs.TryGetValue(rig, out TrailRenderer trail))
                {
                    trail = rig.head.rigTarget.gameObject.GetOrAddComponent<TrailRenderer>();

                    trail.minVertexDistance = 0.05f;

                    if (smoothLines)
                    {
                        trail.numCapVertices = 10;
                        trail.numCornerVertices = 5;
                    }

                    trail.material.shader = GameObj.FindShader("GUI/Text Shader");
                    trail.time = breadcrumbLength;

                    breadcrumbs.Add(rig, trail);
                }

                trail.startWidth = tracerWidth;
                trail.endWidth = tracerWidth;

                bool playerTagged = rig.IsTagged();
                Color color = selfTagged ? rig.playerColor : rig.GetColor();

                color = ThemedColor(color, rig.transform.position.y);
                if (hoc)
                    trail.gameObject.layer = 19;

                trail.startColor = color;
                trail.endColor = color;

                trail.enabled = (selfTagged ? !playerTagged : playerTagged) || InfectedList().Count <= 0;
            }
        }

        public static void HuntBreadcrumbs()
        {
            if (!Networking.InRoom || ManagerRegistry.GorillaGameManager == null || ManagerRegistry.GorillaGameManager.GameType() != GameModeType.HuntDown)
                return;

            List<VRRig> toRemove = new List<VRRig>();

            foreach (var lines in breadcrumbs.Where(lines => !Players.ActiveRigs.Contains(lines.Key)))
            {
                toRemove.Add(lines.Key);
                Object.Destroy(lines.Value);
            }

            foreach (VRRig rig in toRemove)
                breadcrumbs.Remove(rig);

            bool hoc = Manager.GetIndex("Hidden on Camera").enabled;

            GorillaHuntManager hunt = ManagerRegistry.GorillaHuntManager;
            NetPlayer target = hunt.GetTargetOf(Networking.LocalPlayer);

            foreach (var rig in Players.ActiveRigs)
            {
                if (!(!rig.isLocal))
                    continue;

                if (!breadcrumbs.TryGetValue(rig, out TrailRenderer trail))
                {
                    trail = rig.head.rigTarget.gameObject.GetOrAddComponent<TrailRenderer>();

                    trail.minVertexDistance = 0.05f;

                    if (smoothLines)
                    {
                        trail.numCapVertices = 10;
                        trail.numCornerVertices = 5;
                    }

                    trail.material.shader = GameObj.FindShader("GUI/Text Shader");
                    trail.time = breadcrumbLength;

                    breadcrumbs.Add(rig, trail);
                }

                trail.startWidth = tracerWidth;
                trail.endWidth = tracerWidth;

                NetPlayer owner = rig.GetPlayer();
                NetPlayer theirTarget = hunt.GetTargetOf(owner);

                Color color = owner == target ? rig.GetColor() : theirTarget == Networking.LocalPlayer ? Color.red : Color.clear;

                color = ThemedColor(color, rig.transform.position.y);
                if (hoc)
                    trail.gameObject.layer = 19;

                trail.startColor = color;
                trail.endColor = color;

                trail.enabled = owner == target || theirTarget == Networking.LocalPlayer;
            }
        }

        public static void DisableBreadcrumbs()
        {
            foreach (KeyValuePair<VRRig, TrailRenderer> pred in breadcrumbs)
                Object.Destroy(pred.Value);

            breadcrumbs.Clear();
        }

        public static bool DoPerformanceCheck()
        {
            if (PerformanceVisuals)
            {
                if (Time.time < PerformanceVisualDelay)
                {
                    if (Time.frameCount != DelayChangeStep)
                        return true;
                }
                else
                {
                    PerformanceVisualDelay = Time.time + PerformanceModeStep;
                    DelayChangeStep = Time.frameCount;
                }
            }

            return false;
        }
        public static void ShowButtonColliders()
        {
            if (LeftSphere == null || RightSphere == null)
            {
                if (LeftSphere == null)
                {
                    LeftSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(LeftSphere.GetComponent<SphereCollider>());

                    LeftSphere.transform.parent = References.LeftHand;
                    LeftSphere.transform.localScale = new Vector3(0.01f, 0.01f, 0.01f);
                }

                if (RightSphere == null)
                {
                    RightSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.Destroy(RightSphere.GetComponent<SphereCollider>());

                    RightSphere.transform.parent = References.LeftHand;
                    RightSphere.transform.localScale = new Vector3(0.01f, 0.01f, 0.01f);
                }
            }

            LeftSphere.GetComponent<Renderer>().material.color = backgroundColor.GetCurrentColor();
            LeftSphere.transform.localPosition = pointerOffset;

            RightSphere.GetComponent<Renderer>().material.color = backgroundColor.GetCurrentColor();
            RightSphere.transform.localPosition = pointerOffset;
        }

        public static void HideButtonColliders()
        {
            Object.Destroy(LeftSphere);
            Object.Destroy(RightSphere);

            LeftSphere = null;
            RightSphere = null;
        }

        public static void AutomaticESP(Action infection, Action hunt, Action other)
        {
            if (!Networking.InRoom) return;
            try
            {
                GorillaGameManager gameManager = ManagerRegistry.GorillaGameManager;
                switch (gameManager != null ? gameManager.GameType() : GameModeType.None)
                {
                    case GameModeType.Infection:
                    case GameModeType.InfectionCompetitive:
                    case GameModeType.FreezeTag:
                    case GameModeType.PropHunt:
                    case GameModeType.Ghost:
                    case GameModeType.Ambush:
                        infection.Invoke();
                        break;
                    case GameModeType.HuntDown:
                        hunt.Invoke();
                        break;
                    default:
                        other.Invoke();
                        break;
                }
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void CasualTracers()
        {
            if (DoPerformanceCheck())
                return;

            float lineWidth = tracerWidth * (scaleWithPlayer ? References.Player.scale : 1f);

            foreach (VRRig playerRig in Players.ActiveRigs)
            {
                if (playerRig.isLocal)
                    continue;

                Color lineColor = playerRig.playerColor;

                LineRenderer line = GetLineRender();

                lineColor = ThemedColor(lineColor, playerRig.transform.position.y);

                line.startColor = lineColor;
                line.endColor = lineColor;
                line.startWidth = lineWidth;
                line.endWidth = lineWidth;
                line.SetPosition(0, References.RightHand.position);
                line.SetPosition(1, playerRig.transform.position);
            }
        }

        public static void NearestTracer()
        {
            if (DoPerformanceCheck())
                return;

            float lineWidth = tracerWidth * (scaleWithPlayer ? References.Player.scale : 1f);

            float distance = float.MaxValue;
            VRRig playerRig = References.LocalRig;
            foreach (var rig in Players.ActiveRigs)
            {
                if (!(distance > Vector3.Distance(rig.transform.position, References.LocalRig.transform.position) && !rig.isLocal))
                    continue;

                distance = Vector3.Distance(rig.transform.position, References.LocalRig.transform.position);
                playerRig = rig;
            }

            if (!playerRig.isLocal)
            {
                Color lineColor = playerRig.playerColor;

                LineRenderer line = GetLineRender();

                lineColor = ThemedColor(lineColor, playerRig.transform.position.y);

                line.startColor = lineColor;
                line.endColor = lineColor;
                line.startWidth = lineWidth;
                line.endWidth = lineWidth;
                line.SetPosition(0, References.RightHand.position);
                line.SetPosition(1, playerRig.transform.position);
            }
        }

        public static void InfectionTracers()
        {
            if (DoPerformanceCheck())
                return;

            bool transparentTheme = TransparentVisuals;
            float lineWidth = tracerWidth * (scaleWithPlayer ? References.Player.scale : 1f);

            bool LocalTagged = References.LocalRig.IsTagged();
            bool NoInfected = InfectedList().Count == 0;

            foreach (VRRig playerRig in Players.ActiveRigs)
            {
                if (playerRig.isLocal)
                    continue;

                Color lineColor = playerRig.playerColor;

                if (!NoInfected)
                {
                    if (LocalTagged)
                    {
                        if (playerRig.IsTagged())
                            continue;
                    }
                    else
                    {
                        if (!playerRig.IsTagged())
                            continue;

                        lineColor = playerRig.GetColor();
                    }
                }

                LineRenderer line = GetLineRender();

                if (transparentTheme)
                    lineColor.a = visualAlpha;

                line.startColor = lineColor;
                line.endColor = lineColor;
                line.startWidth = lineWidth;
                line.endWidth = lineWidth;
                line.SetPosition(0, References.RightHand.position);
                line.SetPosition(1, playerRig.transform.position);
            }
        }

        public static void HuntTracers()
        {
            if (DoPerformanceCheck())
                return;

            if (ManagerRegistry.GorillaGameManager == null)
                return;

            if (ManagerRegistry.GorillaGameManager.GameType() != GameModeType.HuntDown)
                return;

            GorillaHuntManager sillyComputer = ManagerRegistry.GorillaHuntManager;

            if (sillyComputer == null)
                return;

            bool transparentTheme = TransparentVisuals;
            float lineWidth = tracerWidth * (scaleWithPlayer ? References.Player.scale : 1f);

            NetPlayer currentTarget = sillyComputer.GetTargetOf(PhotonNetwork.LocalPlayer);

            foreach (var playerRig in Players.ActiveRigs)
            {
                if (!(!playerRig.isLocal))
                    continue;

                if (GetPlayerFromVRRig(playerRig) == currentTarget)
                {
                    Color lineColor = playerRig.playerColor;

                    LineRenderer line = GetLineRender();

                    if (transparentTheme)
                        lineColor.a = visualAlpha;

                    line.startColor = lineColor;
                    line.endColor = lineColor;
                    line.startWidth = lineWidth;
                    line.endWidth = lineWidth;
                    line.SetPosition(0, References.RightHand.position);
                    line.SetPosition(1, playerRig.transform.position);
                }
                else if (sillyComputer.IsTargetOf(GetPlayerFromVRRig(playerRig), PhotonNetwork.LocalPlayer))
                {
                    Color lineColor = Color.red;

                    LineRenderer line = GetLineRender();

                    if (transparentTheme)
                        lineColor.a = visualAlpha;

                    line.startColor = lineColor;
                    line.endColor = lineColor;
                    line.startWidth = lineWidth;
                    line.endWidth = lineWidth;
                    line.SetPosition(0, References.RightHand.position);
                    line.SetPosition(1, playerRig.transform.position);
                }
            }
        }

        public static void CasualBeacons()
        {
            if (DoPerformanceCheck())
                return;

            _ = Manager.GetIndex("Hidden on Camera").enabled;

            foreach (VRRig playerRig in Players.ActiveRigs)
            {
                if (playerRig.isLocal)
                    continue;

                Color lineColor = playerRig.playerColor;

                LineRenderer line = GetLineRender();

                lineColor = ThemedColor(lineColor, playerRig.transform.position.y);

                line.startColor = lineColor;
                line.endColor = lineColor;
                float width = tracerWidth;
                line.startWidth = width;
                line.endWidth = width;
                line.SetPosition(0, playerRig.transform.position + new Vector3(0f, 9999f, 0f));
                line.SetPosition(1, playerRig.transform.position - new Vector3(0f, 9999f, 0f));
            }
        }

        public static void InfectionBeacons()
        {
            if (DoPerformanceCheck())
                return;

            _ = Manager.GetIndex("Hidden on Camera").enabled;

            bool LocalTagged = References.LocalRig.IsTagged();
            bool NoInfected = InfectedList().Count == 0;

            foreach (VRRig playerRig in Players.ActiveRigs)
            {
                if (playerRig.isLocal)
                    continue;

                Color lineColor = playerRig.playerColor;

                if (!NoInfected)
                {
                    if (LocalTagged)
                    {
                        if (playerRig.IsTagged())
                            continue;
                    }
                    else
                    {
                        if (!playerRig.IsTagged())
                            continue;

                        lineColor = playerRig.GetColor();
                    }
                }

                LineRenderer line = GetLineRender();

                lineColor = ThemedColor(lineColor, playerRig.transform.position.y);

                line.startColor = lineColor;
                line.endColor = lineColor;
                float width = tracerWidth;
                line.startWidth = width;
                line.endWidth = width;
                line.SetPosition(0, playerRig.transform.position + new Vector3(0f, 9999f, 0f));
                line.SetPosition(1, playerRig.transform.position - new Vector3(0f, 9999f, 0f));
            }
        }

        public static void HuntBeacons()
        {
            if (DoPerformanceCheck())
                return;

            if (ManagerRegistry.GorillaGameManager == null)
                return;

            if (ManagerRegistry.GorillaGameManager.GameType() != GameModeType.HuntDown)
                return;

            GorillaHuntManager sillyComputer = ManagerRegistry.GorillaHuntManager;

            if (sillyComputer == null)
                return;


            NetPlayer currentTarget = sillyComputer.GetTargetOf(PhotonNetwork.LocalPlayer);

            foreach (var playerRig in Players.ActiveRigs)
            {
                if (!(!playerRig.isLocal))
                    continue;

                if (GetPlayerFromVRRig(playerRig) == currentTarget)
                {
                    Color lineColor = playerRig.playerColor;
                    LineRenderer line = GetLineRender();

                    lineColor = ThemedColor(lineColor, playerRig.transform.position.y);

                    line.startColor = lineColor;
                    line.endColor = lineColor;
                    float width = tracerWidth;
                    line.startWidth = width;
                    line.endWidth = width;
                    line.SetPosition(0, playerRig.transform.position + new Vector3(0f, 9999f, 0f));
                    line.SetPosition(1, playerRig.transform.position - new Vector3(0f, 9999f, 0f));
                }
                else if (sillyComputer.IsTargetOf(GetPlayerFromVRRig(playerRig), PhotonNetwork.LocalPlayer))
                {
                    Color lineColor = Color.red;

                    LineRenderer line = GetLineRender();

                    lineColor = ThemedColor(lineColor, playerRig.transform.position.y);

                    line.startColor = lineColor;
                    line.endColor = lineColor;
                    float width = tracerWidth;
                    line.startWidth = width;
                    line.endWidth = width;
                    line.SetPosition(0, playerRig.transform.position + new Vector3(0f, 9999f, 0f));
                    line.SetPosition(1, playerRig.transform.position - new Vector3(0f, 9999f, 0f));
                }
            }
        }

        public static void CasualDistanceESP()
        {
            if (DoPerformanceCheck())
                return;

            bool followMenuTheme = Manager.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = TransparentVisuals;
            bool hiddenOnCamera = Manager.GetIndex("Hidden on Camera").enabled;

            Color menuColor = backgroundColor.GetCurrentColor();

            foreach (VRRig playerRig in Players.ActiveRigs)
            {
                if (playerRig.isLocal)
                    continue;

                Color tagColor = followMenuTheme ? textColors[0].GetCurrentColor() : Color.white;
                Color backgroundColor = playerRig.playerColor;

                if (followMenuTheme)
                    backgroundColor = menuColor;

                if (transparentTheme)
                {
                    backgroundColor.a = visualAlpha;
                    tagColor.a = visualAlpha;
                }

                TextMeshPro nameTagText = GetNameTag(hiddenOnCamera);

                nameTagText.gameObject.transform.position = playerRig.transform.position + new Vector3(0f, -0.2f, 0f);
                nameTagText.color = tagColor;

                nameTagText.text = $"{Vector3.Distance(References.MainCamera.transform.position, playerRig.transform.position):F1}m";

                foreach (Transform transform in nameTagText.gameObject.GetComponentsInChildren<Transform>())
                {
                    if (transform.gameObject.name == "bg")
                    {
                        transform.gameObject.GetComponent<Renderer>().material.color = backgroundColor;
                        transform.localScale = new Vector3(nameTagText.GetComponent<Renderer>().bounds.size.x + 0.2f, 0.2f, 0.01f);
                    }
                }
            }
        }

        public static void InfectionDistanceESP()
        {
            if (DoPerformanceCheck())
                return;

            bool followMenuTheme = Manager.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = TransparentVisuals;
            bool hiddenOnCamera = Manager.GetIndex("Hidden on Camera").enabled;

            bool LocalTagged = References.LocalRig.IsTagged();
            bool NoInfected = InfectedList().Count == 0;

            Color menuColor = backgroundColor.GetCurrentColor();

            foreach (VRRig playerRig in Players.ActiveRigs)
            {
                if (playerRig.isLocal)
                    continue;

                Color tagColor = followMenuTheme ? textColors[0].GetCurrentColor() : Color.white;
                Color backgroundColor = playerRig.playerColor;

                if (!NoInfected)
                {
                    if (LocalTagged)
                    {
                        if (playerRig.IsTagged())
                            continue;
                    }
                    else
                    {
                        if (!playerRig.IsTagged())
                            continue;

                        backgroundColor = playerRig.GetColor();
                    }
                }

                if (followMenuTheme)
                    backgroundColor = menuColor;

                if (transparentTheme)
                {
                    backgroundColor.a = visualAlpha;
                    tagColor.a = visualAlpha;
                }

                TextMeshPro nameTagText = GetNameTag(hiddenOnCamera);

                nameTagText.gameObject.transform.position = playerRig.transform.position + new Vector3(0f, -0.2f, 0f);
                nameTagText.color = tagColor;

                nameTagText.text = $"{Vector3.Distance(References.MainCamera.transform.position, playerRig.transform.position):F1}m";

                foreach (Transform transform in nameTagText.gameObject.GetComponentsInChildren<Transform>())
                {
                    if (transform.gameObject.name == "bg")
                    {
                        transform.gameObject.GetComponent<Renderer>().material.color = backgroundColor;
                        transform.localScale = new Vector3(nameTagText.GetComponent<Renderer>().bounds.size.x + 0.2f, 0.2f, 0.01f);
                    }
                }
            }
        }

        public static void HuntDistanceESP()
        {
            if (DoPerformanceCheck())
                return;

            if (ManagerRegistry.GorillaGameManager == null)
                return;

            if (ManagerRegistry.GorillaGameManager.GameType() != GameModeType.HuntDown)
                return;

            GorillaHuntManager sillyComputer = ManagerRegistry.GorillaHuntManager;

            if (sillyComputer == null)
                return;

            bool followMenuTheme = Manager.GetIndex("Follow Menu Theme").enabled;
            bool transparentTheme = TransparentVisuals;
            bool hiddenOnCamera = Manager.GetIndex("Hidden on Camera").enabled;

            Color menuColor = backgroundColor.GetCurrentColor();

            NetPlayer currentTarget = sillyComputer.GetTargetOf(PhotonNetwork.LocalPlayer);

            foreach (var playerRig in Players.ActiveRigs)
            {
                if (!(!playerRig.isLocal))
                    continue;

                if (GetPlayerFromVRRig(playerRig) == currentTarget)
                {
                    Color tagColor = followMenuTheme ? textColors[0].GetCurrentColor() : Color.white;
                    Color backgroundColor = playerRig.playerColor;

                    if (followMenuTheme)
                        backgroundColor = menuColor;

                    if (transparentTheme)
                    {
                        backgroundColor.a = visualAlpha;
                        tagColor.a = visualAlpha;
                    }

                    TextMeshPro nameTagText = GetNameTag(hiddenOnCamera);

                    nameTagText.gameObject.transform.position = playerRig.transform.position + new Vector3(0f, -0.2f, 0f);
                    nameTagText.color = tagColor;

                    nameTagText.text = $"{Vector3.Distance(References.MainCamera.transform.position, playerRig.transform.position):F1}m";

                    foreach (Transform transform in nameTagText.gameObject.GetComponentsInChildren<Transform>())
                    {
                        if (transform.gameObject.name == "bg")
                        {
                            transform.gameObject.GetComponent<Renderer>().material.color = backgroundColor;
                            transform.localScale = new Vector3(nameTagText.GetComponent<Renderer>().bounds.size.x + 0.2f, 0.2f, 0.01f);
                        }
                    }
                }
                else if (sillyComputer.IsTargetOf(GetPlayerFromVRRig(playerRig), PhotonNetwork.LocalPlayer))
                {
                    Color tagColor = followMenuTheme ? textColors[0].GetCurrentColor() : Color.white;
                    Color backgroundColor = Color.red;

                    if (followMenuTheme)
                        backgroundColor = menuColor;

                    if (transparentTheme)
                    {
                        backgroundColor.a = visualAlpha;
                        tagColor.a = visualAlpha;
                    }

                    TextMeshPro nameTagText = GetNameTag(hiddenOnCamera);

                    nameTagText.gameObject.transform.position = playerRig.transform.position + new Vector3(0f, -0.2f, 0f);
                    nameTagText.color = tagColor;

                    nameTagText.text = $"{Vector3.Distance(References.MainCamera.transform.position, playerRig.transform.position):F1}m";

                    foreach (Transform transform in nameTagText.gameObject.GetComponentsInChildren<Transform>())
                    {
                        if (transform.gameObject.name == "bg")
                        {
                            transform.gameObject.GetComponent<Renderer>().material.color = backgroundColor;
                            transform.localScale = new Vector3(nameTagText.GetComponent<Renderer>().bounds.size.x + 0.2f, 0.2f, 0.01f);
                        }
                    }
                }
            }
        }

        private static TextMeshPro GetNameTag(bool hideOnCamera)
        {
            if (nameTagHolder == null)
                nameTagHolder = new GameObject("NameTag_Holder");

            TextMeshPro finalTextMeshPro = null;

            foreach (var TextMeshPro in nameTagPool.Where(TextMeshPro => finalTextMeshPro == null && !TextMeshPro.gameObject.activeInHierarchy))
            {
                TextMeshPro.gameObject.SetActive(true);
                TextMeshPro.gameObject.transform.LookAt(References.MainCamera.transform.position);
                TextMeshPro.gameObject.transform.Rotate(0f, 180f, 0f);

                TextMeshPro.SafeSetFontStyle(activeFontStyle);
                TextMeshPro.SafeSetFont(activeFont);

                finalTextMeshPro = TextMeshPro;
            }

            if (finalTextMeshPro == null)
            {
                GameObject MeshHolder = RegisterVisual(new GameObject("TextMeshProObject"));
                MeshHolder.transform.parent = nameTagHolder.transform;
                TextMeshPro newMesh = MeshHolder.AddComponent<TextMeshPro>();

                Renderer MeshRender = newMesh.GetComponent<Renderer>();

                newMesh.fontSize = 1.8f;
                newMesh.SafeSetFontStyle(activeFontStyle);
                newMesh.alignment = TextAlignmentOptions.Center;
                newMesh.color = Color.white;

                GameObject backgroundObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(backgroundObject.GetComponent<Collider>());

                Renderer backgroundRender = backgroundObject.GetComponent<Renderer>();

                backgroundObject.name = "bg";
                backgroundObject.transform.parent = MeshHolder.transform;
                backgroundObject.transform.localPosition = Vector3.zero;
                backgroundObject.transform.localScale = new Vector3(MeshRender.bounds.size.x + 0.2f, 0.2f, 0.01f);
                backgroundRender.material.shader = GameObj.FindShader("GUI/Text Shader");
                backgroundRender.material.color = Color.white;
                MeshRender.material.renderQueue = backgroundRender.sharedMaterial.renderQueue + 2;

                newMesh.outlineWidth = 0.2f;
                newMesh.outlineColor = Color.black;

                nameTagPool.Add(newMesh);

                finalTextMeshPro = newMesh;
            }

            finalTextMeshPro.gameObject.layer = hideOnCamera ? 19 :
                nameTagHolder.layer;

            return finalTextMeshPro;
        }

        public static void ClearNameTagPool(bool destroy = false)
        {
            if (DoPerformanceCheck())
                return;

            foreach (TextMeshPro TextMeshPro in nameTagPool)
            {
                if (destroy || isNameTagQueued)
                    Object.Destroy(TextMeshPro.gameObject);
                else
                    TextMeshPro.gameObject.SetActive(false);
            }

            if (destroy || isNameTagQueued)
                nameTagPool.Clear();

            isNameTagQueued = false;
        }

        public static LineRenderer GetLineRender()
        {
            bool hideOnCamera = Manager.GetIndex("Hidden on Camera").enabled;

            if (lineRenderHolder == null)
                lineRenderHolder = new GameObject("LineRender_Holder");

            LineRenderer finalRender = null;

            foreach (var line in linePool.Where(line => finalRender == null).Where(line => !line.gameObject.activeInHierarchy))
            {
                line.gameObject.SetActive(true);
                finalRender = line;
            }

            if (finalRender == null)
            {
                GameObject lineHolder = RegisterVisual(new GameObject("LineObject"));
                lineHolder.transform.parent = lineRenderHolder.transform;
                LineRenderer newLine = lineHolder.AddComponent<LineRenderer>();
                if (smoothLines)
                {
                    newLine.numCapVertices = 10;
                    newLine.numCornerVertices = 5;
                }
                newLine.material.shader = GameObj.FindShader("GUI/Text Shader");
                newLine.startWidth = 0.025f;
                newLine.endWidth = 0.025f;
                newLine.positionCount = 2;
                newLine.useWorldSpace = true;

                linePool.Add(newLine);

                finalRender = newLine;
            }

            finalRender.gameObject.layer = hideOnCamera ? 19 : lineRenderHolder.layer;

            return finalRender;
        }

        public static void DrawLine(Vector3 start, Vector3 end, Color startColor, Color endColor, float thickness = 0.02f, float alpha = 1f)
        {
            LineRenderer line = GetLineRender();

            startColor.a = alpha;
            endColor.a = alpha;

            line.startColor = startColor;
            line.endColor = endColor;
            line.startWidth = thickness;
            line.endWidth = thickness;
            line.SetPosition(0, start);
            line.SetPosition(1, end);
        }

        public static void ClearLinePool(bool destroy = false)
        {
            if (DoPerformanceCheck())
                return;

            foreach (LineRenderer line in linePool)
            {
                if (destroy || isLineRenderQueued)
                    Object.Destroy(line.gameObject);
                else
                    line.gameObject.SetActive(false);
            }

            if (destroy || isLineRenderQueued)
                linePool.Clear();

            isLineRenderQueued = false;
        }

        public static void CleanVisualsOnLeave(VRRig rig = null)
        {
            if (rig)
            {
                playerPing.Remove(rig);
                Visual.ntDistanceList.Remove(rig);
                Visual.convertedRigs.Remove(rig);
            }
            else
            {
                playerPing.Clear();
                Visual.ntDistanceList.Clear();
                Visual.convertedRigs.Clear();
            }
        }

        public static void ModChecker(NetPlayer player)
        {
            Dictionary<string, object> customProps = new Dictionary<string, object>();
            foreach (DictionaryEntry dictionaryEntry in player.GetCustomProperties())
                customProps[dictionaryEntry.Key.ToString().ToLower()] = dictionaryEntry.Value;
            List<Module> buttons = new List<Module>
            {
                new Module
                {
                    name = "Exit Mod Checker",
                    method =() => Settings.NavigatePlayer(player),
                    isTogglable = false
                }
            };
            var mods = Visual.modDictionary
               .Where(mod => customProps.ContainsKey(mod.Key.ToLower()))
               .Select((mod, index) => new Module
               {
                   name = $"Mod{index}",
                   displayName = mod.Value,
                   label = true
               });
            if (mods.Any())
                buttons.AddRange(mods);
            else
                buttons.Add(new Module
                {
                    name = "No mods detected",
                    label = true
                });

            Manager.modules["Temporary Category"] = buttons.ToArray();
            Manager.CurrentCategoryName = "Temporary Category";
        }

        [RunOnLaunch(LaunchPriority.Visual)]
        public static void Initialize()
        {
            for (int i = 0; i < 2; i++)
                InstantiateWatch();
        }

        /// <summary>
        /// Client-sided rig scaling,'s DoMonke loop.
        /// Each enabled scale modifier clamps one axis of every rig; Tall and Long win over Short, Flat, Thin and 2D.
        /// </summary>
        public static void MonkeScales()
        {
            bool wide = Manager.GetIndex("Wide Monkes")?.enabled == true;
            bool tall = Manager.GetIndex("Tall Monkes")?.enabled == true;
            bool shortMonke = Manager.GetIndex("Short Monkes")?.enabled == true;
            bool thin = Manager.GetIndex("Thin Monkes")?.enabled == true;
            bool longMonke = Manager.GetIndex("Long Monkes")?.enabled == true;
            bool flat = Manager.GetIndex("Flat Monkes")?.enabled == true;
            bool twoD = Manager.GetIndex("2D Monkes")?.enabled == true;

            foreach (VRRig rig in Players.ActiveRigs)
            {
                Vector3 scale = rig.transform.localScale;

                scale.x = wide ? 2.7f : thin ? 0.34f : 1f;
                scale.y = tall ? 2.7f : shortMonke ? 0.34f : flat ? 0.001f : 1f;
                scale.z = longMonke ? 2.7f : twoD ? 0.001f : 1f;

                rig.transform.localScale = scale;
            }
        }

        public static void DisableMonkeScales()
        {
            if (Manager.GetIndex("Wide Monkes")?.enabled == true || Manager.GetIndex("Tall Monkes")?.enabled == true ||
                Manager.GetIndex("Short Monkes")?.enabled == true || Manager.GetIndex("Thin Monkes")?.enabled == true ||
                Manager.GetIndex("Long Monkes")?.enabled == true || Manager.GetIndex("Flat Monkes")?.enabled == true ||
                Manager.GetIndex("2D Monkes")?.enabled == true)
                return;

            foreach (VRRig rig in Players.ActiveRigs)
                rig.transform.localScale = Vector3.one;
        }

        private static readonly HashSet<VRRig> goompsHidden = new HashSet<VRRig>();
        private static readonly Dictionary<VRRig, Dictionary<Renderer, bool>> goompsRenderers = new Dictionary<VRRig, Dictionary<Renderer, bool>>();
        private static readonly List<Renderer> goompsRendererBuffer = new List<Renderer>();
        private static float goompsRadius = 0.65f;

        public static void SetGOOMPSRadius(int v) =>
            goompsRadius = v / 20f;

        private static void SetGOOMPSVisibility(VRRig rig, bool visible)
        {
            if (visible && goompsRenderers.TryGetValue(rig, out var savedRenderers))
            {
                foreach (var entry in savedRenderers)
                    if (entry.Key != null)
                        entry.Key.forceRenderingOff = entry.Value;
                goompsRenderers.Remove(rig);
            }

            if (rig == null)
                return;

            rig.mainSkin.enabled = visible;
            rig.muted = !visible && Manager.GetIndex("GOOMPS Mute Intruders").enabled == true;

            Transform chest = rig.transform.Find("rig/body_pivot/gorillachest");
            if (chest != null)
                chest.gameObject.SetActive(visible);

            Transform face = rig.transform.Find("rig/head/gorillaface");
            if (face != null)
                face.gameObject.SetActive(visible);

            if (!visible)
            {
                if (!goompsRenderers.TryGetValue(rig, out var renderers))
                {
                    renderers = new Dictionary<Renderer, bool>();
                    goompsRenderers.Add(rig, renderers);
                }

                rig.GetComponentsInChildren(true, goompsRendererBuffer);
                HideGOOMPSRenderers(renderers);
                if (rig.cosmetics != null)
                {
                    foreach (GameObject cosmetic in rig.cosmetics)
                    {
                        if (cosmetic == null) continue;
                        cosmetic.GetComponentsInChildren(true, goompsRendererBuffer);
                        HideGOOMPSRenderers(renderers);
                    }
                }
                goompsRendererBuffer.Clear();
            }
        }

        private static void HideGOOMPSRenderers(Dictionary<Renderer, bool> renderers)
        {
            foreach (Renderer renderer in goompsRendererBuffer)
            {
                if (renderer == null) continue;
                if (!renderers.ContainsKey(renderer))
                    renderers.Add(renderer, renderer.forceRenderingOff);
                renderer.forceRenderingOff = true;
            }
        }

        public static void GOOMPS()
        {
            VRRig local = References.LocalRig;
            if (local == null)
                return;

            foreach (VRRig rig in goompsHidden.ToList())
            {
                if (rig == null || !Players.ActiveRigs.Contains(rig))
                {
                    SetGOOMPSVisibility(rig, true);
                    goompsHidden.Remove(rig);
                }
            }

            bool noise = Manager.GetIndex("GOOMPS Hide Noise").enabled == true;
            Vector3 origin = local.transform.position;

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig.isLocal)
                    continue;

                bool inside = Vector3.Distance(rig.transform.position, origin) < goompsRadius;

                if (inside)
                {
                    bool newlyHidden = goompsHidden.Add(rig);
                    SetGOOMPSVisibility(rig, false);
                    if (newlyHidden && noise)
                        local.tagSound.PlayOneShot(local.clipToPlay[5]);
                }
                else if (!inside && goompsHidden.Remove(rig))
                    SetGOOMPSVisibility(rig, true);
            }
        }

        public static void DisableGOOMPS()
        {
            foreach (VRRig rig in goompsHidden)
                SetGOOMPSVisibility(rig, true);

            goompsHidden.Clear();
        }
        #endregion
    }

    // Reduced port of GorillaLegs by PurpleMoonieee-Real (GPL-3.0): https://github.com/PurpleMoonieee-Real/GorillaLegs
    public static class Legs
    {
        private const float ShoulderDrop = 0.35f;
        private const float HandRaise = 0.002f;
        private const float HandTowardTorso = 0.0465f;

        public static bool enabled;

        private sealed class HandProxy
        {
            public Transform source, proxy;
            public Vector3 rootToMarkerLocal;
            public readonly Dictionary<Transform, Transform> map = new Dictionary<Transform, Transform>();
        }

        private sealed class BoneBackup
        {
            public SkinnedMeshRenderer renderer;
            public Transform[] bones;
            public Transform rootBone;
        }

        private sealed class RigState
        {
            public Transform leftShoulder, rightShoulder;
            public Vector3 leftOriginal, rightOriginal;
            public bool hasOriginals, visualReady;
            public float nextLookup;
            public readonly List<HandProxy> hands = new List<HandProxy>();
            public readonly List<BoneBackup> backups = new List<BoneBackup>();
        }

        private static readonly Dictionary<VRRig, RigState> states = new Dictionary<VRRig, RigState>();

        private static Transform FindDescendant(Transform root, string name)
        {
            if (root.name == name)
                return root;

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDescendant(root.GetChild(i), name);
                if (found != null)
                    return found;
            }

            return null;
        }

        private static Transform CloneTree(Transform source, Transform parent, Dictionary<Transform, Transform> map)
        {
            GameObject clone = new GameObject("__LegsVisual_" + source.name) { hideFlags = HideFlags.HideInHierarchy };
            clone.transform.SetParent(parent, false);
            clone.transform.localPosition = source.localPosition;
            clone.transform.localRotation = source.localRotation;
            clone.transform.localScale = source.localScale;
            map[source] = clone.transform;

            for (int i = 0; i < source.childCount; i++)
                CloneTree(source.GetChild(i), clone.transform, map);

            return clone.transform;
        }

        private static HandProxy CreateHand(Transform rig, string root, string marker)
        {
            Transform source = rig.Find(root);
            SphereCollider collider = rig.Find(marker)?.GetComponent<SphereCollider>();
            if (source == null || collider == null)
                return null;

            HandProxy hand = new HandProxy
            {
                source = source,
                rootToMarkerLocal = source.InverseTransformVector(collider.bounds.center - source.position)
            };

            hand.proxy = CloneTree(source, source.parent, hand.map);
            return hand;
        }

        private static void CreateProxies(VRRig rig, RigState state)
        {
            HandProxy left = CreateHand(rig.transform, "rig/hand.L", "rig/hand.L/palm.01.L/GameGrabbableL/ScannableHand");
            HandProxy right = CreateHand(rig.transform, "rig/hand.R", "rig/hand.R/palm.01.R/GameGrabbableR/ScannableHand");

            if (left == null || right == null)
            {
                foreach (HandProxy hand in new[] { left, right })
                    if (hand != null)
                        Object.Destroy(hand.proxy.gameObject);

                return;
            }

            Dictionary<Transform, Transform> all = new Dictionary<Transform, Transform>(left.map);
            foreach (KeyValuePair<Transform, Transform> pair in right.map)
                all[pair.Key] = pair.Value;

            foreach (SkinnedMeshRenderer renderer in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Transform[] original = renderer.bones;
                if (original == null || original.Length == 0)
                    continue;

                Transform[] replaced = (Transform[])original.Clone();
                bool changed = false;
                for (int i = 0; i < original.Length; i++)
                {
                    if (original[i] != null && all.TryGetValue(original[i], out Transform proxy))
                    {
                        replaced[i] = proxy;
                        changed = true;
                    }
                }

                Transform originalRoot = renderer.rootBone;
                bool rootChanged = originalRoot != null && all.TryGetValue(originalRoot, out Transform proxyRoot);
                if (!changed && !rootChanged)
                    continue;

                state.backups.Add(new BoneBackup { renderer = renderer, bones = original, rootBone = originalRoot });
                renderer.bones = replaced;
                if (rootChanged)
                    renderer.rootBone = all[originalRoot];
            }

            if (state.backups.Count == 0)
            {
                Object.Destroy(left.proxy.gameObject);
                Object.Destroy(right.proxy.gameObject);
                return;
            }

            state.hands.Add(left);
            state.hands.Add(right);
            state.visualReady = true;
        }

        public static void Apply(VRRig rig)
        {
            if (!enabled || rig == null)
                return;

            if (!states.TryGetValue(rig, out RigState state))
                states[rig] = state = new RigState();

            if (state.leftShoulder == null)
                state.leftShoulder = FindDescendant(rig.transform, "shoulder.L");
            if (state.rightShoulder == null)
                state.rightShoulder = FindDescendant(rig.transform, "shoulder.R");

            if (!state.visualReady && Time.unscaledTime >= state.nextLookup)
            {
                state.nextLookup = Time.unscaledTime + 1f;
                CreateProxies(rig, state);
            }

            if (state.leftShoulder == null || state.rightShoulder == null)
                return;

            if (!state.hasOriginals)
            {
                state.leftOriginal = state.leftShoulder.localPosition;
                state.rightOriginal = state.rightShoulder.localPosition;
                state.hasOriginals = true;
            }

            state.leftShoulder.localPosition = state.leftOriginal - Vector3.up * ShoulderDrop;
            state.rightShoulder.localPosition = state.rightOriginal - Vector3.up * ShoulderDrop;

            if (!state.visualReady)
                return;

            Vector3 offset = rig.transform.up * (HandRaise - ShoulderDrop) - rig.transform.forward * HandTowardTorso;
            foreach (HandProxy hand in state.hands)
            {
                foreach (KeyValuePair<Transform, Transform> pair in hand.map)
                {
                    if (pair.Key == null || pair.Value == null)
                        continue;

                    pair.Value.localPosition = pair.Key.localPosition;
                    pair.Value.localRotation = pair.Key.localRotation;
                    pair.Value.localScale = pair.Key.localScale;
                }

                hand.proxy.position = hand.source.position + hand.source.TransformVector(hand.rootToMarkerLocal) * 0.5f + offset;
            }
        }

        private static void Restore(VRRig rig, RigState state)
        {
            if (rig != null && state.hasOriginals)
            {
                if (state.leftShoulder != null)
                    state.leftShoulder.localPosition = state.leftOriginal;
                if (state.rightShoulder != null)
                    state.rightShoulder.localPosition = state.rightOriginal;
            }

            foreach (BoneBackup backup in state.backups)
            {
                if (backup.renderer == null)
                    continue;

                backup.renderer.bones = backup.bones;
                backup.renderer.rootBone = backup.rootBone;
            }

            foreach (HandProxy hand in state.hands)
                if (hand.proxy != null)
                    Object.Destroy(hand.proxy.gameObject);
        }

        public static void Enable() => enabled = true;

        public static void Update()
        {
            foreach (VRRig rig in states.Keys.ToList())
            {
                if (rig != null && Players.ActiveRigs.Contains(rig))
                    continue;

                Restore(rig, states[rig]);
                states.Remove(rig);
            }
        }

        public static void Disable()
        {
            enabled = false;

            foreach (KeyValuePair<VRRig, RigState> pair in states)
                Restore(pair.Key, pair.Value);

            states.Clear();
        }
    }

    [HarmonyPatch(typeof(VRRig), nameof(VRRig.PostTick))]
    public class LegsPatch
    {
        public static void Postfix(VRRig __instance) =>
            Legs.Apply(__instance);
    }

    /// <summary>
    /// Client-side rig color effects: extreme "cursed" color combos (NaN, ±infinity,
    /// min/max) and neon (normal color times a multiplier).
    ///
    /// STRICTLY CLIENT SIDE. Only the local rig's body material is touched through
    /// GorillaBodyRenderer.UpdateColor, which sets the material instance directly.
    /// playerColor is never sent through RPC_InitializeNoobMaterial and nothing is
    /// pushed to Photon — an uncapped color send is what flags accounts, so these
    /// must never network.
    /// </summary>
    public static class RigColorFX
    {
        private const float PInf = float.PositiveInfinity;
        private const float NInf = float.NegativeInfinity;
        private const float NotANumber = float.NaN;
        private const float Max = float.MaxValue;
        private const float Min = float.MinValue;

        public static readonly string[] PresetNames =
        {
            "Black Red Outline",
            "Black Green Outline",
            "Black Blue Outline",
            "Black Red Glow",
            "Black Green Glow",
            "Black Blue Glow",
            "Void (NaN)",
            "Pitch Black",
            "Negative Max",
            "Blinding White",
            "Positive Max",
            "Red Void",
            "Green Void",
            "Blue Void"
        };

        private static readonly Color[] Presets =
        {
            new Color(NInf, 0f, 0f, 1f),
            new Color(0f, NInf, 0f, 1f),
            new Color(0f, 0f, NInf, 1f),
            new Color(PInf, 0f, 0f, 1f),
            new Color(0f, PInf, 0f, 1f),
            new Color(0f, 0f, PInf, 1f),
            new Color(NotANumber, NotANumber, NotANumber, 1f),
            new Color(NInf, NInf, NInf, 1f),
            new Color(Min, Min, Min, 1f),
            new Color(PInf, PInf, PInf, 1f),
            new Color(Max, Max, Max, 1f),
            new Color(PInf, NInf, NInf, 1f),
            new Color(NInf, PInf, NInf, 1f),
            new Color(NInf, NInf, PInf, 1f)
        };

        public static int PresetIndex;
        public static bool PresetActive;
        public static bool NeonActive;
        public static int NeonMultiplier = 10;

        private static Color baseColor = Color.white;

        public static void ApplyPreset()
        {
            if (!PresetActive)
                return;
            int index = Mathf.Clamp(PresetIndex, 0, Presets.Length - 1);
            SetLocal(Presets[index]);
        }

        public static void StopPreset()
        {
            PresetActive = false;
            Restore();
        }

        public static void ApplyNeon()
        {
            if (!NeonActive)
                return;

            float m = Mathf.Max(1, NeonMultiplier);
            SetLocal(new Color(baseColor.r * m, baseColor.g * m, baseColor.b * m, 1f));
        }

        public static void StartNeon()
        {
            CaptureBaseColor();
            NeonActive = true;
            ApplyNeon();
        }

        public static void StopNeon()
        {
            NeonActive = false;
            Restore();
        }

        public static void CaptureBaseColor()
        {
            baseColor = References.LocalRig != null ? References.LocalRig.playerColor : Color.white;
        }

        private static void SetLocal(Color color)
        {
            VRRig rig = References.LocalRig;
            if (rig == null)
                return;

            if (rig.bodyRenderer != null)
            {
                rig.bodyRenderer.EnsureInstantiatedMaterial();
                Material mat = rig.bodyRenderer.myDefaultSkinMaterialInstance;
                if (mat != null)
                {
                    mat.color = color;
                    return;
                }
            }

            if (rig.mainSkin != null && rig.mainSkin.material != null)
                rig.mainSkin.material.color = color;
        }

        public static void Restore()
        {
            VRRig rig = References.LocalRig;
            if (rig == null)
                return;
            SetLocal(rig.playerColor);
        }
    }
}
