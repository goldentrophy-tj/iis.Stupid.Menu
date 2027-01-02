/*
 * ii's Stupid Menu  Modules/Classes/Comfort/SteadyFrame.cs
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
using iiMenu.Core;
using iiMenu.Extensions;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Modules.Classes.Comfort
{
    /// <summary>A faint cage, floor or nose that stays where your real room is, whatever the game does with you.</summary>
    public static class SteadyFrame
    {
        public const int Cage = 0, Floor = 1, Nose = 2;
        private const float Away = 0.5f, FloorHeight = 0.5f;

        public static readonly string[] LookNames = { "Cage", "Floor Grid", "Nose" };
        public static float Opacity = 0.2f;
        public static bool Always;

        private static int look;
        private static Mesh mesh;
        private static Material material;
        private static Vector3 middle;
        private static bool running, placed, moving;
        private static float shown;

        public static void SetLook(int index)
        {
            look = index;
            if (!running) return;
            Object.Destroy(mesh);
            mesh = Build(look);
        }

        public static void Enable()
        {
            running = true;
            placed = moving = false;
            shown = 0f;
            mesh = Build(look);
            // Before other see-through things, so the menu and its text stay on top
            material = new Material(GameObj.FindShader("UI/Default")) { hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Transparent - 50 };
            material.SetInt("unity_GUIZTestMode", (int)CompareFunction.LessEqual);
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        public static void Update()
        {
            ComfortMotion.Sample();
            float delta = Time.unscaledDeltaTime;
            float target = Always || look == Nose ? 1f : Mathf.Max(Mathf.InverseLerp(3f, 7f, ComfortMotion.Speed), Mathf.InverseLerp(40f, 120f, ComfortMotion.Turning));
            shown = Mathf.Lerp(shown, target, 1f - Mathf.Exp(-delta / (target > shown ? 0.2f : 1f)));
            if (target <= 0f && shown < 0.01f) shown = 0f;

            if (References.MainCamera == null) return;
            // Real steps leave the cage where it is, until you would walk out of it
            Vector3 head = References.MainCamera.transform.localPosition;
            float off = Vector3.Distance(head, middle);
            if (!placed || off > 2f || shown <= 0f) middle = head;
            else if (moving = off > (moving ? 0.05f : Away)) middle = Vector3.MoveTowards(middle, head, 0.4f * delta);
            placed = true;
        }

        public static void Disable()
        {
            running = false;
            RenderPipelineManager.beginCameraRendering -= Draw;
            Object.Destroy(mesh);
            Object.Destroy(material);
            mesh = null;
            material = null;
        }

        private static void Draw(ScriptableRenderContext context, Camera camera)
        {
            bool vr = DesktopHands.InVR;
            if (shown <= 0f || camera != (vr ? References.MainCamera : TPC) || References.MainCamera == null) return;

            Transform head = References.MainCamera.transform, room = head.parent;
            if (room == null) return;
            // The camera on the computer can be anywhere, so the frame comes along with it there
            Matrix4x4 place = look == Nose ? vr ? head.localToWorldMatrix : Matrix4x4.TRS(camera.transform.position, camera.transform.rotation, Vector3.one)
                : vr ? room.localToWorldMatrix * Matrix4x4.Translate(middle) : Matrix4x4.TRS(camera.transform.position, room.rotation, Vector3.one * References.Player.scale);
            material.color = new Color(1f, 1f, 1f, look == Nose ? Mathf.Min(1f, Opacity * 3f) : Opacity * shown);
            Graphics.DrawMesh(mesh, place, material, 0, camera, 0, null, ShadowCastingMode.Off, false);
        }

        private sealed class Strips
        {
            public readonly List<Vector3> points = new List<Vector3>();
            public readonly List<Color32> colors = new List<Color32>();
            public readonly List<int> triangles = new List<int>();

            public void Add(Vector3 from, Vector3 to, Vector3 half, byte fromAlpha, byte toAlpha)
            {
                int start = points.Count;
                points.AddRange(new[] { from - half, from + half, to - half, to + half });
                Color32 first = new Color32(255, 255, 255, fromAlpha), last = new Color32(255, 255, 255, toAlpha);
                colors.AddRange(new[] { first, first, last, last });
                triangles.AddRange(new[] { start, start + 1, start + 2, start + 2, start + 1, start + 3 });
            }

            public Mesh Done() => new Mesh { name = "iiMenu_SteadyFrame", hideFlags = HideFlags.HideAndDontSave, vertices = points.ToArray(), colors32 = colors.ToArray(), triangles = triangles.ToArray() };
        }

        public static Mesh Build(int look)
        {
            if (look == Nose) return BuildNose();

            Strips strips = new Strips();
            if (look == Floor)
            {
                const int cells = 5;
                const float cell = 0.5f, reach = cells * cell;
                byte Fade(float x, float z) => (byte)(255f * Mathf.SmoothStep(1f, 0f, Mathf.Sqrt(x * x + z * z) / reach));
                for (int i = -cells; i <= cells; i++)
                    for (int j = -cells; j < cells; j++)
                    {
                        float side = i * cell, from = j * cell, to = from + cell;
                        strips.Add(new Vector3(side, -FloorHeight, from), new Vector3(side, -FloorHeight, to), new Vector3(0.006f, 0f, 0f), Fade(side, from), Fade(side, to));
                        strips.Add(new Vector3(from, -FloorHeight, side), new Vector3(to, -FloorHeight, side), new Vector3(0f, 0f, 0.006f), Fade(side, from), Fade(side, to));
                    }
                return strips.Done();
            }

            const float radius = 1.5f, width = 0.006f;
            const int bars = 8, steps = 12, low = -50, high = 60;
            Vector3 On(float yaw, float pitch) => Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward * radius;
            for (int bar = 0; bar < bars; bar++)
            {
                // No bar straight ahead
                float yaw = (bar + 0.5f) * 360f / bars;
                Vector3 across = Quaternion.Euler(0f, yaw, 0f) * Vector3.right * width;
                for (int i = 0; i < steps; i++)
                    strips.Add(On(yaw, Mathf.Lerp(low, high, i / (float)steps)), On(yaw, Mathf.Lerp(low, high, (i + 1f) / steps)), across, 255, 255);
            }
            foreach (int pitch in new[] { low, -25, 30, high })
                for (int i = 0; i < 48; i++)
                    strips.Add(On(i * 7.5f, pitch), On(i * 7.5f + 7.5f, pitch), Quaternion.Euler(-pitch, i * 7.5f + 3.75f, 0f) * Vector3.up * width, 255, 255);
            return strips.Done();
        }

        // Sits between your eyes like a real one, so each eye sees its own side of it
        private static Mesh BuildNose()
        {
            const int rows = 10, sides = 12;
            List<Vector3> points = new List<Vector3>();
            List<Color32> colors = new List<Color32>();
            List<int> triangles = new List<int>();
            for (int row = 0; row <= rows; row++)
            {
                float down = row / (float)rows;
                float half = Mathf.Lerp(0.007f, 0.02f, down * down) * (down > 0.85f ? Mathf.Sqrt(Mathf.Max(0f, 1f - (down - 0.85f) * (down - 0.85f) / 0.0225f)) : 1f);
                float front = Mathf.Lerp(0.02f, 0.052f, Mathf.SmoothStep(0f, 1f, down * 1.15f)) * (down > 0.85f ? 0.75f + 0.25f * Mathf.Sqrt(Mathf.Max(0f, 1f - (down - 0.85f) * (down - 0.85f) / 0.0225f)) : 1f);
                for (int side = 0; side <= sides; side++)
                {
                    float around = Mathf.PI * side / sides, light = 0.55f + 0.45f * Mathf.Sin(around) * (1f - 0.35f * down);
                    points.Add(new Vector3(-Mathf.Cos(around) * half, -0.004f - 0.044f * down, Mathf.Sin(around) * front));
                    colors.Add(new Color32((byte)(30f * light), (byte)(21f * light), (byte)(17f * light), (byte)(255f * Mathf.SmoothStep(0f, 1f, down * 2.5f))));
                    if (row == rows || side == sides) continue;
                    int at = row * (sides + 1) + side, below = at + sides + 1;
                    triangles.AddRange(new[] { at, at + 1, below, below, at + 1, below + 1 });
                }
            }
            return new Mesh { name = "iiMenu_SteadyNose", hideFlags = HideFlags.HideAndDontSave, vertices = points.ToArray(), colors32 = colors.ToArray(), triangles = triangles.ToArray() };
        }
    }
}
