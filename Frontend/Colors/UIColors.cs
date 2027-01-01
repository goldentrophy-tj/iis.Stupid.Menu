/*
 * ii's Stupid Menu  Frontend/Colors/UIColors.cs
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

using iiMenu.Extensions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace iiMenu.Frontend.Colors
{
    public class UIColors : MonoBehaviour
    {
        public void Start()
        {
            if (colors == null)
            {
                Destroy(this);
                return;
            }

            targetGraphic = gameObject.GetComponent<MaskableGraphic>();

            if (colors.IsFlat() && !Frontend.Settings.rainbowText)
            {
                Update();
                Destroy(this);
                return;
            }

            Update();
        }

        public void Update()
        {
            if (targetGraphic is TMP_Text text && (Frontend.Settings.gradientText || Frontend.Settings.rainbowText))
            {
                text.color = Color.white;
                text.enableVertexGradient = true;

                if (Frontend.Settings.rainbowText)
                {
                    float time = Time.time / (Frontend.Settings.slowFadeColors ? 10f : 2f);
                    Color left = Color.HSVToRGB(time % 1f, 1f, 1f);
                    Color right = Color.HSVToRGB((time + 0.3f) % 1f, 1f, 1f);
                    SetGradient(text, left, right);
                }
                else
                {
                    Color first = colors.GetColor(0);
                    Color second = colors.GetColor(colors.colors.Length > 1 ? 1 : 0);
                    SetGradient(text, first, second);
                }
                return;
            }

            if (targetGraphic is TMP_Text label)
                label.SafeSetColor(colors.GetCurrentColor());
            else
                targetGraphic.color = colors.GetCurrentColor();
        }

        private static void SetGradient(TMP_Text text, Color left, Color right)
        {
            // Setting a gradient rebuilds the text, even when it is the same one
            VertexGradient current = text.colorGradient;
            if (current.topLeft != left || current.topRight != right || current.bottomLeft != left || current.bottomRight != right)
                text.colorGradient = new VertexGradient(left, right, left, right);
        }

        public MaskableGraphic targetGraphic;
        public ExtGradient colors;
    }
}
