/*
 * ii's Stupid Menu  Patches/Interface/LowResolution.cs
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
using iiMenu.Modules.Categories;
using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace iiMenu.Patches.Interface
{
    // The pipeline's own render scale would also resize the headset's eye textures, so only the PC camera's data is changed
    [HarmonyPatch(typeof(UniversalRenderPipeline), "InitializeStackedCameraData")]
    public class LowResolution
    {
        public static bool enabled;

        private const float Height = 600f;

        private static readonly FieldInfo scalingMode = AccessTools.Field(typeof(UniversalCameraData), "imageScalingMode");
        private static readonly FieldInfo upscalingFilter = AccessTools.Field(typeof(UniversalCameraData), "upscalingFilter");
        private static readonly object upscaling = Enum.Parse(scalingMode.FieldType, "Upscaling");
        private static readonly object linear = Enum.Parse(upscalingFilter.FieldType, "Linear");

        private static void Postfix(Camera baseCamera, UniversalCameraData cameraData)
        {
            if (!enabled || !Fun.IsPCCamera(baseCamera))
                return;

            float scale = Height / baseCamera.pixelHeight;
            if (scale >= cameraData.renderScale)
                return;

            cameraData.renderScale = scale;
            scalingMode.SetValue(cameraData, upscaling);
            upscalingFilter.SetValue(cameraData, linear);
        }
    }
}
