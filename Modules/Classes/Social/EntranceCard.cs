/*
 * ii's Stupid Menu  Modules/Classes/Social/EntranceCard.cs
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
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Categories;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Social
{
    /// <summary>Slides a name card in when a friend joins, with the color, title and sound they picked themselves when they have this on too.</summary>
    public static class EntranceCard
    {
        private const float LoadTime = 2.5f, ShowTime = 3.6f, SlideTime = 0.35f, AgainTime = 300f, Distance = 1.3f;
        private const int MostWaiting = 4, TitleLength = 24;
        private const byte Info = 0;

        public static readonly string[] SoundNames = { "Whoosh", "Gong", "Fanfare", "Bell", "Bass", "Arcade" };

        private struct Look
        {
            public string title;
            public Color32? color;
            public int sound;
        }

        public static bool Everyone, Quiet;

        private static readonly Part part = new Part();
        private static readonly Dictionary<int, Look> looks = new Dictionary<int, Look>();
        private static readonly Dictionary<string, float> shown = new Dictionary<string, float>();
        private static readonly List<(NetPlayer player, float at)> waiting = new List<(NetPlayer, float)>();
        private static Look mine = new Look { title = "" };
        private static bool on, dirty;
        private static float sendAt;

        public static void Enable()
        {
            on = true;
            SocialNet.Enable(SocialNet.Card, part);
            ManagerRegistry.NetworkSystem.OnPlayerJoined += Joined;
        }

        public static void Disable()
        {
            on = false;
            ManagerRegistry.NetworkSystem.OnPlayerJoined -= Joined;
            SocialNet.Disable(SocialNet.Card);
            waiting.Clear();
            looks.Clear();
            Remove();
        }

        private static void Joined(NetPlayer player)
        {
            if (player == null || player.IsLocal || string.IsNullOrEmpty(player.UserId) || !Everyone && !Friends.IsPlayerFriend(player) || waiting.Count >= MostWaiting)
                return;
            // Somebody who keeps leaving and joining gets one card every few minutes
            if (shown.TryGetValue(player.UserId, out float last) && Time.unscaledTime < last + AgainTime)
                return;
            waiting.RemoveAll(entry => entry.player.UserId == player.UserId);
            waiting.Add((player, Time.unscaledTime + LoadTime));
        }

        public static void Update()
        {
            SocialNet.Update();
            if (dirty && Time.unscaledTime >= sendAt)
            {
                dirty = false;
                sendAt = Time.unscaledTime + 1f;
                Send(0);
            }
            if (canvas != null)
                Draw();
            if (canvas != null || waiting.Count == 0 || Time.unscaledTime < waiting[0].at)
                return;

            NetPlayer player = waiting[0].player;
            waiting.RemoveAt(0);
            bool known = looks.TryGetValue(player.ActorNumber, out Look look);
            if (!player.InRoom() || !Friends.IsPlayerFriend(player) && !(Everyone && known))
                return;
            if (shown.Count > 200)
                shown.Clear();
            shown[player.UserId] = Time.unscaledTime;
            VRRig rig = Players.GetVRRigFromPlayer(player);
            Show(Players.CleanPlayerName(player.NickName, 16), known && look.title.Length > 0 ? look.title : Friends.IsPlayerFriend(player) ? "Your friend" : "Joined the room", known && look.color.HasValue ? look.color.Value : (Color32)(rig != null ? rig.playerColor : Color.gray), rig != null ? rig.playerColor : Color.gray, known ? look.sound : 0);
        }

        #region Settings

        public static void Preview()
        {
            if (!ToyPlayer.Ready)
                return;
            ToyPlayer.TurnOn("Entrance Card");
            Color color = References.LocalRig.playerColor;
            Show(SocialNet.InRoom ? SocialNet.NameOf(SocialNet.Me) : Players.CleanPlayerName(References.LocalRig.GetName(), 16), mine.title.Length > 0 ? mine.title : "Your friend", mine.color ?? color, color, mine.sound);
        }

        public static void SetSound(int sound)
        {
            mine.sound = sound;
            dirty = true;
        }

        public static Module TitleSetting()
        {
            Module button = new Module { name = "Change Entrance Title", isTogglable = false, isSetting = true, value = "", toolTip = "Changes the line below your name on your Entrance Card.", legal = true };
            void Apply()
            {
                mine.title = SocialText.Clean(button.value as string, TitleLength);
                button.displayName = $"{button.name} {Strings.Bracket("green", mine.title.Length > 0 ? mine.title : "None")}";
                dirty = true;
            }
            button.onValueChanged = Apply;
            button.displayName = $"{button.name} {Strings.Bracket("green", "None")}";
            button.method = () => Prompt("What should your title be? Others see it when you join.", mine.title, ("Done", () =>
            {
                button.value = SocialText.Clean(keyboardInput, TitleLength);
                Apply();
                Backend.Preferences.SaveButton(button);
            }), ("Cancel", null));
            return button;
        }

        public static Module ColorSetting()
        {
            Module button = new Module { name = "Change Entrance Color", isTogglable = false, isSetting = true, value = "", toolTip = "Changes the color of your Entrance Card. It is your player color until you pick one.", legal = true };
            void Apply()
            {
                mine.color = ColorUtility.TryParseHtmlString("#" + button.value, out Color color) ? (Color32)color : (Color32?)null;
                button.displayName = $"{button.name} {(mine.color.HasValue ? Strings.Bracket("#" + button.value, "Color") : Strings.Bracket("green", "Player"))}";
                dirty = true;
            }
            void Save()
            {
                Apply();
                Backend.Preferences.SaveButton(button);
            }
            button.onValueChanged = Apply;
            button.displayName = $"{button.name} {Strings.Bracket("green", "Player")}";
            button.method = () => Prompt("Pick the color of your card.", mine.color ?? (References.LocalRig != null ? (Color32)References.LocalRig.playerColor : new Color32(255, 128, 0, 255)), color => button.value = ColorUtility.ToHtmlStringRGB(color), ("Done", Save), ("Player Color", () =>
            {
                button.value = "";
                Save();
            }));
            return button;
        }

        #endregion

        private static void Send(int target) => SocialNet.Send(SocialNet.Card, target, Info, packet =>
        {
            SocialText.Write(packet, mine.title, TitleLength);
            Color32 color = mine.color ?? default;
            packet.Write(mine.color.HasValue);
            packet.Write(color.r);
            packet.Write(color.g);
            packet.Write(color.b);
            packet.Write((byte)mine.sound);
        });

        private sealed class Part : ISocialPart
        {
            public void Joined(int actor) => Send(actor);
            public void Left(int actor) => looks.Remove(actor);

            public void NewRoom()
            {
                looks.Clear();
                waiting.Clear();
            }

            public void Receive(int sender, byte kind, BinaryReader packet)
            {
                if (kind != Info)
                    return;
                string title = SocialText.Read(packet, TitleLength);
                bool colored = packet.ReadByte() == 1;
                Color32 color = new Color32(packet.ReadByte(), packet.ReadByte(), packet.ReadByte(), 255);
                int sound = packet.ReadByte();
                looks[sender] = new Look { title = title, color = colored ? color : (Color32?)null, sound = sound < SoundNames.Length ? sound : 0 };
            }
        }

        #region Card

        private const float Wide = 860f, Tall = 190f;
        private static GameObject canvas;
        private static RectTransform card;
        private static CanvasGroup fade;
        private static Material paint;
        private static Quaternion facing;
        private static float since;

        private static void Show(string name, string title, Color32 color, Color fur, int sound)
        {
            Remove();
            since = Time.unscaledTime;
            bool vr = XRSettings.isDeviceActive;
            canvas = new GameObject("iiMenu_EntranceCard");
            Canvas made = canvas.AddComponent<Canvas>();
            made.renderMode = vr ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay;
            made.sortingOrder = 5;
            canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1120f, 760f);
            LightingOverlay.Track(canvas);
            fade = canvas.AddComponent<CanvasGroup>();
            paint = new Material(GameObj.FindShader("UI/Default"));
            paint.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);

            card = Visual.TabRect(canvas.transform, "Card", 0f, 0f, Wide, Tall);
            card.anchorMin = card.anchorMax = card.pivot = Vector2.one * 0.5f;
            Color accent = color, deep = Color.Lerp(accent, Color.black, 0.45f);
            Color back = ToyPlayer.PanelColor;
            accent.a = deep.a = 1f;
            back.a = 0.96f;
            Plate(0f, 22f, Wide - 30f, 138f, deep);
            Plate(8f, 14f, Wide - 62f, 132f, back);
            Plate(0f, 6f, 196f, 148f, accent);
            Plate(Wide - 64f, 14f, 16f, 132f, accent);
            Plate(210f, 106f, 430f, 4f, accent);

            RawImage picture = Visual.TabRect(card, "Picture", 48f, 20f, 120f, 120f).gameObject.AddComponent<RawImage>();
            picture.texture = Libraries.Core.Assets.LoadServerTexture("Images/Mods/Visuals/furmat.png");
            picture.color = fur;
            picture.material = paint;
            picture.raycastTarget = false;

            Line(220f, 20f, 560f, 84f, 74f, name, ToyPlayer.TextColor);
            Line(216f, 112f, 560f, 32f, 28f, title, ToyPlayer.TextColor);
            facing = ToyPlayer.Camera.rotation;
            Draw();

            if (Quiet)
                return;
            GameObject asked = canvas;
            Libraries.Core.Assets.LoadServerSound($"Audio/Mods/Social/{SoundNames[sound].ToLowerInvariant()}.ogg", clip =>
            {
                if (clip != null && on && asked != null && asked == canvas && Time.unscaledTime < since + 1f)
                    Sounds.Play2DAudio(clip, 0.45f);
            });
        }

        private static void Plate(float x, float y, float width, float height, Color color)
        {
            SlantedImage plate = Visual.TabRect(card, "Plate", x, y, width, height).gameObject.AddComponent<SlantedImage>();
            plate.slantLeft = plate.slantRight = height * 0.2f;
            plate.color = color;
            plate.material = paint;
            plate.raycastTarget = false;
        }

        private static void Line(float x, float y, float width, float height, float size, string text, Color color)
        {
            TextMeshProUGUI label = Visual.TabText(card, x, y, width, height, size, TextAlignmentOptions.MidlineLeft);
            label.enableAutoSizing = true;
            label.fontSizeMin = size * 0.4f;
            label.fontSizeMax = size;
            label.raycastTarget = false;
            label.color = color;
            Visual.TabWrite(label, text, false);
        }

        private static void Draw()
        {
            float time = Time.unscaledTime - since;
            if (time >= ShowTime || !ToyPlayer.Ready)
            {
                Remove();
                return;
            }
            float into = Mathf.Clamp01(time / SlideTime), away = Mathf.Clamp01((time - ShowTime + SlideTime) / SlideTime);
            float slide = 1f - Mathf.Pow(1f - into, 3f), leave = away * away;
            card.anchoredPosition = new Vector2(Mathf.Lerp(-900f, 0f, slide) + leave * 900f + Mathf.Max(0f, time - SlideTime) * 6f, -190f);
            fade.alpha = Mathf.Min(slide, 1f - leave);

            Transform view = ToyPlayer.Camera;
            if (canvas.GetComponent<Canvas>() is Canvas shown && shown.renderMode != RenderMode.WorldSpace)
            {
                shown.scaleFactor = Screen.height / 820f;
                return;
            }
            facing = Quaternion.Slerp(facing, view.rotation, 1f - Mathf.Exp(-9f * Time.deltaTime));
            float scale = ToyPlayer.Scale;
            canvas.transform.SetPositionAndRotation(view.position + facing * Vector3.forward * (Distance * scale), facing);
            canvas.transform.localScale = Vector3.one * (Distance * 0.00095f * scale);
        }

        private static void Remove()
        {
            if (canvas != null)
                Object.Destroy(canvas);
            if (paint != null)
                Object.Destroy(paint);
            canvas = null;
            paint = null;
        }

        #endregion
    }
}
