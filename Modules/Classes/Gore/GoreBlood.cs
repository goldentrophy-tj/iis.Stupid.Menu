/*
 * ii's Stupid Menu  Modules/Classes/Gore/GoreBlood.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2027  Goldentrophy Software
 * https://tianjo.cc/goldentrophy/iis.Stupid.Menu
 *
 * Ported from MonkeRip, Copyright (C) 2026 itsreallyhex, GPL-3.0
 * https://github.com/itsreallyhex/MonkeRip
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

using iiMenu.Modules.Classes.Toys;
using System.Collections.Generic;
using UnityEngine.Rendering;
using UnityEngine;
using iiMenu.Core;
using iiMenu.Extensions;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Gore
{
    public static class Blood
    {
        static readonly Color Dark = new Color(0.31f, 0.02f, 0.03f), Bright = new Color(0.61f, 0.09f, 0.08f);

        sealed class Source
        {
            public Transform On; public Vector3 Local, LocalDir; public float Scale;
            public float Start, Seconds, Strength, NextDrip, DripUntil; public int Beats, Done;
        }

        public static float Amount = 1f;

        static GameObject holder;
        static readonly List<Object> made = new List<Object>();
        static ParticleSystem drops, mist, chunks, chips, streaks;
        static readonly List<Source> sources = new List<Source>();
        static float used, drained;
        static int walk;
        static readonly Vector3[] up = { Vector3.up };
        static readonly Color[] lit = new Color[1];

        public static void Spray(Vector3 at, Vector3 dir, float strength, float scale)
        {
            if (!Ready() || strength <= 0f) return;
            int n = Allow(Mathf.RoundToInt(Tuning.SprayDrops * strength * Amount));
            Color light = LightAt(at);
            Vector3 d = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.up;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                p.position = at + Random.insideUnitSphere * (0.015f * scale);
                p.velocity = Cone(d, Tuning.SprayCone) * (Mathf.Lerp(Tuning.SpraySlow, Tuning.SprayFast, Mathf.Pow(Random.value, 1.6f)) * scale * Mathf.Sqrt(strength));
                float big = Random.value;
                p.startSize = (big < 0.1f ? Random.Range(0.02f, 0.03f) : big < 0.42f ? Random.Range(0.011f, 0.018f) : Random.Range(0.005f, 0.01f)) * scale;
                p.startLifetime = Random.Range(1.6f, 2.6f);
                p.startColor = Tint(light);
                drops.Emit(p, 1);
            }
            if (!Rich) return;
            int m = Mathf.RoundToInt(n * 0.6f);
            for (int i = 0; i < m; i++)
            {
                p.position = at;
                p.velocity = Cone(d, Tuning.SprayCone * 0.4f) * (Random.Range(3f, 9f) * scale);
                p.startSize = Random.Range(0.003f, 0.007f) * scale;
                p.startLifetime = Random.Range(0.3f, 0.8f);
                Color c = Tint(light); c.a = 0.55f;
                p.startColor = c;
                mist.Emit(p, 1);
            }
        }

        /// <summary>The long thin drops a bullet takes along.</summary>
        public static void Streak(Vector3 at, Vector3 dir, float strength, float cone, float scale)
        {
            if (!Ready() || strength <= 0f) return;
            int n = Allow(Mathf.CeilToInt(Tuning.ShotStreaks * strength * Amount));
            Color light = LightAt(at);
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                p.position = at;
                p.velocity = Cone(dir, cone) * (Random.Range(Tuning.ShotSlow, Tuning.ShotFast) * scale);
                p.startSize = Random.Range(0.006f, 0.016f) * scale;
                p.startLifetime = Random.Range(1f, 1.8f);
                p.startColor = Tint(light);
                streaks.Emit(p, 1);
            }
        }

        /// <summary>A head that bursts.</summary>
        public static void Pop(Vector3 at, Vector3 way, float scale)
        {
            Burst(at, way + Vector3.up * 0.5f, 1.4f, scale);
            Streak(at, Vector3.up, 1f, 120f, scale);
            Streak(at, way, 1f, 40f, scale);
            Streak(at, -way, 0.7f, 60f, scale);
        }

        public static void Burst(Vector3 at, Vector3 outward, float strength, float scale)
        {
            Spray(at, outward, Tuning.BurstStrength * strength, scale);
            GoreSounds.Play(GoreSounds.Kind.Splat, at, Mathf.Clamp01(0.6f * strength), 0.9f, 1.1f);
            if (!Rich || Amount <= 0f) return;
            Color light = LightAt(at);
            var p = new ParticleSystem.EmitParams();
            Vector3 d = outward.sqrMagnitude > 1e-6f ? outward.normalized : Vector3.up;
            for (int i = 0; i < Tuning.BurstChunks; i++)
            {
                p.position = at;
                p.velocity = Cone(d, 70f) * (Random.Range(1.2f, 4.2f) * scale);
                p.startSize = Random.Range(0.009f, 0.028f) * scale;
                p.startLifetime = Random.Range(2.5f, 4f);
                p.rotation3D = Random.insideUnitSphere * 180f;
                p.angularVelocity3D = Random.insideUnitSphere * 400f;
                p.startColor = Color.Lerp(Dark, Bright, Random.value * 0.6f) * light;
                chunks.Emit(p, 1);
            }
            for (int i = 0; i < Tuning.BurstChips; i++)
            {
                p.position = at;
                p.velocity = Cone(d, 60f) * (Random.Range(1.5f, 4f) * scale);
                p.startSize = Random.Range(0.004f, 0.009f) * scale;
                p.startLifetime = Random.Range(2.5f, 4f);
                p.rotation3D = Random.insideUnitSphere * 180f;
                p.angularVelocity3D = Random.insideUnitSphere * 600f;
                p.startColor = new Color(0.86f, 0.82f, 0.74f) * light;
                chips.Emit(p, 1);
            }
        }

        public static void Torn(VRRig rig, Part part, GameObject[] pieces)
        {
            if (rig == null || !Ready()) return;
            float k = ArmUtilities.Scale(rig);
            Vector3 centre = rig.mainSkin != null ? rig.mainSkin.bounds.center : rig.transform.position;
            if (part == Part.Body)
            {
                if (pieces == null || pieces.Length < 2) return;
                Vector3 a = pieces[0].GetComponent<Collider>().bounds.center, b = pieces[1].GetComponent<Collider>().bounds.center;
                Vector3 cut = (a + b) * 0.5f, n = (a - b).normalized;
                Spray(cut, n, 1.2f, k);
                Spray(cut, -n, 1.2f, k);
                Bleed(pieces[0].transform, cut, -n, k, Tuning.PieceSeconds, Tuning.PieceBeats, 0.8f, Tuning.PieceSeconds + 6f);
                Bleed(pieces[1].transform, cut, n, k, Tuning.PieceSeconds, Tuning.PieceBeats, 0.8f, Tuning.PieceSeconds + 6f);
                Splats.Pool(a, Tuning.PoolHalf * k, Tuning.PoolSeconds);
                Splats.Pool(b, Tuning.PoolHalf * k, Tuning.PoolSeconds);
                Stains.HitPiece(pieces[0], cut, Tuning.StumpStain * 1.4f * k, 1f);
                Stains.HitPiece(pieces[1], cut, Tuning.StumpStain * 1.4f * k, 1f);
                Stains.Splash(cut, 1.6f);
                GoreSounds.Play(GoreSounds.Kind.Gush, cut, 1f, 0.85f, 1f, true);
                return;
            }
            Transform joint = ArmUtilities.TearBone(rig, part);
            Vector3 at = part == Part.Head ? ArmUtilities.Neck(rig) : joint != null ? joint.position : centre;
            Vector3 outward = (at - centre).normalized + Vector3.up * 0.6f;
            if (part == Part.Head) outward = rig.transform.up;
            Spray(at, outward, 1f, k);
            Stains.HitSoon(rig, at, Tuning.StumpStain * k, 1f);
            Transform stumpOn = joint != null && joint.parent != null ? joint.parent : rig.transform;
            Bleed(stumpOn, at, outward, k, Tuning.StumpSeconds, Tuning.StumpBeats, 0.9f, Tuning.StumpSeconds + Tuning.StumpDrips);
            Splats.Pool(at, Tuning.PoolStump * k, Tuning.PoolSeconds);
            if (pieces != null && pieces.Length > 0 && pieces[0] != null)
            {
                Stains.HitPiece(pieces[0], at, Tuning.StumpStain * k, 1f);
                Vector3 pieceMid = pieces[pieces.Length - 1].transform.position;
                Bleed(pieces[0].transform, at, (at - pieceMid).normalized, k, Tuning.PieceSeconds, Tuning.PieceBeats, 0.6f, Tuning.PieceSeconds + 4f);
            }
            Stains.Splash(at, part == Part.Head ? 1.2f : 0.9f);
            GoreSounds.Play(GoreSounds.Kind.Gush, at, 0.9f, 0.9f, 1.08f, true);
        }

        public static void TornLoose(Transform stump, Transform piece, Vector3 at, Vector3 outOfStump, float k)
        {
            if (!Ready()) return;
            Spray(at, outOfStump + Vector3.up * 0.4f, 0.8f, k);
            Bleed(stump, at, outOfStump, k, Tuning.PieceSeconds, Tuning.PieceBeats, 0.7f, Tuning.PieceSeconds + 8f);
            Bleed(piece, at, -outOfStump, k, Tuning.PieceSeconds, Tuning.PieceBeats, 0.6f, Tuning.PieceSeconds + 4f);
            Splats.Pool(at, Tuning.PoolStump * k, Tuning.PoolSeconds);
            Stains.HitPiece(stump.gameObject, at, Tuning.StumpStain * k, 1f);
            if (piece != null) Stains.HitPiece(piece.gameObject, at, Tuning.StumpStain * k, 1f);
            Stains.Splash(at, 0.9f);
            GoreSounds.Play(GoreSounds.Kind.Gush, at, 0.8f, 0.9f, 1.08f, true);
        }

        static void Bleed(Transform on, Vector3 at, Vector3 dir, float scale, float seconds, int beats, float strength, float dripUntil)
        {
            if (on == null) return;
            float now = Time.time;
            sources.Add(new Source
            {
                On = on, Local = on.InverseTransformPoint(at), LocalDir = on.InverseTransformDirection(dir.normalized), Scale = scale,
                Start = now, Seconds = seconds, Beats = beats, Strength = strength, NextDrip = now + seconds, DripUntil = now + dripUntil
            });
        }

        public static void Tick()
        {
            if (sources.Count == 0) return;
            float now = Time.time;
            for (int i = sources.Count - 1; i >= 0; i--)
            {
                Source s = sources[i];
                if (s.On == null || now > s.DripUntil) { sources.RemoveAt(i); continue; }
                Vector3 at = s.On.TransformPoint(s.Local), dir = s.On.TransformDirection(s.LocalDir);
                while (s.Done < s.Beats && now - s.Start >= s.Seconds * (s.Done + 1) / s.Beats)
                {
                    Spray(at, dir + Vector3.up * 0.5f, s.Strength * Mathf.Pow(Tuning.BeatFade, s.Done + 1), s.Scale);
                    s.Done++;
                }
                if (now >= s.NextDrip && s.Done >= s.Beats)
                {
                    s.NextDrip = now + Random.Range(0.25f, 0.8f) / Mathf.Max(0.25f, Amount);
                    Drip(at, s.Scale);
                }
            }
        }

        static void Drip(Vector3 at, float scale)
        {
            if (Allow(1) == 0) return;
            var p = new ParticleSystem.EmitParams
            {
                position = at + Random.insideUnitSphere * (0.02f * scale),
                velocity = Random.insideUnitSphere * 0.15f,
                startSize = Random.Range(0.008f, 0.014f) * scale,
                startLifetime = 2.5f,
                startColor = Tint(LightAt(at))
            };
            drops.Emit(p, 1);
        }

        static int Allow(int ask)
        {
            if (Amount <= 0f || ask <= 0) return 0;
            float now = Time.time;
            used = Mathf.Max(0f, used - Tuning.BloodBudget * (now - drained) / Tuning.BudgetRefill);
            drained = now;
            int give = Mathf.Min(Tuning.SprayMax, Mathf.Max(Mathf.CeilToInt(ask * 0.12f), Mathf.Min(ask, Mathf.FloorToInt(Tuning.BloodBudget - used))));
            used += give;
            return give;
        }

        static bool Rich => used < Tuning.BloodBudget * 0.65f;

        static Vector3 Cone(Vector3 dir, float degrees)
        {
            Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.right).normalized, other = Vector3.Cross(dir, side);
            Vector2 r = Random.insideUnitCircle * Mathf.Tan(degrees * 0.5f * Mathf.Deg2Rad);
            return (dir + side * r.x + other * r.y).normalized;
        }

        static Color32 Tint(Color light)
        {
            Color c = Color.Lerp(Dark, Bright, Random.value) * light;
            c.a = 1f;
            return c;
        }

        public static Color LightAt(Vector3 at)
        {
            SphericalHarmonicsL2 sh;
            LightProbes.GetInterpolatedProbe(at, null, out sh);
            sh.Evaluate(up, lit);
            float v = Mathf.Clamp((lit[0].r + lit[0].g + lit[0].b) / 3f, 0.05f, 1f);
            return new Color(v * 0.8f + 0.03f, v * 0.8f + 0.03f, v * 0.8f + 0.03f, 1f);
        }

        public static void Warm() { Ready(); Splats.Warm(); }

        static bool Ready()
        {
            if (holder != null) return true;
            walk = ToyPlayer.MapMask;
            holder = new GameObject("iiMenu_Gore blood");
            Object.DontDestroyOnLoad(holder);
            Texture2D dot = Dot();
            Material drop = ParticleMaterial(dot, false), fog = ParticleMaterial(dot, true), lumps = LumpMaterial();
            Mesh lump = Lump();
            made.AddRange(new Object[] { dot, drop, fog, lumps, lump });
            drops = Emitter("drops", drop, true, Tuning.BloodGravity, Tuning.BloodBudget, null);
            mist = Emitter("mist", fog, false, 0.35f, Tuning.BloodBudget, null);
            chunks = Emitter("chunks", lumps, true, 1f, 200, lump);
            chips = Emitter("chips", lumps, true, 1f, 100, lump);
            streaks = Emitter("streaks", drop, true, Tuning.BloodGravity, 400, null);
            Falls(drops, 0.006f);
            Falls(streaks, Tuning.ShotStretch);
            return true;
        }

        static void Falls(ParticleSystem system, float stretch)
        {
            var r = system.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 1.2f;
            r.velocityScale = stretch;
            var col = system.collision;
            col.lifetimeLoss = 1f;
            col.sendCollisionMessages = true;
            system.gameObject.AddComponent<DropHits>();
        }

        static ParticleSystem Emitter(string name, Material mat, bool collide, float gravity, int max, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(holder.transform, false);
            go.SetActive(false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            main.startSpeed = 0f;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0f)));
            if (collide)
            {
                var col = ps.collision;
                col.enabled = true;
                col.type = ParticleSystemCollisionType.World;
                col.mode = ParticleSystemCollisionMode.Collision3D;
                col.collidesWith = walk | (1 << ToyPlayer.PropLayer);
                col.dampen = 0.85f;
                col.bounce = 0.05f;
                col.radiusScale = 0.5f;
                col.quality = ParticleSystemCollisionQuality.High;
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (mesh != null) { r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = mesh; }
            go.SetActive(true);
            ps.Play();
            return ps;
        }

        static Material ParticleMaterial(Texture2D dot, bool soft)
        {
            if (!soft && Looks.Drop != null)
            {
                var ours = new Material(Looks.Drop) { name = "iiMenu_Gore drop" };
                return ours;
            }
            Shader sh = GameObj.FindShader("Universal Render Pipeline/Particles/Unlit") ?? GameObj.FindShader("Universal Render Pipeline/Unlit") ?? Pieces.FleshMaterial.shader;
            var m = new Material(sh) { name = soft ? "iiMenu_Gore mist" : "iiMenu_Gore drop" };
            m.SetTexture("_BaseMap", dot);
            m.SetColor("_BaseColor", Color.white);
            if (soft)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            else
            {
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.5f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)RenderQueue.AlphaTest;
            }
            return m;
        }

        static Material LumpMaterial()
        {
            Shader sh = GameObj.FindShader("Universal Render Pipeline/Particles/Lit") ?? GameObj.FindShader("Universal Render Pipeline/Particles/Unlit") ?? Pieces.FleshMaterial.shader;
            var m = new Material(sh) { name = "iiMenu_Gore lump" };
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.45f);
            return m;
        }

        static Texture2D Dot()
        {
            const int n = 32;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "iiMenu_Gore drop" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude / (n / 2f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01((1f - d) * 4f)));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        static Mesh Lump()
        {
            var src = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh m = Object.Instantiate(src.GetComponent<MeshFilter>().sharedMesh);
            Object.Destroy(src);
            Vector3[] v = m.vertices;
            for (int i = 0; i < v.Length; i++) v[i] *= 0.75f + 0.5f * Mathf.Repeat(Mathf.Sin(Vector3.Dot(v[i], new Vector3(12.9898f, 78.233f, 37.719f))) * 43758.5453f, 1f);
            m.vertices = v;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        public static void Stop()
        {
            sources.Clear();
            if (holder == null) return;
            foreach (ParticleSystem system in new[] { drops, mist, chunks, chips, streaks }) system.Clear();
        }

        public static void Clear()
        {
            sources.Clear();
            if (holder != null) Object.Destroy(holder);
            holder = null;
            foreach (Object thing in made) Object.Destroy(thing);
            made.Clear();
            used = 0f;
        }
    }

    public static class Splats
    {
        const int Max = 256, Shapes = 16, Sheet = 256, Cell = Sheet / 4;
        const float Lift = 0.002f;

        public static float Life = 55f;

        static GameObject go;
        static Mesh mesh;
        static Material look;
        static Texture2D sheet;
        static readonly Vector3[] v = new Vector3[Max * 4], at = new Vector3[Max], normal = new Vector3[Max], along = new Vector3[Max];
        static readonly Vector2[] uv = new Vector2[Max * 4], level = new Vector2[Max * 4];
        static readonly Vector3[] normals = new Vector3[Max * 4];
        static bool lit;
        static readonly Color32[] colour = new Color32[Max * 4];
        static readonly Color32[] tint = new Color32[Max];
        static readonly float[] born = new float[Max], size = new float[Max], stretch = new float[Max], grow = new float[Max];
        static int next, walk, frameStart, madeThisFrame;
        static bool dirty;
        static float nextFade;

        public static void Drop(Vector3 point, Vector3 surface, Vector3 velocity, float scale)
        {
            if (Blood.Amount <= 0f || !Ready()) return;
            if (Time.frameCount != frameStart) { frameStart = Time.frameCount; madeThisFrame = 0; }
            if (madeThisFrame >= Tuning.SplatsPerFrame) return;
            Vector3 flow = Vector3.ProjectOnPlane(velocity, surface);
            float speed = velocity.magnitude, grazing = speed > 1e-3f ? flow.magnitude / speed : 0f;
            float s = Random.Range(Tuning.SplatMin, Tuning.SplatMax) * scale * Mathf.Lerp(0.8f, 1.3f, Mathf.Clamp01(speed / 6f));
            float len = Mathf.Lerp(1f, Tuning.SplatStreak, grazing * grazing * grazing);
            if (Place(point, surface, flow, s, len, 0f)) madeThisFrame++;
        }

        public static void Pool(Vector3 from, float radius, float seconds)
        {
            if (Blood.Amount <= 0f || !Ready()) return;
            radius *= Mathf.Sqrt(Blood.Amount);
            RaycastHit hit;
            if (!Physics.Raycast(from + Vector3.up * 0.05f, Vector3.down, out hit, 1.5f, walk, QueryTriggerInteraction.Ignore)) return;
            Place(hit.point, hit.normal, Random.onUnitSphere, radius, Random.Range(1f, 1.3f), seconds);
        }

        static bool Place(Vector3 point, Vector3 surface, Vector3 flow, float s, float len, float growSeconds)
        {
            Vector3 n = surface.normalized;
            Vector3 right = Vector3.ProjectOnPlane(flow.sqrMagnitude > 1e-6f ? flow : Random.onUnitSphere, n).normalized;
            if (right.sqrMagnitude < 0.5f) right = Vector3.ProjectOnPlane(Vector3.right, n).normalized;
            for (int tries = 0; tries < 3; tries++, s *= 0.55f)
            {
                if (growSeconds <= 0f && !Corners(point, n, right, s * len, s)) continue;
                int i = next;
                next = (next + 1) % Max;
                at[i] = point + n * Lift; normal[i] = n; along[i] = right; size[i] = s; stretch[i] = len;
                born[i] = Time.time; grow[i] = growSeconds;
                Color c = Color.Lerp(new Color(0.1f, 0.004f, 0.007f), new Color(0.19f, 0.01f, 0.014f), Random.value);
                Color light = Blood.LightAt(point);
                if (!lit) c *= light;
                tint[i] = new Color(c.r, c.g, c.b, 0.95f);
                for (int k = 0; k < 4; k++) { normals[i * 4 + k] = n; level[i * 4 + k] = new Vector2(light.r, 0f); }
                int shape = Random.Range(0, Shapes);
                Vector2 o = new Vector2(shape % 4, shape / 4) * 0.25f;
                uv[i * 4] = o; uv[i * 4 + 1] = o + new Vector2(0.25f, 0f); uv[i * 4 + 2] = o + new Vector2(0.25f, 0.25f); uv[i * 4 + 3] = o + new Vector2(0f, 0.25f);
                Shape(i, growSeconds > 0f ? 0.05f : 1f);
                for (int k = 0; k < 4; k++) colour[i * 4 + k] = tint[i];
                dirty = true;
                return true;
            }
            return false;
        }

        static bool Corners(Vector3 p, Vector3 n, Vector3 right, float a, float b)
        {
            Vector3 fwd = Vector3.Cross(n, right);
            for (int k = 0; k < 4; k++)
            {
                Vector3 c = p + right * (k == 0 || k == 3 ? -a : a) + fwd * (k < 2 ? -b : b);
                if (!Physics.Raycast(c + n * 0.02f, -n, 0.045f, walk, QueryTriggerInteraction.Ignore)) return false;
            }
            return true;
        }

        static void Shape(int i, float amount)
        {
            Vector3 right = along[i] * (size[i] * stretch[i] * amount), fwd = Vector3.Cross(normal[i], along[i]) * (size[i] * amount);
            v[i * 4] = at[i] - right - fwd; v[i * 4 + 1] = at[i] + right - fwd; v[i * 4 + 2] = at[i] + right + fwd; v[i * 4 + 3] = at[i] - right + fwd;
        }

        public static void Tick()
        {
            if (go == null) return;
            float now = Time.time;
            for (int i = 0; i < Max; i++)
            {
                if (grow[i] <= 0f || born[i] <= 0f) continue;
                float t = Mathf.Clamp01((now - born[i]) / grow[i]);
                Shape(i, Mathf.Lerp(0.05f, 1f, 1f - (1f - t) * (1f - t)));
                if (t >= 1f) grow[i] = 0f;
                dirty = true;
            }
            if (now >= nextFade)
            {
                nextFade = now + 0.25f;
                for (int i = 0; i < Max; i++)
                {
                    if (born[i] <= 0f) continue;
                    float left = Life - (now - born[i]);
                    byte a = (byte)(tint[i].a * Mathf.Clamp01(left / Mathf.Min(Tuning.SplatFade, Life)));
                    if (left <= 0f) { born[i] = 0f; for (int k = 0; k < 4; k++) v[i * 4 + k] = Vector3.zero; dirty = true; continue; }
                    if (colour[i * 4].a == a) continue;
                    for (int k = 0; k < 4; k++) colour[i * 4 + k].a = a;
                    dirty = true;
                }
            }
            if (!dirty) return;
            dirty = false;
            mesh.vertices = v;
            mesh.normals = normals;
            mesh.colors32 = colour;
            mesh.uv = uv;
            mesh.uv2 = level;
            mesh.RecalculateBounds();
        }

        public static void Warm() => Ready();

        static bool Ready()
        {
            if (go != null) return true;
            walk = ToyPlayer.MapMask;
            go = new GameObject("iiMenu_Gore splats");
            Object.DontDestroyOnLoad(go);
            mesh = new Mesh { name = "iiMenu_Gore splats" };
            mesh.MarkDynamic();
            var tris = new int[Max * 6];
            for (int i = 0; i < Max; i++)
            {
                tris[i * 6] = i * 4; tris[i * 6 + 1] = i * 4 + 2; tris[i * 6 + 2] = i * 4 + 1;
                tris[i * 6 + 3] = i * 4; tris[i * 6 + 4] = i * 4 + 3; tris[i * 6 + 5] = i * 4 + 2;
            }
            mesh.vertices = v; mesh.uv = uv; mesh.colors32 = colour;
            mesh.triangles = tris;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = look = Material();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return true;
        }

        static Material Material()
        {
            lit = false;
            if (Looks.Splat != null)
            {
                var ours = new Material(Looks.Splat) { name = "iiMenu_Gore splat" };
                ours.SetTexture("_MainTex", sheet = SheetTexture());
                return ours;
            }
            Shader sh = GameObj.FindShader("Sprites/Default");
            if (sh == null) sh = GameObj.FindShader("Universal Render Pipeline/Particles/Unlit") ?? Pieces.FleshMaterial.shader;
            var m = new Material(sh) { name = "iiMenu_Gore splat" };
            sheet = SheetTexture();
            m.SetTexture("_BaseMap", sheet);
            m.SetTexture("_MainTex", sheet);
            m.SetColor("_BaseColor", Color.white);
            m.SetColor("_Color", Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent - 10;
            return m;
        }

        static Texture2D SheetTexture()
        {
            var px = new Color32[Sheet * Sheet];
            var rng = new System.Random(1234);
            for (int s = 0; s < Shapes; s++)
            {
                int ox = (s % 4) * Cell, oy = (s / 4) * Cell;
                float r0 = 0.26f + (float)rng.NextDouble() * 0.08f;
                var waves = new float[3];
                for (int w = 0; w < waves.Length; w++) waves[w] = (float)rng.NextDouble() * 6.283f;
                int sats = 3 + rng.Next(6);
                var satAt = new Vector2[sats];
                var satR = new float[sats];
                for (int k = 0; k < sats; k++)
                {
                    float ang = (float)rng.NextDouble() * 6.283f, dist = r0 + 0.05f + (float)rng.NextDouble() * 0.14f;
                    satAt[k] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist;
                    satR[k] = 0.015f + (float)rng.NextDouble() * 0.04f;
                }
                for (int y = 0; y < Cell; y++)
                    for (int x = 0; x < Cell; x++)
                    {
                        var p = new Vector2((x + 0.5f) / Cell - 0.5f, (y + 0.5f) / Cell - 0.5f);
                        float ang = Mathf.Atan2(p.y, p.x);
                        float edge = r0 * (1f + 0.12f * Mathf.Sin(3 * ang + waves[0]) + 0.08f * Mathf.Sin(5 * ang + waves[1]) + 0.05f * Mathf.Sin(9 * ang + waves[2]));
                        float inside = (edge - p.magnitude) / edge;
                        for (int k = 0; k < sats; k++) inside = Mathf.Max(inside, (satR[k] - (p - satAt[k]).magnitude) / satR[k] * 0.6f);
                        float a = Mathf.Clamp01(inside * 12f);
                        byte g = (byte)(255 * Mathf.Lerp(0.82f, 1f, Mathf.Clamp01(inside * 6f)));
                        px[(oy + y) * Sheet + ox + x] = new Color32(g, g, g, (byte)(255 * a));
                    }
            }
            var t = new Texture2D(Sheet, Sheet, TextureFormat.RGBA32, true) { name = "iiMenu_Gore splats", wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        public static void Clear()
        {
            if (go != null) Object.Destroy(go);
            go = null;
            Object.Destroy(mesh);
            Object.Destroy(look);
            Object.Destroy(sheet);
            for (int i = 0; i < Max; i++) { born[i] = 0f; grow[i] = 0f; }
            System.Array.Clear(v, 0, v.Length);
        }
    }

    public sealed class DropHits : MonoBehaviour
    {
        ParticleSystem system;
        readonly List<ParticleCollisionEvent> events = new List<ParticleCollisionEvent>();

        void Awake() => system = GetComponent<ParticleSystem>();

        void OnParticleCollision(GameObject other)
        {
            int n = system.GetCollisionEvents(other, events);
            Rigidbody body = other.GetComponent<Rigidbody>() ?? other.GetComponentInParent<Rigidbody>();
            Impact mark = body != null ? body.GetComponent<Impact>() : null;
            for (int i = 0; i < n; i++)
            {
                if (mark == null) Splats.Drop(events[i].intersection, events[i].normal, events[i].velocity, 1f);
                else if (mark.Piece == null) Stains.Hit(ArmUtilities.RigOf(mark.Actor), events[i].intersection, Random.Range(0.01f, 0.025f), Tuning.DropStain);
                else Stains.HitPiece(mark.gameObject, events[i].intersection, Random.Range(0.01f, 0.025f), Tuning.DropStain);
            }
        }
    }
}
