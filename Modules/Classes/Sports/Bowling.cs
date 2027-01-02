/*
 * ii's Stupid Menu  Modules/Classes/Sports/Bowling.cs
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
using iiMenu.Libraries.Audio;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes
{
    /// <summary>The ten frames of one player, from the pins of every ball.</summary>
    public static class BowlScore
    {
        public const int Frames = 10;

        /// <summary>Where the next ball falls: the frame, which ball of it, and how many pins stand.</summary>
        public static (int frame, int ball, int pins) Next(List<int> rolls)
        {
            int at = 0;
            for (int frame = 0; frame < Frames - 1; frame++)
            {
                if (at >= rolls.Count)
                    return (frame, 0, 10);
                if (rolls[at] == 10)
                {
                    at++;
                    continue;
                }
                if (at + 1 >= rolls.Count)
                    return (frame, 1, 10 - rolls[at]);
                at += 2;
            }
            int left = rolls.Count - at;
            if (left <= 0)
                return (9, 0, 10);
            int first = rolls[at];
            if (left == 1)
                return (9, 1, first == 10 ? 10 : 10 - first);
            int second = rolls[at + 1];
            if (left == 2 && first + second >= 10)
                return (9, 2, first == 10 && second < 10 ? 10 - second : 10);
            return (Frames, 0, 0);
        }

        /// <summary>The sum after every frame, or -1 while balls that count for it are missing.</summary>
        public static int[] Totals(List<int> rolls, out string[] marks)
        {
            int[] totals = Enumerable.Repeat(-1, Frames).ToArray();
            marks = Enumerable.Repeat("", Frames).ToArray();
            string Mark(int pins) => pins == 10 ? "X" : pins == 0 ? "-" : pins.ToString();
            int at = 0, sum = 0;
            for (int frame = 0; frame < Frames && at < rolls.Count; frame++)
            {
                int Roll(int ahead) => at + ahead < rolls.Count ? rolls[at + ahead] : -1;
                int a = Roll(0), b = Roll(1), c = Roll(2);
                bool strike = a == 10, spare = !strike && b >= 0 && a + b == 10;
                if (frame == Frames - 1)
                    marks[frame] = Mark(a) + (b < 0 ? "" : spare ? "/" : Mark(b)) + (c < 0 ? "" : strike && b < 10 && b + c == 10 ? "/" : Mark(c));
                else
                    marks[frame] = strike ? "X" : Mark(a) + (b < 0 ? "" : spare ? "/" : Mark(b));
                bool known = b >= 0 && (!strike && !spare || c >= 0);
                if (known && sum >= 0)
                    totals[frame] = sum += a + b + (strike || spare ? c : 0);
                else
                    sum = -1;
                at += strike ? 1 : 2;
            }
            return totals;
        }
    }

    public sealed class BowlingLane : SportSpot
    {
        public static float Length = 10f;
        private const int Ball = 10;
        private const float Wide = 1.05f, Gutter = 0.24f, BallRadius = 0.108f, Apart = 0.3048f, Deep = 1.3f;
        private static readonly SportsPhysics physics = new SportsPhysics("iiMenu_Bowling", 1f / 180f, 9.81f);
        private static BowlingLane runner;
        private static Mesh pinMesh, pinHull, ballMesh;

        private readonly List<List<int>> rolls = new List<List<int>>();
        private int standing = 1023, round;
        private float length, built;

        private readonly Transform[] things = new Transform[11];
        private readonly Vector3[] places = new Vector3[11], sent = new Vector3[11];
        private readonly Quaternion[] turns = new Quaternion[11];
        private readonly Rigidbody[] bodies = new Rigidbody[11];
        private readonly ToyGrab grab = new ToyGrab { half = Vector3.one * BallRadius };
        private Transform lane, aim;
        private TextMeshProUGUI[,] cells;
        private TextMeshProUGUI head;
        private bool rolling, holding, heard;
        private int thrown = -1;
        private float ran, calm, sendAt, watchUntil;
        private Vector3 spin;
        private Quaternion lastHand;

        public BowlingLane(Sport sport, int owner) : base(sport, owner)
        {
            length = Length;
            Build();
            Rest(true);
        }

        protected override bool CanJoin => !rolling && (players.Count == 0 || rolls.All(own => own.Count < 3) && standing == 1023);

        public override float Away => root == null ? float.MaxValue : Mathf.Min(base.Away, Vector3.Distance(ToyPlayer.Head, root.transform.TransformPoint(Vector3.forward * length)));

        private static Vector3 Rack => new Vector3(0.95f, 0.62f, -0.35f);

        private Vector3 Spot(int pin)
        {
            int row = pin == 0 ? 0 : pin < 3 ? 1 : pin < 6 ? 2 : 3, first = row * (row + 1) / 2;
            return new Vector3((pin - first - row * 0.5f) * Apart, 0f, length + row * Apart * 0.866f);
        }

        #region Looks

        private static readonly Vector2[] profile = { new Vector2(0.026f, 0f), new Vector2(0.0285f, 0.015f), new Vector2(0.045f, 0.06f), new Vector2(0.0605f, 0.114f), new Vector2(0.056f, 0.16f), new Vector2(0.04f, 0.2f), new Vector2(0.025f, 0.24f), new Vector2(0.0228f, 0.26f), new Vector2(0.026f, 0.29f), new Vector2(0.0323f, 0.335f), new Vector2(0.029f, 0.36f), new Vector2(0.016f, 0.376f), new Vector2(0.001f, 0.381f) };

        private static void MakeMeshes()
        {
            if (pinMesh != null)
                return;
            ToyMesh pin = new ToyMesh();
            for (int i = 0; i + 1 < profile.Length; i++)
                pin.Tube(Vector3.up * profile[i].y, Vector3.up * profile[i + 1].y, profile[i].x, profile[i + 1].x, i == 6 || i == 8 ? ToyKit.Rgb(206, 40, 44) : ToyKit.Rgb(244, 242, 234), 16, caps: i == 0);
            pinMesh = pin.Build();

            List<Vector3> points = new List<Vector3>();
            foreach (Vector2 ring in new[] { profile[0], profile[3], profile[4], profile[9], profile[11] })
                for (int i = 0; i < 16; i++)
                    points.Add(Quaternion.Euler(0f, i * 22.5f, 0f) * new Vector3(ring.x, ring.y, 0f));
            pinHull = new Mesh { name = "iiMenu_Pin" };
            pinHull.SetVertices(points);
            pinHull.SetTriangles(Enumerable.Range(0, points.Count - 2).SelectMany(i => new[] { i, i + 1, i + 2 }).ToArray(), 0);

            ToyMesh ball = new ToyMesh().Ball(Vector3.zero, Vector3.one * BallRadius, ToyKit.Rgb(38, 84, 190), 14, 22);
            foreach (Vector3 hole in new[] { new Vector3(-0.014f, 0f, 0.016f), new Vector3(0.014f, 0f, 0.016f), new Vector3(0f, 0f, -0.028f) })
                ball.Tube(new Vector3(hole.x, BallRadius * 0.9f, hole.z), new Vector3(hole.x, BallRadius * 0.995f, hole.z), 0.0115f, 0.0115f, ToyKit.Rgb(16, 20, 34), 10);
            ballMesh = ball.Build();
        }

        private void Build()
        {
            MakeMeshes();
            for (int i = 0; i < 11; i++)
                things[i] = Part(i == Ball ? "Ball" : "Pin", root.transform, i == Ball ? ballMesh : pinMesh, ToyKit.Solid).transform;
            aim = new ToyMesh().Box(Vector3.forward, new Vector3(0.03f, 0.004f, 2f), ToyKit.Rgb(255, 214, 60), glow: true).Make("Aim", root.transform).transform;
            aim.gameObject.SetActive(false);

            panel = new ToyPanel("Scores", root.transform, new Vector2(1360f, 640f), 1.36f);
            panel.root.localPosition = new Vector3(-1.45f, 1.05f, 0.9f);
            panel.root.localRotation = Quaternion.Euler(0f, -38f, 0f);
            Transform page = panel.Page("Page");
            panel.Box(page, new Rect(0f, 0f, 1360f, 640f), corner: 26f);
            head = panel.Text(page, new Rect(30f, 10f, 1300f, 70f), "", 44f);
            cells = new TextMeshProUGUI[6, 11];
            for (int row = 0; row < 6; row++)
                for (int column = 0; column < 11; column++)
                    cells[row, column] = panel.Text(page, column == 0 ? new Rect(24f, 88f + row * 70f, 290f, 66f) : new Rect(222f + column * 100f, 88f + row * 70f, 96f, 66f), "", 30f, column == 0 ? TextAlignmentOptions.Left : TextAlignmentOptions.Center);
            panel.Button(page, new Rect(30f, 524f, 420f, 96f), "New Game", () => { if (Mine) Ask(Start); }, null, 40f);
            panel.Button(page, new Rect(470f, 524f, 420f, 96f), "Skip Player", () => { if (Mine) Ask(Skip); }, null, 40f);
            panel.Button(page, new Rect(910f, 524f, 420f, 96f), "Leave Game", () => Ask(Quit), null, 40f);
            BuildLane();
        }

        private void BuildLane()
        {
            if (lane != null)
                Object.Destroy(lane.gameObject);
            built = length;
            Color32 wood = ToyKit.Rgb(222, 178, 116), darker = ToyKit.Rgb(210, 164, 102), dark = ToyKit.Rgb(52, 54, 62), side = ToyKit.Rgb(96, 62, 42);
            ToyMesh mesh = new ToyMesh();
            float end = length + Deep;
            for (int i = 0; i < 13; i++)
                mesh.Box(new Vector3((i - 6f) * Wide / 13f, -0.03f, (end - 1.4f) * 0.5f), new Vector3(Wide / 13f, 0.06f, end + 1.4f), i % 2 == 0 ? wood : darker);
            foreach (float way in new[] { -1f, 1f })
            {
                float x = way * (Wide + Gutter) * 0.5f;
                mesh.Box(new Vector3(x, -0.055f, end * 0.5f), new Vector3(Gutter, 0.01f, end), dark);
                mesh.Box(new Vector3(way * (Wide * 0.5f + Gutter + 0.03f), -0.01f, end * 0.5f), new Vector3(0.06f, 0.1f, end), side);
                mesh.Box(new Vector3(way * (Wide * 0.5f + Gutter + 0.03f), 0.3f, length + Deep * 0.5f - 0.15f), new Vector3(0.06f, 0.6f, Deep + 0.3f), side);
                for (int i = 0; i < 4; i++)
                    mesh.Tri(new Vector3(way * (0.11f + i * 0.11f) - 0.02f, 0.001f, length * 0.33f - i * 0.14f), new Vector3(way * (0.11f + i * 0.11f), 0.001f, length * 0.33f - i * 0.14f + 0.13f), new Vector3(way * (0.11f + i * 0.11f) + 0.02f, 0.001f, length * 0.33f - i * 0.14f), ToyKit.Rgb(120, 66, 36));
            }
            mesh.Box(new Vector3(0f, 0.001f, 0f), new Vector3(Wide, 0.003f, 0.03f), ToyKit.Rgb(30, 30, 34));
            mesh.Box(new Vector3(0f, 0.34f, end + 0.3f), new Vector3(Wide + Gutter * 2f + 0.12f, 0.8f, 0.04f), dark);
            mesh.Box(new Vector3(0f, 0.7f, length - 0.1f), new Vector3(Wide + Gutter * 2f + 0.12f, 0.34f, 0.05f), ToyKit.Rgb(38, 84, 190));
            mesh.Tube(new Vector3(Rack.x, 0f, Rack.z), new Vector3(Rack.x, Rack.y - BallRadius - 0.01f, Rack.z), 0.05f, 0.04f, dark, 12);
            mesh.Tube(new Vector3(Rack.x, Rack.y - BallRadius - 0.01f, Rack.z), new Vector3(Rack.x, Rack.y - BallRadius * 0.6f, Rack.z), 0.05f, 0.1f, side, 14);
            lane = mesh.Make("Lane", root.transform).transform;
        }

        protected override void Draw()
        {
            for (int row = 0; row < 6; row++)
            {
                bool used = row < players.Count;
                string[] marks = null;
                int[] totals = used ? BowlScore.Totals(rolls[row], out marks) : null;
                for (int column = 0; column < 11; column++)
                {
                    string text = !used ? "" : column == 0 ? (row == turn && !Done ? "> " : "") + Name(row) : marks[column - 1] + (totals[column - 1] >= 0 ? $"\n{totals[column - 1]}" : "");
                    ToyPlayer.StyleText(cells[row, column], text);
                }
            }
            string best = "";
            if (Done)
            {
                int[] sums = rolls.Select(own => BowlScore.Totals(own, out _)[9]).ToArray();
                best = players.Count == 1 ? $"{sums[0]} points" : $"{Name(Array.IndexOf(sums, sums.Max()))} won with {sums.Max()}";
            }
            ToyPlayer.StyleText(head, players.Count == 0 ? "Take the ball to play" : Done ? best : Current == SportsNet.Me ? "Your turn" : $"{Name(turn)} bowls" + (CanJoin && !players.Contains(SportsNet.Me) ? ", take the ball to join" : ""));
        }

        #endregion

        #region The game

        private bool Done => players.Count > 0 && rolls.All(own => BowlScore.Next(own).frame == BowlScore.Frames);

        protected override void Restart()
        {
            foreach (List<int> own in rolls)
                own.Clear();
            while (rolls.Count > players.Count)
                rolls.RemoveAt(rolls.Count - 1);
            standing = 1023;
            round++;
            length = Mine ? Length : length;
        }

        protected override void Dropped(int player, bool playing)
        {
            rolls.RemoveAt(player);
            if (playing)
            {
                standing = 1023;
                round++;
            }
        }

        protected override void Added() => rolls.Add(new List<int>());

        protected override void Skipped()
        {
            if (Done)
                return;
            List<int> own = rolls[turn];
            int frame = BowlScore.Next(own).frame;
            while (BowlScore.Next(own).frame == frame)
                own.Add(0);
            Pass();
        }

        private void Pass()
        {
            standing = 1023;
            round++;
            for (int i = 1; i <= players.Count; i++)
            {
                int next = (turn + i) % players.Count;
                if (BowlScore.Next(rolls[next]).frame == BowlScore.Frames)
                    continue;
                turn = next;
                return;
            }
        }

        protected override bool Played(int player, BinaryReader reader)
        {
            int up = reader.ReadUInt16() & standing;
            (int frame, int _, int pins) = BowlScore.Next(rolls[player]);
            if (frame == BowlScore.Frames)
                return false;
            int down = 0;
            for (int i = 0; i < 10; i++)
                if ((standing & 1 << i) != 0 && (up & 1 << i) == 0)
                    down++;
            rolls[player].Add(Mathf.Min(down, pins));
            (int now, int ball, int left) = BowlScore.Next(rolls[player]);
            if (now != frame)
                Pass();
            else
            {
                standing = left == 10 ? 1023 : up;
                round++;
            }
            return true;
        }

        protected override void Pack(BinaryWriter writer)
        {
            writer.Write((byte)Mathf.RoundToInt(length * 10f));
            writer.Write((ushort)standing);
            writer.Write(round);
            foreach (List<int> own in rolls)
            {
                writer.Write((byte)own.Count);
                foreach (int pins in own)
                    writer.Write((byte)pins);
            }
        }

        protected override void Unpack(BinaryReader reader)
        {
            float far = Mathf.Clamp(reader.ReadByte() / 10f, 5f, 19f);
            int up = reader.ReadUInt16() & 1023, now = reader.ReadInt32();
            List<List<int>> read = new List<List<int>>();
            for (int i = 0; i < players.Count; i++)
            {
                List<int> own = new List<int>();
                for (int left = reader.ReadByte(); left > 0; left--)
                {
                    int pins = reader.ReadByte();
                    if (pins > BowlScore.Next(own).pins || BowlScore.Next(own).frame == BowlScore.Frames)
                        throw new InvalidDataException("Bad bowling score");
                    own.Add(pins);
                }
                read.Add(own);
            }
            rolls.Clear();
            rolls.AddRange(read);
            length = far;
            standing = up;
            round = now;
        }

        #endregion

        #region Throwing

        private int seen = -1;

        private void Rest(bool jump)
        {
            for (int i = 0; i < 11; i++)
            {
                places[i] = i == Ball ? Rack : Spot(i);
                turns[i] = Quaternion.identity;
                if (jump)
                    things[i].SetLocalPositionAndRotation(places[i], turns[i]);
            }
        }

        public override void Remove()
        {
            StopRolling();
            grab.Release();
            base.Remove();
        }

        private void StopRolling()
        {
            rolling = false;
            if (runner != this)
                return;
            runner = null;
            physics.Stop();
        }

        protected override void Frame(bool near)
        {
            if (round != seen)
            {
                seen = round;
                StopRolling();
                watchUntil = 0f;
                heard = false;
                if (built != length)
                    BuildLane();
                Rest(false);
                // New pins come down from above, and so do the ones that were put aside
                for (int i = 0; i < 10; i++)
                    if ((standing & 1 << i) != 0 && !things[i].gameObject.activeSelf)
                        things[i].SetLocalPositionAndRotation(Spot(i) + Vector3.up * 0.7f, Quaternion.identity);
            }
            if (rolling)
            {
                Roll();
                return;
            }

            bool mayThrow = near && MyTurn && !Done && runner == null && thrown != round;
            bool was = grab.Hand >= 0;
            if (was || mayThrow)
                grab.Update(things[Ball], mayThrow);
            if (grab.Hand >= 0)
            {
                ToyPlayer.Hand(grab.Hand == 0, out _, out Quaternion hand);
                if (was && Time.deltaTime > 0f)
                {
                    (hand * Quaternion.Inverse(lastHand)).ToAngleAxis(out float angle, out Vector3 axis);
                    if (!float.IsInfinity(axis.x))
                        spin = Vector3.Lerp(spin, axis * (Mathf.DeltaAngle(0f, angle) * Mathf.Deg2Rad / Time.deltaTime), 0.35f);
                }
                lastHand = hand;
                holding = true;
            }
            else if (holding)
            {
                holding = false;
                Vector3 at = things[Ball].localPosition, speed = Quaternion.Inverse(root.transform.rotation) * grab.Velocity / scale;
                // Swinging a controller is slower than swinging seven kilos
                speed.z *= 1.3f;
                if (speed.z > 0.8f && at.z < 2f && Mathf.Abs(at.x) < 1.2f)
                    Throw(at, speed, Quaternion.Inverse(root.transform.rotation) * spin);
            }
            else if (mayThrow && Sport.Desktop && Away < 12f * scale)
                Point();
            if (aim.gameObject.activeSelf && !(mayThrow && Sport.Desktop))
                aim.gameObject.SetActive(false);

            bool watching = Time.unscaledTime < watchUntil;
            float blend = 1f - Mathf.Exp(-(watching ? 16f : 7f) * Time.deltaTime);
            for (int i = 0; i < 11; i++)
            {
                bool up = i == Ball || watching || heard || (standing & 1 << i) != 0;
                if (things[i].gameObject.activeSelf != up)
                    things[i].gameObject.SetActive(up);
                if (!up || i == Ball && holding || (things[i].localPosition - places[i]).sqrMagnitude < 1e-9f && Quaternion.Dot(things[i].localRotation, turns[i]) > 0.99999f)
                    continue;
                things[i].SetLocalPositionAndRotation(Vector3.Lerp(things[i].localPosition, places[i], blend), Quaternion.Slerp(things[i].localRotation, turns[i], blend));
            }
        }

        // With a mouse: point where the ball should go and hold to throw harder
        private void Point()
        {
            bool go = Sport.Wind(out float strength);
            Ray ray = Sport.MouseRay;
            Vector3 from = root.transform.InverseTransformPoint(ray.origin), way = Quaternion.Inverse(root.transform.rotation) * ray.direction;
            if (way.y > -0.01f)
                way.y = -0.01f;
            Vector3 target = from + way * ((from.y - BallRadius) / -way.y);
            if (target.z < 1f)
                target = new Vector3(target.x, BallRadius, 1f);
            Vector3 start = new Vector3(Mathf.Clamp(from.x, -0.4f, 0.4f), BallRadius + 0.01f, 0.05f), line = target - start;
            line.y = 0f;
            aim.gameObject.SetActive(true);
            aim.localPosition = new Vector3(start.x, 0.006f, 0.1f);
            aim.localRotation = Quaternion.LookRotation(line);
            aim.localScale = new Vector3(1f, 1f, 0.3f + strength);
            if (go)
                Throw(start, line.normalized * (3.5f + 6f * strength), Vector3.zero);
        }

        private void Throw(Vector3 at, Vector3 speed, Vector3 turning)
        {
            runner = this;
            rolling = true;
            thrown = round;
            ran = calm = sendAt = 0f;
            float end = length + Deep;
            physics.Start(11);
            void Box(Vector3 center, Vector3 size, float friction) => physics.Shape<BoxCollider>(physics.Child("Wall", center, Quaternion.identity), 0.004f, friction).size = size;
            Box(new Vector3(0f, -0.5f, (end - 3f) * 0.5f), new Vector3(Wide, 1f, end + 3f), 0.12f);
            foreach (float way in new[] { -1f, 1f })
            {
                Box(new Vector3(way * (Wide + Gutter) * 0.5f, -0.55f, end * 0.5f), new Vector3(Gutter, 1f, end), 0.3f);
                Box(new Vector3(way * (Wide * 0.5f + Gutter + 0.5f), 0.3f, end * 0.5f), new Vector3(1f, 1.4f, end + 2f), 0.3f);
                // Somebody standing next to the lane may let go over the edge
                Box(new Vector3(way * (Wide * 0.5f + 1f), -0.5f, -1.5f), new Vector3(2f, 1f, 3f), 0.12f);
            }
            Box(new Vector3(0f, 0.3f, end + 0.8f), new Vector3(4f, 1.6f, 1f), 0.6f);
            Box(new Vector3(0f, -1f, end + 0.15f), new Vector3(4f, 1f, 0.8f), 0.8f);
            for (int i = 0; i < 10; i++)
            {
                if ((standing & 1 << i) == 0)
                    continue;
                Transform pin = physics.Child("Pin", Spot(i) + Vector3.up * 0.0005f, Quaternion.identity);
                MeshCollider hull = physics.Shape<MeshCollider>(pin, 0.004f, 0.5f, 0.35f);
                hull.convex = true;
                hull.sharedMesh = pinHull;
                bodies[i] = physics.Body(i, pin, 1.55f, 0.01f);
                bodies[i].centerOfMass = Vector3.up * 0.147f;
                bodies[i].angularDamping = 0.25f;
                bodies[i].linearDamping = 0.1f;
            }
            at.y = Mathf.Max(at.y, BallRadius + 0.002f);
            Transform ball = physics.Child("Ball", at, things[Ball].localRotation);
            physics.Shape<SphereCollider>(ball, 0.004f, 0.06f).radius = BallRadius;
            Rigidbody body = bodies[Ball] = physics.Body(Ball, ball, 6.5f, 0f);
            body.maxAngularVelocity = 200f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            speed = new Vector3(Mathf.Clamp(speed.x, -3f, 3f), Mathf.Clamp(speed.y, -4f, 2.5f), Mathf.Clamp(speed.z, 1f, 13f));
            body.linearVelocity = speed;
            // Part of the roll is there from the start, and turning the wrist makes it hook
            body.angularVelocity = new Vector3(speed.z / BallRadius * 0.5f, 0f, Mathf.Clamp(turning.z, -25f, 25f));
            ToyWorld.PlayOn(things[Ball], "rumble", 0.35f, 1.5f, SharedSounds.Toys);
        }

        private bool struck;

        private void Roll()
        {
            ran += Time.deltaTime;
            physics.Run(Time.deltaTime, null);
            bool still = true;
            int up = 0;
            for (int i = 0; i < 11; i++)
            {
                if (bodies[i] == null || i < Ball && (standing & 1 << i) == 0)
                    continue;
                Transform body = bodies[i].transform;
                places[i] = body.position;
                turns[i] = body.rotation;
                things[i].SetLocalPositionAndRotation(places[i], turns[i]);
                if (i == Ball)
                    continue;
                still &= bodies[i].linearVelocity.sqrMagnitude < 0.0009f && bodies[i].angularVelocity.sqrMagnitude < 0.02f;
                if ((body.up.y > 0.92f || !still && body.up.y > 0.8f) && places[i].y > -0.02f)
                    up |= 1 << i;
            }
            if (up != standing && !struck)
            {
                struck = true;
                ToyWorld.Play("break", root.transform.TransformPoint(Spot(4)), 0.55f, 1.5f, SharedSounds.Toys);
            }
            Vector3 ball = places[Ball];
            bool past = ball.z > length + 0.9f || ball.y < -0.3f || bodies[Ball].linearVelocity.magnitude < 0.05f;
            calm = past && still ? calm + Time.deltaTime : 0f;
            if (Time.unscaledTime > sendAt)
            {
                sendAt = Time.unscaledTime + 0.085f;
                Stream();
            }
            if (calm < 0.7f && ran < 14f)
                return;
            StopRolling();
            struck = false;
            ToyWorld.Hush(things[Ball]);
            int down = Count(standing) - Count(up);
            if (down > 0)
                ToyWorld.Say(root.transform.TransformPoint(Spot(4) + Vector3.up * 0.9f), down == 10 ? "Strike!" : up == 0 ? "Spare!" : down.ToString(), down == 10 || up == 0 ? new Color(1f, 0.85f, 0.25f) : Color.white, 2f * scale);
            Rest(false);
            heard = false;
            Ask(Play, writer => writer.Write((ushort)up));
        }

        private static int Count(int mask)
        {
            int count = 0;
            for (; mask != 0; mask &= mask - 1)
                count++;
            return count;
        }

        private void Stream()
        {
            int moved = 0;
            for (int i = 0; i < 11; i++)
                if ((i == Ball || (standing & 1 << i) != 0) && (sent[i] - places[i]).sqrMagnitude > 4e-6f)
                {
                    moved |= 1 << i;
                    sent[i] = places[i];
                }
            if (moved == 0)
                return;
            SendLive(writer =>
            {
                writer.Write(round);
                writer.Write((ushort)moved);
                for (int i = 0; i < 11; i++)
                {
                    if ((moved & 1 << i) == 0)
                        continue;
                    writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(places[i].x * 1000f), -30000, 30000));
                    writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(places[i].y * 1000f), -30000, 30000));
                    writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(places[i].z * 1000f), -30000, 30000));
                    for (int axis = 0; axis < 4; axis++)
                        writer.Write((sbyte)Mathf.RoundToInt(turns[i][axis] * 127f));
                }
            });
        }

        public override void Watch(BinaryReader reader)
        {
            int now = reader.ReadInt32(), moved = reader.ReadUInt16();
            if (now != round || rolling)
                return;
            for (int i = 0; i < 11; i++)
            {
                if ((moved & 1 << i) == 0)
                    continue;
                places[i] = new Vector3(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16()) / 1000f;
                Quaternion turned = new Quaternion(reader.ReadSByte(), reader.ReadSByte(), reader.ReadSByte(), reader.ReadSByte());
                turns[i] = Quaternion.Dot(turned, turned) < 1f ? Quaternion.identity : turned.normalized;
            }
            heard = true;
            watchUntil = Time.unscaledTime + 1f;
        }

        #endregion
    }
}
