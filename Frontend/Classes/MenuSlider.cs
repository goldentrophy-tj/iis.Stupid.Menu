/*
 * ii's Stupid Menu  Frontend/Classes/MenuSlider.cs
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

using iiMenu.Modules;
using UnityEngine;
using UnityEngine.InputSystem;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Frontend.Classes
{
    public class MenuSlider : MonoBehaviour
    {
        public static Ray? PointerRay;
        public static bool PointerDown;

        public Module module;
        public Transform fill;
        public GameObject rounded;
        public float bevel;

        private BoxCollider track;
        private bool dragging;
        private bool armed;
        private int lastValue = int.MinValue;

        private void Awake() =>
            track = GetComponent<BoxCollider>();

        private void Update()
        {
            if (module?.getSlider == null || module.setSlider == null || track == null || menu == null || joystickMenu)
                return;

            var (min, max, current) = module.getSlider();
            if (max <= min)
                return;

            Vector3? point = Sample();
            if (point.HasValue)
            {
                float t = Mathf.Clamp01(0.5f - transform.InverseTransformPoint(point.Value).y);
                int value = min + Mathf.RoundToInt(t * (max - min));
                if (value != current)
                {
                    module.setSlider(value);
                    current = value;
                }
            }

            if (current != lastValue)
            {
                lastValue = current;
                SetFill((current - min) / (float)(max - min));
            }
        }

        private void SetFill(float t)
        {
            if (fill == null)
                return;

            float width = transform.localScale.y;
            float length = Mathf.Max(width * t, 0.0001f);
            fill.localScale = new Vector3(fill.localScale.x, length, fill.localScale.z);
            fill.localPosition = new Vector3(fill.localPosition.x, transform.localPosition.y + width * 0.5f - length * 0.5f, fill.localPosition.z);

            if (rounded == null)
                return;

            bool visible = length > bevel * 3f;
            rounded.SetActive(visible);
            if (!visible)
                return;

            Vector3 size = fill.localScale;
            rounded.transform.localPosition = fill.localPosition;
            rounded.GetComponent<MeshFilter>().sharedMesh = Core.GetRoundedMenuMesh(size.x / 2f, size.y / 2f, size.z / 2f, bevel * 1.275f, bevel);
        }

        private Vector3? Sample()
        {
            bool mouseDown = isOnPC && TPC != null && Mouse.current != null && Mouse.current.leftButton.isPressed;
            Ray? ray = mouseDown ? TPC.ScreenPointToRay(Mouse.current.position.ReadValue()) : PointerDown ? PointerRay : null;

            if (ray.HasValue)
            {
                if (!dragging && !track.Raycast(ray.Value, out _, 512f))
                    return null;

                dragging = true;
                return new Plane(transform.right, transform.position).Raycast(ray.Value, out float distance) ? ray.Value.GetPoint(distance) : (Vector3?)null;
            }

            dragging = false;

            if (buttonCollider != null)
            {
                Vector3 hand = buttonCollider.transform.position;
                float radius = buttonCollider.radius * buttonCollider.transform.lossyScale.x;

                // Plain math on the transform: ClosestPoint reads the physics copy of the collider, which is stale on the frame the menu spawns
                Vector3 local = transform.InverseTransformPoint(hand);
                Vector3 nearest = transform.TransformPoint(new Vector3(Mathf.Clamp(local.x, -0.5f, 0.5f), Mathf.Clamp(local.y, -0.5f, 0.5f), Mathf.Clamp(local.z, -0.5f, 0.5f)));
                if ((nearest - hand).sqrMagnitude > radius * radius)
                {
                    armed = true;
                    return null;
                }

                // A hand already on the slider when the menu spawns must leave it before it can move the value
                return armed ? hand : (Vector3?)null;
            }

            return null;
        }
    }
}
