/*
 * ii's Stupid Menu  Modules/Classes/Lighting/LightingEnvironment.cs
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
using GorillaLocomotion;
using GorillaLocomotion.Swimming;
using GorillaTag.Rendering;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace iiMenu.Modules.Classes.Lighting
{
    /// <summary>
    /// Feeds the lighting shader what the camera image cannot tell it: where the sun and rain are blocked,
    /// where water is, which renderers glow, what the mirror camera sees, and the sky picture.
    /// </summary>
    public sealed class LightingEnvironment : MonoBehaviour
    {
        private const int MaxWater = 4;
        private const int MaxViews = 3;
        private const int MaxEmissive = 128;
        private const float SunBack = 80f;

        public const string SkyOff = "Off";
        public const string SkyProcedural = "Procedural";

        public static string SkyFolder => $"{PluginInfo.BaseDirectory}/HDRIs";

        private static readonly Regex RainName = new Regex("(^|[^a-z])rain($|[^a-z])", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex SnowName = new Regex("(^|[^a-z])snow($|[^a-z])", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private Material material;
        private LightingPass pass;

        private RayMap sunMap;
        private RayMap farSunMap;
        private Vector3 mapDirection;
        private RayMap rainMap;

        private Vector3 sunDirection = Vector3.down;
        private readonly LightingSky skyClock = new LightingSky();
        private float cloudDrift;
        private float rain;
        private float storm;
        private float lens;
        private float snow;
        private float fogBase;
        private float sunShare = 1f;
        private float sunOpen = 1f;

        private float nextWater;
        private float nextWaterScan;
        private WaterVolume[] volumes = Array.Empty<WaterVolume>();
        private readonly List<MeshRenderer> waterSheets = new List<MeshRenderer>();
        private int sheetScenes;
        private readonly List<Bounds> water = new List<Bounds>();
        private readonly Vector4[] waterMin = new Vector4[MaxWater];
        private readonly Vector4[] waterMax = new Vector4[MaxWater];

        private readonly List<(MeshRenderer sheet, uint layers, int index)> sheets = new List<(MeshRenderer, uint, int)>();
        private bool sheetsHidden;

        private const int RippleSize = 256;
        private const float RippleWidth = 14f;
        private const float RippleStep = 1f / 60f;
        private const int MaxDrops = 32;
        private readonly RenderTexture[] ripples = new RenderTexture[2];
        private readonly Vector4[] drops = new Vector4[MaxDrops];
        private readonly Dictionary<Transform, Vector3> touched = new Dictionary<Transform, Vector3>();
        private CommandBuffer rippleCommands;
        private Vector2Int rippleCorner;
        private float rippleHeight;
        private float rippleTime;
        private float rippleAwake;
        private LightingWater flows;
        private int wavesFrame;
        private float nextSplash;

        private float nextBaked;
        private bool baking;
        private long bakedBytes;
        private readonly Dictionary<Texture2D, Texture2D> baked = new Dictionary<Texture2D, Texture2D>();
        private readonly Dictionary<Texture2D, Texture2D> bakedFrom = new Dictionary<Texture2D, Texture2D>();

        private float nextRainScan;
        private readonly List<ParticleSystemRenderer> rainRenderers = new List<ParticleSystemRenderer>();
        private readonly List<ParticleSystemRenderer> snowRenderers = new List<ParticleSystemRenderer>();
        private readonly Dictionary<ParticleSystemRenderer, TimeOfDayDependentAudio> snowWeather = new Dictionary<ParticleSystemRenderer, TimeOfDayDependentAudio>();
        // Bit 1 is set for rain and bit 2 for snow. Matching all the names again takes longer than a whole frame.
        private readonly Dictionary<int, int> particleKinds = new Dictionary<int, int>();

        private float nextSkyScan;
        private readonly List<Renderer> domes = new List<Renderer>();
        private MeshRenderer[] skyScanning = Array.Empty<MeshRenderer>();
        private int skyScanned;
        private readonly Dictionary<Material, bool> skyMaterials = new Dictionary<Material, bool>();
        private Texture2D skyTexture;
        private string skyLoaded = SkyOff;
        private Task<Radiance> skyTask;

        private const float SlipRange = 40f;
        private readonly Collider[] nearby = new Collider[4096];
        private int nearbyCount;
        private int nearbyNext;
        private float nextSlipScan;
        private Vector3 slipCenter;
        private readonly Dictionary<Material, float> slides = new Dictionary<Material, float>();
        private List<LightingPass.GlossDraw> slippery = new List<LightingPass.GlossDraw>();
        private Mesh cube;

        private float nextPlayerScan;
        private readonly List<LightingPass.EmissiveDraw> playerParts = new List<LightingPass.EmissiveDraw>();
        private readonly List<Renderer> rigRenderers = new List<Renderer>();
        private float nextEmissiveScan;
        private bool scenesChanged = true;
        private float sceneTime;
        private Renderer[] scanning = Array.Empty<Renderer>();
        private int scanned;
        private readonly List<LightingPass.EmissiveDraw> glowing = new List<LightingPass.EmissiveDraw>();
        private List<LightingPass.EmissiveDraw> found = new List<LightingPass.EmissiveDraw>();
        private readonly List<Material> shared = new List<Material>();
        private readonly Dictionary<Material, bool> glows = new Dictionary<Material, bool>();

        private Camera mirror;
        private Camera probe;
        private RenderTexture probeCube;
        private int probeSide;
        private float nextProbe;
        private float probeTime;
        private readonly RenderTexture[] mirrorTextures = new RenderTexture[MaxViews];
        private readonly Vector4[] mirrorEyes = new Vector4[MaxViews];
        private readonly Matrix4x4[] mirrorMatrices = new Matrix4x4[MaxViews];
        private static readonly string[] mirrorNames = { "_PlanarTex0", "_PlanarTex1", "_PlanarTex2" };
        private readonly List<Camera> cameras = new List<Camera>();
        private readonly Plane[] frustum = new Plane[6];
        private int mirrorFails;

        private struct MirrorShot
        {
            public Camera View;
            public Vector3 Position;
            public Quaternion Rotation;
            public float Height;
            public float Time;
            public Matrix4x4 Matrix;
        }

        private const float MirrorMove = 0.1f;
        private const float MirrorTurn = 4f;
        private const float MirrorMargin = 1.15f; // room at the edges for MirrorTurn
        private const float MirrorReach = 3f;
        private readonly MirrorShot[] mirrorShots = new MirrorShot[MaxViews];
        private bool mirrorDrawn;

        private RaycastHit floorHit;
        private float floorY;
        private bool hasFloor;

        /// <summary>
        /// A grid of rays cast in one direction around the player. Each texel says how far the ray got.
        /// The game has no realtime lights or shadow maps, so this is what decides where sun and rain reach.
        /// </summary>
        private sealed class RayMap : IDisposable
        {
            private const int Hits = 5;
            private const int Parts = 4;
            private const float FadeTime = 0.3f;

            public readonly int Size;
            public readonly float Width;
            public Texture2D Texture { get; private set; }
            public Texture2D OldTexture { get; private set; }
            public Matrix4x4 OldMatrix { get; private set; }
            private Matrix4x4 shownMatrix;
            private float shownTime;
            private static HashSet<int> lids = new HashSet<int>();
            private readonly List<int> covers = new List<int>();
            private readonly RaycastHit[] hits;
            private Task work;
            private Vector3 castCenter;
            private Vector3 castDirection;
            private float castTime;
            public Vector3 Origin { get; private set; }
            public Quaternion Rotation { get; private set; }

            private readonly float[] pixels;
            private readonly Dictionary<int, int> counts = new Dictionary<int, int>();
            private NativeArray<RaycastCommand> commands;
            private NativeArray<RaycastHit> results;
            private readonly RaycastCommand[] rays;
            private JobHandle handle;
            private bool running;
            private int part; // -1 while the rays are being set up
            private float ceiling;

            public RayMap(int size, float width)
            {
                Size = size;
                Width = width;
                pixels = new float[size * size];
                Texture = new Texture2D(size, size, TextureFormat.RFloat, false, true) { hideFlags = HideFlags.HideAndDontSave };
                OldTexture = new Texture2D(size, size, TextureFormat.RFloat, false, true) { hideFlags = HideFlags.HideAndDontSave };
                commands = new NativeArray<RaycastCommand>(size * size, Allocator.Persistent);
                results = new NativeArray<RaycastHit>(size * size * Hits, Allocator.Persistent);
                hits = new RaycastHit[size * size * Hits];
                rays = new RaycastCommand[size * size];
            }

            public bool Running => running;

            /// <summary>1 right after an update, 0 once the new picture has fully faded in.</summary>
            public float Fade => shownTime <= 0f ? 0f : 1f - Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - shownTime) / FadeTime);

            public Matrix4x4 Matrix => Matrix4x4.TRS(new Vector3(0.5f, 0.5f, 0f), Quaternion.identity, new Vector3(1f / Width, 1f / Width, 1f)) *
                Matrix4x4.TRS(Origin, Rotation, Vector3.one).inverse;

            public void Cast(Vector3 center, Vector3 direction, float back, float distance, int mask)
            {
                if (running) return;

                // Snap to whole texels so shadow edges hold still while the player walks
                Quaternion rotation = Quaternion.LookRotation(direction, Mathf.Abs(direction.y) > 0.99f ? Vector3.forward : Vector3.up);
                Vector3 local = Quaternion.Inverse(rotation) * center;
                float texel = Width / Size;
                local.x = Mathf.Round(local.x / texel) * texel;
                local.y = Mathf.Round(local.y / texel) * texel;

                Rotation = rotation;
                ceiling = center.y + 5f;
                Origin = rotation * local - direction * back;

                RaycastCommand ray = new RaycastCommand(Origin, direction, new QueryParameters(mask, false, QueryTriggerInteraction.Ignore, true), distance);
                Vector3 origin = Origin;
                work = Task.Run(() =>
                {
                    Vector3 right = rotation * Vector3.right;
                    Vector3 up = rotation * Vector3.up;
                    for (int y = 0; y < Size; y++)
                    {
                        Vector3 row = origin + up * (((y + 0.5f) / Size - 0.5f) * Width);
                        for (int x = 0; x < Size; x++)
                        {
                            ray.from = row + right * (((x + 0.5f) / Size - 0.5f) * Width);
                            rays[y * Size + x] = ray;
                        }
                    }
                });
                part = -1;
                running = true;
            }

            // A few rays per frame, so the game's physics never have to wait long for them
            private void CastPart()
            {
                int length = commands.Length / Parts;
                handle = RaycastCommand.ScheduleBatch(commands.GetSubArray(part * length, length), results.GetSubArray(part * length * Hits, length * Hits), 64, Hits);
            }

            // The results are sorted out on another thread, there are too many of them for one frame
            public bool Finish(Func<RaycastHit, float> value, float empty)
            {
                if (!running) return false;

                if (part < 0)
                {
                    if (!work.IsCompleted) return false;
                    work = null;
                    commands.CopyFrom(rays);
                    part = 0;
                    CastPart();
                    return false;
                }

                if (work == null)
                {
                    if (!handle.IsCompleted) return false;
                    handle.Complete();
                    if (++part < Parts)
                    {
                        CastPart();
                        return false;
                    }
                    results.CopyTo(hits);
                    HashSet<int> known = lids;
                    work = Task.Run(() => Sort(value, empty, known));
                    return false;
                }

                if (!work.IsCompleted) return false;
                bool failed = work.IsFaulted;
                work = null;
                if (failed)
                {
                    running = false;
                    return false;
                }

                bool found = false;
                foreach (int id in covers)
                {
                    Collider cover = Resources.InstanceIDToObject(id) as Collider;
                    if (cover == null || !(cover is BoxCollider || cover.bounds.min.y > ceiling) || cover.GetComponent<Renderer>() != null) continue;
                    lids = new HashSet<int>(lids) { id };
                    found = true;
                }

                if (found)
                {
                    HashSet<int> known = lids;
                    work = Task.Run(() => Sort(value, empty, known));
                    return false;
                }

                running = false;
                (Texture, OldTexture) = (OldTexture, Texture);
                Texture.SetPixelData(pixels, 0);
                Texture.Apply(false);
                OldMatrix = shownMatrix;
                shownMatrix = Matrix;
                shownTime = shownTime == 0f ? -1f : Time.unscaledTime;
                return true;
            }

            private void Sort(Func<RaycastHit, float> value, float empty, HashSet<int> known)
            {
                // An invisible box spread over most of the grid is a map boundary, not a roof
                counts.Clear();
                for (int i = 0; i < hits.Length; i++)
                {
                    int id = hits[i].colliderInstanceID;
                    if (id == 0) continue;
                    counts.TryGetValue(id, out int count);
                    counts[id] = count + 1;
                }

                covers.Clear();
                foreach (KeyValuePair<int, int> entry in counts)
                {
                    if (entry.Value >= pixels.Length * 0.25f && !known.Contains(entry.Key))
                        covers.Add(entry.Key);
                }

                for (int i = 0; i < pixels.Length; i++)
                {
                    float best = float.MaxValue;
                    float result = empty;
                    for (int hit = 0; hit < Hits; hit++)
                    {
                        int index = i * Hits + hit;
                        int id = hits[index].colliderInstanceID;
                        if (id == 0) break;
                        if (known.Contains(id) || hits[index].distance >= best) continue;
                        best = hits[index].distance;
                        result = value(hits[index]);
                    }
                    pixels[i] = result;
                }
            }

            /// <summary>Whether a new picture is worth taking: something moved, or the last one is old.</summary>
            public bool Stale(Vector3 center, Vector3 direction, float distance, float age)
            {
                bool stale = castTime == 0f || Time.unscaledTime - castTime > age ||
                    (center - castCenter).sqrMagnitude > distance * distance || castDirection != direction;
                if (!stale) return false;
                castTime = Time.unscaledTime;
                castCenter = center;
                castDirection = direction;
                return true;
            }

            public float Share(float distance)
            {
                int count = 0;
                foreach (float pixel in pixels)
                {
                    if (pixel >= distance) count++;
                }
                return count / (float)pixels.Length;
            }

            public float this[int x, int y] => pixels[y * Size + x];

            public void Dispose()
            {
                if (running)
                    handle.Complete();
                if (work != null)
                    Task.WaitAny(work);
                running = false;
                if (commands.IsCreated) commands.Dispose();
                if (results.IsCreated) results.Dispose();
                if (Texture != null) Destroy(Texture);
                if (OldTexture != null) Destroy(OldTexture);
            }
        }

        public sealed class Radiance
        {
            public int Width;
            public int Height;
            public ushort[] Pixels;
            public string Name;
        }

        public void Begin(Material target, LightingPass feature)
        {
            material = target;
            pass = feature;
            sunMap = new RayMap(64, 40f);
            farSunMap = new RayMap(64, 130f);
            rainMap = new RayMap(48, 30f);
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnScene;
            Application.onBeforeRender += OnBeforeRender;
            RenderPipelineManager.beginCameraRendering += OnCamera;
        }

        private void OnScene(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode) => scenesChanged = true;

        private static int BlockingLayers()
        {
            try { return References.Player.locomotionEnabledLayers; }
            catch { return Physics.DefaultRaycastLayers; }
        }

        private void LateUpdate()
        {
            if (material == null || pass == null) return;

            Camera main = References.MainCamera;
            if (main == null) return;

            Vector3 head = main.transform.position;
            material.SetFloat("_LightingTime", Time.time % 3600f);

            // New maps bring new skies and lamps, so the searches do not wait for their timers then
            if (scenesChanged)
            {
                scenesChanged = false;
                sceneTime = Time.time;
                nextWaterScan = 0f;
                LightingDriver.FindRigs();
                flows?.Refresh();
                nextSkyScan = Mathf.Min(nextSkyScan, Time.time + 1f);
                nextEmissiveScan = Mathf.Min(nextEmissiveScan, Time.time + 1f);
            }

            try
            {
                UpdateSun(head);
                UpdateMaps(head);
                UpdateWater(head);
                UpdateFlow();
                UpdateRain(head);
                UpdateRipples(head);
                UpdateBaked();
                UpdateSky();
                UpdateEmissive();
                UpdatePlayers();
                UpdateSlippery(head);
            }
            catch (Exception e)
            {
                Logs.Debug(e);
            }
            pass.Rest();
        }

        #region Sun and maps

        private void UpdateSun(Vector3 head)
        {
            bool ownSky = skyLoaded == SkyProcedural;
            float? heading = null;
            if (LightingDriver.SunAngle > 0)
                heading = (LightingDriver.SunAngle - 1) * 15f;
            float? height = null;
            if (LightingDriver.SunHeight > 0)
                height = (LightingDriver.SunHeight - 1) * 5f;
            LightingSkyType type = ownSky ? LightingDriver.SkyType : null;
            if (type != null)
                height = type.SunHeight;

            skyClock.Update(BetterDayNightManager.instance, ownSky, heading, height, head);
            sunDirection = skyClock.LightDirection;

            Color sun = (type != null ? type.Light * skyClock.LightStrength : skyClock.LightColor) * Mathf.Lerp(1f, 0.30f, ownSky ? Mathf.Max(rain, storm) : rain);
            float day = skyClock.Day;

            Color fog = Color.Lerp(new Color(0.05f, 0.07f, 0.12f), new Color(0.52f, 0.60f, 0.70f), day);
            fog = Color.Lerp(fog, sun * Mathf.Lerp(0.2f, 0.7f, day), 0.25f);
            if (type != null)
                fog = Color.Lerp(type.Middle, type.Horizon, 0.6f);
            fog = Color.Lerp(fog, new Color(0.30f, 0.34f, 0.39f) * Mathf.Lerp(0.25f, 1f, day), rain * 0.7f);

            material.SetVector("_SunColor", new Vector4(sun.r, sun.g, sun.b, day));
            material.SetVector("_FogColor", fog);
            material.SetVector("_Wind", new Vector4(0.12f, 0f, 0.05f, 0f));

            if (!ownSky) return;

            cloudDrift += Time.unscaledDeltaTime * 0.006f * LightingDriver.CloudSpeed;
            material.SetVector("_SkySun", new Vector4(skyClock.Sun.x, skyClock.Sun.y, skyClock.Sun.z, 1f));
            material.SetVector("_SkyMoon", skyClock.Moon);
            material.SetMatrix("_SkyStars", skyClock.Stars);
            material.SetFloat("_SkyDrift", cloudDrift);
            material.SetVector("_SkyTune", new Vector4(LightingDriver.Stars, LightingDriver.Twinkle, LightingDriver.DiscSize, LightingDriver.SkyGlow));
            material.SetVector("_SkyTune2", new Vector4(LightingDriver.Clouds, LightingDriver.HasMoon ? 1f : 0f, LightingDriver.MoonPhase * Mathf.Deg2Rad, LightingDriver.Quality >= LightingDriver.QualityMedium ? 1f : 0f));
            material.SetFloat("_SkyStorm", storm);
            LightingSkyType.Send(material, type, skyClock.Sun, skyClock.Moon);
        }

        private void UpdateMaps(Vector3 head)
        {
            int mask = BlockingLayers();

            bool needSun = LightingDriver.On(LightingDriver.SunShadow) > 0f || LightingDriver.On(LightingDriver.Rays) > 0f || LightingDriver.On(LightingDriver.Fog) > 0f ||
                LightingDriver.On(LightingDriver.Subsurface) > 0f || LightingDriver.On(LightingDriver.Rim) > 0f || LightingDriver.On(LightingDriver.Caustics) > 0f;

            if (needSun)
            {
                if (sunMap.Finish(hit => hit.distance, 1e4f))
                {
                    material.SetMatrix("_SunMatrix", sunMap.Matrix);
                    material.SetTexture("_SunMap", sunMap.Texture);
                    material.SetTexture("_SunMapOld", sunMap.OldTexture);
                    material.SetMatrix("_SunMatrixOld", sunMap.OldMatrix);
                    material.SetVector("_SunMapSize", new Vector4(sunMap.Size, 0f, 0f, 0f));
                    sunShare = sunMap.Share(SunBack - 2f);
                }

                if (farSunMap.Finish(hit => hit.distance, 1e4f))
                {
                    material.SetMatrix("_SunFarMatrix", farSunMap.Matrix);
                    material.SetTexture("_SunFarMap", farSunMap.Texture);
                    material.SetTexture("_SunFarMapOld", farSunMap.OldTexture);
                    material.SetMatrix("_SunFarMatrixOld", farSunMap.OldMatrix);
                    material.SetVector("_SunFarSize", new Vector4(farSunMap.Size, 0f, 0f, 0f));
                }

                // The grid turns with the light, so hold it still until the light has moved enough to matter
                if (Vector3.Angle(mapDirection, sunDirection) > 0.75f)
                    mapDirection = sunDirection;

                if (!farSunMap.Running && farSunMap.Fade <= 0f && farSunMap.Stale(head, mapDirection, LightingDriver.Fast ? 12f : 4f, LightingDriver.Fast ? 8f : 2f))
                    farSunMap.Cast(head, mapDirection, SunBack * 2f, SunBack * 2f + 100f, mask);

                if (!sunMap.Running && sunMap.Fade <= 0f && sunMap.Stale(head, mapDirection, LightingDriver.Fast ? 3f : 1f, LightingDriver.Fast ? 3f : 0.5f))
                    sunMap.Cast(head, mapDirection, SunBack, SunBack + 60f, mask);

                material.SetVector("_SunFade", new Vector4(sunMap.Fade, farSunMap.Fade, 0f, 0f));
            }

            material.SetVector("_SunDirection", sunDirection);
            RealisticTextures.Sun = -sunDirection;

            if (rain > 0f || snow > 0f || LightingDriver.LensRain)
            {
                if (rainMap.Finish(hit => hit.point.y, -1e4f))
                {
                    material.SetTexture("_RainMap", rainMap.Texture);
                    material.SetVector("_RainMapSize", new Vector4(rainMap.Size, 0f, 0f, 0f));
                    material.SetVector("_RainMapArea", new Vector4(rainMap.Origin.x - rainMap.Width / 2f, rainMap.Origin.z - rainMap.Width / 2f, rainMap.Width, 0f));

                    int middle = rainMap.Size / 2;
                    lensOpen = rainMap[middle, middle] < head.y + 0.5f;
                }

                if (!rainMap.Running && rainMap.Stale(head, Vector3.down, LightingDriver.Fast ? 2f : 0.5f, LightingDriver.Fast ? 3f : 0.5f))
                    rainMap.Cast(head, Vector3.down, 60f, 140f, mask);
            }

            // Caves and rooms are baked dark already, so sun shadows fade out where no sun gets in
            sunOpen = Mathf.MoveTowards(sunOpen, Mathf.InverseLerp(0.04f, 0.25f, sunShare), Time.unscaledDeltaTime);
            material.SetFloat("_SunShadow", LightingDriver.On(LightingDriver.SunShadow) * sunOpen * skyClock.LightStrength * Mathf.Lerp(1f, 0.4f, rain));

            hasFloor = (LightingDriver.On(LightingDriver.Fog) > 0f || LightingDriver.PlanarFloor) && Physics.Raycast(head, Vector3.down, out floorHit, 30f, mask, QueryTriggerInteraction.Ignore);
            if (hasFloor)
            {
                floorY = floorHit.point.y;
                fogBase = Mathf.Lerp(fogBase, floorY, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 0.8f));
                if (Mathf.Abs(fogBase - floorY) > 40f)
                    fogBase = floorY;
            }

            material.SetFloat("_FogBase", fogBase);
            material.SetFloat("_FogHeight", 9f);
        }

        #endregion

        #region Water

        private void UpdateWater(Vector3 head)
        {
            if (LightingDriver.On(LightingDriver.Planar) <= 0f && LightingDriver.On(LightingDriver.Caustics) <= 0f)
            {
                material.SetInt("_WaterCount", 0);
                ShowSheets();
                sheets.Clear();
                pass.water.Clear();
                water.Clear();
                pass.waterNear = false;
                FreeWater();
                return;
            }

            if (Time.time < nextWater) return;
            nextWater = Time.time + 1.5f;

            ShowSheets();
            List<(Bounds bounds, List<MeshRenderer> sheets)> seas = new List<(Bounds, List<MeshRenderer>)>();
            if (Time.time >= nextWaterScan)
            {
                // Water comes with the maps, so later searches are only there for what a map adds late
                nextWaterScan = Time.time + (Time.time - sceneTime < 20f ? 30f : 300f);
                volumes = FindObjectsByType<WaterVolume>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                FindWaterSheets();
            }

            HashSet<MeshRenderer> claimed = new HashSet<MeshRenderer>();

            foreach (WaterVolume volume in volumes)
            {
                if (volume == null || !volume.gameObject.activeInHierarchy || volume.LiquidType != GTPlayer.LiquidType.Water) continue;

                Bounds bounds = default;
                bool any = false;
                foreach (Collider part in volume.volumeColliders)
                {
                    if (part == null || !part.enabled || !part.gameObject.activeInHierarchy) continue;
                    if (any) bounds.Encapsulate(part.bounds);
                    else bounds = part.bounds;
                    any = true;
                }

                if (!any || bounds.SqrDistance(head) > 120f * 120f) continue;
                if (volume.surfacePlane != null)
                {
                    if (volume.surfacePlane.up.y < 0.98f) continue;
                    bounds.SetMinMax(bounds.min, new Vector3(bounds.max.x, volume.surfacePlane.position.y, bounds.max.z));
                }

                List<MeshRenderer> surfaces = new List<MeshRenderer>();
                // The trigger can be narrower than the water people see
                foreach (MeshRenderer sheet in waterSheets)
                {
                    if (sheet == null || !sheet.enabled || !sheet.gameObject.activeInHierarchy || !claimed.Add(sheet)) continue;
                    Bounds seen = sheet.bounds;
                    if (seen.size.y > 0.3f || Mathf.Abs(seen.max.y - bounds.max.y) > 0.5f ||
                        seen.min.x > bounds.max.x || seen.max.x < bounds.min.x || seen.min.z > bounds.max.z || seen.max.z < bounds.min.z)
                    {
                        claimed.Remove(sheet);
                        continue;
                    }

                    bounds.SetMinMax(Vector3.Min(bounds.min, new Vector3(seen.min.x, bounds.min.y, seen.min.z)),
                        new Vector3(Mathf.Max(bounds.max.x, seen.max.x), seen.max.y, Mathf.Max(bounds.max.z, seen.max.z)));
                    surfaces.Add(sheet);
                }

                // Streams and waterfalls have a trigger box that also covers rock and air, and no flat water to draw on
                if (surfaces.Count > 0)
                    seas.Add((bounds, surfaces));
            }

            seas.Sort((a, b) => a.bounds.SqrDistance(head).CompareTo(b.bounds.SqrDistance(head)));
            water.Clear();
            water.AddRange(seas.Select(sea => sea.bounds));
            pass.waterNear = water.Count > 0;
            int count = Mathf.Min(MaxWater, water.Count);
            for (int i = 0; i < MaxWater; i++)
            {
                Vector3 min = i < count ? water[i].min : Vector3.zero;
                Vector3 max = i < count ? water[i].max : Vector3.zero;
                waterMin[i] = new Vector4(min.x, min.y, min.z, 0f);
                waterMax[i] = new Vector4(max.x, max.y, max.z, 0f);
            }

            material.SetInt("_WaterCount", count);
            material.SetVectorArray("_WaterMin", waterMin);
            material.SetVectorArray("_WaterMax", waterMax);

            sheets.Clear();
            pass.water.Clear();
            if (LightingDriver.On(LightingDriver.Planar) <= 0f) return;
            for (int i = 0; i < count; i++)
            {
                foreach (MeshRenderer sheet in seas[i].sheets)
                {
                    sheets.Add((sheet, sheet.renderingLayerMask, i));
                    for (int part = 0; part < sheet.sharedMaterials.Length; part++)
                        pass.water.Add(new LightingPass.EmissiveDraw { Renderer = sheet, Submesh = part });
                }
            }
        }

        private void UpdateFlow()
        {
            int count = LightingDriver.On(LightingDriver.Planar) <= 0f ? 0 : Mathf.Min(MaxWater, water.Count);
            if (flows == null)
            {
                if (count == 0) return;
                flows = new LightingWater(material);
            }
            flows.Update(water, count, BlockingLayers());
        }

        private void FreeWater()
        {
            flows?.Dispose();
            flows = null;
            if (rippleCommands == null) return;
            rippleCommands.Release();
            rippleCommands = null;
            foreach (RenderTexture texture in ripples)
            {
                texture.Release();
                Destroy(texture);
            }
        }

        private bool InWater(Vector3 position)
        {
            foreach (Bounds sea in water)
            {
                if (sea.Contains(position))
                    return true;
            }
            return false;
        }

        // Most maps keep the water people see in one combined mesh, far away from the triggers
        private void FindWaterSheets()
        {
            int scenes = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                scenes = scenes * 31 + (SceneManager.GetSceneAt(i).isLoaded ? SceneManager.GetSceneAt(i).handle.GetHashCode() : 0);
            if (scenes == sheetScenes) return;
            sheetScenes = scenes;

            Dictionary<Material, bool> known = new Dictionary<Material, bool>();
            waterSheets.Clear();
            foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Material surface = renderer.sharedMaterial;
                if (surface == null) continue;
                if (!known.TryGetValue(surface, out bool wet))
                    known[surface] = wet = surface.shader.name.IndexOf("WaterSurface", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        surface.name.IndexOf("Lava", StringComparison.OrdinalIgnoreCase) < 0;
                if (wet)
                    waterSheets.Add(renderer);
            }
        }

        // The game's flat sheet and blue tint are swapped for the shader's water, only in views that get the shader and are above water
        private void OnCamera(ScriptableRenderContext context, Camera camera)
        {
            if (this == null || material == null || pass == null) return;

            bool own = sheets.Count > 0 && LightingDriver.On(LightingDriver.Planar) > 0f && camera.cameraType == CameraType.Game && pass.Covers(camera) &&
                camera != probe && camera != mirror && !InWater(camera.transform.position);
            if (camera == mirror) return;

            pass.ownWater = own;
            pass.waterSeen = false;
            if (water.Count > 0)
            {
                GeometryUtility.CalculateFrustumPlanes(camera.cullingMatrix, frustum);
                foreach (Bounds sea in water)
                {
                    Bounds wide = sea;
                    wide.Expand(2f);
                    if (!GeometryUtility.TestPlanesAABB(frustum, wide)) continue;
                    pass.waterSeen = true;
                    break;
                }
            }
            if (pass.waterSeen && flows != null && wavesFrame != Time.frameCount)
            {
                wavesFrame = Time.frameCount;
                flows.Waves();
            }
            material.SetInt("_WaterCount", pass.waterSeen ? Mathf.Min(MaxWater, water.Count) : 0);
            Vector3Int spray = own && water[0].SqrDistance(camera.transform.position) < 14f * 14f ? LightingDriver.Spray : Vector3Int.zero;
            pass.sprayDrops = LightingWater.MaxSplashes * spray.x + spray.y + spray.z;
            material.SetVector("_SprayCount", new Vector4(spray.x, spray.y, spray.z, 0f));
            for (int i = 0; i < MaxWater; i++)
                waterMax[i].w = 0f;
            if (own)
            {
                foreach ((MeshRenderer sheet, uint _, int index) in sheets)
                {
                    if (sheet == null) continue;
                    sheet.renderingLayerMask = 0;
                    waterMax[index].w = 1f;
                }
                sheetsHidden = true;
            }
            else
                ShowSheets();

            SetGameTint(!own);
            material.SetVectorArray("_WaterMax", waterMax);
        }

        private void ShowSheets()
        {
            if (!sheetsHidden) return;
            sheetsHidden = false;
            foreach ((MeshRenderer sheet, uint layers, int _) in sheets)
            {
                if (sheet != null)
                    sheet.renderingLayerMask = layers;
            }
        }

        // The game colors everything below this plane, so the plane goes far down
        private static readonly Vector4 noWater = new Vector4(0f, 1f, 0f, 100000f);
        private static Vector4 gameWater;

        private static void SetGameTint(bool shown)
        {
            int plane = ZoneShaderSettings.shaderParam_GlobalMainWaterSurfacePlane;
            Vector4 current = Shader.GetGlobalVector(plane);
            if (shown)
            {
                if (current == noWater)
                    Shader.SetGlobalVector(plane, gameWater);
            }
            else if (current != noWater && ZoneShaderSettings.liquidType_previousValue == ZoneShaderSettings.EZoneLiquidType.Water)
            {
                gameWater = current;
                Shader.SetGlobalVector(plane, noWater);
            }
        }

        // A small height map around the player in which hands, bodies and rain push the water and the waves travel on
        private void UpdateRipples(Vector3 head)
        {
            int sea = -1;
            for (int i = 0; i < water.Count && sea < 0 && LightingDriver.On(LightingDriver.Planar) > 0f; i++)
            {
                Bounds bounds = water[i];
                if (head.y > bounds.max.y - 3f && head.y < bounds.max.y + 12f &&
                    head.x > bounds.min.x - 6f && head.x < bounds.max.x + 6f && head.z > bounds.min.z - 6f && head.z < bounds.max.z + 6f)
                    sea = i;
            }
            if (sea < 0)
            {
                material.SetVector("_RippleArea", Vector4.zero);
                touched.Clear();
                rippleAwake = 0f;
                return;
            }

            const float texel = RippleWidth / RippleSize;
            float height = water[sea].max.y;
            Vector2Int corner = new Vector2Int(Mathf.FloorToInt(head.x / texel) - RippleSize / 2, Mathf.FloorToInt(head.z / texel) - RippleSize / 2);
            int count = 0;

            void Touch(Transform part, float radius)
            {
                if (part == null) return;
                Vector3 position = part.position;
                bool known = touched.TryGetValue(part, out Vector3 last);
                touched[part] = position;
                float near = 1f - Mathf.Abs(position.y - height) / (radius + 0.08f);
                float speed = known ? Vector3.Distance(position, last) / Mathf.Max(0.004f, Time.unscaledDeltaTime) : 0f;
                if (near <= 0f || speed < 0.05f || count == MaxDrops) return;
                drops[count++] = new Vector4(position.x / texel - corner.x, position.z / texel - corner.y, radius / texel, Mathf.Min(0.006f, speed * 0.0018f) * near);
                // Going through the surface always splashes, moving along it does so now and then
                bool through = (position.y > height) != (last.y > height);
                if (speed > 0.6f && flows != null && (through || (speed > 1.2f && Time.unscaledTime > nextSplash)))
                {
                    nextSplash = Time.unscaledTime + 0.08f;
                    flows.Splash(position.x, position.z, Mathf.Min(1f, speed * 0.18f) * (through ? 1f : near * 0.6f));
                }
            }

            if (touched.Count > 256)
                touched.Clear();
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig == null || (rig.transform.position - head).sqrMagnitude > RippleWidth * RippleWidth) continue;
                Touch(rig.leftHandTransform, 0.12f);
                Touch(rig.rightHandTransform, 0.12f);
                Touch(rig.bodyTransform, 0.24f);
                if (rig.headMesh != null)
                    Touch(rig.headMesh.transform, 0.18f);
            }

            bool raining = rain > 0.1f && rainMap.Texture != null;
            if (count > 0 || raining)
                rippleAwake = Time.unscaledTime + 8f;
            if (Time.unscaledTime > rippleAwake)
            {
                material.SetVector("_RippleArea", Vector4.zero);
                return;
            }

            if (rippleCommands == null)
            {
                rippleCommands = new CommandBuffer { name = "Lighting Ripples" };
                for (int i = 0; i < 2; i++)
                    ripples[i] = new RenderTexture(RippleSize, RippleSize, 0, RenderTextureFormat.RGFloat, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                rippleHeight = float.NaN;
            }

            Vector2Int shift = corner - rippleCorner;
            if (rippleHeight != height || material.GetVector("_RippleArea").z == 0f)
            {
                rippleHeight = height;
                shift = Vector2Int.zero;
                rippleCorner = corner;
                foreach (RenderTexture texture in ripples)
                {
                    rippleCommands.SetRenderTarget(texture);
                    rippleCommands.ClearRenderTarget(false, true, Color.clear);
                }
                Graphics.ExecuteCommandBuffer(rippleCommands);
                rippleCommands.Clear();
            }

            rippleTime = Mathf.Min(rippleTime + Time.unscaledDeltaTime, RippleStep * 3f);
            int touches = count;
            while (rippleTime >= RippleStep)
            {
                rippleTime -= RippleStep;
                count = touches;
                for (int i = 0; raining && i < 3 && count < MaxDrops; i++)
                {
                    if (UnityEngine.Random.value > rain) continue;
                    Vector2 at = new Vector2(UnityEngine.Random.Range(4f, RippleSize - 4f), UnityEngine.Random.Range(4f, RippleSize - 4f));
                    int x = Mathf.FloorToInt((((at.x + corner.x) * texel - rainMap.Origin.x) / rainMap.Width + 0.5f) * rainMap.Size);
                    int z = Mathf.FloorToInt((((at.y + corner.y) * texel - rainMap.Origin.z) / rainMap.Width + 0.5f) * rainMap.Size);
                    if (x < 0 || z < 0 || x >= rainMap.Size || z >= rainMap.Size || rainMap[x, z] > height + 0.3f) continue;
                    drops[count++] = new Vector4(at.x, at.y, 1.4f, 0.02f);
                    if (i == 0 && flows != null)
                        flows.Splash((at.x + corner.x) * texel, (at.y + corner.y) * texel, 0.12f);
                }

                material.SetVectorArray("_RippleDrops", drops);
                material.SetInt("_RippleDropCount", count);
                material.SetVector("_RippleShift", new Vector4(shift.x, shift.y, 0f, 0f));
                material.SetTexture("_RippleMap", ripples[0]);
                LightingPass.Fill(rippleCommands, material, LightingPass.PassRipple, ripples[1]);
                Graphics.ExecuteCommandBuffer(rippleCommands);
                rippleCommands.Clear();
                (ripples[0], ripples[1]) = (ripples[1], ripples[0]);
                rippleCorner = corner;
                shift = Vector2Int.zero;
            }

            material.SetTexture("_RippleMap", ripples[0]);
            material.SetVector("_RippleArea", new Vector4(rippleCorner.x * texel, rippleCorner.y * texel, 1f / RippleWidth, height));
        }

        #endregion

        #region Baked shadows

        // Each lightmap holds the current time of day in the color slot and the next one in the direction slot
        private void UpdateBaked()
        {
            if (Time.unscaledTime < nextBaked) return;
            nextBaked = Time.unscaledTime + 0.5f;

            if (!LightingDriver.SmoothBaked || LightingDriver.Fast)
            {
                RestoreBaked();
                return;
            }

            LightmapData[] lightmaps = LightmapSettings.lightmaps;
            // Fullbright holds on to the replaced lightmaps, so nothing may be destroyed meanwhile
            if (lightmaps.Any(data => data.lightmapColor == Texture2D.whiteTexture)) return;

            HashSet<Texture2D> used = new HashSet<Texture2D>();
            bool changed = false;
            Texture2D missing = null;

            Texture2D Swap(Texture2D texture)
            {
                if (texture == null) return texture;
                if (bakedFrom.ContainsKey(texture))
                {
                    used.Add(texture);
                    return texture;
                }

                if (baked.TryGetValue(texture, out Texture2D copy))
                {
                    changed = true;
                    used.Add(copy);
                    return copy;
                }

                if (missing == null && texture.width >= 256 && bakedBytes + BakedCost(texture) <= SystemInfo.graphicsMemorySize * 1048576L / 8)
                    missing = texture;
                return texture;
            }

            foreach (LightmapData data in lightmaps)
            {
                data.lightmapColor = Swap(data.lightmapColor);
                data.lightmapDir = Swap(data.lightmapDir);
            }

            if (changed)
                LightmapSettings.lightmaps = lightmaps;

            foreach (Texture2D copy in bakedFrom.Keys.Where(copy => !used.Contains(copy)).ToArray())
                ForgetBaked(copy);

            if (missing != null && !baking)
                StartCoroutine(SmoothBaked(missing));
        }

        private static bool BakedHdr(Texture2D texture) =>
            GraphicsFormatUtility.IsHDRFormat(texture.graphicsFormat);

        private static long BakedCost(Texture2D texture) => (long)texture.width * texture.height * (BakedHdr(texture) ? 8 : 4) * 4 / 3;

        // Done in tiles over several frames so a change of the time of day does not stutter
        private System.Collections.IEnumerator SmoothBaked(Texture2D source)
        {
            const int tiles = 4;
            baking = true;
            int width = source.width, height = source.height;
            bool hdr = BakedHdr(source);
            GraphicsFormat format = hdr ? GraphicsFormat.R16G16B16A16_SFloat :
                GraphicsFormatUtility.IsSRGBFormat(source.graphicsFormat) ? GraphicsFormat.R8G8B8A8_SRGB : GraphicsFormat.R8G8B8A8_UNorm;

            RenderTexture edges = new RenderTexture(width, height, 0, GraphicsFormat.R16G16B16A16_SFloat) { filterMode = FilterMode.Point };
            RenderTexture smooth = new RenderTexture(new RenderTextureDescriptor(width, height, format, 0) { useMipMap = source.mipmapCount > 1, autoGenerateMips = false });
            CommandBuffer cmd = new CommandBuffer { name = "Lighting Baked Shadows" };
            Texture2D copy = null;
            try
            {
                for (int i = 0; i < tiles * tiles * 2; i++)
                {
                    if (source == null) yield break;
                    bool first = i < tiles * tiles;
                    int tile = i % (tiles * tiles);
                    material.SetTexture("_BakedMap", first ? (Texture)source : edges);
                    material.SetVector("_BakedSize", new Vector4(1f / width, 1f / height, width, height));
                    material.SetFloat("_BakedHdr", hdr ? 1f : 0f);
                    LightingPass.Fill(cmd, material, first ? LightingPass.PassBakedEdges : LightingPass.PassBakedSmooth, first ? edges : smooth,
                        new Rect(tile % tiles * width / tiles, tile / tiles * height / tiles, width / tiles, height / tiles));
                    Graphics.ExecuteCommandBuffer(cmd);
                    cmd.Clear();
                    yield return null;
                }

                if (source == null) yield break;
                if (smooth.useMipMap)
                    smooth.GenerateMips();
                yield return null;
                if (source == null) yield break;
                copy = new Texture2D(width, height, format, smooth.mipmapCount, TextureCreationFlags.DontInitializePixels | TextureCreationFlags.DontUploadUponCreate |
                    (smooth.useMipMap ? TextureCreationFlags.MipChain : TextureCreationFlags.None))
                {
                    name = source.name, filterMode = source.filterMode, wrapMode = source.wrapMode, anisoLevel = source.anisoLevel, hideFlags = HideFlags.HideAndDontSave
                };
                copy.Apply(false, true);
                Graphics.CopyTexture(smooth, copy);
                baked[source] = copy;
                bakedFrom[copy] = source;
                bakedBytes += BakedCost(copy);
                nextBaked = 0f;
            }
            finally
            {
                baking = false;
                cmd.Release();
                if (material != null)
                    material.SetTexture("_BakedMap", null);
                edges.Release();
                Destroy(edges);
                smooth.Release();
                Destroy(smooth);
            }
        }

        private void ForgetBaked(Texture2D copy)
        {
            bakedBytes -= BakedCost(copy);
            baked.Remove(bakedFrom[copy]);
            bakedFrom.Remove(copy);
            Destroy(copy);
        }

        private void RestoreBaked()
        {
            if (bakedFrom.Count == 0) return;

            Texture2D Original(Texture2D texture) => texture != null && bakedFrom.TryGetValue(texture, out Texture2D original) ? original : texture;
            LightmapData[] lightmaps = LightmapSettings.lightmaps;
            foreach (LightmapData data in lightmaps)
            {
                data.lightmapColor = Original(data.lightmapColor);
                data.lightmapDir = Original(data.lightmapDir);
            }
            LightmapSettings.lightmaps = lightmaps;

            foreach (Texture2D copy in bakedFrom.Keys.ToArray())
                ForgetBaked(copy);
            if (BetterDayNightManager.instance != null)
                BetterDayNightManager.instance.RequestRepopulateLightmaps();
        }

        #endregion

        #region Rain

        private bool lensOpen;

        private void UpdateRain(Vector3 head)
        {
            BetterDayNightManager clock = BetterDayNightManager.instance;
            bool wet = clock != null && clock.CurrentWeather() == BetterDayNightManager.WeatherType.Raining;
            bool raining = LightingDriver.CustomRain && wet;
            storm = Mathf.MoveTowards(storm, wet ? 1f : 0f, Time.unscaledDeltaTime / 6f);

            if ((raining || LightingDriver.CustomSnow) && Time.time >= nextRainScan)
            {
                nextRainScan = Time.time + 2f;
                if (particleKinds.Count > 16384)
                    particleKinds.Clear();
                int unknown = 0;
                foreach (ParticleSystemRenderer particles in FindObjectsByType<ParticleSystemRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    int id = particles.GetInstanceID();
                    if (!particleKinds.TryGetValue(id, out int kind))
                    {
                        // The rest gets its turn in the next frames
                        if (++unknown > 64)
                        {
                            nextRainScan = 0f;
                            continue;
                        }
                        string particleName = particles.name;
                        particleKinds[id] = kind = (RainName.IsMatch(particleName) ? 1 : 0) | (SnowName.IsMatch(particleName) ? 2 : 0);
                    }
                    if (kind == 0 || !particles.enabled) continue;
                    if (raining && (kind & 1) != 0 && !rainRenderers.Contains(particles))
                        rainRenderers.Add(particles);
                    if (LightingDriver.CustomSnow && (kind & 2) != 0 && !snowRenderers.Contains(particles))
                        snowRenderers.Add(particles);
                }
            }

            bool here = false;
            foreach (ParticleSystemRenderer particles in rainRenderers)
            {
                if (particles == null) continue;
                particles.enabled = !raining;
                here |= particles.gameObject.activeInHierarchy;
            }

            if (!raining)
                rainRenderers.Clear();

            bool snowing = false;
            foreach (ParticleSystemRenderer particles in snowRenderers)
            {
                if (particles == null) continue;
                // The game snows in place of rain, and Enable Snow switches its weather script off
                if (!snowWeather.TryGetValue(particles, out TimeOfDayDependentAudio weather) || weather == null)
                    snowWeather[particles] = weather = particles.GetComponentInParent<TimeOfDayDependentAudio>(true);
                bool replace = LightingDriver.CustomSnow && weather != null && (wet || !weather.enabled);
                particles.enabled = !replace;
                snowing |= replace && particles.gameObject.activeInHierarchy;
            }

            if (!LightingDriver.CustomSnow)
            {
                snowRenderers.Clear();
                snowWeather.Clear();
            }

            float dt = Time.unscaledDeltaTime;
            rain = Mathf.MoveTowards(rain, raining && here && !snowing ? 1f : 0f, dt / 4f);
            lens = Mathf.MoveTowards(lens, LightingDriver.LensRain && rain > 0.2f && lensOpen ? 1f : 0f, dt / 1.5f);

            material.SetFloat("_Rain", rain);
            material.SetFloat("_LensRain", lens);

            snow = Mathf.MoveTowards(snow, snowing ? 1f : 0f, dt / 4f);
            material.SetFloat("_Snow", snow);
            pass.falling = rain > 0f || lens > 0f || snow > 0f;
        }

        #endregion

        #region Sky

        public static string[] SkyNames()
        {
            List<string> names = new List<string> { SkyOff, SkyProcedural };
            try
            {
                if (Directory.Exists(SkyFolder))
                    names.AddRange(Directory.GetFiles(SkyFolder).Where(IsSky).Select(Path.GetFileName).OrderBy(name => name, StringComparer.OrdinalIgnoreCase));
            }
            catch (Exception e)
            {
                Logs.Debug(e);
            }

            return names.ToArray();
        }

        private static bool IsSky(string path)
        {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            return extension == ".hdr" || extension == ".png" || extension == ".jpg" || extension == ".jpeg";
        }

        private void UpdateSky()
        {
            string wanted = LightingDriver.Sky;
            if (wanted != skyLoaded)
            {
                skyLoaded = wanted;
                skyTask = null;
                if (skyTexture != null) Destroy(skyTexture);
                skyTexture = null;

                if (wanted != SkyOff && wanted != SkyProcedural)
                    LoadSky(wanted);
            }

            if (skyTask != null && skyTask.IsCompleted)
            {
                Task<Radiance> done = skyTask;
                skyTask = null;
                if (done.IsFaulted || done.Result == null)
                {
                    Logs.LogError($"Shaders: could not read sky {skyLoaded}: {done.Exception?.GetBaseException().Message}");
                    Notifications.SendFormat("red", "ERROR", "Could not read that sky file.");
                }
                else if (done.Result.Name == skyLoaded)
                {
                    skyTexture = new Texture2D(done.Result.Width, done.Result.Height, TextureFormat.RGBAHalf, false, true);
                    skyTexture.SetPixelData(done.Result.Pixels, 0);
                    FinishSky();
                }
            }

            bool show = skyLoaded == SkyProcedural || skyTexture != null;
            pass.sky = show;
            pass.pictureSky = skyLoaded != SkyProcedural;
            material.SetFloat("_SkyMode", !show ? 0f : skyLoaded == SkyProcedural ? 1f : 2f);
            material.SetFloat("_SkyRotation", LightingDriver.SkyRotation / 360f);
            material.SetFloat("_SkyExposure", LightingDriver.SkyExposure);

            if (!show)
            {
                pass.skyMap?.Dispose();
                pass.skyMap = null;
                RestoreDomes();
                return;
            }

            if (skyScanned >= skyScanning.Length && Time.time >= nextSkyScan)
            {
                nextSkyScan = Time.time + 20f;
                skyScanning = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                skyScanned = 0;
                skyMaterials.Clear();
            }

            int stop = Mathf.Min(skyScanning.Length, skyScanned + (domes.Count == 0 ? 2000 : 250));
            for (; skyScanned < stop; skyScanned++)
            {
                MeshRenderer renderer = skyScanning[skyScanned];
                if (renderer == null || !renderer.enabled) continue;
                Material sky = renderer.sharedMaterial;
                if (sky == null) continue;
                if (!skyMaterials.TryGetValue(sky, out bool isSky))
                    skyMaterials[sky] = isSky = sky.name.StartsWith("newsky", StringComparison.OrdinalIgnoreCase) || sky.name.IndexOf("skybox", StringComparison.OrdinalIgnoreCase) >= 0;
                if (isSky && !domes.Contains(renderer))
                    domes.Add(renderer);
            }
            if (skyScanned >= skyScanning.Length && skyScanning.Length > 0)
            {
                skyScanning = Array.Empty<MeshRenderer>();
                skyScanned = 0;
            }

            foreach (Renderer dome in domes)
            {
                if (dome != null)
                    dome.enabled = false;
            }
        }

        private void LoadSky(string file)
        {
            string path = Path.Combine(SkyFolder, Path.GetFileName(file));
            if (!File.Exists(path)) return;

            if (Path.GetExtension(path).Equals(".hdr", StringComparison.OrdinalIgnoreCase))
            {
                skyTask = Task.Run(() => ReadRadiance(path, file));
                return;
            }

            skyTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (skyTexture.LoadImage(File.ReadAllBytes(path)))
                FinishSky();
            else
            {
                Destroy(skyTexture);
                skyTexture = null;
            }
        }

        private void FinishSky()
        {
            skyTexture.wrapModeU = TextureWrapMode.Repeat;
            skyTexture.wrapModeV = TextureWrapMode.Clamp;
            skyTexture.filterMode = FilterMode.Bilinear;
            skyTexture.Apply(false, true);
            material.SetTexture("_SkyTex", skyTexture);
        }

        public static Radiance ReadRadiance(string path, string name)
        {
            byte[] data = File.ReadAllBytes(path);
            int at = 0;

            string Line()
            {
                int start = at;
                while (at < data.Length && data[at] != '\n') at++;
                string line = System.Text.Encoding.ASCII.GetString(data, start, at - start).TrimEnd('\r');
                at++;
                return line;
            }

            if (!Line().StartsWith("#?"))
                throw new InvalidDataException("not a Radiance file");
            while (at < data.Length && Line().Length > 0) { }

            string[] size = Line().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (size.Length != 4 || size[0] != "-Y" || size[2] != "+X")
                throw new InvalidDataException("unsupported orientation");

            int height = int.Parse(size[1]);
            int width = int.Parse(size[3]);
            if (width < 8 || height < 1 || width > 16384 || height > 8192)
                throw new InvalidDataException("unsupported size");

            int shrink = Mathf.Max(1, Mathf.CeilToInt(width / 4096f));
            Radiance sky = new Radiance { Width = width / shrink, Height = height / shrink, Name = name };
            sky.Pixels = new ushort[sky.Width * sky.Height * 4];
            byte[] row = new byte[width * 4];

            for (int y = 0; y < height; y++)
            {
                bool packed = data[at] == 2 && data[at + 1] == 2 && ((data[at + 2] << 8) | data[at + 3]) == width;
                if (packed)
                {
                    at += 4;
                    for (int channel = 0; channel < 4; channel++)
                    {
                        int x = 0;
                        while (x < width)
                        {
                            int run = data[at++];
                            bool repeat = run > 128;
                            if (repeat) run -= 128;
                            if (run == 0 || x + run > width) throw new InvalidDataException("damaged row");
                            for (int i = 0; i < run; i++)
                                row[(x + i) * 4 + channel] = data[repeat ? at : at + i];
                            at += repeat ? 1 : run;
                            x += run;
                        }
                    }
                }
                else
                {
                    Buffer.BlockCopy(data, at, row, 0, row.Length);
                    at += row.Length;
                }

                if (y % shrink != 0 || y / shrink >= sky.Height) continue;
                int target = (sky.Height - 1 - y / shrink) * sky.Width * 4;
                for (int x = 0; x < sky.Width; x++)
                {
                    int from = x * shrink * 4;
                    float scale = row[from + 3] == 0 ? 0f : (float)Math.Pow(2, row[from + 3] - 136);
                    for (int channel = 0; channel < 3; channel++)
                        sky.Pixels[target++] = Mathf.FloatToHalf(Math.Min(row[from + channel] * scale, 60000f));
                    sky.Pixels[target++] = 15360;
                }
            }

            return sky;
        }

        private void RestoreDomes()
        {
            if (domes.Count == 0) return;
            foreach (Renderer dome in domes)
            {
                if (dome != null)
                    dome.enabled = true;
            }
            domes.Clear();
            skyScanning = Array.Empty<MeshRenderer>();
            skyScanned = 0;
            nextSkyScan = 0f;
        }

        #endregion

        #region Emissive

        private void UpdateEmissive()
        {
            bool wanted = LightingDriver.On(LightingDriver.Bloom) > 0f && !LightingDriver.BloomBright;
            pass.emissive.Clear();
            pass.emissiveMask = wanted;
            if (!wanted) return;

            if (scanned >= scanning.Length && Time.time >= nextEmissiveScan)
            {
                nextEmissiveScan = Time.time + (LightingDriver.Fast ? 60f : LightingDriver.Quality > LightingDriver.QualityMax ? 30f : 15f);
                scanning = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                scanned = 0;
                found = new List<LightingPass.EmissiveDraw>();
                glows.Clear();
            }

            int stop = Mathf.Min(scanning.Length, scanned + (LightingDriver.Fast ? 100 : 250));
            for (; scanned < stop; scanned++)
            {
                Renderer renderer = scanning[scanned];
                if (renderer == null || !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;

                renderer.GetSharedMaterials(shared);
                for (int i = 0; i < shared.Count; i++)
                {
                    if (shared[i] == null) continue;
                    if (!glows.TryGetValue(shared[i], out bool glow))
                        glows[shared[i]] = glow = shared[i].renderQueue < 3000 && RealisticTextures.Glows(shared[i]);
                    if (glow)
                        found.Add(new LightingPass.EmissiveDraw { Renderer = renderer, Submesh = i });
                }

                if (scanned == scanning.Length - 1)
                {
                    glowing.Clear();
                    glowing.AddRange(found);
                    glows.Clear();
                    scanning = Array.Empty<Renderer>();
                    scanned = 0;
                    break;
                }
            }

            foreach (LightingPass.EmissiveDraw draw in glowing)
            {
                if (draw.Renderer == null || !draw.Renderer.isVisible || !draw.Renderer.enabled) continue;
                pass.emissive.Add(draw);
                if (pass.emissive.Count == (LightingDriver.Fast ? MaxEmissive / 4 : MaxEmissive)) break;
            }
        }

        #endregion

        #region Players

        private void UpdatePlayers()
        {
            pass.players.Clear();
            if (!pass.playerMask) return;

            if (Time.time >= nextPlayerScan)
            {
                nextPlayerScan = Time.time + 1f;
                playerParts.Clear();
                foreach (VRRig rig in LightingDriver.AllRigs())
                {
                    rig.GetComponentsInChildren(rigRenderers);
                    foreach (Renderer renderer in rigRenderers)
                    {
                        if (!(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;

                        renderer.GetSharedMaterials(shared);
                        for (int i = 0; i < shared.Count; i++)
                        {
                            if (shared[i] != null && shared[i].renderQueue < 3000)
                                playerParts.Add(new LightingPass.EmissiveDraw { Renderer = renderer, Submesh = i });
                        }
                    }
                }
            }

            foreach (LightingPass.EmissiveDraw part in playerParts)
            {
                if (part.Renderer != null && part.Renderer.isVisible && part.Renderer.enabled && part.Renderer.gameObject.activeInHierarchy)
                    pass.players.Add(part);
            }
        }

        #endregion

        #region Slippery surfaces

        // Slipperiness belongs to the colliders. Most of the map's visible meshes are merged and no longer carry it.
        private void UpdateSlippery(Vector3 head)
        {
            if (LightingDriver.On(LightingDriver.SlipReflection) <= 0f && LightingDriver.On(LightingDriver.RoughnessMap) <= 0f)
            {
                pass.gloss.Clear();
                slippery.Clear();
                nearbyCount = nearbyNext = 0;
                return;
            }

            if (nearbyNext >= nearbyCount && (Time.time >= nextSlipScan || (head - slipCenter).sqrMagnitude > 8f * 8f || pass.gloss.Count == 0 && Time.time >= nextSlipScan - (LightingDriver.Fast ? 4f : 8f)))
            {
                nextSlipScan = Time.time + 10f;
                slipCenter = head;
                if (slides.Count > 2048)
                    slides.Clear();
                nearbyCount = Physics.OverlapSphereNonAlloc(head, SlipRange, nearby, BlockingLayers(), QueryTriggerInteraction.Ignore);
                nearbyNext = 0;
                slippery.Clear();
            }

            if (nearbyNext >= nearbyCount) return;

            int end = Mathf.Min(nearbyNext + (LightingDriver.Fast ? 60 : 250), nearbyCount);
            for (; nearbyNext < end; nearbyNext++)
            {
                if (nearby[nearbyNext] != null)
                    AddSlippery(nearby[nearbyNext]);
                nearby[nearbyNext] = null;
            }

            if (nearbyNext < nearbyCount) return;
            pass.gloss.Clear();
            pass.gloss.AddRange(slippery);
        }

        private void AddSlippery(Collider collider)
        {
            List<GTPlayer.MaterialData> surfaces = References.Player.materialData;
            float Slide(int index) => index >= 0 && index < surfaces.Count && surfaces[index].overrideSlidePercent ? surfaces[index].slidePercent : 0f;

            MeshCollider meshCollider = collider as MeshCollider;
            Mesh mesh = meshCollider != null ? meshCollider.sharedMesh : null;

            if (collider.TryGetComponent(out GorillaSurfaceOverride surface))
            {
                float slide = surface.slidePercentageOverride >= 0f ? surface.slidePercentageOverride : Slide(surface.overrideIndex);
                if (slide < 0.1f) return;

                if (mesh != null)
                {
                    for (int i = 0; i < mesh.subMeshCount; i++)
                        AddGloss(mesh, collider.transform.localToWorldMatrix, i, slide);
                }
                else if (collider is BoxCollider box)
                {
                    if (cube == null)
                        cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                    AddGloss(cube, box.transform.localToWorldMatrix * Matrix4x4.TRS(box.center, Quaternion.identity, box.size), 0, slide);
                }
                return;
            }

            if (mesh == null || meshCollider.convex || !collider.TryGetComponent(out Renderer renderer)) return;

            renderer.GetSharedMaterials(shared);
            for (int i = 0; i < shared.Count && i < mesh.subMeshCount; i++)
            {
                if (shared[i] == null) continue;
                if (!slides.TryGetValue(shared[i], out float slide))
                {
                    string surfaceName = shared[i].name;
                    if (surfaceName.EndsWith("Uber"))
                        surfaceName = surfaceName.Substring(0, surfaceName.Length - 4);
                    slides[shared[i]] = slide = Slide(surfaces.FindIndex(entry => entry.matName == surfaceName));
                }
                if (slide >= 0.1f)
                    AddGloss(mesh, collider.transform.localToWorldMatrix, i, slide);
            }
        }

        private void AddGloss(Mesh mesh, Matrix4x4 matrix, int submesh, float slide)
        {
            Vector3 size = mesh.bounds.extents, reach = Vector3.zero;
            for (int row = 0; row < 3; row++)
                reach[row] = Mathf.Abs(matrix[row, 0]) * size.x + Mathf.Abs(matrix[row, 1]) * size.y + Mathf.Abs(matrix[row, 2]) * size.z;
            slippery.Add(new LightingPass.GlossDraw { Mesh = mesh, Matrix = matrix, Submesh = submesh, Gloss = Mathf.Clamp01(slide), Bounds = new Bounds(matrix.MultiplyPoint3x4(mesh.bounds.center), reach * 2f) });
        }

        #endregion

        #region Planar reflections

        private void OnBeforeRender()
        {
            if (this == null || material == null || pass == null || mirrorFails >= 5) return;

            try
            {
                RenderMirrors();
                RenderProbe();
                mirrorFails = 0;
            }
            catch (Exception e)
            {
                mirrorFails++;
                Logs.LogError($"Shaders: planar reflection failed: {e.Message}");
            }
        }

        private void RenderMirrors()
        {
            cameras.Clear();
            foreach (Camera seen in pass.viewed)
            {
                if (seen != null && seen.isActiveAndEnabled && seen != mirror && seen != probe)
                    cameras.Add(seen);
            }
            pass.viewed.Clear();
            // VR needs two pictures, so it picks first
            cameras.Sort((a, b) => b.stereoEnabled.CompareTo(a.stereoEnabled));

            for (int i = 0; i < MaxViews; i++)
                mirrorEyes[i] = Vector4.zero;

            float planarFloor = LightingDriver.PlanarFloor ? LightingDriver.On(LightingDriver.Planar) : 0f;
            int slot = 0;
            int used = -1;
            mirrorDrawn = false;

            if (LightingDriver.On(LightingDriver.Planar) > 0f && !LightingDriver.Fast && cameras.Count > 0)
            {
                Vector3 head = cameras[0].transform.position;
                int count = Mathf.Min(MaxWater, water.Count);
                for (int i = 0; i < count && used < 0; i++)
                {
                    Bounds sheet = water[i];
                    if (head.y <= sheet.max.y) continue;
                    sheet.SetMinMax(new Vector3(sheet.min.x, sheet.max.y - 0.05f, sheet.min.z), sheet.max);
                    if (sheet.SqrDistance(head) > 70f * 70f) continue;

                    foreach (Camera view in cameras)
                    {
                        GeometryUtility.CalculateFrustumPlanes(view, frustum);
                        if (GeometryUtility.TestPlanesAABB(frustum, sheet)) { used = i; break; }
                    }
                }

                bool floor = used < 0 && planarFloor > 0f && hasFloor;
                if (used >= 0 || floor)
                {
                    float height = used >= 0 ? water[used].max.y : floorY;
                    Bounds shown = used >= 0 ? water[used] : default;
                    if (used >= 0)
                        shown.SetMinMax(new Vector3(shown.min.x - 1f, shown.max.y - 0.5f, shown.min.z - 1f), shown.max + Vector3.one * 0.5f);
                    foreach (Camera view in cameras)
                    {
                        if (used >= 0)
                        {
                            GeometryUtility.CalculateFrustumPlanes(view, frustum);
                            if (!GeometryUtility.TestPlanesAABB(frustum, shown)) continue;
                        }
                        if (slot + (view.stereoEnabled ? 2 : 1) > MaxViews) continue;
                        if (!MirrorDue(view, slot, height))
                        {
                            Vector3 side = view.stereoEnabled ? view.transform.right * (view.stereoSeparation * 0.5f) : Vector3.zero;
                            KeepMirror(slot++, view.transform.position - side, height);
                            if (view.stereoEnabled)
                                KeepMirror(slot++, view.transform.position + side, height);
                            continue;
                        }
                        mirrorDrawn = true;
                        if (view.stereoEnabled)
                        {
                            Vector3 half = view.transform.right * (view.stereoSeparation * 0.5f);
                            RenderMirror(view, slot++, view.transform.position - half, view.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left), height, 0.4f);
                            RenderMirror(view, slot++, view.transform.position + half, view.GetStereoProjectionMatrix(Camera.StereoscopicEye.Right), height, 0.4f);
                        }
                        else
                            RenderMirror(view, slot++, view.transform.position, view.projectionMatrix, height, 0.5f);
                    }
                }

                if (!floor)
                    planarFloor = 0f;
            }
            else if (LightingDriver.On(LightingDriver.Planar) <= 0f || LightingDriver.Fast)
                FreeMirrors();

            for (int i = 0; i < MaxWater; i++)
                waterMin[i].w = i == used ? 1f : 0f;

            material.SetVectorArray("_WaterMin", waterMin);
            material.SetVectorArray("_PlanarEye", mirrorEyes);
            material.SetMatrixArray("_PlanarVP", mirrorMatrices);
            material.SetFloat("_PlanarFloor", slot > 0 ? planarFloor : 0f);
            material.SetFloat("_FloorY", floorY);
        }

        private void FreeMirrors()
        {
            if (mirror != null)
                mirror.targetTexture = null;
            for (int i = 0; i < MaxViews; i++)
            {
                mirrorShots[i] = default;
                if (mirrorTextures[i] == null) continue;
                mirrorTextures[i].Release();
                Destroy(mirrorTextures[i]);
                mirrorTextures[i] = null;
            }
        }

        // One side of a cube map per step. It does not depend on where the player looks, so reflections hold still.
        private void RenderProbe()
        {
            bool wanted = cameras.Count > 0 && ((pass.gloss.Count > 0 && LightingDriver.On(LightingDriver.SlipReflection) > 0f) ||
                (water.Count > 0 && LightingDriver.On(LightingDriver.Planar) > 0f && (LightingDriver.Fast || water.Count > 1)));
            if (!wanted)
            {
                probeSide = 0;
                material.SetFloat("_ProbeReady", 0f);
                return;
            }

            bool ready = probeSide >= 6;
            bool seen = pass.reflecting;
            pass.reflecting = false;
            if (ready && !seen && LightingDriver.Fast) return;
            if (ready && Time.unscaledTime < nextProbe) return;
            // Not in the same frame as a mirror if that can be helped
            if (LightingDriver.PlanarRate > 0 && mirrorDrawn && Time.unscaledTime < nextProbe + 0.1f) return;
            // With all sides taken there is nothing to redo until the player has moved on or the light has changed
            if (probeSide == 6 && (cameras[0].transform.position - probe.transform.position).sqrMagnitude < (LightingDriver.Fast ? (water.Count > 0 && water[0].SqrDistance(probe.transform.position) < 400f ? 16f : 64f) : 0.25f) &&
                Time.unscaledTime - probeTime < (LightingDriver.Fast ? 30f : 2f)) return;
            nextProbe = Time.unscaledTime + (LightingDriver.Fast ? 0.35f : LightingDriver.Quality == LightingDriver.QualityMedium ? 0.25f : 0.12f);

            if (probe == null)
            {
                GameObject holder = new GameObject("Lighting_ProbeCamera");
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
                pass.probeCamera = probe;

                probeCube = new RenderTexture(128, 128, 24, RenderTextureFormat.RGB111110Float)
                {
                    dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = false,
                    filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave
                };
                material.SetTexture("_ProbeCube", probeCube);
            }

            Camera view = cameras[0];
            // Every side has to be taken from one spot, or the sides do not line up
            if (probeSide % 6 == 0)
            {
                probe.transform.position = view.transform.position;
                probeTime = Time.unscaledTime;
            }
            // Far enough out to leave the player's own body out of the picture
            probe.nearClipPlane = 0.8f;
            probe.farClipPlane = ReflectionRange(view.farClipPlane, 150f, 80f);
            probe.cullingMask = view.cullingMask & ~LightingPass.OverlayMask;
            probe.clearFlags = view.clearFlags == CameraClearFlags.Nothing ? CameraClearFlags.Skybox : view.clearFlags;
            probe.backgroundColor = view.backgroundColor;
            probe.RenderToCubemap(probeCube, 1 << (probeSide % 6));

            probeSide = probeSide == 11 ? 6 : probeSide + 1;
            if (probeSide < 6) return;
            probeCube.GenerateMips();
            material.SetVector("_ProbePosition", probe.transform.position);
            material.SetFloat("_ProbeReady", 1f);
        }

        // The game's own sky is a mesh far away, so only the shader's sky leaves room to stop earlier
        private float ReflectionRange(float far, float high, float medium) =>
            !pass.sky || LightingDriver.Quality == LightingDriver.QualityMax ? far : Mathf.Min(far, LightingDriver.Quality == LightingDriver.QualityHigh ? high : medium);

        // Both eyes of a view are always drawn together. Large movements do not wait, so the older picture never runs out at the edges.
        private bool MirrorDue(Camera view, int slot, float height)
        {
            int rate = LightingDriver.PlanarRate;
            if (rate <= 0) return true;

            MirrorShot shot = mirrorShots[view.stereoEnabled ? slot + 1 : slot];
            if (shot.View != view || Mathf.Abs(shot.Height - height) > 0.01f || (view.transform.position - shot.Position).sqrMagnitude > MirrorMove * MirrorMove ||
                Quaternion.Angle(view.transform.rotation, shot.Rotation) > MirrorTurn) return true;

            // Another view that was drawn in this frame goes first
            return Time.unscaledTime - shot.Time + Time.unscaledDeltaTime * 0.5f >= (mirrorDrawn ? 2f : 1f) / rate;
        }

        // The picture stays where it was taken. What it shows is taken to be MirrorReach times as far away as the water, so it hardly slides when the eye moves.
        private void KeepMirror(int slot, Vector3 eye, float height)
        {
            Matrix4x4 spread = Matrix4x4.Scale(Vector3.one * MirrorReach);
            spread.SetColumn(3, new Vector4(eye.x, 2f * height - eye.y, eye.z, 0f) * (1f - MirrorReach) + new Vector4(0f, 0f, 0f, 1f));
            mirrorEyes[slot] = new Vector4(eye.x, eye.y, eye.z, 1f);
            mirrorMatrices[slot] = mirrorShots[slot].Matrix * spread;
        }

        private void RenderMirror(Camera view, int slot, Vector3 eye, Matrix4x4 projection, float height, float scale)
        {
            if (mirror == null)
            {
                GameObject holder = new GameObject("Lighting_MirrorCamera");
                holder.transform.SetParent(transform, false);
                mirror = holder.AddComponent<Camera>();
                mirror.enabled = false;
                UniversalAdditionalCameraData data = mirror.GetUniversalAdditionalCameraData();
                data.renderShadows = false;
                data.renderPostProcessing = false;
                data.allowXRRendering = false;
                pass.planarCamera = mirror;
            }

            scale *= LightingDriver.Quality == LightingDriver.QualityMax ? 1.6f : LightingDriver.Quality == LightingDriver.QualityMedium ? 0.6f : 1f;
            if (LightingDriver.PlanarRate > 0)
            {
                scale *= MirrorMargin;
                projection = Matrix4x4.Scale(new Vector3(1f / MirrorMargin, 1f / MirrorMargin, 1f)) * projection;
            }
            int tall = Mathf.Clamp((int)(view.pixelHeight * scale), 128, LightingDriver.Quality == LightingDriver.QualityMax ? 1440 : 900);
            int wide = Mathf.Clamp((int)(tall * (view.pixelWidth / (float)Mathf.Max(1, view.pixelHeight))), 128, LightingDriver.Quality == LightingDriver.QualityMax ? 2560 : 1600);
            RenderTexture texture = mirrorTextures[slot];
            if (texture == null || texture.width != wide || texture.height != tall)
            {
                if (texture != null)
                {
                    mirror.targetTexture = null;
                    texture.Release();
                    Destroy(texture);
                }
                mirrorTextures[slot] = texture = new RenderTexture(wide, tall, 24, RenderTextureFormat.RGB111110Float) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            }

            Quaternion rotation = view.transform.rotation;
            Vector3 forward = rotation * Vector3.forward;
            Vector3 up = rotation * Vector3.up;

            mirror.transform.SetPositionAndRotation(new Vector3(eye.x, 2f * height - eye.y, eye.z),
                Quaternion.LookRotation(new Vector3(forward.x, -forward.y, forward.z), new Vector3(up.x, -up.y, up.z)));
            mirror.nearClipPlane = view.nearClipPlane;
            mirror.farClipPlane = ReflectionRange(view.farClipPlane, 250f, 120f);
            mirror.cullingMask = view.cullingMask;
            mirror.clearFlags = view.clearFlags == CameraClearFlags.Nothing ? CameraClearFlags.Skybox : view.clearFlags;
            mirror.backgroundColor = view.backgroundColor;
            mirror.stereoTargetEye = StereoTargetEyeMask.None;
            mirror.allowMSAA = false;
            mirror.allowHDR = false;
            mirror.useOcclusionCulling = false;

            // The view's own projection reaches further than the picture has to
            if (mirror.farClipPlane < view.farClipPlane)
            {
                float close = view.nearClipPlane, far = mirror.farClipPlane;
                projection.m22 = -(far + close) / (far - close);
                projection.m23 = -2f * far * close / (far - close);
            }

            Matrix4x4 reflect = Matrix4x4.identity;
            reflect.m11 = -1f;
            reflect.m13 = 2f * height;

            // Mirroring turns triangles inside out, so the picture is also flipped sideways
            Matrix4x4 look = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f)) * Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) *
                Matrix4x4.TRS(eye, rotation, Vector3.one).inverse * reflect;
            projection.m02 = -projection.m02;

            mirror.worldToCameraMatrix = look;
            mirror.projectionMatrix = projection;

            Vector3 point = look.MultiplyPoint(new Vector3(0f, height + 0.03f, 0f));
            Vector3 normal = look.MultiplyVector(Vector3.up).normalized;
            mirror.projectionMatrix = mirror.CalculateObliqueMatrix(new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(point, normal)));
            mirror.targetTexture = texture;
            mirror.Render();

            mirrorEyes[slot] = new Vector4(eye.x, eye.y, eye.z, 1f);
            mirrorMatrices[slot] = projection * look;
            mirrorShots[slot] = new MirrorShot { View = view, Position = view.transform.position, Rotation = rotation, Height = height, Time = Time.unscaledTime, Matrix = mirrorMatrices[slot] };
            material.SetTexture(mirrorNames[slot], texture);
        }

        #endregion

        private void OnDestroy()
        {
            RealisticTextures.Sun = null;
            Application.onBeforeRender -= OnBeforeRender;
            RenderPipelineManager.beginCameraRendering -= OnCamera;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnScene;

            ShowSheets();
            SetGameTint(true);
            RestoreBaked();
            FreeWater();

            foreach (ParticleSystemRenderer particles in rainRenderers.Concat(snowRenderers))
            {
                if (particles != null)
                    particles.enabled = true;
            }

            RestoreDomes();
            sunMap?.Dispose();
            farSunMap?.Dispose();
            rainMap?.Dispose();

            if (probeCube != null)
            {
                probeCube.Release();
                Destroy(probeCube);
            }
            if (skyTexture != null) Destroy(skyTexture);
            FreeMirrors();
        }
    }
}
