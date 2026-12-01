/*
 * ii's Stupid Menu  Modules/Categories/Echolocation.cs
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

using HarmonyLib;
using iiMenu.Core;
using iiMenu.Extensions;
using System.Collections.Generic;
using UnityEngine;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Modules.Categories
{
    public static class Echolocation
    {
        public static readonly string[] ModeNames = { "Sound", "Movement" };
        public static int modeIndex;

        public static void ApplyMode(int index) => modeIndex = index;

        private const float PingSpeed = 20f;
        private const float PingRange = 18f;
        private const float LitTime = 1.5f;
        private const float MovementThreshold = 1.5f;
        private const float LoudnessThreshold = 0.15f;
        private const int MaxPings = 24;

        private struct Ping
        {
            public Vector3 position;
            public float start;
            public float previousRadius;
        }

        private static readonly List<Ping> pings = new List<Ping>();
        private static readonly Dictionary<VRRig, float> nextPing = new Dictionary<VRRig, float>();
        private static readonly Dictionary<VRRig, Vector3> lastPosition = new Dictionary<VRRig, Vector3>();

        private static Renderer[] renderers = new Renderer[0];
        private static Bounds[] bounds = new Bounds[0];
        private static float[] litUntil = new float[0];
        private static bool[] visible = new bool[0];
        private static float nextScan;
        private static bool wasInRoom;

        private static bool cameraSaved;
        private static CameraClearFlags previousClearFlags;
        private static Color previousBackground;

        private static bool IsEnvironment(MeshRenderer renderer)
        {
            if (!renderer.enabled || renderer.gameObject.layer == 5 || renderer.GetComponentInParent<VRRig>() != null)
                return false;

            foreach (GameObject ui in new[] { menu, menuBackground, canvasObj })
                if (ui != null && renderer.transform.IsChildOf(ui.transform))
                    return false;

            return renderer.GetComponent<TMPro.TMP_Text>() == null;
        }

        private static void Scan()
        {
            Restore();

            List<Renderer> found = new List<Renderer>();
            foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (IsEnvironment(renderer))
                    found.Add(renderer);

            renderers = found.ToArray();
            bounds = new Bounds[renderers.Length];
            litUntil = new float[renderers.Length];
            visible = new bool[renderers.Length];

            for (int i = 0; i < renderers.Length; i++)
            {
                bounds[i] = renderers[i].bounds;
                renderers[i].enabled = false;
            }
        }

        private static void Restore()
        {
            foreach (Renderer renderer in renderers)
                if (renderer != null)
                    renderer.enabled = true;

            renderers = new Renderer[0];
        }

        private static void AddPing(Vector3 position)
        {
            if (pings.Count >= MaxPings)
                pings.RemoveAt(0);

            pings.Add(new Ping { position = position, start = Time.time });
        }

        private static bool Throttled(VRRig rig, float interval)
        {
            if (nextPing.TryGetValue(rig, out float next) && Time.time < next)
                return true;

            nextPing[rig] = Time.time + interval;
            return false;
        }

        public static void OnHandTap(VRRig rig, bool leftHand)
        {
            if (!enabled || modeIndex != 0 || rig == null || Throttled(rig, 0.1f))
                return;

            AddPing((leftHand ? rig.leftHandTransform : rig.rightHandTransform).position);
        }

        private static bool enabled;

        public static void Enable() => enabled = true;

        public static void Update()
        {
            Camera camera = References.MainCamera;
            if (camera != null)
            {
                if (!cameraSaved)
                {
                    cameraSaved = true;
                    previousClearFlags = camera.clearFlags;
                    previousBackground = camera.backgroundColor;
                }

                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
            }

            bool inRoom = Networking.InRoom;
            if (renderers.Length == 0 || inRoom != wasInRoom || Time.time > nextScan)
            {
                wasInRoom = inRoom;
                nextScan = Time.time + 20f;
                Scan();
            }

            if (!Manager.GetIndex("Chams").enabled)
                Visual.Chams();

            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig == null)
                    continue;

                if (modeIndex == 0)
                {
                    if (rig.GetRecorderLoudness() > LoudnessThreshold && !Throttled(rig, 0.4f))
                        AddPing(rig.transform.position);
                }
                else
                {
                    Vector3 position = rig.transform.position;
                    if (lastPosition.TryGetValue(rig, out Vector3 previous) && Time.deltaTime > 0f &&
                        Vector3.Distance(position, previous) / Time.deltaTime > MovementThreshold && !Throttled(rig, 0.35f))
                        AddPing(position);

                    lastPosition[rig] = position;
                }
            }

            for (int i = pings.Count - 1; i >= 0; i--)
                if ((Time.time - pings[i].start) * PingSpeed > PingRange)
                    pings.RemoveAt(i);

            for (int p = 0; p < pings.Count; p++)
            {
                Ping ping = pings[p];
                float radius = (Time.time - ping.start) * PingSpeed;
                float previousRadius = ping.previousRadius;
                float previousSqr = previousRadius * previousRadius;
                float sqr = radius * radius;

                for (int i = 0; i < bounds.Length; i++)
                {
                    float distance = bounds[i].SqrDistance(ping.position);
                    if (distance > previousSqr && distance <= sqr)
                        litUntil[i] = Time.time + LitTime;
                }

                ping.previousRadius = radius;
                pings[p] = ping;
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                bool shouldShow = Time.time < litUntil[i];
                if (shouldShow == visible[i] || renderers[i] == null)
                    continue;

                visible[i] = shouldShow;
                renderers[i].enabled = shouldShow;
            }

            if (nextPing.Count > 64)
            {
                nextPing.Clear();
                lastPosition.Clear();
            }
        }

        public static void Disable()
        {
            enabled = false;
            Restore();
            pings.Clear();
            nextPing.Clear();
            lastPosition.Clear();

            Camera camera = References.MainCamera;
            if (cameraSaved && camera != null)
            {
                camera.clearFlags = previousClearFlags;
                camera.backgroundColor = previousBackground;
            }
            cameraSaved = false;

            if (!Manager.GetIndex("Chams").enabled)
                Visual.DisableShaderChams();
        }
    }

    [HarmonyPatch(typeof(VRRig), "PlayHandTapLocal")]
    public class EcholocationHandTap
    {
        public static void Postfix(VRRig __instance, object[] __args) =>
            Echolocation.OnHandTap(__instance, __args.Length > 1 && __args[1] is bool left && left);
    }
}
