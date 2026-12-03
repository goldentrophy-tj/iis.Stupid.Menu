/*
 * ii's Stupid Menu  Modules/Classes/OGTexturesDriver.cs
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
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes
{
    // Makes the map and every player look like old (2021) Gorilla Tag, only on the local screen. Map textures are swapped for small
    // crisp graded copies, rig bodies get a plain matte material with a flat fur texture (face and chest are kept), and the rest of
    // the rig gets soft low res textures and a matte surface. Turning it off sweeps every material and property block in the game
    // and puts the original texture back wherever an OG texture is found.
    [DefaultExecutionOrder(31000)]
    public class OGTexturesDriver : MonoBehaviour
    {
        private const int Downscale = 2;
        private const int MinSize = 4;
        private const bool OgGrade = true;
        private const float OgSaturation = 1.22f;
        private const float OgContrast = 1.12f;
        private const float OgBrightness = 1.02f;
        private const bool OgAmbient = true;
        private const float FurGrain = 0.85f;
        private const float FurGrainContrast = 1.35f;
        private const bool FlatFur = true;
        private const bool NeutralFur = true;
        private const bool TouchRigParts = true;
        private const int RigPartDownscale = 2;
        private const bool SimpleRigSurface = true;
        private const float FurHueTolerance = 0.08f;
        private const float FurDarkLimit = 0.45f;
        private const float FurBrightLimit = 1.7f;
        private const int LavaDownscale = 3;
        private const int FlatMaxSize = 256;
        private const int RenderersPerFrame = 120;
        private const float MapScanInterval = 5f;
        private const float RigScanInterval = 0.5f;
        private const float CleanupSeconds = 4f;
        private const bool UseOwnShader = true;
        private const string OgPrefix = "OG_Rig ";

        // Texture properties that are data, not colour, and are left alone
        private static readonly string[] DataWords = { "bump", "normal", "mask", "metal", "gloss", "smooth", "rough", "occlusion", "height", "parallax",
            "emission", "emissive", "noise", "lightmap", "shadow", "depth", "cube", "reflection", "ramp", "lut", "flow", "dissolve", "matcap", "spec",
            "dither", "blue", "vertex", "wind", "distort", "grab", "camera", "screen", "_mip", "sdf", "font", "data" };

        // Matched against whole words of the property or keyword name (split on _ and capital letters)
        private static readonly string[] ZeroFloatNames = { "smoothness", "glossiness", "metallic", "specularhighlights", "environmentreflections",
            "glossyreflections", "reflectivity", "shininess", "specularintensity", "specularstrength", "rimintensity", "rimstrength", "rimamount",
            "fresnelintensity", "fresnelstrength", "sheenintensity", "clearcoat", "clearcoatmask", "reflectionstrength", "reflectionintensity" };
        private static readonly string[] ShineTokens = { "rim", "fresnel", "sheen", "clearcoat", "reflection", "reflections", "reflectivity", "specular", "spec", "gloss", "glossiness", "shine", "shininess" };
        private static readonly string[] AmountTokens = { "intensity", "strength", "amount", "opacity", "multiplier", "mult", "weight" };
        private static readonly string[] SkipTokens = { "base", "main", "emission", "emissive", "emiss", "albedo", "power", "exponent", "falloff", "width",
            "threshold", "channel", "source", "mode", "workflow", "map", "tex", "texture" };
        private static readonly string[] OffKeywordTokens = { "normalmap", "detail", "parallaxmap", "specglossmap", "metallicspecglossmap", "metallicglossmap",
            "rim", "rimlight", "fresnel", "reflection", "reflections", "clearcoat", "sheen", "matcap" };
        private static readonly string[] OnKeywords = { "_SPECULARHIGHLIGHTS_OFF", "_ENVIRONMENTREFLECTIONS_OFF", "_GLOSSYREFLECTIONS_OFF" };

        private sealed class MatRec
        {
            public Material Mat;
            public readonly List<string> Props = new List<string>();
            public readonly List<Texture> Old = new List<Texture>();
        }

        private sealed class BlockRec
        {
            public Renderer Rend;
            public int Index;
            public readonly List<string> Props = new List<string>();
            public readonly List<Texture> Old = new List<Texture>();
        }

        private sealed class SurfRec
        {
            public Material Mat;
            public readonly List<string> FloatProps = new List<string>();
            public readonly List<float> FloatOld = new List<float>();
            public readonly List<string> ColorProps = new List<string>();
            public readonly List<Color> ColorOld = new List<Color>();
            public readonly List<string> KeywordsOff = new List<string>();
            public readonly List<string> KeywordsOn = new List<string>();
        }

        // Kept between turning it off and on, so rig textures are never destroyed and nothing the game copied can turn black
        private static readonly Dictionary<Texture, Texture> origOf = new Dictionary<Texture, Texture>();
        private static readonly Dictionary<Texture, Texture2D> keptFlat = new Dictionary<Texture, Texture2D>();
        private static readonly Dictionary<Texture, Texture2D> keptSoft = new Dictionary<Texture, Texture2D>();
        private static readonly HashSet<Texture> flatSet = new HashSet<Texture>();
        private static bool quitting;

        private sealed class OgInfo
        {
            public Material Mat;
            public bool Tinted;
            public Texture Tex;
            public Texture Src;
            public string[] TexProps;
        }

        private sealed class BodyRec
        {
            public VRRig Rig;
            public SkinnedMeshRenderer Rend;
            public Material[] Orig;
            public OgInfo[] Cur;
            public readonly Dictionary<Material, OgInfo> OgFor = new Dictionary<Material, OgInfo>();
        }

        private readonly Dictionary<SkinnedMeshRenderer, BodyRec> bodies = new Dictionary<SkinnedMeshRenderer, BodyRec>();
        private readonly List<Material> matBuf = new List<Material>();
        private readonly List<Material> ogMats = new List<Material>();
        private readonly List<SkinnedMeshRenderer> deadBodies = new List<SkinnedMeshRenderer>();
        private int lastEnforceFrame = -1;
        private static Shader ogShader;
        private static bool ogShaderSearched;

        private readonly Dictionary<Material, MatRec> done = new Dictionary<Material, MatRec>();
        private readonly Dictionary<Material, bool> flatDone = new Dictionary<Material, bool>();
        private readonly Dictionary<Material, SurfRec> surfDone = new Dictionary<Material, SurfRec>();
        private readonly Dictionary<string, SurfRec> surfTemplates = new Dictionary<string, SurfRec>();
        private readonly Dictionary<long, BlockRec> blocks = new Dictionary<long, BlockRec>();
        private readonly HashSet<long> blockDone = new HashSet<long>();
        private readonly Dictionary<Texture, RenderTexture> copies = new Dictionary<Texture, RenderTexture>();
        private readonly HashSet<Texture> failed = new HashSet<Texture>();
        private int curDiv = Downscale;
        private readonly HashSet<int> seen = new HashSet<int>();
        private readonly Queue<Renderer> queue = new Queue<Renderer>();
        private readonly List<Renderer> rigParts = new List<Renderer>();
        private MaterialPropertyBlock mpb;
        private float nextMapScan, nextRigScan;
        private bool disposed;
        private int errorCount, texErrors;

        private bool ambientApplied;
        private float oldAmbient;

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
            Application.quitting -= OnQuit;
            Application.quitting += OnQuit;

            foreach (OGTexturesRestorer old in FindObjectsByType<OGTexturesRestorer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (old != null)
                    Destroy(old.gameObject);
            }

            if (OgAmbient)
            {
                ambientApplied = true;
                oldAmbient = RenderSettings.ambientIntensity;
                RenderSettings.ambientIntensity = Mathf.Clamp(oldAmbient * 1.2f, 0f, 8f);
            }

            SceneManager.sceneLoaded += OnSceneLoaded;

            // Body materials are checked again right before every camera draws, since the game may change them during the frame.
            // Camera.* fires in the normal render pipeline and RenderPipelineManager.* in a scriptable one, only the one in use fires.
            Camera.onPreCull += OnCamPre;
            RenderPipelineManager.beginCameraRendering += OnSrpBegin;
        }

        private static void OnQuit() => quitting = true;

        private void OnCamPre(Camera camera) => EnforceOnce();
        private void OnSrpBegin(ScriptableRenderContext context, Camera camera) => EnforceOnce();

        private void EnforceOnce()
        {
            if (disposed || Time.frameCount == lastEnforceFrame) return;
            lastEnforceFrame = Time.frameCount;

            try { EnforceBodies(); }
            catch (Exception exc)
            {
                errorCount++;
                if (errorCount <= 3)
                    Logs.LogError($"OG Textures body error: {exc}");
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!disposed)
                nextMapScan = Time.time + 0.5f;
        }

        private static bool IsOwn(Texture texture) =>
            texture != null && origOf.ContainsKey(texture);

        private void LateUpdate()
        {
            if (disposed) return;

            try
            {
                float now = Time.time;

                if (now >= nextRigScan)
                {
                    nextRigScan = now + RigScanInterval;
                    ScanRigs();
                }

                EnforceBodies();

                if (now >= nextMapScan)
                {
                    nextMapScan = now + MapScanInterval;
                    ScanMap();
                }

                int handled = 0;
                while (queue.Count > 0 && handled < RenderersPerFrame)
                {
                    handled++;

                    Renderer renderer = queue.Dequeue();
                    if (renderer == null || Skip(renderer) || renderer.GetComponentInParent<VRRig>() != null) continue;

                    ApplyRenderer(renderer, false, false);
                }

                errorCount = 0;
            }
            catch (Exception exc)
            {
                errorCount++;
                if (errorCount <= 3)
                    Logs.LogError($"OG Textures error: {exc}");
            }
        }

        private void ScanMap()
        {
            foreach (Renderer renderer in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (renderer == null || !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;

                if (seen.Add(renderer.GetInstanceID()))
                    queue.Enqueue(renderer);
            }
        }

        // The body gets the OG fur, the face, hands and cosmetics get soft textures, and every rig material is made matte.
        // Rig property blocks are checked again every scan, because the game keeps setting them.
        private void ScanRigs()
        {
            foreach (VRRig rig in FindObjectsByType<VRRig>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (rig == null) continue;

                try
                {
                    SkinnedMeshRenderer body = rig.mainSkin;
                    if (body != null)
                    {
                        if (!bodies.TryGetValue(body, out BodyRec record))
                        {
                            record = new BodyRec { Rend = body };
                            bodies[body] = record;
                        }

                        record.Rig = rig;
                        UpdateBody(record);
                    }

                    if (!TouchRigParts) continue;

                    rigParts.Clear();
                    rig.GetComponentsInChildren(false, rigParts);

                    curDiv = RigPartDownscale;
                    foreach (Renderer renderer in rigParts)
                    {
                        if (renderer == null || renderer == body || !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer) || Skip(renderer)) continue;

                        ApplyRenderer(renderer, false, true);
                        SimplifyRenderer(renderer);
                    }
                    curDiv = Downscale;
                }
                catch (Exception exc)
                {
                    curDiv = Downscale;
                    texErrors++;

                    if (texErrors <= 3)
                        Logs.LogWarning($"OG Textures: rig skipped ({exc.Message})");
                }
            }
        }

        // Leaves out the menu, other mods' effects and UI
        private static bool Skip(Renderer renderer)
        {
            if (renderer.gameObject.layer == 5) return true;

            Transform current = renderer.transform;
            int depth = 0;

            while (current != null && depth < 40)
            {
                string name = current.name.ToLowerInvariant();
                if (name.EndsWith("_driver") || name.Contains("notif") || name.Contains("stupidtemplate") || name == "menu" || name.StartsWith("menu ") || name.EndsWith(" menu"))
                    return true;

                current = current.parent;
                depth++;
            }

            return false;
        }

        private static bool SkipShader(string shaderName)
        {
            string name = shaderName.ToLowerInvariant();
            return name.Contains("skybox") || name.Contains("particle") || name.Contains("sprite") || name.StartsWith("ui/") || name.Contains("gui") ||
                   name.Contains("textmeshpro") || name.Contains("text shader") || name.StartsWith("hidden/");
        }

        private static bool HasWord(string name, string[] words)
        {
            string lower = name.ToLowerInvariant();
            foreach (string word in words)
            {
                if (lower.Contains(word))
                    return true;
            }

            return false;
        }

        // The whole words of a property or keyword name: "_RimIntensity" becomes rim, intensity
        private static List<string> Tokens(string name)
        {
            List<string> list = new List<string>();
            System.Text.StringBuilder builder = new System.Text.StringBuilder();

            for (int index = 0; index < name.Length; index++)
            {
                char character = name[index];
                bool split = character == '_' || character == ' ' || char.IsDigit(character);
                bool upperStart = char.IsUpper(character) && index > 0 && char.IsLower(name[index - 1]);

                if (split || upperStart)
                {
                    if (builder.Length > 0)
                    {
                        list.Add(builder.ToString().ToLowerInvariant());
                        builder.Length = 0;
                    }

                    if (split) continue;
                }

                builder.Append(character);
            }

            if (builder.Length > 0)
                list.Add(builder.ToString().ToLowerInvariant());

            return list;
        }

        private static bool AnyToken(List<string> tokens, string[] words)
        {
            foreach (string token in tokens)
            {
                if (Array.IndexOf(words, token) >= 0)
                    return true;
            }

            return false;
        }

        // Shader and material name without " (Instance)": the same for a material and every copy the game makes of it
        private static string TemplateKey(Material material)
        {
            string name = material.name;
            while (name.EndsWith(" (Instance)"))
                name = name.Substring(0, name.Length - 11);

            return (material.shader != null ? material.shader.name : "") + "|" + name;
        }

        private static bool IsOgName(Material material) =>
            material != null && material.name.StartsWith(OgPrefix);

        private void ApplyRenderer(Renderer renderer, bool flat, bool rig)
        {
            Material[] materials = renderer.sharedMaterials;
            for (int slot = 0; slot < materials.Length; slot++)
            {
                Material material = materials[slot];
                if (material == null || material.shader == null || SkipShader(material.shader.name) || IsOgName(material)) continue;

                ApplyMaterial(material, flat, rig);

                if (renderer.HasPropertyBlock())
                    ApplyBlock(renderer, slot, material, flat, rig);
            }
        }

        private void ApplyMaterial(Material material, bool flat, bool rig)
        {
            if (!done.TryGetValue(material, out MatRec record))
            {
                record = new MatRec { Mat = material };
                done[material] = record;
            }
            else if (!flat || flatDone.ContainsKey(material)) return;

            if (flat)
                flatDone[material] = true;

            foreach (string property in material.GetTexturePropertyNames())
            {
                Texture old = material.GetTexture(property);
                if (old == null) continue;

                if (IsOwn(old))
                {
                    // An OG texture already here is a copy the game made of a material we changed. The game's original is written down
                    // so it can be put back when the mod is turned off.
                    int at = record.Props.IndexOf(property);
                    if (at < 0)
                    {
                        if (!origOf.TryGetValue(old, out Texture original) || original == null) continue;

                        record.Props.Add(property);
                        record.Old.Add(original);
                        at = record.Props.Count - 1;
                    }

                    if (!flat || flatSet.Contains(old)) continue;

                    old = record.Old[at];
                }

                Texture replacement = Replacement(property, old, flat, rig);
                if (replacement == old) continue;

                if (!record.Props.Contains(property))
                {
                    record.Props.Add(property);
                    record.Old.Add(old);
                }

                material.SetTexture(property, replacement);
            }
        }

        // Some objects set their texture per object (a property block), which wins over the material, so those are swapped too
        private void ApplyBlock(Renderer renderer, int index, Material material, bool flat, bool rig)
        {
            long key = ((long)renderer.GetInstanceID() << 8) ^ index ^ (flat ? 1L << 62 : 0L);
            if (!rig)
            {
                if (blockDone.Contains(key)) return;
                blockDone.Add(key);
            }

            // A block for just this material slot, else the block for the whole renderer
            mpb.Clear();
            renderer.GetPropertyBlock(mpb, index);

            int slot = index;
            if (mpb.isEmpty)
            {
                renderer.GetPropertyBlock(mpb);
                slot = -1;
            }

            if (mpb.isEmpty) return;

            long recordKey = ((long)renderer.GetInstanceID() << 8) ^ (slot + 1);
            blocks.TryGetValue(recordKey, out BlockRec record);
            bool changed = false;

            foreach (string property in material.GetTexturePropertyNames())
            {
                if (!mpb.HasTexture(property)) continue;

                Texture old = mpb.GetTexture(property);
                if (old == null || IsOwn(old)) continue;

                Texture replacement = Replacement(property, old, flat, rig);
                if (replacement == old) continue;

                if (record == null)
                {
                    record = new BlockRec { Rend = renderer, Index = slot };
                    blocks[recordKey] = record;
                }

                int at = record.Props.IndexOf(property);
                if (at < 0)
                {
                    record.Props.Add(property);
                    record.Old.Add(old);
                }
                else
                    record.Old[at] = old;

                mpb.SetTexture(property, replacement);
                changed = true;
            }

            if (!changed) return;

            if (slot >= 0) renderer.SetPropertyBlock(mpb, slot);
            else renderer.SetPropertyBlock(mpb);
        }

        // Data textures stay, colour textures get a soft small copy (or the OG flat fur)
        private Texture Replacement(string property, Texture old, bool flat, bool rig)
        {
            if (HasWord(property, DataWords) || IsOwn(old)) return old;

            Texture2D texture2D = old as Texture2D;
            if (flat && texture2D != null)
            {
                Texture2D flatCopy = FlatCopy(texture2D, 0);
                if (flatCopy != null) return flatCopy;
            }

            if (rig)
            {
                // Rigs get kept (never destroyed) textures, so a copy the game makes of them stays safe after turning off
                if (texture2D == null) return old;

                Texture2D soft = SoftCopy2D(texture2D, 0, curDiv);
                return soft != null ? soft : old;
            }

            Texture copy = SmallCopy(old);
            return copy != null ? copy : old;
        }

        // Keeps the mod's OG material on every slot of a rig body it can make one for. When the game swaps a material (tagged, infected,
        // colour change, a new player in a reused rig) the new game material is written down and its OG version shown instead.
        private void UpdateBody(BodyRec body)
        {
            body.Rend.GetSharedMaterials(matBuf);
            int count = matBuf.Count;

            if (body.Orig == null || body.Orig.Length != count)
            {
                body.Orig = new Material[count];
                body.Cur = new OgInfo[count];
            }

            bool changed = false;
            for (int slot = 0; slot < count; slot++)
            {
                Material current = matBuf[slot];
                OgInfo info = body.Cur[slot];
                if (current == null) continue;
                if (info != null && current == info.Mat) continue;
                if (info == null && current == body.Orig[slot] && body.OgFor.TryGetValue(current, out OgInfo known) && known == null) continue;

                if (IsOgName(current))
                {
                    // A copy of the mod's material (the game asked for renderer.material): show the mod's own again
                    if (info != null)
                    {
                        matBuf[slot] = info.Mat;
                        changed = true;
                    }

                    continue;
                }

                body.Orig[slot] = current;
                if (!body.OgFor.TryGetValue(current, out OgInfo og))
                {
                    og = BuildOg(body, current, slot);
                    body.OgFor[current] = og;
                }

                body.Cur[slot] = og;
                if (og != null)
                {
                    matBuf[slot] = og.Mat;
                    changed = true;
                }
                else
                {
                    // Left to the game: at least soft textures and matte
                    curDiv = RigPartDownscale;
                    ApplyMaterial(current, false, true);
                    curDiv = Downscale;

                    if (SimpleRigSurface)
                        SimplifySurface(current);
                }
            }

            if (changed)
                body.Rend.sharedMaterials = matBuf.ToArray();

            Color playerColor = body.Rig.playerColor;
            foreach (OgInfo info in body.Cur)
            {
                if (info != null && info.Tinted)
                    SetOgColor(info.Mat, playerColor);
            }

            EnforceBlocks(body);
        }

        private void EnforceBodies()
        {
            if (bodies.Count == 0) return;

            deadBodies.Clear();
            foreach (KeyValuePair<SkinnedMeshRenderer, BodyRec> pair in bodies)
            {
                if (pair.Value.Rend == null || pair.Value.Rig == null)
                {
                    deadBodies.Add(pair.Key);
                    continue;
                }

                UpdateBody(pair.Value);
            }

            foreach (SkinnedMeshRenderer key in deadBodies)
            {
                foreach (OgInfo info in bodies[key].OgFor.Values)
                {
                    if (info == null || info.Mat == null) continue;

                    ogMats.Remove(info.Mat);
                    Destroy(info.Mat);
                }

                bodies.Remove(key);
            }
        }

        // The game can set the body texture per player in a property block, which wins over any material.
        // Those are pointed at the OG texture, and the off sweep puts the game's texture back through origOf.
        private void EnforceBlocks(BodyRec body)
        {
            if (!body.Rend.HasPropertyBlock()) return;

            int count = body.Cur.Length;
            for (int slot = -1; slot < count; slot++)
            {
                mpb.Clear();
                if (slot >= 0) body.Rend.GetPropertyBlock(mpb, slot);
                else body.Rend.GetPropertyBlock(mpb);

                if (mpb.isEmpty) continue;

                bool changed = false;
                for (int index = 0; index < count; index++)
                {
                    if (slot >= 0 && index != slot) continue;

                    OgInfo info = body.Cur[index];
                    if (info == null) continue;

                    foreach (string property in info.TexProps)
                    {
                        if (!mpb.HasTexture(property)) continue;

                        Texture texture = mpb.GetTexture(property);
                        if (texture == info.Tex) continue;

                        // A whole renderer block on a body with several slots is only touched if it holds this slot's own texture
                        if (slot < 0 && count > 1 && texture != info.Src) continue;

                        mpb.SetTexture(property, info.Tex);
                        changed = true;
                    }
                }

                if (!changed) continue;

                if (slot >= 0) body.Rend.SetPropertyBlock(mpb, slot);
                else body.Rend.SetPropertyBlock(mpb);
            }
        }

        // The mod's OG version of a game body material: a plain matte material with the OG texture and the player's colour
        private OgInfo BuildOg(BodyRec body, Material original, int slot)
        {
            if (original.shader == null || SkipShader(original.shader.name) || original.renderQueue >= 2450) return null;

            Texture source = FindColorTexture(original, body.Rend, slot, out string property, out int slice);
            if (source == null) return null;

            bool special = IsLavaName(original.name) || (slot == 0 && body.Rig.setMatIndex > 0);
            Color originalColor = ReadOrigColor(original, body.Rend, slot);
            Color playerColor = body.Rig.playerColor;

            bool tinted;
            if (special) tinted = false;
            else if (slot == 0) tinted = true;
            else tinted = Mathf.Abs(originalColor.r - playerColor.r) + Mathf.Abs(originalColor.g - playerColor.g) + Mathf.Abs(originalColor.b - playerColor.b) < 0.25f;

            Texture texture = null;
            if (tinted && FlatFur)
                texture = FlatCopy(source, slice);

            if (texture == null)
                texture = SoftCopy2D(source, slice, special ? LavaDownscale : RigPartDownscale);

            if (texture == null) return null;

            Shader own = UseOwnShader ? OGShader() : null;
            Material material = own != null ? new Material(own) : new Material(original);
            material.name = OgPrefix + original.name;

            List<string> properties = new List<string>();
            Vector2 scale = original.GetTextureScale(property), offset = original.GetTextureOffset(property);

            foreach (string name in new[] { "_BaseMap", "_MainTex", property })
            {
                if (!material.HasProperty(name) || properties.Contains(name)) continue;

                material.SetTexture(name, texture);
                material.SetTextureScale(name, scale);
                material.SetTextureOffset(name, offset);
                properties.Add(name);
            }

            if (properties.Count == 0)
            {
                Destroy(material);
                return null;
            }

            // Matte like 2021: no shine, no reflections, no bumps
            foreach (string name in new[] { "_Smoothness", "_Glossiness", "_GlossMapScale", "_Metallic", "_SpecularHighlights", "_EnvironmentReflections", "_GlossyReflections" })
            {
                if (material.HasProperty(name))
                    material.SetFloat(name, 0f);
            }

            if (material.HasProperty("_SpecColor"))
                material.SetColor("_SpecColor", Color.black);

            material.DisableKeyword("_NORMALMAP");
            material.DisableKeyword("_SPECGLOSSMAP");
            material.DisableKeyword("_SPECULAR_COLOR");
            material.DisableKeyword("_METALLICSPECGLOSSMAP");
            material.DisableKeyword("_EMISSION");

            try { MatteCore(material, null); } catch { }

            SetOgColor(material, tinted ? playerColor : originalColor);
            ogMats.Add(material);

            return new OgInfo
            {
                Mat = material,
                Tinted = tinted,
                Tex = texture,
                Src = source,
                TexProps = properties.ToArray()
            };
        }

        // The colour texture of a material: the usual names first, else the biggest colour texture. A per player texture in the
        // property block wins, and texture arrays give their slice too.
        private Texture FindColorTexture(Material original, Renderer renderer, int slot, out string property, out int slice)
        {
            property = null;
            slice = 0;

            Texture texture = null;
            foreach (string preferred in new[] { "_BaseMap", "_MainTex", "_BaseTex", "_Albedo", "_AlbedoMap", "_DiffuseMap", "_ColorMap", "_MainTexture" })
            {
                if (!original.HasProperty(preferred)) continue;

                Texture candidate = original.GetTexture(preferred);
                if (candidate == null) continue;

                texture = candidate;
                property = preferred;
                break;
            }

            if (texture == null)
            {
                long best = 0;
                foreach (string name in original.GetTexturePropertyNames())
                {
                    if (HasWord(name, DataWords)) continue;

                    Texture candidate = original.GetTexture(name);
                    if (candidate == null || !(candidate is Texture2D || candidate is Texture2DArray)) continue;

                    long area = (long)candidate.width * candidate.height;
                    if (area > best)
                    {
                        best = area;
                        texture = candidate;
                        property = name;
                    }
                }
            }

            if (property == null) return null;

            if (renderer.HasPropertyBlock())
            {
                mpb.Clear();
                renderer.GetPropertyBlock(mpb, slot);

                if (mpb.isEmpty || !mpb.HasTexture(property))
                {
                    mpb.Clear();
                    renderer.GetPropertyBlock(mpb);
                }

                if (!mpb.isEmpty && mpb.HasTexture(property) && mpb.GetTexture(property) != null)
                    texture = mpb.GetTexture(property);
            }

            if (texture != null && origOf.TryGetValue(texture, out Texture original2) && original2 != null)
                texture = original2;

            if (!(texture is Texture2D || texture is Texture2DArray)) return null;

            if (texture is Texture2DArray)
            {
                Shader shader = original.shader;
                int count = shader.GetPropertyCount();

                for (int index = 0; index < count; index++)
                {
                    ShaderPropertyType type = shader.GetPropertyType(index);
                    if (type != ShaderPropertyType.Float && type != ShaderPropertyType.Range) continue;

                    string name = shader.GetPropertyName(index);
                    if (!AnyToken(Tokens(name), new[] { "slice", "index", "layer", "element", "page" })) continue;

                    float value = original.GetFloat(name);
                    if (!mpb.isEmpty && mpb.HasFloat(name))
                        value = mpb.GetFloat(name);

                    slice = Mathf.Max(0, Mathf.RoundToInt(value));
                    break;
                }
            }

            return texture;
        }

        private Color ReadOrigColor(Material original, Renderer renderer, int slot)
        {
            string[] names = { "_BaseColor", "_Color" };

            if (renderer.HasPropertyBlock())
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    mpb.Clear();
                    if (pass == 0) renderer.GetPropertyBlock(mpb, slot);
                    else renderer.GetPropertyBlock(mpb);

                    if (mpb.isEmpty) continue;

                    foreach (string name in names)
                    {
                        if (mpb.HasColor(name))
                            return mpb.GetColor(name);
                    }
                }
            }

            foreach (string name in names)
            {
                if (original.HasProperty(name))
                    return original.GetColor(name);
            }

            return Color.white;
        }

        private static bool IsLavaName(string name)
        {
            string lower = name.ToLowerInvariant();
            return lower.Contains("lava") || lower.Contains("infect") || lower.Contains("magma") || lower.Contains("molten");
        }

        private static void SetOgColor(Material material, Color color)
        {
            color.a = 1f;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        }

        // A plain, matte, lit shader for the pipeline the game uses, like the simple diffuse shading of 2021
        private static Shader OGShader()
        {
            if (ogShaderSearched) return ogShader;
            ogShaderSearched = true;

            string[] names = GraphicsSettings.currentRenderPipeline != null
                ? new[] { "Universal Render Pipeline/Simple Lit", "Universal Render Pipeline/Lit", "Universal Render Pipeline/Baked Lit" }
                : new[] { "Legacy Shaders/Diffuse", "Mobile/Diffuse", "Standard" };

            foreach (string name in names)
            {
                ogShader = Shader.Find(name);
                if (ogShader != null) break;
            }

            return ogShader;
        }

        // Puts the game's own materials back on every rig body
        private void RestoreBodies()
        {
            foreach (BodyRec body in bodies.Values)
            {
                if (body.Rend == null || body.Orig == null) continue;

                try
                {
                    body.Rend.GetSharedMaterials(matBuf);
                    bool changed = false;

                    for (int slot = 0; slot < matBuf.Count && slot < body.Orig.Length; slot++)
                    {
                        if (!IsOgName(matBuf[slot]) || body.Orig[slot] == null) continue;

                        matBuf[slot] = body.Orig[slot];
                        changed = true;
                    }

                    if (changed)
                        body.Rend.sharedMaterials = matBuf.ToArray();
                }
                catch { }
            }

            bodies.Clear();
        }

        private void SimplifyRenderer(Renderer renderer)
        {
            if (!SimpleRigSurface) return;

            foreach (Material material in renderer.sharedMaterials)
            {
                if (material == null || material.shader == null || SkipShader(material.shader.name) || IsOgName(material)) continue;
                SimplifySurface(material);
            }
        }

        // Takes the shine off a material and writes everything down to put back. Only whole words count, and emission,
        // base colour and textures are never touched.
        private void SimplifySurface(Material material)
        {
            if (surfDone.ContainsKey(material)) return;

            SurfRec record = new SurfRec { Mat = material };
            surfDone[material] = record;

            string key = TemplateKey(material);
            if (surfTemplates.ContainsKey(key)) return;

            try
            {
                MatteCore(material, record);
                surfTemplates[key] = record;
            }
            catch (Exception exc)
            {
                texErrors++;
                if (texErrors <= 3)
                    Logs.LogWarning($"OG Textures: could not make {material.name} matte ({exc.Message})");
            }
        }

        // Smoothness, metallic, specular, rim, fresnel and reflection amounts go to 0, their colours to black, the normal, detail and
        // rim keywords go off and the "no specular / no reflections" keywords on. record is null for the mod's own materials.
        private static void MatteCore(Material material, SurfRec record)
        {
            Shader shader = material.shader;
            int count = shader.GetPropertyCount();

            for (int index = 0; index < count; index++)
            {
                string name = shader.GetPropertyName(index);
                ShaderPropertyType type = shader.GetPropertyType(index);
                List<string> tokens = Tokens(name);
                if (AnyToken(tokens, SkipTokens)) continue;

                string joined = string.Join("", tokens.ToArray());

                if (type == ShaderPropertyType.Float || type == ShaderPropertyType.Range)
                {
                    bool zero = Array.IndexOf(ZeroFloatNames, joined) >= 0 || (AnyToken(tokens, ShineTokens) && AnyToken(tokens, AmountTokens));
                    if (!zero || !material.HasProperty(name)) continue;

                    float old = material.GetFloat(name);
                    if (old == 0f) continue;

                    record?.FloatProps.Add(name);
                    record?.FloatOld.Add(old);
                    material.SetFloat(name, 0f);
                }
                else if (type == ShaderPropertyType.Color)
                {
                    if (!AnyToken(tokens, ShineTokens) || !material.HasProperty(name)) continue;

                    Color old = material.GetColor(name);
                    if (old.r == 0f && old.g == 0f && old.b == 0f) continue;

                    record?.ColorProps.Add(name);
                    record?.ColorOld.Add(old);
                    material.SetColor(name, new Color(0f, 0f, 0f, old.a));
                }
            }

            foreach (string keyword in material.shaderKeywords)
            {
                if (keyword.EndsWith("_OFF") || !AnyToken(Tokens(keyword), OffKeywordTokens)) continue;

                material.DisableKeyword(keyword);
                record?.KeywordsOff.Add(keyword);
            }

            foreach (string keyword in OnKeywords)
            {
                if (material.IsKeywordEnabled(keyword)) continue;

                material.EnableKeyword(keyword);
                record?.KeywordsOn.Add(keyword);
            }
        }

        // The body texture rebuilt as OG fur, read back through a render texture so it works on textures the game does not let us read.
        //  1. The fur colour is the most common hue, then the median colour of the pixels with that hue.
        //  2. Every pixel is scored by hue distance and brightness ratio: same hue strands are fur, different hue or much darker or
        //     brighter (face, eyes, chest) is marking.
        //  3. The marking mask is cleaned (majority filter, tiny specks dropped, small holes filled).
        //  4. Fur becomes one clean colour (pure neutral if grey, so the player's colour shows exactly) with a soft mottled grain.
        //  5. Fur and markings are blended along a soft edge.
        private Texture2D FlatCopy(Texture source, int slice)
        {
            if (keptFlat.TryGetValue(source, out Texture2D cached) && cached != null) return cached;
            if (failed.Contains(source)) return null;

            RenderTexture temporary = null, full = null;
            RenderTexture before = RenderTexture.active;

            try
            {
                int width = source.width, height = source.height;
                while (width > FlatMaxSize || height > FlatMaxSize)
                {
                    width = Mathf.Max(1, width / 2);
                    height = Mathf.Max(1, height / 2);
                }

                if (width < 8 || height < 8)
                {
                    failed.Add(source);
                    return null;
                }

                Texture readFrom = source;
                if (source is Texture2DArray)
                {
                    full = SliceToRT(source, slice);
                    readFrom = full;
                }

                if (width < source.width || height < source.height)
                    temporary = BlitDown(readFrom, width, height);
                else
                {
                    temporary = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                    Graphics.Blit(readFrom, temporary);
                }

                RenderTexture.active = temporary;
                Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, true);
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                RenderTexture.active = before;

                Color32[] pixels = texture.GetPixels32();
                int total = pixels.Length;

                // 1. fur colour
                const int bins = 32;
                int[] chromaHistogram = new int[bins * bins];
                int[] pixelBin = new int[total];

                for (int index = 0; index < total; index++)
                {
                    pixelBin[index] = -1;

                    Color32 pixel = pixels[index];
                    if (pixel.a < 128) continue;

                    int sum = pixel.r + pixel.g + pixel.b;
                    if (sum < 40) continue;

                    int chromaR = Mathf.Min(bins - 1, pixel.r * bins / sum), chromaG = Mathf.Min(bins - 1, pixel.g * bins / sum);
                    pixelBin[index] = chromaR * bins + chromaG;
                    chromaHistogram[pixelBin[index]]++;
                }

                int bestBin = -1, bestCount = 0;
                for (int bin = 0; bin < chromaHistogram.Length; bin++)
                {
                    int binX = bin / bins, binY = bin % bins, sum = 0;

                    for (int offsetX = -1; offsetX <= 1; offsetX++)
                    {
                        for (int offsetY = -1; offsetY <= 1; offsetY++)
                        {
                            int nx = binX + offsetX, ny = binY + offsetY;
                            if (nx >= 0 && ny >= 0 && nx < bins && ny < bins)
                                sum += chromaHistogram[nx * bins + ny];
                        }
                    }

                    if (sum > bestCount)
                    {
                        bestCount = sum;
                        bestBin = bin;
                    }
                }

                if (bestBin < 0)
                {
                    Destroy(texture);
                    failed.Add(source);
                    return null;
                }

                int bestX = bestBin / bins, bestY = bestBin % bins;
                int[] histogramR = new int[256], histogramG = new int[256], histogramB = new int[256];
                int furCount = 0;

                for (int index = 0; index < total; index++)
                {
                    int bin = pixelBin[index];
                    if (bin < 0 || Mathf.Abs(bin / bins - bestX) > 1 || Mathf.Abs(bin % bins - bestY) > 1) continue;

                    histogramR[pixels[index].r]++;
                    histogramG[pixels[index].g]++;
                    histogramB[pixels[index].b]++;
                    furCount++;
                }

                if (furCount < total / 20)
                {
                    Destroy(texture);
                    failed.Add(source);
                    return null;
                }

                int half = furCount / 2;
                float furR = Median(histogramR, half) / 255f, furG = Median(histogramG, half) / 255f, furB = Median(histogramB, half) / 255f;
                float furSum = Mathf.Max(0.001f, furR + furG + furB);
                float furChromaR = furR / furSum, furChromaG = furG / furSum;
                float furLuminance = Mathf.Max(0.02f, 0.299f * furR + 0.587f * furG + 0.114f * furB);

                // 2. score every pixel
                bool[] mark = new bool[total];
                for (int index = 0; index < total; index++)
                {
                    Color32 pixel = pixels[index];
                    float r = pixel.r / 255f, g = pixel.g / 255f, b = pixel.b / 255f;
                    float sum = r + g + b;
                    float luminance = 0.299f * r + 0.587f * g + 0.114f * b;

                    float hueScore = 0f;
                    if (sum > 0.08f)
                    {
                        float deltaR = r / sum - furChromaR, deltaG = g / sum - furChromaG;
                        float confidence = Mathf.Clamp01(sum / 0.6f);
                        hueScore = Mathf.Sqrt(deltaR * deltaR + deltaG * deltaG) / FurHueTolerance * confidence;
                    }

                    float ratio = luminance / furLuminance;
                    float luminanceScore = ratio < 1f ? (1f - ratio) / (1f - FurDarkLimit) : (ratio - 1f) / (FurBrightLimit - 1f);
                    mark[index] = Mathf.Max(hueScore, luminanceScore) > 1f;
                }

                // 3. clean the mask
                mark = Majority(mark, width, height, 1);
                mark = Majority(mark, width, height, 1);

                int minIsland = Mathf.Max(6, total / 1200);
                RemoveIslands(mark, width, height, true, minIsland);
                RemoveIslands(mark, width, height, false, minIsland * 2);

                // 4. fur colour
                float top = Mathf.Max(furR, Mathf.Max(furG, furB)), low = Mathf.Min(furR, Mathf.Min(furG, furB));
                float saturation = top > 0.01f ? (top - low) / top : 0f;

                Color32 fur;
                if (NeutralFur && saturation < 0.25f)
                    fur = new Color32(240, 240, 240, 255);
                else
                {
                    float gain = top > 0.05f ? Mathf.Clamp(0.95f / top, 1f, 1.8f) : 1f;
                    fur = new Color32((byte)(Mathf.Clamp01(furR * gain) * 255f), (byte)(Mathf.Clamp01(furG * gain) * 255f), (byte)(Mathf.Clamp01(furB * gain) * 255f), 255);
                }

                float[] soft = SoftMask(mark, width, height);

                // The original brightness relative to the fur, blurred twice so only the soft mottling is left. This is what stops
                // the body being one plain solid colour.
                float[] grain = new float[total];
                for (int index = 0; index < total; index++)
                {
                    float luminance = (0.299f * pixels[index].r + 0.587f * pixels[index].g + 0.114f * pixels[index].b) / 255f;
                    grain[index] = Mathf.Clamp(luminance / furLuminance, 0.4f, 1.6f);
                }
                grain = BlurFloat(BlurFloat(grain, width, height), width, height);

                // 5. blend
                Color32[] output = new Color32[total];
                for (int index = 0; index < total; index++)
                {
                    float blend = soft[index];
                    Color32 marking = pixels[index];

                    float factor = 1f + (grain[index] - 1f) * FurGrainContrast * FurGrain;
                    factor = Mathf.Clamp(factor, 0.62f, 1.12f);

                    float outR = Mathf.Clamp01(fur.r / 255f * factor), outG = Mathf.Clamp01(fur.g / 255f * factor), outB = Mathf.Clamp01(fur.b / 255f * factor);
                    output[index] = new Color32((byte)Mathf.Lerp(outR * 255f, marking.r, blend), (byte)Mathf.Lerp(outG * 255f, marking.g, blend), (byte)Mathf.Lerp(outB * 255f, marking.b, blend), pixels[index].a);
                }

                texture.SetPixels32(output);
                texture.wrapMode = source.wrapMode;
                texture.filterMode = FilterMode.Trilinear;
                texture.anisoLevel = 8;
                texture.name = $"OG_Flat_{source.name}";
                texture.Apply(true, true);

                keptFlat[source] = texture;
                flatSet.Add(texture);
                origOf[texture] = source;
                return texture;
            }
            catch (Exception exc)
            {
                failed.Add(source);
                texErrors++;

                if (texErrors <= 3)
                    Logs.LogWarning($"OG Textures: could not flatten {source.name} ({exc.Message})");

                return null;
            }
            finally
            {
                RenderTexture.active = before;
                if (temporary != null) RenderTexture.ReleaseTemporary(temporary);
                if (full != null) RenderTexture.ReleaseTemporary(full);
            }
        }

        // One slice of a texture array as a normal render texture. The caller releases it.
        private static RenderTexture SliceToRT(Texture source, int slice)
        {
            if (source is Texture2DArray array)
                slice = Mathf.Clamp(slice, 0, array.depth - 1);

            RenderTexture target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            Graphics.Blit(source, target, slice, 0);
            return target;
        }

        // A pixel becomes what most pixels in the square around it are, which removes thin strands
        private static bool[] Majority(bool[] source, int width, int height, int radius)
        {
            int[] sums = new int[(width + 1) * (height + 1)];
            for (int y = 0; y < height; y++)
            {
                int row = 0;
                for (int x = 0; x < width; x++)
                {
                    row += source[y * width + x] ? 1 : 0;
                    sums[(y + 1) * (width + 1) + x + 1] = sums[y * (width + 1) + x + 1] + row;
                }
            }

            bool[] result = new bool[source.Length];
            for (int y = 0; y < height; y++)
            {
                int y0 = Mathf.Max(0, y - radius), y1 = Mathf.Min(height - 1, y + radius) + 1;

                for (int x = 0; x < width; x++)
                {
                    int x0 = Mathf.Max(0, x - radius), x1 = Mathf.Min(width - 1, x + radius) + 1;
                    int sum = sums[y1 * (width + 1) + x1] - sums[y0 * (width + 1) + x1] - sums[y1 * (width + 1) + x0] + sums[y0 * (width + 1) + x0];
                    int area = (x1 - x0) * (y1 - y0);

                    result[y * width + x] = sum * 2 > area;
                }
            }

            return result;
        }

        // Finds every connected patch of "value" pixels and flips the ones smaller than minSize
        private static void RemoveIslands(bool[] mask, int width, int height, bool value, int minSize)
        {
            int total = mask.Length;
            bool[] visited = new bool[total];
            int[] stack = new int[total];
            List<int> patch = new List<int>();

            for (int start = 0; start < total; start++)
            {
                if (visited[start] || mask[start] != value) continue;

                patch.Clear();
                int pointer = 0;
                stack[pointer++] = start;
                visited[start] = true;

                while (pointer > 0)
                {
                    int index = stack[--pointer];
                    patch.Add(index);

                    int x = index % width, y = index / width;
                    if (x > 0 && !visited[index - 1] && mask[index - 1] == value) { visited[index - 1] = true; stack[pointer++] = index - 1; }
                    if (x < width - 1 && !visited[index + 1] && mask[index + 1] == value) { visited[index + 1] = true; stack[pointer++] = index + 1; }
                    if (y > 0 && !visited[index - width] && mask[index - width] == value) { visited[index - width] = true; stack[pointer++] = index - width; }
                    if (y < height - 1 && !visited[index + width] && mask[index + width] == value) { visited[index + width] = true; stack[pointer++] = index + width; }
                }

                if (patch.Count >= minSize) continue;

                foreach (int index in patch)
                    mask[index] = !value;
            }
        }

        // The mask as 0..1 with a soft 1 pixel edge, so fur and markings meet smoothly instead of in jagged steps
        private static float[] SoftMask(bool[] mask, int width, int height)
        {
            float[] result = new float[mask.Length];
            for (int y = 0; y < height; y++)
            {
                int y0 = Mathf.Max(0, y - 1), y1 = Mathf.Min(height - 1, y + 1);

                for (int x = 0; x < width; x++)
                {
                    int x0 = Mathf.Max(0, x - 1), x1 = Mathf.Min(width - 1, x + 1);
                    int on = 0, all = 0;

                    for (int yy = y0; yy <= y1; yy++)
                    {
                        for (int xx = x0; xx <= x1; xx++)
                        {
                            int weight = xx == x && yy == y ? 4 : 1;
                            if (mask[yy * width + xx]) on += weight;
                            all += weight;
                        }
                    }

                    result[y * width + x] = (float)on / all;
                }
            }

            return result;
        }

        private static float[] BlurFloat(float[] source, int width, int height)
        {
            float[] result = new float[source.Length];
            for (int y = 0; y < height; y++)
            {
                int y0 = Mathf.Max(0, y - 1), y1 = Mathf.Min(height - 1, y + 1);

                for (int x = 0; x < width; x++)
                {
                    int x0 = Mathf.Max(0, x - 1), x1 = Mathf.Min(width - 1, x + 1);
                    float sum = 0f;
                    int count = 0;

                    for (int yy = y0; yy <= y1; yy++)
                    {
                        for (int xx = x0; xx <= x1; xx++)
                        {
                            sum += source[yy * width + xx];
                            count++;
                        }
                    }

                    result[y * width + x] = sum / count;
                }
            }

            return result;
        }

        private static int Median(int[] histogram, int half)
        {
            int sum = 0;
            for (int index = 0; index < histogram.Length; index++)
            {
                sum += histogram[index];
                if (sum > half)
                    return index;
            }

            return 255;
        }

        // Halves the texture again and again (each step averages 2x2 pixels), which is a proper box filter. A single big jump only
        // reads a few of the pixels and leaves noise and shimmer. The caller releases the result.
        private static RenderTexture BlitDown(Texture source, int width, int height)
        {
            int currentWidth = source.width, currentHeight = source.height;
            Texture current = source;
            RenderTexture last = null;

            while (currentWidth / 2 >= width && currentHeight / 2 >= height)
            {
                currentWidth /= 2;
                currentHeight /= 2;

                RenderTexture step = RenderTexture.GetTemporary(currentWidth, currentHeight, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                step.filterMode = FilterMode.Bilinear;
                Graphics.Blit(current, step);

                if (last != null)
                    RenderTexture.ReleaseTemporary(last);

                last = step;
                current = step;
            }

            RenderTexture final = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            final.filterMode = FilterMode.Bilinear;
            Graphics.Blit(current, final);

            if (last != null)
                RenderTexture.ReleaseTemporary(last);

            return final;
        }

        // A soft, small copy for rigs as a normal texture (not a render texture) so it never loses its pixels and can be kept alive
        // after turning off. Reused when the mod is turned on again.
        private Texture2D SoftCopy2D(Texture source, int slice, int divisor)
        {
            if (keptSoft.TryGetValue(source, out Texture2D cached) && cached != null) return cached;
            if (failed.Contains(source) || source.width < 8 || source.height < 8) return null;

            divisor = Mathf.Max(1, divisor);
            int width = Mathf.Max(Mathf.Min(MinSize, source.width), source.width / divisor);
            int height = Mathf.Max(Mathf.Min(MinSize, source.height), source.height / divisor);

            RenderTexture temporary = null, full = null;
            RenderTexture before = RenderTexture.active;

            try
            {
                Texture readFrom = source;
                if (source is Texture2DArray)
                {
                    full = SliceToRT(source, slice);
                    readFrom = full;
                }

                if (divisor >= 2)
                    temporary = BlitDown(readFrom, width, height);
                else
                {
                    temporary = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                    Graphics.Blit(readFrom, temporary);
                }

                RenderTexture.active = temporary;
                Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, true);
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                RenderTexture.active = before;

                texture.wrapMode = source.wrapMode;
                texture.filterMode = FilterMode.Trilinear;
                texture.anisoLevel = 4;
                texture.name = $"OG_Soft_{source.name}";
                texture.Apply(true, true);

                keptSoft[source] = texture;
                origOf[texture] = source;
                return texture;
            }
            catch (Exception exc)
            {
                failed.Add(source);
                texErrors++;

                if (texErrors <= 3)
                    Logs.LogWarning($"OG Textures: could not copy {source.name} ({exc.Message})");

                return null;
            }
            finally
            {
                RenderTexture.active = before;
                if (temporary != null) RenderTexture.ReleaseTemporary(temporary);
                if (full != null) RenderTexture.ReleaseTemporary(full);
            }
        }

        // A small, crisp copy of a map texture, drawn on the graphics card so it works on textures the game does not let us read
        private RenderTexture SmallCopy(Texture source)
        {
            if (copies.TryGetValue(source, out RenderTexture target) && target != null && target.IsCreated()) return target;
            if (source.width < 8 || source.height < 8) return null;

            Texture2DArray array = source as Texture2DArray;
            if (!(source is Texture2D) && array == null) return null;

            int divisor = Mathf.Max(1, curDiv);
            int width = Mathf.Max(Mathf.Min(MinSize, source.width), source.width / divisor);
            int height = Mathf.Max(Mathf.Min(MinSize, source.height), source.height / divisor);
            RenderTexture before = RenderTexture.active;

            try
            {
                target = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                if (array != null)
                {
                    target.dimension = TextureDimension.Tex2DArray;
                    target.volumeDepth = array.depth;
                }

                target.name = $"OG_{source.name}";
                target.useMipMap = true;
                target.autoGenerateMips = false;
                target.filterMode = FilterMode.Bilinear;
                target.wrapModeU = source.wrapModeU;
                target.wrapModeV = source.wrapModeV;
                target.anisoLevel = 8;
                target.Create();

                if (array != null)
                {
                    for (int slice = 0; slice < array.depth; slice++)
                        Graphics.Blit(source, target, slice, slice);
                }
                else if (divisor >= 2)
                {
                    RenderTexture small = BlitDown(source, width, height);
                    Graphics.Blit(small, target);
                    RenderTexture.ReleaseTemporary(small);
                }
                else
                    Graphics.Blit(source, target);

                RenderTexture.active = before;

                if (OgGrade && array == null)
                    GradeInPlace(target);

                target.GenerateMips();
            }
            catch (Exception exc)
            {
                RenderTexture.active = before;
                texErrors++;

                if (texErrors <= 3)
                    Logs.LogWarning($"OG Textures: could not copy {source.name} ({exc.Message})");

                if (target != null)
                {
                    target.Release();
                    Destroy(target);
                }

                copies[source] = null;
                return null;
            }

            copies[source] = target;
            origOf[target] = source;
            return target;
        }

        // OG colour grade (saturation, contrast, brightness) done on the CPU so no custom shader is needed, and only on copies up to
        // about 1 million pixels so a big texture never freezes the game
        private static void GradeInPlace(RenderTexture target)
        {
            RenderTexture before = RenderTexture.active;
            try
            {
                int width = target.width, height = target.height;
                if ((long)width * height > 1100000L) return;

                RenderTexture.active = target;
                Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                RenderTexture.active = before;

                Color32[] pixels = texture.GetPixels32();
                for (int index = 0; index < pixels.Length; index++)
                {
                    float r = pixels[index].r / 255f, g = pixels[index].g / 255f, b = pixels[index].b / 255f;
                    float luminance = 0.299f * r + 0.587f * g + 0.114f * b;

                    r = luminance + (r - luminance) * OgSaturation;
                    g = luminance + (g - luminance) * OgSaturation;
                    b = luminance + (b - luminance) * OgSaturation;

                    r = ((r - 0.5f) * OgContrast + 0.5f) * OgBrightness;
                    g = ((g - 0.5f) * OgContrast + 0.5f) * OgBrightness;
                    b = ((b - 0.5f) * OgContrast + 0.5f) * OgBrightness;

                    pixels[index] = new Color32((byte)(Mathf.Clamp01(r) * 255f), (byte)(Mathf.Clamp01(g) * 255f), (byte)(Mathf.Clamp01(b) * 255f), pixels[index].a);
                }

                texture.SetPixels32(pixels);
                texture.Apply(false);
                Graphics.Blit(texture, target);
                Destroy(texture);
            }
            catch { }
            finally { RenderTexture.active = before; }
        }

        private static bool RestoreMaterialTextures(Material material)
        {
            if (material == null) return false;

            bool any = false;
            foreach (string property in material.GetTexturePropertyNames())
            {
                Texture texture = material.GetTexture(property);
                if (texture == null || !origOf.TryGetValue(texture, out Texture original) || original == null) continue;

                material.SetTexture(property, original);
                any = true;
            }

            return any;
        }

        // Puts the game's texture back wherever one of ours is in a renderer's property blocks (whole renderer and every slot)
        private static void RestoreRendererBlocks(Renderer renderer, MaterialPropertyBlock block)
        {
            if (renderer == null || !renderer.HasPropertyBlock()) return;

            Material[] materials = renderer.sharedMaterials;
            for (int slot = -1; slot < materials.Length; slot++)
            {
                block.Clear();
                if (slot >= 0) renderer.GetPropertyBlock(block, slot);
                else renderer.GetPropertyBlock(block);

                if (block.isEmpty) continue;

                bool changed = false;
                for (int index = 0; index < materials.Length; index++)
                {
                    if (slot >= 0 && index != slot) continue;

                    Material material = materials[index];
                    if (material == null) continue;

                    foreach (string property in material.GetTexturePropertyNames())
                    {
                        if (!block.HasTexture(property)) continue;

                        Texture texture = block.GetTexture(property);
                        if (texture == null || !origOf.TryGetValue(texture, out Texture original) || original == null) continue;

                        block.SetTexture(property, original);
                        changed = true;
                    }
                }

                if (!changed) continue;

                if (slot >= 0) renderer.SetPropertyBlock(block, slot);
                else renderer.SetPropertyBlock(block);
            }
        }

        // Every rig in the room, now. Used by the short clean up after turning off, which catches textures the game copies back from a cache.
        public static void RestoreRigsNow(MaterialPropertyBlock block, List<Renderer> buffer)
        {
            if (origOf.Count == 0) return;

            foreach (VRRig rig in FindObjectsByType<VRRig>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (rig == null) continue;

                buffer.Clear();
                rig.GetComponentsInChildren(false, buffer);

                foreach (Renderer renderer in buffer)
                {
                    if (renderer == null) continue;

                    try
                    {
                        foreach (Material material in renderer.sharedMaterials)
                            RestoreMaterialTextures(material);

                        RestoreRendererBlocks(renderer, block);
                    }
                    catch { }
                }
            }
        }

        // Puts the original shine values back on a copy the game made of a material while it was matte
        private static void ApplySurfaceTemplate(Material material, SurfRec template)
        {
            for (int index = 0; index < template.FloatProps.Count; index++)
            {
                if (material.HasProperty(template.FloatProps[index]) && material.GetFloat(template.FloatProps[index]) == 0f)
                    material.SetFloat(template.FloatProps[index], template.FloatOld[index]);
            }

            for (int index = 0; index < template.ColorProps.Count; index++)
            {
                if (!material.HasProperty(template.ColorProps[index])) continue;

                Color color = material.GetColor(template.ColorProps[index]);
                if (color.r == 0f && color.g == 0f && color.b == 0f)
                    material.SetColor(template.ColorProps[index], template.ColorOld[index]);
            }

            foreach (string keyword in template.KeywordsOn) material.DisableKeyword(keyword);
            foreach (string keyword in template.KeywordsOff) material.EnableKeyword(keyword);
        }

        private void OnDestroy()
        {
            disposed = true;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Camera.onPreCull -= OnCamPre;
            RenderPipelineManager.beginCameraRendering -= OnSrpBegin;

            // The game's own body materials go back on every rig
            RestoreBodies();

            foreach (MatRec record in done.Values)
            {
                if (record.Mat == null) continue;

                for (int index = 0; index < record.Props.Count; index++)
                {
                    try
                    {
                        if (record.Old[index] != null)
                            record.Mat.SetTexture(record.Props[index], record.Old[index]);
                    }
                    catch { }
                }
            }

            foreach (SurfRec record in surfDone.Values)
            {
                if (record.Mat == null) continue;

                try
                {
                    for (int index = 0; index < record.FloatProps.Count; index++) record.Mat.SetFloat(record.FloatProps[index], record.FloatOld[index]);
                    for (int index = 0; index < record.ColorProps.Count; index++) record.Mat.SetColor(record.ColorProps[index], record.ColorOld[index]);
                    foreach (string keyword in record.KeywordsOn) record.Mat.DisableKeyword(keyword);
                    foreach (string keyword in record.KeywordsOff) record.Mat.EnableKeyword(keyword);
                }
                catch { }
            }

            // Every material in the game: copies made while the mod was on still carry our textures and matte values
            try
            {
                foreach (Material material in Resources.FindObjectsOfTypeAll<Material>())
                {
                    if (material == null) continue;

                    try
                    {
                        RestoreMaterialTextures(material);

                        if (!surfDone.TryGetValue(material, out SurfRec record) || (record.FloatProps.Count == 0 && record.ColorProps.Count == 0 && record.KeywordsOn.Count == 0 && record.KeywordsOff.Count == 0))
                        {
                            if (surfTemplates.TryGetValue(TemplateKey(material), out SurfRec template) && template.Mat != material)
                                ApplySurfaceTemplate(material, template);
                        }
                    }
                    catch { }
                }
            }
            catch (Exception exc)
            {
                Logs.LogWarning($"OG Textures: material sweep failed ({exc.Message})");
            }

            // Every renderer's property blocks
            try
            {
                foreach (Renderer renderer in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    try { RestoreRendererBlocks(renderer, mpb); } catch { }
                }
            }
            catch (Exception exc)
            {
                Logs.LogWarning($"OG Textures: property block sweep failed ({exc.Message})");
            }

            done.Clear();
            flatDone.Clear();
            surfDone.Clear();
            blocks.Clear();
            blockDone.Clear();
            surfTemplates.Clear();

            foreach (Material material in ogMats)
            {
                if (material != null)
                    Destroy(material);
            }
            ogMats.Clear();

            // Map copies are destroyed since nothing points at them now. Rig textures are kept, so anything the game cached stays drawable.
            foreach (RenderTexture copy in copies.Values)
            {
                if (copy == null) continue;

                origOf.Remove(copy);
                copy.Release();
                Destroy(copy);
            }
            copies.Clear();

            if (ambientApplied)
                RenderSettings.ambientIntensity = oldAmbient;

            // A short clean up keeps putting rigs back for a few seconds, since the game may copy a cached texture back
            if (quitting || origOf.Count == 0) return;

            try
            {
                OGTexturesRestorer restorer = new GameObject("OGTextures_Cleanup").AddComponent<OGTexturesRestorer>();
                restorer.Until = Time.time + CleanupSeconds;
            }
            catch { }
        }
    }

    // Runs for a few seconds after OG Textures is turned off and keeps putting the game's own textures back on every rig
    public class OGTexturesRestorer : MonoBehaviour
    {
        public float Until;

        private MaterialPropertyBlock block;
        private readonly List<Renderer> buffer = new List<Renderer>();

        private void LateUpdate()
        {
            if (Time.time > Until)
            {
                Destroy(gameObject);
                return;
            }

            block ??= new MaterialPropertyBlock();

            try { OGTexturesDriver.RestoreRigsNow(block, buffer); }
            catch { }
        }
    }
}
