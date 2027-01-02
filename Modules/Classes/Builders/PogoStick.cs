/*
 * ii's Stupid Menu  Modules/Classes/Builders/PogoStick.cs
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

using iiMenu.Modules.Classes.Movement;
using iiMenu.Modules.Classes.Phone;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Libraries.Controls;
using UnityEngine;
using UnityEngine.InputSystem;

namespace iiMenu.Modules.Classes.Builders
{
    /// <summary>A stick with a spring that bounces you. PogoMotion has the bouncing itself.</summary>
    public sealed class PogoStick : MonoBehaviour
    {
        private const string User = "Pogo Stick";
        private const float Reach = 0.35f, Near = 0.75f, PushSpeed = 0.8f, LeanFor = 0.2f, Dead = 0.12f, StartAfter = 0.12f;
        private static PogoStick instance;

        public static float Top = 5f;
        public static bool Riding { get; private set; }

        private PogoMotion motion;
        private Transform stick;
        private Transform[] parts;
        private Vector3 neutral, lean, foot;
        private float heldFor;
        private bool pushing, pressed, held;

        public static void Enable()
        {
            Builds.Use(User);
            ToyKit.Warm("buildersboing");
            instance = new GameObject("PogoStick").AddComponent<PogoStick>();
            instance.transform.SetParent(Builds.Root, false);
        }

        public static void Disable()
        {
            if (instance != null)
                DestroyImmediate(instance.gameObject);
            instance = null;
            Builds.Drop(User);
        }

        private void OnDestroy() => Stop();

        private static bool Busy => References.Player.isClimbing || References.Player.InWater || HumanCannon.Inside || RailGrind.Grinding || WallRun.Running || GroundPound.Falling;

        private void Update()
        {
            if (!ToyPlayer.Ready)
                return;
            bool desktop = !DesktopHands.InVR, space = DesktopHands.Key(Key.Space) || desktop && Controllers.gamepadJump, tapped = space && !pressed;
            pressed = space;
            if (desktop)
                held = !DesktopHands.Key(Key.LeftCtrl) && (held || tapped && !Busy) && !(Riding && Busy);
            else
                held = ToyPlayer.Grip(true) && ToyPlayer.Grip(false);

            if (!held || Busy)
            {
                heldFor = 0f;
                Stop();
                return;
            }
            if (desktop)
            {
                Quaternion facing = Quaternion.Euler(0f, References.HeadCollider.transform.eulerAngles.y, 0f);
                for (int i = -1; i <= 1; i += 2)
                    DesktopHands.Hold(i < 0, ToyPlayer.Head + facing * new Vector3(0.17f * i, -0.38f, 0.3f) * ToyPlayer.Scale, facing);
            }
            ToyPlayer.Hand(true, out Vector3 left, out _);
            ToyPlayer.Hand(false, out Vector3 right, out _);
            float scale = ToyPlayer.Scale;
            if (!Riding)
            {
                if (!desktop && (Vector3.Distance(left, right) > Near * scale || PhoneMount.HandBusy(true) || PhoneMount.HandBusy(false)))
                {
                    heldFor = 0f;
                    return;
                }
                heldFor += Time.deltaTime;
                if (heldFor < StartAfter)
                    return;
                Begin(left, right, scale);
            }

            Lean(left, right, scale, desktop);
            bool push = desktop ? tapped : References.Player.LeftHand.velocityTracker.GetAverageVelocity(false, 0.08f).y < -PushSpeed && References.Player.RightHand.velocityTracker.GetAverageVelocity(false, 0.08f).y < -PushSpeed;
            if (push && !pushing)
                motion.Push();
            pushing = push;
        }

        // Where your head is over the handles, seen from the way you hold them
        private static Vector3 Over(Vector3 left, Vector3 right, float scale, out Vector3 forward, out Vector3 side)
        {
            side = Vector3.ProjectOnPlane(right - left, Vector3.up);
            side = side.sqrMagnitude > 0.0001f ? side.normalized : References.BodyCollider.transform.right;
            forward = Vector3.Cross(side, Vector3.up);
            Vector3 off = (ToyPlayer.Head - (left + right) * 0.5f) / scale;
            return new Vector3(Vector3.Dot(off, side), 0f, Vector3.Dot(off, forward));
        }

        private void Lean(Vector3 left, Vector3 right, float scale, bool desktop)
        {
            Vector3 over;
            Vector3 forward, side;
            if (desktop)
            {
                side = Quaternion.Euler(0f, References.HeadCollider.transform.eulerAngles.y, 0f) * Vector3.right;
                forward = Vector3.Cross(side, Vector3.up);
                over = new Vector3((DesktopHands.Key(Key.D) ? 1f : 0f) - (DesktopHands.Key(Key.A) ? 1f : 0f), 0f, (DesktopHands.Key(Key.W) ? 1f : 0f) - (DesktopHands.Key(Key.S) ? 1f : 0f)) + new Vector3(Controllers.gamepadMove.x, 0f, Controllers.gamepadMove.y);
            }
            else
            {
                over = (Over(left, right, scale, out forward, out side) - neutral) / LeanFor;
                over = over.normalized * Mathf.Max(0f, over.magnitude - Dead);
            }
            over = Vector3.ClampMagnitude(over, 1f);
            lean = Vector3.Lerp(lean, side * over.x + forward * over.z, 1f - Mathf.Exp(-12f * Time.deltaTime));
        }

        private void Begin(Vector3 left, Vector3 right, float scale)
        {
            Riding = true;
            motion = new PogoMotion();
            neutral = Over(left, right, scale, out _, out _);
            lean = Vector3.zero;
            if (stick == null)
            {
                stick = new GameObject("Stick").transform;
                stick.SetParent(transform, false);
                parts = BuildModels.Pogo(stick);
            }
            stick.gameObject.SetActive(true);
            foot = References.BodyCollider.transform.position + Vector3.down * (Builds.Feet + Reach * scale);
            BuildNet.Show(BuildNet.HasPogo, true);
            ToyPlayer.Vibrate(true, 0.6f, 0.06f);
            ToyPlayer.Vibrate(false, 0.6f, 0.06f);
        }

        private void Stop()
        {
            if (!Riding)
                return;
            Riding = held = false;
            BuildNet.Show(BuildNet.HasPogo, false);
            if (stick != null)
                stick.gameObject.SetActive(false);
            DesktopHands.Release(true);
            DesktopHands.Release(false);
            if (References.Player != null)
                References.Player.UnsetGravityOverride(this);
        }

        private void FixedUpdate()
        {
            if (!Riding || !ToyPlayer.Ready)
                return;
            float scale = ToyPlayer.Scale, delta = Time.fixedDeltaTime, rest = Builds.Feet + Reach * scale;
            Vector3 center = References.BodyCollider.transform.position;
            bool ground = Physics.Raycast(center, Vector3.down, out RaycastHit hit, rest + 6f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            Vector3 velocity = References.Rigidbody.linearVelocity / scale;
            bool was = motion.Down, left = motion.Step(ref velocity, ground ? (hit.distance - rest) / scale : float.PositiveInfinity, lean, -Physics.gravity.y, Top, delta);
            if (motion.Down && !was)
                References.Player.SetGravityOverride(this, _ => { });
            else if (was && !motion.Down)
                References.Player.UnsetGravityOverride(this);
            References.Rigidbody.linearVelocity = velocity * scale;

            foot = center + Vector3.down * Mathf.Min(rest, ground ? hit.distance : rest) - lean * (0.18f * scale);
            if (!left)
                return;
            ToyWorld.Play("buildersboing", foot, 0.45f + 0.4f * motion.Quality, 0.8f + 0.5f * motion.Quality);
            ToyPlayer.Vibrate(true, 0.5f + 2f * motion.Quality, 0.07f);
            ToyPlayer.Vibrate(false, 0.5f + 2f * motion.Quality, 0.07f);
            ToyWorld.Puff(foot, Vector3.up * (0.3f * scale), new Color(0.75f, 0.72f, 0.66f, 0.35f), 0.2f * scale, 0.5f);
        }

        private void LateUpdate()
        {
            if (!Riding || !ToyPlayer.Ready)
                return;
            ToyPlayer.Hand(true, out Vector3 left, out _);
            ToyPlayer.Hand(false, out Vector3 right, out _);
            float scale = ToyPlayer.Scale;
            Vector3 center = References.BodyCollider.transform.position;
            // Follows the body between two physics steps
            BuildModels.PosePogo(parts, left, right, new Vector3(center.x - lean.x * 0.18f * scale, foot.y, center.z - lean.z * 0.18f * scale), scale);
        }
    }
}
