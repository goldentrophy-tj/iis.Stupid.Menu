/*
 * ii's Stupid Menu  Modules/Classes/Access/RightToLeft.cs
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

using HarmonyLib;
using iiMenu.Core;
using iiMenu.Libraries.Core;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using static iiMenu.Libraries.Core.Assets;

namespace iiMenu.Modules.Classes.Access
{
    /// <summary>Shows Arabic, Persian and Hebrew the right way in every text of the game: letters joined, order right to left.</summary>
    public static class RightToLeft
    {
        private const string FontFile = "Fonts/RightToLeft.ttf";

        private static bool byMod, byLanguage, byCaptions, loading;
        private static TMP_FontAsset font;

        public static bool Active => byMod || byLanguage || byCaptions;

        public static void SetMod(bool on) => Set(on, byLanguage, byCaptions);

        public static void SetLanguage(string code) => Set(byMod, IsRight(code), byCaptions);

        /// <summary>Captions can be in such a language while the menu is not.</summary>
        public static void SetCaptions(string code) => Set(byMod, byLanguage, IsRight(code));

        private static bool IsRight(string code) => code == "ar" || code == "fa" || code == "iw";

        private static void Set(bool mod, bool language, bool captions)
        {
            bool before = Active;
            (byMod, byLanguage, byCaptions) = (mod, language, captions);
            if (before == Active)
                return;
            if (Active && font == null)
            {
                if (!loading)
                    Coroutines.instance.StartCoroutine(LoadFont());
            }
            else
                UseFont();
            Redraw();
        }

        private static IEnumerator LoadFont()
        {
            loading = true;
            string path = ServerFile(FontFile);
            if (!File.Exists(path))
                yield return DownloadServerFile(FontFile);
            loading = false;
            if (!File.Exists(path))
            {
                Logs.LogWarning("The font for Arabic and Hebrew could not be downloaded.");
                yield break;
            }
            font = TMP_FontAsset.CreateFontAsset(Path.GetFullPath(path), 0, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024);
            if (font == null)
                yield break;
            font.name = "iiMenu_RightToLeft";
            UseFont();
            Redraw();
        }

        private static void UseFont()
        {
            List<TMP_FontAsset> fallbacks = TMP_Settings.fallbackFontAssets;
            if (font == null || fallbacks == null)
                return;
            fallbacks.Remove(font);
            if (Active)
                fallbacks.Add(font);
        }

        private static void Redraw()
        {
            foreach (TMP_Text text in Resources.FindObjectsOfTypeAll<TMP_Text>())
                if (text.gameObject.scene.IsValid() && BidiText.Contains(text.text))
                    text.ForceMeshUpdate(true);
        }

        internal static void Prepare(TMP_Text text, ref string source, ref int length, ref bool rightNow)
        {
            if (!Active && !rightNow)
                return;
            if (!Active || !BidiText.Contains(source))
            {
                // No text of the game sets this itself
                rightNow = false;
                return;
            }
            rightNow = byLanguage || BidiText.MostlyRight(source, text.richText);
            source = BidiText.Arrange(source, rightNow, text.richText);
            length = source.Length;
        }
    }

    // The text of the object itself stays as it was, only what gets drawn is changed
    [HarmonyPatch(typeof(TMP_Text), "PopulateTextBackingArray", typeof(string), typeof(int), typeof(int))]
    public class RightToLeftText
    {
        private static void Prefix(TMP_Text __instance, ref string sourceText, int start, ref int length, ref bool ___m_isRightToLeft)
        {
            if (sourceText != null && start == 0 && length == sourceText.Length)
                RightToLeft.Prepare(__instance, ref sourceText, ref length, ref ___m_isRightToLeft);
        }
    }
}
