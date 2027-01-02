/*
 * ii's Stupid Menu  Modules/Classes/Scenery/LightPainting.cs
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

using iiMenu.Modules.Classes.Movement;
using iiMenu.Modules.Classes.Toys;
using System;
using UnityEngine;
using References = iiMenu.Core.References;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Scenery
{
    /// <summary>A shutter that stays open. It adds up what the camera sees, so everything bright that moves draws a line.</summary>
    public sealed class LightPainting : IDisposable
    {
        public static readonly string[] TimeNames = { "2s", "4s", "8s", "15s" };
        private static readonly int[] times = { 2, 4, 8, 15 };
        public static int time = 1;
        public static bool noHandLights;
        public static float Seconds => times[time];

        private const string User = "Light Painting";
        private static readonly int frameId = Shader.PropertyToID("_Frame"), mostId = Shader.PropertyToID("_Most"), sumId = Shader.PropertyToID("_Sum"), resultId = Shader.PropertyToID("_Result");

        private readonly ComputeShader shader = SceneryFiles.Shader;
        private readonly RenderTexture most, sum, result;
        private readonly TrailRenderer[] lights = new TrailRenderer[2];
        private readonly int width, height;

        public LightPainting(int width, int height)
        {
            this.width = width;
            this.height = height;
            most = Make(RenderTextureFormat.ARGBHalf);
            sum = Make(RenderTextureFormat.ARGBFloat);
            result = Make(RenderTextureFormat.ARGBHalf);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = sum;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = before;
            if (noHandLights || !ToyPlayer.Ready)
                return;

            ToyWorld.Use(User);
            Color color = Color.Lerp(References.LocalRig.playerColor, Color.white, 0.25f);
            for (int i = 0; i < 2; i++)
            {
                TrailRenderer light = lights[i] = new GameObject("Hand Light").AddComponent<TrailRenderer>();
                light.transform.SetParent(ToyWorld.Root, false);
                light.sharedMaterial = ToyKit.Painted;
                light.time = 0.08f;
                light.minVertexDistance = 0.01f;
                light.numCapVertices = light.numCornerVertices = 4;
                light.widthMultiplier = 0.035f * ToyPlayer.Scale;
                light.startColor = light.endColor = color;
                light.shadowCastingMode = ShadowCastingMode.Off;
                light.emitting = false;
            }
        }

        private RenderTexture Make(RenderTextureFormat format)
        {
            RenderTexture made = new RenderTexture(width, height, 0, format, RenderTextureReadWrite.Linear) { enableRandomWrite = true };
            made.Create();
            return made;
        }

        /// <summary>Your hands glow while you hold a trigger, or your mouse on desktop.</summary>
        public void MoveLights()
        {
            for (int i = 0; i < lights.Length && ToyPlayer.Ready; i++)
            {
                TrailRenderer light = lights[i];
                if (light == null)
                    continue;
                bool left = i == 0, mouse = !left && !DesktopHands.InVR && Mouse.current != null && Mouse.current.leftButton.isPressed;
                Vector3 place = ToyPlayer.Finger(left);
                if (mouse && Frontend.Settings.TPC != null)
                    place = Frontend.Settings.TPC.ScreenPointToRay(Mouse.current.position.ReadValue()).GetPoint(1.2f * ToyPlayer.Scale);
                bool on = mouse || ToyPlayer.Trigger(left);
                light.transform.position = place;
                if (on && !light.emitting)
                    light.Clear();
                light.emitting = on;
            }
        }

        public void Add(RenderTexture frame)
        {
            int kernel = shader.FindKernel("Paint");
            shader.SetTexture(kernel, frameId, frame);
            shader.SetTexture(kernel, mostId, most);
            shader.SetTexture(kernel, sumId, sum);
            shader.Dispatch(kernel, (width + 7) / 8, (height + 7) / 8, 1);
        }

        public void Develop(RenderTexture target)
        {
            int kernel = shader.FindKernel("Develop");
            shader.SetTexture(kernel, mostId, most);
            shader.SetTexture(kernel, sumId, sum);
            shader.SetTexture(kernel, resultId, result);
            shader.Dispatch(kernel, (width + 7) / 8, (height + 7) / 8, 1);
            Graphics.Blit(result, target);
        }

        public void Dispose()
        {
            foreach (TrailRenderer light in lights)
                if (light != null)
                    Object.Destroy(light.gameObject);
            ToyWorld.Drop(User);
            foreach (RenderTexture made in new[] { most, sum, result })
                Object.Destroy(made);
        }
    }
}
