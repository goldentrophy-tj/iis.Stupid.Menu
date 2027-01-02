/*
 * ii's Stupid Menu  Modules/Classes/Hands/OneController.cs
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
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Interface;
using UnityEngine;

namespace iiMenu.Modules.Classes.Hands
{
    /// <summary>Where the hand without a controller goes. Everything is measured from the head, in the room you stand in.</summary>
    public sealed class HandCopy
    {
        /// <summary>A hand that has to catch up moves at least this fast, in m/s. It is slower than a walking step.</summary>
        public const float Slowest = 1f;

        private Vector3 middle, last, ahead;
        private float fastest;
        private bool started;

        public Vector3 Offset { get; private set; }
        /// <summary>No faster than your real hand was a moment ago.</summary>
        public float Limit => Mathf.Clamp(fastest, Slowest, CursorArm.MaxSpeed);

        public void Begin(Vector3 offset)
        {
            Offset = offset;
            started = false;
        }

        /// <param name="forward">Where the head looks, level with the floor.</param>
        /// <param name="step">Swings the opposite way, like the other arm of somebody who walks.</param>
        public void Step(Vector3 real, Vector3 forward, bool step, bool frozen, float delta)
        {
            if (!started)
            {
                started = true;
                (middle, last, ahead, fastest) = (real, real, forward, 0f);
            }
            if (delta <= 0f)
                return;

            // Turning your head must not swing the other arm around
            Vector3 turned = Vector3.Lerp(ahead, forward, 1f - Mathf.Exp(-3f * delta));
            if (turned.sqrMagnitude > 0.01f)
                ahead = turned.normalized;
            middle = Vector3.Lerp(middle, real, 1f - Mathf.Exp(-delta / 1.2f));
            fastest = Mathf.Max((real - last).magnitude / delta, fastest * Mathf.Exp(-6f * delta));
            last = real;
            if (frozen)
                return;

            Vector3 side = Side, target = real;
            if (step)
            {
                Vector3 away = real - middle;
                target = middle - away + side * (2f * Vector3.Dot(away, side));
            }
            target = Vector3.ClampMagnitude(Mirror(target, side), 1f);
            Offset = Vector3.MoveTowards(Offset, target, Limit * delta);
        }

        private Vector3 Side => new Vector3(ahead.z, 0f, -ahead.x);

        private static Vector3 Mirror(Vector3 of, Vector3 side) => of - side * (2f * Vector3.Dot(of, side));

        public Quaternion Mirror(Quaternion of)
        {
            Vector3 axis = -Mirror(new Vector3(of.x, of.y, of.z), Side);
            return new Quaternion(axis.x, axis.y, axis.z, of.w);
        }
    }

    public static class OneController
    {
        private const float HoldToSwap = 0.5f, Moved = 0.01f, Rest = 3f;
        public static readonly string[] Motions = { "Mirror", "Opposite Step" }, Hands = { "Automatic", "Left", "Right" }, Buttons = { "Joystick Click", "Primary", "Secondary", "None" };
        public static int Motion, Holding, Button;
        public static bool CopyGrip = true;

        private static readonly HandCopy copy = new HandCopy();
        private static readonly Vector3[] at = new Vector3[2], sampled = new Vector3[2];
        private static readonly Quaternion[] turn = new Quaternion[2];
        private static readonly float[] movedAt = new float[2];
        private static float sampleAt, pressedAt;
        private static bool running, left, swapped, catching, frozen, pressed, used;

        public static bool On { get; private set; }

        public static void Enable()
        {
            movedAt[0] = movedAt[1] = Time.unscaledTime;
            On = true;
            if (!DesktopHands.InVR)
                Notifications.SendFormat("red", "ERROR", "One Controller Play needs a headset. On PC use Mouse Hands.");
        }

        public static void Disable()
        {
            On = false;
            Stop();
        }

        private static void Stop()
        {
            if (!running)
                return;
            running = false;
            HandPoses.Force(true, false);
            HandPoses.Force(false, false);
        }

        // The hand that moved last is the one you hold. With two moving controllers there is nothing to make up.
        private static bool FindHeld(out bool isLeft)
        {
            isLeft = left;
            if (Holding > 0)
            {
                isLeft = Holding == 1;
                return true;
            }
            if (Time.unscaledTime >= sampleAt)
            {
                sampleAt = Time.unscaledTime + 0.25f;
                for (int i = 0; i < 2; i++)
                {
                    Vector3 now = i == 0 ? References.InputPoller.leftControllerPosition : References.InputPoller.rightControllerPosition;
                    if ((now - sampled[i]).sqrMagnitude > Moved * Moved)
                        movedAt[i] = Time.unscaledTime;
                    sampled[i] = now;
                }
            }
            bool leftMoves = Time.unscaledTime < movedAt[0] + Rest, rightMoves = Time.unscaledTime < movedAt[1] + Rest;
            if (leftMoves == rightMoves)
                return !leftMoves && running;
            isLeft = leftMoves;
            return true;
        }

        public static void Update()
        {
            ControllerInputPoller poller = References.InputPoller;
            if (!DesktopHands.InVR || !ToyPlayer.Ready || poller == null || ManagerRegistry.ConnectedControllerHandler == null || !FindHeld(out bool isLeft))
            {
                Stop();
                return;
            }

            Vector3 real = isLeft ? poller.leftControllerPosition : poller.rightControllerPosition;
            Quaternion realTurn = isLeft ? poller.leftControllerRotation : poller.rightControllerRotation;
            Transform room = ToyPlayer.HandTransform(isLeft).parent;
            if (real == Vector3.zero || room == null)
                return;

            Transform head = References.HeadCollider.transform;
            Vector3 eye = room.InverseTransformPoint(head.position), forward = room.InverseTransformDirection(head.forward);
            if (forward.x * forward.x + forward.z * forward.z < 0.04f)
                forward = room.InverseTransformDirection(head.up) * -Mathf.Sign(forward.y);
            forward.y = 0f;
            forward.Normalize();

            if (!running || isLeft != left)
            {
                running = true;
                left = isLeft;
                swapped = catching = frozen = pressed = false;
                // Starts where the game left that hand, so it is not thrown anywhere
                Transform other = ToyPlayer.HandTransform(!left);
                copy.Begin(other.localPosition - eye);
                turn[left ? 1 : 0] = other.localRotation;
                HandPoses.Force(true, true);
                HandPoses.Force(false, true);
            }

            int driven = left != swapped ? 0 : 1, made = 1 - driven;
            if (Pressed())
            {
                (driven, made) = (made, driven);
                copy.Begin(at[made] - eye);
            }

            float delta = CursorArm.Delta(Time.unscaledDeltaTime);
            copy.Step(real - eye, forward, Motion == 1, frozen, delta);
            if (catching)
            {
                // After a swap this hand is somewhere else than your real one, and goes there no faster than it could
                at[driven] = eye + Vector3.MoveTowards(at[driven] - eye, real - eye, copy.Limit * delta);
                turn[driven] = Quaternion.RotateTowards(turn[driven], realTurn, 720f * delta);
                catching = (at[driven] - real).sqrMagnitude > 0.000001f;
            }
            else
                (at[driven], turn[driven]) = (real, realTurn);
            at[made] = eye + copy.Offset;
            if (!frozen)
                turn[made] = Quaternion.RotateTowards(turn[made], copy.Mirror(realTurn), 720f * delta);
            Write(true);
            Write(false);

            // The joystick of a controller that is off can't turn you
            ConnectedControllerHandler handler = ManagerRegistry.ConnectedControllerHandler;
            var held = left ? handler.leftcontrollerList : handler.rightControllerList;
            if (handler.snapTurnController != null && handler.snapTurnController.controllers != held)
                handler.snapTurnController.controllers = held;
        }

        /// <summary>A short press freezes the made up hand, a long one swaps which hand you lead. True in the frame they swap.</summary>
        private static bool Pressed()
        {
            bool now = Frontend.Settings.menu == null && Button switch
            {
                0 => left ? Controllers.leftJoystickClick : Controllers.rightJoystickClick,
                1 => ToyPlayer.Primary(left),
                2 => ToyPlayer.Secondary(left),
                _ => false
            };
            bool swap = false;
            if (now && !pressed)
                (pressedAt, used) = (Time.unscaledTime, false);
            else if (now && !used && Time.unscaledTime > pressedAt + HoldToSwap)
            {
                used = swap = catching = true;
                swapped = !swapped;
                frozen = false;
                ToyPlayer.Vibrate(left, 2f, 0.15f);
            }
            else if (!now && pressed && !used && Frontend.Settings.menu == null)
            {
                frozen = !frozen;
                ToyPlayer.Vibrate(left, 1f, 0.06f);
            }
            pressed = now;
            return swap;
        }

        private static void Write(bool isLeft)
        {
            int side = isLeft ? 0 : 1;
            // Your real hand keeps the pose the game gave it, which can be newer or steadier than this one
            if (isLeft != left || swapped || catching)
                ToyPlayer.HandTransform(isLeft).SetLocalPositionAndRotation(at[side], turn[side]);
        }

        public static void Track(bool isLeft)
        {
            if (running)
                Write(isLeft);
        }

        public static void Read(ControllerInputPoller poller)
        {
            if (!running || !CopyGrip)
                return;
            if (left)
                (poller.rightControllerGripFloat, poller.rightControllerIndexFloat) = (poller.leftControllerGripFloat, poller.leftControllerIndexFloat);
            else
                (poller.leftControllerGripFloat, poller.leftControllerIndexFloat) = (poller.rightControllerGripFloat, poller.rightControllerIndexFloat);
        }
    }
}
