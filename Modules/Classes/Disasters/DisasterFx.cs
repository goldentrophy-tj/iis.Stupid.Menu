/*
 * ii's Stupid Menu  Modules/Classes/Disasters/DisasterFx.cs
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

using iiMenu.Modules.Classes.Lighting;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Libraries.Core;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Disasters
{
    /// <summary>What the disasters draw with: their shaders, the storm sky, the haze, everything that falls from the sky and the light of lightning.</summary>
    public static class DisasterFx
    {
        private const string Bundle = "disasters-v1";
        private const int Shelters = 48, LooksEachFrame = 576, RaysEachFrame = 160, Drops = 9000, Splashes = 1400;

        public static readonly string[] QualityNames = { "Low", "Medium", "High" };
        public static int Quality = 1;
        public static bool NoFlash;

        public static bool Ready => bundle != null;
        public static readonly DisasterMood Mood = new DisasterMood();
        public static float Clock => clock;

        private static readonly int haze = Shader.PropertyToID("_DisHaze"), light = Shader.PropertyToID("_DisLight"), sun = Shader.PropertyToID("_DisSun"), flash = Shader.PropertyToID("_DisFlash"),
            clockId = Shader.PropertyToID("_DisClock"), hasDepth = Shader.PropertyToID("_DisHasDepth"), smallId = Shader.PropertyToID("_DisSmall"), smallMap = Shader.PropertyToID("_DisSmallMap"), shelterId = Shader.PropertyToID("_DisShelter"), shelterMap = Shader.PropertyToID("_DisShelterMap"),
            zTest = Shader.PropertyToID("_ZTest"), cull = Shader.PropertyToID("_Cull"), skyDark = Shader.PropertyToID("_SkyDark"), skyLight = Shader.PropertyToID("_SkyLight"), skyMove = Shader.PropertyToID("_SkyMove"), skySpot = Shader.PropertyToID("_SkySpot"),
            box = Shader.PropertyToID("_Box"), center = Shader.PropertyToID("_Center"), went = Shader.PropertyToID("_Went"), speed = Shader.PropertyToID("_Speed"), shape = Shader.PropertyToID("_Shape"), tint = Shader.PropertyToID("_Tint");

        private sealed class Fall
        {
            public Material material;
            public MeshRenderer renderer;
            public Vector3 size, went, speed;
            public float amount;
        }

        // Clouds that are walked through cost the most, so these passes are drawn at half the size
        private static readonly ShaderTagId smallPass = new ShaderTagId("DisasterSmall");
        private static readonly List<Material> materials = new List<Material>(), throughMap = new List<Material>(), small = new List<Material>();
        private static DepthPass depthPass;
        private static readonly Fall[] falls = new Fall[6];
        private static AssetBundle bundle;
        private static Transform root;
        private static MeshRenderer veil, sky, mix;
        private static Material veilMaterial, skyMaterial, solid;
        private static Texture2D shelter;
        private static Mesh dropMesh;
        private static readonly float[] heights = new float[Shelters * Shelters];
        private static readonly int[] looked = new int[Shelters * Shelters];
        private static int nextLook, looksDone;
        private static (bool instanced, bool multiview, bool depth) drawn;
        private static float clock, flashLeft, flashPower, flashedAt = -9f, day = 1f;
        private static Vector3 flashPlace;
        private static Vector2 cloudsWent;
        private static bool wasLoading;

        /// <summary>Brings the shaders in. Ready is true when they are there, and failed is called when they can not be loaded.</summary>
        public static void Load(System.Action failed)
        {
            if (bundle != null || wasLoading)
                return;
            wasLoading = true;
            string path = AssetBundleLoader.PathFor(Bundle);
            // Or it would say nothing when the file was loaded before and is gone now
            AssetBundleLoader.Forget(path);
            AssetBundleLoader.EnsureServer($"AssetBundles/{Bundle}", null, loaded =>
            {
                wasLoading = false;
                if (loaded == null)
                    failed();
                else if (Disasters.Running)
                    bundle = loaded;
                else
                    AssetBundleLoader.Unload(path);
            }, validate: loaded => loaded.Contains("DisasterFunnel") && loaded.Contains("DisasterNoise3"));
        }

        /// <summary>A material with one of the shaders of the bundle. It draws in both eyes. Through is for shaders that look at the depth picture to see where the map is.</summary>
        public static Material Make(string shader, bool through = false)
        {
            Material material = new Material(bundle.LoadAsset<Shader>(shader)) { name = "iiMenu_" + shader };
            materials.Add(material);
            if (through)
                throughMap.Add(material);
            if (material.shader.FindPassTagValue(0, new ShaderTagId("LightMode")) == smallPass)
            {
                small.Add(material);
                mix.sharedMaterial.renderQueue = small.Max(one => one.renderQueue);
            }
            Adapt(material, through);
            return material;
        }

        /// <summary>For materials that go away before all disasters are over.</summary>
        public static void Forget(Material material)
        {
            materials.Remove(material);
            throughMap.Remove(material);
            small.Remove(material);
            if (material != null)
                Object.Destroy(material);
        }

        public static T Asset<T>(string name) where T : Object => bundle.LoadAsset<T>(name);

        /// <summary>The material of everything hard: rocks, planks, leaves. It uses the vertex colors, and their alpha is how much it glows.</summary>
        public static Material Solid => solid != null ? solid : solid = Make("DisasterSolid");

        public static MeshRenderer Renderer(string name, Transform parent, Mesh mesh, Material material, bool always = false)
        {
            GameObject made = new GameObject(name);
            made.transform.SetParent(parent, false);
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (always)
                mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
            return renderer;
        }

        internal static void Build(Transform parent)
        {
            day = DayLight();
            root = new GameObject("Weather").transform;
            root.SetParent(parent, false);
            Shader.SetGlobalTexture("_DisNoise3", bundle.LoadAsset<Texture3D>("DisasterNoise3"));
            Shader.SetGlobalTexture("_DisNoise2", bundle.LoadAsset<Texture2D>("DisasterNoise2"));
            shelter = new Texture2D(Shelters, Shelters, TextureFormat.RFloat, false, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point, name = "iiMenu_Shelter" };
            for (int i = 0; i < heights.Length; i++)
                (heights[i], looked[i]) = (-1000f, int.MinValue);
            shelter.SetPixelData(heights, 0);
            shelter.Apply(false);
            Shader.SetGlobalTexture(shelterId, shelter);
            Shader.SetGlobalVector(shelterMap, new Vector4(1f / Shelters, 0f, 0f, 0f));

            Mesh view = new Mesh { name = "iiMenu_View", vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) }, triangles = new[] { 0, 2, 1, 0, 3, 2 } };
            OwnedAssets.Track(root.gameObject, view);
            veil = Renderer("Veil", root, view, veilMaterial = Make("DisasterVeil"), true);
            Mesh dome = Dome();
            OwnedAssets.Track(root.gameObject, dome);
            sky = Renderer("Sky", root, dome, skyMaterial = Make("DisasterSky"));
            mix = Renderer("Mix", root, view, Make("DisasterMix"), true);
            veil.enabled = sky.enabled = mix.enabled = false;

            dropMesh = Quads(Drops);
            OwnedAssets.Track(root.gameObject, dropMesh);
            // Color and strength, then width, length in seconds of falling or 0 for round, sway, and how much bigger the biggest are
            falls[0] = Make("Rain", new Vector3(26f, 15f, 26f), new Color(0.8f, 0.86f, 0.94f, 0.55f), new Vector4(0.006f, 0.05f, 0f, 1.8f));
            falls[1] = Make("Splashes", new Vector3(20f, 1f, 20f), new Color(0.85f, 0.9f, 0.97f, 0.5f), new Vector4(0.035f, 0f, 0f, 2f), true);
            falls[2] = Make("Snow", new Vector3(20f, 12f, 20f), new Color(0.98f, 0.99f, 1f, 0.92f), new Vector4(0.011f, 0f, 0.09f, 2.4f));
            falls[3] = Make("Sand", new Vector3(18f, 8f, 18f), new Color(0.86f, 0.62f, 0.38f, 0.75f), new Vector4(0.005f, 0.011f, 0.06f, 2.2f));
            falls[4] = Make("Ash", new Vector3(20f, 12f, 20f), new Color(0.42f, 0.41f, 0.41f, 0.9f), new Vector4(0.012f, 0f, 0.12f, 3f));
            falls[5] = Make("Hail", new Vector3(18f, 12f, 18f), new Color(0.95f, 0.97f, 1f, 0.95f), new Vector4(0.011f, 0.004f, 0f, 2.6f));
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
            Mood.Clear();
            Send();
        }

        private static Fall Make(string name, Vector3 size, Color color, Vector4 form, bool ground = false)
        {
            Fall fall = new Fall { size = size, material = Make("DisasterFall") };
            fall.renderer = Renderer(name, root, dropMesh, fall.material, true);
            fall.renderer.enabled = false;
            fall.material.SetVector(box, new Vector4(size.x, size.y, size.z, ground ? 1f : 0f));
            fall.material.SetVector(shape, form);
            fall.material.SetVector(tint, color.linear);
            return fall;
        }

        /// <summary>A lot of quads for shaders that place each one by its own random numbers in the first uv. The last number is also its order, so a part of them can be turned off.</summary>
        public static Mesh Quads(int count)
        {
            System.Random random = new System.Random(5);
            Vector3[] points = new Vector3[count * 4];
            Vector4[] seeds = new Vector4[count * 4];
            int[] triangles = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                Vector4 seed = new Vector4((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble(), (i + 0.5f) / count);
                for (int corner = 0; corner < 4; corner++)
                {
                    points[i * 4 + corner] = new Vector3(corner == 0 || corner == 3 ? -1f : 1f, corner < 2 ? -1f : 1f);
                    seeds[i * 4 + corner] = seed;
                }
                int at = i * 6, first = i * 4;
                (triangles[at], triangles[at + 1], triangles[at + 2], triangles[at + 3], triangles[at + 4], triangles[at + 5]) = (first, first + 2, first + 1, first, first + 3, first + 2);
            }
            Mesh mesh = new Mesh { name = "iiMenu_Quads", vertices = points, indexFormat = count > 16000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetUVs(0, seeds);
            mesh.SetTriangles(triangles, 0);
            mesh.UploadMeshData(true);
            return mesh;
        }

        private static Mesh Dome()
        {
            const int around = 32, up = 10;
            const float radius = 210f;
            List<Vector3> points = new List<Vector3>();
            List<int> triangles = new List<int>();
            for (int ring = 0; ring <= up; ring++)
                for (int i = 0; i <= around; i++)
                {
                    float tilt = Mathf.Lerp(-0.35f, Mathf.PI * 0.5f, ring / (float)up), turn = i * Mathf.PI * 2f / around;
                    points.Add(new Vector3(Mathf.Cos(tilt) * Mathf.Cos(turn), Mathf.Sin(tilt), Mathf.Cos(tilt) * Mathf.Sin(turn)) * radius);
                    if (ring == up || i == around)
                        continue;
                    int a = ring * (around + 1) + i, b = a + around + 1;
                    triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            Mesh mesh = new Mesh { name = "iiMenu_Dome", vertices = points.ToArray(), triangles = triangles.ToArray() };
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>The light of a lightning bolt on everything. Never more than three in a second, and much weaker with the setting for it on.</summary>
        public static void Flash(Vector3 place, float power)
        {
            if (Time.unscaledTime < flashedAt + 0.34f)
                return;
            flashedAt = Time.unscaledTime;
            flashPlace = place;
            flashPower = Mathf.Clamp(power, 0f, 1.5f);
            flashLeft = 0.45f;
        }

        internal static void Update(float delta)
        {
            if (root == null || !ToyPlayer.Ready)
                return;
            clock = Mathf.Repeat(clock + delta, 3600f);
            flashLeft = Mathf.Max(0f, flashLeft - delta);
            Vector3 head = ToyPlayer.Camera.position;
            Look(head);
            day = Mathf.MoveTowards(day, DayLight(), delta * 0.2f);

            Vector3 wind = DisasterPlayer.Wind;
            wind = new Vector3(wind.x, 0f, wind.z);
            float heavy = Quality == 0 ? 0.35f : Quality == 1 ? 0.65f : 1f;
            Drop(0, Mood.rain, heavy, new Vector3(0f, -9.5f, 0f) + wind * 0.55f, head, delta);
            Drop(1, Mood.rain, heavy * Splashes / Drops, Vector3.zero, head, delta);
            Drop(2, Mood.snow, heavy, new Vector3(0f, -1.3f, 0f) + wind * 0.85f, head, delta);
            Drop(3, Mood.sand, heavy, new Vector3(0f, -0.3f, 0f) + wind, head, delta);
            Drop(4, Mood.ash, heavy * 0.5f, new Vector3(0f, -0.7f, 0f) + wind * 0.8f, head, delta);
            Drop(5, Mood.hail, heavy * 0.35f, new Vector3(0f, -15f, 0f) + wind * 0.3f, head, delta);

            veil.enabled = Mood.dark > 0.003f || Mood.haze > 0.0001f;
            sky.enabled = Mood.sky > 0.003f;
            mix.enabled = small.Count > 0;
            if (sky.enabled)
            {
                sky.transform.position = head;
                cloudsWent += new Vector2(0.0035f, 0.0021f) * (Mood.cloudSpeed * delta);
                cloudsWent = new Vector2(Mathf.Repeat(cloudsWent.x, 10f), Mathf.Repeat(cloudsWent.y, 10f));
                Color dark = Mood.skyDark.linear * day, bright = Mood.skyLight.linear * day;
                skyMaterial.SetVector(skyDark, new Vector4(dark.r, dark.g, dark.b, Mood.sky));
                skyMaterial.SetVector(skyLight, bright);
                skyMaterial.SetVector(skyMove, new Vector4(cloudsWent.x, cloudsWent.y, Mood.cloudRain, Mood.cloudTurn));
                skyMaterial.SetVector(skySpot, Mood.cloudSpot);
            }
            Send();
        }

        // How bright the map is now. The storm has to be as dark as the rest of the night
        internal static float DayLight()
        {
            string time = BetterDayNightManager.instance != null ? BetterDayNightManager.instance.currentTimeOfDay ?? "" : "";
            bool Is(string part) => time.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0;
            return Is("night") ? 0.42f : Is("dawn") || Is("dusk") || Is("evening") || Is("sunset") || Is("sunrise") ? 0.6f : 1f;
        }

        private static void Send()
        {
            Color fog = Mood.hazeColor.linear * day, shine = Mood.light.linear * (Mathf.Lerp(1f, 0.42f, Mood.dark) * day);
            Shader.SetGlobalVector(haze, new Vector4(fog.r, fog.g, fog.b, Mood.haze));
            Shader.SetGlobalVector(light, new Vector4(shine.r, shine.g, shine.b, Mood.dark));
            Shader.SetGlobalVector(sun, new Vector3(0.55f, 0.62f, -0.56f));
            // Two beats, like the real thing
            float left = flashLeft / 0.45f, power = left <= 0f ? 0f : flashPower * Mathf.Max(Mathf.Clamp01((left - 0.78f) * 4.5f), Mathf.Pow(Mathf.Clamp01(left / 0.72f), 1.6f) * (left < 0.72f ? 0.85f : 0f));
            Shader.SetGlobalVector(flash, new Vector4(flashPlace.x, flashPlace.y, flashPlace.z, power * (NoFlash ? 0.06f : 1f)));
            Shader.SetGlobalFloat(clockId, clock);
        }

        private static void Drop(int which, float amount, float most, Vector3 falling, Vector3 head, float delta)
        {
            Fall fall = falls[which];
            fall.amount = Mathf.MoveTowards(fall.amount, Mathf.Clamp01(amount), delta * 0.6f);
            fall.renderer.enabled = fall.amount > 0.01f;
            if (!fall.renderer.enabled)
                return;
            fall.speed = Vector3.Lerp(fall.speed, falling, 1f - Mathf.Exp(-delta * 1.5f));
            fall.went += fall.speed * delta;
            // Only so the numbers stay small
            fall.went = new Vector3(Mathf.Repeat(fall.went.x, fall.size.x * 1000f), Mathf.Repeat(fall.went.y, fall.size.y * 1000f), Mathf.Repeat(fall.went.z, fall.size.z * 1000f));
            Vector3 middle = head + Vector3.up * (which == 3 ? 0f : fall.size.y * 0.15f);
            fall.material.SetVector(center, new Vector4(middle.x, middle.y, middle.z, Mathf.Lerp(0.15f, 1f, fall.amount) * most));
            fall.material.SetVector(went, fall.went);
            fall.material.SetVector(speed, fall.speed);
        }

        // Finds out what is under a roof. Only spots that are new around you, and now and then the others
        private static void Look(Vector3 head)
        {
            if (Mood.rain + Mood.snow + Mood.sand + Mood.ash + Mood.hail <= 0f)
                return;
            int left = RaysEachFrame, cornerX = Mathf.CeilToInt(head.x - Shelters * 0.5f - 0.5f), cornerZ = Mathf.CeilToInt(head.z - Shelters * 0.5f - 0.5f);
            int In(int cell, int corner) => corner + ((cell - corner) % Shelters + Shelters) % Shelters;
            for (int i = 0; i < LooksEachFrame && left > 0; i++)
            {
                int spot = nextLook, x = In(spot % Shelters, cornerX), z = In(spot / Shelters, cornerZ), place = x * 65536 + z;
                nextLook = (nextLook + 1) % heights.Length;
                if (nextLook == 0)
                    looksDone++;
                if (looked[spot] == place && (spot + looksDone) % 128 != 0)
                    continue;
                looked[spot] = place;
                left--;
                heights[spot] = Physics.Raycast(new Vector3(x + 0.5f, head.y + 25f, z + 0.5f), Vector3.down, out RaycastHit hit, 70f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? hit.point.y : -1000f;
            }
            if (left == RaysEachFrame)
                return;
            shelter.SetPixelData(heights, 0);
            shelter.Apply(false);
        }

        private static void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            XRSettings.StereoRenderingMode mode = XRSettings.stereoRenderingMode;
            bool instanced = camera.stereoEnabled && mode == XRSettings.StereoRenderingMode.SinglePassInstanced, multiview = camera.stereoEnabled && mode == XRSettings.StereoRenderingMode.SinglePassMultiview;
            camera.TryGetComponent(out UniversalAdditionalCameraData data);
            bool depth = data != null && camera.cameraType == CameraType.Game && data.renderType == CameraRenderType.Base && !LightingPass.plainCameras.Contains(camera);
            if (depth)
                data.scriptableRenderer.EnqueuePass(depthPass ??= new DepthPass());
            Shader.SetGlobalFloat(hasDepth, depth ? 1f : 0f);
            if (drawn == (instanced, multiview, depth))
                return;
            drawn = (instanced, multiview, depth);
            foreach (Material material in materials)
                Adapt(material, false);
            foreach (Material material in throughMap)
                Adapt(material, true);
        }

        private static void Adapt(Material material, bool through)
        {
            CoreUtils.SetKeyword(material, "IIMENU_STEREO_INSTANCING", drawn.instanced);
            CoreUtils.SetKeyword(material, "IIMENU_STEREO_MULTIVIEW", drawn.multiview);
            if (!through)
                return;
            material.SetFloat(zTest, (float)(drawn.depth ? CompareFunction.Always : CompareFunction.LessEqual));
            material.SetFloat(cull, (float)(drawn.depth ? CullMode.Front : CullMode.Back));
        }

        // The game only copies the depth after everything see-through is drawn, unless a pass before that asks for it
        private sealed class DepthPass : ScriptableRenderPass
        {
            public DepthPass()
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            private sealed class Data
            {
                public RendererListHandle clouds;
                public Vector4 half;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                if (small.Count == 0)
                    return;
                UniversalRenderingData rendering = frame.Get<UniversalRenderingData>();
                UniversalCameraData camera = frame.Get<UniversalCameraData>();
                RenderTextureDescriptor form = camera.cameraTargetDescriptor;
                using IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Disaster Clouds", out Data data);
                data.half = new Vector4(0.5f / form.width, 0.5f / form.height);
                form.width = (form.width + 1) / 2;
                form.height = (form.height + 1) / 2;
                form.msaaSamples = 1;
                form.depthStencilFormat = GraphicsFormat.None;
                form.graphicsFormat = GraphicsFormat.R16G16B16A16_SFloat;
                TextureHandle target = UniversalRenderer.CreateRenderGraphTexture(graph, form, "_DisSmallMap", true);
                data.clouds = graph.CreateRendererList(new RendererListParams(rendering.cullResults, RenderingUtils.CreateDrawingSettings(smallPass, rendering, camera, frame.Get<UniversalLightData>(), SortingCriteria.CommonTransparent), new FilteringSettings(RenderQueueRange.transparent)));
                builder.UseRendererList(data.clouds);
                builder.UseAllGlobalTextures(true);
                builder.SetRenderAttachment(target, 0);
                builder.SetGlobalTextureAfterPass(target, smallMap);
                builder.AllowPassCulling(false);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc((Data pass, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalVector(smallId, pass.half);
                    context.cmd.DrawRendererList(pass.clouds);
                    context.cmd.SetGlobalVector(smallId, Vector4.zero);
                });
            }
        }

        internal static void Free()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            foreach (Material material in materials)
                if (material != null)
                    Object.Destroy(material);
            materials.Clear();
            throughMap.Clear();
            small.Clear();
            solid = null;
            if (shelter != null)
                Object.Destroy(shelter);
            shelter = null;
            root = null;
            nextLook = looksDone = 0;
            flashLeft = 0f;
            Mood.Clear();
            bundle = null;
            AssetBundleLoader.Unload(AssetBundleLoader.PathFor(Bundle));
        }
    }

    /// <summary>Soft clouds of dust, smoke, steam or spray. One of these is one draw call, so use it for everything that looks alike.</summary>
    public sealed class DisasterSmoke
    {
        private readonly ParticleSystem system;
        private readonly Material material;

        /// <summary>Most is how many there are at once. Drag slows them down, lift is how fast they start to rise, grow is how much bigger they get.</summary>
        public DisasterSmoke(Transform parent, int most, float drag = 1f, float lift = 0f, float grow = 2.2f, float soft = 1f, float glow = 0f, bool spray = false)
        {
            GameObject holder = new GameObject("Smoke");
            holder.transform.SetParent(parent, false);
            system = holder.AddComponent<ParticleSystem>();
            system.Stop();
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            main.playOnAwake = false;
            main.gravityModifier = -lift / 9.81f;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule form = system.shape;
            form.enabled = false;
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.75f, 0.5f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            ParticleSystem.SizeOverLifetimeModule growth = system.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(grow, new AnimationCurve(new Keyframe(0f, 1f / grow, 0f, 2f), new Keyframe(1f, 1f, 0.2f, 0f)));
            ParticleSystem.LimitVelocityOverLifetimeModule slow = system.limitVelocityOverLifetime;
            slow.enabled = drag > 0f;
            slow.drag = drag;
            slow.limit = 200f;
            ParticleSystem.TextureSheetAnimationModule pictures = system.textureSheetAnimation;
            pictures.enabled = true;
            pictures.numTilesX = pictures.numTilesY = 2;
            pictures.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            pictures.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            ParticleSystemRenderer renderer = holder.GetComponent<ParticleSystemRenderer>();
            material = DisasterFx.Make("DisasterSmoke");
            material.SetTexture("_Puffs", DisasterFx.Asset<Texture2D>("DisasterPuffs"));
            material.SetFloat("_Soft", soft);
            material.SetFloat("_Glow", glow);
            material.SetFloat("_Spray", spray ? 1f : 0f);
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.maxParticleSize = 8f;
            renderer.sortMode = ParticleSystemSortMode.Distance;
        }

        public void Puff(Vector3 place, Vector3 velocity, Color color, float size, float seconds) =>
            system.Emit(new ParticleSystem.EmitParams { position = place, velocity = velocity, startColor = color, startSize = size, startLifetime = seconds, rotation = Random.Range(-30f, 30f), angularVelocity = Random.Range(-12f, 12f) }, 1);

        /// <summary>A burst of them in every direction.</summary>
        public void Burst(Vector3 place, int count, float speed, Color color, float size, float seconds, float up = 0.5f)
        {
            for (int i = 0; i < count; i++)
                Puff(place, (Random.insideUnitSphere + Vector3.up * up) * (speed * Random.Range(0.4f, 1f)), color, size * Random.Range(0.6f, 1.3f), seconds * Random.Range(0.6f, 1.2f));
        }

        public void End()
        {
            DisasterFx.Forget(material);
            if (system != null)
                Object.Destroy(system.gameObject);
        }
    }
}
