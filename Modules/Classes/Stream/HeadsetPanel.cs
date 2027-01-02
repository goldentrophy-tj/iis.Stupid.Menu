/*
 * ii's Stupid Menu  Modules/Classes/Stream/HeadsetPanel.cs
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
using iiMenu.Core;
using iiMenu.Extensions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Controls.Controllers;

namespace iiMenu.Modules.Classes.Stream
{
    /// <summary>A text panel on the wrist, in front of the player or in the world, with a text area that is cut off at its edges.</summary>
    public sealed class HeadsetPanel
    {
        public const int Wrist = 0, Front = 1, World = 2;
        public static readonly string[] PlaceNames = { "Wrist", "In Front", "World" };

        private const float Unit = 0.0005f;
        private const int HeadsetOnlyLayer = 19;
        private const float Padding = 24f;

        public readonly RectTransform view;
        private readonly GameObject root;
        private readonly Image back;
        private Vector2 size;
        private readonly Vector2 frontOffset;

        private int place = -1;
        private int grabbing = -1;
        private readonly bool[] gripHeld = new bool[2];
        private Vector3 grabPosition;
        private Quaternion grabRotation;

        public bool Alive => root != null;

        public float Height
        {
            set
            {
                if (size.y == value) return;
                size.y = value;
                ((RectTransform)root.transform).sizeDelta = size;
            }
        }

        public HeadsetPanel(string name, Vector2 size, Vector2 frontOffset)
        {
            this.size = size;
            this.frontOffset = frontOffset;

            root = new GameObject(name, typeof(RectTransform));
            root.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)root.transform).sizeDelta = size;

            back = new GameObject("Back", typeof(RectTransform)).AddComponent<Image>();
            back.raycastTarget = false;
            Stretch(back.rectTransform, root.transform, 0f);

            view = new GameObject("View", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            Stretch(view, root.transform, Padding);
        }

        private static void Stretch(RectTransform rect, Transform parent, float inset)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset;
            rect.offsetMax = Vector2.one * -inset;
        }

        public TextMeshProUGUI AddText(TextAlignmentOptions alignment, bool richText)
        {
            TextMeshProUGUI text = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            Stretch(text.rectTransform, view, 0f);
            text.gameObject.layer = root.layer;
            text.raycastTarget = false;
            text.richText = richText;
            text.parseCtrlCharacters = false;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            StyleText(text);
            return text;
        }

        public static void StyleText(TextMeshProUGUI text)
        {
            text.SafeSetFont(activeFont);
            text.SafeSetFontStyle(activeFontStyle);
            text.color = ToyPlayer.TextColor;
            FollowMenuSettings(text);
        }

        public void Update(int newPlace, float scale, float opacity, bool headsetOnly)
        {
            Camera head = References.MainCamera;
            if (head == null || References.Player == null) return;

            int layer = headsetOnly ? HeadsetOnlyLayer : 0;
            if (root.layer != layer)
                foreach (Transform part in root.GetComponentsInChildren<Transform>(true))
                    part.gameObject.layer = layer;

            Color color = ToyPlayer.PanelColor;
            color.a = opacity;
            if (back.color != color) back.color = color;

            float playerScale = References.Player.scale;
            Transform panel = root.transform;
            panel.localScale = Vector3.one * (Unit * scale * playerScale);

            bool moved = place != newPlace;
            place = newPlace;
            switch (place)
            {
                case Wrist:
                    Transform hand = rightHand ? References.RightHand : References.LeftHand;
                    panel.position = hand.position + Vector3.up * ((0.1f + size.y * Unit * 0.5f * scale) * playerScale);
                    panel.rotation = Facing(panel.position - head.transform.position);
                    break;
                case Front:
                    (Vector3 position, Quaternion rotation) = InFront(head.transform, playerScale);
                    float blend = moved ? 1f : 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime);
                    panel.SetPositionAndRotation(Vector3.Lerp(panel.position, position, blend), Quaternion.Slerp(panel.rotation, rotation, blend));
                    break;
                default:
                    if (moved)
                    {
                        (Vector3 start, Quaternion turn) = InFront(head.transform, playerScale);
                        panel.SetPositionAndRotation(start, turn);
                    }
                    Grab(panel, playerScale);
                    break;
            }
        }

        private static Quaternion Facing(Vector3 direction) =>
            direction.sqrMagnitude < 0.0001f ? Quaternion.identity : Quaternion.LookRotation(direction);

        private (Vector3, Quaternion) InFront(Transform head, float playerScale)
        {
            Vector3 position = head.position + Quaternion.Euler(0f, head.eulerAngles.y, 0f) * new Vector3(frontOffset.x, frontOffset.y, 0.9f) * playerScale;
            return (position, Facing(position - head.position));
        }

        private void Grab(Transform panel, float playerScale)
        {
            for (int i = 0; i < 2; i++)
            {
                Transform hand = i == 0 ? References.LeftHand : References.RightHand;
                bool grip = i == 0 ? leftGrab : rightGrab;
                if (grip && !gripHeld[i] && grabbing < 0)
                {
                    Vector3 local = panel.InverseTransformPoint(hand.position);
                    float reach = 0.1f * playerScale / panel.localScale.x;
                    if (Mathf.Abs(local.x) < size.x / 2f + reach && Mathf.Abs(local.y) < size.y / 2f + reach && Mathf.Abs(local.z) < reach)
                    {
                        grabbing = i;
                        grabPosition = hand.InverseTransformPoint(panel.position);
                        grabRotation = Quaternion.Inverse(hand.rotation) * panel.rotation;
                    }
                }
                gripHeld[i] = grip;

                if (grabbing != i) continue;
                if (grip) panel.SetPositionAndRotation(hand.TransformPoint(grabPosition), hand.rotation * grabRotation);
                else grabbing = -1;
            }
        }

        public void ToFront() => place = -1;

        public void Destroy()
        {
            if (root != null) Object.Destroy(root);
        }

        public static bool InHeadset => XRSettings.isDeviceActive;
    }
}
