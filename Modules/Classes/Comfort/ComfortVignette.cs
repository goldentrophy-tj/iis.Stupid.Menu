/*
 * ii's Stupid Menu  Modules/Classes/Comfort/ComfortVignette.cs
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

using iiMenu.Modules.Classes.Cameras;
using iiMenu.Modules.Classes.Movement;
using iiMenu.Core;
using UnityEngine;
using UnityEngine.Rendering;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Modules.Classes.Comfort
{
    /// <summary>Closes the edges of your view while you are moved or turned fast.</summary>
    public static class ComfortVignette
    {
        private const float Open = 1.3f, FullTurn = 240f, StartTurn = 60f;

        public static readonly string[] TriggerNames = { "Everything", "Speed", "Turning", "Falling", "Speed And Turning", "Speed And Falling", "Turning And Falling" };
        private static readonly int[] triggers = { 7, 1, 2, 4, 3, 5, 6 };

        public static int Strength = 5, StartSpeed = 6, Trigger;

        private static Mesh ring;
        private static Material material;
        private static float level;

        public static void Enable()
        {
            level = 0f;
            // Inside is clear, the last ring reaches past the edge of every headset
            ring = HeadsetFov.Ring(1f, 1.6f, 12f);
            material = HeadsetFov.RingMaterial();
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        public static void Update()
        {
            ComfortMotion.Sample();
            level = Ease(level, Target(triggers[Trigger], ComfortMotion.Speed, ComfortMotion.Turning, ComfortMotion.Falling, StartSpeed), Time.unscaledDeltaTime);
        }

        public static void Disable()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            Object.Destroy(ring);
            Object.Destroy(material);
            ring = null;
            material = null;
        }

        public static float Target(int trigger, float speed, float turning, float falling, float start)
        {
            float target = 0f;
            if ((trigger & 1) != 0) target = Mathf.InverseLerp(start, start + 8f, speed);
            if ((trigger & 2) != 0) target = Mathf.Max(target, Mathf.InverseLerp(StartTurn, FullTurn, turning));
            if ((trigger & 4) != 0) target = Mathf.Max(target, Mathf.InverseLerp(start, start + 8f, falling));
            return target;
        }

        // Closes in about a third of a second and opens slower, so arm swings don't make it pump
        public static float Ease(float now, float target, float delta)
        {
            now = Mathf.Lerp(now, target, 1f - Mathf.Exp(-Mathf.Min(delta, 0.05f) / (target > now ? 0.15f : 0.35f)));
            return target <= 0f && now < 0.005f ? 0f : now;
        }

        /// <summary>How far from the middle the dark begins, as the tangent of the angle, and how dark it is.</summary>
        public static (float opening, float dark) Shape(float level, float strength)
        {
            float closed = Mathf.Lerp(0.8f, 0.36f, (strength - 1f) / 9f);
            return (Mathf.Lerp(Open, closed, Mathf.SmoothStep(0f, 1f, level)), Mathf.Lerp(0.8f, 1f, (strength - 1f) / 9f) * Mathf.Clamp01(level * 3f));
        }

        private static void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (level <= 0f || camera != (DesktopHands.InVR ? References.MainCamera : TPC)) return;

            (float opening, float dark) = Shape(level, Strength);
            if (!camera.stereoEnabled) opening *= Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.2f;
            material.color = new Color(0f, 0f, 0f, dark);
            // Far away, so both eyes see the opening in the same direction
            float distance = camera.farClipPlane * 0.5f, width = distance * opening;
            Graphics.DrawMesh(ring, Matrix4x4.TRS(camera.transform.position, camera.transform.rotation, new Vector3(width, width, distance)),
                material, 0, camera, 0, null, ShadowCastingMode.Off, false);
        }
    }
}
