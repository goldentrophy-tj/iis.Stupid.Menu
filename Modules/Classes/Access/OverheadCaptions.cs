/*
 * ii's Stupid Menu  Modules/Classes/Access/OverheadCaptions.cs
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
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Language;
using iiMenu.Modules.Categories;
using System.Collections.Generic;
using TMPro;
using TextMeshPro = TMPro.TextMeshPro;
using UnityEngine;

namespace iiMenu.Modules.Classes.Access
{
    /// <summary>What someone says as a bubble over their head. The words come from Voice, which listens on this computer only.</summary>
    public static class OverheadCaptions
    {
        private const int MostLetters = 220, MostAsked = 4;

        public static bool Translate;
        /// <summary>0 is the language of the menu, the rest are LanguageNames.</summary>
        public static int Language;

        private sealed class Line
        {
            public string said, shown;
            public float until;
            public int number;
        }

        private static readonly Dictionary<VRRig, Line> lines = new Dictionary<VRRig, Line>();
        private static int count, asked;

        public static string[] LanguageChoices()
        {
            string[] names = new string[Settings.LanguageNames.Length + 1];
            names[0] = "Menu Language";
            Settings.LanguageNames.CopyTo(names, 1);
            return names;
        }

        private static string Code => Language > 0 && Language <= Settings.LanguageCodes.Length ? Settings.LanguageCodes[Language - 1] : Settings.LanguageCodes[Settings.langInd];

        public static void Enable()
        {
            Voice.EnableOverhead();
        }

        public static void Disable()
        {
            Voice.DisableOverhead();
            RightToLeft.SetCaptions(null);
            Visual.DisableRigTags("Caption");
            lines.Clear();
        }

        internal static void Heard(string userId, string text)
        {
            VRRig rig = Players.ActiveRigs.Find(other => other != null && !other.isLocal && other.GetPlayer()?.UserId == userId);
            if (rig == null || string.IsNullOrWhiteSpace(text))
                return;

            text = Clean(text);
            // Short pauses don't throw away what was just said
            if (lines.TryGetValue(rig, out Line last) && Time.time < last.until && last.said.Length + text.Length < 90)
                text = last.said + " " + text;
            Line line = new Line { said = text, shown = text, number = ++count, until = Time.time + 3f + text.Length * 0.06f };
            lines[rig] = line;
            if (!Translate || asked >= MostAsked)
                return;

            asked++;
            Coroutines.instance.StartCoroutine(Translations.TranslateUnsaved(text, Code, done =>
            {
                asked--;
                if (string.IsNullOrWhiteSpace(done) || !lines.TryGetValue(rig, out Line now) || now.number != line.number)
                    return;
                now.shown = Clean(done);
                now.until = Time.time + 3f + now.shown.Length * 0.06f;
            }));
        }

        private static string Clean(string text) => text.Replace('<', ' ').Replace('>', ' ').Replace('\n', ' ').Trim().EnforceLength(MostLetters);

        public static void Update()
        {
            Voice.TickCaptions();
            RightToLeft.SetCaptions(Translate ? Code : null);
            Visual.RigTags("Caption", rig => lines.TryGetValue(rig, out Line line) && Time.time < line.until ? line.shown : null, rig => ToyPlayer.TextColor, Shape);
        }

        private static void Shape(TextMeshPro label)
        {
            SpriteRenderer back;
            if (label.transform.childCount == 0 || !label.transform.GetChild(0).TryGetComponent(out back))
            {
                label.fontSize = 3.4f;
                label.textWrappingMode = TextWrappingModes.Normal;
                label.alignment = TextAlignmentOptions.Bottom;
                label.rectTransform.pivot = new Vector2(0.5f, -0.05f);
                label.rectTransform.sizeDelta = new Vector2(5.6f, 4f);
                label.sortingOrder = 1;

                back = new GameObject("Bubble").AddComponent<SpriteRenderer>();
                back.transform.SetParent(label.transform, false);
                back.transform.SetAsFirstSibling();
                back.transform.localPosition = new Vector3(0f, 0f, 0.02f);
                back.sprite = Extensions.TextMeshPro.RoundedSprite();
                back.drawMode = SpriteDrawMode.Sliced;
            }
            Color color = ToyPlayer.PanelColor;
            color.a = 0.9f;
            back.color = color;
            back.gameObject.layer = label.gameObject.layer;
            label.ForceMeshUpdate();
            Bounds bounds = label.textBounds;
            back.size = new Vector2(bounds.size.x + 0.3f, bounds.size.y + 0.2f);
            back.transform.localPosition = new Vector3(bounds.center.x, bounds.center.y, 0.02f);
        }
    }
}
