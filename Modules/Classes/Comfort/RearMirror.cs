/*
 * ii's Stupid Menu  Modules/Classes/Comfort/RearMirror.cs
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
using iiMenu.Core;
using UnityEngine;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Modules.Classes.Comfort
{
    /// <summary>A small car mirror above your view or on your wrist. It only draws while you look at it, and goes dark when you look away.</summary>
    public static class RearMirror
    {
        private const float Wide = 0.3f, Tall = 0.09f, Away = 0.5f, Raise = 24f;

        public static readonly string[] PlaceNames = { "Above View", "Left Wrist", "Right Wrist" };
        public static int Place;
        public static float Size = 1f;

        private static GameObject root;
        private static Transform glass;
        private static Material picture;
        private static RenderTexture texture;
        private static Camera camera;
        private static float drawnAt, bright, yaw;
        private static bool looking, placed;

        public static void Enable()
        {
            looking = placed = false;
            bright = 0f;
            drawnAt = -1f;
            Application.onBeforeRender -= Frame;
            Application.onBeforeRender += Frame;
        }

        public static void Disable()
        {
            Application.onBeforeRender -= Frame;
            ToyPlayer.RemoveCamera(camera);
            camera = null;
            if (root != null) Object.Destroy(root);
            root = null;
        }

        private static void Build()
        {
            root = new GameObject("iiMenu_RearMirror");
            Object.DontDestroyOnLoad(root);
            texture = new RenderTexture(832, 250, 24) { name = "iiMenu_RearMirror", antiAliasing = 2 };
            camera = ToyPlayer.MakeCamera("iiMenu_RearMirrorCamera", null, texture);
            camera.ResetAspect();
            Object.DontDestroyOnLoad(camera.gameObject);

            // Left and right are swapped like in a real mirror
            picture = new Material(ToyPlayer.UnlitShader) { mainTexture = texture, mainTextureScale = new Vector2(-1f, 1f), mainTextureOffset = new Vector2(1f, 0f), color = Color.black };

            ToyModels.CarMirror(Wide, Tall).Make("Frame", root.transform);

            GameObject front = new GameObject("Glass");
            glass = front.transform;
            glass.SetParent(root.transform, false);
            glass.localScale = new Vector3(Wide, Tall, 1f);
            Mesh shape = Rounded(Wide, Tall, Tall * 0.33f);
            front.AddComponent<MeshFilter>().sharedMesh = shape;
            MeshRenderer look = front.AddComponent<MeshRenderer>();
            look.sharedMaterial = picture;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            look.receiveShadows = false;

            foreach (Object asset in new Object[] { texture, picture, shape })
                OwnedAssets.Track(root, asset);
        }

        /// <summary>A flat picture with round corners, one wide and one tall like a quad.</summary>
        private static Mesh Rounded(float wide, float tall, float corner)
        {
            const int steps = 10;
            Vector3[] points = new Vector3[steps * 4];
            Vector2[] uvs = new Vector2[points.Length];
            int[] triangles = new int[(points.Length - 2) * 3];
            for (int i = 0; i < points.Length; i++)
            {
                int part = i / steps;
                float angle = -(part + i % steps / (steps - 1f)) * Mathf.PI * 0.5f;
                points[i] = new Vector3(((part == 0 || part == 3 ? 0.5f : -0.5f) * (wide - corner * 2f) + Mathf.Cos(angle) * corner) / wide, ((part > 1 ? 0.5f : -0.5f) * (tall - corner * 2f) + Mathf.Sin(angle) * corner) / tall, 0f);
                uvs[i] = new Vector2(points[i].x + 0.5f, points[i].y + 0.5f);
                if (i < 2) continue;
                triangles[(i - 2) * 3 + 1] = i - 1;
                triangles[(i - 2) * 3 + 2] = i;
            }
            Mesh mesh = new Mesh { name = "iiMenu_Mirror", vertices = points, uv = uvs, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void Frame()
        {
            if (!ToyPlayer.Ready) return;
            bool vr = DesktopHands.InVR;
            Camera view = vr ? References.MainCamera : TPC;
            if (view == null || !view.isActiveAndEnabled) return;
            if (root == null || camera == null) Build();

            Transform head = view.transform;
            float scale = vr ? ToyPlayer.Scale : 1f, delta = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Vector3 up = vr ? ToyPlayer.Camera.parent.up : head.up;
            bool wrist = vr && Place > 0;
            Move(head, up, scale, delta, vr, wrist);

            // On the computer it is always on the screen. In the headset only a glance at it counts.
            Vector3 toGlass = root.transform.position - head.position;
            float angle = Vector3.Angle(head.forward, toGlass);
            looking = !vr || root.activeSelf && angle < (looking ? 25f : 21f) && (!wrist || toGlass.magnitude < 0.6f * scale);
            bright = Mathf.MoveTowards(bright, looking ? 1f : 0.12f, delta * 6f);
            picture.color = drawnAt < 0f ? Color.black : new Color(bright, bright, bright, 1f);
            if (!looking || Time.unscaledTime < drawnAt + 1f / 45f) return;

            drawnAt = Time.unscaledTime;
            Vector3 back = -Vector3.ProjectOnPlane(Look(head, up), up).normalized, eyes = References.HeadCollider.transform.position;
            camera.transform.SetPositionAndRotation(eyes + back * (0.2f * References.Player.scale), Quaternion.LookRotation(back, up));
            camera.nearClipPlane = 0.02f * References.Player.scale;
            camera.farClipPlane = References.MainCamera.farClipPlane;
            camera.cullingMask = References.MainCamera.cullingMask;
            camera.fieldOfView = 34f;
            camera.Render();
        }

        // Straight up or down has no direction, the top of the head does
        private static Vector3 Look(Transform head, Vector3 up) => Mathf.Abs(Vector3.Dot(head.forward, up)) < 0.95f ? head.forward : head.up * -Mathf.Sign(Vector3.Dot(head.forward, up));

        private static void Move(Transform head, Vector3 up, float scale, float delta, bool vr, bool wrist)
        {
            float size = Size * scale;
            Vector3 position;
            if (wrist)
            {
                ToyPlayer.Hand(Place == 1, out Vector3 hand, out _);
                position = hand + up * (0.11f * scale);
                size *= 0.6f;
            }
            else if (vr)
            {
                // It turns with your head but never tilts with it, so you look up to see it like in a car
                Vector3 ahead = Quaternion.Inverse(ToyPlayer.Camera.parent.rotation) * Look(head, up);
                float wanted = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
                yaw = placed ? Mathf.LerpAngle(yaw, wanted, 1f - Mathf.Exp(-delta * 9f)) : wanted;
                placed = true;
                position = head.position + ToyPlayer.Camera.parent.rotation * Quaternion.Euler(-Raise, yaw, 0f) * Vector3.forward * (Away * scale);
            }
            else
            {
                float half = head.GetComponent<Camera>().fieldOfView * 0.5f;
                size *= Mathf.Tan(half * Mathf.Deg2Rad) * 1.7f;
                position = head.position + head.rotation * new Vector3(0f, Mathf.Tan(half * Mathf.Deg2Rad) * Away - Tall * 0.7f * size, Away);
            }
            root.transform.SetPositionAndRotation(position, vr ? Quaternion.LookRotation(position - head.position, up) : head.rotation);
            root.transform.localScale = Vector3.one * size;
        }
    }
}
