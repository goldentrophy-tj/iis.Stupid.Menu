/*
 * ii's Stupid Menu  Modules/Classes/Social/SocialPanel.cs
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

using iiMenu.Modules.Classes.Toys;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Social
{
    /// <summary>A panel in front of you that you can carry with grip and press with a finger or the mouse.</summary>
    public sealed class SocialPanel
    {
        private readonly string name;
        private readonly Vector2 size;
        private readonly float width;
        private readonly Transform holder;
        private readonly ToyGrab grab;

        public ToyPanel Panel { get; private set; }

        public SocialPanel(string name, Vector2 size, float width)
        {
            this.name = name;
            this.size = size;
            this.width = width;
            holder = new GameObject($"iiMenu_{name}").transform;
            holder.SetParent(ToyWorld.Root, false);
            grab = new ToyGrab { smallest = 0.4f, biggest = 3f, center = Vector3.zero, half = new Vector3(width * 0.5f, width * 0.5f * size.y / size.x, 0.03f) };
        }

        /// <summary>Throws away what is on the panel, so it can be filled again.</summary>
        public Transform Clear()
        {
            Panel?.Remove();
            Panel = new ToyPanel(name, holder, size, width);
            Transform page = Panel.Page("Page");
            Panel.Box(page, new Rect(Vector2.zero, size), corner: 30f);
            return page;
        }

        public void Summon(float away = 0.6f, float down = 0.06f)
        {
            Vector3 forward = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up);
            forward = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;
            float scale = ToyPlayer.Scale;
            grab.Release();
            holder.SetPositionAndRotation(ToyPlayer.Head + forward * (away * scale) + Vector3.down * (down * scale), Quaternion.LookRotation(forward));
            holder.localScale = Vector3.one * scale;
        }

        public float Away => Vector3.Distance(holder.position, ToyPlayer.Head) / Mathf.Max(ToyPlayer.Scale, 0.01f);

        public void Update()
        {
            grab.Update(holder);
            if (!XRSettings.isDeviceActive && Frontend.Settings.menu == null && Frontend.Settings.TPC != null && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                Panel.Click(Frontend.Settings.TPC.ScreenPointToRay(Mouse.current.position.ReadValue()));
            Panel.Update(grab.Hand);
        }

        public void Remove()
        {
            grab.Release();
            Panel?.Remove();
            if (holder != null)
                Object.Destroy(holder.gameObject);
        }
    }
}
