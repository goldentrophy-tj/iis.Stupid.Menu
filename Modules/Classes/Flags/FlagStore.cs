/*
 * ii's Stupid Menu  Modules/Classes/Flags/FlagStore.cs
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

using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Flags
{
    /// <summary>A flag design. Own images have a file, and everything else sits in one texture array.</summary>
    public sealed class FlagKind
    {
        public string code = "", name = "", group = "", words = "", file;
        public float aspect = 4f / 3f;
        public Color32 color = new Color32(235, 235, 232, 255);
        public int slice = -1;
        public Texture2DArray picture;
        public bool tried;

        public string Key => file == null ? code : "file:" + Path.GetFileName(file);
    }

    /// <summary>The flags there are, their pictures, and the meshes and material all of them share.</summary>
    public static class FlagStore
    {
        private const string Bundle = "flags-v1";
        private const int Across = 18, Down = 8, LargestPicture = 512;
        public const int LargestFile = 32 * 1024 * 1024;
        private static readonly string[] extensions = { ".png", ".jpg", ".jpeg" };

        public static readonly List<FlagKind> Kinds = new List<FlagKind>();
        public static readonly HashSet<string> Favorites = new HashSet<string>();
        public static FlagKind Chosen { get; private set; } = new FlagKind { code = "white", name = "White" };
        /// <summary>Goes up when the pictures come in, so flags that are already out get theirs.</summary>
        public static int Version { get; private set; }
        public static bool Ready => cloth != null;
        public static bool Failed { get; private set; }

        private static readonly int flags = Shader.PropertyToID("_Flags"), slice = Shader.PropertyToID("_Slice"), tint = Shader.PropertyToID("_Color"), baseColor = Shader.PropertyToID("_BaseColor");
        private static Material cloth, plain;
        private static Texture2DArray sheet;
        private static Mesh clothMesh, poleMesh, topMesh;
        private static bool open, loaded;
        private static string chosenKey = "white";

        public static string Folder => $"{PluginInfo.BaseDirectory}/Flags";
        private static string SavePath => $"{PluginInfo.BaseDirectory}/FlagFavorites.txt";

        public static Material Cloth => cloth != null ? cloth : plain;
        public static Mesh ClothMesh => clothMesh;
        public static Mesh PoleMesh => poleMesh;
        public static Mesh TopMesh => topMesh;

        public static void Open()
        {
            open = true;
            plain = new Material(ToyPlayer.UnlitShader);
            plain.SetFloat("_Cull", 0f);
            BuildMeshes();
            LoadSaved();
            ReadFolder();
            if (ArtStore.HasOwn)
                AddDrawing();
            Choose(Find(chosenKey) ?? Chosen, false);
            RenderPipelineManager.beginCameraRendering += SetStereo;
            string path = AssetBundleLoader.PathFor(Bundle);
            AssetBundleLoader.EnsureServer($"AssetBundles/{Bundle}", null, bundle =>
            {
                Failed = bundle == null;
                if (bundle != null && open && cloth == null)
                    Take(bundle);
            }, validate: bundle => bundle.Contains("Flags") && bundle.Contains("Flag") && bundle.Contains("FlagList"));
        }

        private static void Take(AssetBundle bundle)
        {
            sheet = bundle.LoadAsset<Texture2DArray>("Flags");
            cloth = new Material(bundle.LoadAsset<Shader>("Flag"));
            List<FlagKind> own = Kinds.Where(kind => kind.file != null || kind == ArtStore.Drawn).ToList();
            Kinds.Clear();
            string[] lines = bundle.LoadAsset<TextAsset>("FlagList").text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string[] parts = lines[i].Trim().Split('|');
                if (parts.Length < 6)
                    continue;
                int color = int.Parse(parts[4], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                Kinds.Add(new FlagKind
                {
                    code = parts[0], name = parts[1], group = parts[2], aspect = float.Parse(parts[3], CultureInfo.InvariantCulture), slice = i,
                    color = new Color32((byte)(color >> 16), (byte)(color >> 8), (byte)color, 255), words = (parts[1] + " " + parts[0] + " " + parts[5]).ToLowerInvariant()
                });
            }
            Kinds.AddRange(own);
            Choose(Find(chosenKey) ?? Kinds[0], false);
            Version++;
            FlagMod.Redraw();
        }

        public static void Close()
        {
            open = false;
            RenderPipelineManager.beginCameraRendering -= SetStereo;
            foreach (FlagKind kind in Kinds)
                if (kind.picture != null && kind != ArtStore.Drawn)
                    Object.Destroy(kind.picture);
            Kinds.Clear();
            foreach (Object asset in new Object[] { cloth, plain, clothMesh, poleMesh, topMesh })
                if (asset != null)
                    Object.Destroy(asset);
            cloth = plain = null;
            clothMesh = poleMesh = topMesh = null;
            sheet = null;
            string path = AssetBundleLoader.PathFor(Bundle);
            if (AssetBundleLoader.IsLoaded(path))
                AssetBundleLoader.Unload(path);
        }

        private static void SetStereo(ScriptableRenderContext context, Camera camera)
        {
            if (cloth == null)
                return;
            XRSettings.StereoRenderingMode mode = XRSettings.stereoRenderingMode;
            CoreUtils.SetKeyword(cloth, "IIMENU_STEREO_INSTANCING", camera.stereoEnabled && mode == XRSettings.StereoRenderingMode.SinglePassInstanced);
            CoreUtils.SetKeyword(cloth, "IIMENU_STEREO_MULTIVIEW", camera.stereoEnabled && mode == XRSettings.StereoRenderingMode.SinglePassMultiview);
        }

        public static FlagKind Find(string key)
        {
            foreach (FlagKind kind in Kinds)
                if (kind.Key == key)
                    return kind;
            return null;
        }

        /// <summary>The flag someone else has, or a plain one in its color when this version does not know it.</summary>
        public static FlagKind Theirs(int user, FlagRecord record) =>
            (record.code == ArtStore.Drawn.code ? ArtNet.KindOf(user) : record.code.Length > 0 ? Find(record.code) : null) ?? new FlagKind { code = record.code, aspect = record.aspect, color = record.color };

        public static void Choose(FlagKind kind, bool save = true)
        {
            Chosen = kind;
            if (!save)
                return;
            chosenKey = kind.Key;
            Save();
        }

        public static void Star(FlagKind kind)
        {
            if (!Favorites.Remove(kind.Key))
                Favorites.Add(kind.Key);
            Save();
        }

        private static void Save()
        {
            try { File.WriteAllLines(SavePath, new[] { chosenKey }.Concat(Favorites)); }
            catch (Exception exception) { Logs.LogError($"Could not save the favorite flags: {exception.Message}"); }
        }

        private static void LoadSaved()
        {
            if (loaded)
                return;
            loaded = true;
            try
            {
                if (!File.Exists(SavePath))
                    return;
                string[] lines = File.ReadAllLines(SavePath);
                chosenKey = lines.FirstOrDefault() ?? chosenKey;
                Favorites.UnionWith(lines.Skip(1).Where(line => line.Length > 0));
            }
            catch (Exception exception) { Logs.LogError($"Could not read the favorite flags: {exception.Message}"); }
        }

        #region Own images

        public static void AddDrawing()
        {
            ArtStore.Show();
            if (!Kinds.Contains(ArtStore.Drawn))
                Kinds.Add(ArtStore.Drawn);
        }

        public static void ReadFolder()
        {
            try
            {
                string[] files = Directory.Exists(Folder) ? Directory.GetFiles(Folder).Where(file => extensions.Contains(Path.GetExtension(file).ToLowerInvariant())).OrderBy(file => file).ToArray() : Array.Empty<string>();
                foreach (FlagKind gone in Kinds.Where(kind => kind.file != null && kind != Chosen && !files.Contains(kind.file)).ToArray())
                    Kinds.Remove(gone);
                foreach (string file in files)
                    if (Kinds.All(kind => kind.file != file))
                    {
                        string name = Path.GetFileNameWithoutExtension(file);
                        Kinds.Add(new FlagKind { file = file, name = name, group = "Mine", words = name.ToLowerInvariant() });
                    }
            }
            catch (Exception exception) { Logs.LogError($"Could not read the flags folder: {exception.Message}"); }
        }

        /// <summary>Loads an own image the first time it is shown. True when it did some work, so a page of them can be spread over frames.</summary>
        public static bool LoadOwn(FlagKind kind)
        {
            if (kind.file == null || kind.tried)
                return false;
            kind.tried = true;
            Texture2D full = null, small = null;
            RenderTexture scaled = null, before = RenderTexture.active;
            try
            {
                if (new FileInfo(kind.file).Length > LargestFile)
                    throw new InvalidDataException("the image is too big");
                full = new Texture2D(2, 2);
                if (!full.LoadImage(File.ReadAllBytes(kind.file)))
                    throw new InvalidDataException("it is not an image");
                kind.aspect = Mathf.Clamp(full.width / (float)full.height, 0.4f, 3f);
                float fit = Mathf.Min(1f, LargestPicture / (float)Mathf.Max(full.width, full.height));
                int wide = Mathf.Max(4, Mathf.RoundToInt(full.width * fit)), high = Mathf.Max(4, Mathf.RoundToInt(full.height * fit));
                full.filterMode = FilterMode.Trilinear;
                scaled = RenderTexture.GetTemporary(wide, high, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(full, scaled);
                RenderTexture.active = scaled;
                small = new Texture2D(wide, high, TextureFormat.RGBA32, false);
                small.ReadPixels(new Rect(0f, 0f, wide, high), 0, 0);
                Color32[] pixels = small.GetPixels32();
                kind.color = MainColor(pixels);
                kind.picture = new Texture2DArray(wide, high, 1, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
                kind.picture.SetPixels32(pixels, 0);
                kind.picture.Apply(true, true);
                kind.slice = 0;
            }
            catch (Exception exception) { ToyPlayer.Error($"Could not load {Path.GetFileName(kind.file)}: {exception.Message}"); }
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
            return true;
        }

        /// <summary>The color most of the image has. Strong colors count for more than white, gray and black.</summary>
        public static Color32 MainColor(Color32[] pixels)
        {
            float[] weight = new float[512];
            Vector3[] sum = new Vector3[512];
            int skip = Mathf.Max(1, pixels.Length / 8192), best = -1;
            for (int i = 0; i < pixels.Length; i += skip)
            {
                Color32 pixel = pixels[i];
                if (pixel.a < 128)
                    continue;
                int place = pixel.r >> 5 << 6 | pixel.g >> 5 << 3 | pixel.b >> 5;
                float counts = Mathf.Max(pixel.r, pixel.g, pixel.b) - Mathf.Min(pixel.r, pixel.g, pixel.b) > 60 ? 1f : 0.35f;
                weight[place] += counts;
                sum[place] += new Vector3(pixel.r, pixel.g, pixel.b) * counts;
                if (best < 0 || weight[place] > weight[best])
                    best = place;
            }
            if (best < 0)
                return new Color32(235, 235, 232, 255);
            Vector3 color = sum[best] / weight[best];
            return new Color32((byte)color.x, (byte)color.y, (byte)color.z, 255);
        }

        #endregion

        public static void Paint(MaterialPropertyBlock block, FlagKind kind)
        {
            LoadOwn(kind);
            Texture2DArray picture = kind.picture != null ? kind.picture : sheet;
            bool drawn = picture != null && kind.slice >= 0;
            if (picture != null)
                block.SetTexture(flags, picture);
            block.SetFloat(slice, drawn ? kind.slice : -1f);
            block.SetColor(tint, drawn ? Color.white : (Color)kind.color);
            block.SetColor(baseColor, kind.color);
        }

        private static void BuildMeshes()
        {
            Vector3[] points = new Vector3[(Across + 1) * (Down + 1)];
            Vector2[] uvs = new Vector2[points.Length];
            int[] triangles = new int[Across * Down * 6];
            for (int i = 0; i < points.Length; i++)
            {
                float x = i % (Across + 1) / (float)Across, y = i / (Across + 1) / (float)Down;
                points[i] = new Vector3(x, -y, 0f);
                uvs[i] = new Vector2(x, 1f - y);
            }
            for (int i = 0, next = 0; i < Across * Down; i++)
            {
                int corner = i / Across * (Across + 1) + i % Across;
                foreach (int step in new[] { 0, 1, Across + 1, 1, Across + 2, Across + 1 })
                    triangles[next++] = corner + step;
            }
            clothMesh = new Mesh { name = "iiMenu_FlagCloth", vertices = points, uv = uvs, triangles = triangles };
            Color32 wood = ToyKit.Rgb(132, 88, 52), gold = ToyKit.Rgb(230, 184, 74), iron = ToyKit.Rgb(112, 116, 126);
            poleMesh = new ToyMesh().Tube(Vector3.zero, Vector3.up, 0.0115f, 0.0095f, wood, 10).Tube(Vector3.zero, Vector3.up * 0.07f, 0.004f, 0.0145f, iron, 10).Build();
            topMesh = new ToyMesh().Ball(Vector3.up * 0.018f, Vector3.one * 0.022f, gold, 6, 10).Tube(Vector3.down * 0.012f, Vector3.zero, 0.0135f, 0.0135f, gold, 10).Build();
        }
    }
}
