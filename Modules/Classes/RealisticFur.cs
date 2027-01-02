/*
 * ii's Stupid Menu  Modules/Classes/RealisticFur.cs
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


using iiMenu.Modules.Classes.Shirts;
using System.Collections.Generic;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace iiMenu.Modules.Classes
{
    public sealed class RealisticFur : MonoBehaviour
    {
        private const string BundleName = "gorillafur-v3";
        private const string ShaderPath = "Assets/Shaders/GorillaFur.shader";
        private const int MaxLayers = 16;
        private static RealisticFur driver;
        private static int request;

        public static void Enable()
        {
            if (driver != null) return;
            Module module = Manager.GetIndex("Realistic Fur");
            // Old preference files can still contain this toggle from before excludeFromSave.
            if (Backend.Preferences.IsApplyingPreferences)
            {
                module.SetEnabled(false, false);
                return;
            }

            if (!SystemInfo.supportsInstancing ||
                (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11 &&
                 SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D12))
            {
                module.SetEnabled(false, false);
                Notifications.SendFormat("red", "REALISTIC FUR", "This fur shader requires Direct3D GPU instancing.");
                return;
            }
            int ticket = ++request;
            string path = AssetBundleLoader.PathFor(BundleName);
            AssetBundleLoader.EnsureServer($"AssetBundles/{BundleName}",
                "Realistic Fur shells", bundle =>
                {
                    if (ticket != request || !module.enabled || driver != null)
                    {
                        if (!module.enabled) AssetBundleLoader.Unload(path);
                        return;
                    }
                    Shader shader = bundle != null ? bundle.LoadAsset<Shader>(ShaderPath) : null;
                    bool ready = shader != null && shader.isSupported;
                    module.SetEnabled(ready, false);
                    if (ready)
                    {
                        driver = new GameObject("Realistic Fur").AddComponent<RealisticFur>();
                        DontDestroyOnLoad(driver.gameObject);
                        driver.Initialize(shader);
                    }
                    else
                    {
                        AssetBundleLoader.Unload(path);
                        Notifications.SendFormat("red", "REALISTIC FUR", shader == null ?
                            "No fur shader loaded. Fur is off." : "Fur shader unsupported on this device.");
                    }
                    Frontend.Core.ReloadMenu();
                }, validate: bundle => bundle.LoadAsset<Shader>(ShaderPath) != null, optional: true);
        }

        public static void Disable()
        {
            request++;
            AssetBundleLoader.Forget(AssetBundleLoader.PathFor(BundleName));
            AssetBundleLoader.Unload(AssetBundleLoader.PathFor(BundleName));
            if (driver == null) return;
            driver.enabled = false;
            Destroy(driver.gameObject);
            driver = null;
        }

        private sealed class Coat
        {
            public readonly Mesh mesh = new Mesh { name = "Fur shell pose" };
            public readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
            public int frame = -1;
            public Vector3 position, velocity;
            public Material material;
            public bool visible;
            public Vector4 shellParams;
            public float length, density;

            public Coat() => mesh.MarkDynamic();
        }

        private readonly Dictionary<VRRig, Coat> coats = new Dictionary<VRRig, Coat>();
        private readonly List<VRRig> removed = new List<VRRig>();
        private readonly Plane[] planes = new Plane[6];
        private readonly Dictionary<(Texture2DArray, int), Texture2D> atlasSlices = new Dictionary<(Texture2DArray, int), Texture2D>();
        private MaterialPropertyBlock source;
        private Material fur;
        private Texture2D noise, mask;
        private int lastDraw = -1, slowFrames;
        private float frameTime;

        private void Initialize(Shader shader)
        {
            fur = new Material(shader) { enableInstancing = true };
            source = new MaterialPropertyBlock();
            noise = MakeTexture(false);
            mask = MakeTexture(true);
            fur.SetTexture("_Noise", noise);
            fur.SetTexture("_FaceMask", mask);
            Logs.Log($"Realistic Fur: GPU shell shader {BundleName} loaded.");
        }

        private static Texture2D MakeTexture(bool face)
        {
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.R8, false, true)
            {
                name = face ? "Fur face exclusion" : "Fur heights",
                wrapMode = face ? TextureWrapMode.Clamp : TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var bytes = new byte[size * size];
            if (!face)
                new System.Random(742).NextBytes(bytes);
            else
            {
                // Project a 60 cm square onto the moving head. White permits fur.
                for (int i = 0; i < bytes.Length; i++)
                {
                    float x = ((i % size + 0.5f) / size - 0.5f) * 0.6f;
                    float y = ((i / size + 0.5f) / size - 0.5f) * 0.6f;
                    float eyes = new Vector2(x / 0.17f, (y + 0.012f) / 0.114f).magnitude;
                    float muzzle = new Vector2(x / 0.128f, (y + 0.124f) / 0.131f).magnitude;
                    bytes[i] = (byte)(255 * Mathf.SmoothStep(0, 1, (Mathf.Min(eyes, muzzle) - 1) * 7));
                }
            }
            texture.LoadRawTextureData(bytes);
            texture.Apply(false, true);
            return texture;
        }

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += Render;
        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= Render;

        private void LateUpdate()
        {
            // Reduce GPU work under load. A severe sustained stall should never trap the user in VR.
            float dt = Time.unscaledDeltaTime;
            frameTime = Mathf.Lerp(frameTime, Mathf.Min(dt, 0.1f), 0.15f);
            slowFrames = lastDraw == Time.frameCount - 1 && dt > 0.065f ? slowFrames + 1 : 0;
            if (slowFrames >= 6)
            {
                StopFur("Fur disabled after sustained low frame rate.");
                return;
            }
            var rigs = Players.ActiveRigs;
            foreach (var pair in coats)
                if (pair.Key == null || (pair.Key != References.LocalRig && !rigs.Contains(pair.Key)))
                    removed.Add(pair.Key);
            foreach (var rig in removed)
            {
                Destroy(coats[rig].mesh);
                coats.Remove(rig);
            }
            removed.Clear();
        }

        private static void StopFur(string reason)
        {
            Manager.GetIndex("Realistic Fur").SetEnabled(false, false);
            Disable();
            Notifications.SendFormat("red", "REALISTIC FUR", reason);
            Frontend.Core.ReloadMenu();
        }

        private void Render(ScriptableRenderContext context, Camera camera)
        {
            if (fur == null || camera == null || camera.cameraType == CameraType.Preview) return;
            var mode = UnityEngine.XR.XRSettings.stereoRenderingMode;
            CoreUtils.SetKeyword(fur, "IIMENU_STEREO_INSTANCING", camera.stereoEnabled &&
                mode == UnityEngine.XR.XRSettings.StereoRenderingMode.SinglePassInstanced);
            try
            {
                GeometryUtility.CalculateFrustumPlanes(camera, planes);
                VRRig local = References.LocalRig;
                Draw(local, camera);
                foreach (VRRig rig in Players.ActiveRigs)
                    if (rig != local) Draw(rig, camera);
            }
            catch (System.Exception error)
            {
                Logs.LogError("Realistic Fur: " + error);
                StopFur("Unable to draw GPU shells. Fur disabled.");
            }
        }

        private void Draw(VRRig rig, Camera camera)
        {
            if (rig == null || rig.headMesh == null) return;
            SkinnedMeshRenderer skin = rig.mainSkin;
            if (skin == null || !skin.enabled || skin.forceRenderingOff || !skin.gameObject.activeInHierarchy ||
                skin.sharedMesh == null || skin.sharedMesh.subMeshCount == 0 || skin.sharedMaterial == null ||
                (camera.cullingMask & (1 << skin.gameObject.layer)) == 0) return;

            float scale = Mathf.Max(0.01f, rig.scaleFactor);
            Bounds bounds = skin.bounds;
            bounds.Expand(0.05f * scale);
            float distance = Vector3.Distance(camera.transform.position, bounds.center) / scale;
            if (distance >= 11f || !GeometryUtility.TestPlanesAABB(planes, bounds)) return;
            int count = distance < 2.5f ? MaxLayers : distance < 4f ? 10 : distance < 7f ? 6 : 3;
            if (frameTime > 0.025f) count = Mathf.Min(count, 5);
            else if (frameTime > 0.016f) count = Mathf.Min(count, 10);

            if (!coats.TryGetValue(rig, out Coat coat)) coats.Add(rig, coat = new Coat());
            if (coat.frame != Time.frameCount)
            {
                // All eyes, mirrors and spectator cameras share one animated body pose.
                coat.visible = ReadSkin(rig, skin, coat, scale);
                int previous = coat.frame;
                coat.frame = Time.frameCount;
                if (!coat.visible) return;
                skin.BakeMesh(coat.mesh, false);
                Transform head = rig.headMesh.transform;
                float dt = Mathf.Max(Time.deltaTime, 0.001f);
                Vector3 delta = head.position - coat.position;
                if (previous != Time.frameCount - 1 || delta.sqrMagnitude > scale * scale)
                    coat.velocity = Vector3.zero;
                else
                    coat.velocity = Vector3.Lerp(coat.velocity, Vector3.ClampMagnitude(delta / (dt * scale), 5),
                        1 - Mathf.Exp(-12 * dt));
                coat.position = head.position;
                coat.properties.SetMatrix("_FurToWorld", skin.transform.localToWorldMatrix);
                coat.properties.SetMatrix("_WorldToHead", Matrix4x4.TRS(head.position, head.rotation, Vector3.one * scale).inverse);
                coat.properties.SetVector("_Drape", Vector3.down * 0.32f - coat.velocity * 0.038f);
            }

            if (!coat.visible) return;
            coat.shellParams.z = count;
            coat.properties.SetVector("_ShellParams", coat.shellParams);
            coat.properties.SetVector("_ViewPos", camera.transform.position);
            var draw = new RenderParams(fur)
            {
                camera = camera, layer = skin.gameObject.layer, worldBounds = bounds,
                matProps = coat.properties, shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false, lightProbeUsage = LightProbeUsage.Off
            };
            // Instance ID selects the shell. No CPU layer meshes or per-instance matrices.
            Graphics.RenderMeshPrimitives(draw, coat.mesh, 0, count);
            lastDraw = Time.frameCount;
        }

        private static readonly string[] Maps = { "_BaseMap", "_MainTex", "_BaseTex", "_AlbedoMap", "_ColorMap", "_DiffuseMap", "_MainTexture" };

        private bool ReadSkin(VRRig rig, SkinnedMeshRenderer skin, Coat coat, float rigScale)
        {
            Material mat = skin.sharedMaterial;
            if (mat != coat.material)
            {
                coat.material = mat;
                string name = mat.name.ToLowerInvariant();
                if (name.Contains("lava") || name.Contains("magma") || name.Contains("infect") || name.Contains("molten"))
                    (coat.length, coat.density) = (0.007f, 0.55f);
                else if (name.Contains("rock") || name.Contains("stone") || name == "it" || name.StartsWith("it ("))
                    (coat.length, coat.density) = (0.005f, 0.62f);
                else if (name.Contains("paint") || name.Contains("battle") || name.StartsWith("blue") ||
                    name.StartsWith("orange") || name.Contains("stunned"))
                    (coat.length, coat.density) = (0.010f, 0.74f);
                else if (name.Contains("hunt") || name.Contains("ice"))
                    (coat.length, coat.density) = (0.009f, 0.72f);
                else
                    (coat.length, coat.density) = (0.013f, 1f);
            }
            bool special = rig.setMatIndex > 0 || coat.density < 1;
            bool unknownMode = special && coat.density == 1;
            skin.GetPropertyBlock(source, 0);
            if (source.isEmpty) skin.GetPropertyBlock(source);
            var block = coat.properties;
            block.Clear();
            // Long fur would stick out of a shirt
            coat.shellParams = new Vector4((ShirtWearer.Covers(rig) ? 0.002f : unknownMode ? 0.008f : coat.length) * rigScale,
                unknownMode ? 0.65f : coat.density, 0, 0);
            Color tint = source.HasColor("_BaseColor") ? source.GetColor("_BaseColor") :
                source.HasColor("_Color") ? source.GetColor("_Color") :
                !special ? rig.playerColor :
                mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") :
                mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
            if (special && tint.a < 0.95f) return false;
            block.SetColor("_Tint", tint);
            Color emission = Color.clear;
            if (special && mat.IsKeywordEnabled("_EMISSION") && mat.HasProperty("_EmissionMap") &&
                mat.HasProperty("_EmissionColor") && Map(mat, "_EmissionMap") is Texture glow &&
                glow.dimension == TextureDimension.Tex2D)
            {
                emission = source.HasColor("_EmissionColor") ? source.GetColor("_EmissionColor") : mat.GetColor("_EmissionColor");
                emission.a = 1;
                block.SetTexture("_GlowMap", glow);
                block.SetVector("_GlowMap_ST", Tiling(mat, "_EmissionMap", "_EmissionMap_ST"));
            }
            block.SetColor("_Glow", emission);

            if (mat.IsKeywordEnabled("_USE_TEX_ARRAY_ATLAS") && mat.HasProperty("_BaseMap_Atlas") &&
                mat.HasProperty("_BaseMap_AtlasSlice") && Map(mat, "_BaseMap_Atlas") is Texture2DArray atlas)
            {
                int slice = Mathf.RoundToInt(source.HasFloat("_BaseMap_AtlasSlice") ?
                    source.GetFloat("_BaseMap_AtlasSlice") : mat.GetFloat("_BaseMap_AtlasSlice"));
                if (slice < 0 || slice >= atlas.depth) return false;
                block.SetTexture("_Coat", Slice(atlas, slice));
                block.SetVector("_Coat_ST", Tiling(mat, "_BaseMap", "_BaseMap_ST"));
                return true;
            }
            foreach (string key in Maps)
            {
                if (!mat.HasProperty(key)) continue;
                Texture map = Map(mat, key);
                if (map == null || map.dimension != TextureDimension.Tex2D || map == Texture2D.whiteTexture) continue;
                block.SetTexture("_Coat", map);
                block.SetVector("_Coat_ST", Tiling(mat, key, key == "_BaseMap" ? "_BaseMap_ST" : key + "_ST"));
                return true;
            }
            // Unknown mode shaders may encode their colour procedurally. Never cover them in white.
            return !special;
        }

        private Texture Map(Material mat, string key) =>
            source.HasTexture(key) ? source.GetTexture(key) : mat.GetTexture(key);

        private Vector4 Tiling(Material mat, string key, string transformKey)
        {
            if (source.HasVector(transformKey)) return source.GetVector(transformKey);
            Vector2 scale = mat.GetTextureScale(key), offset = mat.GetTextureOffset(key);
            return new Vector4(scale.x, scale.y, offset.x, offset.y);
        }

        private Texture2D Slice(Texture2DArray atlas, int slice)
        {
            // The standard body is a shared texture array. Copy its selected slice on the GPU once.
            if (atlasSlices.TryGetValue((atlas, slice), out Texture2D cached)) return cached;
            var flags = TextureCreationFlags.DontInitializePixels | TextureCreationFlags.DontUploadUponCreate;
            if (atlas.mipmapCount > 1) flags |= TextureCreationFlags.MipChain;
            var copy = new Texture2D(atlas.width, atlas.height, atlas.graphicsFormat, atlas.mipmapCount, flags)
            {
                name = "Fur body albedo", wrapMode = atlas.wrapMode, filterMode = atlas.filterMode
            };
            atlasSlices.Add((atlas, slice), copy);
            copy.Apply(false, true);
            Graphics.CopyTexture(atlas, slice, copy, 0);
            return copy;
        }

        private void OnDestroy()
        {
            foreach (var coat in coats.Values) Destroy(coat.mesh);
            foreach (var texture in atlasSlices.Values) Destroy(texture);
            Destroy(noise);
            Destroy(mask);
            Destroy(fur);
        }
    }
}
