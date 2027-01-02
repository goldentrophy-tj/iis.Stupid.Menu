/*
 * ii's Stupid Menu  Modules/Classes/Training/TrickRules.cs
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

using iiMenu.Modules.Classes.Movement;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Training
{
    /// <summary>One physics step, for a player of normal size.</summary>
    public struct TrickSample
    {
        public float time, above;
        public Vector3 head, velocity, forward, up, leftNormal, rightNormal;
        public bool left, right, standing, pause;
    }

    public enum TrickKind : byte { Flip, WallRun, PinchClimb, LongGap }

    public struct Trick
    {
        public TrickKind kind;
        public string name;
        public int points;
    }

    /// <summary>
    /// Finds tricks in how you move. It only knows numbers, so it can be tested without the game.
    /// Nothing counts while you move in a way that gravity and your hands can't explain, which is how it leaves out fly mods without knowing them.
    /// </summary>
    public sealed class TrickRules
    {
        public static readonly string[] Ranks = { "D", "C", "B", "A", "S", "SS", "SSS" };
        private static readonly int[] rankAt = { 0, 600, 1300, 2300, 3600, 5400, 8000 };
        private static readonly float[] stale = { 1f, 0.8f, 0.6f, 0.45f, 0.35f, 0.25f };
        public const int MostScore = 999999;

        private const float Steep = 0.4f, ChainGap = 1.1f, RunLength = 4f, ClimbHeight = 1.5f, Opposed = -0.3f;
        private const float GapLength = 6f, GapHeight = 3f, FullTurn = 320f;
        private const float StillFor = 2f, StillWithin = 0.6f, Settle = 0.06f, Powered = 0.12f, Sideways = 3f, Fall = -3f, Dive = -22f, Jolt = 3f, Drift = 1.5f, Calm = 0.5f;

        public readonly List<Trick> tricks = new List<Trick>();
        private readonly int[] done = new int[4];

        public int Score { get; private set; }
        public int Count { get; private set; }
        public bool Paused { get; private set; }
        /// <summary>-1 without a combo.</summary>
        public int Rank => Count == 0 ? -1 : RankOf(Score);

        private TrickSample last;
        private bool sampled, flying, spoiled, turnedOver, running;
        private Vector3 from, drift, anchor, runFrom, runTo;
        private float flyingFrom, flip, roll, highest, poweredFor, calmAt, anchorAt, chainAt, climbAt, climbFrom, climbTo;
        private int runTouches, pinches;
        private bool runLeft, runRight, pinched;

        public static int RankOf(int score)
        {
            int rank = 0;
            while (rank + 1 < rankAt.Length && score >= rankAt[rank + 1])
                rank++;
            return rank;
        }

        public void EndCombo()
        {
            Score = Count = 0;
            System.Array.Clear(done, 0, done.Length);
        }

        private void DropMoves()
        {
            flying = running = pinched = false;
            runTouches = pinches = 0;
            poweredFor = 0f;
        }

        /// <summary>Adds what was done to tricks, which the caller empties. True when the combo just ended, before its score is gone.</summary>
        public bool Add(TrickSample now)
        {
            if (!sampled)
            {
                sampled = true;
                last = now;
                anchor = now.head;
                anchorAt = now.time;
                return false;
            }
            float delta = now.time - last.time;
            if (delta <= 0f)
                return false;

            bool touching = now.left || now.right;
            if (now.pause || (now.head - last.head).magnitude > 1f + 2f * delta * Mathf.Max(now.velocity.magnitude, last.velocity.magnitude))
                Spoil(now.time);
            else if (touching || now.standing)
                Land(now);
            else
                Fly(now, delta);
            Paused = now.time < calmAt;

            if (!Paused)
            {
                Walls(now);
                Climb(now);
            }
            last = now;

            if ((now.head - anchor).sqrMagnitude > StillWithin * StillWithin)
            {
                anchor = now.head;
                anchorAt = now.time;
            }
            return Count > 0 && now.time > anchorAt + StillFor;
        }

        private void Spoil(float time)
        {
            calmAt = time + Calm;
            DropMoves();
        }

        private void Fly(TrickSample now, float delta)
        {
            if (!flying)
            {
                flying = true;
                spoiled = turnedOver = false;
                from = last.head;
                flyingFrom = now.time;
                flip = roll = highest = poweredFor = 0f;
                drift = Vector3.zero;
            }

            // The first steps still hold the push of the hand
            if (now.time > flyingFrom + Settle)
            {
                Vector3 change = now.velocity - last.velocity, pull = change / delta;
                // A bounce pad or a wall. What comes after it is no jump of yours
                if (new Vector2(change.x, change.z).magnitude > Jolt || Mathf.Abs(change.y) > Jolt)
                    spoiled = true;
                else
                {
                    bool pushed = new Vector2(pull.x, pull.z).magnitude > Sideways || pull.y > Fall || pull.y < Dive;
                    poweredFor = pushed ? poweredFor + delta : Mathf.Max(0f, poweredFor - delta * 2f);
                }
                drift += now.head - last.head - now.velocity * delta;
                if (poweredFor > Powered || drift.sqrMagnitude > Drift * Drift)
                {
                    Spoil(now.time);
                    return;
                }
            }

            highest = Mathf.Max(highest, now.above);
            Turn(last, now, out Vector3 turn);
            flip += Vector3.Dot(turn, Vector3.Cross(now.up, now.forward));
            roll += Vector3.Dot(turn, now.forward);
            // Shaking your head never gets it upside down
            turnedOver |= now.up.y < -0.5f;
            if (!turnedOver || spoiled || now.time < calmAt)
                return;
            if (Mathf.Abs(flip) >= FullTurn)
            {
                Reward(TrickKind.Flip, flip > 0f ? "Front Flip" : "Back Flip", 500);
                flip -= Mathf.Sign(flip) * 360f;
                turnedOver = false;
            }
            else if (Mathf.Abs(roll) >= FullTurn)
            {
                Reward(TrickKind.Flip, "Side Flip", 500);
                roll -= Mathf.Sign(roll) * 360f;
                turnedOver = false;
            }
        }

        /// <summary>The turn of one step around its axis, in degrees.</summary>
        private static void Turn(TrickSample a, TrickSample b, out Vector3 turn)
        {
            Vector3 rightA = Vector3.Cross(a.up, a.forward), rightB = Vector3.Cross(b.up, b.forward);
            Vector3 axis = Vector3.Cross(a.forward, b.forward) + Vector3.Cross(a.up, b.up) + Vector3.Cross(rightA, rightB);
            float cosine = Vector3.Dot(a.forward, b.forward) + Vector3.Dot(a.up, b.up) + Vector3.Dot(rightA, rightB) - 1f, sine = axis.magnitude;
            turn = sine < 1e-6f ? Vector3.zero : axis / sine * (Mathf.Atan2(sine, cosine) * Mathf.Rad2Deg);
        }

        private void Land(TrickSample now)
        {
            if (!flying)
                return;
            flying = false;
            Vector3 way = now.head - from;
            float length = new Vector2(way.x, way.z).magnitude;
            if (!spoiled && now.time >= calmAt && length >= GapLength && highest >= GapHeight)
                Reward(TrickKind.LongGap, $"Long Gap {length:F0} m", Mathf.RoundToInt(Mathf.Min(length, 25f) * 55f));
        }

        private static bool IsWall(bool touch, Vector3 normal) => touch && Mathf.Abs(normal.y) < Steep;
        private static bool IsFloor(bool touch, Vector3 normal) => touch && normal.y >= Steep;

        private void Walls(TrickSample now)
        {
            bool floor = now.standing || IsFloor(now.left, now.leftNormal) || IsFloor(now.right, now.rightNormal);
            bool left = IsWall(now.left, now.leftNormal), right = IsWall(now.right, now.rightNormal);
            bool facing = left && right && Vector3.Dot(now.leftNormal, now.rightNormal) < Opposed;
            if (running && (floor || facing || now.time > chainAt + ChainGap))
            {
                running = false;
                Vector3 way = runTo - runFrom;
                float length = new Vector2(way.x, way.z).magnitude;
                if (runTouches >= 3 && runLeft && runRight && length >= RunLength)
                    Reward(TrickKind.WallRun, $"Wall Run {length:F0} m", Mathf.RoundToInt(Mathf.Min(length, 20f) * 60f));
            }
            if (floor || facing || !left && !right)
                return;
            if (!running)
            {
                running = true;
                runFrom = now.head;
                runTouches = 0;
                runLeft = runRight = false;
            }
            if (left && !(last.left && IsWall(true, last.leftNormal)) || right && !(last.right && IsWall(true, last.rightNormal)))
                runTouches++;
            runLeft |= left;
            runRight |= right;
            runTo = now.head;
            chainAt = now.time;
        }

        private void Climb(TrickSample now)
        {
            bool floor = now.standing || IsFloor(now.left, now.leftNormal) || IsFloor(now.right, now.rightNormal);
            bool pinch = IsWall(now.left, now.leftNormal) && IsWall(now.right, now.rightNormal) && Vector3.Dot(now.leftNormal, now.rightNormal) < Opposed;
            if (pinches > 0 && (floor || now.time > climbAt + ChainGap))
            {
                float height = climbTo - climbFrom;
                if (pinches >= 3 && height >= ClimbHeight)
                    Reward(TrickKind.PinchClimb, $"Pinch Climb {height:F0} m", Mathf.RoundToInt(Mathf.Min(height, 12f) * 140f));
                pinches = 0;
            }
            if (pinch)
            {
                if (pinches == 0)
                    climbFrom = now.head.y;
                if (!pinched)
                    pinches++;
                climbTo = now.head.y;
                climbAt = now.time;
            }
            pinched = pinch;
        }

        private void Reward(TrickKind kind, string name, int points)
        {
            points = Mathf.RoundToInt(points * stale[Mathf.Min(done[(int)kind]++, stale.Length - 1)]);
            int kinds = 0;
            foreach (int times in done)
                if (times > 0)
                    kinds++;
            points = Mathf.RoundToInt(points * (1f + 0.25f * (kinds - 1)));
            Count++;
            Score = Mathf.Min(Score + points, MostScore);
            tricks.Add(new Trick { kind = kind, name = name, points = points });
        }
    }
}
