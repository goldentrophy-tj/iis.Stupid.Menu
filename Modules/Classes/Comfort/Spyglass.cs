/*
 * ii's Stupid Menu  Modules/Classes/Comfort/Spyglass.cs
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

using iiMenu.Core;
using UnityEngine;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Modules.Classes
{
    /// <summary>A brass telescope you hold to your eye. Its camera only draws while an eye is right behind it.</summary>
    public static class Spyglass
    {
        private const string User = "Spyglass";
        private const float LensRadius = 0.021f, EyeGap = 0.032f, Behind = 0.16f, Snap = 0.1f, RingAt = 0.25f;
        public const float MinZoom = 2f, MaxZoom = 12f;

        private static readonly Color32 brass = new Color32(196, 148, 62, 255), darkBrass = new Color32(132, 92, 38, 255), leather = new Color32(84, 46, 28, 255), glass = new Color32(26, 38, 52, 255);

        private static GameObject model, ring;
        private static MeshRenderer lens;
        private static Mesh lensMesh;
        private static Material picture;
        private static RenderTexture texture;
        private static Camera camera;
        private static Quaternion turn, lastTwist;
        private static float zoom = 4f, raised, drawnAt, ringTurn, clicked;
        private static int hand = -1, twisting = -1, eye;
        private static bool hooked;

        public static void Enable()
        {
            if (hooked) return;
            hooked = true;
            hand = twisting = -1;
            Application.onBeforeRender += Frame;
        }

        public static void Disable()
        {
            Application.onBeforeRender -= Frame;
            hooked = false;
            hand = twisting = -1;
            Clear();
            ToyWorld.Drop(User);
        }

        private static void Clear()
        {
            ToyPlayer.RemoveCamera(camera);
            if (model != null) Object.Destroy(model);
            if (texture != null)
            {
                texture.Release();
                Object.Destroy(texture);
            }
            if (lensMesh != null) Object.Destroy(lensMesh);
            if (picture != null) Object.Destroy(picture);
            camera = null;
            model = ring = null;
            texture = null;
            lensMesh = null;
            picture = null;
        }

        public static void Update()
        {
            bool leftGrip = ToyPlayer.Grip(true), rightGrip = ToyPlayer.Grip(false);
            if (hand >= 0 && !(hand == 0 ? leftGrip : rightGrip))
            {
                hand = twisting = -1;
                if (model != null) model.SetActive(false);
            }
            if (hand >= 0 || !leftGrip && !rightGrip || !ToyPlayer.Ready) return;

            if (model == null) Build();
            hand = rightGrip ? 1 : 0;
            raised = 0f;
            drawnAt = -1f;
            ToyPlayer.Hand(hand == 0, out _, out turn);
            model.SetActive(true);
        }

        // Here and not earlier, because the head and hands get their last positions right before drawing
        private static void Frame()
        {
            if (hand < 0 || model == null || !ToyPlayer.Ready) return;
            float scale = ToyPlayer.Scale, delta = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool vr = DesktopHands.InVR;
            model.transform.localScale = Vector3.one * scale;
            Zoom(vr, scale, delta);

            Vector3 position, at;
            if (vr)
            {
                ToyPlayer.Hand(hand == 0, out Vector3 held, out Quaternion aim);
                // The further it zooms, the more a shaking hand would show
                turn = Quaternion.Slerp(turn, aim, 1f - Mathf.Exp(-Mathf.Lerp(30f, 7f, Mathf.InverseLerp(MinZoom, MaxZoom, zoom)) * delta));
                position = held - turn * Vector3.forward * (Behind * scale);

                Camera headset = References.MainCamera;
                Vector3 left = Eye(headset, Camera.StereoscopicEye.Left), right = Eye(headset, Camera.StereoscopicEye.Right);
                if (raised <= 0f) eye = (left - position).sqrMagnitude < (right - position).sqrMagnitude ? 0 : 1;
                at = eye == 0 ? left : right;

                bool close = Vector3.Distance(at, position) < (raised > 0f ? Snap * 1.5f : Snap) * scale && Vector3.Dot(headset.transform.forward, turn * Vector3.forward) > (raised > 0f ? 0.6f : 0.75f);
                raised = Mathf.MoveTowards(raised, close ? 1f : 0f, delta * 7f);
                position = Vector3.Lerp(position, at + turn * Vector3.forward * (EyeGap * scale), Mathf.SmoothStep(0f, 1f, raised));
            }
            else
            {
                if (TPC == null || !TPC.isActiveAndEnabled) return;
                at = TPC.transform.position;
                turn = TPC.transform.rotation;
                raised = 1f;
                // Close enough to fill most of the screen
                position = at + turn * Vector3.forward * Mathf.Max(LensRadius * scale * 1.15f / Mathf.Tan(TPC.fieldOfView * 0.5f * Mathf.Deg2Rad), TPC.nearClipPlane * 1.2f);
            }

            model.transform.SetPositionAndRotation(position, turn);
            ring.transform.localRotation = Quaternion.Euler(0f, 0f, ringTurn);

            bool looking = raised > 0f;
            if (!looking) drawnAt = -1f;
            lens.sharedMaterial.color = drawnAt < 0f ? (Color)glass : Color.white;
            if (!looking || Time.unscaledTime < drawnAt + 1f / 60f) return;

            drawnAt = Time.unscaledTime;
            camera.transform.SetPositionAndRotation(at + turn * Vector3.forward * (0.05f * scale), turn);
            camera.nearClipPlane = 0.4f * scale;
            camera.farClipPlane = Mathf.Max(References.MainCamera.farClipPlane, 500f);
            camera.cullingMask = References.MainCamera.cullingMask;
            camera.fieldOfView = View(Vector3.Distance(at, position) / scale, zoom);
            camera.Render();
            lens.sharedMaterial.color = Color.white;
        }

        private static Vector3 Eye(Camera headset, Camera.StereoscopicEye side) => headset.stereoEnabled ? (Vector3)headset.GetStereoViewMatrix(side).inverse.GetColumn(3) : headset.transform.position;

        /// <summary>The angle the camera needs so things in the lens are exactly zoom times bigger than without it.</summary>
        public static float View(float gap, float zoom) => 2f * Mathf.Rad2Deg * Mathf.Atan(LensRadius / Mathf.Max(gap, 0.01f) / zoom);

        private static void Zoom(bool vr, float scale, float delta)
        {
            float change = 0f;
            if (!vr)
                change = Libraries.Controls.UnityInput.MouseScrollDelta.y * 0.15f;
            else
            {
                int other = 1 - hand;
                bool grip = ToyPlayer.Grip(other == 0);
                ToyPlayer.Hand(other == 0, out Vector3 point, out Quaternion rotation);
                Vector3 axis = model.transform.forward;
                if (!grip) twisting = -1;
                else if (twisting < 0 && Vector3.Distance(point, model.transform.TransformPoint(new Vector3(0f, 0f, RingAt))) < 0.14f * scale)
                {
                    twisting = other;
                    lastTwist = rotation;
                    ToyPlayer.Vibrate(other == 0, 0.4f, 0.04f);
                }
                if (twisting >= 0)
                {
                    float angle = Twist(rotation * Quaternion.Inverse(lastTwist), axis);
                    lastTwist = rotation;
                    ringTurn += angle;
                    // Turning it a quarter to the right makes things twice as big
                    change = -angle / 90f * 0.693f;
                }

                float stick = ToyPlayer.Stick(hand == 0).y;
                if (Mathf.Abs(stick) > 0.5f) change += stick * 1.2f * delta;
            }
            if (change == 0f) return;
            zoom = Mathf.Clamp(zoom * Mathf.Exp(change), MinZoom, MaxZoom);
            if (Mathf.Abs(zoom - clicked) < 0.5f) return;
            clicked = zoom;
            if (vr) ToyPlayer.Vibrate((twisting >= 0 ? twisting : hand) == 0, 0.25f, 0.02f);
        }

        /// <summary>How far a rotation turns around an axis, in degrees.</summary>
        public static float Twist(Quaternion rotation, Vector3 axis)
        {
            float angle = 2f * Mathf.Rad2Deg * Mathf.Atan2(Vector3.Dot(new Vector3(rotation.x, rotation.y, rotation.z), axis), rotation.w);
            return Mathf.DeltaAngle(0f, angle);
        }

        private static void Build()
        {
            ToyWorld.Use(User);
            model = new ToyMesh()
                .Tube(new Vector3(0f, 0f, 0.0005f), new Vector3(0f, 0f, 0.012f), 0.026f, 0.023f, darkBrass, 24, caps: false)
                .Tube(new Vector3(0f, 0f, 0.012f), new Vector3(0f, 0f, 0.02f), 0.023f, 0.017f, brass, 24, caps: false)
                .Tube(new Vector3(0f, 0f, 0.02f), new Vector3(0f, 0f, 0.12f), 0.017f, 0.017f, brass, 24, caps: false)
                .Tube(new Vector3(0f, 0f, 0.115f), new Vector3(0f, 0f, 0.125f), 0.0225f, 0.0225f, darkBrass, 24)
                .Tube(new Vector3(0f, 0f, 0.125f), new Vector3(0f, 0f, 0.225f), 0.021f, 0.021f, leather, 24, caps: false)
                .Tube(new Vector3(0f, 0f, 0.275f), new Vector3(0f, 0f, 0.35f), 0.0255f, 0.0255f, leather, 24, caps: false)
                .Tube(new Vector3(0f, 0f, 0.35f), new Vector3(0f, 0f, 0.375f), 0.029f, 0.031f, brass, 24, caps: false)
                .Tube(new Vector3(0f, 0f, 0.349f), new Vector3(0f, 0f, 0.35f), 0.0255f, 0.029f, darkBrass, 24, caps: false)
                .Tube(new Vector3(0f, 0f, 0.365f), new Vector3(0f, 0f, 0.3655f), 0.03f, 0.03f, glass, 24)
                .Make("iiMenu_Spyglass", ToyWorld.Root);

            ToyMesh grip = new ToyMesh().Tube(new Vector3(0f, 0f, 0.225f), new Vector3(0f, 0f, 0.275f), 0.0265f, 0.0265f, darkBrass, 24);
            for (int i = 0; i < 18; i++)
                grip.At(Vector3.zero, new Vector3(0f, 0f, i * 20f)).Box(new Vector3(0.027f, 0f, RingAt), new Vector3(0.004f, 0.0045f, 0.04f), brass);
            ring = grip.Make("Ring", model.transform);

            texture = new RenderTexture(768, 768, 24) { name = "iiMenu_Spyglass", antiAliasing = 2 };
            camera = ToyPlayer.MakeCamera("iiMenu_SpyglassCamera", ToyWorld.Root, texture);
            camera.ResetAspect();
            picture = new Material(ToyPlayer.UnlitShader) { mainTexture = texture, color = glass };
            picture.SetFloat("_Cull", 0f);
            lensMesh = Disc(40);
            lens = ToyKit.Quad("Lens", model.transform, picture);
            lens.GetComponent<MeshFilter>().sharedMesh = lensMesh;
            model.SetActive(false);
        }

        private static Mesh Disc(int sides)
        {
            Vector3[] points = new Vector3[sides + 1];
            Vector2[] uvs = new Vector2[sides + 1];
            int[] triangles = new int[sides * 3];
            uvs[0] = Vector2.one * 0.5f;
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                Vector2 way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                points[i + 1] = way * LensRadius;
                uvs[i + 1] = Vector2.one * 0.5f + way * 0.5f;
                triangles[i * 3 + 1] = (i + 1) % sides + 1;
                triangles[i * 3 + 2] = i + 1;
            }
            return new Mesh { name = "iiMenu_SpyglassLens", vertices = points, uv = uvs, triangles = triangles };
        }
    }
}
