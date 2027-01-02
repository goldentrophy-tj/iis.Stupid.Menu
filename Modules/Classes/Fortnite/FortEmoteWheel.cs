/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortEmoteWheel.cs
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

using iiMenu.Modules.Classes.Cameras;
using iiMenu.Modules.Classes.Lighting;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using static iiMenu.Frontend.Settings;
using Emotes = iiMenu.Modules.Categories.Movement.FortniteEmotes;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Fortnite
{
    /// <summary>The wheel of the FortniteEmoteWheel mod. It only picks, Fortnite Emotes plays.</summary>
    public static class FortEmoteWheel
    {
        private const int Slots = 8, Columns = 4, PagesAhead = 2;
        private const float LetterHoldTime = 2f, MaxNameWidth = 800f, NoStep = float.NaN;
        private const string BundleFile = "Fortnite/Emotes/wheel";
        private static string BundlePath => iiMenu.Libraries.Core.Assets.ServerFile(BundleFile);

        private static GameObject root;
        private static Transform wheel, selector;
        private static Text pageName, emoteName;
        private static Vector3 nameScale, handPosition;
        private static Quaternion handRotation;
        private static readonly Renderer[] icons = new Renderer[Slots];
        private static AudioClip nav;

        private static EmoteLibrary.Page[] pages = Array.Empty<EmoteLibrary.Page>();
        private static string version;
        private static bool refreshed;
        private static readonly Dictionary<string, Texture2D> sheets = new Dictionary<string, Texture2D>();
        private static readonly List<string> near = new List<string>();

        public static bool open { get; private set; }
        private static bool wasHeld, wasEmoting, loading;
        private static int page, heldWay, shownPage;
        private static float heldSince, nextTurn, lastStep;
        private static EmoteLibrary.Emote selected;
        private static Texture2D shownSheet;

        #region Input
        private static readonly DroneCamera.TurnLock turnLock = new DroneCamera.TurnLock();
        private static GorillaSnapTurn lockedTurn;
        private static bool taking, takenLeft, takenRight;
        private static Vector2 leftStick, rightStick;

        /// <summary>While the wheel is open the sticks are only for it, until they are let go.</summary>
        public static void TakeInput()
        {
            leftStick = Controllers.leftJoystick;
            rightStick = Controllers.rightJoystick;
            taking = open || taking && (Controllers.leftJoystickClick || Controllers.rightJoystickClick || leftStick.magnitude > 0.2f || rightStick.magnitude > 0.2f);
            takenLeft = taking && Controllers.leftJoystickClick;
            takenRight = taking && Controllers.rightJoystickClick;
            LockTurning(taking);
            if (!taking)
                return;

            Controllers.leftJoystick = Controllers.rightJoystick = Vector2.zero;
            Controllers.leftJoystickClick = Controllers.rightJoystickClick = false;
        }

        private static void LockTurning(bool locked)
        {
            GorillaSnapTurn wanted = locked ? GorillaSnapTurn.CachedSnapTurnRef : null;
            if (lockedTurn == wanted)
                return;
            if (lockedTurn != null)
                lockedTurn.UnsetTurningOverride(turnLock);
            if (wanted != null)
                wanted.SetTurningOverride(turnLock);
            lockedTurn = wanted;
        }

        private static bool MenuOnRightStick => joystickMenu || menuButtonIndex == 4 && (bothHands || rightHand != oneHand);
        #endregion

        public static void Update()
        {
            if (!ToyPlayer.Ready)
                return;

            bool pc = !XRSettings.isDeviceActive && !Frontend.Keyboard.inTextInput && Mouse.current != null;
            bool key = pc && UnityInput.GetKey(Key.B);
            bool leftClick = Controllers.leftJoystickClick || takenLeft, rightClick = Controllers.rightJoystickClick || takenRight;
            bool held = key || (MenuOnRightStick ? leftClick : rightClick);
            bool pressed = held && !wasHeld;
            bool emoting = wasEmoting || Emotes.IsPlaying;
            wasHeld = held;
            wasEmoting = Emotes.IsPlaying;

            if (pressed && !open && !emoting && Fort.Alive && FortCars.Riding == null && !(joystickMenu && menu != null))
                Open();
            else if (!open && (leftClick || pc && UnityInput.GetKeyDown(Key.V)))
                Emotes.StopCurrent();

            if (!open)
                return;
            if (!held)
            {
                Close();
                if (selected != null)
                    Emotes.PlayMyself(selected);
                return;
            }
            if (root == null)
                return;

            if (key)
            {
                Transform head = References.HeadCollider.transform;
                wheel.SetPositionAndRotation(head.position + head.forward, head.rotation * Quaternion.Euler(0f, 0f, 180f));
            }
            Turn(pc);
            Point(key ? Mouse.current.position.ReadValue() - new Vector2(Screen.width, Screen.height) * 0.5f : rightStick);
        }

        public static void Disable()
        {
            open = wasHeld = wasEmoting = taking = takenLeft = takenRight = refreshed = false;
            LockTurning(false);
            if (root != null)
            {
                foreach (Renderer icon in icons)
                    Object.Destroy(icon.material);
                root.SetActive(false);
                Object.Destroy(root);
            }
            root = null;
            nav = null;
            selected = null;
            shownSheet = null;
            foreach (Texture2D sheet in sheets.Values)
                Object.Destroy(sheet);
            sheets.Clear();
            near.Clear();
            pages = Array.Empty<EmoteLibrary.Page>();
            AssetBundleLoader.Unload(BundlePath);
            AssetBundleLoader.Forget(BundlePath);
        }

        private static void Open()
        {
            open = true;
            selected = null;
            lastStep = NoStep;
            shownPage = -1;
            heldWay = 0;

            Emotes.ReadList();
            if (!loading && (!refreshed || version != EmoteLibrary.Version))
                LoadPages();
            if (root != null)
            {
                wheel.localPosition = handPosition;
                wheel.localRotation = handRotation;
                emoteName.text = "";
                root.SetActive(true);
            }
            else
                AssetBundleLoader.EnsureServer(BundleFile, null, Build);
        }

        private static void Close()
        {
            open = false;
            if (root != null)
                root.SetActive(false);
        }

        private static void LoadPages()
        {
            loading = true;
            version = EmoteLibrary.Version;
            EmoteLibrary.GetPages((found, done) =>
            {
                if (done)
                    loading = false;
                if (Manager.GetIndex("Fortnite Emote Wheel")?.enabled != true)
                    return;

                refreshed = done && found != null;
                pages = found ?? pages;
                page = Mathf.Clamp(page, 0, Mathf.Max(0, pages.Length - 1));
                shownPage = -1;
                if (done && found == null)
                    Notifications.SendFormat("red", "EMOTE WHEEL", "The emotes could not be downloaded. Try again later.");
            });
        }

        private static void Build(AssetBundle bundle)
        {
            if (Manager.GetIndex("Fortnite Emote Wheel")?.enabled != true)
            {
                AssetBundleLoader.Unload(BundlePath);
                return;
            }
            if (bundle == null)
            {
                Notifications.SendFormat("red", "EMOTE WHEEL", "The wheel could not be downloaded. Try again later.");
                return;
            }
            if (root != null)
                return;

            nav = bundle.LoadAsset<AudioClip>("nav");
            root = Object.Instantiate(bundle.LoadAsset<GameObject>("Wheel"), References.LocalRig.transform.Find("rig/hand.R"), false);
            wheel = root.transform.Find("Base");
            handPosition = wheel.localPosition;
            handRotation = wheel.localRotation;
            selector = wheel.Find("Selected");
            pageName = wheel.Find("Canvas/PageName").GetComponent<Text>();
            emoteName = wheel.Find("Canvas/EmoteName").GetComponent<Text>();
            pageName.text = emoteName.text = "";
            nameScale = emoteName.transform.localScale;

            Transform holder = wheel.Find("Pages/0");
            for (int i = 0; i < Slots; i++)
            {
                icons[i] = holder.GetChild(i).GetComponent<Renderer>();
                icons[i].enabled = false;
                icons[i].material.SetTextureScale("_BaseMap", new Vector2(1f / Columns, (float)Columns / Slots));
                icons[i].material.SetTextureOffset("_BaseMap", new Vector2((float)(i % Columns) / Columns, 1f - (float)Columns / Slots * (i / Columns + 1)));
            }
            shownSheet = null;
            LightingOverlay.Track(root);
            root.SetActive(open);
        }

        #region Pages
        private static void Turn(bool pc)
        {
            float scroll = pc ? Mouse.current.scroll.y.ReadValue() : 0f;
            int way = leftStick.x > 0.5f || pc && Mouse.current.rightButton.isPressed ? 1 : leftStick.x < -0.5f || pc && Mouse.current.leftButton.isPressed ? -1 : 0;
            if (way != heldWay)
            {
                heldWay = way;
                heldSince = Time.time;
            }

            int letter = way != 0 ? 0 : scroll < 0f || leftStick.y < -0.7f ? 1 : scroll > 0f || leftStick.y > 0.7f ? -1 : 0;
            if (way == 0 && letter == 0 || Time.time < nextTurn || pages.Length == 0)
                return;

            bool byLetter = way != 0 && Time.time - heldSince > LetterHoldTime;
            nextTurn = Time.time + (byLetter ? 0.75f : way != 0 ? 0.15f : 0.25f);
            Sounds.Play2DAudio(nav, 0.5f);
            page = way != 0 && !byLetter ? Wrap(page + way) : NextLetter(byLetter ? way : letter);
        }

        private static int Wrap(int index) => (index % pages.Length + pages.Length) % pages.Length;

        private static int FirstOf(string letter) => Array.FindIndex(pages, entry => entry.letter == letter);

        private static int NextLetter(int way)
        {
            string letter = pages[page].letter;
            if (way > 0)
                return Mathf.Max(0, Array.FindIndex(pages, page, entry => entry.letter != letter));

            int start = FirstOf(letter);
            return start == page ? FirstOf(pages[Wrap(start - 1)].letter) : start;
        }

        private static void Point(Vector2 direction)
        {
            int step = direction.magnitude < 0.01f ? 0 : Mathf.RoundToInt((Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f) / 45f);
            int slot = (Slots - step) % Slots;
            if (slot != lastStep)
            {
                lastStep = slot;
                selector.localRotation = Quaternion.Euler(0f, 0f, 45f * step);
                Sounds.Play2DAudio(nav, 0.5f);
            }

            if (pages.Length == 0)
            {
                pageName.text = "LOADING";
                return;
            }

            EmoteLibrary.Page shown = pages[page];
            if (shownPage != page)
            {
                shownPage = page;
                pageName.text = shown.title;
                LoadSheets();
            }

            sheets.TryGetValue(shown.icons, out Texture2D sheet);
            for (int i = 0; i < Slots; i++)
            {
                icons[i].enabled = sheet != null && i < shown.emotes.Length;
                if (sheet != shownSheet)
                    icons[i].material.SetTexture("_BaseMap", sheet);
            }
            shownSheet = sheet;

            EmoteLibrary.Emote emote = slot < shown.emotes.Length ? shown.emotes[slot] : null;
            if (emote == selected)
                return;
            selected = emote;
            emoteName.text = emote == null ? "" : emote.name.ToUpperInvariant();
            emoteName.transform.localScale = nameScale * Mathf.Min(1f, MaxNameWidth / (Mathf.Max(emoteName.preferredWidth, 1f) * nameScale.x));
        }

        /// <summary>Keeps the icons of this page and the two on both sides of it.</summary>
        private static void LoadSheets()
        {
            near.Clear();
            for (int step = -PagesAhead; step <= PagesAhead; step++)
                near.Add(pages[Wrap(page + step)].icons);

            foreach (string hash in new List<string>(sheets.Keys))
                if (!near.Contains(hash) && sheets[hash] != null)
                {
                    Object.Destroy(sheets[hash]);
                    sheets.Remove(hash);
                }

            foreach (string hash in near)
            {
                if (sheets.ContainsKey(hash))
                    continue;
                sheets[hash] = null;
                EmoteLibrary.GetPicture(hash, sheet =>
                {
                    bool missing = !sheets.TryGetValue(hash, out Texture2D had) || had == null;
                    if (missing)
                        sheets.Remove(hash);
                    if (missing && sheet != null && near.Contains(hash))
                        sheets[hash] = sheet;
                    else if (sheet != null)
                        Object.Destroy(sheet);
                });
            }
        }
        #endregion
    }
}
