/*
 * ii's Stupid Menu  Modules/Classes/ForumEmojis.cs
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

using HarmonyLib;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;
using Valve.Newtonsoft.Json.Linq;
using static iiMenu.Libraries.Core.Assets;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes
{
    /// <summary>Old forum emojis for friend chat. Messages keep their text codes everywhere, only Draw turns them into sprite tags.</summary>
    public static class ForumEmojis
    {
        public sealed class Emoji
        {
            public string Name, Code, Tag;
            internal float Size;

            /// <summary>The picture at one line high with a short version of the code under it.</summary>
            public string Tile =>
                FormattableString.Invariant($"<size={100f / Size:0}%>{Tag}</size>\n<size=50%><noparse>{(Code.Length > 12 ? Code.Substring(0, 10) + "..." : Code)}</noparse></size>");
            internal string[] Codes;
            internal int Sheet, Fps;
            internal int[][] Frames;
        }

        public sealed class Pack
        {
            public string Name;
            public List<Emoji> Emojis = new List<Emoji>();
        }

        private sealed class Table
        {
            public int Version;
            public string[] Sheets;
            public List<Pack> Packs = new List<Pack>();
        }

        private const int MaxSprites = 20, MaxDrawn = 600, MaxName = 48, MaxRecent = 20;
        private const string RecentKey = "iiMenu_RecentEmojis";

        public static List<Pack> Packs = new List<Pack>();
        public static bool Loaded { get; private set; }
        public static bool Loading { get; private set; }

        private static readonly Dictionary<string, Emoji> names = new Dictionary<string, Emoji>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Emoji> classics = new Dictionary<string, Emoji>();
        private static int longestClassic;

        #region Loading
        private static Action waiting;
        private static float retryAt;

        /// <summary>Starts the download the first time it is called. The action runs when it is over, also when it failed.</summary>
        public static void Load(Action done = null)
        {
            if (Loaded || (!Loading && Time.time < retryAt)) return;

            waiting += done;
            if (Loading) return;

            Loading = true;
            Coroutines.instance.StartCoroutine(LoadAll());
        }

        private static IEnumerator LoadAll()
        {
            const string folder = "Images/Emojis";
            string cached = ServerFile($"{folder}/emojis.json");
            string fresh = cached + ".new";

            yield return DownloadToFile(ServerUrl($"{folder}/emojis.json"), fresh, "emojis.json", 15);

            Task<Table> reading = Task.Run(() => ReadFresh(fresh, cached) ?? ReadTable(cached));
            while (!reading.IsCompleted)
                yield return null;

            Table table = reading.Result;
            if (table != null)
            {
                string query = $"?v={table.Version}";
                string SheetUrl(string sheet) => ServerUrl($"{folder}/{sheet}") + query;
                Texture2D[] textures = new Texture2D[table.Sheets.Length];
                for (int i = 0; i < textures.Length; i++)
                {
                    textures[i] = LoadServerTexture($"{folder}/{table.Sheets[i]}", query);
                    yield return null;
                }

                ILookup<int, Emoji> bySheet = table.Packs.SelectMany(pack => pack.Emojis).ToLookup(emoji => emoji.Sheet);
                List<TMP_SpriteAsset> assets = new List<TMP_SpriteAsset>();
                float giveUp = Time.time + 25f;
                for (int i = 0; i < textures.Length; i++)
                {
                    while (!IsTextureReady(SheetUrl(table.Sheets[i])) && Time.time < giveUp)
                        yield return null;

                    if (!IsTextureReady(SheetUrl(table.Sheets[i]))) continue;

                    try { assets.Add(BuildSheet(textures[i], bySheet[i])); }
                    catch (Exception e) { Logs.LogError($"Could not build emoji sheet {i}: {e}"); }
                    yield return null;
                }

                try
                {
                    if (assets.Count > 0)
                        Install(table, assets);
                }
                catch (Exception e) { Logs.LogError($"Could not install the emojis: {e}"); }
            }

            Loading = false;
            if (!Loaded)
                retryAt = Time.time + 30f;

            Action done = waiting;
            waiting = null;
            try { done?.Invoke(); }
            catch (Exception e) { Logs.LogError($"Could not refresh the chat: {e}"); }
        }

        private static Table ReadFresh(string fresh, string cached)
        {
            Table table = ReadTable(fresh);
            try
            {
                if (table != null)
                {
                    // Before the list, so a crash in between cannot pair a new list with old sheets
                    if (ReadTable(cached)?.Version != table.Version)
                        foreach (string sheet in table.Sheets)
                            File.Delete($"{Path.GetDirectoryName(cached)}/{sheet}");
                    File.Copy(fresh, cached, true);
                }
                File.Delete(fresh);
            }
            catch (Exception e) { Logs.LogWarning($"Could not store the emoji list: {e.Message}"); }

            return table;
        }

        private static Table ReadTable(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;

                JObject root = JObject.Parse(File.ReadAllText(path));
                Table table = new Table { Version = (int)root["version"], Sheets = root["sheets"].ToObject<string[]>() };
                if (table.Sheets.Any(sheet => sheet != Path.GetFileName(sheet))) return null;

                foreach (JToken source in root["packs"])
                {
                    Pack pack = new Pack { Name = (string)source["name"] };
                    foreach (JToken item in source["emojis"])
                    {
                        string name = (string)item["n"];
                        int[][] frames = item["f"]?.ToObject<int[][]>();
                        if (string.IsNullOrEmpty(name) || name.Length > MaxName || name.Any(c => char.IsWhiteSpace(c) || c == ':' || c == '<' || c == '>')) continue;
                        if (frames == null || frames.Length == 0 || frames.Any(frame => frame.Length != 4)) continue;

                        pack.Emojis.Add(new Emoji
                        {
                            Name = name,
                            Codes = item["c"]?.ToObject<string[]>() ?? Array.Empty<string>(),
                            Sheet = (int)item["s"],
                            Fps = Mathf.Clamp((int?)item["fps"] ?? 10, 1, 60),
                            Frames = frames
                        });
                    }

                    table.Packs.Add(pack);
                }

                return table;
            }
            catch (Exception e)
            {
                Logs.LogError($"Could not read {path}: {e.Message}");
                return null;
            }
        }

        private static TMP_SpriteAsset BuildSheet(Texture2D texture, IEnumerable<Emoji> emojis)
        {
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;

            TMP_SpriteAsset asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            asset.name = "iiMenu_" + texture.name + "Emojis";
            asset.spriteSheet = texture;
            asset.material = new Material(GameObj.FindShader("TextMeshPro/Sprite")) { mainTexture = texture };
            asset.spriteInfoList = new List<TMP_Sprite>();
            Traverse.Create(asset).Field("m_Version").SetValue("1.1.0");

            foreach (Emoji emoji in emojis)
            {
                if (emoji.Frames.Any(f => f[2] <= 0 || f[3] <= 0 || f[0] < 0 || f[1] < 0 || f[0] + f[2] > texture.width || f[1] + f[3] > texture.height)) continue;

                int first = asset.spriteCharacterTable.Count;

                // TMP makes every sprite as high as the font, so small smileys fit the line and bigger pictures get up to 1.6 lines
                float size = Mathf.Clamp(emoji.Frames.Max(f => f[3]) / 20f, 0.8f, 1.6f);
                foreach (int[] f in emoji.Frames)
                {
                    uint index = (uint)asset.spriteGlyphTable.Count;
                    TMP_SpriteGlyph glyph = new TMP_SpriteGlyph
                    {
                        index = index,
                        metrics = new GlyphMetrics(f[2], f[3], f[2] * 0.05f, f[3] * (0.5f + 0.37f / size), f[2] * 1.1f),
                        glyphRect = new GlyphRect(f[0], texture.height - f[1] - f[3], f[2], f[3]),
                        scale = 1f
                    };
                    asset.spriteGlyphTable.Add(glyph);
                    asset.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xFFFE, glyph) { name = $"e{spriteCount++}", scale = size, glyphIndex = index });
                }

                emoji.Size = size;
                emoji.Tag = $"<sprite name=\"{asset.spriteCharacterTable[first].name}\"" + (emoji.Frames.Length > 1 ? $" anim=\"{first},{first + emoji.Frames.Length - 1},{emoji.Fps}\">" : ">");
            }

            asset.UpdateLookupTables();
            texture.Apply(false, true);
            return asset;
        }

        private static int spriteCount;

        private static void Install(Table table, List<TMP_SpriteAsset> assets)
        {
            Packs = table.Packs;
            foreach (Pack pack in Packs)
                pack.Emojis.RemoveAll(emoji => emoji.Tag == null || !names.TryAdd(emoji.Name, emoji));
            Packs.RemoveAll(pack => pack.Emojis.Count == 0);

            foreach (Emoji emoji in Packs.SelectMany(pack => pack.Emojis))
            {
                foreach (string code in emoji.Codes)
                {
                    // Plain words and numbers are left out, or normal sentences would turn into pictures
                    if (string.IsNullOrEmpty(code) || code.Length > MaxName || code.Any(char.IsWhiteSpace) || code.All(c => char.IsDigit(c) || char.IsLower(c))) continue;

                    bool added = IsNamed(code) ? names.TryAdd(code.Trim(':'), emoji) : classics.TryAdd(code, emoji);
                    if (added && emoji.Code == null)
                        emoji.Code = code;
                }

                emoji.Code ??= $":{emoji.Name}:";
            }

            longestClassic = classics.Count == 0 ? 0 : classics.Keys.Max(code => code.Length);

            Frontend.Core.ButtonSpriteSheet.fallbackSpriteAssets = assets;
            if (Notifications.notificationText != null)
                Notifications.notificationText.spriteAsset = ThroughWalls(Frontend.Core.ButtonSpriteSheet, assets);

            Loaded = true;
        }

        // Notifications are drawn on top of the world, so their pictures need materials that do the same
        private static TMP_SpriteAsset ThroughWalls(TMP_SpriteAsset source, List<TMP_SpriteAsset> fallbacks)
        {
            TMP_SpriteAsset copy = Object.Instantiate(source);
            copy.material = new Material(source.material);
            copy.material.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            copy.fallbackSpriteAssets = fallbacks?.Select(asset => ThroughWalls(asset, null)).ToList();
            copy.UpdateLookupTables();
            return copy;
        }
        #endregion

        #region Text
        private static readonly char[] codeCharacters = ":;=<>()^*@&".ToCharArray();
        private static readonly Regex spriteTag = new Regex(@"<\s*/?\s*sprite[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex tag = new Regex(@"\G</?[A-Za-z#][^<>]*>", RegexOptions.Compiled);
        private static readonly Regex link = new Regex(@"\G(?:[A-Za-z][A-Za-z0-9+.-]*://|www\.)[^\s<>]+", RegexOptions.Compiled);

        /// <summary>A quick look that needs nothing loaded.</summary>
        public static bool MayHaveCode(string text) =>
            text != null && text.IndexOfAny(codeCharacters) >= 0;

        private static bool IsNamed(string code) =>
            code.Length > 2 && code[0] == ':' && code.IndexOf(':', 1) == code.Length - 1;

        /// <summary>The text with sprite tags for its codes, starting at a position so a name in front stays as it is.</summary>
        public static string Draw(string text, int start = 0)
        {
            if (!Loaded || string.IsNullOrEmpty(text))
                return text;

            string head = text.Substring(0, start);
            text = text.Substring(start);

            // Only codes may make pictures. Removing one tag can put another one together, so this runs until none is left
            while (spriteTag.IsMatch(text))
                text = spriteTag.Replace(text, "");

            StringBuilder drawn = new StringBuilder(head, text.Length + 64);
            int sprites = 0, i = 0;
            bool free = true;
            while (i < text.Length && i < MaxDrawn && sprites < MaxSprites)
            {
                Match skipped = text[i] == '<' ? tag.Match(text, i) : i == 0 || !char.IsLetterOrDigit(text[i - 1]) ? link.Match(text, i) : Match.Empty;
                if (skipped.Success)
                {
                    drawn.Append(skipped.Value);
                    free = text[i] == '<';
                    i += skipped.Length;
                    continue;
                }

                if (FindCode(text, i, free, out int length) is Emoji emoji)
                {
                    drawn.Append(emoji.Tag);
                    sprites++;
                    free = true;
                    i += length;
                    continue;
                }

                free = char.IsWhiteSpace(text[i]);
                drawn.Append(text[i++]);
            }

            return drawn.Append(text, i, text.Length - i).ToString();
        }

        private static Emoji FindCode(string text, int start, bool free, out int length)
        {
            Emoji found = null;
            length = 0;

            if (text[start] == ':' && start + 1 < text.Length)
            {
                int end = text.IndexOf(':', start + 1, Math.Min(MaxName + 1, text.Length - start - 1));
                if (end > start + 1)
                {
                    string name = text.Substring(start + 1, end - start - 1);

                    // 10:30:45 is a time
                    if ((!name.All(char.IsDigit) || (free && EndsAt(text, end + 1))) && names.TryGetValue(name, out found))
                        length = end + 1 - start;
                }
            }

            if (!free) return found;

            for (int size = Math.Min(longestClassic, text.Length - start); size > length; size--)
            {
                if (!EndsAt(text, start + size) || !classics.TryGetValue(text.Substring(start, size), out Emoji classic)) continue;

                length = size;
                return classic;
            }

            return found;
        }

        private static bool EndsAt(string text, int index) =>
            index >= text.Length || char.IsWhiteSpace(text[index]) || (text[index] == '<' && tag.IsMatch(text, index));
        #endregion

        #region Recent
        public static List<Emoji> Recent() =>
            PlayerPrefs.GetString(RecentKey, "").Split(' ')
                .Select(name => names.TryGetValue(name, out Emoji emoji) ? emoji : null)
                .Where(emoji => emoji != null).ToList();

        public static void Use(Emoji emoji) =>
            PlayerPrefs.SetString(RecentKey, string.Join(" ", Recent().Where(other => other != emoji).Prepend(emoji).Take(MaxRecent).Select(other => other.Name)));
        #endregion
    }
}
