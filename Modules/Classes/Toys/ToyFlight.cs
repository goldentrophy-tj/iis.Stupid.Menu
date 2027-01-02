/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyFlight.cs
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
using UnityEngine;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Toys
{
    /// <summary>A hammer or a boomerang on its way, and back to the hand that threw it.</summary>
    public sealed class ToyFlight
    {
        private const float Longest = 60f, Farthest = 90f, TopSpeed = 24f, BoomerangTime = 1.15f;
        private enum State { Home, Away, Rest, Back }

        private static readonly RaycastHit[] found = new RaycastHit[16];

        private readonly bool left;
        private readonly List<IToyTarget> struck = new List<IToyTarget>();
        private State state;
        private ToyWeapon weapon;
        private Transform model;
        private Vector3 position, velocity;
        private Quaternion turn;
        private float age, side, whoosh, backAge;

        public ToyFlight(bool left) => this.left = left;

        public bool Out => state != State.Home;
        /// <summary>It is called back or comes by itself.</summary>
        public bool Returning => state == State.Back;
        public Transform Model => model;

        public void Remove()
        {
            if (model != null)
                Object.Destroy(model.gameObject);
            model = null;
            state = State.Home;
        }

        public void Throw(ToyWeapon what, Transform from, Vector3 speed, float scale)
        {
            Remove();
            weapon = what;
            ToyHolder.MakeModel(weapon, out GameObject made, out _, out _);
            model = made.transform;
            model.localScale = Vector3.one * scale;
            position = from.position;
            turn = from.rotation;
            float fast = Mathf.Clamp(speed.magnitude * 1.8f, 7f * scale, TopSpeed * Mathf.Max(1f, scale));
            velocity = (speed.sqrMagnitude > 0.25f ? speed.normalized : from.forward) * fast;
            // A boomerang thrown by the right hand turns left, and the other way around
            side = left ? 1f : -1f;
            age = whoosh = backAge = 0f;
            struck.Clear();
            state = State.Away;
            if (weapon.comesBack)
                turn = Quaternion.LookRotation(velocity, Vector3.Slerp(Vector3.up, Vector3.right * side, 0.15f));
            model.SetPositionAndRotation(position, turn);
        }

        public void Call()
        {
            if (state != State.Away && state != State.Rest)
                return;
            state = State.Back;
            backAge = 0f;
            struck.Clear();
            velocity *= 0.3f;
        }

        /// <summary>Moves it on. Gives true in the moment it is back in the hand.</summary>
        public bool Fly(Vector3 hand, Quaternion grip, float scale, float delta)
        {
            age += delta;
            if (state == State.Rest)
            {
                if (age > Longest)
                    Call();
                return false;
            }

            Vector3 before = position;
            if (state == State.Away)
                Go(scale, delta);
            else if (Come(hand, scale, delta))
            {
                Remove();
                return true;
            }
            Hit(before, position, scale);

            float near = state == State.Back ? Mathf.Clamp01((position - hand).magnitude / (1.4f * scale)) : 1f;
            if (state != State.Rest)
            {
                turn = weapon.comesBack ? turn * Quaternion.Euler(0f, 1300f * side * delta, 0f) : Quaternion.AngleAxis(900f * delta, Vector3.Cross(Vector3.up, velocity).normalized) * turn;
                if (Time.time > whoosh)
                {
                    whoosh = Time.time + 0.28f;
                    ToyWorld.Play("swing", position, 0.3f, weapon.comesBack ? 1.5f : 0.75f);
                }
            }
            // It turns its grip to the hand on the last bit
            model.SetPositionAndRotation(position, near < 1f ? Quaternion.Slerp(grip, turn, near * near) : turn);
            if (state != State.Rest)
                ToyWorld.Trace(before, position, weapon.color, 0.05f, 0.16f);
            if (state != State.Back && (position - ToyPlayer.Head).sqrMagnitude > Farthest * Farthest)
                Call();
            return false;
        }

        private void Go(float scale, float delta)
        {
            if (weapon.comesBack)
            {
                if (age > BoomerangTime)
                {
                    Call();
                    return;
                }
                velocity = Quaternion.AngleAxis(side * 130f * Mathf.Clamp01(age * 2f - 0.4f) * delta, Vector3.up) * velocity;
            }
            else
                velocity += Physics.gravity * (0.45f * delta);

            Vector3 move = velocity * delta;
            float far = move.magnitude;
            if (!Physics.SphereCast(position, 0.07f * scale, velocity, out RaycastHit wall, far, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
            {
                position += move;
                return;
            }
            position += velocity.normalized * Mathf.Max(0f, wall.distance - 0.01f);
            ToyWorld.Sparks(wall.point, wall.normal, new Color(1f, 0.8f, 0.4f), 12, 3.5f, 0.016f, 0.4f);
            if (weapon.comesBack)
            {
                ToyWorld.Play("clang", wall.point, 0.35f, 1.7f);
                velocity = Vector3.Reflect(velocity, wall.normal);
                Call();
                return;
            }
            ToyWorld.Play("clang", wall.point, 0.6f, 0.7f);
            ToyWorld.Play("thud", wall.point, 0.8f, 0.7f);
            ToyWorld.Mark(wall.point, wall.normal, 0.22f * scale);
            ToyWorld.Shake(wall.point, 0.25f, 5f);
            ToyNet.Struck(true, wall.point);
            state = State.Rest;
            age = 0f;
        }

        // It comes straight through walls, so it can never be lost behind one
        private bool Come(Vector3 hand, float scale, float delta)
        {
            if (backAge == 0f && Physics.Linecast(position, hand, out RaycastHit wall, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                ToyWorld.Sparks(wall.point, wall.normal, weapon.color, 14, 2.5f);
            backAge += delta;
            Vector3 way = hand - position;
            float far = way.magnitude, fast = Mathf.Min(4f + backAge * 34f, TopSpeed) * Mathf.Max(1f, scale);
            // A curve at first, and straight at the end
            Vector3 goal = way / Mathf.Max(far, 0.001f), bend = Vector3.Cross(Vector3.up, goal) * (side * Mathf.Clamp01(far * 0.1f) * (weapon.comesBack ? 0.8f : 0.25f));
            velocity = Vector3.Lerp(velocity, (goal + bend).normalized * fast, 1f - Mathf.Exp(-(7f + backAge * 9f) * delta));
            if (far <= 0.16f * scale + fast * delta || backAge > 6f)
                return true;
            position += velocity * delta;
            return false;
        }

        private void Hit(Vector3 from, Vector3 to, float scale)
        {
            Vector3 way = to - from;
            float far = way.magnitude;
            if (far < 0.0001f)
                return;
            int count = Physics.SphereCastNonAlloc(from, weapon.bladeRadius * 1.3f * scale, way / far, found, far, ToyPlayer.PropMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                IToyTarget target = ToyWorld.TargetOf(found[i].collider);
                if (target == null || struck.Contains(target))
                    continue;
                struck.Add(target);
                Vector3 point = found[i].point == Vector3.zero ? from : found[i].point;
                target.Hit(new ToyHit { point = point, push = way / far * (weapon.comesBack ? 4f : 9f), damage = weapon.damage, melee = true });
                ToyWorld.Sparks(point, Vector3.up, new Color(1f, 0.95f, 0.8f), 10, 3.5f);
                ToyWorld.Play("thud", point, 0.9f);
                ToyNet.Struck(false, point);
                ToyPlayer.Vibrate(left, 0.5f, 0.05f);
            }
        }
    }
}
