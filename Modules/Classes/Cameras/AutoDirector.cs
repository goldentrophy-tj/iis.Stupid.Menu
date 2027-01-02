/*
 * ii's Stupid Menu  Modules/Classes/Camera/AutoDirector.cs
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
using iiMenu.Libraries.Core;
using UnityEngine;

namespace iiMenu.Modules.Classes.Cameras
{
    /// <summary>Picks who the casting camera watches.</summary>
    public static class AutoDirector
    {
        public static bool enabled;
        public static int shortestShot = 4;

        public struct Candidate
        {
            public bool tagged;
            public float distance; // to the closest tagged player, infinity without one
            public float closing;
            public float speed;
            public float unseen;
        }

        private const float LongestQuietShot = 12f;
        private const float Busy = 0.3f;
        private const float LeadTime = 0.5f;

        public static float Score(Candidate player)
        {
            float moving = Mathf.Clamp01(player.speed / 8f);
            if (player.tagged)
                return 0.05f + moving * 0.1f;

            float danger = Mathf.Clamp01(1f - player.distance / 18f);
            float chase = Mathf.Clamp01(player.closing / 6f) * danger;
            return 0.08f + moving * 0.12f + danger * danger * (0.8f + moving * 0.5f) + chase * 0.3f;
        }

        /// <summary>Who to watch now. Challenger and its time carry over between calls, so a short spike does not cut the camera.</summary>
        public static int Choose(List<Candidate> players, int current, float shot, float now, ref int challenger, ref float challengedAt)
        {
            if (players.Count == 0) return -1;

            int best = -1;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < players.Count; i++)
            {
                float score = Score(players[i]);
                if (i == current || score <= bestScore) continue;
                best = i;
                bestScore = score;
            }

            if (current < 0 || current >= players.Count) return best;
            if (best < 0) return current;

            float held = Score(players[current]);
            // The tag itself is worth a moment, but there is no point in waiting out the full shot after it
            float least = players[current].tagged ? Mathf.Min(2f, shortestShot) : shortestShot;
            if (shot < least)
            {
                challenger = -1;
                return current;
            }

            if (bestScore > held * 1.35f + 0.05f && bestScore > Busy)
            {
                if (challenger != best)
                {
                    challenger = best;
                    challengedAt = now;
                }
                return now - challengedAt >= LeadTime ? best : current;
            }
            challenger = -1;

            if (Mathf.Max(held, bestScore) > Busy || shot < Mathf.Max(LongestQuietShot, shortestShot)) return current;

            // Nothing is going on, so everyone gets a turn, active players first
            int next = current;
            float nextScore = float.NegativeInfinity;
            for (int i = 0; i < players.Count; i++)
            {
                if (i == current) continue;
                float score = Score(players[i]) + Mathf.Min(players[i].unseen, 90f) / 90f;
                if (score <= nextScore) continue;
                next = i;
                nextScore = score;
            }
            return next;
        }

        private static readonly List<Candidate> candidates = new List<Candidate>();
        private static readonly Dictionary<VRRig, float> distances = new Dictionary<VRRig, float>();
        private static readonly Dictionary<VRRig, float> watchedAt = new Dictionary<VRRig, float>();
        private static VRRig watched, rival;
        private static float shotStart, rivalSince, nextLook, lastLook;

        public static void Tick()
        {
            if (!enabled || Time.unscaledTime < nextLook) return;
            float now = Time.unscaledTime;
            nextLook = now + 0.2f;

            VRRig target = Casting.Target;
            if (target != watched)
            {
                watched = target;
                shotStart = now;
                rival = null;
            }
            watchedAt[target] = now;

            List<VRRig> roster = Casting.Roster;
            List<VRRig> tagged = Casting.TaggedRigs();
            float passed = Mathf.Max(0.05f, now - lastLook);
            lastLook = now;

            candidates.Clear();
            foreach (VRRig rig in roster)
            {
                float distance = tagged.Count == 0 ? float.PositiveInfinity : Casting.TaggedDistance(rig, tagged);
                bool known = distances.TryGetValue(rig, out float before) && !float.IsInfinity(before) && !float.IsInfinity(distance) && passed < 1f;
                candidates.Add(new Candidate
                {
                    tagged = tagged.Contains(rig),
                    distance = distance,
                    closing = known ? (before - distance) / passed : 0f,
                    speed = rig.LatestVelocity().magnitude,
                    unseen = watchedAt.TryGetValue(rig, out float seen) ? now - seen : 90f
                });
                distances[rig] = distance;
            }

            int challenger = rival == null ? -1 : roster.IndexOf(rival);
            int pick = Choose(candidates, roster.IndexOf(target), now - shotStart, now, ref challenger, ref rivalSince);
            rival = challenger < 0 ? null : roster[challenger];

            if (pick < 0 || roster[pick] == target) return;
            Casting.CutTo(roster[pick]);
            watched = roster[pick];
            shotStart = now;
            rival = null;
        }

        public static void Forget()
        {
            distances.Clear();
            watchedAt.Clear();
            watched = rival = null;
            nextLook = 0f;
        }
    }
}
