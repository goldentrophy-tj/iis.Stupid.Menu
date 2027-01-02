/*
 * ii's Stupid Menu  Modules/Classes/Training/TagClip.cs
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

using iiMenu.Modules.Classes.Body;
using System;
using UnityEngine;

namespace iiMenu.Modules.Classes.Training
{
    /// <summary>The last seconds of everyone in the room. It has one fixed size and never asks for memory while it records.</summary>
    public sealed class TagClip
    {
        public const int Rate = 20, Frames = 96, Most = 20;
        private const float LongestGap = 0.5f;

        public struct Pose
        {
            public int actor;
            public byte material;
            public float scale;
            public HumanBody.Rig rig;
        }

        private readonly Pose[] poses = new Pose[Frames * Most];
        private readonly float[] times = new float[Frames];
        private readonly byte[] counts = new byte[Frames];
        private int next, filled;

        public float End => filled == 0 ? 0f : times[(next + Frames - 1) % Frames];
        public float Start => filled == 0 ? 0f : times[At(0)];

        private int At(int index) => (next - filled + index + Frames) % Frames;

        public void Clear() => next = filled = 0;

        public void Begin(float time)
        {
            times[next] = time;
            counts[next] = 0;
            next = (next + 1) % Frames;
            filled = Mathf.Min(filled + 1, Frames);
        }

        public void Add(in Pose pose)
        {
            int frame = (next + Frames - 1) % Frames;
            if (counts[frame] < Most)
                poses[frame * Most + counts[frame]++] = pose;
        }

        public void CopyFrom(TagClip other)
        {
            Array.Copy(other.poses, poses, poses.Length);
            Array.Copy(other.times, times, Frames);
            Array.Copy(other.counts, counts, Frames);
            next = other.next;
            filled = other.filled;
        }

        private bool Find(int frame, int actor, out Pose pose)
        {
            for (int i = 0; i < counts[frame]; i++)
                if (poses[frame * Most + i].actor == actor)
                {
                    pose = poses[frame * Most + i];
                    return true;
                }
            pose = default;
            return false;
        }

        /// <summary>Where someone was at a time, or false when they weren't there.</summary>
        public bool Sample(float time, int actor, out Pose pose)
        {
            pose = default;
            if (filled == 0)
                return false;
            int after = 0;
            while (after < filled && times[At(after)] <= time)
                after++;
            int b = At(Mathf.Min(after, filled - 1)), a = At(Mathf.Max(after - 1, 0));
            bool hasA = Find(a, actor, out Pose first), hasB = Find(b, actor, out Pose second);
            if (!hasA || !hasB)
            {
                pose = hasA ? first : second;
                return hasA || hasB;
            }
            pose = first;
            float gap = times[b] - times[a];
            // A teleport doesn't fly through the map
            if (gap <= 0f || gap > LongestGap || (second.rig.position - first.rig.position).sqrMagnitude > 9f)
                return true;
            float t = Mathf.Clamp01((time - times[a]) / gap);
            pose.scale = Mathf.Lerp(first.scale, second.scale, t);
            pose.rig.position = Vector3.Lerp(first.rig.position, second.rig.position, t);
            pose.rig.rotation = Turn(first.rig.rotation, second.rig.rotation, t);
            pose.rig.head = Turn(first.rig.head, second.rig.head, t);
            pose.rig.left = Blend(first.rig.left, second.rig.left, t);
            pose.rig.right = Blend(first.rig.right, second.rig.right, t);
            return true;
        }

        private static HumanBody.Arm Blend(HumanBody.Arm a, HumanBody.Arm b, float t) =>
            new HumanBody.Arm { position = Vector3.Lerp(a.position, b.position, t), rotation = Turn(a.rotation, b.rotation, t) };

        private static Quaternion Turn(Quaternion a, Quaternion b, float t)
        {
            float side = Quaternion.Dot(a, b) < 0f ? -1f : 1f;
            return new Quaternion(Mathf.Lerp(a.x, b.x * side, t), Mathf.Lerp(a.y, b.y * side, t), Mathf.Lerp(a.z, b.z * side, t), Mathf.Lerp(a.w, b.w * side, t)).normalized;
        }

        /// <summary>How fast someone moved on average over the last seconds before a time.</summary>
        public float Speed(int actor, float until, float seconds)
        {
            float length = 0f, first = -1f, last = -1f;
            Vector3 before = default;
            for (int i = 0; i < filled; i++)
            {
                int frame = At(i);
                if (times[frame] < until - seconds || times[frame] > until || !Find(frame, actor, out Pose pose))
                    continue;
                if (first < 0f)
                    first = times[frame];
                else if ((pose.rig.position - before).sqrMagnitude < 9f)
                    length += (pose.rig.position - before).magnitude;
                before = pose.rig.position;
                last = times[frame];
            }
            return last - first > seconds * 0.5f ? length / (last - first) : 0f;
        }

        /// <summary>Everyone in the clip at a time, nearest to one of them first. Returns how many.</summary>
        public int Nearest(float time, int actor, int[] found)
        {
            if (filled == 0 || !Sample(time, actor, out Pose middle))
                return 0;
            int frame = At(0), count = 0;
            for (int i = 0; i < filled && times[At(i)] <= time; i++)
                frame = At(i);
            Span<float> away = stackalloc float[found.Length];
            for (int i = 0; i < counts[frame]; i++)
            {
                Pose pose = poses[frame * Most + i];
                float far = (pose.rig.position - middle.rig.position).sqrMagnitude;
                int place = count;
                while (place > 0 && away[place - 1] > far)
                    place--;
                if (place >= found.Length)
                    continue;
                count = Mathf.Min(count + 1, found.Length);
                for (int j = count - 1; j > place; j--)
                    (found[j], away[j]) = (found[j - 1], away[j - 1]);
                (found[place], away[place]) = (pose.actor, far);
            }
            return count;
        }
    }
}
