/*
 * ii's Stupid Menu  Modules/Classes/Movement/Wingsuit.cs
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
using UnityEngine;
using UnityEngine.InputSystem;

namespace iiMenu.Modules.Classes.Movement
{
    /// <summary>Wings between your arms and your body. MovePhysics has the flying itself.</summary>
    public sealed class Wingsuit : MonoBehaviour
    {
        private const string User = "Wingsuit";
        private const float Folded = 0.72f, Spread = 1f, Shoulders = 0.28f, Still = 0.06f;
        private static Wingsuit instance;
        public static float SpeedScale = 1f;

        private WingCloth cloth;
        private AudioSource wind;
        private float open, pitch, bank, stall, buzzAt;
        private Vector3 forward = Vector3.forward;
        private bool posing;

        public static void Enable()
        {
            ToyWorld.Use(User);
            MoveNet.Suit = true;
            instance = new GameObject("Wingsuit").AddComponent<Wingsuit>();
            instance.transform.SetParent(ToyWorld.Root, false);
        }

        public static void Disable()
        {
            MoveNet.Suit = false;
            if (instance != null)
                DestroyImmediate(instance.gameObject);
            instance = null;
            ToyWorld.Drop(User);
        }

        private void Start()
        {
            wind = ToyWorld.Speaker("Wind", transform);
            wind.spatialBlend = 0f;
            wind.volume = 0f;
            ToyKit.Loop(wind, "wind");
        }

        private void OnDestroy()
        {
            cloth?.Remove();
            StopPosing();
        }

        private void StopPosing()
        {
            if (!posing)
                return;
            posing = false;
            DesktopHands.Release(true);
            DesktopHands.Release(false);
        }

        private void Update()
        {
            if (!ToyPlayer.Ready)
                return;
            cloth ??= new WingCloth(References.LocalRig);
            if (!DesktopHands.InVR)
                OnDesktop();
            ReadArms();

            float scale = ToyPlayer.Scale, air = open * ToyPlayer.Velocity.magnitude / scale;
            stall = open > 0f && !Grounded ? stall : 0f;
            cloth.flutter = Mathf.MoveTowards(cloth.flutter, stall, Time.deltaTime * 4f);
            float loud = Mathf.Clamp01((air - 2f) / 16f);
            wind.volume = Mathf.Lerp(wind.volume, loud * ToyWorld.Volume, 1f - Mathf.Exp(-5f * Time.deltaTime));
            wind.pitch = 0.75f + 0.55f * loud;

            if (loud <= 0f || Time.time < buzzAt)
                return;
            buzzAt = Time.time + 0.1f;
            float strength = 0.05f + 0.15f * loud + 0.5f * stall;
            ToyPlayer.Vibrate(true, strength, 0.1f);
            ToyPlayer.Vibrate(false, strength, 0.1f);
        }

        private static bool Grounded => References.Player.IsHandTouching(true) || References.Player.IsHandTouching(false) || References.Player.isClimbing || References.Player.InWater;

        private void ReadArms()
        {
            float scale = ToyPlayer.Scale;
            ToyPlayer.Hand(true, out Vector3 left, out _);
            ToyPlayer.Hand(false, out Vector3 right, out _);
            Vector3 span = (right - left) / scale, flat = new Vector3(span.x, 0f, span.z);
            Vector3 ahead = Vector3.Cross(flat, Vector3.up);
            open = ahead.sqrMagnitude < 0.01f || Vector3.Dot(ahead, References.BodyCollider.transform.forward) < 0f ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Folded, Spread, span.magnitude));
            if (open <= 0f)
                return;

            forward = ahead.normalized;
            bank = Mathf.Clamp(Mathf.Atan2(-span.y, flat.magnitude), -0.95f, 0.95f);
            float lift = ((left.y + right.y) * 0.5f - ToyPlayer.Head.y) / scale + Shoulders;
            lift = Mathf.Sign(lift) * Mathf.Max(0f, Mathf.Abs(lift) - Still);
            pitch = lift > 0f ? Mathf.Min(lift * 1.3f, 0.38f) : Mathf.Max(lift * 1.9f, -0.65f);
        }

        // Your hands really go there, so others see the same
        private void OnDesktop()
        {
            if (!DesktopHands.Key(Key.Space))
            {
                StopPosing();
                return;
            }
            posing = true;
            float tilt = (DesktopHands.Key(Key.S) ? 0.35f : 0f) - (DesktopHands.Key(Key.W) ? 0.4f : 0f), lean = (DesktopHands.Key(Key.D) ? 0.35f : 0f) - (DesktopHands.Key(Key.A) ? 0.35f : 0f);
            Quaternion facing = Quaternion.Euler(0f, References.HeadCollider.transform.eulerAngles.y, 0f);
            for (int side = -1; side <= 1; side += 2)
                DesktopHands.Hold(side < 0, ToyPlayer.Head + facing * new Vector3(0.68f * side, tilt - Shoulders - lean * side, 0.05f) * ToyPlayer.Scale, facing);
        }

        private void FixedUpdate()
        {
            if (!ToyPlayer.Ready || open <= 0f || Grounded || WallRun.Running || GroundPound.Falling || Builds.Riding)
                return;
            Rigidbody body = References.Rigidbody;
            float unit = ToyPlayer.Scale * SpeedScale, delta = Time.fixedDeltaTime;
            Vector3 velocity = body.linearVelocity / unit;
            stall = MovePhysics.Glide(ref velocity, forward, pitch, bank, open, Physics.gravity, delta / SpeedScale);
            // The game adds its own gravity after this
            body.linearVelocity = velocity * unit - Physics.gravity * (ToyPlayer.Scale * delta);
        }
    }
}
