/*
 * ii's Stupid Menu  Modules/Classes/Hands/SteadyHands.cs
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

using iiMenu.Modules.Classes.Toys;
using UnityEngine;

namespace iiMenu.Modules.Classes.Hands
{
    /// <summary>A low pass that lets go the faster the hand moves, so shaking is gone and a swing is not late.</summary>
    public struct SteadyFilter
    {
        private Vector3 position, lastPosition, speed, spin;
        private Quaternion rotation, lastRotation;
        private float fastest;
        private bool started;

        /// <param name="calm">In Hz, everything faster than this is smoothed while the hand is still.</param>
        /// <param name="follow">How many Hz are added for each m/s, or for each two rad/s of turning.</param>
        public void Step(ref Vector3 at, ref Quaternion turn, float calm, float follow, float delta)
        {
            if (!started || delta > 0.25f || (at - lastPosition).sqrMagnitude > 0.25f)
            {
                (position, lastPosition, rotation, lastRotation) = (at, at, turn, turn);
                speed = spin = Vector3.zero;
                fastest = 0f;
                started = true;
                return;
            }
            if (delta <= 0f)
            {
                (at, turn) = (position, rotation);
                return;
            }

            // Shaking goes back and forth, so it mostly cancels out in an average with a direction
            Quaternion change = turn * Conjugate(lastRotation);
            float side = change.w < 0f ? -2f : 2f, blend = Blend(1.5f, delta);
            spin += (new Vector3(change.x, change.y, change.z) * (side / delta) - spin) * blend;
            speed += ((at - lastPosition) / delta - speed) * blend;
            // Catching up must never be a harder push than the real one was
            fastest = Mathf.Max((at - lastPosition).magnitude / delta, fastest * Mathf.Exp(-6f * delta));
            (lastPosition, lastRotation) = (at, turn);

            position = Vector3.MoveTowards(position, position + (at - position) * Blend(calm + follow * speed.magnitude, delta), fastest * delta);
            rotation = Mix(rotation, turn, Blend(calm + follow * 0.5f * spin.magnitude, delta));
            (at, turn) = (position, rotation);
        }

        private static float Blend(float hertz, float delta) => 1f - Mathf.Exp(-2f * Mathf.PI * hertz * delta);

        public static Quaternion Conjugate(Quaternion of) => new Quaternion(-of.x, -of.y, -of.z, of.w);

        private static Quaternion Mix(Quaternion a, Quaternion b, float t)
        {
            float other = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w < 0f ? -t : t, own = 1f - t;
            return new Quaternion(a.x * own + b.x * other, a.y * own + b.y * other, a.z * own + b.z * other, a.w * own + b.w * other).normalized;
        }
    }

    /// <summary>Takes the shaking out of your hands for everything but walking, and a little for walking too if you want.</summary>
    public static class SteadyHands
    {
        private struct Hand
        {
            public SteadyFilter aim, walk;
            public Vector3 rawAt, aimAt, walkAt;
            public Quaternion rawTurn, aimTurn, walkTurn;
            public bool tracked, walking;
        }

        private static readonly Hand[] hands = new Hand[2];
        private static bool on;
        public static bool Walking;
        public static int Strength = 5;

        public static bool On
        {
            get => on;
            set
            {
                on = value;
                hands[0] = hands[1] = default;
            }
        }

        public const float Follow = 10f;
        public static float Calm(int strength) => Mathf.Lerp(2.3f, 0.25f, (strength - 1) / 9f);

        public static void Track(bool left, Transform transform, bool fresh)
        {
            ref Hand hand = ref hands[left ? 0 : 1];
            transform.GetLocalPositionAndRotation(out Vector3 at, out Quaternion turn);
            if (!fresh)
            {
                // What the filter took off this frame is taken off the newer pose too
                if (hand.tracked)
                    transform.SetLocalPositionAndRotation(at + hand.aimAt - hand.rawAt, turn * (Quaternion.Inverse(hand.rawTurn) * hand.aimTurn));
                return;
            }

            (hand.rawAt, hand.rawTurn) = (at, turn);
            (hand.aimAt, hand.aimTurn) = (at, turn);
            hand.aim.Step(ref hand.aimAt, ref hand.aimTurn, Calm(Strength), Follow, Time.unscaledDeltaTime);
            (hand.walkAt, hand.walkTurn) = (at, turn);
            if (Walking)
                hand.walk.Step(ref hand.walkAt, ref hand.walkTurn, 5f, 25f, Time.unscaledDeltaTime);
            hand.tracked = true;
            transform.SetLocalPositionAndRotation(hand.aimAt, hand.aimTurn);
        }

        public static void BeginWalking()
        {
            for (int i = 0; i < 2; i++)
            {
                Transform transform = ToyPlayer.HandTransform(i == 0);
                // A mod that moved the hand on purpose wins
                hands[i].walking = hands[i].tracked && transform.localPosition == hands[i].aimAt;
                if (hands[i].walking)
                    transform.SetLocalPositionAndRotation(hands[i].walkAt, hands[i].walkTurn);
            }
        }

        public static void EndWalking()
        {
            for (int i = 0; i < 2; i++)
                if (hands[i].walking)
                    ToyPlayer.HandTransform(i == 0).SetLocalPositionAndRotation(hands[i].aimAt, hands[i].aimTurn);
        }
    }
}
