/*
 * ii's Stupid Menu  Modules/Classes/Comfort/ComfortMotion.cs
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

using iiMenu.Core;
using UnityEngine;

namespace iiMenu.Modules.Classes.Comfort
{
    /// <summary>How the game moves you right now. What you do with your own head and feet is left out, because that never makes anyone sick.</summary>
    public static class ComfortMotion
    {
        private const float TopSpeed = 45f, TopTurn = 720f, Settle = 0.08f;

        /// <summary>Meters per second at normal size.</summary>
        public static float Speed { get; private set; }
        public static float Falling { get; private set; }
        /// <summary>Degrees per second.</summary>
        public static float Turning { get; private set; }

        private static Matrix4x4 lastRoom;
        private static Quaternion lastTurn;
        private static float lastStep, lastAngle;
        private static int lastFrame = -1;

        public static void Sample()
        {
            if (lastFrame == Time.frameCount) return;
            bool follows = lastFrame == Time.frameCount - 1;
            lastFrame = Time.frameCount;

            Transform head = References.MainCamera != null ? References.MainCamera.transform : null, room = head != null ? head.parent : null;
            float delta = Time.unscaledDeltaTime;
            if (room == null || References.Player == null || delta <= 0f || delta > 0.25f || !follows)
            {
                Speed = Falling = Turning = lastStep = lastAngle = 0f;
                lastFrame = room == null || References.Player == null ? -1 : lastFrame;
                if (room != null) (lastRoom, lastTurn) = (room.localToWorldMatrix, room.rotation);
                return;
            }

            Vector3 step = (room.TransformPoint(head.localPosition) - lastRoom.MultiplyPoint3x4(head.localPosition)) / (delta * Mathf.Max(References.Player.scale, 0.01f));
            float angle = Quaternion.Angle(room.rotation, lastTurn) / delta;
            (lastRoom, lastTurn) = (room.localToWorldMatrix, room.rotation);

            float blend = 1f - Mathf.Exp(-delta / Settle);
            if (Lasts(step.magnitude, ref lastStep, TopSpeed))
            {
                Speed = Mathf.Lerp(Speed, Mathf.Min(step.magnitude, TopSpeed), blend);
                Falling = Mathf.Lerp(Falling, Mathf.Clamp(-step.y, 0f, TopSpeed), blend);
            }
            if (Lasts(angle, ref lastAngle, TopTurn))
                Turning = Mathf.Lerp(Turning, Mathf.Min(angle, TopTurn), blend);
        }

        // One big step is a teleport or a snap turn, only real movement lasts longer than a frame
        private static bool Lasts(float now, ref float last, float top)
        {
            float before = last;
            last = now;
            return now <= top || now <= before * 2f;
        }
    }
}
