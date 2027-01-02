/*
 * ii's Stupid Menu  Modules/Classes/Movement/MouseHands.cs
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
using iiMenu.Modules.Classes.Toys;
using GorillaLocomotion;
using iiMenu.Core;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Modules.Categories;
using iiMenu.Patches.Locomotion;
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Modules.Classes.Movement
{
    /// <summary>Lets the mouse lead one hand during Walk Simulator and WASD Fly. The hand is given to the game the way a controller is, so its own hand physics move you.</summary>
    public static class MouseHands
    {
        private class Hand
        {
            public bool left;
            public readonly CursorArm arm = new CursorArm();
            public Quaternion rotation, fromRotation, restRotation;
            public Vector3 normal, restPosition, writtenPosition;
            public bool solid, wasValid;
            public int freedFrame;
        }

        private const float ScrollStep = 0.05f, TurnPerPixel = 0.25f, RollPerNotch = 15f;

        public static bool enabled;

        private static readonly Hand[] hands = { new Hand { left = true }, new Hand() };
        private static Hand active;
        private static float reach = 0.7f;
        private static Vector2 cursor, shift;
        private static Quaternion cameraTurn, twist;
        private static Vector3 cameraPlace;
        private static int takenFrame, updatedFrame;
        private static bool pushed, wasInRoom;

        public static bool Holding => active != null;

        /// <summary>The hand has touched something since it was taken, so the game's hand physics are moving you.</summary>
        public static bool Pushing => active != null && (pushed |= active.solid && State(active).wasColliding);

        private static Transform Look => References.Player.GetControllerTransform(false).parent;

        private static GTPlayer.HandState State(Hand hand) => hand.left ? References.Player.LeftHand : References.Player.RightHand;

        public static void Update(bool usable = true)
        {
            if (!enabled || !ToyPlayer.Ready)
                return;

            if (DesktopHands.InVR || wasInRoom != Networking.InRoom)
            {
                wasInRoom = Networking.InRoom;
                Stop();
                return;
            }

            if (updatedFrame == Time.frameCount)
            {
                foreach (Hand hand in hands)
                    if (hand.arm.phase != CursorArm.Phase.Idle)
                        Write(hand);
                return;
            }
            updatedFrame = Time.frameCount;

            Mouse mouse = Mouse.current;
            usable = usable && mouse != null && TPC != null && Application.isFocused && !Taken();

            if (active != null && !(usable && Button(mouse, active).isPressed))
                LetGo();

            if (usable)
                foreach (Hand hand in hands)
                    if (Button(mouse, hand).wasPressedThisFrame && !DesktopHands.Held(hand.left) && !OverSomething(mouse))
                    {
                        LetGo();
                        Take(mouse, hand);
                        break;
                    }

            float delta = CursorArm.Delta(Time.deltaTime);
            foreach (Hand hand in hands)
            {
                if (hand.arm.phase == CursorArm.Phase.Idle)
                    continue;

                if (hand == active)
                    Follow(mouse, hand, delta);
                else
                    Return(hand, delta);

                Write(hand);
            }
        }

        public static void Stop()
        {
            active = null;
            foreach (Hand hand in hands)
            {
                if (hand.arm.phase == CursorArm.Phase.Idle)
                    continue;
                hand.arm.phase = CursorArm.Phase.Idle;
                SetSolid(hand, false);
                if (References.Player != null)
                    ToyPlayer.HandTransform(hand.left).SetLocalPositionAndRotation(hand.restPosition, hand.restRotation);
            }
        }

        private static ButtonControl Button(Mouse mouse, Hand hand) => hand.left ? mouse.leftButton : mouse.rightButton;

        /// <summary>Something else uses the mouse or the hands right now.</summary>
        private static bool Taken() =>
            menu != null || Frontend.Keyboard.inTextInput || Casting.Active || Casting.Typing ||
            GunLibrary.GunSpawned || GunLibrary.lastGunSpawned || SourceMovementPatch.enabled || MechRig.Enabled ||
            VbGame.On || FortEmoteWheel.open || GUIUtility.hotControl != 0 ||
            active != null && (ToyPanel.clickedFrame >= takenFrame || DesktopHands.Held(active.left));

        private static bool OverSomething(Mouse mouse)
        {
            if (Cursor.lockState == CursorLockMode.Locked)
                return false;

            Vector2 position = mouse.position.ReadValue();
            if (position.x < 0f || position.y < 0f || position.x > Screen.width || position.y > Screen.height)
                return true;

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return true;

            return Manager.GetIndex("PC Button Click").enabled &&
                Physics.Raycast(TPC.ScreenPointToRay(position), out RaycastHit hit, 512f, NoInvisLayerMask()) &&
                hit.collider.gameObject.layer == LayerMask.NameToLayer("GorillaInteractable");
        }

        private static void Take(Mouse mouse, Hand hand)
        {
            Transform controller = ToyPlayer.HandTransform(hand.left);
            if (hand.arm.phase == CursorArm.Phase.Idle)
            {
                controller.GetLocalPositionAndRotation(out hand.restPosition, out hand.restRotation);
                hand.arm.Take(Offset(hand));
                hand.rotation = controller.rotation;
            }
            else
                hand.arm.Take(hand.arm.offset);

            hand.normal = ToyPlayer.Camera.up;
            active = hand;
            pushed = false;
            takenFrame = Time.frameCount;
            twist = Quaternion.identity;
            shift = Vector2.zero;
            cursor = Cursor.lockState == CursorLockMode.Locked ? new Vector2(Screen.width, Screen.height) * 0.5f : mouse.position.ReadValue();

            // The camera trails behind your head, and a hand that followed that would push you further by itself
            Quaternion back = Quaternion.Inverse(Look.rotation);
            cameraPlace = back * (TPC.transform.position - ToyPlayer.Head) / ToyPlayer.Scale;
            cameraTurn = back * TPC.transform.rotation;
        }

        private static void LetGo()
        {
            if (active == null)
                return;
            SetSolid(active, false);
            active.arm.LetGo();
            active.fromRotation = active.rotation;
            active.freedFrame = Time.frameCount;
            active = null;
        }

        private static void Follow(Mouse mouse, Hand hand, float delta)
        {
            Vector2 position = mouse.position.ReadValue();
            Vector2 moved = mouse.delta.ReadValue();
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            bool turning = UnityInput.GetKey(Categories.Settings.pcBindings[Categories.Settings.ControllerBinding.RotateHand]);
            // C and the wheel zoom the first person camera
            float wheel = UnityInput.GetKey(Key.C) ? 0f : mouse.scroll.ReadValue().y;
            float notches = Mathf.Abs(wheel) >= 10f ? wheel / 120f : wheel;

            Quaternion view = Look.rotation * cameraTurn;
            if (turning)
            {
                twist = Quaternion.Euler(-moved.y * TurnPerPixel, moved.x * TurnPerPixel, -notches * RollPerNotch) * twist;
                shift = position - cursor;
            }
            else
            {
                cursor = locked
                    ? Vector2.Min(Vector2.Max(cursor + moved, Vector2.zero), new Vector2(Screen.width, Screen.height))
                    : position - shift;

                float before = reach;
                reach = Mathf.Clamp(reach + notches * ScrollStep, CursorArm.Shortest, Mathf.Min(CursorArm.Longest, References.Player.maxArmLength));
                hand.arm.Extend(reach - before);
            }

            Vector3 head = ToyPlayer.Head;
            float scale = ToyPlayer.Scale;
            Vector3 origin = Look.rotation * cameraPlace;
            Vector3 direction = view * (Quaternion.Inverse(TPC.transform.rotation) * TPC.ScreenPointToRay(cursor).direction);

            float from = CursorArm.Nearest(origin, direction);
            float surface = Physics.SphereCast(head + (origin + direction * from) * scale, References.Player.minimumRaycastDistance * scale, direction, out RaycastHit hit, CursorArm.Longest * 2f * scale, References.Player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore)
                ? from + hit.distance / scale
                : float.PositiveInfinity;

            GTPlayer.HandState state = State(hand);
            bool touching = hand.solid && state.wasColliding;
            hand.arm.Follow(origin, direction, reach, surface, touching, (state.lastPosition - head) / scale, state.lastHitInfo.normal, delta);

            Vector3 normal = touching ? state.lastHitInfo.normal : view * Vector3.up;
            hand.normal = Vector3.Slerp(hand.normal, normal, 1f - Mathf.Exp(-15f * delta));
            Vector3 forward = Vector3.ProjectOnPlane(Mathf.Abs(Vector3.Dot(hand.normal, direction)) > 0.9f ? view * Vector3.up : direction, hand.normal).normalized;
            Vector3 right = Vector3.Cross(hand.normal, forward);
            if (forward != Vector3.zero)
                hand.rotation = Quaternion.Slerp(hand.rotation, view * twist * Quaternion.Inverse(view) * Quaternion.LookRotation(forward, hand.left ? right : -right), 1f - Mathf.Exp(-20f * delta));

            if (hand.arm.phase != CursorArm.Phase.Holding)
                return;

            SetSolid(hand, true);
            ControllerInputPoller poller = References.InputPoller;
            if (hand.left)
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

        private static void Return(Hand hand, float delta)
        {
            // The frame it is let go in it stays still, so the game does not take the way back for a push
            if (hand.freedFrame == Time.frameCount)
                return;

            Transform controller = ToyPlayer.HandTransform(hand.left);
            if (controller.localPosition == hand.writtenPosition)
                controller.SetLocalPositionAndRotation(hand.restPosition, hand.restRotation);

            hand.arm.Return(Offset(hand), delta);
            hand.rotation = Quaternion.Slerp(hand.fromRotation, controller.rotation, hand.arm.blend);
        }

        private static Vector3 Offset(Hand hand)
        {
            Transform controller = ToyPlayer.HandTransform(hand.left);
            return (controller.position - ToyPlayer.Head) / ToyPlayer.Scale + controller.rotation * State(hand).handOffset;
        }

        private static void Write(Hand hand)
        {
            Transform controller = ToyPlayer.HandTransform(hand.left);
            controller.SetPositionAndRotation(ToyPlayer.Head + (hand.arm.offset - hand.rotation * State(hand).handOffset) * ToyPlayer.Scale, hand.rotation);
            hand.writtenPosition = controller.localPosition;
        }

        /// <summary>The game only lets a hand push when its controller is there, which it never is on desktop.</summary>
        private static void SetSolid(Hand hand, bool solid)
        {
            ConnectedControllerHandler handler = ManagerRegistry.ConnectedControllerHandler;
            if (hand.solid == solid || handler == null)
                return;

            hand.solid = solid;
            if (solid)
                hand.wasValid = hand.left ? handler.overrideLeftEnable : handler.overrideRightEnable;

            bool valid = solid || hand.wasValid;
            if (hand.left)
                handler.overrideLeftEnable = valid;
            else
                handler.overrideRightEnable = valid;
            handler.UpdateControllerStates();
        }
    }
}
