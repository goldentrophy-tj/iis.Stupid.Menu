/*
 * ii's Stupid Menu  Libraries/Interface/ProfilePicture.cs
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


using iiMenu.Core;
using UnityEngine;
using UnityEngine.Rendering;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Libraries.Interface
{
    // A live portrait of the local gorilla's head, rendered by a small camera that sits in front of it
    public static class ProfilePicture
    {
        private static RenderTexture texture;
        private static Camera portraitCamera;
        private static Sprite circle;
        private static bool subscribed;
        private static GameObject hiddenFor;
        private static Renderer[] menuRenderers = new Renderer[0];

        public static Texture Texture
        {
            get
            {
                Ensure();
                return texture;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (circle != null)
                    return circle;

                const int size = 128;
                Texture2D mask = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f));
                        mask.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(size / 2f - distance)));
                    }

                mask.Apply();
                return circle = Sprite.Create(mask, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            }
        }

        private static void Ensure()
        {
            if (texture == null)
                texture = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32);

            if (!subscribed)
            {
                subscribed = true;
                RenderPipelineManager.beginCameraRendering += (_, camera) => HideMenu(camera, true);
                RenderPipelineManager.endCameraRendering += (_, camera) => HideMenu(camera, false);
            }

            if (portraitCamera != null || References.LocalRig == null || References.LocalRig.headMesh == null)
                return;

            GameObject cameraObject = new GameObject("iiMenu_ProfileCamera");
            cameraObject.transform.SetParent(References.LocalRig.headMesh.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 0.04f, 0.6f);
            cameraObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            portraitCamera = cameraObject.AddComponent<Camera>();
            portraitCamera.targetTexture = texture;
            portraitCamera.clearFlags = CameraClearFlags.SolidColor;
            portraitCamera.backgroundColor = new Color(0.1f, 0.24f, 0.28f, 1f);
            portraitCamera.fieldOfView = 30f;
            portraitCamera.nearClipPlane = 0.05f;
            portraitCamera.farClipPlane = 0.95f;
            portraitCamera.depth = -50f;
        }

        // The menu is usually between the camera and the head, so its own meshes are left out of the portrait
        private static void HideMenu(Camera camera, bool hide)
        {
            if (camera != portraitCamera || portraitCamera == null)
                return;

            if (hide && menu != null && hiddenFor != menu)
            {
                hiddenFor = menu;
                menuRenderers = menu.GetComponentsInChildren<Renderer>(true);
            }

            foreach (Renderer renderer in menuRenderers)
                if (renderer != null)
                    renderer.forceRenderingOff = hide;
        }

        public static void SetActive(bool active)
        {
            if (portraitCamera != null)
                portraitCamera.enabled = active;
        }
    }
}
