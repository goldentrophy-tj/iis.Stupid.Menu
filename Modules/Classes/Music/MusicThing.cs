/*
 * ii's Stupid Menu  Modules/Classes/Music/MusicThing.cs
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
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Music
{
    /// <summary>Something that stands in the world. Its owner carries it with grip and sets it down, and for everyone else it follows what the owner sends.</summary>
    public sealed class MusicThing
    {
        public readonly Transform root;
        private readonly ToyGrab grab;
        private readonly bool mine, falls;
        private MusicPlace goal;
        private float fallSpeed, floor, sendAt;
        private bool held, dropping, unsent;

        public bool Held => held;

        /// <summary>The middle and half size are of the part that can be grabbed. Things that fall have their feet at zero.</summary>
        public MusicThing(string name, bool mine, bool falls, Vector3 middle, Vector3 half, float smallest = 1f, float biggest = 1f)
        {
            root = new GameObject(name).transform;
            root.SetParent(ToyWorld.Root, false);
            this.mine = mine;
            this.falls = falls;
            grab = new ToyGrab { center = middle, half = half, smallest = smallest, biggest = biggest };
        }

        public MusicPlace Place
        {
            get => new MusicPlace(root);
            set
            {
                goal = value;
                if (mine || root.position == Vector3.zero || (root.position - value.position).sqrMagnitude > 25f)
                    Snap();
            }
        }

        public void Snap()
        {
            root.SetPositionAndRotation(goal.position, goal.rotation);
            root.localScale = Vector3.one * goal.scale;
        }

        /// <summary>Puts it in front of you, not behind a wall. Height is above your head.</summary>
        public void Summon(float distance, float height)
        {
            Vector3 spot = ToyProp.Ahead(0f, distance * ToyPlayer.Scale, out Vector3 forward);
            spot.y = ToyPlayer.Head.y;
            dropping = false;
            root.localScale = Vector3.one * ToyPlayer.Scale;
            root.SetPositionAndRotation(spot + Vector3.up * (height * ToyPlayer.Scale), Quaternion.LookRotation(forward));
            unsent = true;
            sendAt = 0f;
        }

        /// <summary>True when the others should be told where it is, and settled when it stays there.</summary>
        public bool Update(bool canGrab, out bool settled)
        {
            settled = false;
            if (!mine)
            {
                float blend = 1f - Mathf.Exp(-12f * Time.deltaTime);
                root.SetPositionAndRotation(Vector3.Lerp(root.position, goal.position, blend), Quaternion.Slerp(root.rotation, goal.rotation, blend));
                root.localScale = Vector3.one * Mathf.Lerp(root.localScale.x, goal.scale, blend);
                return false;
            }

            grab.Update(root, canGrab);
            bool was = held;
            held = grab.Hand >= 0;
            if (held)
            {
                dropping = false;
                unsent = true;
            }
            else if (was && falls)
                StartFall();
            if (dropping)
                Fall();

            settled = !held && !dropping;
            if (!unsent || Time.unscaledTime < sendAt && !settled)
                return false;
            sendAt = Time.unscaledTime + 0.12f;
            unsent = !settled;
            return true;
        }

        private void StartFall()
        {
            unsent = true;
            Vector3 flat = Vector3.ProjectOnPlane(root.forward, Vector3.up);
            root.rotation = Quaternion.LookRotation(flat.sqrMagnitude > 0.001f ? flat : Vector3.forward);
            Vector3 from = root.position + Vector3.up * (0.25f * root.localScale.x);
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit ground, 60f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                return;
            floor = ground.point.y;
            fallSpeed = 0f;
            dropping = true;
        }

        private void Fall()
        {
            fallSpeed += 9.8f * Time.deltaTime;
            Vector3 position = root.position;
            position.y -= fallSpeed * Time.deltaTime;
            if (position.y <= floor)
            {
                position.y = floor;
                dropping = false;
                ToyWorld.Play("thud", position, Mathf.Clamp(fallSpeed * 0.12f, 0.1f, 0.6f), share: null);
            }
            root.position = position;
        }

        public void Remove()
        {
            grab.Release();
            if (root != null)
                Object.Destroy(root.gameObject);
        }

        /// <summary>Where the mouse points while you play without a headset and no menu is open.</summary>
        public static bool MouseRay(out Ray ray)
        {
            ray = default;
            if (DesktopHands.InVR || Frontend.Settings.TPC == null || Mouse.current == null || Frontend.Settings.menu != null || Frontend.Keyboard.inTextInput || !Application.isFocused)
                return false;
            ray = Frontend.Settings.TPC.ScreenPointToRay(Mouse.current.position.ReadValue());
            return true;
        }

        public static bool Clicked(out Ray ray) => MouseRay(out ray) && Mouse.current.leftButton.wasPressedThisFrame;
        public static bool Pressed(out Ray ray) => MouseRay(out ray) && Mouse.current.leftButton.isPressed;
    }
}
