/*
 * ii's Stupid Menu  Modules/Classes/Flags/FlagMotion.cs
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

namespace iiMenu.Modules.Classes.Flags
{
    public enum FlagState : byte { Held, Worn, Flying, Planted, Lying }

    /// <summary>Where a pole ends up when it is planted, thrown or dropped. A pole starts at its foot and goes along up.</summary>
    public static class FlagMotion
    {
        public enum Landing { None, Stuck, Down }

        private const float MostLean = 65f, Middle = 0.45f, Step = 1f / 60f;

        public static bool Plant(Vector3 foot, Quaternion turn, float length, float reach, int mask, out Vector3 planted, out Quaternion rotation, out Vector3 normal)
        {
            Vector3 up = turn * Vector3.up;
            planted = foot;
            rotation = turn;
            normal = Vector3.up;
            if (!Physics.Raycast(foot + up * (length * 0.6f), -up, out RaycastHit hit, length * 0.6f + reach, mask, QueryTriggerInteraction.Ignore))
                return false;
            normal = hit.normal;
            Vector3 straight = Vector3.RotateTowards(normal, up, MostLean * Mathf.Deg2Rad, 0f).normalized;
            rotation = Quaternion.FromToRotation(up, straight) * turn;
            planted = hit.point - straight * (length * 0.04f);
            return true;
        }

        /// <summary>Moves a pole through the air. The cloth drags behind, so it turns foot first after a while.</summary>
        public static Landing Fly(ref Vector3 foot, ref Quaternion turn, ref Vector3 velocity, ref Vector3 spin, ref int bounces, float delta, float length, int mask, out Vector3 normal)
        {
            normal = Vector3.up;
            for (float left = Mathf.Min(delta, 0.1f); left > 0f; left -= Step)
            {
                float time = Mathf.Min(left, Step);
                Vector3 up = turn * Vector3.up, center = foot + up * (length * Middle);
                velocity += Physics.gravity * time;
                velocity *= 1f - 0.12f * time;
                if (velocity.sqrMagnitude > 1f)
                {
                    Vector3 straighten = Vector3.Cross(up, -velocity.normalized) * (velocity.magnitude * 4f * time);
                    spin = (spin + straighten) * (1f - 1.6f * time);
                }
                spin = Vector3.ClampMagnitude(spin, 25f);

                Quaternion next = Quaternion.AngleAxis(spin.magnitude * time * Mathf.Rad2Deg, spin) * turn;
                Vector3 nextCenter = center + velocity * time, nextUp = next * Vector3.up, nextFoot = nextCenter - nextUp * (length * Middle);
                Vector3 top = foot + up * length, nextTop = nextFoot + nextUp * length;

                if (Hit(foot, nextFoot, mask, out RaycastHit hit) || Physics.Linecast(nextCenter, nextFoot, out hit, mask, QueryTriggerInteraction.Ignore))
                {
                    if (Vector3.Angle(-nextUp, velocity) < 50f && Vector3.Dot(velocity, -hit.normal) > 1.8f && Vector3.Dot(nextUp, hit.normal) > 0.35f)
                    {
                        foot = hit.point - nextUp * (length * 0.04f);
                        turn = next;
                        normal = hit.normal;
                        return Landing.Stuck;
                    }
                }
                else if (!Hit(top, nextTop, mask, out hit) && !Hit(center, nextCenter, mask, out hit))
                {
                    foot = nextFoot;
                    turn = next;
                    continue;
                }

                Vector3 arm = hit.point - center;
                float into = Vector3.Dot(velocity, hit.normal);
                if (into < 0f)
                {
                    velocity = (velocity - hit.normal * (1.35f * into)) * 0.55f;
                    spin = spin * 0.4f + Vector3.Cross(arm, hit.normal) * (-into * 2f);
                }
                else
                    velocity += hit.normal * 0.2f;
                foot += hit.normal * 0.01f;
                normal = hit.normal;
                if (++bounces > 40 || hit.normal.y > 0.3f && (bounces > 5 || bounces > 1 && velocity.sqrMagnitude < 1f))
                    return Landing.Down;
            }
            return Landing.None;
        }

        private static bool Hit(Vector3 from, Vector3 to, int mask, out RaycastHit hit) =>
            Physics.Linecast(from, to, out hit, mask, QueryTriggerInteraction.Ignore);

        /// <summary>Lays a pole flat on whatever is under it. False when there is nothing.</summary>
        public static bool Lie(Vector3 foot, Quaternion turn, float length, float thick, int mask, out Vector3 flat, out Quaternion rotation, out Vector3 normal)
        {
            Vector3 up = turn * Vector3.up, center = foot + up * (length * Middle);
            flat = foot;
            rotation = turn;
            normal = Vector3.up;
            if (!Physics.Raycast(center + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 4f, mask, QueryTriggerInteraction.Ignore))
                return false;

            normal = hit.normal;
            Vector3 way = Vector3.ProjectOnPlane(up, normal);
            if (way.sqrMagnitude < 0.0001f)
                way = Vector3.ProjectOnPlane(turn * Vector3.forward, normal);
            way.Normalize();
            Vector3 low = hit.point - way * (length * Middle), high = low + way * length, lift = normal * (length * 0.5f);
            if (Physics.Raycast(low + lift, -normal, out RaycastHit lowHit, length * 0.75f, mask, QueryTriggerInteraction.Ignore) &&
                Physics.Raycast(high + lift, -normal, out RaycastHit highHit, length * 0.75f, mask, QueryTriggerInteraction.Ignore))
            {
                // Rests on a bump in the middle when that is higher than both ends
                Vector3 line = Vector3.Lerp(lowHit.point, highHit.point, Middle);
                float bump = Mathf.Max(0f, Vector3.Dot(hit.point - line, normal));
                low = lowHit.point + normal * bump;
                way = (highHit.point - lowHit.point).normalized;
                normal = Vector3.ProjectOnPlane(normal, way).normalized;
            }
            flat = low + normal * thick;
            rotation = Quaternion.LookRotation(normal, way);
            return true;
        }

        public static float Distance(Vector3 point, Vector3 foot, Vector3 up, float length) =>
            Vector3.Distance(point, foot + up * Mathf.Clamp(Vector3.Dot(point - foot, up), 0f, length));
    }
}
