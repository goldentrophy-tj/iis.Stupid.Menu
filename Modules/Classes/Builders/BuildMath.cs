/*
 * ii's Stupid Menu  Modules/Classes/Builders/BuildMath.cs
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

namespace iiMenu.Modules.Classes.Builders
{
    /// <summary>The shapes and the motion of the builders mods, for a player of normal size. It gives the same result at any frame rate.</summary>
    public static class BuildMath
    {
        private const float MostSag = 1.5f, SagPerMeter = 0.035f;

        public static float Sag(float length) => Mathf.Min(length * SagPerMeter, MostSag);

        /// <summary>A hanging cable is a parabola here, which one curve of the game's splines can follow exactly.</summary>
        public static Vector3 Hang(Vector3 from, Vector3 to, float sag, float t) => Vector3.Lerp(from, to, t) + Vector3.down * (4f * sag * t * (1f - t));

        public static Vector3[] Spline(Vector3 from, Vector3 to, float sag)
        {
            Vector3 pull = (from + to) * 0.5f + Vector3.down * (2f * sag);
            return new[] { from, from + (pull - from) * (2f / 3f), to + (pull - to) * (2f / 3f), to };
        }

        /// <summary>The part of a cable between two places on it, which is a cable again.</summary>
        public static void Cut(ref Vector3 from, ref Vector3 to, ref float sag, float start, float end)
        {
            (Vector3 first, Vector3 last) = (Hang(from, to, sag, start), Hang(from, to, sag, end));
            sag *= (end - start) * (end - start);
            (from, to) = (first, last);
        }

        public static Vector3 Aim(float yaw, float pitch)
        {
            (yaw, pitch) = (yaw * Mathf.Deg2Rad, pitch * Mathf.Deg2Rad);
            return new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
        }

        /// <summary>100 in the middle, 10 at the edge and 0 outside.</summary>
        public static int Points(float away, float radius) => away > radius ? 0 : 100 - 10 * Mathf.Min(9, Mathf.FloorToInt(away / radius * 10f));
    }

    /// <summary>Sliding along a line of points, like a cable, a rail or the edge of a roof.</summary>
    public sealed class GrindMotion
    {
        private const float SmallStep = 1f / 240f, Rub = 0.35f, Wind = 0.006f;

        public readonly List<Vector3> path = new List<Vector3>();
        public int piece;
        public float along, speed;

        private float Length(int piece) => Vector3.Distance(path[piece], path[piece + 1]);

        public Vector3 Way => (path[piece + 1] - path[piece]).normalized;
        public Vector3 Point => path[piece] + Way * along;
        public Vector3 Velocity => Way * speed;

        /// <returns>False once it slid off an end.</returns>
        public bool Step(float gravity, float delta)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(delta / SmallStep));
            float step = delta / steps;
            for (int i = 0; i < steps; i++)
            {
                float slow = (Rub + Wind * speed * speed) * step;
                speed -= gravity * Way.y * step;
                speed = Mathf.MoveTowards(speed, 0f, slow);
                along += speed * step;
                while (along > Length(piece))
                {
                    if (piece + 2 >= path.Count)
                    {
                        along = Length(piece);
                        return false;
                    }
                    along -= Length(piece++);
                }
                while (along < 0f)
                {
                    if (piece == 0)
                    {
                        along = 0f;
                        return false;
                    }
                    along += Length(--piece);
                }
            }
            return true;
        }

        /// <summary>Finds the place on the path closest to a point and starts there.</summary>
        /// <returns>How far away it is.</returns>
        public float Start(Vector3 point)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < path.Count; i++)
            {
                Vector3 line = path[i + 1] - path[i];
                float length = line.magnitude, at = Mathf.Clamp(Vector3.Dot(point - path[i], line) / Mathf.Max(length, 0.0001f), 0f, length);
                float away = (path[i] + line * (at / Mathf.Max(length, 0.0001f)) - point).sqrMagnitude;
                if (away >= best)
                    continue;
                (best, piece, along) = (away, i, at);
            }
            return Mathf.Sqrt(best);
        }
    }

    /// <summary>The bounces of a pogo stick. A push at the lowest point gives the most height.</summary>
    public sealed class PogoMotion
    {
        private const float Keep = 0.82f, Window = 0.24f, Hop = 2.3f, Stroke = 0.3f, Reach = 4.5f, Steer = 7f, AirSteer = 0.7f;

        private float clock, pushAt = -9f, landed, fall, rise, deep, down, up, sunk;
        private bool pushed;

        public bool Down { get; private set; }
        /// <summary>How well the last bounce was timed, from 0 to 1.</summary>
        public float Quality { get; private set; }
        /// <summary>How far the spring is pressed in.</summary>
        public float Sunk => sunk;
        public float Left { get; private set; }

        public void Push() => (pushAt, pushed) = (clock, true);

        /// <param name="gap">How far the foot is above the ground. Infinite without any.</param>
        /// <param name="lean">Level with the ground and at most 1 long.</param>
        /// <returns>True when it left the ground in this step.</returns>
        public bool Step(ref Vector3 velocity, float gap, Vector3 lean, float gravity, float top, float delta)
        {
            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
            float before = -sunk, used = 0f;
            if (!Down)
            {
                // The physics engine adds a whole step of gravity before it moves, half a step too early
                float speed = velocity.y - 0.5f * gravity * delta, fallen = speed * delta - 0.5f * gravity * delta * delta;
                flat = Vector3.Lerp(lean * Reach, flat, Mathf.Exp(-AirSteer * lean.magnitude * delta));
                if (velocity.y > 0.5f || gap + fallen > 0f)
                {
                    clock += delta;
                    velocity = new Vector3(flat.x, velocity.y, flat.z);
                    return false;
                }
                gap = Mathf.Max(gap, 0f);
                fall = Mathf.Max(Mathf.Sqrt(speed * speed + 2f * gravity * gap), 0.5f);
                used = Mathf.Clamp(2f * gap / Mathf.Max(fall - speed, 0.01f), 0f, delta);
                before = gap;
                Down = true;
                Quality = 0f;
                landed = clock + used;
                deep = Mathf.Min(Stroke, fall / 9f);
                down = Mathf.PI * deep / (2f * fall);
                rise = 0f;
            }

            clock += delta;
            flat = Vector3.Lerp(lean * Reach, flat, Mathf.Exp(-Steer * (delta - used)));
            float since = clock - landed;
            if (since > down && rise == 0f)
            {
                rise = Out(gravity, top);
                up = Mathf.PI * deep / (2f * rise);
            }
            if (rise == 0f || since < down + up)
            {
                sunk = rise == 0f ? deep * Mathf.Sin(since * Mathf.PI * 0.5f / down) : deep * Mathf.Cos((since - down) * Mathf.PI * 0.5f / up);
                velocity = new Vector3(flat.x, (-sunk - before) / delta, flat.z);
                return false;
            }

            Left = Out(gravity, top);
            Down = pushed = false;
            sunk = 0f;
            velocity = new Vector3(flat.x, Left + 0.5f * gravity * delta, flat.z);
            return true;
        }

        private float Out(float gravity, float top)
        {
            float late = Mathf.Abs(pushAt - landed - down) / Window;
            Quality = pushed && late < 1f ? 1f - late * late : 0f;
            float energy = Mathf.Max(fall * fall * Keep, Hop * Hop) + 2f * gravity * (top * 0.24f) * Quality;
            return Mathf.Sqrt(Mathf.Min(energy, 2f * gravity * top));
        }
    }
}
