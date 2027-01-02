/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Play/VbSignsPlay.cs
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

using iiMenu.Modules.Classes.Minecraft.Blocks;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;

namespace iiMenu.Modules.Classes.Minecraft.Play
{
    using TextMeshPro = TMPro.TextMeshPro;

    /// <summary>Shows what is written on signs, and asks for it.</summary>
    public static class VbSignsPlay
    {
        private const float See = 16f, Step = 0.25f;
        private static readonly Color32[] inks =
        {
            new Color32(255, 255, 255, 255), new Color32(255, 104, 31, 255), new Color32(255, 0, 255, 255), new Color32(154, 192, 205, 255), new Color32(255, 255, 0, 255), new Color32(191, 255, 0, 255), new Color32(255, 105, 180, 255), new Color32(128, 128, 128, 255),
            new Color32(211, 211, 211, 255), new Color32(0, 255, 255, 255), new Color32(160, 32, 240, 255), new Color32(0, 0, 255, 255), new Color32(139, 69, 19, 255), new Color32(0, 255, 0, 255), new Color32(255, 0, 0, 255), new Color32(0, 0, 0, 255)
        };

        private sealed class Shown
        {
            public TextMeshPro words;
            public ushort value;
            public string text;
            public bool seen;
        }

        private static readonly Dictionary<Vector3Int, Shown> signs = new Dictionary<Vector3Int, Shown>();
        private static Transform root;
        private static PromptData asked;
        private static float next;

        public static void Enable(Transform parent)
        {
            root = parent;
            VbData.Blocks[VbData.Sign].opens = VbData.Blocks[VbData.WallSign].opens = Edit;
        }

        public static void Disable()
        {
            foreach (Shown sign in signs.Values)
                if (sign.words != null)
                    Object.Destroy(sign.words.gameObject);
            signs.Clear();
            Forget();
            root = null;
        }

        private static void Forget()
        {
            if (asked != null)
                ClosePrompt(asked);
            asked = null;
        }

        private static bool Edit(Vector3Int cell)
        {
            if (VbColors.Of(VbBag.HeldItem) >= 0)
                return false;
            Ask(cell);
            return true;
        }

        internal static void Ask(Vector3Int cell)
        {
            string old = VbWorld.Boxes.TryGetValue(cell, out VbBox box) ? box.text ?? "" : "";
            Forget();
            Prompt("What should the sign say? | starts a new line.", old.Replace('\n', '|'), ("Done", () => VbWorld.Do(new VbAction { kind = VbAct.Write, cell = cell, text = VbSigns.Clean(keyboardInput), point = VbWorld.Middle(cell) })), ("Cancel", null));
            asked = prompts[prompts.Count - 1];
        }

        public static void Update()
        {
            if (root == null || Time.time < next)
                return;
            next = Time.time + Step;
            foreach (Shown sign in signs.Values)
                sign.seen = false;
            foreach (KeyValuePair<Vector3Int, VbBox> box in VbWorld.Boxes)
                if (!string.IsNullOrEmpty(box.Value.text) && Vector3.Distance(VbWorld.Middle(box.Key), ToyPlayer.Head) < See)
                    Show(box.Key, box.Value);
            foreach (Vector3Int old in signs.Where(pair => !pair.Value.seen).Select(pair => pair.Key).ToArray())
            {
                Object.Destroy(signs[old].words.gameObject);
                signs.Remove(old);
            }
        }

        private static void Show(Vector3Int cell, VbBox box)
        {
            ushort value = VbWorld.Get(cell);
            if (!signs.TryGetValue(cell, out Shown sign))
            {
                sign = signs[cell] = new Shown { words = new GameObject("Sign").AddComponent<TextMeshPro>() };
                sign.words.transform.SetParent(root, false);
                sign.words.richText = false;
                sign.words.textWrappingMode = TextWrappingModes.NoWrap;
                sign.words.alignment = TextAlignmentOptions.Center;
                sign.words.enableAutoSizing = true;
                sign.words.fontSizeMin = 0.05f;
            }
            sign.seen = true;
            TextMeshPro words = sign.words;
            if (sign.value != value || sign.text != box.text)
            {
                (sign.value, sign.text) = (value, box.text);
                Place(words, cell, value);
                words.font = VbPaint.Font;
                words.SafeSetText(Strings.FollowMenuSettings(box.text));
            }
            Color color = (Color)inks[box.ink & 15] * 0.4f * VbMesh.LightAt(VbWorld.Middle(cell)).gamma;
            color.a = 1f;
            words.color = color;
        }

        /// <summary>In front of the board: 15 letters wide and four rows high.</summary>
        internal static void Place(TextMeshPro words, Vector3Int cell, ushort value)
        {
            bool wall = VbWorld.Block(value) == VbData.WallSign;
            int meta = VbWorld.Meta(value);
            Quaternion turn = Quaternion.Euler(0f, wall ? (meta & 3) * 90f : (meta & 15) * 22.5f, 0f);
            Vector3 off = new Vector3(0f, (wall ? 25f / 3f : 40f / 3f) - 8f, (wall ? 44f / 3f : 22f / 3f) - 8.1f) / 16f;
            words.fontSizeMax = 0.42f;
            words.rectTransform.sizeDelta = new Vector2(0.9375f, 0.45f) * VbWorld.Cell;
            words.transform.SetPositionAndRotation(VbWorld.Middle(cell) + turn * off * VbWorld.Cell, turn);
        }
    }
}
