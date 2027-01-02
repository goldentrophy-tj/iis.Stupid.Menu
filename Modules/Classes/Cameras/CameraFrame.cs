/*
 * ii's Stupid Menu  Modules/Classes/Camera/CameraFrame.cs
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

using iiMenu.Modules.Categories;
using UnityEngine;
using UnityEngine.UI;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Modules.Classes.Cameras
{
    /// <summary>The shape of the picture on the computer screen: all of it, 9:16 or 1:1.</summary>
    public static class CameraFrame
    {
        public static readonly string[] Names = { "Full", "9:16", "1:1" };
        public static int mode;
        public static bool resizeWindow;

        private static GameObject bars;
        private static RectTransform first, second;
        private static Vector2Int asked;
        private static (int width, int height, FullScreenMode mode)? window;

        /// <summary>Width divided by height of the picture.</summary>
        public static float Aspect => mode switch { 1 => 9f / 16f, 2 => 1f, _ => 16f / 9f };

        public static bool Active { get; private set; }

        /// <summary>The part of the screen the picture is in, from 0 to 1. The full screen while no camera uses a frame.</summary>
        public static Rect Area
        {
            get
            {
                if (!Active || mode == 0 || Screen.height == 0) return new Rect(0f, 0f, 1f, 1f);

                float shape = Aspect / (Screen.width / (float)Screen.height);
                // A resized window can be a pixel off
                if (Mathf.Abs(shape - 1f) < 0.005f) return new Rect(0f, 0f, 1f, 1f);
                return shape < 1f ? new Rect((1f - shape) / 2f, 0f, shape, 1f) : new Rect(0f, (1f - 1f / shape) / 2f, 1f, 1f / shape);
            }
        }

        public static void Apply()
        {
            if (TPC == null) return;

            Active = mode != 0;
            UpdateWindow();

            Rect area = Area;
            if (TPC.rect != area)
                TPC.rect = area;

            bool full = area.width >= 1f && area.height >= 1f;
            if (full)
            {
                if (bars != null) bars.SetActive(false);
                return;
            }

            if (bars == null)
            {
                bars = Important.DesktopCanvas("iiMenu_CameraFrame");
                bars.GetComponent<Canvas>().sortingOrder = -2;
                first = Bar();
                second = Bar();
            }
            if (!bars.activeSelf) bars.SetActive(true);

            bool sides = area.width < 1f;
            first.anchorMax = sides ? new Vector2(area.xMin, 1f) : new Vector2(1f, area.yMin);
            second.anchorMin = sides ? new Vector2(area.xMax, 0f) : new Vector2(0f, area.yMax);
        }

        private static RectTransform Bar()
        {
            Image image = new GameObject("Bar", typeof(RectTransform)).AddComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = false;
            RectTransform rect = image.rectTransform;
            rect.SetParent(bars.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        /// <summary>Gives the menu the whole screen for a moment. The window keeps its size.</summary>
        public static void Pause()
        {
            Active = false;
            if (TPC != null) TPC.rect = new Rect(0f, 0f, 1f, 1f);
            if (bars != null) bars.SetActive(false);
        }

        public static void Clear()
        {
            Pause();
            if (bars != null) Object.Destroy(bars);
            bars = null;
            RestoreWindow();
        }

        private static void UpdateWindow()
        {
            if (!Active || !resizeWindow)
            {
                RestoreWindow();
                return;
            }

            int height = Mathf.RoundToInt(Display.main.systemHeight * 0.85f);
            Vector2Int size = new Vector2Int(Mathf.RoundToInt(height * Aspect), height);
            if (size == asked) return;

            if (window == null)
            {
                window = (Screen.width, Screen.height, Screen.fullScreenMode);
                Application.quitting += RestoreWindow;
            }
            asked = size;
            Screen.SetResolution(size.x, size.y, FullScreenMode.Windowed);
        }

        private static void RestoreWindow()
        {
            if (window == null) return;
            Application.quitting -= RestoreWindow;
            (int width, int height, FullScreenMode old) = window.Value;
            window = null;
            asked = default;
            Screen.SetResolution(width, height, old);
        }
    }
}
