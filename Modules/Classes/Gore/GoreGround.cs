/*
 * ii's Stupid Menu  Modules/Classes/Gore/GoreGround.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2027  Goldentrophy Software
 * https://tianjo.cc/goldentrophy/iis.Stupid.Menu
 *
 * Ported from MonkeRip, Copyright (C) 2026 itsreallyhex, GPL-3.0
 * https://github.com/itsreallyhex/MonkeRip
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
using System.Collections.Generic;
using UnityEngine;
using iiMenu.Core;

namespace iiMenu.Modules.Classes.Gore
{
    public static class Ground
    {
        static PhysicsMaterial grip;
        static readonly List<Collider[]> waiting = new List<Collider[]>();
        static float nextCheck;

        static PhysicsMaterial Grip
        {
            get
            {
                if (grip != null) return grip;
                grip = new PhysicsMaterial("iiMenu_Gore grip")
                {
                    dynamicFriction = Tuning.GroundFriction, staticFriction = Tuning.GroundFriction * 1.2f, bounciness = 0f,
                    frictionCombine = PhysicsMaterialCombine.Maximum, bounceCombine = PhysicsMaterialCombine.Minimum
                };
                return grip;
            }
        }

        static PhysicsMaterial slick;

        public static void Held(Rigidbody[] bodies, bool held)
        {
            if (held && slick == null)
                slick = new PhysicsMaterial("iiMenu_Gore held")
                {
                    dynamicFriction = Tuning.HeldFriction, staticFriction = Tuning.HeldFriction, bounciness = 0f,
                    frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Minimum
                };
            foreach (var b in bodies)
                if (b != null)
                    foreach (var c in b.GetComponentsInChildren<Collider>())
                        if (c.attachedRigidbody == b) c.sharedMaterial = held ? slick : Grip;
        }

        public static void Setup(Collider c, int walk)
        {
            int mask = walk | (1 << ToyPlayer.PropLayer);
            c.includeLayers = mask;
            c.excludeLayers = ~mask;
            c.sharedMaterial = Grip;
        }

        public static void Arrive(Collider[] made)
        {
            var seen = new HashSet<Collider>(made);
            foreach (var c in made)
            {
                if (c == null) continue;
                Bounds b = c.bounds;
                foreach (var o in Physics.OverlapBox(b.center, b.extents, Quaternion.identity, 1 << ToyPlayer.PropLayer, QueryTriggerInteraction.Ignore))
                {
                    if (o == c || o.attachedRigidbody == c.attachedRigidbody || Physics.GetIgnoreCollision(c, o)) continue;
                    if (seen.Contains(o) && System.Array.IndexOf(made, o) < System.Array.IndexOf(made, c)) continue;
                    if (!Apart(c, o)) { Physics.IgnoreCollision(c, o, true); waiting.Add(new[] { c, o }); }
                }
            }
        }

        static bool Apart(Collider a, Collider b)
        {
            Vector3 dir; float dist;
            return !Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out dir, out dist);
        }

        public static void Tick()
        {
            if (Time.time < nextCheck || waiting.Count == 0) return;
            nextCheck = Time.time + 0.1f;
            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                Collider a = waiting[i][0], b = waiting[i][1];
                if (a == null || b == null) { waiting.RemoveAt(i); continue; }
                if (!Apart(a, b)) continue;
                Physics.IgnoreCollision(a, b, false);
                waiting.RemoveAt(i);
            }
        }

        public static void Clear() => waiting.Clear();
    }

    public sealed class GroundDrag : MonoBehaviour
    {
        Rigidbody body;
        float touched = -1f;
        int walk;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            walk = ToyPlayer.MapMask;
        }

        void OnCollisionStay(Collision c) { if ((walk & (1 << c.gameObject.layer)) != 0) touched = Time.time; }
        void OnCollisionEnter(Collision c) => OnCollisionStay(c);

        void FixedUpdate()
        {
            if (body == null || body.isKinematic || Time.time - touched > 0.1f || HandHold.Holds(body)) return;
            float dt = Time.fixedDeltaTime;
            Vector3 w = body.angularVelocity;
            w -= Vector3.Project(w, transform.up) * Mathf.Min(1f, Tuning.RollDrag * dt);
            if (body.linearVelocity.magnitude < Tuning.SettleSpeed && w.magnitude < Tuning.SettleSpin)
            {
                float keep = 1f - Mathf.Min(1f, Tuning.SettleDrag * dt);
                w *= keep;
                body.linearVelocity = new Vector3(body.linearVelocity.x * keep, body.linearVelocity.y, body.linearVelocity.z * keep);
            }
            body.angularVelocity = w;
        }
    }
}
