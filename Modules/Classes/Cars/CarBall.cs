/*
 * ii's Stupid Menu  Modules/Classes/Cars/CarBall.cs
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
using UnityEngine;

namespace iiMenu.Modules.Classes.Cars
{
    /// <summary>Where the ball is at a moment of the clock of the room, and who touched it last. Positions are next to the middle of the pitch.</summary>
    public struct CarBallState
    {
        public Vector3 position, velocity, spin;
        /// <summary>Milliseconds on the clock of the room.</summary>
        public int time, claimed;
        /// <summary>Goes up with every kickoff, and with every time the ball changes hands.</summary>
        public ushort kickoff, touch;
        /// <summary>How many times whoever has it pushed it, also while it only rolls along with the car.</summary>
        public ushort pushes;
        /// <summary>Actor number of who has the ball, 0 after a kickoff.</summary>
        public int owner;
    }

    /// <summary>The sizes of a pitch. X goes across, Z from goal to goal.</summary>
    public sealed class CarPitch
    {
        public static readonly string[] Names = { "Small", "Medium", "Large" };
        public const float Height = 10f, GoalHeight = 4.2f, GoalDepth = 3.5f;

        public readonly float halfWidth, halfLength, corner, goal;

        private CarPitch(float width, float length)
        {
            halfWidth = width * 0.5f;
            halfLength = length * 0.5f;
            corner = width * 0.16f;
            goal = width * 0.16f;
        }

        public static readonly CarPitch[] All = { new CarPitch(24f, 36f), new CarPitch(32f, 48f), new CarPitch(44f, 66f) };

        /// <summary>The way out of the cut off corners.</summary>
        public float CornerReach => (halfWidth + halfLength - corner) * Half;
        public const float Half = 0.70710678f;
    }

    /// <summary>A car as the ball sees it.</summary>
    public struct CarBox
    {
        public Vector3 center, right, up, forward, half, velocity, turning;
    }

    /// <summary>
    /// The ball. Everybody works out the same flight from the same start, so only hits are sent. Whoever hits it has it from then on.
    /// Two hits at the same time: the earlier one counts, and everybody picks the same. Plain math, so it runs without the game.
    /// </summary>
    public sealed class CarBall
    {
        public const int Step = 8;
        private const int Longest = 1500;
        private const float Delta = Step / 1000f, Gravity = 8f, Bounce = 0.62f, Grip = 0.35f, Roll = 0.22f, Air = 0.03f, Fastest = 26f;

        public readonly CarPitch pitch;
        public readonly float radius;
        public CarBallState state;
        private Vector3 wrong;

        /// <summary>Where to draw it. A correction from someone else is not a jump but fades in.</summary>
        public Vector3 Shown => state.position + wrong;

        public CarBall(CarPitch pitch, float radius)
        {
            this.pitch = pitch;
            this.radius = radius;
        }

        public void Kickoff(ushort number, int at)
        {
            state = new CarBallState { position = new Vector3(0f, radius, 0f), time = at, claimed = at, kickoff = number };
            wrong = Vector3.zero;
        }

        /// <summary>1 when it is in the goal at +Z, -1 at -Z.</summary>
        public int Goal => state.position.z > pitch.halfLength + radius ? 1 : state.position.z < -pitch.halfLength - radius ? -1 : 0;

        public void Advance(int now)
        {
            // Away for long, like when the game was frozen
            if (now - state.time > Longest)
                state.time = now - Longest;
            while (now - state.time >= Step)
            {
                Move();
                state.time += Step;
            }
        }

        public void Fade(float delta) => wrong *= Mathf.Exp(-9f * delta);

        private void Move()
        {
            bool grounded = state.position.y <= radius + 0.005f && Mathf.Abs(state.velocity.y) < 0.3f;
            state.velocity *= 1f - (grounded ? Roll : Air) * Delta;
            if (grounded)
                state.spin *= 1f - Roll * Delta;
            state.velocity.y -= Gravity * Delta;
            state.position += Vector3.ClampMagnitude(state.velocity, Fastest) * Delta;
            Walls();
            state.velocity = Vector3.ClampMagnitude(state.velocity, Fastest);
        }

        private void Walls()
        {
            float x = Mathf.Abs(state.position.x), z = Mathf.Abs(state.position.z), signX = Mathf.Sign(state.position.x), signZ = Mathf.Sign(state.position.z), r = radius;
            Plane(Vector3.up, state.position.y - r);
            Plane(Vector3.down, CarPitch.Height - state.position.y - r);
            if (z > pitch.halfLength)
            {
                Plane(new Vector3(0f, 0f, -signZ), pitch.halfLength + CarPitch.GoalDepth - z - r);
                Plane(new Vector3(-signX, 0f, 0f), pitch.goal - x - r);
                Plane(Vector3.down, CarPitch.GoalHeight - state.position.y - r);
                return;
            }
            Plane(new Vector3(-signX, 0f, 0f), pitch.halfWidth - x - r);
            Plane(new Vector3(-signX, 0f, -signZ) * CarPitch.Half, pitch.CornerReach - (x + z) * CarPitch.Half - r);
            if (x >= pitch.goal || state.position.y >= CarPitch.GoalHeight)
            {
                Plane(new Vector3(0f, 0f, -signZ), pitch.halfLength - z - r);
                return;
            }
            // In front of the goal only the posts and the bar are in the way
            bool post = pitch.goal - x < CarPitch.GoalHeight - state.position.y;
            Vector3 edge = new Vector3(post ? signX * pitch.goal : state.position.x, post ? state.position.y : CarPitch.GoalHeight, signZ * pitch.halfLength), away = state.position - edge;
            float far = away.magnitude;
            if (far < r && far > 0.0001f)
                Plane(away / far, far - r);
        }

        /// <summary>room is how far the ball is away from it, less than nothing when it is inside.</summary>
        private void Plane(Vector3 normal, float room)
        {
            if (room >= 0f)
                return;
            state.position -= normal * room;
            float into = Vector3.Dot(state.velocity, normal);
            if (into >= 0f)
                return;
            float back = into < -0.5f ? -into * Bounce : 0f, push = back - into;
            state.velocity += normal * push;
            Rub(normal, push, Vector3.zero);
        }

        // What slides at the point that touches turns into spin
        private void Rub(Vector3 normal, float push, Vector3 surface)
        {
            Vector3 arm = normal * -radius, slide = state.velocity + Vector3.Cross(state.spin, arm) - surface;
            slide -= normal * Vector3.Dot(slide, normal);
            float speed = slide.magnitude;
            if (speed < 0.0001f)
                return;
            Vector3 change = slide / -speed * Mathf.Min(Grip * push, speed * (2f / 7f));
            state.velocity += change;
            state.spin += Vector3.Cross(arm, change) / (0.4f * radius * radius);
        }

        /// <summary>
        /// Lets one of your cars hit the ball. It is yours then. stop is how much speed the car loses, for a ball that can not get away.
        /// Call it after Advance.
        /// </summary>
        public bool Hit(CarBox car, int me, int now, out Vector3 stop)
        {
            stop = Vector3.zero;
            if (now < state.time)
                return false;
            if (!Touches(car, out Vector3 normal, out float deep, out Vector3 point))
                return false;

            Vector3 surface = car.velocity + Vector3.Cross(car.turning, point - car.center);
            float into = Vector3.Dot(state.velocity - surface, normal);
            // Without this a ball that rolls along with the car would be sent over and over
            if (into > -0.02f && deep < 0.01f)
                return false;

            state.position += normal * deep;
            if (into < 0f)
            {
                float push = -into * (into < -0.5f ? 1.5f : 1f);
                state.velocity += normal * push;
                Rub(normal, push, surface);
                if (into < -1f)
                {
                    Vector3 way = state.position - car.center;
                    way.y *= 0.4f;
                    state.velocity += way.normalized * (-into * 0.45f);
                }
            }
            Walls();
            state.velocity = Vector3.ClampMagnitude(state.velocity, Fastest);
            if (Touches(car, out normal, out deep, out _) && deep > 0.02f)
                stop = normal * -Mathf.Max(0f, Vector3.Dot(car.velocity, normal));

            if (state.owner != me)
            {
                state.owner = me;
                state.touch++;
                state.claimed = now;
                state.pushes = 0;
            }
            state.pushes++;
            return true;
        }

        private bool Touches(CarBox car, out Vector3 normal, out float deep, out Vector3 point)
        {
            Vector3 way = state.position - car.center;
            Vector3 local = new Vector3(Vector3.Dot(way, car.right), Vector3.Dot(way, car.up), Vector3.Dot(way, car.forward));
            Vector3 near = Vector3.Max(-car.half, Vector3.Min(car.half, local));
            point = car.center + car.right * near.x + car.up * near.y + car.forward * near.z;
            Vector3 away = state.position - point;
            float far = away.magnitude;
            normal = far > 0.0001f ? away / far : Vector3.up;
            deep = far > 0.0001f ? radius - far : radius + car.half.y;
            return deep > 0f;
        }

        private CarBallState sent;
        private int sentAt;
        private bool settled = true;

        /// <summary>True when it is time to send the ball. certain is for a new owner, and for the last push of one.</summary>
        public bool Due(bool mine, int now, out bool certain)
        {
            bool taken = state.kickoff != sent.kickoff || state.touch != sent.touch || state.owner != sent.owner || state.claimed != sent.claimed, pushed = taken || state.pushes != sent.pushes;
            int since = now - sentAt;
            certain = mine && (taken || !pushed && !settled && since >= 60);
            if (!mine || !certain && since < (pushed ? 66 : 500))
                return false;
            settled = !pushed;
            sent = state;
            sentAt = now;
            return true;
        }

        /// <summary>A state from someone else. True when it is newer than yours and was taken over.</summary>
        public bool Take(CarBallState other, int now)
        {
            if (!Newer(other, state))
                return false;
            Vector3 shown = Shown;
            bool kickoff = other.kickoff != state.kickoff;
            state = other;
            Advance(now);
            wrong = kickoff ? Vector3.zero : Vector3.ClampMagnitude(shown - state.position, 6f);
            return true;
        }

        public static bool Newer(CarBallState one, CarBallState than)
        {
            if (one.kickoff != than.kickoff)
                return (short)(one.kickoff - than.kickoff) > 0;
            if (one.touch != than.touch)
                return (short)(one.touch - than.touch) > 0;
            if (one.owner == than.owner)
                return one.claimed == than.claimed ? (short)(one.pushes - than.pushes) > 0 : one.claimed - than.claimed > 0;
            return one.claimed == than.claimed ? one.owner < than.owner : one.claimed - than.claimed < 0;
        }

        /// <summary>What is sent can not put the ball outside of the pitch or make it faster than it can be.</summary>
        public bool Possible(CarBallState other, int now)
        {
            bool Fine(Vector3 value, float most) => float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z) && value.sqrMagnitude <= most * most;
            return Fine(other.position, 100f) && Fine(other.velocity, Fastest + 1f) && Fine(other.spin, 120f) && Math.Abs((long)now - other.time) < 8000
                && Mathf.Abs(other.position.x) <= pitch.halfWidth && Mathf.Abs(other.position.z) <= pitch.halfLength + CarPitch.GoalDepth && other.position.y >= 0f && other.position.y <= CarPitch.Height;
        }
    }
}
