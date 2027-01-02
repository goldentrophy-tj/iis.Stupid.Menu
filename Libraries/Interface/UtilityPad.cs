/*
 * ii's Stupid Menu  Libraries/Interface/UtilityPad.cs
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
using iiMenu.Modules.Classes.Phone;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Backend;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Networking;
using iiMenu.Libraries.QuickSongWS;
using iiMenu.Modules;
using iiMenu.Modules.Categories;
using iiMenu.Modules.Classes;
using Photon.Pun;
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using static iiMenu.Extensions.Players;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;

namespace iiMenu.Libraries.Interface
{
    /// <summary>LibrePad's tablet with the look of the Camera Mod. Layout numbers are thousandths of LibrePad's own units, from the middle of the pad.</summary>
    public static class UtilityPad
    {
        private enum Page { Room, Player, Media, Settings }

        private class Board
        {
            public Transform root;
            public Transform canvas;
            public readonly List<(Rect area, Action press)> buttons = new List<(Rect, Action)>();
            public bool inside;
            public Vector3 last;
        }

        private const float Unit = 0.0005f, Size = 1.5f;
        private const float MainWidth = 400f, SideWidth = 75f, SideHeight = 323f;
        private const string NotifySetting = "Disable Utility Pad Notifications";

        // Where LibrePad hangs from the left hand. The right hand gets the mirror image
        private static readonly Vector3 handOffset = new Vector3(0.2503f, 0.0323f, 0.0475f);
        private static readonly Quaternion handTurn = new Quaternion(0.0852f, 0.0327f, 0.046f, 0.9948f);

        // Names with "Menu" in them count as cheats too, everything else is a harmless mod
        private static readonly HashSet<string> cheats = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "genesis", "void", "void_menu_open", "6p72ly3j85pau2g9mda6ib8px", "6XpyykmrCthKhFeUfkYGxv7xnXpoe2", "cronos", "ORBIT", "\u00D8\u01A6\u0181\u0196\u01AC",
            "Violet On Top", "violetpaiduser", "violetfree", "VioletFreeUser", "Vivid", "cats", "made by biotest05 :3", "fys cool magic mod", "obsidianmc",
            "dark", "hidden", "hidden menu", "oblivionuser", "hgrehngio889584739_hugb", "eyerock reborn", "asteroidlite", "elux", "cokecosmetics",
            "github.com/ZlothY29IQ/TooMuchInfo", "silliness", "EmoteWheel", "untitled", "DTAOI", "DTASLOI", "GorillaShop", "Fusioned", "Atlas", "AtlasNetworkedConsent",
            "Elixir", "ElixirMenu", "MistUser", "Euphoric", "envision build transform flourish", "https://chqser.lol/", "y u lookin in here wei", "y u lookin in here weirdo",
            "Femboy Client", "Seralyth NetworkMenu", "Skidalyth NetworkMenu", "67ur actually so weird for making a mod checker LMAO get a life kid9.0.6"
        };

        public static int button = 2;
        public static bool rightHand;
        public static bool notify = true;

        private static readonly Board main = new Board(), side = new Board();
        private static readonly List<(TextMeshProUGUI label, Func<string> text, bool translate)> texts = new List<(TextMeshProUGUI, Func<string>, bool)>();
        private static readonly Dictionary<TextMeshProUGUI, string> shown = new Dictionary<TextMeshProUGUI, string>();
        private static readonly List<(Graphic graphic, Func<Color> color)> tints = new List<(Graphic, Func<Color>)>();
        private static readonly List<string> targetMods = new List<string>(), targetCheats = new List<string>();
        private static readonly HashSet<string> checkedPlayers = new HashSet<string>();

        private static GameObject root;
        private static RawImage picture;
        private static RectTransform progress;
        private static string built;
        private static Page page;
        private static bool open, held, reporting, showingMods;
        private static float pressDelay, nextRefresh, nextCheck;

        private static string targetId, priorityId;
        private static VRRig target;
        private static bool inRoom, micMuted, targetMuted, paused;

        private static LineRenderer line;
        private static SkinnedMeshRenderer highlight;
        private static VRRig aimed;
        private static bool picking;

        private static bool Desktop => !XRSettings.isDeviceActive;
        private static bool PressLeft => rightHand;
        private static float Scale => References.Player.scale;
        private static Transform Hand => (rightHand ? References.LocalRig.rightHand : References.LocalRig.leftHand).overrideTarget;

        public static void Enable()
        {
            open = false;
            held = true;
            page = Page.Room;
            checkedPlayers.Clear();
        }

        public static void Disable()
        {
            Close();
            if (root != null)
                Object.Destroy(root);
            root = null;
            targetId = null;
            target = null;
            checkedPlayers.Clear();
            Prioritize(null);
            ToyPlayer.StopSong();
        }

        public static void Run()
        {
            if (!ToyPlayer.Ready || Hand == null)
                return;

            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + 1f;
                CheckPlayers();
            }

            if (priorityId != null)
            {
                VRRig rig = Find(priorityId);
                if (rig != null)
                    Fun.PrioritizeVoice(rig);
                else
                    Prioritize(null);
            }

            bool beside = BesideMenu;
            bool down = rightHand ? Frontend.VR.GetRightInput(button) : Frontend.VR.GetLeftInput(button);
            if (down && !held && !HandBusy(beside))
            {
                open = !open;
                if (open)
                    Sounds.Play(Sounds.DefaultSounds["Open"], vibrate: false);
                else
                    Close();
            }
            held = down;

            if (!open)
                return;

            if (root == null)
            {
                root = new GameObject("iiMenu_UtilityPad");
                LightingOverlay.Track(root);
                main.root = NewBoard("Main");
                side.root = NewBoard("Side");
                built = null;
            }
            if (!root.activeSelf)
            {
                root.SetActive(true);
                nextRefresh = 0f;
            }

            Place(beside);
            if (Time.time >= nextRefresh)
                Refresh();

            UtilityRing.ReadTheme();
            foreach (var (graphic, color) in tints)
                graphic.FadeColor(color());
            if (page == Page.Player && picture != null)
            {
                picture.texture = ProfilePicture.PlayerPortrait(target);
                picture.enabled = picture.texture != null;
            }

            bool over = Desktop ? Click() : Press();
            PickPlayer(over);
        }

        private static void Close()
        {
            open = false;
            if (root != null)
                root.SetActive(false);
            main.inside = side.inside = true;
            StopPicking();
            ProfilePicture.ReleasePortraits();
        }

        // Grip also grabs, and it is a menu shortcut while the menu is on this hand
        private static bool HandBusy(bool beside)
        {
            int hand = rightHand ? 1 : 0;
            return beside && (button == 2 || button == 3)
                || button == 2 && (PhoneMount.HandBusy(!rightHand) || ToyGrab.Busy[hand] || Important.CameraHand == hand);
        }

        private static bool BesideMenu => !Desktop && menu != null && Vector3.Distance(menu.transform.position, Hand.position) < 0.25f * Scale;

        private static void Place(bool beside)
        {
            Transform parent = beside ? null : Desktop && TPC != null ? TPC.transform : Hand;
            Transform pad = root.transform;
            if (pad.parent != parent)
                pad.SetParent(parent, false);

            float flip = rightHand ? -1f : 1f;
            if (beside)
            {
                // The menu faces along its own x and its top is along z. The pad goes on the side away from the other hand
                Transform face = menu.transform;
                float away = face.lossyScale.y * 0.65f + (MainWidth / 2f + 20f) * Unit * Size * Scale;
                pad.SetPositionAndRotation(face.position + face.up * (flip * away), Quaternion.LookRotation(-face.right, face.forward));
                pad.localScale = Vector3.one * (Size * Scale);
                return;
            }

            float unscale = 1f / parent.lossyScale.x;
            pad.localScale = Vector3.one * (Size * (Desktop ? 1f : Scale) * unscale);
            if (Desktop)
                pad.SetLocalPositionAndRotation(new Vector3(0.36f, 0f, 0.7f) * unscale, Quaternion.identity);
            else
                pad.SetLocalPositionAndRotation(new Vector3(handOffset.x * flip, handOffset.y, handOffset.z) * (Scale * unscale), new Quaternion(handTurn.x, handTurn.y * flip, handTurn.z * flip, handTurn.w));
        }

        #region Build
        private static Transform NewBoard(string name)
        {
            Transform board = new GameObject(name).transform;
            board.SetParent(root.transform, false);
            return board;
        }

        private static string Signature() => string.Join("|", MenuLookSignature(), rightHand, page, inRoom, micMuted, targetId, targetMuted, priorityId, paused, reporting, showingMods, notify, ServerData.OutdatedVersion);

        private static void Build()
        {
            foreach (Board board in new[] { main, side })
            {
                foreach (Transform child in board.root)
                    Object.Destroy(child.gameObject);
                board.buttons.Clear();
                RectTransform rect = UtilityRing.NewRect("Canvas", board.root, Vector2.zero, new Vector2(MainWidth, 500f));
                rect.gameObject.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                board.canvas = rect;
                rect.localPosition = new Vector3(0f, 0f, -0.008f * menuThickness - 0.0005f);
                rect.localScale = Vector3.one * Unit;
            }
            texts.Clear();
            shown.Clear();
            tints.Clear();
            picture = null;
            progress = null;

            float flip = rightHand ? -1f : 1f;
            side.root.localPosition = new Vector3(-261f * flip, 0f, -32f) * Unit;
            side.root.localRotation = Quaternion.Euler(0f, -30f * flip, 0f);

            Box(main, 0f, 0f, MainWidth, 500f, false, backgroundColor);
            Box(side, 0f, 0f, SideWidth, SideHeight, false, backgroundColor);
            SideButton(125f, "home", page == Page.Room, () => page = Page.Room);
            SideButton(62.5f, "players", page == Page.Player, () => page = Page.Player);
            SideButton(0f, "media", page == Page.Media, () =>
            {
                page = Page.Media;
                QuickSong.EnsureInstalled(null);
            });
            SideButton(-62.5f, micMuted ? "micoff" : "mic", micMuted, () => Manager.Toggle("Mute Microphone"));
            SideButton(-125f, "settings", page == Page.Settings, () => page = Page.Settings);

            Text(() => page.ToString(), -110f, 217f, 160f, 40f, TextAlignmentOptions.MidlineLeft);
            Text(() => "Utility Pad", 105f, 227f, 170f, 22f, TextAlignmentOptions.MidlineRight);
            Text(() => (ServerData.OutdatedVersion ? "<color=red>[OUTDATED]</color> " : "") + PluginInfo.Version, 105f, 204f, 170f, 22f, TextAlignmentOptions.MidlineRight, false);

            switch (page)
            {
                case Page.Room:
                    BuildRoom();
                    break;
                case Page.Player:
                    BuildPlayer();
                    break;
                case Page.Media:
                    BuildMedia();
                    break;
                case Page.Settings:
                    Button("Change Theme", 0f, 158.5f, 350f, () => Manager.GetIndex("Change Menu Theme").cycleValue(true));
                    Button(notify ? "Disable Notifications" : "Enable Notifications", 0f, 98.5f, 350f, () => Manager.Toggle(NotifySetting));
                    Text(() => "Based on LibrePad by @crimsoncauldron on Discord", 0f, -228f, 370f, 15f, TextAlignmentOptions.MidlineRight);
                    break;
            }
        }

        private static void BuildRoom()
        {
            Button("Disconnect", 0f, 158.5f, 350f, () => ManagerRegistry.NetworkSystem.ReturnToSinglePlayer());
            Button("Public", -90f, 98.5f, 170f, Rooms.JoinRandom);
            Button("Private", 90f, 98.5f, 170f, () => Rooms.CreateRoom(Rooms.RandomRoomName(), false));

            if (!inRoom)
            {
                Text(() => "Not connected to room", 0f, -218.6f, 380f, 35f, TextAlignmentOptions.MidlineRight);
                return;
            }

            Row("Name", 0, () => Rooms.DisplayRoomName(PhotonNetwork.CurrentRoom.Name));
            Row("Gamemode", 1, () => ManagerRegistry.GorillaGameManager == null ? "None" : ManagerRegistry.GorillaGameManager.GameModeName().ToLower().ToTitleCase());
            Row("Queue", 2, Queue);
            Row("Players", 3, () => $"{PhotonNetwork.CurrentRoom.PlayerCount}/{PhotonNetwork.CurrentRoom.MaxPlayers}");
            Row("Public", 4, () => PhotonNetwork.CurrentRoom.IsVisible ? "Public" : "Private");
        }

        private static void Row(string name, int index, Func<string> value)
        {
            float y = -65f - 38f * index;
            Text(() => name, -105f, y, 170f, 35f, TextAlignmentOptions.MidlineLeft);
            Text(value, 85f, y, 210f, 35f, TextAlignmentOptions.MidlineRight, false);
        }

        private static string Queue()
        {
            PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue("gameMode", out object value);
            string mode = value?.ToString().ToUpper() ?? "";
            return new[] { "Default", "Minigames", "Competitive" }.FirstOrDefault(queue => mode.Contains(queue.ToUpper())) ?? "None";
        }

        private static void BuildPlayer()
        {
            if (targetId == null)
            {
                Text(() => "No player selected", 0f, 172f, 380f, 20f, TextAlignmentOptions.MidlineRight);
                Text(() => Desktop ? "Click a player to select them" : PressLeft ? "Use your left hand to select players" : "Use your right hand to select players", 0f, 149f, 380f, 20f, TextAlignmentOptions.MidlineRight);
                return;
            }

            picture = Element<RawImage>(main, -121f, 115.5f, 138f, 138f);
            picture.enabled = false;
            string[] names = { "Name", "Color", "Platform", "FPS", "Ping", "Creation Date" };
            Func<string>[] values =
            {
                () => CleanPlayerName(target.GetName()),
                () => $"{Mathf.RoundToInt(target.playerColor.r * 9f)}, {Mathf.RoundToInt(target.playerColor.g * 9f)}, {Mathf.RoundToInt(target.playerColor.b * 9f)}",
                () => target.GetPlatform().ToString(),
                () => target.GetFPS().ToString(),
                () => $"{target.GetPing()}ms",
                () => DateTime.TryParse(Players.GetCreationDate(targetId), out DateTime date) ? date.ToString("MM/dd/yyyy") : Players.GetCreationDate(targetId)
            };
            for (int i = 0; i < names.Length; i++)
            {
                string name = names[i];
                float y = 172f - 23f * i;
                Text(() => name, 15f, y, 120f, 20f, TextAlignmentOptions.MidlineLeft);
                Text(values[i], i == 5 ? 137f : 122f, y, i == 5 ? 106f : 136f, 20f, TextAlignmentOptions.MidlineRight, false);
            }

            if (showingMods)
            {
                Text(() => "<color=green>Legal</color>", -95f, 20f, 190f, 27.5f, TextAlignmentOptions.MidlineLeft);
                Text(() => "<color=red>Illegal</color>", 95f, 20f, 190f, 27.5f, TextAlignmentOptions.MidlineRight);
                Text(() => string.Join("\n", targetMods), -95f, -95f, 182f, 22f, TextAlignmentOptions.TopLeft, false, 190f);
                Text(() => string.Join("\n", targetCheats), 95f, -95f, 182f, 22f, TextAlignmentOptions.TopRight, false, 190f);
                Button("close", 167f, -217.3f, 50f, () => showingMods = false, icon: true);
                return;
            }

            Button(targetMuted ? "Unmute" : "Mute", 0f, -21.5f, 350f, () => UtilityRing.ToggleMute(target.GetPlayer()), targetMuted);
            if (!reporting)
                Button("Report", 0f, -81.5f, 350f, () => reporting = true);
            else
            {
                Report("Cheating", -130.7f, GorillaPlayerLineButton.ButtonType.Cheating);
                Report("Toxicity", -30.5f, GorillaPlayerLineButton.ButtonType.Toxicity);
                Report("Hate\nSpeech", 69.6f, GorillaPlayerLineButton.ButtonType.HateSpeech);
                Button("close", 150f, -81.5f, 50f, () => reporting = false, icon: true);
            }
            bool first = priorityId == targetId;
            Button(first ? "Unprioritize" : "Prioritize", 0f, -141.5f, 350f, () => Prioritize(first ? null : targetId), first);
            Button("", 0f, -201.5f, 350f, () => showingMods = true);
            Text(() => $"Mods (<color=green>{targetMods.Count}</color>:<color=red>{targetCheats.Count}</color>)", 0f, -201.5f, 340f, 32f, TextAlignmentOptions.Center, color: TextOn(false));
        }

        private static void Report(string name, float x, GorillaPlayerLineButton.ButtonType type) =>
            Button(name, x, -81.5f, 88.7f, () =>
            {
                UtilityRing.Report(target.GetPlayer(), type);
                reporting = false;
            });

        private static void BuildMedia()
        {
            picture = Element<RawImage>(main, 0f, 48f, 246f, 246f);
            picture.enabled = false;
            Text(() => QuickSong.Installed ? QuickSong.Title : "QuickSong is not installed", 0f, -89f, 246f, 22.5f, TextAlignmentOptions.MidlineLeft, false);
            Text(() => QuickSong.Installed ? QuickSong.Artist : "Press the media button to get it", 0f, -113f, 246f, 17.5f, TextAlignmentOptions.MidlineLeft, false);

            tints.Add((Element<Image>(main, 0f, -150f, 226f, 5f), () => UtilityRing.Fade(OnBackground(), 0.35f)));
            Image bar = Element<Image>(main, -113f, -150f, 0f, 5f);
            bar.rectTransform.pivot = new Vector2(0f, 0.5f);
            tints.Add((bar, OnBackground));
            progress = bar.rectTransform;
            Text(() => UtilityRing.SongClock(SongTime(out _)), -160f, -150f, 75f, 22.5f, TextAlignmentOptions.MidlineRight, false);
            Text(() =>
            {
                SongTime(out float length);
                return UtilityRing.SongClock(length);
            }, 160f, -150f, 75f, 22.5f, TextAlignmentOptions.MidlineLeft, false);

            Button("next", -74f, -199f, 47f, () => ToyPlayer.Track(-1), icon: true, flipped: true);
            Button(paused ? "play" : "pause", 0f, -199f, 64f, () => ToyPlayer.Track(0), icon: true);
            Button("next", 74f, -199f, 47f, () => ToyPlayer.Track(1), icon: true);
        }

        private static float SongTime(out float length)
        {
            length = Mathf.Max(0f, QuickSong.EndTime - QuickSong.StartTime);
            return Mathf.Clamp(QuickSong.ElapsedTime - QuickSong.StartTime, 0f, length);
        }

        private static void Box(Board board, float x, float y, float width, float height, bool on, Frontend.Colors.ExtGradient background = null)
        {
            float depth = 0.01f * menuThickness;
            ThemedBox(board.root, new Vector3(x * Unit, y * Unit, background == null ? -depth / 2f : 0f), new Vector2(width, height) * Unit, background == null ? depth * 0.6f : depth, on, background, 5f * Unit);
        }

        private static void Button(string name, float x, float y, float width, Action press, bool on = false, bool icon = false, bool flipped = false)
        {
            float height = icon ? width : 50f;
            Box(main, x, y, width, height, on);
            AddPress(main, x, y, width, height, press);
            if (icon)
            {
                Image image = Element<Image>(main, x, y, width * 0.7f, width * 0.7f);
                image.sprite = UtilityRing.Icon(name);
                image.rectTransform.localScale = new Vector3(flipped ? -1f : 1f, 1f, 1f);
                tints.Add((image, TextOn(on)));
            }
            else if (name.Length > 0)
                Text(() => name, x, y, width - 8f, name.Contains("\n") ? 19f : 32f, TextAlignmentOptions.Center, height: 46f, color: TextOn(on));
        }

        private static void SideButton(float y, string icon, bool on, Action press)
        {
            Box(side, 0f, y, 50f, 50f, on);
            AddPress(side, 0f, y, 50f, 50f, press);
            Graphic graphic;
            if (icon == "media")
                (graphic = Element<Image>(side, 0f, y, 42f, 42f)).GetComponent<Image>().sprite = UtilityRing.Icon(icon);
            else
                (graphic = Element<RawImage>(side, 0f, y, 40f, 40f)).GetComponent<RawImage>().texture = Core.Assets.LoadIconTexture(icon);
            tints.Add((graphic, TextOn(on)));
        }

        private static Func<Color> TextOn(bool lit) => () => lit
            ? Readable(textColors[2], UtilityRing.Pressed, UtilityRing.PressedText)
            : Readable(textColors[1], UtilityRing.Slice, UtilityRing.SliceText);

        private static Color OnBackground() => Readable(textColors[0], UtilityRing.Body, UtilityRing.TitleText);

        // The menu's own text color, unless it all but disappears on what is behind it
        private static Color Readable(Frontend.Colors.ExtGradient text, Color behind, Color otherwise)
        {
            Color color = UtilityRing.Read(text, otherwise);
            return UtilityRing.Apart(color, behind, 1.5f) == color ? color : otherwise;
        }

        private static void AddPress(Board board, float x, float y, float width, float height, Action press) =>
            board.buttons.Add((new Rect(x - width / 2f, y - height / 2f, width, height), press));

        private static T Element<T>(Board board, float x, float y, float width, float height) where T : Graphic
        {
            T graphic = UtilityRing.NewRect(typeof(T).Name, board.canvas, new Vector2(x, y), new Vector2(width, height)).gameObject.AddComponent<T>();
            graphic.raycastTarget = false;
            return graphic;
        }

        private static void Text(Func<string> text, float x, float y, float width, float size, TextAlignmentOptions align, bool translate = true, float height = 0f, Func<Color> color = null)
        {
            TextMeshProUGUI label = Element<TextMeshProUGUI>(main, x, y, width, height > 0f ? height : size * 1.5f);
            label.richText = true;
            label.alignment = align;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = size * 0.45f;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.fontSizeMax = size;
            texts.Add((label, text, translate));
            tints.Add((label, color ?? OnBackground));
        }
        #endregion

        #region Values
        private static VRRig Find(string id)
        {
            foreach (VRRig rig in ActiveRigs)
                if (rig != null && !rig.IsLocal() && rig.GetPlayer()?.UserId == id)
                    return rig;
            return null;
        }

        private static void Refresh()
        {
            nextRefresh = Time.time + (page == Page.Media ? 0.25f : 0.5f);
            inRoom = iiMenu.Core.Networking.InRoom && PhotonNetwork.CurrentRoom != null;
            micMuted = Manager.GetIndex("Mute Microphone")?.enabled == true;

            target = targetId == null ? null : Find(targetId);
            if (target == null)
            {
                targetId = null;
                reporting = showingMods = false;
            }
            else if (page == Page.Player)
            {
                targetMuted = UtilityRing.Muted(target.GetPlayer());
                ReadMods(target, targetMods, targetCheats);
            }

            Texture cover = null;
            if (page == Page.Media)
                ToyPlayer.Song(out _, out _, out _, out _, out paused, out cover);

            string signature = Signature();
            if (signature != built)
            {
                built = signature;
                Build();
            }

            foreach (var (label, text, translate) in texts)
            {
                string value = text();
                if (shown.TryGetValue(label, out string old) && old == value)
                    continue;
                shown[label] = value;
                ToyPlayer.StyleText(label, value, translate);
            }

            if (page == Page.Media)
            {
                picture.texture = cover;
                picture.enabled = cover != null;
                float at = SongTime(out float length);
                progress.sizeDelta = new Vector2(length > 0f ? 226f * at / length : 0f, 5f);
            }
        }

        private static bool IsCheat(string property, string name) => cheats.Contains(property) || name.Contains("Menu");

        private static void ReadMods(VRRig rig, List<string> mods, List<string> cheating)
        {
            mods.Clear();
            cheating.Clear();
            ICollection<object> properties = rig.GetPhotonPlayer()?.CustomProperties?.Keys;
            if (properties == null)
                return;

            HashSet<string> keys = new HashSet<string>(properties.Select(key => key.ToString()), StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> mod in Visual.ModDictionary)
            {
                List<string> list = IsCheat(mod.Key, mod.Value) ? cheating : mods;
                if (keys.Contains(mod.Key) && !list.Contains(mod.Value))
                    list.Add(mod.Value);
            }

            if (!CustomServers.Enabled && rig.InitializedCosmetics && rig.cosmeticSet.items.Any(item => !item.isNullItem && !rig.Cosmetics().Contains(item.itemName)))
                cheating.Add("Cosmetx");
        }

        private static void CheckPlayers()
        {
            if (!iiMenu.Core.Networking.InRoom)
            {
                checkedPlayers.Clear();
                return;
            }
            if (!notify)
                return;

            foreach (VRRig rig in ActiveRigs)
            {
                if (rig == null || rig.IsLocal() || !rig.InitializedCosmetics || !(rig.GetPlayer()?.UserId is string id) || !checkedPlayers.Add(id))
                    continue;

                List<string> mods = new List<string>(), cheating = new List<string>();
                ReadMods(rig, mods, cheating);
                string found = Found(mods.Count, cheating.Count);
                if (found != null)
                    Notifications.SendFormat(cheating.Count > 0 ? "red" : "green", cheating.Count > 0 ? "CHEATER" : "MODDER", $"{CleanPlayerName(rig.GetName())} has {found}.");
            }
        }

        private static string Found(int mods, int cheating)
        {
            string harmless = mods == 0 ? null : $"<color=green>{mods} mod{(mods == 1 ? "" : "s")}</color>";
            string bad = cheating == 0 ? null : $"<color=red>{cheating} cheat{(cheating == 1 ? "" : "s")}</color>";
            return harmless != null && bad != null ? harmless + " and " + bad : harmless ?? bad;
        }

        private static void Prioritize(string id)
        {
            if (priorityId != null && id == null)
                Fun.ResetVoiceAll();
            priorityId = id;
        }
        #endregion

        #region Input
        private static bool PressAt(Board board, Vector3 local)
        {
            if (Time.time < pressDelay)
                return false;
            // Rigs are reused, so a player who left since the last refresh could be someone else by now
            if (page == Page.Player && targetId != null && Find(targetId) != target)
            {
                Refresh();
                return false;
            }
            Vector2 point = new Vector2(local.x, local.y) / Unit;
            foreach (var (area, press) in board.buttons)
            {
                if (!area.Contains(point))
                    continue;

                pressDelay = Time.time + 0.2f;
                Sounds.Play(Sounds.DefaultSounds["Button"], vibrate: false);
                References.Tagger.StartVibration(PressLeft, References.Tagger.tagHapticStrength / 2f, 0.05f);
                press();
                if (open)
                    Refresh();
                return true;
            }
            return false;
        }

        // True while the pressing hand is at the pad
        private static bool Press()
        {
            int hand = PressLeft ? 0 : 1;
            Vector3 finger = ToyPlayer.Finger(PressLeft);
            bool pressed = false;
            foreach (Board board in new[] { main, side })
            {
                Vector3 local = board.root.InverseTransformPoint(finger);
                bool inside = local.z < 0f && local.z > -0.012f - 0.005f * menuThickness;
                bool meant = Important.MeantPress(hand, board.root, finger, local - board.last);
                board.last = local;
                if (inside && !board.inside && meant && !pressed)
                    pressed = PressAt(board, local);
                board.inside = inside;
            }
            return Vector3.Distance(root.transform.position, finger) < 0.4f * Scale;
        }

        // True while the mouse is over the pad
        private static bool Click()
        {
            if (Mouse.current == null || TPC == null)
                return true;

            Ray ray = Frontend.UI.GetMouseRay();
            foreach (Board board in new[] { main, side })
            {
                if (!new Plane(board.root.forward, board.root.position).Raycast(ray, out float distance))
                    continue;
                Vector3 local = board.root.InverseTransformPoint(ray.GetPoint(distance));
                Vector2 half = board == main ? new Vector2(MainWidth, 500f) : new Vector2(SideWidth, SideHeight);
                if (Mathf.Abs(local.x) > half.x * Unit / 2f || Mathf.Abs(local.y) > half.y * Unit / 2f)
                    continue;
                if (Mouse.current.leftButton.wasPressedThisFrame)
                    PressAt(board, local);
                return true;
            }
            return false;
        }

        private static void PickPlayer(bool over)
        {
            if (!open || page != Page.Player || !inRoom || over || menu != null && !physicalMenu)
            {
                StopPicking();
                return;
            }

            float scale = Scale;
            Ray ray;
            if (Desktop)
                ray = Frontend.UI.GetMouseRay();
            else
            {
                var hand = Controllers.GetTrueHandPosition(PressLeft);
                ray = new Ray(hand.position, hand.forward);
            }

            bool hit = Physics.SphereCast(ray.origin + ray.direction * (scale / 4f), 0.15f * scale, ray.direction, out RaycastHit spot, 512f, GameObj.NoInvisLayerMask());
            VRRig rig = hit ? spot.collider.GetComponentInParent<VRRig>() : null;
            if (rig != null && (rig.IsLocal() || rig.GetPlayer() == null))
                rig = null;

            Color color = ToyPlayer.PanelColor;
            color.a = 1f;
            if (!Desktop)
            {
                if (line == null)
                {
                    line = new GameObject("iiMenu_UtilityPadLine").AddComponent<LineRenderer>();
                    line.material = new Material(GameObj.FindShader("GUI/Text Shader"));
                    OwnedAssets.Track(line.gameObject, line.sharedMaterial);
                    line.numCapVertices = 10;
                }
                line.startColor = line.endColor = UtilityRing.Fade(color, 0.35f);
                line.startWidth = line.endWidth = 0.025f * scale;
                line.SetPosition(0, ray.origin);
                line.SetPosition(1, hit ? spot.point : ray.GetPoint(512f));
            }

            if (rig != aimed)
            {
                Unmark();
                aimed = rig;
                if (rig != null)
                {
                    Mark(rig);
                    References.Tagger.StartVibration(PressLeft, References.Tagger.tagHapticStrength / 2f, 0.05f);
                }
            }
            if (highlight != null)
                highlight.sharedMaterial.color = color;

            bool pull = Desktop ? Mouse.current.leftButton.isPressed : ToyPlayer.Trigger(PressLeft);
            if (pull && !picking && rig != null)
            {
                References.Tagger.StartVibration(PressLeft, References.Tagger.tagHapticStrength / 2f, References.Tagger.tagHapticDuration / 2f);
                Sounds.Play(Sounds.DefaultSounds["Select"], vibrate: false);
                targetId = rig.GetPlayer().UserId;
                reporting = showingMods = false;
                Refresh();
            }
            picking = pull;
        }

        // A copy of the body on top of it, so the player's own materials stay as other mods left them
        private static void Mark(VRRig rig)
        {
            SkinnedMeshRenderer body = rig.bodyRenderer.ActiveBody;
            if (body == null)
                return;

            highlight = new GameObject("iiMenu_UtilityPadMark").AddComponent<SkinnedMeshRenderer>();
            highlight.transform.SetParent(body.transform, false);
            highlight.sharedMesh = body.sharedMesh;
            highlight.bones = body.bones;
            highlight.rootBone = body.rootBone;
            highlight.localBounds = body.localBounds;
            Material material = new Material(iiMenu.Libraries.Core.Assets.LoadAsset<Shader>("Chams"));
            OwnedAssets.Track(highlight.gameObject, material);
            highlight.sharedMaterials = Enumerable.Repeat(material, body.sharedMesh.subMeshCount).ToArray();
        }

        private static void Unmark()
        {
            if (highlight != null)
                Object.Destroy(highlight.gameObject);
            highlight = null;
            aimed = null;
        }

        private static void StopPicking()
        {
            picking = true;
            Unmark();
            if (line != null)
                Object.Destroy(line.gameObject);
            line = null;
        }
        #endregion
    }
}
