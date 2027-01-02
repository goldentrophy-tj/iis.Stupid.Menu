/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyPanel.cs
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

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Toys
{
    /// <summary>A flat screen with buttons you press with a finger. Places are in pixels from the top left.</summary>
    public sealed class ToyPanel
    {
        private sealed class Key
        {
            public Rect area;
            public Image back;
            public TextMeshProUGUI label;
            public Action press;
            public Func<bool> lit;
            public GameObject page;
            public bool plain;
            public float flash;
        }

        private readonly List<Key> keys = new List<Key>();
        private readonly List<(Graphic graphic, bool back)> themed = new List<(Graphic, bool)>();
        private readonly bool[] armed = new bool[2], touching = new bool[2], began = new bool[2];
        private readonly Vector2[] spots = new Vector2[2];
        private float pressAt, colorAt;

        public float volume = 1f;
        public bool vibrate = true;

        public readonly RectTransform root;
        public readonly Vector2 size;

        public ToyPanel(string name, Transform parent, Vector2 size, float width)
        {
            this.size = size;
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            root = (RectTransform)holder.transform;
            root.sizeDelta = size;
            root.localPosition = Vector3.zero;
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one * (width / size.x);
        }

        public Transform Page(string name)
        {
            RectTransform page = Child(name, root, new Rect(Vector2.zero, size));
            return page;
        }

        private RectTransform Child(string name, Transform parent, Rect area)
        {
            RectTransform child = new GameObject(name).AddComponent<RectTransform>();
            child.SetParent(parent, false);
            child.anchorMin = child.anchorMax = new Vector2(0f, 1f);
            child.pivot = Vector2.one * 0.5f;
            child.sizeDelta = area.size;
            child.anchoredPosition = new Vector2(area.center.x, -area.center.y);
            return child;
        }

        public Image Box(Transform page, Rect area, Color? color = null, float corner = 14f, float turn = 0f)
        {
            RectTransform child = Child("Box", page, area);
            child.localRotation = Quaternion.Euler(0f, 0f, turn);
            Image image = child.gameObject.AddComponent<Image>();
            image.sprite = ToyKit.Rounded;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 88f / Mathf.Max(corner, 0.5f);
            image.raycastTarget = false;
            if (color.HasValue)
                image.color = color.Value;
            else
            {
                themed.Add((image, true));
                image.color = ToyPlayer.PanelColor;
            }
            return image;
        }

        public RawImage Picture(Transform page, Rect area, Texture texture)
        {
            RawImage image = Child("Picture", page, area).gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }

        public TextMeshProUGUI Text(Transform page, Rect area, string content, float height, TextAlignmentOptions align = TextAlignmentOptions.Center, Color? color = null)
        {
            TextMeshProUGUI text = Child("Text", page, area).gameObject.AddComponent<TextMeshProUGUI>();
            text.richText = true;
            text.raycastTarget = false;
            text.alignment = align;
            text.fontSize = text.fontSizeMax = height;
            text.fontSizeMin = height * 0.4f;
            text.enableAutoSizing = true;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            ToyPlayer.StyleText(text, content);
            text.color = color ?? ToyPlayer.TextColor;
            if (!color.HasValue)
                themed.Add((text, false));
            return text;
        }

        public TextMeshProUGUI Button(Transform page, Rect area, string content, Action press, Func<bool> lit = null, float height = 0f, Color? color = null)
        {
            Image back = Box(page, area, color ?? ToyPlayer.ButtonColor(false));
            TextMeshProUGUI label = Text(back.transform, new Rect(area.width * 0.06f, 0f, area.width * 0.88f, area.height), content, height > 0f ? height : area.height * 0.42f, TextAlignmentOptions.Center, color.HasValue ? Color.white : (Color?)null);
            keys.Add(new Key { area = area, back = back, label = label, press = press, lit = lit, page = page.gameObject, plain = color.HasValue });
            return label;
        }

        /// <summary>Which finger is on the screen, and where.</summary>
        public bool Touch(int hand, out Vector2 spot, out bool justNow)
        {
            spot = spots[hand];
            justNow = began[hand];
            return touching[hand];
        }

        /// <summary>Keeps the colors up to date.</summary>
        public void Refresh()
        {
            if (Time.unscaledTime <= colorAt)
                return;
            colorAt = Time.unscaledTime + 0.2f;
            foreach ((Graphic graphic, bool back) in themed)
                if (graphic != null)
                    graphic.color = back ? ToyPlayer.PanelColor : ToyPlayer.TextColor;
            foreach (Key key in keys)
                if (!key.plain && key.back != null && key.page.activeInHierarchy)
                    key.back.color = ToyPlayer.ButtonColor(Time.unscaledTime < key.flash || key.lit != null && key.lit());
        }

        public void Update(int busyHand = -1)
        {
            if (root == null)
                return;

            Refresh();

            for (int i = 0; i < 2; i++)
            {
                began[i] = false;
                if (i == busyHand || ToyGrab.Busy[i])
                {
                    touching[i] = armed[i] = false;
                    continue;
                }

                Vector3 local = root.InverseTransformPoint(ToyPlayer.Finger(i == 0));
                float depth = local.z * root.lossyScale.z / Mathf.Max(ToyPlayer.Scale, 0.01f);
                Vector2 spot = new Vector2(local.x + size.x * 0.5f, size.y * 0.5f - local.y);
                bool over = spot.x > 0f && spot.y > 0f && spot.x < size.x && spot.y < size.y;
                if (!over || depth < -0.022f)
                    armed[i] = depth < 0f || !over && depth < 0.05f;
                bool touch = over && depth > (touching[i] ? -0.018f : -0.01f) && depth < 0.08f && (touching[i] || armed[i]);
                spots[i] = spot;
                began[i] = touch && !touching[i];
                touching[i] = touch;
                if (!touch)
                    continue;
                armed[i] = false;
                if (began[i])
                    Press(spot, i == 0);
            }
        }

        public static int clickedFrame = -1;

        /// <summary>Presses what a mouse points at.</summary>
        public void Click(Ray ray)
        {
            if (Aim(ray, out Vector2 spot))
                clickedFrame = Time.frameCount;
            Press(spot, false);
        }

        /// <summary>Where a mouse or a hand points at. False when that is next to the screen.</summary>
        public bool Aim(Ray ray, out Vector2 spot)
        {
            spot = -Vector2.one;
            if (!new Plane(root.forward, root.position).Raycast(ray, out float away))
                return false;
            Vector3 local = root.InverseTransformPoint(ray.GetPoint(away));
            spot = new Vector2(local.x + size.x * 0.5f, size.y * 0.5f - local.y);
            return new Rect(Vector2.zero, size).Contains(spot);
        }

        public void Press(Vector2 spot, bool left)
        {
            if (Time.unscaledTime < pressAt)
                return;
            foreach (Key key in keys)
            {
                if (!key.area.Contains(spot) || !key.back.gameObject.activeInHierarchy)
                    continue;
                pressAt = Time.unscaledTime + 0.12f;
                key.flash = Time.unscaledTime + 0.15f;
                colorAt = 0f;
                if (vibrate)
                    ToyPlayer.Vibrate(left, 0.7f, 0.04f);
                if (volume > 0f)
                    ToyWorld.Play("click", root.position, 0.4f * volume, 1.4f);
                key.press();
                return;
            }
        }

        public void Remove()
        {
            if (root != null)
                Object.Destroy(root.gameObject);
        }
    }

    /// <summary>Picks something up with grip. With both hands on it, pulling them apart makes it bigger.</summary>
    public sealed class ToyGrab
    {
        public static readonly bool[] Busy = new bool[2];

        private readonly bool[] held = new bool[2], had = new bool[2];
        private int first = -1;
        private bool both;
        private Vector3 offset, last, startWay;
        private Quaternion turn, startTurn;
        private float startScale;

        public float smallest = 1f, biggest = 1f;
        public bool vibrate = true;
        public Vector3 center, half;
        public Func<int, bool> blocked;
        public Vector3 Velocity { get; private set; }
        public int Hand => first;

        public void Update(Transform item, bool allowed = true)
        {
            for (int i = 0; i < 2; i++)
            {
                bool grip = ToyPlayer.Grip(i == 0);
                if (held[i] && (!grip || !allowed))
                    Let(i);
                else if (allowed && grip && !had[i] && !Busy[i] && Reaches(item, i) && !(blocked != null && blocked(i)))
                {
                    held[i] = Busy[i] = true;
                    if (vibrate)
                        ToyPlayer.Vibrate(i == 0, 0.5f, 0.05f);
                }
                had[i] = grip;
            }

            bool two = held[0] && held[1] && biggest > smallest;
            int hand = held[0] && (first == 0 || !held[1]) ? 0 : held[1] ? 1 : -1;
            if (hand < 0)
            {
                first = -1;
                both = false;
                return;
            }

            ToyPlayer.Hand(hand == 0, out Vector3 position, out Quaternion rotation);
            if (two)
            {
                ToyPlayer.Hand(true, out Vector3 leftHand, out _);
                ToyPlayer.Hand(false, out Vector3 rightHand, out _);
                Vector3 way = rightHand - leftHand, middle = (leftHand + rightHand) * 0.5f;
                if (!both)
                {
                    both = true;
                    startWay = way;
                    startTurn = item.rotation;
                    startScale = item.localScale.x;
                    offset = item.position - middle;
                }
                float scale = Mathf.Clamp(startScale * way.magnitude / Mathf.Max(startWay.magnitude, 0.02f), smallest, biggest);
                Quaternion change = Quaternion.FromToRotation(startWay, way);
                item.localScale = Vector3.one * scale;
                item.SetPositionAndRotation(middle + change * offset * (scale / startScale), change * startTurn);
                first = hand;
                last = position;
                Velocity = Vector3.zero;
                return;
            }

            if (both || first != hand)
            {
                both = false;
                first = hand;
                offset = Quaternion.Inverse(rotation) * (item.position - position);
                turn = Quaternion.Inverse(rotation) * item.rotation;
                last = position;
                Velocity = Vector3.zero;
            }
            if (Time.deltaTime > 0f)
                Velocity = Vector3.Lerp(Velocity, (position - last) / Time.deltaTime, 0.35f);
            last = position;
            item.SetPositionAndRotation(position + rotation * offset, rotation * turn);
        }

        /// <summary>Puts the item in this place in the hand that holds it.</summary>
        public void Hold(Vector3 offset, Quaternion turn) => (this.offset, this.turn) = (offset, turn);

        private bool Reaches(Transform item, int hand)
        {
            ToyPlayer.Hand(hand == 0, out Vector3 position, out _);
            Vector3 local = item.InverseTransformPoint(position) - center;
            Vector3 outside = new Vector3(Mathf.Max(0f, Mathf.Abs(local.x) - half.x), Mathf.Max(0f, Mathf.Abs(local.y) - half.y), Mathf.Max(0f, Mathf.Abs(local.z) - half.z));
            return Vector3.Scale(outside, item.lossyScale).magnitude < 0.12f * ToyPlayer.Scale;
        }

        private void Let(int hand)
        {
            held[hand] = Busy[hand] = false;
        }

        public void Release()
        {
            for (int i = 0; i < 2; i++)
                if (held[i])
                    Let(i);
            first = -1;
            both = false;
        }
    }
}
