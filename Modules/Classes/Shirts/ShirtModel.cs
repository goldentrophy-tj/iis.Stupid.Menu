/*
 * ii's Stupid Menu  Modules/Classes/Shirts/ShirtModel.cs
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

using iiMenu.Modules.Classes.Making;
using BoingKit;
using iiMenu.Core;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Chain = BoingKit.BoingBones.Chain;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Shirts
{
    /// <summary>Marks a renderer that takes its color or its whole material from whoever wears the shirt.</summary>
    public sealed class ShirtPaint : MonoBehaviour
    {
        public const int Tint = 0, Fur = 1, TintedFur = 2, Skin = 3;

        public int kind;
        public int[] slots;
        public bool lifted;
    }

    /// <summary>Turns a part of a shirt to the camera.</summary>
    public sealed class ShirtFacing : MonoBehaviour
    {
        public bool upright = true;

        public void LateUpdate()
        {
            Camera camera = Camera.main;
            if (camera == null)
                return;

            Vector3 way = camera.transform.position - transform.position;
            if (upright)
                way.y = 0f;
            if (way.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(way, Vector3.up);
        }
    }

    /// <summary>One shirt file. The bundle is only in memory while somebody wears it.</summary>
    public sealed class Shirt
    {
        private const float KeepSeconds = 30f;

        public static bool Sounds;

        private static readonly Queue<Shirt> queue = new Queue<Shirt>();
        private static readonly List<Shirt> loaded = new List<Shirt>();
        private static bool working;
        private static GameObject shelf;

        public ShirtInfo info;
        public readonly string path;
        /// <summary>The shirt as the GorillaShirts mod knows it, when that mod is the one that draws it.</summary>
        public object native;

        public GameObject Template { get; private set; }
        public AudioClip PutOn { get; private set; }
        public AudioClip TakeOff { get; private set; }
        public readonly Transform[] parts = new Transform[8];
        public readonly Transform[] anchors = new Transform[3];

        private readonly List<Object> made = new List<Object>();
        private readonly Dictionary<Material, Material> materials = new Dictionary<Material, Material>();
        private List<Action> waiting;
        private AssetBundle bundle;
        private int users;
        private float idleAt;

        public Shirt(string path) => this.path = path;

        public bool Ready => Template != null;

        /// <summary>Keeps the shirt loaded until Drop, and calls back once it is there or has failed.</summary>
        public void Use(Action ready)
        {
            users++;
            Load(ready);
        }

        public void Drop()
        {
            users--;
            idleAt = Time.unscaledTime;
        }

        public void Load(Action ready)
        {
            if (Ready || info != null && info.broken)
            {
                ready();
                return;
            }
            if (waiting != null)
            {
                waiting.Add(ready);
                return;
            }

            waiting = new List<Action> { ready };
            queue.Enqueue(this);
            if (!working)
                Libraries.Core.Coroutines.instance.StartCoroutine(Work());
        }

        /// <summary>Takes everything nobody wears out of memory.</summary>
        public static void Sweep(bool now)
        {
            for (int i = loaded.Count - 1; i >= 0; i--)
                if (loaded[i].users <= 0 && (now || Time.unscaledTime > loaded[i].idleAt + KeepSeconds))
                    loaded[i].Unload();
            if (loaded.Count == 0 && !working && shelf != null)
                Object.Destroy(shelf);
        }

        // One at a time, so a whole folder never ends up in memory together
        private static IEnumerator Work()
        {
            working = true;
            while (queue.Count > 0)
            {
                Shirt shirt = queue.Dequeue();
                yield return shirt.Read();
                List<Action> callbacks = shirt.waiting;
                shirt.waiting = null;
                foreach (Action ready in callbacks)
                    try { ready(); }
                    catch (Exception exception) { Logs.LogError($"Custom Shirts: {exception}"); }
            }
            working = false;
        }

        private IEnumerator Read()
        {
            bool legacy = ShirtFiles.IsLegacy(path);
            ShirtFiles.LegacyData data = null;
            byte[] bytes = null;
            Task read = Task.Run(() =>
            {
                if (legacy)
                    data = ShirtFiles.ReadLegacy(path, true, out bytes);
                else
                    ShirtFiles.CheckBundle(path);
            });
            while (!read.IsCompleted)
                yield return null;
            if (read.IsFaulted)
            {
                Fail(read.Exception.InnerException);
                yield break;
            }

            ShirtScripts.Prepare();
            AssetBundleCreateRequest opening = legacy ? AssetBundle.LoadFromMemoryAsync(bytes) : AssetBundle.LoadFromFileAsync(Path.GetFullPath(path));
            yield return opening;
            bundle = opening.assetBundle;
            if (bundle == null)
            {
                Fail(new InvalidDataException("Unity could not open it, or the same shirt is open already"));
                yield break;
            }

            loaded.Add(this);
            idleAt = Time.unscaledTime;
            AssetBundleRequest asset = bundle.LoadAssetAsync<GameObject>(legacy ? "ExportShirt" : "GorillaShirtAsset");
            yield return asset;
            try
            {
                if (!(asset.asset is GameObject prefab))
                    throw new InvalidDataException("There is no shirt inside");
                Build(prefab, data);
            }
            catch (Exception exception)
            {
                Unload();
                Fail(exception);
            }
        }

        private void Fail(Exception exception)
        {
            Logs.LogWarning($"Custom Shirts: {Path.GetFileName(path)} does not work: {exception.Message}");
            info ??= new ShirtInfo { id = "", name = Path.GetFileNameWithoutExtension(path), pack = "" };
            info.broken = true;
        }

        private void Unload()
        {
            loaded.Remove(this);
            Array.Clear(parts, 0, parts.Length);
            Array.Clear(anchors, 0, anchors.Length);
            Object.Destroy(Template);
            Template = null;
            PutOn = TakeOff = null;
            foreach (Object thing in made)
                Object.Destroy(thing);
            made.Clear();
            materials.Clear();
            if (bundle != null)
                bundle.Unload(true);
            bundle = null;
        }

        #region Making sense of the prefab

        private static readonly string[] legacyParts = { "BodyObject", "HeadObject", "LUpperArm", "LLowerArm", "LHand", "RUpperArm", "RLowerArm", "RHand" };

        private static readonly HashSet<Type> allowed = new HashSet<Type>
        {
            typeof(Transform), typeof(RectTransform), typeof(MeshFilter), typeof(MeshRenderer), typeof(SkinnedMeshRenderer), typeof(Light), typeof(UniversalAdditionalLightData),
            typeof(ReflectionProbe), typeof(AudioSource), typeof(Animator), typeof(Animation), typeof(TextMesh), typeof(ParticleSystem), typeof(ParticleSystemRenderer),
            typeof(SpriteRenderer), typeof(BillboardRenderer), typeof(Canvas), typeof(CanvasRenderer), typeof(CanvasScaler), typeof(TrailRenderer), typeof(Camera),
            typeof(UniversalAdditionalCameraData), typeof(Text), typeof(TextMeshPro), typeof(TextMeshProUGUI), typeof(LODGroup)
        };

        private void Build(GameObject prefab, ShirtFiles.LegacyData data)
        {
            if (shelf == null)
            {
                shelf = new GameObject("iiMenu_Shirts");
                shelf.SetActive(false);
                Object.DontDestroyOnLoad(shelf);
            }
            // Nothing wakes up in here, so scripts can be swapped before they run
            Template = Object.Instantiate(prefab, shelf.transform);
            Transform root = Template.transform;

            ShirtInfo found = new ShirtInfo();
            if (data != null)
            {
                found.name = data.infoDescriptor.shirtName;
                found.pack = data.packName;
                found.author = (data.infoDescriptor.shirtAuthor ?? "").Trim('"');
                found.about = data.infoDescriptor.shirtDescription;
                if (data.infoConfig.customColors)
                    found.features |= ShirtFeature.CustomColours;
                if (data.infoConfig.invisibility)
                    found.body = -1;
                PutOn = ClipOf(root, "OverrideWearClip");
                TakeOff = ClipOf(root, "OverrideRemoveClip");
            }
            else
            {
                Component tag = ShirtScripts.Find(Template, ShirtScripts.Descriptor);
                if (tag == null)
                    throw new InvalidDataException("It has no description");
                found.name = ShirtScripts.Get(tag, "ShirtName", "");
                found.pack = ShirtScripts.Get(tag, "PackName", "");
                found.author = ShirtScripts.Get(tag, "Author", "");
                found.about = ShirtScripts.Get(tag, "Description", "");
                found.body = Mathf.Clamp(ShirtScripts.GetNumber(tag, "BodyType", 0), -1, 2);
                found.fallback = ShirtScripts.GetNumber(tag, "Fallback", 0);
                PutOn = ShirtScripts.Get<AudioClip>(tag, "WearSound", null);
                TakeOff = ShirtScripts.Get<AudioClip>(tag, "RemoveSound", null);
            }
            if (string.IsNullOrEmpty(found.name))
                throw new InvalidDataException("The shirt has no name");
            found.id = $"{found.pack}/{found.name}";
            if (found.body == -1)
                found.features |= ShirtFeature.Invisibility;

            for (int i = 0; i < parts.Length; i++)
            {
                Transform part = root.Find(data == null ? ((ShirtPart)i).ToString() : legacyParts[i]);
                if (part == null || data != null && part.childCount == 0 && part.GetComponents<Component>().Length <= 1)
                    continue;
                parts[i] = part;
                found.parts |= 1 << i;
                found.features |= BuildPart(part, data?.infoConfig);
            }
            if (found.parts == 0)
                throw new InvalidDataException("The shirt is empty");
            for (int i = 0; data == null && i < anchors.Length; i++)
                anchors[i] = root.Find(((ShirtAnchor)i).ToString());

            if (info != null)
                (found.size, found.time) = (info.size, info.time);
            info = found;
        }

        private static AudioClip ClipOf(Transform root, string name)
        {
            Transform child = root.Find(name);
            return child != null && child.TryGetComponent(out AudioSource source) ? source.clip : null;
        }

        private ShirtFeature BuildPart(Transform part, ShirtFiles.LegacyConfig config)
        {
            ShirtFeature features = 0;
            Transform[] all = part.GetComponentsInChildren<Transform>(true);
            List<(Transform root, Component tag)> wobbles = new List<(Transform, Component)>();
            List<Transform> still = new List<Transform>();

            foreach (Transform child in all)
            {
                ShirtPaint paint = null;
                foreach (Component component in child.GetComponents<Component>())
                {
                    if (component == null)
                        continue;
                    switch (component.GetType().Name)
                    {
                        case ShirtScripts.Color when ShirtScripts.Is(component):
                            features |= ShirtFeature.CustomColours;
                            paint = Paint(child, ShirtPaint.Tint, ShirtScripts.Get<int[]>(component, "MaterialIndexes", null), ShirtScripts.Get(component, "ApplyValueChanges", true));
                            break;
                        case ShirtScripts.Material when ShirtScripts.Is(component):
                            paint = Paint(child, ShirtPaint.Fur + Mathf.Clamp(ShirtScripts.GetNumber(component, "Appearance", 0), 0, 2), null, false);
                            break;
                        case ShirtScripts.Billboard when ShirtScripts.Is(component):
                            features |= ShirtFeature.Billboard;
                            child.gameObject.AddComponent<ShirtFacing>().upright = ShirtScripts.GetNumber(component, "Axis", 1) == 1;
                            break;
                        case ShirtScripts.Wobble when ShirtScripts.Is(component):
                            features |= ShirtFeature.Wobble;
                            wobbles.Add((child, component));
                            break;
                    }
                }

                if (!child.TryGetComponent(out Renderer renderer))
                    continue;
                renderer.sharedMaterials = renderer.sharedMaterials.Select(material => Converted(material, config != null)).ToArray();
                if (config == null)
                    continue;

                // Old shirts mark things with the names of empty children
                foreach (Transform mark in child)
                    if (mark.name.StartsWith("G_Fur"))
                        paint = Paint(child, ShirtPaint.Fur + Mathf.Clamp(mark.name[mark.name.Length - 1] - '0', 0, 2), null, false);
                if (config.customColors && paint == null)
                    Paint(child, ShirtPaint.Tint, null, true);
            }

            if (config != null)
                foreach (Transform child in all)
                    foreach (Transform mark in child)
                    {
                        if (mark.name == "Wobble0")
                            wobbles.Add((child, null));
                        else if (mark.name == "Wobble1")
                            still.Add(child);
                        else if (mark.name.StartsWith("G_BB") && child.GetComponent<ShirtFacing>() == null)
                            child.gameObject.AddComponent<ShirtFacing>();
                    }
            if (wobbles.Count > 0)
                features |= ShirtFeature.Wobble;
            if (part.GetComponentInChildren<ShirtFacing>(true) != null)
                features |= ShirtFeature.Billboard;
            if (wobbles.Count > 0)
                BuildWobble(part, wobbles, still, config);

            foreach (AudioSource source in part.GetComponentsInChildren<AudioSource>(true))
            {
                features |= ShirtFeature.Audio;
                if (source.spatialBlend >= 1f)
                    continue;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 2f;
                source.maxDistance = 30f;
                source.volume /= 2f;
            }
            if (part.GetComponentInChildren<ParticleSystem>(true) != null)
                features |= ShirtFeature.Particles;
            if (part.GetComponentInChildren<Light>(true) != null)
                features |= ShirtFeature.Light;

            Clean(part, config != null);
            return features;
        }

        private static ShirtPaint Paint(Transform child, int kind, int[] slots, bool lifted)
        {
            if (!child.TryGetComponent(out Renderer _))
                return null;
            if (!child.TryGetComponent(out ShirtPaint paint))
                paint = child.gameObject.AddComponent<ShirtPaint>();
            (paint.kind, paint.slots, paint.lifted) = (kind, slots == null || slots.Length == 0 ? new[] { 0 } : slots, lifted);
            return paint;
        }

        // Only what shirts are allowed to have stays. A camera or canvas may not draw over the whole screen
        private static void Clean(Transform part, bool legacy)
        {
            for (int pass = 0; pass < 3; pass++)
                foreach (Component component in part.GetComponentsInChildren<Component>(true))
                {
                    if (component == null)
                        continue;
                    Type type = component.GetType();
                    bool keep = allowed.Contains(type) || type == typeof(ShirtPaint) || type == typeof(ShirtFacing) || type == typeof(BoingBones);
                    if (component is Camera camera && camera.targetTexture == null || component is UniversalAdditionalCameraData && component.GetComponent<Camera>() is Camera beside && beside.targetTexture == null)
                        keep = false;
                    else if (component is Canvas canvas)
                        keep = canvas.renderMode == RenderMode.WorldSpace;
                    // Old shirts used an empty level to hide themselves up close
                    else if (legacy && component is LODGroup group)
                        keep = group.GetLODs().All(level => level.renderers.Length > 0);
                    if (!keep)
                        Object.DestroyImmediate(component);
                }
        }

        private void BuildWobble(Transform part, List<(Transform root, Component tag)> wobbles, List<Transform> still, ShirtFiles.LegacyConfig config)
        {
            foreach (var group in wobbles.GroupBy(wobble => wobble.tag == null
                ? (config.wobbleLockHorizontal, config.wobbleLockVertical, config.wobbleLockHorizontal)
                : (ShirtScripts.Get(wobble.tag, "LockTranslationX", false), ShirtScripts.Get(wobble.tag, "LockTranslationY", false), ShirtScripts.Get(wobble.tag, "LockTranslationZ", false))))
            {
                BoingBones bones = part.gameObject.AddComponent<BoingBones>();
                (bones.LockTranslationX, bones.LockTranslationY, bones.LockTranslationZ) = group.Key;
                bones.BoneChains = group.Select(wobble =>
                {
                    Chain chain = wobble.tag == null ? LegacyChain(still, config) : ReadChain(wobble.tag);
                    chain.Root = wobble.root;
                    SharedBoingParams shared = ScriptableObject.CreateInstance<SharedBoingParams>();
                    shared.Params = bones.Params;
                    made.Add(shared);
                    chain.ParamsOverride = shared;
                    return chain;
                }).ToArray();
            }
        }

        private static Chain LegacyChain(List<Transform> still, ShirtFiles.LegacyConfig config)
        {
            Chain chain = new Chain
            {
                Exclusion = still.ToArray(),
                SquashAndStretchCurveType = Chain.CurveType.ConstantZero,
                LengthStiffnessCurveType = Chain.CurveType.ConstantOne,
                LooseRoot = !config.wobbleLockRoot
            };
            if (config.wobbleLoose)
                return chain;
            chain.PoseStiffnessCurveType = chain.BendAngleCapCurveType = Chain.CurveType.Custom;
            chain.PoseStiffnessCustomCurve = AnimationCurve.Linear(0f, 0.9f, 1f, 0.7f);
            chain.BendAngleCapCustomCurve = AnimationCurve.Linear(0f, 0.1f, 1f, 0.06f);
            return chain;
        }

        private static Chain ReadChain(Component tag)
        {
            Chain chain = new Chain { Exclusion = ShirtScripts.Get(tag, "Exclusion", Array.Empty<Transform>()), LooseRoot = ShirtScripts.Get(tag, "LooseRoot", false) };
            Chain.CurveType Type(string name, Chain.CurveType fallback) => (Chain.CurveType)Mathf.Clamp(ShirtScripts.GetNumber(tag, name + "CurveType", (int)fallback), 0, 7);
            AnimationCurve Curve(string name, AnimationCurve fallback) => ShirtScripts.Get(tag, name + "CustomCurve", fallback);
            (chain.AnimationBlendCurveType, chain.AnimationBlendCustomCurve) = (Type("AnimationBlend", chain.AnimationBlendCurveType), Curve("AnimationBlend", chain.AnimationBlendCustomCurve));
            (chain.LengthStiffnessCurveType, chain.LengthStiffnessCustomCurve) = (Type("LengthStiffness", chain.LengthStiffnessCurveType), Curve("LengthStiffness", chain.LengthStiffnessCustomCurve));
            (chain.PoseStiffnessCurveType, chain.PoseStiffnessCustomCurve) = (Type("PoseStiffness", chain.PoseStiffnessCurveType), Curve("PoseStiffness", chain.PoseStiffnessCustomCurve));
            (chain.BendAngleCapCurveType, chain.BendAngleCapCustomCurve) = (Type("BendAngleCap", chain.BendAngleCapCurveType), Curve("BendAngleCap", chain.BendAngleCapCustomCurve));
            (chain.SquashAndStretchCurveType, chain.SquashAndStretchCustomCurve) = (Type("SquashAndStretch", chain.SquashAndStretchCurveType), Curve("SquashAndStretch", chain.SquashAndStretchCustomCurve));
            return chain;
        }

        private static readonly HashSet<string> plainShaders = new HashSet<string>
        {
            "Universal Render Pipeline/Unlit", "Universal Render Pipeline/Lit", "Unlit/Texture", "Unlit/Color", "Custom/UnlitAO", "GorillaShirts/ColourTex",
            "GorillaShirts/UnlitRGB", "Shader Graphs/LitColorTex_Overlay", "Shader Graphs/UnlitColorTex"
        };

        // Shirts bring the shader the game had when they were made. Those get the one it has now, and old shirts trade their plain shaders for it too
        private Material Converted(Material source, bool legacy)
        {
            Shader game = DummyRig.GameShader;
            if (source == null || game == null)
                return source;
            if (materials.TryGetValue(source, out Material done))
                return done;

            if (source.shader.name == game.name)
            {
                source.shader = game;
                return materials[source] = source;
            }
            if (!legacy || !plainShaders.Contains(source.shader.name))
                return materials[source] = source;

            Material material = new Material(source) { shader = game };
            made.Add(material);
            int texture = PropertyOf(source.shader, UnityEngine.Rendering.ShaderPropertyType.Texture), color = PropertyOf(source.shader, UnityEngine.Rendering.ShaderPropertyType.Color);
            if (texture != 0)
            {
                material.mainTexture = source.GetTexture(texture);
                material.mainTextureScale = source.GetTextureScale(texture);
                material.mainTextureOffset = source.GetTextureOffset(texture);
            }
            if (color != 0)
                material.color = source.GetColor(color);
            material.shaderKeywords = ShirtWearer.SkinKeywords();
            return materials[source] = material;
        }

        public static int PropertyOf(Shader shader, UnityEngine.Rendering.ShaderPropertyType type)
        {
            for (int i = 0; i < shader.GetPropertyCount(); i++)
                if (shader.GetPropertyType(i) == type)
                    return shader.GetPropertyNameId(i);
            return 0;
        }

        #endregion
    }
}
