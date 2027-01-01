/*
 * ii's Stupid Menu  Patches/Interface/ShaderFix.cs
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

using iiMenu.Extensions;
using iiMenu.Modules.Classes;
using HarmonyLib;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Patches.Interface
{
    [HarmonyPatch(typeof(GameObject), nameof(GameObject.CreatePrimitive))]
    public class ShaderFix
    {
        private static readonly Dictionary<(Shader, bool), Material> templates = new Dictionary<(Shader, bool), Material>();

        private static void Postfix(GameObject __result)
        {
            Renderer renderer = __result.GetComponent<Renderer>();
            if (crystallizeMenu && CrystalMaterial != null)
                renderer.material = CrystalMaterial;
            else
            {
                Shader shader = GameObj.FindShader(shinyMenu ? "Universal Render Pipeline/Lit" : transparentMenu ? "Universal Render Pipeline/Unlit" : "GorillaTag/UberShader");
                if (!templates.TryGetValue((shader, transparentMenu), out Material template) || template == null)
                {
                    template = new Material(renderer.sharedMaterial) { shader = shader };
                    if (transparentMenu)
                    {
                        template.SetFloat("_Surface", 1);
                        template.SetFloat("_Blend", 0);
                        template.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                        template.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        template.SetFloat("_ZWrite", 0);
                        template.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        template.renderQueue = (int)RenderQueue.Transparent;
                    }
                    templates[(shader, transparentMenu)] = template;
                }

                renderer.sharedMaterial = template;
            }

            renderer.material.color = backgroundColor.GetColor(0);
            OwnedAssets.TrackPrimitive(__result);
        }
    }
}
