/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/VbHud.cs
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

using iiMenu.Modules.Classes.Lighting;
using iiMenu.Modules.Classes.Minecraft.Blocks;
using iiMenu.Modules.Classes.Minecraft.Mobs;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Minecraft.Play
{
    /// <summary>The Minecraft HUD and the windows you touch or click.</summary>
    public static partial class VbHud
    {
        // Everything is placed in Minecraft's own pixels. In VR one of them is Unit long on the canvas
        private const float Distance = 1.2f, Unit = 3.4f;
        private static readonly Color32 white = new Color32(255, 255, 255, 255), black = new Color32(0, 0, 0, 255), grey = new Color32(170, 170, 170, 255), ink = new Color32(64, 64, 64, 255), red = new Color32(255, 85, 85, 255),
            green = new Color32(0, 168, 0, 255), blue = new Color32(85, 85, 255, 255), lime = new Color32(128, 255, 32, 255), aqua = new Color32(85, 255, 255, 255), yellow = new Color32(255, 255, 85, 255);

        private static GameObject root;
        private static Canvas canvas;
        private static Material uiMaterial, textMaterial;
        private static RectTransform low, middle, high;
        private static VbPaint stack, center, boss, mask;
        private static int style, lastSlot, stackShown, centerShown, bossShown, maskShown, aboveShown, health, healthBefore, blinkUntil;
        private static string message, deathText;
        private static float messageUntil, nameUntil, iconsAt, hurtAt;
        private static bool on, moving;
        private static Quaternion facing;

        public static void Enable()
        {
            if (on)
                return;
            on = true;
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
            mirror?.Free();
            mirror = null;
            corners[0] = null;
            root = spare = null;
            uiMaterial = textMaterial = null;
        }

        private static void OnBag()
        {
            bagDirty = true;
            stackShown = 0;
        }

        public static void Say(string text)
        {
            message = text;
            messageUntil = Time.time + 2.5f;
        }

        public static void Died(string cause)
        {
            cause = (cause ?? "").Replace("<", "");
            deathText = cause == "Fall" ? "You fell too far" : cause == "Hunger" ? "You starved" : cause == "Drowning" ? "You ran out of air" : cause == "Lava" || cause == "Fire" ? "You burned up" :
                cause == "Wall" ? "You flew into a wall" : cause == "Blast" ? "You were blown up" : cause == "Lightning" ? "You were struck by lightning" : cause.Length == 0 ? "" : "Killed by " + (cause.Length > 24 ? cause.Substring(0, 24) : cause);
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
        private static int Style() => (lowercaseMode ? 2 : 0) + (uppercaseMode ? 4 : 0) + (redactText ? 8 : 0) + (translate ? 16 : 0) + (XRSettings.isDeviceActive ? 32 : 0);

        #region Showing the HUD
        private static void Build()
        {
            bool vr = XRSettings.isDeviceActive;
            uiMaterial = new Material(GameObj.FindShader("UI/Default"));
            textMaterial = new Material(VbPaint.Font.material);
            foreach (Material material in new[] { uiMaterial, textMaterial })
                material.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            root = new GameObject("iiMenu_VbHud");
            canvas = root.AddComponent<Canvas>();
            canvas.renderMode = vr ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            if (vr)
                root.GetComponent<RectTransform>().sizeDelta = new Vector2(1120f, 720f);
            LightingOverlay.Track(root);
            spare = new GameObject("Spare");
            spare.transform.SetParent(root.transform, false);
            spare.SetActive(false);
            facing = ToyPlayer.Camera.rotation;

            mask = vr ? null : new VbPaint(Group("Mask", 0.5f, 0f), 1f, uiMaterial, textMaterial);
            low = Group("Low", vr ? 0.5f : 0f, vr ? -327f : 0f);
            middle = Group("Middle", 0.5f, 0f);
            high = Group("High", vr ? 0.5f : 1f, vr ? 320f : 0f);
            float unit = vr ? Unit : 1f;
            stack = new VbPaint(low, unit, uiMaterial, textMaterial);
            center = new VbPaint(middle, unit, uiMaterial, textMaterial);
            boss = new VbPaint(high, unit, uiMaterial, textMaterial);
            stackShown = centerShown = bossShown = maskShown = 0;
        }

        private static RectTransform Group(string name, float anchor, float y)
        {
            RectTransform group = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            group.SetParent(root.transform, false);
            group.anchorMin = group.anchorMax = new Vector2(0.5f, anchor);
            group.anchoredPosition = new Vector2(0f, y);
            group.sizeDelta = Vector2.zero;
            return group;
        }

        /// <summary>Screen pixels for one of Minecraft's, like its automatic GUI size.</summary>
        private static int Zoom => Mathf.Max(1, Mathf.Min(Screen.width / 320, Screen.height / 240));

        private static int Mix(int state, int value) => state * 31 + value;

        private static bool Changed(ref int shown, int state)
        {
            // 0 stands for nothing drawn yet
            state = state == 0 ? 1 : state;
            if (shown == state)
                return false;
            shown = state;
            return true;
        }

        private static void Refresh()
        {
            bool parts = VbTiles.Hud != null;
            if (low.gameObject.activeSelf == IsOpen)
                low.gameObject.SetActive(!IsOpen);
            // In VR the boss bar would cross the window
            bool bar = !IsOpen || canvas.renderMode != RenderMode.WorldSpace;
            if (high.gameObject.activeSelf != bar)
                high.gameObject.SetActive(bar);
            if (stack.missing && Time.time > iconsAt)
            {
                iconsAt = Time.time + 1f;
                stackShown = 0;
            }
            RefreshMask();
            RefreshStack(parts);
            RefreshEffects(parts);
            stack.Shine();

            bool death = !VbPlayer.Alive && deathText != null;
            int used = VbPlayer.Using > 0.01f ? Mathf.CeilToInt(VbPlayer.Using * 14f) : 0, left = death ? Mathf.CeilToInt(VbPlayer.RespawnIn) : 0;
            if (Changed(ref centerShown, Mix(Mix(Mix(parts ? 1 : 2, used), death ? left + 1 : 0), canvas.renderMode == RenderMode.WorldSpace ? 0 : Screen.width + Screen.height)))
            {
                center.Begin();
                if (death)
                {
                    float wide = canvas.renderMode == RenderMode.WorldSpace ? 2000f : Mathf.Max(Screen.width, Screen.height);
                    center.Fill(-wide, -wide, wide * 2f, wide * 2f, new Color32(112, 16, 16, 110));
                    center.Text("You died!", 0f, -44f, white, 0.5f, true, 2f);
                    center.Text(deathText, 0f, -18f, white);
                    if (left > 0)
                        center.Text("Back in " + left, 0f, -4f, yellow);
                }
                else if (used > 0)
                {
                    center.Part(VbTiles.UseBack, -8f, 9f);
                    center.Part(Cut(VbTiles.Use, 0, 0, used + 1, 4), -8f, 9f);
                }
                center.End();
            }

            int life = bossName == null ? -1 : Mathf.CeilToInt(bossHealth * 182f);
            if (!Changed(ref bossShown, Mix(Mix(parts ? 1 : 2, life), bossName?.GetHashCode() ?? 0)))
                return;
            boss.Begin();
            if (bossName != null)
            {
                boss.Part(VbTiles.BossBack, -91f, 12f);
                if (life > 0)
                    boss.Part(Cut(VbTiles.Boss, 0, 0, life, 5), -91f, 12f);
                boss.Text(bossName, 0f, 3f, white);
            }
            boss.End();
        }

        private static RectInt Cut(RectInt part, int x, int y, int width, int height) => new RectInt(part.x + x, part.y + y, width, height);

        private static int Shake(int tick, int which) => (int)((uint)(tick * 7919 + which * 104729) * 2654435761u >> 24);

        private static void RefreshStack(bool parts)
        {
            if (lastSlot != VbBag.Selected)
            {
                lastSlot = VbBag.Selected;
                nameUntil = Time.time + 2f;
            }
            VbBody body = VbPlayer.Body;
            bool creative = VbPlayer.IsCreative;
            int tick = (int)(Time.time * 20f), now = Mathf.CeilToInt(body.Health), food = Mathf.CeilToInt(body.Food);
            if (now < health)
            {
                blinkUntil = tick + 20;
                hurtAt = Time.time;
            }
            else if (Time.time > hurtAt + 1f)
                healthBefore = now;
            health = now;
            bool blink = blinkUntil > tick && (blinkUntil - tick) / 3 % 2 == 1, weak = now <= 4, hungry = body.Saturation <= 0f && tick % (food * 3 + 1) == 0;
            bool breath = body.Under || body.Air < VbBody.MostAir;
            int whole = breath ? Mathf.CeilToInt((body.Air - 0.1f) * 10f / VbBody.MostAir) : 0, bubbles = breath ? Mathf.CeilToInt(body.Air * 10f / VbBody.MostAir) : 0;
            int learned = (int)(body.ToNext * 183f), armour = VbBag.Armour;
            string name = nameUntil > Time.time && !VbBag.Held.Empty ? VbBrewing.NameOf(VbBag.Held) : null, hint = VbPlayer.Hint, want = messageUntil > Time.time ? message : hint;
            int fade = name == null ? 0 : Mathf.CeilToInt(Mathf.Clamp01((nameUntil - Time.time) * 2f) * 15f);

            int state = Mix(Mix(Mix(parts ? 1 : 2, VbBag.Selected), want?.GetHashCode() ?? 0), ReferenceEquals(want, hint) ? 1 : 0);
            state = Mix(Mix(state, name?.GetHashCode() ?? 0), fade);
            state = creative ? Mix(state, -1) : Mix(Mix(Mix(Mix(Mix(Mix(Mix(state, now * 64 + food), blink ? healthBefore + 1 : 0), weak || hungry ? tick : 0), whole * 32 + bubbles), learned), body.Level), armour);
            if (!Changed(ref stackShown, state))
                return;

            stack.Begin();
            stack.Part(VbTiles.Hotbar, -91f, -22f);
            if (!VbBag.Off[0].Empty)
            {
                stack.Part(VbTiles.OffHand, -120f, -23f);
                stack.Item(VbBag.Off[0], -117f, -19f);
            }
            stack.Part(VbTiles.Selected, -92f + VbBag.Selected * 20f, -23f);
            for (int i = 0; i < VbBag.Bar; i++)
                stack.Item(VbBag.Slots[i], -88f + i * 20f, -19f);
            if (!creative)
            {
                stack.Part(VbTiles.XpBack, -91f, -29f);
                if (learned > 0)
                    stack.Part(Cut(VbTiles.Xp, 0, 0, Mathf.Min(learned, 182), 5), -91f, -29f);
                for (int i = 9; i >= 0; i--)
                {
                    float x = -91f + i * 8f, y = -39f + (weak ? Shake(tick, i) & 1 : 0);
                    stack.Part(blink ? VbTiles.HeartBackBlink : VbTiles.HeartBack, x, y);
                    if (blink && i * 2 < healthBefore)
                        stack.Part(i * 2 + 1 == healthBefore ? VbTiles.HeartHalfBlink : VbTiles.HeartBlink, x, y);
                    if (i * 2 < now)
                        stack.Part(i * 2 + 1 == now ? VbTiles.HeartHalf : VbTiles.Heart, x, y);
                    if (armour > 0)
                        stack.Part(i * 2 + 1 < armour ? VbTiles.Armour : i * 2 + 1 == armour ? VbTiles.ArmourHalf : VbTiles.ArmourBack, x, -49f);

                    x = 82f - i * 8f;
                    y = -39f + (hungry ? Shake(tick, i + 20) % 3 - 1 : 0);
                    stack.Part(VbTiles.FoodBack, x, y);
                    if (i * 2 < food)
                        stack.Part(i * 2 + 1 == food ? VbTiles.FoodHalf : VbTiles.Food, x, y);
                    if (i < bubbles)
                        stack.Part(i < whole ? VbTiles.Bubble : VbTiles.BubblePop, x, -49f);
                }
                if (body.Level > 0)
                {
                    foreach (Vector2 off in around)
                        stack.Text(body.Level.ToString(), off.x, -35f + off.y, black, 0.5f, false);
                    stack.Text(body.Level.ToString(), 0f, -35f, lime, 0.5f, false);
                }
            }
            if (name != null)
                stack.Text(name, 0f, creative ? -45f : -59f, new Color32(255, 255, 255, (byte)(fade * 17)));
            if (want != null)
                stack.Text(want == hint ? (VbPlayer.Vr ? "Right grip: " : "Right click: ") + want : want, 0f, -72f, white);
            stack.End();
        }

        // What you see out of a pumpkin: 1 is a bit darker and 2 is dark
        private static readonly string[] pumpkin = { "2222222222222222", "2221112222111222", "2210001221000122", "2100000110000012", "2100000000000012", "2210000000000122", "2100000000000012", "2211000000001122", "2222222222222222" };

        private static void RefreshMask()
        {
            if (mask == null || !Changed(ref maskShown, VbPumpkin.Mine ? Mix(Screen.width, Screen.height) : 1))
                return;
            mask.Begin();
            float wide = Screen.width / (float)Zoom, tall = Screen.height / (float)Zoom, across = wide / 16f, down = tall / pumpkin.Length;
            for (int y = 0; VbPumpkin.Mine && y < pumpkin.Length; y++)
                for (int x = 0, run; x < 16; x += run)
                {
                    for (run = 1; x + run < 16 && pumpkin[y][x + run] == pumpkin[y][x];)
                        run++;
                    if (pumpkin[y][x] != '0')
                        mask.Fill(x * across - wide * 0.5f, y * down - tall * 0.5f, run * across, down, new Color32(18, 10, 2, (byte)((pumpkin[y][x] - '0') * 60)));
                }
            mask.End();
        }

        private static readonly Vector2[] around = { Vector2.left, Vector2.right, Vector2.up, Vector2.down };

        private static void Place()
        {
            if (canvas.renderMode != RenderMode.WorldSpace)
            {
                int zoom = Zoom;
                canvas.scaleFactor = zoom;
                // With an odd window the middle is between two pixels, which would blur everything
                float x = (Screen.width & 1) * -0.5f / zoom;
                low.anchoredPosition = high.anchoredPosition = new Vector2(x, 0f);
                middle.anchoredPosition = new Vector2(x, (Screen.height & 1) * -0.5f / zoom);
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

        #region The windows
        // In Minecraft's pixels too. In VR one of them is 3.3 mm, so a slot is as wide as a gorilla finger needs
        private const int Wide = 300, Top = 10, Window = 176, Tall = 148, BookWide = 116, InBook = 16;
        // The creative window in the middle, with tabs above and below it
        private const int Side = 52, Roof = 40, TabWindow = 195, TabTall = 136, Rows = 5, SearchTab = 0, BagTab = 1, LastColumn = 6;
        private const float Pixel = 0.0033f;

        private sealed class Hit
        {
            public Rect area;
            public Action<bool> press;
            public VbStack stack;
            public VbRecipe recipe;
            public string name;
            /// <summary>What the tip says instead of what is in the slot.</summary>
            public (string text, Color32 color)[] lines;
        }

        private static readonly List<Hit> hits = new List<Hit>();
        private static readonly List<Rect> plates = new List<Rect>();
        private static readonly List<VbRecipe> recipes = new List<VbRecipe>();
        private static readonly List<(string text, Color32 color)> tip = new List<(string, Color32)>();
        private static readonly (string name, ushort icon, bool up, int column)[] tabs =
        {
            ("Search Items", 0, true, LastColumn), ("Survival Inventory", VbData.Crate, false, LastColumn),
            ("Building Blocks", VbData.Brick, true, 0), ("Colored Blocks", VbData.FirstWool + 9, true, 1), ("Natural Blocks", VbData.MossLoam, true, 2), ("Functional Blocks", VbData.Workbench, true, 3), ("Redstone Blocks", VbData.RedstoneDust, true, 4),
            ("Tools & Utilities", VbData.ToolId(4, VbTool.Pick), false, 0), ("Combat", VbData.ToolId(4, VbTool.Blade), false, 1), ("Food & Drinks", VbData.RoastMeat, false, 2), ("Ingredients", VbData.IronBar, false, 3), ("Spawn Eggs", VbData.SpawnEgg + (int)VbMobKind.Pig, false, 4)
        };
        private static readonly List<ushort> found = new List<ushort>();
        private static ushort[] catalogue;
        private static GameObject holder, spare;
        private static readonly RectTransform[] corners = new RectTransform[3];
        private static ToyPanel panel;
        private static VbPaint bag, above;
        private static VbMirror mirror;
        private static VbRecipe chosen;
        private static Vector3Int? box;
        private static Vector2 cursor;
        private static string note, search = "";
        private static int page, kind, heat, tab = 2, row, tallness = 180;
        private static bool bagDirty, bench, pointing, creative;
        private static Hit hover;
        private static float benchAt, moveAt;

        public static bool IsOpen { get; private set; }
        /// <summary>The chest, barrel or furnace that you look into.</summary>
        public static Vector3Int? OpenCell => IsOpen ? box : null;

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
            search = "";
            chosen = null;
            Reopen();
        }

        private static void Reopen()
        {
            Drop();
            creative = Creative;
            FindBoxes();
            tallness = creative ? 216 : 180 + Lower;
            holder = new GameObject("iiMenu_VbBag");
            holder.transform.SetParent(ToyWorld.Root, false);
            panel = new ToyPanel("Inventory", holder.transform, new Vector2(Wide, tallness), Wide);
            LightingOverlay.Track(holder);
            if (corners[0] == null)
            {
                bag = new VbPaint(Corner(0, "All"), 1f, null, null);
                mirror?.Free();
                mirror = new VbMirror(Corner(1, "You"));
                above = new VbPaint(Corner(2, "Above"), 1f, null, null);
            }
            else
                foreach (RectTransform corner in corners)
                    corner.SetParent(panel.root, false);
            aboveShown = 0;
            kind = BoxKind();
            bench = NearBench();
            benchAt = Time.time + 0.5f;
            Sort();
            Find();
            PlaceBag();
            bagDirty = true;
        }

        private static RectTransform Corner(int index, string name)
        {
            RectTransform corner = corners[index] = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            corner.SetParent(panel.root, false);
            corner.anchorMin = corner.anchorMax = new Vector2(0f, 1f);
            corner.sizeDelta = Vector2.zero;
            return corner;
        }

        public static void Close()
        {
            if (!IsOpen)
                return;
            IsOpen = false;
            Drop();
            VbBag.PutAway();
            LeaveShop();
        }

        private static void Drop()
        {
            hits.Clear();
            hover = null;
            // Making all the slots and texts again takes longer than a frame, so they wait for the next time
            if (corners[0] != null && spare != null)
                foreach (RectTransform corner in corners)
                    corner.SetParent(spare.transform, false);
            if (holder != null)
                Object.Destroy(holder);
            mirror?.Rest();
            holder = null;
            panel = null;
        }

        private static void OnBox(Vector3Int cell)
        {
            if (cell == box)
                toldAt = Time.time;
            bagDirty |= cell == box || cell == firstBox || cell == secondBox;
        }

        // A big chest is two boxes of 27 slots
        private static Vector3Int firstBox;
        private static Vector3Int? secondBox;
        private static int Lower => secondBox.HasValue ? 54 : 0;

        private static void FindBoxes()
        {
            secondBox = null;
            if (box.HasValue)
                firstBox = VbMusic.First(box.Value, out secondBox);
        }

        private static void PlaceBag()
        {
            Transform at = holder.transform;
            if (!VbPlayer.Vr && TPC != null)
            {
                // Close enough to be in front of everything, and always the same number of whole pixels
                float far = Mathf.Max(TPC.nearClipPlane * 1.5f, 0.3f);
                at.SetPositionAndRotation(TPC.transform.position + TPC.transform.forward * far, TPC.transform.rotation);
                float tall = TPC.orthographic ? TPC.orthographicSize * 2f : 2f * far * Mathf.Tan(TPC.fieldOfView * 0.5f * Mathf.Deg2Rad);
                at.localScale = Vector3.one * (tall * BagZoom / Screen.height);
                return;
            }
            Vector3 way = Vector3.ProjectOnPlane(ToyPlayer.Camera.forward, Vector3.up).normalized, eyes = ToyPlayer.Camera.position;
            Vector3 spot = eyes + (way * 0.58f + Vector3.down * 0.12f) * ToyPlayer.Scale;
            at.SetPositionAndRotation(spot, Quaternion.LookRotation(spot - eyes));
            at.localScale = Vector3.one * (Pixel * ToyPlayer.Scale);
        }

        private static int BagZoom => Mathf.Max(1, Mathf.Min(Zoom, Mathf.Min(Screen.width / Wide, Screen.height / tallness)));

        private static void UpdateBag(bool show)
        {
            if (!IsOpen)
                return;
            if (!VbPlayer.Alive || box.HasValue && ((VbVehicles.Spot(box.Value) - ToyPlayer.Head).sqrMagnitude > 16f * Mathf.Max(1f, ToyPlayer.Scale * ToyPlayer.Scale) || BoxKind() == 0) || ShopGone)
            {
                Close();
                return;
            }
            bool big = secondBox.HasValue;
            FindBoxes();
            if (holder == null || creative != Creative || big != secondBox.HasValue)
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
                Fingers();
                for (int hand = 0; hand < 2; hand++)
                    if (panel != null && panel.Touch(hand, out Vector2 spot, out bool began))
                    {
                        cursor = spot;
                        if (began)
                            Press(spot, hand == 0);
                        Slide(spot);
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
                if (near != bench)
                {
                    bench = near;
                    Sort();
                }
                bagDirty |= bag.missing;
            }
            string say = messageUntil > Time.time ? message : null;
            bagDirty |= !ReferenceEquals(say, note);
            note = say;
            if (kind == VbData.Kiln)
            {
                int warm = Heat(out int burn) * 32 + burn;
                bagDirty |= warm != heat;
                heat = warm;
            }
            bagDirty |= Boils() | EffectsMoved();
            Hit under = pointing ? hits.Find(hit => hit.area.Contains(cursor)) : null;
            bagDirty |= under != hover;
            if (bagDirty)
                DrawBag();
            bag.Shine();
            mirror.Draw();
            DrawAbove();
        }

        /// <summary>The finger that is closest to the window points.</summary>
        private static void Fingers()
        {
            pointing = false;
            float best = 0.12f;
            for (int hand = 0; hand < 2; hand++)
            {
                Vector3 local = panel.root.InverseTransformPoint(ToyPlayer.Finger(hand == 0));
                float away = Mathf.Abs(local.z) * Pixel;
                Vector2 spot = new Vector2(local.x + Wide * 0.5f, tallness * 0.5f - local.y);
                if (away >= best || !new Rect(0f, 0f, Wide + Small, tallness).Contains(spot))
                    continue;
                best = away;
                cursor = spot;
                pointing = true;
            }
        }

        private static void Mice()
        {
            Mouse mouse = Mouse.current;
            pointing = mouse != null && TPC != null;
            if (!pointing)
                return;
            if (Cursor.lockState == CursorLockMode.Locked)
                // Walking mods keep the cursor in the middle, so it moves by itself here
                cursor += new Vector2(mouse.delta.ReadValue().x, -mouse.delta.ReadValue().y) / BagZoom;
            else
            {
                Ray ray = VbPlayer.MouseRay();
                if (new Plane(holder.transform.forward, panel.root.position).Raycast(ray, out float far))
                {
                    Vector3 local = panel.root.InverseTransformPoint(ray.GetPoint(far));
                    cursor = new Vector2(local.x + Wide * 0.5f, tallness * 0.5f - local.y);
                }
            }
            cursor = new Vector2(Mathf.Clamp(cursor.x, -20f, Wide + Small + 4f), Mathf.Clamp(cursor.y, -20f, tallness + 20f));
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f)
                Scroll(row - (int)Mathf.Sign(wheel));
            if (mouse.leftButton.isPressed)
                Slide(cursor);
            bool right = mouse.rightButton.wasPressedThisFrame;
            if (right || mouse.leftButton.wasPressedThisFrame)
                Press(cursor, right);
        }

        private static void Press(Vector2 spot, bool one)
        {
            if (VbPlayer.Waiting || Time.unscaledTime < moveAt)
                return;
            Hit hit = hits.Find(there => there.area.Contains(spot));
            // A click next to the window drops what you carry
            if (hit == null && !VbPlayer.Vr && !VbBag.Carried.Empty && !plates.Exists(plate => plate.Contains(spot)))
                hit = new Hit { press = Throw };
            if (hit?.press == null)
                return;
            moveAt = Time.unscaledTime + 0.1f;
            if (VbPlayer.Vr)
                ToyPlayer.Vibrate(one, 0.6f, 0.04f);
            VbSounds.Play("pickup", holder.transform.position, 0.25f);
            hit.press(one);
        }

        private static void Throw(bool one)
        {
            if (!VbBag.Carried.Empty)
                VbPlayer.Throw(VbBag.TakeCarried(one ? 1 : 255));
        }

        private static byte BoxKind()
        {
            if (shop != null)
                return ShopWindow;
            byte block = !box.HasValue ? (byte)0 : VbVehicles.IsBox(box.Value) ? VbVehicles.Find(box.Value.x) != null ? VbData.Crate : (byte)0 : VbWorld.Block(VbWorld.Get(box.Value));
            return block == VbData.Barrel ? VbData.Crate : block == VbData.Crate || block == VbData.Kiln || block == VbData.EnderChest || Windows.ContainsKey(block) ? block : (byte)0;
        }

        /// <summary>The windows of other blocks: what stands at the top, and what draws it with the left edge. Files in Play put theirs in here, and open them with OpenBox.</summary>
        internal static readonly Dictionary<byte, (string title, Action<float> draw)> Windows = new Dictionary<byte, (string, Action<float>)>();

        private static void PressBox(int slot, bool one)
        {
            if (!box.HasValue)
                return;
            Vector3Int cell = slot < VbWorld.CrateSlots ? firstBox : secondBox ?? firstBox;
            VbAction action = new VbAction { cell = cell, id = slot % VbWorld.CrateSlots, point = VbWorld.Middle(cell) };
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

        private static int Pages => Mathf.Max(1, (VbData.Recipes.Count + InBook - 1) / InBook);

        private static void Turn(int way)
        {
            page = (page + way + Pages) % Pages;
            Sort();
        }

        /// <summary>What you can make right now comes first. The order stays while you make things, so nothing moves away under your finger.</summary>
        private static void Sort()
        {
            recipes.Clear();
            recipes.AddRange(VbData.Recipes.OrderBy(recipe => VbBag.CanMake(recipe, bench) ? 0 : VbBag.CanMake(recipe, true) ? 1 : 2));
            bagDirty = true;
        }

        private static void Choose(VbRecipe recipe)
        {
            if (recipe == chosen)
            {
                Make();
                return;
            }
            chosen = recipe;
            bagDirty = true;
        }

        private static void Make()
        {
            if (chosen == null)
                Say("Pick something in the book");
            else if (!VbBag.Make(chosen, bench))
                Say(chosen.bench && !bench ? "Stand near a crafting table" : VbBag.CanMake(chosen, bench) ? "Your inventory is full" : "You need more for that");
        }

        /// <summary>How far cooking is, 0 to 24, and the fuel, 0 to 14.</summary>
        private static int Heat(out int burn)
        {
            VbWorld.Boxes.TryGetValue(box.Value, out VbBox inside);
            burn = inside == null ? 0 : Mathf.CeilToInt(Mathf.Clamp01(inside.burn / 60f) * 14f);
            return inside == null ? 0 : (int)(Mathf.Clamp01(inside.cook / VbWorld.CookTime) * 24f);
        }

        private static bool Over(Rect area) => pointing && area.Contains(cursor);

        private static void Plate(RectInt part, float x, float y, float width, float height, int rim = 5)
        {
            plates.Add(new Rect(x, y, width, height));
            bag.Nine(part, x, y, width, height, rim);
        }

        private static void Slot(float x, float y, VbStack stack, Action<bool> press, VbRecipe recipe = null, RectInt? empty = null)
        {
            Rect area = new Rect(x, y, 18f, 18f);
            bag.Part(VbTiles.Slot, x, y);
            if (stack.Empty && empty.HasValue)
                bag.Part(empty.Value, x + 1f, y + 1f);
            Inside(area, stack, press, recipe);
        }

        private static void Inside(Rect area, VbStack stack, Action<bool> press, VbRecipe recipe)
        {
            float x = area.center.x - 8f, y = area.center.y - 8f;
            bag.Item(stack, x, y);
            if (Over(area))
                bag.Fill(x, y, 16f, 16f, new Color32(255, 255, 255, 110), true);
            hits.Add(new Hit { area = area, press = press, stack = stack, recipe = recipe });
        }

        private static void Button(float x, float y, string text, Action<bool> press, bool use = true, float width = 52f, float height = 20f)
        {
            Rect area = new Rect(x, y, width, height);
            plates.Add(area);
            bag.Nine(!use ? VbTiles.ButtonOff : Over(area) ? VbTiles.ButtonHover : VbTiles.Button, area.x, area.y, area.width, area.height, 3, true);
            bag.Text(text, area.center.x, area.y + height * 0.5f - 4f, use ? white : grey);
            hits.Add(new Hit { area = area, press = press });
        }

        private static void Leaf(float x, float y, int way)
        {
            Rect area = new Rect(x - 4f, y - 2f, 20f, 21f);
            plates.Add(area);
            bag.Part(Over(area) ? way < 0 ? VbTiles.PageBackHover : VbTiles.PageNextHover : way < 0 ? VbTiles.PageBack : VbTiles.PageNext, x, y);
            hits.Add(new Hit { area = area, press = _ => Turn(way) });
        }

        private static void DrawBag()
        {
            bagDirty = false;
            hits.Clear();
            plates.Clear();
            bag.Begin();
            kind = BoxKind();
            mirror.Hide();
            if (creative)
                DrawCreative();
            else
                DrawSurvival();
            DrawEffects();
            if (note != null)
                bag.Text(note, Wide * 0.5f, 0f, white);
            bag.End();
            hover = pointing ? hits.Find(hit => hit.area.Contains(cursor)) : null;
        }

        private static void DrawSurvival()
        {
            bool book = kind == 0, table = book && bench;
            float left = book || shop != null ? BookWide + 4f : (Wide - Window) * 0.5f;
            page = Mathf.Min(page, Pages - 1);
            Plate(VbTiles.Window, left, Top, Window, Tall + Lower);
            for (int i = 0; i < VbBag.Size; i++)
            {
                int slot = i, row = i / VbBag.Bar - 1;
                Slot(left + 7f + i % VbBag.Bar * 18f, Top + Lower + (i < VbBag.Bar ? 123f : 83f + row * 18f), VbBag.Slots[i], one => VbBag.Press(ref VbBag.Slots[slot], one));
            }
            float wornX = book ? left + 7f : left - 27f, wornY = Top + (table ? 16f : 7f);
            if (!book && shop == null)
                Plate(VbTiles.Window, left - 34f, Top, 32f, 68f);
            for (int i = 0; i < 3 && shop == null; i++)
            {
                int part = i;
                Slot(wornX, wornY + i * 18f, VbBag.Worn[i], _ => VbBag.PressWorn(part), null, i == 0 ? VbTiles.NoHood : i == 1 ? VbTiles.NoVest : VbTiles.NoBracers);
            }

            if (book)
            {
                Slot(left + 76f, Top + (table ? 70f : 61f), VbBag.Off[0], _ => VbBag.PressOff(), null, VbTiles.NoShield);
                DrawBook();
                DrawGrid(left, table ? 3 : 2);
            }
            else if (Windows.TryGetValue((byte)kind, out (string title, Action<float> draw) own))
                bag.Text(own.title, left + 8f, Top + 6f, ink, 0f, false);
            else
                bag.Text(kind != VbData.Kiln ? Lower > 0 ? "Large Chest" : VbWorld.BlockAt(box.Value)?.name ?? "Minecart with Chest" : "Furnace", kind == VbData.Kiln ? left + 88f : left + 8f, Top + 6f, ink, kind == VbData.Kiln ? 0.5f : 0f, false);
            if (!book || table)
                bag.Text("Inventory", left + 8f, Top + Lower + 73f, ink, 0f, false);
            if (kind != 0)
                DrawBox(left);

            Button(left, Top + Lower + Tall + 2f, "Drop", Throw, !VbBag.Carried.Empty);
            Button(left + 56f, Top + Lower + Tall + 2f, "Close", _ => Close());
        }

        #region The creative window
        private static bool Creative => VbPlayer.IsCreative && !box.HasValue && shop == null;
        private static int Hidden => shop != null ? Mathf.Max(0, shop.trades.Count - TradeRows) : Mathf.Max(0, (found.Count + VbBag.Bar - 1) / VbBag.Bar - Rows);

        /// <summary>The name of the one tab that has it, next to the search.</summary>
        internal static string TabOf(ushort id)
        {
            VbItem item = VbData.Item(id);
            if (item.tab != null)
                return item.tab;
            switch (id)
            {
                case VbData.Loam:
                case VbData.MossLoam:
                case VbData.Silt:
                case VbData.Fronds:
                case VbData.CopperVein:
                case VbData.IronVein:
                case VbData.EmberSeam:
                case VbData.SunstoneVein:
                case VbData.Water:
                case VbData.Magma:
                case VbData.Thatch:
                    return "Natural Blocks";
                case VbData.Workbench:
                case VbData.Kiln:
                case VbData.Crate:
                case VbData.Torch:
                case VbData.Ladder:
                case VbData.Glowcap:
                case VbData.Bedroll:
                    return "Functional Blocks";
                case VbData.Bucket:
                case VbData.WaterBucket:
                case VbData.MagmaBucket:
                    return "Tools & Utilities";
                case VbData.BlastKeg:
                case VbData.Slinger:
                case VbData.Thorn:
                    return "Combat";
            }
            return item.food > 0 ? "Food & Drinks" : item.wear != VbWear.None || item.tool == VbTool.Blade ? "Combat" : item.tool != VbTool.None ? "Tools & Utilities" : id < VbData.Stick ? "Building Blocks" : "Ingredients";
        }

        // In the creative window these numbers are an enchanted book for each enchantment, and every potion
        private const int Books = 61440, Brews = 57344;
        private static readonly VbStack[] brews = VbBrewing.All().ToArray();

        private static VbStack Stock(ushort id) => id >= Brews && id < Books ? brews[id - Brews] : id < Books ? new VbStack(id) : VbMagic.Book((VbSpell)(id - Books), VbMagic.All[id - Books].most);
        private static string NameOf(ushort id) => id < Books ? VbBrewing.NameOf(Stock(id)) : "Enchanted Book " + VbMagic.All[id - Books].name;

        private static void Find()
        {
            catalogue ??= VbData.Items.Keys.Where(id => id != VbData.EnchantedBook && !VbBrewing.IsPotion(id) && VbData.Item(id).tab != "").OrderBy(id => VbData.Blocks[VbData.Item(id).places]?.item != null ? VbData.Item(id).places : id).ThenBy(id => id).Concat(Enumerable.Range(Brews, brews.Length).Select(id => (ushort)id)).Concat(Enumerable.Range(Books, VbMagic.Spells).Select(id => (ushort)id)).ToArray();
            found.Clear();
            found.AddRange(catalogue.Where(id => tab == SearchTab ? NameOf(id).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 : TabOf(Stock(id).id) == tabs[tab].name));
            row = 0;
            bagDirty = true;
        }

        private static void Type(string text)
        {
            if (text.Length < 14)
                search = text;
            Find();
        }

        private static void Scroll(int to)
        {
            to = Mathf.Clamp(to, 0, Hidden);
            bagDirty |= to != row;
            row = to;
        }

        private static void Slide(Vector2 spot)
        {
            if (shop != null)
                SlideShop(spot);
            if (creative && tab != BagTab && new Rect(Side + 172f, Roof + 17f, 24f, 112f).Contains(spot))
                Scroll(Mathf.RoundToInt(Hidden * (spot.y - Roof - 25.5f) / 95f));
        }

        /// <summary>A full stack for free, or a single one. With something else in the hand it destroys that, like in Minecraft.</summary>
        private static void Pick(ushort id, bool one)
        {
            VbStack had = VbBag.Carried;
            if (id >= Brews)
                VbBag.Carried = had.Empty ? Stock(id) : default;
            else
                VbBag.Carried = id == 0 || !had.Empty && had.id != id ? default : new VbStack(id, one ? Mathf.Min(had.count + 1, VbData.Item(id).stack) : VbData.Item(id).stack);
            VbBag.Tell();
        }

        private static void DrawTab(int which)
        {
            (string name, ushort icon, bool up, int column) = tabs[which];
            bool last = column == LastColumn;
            Rect area = new Rect(Side + (last ? TabWindow - 26f : column * 27f), up ? Roof - 28f : Roof + TabTall - 4f, 26f, 32f);
            plates.Add(area);
            bag.Part(which != tab ? up ? VbTiles.TabTop : VbTiles.TabLow : up ? last ? VbTiles.TabTopRight : column == 0 ? VbTiles.TabTopLeft : VbTiles.TabTopOn : last ? VbTiles.TabLowRight : column == 0 ? VbTiles.TabLowLeft : VbTiles.TabLowOn, area.x, area.y);
            if (which == SearchTab)
                bag.Part(VbTiles.Search, area.x + 5f, area.y + 9f);
            else
                bag.Item(new VbStack(icon), area.x + 5f, area.y + (up ? 9f : 7f));
            hits.Add(new Hit { area = area, name = name, press = _ =>
            {
                tab = which;
                Find();
            } });
        }

        private static void DrawCreative()
        {
            for (int i = 0; i < tabs.Length; i++)
                if (i != tab)
                    DrawTab(i);
            Plate(VbTiles.Window, Side, Roof, TabWindow, TabTall);
            DrawTab(tab);
            for (int i = 0; i < (tab == BagTab ? VbBag.Size : VbBag.Bar); i++)
            {
                int slot = i;
                Slot(Side + 8f + i % VbBag.Bar * 18f, Roof + (i < VbBag.Bar ? 111f : 53f + i / VbBag.Bar * 18f), VbBag.Slots[i], one => VbBag.Press(ref VbBag.Slots[slot], one));
            }
            Button(Side + TabWindow + 1f, Roof, "Drop", Throw, !VbBag.Carried.Empty);
            Button(Side + TabWindow + 1f, Roof + 24f, "Close", _ => Close());

            if (tab == BagTab)
            {
                for (int i = 0; i < 3; i++)
                {
                    int part = i;
                    Slot(Side + 53f, Roof + 9f + i * 18f, VbBag.Worn[i], _ => VbBag.PressWorn(part), null, i == 0 ? VbTiles.NoHood : i == 1 ? VbTiles.NoVest : VbTiles.NoBracers);
                }
                Slot(Side + 34f, Roof + 19f, VbBag.Off[0], _ => VbBag.PressOff(), null, VbTiles.NoShield);
                bag.Nine(VbTiles.Portrait, Side + 75f, Roof + 5f, 44f, 62f, 1);
                mirror.Show(Side + 76f, Roof + 6f, 6f / 7f);
                Rect gone = new Rect(Side + 172f, Roof + 111f, 18f, 18f);
                bag.Part(VbTiles.Destroy, gone.x, gone.y);
                Inside(gone, default, one => VbBag.TakeCarried(one ? 1 : 255), null);
                hits[hits.Count - 1].name = "Destroy Item";
                return;
            }

            bag.Text(tabs[tab].name, Side + 8f, Roof + 6f, ink, 0f, false);
            for (int i = 0; i < Rows * VbBag.Bar; i++)
            {
                int index = row * VbBag.Bar + i;
                ushort id = index < found.Count ? found[index] : (ushort)0;
                Slot(Side + 8f + i % VbBag.Bar * 18f, Roof + 17f + i / VbBag.Bar * 18f, id == 0 ? default : Stock(id), one => Pick(id, one));
            }
            bag.Nine(VbTiles.Slot, Side + 174f, Roof + 17f, 14f, 112f, 1);
            bag.Part(Hidden > 0 ? VbTiles.Scroller : VbTiles.ScrollerOff, Side + 175f, Roof + 18f + (Hidden > 0 ? Mathf.Round(95f * row / Hidden) : 0f));
            if (tab != SearchTab)
                return;

            bag.Nine(VbTiles.Slot, Side + 80f, Roof + 4f, 90f, 12f, 1);
            bag.Text(search + "_", Side + 82f, Roof + 6f, white, 0f);
            // Letters to press, because a real keyboard would walk and close the window
            for (char letter = 'A'; letter <= 'Z'; letter++)
            {
                char added = letter;
                Button((letter - 'A') % 3 * 17f, 18f + (letter - 'A') / 3 * 18f, letter.ToString(), _ => Type(search + added), true, 17f, 18f);
            }
            Button(34f, 162f, "<", _ => Type(search.Length > 0 ? search.Substring(0, search.Length - 1) : ""), search.Length > 0, 17f, 18f);
            Button(0f, 180f, "Space", _ => Type(search + " "), search.Length > 0, 51f, 18f);
        }
        #endregion

        private static void DrawBox(float left)
        {
            if (Windows.TryGetValue((byte)kind, out (string title, Action<float> draw) own))
            {
                own.draw(left);
                return;
            }
            VbWorld.Boxes.TryGetValue(firstBox, out VbBox inside);
            VbStack In(int slot) => inside != null && slot < inside.slots.Length ? inside.slots[slot] : default;
            if (kind == VbData.Crate)
            {
                for (int i = 0; i < VbWorld.CrateSlots * (secondBox.HasValue ? 2 : 1); i++)
                {
                    int slot = i;
                    if (i == VbWorld.CrateSlots)
                        VbWorld.Boxes.TryGetValue(secondBox.Value, out inside);
                    Slot(left + 7f + i % 9 * 18f, Top + 17f + i / 9 * 18f, In(i % VbWorld.CrateSlots), one => PressBox(slot, one));
                }
                return;
            }
            if (kind == VbData.EnderChest)
            {
                for (int i = 0; i < VbBag.Ender.Length; i++)
                {
                    int slot = i;
                    Slot(left + 7f + i % 9 * 18f, Top + 17f + i / 9 * 18f, VbBag.Ender[i], one => VbBag.Press(ref VbBag.Ender[slot], one));
                }
                return;
            }
            Slot(left + 55f, Top + 16f, In(0), one => PressBox(0, one));
            Slot(left + 55f, Top + 52f, In(1), one => PressBox(1, one));
            Rect done = new Rect(left + 111f, Top + 30f, 26f, 26f);
            bag.Part(VbTiles.BigSlot, done.x, done.y);
            Inside(done, In(2), one => PressBox(2, one), null);
            int cook = Heat(out int burn);
            bag.Part(VbTiles.Flame, left + 57f, Top + 36f);
            if (burn > 0)
                bag.Part(Cut(VbTiles.FlameFull, 0, 14 - burn, 14, burn), left + 57f, Top + 50f - burn);
            bag.Part(VbTiles.Arrow, left + 79f, Top + 34f);
            if (cook > 0)
                bag.Part(Cut(VbTiles.ArrowFull, 0, 0, cook, 17), left + 79f, Top + 34f);
        }

        private static void DrawBook()
        {
            Plate(VbTiles.Book, 0f, Top, BookWide, Tall, 9);
            for (int i = 0; i < InBook && page * InBook + i < recipes.Count; i++)
            {
                VbRecipe recipe = recipes[page * InBook + i];
                Rect area = new Rect(8f + i % 4 * 25f, Top + 8f + i / 4 * 25f, 25f, 25f);
                bag.Part(VbBag.CanMake(recipe, bench) ? VbTiles.Recipe : VbTiles.RecipeMissing, area.x, area.y);
                if (recipe == chosen)
                    bag.Fill(area.x + 1f, area.y + 1f, 23f, 23f, new Color32(255, 255, 255, 90));
                Inside(area, new VbStack(recipe.makes.id), _ => Choose(recipe), recipe);
            }
            Leaf(26f, Top + 115f, -1);
            bag.Text($"{page + 1}/{Pages}", BookWide * 0.5f, Top + 120f, white);
            Leaf(78f, Top + 115f, 1);
        }

        private static void DrawGrid(float left, int wide)
        {
            bag.Text("Crafting", left + (wide == 3 ? 29f : 97f), Top + 6f, ink, 0f, false);
            if (wide == 2)
            {
                bag.Part(VbTiles.Portrait, left + 25f, Top + 7f);
                mirror.Show(left + 26f, Top + 8f);
            }
            VbStack[] cells = chosen == null ? new VbStack[wide * wide] : Lay(chosen, wide);
            for (int i = 0; i < cells.Length; i++)
            {
                float x = left + (wide == 3 ? 29f : 97f) + i % wide * 18f, y = Top + (wide == 3 ? 16f : 17f) + i / wide * 18f;
                VbStack need = cells[i];
                Slot(x, y, need, _ =>
                {
                    if (!VbBag.Carried.Empty)
                        Say("Pick it in the book instead");
                });
                if (!need.Empty && VbBag.Count(chosen, need.id) < chosen.needs.First(there => there.id == need.id).count)
                    bag.Fill(x + 1f, y + 1f, 16f, 16f, new Color32(255, 0, 0, 80), true);
            }
            VbStack makes = chosen?.makes ?? default;
            if (wide == 2)
            {
                bag.Part(VbTiles.ArrowSmall, left + 135f, Top + 28f);
                Slot(left + 153f, Top + 26f, makes, _ => Make(), chosen);
                return;
            }
            bag.Part(VbTiles.Arrow, left + 89f, Top + 34f);
            bag.Part(VbTiles.BigSlot, left + 119f, Top + 30f);
            Inside(new Rect(left + 119f, Top + 30f, 26f, 26f), makes, _ => Make(), chosen);
        }

        // Where the needs go in a 3x3 grid, a is the first one and b the second. Only for the eye, the counts decide
        private static readonly string[] toolShapes = { "aaa.b..b.", "aa.ab..b.", ".a..b..b.", ".a..a..b." }, wearShapes = { "aaaa.a...", "a.aaaaaaa", "a.aa.a..." };
        private static readonly Dictionary<ushort, string> shapes = new Dictionary<ushort, string>
        {
            [VbData.WoodStairs] = "a..aa.aaa", [VbData.StoneStairs] = "a..aa.aaa", [VbData.WoodSlab] = "aaa......", [VbData.StoneSlab] = "aaa......", [VbData.Fence] = "abaaba...", [VbData.Wall] = "aaaaaa...", [VbData.GlassPane] = "aaaaaa...", [VbData.IronBars] = "aaaaaa...", [VbData.Sign] = "aaaaaa.b.",
            [VbData.Cake] = "aaabcbddd", [VbData.EnderChest] = "aaaabaaaa",
            [VbData.Clay] = "aa.aa....", [VbData.Brick] = "aa.aa....",
            [VbData.Crate] = "aaaa.aaaa", [VbData.Jukebox] = "aaaabaaaa", [VbData.Campfire] = ".a.abaccc", [VbData.Lantern] = "aaaabaaaa", [VbData.ItemFrame] = "aaaabaaaa", [VbData.Bookshelf] = "aaabbbaaa", [VbData.Door] = "aa.aa.aa.", [VbData.Ladder] = "a.aaaaa.a", [VbData.Bucket] = "...a.a.a.", [VbData.Slinger] = ".aba.ba.a", [VbData.BlastKeg] = "abab.baba", [VbData.Bedroll] = "bbbaaa.b.", [VbData.Workbench] = "aaa.a..a.",
            [VbData.Snow] = "aa.aa....", [VbData.Shield] = "abaaaa.a.", [VbData.FishingRod] = "..a.aba.b", [VbData.Repeater] = "...abaccc", [VbData.Comparator] = ".a.abaccc", [VbData.TripwireHook] = "a..b..c..", [VbData.Target] = ".a.aba.a.", [VbData.RedstoneLamp] = ".a.aba.a.", [VbData.Observer] = "aaabbcaaa", [VbData.Piston] = "aaabcbbdb", [VbData.Dispenser] = "aaaabaaca", [VbData.Dropper] = "aaaa.aaba",
            [VbData.Hopper] = "a.aaba.a.", [VbData.IronDoor] = "aa.aa.aa.", [VbData.OakTrapdoor] = "aaaaaa...", [VbData.FenceGate] = "abaaba...", [VbData.NoteBlock] = "aaaabaaaa",
            [VbData.EnchantingTable] = ".a.bcbccc", [VbData.Anvil] = "aaa.b.bbb", [VbData.Grindstone] = "abac.c...", [VbData.BrewingStand] = ".a.bbb...", [VbData.Cauldron] = "a.aa.aaaa", [VbData.GlassBottle] = "a.a.a....", [VbData.GlisteringMelon] = "aaaabaaaa",
            [VbData.FirstHoe] = "aa..b..b.", [VbData.FirstHoe + 1] = "aa..b..b.", [VbData.FirstHoe + 2] = "aa..b..b.", [VbData.FirstHoe + 3] = "aa..b..b.", [VbData.FirstHoe + 4] = "aa..b..b.", [VbData.FirstHoe + 5] = "aa..b..b.",
            [VbData.Bread] = "aaa......", [VbData.Cookie] = "aba......", [VbData.Bowl] = "a.a.a....", [VbData.GoldenCarrot] = "aaaabaaaa", [VbData.GoldenApple] = "aaaabaaaa"
        };

        // A netherite pickaxe is made from a diamond one and not from bars, so it has no pickaxe shape
        private static bool Fits(string shape, VbRecipe recipe) =>
            shape.All(part => part == '.' || part - 'a' < recipe.needs.Length) && !recipe.needs.Where((need, i) => shape.Count(part => part == 'a' + i) != need.count).Any();

        private static VbStack[] Lay(VbRecipe recipe, int wide)
        {
            VbStack[] cells = new VbStack[wide * wide];
            VbItem item = recipe.makes.Item;
            string shape = item.tool != VbTool.None ? toolShapes[(int)item.tool] : item.wear != VbWear.None ? wearShapes[(int)item.wear] : item.id == VbData.Bedroll && recipe.needs[0].id == VbData.Planks ? "bbbaaa..." : shapes.TryGetValue(item.id, out string own) || item.places != 0 && shapes.TryGetValue(item.places, out own) ? own : recipe.needs.Length == 2 && recipe.needs[0].count == 8 ? "aaaabaaaa" : null;
            if (wide == 3 && shape != null && Fits(shape, recipe))
            {
                for (int i = 0; i < cells.Length; i++)
                    if (shape[i] != '.')
                        cells[i] = new VbStack(recipe.needs[shape[i] - 'a'].id);
                return cells;
            }
            int total = recipe.needs.Sum(need => need.count), at = 0;
            if (total == 2)
            {
                // One on top of the other, like a torch
                cells[wide] = new VbStack(recipe.needs[0].id);
                cells[0] = new VbStack(recipe.needs[recipe.needs.Length - 1].id);
                return cells;
            }
            for (int i = 0; i < recipe.needs.Length; i++)
            {
                (ushort id, int count) = recipe.needs[i];
                // What does not fit one by one is stacked
                int room = total <= cells.Length ? count : Mathf.Min(count, i == 0 ? cells.Length - recipe.needs.Length + 1 : 1);
                for (int part = 0; part < room; part++)
                    cells[at++] = new VbStack(id, count / room + (part < count % room ? 1 : 0));
            }
            return cells;
        }

        private static void DrawAbove()
        {
            VbStack carried = VbBag.Carried;
            bool carrying = !carried.Empty, tells = !carrying && hover != null && (hover.name != null || hover.lines != null || !hover.stack.Empty), cross = pointing && !VbPlayer.Vr && Cursor.lockState == CursorLockMode.Locked;
            int state = Mix(VbTiles.Hud != null ? 1 : 2, cross ? 1 : 0);
            if (carrying)
                state = Mix(Mix(Mix(state, carried.id << 8 | carried.count), carried.wear), carried.magic.GetHashCode());
            if (tells)
                state = Mix(state, hover.GetHashCode());
            if (carrying || tells || cross)
                state = Mix(state, cursor.GetHashCode());
            if (!Changed(ref aboveShown, state) && !above.missing)
            {
                above.Shine();
                return;
            }
            above.Begin();
            if (carrying)
                above.Item(carried, cursor.x - (VbPlayer.Vr ? -2f : 8f), cursor.y - (VbPlayer.Vr ? 18f : 8f));
            else if (tells)
                DrawTip(hover);
            if (cross)
            {
                Vector2 spot = new Vector2(Mathf.Round(cursor.x), Mathf.Round(cursor.y));
                above.Fill(spot.x - 2f, spot.y - 2f, 5f, 5f, black, true);
                above.Fill(spot.x - 1f, spot.y - 1f, 3f, 3f, white, true);
            }
            above.End();
        }

        private static void DrawTip(Hit hit)
        {
            tip.Clear();
            if (hit.lines != null)
                tip.AddRange(hit.lines);
            else if (hit.name != null)
                tip.Add((hit.name, white));
            else
                Describe(hit.stack.Item, hit.recipe, hit.stack.magic);
            float wide = 0f, tall = tip.Count == 1 ? 8f : tip.Count * 10f;
            foreach ((string text, Color32 _) in tip)
                wide = Mathf.Max(wide, Mathf.Ceil(above.Width(text)));
            // A hand hides more than a mouse, so it goes further up there
            float x = Mathf.Round(cursor.x) + 12f, y = Mathf.Clamp(Mathf.Round(cursor.y) - (VbPlayer.Vr ? 16f + tall : 12f), 4f, tallness - tall - 4f);
            if (x + wide + 4f > Wide)
                x = Mathf.Max(4f, Mathf.Round(cursor.x) - 16f - wide);
            above.Nine(VbTiles.Tooltip, x - 4f, y - 4f, wide + 8f, tall + 8f, 2);
            for (int i = 0; i < tip.Count; i++)
                above.Text(tip[i].text, x, y + (i == 0 ? 0f : 2f + i * 10f), tip[i].color, 0f);
        }

        private static void Describe(VbItem item, VbRecipe recipe, ulong magic)
        {
            VbStack what = new VbStack(item.id, 1, 0, magic);
            tip.Add((VbBrewing.NameOf(what) + (recipe != null && recipe.makes.count > 1 ? " x" + recipe.makes.count : ""), item.id == VbData.EnchantedBook ? yellow : VbMagic.Any(magic) ? aqua : white));
            if (VbBrewing.IsPotion(item.id))
                tip.Add((VbBrewing.Line(what), !VbBrewing.Does(what, out VbEffect effect, out _, out _) ? grey : VbBrewing.Bad(effect) ? red : blue));
            foreach ((VbSpell spell, int level) in VbMagic.On(magic))
                tip.Add((VbMagic.Name(spell, level), grey));
            if (recipe != null)
            {
                foreach ((ushort id, int count) in recipe.needs)
                    tip.Add((count + " " + VbData.Item(id).name, VbBag.Count(recipe, id) >= count ? grey : red));
                if (recipe.bench)
                    tip.Add(("Near a crafting table", bench ? grey : red));
            }
            if (item.tool != VbTool.None)
            {
                tip.Add(("When in Hand:", grey));
                tip.Add(($" {item.damage:0.#} Attack Damage", green));
            }
            else if (item.wear != VbWear.None)
            {
                tip.Add(("When on Body:", grey));
                if (item.armour > 0)
                    tip.Add(($" +{item.armour} Armor", blue));
            }
        }
        #endregion
    }

    /// <summary>You in the window of the bag, from the front. Only your own rig is drawn, without the map around it.</summary>
    internal sealed class VbMirror
    {
        private const int Wide = 49, High = 70, Sharp = 8;
        // How much of the world fits in the picture from top to bottom, and how far its middle is below the head
        private const float Tall = 1.4f, Below = 0.37f;
        private static readonly int eye = Shader.PropertyToID("_WorldSpaceCameraPos");
        private static readonly ShaderTagId lightMode = new ShaderTagId("LightMode");
        private static readonly Dictionary<Shader, int> passes = new Dictionary<Shader, int>();
        private readonly List<Renderer> body = new List<Renderer>();
        private readonly List<Material> materials = new List<Material>();
        private readonly CommandBuffer commands = new CommandBuffer { name = "iiMenu_VbMirror" };
        private readonly RawImage image;
        private RenderTexture picture;
        private float readAt;

        public VbMirror(RectTransform parent)
        {
            image = new GameObject("Picture", typeof(RectTransform)).AddComponent<RawImage>();
            image.raycastTarget = false;
            image.enabled = false;
            RectTransform rect = image.rectTransform;
            rect.SetParent(parent, false);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(Wide, High);
        }

        public void Show(float x, float y, float size = 1f)
        {
            image.rectTransform.localScale = Vector3.one * size;
            image.rectTransform.anchoredPosition = new Vector2(x, -y);
            image.enabled = true;
        }

        public void Hide() => image.enabled = false;

        public void Draw()
        {
            VRRig rig = References.LocalRig;
            if (!image.enabled || rig == null || rig.headMesh == null)
                return;
            if (picture == null)
                // No alpha, some of the game's shaders write odd values there
                image.texture = picture = new RenderTexture(Wide * Sharp, High * Sharp, 24, RenderTextureFormat.RGB111110Float) { name = "iiMenu_VbMirror", antiAliasing = 4 };
            if (Time.unscaledTime >= readAt)
            {
                readAt = Time.unscaledTime + 1f;
                rig.GetComponentsInChildren(true, body);
            }

            float half = Tall * 0.5f * rig.scaleFactor;
            Vector3 front = Vector3.ProjectOnPlane(rig.transform.forward, Vector3.up).normalized;
            if (front == Vector3.zero)
                front = Vector3.forward;
            Vector3 head = rig.headMesh.transform.position, from = new Vector3(rig.transform.position.x, head.y - Below * rig.scaleFactor, rig.transform.position.z) + front * (half * 4f);
            commands.Clear();
            commands.SetRenderTarget(picture);
            commands.ClearRenderTarget(true, true, Color.black);
            commands.SetGlobalVector(eye, from);
            commands.SetViewProjectionMatrices(Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(from, Quaternion.LookRotation(-front), Vector3.one).inverse, Matrix4x4.Ortho(-half * Wide / High, half * Wide / High, -half, half, 0.01f, half * 8f));
            Parts(false);
            Parts(true);
            Graphics.ExecuteCommandBuffer(commands);
        }

        private void Parts(bool clear)
        {
            int layers = References.Tagger.MirrorCameraCullingMask.value;
            foreach (Renderer part in body)
            {
                if (part == null || !part.enabled || !part.gameObject.activeInHierarchy || (layers & 1 << part.gameObject.layer) == 0 || !(part is MeshRenderer || part is SkinnedMeshRenderer))
                    continue;
                part.GetSharedMaterials(materials);
                for (int i = 0; i < materials.Count; i++)
                    if (materials[i] != null && materials[i].renderQueue > (int)RenderQueue.GeometryLast == clear)
                        commands.DrawRenderer(part, materials[i], i, Lit(materials[i].shader));
            }
        }

        private static int Lit(Shader shader)
        {
            if (passes.TryGetValue(shader, out int found))
                return found;
            for (int i = 0; i < shader.passCount; i++)
            {
                string mode = shader.FindPassTagValue(i, lightMode).name;
                if (mode == "UniversalForward" || mode == "UniversalForwardOnly" || mode == "SRPDefaultUnlit")
                    return passes[shader] = i;
            }
            return passes[shader] = 0;
        }

        public void Free()
        {
            commands.Dispose();
            Rest();
        }

        /// <summary>Lets go of the picture until it is drawn again.</summary>
        public void Rest()
        {
            if (picture == null)
                return;
            picture.Release();
            Object.Destroy(picture);
            picture = null;
        }
    }

    /// <summary>Draws parts of hud.png, items and text where Minecraft would: in its pixels, with y going down. Draws everything again each time, with the same objects.</summary>
    internal sealed class VbPaint
    {
        private readonly RectTransform icons, texts;
        private readonly VbSheet under, over;
        private readonly List<Image> pictures = new List<Image>();
        private readonly List<TextMeshProUGUI> labels = new List<TextMeshProUGUI>();
        private readonly List<(Image image, ushort id)> shiny = new List<(Image, ushort)>();
        private readonly Material material, textMaterial;
        private readonly float unit;
        private int picture, label;

        /// <summary>An item had no picture yet.</summary>
        public bool missing;

        public static TMP_FontAsset Font => Frontend.Resources.Fonts.Minecraft != null ? Frontend.Resources.Fonts.Minecraft : activeFont;

        public VbPaint(Transform parent, float unit, Material material, Material textMaterial)
        {
            this.unit = unit;
            this.material = material;
            this.textMaterial = textMaterial;
            under = Sheet(parent);
            icons = Layer("Items", parent);
            over = Sheet(parent);
            texts = Layer("Texts", parent);
        }

        private static RectTransform Layer(string name, Transform parent)
        {
            RectTransform layer = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            layer.SetParent(parent, false);
            layer.sizeDelta = Vector2.zero;
            return layer;
        }

        private VbSheet Sheet(Transform parent)
        {
            VbSheet sheet = Layer("Sheet", parent).gameObject.AddComponent<VbSheet>();
            sheet.raycastTarget = false;
            if (material != null)
                sheet.material = material;
            sheet.unit = unit;
            return sheet;
        }

        private void Put(RectTransform rect, float x, float y) => rect.anchoredPosition = new Vector2(x, -y) * unit;

        public void Begin()
        {
            under.Clear();
            over.Clear();
            picture = label = 0;
            missing = false;
            shiny.Clear();
        }

        public void End()
        {
            for (int i = picture; i < pictures.Count; i++)
                pictures[i].enabled = false;
            for (int i = label; i < labels.Count; i++)
                labels[i].enabled = false;
            under.Show();
            over.Show();
        }

        public void Part(RectInt part, float x, float y) => Part(part, x, y, new Color32(255, 255, 255, 255));
        public void Part(RectInt part, float x, float y, Color32 color) => under.Add(part, new Rect(x, y, part.width, part.height), color);

        /// <summary>One color. On top goes over the items too.</summary>
        public void Fill(float x, float y, float width, float height, Color32 color, bool top = false) => (top ? over : under).Add(VbTiles.White, new Rect(x, y, width, height), color);

        /// <summary>A frame of any size: the corners stay as they are, and what is between them gets longer or repeats.</summary>
        public void Nine(RectInt part, float x, float y, float width, float height, int rim, bool repeat = false)
        {
            foreach ((int toY, int tall, int fromY, int high) in Runs((int)height, part.height, rim, repeat))
                foreach ((int toX, int wide, int fromX, int across) in Runs((int)width, part.width, rim, repeat))
                    under.Add(new RectInt(part.x + fromX, part.y + fromY, across, high), new Rect(x + toX, y + toY, wide, tall), new Color32(255, 255, 255, 255));
        }

        private static IEnumerable<(int to, int size, int from, int have)> Runs(int size, int have, int rim, bool repeat)
        {
            yield return (0, rim, 0, rim);
            int middle = have - rim * 2;
            if (!repeat)
                yield return (rim, size - rim * 2, rim, middle);
            else
                for (int at = rim; at < size - rim; at += middle)
                {
                    int part = Mathf.Min(middle, size - rim - at);
                    yield return (at, part, rim, part);
                }
            yield return (size - rim, rim, have - rim, rim);
        }

        /// <summary>The 16x16 picture with the count and how worn it is.</summary>
        public void Item(VbStack stack, float x, float y)
        {
            if (stack.Empty)
                return;
            bool shines = VbMagic.Any(stack.magic);
            Sprite icon = shines ? VbTiles.Shiny(stack.id) : VbTiles.Icon(VbBrewing.Look(stack));
            missing |= icon == null;
            if (icon != null)
            {
                if (picture == pictures.Count)
                {
                    Image made = Layer("Item", icons).gameObject.AddComponent<Image>();
                    made.raycastTarget = false;
                    if (material != null)
                        made.material = material;
                    made.rectTransform.sizeDelta = Vector2.one * (16f * unit);
                    pictures.Add(made);
                }
                Image image = pictures[picture++];
                image.enabled = true;
                image.sprite = icon;
                if (shines)
                    shiny.Add((image, stack.id));
                Put(image.rectTransform, x + 8f, y + 8f);
            }
            if (stack.count > 1)
                Text(stack.count.ToString(), x + 17f, y + 9f, new Color32(255, 255, 255, 255), 1f);
            if (stack.wear == 0 || stack.Item.durability == 0)
                return;
            float left = 1f - stack.wear / (float)stack.Item.durability;
            Fill(x + 2f, y + 13f, 13f, 2f, new Color32(0, 0, 0, 255), true);
            Fill(x + 2f, y + 13f, Mathf.Round(13f * left), 1f, Color.HSVToRGB(Mathf.Max(0f, left) / 3f, 1f, 1f), true);
        }

        /// <summary>For every frame: enchanted things shimmer.</summary>
        public void Shine()
        {
            foreach ((Image image, ushort id) in shiny)
                image.sprite = VbTiles.Shiny(id);
        }

        /// <summary>Y is the top of the letters. Align is 0 for left, 0.5 for the middle and 1 for right.</summary>
        public void Text(string text, float x, float y, Color32 color, float align = 0.5f, bool shadow = true, float size = 1f)
        {
            if (string.IsNullOrEmpty(text))
                return;
            text = Strings.FollowMenuSettings(text, !char.IsDigit(text[text.Length - 1]));
            if (shadow)
                Write(text, x + size, y + size, new Color32((byte)(color.r / 4), (byte)(color.g / 4), (byte)(color.b / 4), color.a), align, size);
            Write(text, x, y, color, align, size);
        }

        private void Write(string text, float x, float y, Color32 color, float align, float size)
        {
            if (label == labels.Count)
                labels.Add(Label());
            TextMeshProUGUI words = labels[label++];
            words.enabled = true;
            words.rectTransform.pivot = new Vector2(align, 0.5f);
            words.alignment = align == 0f ? TextAlignmentOptions.BaselineLeft : align == 1f ? TextAlignmentOptions.BaselineRight : TextAlignmentOptions.Baseline;
            words.fontSize = 8f * size * unit;
            words.color = color;
            words.SafeSetText(text);
            Put(words.rectTransform, x, y + 7f * size);
        }

        private TextMeshProUGUI Label()
        {
            TextMeshProUGUI words = Layer("Text", texts).gameObject.AddComponent<TextMeshProUGUI>();
            words.rectTransform.sizeDelta = new Vector2(200f, 10f) * unit;
            words.font = Font;
            words.fontSharedMaterial = textMaterial != null ? textMaterial : Font.material;
            words.fontStyle = FontStyles.Normal;
            words.textWrappingMode = TextWrappingModes.NoWrap;
            words.overflowMode = TextOverflowModes.Overflow;
            words.richText = words.raycastTarget = false;
            return words;
        }

        /// <summary>How wide it will be.</summary>
        public float Width(string text)
        {
            if (labels.Count == 0)
                labels.Add(Label());
            labels[0].fontSize = 8f * unit;
            return labels[0].GetPreferredValues(Strings.FollowMenuSettings(text)).x / unit;
        }
    }

    /// <summary>Many parts of hud.png in one mesh.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class VbSheet : MaskableGraphic
    {
        private readonly List<(RectInt part, Rect at, Color32 color)> quads = new List<(RectInt, Rect, Color32)>();
        internal float unit = 1f;

        public override Texture mainTexture => VbTiles.Hud != null ? VbTiles.Hud : base.mainTexture;

        internal void Clear() => quads.Clear();
        internal void Add(RectInt part, Rect at, Color32 color) => quads.Add((part, at, color));

        internal void Show()
        {
            if (VbTiles.Hud == null)
                quads.Clear();
            SetAllDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            // A hair inside, so the neighbor in the picture never shows
            const float size = VbTiles.HudSize, hair = 0.02f;
            foreach ((RectInt part, Rect at, Color32 color) in quads)
            {
                int first = mesh.currentVertCount;
                for (int i = 0; i < 2; i++)
                {
                    float x = (i == 0 ? at.x : at.xMax) * unit, u = (i == 0 ? part.x + hair : part.xMax - hair) / size;
                    mesh.AddVert(new Vector2(x, -at.y * unit), color, new Vector2(u, 1f - (part.y + hair) / size));
                    mesh.AddVert(new Vector2(x, -at.yMax * unit), color, new Vector2(u, 1f - (part.yMax - hair) / size));
                }
                mesh.AddTriangle(first, first + 2, first + 3);
                mesh.AddTriangle(first + 3, first + 1, first);
            }
        }
    }
}
