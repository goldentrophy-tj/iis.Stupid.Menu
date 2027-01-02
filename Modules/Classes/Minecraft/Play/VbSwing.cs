/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Play/VbSwing.cs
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

namespace iiMenu.Modules.Classes.Minecraft.Play
{
    /// <summary>How one hand moves, and what counts as hitting a block with it. Speeds and ways are those of the hand alone, without the body.</summary>
    public sealed class VbSwing
    {
        public delegate VbPlayer.Look Ray(Vector3 from, Vector3 way, float reach);

        /// <summary>Seconds that what was dug stays, and body speed up to which a hand is not walking.</summary>
        public const float Keep = 4f, Still = 0.6f;
        internal const float Fast = 2.1f;
        private const float Window = 0.045f, Back = 0.25f;

        private readonly Vector3[] at = new Vector3[8];
        private readonly float[] when = new float[8];
        private int count;
        private bool spent;
        private float spentAt;
        private Vector3 spentWay;

        public Vector3 Move { get; private set; }
        public Vector3 Velocity { get; private set; }
        public bool Ready => !spent && Velocity.sqrMagnitude > 1f;

        public void Reset()
        {
            count = 0;
            spent = false;
            Move = Velocity = Vector3.zero;
        }

        public void Track(Vector3 tip, float now)
        {
            Move = count > 0 ? tip - at[count - 1 & 7] : Vector3.zero;
            if (Move.sqrMagnitude > 1f)
                Reset();
            at[count & 7] = tip;
            when[count++ & 7] = now;
            // One frame alone is too noisy for a speed
            int old = 1;
            while (old < Mathf.Min(count, 8) - 1 && now - when[count - 1 - old & 7] < Window)
                old++;
            if (count > 1)
                Velocity = (tip - at[count - 1 - old & 7]) / Mathf.Max(now - when[count - 1 - old & 7], 0.001f);
            if (spent && now > spentAt + 0.15f && (Velocity.sqrMagnitude < 1.7f || Vector3.Dot(Velocity, spentWay) < 0f))
                spent = false;
        }

        /// <summary>One swing hits once. The next one starts when the hand slows down or turns around.</summary>
        public void Spend(float now)
        {
            spent = true;
            spentAt = now;
            spentWay = Velocity;
        }

        /// <summary>How much the body was moving lately.</summary>
        public static float Carry(float was, float speed, float step) => Mathf.Max(speed, was * Mathf.Exp(-step / 0.5f));

        /// <summary>A hit pushes the body a bit, but one that goes far along the surface is climbing.</summary>
        public static bool Climbs(Vector3 back, Vector3 normal, float scale) => Vector3.ProjectOnPlane(back, normal).magnitude > 0.25f * scale || back.magnitude > 0.6f * scale;

        /// <summary>Seconds of digging that a hit is worth: the time since the last one, so swinging is as fast as holding the trigger. A first one is worth less, it may be a mistake.</summary>
        public static float Worth(float since) => since > 2f ? 0.15f : Mathf.Min(since, 0.7f);

        /// <summary>A hit this close to the block you work on still means that block.</summary>
        public static bool Stays(Vector3 point, Vector3Int cell)
        {
            Vector3 off = point - VbWorld.Middle(cell);
            return Mathf.Max(Mathf.Abs(off.x), Mathf.Abs(off.y), Mathf.Abs(off.z)) < VbWorld.Cell * 0.5f + 0.18f;
        }

        /// <summary>Near is a hit where the hand itself is at the surface, and touched the seconds since a hand last held on to something.</summary>
        public static bool Counts(bool tool, bool near, bool closed, Vector3 velocity, Vector3 normal, float carried, float touched)
        {
            bool fist = !tool || near;
            float speed = velocity.magnitude;
            if (speed < Fast || carried > Still && (fist || touched < 1.5f))
                return false;
            // An open hand on the ground is a step
            if (fist && normal.y > 0.6f && !closed)
                return false;
            return -Vector3.Dot(velocity, normal) > speed * (fist ? 0.5f : 0.35f);
        }

        /// <summary>The block that the tip ran into, or else the one that the handle is in.</summary>
        public static bool Find(Ray cast, Vector3 tip, Vector3 hand, Vector3 move, Vector3 velocity, float scale, bool tool, bool closed, float carried, float touched, out VbPlayer.Look hit)
        {
            hit = default;
            float length = move.magnitude;
            if (length < 0.0001f || velocity.sqrMagnitude < Fast * Fast)
                return false;
            Vector3 from = tip - move, way = move / length;
            length += Lead(tool) * scale;
            // A swing can start inside the block, so look for its surface from further back
            hit = cast(from - way * (Back * scale), way, Back * scale + length);
            if (hit.normal == Vector3.zero)
                hit = cast(from, way, length);
            if (Good(hit))
                return true;
            if (!tool)
                return false;
            Vector3 handle = tip - hand;
            hit = cast(hand, handle.normalized, handle.magnitude);
            return Good(hit);

            bool Good(VbPlayer.Look look) => look.any && look.normal != Vector3.zero && Counts(tool, Vector3.Dot(hand - look.point, look.normal) < 0.1f * scale, closed, velocity, look.normal, carried, touched);
        }

        /// <summary>The head of a tool and the knuckles are ahead of the point that is followed.</summary>
        public static float Lead(bool tool) => tool ? 0.1f : 0.06f;
    }
}
