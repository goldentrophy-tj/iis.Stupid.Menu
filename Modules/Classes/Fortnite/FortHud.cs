/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortHud.cs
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
using iiMenu.Modules.Classes.Making;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Extensions;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Modules.Classes.Fortnite
{
    /// <summary>The Fortnite battle royale HUD. It only shows the parts whose mod is on, and rebuilds only what changed.</summary>
    public static class FortHud
    {
        public static float Distance = 1.2f, Size = 1f;
        /// <summary>0 follows the head lazily, 1 is locked to it, 2 is above the left wrist.</summary>
        public static int Follow;

        // Where each icon is in HUD/icons.png
        private static readonly Dictionary<string, Rect> atlas = new Dictionary<string, Rect>
        {
            ["wall"] = new Rect(4, 380, 128, 128),
            ["floor"] = new Rect(138, 380, 128, 128),
            ["stair"] = new Rect(272, 380, 128, 128),
            ["roof"] = new Rect(406, 380, 128, 128),
            ["direction"] = new Rect(540, 380, 256, 128),
            ["ring"] = new Rect(802, 380, 128, 128),
            ["pickaxe"] = new Rect(4, 278, 96, 96),
            ["wood"] = new Rect(106, 298, 76, 76),
            ["stone"] = new Rect(188, 298, 76, 76),
            ["metal"] = new Rect(270, 298, 76, 76),
            ["edit"] = new Rect(352, 298, 84, 76),
            ["elims"] = new Rect(442, 310, 64, 64),
            ["build"] = new Rect(512, 310, 64, 64),
            ["spread"] = new Rect(582, 310, 64, 64),
            ["circle"] = new Rect(652, 310, 64, 64),
            ["card0"] = new Rect(722, 310, 64, 64),
            ["card1"] = new Rect(792, 310, 64, 64),
            ["card2"] = new Rect(862, 310, 64, 64),
            ["card3"] = new Rect(932, 310, 64, 64),
            ["card4"] = new Rect(4, 208, 64, 64),
            ["medium"] = new Rect(74, 224, 31, 48),
            ["heavy"] = new Rect(111, 224, 48, 48),
            ["shells"] = new Rect(165, 224, 44, 48),
            ["rockets"] = new Rect(215, 224, 48, 48),
            ["alive"] = new Rect(269, 224, 48, 48),
            ["shield"] = new Rect(323, 240, 32, 32),
            ["health"] = new Rect(361, 240, 28, 32),
            ["light"] = new Rect(395, 241, 32, 31),
            ["mark"] = new Rect(433, 249, 24, 23),
            ["blue"] = new Rect(463, 256, 64, 16),
            ["green"] = new Rect(533, 256, 64, 16),
            ["white"] = new Rect(603, 264, 8, 8)
        };
        private static readonly string[] matIcons = { "wood", "stone", "metal" }, ammoIcons = { "light", "medium", "heavy", "shells", "rockets" }, pieceIcons = { "wall", "floor", "stair", "roof" };
        private static readonly string[] ammoNames = { "Light Ammo", "Medium Ammo", "Heavy Ammo", "Shells", "Rockets" };
        public static readonly Color32[] Rarity = { new Color32(183, 191, 197, 255), new Color32(97, 191, 0, 255), new Color32(0, 175, 255, 255), new Color32(206, 89, 255, 255), new Color32(255, 139, 25, 255) };
        private static readonly Color32 dark = new Color32(12, 16, 22, 150), empty = new Color32(12, 16, 22, 80), chosen = new Color32(120, 135, 170, 170), red = new Color32(255, 70, 60, 255), yellow = new Color32(255, 240, 60, 255);

        private sealed class Slot
        {
            public GameObject border;
            public Image card, ammo;
            public RawImage icon;
            public TextMeshProUGUI count, name;
        }

        private sealed class Row
        {
            public GameObject holder;
            public Image back, icon;
            public TextMeshProUGUI text;
            public CanvasGroup group;
            public float until;
            public int amount, kind;
        }

        private sealed class Arrow
        {
            public RectTransform turn;
            public Image image;
            public Vector3 from;
            public float until;
        }

        private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        private static readonly Slot[] slots = new Slot[6];
        private static readonly Image[] matBacks = new Image[3], pieces = new Image[4], ticks = new Image[8];
        private static readonly TextMeshProUGUI[] matCounts = new TextMeshProUGUI[3];
        private static readonly GameObject[] pieceBorders = new GameObject[4];
        private static readonly Row[] feed = new Row[5], pickups = new Row[4];
        private static readonly Arrow[] arrows = new Arrow[4];
        private static readonly int[] hadMats = new int[3], hadAmmo = new int[5];
        private static readonly FortItemDef[] hadItems = new FortItemDef[5];
        private static readonly string[] degrees = new string[360];

        private static GameObject root, reticle, vitals, bag, matBox, build, ammoBox, status, ring, hint, shape, hit;
        private static Transform canvasRoot;
        private static Canvas canvas;
        private static Material uiMaterial, textMaterial;
        private static Image healthFill, healthTrail, shieldFill, shieldTrail, ammoIcon, ringFill;
        private static Image shapeIcon;
        private static TextMeshProUGUI healthText, shieldText, loadedText, reserveText, aliveText, killText, ringText, hintText, message, heading;
        private static Image ammoLine;
        private static FortCompass compass;
        private static CanvasGroup messageGroup;
        private static Image[] hitLines;

        private static int seen, look, kills, lastLoaded, lastHeading;
        private static FortItem lastItem;
        private static string useText;
        private static float health, shield, messageUntil, hitUntil, bloom, checkIcons;
        private static bool enabled, moving;
        private static Quaternion facing;

        public static void Enable()
        {
            Fort.Set("HUD", true);
            enabled = true;
            kills = 0;
            Remember();
            Fort.Fed += OnFeed;
            Fort.Died += OnDied;
            Fort.Eliminated += OnEliminated;
            Fort.Hurt += OnHurt;
            Fort.PlayerHit += OnPlayerHit;
        }

        public static void Disable()
        {
            if (!enabled)
                return;
            enabled = false;
            Fort.Fed -= OnFeed;
            Fort.Died -= OnDied;
            Fort.Eliminated -= OnEliminated;
            Fort.Hurt -= OnHurt;
            Fort.PlayerHit -= OnPlayerHit;
            Clear();
            Fort.Set("HUD", false);
        }

        public static void Update()
        {
            Fort.Tick();
            Texture2D icons = FortAssets.Picture("HUD/icons.png"), strip = FortAssets.Picture("HUD/compass.png");
            if (!ToyPlayer.Ready || icons.width < 64 || strip.width < 64)
                return;

            int style = Look();
            if (root == null || reticle == null || style != look)
            {
                Clear();
                look = style;
                Build(icons, strip);
            }

            bool show = menu == null;
            if (root.activeSelf != show)
                root.SetActive(show);
            NoticePickups();
            if (!show)
            {
                reticle.SetActive(false);
                return;
            }

            Place();
            int state = State();
            if (state != seen || Time.time > checkIcons)
            {
                seen = state;
                Refresh();
            }
            Animate();
            Aim();
        }

        private static void Clear()
        {
            if (root != null)
                Object.Destroy(root);
            if (reticle != null)
                Object.Destroy(reticle);
            foreach (Sprite sprite in sprites.Values)
                Object.Destroy(sprite);
            sprites.Clear();
            if (uiMaterial != null)
                Object.Destroy(uiMaterial);
            if (textMaterial != null)
                Object.Destroy(textMaterial);
            root = reticle = null;
            uiMaterial = textMaterial = null;
        }

        /// <summary>Every menu setting that changes how the text looks.</summary>
        private static int Look()
        {
            int sum = activeFont != null ? activeFont.GetInstanceID() : 0;
            sum = sum * 31 + (int)activeFontStyle;
            sum = sum * 31 + characterDistance;
            return sum * 256 + (outlineText ? 1 : 0) + (lowercaseMode ? 2 : 0) + (uppercaseMode ? 4 : 0) + (redactText ? 8 : 0) + (translate ? 16 : 0) + (XRSettings.isDeviceActive ? 32 : 0);
        }

        /// <summary>Changes whenever something in the refreshed parts does. Not everything raises Fort.Changed.</summary>
        private static int State()
        {
            int sum = (int)Fort.Mode;
            void Add(int value) => sum = unchecked(sum * 31 + value);
            Add((Fort.Building ? 1 : 0) + (Fort.Guns ? 2 : 0) + (Fort.Health ? 4 : 0) + (Fort.Mining ? 8 : 0) + (Fort.Chests ? 16 : 0) + (Fort.Networked ? 32 : 0));
            Add(Mathf.CeilToInt(Fort.MyHealth));
            Add(Mathf.CeilToInt(Fort.MyShield));
            Add(Fort.Alive ? 1 : 0);
            Add(Fort.Selected);
            Add(Fort.BuildPiece);
            Add((int)Fort.BuildMat);
            foreach (int count in Fort.Mats)
                Add(count);
            foreach (int count in Fort.Ammo)
                Add(count);
            foreach (FortItem item in Fort.Slots)
            {
                Add(item == null ? 0 : item.def.GetHashCode());
                Add(item == null ? 0 : item.count);
                Add(item == null ? 0 : item.loaded);
            }
            Add(kills);
            Add(PlayersAlive());
            return sum;
        }

        private static int PlayersAlive()
        {
            int alive = Fort.Alive ? 1 : 0;
            foreach (KeyValuePair<int, FortPlayer> other in Fort.Players)
                if (other.Value.alive)
                    alive++;
            return alive;
        }

        #region Making it
        private static void Build(Texture2D icons, Texture2D strip)
        {
            bool vr = XRSettings.isDeviceActive;
            strip.wrapMode = TextureWrapMode.Repeat;
            uiMaterial = new Material(GameObj.FindShader("UI/Default"));
            uiMaterial.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            foreach (KeyValuePair<string, Rect> part in atlas)
                sprites[part.Key] = Sprite.Create(icons, part.Value, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);

            root = new GameObject("iiMenu_FortHud");
            canvas = NewCanvas(root, vr, 5);
            canvasRoot = root.transform;
            LightingOverlay.Track(root);
            facing = ToyPlayer.Camera.rotation;

            MakeVitals();
            MakeBag();
            MakeBuild();
            MakeLists();
            MakeCenter();
            MakeCompass(strip);
            MakeReticle();
            health = Fort.MyHealth;
            shield = Fort.MyShield;
            useText = null;
            seen = 0;
            checkIcons = 0f;
            lastHeading = -1;
        }

        private static Canvas NewCanvas(GameObject holder, bool world, int order)
        {
            Canvas made = holder.AddComponent<Canvas>();
            made.renderMode = world ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay;
            made.sortingOrder = order;
            if (world)
                holder.GetComponent<RectTransform>().sizeDelta = new Vector2(1120f, 720f);
            return made;
        }

        private static void MakeVitals()
        {
            vitals = Group("Vitals", canvasRoot, 0f, 0f);
            Bar("green", "health", -295f, out healthTrail, out healthFill, out healthText);
            Bar("blue", "shield", -267f, out shieldTrail, out shieldFill, out shieldText);

            ammoBox = Group("Ammo", canvasRoot, -340f, 0f);
            loadedText = Label(ammoBox.transform, -52f, 0f, 120f, 42f, TextAlignmentOptions.MidlineRight);
            ammoLine = Picture(ammoBox.transform, "white", 26f, 0f, 2f, 32f, new Color32(255, 255, 255, 110));
            reserveText = Label(ammoBox.transform, 102f, 0f, 120f, 42f, TextAlignmentOptions.MidlineLeft);
            ammoIcon = Picture(ammoBox.transform, "medium", 60f, 0f, 36f, 36f, Color.white);
        }

        private static void Bar(string color, string icon, float y, out Image trail, out Image fill, out TextMeshProUGUI text)
        {
            Picture(vitals.transform, icon, -540f, y, 18f, 18f, Color.white);
            Picture(vitals.transform, "white", -310f, y, 432f, 24f, dark);
            trail = Fill(vitals.transform, "white", -310f, y, 432f, 24f, new Color32(255, 255, 255, 190));
            fill = Fill(vitals.transform, color, -310f, y, 432f, 24f, Color.white);
            text = Label(vitals.transform, -430f, y, 160f, 21f, TextAlignmentOptions.MidlineLeft);
        }

        private static Image Fill(Transform parent, string icon, float x, float y, float width, float height, Color32 color)
        {
            Image image = Picture(parent, icon, x, y, width, height, color);
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            return image;
        }

        private static void MakeBag()
        {
            bag = Group("Bag", canvasRoot, 550f, -340f);
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i] = new Slot();
                float x = -44f - (slots.Length - 1 - i) * 93f;
                slot.border = Picture(bag.transform, "white", x, 46f, 96f, 96f, Color.white).gameObject;
                slot.card = Picture(bag.transform, "card0", x, 46f, 88f, 88f, Color.white);
                if (i == 0)
                    Picture(slot.card.transform, "pickaxe", 0f, 0f, 78f, 78f, Color.white);
                else
                {
                    slot.icon = Box("Icon", slot.card.transform, 0f, 0f, 84f, 84f).gameObject.AddComponent<RawImage>();
                    slot.icon.material = uiMaterial;
                    slot.icon.raycastTarget = false;
                }
                slot.name = Label(slot.card.transform, 0f, 8f, 84f, 15f, TextAlignmentOptions.Center);
                slot.name.textWrappingMode = TextWrappingModes.Normal;
                slot.count = Label(slot.card.transform, -6f, -31f, 68f, 24f, TextAlignmentOptions.MidlineRight);
                slot.ammo = Picture(slot.card.transform, "medium", 34f, -31f, 16f, 18f, Color.white);
            }

            matBox = Group("Materials", canvasRoot, 0f, 0f);
            for (int i = 0; i < 3; i++)
            {
                float x = 407f + i * 58f;
                matBacks[i] = Picture(matBox.transform, "white", x, 11f, 56f, 84f, dark);
                Picture(matBox.transform, matIcons[i], x, 23f, 48f, 48f, Color.white);
                matCounts[i] = Label(matBox.transform, x, -17f, 56f, 23f, TextAlignmentOptions.Center);
            }
        }

        private static void MakeBuild()
        {
            build = Group("Pieces", canvasRoot, 550f, -175f);
            for (int i = 0; i < 4; i++)
            {
                float x = -44f - (3 - i) * 92f;
                pieceBorders[i] = Picture(build.transform, "white", x, 0f, 92f, 92f, Color.white).gameObject;
                Picture(pieceBorders[i].transform, "white", 0f, 0f, 88f, 88f, new Color32(40, 90, 150, 255));
                pieces[i] = Picture(build.transform, pieceIcons[i], x, 0f, 124f, 124f, Color.white);
            }

            hint = Group("Hint", canvasRoot, 0f, -92f);
            Picture(hint.transform, "white", 390f, 0f, 320f, 32f, dark);
            Picture(hint.transform, "edit", 250f, 0f, 27f, 25f, Color.white);
            hintText = Label(hint.transform, 408f, 0f, 276f, 19f, TextAlignmentOptions.MidlineLeft);
        }

        private static void MakeLists()
        {
            for (int i = 0; i < feed.Length; i++)
            {
                feed[i] = MakeRow("Feed", -550f, -145f + i * 29f, 18f);
                feed[i].icon.gameObject.SetActive(false);
                feed[i].back.rectTransform.pivot = new Vector2(0f, 0.5f);
                feed[i].back.rectTransform.anchoredPosition = Vector2.zero;
                feed[i].text.rectTransform.anchoredPosition = new Vector2(208f, 0f);
            }
            for (int i = 0; i < pickups.Length; i++)
            {
                pickups[i] = MakeRow("Pickup", 180f, -20f + i * 36f, 25f);
                pickups[i].back.gameObject.SetActive(false);
            }
        }

        private static Row MakeRow(string name, float x, float y, float size)
        {
            Row row = new Row { holder = Group(name, canvasRoot, x, y) };
            row.group = row.holder.AddComponent<CanvasGroup>();
            row.back = Picture(row.holder.transform, "white", 0f, 0f, 100f, 27f, dark);
            row.icon = Picture(row.holder.transform, "wood", 0f, 0f, 34f, 34f, Color.white);
            row.text = Label(row.holder.transform, 225f, 0f, 400f, size, TextAlignmentOptions.MidlineLeft);
            row.holder.SetActive(false);
            return row;
        }

        private static void MakeCenter()
        {
            for (int i = 0; i < arrows.Length; i++)
            {
                RectTransform turn = Box("Hurt", canvasRoot, 0f, 0f, 0f, 0f);
                arrows[i] = new Arrow { turn = turn, image = Picture(turn, "direction", 0f, 150f, 300f, 150f, red) };
                turn.gameObject.SetActive(false);
            }

            ring = Group("Use", canvasRoot, 0f, 0f);
            Picture(ring.transform, "ring", 0f, 0f, 96f, 96f, new Color32(12, 16, 22, 170));
            ringFill = Picture(ring.transform, "ring", 0f, 0f, 96f, 96f, Color.white);
            ringFill.type = Image.Type.Filled;
            ringFill.fillMethod = Image.FillMethod.Radial360;
            ringFill.fillOrigin = 2;
            ringText = Label(ring.transform, 0f, -64f, 500f, 22f, TextAlignmentOptions.Center);

            GameObject words = Group("Message", canvasRoot, 0f, 190f);
            messageGroup = words.AddComponent<CanvasGroup>();
            messageGroup.alpha = 0f;
            message = Label(words.transform, 0f, 0f, 1000f, 40f, TextAlignmentOptions.Center);

            status = Group("Status", canvasRoot, 0f, 330f);
            Picture(status.transform, "alive", 410f, 0f, 30f, 30f, Color.white);
            aliveText = Label(status.transform, 456f, 0f, 50f, 24f, TextAlignmentOptions.MidlineLeft);
            Picture(status.transform, "elims", 496f, 0f, 30f, 30f, Color.white);
            killText = Label(status.transform, 542f, 0f, 50f, 24f, TextAlignmentOptions.MidlineLeft);
        }

        private static void MakeCompass(Texture2D strip)
        {
            // Its own canvas, so turning around does not rebuild the rest
            RectTransform holder = Box("Compass", canvasRoot, 0f, 0f, 480f, 80f);
            holder.gameObject.AddComponent<Canvas>();
            compass = Box("Strip", holder, 0f, 298f, 480f, 48f).gameObject.AddComponent<FortCompass>();
            compass.texture = strip;
            compass.material = uiMaterial;
            compass.raycastTarget = false;
            heading = Label(holder, 0f, 347f, 100f, 23f, TextAlignmentOptions.Center);
            Picture(holder, "mark", 0f, 329f, 12f, 11f, Color.white);
        }

        private static void MakeReticle()
        {
            reticle = new GameObject("iiMenu_FortReticle");
            NewCanvas(reticle, true, 6);
            LightingOverlay.Track(reticle);
            Color32 outline = new Color32(0, 0, 0, 170);
            for (int i = 0; i < 4; i++)
            {
                bool flat = i > 1;
                ticks[i] = Picture(reticle.transform, "white", 0f, 0f, flat ? 14f : 5f, flat ? 5f : 14f, outline);
            }
            for (int i = 4; i < 8; i++)
            {
                bool flat = i > 5;
                ticks[i] = Picture(reticle.transform, "white", 0f, 0f, flat ? 12f : 3f, flat ? 3f : 12f, Color.white);
            }
            Picture(reticle.transform, "white", 0f, 0f, 5f, 5f, outline);
            Picture(reticle.transform, "white", 0f, 0f, 3f, 3f, Color.white);
            shapeIcon = Picture(reticle.transform, "spread", 0f, 0f, 64f, 64f, Color.white);
            shape = shapeIcon.gameObject;
            hit = Group("Hit", reticle.transform, 0f, 0f);
            hitLines = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                hitLines[i] = Picture(hit.transform, "white", (i < 2 ? -1f : 1f) * 15f, (i % 2 == 0 ? -1f : 1f) * 15f, 3f, 14f, Color.white);
                hitLines[i].transform.localRotation = Quaternion.Euler(0f, 0f, i == 0 || i == 3 ? -45f : 45f);
            }
            reticle.SetActive(false);
        }

        private static RectTransform Box(string name, Transform parent, float x, float y, float width, float height)
        {
            RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static GameObject Group(string name, Transform parent, float x, float y) => Box(name, parent, x, y, 0f, 0f).gameObject;

        private static Image Picture(Transform parent, string icon, float x, float y, float width, float height, Color32 color)
        {
            Image image = Box(icon, parent, x, y, width, height).gameObject.AddComponent<Image>();
            image.sprite = sprites[icon];
            image.material = uiMaterial;
            image.color = color;
            image.raycastTarget = false;
            image.preserveAspect = icon != "white" && icon != "blue" && icon != "green";
            return image;
        }

        private static TextMeshProUGUI Label(Transform parent, float x, float y, float width, float size, TextAlignmentOptions alignment)
        {
            TextMeshProUGUI label = Box("Text", parent, x, y, width, size * 1.4f).gameObject.AddComponent<TextMeshProUGUI>();
            label.fontSize = size;
            label.color = Color.white;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            ToyPlayer.StyleText(label, "");
            if (textMaterial == null)
            {
                // One material for all of the text, so it draws in one go
                textMaterial = new Material(label.fontSharedMaterial);
                textMaterial.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
                textMaterial.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                textMaterial.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.6f));
                textMaterial.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.5f);
                textMaterial.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.5f);
                textMaterial.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.3f);
            }
            label.fontSharedMaterial = textMaterial;
            return label;
        }
        #endregion

        #region Showing it
        private static void Say(TextMeshProUGUI label, string text, bool words = false) => label.SafeSetText(Strings.FollowMenuSettings(text, words));

        private static void Refresh()
        {
            bool building = Fort.Mode == FortMode.Build || Fort.Mode == FortMode.Edit, combat = Fort.Mode == FortMode.Combat && Fort.Alive;
            vitals.SetActive(Fort.Health);
            if (Fort.Health)
            {
                healthFill.fillAmount = Mathf.Clamp01(Fort.MyHealth / 100f);
                shieldFill.fillAmount = Mathf.Clamp01(Fort.MyShield / 100f);
                Say(healthText, $"{Mathf.CeilToInt(Fort.MyHealth)}<alpha=#80> | 100");
                Say(shieldText, $"{Mathf.CeilToInt(Fort.MyShield)}<alpha=#80> | 100");
            }

            checkIcons = float.MaxValue;
            bool any = Fort.Guns || Fort.Chests || Fort.Mining;
            foreach (FortItem item in Fort.Slots)
                any |= item != null;
            bag.SetActive(any);
            if (any)
                for (int i = 0; i < slots.Length; i++)
                    ShowSlot(i, !building && Fort.Selected == i);
            bag.transform.localScale = Vector3.one * (building ? 0.68f : 1f);

            matBox.SetActive(Fort.Building || Fort.Mining);
            for (int i = 0; i < 3; i++)
            {
                matBacks[i].color = Fort.Building && (int)Fort.BuildMat == i ? chosen : dark;
                Say(matCounts[i], Fort.FreeMats ? "" : Fort.Mats[i].ToString());
            }

            build.SetActive(Fort.Building && Fort.Mode != FortMode.Drive);
            build.transform.localScale = Vector3.one * (building ? 1f : 0.65f);
            for (int i = 0; i < pieces.Length; i++)
                pieceBorders[i].SetActive(building && Fort.BuildPiece == i);
            hint.SetActive(building && Fort.Building);
            Say(hintText, Fort.Mode == FortMode.Edit ? "Pick tiles with right trigger" : "Hold left grip to edit", true);

            FortItem held = combat ? Fort.Held : null;
            bool gun = held != null && held.def.kind == FortItemKind.Gun, mats = building && Fort.Building && !Fort.FreeMats;
            ammoBox.SetActive(gun || mats);
            ((RectTransform)ammoBox.transform).anchoredPosition = new Vector2(-340f, Fort.Health ? -206f : -285f);
            if (gun)
                ShowAmmo(held.loaded.ToString(), Fort.FreeAmmo ? null : Fort.Ammo[(int)held.def.ammo].ToString(), ammoIcons[(int)held.def.ammo], held.loaded == 0);
            else if (mats)
                ShowAmmo(Fort.Mats[(int)Fort.BuildMat].ToString(), null, matIcons[(int)Fort.BuildMat], Fort.Mats[(int)Fort.BuildMat] < 10);

            status.SetActive(Fort.Networked && Fort.Players.Count > 0);
            Say(aliveText, PlayersAlive().ToString());
            Say(killText, kills.ToString());
        }

        private static void ShowAmmo(string loaded, string reserve, string icon, bool low)
        {
            Say(loadedText, loaded);
            loadedText.color = low ? red : (Color32)Color.white;
            ammoLine.gameObject.SetActive(reserve != null);
            Say(reserveText, reserve ?? "");
            ammoIcon.sprite = sprites[icon];
            ammoIcon.rectTransform.anchoredPosition = new Vector2(reserve == null ? 34f : 68f + reserveText.GetPreferredValues().x, 0f);
        }

        private static void ShowSlot(int index, bool selected)
        {
            Slot slot = slots[index];
            FortItem item = index == 0 ? null : Fort.Slots[index - 1];
            bool filled = item != null || index == 0 && Fort.Mining;
            slot.border.SetActive(selected && filled);
            slot.card.gameObject.SetActive(index > 0 || Fort.Mining);
            slot.card.sprite = sprites[filled ? item == null ? "card0" : "card" + (int)item.def.rarity : "white"];
            slot.card.color = filled ? (Color32)Color.white : empty;

            Texture2D icon = item != null && !string.IsNullOrEmpty(item.def.icon) ? FortAssets.Picture(item.def.icon) : null;
            if (icon != null && icon.width <= 8)
            {
                icon = null;
                checkIcons = Time.time + 0.5f;
            }
            if (slot.icon != null)
            {
                slot.icon.texture = icon;
                slot.icon.enabled = icon != null;
            }
            Say(slot.name, item != null && icon == null ? item.def.name : "", true);

            bool gun = item != null && item.def.kind == FortItemKind.Gun;
            slot.ammo.gameObject.SetActive(gun);
            if (gun)
                slot.ammo.sprite = sprites[ammoIcons[(int)item.def.ammo]];
            Say(slot.count, gun ? (item.loaded + (Fort.FreeAmmo ? 0 : Fort.Ammo[(int)item.def.ammo])).ToString() : item != null ? item.count.ToString() : "");
            slot.count.rectTransform.anchoredPosition = new Vector2(gun ? -11f : 4f, -31f);
        }

        private static void Animate()
        {
            float step = Time.deltaTime;
            health = Trail(healthTrail, health, Fort.MyHealth, step);
            shield = Trail(shieldTrail, shield, Fort.MyShield, step);

            int angle = Mathf.RoundToInt(ToyPlayer.Camera.eulerAngles.y) % 360;
            compass.Turn(ToyPlayer.Camera.eulerAngles.y);
            if (angle != lastHeading)
            {
                lastHeading = angle;
                heading.SafeSetText(degrees[angle] ??= angle.ToString());
            }

            foreach (Row row in feed)
                Fade(row);
            foreach (Row row in pickups)
                Fade(row);
            if (messageGroup.alpha > 0f || messageUntil > Time.time)
                messageGroup.alpha = Mathf.Clamp01((messageUntil - Time.time) * 2f);

            bool use = !string.IsNullOrEmpty(Fort.UseText);
            if (ring.activeSelf != use)
                ring.SetActive(use);
            if (use)
            {
                ringFill.fillAmount = Fort.UseProgress;
                if (useText != Fort.UseText)
                    Say(ringText, useText = Fort.UseText, true);
            }

            foreach (Arrow arrow in arrows)
            {
                if (!arrow.turn.gameObject.activeSelf)
                    continue;
                if (Time.time > arrow.until)
                {
                    arrow.turn.gameObject.SetActive(false);
                    continue;
                }
                Vector3 way = arrow.from - ToyPlayer.Head;
                float bearing = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg - ToyPlayer.Camera.eulerAngles.y;
                arrow.turn.localRotation = Quaternion.Euler(0f, 0f, -bearing);
                Color color = red;
                color.a = Mathf.Clamp01(arrow.until - Time.time);
                arrow.image.color = color;
            }
        }

        private static float Trail(Image image, float shown, float real, float step)
        {
            if (Mathf.Approximately(shown, real))
                return real;
            shown = shown < real ? real : Mathf.MoveTowards(shown, real, step * 60f);
            image.fillAmount = Mathf.Clamp01(shown / 100f);
            return shown;
        }

        private static void Fade(Row row)
        {
            if (!row.holder.activeSelf)
                return;
            float left = row.until - Time.time;
            if (left <= 0f)
            {
                row.holder.SetActive(false);
                row.kind = -1;
            }
            else if (left < 0.5f || row.group.alpha < 1f)
                row.group.alpha = Mathf.Clamp01(left * 2f);
        }

        private static void Place()
        {
            Transform camera = ToyPlayer.Camera;
            if (canvas.renderMode != RenderMode.WorldSpace)
            {
                canvas.scaleFactor = Screen.height / 800f * Size;
                return;
            }
            if (canvasRoot.parent != camera)
                canvasRoot.SetParent(camera, false);

            float real = ToyPlayer.Scale / camera.lossyScale.x, pixel = Distance * 0.00089f * Size;
            if (Follow == 2)
            {
                ToyPlayer.Hand(true, out Vector3 hand, out Quaternion _);
                Vector3 spot = hand + Vector3.up * (0.16f * ToyPlayer.Scale);
                canvasRoot.position = spot;
                canvasRoot.rotation = Quaternion.LookRotation(spot - camera.position);
                canvasRoot.localScale = Vector3.one * (0.00036f * Size * real);
                return;
            }

            Quaternion turn = Quaternion.identity;
            if (Follow == 0)
            {
                Vector3 angles = camera.eulerAngles;
                Quaternion target = Quaternion.Euler(Mathf.Clamp(Mathf.DeltaAngle(0f, angles.x), -60f, 60f), angles.y, 0f);
                float off = Quaternion.Angle(facing, target);
                if (off > 60f)
                    facing = target;
                moving = off > 15f || moving && off > 1.5f;
                if (moving)
                    facing = Quaternion.Slerp(facing, target, 1f - Mathf.Exp(-6f * Time.deltaTime));
                turn = Quaternion.Inverse(camera.rotation) * facing;
            }
            canvasRoot.localRotation = turn;
            canvasRoot.localPosition = turn * Vector3.forward * (Distance * real);
            canvasRoot.localScale = Vector3.one * (pixel * real);
        }

        private static void Aim()
        {
            FortItem held = Fort.Held;
            bool show = Fort.Mode == FortMode.Combat && Fort.Alive && held != null && held.def.kind == FortItemKind.Gun;
            if (reticle.activeSelf != show)
                reticle.SetActive(show);
            if (!show)
            {
                lastItem = null;
                return;
            }
            if (lastItem != held)
            {
                lastItem = held;
                lastLoaded = held.loaded;
                bool cross = held.def.ammo != FortAmmo.Shells && held.def.ammo != FortAmmo.Rockets;
                foreach (Image tick in ticks)
                    tick.gameObject.SetActive(cross);
                shape.SetActive(!cross);
                shapeIcon.sprite = sprites[held.def.ammo == FortAmmo.Shells ? "spread" : "circle"];
                bloom = -1f;
            }
            if (held.loaded < lastLoaded)
                bloom = Mathf.Min(Mathf.Max(bloom, 0f) + 7f, 18f);
            lastLoaded = held.loaded;

            if (bloom != 0f)
            {
                bloom = bloom < 0f ? 0f : Mathf.MoveTowards(bloom, 0f, Time.deltaTime * 45f);
                float gap = 15f + bloom;
                for (int i = 0; i < 8; i++)
                {
                    float way = i % 2 == 0 ? gap : -gap;
                    ticks[i].rectTransform.anchoredPosition = i % 4 > 1 ? new Vector2(way, 0f) : new Vector2(0f, way);
                }
                shape.transform.localScale = Vector3.one * (1f + bloom / 40f);
            }
            bool hits = hitUntil > Time.time;
            if (hit.activeSelf != hits)
                hit.SetActive(hits);

            Vector3 from;
            Quaternion rotation;
            if (Fort.Muzzle != null)
            {
                from = Fort.Muzzle.position;
                rotation = Fort.Muzzle.rotation;
            }
            else
                ToyPlayer.Hand(false, out from, out rotation);
            Vector3 way3 = rotation * Vector3.forward, camera = ToyPlayer.Camera.position;
            Vector3 point = Physics.Raycast(from, way3, out RaycastHit wall, 100f, ToyPlayer.MapMask | ToyPlayer.PropMask, QueryTriggerInteraction.Ignore) ? wall.point : from + way3 * 100f;
            float distance = Vector3.Distance(camera, point);
            if (distance < 0.05f)
                return;
            reticle.transform.SetPositionAndRotation(point, Quaternion.LookRotation(point - camera, ToyPlayer.Camera.up));
            reticle.transform.localScale = Vector3.one * (distance * 0.0009f * Size);
        }
        #endregion

        #region What happens
        private static void OnFeed(string text)
        {
            if (root == null)
                return;
            for (int i = feed.Length - 1; i > 0; i--)
                if (feed[i - 1].holder.activeSelf)
                    ShowRow(feed[i], feed[i - 1].text.text, feed[i - 1].until - Time.time);
            ShowRow(feed[0], Strings.FollowMenuSettings(text, false), 8f);
        }

        private static void ShowRow(Row row, string text, float seconds)
        {
            row.text.SafeSetText(text);
            row.back.rectTransform.sizeDelta = new Vector2(row.text.GetPreferredValues().x + 16f, 27f);
            row.until = Time.time + seconds;
            row.group.alpha = 1f;
            row.holder.SetActive(true);
        }

        private static void Shout(string text, bool words)
        {
            if (root == null)
                return;
            Say(message, text, words);
            messageUntil = Time.time + 3f;
        }

        private static void OnDied()
        {
            Shout("You were eliminated", true);
            if (root != null)
                message.color = red;
        }

        private static void OnEliminated(string name)
        {
            kills++;
            Shout("ELIMINATED " + name, false);
            if (root != null)
                message.color = yellow;
        }

        private static void OnPlayerHit(VRRig rig, FortHit made)
        {
            hitUntil = Time.time + 0.15f;
            if (root != null)
                foreach (Image line in hitLines)
                    line.color = made.head ? yellow : (Color32)Color.white;
        }

        private static void OnHurt(FortHit made)
        {
            if (root == null || !Fort.Health)
                return;
            Vector3 from;
            if (Fort.Players.TryGetValue(made.from, out FortPlayer other) && other.rig != null)
                from = other.rig.transform.position;
            else if (made.push.sqrMagnitude > 0.0001f)
                from = ToyPlayer.Head - made.push.normalized * 5f;
            else
                return;
            Arrow use = arrows[0];
            foreach (Arrow arrow in arrows)
                if (!arrow.turn.gameObject.activeSelf || arrow.until < use.until)
                    use = arrow;
            use.from = from;
            use.until = Time.time + 2f;
            use.turn.gameObject.SetActive(true);
        }

        private static void Remember()
        {
            Fort.Mats.CopyTo(hadMats, 0);
            Fort.Ammo.CopyTo(hadAmmo, 0);
            for (int i = 0; i < hadItems.Length; i++)
                hadItems[i] = Fort.Slots[i]?.def;
        }

        private static void NoticePickups()
        {
            for (int i = 0; i < hadMats.Length; i++)
                if (Fort.Mats[i] != hadMats[i])
                {
                    if (Fort.Mats[i] > hadMats[i])
                        Pickup(i, Fort.Mats[i] - hadMats[i], matIcons[i], null, Color.white);
                    hadMats[i] = Fort.Mats[i];
                }
            for (int i = 0; i < hadAmmo.Length; i++)
                if (Fort.Ammo[i] != hadAmmo[i])
                {
                    if (Fort.Ammo[i] > hadAmmo[i])
                        Pickup(3 + i, Fort.Ammo[i] - hadAmmo[i], ammoIcons[i], ammoNames[i], Color.white);
                    hadAmmo[i] = Fort.Ammo[i];
                }
            for (int i = 0; i < hadItems.Length; i++)
            {
                FortItemDef def = Fort.Slots[i]?.def;
                if (def == hadItems[i])
                    continue;
                hadItems[i] = def;
                if (def != null)
                    Pickup(8 + i, 0, null, def.name, Rarity[(int)def.rarity]);
            }
        }

        private static void Pickup(int kind, int amount, string icon, string name, Color32 color)
        {
            Row row = null;
            foreach (Row other in pickups)
                if (other.holder.activeSelf && other.kind == kind)
                    row = other;
            if (row != null)
                amount += row.amount;
            else
            {
                row = pickups[0];
                foreach (Row other in pickups)
                    if (!other.holder.activeSelf || row.holder.activeSelf && other.until < row.until)
                    {
                        row = other;
                        if (!other.holder.activeSelf)
                            break;
                    }
            }
            row.kind = kind;
            row.amount = amount;
            row.icon.gameObject.SetActive(icon != null);
            if (icon != null)
                row.icon.sprite = sprites[icon];
            row.text.color = color;
            ShowRow(row, Strings.FollowMenuSettings(amount > 0 ? "+" + amount + (name == null ? "" : " " + name) : name, amount == 0), 2.5f);
        }
        #endregion
    }

    /// <summary>The part of the compass strip that is in front, fading out at both ends.</summary>
    public sealed class FortCompass : RawImage
    {
        private const float Shown = 640f / 2048f;
        private static readonly float[] stops = { 0f, 0.25f, 0.75f, 1f };
        private float middle;

        public void Turn(float angle)
        {
            // The picture starts at south
            float at = Mathf.Repeat((angle - 180f) / 360f, 1f);
            if (Mathf.Abs(at - middle) < 0.0002f)
                return;
            middle = at;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect area = rectTransform.rect;
            for (int i = 0; i < stops.Length; i++)
            {
                Color32 tint = new Color32(255, 255, 255, (byte)(i % 3 == 0 ? 0 : 255));
                float x = area.xMin + area.width * stops[i], u = middle + (stops[i] - 0.5f) * Shown;
                mesh.AddVert(new Vector3(x, area.yMin), tint, new Vector2(u, 0f));
                mesh.AddVert(new Vector3(x, area.yMax), tint, new Vector2(u, 1f));
                if (i == 0)
                    continue;
                mesh.AddTriangle(i * 2 - 2, i * 2 - 1, i * 2 + 1);
                mesh.AddTriangle(i * 2 + 1, i * 2, i * 2 - 2);
            }
        }
    }
}
