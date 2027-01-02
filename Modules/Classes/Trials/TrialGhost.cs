/*
 * ii's Stupid Menu  Modules/Classes/Trials/TrialGhost.cs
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
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace iiMenu.Modules.Classes.Trials
{
    public struct TrialFrame
    {
        public Vector3 position, left, right;
        public Quaternion turn, head, leftTurn, rightTurn;

        public static TrialFrame Blend(in TrialFrame a, in TrialFrame b, float t) => new TrialFrame
        {
            position = Vector3.LerpUnclamped(a.position, b.position, t),
            left = Vector3.LerpUnclamped(a.left, b.left, t),
            right = Vector3.LerpUnclamped(a.right, b.right, t),
            turn = Turn(a.turn, b.turn, t),
            head = Turn(a.head, b.head, t),
            leftTurn = Turn(a.leftTurn, b.leftTurn, t),
            rightTurn = Turn(a.rightTurn, b.rightTurn, t)
        };

        private static Quaternion Turn(Quaternion a, Quaternion b, float t)
        {
            float side = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w < 0f ? -t : t, rest = 1f - t;
            return Unit(new Quaternion(a.x * rest + b.x * side, a.y * rest + b.y * side, a.z * rest + b.z * side, a.w * rest + b.w * side));
        }

        public static Quaternion Unit(Quaternion q)
        {
            float length = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return length > 1e-6f && float.IsFinite(length) ? new Quaternion(q.x / length, q.y / length, q.z / length, q.w / length) : new Quaternion(0f, 0f, 0f, 1f);
        }
    }

    /// <summary>
    /// A recorded run: 20 poses a second. In a file: "TG", version, flags (1 modded), course, milliseconds, name, number of poses,
    /// then the poses deflated. A pose is the steps in millimeters since the last one, and the turns and hands in 10 bits a number.
    /// </summary>
    public sealed class TrialGhost
    {
        public const double Interval = 0.05;
        public const int MostFrames = 12000, LargestFile = 512 * 1024;
        private const byte Version = 1;
        private const float Reach = 2f;

        public uint course;
        public int milliseconds;
        public bool modded;
        public string name = "";
        public readonly List<TrialFrame> frames = new List<TrialFrame>();

        private TrialFrame last;
        private double lastAt = -1.0;

        /// <summary>Fills in the poses at even steps, whatever the frame rate is.</summary>
        public void Record(double at, in TrialFrame pose)
        {
            if (frames.Count == 0)
                frames.Add(pose);
            while (frames.Count < MostFrames && frames.Count * Interval <= at)
            {
                double span = at - lastAt;
                frames.Add(lastAt < 0.0 || span <= 0.0 ? pose : TrialFrame.Blend(last, pose, Mathf.Clamp01((float)((frames.Count * Interval - lastAt) / span))));
            }
            last = pose;
            lastAt = at;
        }

        public TrialFrame At(double time)
        {
            double place = Math.Max(0.0, time / Interval);
            int index = (int)Math.Min(place, frames.Count - 1);
            return index >= frames.Count - 1 ? frames[frames.Count - 1] : TrialFrame.Blend(frames[index], frames[index + 1], (float)(place - index));
        }

        /// <summary>True when this is a run of that course that could have happened.</summary>
        public bool Fits(Trial trial, uint id)
        {
            if (course != id || frames.Count < 2 || milliseconds < trial.Fastest() || Math.Abs(frames.Count * Interval * 1000.0 - milliseconds) > 250.0)
                return false;
            return Vector3.Distance(frames[0].position, trial.points[0].Position) < 10f + trial.points[0].Size.magnitude
                && Vector3.Distance(frames[frames.Count - 1].position, trial.points[trial.points.Count - 1].Position) < 10f + trial.points[trial.points.Count - 1].Size.magnitude;
        }

        public byte[] Save()
        {
            using (MemoryStream stream = new MemoryStream())
            {
                using (BinaryWriter writer = new BinaryWriter(stream, Encoding.UTF8, true))
                {
                    writer.Write((byte)'T');
                    writer.Write((byte)'G');
                    writer.Write(Version);
                    writer.Write((byte)(modded ? 1 : 0));
                    writer.Write(course);
                    writer.Write(milliseconds);
                    writer.Write(Trial.Clean(name, 32));
                    writer.Write((ushort)frames.Count);
                }
                using (DeflateStream zip = new DeflateStream(stream, System.IO.Compression.CompressionLevel.Optimal, true))
                using (BinaryWriter writer = new BinaryWriter(zip))
                {
                    int x = 0, y = 0, z = 0;
                    foreach (TrialFrame frame in frames)
                    {
                        Step(writer, frame.position.x, ref x);
                        Step(writer, frame.position.y, ref y);
                        Step(writer, frame.position.z, ref z);
                        writer.Write(Pack(frame.turn));
                        writer.Write(Pack(frame.head));
                        writer.Write(Pack(frame.left));
                        writer.Write(Pack(frame.leftTurn));
                        writer.Write(Pack(frame.right));
                        writer.Write(Pack(frame.rightTurn));
                    }
                }
                return stream.ToArray();
            }
        }

        /// <summary>Null when the bytes are no ghost. They can come from anyone.</summary>
        public static TrialGhost Load(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 16 || bytes.Length > LargestFile || bytes[0] != 'T' || bytes[1] != 'G' || bytes[2] != Version)
                return null;
            try
            {
                using (MemoryStream stream = new MemoryStream(bytes, 3, bytes.Length - 3, false))
                using (BinaryReader reader = new BinaryReader(stream, Encoding.UTF8, true))
                {
                    TrialGhost ghost = new TrialGhost { modded = reader.ReadByte() != 0, course = reader.ReadUInt32(), milliseconds = reader.ReadInt32(), name = Trial.Clean(reader.ReadString(), 32) };
                    int count = reader.ReadUInt16();
                    if (count < 2 || count > MostFrames || ghost.milliseconds <= 0)
                        return null;
                    using (DeflateStream zip = new DeflateStream(stream, CompressionMode.Decompress))
                    using (BinaryReader poses = new BinaryReader(zip))
                    {
                        int x = 0, y = 0, z = 0;
                        for (int i = 0; i < count; i++)
                        {
                            TrialFrame frame = new TrialFrame { position = new Vector3(Step(poses, ref x), Step(poses, ref y), Step(poses, ref z)) };
                            if (Math.Abs(frame.position.x) > 30000f || Math.Abs(frame.position.y) > 30000f || Math.Abs(frame.position.z) > 30000f)
                                return null;
                            frame.turn = UnpackTurn(poses.ReadUInt32());
                            frame.head = UnpackTurn(poses.ReadUInt32());
                            frame.left = UnpackPlace(poses.ReadUInt32());
                            frame.leftTurn = UnpackTurn(poses.ReadUInt32());
                            frame.right = UnpackPlace(poses.ReadUInt32());
                            frame.rightTurn = UnpackTurn(poses.ReadUInt32());
                            ghost.frames.Add(frame);
                        }
                    }
                    return ghost;
                }
            }
            catch (Exception exception) when (exception is IOException || exception is InvalidDataException || exception is ArgumentException || exception is FormatException)
            {
                return null;
            }
        }

        private static void Step(BinaryWriter writer, float value, ref int last)
        {
            int now = (int)Math.Round(value * 1000.0), step = unchecked(now - last);
            last = now;
            uint bits = (uint)((step << 1) ^ (step >> 31));
            for (; bits >= 128; bits >>= 7)
                writer.Write((byte)(bits | 128));
            writer.Write((byte)bits);
        }

        private static float Step(BinaryReader reader, ref int last)
        {
            uint bits = 0;
            for (int shift = 0; shift < 35; shift += 7)
            {
                byte part = reader.ReadByte();
                bits |= (uint)(part & 127) << shift;
                if (part < 128)
                    break;
            }
            last = unchecked(last + ((int)(bits >> 1) ^ -(int)(bits & 1)));
            return last * 0.001f;
        }

        private static uint Ten(float value, float range) => (uint)Math.Round((Mathf.Clamp(value / range, -1f, 1f) + 1f) * 511.5f);
        private static float Ten(uint value, float range) => ((value & 1023) / 511.5f - 1f) * range;

        private static uint Pack(Vector3 place) => Ten(place.x, Reach) | Ten(place.y, Reach) << 10 | Ten(place.z, Reach) << 20;
        private static Vector3 UnpackPlace(uint bits) => new Vector3(Ten(bits, Reach), Ten(bits >> 10, Reach), Ten(bits >> 20, Reach));

        // The largest of the four is left out, the others are never above 0.7072
        private const float Most = 0.7072f;

        private static uint Pack(Quaternion turn)
        {
            turn = TrialFrame.Unit(turn);
            int largest = 0;
            for (int i = 1; i < 4; i++)
                if (Mathf.Abs(turn[i]) > Mathf.Abs(turn[largest]))
                    largest = i;
            float side = turn[largest] < 0f ? -1f : 1f;
            uint bits = (uint)largest << 30;
            for (int i = 0, slot = 0; i < 4; i++)
                if (i != largest)
                    bits |= Ten(turn[i] * side, Most) << (10 * slot++);
            return bits;
        }

        private static Quaternion UnpackTurn(uint bits)
        {
            int largest = (int)(bits >> 30);
            Quaternion turn = default;
            float sum = 0f;
            for (int i = 0, slot = 0; i < 4; i++)
                if (i != largest)
                {
                    turn[i] = Ten(bits >> (10 * slot++), Most);
                    sum += turn[i] * turn[i];
                }
            turn[largest] = Mathf.Sqrt(Mathf.Max(0f, 1f - sum));
            return TrialFrame.Unit(turn);
        }
    }
}
