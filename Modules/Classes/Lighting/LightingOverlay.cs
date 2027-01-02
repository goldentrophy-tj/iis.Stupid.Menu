/*
 * ii's Stupid Menu  Modules/Classes/Lighting/LightingOverlay.cs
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

using System.Collections.Generic;
using iiMenu.Libraries.Interface;
using UnityEngine;

namespace iiMenu.Modules.Classes.Lighting
{
    /// <summary>Keeps the menu, notifications and HUDs on the layer the shaders leave alone.</summary>
    public static class LightingOverlay
    {
        private static readonly List<GameObject> tracked = new List<GameObject>();
        private static readonly List<Renderer> renderers = new List<Renderer>();
        private static readonly List<Canvas> canvases = new List<Canvas>();
        private static int lastFrame;

        public static void Track(GameObject root)
        {
            tracked.RemoveAll(entry => entry == null);
            tracked.Add(root);
        }

        // The menu is rebuilt on every press, so this runs right before each frame is drawn
        public static void Refresh()
        {
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;

            Move(Frontend.Settings.menu);
            Move(Frontend.Keyboard.VRKeyboard);
            if (Notifications.Instance != null)
                Move(Notifications.Instance.canvas);
            foreach (GameObject root in tracked)
                Move(root);
        }

        private static void Move(GameObject root)
        {
            if (root == null || !root.activeInHierarchy) return;

            root.GetComponentsInChildren(renderers);
            foreach (Renderer renderer in renderers)
                Move(renderer);

            root.GetComponentsInChildren(canvases);
            foreach (Canvas canvas in canvases)
                Move(canvas);
        }

        private static void Move(Component part)
        {
            GameObject target = part.gameObject;
            if (((1 << target.layer) & LightingPass.OverlayMask) == 0 && !target.TryGetComponent(out Collider _))
                target.layer = LightingPass.OverlayLayer;
        }
    }
}
