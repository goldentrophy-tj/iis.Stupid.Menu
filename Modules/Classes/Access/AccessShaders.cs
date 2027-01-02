/*
 * ii's Stupid Menu  Modules/Classes/Access/AccessShaders.cs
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

using iiMenu.Libraries.Core;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Access
{
    /// <summary>The shaders of Colorblind Help and Slip Colors. The materials made here are drawn in both eyes.</summary>
    public static class AccessShaders
    {
        private const string Bundle = "AssetBundles/access-v1";
        private static readonly List<Material> marks = new List<Material>();

        public static void Load(Action<AssetBundle> ready) => AssetBundleLoader.EnsureServer(Bundle, null, bundle =>
        {
            if (bundle != null)
                ready(bundle);
        }, validate: bundle => bundle.Contains("ColorHelp") && bundle.Contains("AccessMark"));

        public static Material Mark(AssetBundle bundle)
        {
            Material mark = new Material(bundle.LoadAsset<Shader>("AccessMark")) { name = "iiMenu_AccessMark" };
            if (marks.Count == 0)
                RenderPipelineManager.beginCameraRendering += SetStereo;
            marks.Add(mark);
            return mark;
        }

        public static void Drop(ref Material mark)
        {
            if (mark is null)
                return;
            marks.Remove(mark);
            if (marks.Count == 0)
                RenderPipelineManager.beginCameraRendering -= SetStereo;
            // What Slip Colors drew this frame still needs it
            Object.Destroy(mark, 0.5f);
            mark = null;
        }

        private static void SetStereo(ScriptableRenderContext context, Camera camera)
        {
            XRSettings.StereoRenderingMode mode = XRSettings.stereoRenderingMode;
            foreach (Material mark in marks)
            {
                CoreUtils.SetKeyword(mark, "IIMENU_STEREO_INSTANCING", camera.stereoEnabled && mode == XRSettings.StereoRenderingMode.SinglePassInstanced);
                CoreUtils.SetKeyword(mark, "IIMENU_STEREO_MULTIVIEW", camera.stereoEnabled && mode == XRSettings.StereoRenderingMode.SinglePassMultiview);
            }
        }
    }
}
