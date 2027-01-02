/*
 * ii's Stupid Menu  Modules/Classes/Movement/WallRun.cs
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

using iiMenu.Modules.Classes.Builders;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Controls;
using UnityEngine;
using UnityEngine.InputSystem;

namespace iiMenu.Modules.Classes.Movement
{
    /// <summary>Runs you along a wall you move past. It only ever changes your speed and never turns your view.</summary>
    public sealed class WallRun : MonoBehaviour
    {
        private const string User = "WallRun";
        private const float StartSpeed = 3.5f, StopSpeed = 1.5f, Reach = 0.85f, Longest = 4f, Rest = 0.5f, StepLength = 1.1f, PushSpeed = 2.2f;
        private static WallRun instance;

        /// <summary>Hands don't hold on to anything during a run, or the first touch of the wall would stop you.</summary>
        public static bool Running { get; private set; }

        private Vector3 normal, touch;
        private float since, restUntil, walked, jumpUntil;
        private bool pressed, left;

        public static void Enable()
        {
            ToyWorld.Use(User);
            ToyKit.Warm("thud");
            instance = new GameObject("WallRun").AddComponent<WallRun>();
            instance.transform.SetParent(ToyWorld.Root, false);
        }

        public static void Disable()
        {
            if (instance != null)
                DestroyImmediate(instance.gameObject);
            instance = null;
            ToyWorld.Drop(User);
        }

        private void OnDestroy() => Stop();

        private void Update()
        {
            bool press = Controllers.rightPrimary || Controllers.gamepadJump || DesktopHands.Key(Key.Space);
            if (press && !pressed)
                jumpUntil = Time.time + 0.15f;
            pressed = press;
        }

        private void FixedUpdate()
        {
            if (!ToyPlayer.Ready)
                return;
            float scale = ToyPlayer.Scale;
            Rigidbody body = References.Rigidbody;
            Vector3 velocity = body.linearVelocity / scale;
            if (!Running)
            {
                if (Time.time < restUntil || GroundPound.Falling || Builds.Riding || References.Player.isClimbing || References.Player.InWater || References.Player.IsHandTouching(true) || References.Player.IsHandTouching(false) || !Find(velocity, scale) || OnGround(0.35f, scale))
                    return;
                Running = true;
                since = Time.time;
                walked = StepLength;
                References.Player.SetGravityOverride(this, _ => { });
            }
            else if (Time.time > since + Longest || References.Player.isClimbing || References.Player.InWater || new Vector2(velocity.x, velocity.z).magnitude < StopSpeed || !Cast(-normal, Reach * 1.5f * scale, out RaycastHit wall) || OnGround(0.1f, scale))
            {
                Stop();
                return;
            }
            else
                (normal, touch) = (wall.normal, wall.point);

            if (Jumped(scale))
            {
                float power = References.Player.maxJumpSpeed;
                velocity = Vector3.ProjectOnPlane(new Vector3(velocity.x, 0f, velocity.z), normal) + (normal * 0.6f + Vector3.up * 0.7f) * power;
                Stop();
                body.linearVelocity = velocity * scale;
                ToyWorld.Thud(touch, normal, 0.7f);
                ToyPlayer.Vibrate(left, 1.5f, 0.1f);
                return;
            }

            float gap = Vector3.Dot(References.BodyCollider.transform.position - touch, normal) / scale;
            MovePhysics.Run(ref velocity, normal, gap, Time.time - since, Time.fixedDeltaTime);
            body.linearVelocity = velocity * scale;
            Step(velocity, scale);
        }

        private void Stop()
        {
            if (!Running)
                return;
            Running = false;
            restUntil = Time.time + Rest;
            if (References.Player != null)
                References.Player.UnsetGravityOverride(this);
        }

        private bool Find(Vector3 velocity, float scale)
        {
            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
            float speed = flat.magnitude;
            if (speed < StartSpeed)
                return false;
            Vector3 side = Vector3.Cross(Vector3.up, flat / speed);
            float best = float.MaxValue;
            for (int i = -1; i <= 1; i += 2)
            {
                // Only along the wall, never straight into it
                if (!Cast(side * i, Reach * scale, out RaycastHit wall) || wall.distance >= best || Mathf.Abs(Vector3.Dot(flat / speed, wall.normal)) > 0.5f)
                    continue;
                best = wall.distance;
                (normal, touch) = (wall.normal, wall.point);
            }
            return best < float.MaxValue;
        }

        private static bool Cast(Vector3 way, float reach, out RaycastHit wall) =>
            Physics.Raycast(References.BodyCollider.transform.position, way, out wall, reach, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && Mathf.Abs(wall.normal.y) < 0.35f && wall.collider.attachedRigidbody == null;

        private static bool OnGround(float extra, float scale) =>
            Physics.Raycast(References.BodyCollider.transform.position, Vector3.down, References.BodyCollider.bounds.extents.y + extra * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);

        // A button, or pushing the wall away with a hand
        private bool Jumped(float scale)
        {
            if (Time.time < jumpUntil)
            {
                jumpUntil = 0f;
                return true;
            }
            for (int i = 0; i < 2 && Time.time > since + 0.25f; i++)
            {
                ToyPlayer.Hand(i == 0, out Vector3 hand, out _);
                if (Vector3.Dot(hand - touch, normal) > 0.2f * scale)
                    continue;
                GorillaLocomotion.GTPlayer.HandState state = i == 0 ? References.Player.LeftHand : References.Player.RightHand;
                Vector3 speed = state.velocityTracker.GetAverageVelocity(true, 0.1f) - References.Rigidbody.linearVelocity;
                if (Vector3.Dot(speed, -normal) > PushSpeed * scale)
                    return true;
            }
            return false;
        }

        private void Step(Vector3 velocity, float scale)
        {
            walked += velocity.magnitude * Time.fixedDeltaTime;
            if (walked < StepLength)
                return;
            walked = 0f;
            left = Vector3.Dot(normal, References.BodyCollider.transform.right) > 0f;
            Vector3 foot = touch - Vector3.up * (0.3f * scale);
            ToyWorld.Thud(foot, normal, 0.35f);
            ToyPlayer.Vibrate(left, 0.5f, 0.04f);
            ToyWorld.Puff(foot + normal * (0.04f * scale), (normal * 0.4f - Vector3.up * 0.3f) * scale, new Color(0.75f, 0.72f, 0.66f, 0.4f), 0.16f * scale, 0.45f);
        }
    }
}
