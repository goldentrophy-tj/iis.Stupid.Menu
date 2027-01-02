/*
 * ii's Stupid Menu  Modules/Classes/Hands/TwoMice.cs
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

using iiMenu.Modules.Classes.Body;
using iiMenu.Modules.Classes.Fortnite;
using iiMenu.Modules.Classes.Minecraft;
using iiMenu.Modules.Classes.Movement;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Interface;
using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace iiMenu.Modules.Classes.Hands
{
    /// <summary>An arm that one mouse moves over a flat plane, like the mouse itself. Measured from the head and turned with it, before the player's scale.</summary>
    public struct MouseArm
    {
        public const float Lifted = -0.35f, Lowest = -0.95f, Nearest = 0.12f, Furthest = 0.85f;
        // How deep the hand pushes into the floor while walking and while jumping
        public const float Press = 0.06f, Jump = 0.4f;
        private const float DownSpeed = 2.5f, JumpSpeed = 5f;

        public Vector3 at;
        private float height;

        public void Begin(Vector3 from)
        {
            at = from;
            height = 0f;
        }

        /// <param name="floor">How high the floor under the hand is.</param>
        public void Step(Vector2 moved, float wheel, bool down, bool jump, float floor, bool left, float delta)
        {
            Vector2 flat = new Vector2(at.x, at.z) + Vector2.ClampMagnitude(moved, CursorArm.MaxSpeed * delta);
            // Arms don't cross, and the hand stays off the body
            flat.x = left ? Mathf.Min(flat.x, 0.05f) : Mathf.Max(flat.x, -0.05f);
            if (flat.magnitude < Nearest)
                flat = flat == Vector2.zero ? new Vector2(left ? -Nearest : Nearest, 0f) : flat.normalized * Nearest;
            flat = Vector2.ClampMagnitude(flat, Furthest);

            height = Mathf.Clamp(height + wheel * 0.06f, -0.4f, 0.8f);
            float target = down || jump ? Mathf.Max(Mathf.Min(floor - (jump ? Jump : Press), Lifted), Lowest) : Lifted + height;
            if (!down && !jump)
                target = Mathf.Max(target, floor + 0.05f);
            float y = Mathf.MoveTowards(at.y, target, (jump ? JumpSpeed : target < at.y ? DownSpeed : CursorArm.MaxSpeed * 0.5f) * delta);
            at = Vector3.MoveTowards(at, Vector3.ClampMagnitude(new Vector3(flat.x, y, flat.y), 1f), CursorArm.MaxSpeed * delta);
        }
    }

    public static class TwoMice
    {
        private const float MetersPerCount = 0.0008f, DegreesPerCount = 0.12f;

        public static bool Swap;
        public static float Speed = 1f;

        private static readonly MouseArm[] arms = new MouseArm[2];
        private static readonly IntPtr[] mice = new IntPtr[2];
        private static readonly Vector3[] restAt = new Vector3[2];
        private static readonly Quaternion[] restTurn = new Quaternion[2];
        private static bool running, locked;
        private static int told;
        private static float pitch;

        public static void Enable()
        {
            mice[0] = mice[1] = IntPtr.Zero;
            told = 0;
            if (DesktopHands.InVR)
            {
                Notifications.SendFormat("red", "ERROR", "Two Mouse Arms is for playing without a headset.");
                return;
            }
            ToyPlayer.TurnOff("Walk Simulator");
            ToyPlayer.TurnOff("WASD Fly");
            if (!RawMice.Open())
                Notifications.SendFormat("red", "ERROR", "Windows did not let the menu read your mice one by one.");
        }

        public static void Disable()
        {
            Stop();
            RawMice.Close();
        }

        private static void Stop()
        {
            Free();
            if (!running)
                return;
            running = false;
            for (int i = 0; i < 2; i++)
            {
                HandPoses.Force(i == 0, false);
                if (References.Player != null)
                    ToyPlayer.HandTransform(i == 0).SetLocalPositionAndRotation(restAt[i], restTurn[i]);
            }
            if (References.Player != null)
                References.Player.GetControllerTransform(false).parent.rotation = Quaternion.identity;
        }

        private static void Free()
        {
            if (!locked)
                return;
            locked = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private static bool Busy => !Application.isFocused || Frontend.Settings.menu != null || Frontend.Keyboard.inTextInput || GUIUtility.hotControl != 0 ||
            UnityInput.GetKey(Key.LeftAlt) || Libraries.Core.Casting.Active || MechRig.Enabled || VbGame.On || FortEmoteWheel.open;

        public static void Update()
        {
            if (!RawMice.Opened)
                return;
            RawMice.Poll();
            if (DesktopHands.InVR || !ToyPlayer.Ready)
            {
                Stop();
                return;
            }
            Choose();
            if (mice[0] == IntPtr.Zero)
                return;
            if (!running)
                Begin();

            bool busy = Busy;
            if (busy)
                Free();
            else if (!locked)
            {
                locked = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            if (!busy)
                Look();
            bool jump = !busy && UnityInput.GetKey(Key.Space);
            for (int i = 0; i < 2; i++)
                Move(i, busy, jump);
        }

        // The first two mice that click. One in your left hand first, so nobody has to know which is which.
        private static void Choose()
        {
            if (told == 0)
            {
                told = 1;
                Notifications.SendFormat("purple", "MICE", "Click with the mouse in your <color=green>left</color> hand, then with the one in your <color=green>right</color> hand.", 8000);
            }
            if (mice[1] != IntPtr.Zero || Frontend.Settings.menu != null || !Application.isFocused)
                return;
            foreach (RawMice.Pointer mouse in RawMice.Pointers)
            {
                if (!mouse.leftPressed || mouse.device == IntPtr.Zero || mouse.device == mice[0])
                    continue;
                int side = mice[0] == IntPtr.Zero ? 0 : 1;
                mice[side] = mouse.device;
                Notifications.SendFormat("purple", "MICE", side == 0 ? "This mouse is your left arm. Now click with the other one." : "Hold <color=green>left click</color> to put a hand down, pull the mouse back, let go and push it forward again.", 6000);
                return;
            }
        }

        private static void Begin()
        {
            running = true;
            pitch = 0f;
            for (int i = 0; i < 2; i++)
            {
                ToyPlayer.HandTransform(i == 0).GetLocalPositionAndRotation(out restAt[i], out restTurn[i]);
                arms[i].Begin(new Vector3(i == 0 ? -0.25f : 0.25f, MouseArm.Lifted, 0.35f));
                HandPoses.Force(i == 0, true);
            }
        }

        private static RawMice.Pointer Mouse(int arm)
        {
            foreach (RawMice.Pointer mouse in RawMice.Pointers)
                if (mouse.device == mice[Swap ? 1 - arm : arm])
                    return mouse;
            return null;
        }

        private static void Look()
        {
            Transform body = References.Player.GetControllerTransform(false).parent;
            Vector2 turn = Vector2.zero;
            foreach (RawMice.Pointer mouse in RawMice.Pointers)
                if (mouse.middle)
                    turn += mouse.moved * DegreesPerCount;
            float keys = 120f * Time.deltaTime;
            if (UnityInput.GetKey(Key.LeftArrow) || UnityInput.GetKey(Key.A)) turn.x -= keys;
            if (UnityInput.GetKey(Key.RightArrow) || UnityInput.GetKey(Key.D)) turn.x += keys;
            if (UnityInput.GetKey(Key.UpArrow) || UnityInput.GetKey(Key.W)) turn.y += keys;
            if (UnityInput.GetKey(Key.DownArrow) || UnityInput.GetKey(Key.S)) turn.y -= keys;
            pitch = Mathf.Clamp(pitch - turn.y, -80f, 80f);
            // The game turns around the hand that holds on to something, so turning does not push you
            if (turn.x != 0f)
                References.Player.Turn(turn.x);
            Vector3 head = ToyPlayer.Head;
            body.rotation = Quaternion.Euler(pitch, body.eulerAngles.y, 0f);
            References.LocalRig.head.rigTarget.transform.rotation = References.HeadCollider.transform.rotation;
            References.Player.transform.position += head - ToyPlayer.Head;
        }

        private static void Move(int arm, bool busy, bool jump)
        {
            bool left = arm == 0;
            float scale = ToyPlayer.Scale;
            Vector3 head = ToyPlayer.Head;
            Quaternion yaw = Quaternion.Euler(0f, References.Player.GetControllerTransform(false).parent.eulerAngles.y, 0f);

            RawMice.Pointer mouse = busy ? null : Mouse(arm);
            bool looking = mouse != null && mouse.middle;
            Vector3 over = head + yaw * new Vector3(arms[arm].at.x, 0f, arms[arm].at.z) * scale;
            float floor = Physics.SphereCast(over, References.Player.minimumRaycastDistance * scale, Vector3.down, out RaycastHit ground, 2f * scale, References.Player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore)
                ? -ground.distance / scale
                : float.NegativeInfinity;
            arms[arm].Step(mouse == null || looking ? Vector2.zero : mouse.moved * (MetersPerCount * Speed), mouse == null ? 0f : mouse.wheel, mouse != null && mouse.left, jump, floor, left, CursorArm.Delta(Time.deltaTime));

            Transform hand = ToyPlayer.HandTransform(left);
            var state = left ? References.Player.LeftHand : References.Player.RightHand;
            Quaternion turn = Quaternion.LookRotation(yaw * Vector3.forward, yaw * (left ? Vector3.right : Vector3.left));
            hand.SetPositionAndRotation(head + yaw * arms[arm].at * scale - turn * state.handOffset * scale, turn);

            if (mouse == null || !mouse.right)
                return;
            ControllerInputPoller poller = References.InputPoller;
            if (left)
            {
                poller.leftControllerGripFloat = 1f;
                poller.leftGrab = true;
                poller.leftGrabRelease = false;
            }
            else
            {
                poller.rightControllerGripFloat = 1f;
                poller.rightGrab = true;
                poller.rightGrabRelease = false;
            }
        }
    }
}
