/*
 * ii's Stupid Menu  Modules/Classes/Textures/RealisticTextures.cs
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
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using static iiMenu.Libraries.Core.Assets;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace iiMenu.Modules.Classes
{
    // Draws a realistic version of every map texture on the GPU once, then swaps the map's shader for one that uses them
    public class RealisticTextures : MonoBehaviour
    {
        public static readonly string[] QualityNames = { "Low", "Medium", "High" };
        private static readonly int[] Sizes = { 512, 1024, 2048 };
        private static readonly int[] MaxLayers = { 256, 192, 96 };

        public static int Quality = 1;
        public static float Bumps = 1f;
        public static float Shine = 1f;
        public static float Occlusion = 1f;
        public static bool LiveReflections = true;
        public static bool HexTiling = true;

        private const string BundleName = "realistictextures-v1";
        private const int LookupSize = 16384;
        private const int FarStart = 257;
        private const int PartsSize = 1024;
        private const int DetailLayers = 12;
        private const int PrintSize = 8;
        private const int PrintColumns = 32;
        private const float SplitBorder = 1f / 64f;
        private const float PrintLimit = 1.5f;
        private const int RenderersPerFrame = 200;
        private const float ScanInterval = 10f;
        private const int UsesPerFrame = 400;
        private const float PixelsPerMeter = 1100f;
        private const float CellSize = 8f;
        private const long MostSaved = 4L << 30;
        private const int UploadPerFrame = 1500000;

        private const string AtlasKeyword = "_USE_TEX_ARRAY_ATLAS";
        private const string MeshSliceKeyword = "_GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z";
        private static readonly HashSet<string> Supported = new HashSet<string>
        {
            "_USE_TEXTURE", AtlasKeyword, MeshSliceKeyword, "_UV_SOURCE__UV0", "_WATER_EFFECT", "_HEIGHT_BASED_WATER_EFFECT", "_USE_DAY_NIGHT_LIGHTMAP",
            "_USE_VERTEX_COLOR", "_ALPHATEST_ON", "_GT_RIM_LIGHT", "_REFLECTIONS_BOX_PROJECT",
            "_SPECULAR_HIGHLIGHT", "_TEXEL_SNAP_UVS", "_DAY_CYCLE_BRIGHTNESS__OPTION_1", "_DAY_CYCLE_BRIGHTNESS__OPTION_2", "_GT_RIM_LIGHT_USE_ALPHA"
        };
        // Same order as the bits in RealisticDeform.hlsl
        private static readonly string[] Features =
        {
            "_USE_DEFORM_MAP", "_VERTEX_ANIM_WAVE", "_EMISSION", "_ALPHA_DETAIL_MAP", "_WATER_CAUSTICS", "_INNER_GLOW", "_PARALLAX_PLANAR", "_UV_SHIFT",
            "_MAINTEX_ROTATE", "_UV_WAVE_WARP", "_HALF_LAMBERT_TERM", "_REFLECTIONS", "_REFLECTIONS_ALBEDO_TINT", "_REFLECTIONS_MATCAP",
            "_REFLECTIONS_MATCAP_PERSP_AWARE", "_CRYSTAL_EFFECT", "_UV_SOURCE__WORLD_PLANAR_Y"
        };

        private static readonly string[] TextureNames = { "_RealColor", "_RealNormal", "_RealMask", "_RealHeight" };
        private static readonly GraphicsFormat[] TextureFormats = { GraphicsFormat.RGBA_BC7_SRGB, GraphicsFormat.RG_BC5_UNorm, GraphicsFormat.RG_BC5_UNorm, GraphicsFormat.R_BC4_UNorm };

        private sealed class Recipe
        {
            public string Kind;
            public Vector4 First, Second, Part;
            public byte[] Print;
            public uint Detail;
        }

        private sealed class Atlas
        {
            public Texture2DArray Texture;
            public int Start;
            public Color32[] Prints;
            public bool PrintsAsked;
        }

        private sealed class Slot
        {
            public Atlas Atlas;
            public int Slice;
            public int Near = -1, Far = -1;
            public int Split = 1;
            public bool Soft;
            public uint? Detail;
            public float Pixels, Counted;
            public bool Special, OnlyWindows;
            public readonly HashSet<Material> Shows = new HashSet<Material>();
        }

        // Full size layers for what is close, half size ones for everything
        private sealed class Store
        {
            public string Suffix;
            public int Size;
            public readonly Texture2DArray[] Textures = new Texture2DArray[4];
            public Texture2DArray Next;
            public Slot[] Layers = Array.Empty<Slot>();
        }

        // A place on the map that shows a texture
        private struct Use
        {
            public Slot Slot;
            public Bounds Area;
            public float Tile;
            public bool Shown;
        }

        private sealed class Swapped
        {
            public Material Material;
            public Shader Shader;
            public bool Simple;
            public string[] Keywords;
            public int Queue;
            public Texture Atlas;
            public float Slice;
            public Slot Shown;
            public Texture Given;
        }

        private sealed class Cell
        {
            public int Slice;
            public Vector3 Low, High;
            public Vector2 From, To;
        }

        private sealed class MeshSlices
        {
            public Cell[][] Parts;
        }

        private struct Waiting
        {
            public Renderer Renderer;
            public Mesh Mesh;
            public int Part;
            public Atlas Atlas;
            public Material Material;
            public bool Shown;
        }

        // One finished texture on its way from the graphics card to the disk
        private sealed class Saving
        {
            public string File;
            public byte[] Bytes;
            public int Used, Left;
            public bool Failed;
        }

        private static RealisticTextures active;

        // For the Shaders mod, which reads the bumps through the shader's Normals pass and tells where its sun is
        public static bool Ready => active != null && active.scanned;
        public static Vector3? Sun;
        public static bool Glows(Material material) =>
            active != null && active.materials.TryGetValue(material, out Swapped swapped) ? swapped.Keywords.Contains("_EMISSION") : material.IsKeywordEnabled("_EMISSION");
        public static (Texture Atlas, float Slice) MapTexture(Material material) =>
            active != null && active.materials.TryGetValue(material, out Swapped swapped) ? (swapped.Atlas, swapped.Slice) : (material.GetTexture("_BaseMap_Atlas"), material.GetFloat("_BaseMap_AtlasSlice"));
        private static List<Recipe> recipes;

        private Shader mapShader;
        private Material bake;
        private GraphicsBuffer lookup;
        private readonly uint[] lookupData = new uint[LookupSize + PartsSize];
        private int lookupUsed, partsUsed;
        private RenderTexture detail;
        private int detailDone;

        private readonly Dictionary<Texture, Atlas> atlases = new Dictionary<Texture, Atlas>();
        private readonly Dictionary<Material, Swapped> materials = new Dictionary<Material, Swapped>();
        private readonly HashSet<Material> ignored = new HashSet<Material>(), worn = new HashSet<Material>();
        private readonly Dictionary<long, Slot> slots = new Dictionary<long, Slot>();
        private readonly Dictionary<Mesh, MeshSlices> meshes = new Dictionary<Mesh, MeshSlices>();
        private readonly List<Waiting> waiting = new List<Waiting>();
        private readonly Queue<Renderer> queue = new Queue<Renderer>();
        private readonly List<Material> shared = new List<Material>();
        private List<Use> uses = new List<Use>(), found = new List<Use>();
        private int counted;
        private bool scanning, scanned;
        private float nextScan, nextProgress, busyUntil, nextPace, nextMost;
        private int logged;
        private int pace = 1, mostPace = 8;

        private readonly Queue<Action> work = new Queue<Action>();
        private bool ready;
        private readonly Store near = new Store { Suffix = "" }, far = new Store { Suffix = "Far" };
        private RenderTexture color, body, normal, mask, blocks, smallBlocks, readBlocks, readSmallBlocks;
        private Slot baking;
        private int bakeNear, bakeFar, square, step, size;
        private readonly List<Recipe> bakeRecipes = new List<Recipe>();

        private static readonly ConcurrentDictionary<string, bool> saved = new ConcurrentDictionary<string, bool>();
        private static Task<string> folder;
        private readonly Dictionary<(int, int), Texture2DArray> uploads = new Dictionary<(int, int), Texture2DArray>();
        private Task<byte[][]> loading;
        private Saving saveNear, saveFar;
        private string bakeName;

        private Camera probe;
        private RenderTexture probeCube;
        private int probeSide;
        private bool probeReady;
        private float nextProbe, probeTime;

        public static void Set(Action change)
        {
            int before = Quality;
            change();
            if (active == null) return;
            if (Quality != before && active.ready)
                active.ResetTextures();
            active.ApplySettings();
        }

        private void OnEnable()
        {
            active = this;
            ready = scanning = scanned = false;
            logged = 0;
            work.Clear();
            ApplySettings();
            SceneManager.sceneLoaded += OnSceneLoaded;
            RenderPipelineManager.beginCameraRendering += OnCamera;
            AssetBundleLoader.Ensure($"{PluginInfo.ServerResourcePath}/AssetBundles/{BundleName}", AssetBundleLoader.PathFor(BundleName), null, Prepare,
                validate: bundle => bundle.Contains("RealisticMap") && bundle.Contains("RealisticBake") && bundle.Contains("RealisticRecipes"));
        }

        private void Prepare(AssetBundle bundle)
        {
            if (this == null || active != this || !enabled) return;
            if (bundle == null)
            {
                Notifications.SendFormat("red", "REALISTIC TEXTURES", "The shaders could not be downloaded. Try again later.");
                return;
            }

            folder ??= Task.Run(FindSaved);
            work.Clear();
            work.Enqueue(() => mapShader = bundle.LoadAsset<Shader>("RealisticMap"));
            work.Enqueue(() =>
            {
                Shader bakeShader = bundle.LoadAsset<Shader>("RealisticBake");
                if (mapShader == null || bakeShader == null || !mapShader.isSupported || !bakeShader.isSupported)
                {
                    Logs.LogError("Realistic Textures shaders are missing or not supported on this graphics card.");
                    enabled = false;
                    return;
                }
                bake = new Material(bakeShader) { hideFlags = HideFlags.HideAndDontSave };
            });
            // The graphics driver compiles a pass when it first sees it, which can freeze for seconds. One a frame ahead of time gives it a head start
            foreach (bool stereo in new[] { false, true })
                foreach (string keywords in new[] { "", "REAL_ALPHATEST", "REAL_FEATURES", "REAL_FEATURES REAL_ALPHATEST", "REAL_SPECIAL", "REAL_SPECIAL REAL_FEATURES", "REAL_SPECIAL REAL_ALPHATEST", "REAL_SPECIAL REAL_FEATURES REAL_ALPHATEST" })
                    work.Enqueue(() => WarmMap(stereo, keywords));
            work.Enqueue(() =>
            {
                recipes ??= ReadRecipes(bundle.LoadAsset<TextAsset>("RealisticRecipes").bytes);
                lookup = new GraphicsBuffer(GraphicsBuffer.Target.Structured, lookupData.Length, sizeof(uint));
                Shader.SetGlobalBuffer("_RealLookup", lookup);
                ResetTextures();
                for (int i = bake.passCount - 1; i >= 0; i--)
                {
                    int pass = i;
                    work.Enqueue(() => bake.SetPass(pass));
                }
            });
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            RenderPipelineManager.beginCameraRendering -= OnCamera;
            foreach (Swapped swapped in materials.Values)
                Restore(swapped);
            materials.Clear();
            work.Clear();
            ready = false;
            Shader.DisableKeyword("IIMENU_STEREO_INSTANCING");
            Shader.DisableKeyword("REAL_LOW");
            Shader.DisableKeyword("IIMENU_STEREO_MULTIVIEW");
            ReleaseTextures();
            lookup?.Release();
            lookup = null;
            if (bake != null) Destroy(bake);
            if (probeCube != null)
            {
                probeCube.Release();
                Destroy(probeCube);
            }
            if (active == this) active = null;
        }

        private void WarmMap(bool stereo, string keywords)
        {
            if (stereo && !UnityEngine.XR.XRSettings.enabled) return;
            Material map = new Material(mapShader);
            if (stereo) map.EnableKeyword(UnityEngine.XR.XRSettings.stereoRenderingMode == UnityEngine.XR.XRSettings.StereoRenderingMode.SinglePassMultiview ? "IIMENU_STEREO_MULTIVIEW" : "IIMENU_STEREO_INSTANCING");
            foreach (string keyword in keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                map.EnableKeyword(keyword);
            for (int i = 0; i < map.passCount; i++)
                map.SetPass(i);
            Destroy(map);
        }

        private static List<Recipe> ReadRecipes(byte[] data)
        {
            List<Recipe> list = new List<Recipe>();
            using BinaryReader reader = new BinaryReader(new MemoryStream(data));
            Vector4 Four() => new Vector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            for (int count = reader.ReadInt32(); count > 0; count--)
                list.Add(new Recipe { Kind = reader.ReadString(), First = Four(), Second = Four(), Part = Four(), Detail = reader.ReadByte(), Print = reader.ReadBytes(PrintSize * PrintSize * 3) });
            return list;
        }

        private void ApplySettings()
        {
            Shader.SetGlobalVector("_RealParams", new Vector4(Bumps, Shine, Occlusion, SplitBorder));
            SetKeyword("REAL_LOW", Quality == 0);
            Shader.SetGlobalFloat("_RealDepth", Quality < 2 ? 0f : Bumps);
            SetSun();
            Shader.SetGlobalVector("_RealCubeParams", new Vector4(LiveReflections && probeReady ? 1f : 0f, 6f, HexTiling ? 1f : 0f, 0f));
            if (probeCube == null)
                Shader.SetGlobalTexture("_RealCube", CoreUtils.blackCubeTexture);
        }

        private static void SetSun()
        {
            Vector3 sun = Sun ?? new Vector3(0.45f, 0.75f, 0.3f);
            Shader.SetGlobalVector("_RealSun", new Vector4(sun.x, sun.y, sun.z, Mathf.Clamp01(Bumps)));
        }

        private static void OnCamera(ScriptableRenderContext context, Camera camera)
        {
            var mode = UnityEngine.XR.XRSettings.stereoRenderingMode;
            bool stereo = camera.stereoEnabled;
            SetKeyword("IIMENU_STEREO_INSTANCING", stereo && mode == UnityEngine.XR.XRSettings.StereoRenderingMode.SinglePassInstanced);
            SetKeyword("IIMENU_STEREO_MULTIVIEW", stereo && mode == UnityEngine.XR.XRSettings.StereoRenderingMode.SinglePassMultiview);
            Shader.SetGlobalFloat("_RealDynamic", Shader.IsKeywordEnabled("_ZONE_DYNAMIC_LIGHTS__CUSTOMVERTEX") ? 1f : 0f);
        }

        private static void SetKeyword(string keyword, bool on)
        {
            if (on) Shader.EnableKeyword(keyword);
            else Shader.DisableKeyword(keyword);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) =>
            nextScan = Mathf.Min(nextScan, Time.unscaledTime + 1f);

        private void Update()
        {
            SetSun();
            if (work.Count > 0) work.Dequeue()();
            if (!ready) return;

            if (Time.unscaledTime >= nextScan && !scanning)
            {
                nextScan = Time.unscaledTime + ScanInterval;
                scanning = true;
                found.Clear();
                waiting.Clear();
                ignored.Clear();
                foreach (Mesh gone in meshes.Keys.Where(mesh => mesh == null).ToArray())
                    meshes.Remove(gone);
                foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    queue.Enqueue(renderer);
                foreach (SkinnedMeshRenderer renderer in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    queue.Enqueue(renderer);
                return;
            }

            Vector3 eye = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            Stopwatch spent = Stopwatch.StartNew();
            for (int i = 0; i < RenderersPerFrame && queue.Count > 0 && spent.ElapsedMilliseconds < 2; i++)
            {
                Renderer renderer = queue.Dequeue();
                if (renderer != null)
                    Visit(renderer, eye);
            }

            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                Waiting entry = waiting[i];
                MeshSlices read = null;
                if (entry.Mesh != null && meshes.TryGetValue(entry.Mesh, out read) && read.Parts == null) continue;
                waiting.RemoveAt(i);
                if (read == null || entry.Renderer == null || entry.Part >= read.Parts.Length) continue;
                Matrix4x4 turn = entry.Renderer.localToWorldMatrix;
                foreach (Cell cell in read.Parts[entry.Part])
                    Want(entry.Atlas, cell.Slice, Turned(turn, cell.Low, cell.High), (cell.High - cell.Low).magnitude / Mathf.Max((cell.To - cell.From).magnitude, 0.001f), entry.Shown, eye, entry.Material);
            }

            if (scanning && queue.Count == 0 && (waiting.Count == 0 || Time.unscaledTime > nextScan + ScanInterval))
            {
                (uses, found) = (found, uses);
                scanning = false;
                ShowNew();
                if (!scanned) busyUntil = Time.unscaledTime + 5f;
                scanned = true;
                counted = 0;
                foreach (Slot slot in slots.Values)
                    slot.Counted = 0f;
            }

            Count(eye);
            SetPace();
            for (int i = 0; i < pace && scanned && work.Count == 0; i++)
            {
                Bake();
                if (baking == null || loading != null) break;
            }
            LogProgress();
            if (scanned) RenderProbe();
        }

        // Does more each frame for as long as the game keeps up with the headset
        private void SetPace()
        {
            float now = Time.unscaledTime, rate = UnityEngine.XR.XRSettings.enabled ? UnityEngine.XR.XRDevice.refreshRate : 60f;
            if (Time.unscaledDeltaTime > 1.4f / (rate > 0f ? rate : 72f))
            {
                if (pace > 1) mostPace = pace - 1;
                pace = Mathf.Max(1, pace / 2);
                nextPace = now + 2f;
                nextMost = now + 15f;
                return;
            }
            if (mostPace < 8 && now > nextMost)
            {
                mostPace++;
                nextMost = now + 15f;
            }
            if (now < nextPace || pace >= mostPace) return;
            pace++;
            nextPace = now + 0.3f;
        }

        private void LogProgress()
        {
            if (baking != null || work.Count > 0) busyUntil = Time.unscaledTime + 5f;
            if (Time.unscaledTime < nextProgress) return;
            nextProgress = Time.unscaledTime + 5f;
            int done = 0, all = 0;
            foreach (Slot slot in slots.Values)
            {
                if (slot.Pixels < 0.1f) continue;
                all++;
                if (slot.Near >= 0 || slot.Far >= 0) done++;
            }
            if (!scanned || scanning || done < all && Time.unscaledTime <= busyUntil || Mathf.Abs(all - logged) < 5) return;
            logged = all;
            Material[] alive = materials.Values.Where(swapped => swapped.Material != null).Select(swapped => swapped.Material).ToArray();
            string skipped = string.Join(", ", ignored.Where(material => material != null).GroupBy(WhySkipped).OrderByDescending(group => group.Count()).Take(8).Select(group => $"{group.Count()} {group.Key}"));
            Logs.Log($"Realistic Textures: {done} of {all} textures loaded, {alive.Count(material => material.shader == mapShader)} of {alive.Length} materials use them, {worn.Count} belong to players, quality {QualityNames[Quality]}, skipped: {skipped}");
        }

        private static string WhySkipped(Material material)
        {
            if (!material.shader.name.StartsWith("GorillaTag/UberShader")) return "other shader";
            if (!material.IsKeywordEnabled(AtlasKeyword) || !material.IsKeywordEnabled("_USE_TEXTURE")) return "no atlas";
            if (material.GetFloat("_SrcBlend") != 1f || material.GetFloat("_DstBlend") != 0f) return "see through";
            return "with " + (material.enabledKeywords.Select(keyword => keyword.name).FirstOrDefault(name => !Supported.Contains(name) && !Features.Contains(name)) ?? "no room or texture");
        }

        private static Bounds Turned(Matrix4x4 turn, Vector3 low, Vector3 high)
        {
            Vector3 half = (high - low) * 0.5f, x = turn.MultiplyVector(new Vector3(half.x, 0f, 0f)), y = turn.MultiplyVector(new Vector3(0f, half.y, 0f)), z = turn.MultiplyVector(new Vector3(0f, 0f, half.z));
            return new Bounds(turn.MultiplyPoint3x4((low + high) * 0.5f), 2f * new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z)));
        }

        // How many pixels of the screen one repeat of the texture covers where it is closest
        private static float Pixels(Use use, Vector3 eye) =>
            PixelsPerMeter * use.Tile / Mathf.Max(Mathf.Sqrt(use.Area.SqrDistance(eye)), 0.3f) * (use.Shown ? 1f : 1e-6f);

        // Goes over every place again and again, so textures sharpen while the player walks
        private void Count(Vector3 eye)
        {
            for (int i = 0; i < UsesPerFrame && counted < uses.Count; i++)
            {
                Use use = uses[counted++];
                use.Slot.Counted = Mathf.Max(use.Slot.Counted, Pixels(use, eye));
            }
            if (counted == 0 || counted < uses.Count) return;
            foreach (Slot slot in slots.Values)
            {
                slot.Pixels = slot.Counted;
                slot.Counted = 0f;
            }
            counted = 0;
        }

        private void Visit(Renderer renderer, Vector3 eye)
        {
            bool shown = renderer.enabled && renderer.gameObject.activeInHierarchy;
            renderer.GetSharedMaterials(shared);
            // Players and what they wear keep the game's look, also where the map shows the same material
            if (renderer.GetComponentInParent<VRRig>(true) != null)
            {
                foreach (Material material in shared)
                {
                    if (material == null || material.IsKeywordEnabled(MeshSliceKeyword) || !worn.Add(material) || !materials.TryGetValue(material, out Swapped old)) continue;
                    Restore(old);
                    materials.Remove(material);
                }
                return;
            }
            if (renderer is SkinnedMeshRenderer) return;
            for (int i = 0; i < shared.Count; i++)
            {
                Material material = shared[i];
                if (material == null || ignored.Contains(material) || worn.Contains(material)) continue;
                // A map that unloads and comes back has the same materials, but with the game's look again
                if (!materials.TryGetValue(material, out Swapped swapped) || swapped.Material == null || material.shader != (swapped.Simple ? mapShader : swapped.Shader))
                {
                    swapped = Swap(material);
                    if (swapped == null)
                    {
                        ignored.Add(material);
                        continue;
                    }
                }

                Atlas atlas = atlases[swapped.Atlas];
                if (atlas.Texture == null)
                {
                    if (!(material.GetTexture("_BaseMap_Atlas") is Texture2DArray back) || back != swapped.Atlas) continue;
                    atlas.Texture = back;
                }
                if (swapped.Keywords.Contains(MeshSliceKeyword))
                {
                    MeshFilter filter = renderer.GetComponent<MeshFilter>();
                    Mesh mesh = filter != null ? filter.sharedMesh : null;
                    // Empty text has nothing to read, and asking for its vertices throws
                    if (mesh == null || mesh.vertexCount == 0) continue;
                    if (!meshes.ContainsKey(mesh)) ReadSlices(mesh);
                    int first = renderer is MeshRenderer still && renderer.isPartOfStaticBatch ? still.subMeshStartIndex : 0;
                    waiting.Add(new Waiting { Renderer = renderer, Mesh = mesh, Part = first + i, Atlas = atlas, Material = material, Shown = shown });
                }
                else
                {
                    Bounds area = renderer.bounds;
                    Slot slot = Want(atlas, (int)swapped.Slice, area, Mathf.Max(area.size.x, area.size.y, area.size.z), shown, eye, material);
                    if (material.shader != mapShader) swapped.Shown = slot;
                }
            }
        }

        private Swapped Swap(Material material)
        {
            if (!material.shader.name.StartsWith("GorillaTag/UberShader") || !material.IsKeywordEnabled(AtlasKeyword) || !material.IsKeywordEnabled("_USE_TEXTURE") || material.IsKeywordEnabled("_MOUTHCOMP")) return null;
            if (!(material.GetTexture("_BaseMap_Atlas") is Texture2DArray texture)) return null;
            if (material.GetFloat("_SrcBlend") != 1f || material.GetFloat("_DstBlend") != 0f) return null;

            Swapped swapped = new Swapped
            {
                Material = material, Shader = material.shader, Keywords = material.shaderKeywords, Queue = material.renderQueue,
                Atlas = texture, Slice = material.GetFloat("_BaseMap_AtlasSlice")
            };
            // The game leaves names in here that its shader doesn't know, only the enabled ones do something
            bool simple = material.enabledKeywords.Select(keyword => keyword.name).All(keyword => Supported.Contains(keyword) || Features.Contains(keyword));
            if (!simple && material.IsKeywordEnabled(MeshSliceKeyword)) return null;

            if (!atlases.TryGetValue(texture, out Atlas atlas))
            {
                if (lookupUsed + texture.depth > LookupSize) return null;
                atlases[texture] = atlas = new Atlas { Texture = texture, Start = lookupUsed };
                lookupUsed += texture.depth;
            }
            swapped.Simple = simple;
            materials.Remove(material);
            materials[material] = swapped;
            if (!simple) return swapped;

            bool Has(string keyword) => swapped.Keywords.Contains(keyword);
            material.shader = mapShader;
            material.renderQueue = swapped.Queue;
            material.SetVector("_RealFlags", new Vector4(Has("_USE_VERTEX_COLOR") ? 1f : 0f, Has(MeshSliceKeyword) ? 1f : 0f, Has("_USE_DAY_NIGHT_LIGHTMAP") ? 1f : 0f, Has("_WATER_EFFECT") ? 1f : 0f));
            int extra = Features.Select((feature, i) => Has(feature) ? 1 << i : 0).Sum();
            material.SetVector("_RealMore", new Vector4(atlas.Start, 0f, Has("_DAY_CYCLE_BRIGHTNESS__OPTION_2") ? 2f : Has("_DAY_CYCLE_BRIGHTNESS__OPTION_1") ? 1f : 0f, extra));
            if (extra != 0) material.EnableKeyword("REAL_FEATURES");
            if (Has("_ALPHATEST_ON")) material.EnableKeyword("REAL_ALPHATEST");
            return swapped;
        }

        private void Restore(Swapped swapped)
        {
            Material material = swapped.Material;
            if (material == null) return;
            if (material.shader == mapShader)
            {
                foreach (string keyword in new[] { "REAL_ALPHATEST", "REAL_FEATURES", "REAL_SPECIAL" })
                    material.DisableKeyword(keyword);
                material.shader = swapped.Shader;
                material.shaderKeywords = swapped.Keywords;
                material.renderQueue = swapped.Queue;
            }
            else ShowOld(swapped);
        }

        private void ShowOld(Swapped swapped)
        {
            if (swapped.Given == null || swapped.Material == null || swapped.Material.shader != swapped.Shader || swapped.Material.GetTexture("_BaseMap_Atlas") != swapped.Given) return;
            swapped.Material.SetTexture("_BaseMap_Atlas", atlases[swapped.Atlas].Texture);
            swapped.Material.SetFloat("_BaseMap_AtlasSlice", swapped.Slice);
            swapped.Given = null;
        }

        // Materials with glow, waves and such keep the game's shader and only get the sharper picture
        private void ShowNew()
        {
            foreach (Swapped swapped in materials.Values)
            {
                if (swapped.Shown == null || swapped.Material == null || swapped.Material.shader != swapped.Shader) continue;
                int layer = swapped.Shown.Near >= 0 ? swapped.Shown.Near : swapped.Shown.Far;
                if (layer < 0 || swapped.Shown.Split > 1) ShowOld(swapped);
                else
                {
                    swapped.Given = (swapped.Shown.Near >= 0 ? near : far).Textures[0];
                    swapped.Material.SetTexture("_BaseMap_Atlas", swapped.Given);
                    swapped.Material.SetFloat("_BaseMap_AtlasSlice", layer);
                }
            }
        }

        private Slot Want(Atlas atlas, int slice, Bounds area, float tile, bool shown, Vector3 eye, Material material)
        {
            if (slice < 0 || slice >= atlas.Texture.depth) return null;
            long key = atlas.Start + slice;
            if (!slots.TryGetValue(key, out Slot slot))
                slots[key] = slot = new Slot { Atlas = atlas, Slice = slice };
            slot.Shows.Add(material);
            if (slot.Special) ShowSpecial(slot, material);
            Use use = new Use { Slot = slot, Area = area, Tile = Mathf.Clamp(tile, 0.25f, 8f), Shown = shown };
            found.Add(use);
            slot.Pixels = Mathf.Max(slot.Pixels, Pixels(use, eye));
            return slot;
        }

        // Merged map pieces keep the texture number in the mesh, which only the GPU still has a copy of
        private void ReadSlices(Mesh mesh)
        {
            MeshSlices result = new MeshSlices();
            meshes[mesh] = result;
            Bounds whole = mesh.bounds;
            Cell All(int slice) => new Cell { Slice = slice, Low = whole.min, High = whole.max, To = Vector2.one };
            int stream = mesh.GetVertexAttributeStream(VertexAttribute.TexCoord0);
            if (stream < 0 || mesh.GetVertexAttributeDimension(VertexAttribute.TexCoord0) < 3)
            {
                result.Parts = Enumerable.Range(0, mesh.subMeshCount).Select(i => new[] { All(0) }).ToArray();
                return;
            }

            bool halves = mesh.GetVertexAttributeFormat(VertexAttribute.TexCoord0) == VertexAttributeFormat.Float16;
            bool placed = mesh.GetVertexAttributeStream(VertexAttribute.Position) == stream && mesh.GetVertexAttributeFormat(VertexAttribute.Position) == VertexAttributeFormat.Float32;
            int offset = mesh.GetVertexAttributeOffset(VertexAttribute.TexCoord0), place = mesh.GetVertexAttributeOffset(VertexAttribute.Position), wide = halves ? 2 : 4, stride = mesh.GetVertexBufferStride(stream);
            (int first, int count)[] ranges = Enumerable.Range(0, mesh.subMeshCount).Select(i => mesh.GetSubMesh(i)).Select(part => part.vertexCount > 0 ? (part.firstVertex, part.vertexCount) : (0, mesh.vertexCount)).ToArray();
            GraphicsBuffer buffer = mesh.GetVertexBuffer(stream);
            if (buffer == null)
            {
                result.Parts = Array.Empty<Cell[]>();
                return;
            }
            string name = mesh.name;
            AsyncGPUReadback.Request(buffer, request =>
            {
                buffer.Dispose();
                if (request.hasError)
                {
                    Logs.LogError($"Realistic Textures could not read {name}.");
                    result.Parts = Array.Empty<Cell[]>();
                    return;
                }
                byte[] data = request.GetData<byte>().ToArray();
                Task.Run(() =>
                {
                    Cell[][] parts = new Cell[ranges.Length][];
                    float Read(int at) => halves ? Mathf.HalfToFloat(BitConverter.ToUInt16(data, at)) : BitConverter.ToSingle(data, at);
                    for (int i = 0; i < parts.Length; i++)
                    {
                        Dictionary<(int, Vector3Int), Cell> cells = new Dictionary<(int, Vector3Int), Cell>();
                        for (int v = ranges[i].first, end = v + ranges[i].count; v < end; v++)
                        {
                            int at = v * stride;
                            if (at + stride > data.Length) break;
                            int slice = Mathf.Max(0, (int)Read(at + offset + 2 * wide));
                            Vector2 uv = new Vector2(Read(at + offset), Read(at + offset + wide));
                            Vector3 spot = placed ? new Vector3(BitConverter.ToSingle(data, at + place), BitConverter.ToSingle(data, at + place + 4), BitConverter.ToSingle(data, at + place + 8)) : Vector3.zero;
                            (int, Vector3Int) key = (slice, Vector3Int.FloorToInt(spot / CellSize));
                            if (!cells.TryGetValue(key, out Cell cell))
                                cells[key] = cell = placed ? new Cell { Slice = slice, Low = spot, High = spot, From = uv, To = uv } : All(slice);
                            if (!placed) continue;
                            cell.Low = Vector3.Min(cell.Low, spot);
                            cell.High = Vector3.Max(cell.High, spot);
                            cell.From = Vector2.Min(cell.From, uv);
                            cell.To = Vector2.Max(cell.To, uv);
                        }
                        parts[i] = cells.Values.ToArray();
                    }
                    result.Parts = parts;
                }).ContinueWith(task => result.Parts ??= Array.Empty<Cell[]>());
            });
        }

        // A tiny copy of every texture tells which recipe belongs to it, so game updates can move them around
        private void ReadPrints(Atlas atlas)
        {
            atlas.PrintsAsked = true;
            int depth = atlas.Texture.depth, rows = (depth + PrintColumns - 1) / PrintColumns;
            RenderTexture target = RenderTexture.GetTemporary(PrintColumns * PrintSize, rows * PrintSize, 0, GraphicsFormat.R8G8B8A8_SRGB);
            using CommandBuffer commands = new CommandBuffer();
            commands.SetRenderTarget(target);
            commands.SetGlobalTexture("_PrintSource", atlas.Texture);
            commands.SetGlobalVector("_PrintInfo", new Vector4(depth, PrintColumns, Mathf.Log(Mathf.Max(1f, atlas.Texture.width / (float)PrintSize), 2f), rows));
            commands.DrawProcedural(Matrix4x4.identity, bake, bake.FindPass("Print"), MeshTopology.Triangles, 3);
            Graphics.ExecuteCommandBuffer(commands);
            AsyncGPUReadback.Request(target, 0, TextureFormat.RGBA32, request =>
            {
                RenderTexture.ReleaseTemporary(target);
                atlas.Prints = request.hasError ? new Color32[target.width * target.height] : request.GetData<Color32>().ToArray();
            });
        }

        private static int PrintAt(int slice, int pixel) =>
            (slice / PrintColumns * PrintSize + pixel / PrintSize) * PrintColumns * PrintSize + slice % PrintColumns * PrintSize + pixel % PrintSize;

        private void FindRecipes(Slot slot)
        {
            bakeRecipes.Clear();
            float best = PrintLimit;
            Recipe match = null;
            foreach (Recipe recipe in recipes)
            {
                float sum = 0f;
                for (int i = 0; i < PrintSize * PrintSize; i++)
                {
                    Color32 mine = slot.Atlas.Prints[PrintAt(slot.Slice, i)];
                    sum += Mathf.Abs(mine.r - recipe.Print[i * 3]) + Mathf.Abs(mine.g - recipe.Print[i * 3 + 1]) + Mathf.Abs(mine.b - recipe.Print[i * 3 + 2]);
                }
                sum /= PrintSize * PrintSize * 3;
                if (sum < best)
                {
                    best = sum;
                    match = recipe;
                }
            }
            if (match != null)
                bakeRecipes.AddRange(recipes.Where(recipe => recipe.Kind != "" && recipe.Print.SequenceEqual(match.Print)));
            else
                bakeRecipes.Add(new Recipe { Kind = "Generic", First = new Vector4(1f, 1f, -1f, 0f), Part = new Vector4(0f, 0f, 1f, 1f) });
        }

        private static RenderTexture Target(int size, GraphicsFormat format, bool mips)
        {
            RenderTexture texture = new RenderTexture(new RenderTextureDescriptor(size, size, format, 0) { useMipMap = mips, autoGenerateMips = false })
            {
                wrapMode = TextureWrapMode.Repeat, filterMode = mips ? FilterMode.Trilinear : FilterMode.Point, hideFlags = HideFlags.HideAndDontSave
            };
            texture.Create();
            return texture;
        }

        private void ReleaseTextures()
        {
            foreach (Swapped swapped in materials.Values)
                ShowOld(swapped);
            foreach (RenderTexture texture in new[] { color, body, normal, mask, blocks, smallBlocks, readBlocks, readSmallBlocks, detail })
            {
                if (texture == null) continue;
                texture.Release();
                Destroy(texture);
            }
            foreach (Texture2DArray texture in uploads.Values)
                if (texture != null) Destroy(texture);
            uploads.Clear();
            loading = null;
            saveNear = saveFar = null;
            foreach (Store store in new[] { near, far })
            {
                foreach (Texture2DArray texture in store.Textures.Append(store.Next))
                    if (texture != null) Destroy(texture);
                Array.Clear(store.Textures, 0, store.Textures.Length);
                store.Next = null;
                store.Layers = Array.Empty<Slot>();
            }
        }

        // Making all of these at once is a visible freeze, so it is one thing a frame
        private void ResetTextures()
        {
            work.Clear();
            ReleaseTextures();
            size = Sizes[Quality];
            Shader.SetGlobalFloat("_RealSize", size);
            near.Size = size;
            far.Size = size / 2;
            baking = null;
            foreach (Slot slot in slots.Values)
                slot.Near = slot.Far = -1;
            Array.Clear(lookupData, 0, LookupSize);
            lookup.SetData(lookupData);
            work.Enqueue(() => color = Target(size, GraphicsFormat.R16G16B16A16_SFloat, true));
            work.Enqueue(() => body = Target(size, GraphicsFormat.R16G16B16A16_SFloat, true));
            work.Enqueue(() =>
            {
                normal = Target(size, GraphicsFormat.R16G16_SFloat, true);
                mask = Target(size, GraphicsFormat.R16G16_SFloat, true);
                blocks = Target(size / 4, GraphicsFormat.R32G32B32A32_UInt, false);
                smallBlocks = Target(size / 8, GraphicsFormat.R32G32_UInt, false);
                readBlocks = Target(size / 4, GraphicsFormat.R32G32B32A32_SFloat, false);
                readSmallBlocks = Target(size / 8, GraphicsFormat.R32G32_SFloat, false);
            });
            work.Enqueue(() =>
            {
                detail = new RenderTexture(new RenderTextureDescriptor(1024, 1024, GraphicsFormat.R8G8B8A8_UNorm, 0) { dimension = TextureDimension.Tex2DArray, volumeDepth = DetailLayers, useMipMap = true, autoGenerateMips = false })
                {
                    wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.HideAndDontSave
                };
                detail.Create();
                detailDone = 0;
                Shader.SetGlobalTexture("_RealDetail", detail);
            });
            Resize(far, 64);
            Resize(near, 16);
            work.Enqueue(() =>
            {
                ready = true;
                if (size != Sizes[Quality]) ResetTextures();
            });
        }

        // Low has no depth, so it doesn't need the heights
        private int Kinds => size == Sizes[0] ? 3 : 4;
        private RenderTexture Blocks(int kind) => kind == 3 ? smallBlocks : blocks;

        private void Resize(Store store, int count)
        {
            foreach (Slot gone in store.Layers.Skip(count).Where(slot => slot != null).Distinct().ToArray())
                Free(store, gone);
            ShowNew();
            int keep = Mathf.Min(count, store.Layers.Length), perFrame = 16384 / store.Size;
            for (int i = 0; i < Kinds; i++)
            {
                int kind = i, width = kind >= 2 ? store.Size / 2 : store.Size;
                work.Enqueue(() =>
                {
                    store.Next = new Texture2DArray(width, width, count, TextureFormats[kind], TextureCreationFlags.MipChain | TextureCreationFlags.DontInitializePixels | TextureCreationFlags.DontUploadUponCreate, Mathf.RoundToInt(Mathf.Log(width, 2f)) - 1)
                    {
                        wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 6, hideFlags = HideFlags.HideAndDontSave
                    };
                    // The graphics card only makes room for it when it is first used
                    Graphics.CopyTexture(Blocks(kind), 0, 0, 0, 0, 1, 1, store.Next, 0, 0, 0, 0);
                });
                for (int from = 0; from < keep; from += perFrame)
                {
                    int start = from;
                    work.Enqueue(() => CopyLayers(store.Textures[kind], store.Next, Blocks(kind), start, Mathf.Min(start + perFrame, keep)));
                }
                work.Enqueue(() =>
                {
                    Texture2DArray old = store.Textures[kind];
                    store.Textures[kind] = store.Next;
                    store.Next = null;
                    Shader.SetGlobalTexture(TextureNames[kind] + store.Suffix, store.Textures[kind]);
                    if (kind == 0) ShowNew();
                    if (kind == Kinds - 1) Array.Resize(ref store.Layers, count);
                    if (old != null) Destroy(old);
                });
            }
        }

        // Straight from one to the other Unity would also copy them in normal memory, which is slow
        private void CopyLayers(Texture2DArray from, Texture2DArray to, RenderTexture between, int start, int end, int shift = 0)
        {
            using CommandBuffer commands = new CommandBuffer();
            for (int layer = start; layer < end; layer++)
                for (int mip = 0; mip < to.mipmapCount; mip++)
                {
                    int pixels = to.width >> mip;
                    commands.CopyTexture(from, layer, mip, 0, 0, pixels, pixels, between, 0, 0, 0, 0);
                    commands.CopyTexture(between, 0, 0, 0, 0, pixels / 4, pixels / 4, to, layer + shift, mip, 0, 0);
                }
            Graphics.ExecuteCommandBuffer(commands);
        }

        // Everything gets half size layers, what is left of the memory goes to full size ones
        private bool Plan()
        {
            if (!scanned) return true;
            // An eighth of the graphics memory at most, counted in half size layers
            int limit = 4 * Mathf.Min(MaxLayers[Quality], Mathf.Max(24, (int)(SystemInfo.graphicsMemorySize / 8f / (size / 1024f * (size / 1024f) * 3.2f))));
            int all = 0, close = 0;
            foreach (Slot slot in slots.Values)
            {
                if (slot.Pixels <= 0f || slot.Atlas.Texture == null) continue;
                all += Squares(slot) * Squares(slot);
                if (Close(slot)) close += Squares(slot) * Squares(slot);
            }
            int farCount = Mathf.Max(far.Layers.Length, Mathf.Min(all + 24, limit * 5 / 8));
            int nearCount = Mathf.Min(Mathf.Max(near.Layers.Length, (close * 5 / 4 + 15) / 16 * 16), (limit - farCount) / 4);
            if (nearCount < near.Layers.Length) Resize(near, nearCount);
            if (farCount > far.Layers.Length) Resize(far, farCount);
            if (nearCount > near.Layers.Length) Resize(near, nearCount);
            return work.Count > 0;
        }

        // A row of free layers, one for each square the texture is cut into
        private int FreeLayers(Store store, Slot slot)
        {
            int needed = slot.Split * slot.Split, best = -1;
            float lowest = slot.Pixels < 1f ? 0f : slot.Pixels * 0.6f;
            for (int start = 0; start + needed <= store.Layers.Length; start++)
            {
                float most = -1f;
                for (int i = start; i < start + needed; i++)
                    if (store.Layers[i] != null) most = Mathf.Max(most, store.Layers[i].Pixels);
                if (most < 0f) return start;
                if (most > lowest || best >= 0 && most == lowest) continue;
                lowest = most;
                best = start;
            }
            return Plan() ? -1 : best;
        }

        // Well before the half size one gets blurry, so nobody sees it change
        private bool Close(Slot slot) => slot.Pixels > far.Size * 0.5f;

        private bool TakeLayers(Slot slot)
        {
            if (slot == null) return false;
            slot.Split = Squares(slot);
            bakeFar = slot.Far < 0 ? FreeLayers(far, slot) : -1;
            bakeNear = slot.Near < 0 && Close(slot) ? FreeLayers(near, slot) : -1;
            return bakeFar >= 0 || bakeNear >= 0;
        }

        private int Squares(Slot slot) => Mathf.Clamp(slot.Atlas.Texture.width / size, 1, 4);

        private void Free(Store store, Slot slot)
        {
            for (int i = 0; i < store.Layers.Length; i++)
                if (store.Layers[i] == slot) store.Layers[i] = null;
            if (store == near) slot.Near = -1;
            else slot.Far = -1;
            SetLookup(slot);
        }

        private void Bake()
        {
            if (detailDone < DetailLayers * 4)
            {
                BakeDetail();
                return;
            }
            if (!folder.IsCompleted) return;
            if (baking == null)
            {
                Slot missing = null, blurry = null;
                foreach (Slot slot in slots.Values)
                {
                    if (slot.Pixels <= 0f || slot.Far >= 0 && (slot.Near >= 0 || !Close(slot)) || slot.Atlas.Texture == null) continue;
                    if (slot.Atlas.Prints == null)
                    {
                        if (slot.Atlas.PrintsAsked) continue;
                        ReadPrints(slot.Atlas);
                        return;
                    }
                    if (slot.Far < 0 && (missing == null || slot.Pixels > missing.Pixels)) missing = slot;
                    if (slot.Far >= 0 && (blurry == null || slot.Pixels > blurry.Pixels)) blurry = slot;
                }
                // Having no texture at all is worse than a blurry one
                Slot next = blurry == null || missing != null && missing.Pixels * 4f > blurry.Pixels ? missing : blurry;
                if (!TakeLayers(next) && !TakeLayers(next = next == missing ? blurry : missing) || work.Count > 0) return;
                FindRecipes(next);
                next.Detail ??= FindDetail(next);
                baking = next;
                StartLoading();
                step = square = 0;
                foreach ((Store store, int start) in new[] { (near, bakeNear), (far, bakeFar) })
                {
                    if (start < 0) continue;
                    int needed = next.Split * next.Split;
                    foreach (Slot old in store.Layers.Skip(start).Take(needed).Where(old => old != null).Distinct().ToArray())
                        Free(store, old);
                    for (int i = 0; i < needed; i++)
                        store.Layers[start + i] = next;
                }
                ShowNew();
            }

            if (baking.Atlas.Texture == null)
            {
                Free(near, baking);
                Free(far, baking);
                baking = null;
                loading = null;
                return;
            }

            if (loading != null)
            {
                if (!loading.IsCompleted || !Load()) return;
                Finish();
                return;
            }

            // Small tiles, so a frame never waits long for it
            int across = size / 256, tiles = across * across;
            using CommandBuffer commands = new CommandBuffer();
            int per = Quality == 0 ? 2 : Quality == 1 ? 1 : 2;
            if (step < tiles * bakeRecipes.Count)
            {
                Recipe recipe = bakeRecipes[step / tiles];
                Vector4 cover = Cover(baking.Split, square);
                bool whole = recipe.Part == new Vector4(0f, 0f, 1f, 1f);
                Vector2 share = new Vector2(recipe.Part.z - recipe.Part.x, recipe.Part.w - recipe.Part.y);
                Texture2DArray source = baking.Atlas.Texture;
                bake.SetTexture("_Src", source);
                bake.SetVector("_SrcSize", new Vector4(source.width * share.x, source.height * share.y, source.mipmapCount, baking.Slice));
                bake.SetVector("_SrcRect", whole ? Vector4.zero : recipe.Part);
                bake.SetVector("_Cover", cover);
                bake.SetFloat("_OutSize", size / (cover.z - cover.x) * Mathf.Min(share.x, share.y));
                bake.SetVector("_P0", recipe.First);
                bake.SetVector("_P1", recipe.Second);
                commands.SetRenderTarget(new RenderTargetIdentifier[] { color, body }, color);
                for (int drawn = 0; drawn < per && step < tiles * bakeRecipes.Count; step++)
                {
                    if (bakeRecipes[step / tiles] != recipe) break;
                    int tile = step % tiles;
                    Vector2 from = new Vector2(cover.x, cover.y), span = new Vector2(cover.z - cover.x, cover.w - cover.y) / across;
                    Vector2 low = from + Vector2.Scale(span, new Vector2(tile % across, tile / across)), high = low + span;
                    if (!whole)
                    {
                        low = Vector2.Max(low, new Vector2(recipe.Part.x, recipe.Part.y));
                        high = Vector2.Min(high, new Vector2(recipe.Part.z, recipe.Part.w));
                    }
                    if (low.x >= high.x || low.y >= high.y) continue;
                    drawn++;
                    MaterialPropertyBlock block = new MaterialPropertyBlock();
                    block.SetVector("_Rect", new Vector4(low.x, low.y, high.x, high.y));
                    commands.DrawProcedural(Matrix4x4.identity, bake, bake.FindPass(recipe.Kind), MeshTopology.Triangles, 6, 1, block);
                }
                Graphics.ExecuteCommandBuffer(commands);
                return;
            }

            int part = step++ - tiles * bakeRecipes.Count;
            if (part == 3 && bakeNear < 0)
            {
                part += Kinds;
                step += Kinds;
            }
            switch (part)
            {
                case 0:
                    color.GenerateMips();
                    body.GenerateMips();
                    return;
                case 1:
                    bake.SetTexture("_Body", body);
                    bake.SetVector("_Rect", new Vector4(0f, 0f, 1f, 1f));
                    bake.SetVector("_Cover", Vector4.zero);
                    bake.SetVector("_SrcRect", Vector4.zero);
                    bake.SetFloat("_OutSize", size);
                    bake.SetFloat("_HeightScale", 1f / (Cover(baking.Split, 0).z - Cover(baking.Split, 0).x));
                    commands.SetRenderTarget(new RenderTargetIdentifier[] { normal, mask }, normal);
                    commands.DrawProcedural(Matrix4x4.identity, bake, bake.FindPass("Finish"), MeshTopology.Triangles, 6);
                    Graphics.ExecuteCommandBuffer(commands);
                    return;
                case 2:
                    normal.GenerateMips();
                    mask.GenerateMips();
                    return;
                default:
                    int kind = part - 3;
                    bool close = kind < Kinds;
                    if (!close) kind -= Kinds;
                    Compress(commands, close ? near : far, close ? bakeNear : bakeFar, kind, close ? saveNear : saveFar);
                    if (kind < Kinds - 1 || close && bakeFar >= 0) return;
                    break;
            }

            step = 0;
            if (++square < baking.Split * baking.Split) return;
            Finish();
        }

        private void Finish()
        {
            if (bakeNear >= 0) baking.Near = bakeNear;
            if (bakeFar >= 0) baking.Far = bakeFar;
            SetLookup(baking);
            ShowNew();
            baking = null;
        }

        // Runs on another thread. Other versions of the shaders make other textures, so those go away
        private static string FindSaved()
        {
            try
            {
                string all = Path.Combine(Path.GetFullPath(PluginInfo.BaseDirectory), "RealisticTextures"), mine = Path.Combine(all, HashFile(AssetBundleLoader.PathFor(BundleName)));
                Directory.CreateDirectory(mine);
                foreach (string old in Directory.GetDirectories(all).Where(old => old != mine && Path.GetFileName(old).Length == 32))
                    Directory.Delete(old, true);
                long size = 0;
                foreach (FileInfo file in new DirectoryInfo(mine).GetFiles().OrderByDescending(file => file.LastWriteTimeUtc))
                {
                    size += file.Length;
                    if (size > MostSaved || file.Extension != ".bin") file.Delete();
                    else saved[file.Name] = true;
                }
                return mine;
            }
            catch (Exception exception)
            {
                Logs.LogError($"Realistic Textures can't save to the disk: {exception.Message}");
                return null;
            }
        }

        private static int Mips(int width) => Mathf.RoundToInt(Mathf.Log(width, 2f)) - 1;
        private static int Width(Store store, int kind) => kind >= 2 ? store.Size / 2 : store.Size;

        private static int KindBytes(Store store, int kind)
        {
            int bytes = 0;
            for (int mip = 0; mip < Mips(Width(store, kind)); mip++)
                bytes += (Width(store, kind) >> mip) / 4 * ((Width(store, kind) >> mip) / 4) * (kind == 3 ? 8 : 16);
            return bytes;
        }

        private int FileBytes(Store store) => Enumerable.Range(0, Kinds).Sum(kind => KindBytes(store, kind)) * baking.Split * baking.Split;

        // The name says everything the finished texture depends on
        private string NameSaved()
        {
            using MemoryStream data = new MemoryStream();
            using BinaryWriter writer = new BinaryWriter(data);
            writer.Write(baking.Atlas.Texture.name);
            writer.Write(baking.Atlas.Texture.width);
            writer.Write(baking.Atlas.Texture.height);
            writer.Write((int)baking.Atlas.Texture.graphicsFormat);
            writer.Write(baking.Slice);
            for (int i = 0; i < PrintSize * PrintSize; i++)
            {
                Color32 mine = baking.Atlas.Prints[PrintAt(baking.Slice, i)];
                writer.Write(mine.r);
                writer.Write(mine.g);
                writer.Write(mine.b);
            }
            writer.Flush();
            using System.Security.Cryptography.MD5 md5 = System.Security.Cryptography.MD5.Create();
            return $"{BitConverter.ToString(md5.ComputeHash(data.ToArray())).Replace("-", "")}_{size}";
        }

        private void StartLoading()
        {
            saveNear = saveFar = null;
            string place = folder.Result;
            if (place == null) return;
            bakeName = NameSaved();
            string nearFile = bakeName + "_near.bin", farFile = bakeName + "_far.bin";
            bool hasNear = saved.ContainsKey(nearFile), hasFar = saved.ContainsKey(farFile);
            // The half size one is quick to show, the full size one gets its turn after
            if (bakeFar >= 0 && hasFar && !hasNear) bakeNear = -1;
            bool wantNear = bakeNear >= 0, wantFar = bakeFar >= 0;
            if ((!wantNear || hasNear) && (!wantFar || hasFar))
            {
                loading = Task.Run(() =>
                {
                    byte[] Take(string file)
                    {
                        string path = Path.Combine(place, file);
                        File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
                        return File.ReadAllBytes(path);
                    }
                    return new[] { wantNear ? Take(nearFile) : null, wantFar ? Take(farFile) : null };
                });
                return;
            }
            Saving Start(Store store, string file) => new Saving { File = Path.Combine(place, file), Bytes = new byte[FileBytes(store)], Left = Enumerable.Range(0, Kinds).Sum(kind => Mips(Width(store, kind))) * baking.Split * baking.Split };
            if (wantNear && !hasNear) saveNear = Start(near, nearFile);
            if (wantFar && !hasFar) saveFar = Start(far, farFile);
        }

        // Puts a saved texture on the graphics card, a part each frame. True once all of it is there
        private bool Load()
        {
            byte[][] files = loading.Status == TaskStatus.RanToCompletion ? loading.Result : null;
            if (files == null || files[0] != null && files[0].Length != FileBytes(near) || files[1] != null && files[1].Length != FileBytes(far))
            {
                // Broken or gone, so make it again
                loading = null;
                saved.TryRemove(bakeName + "_near.bin", out _);
                saved.TryRemove(bakeName + "_far.bin", out _);
                StartLoading();
                return false;
            }

            int squares = baking.Split * baking.Split, sent = 0, at = 0;
            for (int i = 0; i < 2; i++)
            {
                if (files[i] == null) continue;
                Store store = i == 0 ? near : far;
                int offset = 0;
                for (int part = 0; part < squares * Kinds; part++, at++)
                {
                    int kind = part % Kinds, bytes = KindBytes(store, kind);
                    if (at >= step)
                    {
                        if (sent > 0 && sent + bytes > UploadPerFrame) return false;
                        Upload(store, kind, files[i], offset, (i == 0 ? bakeNear : bakeFar) + part / Kinds);
                        sent += bytes;
                        step++;
                    }
                    offset += bytes;
                }
            }
            loading = null;
            return true;
        }

        private void Upload(Store store, int kind, byte[] data, int offset, int layer)
        {
            int width = Width(store, kind);
            if (!uploads.TryGetValue((store.Size, kind), out Texture2DArray upload))
                uploads[(store.Size, kind)] = upload = new Texture2DArray(width, width, 1, TextureFormats[kind], TextureCreationFlags.MipChain | TextureCreationFlags.DontInitializePixels, Mips(width)) { hideFlags = HideFlags.HideAndDontSave };
            for (int mip = 0; mip < Mips(width); mip++)
            {
                upload.SetPixelData(data, mip, 0, offset);
                offset += (width >> mip) / 4 * ((width >> mip) / 4) * (kind == 3 ? 8 : 16);
            }
            upload.Apply(false, false);
            CopyLayers(upload, store.Textures[kind], Blocks(kind), 0, 1, layer);
        }

        private static void Save(Saving saving, AsyncGPUReadbackRequest request, int offset)
        {
            if (request.hasError)
            {
                if (!saving.Failed) Logs.LogError("Realistic Textures could not read a texture back to save it.");
                saving.Failed = true;
            }
            else
            {
                NativeArray<byte> data = request.GetData<byte>();
                NativeArray<byte>.Copy(data, 0, saving.Bytes, offset, data.Length);
            }
            if (--saving.Left > 0 || saving.Failed) return;
            Task.Run(() =>
            {
                try
                {
                    // Under another name first, so a crash never leaves half a texture
                    File.WriteAllBytes(saving.File + ".tmp", saving.Bytes);
                    if (File.Exists(saving.File)) File.Delete(saving.File);
                    File.Move(saving.File + ".tmp", saving.File);
                    saved[Path.GetFileName(saving.File)] = true;
                }
                catch (Exception exception)
                {
                    Logs.LogError($"Realistic Textures could not save a texture: {exception.Message}");
                }
            });
        }

        // The small tiling details RealisticMap.hlsl adds close up, one material a frame
        private void BakeDetail()
        {
            using CommandBuffer commands = new CommandBuffer();
            // A quarter at a time, a whole one takes too long for one frame
            int layer = detailDone / 4, half = detail.width / 2;
            bake.SetFloat("_DetailLayer", layer);
            bake.SetFloat("_OutSize", detail.width);
            commands.SetRenderTarget(detail, 0, CubemapFace.Unknown, layer);
            commands.EnableScissorRect(new Rect(detailDone % 2 * half, detailDone / 2 % 2 * half, half, half));
            commands.DrawProcedural(Matrix4x4.identity, bake, bake.FindPass("Detail"), MeshTopology.Triangles, 3);
            commands.DisableScissorRect();
            Graphics.ExecuteCommandBuffer(commands);
            if (++detailDone == DetailLayers * 4) detail.GenerateMips();
        }

        private void ShowSpecial(Slot slot, Material material)
        {
            if (material == null || material.shader != mapShader || (slot.OnlyWindows && !material.IsKeywordEnabled("REAL_FEATURES"))) return;
            material.EnableKeyword("REAL_SPECIAL");
        }

        // Parts of an atlas have their own detail each, those go in a list after the lookup. The bits are explained in RealisticMap.hlsl
        private uint FindDetail(Slot slot)
        {
            byte[] print = bakeRecipes[0].Print;
            if (print == null) return 0;
            // The ones without a kind only say which detail a part gets
            Recipe[] parts = bakeRecipes.Concat(recipes.Where(recipe => recipe.Kind == "" && recipe.Print.SequenceEqual(print))).ToArray();
            // Signs and City's buildings need the big version of the shader
            if (parts.Any(recipe => (recipe.Detail & 15) >= 14))
            {
                slot.Special = true;
                slot.OnlyWindows = print.All(channel => channel > 250);
                foreach (Material material in slot.Shows)
                    ShowSpecial(slot, material);
            }
            slot.Soft = parts.Any(recipe => (recipe.Detail & 32) != 0);
            if (parts.Length == 1) return (parts[0].Detail & 31) << 13;
            if (parts.All(recipe => (recipe.Detail & 15) == 0) || partsUsed + parts.Length + 1 > PartsSize) return 0;
            int start = LookupSize + partsUsed;
            uint Bits(float value, int shift) => (uint)Mathf.RoundToInt(Mathf.Clamp01(value) * 127f) << shift;
            foreach (Recipe recipe in parts.OrderBy(recipe => recipe.Part == new Vector4(0f, 0f, 1f, 1f)))
                lookupData[LookupSize + partsUsed++] = recipe.Detail & 15 | Bits(recipe.Part.x, 4) | Bits(recipe.Part.y, 11) | Bits(recipe.Part.z, 18) | Bits(recipe.Part.w, 25);
            partsUsed++;
            lookup.SetData(lookupData, start, start, LookupSize + partsUsed - start);
            return (uint)start << 17;
        }

        private static Vector4 Cover(int split, int square)
        {
            if (split == 1) return new Vector4(0f, 0f, 1f, 1f);
            Vector2 low = new Vector2(square % split, square / split) - Vector2.one * SplitBorder;
            return new Vector4(low.x, low.y, low.x + 1f + 2f * SplitBorder, low.y + 1f + 2f * SplitBorder) / split;
        }

        private void Compress(CommandBuffer commands, Store store, int layer, int kind, Saving saving)
        {
            RenderTexture source = kind == 0 ? color : kind == 1 ? normal : kind == 2 ? mask : body, encoded = Blocks(kind);
            Texture2DArray target = store.Textures[kind];
            int skip = Mathf.RoundToInt(Mathf.Log(source.width / (float)target.width, 2f)), pass = bake.FindPass(kind == 0 ? "EncodeColor" : kind == 3 ? "EncodeHeight" : "EncodePair");
            for (int mip = 0; mip < target.mipmapCount; mip++)
            {
                int pixels = target.width >> mip, wide = pixels / 4;
                MaterialPropertyBlock block = new MaterialPropertyBlock();
                block.SetTexture("_EncodeSource", source);
                block.SetVector("_EncodeSize", new Vector4(pixels, pixels, mip + skip, 0f));
                block.SetVector("_EncodeCover", Cover(baking.Split, square));
                commands.SetRenderTarget(encoded);
                commands.SetViewport(new Rect(0f, 0f, wide, wide));
                commands.DrawProcedural(Matrix4x4.identity, bake, pass, MeshTopology.Triangles, 3, 1, block);
                commands.CopyTexture(encoded, 0, 0, 0, 0, wide, wide, target, layer + square, mip, 0, 0);
                if (saving == null) continue;
                int offset = saving.Used;
                saving.Used += wide * wide * (kind == 3 ? 8 : 16);
                // Unity can only read back float formats, and a copy keeps the bits
                RenderTexture readable = kind == 3 ? readSmallBlocks : readBlocks;
                commands.CopyTexture(encoded, 0, 0, 0, 0, wide, wide, readable, 0, 0, 0, 0);
                commands.RequestAsyncReadback(readable, 0, 0, wide, 0, wide, 0, 1, request => Save(saving, request, offset));
            }
            Graphics.ExecuteCommandBuffer(commands);
        }

        private void SetLookup(Slot slot)
        {
            int at = slot.Atlas.Start + slot.Slice;
            int layer = slot.Near >= 0 ? slot.Near + 1 : slot.Far >= 0 ? slot.Far + FarStart : 0;
            lookupData[at] = layer == 0 ? 0 : (uint)layer | (uint)(slot.Split - 1) << 10 | (slot.Soft ? 1u << 12 : 0u) | slot.Detail.GetValueOrDefault();
            lookup.SetData(lookupData, at, at, 1);
        }

        // One side of a small cube at a time, and only again once the player has moved on
        private void RenderProbe()
        {
            Camera view = Camera.main;
            if (!LiveReflections || Shine <= 0f || view == null || Time.unscaledTime < nextProbe) return;
            if (probe == null)
            {
                GameObject holder = new GameObject("RealisticTextures_Probe");
                holder.transform.SetParent(transform, false);
                probe = holder.AddComponent<Camera>();
                probe.enabled = false;
                UniversalAdditionalCameraData data = probe.GetUniversalAdditionalCameraData();
                data.renderShadows = false;
                data.renderPostProcessing = false;
                data.allowXRRendering = false;
                probe.stereoTargetEye = StereoTargetEyeMask.None;
                probe.allowMSAA = false;
                probe.allowHDR = false;
                probe.nearClipPlane = 0.8f;
                probeCube = new RenderTexture(128, 128, 24, RenderTextureFormat.RGB111110Float)
                {
                    dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = false,
                    filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave
                };
                Shader.SetGlobalTexture("_RealCube", probeCube);
                nextProbe = Time.unscaledTime + 0.3f;
                return;
            }

            if (probeSide == 0)
            {
                if (probeReady && (view.transform.position - probe.transform.position).sqrMagnitude < 25f && Time.unscaledTime - probeTime < 30f) return;
                probe.transform.position = view.transform.position;
                probeTime = Time.unscaledTime;
            }
            nextProbe = Time.unscaledTime + 0.3f;
            probe.farClipPlane = view.farClipPlane;
            probe.cullingMask = view.cullingMask;
            probe.clearFlags = view.clearFlags == CameraClearFlags.Nothing ? CameraClearFlags.Skybox : view.clearFlags;
            probe.backgroundColor = view.backgroundColor;
            probe.RenderToCubemap(probeCube, 1 << probeSide);
            probeSide = (probeSide + 1) % 6;
            if (probeSide != 0) return;
            probeCube.GenerateMips();
            probeReady = true;
            ApplySettings();
        }
    }
}
