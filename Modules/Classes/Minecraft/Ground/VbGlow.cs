/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Ground/VbGlow.cs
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

using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace iiMenu.Modules.Classes.Minecraft.Ground
{
    /// <summary>The baked light of one scene of the map: two pictures, and the game blends from one to the other as the day goes on.</summary>
    internal sealed class VbPaper
    {
        private const int Size = 1024;
        private static readonly int blend = Shader.PropertyToID("_GlobalDayNightLerpValue");
        private static readonly float[] linear = new float[256], power = new float[256];

        private readonly Renderer user;
        private readonly Texture2D[] textures = new Texture2D[2];
        private readonly NativeArray<Color32>[] pixels = new NativeArray<Color32>[2];
        private readonly bool[] curved = new bool[2];
        private float part;
        private int waiting;

        static VbPaper()
        {
            for (int i = 0; i < 256; i++)
            {
                linear[i] = Mathf.GammaToLinearSpace(i / 255f);
                // The game keeps how bright it is in the alpha
                power[i] = Mathf.Pow(i / 255f, 2.2f) * 34.49324f;
            }
        }

        public VbPaper(Renderer user) => this.user = user;

        public bool Read => waiting == 0;
        public bool Gone => user == null;

        /// <summary>True when the light is not what it was when it was last read.</summary>
        public bool Old(LightmapData[] all) => user != null && user.lightmapIndex >= 0 && user.lightmapIndex < all.Length && all[user.lightmapIndex] is LightmapData data && data.lightmapColor != null
            && (data.lightmapColor != textures[0] || Other(data) != textures[1] || textures[0] != textures[1] && Mathf.Abs(Shader.GetGlobalFloat(blend) - part) > 0.25f);

        private static Texture2D Other(LightmapData data) => data.lightmapDir != null ? data.lightmapDir : data.lightmapColor;

        public void Load(LightmapData[] all)
        {
            if (!Old(all))
                return;
            LightmapData data = all[user.lightmapIndex];
            part = Mathf.Clamp01(Shader.GetGlobalFloat(blend));
            Fetch(0, data.lightmapColor);
            Fetch(1, Other(data));
        }

        private void Fetch(int which, Texture2D from)
        {
            if (textures[which] == from)
                return;
            textures[which] = from;
            if (which == 1 && from == textures[0])
                return;
            if (!pixels[which].IsCreated)
                pixels[which] = new NativeArray<Color32>(Size * Size, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            curved[which] = GraphicsFormatUtility.IsSRGBFormat(from.graphicsFormat);
            RenderTexture small = RenderTexture.GetTemporary(Size, Size, 0, curved[which] ? GraphicsFormat.R8G8B8A8_SRGB : GraphicsFormat.R8G8B8A8_UNorm);
            Graphics.Blit(from, small);
            waiting++;
            AsyncGPUReadback.RequestIntoNativeArray(ref pixels[which], small, 0, small.graphicsFormat, request =>
            {
                if (request.hasError)
                    textures[which] = null;
                RenderTexture.ReleaseTemporary(small);
                waiting--;
            });
        }

        public static int Place(Vector2 place) => Mathf.Clamp((int)(place.x * Size), 0, Size - 1) + Mathf.Clamp((int)(place.y * Size), 0, Size - 1) * Size;

        /// <summary>On any thread: the light at a place of the picture, or nothing when it could not be read.</summary>
        public bool At(int at, out Color light)
        {
            light = default;
            if (textures[0] is null || textures[1] is null)
                return false;
            light = Of(0, at);
            if (!ReferenceEquals(textures[0], textures[1]))
                light = Color.LerpUnclamped(light, Of(1, at), part);
            return true;
        }

        private Color Of(int which, int at)
        {
            Color32 pixel = pixels[which][at];
            float much = power[pixel.a];
            return curved[which] ? new Color(linear[pixel.r] * much, linear[pixel.g] * much, linear[pixel.b] * much) : new Color(pixel.r / 255f * much, pixel.g / 255f * much, pixel.b / 255f * much);
        }

        public void Free()
        {
            if (waiting > 0)
                AsyncGPUReadback.WaitAllRequests();
            foreach (NativeArray<Color32> one in pixels)
                if (one.IsCreated)
                    one.Dispose();
        }
    }

    /// <summary>How bright the map is in one chunk, every meter. It remembers where that light is from, so another time of day needs no new look at the map.</summary>
    internal sealed class VbGlow
    {
        public const int Nodes = VbChunk.Size / 2 + 1, All = Nodes * Nodes * Nodes;
        private const float Near = 1.6f;

        private struct Spot
        {
            /// <summary>The pixel, and above that which paper it is.</summary>
            public int place;
            public float weight;
        }

        // Null when no baked light is near
        private Spot[] spots;
        private short[] from;
        private readonly List<VbPaper> papers = new List<VbPaper>();
        private readonly Vector3 start;

        public VbGlow(Vector3Int chunk) => start = (Vector3)(chunk * VbChunk.Size) * VbWorld.Cell;

        public bool Uses(VbPaper paper) => papers.Contains(paper);

        /// <summary>A lit triangle of the map that is near.</summary>
        public void Add(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, VbPaper paper)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            float area = normal.magnitude * 0.5f, reach = area * 2f * (Near + 0.001f);
            if (area < 1e-6f)
                return;
            a -= start;
            b -= start;
            c -= start;
            Vector3Int low = Vector3Int.CeilToInt(Vector3.Min(a, Vector3.Min(b, c)) - Vector3.one * Near), high = Vector3Int.FloorToInt(Vector3.Max(a, Vector3.Max(b, c)) + Vector3.one * Near);
            int id = papers.IndexOf(paper);
            low = Vector3Int.Max(low, Vector3Int.zero);
            high = Vector3Int.Min(high, Vector3Int.one * (Nodes - 1));
            for (int z = low.z; z <= high.z; z++)
                for (int y = low.y; y <= high.y; y++)
                    for (int x = low.x; x <= high.x; x++)
                    {
                        Vector3 node = new Vector3(x, y, z);
                        if (Mathf.Abs(Vector3.Dot(normal, node - a)) > reach)
                            continue;
                        Vector3 at = VbShell.Nearest(node, a, b, c);
                        float far = (node - at).sqrMagnitude;
                        if (far > Near * Near)
                            continue;
                        float weight = Mathf.Min(area, 0.5f) / ((far + 0.06f) * (far + 0.06f));
                        spots ??= new Spot[All * 3];
                        if (id < 0)
                        {
                            id = papers.Count;
                            papers.Add(paper);
                        }
                        int first = (x + Nodes * (y + Nodes * z)) * 3, least = first;
                        for (int i = first + 1; i < first + 3; i++)
                            if (spots[i].weight < spots[least].weight)
                                least = i;
                        if (weight <= spots[least].weight)
                            continue;
                        float partB = Vector3.Dot(Vector3.Cross(at - a, c - a), normal) / (area * area * 4f), partC = Vector3.Dot(Vector3.Cross(b - a, at - a), normal) / (area * area * 4f);
                        spots[least] = new Spot { place = VbPaper.Place(ua + (ub - ua) * partB + (uc - ua) * partC) | id << 20, weight = weight };
                    }
        }

        /// <summary>Nodes with no surface around take the light of their neighbors.</summary>
        public void Fill()
        {
            if (spots == null)
                return;
            from = new short[All];
            Queue<int> queue = new Queue<int>();
            for (int i = 0; i < All; i++)
            {
                from[i] = (short)(spots[i * 3].weight > 0f ? i : -1);
                if (from[i] >= 0)
                    queue.Enqueue(i);
            }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue(), x = i % Nodes, y = i / Nodes % Nodes, z = i / (Nodes * Nodes);
                Go(x > 0, i - 1);
                Go(x < Nodes - 1, i + 1);
                Go(y > 0, i - Nodes);
                Go(y < Nodes - 1, i + Nodes);
                Go(z > 0, i - Nodes * Nodes);
                Go(z < Nodes - 1, i + Nodes * Nodes);

                void Go(bool can, int next)
                {
                    if (!can || from[next] >= 0)
                        return;
                    from[next] = from[i];
                    queue.Enqueue(next);
                }
            }
        }

        /// <summary>The light now, or null when no baked light is near.</summary>
        public Color[] Paint()
        {
            if (spots == null)
                return null;
            Color[] tones = new Color[All];
            for (int i = 0; i < All; i++)
            {
                Color sum = default;
                float weights = 0f;
                for (int k = from[i] * 3; k < from[i] * 3 + 3; k++)
                    if (spots[k].weight > 0f && papers[spots[k].place >> 20].At(spots[k].place & (1 << 20) - 1, out Color light))
                    {
                        sum += light * spots[k].weight;
                        weights += spots[k].weight;
                    }
                if (weights == 0f)
                    return null;
                tones[i] = sum / weights;
            }
            return tones;
        }

        /// <summary>In between the nodes. The place is in cells from the corner of the chunk.</summary>
        public static Color At(Color[] tones, Vector3 place)
        {
            float x = Mathf.Clamp(place.x * 0.5f, 0f, Nodes - 1.001f), y = Mathf.Clamp(place.y * 0.5f, 0f, Nodes - 1.001f), z = Mathf.Clamp(place.z * 0.5f, 0f, Nodes - 1.001f);
            int i = (int)x + Nodes * ((int)y + Nodes * (int)z);
            x -= (int)x;
            y -= (int)y;
            z -= (int)z;
            const int up = Nodes, back = Nodes * Nodes;
            Color low = Color.LerpUnclamped(Color.LerpUnclamped(tones[i], tones[i + 1], x), Color.LerpUnclamped(tones[i + up], tones[i + up + 1], x), y);
            Color high = Color.LerpUnclamped(Color.LerpUnclamped(tones[i + back], tones[i + back + 1], x), Color.LerpUnclamped(tones[i + back + up], tones[i + back + up + 1], x), y);
            return Color.LerpUnclamped(low, high, z);
        }

        public static bool Same(Color[] a, Color[] b)
        {
            if (a == null || b == null)
                return a == b;
            for (int i = 0; i < All; i++)
                if (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b) > 0.03f * (0.1f + a[i].g))
                    return false;
            return true;
        }
    }
}
