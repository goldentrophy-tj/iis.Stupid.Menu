/*
 * ii's Stupid Menu  Modules/Classes/VoxelBlocks/VbHud.cs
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
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes
{
    /// <summary>The VoxelBlocks HUD, bars that bend around the hotbar like a bowl, and the bag you touch or click.</summary>
    public static class VbHud
    {
        private const float Distance = 1.2f, Bowl = 900f, BowlTop = 610f;
        private static readonly Color32 bark = new Color32(38, 28, 20, 205), bed = new Color32(24, 18, 13, 190), amber = new Color32(255, 196, 92, 255), cream = new Color32(246, 234, 208, 255), faded = new Color32(190, 174, 146, 255),
            sap = new Color32(222, 92, 62, 255), moss = new Color32(146, 192, 80, 255), teal = new Color32(84, 216, 202, 255), fire = new Color32(255, 150, 40, 255);

        private sealed class Slot
        {
            public Image back, icon, wear;
            public TextMeshProUGUI count;
            public float wide;
            public VbStack shown;
            public bool made;
        }

        private sealed class Hit
        {
            public Rect area;
            public GameObject page;
            public Action<bool> press;
        }

        private sealed class Entry
        {
            public Image back, icon;
            public TextMeshProUGUI name, needs;
        }

        private static GameObject root;
        private static Canvas canvas;
        private static Material uiMaterial, textMaterial;
        private static readonly Slot[] bar = new Slot[VbBag.Bar];
        private static VbArc health, food, air, airBack, learned, ring, boss;
        private static GameObject vitals, bossBox;
        private static TextMeshProUGUI healthText, foodText, levelText, line, big, bossText;
        private static int seen, style, lastSlot, countdown;
        private static string lineShown, message, deathText;
        private static float messageUntil, nameUntil, iconsAt;
        private static bool on, dirty, moving, missing;
        private static Quaternion facing;

        public static void Enable()
        {
            if (on)
                return;
            on = dirty = true;
            lastSlot = VbBag.Selected;
            VbBag.Changed += OnBag;
            VbWorld.BoxChanged += OnBox;
        }

        public static void Disable()
        {
            if (!on)
                return;
            Close();
            on = false;
            VbBag.Changed -= OnBag;
            VbWorld.BoxChanged -= OnBox;
            bossName = null;
            message = deathText = null;
            Clear();
        }

        private static void Clear()
        {
            if (root != null)
                Object.Destroy(root);
            if (uiMaterial != null)
                Object.Destroy(uiMaterial);
            if (textMaterial != null)
                Object.Destroy(textMaterial);
            root = null;
            uiMaterial = textMaterial = null;
        }

        private static void OnBag() => dirty = bagDirty = true;

        public static void Say(string text)
        {
            message = text;
            messageUntil = Time.time + 2.5f;
        }

        public static void Died(string cause)
        {
            cause = (cause ?? "").Replace("<", "");
            deathText = cause == "Fall" ? "You fell too far" : cause == "Hunger" ? "You starved" : cause == "Drowning" ? "You ran out of air" : cause == "Magma" || cause == "Fire" ? "You burned up" :
                cause == "Blast" ? "You were blown up" : cause.Length == 0 ? "You died" : "Killed by " + (cause.Length > 24 ? cause.Substring(0, 24) : cause);
            countdown = -1;
        }

        private static string bossName;
        private static float bossHealth;

        /// <summary>A negative health hides it.</summary>
        public static void Boss(string name, float health01)
        {
            bossName = health01 < 0f || float.IsNaN(health01) ? null : name ?? "";
            bossHealth = Mathf.Clamp01(health01);
        }

        public static void Update()
        {
            if (!on || !ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            int now = Style();
            if (root == null || now != style)
            {
                style = now;
                Clear();
                Build();
                if (IsOpen)
                    Reopen();
            }
            bool show = menu == null;
            if (root.activeSelf != show)
                root.SetActive(show);
            if (show)
            {
                Place();
                Refresh();
            }
            UpdateBag(show);
        }

        /// <summary>Every menu setting that changes how the text looks.</summary>
        private static int Style()
        {
            int sum = activeFont != null ? activeFont.GetInstanceID() : 0;
            sum = sum * 31 + (int)activeFontStyle;
            sum = sum * 31 + characterDistance;
            return sum * 64 + (outlineText ? 1 : 0) + (lowercaseMode ? 2 : 0) + (uppercaseMode ? 4 : 0) + (redactText ? 8 : 0) + (translate ? 16 : 0) + (XRSettings.isDeviceActive ? 32 : 0);
        }

        #region Making the HUD
        private static void Build()
        {
            bool vr = XRSettings.isDeviceActive;
            uiMaterial = new Material(GameObj.FindShader("UI/Default"));
            uiMaterial.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            root = new GameObject("iiMenu_VbHud");
            canvas = root.AddComponent<Canvas>();
            canvas.renderMode = vr ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            if (vr)
                root.GetComponent<RectTransform>().sizeDelta = new Vector2(1120f, 720f);
            LightingOverlay.Track(root);
            facing = ToyPlayer.Camera.rotation;

            Transform all = root.transform;
            vitals = Box("Vitals", all, 0f, 0f, 0f, 0f).gameObject;
            Arc(vitals.transform, Bowl - 50f, 13f, -1.2f, -18.5f, bed);
            health = Arc(vitals.transform, Bowl - 50f, 9f, -1.4f, -18.3f, sap);
            Arc(vitals.transform, Bowl - 50f, 13f, 1.2f, 18.5f, bed);
            food = Arc(vitals.transform, Bowl - 50f, 9f, 1.4f, 18.3f, moss);
            airBack = Arc(vitals.transform, Bowl - 68f, 9f, -9f, 9f, bed);
            air = Arc(vitals.transform, Bowl - 68f, 6f, -8.9f, 8.9f, teal);
            learned = Arc(vitals.transform, Bowl + 42f, 4f, -18f, 18f, amber);
            healthText = Around(vitals.transform, Bowl - 50f, -20.2f, 24f, cream);
            foodText = Around(vitals.transform, Bowl - 50f, 20.2f, 24f, cream);
            levelText = Around(vitals.transform, Bowl + 58f, 0f, 20f, amber);

            for (int i = 0; i < bar.Length; i++)
            {
                float angle = (i - 4) * 4.25f;
                RectTransform holder = Box("Slot", all, 0f, 0f, 62f, 62f);
                holder.anchoredPosition = OnBowl(Bowl, angle);
                holder.localRotation = Quaternion.Euler(0f, 0f, angle);
                bar[i] = new Slot { wide = 46f, back = Picture(holder, 0f, 0f, 60f, 60f, bark), icon = Picture(holder, 0f, 1f, 44f, 44f, Color.white), wear = Picture(holder, 0f, -24f, 46f, 4f, moss), count = Label(holder, -3f, -18f, 54f, 20f, TextAlignmentOptions.MidlineRight, cream) };
            }

            line = Label(all, 0f, -172f, 800f, 25f, TextAlignmentOptions.Center, cream);
            big = Label(all, 0f, 110f, 900f, 44f, TextAlignmentOptions.Center, sap);
            ring = Arc(all, 38f, 7f, 180f, -180f, amber);
            ring.rectTransform.anchoredPosition = Vector2.zero;

            bossBox = Box("Boss", all, 0f, 0f, 0f, 0f).gameObject;
            VbArc under = Arc(bossBox.transform, 1500f, 17f, 9.2f, -9.2f, bed);
            boss = Arc(bossBox.transform, 1500f, 11f, -9f, 9f, sap);
            foreach (VbArc arc in new[] { under, boss })
            {
                arc.rectTransform.anchoredPosition = new Vector2(0f, -1220f);
                arc.up = true;
            }
            bossText = Label(bossBox.transform, 0f, 308f, 600f, 30f, TextAlignmentOptions.Center, cream);

            lineShown = null;
            seen = 0;
            countdown = -1;
            dirty = true;
        }

        private static Vector2 OnBowl(float radius, float angle) => new Vector2(Mathf.Sin(angle * Mathf.Deg2Rad) * radius, BowlTop - Mathf.Cos(angle * Mathf.Deg2Rad) * radius);

        private static VbArc Arc(Transform parent, float radius, float thick, float from, float to, Color32 color)
        {
            VbArc arc = Box("Arc", parent, 0f, BowlTop, 0f, 0f).gameObject.AddComponent<VbArc>();
            arc.radius = radius;
            arc.thick = thick;
            arc.from = from;
            arc.to = to;
            arc.color = color;
            arc.material = uiMaterial;
            arc.raycastTarget = false;
            return arc;
        }

        private static TextMeshProUGUI Around(Transform parent, float radius, float angle, float size, Color32 color)
        {
            Vector2 at = OnBowl(radius, angle);
            return Label(parent, at.x, at.y, 120f, size, TextAlignmentOptions.Center, color);
        }

        private static RectTransform Box(string name, Transform parent, float x, float y, float width, float height)
        {
            RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static Image Picture(Transform parent, float x, float y, float width, float height, Color32 color)
        {
            Image image = Box("Picture", parent, x, y, width, height).gameObject.AddComponent<Image>();
            image.sprite = ToyKit.Rounded;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 88f / Mathf.Min(16f, height * 0.5f);
            image.material = uiMaterial;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI Label(Transform parent, float x, float y, float width, float size, TextAlignmentOptions alignment, Color32 color)
        {
            TextMeshProUGUI label = Box("Text", parent, x, y, width, size * 1.4f).gameObject.AddComponent<TextMeshProUGUI>();
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            ToyPlayer.StyleText(label, "");
            if (textMaterial == null)
            {
                textMaterial = new Material(label.fontSharedMaterial);
                textMaterial.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
                textMaterial.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                textMaterial.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.7f));
                textMaterial.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.5f);
                textMaterial.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.5f);
                textMaterial.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.3f);
            }
            label.fontSharedMaterial = textMaterial;
            return label;
        }

        private static void Put(TextMeshProUGUI label, string text, bool words = false) => label.SafeSetText(Strings.FollowMenuSettings(text, words));
        #endregion

        #region Showing the HUD
        private static void Refresh()
        {
            if (lastSlot != VbBag.Selected)
            {
                lastSlot = VbBag.Selected;
                nameUntil = Time.time + 1.6f;
            }
            if (dirty || missing && Time.time > iconsAt)
            {
                dirty = missing = false;
                iconsAt = Time.time + 1f;
                for (int i = 0; i < bar.Length; i++)
                {
                    Fill(bar[i], VbBag.Slots[i]);
                    bool chosen = i == VbBag.Selected;
                    bar[i].back.color = chosen ? new Color32(150, 100, 42, 235) : bark;
                    bar[i].back.transform.parent.localScale = Vector3.one * (chosen ? 1.16f : 1f);
                }
            }

            VbBody body = VbPlayer.Body;
            bool creative = VbPlayer.IsCreative;
            if (vitals.activeSelf == creative)
                vitals.SetActive(!creative);
            if (!creative)
            {
                health.Fill = body.Health / VbBody.Most;
                food.Fill = body.Food / VbBody.Most;
                learned.Fill = body.ToNext;
                bool breath = body.Air < VbBody.MostAir - 0.05f;
                if (airBack.enabled != breath)
                    airBack.enabled = air.enabled = breath;
                air.Fill = body.Air / VbBody.MostAir;
                Color32 tint = body.Burning > 0f ? fire : sap;
                if (health.color != (Color)tint)
                    health.color = tint;
                int state = Mathf.CeilToInt(body.Health) + Mathf.CeilToInt(body.Food) * 64 + body.Level * 4096 + 1;
                if (state != seen)
                {
                    seen = state;
                    Put(healthText, Mathf.CeilToInt(body.Health).ToString());
                    Put(foodText, Mathf.CeilToInt(body.Food).ToString());
                    Put(levelText, body.Level.ToString());
                }
            }

            string hint = VbPlayer.Hint;
            string want = messageUntil > Time.time ? message : hint ?? (nameUntil > Time.time && !VbBag.Held.Empty ? VbBag.Held.Item.name : "");
            if (!ReferenceEquals(want, lineShown))
            {
                lineShown = want;
                Put(line, want == hint && hint != null ? (VbPlayer.Vr ? "Right grip: " : "Right click: ") + want : want, true);
            }

            bool use = VbPlayer.Using > 0.01f;
            if (ring.enabled != use)
                ring.enabled = use;
            if (use)
                ring.Fill = VbPlayer.Using;

            int left = VbPlayer.Alive || deathText == null ? 0 : Mathf.CeilToInt(VbPlayer.RespawnIn) + 1;
            if (left != countdown)
            {
                countdown = left;
                Put(big, left == 0 ? "" : left == 1 ? deathText : deathText + "\nBack in " + (left - 1), true);
            }

            bool fight = bossName != null;
            if (bossBox.activeSelf != fight)
                bossBox.SetActive(fight);
            if (fight)
            {
                boss.Fill = bossHealth;
                if (!ReferenceEquals(bossShown, bossName))
                    Put(bossText, bossShown = bossName, true);
            }
            else
                bossShown = null;
        }

        private static string bossShown;

        private static void Fill(Slot slot, VbStack stack)
        {
            Sprite icon = stack.Empty ? null : VbTiles.Icon(stack.id);
            missing |= !stack.Empty && icon == null;
            if (slot.made && slot.shown.id == stack.id && slot.shown.count == stack.count && slot.shown.wear == stack.wear && slot.icon.sprite == icon)
                return;
            slot.made = true;
            slot.shown = stack;
            slot.icon.enabled = icon != null;
            slot.icon.type = Image.Type.Simple;
            slot.icon.sprite = icon;
            Put(slot.count, stack.Empty || stack.count < 2 ? "" : stack.count.ToString());
            float left = stack.Empty || stack.Item.durability == 0 ? 1f : 1f - stack.wear / (float)stack.Item.durability;
            slot.wear.enabled = left < 1f;
            if (left >= 1f)
                return;
            slot.wear.color = Color.Lerp(sap, moss, left);
            slot.wear.rectTransform.sizeDelta = new Vector2(Mathf.Max(5f, slot.wide * left), slot.wear.rectTransform.sizeDelta.y);
        }

        private static void Place()
        {
            if (canvas.renderMode != RenderMode.WorldSpace)
            {
                canvas.scaleFactor = Screen.height / 800f;
                return;
            }
            Transform camera = ToyPlayer.Camera, all = root.transform;
            if (all.parent != camera)
                all.SetParent(camera, false);
            float real = ToyPlayer.Scale / camera.lossyScale.x;
            Vector3 angles = camera.eulerAngles;
            Quaternion target = Quaternion.Euler(Mathf.Clamp(Mathf.DeltaAngle(0f, angles.x), -60f, 60f), angles.y, 0f);
            float off = Quaternion.Angle(facing, target);
            if (off > 60f)
                facing = target;
            moving = off > 15f || moving && off > 1.5f;
            if (moving)
                facing = Quaternion.Slerp(facing, target, 1f - Mathf.Exp(-6f * Time.deltaTime));
            Quaternion turn = Quaternion.Inverse(camera.rotation) * facing;
            all.localRotation = turn;
            all.localPosition = turn * Vector3.forward * (Distance * real);
            all.localScale = Vector3.one * (Distance * 0.00089f * real);
        }
        #endregion

        #region The bag
        private const int Rows = 10, Most = 24;
        private static readonly Vector2 size = new Vector2(1000f, 740f);
        private static readonly List<Hit> hits = new List<Hit>();
        private static readonly Slot[] bagSlots = new Slot[VbBag.Size], worn = new Slot[3], crate = new Slot[Most], kiln = new Slot[3];
        private static readonly Entry[] entries = new Entry[Rows];
        private static readonly List<VbRecipe> recipes = new List<VbRecipe>();
        private static ushort[] catalogue;
        private static GameObject holder, makePage, cratePage, kilnPage;
        private static ToyPanel panel;
        private static Slot carried;
        private static Image cookBar, burnBar;
        private static TextMeshProUGUI title, pageText;
        private static Vector3Int? box;
        private static Vector2 cursor;
        private static int page;
        private static bool bagDirty, bench;
        private static float benchAt, moveAt;

        public static bool IsOpen { get; private set; }

        public static void Toggle()
        {
            if (IsOpen)
                Close();
            else
                Open(null);
        }

        public static void OpenBox(Vector3Int cell) => Open(cell);

        private static void Open(Vector3Int? cell)
        {
            if (!on || !VbPlayer.Alive)
                return;
            Close();
            box = cell;
            IsOpen = true;
            page = 0;
            Reopen();
        }

        private static void Reopen()
        {
            Drop();
            BuildBag();
            PlaceBag();
            bagDirty = true;
            benchAt = 0f;
        }

        public static void Close()
        {
            if (!IsOpen)
                return;
            IsOpen = false;
            Drop();
            VbBag.PutAway();
        }

        private static void Drop()
        {
            hits.Clear();
            if (holder != null)
                Object.Destroy(holder);
            holder = null;
            panel = null;
        }

        private static void OnBox(Vector3Int cell) => bagDirty |= cell == box;

        private static void BuildBag()
        {
            holder = new GameObject("iiMenu_VbBag");
            holder.transform.SetParent(ToyWorld.Root, false);
            panel = new ToyPanel("Bag", holder.transform, size, 0.62f);
            LightingOverlay.Track(holder);
            Transform all = panel.Page("All");
            panel.Box(all, new Rect(0f, 0f, size.x, size.y), new Color32(30, 23, 16, 242), 34f);
            panel.Box(all, new Rect(14f, 76f, size.x - 28f, 336f), new Color32(44, 34, 23, 255), 24f);
            title = panel.Text(all, new Rect(30f, 14f, 380f, 50f), "", 34f, TextAlignmentOptions.MidlineLeft, cream);
            pageText = panel.Text(all, new Rect(690f, 14f, 110f, 50f), "", 26f, TextAlignmentOptions.Center, faded);

            Button(all, new Rect(430f, 14f, 140f, 50f), "Drop", one => VbPlayer.Throw(VbBag.TakeCarried(one ? 1 : 255)), moss);
            Button(all, new Rect(620f, 14f, 66f, 50f), "<", _ => Turn(-1));
            Button(all, new Rect(804f, 14f, 66f, 50f), ">", _ => Turn(1));
            Button(all, new Rect(904f, 14f, 66f, 50f), "X", _ => Close(), sap);

            for (int i = 0; i < 3; i++)
            {
                int part = i;
                worn[i] = NewSlot(all, 30f, 92f + i * 104f, _ => VbBag.PressWorn(part), new Color32(58, 66, 38, 255));
            }
            for (int i = 0; i < VbBag.Size; i++)
            {
                int slot = i, row = i < VbBag.Bar ? 2 : i / VbBag.Bar - 1;
                bagSlots[i] = NewSlot(all, 54f + i % VbBag.Bar * 100f, 426f + row * 100f + (row == 2 ? 8f : 0f), one => VbBag.Press(ref VbBag.Slots[slot], one), new Color32(62, 46, 31, 255));
            }

            makePage = panel.Page("Make").gameObject;
            for (int i = 0; i < Rows; i++)
            {
                int row = i;
                Rect area = new Rect(146f + i / 5 * 416f, 88f + i % 5 * 63f, 408f, 58f);
                Entry entry = entries[i] = new Entry { back = panel.Box(makePage.transform, area, bark, 12f) };
                entry.icon = panel.Box(entry.back.transform, new Rect(6f, 5f, 48f, 48f), Color.white);
                entry.icon.type = Image.Type.Simple;
                entry.name = panel.Text(entry.back.transform, new Rect(64f, 2f, 338f, 30f), "", 25f, TextAlignmentOptions.MidlineLeft, cream);
                entry.needs = panel.Text(entry.back.transform, new Rect(64f, 30f, 338f, 25f), "", 19f, TextAlignmentOptions.MidlineLeft, faded);
                hits.Add(new Hit { area = area, page = makePage, press = _ => Make(row) });
            }

            cratePage = panel.Page("Crate").gameObject;
            for (int i = 0; i < Most; i++)
            {
                int slot = i;
                crate[i] = NewSlot(cratePage.transform, 158f + i % 8 * 100f, 92f + i / 8 * 104f, one => PressBox(slot, one), new Color32(70, 52, 30, 255), cratePage);
            }

            kilnPage = panel.Page("Kiln").gameObject;
            string[] names = { "Put in", "Fuel", "Done" };
            for (int i = 0; i < 3; i++)
            {
                int slot = i;
                float x = 300f + i * 210f;
                kiln[i] = NewSlot(kilnPage.transform, x, 180f, one => PressBox(slot, one), new Color32(70, 52, 30, 255), kilnPage);
                panel.Text(kilnPage.transform, new Rect(x - 40f, 130f, 172f, 40f), names[i], 26f, TextAlignmentOptions.Center, faded);
            }
            panel.Box(kilnPage.transform, new Rect(300f, 300f, 512f, 18f), bed, 9f);
            cookBar = panel.Box(kilnPage.transform, new Rect(300f, 300f, 512f, 18f), amber, 9f);
            panel.Box(kilnPage.transform, new Rect(300f, 330f, 512f, 12f), bed, 6f);
            burnBar = panel.Box(kilnPage.transform, new Rect(300f, 330f, 512f, 12f), fire, 6f);

            carried = NewSlot(panel.Page("Carried"), 0f, 0f, null, new Color32(0, 0, 0, 0));
            kind = 0;
        }

        private static int kind;

        private static Slot NewSlot(Transform parent, float x, float y, Action<bool> press, Color32 color, GameObject on = null)
        {
            Rect area = new Rect(x, y, 92f, 92f);
            Slot slot = new Slot { wide = 74f, back = panel.Box(parent, area, color, 16f) };
            Transform inside = slot.back.transform;
            slot.icon = panel.Box(inside, new Rect(13f, 11f, 66f, 66f), Color.white);
            slot.wear = panel.Box(inside, new Rect(9f, 81f, 74f, 5f), moss, 3f);
            slot.count = panel.Text(inside, new Rect(8f, 58f, 78f, 30f), "", 27f, TextAlignmentOptions.MidlineRight, cream);
            if (press != null)
                hits.Add(new Hit { area = area, page = on != null ? on : parent.gameObject, press = press });
            return slot;
        }

        private static void Button(Transform parent, Rect area, string text, Action<bool> press, Color32? color = null)
        {
            Image back = panel.Box(parent, area, color ?? new Color32(92, 68, 42, 255), 16f);
            panel.Text(back.transform, new Rect(4f, 2f, area.width - 8f, area.height - 4f), text, 28f, TextAlignmentOptions.Center, color.HasValue ? new Color32(28, 20, 14, 255) : cream);
            hits.Add(new Hit { area = area, page = parent.gameObject, press = press });
        }

        private static void PlaceBag()
        {
            Transform at = holder.transform;
            if (!VbPlayer.Vr && TPC != null)
            {
                // Close enough to be in front of everything, and always filling the same part of the window
                float far = Mathf.Max(TPC.nearClipPlane * 1.5f, 0.3f);
                at.SetPositionAndRotation(TPC.transform.position + TPC.transform.forward * far, TPC.transform.rotation);
                float tall = TPC.orthographic ? TPC.orthographicSize * 2f : 2f * far * Mathf.Tan(TPC.fieldOfView * 0.5f * Mathf.Deg2Rad);
                at.localScale = Vector3.one * (tall * 0.78f / (0.62f * size.y / size.x));
                return;
            }
            Vector3 way = Vector3.ProjectOnPlane(ToyPlayer.Camera.forward, Vector3.up).normalized, eyes = ToyPlayer.Camera.position;
            Vector3 spot = eyes + (way * 0.5f + Vector3.down * 0.12f) * ToyPlayer.Scale;
            at.SetPositionAndRotation(spot, Quaternion.LookRotation(spot - eyes));
            at.localScale = Vector3.one * ToyPlayer.Scale;
        }

        private static void UpdateBag(bool show)
        {
            if (!IsOpen)
                return;
            if (!VbPlayer.Alive || box.HasValue && ((VbWorld.Middle(box.Value) - ToyPlayer.Head).sqrMagnitude > 16f * Mathf.Max(1f, ToyPlayer.Scale * ToyPlayer.Scale) || BoxKind() == 0))
            {
                Close();
                return;
            }
            if (holder == null)
                Reopen();
            if (holder.activeSelf != show)
                holder.SetActive(show);
            if (!show)
                return;
            bool vr = VbPlayer.Vr;
            if (!vr || (holder.transform.position - ToyPlayer.Camera.position).sqrMagnitude > 1.1f * 1.1f * ToyPlayer.Scale * ToyPlayer.Scale)
                PlaceBag();

            if (vr)
            {
                panel.Update();
                for (int hand = 0; hand < 2; hand++)
                    if (panel != null && panel.Touch(hand, out Vector2 spot, out bool began))
                    {
                        cursor = spot;
                        if (began)
                            Press(spot, hand == 0);
                    }
            }
            else
                Mice();
            if (!IsOpen)
                return;

            if (Time.time >= benchAt)
            {
                benchAt = Time.time + 0.5f;
                bool near = NearBench();
                bagDirty |= near != bench || missing;
                bench = near;
            }
            if (bagDirty)
                RefreshBag();
            if (kind == VbData.Kiln)
                Heat();
            bool carrying = !VbBag.Carried.Empty;
            if (carried.back.gameObject.activeSelf != carrying)
                carried.back.gameObject.SetActive(carrying);
            if (carrying)
                carried.back.rectTransform.anchoredPosition = new Vector2(cursor.x + 34f, -cursor.y - 26f);
        }

        private static void Mice()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || TPC == null)
                return;
            if (Cursor.lockState == CursorLockMode.Locked)
                // Walking mods keep the cursor in the middle, so it moves by itself here
                cursor += new Vector2(mouse.delta.ReadValue().x, -mouse.delta.ReadValue().y) * (size.y / (Screen.height * 0.78f));
            else
            {
                Ray ray = VbPlayer.MouseRay();
                if (new Plane(holder.transform.forward, panel.root.position).Raycast(ray, out float far))
                {
                    Vector3 local = panel.root.InverseTransformPoint(ray.GetPoint(far));
                    cursor = new Vector2(local.x + size.x * 0.5f, size.y * 0.5f - local.y);
                }
            }
            cursor = new Vector2(Mathf.Clamp(cursor.x, -60f, size.x + 60f), Mathf.Clamp(cursor.y, -60f, size.y + 60f));
            ShowPointer();
            bool right = mouse.rightButton.wasPressedThisFrame;
            if (right || mouse.leftButton.wasPressedThisFrame)
                Press(cursor, right);
        }

        private static Image pointer;

        private static void ShowPointer()
        {
            bool need = Cursor.lockState == CursorLockMode.Locked;
            if (pointer == null)
            {
                if (!need)
                    return;
                pointer = panel.Box(panel.Page("Pointer"), new Rect(0f, 0f, 14f, 14f), amber, 7f);
            }
            pointer.enabled = need;
            pointer.rectTransform.anchoredPosition = new Vector2(cursor.x, -cursor.y);
        }

        private static void Press(Vector2 spot, bool one)
        {
            if (VbPlayer.Waiting || Time.unscaledTime < moveAt)
                return;
            foreach (Hit hit in hits)
            {
                if (!hit.area.Contains(spot) || !hit.page.activeInHierarchy)
                    continue;
                moveAt = Time.unscaledTime + 0.1f;
                if (VbPlayer.Vr)
                    ToyPlayer.Vibrate(one, 0.6f, 0.04f);
                VbSounds.Play("pickup", holder.transform.position, 0.25f);
                hit.press(one);
                return;
            }
        }

        private static byte BoxKind()
        {
            byte block = box.HasValue ? VbWorld.Block(VbWorld.Get(box.Value)) : (byte)0;
            return block == VbData.Crate || block == VbData.Kiln ? block : (byte)0;
        }

        private static void PressBox(int slot, bool one)
        {
            if (!box.HasValue)
                return;
            VbAction action = new VbAction { cell = box.Value, id = slot, point = VbWorld.Middle(box.Value) };
            if (VbBag.Carried.Empty)
                action.kind = VbAct.BoxTake;
            else
            {
                action.kind = VbAct.BoxPut;
                action.stack = VbBag.TakeCarried(one ? 1 : 255);
            }
            VbWorld.Do(action);
        }

        private static bool NearBench()
        {
            Vector3Int middle = VbWorld.CellAt(ToyPlayer.Head);
            for (int x = -5; x <= 5; x++)
                for (int y = -5; y <= 4; y++)
                    for (int z = -5; z <= 5; z++)
                        if (VbWorld.Block(VbWorld.Get(middle + new Vector3Int(x, y, z))) == VbData.Workbench)
                            return true;
            return false;
        }

        private static int Pages => Mathf.Max(1, ((VbPlayer.IsCreative ? Catalogue.Length : VbData.Recipes.Count) + Rows - 1) / Rows);
        private static ushort[] Catalogue => catalogue ??= VbData.Items.Keys.Where(id => id != VbData.Water && id != VbData.Magma).OrderBy(id => id).ToArray();

        private static void Turn(int way)
        {
            page = (page + way + Pages) % Pages;
            bagDirty = true;
        }

        private static void Make(int row)
        {
            int index = page * Rows + row;
            if (VbPlayer.IsCreative)
            {
                if (index >= Catalogue.Length)
                    return;
                VbStack full = new VbStack(Catalogue[index], VbData.Item(Catalogue[index]).stack);
                if (VbBag.Room(full) >= full.count)
                    VbBag.Add(full);
                return;
            }
            if (index >= recipes.Count)
                return;
            VbRecipe recipe = recipes[index];
            if (VbBag.Make(recipe, bench))
                VbSounds.Play("craft", holder.transform.position, 0.7f);
            else
                Say(recipe.bench && !bench ? "Stand near a workbench" : VbBag.CanMake(recipe, bench) ? "Your bag is full" : "You need more for that");
        }

        private static void RefreshBag()
        {
            bagDirty = missing = false;
            int now = BoxKind();
            if (kind != now || !title.text.Any())
                Put(title, now == VbData.Crate ? "Crate" : now == VbData.Kiln ? "Kiln" : VbPlayer.IsCreative ? "Everything" : "Bag", true);
            kind = now;
            makePage.SetActive(now == 0);
            cratePage.SetActive(now == VbData.Crate);
            kilnPage.SetActive(now == VbData.Kiln);

            for (int i = 0; i < bagSlots.Length; i++)
            {
                Fill(bagSlots[i], VbBag.Slots[i]);
                if (i < VbBag.Bar)
                    bagSlots[i].back.color = i == VbBag.Selected ? new Color32(132, 90, 40, 255) : new Color32(76, 57, 36, 255);
            }
            for (int i = 0; i < worn.Length; i++)
                Fill(worn[i], VbBag.Worn[i]);
            Fill(carried, VbBag.Carried);

            if (now != 0)
            {
                Slot[] slots = now == VbData.Crate ? crate : kiln;
                VbWorld.Boxes.TryGetValue(box.Value, out VbBox inside);
                for (int i = 0; i < slots.Length; i++)
                    Fill(slots[i], inside != null && i < inside.slots.Length ? inside.slots[i] : default);
                Put(pageText, "");
                return;
            }

            page = Mathf.Min(page, Pages - 1);
            Put(pageText, $"{page + 1} / {Pages}");
            bool creative = VbPlayer.IsCreative;
            if (!creative)
            {
                // What you can make right now comes first
                recipes.Clear();
                recipes.AddRange(VbData.Recipes.OrderBy(recipe => VbBag.CanMake(recipe, bench) ? 0 : VbBag.CanMake(recipe, true) ? 1 : 2));
            }
            for (int i = 0; i < Rows; i++)
            {
                int index = page * Rows + i;
                Entry entry = entries[i];
                bool any = index < (creative ? Catalogue.Length : recipes.Count);
                entry.back.gameObject.SetActive(any);
                if (!any)
                    continue;
                VbStack makes = creative ? new VbStack(Catalogue[index]) : recipes[index].makes;
                bool can = creative || VbBag.CanMake(recipes[index], bench);
                entry.back.color = can ? new Color32(96, 82, 36, 255) : new Color32(38, 29, 20, 255);
                entry.icon.sprite = VbTiles.Icon(makes.id);
                entry.icon.enabled = entry.icon.sprite != null;
                entry.icon.color = can ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                missing |= entry.icon.sprite == null;
                Put(entry.name, makes.Item.name + (makes.count > 1 ? " x" + makes.count : ""), true);
                entry.name.color = can ? cream : faded;
                Put(entry.needs, creative ? "" : string.Join(", ", recipes[index].needs.Select(need => need.count + " " + VbData.Item(need.id).name)) + (recipes[index].bench && !bench ? ", workbench" : ""), true);
            }
        }

        private static void Heat()
        {
            VbWorld.Boxes.TryGetValue(box.Value, out VbBox inside);
            float cook = inside == null ? 0f : Mathf.Clamp01(inside.cook / VbWorld.CookTime), burn = inside == null ? 0f : Mathf.Clamp01(inside.burn / 60f);
            Stretch(cookBar, cook);
            Stretch(burnBar, burn);
        }

        private static void Stretch(Image image, float amount)
        {
            float wide = Mathf.Round(512f * amount);
            bool show = wide >= 18f;
            if (image.enabled != show)
                image.enabled = show;
            RectTransform rect = image.rectTransform;
            if (!show || rect.sizeDelta.x == wide)
                return;
            rect.sizeDelta = new Vector2(wide, rect.sizeDelta.y);
            rect.anchoredPosition = new Vector2(300f + wide * 0.5f, rect.anchoredPosition.y);
        }
        #endregion
    }

    /// <summary>A bar along a circle that gets thinner at both ends, like a root. Angles are in degrees from straight down, or from straight up.</summary>
    public sealed class VbArc : MaskableGraphic
    {
        public float radius, thick, from, to;
        public bool up;
        private float fill = 1f;

        public float Fill
        {
            get => fill;
            set
            {
                value = Mathf.Clamp01(value);
                if (Mathf.Abs(value - fill) < 0.002f && (value > 0f && value < 1f || value == fill))
                    return;
                fill = value;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (fill <= 0f || radius <= 0f)
                return;
            bool round = Mathf.Abs(to - from) > 300f;
            int steps = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(to - from) * fill * Mathf.Sqrt(radius) / 40f) + 2);
            Color32 solid = color, clear = solid;
            clear.a = 0;
            for (int i = 0; i <= steps; i++)
            {
                float along = fill * i / steps, side = Mathf.Abs(along * 2f - 1f), angle = Mathf.Lerp(from, to, along) * Mathf.Deg2Rad;
                float half = thick * 0.5f * (round ? 1f : 1f - 0.65f * side * side * side);
                Vector2 way = new Vector2(Mathf.Sin(angle), up ? Mathf.Cos(angle) : -Mathf.Cos(angle));
                // Soft edges, since canvases are not smoothed by themselves
                mesh.AddVert(way * (radius + half + 1.2f), clear, Vector2.zero);
                mesh.AddVert(way * (radius + half), solid, Vector2.zero);
                mesh.AddVert(way * (radius - half), solid, Vector2.zero);
                mesh.AddVert(way * (radius - half - 1.2f), clear, Vector2.zero);
                if (i == 0)
                    continue;
                int now = i * 4, last = now - 4;
                for (int part = 0; part < 3; part++)
                {
                    mesh.AddTriangle(last + part, now + part, now + part + 1);
                    mesh.AddTriangle(now + part + 1, last + part + 1, last + part);
                }
            }
        }
    }
}
