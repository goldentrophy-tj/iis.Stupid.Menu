/*
 * ii's Stupid Menu  Frontend/Resources/Fonts.cs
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

using iiMenu.Core;
using iiMenu.Libraries.Core;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine.TextCore.LowLevel;
using UnityEngine;
using static iiMenu.Libraries.Core.Assets;
using static iiMenu.Modules.Categories.Settings;

namespace iiMenu.Frontend.Resources
{
    public static class Fonts
    {
        public static void Apply(GameObject root)
        {
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                text.font = activeFont;
                text.fontSharedMaterial = text.font.material;
                text.fontStyle = activeFontStyle;
                text.extraPadding = true;
                text.UpdateMeshPadding();
                text.SetAllDirty();
            }
        }

        public static TMP_FontAsset activeFont = LiberationSans;
        public static FontStyles activeFontStyle = FontStyles.Italic;

        public static TMP_FontAsset AgencyFB => LoadFont("Agency");
        public static TMP_FontAsset FreeSans => LoadFont("FreeSans");
        public static TMP_FontAsset Candara => LoadFont("Candara");
        public static TMP_FontAsset Comfortaa => LoadFont("Comfortaa");
        public static TMP_FontAsset TF2Build => LoadFont("TF2Build");
        public static TMP_FontAsset ComicSans => LoadFont("ComicSans");
        public static TMP_FontAsset CascadiaMono => LoadFont("CascadiaMono");
        public static TMP_FontAsset Anton => LoadFont("Anton");
        public static TMP_FontAsset Minecraft => LoadFont("Minecraft");
        public static TMP_FontAsset MSGothic => LoadFont("MSGothic");
        public static TMP_FontAsset OpenDyslexic => LoadFont("OpenDyslexic");
        public static TMP_FontAsset SimSun => LoadFont("SimSun");
        public static TMP_FontAsset Taiko => LoadFont("Taiko");
        public static TMP_FontAsset JetBrainsMonoMedium => LoadFont("JetBrainsMono-Medium SDF");
        public static TMP_FontAsset JetBrainsMonoExtraBold => LoadFont("JetBrainsMono-ExtraBold SDF");
        public static TMP_FontAsset JetBrainsMonoLight => LoadFont("JetBrainsMono-Light SDF");
        public static TMP_FontAsset OrientalChicken => LoadFont("Oriental Chicken SDF");
        public static TMP_FontAsset DiloWorld => LoadFont("DiloWorld SDF");
        public static TMP_FontAsset BartKey => LoadFont("bartkey-8m0ya SDF");
        public static TMP_FontAsset Terminal => LoadFont("Terminal");
        public static TMP_FontAsset Utopium => LoadFont("Utopium");
        public static TMP_FontAsset DejaVuSans => LoadFont("DejaVuSans");
        public static TMP_FontAsset ProggyClean => LoadFont("ProggyClean SDF");
        public static TMP_FontAsset LiberationSans = UnityEngine.Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

        public static int fontCycle;

        public static TMP_FontAsset GetFont(int index) => index switch
        {
            0 => AgencyFB,
            1 => FreeSans,
            2 => DejaVuSans,
            3 => Utopium,
            4 => ComicSans,
            5 => CascadiaMono,
            6 => Candara,
            7 => MSGothic,
            8 => Anton,
            9 => SimSun,
            10 => Minecraft,
            11 => Terminal,
            12 => OpenDyslexic,
            13 => Taiko,
            14 => LiberationSans,
            15 => JetBrainsMonoMedium ?? CascadiaMono,
            16 => JetBrainsMonoExtraBold ?? CascadiaMono,
            17 => JetBrainsMonoLight ?? CascadiaMono,
            18 => OrientalChicken ?? Taiko,
            19 => DiloWorld ?? AgencyFB,
            20 => BartKey ?? AgencyFB,
            21 => Comfortaa ?? AgencyFB,
            22 => TF2Build ?? AgencyFB,
            23 => ProggyClean ?? LiberationSans,
            _ => GetSystemFont(index - BuiltInCount)
        };

        public static int BuiltInCount => BuiltInNames.Length;

        private static readonly string[] BuiltInNames =
        {
            "Agency FB", "FreeSans", "DejaVu Sans", "Utopium", "Comic Sans", "Cascadia Mono", "Candara", "MS Gothic", "Anton", "SimSun",
            "Minecraft", "Terminal", "OpenDyslexic", "Taiko", "Liberation Sans", "JetBrains Mono Medium", "JetBrains Mono ExtraBold",
            "JetBrains Mono Light", "Oriental Chicken", "DiloWorld", "BartKey", "Comfortaa", "TF2 Build", "ProggyClean"
        };

        private static List<(string name, string path)> systemFonts;
        private static readonly Dictionary<int, TMP_FontAsset> systemFontAssets = new Dictionary<int, TMP_FontAsset>();
        private static readonly HashSet<int> failedSystemFonts = new HashSet<int>();

        private static ushort Be16(BinaryReader r) { byte[] b = r.ReadBytes(2); return (ushort)((b[0] << 8) | b[1]); }
        private static uint Be32(BinaryReader r) { byte[] b = r.ReadBytes(4); return (uint)((b[0] << 24) | (b[1] << 16) | (b[2] << 8) | b[3]); }

        private static string ReadFontName(string path)
        {
            string fallback = Path.GetFileNameWithoutExtension(path);
            try
            {
                using FileStream stream = File.OpenRead(path);
                using BinaryReader reader = new BinaryReader(stream);

                if (Encoding.ASCII.GetString(reader.ReadBytes(4)) == "ttcf")
                {
                    stream.Position = 12;
                    stream.Position = Be32(reader);
                }
                else
                    stream.Position = 0;

                stream.Position += 4;
                int tables = Be16(reader);
                stream.Position += 6;

                long nameTable = -1;
                for (int i = 0; i < tables; i++)
                {
                    string tag = Encoding.ASCII.GetString(reader.ReadBytes(4));
                    stream.Position += 4;
                    uint offset = Be32(reader);
                    stream.Position += 4;
                    if (tag == "name")
                    {
                        nameTable = offset;
                        break;
                    }
                }
                if (nameTable < 0)
                    return fallback;

                stream.Position = nameTable + 2;
                int count = Be16(reader);
                int stringOffset = Be16(reader);

                string best = null;
                int bestScore = 0;
                for (int i = 0; i < count; i++)
                {
                    ushort platform = Be16(reader), encoding = Be16(reader), language = Be16(reader), nameId = Be16(reader), length = Be16(reader), offset = Be16(reader);
                    if (nameId != 4 || (platform != 3 && platform != 1))
                        continue;

                    int score = platform == 3 ? (language == 0x409 ? 3 : 2) : 1;
                    if (score <= bestScore)
                        continue;

                    long resume = stream.Position;
                    stream.Position = nameTable + stringOffset + offset;
                    byte[] raw = reader.ReadBytes(length);
                    best = platform == 3 ? Encoding.BigEndianUnicode.GetString(raw) : Encoding.ASCII.GetString(raw);
                    bestScore = score;
                    stream.Position = resume;
                }

                return string.IsNullOrWhiteSpace(best) ? fallback : best.Trim();
            }
            catch
            {
                return fallback;
            }
        }

        private static void ScanFontDirectory(string directory, Dictionary<string, string> found)
        {
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                return;

            string[] paths = Directory.GetFiles(directory).Where(path =>
            {
                string extension = Path.GetExtension(path).ToLowerInvariant();
                return extension == ".ttf" || extension == ".otf" || extension == ".ttc";
            }).ToArray();

            string[] names = new string[paths.Length];
            Parallel.For(0, paths.Length, i => names[i] = ReadFontName(paths[i]));

            for (int i = 0; i < paths.Length; i++)
                if (!found.ContainsKey(names[i]))
                    found.Add(names[i], paths[i]);
        }

        public static List<(string name, string path)> SystemFonts
        {
            get
            {
                if (systemFonts != null)
                    return systemFonts;

                systemFonts = new List<(string, string)>();
                try
                {
                    Dictionary<string, string> found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    ScanFontDirectory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts"), found);
                    ScanFontDirectory(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), found);

                    systemFonts.AddRange(found.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase).Select(x => (x.Key, x.Value)));
                }
                catch (Exception e)
                {
                    Logs.Log($"Could not list system fonts: {e.Message}");
                }
                return systemFonts;
            }
        }

        public static int MaxFontIndex => BuiltInCount - 1 + SystemFonts.Count;

        public static string GetFontName(int index)
        {
            if (index >= 0 && index < BuiltInCount)
                return BuiltInNames[index];

            int system = index - BuiltInCount;
            return system >= 0 && system < SystemFonts.Count ? SystemFonts[system].name : index.ToString();
        }

        public static TMP_FontAsset GetSystemFont(int systemIndex)
        {
            if (systemIndex < 0 || systemIndex >= SystemFonts.Count || failedSystemFonts.Contains(systemIndex))
                return null;

            if (systemFontAssets.TryGetValue(systemIndex, out TMP_FontAsset cached) && cached != null)
                return cached;

            (string name, string path) = SystemFonts[systemIndex];
            try
            {
                TMP_FontAsset asset;
                try
                {
                    asset = TMP_FontAsset.CreateFontAsset(path, 0, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024);
                }
                catch (Exception pathError)
                {
                    Logs.Log($"Path load failed for {name}, trying the font object: {pathError}");
                    asset = TMP_FontAsset.CreateFontAsset(new Font(path));
                }
                if (asset == null)
                    throw new InvalidOperationException("the game could not build a font from it");

                asset.name = name;
                asset.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
                if (LiberationSans != null && asset != LiberationSans && !asset.fallbackFontAssetTable.Contains(LiberationSans))
                    asset.fallbackFontAssetTable.Add(LiberationSans);

                systemFontAssets[systemIndex] = asset;
                return asset;
            }
            catch (Exception e)
            {
                failedSystemFonts.Add(systemIndex);
                Logs.Log($"Could not load system font {name}: {e}");
                return null;
            }
        }

        public static bool pixelFonts;

        public static void ApplyPixelFilter()
        {
            FilterMode mode = pixelFonts ? FilterMode.Point : FilterMode.Bilinear;

            try
            {
                if (activeFont == null)
                    return;

                if (activeFont.atlasTextures != null)
                    foreach (Texture2D atlas in activeFont.atlasTextures)
                        if (atlas != null)
                            atlas.filterMode = mode;

                if (activeFont.atlasTexture != null)
                    activeFont.atlasTexture.filterMode = mode;
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        public static void SetPixelFonts(bool value)
        {
            pixelFonts = value;
            ApplyPixelFilter();
        }

        public static void ApplyFontType(int index)
        {
            fontCycle = index;

            TMP_FontAsset font = GetFont(index);
            if (font == null && index < BuiltInCount)
                font = AgencyFB;
            if (font != null)
                activeFont = font;

            ApplyPixelFilter();

            if (Frontend.Settings.menu != null) Apply(Frontend.Settings.menu);
            if (Keyboard.VRKeyboard != null) Apply(Keyboard.VRKeyboard);
        }
        public static FontStyles GetFontStyle(int index) => index switch
        {
            0 => FontStyles.Normal,
            1 => FontStyles.Bold,
            2 => FontStyles.Italic,
            3 => FontStyles.Bold | FontStyles.Italic,
            _ => FontStyles.Normal
        };

        public static void ApplyFontStyleType(int index)
        {
            fontStyleType = index;
            activeFontStyle = GetFontStyle(index);
        }

        [RunOnLaunch(LaunchPriority.Fonts)]
        public static void Initialize()
        {
            ApplyFontType(0);
        }

        private static readonly Dictionary<string, TMP_FontAsset> loadedFonts = new Dictionary<string, TMP_FontAsset>();

        private const string BundleName = "menufonts-v1";
        private const float BundleRetrySeconds = 300f;
        private static AssetBundle fontBundle;
        private static float bundleRetryAt;

        private static bool LoadFontBundle()
        {
            if (fontBundle != null)
                return true;
            if (Time.time < bundleRetryAt)
                return false;

            bundleRetryAt = float.MaxValue;
            bool downloaded = false;
            AssetBundleLoader.Ensure($"{PluginInfo.ServerResourcePath}/AssetBundles/{BundleName}", AssetBundleLoader.PathFor(BundleName), null, bundle =>
            {
                fontBundle = bundle;
                if (bundle == null)
                    bundleRetryAt = Time.time + BundleRetrySeconds;
                else if (downloaded)
                {
                    if (activeFont == AgencyFB)
                        ApplyFontType(fontCycle);
                    Frontend.Core.ReloadMenu();
                }
            }, validate: bundle => bundle.Contains("Anton") && bundle.Contains("DejaVuSans"));
            downloaded = true;
            return fontBundle != null;
        }

        private static TMP_FontAsset LoadFont(string assetName)
        {
            if (loadedFonts.TryGetValue(assetName, out TMP_FontAsset font) && font is object)
                return font;

            if (assetName == "Agency" || assetName == "Candara")
                font = LoadAsset<TMP_FontAsset>(assetName);
            else if (LoadFontBundle())
                font = fontBundle.LoadAsset<TMP_FontAsset>(assetName);
            else
                return null;
            font?.fallbackFontAssetTable.Add(LiberationSans);
            return loadedFonts[assetName] = font;
        }
    }
}
