/*
 * ii's Stupid Menu  Modules/Classes/Scenery/SceneryFiles.cs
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

using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace iiMenu.Modules.Classes.Scenery
{
    /// <summary>The small file with the compute shader for moving leaves, round photos and light paintings. It is only loaded once one of them is used.</summary>
    public static class SceneryFiles
    {
        private const string File = "AssetBundles/scenery-v1";
        private static ComputeShader shader;
        private static byte[] plants;

        public static ComputeShader Shader => shader;
        /// <summary>A byte for the kind and 8x8 colors for every plant texture.</summary>
        public static byte[] Plants => plants;

        /// <summary>A tiny 8x8 copy of every texture in an atlas, or null when it can't be made.</summary>
        public const int PrintSize = 64;
        public static void Print(Texture2DArray atlas, Action<uint[]> done)
        {
            int mip = Mathf.RoundToInt(Mathf.Log(atlas.width / 8f, 2f));
            if (atlas.width != atlas.height || mip < 0 || mip >= atlas.mipmapCount)
            {
                done(null);
                return;
            }
            int kernel = shader.FindKernel("Prints");
            GraphicsBuffer buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, atlas.depth * PrintSize, 4);
            shader.SetTexture(kernel, "_Atlas", atlas);
            shader.SetBuffer(kernel, "_Prints", buffer);
            shader.SetInt("_Mip", mip);
            shader.SetInt("_Layers", atlas.depth);
            shader.Dispatch(kernel, 1, 1, atlas.depth);
            AsyncGPUReadback.Request(buffer, request =>
            {
                uint[] prints = request.hasError ? null : request.GetData<uint>().ToArray();
                buffer.Dispose();
                done(prints);
            });
        }

        public static void Load(string name, Action ready)
        {
            if (shader != null)
            {
                ready();
                return;
            }
            string path = iiMenu.Libraries.Core.Assets.ServerFile(File);
            AssetBundleLoader.Forget(path);
            AssetBundleLoader.EnsureServer(File, null, bundle =>
            {
                if (bundle == null || !SystemInfo.supportsComputeShaders)
                {
                    Notifications.SendFormat("red", "ERROR", $"{name} could not load its files. Try again later.");
                    return;
                }
                shader = bundle.LoadAsset<ComputeShader>("Scenery");
                plants = bundle.LoadAsset<TextAsset>("Plants").bytes;
                ready();
            }, validate: bundle => bundle.Contains("Scenery") && bundle.Contains("Plants"));
        }
    }
}
