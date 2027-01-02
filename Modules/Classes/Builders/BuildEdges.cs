/*
 * ii's Stupid Menu  Modules/Classes/Builders/BuildEdges.cs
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

using UnityEngine;

namespace iiMenu.Modules.Classes.Builders
{
    /// <summary>Finds edges of the map you can grind on, with short rays from above.</summary>
    public static class BuildEdges
    {
        public delegate bool Ray(Vector3 from, Vector3 way, float length, out Vector3 point, out Vector3 normal);

        /// <summary>How far apart the points of a found edge are.</summary>
        public const float Gap = 0.3f;

        private const int Rays = 17;
        private const float Wide = 0.4f, Above = 0.3f, Drop = 0.25f, Flat = 0.55f, Bend = 0.05f, Thin = 0.3f;
        private static readonly float[] heights = new float[Rays];

        private static bool Top(Ray ray, Vector3 from, float scale, out float height)
        {
            bool hit = ray(from + Vector3.up * (Above * scale), Vector3.down, (Above + 0.4f) * scale, out Vector3 point, out Vector3 normal) && normal.y > Flat;
            height = hit ? point.y : float.NegativeInfinity;
            return hit;
        }

        /// <summary>Looks across a line for the closest place where the ground falls away.</summary>
        /// <param name="side">-1 or 1 for a drop on that side only, 2 for a thin top with a drop on both sides, or 0 for any. Gets what it found.</param>
        private static bool Across(Ray ray, Vector3 near, Vector3 way, float scale, ref int side, out Vector3 edge)
        {
            Vector3 right = Vector3.Cross(Vector3.up, way);
            float step = 2f * Wide * scale / (Rays - 1), best = float.MaxValue;
            for (int i = 0; i < Rays; i++)
                Top(ray, near + right * ((i - Rays / 2) * step), scale, out heights[i]);

            edge = default;
            int found = 0;
            for (int i = 0; i < Rays; i++)
            {
                if (float.IsNegativeInfinity(heights[i]))
                    continue;
                bool left = i > 0 && heights[i] - heights[i - 1] > Drop * scale, over = i + 1 < Rays && heights[i] - heights[i + 1] > Drop * scale;
                if (!left && !over)
                    continue;
                float start = left ? Refine(ray, near, right, scale, i, -1, step) : 0f, end = over ? Refine(ray, near, right, scale, i, 1, step) : 0f;
                int kind = left && over ? 2 : left ? -1 : 1;
                if (kind == -1)
                {
                    // The other end of a beam may be a few rays further
                    for (int j = i; j + 1 < Rays && (j - i) * step < Thin * scale && !float.IsNegativeInfinity(heights[j]); j++)
                        if (heights[j] - heights[j + 1] > Drop * scale)
                        {
                            end = Refine(ray, near, right, scale, j, 1, step);
                            kind = 2;
                            break;
                        }
                }
                else if (kind == 1 && best < float.MaxValue && found == 2)
                    continue;
                float at = kind == 2 ? (start + end) * 0.5f : kind == -1 ? start : end;
                if (side != 0 && kind != side || Mathf.Abs(at) >= best || !Top(ray, near + right * (at - (kind == 2 ? 0f : kind * 0.01f * scale)), scale, out float height))
                    continue;
                best = Mathf.Abs(at);
                found = kind;
                edge = near + right * at;
                edge.y = height;
            }
            side = found;
            return found != 0;
        }

        private static float Refine(Ray ray, Vector3 near, Vector3 right, float scale, int index, int way, float step)
        {
            float on = (index - Rays / 2) * step, off = on + way * step;
            for (int i = 0; i < 4; i++)
            {
                float middle = (on + off) * 0.5f;
                if (Top(ray, near + right * middle, scale, out float height) && heights[index] - height < Drop * scale * 0.5f)
                    on = middle;
                else
                    off = middle;
            }
            return on;
        }

        /// <param name="feet">Where your feet are.</param>
        /// <param name="way">Where you are going, level with the ground.</param>
        public static bool Find(Ray ray, Vector3 feet, Vector3 way, float scale, out Vector3 edge, out Vector3 line, out int side)
        {
            line = way;
            side = 0;
            if (!Across(ray, feet, way, scale, ref side, out edge))
                return false;
            Vector3 second = edge + way * (Gap * 0.5f * scale);
            if (!Across(ray, second, way, scale, ref side, out second))
                return false;
            line = (second - edge).normalized;
            if (!Next(ray, second, line, side, scale, out Vector3 third) || !Next(ray, third, (third - edge).normalized, side, scale, out Vector3 fourth))
                return false;
            line = (fourth - edge).normalized;
            // A real edge is straight, the rim of a bump is not
            return Off(second, edge, line) < Bend * scale && Off(third, edge, line) < Bend * scale && Mathf.Abs(line.y) < 0.7f && Vector3.Dot(new Vector3(line.x, 0f, line.z).normalized, way) > 0.76f;
        }

        private static float Off(Vector3 point, Vector3 from, Vector3 line) => Vector3.Cross(point - from, line).magnitude;

        /// <summary>The next point of an edge you are already on.</summary>
        public static bool Next(Ray ray, Vector3 edge, Vector3 line, int side, float scale, out Vector3 next)
        {
            Vector3 flat = new Vector3(line.x, 0f, line.z).normalized, guess = edge + line * (Gap * scale);
            int kind = side;
            return Across(ray, guess, flat, scale, ref kind, out next) && (next - guess).sqrMagnitude < 0.04f * scale * scale;
        }
    }
}
