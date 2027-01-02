/*
 * ii's Stupid Menu  Modules/Classes/Builders/HumanCannon.cs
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
using iiMenu.Libraries.Interface;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Builders
{
    /// <summary>A cannon you sit in. It only ever throws you while you are inside, no matter who lights it.</summary>
    public sealed class HumanCannon : MonoBehaviour
    {
        private const string User = "Human Cannon", TargetUser = "Cannon Target";
        private const float MuzzleReach = 0.5f, GrabReach = 0.22f, PullAt = 0.22f, CordLength = 0.6f, DeskReach = 2.3f, PlaceReach = 2.6f, StickSpeed = 55f, HeadOut = 0.16f, LongestFlight = 15f;
        private const int Dots = 26;
        private static HumanCannon instance;
        private static bool aimPressed, targetPressed;
        private static float lastYaw = float.NaN, lastPitch = 45f;

        public static float Power = 16f;

        private BuildThing seat, aimed, pulled;
        private bool aimLeft, pullLeft, flying, a, b, f;
        private readonly bool[] grips = new bool[2];
        private Vector3 anchor, head, startedAt, lastSpeed;
        private float flewAt, enteredAt;
        private Transform[] dots;

        public static bool Inside => instance != null && instance.seat != null;
        public static BuildThing Pulled => instance == null ? null : instance.pulled;

        public static void Enable()
        {
            Builds.Use(User);
            ToyKit.Warm("explosion", "buildersfuse", "swing");
            instance = new GameObject("HumanCannon").AddComponent<HumanCannon>();
            instance.transform.SetParent(Builds.Root, false);
        }

        public static void Disable()
        {
            if (instance != null)
            {
                instance.Leave(false);
                DestroyImmediate(instance.gameObject);
            }
            instance = null;
            Builds.Drop(User, BuildKind.Cannon);
        }

        #region Placing

        private static bool Free => ToyPlayer.Ready && Builds.On && !Builds.Moving && !References.Player.isClimbing && !(DesktopHands.InVR && PhoneMount.HandBusy(GunLibrary.SwapGunHand));

        private static Vector3 Body => References.BodyCollider.transform.position;

        private static BuildThing Near(float reach)
        {
            foreach (BuildThing thing in Builds.All)
                if (thing.cannon != null && (thing.cannon.Pivot - Body).magnitude < reach * Mathf.Max(ToyPlayer.Scale, thing.record.size))
                    return thing;
            return null;
        }

        // Next to a cannon the same buttons aim and pull, so the pointer stays away there
        public static void Place()
        {
            if (!Free || Near(PlaceReach) != null)
                return;
            GunLibrary.Aim(gun =>
            {
                bool trigger = GunLibrary.GetGunInput(true), shoot = trigger && !aimPressed;
                aimPressed = trigger;
                if (!shoot || gun.Ray.collider == null)
                    return;
                if (gun.Ray.normal.y < 0.7f || gun.Ray.collider.attachedRigidbody != null)
                {
                    ToyPlayer.Error("The cannon needs level ground.");
                    return;
                }
                Vector3 away = gun.Ray.point - Body;
                if (float.IsNaN(lastYaw))
                    lastYaw = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
                Builds.Place(BuildKind.Cannon, gun.Ray.point, BuildRecord.Aimed(lastYaw, lastPitch));
                ToyWorld.Thud(gun.Ray.point, gun.Ray.normal, 0.8f);
            }, new GunLibrary.GunSettings { layerMask = ToyPlayer.MapMask });
        }

        public static void EnableTarget() => Builds.Use(TargetUser);
        public static void DisableTarget() => Builds.Drop(TargetUser, BuildKind.Target);

        public static void PlaceTarget()
        {
            if (!Free || instance != null && Near(PlaceReach) != null)
                return;
            GunLibrary.Aim(gun =>
            {
                bool trigger = GunLibrary.GetGunInput(true), shoot = trigger && !targetPressed;
                targetPressed = trigger;
                if (!shoot || gun.Ray.collider == null || gun.Ray.collider.attachedRigidbody != null)
                    return;
                Builds.Place(BuildKind.Target, gun.Ray.point, gun.Ray.normal);
                ToyWorld.Play("click", gun.Ray.point, 0.7f, 0.8f);
            }, new GunLibrary.GunSettings { layerMask = ToyPlayer.MapMask });
        }

        #endregion

        private void Update()
        {
            if (!ToyPlayer.Ready)
                return;
            bool open = Frontend.Settings.menu == null;
            bool nowA = open && ToyPlayer.Primary(false), nowB = open && ToyPlayer.Secondary(false), nowF = open && ToyPlayer.Primary(true);
            bool tapA = nowA && !a, tapB = nowB && !b, tapF = nowF && !f;
            (a, b, f) = (nowA, nowB, nowF);

            if (seat != null)
                Sit(tapA, tapB);
            else if (DesktopHands.InVR)
                Hands();
            else if (!Builds.Riding && !References.Player.isClimbing)
                Keys(tapA, tapF);
            Show(seat ?? aimed);
        }

        #region Using it

        private void Sit(bool fire, bool leave)
        {
            // The button that took you in must not also light it
            if (leave || References.Player.isClimbing)
            {
                Leave(true);
                return;
            }
            if (fire && Time.time > enteredAt + 0.3f)
                Fire(seat, CannonPart.LongFuse);
            Vector2 stick = ToyPlayer.Stick(true);
            if (!DesktopHands.InVR)
                stick = new Vector2((DesktopHands.Key(Key.D) ? 1f : 0f) - (DesktopHands.Key(Key.A) ? 1f : 0f), (DesktopHands.Key(Key.W) ? 1f : 0f) - (DesktopHands.Key(Key.S) ? 1f : 0f)) + Controllers.gamepadMove;
            if (stick.sqrMagnitude > 0.04f)
                Aim(seat, seat.record.to.x + stick.x * StickSpeed * Time.deltaTime, seat.record.to.y + stick.y * StickSpeed * Time.deltaTime);
        }

        private static void Aim(BuildThing thing, float yaw, float pitch)
        {
            thing.cannon.Turn(BuildRecord.Aimed(yaw, pitch));
            BuildNet.Turned(thing);
            if (thing.Mine)
                (lastYaw, lastPitch) = (thing.record.to.x, thing.record.to.y);
        }

        private static void Fire(BuildThing thing, float fuse)
        {
            if (thing.cannon.Lit)
                return;
            thing.cannon.Light(fuse);
            if (thing.cannon.Lit)
                BuildNet.Fired(thing, fuse);
        }

        private void Hands()
        {
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0, grip = ToyPlayer.Grip(left), press = grip && !grips[i];
                grips[i] = grip;
                ToyPlayer.Hand(left, out Vector3 hand, out _);
                if (aimed != null && aimLeft == left)
                {
                    Vector3 way = aimed.cannon.Pivot - hand;
                    if (!grip || way.sqrMagnitude < 0.01f)
                        aimed = null;
                    else
                        Aim(aimed, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, Mathf.Asin(way.normalized.y) * Mathf.Rad2Deg);
                    continue;
                }
                if (pulled != null && pullLeft == left)
                {
                    float size = pulled.record.size;
                    Vector3 rest = pulled.cannon.CordRest, off = Vector3.ClampMagnitude(hand - rest, CordLength * size);
                    pulled.cannon.Pull(rest + off);
                    if (grip && off.magnitude < PullAt * size)
                        continue;
                    if (grip)
                    {
                        Fire(pulled, CannonPart.ShortFuse);
                        ToyWorld.Play("click", hand, 0.8f);
                        ToyPlayer.Vibrate(left, 1.5f, 0.1f);
                    }
                    pulled = null;
                    continue;
                }
                if (!press || Builds.Riding || ToyGrab.Busy[i] || PhoneMount.HandBusy(left))
                    continue;
                foreach (BuildThing thing in Builds.All)
                {
                    if (thing.cannon == null)
                        continue;
                    float size = thing.record.size;
                    if ((hand - thing.cannon.Handle).magnitude < GrabReach * size + 0.06f)
                        (aimed, aimLeft) = (thing, left);
                    else if ((hand - thing.cannon.CordRest).magnitude < GrabReach * size)
                        (pulled, pullLeft) = (thing, left);
                    else if ((hand - thing.cannon.Muzzle).magnitude < MuzzleReach * size)
                        Enter(thing);
                    else
                        continue;
                    ToyPlayer.Vibrate(left, 0.6f, 0.05f);
                    break;
                }
            }
        }

        private void Keys(bool enter, bool pull)
        {
            if (!enter && !pull)
                return;
            BuildThing near = Near(DeskReach);
            if (near == null)
                return;
            if (enter)
                Enter(near);
            else
                Fire(near, CannonPart.ShortFuse);
        }

        /// <summary>True when a press of the button goes to a cannon and not to a nail or cable.</summary>
        public static bool Takes => instance != null && (Inside || Near(DeskReach) != null);

        private static Vector3 Seat(BuildThing thing) => thing.cannon.Muzzle + thing.cannon.Way * (HeadOut * thing.record.size);

        private void Enter(BuildThing thing)
        {
            Vector3 place = Seat(thing);
            foreach ((VRRig rig, string name) in ToyPlayer.Others())
                if ((rig.transform.position - place).sqrMagnitude < 0.5f * thing.record.size * thing.record.size)
                {
                    ToyPlayer.Error($"{name} is already in there.");
                    return;
                }
            seat = thing;
            aimed = pulled = null;
            flying = false;
            enteredAt = Time.time;
            head = place;
            anchor = References.Rigidbody.position + place - ToyPlayer.Head;
            References.Player.SetGravityOverride(this, _ => { });
            ToyWorld.Play("clang", thing.cannon.Pivot, 0.5f, 0.7f);
        }

        private void Leave(bool hop)
        {
            if (seat == null)
                return;
            Vector3 way = seat.cannon.Way;
            seat = null;
            if (References.Player == null)
                return;
            References.Player.UnsetGravityOverride(this);
            if (hop)
                References.Rigidbody.linearVelocity = (Vector3.up * 2.5f + new Vector3(way.x, 0f, way.z).normalized * 2f) * ToyPlayer.Scale;
        }

        public static void Gone(BuildThing thing)
        {
            if (instance == null)
                return;
            if (instance.seat == thing)
                instance.Leave(false);
            if (instance.aimed == thing)
                instance.aimed = null;
            if (instance.pulled == thing)
                instance.pulled = null;
        }

        #endregion

        #region Flying

        private static Vector3 Start(BuildThing thing) => thing.cannon.Way * (Power * ToyPlayer.Scale);

        public static void Boomed(BuildThing thing)
        {
            if (!Inside || instance.seat != thing || !ToyPlayer.Ready)
                return;
            instance.Leave(false);
            instance.flying = true;
            instance.flewAt = Time.time;
            instance.startedAt = Body;
            References.Rigidbody.linearVelocity = instance.lastSpeed = Start(thing);
            Builds.Thrown();
            ToyPlayer.Vibrate(true, 3f, 0.3f);
            ToyPlayer.Vibrate(false, 3f, 0.3f);
        }

        private void FixedUpdate()
        {
            if (!ToyPlayer.Ready)
                return;
            float delta = Time.fixedDeltaTime, scale = ToyPlayer.Scale;
            if (seat != null)
            {
                Vector3 off = anchor + Seat(seat) - head - References.Rigidbody.position;
                // A teleport or a loaded map took you away
                if (off.magnitude > 6f * Mathf.Max(scale, seat.record.size))
                {
                    Leave(false);
                    return;
                }
                References.Rigidbody.linearVelocity = Vector3.ClampMagnitude(off * ((1f - Mathf.Exp(-16f * delta)) / delta), 14f * scale);
                return;
            }
            if (!flying)
                return;
            Vector3 speed = References.Rigidbody.linearVelocity;
            float time = Time.time - flewAt;
            bool stopped = time > 0.1f && (speed - lastSpeed).magnitude > Mathf.Max(3f * scale, lastSpeed.magnitude * 0.4f);
            lastSpeed = speed;
            if (time > LongestFlight || References.Player.isClimbing || References.Player.InWater || Builds.Riding)
                flying = false;
            else if (time > 0.25f && (stopped || Builds.Landed(0.1f)))
                Land(scale);
        }

        private void Land(float scale)
        {
            flying = false;
            Vector3 feet = Body + Vector3.down * Builds.Feet;
            int best = 0;
            foreach (BuildThing thing in Builds.All)
            {
                if (thing.record.kind != BuildKind.Target)
                    continue;
                // A target on a wall is hit with the body and not with the feet
                Vector3 normal = thing.record.to, off = (normal.y > 0.5f ? feet : Body) - thing.record.from;
                float high = Vector3.Dot(off, normal), size = thing.record.size;
                if (Mathf.Abs(high) < 1f * Mathf.Max(scale, size))
                    best = Mathf.Max(best, BuildMath.Points((off - normal * high).magnitude, BuildModels.TargetRadius * size));
            }
            if (best > 0)
            {
                ShowScore(feet, best, scale);
                BuildNet.Scored(feet, best);
            }
            else
                Notifications.SendFormat("green", "CANNON", $"You flew {Vector3.Distance(startedAt, Body) / scale:0} m.");
        }

        public static void ShowScore(Vector3 place, int points, float scale)
        {
            ToyWorld.Say(place + Vector3.up * (0.9f * scale), points == 100 ? "Bullseye! 100" : points.ToString(), points == 100 ? new Color(1f, 0.82f, 0.3f) : Color.white, 1.6f * scale, 1.2f);
            ToyWorld.Play("click", place, 0.8f, points == 100 ? 1.4f : 1f);
        }

        // Where you would fly
        private void Show(BuildThing thing)
        {
            bool on = thing != null;
            if (!on && dots == null)
                return;
            if (dots == null)
            {
                dots = new Transform[Dots];
                for (int i = 0; i < Dots; i++)
                    dots[i] = ToyKit.Quad("Dot", transform, ToyKit.Soft).transform;
            }
            Vector3 speed = on ? Start(thing) : default, place = on ? Seat(thing) : default, last = place;
            float scale = ToyPlayer.Scale;
            for (int i = 0; i < Dots; i++)
            {
                float time = (i + 1) * 0.11f;
                Vector3 next = place + speed * time + Physics.gravity * (0.5f * time * time * scale);
                on = on && !Physics.Linecast(last, next, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
                if (dots[i].gameObject.activeSelf != on)
                    dots[i].gameObject.SetActive(on);
                if (!on)
                    continue;
                dots[i].SetPositionAndRotation(next, Quaternion.LookRotation(next - ToyPlayer.Camera.position));
                dots[i].localScale = Vector3.one * (0.16f * scale);
                last = next;
            }
        }

        #endregion
    }
}
