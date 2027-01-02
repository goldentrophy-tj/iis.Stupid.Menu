/*
 * ii's Stupid Menu  Modules/Classes/Sports/Darts.cs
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
using iiMenu.Libraries.Audio;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;

namespace iiMenu.Modules.Classes.Sports
{
    /// <summary>What a place on the board is worth, and what that does to a score.</summary>
    public static class DartScore
    {
        public static readonly int[] Order = { 20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5 };
        // From the middle out, in millimeters of a real board
        public const float Bull = 6.35f, Outer = 15.9f, TripleIn = 99f, TripleOut = 107f, DoubleIn = 162f, DoubleOut = 170f, Edge = 225.5f;
        public static readonly string[] GameNames = { "501", "301", "Most Points" };
        private static readonly int[] starts = { 501, 301, 0 };
        public const int Rounds = 7;

        /// <summary>x goes right and y up, seen from the front.</summary>
        public static int Worth(float x, float y, out int times)
        {
            float away = Mathf.Sqrt(x * x + y * y);
            times = 1;
            if (away <= Bull)
            {
                times = 2;
                return 25;
            }
            if (away <= Outer)
                return 25;
            if (away > DoubleOut)
            {
                times = 0;
                return 0;
            }
            if (away >= DoubleIn)
                times = 2;
            else if (away >= TripleIn && away <= TripleOut)
                times = 3;
            return Order[Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(x, y) * Mathf.Rad2Deg + 9f, 360f) / 18f) % 20];
        }

        public static int First(int game) => starts[game];

        /// <summary>True when the turn is over at once. A bust gives back what there was before the turn.</summary>
        public static bool Hit(int game, bool doubleOut, int before, ref int score, int points, int times, out bool won, out bool bust)
        {
            won = bust = false;
            if (game == 2)
            {
                score += points * times;
                return false;
            }
            int left = score - points * times;
            bust = left < 0 || doubleOut && (left == 1 || left == 0 && times != 2);
            won = left == 0 && !bust;
            score = bust ? before : left;
            return won || bust;
        }
    }

    public sealed class DartBoard : SportSpot
    {
        public static int Game;
        public static bool DoubleOut;
        // A bit bigger than a real one, to make up for a controller not being a dart
        private const float Bigger = 1.25f, Gravity = 6f, Line = 2.37f, Side = 0.34f;

        private sealed class Flight
        {
            public Transform dart;
            public Vector3 from, speed, land;
            public float time, until;
        }

        private readonly List<int> scores = new List<int>(), turnsPlayed = new List<int>();
        private int game, left = 3, before, count, winner = -1;
        private bool doubles;
        private string last = "";
        private readonly List<Vector2> stuck = new List<Vector2>();
        private readonly List<Flight> flights = new List<Flight>();
        private readonly List<Transform> darts = new List<Transform>();
        private readonly ToyGrab grab = new ToyGrab { half = new Vector3(0.01f, 0.01f, 0.07f) };
        private Transform hand;
        private bool holding;
        private int shown = -1, mineThrown;
        private TextMeshProUGUI head;
        private readonly TextMeshProUGUI[] rows = new TextMeshProUGUI[6];
        private static Mesh dartMesh;

        public DartBoard(Sport sport, int owner) : base(sport, owner)
        {
            game = Game;
            doubles = DoubleOut;
            Build();
        }

        protected override bool CanJoin => winner < 0 && stuck.Count == 0 && turnsPlayed.TrueForAll(played => played < 2);

        protected override void PlaceAhead(out Vector3 at, out Vector3 forward)
        {
            at = ToyProp.Ahead(0f, Line, out forward);
            // The board hangs at the height of your eyes, over the ground or next to where you are
            at.y = Mathf.Max(at.y + 0.75f * ToyPlayer.Scale, ToyPlayer.Head.y - 0.05f * ToyPlayer.Scale);
        }

        #region Looks

        private static Vector3 Ring(float degrees, float millimeters, float front) => new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad) * millimeters * Bigger / 1000f, Mathf.Cos(degrees * Mathf.Deg2Rad) * millimeters * Bigger / 1000f, front);

        private void Build()
        {
            Color32 black = ToyKit.Rgb(28, 28, 30), cream = ToyKit.Rgb(232, 216, 178), red = ToyKit.Rgb(204, 40, 42), green = ToyKit.Rgb(24, 128, 70), wire = ToyKit.Rgb(190, 194, 200), post = ToyKit.Rgb(92, 62, 42);
            ToyMesh mesh = new ToyMesh();
            void Arc(float from, float to, float inside, float outside, Color32 color, float front)
            {
                const int steps = 3;
                for (int i = 0; i < steps; i++)
                {
                    float a = Mathf.Lerp(from, to, i / (float)steps), b = Mathf.Lerp(from, to, (i + 1f) / steps);
                    mesh.Quad(Ring(a, inside, front), Ring(a, outside, front), Ring(b, outside, front), Ring(b, inside, front), color, true);
                }
            }
            for (int i = 0; i < 20; i++)
            {
                float a = i * 18f - 9f, b = a + 18f;
                Color32 field = i % 2 == 0 ? black : cream, ring = i % 2 == 0 ? red : green;
                Arc(a, b, DartScore.Outer, DartScore.TripleIn, field, 0f);
                Arc(a, b, DartScore.TripleIn, DartScore.TripleOut, ring, 0f);
                Arc(a, b, DartScore.TripleOut, DartScore.DoubleIn, field, 0f);
                Arc(a, b, DartScore.DoubleIn, DartScore.DoubleOut, ring, 0f);
                Arc(a, b, DartScore.DoubleOut, DartScore.Edge, black, 0f);
                Arc(a, b, DartScore.Bull, DartScore.Outer, green, 0f);
                Arc(a, b, 0f, DartScore.Bull, red, 0f);
                Arc(a - 0.25f, a + 0.25f, DartScore.Outer, DartScore.DoubleOut, wire, -0.0008f);
                foreach (float line in new[] { DartScore.Bull, DartScore.Outer, DartScore.TripleIn, DartScore.TripleOut, DartScore.DoubleIn, DartScore.DoubleOut })
                    Arc(a, b, line - 0.5f, line + 0.5f, wire, -0.0008f);
            }
            mesh.Tube(Vector3.forward * 0.001f, Vector3.forward * 0.04f, DartScore.Edge * Bigger / 1000f, DartScore.Edge * Bigger / 1000f, black, 40);
            mesh.Box(new Vector3(0f, 0f, 0.055f), new Vector3(0.8f, 0.8f, 0.03f), post);
            mesh.Tube(new Vector3(0f, -0.4f, 0.055f), new Vector3(0f, -1.1f, 0.055f), 0.03f, 0.03f, post, 8);
            mesh.Tube(new Vector3(Side, -0.45f, -Line + 0.45f), new Vector3(Side, -1.1f, -Line + 0.45f), 0.02f, 0.03f, post, 8);
            mesh.Box(new Vector3(Side, -0.44f, -Line + 0.45f), new Vector3(0.16f, 0.02f, 0.16f), post);
            mesh.Make("Board", root.transform);
            for (int i = 0; i < 20; i++)
            {
                TextMeshPro number = new GameObject("Number").AddComponent<TextMeshPro>();
                number.transform.SetParent(root.transform, false);
                number.transform.localPosition = Ring(i * 18f, 198f, -0.002f);
                number.rectTransform.sizeDelta = new Vector2(0.1f, 0.06f);
                number.alignment = TextAlignmentOptions.Center;
                number.fontSize = 0.38f;
                number.color = Color.white;
                number.text = DartScore.Order[i].ToString();
            }
            if (dartMesh == null)
            {
                ToyMesh dart = new ToyMesh();
                dart.Tube(Vector3.zero, Vector3.back * 0.032f, 0.0006f, 0.0013f, wire, 6).Tube(Vector3.back * 0.032f, Vector3.back * 0.082f, 0.0034f, 0.0038f, ToyKit.Rgb(170, 140, 70), 8).Tube(Vector3.back * 0.082f, Vector3.back * 0.125f, 0.002f, 0.002f, black, 6);
                for (int i = 0; i < 2; i++)
                    dart.At(Vector3.back * 0.135f, new Vector3(0f, 0f, i * 90f + 45f)).Box(Vector3.zero, new Vector3(0.036f, 0.0008f, 0.034f), red, 0.35f);
                dartMesh = dart.Build();
            }
            for (int i = 0; i < 3; i++)
                darts.Add(Part("Dart", root.transform, dartMesh, ToyKit.Solid).transform);
            hand = Part("Next", root.transform, dartMesh, ToyKit.Solid).transform;
            grab.center = Vector3.back * 0.06f;

            panel = new ToyPanel("Scores", root.transform, new Vector2(700f, 760f), 0.7f);
            panel.root.localPosition = new Vector3(-0.86f, 0.02f, -0.1f);
            panel.root.localRotation = Quaternion.Euler(0f, -24f, 0f);
            Transform page = panel.Page("Page");
            panel.Box(page, new Rect(0f, 0f, 700f, 760f), corner: 26f);
            head = panel.Text(page, new Rect(20f, 10f, 660f, 110f), "", 44f);
            for (int i = 0; i < 6; i++)
                rows[i] = panel.Text(page, new Rect(40f, 124f + i * 68f, 620f, 64f), "", 44f, TextAlignmentOptions.Left);
            panel.Button(page, new Rect(20f, 540f, 320f, 96f), "New Game", () => { if (Mine) Ask(Start); }, null, 38f);
            panel.Button(page, new Rect(360f, 540f, 320f, 96f), "Skip Player", () => { if (Mine) Ask(Skip); }, null, 38f);
            panel.Button(page, new Rect(20f, 648f, 660f, 96f), "Leave Game", () => Ask(Quit), null, 38f);
        }

        protected override void Draw()
        {
            for (int i = 0; i < 6; i++)
                ToyPlayer.StyleText(rows[i], i >= players.Count ? "" : $"{(i == turn && winner < 0 ? "> " : "")}{Name(i)}  {scores[i]}");
            string now = winner >= 0 && winner < players.Count ? $"{Name(winner)} won" : players.Count == 0 ? "Take a dart to play" : Current == SportsNet.Me ? $"Your turn, {left} left" : $"{Name(turn)} throws";
            ToyPlayer.StyleText(head, $"{DartScore.GameNames[game]}{(doubles && game < 2 ? ", double out" : "")}\n{now}{(last.Length > 0 ? ". " + last : "")}");
        }

        #endregion

        #region The game

        protected override void Restart()
        {
            if (Mine)
                (game, doubles) = (Game, DoubleOut);
            scores.Clear();
            turnsPlayed.Clear();
            for (int i = 0; i < players.Count; i++)
                Added();
            stuck.Clear();
            left = 3;
            winner = -1;
            before = DartScore.First(game);
            count++;
            last = "";
        }

        protected override void Added()
        {
            scores.Add(DartScore.First(game));
            turnsPlayed.Add(0);
            before = DartScore.First(game);
        }

        protected override void Dropped(int player, bool playing)
        {
            scores.RemoveAt(player);
            turnsPlayed.RemoveAt(player);
            if (winner == player)
                winner = -1;
            else if (winner > player)
                winner--;
            if (playing)
            {
                left = 3;
                stuck.Clear();
                before = players.Count > 0 ? scores[turn] : 0;
            }
        }

        protected override void Skipped()
        {
            if (winner >= 0)
                return;
            scores[turn] = left < 3 && game < 2 ? before : scores[turn];
            Pass();
        }

        private void Pass()
        {
            turnsPlayed[turn]++;
            turn = (turn + 1) % players.Count;
            left = 3;
            before = scores[turn];
            if (game != 2 || !turnsPlayed.TrueForAll(played => played >= DartScore.Rounds))
                return;
            winner = 0;
            for (int i = 1; i < scores.Count; i++)
                if (scores[i] > scores[winner])
                    winner = i;
        }

        private Vector3 flewFrom, flewSpeed;

        protected override bool Played(int player, BinaryReader reader)
        {
            Vector3 from = Vector(reader, 20f), speed = Vector(reader, 30f);
            short x = reader.ReadInt16(), y = reader.ReadInt16();
            if (winner >= 0 || speed.z < 0.1f || from.z > -0.05f)
                return false;
            if (left == 3)
                stuck.Clear();
            (flewFrom, flewSpeed) = (from, speed);
            stuck.Add(new Vector2(x, y) / 10f);
            count++;
            left--;
            int points = DartScore.Worth(x / 10f, y / 10f, out int times), score = scores[player];
            bool over = DartScore.Hit(game, doubles, before, ref score, points, times, out bool won, out bool bust);
            scores[player] = score;
            last = bust ? "Bust" : times == 0 ? "Missed" : points == 25 ? times == 2 ? "Bullseye" : "25" : times == 3 ? $"Triple {points}" : times == 2 ? $"Double {points}" : points.ToString();
            if (won)
                winner = player;
            else if (over || left == 0)
                Pass();
            return true;
        }

        protected override void Pack(BinaryWriter writer)
        {
            writer.Write((byte)game);
            writer.Write(doubles);
            writer.Write((byte)left);
            writer.Write((sbyte)winner);
            writer.Write(count);
            writer.Write(last);
            for (int i = 0; i < players.Count; i++)
            {
                writer.Write((short)scores[i]);
                writer.Write((byte)turnsPlayed[i]);
            }
            writer.Write((byte)stuck.Count);
            foreach (Vector2 one in stuck)
            {
                writer.Write((short)Mathf.RoundToInt(one.x * 10f));
                writer.Write((short)Mathf.RoundToInt(one.y * 10f));
            }
            Write(writer, flewFrom);
            Write(writer, flewSpeed);
        }

        protected override void Unpack(BinaryReader reader)
        {
            int kind = reader.ReadByte();
            bool twice = reader.ReadBoolean();
            int darts = reader.ReadByte(), won = reader.ReadSByte(), now = reader.ReadInt32();
            string text = reader.ReadString();
            if (kind >= DartScore.GameNames.Length || darts > 3 || won >= players.Count || text.Length > 20)
                throw new InvalidDataException("Bad darts packet");
            scores.Clear();
            turnsPlayed.Clear();
            for (int i = 0; i < players.Count; i++)
            {
                scores.Add(reader.ReadInt16());
                turnsPlayed.Add(reader.ReadByte());
            }
            int hits = reader.ReadByte();
            if (hits > 3)
                throw new InvalidDataException("Bad darts packet");
            stuck.Clear();
            for (int i = 0; i < hits; i++)
                stuck.Add(new Vector2(reader.ReadInt16(), reader.ReadInt16()) / 10f);
            flewFrom = Vector(reader, 20f);
            flewSpeed = Vector(reader, 30f);
            (game, doubles, left, winner, count, last) = (kind, twice, darts, Mathf.Max(-1, won), now, text.Replace("<", ""));
        }

        #endregion

        #region Throwing

        public override void Remove()
        {
            grab.Release();
            base.Remove();
        }

        public override void Watch(BinaryReader reader) { }

        private static Vector3 Landed(Vector2 at) => new Vector3(at.x * Bigger / 1000f, at.y * Bigger / 1000f, new Vector2(at.x, at.y).magnitude <= DartScore.Edge ? 0.012f : 0.05f);

        private static bool Flies(Vector3 from, Vector3 speed, out Vector3 land, out float time)
        {
            time = -from.z / Mathf.Max(speed.z, 0.01f);
            land = from + speed * time + Vector3.down * (Gravity * 0.5f * time * time);
            return speed.z > 1f && from.z < -0.3f;
        }

        protected override void Frame(bool near)
        {
            if (shown != count)
            {
                // Your own dart is already on its way
                bool flying = shown >= 0 && stuck.Count > 0 && stuck.Count <= 3 && mineThrown == 0;
                shown = count;
                if (flying)
                    Fly(stuck.Count - 1, flewFrom, flewSpeed, Landed(stuck[stuck.Count - 1]));
                mineThrown = 0;
                Settle();
            }

            bool mayThrow = near && MyTurn && winner < 0 && mineThrown == 0 && flights.Count == 0;
            bool was = grab.Hand >= 0;
            if (was || mayThrow)
                grab.Update(hand, mayThrow);
            if (grab.Hand >= 0)
                holding = true;
            else if (holding)
            {
                holding = false;
                Throw(hand.localPosition, Quaternion.Inverse(root.transform.rotation) * grab.Velocity / scale * 1.45f);
            }
            else if (mayThrow && Sport.Desktop && Away < 6f * scale)
            {
                bool go = Sport.Wind(out float strength);
                Ray ray = Sport.MouseRay;
                Vector3 from = root.transform.InverseTransformPoint(ray.origin), way = Quaternion.Inverse(root.transform.rotation) * ray.direction;
                // Full strength goes where you point, less drops
                if (go && way.z > 0.2f)
                    Throw(new Vector3(from.x, from.y - 0.05f, Mathf.Clamp(from.z, -Line, -0.5f)), (from + way * (-from.z / way.z) - new Vector3(from.x, from.y - 0.05f, Mathf.Clamp(from.z, -Line, -0.5f))).normalized * (5f + 11f * strength));
            }
            if (!holding)
                hand.SetLocalPositionAndRotation(new Vector3(Side, -0.4f, -Line + 0.52f), Quaternion.identity);
            bool ready = holding || mayThrow;
            if (hand.gameObject.activeSelf != ready)
                hand.gameObject.SetActive(ready);

            for (int i = flights.Count - 1; i >= 0; i--)
            {
                Flight flight = flights[i];
                flight.time += Time.deltaTime;
                float part = Mathf.Clamp01(flight.time / flight.until), time = part * flight.until;
                Vector3 drop = Vector3.down * (Gravity * 0.5f), end = flight.from + flight.speed * flight.until + drop * (flight.until * flight.until);
                flight.dart.localPosition = flight.from + flight.speed * time + drop * (time * time) + (flight.land - end) * part;
                flight.dart.localRotation = Quaternion.LookRotation(flight.speed + drop * (2f * time));
                if (part < 1f)
                    continue;
                flights.RemoveAt(i);
                ToyWorld.Play("thud", flight.dart.position, 0.35f, 2f, SharedSounds.Toys);
            }
        }

        private void Fly(int index, Vector3 from, Vector3 speed, Vector3 land)
        {
            Transform dart = darts[index];
            dart.gameObject.SetActive(true);
            flights.RemoveAll(flight => flight.dart == dart);
            flights.Add(new Flight { dart = dart, from = from, speed = speed, land = land, until = Mathf.Max(0.05f, -from.z / Mathf.Max(0.1f, speed.z)) });
        }

        private void Settle()
        {
            for (int i = 0; i < darts.Count; i++)
            {
                bool used = i < stuck.Count;
                if (darts[i].gameObject.activeSelf != used)
                    darts[i].gameObject.SetActive(used);
                Transform dart = darts[i];
                if (used && !flights.Exists(flight => flight.dart == dart))
                    dart.SetLocalPositionAndRotation(Landed(stuck[i]), Quaternion.Euler(6f, 0f, 0f));
            }
        }

        private void Throw(Vector3 from, Vector3 speed)
        {
            speed = new Vector3(Mathf.Clamp(speed.x, -15f, 15f), Mathf.Clamp(speed.y, -10f, 10f), Mathf.Min(speed.z, 20f));
            if (!Flies(from, speed, out Vector3 land, out _))
                return;
            short x = (short)Mathf.Clamp(Mathf.RoundToInt(land.x * 10000f / Bigger), -30000, 30000), y = (short)Mathf.Clamp(Mathf.RoundToInt(land.y * 10000f / Bigger), -30000, 30000);
            mineThrown = 1;
            ToyWorld.Play("swing", hand.position, 0.25f, 1.7f, SharedSounds.Toys);
            Fly(left == 3 ? 0 : Mathf.Min(2, 3 - left), from, speed, Landed(new Vector2(x, y) / 10f));
            if (left == 3)
                for (int i = 1; i < 3; i++)
                    darts[i].gameObject.SetActive(false);
            Ask(Play, writer =>
            {
                Write(writer, from);
                Write(writer, speed);
                writer.Write(x);
                writer.Write(y);
            });
        }

        #endregion
    }
}
