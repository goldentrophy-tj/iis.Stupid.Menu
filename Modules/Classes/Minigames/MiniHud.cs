/*
 * ii's Stupid Menu  Modules/Classes/Minigames/MiniHud.cs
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
using iiMenu.Modules.Classes.Minigames.Party;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Extensions;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Minigames
{
    /// <summary>What you see of a round in front of you: the time, your health, messages, and the scoreboard while you are not playing.</summary>
    public sealed class MiniHud
    {
        public static float Size = 1f;
        private const float Distance = 1.3f, FeedTime = 5f;
        private static readonly Color32 green = new Color32(104, 214, 110, 255), blue = new Color32(86, 176, 255, 255), gold = new Color32(255, 208, 84, 255);

        private readonly GameObject root;
        private readonly Canvas canvas;
        private readonly Material shapePaint;
        private readonly TextMeshProUGUI title, status, shout, feed, health, board;
        private readonly Image bar, shieldBar;
        private readonly GameObject vitals, boardBox, shoutBox, feedBox;
        private readonly List<(string text, float until)> lines = new List<(string, float)>();
        private readonly List<Image> boxes = new List<Image>();
        private readonly List<TextMeshProUGUI> labels = new List<TextMeshProUGUI>();
        private readonly StringBuilder text = new StringBuilder();
        private readonly MeshRenderer cover;
        private readonly Material coverPaint;
        private Quaternion facing;
        private bool moving;
        private float refreshAt, hurt;

        public MiniHud()
        {
            bool vr = XRSettings.isDeviceActive;
            root = new GameObject("iiMenu_MinigameHud");
            root.transform.SetParent(ToyWorld.Root, false);
            canvas = root.AddComponent<Canvas>();
            canvas.renderMode = vr ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 4;
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(1120f, 760f);
            LightingOverlay.Track(root);
            shapePaint = new Material(GameObj.FindShader("UI/Default"));
            shapePaint.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);

            title = Label(Box(root.transform, 0f, 318f, 420f, 44f), 0f, 0f, 400f, 38f, 27f, TextAlignmentOptions.Center);
            status = Label(Box(root.transform, 0f, 272f, 560f, 42f), 0f, 0f, 540f, 36f, 25f, TextAlignmentOptions.Center);
            shoutBox = Box(root.transform, 0f, 110f, 820f, 110f).gameObject;
            shout = Label(shoutBox.transform, 0f, 0f, 790f, 100f, 54f, TextAlignmentOptions.Center);
            feedBox = Box(root.transform, -385f, 190f, 330f, 120f).gameObject;
            feed = Label(feedBox.transform, 0f, 0f, 310f, 110f, 20f, TextAlignmentOptions.TopLeft);

            vitals = Box(root.transform, 0f, -300f, 420f, 62f).gameObject;
            shieldBar = Bar(vitals.transform, 17f, blue);
            bar = Bar(vitals.transform, -9f, green);
            health = Label(vitals.transform, 0f, -9f, 380f, 26f, 20f, TextAlignmentOptions.Center);

            boardBox = Box(root.transform, 0f, -130f, 560f, 330f).gameObject;
            board = Label(boardBox.transform, 0f, 0f, 520f, 310f, 24f, TextAlignmentOptions.TopLeft);

            coverPaint = ToyKit.Blended(null, false);
            coverPaint.renderQueue = 4000;
            coverPaint.SetFloat("_ZTest", 8f);
            cover = ToyKit.Quad("iiMenu_MinigameCover", ToyPlayer.Camera, coverPaint);
            cover.transform.localPosition = Vector3.forward * 0.5f;
            cover.transform.localScale = new Vector3(8f, 8f, 1f);
            cover.gameObject.SetActive(false);
            facing = ToyPlayer.Camera.rotation;
        }

        private static RectTransform Child(Transform parent, float x, float y, float width, float height)
        {
            RectTransform child = new GameObject("Part").AddComponent<RectTransform>();
            child.SetParent(parent, false);
            child.sizeDelta = new Vector2(width, height);
            child.anchoredPosition = new Vector2(x, y);
            return child;
        }

        private Transform Box(Transform parent, float x, float y, float width, float height)
        {
            RectTransform child = Child(parent, x, y, width, height);
            Image image = child.gameObject.AddComponent<Image>();
            image.sprite = ToyKit.Rounded;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 8f;
            image.raycastTarget = false;
            boxes.Add(image);
            image.material = shapePaint;
            return child;
        }

        private Image Bar(Transform parent, float y, Color32 color)
        {
            Image image = Child(parent, 0f, y, 400f, y > 0f ? 12f : 30f).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            image.material = shapePaint;
            image.rectTransform.pivot = new Vector2(0f, 0.5f);
            image.rectTransform.anchoredPosition = new Vector2(-200f, y);
            return image;
        }

        private TextMeshProUGUI Label(Transform parent, float x, float y, float width, float height, float size, TextAlignmentOptions align)
        {
            TextMeshProUGUI label = Child(parent, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            label.raycastTarget = false;
            label.alignment = align;
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = size * 0.5f;
            label.enableAutoSizing = true;
            label.richText = true;
            label.isOverlay = true;
            ToyPlayer.StyleText(label, "");
            label.color = ToyPlayer.TextColor;
            labels.Add(label);
            return label;
        }

        public void Say(string line)
        {
            if (string.IsNullOrEmpty(line))
                return;
            lines.Add((line, Time.unscaledTime + FeedTime));
            if (lines.Count > 4)
                lines.RemoveAt(0);
            refreshAt = 0f;
        }

        public void Hurt() => hurt = 1f;

        public void Update(MiniMatch match, bool blind)
        {
            hurt = Mathf.MoveTowards(hurt, 0f, Time.deltaTime * 3f);
            bool covered = blind || hurt > 0f;
            if (cover.gameObject.activeSelf != covered)
                cover.gameObject.SetActive(covered);
            if (covered)
                coverPaint.color = blind ? Color.black : new Color(0.75f, 0.05f, 0.05f, hurt * 0.3f);

            bool show = Frontend.Settings.menu == null;
            if (canvas.enabled != show)
                canvas.enabled = show;
            if (!show)
                return;
            Place();
            if (Time.unscaledTime < refreshAt)
                return;
            refreshAt = Time.unscaledTime + 0.1f;
            Refresh(match);
        }

        private static void Set(TMP_Text label, string content) => ToyPlayer.StyleText(label, content);

        private static void Show(GameObject part, bool shown)
        {
            if (part.activeSelf != shown)
                part.SetActive(shown);
        }

        public static string Clock(float seconds)
        {
            int whole = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            return $"{whole / 60}:{whole % 60:00}";
        }

        private void Refresh(MiniMatch match)
        {
            Color back = ToyPlayer.PanelColor;
            back.a = 0.8f;
            foreach (Image box in boxes)
                box.color = back;
            foreach (TextMeshProUGUI label in labels)
                label.color = ToyPlayer.TextColor;

            MiniPlayer me = match.Mine;
            MiniMode mode = match.Mode;
            bool playing = match.Phase == MiniPhase.Playing;
            string round = match.Rounds > 1 ? $"  Round {match.Round} of {match.Rounds}" : "";
            Set(title, $"{mode.Name}{round}{(playing ? "  " + Clock(match.Left) : "")}");

            string line = playing ? mode.Status(me) : match.Phase == MiniPhase.Countdown ? "Get ready" : "";
            Show(status.transform.parent.gameObject, !string.IsNullOrEmpty(line));
            Set(status, line ?? "");

            string big;
            float size = 54f;
            switch (match.Phase)
            {
                case MiniPhase.Countdown:
                    bool counting = match.Left <= 3f;
                    big = counting ? Mathf.CeilToInt(match.Left).ToString() : mode.Rules;
                    size = counting ? 90f : 32f;
                    break;
                case MiniPhase.RoundOver:
                    big = mode.Result ?? (match.Winner == 0 ? "Nobody wins this round" : $"{Name(match.Winner)} {(match.Winner == match.world.Me ? "win" : "wins")} the round");
                    break;
                case MiniPhase.Finished:
                    big = (match.Rounds == 1 || mode is MiniDefuse) && mode.Result is string result ? result : match.Winner == 0 ? "No winner this time" : match.Winner == match.world.Me ? "You win" : $"{Name(match.Winner)} wins";
                    break;
                default:
                    big = mode.Shout(me);
                    if (big == null && me != null && me.playing && !me.alive)
                    {
                        big = me.back > 0f ? $"Back in {Mathf.CeilToInt(me.back)}" : match.Clock < 1f ? null : "You are out";
                        size = 34f;
                    }
                    break;
            }
            Show(shoutBox, !string.IsNullOrEmpty(big));
            shout.fontSizeMax = size;
            shout.color = match.Phase >= MiniPhase.RoundOver ? (Color)gold : ToyPlayer.TextColor;
            Set(shout, big ?? "");

            while (lines.Count > 0 && Time.unscaledTime > lines[0].until)
                lines.RemoveAt(0);
            Show(feedBox, lines.Count > 0);
            if (lines.Count > 0)
                Set(feed, string.Join("\n", lines.Select(entry => entry.text)));

            bool fights = me != null && me.In && playing && (me.weapon != MiniArms.None || me.health < 99.5f || me.shield > 0f || match.Arena != null && match.Arena.pickups.Count > 0);
            Show(vitals, fights);
            if (fights)
            {
                float full = Mathf.Max(100f, me.health);
                bar.rectTransform.sizeDelta = new Vector2(400f * Mathf.Clamp01(me.health / full), 30f);
                shieldBar.rectTransform.sizeDelta = new Vector2(400f * Mathf.Clamp01(me.shield / 100f), 12f);
                Set(health, me.shield > 0f ? $"{Mathf.CeilToInt(me.health)} + {Mathf.CeilToInt(me.shield)}" : Mathf.CeilToInt(me.health).ToString());
            }

            bool scores = match.Phase >= MiniPhase.RoundOver || playing && (me == null || !me.In && me.back <= 0f);
            Show(boardBox, scores);
            if (scores)
                Set(board, Board(match, 9));
        }

        public static string Name(int actor)
        {
            if (actor == MiniNet.Me)
                return "You";
            string name = MiniNet.NameOf(actor);
            return name.Length > 16 ? name.Substring(0, 16) : name;
        }

        /// <summary>The best players, one on each line.</summary>
        private string Board(MiniMatch match, int most)
        {
            text.Clear();
            int place = 0;
            bool total = match.Phase == MiniPhase.Finished && match.Rounds > 1;
            foreach (MiniPlayer player in match.Roster.Where(player => player.playing).OrderByDescending(player => total ? player.score : 0).ThenByDescending(player => player.points).ThenByDescending(player => player.alive))
            {
                if (++place > most)
                    break;
                bool mine = player.actor == match.world.Me;
                text.Append(mine ? "<color=#FFD054>" : player.alive || match.Phase != MiniPhase.Playing ? "" : "<color=#8A93A5>").Append(place).Append(". ").Append(Name(player.actor));
                if (player.modded)
                    text.Append(" (mods)");
                text.Append("<pos=62%>").Append(total ? $"{player.score} won" : match.Mode.Points(player));
                if (match.Rounds > 1 && !total)
                    text.Append("<pos=84%>").Append(player.score).Append(" won");
                text.Append(mine || !player.alive && match.Phase == MiniPhase.Playing ? "</color>\n" : "\n");
            }
            return text.ToString();
        }

        private void Place()
        {
            Transform camera = ToyPlayer.Camera, place = root.transform;
            if (canvas.renderMode != RenderMode.WorldSpace)
            {
                canvas.scaleFactor = Screen.height / 820f * Size;
                return;
            }
            Vector3 angles = camera.eulerAngles;
            Quaternion target = Quaternion.Euler(Mathf.Clamp(Mathf.DeltaAngle(0f, angles.x), -60f, 60f), angles.y, 0f);
            float off = Quaternion.Angle(facing, target);
            if (off > 60f)
                facing = target;
            moving = off > 15f || moving && off > 1.5f;
            if (moving)
                facing = Quaternion.Slerp(facing, target, 1f - Mathf.Exp(-6f * Time.deltaTime));
            float scale = ToyPlayer.Scale;
            place.SetPositionAndRotation(camera.position + facing * Vector3.forward * (Distance * scale), facing);
            place.localScale = Vector3.one * (Distance * 0.00095f * Size * scale);
        }

        public void Remove()
        {
            foreach (Object asset in new Object[] { root, shapePaint, coverPaint, cover != null ? cover.gameObject : null })
                if (asset != null)
                    Object.Destroy(asset);
        }
    }
}
