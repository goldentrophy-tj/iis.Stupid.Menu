/*
 * ii's Stupid Menu  Modules/Classes/WetWorldDriver.cs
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

#pragma warning disable CS0162

using iiMenu.Core;
using iiMenu.Frontend;
using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes
{
    [DefaultExecutionOrder(32000)]
    public class WetWorldDriver : MonoBehaviour
    {
        private const float Reflectivity = 0.75f;
        private const float MinReflect = 0.3f;
        private const float MaxReflect = 0.9f;
        private const float RippleAmount = 0.0015f;
        private const float TextureScale = 0.5f;
        private const float Blur = 1.1f;
        private const float FadeStart = 90f;
        private const float FadeEnd = 140f;
        private const int MaxPlanes = 3;
        private const float FloorTolerance = 0.5f;
        private const float MinSlope = 0.7f;
        private const float DepthOffset = 0.02f;
        private const float DepthOffsetPerMeter = 0.0025f;
        private const float ClipOffset = 0.03f;
        private const int GridCols = 96;
        private const int GridRows = 60;
        private const float ViewMargin = 0.02f;
        private const float VrViewMargin = 0.08f;
        private const int VrMaxPlanes = 2;
        private const float VrTextureScale = 0.4f;
        private const int VrMaxTextureHeight = 768;
        private const float FadeTime = 0.3f;
        private const float PlaneFollow = 0.25f;
        private const float PlaneLostGrace = 0.6f;
        private const float NewPlaneShare = 0.012f;
        private const float KeepPlaneShare = 0.004f;
        private const float HeightRange = 80f;
        private const bool InvertCulling = false;
        private static readonly Color32 MirrorTint = new Color32(200, 208, 220, 255);

        private const float Smoothness = 0.45f;
        private const float Darken = 0.94f;
        private const bool UseFog = true;
        private const float FogDensity = 0.006f;
        private static readonly Color FogTint = new Color(0.60f, 0.64f, 0.70f);
        private const int PerFrame = 400;
        private const float RescanInterval = 30f;

        private const float BinSize = 0.2f;
        private const float Reach = FadeEnd + 5f;

        private sealed class MatState
        {
            public Material Mat;
            public readonly List<string> Names = new List<string>();
            public readonly List<float> Values = new List<float>();
            public string ColorProp;
            public Color OldColor;
        }

        private sealed class MirrorPlane
        {
            public bool InUse;
            public bool Live;
            public bool Dying;
            public float Height, Target, Fade, LastSeen;
            public RenderTexture Rt;
            public Material Mat;
            public Mesh Mesh;
            public MeshRenderer R;
            public Vector3[] V;
            public Vector2[] Uv;
            public Color32[] C;
        }

        private struct Candidate
        {
            public float Height;
            public int Support;
        }

        private readonly Dictionary<Material, MatState> states = new Dictionary<Material, MatState>();
        private readonly HashSet<Material> ignored = new HashSet<Material>();
        private readonly HashSet<int> seen = new HashSet<int>();
        private readonly Queue<MeshRenderer> queue = new Queue<MeshRenderer>();
        private float nextRescan, nextFog;

        private Camera refl;
        private Shader overlayShader;
        private readonly MirrorPlane[] planes = new MirrorPlane[MaxPlanes];
        private readonly List<Candidate> candidates = new List<Candidate>();
        private int vertCount;
        private Vector3[] rayO, rayD, hitP;
        private float[] hitNY, hitDist;
        private bool[] hitOk;
        private int[] assign;
        private float[] hist, histSmooth;
        private NativeArray<RaycastCommand> cmds;
        private NativeArray<RaycastHit> results;
        private RaycastHit[] hits;
        private RaycastCommand[] rays;
        private int? rayMask;
        private readonly Dictionary<int, bool> solids = new Dictionary<int, bool>();
        private readonly Vector3[] colDir = new Vector3[GridCols + 1];
        private readonly float[] colU = new float[GridCols + 1];
        private bool batchFailed;
        private int failCount;
        private float retryAt;
        private bool mirrorFailed;
        private bool preloaded;

        private bool vr;
        private float viewMargin = ViewMargin;
        private float tanL = -1f, tanR = 1f, tanB = -1f, tanT = 1f;
        private Vector3 headPos;
        private Quaternion headRot = Quaternion.identity;
        private float nearClip = 0.1f, farClip = 1000f;

        private bool fogWasOn;
        private FogMode oldFogMode;
        private Color oldFogColor;
        private float oldFogDensity;

        private void Awake()
        {
            fogWasOn = RenderSettings.fog;
            oldFogMode = RenderSettings.fogMode;
            oldFogColor = RenderSettings.fogColor;
            oldFogDensity = RenderSettings.fogDensity;

            try
            {
                Build();
                Application.onBeforeRender += OnBeforeRenderMirror;
            }
            catch (Exception exc)
            {
                mirrorFailed = true;
                Logs.LogError($"Wet World mirror setup failed: {exc.Message}");
            }

            SceneManager.sceneLoaded += OnSceneLoaded;
            ApplyFog();
            PreloadMaterials();
        }

        private void PreloadMaterials()
        {
            try
            {
                nextRescan = Time.time + RescanInterval;
                foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (renderer != null && seen.Add(renderer.GetInstanceID()))
                        queue.Enqueue(renderer);
                }

                while (queue.Count > 0)
                    Process(queue.Dequeue());
            }
            catch (Exception exc)
            {
                Logs.LogError($"Wet World preload error: {exc.Message}");
            }
        }

        private void PreloadMirror(Camera main)
        {
            EnsureCamera(main);
            HideAll();

            int count = vr ? Mathf.Min(VrMaxPlanes, planes.Length) : planes.Length;
            for (int index = 0; index < count; index++)
            {
                MirrorPlane plane = planes[index];
                EnsureTexture(plane, main);

                float saved = plane.Height;
                plane.Height = headPos.y - 1.7f;
                try { RenderPlane(main, plane); }
                finally { plane.Height = saved; }
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) =>
            nextRescan = Mathf.Min(nextRescan, Time.time + 1f);

        private void Build()
        {
            int cols = GridCols + 1;
            vertCount = cols * (GridRows + 1);
            rayO = new Vector3[vertCount];
            rayD = new Vector3[vertCount];
            hitP = new Vector3[vertCount];
            hitNY = new float[vertCount];
            hitDist = new float[vertCount];
            hitOk = new bool[vertCount];
            assign = new int[vertCount];

            int bins = Mathf.CeilToInt(HeightRange / BinSize) + 2;
            hist = new float[bins];
            histSmooth = new float[bins];
            cmds = new NativeArray<RaycastCommand>(vertCount, Allocator.Persistent);
            results = new NativeArray<RaycastHit>(vertCount, Allocator.Persistent);
            hits = new RaycastHit[vertCount];
            rays = new RaycastCommand[vertCount];

            int[] triangles = new int[GridCols * GridRows * 6];
            int t = 0;
            for (int row = 0; row < GridRows; row++)
            {
                for (int col = 0; col < GridCols; col++)
                {
                    int a = row * cols + col;
                    int b = a + 1;
                    int c = a + cols;
                    int d = c + 1;
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                    triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
                }
            }

            overlayShader = Shader.Find("UI/Default") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Transparent");
            if (overlayShader == null)
                throw new Exception("no unlit transparent shader found");

            for (int index = 0; index < MaxPlanes; index++)
            {
                MirrorPlane plane = new MirrorPlane
                {
                    V = new Vector3[vertCount],
                    Uv = new Vector2[vertCount],
                    C = new Color32[vertCount],
                    Mesh = new Mesh { name = $"WetWorld_Grid{index}" }
                };

                if (vertCount > 65000)
                    plane.Mesh.indexFormat = IndexFormat.UInt32;

                plane.Mesh.MarkDynamic();
                plane.Mesh.vertices = plane.V;
                plane.Mesh.uv = plane.Uv;
                plane.Mesh.colors32 = plane.C;
                plane.Mesh.triangles = triangles;
                plane.Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 5000f);

                plane.Mat = new Material(overlayShader);
                plane.Mat.SetInt("unity_GUIZTestMode", (int)CompareFunction.LessEqual);
                plane.Mat.renderQueue = 3000 + index;

                GameObject mirror = new GameObject($"WetWorld_Mirror{index}");
                mirror.transform.SetParent(transform, false);
                mirror.AddComponent<MeshFilter>().sharedMesh = plane.Mesh;

                plane.R = mirror.AddComponent<MeshRenderer>();
                plane.R.sharedMaterial = plane.Mat;
                plane.R.shadowCastingMode = ShadowCastingMode.Off;
                plane.R.receiveShadows = false;
                plane.R.reflectionProbeUsage = ReflectionProbeUsage.Off;
                plane.R.lightProbeUsage = LightProbeUsage.Off;
                plane.R.enabled = false;

                planes[index] = plane;
            }
        }

        private void EnsureCamera(Camera main)
        {
            if (refl != null) return;

            GameObject reflectionCamera = new GameObject("WetWorld_ReflectionCamera");
            reflectionCamera.transform.SetParent(transform, false);

            refl = reflectionCamera.AddComponent<Camera>();
            refl.CopyFrom(main);
            refl.enabled = false;
            refl.stereoTargetEye = StereoTargetEyeMask.None;
            refl.depth = main.depth - 5f;
            refl.allowMSAA = false;
            refl.allowHDR = false;
            refl.useOcclusionCulling = false;
        }

        private void EnsureTexture(MirrorPlane plane, Camera main)
        {
            float aspect = (tanR - tanL) / Mathf.Max(0.01f, tanT - tanB);
            int height = Mathf.Max(64, (int)(main.pixelHeight * (vr ? VrTextureScale : TextureScale)));
            if (vr)
                height = Mathf.Min(height, VrMaxTextureHeight);

            int width = Mathf.Max(64, (int)(height * aspect));
            if (plane.Rt != null && plane.Rt.width == width && plane.Rt.height == height) return;

            if (plane.Rt != null)
            {
                if (refl != null && refl.targetTexture == plane.Rt)
                    refl.targetTexture = null;

                plane.Rt.Release();
                Object.Destroy(plane.Rt);
            }

            // No alpha channel, so the reflection is never see-through by itself
            RenderTextureFormat format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB111110Float) ? RenderTextureFormat.RGB111110Float : RenderTextureFormat.ARGB32;
            plane.Rt = new RenderTexture(width, height, 24, format) { antiAliasing = 1 };

            if (Blur > 0f)
            {
                plane.Rt.useMipMap = true;
                plane.Rt.autoGenerateMips = true;
                plane.Rt.mipMapBias = Blur;
                plane.Rt.filterMode = FilterMode.Trilinear;
            }
            else
                plane.Rt.filterMode = FilterMode.Bilinear;

            plane.Rt.wrapMode = TextureWrapMode.Clamp;
            plane.Rt.Create();
            plane.Mat.mainTexture = plane.Rt;
        }

        private static int GroundMask()
        {
            try { return References.Player.locomotionEnabledLayers; }
            catch { return ~0; }
        }

        private static float Follow(float seconds, float dt) =>
            1f - Mathf.Exp(-dt / Mathf.Max(0.001f, seconds));

        private void OnBeforeRenderMirror()
        {
            if (this == null || mirrorFailed || planes[0] == null) return;

            if (Time.unscaledTime < retryAt)
            {
                HideAll();
                return;
            }

            try
            {
                UpdateMirror();
                failCount = 0;
            }
            catch (Exception exc)
            {
                HideAll();
                GL.invertCulling = false;

                failCount++;
                retryAt = Time.unscaledTime + 2f;
                if (failCount >= 5)
                    mirrorFailed = true;

                Logs.LogError($"Wet World mirror error: {exc.Message}");
            }
        }

        private void HideAll()
        {
            foreach (MirrorPlane plane in planes)
            {
                if (plane != null && plane.R != null)
                    plane.R.enabled = false;
            }
        }

        private void UpdateMirror()
        {
            Camera main = References.MainCamera;
            if (main == null)
            {
                HideAll();
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            SetupView(main);

            if (!preloaded)
            {
                preloaded = true;
                PreloadMirror(main);
            }

            CastRays(GroundMask());
            FindPlanes(headPos.y, dt);

            bool any = false;
            foreach (MirrorPlane plane in planes)
            {
                plane.Fade = Mathf.MoveTowards(plane.Fade, plane.InUse && plane.Live ? 1f : 0f, dt / FadeTime);

                if (plane.Fade <= 0.001f && !plane.Live)
                {
                    plane.InUse = false;
                    plane.Dying = false;
                }

                if (plane.Fade > 0.001f)
                    any = true;
            }

            HideAll();
            if (!any) return;

            AssignVertices();
            EnsureCamera(main);

            foreach (MirrorPlane plane in planes)
            {
                if (plane.Fade <= 0.001f) continue;

                EnsureTexture(plane, main);
                RenderPlane(main, plane);
            }

            for (int index = 0; index < planes.Length; index++)
            {
                MirrorPlane plane = planes[index];
                if (plane.Fade <= 0.001f) continue;

                BuildMesh(main, plane, index);
                plane.R.enabled = true;
            }
        }

        private void SetupView(Camera main)
        {
            vr = main.stereoEnabled;
            headPos = main.transform.position;
            headRot = main.transform.rotation;
            nearClip = Mathf.Max(0.01f, main.nearClipPlane);
            farClip = Mathf.Max(nearClip + 1f, main.farClipPlane);
            viewMargin = vr ? VrViewMargin : ViewMargin;

            float l = 0f, r = 0f, b = 0f, t = 0f;
            bool ok = false;

            if (vr)
            {
                try
                {
                    if (Tangents(main.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left), out float l1, out float r1, out float b1, out float t1) &&
                        Tangents(main.GetStereoProjectionMatrix(Camera.StereoscopicEye.Right), out float l2, out float r2, out float b2, out float t2))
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
                ok = Tangents(main.projectionMatrix, out l, out r, out b, out t);

            if (!ok)
            {
                float tangent = Mathf.Tan(Mathf.Clamp(main.fieldOfView, 30f, 120f) * 0.5f * Mathf.Deg2Rad);
                float aspect = main.pixelHeight > 0 ? main.pixelWidth / (float)main.pixelHeight : 1.78f;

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

        private void CastRays(int mask)
        {
            int cols = GridCols + 1;
            Vector3 right = headRot * Vector3.right;
            Vector3 up = headRot * Vector3.up;
            Vector3 forward = headRot * Vector3.forward;

            for (int col = 0; col <= GridCols; col++)
            {
                colU[col] = Mathf.Lerp(-viewMargin, 1f + viewMargin, col / (float)GridCols);
                colDir[col] = right * Mathf.Lerp(tanL, tanR, colU[col]);
            }

            for (int row = 0; row <= GridRows; row++)
            {
                float v = Mathf.Lerp(-viewMargin, 1f + viewMargin, row / (float)GridRows);
                Vector3 rowDir = forward + up * Mathf.Lerp(tanB, tanT, v);

                for (int col = 0; col <= GridCols; col++)
                {
                    int index = row * cols + col;
                    ref Vector3 side = ref colDir[col];
                    float x = rowDir.x + side.x, y = rowDir.y + side.y, z = rowDir.z + side.z;
                    float length = (float)Math.Sqrt(x * x + y * y + z * z);

                    rayO[index] = headPos;
                    ref Vector3 direction = ref rayD[index];
                    direction.x = x / length;
                    direction.y = y / length;
                    direction.z = z / length;
                }
            }

            if (!batchFailed)
            {
                try
                {
#pragma warning disable 618
                    if (rayMask != mask)
                        for (int index = 0; index < vertCount; index++)
                            rays[index] = new RaycastCommand(headPos, rayD[index], Reach, mask, 1);
#pragma warning restore 618
                    rayMask = mask;
                    for (int index = 0; index < vertCount; index++)
                    {
                        ref RaycastCommand ray = ref rays[index];
                        ray.from = headPos;
                        ray.direction = rayD[index];
                    }
                    cmds.CopyFrom(rays);

                    RaycastCommand.ScheduleBatch(cmds, results, 32).Complete();

                    results.CopyTo(hits);
                    solids.Clear();
                    int last = 0;
                    bool solid = false;
                    for (int index = 0; index < vertCount; index++)
                    {
                        ref RaycastHit hit = ref hits[index];
                        int id = hit.colliderInstanceID;
                        if (id != last)
                        {
                            last = id;
                            if (!solids.TryGetValue(id, out solid))
                            {
                                Collider collider = hit.collider;
                                solids[id] = solid = collider != null && !collider.isTrigger;
                            }
                        }

                        hitOk[index] = solid;
                        if (!solid) continue;

                        hitP[index] = hit.point;
                        hitNY[index] = hit.normal.y;
                        hitDist[index] = hit.distance;
                    }

                    return;
                }
                catch (Exception exc)
                {
                    batchFailed = true;
                    Logs.LogWarning($"Wet World: batched rays not available, using normal rays ({exc.Message})");
                }
            }

            for (int index = 0; index < vertCount; index++)
            {
                if (Physics.Raycast(rayO[index], rayD[index], out RaycastHit hit, Reach, mask, QueryTriggerInteraction.Ignore))
                    StoreHit(index, hit);
                else
                    hitOk[index] = false;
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
            hitP[index] = hit.point;
            hitNY[index] = hit.normal.y;
            hitDist[index] = hit.distance;
        }

        private void FindPlanes(float camY, float dt)
        {
            float baseY = camY - HeightRange;
            int bins = hist.Length;
            Array.Clear(hist, 0, bins);

            for (int index = 0; index < vertCount; index++)
            {
                if (!hitOk[index] || hitNY[index] <= MinSlope) continue;

                float y = hitP[index].y;
                if (y > camY - 0.1f) continue;

                int bin = (int)((y - baseY) / BinSize);
                if (bin >= 0 && bin < bins)
                    hist[bin] += 1f;
            }

            for (int bin = 0; bin < bins; bin++)
            {
                float left = bin > 0 ? hist[bin - 1] : 0f;
                float right = bin < bins - 1 ? hist[bin + 1] : 0f;
                histSmooth[bin] = left * 0.25f + hist[bin] * 0.5f + right * 0.25f;
            }

            candidates.Clear();
            float keepMin = KeepPlaneShare * vertCount;
            int clear = Mathf.CeilToInt(0.9f / BinSize);

            for (int peak = 0; peak < MaxPlanes + 2; peak++)
            {
                int best = -1;
                float bestValue = 0f;

                for (int bin = 0; bin < bins; bin++)
                {
                    if (histSmooth[bin] > bestValue)
                    {
                        bestValue = histSmooth[bin];
                        best = bin;
                    }
                }

                if (best < 0 || bestValue < keepMin * 0.5f) break;

                float center = baseY + (best + 0.5f) * BinSize;
                float sum = 0f;
                int count = 0;

                for (int index = 0; index < vertCount; index++)
                {
                    if (!hitOk[index] || hitNY[index] <= MinSlope) continue;

                    float y = hitP[index].y;
                    if (Mathf.Abs(y - center) <= 0.35f)
                    {
                        sum += y;
                        count++;
                    }
                }

                if (count > 0)
                    candidates.Add(new Candidate { Height = sum / count, Support = count });

                for (int bin = Mathf.Max(0, best - clear); bin <= Mathf.Min(bins - 1, best + clear); bin++)
                    histSmooth[bin] = 0f;
            }

            float now = Time.unscaledTime;
            float follow = Follow(PlaneFollow, dt);
            bool[] used = new bool[candidates.Count];

            foreach (MirrorPlane plane in planes)
            {
                if (!plane.InUse) continue;

                if (plane.Dying)
                {
                    plane.Live = false;
                    continue;
                }

                int bestCandidate = -1;
                float bestDistance = 0.6f;

                for (int index = 0; index < candidates.Count; index++)
                {
                    if (used[index] || candidates[index].Support < keepMin) continue;

                    float distance = Mathf.Abs(candidates[index].Height - plane.Height);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        bestCandidate = index;
                    }
                }

                if (bestCandidate >= 0)
                {
                    used[bestCandidate] = true;
                    plane.Target = candidates[bestCandidate].Height;
                    plane.LastSeen = now;
                }

                plane.Live = now - plane.LastSeen < PlaneLostGrace;
                plane.Height = Mathf.Lerp(plane.Height, plane.Target, follow);
            }

            for (int a = 0; a < planes.Length; a++)
            {
                for (int b = a + 1; b < planes.Length; b++)
                {
                    if (!planes[a].InUse || !planes[b].InUse || planes[a].Dying || planes[b].Dying) continue;
                    if (Mathf.Abs(planes[a].Height - planes[b].Height) >= FloorTolerance) continue;

                    MirrorPlane weak = planes[a].Fade < planes[b].Fade ? planes[a] : planes[b];
                    weak.Live = false;
                    weak.Dying = true;
                }
            }

            int slotLimit = vr ? Mathf.Min(VrMaxPlanes, planes.Length) : planes.Length;
            float newMin = NewPlaneShare * vertCount;

            for (int index = 0; index < candidates.Count; index++)
            {
                if (used[index] || candidates[index].Support < newMin) continue;

                bool clash = false;
                foreach (MirrorPlane plane in planes)
                {
                    if (plane.InUse && Mathf.Abs(plane.Height - candidates[index].Height) < FloorTolerance)
                    {
                        clash = true;
                        break;
                    }
                }

                if (clash) continue;

                for (int slot = 0; slot < slotLimit; slot++)
                {
                    MirrorPlane plane = planes[slot];
                    if (plane.InUse) continue;

                    plane.InUse = true;
                    plane.Live = true;
                    plane.Dying = false;
                    plane.Height = plane.Target = candidates[index].Height;
                    plane.Fade = 0f;
                    plane.LastSeen = now;
                    break;
                }
            }
        }

        private void AssignVertices()
        {
            for (int index = 0; index < vertCount; index++)
            {
                assign[index] = -1;
                if (!hitOk[index] || hitNY[index] <= MinSlope) continue;

                float y = hitP[index].y;
                float best = FloorTolerance;

                for (int plane = 0; plane < planes.Length; plane++)
                {
                    if (planes[plane].Fade <= 0.001f) continue;

                    float distance = Mathf.Abs(y - planes[plane].Height);
                    if (distance < best)
                    {
                        best = distance;
                        assign[index] = plane;
                    }
                }
            }
        }

        private void RenderPlane(Camera main, MirrorPlane plane)
        {
            float floorY = plane.Height;
            Vector3 forward = headRot * Vector3.forward;
            Vector3 up = headRot * Vector3.up;

            refl.transform.position = new Vector3(headPos.x, 2f * floorY - headPos.y, headPos.z);
            refl.transform.rotation = Quaternion.LookRotation(new Vector3(forward.x, -forward.y, forward.z), new Vector3(up.x, -up.y, up.z));
            refl.nearClipPlane = nearClip;
            refl.farClipPlane = farClip;

            // Mirroring turns triangles inside out, so the picture is also flipped sideways in the view matrix
            Matrix4x4 headView = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(headPos, headRot, Vector3.one).inverse;
            Matrix4x4 reflect = Matrix4x4.identity;
            reflect.m11 = -1f;
            reflect.m13 = 2f * floorY;

            Matrix4x4 flipX = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));
            Matrix4x4 view = flipX * headView * reflect;
            refl.worldToCameraMatrix = view;
            refl.projectionMatrix = Matrix4x4.Frustum(-tanR * nearClip, -tanL * nearClip, tanB * nearClip, tanT * nearClip, nearClip, farClip);

            Vector3 planePoint = view.MultiplyPoint(new Vector3(0f, floorY + ClipOffset, 0f));
            Vector3 planeNormal = view.MultiplyVector(Vector3.up).normalized;
            Vector4 clip = new Vector4(planeNormal.x, planeNormal.y, planeNormal.z, -Vector3.Dot(planePoint, planeNormal));
            refl.projectionMatrix = refl.CalculateObliqueMatrix(clip);

            refl.cullingMask = main.cullingMask;
            refl.clearFlags = main.clearFlags == CameraClearFlags.Nothing ? CameraClearFlags.Skybox : main.clearFlags;
            refl.backgroundColor = main.backgroundColor;
            refl.targetTexture = plane.Rt;

            GL.invertCulling = InvertCulling;
            try { refl.Render(); }
            finally { GL.invertCulling = false; }
        }

        private void BuildMesh(Camera main, MirrorPlane plane, int index)
        {
            float time = Time.time;
            float height = plane.Height;
            int cols = GridCols + 1;
            Vector3[] vertices = plane.V;
            Vector2[] uvs = plane.Uv;
            Color32[] colors = plane.C;
            Color32 tint = MirrorTint;
            float fade = plane.Fade;

            for (int row = 0; row <= GridRows; row++)
            {
                float v = Mathf.Lerp(-viewMargin, 1f + viewMargin, row / (float)GridRows);

                for (int col = 0; col <= GridCols; col++)
                {
                    float u = colU[col];
                    int vertex = row * cols + col;
                    ref Vector3 origin = ref rayO[vertex];
                    ref Vector3 direction = ref rayD[vertex];

                    float alpha = 0f;
                    float distance;

                    if (assign[vertex] == index)
                    {
                        distance = hitDist[vertex];

                        float down = Mathf.Clamp01(-direction.y);
                        float offset = Mathf.Abs(hitP[vertex].y - height);
                        float part = offset * offset * (3f - 2f * offset);
                        float level = 1f - (FloorTolerance * part + FloorTolerance * 0.5f * (1f - part));
                        float normal = hitNY[vertex] < 1f ? hitNY[vertex] : 1f;
                        part = normal * normal * (3f - 2f * normal);
                        float slope = 0.95f * part + MinSlope * (1f - part);
                        float fadeDistance = distance <= FadeStart ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (distance - FadeStart) / (FadeEnd - FadeStart));
                        float fresnel = (1f - down) * (1f - down) * (1f - down);
                        float strength = Mathf.Lerp(MinReflect, MaxReflect, fresnel) * Reflectivity;

                        alpha = Mathf.Clamp01(level * slope * strength * fadeDistance * fade);
                    }
                    else
                    {
                        float planeDistance = direction.y < -0.0001f ? (height - origin.y) / direction.y : -1f;
                        distance = planeDistance > 0f ? Mathf.Min(planeDistance, Reach) : Reach;
                    }

                    distance = Mathf.Max(0.01f, distance - (DepthOffset + distance * DepthOffsetPerMeter));
                    ref Vector3 point = ref vertices[vertex];
                    point.x = origin.x + direction.x * distance;
                    point.y = origin.y + direction.y * distance;
                    point.z = origin.z + direction.z * distance;
                    float ripple = alpha > 0f ? RippleAmount * (Mathf.Sin(point.x * 3f + time * 1.3f) + Mathf.Cos(point.z * 2.7f - time * 1.1f)) : 0f;

                    uvs[vertex].x = 1f - u + ripple;
                    uvs[vertex].y = v + ripple * 0.7f;
                    tint.a = (byte)(alpha * 255f);
                    colors[vertex] = tint;
                }
            }

            plane.Mesh.vertices = plane.V;
            plane.Mesh.uv = plane.Uv;
            plane.Mesh.colors32 = plane.C;
            plane.Mesh.bounds = new Bounds(main.transform.position, Vector3.one * (Reach * 3f));
        }

        private void ApplyFog()
        {
            if (!UseFog) return;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = FogDensity;
            RenderSettings.fogColor = FogTint;
        }

        private void LateUpdate()
        {
            try { UpdateMaterials(); }
            catch (Exception exc) { Logs.LogError($"Wet World material error: {exc.Message}"); }
        }

        private void UpdateMaterials()
        {
            if (Time.time >= nextRescan)
            {
                nextRescan = Time.time + RescanInterval;

                foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (renderer != null && seen.Add(renderer.GetInstanceID()))
                        queue.Enqueue(renderer);
                }
            }

            int handled = 0;
            while (queue.Count > 0 && handled < PerFrame)
            {
                handled++;
                Process(queue.Dequeue());
            }

            if (UseFog && Time.time >= nextFog)
            {
                nextFog = Time.time + 1f;
                if (!RenderSettings.fog || RenderSettings.fogMode != FogMode.ExponentialSquared || Mathf.Abs(RenderSettings.fogDensity - FogDensity) > 0.0001f)
                    ApplyFog();
            }
        }

        private static bool SkipShader(string shaderName)
        {
            string name = shaderName.ToLowerInvariant();
            return name.Contains("skybox") || name.Contains("particle") || name.Contains("sprite") || name.StartsWith("ui/") || name.Contains("gui") || name.Contains("text") || name.Contains("hidden");
        }

        private void Process(MeshRenderer renderer)
        {
            if (renderer == null) return;

            if (renderer.GetComponentInParent<VRRig>() != null || renderer.GetComponentInParent<WetWorldDriver>() != null ||
                renderer.GetComponentInParent<RigGlowDriver>() != null) return;

            if (Settings.menu != null && renderer.transform.IsChildOf(Settings.menu.transform)) return;

            foreach (Material material in renderer.sharedMaterials)
            {
                if (material == null || ignored.Contains(material) || states.ContainsKey(material)) continue;
                Wet(material);
            }
        }

        private void Wet(Material material)
        {
            Shader shader = material.shader;
            if (shader == null || SkipShader(shader.name))
            {
                ignored.Add(material);
                return;
            }

            MatState state = null;
            int count = shader.GetPropertyCount();

            for (int index = 0; index < count; index++)
            {
                ShaderPropertyType type = shader.GetPropertyType(index);
                if (type != ShaderPropertyType.Float && type != ShaderPropertyType.Range) continue;

                string property = shader.GetPropertyName(index);
                string lower = property.ToLowerInvariant();
                float target;

                if (lower == "_glossyreflections")
                    target = 1f;
                else if (lower == "_gloss" || lower == "_glossiness" || lower == "_glossmapscale")
                    target = Smoothness;
                else if (lower.Contains("smooth") && !lower.Contains("channel") && !lower.Contains("source") && !lower.Contains("map") && !lower.Contains("tex"))
                    target = Smoothness;
                else
                    continue;

                if (state == null)
                    state = new MatState { Mat = material };

                float old = material.GetFloat(property);
                state.Names.Add(property);
                state.Values.Add(old);

                material.SetFloat(property, target == 1f ? 1f : Mathf.Max(old, target));
            }

            if (state == null)
            {
                ignored.Add(material);
                return;
            }

            foreach (string colorProperty in new[] { "_BaseColor", "_Color" })
            {
                if (!material.HasProperty(colorProperty)) continue;

                state.ColorProp = colorProperty;
                state.OldColor = material.GetColor(colorProperty);

                Color color = state.OldColor;
                color.r *= Darken;
                color.g *= Darken;
                color.b *= Darken;

                material.SetColor(colorProperty, color);
                break;
            }

            states[material] = state;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Application.onBeforeRender -= OnBeforeRenderMirror;
            GL.invertCulling = false;

            foreach (MatState state in states.Values)
            {
                if (state.Mat == null) continue;

                for (int index = 0; index < state.Names.Count; index++)
                    state.Mat.SetFloat(state.Names[index], state.Values[index]);

                if (state.ColorProp != null)
                    state.Mat.SetColor(state.ColorProp, state.OldColor);
            }
            states.Clear();

            if (UseFog)
            {
                RenderSettings.fog = fogWasOn;
                RenderSettings.fogMode = oldFogMode;
                RenderSettings.fogColor = oldFogColor;
                RenderSettings.fogDensity = oldFogDensity;
            }

            if (refl != null)
                refl.targetTexture = null;

            foreach (MirrorPlane plane in planes)
            {
                if (plane == null) continue;

                if (plane.Rt != null)
                {
                    plane.Rt.Release();
                    Object.Destroy(plane.Rt);
                }

                if (plane.Mesh != null) Object.Destroy(plane.Mesh);
                if (plane.Mat != null) Object.Destroy(plane.Mat);
            }

            if (cmds.IsCreated) cmds.Dispose();
            if (results.IsCreated) results.Dispose();
        }
    }
}
