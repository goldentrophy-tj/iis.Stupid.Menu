/*
 * ii's Stupid Menu  Modules/Classes/Gels/HamsterBall.cs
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

using iiMenu.Modules.Classes.Fortnite;
using iiMenu.Modules.Classes.Movement;
using iiMenu.Modules.Classes.Toys;
using GorillaLocomotion;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Controls;
using Photon.Pun;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace iiMenu.Modules.Classes.Gels
{
    /// <summary>You sit still and upright in the middle of a ball that rolls around you. Only where you are follows the ball, never how you are turned.</summary>
    public static class HamsterBall
    {
        private const string Mod = "Hamster Ball";
        private const float Hop = 4.5f, Fastest = 18f, BumpRest = 0.4f, MostBump = 8f, Settle = 0.04f;

        public static float Strength = 1.5f, Visible = 0.4f;
        public static bool NoBumps;
        /// <summary>True while you sit in it.</summary>
        public static bool Riding => body != null;

        private sealed class Other
        {
            public VRRig rig;
            public Transform ball;
            public Vector3 last, speed;
            public float bumpAt;
        }

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly Dictionary<int, Other> others = new Dictionary<int, Other>();
        private static readonly Vector3[] handAt = new Vector3[2], handSpeed = new Vector3[2];
        private static readonly float[] hummed = new float[2];
        private static bool on, pressed, grounded, hasHands;
        private static float hopUntil, thudAt;
        private static Rigidbody body;
        private static BallHits hits;
        private static SphereCollider shell;
        private static AudioSource roll;
        private static RigidbodyInterpolation smoothed;
        private static FortSeat seat;
        private static Vector3 placed, placedHead, headAt;
        private static Mesh mesh;
        private static Material glass;
        private static Texture2D picture;
        private static PhysicsMaterial rubber;
        private static MaterialPropertyBlock block;

        public static void Enable()
        {
            on = true;
            GelNet.Use(Mod);
        }

        public static void Disable()
        {
            on = false;
            GetOut();
            GelNet.Drop(Mod);
        }

        private static float Scale => ToyPlayer.Scale;
        private static Vector3 Up => GTPlayerTransform.Up;
        private static Vector3 Eye => Up * (GelPhysics.EyeHeight * Scale);

        #region Getting in and out

        private static void GetIn()
        {
            if (FortCars.Riding != null)
                FortCars.Leave();
            GTPlayer player = References.Player;
            player.ClearHandHolds();
            References.LocalRig.leftHandLink.BreakLink();
            References.LocalRig.rightHandLink.BreakLink();

            if (rubber == null)
                rubber = new PhysicsMaterial("iiMenu_Ball") { dynamicFriction = 1f, staticFriction = 1f, bounciness = 0.5f, frictionCombine = PhysicsMaterialCombine.Maximum, bounceCombine = PhysicsMaterialCombine.Maximum };
            Transform ball = Make("iiMenu_Ball", References.LocalRig.playerColor, Visible);
            ball.gameObject.layer = ToyPlayer.PropLayer;
            ball.position = References.HeadCollider.transform.position - Eye;
            shell = ball.gameObject.AddComponent<SphereCollider>();
            shell.radius = GelPhysics.BallRadius;
            shell.sharedMaterial = rubber;
            hits = ball.gameObject.AddComponent<BallHits>();
            body = ball.gameObject.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearDamping = 0.02f;
            body.angularDamping = 0.3f;
            body.maxAngularVelocity = 60f;
            body.maxDepenetrationVelocity = 3f;
            body.excludeLayers = 1 << References.BodyCollider.gameObject.layer | 1 << References.HeadCollider.gameObject.layer;
            body.linearVelocity = References.Rigidbody.linearVelocity;
            roll = ToyWorld.Speaker("Roll", ball);
            roll.loop = true;

            smoothed = References.Rigidbody.interpolation;
            References.Rigidbody.interpolation = RigidbodyInterpolation.None;
            seat = FortSeat.At(HeadInRig() / Scale);
            placed = player.transform.position;
            placedHead = References.HeadCollider.transform.position;
            hasHands = false;
            GelNet.SendBall(true);
        }

        private static void GetOut()
        {
            if (ReferenceEquals(body, null))
                return;
            Vector3 speed = body != null ? body.linearVelocity : Vector3.zero;
            if (body != null)
                Object.DestroyImmediate(body.gameObject);
            body = null;
            GelNet.SendBall(false);
            if (References.Rigidbody == null)
                return;
            References.Rigidbody.isKinematic = false;
            References.Rigidbody.interpolation = smoothed;
            References.Rigidbody.linearVelocity = speed;
        }

        private static Vector3 HeadInRig()
        {
            Transform player = References.Player.transform;
            return Quaternion.Inverse(player.rotation) * (References.HeadCollider.transform.position - player.position);
        }

        #endregion

        #region Rolling

        public static void Update()
        {
            bool want = on && !GelNet.Blocked;
            if (want && FortCars.Riding != null && Riding)
            {
                // You got into a car
                ToyPlayer.TurnOff(Mod);
                return;
            }
            if (want != Riding)
            {
                if (want)
                    GetIn();
                else
                    GetOut();
            }
            if (Riding)
            {
                bool press = Controllers.rightPrimary || Controllers.gamepadJump || DesktopHands.Key(Key.Space);
                if (press && !pressed)
                    hopUntil = Time.time + 0.15f;
                pressed = press;
                // The menu's pointers are solid, and one inside the ball would push it away all the time
                Pass(Frontend.Settings.buttonCollider);
                Pass(Frontend.Keyboard.lKeyCollider);
                Pass(Frontend.Keyboard.rKeyCollider);
                Ride();
                Hands(Time.deltaTime);
                Hum();
            }
            foreach (KeyValuePair<int, Other> other in others)
                Follow(other.Key, other.Value, Time.deltaTime);
        }

        private static void Pass(Collider pointer)
        {
            if (pointer != null)
                Physics.IgnoreCollision(shell, pointer);
        }

        // Your head stays in the middle and the play space moves with the ball. The body is kinematic meanwhile,
        // and the game then skips everything that hands, gravity and velocity do to it
        private static void Ride()
        {
            GTPlayer player = References.Player;
            Transform root = player.transform;
            if ((root.position - placed).sqrMagnitude > 9f && (References.HeadCollider.transform.position - placedHead).sqrMagnitude > 9f)
            {
                // Something else took you away, like a map change, so the ball comes along
                body.position = body.transform.position = References.HeadCollider.transform.position - Eye;
                body.linearVelocity = body.angularVelocity = Vector3.zero;
            }
            if (player.isClimbing)
                player.EndClimbing(player.currentClimber, false);
            if (player.leftHand.isHolding || player.rightHand.isHolding)
                player.ClearHandHolds();
            References.Rigidbody.isKinematic = true;
            player.turnParent.transform.localScale = References.LocalRig.transform.localScale;
            body.transform.localScale = Vector3.one * Scale;

            Vector3 eye = Eye + seat.Lean(HeadInRig() / Scale, root.rotation, Time.deltaTime) * Scale;
            headAt = eye / Scale;
            placed = body.transform.position + eye - root.rotation * HeadInRig();
            root.position = placed;
            References.Rigidbody.position = placed;

            // What the game does at the end of a frame in which the body can move
            placedHead = player.lastHeadPosition = player.lastOpenHeadPosition = References.HeadCollider.transform.position;
            player.lastPosition = placed;
            player.BodyCollider();
            Hold(ref player.leftHand);
            Hold(ref player.rightHand);
        }

        // Hands stop at the glass
        private static void Hold(ref GTPlayer.HandState hand)
        {
            hand.OnTeleport();
            Vector3 middle = body.transform.position;
            hand.lastPosition = hand.finalPositionThisFrame = middle + Vector3.ClampMagnitude(hand.GetCurrentHandPosition() - middle, (GelPhysics.BallRadius - 0.05f) * Scale);
            hand.lastRotation = hand.controllerTransform.rotation * hand.handRotOffset;
            hand.handFollower.SetPositionAndRotation(hand.lastPosition, hand.lastRotation);
        }

        // Measured in the play space, so neither rolling nor turning counts as moving a hand
        private static void Hands(float delta)
        {
            Transform space = References.Player.turnParent.transform;
            for (int i = 0; i < 2; i++)
            {
                ToyPlayer.Hand(i == 0, out Vector3 hand, out _);
                Vector3 at = Quaternion.Inverse(space.rotation) * (hand - References.HeadCollider.transform.position) / Scale;
                Vector3 step = at - handAt[i];
                handAt[i] = at;
                if (hasHands && delta > 0f && step.sqrMagnitude < 0.25f)
                    handSpeed[i] = Vector3.Lerp(handSpeed[i], step / delta, 1f - Mathf.Exp(-delta / Settle));
                else
                    handSpeed[i] = Vector3.zero;
            }
            hasHands = true;
        }

        public static void FixedUpdate()
        {
            if (!Riding)
                return;
            float delta = Time.fixedDeltaTime, scale = Scale;
            Vector3 spin = body.angularVelocity, up = Up;
            Quaternion space = References.Player.turnParent.transform.rotation;
            for (int i = 0; i < 2 && hasHands; i++)
            {
                float push = GelPhysics.Push(ref spin, headAt + space * handAt[i], space * handSpeed[i], Strength, delta);
                if (push <= 0.05f || Time.time < hummed[i])
                    continue;
                hummed[i] = Time.time + 0.05f;
                ToyPlayer.Vibrate(i == 0, push * 0.5f, 0.05f);
            }

            Vector2 stick = Stick();
            Vector3 ahead = Vector3.ProjectOnPlane(References.HeadCollider.transform.forward, up);
            if (ahead.sqrMagnitude < 0.01f)
                ahead = Vector3.ProjectOnPlane(References.HeadCollider.transform.up, up);
            ahead.Normalize();
            Vector3 way = ahead * stick.y + Vector3.Cross(up, ahead) * stick.x;
            GelPhysics.Steer(ref spin, way, up, delta);
            body.angularVelocity = spin;

            Vector3 speed = body.linearVelocity + GTPlayerTransform.GravityForce * (scale * delta);
            grounded = hits.Take(out Vector3 point, out Vector3 normal);
            if (grounded && PaintGels.Acts)
            {
                byte gel = PaintGels.At(point, normal);
                if (gel == GelPhysics.Blue)
                {
                    speed = GelPhysics.Bounce(speed / scale, hits.before / scale, normal, PaintGels.Power) * scale;
                    GelNet.Play("boing", point, 0.7f);
                }
                else if (gel == GelPhysics.Orange)
                {
                    float reached = speed.magnitude / scale;
                    speed = GelPhysics.Rush(speed / scale, normal, ref reached, PaintGels.TopSpeed, delta) * scale;
                }
            }
            if (Time.time < hopUntil && grounded && Vector3.Dot(normal, up) > 0.4f)
            {
                hopUntil = 0f;
                speed += up * Mathf.Max(0f, Hop * scale - Vector3.Dot(speed, up));
            }
            foreach (KeyValuePair<int, Other> other in others)
                Meet(other.Key, other.Value, ref speed, scale);
            speed = Vector3.ClampMagnitude(speed, Mathf.Max(Fastest, PaintGels.Acts ? PaintGels.TopSpeed : 0f) * scale);
            body.linearVelocity = speed;
            hits.before = speed;
        }

        private static Vector2 Stick()
        {
            Vector2 stick = Controllers.leftJoystick;
            if (stick.sqrMagnitude < 0.04f)
                stick = Controllers.gamepadMove;
            if (DesktopHands.Key(Key.W)) stick.y += 1f;
            if (DesktopHands.Key(Key.S)) stick.y -= 1f;
            if (DesktopHands.Key(Key.D)) stick.x += 1f;
            if (DesktopHands.Key(Key.A)) stick.x -= 1f;
            return stick.sqrMagnitude < 0.04f ? Vector2.zero : Vector2.ClampMagnitude(stick, 1f);
        }

        private static void Hum()
        {
            if (roll.clip == null && GelNet.Sound("roll") != null)
            {
                roll.clip = GelNet.Sound("roll");
                roll.Play();
            }
            float speed = body.angularVelocity.magnitude * GelPhysics.BallRadius;
            roll.volume = Mathf.MoveTowards(roll.volume, grounded ? Mathf.Clamp01(speed / 8f) * 0.5f * ToyWorld.Volume : 0f, Time.deltaTime * 2f);
            roll.pitch = 0.7f + Mathf.Clamp01(speed / 12f) * 0.6f;
        }

        public static void Landed(Vector3 point, Vector3 normal, float speed)
        {
            speed /= Scale;
            if (speed < 2f || Time.time < thudAt)
                return;
            thudAt = Time.time + 0.1f;
            float power = Mathf.Clamp01(speed / 9f);
            ToyWorld.Play("thud", point, power * 0.6f, 1.2f, null);
            ToyPlayer.Vibrate(true, power, 0.06f);
            ToyPlayer.Vibrate(false, power, 0.06f);
        }

        #endregion

        #region Other people

        /// <summary>Someone got into a ball or out of it.</summary>
        public static void Show(int actor, bool show)
        {
            if (others.TryGetValue(actor, out Other other) == show)
                return;
            if (show)
                others[actor] = new Other();
            else
            {
                if (other.ball != null)
                    Object.Destroy(other.ball.gameObject);
                others.Remove(actor);
            }
        }

        // The ball is where their gorilla is, and rolls as far as the gorilla moved
        private static void Follow(int actor, Other other, float delta)
        {
            if (other.rig == null || other.rig.Creator == null || other.rig.Creator.ActorNumber != actor)
            {
                other.rig = PhotonNetwork.InRoom && PhotonNetwork.CurrentRoom.GetPlayer(actor) is { } player ? Players.GetVRRigFromPlayer(player) : null;
                other.last = Vector3.zero;
            }
            bool seen = other.rig != null && other.rig.headMesh != null && other.rig.gameObject.activeInHierarchy;
            if (other.ball != null && other.ball.gameObject.activeSelf != seen)
                other.ball.gameObject.SetActive(seen);
            if (!seen)
                return;
            if (other.ball == null)
                other.ball = Make("iiMenu_Ball of someone", other.rig.playerColor, 1f);
            float scale = Mathf.Clamp(other.rig.scaleFactor, 0.05f, 5f);
            Vector3 up = other.rig.transform.up, middle = other.rig.headMesh.transform.position - up * (GelPhysics.EyeHeight * scale), step = middle - other.last;
            bool jumped = other.last == Vector3.zero || step.sqrMagnitude > 4f;
            other.last = middle;
            other.ball.localScale = Vector3.one * scale;
            other.ball.position = middle;
            if (jumped || delta <= 0f)
            {
                other.speed = Vector3.zero;
                return;
            }
            other.speed = Vector3.Lerp(other.speed, step / delta, 1f - Mathf.Exp(-delta * 12f));
            Vector3 turn = Vector3.Cross(up, step) / (GelPhysics.BallRadius * scale);
            other.ball.rotation = Quaternion.AngleAxis(turn.magnitude * Mathf.Rad2Deg, turn.normalized) * other.ball.rotation;
        }

        private static void Meet(int actor, Other other, ref Vector3 speed, float scale)
        {
            if (NoBumps || other.ball == null || !other.ball.gameObject.activeSelf)
                return;
            Vector3 away = body.position - other.ball.position;
            float gap = away.magnitude, touch = GelPhysics.BallRadius * (scale + other.ball.localScale.x);
            if (gap > touch || gap < 0.01f)
                return;
            away /= gap;
            // They never leave each other when one got in right inside the other, so this moves them apart slowly
            speed += away * (Mathf.Min(1f, touch - gap) * 20f * Time.fixedDeltaTime);
            if (Time.time < other.bumpAt)
                return;
            Vector3 push = GelPhysics.Bump(away, speed, other.speed);
            if (push == Vector3.zero)
                return;
            other.bumpAt = Time.time + BumpRest;
            GelNet.SendBump(actor, -push);
            Hit(other, push, ref speed);
        }

        private static void Hit(Other other, Vector3 push, ref Vector3 speed)
        {
            speed += Vector3.ClampMagnitude(push, MostBump * Scale);
            Landed((body.position + other.ball.position) * 0.5f, Vector3.up, push.magnitude * 2f);
        }

        /// <summary>They saw the two balls meet first. It counts once, and only when theirs really is at mine.</summary>
        public static void Bumped(int actor, Vector3 push)
        {
            if (!Riding || NoBumps || !others.TryGetValue(actor, out Other other) || other.ball == null || !other.ball.gameObject.activeSelf || Time.time < other.bumpAt)
                return;
            float near = GelPhysics.BallRadius * (Scale + other.ball.localScale.x) + 1.5f;
            if ((body.position - other.ball.position).sqrMagnitude > near * near)
                return;
            other.bumpAt = Time.time + BumpRest;
            Vector3 speed = body.linearVelocity;
            Hit(other, push, ref speed);
            body.linearVelocity = speed;
        }

        #endregion

        #region Looks

        public static void SetVisible(int value)
        {
            Visible = value / 10f;
            if (Riding)
                Tint(body.GetComponent<MeshRenderer>(), References.LocalRig.playerColor, Visible);
        }

        private static void Tint(Renderer renderer, Color color, float alpha)
        {
            block ??= new MaterialPropertyBlock();
            color = Color.Lerp(color, Color.white, 0.35f);
            color.a = alpha;
            block.SetColor(BaseColor, color);
            renderer.SetPropertyBlock(block);
            renderer.enabled = alpha > 0f;
        }

        private static Transform Make(string name, Color color, float alpha)
        {
            if (mesh == null)
            {
                mesh = Sphere();
                picture = Pattern();
                glass = ToyKit.Blended(picture, false);
            }
            GameObject made = new GameObject(name);
            made.transform.SetParent(ToyWorld.Root, false);
            made.transform.localScale = Vector3.one * Scale;
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = made.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = glass;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Tint(renderer, color, alpha);
            return made.transform;
        }

        private static Mesh Sphere()
        {
            const int rings = 24, sides = 40;
            Vector3[] points = new Vector3[(rings + 1) * (sides + 1)];
            Vector2[] uv = new Vector2[points.Length];
            int[] triangles = new int[rings * sides * 6];
            for (int ring = 0, i = 0; ring <= rings; ring++)
                for (int side = 0; side <= sides; side++, i++)
                {
                    float down = Mathf.PI * ring / rings, around = Mathf.PI * 2f * side / sides;
                    points[i] = new Vector3(Mathf.Sin(down) * Mathf.Cos(around), Mathf.Cos(down), Mathf.Sin(down) * Mathf.Sin(around)) * GelPhysics.BallRadius;
                    uv[i] = new Vector2((float)side / sides, 1f - (float)ring / rings);
                }
            for (int ring = 0, t = 0; ring < rings; ring++)
                for (int side = 0; side < sides; side++)
                {
                    int a = ring * (sides + 1) + side, b = a + sides + 1;
                    foreach (int corner in new[] { a, a + 1, b, a + 1, b + 1, b })
                        triangles[t++] = corner;
                }
            Mesh made = new Mesh { name = "iiMenu_Ball", vertices = points, uv = uv, triangles = triangles };
            made.RecalculateBounds();
            return made;
        }

        // Thin glass with three hoops, a frame around each pole and round air holes
        private static Texture2D Pattern()
        {
            const int width = 1024, height = 512;
            Color32[] pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float up = ((y + 0.5f) / height - 0.5f) * 180f, round = Mathf.Cos(up * Mathf.Deg2Rad);
                for (int x = 0; x < width; x++)
                {
                    float around = (x + 0.5f) / width * 360f;
                    float hoop = Mathf.Min(Mathf.Abs(up) - 2.2f, Mathf.Abs(Mathf.Abs(up) - 62f) - 1.4f);
                    float side = Mathf.Abs(Mathf.Repeat(around + 90f, 180f) - 90f) * round - 1.4f;
                    float line = Mathf.Min(hoop, side);
                    float holeX = (Mathf.Repeat(around, 30f) - 15f) * round, holeY = Mathf.Abs(up) - 32f;
                    float hole = Mathf.Sqrt(holeX * holeX + holeY * holeY) - 4f;
                    float ring = Mathf.Abs(hole) - 0.6f;
                    float solid = Mathf.Clamp01(0.5f - Mathf.Min(line, ring) / 0.35f), clear = Mathf.Clamp01(0.5f - hole / 0.35f);
                    byte light = (byte)Mathf.Lerp(255f, 225f, solid);
                    pixels[y * width + x] = new Color32(light, light, light, (byte)(Mathf.Lerp(Mathf.Lerp(0.16f, 0.02f, clear), 0.9f, solid) * 255f));
                }
            }
            Texture2D made = new Texture2D(width, height, TextureFormat.RGBA32, true) { name = "iiMenu_Ball", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            made.SetPixels32(pixels);
            made.Apply(true, true);
            return made;
        }

        public static void Free()
        {
            GetOut();
            foreach (Other other in others.Values)
                if (other.ball != null)
                    Object.Destroy(other.ball.gameObject);
            others.Clear();
            foreach (Object asset in new Object[] { mesh, glass, picture, rubber })
                if (asset != null)
                    Object.Destroy(asset);
            (mesh, glass, picture, rubber) = (null, null, null, null);
        }

        #endregion
    }

    /// <summary>Remembers what the ball touched in the last physics step.</summary>
    public sealed class BallHits : MonoBehaviour
    {
        public Vector3 before;
        private Vector3 point, normal;
        private bool touching;

        public bool Take(out Vector3 at, out Vector3 facing)
        {
            (at, facing) = (point, normal);
            bool was = touching;
            touching = false;
            return was;
        }

        private void OnCollisionEnter(Collision collision)
        {
            OnCollisionStay(collision);
            if (collision.contactCount > 0)
                HamsterBall.Landed(point, normal, Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal)));
        }

        private void OnCollisionStay(Collision collision)
        {
            for (int i = 0; i < collision.contactCount; i++)
            {
                ContactPoint contact = collision.GetContact(i);
                if (touching && Vector3.Dot(contact.normal, GorillaLocomotion.GTPlayerTransform.Up) < Vector3.Dot(normal, GorillaLocomotion.GTPlayerTransform.Up))
                    continue;
                touching = true;
                (point, normal) = (contact.point, contact.normal);
            }
        }
    }
}
