/*
 * ii's Stupid Menu  Modules/Classes/Lighting/LightingSkyMap.cs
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
using UnityEngine;
using UnityEngine.Rendering;

namespace iiMenu.Modules.Classes.Lighting
{
    /// <summary>
    /// Keeps the clouds of the procedural sky in a square picture of everything above the horizon, for VR.
    /// It is cut into tiles. Only the ones in view are drawn again, a few each frame.
    /// </summary>
    public sealed class LightingSkyMap : IDisposable
    {
        public const int Pass = 49;
        private const int Size = 1536;
        private const int Grid = 16;
        private const int Count = Grid * Grid;
        private const float Below = 0.05f; // same as SKY_MAP_BELOW in Sky.hlsl
        private const float Stale = 0.5f;
        private const float ForceEvery = 2f;

        private static readonly int TilesId = Shader.PropertyToID("_SkyTiles");
        private static readonly int ViewsId = Shader.PropertyToID("_SkyMapVP");
        private static readonly int ScaleId = Shader.PropertyToID("_BlitScaleBias");
        private static Vector4[] cones;

        private readonly float[] drawn = new float[Count];
        private readonly float[] forced = new float[Count];
        private readonly float[] picked = new float[Count];
        private readonly bool[] visible = new bool[Count];
        private readonly Matrix4x4[] views = new Matrix4x4[2];
        private readonly Plane[] planes = new Plane[6];
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private int picks;
        private int next;

        public RenderTexture Texture { get; private set; }

        public LightingSkyMap() => Reset();

        /// <summary>Makes every tile get drawn in full the next time it is in view.</summary>
        public void Reset()
        {
            for (int i = 0; i < Count; i++)
                drawn[i] = float.NegativeInfinity;
        }

        /// <summary>Chooses the tiles to draw this frame. The matrices are world to clip, without the flip for render textures.</summary>
        public int Pick(Matrix4x4 left, Matrix4x4 right, float now, float delta, float rate)
        {
            if (Texture == null)
                Texture = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "iiMenu_SkyMap", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            if (!Texture.IsCreated())
            {
                Texture.Create();
                Reset();
            }

            cones ??= Cones();
            views[0] = left;
            views[1] = right;
            Array.Clear(visible, 0, Count);
            int seen = 0;
            foreach (Matrix4x4 view in views)
            {
                GeometryUtility.CalculateFrustumPlanes(view, planes);
                for (int i = 0; i < Count; i++)
                {
                    if (visible[i] || !InView(cones[i])) continue;
                    visible[i] = true;
                    seen++;
                }
            }

            picks = 0;
            int budget = Mathf.CeilToInt(seen * Mathf.Min(1f, delta * rate));
            int start = next;
            for (int step = 0; step < Count; step++)
            {
                int tile = (start + step) % Count;
                if (!visible[tile]) continue;

                float age = now - drawn[tile];
                if (age <= Stale)
                {
                    if (budget <= 0 || age < 0.5f / rate) continue;
                    budget--;
                    next = tile + 1;
                }

                // Tiles hidden behind the map are skipped on the GPU, which only checks some points, so now and then they are drawn anyway
                bool first = float.IsInfinity(age);
                bool force = first || now - forced[tile] > ForceEvery;
                if (force)
                    forced[tile] = first ? now - tile * 7 % Count / (float)Count * ForceEvery : now;
                drawn[tile] = now;
                picked[picks++] = force ? tile + Count : tile;
            }
            return picks;
        }

        public void Draw(CommandBuffer cmd, Material material)
        {
            if (picks == 0) return;
            block.Clear();
            block.SetVector(ScaleId, new Vector4(1f, 1f, 0f, 0f));
            block.SetFloatArray(TilesId, picked);
            block.SetMatrixArray(ViewsId, views);
            cmd.SetRenderTarget(Texture);
            cmd.DrawProcedural(Matrix4x4.identity, material, Pass, MeshTopology.Triangles, picks * 6, 1, block);
        }

        private bool InView(Vector4 cone)
        {
            for (int i = 0; i < 4; i++)
            {
                if (Vector3.Dot(planes[i].normal, cone) < -cone.w)
                    return false;
            }
            return true;
        }

        private static Vector3 Direction(float u, float v)
        {
            float x = u + v - 1f, z = u - v;
            Vector3 folded = new Vector3(x, 1f - Mathf.Abs(x) - Mathf.Abs(z), z).normalized;
            float y = folded.y * (1f + Below) - Below;
            Vector2 flat = new Vector2(folded.x, folded.z).normalized * Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
            return new Vector3(flat.x, y, flat.y);
        }

        // Middle of each tile, and the sine of how far it reaches from there
        private static Vector4[] Cones()
        {
            Vector4[] made = new Vector4[Count];
            for (int i = 0; i < Count; i++)
            {
                int x = i % Grid, y = i / Grid;
                Vector3 middle = Direction((x + 0.5f) / Grid, (y + 0.5f) / Grid);
                float reach = 0f;
                for (int k = 0; k < 9; k++)
                    reach = Mathf.Max(reach, Vector3.Angle(middle, Direction((x + k % 3 * 0.5f) / Grid, (y + k / 3 * 0.5f) / Grid)));
                made[i] = new Vector4(middle.x, middle.y, middle.z, Mathf.Sin((reach + 1f) * Mathf.Deg2Rad));
            }
            return made;
        }

        public void Dispose()
        {
            if (Texture == null) return;
            Texture.Release();
            UnityEngine.Object.DestroyImmediate(Texture);
            Texture = null;
        }
    }
}
