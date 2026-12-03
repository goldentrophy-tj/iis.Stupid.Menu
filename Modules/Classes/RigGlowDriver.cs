/*
 * ii's Stupid Menu  Modules/Classes/RigGlowDriver.cs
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
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes
{
    // Every rig blooms in its own colour, only on the local screen. Four additive layers (aura behind the rig, haze, core and
    // streak over the scene), coloured light pools on nearby surfaces and smoother rig textures. Everything is put back on destroy.
    [DefaultExecutionOrder(32000)]
    public class RigGlowDriver : MonoBehaviour
    {
        private const bool SurfaceGlow = true;
        private const float GlowRange = 3f;
        private const float GlowStrength = 0.4f;
        private const bool HandGlow = true;
        private const float HandRange = 1.8f;
        private const float HandStrength = 0.6f;
        private const float BodyPoolMinSize = 0.45f;
        private const float HandPoolMinSize = 0.3f;
        private const float PoolSpread = 0.4f;
        private const float MaxPoolSize = 1.3f;
        private const float LocalBodyScale = 0.35f;
        private const float OverlapCap = 1.8f;
        private const float MaxLightDistance = 40f;
        private const bool Halo = true;
        private const float AuraSize = 1.0f;
        private const float AuraStrength = 0.55f;
        private const float HazeSize = 2.2f;
        private const float HazeStrength = 0.14f;
        private const float CoreSize = 0.62f;
        private const float CoreStrength = 0.24f;
        private const float CoreWhite = 0.55f;
        private const float StreakWidth = 2.6f;
        private const float StreakHeight = 0.28f;
        private const float StreakStrength = 0.2f;
        private const float OverlayDistance = 0.6f;
        private const float HandHaloScale = 0.32f;
        private const float HandHaloShare = 0.6f;
        private const bool LavaGlow = true;
        private static readonly Color LavaColor = new Color(1f, 0.38f, 0.04f);
        private static readonly Color LavaHot = new Color(1f, 0.82f, 0.35f);
        private const float LavaGlowStrength = 0.45f;
        private const float LavaStreakScale = 0.4f;
        private const float LavaFlicker = 0.1f;
        private const float BlackThreshold = 0.18f;
        private static readonly Color DarkGlowColor = new Color(0.42f, 0.44f, 0.6f);
        private const float DarkGlowStrength = 0.4f;
        private const float HaloBehind = 0.35f;
        private const bool SmoothTextures = true;
        private const int AnisoLevel = 16;
        private const float CenterSmoothing = 0.08f;
        private const float HandSmoothing = 0.02f;
        private const float PoolFollow = 0.05f;
        private const float PoolFadeIn = 0.1f;
        private const float PoolFadeOut = 0.2f;
        private const float HaloFade = 0.2f;
        private const float SurfaceJump = 0.9f;
        private const float TeleportDistance = 3f;
        private const float MaxHandReach = 2.5f;
        private const float RescanInterval = 2f;
        private const float ColorInterval = 0.4f;
        private const int MaxRigs = 20;

        private const int EmittersPerRig = 3;
        private const int SlotCount = 6;
        private const int FanCount = 14;
        private const int MaxJobs = MaxRigs * EmittersPerRig;

        private sealed class TexState
        {
            public Texture Tex;
            public FilterMode Filter;
            public int Aniso;
        }

        private sealed class RendState
        {
            public Renderer R;
            public LightProbeUsage Light;
            public ReflectionProbeUsage Refl;
        }

        private sealed class Pool
        {
            public bool Has;
            public Vector3 Point;
            public Vector3 Normal;
            public float Dist;
            public float Alpha;
        }

        // One light: the body, or one hand
        private sealed class Emitter
        {
            public readonly bool IsHand;
            public bool Valid;
            public Vector3 Pos;
            public float HaloVis;
            public readonly Pool[] Pools = new Pool[SlotCount];

            public Emitter(bool hand)
            {
                IsHand = hand;
                for (int index = 0; index < Pools.Length; index++)
                    Pools[index] = new Pool();
            }

            public void ResetPools()
            {
                foreach (Pool pool in Pools)
                {
                    pool.Has = false;
                    pool.Alpha = 0f;
                }
            }

            public void Reset()
            {
                Valid = false;
                HaloVis = 0f;
                ResetPools();
            }
        }

        private sealed class RigPose
        {
            public VRRig Rig;
            public bool Local;
            public SkinnedMeshRenderer[] Skins;
            public Color Color = Color.white;
            public bool Infected;
            public float GlowScale = 1f;
            public bool CenterValid;
            public Vector3 Center;
            public Transform LeftHand, RightHand;
            public readonly Emitter[] Em = { new Emitter(false), new Emitter(true), new Emitter(true) };

            public void Reset()
            {
                CenterValid = false;
                foreach (Emitter emitter in Em)
                    emitter.Reset();
            }
        }

        private struct Job
        {
            public RigPose Pose;
            public Emitter E;
            public int Id;
            public int First;
            public float Range, Strength, MinSize;
        }

        private readonly Dictionary<Texture, TexState> texs = new Dictionary<Texture, TexState>();
        private readonly HashSet<Material> ignored = new HashSet<Material>();
        private readonly Dictionary<Renderer, RendState> rends = new Dictionary<Renderer, RendState>();
        private readonly Dictionary<VRRig, RigPose> poses = new Dictionary<VRRig, RigPose>();
        private readonly List<VRRig> dead = new List<VRRig>();
        private float nextRescan, nextColor;

        private Mesh glowMesh;
        private Material glowMat;
        private Texture2D glowTex;
        private Vector3[] gv;
        private Vector2[] guv;
        private Color32[] gc;

        private readonly List<Job> jobs = new List<Job>();
        private readonly float[] tmpTarget = new float[SlotCount];
        private readonly Vector3[] tmpPoint = new Vector3[SlotCount];
        private readonly Vector3[] tmpNormal = new Vector3[SlotCount];
        private readonly float[] tmpDist = new float[SlotCount];
        private readonly float[] tmpWeight = new float[SlotCount];
        private NativeArray<RaycastCommand> cmds;
        private NativeArray<RaycastHit> results;
        private RaycastHit[] hits;
        private bool[] hitOk;
        private bool batchFailed;

        private sealed class GlowLayer
        {
            public Mesh Mesh;
            public Material Mat;
            public Texture2D Tex;
            public Vector3[] V;
            public Color32[] C;

            public GlowLayer(string name, Transform parent, Texture2D tex, int quads, int queue)
            {
                Tex = tex;
                V = new Vector3[quads * 4];
                C = new Color32[quads * 4];

                Vector2[] uv = new Vector2[quads * 4];
                int[] triangles = new int[quads * 6];

                for (int quad = 0; quad < quads; quad++)
                {
                    int v = quad * 4;
                    uv[v] = new Vector2(0f, 0f);
                    uv[v + 1] = new Vector2(1f, 0f);
                    uv[v + 2] = new Vector2(0f, 1f);
                    uv[v + 3] = new Vector2(1f, 1f);

                    int t = quad * 6;
                    triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                    triangles[t + 3] = v + 1; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
                }

                Mesh = new Mesh { name = name };
                Mesh.MarkDynamic();
                Mesh.vertices = V;
                Mesh.uv = uv;
                Mesh.colors32 = C;
                Mesh.triangles = triangles;
                Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 5000f);

                Shader shader = FindAdditiveShader();
                if (shader == null)
                    throw new Exception("no unlit transparent shader found");

                Mat = new Material(shader) { mainTexture = tex };
                if (Mat.HasProperty("_TintColor")) Mat.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
                if (Mat.HasProperty("unity_GUIZTestMode")) Mat.SetInt("unity_GUIZTestMode", (int)CompareFunction.LessEqual);
                Mat.renderQueue = queue;

                MakeRendererObject(name, parent, Mesh, Mat);
            }

            public void Clear() =>
                Array.Clear(C, 0, C.Length);

            public void Set(int quad, Vector3 center, Vector3 axisX, Vector3 axisY, Color color, float alpha)
            {
                int v = quad * 4;
                V[v] = center - axisX - axisY;
                V[v + 1] = center + axisX - axisY;
                V[v + 2] = center - axisX + axisY;
                V[v + 3] = center + axisX + axisY;

                Color32 packed = Pack(color, alpha);
                C[v] = packed; C[v + 1] = packed; C[v + 2] = packed; C[v + 3] = packed;
            }

            public void Upload(Vector3 around)
            {
                Mesh.vertices = V;
                Mesh.colors32 = C;
                Mesh.bounds = new Bounds(around, Vector3.one * 300f);
            }

            public void Destroy()
            {
                if (Mesh != null) Object.Destroy(Mesh);
                if (Mat != null) Object.Destroy(Mat);
                if (Tex != null) Object.Destroy(Tex);
            }
        }

        private GlowLayer[] layers;

        private static readonly Vector3[] FanDirs = MakeFan();

        // Straight down, straight up and 12 more directions spread evenly over the sphere
        private static Vector3[] MakeFan()
        {
            Vector3[] directions = new Vector3[FanCount];
            directions[0] = Vector3.down;
            directions[1] = Vector3.up;

            int count = FanCount - 2;
            for (int index = 0; index < count; index++)
            {
                float y = 1f - 2f * (index + 0.5f) / count;
                float radius = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                float phi = index * 2.39996323f;

                directions[index + 2] = new Vector3(Mathf.Cos(phi) * radius, y, Mathf.Sin(phi) * radius);
            }

            return directions;
        }

        private static Color32 Pack(Color color, float alpha) =>
            new Color32((byte)(Mathf.Clamp01(color.r) * 255f), (byte)(Mathf.Clamp01(color.g) * 255f), (byte)(Mathf.Clamp01(color.b) * 255f), (byte)(Mathf.Clamp01(alpha) * 255f));

        private static bool SkipShader(string shaderName)
        {
            string name = shaderName.ToLowerInvariant();
            return name.Contains("skybox") || name.Contains("particle") || name.Contains("sprite") || name.StartsWith("ui/") || name.Contains("gui") || name.Contains("text") || name.Contains("hidden");
        }

        private void Awake()
        {
            if (SurfaceGlow)
            {
                try { BuildPools(); }
                catch (Exception exc) { Logs.LogError($"Rig Glow pool setup failed: {exc.Message}"); }
            }

            if (Halo)
            {
                try { BuildHalos(); }
                catch (Exception exc) { Logs.LogError($"Rig Glow halo setup failed: {exc.Message}"); }
            }
        }

        private void LateUpdate()
        {
            try
            {
                if (Time.time >= nextRescan)
                {
                    nextRescan = Time.time + RescanInterval;
                    Rescan();
                    nextColor = 0f;
                }

                if (Time.time >= nextColor)
                {
                    nextColor = Time.time + ColorInterval;
                    RefreshColors();
                }

                UpdateGlow(Time.deltaTime);
            }
            catch (Exception exc)
            {
                Logs.LogError($"Rig Glow error: {exc.Message}");
            }
        }

        private static Shader FindAdditiveShader() =>
            Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Mobile/Particles/Additive") ?? Shader.Find("UI/Default") ?? Shader.Find("Sprites/Default");

        private static GameObject MakeRendererObject(string name, Transform parent, Mesh mesh, Material material)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;

            MeshRenderer renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;

            return obj;
        }

        private void BuildPools()
        {
            int maxRays = MaxJobs * FanCount;
            hits = new RaycastHit[maxRays];
            hitOk = new bool[maxRays];
            cmds = new NativeArray<RaycastCommand>(maxRays, Allocator.Persistent);
            results = new NativeArray<RaycastHit>(maxRays, Allocator.Persistent);

            int quads = MaxJobs * SlotCount;
            gv = new Vector3[quads * 4];
            guv = new Vector2[quads * 4];
            gc = new Color32[quads * 4];
            int[] triangles = new int[quads * 6];

            for (int quad = 0; quad < quads; quad++)
            {
                int v = quad * 4;
                guv[v] = new Vector2(0f, 0f);
                guv[v + 1] = new Vector2(1f, 0f);
                guv[v + 2] = new Vector2(0f, 1f);
                guv[v + 3] = new Vector2(1f, 1f);

                int t = quad * 6;
                triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }

            glowMesh = new Mesh { name = "RigGlow_Pools" };
            glowMesh.MarkDynamic();
            glowMesh.vertices = gv;
            glowMesh.uv = guv;
            glowMesh.colors32 = gc;
            glowMesh.triangles = triangles;
            glowMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 5000f);

            glowTex = MakeSoftTexture(128, 0.25f, 3.2f);

            Shader shader = FindAdditiveShader();
            if (shader == null)
                throw new Exception("no unlit transparent shader found");

            glowMat = new Material(shader) { mainTexture = glowTex };
            if (glowMat.HasProperty("_TintColor")) glowMat.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            if (glowMat.HasProperty("unity_GUIZTestMode")) glowMat.SetInt("unity_GUIZTestMode", (int)CompareFunction.LessEqual);
            glowMat.renderQueue = 3050;

            MakeRendererObject("RigGlow_Pools", transform, glowMesh, glowMat);
        }

        // White with the brightness in alpha: a tight core and a wide tail, faded to zero before the border so there is never an edge
        private static Texture2D MakeSoftTexture(int size, float core, float tail)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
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
                    float radius = Mathf.Sqrt(dx * dx + dy * dy);

                    float alpha = core * Mathf.Exp(-radius * radius * 14f) + (1f - core) * Mathf.Exp(-radius * radius * tail);
                    float edge = Mathf.Clamp01((1f - radius) / 0.35f);
                    edge = edge * edge * (3f - 2f * edge);
                    alpha *= edge;

                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha) * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void BuildHalos()
        {
            layers = new GlowLayer[4];
            layers[0] = new GlowLayer("RigGlow_Aura", transform, MakeSoftTexture(128, 0.3f, 3.6f), MaxJobs, 3100);
            layers[1] = new GlowLayer("RigGlow_Haze", transform, MakeSoftTexture(128, 0.08f, 2.4f), MaxJobs, 3110);
            layers[2] = new GlowLayer("RigGlow_Core", transform, MakeSoftTexture(64, 0.7f, 6f), MaxJobs, 3120);
            layers[3] = new GlowLayer("RigGlow_Streak", transform, MakeSoftTexture(128, 0.35f, 5f), MaxJobs, 3130);
        }

        private static int GroundMask()
        {
            try { return References.Player.locomotionEnabledLayers; }
            catch { return ~0; }
        }

        private static Vector3 BodyCenter(RigPose pose)
        {
            bool any = false;
            Bounds bounds = new Bounds();

            if (pose.Skins != null)
            {
                foreach (SkinnedMeshRenderer skin in pose.Skins)
                {
                    if (skin == null || !skin.enabled || !skin.gameObject.activeInHierarchy) continue;

                    Bounds skinBounds = skin.bounds;
                    if (skinBounds.size.magnitude > 3f) continue;

                    if (!any)
                    {
                        bounds = skinBounds;
                        any = true;
                    }
                    else
                        bounds.Encapsulate(skinBounds);
                }
            }

            return any ? bounds.center : pose.Rig.transform.position;
        }

        private static float Follow(float seconds, float dt) =>
            1f - Mathf.Exp(-dt / Mathf.Max(0.001f, seconds));

        private void SetQuad(int quad, Vector3 center, Vector3 axisX, Vector3 axisY, Color color, float alpha)
        {
            int v = quad * 4;
            gv[v] = center - axisX - axisY;
            gv[v + 1] = center + axisX - axisY;
            gv[v + 2] = center - axisX + axisY;
            gv[v + 3] = center + axisX + axisY;

            Color32 packed = Pack(color, alpha);
            gc[v] = packed; gc[v + 1] = packed; gc[v + 2] = packed; gc[v + 3] = packed;
        }

        private void UpdateGlow(float dt)
        {
            dt = Mathf.Min(dt, 0.1f);
            Camera camera = References.MainCamera;
            int mask = GroundMask();

            if (gc != null)
                Array.Clear(gc, 0, gc.Length);

            if (layers != null)
            {
                foreach (GlowLayer layer in layers)
                    layer.Clear();
            }

            jobs.Clear();

            Vector3 cameraPosition = camera != null ? camera.transform.position : Vector3.zero;
            int index = 0;

            foreach (RigPose pose in poses.Values)
            {
                if (pose.Rig == null || !pose.Rig.gameObject.activeInHierarchy)
                {
                    // Pooled rigs come back for someone else, so start fresh
                    if (pose.Rig != null)
                        pose.Reset();

                    continue;
                }

                if (index >= MaxRigs) break;
                int slot = index++;

                // Body bounds move when arms swing, so follow them smoothly. Jumps (reused rig, teleport) snap.
                Vector3 raw = BodyCenter(pose);
                if (!pose.CenterValid || (raw - pose.Center).sqrMagnitude > TeleportDistance * TeleportDistance)
                {
                    pose.Reset();
                    pose.Center = raw;
                    pose.CenterValid = true;
                }
                else
                    pose.Center = Vector3.Lerp(pose.Center, raw, Follow(CenterSmoothing, dt));

                pose.Em[0].Pos = pose.Center;
                pose.Em[0].Valid = true;
                UpdateHandEmitter(pose, 1, pose.LeftHand, dt);
                UpdateHandEmitter(pose, 2, pose.RightHand, dt);

                bool inRange = camera == null || pose.Local || (pose.Center - cameraPosition).sqrMagnitude <= MaxLightDistance * MaxLightDistance;

                for (int emitterIndex = 0; emitterIndex < EmittersPerRig; emitterIndex++)
                {
                    Emitter emitter = pose.Em[emitterIndex];
                    if (!emitter.Valid) continue;

                    int id = slot * EmittersPerRig + emitterIndex;

                    if (Halo && layers != null && camera != null)
                        UpdateHalo(id, pose, emitter, camera, mask, dt);

                    if (!inRange)
                    {
                        emitter.ResetPools();
                        continue;
                    }

                    if (SurfaceGlow && gv != null && jobs.Count < MaxJobs)
                    {
                        jobs.Add(new Job
                        {
                            Pose = pose,
                            E = emitter,
                            Id = id,
                            First = jobs.Count * FanCount,
                            Range = emitter.IsHand ? HandRange : GlowRange,
                            Strength = (emitter.IsHand ? HandStrength : GlowStrength * (pose.Local ? LocalBodyScale : 1f)) * pose.GlowScale,
                            MinSize = emitter.IsHand ? HandPoolMinSize : BodyPoolMinSize
                        });
                    }
                }
            }

            if (jobs.Count > 0)
            {
                CastFans(mask);
                foreach (Job job in jobs)
                    UpdatePools(job, dt);
            }

            if (glowMesh != null)
            {
                glowMesh.vertices = gv;
                glowMesh.colors32 = gc;

                if (camera != null)
                    glowMesh.bounds = new Bounds(camera.transform.position, Vector3.one * 300f);
            }

            if (layers != null && camera != null)
            {
                foreach (GlowLayer layer in layers)
                    layer.Upload(camera.transform.position);
            }
        }

        // Your own hands follow exactly, other players' hands are smoothed a touch
        private void UpdateHandEmitter(RigPose pose, int emitterIndex, Transform hand, float dt)
        {
            Emitter emitter = pose.Em[emitterIndex];

            if (!HandGlow || hand == null || !hand.gameObject.activeInHierarchy)
            {
                if (emitter.Valid)
                    emitter.Reset();

                return;
            }

            Vector3 raw = hand.position;
            if ((raw - pose.Center).sqrMagnitude > MaxHandReach * MaxHandReach)
            {
                if (emitter.Valid)
                    emitter.Reset();

                return;
            }

            if (!emitter.Valid || (raw - emitter.Pos).sqrMagnitude > TeleportDistance * TeleportDistance)
            {
                emitter.Reset();
                emitter.Pos = raw;
                emitter.Valid = true;
            }
            else
                emitter.Pos = pose.Local ? raw : Vector3.Lerp(emitter.Pos, raw, Follow(HandSmoothing, dt));
        }

        private void CastFans(int mask)
        {
            int count = jobs.Count * FanCount;

            if (!batchFailed && cmds.IsCreated && results.IsCreated)
            {
                try
                {
#pragma warning disable 618
                    foreach (Job job in jobs)
                    {
                        for (int index = 0; index < FanCount; index++)
                            cmds[job.First + index] = new RaycastCommand(job.E.Pos, FanDirs[index], job.Range, mask, 1);
                    }
#pragma warning restore 618

                    RaycastCommand.ScheduleBatch(cmds.GetSubArray(0, count), results.GetSubArray(0, count), 16).Complete();

                    for (int index = 0; index < count; index++)
                        StoreHit(index, results[index]);

                    return;
                }
                catch (Exception exc)
                {
                    batchFailed = true;
                    Logs.LogWarning($"Rig Glow: batched rays not available, using normal rays ({exc.Message})");
                }
            }

            foreach (Job job in jobs)
            {
                for (int index = 0; index < FanCount; index++)
                {
                    int ray = job.First + index;

                    if (Physics.Raycast(job.E.Pos, FanDirs[index], out RaycastHit hit, job.Range, mask, QueryTriggerInteraction.Ignore))
                        StoreHit(ray, hit);
                    else
                        hitOk[ray] = false;
                }
            }
        }

        private void StoreHit(int index, RaycastHit hit)
        {
            Collider collider = hit.collider;
            if (collider == null || collider.isTrigger)
            {
                hitOk[index] = false;
                return;
            }

            hitOk[index] = true;
            hits[index] = hit;
        }

        private void UpdateHalo(int id, RigPose pose, Emitter emitter, Camera camera, int mask, float dt)
        {
            Vector3 center = emitter.Pos;
            Vector3 cameraPosition = camera.transform.position;
            Vector3 toLight = center - cameraPosition;
            float distance = toLight.magnitude;

            float target = 0f;
            if (!pose.Local && distance > 0.01f)
            {
                float near = Mathf.SmoothStep(0f, 1f, (distance - 0.8f) / 1.2f);
                float far = 1f - Mathf.SmoothStep(0f, 1f, (distance - 25f) / 20f);
                target = near * far;

                // Haze and core are drawn over everything, so check for walls in the way. The ray stops a bit short of the light.
                if (target > 0f)
                {
                    Vector3 end = center - toLight / distance * 0.08f;
                    float seen = 0f;

                    if (emitter.IsHand)
                    {
                        if (!Physics.Linecast(cameraPosition, end, mask, QueryTriggerInteraction.Ignore)) seen = 1f;
                    }
                    else
                    {
                        if (!Physics.Linecast(cameraPosition, end, mask, QueryTriggerInteraction.Ignore)) seen += 0.5f;
                        if (!Physics.Linecast(cameraPosition, end + Vector3.up * 0.3f, mask, QueryTriggerInteraction.Ignore)) seen += 0.5f;
                    }

                    target *= seen;
                }
            }

            emitter.HaloVis = Mathf.Lerp(emitter.HaloVis, target, Follow(HaloFade, dt));

            float visibility = emitter.HaloVis * (emitter.IsHand ? HandHaloShare : 1f) * pose.GlowScale;
            if (pose.Infected && LavaFlicker > 0f)
            {
                float time = Time.time * 5f + id * 1.7f;
                visibility *= 1f + LavaFlicker * (0.6f * Mathf.Sin(time) + 0.4f * Mathf.Sin(time * 2.3f + 1f));
            }

            if (visibility <= 0.01f) return;

            float scale = emitter.IsHand ? HandHaloScale : 1f;
            Vector3 right = camera.transform.right;
            Vector3 up = camera.transform.up;
            Vector3 direction = toLight / distance;
            Color color = pose.Color;
            Color hot = pose.Infected ? LavaHot : Color.Lerp(color, Color.white, CoreWhite * Mathf.Clamp01(pose.GlowScale));

            // Aura sits behind the rig so the body covers its middle and only the soft rim shows
            float behind = HaloBehind * (emitter.IsHand ? 0.45f : 1f);
            float aura = AuraSize * scale;
            layers[0].Set(id, center + direction * behind, right * aura, up * aura, color, AuraStrength * visibility);

            // Haze, core and streak sit on the line to the light just in front of the camera, scaled to match, so they draw over everything
            float shrink = OverlayDistance / distance;
            Vector3 overlay = cameraPosition + direction * OverlayDistance;

            float haze = HazeSize * scale * shrink;
            layers[1].Set(id, overlay, right * haze, up * haze, color, HazeStrength * visibility);

            float core = CoreSize * scale * shrink;
            layers[2].Set(id, overlay, right * core, up * core, hot, CoreStrength * visibility);

            if (!emitter.IsHand)
                layers[3].Set(id, overlay, right * (StreakWidth * shrink), up * (StreakHeight * shrink), hot, StreakStrength * visibility * (pose.Infected ? LavaStreakScale : 1f));
        }

        // Which side of a surface a normal faces: 0 up, 1 down, 2 and 3 x walls, 4 and 5 z walls
        private static int SlotOf(Vector3 normal)
        {
            float ax = Mathf.Abs(normal.x), ay = Mathf.Abs(normal.y), az = Mathf.Abs(normal.z);

            if (ay >= ax && ay >= az) return normal.y >= 0f ? 0 : 1;
            if (ax >= az) return normal.x >= 0f ? 2 : 3;
            return normal.z >= 0f ? 4 : 5;
        }

        // Every ray hitting the same side of a surface blends into one pool, so a hand next to a wall makes one smooth patch
        private void UpdatePools(Job job, float dt)
        {
            Emitter emitter = job.E;
            float follow = Follow(PoolFollow, dt);
            float fadeIn = Follow(PoolFadeIn, dt);
            float fadeOut = Follow(PoolFadeOut, dt);

            for (int slot = 0; slot < SlotCount; slot++)
            {
                tmpWeight[slot] = 0f;
                tmpTarget[slot] = 0f;
                tmpPoint[slot] = Vector3.zero;
                tmpNormal[slot] = Vector3.zero;
                tmpDist[slot] = 0f;
            }

            for (int index = 0; index < FanCount; index++)
            {
                int ray = job.First + index;
                if (!hitOk[ray]) continue;

                RaycastHit hit = hits[ray];
                float closeness = 1f - hit.distance / job.Range;
                if (closeness <= 0f) continue;

                float facing = Mathf.Clamp01(-Vector3.Dot(hit.normal, FanDirs[index]));
                float weight = closeness * closeness * (0.35f + 0.65f * facing);
                if (weight < 0.0005f) continue;

                int slot = SlotOf(hit.normal);
                tmpWeight[slot] += weight;
                tmpPoint[slot] += hit.point * weight;
                tmpNormal[slot] += hit.normal * weight;
                tmpDist[slot] += hit.distance * weight;
                tmpTarget[slot] = Mathf.Max(tmpTarget[slot], weight * job.Strength);
            }

            float sum = 0f;
            for (int slot = 0; slot < SlotCount; slot++)
            {
                Pool pool = emitter.Pools[slot];
                float target = tmpTarget[slot];
                float weight = tmpWeight[slot];

                if (weight > 0.0005f)
                {
                    Vector3 point = tmpPoint[slot] / weight;
                    Vector3 normal = tmpNormal[slot].normalized;
                    float distance = tmpDist[slot] / weight;

                    if (!pool.Has || pool.Alpha < 0.01f)
                    {
                        pool.Has = true;
                        pool.Point = point;
                        pool.Normal = normal;
                        pool.Dist = distance;
                    }
                    else if ((point - pool.Point).sqrMagnitude > SurfaceJump * SurfaceJump || Vector3.Dot(normal, pool.Normal) < 0.8f)
                        target = 0f;
                    else
                    {
                        pool.Point = Vector3.Lerp(pool.Point, point, follow);
                        pool.Normal = Vector3.Slerp(pool.Normal, normal, follow).normalized;
                        pool.Dist = Mathf.Lerp(pool.Dist, distance, follow);
                    }
                }
                else
                    target = 0f;

                tmpTarget[slot] = target;
                sum += target;
            }

            float cap = OverlapCap * job.Strength;
            float scale = sum > cap ? cap / sum : 1f;

            for (int slot = 0; slot < SlotCount; slot++)
            {
                Pool pool = emitter.Pools[slot];
                float want = tmpTarget[slot] * scale;
                pool.Alpha = Mathf.Lerp(pool.Alpha, want, want > pool.Alpha ? fadeIn : fadeOut);

                if (!pool.Has || pool.Alpha < 0.003f) continue;

                Vector3 normal = pool.Normal;
                Vector3 tangent = Vector3.Cross(normal, Vector3.up);
                if (tangent.sqrMagnitude < 0.01f)
                    tangent = Vector3.Cross(normal, Vector3.right);

                tangent.Normalize();
                Vector3 bitangent = Vector3.Cross(normal, tangent);

                float size = Mathf.Min(MaxPoolSize, job.MinSize + pool.Dist * PoolSpread);
                Vector3 position = pool.Point + normal * (0.02f + pool.Dist * 0.004f);

                SetQuad(job.Id * SlotCount + slot, position, tangent * size, bitangent * size, job.Pose.Color, pool.Alpha);
            }
        }

        private void Rescan()
        {
            VRRig local = VRRig.LocalRig;
            VRRig[] found = FindObjectsByType<VRRig>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            HashSet<VRRig> foundSet = new HashSet<VRRig>(found);
            dead.Clear();

            foreach (VRRig rig in poses.Keys)
            {
                if (rig == null || !foundSet.Contains(rig))
                    dead.Add(rig);
            }

            foreach (VRRig rig in dead)
                poses.Remove(rig);

            foreach (VRRig rig in found)
            {
                if (rig == null) continue;

                if (!poses.TryGetValue(rig, out RigPose pose))
                {
                    pose = new RigPose { Rig = rig };
                    poses[rig] = pose;
                }

                pose.Local = rig == local;
                pose.Skins = rig.GetComponentsInChildren<SkinnedMeshRenderer>(false);

                if (HandGlow)
                {
                    if (pose.LeftHand == null) pose.LeftHand = pose.Local ? References.LeftHand : rig.leftHand.rigTarget;
                    if (pose.RightHand == null) pose.RightHand = pose.Local ? References.RightHand : rig.rightHand.rigTarget;
                }

                foreach (Renderer renderer in rig.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer == null || rends.ContainsKey(renderer)) continue;
                    if (!(renderer is SkinnedMeshRenderer) && !(renderer is MeshRenderer)) continue;

                    ApplyRenderer(renderer);
                }
            }
        }

        public static bool IsInfectedRig(VRRig rig)
        {
            try
            {
                SkinnedMeshRenderer body = rig.mainSkin;
                if (body != null)
                {
                    Material material = body.sharedMaterial;
                    if (material != null)
                    {
                        string name = material.name.ToLowerInvariant();
                        if (name.Contains("lava") || name.Contains("infect") || name.Contains("magma") || name.Contains("molten"))
                            return true;
                    }
                }

                return rig.setMatIndex == 1;
            }
            catch { return false; }
        }

        // A colourless dark rig has no hue to brighten (it would turn white), so it gets a dim cool glow instead
        private static Color ReadColor(RigPose pose, out bool dark)
        {
            dark = false;
            Color color = pose.Rig.playerColor;

            Color.RGBToHSV(color, out float hue, out float saturation, out float value);
            if (value < BlackThreshold && saturation < 0.35f)
            {
                dark = true;
                return DarkGlowColor;
            }

            color = Color.HSVToRGB(hue, saturation, Mathf.Max(value, 0.85f));
            color.a = 1f;
            return color;
        }

        private void RefreshColors()
        {
            foreach (RigPose pose in poses.Values)
            {
                if (pose.Rig == null) continue;

                pose.Infected = LavaGlow && IsInfectedRig(pose.Rig);

                Color target;
                float scale = 1f;

                if (pose.Infected)
                {
                    target = LavaColor;
                    scale = LavaGlowStrength;
                }
                else
                {
                    target = ReadColor(pose, out bool dark);
                    if (dark)
                        scale = DarkGlowStrength;
                }

                float blend = pose.CenterValid ? 0.6f : 1f;
                pose.Color = Color.Lerp(pose.Color, target, blend);
                pose.GlowScale = Mathf.Lerp(pose.GlowScale, scale, blend);
            }
        }

        private void ApplyRenderer(Renderer renderer)
        {
            rends[renderer] = new RendState
            {
                R = renderer,
                Light = renderer.lightProbeUsage,
                Refl = renderer.reflectionProbeUsage
            };

            foreach (Material material in renderer.sharedMaterials)
            {
                if (material == null || ignored.Contains(material)) continue;
                ApplyMaterial(material);
            }
        }

        // Only the anisotropic level is raised, and only on textures that are already smooth
        private void ApplyMaterial(Material material)
        {
            Shader shader = material.shader;
            if (shader == null || SkipShader(shader.name))
            {
                ignored.Add(material);
                return;
            }

            if (!SmoothTextures) return;

            foreach (string property in material.GetTexturePropertyNames())
            {
                if (!(material.GetTexture(property) is Texture2D texture) || texs.ContainsKey(texture)) continue;
                if (texture.filterMode == FilterMode.Point) continue;

                texs[texture] = new TexState
                {
                    Tex = texture,
                    Filter = texture.filterMode,
                    Aniso = texture.anisoLevel
                };

                texture.anisoLevel = AnisoLevel;
            }
        }

        private void OnDestroy()
        {
            foreach (TexState state in texs.Values)
            {
                if (state.Tex == null) continue;

                state.Tex.filterMode = state.Filter;
                state.Tex.anisoLevel = state.Aniso;
            }
            texs.Clear();

            foreach (RendState state in rends.Values)
            {
                if (state.R == null) continue;

                state.R.lightProbeUsage = state.Light;
                state.R.reflectionProbeUsage = state.Refl;
            }
            rends.Clear();
            poses.Clear();

            if (glowMesh != null) Object.Destroy(glowMesh);
            if (glowMat != null) Object.Destroy(glowMat);
            if (glowTex != null) Object.Destroy(glowTex);

            if (layers != null)
            {
                foreach (GlowLayer layer in layers)
                    layer.Destroy();

                layers = null;
            }

            if (cmds.IsCreated) cmds.Dispose();
            if (results.IsCreated) results.Dispose();
        }
    }
}
