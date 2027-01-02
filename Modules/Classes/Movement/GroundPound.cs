/*
 * ii's Stupid Menu  Modules/Classes/Movement/GroundPound.cs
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
using UnityEngine;
using UnityEngine.InputSystem;

namespace iiMenu.Modules.Classes.Movement
{
    /// <summary>Slams you into the ground. Only toys, dummies and monsters get knocked over, never players.</summary>
    public sealed class GroundPound : MonoBehaviour
    {
        private const string User = "GroundPound";
        private const float FistSpeed = 2.2f, LeastHeight = 1f, Speed = 16f, Longest = 3f, FullDrop = 12f;
        private static GroundPound instance;

        public static bool Falling { get; private set; }

        private float since, from, wentDown;

        public static void Enable()
        {
            ToyWorld.Use(User);
            ToyKit.Warm("thud", "explosion");
            MoveNet.Pounds = true;
            instance = new GameObject("GroundPound").AddComponent<GroundPound>();
            instance.transform.SetParent(ToyWorld.Root, false);
        }

        public static void Disable()
        {
            MoveNet.Pounds = false;
            if (instance != null)
                DestroyImmediate(instance.gameObject);
            instance = null;
            ToyWorld.Drop(User);
        }

        private void OnDestroy() => Falling = false;

        private static Vector3 Body => References.BodyCollider.transform.position;
        private static float Feet => References.BodyCollider.bounds.extents.y;

        private static bool Below(float reach, out RaycastHit ground) =>
            Physics.Raycast(Body, Vector3.down, out ground, reach, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);

        private static bool Touching => References.Player.IsHandTouching(true) || References.Player.IsHandTouching(false);

        private static bool Pushed => DesktopHands.InVR
            ? ToyPlayer.Grip(true) && ToyPlayer.Grip(false)
                && References.Player.LeftHand.velocityTracker.GetAverageVelocity(false, 0.1f).y < -FistSpeed
                && References.Player.RightHand.velocityTracker.GetAverageVelocity(false, 0.1f).y < -FistSpeed
            : DesktopHands.Key(Key.X);

        private void Update()
        {
            if (Falling || Builds.Riding || !ToyPlayer.Ready || !Pushed || Touching || References.Player.isClimbing || References.Player.InWater || Below(Feet + LeastHeight * ToyPlayer.Scale, out _))
                return;
            Falling = true;
            since = Time.time;
            from = Body.y;
            wentDown = 0f;
            ToyWorld.Play("swing", Body, 0.8f, 0.6f);
            ToyPlayer.Vibrate(true, 1f, 0.15f);
            ToyPlayer.Vibrate(false, 1f, 0.15f);
        }

        private void FixedUpdate()
        {
            if (!Falling || !ToyPlayer.Ready)
                return;
            float scale = ToyPlayer.Scale, delta = Time.fixedDeltaTime;
            Rigidbody body = References.Rigidbody;
            Vector3 velocity = body.linearVelocity;
            if (Time.time > since + Longest || References.Player.isClimbing || References.Player.InWater)
            {
                Falling = false;
                return;
            }

            // Something stopped the fall, or the ground is closer than the next step
            bool stopped = wentDown > 0f && velocity.y > -Speed * scale * 0.5f;
            if (Below(Feet + (stopped || Touching ? 0.9f : 0.12f) * scale + Speed * scale * delta, out RaycastHit ground))
            {
                Falling = false;
                body.linearVelocity = new Vector3(velocity.x * 0.2f, 0f, velocity.z * 0.2f);
                float power = Mathf.Clamp01(0.25f + Mathf.Max(0f, from - Body.y) / (FullDrop * scale));
                Impact(ground.point, ground.normal, power, scale, false);
                MoveNet.SendPound(power);
                return;
            }
            if (stopped && Touching)
            {
                Falling = false;
                return;
            }
            wentDown += delta;
            float slow = Mathf.Exp(-6f * delta);
            body.linearVelocity = new Vector3(velocity.x * slow, Mathf.Min(velocity.y, -Speed * scale), velocity.z * slow);
        }

        /// <param name="guest">True for someone else's. It only looks and sounds, and knocks nothing over.</param>
        public static void Impact(Vector3 point, Vector3 normal, float power, float scale, bool guest)
        {
            string share = guest ? null : SharedSounds.Toys;
            float radius = (1.6f + 2.6f * power) * scale;
            ToyWorld.Thud(point, normal, 0.6f + 0.4f * power, share);
            ToyWorld.Play("explosion", point, 0.25f + 0.45f * power, 0.6f, share);
            ToyWorld.Mark(point, normal, radius * 0.55f);

            Color dust = new Color(0.72f, 0.67f, 0.58f, 0.7f);
            Quaternion lying = Quaternion.FromToRotation(Vector3.up, normal);
            int ring = 14 + Mathf.RoundToInt(12f * power);
            for (int i = 0; i < ring; i++)
            {
                Vector3 way = lying * Quaternion.Euler(0f, 360f * i / ring, 0f) * Vector3.forward;
                ToyWorld.Puff(point + (way * 0.2f + normal * 0.1f) * scale, way * (radius * 2.4f) + normal * (0.5f * scale), dust, (0.45f + 0.4f * power) * scale, 0.8f + 0.5f * power);
            }
            for (int i = 0; i < 4; i++)
                ToyWorld.Puff(point + normal * (0.1f * scale), (normal + Random.insideUnitSphere * 0.5f) * (1.8f * scale * (1f + power)), dust, 0.6f * scale, 1.1f);
            ToyWorld.Sparks(point + normal * (0.05f * scale), normal, new Color(0.36f, 0.32f, 0.27f), 10 + Mathf.RoundToInt(16f * power), (3f + 3f * power) * scale, 0.05f * scale, 0.9f);

            if (guest)
                return;
            ToyWorld.Shake(point, 0.15f + 0.35f * power, radius * 3f);
            ToyPlayer.Vibrate(true, 2f + 2f * power, 0.18f);
            ToyPlayer.Vibrate(false, 2f + 2f * power, 0.18f);
            for (int i = ToyWorld.Targets.Count - 1; i >= 0; i--)
            {
                if (i >= ToyWorld.Targets.Count)
                    continue;
                IToyTarget target = ToyWorld.Targets[i];
                Vector3 away = target.Center - point;
                float near = 1f - Mathf.Max(0f, away.magnitude - 0.8f * scale) / radius;
                if (near <= 0f)
                    continue;
                Vector3 flat = Vector3.ProjectOnPlane(away, normal).normalized;
                target.Hit(new ToyHit { point = target.Center - flat * 0.2f, push = (flat + normal * 0.7f) * ((3f + 7f * power) * (0.4f + 0.6f * near)), damage = 50f * power * near, blast = true });
            }
        }
    }
}
