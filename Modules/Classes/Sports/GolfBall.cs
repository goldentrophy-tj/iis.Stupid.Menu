/*
 * ii's Stupid Menu  Modules/Classes/Sports/GolfBall.cs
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

namespace iiMenu.Modules.Classes.Sports
{
    /// <summary>A ball that rolls over the real ground. It follows a plane through many points around it, so the edges between the triangles of a map do not make it hop.</summary>
    public sealed class GolfBall
    {
        public const float Radius = 0.035f, Cup = 0.085f, Steepest = 0.977f;
        private const float Step = 1f / 120f, Gravity = 9.81f, Rolling = 5f / 7f, Friction = 1.25f, Drag = 0.28f, Leave = 1.1f;

        public Vector3 position, velocity;
        public bool resting = true, grounded = true, holed, lost;
        /// <summary>How hard it hit something since this was last set back.</summary>
        public float knock;
        private readonly float scale;
        private readonly int mask;
        private Vector3 normal = Vector3.up, safe, was;
        private float time, air, slow, sat, age;
        private Vector3? cup;

        public GolfBall(float scale, int mask) => (this.scale, this.mask) = (scale, mask);

        /// <summary>Lays the middle of the ball here, or on the ground right under it.</summary>
        public void Put(Vector3 at, Vector3? cup)
        {
            this.cup = cup;
            position = at;
            if (Ground(position, mask, scale, out Vector3 floor, out Vector3 up))
                (position, normal) = (floor + up * (Radius * scale), up);
            safe = position;
            velocity = Vector3.zero;
            resting = grounded = true;
            holed = lost = false;
        }

        public void Hit(Vector3 speed)
        {
            safe = position;
            velocity = Vector3.ProjectOnPlane(speed, normal).normalized * speed.magnitude;
            resting = holed = lost = false;
            time = air = slow = sat = age = 0f;
            was = position;
        }

        private static readonly Vector2[] around = Ring();
        private static readonly Vector3[] found = new Vector3[13];

        private static Vector2[] Ring()
        {
            Vector2[] ring = new Vector2[13];
            for (int i = 0; i < 12; i++)
            {
                float angle = i * 30f * Mathf.Deg2Rad;
                ring[i + 1] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (i % 2 == 0 ? 1.1f : 2.6f);
            }
            return ring;
        }

        /// <summary>The plane that fits the ground around a point best, and where it is right under it.</summary>
        public static bool Ground(Vector3 at, int mask, float scale, out Vector3 point, out Vector3 normal)
        {
            float radius = Radius * scale, high = radius * 1.6f, reach = radius * 6f;
            point = at;
            normal = Vector3.up;
            if (!Physics.Raycast(at + Vector3.up * high, Vector3.down, out RaycastHit middle, reach, mask, QueryTriggerInteraction.Ignore) || middle.normal.y < 0.35f)
                return false;
            int count = 0;
            found[count++] = Vector3.zero;
            for (int i = 1; i < around.Length; i++)
            {
                Vector3 off = new Vector3(around[i].x, 0f, around[i].y) * radius;
                if (!Physics.Raycast(at + off + Vector3.up * high, Vector3.down, out RaycastHit hit, reach, mask, QueryTriggerInteraction.Ignore))
                    continue;
                // What is far off the ground in the middle is a step or a wall, not the ground
                float rise = hit.point.y - middle.point.y;
                if (hit.normal.y > 0.35f && Mathf.Abs(rise) < radius * (0.5f + 0.9f * around[i].magnitude))
                    found[count++] = new Vector3(off.x, rise, off.z);
            }
            if (count < 4)
            {
                point = middle.point;
                normal = middle.normal;
                return true;
            }
            float xx = 0f, xz = 0f, zz = 0f, xy = 0f, zy = 0f;
            Vector3 mean = Vector3.zero;
            for (int i = 0; i < count; i++)
                mean += found[i] / count;
            for (int i = 0; i < count; i++)
            {
                Vector3 one = found[i] - mean;
                xx += one.x * one.x;
                xz += one.x * one.z;
                zz += one.z * one.z;
                xy += one.x * one.y;
                zy += one.z * one.y;
            }
            float whole = xx * zz - xz * xz;
            if (whole < 1e-12f)
            {
                point = middle.point;
                normal = middle.normal;
                return true;
            }
            float slopeX = (xy * zz - zy * xz) / whole, slopeZ = (zy * xx - xy * xz) / whole;
            normal = new Vector3(-slopeX, 1f, -slopeZ).normalized;
            point = middle.point + Vector3.up * (mean.y - slopeX * mean.x - slopeZ * mean.z);
            return true;
        }

        public void Run(float delta)
        {
            time = Mathf.Min(time + delta, 0.12f);
            while (time >= Step && !resting)
            {
                time -= Step;
                Move();
            }
        }

        private void Move()
        {
            age += Step;
            if (grounded)
                Roll();
            else
                Fly();
            if (cup.HasValue && grounded)
                Sink();
            if (grounded && velocity.sqrMagnitude < 0.0025f * scale)
            {
                slow += Step;
                if (slow > 0.25f)
                    resting = true;
            }
            else
                slow = 0f;
            // Pushed into a corner by a slope it shakes there and never gets slow
            if ((position - was).sqrMagnitude > 0.0016f * scale * scale)
                (was, sat) = (position, 0f);
            else if ((sat += Step) > 1.2f)
                resting = true;
            if (air < 6f && position.y > safe.y - 80f * scale)
                return;
            lost = resting = true;
            position = safe;
        }

        private void Roll()
        {
            float radius = Radius * scale;
            Vector3 down = Vector3.ProjectOnPlane(Vector3.down * Gravity, normal) * Rolling;
            float speed = velocity.magnitude, brake = Friction + Drag * speed + Mathf.Max(0f, age - 12f);
            if (speed < 0.06f && down.magnitude < Friction * 1.25f)
            {
                velocity = Vector3.zero;
                return;
            }
            velocity += down * Step;
            speed = velocity.magnitude;
            if (speed > 0f)
                velocity *= Mathf.Max(0f, speed - brake * Step) / speed;

            Vector3 way = velocity * Step;
            if (Blocked(way, radius))
                way = velocity * Step;
            Vector3 next = position + way;
            if (!Ground(next, mask, scale, out Vector3 floor, out Vector3 up))
            {
                position = next;
                grounded = false;
                air = 0f;
                return;
            }
            float gap = Vector3.Dot(next - floor, up) - radius;
            if (gap < -radius * 1.1f)
            {
                // A step that is too high to roll up
                Vector3 back = Vector3.ProjectOnPlane(velocity, Vector3.up).normalized;
                Bounce(-back, 0.45f);
                return;
            }
            if (Vector3.Dot(velocity, up) > Leave * scale || gap > radius * 1.3f)
            {
                position = next;
                grounded = false;
                air = 0f;
                return;
            }
            // Ease onto the new plane, what is left of a bump is spread over a few steps
            normal = Vector3.Slerp(normal, up, 0.35f);
            position = next - up * (gap * 0.45f);
            velocity = Vector3.ProjectOnPlane(velocity, normal).normalized * velocity.magnitude;
        }

        private bool Blocked(Vector3 way, float radius)
        {
            float far = way.magnitude;
            if (far < 1e-6f)
                return false;
            Vector3 dir = way / far, start = position + normal * (radius * 0.55f) - dir * (radius * 0.5f);
            if (!Physics.SphereCast(start, radius * 0.9f, dir, out RaycastHit hit, far + radius * 0.6f, mask, QueryTriggerInteraction.Ignore) || Vector3.Dot(hit.normal, normal) > 0.55f || Vector3.Dot(hit.normal, dir) > -0.05f)
                return false;
            Bounce(Vector3.ProjectOnPlane(hit.normal, normal).normalized, 0.6f);
            return true;
        }

        private void Bounce(Vector3 wall, float spring)
        {
            float into = Vector3.Dot(velocity, wall);
            if (into >= 0f)
                return;
            knock = Mathf.Max(knock, -into);
            velocity -= wall * (into * (1f + spring));
        }

        private void Fly()
        {
            float radius = Radius * scale;
            air += Step;
            velocity += Vector3.down * (Gravity * Step);
            float far = velocity.magnitude * Step;
            Vector3 dir = velocity.normalized;
            if (!Physics.SphereCast(position - dir * (radius * 0.3f), radius * 0.95f, dir, out RaycastHit hit, far + radius * 0.35f, mask, QueryTriggerInteraction.Ignore))
            {
                position += velocity * Step;
                // Slower than the cast can see, when it starts inside something
                if (velocity.y < 0f && Ground(position, mask, scale, out Vector3 floor, out Vector3 up) && Vector3.Dot(position - floor, up) < radius * 0.9f)
                    Land(up);
                return;
            }
            position += dir * Mathf.Max(0f, hit.distance - radius * 0.3f);
            float into = Vector3.Dot(velocity, hit.normal);
            if (hit.normal.y > 0.5f && -into < 1.1f * scale)
            {
                Land(hit.normal);
                return;
            }
            Bounce(hit.normal, hit.normal.y > 0.5f ? 0.32f : 0.5f);
            if (hit.normal.y > 0.5f)
                velocity = Vector3.Lerp(Vector3.ProjectOnPlane(velocity, hit.normal), Vector3.zero, 0.12f) + hit.normal * Vector3.Dot(velocity, hit.normal);
        }

        private void Land(Vector3 up)
        {
            normal = up;
            velocity = Vector3.ProjectOnPlane(velocity, up);
            grounded = true;
            air = 0f;
        }

        private void Sink()
        {
            Vector3 away = cup.Value - position;
            float high = Mathf.Abs(away.y), size = Cup * scale;
            away.y = 0f;
            float far = away.magnitude, speed = velocity.magnitude;
            if (high > 0.2f * scale || far > size * 1.7f)
                return;
            if (far < size && speed < 2.6f * scale)
            {
                holed = resting = true;
                velocity = Vector3.zero;
            }
            // The rim leans in a little
            else if (speed < 1.2f * scale)
                velocity += away / far * (2f * scale * Step);
        }
    }
}
