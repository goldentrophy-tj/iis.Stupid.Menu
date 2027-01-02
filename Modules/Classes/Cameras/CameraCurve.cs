/*
 * ii's Stupid Menu  Modules/Classes/Camera/CameraCurve.cs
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

namespace iiMenu.Modules.Classes.Cameras
{
    /// <summary>The math behind the camera paths: a smooth curve through keys that each have their own time.</summary>
    public static class CameraCurve
    {
        public struct Key
        {
            public float time;
            public Vector3 position;
            public Quaternion rotation;
            public float fov;
        }

        public static float Length(List<Key> keys, bool loop, float gap) =>
            keys.Count < 2 ? 0f : keys[keys.Count - 1].time - keys[0].time + (loop ? gap : 0f);

        /// <summary>Where the camera is at a time. A looping path takes gap seconds to get from the last key back to the first.</summary>
        public static Key Evaluate(List<Key> keys, float time, bool loop, float gap)
        {
            int count = keys.Count;
            if (count == 0) return default;
            if (count == 1) return keys[0];

            float start = keys[0].time;
            float length = Length(keys, loop, gap);
            time = loop && length > 0f ? start + Mathf.Repeat(time - start, length) : Mathf.Clamp(time, start, start + length);

            int index = 0;
            while (index < count - 1 && keys[index + 1].time <= time)
                index++;
            if (!loop && index == count - 1)
                index--;

            Key a = At(keys, index, length), b = At(keys, index + 1, length);
            bool before = loop || index > 0, after = loop || index + 2 < count;
            Key previous = before ? At(keys, index - 1, length) : a;
            Key next = after ? At(keys, index + 2, length) : b;

            float step = b.time - a.time;
            float blend = step > 0f ? (time - a.time) / step : 1f;
            float stepBefore = a.time - previous.time, stepAfter = next.time - b.time;

            Vector4 place = Hermite(Place(previous), Place(a), Place(b), Place(next), stepBefore, step, stepAfter, blend);

            Vector4 turnA = Turn(a), turnB = Near(Turn(b), turnA);
            Vector4 turn = Hermite(Near(Turn(previous), turnA), turnA, turnB, Near(Turn(next), turnB), stepBefore, step, stepAfter, blend).normalized;

            return new Key
            {
                time = time,
                position = new Vector3(place.x, place.y, place.z),
                rotation = new Quaternion(turn.x, turn.y, turn.z, turn.w),
                fov = Mathf.Clamp(place.w, 1f, 179f)
            };
        }

        private static Key At(List<Key> keys, int index, float length)
        {
            int count = keys.Count;
            Key key = keys[(index + count) % count];
            if (index < 0) key.time -= length;
            if (index >= count) key.time += length;
            return key;
        }

        private static Vector4 Place(Key key) => new Vector4(key.position.x, key.position.y, key.position.z, key.fov);
        private static Vector4 Turn(Key key) => new Vector4(key.rotation.x, key.rotation.y, key.rotation.z, key.rotation.w);

        // A rotation and its negative look the same, but only one of them is the short way around
        private static Vector4 Near(Vector4 turn, Vector4 other) => Vector4.Dot(turn, other) < 0f ? -turn : turn;

        // Catmull-Rom for keys that are not evenly spaced in time. A step of 0 means there is no key on that side.
        private static Vector4 Hermite(Vector4 previous, Vector4 a, Vector4 b, Vector4 next, float before, float step, float after, float t)
        {
            if (step <= 0f) return b;

            Vector4 slope = (b - a) / step;
            Vector4 outOfA = before > 0f ? ((a - previous) / before * step + slope * before) / (before + step) : slope;
            Vector4 intoB = after > 0f ? ((next - b) / after * step + slope * after) / (after + step) : slope;
            if (before <= 0f && after > 0f) outOfA = slope * 1.5f - intoB * 0.5f;
            if (after <= 0f && before > 0f) intoB = slope * 1.5f - outOfA * 0.5f;

            float t2 = t * t, t3 = t2 * t;
            return a * (2f * t3 - 3f * t2 + 1f) + outOfA * (step * (t3 - 2f * t2 + t)) + b * (3f * t2 - 2f * t3) + intoB * (step * (t3 - t2));
        }

        private const float Ramp = 0.15f;

        /// <summary>Speeds up at the start and slows down at the end, with an even speed in between. Takes and gives 0 to 1.</summary>
        public static float Ease(float amount)
        {
            const float speed = 1f / (1f - Ramp);
            amount = Mathf.Clamp01(amount);
            if (amount < Ramp) return speed * amount * amount / (2f * Ramp);
            if (amount > 1f - Ramp) return 1f - speed * (1f - amount) * (1f - amount) / (2f * Ramp);
            return speed * (amount - Ramp / 2f);
        }

        /// <summary>Gives longer parts of the path more time, so the camera keeps about the same speed. The total time stays.</summary>
        public static void EvenOut(List<Key> keys)
        {
            const int samples = 24;
            if (keys.Count < 3) return;

            float total = Length(keys, false, 0f);
            float[] parts = new float[keys.Count - 1];

            // The shape of the curve depends on the times, so straight distances come first and the curve is measured after that
            for (int round = 0; round < 3; round++)
            {
                int steps = round == 0 ? 1 : samples;
                float distance = 0f;
                for (int i = 0; i < parts.Length; i++)
                {
                    parts[i] = 0f;
                    Vector3 last = keys[i].position;
                    for (int s = 1; s <= steps; s++)
                    {
                        Vector3 point = s == steps ? keys[i + 1].position : Evaluate(keys, Mathf.Lerp(keys[i].time, keys[i + 1].time, s / (float)steps), false, 0f).position;
                        parts[i] += Vector3.Distance(last, point);
                        last = point;
                    }
                    // Points in the same spot only turn the camera, and still need some time for it
                    parts[i] = Mathf.Max(parts[i], 0.05f);
                    distance += parts[i];
                }

                float time = keys[0].time;
                for (int i = 0; i < parts.Length; i++)
                {
                    time += parts[i] / distance * total;
                    Key key = keys[i + 1];
                    key.time = time;
                    keys[i + 1] = key;
                }
            }
        }

        public static void SetLength(List<Key> keys, float seconds)
        {
            float length = Length(keys, false, 0f);
            if (length <= 0f) return;

            float start = keys[0].time;
            for (int i = 1; i < keys.Count; i++)
            {
                Key key = keys[i];
                key.time = start + (key.time - start) / length * seconds;
                keys[i] = key;
            }
        }
    }
}
