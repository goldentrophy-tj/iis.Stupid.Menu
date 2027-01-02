/*
 * ii's Stupid Menu  Modules/Classes/Movement/BranchHands.cs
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
using iiMenu.Modules.Classes.Builders;
using iiMenu.Modules.Classes.Toys;
using GorillaLocomotion;
using HarmonyLib;
using iiMenu.Core;
using iiMenu.Libraries.Controls;
using UnityEngine;

namespace iiMenu.Modules.Classes.Movement
{
    /// <summary>Lets a BranchClimber hold your hands for Auto Branch and gives them back afterwards.</summary>
    [HarmonyPatch(typeof(GTPlayer), nameof(GTPlayer.LateUpdate))]
    public static class BranchHands
    {
        private const float ReturnTime = 0.3f;

        private static readonly Vector3[] at = new Vector3[2], restAt = new Vector3[2], lastAt = new Vector3[2];
        private static readonly Quaternion[] turn = new Quaternion[2], restTurn = new Quaternion[2], lastTurn = new Quaternion[2];
        private static BranchClimber climber;
        private static GTPlayer owner;
        private static Vector3 lastHead;
        private static float lastScale, returning;
        private static bool climbing, writing, forced, wasLeft, wasRight;

        public static void Run(bool hold)
        {
            writing = false;
            GTPlayer player = References.Player;
            if (!ToyPlayer.Ready || player != owner && owner != null)
            {
                Stop();
                return;
            }

            hold &= !player.isClimbing && !player.InWater && !player.disableMovement && !player.LeftHandRef.isHolding && !player.RightHandRef.isHolding && !HumanRig.HoldsHands && !LucyGhost.Floating && !WallRun.Running && !Builds.Riding;
            if (!hold && !climbing && returning <= 0f)
                return;

            Transform head = References.HeadCollider.transform;
            if (hold)
            {
                if (climbing && ((head.position - lastHead).sqrMagnitude > 4f * player.scale * player.scale || !Mathf.Approximately(player.scale, lastScale)))
                    climbing = false;
                if (!climbing)
                    Begin(player, head);
                Step(player, head);
            }
            else
            {
                if (climbing)
                    returning = ReturnTime;
                climbing = false;
                GiveBack(head);
            }
            (lastHead, lastScale, owner) = (head.position, player.scale, player);
        }

        public static void Stop()
        {
            climbing = writing = false;
            returning = 0f;
            owner = null;
            Force(false);
        }

        private static void Begin(GTPlayer player, Transform head)
        {
            climber ??= new BranchClimber(player.locomotionEnabledLayers.value, player.LeftHandRef.handRotOffset, Holdable, (uint)System.Environment.TickCount);
            bool fresh = returning <= 0f && !forced;
            for (int i = 0; i < 2; i++)
            {
                Transform hand = ToyPlayer.HandTransform(i == 0);
                if (fresh)
                    (restAt[i], restTurn[i]) = Local(head, hand.position, hand.rotation);
                (at[i], turn[i]) = fresh || lastScale != player.scale ? (hand.position, hand.rotation) : World(head, lastAt[i], lastTurn[i]);
            }
            returning = 0f;
            climbing = true;
            Force(true);
            climber.Begin(Now(player, head), at[0] + turn[0] * player.LeftHandRef.handOffset * player.scale, turn[0], at[1] + turn[1] * player.RightHandRef.handOffset * player.scale, turn[1]);
        }

        private static void Step(GTPlayer player, Transform head)
        {
            climber.Step(Now(player, head));
            for (int i = 0; i < 2; i++)
            {
                climber.Get(i == 0, out Vector3 position, out turn[i]);
                at[i] = position - turn[i] * (i == 0 ? player.LeftHandRef : player.RightHandRef).handOffset * player.scale;
                (lastAt[i], lastTurn[i]) = Local(head, at[i], turn[i]);
            }
            Write();
        }

        private static void GiveBack(Transform head)
        {
            returning -= Time.deltaTime;
            if (returning <= 0f)
            {
                Force(false);
                return;
            }
            float real = Mathf.SmoothStep(1f, 0f, returning / ReturnTime);
            for (int i = 0; i < 2; i++)
            {
                Transform hand = ToyPlayer.HandTransform(i == 0);
                // Without a headset nothing moves the hands while they count as tracked, so the way back is the pose from before
                (Vector3 position, Quaternion rotation) = DesktopHands.InVR ? (hand.position, hand.rotation) : World(head, restAt[i], restTurn[i]);
                (Vector3 fromAt, Quaternion fromTurn) = World(head, lastAt[i], lastTurn[i]);
                (at[i], turn[i]) = (Vector3.Lerp(fromAt, position, real), Quaternion.Slerp(fromTurn, rotation, real));
            }
            Write();
        }

        private static BranchClimber.Body Now(GTPlayer player, Transform head) => new BranchClimber.Body
        {
            head = head.position,
            view = head.rotation,
            velocity = References.Rigidbody.linearVelocity,
            gravity = Physics.gravity * player.scale,
            left = player.GetHandFollower(true).position,
            right = player.GetHandFollower(false).position,
            leftTouching = player.LeftHandRef.wasColliding,
            rightTouching = player.RightHandRef.wasColliding,
            steer = Controllers.leftJoystick,
            scale = player.scale,
            maxSpeed = player.maxJumpSpeed * player.scale,
            multiplier = player.jumpMultiplier,
            ahead = Time.time - Time.fixedTime,
            delta = Mathf.Max(Time.deltaTime, 0.001f)
        };

        private static bool Holdable(RaycastHit hit)
        {
            if (!hit.collider.TryGetComponent(out GorillaSurfaceOverride surface))
                return true;
            if (surface.slidePercentageOverride >= 0f)
                return surface.slidePercentageOverride < 0.1f;
            var materials = owner != null ? owner.materialData : References.Player.materialData;
            return surface.overrideIndex < 0 || surface.overrideIndex >= materials.Count || !materials[surface.overrideIndex].overrideSlidePercent || materials[surface.overrideIndex].slidePercent < 0.1f;
        }

        // The game ignores hands it can't track, which is every hand without a headset
        private static void Force(bool on)
        {
            ConnectedControllerHandler handler = ManagerRegistry.ConnectedControllerHandler;
            if (on == forced || handler == null)
            {
                forced &= handler != null;
                return;
            }
            if (on)
                (wasLeft, wasRight) = (handler.overrideLeftEnable, handler.overrideRightEnable);
            (handler.overrideLeftEnable, handler.overrideRightEnable) = on ? (true, true) : (wasLeft, wasRight);
            handler.UpdateControllerStates();
            forced = on;
        }

        private static void Write()
        {
            writing = true;
            for (int i = 0; i < 2; i++)
                ToyPlayer.HandTransform(i == 0).SetPositionAndRotation(at[i], turn[i]);
        }

        // Long arms and other hand mods run after this one, and would pull a hand off what it holds
        [HarmonyPriority(Priority.Last)]
        private static void Prefix()
        {
            if (!writing)
                return;
            Write();
            writing = false;
        }

        private static (Vector3, Quaternion) Local(Transform head, Vector3 position, Quaternion rotation)
        {
            Quaternion back = Quaternion.Inverse(Quaternion.Euler(0f, head.eulerAngles.y, 0f));
            return (back * (position - head.position) / References.Player.scale, back * rotation);
        }

        private static (Vector3, Quaternion) World(Transform head, Vector3 position, Quaternion rotation)
        {
            Quaternion yaw = Quaternion.Euler(0f, head.eulerAngles.y, 0f);
            return (head.position + yaw * position * References.Player.scale, yaw * rotation);
        }
    }
}
