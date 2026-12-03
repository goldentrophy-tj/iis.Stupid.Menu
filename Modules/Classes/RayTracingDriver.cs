/*
 * ii's Stupid Menu  Modules/Classes/RayTracingDriver.cs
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

#pragma warning disable CS0162

using iiMenu.Core;
using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes
{
    // A smooth, sharp, better quality look over the whole map, only on the local screen. Rays shot through the screen every frame
    // give patches of surface soft ambient occlusion, colour bounce and sun shadows, players get ray traced contact shadows, and
    // looking at the sun adds a glare. On PC there is also depth of field, motion blur and a vignette. Texture filtering and quality
    // settings are raised and restored on destroy. No materials, lights or fog in the world are changed.
    [DefaultExecutionOrder(32000)]
    public class RayTracingDriver : MonoBehaviour
    {
        private const bool AmbientOcclusion = true;
        private const bool ColorBounce = true;
        private const bool SunShadows = true;
        private const bool SunGlare = true;
        private const int MaxSurfels = 2000;
        private const int ScreenRays = 220;
        private const int AoRays = 3;
        private const float PatchSpacing = 0.4f;
        private const float PatchRadius = 0.37f;
        private const float ViewRange = 24f;
        private const float AoRange = 1.4f;
        private const float AoStrength = 0.3f;
        private const float BounceStrength = 0.07f;
        private const float ShadowStrength = 0.22f;
        private const float SunLift = 0.035f;
        private const bool ContactShadows = true;
        private const int MaxRigs = 24;
        private const float ContactRange = 30f;
        private const float BodyShadowStrength = 0.42f;
        private const float BodyShadowHeight = 2.6f;
        private const float HandShadowStrength = 0.38f;
        private const float HandShadowRange = 0.45f;
        private const bool Vignette = true;
        private const float VignetteStrength = 0.32f;
        private const float SunSoftness = 0.05f;
        private const float SunRayLength = 80f;
        private const float GlareStrength = 0.7f;
        private const float HaloAngle = 7f;
        private const float StreakLength = 16f;
        private const float StreakThickness = 0.7f;
        private const float AoSmooth = 0.3f;
        private const float VisSmooth = 0.35f;
        private const float BounceSmooth = 0.5f;
        private const float FadeInTime = 0.35f;
        private const float FadeOutTime = 0.6f;
        private const float CastAge = 2f;
        private const float MaxAge = 8f;
        private const float MinRecycleAge = 0.7f;
        private const int MinSamples = 4;
        private const float MinHit = 0.03f;
        private const bool SharpTextures = true;
        private const int AnisoLevel = 16;
        private const float MipBias = -0.5f;
        private const bool BetterQuality = true;
        private const int MsaaSamples = 4;
        private const bool DepthOfField = true;
        private const float DofMaxBlur = 0.85f;
        private const float DofStart = 0.04f;
        private const float DofFull = 0.3f;
        private const float DofRange = 120f;
        private const float DofFocusSmooth = 0.2f;
        private const int DofCols = 32;
        private const int DofRows = 18;
        private const bool MotionBlur = true;
        private const float MotionBlurTime = 0.012f;
        private const int TexPerFrame = 40;
        private const float TexScanInterval = 20f;

        private const int GlareProbes = 9;
        private const float GlareDistance = 150f;
        private const int HaloSegs = 24;
        private const int StreakCols = 9;
        private static readonly float[] HaloRing = { 0f, 0.12f, 0.35f, 0.7f, 1f };
        private static readonly float[] HaloAlpha = { 0.6f, 0.42f, 0.18f, 0.05f, 0f };
        private static readonly Color AoColor = new Color(0.015f, 0.015f, 0.03f);
        private static readonly Color ShadowColor = new Color(0.03f, 0.04f, 0.09f);
        private static readonly Color SunColor = new Color(1f, 0.92f, 0.78f);
        private static readonly Color HaloColor = new Color(1f, 0.9f, 0.72f);
        private static readonly Color StreakColor = new Color(0.72f, 0.85f, 1f);

        private sealed class Surfel
        {
            public bool Used;
            public int Gen;
            public long Key;
            public Vector3 Pos, Nrm;
            public float Ao, Vis, BR, BG, BB, BW, Fade, LastSeen;
            public int Samples;
        }

        private readonly Surfel[] surfels = new Surfel[MaxSurfels];
        private readonly Dictionary<long, int> cells = new Dictionary<long, int>();
        private readonly int[] freeStack = new int[MaxSurfels];
        private int freeCount;
        private readonly Dictionary<Collider, Color> albedo = new Dictionary<Collider, Color>();

        private Mesh mesh;
        private Material mat;
        private Texture2D blob;
        private MeshRenderer meshRenderer;
        private Vector3[] pv;
        private Vector2[] puv;
        private Color32[] pc;

        private Mesh glareMesh;
        private Material glareMat;
        private MeshRenderer glareRenderer;
        private Vector3[] gv;
        private Color32[] gc;
        private bool glareOk;
        private float glareVis, glareTarget;

        private NativeArray<RaycastCommand> cmds;
        private NativeArray<RaycastHit> results;
        private RaycastHit[] hitArr;
        private Vector3[] rayO, rayD;
        private float[] rayLen;
        private int[] castIdx, castGen;
        private bool batchFailed;
        private int errorCount;
        private bool disposed;
        private bool setupFailed;

        private Vector3 headPos;
        private Quaternion headRot = Quaternion.identity;
        private float tanL = -1f, tanR = 1f, tanB = -1f, tanT = 1f;

        private RayTracingFilter filter;
        private Material drawMat;
        private RenderTexture hist;
        private bool histReset = true;
        private float motionAlpha = 0.4f;
        private Vector3 lastCamPos;
        private Quaternion lastCamRot = Quaternion.identity;
        private readonly float[] dofDist = new float[DofCols * DofRows];
        private readonly float[] dofAlpha = new float[DofCols * DofRows];
        private bool dofReady;
        private float focus = 6f;
        private readonly float[] focusTmp = new float[9];
        private bool finishFailed;

        private const int ContactPerRig = 3;
        private const int HandDirs = 6;
        private const int RaysPerRig = 1 + HandDirs * 2;

        private sealed class RigParts
        {
            public VRRig Rig;
            public SkinnedMeshRenderer Skin;
            public Transform Left, Right;
        }

        private readonly List<RigParts> rigParts = new List<RigParts>();
        private float nextRigScan;
        private int contactRigs;
        private readonly RigParts[] contactUsed = new RigParts[MaxRigs];
        private Mesh contactMesh;
        private MeshRenderer contactRenderer;
        private Vector3[] cv;
        private Color32[] cc;
        private static readonly Vector3[] HandDir = { Vector3.down, Vector3.up, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
        private static readonly Color ContactColor = new Color(0.01f, 0.01f, 0.025f);

        private bool qualityApplied;
        private int oldMip = -1;
        private AnisotropicFiltering oldAniso;
        private float oldLod;
        private int oldAA;
        private ShadowQuality oldShadows;
        private ShadowResolution oldShadowRes;
        private int oldCascades;
        private float oldShadowDistance;
        private int oldPixelLights;
        private bool oldReflProbes;
        private SkinWeights oldSkinWeights;

        private sealed class TexState
        {
            public FilterMode Filter;
            public int Aniso;
            public float Bias;
        }

        private readonly Dictionary<Texture2D, TexState> texs = new Dictionary<Texture2D, TexState>();
        private readonly HashSet<int> texSeen = new HashSet<int>();
        private readonly Queue<Renderer> texQueue = new Queue<Renderer>();
        private float nextTexScan;

        private Light sun;
        private bool hasSun;
        private Vector3 toSun = Vector3.up;
        private float sunPower;
        private float nextSunScan;

        private void Awake()
        {
            try { BuildPatches(); }
            catch (Exception exc)
            {
                setupFailed = true;
                Logs.LogError($"RayTracing setup failed: {exc.Message}");
            }

            if (SunGlare)
            {
                try { BuildGlare(); }
                catch (Exception exc)
                {
                    glareOk = false;
                    Logs.LogWarning($"RayTracing glare not available: {exc.Message}");
                }
            }

            try { BuildPost(); }
            catch (Exception exc) { Logs.LogWarning($"RayTracing blur not available: {exc.Message}"); }

            try { ApplyQuality(); }
            catch (Exception exc) { Logs.LogWarning($"RayTracing quality settings failed: {exc.Message}"); }

            SceneManager.sceneLoaded += OnSceneLoaded;
            Application.onBeforeRender += OnBeforeRenderGlare;
        }

        private static PropertyInfo MipLimitProperty()
        {
            Type quality = typeof(QualitySettings);
            return quality.GetProperty("globalTextureMipmapLimit", BindingFlags.Public | BindingFlags.Static) ?? quality.GetProperty("masterTextureLimit", BindingFlags.Public | BindingFlags.Static);
        }

        private void ApplyQuality()
        {
            qualityApplied = true;

            if (SharpTextures)
            {
                try
                {
                    PropertyInfo property = MipLimitProperty();
                    if (property != null)
                    {
                        oldMip = (int)property.GetValue(null, null);
                        property.SetValue(null, 0, null);
                    }
                }
                catch { }

                oldAniso = QualitySettings.anisotropicFiltering;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;

                try { Texture.SetGlobalAnisotropicFilteringLimits(AnisoLevel, AnisoLevel); } catch { }
            }

            if (!BetterQuality) return;

            oldLod = QualitySettings.lodBias;
            QualitySettings.lodBias = Mathf.Max(oldLod, 3f);

            oldShadowDistance = QualitySettings.shadowDistance;
            QualitySettings.shadowDistance = Mathf.Max(oldShadowDistance, 120f);

            oldPixelLights = QualitySettings.pixelLightCount;
            QualitySettings.pixelLightCount = Mathf.Max(oldPixelLights, 8);

            oldReflProbes = QualitySettings.realtimeReflectionProbes;
            QualitySettings.realtimeReflectionProbes = true;

            oldSkinWeights = QualitySettings.skinWeights;
            if ((int)oldSkinWeights < (int)SkinWeights.FourBones && oldSkinWeights != SkinWeights.Unlimited)
                QualitySettings.skinWeights = SkinWeights.FourBones;

            oldAA = QualitySettings.antiAliasing;
            if (oldAA < MsaaSamples)
                QualitySettings.antiAliasing = MsaaSamples;

            oldShadows = QualitySettings.shadows;
            oldShadowRes = QualitySettings.shadowResolution;
            oldCascades = QualitySettings.shadowCascades;

            if (oldShadows != ShadowQuality.Disable)
            {
                QualitySettings.shadows = ShadowQuality.All;
                QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
                QualitySettings.shadowCascades = 4;
            }
        }

        private void RestoreQuality()
        {
            if (!qualityApplied) return;
            qualityApplied = false;

            if (SharpTextures)
            {
                try
                {
                    PropertyInfo property = MipLimitProperty();
                    if (property != null && oldMip >= 0)
                        property.SetValue(null, oldMip, null);
                }
                catch { }

                QualitySettings.anisotropicFiltering = oldAniso;

                try { Texture.SetGlobalAnisotropicFilteringLimits(1, 16); } catch { }
            }

            if (BetterQuality)
            {
                QualitySettings.lodBias = oldLod;
                QualitySettings.shadowDistance = oldShadowDistance;
                QualitySettings.pixelLightCount = oldPixelLights;
                QualitySettings.realtimeReflectionProbes = oldReflProbes;
                QualitySettings.skinWeights = oldSkinWeights;
                QualitySettings.antiAliasing = oldAA;
                QualitySettings.shadows = oldShadows;
                QualitySettings.shadowResolution = oldShadowRes;
                QualitySettings.shadowCascades = oldCascades;
            }

            foreach (KeyValuePair<Texture2D, TexState> pair in texs)
            {
                if (pair.Key == null) continue;

                pair.Key.filterMode = pair.Value.Filter;
                pair.Key.anisoLevel = pair.Value.Aniso;
                pair.Key.mipMapBias = pair.Value.Bias;
            }
            texs.Clear();
        }

        private static bool SkipShader(string shaderName)
        {
            string name = shaderName.ToLowerInvariant();
            return name.Contains("skybox") || name.Contains("particle") || name.Contains("sprite") || name.StartsWith("ui/") || name.StartsWith("gui/") || name.Contains("textmeshpro") || name.Contains("tmp_") ||
                   name.Contains("text shader") || name.StartsWith("hidden/") || name.Contains("/hidden");
        }

        // Smooths the filtering of every map and rig texture a few renderers per frame (the textures themselves are kept)
        private void SharpenStep(float now)
        {
            if (!SharpTextures) return;

            if (now >= nextTexScan)
            {
                nextTexScan = now + TexScanInterval;

                foreach (Renderer renderer in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (renderer == null || !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;

                    if (texSeen.Add(renderer.GetInstanceID()))
                        texQueue.Enqueue(renderer);
                }
            }

            int handled = 0;
            while (texQueue.Count > 0 && handled < TexPerFrame)
            {
                handled++;

                Renderer renderer = texQueue.Dequeue();
                if (renderer == null || renderer.GetComponentInParent<RayTracingDriver>() != null) continue;

                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null || material.shader == null || SkipShader(material.shader.name)) continue;

                    foreach (string property in material.GetTexturePropertyNames())
                    {
                        if (!(material.GetTexture(property) is Texture2D texture) || texture.width < 8 || texture.height < 8 || texs.ContainsKey(texture)) continue;

                        texs[texture] = new TexState
                        {
                            Filter = texture.filterMode,
                            Aniso = texture.anisoLevel,
                            Bias = texture.mipMapBias
                        };

                        texture.filterMode = texture.mipmapCount > 1 ? FilterMode.Trilinear : FilterMode.Bilinear;
                        texture.anisoLevel = AnisoLevel;
                        texture.mipMapBias = texture.mipmapCount > 1 ? MipBias : 0f;
                    }
                }
            }
        }

        private static Shader FindUnlitShader()
        {
            Shader shader = Shader.Find("UI/Default") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Transparent");
            if (shader == null)
                throw new Exception("no unlit transparent shader found");

            return shader;
        }

        private static int[] QuadTriangles(int quads)
        {
            int[] triangles = new int[quads * 6];
            for (int quad = 0; quad < quads; quad++)
            {
                int v = quad * 4;
                int t = quad * 6;

                triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }

            return triangles;
        }

        private static Vector2[] QuadUvs(int quads)
        {
            Vector2[] uv = new Vector2[quads * 4];
            for (int quad = 0; quad < quads; quad++)
            {
                int v = quad * 4;
                uv[v] = new Vector2(0f, 0f);
                uv[v + 1] = new Vector2(1f, 0f);
                uv[v + 2] = new Vector2(0f, 1f);
                uv[v + 3] = new Vector2(1f, 1f);
            }

            return uv;
        }

        private void BuildPatches()
        {
            for (int index = 0; index < MaxSurfels; index++)
            {
                surfels[index] = new Surfel();
                freeStack[index] = MaxSurfels - 1 - index;
            }
            freeCount = MaxSurfels;

            int maxRays = ScreenRays + GlareProbes + DofCols * DofRows + MaxSurfels * (AoRays + 1) + MaxRigs * RaysPerRig;
            cmds = new NativeArray<RaycastCommand>(maxRays, Allocator.Persistent);
            results = new NativeArray<RaycastHit>(maxRays, Allocator.Persistent);
            hitArr = new RaycastHit[maxRays];
            rayO = new Vector3[maxRays];
            rayD = new Vector3[maxRays];
            rayLen = new float[maxRays];
            castIdx = new int[MaxSurfels];
            castGen = new int[MaxSurfels];

            pv = new Vector3[MaxSurfels * 4];
            puv = QuadUvs(MaxSurfels);
            pc = new Color32[MaxSurfels * 4];

            mesh = new Mesh { name = "RayTracing_Patches" };
            mesh.MarkDynamic();
            mesh.vertices = pv;
            mesh.uv = puv;
            mesh.colors32 = pc;
            mesh.triangles = QuadTriangles(MaxSurfels);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 5000f);

            // A soft round blob, fully transparent at the edge of the quad
            const int size = 64;
            blob = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float alpha = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    alpha = alpha * alpha * (3f - 2f * alpha);

                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }
            blob.SetPixels32(pixels);
            blob.Apply(false, true);

            mat = new Material(FindUnlitShader()) { mainTexture = blob };
            if (mat.HasProperty("unity_GUIZTestMode")) mat.SetInt("unity_GUIZTestMode", (int)CompareFunction.LessEqual);
            mat.renderQueue = 3010;

            meshRenderer = MakeRenderer("RayTracing_Patches", mesh, mat);

            if (ContactShadows)
                BuildContacts();
        }

        private void BuildContacts()
        {
            int quads = MaxRigs * ContactPerRig;
            cv = new Vector3[quads * 4];
            cc = new Color32[quads * 4];

            contactMesh = new Mesh { name = "RayTracing_Contacts" };
            contactMesh.MarkDynamic();
            contactMesh.vertices = cv;
            contactMesh.uv = QuadUvs(quads);
            contactMesh.colors32 = cc;
            contactMesh.triangles = QuadTriangles(quads);
            contactMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 5000f);

            contactRenderer = MakeRenderer("RayTracing_Contacts", contactMesh, mat);
        }

        private MeshRenderer MakeRenderer(string name, Mesh meshToDraw, Material material)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = meshToDraw;

            MeshRenderer renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.enabled = false;

            return renderer;
        }

        // A round halo (centre and rings) and a flat streak (a small grid) in one mesh
        private void BuildGlare()
        {
            int haloVerts = 1 + HaloSegs * (HaloRing.Length - 1);
            int streakVerts = StreakCols * 3;
            gv = new Vector3[haloVerts + streakVerts];
            gc = new Color32[haloVerts + streakVerts];

            List<int> triangles = new List<int>();

            for (int segment = 0; segment < HaloSegs; segment++)
            {
                int next = (segment + 1) % HaloSegs;
                triangles.Add(0); triangles.Add(1 + next); triangles.Add(1 + segment);
            }

            for (int ring = 1; ring < HaloRing.Length - 1; ring++)
            {
                int inner = 1 + (ring - 1) * HaloSegs;
                int outer = 1 + ring * HaloSegs;

                for (int segment = 0; segment < HaloSegs; segment++)
                {
                    int next = (segment + 1) % HaloSegs;
                    triangles.Add(inner + segment); triangles.Add(outer + next); triangles.Add(outer + segment);
                    triangles.Add(inner + segment); triangles.Add(inner + next); triangles.Add(outer + next);
                }
            }

            for (int column = 0; column < StreakCols - 1; column++)
            {
                for (int row = 0; row < 2; row++)
                {
                    int a = haloVerts + column * 3 + row;
                    int b = a + 3;
                    triangles.Add(a); triangles.Add(a + 1); triangles.Add(b);
                    triangles.Add(b); triangles.Add(a + 1); triangles.Add(b + 1);
                }
            }

            glareMesh = new Mesh { name = "RayTracing_Glare" };
            glareMesh.MarkDynamic();
            glareMesh.vertices = gv;
            glareMesh.colors32 = gc;
            glareMesh.triangles = triangles.ToArray();
            glareMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 5000f);

            Shader shader = Shader.Find("Hidden/Internal-Colored");
            if (shader == null)
                throw new Exception("Hidden/Internal-Colored not found");

            glareMat = new Material(shader);
            glareMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            glareMat.SetInt("_DstBlend", (int)BlendMode.One);
            glareMat.SetInt("_Cull", (int)CullMode.Off);
            glareMat.SetInt("_ZWrite", 0);
            glareMat.SetInt("_ZTest", (int)CompareFunction.Always);
            if (glareMat.HasProperty("_Color")) glareMat.SetColor("_Color", Color.white);
            glareMat.renderQueue = 3200;

            glareRenderer = MakeRenderer("RayTracing_Glare", glareMesh, glareMat);
            glareOk = true;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (disposed) return;

            for (int index = 0; index < MaxSurfels; index++)
            {
                if (surfels[index] != null && surfels[index].Used)
                    Free(index);
            }

            cells.Clear();
            albedo.Clear();
            sun = null;
            nextSunScan = 0f;
            glareVis = 0f;
            nextTexScan = Time.time + 1f;
        }

        private static int GroundMask()
        {
            try { return References.Player.locomotionEnabledLayers; }
            catch { return ~0; }
        }

        private void LateUpdate()
        {
            if (disposed) return;

            try { SharpenStep(Time.time); }
            catch (Exception exc) { Logs.LogWarning($"RayTracing texture error: {exc.Message}"); }

            if (setupFailed) return;

            try
            {
                Step();
                errorCount = 0;
            }
            catch (Exception exc)
            {
                errorCount++;

                if (meshRenderer != null)
                    meshRenderer.enabled = false;

                if (errorCount <= 3)
                    Logs.LogError($"RayTracing error: {exc.Message}");

                if (errorCount >= 30)
                    setupFailed = true;
            }
        }

        private void Step()
        {
            Camera camera = References.MainCamera;
            if (camera == null)
            {
                if (meshRenderer != null)
                    meshRenderer.enabled = false;

                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float now = Time.time;
            ReadView(camera);
            RefreshSun(now);
            int mask = GroundMask();

            // Blur is PC only, through a small component on the camera that draws the final picture
            bool post = (DepthOfField || MotionBlur || Vignette) && drawMat != null && !camera.stereoEnabled;
            EnsureFilter(camera, post);

            bool dofActive = post && DepthOfField;
            if ((headPos - lastCamPos).sqrMagnitude > 9f || Quaternion.Angle(headRot, lastCamRot) > 70f)
                histReset = true;

            lastCamPos = headPos;
            lastCamRot = headRot;
            motionAlpha = Mathf.Clamp(1f - Mathf.Exp(-dt / MotionBlurTime), 0.2f, 1f);

            Vector3 right = headRot * Vector3.right;
            Vector3 up = headRot * Vector3.up;
            Vector3 forward = headRot * Vector3.forward;

            // 1. build the rays: screen rays, glare rays, depth rays, patch rays, contact rays
            int count = 0;
            for (int index = 0; index < ScreenRays; index++)
            {
                float u = UnityEngine.Random.value;
                float v = UnityEngine.Random.value;

                rayO[count] = headPos;
                rayD[count] = (forward + up * Mathf.Lerp(tanB, tanT, v) + right * Mathf.Lerp(tanL, tanR, u)).normalized;
                rayLen[count] = ViewRange;
                count++;
            }

            int glareFirst = count;
            bool glare = SunGlare && glareOk && hasSun;
            if (glare)
            {
                Vector3 perpendicular = Vector3.Cross(toSun, Vector3.up);
                if (perpendicular.sqrMagnitude < 0.0001f)
                    perpendicular = Vector3.right;

                perpendicular.Normalize();
                Vector3 other = Vector3.Cross(toSun, perpendicular).normalized;

                for (int probe = 0; probe < GlareProbes; probe++)
                {
                    float offsetX = 0f, offsetY = 0f;

                    if (probe >= 1 && probe <= 4)
                    {
                        float angle = (probe - 1) * Mathf.PI * 0.5f;
                        offsetX = Mathf.Cos(angle) * 0.026f;
                        offsetY = Mathf.Sin(angle) * 0.026f;
                    }
                    else if (probe >= 5)
                    {
                        float angle = (probe - 5) * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                        offsetX = Mathf.Cos(angle) * 0.06f;
                        offsetY = Mathf.Sin(angle) * 0.06f;
                    }

                    rayO[count] = headPos;
                    rayD[count] = (toSun + perpendicular * offsetX + other * offsetY).normalized;
                    rayLen[count] = 500f;
                    count++;
                }
            }

            int dofFirst = count;
            if (dofActive)
            {
                for (int row = 0; row < DofRows; row++)
                {
                    Vector3 rowDirection = forward + up * Mathf.Lerp(tanB, tanT, row / (float)(DofRows - 1));

                    for (int column = 0; column < DofCols; column++)
                    {
                        rayO[count] = headPos;
                        rayD[count] = (rowDirection + right * Mathf.Lerp(tanL, tanR, column / (float)(DofCols - 1))).normalized;
                        rayLen[count] = DofRange;
                        count++;
                    }
                }
            }

            int surfelFirst = count;
            bool sunRay = SunShadows && hasSun;
            int perSurfel = AoRays + (sunRay ? 1 : 0);
            int cast = 0;

            for (int index = 0; index < MaxSurfels; index++)
            {
                Surfel surfel = surfels[index];
                if (!surfel.Used || now - surfel.LastSeen > CastAge) continue;

                castIdx[cast] = index;
                castGen[cast] = surfel.Gen;
                cast++;

                Vector3 origin = surfel.Pos + surfel.Nrm * 0.04f;
                for (int ray = 0; ray < AoRays; ray++)
                {
                    Vector3 direction = surfel.Nrm + UnityEngine.Random.onUnitSphere;
                    if (direction.sqrMagnitude < 0.0001f)
                        direction = surfel.Nrm;

                    rayO[count] = origin;
                    rayD[count] = direction.normalized;
                    rayLen[count] = AoRange;
                    count++;
                }

                if (sunRay)
                {
                    rayO[count] = origin;
                    rayD[count] = (toSun + UnityEngine.Random.insideUnitSphere * SunSoftness).normalized;
                    rayLen[count] = SunRayLength;
                    count++;
                }
            }

            int contactFirst = count;
            contactRigs = 0;
            if (ContactShadows && contactMesh != null)
            {
                if (now >= nextRigScan)
                {
                    nextRigScan = now + 1f;
                    ScanRigs();
                }

                foreach (RigParts parts in rigParts)
                {
                    if (contactRigs >= MaxRigs) break;
                    if (parts.Rig == null || !parts.Rig.isActiveAndEnabled) continue;

                    Vector3 body = BodyPoint(parts);
                    if ((body - headPos).sqrMagnitude > ContactRange * ContactRange) continue;

                    contactUsed[contactRigs++] = parts;

                    rayO[count] = body;
                    rayD[count] = Vector3.down;
                    rayLen[count] = BodyShadowHeight + 0.6f;
                    count++;

                    for (int hand = 0; hand < 2; hand++)
                    {
                        Transform handTransform = hand == 0 ? parts.Left : parts.Right;
                        Vector3 handPosition = handTransform != null ? handTransform.position : body;

                        for (int direction = 0; direction < HandDirs; direction++)
                        {
                            rayO[count] = handPosition;
                            rayD[count] = HandDir[direction];
                            rayLen[count] = handTransform != null ? HandShadowRange : 0.0001f;
                            count++;
                        }
                    }
                }
            }

            // 2. cast them all together
            CastRays(count, mask);

            if (ContactShadows && contactMesh != null)
            {
                try { BuildContactMesh(contactFirst); }
                catch
                {
                    if (contactRenderer != null)
                        contactRenderer.enabled = false;
                }
            }

            // 3. screen rays find surfaces that need a patch
            for (int index = 0; index < ScreenRays; index++)
            {
                RaycastHit hit = hitArr[index];
                if (!IsHit(hit) || hit.distance > ViewRange) continue;
                if (Vector3.Dot(hit.normal, rayD[index]) > -0.02f) continue;

                Touch(hit.point, hit.normal, now);
            }

            // 4. glare rays: how much of the sun can be seen
            if (glare)
            {
                int free = 0;
                for (int probe = 0; probe < GlareProbes; probe++)
                {
                    if (!IsHit(hitArr[glareFirst + probe]))
                        free++;
                }

                glareTarget = free / (float)GlareProbes;
            }
            else
                glareTarget = 0f;

            glareVis = Mathf.MoveTowards(glareVis, glareTarget, dt / 0.2f);

            // 4b. depth rays: where the focus is, and how blurred every part of the screen is
            if (dofActive)
            {
                for (int index = 0; index < DofCols * DofRows; index++)
                {
                    RaycastHit hit = hitArr[dofFirst + index];
                    dofDist[index] = IsHit(hit) ? Mathf.Max(0.3f, hit.distance) : DofRange;
                }

                int middle = 0;
                for (int row = -1; row <= 1; row++)
                {
                    for (int column = -1; column <= 1; column++)
                        focusTmp[middle++] = dofDist[(DofRows / 2 + row) * DofCols + (DofCols / 2 + column)];
                }

                // The middle value of the centre ignores a single stray ray
                Array.Sort(focusTmp);
                float target = Mathf.Clamp(focusTmp[4], 0.5f, 60f);
                focus += (target - focus) * (1f - Mathf.Exp(-dt / DofFocusSmooth));

                float inverseFocus = 1f / focus;
                float dofSmooth = 1f - Mathf.Exp(-dt / 0.08f);

                for (int index = 0; index < DofCols * DofRows; index++)
                {
                    float distance = dofDist[index];
                    float difference = Mathf.Abs(1f / distance - inverseFocus);
                    if (distance < focus)
                        difference *= 0.7f;

                    float want = Smooth(DofStart, DofFull, difference) * DofMaxBlur;
                    dofAlpha[index] += (want - dofAlpha[index]) * dofSmooth;
                }

                dofReady = true;
            }
            else
                dofReady = false;

            // 5. patch rays: average what they found over time
            float aoSmooth = 1f - Mathf.Exp(-dt / AoSmooth);
            float visSmooth = 1f - Mathf.Exp(-dt / VisSmooth);
            float bounceSmooth = 1f - Mathf.Exp(-dt / BounceSmooth);
            int rayIndex = surfelFirst;

            for (int index = 0; index < cast; index++)
            {
                Surfel surfel = surfels[castIdx[index]];
                int start = rayIndex;
                rayIndex += perSurfel;

                if (!surfel.Used || surfel.Gen != castGen[index]) continue;

                float ao = 0f, bounceR = 0f, bounceG = 0f, bounceB = 0f, bounceW = 0f;
                for (int ray = 0; ray < AoRays; ray++)
                {
                    RaycastHit hit = hitArr[start + ray];
                    if (!IsHit(hit) || hit.distance < MinHit) continue;

                    float weight = 1f - Smooth(0f, AoRange, hit.distance);
                    ao += weight;

                    if (ColorBounce)
                    {
                        Color tint = Tint(hit.collider);
                        bounceR += tint.r * weight;
                        bounceG += tint.g * weight;
                        bounceB += tint.b * weight;
                        bounceW += weight;
                    }
                }

                float inverse = 1f / AoRays;
                surfel.Ao += (ao * inverse - surfel.Ao) * aoSmooth;
                surfel.BR += (bounceR * inverse - surfel.BR) * bounceSmooth;
                surfel.BG += (bounceG * inverse - surfel.BG) * bounceSmooth;
                surfel.BB += (bounceB * inverse - surfel.BB) * bounceSmooth;
                surfel.BW += (bounceW * inverse - surfel.BW) * bounceSmooth;

                if (sunRay)
                {
                    float visibility = 1f;
                    if (Vector3.Dot(surfel.Nrm, toSun) > 0.02f)
                    {
                        RaycastHit hit = hitArr[start + AoRays];
                        if (IsHit(hit) && hit.distance > MinHit)
                            visibility = 0f;
                    }

                    surfel.Vis += (visibility - surfel.Vis) * visSmooth;
                }

                surfel.Samples++;
            }

            // 6. fade patches in and out, remove the ones nobody looks at
            for (int index = 0; index < MaxSurfels; index++)
            {
                Surfel surfel = surfels[index];
                if (!surfel.Used) continue;

                float age = now - surfel.LastSeen;
                if (age > MaxAge || (surfel.Pos - headPos).sqrMagnitude > ViewRange * ViewRange * 2.25f)
                {
                    Free(index);
                    continue;
                }

                bool want = surfel.Samples >= MinSamples && age < MaxAge - 1.2f;
                surfel.Fade = Mathf.MoveTowards(surfel.Fade, want ? 1f : 0f, dt / (want ? FadeInTime : FadeOutTime));
            }

            BuildPatchMesh();
        }

        // PC uses the camera's own view, VR a head view wide enough to hold both eyes
        private void ReadView(Camera camera)
        {
            headPos = camera.transform.position;
            headRot = camera.transform.rotation;

            float l = 0f, r = 0f, b = 0f, t = 0f;
            bool ok = false;

            if (camera.stereoEnabled)
            {
                try
                {
                    if (Tangents(camera.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left), out float l1, out float r1, out float b1, out float t1) &&
                        Tangents(camera.GetStereoProjectionMatrix(Camera.StereoscopicEye.Right), out float l2, out float r2, out float b2, out float t2))
                    {
                        l = Mathf.Min(l1, l2);
                        r = Mathf.Max(r1, r2);
                        b = Mathf.Min(b1, b2);
                        t = Mathf.Max(t1, t2);
                        ok = true;
                    }
                }
                catch { ok = false; }
            }

            if (!ok)
                ok = Tangents(camera.projectionMatrix, out l, out r, out b, out t);

            if (!ok)
            {
                float tangent = Mathf.Tan(Mathf.Clamp(camera.fieldOfView, 30f, 120f) * 0.5f * Mathf.Deg2Rad);
                float aspect = camera.pixelHeight > 0 ? camera.pixelWidth / (float)camera.pixelHeight : 1.78f;

                l = -tangent * aspect;
                r = tangent * aspect;
                b = -tangent;
                t = tangent;
            }

            tanL = Mathf.Clamp(l, -3.7f, -0.2f);
            tanR = Mathf.Clamp(r, 0.2f, 3.7f);
            tanB = Mathf.Clamp(b, -3.7f, -0.2f);
            tanT = Mathf.Clamp(t, 0.2f, 3.7f);
        }

        private static bool Tangents(Matrix4x4 m, out float l, out float r, out float b, out float t)
        {
            l = r = b = t = 0f;
            float m00 = m.m00, m11 = m.m11;
            if (float.IsNaN(m00) || float.IsNaN(m11) || m00 < 0.05f || m11 < 0.05f) return false;

            l = (-1f + m.m02) / m00;
            r = (1f + m.m02) / m00;
            b = (-1f + m.m12) / m11;
            t = (1f + m.m12) / m11;

            return !(float.IsNaN(l) || float.IsNaN(r) || float.IsNaN(b) || float.IsNaN(t));
        }

        private void RefreshSun(float now)
        {
            if (sun == null || !sun.isActiveAndEnabled || sun.type != LightType.Directional)
            {
                sun = null;

                if (now >= nextSunScan)
                {
                    nextSunScan = now + 5f;

                    Light renderSun = RenderSettings.sun;
                    if (renderSun != null && renderSun.isActiveAndEnabled && renderSun.type == LightType.Directional)
                        sun = renderSun;
                    else
                    {
                        float best = 0.05f;
                        foreach (Light light in FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                        {
                            if (light == null || light.type != LightType.Directional || !light.isActiveAndEnabled) continue;

                            if (light.intensity > best)
                            {
                                best = light.intensity;
                                sun = light;
                            }
                        }
                    }
                }
            }

            hasSun = sun != null && sun.intensity > 0.05f;
            if (hasSun)
            {
                toSun = -sun.transform.forward;
                sunPower = Mathf.Clamp01(sun.intensity);
            }
            else
                sunPower = 0f;
        }

        private void CastRays(int count, int mask)
        {
            if (!batchFailed)
            {
                try
                {
#pragma warning disable 618
                    for (int index = 0; index < count; index++)
                        cmds[index] = new RaycastCommand(rayO[index], rayD[index], rayLen[index], mask, 1);
#pragma warning restore 618

                    RaycastCommand.ScheduleBatch(cmds.GetSubArray(0, count), results.GetSubArray(0, count), 32).Complete();

                    for (int index = 0; index < count; index++)
                        hitArr[index] = results[index];

                    return;
                }
                catch (Exception exc)
                {
                    batchFailed = true;
                    Logs.LogWarning($"RayTracing: batched rays not available, using normal rays ({exc.Message})");
                }
            }

            for (int index = 0; index < count; index++)
            {
                if (Physics.Raycast(rayO[index], rayD[index], out RaycastHit hit, rayLen[index], mask, QueryTriggerInteraction.Ignore))
                    hitArr[index] = hit;
                else
                    hitArr[index] = default;
            }
        }

        private static bool IsHit(RaycastHit hit)
        {
            Collider collider = hit.collider;
            return collider != null && !collider.isTrigger;
        }

        private static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        // Finds every player rig with its body skin and hands, once a second
        private void ScanRigs()
        {
            VRRig local = VRRig.LocalRig;
            VRRig[] found = FindObjectsByType<VRRig>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            HashSet<VRRig> foundSet = new HashSet<VRRig>(found);
            rigParts.RemoveAll(parts => parts.Rig == null || !foundSet.Contains(parts.Rig));

            foreach (VRRig rig in found)
            {
                if (rig == null) continue;

                RigParts parts = rigParts.Find(existing => existing.Rig == rig);
                if (parts == null)
                {
                    parts = new RigParts { Rig = rig };
                    rigParts.Add(parts);
                }

                if (parts.Skin == null) parts.Skin = rig.mainSkin;
                if (parts.Left == null) parts.Left = rig == local ? References.LeftHand : rig.leftHand.rigTarget;
                if (parts.Right == null) parts.Right = rig == local ? References.RightHand : rig.rightHand.rigTarget;
            }
        }

        private static Vector3 BodyPoint(RigParts parts)
        {
            if (parts.Skin != null)
            {
                try { return parts.Skin.bounds.center; } catch { }
            }

            return parts.Rig.transform.position;
        }

        // Lays a soft dark quad where each body / hand ray found a surface
        private void BuildContactMesh(int first)
        {
            int quads = MaxRigs * ContactPerRig;
            bool any = false;
            int quad = 0;
            int ray = first;

            for (int rig = 0; rig < contactRigs; rig++)
            {
                RaycastHit bodyHit = hitArr[ray];
                ray++;

                if (IsHit(bodyHit) && bodyHit.normal.y > 0.3f)
                {
                    float height = Mathf.Max(0f, bodyHit.distance - 0.35f);
                    float alpha = BodyShadowStrength * (1f - Smooth(0.1f, BodyShadowHeight, height));
                    float size = 0.32f + height * 0.22f;

                    any |= SetContact(quad, bodyHit.point, bodyHit.normal, size, alpha);
                }
                else
                    SetContact(quad, Vector3.zero, Vector3.up, 0f, 0f);

                quad++;

                for (int hand = 0; hand < 2; hand++)
                {
                    float bestDistance = float.MaxValue;
                    RaycastHit best = default;

                    for (int direction = 0; direction < HandDirs; direction++)
                    {
                        RaycastHit handHit = hitArr[ray + direction];
                        if (IsHit(handHit) && handHit.distance > 0.005f && handHit.distance < bestDistance)
                        {
                            bestDistance = handHit.distance;
                            best = handHit;
                        }
                    }

                    ray += HandDirs;

                    if (bestDistance < HandShadowRange)
                    {
                        float alpha = HandShadowStrength * (1f - Smooth(0.02f, HandShadowRange, bestDistance));
                        float size = 0.09f + bestDistance * 0.45f;

                        any |= SetContact(quad, best.point, best.normal, size, alpha);
                    }
                    else
                        SetContact(quad, Vector3.zero, Vector3.up, 0f, 0f);

                    quad++;
                }
            }

            for (; quad < quads; quad++)
                SetContact(quad, Vector3.zero, Vector3.up, 0f, 0f);

            contactMesh.vertices = cv;
            contactMesh.colors32 = cc;

            if (contactRenderer != null)
                contactRenderer.enabled = any;
        }

        private bool SetContact(int quad, Vector3 point, Vector3 normal, float radius, float alpha)
        {
            int v = quad * 4;
            if (alpha < 0.004f || radius <= 0f)
            {
                cv[v] = cv[v + 1] = cv[v + 2] = cv[v + 3] = headPos;
                cc[v] = cc[v + 1] = cc[v + 2] = cc[v + 3] = new Color32(0, 0, 0, 0);
                return false;
            }

            float distance = (point - headPos).magnitude;
            Vector3 tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized * radius;
            Vector3 bitangent = Vector3.Cross(normal, tangent).normalized * radius;
            Vector3 center = point + normal * (0.015f + distance * 0.0025f);

            cv[v] = center - tangent - bitangent;
            cv[v + 1] = center + tangent - bitangent;
            cv[v + 2] = center - tangent + bitangent;
            cv[v + 3] = center + tangent + bitangent;

            Color32 color = new Color32((byte)(ContactColor.r * 255f), (byte)(ContactColor.g * 255f), (byte)(ContactColor.b * 255f), (byte)(Mathf.Clamp01(alpha) * 255f));
            cc[v] = cc[v + 1] = cc[v + 2] = cc[v + 3] = color;
            return true;
        }

        // One bucket per spot on a surface: the cell it is in and which way it faces. The coordinate along the normal is rounded
        // to a coarser step so a flat floor never flips between two cells.
        private static long MakeKey(Vector3 point, Vector3 normal)
        {
            float ax = Mathf.Abs(normal.x), ay = Mathf.Abs(normal.y), az = Mathf.Abs(normal.z);
            int face, cx, cy, cz;

            if (ax >= ay && ax >= az)
            {
                face = normal.x > 0f ? 0 : 1;
                cx = Mathf.RoundToInt(point.x / 0.25f);
                cy = Mathf.FloorToInt(point.y / PatchSpacing);
                cz = Mathf.FloorToInt(point.z / PatchSpacing);
            }
            else if (ay >= az)
            {
                face = normal.y > 0f ? 2 : 3;
                cx = Mathf.FloorToInt(point.x / PatchSpacing);
                cy = Mathf.RoundToInt(point.y / 0.25f);
                cz = Mathf.FloorToInt(point.z / PatchSpacing);
            }
            else
            {
                face = normal.z > 0f ? 4 : 5;
                cx = Mathf.FloorToInt(point.x / PatchSpacing);
                cy = Mathf.FloorToInt(point.y / PatchSpacing);
                cz = Mathf.RoundToInt(point.z / 0.25f);
            }

            return (long)(cx & 0xFFFFF) | ((long)(cy & 0xFFFFF) << 20) | ((long)(cz & 0xFFFFF) << 40) | ((long)face << 60);
        }

        private void Touch(Vector3 point, Vector3 normal, float now)
        {
            long key = MakeKey(point, normal);

            if (cells.TryGetValue(key, out int existing))
            {
                Surfel old = surfels[existing];
                if (old.Used && old.Key == key && Vector3.Dot(old.Nrm, normal) > 0.85f)
                {
                    old.LastSeen = now;
                    return;
                }
            }

            int slot = Alloc(now);
            if (slot < 0) return;

            Surfel surfel = surfels[slot];
            surfel.Used = true;
            surfel.Gen++;
            surfel.Key = key;
            surfel.Pos = point;
            surfel.Nrm = normal;
            surfel.Ao = 0f;
            surfel.Vis = 1f;
            surfel.BR = surfel.BG = surfel.BB = surfel.BW = 0f;
            surfel.Fade = 0f;
            surfel.Samples = 0;
            surfel.LastSeen = now;

            cells[key] = slot;
        }

        // A free slot, or the patch looked at the longest ago (never one seen a moment ago)
        private int Alloc(float now)
        {
            if (freeCount > 0)
                return freeStack[--freeCount];

            int best = -1;
            float bestAge = MinRecycleAge;

            for (int attempt = 0; attempt < 12; attempt++)
            {
                int index = UnityEngine.Random.Range(0, MaxSurfels);
                float age = now - surfels[index].LastSeen;

                if (age > bestAge)
                {
                    bestAge = age;
                    best = index;
                }
            }

            if (best < 0) return -1;

            RemoveKey(best);
            return best;
        }

        private void RemoveKey(int index)
        {
            Surfel surfel = surfels[index];
            if (cells.TryGetValue(surfel.Key, out int current) && current == index)
                cells.Remove(surfel.Key);
        }

        private void Free(int index)
        {
            Surfel surfel = surfels[index];
            if (!surfel.Used) return;

            RemoveKey(index);
            surfel.Used = false;
            surfel.Fade = 0f;
            freeStack[freeCount++] = index;
        }

        // The colour a ray bounces back: the colour of what it hit, made a little more vivid so it shows as a tint
        private Color Tint(Collider collider)
        {
            if (albedo.TryGetValue(collider, out Color color)) return color;

            color = new Color(0.5f, 0.5f, 0.5f);
            try
            {
                Renderer renderer = collider.GetComponent<Renderer>() ?? collider.GetComponentInParent<Renderer>();
                Material material = renderer != null ? renderer.sharedMaterial : null;

                if (material != null)
                {
                    if (material.HasProperty("_BaseColor")) color = material.GetColor("_BaseColor");
                    else if (material.HasProperty("_Color")) color = material.GetColor("_Color");
                }
            }
            catch { }

            float gain = 1f / Mathf.Max(Mathf.Max(color.r, Mathf.Max(color.g, color.b)), 0.35f);
            color = new Color(Mathf.Clamp01(color.r * gain), Mathf.Clamp01(color.g * gain), Mathf.Clamp01(color.b * gain), 1f);

            if (albedo.Count > 6000)
                albedo.Clear();

            albedo[collider] = color;
            return color;
        }

        // Every patch is one soft quad, its colour and strength layering bounce, sun, shadow and occlusion
        private void BuildPatchMesh()
        {
            float sunNow = hasSun ? sunPower : 0f;
            bool any = false;

            for (int index = 0; index < MaxSurfels; index++)
            {
                int v = index * 4;
                Surfel surfel = surfels[index];
                float fade = 0f;
                float distance = 0f;

                if (surfel.Used && surfel.Fade > 0.004f)
                {
                    distance = (surfel.Pos - headPos).magnitude;
                    fade = surfel.Fade * (1f - Smooth(ViewRange * 0.7f, ViewRange * 1.1f, distance)) * Smooth(0.8f, 2f, distance);
                }

                float r = 0f, g = 0f, b = 0f, a = 0f;
                if (fade > 0.004f)
                {
                    if (ColorBounce && surfel.BW > 0.002f)
                    {
                        float inverse = 1f / surfel.BW;
                        Over(ref r, ref g, ref b, ref a, surfel.BR * inverse, surfel.BG * inverse, surfel.BB * inverse, Mathf.Clamp01(surfel.BW) * BounceStrength * fade);
                    }

                    if (hasSun)
                    {
                        float facing = Smooth(0f, 0.4f, Vector3.Dot(surfel.Nrm, toSun));

                        if (SunLift > 0f)
                            Over(ref r, ref g, ref b, ref a, SunColor.r, SunColor.g, SunColor.b, surfel.Vis * facing * SunLift * sunNow * fade);

                        if (SunShadows)
                            Over(ref r, ref g, ref b, ref a, ShadowColor.r, ShadowColor.g, ShadowColor.b, (1f - surfel.Vis) * facing * ShadowStrength * sunNow * fade);
                    }

                    if (AmbientOcclusion)
                        Over(ref r, ref g, ref b, ref a, AoColor.r, AoColor.g, AoColor.b, Mathf.Clamp01(surfel.Ao * 1.2f) * AoStrength * fade);
                }

                if (a < 0.004f)
                {
                    pv[v] = pv[v + 1] = pv[v + 2] = pv[v + 3] = headPos;
                    pc[v] = pc[v + 1] = pc[v + 2] = pc[v + 3] = new Color32(0, 0, 0, 0);
                    continue;
                }

                any = true;
                Vector3 normal = surfel.Nrm;
                Vector3 tangent = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized * PatchRadius;
                Vector3 bitangent = Vector3.Cross(normal, tangent).normalized * PatchRadius;
                Vector3 position = surfel.Pos + normal * (0.012f + distance * 0.0025f);

                pv[v] = position - tangent - bitangent;
                pv[v + 1] = position + tangent - bitangent;
                pv[v + 2] = position - tangent + bitangent;
                pv[v + 3] = position + tangent + bitangent;

                Color32 color = new Color32((byte)(Mathf.Clamp01(r) * 255f), (byte)(Mathf.Clamp01(g) * 255f), (byte)(Mathf.Clamp01(b) * 255f), (byte)(Mathf.Clamp01(a) * 255f));
                pc[v] = pc[v + 1] = pc[v + 2] = pc[v + 3] = color;
            }

            mesh.vertices = pv;
            mesh.colors32 = pc;

            if (meshRenderer != null)
                meshRenderer.enabled = any;
        }

        // Puts colour (cr, cg, cb) with strength ca on top of what (r, g, b, a) already holds
        private static void Over(ref float r, ref float g, ref float b, ref float a, float cr, float cg, float cb, float ca)
        {
            if (ca <= 0.0005f) return;

            float alpha = ca + a * (1f - ca);
            float inverse = 1f / Mathf.Max(0.0001f, alpha);

            r = (cr * ca + r * a * (1f - ca)) * inverse;
            g = (cg * ca + g * a * (1f - ca)) * inverse;
            b = (cb * ca + b * a * (1f - ca)) * inverse;
            a = alpha;
        }

        // Runs right before the frame is drawn, so the glare sits exactly on the sun for the final head position
        private void OnBeforeRenderGlare()
        {
            if (this == null || disposed || !glareOk || glareMesh == null) return;

            try { UpdateGlare(); }
            catch
            {
                if (glareRenderer != null)
                    glareRenderer.enabled = false;
            }
        }

        private void UpdateGlare()
        {
            Camera camera = References.MainCamera;
            if (camera == null || !hasSun || glareVis <= 0.002f)
            {
                glareRenderer.enabled = false;
                return;
            }

            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            Vector3 right = rotation * Vector3.right;
            Vector3 up = rotation * Vector3.up;

            float facing = Vector3.Dot(rotation * Vector3.forward, toSun);
            float horizon = Smooth(0f, 0.12f, toSun.y);
            float strength = GlareStrength * glareVis * Smooth(0.1f, 0.7f, facing) * horizon * sunPower;

            if (strength <= 0.003f)
            {
                glareRenderer.enabled = false;
                return;
            }

            Vector3 center = position + toSun * GlareDistance;
            float haloRadius = GlareDistance * Mathf.Tan(HaloAngle * Mathf.Deg2Rad);
            float streakWidth = GlareDistance * Mathf.Tan(StreakLength * Mathf.Deg2Rad);
            float streakHeight = GlareDistance * Mathf.Tan(StreakThickness * Mathf.Deg2Rad);

            int rings = HaloRing.Length;
            gv[0] = center;
            gc[0] = GlareColor(HaloColor, HaloAlpha[0] * strength);

            for (int ring = 1; ring < rings; ring++)
            {
                float radius = HaloRing[ring] * haloRadius;
                Color32 color = GlareColor(HaloColor, HaloAlpha[ring] * strength);

                for (int segment = 0; segment < HaloSegs; segment++)
                {
                    float angle = segment / (float)HaloSegs * Mathf.PI * 2f;
                    int vertex = 1 + (ring - 1) * HaloSegs + segment;

                    gv[vertex] = center + (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * radius;
                    gc[vertex] = color;
                }
            }

            int streakBase = 1 + HaloSegs * (rings - 1);
            for (int column = 0; column < StreakCols; column++)
            {
                float x = column / (float)(StreakCols - 1) * 2f - 1f;
                float along = Mathf.Pow(1f - Mathf.Abs(x), 2.2f);

                for (int row = 0; row < 3; row++)
                {
                    float y = row - 1f;
                    int vertex = streakBase + column * 3 + row;

                    gv[vertex] = center + right * (x * streakWidth) + up * (y * streakHeight);
                    gc[vertex] = GlareColor(StreakColor, 0.45f * along * (1f - Mathf.Abs(y)) * strength);
                }
            }

            glareMesh.vertices = gv;
            glareMesh.colors32 = gc;
            glareRenderer.enabled = true;
        }

        private static Color32 GlareColor(Color color, float alpha) =>
            new Color32((byte)(Mathf.Clamp01(color.r) * 255f), (byte)(Mathf.Clamp01(color.g) * 255f), (byte)(Mathf.Clamp01(color.b) * 255f), (byte)(Mathf.Clamp01(alpha) * 255f));

        private void BuildPost()
        {
            drawMat = new Material(FindUnlitShader());
            if (drawMat.HasProperty("unity_GUIZTestMode"))
                drawMat.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
        }

        // Keeps the component that draws the final picture on the camera, and takes it off in VR or when the camera changes
        private void EnsureFilter(Camera camera, bool want)
        {
            if (filter != null && (!want || filter.gameObject != camera.gameObject))
            {
                Destroy(filter);
                filter = null;
                histReset = true;
            }

            if (want && filter == null)
            {
                filter = camera.gameObject.AddComponent<RayTracingFilter>();
                filter.Owner = this;
                histReset = true;
            }
        }

        // Called by the camera's component with the finished picture (src), writes the blurred picture to dst. False means it did nothing.
        public bool PostProcess(RenderTexture src, RenderTexture dst)
        {
            if (disposed || drawMat == null || src == null) return false;

            bool dof = DepthOfField && dofReady;
            if (!dof && !MotionBlur && !Vignette) return false;

            // Motion blur: a running blend of the frames, the new frame laid over the old with part of its strength
            RenderTexture current = src;
            if (MotionBlur)
            {
                if (hist == null || hist.width != src.width || hist.height != src.height || hist.format != src.format)
                {
                    if (hist != null)
                    {
                        hist.Release();
                        Destroy(hist);
                    }

                    hist = new RenderTexture(src.width, src.height, 0, src.format) { filterMode = FilterMode.Bilinear };
                    hist.Create();
                    histReset = true;
                }

                if (histReset)
                {
                    Graphics.Blit(src, hist);
                    histReset = false;
                }
                else
                    DrawFull(src, hist, motionAlpha);

                current = hist;
            }

            if (!dof)
            {
                if (!Vignette)
                {
                    Graphics.Blit(current, dst);
                    return true;
                }

                RenderTexture plain = RenderTexture.GetTemporary(src.width, src.height, 0, src.format);
                try
                {
                    Graphics.Blit(current, plain);
                    Finish(plain);
                    Graphics.Blit(plain, dst);
                }
                finally { RenderTexture.ReleaseTemporary(plain); }

                return true;
            }

            // Background blur: a smooth blurred copy (shrunk step by step, smoothed back up) faded in where the depth grid says so
            int width = src.width, height = src.height;
            RenderTexture half = RenderTexture.GetTemporary(Mathf.Max(2, width / 2), Mathf.Max(2, height / 2), 0, src.format);
            RenderTexture quarter = RenderTexture.GetTemporary(Mathf.Max(2, width / 4), Mathf.Max(2, height / 4), 0, src.format);
            RenderTexture eighth = RenderTexture.GetTemporary(Mathf.Max(2, width / 8), Mathf.Max(2, height / 8), 0, src.format);
            RenderTexture composite = RenderTexture.GetTemporary(width, height, 0, src.format);

            try
            {
                half.filterMode = quarter.filterMode = eighth.filterMode = FilterMode.Bilinear;
                Graphics.Blit(current, half);
                Graphics.Blit(half, quarter);
                Graphics.Blit(quarter, eighth);
                Graphics.Blit(eighth, quarter);
                Graphics.Blit(quarter, half);
                Graphics.Blit(current, composite);

                DrawBlurMask(half, composite);
                Finish(composite);
                Graphics.Blit(composite, dst);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(composite);
                RenderTexture.ReleaseTemporary(eighth);
                RenderTexture.ReleaseTemporary(quarter);
                RenderTexture.ReleaseTemporary(half);
            }

            return true;
        }

        private void Finish(RenderTexture picture)
        {
            if (finishFailed || !Vignette || VignetteStrength <= 0f) return;

            try { DrawVignette(picture); }
            catch (Exception exc)
            {
                finishFailed = true;
                Logs.LogWarning($"RayTracing: vignette turned off ({exc.Message})");
            }
        }

        // Softly darker corners: a grid of black quads whose alpha grows toward the edges
        private void DrawVignette(RenderTexture picture)
        {
            const int grid = 10;

            RenderTexture.active = picture;
            drawMat.mainTexture = Texture2D.whiteTexture;
            drawMat.SetPass(0);

            GL.PushMatrix();
            GL.LoadOrtho();
            GL.Begin(GL.QUADS);

            for (int row = 0; row < grid; row++)
            {
                float y0 = row / (float)grid, y1 = (row + 1) / (float)grid;

                for (int column = 0; column < grid; column++)
                {
                    float x0 = column / (float)grid, x1 = (column + 1) / (float)grid;

                    VignetteVertex(x0, y0);
                    VignetteVertex(x1, y0);
                    VignetteVertex(x1, y1);
                    VignetteVertex(x0, y1);
                }
            }

            GL.End();
            GL.PopMatrix();
        }

        private static void VignetteVertex(float x, float y)
        {
            float dx = (x - 0.5f) * 1.6f, dy = (y - 0.5f) * 1.25f;
            float distance = Mathf.Sqrt(dx * dx + dy * dy);

            GL.Color(new Color(0f, 0f, 0f, Smooth(0.45f, 1.05f, distance) * VignetteStrength));
            GL.TexCoord2(x, y);
            GL.Vertex3(x, y, 0f);
        }

        private void DrawFull(Texture texture, RenderTexture target, float alpha)
        {
            RenderTexture.active = target;
            drawMat.mainTexture = texture;
            drawMat.SetPass(0);

            GL.PushMatrix();
            GL.LoadOrtho();
            GL.Begin(GL.QUADS);
            GL.Color(new Color(1f, 1f, 1f, alpha));
            GL.TexCoord2(0f, 0f); GL.Vertex3(0f, 0f, 0f);
            GL.TexCoord2(1f, 0f); GL.Vertex3(1f, 0f, 0f);
            GL.TexCoord2(1f, 1f); GL.Vertex3(1f, 1f, 0f);
            GL.TexCoord2(0f, 1f); GL.Vertex3(0f, 1f, 0f);
            GL.End();
            GL.PopMatrix();
        }

        // The blurred picture laid over the target as a grid of quads whose corners carry the blur strength of that part of the screen
        private void DrawBlurMask(Texture blurred, RenderTexture target)
        {
            RenderTexture.active = target;
            drawMat.mainTexture = blurred;
            drawMat.SetPass(0);

            GL.PushMatrix();
            GL.LoadOrtho();
            GL.Begin(GL.QUADS);

            for (int row = 0; row < DofRows - 1; row++)
            {
                float y0 = row / (float)(DofRows - 1), y1 = (row + 1) / (float)(DofRows - 1);

                for (int column = 0; column < DofCols - 1; column++)
                {
                    float x0 = column / (float)(DofCols - 1), x1 = (column + 1) / (float)(DofCols - 1);

                    GL.Color(new Color(1f, 1f, 1f, dofAlpha[row * DofCols + column]));
                    GL.TexCoord2(x0, y0); GL.Vertex3(x0, y0, 0f);
                    GL.Color(new Color(1f, 1f, 1f, dofAlpha[row * DofCols + column + 1]));
                    GL.TexCoord2(x1, y0); GL.Vertex3(x1, y0, 0f);
                    GL.Color(new Color(1f, 1f, 1f, dofAlpha[(row + 1) * DofCols + column + 1]));
                    GL.TexCoord2(x1, y1); GL.Vertex3(x1, y1, 0f);
                    GL.Color(new Color(1f, 1f, 1f, dofAlpha[(row + 1) * DofCols + column]));
                    GL.TexCoord2(x0, y1); GL.Vertex3(x0, y1, 0f);
                }
            }

            GL.End();
            GL.PopMatrix();
        }

        private void OnDestroy()
        {
            disposed = true;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Application.onBeforeRender -= OnBeforeRenderGlare;
            RestoreQuality();

            if (filter != null) Destroy(filter);
            filter = null;

            if (hist != null)
            {
                hist.Release();
                Destroy(hist);
            }

            if (drawMat != null) Destroy(drawMat);
            if (contactMesh != null) Destroy(contactMesh);
            if (mesh != null) Destroy(mesh);
            if (mat != null) Destroy(mat);
            if (blob != null) Destroy(blob);
            if (glareMesh != null) Destroy(glareMesh);
            if (glareMat != null) Destroy(glareMat);

            if (cmds.IsCreated) cmds.Dispose();
            if (results.IsCreated) results.Dispose();
        }
    }

    // Sits on the camera and draws the finished picture through RayTracing's blur, passing it on untouched if anything goes wrong
    public class RayTracingFilter : MonoBehaviour
    {
        public RayTracingDriver Owner;

        private void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            bool done = false;
            try { done = Owner != null && Owner.PostProcess(src, dst); }
            catch { done = false; }

            if (!done)
                Graphics.Blit(src, dst);
        }
    }
}
