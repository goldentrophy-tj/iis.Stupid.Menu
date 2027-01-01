/*
 * ii's Stupid Menu  Libraries/Interface/ActionMenu.cs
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
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Modules;
using iiMenu.Modules.Classes;
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Interface.UtilityRing;
using Emotes = iiMenu.Modules.Categories.Movement.FortniteEmotes;
using Object = UnityEngine.Object;

namespace iiMenu.Libraries.Interface
{
    public static class ActionMenu
    {
        private class Item
        {
            public string label;
            public string icon;
            public Module module;
            public Action pick;

            public bool Slider => module?.getSlider != null && module.setSlider != null;
            public string Icon => module != null && module.isTogglable ? module.enabled ? "on" : "off" : icon;
        }

        private class Slot
        {
            public RectTransform rect;
            public RectTransform divider;
            public Image icon;
            public Image pill;
            public TextMeshProUGUI value;
            public TextMeshProUGUI label;
            public string drawn;
        }

        private const int Slots = 8;
        private const float Radius = 500f;
        private const float WorldRadius = 0.12f;
        private const float IconRadius = 0.69f * Radius;
        private const float DeadZone = 0.4f;
        private const float QuickPush = 0.6f;
        private const float FullPush = 0.85f;
        private const float QuickTime = 0.25f;
        private const float LetGoTime = 0.4f;

        private static readonly string[] Dials = { "Change Button Volume", "Change Soundboard Volume", "Change Toy Volume", "Emote Volume", "Change Menu Scale", "Change Fly Speed", "Change Speed Boost Amount" };
        private static readonly string[] AskFirst = { "Disconnect", "Fast Disconnect", "Reconnect", "Rejoin Room", "Join Random", "Create Public", "Create Private", "Leave Party", "Panic", "Safe Restart Game" };

        private static readonly Stack<Func<List<Item>>> path = new Stack<Func<List<Item>>>();
        private static readonly Slot[] slots = new Slot[Slots];
        private static readonly List<(Graphic graphic, Func<Color> color)> tints = new List<(Graphic, Func<Color>)>();
        private static List<Item> items = new List<Item>();

        private static GameObject root;
        private static Material material;
        private static CanvasGroup wheel;
        private static RectTransform dial;
        private static RectTransform dialCursor;
        private static RectTransform arrow;
        private static RectTransform cursor;
        private static Image highlight;
        private static Image progress;
        private static TextMeshProUGUI dialTitle;
        private static TextMeshProUGUI dialHint;
        private static TextMeshProUGUI dialValue;

        public static float holdTime = 0.5f;

        private static bool active;
        private static bool open;
        private static bool taking;
        private static bool down;
        private static bool used;
        private static bool tapped;
        private static bool menuOpen;
        private static float pressTime;
        private static Vector2 stick;
        private static bool trigger;
        private static bool picked;
        private static bool flicked;
        private static Vector2 aim;
        private static Flick flick;

        private static Item turning;
        private static Item asked;
        private static Knob knob;
        private static int selected = -1;
        private static float size;
        private static float fan;

        private static readonly DroneCamera.TurnLock turnLock = new DroneCamera.TurnLock();
        private static GorillaSnapTurn lockedTurn;

        public static void Enable()
        {
            active = true;
            path.Push(Root);
            Ensure();
            Show();
        }

        public static void Disable()
        {
            active = open = down = trigger = tapped = menuOpen = false;
            taking &= stick.magnitude >= DeadZone;
            LockTurning(taking);
            path.Clear();
            turning = null;
            size = 0f;
            if (root != null)
                Object.Destroy(root);
            root = null;
        }

        #region Input
        public static void TakeInput()
        {
            if (!active && !taking)
                return;

            bool wasDown = down;
            bool wasTrigger = trigger;
            down = Controllers.rightSecondary;
            stick = Controllers.rightJoystick;
            trigger = Controllers.rightTrigger > 0.5f || Controllers.rightJoystickClick;
            tapped = picked = flicked = false;

            if (Lockdown || (XRSettings.isDeviceActive && !References.InputPoller.rightControllerDevice.isValid))
            {
                open = taking = down = trigger = false;
                used = true;
                LockTurning(false);
                return;
            }

            if (down && !wasDown)
            {
                pressTime = Time.unscaledTime;
                used = open;
                if (open)
                    Close();
            }

            if (active && down && !used && Time.unscaledTime - pressTime >= holdTime)
            {
                used = true;
                Open();
            }

            tapped = !down && wasDown && !used;
            if (open)
            {
                bool pulled = trigger && !wasTrigger;
                picked = flick.Read(stick, pulled, turning == null && Controllers.GetRightControllerType() != Controllers.ControllerType.VIVE, Time.unscaledTime, out aim);
                flicked = picked && !pulled;
            }
            taking = open || (taking && (down || trigger || stick.magnitude >= DeadZone));
            LockTurning(taking);

            if (!taking)
                return;

            Controllers.rightSecondary = Controllers.rightJoystickClick = Controllers.rightTriggerPressed = false;
            Controllers.rightTrigger = 0f;
            Controllers.rightJoystick = Vector2.zero;
        }

        private static void LockTurning(bool locked)
        {
            GorillaSnapTurn wanted = locked ? GorillaSnapTurn.CachedSnapTurnRef : null;
            if (lockedTurn == wanted) return;
            if (lockedTurn != null) lockedTurn.UnsetTurningOverride(turnLock);
            if (wanted != null) wanted.SetTurningOverride(turnLock);
            lockedTurn = wanted;
        }

        /// <summary>The right secondary button as the menu's own open button: with the wheel on it only counts when let go before the hold time.</summary>
        public static bool MenuButton => active ? tapped : Controllers.rightSecondary;

        /// <summary>The last right secondary press opened or closed the wheel.</summary>
        public static bool UsedPress => active && used;

        /// <summary>Keeps the full menu open after a tap or the Full Menu slice, until the menu button is pressed again.</summary>
        public static bool KeepMenu(bool pressed)
        {
            if (!active || toggleButton || Lockdown || Frontend.Keyboard.inTextInput)
                return pressed;

            if (pressed && tapped)
                return menuOpen = !menuOpen;

            menuOpen &= !pressed;
            return pressed || menuOpen;
        }

        public static bool MenuOnRight => menuOpen && openedwithright;

        private static void ShowFullMenu()
        {
            if (open)
                Close();

            openedwithright = rightHand;
            if (toggleButton)
                toggleButtonActive = true;
            else
                menuOpen = true;
        }
        #endregion

        #region Pages
        private static void Open()
        {
            if (menuOpen || (toggleButton && toggleButtonActive && menuButtonIndex == 1 && UsesRightButton))
                menuOpen = toggleButtonActive = false;

            open = true;
            flick = default;
            turning = null;
            Ensure();
            Show();
            Sounds.Play(Sounds.DefaultSounds["Open"], global: true, overlapHand: true);
        }

        private static bool UsesRightButton => bothHands || rightHand != oneHand;

        private static void Close()
        {
            open = false;
            Sounds.Play(Sounds.DefaultSounds["Close"], global: true, overlapHand: true);
        }

        private static void Enter(Func<List<Item>> page)
        {
            path.Push(page);
            Show();
        }

        private static void Back()
        {
            if (path.Count > 1)
            {
                path.Pop();
                Show();
            }
            else
                Close();
        }

        private static List<Item> Root() => new List<Item>
        {
            new Item { label = "Options", icon = "list", pick = () => Enter(() => Mods(Dials.Select(Modules.Manager.GetIndex))) },
            new Item { label = "Quick Actions", icon = "gear", pick = () => Enter(() => Mods(quickActions.Prepend("Disconnect").Distinct().Select(Modules.Manager.GetIndex))) },
            new Item { label = "Emotes", icon = "emote", pick = () => Enter(EmotePage) },
            new Item { label = "Full Menu", icon = "home", pick = ShowFullMenu },
            new Item { label = "Enabled Mods", icon = "on", pick = () => Enter(() => Mods(Modules.Manager.GetEnabledRows("Enabled Mods", false).Where(module => module.isTogglable))) },
            new Item { label = "Favorites", icon = "star", pick = () => Enter(() => Mods(favorites.Select(Modules.Manager.GetIndex))) }
        };

        private static List<Item> EmotePage()
        {
            List<Item> page = Mods(new[] { "Stop Emote", "Emote Volume", "Emote Speed" }.Select(Modules.Manager.GetIndex));
            page.Insert(0, new Item { label = "All Emotes", icon = "emote", pick = () => Emotes.Need(() =>
            {
                if (open && path.Peek() == (Func<List<Item>>)EmotePage)
                    Enter(AllEmotes);
            }) });
            return page;
        }

        private static List<Item> AllEmotes() =>
            EmoteLibrary.Emotes.Select(emote => new Item { label = emote.name, icon = "person", pick = () =>
            {
                Modules.Manager.Toggle("Emote " + emote.id);
                Modules.Manager.Toggle("Play Emote", true, true);
            } }).ToList();

        private static List<Item> Mods(IEnumerable<Module> modules) =>
            modules.Where(module => module != null && !module.label && module.name != "Exit Favorite Mods").Select(module =>
            {
                Item item = new Item { label = Name(module), module = module };
                item.icon = item.Slider ? "dial" : "play";
                item.pick = () => Use(item);
                return item;
            }).ToList();

        private static string Name(Module module)
        {
            string name = module.RenderName.ClearTags();
            int bracket = name.IndexOf(" [", StringComparison.Ordinal);
            if (bracket > 0)
                name = name[..bracket];
            return module.getSlider != null && name.StartsWith("Change ") ? name["Change ".Length..] : name;
        }

        private static string Value(Module module)
        {
            string name = module.RenderName.ClearTags();
            int from = name.LastIndexOf('[') + 1, to = name.LastIndexOf(']');
            return from > 0 && to > from ? name[from..to] : "";
        }

        private static List<Item> Fit(List<Item> all)
        {
            int room = path.Count > 1 ? Slots - 1 : Slots;
            if (all.Count <= room)
                return all.ToList();

            if (all.Count <= room * 3)
            {
                List<Item> rest = all.GetRange(room - 1, all.Count - room + 1);
                List<Item> page = all.GetRange(0, room - 1);
                page.Add(new Item { label = "Next Page", icon = "next", pick = () => Enter(() => rest) });
                return page;
            }

            List<Item> sorted = all.OrderBy(item => item.label, StringComparer.OrdinalIgnoreCase).ToList();
            List<Item> groups = new List<Item>();
            int share = Mathf.CeilToInt(sorted.Count / (float)room);
            for (int i = 0; i < sorted.Count; i += share)
            {
                List<Item> group = sorted.GetRange(i, Mathf.Min(share, sorted.Count - i));
                groups.Add(new Item { label = $"{group[0].label.EnforceLength(3)} - {group[^1].label.EnforceLength(3)}", icon = "list", pick = () => Enter(() => group) });
            }
            return groups;
        }

        private static void Use(Item item)
        {
            string name = item.module.name;
            if (item.Slider && !Modules.Manager.IsLocked(item.module))
            {
                turning = item;
                var (min, max, current) = item.module.getSlider();
                knob = new Knob { turned = Mathf.InverseLerp(min, max, current) };
                ShowDial();
                return;
            }

            string category = Modules.Manager.CurrentCategoryName;
            var prompt = Frontend.Prompts.CurrentPrompt;
            if (item.module.incremental)
                Modules.Manager.ToggleIncremental(name, true, ignoreForce: true);
            else
                Modules.Manager.Toggle(name, true, true);

            if (Modules.Manager.CurrentCategoryName != category || Frontend.Prompts.CurrentPrompt != prompt)
                ShowFullMenu();
        }
        #endregion

        #region Update
        public static int Pointed(Vector2 stick, int count) =>
            count == 0 || stick.magnitude < DeadZone ? -1 : Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(stick.x, stick.y) / (2f * Mathf.PI), 1f) * count) % count;

        /// <summary>Follows the stick around the dial without jumping over the top from full to empty.</summary>
        public static float Turn(float from, Vector2 stick)
        {
            if (stick.magnitude < DeadZone)
                return from;

            float to = Mathf.Repeat(Mathf.Atan2(stick.x, stick.y) / (2f * Mathf.PI), 1f);
            return to - from > 0.5f ? 0f : from - to > 0.5f ? 1f : to;
        }

        /// <summary>Picks once per push: at the edge, or when a push too quick to be seen there is back in the middle.</summary>
        public struct Flick
        {
            public bool ready;
            private bool spent;
            private float left;
            private Vector2 peak;

            public bool Read(Vector2 stick, bool pulled, bool wheel, float time, out Vector2 aim)
            {
                aim = stick;
                if (stick.magnitude < DeadZone)
                {
                    bool quick = wheel && ready && peak.magnitude >= QuickPush && time - left <= QuickTime;
                    if (quick)
                        aim = peak;

                    ready = true;
                    spent = false;
                    left = time;
                    peak = Vector2.zero;
                    return quick || pulled;
                }

                if (stick.magnitude > peak.magnitude)
                    peak = stick;

                if (pulled && !spent)
                {
                    ready = false;
                    return true;
                }

                if (!wheel || !ready || stick.magnitude < FullPush)
                    return false;

                ready = false;
                return spent = true;
            }
        }

        /// <summary>Turns the dial while the stick is pushed out, and says when it was let go.</summary>
        public struct Knob
        {
            public float turned;
            private bool held;
            private bool touched;
            private float last;
            private float rest;

            public bool Follow(Vector2 stick, bool ready, float time)
            {
                bool falling = stick.magnitude < last - 0.05f;
                last = stick.magnitude;
                if (last < DeadZone)
                {
                    held = false;
                    return touched && time - rest >= LetGoTime;
                }

                rest = time;
                held |= ready && last >= QuickPush;
                if (held && !falling)
                {
                    touched = true;
                    turned = Turn(turned, stick);
                }
                return false;
            }
        }

        public static void Run()
        {
            if (!open && size <= 0f)
                return;

            Ensure();
            float step = Time.unscaledDeltaTime;
            size = Mathf.MoveTowards(size, open ? 1f : 0f, step / (open ? 0.25f : 0.12f));
            root.SetActive(size > 0f);
            Place();
            Paint();

            if (!open)
                return;

            if (fan < 1f)
            {
                fan = Mathf.MoveTowards(fan, 1f, step / 0.15f);
                Arrange();
            }

            if (turning != null)
                UpdateDial();
            else
                UpdateWheel();
        }

        private static void Place()
        {
            float grown = 1f - Mathf.Pow(1f - size, 3f);
            float scale = References.LocalRig.scaleFactor;
            Transform head = References.MainCamera.transform;
            Transform hand = References.RightHand;

            Vector3 position = hand.position + (hand.up * 0.18f + hand.forward * 0.05f) * scale;
            Vector3 forward = (position - head.position).normalized;
            root.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.ProjectOnPlane(hand.up + head.up, forward)));
            root.transform.localScale = Vector3.one * (grown * WorldRadius / Radius * scale);
        }

        private static void Paint()
        {
            ReadTheme();
            foreach ((Graphic graphic, Func<Color> color) in tints)
                graphic.FadeColor(color());

            Color lit = Read(textColors[2], Color.white);
            for (int i = 0; i < items.Count; i++)
            {
                Slot slot = slots[i];
                Module module = items[i].module;
                if (i == selected && highlight.enabled)
                {
                    Color On(Vector2 spot) => Apart(lit, Color.Lerp(Slice.linear, Pressed.linear, Highlight(spot.magnitude / Radius)).gamma, 3f);
                    slot.icon.color = On(slot.rect.anchoredPosition);
                    slot.label.FadeColor(On(slot.rect.anchoredPosition + slot.label.rectTransform.anchoredPosition * slot.rect.localScale.x));
                }
                else
                {
                    Color plain = module != null && module.isTogglable && module.enabled ? Apart(lit, Slice, 3f) : SliceText;
                    slot.icon.color = plain;
                    slot.label.FadeColor(plain);
                }
            }
        }

        private static void UpdateWheel()
        {
            int pointed = Pointed(stick, items.Count);
            if (pointed != selected)
            {
                selected = pointed;
                highlight.enabled = pointed >= 0;
                highlight.transform.localRotation = Quaternion.Euler(0f, 0f, -360f / items.Count * (pointed - 0.5f));
                if (pointed >= 0)
                    Buzz();
            }

            cursor.anchoredPosition = Vector2.ClampMagnitude(stick, 1f) * (0.31f * Radius);

            for (int i = 0; i < items.Count; i++)
            {
                Slot slot = slots[i];
                slot.rect.localScale = Vector3.one * Mathf.MoveTowards(slot.rect.localScale.x, i == selected ? 1.2f : 1f, Time.unscaledDeltaTime * 2f);

                string icon = items[i].Icon;
                if (slot.drawn != icon)
                {
                    slot.drawn = icon;
                    slot.icon.sprite = Icon(icon);
                }
            }

            if (!picked)
                return;

            int target = Pointed(aim, items.Count);
            if (target < 0)
            {
                Click();
                Back();
            }
            else if (items[target].pick != null)
            {
                Click();
                Item item = items[target];
                if (flicked && asked != item && item.module != null && AskFirst.Contains(item.module.name))
                {
                    if (asked != null)
                        Write(slots[items.IndexOf(asked)].label, asked.label);
                    asked = item;
                    Write(slots[target].label, "Flick Again");
                }
                else
                    item.pick();
            }
        }

        private static void UpdateDial()
        {
            dialCursor.anchoredPosition = Vector2.ClampMagnitude(stick, 1f) * 124f;

            var (min, max, current) = turning.module.getSlider();
            bool letGo = knob.Follow(stick, flick.ready, Time.unscaledTime);
            int value = min + Mathf.RoundToInt(knob.turned * (max - min));
            if (value != current)
            {
                turning.module.setSlider(value);
                Buzz();
                DrawDial();
            }

            if (!picked && !letGo)
                return;

            Click();
            turning = null;
            Show();
            fan = 1f;
            Arrange();
        }

        private static void Click() => Sounds.Play(Sounds.DefaultSounds["Button"], overlapHand: true);

        private static void Buzz() => References.Tagger.StartVibration(false, References.Tagger.tagHapticStrength / 4f, 0.02f);
        #endregion

        #region Drawing
        private static void Show()
        {
            items = Fit(path.Peek()());
            if (items.Count == 0)
                items.Add(new Item { label = "Nothing here yet", icon = "none" });
            if (path.Count > 1)
                items.Insert(0, new Item { label = "Back", icon = path.Count == 2 ? "backhome" : "back", pick = Back });

            selected = -1;
            asked = null;
            fan = 0f;
            wheel.alpha = 1f;
            highlight.enabled = false;
            highlight.fillAmount = 1f / items.Count;
            dial.gameObject.SetActive(false);

            for (int i = 0; i < Slots; i++)
            {
                Slot slot = slots[i];
                bool shown = i < items.Count;
                slot.rect.gameObject.SetActive(shown);
                slot.divider.gameObject.SetActive(shown && items.Count > 1);
                if (!shown)
                    continue;

                Item item = items[i];
                slot.rect.localScale = Vector3.one;
                slot.divider.localRotation = Quaternion.Euler(0f, 0f, -360f / items.Count * (i + 0.5f));
                slot.icon.sprite = Icon(slot.drawn = item.Icon);
                slot.label.rectTransform.sizeDelta = new Vector2(Mathf.Min(265f, 2f * IconRadius * Mathf.Sin(Mathf.PI / Mathf.Max(items.Count, 2)) * 0.98f), 68f);
                Write(slot.label, item.label);
                slot.pill.gameObject.SetActive(item.Slider);
                if (item.Slider)
                    Write(slot.value, Value(item.module));
            }

            Arrange();
        }

        private static Vector2 Spot(int index)
        {
            float angle = 2f * Mathf.PI * index / items.Count * fan;
            return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * IconRadius;
        }

        private static void Arrange()
        {
            for (int i = 0; i < items.Count; i++)
                slots[i].rect.anchoredPosition = Spot(i);
        }

        private static void ShowDial()
        {
            wheel.alpha = 0.65f;
            highlight.enabled = false;
            fan = 1f;
            Arrange();
            Vector2 spot = Spot(items.IndexOf(turning));
            dial.localPosition = new Vector3(spot.x, spot.y, -40f);
            dial.gameObject.SetActive(true);
            Write(dialTitle, turning.label);
            Write(dialHint, "Let Go To Close");
            DrawDial();
        }

        private static void DrawDial()
        {
            var (min, max, current) = turning.module.getSlider();
            float amount = Mathf.InverseLerp(min, max, current);
            progress.fillAmount = amount;
            arrow.localRotation = Quaternion.Euler(0f, 0f, -360f * amount);
            Write(dialValue, Value(turning.module));
        }

        private static void Write(TextMeshProUGUI label, string text)
        {
            label.SafeSetFont(Frontend.Resources.Fonts.activeFont);
            label.SafeSetFontStyle(Frontend.Resources.Fonts.activeFontStyle);
            Frontend.Core.FollowMenuSettings(label);
            label.fontMaterial.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            iiMenu.Modules.Classes.OwnedAssets.Track(label.gameObject, label.fontMaterial);
            label.SafeSetText(Strings.FollowMenuSettings(text));
        }

        private static void Ensure()
        {
            if (root != null)
                return;

            tints.Clear();
            material = new Material(GameObj.FindShader("UI/Default"));
            material.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);

            root = new GameObject("iiMenu_ActionMenu");
            root.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            LightingOverlay.Track(root);
            root.GetComponent<RectTransform>().sizeDelta = Vector2.one * (Radius * 2f);

            RectTransform body = Rect("Wheel", root.transform, 1000f, 1000f);
            wheel = body.gameObject.AddComponent<CanvasGroup>();
            Draw(Rect("Disc", body, 1000f, 1000f), Disc(), () => Slice);
            Draw(Rect("Middle", body, 372f, 372f), Plain(), () => Body);
            Draw(Rect("Rim", body, 1000f, 1000f), Outline(), () => Edge);

            for (int i = 0; i < Slots; i++)
            {
                slots[i] = new Slot { divider = Rect("Divider", body, 0f, 0f) };
                Draw(Rect("Line", slots[i].divider, 7f, 300f, 0f, 340f), Line(), () => Edge);
            }

            highlight = Draw(Rect("Highlight", body, 1000f, 1000f), Wedge(), () => Pressed);
            Pie(highlight);

            foreach (Slot slot in slots)
            {
                slot.rect = Rect("Slot", body, 0f, 0f);
                slot.icon = Draw(Rect("Icon", slot.rect, 168f, 168f), null);
                slot.pill = Draw(Rect("Pill", slot.rect, 190f, 70f), Box(190, 70, 16f), () => Fade(Body, 200f / 255f));
                slot.value = Label(slot.pill.transform, 180f, 64f, 42f, () => BodyText);
                slot.label = Label(slot.rect, 300f, 68f, 38f, null, -117f);
                slot.label.alignment = TextAlignmentOptions.Top;
                slot.label.textWrappingMode = TextWrappingModes.Normal;
            }

            cursor = Rect("Cursor", body, 210f, 210f);
            Draw(cursor, Cursor(), () => Rim);

            dial = Rect("Dial", root.transform, 490f, 490f);
            Draw(Rect("Rim", dial, 490f, 490f), Plain(), () => Edge);
            Draw(Rect("Base", dial, 476f, 476f), Plain(), () => Slice);
            progress = Draw(Rect("Progress", dial, 484f, 484f), Plain(), () => Pressed);
            Pie(progress);
            Draw(Rect("Middle Rim", dial, 250f, 250f), Plain(), () => Rim);
            Draw(Rect("Middle", dial, 242f, 242f), Plain(), () => Body);
            dialCursor = Rect("Cursor", dial, 132f, 132f);
            Draw(dialCursor, Cursor(), () => Rim);
            arrow = Rect("Arrow", dial, 0f, 0f);
            Draw(Rect("Tip", arrow, 84f, 84f, 0f, 236f), Icon("tip"), () => PressedText);
            dialValue = Label(Draw(Rect("Pill", dial, 205f, 125f), Box(205, 125, 20f), () => Slice).transform, 190f, 110f, 76f, () => SliceText);
            Transform title = Draw(Rect("Title", dial, 452f, 120f, 0f, 321f), Box(452, 120, 18f), () => Rim).transform;
            Draw(Rect("Fill", title, 446f, 114f), Box(446, 114, 15f), () => Fade(Body, 240f / 255f));
            dialTitle = Label(title, 430f, 66f, 60f, () => TitleText, 20f);
            dialHint = Label(title, 430f, 34f, 28f, () => BodyText, -34f);

            root.SetActive(false);
        }

        private static void Pie(Image image)
        {
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Radial360;
            image.fillOrigin = (int)Image.Origin360.Top;
        }

        private static RectTransform Rect(string name, Transform parent, float width, float height, float x = 0f, float y = 0f) =>
            UtilityRing.NewRect(name, parent, new Vector2(x, y), new Vector2(width, height));

        private static Image Draw(RectTransform rect, Sprite sprite, Func<Color> color = null)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.material = material;
            image.raycastTarget = false;
            if (color != null)
                tints.Add((image, color));
            return image;
        }

        private static TextMeshProUGUI Label(Transform parent, float width, float height, float fontSize, Func<Color> color, float y = 0f)
        {
            TextMeshProUGUI label = Rect("Label", parent, width, height, 0f, y).gameObject.AddComponent<TextMeshProUGUI>();
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.enableAutoSizing = true;
            label.fontSizeMin = fontSize * 0.55f;
            label.fontSizeMax = fontSize;
            label.raycastTarget = false;
            if (color != null)
                tints.Add((label, color));
            return label;
        }

        private static Sprite Baked(string key, int width, int height, Func<float, float, Color> pixel) =>
            UtilityRing.Cached("action" + key, width, height, pixel, true);

        private static Sprite Radial(string key, int size, Func<float, Color> shade)
        {
            Color[] shades = new Color[size * 2];
            for (int i = 0; i < shades.Length; i++)
            {
                float radius = i / (shades.Length - 1f);
                shades[i] = shade(radius);
                shades[i].a *= Mathf.Clamp01((1f - radius) * size / 2f);
            }

            float half = size / 2f;
            return Baked(key, size, size, (x, y) =>
                shades[Mathf.Min((int)(Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half)) / half * shades.Length), shades.Length - 1)]);
        }

        private static Color White(float alpha) => new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));

        private static Sprite Disc() => Radial("disc", 512, radius =>
        {
            float shade = Mathf.Lerp(1f, 0.85f, Mathf.InverseLerp(0.4f, 0.92f, radius));
            return new Color(shade, shade, shade, Mathf.InverseLerp(0.37f, 0.374f, radius));
        });

        private static Sprite Outline() => Radial("outline", 512, radius =>
            White(Mathf.InverseLerp(0.962f, 0.99f, radius) + Mathf.InverseLerp(0.37f, 0.374f, radius) * Mathf.InverseLerp(0.412f, 0.386f, radius)));

        private static float Highlight(float radius) => Mathf.InverseLerp(0.38f, 0.94f, radius);

        private static Sprite Wedge() => Radial("wedge", 512, radius => White(Highlight(radius)));

        private static Sprite Plain() => Radial("plain", 256, radius => Color.white);

        private static Sprite Cursor() => Radial("cursor", 128, radius =>
        {
            float ring = Mathf.Min(Mathf.Min(Mathf.Abs(radius - 0.33f), Mathf.Abs(radius - 0.67f)), Mathf.Abs(radius - 0.96f));
            return Color.Lerp(new Color32(255, 255, 255, 235), new Color32(143, 143, 143, 160), (ring - 0.02f) * 40f);
        });

        private static Sprite Line() => Baked("line", 8, 128, (x, y) =>
            White((1f - Mathf.Abs(x - 4f) / 4f) * Mathf.Lerp(0.4f, 0.1f, y / 128f)));

        private static Sprite Box(int width, int height, float corner) => Baked($"box{width}", width, height, (x, y) =>
            White(-Rounded(new Vector2(x - width / 2f, y - height / 2f), width / 2f, height / 2f, corner)));

        private static float Rounded(Vector2 p, float halfWidth, float halfHeight, float corner)
        {
            float x = Mathf.Abs(p.x) - halfWidth + corner, y = Mathf.Abs(p.y) - halfHeight + corner;
            return new Vector2(Mathf.Max(x, 0f), Mathf.Max(y, 0f)).magnitude + Mathf.Min(Mathf.Max(x, y), 0f) - corner;
        }

        private static Sprite Icon(string name) => Baked("icon" + name, 128, 128, (x, y) =>
        {
            Vector2 p = new Vector2(x / 128f - 0.5f, y / 128f - 0.5f);
            float shade = Mathf.Lerp(0.84f, 1f, y / 90f);
            return new Color(shade, shade, shade, Mathf.Clamp01(0.5f - Shape(name, p) * 128f));
        });

        private static float Shape(string name, Vector2 p)
        {
            float Stroke(float ax, float ay, float bx, float by, float radius)
            {
                Vector2 from = p - new Vector2(ax, ay), line = new Vector2(bx - ax, by - ay);
                return (from - line * Mathf.Clamp01(Vector2.Dot(from, line) / line.sqrMagnitude)).magnitude - radius;
            }
            float Circle(float x, float y, float radius) => (p - new Vector2(x, y)).magnitude - radius;
            float Plate(float x, float y, float halfWidth, float halfHeight, float corner) => Rounded(p - new Vector2(x, y), halfWidth, halfHeight, corner);
            float Edge(float ax, float ay, float bx, float by) => ((by - ay) * (p.x - ax) - (bx - ax) * (p.y - ay)) / new Vector2(bx - ax, by - ay).magnitude;
            float Triangle(float ax, float ay, float bx, float by, float cx, float cy) => Mathf.Max(Edge(ax, ay, bx, by), Mathf.Max(Edge(bx, by, cx, cy), Edge(cx, cy, ax, ay)));

            switch (name)
            {
                case "list":
                    p /= 1.17f;
                    float row = Mathf.Min(Mathf.Abs(p.y), Mathf.Abs(Mathf.Abs(p.y) - 0.25f));
                    return Mathf.Min(new Vector2(p.x + 0.33f, row).magnitude - 0.065f, new Vector2(Mathf.Max(Mathf.Abs(p.x - 0.09f) - 0.22f, 0f), row).magnitude - 0.065f);
                case "gear":
                    float tooth = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(p.y, p.x) / (Mathf.PI / 4f) + 0.5f, 1f) - 0.5f) * Mathf.PI / 4f * p.magnitude;
                    return Mathf.Max(Mathf.Min(p.magnitude - 0.31f, Mathf.Max(p.magnitude - 0.41f, tooth - 0.17f + p.magnitude * 0.27f)), 0.19f - p.magnitude);
                case "star":
                    float fold = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(p.x, p.y) / (Mathf.PI * 0.4f) + 0.5f, 1f) - 0.5f) * Mathf.PI * 0.4f;
                    Vector2 point = new Vector2(Mathf.Cos(fold), Mathf.Sin(fold)) * p.magnitude, inner = new Vector2(Mathf.Cos(Mathf.PI / 5f), Mathf.Sin(Mathf.PI / 5f)) * 0.2f, side = inner - new Vector2(0.42f, 0f);
                    return (side.y * -(point.x - 0.42f) + side.x * point.y) / side.magnitude * -1f;
                case "person":
                    p /= 1.12f;
                    return Mathf.Min(Mathf.Min(Circle(0f, 0.34f, 0.085f), Plate(0f, 0.09f, 0.085f, 0.15f, 0.04f)),
                        Mathf.Min(Mathf.Min(Stroke(-0.12f, 0.19f, -0.14f, -0.04f, 0.034f), Stroke(0.12f, 0.19f, 0.14f, -0.04f, 0.034f)),
                            Mathf.Min(Stroke(-0.047f, 0f, -0.047f, -0.38f, 0.038f), Stroke(0.047f, 0f, 0.047f, -0.38f, 0.038f))));
                case "emote":
                    p /= 1.12f;
                    return Mathf.Min(Mathf.Min(Circle(0.02f, 0.29f, 0.095f), Stroke(0f, 0.09f, 0f, -0.06f, 0.095f)),
                        Mathf.Min(Mathf.Min(Mathf.Min(Stroke(-0.05f, 0.13f, -0.24f, 0.1f, 0.04f), Stroke(-0.24f, 0.1f, -0.3f, 0.32f, 0.04f)), Stroke(0.05f, 0.13f, 0.3f, 0.36f, 0.04f)),
                            Mathf.Min(Mathf.Min(Stroke(-0.04f, -0.08f, -0.16f, -0.24f, 0.052f), Stroke(-0.16f, -0.24f, -0.12f, -0.4f, 0.048f)), Stroke(0.04f, -0.08f, 0.17f, -0.4f, 0.052f))));
                case "home":
                case "backhome":
                    p /= 1.12f;
                    float house = Mathf.Min(Mathf.Min(Triangle(0f, 0.44f, -0.42f, 0.04f, 0.42f, 0.04f), Plate(0f, -0.15f, 0.32f, 0.24f, 0.02f)), Plate(-0.27f, 0.26f, 0.06f, 0.14f, 0f));
                    if (name == "home")
                        return Mathf.Max(house, -Plate(0f, -0.26f, 0.09f, 0.16f, 0.02f));
                    p = (p - new Vector2(0f, -0.06f)) / 0.72f;
                    return Mathf.Max(house, -Arrow(p) * 0.72f);
                case "back":
                    return Arrow(p);
                case "next":
                    return Arrow(new Vector2(-p.x, p.y));
                case "on":
                    return Mathf.Min(Mathf.Abs(Plate(0f, 0f, 0.455f, 0.285f, 0.16f)) - 0.028f, Plate(0.18f, 0f, 0.225f, 0.225f, 0.11f));
                case "off":
                    return Mathf.Min(Mathf.Abs(Plate(0f, 0f, 0.455f, 0.285f, 0.16f)) - 0.028f, Mathf.Min(Stroke(-0.32f, 0.14f, -0.06f, -0.14f, 0.035f), Stroke(-0.32f, -0.14f, -0.06f, 0.14f, 0.035f)));
                case "play":
                    return Mathf.Min(Mathf.Abs(Circle(0f, 0f, 0.36f)) - 0.028f, Triangle(0.21f, 0f, -0.11f, 0.19f, -0.11f, -0.19f));
                case "dial":
                    float around = Mathf.Max(Mathf.Abs(Circle(0f, 0f, 0.32f)) - 0.035f, Mathf.Min(0.06f - p.x, p.y - 0.12f));
                    return Mathf.Min(around, Triangle(0.42f, 0.02f, 0.4f, 0.32f, 0.16f, 0.14f));
                case "tip":
                    return Triangle(0f, -0.42f, 0.4f, 0.4f, -0.4f, 0.4f);
                default:
                    return 1f;
            }
        }

        private static float Arrow(Vector2 p)
        {
            Vector2 center = p - new Vector2(-0.12f, -0.42f);
            float outer = (new Vector2(center.x / 0.48f, center.y / 0.67f).magnitude - 1f) * 0.5f;
            float inner = (1f - new Vector2(center.x / 0.42f, center.y / 0.4f).magnitude) * 0.4f;
            float tail = Mathf.Max(Mathf.Max(outer, inner), Mathf.Max(-center.x, -center.y));
            float head = Mathf.Max(p.x + 0.06f, (Mathf.Abs(p.y - 0.12f) - (p.x + 0.44f) * 0.8f) * 0.78f);
            return Mathf.Min(tail, head);
        }
        #endregion
    }
}
