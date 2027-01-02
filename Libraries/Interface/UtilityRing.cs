/*
 * ii's Stupid Menu  Libraries/Interface/UtilityRing.cs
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

using GorillaNetworking;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Frontend.Colors;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Networking;
using iiMenu.Libraries.QuickSongWS;
using iiMenu.Modules.Categories;
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static iiMenu.Extensions.Players;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;

namespace iiMenu.Libraries.Interface
{
    public static class UtilityRing
    {
        private enum Page { Players, Room, Spotify, Settings, Player }

        private class Button
        {
            public RectTransform rect;
            public Vector2 size;
            public Image image;
            public Action click;
            public float hoverScale = 1f;
            public bool selected;
            public bool lit;
        }

        internal static Color Body, Slice, Pressed, Edge, Rim, TitleText, BodyText, SliceText, PressedText;

        private const float UnitSize = 0.0004f;

        private static readonly string[] Tabs = { "GENERAL", "TAGS", "INPUT" };
        private static readonly string[] TagModules = { "Name Tags", "Platform Name Tags", "FPS Name Tags", "Ping Name Tags", "ID Name Tags", "Velocity Name Tags" };
        private static readonly string[] SelectButtons = { "TRIGGER", "GRIP", "A / X" };
        private static readonly string[] Sizes = { "SMALL", "NORMAL", "LARGE" };
        private static readonly string[] Queues = { "DEFAULT", "COMPETITIVE", "MINIGAMES" };
        private static readonly string[] Gamemodes = { "Infection", "Casual", "Paintbrawl", "Guardian", "Ambush" };

        private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        private static readonly List<Button> buttons = new List<Button>();
        private static readonly List<(TextMeshProUGUI label, Func<string> text)> texts = new List<(TextMeshProUGUI, Func<string>)>();

        private static readonly List<(Graphic graphic, Func<Color> color)> tints = new List<(Graphic, Func<Color>)>();

        private static readonly List<(NetPlayer player, RawImage picture, Image fur, Image face)> faces = new List<(NetPlayer, RawImage, Image, Image)>();

        private static GameObject root;
        private static RectTransform content;
        private static RectTransform orb;
        private static Image orbImage;
        private static LineRenderer line;
        private static Material material;
        private static Page page;
        private static int tab;
        private static NetPlayer selected;
        private static string built;
        private static bool open;
        private static bool anchorLeft = true;
        private static bool openWasDown;
        private static bool clickLatched = true;
        private static bool micMuted;
        private static float songDelay;
        private static float nextTexts;

        private static bool Saved(string key, bool fallback) => PlayerPrefs.GetInt("iiMenu_Ring" + key, fallback ? 1 : 0) == 1;
        private static int Saved(string key, int fallback) => PlayerPrefs.GetInt("iiMenu_Ring" + key, fallback);
        private static void Save(string key, int value) => PlayerPrefs.SetInt("iiMenu_Ring" + key, value);

        private static bool Anchored => Saved("Anchor", true);
        private static bool StickRight => Saved("Right", false);
        private static bool PointerLeft => !anchorLeft;

        public static void Run()
        {
            HandleOpen();
            if (!open)
                return;

            Ensure();
            Place(false);

            if (built == null || UnityEngine.Time.unscaledTime >= nextTexts)
            {
                nextTexts = UnityEngine.Time.unscaledTime + 0.1f;

                string signature = Signature();
                if (signature != built)
                {
                    built = signature;
                    Rebuild();
                }
                else
                    foreach ((TextMeshProUGUI label, Func<string> text) in texts)
                        label.text = text();
            }

            foreach (var (player, picture, fur, face) in faces)
            {
                picture.texture = ProfilePicture.PlayerPortrait(GetVRRigFromPlayer(player));
                picture.enabled = picture.texture != null;
                fur.enabled = face.enabled = !picture.enabled;
            }

            if (page == Page.Spotify)
                UpdateSong();

            Point();
            Paint();
        }

        public static void Disable()
        {
            open = false;
            if (root != null)
                Object.Destroy(root);
            root = null;
            built = null;
            ProfilePicture.ReleasePortraits();
        }

        /// <summary>If clicking this joystick opens it.</summary>
        internal static bool Takes(bool left) => Modules.Manager.GetIndex("Utility Ring")?.enabled == true && (bothHands || rightHand != left);

        private static void HandleOpen()
        {
            bool left = (bothHands || !rightHand) && Controllers.leftJoystickClick;
            bool right = (bothHands || rightHand) && Controllers.rightJoystickClick;
            bool down = left || right;
            if (!down && !open)
            {
                openWasDown = false;
                return;
            }

            bool hold = Saved("Hold", false);
            bool was = open;

            if (hold)
                open = down;
            else if (down && !openWasDown)
                open = !open;

            openWasDown = down;

            if (open && !was)
            {
                anchorLeft = !StickRight && left;
                page = Page.Players;
                selected = null;
                clickLatched = true;
                Ensure();
                Place(true);
                Click();
            }

            if (was && !open)
                ProfilePicture.ReleasePortraits();

            if (root != null)
                root.SetActive(open);
        }

        private static void Ensure()
        {
            if (root != null)
                return;

            material = new Material(Extensions.GameObj.FindShader("UI/Default"));
            material.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);

            root = new GameObject("iiMenu_UtilityRing");
            Canvas canvas = root.AddComponent<Canvas>();
            iiMenu.Modules.Classes.Lighting.LightingOverlay.Track(root);
            canvas.renderMode = RenderMode.WorldSpace;
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(1100f, 1200f);

            content = NewRect("Content", root.transform, Vector2.zero, new Vector2(1100f, 1200f));

            orb = NewRect("Orb", root.transform, Vector2.zero, new Vector2(34f, 34f));
            orbImage = Draw(orb, Disc());

            line = new GameObject("Pointer").AddComponent<LineRenderer>();
            line.transform.SetParent(root.transform, false);
            line.material = new Material(Extensions.GameObj.FindShader("GUI/Text Shader"));
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.startWidth = line.endWidth = 0.004f;

            built = null;
        }

        private static void Place(bool opening)
        {
            float scale = References.LocalRig.scaleFactor;
            float size = Saved("Size", 1) == 0 ? 0.8f : Saved("Size", 1) == 2 ? 1.25f : 1f;
            root.transform.localScale = Vector3.one * (UnitSize * size * scale);

            if (!opening && !Anchored)
                return;

            Transform head = References.MainCamera.transform;
            Transform hand = anchorLeft ? References.LeftHand : References.RightHand;
            Quaternion yaw = Quaternion.Euler(0f, head.eulerAngles.y, 0f);

            root.transform.position = hand.position + (Vector3.up * 0.12f + yaw * Vector3.forward * 0.06f) * scale;

            Vector3 forward = (root.transform.position - head.position).normalized;
            root.transform.rotation = Quaternion.LookRotation(forward, Vector3.Cross(forward, yaw * Vector3.right));
        }

        private static void Point()
        {
            bool useLeft = PointerLeft;
            var (_, _, _, forward, _) = useLeft ? Controllers.GetTrueLeftHand() : Controllers.GetTrueRightHand();
            Vector3 origin = (useLeft ? References.LeftHand : References.RightHand).position;
            Vector3 direction = forward.normalized;
            Controllers.SmoothPointer("UtilityRing", ref origin, ref direction);

            Transform canvas = root.transform;
            Vector3 local = Vector3.zero;
            bool hit = false;
            bool pressed = false;

            if (Saved("Touch", false))
            {
                Vector3 tip = canvas.InverseTransformPoint(origin);
                if (Mathf.Abs(tip.z * canvas.localScale.z) < 0.05f && new Vector2(tip.x, tip.y).magnitude < 600f)
                {
                    local = tip;
                    hit = true;
                    pressed = Mathf.Abs(tip.z * canvas.localScale.z) < 0.015f;
                }
            }

            if (!hit && new Plane(canvas.forward, canvas.position).Raycast(new Ray(origin, direction), out float distance))
            {
                local = canvas.InverseTransformPoint(origin + direction * distance);
                hit = new Vector2(local.x, local.y).magnitude < 600f;

                int select = Saved("Select", 0);
                pressed = select == 1 ? (useLeft ? Controllers.leftGrab : Controllers.rightGrab)
                    : select == 2 ? (useLeft ? Controllers.leftPrimary : Controllers.rightPrimary)
                    : (useLeft ? Controllers.leftTrigger : Controllers.rightTrigger) > 0.5f;
            }

            orb.gameObject.SetActive(hit);
            line.enabled = hit && Saved("Line", true);

            if (hit)
            {
                orb.localPosition = new Vector3(local.x, local.y, 0f);
                line.SetPosition(0, origin);
                line.SetPosition(1, canvas.TransformPoint(new Vector3(local.x, local.y, 0f)));
            }

            Button over = null;
            foreach (Button button in buttons)
            {
                Vector2 offset = new Vector2(local.x, local.y) - (Vector2)button.rect.localPosition;
                if (hit && Mathf.Abs(offset.x) <= button.size.x / 2f && Mathf.Abs(offset.y) <= button.size.y / 2f)
                    over = button;
            }

            foreach (Button button in buttons)
            {
                button.lit = button.selected || button == over;
                button.rect.localScale = Vector3.one * (button == over ? button.hoverScale : 1f);
            }

            if (!pressed)
                clickLatched = false;
            else if (!clickLatched)
            {
                clickLatched = true;
                if (over != null)
                {
                    Click();
                    over.click();
                    built = null;
                }
            }
        }

        private static void Click()
        {
            if (Saved("Sounds", true))
                Sounds.Play(Sounds.DefaultSounds["Button"]);
        }

        private static string Signature()
        {
            string players = iiMenu.Core.Networking.InRoom
                ? string.Join(",", ManagerRegistry.NetworkSystem.PlayerListOthers.Select(player => player.ActorNumber + player.NickName))
                : "";

            return $"{page}|{tab}|{selected?.ActorNumber}|{players}";
        }

        private static void Rebuild()
        {
            foreach (Transform child in content)
                Object.Destroy(child.gameObject);

            buttons.Clear();
            texts.Clear();
            tints.Clear();
            faces.Clear();

            if (page == Page.Player && (selected == null || !selected.InRoom))
                page = Page.Players;

            switch (page)
            {
                case Page.Players:
                    BuildPlayers();
                    break;
                case Page.Room:
                    BuildBand(() => iiMenu.Core.Networking.InRoom ? $"{ManagerRegistry.NetworkSystem.RoomName}  ({ManagerRegistry.NetworkSystem.AllNetPlayers.Length})" : "NOT IN ROOM");
                    BuildRoom();
                    break;
                case Page.Spotify:
                    BuildBand(() => "SPOTIFY");
                    BuildSpotify();
                    break;
                case Page.Settings:
                    BuildBand(() => "SETTINGS / " + Tabs[tab]);
                    BuildSettings();
                    break;
                case Page.Player:
                    BuildBand(() => CleanPlayerName(selected?.NickName ?? "").ToUpperInvariant());
                    BuildPlayer();
                    break;
            }

            foreach ((TextMeshProUGUI label, Func<string> text) in texts)
                label.text = text();
        }

        private static void BuildPlayers()
        {
            Draw(NewRect("Band", content, Vector2.zero, new Vector2(1000f, 1000f)), Annulus(360f, 500f), BandColor);
            Draw(NewRect("Inner", content, Vector2.zero, new Vector2(1000f, 1000f)), Annulus(357f, 364f), () => Rim);
            Draw(NewRect("Outer", content, Vector2.zero, new Vector2(1000f, 1000f)), Annulus(493f, 500f), () => Rim);

            NetPlayer[] players = iiMenu.Core.Networking.InRoom ? ManagerRegistry.NetworkSystem.PlayerListOthers : new NetPlayer[0];
            ProfilePicture.ReleasePortraits(rig => players.Any(player => GetVRRigFromPlayer(player) == rig));
            float step = players.Length > 1 ? Mathf.Min(25f, 270f / (players.Length - 1)) : 0f;

            for (int i = 0; i < players.Length; i++)
            {
                NetPlayer player = players[i];
                float angle = (90f + step * (players.Length - 1) / 2f - step * i) * Mathf.Deg2Rad;
                Vector2 position = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 430f;

                Button button = Add(position, new Vector2(90f, 90f), Disc(), () => { selected = player; page = Page.Player; });
                button.hoverScale = 1.2f;
                tints.Add((button.image, () => Fade(Rim, button.lit ? 0.75f : 0f)));

                VRRig rig = GetVRRigFromPlayer(player);
                Image fur = Draw(NewRect("Fur", button.rect, Vector2.zero, new Vector2(78f, 78f)), Icon("fur"));
                fur.color = rig != null ? rig.playerColor : Color.gray;
                Image face = Draw(NewRect("Face", button.rect, Vector2.zero, new Vector2(78f, 78f)), Icon("face"));
                face.color = new Color32(70, 56, 56, 255);
                RawImage picture = NewRect("Picture", button.rect, Vector2.zero, new Vector2(90f, 90f)).gameObject.AddComponent<RawImage>();
                picture.material = material;
                picture.enabled = false;
                faces.Add((player, picture, fur, face));

                Label(content, position + new Vector2(0f, -62f), new Vector2(Mathf.Clamp(step == 0f ? 170f : step * 7f, 105f, 170f), 30f), 22f, () => BodyText, () => CleanPlayerName(player.NickName).ToUpperInvariant());
            }

            Card(new Vector2(-190f, 20f), new Vector2(170f, 80f), "MIC", () => micMuted ? "MUTED" : "OPEN", () =>
            {
                micMuted = !micMuted;
                Modules.Categories.Sound.Microphone.MuteMicrophone(micMuted);
            });

            Card(new Vector2(190f, 20f), new Vector2(170f, 80f), "OUTFIT", () => "SET " + (CosmeticsController.SelectedOutfit + 1), () =>
            {
                if (CosmeticsController.CanScrollOutfits())
                    CosmeticsController.instance.PressWardrobeScrollOutfit(true);
            });

            Nav("players", new Vector2(-225f, -395f), Page.Players);
            Nav("room", new Vector2(-75f, -440f), Page.Room);
            Nav("spotify", new Vector2(75f, -440f), Page.Spotify);
            Nav("settings", new Vector2(225f, -395f), Page.Settings);

            Label(content, new Vector2(0f, -545f), new Vector2(500f, 45f), 32f, () => TitleText, () => CleanPlayerName(iiMenu.Core.Networking.LocalPlayer?.NickName ?? PhotonNickname()).ToUpperInvariant());
        }

        private static string PhotonNickname() => Photon.Pun.PhotonNetwork.LocalPlayer?.NickName ?? "";

        private static void Nav(string icon, Vector2 position, Page target)
        {
            Button button = AddPanel(position, new Vector2(100f, 100f), () =>
            {
                page = target;
                if (target == Page.Spotify)
                    QuickSong.EnsureInstalled(null);
            });
            button.hoverScale = 1.25f;
            Draw(NewRect("Icon", button.rect, Vector2.zero, new Vector2(66f, 66f)), Icon(icon), () => TextOn(button));
        }

        private static void BuildBand(Func<string> title)
        {
            Draw(NewRect("Far", content, Vector2.zero, new Vector2(1100f, 1100f)), Annulus(538f, 550f), () => Fade(Rim, 40f / 255f));
            Draw(NewRect("Band", content, Vector2.zero, new Vector2(840f, 840f)), Annulus(300f, 420f), BandColor);
            Draw(NewRect("Inner", content, Vector2.zero, new Vector2(840f, 840f)), Annulus(296f, 303f), () => Rim);
            Draw(NewRect("Outer", content, Vector2.zero, new Vector2(840f, 840f)), Annulus(414f, 420f), () => Rim);

            Label(content, new Vector2(0f, 358f), new Vector2(520f, 50f), 34f, () => TitleText, title);
        }

        private static void Back(float y) =>
            Card(new Vector2(0f, y), new Vector2(120f, 55f), null, () => "BACK", () => { page = Page.Players; selected = null; });

        private static void BuildRoom()
        {
            Vector2 size = new Vector2(200f, 75f);

            Card(new Vector2(-106f, 90f), size, "SESSION", () => "DISCONNECT", () => ManagerRegistry.NetworkSystem.ReturnToSinglePlayer());
            Card(new Vector2(106f, 90f), size, "LAST ROOM", () => "RECONNECT", () =>
            {
                if (iiMenu.Core.Networking.InRoom)
                    Room.Reconnect();
                else if (!string.IsNullOrEmpty(Rooms.lastRoom))
                    Room.QueueRoom(Rooms.lastRoom);
            });
            Card(new Vector2(-106f, 5f), size, "PUBLIC", () => "LOBBY HOP", Rooms.JoinRandom);
            Card(new Vector2(106f, 5f), size, "JOIN CODE", () => "OPEN", () =>
                Prompt("What room would you like to join?", true, ("Done", () => Room.QueueRoom(keyboardInput)), ("Cancel", null)));
            Card(new Vector2(-106f, -80f), size, "QUEUE", () => References.Computer.currentQueue, () =>
                References.Computer.JoinQueue(Next(Queues, References.Computer.currentQueue, 1)));
            Card(new Vector2(106f, -80f), size, "GAMEMODE", () => References.Computer.currentGameMode.Value.ToUpperInvariant(), () =>
            {
                string mode = Next(Gamemodes, References.Computer.currentGameMode.Value, 1);
                References.Computer.SetGameModeWithoutButton(mode);
                PlayerPrefs.SetString("currentGameModePostSI", mode);
            });

            Back(-200f);
        }

        private static string Next(string[] values, string current, int step) =>
            values[(Array.IndexOf(values, current) + step + values.Length) % values.Length];

        private static void BuildPlayer()
        {
            NetPlayer player = selected;

            Label(content, new Vector2(0f, 130f), new Vector2(500f, 40f), 28f, () => Fade(BodyText, 0.85f), () =>
            {
                VRRig rig = GetVRRigFromPlayer(player);
                return rig == null ? "" : $"{rig.GetPlatform()}   {rig.GetFPS()} FPS   {rig.GetPing()} MS";
            });

            Vector2 size = new Vector2(200f, 80f);

            Card(new Vector2(-106f, 60f), size, "VOICE", () => Muted(player) ? "UNMUTE" : "MUTE", () => ToggleMute(player));
            Card(new Vector2(106f, 60f), size, "MOVE", () => "TELEPORT", () =>
            {
                if (GetVRRigFromPlayer(player) != null)
                    Movement.TeleportToPlayer(player);
            });

            ReportCard(player, -150f, "HATE SPEECH", GorillaPlayerLineButton.ButtonType.HateSpeech);
            ReportCard(player, 0f, "CHEATING", GorillaPlayerLineButton.ButtonType.Cheating);
            ReportCard(player, 150f, "TOXICITY", GorillaPlayerLineButton.ButtonType.Toxicity);

            Back(-200f);
        }

        private static void ReportCard(NetPlayer player, float x, string caption, GorillaPlayerLineButton.ButtonType type) =>
            Card(new Vector2(x, -70f), new Vector2(140f, 75f), caption, () => Reported(player, type) ? "REPORTED" : "REPORT", () => Report(player, type));

        internal static void Report(NetPlayer player, GorillaPlayerLineButton.ButtonType type)
        {
            if (!Reported(player, type))
                player.GetScoreboardLines().FirstOrDefault()?.SetReportState(false, type);
        }

        internal static void ToggleMute(NetPlayer player)
        {
            bool mute = !Muted(player);
            foreach (GorillaPlayerScoreboardLine scoreboardLine in player.GetScoreboardLines())
            {
                scoreboardLine.muteButton.isOn = mute;
                scoreboardLine.PressButton(mute, GorillaPlayerLineButton.ButtonType.Mute);
            }
        }

        private static bool Reported(NetPlayer player, GorillaPlayerLineButton.ButtonType type) =>
            player.GetScoreboardLines().Any(scoreboardLine => type == GorillaPlayerLineButton.ButtonType.HateSpeech ? scoreboardLine.reportedHateSpeech
                : type == GorillaPlayerLineButton.ButtonType.Cheating ? scoreboardLine.reportedCheating
                : scoreboardLine.reportedToxicity);

        internal static bool Muted(NetPlayer player) =>
            player.GetScoreboardLines().Any(scoreboardLine => scoreboardLine.muteButton.isOn);

        private static void BuildSpotify()
        {
            RawImage art = NewRect("Art", content, new Vector2(0f, 135f), new Vector2(160f, 160f)).gameObject.AddComponent<RawImage>();
            art.material = material;
            art.texture = QuickSong.Icon;

            Label(content, new Vector2(0f, 25f), new Vector2(480f, 40f), 32f, () => TitleText, () =>
            {
                art.texture = QuickSong.Icon;
                return QuickSong.Title;
            });
            Label(content, new Vector2(0f, -15f), new Vector2(480f, 35f), 26f, () => Fade(BodyText, 0.85f), () => QuickSong.Artist);
            Label(content, new Vector2(0f, -55f), new Vector2(480f, 35f), 24f, () => BodyText, () => $"{SongClock(QuickSong.ElapsedTime)} / {SongClock(QuickSong.EndTime)}");

            Vector2 size = new Vector2(130f, 70f);
            Card(new Vector2(-145f, -125f), size, null, () => "PREV", Important.PreviousTrack);
            Card(new Vector2(0f, -125f), size, null, () => QuickSong.Paused ? "PLAY" : "PAUSE", Important.PauseTrack);
            Card(new Vector2(145f, -125f), size, null, () => "NEXT", Important.SkipTrack);

            Back(-215f);
        }

        internal static string SongClock(float seconds) =>
            $"{Mathf.FloorToInt(seconds / 60f)}:{Mathf.FloorToInt(seconds % 60f):00}";

        private static void UpdateSong()
        {
            if (!QuickSong.Installed)
                return;

            if (!QuickSong.Running)
            {
                QuickSong.StartServer();
                songDelay = UnityEngine.Time.time + 1f;
            }

            if (UnityEngine.Time.time > songDelay)
            {
                songDelay = UnityEngine.Time.time + 5f;
                Coroutines.instance.StartCoroutine(QuickSong.UpdateDataCoroutine());
            }

            if (!QuickSong.Paused && Modules.Manager.GetIndex("Media Integration")?.enabled != true)
                QuickSong.ElapsedTime += UnityEngine.Time.deltaTime;
        }

        private static void BuildSettings()
        {
            for (int i = 0; i < Tabs.Length; i++)
            {
                int index = i;
                Button button = AddPanel(new Vector2(-130f + 130f * i, 205f), new Vector2(120f, 50f), () => tab = index);
                button.selected = i == tab;
                Label(button.rect, Vector2.zero, new Vector2(120f, 50f), 24f, () => TextOn(button), () => Tabs[index]);
            }

            if (tab == 0)
            {
                Option(0, "MENU SIZE", "Size", Sizes, 1);
                Toggle(1, "SOUNDS", "Sounds", true);
                Toggle(2, "PLAYER POINTER", "Line", true);
            }
            else if (tab == 1)
            {
                for (int i = 0; i < TagModules.Length; i++)
                {
                    string name = TagModules[i];
                    Card(Slot(i), new Vector2(200f, 70f), name.Replace(" Name Tags", "").Replace("Name Tags", "NAME").ToUpperInvariant() + " TAGS",
                        () => Modules.Manager.GetIndex(name).enabled ? "ON" : "OFF", () => Modules.Manager.Toggle(name, true, true));
                }
            }
            else
            {
                Toggle(0, "HAND ANCHOR", "Anchor", true);
                Toggle(1, "STICK RIGHT HAND", "Right", false, () => anchorLeft = !StickRight && !rightHand);
                Toggle(2, "HAND TOUCH", "Touch", false);
                Option(3, "OPEN MODE", "Hold", new[] { "TOGGLE", "HOLD" }, 0);
                Option(4, "SELECT BUTTON", "Select", SelectButtons, 0);
            }

            Back(-205f);
        }

        private static Vector2 Slot(int index) =>
            new Vector2(index % 2 == 0 ? -106f : 106f, 122f - 80f * (index / 2));

        private static void Toggle(int slot, string caption, string key, bool fallback, Action changed = null) =>
            Card(Slot(slot), new Vector2(200f, 70f), caption, () => Saved(key, fallback) ? "ON" : "OFF", () =>
            {
                Save(key, Saved(key, fallback) ? 0 : 1);
                changed?.Invoke();
            });

        private static void Option(int slot, string caption, string key, string[] values, int fallback)
        {
            Vector2 position = Slot(slot);
            int Value() => Mathf.Clamp(Saved(key, fallback), 0, values.Length - 1);
            void Move(int step) => Save(key, (Value() + step + values.Length) % values.Length);

            Card(position, new Vector2(140f, 70f), caption, () => values[Value()], () => Move(1));
            Card(position + new Vector2(-87f, 0f), new Vector2(28f, 50f), null, () => "<", () => Move(-1));
            Card(position + new Vector2(87f, 0f), new Vector2(28f, 50f), null, () => ">", () => Move(1));
        }

        private static void Card(Vector2 position, Vector2 size, string caption, Func<string> value, Action click)
        {
            Button button = AddPanel(position, size, click);
            if (caption != null)
                Label(button.rect, new Vector2(0f, size.y * 0.2f), new Vector2(size.x - 8f, 24f), 18f, () => Fade(TextOn(button), 0.85f), () => caption);

            Label(button.rect, new Vector2(0f, caption != null ? -size.y * 0.17f : 0f), new Vector2(size.x - 6f, 34f), 26f, () => TextOn(button), value);
        }

        private static Button AddPanel(Vector2 position, Vector2 size, Action click)
        {
            Button button = Add(position, size, Panel((int)size.x, (int)size.y), click);
            tints.Add((button.image, () => button.lit ? Fade(Pressed, 240f / 255f) : Fade(Slice, 225f / 255f)));
            Draw(NewRect("Edge", button.rect, Vector2.zero, size), Panel((int)size.x, (int)size.y, true), () => Edge);
            return button;
        }

        private static Button Add(Vector2 position, Vector2 size, Sprite sprite, Action click)
        {
            RectTransform rect = NewRect("Button", content, position, size);
            Image image = Draw(rect, sprite);
            Button button = new Button { rect = rect, size = size, image = image, click = click };
            buttons.Add(button);
            return button;
        }

        internal static RectTransform NewRect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image Draw(RectTransform rect, Sprite sprite, Func<Color> color = null)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.material = material;
            if (color != null)
                tints.Add((image, color));
            return image;
        }

        private static void Label(Transform parent, Vector2 position, Vector2 size, float fontSize, Func<Color> color, Func<string> text)
        {
            TextMeshProUGUI label = NewRect("Label", parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            label.SafeSetFont(Frontend.Resources.Fonts.activeFont);
            label.SafeSetFontStyle(Frontend.Resources.Fonts.activeFontStyle);
            label.fontSize = fontSize;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            label.fontMaterial.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            iiMenu.Modules.Classes.OwnedAssets.Track(label.gameObject, label.fontMaterial);

            texts.Add((label, text));
            tints.Add((label, color));
        }

        #region Theme
        internal static void ReadTheme()
        {
            Body = Read(backgroundColor, Color.black);
            Slice = Read(buttonColors[0], Body);
            Pressed = Apart(Read(buttonColors[1], Body), Slice, 1.7f);

            Color outline = Read(OutlineMenuColor ?? buttonColors[1], Pressed);
            Edge = Apart(outline, Slice, 1.7f);
            Rim = Apart(outline, Body, 1.7f);

            TitleText = Apart(Read(textColors[0], Color.white), Body, 3f);
            Color text = Read(textColors[1], Color.white);
            BodyText = Apart(text, Body, 3f);
            SliceText = Apart(text, Slice, 3f);
            PressedText = Apart(Read(textColors[2], Color.white), Pressed, 3f);
        }

        internal static Color Read(ExtGradient gradient, Color hidden) =>
            gradient.transparent ? hidden : Fade(gradient.GetCurrentColor(), 1f);

        internal static Color Fade(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        /// <summary>Pushes a color toward white or black until its contrast ratio with the one behind it is at least this much.</summary>
        internal static Color Apart(Color color, Color behind, float least)
        {
            float back = Luminance(behind);
            Color end = back < 0.18f ? Color.white : Color.black;
            Color result = color;
            for (int i = 1; i <= 10; i++)
            {
                float front = Luminance(result);
                if ((Mathf.Max(front, back) + 0.05f) / (Mathf.Min(front, back) + 0.05f) >= least)
                    break;
                result = Color.Lerp(color, end, i / 10f);
            }
            return result;
        }

        private static float Luminance(Color color)
        {
            color = color.linear;
            return color.r * 0.2126f + color.g * 0.7152f + color.b * 0.0722f;
        }

        private static Color BandColor() => Fade(Body, 120f / 255f);

        private static Color TextOn(Button button) => button.lit ? PressedText : SliceText;

        private static void Paint()
        {
            ReadTheme();
            foreach ((Graphic graphic, Func<Color> color) in tints)
                graphic.FadeColor(color());

            orbImage.color = PressedText;
            line.startColor = line.endColor = Rim;
        }
        #endregion

        #region Sprites
        internal static Sprite Cached(string key, int width, int height, Func<float, float, Color> pixel, bool mipmaps = false)
        {
            if (sprites.TryGetValue(key, out Sprite sprite) && sprite != null)
                return sprite;

            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, mipmaps) { wrapMode = TextureWrapMode.Clamp };
            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = pixel(x + 0.5f, y + 0.5f);

            texture.SetPixels(pixels);
            texture.Apply();
            return sprites[key] = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f));
        }

        private static Sprite Disc() =>
            Cached("disc", 128, 128, (x, y) => new Color(1f, 1f, 1f, Mathf.Clamp01(64f - new Vector2(x - 64f, y - 64f).magnitude)));

        private static Sprite Annulus(float inner, float outer)
        {
            int size = Mathf.CeilToInt(outer * 2f);
            return Cached($"ring{inner}-{outer}", size, size, (x, y) =>
            {
                float radius = new Vector2(x - size / 2f, y - size / 2f).magnitude;
                return new Color(1f, 1f, 1f, Mathf.Clamp01(outer - radius) * Mathf.Clamp01(radius - inner));
            });
        }

        private static Sprite Panel(int width, int height, bool dashes = false) =>
            Cached($"panel{width}x{height}{dashes}", width, height, (x, y) =>
            {
                const float corner = 14f;
                float dx = Mathf.Max(Mathf.Abs(x - width / 2f) - (width / 2f - corner), 0f);
                float dy = Mathf.Max(Mathf.Abs(y - height / 2f) - (height / 2f - corner), 0f);
                float edge = corner - new Vector2(dx, dy).magnitude;
                edge = Mathf.Min(edge, Mathf.Min(Mathf.Min(x, width - x), Mathf.Min(y, height - y)));

                bool dash = edge < 2.5f && (int)((x + y) / 7f) % 2 == 0;
                return new Color(1f, 1f, 1f, dashes && !dash ? 0f : Mathf.Clamp01(edge));
            });

        internal static Sprite Icon(string name) =>
            Cached("icon" + name, 128, 128, (x, y) =>
            {
                int covered = 0;
                for (int i = 0; i < 4; i++)
                    for (int j = 0; j < 4; j++)
                        if (Inside(name, new Vector2((x - 0.375f + i * 0.25f) / 128f - 0.5f, (y - 0.375f + j * 0.25f) / 128f - 0.5f)))
                            covered++;

                return new Color(1f, 1f, 1f, covered / 16f);
            });

        private static bool Inside(string name, Vector2 p)
        {
            bool Circle(float x, float y, float radius) => (p - new Vector2(x, y)).sqrMagnitude <= radius * radius;
            bool Box(float x, float y, float width, float height) => Mathf.Abs(p.x - x) <= width / 2f && Mathf.Abs(p.y - y) <= height / 2f;
            bool Oval(float x, float y, float width, float height) => new Vector2((p.x - x) / width, (p.y - y) / height).sqrMagnitude <= 0.25f;

            switch (name)
            {
                case "players":
                    return Circle(-0.18f, 0.18f, 0.14f) || Circle(0.2f, 0.2f, 0.12f)
                        || Oval(-0.18f, -0.22f, 0.44f, 0.42f) || Oval(0.24f, -0.18f, 0.32f, 0.36f);
                case "room":
                    return Box(0f, 0f, 0.5f, 0.76f) && !Box(0.04f, 0f, 0.3f, 0.64f)
                        || Box(-0.04f, -0.01f, 0.24f, 0.62f) && !Circle(0.02f, -0.02f, 0.035f);
                case "spotify":
                    if (!Circle(0f, 0f, 0.44f))
                        return false;

                    Vector2 below = p - new Vector2(0f, -0.38f);
                    float distance = below.magnitude;
                    bool arc = Mathf.Abs(distance - 0.58f) < 0.04f || Mathf.Abs(distance - 0.44f) < 0.033f || Mathf.Abs(distance - 0.31f) < 0.026f;
                    return !(arc && below.y > 0f && Mathf.Abs(below.x) < below.y * 0.65f);
                case "settings":
                    float angle = Mathf.Atan2(p.y, p.x);
                    float outer = Mathf.Cos(angle * 8f) > 0f ? 0.44f : 0.34f;
                    return p.magnitude <= outer && p.magnitude >= 0.15f;
                case "media":
                    return Oval(-0.25f, -0.28f, 0.28f, 0.22f) || Oval(0.25f, -0.2f, 0.28f, 0.22f)
                        || Mathf.Abs(p.x + 0.14f) <= 0.03f && p.y >= -0.28f && p.y <= 0.28f || Mathf.Abs(p.x - 0.36f) <= 0.03f && p.y >= -0.2f && p.y <= 0.36f
                        || Mathf.Abs(p.x - 0.11f) <= 0.28f && Mathf.Abs(p.y - 0.27f - (p.x - 0.11f) * 0.16f) <= 0.08f;
                case "play":
                    return p.x >= -0.26f && Mathf.Abs(p.y) <= (0.38f - p.x) * 0.6f;
                case "pause":
                    return Box(-0.17f, 0f, 0.18f, 0.7f) || Box(0.17f, 0f, 0.18f, 0.7f);
                case "next":
                    return p.x >= -0.34f && p.x <= 0.2f && Mathf.Abs(p.y) <= (0.24f - p.x) * 0.6f || Box(0.27f, 0f, 0.12f, 0.7f);
                case "close":
                    return Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) <= 0.36f && Mathf.Min(Mathf.Abs(p.x - p.y), Mathf.Abs(p.x + p.y)) <= 0.12f;
                case "fur":
                    return Oval(0f, 0.04f, 0.62f, 0.72f) || Circle(-0.32f, 0.08f, 0.13f) || Circle(0.32f, 0.08f, 0.13f)
                        || Oval(0f, -0.34f, 0.84f, 0.3f);
                case "face":
                    return Oval(0f, -0.04f, 0.44f, 0.4f) && !Circle(-0.09f, 0.03f, 0.05f) && !Circle(0.09f, 0.03f, 0.05f)
                        || Circle(-0.32f, 0.08f, 0.065f) || Circle(0.32f, 0.08f, 0.065f);
                default:
                    return false;
            }
        }
        #endregion
    }
}
