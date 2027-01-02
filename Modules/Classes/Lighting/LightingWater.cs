/*
 * ii's Stupid Menu  Modules/Classes/Lighting/LightingWater.cs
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
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace iiMenu.Modules.Classes.Lighting
{
    /// <summary>
    /// What the shader's water needs to move: one texture of noise, a picture of the long waves, a map of which way each water runs, and a list of splashes.
    /// The maps are made once per water, a little each frame, from what stands in it.
    /// </summary>
    public sealed class LightingWater : IDisposable
    {
        private const int Size = 256;
        private const int Slots = 4;
        private const int NoiseSize = 512;
        private const int WaveSize = 256;
        private const int RowsPerFrame = 32;
        private const int StepsPerFrame = 8;
        private const int StepsPerStride = 20;
        public const int MaxSplashes = 64;

        private static readonly int NoiseId = Shader.PropertyToID("_WaterNoise");
        private static readonly int FlowId = Shader.PropertyToID("_WaterFlow");
        private static readonly int WavesId = Shader.PropertyToID("_WaterWaves");
        private static readonly int AreaId = Shader.PropertyToID("_FlowArea");
        private static readonly int SolidId = Shader.PropertyToID("_FlowSolid");
        private static readonly int StateId = Shader.PropertyToID("_FlowState");
        private static readonly int StepId = Shader.PropertyToID("_FlowStep");
        private static readonly int PullId = Shader.PropertyToID("_FlowPull");
        private static readonly int SplashesId = Shader.PropertyToID("_Splashes");
        private static readonly int[] strides = { 32, 16, 8, 4, 2, 1 };

        private readonly Material material;
        private readonly CommandBuffer commands = new CommandBuffer { name = "Lighting Water" };
        private readonly RenderTexture[] states = new RenderTexture[2];
        private readonly RenderTexture noise;
        private readonly RenderTexture flow;
        private readonly RenderTexture waves;
        private readonly Vector4[] areas = new Vector4[Slots];
        private readonly Vector4[] splashes = new Vector4[MaxSplashes];
        private int nextSplash;

        private struct Slot
        {
            public Vector4 Key; // corner, height, side
            public Vector2 Extent;
            public bool Used;
            public bool Ready;
            public bool Stale;
        }

        private readonly Slot[] slots = new Slot[Slots];
        private int working = -1;
        private int row;
        private int step;
        private Texture2D solid;
        private byte[] cells;
        private NativeArray<OverlapSphereCommand> queries;
        private NativeArray<ColliderHit> hits;
        private JobHandle handle;
        private bool running;

        public LightingWater(Material material)
        {
            this.material = material;
            noise = new RenderTexture(NoiseSize, NoiseSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { name = "iiMenu_WaterNoise", useMipMap = true, autoGenerateMips = false, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
            flow = new RenderTexture(Size * Slots, Size, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "iiMenu_WaterFlow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            waves = new RenderTexture(WaveSize, WaveSize, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "iiMenu_WaterWaves", useMipMap = true, autoGenerateMips = false, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
            material.SetTexture(WavesId, waves);
            material.SetVectorArray(SplashesId, splashes);
        }

        /// <summary>Draws the long waves as they are now. Needed every frame in which water is in view.</summary>
        public void Waves()
        {
            LightingPass.Fill(commands, material, LightingPass.PassWaterWaves, waves);
            commands.GenerateMips(waves);
            Flush();
        }

        /// <summary>Makes the maps again, for when the things standing in the water may have changed.</summary>
        public void Refresh()
        {
            for (int i = 0; i < Slots; i++)
                slots[i].Stale = true;
        }

        public void Splash(float x, float z, float strength)
        {
            splashes[nextSplash] = new Vector4(x, z, Time.time % 3600f, Mathf.Clamp01(strength));
            nextSplash = (nextSplash + 1) % MaxSplashes;
            material.SetVectorArray(SplashesId, splashes);
        }

        /// <summary>Gives each water its place in the flow texture and goes on with the map being made.</summary>
        public void Update(List<Bounds> water, int count, int mask)
        {
            if (count == 0 && working < 0) return;

            if (!noise.IsCreated() || !flow.IsCreated())
            {
                LightingPass.Fill(commands, material, LightingPass.PassWaterNoise, noise);
                commands.GenerateMips(noise);
                commands.SetRenderTarget(flow);
                commands.ClearRenderTarget(false, true, Color.clear);
                Flush();
                Refresh();
                for (int i = 0; i < Slots; i++)
                    slots[i].Ready = false;
            }
            material.SetTexture(NoiseId, noise);
            material.SetTexture(FlowId, flow);

            int seen = 0;
            for (int i = 0; i < Slots; i++)
            {
                areas[i] = new Vector4(0f, 0f, 0f, -1f);
                if (i >= count) continue;
                Vector3 size = water[i].size;
                float side = Mathf.Max(1f, size.x, size.z);
                Vector4 key = new Vector4(water[i].min.x, water[i].min.z, water[i].max.y, side);
                int slot = -1;
                for (int k = 0; k < Slots && slot < 0; k++)
                {
                    if (slots[k].Used && (slots[k].Key - key).sqrMagnitude < 0.01f)
                        slot = k;
                }
                for (int k = 0; k < Slots && slot < 0; k++)
                {
                    if ((seen & (1 << k)) != 0 || k == working || InUse(k, water, count)) continue;
                    slot = k;
                    slots[k] = new Slot { Key = key, Extent = new Vector2(size.x, size.z), Used = true, Stale = true };
                }
                if (slot < 0) continue;
                seen |= 1 << slot;
                if (slots[slot].Ready)
                    areas[i] = new Vector4(key.x, key.y, 1f / side, slot);
                if (slots[slot].Stale && working < 0)
                    Begin(slot);
            }
            material.SetVectorArray(AreaId, areas);

            if (working >= 0)
                Work(mask);
        }

        private bool InUse(int slot, List<Bounds> water, int count)
        {
            if (!slots[slot].Used) return false;
            for (int i = 0; i < count; i++)
            {
                Vector4 key = new Vector4(water[i].min.x, water[i].min.z, water[i].max.y, Mathf.Max(1f, water[i].size.x, water[i].size.z));
                if ((slots[slot].Key - key).sqrMagnitude < 0.01f) return true;
            }
            return false;
        }

        private void Begin(int slot)
        {
            working = slot;
            slots[slot].Stale = false;
            row = 0;
            step = 0;
            cells ??= new byte[Size * Size];
            queries = new NativeArray<OverlapSphereCommand>(Size * RowsPerFrame, Allocator.Persistent);
            hits = new NativeArray<ColliderHit>(Size * RowsPerFrame, Allocator.Persistent);
        }

        private void Work(int mask)
        {
            Slot slot = slots[working];
            float cell = slot.Key.w / Size;
            if (row < Size)
            {
                if (running)
                {
                    if (!handle.IsCompleted) return;
                    handle.Complete();
                    running = false;
                    for (int i = 0; i < hits.Length; i++)
                        cells[row * Size + i] = hits[i].instanceID != 0 ? (byte)255 : (byte)0;
                    row += RowsPerFrame;
                    if (row < Size) return;

                    if (solid == null)
                        solid = new Texture2D(Size, Size, TextureFormat.R8, false, true) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
                    solid.SetPixelData(cells, 0);
                    solid.Apply(false);
                    queries.Dispose();
                    hits.Dispose();
                    return;
                }

                QueryParameters query = new QueryParameters(mask, false, QueryTriggerInteraction.Ignore, false);
                for (int i = 0; i < queries.Length; i++)
                {
                    float x = (i % Size + 0.5f) * cell, z = (row + i / Size + 0.5f) * cell;
                    // Past the end of the water there is nothing to look for, so those look far below the map
                    bool inside = x < slot.Extent.x + cell && z < slot.Extent.y + cell;
                    queries[i] = new OverlapSphereCommand(new Vector3(slot.Key.x + x, inside ? slot.Key.z - 0.02f : -1e5f, slot.Key.y + z), cell * 0.6f, query);
                }
                handle = OverlapSphereCommand.ScheduleBatch(queries, hits, 64, 1);
                running = true;
                return;
            }

            for (int i = 0; i < 2; i++)
            {
                if (states[i] == null)
                    states[i] = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
            }

            int total = strides.Length * StepsPerStride;
            Vector2 pull = slot.Extent.x > slot.Extent.y * 1.3f ? Vector2.right : slot.Extent.y > slot.Extent.x * 1.3f ? Vector2.up : new Vector2(0.92f, 0.38f);
            commands.SetGlobalVector(PullId, pull);
            commands.SetGlobalTexture(SolidId, solid);
            if (step == 0)
                Step(new Vector4(0f, 0f, 0f, cell), states[0]);
            for (int i = 0; i < StepsPerFrame && step < total; i++, step++)
            {
                Step(new Vector4(step < 8 ? 128 >> step : 0f, strides[step / StepsPerStride], 1f, cell), states[1]);
                (states[0], states[1]) = (states[1], states[0]);
            }
            if (step == total)
            {
                commands.SetGlobalTexture(StateId, states[0]);
                commands.SetGlobalVector(StepId, new Vector4(0f, 0f, 2f, cell));
                LightingPass.Fill(commands, material, LightingPass.PassWaterFlow, flow, new Rect(working * Size, 0f, Size, Size));
                slots[working].Ready = true;
                working = -1;
            }
            Flush();
            if (working >= 0) return;

            foreach (RenderTexture state in states)
                state.Release();
        }

        private void Step(Vector4 values, RenderTexture target)
        {
            commands.SetGlobalTexture(StateId, values.z == 0f ? (Texture)Texture2D.blackTexture : states[0]);
            commands.SetGlobalVector(StepId, values);
            LightingPass.Fill(commands, material, LightingPass.PassWaterFlow, target);
        }

        private void Flush()
        {
            Graphics.ExecuteCommandBuffer(commands);
            commands.Clear();
        }

        public void Dispose()
        {
            if (running)
                handle.Complete();
            running = false;
            if (queries.IsCreated) queries.Dispose();
            if (hits.IsCreated) hits.Dispose();
            commands.Release();
            foreach (RenderTexture texture in new[] { noise, flow, waves, states[0], states[1] })
            {
                if (texture == null) continue;
                texture.Release();
                UnityEngine.Object.DestroyImmediate(texture);
            }
            if (solid != null)
                UnityEngine.Object.DestroyImmediate(solid);
        }
    }
}
