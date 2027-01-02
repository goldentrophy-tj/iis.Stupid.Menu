/*
 * ii's Stupid Menu  Modules/Classes/Lighting/LightingDriver.cs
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
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static iiMenu.Frontend.Prompts;

namespace iiMenu.Modules.Classes.Lighting
{
    public class LightingDriver : MonoBehaviour
    {
        public const string ModuleName = "Shaders";

        private const float ShaderVersion = 16f;

        public const int ViewDesktop = LightingPass.ViewDesktop;
        public const int ViewVR = LightingPass.ViewVR;
        public const int ViewCombined = LightingPass.ViewCombined;

        public static readonly string[] ViewNames = { "Desktop", "VR", "Desktop + VR" };

        private const string BundleFile = "gorillalighting.fx";
        private const string ShaderName = "Assets/Lighting.shader";
        private const string AssetsZipUrl = "https://tianjo.cc/goldentrophy/GorillaLighting/raw/branch/main/dist/LightingShaders.zip";
        private const string AssetsZipFile = "GorillaLighting.zip";
        private const string AssetsFolder = "Lighting";
        private const int MaxShadowCasters = 16;

        public static float Bounce = 0.10f;
        public static float Reflection = 0f;
        public static int Steps = 10;
        public static float Blur = 7f;
        public static float Focus = 2.4f;
        public static float Exposure = -0.22f;
        public static float Saturation = 1.20f;
        public static float Sharpness;
        public static float ReferenceFinish = 1f;
        public static float ShadowStrength = 0.78f;
        public static float ShadowWidth = 0.42f;
        public static int ViewMode = ViewCombined;

        public static readonly string[] QualityNames = { "Max", "High", "Medium", "Low", "Potato" };
        public const int QualityMax = 0, QualityHigh = 1, QualityMedium = 2, QualityLow = 3, QualityPotato = 4;
        public static int Quality = QualityMedium;
        public static bool Fast => Quality >= QualityLow;
        // The plain preset only has what was asked for, so a low quality does not turn it off
        public static float On(float strength) => Quality == QualityPotato && !Modules.Categories.Presets.PlainShaders ? 0f : strength;
        public static float AmbientOcclusion = 0.7f;
        public static float AmbientOcclusionRadius = 0.6f;
        public static float SunShadow = 0.5f;
        public static int SunAngle;
        public static int SunHeight;
        public static float Subsurface = 0.4f;
        public static float Rim = 0.35f;
        public static float Anisotropy = 0.5f;
        public static float NormalMap;
        public static float RoughnessMap;
        public static float SlipReflection = 0.5f;
        public static float Planar = 0.8f;
        public static bool PlanarFloor;
        public static int PlanarRate;
        public static float Caustics = 0.6f;
        public static bool WaterParticles = true;
        /// <summary>Drops of each splash, drops along the shore, and puffs of mist.</summary>
        public static Vector3Int Spray => !WaterParticles || Fast ? Vector3Int.zero : Quality == QualityMedium ? new Vector3Int(8, 400, 0) : new Vector3Int(14, 900, 24);
        public static float Fog = 0.05f;
        public static float Rays = 0.35f;
        public static float Bloom = 0.5f;
        public static bool BloomBright;
        public static float Flare = 0.5f;
        public static float Sparkle = 0.5f;
        public static bool SmoothBaked = true;
        public static bool ToneMap;
        public static float MotionBlur;
        public static bool MotionPlayers = true;
        public static bool CustomRain = true;
        public static bool LensRain;
        public static bool CustomSnow = true;
        public static string Sky = LightingEnvironment.SkyOff;
        public static LightingSkyType SkyType;
        public static int SkyRate;
        public static int EffectRate;
        public static float SkyRotation;
        public static float SkyExposure = 1f;
        public static float Moonlight = 1f;
        public static float Stars = 1f;
        public static float StarSpeed = 0.3f;
        public static float Twinkle = 1f;
        public static float DiscSize = 1f;
        public static float SkyGlow = 1f;
        public static float Clouds = 1f;
        public static float CloudSpeed = 1f;
        public static float MoonPhase = 45f;
        public static bool ExcludeOverlay;
        public static float MapSaturation = 1f;

        // The numbers are used by LightingPass and the names are keywords in the shader, SECRET_ in front and _ for spaces
        public static readonly string[] SecretNames = { "None", "Notch", "FXAA", "Art", "Bumpy", "Blobs 2", "Pencil", "Color Convolve", "Deconverge", "Flip", "Invert", "NTSC", "Outline",
            "Phosphor", "Scan Pincushion", "Sobel", "Bits", "Desaturate", "Green", "Blur", "Wobble", "Blobs", "Antialias", "Creeper", "Spider" };
        public static int Secret;

        public static readonly string[] MoonPhaseNames = { "Full", "Gibbous", "Half", "Crescent" };
        private static readonly float[] moonPhaseAngles = { 8f, 45f, 90f, 125f };
        public static void SetMoonPhase(int index) => Set(() => MoonPhase = moonPhaseAngles[index]);

        private static LightingDriver instance;

        private static string AssetsDirectory => Path.Combine(PluginInfo.BaseDirectory, AssetsFolder);
        private static string BundlePath => Path.Combine(AssetsDirectory, BundleFile);
        private static string latestAssets;
        private static string AssetsVersionPath => Path.Combine(AssetsDirectory, "version.txt");
        private static string AssetsZipPath => Path.Combine(AssetsDirectory, AssetsZipFile);

        private readonly FieldInfo featuresField = typeof(ScriptableRenderer).GetField(
            "m_RendererFeatures", BindingFlags.Instance | BindingFlags.NonPublic);
        private readonly HashSet<ScriptableRenderer> renderers = new HashSet<ScriptableRenderer>();
        private readonly Vector4[] bodyPositions = new Vector4[MaxShadowCasters];
        private readonly Vector4[] shadowColors = new Vector4[MaxShadowCasters];
        private readonly Vector4[] leftHands = new Vector4[MaxShadowCasters];
        private readonly Vector4[] rightHands = new Vector4[MaxShadowCasters];
        private readonly Vector4[] bodyVelocity = new Vector4[MaxShadowCasters];
        private readonly Vector4[] leftVelocity = new Vector4[MaxShadowCasters];
        private readonly Vector4[] rightVelocity = new Vector4[MaxShadowCasters];
        private readonly Dictionary<VRRig, (Vector3[] parts, int frame)> lastPositions = new Dictionary<VRRig, (Vector3[], int)>();
        private static readonly HashSet<VRRig> known = new HashSet<VRRig>();
        private static float nextFullScan;

        private VRRig[] rigs = Array.Empty<VRRig>();
        private float nextRigScan;
        private Vector3 localLeft;
        private Vector3 localRight;
        private Material material;
        private LightingPass pass;
        private bool destroyed;

        private void Awake()
        {
            instance = this;

            if (featuresField == null)
            {
                Logs.LogError("Shaders: could not find the renderer feature list.");
                FailModule("Shaders are unavailable on this game version.");
                return;
            }

            if (File.Exists(BundlePath))
            {
                StartCoroutine(UpdateAssets());
                return;
            }

            Prompt("Download the shader assets?", ("Download", StartDownload), ("No", DisableSelf));
        }

        private void StartDownload()
        {
            if (!destroyed)
                StartCoroutine(DownloadAssets());
        }

        private void DisableSelf()
        {
            if (destroyed)
                return;

            destroyed = true;
            if (instance == this)
                instance = null;

            Module module = Manager.GetIndex(ModuleName);
            if (module != null)
                module.SetEnabled(false);
            Frontend.Core.ReloadMenu();

            Destroy(gameObject);
        }

        // The server's ETag for the zip is its git hash, so it changes with every new build
        private static IEnumerator FindLatest()
        {
            using UnityWebRequest request = UnityWebRequest.Head(AssetsZipUrl);
            request.timeout = 5;
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
                latestAssets = request.GetResponseHeader("ETag");
            else
                Logs.LogWarning($"Shaders: could not check for new assets: {request.error}");
        }

        private static bool Outdated()
        {
            if (string.IsNullOrEmpty(latestAssets))
                return false;

            try { return !File.Exists(AssetsVersionPath) || File.ReadAllText(AssetsVersionPath) != latestAssets; }
            catch (Exception e)
            {
                Logs.Debug(e);
                return false;
            }
        }

        private IEnumerator UpdateAssets()
        {
            if (latestAssets == null)
                yield return FindLatest();

            if (destroyed)
                yield break;

            if (!Outdated())
            {
                AssetBundle existing = AssetBundleLoader.Load(BundlePath, ValidateBundle);
                if (existing != null)
                {
                    OnBundleReady(existing);
                    yield break;
                }
            }

            yield return DownloadAssets();
        }

        private IEnumerator DownloadAssets()
        {
            if (latestAssets == null)
                yield return FindLatest();

            try { File.Delete(AssetsZipPath); }
            catch (Exception e) { Logs.Debug(e); }

            Notifications.SendFormat("yellow", "DOWNLOAD", "Downloading shader assets...");
            yield return iiMenu.Libraries.Core.Assets.DownloadToFile(AssetsZipUrl, AssetsZipPath, AssetsZipFile, 120);

            if (destroyed)
                yield break;

            bool extractedBundle = false;
            try
            {
                if (File.Exists(AssetsZipPath))
                {
                    Directory.CreateDirectory(AssetsDirectory);
                    AssetBundleLoader.Unload(BundlePath);
                    using (ZipArchive archive = ZipFile.OpenRead(AssetsZipPath))
                    {
                        foreach (ZipArchiveEntry entry in archive.Entries)
                        {
                            if (string.IsNullOrEmpty(entry.Name))
                                continue;

                            string destination = Path.Combine(AssetsDirectory, entry.Name);
                            entry.ExtractToFile(destination, true);

                            if (entry.Name.Equals(BundleFile, StringComparison.OrdinalIgnoreCase))
                                extractedBundle = true;
                        }
                    }

                    File.Delete(AssetsZipPath);
                    if (extractedBundle && latestAssets != null)
                        File.WriteAllText(AssetsVersionPath, latestAssets);
                }
            }
            catch (Exception e)
            {
                Logs.LogError($"Shaders: could not extract assets: {e.Message}");
            }

            if (destroyed)
                yield break;

            AssetBundle bundle = AssetBundleLoader.Load(BundlePath, ValidateBundle);
            if (bundle == null)
            {
                FailModule("Could not download the shader assets. Enable Shaders to retry.");
                yield break;
            }

            OnBundleReady(bundle);
        }

        private static bool ValidateBundle(AssetBundle bundle)
        {
            Shader shader = bundle != null ? bundle.LoadAsset<Shader>(ShaderName) : null;
            return shader != null && shader.isSupported && HasVersion(shader);
        }

        // Older downloads are missing effects, so they get replaced
        private static bool HasVersion(Shader shader)
        {
            int index = shader.FindPropertyIndex("_LightingVersion");
            return index >= 0 && shader.GetPropertyDefaultFloatValue(index) >= ShaderVersion;
        }

        private static Texture2D moon;
        public static bool HasMoon => moon != null;

        private void OnBundleReady(AssetBundle bundle)
        {
            if (destroyed)
                return;

            Shader shader = bundle != null ? bundle.LoadAsset<Shader>(ShaderName) : null;
            if (shader == null || !shader.isSupported)
            {
                Logs.LogError("Shaders: could not load the lighting shader.");
                FailModule("Could not load the shader. Enable Shaders to retry.");
                return;
            }

            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            moon = bundle.LoadAsset<Texture2D>("Assets/Moon.png");
            if (moon != null)
                material.SetTexture("_MoonTex", moon);
            pass = ScriptableObject.CreateInstance<LightingPass>();
            pass.name = "Shaders";
            pass.hideFlags = HideFlags.HideAndDontSave;
            pass.material = material;
            pass.Create();

            Apply();
            gameObject.AddComponent<LightingEnvironment>().Begin(material, pass);
            RenderPipelineManager.beginCameraRendering += OnCamera;
        }

        private void FailModule(string message)
        {
            Notifications.SendFormat("red", "SHADERS", message);

            if (destroyed)
                return;

            destroyed = true;
            if (instance == this)
                instance = null;

            Module module = Manager.GetIndex(ModuleName);
            if (module != null)
                module.SetEnabled(false);
            Frontend.Core.ReloadMenu();

            Destroy(gameObject);
        }

        public static void ApplySettings()
        {
            Modules.Categories.Presets.OverrideShaders();
            if (instance != null)
                instance.Apply();
        }

        public static void Set(Action change)
        {
            change();
            ApplySettings();
        }

        public static void SetSky(int index)
        {
            string[] names = LightingEnvironment.SkyNames();
            Set(() => Sky = names[Mathf.Clamp(index, 0, names.Length - 1)]);
        }

        public static void OpenSkyFolder()
        {
            Directory.CreateDirectory(LightingEnvironment.SkyFolder);
            System.Diagnostics.Process.Start(Path.GetFullPath(LightingEnvironment.SkyFolder));
        }

        private void Apply()
        {
            if (material == null || pass == null)
                return;

            bool plain = Modules.Categories.Presets.PlainShaders;
            float bounce = Quality >= QualityMedium && !plain ? 0f : Bounce, blur = Fast && !plain ? 0f : Blur;
            material.SetFloat("_Quality", Quality);
            material.SetFloat("_Bounce", bounce);
            material.SetFloat("_Reflection", On(Reflection));
            material.SetInt("_Steps", Fast ? Mathf.Min(Steps, 6) : Quality == QualityMedium ? Mathf.Min(Steps, 8) : Quality == QualityMax ? Mathf.Min(Steps * 2, 48) : Steps);
            material.SetFloat("_Blur", blur);
            material.SetFloat("_Focus", Focus);
            material.SetFloat("_Exposure", Exposure);
            material.SetFloat("_Saturation", Saturation);
            material.SetFloat("_Sharpness", Sharpness);
            material.SetFloat("_ReferenceFinish", ReferenceFinish);
            material.SetFloat("_MapSaturation", MapSaturation - 1f);
            material.SetFloat("_ShadowStrength", ShadowStrength);
            material.SetFloat("_ShadowWidth", ShadowWidth);

            material.SetFloat("_Ao", On(AmbientOcclusion));
            material.SetFloat("_AoRadius", AmbientOcclusionRadius);
            material.SetFloat("_Sss", On(Subsurface));
            material.SetFloat("_Rim", On(Rim));
            material.SetFloat("_Anisotropy", On(Anisotropy));
            material.SetFloat("_NormalMap", On(NormalMap));
            material.SetFloat("_RoughnessMap", On(RoughnessMap));
            material.SetFloat("_SlipReflection", On(SlipReflection));
            material.SetFloat("_Planar", On(Planar));
            material.SetFloat("_Caustics", On(Caustics));
            material.SetFloat("_Fog", On(Fog));
            material.SetFloat("_Rays", On(Rays));
            material.SetFloat("_Bloom", On(Bloom));
            material.SetFloat("_Flare", On(Flare));
            material.SetFloat("_Sparkle", On(Sparkle));
            material.SetFloat("_BloomMode", BloomBright ? 1f : 0f);
            material.SetFloat("_ToneMap", ToneMap ? 1f : 0f);
            material.SetFloat("_MotionBlur", On(MotionBlur));
            material.SetFloat("_MotionPlayers", MotionPlayers ? 1f : 0f);

            pass.viewMode = ViewMode;
            pass.effectRate = EffectRate;
            pass.ClearHistories();
            pass.skyRate = SkyRate;
            if (SkyRate > 0)
                pass.skyMap?.Reset();
            else
            {
                pass.skyMap?.Dispose();
                pass.skyMap = null;
            }
            pass.divisor = Quality <= QualityHigh ? 2 : Quality == QualityMedium ? 3 : 4;
            pass.excludeOverlay = ExcludeOverlay;
            pass.volume = On(Fog) > 0f || On(Rays) > 0f;
            pass.occlusion = pass.volume || On(AmbientOcclusion) > 0f || On(SunShadow) > 0f || On(Subsurface) > 0f || On(Rim) > 0f || On(Caustics) > 0f;
            pass.bloom = On(Bloom) > 0f;
            pass.sparkle = On(Sparkle) > 0f;
            pass.smallSparkle = Fast;
            pass.motionBlur = On(MotionBlur) > 0f;
            pass.playerMask = MapSaturation != 1f;
            pass.slippery = On(SlipReflection) > 0f;
            pass.wet = On(Planar) > 0f || On(Caustics) > 0f;
            pass.mirrorFloor = PlanarFloor;
            pass.weather = CustomRain || CustomSnow;
            pass.composite = pass.playerMask || On(RoughnessMap) > 0f || pass.volume || On(AmbientOcclusion) > 0f || On(SunShadow) > 0f || On(Subsurface) > 0f || On(Rim) > 0f || pass.bloom || On(Flare) > 0f || pass.sparkle || pass.motionBlur || ToneMap || On(NormalMap) > 0f ||
                ShadowStrength > 0f || ReferenceFinish > 0f || On(Bounce) > 0f || On(Reflection) > 0f || blur > 0f || Exposure != 0f || Saturation != 1f || Sharpness > 0f;

            pass.reusePass = material.FindPass("ReuseOcclusion");
            pass.secretPass = material.FindPass("Secret");
            pass.secret = pass.secretPass < 0 ? 0 : Secret;
            material.shaderKeywords = pass.secret > 0 ? new[] { "SECRET_" + SecretNames[Secret].ToUpperInvariant().Replace(' ', '_') } : Array.Empty<string>();

            material.SetFloat("_UseOcclusion", pass.occlusion ? 1f : 0f);
            material.SetFloat("_UseVolume", pass.volume ? 1f : 0f);
        }

        private void OnCamera(ScriptableRenderContext context, Camera camera)
        {
            if (destroyed || pass == null || featuresField == null)
                return;
            if (ExcludeOverlay)
                LightingOverlay.Refresh();
            if (camera.cameraType != CameraType.Game || !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline))
                return;

            ScriptableRenderer renderer = camera.TryGetComponent<UniversalAdditionalCameraData>(out UniversalAdditionalCameraData data)
                ? data.scriptableRenderer : pipeline.scriptableRenderer;
            if (renderer == null || !renderers.Add(renderer))
                return;

            List<ScriptableRendererFeature> features = featuresField.GetValue(renderer) as List<ScriptableRendererFeature>;
            if (features == null)
                return;

            features.Add(pass);
        }

        internal static void FindRigs() => nextFullScan = Time.unscaledTime + 2f;

        // Players are looked up every time. Any other rigs take a search through every script in the game, so that only happens after a map was loaded.
        internal static IEnumerable<VRRig> AllRigs()
        {
            if (Time.unscaledTime >= nextFullScan)
            {
                nextFullScan = float.PositiveInfinity;
                known.Clear();
                known.UnionWith(FindObjectsByType<VRRig>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            }
            known.RemoveWhere(rig => rig == null);
            known.UnionWith(Players.SeenRigs);
            if (Frontend.Settings.GhostRig != null)
                known.Add(Frontend.Settings.GhostRig);
            return known.Where(rig => rig.isActiveAndEnabled);
        }

        private void LateUpdate()
        {
            if (destroyed || material == null)
                return;
            if (ShadowStrength <= 0f && SunShadow <= 0f && Subsurface <= 0f && Rim <= 0f && MotionBlur <= 0f && EffectRate == 0)
                return;

            if (Time.unscaledTime >= nextRigScan)
            {
                rigs = AllRigs().ToArray();
                nextRigScan = Time.unscaledTime + 1;
                if (lastPositions.Count > 64)
                    lastPositions.Clear();
            }

            // The shader keeps the first entry sharp, so the local player goes first
            VRRig local = References.LocalRig;
            int localIndex = Array.IndexOf(rigs, local);
            if (localIndex > 0)
                (rigs[0], rigs[localIndex]) = (rigs[localIndex], rigs[0]);
            material.SetFloat("_MotionLocal", localIndex >= 0 && local.isActiveAndEnabled && local.mainSkin && local.mainSkin.enabled ? 1f : 0f);

            // Measured against the rig's own head, so falling, walking and turning cancel out
            if (localIndex >= 0 && local.headMesh != null && local.leftHandTransform != null && local.rightHandTransform != null)
            {
                Transform head = local.headMesh.transform;
                Quaternion toHead = Quaternion.Inverse(head.rotation);
                Vector3 left = toHead * (local.leftHandTransform.position - head.position);
                Vector3 right = toHead * (local.rightHandTransform.position - head.position);
                material.SetVector("_LocalLeftVelocity", head.rotation * (left - localLeft));
                material.SetVector("_LocalRightVelocity", head.rotation * (right - localRight));
                localLeft = left;
                localRight = right;
            }

            int count = 0;
            foreach (VRRig rig in rigs)
            {
                if (!rig || !rig.isActiveAndEnabled || !rig.mainSkin || !rig.mainSkin.enabled)
                    continue;

                Vector3 center = rig.bodyTransform ? rig.bodyTransform.position : rig.mainSkin.bounds.center;
                Color color = rig.playerColor;
                if (QualitySettings.activeColorSpace == ColorSpace.Linear)
                    color = color.linear;

                Vector3 leftHand = rig.leftHandTransform ? rig.leftHandTransform.position : center;
                Vector3 rightHand = rig.rightHandTransform ? rig.rightHandTransform.position : center;
                // The last value tells how far the hands are from the body, so the shader can skip players that are out of reach
                bodyPositions[count] = new Vector4(center.x, center.y, center.z, Mathf.Max(Vector3.Distance(center, leftHand), Vector3.Distance(center, rightHand)));
                leftHands[count] = leftHand;
                rightHands[count] = rightHand;
                shadowColors[count] = color;

                // A rig that was away for a while did not fly here
                Vector3[] last = lastPositions.TryGetValue(rig, out (Vector3[] parts, int frame) seen) && seen.frame >= Time.frameCount - 1
                    ? seen.parts : new Vector3[] { bodyPositions[count], leftHand, rightHand };
                lastPositions[rig] = (last, Time.frameCount);
                bodyVelocity[count] = (Vector3)bodyPositions[count] - last[0];
                leftVelocity[count] = (Vector3)leftHands[count] - last[1];
                rightVelocity[count] = (Vector3)rightHands[count] - last[2];
                last[0] = bodyPositions[count];
                last[1] = leftHands[count];
                last[2] = rightHands[count];

                if (++count == MaxShadowCasters)
                    break;
            }

            material.SetVectorArray("_BodyPositions", bodyPositions);
            material.SetVectorArray("_LeftHands", leftHands);
            material.SetVectorArray("_RightHands", rightHands);
            material.SetVectorArray("_ShadowColors", shadowColors);
            material.SetVectorArray("_BodyVelocity", bodyVelocity);
            material.SetVectorArray("_LeftVelocity", leftVelocity);
            material.SetVectorArray("_RightVelocity", rightVelocity);
            material.SetFloat("_MotionScale", 1f / 60f / Mathf.Max(0.004f, Time.unscaledDeltaTime));
            material.SetInt("_CasterCount", count);
        }

        private void OnDestroy()
        {
            destroyed = true;
            if (instance == this)
                instance = null;

            RenderPipelineManager.beginCameraRendering -= OnCamera;

            if (pass != null)
            {
                if (featuresField != null)
                {
                    foreach (ScriptableRenderer renderer in renderers)
                    {
                        if (renderer == null)
                            continue;

                        try
                        {
                            List<ScriptableRendererFeature> features = featuresField.GetValue(renderer) as List<ScriptableRendererFeature>;
                            features?.Remove(pass);
                        }
                        catch (Exception swallowed)
                        {
                            Logs.Debug(swallowed);
                        }
                    }
                }

                pass.Dispose();
                Destroy(pass);
                pass = null;
            }

            if (material != null)
            {
                Destroy(material);
                material = null;
            }

            renderers.Clear();
            known.Clear();
            nextFullScan = 0f;
        }
    }
}
