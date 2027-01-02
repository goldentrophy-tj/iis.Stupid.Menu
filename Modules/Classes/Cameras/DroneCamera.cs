/*
 * ii's Stupid Menu  Modules/Classes/Camera/DroneCamera.cs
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

using iiMenu.Core;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;

namespace iiMenu.Modules.Classes.Cameras
{
    /// <summary>A camera that flies like a small FPV drone: it leans to move and keeps gliding when you let go.</summary>
    public static class DroneCamera
    {
        public static int speed = 10;
        public static int cameraTilt = 15;
        public static bool vrSticks;

        private const float Lean = 35f;
        private const float Drag = 1.1f;
        private const float Radius = 0.12f;
        private const float Skin = 0.02f;

        public struct Input
        {
            public Vector2 move;
            public float climb, turn, tilt;
            public bool boost;
        }

        public struct State
        {
            public Vector3 velocity;
            public float yaw, pitch, roll, bank, turning;
        }

        private static State state;
        private static bool flying;

        internal sealed class TurnLock : ISnapTurnOverride
        {
            public bool TurnOverrideActive() => true;
        }
        private static readonly TurnLock turnLock = new TurnLock();
        private static GorillaSnapTurn lockedTurn;

        public static void Fly(ref Vector3 position, ref Quaternion rotation)
        {
            if (!flying)
            {
                flying = true;
                state = new State { yaw = rotation.eulerAngles.y };
            }

            LockTurning(vrSticks);

            float time = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Input input = Read();
            Step(ref state, input, speed, time);
            position = Slide(position, ref state.velocity, time);
            rotation = Quaternion.Euler(0f, state.yaw, 0f) * Quaternion.Euler(state.pitch, 0f, state.roll + state.bank) * Quaternion.Euler(-cameraTilt, 0f, 0f);
        }

        /// <summary>Stops the drone and gives the joysticks back to the game.</summary>
        public static void Land()
        {
            if (!flying) return;
            flying = false;
            LockTurning(false);
        }

        public static void Stop() => state.velocity = Vector3.zero;

        // The game would turn you around with the same joystick
        private static void LockTurning(bool locked)
        {
            GorillaSnapTurn wanted = locked ? GorillaSnapTurn.CachedSnapTurnRef : null;
            if (lockedTurn == wanted) return;
            if (lockedTurn != null) lockedTurn.UnsetTurningOverride(turnLock);
            if (wanted != null) wanted.SetTurningOverride(turnLock);
            lockedTurn = wanted;
        }

        private static Input Read()
        {
            Input input = new Input();
            if (!Casting.KeysTaken)
            {
                input.move = new Vector2(Axis(Key.A, Key.D), Axis(Key.S, Key.W));
                input.climb = Axis(Key.LeftCtrl, Key.Space);
                input.turn = Axis(Key.LeftArrow, Key.RightArrow);
                input.boost = UnityInput.GetKey(Key.LeftShift);
            }

            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                Sticks(ref input, pad.leftStick.ReadValue(), pad.rightStick.ReadValue());
                input.boost |= pad.leftStickButton.isPressed;
            }

            if (vrSticks)
            {
                Sticks(ref input, Controllers.leftJoystick, Controllers.rightJoystick);
                input.boost |= Controllers.leftJoystickClick;
            }

            input.move = Vector2.ClampMagnitude(input.move, 1f);
            input.climb = Mathf.Clamp(input.climb, -1f, 1f);
            input.turn = Mathf.Clamp(input.turn, -1f, 1f);
            return input;
        }

        private static float Axis(Key less, Key more) => (UnityInput.GetKey(more) ? 1f : 0f) - (UnityInput.GetKey(less) ? 1f : 0f);

        // Left stick climbs and turns, right stick leans, like a drone remote
        private static void Sticks(ref Input input, Vector2 left, Vector2 right)
        {
            input.move += new Vector2(Curve(right.x), Curve(right.y));
            input.climb += Curve(left.y);
            input.turn += Curve(left.x);
        }

        private static float Curve(float value)
        {
            float amount = Mathf.InverseLerp(0.1f, 1f, Mathf.Abs(value));
            return Mathf.Sign(value) * Mathf.Lerp(amount, amount * amount * amount, 0.4f);
        }

        public static void Step(ref State state, Input input, float speed, float time)
        {
            float top = speed * (input.boost ? 1.8f : 1f);
            float lean = 1f - Mathf.Exp(-6f * time);

            state.turning = Mathf.Lerp(state.turning, input.turn * 130f, 1f - Mathf.Exp(-8f * time));
            state.yaw = Mathf.Repeat(state.yaw + state.turning * time, 360f);
            state.pitch = Mathf.Lerp(state.pitch, input.move.y * Lean, lean);
            state.roll = Mathf.Lerp(state.roll, -input.move.x * Lean, lean);

            float heading = state.yaw * Mathf.Deg2Rad;
            Vector3 forward = new Vector3(Mathf.Sin(heading), 0f, Mathf.Cos(heading));
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);

            float ahead = Mathf.Max(0f, Vector3.Dot(state.velocity, forward));
            state.bank = Mathf.Lerp(state.bank, -state.turning / 130f * Mathf.Clamp01(ahead / Mathf.Max(1f, speed)) * 25f, lean);

            float full = Mathf.Tan(Lean * Mathf.Deg2Rad);
            Vector3 push = forward * (Mathf.Tan(state.pitch * Mathf.Deg2Rad) / full) - right * (Mathf.Tan(state.roll * Mathf.Deg2Rad) / full);
            Vector3 flat = new Vector3(state.velocity.x, 0f, state.velocity.z);
            flat = Vector3.Lerp(flat, push * top, 1f - Mathf.Exp(-Drag * time));
            float height = Mathf.Lerp(state.velocity.y, input.climb * top * 0.6f, 1f - Mathf.Exp(-2.5f * time));
            state.velocity = new Vector3(flat.x, height, flat.z);
        }

        private static Vector3 Slide(Vector3 position, ref Vector3 velocity, float time)
        {
            float radius = Radius * References.Player.scale;
            Vector3 left = velocity * time;

            for (int i = 0; i < 3; i++)
            {
                float distance = left.magnitude;
                if (distance < 0.00001f) break;

                Vector3 direction = left / distance;
                if (!Physics.SphereCast(position, radius, direction, out RaycastHit hit, distance + Skin, References.Player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore))
                    return position + left;

                float free = Mathf.Clamp(hit.distance - Skin, 0f, distance);
                position += direction * free;
                left = Vector3.ProjectOnPlane(direction * (distance - free), hit.normal);

                float into = Vector3.Dot(velocity, hit.normal);
                if (into < 0f) velocity -= hit.normal * (into * 1.3f);
            }

            return position;
        }
    }
}
