/*
 * ii's Stupid Menu  Libraries/Core/MovementDummy.cs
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

using GorillaLocomotion;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using System;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Libraries.Core
{
    /// <summary>
    /// A client sided second player that moves by the game's own hand locomotion rules.
    /// GTPlayer.LateUpdate is ported here without moving platforms, water, climbing or hoverboards.
    /// </summary>
    public class MovementDummy : MonoBehaviour
    {
        /// <summary>What drives a dummy for one frame: tracking space head position and hands relative to the head.</summary>
        public struct Pose
        {
            public Vector3 headLocal;
            public Quaternion rootRotation, headRotation;
            public Vector3 leftHand, rightHand;
            public Vector3 leftForward, rightForward;
        }

        private class Hand
        {
            public Vector3 last, position, slideNormal;
            public bool colliding, wasColliding, sliding, wasSliding;
            public float slip;
            public GorillaSurfaceOverride surface;
            public Transform visual;
        }

        public Vector3 HeadPosition => head.transform.position;

        public static MovementDummy instance;
        public Func<Pose> source = Mirror;

        private readonly Hand left = new Hand();
        private readonly Hand right = new Hand();
        private Rigidbody body;
        private SphereCollider head;
        private CapsuleCollider torso;
        private Transform headVisual, torsoVisual;
        private Material material;
        private Vector3 lastHead, lastOpenHead, lastPosition, averaged, slideVelocity, slideNormal, lastHeadLocal;
        private Vector3[] history;
        private int historyIndex;
        private float lastTime, nextReport;
        private bool didAJump, anyWasSliding;
        private Vector3 playerStart, start;

        private static Pose Mirror()
        {
            GTPlayer player = GTPlayer.Instance;
            Transform headTransform = player.headCollider.transform;

            return new Pose
            {
                headLocal = Quaternion.Inverse(player.transform.rotation) * (headTransform.position - player.transform.position),
                rootRotation = player.transform.rotation,
                headRotation = headTransform.rotation,
                leftHand = player.leftHand.GetCurrentHandPosition() - headTransform.position,
                rightHand = player.rightHand.GetCurrentHandPosition() - headTransform.position,
                leftForward = player.leftHand.controllerTransform.forward,
                rightForward = player.rightHand.controllerTransform.forward
            };
        }

        public static void Spawn()
        {
            Despawn();

            GTPlayer player = GTPlayer.Instance;
            int mask = player.locomotionEnabledLayers.value;
            int layer = -1;
            for (int pass = 0; pass < 2 && layer < 0; pass++)
                for (int candidate = 31; candidate >= 0; candidate--)
                    if ((mask & (1 << candidate)) == 0 && (pass == 1 || string.IsNullOrEmpty(LayerMask.LayerToName(candidate))))
                    {
                        layer = candidate;
                        break;
                    }

            GameObject root = new GameObject("iiMovementDummy") { layer = layer };
            root.transform.SetPositionAndRotation(player.transform.position + player.headCollider.transform.right * 1.5f, player.transform.rotation);
            instance = root.AddComponent<MovementDummy>();
            instance.Setup(player);
        }

        public static void Despawn()
        {
            if (instance == null)
                return;

            Object.Destroy(instance.material);
            Object.Destroy(instance.gameObject);
            instance = null;
        }

        private void Setup(GTPlayer player)
        {
            body = gameObject.AddComponent<Rigidbody>();
            Rigidbody real = player.playerRigidBody;
            body.mass = real.mass;
            body.linearDamping = real.linearDamping;
            body.maxLinearVelocity = real.maxLinearVelocity;
            body.collisionDetectionMode = real.collisionDetectionMode;
            body.constraints = real.constraints;
            body.useGravity = false;
            body.freezeRotation = true;

            head = Child("Head").AddComponent<SphereCollider>();
            head.radius = player.headCollider.radius;
            torso = Child("Body").AddComponent<CapsuleCollider>();
            torso.radius = player.bodyCollider.radius;
            torso.height = player.bodyCollider.height;

            Collider[] mine = player.GetComponentsInChildren<Collider>(true);
            Collider[] rigColliders = References.LocalRig != null ? References.LocalRig.GetComponentsInChildren<Collider>(true) : new Collider[0];
            foreach (Collider own in new Collider[] { head, torso })
                foreach (Collider other in mine.Concat(rigColliders))
                    if (other != null)
                        Physics.IgnoreCollision(own, other);

            material = new Material(GameObj.FindShader("GorillaTag/UberShader")) { color = References.LocalRig != null ? References.LocalRig.playerColor : Color.white };
            headVisual = Visual(PrimitiveType.Sphere, player.headCollider.radius * 2f);
            torsoVisual = Visual(PrimitiveType.Capsule, 0.3f);
            left.visual = Visual(PrimitiveType.Sphere, player.minimumRaycastDistance * 2f);
            right.visual = Visual(PrimitiveType.Sphere, player.minimumRaycastDistance * 2f);

            history = new Vector3[player.velocityHistorySize];

            Pose pose = source();
            lastHeadLocal = pose.headLocal;
            Vector3 headPosition = transform.position + transform.rotation * pose.headLocal;
            head.transform.position = headPosition;
            lastHead = lastOpenHead = headPosition;
            left.last = left.position = headPosition + pose.leftHand;
            right.last = right.position = headPosition + pose.rightHand;
            lastPosition = start = transform.position;
            playerStart = player.transform.position;
            lastTime = Time.realtimeSinceStartup;
        }

        private GameObject Child(string childName)
        {
            GameObject child = new GameObject(childName) { layer = gameObject.layer };
            child.transform.SetParent(transform, false);
            return child;
        }

        private Transform Visual(PrimitiveType type, float size)
        {
            GameObject visual = GameObject.CreatePrimitive(type);
            Object.Destroy(visual.GetComponent<Collider>());
            visual.GetComponent<Renderer>().material = material;
            visual.transform.SetParent(transform, false);
            visual.transform.localScale = Vector3.one * size;
            return visual.transform;
        }

        public void FixedUpdate() =>
            body.AddForce(Physics.gravity * GTPlayer.Instance.scale, ForceMode.Acceleration);

        public void LateUpdate()
        {
            GTPlayer player = GTPlayer.Instance;
            float now = Time.realtimeSinceStartup;
            float delta = now - lastTime;
            lastTime = now;
            if (delta > 0.1f)
                delta = 0.05f;
            if (delta <= 0f)
                return;

            // The game's collision helpers write these, and the real player reads them back
            var platform = player.currentPlatform;
            var surface = player.currentOverride;
            int material = player.currentMaterialIndex;

            try { Step(player, source(), delta); }
            finally
            {
                player.currentPlatform = platform;
                player.currentOverride = surface;
                player.currentMaterialIndex = material;
            }

            if (now > nextReport)
            {
                nextReport = now + 0.25f;
                float drift = Vector3.Distance(transform.position - start, player.transform.position - playerStart);
                Notifications.SendLive("Dummy", $"{"DUMMY".FormatTag("grey")} {averaged.magnitude:F1} m/s, {drift:F2}m from your path");
            }
        }

        private void Step(GTPlayer player, Pose pose, float delta)
        {
            float scale = player.scale;
            Vector3 down = Vector3.down;

            // Turning pivots around the head, as it does for the real player
            if (pose.rootRotation != transform.rotation)
            {
                transform.position += transform.rotation * lastHeadLocal - pose.rootRotation * lastHeadLocal;
                transform.rotation = pose.rootRotation;
            }
            lastHeadLocal = pose.headLocal;
            head.transform.SetPositionAndRotation(transform.position + transform.rotation * pose.headLocal, pose.headRotation);

            if (!didAJump && (left.wasColliding || right.wasColliding))
            {
                transform.position += 4.9f * delta * delta * scale * down;
                if (Vector3.Dot(averaged, slideNormal) <= 0f && Vector3.Dot(Vector3.up, slideNormal) > 0f)
                    transform.position -= Vector3.Project(Mathf.Min(player.stickDepth * scale, Vector3.Project(averaged, slideNormal).magnitude * delta) * slideNormal, down);
            }

            if (!didAJump && anyWasSliding)
            {
                transform.position += slideVelocity * delta;
                slideVelocity += 9.8f * delta * scale * down;
            }

            float handRadius = player.minimumRaycastDistance * scale;
            Vector3 total = Vector3.zero;
            int divisor = 0;
            FirstIteration(player, left, head.transform.position + pose.leftHand, handRadius, ref total, ref divisor);
            FirstIteration(player, right, head.transform.position + pose.rightHand, handRadius, ref total, ref divisor);
            if (divisor != 0)
                total /= divisor;

            float headRadius = head.radius * 0.9f * scale;
            if (!player.MaxSphereSizeForNoOverlap(headRadius, lastHead, true, out _) && !player.CrazyCheck2(headRadius * 0.75f, lastHead))
                lastHead = lastOpenHead;
            if (player.IterativeCollisionSphereCast(lastHead, headRadius, head.transform.position + total - lastHead, Vector3.zero, out Vector3 end, false, out _, out _, true))
                total = end - head.transform.position;

            if (!player.MaxSphereSizeForNoOverlap(headRadius, lastHead + total, true, out float open) || !player.CrazyCheck2(headRadius * 0.75f, lastHead + total))
            {
                lastHead = lastOpenHead;
                total = lastHead - head.transform.position;
            }
            else if (headRadius * 0.825f < open)
                lastOpenHead = head.transform.position + total;

            transform.position += total;
            Vector3 headPosition = transform.position + transform.rotation * pose.headLocal;
            lastHead = headPosition;

            bool bothTouching = (!left.colliding && !left.wasColliding) || (!right.colliding && !right.wasColliding);
            Finalize(player, left, headPosition + pose.leftHand, handRadius, bothTouching);
            Finalize(player, right, headPosition + pose.rightHand, handRadius, bothTouching);

            historyIndex = (historyIndex + 1) % history.Length;
            history[historyIndex] = (transform.position - lastPosition) / delta;
            averaged = Vector3.zero;
            foreach (Vector3 velocity in history)
                averaged += velocity;
            averaged /= history.Length;
            lastPosition = transform.position;

            bool colliding = left.colliding || right.colliding;
            bool sliding = left.sliding || right.sliding;
            didAJump = false;

            if (sliding)
                Slide(left.sliding, right.sliding, pose);
            else if (colliding)
                body.linearVelocity = Vector3.zero;
            else if (anyWasSliding)
                body.linearVelocity = Vector3.Dot(slideVelocity, slideNormal) <= 0f ? Vector3.ProjectOnPlane(slideVelocity, slideNormal) : slideVelocity;

            if (colliding)
            {
                float extra = Mathf.Max(1f, left.surface ? left.surface.extraVelMultiplier : 1f, right.surface ? right.surface.extraVelMultiplier : 1f);
                float extraMax = Mathf.Max(1f, left.surface ? left.surface.extraVelMaxMultiplier : 1f, right.surface ? right.surface.extraVelMaxMultiplier : 1f) * scale;

                if (sliding)
                {
                    float away = Vector3.Project(averaged, slideNormal).magnitude;
                    if (away > player.slideVelocityLimit * scale && Vector3.Dot(averaged, slideNormal) > 0f && away > Vector3.Project(slideVelocity, slideNormal).magnitude)
                    {
                        left.sliding = right.sliding = sliding = false;
                        didAJump = true;
                        float speed = Mathf.Min(player.maxJumpSpeed * extraMax, player.jumpMultiplier * extra * away);
                        body.linearVelocity = speed * player.siJumpMultiplier * slideNormal.normalized + Vector3.ProjectOnPlane(slideVelocity, slideNormal);
                    }
                }
                else if (averaged.magnitude > player.velocityLimit * scale)
                {
                    didAJump = true;
                    float speed = Mathf.Min(player.maxJumpSpeed * extraMax, player.jumpMultiplier * extra * averaged.magnitude);
                    body.linearVelocity = speed * player.siJumpMultiplier * averaged.normalized;
                }
            }

            Unstick(player, left, headPosition, headPosition + pose.leftHand);
            Unstick(player, right, headPosition, headPosition + pose.rightHand);

            Finish(left);
            Finish(right);
            anyWasSliding = sliding;

            if (didAJump || colliding || sliding)
                body.position = transform.position;

            BodyCollider(player, pose);
        }

        private static void FirstIteration(GTPlayer player, Hand hand, Vector3 target, float radius, ref Vector3 total, ref int divisor)
        {
            MovementDummy dummy = instance;
            Vector3 movement = target - hand.last;
            if (!dummy.didAJump && hand.wasSliding && Vector3.Dot(dummy.slideNormal, Vector3.up) > 0f)
                movement += Vector3.Project(-dummy.slideNormal * player.stickDepth * player.scale, Vector3.down);

            Vector3 push = Vector3.zero;
            if (player.IterativeCollisionSphereCast(hand.last, radius, movement, Vector3.zero, out Vector3 end, true, out hand.slip, out _, false))
            {
                push = !hand.wasColliding || !(hand.slip <= player.defaultSlideFactor) ? end - target : hand.last - target;
                hand.sliding = hand.slip > player.iceThreshold;
                hand.slideNormal = player.tempHitInfo.normal;
                hand.surface = player.currentOverride;
                hand.colliding = true;
            }
            else
            {
                hand.slip = 0f;
                hand.sliding = hand.colliding = false;
                hand.slideNormal = Vector3.up;
                hand.surface = null;
            }

            if (hand.colliding || hand.wasColliding)
            {
                if (!hand.surface || !hand.surface.disablePushBackEffect)
                    total += push;
                divisor++;
            }
        }

        private static void Finalize(GTPlayer player, Hand hand, Vector3 target, float radius, bool bothTouching)
        {
            if (player.IterativeCollisionSphereCast(hand.last, radius, target - hand.last, Vector3.zero, out Vector3 end, bothTouching, out float slip, out _, false))
            {
                hand.colliding = true;
                hand.sliding = slip > player.iceThreshold;
                hand.surface = player.currentOverride;
                hand.position = end;
            }
            else
                hand.position = target;
        }

        private static void Finish(Hand hand)
        {
            hand.wasColliding = hand.colliding;
            hand.wasSliding = hand.sliding;
            hand.last = hand.position;
            hand.visual.position = hand.position;
        }

        private void Slide(bool leftSliding, bool rightSliding, Pose pose)
        {
            GTPlayer player = GTPlayer.Instance;
            slideNormal = ((leftSliding ? left.slideNormal.normalized : Vector3.zero) + (rightSliding ? right.slideNormal.normalized : Vector3.zero)).normalized;

            if (leftSliding != rightSliding)
            {
                Vector3 direction = rightSliding ? Vector3.ProjectOnPlane(pose.rightForward, right.slideNormal) : Vector3.ProjectOnPlane(pose.leftForward, left.slideNormal);
                Vector3 towards = (Vector3.Dot(slideVelocity, direction) > 0f ? 1f : -1f) * slideVelocity.magnitude * direction.normalized;
                slideVelocity = Vector3.Project(slideVelocity, Vector3.Slerp(slideVelocity, towards, player.slideControl));
            }

            Vector3 from = anyWasSliding ? slideVelocity : body.linearVelocity;
            slideVelocity = Vector3.Dot(from, slideNormal) <= 0f ? Vector3.ProjectOnPlane(from, slideNormal) : from;
            slideVelocity = slideVelocity.normalized * Mathf.Min(slideVelocity.magnitude, Mathf.Max(0.5f, averaged.magnitude * 2f));
            body.linearVelocity = Vector3.zero;
        }

        private static void Unstick(GTPlayer player, Hand hand, Vector3 headPosition, Vector3 target)
        {
            Vector3 toTarget = target - headPosition;
            if (hand.colliding && (target - hand.last).magnitude > player.unStickDistance * player.scale
                && !Physics.Raycast(headPosition, toTarget.normalized, toTarget.magnitude, player.locomotionEnabledLayers.value))
            {
                hand.position = target;
                hand.colliding = false;
            }
        }

        private void BodyCollider(GTPlayer player, Pose pose)
        {
            float scale = player.scale;
            Vector3 origin = head.transform.position + head.transform.rotation * player.bodyOffset * scale;
            float height = player.bodyInitialHeight;

            if (player.MaxSphereSizeForNoOverlap(player.bodyInitialRadius * scale, origin, false, out float radius))
            {
                torso.radius = radius / scale;
                torso.height = Physics.SphereCast(origin, radius, Vector3.down, out RaycastHit hit, height * scale - radius, player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore)
                    ? (hit.distance + radius) / scale
                    : height;
                torso.enabled = true;
            }
            else
                torso.enabled = false;

            torso.height = Mathf.Lerp(torso.height, height, player.bodyLerp);
            torso.radius = Mathf.Lerp(torso.radius, player.bodyInitialRadius, player.bodyLerp);
            torso.transform.position = origin + torso.height / 2f * scale * Vector3.down;

            headVisual.SetPositionAndRotation(head.transform.position, pose.headRotation);
            torsoVisual.position = torso.transform.position;
        }
    }
}
