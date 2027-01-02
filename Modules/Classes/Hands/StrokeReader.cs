/*
 * ii's Stupid Menu  Modules/Classes/Hands/StrokeReader.cs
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

namespace iiMenu.Modules.Classes.Hands
{
    public enum HandShape { None, Circle, Zigzag, Spiral, Check }
    public enum HandSign { None, ThumbsUp, ThumbsDown, PointUp }

    /// <summary>Tells which shape a flat line is and which sign a hand makes. Anything it is not sure about is None.</summary>
    public static class StrokeReader
    {
        private const int Points = 64;
        public const int Fewest = 8;
        /// <summary>In meters for a player of normal size.</summary>
        public const float Smallest = 0.12f;

        private static readonly Vector2[] line = new Vector2[Points], smooth = new Vector2[Points];
        private static readonly List<int> corners = new List<int>();

        public static HandShape Read(List<Vector2> stroke)
        {
            if (stroke.Count < Fewest || !Resample(stroke, out float length))
                return HandShape.None;

            Vector2 low = line[0], high = line[0], middle = Vector2.zero;
            foreach (Vector2 point in line)
            {
                low = Vector2.Min(low, point);
                high = Vector2.Max(high, point);
                middle += point / Points;
            }
            float size = (high - low).magnitude;
            if (size < Smallest || length > size * 9f)
                return HandShape.None;

            Turns(out float turned, out float wobble);
            float around = Mathf.Abs(turned) / (2f * Mathf.PI);
            bool steady = wobble < Mathf.Abs(turned) * 1.3f;

            if (steady && around > 1.5f)
                return Winds(turned) ? HandShape.Spiral : HandShape.None;
            if (steady && around > 0.72f && around < 1.4f && Round(middle, size) && Sharpest() < 62f)
                return HandShape.Circle;
            return Angles(size);
        }

        private static bool Resample(List<Vector2> stroke, out float length)
        {
            length = 0f;
            for (int i = 1; i < stroke.Count; i++)
                length += (stroke[i] - stroke[i - 1]).magnitude;
            if (!(length > Smallest) || float.IsInfinity(length))
                return false;

            float step = length / (Points - 1), walked = 0f;
            int next = 1;
            line[0] = stroke[0];
            for (int i = 1; i < stroke.Count && next < Points; i++)
            {
                float part = (stroke[i] - stroke[i - 1]).magnitude;
                while (next < Points && walked + part >= step * next - 0.00001f && part > 0f)
                {
                    line[next] = Vector2.Lerp(stroke[i - 1], stroke[i], (step * next - walked) / part);
                    next++;
                }
                walked += part;
            }
            while (next < Points)
                line[next++] = stroke[stroke.Count - 1];

            for (int i = 0; i < Points; i++)
            {
                int reach = Mathf.Min(2, Mathf.Min(i, Points - 1 - i));
                Vector2 sum = Vector2.zero;
                for (int j = -reach; j <= reach; j++)
                    sum += line[i + j];
                smooth[i] = sum / (reach * 2 + 1);
            }
            return true;
        }

        /// <param name="turned">All turning added up, left is positive.</param>
        /// <param name="wobble">The same without caring for the side, so it is larger when the line goes back and forth.</param>
        private static void Turns(out float turned, out float wobble)
        {
            const int span = 3;
            turned = wobble = 0f;
            for (int i = span; i < Points - span; i += span)
            {
                float angle = Vector2.SignedAngle(smooth[i] - smooth[i - span], smooth[i + span] - smooth[i]) * Mathf.Deg2Rad;
                turned += angle;
                wobble += Mathf.Abs(angle);
            }
        }

        private static float Bend(int at, int span)
        {
            span = Mathf.Min(span, Mathf.Min(at, Points - 1 - at));
            return span == 0 ? 0f : Vector2.SignedAngle(smooth[at] - smooth[at - span], smooth[at + span] - smooth[at]);
        }

        private static float Sharpest()
        {
            float most = 0f;
            for (int i = 6; i < Points - 6; i++)
                most = Mathf.Max(most, Mathf.Abs(Bend(i, 4)));
            return most;
        }

        private static bool Round(Vector2 middle, float size)
        {
            if ((line[0] - line[Points - 1]).magnitude > size * 0.35f)
                return false;
            float mean = 0f, least = float.MaxValue, most = 0f, off = 0f;
            foreach (Vector2 point in line)
            {
                float radius = (point - middle).magnitude;
                mean += radius / Points;
                least = Mathf.Min(least, radius);
                most = Mathf.Max(most, radius);
            }
            foreach (Vector2 point in line)
                off += Mathf.Abs((point - middle).magnitude - mean) / Points;
            return least > most * 0.45f && off < mean * 0.17f;
        }

        // From the inside out or the other way around, the first and the last full turn have to be different in size and share a middle
        private static bool Winds(float turned)
        {
            int first = FullTurn(1, turned), last = FullTurn(-1, turned);
            Vector2 start = Middle(0, first), end = Middle(Points - last, last);
            float startAway = Away(0, first, start), endAway = Away(Points - last, last, end);
            float inner = Mathf.Min(startAway, endAway), outer = Mathf.Max(startAway, endAway);
            if (outer < inner * 1.3f || (start - end).magnitude > outer * 0.7f)
                return false;

            Vector2 inside = startAway < endAway ? start : end;
            float before = 0f;
            for (int i = 0; i < 4; i++)
            {
                float away = Away((startAway < endAway ? i : 3 - i) * Points / 4, Points / 4, inside);
                if (away < before * 0.97f)
                    return false;
                before = away;
            }
            return true;
        }

        // How many points the first turn takes, from the start or from the end
        private static int FullTurn(int way, float turned)
        {
            const int span = 2;
            float sum = 0f;
            for (int walked = span; walked < Points - span; walked++)
            {
                sum += Bend(way > 0 ? walked : Points - 1 - walked, span) * Mathf.Sign(turned) / span;
                if (sum >= 330f)
                    return Mathf.Max(walked, 6);
            }
            return Points;
        }

        private static Vector2 Middle(int from, int count)
        {
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < count; i++)
                sum += line[from + i];
            return sum / count;
        }

        private static float Away(int from, int count, Vector2 middle)
        {
            float sum = 0f;
            for (int i = 0; i < count; i++)
                sum += (line[from + i] - middle).magnitude;
            return sum / count;
        }

        // Straight legs with sharp corners between them: one corner is a check mark, more that go left and right are a zigzag
        private static HandShape Angles(float size)
        {
            corners.Clear();
            corners.Add(0);
            Split(0, Points - 1, size * 0.1f);
            corners.Add(Points - 1);
            corners.Sort();
            for (int i = corners.Count - 2; i > 0; i--)
                if (Turn(i) < 35f || (line[corners[i]] - line[corners[i + 1]]).magnitude < size * 0.14f && i < corners.Count - 2)
                    corners.RemoveAt(i);

            int count = corners.Count - 2;
            if (count < 1 || count > 7)
                return HandShape.None;

            float shortest = float.MaxValue, longest = 0f;
            for (int i = 1; i < corners.Count; i++)
            {
                float straight = (line[corners[i]] - line[corners[i - 1]]).magnitude, walked = 0f;
                for (int j = corners[i - 1] + 1; j <= corners[i]; j++)
                    walked += (smooth[j] - smooth[j - 1]).magnitude;
                if (walked > straight * 1.12f + size * 0.03f)
                    return HandShape.None;
                shortest = Mathf.Min(shortest, straight);
                longest = Mathf.Max(longest, straight);
            }
            if (shortest < longest * (count == 1 ? 0.28f : 0.33f))
                return HandShape.None;

            float side = 0f;
            for (int i = 1; i <= count; i++)
            {
                float turn = Turn(i, true);
                if (Mathf.Abs(turn) < (count == 1 ? 98f : 65f) || Mathf.Abs(turn) > 168f || turn * side > 0f || Corner(i) < Mathf.Abs(turn) * 0.6f)
                    return HandShape.None;
                side = turn;
            }
            return count == 1 ? HandShape.Check : HandShape.Zigzag;
        }

        // A corner turns at once. A wave takes half of each leg for it.
        private static float Corner(int corner)
        {
            int at = corners[corner], span = Mathf.Max(2, Mathf.RoundToInt(Mathf.Min(at - corners[corner - 1], corners[corner + 1] - at) * 0.25f));
            float most = 0f;
            for (int i = -2; i <= 2; i++)
                most = Mathf.Max(most, Mathf.Abs(Bend(at + i, span)));
            return most;
        }

        private static float Turn(int corner, bool signed = false)
        {
            float turn = Vector2.SignedAngle(line[corners[corner]] - line[corners[corner - 1]], line[corners[corner + 1]] - line[corners[corner]]);
            return signed ? turn : Mathf.Abs(turn);
        }

        private static void Split(int from, int to, float apart)
        {
            Vector2 way = (smooth[to] - smooth[from]).normalized;
            float most = apart;
            int at = -1;
            for (int i = from + 1; i < to; i++)
            {
                Vector2 off = smooth[i] - smooth[from];
                float away = way == Vector2.zero ? off.magnitude : (off - way * Mathf.Clamp(Vector2.Dot(off, way), 0f, (smooth[to] - smooth[from]).magnitude)).magnitude;
                if (away <= most)
                    continue;
                most = away;
                at = i;
            }
            if (at < 0)
                return;
            Split(from, at, apart);
            corners.Add(at);
            Split(at, to, apart);
        }

        /// <param name="thumb">0 for a raised thumb and 1 for one on the controller, the same for the other fingers.</param>
        /// <param name="thumbUp">How far up the thumb points, from -1 to 1.</param>
        /// <param name="fingerUp">How far up a straight index finger points, from -1 to 1.</param>
        /// <param name="speed">Of the hand next to the body, for a player of normal size.</param>
        public static HandSign Sign(float thumb, float index, float grip, float thumbUp, float fingerUp, float speed)
        {
            if (grip < 0.7f || speed > 0.35f)
                return HandSign.None;
            if (index > 0.7f)
                return thumb > 0.3f ? HandSign.None : thumbUp > 0.8f ? HandSign.ThumbsUp : thumbUp < -0.8f ? HandSign.ThumbsDown : HandSign.None;
            return index < 0.15f && fingerUp > 0.85f ? HandSign.PointUp : HandSign.None;
        }
    }
}
