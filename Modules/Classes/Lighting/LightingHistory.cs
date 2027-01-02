/*
 * ii's Stupid Menu  Modules/Classes/Lighting/LightingHistory.cs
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
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace iiMenu.Modules.Classes.Lighting
{
    /// <summary>
    /// Keeps the last result of the slow effects of one camera, and decides which of them get drawn again this frame.
    /// They take turns, so no frame has to draw all of them.
    /// </summary>
    public sealed class LightingHistory : IDisposable
    {
        public const int Occlusion = 0, Bounce = 1, Volume = 2, Count = 3;
        public const int VolumeDepth = 3;
        public const int Picture = 4;

        private static readonly int textureId = Shader.PropertyToID("_ReuseTex");
        private static readonly int depthId = Shader.PropertyToID("_ReuseDepth");
        private static readonly int nowId = Shader.PropertyToID("_ReuseNow");
        private static readonly int thenId = Shader.PropertyToID("_ReuseThen");
        private static readonly int sizeId = Shader.PropertyToID("_ReuseSize");

        private readonly RTHandle[] textures = new RTHandle[Count + 2];
        private readonly Matrix4x4[][] views = { new Matrix4x4[2], new Matrix4x4[2], new Matrix4x4[2] };
        private readonly Matrix4x4[] now = new Matrix4x4[2];
        private readonly int[] drawn = { -1, -1, -1 };
        private readonly bool[] fresh = new bool[Count];
        private Vector3 eye;
        private int frame;
        private int pictureFrame = -1;
        private float delta;

        public int LastFrame { get; private set; } = -1;

        public RTHandle this[int texture] => textures[texture];

        public bool Fresh(int effect) => fresh[effect];

        public void Allocate(int texture, RenderTextureDescriptor descriptor, Vector2Int size, GraphicsFormat format)
        {
            descriptor.width = size.x;
            descriptor.height = size.y;
            descriptor.graphicsFormat = format;
            if (RenderingUtils.ReAllocateHandleIfNeeded(ref textures[texture], descriptor, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "iiMenu_LightingHistory" + texture))
            {
                if (texture == Picture) pictureFrame = -1;
                else drawn[Mathf.Min(texture, Volume)] = -1;
            }
        }

        /// <summary>Whether the whole last picture is there and recent. The new one has to be stored in this frame.</summary>
        public bool KeepPicture()
        {
            bool recent = pictureFrame >= 0 && Time.frameCount <= pictureFrame + 1;
            pictureFrame = LastFrame = Time.frameCount;
            return recent;
        }

        /// <summary>Chooses what to draw this frame. The matrices are world to clip, without the flip for render textures.</summary>
        public void Pick(UniversalCameraData camera, bool stereo, float rate, bool occlusion, bool volume, bool bounce)
        {
            for (int i = 0; i < 2; i++)
                now[i] = camera.GetProjectionMatrix(stereo ? i : 0) * camera.GetViewMatrix(stereo ? i : 0);

            // After a teleport or a break there is nothing left worth moving
            Vector3 position = camera.GetViewMatrix().inverse.GetColumn(3);
            bool cut = Time.frameCount > LastFrame + 1 || (position - eye).sqrMagnitude > 1f;
            eye = position;
            LastFrame = Time.frameCount;
            frame++;

            float elapsed = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.1f);
            delta = cut ? elapsed : Mathf.Lerp(delta, elapsed, 0.05f);
            int every = Mathf.Max(1, Mathf.RoundToInt(1f / (rate * delta)));

            fresh[Occlusion] = occlusion;
            fresh[Volume] = volume;
            fresh[Bounce] = bounce;
            int used = 0;
            for (int i = 0; i < Count; i++)
            {
                if (!fresh[i])
                {
                    drawn[i] = -1;
                    continue;
                }
                used++;
                fresh[i] = cut || every == 1 || drawn[i] < 0;
            }

            for (int budget = (used + every - 1) / every; budget > 0; budget--)
            {
                int oldest = -1;
                for (int i = 0; i < Count; i++)
                {
                    if (drawn[i] >= 0 && !fresh[i] && frame - drawn[i] >= every && (oldest < 0 || drawn[i] < drawn[oldest]))
                        oldest = i;
                }
                if (oldest < 0) break;
                fresh[oldest] = true;
            }

            for (int i = 0; i < Count; i++)
            {
                if (!fresh[i]) continue;
                drawn[i] = frame;
                now.CopyTo(views[i], 0);
            }
        }

        /// <summary>Gives the shader what it needs to move the last result of an effect to the current view.</summary>
        public void Bind(CommandBuffer cmd, int effect)
        {
            RenderTexture texture = textures[effect].rt;
            cmd.SetGlobalTexture(textureId, texture);
            if (effect == Volume)
                cmd.SetGlobalTexture(depthId, textures[VolumeDepth]);
            cmd.SetGlobalMatrixArray(nowId, now);
            cmd.SetGlobalMatrixArray(thenId, views[effect]);
            cmd.SetGlobalVector(sizeId, new Vector4(1f / texture.width, 1f / texture.height, texture.width, texture.height));
        }

        public void Dispose()
        {
            for (int i = 0; i < textures.Length; i++)
            {
                textures[i]?.Release();
                textures[i] = null;
            }
        }
    }
}
