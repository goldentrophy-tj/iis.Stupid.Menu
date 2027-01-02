/*
 * ii's Stupid Menu  Modules/Classes/Haptics/HapticSuit.cs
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

using iiMenu.Modules.Classes.Anime;
using iiMenu.Modules.Classes.Fortnite;
using iiMenu.Modules.Classes.Gore;
using iiMenu.Modules.Classes.Scenery;
using iiMenu.Modules.Classes.Toys;
using GorillaLocomotion.Climbing;
using GorillaTagScripts;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.Linq;
using TagEffects;
using UnityEngine;
using UnityEngine.XR;

namespace iiMenu.Modules.Classes.Haptics
{
    /// <summary>Plays what happens to you in the game on bHaptics gear. HapticBody mixes it and HapticLink sends it.</summary>
    public static class HapticSuit
    {
        private const float TickSeconds = 0.05f;
        private const float HeartReach = 14f, TouchReach = 0.07f, TorsoRadius = 0.16f, TorsoTop = 0.15f, TorsoBottom = 0.6f;

        public static readonly HapticBody Body = new HapticBody();
        public static bool noSurfaces, noTouches, noMotion, noTagging, noHeartbeat, noWater, noHits;

        private static bool on, started;
        private static GorillaTagger hooked;
        private static float nextTick, toldAt, testUntil;
        private static string seen, told;

        private static Vector3 lastVelocity;
        private static float fallSpeed, touchedAt, launchedAt, climbedAt;
        private static bool airborne, wasInWater;
        private static GorillaHandClimber climber;

        private static readonly HashSet<int> touching = new HashSet<int>();
        private static readonly float[] weaponLevel = new float[2], weaponUntil = new float[2], clappedAt = new float[2];

        private static bool wasTagged, wasFrozen;
        private static float roomAt, threatAt, threatDistance, nextThreat, nextBeat;
        private static Vector3 threat;

        private static bool Live => on && HapticLink.State == HapticLink.Link.Ready && ToyPlayer.Ready;

        public static void Enable()
        {
            on = true;
            seen = told = null;
            HapticLink.Start();
            Fort.Hurt += Hurt;
        }

        public static void Disable()
        {
            on = false;
            Fort.Hurt -= Hurt;
            if (hooked != null)
                hooked.OnHandTap -= HandTap;
            hooked = null;
            HapticLink.Stop();
            Body.Clear();
            touching.Clear();
            climber = null;
        }

        public static void Update()
        {
            Tell();
            if (!Live)
            {
                started = false;
                return;
            }
            if (!started)
                Begin();

            if (hooked != References.Tagger)
            {
                if (hooked != null)
                    hooked.OnHandTap -= HandTap;
                hooked = References.Tagger;
                hooked.OnHandTap += HandTap;
            }

            WatchMotion();
            WatchWater();
            WatchStatus();

            if (Time.unscaledTime < nextTick)
                return;
            nextTick = Time.unscaledTime + TickSeconds;

            Body.Mix(Time.unscaledTimeAsDouble);
            if (Time.unscaledTime > testUntil)
                AddLasting();
            string message = Body.Message();
            if (message != null)
                HapticLink.Send(message);
        }

        // What was already going on when the suit connects is not something that just happened
        private static void Begin()
        {
            started = true;
            airborne = false;
            lastVelocity = ToyPlayer.Velocity / ToyPlayer.Scale;
            wasInWater = References.Player.InWater;
            wasTagged = References.LocalRig.IsTagged();
            wasFrozen = Frozen;
        }

        private static void AddLasting()
        {
            if (!noMotion)
                AddWind();
            if (!noSurfaces)
                AddZipline();
            if (!noWater)
                AddWater();
            if (!noTagging)
                AddStatus();
            if (!noHits)
                AddWeapons();
            if (!noTouches)
                AddTouches();
            if (!noHeartbeat)
                AddHeartbeat();
            if (HeartRate.SuitBeat())
                Thump(0.3f);
        }

        #region Status

        private static readonly Dictionary<string, string> deviceNames = new Dictionary<string, string>
        {
            ["Vest"] = "vest", ["VestFront"] = "vest", ["VestBack"] = "vest", ["Head"] = "head",
            ["ForearmL"] = "left arm", ["ForearmR"] = "right arm", ["HandL"] = "left hand", ["HandR"] = "right hand",
            ["GloveL"] = "left glove", ["GloveR"] = "right glove", ["FootL"] = "left foot", ["FootR"] = "right foot"
        };

        private static string[] namedDevices;
        private static string deviceText;

        public static string StatusText()
        {
            switch (HapticLink.State)
            {
                case HapticLink.Link.Off:
                    return "Turn on Haptic Suit first.";
                case HapticLink.Link.Connecting:
                    return "Looking for the bHaptics Player.";
                case HapticLink.Link.NoPlayer:
                    return "The bHaptics Player is not running on this PC. Open it and your suit connects by itself.";
            }

            string[] devices = HapticLink.Devices;
            if (devices == namedDevices)
                return deviceText;
            namedDevices = devices;
            string[] names = devices.Where(deviceNames.ContainsKey).Select(device => deviceNames[device]).Distinct().ToArray();
            return deviceText = names.Length == 0 ? "Connected to the bHaptics Player, but no gear is turned on." : $"Connected to your {string.Join(", ", names)}.";
        }

        public static void ShowStatus() => Notifications.SendFormat("cyan", "HAPTICS", StatusText());

        // Gear drops out and comes back while it connects, so only what stays for a moment is worth a message
        private static void Tell()
        {
            string now = StatusText();
            if (now != seen)
            {
                seen = now;
                toldAt = Time.unscaledTime + 1.5f;
            }
            if (seen == told || Time.unscaledTime < toldAt || HapticLink.State == HapticLink.Link.Connecting)
                return;
            told = seen;
            ShowStatus();
        }

        #endregion

        #region Shapes

        private static void Spot(float angle, float height, float spread, float tall, float level, float length, HapticLimb limbs = HapticLimb.None, float delay = 0f, float turn = 0f) =>
            Body.Play(new HapticPulse { start = Time.unscaledTimeAsDouble + delay, length = length, level = level, angle = angle, turn = turn, from = height, to = height, spread = spread, tall = tall, limbs = limbs });

        /// <summary>A ring around the whole vest that moves from one height to another.</summary>
        private static void Ring(float from, float to, float level, float length, HapticLimb limbs = HapticLimb.None, float delay = 0f) =>
            Body.Play(new HapticPulse { start = Time.unscaledTimeAsDouble + delay, length = length, level = level, from = from, to = to, spread = HapticPulse.Whole, tall = 0.45f, limbs = limbs });

        private static void Limb(HapticLimb limbs, float level, float length, float delay = 0f) =>
            Body.Play(new HapticPulse { start = Time.unscaledTimeAsDouble + delay, length = length, level = level, limbs = limbs });

        private static HapticLimb HandAndArm(bool left) => left ? HapticLimb.HandL | HapticLimb.ArmL : HapticLimb.HandR | HapticLimb.ArmR;

        private static float AngleOf(Vector3 way)
        {
            Vector3 front = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up);
            way.y = 0f;
            return front.sqrMagnitude < 0.0001f || way.sqrMagnitude < 0.0001f ? 0f : Vector3.SignedAngle(front, way, Vector3.up);
        }

        private static float HeightOf(Vector3 point) =>
            Mathf.InverseLerp(-TorsoBottom, -TorsoTop, (point.y - ToyPlayer.Head.y) / ToyPlayer.Scale);

        private static Vector3 Chest => ToyPlayer.Head + Vector3.down * (0.35f * ToyPlayer.Scale);

        #endregion

        #region Running, climbing and flying

        private static void HandTap(bool left, Vector3 point, Vector3 normal)
        {
            if (!Live || noSurfaces)
                return;
            float level = Mathf.Lerp(0.25f, 1f, Mathf.InverseLerp(0.3f, 7f, References.Tagger.handTapSpeed));
            Limb(HandAndArm(left), level, 0.1f + 0.08f * level);
            if (level > 0.6f)
                Spot(left ? -90f : 90f, 1f, 50f, 0.35f, level * 0.5f, 0.12f);
        }

        private static void WatchMotion()
        {
            Vector3 velocity = ToyPlayer.Velocity / ToyPlayer.Scale, before = lastVelocity;
            lastVelocity = velocity;
            bool climbing = References.Player.isClimbing;

            GorillaHandClimber now = climbing ? References.Player.CurrentClimber : null;
            if (climbing)
                climbedAt = Time.time;
            if (now != climber)
            {
                climber = now;
                if (now != null && !noSurfaces)
                    Limb(HandAndArm(now.xrNode == XRNode.LeftHand), Mathf.Lerp(0.35f, 1f, before.magnitude / 12f), 0.16f);
            }

            bool held = References.Player.IsHandTouching(true) || References.Player.IsHandTouching(false) || References.Player.BodyOnGround;
            if (held)
                touchedAt = Time.time;

            if (held || climbing || References.Player.InWater)
            {
                if (airborne && held && fallSpeed > 5f && !noMotion)
                {
                    float hard = Mathf.InverseLerp(4f, 20f, fallSpeed);
                    Ring(0f, 0.3f + 0.7f * hard, 0.3f + 0.7f * hard, 0.18f + 0.2f * hard, HapticLimb.Feet);
                }
                airborne = false;
                fallSpeed = 0f;
                return;
            }

            airborne = true;
            fallSpeed = Mathf.Max(0f, -velocity.y);

            // A jump also changes your speed at once, but only right after a hand let go
            Vector3 change = velocity - before;
            if (Time.time > touchedAt + 0.2f && Time.time > climbedAt + 0.3f && change.magnitude > 4f && velocity.magnitude > before.magnitude + 2f)
                Launched(change);
        }

        /// <summary>Something threw you that way, so it hits the other side of your body.</summary>
        public static void Launched(Vector3 change)
        {
            float speed = change.magnitude;
            if (!Live || noMotion || !(speed > 1f) || Time.time < launchedAt + 0.3f)
                return;
            launchedAt = Time.time;
            float level = Mathf.Lerp(0.4f, 1f, speed / 15f), up = change.y / speed;
            if (Mathf.Abs(up) < 0.9f)
                Spot(AngleOf(-change), 0.5f - up * 0.5f, 100f, 0.8f, level, 0.35f);
            if (Mathf.Abs(up) > 0.5f)
                Ring(up > 0f ? 0f : 1f, up > 0f ? 1f : 0f, level * Mathf.Abs(up), 0.35f, up > 0f ? HapticLimb.Feet : HapticLimb.Head);
        }

        private static void AddWind()
        {
            float level = airborne ? Mathf.InverseLerp(8f, 30f, fallSpeed) : 0f;
            if (level <= 0f)
                return;
            Body.Noise(0.25f + 0.55f * level, 0.1f + 0.3f * level);
            Body.Limb(HapticLimb.Feet | HapticLimb.Arms, 0.1f + 0.3f * level);
        }

        private static void AddZipline()
        {
            if (climber == null || References.Player.currentZipline == null)
                return;
            float speed = References.Player.currentZipline.currentSpeed;
            if (speed < 0.5f)
                return;
            bool left = climber.xrNode == XRNode.LeftHand;
            float level = Mathf.Lerp(0.15f, 0.6f, speed / 15f) * (Mathf.Sin(Time.time * 40f) > 0f ? 1f : 0.7f);
            Body.Limb(HandAndArm(left), level);
            Body.Spot(left ? -90f : 90f, 1f, 60f, 0.4f, level * 0.7f);
        }

        #endregion

        #region Water

        private static void WatchWater()
        {
            bool inWater = References.Player.InWater;
            if (inWater == wasInWater)
                return;
            wasInWater = inWater;
            if (noWater)
                return;
            float level = Mathf.Lerp(0.3f, 1f, lastVelocity.magnitude / 12f);
            if (inWater)
                Ring(0f, 1f, level, 0.5f, HapticLimb.Feet);
            else
                Ring(1f, 0f, 0.3f, 0.6f);
        }

        private static void AddWater()
        {
            if (!wasInWater)
                return;
            float speed = Mathf.Clamp01(lastVelocity.magnitude / 6f), level = 0.08f + 0.25f * speed;
            Body.Spot(Mathf.Sin(Time.time * 1.7f) * 180f, 0.5f + 0.4f * Mathf.Sin(Time.time * 1.1f), 90f, 0.7f, level);
            if (References.Player.HeadInWater)
                Body.Head(Mathf.Sin(Time.time * 1.3f) * 75f, 70f, level);
        }

        #endregion

        #region Other players

        private static void AddTouches()
        {
            float scale = ToyPlayer.Scale;
            Vector3 head = ToyPlayer.Head;
            foreach (VRRig rig in Players.ActiveRigs)
            {
                if (rig == null || rig.IsLocal())
                    continue;
                int id = rig.GetInstanceID() * 2;
                float reach = 2f * (scale + rig.scaleFactor);
                bool near = (rig.transform.position - head).sqrMagnitude < reach * reach;
                for (int side = 0; side < 2; side++)
                {
                    Transform hand = side == 0 ? rig.leftHandTransform : rig.rightHandTransform;
                    if (!near || hand == null || !Touch(hand.position, scale, out float angle, out float height, out HapticLimb limb))
                    {
                        touching.Remove(id + side);
                        continue;
                    }
                    bool first = touching.Add(id + side);
                    float level = first ? 0.9f : 0.35f;
                    if (limb == HapticLimb.Head)
                        Body.Head(angle, 40f, level);
                    else if (limb != HapticLimb.None)
                        Body.Limb(limb, level);
                    else
                        Body.Spot(angle, height, 50f, 0.35f, level);
                }
            }
        }

        private static bool Touch(Vector3 hand, float scale, out float angle, out float height, out HapticLimb limb)
        {
            Vector3 head = ToyPlayer.Head, away = (hand - head) / scale;
            angle = AngleOf(away);
            height = HeightOf(hand);
            limb = HapticLimb.None;
            if (away.sqrMagnitude < (0.13f + TouchReach) * (0.13f + TouchReach))
            {
                limb = HapticLimb.Head;
                return true;
            }

            float flat = new Vector2(away.x, away.z).magnitude;
            if (away.y < -TorsoTop + TouchReach && away.y > -TorsoBottom - TouchReach && flat < TorsoRadius + TouchReach)
                return true;

            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                Vector3 mine = ToyPlayer.HandTransform(left).position;
                Vector3 elbow = Vector3.Lerp(mine, head + Vector3.down * (0.15f * scale), 0.5f);
                float along = Mathf.Clamp01(Vector3.Dot(hand - mine, elbow - mine) / Mathf.Max((elbow - mine).sqrMagnitude, 0.0001f));
                if ((hand - Vector3.Lerp(mine, elbow, along)).sqrMagnitude > TouchReach * TouchReach * scale * scale)
                    continue;
                limb = along < 0.25f ? left ? HapticLimb.HandL : HapticLimb.HandR : left ? HapticLimb.ArmL : HapticLimb.ArmR;
                return true;
            }
            return false;
        }

        public static void Clap(bool left, TagEffectsLibrary.EffectType kind)
        {
            int side = left ? 0 : 1;
            if (!Live || noTouches || kind != TagEffectsLibrary.EffectType.HIGH_FIVE && kind != TagEffectsLibrary.EffectType.FIST_BUMP || Time.time < clappedAt[side] + 0.2f)
                return;
            clappedAt[side] = Time.time;
            if (kind == TagEffectsLibrary.EffectType.HIGH_FIVE)
                Limb(HandAndArm(left), 1f, 0.15f);
            else
            {
                Limb(HandAndArm(left), 1f, 0.1f);
                Limb(HandAndArm(left), 0.6f, 0.12f, 0.12f);
            }
        }

        #endregion

        #region Tagging

        private static void WatchStatus()
        {
            if (!iiMenu.Core.Networking.InRoom)
                roomAt = Time.time;
            // Being tagged already when you join is not a hit
            bool settled = Time.time > roomAt + 3f;

            bool tagged = References.LocalRig.IsTagged(), frozen = Frozen;
            if (tagged && !wasTagged && settled && !noTagging)
            {
                if (Time.time < threatAt + 2f && threatDistance < 4f)
                    Spot(AngleOf(threat - Chest), HeightOf(threat), 110f, 0.8f, 1f, 0.3f);
                Ring(1f, 0f, 1f, 0.5f, HapticLimb.All, 0.08f);
                Ring(0f, 1f, 0.6f, 0.4f, HapticLimb.None, 0.45f);
            }
            if (frozen && !wasFrozen && settled && !noTagging)
                Body.Play(new HapticPulse { start = Time.unscaledTimeAsDouble, length = 0.5f, level = 0.9f, from = 0f, to = 1f, spread = HapticPulse.Whole, tall = 1.2f, limbs = HapticLimb.All });
            wasTagged = tagged;
            wasFrozen = frozen;
        }

        private static bool Frozen => References.Tagger.currentStatus == GorillaTagger.StatusEffect.Frozen ||
            ManagerRegistry.GorillaGameManager is GorillaFreezeTagManager freeze && iiMenu.Core.Networking.InRoom && freeze.IsFrozen(NetworkSystem.Instance.LocalPlayer);

        private static void AddStatus()
        {
            if (wasFrozen)
            {
                Body.Noise(0.35f, 0.35f);
                Body.Limb(HapticLimb.All, 0.12f + 0.12f * Mathf.PingPong(Time.time * 9f, 1f));
            }
            else if (References.Tagger.currentStatus == GorillaTagger.StatusEffect.Slowed)
            {
                float level = 0.15f + 0.15f * Mathf.Sin(Time.time * 4f);
                Body.Spot(0f, 0f, HapticPulse.Whole, 0.6f, level);
                Body.Limb(HapticLimb.Feet | HapticLimb.Arms, level);
            }
        }

        private static bool CanTagMe(VRRig rig) => ManagerRegistry.GorillaGameManager switch
        {
            GorillaHuntManager hunt => hunt.IsTargetOf(rig.GetPlayer(), NetworkSystem.Instance.LocalPlayer),
            GorillaTagManager _ => rig.IsTagged(),
            _ => TestDummy.Of(rig) != null && rig.IsTagged()
        };

        private static void AddHeartbeat()
        {
            if (Time.time > nextThreat)
            {
                nextThreat = Time.time + 0.2f;
                float closest = HeartReach;
                if (!wasTagged && !wasFrozen)
                    foreach (VRRig rig in Players.ActiveRigs)
                    {
                        if (rig == null || rig.IsLocal())
                            continue;
                        float distance = (rig.transform.position - ToyPlayer.Head).magnitude;
                        if (distance >= closest || !CanTagMe(rig))
                            continue;
                        closest = distance;
                        threat = rig.transform.position;
                        threatDistance = distance;
                        threatAt = Time.time;
                    }
            }

            if (Time.time > threatAt + 0.3f || Time.time < nextBeat)
                return;
            float near = 1f - threatDistance / HeartReach;
            nextBeat = Time.time + Mathf.Lerp(1f, 0.42f, near);
            Thump(near);
        }

        private static void Thump(float near)
        {
            Spot(-25f, 0.8f, 45f, 0.35f, 0.4f + 0.5f * near, 0.1f);
            Spot(-25f, 0.7f, 45f, 0.35f, 0.25f + 0.35f * near, 0.1f, HapticLimb.None, 0.16f);
        }

        #endregion

        #region Hits, blasts and weapons

        private static void Hurt(FortHit hit)
        {
            // Landing already covers a fall
            if (!Live || noHits || hit.weapon == "Fall" || !(hit.damage > 0f))
                return;
            float level = Mathf.Clamp01(0.45f + hit.damage / 120f);
            Vector3 from = hit.push.sqrMagnitude > 0.01f ? -hit.push : hit.point - Chest;
            if (hit.head)
                Limb(HapticLimb.Head, level, 0.25f);
            Spot(AngleOf(from), hit.head ? 1f : Mathf.Clamp(HeightOf(hit.point), 0.25f, 0.85f), hit.blast ? 120f : 55f, hit.blast ? 0.9f : 0.4f, level, 0.25f);
        }

        public static void Blast(Vector3 position, float radius)
        {
            if (!Live || noHits)
                return;
            Vector3 way = position - Chest;
            float reach = radius * 2.5f, level = 1f - way.magnitude / reach;
            if (!(level > 0f))
                return;
            Spot(AngleOf(way), 0.5f + 0.5f * Mathf.Clamp(way.normalized.y, -1f, 1f), 130f, 1f, 0.3f + 0.7f * level, 0.35f, HapticLimb.Feet);
            if (level > 0.5f)
                Ring(0f, 1f, level * 0.6f, 0.5f, HapticLimb.All, 0.12f);
        }

        /// <summary>An anime move of a friend, felt when it lands next to you.</summary>
        public static void Moment(AnimeMoment moment, Vector3 position, float size)
        {
            if (!Live || noHits)
                return;
            float reach, strength;
            switch (moment)
            {
                case AnimeMoment.BlackFlash: reach = 2.5f; strength = 1f; break;
                case AnimeMoment.Slash: reach = 2.5f; strength = 0.9f; break;
                case AnimeMoment.Burst: reach = 3f; strength = 0.7f; break;
                case AnimeMoment.Haki: reach = 12f; strength = 0.8f; break;
                default: return;
            }
            Vector3 way = position - Chest;
            float level = strength * (1f - way.magnitude / (reach * Mathf.Clamp(size, 1f, 4f)));
            if (level > 0.05f)
                Spot(AngleOf(way), 0.6f, 90f, 0.7f, 0.25f + 0.75f * level, 0.3f, HapticLimb.Head);
        }

        /// <summary>A monster got you.</summary>
        public static void Caught()
        {
            if (!Live || noHits)
                return;
            Body.Play(new HapticPulse { start = Time.unscaledTimeAsDouble, length = 0.5f, level = 1f, from = 0.5f, to = 0.5f, spread = HapticPulse.Whole, tall = 2f, limbs = HapticLimb.All, steady = true });
            Ring(1f, 0f, 0.8f, 0.8f, HapticLimb.All, 0.5f);
        }

        /// <summary>Every shot, swing and move of the menu's own mods also shakes a controller, and that goes to the arm that did it.</summary>
        public static void Weapon(bool left, float felt, float seconds)
        {
            if (!Live || noHits)
                return;
            int side = left ? 0 : 1;
            felt = Mathf.Clamp01(felt * 0.6f);
            weaponLevel[side] = Time.time < weaponUntil[side] ? Mathf.Max(weaponLevel[side], felt) : felt;
            weaponUntil[side] = Mathf.Max(weaponUntil[side], Time.time + Mathf.Clamp(seconds, 0.08f, 1f));
        }

        private static void AddWeapons()
        {
            for (int side = 0; side < 2; side++)
            {
                if (Time.time > weaponUntil[side])
                    continue;
                float level = weaponLevel[side];
                Body.Limb(HandAndArm(side == 0), level);
                if (level > 0.35f)
                    Body.Spot(side == 0 ? -65f : 65f, 1f, 45f, 0.35f, level * 0.7f);
            }
        }

        #endregion

        #region Tests

        private static bool CanTest(float seconds)
        {
            if (!Live)
            {
                ShowStatus();
                return false;
            }
            Body.Clear();
            testUntil = Time.unscaledTime + seconds;
            return true;
        }

        public static void TestVest()
        {
            if (CanTest(3f))
                Body.Play(new HapticPulse { start = Time.unscaledTimeAsDouble, length = 3f, level = 0.8f, turn = 360f, from = 0.5f, to = 0.5f, spread = 50f, tall = 2f, steady = true });
        }

        public static void TestHead()
        {
            if (!CanTest(1f))
                return;
            Limb(HapticLimb.Head, 1f, 0.3f);
            Limb(HapticLimb.Head, 1f, 0.3f, 0.5f);
        }

        public static void TestArms() => TestSides(HapticLimb.ArmL, HapticLimb.ArmR);
        public static void TestHands() => TestSides(HapticLimb.HandL, HapticLimb.HandR);
        public static void TestFeet() => TestSides(HapticLimb.FootL, HapticLimb.FootR);

        private static void TestSides(HapticLimb left, HapticLimb right)
        {
            if (!CanTest(1.6f))
                return;
            Limb(left, 1f, 0.5f);
            Limb(right, 1f, 0.5f, 0.8f);
        }

        #endregion
    }
}
