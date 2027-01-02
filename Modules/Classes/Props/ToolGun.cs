/*
 * ii's Stupid Menu  Modules/Classes/Props/ToolGun.cs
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
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using static iiMenu.Modules.Classes.ToyKit;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes
{
    /// <summary>Puts parts together to a machine that you can sit on. Your game runs yours, and others only see it.</summary>
    public static class ToolGun
    {
        private const string User = "Tool Gun";
        private const float Reach = 14f, Grid = 0.05f;
        private const byte World = ToolPlan.World;

        private enum Tool { Build, Weld, Rope, Move, Freeze, Remove, Remote }
        private static readonly string[] hints = { "Build", "Weld two parts", "Rope", "Move", "Freeze", "Remove", "Remote" };
        private static readonly string[] kinds = { "Plank", "Beam", "Plate", "Block", "Pole", "Ramp", "Wheel", "Thruster", "Balloon", "Seat" };
        private static readonly Color[] colors = { new Color(0.4f, 0.85f, 1f), new Color(1f, 0.75f, 0.25f), new Color(0.9f, 0.75f, 0.5f), new Color(0.75f, 0.5f, 1f), new Color(0.6f, 0.9f, 1f), new Color(1f, 0.35f, 0.3f), new Color(0.5f, 1f, 0.5f) };

        private static ToolMachine own;
        private static GameObject gun, ghost;
        private static MeshRenderer ghostLook;
        private static PropThing gunThing;
        private static int side = -1, tool;
        private static ToolKind kind;
        private static bool triggerHeld, primaryHeld, secondaryHeld, stickHeld;
        private static float yaw;
        public static int Slot;

        // The first thing that was picked with the weld tool or the rope
        private static bool picked;
        private static byte pickedBody;
        private static Vector3 pickedAt;

        private static readonly Dictionary<int, (Vector3 position, Quaternion rotation)> moving = new Dictionary<int, (Vector3, Quaternion)>();
        private static float moveFar;

        private static readonly RaycastHit[] found = new RaycastHit[24];

        public static bool On { get; private set; }

        #region Looks

        public static GameObject GunModel()
        {
            Color32 shell = Rgb(238, 240, 244), dark = Rgb(48, 52, 60), blue = Rgb(70, 190, 255), orange = Rgb(255, 148, 46);
            ToyMesh mesh = new ToyMesh().At(new Vector3(0f, -0.02f, -0.01f), new Vector3(14f, 0f, 0f)).Box(Vector3.zero, new Vector3(0.034f, 0.11f, 0.046f), dark).At(Vector3.zero)
                .Box(new Vector3(0f, 0.055f, 0.05f), new Vector3(0.056f, 0.062f, 0.17f), shell, 0.86f, 0.86f).Box(new Vector3(0f, 0.088f, 0.03f), new Vector3(0.03f, 0.012f, 0.1f), orange)
                .Box(new Vector3(0f, 0.055f, -0.045f), new Vector3(0.048f, 0.052f, 0.03f), dark).Box(new Vector3(0f, 0.055f, -0.0615f), new Vector3(0.036f, 0.034f, 0.004f), blue, glow: true)
                .Tube(new Vector3(0f, 0.055f, 0.13f), new Vector3(0f, 0.055f, 0.24f), 0.013f, 0.013f, dark, 12);
            for (int i = 0; i < 4; i++)
                mesh.Tube(new Vector3(0f, 0.055f, 0.148f + i * 0.022f), new Vector3(0f, 0.055f, 0.157f + i * 0.022f), 0.024f - i * 0.002f, 0.024f - i * 0.002f, i % 2 == 0 ? orange : blue, 14, i % 2 == 1);
            for (int i = 0; i < 3; i++)
                mesh.At(new Vector3(0f, 0.055f, 0.235f), new Vector3(0f, 0f, i * 120f)).Box(new Vector3(0f, 0.022f, 0.012f), new Vector3(0.008f, 0.012f, 0.05f), shell, 1f, 0.5f);
            mesh.At(Vector3.zero).Ball(new Vector3(0f, 0.055f, 0.25f), Vector3.one * 0.012f, blue, 6, 10, true).Box(new Vector3(0f, 0.005f, 0.045f), new Vector3(0.008f, 0.024f, 0.01f), orange)
                .Box(new Vector3(0f, -0.005f, 0.035f), new Vector3(0.008f, 0.006f, 0.06f), dark);
            return mesh.Make("iiMenu_ToolGun", ToyWorld.Root);
        }

        #endregion

        public static void Enable()
        {
            On = true;
            PropNet.Use(User);
            own = new ToolMachine(true);
            Warm("click", "pat", "clang", "stretch", "break", "engine", "swing");
        }

        public static void Disable()
        {
            On = false;
            PutAway();
            Leave(Vector3.zero);
            own?.Remove();
            own = null;
            if (engine != null)
                Object.Destroy(engine.gameObject);
            engine = null;
            foreach (int actor in friends.Keys.ToArray())
                Forget(actor);
            // Others see it go
            dirty = true;
            PropNet.Tell(PropNet.Part.Build, writer => WriteBuild(writer, new ToolPlan()), true);
            PropNet.Drop(User);
        }

        public static void Update()
        {
            PropNet.Update();
            if (!ToyPlayer.Ready || !ToyWorld.Exists || own == null)
                return;
            if (own.TakePopped())
                own.Build(own.Plan);
            own.throttle = own.steer = 0f;
            own.thrusting = false;
            Fallen();

            if (side >= 0 && !ToyPlayer.Grip(side == 0))
                PutAway();
            Ride();
            for (int i = 1; i >= 0 && side < 0; i--)
                if (ToyPlayer.Grip(i == 0) && !ToyGrab.Busy[i])
                    TakeOut(i);
            if (side >= 0)
                Hold(side == 0);
            own.Draw();
            Engine();
        }

        /// <summary>Parts that fell out of the map are gone.</summary>
        private static void Fallen()
        {
            for (int i = 0; i < own.bodies.Count; i++)
                if ((own.bodies[i].transform.position - ToyPlayer.Head).sqrMagnitude > 150f * 150f)
                {
                    own.Remember();
                    int part = own.Plan.parts.FindIndex(one => one.body == i);
                    own.Plan.RemovePart(part);
                    Rebuild();
                    return;
                }
        }

        private static void TakeOut(int hand)
        {
            side = hand;
            ToyGrab.Busy[hand] = true;
            gun = GunModel();
            gunThing = PropNet.Add(PropKind.Tool, Vector3.zero, Quaternion.identity, ToyPlayer.Scale);
            triggerHeld = primaryHeld = secondaryHeld = stickHeld = true;
            Tell();
        }

        private static void PutAway()
        {
            Drop();
            if (side >= 0)
                ToyGrab.Busy[side] = false;
            side = -1;
            picked = false;
            if (gun != null)
                Object.Destroy(gun);
            if (ghost != null)
                Object.Destroy(ghost);
            gun = ghost = null;
            PropNet.Remove(gunThing);
            gunThing = null;
        }

        private static void Tell()
        {
            string text = tool == (int)Tool.Build ? $"{kinds[(int)kind]}\n{own.Plan.parts.Count}/{ToolPlan.MostParts}" : hints[tool];
            ToyWorld.Say(gun.transform.position + Vector3.up * (0.2f * ToyPlayer.Scale), text, colors[tool], 0.35f, 0.5f);
        }

        private static void Say(string text) => ToyWorld.Say(gun.transform.position + Vector3.up * (0.2f * ToyPlayer.Scale), text, new Color(1f, 0.55f, 0.5f), 0.35f, 0.8f);

        /// <summary>The structure is different now, so everyone needs the whole plan again.</summary>
        internal static void Changed()
        {
            serial++;
            dirty = true;
        }

        private static void Rebuild()
        {
            own.Build(own.Plan);
            Changed();
        }

        private static void Hold(bool left)
        {
            float scale = ToyPlayer.Scale;
            ToyPlayer.Hand(left, out Vector3 hand, out Quaternion turn);
            gun.transform.SetPositionAndRotation(hand, turn);
            gun.transform.localScale = Vector3.one * scale;
            PropNet.Hold(gunThing, left, gun.transform);
            gunThing.size = scale;
            Vector3 muzzle = gun.transform.TransformPoint(0f, 0.055f, 0.26f), way = turn * Vector3.forward;

            bool trigger = ToyPlayer.Trigger(left), primary = ToyPlayer.Primary(left), secondary = ToyPlayer.Secondary(left), pressed = trigger && !triggerHeld;
            Vector2 stick = riding ? Vector2.zero : ToyPlayer.Stick(left);
            if (secondary && !secondaryHeld && !riding)
            {
                Drop();
                picked = false;
                tool = (tool + 1) % hints.Length;
                Tell();
                ToyWorld.Play("click", hand, 0.4f);
                ToyPlayer.Vibrate(left, 0.4f, 0.04f);
            }
            if (primary && !primaryHeld)
            {
                if (tool == (int)Tool.Build)
                    kind = (ToolKind)(((int)kind + 1) % kinds.Length);
                tool = (int)Tool.Build;
                Drop();
                picked = false;
                Tell();
                ToyWorld.Play("click", hand, 0.3f, 1.4f);
            }
            bool tilted = Mathf.Abs(stick.x) > 0.6f;
            if (tilted && !stickHeld)
                yaw += Mathf.Sign(stick.x) * 45f;
            (triggerHeld, primaryHeld, secondaryHeld, stickHeld) = (trigger, primary, secondary, tilted);

            if (tool == (int)Tool.Remote)
            {
                own.thrusting |= trigger;
                own.throttle = trigger ? 1f : own.throttle;
                Ghost(false);
                return;
            }
            bool hits = Aim(muzzle, way, out Vector3 point, out Vector3 normal, out int part);
            Vector3 end = hits ? point : muzzle + way * 2f;
            Color color = colors[tool];
            ToyWorld.Trace(muzzle, end, new Color(color.r, color.g, color.b, 0.35f), 0.006f * scale, 0.03f);
            if (picked)
                ToyWorld.Trace(pickedBody == World ? pickedAt : own.bodies[pickedBody].transform.TransformPoint(pickedAt), end, new Color(color.r, color.g, color.b, 0.6f), 0.012f, 0.03f);

            if (tool == (int)Tool.Build)
            {
                Place(hits, point, normal, part, way, pressed);
                return;
            }
            Ghost(false);
            if (tool == (int)Tool.Move)
            {
                Move(pressed, trigger, part, point, muzzle, turn, stick);
                return;
            }
            if (!pressed)
                return;
            if (!hits || part < 0 && tool != (int)Tool.Rope)
            {
                Say("Point at one of your parts");
                return;
            }
            Use(hand, point, part);
        }

        private static void Use(Vector3 hand, Vector3 point, int part)
        {
            ToolPlan plan = own.Plan;
            byte body = part >= 0 ? plan.parts[part].body : World;
            switch ((Tool)tool)
            {
                case Tool.Remove:
                    Vector3 at = own.PartAt(part).position;
                    own.Remember();
                    plan.RemovePart(part);
                    Rebuild();
                    ToyWorld.Play("break", at, 0.35f, 1.3f);
                    ToyWorld.Sparks(at, Vector3.up, colors[tool], 12, 2f);
                    break;
                case Tool.Freeze:
                    HashSet<int> all = plan.Together(body);
                    bool freeze = !plan.bodies[body].frozen;
                    own.Remember();
                    foreach (int one in all)
                    {
                        plan.bodies[one].frozen = freeze;
                        plan.bodies[one].velocity = plan.bodies[one].spin = Vector3.zero;
                    }
                    own.Loosen();
                    Changed();
                    ToyWorld.Say(point, freeze ? "Frozen" : "Loose", colors[tool], 0.5f);
                    ToyWorld.Play("clang", point, 0.3f, freeze ? 1.8f : 1.2f);
                    break;
                default:
                    if (!picked)
                    {
                        picked = true;
                        pickedBody = body;
                        pickedAt = body == World ? point : own.bodies[body].transform.InverseTransformPoint(point);
                        ToyWorld.Play("click", hand, 0.5f);
                        break;
                    }
                    picked = false;
                    if (pickedBody == body)
                    {
                        Say(body == World ? "Point at one of your parts" : "That is already one piece");
                        break;
                    }
                    own.Remember();
                    if (tool == (int)Tool.Weld)
                    {
                        if (!plan.Weld(pickedBody, body))
                        {
                            Say("These can not be welded");
                            break;
                        }
                        Rebuild();
                        ToyWorld.Sparks(point, Vector3.up, colors[tool], 16, 2.5f);
                        ToyWorld.Play("clang", point, 0.4f, 1.3f);
                        break;
                    }
                    Vector3 start = pickedBody == World ? pickedAt : own.bodies[pickedBody].transform.TransformPoint(pickedAt), end = body == World ? point : own.bodies[body].transform.InverseTransformPoint(point);
                    Tie(pickedBody, pickedAt, body, end, Vector3.Distance(start, point) * 1.04f);
                    Rebuild();
                    ToyWorld.Play("stretch", point, 0.3f);
                    break;
            }
            ToyPlayer.Vibrate(side == 0, 0.6f, 0.05f);
        }

        private static void Tie(byte a, Vector3 atA, byte b, Vector3 atB, float length)
        {
            if (own.Plan.Ropes >= ToolPlan.MostRopes)
            {
                Say($"Only {ToolPlan.MostRopes} ropes");
                return;
            }
            if (a == World)
                (a, atA, b, atB) = (b, atB, a, atA);
            own.Plan.links.Add(new ToolPlan.Link { rope = true, a = a, b = b, atA = atA, atB = atB, length = length });
        }

        /// <summary>What the gun points at: the map, or a part of your own.</summary>
        private static bool Aim(Vector3 from, Vector3 way, out Vector3 point, out Vector3 normal, out int part)
        {
            (point, normal, part) = (Vector3.zero, Vector3.up, -1);
            float best = float.MaxValue;
            int count = Physics.RaycastNonAlloc(from, way, found, Reach * Mathf.Max(1f, ToyPlayer.Scale), ToyPlayer.MapMask | ToyPlayer.PropMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = found[i];
                bool prop = hit.collider.gameObject.layer == ToyPlayer.PropLayer;
                int index = prop ? own.PartOf(hit.collider) : -1;
                if (hit.distance >= best || prop && index < 0)
                    continue;
                (best, point, normal, part) = (hit.distance, hit.point, hit.normal, index);
            }
            return best < float.MaxValue;
        }

        #region Building

        private static void Ghost(bool on)
        {
            if (ghost == null)
            {
                if (!on)
                    return;
                ghostLook = Quad("iiMenu_Ghost", ToyWorld.Root, null);
                ghost = ghostLook.gameObject;
                Material glass = Blended(Solid.mainTexture, false);
                glass.color = new Color(1f, 1f, 1f, 0.45f);
                OwnedAssets.Track(ghost, glass);
                ghostLook.sharedMaterial = glass;
            }
            if (ghost.activeSelf != on)
                ghost.SetActive(on);
        }

        /// <summary>Where a new part goes. On another part it lines up with that one.</summary>
        public static void Spot(ToolKind kind, Vector3 point, Vector3 normal, Transform on, Vector3 way, float yaw, out Vector3 position, out Quaternion rotation)
        {
            Vector3 ahead = Vector3.ProjectOnPlane(way, normal);
            if (on != null)
            {
                Vector3 local = on.InverseTransformPoint(point), up = on.InverseTransformDirection(normal);
                Vector3 best = Vector3.zero;
                float most = -1f;
                foreach (Vector3 axis in new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down })
                {
                    Vector3 flat = Vector3.ProjectOnPlane(on.TransformDirection(axis), normal);
                    float fit = Vector3.Dot(flat, ahead.normalized);
                    if (flat.sqrMagnitude > 0.3f && fit > most)
                        (best, most) = (flat, fit);
                }
                ahead = best;
                for (int i = 0; i < 3; i++)
                    if (Mathf.Abs(up[i]) < 0.5f)
                        local[i] = Mathf.Round(local[i] / Grid) * Grid;
                point = on.TransformPoint(local);
            }
            if (ahead.sqrMagnitude < 0.0001f)
                ahead = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.right : Vector3.up);
            rotation = Quaternion.LookRotation(ahead, normal) * Quaternion.Euler(0f, yaw, 0f);
            float high = ToolMachine.Size(kind).y * 0.5f;
            position = point + normal * (kind == ToolKind.Wheel ? high + 0.035f : kind == ToolKind.Balloon ? 0.28f : high);
            if (kind == ToolKind.Balloon)
            {
                position = point + Vector3.up * 1f;
                rotation = Quaternion.identity;
            }
        }

        private static void Place(bool hits, Vector3 point, Vector3 normal, int part, Vector3 way, bool pressed)
        {
            bool needs = kind == ToolKind.Wheel && part < 0;
            Ghost(hits && !needs);
            if (!hits || needs)
            {
                if (pressed)
                    Say(needs ? "Put wheels on one of your parts" : "Too far away");
                return;
            }
            Spot(kind, point, normal, own.PartAt(part), way, yaw, out Vector3 position, out Quaternion rotation);
            ghost.GetComponent<MeshFilter>().sharedMesh = ToolMachine.Shape(kind);
            ghost.transform.SetPositionAndRotation(position, rotation);
            if (!pressed)
                return;
            string problem = Add(own, kind, position, rotation, part, point);
            if (problem != null)
            {
                Say(problem);
                return;
            }
            Changed();
            Tell();
            ToyWorld.Play("pat", position, 0.5f, 0.8f);
            ToyWorld.Sparks(point, normal, colors[0], 8, 1.5f);
            ToyPlayer.Vibrate(side == 0, 0.6f, 0.05f);
        }

        /// <summary>Puts a new part on another one, or alone in the world. Gives what is wrong when it can not.</summary>
        public static string Add(ToolMachine machine, ToolKind kind, Vector3 position, Quaternion rotation, int on, Vector3 point)
        {
            ToolPlan plan = machine.Plan;
            if (plan.parts.Count >= ToolPlan.MostParts)
                return $"Only {ToolPlan.MostParts} parts";
            if (kind == ToolKind.Balloon && plan.Ropes >= ToolPlan.MostRopes)
                return $"Only {ToolPlan.MostRopes} ropes";
            if (plan.bodies.Count > 0 && (position - plan.bodies[0].position).magnitude > 40f)
                return "Too far from your other parts";
            machine.Remember();
            byte host = on >= 0 ? plan.parts[on].body : World;
            bool apart = host == World || kind == ToolKind.Wheel || kind == ToolKind.Balloon;
            if (!apart)
            {
                Transform body = machine.bodies[host].transform;
                Vector3 local = body.InverseTransformPoint(position);
                if (local.magnitude > 12f)
                    return "Too far from your other parts";
                plan.parts.Add(new ToolPlan.Part { kind = kind, body = host, position = local, rotation = Quaternion.Inverse(body.rotation) * rotation });
                machine.Build(plan);
                return null;
            }

            byte index = (byte)plan.bodies.Count;
            // It waits in the air until you make it loose, so you can build in peace
            plan.bodies.Add(new ToolPlan.Body { position = position, rotation = rotation, frozen = host == World ? kind != ToolKind.Balloon : plan.bodies[host].frozen });
            plan.parts.Add(new ToolPlan.Part { kind = kind, body = index });
            if (kind == ToolKind.Wheel)
                plan.links.Add(new ToolPlan.Link { a = host, b = index, atA = machine.bodies[host].transform.InverseTransformPoint(position) });
            else if (kind == ToolKind.Balloon)
                plan.links.Add(host == World
                    ? new ToolPlan.Link { rope = true, a = index, b = World, atA = Vector3.down * 0.22f, atB = point, length = 0.9f }
                    : new ToolPlan.Link { rope = true, a = host, b = index, atA = machine.bodies[host].transform.InverseTransformPoint(point), atB = Vector3.down * 0.22f, length = 0.9f });
            machine.Build(plan);
            return null;
        }

        private static void Move(bool pressed, bool trigger, int part, Vector3 point, Vector3 muzzle, Quaternion turn, Vector2 stick)
        {
            if (pressed)
            {
                if (part < 0)
                {
                    Say("Point at one of your parts");
                    return;
                }
                moveFar = Vector3.Distance(muzzle, point);
                yaw = 0f;
                Vector3 hold = muzzle + turn * Vector3.forward * moveFar;
                foreach (int body in own.Plan.Together(own.Plan.parts[part].body))
                {
                    Transform one = own.bodies[body].transform;
                    moving[body] = (Quaternion.Inverse(turn) * (one.position - hold), Quaternion.Inverse(turn) * one.rotation);
                    own.bodies[body].body.isKinematic = true;
                }
                ToyPlayer.Vibrate(side == 0, 0.6f, 0.06f);
            }
            if (moving.Count == 0)
                return;
            if (!trigger)
            {
                Drop();
                return;
            }
            moveFar = Mathf.Clamp(moveFar + stick.y * 4f * Time.deltaTime, 0.4f, Reach);
            Quaternion turned = turn * Quaternion.Euler(0f, yaw, 0f);
            Vector3 center = muzzle + turn * Vector3.forward * moveFar;
            foreach (KeyValuePair<int, (Vector3 position, Quaternion rotation)> one in moving)
                own.bodies[one.Key].transform.SetPositionAndRotation(center + turned * one.Value.position, turned * one.Value.rotation);
        }

        private static void Drop()
        {
            if (moving.Count == 0)
                return;
            moving.Clear();
            yaw = 0f;
            own.Remember();
            own.Loosen();
        }

        #endregion

        #region Riding

        private static bool riding;
        private static ToolMachine ridden;
        private static int seat;
        private static readonly bool[] gripped = new bool[2];
        private static AudioSource engine;

        private static void Ride()
        {
            bool exit = ToyPlayer.Secondary(false);
            for (int i = 0; i < 2; i++)
            {
                bool grip = ToyPlayer.Grip(i == 0), pressed = grip && !gripped[i];
                gripped[i] = grip;
                if (!pressed || riding || ToyGrab.Busy[i])
                    continue;
                ToyPlayer.Hand(i == 0, out Vector3 hand, out _);
                if (Seat(own, hand) || friends.Values.Any(friend => Seat(friend.machine, hand)))
                {
                    riding = true;
                    exitHeld = true;
                    ToyWorld.Play("pat", hand, 0.6f, 0.7f);
                    ToyPlayer.Vibrate(i == 0, 0.7f, 0.08f);
                    // The same press must not take the tool out
                    ToyGrab.Busy[i] = true;
                    climbed = i;
                }
            }
            if (climbed >= 0 && !gripped[climbed])
            {
                ToyGrab.Busy[climbed] = false;
                climbed = -1;
            }
            if (!riding)
                return;

            Transform place = ridden.PartAt(seat);
            if (place == null || ridden.Plan.parts[seat].kind != ToolKind.Seat || exit && !exitHeld)
            {
                Leave(place != null ? place.position + Vector3.up * (0.9f * Mathf.Max(0.6f, ToyPlayer.Scale)) : ToyPlayer.Head);
                return;
            }
            exitHeld = exit;
            ToyPlayer.Carry(place.TransformPoint(0f, 0.06f + (ToolMachine.SeatHigh - 0.06f) * ToyPlayer.Scale, 0.05f), Vector3.zero);
            if (ridden != own)
                return;
            Vector2 stick = ToyPlayer.Stick(true);
            own.throttle = stick.y;
            own.steer = stick.x;
            own.thrusting |= !ToyGrab.Busy[1] && ToyPlayer.Trigger(false) || !ToyGrab.Busy[0] && ToyPlayer.Trigger(true);
        }

        private static bool exitHeld;
        private static int climbed = -1;

        private static bool Seat(ToolMachine machine, Vector3 hand)
        {
            for (int i = 0; i < machine.Plan.parts.Count; i++)
            {
                if (machine.Plan.parts[i].kind != ToolKind.Seat)
                    continue;
                Transform place = machine.PartAt(i);
                Vector3 above = place.TransformPoint(0f, 0.3f, 0f);
                if ((place.position - hand).magnitude > 0.5f * Mathf.Max(1f, ToyPlayer.Scale))
                    continue;
                bool taken = false;
                foreach ((VRRig rig, string _) in ToyPlayer.Others())
                    taken |= (rig.transform.position - above).magnitude < 0.45f;
                if (taken)
                    continue;
                (ridden, seat) = (machine, i);
                return true;
            }
            return false;
        }

        private static void Leave(Vector3 to)
        {
            if (climbed >= 0)
                ToyGrab.Busy[climbed] = false;
            climbed = -1;
            if (!riding)
                return;
            riding = false;
            ridden = null;
            if (to != Vector3.zero)
                ToyPlayer.Carry(to, Vector3.up * 1.5f);
        }

        private static void Engine()
        {
            float loud = own.thrusting && own.Plan.parts.Any(part => part.kind == ToolKind.Thruster) ? 1f : (own.Plan.links.Any(link => !link.rope) ? Mathf.Clamp01(Mathf.Abs(own.throttle) + Mathf.Abs(own.steer)) * 0.5f : 0f);
            if (engine == null)
            {
                if (loud < 0.05f)
                    return;
                engine = ToyWorld.Speaker("Engine", ToyWorld.Root);
                engine.volume = 0f;
                Loop(engine, "engine");
            }
            if (own.bodies.Count > 0)
                engine.transform.position = own.bodies[0].transform.position;
            engine.volume = Mathf.MoveTowards(engine.volume, loud * 0.4f * ToyWorld.Volume, Time.deltaTime * 2f);
            engine.pitch = Mathf.MoveTowards(engine.pitch, 0.9f + loud * 0.7f, Time.deltaTime * 2f);
        }

        #endregion

        #region Saving

        private static string Folder => $"{PluginInfo.BaseDirectory}/Machines";
        private static string FilePath => $"{Folder}/Machine{Slot + 1}.machine";
        private static readonly byte[] mark = { (byte)'i', (byte)'i', (byte)'T', (byte)'G' };

        public static byte[] ToFile(ToolPlan plan)
        {
            using (MemoryStream stream = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(mark);
                plan.Write(writer);
                return stream.ToArray();
            }
        }

        public static ToolPlan FromFile(byte[] file)
        {
            if (file.Length < 5 || file.Length > ToolPlan.LargestSize || !file.Take(4).SequenceEqual(mark))
                throw new InvalidDataException("This is not a machine file");
            using (MemoryStream stream = new MemoryStream(file, 4, file.Length - 4, false))
            using (BinaryReader reader = new BinaryReader(stream))
                return ToolPlan.Read(reader);
        }

        public static void Save()
        {
            if (own == null || own.Plan.parts.Count == 0)
            {
                ToyPlayer.Error("Build something with the Tool Gun first.");
                return;
            }
            own.Remember();
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes(FilePath, ToFile(own.Plan));
                Libraries.Interface.Notifications.SendFormat("green", "SUCCESS", $"Saved your machine to slot {Slot + 1}.");
            }
            catch (Exception exception)
            {
                Logs.LogError($"Could not save a machine: {exception.Message}");
                ToyPlayer.Error("Could not save the machine.");
            }
        }

        public static void Load()
        {
            ToolPlan plan;
            try
            {
                if (!File.Exists(FilePath))
                {
                    ToyPlayer.Error($"There is no machine in slot {Slot + 1}.");
                    return;
                }
                plan = FromFile(File.ReadAllBytes(FilePath));
            }
            catch (Exception exception) when (exception is IOException || exception is InvalidDataException || exception is UnauthorizedAccessException)
            {
                Logs.LogError($"Could not load a machine: {exception.Message}");
                ToyPlayer.Error("This machine file is broken.");
                return;
            }
            ToyPlayer.TurnOn(User);
            if (own == null || !ToyPlayer.Ready || plan.parts.Count == 0)
                return;
            Leave(Vector3.zero);
            Drop();
            // Ropes to the old map lead nowhere here
            plan.links.RemoveAll(link => link.b == World);
            foreach (ToolPlan.Body body in plan.bodies)
                body.frozen = true;
            Vector3 middle = Vector3.zero;
            float low = float.MaxValue, wide = 0f;
            foreach (ToolPlan.Part part in plan.parts)
            {
                ToolPlan.Body body = plan.bodies[part.body];
                Vector3 at = body.position + body.rotation * part.position, size = ToolMachine.Size(part.kind) * 0.5f;
                Quaternion turn = body.rotation * part.rotation;
                float high = Mathf.Abs((turn * Vector3.right).y) * size.x + Mathf.Abs((turn * Vector3.up).y) * size.y + Mathf.Abs((turn * Vector3.forward).y) * size.z;
                middle += at / plan.parts.Count;
                low = Mathf.Min(low, at.y - high);
            }
            foreach (ToolPlan.Part part in plan.parts)
                wide = Mathf.Max(wide, Vector3.ProjectOnPlane(plan.bodies[part.body].position + plan.bodies[part.body].rotation * part.position - middle, Vector3.up).magnitude);
            Vector3 spot = ToyProp.Ahead(0f, 1.6f + wide, out _);
            plan.Shift(new Vector3(middle.x, low, middle.z), spot + Vector3.up * 0.06f, Quaternion.identity);
            own.Build(plan);
            picked = false;
            Changed();
            ToyWorld.Play("teleport", spot, 0.4f);
        }

        public static void Clear()
        {
            if (own == null || own.Plan.parts.Count == 0)
                return;
            Leave(ToyPlayer.Head);
            Drop();
            picked = false;
            own.Build(new ToolPlan());
            Changed();
        }

        #endregion

        #region Others

        private sealed class Friend
        {
            public readonly ToolMachine machine = new ToolMachine(false);
            public byte serial;
            public bool built;
            public float builtAt;
        }

        private static readonly Dictionary<int, Friend> friends = new Dictionary<int, Friend>();
        private static byte serial;
        private static bool dirty;
        private static float buildAt, allAt;
        private static Vector3[] sentAt = new Vector3[0];
        private static Quaternion[] sentTurn = new Quaternion[0];
        private static bool sentThrust;
        private static readonly List<int> due = new List<int>();

        private static void WriteBuild(BinaryWriter writer, ToolPlan plan)
        {
            writer.Write(serial);
            plan.Write(writer);
        }

        /// <summary>Somebody new is here.</summary>
        public static void ShareAgain() => dirty = true;

        /// <summary>The whole plan when it changed, and then only the pieces that move.</summary>
        public static void Share()
        {
            if (own == null)
                return;
            float now = Time.unscaledTime;
            if (dirty)
            {
                if (now < buildAt)
                    return;
                buildAt = now + 1f;
                dirty = false;
                own.Remember();
                PropNet.Tell(PropNet.Part.Build, writer => WriteBuild(writer, own.Plan), true);
                sentAt = own.Plan.bodies.Select(body => body.position).ToArray();
                sentTurn = own.Plan.bodies.Select(body => body.rotation).ToArray();
                return;
            }
            bool all = now > allAt;
            if (all)
                allAt = now + 2.5f;
            due.Clear();
            for (int i = 0; i < own.bodies.Count && i < sentAt.Length; i++)
            {
                Transform body = own.bodies[i].transform;
                if (!all && (body.position - sentAt[i]).sqrMagnitude < 0.00002f && Quaternion.Angle(body.rotation, sentTurn[i]) < 0.7f)
                    continue;
                (sentAt[i], sentTurn[i]) = (body.position, body.rotation);
                due.Add(i);
            }
            if (due.Count == 0 && sentThrust == own.thrusting)
                return;
            sentThrust = own.thrusting;
            PropNet.Tell(PropNet.Part.Poses, writer =>
            {
                writer.Write(serial);
                writer.Write(own.thrusting);
                writer.Write((byte)due.Count);
                foreach (int i in due)
                {
                    writer.Write((byte)i);
                    ToyNet.Write(writer, sentAt[i]);
                    ToyNet.Write(writer, sentTurn[i]);
                }
            }, false);
        }

        public static void Built(PropNet.Peer peer, BinaryReader reader)
        {
            byte number = reader.ReadByte();
            ToolPlan plan = ToolPlan.Read(reader);
            if (plan.bodies.Any(body => !PropNet.Near(peer, body.position)))
                return;
            if (!friends.TryGetValue(peer.actor, out Friend friend))
                friends[peer.actor] = friend = new Friend();
            // The same one again is for somebody who came later
            if (friend.built && friend.serial == number || Time.unscaledTime < friend.builtAt + 0.3f)
                return;
            (friend.built, friend.serial, friend.builtAt) = (true, number, Time.unscaledTime);
            friend.machine.Build(plan);
        }

        public static void Moved(PropNet.Peer peer, BinaryReader reader)
        {
            if (!friends.TryGetValue(peer.actor, out Friend friend) || reader.ReadByte() != friend.serial)
                return;
            friend.machine.thrusting = reader.ReadBoolean();
            for (int left = Mathf.Min((int)reader.ReadByte(), ToolPlan.MostParts); left > 0; left--)
            {
                int index = reader.ReadByte();
                Vector3 position = ToyNet.ReadPoint(reader);
                Quaternion rotation = ToyNet.ReadRotation(reader);
                if (PropNet.Near(peer, position))
                    friend.machine.Heard(index, position, rotation);
            }
        }

        public static void ShowOthers()
        {
            foreach (Friend friend in friends.Values)
                if (friend.machine.bodies.Count > 0)
                    friend.machine.Follow(Time.deltaTime);
        }

        public static void Forget(int actor)
        {
            if (!friends.TryGetValue(actor, out Friend friend))
                return;
            if (ridden == friend.machine)
                Leave(ToyPlayer.Head);
            friend.machine.Remove();
            friends.Remove(actor);
        }

        #endregion
    }
}
