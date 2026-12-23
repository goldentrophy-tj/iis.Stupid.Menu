/*
 * ii's Stupid Menu  Modules/Classes/LightingDriver.cs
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
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using static iiMenu.Frontend.Prompts;

namespace iiMenu.Modules.Classes
{
    public sealed class LightingPass : FullScreenPassRendererFeature
    {
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            Camera camera = data.cameraData.camera;
            if (camera.cameraType != CameraType.Game || data.cameraData.renderType != CameraRenderType.Base ||
                !(camera.targetTexture == null || camera.stereoEnabled || camera == Camera.main))
                return;

            int view = LightingDriver.ViewMode;
            if (view == LightingDriver.ViewDesktop && camera.stereoEnabled)
                return;
            if (view == LightingDriver.ViewVR && !camera.stereoEnabled)
                return;

            passIndex = data.cameraData.xr?.singlePassEnabled == true ? 1 : 0;
            base.AddRenderPasses(renderer, ref data);
        }
    }
    public class LightingDriver : MonoBehaviour
    {
        public const string ModuleName = "Shaders";

        public const int ViewDesktop = 0;
        public const int ViewVR = 1;
        public const int ViewCombined = 2;

        public static readonly string[] ViewNames = { "Desktop", "VR", "Desktop + VR" };

        private const string BundleFile = "gorillalighting.fx";
        private const string ShaderName = "Assets/Lighting.shader";
        private const string AssetsZipUrl = "https://tianjo.cc/openai/GorillaLighting/raw/branch/main/dist/GorillaLighting.zip";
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
        public static float ReferenceFinish = 1f;
        public static float ShadowStrength = 0.78f;
        public static float ShadowWidth = 0.42f;
        public static int ViewMode = ViewCombined;

        private static LightingDriver instance;

        private static string AssetsDirectory => Path.Combine(PluginInfo.BaseDirectory, AssetsFolder);
        private static string BundlePath => Path.Combine(AssetsDirectory, BundleFile);
        private static string AssetsZipPath => Path.Combine(AssetsDirectory, AssetsZipFile);

        private readonly FieldInfo featuresField = typeof(ScriptableRenderer).GetField(
            "m_RendererFeatures", BindingFlags.Instance | BindingFlags.NonPublic);
        private readonly HashSet<ScriptableRenderer> renderers = new HashSet<ScriptableRenderer>();
        private readonly Vector4[] bodyPositions = new Vector4[MaxShadowCasters];
        private readonly Vector4[] shadowColors = new Vector4[MaxShadowCasters];
        private readonly Vector4[] leftHands = new Vector4[MaxShadowCasters];
        private readonly Vector4[] rightHands = new Vector4[MaxShadowCasters];

        private VRRig[] rigs = Array.Empty<VRRig>();
        private float nextRigScan;
        private Material material;
        private LightingPass pass;
        private bool destroyed;

        private void Awake()
        {
            instance = this;

            if (featuresField == null)
            {
                Logs.LogError("Gorilla Lighting: could not find the renderer feature list.");
                FailModule("Gorilla Lighting is unavailable on this game version.");
                return;
            }

            if (File.Exists(BundlePath))
            {
                AssetBundle existing = AssetBundleLoader.Load(BundlePath, ValidateBundle);
                if (existing != null)
                {
                    OnBundleReady(existing);
                    return;
                }
            }

            Prompt("Download the Gorilla Lighting assets?", ("Download", StartDownload), ("No", DisableSelf));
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

        private IEnumerator DownloadAssets()
        {
            Notifications.SendFormat("yellow", "DOWNLOAD", "Downloading Gorilla Lighting assets...");
            yield return iiMenu.Libraries.Core.Assets.DownloadToFile(AssetsZipUrl, AssetsZipPath, AssetsZipFile, 120);

            if (destroyed)
                yield break;

            bool extractedBundle = false;
            try
            {
                if (File.Exists(AssetsZipPath))
                {
                    Directory.CreateDirectory(AssetsDirectory);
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
                }
            }
            catch (Exception e)
            {
                Logs.LogError($"Gorilla Lighting: could not extract assets: {e.Message}");
            }

            if (destroyed)
                yield break;

            AssetBundle bundle = extractedBundle ? AssetBundleLoader.Load(BundlePath, ValidateBundle) : null;
            if (bundle == null)
            {
                FailModule("Could not download the Gorilla Lighting assets. Enable Gorilla Lighting to retry.");
                yield break;
            }

            OnBundleReady(bundle);
        }

        private static bool ValidateBundle(AssetBundle bundle)
        {
            Shader shader = bundle != null ? bundle.LoadAsset<Shader>(ShaderName) : null;
            return shader != null && shader.isSupported;
        }

        private void OnBundleReady(AssetBundle bundle)
        {
            if (destroyed)
                return;

            Shader shader = bundle != null ? bundle.LoadAsset<Shader>(ShaderName) : null;
            if (shader == null || !shader.isSupported)
            {
                Logs.LogError("Gorilla Lighting: could not load the lighting shader.");
                FailModule("Could not load the Lighting shader. Enable Gorilla Lighting to retry.");
                return;
            }

            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            pass = ScriptableObject.CreateInstance<LightingPass>();
            pass.name = "Gorilla Lighting";
            pass.hideFlags = HideFlags.HideAndDontSave;
            pass.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
            pass.fetchColorBuffer = true;
            pass.passMaterial = material;
            pass.Create();

            Apply();
            RenderPipelineManager.beginCameraRendering += OnCamera;
        }

        private void FailModule(string message)
        {
            Notifications.SendFormat("red", "LIGHTING", message);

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
            if (instance != null)
                instance.Apply();
        }

        private void Apply()
        {
            if (material == null || pass == null)
                return;

            material.SetFloat("_Bounce", Bounce);
            material.SetFloat("_Reflection", Reflection);
            material.SetInt("_Steps", Steps);
            material.SetFloat("_Blur", Blur);
            material.SetFloat("_Focus", Focus);
            material.SetFloat("_Exposure", Exposure);
            material.SetFloat("_Saturation", Saturation);
            material.SetFloat("_ReferenceFinish", ReferenceFinish);
            material.SetFloat("_ShadowStrength", ShadowStrength);
            material.SetFloat("_ShadowWidth", ShadowWidth);

            pass.requirements = ShadowStrength > 0 || ReferenceFinish > 0 || Bounce > 0 || Reflection > 0 || Blur > 0
                ? ScriptableRenderPassInput.Depth : ScriptableRenderPassInput.None;
            pass.SetActive(pass.requirements != ScriptableRenderPassInput.None || Exposure != 0 || Saturation != 1);
        }

        private void OnCamera(ScriptableRenderContext context, Camera camera)
        {
            if (destroyed || pass == null || featuresField == null)
                return;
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

        private void LateUpdate()
        {
            if (destroyed || material == null || ShadowStrength <= 0)
                return;

            if (Time.unscaledTime >= nextRigScan)
            {
                rigs = FindObjectsByType<VRRig>(FindObjectsSortMode.None);
                nextRigScan = Time.unscaledTime + 1;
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

                bodyPositions[count] = new Vector4(center.x, center.y, center.z, 1);
                leftHands[count] = rig.leftHandTransform ? rig.leftHandTransform.position : center;
                rightHands[count] = rig.rightHandTransform ? rig.rightHandTransform.position : center;
                shadowColors[count] = color;

                if (++count == MaxShadowCasters)
                    break;
            }

            material.SetVectorArray("_BodyPositions", bodyPositions);
            material.SetVectorArray("_LeftHands", leftHands);
            material.SetVectorArray("_RightHands", rightHands);
            material.SetVectorArray("_ShadowColors", shadowColors);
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
        }
    }
}
