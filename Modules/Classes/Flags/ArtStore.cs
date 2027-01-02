/*
 * ii's Stupid Menu  Modules/Classes/Flags/ArtStore.cs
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

using iiMenu.Core;
using iiMenu.Libraries.Core;
using iiMenu.Modules.Classes.Toys;
using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Flags
{
    /// <summary>Your drawing for the flag and the cape, the files it is kept in, and how a drawing becomes a picture.</summary>
    public static class ArtStore
    {
        private const string Bundle = "cape-v1";
        // Every pixel is several texels, so the edges stay sharp up close and are still smooth from far away
        private const int Times = 4;

        public static readonly FlagKind Drawn = new FlagKind { code = "drawn", name = "Your Drawing", group = "Mine", words = "your drawing drawn" };
        public static string Folder => $"{FlagStore.Folder}/Drawings";
        private static string NowPath => $"{PluginInfo.BaseDirectory}/FlagDrawing.txt";
        public static bool HasOwn => File.Exists(NowPath);

        private static FlagArt mine;
        private static Material material;
        private static bool wanted;
        /// <summary>Goes up with every change of your drawing.</summary>
        public static int Version { get; private set; }
        public static float ChangedAt { get; private set; } = -99f;

        public static FlagArt Mine
        {
            get
            {
                if (mine == null && !(HasOwn && Read(NowPath, out mine)))
                    mine = FlagArt.Fresh();
                return mine;
            }
        }

        /// <summary>Null until the shader is there.</summary>
        public static Material Material => material;

        public static void Open()
        {
            wanted = true;
            RenderPipelineManager.beginCameraRendering += SetStereo;
            AssetBundleLoader.EnsureServer($"AssetBundles/{Bundle}", null, bundle =>
            {
                if (bundle != null && wanted && material == null)
                    material = new Material(bundle.LoadAsset<Shader>("Cape"));
                else if (bundle == null && wanted)
                    ToyPlayer.Error("Could not load the cape.");
            }, validate: bundle => bundle.Contains("Cape"));
        }

        public static void Close()
        {
            wanted = false;
            RenderPipelineManager.beginCameraRendering -= SetStereo;
            if (material != null)
                Object.Destroy(material);
            material = null;
            string path = AssetBundleLoader.PathFor(Bundle);
            if (AssetBundleLoader.IsLoaded(path))
                AssetBundleLoader.Unload(path);
        }

        private static void SetStereo(ScriptableRenderContext context, Camera camera)
        {
            if (material == null)
                return;
            XRSettings.StereoRenderingMode mode = XRSettings.stereoRenderingMode;
            CoreUtils.SetKeyword(material, "IIMENU_STEREO_INSTANCING", camera.stereoEnabled && mode == XRSettings.StereoRenderingMode.SinglePassInstanced);
            CoreUtils.SetKeyword(material, "IIMENU_STEREO_MULTIVIEW", camera.stereoEnabled && mode == XRSettings.StereoRenderingMode.SinglePassMultiview);
        }

        /// <summary>The picture of your drawing, for as long as a flag or a cape needs it.</summary>
        public static void Show()
        {
            if (Drawn.picture == null)
                Paint(Drawn, Mine);
        }

        public static void Free()
        {
            if (Drawn.picture != null)
                Object.Destroy(Drawn.picture);
            Drawn.picture = null;
            Drawn.slice = -1;
        }

        public static void Set(FlagArt art)
        {
            mine = art;
            Changed();
        }

        public static void Changed()
        {
            Version++;
            ChangedAt = Time.unscaledTime;
            if (Drawn.picture == null)
                return;
            Paint(Drawn, mine);
            FlagMod.RedrawMine();
        }

        public static void Paint(FlagKind kind, FlagArt art)
        {
            int wide = art.Wide, high = art.High;
            Color32[] cells = new Color32[FlagArt.Cells];
            for (int i = 0; i < cells.Length; i++)
                if (art.cells[i] > 0)
                    cells[i] = ToColor(art.palette[art.cells[i] - 1]);
            kind.color = FlagStore.MainColor(cells);
            kind.aspect = wide / (float)high;
            kind.slice = 0;

            Color32 hole = kind.color;
            hole.a = 0;
            Color32[] pixels = new Color32[cells.Length * Times * Times];
            for (int i = 0; i < pixels.Length; i++)
            {
                int x = i % (wide * Times) / Times, y = high - 1 - i / (wide * Times) / Times;
                Color32 color = cells[y * wide + x];
                pixels[i] = color.a == 0 ? hole : color;
            }
            if (kind.picture != null && kind.picture.width != wide * Times)
            {
                Object.Destroy(kind.picture);
                kind.picture = null;
            }
            if (kind.picture == null)
                kind.picture = new Texture2DArray(wide * Times, high * Times, 1, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            kind.picture.SetPixels32(pixels, 0);
            kind.picture.Apply(true);
        }

        public static Color32 ToColor(int color) => new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, 255);

        #region Files

        public static bool Read(string path, out FlagArt art)
        {
            art = null;
            try
            {
                if (new FileInfo(path).Length <= FlagArt.Longest * 2 && FlagArt.Decode(File.ReadAllText(path).Trim(), out art, out _))
                    return true;
                Logs.LogError($"{Path.GetFileName(path)} is not a flag drawing.");
            }
            catch (Exception exception) { Logs.LogError($"Could not read a flag drawing: {exception.Message}"); }
            return false;
        }

        public static bool Write(string path, FlagArt art)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, art.Encode(0, out _));
                return true;
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not save a flag drawing: {exception.Message}");
                return false;
            }
        }

        public static void Keep() => Write(NowPath, Mine);

        /// <summary>Cuts an image to the shape of a flag or a cape and makes it small.</summary>
        public static bool Import(string path, out FlagArt art)
        {
            art = null;
            Texture2D full = null, small = null;
            RenderTexture scaled = null, before = RenderTexture.active;
            try
            {
                if (new FileInfo(path).Length > FlagStore.LargestFile)
                    throw new InvalidDataException("the image is too big");
                full = new Texture2D(2, 2) { filterMode = FilterMode.Trilinear };
                if (!full.LoadImage(File.ReadAllBytes(path)))
                    throw new InvalidDataException("it is not an image");
                bool tall = full.height > full.width;
                int wide = tall ? 48 : 64, high = tall ? 64 : 48;
                if (full.width <= 64 && full.height <= 64)
                    full.filterMode = FilterMode.Point;
                float fit = Mathf.Min(full.width / (float)wide, full.height / (float)high);
                Vector2 part = new Vector2(wide * fit / full.width, high * fit / full.height);
                scaled = RenderTexture.GetTemporary(wide, high, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(full, scaled, part, (Vector2.one - part) * 0.5f);
                RenderTexture.active = scaled;
                small = new Texture2D(wide, high, TextureFormat.RGBA32, false);
                small.ReadPixels(new Rect(0f, 0f, wide, high), 0, 0);
                Color32[] pixels = small.GetPixels32();
                int[] colors = new int[FlagArt.Cells];
                for (int i = 0; i < colors.Length; i++)
                {
                    Color32 pixel = pixels[(high - 1 - i / wide) * wide + i % wide];
                    colors[i] = pixel.a < 128 ? -1 : pixel.r << 16 | pixel.g << 8 | pixel.b;
                }
                art = FlagArt.From(colors, tall);
                return true;
            }
            catch (Exception exception) { ToyPlayer.Error($"Could not load {Path.GetFileName(path)}: {exception.Message}"); }
            finally
            {
                RenderTexture.active = before;
                if (scaled != null)
                    RenderTexture.ReleaseTemporary(scaled);
                if (full != null)
                    Object.Destroy(full);
                if (small != null)
                    Object.Destroy(small);
            }
            return false;
        }

        #endregion
    }
}
