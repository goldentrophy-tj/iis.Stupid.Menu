/*
 * ii's Stupid Menu  Modules/Classes/Sports/MiniGolf.cs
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
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using Valve.Newtonsoft.Json;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Classes
{
    public sealed class GolfCourse
    {
        public const int MostHoles = 18;

        public string name = "", map = "";
        public float scale = 1f;
        /// <summary>Six numbers for every hole: where the ball starts and where the hole is.</summary>
        public List<float[]> holes = new List<float[]>();

        public static Vector3 Tee(float[] hole) => new Vector3(hole[0], hole[1], hole[2]);
        public static Vector3 Cup(float[] hole) => new Vector3(hole[3], hole[4], hole[5]);
        public static int Par(float[] hole) => Mathf.Clamp(2 + Mathf.RoundToInt((Cup(hole) - Tee(hole)).magnitude / 7f), 2, 7);

        public static bool Fine(GolfCourse course) => course != null && course.holes != null && course.holes.Count > 0 && course.holes.Count <= MostHoles && course.scale >= 0.2f && course.scale <= 6f &&
            course.holes.All(hole => hole != null && hole.Length == 6 && hole.All(number => Mathf.Abs(number) < 50000f));
    }

    public sealed class GolfGreen : SportSpot
    {
        public const int MostStrokes = 12;

        private GolfCourse course = new GolfCourse();
        private readonly List<int[]> strokes = new List<int[]>();
        private readonly List<Vector3> rests = new List<Vector3>();
        private readonly List<bool> done = new List<bool>();
        private int hole, round;
        private bool over;
        private string last = "";

        private readonly Transform[] balls = new Transform[6];
        private Transform tee, cup, putter, shaft, aim;
        private TextMeshPro sign;
        private TextMeshProUGUI head;
        private readonly TextMeshProUGUI[] rows = new TextMeshProUGUI[6];
        private GolfBall ball;
        private bool rolling;
        private int seen = -1, played = -1;
        private Vector3 watched, headAt, swing, hitFrom;
        private float watchUntil, sendAt, length = 1f, struckAt;
        private int swinging = -1;

        public GolfGreen(Sport sport, int owner) : base(sport, owner) => Build();

        protected override bool CanJoin => course.holes.Count > 0 && hole == 0 && !over && !rolling;
        public override float Away
        {
            get
            {
                if (root == null || course.holes.Count == 0)
                    return float.MaxValue;
                int me = players.IndexOf(SportsNet.Me);
                return Vector3.Distance(ToyPlayer.Head, me >= 0 ? rests[me] : GolfCourse.Tee(course.holes[hole])) * (me >= 0 ? 0.2f : 1f);
            }
        }

        // The holes say where everything is
        protected override void PlaceAhead(out Vector3 at, out Vector3 forward) => (at, forward) = (Vector3.zero, Vector3.forward);

        #region Looks

        private static readonly Color32[] colors = { ToyKit.Rgb(250, 250, 246), ToyKit.Rgb(244, 92, 84), ToyKit.Rgb(92, 160, 250), ToyKit.Rgb(250, 212, 72), ToyKit.Rgb(110, 216, 120), ToyKit.Rgb(232, 130, 236) };

        private void Build()
        {
            for (int i = 0; i < 6; i++)
            {
                balls[i] = new ToyMesh().Ball(Vector3.zero, Vector3.one * GolfBall.Radius, colors[i], 10, 16).Make("Golf Ball", root.transform).transform;
                balls[i].gameObject.SetActive(false);
            }
            tee = new ToyMesh().Box(Vector3.up * 0.004f, new Vector3(0.5f, 0.008f, 0.36f), ToyKit.Rgb(60, 148, 82)).Box(new Vector3(-0.25f, 0.02f, 0f), new Vector3(0.03f, 0.04f, 0.36f), ToyKit.Rgb(226, 226, 220)).Box(new Vector3(0.25f, 0.02f, 0f), new Vector3(0.03f, 0.04f, 0.36f), ToyKit.Rgb(226, 226, 220)).Make("Tee", root.transform).transform;
            ToyMesh flag = new ToyMesh();
            const float wide = GolfBall.Cup;
            for (int i = 0; i < 24; i++)
            {
                Vector3 a = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward, b = Quaternion.Euler(0f, i * 15f + 15f, 0f) * Vector3.forward, up = Vector3.up * 0.006f;
                flag.Tri(up, a * wide + up, b * wide + up, ToyKit.Rgb(12, 14, 14), true);
                flag.Quad(a * wide + up, a * (wide + 0.012f) + up, b * (wide + 0.012f) + up, b * wide + up, ToyKit.Rgb(240, 240, 236), true);
            }
            flag.Tube(new Vector3(0f, 0f, wide), new Vector3(0f, 1.5f, wide), 0.01f, 0.008f, ToyKit.Rgb(236, 236, 230), 8);
            flag.Tri(new Vector3(0f, 1.5f, wide), new Vector3(0.36f, 1.38f, wide), new Vector3(0f, 1.24f, wide), ToyKit.Rgb(226, 52, 48), true);
            cup = flag.Make("Cup", root.transform).transform;
            putter = new ToyMesh().Box(new Vector3(0.045f, 0.022f, 0f), new Vector3(0.13f, 0.04f, 0.035f), ToyKit.Rgb(70, 76, 88)).Box(new Vector3(0.045f, 0.022f, 0.018f), new Vector3(0.12f, 0.03f, 0.004f), ToyKit.Rgb(206, 212, 220)).Make("Putter", root.transform).transform;
            shaft = new ToyMesh().Tube(Vector3.zero, Vector3.forward * 0.8f, 0.007f, 0.007f, ToyKit.Rgb(196, 200, 208), 8).Tube(Vector3.forward * 0.8f, Vector3.forward * 1.04f, 0.014f, 0.016f, ToyKit.Rgb(36, 38, 44), 8).Make("Shaft", root.transform).transform;
            aim = new ToyMesh().Box(Vector3.forward * 0.5f, new Vector3(0.03f, 0.004f, 1f), ToyKit.Rgb(255, 214, 60), glow: true).Make("Aim", root.transform).transform;
            sign = new GameObject("Sign").AddComponent<TextMeshPro>();
            sign.transform.SetParent(root.transform, false);
            sign.rectTransform.sizeDelta = new Vector2(3f, 1f);
            sign.alignment = TextAlignmentOptions.Center;
            sign.fontSize = 1.6f;
            foreach (Transform one in new[] { tee, cup, putter, shaft, aim, sign.transform })
                one.gameObject.SetActive(false);

            panel = new ToyPanel("Scores", root.transform, new Vector2(1000f, 720f), 0.9f);
            Transform page = panel.Page("Page");
            panel.Box(page, new Rect(0f, 0f, 1000f, 720f), corner: 26f);
            head = panel.Text(page, new Rect(20f, 10f, 960f, 110f), "", 44f);
            for (int i = 0; i < 6; i++)
                rows[i] = panel.Text(page, new Rect(40f, 126f + i * 76f, 920f, 72f), "", 42f, TextAlignmentOptions.Left);
            panel.Button(page, new Rect(20f, 600f, 310f, 100f), "New Game", () => { if (Mine) Ask(Start); }, null, 40f);
            panel.Button(page, new Rect(345f, 600f, 310f, 100f), "Skip Player", () => { if (Mine) Ask(Skip); }, null, 40f);
            panel.Button(page, new Rect(670f, 600f, 310f, 100f), "Leave Game", () => Ask(Quit), null, 40f);
            panel.root.gameObject.SetActive(false);
        }

        protected override void Draw()
        {
            // Everything here is laid out in the world itself
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            bool any = course.holes.Count > 0;
            foreach (GameObject one in new[] { tee.gameObject, cup.gameObject, sign.gameObject, panel.root.gameObject })
                one.SetActive(any);
            if (!any)
                return;
            float[] now = course.holes[hole];
            Vector3 start = GolfCourse.Tee(now), end = GolfCourse.Cup(now), way = Vector3.ProjectOnPlane(end - start, Vector3.up);
            Quaternion look = way.sqrMagnitude > 0.01f ? Quaternion.LookRotation(way) : Quaternion.identity;
            Lay(tee, start, look);
            Lay(cup, end, look);
            sign.transform.position = end + Vector3.up * (1.72f * scale);
            sign.transform.localScale = Vector3.one * scale;
            ToyPlayer.StyleText(sign, $"Hole {hole + 1}, par {GolfCourse.Par(now)}");
            panel.root.SetPositionAndRotation(start + look * new Vector3(-1.15f, 0.75f, 0.35f) * scale, look * Quaternion.Euler(0f, -50f, 0f));
            panel.root.localScale = Vector3.one * (0.9f * scale / panel.size.x);

            for (int i = 0; i < 6; i++)
            {
                string text = "";
                if (i < players.Count)
                {
                    int sum = strokes[i].Sum(), par = 0;
                    for (int j = 0; j < course.holes.Count; j++)
                        par += strokes[i][j] > 0 && (j < hole || done[i]) ? GolfCourse.Par(course.holes[j]) : 0;
                    text = $"{(i == turn && !over ? "> " : "")}<color=#{ColorUtility.ToHtmlStringRGB(colors[i])}>{Name(i)}</color>  {strokes[i][hole]} here, {sum} in all" + (par > 0 && (done[i] || strokes[i][hole] == 0) ? $" ({(sum - par > 0 ? "+" : "")}{sum - par})" : "");
                }
                ToyPlayer.StyleText(rows[i], text);
            }
            string state = over ? $"{Name(Best())} won" : players.Count == 0 ? "Hit the ball to play" : Current == SportsNet.Me ? "Your turn" : $"{Name(turn)} plays";
            ToyPlayer.StyleText(head, $"{(course.name.Length > 0 ? course.name + ", " : "")}hole {hole + 1} of {course.holes.Count}\n{state}{(last.Length > 0 ? ". " + last : "")}");
        }

        private int Best()
        {
            int best = 0;
            for (int i = 1; i < players.Count; i++)
                if (strokes[i].Sum() < strokes[best].Sum())
                    best = i;
            return best;
        }

        private void Lay(Transform thing, Vector3 at, Quaternion look)
        {
            if (!GolfBall.Ground(at + Vector3.up * (GolfBall.Radius * scale), ToyPlayer.MapMask, scale, out Vector3 floor, out Vector3 up))
                (floor, up) = (at, Vector3.up);
            thing.SetPositionAndRotation(floor, Quaternion.FromToRotation(Vector3.up, up) * look);
            thing.localScale = Vector3.one * scale;
        }

        #endregion

        #region The game

        public GolfCourse Course => course;

        public void Use(GolfCourse with)
        {
            course = with;
            scale = with.scale;
            hole = 0;
            turn = 0;
            Restart();
            changed = dirty = true;
        }

        protected override void Restart()
        {
            hole = 0;
            over = false;
            last = "";
            strokes.Clear();
            rests.Clear();
            done.Clear();
            foreach (int _ in players)
                Added();
            round++;
        }

        protected override void Added()
        {
            strokes.Add(new int[GolfCourse.MostHoles]);
            rests.Add(course.holes.Count > 0 ? Begin : Vector3.zero);
            done.Add(false);
        }

        protected override void Dropped(int player, bool playing)
        {
            strokes.RemoveAt(player);
            rests.RemoveAt(player);
            done.RemoveAt(player);
            round++;
            if (players.Count == 0 || over)
                return;
            if (done.TrueForAll(one => one))
            {
                NextHole();
                return;
            }
            while (done[turn])
                turn = (turn + 1) % players.Count;
        }

        protected override void Skipped()
        {
            if (over)
                return;
            strokes[turn][hole]++;
            Pass();
        }

        private void Pass()
        {
            round++;
            if (strokes[turn][hole] >= MostStrokes)
                done[turn] = true;
            if (done.TrueForAll(one => one))
            {
                NextHole();
                return;
            }
            do
                turn = (turn + 1) % players.Count;
            while (done[turn]);
        }

        private void NextHole()
        {
            turn = 0;
            if (hole + 1 >= course.holes.Count)
            {
                over = true;
                return;
            }
            hole++;
            for (int i = 0; i < players.Count; i++)
            {
                done[i] = false;
                rests[i] = Begin;
            }
        }

        protected override bool Played(int player, BinaryReader reader)
        {
            Vector3 at = Vector(reader, 50000f);
            byte how = reader.ReadByte();
            if (over || course.holes.Count == 0 || done[player])
                return false;
            strokes[player][hole] += how == 2 ? 2 : 1;
            int count = strokes[player][hole], par = GolfCourse.Par(course.holes[hole]);
            last = how == 2 ? "Out, one stroke more" : how == 1 ? count == 1 ? "Hole in one!" : count <= par - 2 ? "Eagle!" : count == par - 1 ? "Birdie!" : count == par ? "Par" : count == par + 1 ? "Bogey" : $"{count} strokes" : "";
            if (how != 2)
                rests[player] = at;
            done[player] = how == 1;
            Pass();
            return true;
        }

        protected override void Pack(BinaryWriter writer)
        {
            writer.Write(course.name);
            writer.Write((byte)course.holes.Count);
            foreach (float[] one in course.holes)
                foreach (float number in one)
                    writer.Write(number);
            writer.Write((byte)hole);
            writer.Write(round);
            writer.Write(over);
            writer.Write(last);
            for (int i = 0; i < players.Count; i++)
            {
                for (int j = 0; j <= hole && j < course.holes.Count; j++)
                    writer.Write((byte)Mathf.Min(255, strokes[i][j]));
                Write(writer, rests[i]);
                writer.Write(done[i]);
            }
        }

        protected override void Unpack(BinaryReader reader)
        {
            GolfCourse read = new GolfCourse { name = reader.ReadString().Replace("<", ""), scale = scale };
            int count = reader.ReadByte();
            if (count > GolfCourse.MostHoles || read.name.Length > 32)
                throw new InvalidDataException("Bad golf course");
            for (int i = 0; i < count; i++)
            {
                float[] one = new float[6];
                for (int j = 0; j < 6; j++)
                    one[j] = Number(reader, 50000f);
                read.holes.Add(one);
            }
            int now = reader.ReadByte(), rounds = reader.ReadInt32();
            bool finished = reader.ReadBoolean();
            string text = reader.ReadString().Replace("<", "");
            if (now > 0 && now >= count || text.Length > 40)
                throw new InvalidDataException("Bad golf packet");
            List<int[]> hits = new List<int[]>();
            List<Vector3> lie = new List<Vector3>();
            List<bool> through = new List<bool>();
            for (int i = 0; i < players.Count; i++)
            {
                int[] own = new int[GolfCourse.MostHoles];
                for (int j = 0; j <= now && j < count; j++)
                    own[j] = reader.ReadByte();
                hits.Add(own);
                lie.Add(Vector(reader, 50000f));
                through.Add(reader.ReadBoolean());
            }
            course = read;
            (hole, round, over, last) = (now, rounds, finished, text);
            strokes.Clear();
            strokes.AddRange(hits);
            rests.Clear();
            rests.AddRange(lie);
            done.Clear();
            done.AddRange(through);
        }

        #endregion

        #region Hitting

        private int Mover => players.Count == 0 ? 0 : turn;
        private int Me => players.IndexOf(SportsNet.Me) is int me && me >= 0 ? me : Mathf.Min(players.Count, 5);
        private Vector3 Begin => GolfCourse.Tee(course.holes[hole]) + Vector3.up * (GolfBall.Radius * scale);
        private Vector3 Lie(int player) => player < rests.Count ? rests[player] : Begin;

        protected override void Frame(bool near)
        {
            if (course.holes.Count == 0)
            {
                foreach (Transform one in balls)
                    if (one.gameObject.activeSelf)
                        one.gameObject.SetActive(false);
                Show(putter, false);
                Show(shaft, false);
                Show(aim, false);
                return;
            }
            if (round != seen)
            {
                seen = round;
                rolling &= MayPlay(SportsNet.Me) && Lie(Me) == hitFrom;
                watchUntil = 0f;
            }
            sign.transform.rotation = Quaternion.LookRotation(sign.transform.position - ToyPlayer.Camera.position);

            if (rolling)
                Roll();
            bool mayHit = near && MyTurn && !over && !rolling && played != round;
            int me = Me;
            for (int i = 0; i < 6; i++)
            {
                bool used = i < players.Count && (!done[i] || over) || i == me && mayHit;
                Show(balls[i], used && !(over && i < done.Count && done[i]));
                if (!used || rolling && i == me)
                    continue;
                bool watching = Time.unscaledTime < watchUntil && i == Mover;
                Vector3 to = watching ? watched : Lie(i);
                // Balls that wait on the same tee lie next to each other
                if (!watching && i != Mover && i != me && i < players.Count && strokes[i][hole] == 0)
                    to += tee.right * ((i - 2.5f) * 0.12f * scale) - tee.forward * (0.3f * scale);
                Turn(balls[i], Vector3.Lerp(balls[i].position, to, (balls[i].position - to).sqrMagnitude > 400f ? 1f : 1f - Mathf.Exp(-14f * Time.deltaTime)));
                balls[i].localScale = Vector3.one * scale;
            }

            bool desktop = Sport.Desktop;
            Club(mayHit && !desktop, me);
            if (mayHit && desktop)
                Point(me);
            else
                Show(aim, false);
        }

        private static void Show(Transform thing, bool on)
        {
            if (thing.gameObject.activeSelf != on)
                thing.gameObject.SetActive(on);
        }

        // Rolls the ball by as much as it moved
        private void Turn(Transform thing, Vector3 to)
        {
            Vector3 way = to - thing.position, axis = Vector3.Cross(Vector3.up, way);
            thing.position = to;
            if (way.sqrMagnitude > 1e-9f && way.sqrMagnitude < 1f)
                thing.rotation = Quaternion.AngleAxis(way.magnitude / (GolfBall.Radius * scale) * Mathf.Rad2Deg, axis) * thing.rotation;
        }

        private void Hit(int me, Vector3 speed)
        {
            ball = new GolfBall(scale, ToyPlayer.MapMask);
            hitFrom = Lie(me);
            ball.Put(hitFrom, GolfCourse.Cup(course.holes[hole]));
            ball.Hit(speed);
            rolling = true;
            played = round;
            sendAt = 0f;
            ToyWorld.Play("click", ball.position, Mathf.Clamp(speed.magnitude * 0.12f, 0.2f, 0.7f), 1.6f, SharedSounds.Toys);
        }

        private void Roll()
        {
            ball.Run(Time.deltaTime);
            int me = Me;
            Turn(balls[me], ball.position);
            Show(balls[me], true);
            if (ball.knock > 0.4f)
                ToyWorld.Play("click", ball.position, Mathf.Clamp(ball.knock * 0.1f, 0.05f, 0.4f), 0.8f, SharedSounds.Toys);
            ball.knock = 0f;
            if (Time.unscaledTime > sendAt)
            {
                sendAt = Time.unscaledTime + 0.085f;
                Vector3 now = ball.position;
                SendLive(writer =>
                {
                    writer.Write(round);
                    Write(writer, now);
                });
            }
            if (!ball.resting)
                return;
            rolling = false;
            played = round;
            byte how = (byte)(ball.holed ? 1 : ball.lost ? 2 : 0);
            if (ball.holed)
            {
                ToyWorld.Play("beep", ball.position, 0.5f, 1.3f, SharedSounds.Toys);
                ToyWorld.Say(ball.position + Vector3.up * (0.5f * scale), "In!", new Color(1f, 0.85f, 0.25f), 1.6f * scale);
            }
            Vector3 at = ball.position;
            Ask(Play, writer =>
            {
                Write(writer, at);
                writer.Write(how);
            });
        }

        public override void Watch(BinaryReader reader)
        {
            int now = reader.ReadInt32();
            Vector3 at = Vector(reader, 50000f);
            if (now != round || rolling)
                return;
            watched = at;
            watchUntil = Time.unscaledTime + 1f;
        }

        // The club is as long as it has to be to reach the ground where the hand points
        private void Club(bool mayHit, int me)
        {
            int hand = -1;
            if (mayHit)
                for (int i = 0; i < 2; i++)
                    if (ToyPlayer.Grip(i == 0) && !ToyGrab.Busy[i] && (swinging < 0 || swinging == i || !ToyPlayer.Grip(swinging == 0)))
                        hand = hand < 0 || i == swinging ? i : hand;
            Show(putter, hand >= 0);
            Show(shaft, hand >= 0);
            if (hand < 0)
            {
                swinging = -1;
                return;
            }
            ToyPlayer.Hand(hand == 0, out Vector3 from, out Quaternion turned);
            Vector3 along = turned * Vector3.forward;
            float most = 1.7f * ToyPlayer.Scale, want = Physics.Raycast(from, along, out RaycastHit floor, most, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? floor.distance : most * 0.6f;
            length = swinging == hand ? Mathf.Lerp(length, want, 1f - Mathf.Exp(-20f * Time.deltaTime)) : want;
            if (length > want)
                length = want;
            Vector3 foot = from + along * length, way = Vector3.ProjectOnPlane(GolfCourse.Cup(course.holes[hole]) - foot, Vector3.up), middle = Lie(me);
            if (swinging == hand && swing.sqrMagnitude > 0.04f)
                way = Vector3.ProjectOnPlane(swing, Vector3.up);
            if (way.sqrMagnitude > 0.0001f)
                putter.rotation = swinging == hand ? Quaternion.Slerp(putter.rotation, Quaternion.LookRotation(way), 1f - Mathf.Exp(-9f * Time.deltaTime)) : Quaternion.LookRotation(way);
            putter.position = foot;
            putter.localScale = Vector3.one * scale;
            shaft.SetPositionAndRotation(foot, Quaternion.LookRotation(-along));
            shaft.localScale = new Vector3(scale, scale, length);

            Vector3 before = swinging == hand ? headAt : foot;
            if (Time.deltaTime > 0f)
                swing = swinging == hand ? Vector3.Lerp(swing, (foot - before) / Time.deltaTime, 0.5f) : Vector3.zero;
            headAt = foot;
            swinging = hand;

            Vector3 path = Vector3.ProjectOnPlane(foot - before, Vector3.up), away = Vector3.ProjectOnPlane(middle - before, Vector3.up);
            float part = path.sqrMagnitude > 1e-9f ? Mathf.Clamp01(Vector3.Dot(away, path) / path.sqrMagnitude) : 0f;
            Vector3 speed = Vector3.ProjectOnPlane(swing, Vector3.up);
            if (Time.time < struckAt + 0.4f || Mathf.Abs(foot.y - middle.y) > 0.25f * scale || (away - path * part).magnitude > (GolfBall.Radius + 0.05f) * scale || speed.magnitude < 0.25f * scale || Vector3.Dot(speed, away) <= 0f && path.magnitude < GolfBall.Radius * scale)
                return;
            struckAt = Time.time;
            ToyPlayer.Vibrate(hand == 0, Mathf.Clamp01(speed.magnitude * 0.3f), 0.05f);
            Hit(me, Vector3.ClampMagnitude(speed * 1.2f, 9f * scale));
        }

        private void Point(int me)
        {
            bool go = Sport.Wind(out float strength);
            Vector3 from = balls[me].position;
            Ray ray = Sport.MouseRay;
            Vector3 way = new Plane(Vector3.up, from).Raycast(ray, out float far) && far < 200f ? ray.GetPoint(far) - from : ray.direction;
            way.y = 0f;
            bool close = way.sqrMagnitude > 0.001f && Vector3.Distance(ToyPlayer.Head, from) < 15f * scale;
            Show(aim, close);
            if (!close)
                return;
            way.Normalize();
            aim.SetPositionAndRotation(from, Quaternion.LookRotation(way));
            aim.localScale = new Vector3(scale, scale, (0.3f + strength * 1.5f) * scale);
            if (go)
                Hit(me, way * ((0.5f + 8f * strength * strength) * scale));
        }

        #endregion
    }

    /// <summary>Making, saving and loading courses.</summary>
    public static class MiniGolf
    {
        private const string Tag = "MINI GOLF", Page = "Golf Courses";
        private static string Folder => $"{PluginInfo.BaseDirectory}/Golf";
        private static Vector3? start;
        private static float placeAt;

        private static GolfGreen Green => Sport.Golf.Own as GolfGreen;

        public static void Enable()
        {
            Sport.Golf.Enable();
            start = null;
            Notifications.SendFormat("green", Tag, "Load a course, or make one with Golf Course Gun.");
        }

        private static bool On()
        {
            if (Green != null)
                return true;
            Notifications.SendFormat("red", Tag, "Turn on Mini Golf first.");
            return false;
        }

        public static void Gun() => GunLibrary.Aim(gun =>
        {
            if (!GunLibrary.GetGunInput(true) || Time.time < placeAt || gun.Ray.collider == null)
                return;
            placeAt = Time.time + 0.5f;
            if (Green != null)
                Place(gun.Ray.point);
            else
                On();
        });

        private static GolfCourse Copy()
        {
            GolfCourse old = Green.Course;
            return new GolfCourse { name = "", map = Trials.MapName(), scale = old.holes.Count > 0 ? old.scale : Mathf.Clamp(ToyPlayer.Scale, 0.2f, 6f), holes = old.holes.ToList() };
        }

        private static void Place(Vector3 at)
        {
            GolfCourse course = Copy();
            if (course.holes.Count >= GolfCourse.MostHoles)
            {
                Notifications.SendFormat("red", Tag, $"A course has {GolfCourse.MostHoles} holes at most.");
                return;
            }
            if (!GolfBall.Ground(at + Vector3.up * (GolfBall.Radius * course.scale), ToyPlayer.MapMask, course.scale, out Vector3 floor, out Vector3 up) || up.y < GolfBall.Steepest)
            {
                Notifications.SendFormat("red", Tag, "It is too steep there.");
                return;
            }
            ToyWorld.Play("click", floor, 0.5f, 1.2f);
            if (start == null)
            {
                start = floor;
                Notifications.SendFormat("green", Tag, "Now place the hole.");
                return;
            }
            Vector3 tee = start.Value;
            if ((floor - tee).magnitude < 0.5f * course.scale)
                return;
            start = null;
            course.holes.Add(new[] { tee.x, tee.y, tee.z, floor.x, floor.y, floor.z });
            Green.Use(course);
            Notifications.SendFormat("green", Tag, $"Hole {course.holes.Count} is ready.");
        }

        public static void Undo()
        {
            if (!On())
                return;
            if (start != null)
            {
                start = null;
                return;
            }
            GolfCourse course = Copy();
            if (course.holes.Count == 0)
                return;
            course.holes.RemoveAt(course.holes.Count - 1);
            Green.Use(course);
        }

        public static void Clear()
        {
            if (!On())
                return;
            start = null;
            Green.Use(new GolfCourse());
        }

        public static void AskSave()
        {
            if (!On())
                return;
            if (Green.Course.holes.Count == 0)
            {
                Notifications.SendFormat("red", Tag, "Place a start and a hole first.");
                return;
            }
            Prompt("What should the course be called?", true, ("Done", () =>
            {
                string name = Trial.Clean(keyboardInput, 32);
                if (name.Length == 0 || Green == null)
                    return;
                if (File.Exists(PathOf(name)))
                    Prompt($"Replace the course {name}?", ("Replace", () => Save(name)), ("Cancel", null));
                else
                    Save(name);
            }), ("Cancel", null));
        }

        private static string PathOf(string name) => $"{Folder}/{Files.SanitizeFileName(name)}.json";

        private static void Save(string name)
        {
            GolfCourse course = Copy();
            course.name = name;
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(PathOf(name), JsonConvert.SerializeObject(course, Formatting.Indented));
                Green.Course.name = name;
                Notifications.SendFormat("green", Tag, $"Saved {name}.");
            }
            catch (Exception e)
            {
                Logs.LogError($"Could not save a golf course: {e.Message}");
                Notifications.SendFormat("red", Tag, "Could not save the course.");
            }
        }

        public static GolfCourse Read(string json)
        {
            GolfCourse course = JsonConvert.DeserializeObject<GolfCourse>(json);
            if (!GolfCourse.Fine(course))
                return null;
            course.name = Trial.Clean(course.name, 32);
            course.map = Trial.Clean(course.map, 32);
            return course;
        }

        public static void OpenPage()
        {
            List<Module> page = new List<Module> { new Module { name = "Exit Golf Courses", method = () => Manager.CurrentCategoryName = "Fun Mods", isTogglable = false, toolTip = "Returns you back to the fun mods.", legal = true } };
            string here = ToyPlayer.Ready ? Trials.MapName() : "";
            List<(string path, GolfCourse course)> found = new List<(string, GolfCourse)>();
            if (Directory.Exists(Folder))
                foreach (string path in Directory.GetFiles(Folder, "*.json").Take(200))
                    try
                    {
                        GolfCourse course = new FileInfo(path).Length < 65536 ? Read(File.ReadAllText(path)) : null;
                        if (course != null)
                            found.Add((path, course));
                    }
                    catch (Exception e) { Logs.LogWarning($"Could not read a golf course: {e.Message}"); }
            foreach ((string path, GolfCourse course) in found.OrderBy(one => one.course.map == here ? 0 : 1).ThenBy(one => one.course.name))
                page.Add(new Module { name = "LoadGolf" + Path.GetFileName(path), displayName = $"{course.name} {Strings.Bracket("green", $"{course.map}, {course.holes.Count}")}", method = () => Load(course), isTogglable = false, excludeFromSave = true, toolTip = "Loads this course.", legal = true });
            if (found.Count == 0)
                page.Add(new Module { name = "NoGolfCourses", displayName = "No saved courses yet", label = true });
            Manager.modules[Page] = page.ToArray();
            Manager.CurrentCategoryName = Page;
        }

        private static void Load(GolfCourse course)
        {
            ToyPlayer.TurnOn(Sport.Golf.name);
            if (Green == null)
                Sport.Golf.Update();
            Green?.Use(course);
        }
    }
}
