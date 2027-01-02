/*
 * ii's Stupid Menu  Frontend/Colors/ObjectColors.cs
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

using iiMenu.Modules.Classes;
using iiMenu.Extensions;
using GorillaExtensions;
using iiMenu.Frontend.Classes;
using UnityEngine;

namespace iiMenu.Frontend.Colors
{
    public class ObjectColors : MonoBehaviour
    {
        public void Start()
        {
            if (colors == null)
            {
                Destroy(this);
                return;
            }

            targetRenderer = GetComponent<Renderer>();

            if (colors.IsFlat() || Classes.Themes.MenuGameSenseTheme.IsSkinned(targetRenderer))
            {
                Update();
                Destroy(this);
                return;
            }

            Update();
        }

        public void Update()
        {
            targetRenderer.enabled = overrideTransparency ?? !colors.transparent;

            if (colors.transparent)
                return;

            if (Classes.Themes.MenuGameSenseTheme.IsSkinned(targetRenderer))
            {
                Color tint = Classes.Themes.MenuGameSenseTheme.Tint(colors);
                if (Frontend.Settings.transparentMenu)
                    tint.a = Frontend.Settings.menuAlpha;
                if (targetRenderer.sharedMaterial.color != tint)
                    targetRenderer.material.color = tint;
                return;
            }

            Material material = targetRenderer.sharedMaterial;
            if (!Frontend.Settings.dynamicGradients)
            {
                Color current = colors.GetCurrentColor();
                if (Frontend.Settings.transparentMenu && ReferenceEquals(material, fadedMaterial))
                {
                    current.a = Frontend.Settings.menuAlpha;
                    material.color = current;
                    return;
                }

                material.color = current;
            }
            else
            {
                if (colors.IsFlat())
                    material.color = colors.GetColor(0);
                else
                {
                    if (material.mainTexture == null && material.shader.name != "Universal Render Pipeline/Unlit")
                        ApplyGradientMaterial();
                }
            }

            if (!Frontend.Settings.transparentMenu) return;
            material = targetRenderer.sharedMaterial;
            Color color = material.color;
            if (color.a == Frontend.Settings.menuAlpha && ReferenceEquals(material, fadedMaterial)) return;
            color.a = Frontend.Settings.menuAlpha;
            fadedMaterial = targetRenderer.material;
            fadedMaterial.color = color;
        }

        private void ApplyGradientMaterial()
        {
            GradientColorKey[] points = colors.colors;
            if (!Frontend.Settings.loopGradients && points.Length > 2)
            {
                points = points[..^1];
                float span = points[^1].time;
                if (span > 0f)
                    for (int i = 0; i < points.Length; i++)
                        points[i] = new GradientColorKey(points[i].color, points[i].time / span);
            }

            targetRenderer.material = new Material(GameObj.FindShader("Universal Render Pipeline/Unlit"))
            {
                mainTexture = Extensions.Colors.GetGradientTexture(points)
            };
            OwnedAssets.Track(gameObject, targetRenderer.sharedMaterial);

            if (Frontend.Settings.scrollingGradients)
                gameObject.GetOrAddComponent<ScrollMaterial>();
        }

        // Switches this component to another gradient without rebuilding the object it sits on
        public void Rebind(ExtGradient newColors)
        {
            colors = newColors;
            if (targetRenderer == null) return; // Start has not run yet and will pick the new colors up

            if (Classes.Themes.MenuGameSenseTheme.IsSkinned(targetRenderer))
            {
                Update();
                return;
            }

            if (Frontend.Settings.dynamicGradients && !colors.transparent && !colors.IsFlat())
                ApplyGradientMaterial();
            else if (Frontend.Settings.dynamicGradients && colors.IsFlat() && targetRenderer.sharedMaterial.mainTexture != null
                     && targetRenderer.sharedMaterial.shader.name == "Universal Render Pipeline/Unlit")
                // Coming back from a gradient: its texture would tint the flat color darker
                targetRenderer.sharedMaterial.mainTexture = null;

            Update();
        }

        private Material fadedMaterial;
        public Renderer targetRenderer;
        public ExtGradient colors;
        public bool? overrideTransparency;
    }
}
