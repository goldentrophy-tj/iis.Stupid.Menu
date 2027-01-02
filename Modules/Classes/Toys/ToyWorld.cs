/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyWorld.cs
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

using iiMenu.Modules.Classes.Anime;
using iiMenu.Modules.Classes.Haptics;
using iiMenu.Modules.Classes.Minigames;
using GorillaLocomotion;
using iiMenu.Core;
using iiMenu.Libraries.Audio;
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Toys
{
    public struct ToyHit
    {
        public Vector3 point, push;
        public float damage;
        public bool blast, melee;
    }

    /// <summary>Anything a toy weapon can hit: props, dummies, nextbots and monsters. Players never are one.</summary>
    public interface IToyTarget
    {
        Vector3 Center { get; }
        void Hit(ToyHit hit);
    }

    /// <summary>Holds everything the toys spawn. It exists only while a toy is on, and takes all of it along when the last one is turned off.</summary>
    public sealed class ToyWorld : MonoBehaviour
    {
        private static readonly HashSet<string> users = new HashSet<string>();
        private static ToyWorld instance;

        public static readonly List<IToyTarget> Targets = new List<IToyTarget>();
        public static bool CameraShake = true, PushPlayer;
        public static float Volume = 0.6f;
        public static event Action<float> Tick;

        public static bool Exists => instance != null;
        public static Transform Root => instance.transform;

        public static void Use(string user)
        {
            users.Add(user);
            if (instance != null)
                return;

            GameObject root = new GameObject("iiMenu_Toys");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<ToyWorld>();
            instance.Build();
        }

        public static bool Uses(string user) => users.Contains(user);

        public static void Drop(string user)
        {
            users.Remove(user);
            if (users.Count > 0 || instance == null)
                return;

            Destroy(instance.gameObject);
            instance = null;
            Targets.Clear();
            AnimeFx.Free();
            ToyKit.Free();
            MiniSurface.Free();
        }

        private sealed class Tracer
        {
            public Transform transform;
            public MeshRenderer renderer;
            public float width, life, age;
        }

        private sealed class Pool
        {
            public Transform transform;
            public MeshRenderer renderer;
            public float life, age;
            public Color color;
        }

        private sealed class Number
        {
            public TextMeshPro text;
            public float age = 9f;
            public Vector3 position;
        }

        private sealed class Lamp
        {
            public Light light;
            public float age, life, strength;
        }

        private readonly Tracer[] tracers = new Tracer[48];
        private readonly Transform[] marks = new Transform[64];
        private readonly Pool[] pools = new Pool[10];
        private readonly Number[] numbers = new Number[10];
        private readonly AudioSource[] speakers = new AudioSource[20];
        private readonly Transform[] follows = new Transform[20];
        private readonly List<Lamp> lamps = new List<Lamp>();
        private readonly List<(float at, Action action)> later = new List<(float, Action)>();
        private MaterialPropertyBlock block;
        private Material markMaterial, tracerMaterial;
        private ParticleSystem puffs, bits;
        private int nextTracer, nextMark, nextPool, nextNumber, nextSpeaker;
        private float shake;
        private bool shaken;
        private Vector3 shakenPosition;
        private Quaternion shakenRotation;
        private Transform shakenParent;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private void Build()
        {
            block = new MaterialPropertyBlock();
            markMaterial = ToyKit.Blended(ToyKit.Dot, false);
            markMaterial.color = new Color(0.05f, 0.05f, 0.05f, 0.85f);
            tracerMaterial = ToyKit.Blended(null, true);
            OwnedAssets.Track(gameObject, markMaterial);
            OwnedAssets.Track(gameObject, tracerMaterial);
            puffs = Particles("Puffs", ToyKit.Painted, 700, 0f);
            Material chunk = new Material(ToyPlayer.SpriteShader);
            OwnedAssets.Track(gameObject, chunk);
            bits = Particles("Bits", chunk, 500, 1f);

            Mesh beam = new ToyMesh().Box(new Vector3(0f, 0f, 0.5f), Vector3.one, Color.white, glow: true).Build();
            OwnedAssets.Track(gameObject, beam);
            for (int i = 0; i < tracers.Length; i++)
            {
                MeshRenderer renderer = ToyKit.Quad("Tracer", transform, tracerMaterial);
                renderer.GetComponent<MeshFilter>().sharedMesh = beam;
                renderer.enabled = false;
                tracers[i] = new Tracer { transform = renderer.transform, renderer = renderer };
            }

            for (int i = 0; i < pools.Length; i++)
            {
                MeshRenderer renderer = ToyKit.Quad("Glow", transform, ToyKit.Glow);
                renderer.enabled = false;
                pools[i] = new Pool { transform = renderer.transform, renderer = renderer };
            }

            for (int i = 0; i < speakers.Length; i++)
                speakers[i] = Speaker("Speaker", transform);

            Application.onBeforeRender += BeforeRender;
            RenderPipelineManager.endContextRendering += AfterRender;
        }

        public static AudioSource Speaker(string name, Transform parent)
        {
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            AudioSource source = holder.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 2f;
            source.maxDistance = 60f;
            source.dopplerLevel = 0f;
            return source;
        }

        private ParticleSystem Particles(string name, Material material, int most, float gravity)
        {
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(transform, false);
            ParticleSystem system = holder.AddComponent<ParticleSystem>();
            system.Stop();
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            main.playOnAwake = false;
            main.gravityModifier = gravity;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            if (gravity == 0f)
            {
                ParticleSystem.SizeOverLifetimeModule grow = system.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.5f));
                ParticleSystem.LimitVelocityOverLifetimeModule drag = system.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.drag = 2.5f;
                drag.limit = 100f;
            }
            ParticleSystemRenderer renderer = holder.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.maxParticleSize = 5f;
            return system;
        }

        private void Update()
        {
            if (!ToyPlayer.Ready)
                return;

            float delta = Time.deltaTime;
            for (int i = later.Count - 1; i >= 0; i--)
            {
                if (Time.time < later[i].at)
                    continue;
                Action action = later[i].action;
                later.RemoveAt(i);
                action();
            }

            Tick?.Invoke(delta);

            if (instance != this)
                return;

            foreach (Tracer tracer in tracers)
            {
                if (tracer.life <= 0f)
                    continue;
                tracer.age += delta;
                float left = 1f - tracer.age / tracer.life;
                if (left <= 0f)
                {
                    tracer.life = 0f;
                    tracer.renderer.enabled = false;
                    continue;
                }
                Vector3 scale = tracer.transform.localScale;
                scale.x = scale.y = tracer.width * left;
                tracer.transform.localScale = scale;
            }

            foreach (Pool pool in pools)
            {
                if (pool.life <= 0f)
                    continue;
                pool.age += delta;
                float left = 1f - pool.age / pool.life;
                pool.renderer.enabled = left > 0f;
                if (left <= 0f)
                {
                    pool.life = 0f;
                    continue;
                }
                Paint(pool.renderer, pool.color * new Color(1f, 1f, 1f, left));
            }

            for (int i = lamps.Count - 1; i >= 0; i--)
            {
                Lamp lamp = lamps[i];
                lamp.age += delta;
                if (lamp.age >= lamp.life)
                {
                    Destroy(lamp.light.gameObject);
                    lamps.RemoveAt(i);
                }
                else
                    lamp.light.intensity = lamp.strength * (1f - lamp.age / lamp.life);
            }

            foreach (Number number in numbers)
            {
                if (number == null || number.age > 1f)
                    continue;
                number.age += delta;
                Transform label = number.text.transform;
                label.position = number.position + Vector3.up * (Mathf.Max(0f, number.age) * 0.5f);
                label.rotation = Quaternion.LookRotation(label.position - ToyPlayer.Camera.position);
                number.text.alpha = Mathf.Clamp01(2.5f - number.age * 2.5f);
                number.text.enabled = number.age <= 1f;
            }

            shake = Mathf.Max(0f, shake - delta * Mathf.Max(0.8f, shake * 2.5f));
            ToyKit.Flush();
        }

        private void LateUpdate()
        {
            for (int i = 0; i < follows.Length; i++)
                if (follows[i] != null)
                    speakers[i].transform.position = follows[i].position;
            ToyKit.Flush();
        }

        private void Paint(Renderer renderer, Color color)
        {
            block.SetColor(BaseColor, color);
            renderer.SetPropertyBlock(block);
        }

        #region Camera shake

        // Moved right before drawing and put back right after, so the game never plays with a shaken camera
        private void BeforeRender()
        {
            if (shaken || shake < 0.01f || !CameraShake || !ToyPlayer.Ready)
                return;

            shakenParent = ToyPlayer.Camera.parent;
            if (shakenParent == null || shakenParent.GetComponent<Rigidbody>() != null)
                return;

            shakenPosition = shakenParent.localPosition;
            shakenRotation = shakenParent.localRotation;
            float strength = Mathf.Min(shake, 1f), time = Time.unscaledTime * 24f;
            Vector3 Wave(float seed) => new Vector3(Mathf.PerlinNoise(time, seed) - 0.5f, Mathf.PerlinNoise(time, seed + 7f) - 0.5f, Mathf.PerlinNoise(time, seed + 13f) - 0.5f);
            Vector3 pivot = ToyPlayer.Camera.position;
            shakenParent.position += Wave(1f) * (0.07f * strength * ToyPlayer.Scale);
            Quaternion.Euler(Wave(31f) * (3f * strength)).ToAngleAxis(out float angle, out Vector3 axis);
            shakenParent.RotateAround(pivot, axis, angle);
            shaken = true;
        }

        private void AfterRender(ScriptableRenderContext context, List<Camera> cameras) => Unshake();

        private void Unshake()
        {
            if (!shaken)
                return;
            shaken = false;
            if (shakenParent == null)
                return;
            shakenParent.localPosition = shakenPosition;
            shakenParent.localRotation = shakenRotation;
        }

        private void OnDestroy()
        {
            Application.onBeforeRender -= BeforeRender;
            RenderPipelineManager.endContextRendering -= AfterRender;
            Unshake();
        }

        public static void Shake(Vector3 from, float strength, float reach)
        {
            float near = 1f - Vector3.Distance(from, ToyPlayer.Head) / reach;
            if (near > 0f)
                instance.shake = Mathf.Max(instance.shake, strength * near);
        }

        #endregion

        #region Effects

        public static void Later(float seconds, Action action) 
        {
            if (instance != null)
                instance.later.Add((Time.time + seconds, action));
        }

        public static void Play(string sound, Vector3 position, float volume = 1f, float pitch = 0f, string share = SharedSounds.Toys)
        {
            AudioClip clip = ToyKit.Sound(sound);
            if (clip != null)
                Play(clip, position, volume, pitch, share);
            else
                instance.StartCoroutine(PlayLate(sound, loaded => Play(loaded, position, volume, pitch, share)));
        }

        /// <summary>A sound that moves with what makes it. Each transform has one voice, so a new sound cuts off its last one.</summary>
        public static void PlayOn(Transform follow, string sound, float volume = 1f, float pitch = 1f, string share = SharedSounds.Toys)
        {
            if (follow == null)
                return;
            AudioClip clip = ToyKit.Sound(sound);
            if (clip != null)
                PlayOn(follow, clip, volume, pitch, share);
            else
                instance.StartCoroutine(PlayLate(sound, loaded => PlayOn(follow, loaded, volume, pitch, share)));
        }

        public static void PlayOn(Transform follow, AudioClip clip, float volume = 1f, float pitch = 1f, string share = SharedSounds.Toys)
        {
            if (follow == null)
                return;
            for (int i = 0; i < instance.follows.Length; i++)
            {
                if (instance.follows[i] != follow)
                    continue;
                instance.follows[i] = null;
                instance.speakers[i].Stop();
                SharedSounds.Share(instance.speakers[i], null);
            }
            Play(clip, follow.position, volume, pitch, share);
            instance.follows[(instance.nextSpeaker - 1) % instance.speakers.Length] = follow;
        }

        public static bool Talking(Transform follow)
        {
            for (int i = 0; i < instance.follows.Length; i++)
                if (instance.follows[i] == follow && instance.speakers[i].isPlaying)
                    return true;
            return false;
        }

        public static void Hush(Transform follow)
        {
            for (int i = 0; i < instance.follows.Length; i++)
                if (instance.follows[i] == follow)
                    instance.speakers[i].Stop();
        }

        // Better silent than out of time with what is on screen
        private static IEnumerator PlayLate(string sound, Action<AudioClip> play)
        {
            float until = Time.unscaledTime + 0.3f;
            while (Time.unscaledTime < until)
            {
                yield return null;
                AudioClip clip = ToyKit.Sound(sound);
                if (clip == null)
                    continue;
                play(clip);
                yield break;
            }
        }

        public static void Play(AudioClip clip, Vector3 position, float volume = 1f, float pitch = 0f, string share = SharedSounds.Toys)
        {
            int speaker = instance.nextSpeaker++ % instance.speakers.Length;
            for (int i = 1; i < instance.speakers.Length && instance.follows[speaker] != null && instance.speakers[speaker].isPlaying; i++)
                speaker = instance.nextSpeaker++ % instance.speakers.Length;
            instance.follows[speaker] = null;
            AudioSource source = instance.speakers[speaker];
            source.transform.position = position;
            source.pitch = pitch > 0f ? pitch : Random.Range(0.93f, 1.07f);
            source.clip = clip;
            source.volume = volume * Volume;
            source.Play();
            SharedSounds.Share(source, share);
        }

        /// <summary>The sound of the surface at a point, for something heavy landing on it.</summary>
        public static void Thud(Vector3 point, Vector3 normal, float volume = 1f, string share = SharedSounds.Toys)
        {
            float pitch = Random.Range(0.8f, 0.9f);
            AudioClip clip = Physics.Raycast(point + normal * 0.2f, -normal, out RaycastHit hit, 0.4f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? SurfaceSound(hit) : null;
            if (clip != null)
                Play(clip, point, volume, pitch, share);
            else
                Play("thud", point, volume, pitch, share);
        }

        // The same pick as a hand tap. GTPlayer.GetSlidePercentage does it too, but it also changes what the player is standing on
        private static AudioClip SurfaceSound(RaycastHit hit)
        {
            List<GTPlayer.MaterialData> surfaces = References.Player.materialData;
            int index = 0;
            if (hit.collider.TryGetComponent(out GorillaSurfaceOverride surface))
                index = surface.overrideIndex;
            else if (hit.collider is MeshCollider { convex: false } collider && collider.sharedMesh != null && collider.TryGetComponent(out Renderer renderer))
            {
                Material[] materials = renderer.sharedMaterials;
                long left = hit.triangleIndex * 3L;
                for (int i = 0; i < materials.Length && i < collider.sharedMesh.subMeshCount; i++)
                {
                    left -= collider.sharedMesh.GetIndexCount(i);
                    if (left >= 0)
                        continue;
                    string name = materials[i] != null ? materials[i].name : "";
                    if (name.EndsWith("Uber"))
                        name = name[..^4];
                    index = surfaces.FindIndex(entry => entry.matName == name);
                    break;
                }
            }
            if (index < 0 || index >= surfaces.Count)
                index = 0;
            return surfaces[index].overrideAudio ? surfaces[index].audio : surfaces[0].audio;
        }

        public static void Trace(Vector3 from, Vector3 to, Color color, float width, float life)
        {
            Vector3 line = to - from;
            if (line.sqrMagnitude < 0.0001f)
                return;
            Tracer tracer = instance.tracers[instance.nextTracer++ % instance.tracers.Length];
            tracer.width = width * ToyPlayer.Scale;
            tracer.life = life;
            tracer.age = 0f;
            tracer.transform.SetPositionAndRotation(from, Quaternion.LookRotation(line));
            tracer.transform.localScale = new Vector3(tracer.width, tracer.width, line.magnitude);
            tracer.renderer.enabled = true;
            instance.Paint(tracer.renderer, color);
        }

        public static void Bolt(Vector3 from, Vector3 to, Color color, float width, float life)
        {
            const int steps = 5;
            float wild = Vector3.Distance(from, to) * 0.09f;
            Vector3 last = from;
            for (int i = 1; i <= steps; i++)
            {
                Vector3 next = Vector3.Lerp(from, to, i / (float)steps) + (i == steps ? Vector3.zero : Random.insideUnitSphere * wild);
                Trace(last, next, color, width, life);
                last = next;
            }
        }

        public static void Puff(Vector3 position, Vector3 velocity, Color color, float size, float life) =>
            instance.puffs.Emit(new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startColor = color,
                startSize = size,
                startLifetime = life,
                rotation = Random.Range(0f, 360f)
            }, 1);

        public static void Sparks(Vector3 position, Vector3 direction, Color color, int count, float speed, float size = 0.02f, float life = 0.5f)
        {
            for (int i = 0; i < count; i++)
                instance.bits.Emit(new ParticleSystem.EmitParams
                {
                    position = position,
                    velocity = (direction + Random.insideUnitSphere) * (speed * Random.Range(0.4f, 1f)),
                    startColor = color,
                    startSize = size * Random.Range(0.5f, 1.3f),
                    startLifetime = life * Random.Range(0.5f, 1.2f)
                }, 1);
        }

        public static void Mark(Vector3 point, Vector3 normal, float size)
        {
            int slot = instance.nextMark++ % instance.marks.Length;
            Transform mark = instance.marks[slot];
            if (mark == null)
                mark = instance.marks[slot] = ToyKit.Quad("Mark", instance.transform, instance.markMaterial).transform;
            mark.SetPositionAndRotation(point + normal * 0.004f, Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
            mark.localScale = Vector3.one * size;
            mark.gameObject.SetActive(true);
        }

        /// <summary>Hides the marks around a place that goes away.</summary>
        public static void ClearMarks(Vector3 middle, float reach)
        {
            if (instance == null)
                return;
            foreach (Transform mark in instance.marks)
                if (mark != null && (mark.position - middle).sqrMagnitude < reach * reach)
                    mark.gameObject.SetActive(false);
        }

        /// <summary>A pool of light on a surface. The maps have baked lighting, so a real light does not show up on them.</summary>
        public static void Light(Vector3 position, Vector3 normal, Color color, float size, float life, bool lamp = false)
        {
            if (normal != Vector3.zero)
            {
                Pool pool = instance.pools[instance.nextPool++ % instance.pools.Length];
                pool.transform.SetPositionAndRotation(position + normal * 0.02f, Quaternion.LookRotation(-normal));
                pool.transform.localScale = Vector3.one * size;
                pool.color = color;
                pool.life = life;
                pool.age = 0f;
                instance.Paint(pool.renderer, color);
                pool.renderer.enabled = true;
            }

            if (!lamp || instance.lamps.Count >= 4)
                return;
            GameObject holder = new GameObject("Light");
            holder.SetActive(false);
            holder.transform.SetParent(instance.transform, false);
            holder.transform.position = position + normal * 0.3f;
            Light light = holder.AddComponent<Light>();
            light.color = color;
            light.range = size * 1.5f;
            light.intensity = 4f;
            ToyPlayer.AddGameLight(light);
            holder.SetActive(true);
            instance.lamps.Add(new Lamp { light = light, life = life, strength = 4f });
        }

        public static void Say(Vector3 position, string text, Color color, float size = 1f, float hold = 0f)
        {
            int slot = instance.nextNumber++ % instance.numbers.Length;
            Number number = instance.numbers[slot];
            if (number == null)
            {
                GameObject holder = new GameObject("Number");
                holder.transform.SetParent(instance.transform, false);
                TextMeshPro made = holder.AddComponent<TextMeshPro>();
                made.alignment = TextAlignmentOptions.Center;
                made.rectTransform.sizeDelta = new Vector2(3f, 1f);
                number = instance.numbers[slot] = new Number { text = made };
            }
            number.position = position;
            number.age = -hold;
            number.text.fontSize = 2.2f * size;
            number.text.color = color;
            number.text.enabled = true;
            ToyPlayer.StyleText(number.text, text);
        }

        #endregion

        #region Hits

        private static readonly Collider[] near = new Collider[48];

        public static IToyTarget TargetOf(Collider collider) => collider == null ? null : collider.GetComponentInParent<IToyTarget>();

        public static int Near(Vector3 position, float radius, out Collider[] found)
        {
            found = near;
            return Physics.OverlapSphereNonAlloc(position, radius, near, ToyPlayer.PropMask, QueryTriggerInteraction.Collide);
        }

        public static void Explode(Vector3 position, float radius, float damage, bool big = false, bool guest = false, string share = SharedSounds.Toys, bool tell = true)
        {
            if (!guest && tell)
                ToyNet.Exploded(position, radius, big);
            HapticSuit.Blast(position, radius);
            if (!ExplosionFx.Covers(position))
                Flames(position, radius, big, guest ? null : share);

            // Whoever set it off also works out what it hits
            for (int i = guest ? -1 : Targets.Count - 1; i >= 0; i--)
            {
                if (i >= Targets.Count)
                    continue;
                IToyTarget target = Targets[i];
                Vector3 away = target.Center - position;
                float distance = away.magnitude;
                if (distance > radius)
                    continue;
                float strength = 1f - distance / radius * 0.75f;
                target.Hit(new ToyHit { point = target.Center - away * 0.3f, push = (away.normalized + Vector3.up * 0.6f) * (strength * 9f), damage = damage * strength, blast = true });
            }

            if (!PushPlayer)
                return;
            Vector3 push = ToyPlayer.Head - position;
            if (push.magnitude < radius * 1.2f)
                ToyPlayer.Push((push.normalized + Vector3.up * 0.4f) * (Mathf.Min(radius, 8f) * 1.6f * (1f - push.magnitude / (radius * 1.3f))));
        }

        internal static void Flames(Vector3 position, float radius, bool big, string share)
        {
            float volume = big ? 1f : Mathf.Clamp01(0.5f + radius * 0.1f);
            Play(big ? "nuke" : "explosion", position, volume, share: share);
            Shake(position, big ? 2.5f : Mathf.Clamp(radius * 0.2f, 0.3f, 1.2f), radius * 5f);

            Color fire = new Color(1f, 0.62f, 0.2f, 0.95f), hot = new Color(1f, 0.93f, 0.7f, 1f), smoke = new Color(0.2f, 0.19f, 0.18f, 0.75f);
            Puff(position, Vector3.zero, hot, radius * 1.5f, 0.12f);
            for (int i = 0; i < 9; i++)
            {
                Puff(position, Random.insideUnitSphere * (radius * 2.2f), fire, radius * Random.Range(0.35f, 0.7f), Random.Range(0.2f, 0.45f));
                Puff(position, (Random.insideUnitSphere + Vector3.up * 0.5f) * (radius * 1.3f), smoke, radius * Random.Range(0.45f, 0.8f), Random.Range(0.7f, 1.7f));
            }
            Sparks(position, Vector3.up * 0.6f, new Color(1f, 0.75f, 0.3f), 26, radius * 3f, 0.035f, 0.9f);

            bool ground = Physics.Raycast(position + Vector3.up * 0.2f, Vector3.down, out RaycastHit floor, radius, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            Light(ground ? floor.point : position, ground ? floor.normal : Vector3.zero, new Color(1f, 0.6f, 0.25f, 0.9f), radius * 3f, 0.45f, true);
            if (ground)
                Mark(floor.point, floor.normal, radius * 0.9f);
        }

        #endregion
    }
}
