/*
 * ii's Stupid Menu  Modules/Classes/Comfort/RoomEdge.cs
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

using iiMenu.Modules.Classes.ControllerLooks;
using iiMenu.Modules.Classes.Movement;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;
using Valve.VR;

namespace iiMenu.Modules.Classes.Comfort
{
    /// <summary>Draws where your real play space ends and buzzes a hand that gets near it. Everything is kept in the space of the room, so it follows every mod that moves you.</summary>
    public static class RoomEdge
    {
        private const int Most = 128, Rows = 5, RaysPerFrame = 16;
        private const float Step = 0.25f, Feet = 0.57f, Wall = 0.9f;

        public static float Distance = 0.3f;
        public static bool Buzz = true;

        private static readonly List<Vector2> corners = new List<Vector2>();
        private static readonly List<Vector3> boundary = new List<Vector3>();
        private static readonly List<XRInputSubsystem> inputs = new List<XRInputSubsystem>();
        private static readonly Vector2[] spots = new Vector2[Most];
        private static readonly Vector2[] outward = new Vector2[Most];
        private static readonly float[] heights = new float[Most], wantedHeights = new float[Most];
        private static readonly Vector3[] points = new Vector3[(Most + 1) * Rows];
        private static readonly Color32[] colors = new Color32[(Most + 1) * Rows];
        private static readonly Vector2[] near = new Vector2[3];
        private static readonly float[] nextBuzz = new float[2];

        private static Mesh mesh;
        private static Material material;
        private static int count, nextRay, tries;
        private static float nextRead;
        private static bool openVRMissing, told;
        private static Pose alignment = Pose.identity;
        private static TrackedDevicePose_t[] renderPoses, gamePoses;

        public static void Enable()
        {
            count = tries = 0;
            nextRead = 0f;
            told = false;
            alignment = Pose.identity;
            material = new Material(GameObj.FindShader("UI/Default")) { hideFlags = HideFlags.HideAndDontSave, renderQueue = (int)RenderQueue.Transparent - 50 };
            material.SetInt("unity_GUIZTestMode", (int)CompareFunction.LessEqual);
            mesh = new Mesh { name = "iiMenu_RoomEdge", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        public static void Disable()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            Object.Destroy(mesh);
            Object.Destroy(material);
            mesh = null;
            material = null;
            count = 0;
        }

        public static void Update()
        {
            if (!DesktopHands.InVR || !ToyPlayer.Ready || ToyPlayer.Camera.parent == null)
            {
                count = 0;
                Tell("Real Room Edge only works with a headset.", !DesktopHands.InVR);
                return;
            }

            if (Time.unscaledTime >= nextRead)
            {
                nextRead = Time.unscaledTime + 2f;
                Read();
                // The runtime can need a moment after the headset connects
                Tell("Your headset doesn't tell the game where your play space ends. Set up room scale first.", count == 0 && ++tries >= 5);
            }
            if (count == 0) return;

            Transform head = ToyPlayer.Camera, room = head.parent;
            near[0] = Flat(ControllerInputPoller.DevicePosition(XRNode.LeftHand));
            near[1] = Flat(ControllerInputPoller.DevicePosition(XRNode.RightHand));
            near[2] = Flat(head.localPosition);
            if (Buzz)
                for (int i = 0; i < 2; i++)
                    Warn(i);

            Ground(head, room);
            Build(head.localPosition.y);
        }

        private static void Tell(string text, bool now)
        {
            if (told || !now) return;
            told = true;
            Notifications.SendFormat("yellow", "ROOM EDGE", text);
        }

        private static Vector2 Flat(Vector3 point) => new Vector2(point.x, point.z);

        #region Play space

        private static void Read()
        {
            corners.Clear();
            if (!openVRMissing)
                try { ReadOpenVR(); }
                catch { openVRMissing = true; }
            if (corners.Count < 3)
                ReadUnity();
            count = Split(corners, spots, outward);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ReadOpenVR()
        {
            HmdQuad_t area = default;
            if (OpenVR.Chaperone == null || !OpenVR.Chaperone.GetPlayAreaRect(ref area)) return;
            Align();
            foreach (HmdVector3_t corner in new[] { area.vCorners0, area.vCorners1, area.vCorners2, area.vCorners3 })
                corners.Add(Flat(alignment.position + alignment.rotation * new Vector3(corner.v0, 0f, -corner.v2)));
        }

        // SteamVR and the game normally agree on where the headset is. If they do not, the edge has to move along.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Align()
        {
            if (OpenVR.Compositor == null) return;
            renderPoses ??= new TrackedDevicePose_t[OpenVR.k_unMaxTrackedDeviceCount];
            gamePoses ??= new TrackedDevicePose_t[OpenVR.k_unMaxTrackedDeviceCount];
            if (OpenVR.Compositor.GetLastPoses(renderPoses, gamePoses) != EVRCompositorError.None) return;

            TrackedDevicePose_t headset = renderPoses[OpenVR.k_unTrackedDeviceIndex_Hmd];
            Vector3 speed = new Vector3(headset.vVelocity.v0, headset.vVelocity.v1, headset.vVelocity.v2);
            Vector3 spin = new Vector3(headset.vAngularVelocity.v0, headset.vAngularVelocity.v1, headset.vAngularVelocity.v2);
            if (!headset.bPoseIsValid || speed.magnitude > 0.2f || spin.magnitude > 0.3f) return;

            Pose real = ControllerModels.ToPose(headset.mDeviceToAbsoluteTracking);
            Transform camera = ToyPlayer.Camera;
            Quaternion turn = camera.localRotation * Quaternion.Inverse(real.rotation);
            turn = Quaternion.Euler(0f, turn.eulerAngles.y, 0f);
            Pose wanted = new Pose(camera.localPosition - turn * real.position, turn);
            if (Vector3.Distance(wanted.position + wanted.rotation * real.position, alignment.position + alignment.rotation * real.position) > 0.05f || Quaternion.Angle(wanted.rotation, alignment.rotation) > 5f)
                alignment = wanted;
        }

        private static void ReadUnity()
        {
            SubsystemManager.GetSubsystems(inputs);
            foreach (XRInputSubsystem input in inputs)
            {
                if (!input.running || !input.TryGetBoundaryPoints(boundary) || boundary.Count < 3) continue;
                foreach (Vector3 point in boundary)
                    corners.Add(Flat(point));
                return;
            }
        }

        /// <summary>Puts spots at even steps along the edge. Returns 0 for an area that makes no sense.</summary>
        public static int Split(List<Vector2> corners, Vector2[] spots, Vector2[] outward)
        {
            float around = 0f, area = 0f;
            for (int i = 0; i < corners.Count; i++)
            {
                Vector2 a = corners[i], b = corners[(i + 1) % corners.Count];
                if (!float.IsFinite(a.x) || !float.IsFinite(a.y)) return 0;
                around += Vector2.Distance(a, b);
                area += a.x * b.y - b.x * a.y;
            }
            if (corners.Count < 3 || around < 1f || around > 200f || Mathf.Abs(area) < 0.1f) return 0;

            int total = Mathf.Clamp(Mathf.CeilToInt(around / Step), 8, spots.Length), side = 0;
            float passed = 0f, length = Vector2.Distance(corners[0], corners[1]);
            for (int i = 0; i < total; i++)
            {
                float at = around * i / total;
                while (at > passed + length && side < corners.Count - 1)
                {
                    passed += length;
                    side++;
                    length = Vector2.Distance(corners[side], corners[(side + 1) % corners.Count]);
                }
                Vector2 from = corners[side], to = corners[(side + 1) % corners.Count], way = (to - from).normalized;
                spots[i] = Vector2.Lerp(from, to, length > 0f ? (at - passed) / length : 0f);
                outward[i] = area > 0f ? new Vector2(way.y, -way.x) : new Vector2(-way.y, way.x);
            }
            return total;
        }

        /// <summary>Meters from the edge, below zero outside of it.</summary>
        public static float Inside(List<Vector2> corners, Vector2 point)
        {
            float nearest = float.MaxValue;
            bool inside = false;
            for (int i = 0; i < corners.Count; i++)
            {
                Vector2 a = corners[i], b = corners[(i + 1) % corners.Count], way = b - a;
                float along = way.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(point - a, way) / way.sqrMagnitude) : 0f;
                nearest = Mathf.Min(nearest, Vector2.Distance(point, a + way * along));
                if (a.y > point.y != b.y > point.y && point.x < way.x * (point.y - a.y) / way.y + a.x)
                    inside = !inside;
            }
            return inside ? nearest : -nearest;
        }

        #endregion

        private static void Warn(int i)
        {
            // A hand without tracking is reported in the middle of the floor
            if (Time.unscaledTime < nextBuzz[i] || near[i] == Vector2.zero) return;
            float close = 1f - Inside(corners, near[i]) / Distance;
            if (close <= 0f) return;
            nextBuzz[i] = Time.unscaledTime + 0.06f;
            References.Tagger.StartVibration(i == 0, Mathf.Lerp(0.1f, 1f, Mathf.Clamp01(close * close)), 0.05f);
        }

        private static void Ground(Transform head, Transform room)
        {
            float scale = ToyPlayer.Scale, size = Mathf.Max(room.lossyScale.y, 0.001f), feet = -Feet * scale / size;
            for (int i = 0; i < Mathf.Min(RaysPerFrame, count); i++)
            {
                nextRay = (nextRay + 1) % count;
                Vector3 from = room.TransformPoint(new Vector3(spots[nextRay].x, head.localPosition.y, spots[nextRay].y));
                // In the air there is no floor to draw on, so the line stays at your feet
                wantedHeights[nextRay] = Physics.Raycast(from, -room.up, out RaycastHit hit, 1.2f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore)
                    ? (0.02f * scale - hit.distance) / size : feet;
            }
            float blend = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 15f);
            for (int i = 0; i < count; i++)
                heights[i] = Mathf.Lerp(heights[i], wantedHeights[i], blend);
        }

        private static void Build(float head)
        {
            for (int i = 0; i <= count; i++)
            {
                int spot = i % count, at = i * Rows;
                Vector2 middle = spots[spot], side = outward[spot] * 0.035f;
                float y = head + heights[spot], close = 0f;
                for (int k = 0; k < near.Length; k++)
                    if (near[k] != Vector2.zero)
                        close = Mathf.Max(close, 1f - Vector2.Distance(near[k], middle) / (Distance * 2f));

                points[at] = new Vector3(middle.x - side.x, y, middle.y - side.y);
                points[at + 1] = points[at + 3] = new Vector3(middle.x, y, middle.y);
                points[at + 2] = new Vector3(middle.x + side.x, y, middle.y + side.y);
                points[at + 4] = new Vector3(middle.x, y + Wall, middle.y);

                byte line = (byte)(255f * Mathf.Lerp(0.45f, 1f, close)), wall = (byte)(150f * close);
                for (int row = 0; row < Rows; row++)
                {
                    Color32 color = row < 3 && close < 0.5f ? new Color32(120, 210, 255, 0) : new Color32(255, 110, 70, 0);
                    color.a = row == 1 ? line : row == 3 ? wall : (byte)0;
                    colors[at + row] = color;
                }
            }

            if (mesh.vertexCount != (count + 1) * Rows)
            {
                mesh.Clear();
                int[] triangles = new int[count * 18];
                for (int i = 0; i < count * 3; i++)
                {
                    int row = i % 3 == 2 ? 3 : i % 3, a = i / 3 * Rows + row, t = i * 6;
                    triangles[t] = a;
                    triangles[t + 1] = triangles[t + 4] = a + 1;
                    triangles[t + 2] = triangles[t + 3] = a + Rows;
                    triangles[t + 5] = a + Rows + 1;
                }
                mesh.SetVertices(points, 0, (count + 1) * Rows);
                mesh.SetColors(colors, 0, (count + 1) * Rows);
                mesh.triangles = triangles;
                mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 200f);
                return;
            }
            mesh.SetVertices(points, 0, (count + 1) * Rows, MeshUpdateFlags.DontRecalculateBounds);
            mesh.SetColors(colors, 0, (count + 1) * Rows, MeshUpdateFlags.DontRecalculateBounds);
        }

        private static void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (count == 0 || mesh.vertexCount == 0 || camera != References.MainCamera || camera.transform.parent == null) return;
            Graphics.DrawMesh(mesh, camera.transform.parent.localToWorldMatrix, material, 0, camera, 0, null, ShadowCastingMode.Off, false);
        }
    }
}
