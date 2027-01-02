/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Play/VbGearPlay.cs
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

using iiMenu.Modules.Classes.Minecraft.Blocks;
using iiMenu.Modules.Classes.Minecraft.Mobs;
using iiMenu.Modules.Classes.Toys;
using GorillaLocomotion;
using GorillaLocomotion.Swimming;
using iiMenu.Core;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Networking;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Minecraft.Play
{
    /// <summary>Throwing and fishing with the hand, the shield, the wings and the totem, and how all of it looks on you and on the others.</summary>
    public static class VbGearPlay
    {
        private const float Pixel = VbWorld.Cell / 16f, TotemTime = 2f, RaiseTime = 0.25f, PearlDamage = 5f;
        private const int WingsOn = 1, WingsOut = 2;

        private sealed class Flight
        {
            public GameObject model;
            public LineRenderer line;
            public Vector3 at, way;
            public float since, angle, next;
            public bool mine;
        }

        private sealed class Wearer
        {
            public GameObject shield, pumpkin;
            public readonly GameObject[] wings = new GameObject[2];
            public Vector3 turn, last, speed;
            public bool seen;
        }

        private static readonly Dictionary<VbMob, Flight> flights = new Dictionary<VbMob, Flight>();
        private static readonly Dictionary<int, Wearer> wearers = new Dictionary<int, Wearer>();
        private static readonly Queue<(Vector3 at, float time)> hands = new Queue<(Vector3, float)>();
        private static readonly Vector3[] bend = new Vector3[17];
        private static WaterVolume[] waters = Array.Empty<WaterVolume>();
        private static Transform root;
        private static ParticleSystem bubbles, sparks, crumbs;
        private static Material lineMaterial;
        private static AudioSource wind;
        private static GameObject offModel, totem;
        private static ushort armed, offShown;
        private static VbMob bobber;
        private static float watersAt, castAt, airSince, raisedAt, totemAt, rest, wearAt, glideTime, guard, guardUntil;
        private static int boost;
        private static Vector3 glide, set;
        private static Vector2 totemOff;
        private static bool hadJump;

        internal static bool Gliding { get; private set; }

        #region On and off
        internal static void Enable(Transform parent)
        {
            root = parent;
            VbThrown.Show = Show;
            VbThrown.Changed = Changed;
            VbThrown.Hidden = Hidden;
            VbThrown.Head = HeadOf;
            VbGear.MapWater = MapWater;
            VbGear.Gliding = () => Gliding;
            VbGear.Launch = (at, actor) => VbThrown.Spawn(VbGear.Rocket, actor, at, new Vector3(Random.Range(-0.02f, 0.02f), 0.05f, Random.Range(-0.02f, 0.02f)) * VbGear.Unit) != null;
            foreach (ushort id in new[] { VbData.FishingRod, VbData.Snowball, VbData.Egg, VbData.EnderPearl, VbData.FireworkRocket, VbData.EnderEye })
                VbData.Item(id).cast = () => Cast(id);
            lineMaterial = new Material(ToyPlayer.SpriteShader);
        }

        internal static void Disable()
        {
            VbThrown.Show = null;
            VbThrown.Changed = VbThrown.Hidden = null;
            VbGear.MapWater = _ => float.NaN;
            VbGear.Gliding = () => false;
            VbGear.Launch = (_, __) => false;
            Gliding = false;
            foreach (Flight flight in flights.Values)
                Drop(flight);
            flights.Clear();
            foreach (Wearer one in wearers.Values)
                Drop(one);
            wearers.Clear();
            VbMusicPlay.Drop(bubbles, sparks, crumbs);
            bubbles = sparks = crumbs = null;
            if (lineMaterial != null)
                Object.Destroy(lineMaterial);
            offModel = totem = null;
            wind = null;
            root = null;
            bobber = null;
            armed = offShown = 0;
            guard = 0f;
            VbGear.Mine = 0;
            VbPumpkin.Mine = false;
            waters = Array.Empty<WaterVolume>();
            watersAt = 0f;
        }

        private static Vector3? HeadOf(int actor)
        {
            if (actor == (VbWorld.Me() & 65535))
                return VbPlayer.Alive ? ToyPlayer.Head : (Vector3?)null;
            VRRig rig = VbNet.RigOf(actor);
            return rig == null ? (Vector3?)null : rig.headMesh.transform.position;
        }

        private static void Drop(Flight flight)
        {
            Kill(flight.model);
            if (flight.line != null)
                Object.Destroy(flight.line.gameObject);
        }

        private static void Drop(Wearer one)
        {
            Kill(one.shield);
            Kill(one.pumpkin);
            Kill(one.wings[0]);
            Kill(one.wings[1]);
        }

        /// <summary>A model out of parts has a mesh of its own.</summary>
        private static void Kill(GameObject model)
        {
            if (model == null)
                return;
            if (model.name == "Root Parts")
                Object.Destroy(model.GetComponent<MeshFilter>().sharedMesh);
            Object.Destroy(model);
        }
        #endregion

        internal static void Update(float step)
        {
            if (root == null)
                return;
            ToyPlayer.Hand(false, out Vector3 hand, out Quaternion rotation);
            Throwing(hand, rotation);
            Flying();
            Shielding();
            VbGear.Mine = !VbPlayer.Alive ? VbGear.Dead : (VbBag.Worn[(int)VbWear.Chest].id != VbData.Elytra ? 0 : Gliding ? WingsOut : WingsOn) + 3 * (VbBag.Held.id == VbData.Shield ? Raised ? 4 : 2 : VbBag.Off[0].id == VbData.Shield ? Raised ? 3 : 1 : 0);
            VbPumpkin.Mine = VbPlayer.Alive && VbBag.Worn[(int)VbWear.Head].id == VbData.CarvedPumpkin;
            Wearers(step);
            Other();
            Totem();
        }

        #region Throwing
        private static bool Cast(ushort id)
        {
            if (id == VbData.FireworkRocket)
            {
                if (!Gliding)
                    return false;
                Send(id, Paid(), ToyPlayer.Head, Vector3.zero, 1);
                boost = VbGear.BurnTime();
                return true;
            }
            if (id == VbData.FishingRod && bobber != null)
            {
                Reel();
                return true;
            }
            if (VbPlayer.Vr)
            {
                armed = id;
                return true;
            }
            Ray ray = VbPlayer.MouseRay();
            Fling(id, ToyPlayer.Head + ray.direction * (0.3f * ToyPlayer.Scale), ray.direction, 1f);
            return true;
        }

        /// <summary>In VR it leaves the hand when the grip opens, where the hand was going, or where it points when it was still.</summary>
        private static void Throwing(Vector3 hand, Quaternion rotation)
        {
            Vector3 body = References.Rigidbody.position;
            hands.Enqueue((hand - body, Time.time));
            while (hands.Count > 2 && hands.Peek().time < Time.time - 0.1f)
                hands.Dequeue();
            ushort held = VbPlayer.Alive && !VbBag.Held.Empty ? VbBag.Held.id : (ushort)0;
            if (bobber != null && held != VbData.FishingRod && Time.time > castAt + 1f)
            {
                castAt = Time.time;
                Send(VbData.FishingRod, default, ToyPlayer.Head, Vector3.zero, 2);
            }
            if (armed == 0)
                return;
            if (held != armed || VbHud.IsOpen || menu != null)
                armed = 0;
            else if (!ToyPlayer.Grip(false))
            {
                ushort id = armed;
                armed = 0;
                (Vector3 at, float time) = hands.Peek();
                Vector3 speed = (hand - body - at) / Mathf.Max(0.02f, Time.time - time) / ToyPlayer.Scale;
                bool still = speed.magnitude < 1f;
                Fling(id, hand, still ? rotation * Vector3.forward : speed.normalized, still ? 1f : Mathf.Clamp(speed.magnitude / 3f, 0.5f, 1f));
            }
        }

        private static VbStack Paid() => VbPlayer.IsCreative ? default : VbBag.TakeHeld();

        private static void Fling(ushort id, Vector3 from, Vector3 way, float power)
        {
            bool rod = id == VbData.FishingRod;
            if (rod && Time.time < castAt + 0.5f)
                return;
            if (rod)
                castAt = Time.time;
            Vector3 along = Vector3.ClampMagnitude(ToyPlayer.Velocity, 8f);
            Send(id, rod ? default : Paid(), from, way * ((rod ? VbGear.CastSpeed : VbGear.ThrowSpeed) * VbGear.Unit * power) + along, 0);
            ToyPlayer.Vibrate(false, 0.6f, 0.05f);
        }

        private static void Send(ushort id, VbStack stack, Vector3 from, Vector3 push, int what) => VbWorld.Do(new VbAction { kind = VbAct.Throw, cell = VbWorld.CellAt(from), value = id, stack = stack, point = from, push = push, id = what });

        private static void Reel()
        {
            VbMobPose pose = bobber.Pose;
            VbSounds.Play("bobber_reel", ToyPlayer.HandTransform(false).position, 0.7f);
            Send(VbData.FishingRod, default, ToyPlayer.Head, Vector3.zero, 1);
            bobber = null;
            castAt = Time.time;
            if (!VbPlayer.IsCreative)
                for (int wear = pose == VbMobPose.Climb ? 5 : pose == VbMobPose.Rooted ? 2 : pose == VbMobPose.Strike ? 1 : 0; wear > 0 && VbBag.Held.id == VbData.FishingRod; wear--)
                    VbPlayer.WearTool();
        }

        internal static ushort InHand(ushort id) => id == VbData.Shield ? (ushort)0 : id == VbData.FishingRod && bobber != null ? VbData.RodOut : id;

        private static float MapWater(Vector3 at)
        {
            if (Time.time >= watersAt)
            {
                watersAt = Time.time + 30f;
                waters = Object.FindObjectsByType<WaterVolume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(water => water.LiquidType == GTPlayer.LiquidType.Water).ToArray();
            }
            // What swims sticks out a little
            at.y -= 0.1f;
            foreach (WaterVolume water in waters)
            {
                if (water == null || !water.gameObject.activeInHierarchy)
                    continue;
                foreach (Collider part in water.volumeColliders)
                    if (part != null && part.enabled && part.bounds.Contains(at) && (part is MeshCollider mesh && !mesh.convex || (part.ClosestPoint(at) - at).sqrMagnitude < 0.0001f))
                        return water.GetSurfaceQueryForPoint(at, out WaterVolume.SurfaceQuery top) ? top.surfacePoint.y : part.bounds.max.y;
            }
            return float.NaN;
        }
        #endregion

        #region What flies
        private static void Show(VbMob mob, Vector3 at)
        {
            if (root == null || !VbTiles.Ready)
                return;
            int what = mob.Flown;
            if (what < 1 || what >= VbGear.Flying.Length)
                return;
            bool floats = what == VbGear.Bobber, own = mob.Owner == (VbWorld.Me() & 65535);
            if (!flights.TryGetValue(mob, out Flight flight))
            {
                flights[mob] = flight = new Flight { at = at, mine = own, since = Time.time, angle = Random.Range(0f, 360f) };
                if (floats)
                {
                    flight.model = VbMesh.PartModel(root, new VbPart(4f, 4f, 8f, 12f, 12f, 8f, VbGear.BobberPicture) { clear = true, uv = Enumerable.Repeat(new Vector4(0f, 0f, 16f, 16f), 6).ToArray() });
                    flight.line = new GameObject("Line").AddComponent<LineRenderer>();
                    flight.line.transform.SetParent(root, false);
                    flight.line.sharedMaterial = lineMaterial;
                    flight.line.useWorldSpace = true;
                    flight.line.positionCount = bend.Length;
                    flight.line.widthMultiplier = 0.006f;
                    flight.line.startColor = flight.line.endColor = new Color32(0, 0, 0, 255);
                }
                else
                    flight.model = VbMesh.ItemModel(VbGear.Flying[what], root);
                if (what < VbGear.FirstCatch)
                    VbSounds.Play(floats ? "bobber_cast" : what == VbGear.Rocket ? "rocket" : "throw", at, 0.5f);
            }
            if (floats && own)
                bobber = mob.Dying ? null : mob;
            if ((at - flight.at).sqrMagnitude > 0.0001f)
                flight.way = at - flight.at;
            flight.at = at;
            bool follows = what == VbGear.Rocket && mob.Pose == VbMobPose.Windup;
            flight.model.SetActive(!follows && !mob.Dying);
            flight.model.transform.SetPositionAndRotation(at, what >= VbGear.FirstCatch ? Quaternion.Euler(0f, Time.time * 120f, 0f) : Quaternion.LookRotation(at - ToyPlayer.Camera.position));
            VbMesh.Tint(flight.model, at);
            if (what == VbGear.Rocket && Time.time >= flight.next)
            {
                flight.next = Time.time + 0.05f;
                Emit(ref sparks, VbGear.SparkPicture, at, new Vector3(Random.Range(-0.3f, 0.3f), -0.8f, Random.Range(-0.3f, 0.3f)), 0.7f, 0.05f, new Color32(255, 240, 200, 255));
            }
            if (!floats)
                return;
            Line(mob.Owner, own, flight);
            Water(mob.Pose, flight);
        }

        /// <summary>From the bobber to the end of the rod, hanging down.</summary>
        private static void Line(int owner, bool own, Flight flight)
        {
            Vector3 hand = default;
            Quaternion rotation = Quaternion.identity;
            float scale = 1f;
            VRRig rig = own ? null : VbNet.RigOf(owner);
            if (own)
            {
                ToyPlayer.Hand(false, out hand, out rotation);
                scale = ToyPlayer.Scale;
            }
            else if (rig != null)
            {
                ToyPlayer.RigHand(rig, false, out hand, out rotation);
                scale = rig.scaleFactor;
            }
            flight.line.enabled = (own || rig != null) && flight.model.activeSelf;
            if (!flight.line.enabled)
                return;
            Vector3 from = flight.at + Vector3.up * (4f * Pixel), way = VbMesh.HeldEnd(hand, rotation, scale) - from;
            for (int i = 0; i < bend.Length; i++)
            {
                float far = i / (bend.Length - 1f);
                bend[i] = from + new Vector3(way.x * far, way.y * (far * far + far) * 0.5f, way.z * far);
            }
            flight.line.SetPositions(bend);
        }

        /// <summary>The bubbles that come closer, and the splash of the bite.</summary>
        private static void Water(VbMobPose pose, Flight flight)
        {
            if (pose != VbMobPose.Windup && pose != VbMobPose.Feed && pose != VbMobPose.Strike || Time.time < flight.next || (flight.at - ToyPlayer.Head).sqrMagnitude > 900f)
                return;
            float top = VbGear.Surface(flight.at), past = Time.time - flight.since;
            if (float.IsNaN(top))
                return;
            flight.next = Time.time + 0.05f;
            flight.angle += Random.Range(-9f, 9f);
            Vector3 middle = new Vector3(flight.at.x, top, flight.at.z);
            float far = pose == VbMobPose.Windup ? 2f + 4f * Mathf.Exp(-past) : pose == VbMobPose.Feed ? 2f * Mathf.Clamp01(1f - past) : 0f;
            Vector3 at = middle + Quaternion.Euler(0f, flight.angle, 0f) * Vector3.forward * (far * VbWorld.Cell);
            for (int i = pose == VbMobPose.Strike ? 2 : 1; i > 0; i--)
                Emit(ref bubbles, VbGear.BubblePicture, at + Flat(0.05f), new Vector3(0f, Random.Range(0.05f, 0.3f), 0f) + Flat(0.15f), Random.Range(0.3f, 0.6f), Random.Range(0.03f, 0.07f), VbMesh.LightAt(at).gamma);
        }

        private static Vector3 Flat(float most) => new Vector3(Random.Range(-most, most), 0f, Random.Range(-most, most));

        private static void Changed(VbMob mob)
        {
            if (!flights.TryGetValue(mob, out Flight flight))
                return;
            flight.since = Time.time;
            if (mob.Pose == VbMobPose.Dying)
                Ended(mob, flight);
            if (mob.Flown != VbGear.Bobber || mob.Pose != VbMobPose.Strike)
                return;
            VbSounds.Play("bobber_splash", flight.at, 0.4f);
            for (int i = 0; i < 12; i++)
                Emit(ref bubbles, VbGear.BubblePicture, flight.at + Flat(0.1f), Vector3.up * Random.Range(0.3f, 0.9f) + Flat(0.4f), 0.5f, 0.06f, VbMesh.LightAt(flight.at).gamma);
            if (flight.mine)
                ToyPlayer.Vibrate(false, 1f, 0.2f);
        }

        private static void Hidden(VbMob mob)
        {
            if (bobber == mob)
                bobber = null;
            if (!flights.TryGetValue(mob, out Flight flight))
                return;
            flights.Remove(mob);
            Drop(flight);
        }

        private static void Ended(VbMob mob, Flight flight)
        {
            flight.at = mob.Position;
            switch (mob.Flown)
            {
                case VbGear.Snow:
                case VbGear.EggShot:
                    for (int i = 0; i < 8; i++)
                        Emit(ref crumbs, VbGear.CrumbPicture, flight.at, Random.insideUnitSphere * 0.8f + Vector3.up * 0.8f, Random.Range(0.3f, 0.7f), Random.Range(0.03f, 0.05f), (mob.Flown == VbGear.Snow ? new Color(0.95f, 1f, 1f) : new Color(0.87f, 0.8f, 0.6f)) * VbMesh.LightAt(flight.at).gamma, 0.5f);
                    break;
                case VbGear.Pearl:
                    for (int i = 0; i < 32; i++)
                    {
                        float bright = Random.Range(0.4f, 1f);
                        Emit(ref sparks, VbGear.SparkPicture, flight.at + Random.insideUnitSphere * 0.3f + Vector3.up * Random.Range(0f, 1f), Random.insideUnitSphere * 0.3f, Random.Range(0.6f, 1.2f), 0.05f, new Color(0.9f * bright, 0.3f * bright, bright));
                    }
                    VbSounds.Play("teleport", flight.at, 0.7f);
                    if (flight.mine && VbPlayer.Alive)
                        Land(flight);
                    break;
                case int what when what >= VbGear.FirstCatch && flight.mine:
                    VbPlayer.Learn(Random.Range(1, 7));
                    break;
            }
        }

        /// <summary>You are where the pearl is, a little off the wall it hit.</summary>
        private static void Land(Flight flight)
        {
            float scale = ToyPlayer.Scale;
            Vector3 back = -flight.way.normalized;
            Gliding = false;
            foreach (Vector3 off in new[] { Vector3.up * 0.7f, Vector3.up * 0.7f + back * 0.4f, back * 0.5f, back })
                if (!Physics.CheckSphere(flight.at + off * scale, 0.25f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                {
                    LocalPlayer.TeleportPlayer(flight.at + off * scale);
                    break;
                }
            VbPlayer.Hurt(PearlDamage, "Fall", Vector3.zero, false);
        }

        private static void Emit(ref ParticleSystem system, int picture, Vector3 at, Vector3 speed, float life, float size, Color color, float gravity = 0f)
        {
            if (!VbTiles.Ready)
                return;
            color.a = 1f;
            VbMusicPlay.Puff(ref system, picture, 400);
            ParticleSystem.MainModule main = system.main;
            main.gravityModifier = gravity;
            system.Emit(new ParticleSystem.EmitParams { position = at, velocity = speed, startLifetime = life, startSize = size, startColor = color }, 1);
        }
        #endregion

        #region The shield
        private static bool Raised => raisedAt > 0f && Time.time >= raisedAt;

        private static void Shielding()
        {
            bool main = VbBag.Held.id == VbData.Shield, off = !main && VbBag.Off[0].id == VbData.Shield;
            bool up = VbPlayer.Alive && !VbHud.IsOpen && menu == null && (main || off && !VbPlayer.Vr ? VbPlayer.Idle : off && ToyPlayer.Grip(true) && !VbPlayer.Climbs(true) && !ToyGrab.Busy[0]);
            if (!up)
                raisedAt = 0f;
            else if (raisedAt <= 0f)
                raisedAt = Time.time + RaiseTime;
        }

        /// <summary>A hit from where you look stops at a shield that is up.</summary>
        internal static bool Blocks(float damage, Vector3 push)
        {
            Vector3 way = Vector3.ProjectOnPlane(push, Vector3.up);
            if (!Raised || way.sqrMagnitude < 0.0001f || Vector3.Dot(way, Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up)) >= 0f)
                return false;
            bool main = VbBag.Held.id == VbData.Shield;
            VbSounds.Play("shield_block", ToyPlayer.HandTransform(!main).position, 0.8f);
            ToyPlayer.Vibrate(!main, 1f, 0.1f);
            for (int wear = damage >= 3f ? 1 + (int)damage : 0; wear > 0 && (main ? VbBag.Held : VbBag.Off[0]).id == VbData.Shield; wear--)
                if (main)
                    VbPlayer.WearTool();
                else if (VbBag.WearOff(1))
                {
                    VbSounds.Play("break_wood", ToyPlayer.HandTransform(true).position, 0.7f);
                    VbHud.Say("Your shield broke");
                }
            return true;
        }

        // The plate looks along forward, and the middle of the model is where the hand is
        internal static readonly VbPart[] ShieldParts =
        {
            new VbPart(2f, 3f, 10.5f, 14f, 19f, 11.5f, VbGear.ShieldFront, VbGear.ShieldFront, VbGear.ShieldFront, -1, VbGear.ShieldFront, VbGear.ShieldBack) { uv = new[] { new Vector4(0f, 0f, 1f, 16f), new Vector4(0f, 0f, 1f, 16f), new Vector4(0f, 0f, 12f, 1f), default, new Vector4(0f, 0f, 12f, 16f), new Vector4(0f, 0f, 12f, 16f) } },
            new VbPart(2f, -3f, 10.5f, 14f, 3f, 11.5f, VbGear.ShieldFrontLow, VbGear.ShieldFrontLow, -1, VbGear.ShieldFrontLow, VbGear.ShieldFrontLow, VbGear.ShieldBackLow) { uv = new[] { new Vector4(0f, 0f, 1f, 6f), new Vector4(0f, 0f, 1f, 6f), default, new Vector4(0f, 5f, 12f, 6f), new Vector4(0f, 0f, 12f, 6f), new Vector4(0f, 0f, 12f, 6f) } },
            new VbPart(7f, 5f, 4.5f, 9f, 11f, 10.5f, VbGear.ShieldGrip) { uv = new[] { new Vector4(0f, 0f, 6f, 6f), new Vector4(0f, 0f, 6f, 6f), new Vector4(8f, 0f, 10f, 6f), new Vector4(8f, 0f, 10f, 6f), new Vector4(6f, 0f, 8f, 6f), new Vector4(6f, 0f, 8f, 6f) } }
        };
        #endregion

        #region The wings
        // The middle of the model is at the shoulder, and the wing hangs down from there to the other side
        internal static VbPart[] WingParts(bool right)
        {
            Vector4[] Cut(float tall)
            {
                Vector4 seen = new Vector4(0f, 0f, 10f, tall), turned = new Vector4(10f, 0f, 0f, tall);
                return new[] { seen, seen, seen, seen, right ? seen : turned, right ? turned : seen };
            }
            float from = right ? -3f : 7f, deep = right ? 8.2f : 8f;
            return new[]
            {
                new VbPart(from, -8.6f, deep, from + 12f, 9f, deep, VbGear.WingTop) { clear = true, uv = Cut(16f) },
                new VbPart(from, -13f, deep, from + 12f, -8.6f, deep, VbGear.WingLow) { clear = true, uv = Cut(4f) }
            };
        }

        internal static bool OnFloor(Vector3 head) => Physics.CheckSphere(head + Vector3.down * (0.45f * ToyPlayer.Scale), 0.15f * ToyPlayer.Scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) || !float.IsNaN(VbGear.Surface(head + Vector3.down * (0.3f * ToyPlayer.Scale)));

        private static void Flying()
        {
            bool jump = VbPlayer.Vr ? ToyPlayer.Primary(false) : !Casting.Typing && Keyboard.current?.spaceKey.isPressed == true, pressed = jump && !hadJump && menu == null && !VbHud.IsOpen;
            hadJump = jump;
            VbStack wings = VbBag.Worn[(int)VbWear.Chest];
            bool can = VbPlayer.Alive && wings.id == VbData.Elytra && wings.wear < wings.Item.durability - 1, floor = false;
            Vector3 head = ToyPlayer.Head;
            if (can)
            {
                floor = References.Player.IsHandTouching(true) || References.Player.IsHandTouching(false) || VbPlayer.Climbs(true) || VbPlayer.Climbs(false) || OnFloor(head);
                if (floor || airSince <= 0f)
                    airSince = floor ? 0f : Time.time;
            }
            if (Gliding && (!can || floor))
            {
                Gliding = false;
                float fell = -set.y, now = ToyPlayer.Velocity.y;
                if (can && fell > 5f && now > -fell * 0.5f)
                    Hit(VbBody.FallDamage(fell * fell / (2f * Mathf.Max(1f, -Physics.gravity.y)) / Mathf.Max(0.1f, ToyPlayer.Scale)), "Fall");
            }
            else if (!Gliding && !VbPlayer.Flying && can && pressed && airSince > 0f && Time.time > airSince + 0.15f)
            {
                Gliding = true;
                glide = ToyPlayer.Velocity / VbGear.Unit;
                set = ToyPlayer.Velocity;
                boost = 0;
                rest = glideTime = 0f;
                wearAt = Time.time + 1f;
            }
            Wind();
        }

        private static void Hit(float damage, string cause)
        {
            if (damage > 0.5f)
                VbPlayer.Hurt(damage, cause, Vector3.zero, false);
        }

        /// <summary>The speed for this frame. What the walls took away since the last one is a crash.</summary>
        internal static Vector3 Glide(float step)
        {
            Vector3 now = ToyPlayer.Velocity;
            float lost = (new Vector2(set.x, set.z).magnitude - new Vector2(now.x, now.z).magnitude) / VbGear.Unit;
            if (lost > 0.1f)
            {
                glide = now / VbGear.Unit;
                Hit(VbGear.Crash(lost), "Wall");
                if (!Gliding || !VbPlayer.Alive)
                    return now;
            }
            glideTime += step;
            for (rest += step * 20f; rest >= 1f; rest--)
            {
                glide = VbGear.Glide(glide, ToyPlayer.Camera.forward);
                if (boost > 0)
                {
                    boost--;
                    glide = VbGear.Boost(glide, ToyPlayer.Camera.forward);
                }
            }
            if (Time.time >= wearAt)
            {
                wearAt = Time.time + 1f;
                if (!VbPlayer.IsCreative)
                    VbBag.WearPart((int)VbWear.Chest, 1);
            }
            return set = glide * VbGear.Unit;
        }

        private static void Wind()
        {
            float loud = Gliding ? Mathf.Clamp01(glide.sqrMagnitude / 4f) * Mathf.Clamp01(glideTime - 1f) : 0f;
            if (loud <= 0f)
            {
                if (wind != null && wind.isPlaying)
                    wind.Stop();
                return;
            }
            if (wind == null)
            {
                wind = ToyWorld.Speaker("Elytra", root);
                wind.spatialBlend = 0f;
                wind.loop = true;
            }
            if (!wind.isPlaying && (wind.clip = VbSounds.Clip("elytra")) != null)
                wind.Play();
            wind.volume = loud * VbSounds.Volume;
            wind.pitch = loud > 0.8f ? 1f + (loud - 0.8f) : 1f;
        }
        #endregion

        #region On the body
        private static void Wearers(float step)
        {
            if (!VbTiles.Ready)
                return;
            foreach (Wearer one in wearers.Values)
                one.seen = false;
            if (VbGear.Mine > 0 && VbGear.Mine != VbGear.Dead)
                Wear(-1, References.LocalRig, VbGear.Mine, step);
            foreach (KeyValuePair<int, int> one in VbGear.Others)
                if ((one.Value > 0 || VbPumpkin.Others.Contains(one.Key)) && one.Value != VbGear.Dead && VbNet.RigOf(one.Key) is VRRig rig && rig != null)
                    Wear(one.Key, rig, one.Value, step);
            int gone = 0;
            foreach (KeyValuePair<int, Wearer> one in wearers)
                if (!one.Value.seen)
                    gone = one.Key;
            if (gone == 0)
                return;
            Drop(wearers[gone]);
            wearers.Remove(gone);
        }

        private static void Wear(int actor, VRRig rig, int what, float step)
        {
            if (!wearers.TryGetValue(actor, out Wearer one))
                wearers[actor] = one = new Wearer { last = rig.transform.position, turn = new Vector3(15f, 0f, -15f) };
            one.seen = true;
            float scale = Mathf.Max(0.05f, rig.scaleFactor);
            int wings = what % 3, shield = what / 3;
            bool left = (shield & 1) != 0, up = shield > 2;
            Vector3 hand = default;
            Quaternion rotation = Quaternion.identity;
            if (shield > 0 && shield < 5)
                if (actor < 0)
                    ToyPlayer.Hand(left, out hand, out rotation);
                else if (!ToyPlayer.RigHand(rig, left, out hand, out rotation))
                    shield = 0;
            if (shield > 0 && shield < 5)
            {
                one.shield ??= VbMesh.PartModel(root, ShieldParts);
                float out1 = left ? -1f : 1f;
                // It hangs at the side of the arm until it is raised
                one.shield.transform.SetPositionAndRotation(hand, rotation * (up ? Quaternion.identity : Quaternion.Euler(0f, out1 * 80f, 0f)));
                one.shield.transform.localScale = Vector3.one * (0.8f * scale);
                VbMesh.Tint(one.shield, hand);
            }
            else if (one.shield != null)
            {
                Kill(one.shield);
                one.shield = null;
            }

            if (actor >= 0 && VbPumpkin.Others.Contains(actor) && rig.headMesh != null)
            {
                Transform head = rig.headMesh.transform;
                one.pumpkin ??= VbMesh.PartModel(root, new VbPart(0f, 0f, 0f, 16f, 16f, 16f, VbPlants.PumpkinSide, VbPlants.PumpkinSide, VbPlants.PumpkinTop, VbPlants.PumpkinTop, VbPlants.PumpkinSide, VbPumpkin.CarvedFace));
                one.pumpkin.transform.SetPositionAndRotation(head.position + head.up * (0.04f * scale), head.rotation * Quaternion.Euler(0f, 180f, 0f));
                one.pumpkin.transform.localScale = Vector3.one * (0.7f * scale);
                VbMesh.Tint(one.pumpkin, head.position);
            }
            else if (one.pumpkin != null)
            {
                Kill(one.pumpkin);
                one.pumpkin = null;
            }

            if (wings == 0)
            {
                for (int i = 0; i < 2; i++)
                {
                    Kill(one.wings[i]);
                    one.wings[i] = null;
                }
                return;
            }
            Vector3 place = rig.transform.position;
            one.speed = actor < 0 ? ToyPlayer.Velocity : Vector3.Lerp(one.speed, (place - one.last) / Mathf.Max(step, 0.001f), 1f - Mathf.Exp(-8f * step));
            one.last = place;
            one.turn = Vector3.Lerp(one.turn, Spread(wings == WingsOut, one.speed), 1f - Mathf.Pow(0.9f, step * 20f));
            Transform middle = rig.headMesh != null ? rig.headMesh.transform : rig.transform;
            Quaternion body = Quaternion.Euler(0f, rig.transform.eulerAngles.y, 0f);
            Vector3 neck = middle.position + body * new Vector3(0f, -0.12f, -0.17f) * scale;
            for (int i = 0; i < 2; i++)
            {
                one.wings[i] ??= VbMesh.PartModel(root, WingParts(i == 1));
                Place(one.wings[i].transform, i == 1, neck, body, one.turn, 0.7f * scale);
                VbMesh.Tint(one.wings[i], neck);
            }
        }

        /// <summary>How far the left wing is turned around x, y and z, in degrees. Falling steeply folds them.</summary>
        internal static Vector3 Spread(bool flies, Vector3 speed)
        {
            float open = !flies ? 0f : speed.y < 0f ? 1f - Mathf.Pow(-speed.normalized.y, 1.5f) : 1f;
            return new Vector3(Mathf.Lerp(15f, 20f, open), 0f, Mathf.Lerp(-15f, -90f, open));
        }

        internal static void Place(Transform wing, bool right, Vector3 neck, Quaternion body, Vector3 turn, float scale)
        {
            float side = right ? 1f : -1f;
            wing.SetPositionAndRotation(neck + body * Vector3.right * (side * 5f * Pixel * scale), body * Quaternion.AngleAxis(turn.z * -side, Vector3.forward) * Quaternion.AngleAxis(turn.y * -side, Vector3.up) * Quaternion.AngleAxis(turn.x, Vector3.right));
            wing.localScale = Vector3.one * scale;
        }

        /// <summary>What is in the left hand, when it is not a shield.</summary>
        private static void Other()
        {
            ushort id = !VbPlayer.Alive || VbBag.Off[0].Empty || VbBag.Off[0].id == VbData.Shield ? (ushort)0 : VbBag.Off[0].id;
            if (id != offShown)
            {
                Kill(offModel);
                offModel = id == 0 ? null : new GameObject("Left");
                offShown = id;
                if (id != 0)
                {
                    offModel.transform.SetParent(root, false);
                    VbMesh.HeldModel(id, offModel.transform, true);
                }
            }
            if (offModel == null)
                return;
            ToyPlayer.Hand(true, out Vector3 hand, out Quaternion rotation);
            offModel.transform.SetPositionAndRotation(hand, rotation);
            offModel.transform.localScale = Vector3.one * ToyPlayer.Scale;
        }
        #endregion

        #region The totem
        /// <summary>With a totem in a hand you live on with half a heart.</summary>
        internal static bool Revive()
        {
            if (VbBag.Held.id == VbData.Totem)
                VbBag.TakeHeld();
            else if (VbBag.Off[0].id == VbData.Totem)
            {
                VbBag.Off[0] = default;
                VbBag.Tell();
            }
            else
                return false;
            VbPlayer.Body.Health = 1f;
            VbPlayer.Body.Effects.Clear();
            VbPlayer.Body.Effects.Add(VbEffect.Regeneration, 2, 45f);
            VbPlayer.Body.Effects.Add(VbEffect.FireResistance, 1, 40f);
            guard = 8f;
            guardUntil = Time.time + 5f;
            VbSounds.Play("totem", ToyPlayer.Head);
            Kill(totem);
            totem = VbMesh.ItemModel(VbData.Totem, root);
            totemAt = Time.time;
            totemOff = new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f));
            return true;
        }

        /// <summary>The totem's absorption goes before your health does.</summary>
        internal static float Absorb(float damage)
        {
            if (Time.time >= guardUntil)
                guard = 0f;
            float taken = Mathf.Min(guard, damage);
            guard -= taken;
            return damage - taken;
        }

        private static void Totem()
        {
            if (totem == null)
                return;
            float time = (Time.time - totemAt) / TotemTime;
            if (time >= 1f)
            {
                Kill(totem);
                totem = null;
                return;
            }
            Transform eye = ToyPlayer.Camera;
            Pop(time, totemOff, out Vector3 at, out Quaternion turn, out float size);
            totem.transform.SetPositionAndRotation(eye.position + eye.rotation * at * ToyPlayer.Scale, eye.rotation * turn);
            totem.transform.localScale = Vector3.one * (size * ToyPlayer.Scale);
            if (time > 0.75f)
                return;
            for (int i = 0; i < 4; i++)
                Emit(ref sparks, VbGear.SparkPicture, ToyPlayer.Head + Vector3.down * (0.3f * ToyPlayer.Scale) + Random.insideUnitSphere * 0.3f, Random.onUnitSphere * Random.Range(0.5f, 1.5f) + Vector3.up * 0.5f, Random.Range(1f, 2f), Random.Range(0.03f, 0.06f),
                    Random.value < 0.25f ? new Color(0.6f + Random.value * 0.2f, 0.4f + Random.value * 0.3f, Random.value * 0.2f) : new Color(0.1f + Random.value * 0.2f, 0.4f + Random.value * 0.3f, Random.value * 0.2f), 0.15f);
        }

        /// <summary>Where the big totem is in front of the eyes at a time from 0 to 1. The curve is the one of Minecraft.</summary>
        internal static void Pop(float time, Vector2 off, out Vector3 at, out Quaternion turn, out float size)
        {
            float two = time * time, three = time * two, wave = (10.25f * three * two - 24.95f * two * two + 25.5f * three - 13.8f * two + 4f * time) * Mathf.PI, aside = Mathf.Abs(Mathf.Sin(wave * 2f)), tilt = 6f * Mathf.Cos(time * 8f);
            at = new Vector3(off.x * aside * 0.3f, off.y * aside * 0.2f, 1.2f);
            turn = Quaternion.AngleAxis(900f * Mathf.Abs(Mathf.Sin(wave)), Vector3.up) * Quaternion.AngleAxis(tilt, Vector3.right) * Quaternion.AngleAxis(tilt, Vector3.forward);
            size = (50f + 175f * Mathf.Sin(wave)) / 225f * 0.7f;
        }
        #endregion
    }
}
