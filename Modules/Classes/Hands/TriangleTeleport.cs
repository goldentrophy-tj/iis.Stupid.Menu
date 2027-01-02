/*
 * ii's Stupid Menu  Modules/Classes/Hands/TriangleTeleport.cs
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

using iiMenu.Modules.Classes.Anime;
using iiMenu.Modules.Classes.Making;
using iiMenu.Modules.Classes.Movement;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Libraries.Networking;
using UnityEngine;
using UnityEngine.InputSystem;

namespace iiMenu.Modules.Classes.Hands
{
    /// <summary>Make a triangle out of both thumbs and index fingers, look through it at a spot and hold it there.</summary>
    public static class TriangleTeleport
    {
        private const string User = "TriangleTeleport";
        // In meters for a player of normal size. Real controllers bump into each other before the fingers touch.
        private const float Together = 0.085f, Apart = 0.05f, Closest = 0.12f, Furthest = 0.75f, Reach = 60f, Wander = 1.2f;
        public static float HoldTime = 1f;

        private static LineRenderer line;
        private static Transform marker, filled;
        private static Vector3 target;
        private static float held;
        private static bool done;

        public static void Enable()
        {
            ToyWorld.Use(User);
            held = 0f;
            done = true;
        }

        public static void Disable()
        {
            Hide();
            if (line != null)
                Object.DestroyImmediate(line.gameObject);
            if (marker != null)
                Object.DestroyImmediate(marker.gameObject);
            ToyWorld.Drop(User);
        }

        private static void Hide()
        {
            held = 0f;
            if (line != null)
                line.enabled = false;
            if (marker != null)
                marker.gameObject.SetActive(false);
        }

        /// <summary>Whether four fingertips make a triangle you look through. Everything is for a player of normal size.</summary>
        public static bool IsTriangle(Vector3 leftIndex, Vector3 rightIndex, Vector3 leftThumb, Vector3 rightThumb, Vector3 eye, Vector3 look, float easier, out Vector3 middle)
        {
            Vector3 top = (leftIndex + rightIndex) * 0.5f, bottom = (leftThumb + rightThumb) * 0.5f;
            middle = (top + bottom) * 0.5f;
            Vector3 way = middle - eye;
            float away = way.magnitude;
            return (leftIndex - rightIndex).magnitude < Together * easier && (leftThumb - rightThumb).magnitude < Together * easier
                && (leftIndex - leftThumb).magnitude > Apart && (rightIndex - rightThumb).magnitude > Apart
                && away > Closest && away < Furthest && Vector3.Dot(way / away, look) > 0.88f
                // Seen from the eye it is open, not edge on
                && Vector3.Cross(top - bottom, way / away).magnitude > Apart * 0.6f;
        }

        private static bool Making(out Vector3 from, out Vector3 way, out float scale)
        {
            Transform eye = ToyPlayer.Camera;
            scale = ToyPlayer.Scale;
            (from, way) = (eye.position, eye.forward);
            if (!DesktopHands.InVR)
                return DesktopHands.Key(Key.T);

            VRRig rig = References.LocalRig;
            if (!rig.enabled || Frontend.Settings.menu != null || References.Player.isClimbing || ToyPlayer.Grip(true) || ToyPlayer.Grip(false) || ToyPlayer.Trigger(true) || ToyPlayer.Trigger(false)
                || References.Player.IsHandTouching(true) || References.Player.IsHandTouching(false))
                return false;
            Vector3 leftIndex = Tip(rig.leftIndex.fingerBone3, 0.03f), rightIndex = Tip(rig.rightIndex.fingerBone3, 0.03f), leftThumb = Tip(rig.leftThumb.fingerBone2, 0.025f), rightThumb = Tip(rig.rightThumb.fingerBone2, 0.025f);
            if (!IsTriangle(leftIndex / scale, rightIndex / scale, leftThumb / scale, rightThumb / scale, from / scale, way, held > 0f ? 1.3f : 1f, out Vector3 middle))
                return false;
            way = (middle * scale - from).normalized;
            line = line != null ? line : MakeLine();
            line.enabled = true;
            line.widthMultiplier = 0.006f * scale;
            line.SetPosition(0, (leftIndex + rightIndex) * 0.5f);
            line.SetPosition(1, leftThumb);
            line.SetPosition(2, rightThumb);
            return true;
        }

        private static Vector3 Tip(Transform bone, float length) => bone.TransformPoint(0f, length, 0f);

        public static void Update()
        {
            if (!ToyPlayer.Ready)
                return;
            if (HandPoses.RealTag || !Making(out Vector3 from, out Vector3 way, out float scale))
            {
                done = false;
                Hide();
                return;
            }
            // One trip for each triangle
            if (done || !Find(from, way, scale, out Vector3 spot, out Vector3 normal, out Vector3 body))
            {
                Hide();
                return;
            }

            if (held > 0f && (spot - target).magnitude > Wander * scale + (spot - from).magnitude * 0.06f)
                held = 0f;
            target = held > 0f ? Vector3.Lerp(target, spot, 1f - Mathf.Exp(-8f * Time.deltaTime)) : spot;
            held += Time.deltaTime;
            Show(target, normal, scale);
            if (DesktopHands.InVR && Time.frameCount % 9 == 0)
            {
                ToyPlayer.Vibrate(true, 0.15f + 0.4f * held / HoldTime, 0.05f);
                ToyPlayer.Vibrate(false, 0.15f + 0.4f * held / HoldTime, 0.05f);
            }
            if (held < HoldTime)
                return;

            done = true;
            Hide();
            ToyWorld.Play("swing", body, 0.5f, 1.4f);
            LocalPlayer.TeleportPlayer(body);
            References.Rigidbody.linearVelocity = Vector3.zero;
            ToyPlayer.Vibrate(true, 2f, 0.12f);
            ToyPlayer.Vibrate(false, 2f, 0.12f);
        }

        // Only where you fit
        private static bool Find(Vector3 from, Vector3 way, float scale, out Vector3 spot, out Vector3 normal, out Vector3 body)
        {
            spot = body = default;
            normal = Vector3.up;
            if (!Physics.Raycast(from, way, out RaycastHit hit, Reach * Mathf.Max(1f, scale), References.Player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore))
                return false;
            (spot, normal) = (hit.point, hit.normal);
            float room = 0.3f * scale, up = normal.y > 0.5f ? 1f * scale : 0.45f * scale;
            body = spot + (normal.y > 0.5f ? Vector3.up : normal) * up;
            return !Physics.CheckSphere(body, room, References.Player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore);
        }

        private static LineRenderer MakeLine()
        {
            LineRenderer made = new GameObject("iiMenu_Triangle").AddComponent<LineRenderer>();
            made.transform.SetParent(ToyWorld.Root, false);
            made.sharedMaterial = AnimeFx.LineMaterial;
            made.positionCount = 3;
            made.loop = true;
            made.numCornerVertices = 3;
            made.startColor = made.endColor = new Color(0.5f, 0.9f, 1f, 0.9f);
            return made;
        }

        // A ring on the floor that fills up
        private static void Show(Vector3 spot, Vector3 normal, float scale)
        {
            if (marker == null)
            {
                marker = Ring("iiMenu_TriangleSpot", ToyWorld.Root, 0.42f, 0.5f, ToyKit.Rgb(130, 230, 255));
                filled = Ring("Fill", marker, 0f, 0.4f, ToyKit.Rgb(70, 170, 220));
            }
            marker.gameObject.SetActive(true);
            marker.SetPositionAndRotation(spot + normal * (0.02f * scale), Quaternion.FromToRotation(Vector3.up, normal));
            marker.localScale = Vector3.one * Mathf.Max(scale, (spot - ToyPlayer.Camera.position).magnitude * 0.06f);
            float part = Mathf.Clamp01(held / HoldTime);
            filled.localScale = new Vector3(part, 1f, part);
        }

        private static Transform Ring(string name, Transform parent, float inner, float outer, Color32 color)
        {
            const int sides = 32;
            ToyMesh mesh = new ToyMesh();
            Vector3 At(int i, float radius) => new Vector3(Mathf.Cos(Mathf.PI * 2f * i / sides), 0f, Mathf.Sin(Mathf.PI * 2f * i / sides)) * radius;
            for (int i = 0; i < sides; i++)
                mesh.Quad(At(i, inner), At(i + 1, inner), At(i + 1, outer), At(i, outer), color, true);
            return mesh.Make(name, parent).transform;
        }
    }
}
