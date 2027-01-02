/*
 * ii's Stupid Menu  Modules/Classes/Lighting/LightingPass.cs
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

using iiMenu.Modules.Classes.Textures;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace iiMenu.Modules.Classes.Lighting
{
    public sealed class LightingPass : ScriptableRendererFeature
    {
        public struct EmissiveDraw
        {
            public Renderer Renderer;
            public int Submesh;
        }

        private static class Pass
        {
            public const int Composite = 0;
            public const int Occlusion = 2;
            public const int Volume = 4;
            public const int BlurOcclusion = 6;
            public const int BloomPrefilter = 10;
            public const int BloomDown = 12;
            public const int BloomUp = 14;
            public const int EmissiveMask = 16;
            public const int Sky = 18;
            public const int SparklePick = 20;
            public const int Sparkle = 22;
            public const int BlurBoth = 27;
            public const int SparkleTile = 29;
            public const int CloudLayer = 31;
            public const int SmallDepth = 33;
            public const int Bounce = 35;
            public const int Defocus = 37;
            public const int Weather = 39;
            public const int Relief = 41;
            public const int Flare = 43;
            public const int NearPlayers = 45;
            public const int Plain = 47;
            public const int WaterSpray = 52;
            public const int Dry = 55;
            public const int Fast = 57;
            public const int Bare = 59;
            public const int PlainWeather = 61;
        }

        public const int PassBakedEdges = 24;
        public const int PassBakedSmooth = 25;
        public const int PassRipple = 26;
        public const int PassWaterNoise = 50;
        public const int PassWaterFlow = 51;
        public const int PassWaterWaves = 54;

        private const int BloomLevels = 5;

        // Numbers from LightingDriver.SecretNames that need more than one pass
        private static class Secret
        {
            public const int Notch = 1, Art = 3, Blobs2 = 5, Ntsc = 11, Phosphor = 13, Bits = 16, Green = 18, Blur = 19, Blobs = 21, Creeper = 23, Spider = 24;
        }

        public const int ViewDesktop = 0;
        public const int ViewVR = 1;
        public const int ViewCombined = 2;

        public Material material;
        public int viewMode = ViewCombined;
        public bool composite;
        public bool slippery, wet, weather; // effects that only change the picture where there is something for them
        public bool waterNear, mirrorFloor, falling;
        public int secret; // 0 is none
        public int secretPass;
        public bool occlusion;
        public bool volume;
        public bool bloom;
        public bool emissiveMask;
        public bool motionBlur;
        public bool sparkle;
        public bool smallSparkle;
        public bool ownWater;
        public bool waterSeen; // some water is in view of the camera being drawn
        public bool reflecting; // something that reflects was in view since this was last set to false
        public int sprayDrops; // 0 without water particles
        public bool playerMask;
        public bool sky;
        public bool pictureSky;
        public int divisor = 2;
        public bool excludeOverlay;
        public float skyRate; // how often a second the clouds are drawn again in VR, 0 is every frame
        public LightingSkyMap skyMap;
        public int reusePass = -1;
        public float effectRate; // how often a second ambient occlusion, fog, rays and bounced light are drawn again, 0 is every frame
        private readonly Dictionary<long, LightingHistory> histories = new Dictionary<long, LightingHistory>();
        public Camera planarCamera;
        public Camera probeCamera;
        // Small map cameras that look fine without the effects
        public static readonly HashSet<Camera> plainCameras = new HashSet<Camera>();
        public static readonly HashSet<Camera> skyCameras = new HashSet<Camera>();

        public readonly List<EmissiveDraw> emissive = new List<EmissiveDraw>();
        public readonly List<EmissiveDraw> players = new List<EmissiveDraw>();
        public readonly List<EmissiveDraw> water = new List<EmissiveDraw>();
        public struct GlossDraw
        {
            public Mesh Mesh;
            public Matrix4x4 Matrix;
            public int Submesh;
            public float Gloss;
            public Bounds Bounds;
        }

        public readonly List<GlossDraw> gloss = new List<GlossDraw>();
        public readonly HashSet<Camera> viewed = new HashSet<Camera>();

        private EffectsPass effectsPass;
        private SkyPass skyPass;
        private SecretPass secretEffect;
        private OverlayPass overlayPass;

        public override void Create()
        {
            effectsPass = new EffectsPass(this);
            skyPass = new SkyPass(this);
            secretEffect = new SecretPass(this);
            overlayPass = new OverlayPass();
        }

        public bool Covers(Camera camera) =>
            (camera.targetTexture == null || camera.stereoEnabled || camera == Camera.main) &&
            (viewMode == ViewCombined || (viewMode == ViewVR) == camera.stereoEnabled);

        private bool Effects => composite || slippery && (excludeOverlay || gloss.Count > 0) || wet && (excludeOverlay || waterNear || mirrorFloor) || weather && (excludeOverlay || falling);

        /// <summary>Takes this out of the renderer while it has nothing to draw. Only being in there can already cost a copy of the picture.</summary>
        public void Rest()
        {
            bool needed = Effects || sky || secret > 0;
            if (needed == isActive) return;
            if (!needed)
                ShowHidden();
            SetActive(needed);
        }

        private void ShowHidden()
        {
            foreach (object draw in hidden.Keys.ToArray())
                SetHidden(draw, false);
        }

        private static MaterialPropertyBlock fillBlock;

        // Runs one of the shader's plain texture passes, on part of the target if an area is given
        public static void Fill(CommandBuffer cmd, Material material, int pass, RenderTexture target, Rect? area = null)
        {
            fillBlock ??= new MaterialPropertyBlock();
            fillBlock.SetVector(Ids.BlitScaleBias, new Vector4(1f, 1f, 0f, 0f));
            cmd.SetRenderTarget(target);
            if (area.HasValue)
                cmd.EnableScissorRect(area.Value);
            cmd.DrawProcedural(Matrix4x4.identity, material, pass, MeshTopology.Triangles, 3, 1, fillBlock);
            if (area.HasValue)
                cmd.DisableScissorRect();
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            Camera camera = data.cameraData.camera;
            HideOverlay(renderer, false);
            if (material == null || camera.cameraType != CameraType.Game || data.cameraData.renderType != CameraRenderType.Base)
                return;

            if (plainCameras.Contains(camera))
                return;
            if ((planarCamera != null && camera == planarCamera) || (probeCamera != null && camera == probeCamera) || skyCameras.Contains(camera))
            {
                if (sky)
                    renderer.EnqueuePass(skyPass);
                return;
            }

            if (!Covers(camera))
                return;

            viewed.Add(camera);

            if (sky)
                renderer.EnqueuePass(skyPass);
            bool effects = Effects;
            if (effects)
                renderer.EnqueuePass(effectsPass);
            if (secret > 0)
                renderer.EnqueuePass(secretEffect);
            if ((effects || secret > 0) && excludeOverlay && HideOverlay(renderer, true))
                renderer.EnqueuePass(overlayPass);
        }

        // Transparent FX holds no objects of the game but every camera draws it. The menu's buttons use Ignore Raycast,
        // and First Person Only holds the menu's text when it is hidden from the camera.
        public const int OverlayLayer = 1;
        public const int OverlayMask = (1 << OverlayLayer) | (1 << 2) | (1 << 19);

        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly FieldInfo[] drawPasses = new[] { "m_DepthPrepass", "m_DepthNormalPrepass", "m_RenderOpaqueForwardOnlyPass",
            "m_RenderOpaqueForwardPass", "m_RenderOpaqueForwardWithRenderingLayersPass", "m_RenderTransparentForwardPass" }
            .Select(name => typeof(UniversalRenderer).GetField(name, Private)).Where(field => field != null).ToArray();

        private readonly Dictionary<object, int> hidden = new Dictionary<object, int>();

        // Takes the overlay layers out of the normal draw passes, so they can be drawn after the effects instead
        private bool HideOverlay(ScriptableRenderer renderer, bool hide)
        {
            if (!hide && hidden.Count == 0)
                return true;

            bool any = false;
            foreach (FieldInfo field in drawPasses)
            {
                object draw = renderer is UniversalRenderer ? field.GetValue(renderer) : null;
                if (draw == null || hidden.ContainsKey(draw) == hide)
                    continue;

                any |= SetHidden(draw, hide);
            }
            return any;
        }

        private static readonly Dictionary<System.Type, FieldInfo> filterFields = new Dictionary<System.Type, FieldInfo>();

        private bool SetHidden(object draw, bool hide)
        {
            if (!filterFields.TryGetValue(draw.GetType(), out FieldInfo settings))
            {
                for (System.Type type = draw.GetType(); type != null && settings == null; type = type.BaseType)
                    settings = type.GetField("m_FilteringSettings", Private);
                filterFields[draw.GetType()] = settings;
            }
            if (settings == null)
                return false;

            FilteringSettings filter = (FilteringSettings)settings.GetValue(draw);
            if (hide)
            {
                hidden[draw] = filter.layerMask;
                filter.layerMask &= ~OverlayMask;
            }
            else
            {
                filter.layerMask = hidden[draw];
                hidden.Remove(draw);
            }
            settings.SetValue(draw, filter);
            return true;
        }

        protected override void Dispose(bool disposing)
        {
            ShowHidden();
            skyMap?.Dispose();
            skyMap = null;
            ClearHistories();
        }

        /// <summary>Frees the kept results, so everything gets drawn again.</summary>
        public void ClearHistories()
        {
            foreach (LightingHistory history in histories.Values)
                history.Dispose();
            histories.Clear();
        }

        private static long Key(UniversalCameraData camera) =>
            ((long)camera.camera.GetInstanceID() << 2) | (uint)(camera.xr != null && camera.xr.enabled ? camera.xr.multipassId + 1 : 0);

        private LightingHistory History(UniversalCameraData camera)
        {
            long key = Key(camera);
            if (histories.TryGetValue(key, out LightingHistory history))
                return history;

            foreach (long old in histories.Where(pair => pair.Value.LastFrame < Time.frameCount - 60).Select(pair => pair.Key).ToArray())
            {
                histories[old].Dispose();
                histories.Remove(old);
            }
            return histories[key] = new LightingHistory();
        }

        private sealed class OverlayPass : ScriptableRenderPass
        {
            private static readonly List<ShaderTagId> tags = new List<ShaderTagId>
            {
                new ShaderTagId("SRPDefaultUnlit"), new ShaderTagId("UniversalForward"), new ShaderTagId("UniversalForwardOnly")
            };

            private sealed class Data
            {
                public RendererListHandle Opaque;
                public RendererListHandle Transparent;
            }

            public OverlayPass() => renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                UniversalResourceData resources = frame.Get<UniversalResourceData>();
                UniversalRenderingData rendering = frame.Get<UniversalRenderingData>();
                UniversalCameraData camera = frame.Get<UniversalCameraData>();
                UniversalLightData light = frame.Get<UniversalLightData>();

                RendererListHandle List(RenderQueueRange range, SortingCriteria sorting) => graph.CreateRendererList(new RendererListParams(rendering.cullResults,
                    RenderingUtils.CreateDrawingSettings(tags, rendering, camera, light, sorting), new FilteringSettings(range, OverlayMask)));

                using IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Lighting Overlay", out Data data);
                data.Opaque = List(RenderQueueRange.opaque, camera.defaultOpaqueSortFlags);
                data.Transparent = List(RenderQueueRange.transparent, SortingCriteria.CommonTransparent);
                builder.UseRendererList(data.Opaque);
                builder.UseRendererList(data.Transparent);
                builder.SetRenderAttachment(resources.activeColorTexture, 0);
                builder.SetRenderAttachmentDepth(resources.activeDepthTexture);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc((Data pass, RasterGraphContext context) =>
                {
                    context.cmd.DrawRendererList(pass.Opaque);
                    context.cmd.DrawRendererList(pass.Transparent);
                });
            }
        }

        private static void Draw(CommandBuffer cmd, Material material, int pass, bool stereo, RTHandle source, RTHandle target, MaterialPropertyBlock block, bool clear = false)
        {
            block.Clear();
            block.SetVector(Ids.BlitScaleBias, new Vector4(1f, 1f, 0f, 0f));
            if (source != null)
                block.SetTexture(Ids.BlitTexture, source);

            CoreUtils.SetRenderTarget(cmd, target, clear ? ClearFlag.Color : ClearFlag.None, Color.clear);
            cmd.DrawProcedural(Matrix4x4.identity, material, pass + (stereo ? 1 : 0), MeshTopology.Triangles, 3, 1, block);
        }

        private static class Ids
        {
            public static readonly int BlitTexture = Shader.PropertyToID("_BlitTexture");
            public static readonly int BlitScaleBias = Shader.PropertyToID("_BlitScaleBias");
            public static readonly int HalfTexel = Shader.PropertyToID("_HalfTexel");
            public static readonly int SourceTexel = Shader.PropertyToID("_SourceTexel");
            public static readonly int BounceTexel = Shader.PropertyToID("_BounceTexel");
            public static readonly int ReliefTexel = Shader.PropertyToID("_ReliefTexel");
            public static readonly int SmallDepth = Shader.PropertyToID("_LightingDepth");
            public static readonly int BounceTex = Shader.PropertyToID("_LightingBounce");
            public static readonly int DefocusTex = Shader.PropertyToID("_LightingDefocus");
            public static readonly int WeatherTex = Shader.PropertyToID("_LightingWeather");
            public static readonly int ReliefTex = Shader.PropertyToID("_LightingRelief");
            public static readonly int FlareTex = Shader.PropertyToID("_LightingFlare");
            public static readonly int BounceAmount = Shader.PropertyToID("_Bounce");
            public static readonly int BlurAmount = Shader.PropertyToID("_Blur");
            public static readonly int RainAmount = Shader.PropertyToID("_Rain");
            public static readonly int SnowAmount = Shader.PropertyToID("_Snow");
            public static readonly int ReliefAmount = Shader.PropertyToID("_NormalMap");
            public static readonly int RoughnessAmount = Shader.PropertyToID("_RoughnessMap");
            public static readonly int FlareAmount = Shader.PropertyToID("_Flare");
            public static readonly int PlayerShadow = Shader.PropertyToID("_LightingPlayerShadow");
            public static readonly int PlayerLight = Shader.PropertyToID("_LightingPlayerLight");
            public static readonly int Split = Shader.PropertyToID("_Split");
            public static readonly int Quality = Shader.PropertyToID("_Quality");
            public static readonly int Planar = Shader.PropertyToID("_Planar");
            public static readonly int[] Extras = new[] { "_LensRain", "_MotionBlur", "_NormalMap", "_RoughnessMap",
                "_Sharpness", "_MapSaturation", "_ToneMap", "_PlanarFloor", "_Reflection" }.Select(Shader.PropertyToID).ToArray();
            public static readonly int Occlusion = Shader.PropertyToID("_LightingOcclusion");
            public static readonly int Volume = Shader.PropertyToID("_LightingVolume");
            public static readonly int Bloom = Shader.PropertyToID("_LightingBloom");
            public static readonly int Emissive = Shader.PropertyToID("_LightingEmissive");
            public static readonly int Players = Shader.PropertyToID("_LightingPlayers");
            public static readonly int Gloss = Shader.PropertyToID("_LightingGloss");
            public static readonly int Sparkle = Shader.PropertyToID("_LightingSparkle");
            public static readonly int Water = Shader.PropertyToID("_LightingWater");
            public static readonly int SparkleTile = Shader.PropertyToID("_SparkleTile");
            public static readonly int UseSparkleTile = Shader.PropertyToID("_UseSparkleTile");
            public static readonly int Tile = Shader.PropertyToID("_Tile");
            public static readonly int CloudTex = Shader.PropertyToID("_CloudTex");
            public static readonly int SkyMap = Shader.PropertyToID("_SkyMap");
            public static readonly int UseCloudTex = Shader.PropertyToID("_UseCloudTex");
            public static readonly int BlurStep = Shader.PropertyToID("_BlurStep");
            public static readonly int UseWater = Shader.PropertyToID("_UseWater");
            public static readonly int UseReal = Shader.PropertyToID("_UseReal");
            public static readonly int Reflection = Shader.PropertyToID("_Reflection");
            public static readonly int UseGloss = Shader.PropertyToID("_UseGloss");
            public static readonly int MaskValue = Shader.PropertyToID("_MaskValue");
            public static readonly int MaskExact = Shader.PropertyToID("_MaskExact");
            public static readonly int CurrentVP = Shader.PropertyToID("_CurrentVP");
            public static readonly int PreviousVP = Shader.PropertyToID("_PreviousVP");
            public static readonly int ShadowStrength = Shader.PropertyToID("_ShadowStrength");
            public static readonly int Rim = Shader.PropertyToID("_Rim");
            public static readonly int Subsurface = Shader.PropertyToID("_Sss");
            public static readonly int SecretStep = Shader.PropertyToID("_SecretStep");
            public static readonly int SecretTex = Shader.PropertyToID("_SecretTex");
            public static readonly int SecretGlow = Shader.PropertyToID("_SecretGlow");
        }

        private sealed class SkyPass : ScriptableRenderPass
        {
            private readonly LightingPass owner;
            private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            private readonly BaseRenderFunc<Data, UnsafeGraphContext> render;

            private sealed class Data
            {
                public TextureHandle Color;
                public TextureHandle Clouds;
                public Vector2Int CloudSize;
                public bool Stereo;
                public bool UseClouds;
                public bool UseMap;
            }

            public SkyPass(LightingPass owner)
            {
                this.owner = owner;
                render = (pass, context) => Render(CommandBufferHelpers.GetNativeCommandBuffer(context.cmd), pass);
                renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                UniversalResourceData resources = frame.Get<UniversalResourceData>();
                UniversalCameraData camera = frame.Get<UniversalCameraData>();

                using IUnsafeRenderGraphBuilder builder = graph.AddUnsafePass("Lighting Sky", out Data data);
                data.Color = resources.activeColorTexture;
                data.Stereo = camera.xr != null && camera.xr.singlePassEnabled;

                builder.UseTexture(data.Color, AccessFlags.ReadWrite);
                if (resources.cameraDepthTexture.IsValid())
                    builder.UseTexture(resources.cameraDepthTexture);

                data.UseMap = data.Stereo && owner.skyRate > 0f && !owner.pictureSky;
                if (data.UseMap)
                {
                    owner.skyMap ??= new LightingSkyMap();
                    owner.skyMap.Pick(camera.GetProjectionMatrix() * camera.GetViewMatrix(), camera.GetProjectionMatrix(1) * camera.GetViewMatrix(1),
                        Time.unscaledTime, Time.unscaledDeltaTime, owner.skyRate);
                }

                // The clouds are soft enough for fewer pixels. Stars, sun and moon always get all of them.
                data.UseClouds = camera.camera != owner.probeCamera && !owner.pictureSky && !data.UseMap;
                if (data.UseClouds)
                {
                    RenderTextureDescriptor descriptor = camera.cameraTargetDescriptor;
                    descriptor.msaaSamples = 1;
                    descriptor.bindMS = false;
                    descriptor.depthStencilFormat = GraphicsFormat.None;
                    descriptor.useMipMap = false;
                    descriptor.graphicsFormat = GraphicsFormat.R16G16B16A16_SFloat;
                    descriptor.width = Mathf.Max(1, descriptor.width / owner.divisor);
                    descriptor.height = Mathf.Max(1, descriptor.height / owner.divisor);
                    data.CloudSize = new Vector2Int(descriptor.width, descriptor.height);
                    data.Clouds = UniversalRenderer.CreateRenderGraphTexture(graph, descriptor, "_LightingClouds", false, FilterMode.Bilinear);
                    builder.UseTexture(data.Clouds, AccessFlags.ReadWrite);
                }

                builder.AllowPassCulling(false);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(render);
            }

            private void Render(CommandBuffer cmd, Data data)
            {
                cmd.SetGlobalFloat(Ids.UseCloudTex, data.UseMap ? 2f : data.UseClouds ? 1f : 0f);
                if (data.UseMap)
                {
                    owner.skyMap.Draw(cmd, owner.material);
                    cmd.SetGlobalTexture(Ids.SkyMap, owner.skyMap.Texture);
                }
                if (data.UseClouds)
                {
                    cmd.SetGlobalVector(Ids.SourceTexel, new Vector4(1f / data.CloudSize.x, 1f / data.CloudSize.y, data.CloudSize.x, data.CloudSize.y));
                    Draw(cmd, owner.material, Pass.CloudLayer, data.Stereo, null, data.Clouds, block);
                    cmd.SetGlobalTexture(Ids.CloudTex, data.Clouds);
                }
                Draw(cmd, owner.material, Pass.Sky, data.Stereo, null, data.Color, block);
            }
        }

        private sealed class EffectsPass : ScriptableRenderPass
        {
            private readonly LightingPass owner;
            private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            private readonly RenderTargetIdentifier[] targets = new RenderTargetIdentifier[2];
            private readonly BaseRenderFunc<Data, UnsafeGraphContext> render;
            private static readonly string[] bloomNames = Enumerable.Range(0, BloomLevels).Select(i => "_LightingBloomLevel" + i).ToArray();
            private readonly Dictionary<long, Matrix4x4[]> history = new Dictionary<long, Matrix4x4[]>();

            private sealed class Data
            {
                public TextureHandle Color;
                public TextureHandle Source;
                public TextureHandle Target;
                public TextureHandle SmallDepth;
                public TextureHandle Bounce;
                public TextureHandle Defocus;
                public TextureHandle Weather;
                public TextureHandle Relief;
                public TextureHandle Flare;
                public TextureHandle PlayerShadow;
                public TextureHandle PlayerLight;
                public TextureHandle Occlusion;
                public TextureHandle OcclusionBlurred;
                public TextureHandle Volume;
                public TextureHandle VolumeBlurred;
                public TextureHandle Emissive;
                public TextureHandle Players;
                public TextureHandle Gloss;
                public TextureHandle Water;
                public TextureHandle SparklePick;
                public TextureHandle SparkleCells;
                public TextureHandle SparkleTile;
                public Vector2Int Cells;
                public TextureHandle Sparkle;
                public readonly TextureHandle[] Bloom = new TextureHandle[BloomLevels];
                public readonly Vector2Int[] BloomSize = new Vector2Int[BloomLevels];
                public readonly Matrix4x4[] Current = new Matrix4x4[2];
                public readonly Matrix4x4[] Previous = new Matrix4x4[2];
                public readonly List<GlossDraw> Shiny = new List<GlossDraw>();
                public Vector2Int Size;
                public Vector2Int Half;
                public Vector2Int Middle;
                public Vector2Int Quarter;
                public bool Stereo;
                public bool Copy;
                public bool UseOcclusion;
                public bool UseBounce;
                public bool UseDefocus;
                public bool UseWeather;
                public bool UseRelief;
                public bool UseFlare;
                public bool UseNear;
                public int Composite;
                public int Split; // water (1) and shiny surfaces (2) that are drawn on their own
                public bool UseVolume;
                public bool UseBloom;
                public bool UseEmissive;
                public bool UsePlayers;
                public bool UseGloss;
                public bool UseReal;
                public RendererListHandle Real;
                public bool UseWater;
                public int SprayDrops;
                public bool UseSparkle;
                public LightingHistory History;
                public int ReusePass;
            }

            private static readonly ShaderTagId realNormals = new ShaderTagId("RealNormals");
            private readonly Plane[] leftPlanes = new Plane[6];
            private readonly Plane[] rightPlanes = new Plane[6];

            public EffectsPass(LightingPass owner)
            {
                this.owner = owner;
                render = (pass, context) => Render(CommandBufferHelpers.GetNativeCommandBuffer(context.cmd), pass);
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            private static Vector4 Texel(Vector2Int size) => new Vector4(1f / size.x, 1f / size.y, size.x, size.y);

            public static TextureHandle Texture(RenderGraph graph, RenderTextureDescriptor descriptor, Vector2Int size, GraphicsFormat format, string name)
            {
                descriptor.width = size.x;
                descriptor.height = size.y;
                descriptor.graphicsFormat = format;
                return UniversalRenderer.CreateRenderGraphTexture(graph, descriptor, name, false, FilterMode.Bilinear);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                UniversalResourceData resources = frame.Get<UniversalResourceData>();
                UniversalCameraData camera = frame.Get<UniversalCameraData>();

                RenderTextureDescriptor descriptor = camera.cameraTargetDescriptor;
                descriptor.msaaSamples = 1;
                descriptor.bindMS = false;
                descriptor.depthStencilFormat = GraphicsFormat.None;
                descriptor.useMipMap = false;

                const GraphicsFormat half4 = GraphicsFormat.R16G16B16A16_SFloat;
                const GraphicsFormat light3 = GraphicsFormat.B10G11R11_UFloatPack32;

                using IUnsafeRenderGraphBuilder builder = graph.AddUnsafePass("Lighting Effects", out Data data);
                data.Stereo = camera.xr != null && camera.xr.singlePassEnabled;
                data.UseVolume = owner.volume;
                data.UseOcclusion = owner.occlusion || owner.volume;
                data.UseBloom = owner.bloom;
                data.UseEmissive = owner.bloom && owner.emissiveMask && owner.emissive.Count > 0;
                data.UsePlayers = owner.playerMask;
                FindShiny(camera, data);
                data.UseGloss = data.Shiny.Count > 0;
                data.UseWater = owner.ownWater && owner.waterSeen && owner.water.Count > 0;
                data.SprayDrops = data.UseWater ? owner.sprayDrops : 0;
                data.UseSparkle = owner.sparkle;
                data.UseBounce = owner.material.GetFloat(Ids.BounceAmount) > 0f;
                data.UseDefocus = owner.material.GetFloat(Ids.BlurAmount) > 0f;
                data.UseWeather = owner.material.GetFloat(Ids.RainAmount) > 0f || owner.material.GetFloat(Ids.SnowAmount) > 0f;
                data.UseRelief = owner.material.GetFloat(Ids.ReliefAmount) > 0f;
                // The bumps and shine of Realistic Textures, for the effects that depend on them
                data.UseReal = RealisticTextures.Ready && (data.UseRelief || owner.material.GetFloat(Ids.Reflection) > 0f || owner.material.GetFloat(Ids.RainAmount) > 0f || owner.material.GetFloat(Ids.RoughnessAmount) > 0f);
                data.UseFlare = owner.material.GetFloat(Ids.FlareAmount) > 0f;
                data.UseNear = owner.material.GetFloat(Ids.ShadowStrength) > 0f || owner.material.GetFloat(Ids.Rim) > 0f || owner.material.GetFloat(Ids.Subsurface) > 0f;
                PickComposite(data);
                owner.reflecting |= data.UseGloss || owner.waterSeen;
                data.Size = new Vector2Int(descriptor.width, descriptor.height);
                data.Middle = new Vector2Int(Mathf.Max(1, data.Size.x / 2), Mathf.Max(1, data.Size.y / 2));
                data.Quarter = new Vector2Int(Mathf.Max(1, data.Size.x / 4), Mathf.Max(1, data.Size.y / 4));
                data.Half = new Vector2Int(Mathf.Max(1, descriptor.width / owner.divisor), Mathf.Max(1, descriptor.height / owner.divisor));

                data.Color = resources.activeColorTexture;
                builder.UseTexture(data.Color, AccessFlags.ReadWrite);
                if (resources.cameraDepthTexture.IsValid())
                    builder.UseTexture(resources.cameraDepthTexture);

                TextureHandle spare = Texture(graph, descriptor, data.Size, descriptor.graphicsFormat, "_LightingSource");
                builder.UseTexture(spare, AccessFlags.ReadWrite);

                // The picture is drawn into the spare texture, which then takes the place of the camera's own. That needs no copy.
                data.Copy = resources.isActiveTargetBackBuffer || !camera.resolveFinalTarget || camera.cameraTargetDescriptor.msaaSamples > 1;
                data.Source = data.Copy ? spare : data.Color;
                data.Target = data.Copy ? data.Color : spare;
                if (!data.Copy)
                    resources.cameraColor = spare;

                if (data.UseOcclusion || data.UseBounce)
                {
                    data.SmallDepth = Texture(graph, descriptor, data.Half, GraphicsFormat.R32_SFloat, "_LightingSmallDepth");
                    builder.UseTexture(data.SmallDepth, AccessFlags.ReadWrite);
                }

                if (data.UseBounce)
                {
                    data.Bounce = Texture(graph, descriptor, data.Quarter, half4, "_LightingBounceSmall");
                    builder.UseTexture(data.Bounce, AccessFlags.ReadWrite);
                }

                if (data.UseDefocus)
                {
                    data.Defocus = Texture(graph, descriptor, data.Middle, half4, "_LightingDefocusSmall");
                    builder.UseTexture(data.Defocus, AccessFlags.ReadWrite);
                }

                if (data.UseWeather)
                {
                    data.Weather = Texture(graph, descriptor, data.Middle, GraphicsFormat.R8G8_UNorm, "_LightingWeatherSmall");
                    builder.UseTexture(data.Weather, AccessFlags.ReadWrite);
                }

                if (data.UseReal)
                {
                    data.Real = graph.CreateRendererList(new RendererListParams(frame.Get<UniversalRenderingData>().cullResults,
                        RenderingUtils.CreateDrawingSettings(realNormals, frame.Get<UniversalRenderingData>(), camera, frame.Get<UniversalLightData>(), camera.defaultOpaqueSortFlags),
                        new FilteringSettings(RenderQueueRange.all)));
                    builder.UseRendererList(data.Real);
                }

                if (data.UseRelief || data.UseReal)
                {
                    data.Relief = Texture(graph, descriptor, data.Middle, half4, "_LightingReliefSmall");
                    builder.UseTexture(data.Relief, AccessFlags.ReadWrite);
                }

                if (data.UseFlare)
                {
                    data.Flare = Texture(graph, descriptor, data.Middle, light3, "_LightingFlareSmall");
                    builder.UseTexture(data.Flare, AccessFlags.ReadWrite);
                }

                if (data.UseNear)
                {
                    data.PlayerShadow = Texture(graph, descriptor, data.Half, GraphicsFormat.R8G8B8A8_UNorm, "_LightingPlayerShadowSmall");
                    data.PlayerLight = Texture(graph, descriptor, data.Half, GraphicsFormat.R8_UNorm, "_LightingPlayerLightSmall");
                    builder.UseTexture(data.PlayerShadow, AccessFlags.ReadWrite);
                    builder.UseTexture(data.PlayerLight, AccessFlags.ReadWrite);
                }

                if (data.UseOcclusion)
                {
                    data.Occlusion = Texture(graph, descriptor, data.Half, half4, "_LightingOcclusionRaw");
                    data.OcclusionBlurred = Texture(graph, descriptor, data.Half, half4, "_LightingOcclusionBlurred");
                    builder.UseTexture(data.Occlusion, AccessFlags.ReadWrite);
                    builder.UseTexture(data.OcclusionBlurred, AccessFlags.ReadWrite);
                }

                if (data.UseVolume)
                {
                    data.Volume = Texture(graph, descriptor, data.Half, half4, "_LightingVolumeRaw");
                    data.VolumeBlurred = Texture(graph, descriptor, data.Half, half4, "_LightingVolumeBlurred");
                    builder.UseTexture(data.Volume, AccessFlags.ReadWrite);
                    builder.UseTexture(data.VolumeBlurred, AccessFlags.ReadWrite);
                }

                if (data.UseEmissive)
                {
                    data.Emissive = Texture(graph, descriptor, data.Half, GraphicsFormat.R8_UNorm, "_LightingEmissiveMask");
                    builder.UseTexture(data.Emissive, AccessFlags.ReadWrite);
                }

                if (data.UsePlayers)
                {
                    data.Players = Texture(graph, descriptor, data.Size, GraphicsFormat.R8_UNorm, "_LightingPlayerMask");
                    builder.UseTexture(data.Players, AccessFlags.ReadWrite);
                }

                if (data.UseGloss)
                {
                    data.Gloss = Texture(graph, descriptor, data.Size, GraphicsFormat.R8_UNorm, "_LightingGlossMask");
                    builder.UseTexture(data.Gloss, AccessFlags.ReadWrite);
                }

                if (data.UseWater)
                {
                    data.Water = Texture(graph, descriptor, data.Size, GraphicsFormat.R8_UNorm, "_LightingWaterMask");
                    builder.UseTexture(data.Water, AccessFlags.ReadWrite);
                }

                if (data.UseSparkle)
                {
                    data.SparklePick = Texture(graph, descriptor, data.Quarter, light3, "_LightingSparklePick");
                    data.Sparkle = Texture(graph, descriptor, owner.smallSparkle ? new Vector2Int(Mathf.Max(1, data.Quarter.x / 2), Mathf.Max(1, data.Quarter.y / 2)) : data.Quarter, light3, "_LightingSparkleLines");
                    data.Cells = new Vector2Int((data.Quarter.x + 7) / 8, (data.Quarter.y + 7) / 8);
                    data.SparkleCells = Texture(graph, descriptor, data.Cells, GraphicsFormat.R8_UNorm, "_LightingSparkleCells");
                    data.SparkleTile = Texture(graph, descriptor, new Vector2Int((data.Cells.x + 3) / 4, (data.Cells.y + 3) / 4), GraphicsFormat.R8_UNorm, "_LightingSparkleTile");
                    builder.UseTexture(data.SparkleCells, AccessFlags.ReadWrite);
                    builder.UseTexture(data.SparkleTile, AccessFlags.ReadWrite);
                    builder.UseTexture(data.SparklePick, AccessFlags.ReadWrite);
                    builder.UseTexture(data.Sparkle, AccessFlags.ReadWrite);
                }

                if (data.UseBloom)
                {
                    Vector2Int size = data.Half;
                    for (int i = 0; i < BloomLevels; i++)
                    {
                        data.BloomSize[i] = size;
                        data.Bloom[i] = Texture(graph, descriptor, size, light3, bloomNames[i]);
                        builder.UseTexture(data.Bloom[i], AccessFlags.ReadWrite);
                        size = new Vector2Int(Mathf.Max(1, size.x / 2), Mathf.Max(1, size.y / 2));
                    }
                }

                if (owner.motionBlur)
                    TrackMotion(camera, data);

                data.ReusePass = owner.effectRate > 0f ? owner.reusePass : -1;
                data.History = data.ReusePass >= 0 && (data.UseOcclusion || data.UseBounce) ? owner.History(camera) : null;
                if (data.History != null)
                {
                    if (data.UseOcclusion)
                        data.History.Allocate(LightingHistory.Occlusion, descriptor, data.Half, half4);
                    if (data.UseVolume)
                    {
                        data.History.Allocate(LightingHistory.Volume, descriptor, data.Half, half4);
                        data.History.Allocate(LightingHistory.VolumeDepth, descriptor, data.Half, GraphicsFormat.R32_SFloat);
                    }
                    if (data.UseBounce)
                        data.History.Allocate(LightingHistory.Bounce, descriptor, data.Quarter, half4);
                    data.History.Pick(camera, data.Stereo, owner.effectRate, data.UseOcclusion, data.UseVolume, data.UseBounce);
                }

                builder.AllowPassCulling(false);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(render);
            }

            private void FindShiny(UniversalCameraData camera, Data data)
            {
                data.Shiny.Clear();
                if (owner.gloss.Count == 0)
                    return;

                GeometryUtility.CalculateFrustumPlanes(camera.GetProjectionMatrix() * camera.GetViewMatrix(), leftPlanes);
                if (data.Stereo)
                    GeometryUtility.CalculateFrustumPlanes(camera.GetProjectionMatrix(1) * camera.GetViewMatrix(1), rightPlanes);
                foreach (GlossDraw draw in owner.gloss)
                {
                    if (draw.Mesh != null && (GeometryUtility.TestPlanesAABB(leftPlanes, draw.Bounds) || (data.Stereo && GeometryUtility.TestPlanesAABB(rightPlanes, draw.Bounds))))
                        data.Shiny.Add(draw);
                }
            }

            // Code for effects that are off or out of view slows every pixel down, so the smallest pass that still has everything is used
            private void PickComposite(Data data)
            {
                Material material = owner.material;
                data.Split = 0;
                data.Composite = Pass.Composite;
                foreach (int extra in Ids.Extras)
                {
                    if (material.GetFloat(extra) != 0f)
                        return;
                }

                bool small = !data.UseBounce && !data.UseDefocus;
                bool snowOnly = small && material.GetFloat(Ids.RainAmount) <= 0f && material.GetFloat(Ids.Quality) > 0f;
                bool known = material.passCount > Pass.PlainWeather + 1;
                if (data.UseWeather && !(known && snowOnly))
                {
                    if (known)
                        data.Composite = Pass.PlainWeather;
                    return;
                }

                data.Composite = Pass.Plain;
                // Under water there is no mask that tells where the water is
                if (!known || (!data.UseWater && owner.waterSeen && material.GetFloat(Ids.Planar) > 0f))
                    return;

                data.Split = (data.UseWater ? 1 : 0) + (data.UseGloss ? 2 : 0);
                bool bare = !data.UseOcclusion && !data.UseBloom && !data.UseSparkle && !data.UseFlare;
                data.Composite = !small ? Pass.Dry : bare && !data.UseWeather ? Pass.Bare : Pass.Fast;
            }

            private void TrackMotion(UniversalCameraData camera, Data data)
            {
                int views = data.Stereo ? 2 : 1;
                for (int i = 0; i < 2; i++)
                {
                    int view = Mathf.Min(i, views - 1);
                    data.Current[i] = camera.GetProjectionMatrix(view) * camera.GetViewMatrix(view);
                }

                long key = Key(camera);
                if (!history.TryGetValue(key, out Matrix4x4[] previous))
                {
                    if (history.Count > 16)
                        history.Clear();
                    history[key] = previous = new[] { data.Current[0], data.Current[1] };
                }

                for (int i = 0; i < 2; i++)
                {
                    data.Previous[i] = previous[i];
                    previous[i] = data.Current[i];
                }
            }

            private static void DrawMask(CommandBuffer cmd, Material material, RTHandle target, List<EmissiveDraw> draws, bool stereo)
            {
                CoreUtils.SetRenderTarget(cmd, target, ClearFlag.Color, Color.clear);
                cmd.SetGlobalFloat(Ids.MaskValue, 1f);
                foreach (EmissiveDraw draw in draws)
                {
                    if (draw.Renderer != null)
                        cmd.DrawRenderer(draw.Renderer, material, draw.Submesh, Pass.EmissiveMask + (stereo ? 1 : 0));
                }
            }

            private void BlurBoth(CommandBuffer cmd, Material material, Data data, Vector2 step, RTHandle occlusion, RTHandle volume)
            {
                cmd.SetGlobalVector(Ids.BlurStep, step);
                DrawTwo(cmd, material, Pass.BlurBoth, data.Stereo, occlusion, volume);
                cmd.SetGlobalTexture(Ids.Occlusion, occlusion);
                cmd.SetGlobalTexture(Ids.Volume, volume);
            }

            private void DrawTwo(CommandBuffer cmd, Material material, int pass, bool stereo, RTHandle first, RTHandle second)
            {
                block.Clear();
                block.SetVector(Ids.BlitScaleBias, new Vector4(1f, 1f, 0f, 0f));
                targets[0] = new RenderTargetIdentifier(first.nameID, 0, CubemapFace.Unknown, -1);
                targets[1] = new RenderTargetIdentifier(second.nameID, 0, CubemapFace.Unknown, -1);
                cmd.SetRenderTarget(targets, targets[0], 0, CubemapFace.Unknown, -1);
                cmd.DrawProcedural(Matrix4x4.identity, material, pass + (stereo ? 1 : 0), MeshTopology.Triangles, 3, 1, block);
            }

            // Draws an effect, or moves its last result to the current view when it is not its turn
            private void DrawSlow(CommandBuffer cmd, Material material, Data data, int effect, int pass, RTHandle target, int id)
            {
                LightingHistory kept = data.History;
                if (kept != null && kept.Fresh(effect))
                    target = kept[effect];
                else if (kept != null)
                {
                    kept.Bind(cmd, effect);
                    pass = data.ReusePass + effect * 2;
                }
                Draw(cmd, material, pass, data.Stereo, data.Source, target, block);
                cmd.SetGlobalTexture(id, target);
            }

            private void Render(CommandBuffer cmd, Data data)
            {
                Material material = owner.material;
                if (material == null)
                    return;

                if (data.Copy)
                    Blitter.BlitCameraTexture(cmd, data.Color, data.Source);
                cmd.SetGlobalVector(Ids.HalfTexel, Texel(data.Half));

                cmd.SetGlobalVector(Ids.BounceTexel, Texel(data.Quarter));
                cmd.SetGlobalVector(Ids.ReliefTexel, Texel(data.Middle));

                if (data.UseOcclusion || data.UseBounce)
                {
                    RTHandle depth = data.History != null && data.History.Fresh(LightingHistory.Volume) ? data.History[LightingHistory.VolumeDepth] : data.SmallDepth;
                    Draw(cmd, material, Pass.SmallDepth, data.Stereo, data.Source, depth, block);
                    cmd.SetGlobalTexture(Ids.SmallDepth, depth);
                }

                if (data.UseNear)
                {
                    DrawTwo(cmd, material, Pass.NearPlayers, data.Stereo, data.PlayerShadow, data.PlayerLight);
                    cmd.SetGlobalTexture(Ids.PlayerShadow, data.PlayerShadow);
                    cmd.SetGlobalTexture(Ids.PlayerLight, data.PlayerLight);
                }

                if (data.UseOcclusion)
                    DrawSlow(cmd, material, data, LightingHistory.Occlusion, Pass.Occlusion, data.Occlusion, Ids.Occlusion);

                if (data.UseVolume)
                {
                    DrawSlow(cmd, material, data, LightingHistory.Volume, Pass.Volume, data.Volume, Ids.Volume);
                    BlurBoth(cmd, material, data, Vector2.right, data.OcclusionBlurred, data.VolumeBlurred);
                    BlurBoth(cmd, material, data, Vector2.up, data.Occlusion, data.Volume);
                }
                else if (data.UseOcclusion)
                {
                    Draw(cmd, material, Pass.BlurOcclusion, data.Stereo, data.Source, data.OcclusionBlurred, block);
                    cmd.SetGlobalTexture(Ids.Occlusion, data.OcclusionBlurred);
                }

                if (data.UseEmissive)
                {
                    DrawMask(cmd, material, data.Emissive, owner.emissive, data.Stereo);
                    cmd.SetGlobalTexture(Ids.Emissive, data.Emissive);
                }
                else
                    cmd.SetGlobalTexture(Ids.Emissive, TextureXR.GetBlackTexture());

                if (data.UsePlayers)
                {
                    cmd.SetGlobalVector(Ids.HalfTexel, Texel(data.Size));
                    cmd.SetGlobalFloat(Ids.MaskExact, 1f);
                    DrawMask(cmd, material, data.Players, owner.players, data.Stereo);
                    cmd.SetGlobalFloat(Ids.MaskExact, 0f);
                    cmd.SetGlobalVector(Ids.HalfTexel, Texel(data.Half));
                    cmd.SetGlobalTexture(Ids.Players, data.Players);
                }

                cmd.SetGlobalFloat(Ids.UseGloss, data.UseGloss ? 1f : 0f);
                if (data.UseGloss)
                {
                    cmd.SetGlobalVector(Ids.HalfTexel, Texel(data.Size));
                    cmd.SetGlobalFloat(Ids.MaskExact, 1f);
                    CoreUtils.SetRenderTarget(cmd, data.Gloss, ClearFlag.Color, Color.clear);
                    foreach (GlossDraw draw in data.Shiny)
                    {
                        cmd.SetGlobalFloat(Ids.MaskValue, draw.Gloss);
                        cmd.DrawMesh(draw.Mesh, draw.Matrix, material, draw.Submesh, Pass.EmissiveMask + (data.Stereo ? 1 : 0));
                    }
                    cmd.SetGlobalFloat(Ids.MaskExact, 0f);
                    cmd.SetGlobalVector(Ids.HalfTexel, Texel(data.Half));
                    cmd.SetGlobalTexture(Ids.Gloss, data.Gloss);
                }

                cmd.SetGlobalFloat(Ids.UseWater, data.UseWater ? 1f : 0f);
                if (data.UseWater)
                {
                    cmd.SetGlobalVector(Ids.HalfTexel, Texel(data.Size));
                    DrawMask(cmd, material, data.Water, owner.water, data.Stereo);
                    cmd.SetGlobalVector(Ids.HalfTexel, Texel(data.Half));
                    cmd.SetGlobalTexture(Ids.Water, data.Water);
                }

                if (data.UseBounce)
                    DrawSlow(cmd, material, data, LightingHistory.Bounce, Pass.Bounce, data.Bounce, Ids.BounceTex);

                if (data.UseDefocus)
                {
                    Draw(cmd, material, Pass.Defocus, data.Stereo, data.Source, data.Defocus, block);
                    cmd.SetGlobalTexture(Ids.DefocusTex, data.Defocus);
                }

                if (data.UseWeather)
                {
                    Draw(cmd, material, Pass.Weather, data.Stereo, data.Source, data.Weather, block);
                    cmd.SetGlobalTexture(Ids.WeatherTex, data.Weather);
                }

                cmd.SetGlobalFloat(Ids.UseReal, data.UseReal ? 1f : 0f);
                if (data.UseRelief || data.UseReal)
                {
                    if (data.UseRelief)
                        Draw(cmd, material, Pass.Relief, data.Stereo, data.Source, data.Relief, block);
                    else
                        CoreUtils.SetRenderTarget(cmd, data.Relief, ClearFlag.Color, Color.clear);
                    if (data.UseReal)
                        cmd.DrawRendererList(data.Real);
                    cmd.SetGlobalTexture(Ids.ReliefTex, data.Relief);
                }

                if (data.UseFlare)
                {
                    Draw(cmd, material, Pass.Flare, data.Stereo, data.Source, data.Flare, block);
                    cmd.SetGlobalTexture(Ids.FlareTex, data.Flare);
                }

                if (data.UseSparkle)
                {
                    cmd.SetGlobalVector(Ids.SourceTexel, Texel(data.Size));
                    Draw(cmd, material, Pass.SparklePick, data.Stereo, data.Source, data.SparklePick, block);
                    cmd.SetGlobalVector(Ids.SourceTexel, Texel(data.Quarter));
                    cmd.SetGlobalVector(Ids.Tile, new Vector4(8f, 0f, 4f, 0f));
                    Draw(cmd, material, Pass.SparkleTile, data.Stereo, data.SparklePick, data.SparkleCells, block);
                    cmd.SetGlobalVector(Ids.SourceTexel, Texel(data.Cells));
                    cmd.SetGlobalVector(Ids.Tile, new Vector4(4f, 4f, 6f, 0f));
                    Draw(cmd, material, Pass.SparkleTile, data.Stereo, data.SparkleCells, data.SparkleTile, block);
                    cmd.SetGlobalVector(Ids.SourceTexel, Texel(data.Quarter));
                    cmd.SetGlobalTexture(Ids.SparkleTile, data.SparkleTile);
                    cmd.SetGlobalFloat(Ids.UseSparkleTile, 1f);
                    Draw(cmd, material, Pass.Sparkle, data.Stereo, data.SparklePick, data.Sparkle, block);
                    cmd.SetGlobalTexture(Ids.Sparkle, data.Sparkle);
                }

                if (data.UseBloom)
                {
                    cmd.SetGlobalVector(Ids.SourceTexel, Texel(data.Size));
                    Draw(cmd, material, Pass.BloomPrefilter, data.Stereo, data.Source, data.Bloom[0], block);

                    for (int i = 1; i < BloomLevels; i++)
                    {
                        cmd.SetGlobalVector(Ids.SourceTexel, Texel(data.BloomSize[i - 1]));
                        Draw(cmd, material, Pass.BloomDown, data.Stereo, data.Bloom[i - 1], data.Bloom[i], block);
                    }

                    for (int i = BloomLevels - 1; i > 0; i--)
                    {
                        cmd.SetGlobalVector(Ids.SourceTexel, Texel(data.BloomSize[i]));
                        Draw(cmd, material, Pass.BloomUp, data.Stereo, data.Bloom[i], data.Bloom[i - 1], block);
                    }

                    cmd.SetGlobalTexture(Ids.Bloom, data.Bloom[0]);
                }

                if (owner.motionBlur)
                {
                    cmd.SetGlobalMatrixArray(Ids.CurrentVP, data.Current);
                    cmd.SetGlobalMatrixArray(Ids.PreviousVP, data.Previous);
                }

                cmd.SetGlobalFloat(Ids.Split, data.Split);
                Draw(cmd, material, data.Composite, data.Stereo, data.Source, data.Target, block);
                if (data.Split > 0)
                    Draw(cmd, material, Pass.Plain, data.Stereo, data.Source, data.Target, block);

                if (data.SprayDrops > 0)
                    cmd.DrawProcedural(Matrix4x4.identity, material, Pass.WaterSpray + (data.Stereo ? 1 : 0), MeshTopology.Triangles, data.SprayDrops * 6, 1);
            }
        }

        // One of the Super Secret effects, on top of everything else
        private sealed class SecretPass : ScriptableRenderPass
        {
            private const int Down = 2, Blur = 4, Spread = 6; // after the pass of the effect itself
            private static readonly float[] spreadSteps = { 0.2f, 0.28f, 0.52f };

            private readonly LightingPass owner;
            private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

            private sealed class Data
            {
                public TextureHandle Color;
                public TextureHandle Source;
                public TextureHandle Target;
                public TextureHandle Small;
                public TextureHandle SmallSpare;
                public TextureHandle Spots;
                public TextureHandle SpotsSpare;
                public Vector2Int Size;
                public Vector2Int SmallSize;
                public int Effect;
                public bool Stereo;
                public bool Copy;
                public bool UseSmall;
                public float Blur; // in picture heights
                public float Radius; // of the spots in picture heights, negative for dark ones
                public LightingHistory History;
                public Vector4 Kept;
            }

            public SecretPass(LightingPass owner)
            {
                this.owner = owner;
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture = true;
            }

            private static Vector2Int Shrink(Vector2Int size, float rows)
            {
                int divisor = Mathf.Max(1, Mathf.RoundToInt(size.y / rows));
                return new Vector2Int(Mathf.Max(1, size.x / divisor), Mathf.Max(1, size.y / divisor));
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                UniversalResourceData resources = frame.Get<UniversalResourceData>();
                UniversalCameraData camera = frame.Get<UniversalCameraData>();

                RenderTextureDescriptor descriptor = camera.cameraTargetDescriptor;
                descriptor.msaaSamples = 1;
                descriptor.bindMS = false;
                descriptor.depthStencilFormat = GraphicsFormat.None;
                descriptor.useMipMap = false;

                using IUnsafeRenderGraphBuilder builder = graph.AddUnsafePass("Lighting Secret", out Data data);
                data.Effect = owner.secret;
                data.Stereo = camera.xr != null && camera.xr.singlePassEnabled;
                data.Size = new Vector2Int(descriptor.width, descriptor.height);
                data.Blur = data.Effect == Secret.Blur ? 0.04f : data.Effect == Secret.Ntsc ? 0.02f : data.Effect == Secret.Spider || data.Effect == Secret.Art ? 0.022f : 0f;
                data.Radius = data.Effect == Secret.Art || data.Effect == Secret.Blobs2 ? 0.0145f : data.Effect == Secret.Blobs ? -0.007f : 0f;
                data.UseSmall = data.Blur > 0f || data.Effect == Secret.Notch || data.Effect == Secret.Bits || data.Effect == Secret.Green || data.Effect == Secret.Creeper;

                data.Color = resources.activeColorTexture;
                builder.UseTexture(data.Color, AccessFlags.ReadWrite);
                TextureHandle spare = EffectsPass.Texture(graph, descriptor, data.Size, descriptor.graphicsFormat, "_LightingSecret");
                builder.UseTexture(spare, AccessFlags.ReadWrite);
                data.Copy = resources.isActiveTargetBackBuffer || !camera.resolveFinalTarget || camera.cameraTargetDescriptor.msaaSamples > 1;
                data.Source = data.Copy ? spare : data.Color;
                data.Target = data.Copy ? data.Color : spare;
                if (!data.Copy)
                    resources.cameraColor = spare;

                if (data.UseSmall)
                {
                    data.SmallSize = Shrink(data.Size, 270f);
                    data.Small = EffectsPass.Texture(graph, descriptor, data.SmallSize, GraphicsFormat.R8G8B8A8_UNorm, "_LightingSecretSmall");
                    builder.UseTexture(data.Small, AccessFlags.ReadWrite);
                }
                if (data.Blur > 0f)
                {
                    data.SmallSpare = EffectsPass.Texture(graph, descriptor, data.SmallSize, GraphicsFormat.R8G8B8A8_UNorm, "_LightingSecretSmallSpare");
                    builder.UseTexture(data.SmallSpare, AccessFlags.ReadWrite);
                }
                if (data.Radius != 0f)
                {
                    Vector2Int size = Shrink(data.Size, 720f);
                    data.Spots = EffectsPass.Texture(graph, descriptor, size, GraphicsFormat.R8G8B8A8_UNorm, "_LightingSecretSpots");
                    data.SpotsSpare = EffectsPass.Texture(graph, descriptor, size, GraphicsFormat.R8G8B8A8_UNorm, "_LightingSecretSpotsSpare");
                    builder.UseTexture(data.Spots, AccessFlags.ReadWrite);
                    builder.UseTexture(data.SpotsSpare, AccessFlags.ReadWrite);
                }

                data.History = data.Effect == Secret.Phosphor ? owner.History(camera) : null;
                if (data.History != null)
                {
                    data.History.Allocate(LightingHistory.Picture, descriptor, data.Size, descriptor.graphicsFormat);
                    // The same trail at every frame rate
                    float frames = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.1f) * 60f;
                    data.Kept = new Vector4(Mathf.Pow(0.80f, frames), Mathf.Pow(0.72f, frames), Mathf.Pow(0.76f, frames), data.History.KeepPicture() ? 1f : 0f);
                }

                builder.AllowPassCulling(false);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc((Data pass, UnsafeGraphContext context) => Render(CommandBufferHelpers.GetNativeCommandBuffer(context.cmd), pass));
            }

            private void Step(CommandBuffer cmd, Data data, int pass, RTHandle source, RTHandle target, Vector4 step)
            {
                cmd.SetGlobalVector(Ids.SecretStep, step);
                Draw(cmd, owner.material, owner.secretPass + pass, data.Stereo, source, target, block);
            }

            private void Render(CommandBuffer cmd, Data data)
            {
                if (owner.material == null)
                    return;

                if (data.Copy)
                    Blitter.BlitCameraTexture(cmd, data.Color, data.Source);

                float wide = data.Size.y / (float)data.Size.x;
                if (data.Radius != 0f)
                {
                    bool dark = data.Radius < 0f;
                    float reach = Mathf.Abs(data.Radius);
                    for (int i = 0; i < spreadSteps.Length; i++)
                        Step(cmd, data, Spread, i == 0 ? data.Source : i == 1 ? data.Spots : data.SpotsSpare, i == 1 ? data.SpotsSpare : data.Spots,
                            new Vector4(reach * spreadSteps[i] * wide, reach * spreadSteps[i], dark ? -4f : i == 2 ? 12f : 8f, i == 0 ? 1f : 0f));
                    cmd.SetGlobalTexture(Ids.SecretTex, data.Spots);
                }

                if (data.UseSmall)
                {
                    bool glow = data.Effect == Secret.Art;
                    Step(cmd, data, Down, glow ? data.Spots : data.Source, data.Small, new Vector4(0.25f / data.SmallSize.x, 0.25f / data.SmallSize.y, glow ? 1f : 0f, glow ? 0f : 1f));
                    if (data.Blur > 0f)
                    {
                        Step(cmd, data, Blur, data.Small, data.SmallSpare, new Vector4(data.Blur * wide * 0.25f, 0f));
                        Step(cmd, data, Blur, data.SmallSpare, data.Small, new Vector4(0f, data.Blur * 0.25f));
                    }
                    cmd.SetGlobalTexture(glow ? Ids.SecretGlow : Ids.SecretTex, data.Small);
                }

                if (data.History != null)
                    cmd.SetGlobalTexture(Ids.SecretTex, data.History[LightingHistory.Picture]);
                Step(cmd, data, 0, data.Source, data.Target, data.Kept);
                if (data.History != null && data.Copy)
                    Blitter.BlitCameraTexture(cmd, data.Target, data.History[LightingHistory.Picture]);
                else if (data.History != null)
                    cmd.CopyTexture(data.Target, data.History[LightingHistory.Picture]);
            }
        }
    }
}
