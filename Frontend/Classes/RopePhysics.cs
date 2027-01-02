/*
 * ii's Stupid Menu  Frontend/Classes/RopePhysics.cs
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

namespace iiMenu.Frontend.Classes
{
    public class RopePhysics : MonoBehaviour
    {
        public float segmentLength = 0.5f;
        private readonly int solverIterations = 50;
        private readonly float gravity = 9.81f;
        private readonly float damping = 0.98f;
        private readonly float mass = 1f;

        private readonly bool pinStart = true;
        private readonly bool pinEnd = true;
        private Vector3 startPosition;
        private Vector3 endPosition;

        private readonly float airResistance = 0.02f;
        private readonly float stiffness = 1f;
        private readonly float friction = 0.2f;

        private LineRenderer lr;
        private Vector3[] points;
        private Vector3[] prevPoints;
        private Vector3[] accelerations;
        private Vector3[] contacts;
        private int pointCount;

        void Awake()
        {
            lr = GetComponent<LineRenderer>();
            pointCount = lr.positionCount;

            if (pointCount < 2)
            {
                Destroy(this);
                return;
            }

            InitializeRope();
        }

        void InitializeRope()
        {
            points = new Vector3[pointCount];
            prevPoints = new Vector3[pointCount];
            accelerations = new Vector3[pointCount];
            contacts = new Vector3[pointCount];

            for (int i = 0; i < pointCount; i++)
            {
                points[i] = lr.GetPosition(i);
                prevPoints[i] = points[i];
                accelerations[i] = Vector3.zero;
            }

            if (pinStart)
                startPosition = points[0];
            if (pinEnd)
                endPosition = points[pointCount - 1];
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Simulate(dt);
            UpdateLineRenderer();
        }

        void Simulate(float dt)
        {
            if (lr.positionCount != pointCount)
            {
                if (lr.positionCount < 2) return;
                pointCount = lr.positionCount;
                points = new Vector3[pointCount];
                prevPoints = new Vector3[pointCount];
                accelerations = new Vector3[pointCount];
                contacts = new Vector3[pointCount];
                LayStraight();
            }

            float keep = Mathf.Pow(damping, dt * 90f);

            for (int i = 0; i < pointCount; i++)
            {
                if ((i == 0 && pinStart) || (i == pointCount - 1 && pinEnd))
                    continue;

                Vector3 velocity = (points[i] - prevPoints[i]) / dt;
                Vector3 dragForce = -velocity * airResistance;
                Vector3 gravityForce = Vector3.down * gravity * mass;

                accelerations[i] = (gravityForce + dragForce) / mass;

                Vector3 newPos = points[i] + velocity * dt * keep + accelerations[i] * dt * dt;

                prevPoints[i] = points[i];
                points[i] = newPos;
            }

            for (int iter = 0; iter < solverIterations; iter++)
                ApplyConstraints();

            if (pinStart)
            {
                points[0] = startPosition;
                prevPoints[0] = points[0];
            }

            if (pinEnd)
            {
                points[pointCount - 1] = endPosition;
                prevPoints[pointCount - 1] = points[pointCount - 1];
            }

            Collide(dt);
        }

        void LayStraight()
        {
            for (int i = 0; i < pointCount; i++)
                points[i] = prevPoints[i] = Vector3.Lerp(startPosition, endPosition, i / (pointCount - 1f));
        }

        void ApplyConstraints()
        {
            Vector3[] rope = points;
            int last = pointCount - 2;
            float length = segmentLength;

            for (int i = 0; i <= last; i++)
            {
                ref Vector3 a = ref rope[i];
                ref Vector3 b = ref rope[i + 1];
                float x = b.x - a.x, y = b.y - a.y, z = b.z - a.z;
                float currentDist = (float)System.Math.Sqrt(x * x + y * y + z * z);

                if (currentDist == 0) continue;

                float diff = (currentDist - length) / currentDist;
                float pull = diff * 0.5f * stiffness;

                bool startPinned = (i == 0 && pinStart);
                bool endPinned = (i == last && pinEnd);

                if (startPinned && endPinned) continue;
                if (startPinned || endPinned) pull *= 2f;

                x *= pull; y *= pull; z *= pull;
                if (!startPinned) { a.x += x; a.y += y; a.z += z; }
                if (!endPinned) { b.x -= x; b.y -= y; b.z -= z; }
            }
        }

        void Collide(float dt)
        {
            int mask = ToyPlayer.MapMask;
            float radius = Mathf.Max(lr.startWidth * 0.5f, 0.005f);

            Vector3 min = points[0], max = points[0];
            for (int i = 0; i < pointCount; i++)
            {
                min = Vector3.Min(min, Vector3.Min(points[i], prevPoints[i]));
                max = Vector3.Max(max, Vector3.Max(points[i], prevPoints[i]));
            }

            if (!Physics.CheckBox((min + max) * 0.5f, (max - min) * 0.5f + Vector3.one * (radius * 2f), Quaternion.identity, mask, QueryTriggerInteraction.Ignore))
                return;

            float slide = Mathf.Pow(1f - friction, dt * 90f);
            bool blocked = false;

            for (int i = pinStart ? 1 : 0; i < (pinEnd ? pointCount - 1 : pointCount); i++)
            {
                Vector3 from = prevPoints[i], to = points[i];
                if (!Sweep(from, to, contacts[i], radius, mask, out RaycastHit hit)) continue;
                contacts[i] = hit.normal;

                blocked = true;
                Vector3 target = Rest(to, hit, radius);
                if (Sweep(from, target, hit.normal, radius, mask, out RaycastHit corner))
                    target = Rest(target, corner, radius);

                points[i] = target;
                prevPoints[i] = target - Vector3.ProjectOnPlane(target - from, hit.normal) * slide;
            }

            if (!blocked) return;

            float limit = segmentLength * 3f + radius * 4f;
            for (int i = 1; i < pointCount; i++)
            {
                if ((points[i] - points[i - 1]).sqrMagnitude <= limit * limit) continue;

                Vector3 span = endPosition - startPosition;
                if (!Physics.Linecast(startPosition, endPosition - span.normalized * (radius * 2f), mask, QueryTriggerInteraction.Ignore))
                    LayStraight();
                return;
            }
        }

        static Vector3 Rest(Vector3 point, RaycastHit hit, float radius) =>
            point + hit.normal * (radius - Vector3.Dot(point - hit.point, hit.normal));

        static bool Sweep(Vector3 from, Vector3 to, Vector3 contact, float radius, int mask, out RaycastHit hit)
        {
            Vector3 ray = to + (Vector3.down - contact) * radius - from;
            float distance = ray.magnitude;
            hit = default;

            return distance > 0.00001f &&
                   Physics.Raycast(from, ray / distance, out hit, distance, mask, QueryTriggerInteraction.Ignore) &&
                   Vector3.Dot(to - hit.point, hit.normal) < radius;
        }

        void UpdateLineRenderer() =>
            lr.SetPositions(points);

        public void ApplyForceToPoint(int pointIndex, Vector3 force)
        {
            if (pointIndex < 0 || pointIndex >= pointCount) return;
            Vector3 acceleration = force / mass;
            points[pointIndex] += acceleration * Time.fixedDeltaTime * Time.fixedDeltaTime;
        }

        public void ApplyImpulseToPoint(int pointIndex, Vector3 impulse)
        {
            if (pointIndex < 0 || pointIndex >= pointCount) return;
            Vector3 velocity = impulse / mass;
            points[pointIndex] += velocity * Time.fixedDeltaTime;
        }

        public void SetStartPosition(Vector3 pos)
        {
            startPosition = pos;
            if (!pinStart) return;
            points[0] = pos;
            prevPoints[0] = pos;
        }

        public void SetEndPosition(Vector3 pos)
        {
            endPosition = pos;
            if (!pinEnd) return;
            points[pointCount - 1] = pos;
            prevPoints[pointCount - 1] = pos;
        }

        public void GrabPoint(int pointIndex, Vector3 position)
        {
            if (pointIndex < 0 || pointIndex >= pointCount) return;
            points[pointIndex] = position;
            prevPoints[pointIndex] = position;
        }
    }
}
