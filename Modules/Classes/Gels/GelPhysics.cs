/*
 * ii's Stupid Menu  Modules/Classes/Gels/GelPhysics.cs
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

namespace iiMenu.Modules.Classes.Gels
{
    /// <summary>The math and the packet format of Hamster Ball, Paint Gels and Gravity Planets. It needs nothing from the game, so it can be tested without it.</summary>
    public static class GelPhysics
    {
        #region Ball

        public const float BallRadius = 0.8f, EyeHeight = 0.12f;
        private const float Touch = 0.72f, HandGrip = 14f, StickPush = 7f, StickSpeed = 8f, SpinStop = 3f, LeastPush = 0.25f;

        /// <summary>Turns the ball with a hand that wipes over its inside. hand is where it is from the middle of the ball, both are for a ball of normal size.</summary>
        /// <returns>How hard the hand pushes, from 0 to 1.</returns>
        public static float Push(ref Vector3 spin, Vector3 hand, Vector3 velocity, float strength, float delta)
        {
            float away = hand.magnitude;
            if (away < BallRadius * Touch)
                return 0f;
            Vector3 normal = hand / away, along = Vector3.ProjectOnPlane(velocity, normal);
            float speed = along.magnitude;
            if (speed < LeastPush)
                return 0f;
            Vector3 way = along / speed, wall = Vector3.Cross(spin, normal * BallRadius);
            // A hand that is slower than the wall slides over it, so resting one on the ball never brakes
            float missing = speed * strength - Vector3.Dot(wall, way);
            if (missing <= 0f)
                return 0f;
            spin += Vector3.Cross(normal, way) * (missing / BallRadius * (1f - Mathf.Exp(-HandGrip * delta)));
            return Mathf.Clamp01(missing / 3f);
        }

        /// <param name="way">Where to go, as long as the joystick is pushed.</param>
        public static void Steer(ref Vector3 spin, Vector3 way, Vector3 up, float delta)
        {
            float around = Vector3.Dot(spin, up);
            Vector3 rolling = spin - up * around;
            if (way.sqrMagnitude > 0.02f)
                rolling = Vector3.MoveTowards(rolling, Vector3.Cross(up, way) * (StickSpeed / BallRadius), StickPush / BallRadius * delta);
            spin = rolling + up * (around * Mathf.Exp(-SpinStop * delta));
        }

        /// <summary>What my ball gets when it meets another one of the same weight, or nothing when they already move apart.</summary>
        public static Vector3 Bump(Vector3 away, Vector3 mine, Vector3 other)
        {
            float closing = Vector3.Dot(mine - other, away);
            return closing < -0.1f ? away * (-closing * 0.9f) : Vector3.zero;
        }

        #endregion

        #region Gels

        public const byte Water = 0, Blue = 1, Orange = 2, White = 3, Kinds = 4;
        public const float FastestBounce = 20f;
        private const float Keep = 0.95f, RushPush = 9f, RushStart = 0.6f;

        /// <param name="before">The speed from before the touch, because hands stop you when they touch something.</param>
        public static Vector3 Bounce(Vector3 velocity, Vector3 before, Vector3 normal, float power)
        {
            float into = Mathf.Max(0f, -Vector3.Dot(before, normal)), outward = Mathf.Max(0f, Vector3.Dot(velocity, normal));
            Vector3 along = Vector3.ProjectOnPlane(before, normal);
            return along + normal * Mathf.Max(outward, Mathf.Min(FastestBounce, Mathf.Max(power, into * Keep)));
        }

        /// <summary>Speeds up along the gel. reached is how fast you already were on it, which also undoes the friction of the ground.</summary>
        public static Vector3 Rush(Vector3 velocity, Vector3 normal, ref float reached, float fastest, float delta)
        {
            Vector3 along = Vector3.ProjectOnPlane(velocity, normal), rest = velocity - along;
            float speed = along.magnitude;
            // Something stopped you, so it starts over
            if (speed < reached * 0.4f || speed < RushStart)
            {
                reached = speed;
                return velocity;
            }
            reached = Mathf.Max(speed, Mathf.Min(fastest, Mathf.Max(speed, reached) + RushPush * delta));
            return rest + along * (reached / speed);
        }

        #endregion

        #region Planets

        public const float LeastPlanet = 1.5f, MostPlanet = 8f;
        private const float Stay = 0.5f;

        /// <summary>How far above its ground a planet pulls.</summary>
        public static float Reach(float radius) => 2f + radius * 0.8f;

        /// <summary>Small planets pull harder, or you would leave them with every step.</summary>
        public static float Pull(float radius) => Mathf.Clamp(Mathf.Sqrt(6f / radius), 1f, 1.6f);

        /// <summary>The planet whose ground is closest. The one you are on keeps you a little longer, so it never flickers between two.</summary>
        public static int Closest(IReadOnlyList<Vector4> planets, Vector3 at, int current)
        {
            int best = -1;
            float least = float.MaxValue;
            for (int i = 0; i < planets.Count; i++)
            {
                float radius = planets[i].w, above = ((Vector3)planets[i] - at).magnitude - radius - (i == current ? Stay : 0f);
                if (above > Reach(radius) || above >= least)
                    continue;
                least = above;
                best = i;
            }
            return best;
        }

        #endregion

        #region Packets

        public const int PointSize = 9, SplatSize = 12, PlanetSize = 11;
        private const float Farthest = 80000f;

        public static void PutPoint(byte[] to, int at, Vector3 point)
        {
            for (int i = 0; i < 3; i++)
            {
                int value = Mathf.RoundToInt(Mathf.Clamp(point[i], -Farthest, Farthest) * 100f);
                to[at + i * 3] = (byte)value;
                to[at + i * 3 + 1] = (byte)(value >> 8);
                to[at + i * 3 + 2] = (byte)(value >> 16);
            }
        }

        public static Vector3 GetPoint(byte[] from, int at)
        {
            Vector3 point = Vector3.zero;
            for (int i = 0; i < 3; i++)
                point[i] = (from[at + i * 3] | from[at + i * 3 + 1] << 8 | (sbyte)from[at + i * 3 + 2] << 16) / 100f;
            return point;
        }

        public static void PutSplat(byte[] to, int at, Vector3 point, Vector3 normal, float radius, byte gel)
        {
            PutPoint(to, at, point);
            normal /= Mathf.Abs(normal.x) + Mathf.Abs(normal.y) + Mathf.Abs(normal.z);
            Vector2 flat = new Vector2(normal.x, normal.z);
            if (normal.y < 0f)
                flat = Fold(flat);
            to[at + 9] = (byte)(sbyte)Mathf.RoundToInt(flat.x * 127f);
            to[at + 10] = (byte)(sbyte)Mathf.RoundToInt(flat.y * 127f);
            to[at + 11] = (byte)(gel & 3 | Mathf.Clamp(Mathf.RoundToInt(radius * 80f) - 1, 0, 63) << 2);
        }

        public static void GetSplat(byte[] from, int at, out Vector3 point, out Vector3 normal, out float radius, out byte gel)
        {
            point = GetPoint(from, at);
            Vector2 flat = new Vector2((sbyte)from[at + 9] / 127f, (sbyte)from[at + 10] / 127f);
            float up = 1f - Mathf.Abs(flat.x) - Mathf.Abs(flat.y);
            if (up < 0f)
                flat = Fold(flat);
            normal = new Vector3(flat.x, up, flat.y).normalized;
            radius = ((from[at + 11] >> 2) + 1) / 80f;
            gel = (byte)(from[at + 11] & 3);
        }

        private static Vector2 Fold(Vector2 flat) =>
            new Vector2((1f - Mathf.Abs(flat.y)) * (flat.x >= 0f ? 1f : -1f), (1f - Mathf.Abs(flat.x)) * (flat.y >= 0f ? 1f : -1f));

        #endregion
    }
}
