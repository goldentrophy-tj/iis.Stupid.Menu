/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Party/MiniDrawAndGuessView.cs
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

using iiMenu.Modules.Classes.Phone;
using iiMenu.Modules.Classes.Toys;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace iiMenu.Modules.Classes.Minigames.Party
{
    public sealed class DrawView : PartyView
    {
        private const float Gap = 4f;

        private readonly MiniDrawAndGuess mode;
        private readonly List<uint> waiting = new List<uint>();
        private readonly Vector2?[] last = new Vector2?[3];
        private readonly Image[] dots = new Image[2];
        private readonly TextMeshProUGUI[] words = new TextMeshProUGUI[3];
        private ToyPanel board;
        private PhoneCanvas canvas;
        private PartyPanel tools, guess, pick;
        private PartyPad pad;
        private TextMeshProUGUI told;
        private Image ring;
        private int color, size = 1, sheet = -1, drawn, lastPen;
        private float sendAt, refreshAt;

        public DrawView(MiniDrawAndGuess mode) => this.mode = mode;

        protected override void Build()
        {
            board = new ToyPanel("Board", root, new Vector2(MiniDrawAndGuess.Wide, MiniDrawAndGuess.High), MiniDrawAndGuess.BoardSize.x);
            board.root.localPosition = MiniDrawAndGuess.BoardAt;
            canvas = new PhoneCanvas(MiniDrawAndGuess.Wide, MiniDrawAndGuess.High);
            canvas.Show(board, board.root, new Rect(0f, 0f, MiniDrawAndGuess.Wide, MiniDrawAndGuess.High));
            for (int i = 0; i < 2; i++)
            {
                dots[i] = board.Box(board.root, new Rect(0f, 0f, 14f, 14f), new Color32(255, 60, 200, 255), 7f);
                dots[i].gameObject.SetActive(false);
            }

            tools = new PartyPanel("Tools", root, new Vector2(900f, 250f), 0.5f, 0.32f, 35f);
            Transform page = tools.panel.Page("Tools");
            ring = tools.panel.Box(page, new Rect(0f, 0f, 78f, 78f), Color.white, 20f);
            for (int i = 0; i < MiniDrawAndGuess.Colors.Length; i++)
            {
                int choice = i;
                tools.panel.Button(page, new Rect(24f + i % 7 * 84f, 24f + i / 7 * 84f, 70f, 70f), "", () => Choose(choice), color: MiniDrawAndGuess.Colors[i]);
            }
            Choose(0);
            for (int i = 0; i < 4; i++)
            {
                int choice = i;
                tools.panel.Button(page, new Rect(624f + i % 2 * 128f, 24f + i / 2 * 64f, 120f, 56f), new[] { "Thin", "Normal", "Thick", "Huge" }[i], () => size = choice, () => size == choice, 24f);
            }
            tools.panel.Button(page, new Rect(624f, 158f, 248f, 64f), "Wipe the board", mode.Wipe, height: 26f, color: new Color32(176, 62, 62, 255));
            tools.panel.Text(page, new Rect(24f, 194f, 580f, 40f), PartyView.Desktop ? "Hold the left mouse button on the board to draw" : "Point at the board and hold trigger to draw", 22f);

            pick = new PartyPanel("Words", root, new Vector2(900f, 260f), 0.5f, 0.1f);
            page = pick.panel.Page("Words");
            pick.panel.Text(page, new Rect(30f, 16f, 840f, 50f), "Which word do you want to draw?", 34f);
            for (int i = 0; i < 3; i++)
            {
                int choice = i;
                words[i] = pick.panel.Button(page, new Rect(24f + i * 288f, 84f, 276f, 150f), "", () => mode.ChooseWord(choice), height: 40f);
                words[i].textWrappingMode = TextWrappingModes.Normal;
            }

            guess = new PartyPanel("Guess", root, new Vector2(900f, 430f), 0.5f, 0.3f, 30f);
            page = guess.panel.Page("Guess");
            told = guess.panel.Text(page, new Rect(30f, 16f, 840f, 56f), "", 36f);
            pad = new PartyPad(guess.panel, page, 88f, MiniDrawAndGuess.MostLetters, mode.Say);
        }

        private void Choose(int choice)
        {
            color = choice;
            ring.rectTransform.anchoredPosition = new Vector2(59f + choice % 7 * 84f, -59f - choice / 7 * 84f);
        }

        protected override void Update()
        {
            string[] offers = Playing ? mode.Offers : null;
            bool drawing = Playing && mode.Drawing, guessing = Playing && mode.Now == MiniDrawAndGuess.Step.Draw && !drawing && mode.WordForYou == null && match.Mine?.In == true;
            pick.Update(offers != null);
            tools.Update(drawing);
            guess.Update(guessing);
            pad.Update(guessing);
            if (Time.unscaledTime > refreshAt)
            {
                refreshAt = Time.unscaledTime + 0.15f;
                if (offers != null)
                    for (int i = 0; i < 3; i++)
                        ToyPlayer.StyleText(words[i], offers[i], false);
                if (guessing)
                    ToyPlayer.StyleText(told, Time.unscaledTime < mode.RepliedAt + 2f && mode.RepliedAt > 0f ? mode.Reply : mode.Hint == "" ? "What is it?" : MiniDrawAndGuess.Spaced(mode.Hint), false);
            }
            Draw(drawing);
            Paint();
        }

        private void Draw(bool drawing)
        {
            if (!drawing)
            {
                waiting.Clear();
                for (int i = 0; i < 3; i++)
                    last[i] = null;
                for (int i = 0; i < 2; i++)
                    if (dots[i].gameObject.activeSelf)
                        dots[i].gameObject.SetActive(false);
                return;
            }
            if (Mouse(out Ray ray, out bool down, out _))
                Point(2, ray, down && ToyPanel.clickedFrame != Time.frameCount, 60f);
            else if (!Desktop && MenuClosed)
                for (int i = 0; i < 2; i++)
                {
                    ToyPlayer.Hand(i == 0, out Vector3 hand, out Quaternion turn);
                    Vector3 finger = board.root.InverseTransformPoint(ToyPlayer.Finger(i == 0));
                    bool touches = finger.z * board.root.lossyScale.z > -0.05f && finger.z * board.root.lossyScale.z < 0.15f;
                    Ray way = touches ? new Ray(ToyPlayer.Finger(i == 0) - board.root.forward * 0.3f, board.root.forward) : new Ray(hand, turn * Vector3.forward);
                    Vector2? spot = Point(i, way, touches || ToyPlayer.Trigger(i == 0) && !ToyGrab.Busy[i], 15f);
                    if (dots[i].gameObject.activeSelf != spot.HasValue)
                        dots[i].gameObject.SetActive(spot.HasValue);
                    if (spot.HasValue)
                        dots[i].rectTransform.anchoredPosition = new Vector2(spot.Value.x, -spot.Value.y);
                }
            if (waiting.Count == 0 || Time.unscaledTime < sendAt)
                return;
            sendAt = Time.unscaledTime + 0.06f;
            int count = Mathf.Min(60, waiting.Count);
            mode.Draw(waiting.GetRange(0, count));
            waiting.RemoveRange(0, count);
        }

        private Vector2? Point(int pen, Ray ray, bool down, float reach)
        {
            if (Vector3.Dot(ray.direction, board.root.forward) <= 0f || !new Plane(board.root.forward, board.root.position).Raycast(ray, out float away) || away > reach)
            {
                last[pen] = null;
                return null;
            }
            Vector3 local = board.root.InverseTransformPoint(ray.GetPoint(away));
            Vector2 spot = new Vector2(local.x + MiniDrawAndGuess.Wide * 0.5f, MiniDrawAndGuess.High * 0.5f - local.y);
            if (!new Rect(0f, 0f, MiniDrawAndGuess.Wide, MiniDrawAndGuess.High).Contains(spot))
            {
                last[pen] = null;
                return null;
            }
            if (!down)
                last[pen] = null;
            else if (!last[pen].HasValue || (last[pen].Value - spot).magnitude >= Gap)
            {
                // The other hand may have drawn in between, so a line always starts from its own last point
                if (last[pen].HasValue && lastPen != pen)
                    Add(last[pen].Value, true);
                Add(spot, !last[pen].HasValue);
                last[pen] = spot;
                lastPen = pen;
            }
            return spot;
        }

        private void Add(Vector2 spot, bool start) => waiting.Add(MiniDrawAndGuess.Pack(Mathf.RoundToInt(spot.x), Mathf.RoundToInt(spot.y), color, size, start));

        private void Paint()
        {
            if (sheet == mode.Sheet && drawn == mode.Lines.Count)
                return;
            if (sheet != mode.Sheet || drawn > mode.Lines.Count)
            {
                canvas.Fill(MiniDrawAndGuess.Colors[MiniDrawAndGuess.Colors.Length - 1]);
                sheet = mode.Sheet;
                drawn = 0;
                waiting.Clear();
            }
            Trace(canvas, mode.Lines, drawn);
            drawn = mode.Lines.Count;
            canvas.Apply();
        }

        public static void Trace(PhoneCanvas canvas, IReadOnlyList<uint> lines, int from)
        {
            for (int i = from; i < lines.Count; i++)
            {
                MiniDrawAndGuess.Unpack(lines[i], out int x, out int y, out int color, out int size, out bool start);
                int beforeX = x, beforeY = y;
                if (!start && i > 0)
                    MiniDrawAndGuess.Unpack(lines[i - 1], out beforeX, out beforeY, out _, out _, out _);
                canvas.Line(beforeX, beforeY, x, y, MiniDrawAndGuess.Sizes[size], MiniDrawAndGuess.Colors[color]);
            }
        }

        protected override void Clean()
        {
            pad.Stop();
            tools.Remove();
            pick.Remove();
            guess.Remove();
            canvas.Free();
        }
    }
}
