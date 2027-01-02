/*
 * ii's Stupid Menu  Modules/Classes/Training/CoachLog.cs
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

using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Training
{
    public struct CoachSample
    {
        public float time, leftSpeed, rightSpeed, limit;
        public Vector3 position, velocity;
        public bool left, right;
    }

    public enum CoachHand : byte { Left, Right, Both }

    public struct CoachJump
    {
        public CoachHand hand;
        /// <summary>The angle is in degrees above level, and the distance is -1 while you are still in the air.</summary>
        public float handSpeed, angle, distance, touch, before, after;
        public bool atLimit;
        public Vector3 from;
    }

    public struct CoachPoint
    {
        public Vector3 position;
        public float speed;
    }

    public struct CoachLoss
    {
        public Vector3 position;
        public float amount;
    }

    /// <summary>Measures the jumps of a run. It only knows numbers, so it can be tested without the game.</summary>
    public sealed class CoachLog
    {
        private const float LeastJump = 1f, LeastLoss = 0.5f, LeastBump = 1f, SameTouch = 0.08f, StillFor = 1.2f, StillWithin = 0.4f, PointGap = 0.12f, LeastHop = 0.15f, Weaker = 0.1f;
        private const int MostPoints = 2500, MostJumps = 400, MostLosses = 200, EnoughJumps = 3;

        public readonly List<CoachJump> jumps = new List<CoachJump>();
        public readonly List<CoachPoint> path = new List<CoachPoint>();
        public readonly List<CoachLoss> losses = new List<CoachLoss>();
        public float length, top, seconds;

        private CoachSample last;
        private Vector3 anchor;
        private float anchorAt, touchAt, leftAt, rightAt, leftPeak, rightPeak, speedBefore, startAt;
        private bool started, flying, sampled;

        public void Clear()
        {
            jumps.Clear();
            path.Clear();
            losses.Clear();
            length = top = seconds = 0f;
            started = flying = sampled = false;
        }

        /// <summary>True when a run with at least two jumps just ended. Read the results, then call Clear.</summary>
        public bool Add(CoachSample now)
        {
            if (!sampled)
            {
                sampled = true;
                last = now;
                anchor = now.position;
                anchorAt = now.time;
                if (now.left || now.right)
                    Touch(now, 0f);
                return false;
            }

            bool touching = now.left || now.right, touched = last.left || last.right;
            float delta = now.time - last.time, speed = now.velocity.magnitude, lastSpeed = last.velocity.magnitude;
            Vector3 step = now.position - last.position;
            // A teleport is not a jump
            if (step.magnitude > 2f + 2f * Mathf.Max(speed, lastSpeed) * delta)
            {
                bool had = jumps.Count >= 2;
                Settle(last.position);
                last = now;
                if (had)
                    return Finish(now);
                Clear();
                return false;
            }

            if (touching && !touched)
            {
                if (flying)
                    Settle(now.position);
                Touch(now, lastSpeed);
            }
            if (touching)
            {
                if (now.left)
                    (leftAt, leftPeak) = (now.time, Mathf.Max(leftPeak, now.leftSpeed));
                if (now.right)
                    (rightAt, rightPeak) = (now.time, Mathf.Max(rightPeak, now.rightSpeed));
            }
            else if (touched)
                LetGo(now, speed);
            else
            {
                float bump = Flat(last.velocity) - Flat(now.velocity);
                if (started && bump > LeastBump)
                    Lose(now.position, bump);
            }

            if (started)
            {
                length += step.magnitude;
                if (!touching)
                    top = Mathf.Max(top, speed);
                seconds = now.time - startAt;
                if (path.Count == 0 || (path[path.Count - 1].position - now.position).sqrMagnitude > PointGap * PointGap)
                    path.Add(new CoachPoint { position = now.position, speed = touching ? Mathf.Min(step.magnitude / Mathf.Max(delta, 0.001f), 30f) : speed });
                if (path.Count > MostPoints)
                    path.RemoveRange(0, MostPoints / 5);
            }

            last = now;
            if ((now.position - anchor).sqrMagnitude > StillWithin * StillWithin)
            {
                anchor = now.position;
                anchorAt = now.time;
            }
            return started && now.time > anchorAt + StillFor && Finish(now);
        }

        private bool Finish(CoachSample now)
        {
            if (flying)
                Settle(now.position);
            started = false;
            seconds = Mathf.Max(0f, anchorAt - startAt);
            if (jumps.Count >= 2)
                return true;
            Clear();
            return false;
        }

        private void Touch(CoachSample now, float before)
        {
            touchAt = now.time;
            speedBefore = before;
            leftPeak = rightPeak = 0f;
            leftAt = rightAt = -99f;
        }

        private void LetGo(CoachSample now, float speed)
        {
            float let = last.time;
            if (started && speedBefore - speed > LeastLoss)
                Lose(now.position, speedBefore - speed);
            if (speed < LeastJump)
                return;
            bool left = leftAt > let - SameTouch, right = rightAt > let - SameTouch;
            if (!started)
            {
                started = true;
                startAt = touchAt;
                anchorAt = now.time;
                anchor = now.position;
            }
            if (jumps.Count >= MostJumps)
                jumps.RemoveAt(0);
            jumps.Add(new CoachJump
            {
                hand = left && right ? CoachHand.Both : left ? CoachHand.Left : CoachHand.Right,
                handSpeed = left && right ? Mathf.Max(leftPeak, rightPeak) : left ? leftPeak : rightPeak,
                angle = Mathf.Asin(Mathf.Clamp(now.velocity.y / speed, -1f, 1f)) * Mathf.Rad2Deg,
                distance = -1f,
                touch = Mathf.Max(0f, let - touchAt),
                before = speedBefore,
                after = speed,
                atLimit = now.limit > 0f && speed > now.limit * 0.97f,
                from = now.position
            });
            flying = true;
        }

        private void Settle(Vector3 to)
        {
            flying = false;
            if (jumps.Count == 0 || jumps[jumps.Count - 1].distance >= 0f)
                return;
            CoachJump jump = jumps[jumps.Count - 1];
            // The hand only left the surface for a moment
            if ((to - jump.from).sqrMagnitude < LeastHop * LeastHop)
            {
                jumps.RemoveAt(jumps.Count - 1);
                return;
            }
            jump.distance = Flat(to - jump.from);
            jumps[jumps.Count - 1] = jump;
        }

        private void Lose(Vector3 position, float amount)
        {
            if (losses.Count < MostLosses)
                losses.Add(new CoachLoss { position = position, amount = amount });
        }

        private static float Flat(Vector3 way) => new Vector2(way.x, way.z).magnitude;

        /// <summary>The average speed the jumps of one hand gave you, leaving out jumps with both.</summary>
        public float Average(CoachHand hand, out int count)
        {
            float sum = 0f;
            count = 0;
            foreach (CoachJump jump in jumps)
                if (jump.hand == hand)
                {
                    sum += jump.after;
                    count++;
                }
            return count == 0 ? 0f : sum / count;
        }

        /// <summary>False without enough jumps of each hand, or when both are about the same.</summary>
        public bool WeakHand(out CoachHand hand, out float by)
        {
            float left = Average(CoachHand.Left, out int lefts), right = Average(CoachHand.Right, out int rights);
            hand = left < right ? CoachHand.Left : CoachHand.Right;
            by = Mathf.Max(left, right) <= 0f ? 0f : 1f - Mathf.Min(left, right) / Mathf.Max(left, right);
            return lefts >= EnoughJumps && rights >= EnoughJumps && by >= Weaker;
        }
    }
}
