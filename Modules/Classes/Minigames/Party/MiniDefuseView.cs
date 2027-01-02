/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/MiniDefuseView.cs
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

namespace iiMenu.Modules.Classes
{
    public sealed class DefuseView : PartyView
    {
        private const float Wide = 1200f, High = 860f;

        private static readonly Color32 ink = new Color32(34, 38, 48, 255), paper = new Color32(246, 240, 224, 255), line = new Color32(206, 196, 172, 255), case1 = new Color32(66, 72, 86, 255), plateColor = new Color32(44, 48, 58, 255), key = new Color32(92, 100, 118, 255), lit = new Color32(74, 210, 112, 255), off = new Color32(36, 38, 46, 255), white = new Color32(244, 246, 250, 255), amber = new Color32(255, 178, 46, 255), blue = new Color32(70, 138, 255, 255), red = new Color32(240, 66, 58, 255);
        public static readonly Color32[] Colors = { red, new Color32(58, 112, 226, 255), new Color32(246, 206, 62, 255), new Color32(66, 176, 88, 255), new Color32(240, 240, 240, 255), new Color32(24, 24, 28, 255) };

        private readonly MiniDefuse mode;
        private readonly List<Action> refresh = new List<Action>(), blink = new List<Action>();
        private GameObject body;
        private ToyPanel front;
        private PartyPanel manual;
        private PartyBomb bomb;
        private PartyManual book;
        private TextMeshProUGUI clock;
        private GameObject[] pages;
        private int shown = -1, booms, page;
        private float clockAt;

        public DefuseView(MiniDefuse mode) => this.mode = mode;

        protected override void Build()
        {
            ToyKit.Warm("explosion");
            booms = mode.Boom;
            body = MakeBody(root);
            body.transform.localPosition = MiniDefuse.BombAt;
        }

        public static GameObject MakeBody(Transform parent)
        {
            Color32 steel = new Color32(120, 128, 144, 255), red = new Color32(196, 56, 50, 255), band = new Color32(36, 40, 50, 255);
            ToyMesh mesh = new ToyMesh()
                .Box(new Vector3(0f, 0f, 0.1f), new Vector3(1.1f, 0.8f, 0.17f), case1)
                .Box(new Vector3(0f, 0.43f, 0.1f), new Vector3(0.5f, 0.05f, 0.05f), steel)
                .Box(new Vector3(-0.23f, 0.41f, 0.1f), new Vector3(0.04f, 0.08f, 0.05f), steel)
                .Box(new Vector3(0.23f, 0.41f, 0.1f), new Vector3(0.04f, 0.08f, 0.05f), steel);
            for (int i = 0; i < 4; i++)
            {
                float y = -0.28f + i * 0.185f;
                mesh.Tube(new Vector3(-0.5f, y, 0.27f), new Vector3(0.5f, y, 0.27f), 0.085f, 0.085f, red, 14).Tube(new Vector3(-0.53f, y, 0.27f), new Vector3(-0.5f, y, 0.27f), 0.06f, 0.06f, steel, 12).Tube(new Vector3(0.5f, y, 0.27f), new Vector3(0.53f, y, 0.27f), 0.06f, 0.06f, steel, 12);
            }
            mesh.Box(new Vector3(-0.28f, 0f, 0.27f), new Vector3(0.07f, 0.78f, 0.19f), band).Box(new Vector3(0.28f, 0f, 0.27f), new Vector3(0.07f, 0.78f, 0.19f), band);
            return mesh.Make("Bomb", parent);
        }

        protected override void Update()
        {
            if (mode.Boom != booms)
            {
                booms = mode.Boom;
                body.SetActive(false);
                ToyWorld.Flames(match.Origin + MiniDefuse.BombAt, 4f, false, null);
            }
            PartyBomb box = Playing ? mode.Box : null;
            if (box != bomb)
            {
                front?.Remove();
                front = null;
                bomb = box;
                shown = -1;
                if (bomb != null)
                {
                    refresh.Clear();
                    blink.Clear();
                    front = Front(bomb, mode.StateOf, mode.Solved, mode.Use, body.transform, refresh, blink, out clock);
                }
            }
            if (front != null)
            {
                front.Update();
                if (Mouse(out Ray ray, out _, out bool pressed) && pressed)
                    front.Click(ray);
                if (shown != mode.Shown)
                {
                    shown = mode.Shown;
                    foreach (Action action in refresh)
                        action();
                }
                foreach (Action action in blink)
                    action();
                if (Time.unscaledTime > clockAt)
                {
                    clockAt = Time.unscaledTime + 0.2f;
                    ToyPlayer.StyleText(clock, MiniHud.Clock(match.Left));
                    clock.color = match.Left < 30f ? red : amber;
                }
            }

            PartyManual read = Playing ? mode.Book : null;
            if (read != book)
            {
                manual?.Remove();
                manual = null;
                book = read;
                if (book != null)
                {
                    manual = new PartyPanel("Manual", root, new Vector2(900f, 760f), 0.56f, 0.12f, 12f);
                    pages = MakeManual(manual.panel, book, Turn);
                    Turn(page);
                }
            }
            manual?.Update(true);
        }

        private void Turn(int to)
        {
            page = to;
            for (int i = 0; i < pages.Length; i++)
                pages[i].SetActive(i == page);
        }

        protected override void Clean()
        {
            front?.Remove();
            manual?.Remove();
        }

        #region Bomb
        /// <summary>The front of the bomb. refresh shows what changed on it and blink runs every frame.</summary>
        public static ToyPanel Front(PartyBomb bomb, Func<int, int> stateOf, Func<int, bool> solved, Action<int, int> use, Transform parent, List<Action> refresh, List<Action> blink, out TextMeshProUGUI clock)
        {
            ToyPanel panel = new ToyPanel("Front", parent, new Vector2(Wide, High), 1.08f);
            panel.Box(panel.root, new Rect(0f, 0f, Wide, High), case1, 30f);
            panel.Box(panel.root, new Rect(24f, 18f, 320f, 84f), off, 16f);
            clock = panel.Text(panel.root, new Rect(40f, 18f, 288f, 84f), "", 66f, color: amber);
            panel.Box(panel.root, new Rect(820f, 24f, 356f, 72f), new Color32(212, 200, 160, 255), 10f);
            panel.Text(panel.root, new Rect(834f, 24f, 328f, 72f), "Plate " + bomb.plate, 44f, color: ink);
            bool big = bomb.parts.Length <= 4;
            int columns = bomb.parts.Length == 3 ? 3 : big ? 2 : 3, rows = (bomb.parts.Length + columns - 1) / columns;
            float width = (Wide - 24f) / columns, height = (High - 130f) / 2f;
            for (int i = 0; i < bomb.parts.Length; i++)
            {
                int index = i;
                PartyBomb.Part part = bomb.parts[i];
                Transform page = panel.Page("Part");
                float left = 12f + i % columns * width + (width - 380f) * 0.5f, top = 118f + i / columns * height + (rows == 1 ? height * 0.5f : 0f);
                panel.Box(page, new Rect(left, top, 380f, 352f), plateColor, 22f);
                Image lamp = panel.Box(page, new Rect(left + 338f, top + 12f, 28f, 28f), off, 14f);
                refresh.Add(() => lamp.color = solved(index) ? lit : off);
                Action<int> press = control => use(index, control);
                Func<int> state = () => stateOf(index);
                switch (part.kind)
                {
                    case BombPart.Cables: Cables(panel, page, part, left, top, press, state, refresh); break;
                    case BombPart.Runes: Runes(panel, page, part, left, top, press, state, refresh); break;
                    case BombPart.Pump: Pump(panel, page, part, left, top, press, state, refresh); break;
                    case BombPart.Levers: Levers(panel, page, part, left, top, press, state, refresh); break;
                    case BombPart.Signal: Signal(panel, page, part, left, top, press, state, refresh, blink); break;
                    default: Crates(panel, page, part, left, top, press, state, refresh); break;
                }
            }
            return panel;
        }

        private static void Cables(ToyPanel panel, Transform page, PartyBomb.Part part, float left, float top, Action<int> press, Func<int> state, List<Action> refresh)
        {
            for (int i = 0; i < PartyBomb.Cables; i++)
            {
                int cable = i;
                float y = top + 54f + i * 58f;
                Color32 color = Colors[part.face[i] & 7];
                panel.Box(page, new Rect(left + 18f, y + 4f, 30f, 36f), key, 6f);
                panel.Box(page, new Rect(left + 332f, y + 4f, 30f, 36f), key, 6f);
                panel.Box(page, new Rect(left + 40f, y + 9f, 300f, 26f), new Color32(150, 156, 170, 255), 12f);
                panel.Button(page, new Rect(left + 42f, y + 11f, 296f, 22f), "", () => press(cable), color: color);
                if ((part.face[i] & 8) != 0)
                    for (int n = 0; n < 9; n++)
                        panel.Box(page, new Rect(left + 64f + n * 30f, y + 11f, 10f, 22f), (part.face[i] & 7) == 4 ? ink : white, 0.5f);
                Image cut = panel.Box(page, new Rect(left + 166f, y, 48f, 44f), plateColor, 2f, 14f);
                refresh.Add(() => cut.gameObject.SetActive((state() & 1 << cable) != 0));
            }
        }

        private static void Lit(ToyPanel panel, Transform page, Rect area, Action press, Func<bool> on, List<Action> refresh, out Transform inside, out Image back)
        {
            TextMeshProUGUI label = panel.Button(page, area, "", press, color: key);
            Image image = back = label.transform.parent.GetComponent<Image>();
            inside = image.transform;
            refresh.Add(() => image.color = on() ? lit : key);
        }

        private static void Runes(ToyPanel panel, Transform page, PartyBomb.Part part, float left, float top, Action<int> press, Func<int> state, List<Action> refresh)
        {
            panel.Box(page, new Rect(left + 24f, top + 12f, 150f, 30f), part.face[4] == 0 ? amber : blue, 15f);
            for (int i = 0; i < 4; i++)
            {
                int button = i;
                Lit(panel, page, new Rect(left + 38f + i % 2 * 156f, top + 54f + i / 2 * 146f, 146f, 138f), () => press(button), () => (state() & 1 << button) != 0, refresh, out Transform inside, out _);
                Rune(panel, inside, new Rect(23f, 19f, 100f, 100f), part.face[i], white);
            }
        }

        private static void Pump(ToyPanel panel, Transform page, PartyBomb.Part part, float left, float top, Action<int> press, Func<int> state, List<Action> refresh)
        {
            panel.Box(page, new Rect(left + 90f, top + 48f, 200f, 200f), key, 100f);
            TextMeshProUGUI label = panel.Button(page, new Rect(left + 102f, top + 60f, 176f, 176f), PartyBomb.Labels[part.face[1]], () => press(0), height: 52f, color: Colors[part.face[0]]);
            ((RectTransform)label.transform.parent).GetComponent<Image>().pixelsPerUnitMultiplier = 1f;
            label.color = part.face[0] == 2 || part.face[0] == 4 ? (Color)ink : Color.white;
            for (int i = 0; i < PartyBomb.MostPumps; i++)
            {
                int dot = i;
                Image image = panel.Box(page, new Rect(left + 30f + i * 37f, top + 258f, 24f, 16f), off, 6f);
                refresh.Add(() => image.color = state() > dot ? amber : off);
            }
            panel.Button(page, new Rect(left + 90f, top + 286f, 200f, 52f), "Lock", () => press(1), height: 30f, color: key);
        }

        private static void Levers(ToyPanel panel, Transform page, PartyBomb.Part part, float left, float top, Action<int> press, Func<int> state, List<Action> refresh)
        {
            Gauge(panel, page, new Rect(left + 115f, top + 14f, 150f, 150f), part.face[0]);
            for (int i = 0; i < PartyBomb.Switches; i++)
            {
                int lever = i;
                float x = left + 20f + i * 70f;
                panel.Button(page, new Rect(x, top + 174f, 60f, 104f), "", () => press(lever), color: off);
                Image knob = panel.Box(page, new Rect(x + 6f, top + 180f, 48f, 46f), white, 10f);
                refresh.Add(() =>
                {
                    bool up = (state() & 1 << lever) != 0;
                    knob.rectTransform.anchoredPosition = new Vector2(x + 30f, -(top + (up ? 203f : 249f)));
                    knob.color = up ? amber : key;
                });
            }
            panel.Button(page, new Rect(left + 90f, top + 288f, 200f, 52f), "Pull", () => press(PartyBomb.Switches), height: 30f, color: key);
        }

        private static void Signal(ToyPanel panel, Transform page, PartyBomb.Part part, float left, float top, Action<int> press, Func<int> state, List<Action> refresh, List<Action> blink)
        {
            Image lamp = panel.Box(page, new Rect(left + 145f, top + 20f, 90f, 90f), off, 45f);
            blink.Add(() =>
            {
                // Red first, then blue, then a longer pause
                float beat = Time.unscaledTime / 0.55f % (part.face[0] + part.face[1] + 4.5f);
                int flash = (int)beat;
                bool first = flash < part.face[0], second = beat >= part.face[0] + 1f && beat < part.face[0] + 1f + part.face[1];
                lamp.color = beat - flash < 0.55f ? first ? red : second ? blue : off : off;
            });
            for (int i = 0; i < 9; i++)
            {
                int channel = i;
                Lit(panel, page, new Rect(left + 24f + i % 5 * 68f + (i > 4 ? 34f : 0f), top + 126f + i / 5 * 72f, 60f, 62f), () => press(channel), () => state() == channel + 1, refresh, out Transform inside, out _);
                panel.Text(inside, new Rect(0f, 0f, 60f, 62f), (i + 1).ToString(), 36f, color: white);
            }
            panel.Button(page, new Rect(left + 90f, top + 284f, 200f, 52f), "Set", () => press(9), height: 30f, color: key);
        }

        private static void Crates(ToyPanel panel, Transform page, PartyBomb.Part part, float left, float top, Action<int> press, Func<int> state, List<Action> refresh)
        {
            for (int i = 0; i < 4; i++)
            {
                int button = i;
                Lit(panel, page, new Rect(left + 24f, top + 52f + i * 72f, 332f, 62f), () => press(button), () => (state() & 1 << button) != 0, refresh, out Transform inside, out _);
                panel.Text(inside, new Rect(10f, 0f, 312f, 62f), PartyBomb.Cargo[part.face[i]], 38f, color: white);
            }
        }

        private static void Gauge(ToyPanel panel, Transform page, Rect area, int needle)
        {
            float size = area.width;
            panel.Box(page, area, paper, size * 0.5f);
            for (int i = 0; i < PartyBomb.Needles; i++)
            {
                float angle = i * 45f * Mathf.Deg2Rad;
                Vector2 at = area.center + new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * (size * 0.41f);
                panel.Box(page, new Rect(at.x - size * 0.045f, at.y - size * 0.015f, size * 0.09f, size * 0.03f), ink, 1f, 90f - i * 45f);
            }
            float way = needle * 45f * Mathf.Deg2Rad;
            Stroke(panel, page, area.center, area.center + new Vector2(Mathf.Sin(way), -Mathf.Cos(way)) * (size * 0.33f), size * 0.055f, red);
            panel.Box(page, new Rect(area.center.x - size * 0.07f, area.center.y - size * 0.07f, size * 0.14f, size * 0.14f), ink, size * 0.07f);
        }
        #endregion

        #region Runes
        private static void Stroke(ToyPanel panel, Transform page, Vector2 from, Vector2 to, float thick, Color color)
        {
            Vector2 way = to - from, middle = (from + to) * 0.5f;
            float length = way.magnitude + thick;
            panel.Box(page, new Rect(middle.x - length * 0.5f, middle.y - thick * 0.5f, length, thick), color, thick * 0.5f, -Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
        }

        // Each is a few lines from point to point on a grid of 5 by 5, top left first. Two equal points make a dot.
        private static readonly string[] shapes =
        {
            "04 20,20 44,44 04,23 23", "00 40,40 04,04 44", "00 40,40 44,44 04,04 00,22 22", "20 24,20 02,20 42,13 33", "00 40,40 04,04 44,44 00", "20 24,00 02,02 42,42 40", "02 20,20 42,42 44,44 04,04 02",
            "00 22,22 04,04 00,22 40,40 44,44 22", "10 14,30 34,10 30,12 32,14 34", "44 04,04 00,00 40,40 42,42 22", "03 43,03 14,14 34,34 43,20 23,20 42", "02 20,20 42,42 24,24 02,22 22"
        };

        public static void Rune(ToyPanel panel, Transform page, Rect area, int rune, Color color)
        {
            float step = area.width / 4f, thick = area.width * 0.11f;
            Vector2 P(char x, char y) => new Vector2(area.x + (x - '0') * step, area.y + (y - '0') * step);
            foreach (string part in shapes[rune].Split(','))
            {
                Vector2 from = P(part[0], part[1]), to = P(part[3], part[4]);
                if (from == to)
                    panel.Box(page, new Rect(from.x - thick, from.y - thick, thick * 2f, thick * 2f), color, thick);
                else
                    Stroke(panel, page, from, to, thick, color);
            }
        }
        #endregion

        #region Manual
        private static readonly string[] tabs = { "Cables", "Runes", "Pump", "Levers", "Signal", "Crates" };

        public static GameObject[] MakeManual(ToyPanel panel, PartyManual book, Action<int> turn)
        {
            GameObject[] pages = new GameObject[6];
            panel.Box(panel.root, new Rect(14f, 84f, 872f, 662f), paper, 20f);
            for (int i = 0; i < 6; i++)
            {
                int page = i;
                Transform made = panel.Page(tabs[i]);
                pages[i] = made.gameObject;
                panel.Button(panel.root, new Rect(16f + i * 145f, 14f, 139f, 60f), tabs[i], () => turn(page), () => pages[page].activeSelf, 26f);
                void Say(string text, float y, float size = 27f, float height = 40f) => panel.Text(made, new Rect(40f, y, 820f, height), text, size, TextAlignmentOptions.TopLeft, ink).textWrappingMode = TextWrappingModes.Normal;
                void Cell(float x, float y, float width, string text, Color color, float size = 30f) => panel.Text(made, new Rect(x, y, width, 44f), text, size, color: color);
                switch ((BombPart)i)
                {
                    case BombPart.Cables:
                        Say("Cut every cable that has to go, in any order. Leave the rest alone.\nThe plate is in the top right corner of the bomb.", 100f, height: 80f);
                        for (int n = 0; n < 6; n++)
                        {
                            panel.Box(made, new Rect(40f, 200f + n * 86f, 190f, 62f), Colors[n], 14f);
                            Cell(40f, 209f + n * 86f, 190f, PartyBomb.ColorNames[n], n == 2 || n == 4 ? ink : white);
                            panel.Text(made, new Rect(250f, 200f + n * 86f, 610f, 62f), PartyManual.CableRules[book.cables[n]], 30f, TextAlignmentOptions.MidlineLeft, ink);
                        }
                        break;
                    case BombPart.Runes:
                        Say("Press the four signs in the order they have here, from left to right. Which list to use depends on the light above them.", 100f, height: 80f);
                        for (int lamp = 0; lamp < 2; lamp++)
                        {
                            float top = 200f + lamp * 270f;
                            panel.Box(made, new Rect(40f, top, 250f, 44f), lamp == 0 ? amber : blue, 20f);
                            Cell(40f, top, 250f, lamp == 0 ? "Orange light" : "Blue light", lamp == 0 ? ink : white, 28f);
                            for (int n = 0; n < PartyBomb.Runes; n++)
                            {
                                Rect spot = new Rect(40f + n % 6 * 138f, top + 56f + n / 6 * 102f, 126f, 94f);
                                panel.Box(made, spot, line, 12f);
                                Rune(panel, made, new Rect(spot.x + 42f, spot.y + 15f, 64f, 64f), book.runes[lamp][n], ink);
                                panel.Text(made, new Rect(spot.x + 4f, spot.y + 4f, 34f, 30f), (n + 1).ToString(), 22f, color: ink);
                            }
                        }
                        break;
                    case BombPart.Pump:
                        Say("Push the big button as often as it says here, then press Lock. A wrong number starts over at zero.", 100f, height: 80f);
                        Table(panel, made, 5, 4, n => PartyBomb.ColorNames[n], n => PartyBomb.Labels[n], (row, column) => book.pump[row, column].ToString(), n => Colors[n]);
                        break;
                    case BombPart.Levers:
                        Say("Find the gauge that looks the same. Set the levers like next to it, then press Pull.", 100f, height: 80f);
                        for (int n = 0; n < PartyBomb.Needles; n++)
                        {
                            float x = 40f + n % 2 * 420f, y = 190f + n / 2 * 138f;
                            Gauge(panel, made, new Rect(x, y, 120f, 120f), n);
                            for (int lever = 0; lever < PartyBomb.Switches; lever++)
                            {
                                bool up = (book.levers[n] & 1 << lever) != 0;
                                panel.Box(made, new Rect(x + 140f + lever * 50f, y + 18f, 40f, 84f), line, 8f);
                                panel.Box(made, new Rect(x + 144f + lever * 50f, y + (up ? 22f : 62f), 32f, 36f), up ? amber : ink, 6f);
                            }
                        }
                        break;
                    case BombPart.Signal:
                        Say("The light flashes red some times, then blue some times. Count both, pick the channel and press Set.", 100f, height: 80f);
                        Table(panel, made, PartyBomb.Flashes, PartyBomb.Flashes, n => (n + 1) + " red", n => (n + 1) + " blue", (row, column) => book.signal[row, column].ToString(), n => Colors[0], Colors[1]);
                        break;
                    default:
                        Say("Press the crates from the lightest to the heaviest.", 100f);
                        for (int n = 0; n < PartyBomb.Cargo.Length; n++)
                        {
                            float x = 40f + n / 6 * 420f, y = 170f + n % 6 * 90f;
                            panel.Box(made, new Rect(x, y, 400f, 76f), line, 14f);
                            panel.Text(made, new Rect(x + 24f, y, 220f, 76f), PartyBomb.Cargo[n], 34f, TextAlignmentOptions.MidlineLeft, ink);
                            panel.Text(made, new Rect(x + 240f, y, 136f, 76f), book.weights[n] + " kg", 34f, TextAlignmentOptions.MidlineRight, ink);
                        }
                        break;
                }
            }
            return pages;
        }

        private static void Table(ToyPanel panel, Transform page, int rows, int columns, Func<int, string> side, Func<int, string> top, Func<int, int, string> inside, Func<int, Color32> color, Color32? head = null)
        {
            float width = 640f / columns, height = 460f / rows;
            for (int column = 0; column < columns; column++)
            {
                Rect area = new Rect(220f + column * width, 190f, width - 8f, 64f);
                panel.Box(page, area, (Color)(head ?? ink), 12f);
                panel.Text(page, area, top(column), 32f, color: white);
            }
            for (int row = 0; row < rows; row++)
            {
                Rect area = new Rect(40f, 262f + row * height, 172f, height - 8f);
                Color32 shade = color(row);
                panel.Box(page, area, shade, 12f);
                panel.Text(page, area, side(row), 32f, color: shade.r + shade.g + shade.b > 450 ? ink : white);
                for (int column = 0; column < columns; column++)
                {
                    Rect cell = new Rect(220f + column * width, area.y, width - 8f, height - 8f);
                    panel.Box(page, cell, line, 12f);
                    panel.Text(page, cell, inside(row, column), 40f, color: ink);
                }
            }
        }
        #endregion
    }
}
