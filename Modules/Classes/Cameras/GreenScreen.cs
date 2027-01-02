/*
 * ii's Stupid Menu  Modules/Classes/Camera/GreenScreen.cs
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

using iiMenu.Modules.Classes.Lighting;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.Universal.Internal;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Modules.Classes.Cameras
{
    /// <summary>
    /// Draws only players in the recorded cameras, on a flat color. Players get a rendering layer nothing else uses, and
    /// while a recorded camera draws, the renderer's own passes skip everything without it. The headset is never touched.
    /// </summary>
    public static class GreenScreen
    {
        public static readonly string[] ColorNames = { "Green", "Dark Green", "Blue", "Magenta", "Black", "White" };
        private static readonly Color32[] colors =
        {
            new Color32(0, 255, 0, 255), new Color32(0, 177, 64, 255), new Color32(0, 71, 255, 255),
            new Color32(255, 0, 255, 255), new Color32(0, 0, 0, 255), new Color32(255, 255, 255, 255)
        };
        public static readonly string[] WhoNames = { "Everyone", "Only Me" };

        public static int color;
        public static int who;

        public static bool Active { get; private set; }

        private const uint Layer = 1u << 29;

        private static readonly Dictionary<VRRig, List<Renderer>> marked = new Dictionary<VRRig, List<Renderer>>();
        private static readonly List<VRRig> shown = new List<VRRig>();
        private static readonly List<VRRig> gone = new List<VRRig>();
        private static int turn;
        private static Camera changedCamera;
        private static bool hadEffects;

        private static readonly FieldInfo[] passFields = new[] { "m_DepthPrepass", "m_DepthNormalPrepass", "m_RenderOpaqueForwardOnlyPass",
            "m_RenderOpaqueForwardPass", "m_RenderOpaqueForwardWithRenderingLayersPass", "m_RenderTransparentForwardPass" }
            .Select(name => AccessTools.Field(typeof(UniversalRenderer), name)).Where(field => field != null).ToArray();

        private static AccessTools.FieldRef<object, FilteringSettings> drawFilter, depthFilter, normalFilter;

        private static ScriptableRenderer filtered;
        private static Camera cleared;
        private static CameraClearFlags oldFlags;
        private static Color oldColor;

        public static void Enable()
        {
            if (Active) return;
            try
            {
                drawFilter ??= AccessTools.FieldRefAccess<FilteringSettings>(typeof(DrawObjectsPass), "m_FilteringSettings");
                depthFilter ??= AccessTools.FieldRefAccess<FilteringSettings>(typeof(DepthOnlyPass), "m_FilteringSettings");
                normalFilter ??= AccessTools.FieldRefAccess<FilteringSettings>(typeof(DepthNormalOnlyPass), "m_FilteringSettings");
            }
            catch (System.Exception exception)
            {
                Logs.LogError($"The green screen does not work with this version of the game: {exception.Message}");
                Notifications.SendFormat("red", "GREEN SCREEN", "This does not work with this version of the game.");
                return;
            }
            Active = true;
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
        }

        public static void Disable()
        {
            if (!Active) return;
            Active = false;
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.endCameraRendering -= End;
            Restore();
            RestoreEffects();

            foreach (List<Renderer> renderers in marked.Values)
                Unmark(renderers);
            marked.Clear();
        }

        public static void Update()
        {
            if (!Active) return;

            if (TPC != null && changedCamera != TPC)
            {
                RestoreEffects();
                changedCamera = TPC;
                UniversalAdditionalCameraData data = TPC.GetUniversalAdditionalCameraData();
                hadEffects = data.renderPostProcessing;
                data.renderPostProcessing = false;
                LightingPass.plainCameras.Add(TPC);
            }

            shown.Clear();
            if (References.LocalRig != null) shown.Add(References.LocalRig);
            if (who == 0)
            {
                foreach (VRRig rig in Players.ActiveRigs)
                    if (!shown.Contains(rig)) shown.Add(rig);
                Replays.AddPlaybackRigs(shown);
            }

            gone.Clear();
            foreach (VRRig rig in marked.Keys)
                if (rig == null || !shown.Contains(rig)) gone.Add(rig);
            foreach (VRRig rig in gone)
            {
                Unmark(marked[rig]);
                marked.Remove(rig);
            }

            // One player a frame, so new cosmetics are picked up without a spike
            if (shown.Count == 0) return;
            VRRig next = shown[turn++ % shown.Count];
            if (!marked.TryGetValue(next, out List<Renderer> renderers))
                marked[next] = renderers = new List<Renderer>();

            Unmark(renderers);
            next.GetComponentsInChildren(renderers);
            foreach (Renderer renderer in renderers)
                renderer.renderingLayerMask |= Layer;
        }

        private static void Unmark(List<Renderer> renderers)
        {
            foreach (Renderer renderer in renderers)
                if (renderer != null) renderer.renderingLayerMask &= ~Layer;
        }

        private static void RestoreEffects()
        {
            if (!ReferenceEquals(changedCamera, null))
                LightingPass.plainCameras.Remove(changedCamera);
            if (changedCamera != null)
                changedCamera.GetUniversalAdditionalCameraData().renderPostProcessing = hadEffects;
            changedCamera = null;
        }

        private static void Begin(ScriptableRenderContext context, Camera camera)
        {
            Restore();
            if (!Casting.Records(camera)) return;

            cleared = camera;
            oldFlags = camera.clearFlags;
            oldColor = camera.backgroundColor;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = colors[color];

            filtered = camera.GetUniversalAdditionalCameraData().scriptableRenderer;
            Filter(filtered, Layer);
        }

        private static void End(ScriptableRenderContext context, Camera camera)
        {
            if (camera == cleared) Restore();
        }

        private static void Restore()
        {
            if (filtered != null) Filter(filtered, uint.MaxValue);
            filtered = null;

            if (cleared != null)
            {
                cleared.clearFlags = oldFlags;
                cleared.backgroundColor = oldColor;
            }
            cleared = null;
        }

        private static void Filter(ScriptableRenderer renderer, uint layers)
        {
            if (!(renderer is UniversalRenderer)) return;
            foreach (FieldInfo field in passFields)
            {
                switch (field.GetValue(renderer))
                {
                    case DrawObjectsPass draw: drawFilter(draw).renderingLayerMask = layers; break;
                    case DepthOnlyPass depth: depthFilter(depth).renderingLayerMask = layers; break;
                    case DepthNormalOnlyPass normal: normalFilter(normal).renderingLayerMask = layers; break;
                }
            }
        }
    }
}
