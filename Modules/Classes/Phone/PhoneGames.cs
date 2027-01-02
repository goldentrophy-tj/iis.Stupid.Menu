/*
 * ii's Stupid Menu  Modules/Classes/Phone/PhoneGames.cs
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

using iiMenu.Modules.Classes.Gore;
using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Phone
{
    /// <summary>A picture to draw shapes into, places are from the top left. Changing it does not make the screen lay itself out again.</summary>
    public sealed class PhoneCanvas
    {
        private readonly Color32[] pixels;
        private readonly Texture2D texture;
        public readonly int wide, high;

        public PhoneCanvas(int wide, int high)
        {
            this.wide = wide;
            this.high = high;
            pixels = new Color32[wide * high];
            texture = new Texture2D(wide, high, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        }

        public RawImage Show(ToyPanel panel, Transform page, Rect area) => panel.Picture(page, area, texture);

        public void Fill(Color32 color)
        {
            for (int i = 0; i < wide; i++)
                pixels[i] = color;
            for (int done = wide; done < pixels.Length; done *= 2)
                Array.Copy(pixels, 0, pixels, done, Mathf.Min(done, pixels.Length - done));
        }

        /// <summary>Remembers the picture as it is now, for a background that is always the same.</summary>
        public Color32[] Copy() => (Color32[])pixels.Clone();

        public void Paste(Color32[] picture) => Array.Copy(picture, pixels, pixels.Length);

        public void Apply()
        {
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        /// <summary>A copy of the pixels, bottom row first like Unity wants them.</summary>
        public byte[] Upright()
        {
            byte[] bytes = new byte[pixels.Length * 4];
            for (int i = 0; i < pixels.Length; i++)
                (bytes[i * 4], bytes[i * 4 + 1], bytes[i * 4 + 2], bytes[i * 4 + 3]) = (pixels[i].r, pixels[i].g, pixels[i].b, 255);
            return bytes;
        }

        public void Box(float x, float y, float width, float height, Color32 color, float corner = 0f)
        {
            int left = Mathf.Max(0, Mathf.FloorToInt(x)), right = Mathf.Min(wide, Mathf.CeilToInt(x + width)), top = Mathf.Max(0, Mathf.FloorToInt(y)), bottom = Mathf.Min(high, Mathf.CeilToInt(y + height));
            float middleX = x + width * 0.5f, middleY = y + height * 0.5f, innerX = width * 0.5f - corner, innerY = height * 0.5f - corner, solid = corner - 0.5f;
            for (int row = top; row < bottom; row++)
            {
                float dy = Mathf.Abs(row + 0.5f - middleY) - innerY;
                // The part of the row that is covered all the way needs no edges worked out
                float reach = dy > solid ? -1f : innerX + (dy > 0f ? Mathf.Sqrt(solid * solid - dy * dy) : solid);
                int from = right, to = right;
                if (reach > 0f && color.a == 255)
                {
                    from = Mathf.Clamp(Mathf.CeilToInt(middleX - reach - 0.5f), left, right);
                    to = Mathf.Clamp(Mathf.FloorToInt(middleX + reach - 0.5f) + 1, from, right);
                    int start = (high - 1 - row) * wide;
                    for (int at = start + from, end = start + to; at < end; at++)
                        pixels[at] = color;
                }
                for (int column = left; column < right; column++)
                {
                    if (column == from)
                        column = to;
                    if (column >= right)
                        break;
                    float dx = Mathf.Abs(column + 0.5f - middleX) - innerX;
                    float away = dx > 0f && dy > 0f ? Mathf.Sqrt(dx * dx + dy * dy) : dx > dy ? dx : dy;
                    Mix(column, row, color, corner - away + 0.5f);
                }
            }
        }

        public void Disc(float x, float y, float radius, Color32 color) => Box(x - radius, y - radius, radius * 2f, radius * 2f, color, radius);

        public void Line(float x1, float y1, float x2, float y2, float radius, Color32 color)
        {
            int left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x1, x2) - radius)), right = Mathf.Min(wide, Mathf.CeilToInt(Mathf.Max(x1, x2) + radius)), top = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y1, y2) - radius)), bottom = Mathf.Min(high, Mathf.CeilToInt(Mathf.Max(y1, y2) + radius));
            float wayX = x2 - x1, wayY = y2 - y1, length = Mathf.Max(wayX * wayX + wayY * wayY, 0.0001f);
            for (int row = top; row < bottom; row++)
                for (int column = left; column < right; column++)
                {
                    float px = column + 0.5f - x1, py = row + 0.5f - y1, along = Mathf.Clamp01((px * wayX + py * wayY) / length);
                    px -= wayX * along;
                    py -= wayY * along;
                    Mix(column, row, color, radius - Mathf.Sqrt(px * px + py * py) + 0.5f);
                }
        }

        private void Mix(int x, int y, Color32 color, float cover)
        {
            if (cover <= 0f)
                return;
            int at = (high - 1 - y) * wide + x;
            pixels[at] = cover >= 1f && color.a == 255 ? color : Blend(pixels[at], color, Mathf.Min(cover, 1f) * color.a / 255f);
        }

        private static Color32 Blend(Color32 from, Color32 to, float part) =>
            new Color32((byte)(from.r + (to.r - from.r) * part), (byte)(from.g + (to.g - from.g) * part), (byte)(from.b + (to.b - from.b) * part), 255);

        public void Free() => Object.Destroy(texture);
    }

    /// <summary>The best scores, kept in one small file.</summary>
    public static class PhoneScores
    {
        private const string File = "Scores.txt";
        private static Dictionary<string, int> best;

        private static Dictionary<string, int> Best
        {
            get
            {
                if (best != null)
                    return best;
                best = new Dictionary<string, int>();
                foreach (string line in ToyPhone.Stored(File).Split('\n'))
                {
                    int split = line.IndexOf('=');
                    if (split > 0 && int.TryParse(line.Substring(split + 1), out int score) && score > 0)
                        best[line.Substring(0, split).Trim()] = score;
                }
                return best;
            }
        }

        public static int Get(string game) => Best.TryGetValue(game, out int score) ? score : 0;

        public static bool Beat(string game, int score, bool lower)
        {
            int before = Get(game);
            if (score <= 0 || before > 0 && (lower ? score >= before : score <= before))
                return false;
            Best[game] = score;
            ToyPhone.Store(File, string.Join("\n", Best.Select(one => $"{one.Key}={one.Value}")));
            return true;
        }
    }

    public sealed class PhoneArcade : PhoneApp
    {
        private readonly List<(TextMeshProUGUI label, int game)> bests = new List<(TextMeshProUGUI, int)>();

        public override void Build()
        {
            Panel.Text(page, new Rect(20f, 60f, 400f, 56f), "Games", 44f, color: white);
            for (int i = 0; i < 8; i++)
            {
                int game = PhoneIcons.Snake + i;
                float x = 50f + i % 2 * 200f, y = 128f + i / 2 * 174f;
                Panel.Button(page, new Rect(x - 20f, y, 180f, 164f), "", () => phone.Open(game), color: gray);
                Transform icon = Part(PhoneIcons.All[game].name);
                icon.localScale = Vector3.one * 0.86f;
                ((RectTransform)icon).anchoredPosition = PhoneIcons.Center(Panel, new Vector2(x + 70f, y + 56f), 0.86f);
                PhoneIcons.Draw(Panel, icon, game);
                Panel.Text(page, new Rect(x - 14f, y + 104f, 168f, 32f), PhoneIcons.All[game].name, 25f, color: white);
                TextMeshProUGUI best = Panel.Text(page, new Rect(x - 14f, y + 132f, 168f, 26f), "", 20f, color: faint);
                bests.Add((best, game));
            }
        }

        public override void Open()
        {
            foreach ((TextMeshProUGUI label, int game) in bests)
            {
                int score = PhoneScores.Get(PhoneIcons.All[game].name);
                ToyPlayer.StyleText(label, game >= PhoneIcons.TicTacToe ? "Two players" : score == 0 ? "Not played yet" : game == PhoneIcons.Mines ? $"Best {score} s" : $"Best {score}", score == 0);
            }
        }
    }

    /// <summary>A game for one. The rules do not need a phone, so they can be tested without one.</summary>
    public abstract class PhoneGame : PhoneApp
    {
        public const int FieldWidth = 300, FieldHeight = 420;
        protected const float Scale = 400f / FieldWidth, Top = 118f;

        private TextMeshProUGUI scoreLabel, bestLabel, over, overScore;
        private Transform overPart;
        private int shownScore = -1;
        private float overAt;
        private Vector2 from;
        private bool swiped, down;

        public int score;
        public bool ended;
        protected bool dirty, started;

        protected virtual string Hint => "";
        protected virtual bool Timed => false;
        protected string Name => PhoneIcons.All[id].name;

        public abstract void Reset();
        /// <summary>One frame of the game.</summary>
        public virtual void Step(float time) { }
        /// <summary>0 up, 1 right, 2 down, 3 left, from the thumbstick or a swipe.</summary>
        public virtual void Turn(int way) { }
        /// <summary>A tap on this place of the field, or the trigger with no place.</summary>
        public virtual void Tap(Vector2? at) { }
        protected abstract void Draw(PhoneCanvas canvas);

        protected void Sound(string name) => phone?.Sound(name, 0.3f);

        protected void End(bool sound = true)
        {
            ended = true;
            dirty = true;
            if (sound)
                Sound("bad");
        }

        public override void Build()
        {
            scoreLabel = Panel.Text(page, new Rect(20f, 62f, 196f, 48f), "", 34f, TextAlignmentOptions.Left, white);
            bestLabel = Panel.Text(page, new Rect(224f, 62f, 196f, 48f), "", 28f, TextAlignmentOptions.Right, faint);
            phone.Field.Show(Panel, page, new Rect(20f, Top, 400f, 560f));
            BuildField();
            overPart = Part("Over");
            Panel.Box(overPart, new Rect(60f, 280f, 320f, 210f), new Color(0f, 0f, 0f, 0.82f), 24f);
            over = Panel.Text(overPart, new Rect(70f, 296f, 300f, 64f), "", 46f, color: white);
            overScore = Panel.Text(overPart, new Rect(70f, 360f, 300f, 48f), "", 32f, color: white);
            Panel.Text(overPart, new Rect(70f, 420f, 300f, 44f), "Tap to play again", 26f, color: faint);
            BuildButtons();
            TextMeshProUGUI hint = Panel.Text(page, new Rect(16f, 772f, 408f, 60f), Hint, 21f, color: faint);
            hint.textWrappingMode = TextWrappingModes.Normal;
        }

        protected virtual void BuildField() { }

        protected virtual void BuildButtons()
        {
            Panel.Button(page, new Rect(20f, 694f, 194f, 70f), "Restart", Again, height: 30f);
            Panel.Button(page, new Rect(226f, 694f, 194f, 70f), "Games", () => phone.Open(PhoneIcons.Games), height: 30f);
        }

        protected void Again()
        {
            ended = started = down = false;
            score = 0;
            shownScore = -1;
            Reset();
            dirty = true;
            Swap(overPart, false);
        }

        public override void Open()
        {
            if (!started)
                Again();
            dirty = true;
            shownScore = -1;
            down = false;
            int best = PhoneScores.Get(Name);
            Show(bestLabel, best == 0 ? "" : Timed ? $"Best {best} s" : $"Best {best}");
        }

        public override void Update()
        {
            if (phone.Covered)
            {
                down = false;
                return;
            }
            Hands();
            if (!ended)
            {
                Step(Mathf.Min(Time.deltaTime, 0.05f));
                if (ended)
                    Over();
            }
            if (score != shownScore)
            {
                shownScore = score;
                scoreLabel.SetText(Timed ? "{0} s" : "Score {0}", score);
            }
            if (!dirty)
                return;
            dirty = false;
            Draw(phone.Field);
            phone.Field.Apply();
        }

        protected virtual bool Won => false;

        private void Over()
        {
            bool record = (!Timed || Won) && PhoneScores.Beat(Name, score, Timed);
            overAt = Time.unscaledTime;
            Swap(overPart, true);
            ToyPlayer.StyleText(over, Won ? "You won!" : "Game over");
            Show(overScore, record ? $"New best: {score}" : Timed ? $"{score} s" : $"Score {score}");
            if (record)
                Open();
            started = false;
        }

        private void Hands()
        {
            bool finger = phone.Finger(out Vector2 spot, out bool began) && spot.x > 20f && spot.x < 420f && spot.y > Top && spot.y < Top + 560f;
            if (ended)
            {
                if ((finger && began || phone.TriggerNow) && Time.unscaledTime > overAt + 0.5f)
                    Again();
                return;
            }
            if (phone.Flick >= 0)
                Turn(phone.Flick);
            if (phone.TriggerNow)
                Tap(null);
            if (finger && began)
            {
                from = spot;
                swiped = false;
                down = true;
                Press(Place(spot));
            }
            if (finger && down)
            {
                Vector2 way = spot - from;
                Drag(Place(spot));
                if (way.magnitude > 42f)
                {
                    swiped = true;
                    from = spot;
                    Turn(Mathf.Abs(way.y) > Mathf.Abs(way.x) ? way.y < 0f ? 0 : 2 : way.x > 0f ? 1 : 3);
                }
            }
            if (!finger && down)
            {
                down = false;
                if (!swiped)
                    Tap(Place(from));
            }
            if (ended)
                Over();
        }

        private static Vector2 Place(Vector2 spot) => new Vector2((spot.x - 20f) / Scale, (spot.y - Top) / Scale);

        protected virtual void Press(Vector2 at) { }
        protected virtual void Drag(Vector2 at) { }

        public override void Close()
        {
            if (score > 0 && !Timed && !ended)
                PhoneScores.Beat(Name, score, false);
        }
    }

    public sealed class PhoneSnake : PhoneGame
    {
        public const int Across = 15, Down = 21;
        private const float Cell = 20f;
        private static readonly Vector2Int[] ways = { new Vector2Int(0, -1), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(-1, 0) };

        public readonly List<Vector2Int> body = new List<Vector2Int>();
        public Vector2Int food;
        private readonly Queue<int> turns = new Queue<int>();
        private int way;
        private float wait;

        protected override string Hint => "Swipe, or use the thumbstick of the hand that holds the phone";

        public override void Reset()
        {
            body.Clear();
            for (int i = 0; i < 4; i++)
                body.Add(new Vector2Int(Across / 2, Down / 2 + i));
            turns.Clear();
            way = 0;
            wait = 0.4f;
            Feed();
        }

        private void Feed()
        {
            do
                food = new Vector2Int(Random.Range(0, Across), Random.Range(0, Down));
            while (body.Contains(food));
        }

        public override void Turn(int next)
        {
            int last = way;
            foreach (int turn in turns)
                last = turn;
            started = true;
            if (turns.Count < 2 && next % 2 != last % 2)
                turns.Enqueue(next);
        }

        public override void Step(float time)
        {
            wait -= time;
            if (wait > 0f)
                return;
            wait += Mathf.Max(0.075f, 0.17f - score * 0.003f);
            started = dirty = true;
            if (turns.Count > 0)
                way = turns.Dequeue();
            Vector2Int head = body[0] + ways[way];
            bool eats = head == food;
            int tail = body.Count - (eats ? 0 : 1);
            bool hits = head.x < 0 || head.y < 0 || head.x >= Across || head.y >= Down;
            for (int i = 0; i < tail; i++)
                hits |= body[i] == head;
            if (hits)
            {
                End();
                return;
            }
            body.Insert(0, head);
            if (!eats)
            {
                body.RemoveAt(body.Count - 1);
                return;
            }
            score++;
            Sound("eat");
            if (body.Count == Across * Down)
                End(false);
            else
                Feed();
        }

        protected override void Draw(PhoneCanvas canvas)
        {
            canvas.Fill(ToyKit.Rgb(22, 44, 30));
            for (int i = 0; i < Across * Down; i += 2)
                canvas.Box(i % Across * Cell, i / Across * Cell, Cell, Cell, ToyKit.Rgb(26, 51, 35));
            canvas.Disc(food.x * Cell + 10f, food.y * Cell + 11f, 8f, ToyKit.Rgb(232, 66, 56));
            canvas.Box(food.x * Cell + 9f, food.y * Cell, 3f, 6f, ToyKit.Rgb(120, 200, 90), 1.5f);
            for (int i = body.Count - 1; i >= 0; i--)
            {
                float x = body[i].x * Cell + 10f, y = body[i].y * Cell + 10f;
                Color32 color = ended ? ToyKit.Rgb(130, 140, 130) : i % 2 == 0 ? ToyKit.Rgb(126, 220, 104) : ToyKit.Rgb(108, 204, 92);
                if (i > 0)
                    canvas.Line(x, y, body[i - 1].x * Cell + 10f, body[i - 1].y * Cell + 10f, 8f, color);
                else
                    canvas.Disc(x, y, 9.5f, ended ? color : ToyKit.Rgb(156, 240, 124));
            }
            Vector2Int side = ways[(way + 1) % 4], ahead = ways[way];
            for (int i = -1; i < 2; i += 2)
                canvas.Disc(body[0].x * Cell + 10f + side.x * 4f * i + ahead.x * 3f, body[0].y * Cell + 10f + side.y * 4f * i + ahead.y * 3f, 2.2f, ToyKit.Rgb(18, 30, 20));
        }
    }

    public sealed class PhoneFlappy : PhoneGame
    {
        public const float BirdX = 80f, Radius = 13f, PipeWide = 46f, Ground = 384f;
        private const float Spacing = 160f;

        public readonly float[] pipeX = new float[3], gapY = new float[3];
        private readonly bool[] passed = new bool[3];
        public float height, speed;
        private float ground;
        private Color32[] sky;

        protected override string Hint => "Tap the screen, or press trigger on the hand that holds the phone";
        public float Gap => Mathf.Max(104f, 136f - score * 1.2f);

        public override void Reset()
        {
            height = 190f;
            speed = 0f;
            for (int i = 0; i < 3; i++)
                Place(i, 380f + i * Spacing);
        }

        private void Place(int pipe, float x)
        {
            pipeX[pipe] = x;
            gapY[pipe] = Random.Range(90f, Ground - 90f);
            passed[pipe] = false;
        }

        // Pressing counts, not letting go, or every hop would be late
        protected override void Press(Vector2 at) => Hop();

        public override void Tap(Vector2? at)
        {
            if (at == null)
                Hop();
        }

        public void Hop()
        {
            started = true;
            speed = -265f;
            Sound("hop");
        }

        public override void Step(float time)
        {
            dirty = true;
            ground = (ground + 95f * time) % 24f;
            if (!started)
            {
                height = 190f + Mathf.Sin(Time.time * 4f) * 6f;
                return;
            }
            speed = Mathf.Min(speed + 820f * time, 420f);
            height += speed * time;
            bool hit = height > Ground - Radius || height < -40f;
            for (int i = 0; i < 3; i++)
            {
                pipeX[i] -= 95f * time;
                if (pipeX[i] < -PipeWide)
                    Place(i, pipeX[i] + Spacing * 3f);
                if (!passed[i] && pipeX[i] + PipeWide * 0.5f < BirdX)
                {
                    passed[i] = true;
                    score++;
                    Sound("eat");
                }
                // The nearest point of both pipes, a little kinder than what you see
                float near = BirdX - Mathf.Clamp(BirdX, pipeX[i], pipeX[i] + PipeWide), room = Gap * 0.5f - Mathf.Abs(height - gapY[i]), reach = Radius - 2f;
                hit |= Mathf.Abs(near) < reach && room < Mathf.Sqrt(reach * reach - near * near);
            }
            if (hit)
                End();
        }

        protected override void Draw(PhoneCanvas canvas)
        {
            if (sky == null)
            {
                canvas.Fill(ToyKit.Rgb(112, 196, 222));
                canvas.Disc(60f, 360f, 60f, ToyKit.Rgb(146, 214, 190));
                canvas.Disc(170f, 380f, 80f, ToyKit.Rgb(146, 214, 190));
                canvas.Disc(280f, 356f, 56f, ToyKit.Rgb(146, 214, 190));
                sky = canvas.Copy();
            }
            canvas.Paste(sky);
            Color32 light = ToyKit.Rgb(122, 200, 84), deep = ToyKit.Rgb(84, 158, 62);
            for (int i = 0; i < 3; i++)
            {
                float x = pipeX[i], top = gapY[i] - Gap * 0.5f, bottom = gapY[i] + Gap * 0.5f;
                Pipe(x, 0f, top);
                Pipe(x, bottom, Ground - bottom);
                canvas.Box(x - 4f, top - 16f, PipeWide + 8f, 16f, deep, 3f);
                canvas.Box(x - 4f, bottom, PipeWide + 8f, 16f, deep, 3f);
            }
            canvas.Box(0f, Ground, FieldWidth, 36f, ToyKit.Rgb(222, 206, 140));
            canvas.Box(0f, Ground, FieldWidth, 8f, light);
            for (float x = -ground; x < FieldWidth; x += 24f)
                canvas.Box(x, Ground, 12f, 8f, deep);

            float look = Mathf.Clamp(speed * 0.012f, -4f, 5f);
            canvas.Line(BirdX - 10f, height + 4f, BirdX - 17f, height - look * 1.6f + 4f, 4f, ToyKit.Rgb(70, 46, 34));
            canvas.Disc(BirdX, height, Radius, ToyKit.Rgb(92, 62, 46));
            canvas.Disc(BirdX + 5f, height + look * 0.5f, 8.5f, ToyKit.Rgb(222, 172, 130));
            canvas.Disc(BirdX + 4f, height - 3f + look * 0.5f, 2f, ToyKit.Rgb(24, 20, 20));
            canvas.Disc(BirdX + 10f, height - 3f + look * 0.5f, 2f, ToyKit.Rgb(24, 20, 20));
            canvas.Box(BirdX + 4f, height + 3f + look * 0.5f, 7f, 2.4f, ToyKit.Rgb(120, 70, 56), 1f);

            void Pipe(float x, float y, float length)
            {
                canvas.Box(x, y, PipeWide, length, light);
                canvas.Box(x + PipeWide - 10f, y, 10f, length, deep);
                canvas.Box(x + 6f, y, 5f, length, ToyKit.Rgb(176, 232, 138));
            }
        }
    }

    public sealed class PhoneMerge : PhoneGame
    {
        private const float Cell = 70f, Margin = 10f, BoardTop = 70f;
        private static readonly Color32[] colors =
        {
            ToyKit.Rgb(238, 228, 218), ToyKit.Rgb(237, 220, 190), ToyKit.Rgb(242, 177, 121), ToyKit.Rgb(245, 149, 99), ToyKit.Rgb(246, 124, 95), ToyKit.Rgb(246, 94, 59),
            ToyKit.Rgb(237, 207, 114), ToyKit.Rgb(237, 200, 80), ToyKit.Rgb(226, 184, 50), ToyKit.Rgb(120, 190, 90), ToyKit.Rgb(60, 160, 200), ToyKit.Rgb(130, 90, 200)
        };

        /// <summary>0 for empty, or how many times 2 was doubled plus one.</summary>
        public readonly int[] tiles = new int[16];
        private readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[16];
        private readonly int[] line = new int[4];
        private int newest;

        protected override string Hint => "Swipe, or use the thumbstick. Same numbers join together";

        protected override void BuildField()
        {
            for (int i = 0; i < 16; i++)
            {
                labels[i] = Panel.Text(page, new Rect(20f + (Margin + i % 4 * Cell + 4f) * Scale, Top + (BoardTop + i / 4 * Cell + 4f) * Scale, (Cell - 8f) * Scale, (Cell - 8f) * Scale), "", 44f, color: white);
                labels[i].enabled = false;
            }
        }

        public override void Reset()
        {
            Array.Clear(tiles, 0, 16);
            Spawn();
            Spawn();
        }

        private void Spawn()
        {
            int empty = tiles.Count(tile => tile == 0), pick = Random.Range(0, empty);
            for (int i = 0; i < 16; i++)
                if (tiles[i] == 0 && pick-- == 0)
                    tiles[newest = i] = Random.value < 0.9f ? 1 : 2;
        }

        private static int At(int way, int row, int along) => way == 3 ? row * 4 + along : way == 1 ? row * 4 + 3 - along : way == 0 ? along * 4 + row : (3 - along) * 4 + row;

        public bool Slide(int way)
        {
            bool moved = false;
            for (int row = 0; row < 4; row++)
            {
                Array.Clear(line, 0, 4);
                int used = 0;
                bool open = false;
                for (int along = 0; along < 4; along++)
                {
                    int tile = tiles[At(way, row, along)];
                    if (tile == 0)
                        continue;
                    if (open && line[used - 1] == tile)
                    {
                        line[used - 1]++;
                        score += 1 << line[used - 1];
                        open = false;
                        continue;
                    }
                    line[used++] = tile;
                    open = true;
                }
                for (int along = 0; along < 4; along++)
                {
                    int at = At(way, row, along);
                    moved |= tiles[at] != line[along];
                    tiles[at] = line[along];
                }
            }
            return moved;
        }

        private bool Stuck()
        {
            for (int i = 0; i < 16; i++)
                if (tiles[i] == 0 || i % 4 < 3 && tiles[i] == tiles[i + 1] || i < 12 && tiles[i] == tiles[i + 4])
                    return false;
            return true;
        }

        public override void Turn(int way)
        {
            int before = score;
            if (!Slide(way))
                return;
            started = dirty = true;
            Sound(score > before ? "eat" : "hit");
            Spawn();
            if (Stuck())
                End();
        }

        protected override void Draw(PhoneCanvas canvas)
        {
            canvas.Fill(ToyKit.Rgb(48, 44, 42));
            canvas.Box(4f, BoardTop - 6f, 292f, 292f, ToyKit.Rgb(108, 98, 90), 12f);
            for (int i = 0; i < 16; i++)
            {
                int tile = tiles[i];
                float x = Margin + i % 4 * Cell + 4f, y = BoardTop + i / 4 * Cell + 4f;
                if (i == newest && tile > 0)
                    canvas.Box(x - 3f, y - 3f, Cell - 2f, Cell - 2f, ToyKit.Rgb(255, 255, 255), 10f);
                canvas.Box(x, y, Cell - 8f, Cell - 8f, tile == 0 ? ToyKit.Rgb(134, 124, 114) : colors[Mathf.Min(tile, colors.Length) - 1], 8f);
                labels[i].enabled = tile > 0;
                if (tile == 0)
                    continue;
                labels[i].color = tile < 3 ? new Color(0.35f, 0.3f, 0.27f) : white;
                labels[i].SetText("{0}", 1 << tile);
            }
        }
    }

    public sealed class PhoneBlocks : PhoneGame
    {
        public const int Across = 10, Down = 20;
        private const float Cell = 20.5f, Left = 5f, FieldTop = 5f;
        private static readonly int[] points = { 0, 100, 300, 500, 800 };
        private static readonly Color32[] colors = { ToyKit.Rgb(84, 206, 226), ToyKit.Rgb(244, 208, 76), ToyKit.Rgb(180, 104, 220), ToyKit.Rgb(112, 206, 102), ToyKit.Rgb(232, 84, 78), ToyKit.Rgb(88, 124, 232), ToyKit.Rgb(240, 156, 70) };
        // I O T S Z J L, four cells each around the one they turn on
        private static readonly Vector2Int[][] shapes =
        {
            Shape(-1, 0, 0, 0, 1, 0, 2, 0), Shape(0, 0, 1, 0, 0, 1, 1, 1), Shape(-1, 0, 0, 0, 1, 0, 0, -1), Shape(-1, 0, 0, 0, 0, -1, 1, -1), Shape(-1, -1, 0, -1, 0, 0, 1, 0), Shape(-1, -1, -1, 0, 0, 0, 1, 0), Shape(1, -1, -1, 0, 0, 0, 1, 0)
        };
        private static readonly Vector2Int[] kicks = { Vector2Int.zero, Vector2Int.right, Vector2Int.left, Vector2Int.down, new Vector2Int(2, 0), new Vector2Int(-2, 0), new Vector2Int(1, -1), new Vector2Int(-1, -1) };

        /// <summary>0 for empty, or the piece plus one.</summary>
        public readonly int[] cells = new int[Across * Down];
        private readonly Vector2Int[] piece = new Vector2Int[4], turned = new Vector2Int[4];
        private readonly List<int> bag = new List<int>();
        public Vector2Int place;
        public int kind, next, lines;
        private float fall, slide;
        private TextMeshProUGUI level;

        protected override string Hint => "Tap or trigger turns, swipe or thumbstick moves, swipe down drops";
        private int Level => lines / 10 + 1;

        private static Vector2Int[] Shape(params int[] at) => new[] { new Vector2Int(at[0], at[1]), new Vector2Int(at[2], at[3]), new Vector2Int(at[4], at[5]), new Vector2Int(at[6], at[7]) };

        protected override void BuildField()
        {
            Panel.Text(page, new Rect(306f, Top + 14f, 106f, 34f), "Next", 26f, color: faint);
            Panel.Text(page, new Rect(306f, Top + 180f, 106f, 34f), "Level", 26f, color: faint);
            level = Panel.Text(page, new Rect(306f, Top + 214f, 106f, 60f), "1", 50f, color: white);
        }

        public override void Reset()
        {
            Array.Clear(cells, 0, cells.Length);
            bag.Clear();
            lines = 0;
            next = Draw();
            Spawn();
        }

        // Every piece comes once before any comes again
        private int Draw()
        {
            if (bag.Count == 0)
                for (int i = 0; i < 7; i++)
                    bag.Add(i);
            int pick = Random.Range(0, bag.Count), drawn = bag[pick];
            bag.RemoveAt(pick);
            return drawn;
        }

        private void Spawn()
        {
            kind = next;
            next = Draw();
            shapes[kind].CopyTo(piece, 0);
            place = new Vector2Int(4, 1);
            fall = 0f;
            if (!Fits(piece, place))
                End();
        }

        private bool Fits(Vector2Int[] shape, Vector2Int at)
        {
            foreach (Vector2Int part in shape)
            {
                Vector2Int cell = part + at;
                if (cell.x < 0 || cell.x >= Across || cell.y >= Down || cell.y >= 0 && cells[cell.y * Across + cell.x] != 0)
                    return false;
            }
            return true;
        }

        public bool Move(int x, int y)
        {
            if (!Fits(piece, place + new Vector2Int(x, y)))
                return false;
            place += new Vector2Int(x, y);
            return dirty = started = true;
        }

        public void Rotate()
        {
            if (kind == 1)
                return;
            for (int i = 0; i < 4; i++)
                turned[i] = new Vector2Int(-piece[i].y, piece[i].x);
            foreach (Vector2Int kick in kicks)
            {
                if (!Fits(turned, place + kick))
                    continue;
                turned.CopyTo(piece, 0);
                place += kick;
                dirty = started = true;
                Sound("hop");
                return;
            }
        }

        public void Drop()
        {
            while (Move(0, 1))
                score++;
            Land();
        }

        private void Land()
        {
            foreach (Vector2Int part in piece)
            {
                Vector2Int cell = part + place;
                if (cell.y >= 0)
                    cells[cell.y * Across + cell.x] = kind + 1;
            }
            int cleared = 0;
            for (int row = Down - 1; row >= 0; row--)
            {
                bool full = true;
                for (int x = 0; x < Across; x++)
                    full &= cells[row * Across + x] != 0;
                if (full)
                {
                    cleared++;
                    continue;
                }
                if (cleared > 0)
                    Array.Copy(cells, row * Across, cells, (row + cleared) * Across, Across);
            }
            Array.Clear(cells, 0, cleared * Across);
            score += points[cleared] * Level;
            lines += cleared;
            Sound(cleared > 0 ? "good" : "hit");
            dirty = true;
            Spawn();
        }

        public override void Turn(int way)
        {
            if (way == 0)
                Rotate();
            else if (way == 2)
            {
                if (phone == null || phone.Flick != 2)
                    Drop();
            }
            else
                Move(way == 1 ? 1 : -1, 0);
        }

        public override void Tap(Vector2? at) => Rotate();

        public override void Step(float time)
        {
            Vector2 stick = phone != null ? phone.Stick : Vector2.zero;
            slide = Mathf.Abs(stick.x) > 0.6f ? slide + time : -0.12f;
            if (slide > 0.09f)
            {
                slide = 0f;
                Move(stick.x > 0f ? 1 : -1, 0);
            }
            fall += time;
            if (fall < (stick.y < -0.6f ? 0.04f : Mathf.Max(0.07f, 0.8f * Mathf.Pow(0.82f, Level - 1))))
                return;
            fall = 0f;
            if (!Move(0, 1))
                Land();
        }

        protected override void Draw(PhoneCanvas canvas)
        {
            canvas.Fill(ToyKit.Rgb(30, 32, 46));
            canvas.Box(Left - 2f, FieldTop - 2f, Across * Cell + 4f, Down * Cell + 4f, ToyKit.Rgb(76, 82, 116), 3f);
            canvas.Box(Left, FieldTop, Across * Cell, Down * Cell, ToyKit.Rgb(16, 17, 26));
            for (int i = 0; i < cells.Length; i++)
                Block(i % Across, i / Across, cells[i] == 0 ? ToyKit.Rgb(24, 26, 38) : ended ? ToyKit.Rgb(110, 114, 126) : colors[cells[i] - 1]);
            Vector2Int landing = place;
            while (!ended && Fits(piece, landing + Vector2Int.up))
                landing += Vector2Int.up;
            foreach (Vector2Int part in piece)
                Block(part.x + landing.x, part.y + landing.y, Color32.Lerp(ToyKit.Rgb(24, 26, 38), colors[kind], 0.3f));
            foreach (Vector2Int part in piece)
                Block(part.x + place.x, part.y + place.y, colors[kind]);
            canvas.Box(218f, 42f, 76f, 76f, ToyKit.Rgb(16, 17, 26), 8f);
            foreach (Vector2Int part in shapes[next])
                canvas.Box(248f + part.x * 16f - (next == 0 ? 8f : next == 1 ? 8f : 0f), 78f + part.y * 16f - (next == 0 || next == 1 ? 6f : 0f) - (next == 1 ? 8f : 0f), 15f, 15f, colors[next], 3f);
            level.SetText("{0}", Level);

            void Block(int x, int y, Color32 color)
            {
                if (y >= 0)
                    canvas.Box(Left + x * Cell + 0.75f, FieldTop + y * Cell + 0.75f, Cell - 1.5f, Cell - 1.5f, color, 3f);
            }
        }
    }

    public sealed class PhoneMines : PhoneGame
    {
        public const int Across = 7, Down = 10, Mines = 10;
        private const float Cell = 42f, Left = 3f;
        private static readonly Color[] colors = { white, new Color(0.13f, 0.36f, 0.85f), new Color(0.12f, 0.5f, 0.2f), new Color(0.82f, 0.16f, 0.14f), new Color(0.3f, 0.16f, 0.6f), new Color(0.55f, 0.2f, 0.1f), new Color(0.1f, 0.5f, 0.55f), Color.black, new Color(0.3f, 0.3f, 0.3f) };

        public readonly bool[] mine = new bool[Across * Down], open = new bool[Across * Down], flag = new bool[Across * Down];
        private readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[Across * Down];
        private readonly Stack<int> spread = new Stack<int>();
        private int cursor = -1;
        private float passed;
        private bool flagging;

        protected override string Hint => "Open every field without a mine. Thumbstick moves, trigger opens";
        protected override bool Timed => true;
        protected override bool Won => ended && !mine.Where((hidden, i) => hidden && open[i]).Any();

        protected override void BuildField()
        {
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i] = Panel.Text(page, new Rect(20f + (Left + i % Across * Cell) * Scale, Top + i / Across * Cell * Scale, Cell * Scale, Cell * Scale), "", 38f, color: white);
                labels[i].enabled = false;
            }
        }

        protected override void BuildButtons()
        {
            Panel.Button(page, new Rect(20f, 694f, 126f, 70f), "Restart", Again, height: 27f);
            Panel.Button(page, new Rect(157f, 694f, 126f, 70f), "Flag", () => flagging = !flagging, () => flagging, 27f);
            Panel.Button(page, new Rect(294f, 694f, 126f, 70f), "Games", () => phone.Open(PhoneIcons.Games), height: 27f);
        }

        public override void Reset()
        {
            Array.Clear(mine, 0, mine.Length);
            Array.Clear(open, 0, open.Length);
            Array.Clear(flag, 0, flag.Length);
            passed = 0f;
            cursor = -1;
            flagging = false;
        }

        // The mines are laid after the first tap, so that one is never a mine
        private void Lay(int safe)
        {
            started = true;
            for (int laid = 0; laid < Mines;)
            {
                int at = Random.Range(0, mine.Length);
                if (mine[at] || Mathf.Abs(at % Across - safe % Across) < 2 && Mathf.Abs(at / Across - safe / Across) < 2)
                    continue;
                mine[at] = true;
                laid++;
            }
        }

        public int Near(int at)
        {
            int count = 0;
            for (int y = -1; y < 2; y++)
                for (int x = -1; x < 2; x++)
                    if (Inside(at, x, y) && mine[at + y * Across + x])
                        count++;
            return count;
        }

        private static bool Inside(int at, int x, int y) => at % Across + x >= 0 && at % Across + x < Across && at / Across + y >= 0 && at / Across + y < Down;

        public void Dig(int at)
        {
            if (open[at] || flag[at])
                return;
            if (!started)
                Lay(at);
            dirty = true;
            if (mine[at])
            {
                for (int i = 0; i < mine.Length; i++)
                    open[i] |= mine[i];
                End();
                return;
            }
            Sound("hit");
            spread.Push(at);
            while (spread.Count > 0)
            {
                int now = spread.Pop();
                if (open[now])
                    continue;
                open[now] = true;
                flag[now] = false;
                if (Near(now) > 0)
                    continue;
                for (int y = -1; y < 2; y++)
                    for (int x = -1; x < 2; x++)
                        if (Inside(now, x, y) && !open[now + y * Across + x])
                            spread.Push(now + y * Across + x);
            }
            if (open.Count(done => done) < open.Length - Mines)
                return;
            score = Mathf.Max(1, Mathf.CeilToInt(passed));
            End(false);
            Sound("good");
        }

        public override void Tap(Vector2? at)
        {
            if (at.HasValue)
            {
                int x = Mathf.FloorToInt((at.Value.x - Left) / Cell), y = Mathf.FloorToInt(at.Value.y / Cell);
                if (x < 0 || y < 0 || x >= Across || y >= Down)
                    return;
                cursor = y * Across + x;
            }
            dirty = true;
            if (cursor < 0)
                cursor = Down / 2 * Across + Across / 2;
            else if (flagging && !open[cursor])
            {
                flag[cursor] = !flag[cursor];
                Sound("hop");
            }
            else
                Dig(cursor);
        }

        public override void Turn(int way)
        {
            // A swipe is a finger that slipped here, only the thumbstick moves the cursor
            if (phone != null && phone.Flick < 0)
                return;
            dirty = true;
            if (cursor < 0)
                cursor = Down / 2 * Across + Across / 2;
            else if (Inside(cursor, way == 1 ? 1 : way == 3 ? -1 : 0, way == 0 ? -1 : way == 2 ? 1 : 0))
                cursor += way == 0 ? -Across : way == 1 ? 1 : way == 2 ? Across : -1;
        }

        public override void Step(float time)
        {
            if (!started)
                return;
            passed += time;
            score = (int)passed;
        }

        protected override void Draw(PhoneCanvas canvas)
        {
            canvas.Fill(ToyKit.Rgb(52, 58, 70));
            for (int i = 0; i < open.Length; i++)
            {
                float x = Left + i % Across * Cell, y = i / Across * Cell;
                if (i == cursor)
                    canvas.Box(x - 1f, y - 1f, Cell + 2f, Cell + 2f, ToyKit.Rgb(255, 214, 72), 7f);
                canvas.Box(x + 2f, y + 2f, Cell - 4f, Cell - 4f, !open[i] ? ToyKit.Rgb(118, 146, 190) : mine[i] ? ToyKit.Rgb(224, 92, 80) : ToyKit.Rgb(220, 224, 232), 5f);
                int near = open[i] && !mine[i] ? Near(i) : 0;
                labels[i].enabled = near > 0;
                if (near > 0)
                {
                    labels[i].SetText("{0}", near);
                    labels[i].color = colors[near];
                }
                if (open[i] && mine[i])
                {
                    canvas.Line(x + 11f, y + 11f, x + 31f, y + 31f, 1.6f, ToyKit.Rgb(26, 28, 34));
                    canvas.Line(x + 31f, y + 11f, x + 11f, y + 31f, 1.6f, ToyKit.Rgb(26, 28, 34));
                    canvas.Disc(x + 21f, y + 21f, 9f, ToyKit.Rgb(26, 28, 34));
                    canvas.Disc(x + 18f, y + 18f, 2.5f, ToyKit.Rgb(240, 240, 240));
                }
                else if (flag[i])
                {
                    canvas.Box(x + 15f, y + 9f, 3f, 24f, ToyKit.Rgb(30, 32, 40));
                    canvas.Box(x + 17f, y + 9f, 15f, 12f, ToyKit.Rgb(228, 62, 54), 2f);
                }
            }
        }
    }

    public sealed class PhoneBreakout : PhoneGame
    {
        public const int Across = 7, Rows = 6;
        public const float PaddleY = 388f, PaddleWide = 64f, Radius = 6f, BrickWide = 40f, BrickHigh = 18f, BrickTop = 40f;
        private static readonly Color32[] colors = { ToyKit.Rgb(232, 84, 78), ToyKit.Rgb(240, 156, 70), ToyKit.Rgb(244, 208, 76), ToyKit.Rgb(112, 206, 102), ToyKit.Rgb(84, 180, 226), ToyKit.Rgb(160, 110, 226) };

        public readonly bool[] bricks = new bool[Across * Rows];
        public Vector2 ball, speed;
        public float paddle;
        public int lives, wave;
        private bool stuck;

        protected override string Hint => "Move with a finger or the thumbstick. Tap or trigger lets the ball go";
        private float Pace => 210f + wave * 25f;

        public override void Reset()
        {
            lives = 3;
            wave = 0;
            paddle = FieldWidth * 0.5f;
            Fill();
        }

        private void Fill()
        {
            for (int i = 0; i < bricks.Length; i++)
                bricks[i] = true;
            stuck = true;
        }

        public void Launch()
        {
            if (!stuck)
                return;
            stuck = false;
            started = true;
            speed = new Vector2(Random.Range(-0.4f, 0.4f), -1f).normalized * Pace;
            Sound("hop");
        }

        public override void Tap(Vector2? at) => Launch();
        protected override void Drag(Vector2 at) => paddle = Mathf.Clamp(at.x, PaddleWide * 0.5f, FieldWidth - PaddleWide * 0.5f);

        public override void Step(float time)
        {
            dirty = true;
            if (phone != null && Mathf.Abs(phone.Stick.x) > 0.15f)
                paddle = Mathf.Clamp(paddle + phone.Stick.x * 330f * time, PaddleWide * 0.5f, FieldWidth - PaddleWide * 0.5f);
            if (stuck)
            {
                ball = new Vector2(paddle, PaddleY - Radius);
                return;
            }
            // Small steps, so a fast ball never jumps over a brick
            int steps = Mathf.CeilToInt(speed.magnitude * time / 4f);
            for (int i = 0; i < steps && !stuck && !ended; i++)
                Fly(time / steps);
        }

        private void Fly(float time)
        {
            ball += speed * time;
            if (ball.x < Radius && speed.x < 0f || ball.x > FieldWidth - Radius && speed.x > 0f)
                speed.x = -speed.x;
            if (ball.y < Radius && speed.y < 0f)
                speed.y = -speed.y;
            if (speed.y > 0f && ball.y > PaddleY - Radius && ball.y < PaddleY + 10f && Mathf.Abs(ball.x - paddle) < PaddleWide * 0.5f + Radius)
            {
                float angle = Mathf.Clamp((ball.x - paddle) / (PaddleWide * 0.5f), -1f, 1f) * 58f * Mathf.Deg2Rad;
                speed = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * Pace;
                Sound("hit");
            }
            if (ball.y > FieldHeight + Radius)
            {
                stuck = true;
                if (--lives <= 0)
                    End();
                else
                    Sound("hit");
                return;
            }

            for (int i = 0; i < bricks.Length; i++)
            {
                if (!bricks[i])
                    continue;
                float left = 10f + i % Across * BrickWide, top = BrickTop + i / Across * BrickHigh;
                float dx = ball.x - Mathf.Clamp(ball.x, left, left + BrickWide), dy = ball.y - Mathf.Clamp(ball.y, top, top + BrickHigh);
                if (dx * dx + dy * dy > Radius * Radius)
                    continue;
                bricks[i] = false;
                score += (Rows - i / Across) * 5;
                Sound("eat");
                if (Mathf.Abs(dx) > Mathf.Abs(dy))
                    speed.x = Mathf.Abs(speed.x) * Mathf.Sign(dx);
                else
                    speed.y = dy == 0f ? -speed.y : Mathf.Abs(speed.y) * Mathf.Sign(dy);
                if (Array.IndexOf(bricks, true) >= 0)
                    return;
                wave++;
                Sound("good");
                Fill();
                return;
            }
        }

        protected override void Draw(PhoneCanvas canvas)
        {
            canvas.Fill(ToyKit.Rgb(18, 20, 34));
            for (int i = 0; i < bricks.Length; i++)
                if (bricks[i])
                    canvas.Box(11f + i % Across * BrickWide, BrickTop + i / Across * BrickHigh + 1f, BrickWide - 2f, BrickHigh - 2f, colors[i / Across], 3f);
            for (int i = 0; i < lives; i++)
                canvas.Disc(18f + i * 18f, 18f, 6f, ToyKit.Rgb(232, 84, 78));
            canvas.Box(paddle - PaddleWide * 0.5f, PaddleY, PaddleWide, 11f, ToyKit.Rgb(226, 230, 240), 5.5f);
            canvas.Disc(ball.x, ball.y, Radius, ToyKit.Rgb(255, 255, 255));
        }
    }

    /// <summary>The rules of Tic Tac Toe, or of dropping discs to get four in a row.</summary>
    public sealed class PhoneBoard
    {
        public readonly bool drop;
        public readonly int wide, high, need;
        public readonly byte[] cells;
        /// <summary>1 or 2, whose turn it is.</summary>
        public int Turn { get; private set; } = 1;
        public int Moves { get; private set; }
        /// <summary>0 while it goes on, 1 or 2 for a winner, 3 for a draw.</summary>
        public int Winner { get; private set; }
        public int Last { get; private set; } = -1;

        public PhoneBoard(bool drop)
        {
            this.drop = drop;
            (wide, high, need) = drop ? (7, 6, 4) : (3, 3, 3);
            cells = new byte[wide * high];
        }

        /// <summary>Where a move ends up, or -1. A move is a column when discs drop, otherwise a cell.</summary>
        public int Cell(int move)
        {
            if (move < 0 || move >= (drop ? wide : cells.Length))
                return -1;
            if (!drop)
                return cells[move] == 0 ? move : -1;
            for (int row = high - 1; row >= 0; row--)
                if (cells[row * wide + move] == 0)
                    return row * wide + move;
            return -1;
        }

        public bool Play(int move)
        {
            int cell = Winner == 0 ? Cell(move) : -1;
            if (cell < 0)
                return false;
            cells[cell] = (byte)Turn;
            Moves++;
            Last = cell;
            Winner = Row(cell, Turn, null) ? Turn : Moves == cells.Length ? 3 : 0;
            Turn = 3 - Turn;
            return true;
        }

        /// <summary>Whether this cell is part of enough in a row, and which cells those are.</summary>
        public bool Row(int cell, int side, List<int> found)
        {
            for (int way = 0; way < 4; way++)
            {
                int stepX = way == 1 ? 0 : 1, stepY = way == 0 ? 0 : way == 3 ? -1 : 1, x = cell % wide, y = cell / wide;
                while (Owns(x - stepX, y - stepY, side))
                {
                    x -= stepX;
                    y -= stepY;
                }
                int length = 0;
                while (Owns(x + stepX * length, y + stepY * length, side))
                    length++;
                if (length < need)
                    continue;
                for (int i = 0; found != null && i < length; i++)
                    found.Add((y + stepY * i) * wide + x + stepX * i);
                return true;
            }
            return false;
        }

        private bool Owns(int x, int y, int side) => x >= 0 && y >= 0 && x < wide && y < high && cells[y * wide + x] == side;

        /// <summary>A good move for whose turn it is. It slips now and then, so it can be beaten.</summary>
        public int Think(int depth, float slip)
        {
            int moves = drop ? wide : cells.Length, best = -1, top = int.MinValue, ties = 0;
            bool careless = Random.value < slip;
            for (int i = 0; i < moves; i++)
            {
                int cell = Cell(i);
                if (cell < 0)
                    continue;
                int value = careless ? 0 : Try(cell, Turn, depth, -10000, 10000);
                if (value > top)
                    (top, best, ties) = (value, i, 1);
                else if (value == top && Random.Range(0, ++ties) == 0)
                    best = i;
            }
            return best;
        }

        private int Try(int cell, int side, int depth, int low, int high_)
        {
            cells[cell] = (byte)side;
            int value = drop ? 3 - Mathf.Abs(cell % wide - 3) : 0;
            if (Row(cell, side, null))
                value = 1000 + depth;
            else if (depth > 0)
            {
                int answer = int.MinValue, floor = -high_ + value, moves = drop ? wide : cells.Length;
                for (int i = 0; i < moves; i++)
                {
                    // From the middle out, the best moves are there and the rest is skipped sooner
                    int reply = Cell(drop ? 3 + (i % 2 == 0 ? i / 2 : -(i + 1) / 2) : i);
                    if (reply < 0)
                        continue;
                    answer = Mathf.Max(answer, Try(reply, 3 - side, depth - 1, Mathf.Max(floor, answer), -low + value));
                    if (answer >= -low + value)
                        break;
                }
                if (answer > int.MinValue)
                    value -= answer;
            }
            cells[cell] = 0;
            return value;
        }
    }

    /// <summary>A board game for two, against the phone or someone else who has one.</summary>
    public sealed class PhoneDuel : PhoneApp
    {
        private static readonly Color32 mineColor = ToyKit.Rgb(244, 208, 76), theirColor = ToyKit.Rgb(232, 84, 78);

        private readonly bool drop;
        private readonly List<int> row = new List<int>();
        private PhoneBoard own;
        private TextMeshProUGUI state, against;
        private int cursor = -1;
        private float thinkAt;
        private bool dirty, wasOver;

        public PhoneDuel(bool drop) => this.drop = drop;

        private bool Online => Link.Duel != null && Link.Duel.drop == drop;
        private PhoneBoard Board => Online ? Link.Duel : own;
        private int Side => Online ? Link.DuelSide : 1;
        private float Cell => drop ? 41f : 94f;
        private float Left => (PhoneGame.FieldWidth - Board.wide * Cell) * 0.5f;
        private float Up => (PhoneGame.FieldHeight - Board.high * Cell) * 0.5f;

        public override void Build()
        {
            against = Panel.Text(page, new Rect(20f, 58f, 400f, 32f), "", 25f, color: faint);
            against.richText = false;
            state = Panel.Text(page, new Rect(20f, 86f, 400f, 44f), "", 34f, color: white);
            state.richText = false;
            phone.Field.Show(Panel, page, new Rect(20f, 134f, 400f, 560f));
            Panel.Button(page, new Rect(20f, 706f, 194f, 58f), "Play a Person", () => phone.App<PhonePeople>(PhoneIcons.People).Pick(Against), height: 26f);
            Panel.Button(page, new Rect(226f, 706f, 194f, 58f), "Restart", Restart, height: 26f);
            Panel.Button(page, new Rect(20f, 772f, 400f, 54f), "Games", () => phone.Open(PhoneIcons.Games), height: 26f);
        }

        /// <summary>Asks someone to play this. It shows up on their phone.</summary>
        public void Against(int actor)
        {
            Link.Invite(actor, drop);
            phone.Open(this);
        }

        private void Restart()
        {
            if (Online && Link.Duel.Winner != 0)
                Link.Invite(Link.DuelWith, drop);
            else
            {
                if (Online || Link.Inviting != 0)
                    Link.QuitDuel();
                own = new PhoneBoard(drop);
                thinkAt = 0f;
            }
            Changed();
        }

        public override void Open()
        {
            own ??= new PhoneBoard(drop);
            Changed();
        }

        /// <summary>Something happened to the game over the network.</summary>
        public void Changed()
        {
            PhoneBoard duel = Link.Duel;
            if (duel != null && duel.drop == drop)
            {
                bool open = page != null && page.gameObject.activeSelf;
                if (duel.Moves == 0 && !open)
                    phone.Open(this);
                else if (!open && duel.Turn == Link.DuelSide && duel.Winner == 0)
                    phone.Toast(Link.Find(Link.DuelWith)?.name ?? "", "Your turn", () => phone.Open(this));
                phone.Sound("hop", 0.3f);
            }
            if (page == null)
                return;
            dirty = true;
            cursor = -1;
        }

        public override void Update()
        {
            PhoneBoard board = Board;
            if (board == null || phone.Covered)
                return;
            bool mine = board.Winner == 0 && board.Turn == Side && Link.Inviting == 0;
            if (mine)
                Hands(board);
            else if (!Online && board.Winner == 0 && Link.Inviting == 0)
            {
                if (thinkAt == 0f)
                    thinkAt = Time.unscaledTime + 0.6f;
                else if (Time.unscaledTime > thinkAt)
                {
                    thinkAt = 0f;
                    board.Play(board.Think(drop ? 5 : 8, drop ? 0.08f : 0.25f));
                    phone.Sound("hit", 0.3f);
                    dirty = true;
                }
            }
            if (!dirty)
                return;
            dirty = false;
            Write(board);
            Draw(board, phone.Field);
            phone.Field.Apply();
        }

        private void Hands(PhoneBoard board)
        {
            int move = -1;
            if (phone.Finger(out Vector2 spot, out bool began) && began)
            {
                int x = Mathf.FloorToInt(((spot.x - 20f) * 0.75f - Left) / Cell), y = Mathf.FloorToInt(((spot.y - 134f) * 0.75f - Up) / Cell);
                if (x >= 0 && x < board.wide && y >= 0 && y < board.high)
                    move = drop ? x : y * board.wide + x;
            }
            if (phone.Flick >= 0)
            {
                int middle = drop ? 3 : 4;
                int x = cursor < 0 ? middle % board.wide : cursor % board.wide + (phone.Flick == 1 ? 1 : phone.Flick == 3 ? -1 : 0), y = drop ? 0 : cursor < 0 ? 1 : cursor / board.wide + (phone.Flick == 2 ? 1 : phone.Flick == 0 ? -1 : 0);
                cursor = Mathf.Clamp(y, 0, board.high - 1) * board.wide + Mathf.Clamp(x, 0, board.wide - 1);
                dirty = true;
            }
            if (phone.TriggerNow && cursor >= 0)
                move = cursor;
            if (move < 0 || !(Online ? Link.Move(move) : board.Play(move)))
                return;
            phone.Sound("hit", 0.3f);
            dirty = true;
        }

        private void Write(PhoneBoard board)
        {
            string name = Link.Inviting != 0 ? Link.Find(Link.Inviting)?.name : Online ? Link.Find(Link.DuelWith)?.name : "the phone";
            Show(against, $"Against {name}");
            Show(state, Link.Inviting != 0 ? "Waiting for an answer" : board.Winner == 3 ? "A draw" : board.Winner == Side ? "You won!" : board.Winner != 0 ? "You lost" : board.Turn == Side ? "Your turn" : Online ? "Their turn" : "Thinking...");
            bool over = board.Winner != 0;
            if (over && !wasOver)
                phone.Sound(board.Winner == Side ? "good" : "bad", 0.4f);
            wasOver = over;
        }

        private void Draw(PhoneBoard board, PhoneCanvas canvas)
        {
            canvas.Fill(drop ? ToyKit.Rgb(22, 26, 44) : ToyKit.Rgb(26, 40, 50));
            float cell = Cell, left = Left, up = Up;
            row.Clear();
            if (board.Winner == 1 || board.Winner == 2)
                board.Row(board.Last, board.Winner, row);
            if (drop)
                canvas.Box(left - 5f, up - 5f, board.wide * cell + 10f, board.high * cell + 10f, ToyKit.Rgb(46, 92, 200), 12f);
            else
                for (int i = 1; i < 3; i++)
                {
                    canvas.Line(left + i * cell, up + 6f, left + i * cell, up + 3f * cell - 6f, 3f, ToyKit.Rgb(150, 176, 190));
                    canvas.Line(left + 6f, up + i * cell, left + 3f * cell - 6f, up + i * cell, 3f, ToyKit.Rgb(150, 176, 190));
                }
            if (cursor >= 0 && drop)
                canvas.Disc(left + (cursor % board.wide + 0.5f) * cell, up - 26f, 13f, mineColor);
            else if (cursor >= 0)
                canvas.Box(left + cursor % 3 * cell + 8f, up + cursor / 3 * cell + 8f, cell - 16f, cell - 16f, ToyKit.Rgb(52, 76, 92), 10f);

            for (int i = 0; i < board.cells.Length; i++)
            {
                float x = left + (i % board.wide + 0.5f) * cell, y = up + (i / board.wide + 0.5f) * cell;
                int owner = board.cells[i];
                Color32 color = owner == Side ? mineColor : theirColor;
                bool wins = row.Contains(i);
                if (drop)
                {
                    if (wins || i == board.Last)
                        canvas.Disc(x, y, 19f, wins ? ToyKit.Rgb(255, 255, 255) : ToyKit.Rgb(150, 180, 240));
                    canvas.Disc(x, y, 16.5f, owner == 0 ? ToyKit.Rgb(20, 40, 96) : color);
                    continue;
                }
                if (wins)
                    canvas.Box(x - cell * 0.42f, y - cell * 0.42f, cell * 0.84f, cell * 0.84f, ToyKit.Rgb(66, 100, 96), 12f);
                if (owner == 1)
                {
                    canvas.Line(x - 24f, y - 24f, x + 24f, y + 24f, 6f, color);
                    canvas.Line(x + 24f, y - 24f, x - 24f, y + 24f, 6f, color);
                }
                else if (owner == 2)
                {
                    canvas.Disc(x, y, 31f, color);
                    canvas.Disc(x, y, 19f, wins ? ToyKit.Rgb(66, 100, 96) : i == cursor ? ToyKit.Rgb(52, 76, 92) : ToyKit.Rgb(26, 40, 50));
                }
            }
        }
    }
}
