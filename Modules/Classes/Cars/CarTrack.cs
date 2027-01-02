/*
 * ii's Stupid Menu  Modules/Classes/Cars/CarTrack.cs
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

using iiMenu.Modules.Classes.Trials;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace iiMenu.Modules.Classes.Cars
{
    /// <summary>A course of Parkour Trials that cars can race on: the way through it, the places at the start and how far everyone is. Plain math, so it runs without the game.</summary>
    public sealed class CarTrack
    {
        public const float GateHeight = 3f, GateDepth = 1f, RowGap = 2f;
        private const float Near = 0.9f;

        public readonly Trial trial;
        public readonly uint id;
        public readonly bool loop;
        /// <summary>The middle of every gate. On a loop the last one is the start again.</summary>
        public readonly Vector3[] points;
        /// <summary>How far each gate is from the start along the way.</summary>
        public readonly float[] at;
        private readonly TrialZone[] zones;

        public int Last => points.Length - 1;
        public float Length => at[Last];

        public CarTrack(Trial trial)
        {
            this.trial = trial;
            id = trial.Id();
            points = new Vector3[trial.points.Count];
            at = new float[points.Length];
            zones = new TrialZone[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = trial.points[i].Position;
                zones[i] = new TrialZone(trial.points[i]);
                at[i] = i == 0 ? 0f : at[i - 1] + Vector3.Distance(points[i - 1], points[i]);
            }
            loop = points.Length > 3 && (points[0] - points[Last]).sqrMagnitude < 0.01f;
        }

        public bool Crossed(int gate, Vector3 from, Vector3 to) => zones[gate].Cross(from, to, Near, out _, out _);

        /// <summary>A place along the way and where it goes from there. Before the start counts back from the end of a loop.</summary>
        public Vector3 At(float distance, out Vector3 way)
        {
            if (loop)
                distance = Mathf.Repeat(distance, Length);
            int i = 1;
            while (i < Last && at[i] < distance)
                i++;
            way = (points[i] - points[i - 1]).normalized;
            return points[i - 1] + way * (distance - at[i - 1]);
        }

        /// <summary>Where the car in that place waits, and the gate it has to go to first.</summary>
        public void Slot(int place, out Vector3 position, out Vector3 way, out int first)
        {
            float distance = loop ? -2.5f - place * RowGap : Mathf.Min(place * RowGap, Length * 0.5f);
            position = At(distance, out way);
            first = loop ? 0 : 1;
            while (!loop && first < Last && at[first] <= distance + Near)
                first++;
            float side = Mathf.Min(1.2f, trial.points[loop ? Last - 1 : 0].size[0] * 0.5f - 1f) * (place % 2 == 0 ? -1f : 1f);
            position += Vector3.Cross(Vector3.up, way).normalized * Mathf.Min(side, 1.2f);
        }

        /// <summary>How far someone is in the whole race. next is the gate they go to.</summary>
        public float Progress(int lap, int next, Vector3 position)
        {
            next = Mathf.Clamp(next, 0, Last);
            float left = Vector3.Distance(position, points[next]);
            if (next == 0)
                return -left;
            return Mathf.Max(0, lap - 1) * Length + Mathf.Max(at[next - 1], at[next] - left);
        }

        #region Items
        /// <summary>The gates with item boxes: about every 35 m, and never the start.</summary>
        public List<int> BoxGates()
        {
            List<int> gates = new List<int>();
            float next = 18f;
            for (int i = 1; i < Last && gates.Count < 8; i++)
                if (at[i] >= next)
                {
                    gates.Add(i);
                    next = at[i] + 35f;
                }
            return gates;
        }

        /// <summary>Boxes next to each other in a gate, as many as fit.</summary>
        public Vector3[] Boxes(int gate)
        {
            TrialPoint point = trial.points[gate];
            int count = point.size[0] > 7f ? 3 : point.size[0] > 4.5f ? 2 : 1;
            Vector3[] boxes = new Vector3[count];
            float turn = point.turn * Mathf.Deg2Rad;
            Vector3 right = new Vector3(Mathf.Cos(turn), 0f, -Mathf.Sin(turn));
            for (int i = 0; i < count; i++)
                boxes[i] = points[gate] + right * ((i - (count - 1) * 0.5f) * 2.2f) + Vector3.down * (point.size[1] * 0.5f - 0.75f);
            return boxes;
        }
        #endregion

        #region Packets
        public static bool Write(BinaryWriter writer, Trial trial)
        {
            writer.Write(Trial.Clean(trial.name, 32));
            writer.Write(Trial.Clean(trial.author, 32));
            writer.Write(Trial.Clean(trial.map, 32));
            writer.Write(Trial.Clean(trial.customMap, 32));
            writer.Write((byte)trial.points.Count);
            int[] before = new int[3];
            for (int i = 0; i < trial.points.Count; i++)
            {
                TrialPoint point = trial.points[i];
                for (int axis = 0; axis < 3; axis++)
                {
                    int whole = (int)Math.Round(point.position[axis] * 100.0), step = whole - before[axis];
                    before[axis] = whole;
                    if (i == 0)
                        writer.Write(whole);
                    else if (Math.Abs(step) > short.MaxValue)
                        return false;
                    else
                        writer.Write((short)step);
                }
                foreach (float size in point.size)
                    writer.Write((ushort)Math.Round(size * 100.0));
                writer.Write((short)Math.Round(Mathf.DeltaAngle(0f, point.turn) * 10f));
            }
            return true;
        }

        /// <summary>Null when something is wrong with it.</summary>
        public static Trial Read(BinaryReader reader)
        {
            Trial trial = new Trial { name = reader.ReadString(), author = reader.ReadString(), map = reader.ReadString(), customMap = reader.ReadString(), kind = CarRaces.Kind };
            int count = reader.ReadByte();
            if (count > Trial.MostPoints)
                return null;
            int[] before = new int[3];
            for (int i = 0; i < count; i++)
            {
                TrialPoint point = new TrialPoint { position = new float[3], size = new float[3], touch = "body" };
                for (int axis = 0; axis < 3; axis++)
                {
                    before[axis] += i == 0 ? reader.ReadInt32() : reader.ReadInt16();
                    point.position[axis] = before[axis] / 100f;
                }
                for (int axis = 0; axis < 3; axis++)
                    point.size[axis] = reader.ReadUInt16() / 100f;
                point.turn = Mathf.Repeat(reader.ReadInt16() / 10f, 360f);
                trial.points.Add(point);
            }
            return Trial.Check(trial) == null ? trial : null;
        }
        #endregion
    }

    /// <summary>Turns a drive into gates.</summary>
    public sealed class CarTrackRecorder
    {
        private const float Gap = 8f, Shortest = 3.5f, Turn = 30f;

        public readonly List<TrialPoint> points = new List<TrialPoint>();
        private Vector3 last;
        private float lastTurn, length, gap = Gap;
        public float Length => length;

        private static float Round(float value) => (float)Math.Round(value * 100.0) / 100f;

        private static TrialPoint Gate(Vector3 position, float turn, float left, float right)
        {
            left = Mathf.Clamp(left, 1.5f, 5f);
            right = Mathf.Clamp(right, 1.5f, 5f);
            float angle = turn * Mathf.Deg2Rad;
            position += new Vector3(Mathf.Cos(angle), 0f, -Mathf.Sin(angle)) * ((right - left) * 0.5f) + Vector3.up * (CarTrack.GateHeight * 0.5f - 0.2f);
            return new TrialPoint
            {
                position = new[] { Round(position.x), Round(position.y), Round(position.z) }, size = new[] { Round(left + right), CarTrack.GateHeight, CarTrack.GateDepth }, turn = Mathf.Repeat(Mathf.Round(turn), 360f), touch = "body"
            };
        }

        /// <summary>Call it while the car drives. left and right are how much room there is beside it. True when this closed a loop.</summary>
        public bool Add(Vector3 position, float turn, float left, float right)
        {
            if (points.Count > 0)
            {
                float far = Vector3.Distance(position, last), bend = Mathf.Abs(Mathf.DeltaAngle(lastTurn, turn));
                Vector3 back = position + Vector3.up * (CarTrack.GateHeight * 0.5f - 0.2f) - points[0].Position;
                if (length + far > 30f && points.Count > 3 && back.magnitude < 3.5f && Mathf.Abs(Mathf.DeltaAngle(points[0].turn, turn)) < 60f)
                {
                    if (far < Shortest)
                        points.RemoveAt(points.Count - 1);
                    length += far;
                    points.Add(new TrialPoint { position = (float[])points[0].position.Clone(), size = (float[])points[0].size.Clone(), turn = points[0].turn, touch = "body" });
                    return true;
                }
                if (far < gap && (far < Shortest || bend < Turn))
                    return false;
                length += far;
            }
            points.Add(Gate(position, turn, left, right));
            last = position;
            lastTurn = turn;
            if (points.Count < Trial.MostPoints - 2)
                return false;
            // A long one keeps every second gate and goes on with bigger gaps
            for (int i = points.Count - 2; i > 0; i -= 2)
                points.RemoveAt(i);
            gap *= 2f;
            return false;
        }

        /// <summary>Ends it where the car is now. False when it is too short to race on.</summary>
        public bool Finish(Vector3 position, float turn, float left, float right)
        {
            if (Vector3.Distance(position, last) > 1f)
            {
                length += Vector3.Distance(position, last);
                points.Add(Gate(position, turn, left, right));
            }
            return points.Count > 2 && length > 20f;
        }
    }

    /// <summary>A rocket follows the way from gate to gate and turns to a car when one is close.</summary>
    public struct CarRocket
    {
        public const float Speed = 15f, Life = 6f;
        public Vector3 position;
        public Vector3 way;
        public int next;
        public float age;

        public void Move(CarTrack track, Vector3? prey, float delta)
        {
            age += delta;
            Vector3 goal = prey ?? track.points[next] + Vector3.down * (CarTrack.GateHeight * 0.5f - 0.7f), to = goal - position;
            if (to.sqrMagnitude > 0.0001f)
                way = Vector3.RotateTowards(way, to.normalized, 7f * delta, 1f).normalized;
            position += way * (Speed * delta);
            if (prey == null && (to.magnitude < 2.5f || Vector3.Dot(to, way) < 0f && to.magnitude < 6f))
                next = next < track.Last ? next + 1 : track.loop ? 1 : next;
        }
    }
}
