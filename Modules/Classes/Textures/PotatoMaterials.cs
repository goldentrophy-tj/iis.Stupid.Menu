/*
 * ii's Stupid Menu  Modules/Classes/Textures/PotatoMaterials.cs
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

using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Textures
{
    /// <summary>Swaps every material in the game for a flat one in the average color of its texture.</summary>
    public static class PotatoMaterials
    {
        private const float SweepEvery = 15f;
        private const long FrameBudget = 4;
        private const int SampleSize = 32;

        private static readonly Dictionary<Renderer, Material[]> originals = new Dictionary<Renderer, Material[]>();
        private static readonly Dictionary<Material, Material> flats = new Dictionary<Material, Material>();
        private static readonly Dictionary<(Texture, int), Color> averages = new Dictionary<(Texture, int), Color>();
        private static readonly Dictionary<Shader, bool> ignored = new Dictionary<Shader, bool>();
        private static readonly List<Renderer> hidden = new List<Renderer>();
        private static Coroutine sweeping;
        private static Shader flatShader;
        private static Texture2D pixel;

        public static void Enable()
        {
            Disable();
            flatShader = GameObj.FindShader("Universal Render Pipeline/Unlit");
            if (flatShader != null)
                sweeping = Coroutines.instance.StartCoroutine(Sweep());
        }

        public static void Disable()
        {
            if (sweeping != null)
                Coroutines.instance.StopCoroutine(sweeping);
            sweeping = null;

            foreach (var pair in originals)
            {
                if (pair.Key == null) continue;
                Material[] now = pair.Key.sharedMaterials;
                for (int i = 0; i < now.Length && i < pair.Value.Length; i++)
                {
                    if (IsFlat(now[i]))
                        now[i] = pair.Value[i];
                }
                pair.Key.sharedMaterials = now;
            }

            foreach (Renderer renderer in hidden)
            {
                if (renderer != null)
                    renderer.forceRenderingOff = false;
            }

            foreach (Material flat in flats.Values)
                Object.Destroy(flat);

            originals.Clear();
            hidden.Clear();
            flats.Clear();
            averages.Clear();
        }

        public static Material Original(Renderer renderer) =>
            originals.TryGetValue(renderer, out Material[] materials) ? materials[0] : renderer.sharedMaterial;

        /// <summary>Players change material and color all the time, so they are kept up more often than the map.</summary>
        public static void UpdateRigs()
        {
            if (sweeping == null) return;
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig == null || rig.mainSkin == null) continue;
                Swap(rig.mainSkin);
                if (!originals.TryGetValue(rig.mainSkin, out Material[] materials)) continue;
                foreach (Material material in materials)
                {
                    if (material != null && flats.TryGetValue(material, out Material flat))
                        flat.color = ColorOf(material);
                }
            }
        }

        private static IEnumerator Sweep()
        {
            Stopwatch spent = new Stopwatch();
            while (true)
            {
                foreach (Renderer gone in originals.Keys.Where(renderer => renderer == null).ToArray())
                    originals.Remove(gone);
                hidden.RemoveAll(renderer => renderer == null);

                if (flats.Keys.Any(material => material == null))
                {
                    HashSet<Material> used = new HashSet<Material>(originals.Values.SelectMany(materials => materials));
                    foreach (Material gone in flats.Keys.Where(material => material == null && !used.Contains(material)).ToArray())
                    {
                        Object.Destroy(flats[gone]);
                        flats.Remove(gone);
                    }
                }

                spent.Restart();
                foreach (Renderer renderer in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
                        Swap(renderer);

                    if (spent.ElapsedMilliseconds < FrameBudget) continue;
                    yield return null;
                    spent.Restart();
                }

                yield return new WaitForSecondsRealtime(SweepEvery);
            }
        }

        private static void Swap(Renderer renderer)
        {
            if (renderer == null || renderer.forceRenderingOff) return;

            Material[] materials = renderer.sharedMaterials;
            Material[] before = null;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null || Ignored(material.shader)) continue;

                // The flat shader can't be seen through, so glass and glows would turn into solid blocks
                if (material.renderQueue >= 3000 && !material.shader.name.Contains("WaterSurface"))
                {
                    if (materials.Length > 1) continue;
                    renderer.forceRenderingOff = true;
                    hidden.Add(renderer);
                    return;
                }

                before ??= (Material[])materials.Clone();
                materials[i] = Flat(material);
            }

            if (before == null) return;
            if (originals.TryGetValue(renderer, out Material[] known))
            {
                for (int i = 0; i < before.Length && i < known.Length; i++)
                {
                    if (IsFlat(before[i]))
                        before[i] = known[i];
                }
            }

            originals[renderer] = before;
            renderer.sharedMaterials = materials;
        }

        private static bool IsFlat(Material material) =>
            material != null && material.shader == flatShader;

        // Text, chams and the menu's own pictures. Unlit ones are already as cheap as they get.
        private static bool Ignored(Shader shader)
        {
            if (!ignored.TryGetValue(shader, out bool skip))
            {
                string name = shader.name;
                ignored[shader] = skip = shader == flatShader || new[] { "Text", "UI/", "GUI", "Sprite", "Unlit" }.Any(word => name.Contains(word, StringComparison.OrdinalIgnoreCase));
            }
            return skip;
        }

        private static Material Flat(Material material)
        {
            if (!flats.TryGetValue(material, out Material flat))
            {
                // The game and other mods tell tagged players by the name of their material
                flats[material] = flat = new Material(flatShader) { name = material.name, color = ColorOf(material) };
                if (material.HasProperty("_Cull"))
                    flat.SetFloat("_Cull", material.GetFloat("_Cull"));
            }

            return flat;
        }

        private static Color ColorOf(Material material)
        {
            Color color = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
            Texture texture = null;
            int slice = 0;
            if (material.HasProperty("_BaseMap_Atlas") && (texture = material.GetTexture("_BaseMap_Atlas")) != null)
                slice = Mathf.Max(0, (int)material.GetFloat("_BaseMap_AtlasSlice"));
            foreach (string name in new[] { "_BaseMap", "_MainTex" })
            {
                if (texture == null && material.HasProperty(name))
                    texture = material.GetTexture(name);
            }

            if (texture != null)
                color *= Average(texture, slice);
            return new Color(Mathf.Clamp01(color.r), Mathf.Clamp01(color.g), Mathf.Clamp01(color.b), 1f);
        }

        public static Color Average(Texture texture, int slice)
        {
            if (averages.TryGetValue((texture, slice), out Color average)) return average;

            RenderTexture active = RenderTexture.active;
            RenderTexture small = Halved(SampleSize);
            if (texture is Texture2DArray array)
                Graphics.Blit(texture, small, Mathf.Min(slice, array.depth - 1), 0);
            else
                Graphics.Blit(texture, small);

            for (int size = SampleSize / 2; size > 0; size /= 2)
            {
                RenderTexture next = Halved(size);
                Graphics.Blit(small, next);
                RenderTexture.ReleaseTemporary(small);
                small = next;
            }

            if (pixel == null)
                pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            RenderTexture.active = small;
            pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(small);
            return averages[(texture, slice)] = pixel.GetPixel(0, 0);
        }

        private static RenderTexture Halved(int size)
        {
            RenderTexture target = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            target.filterMode = FilterMode.Bilinear;
            return target;
        }
    }
}
