/*
 * ii's Stupid Menu  Modules/Classes/Props/Fishing.cs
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

using iiMenu.Modules.Classes.Gore;
using iiMenu.Modules.Classes.Toys;
using GorillaLocomotion;
using GorillaLocomotion.Swimming;
using iiMenu.Core;
using System;
using System.Collections.Generic;
using UnityEngine;
using static iiMenu.Modules.Classes.Toys.ToyKit;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Props
{
    /// <summary>The rod as everybody sees it. It bends to what hangs on it and draws its own line.</summary>
    public sealed class RodBody : MonoBehaviour
    {
        public const float Length = 1.45f;
        private Mesh mesh;
        private Vector3[] rest, bent;
        private LineRenderer line;
        private Transform crank;
        private Vector3 load, tip;
        private float turned;

        public Vector3 Tip => transform.TransformPoint(tip);
        public Transform Crank => crank;

        internal void Take(Mesh shape, LineRenderer wire, Transform handle)
        {
            (mesh, line, crank) = (shape, wire, handle);
            rest = shape.vertices;
            bent = (Vector3[])rest.Clone();
            tip = new Vector3(0f, 0.016f, Length);
        }

        public void Turn(float angle)
        {
            turned = (turned + angle) % 360f;
            crank.localRotation = Quaternion.Euler(turned, 0f, 0f);
        }

        /// <summary>Bends it to a place, from 0 to 1, and hangs the line from its tip to there.</summary>
        public void Show(Vector3 end, float pull, float slack, float delta)
        {
            Vector3 way = transform.InverseTransformDirection(end - transform.TransformPoint(0f, 0f, Length)).normalized;
            way.z = Mathf.Min(way.z, 0f) * 0.6f;
            load = Vector3.Lerp(load, way * Mathf.Clamp01(pull), 1f - Mathf.Exp(-14f * delta));
            for (int i = 0; i < rest.Length; i++)
            {
                float along = Mathf.Clamp01((rest[i].z - 0.18f) / (Length - 0.18f));
                bent[i] = rest[i] + load * (0.62f * along * along);
            }
            mesh.SetVertices(bent);
            tip = new Vector3(0f, 0.016f, Length) + load * 0.62f;

            Vector3 from = Tip;
            float sag = Vector3.Distance(from, end) * 0.1f * slack;
            for (int i = 0; i < line.positionCount; i++)
            {
                float t = i / (line.positionCount - 1f);
                line.SetPosition(i, Vector3.Lerp(from, end, t) + Vector3.down * (sag * 4f * t * (1f - t)));
            }
            line.widthMultiplier = 0.0032f * transform.lossyScale.x;
        }
    }

    /// <summary>Cast into the water of a map, feel the bite in your controller and reel it in.</summary>
    public static class Fishing
    {
        private const string User = "Fishing Rod";
        private const float Hangs = 0.32f, LongestLine = 32f, ReelSpeed = 2.7f, HookTime = 1.7f;
        private const int MostFish = 8;
        private enum State { Hang, Air, Lie, Float, Fight, Landed }

        private static GameObject rod, bobber;
        private static RodBody body;
        private static PropThing rodThing, bobberThing;
        private static int side = -1;
        private static State state;
        private static Vector3 at, velocity, lastTip, tipSpeed;
        private static bool triggerHeld, armed, cranking, dipped;
        private static float biteAt, biteUntil, nibbleAt, dip, reeled, crankAngle, soundAt, buzzAt;
        private static int nibbles;

        // The fish on the line
        private static Fish hooked;
        private static Vector3 swims;
        private static float strength, stamina, tension, runUntil, restUntil, slackFor;

        private sealed class Fish
        {
            public int kind;
            public float size;
            public GameObject model;
            public FishBody look;
            public PropThing thing;
            public Vector3 velocity;
            public bool held, rests;
            public float landedAt, flopAt;
            public readonly ToyGrab grab = new ToyGrab();
        }

        private static readonly List<Fish> loose = new List<Fish>();

        #region Looks

        public static GameObject RodModel()
        {
            Color32 cork = Rgb(206, 166, 112), blank = Rgb(34, 42, 58), wrap = Rgb(196, 52, 46), metal = Rgb(178, 184, 192), dark = Rgb(44, 46, 52);
            ToyMesh mesh = new ToyMesh().Tube(new Vector3(0f, 0f, -0.2f), new Vector3(0f, 0f, -0.05f), 0.0155f, 0.0145f, cork, 12).Tube(new Vector3(0f, 0f, -0.05f), new Vector3(0f, 0f, 0.05f), 0.0125f, 0.0125f, dark, 12)
                .Tube(new Vector3(0f, 0f, 0.05f), new Vector3(0f, 0f, 0.17f), 0.0145f, 0.0105f, cork, 12).Ball(new Vector3(0f, 0f, -0.2f), new Vector3(0.018f, 0.018f, 0.012f), dark, 6, 12);
            const int parts = 20;
            float Thick(float z) => Mathf.Lerp(0.0078f, 0.0019f, (z - 0.17f) / (RodBody.Length - 0.17f));
            for (int i = 0; i < parts; i++)
            {
                float a = Mathf.Lerp(0.17f, RodBody.Length, i / (float)parts), b = Mathf.Lerp(0.17f, RodBody.Length, (i + 1f) / parts);
                mesh.Tube(Vector3.forward * a, Vector3.forward * b, Thick(a), Thick(b), blank, 7, caps: i == parts - 1);
            }
            for (int i = 0; i < 6; i++)
            {
                float z = Mathf.Lerp(0.36f, RodBody.Length - 0.004f, Mathf.Pow(i / 5f, 0.8f)), ring = Mathf.Lerp(0.017f, 0.0055f, i / 5f);
                mesh.Tube(Vector3.forward * (z - 0.012f), Vector3.forward * (z + 0.012f), Thick(z) + 0.0012f, Thick(z) + 0.0012f, wrap, 7);
                Vector3 middle = new Vector3(0f, Thick(z) + ring + 0.002f, z);
                for (int part = 0; part < 9; part++)
                {
                    Vector3 P(int n) => middle + new Vector3(Mathf.Sin(n * Mathf.PI * 2f / 9f), Mathf.Cos(n * Mathf.PI * 2f / 9f), 0f) * ring;
                    mesh.Tube(P(part), P(part + 1), 0.0013f, 0.0013f, metal, 4, caps: false);
                }
            }
            // The reel hangs under the handle
            mesh.Tube(new Vector3(0f, -0.012f, 0f), new Vector3(0f, -0.06f, 0f), 0.006f, 0.008f, metal).Tube(new Vector3(-0.022f, -0.082f, 0f), new Vector3(0.022f, -0.082f, 0f), 0.033f, 0.033f, Rgb(228, 236, 240), 16)
                .Tube(new Vector3(-0.028f, -0.082f, 0f), new Vector3(-0.021f, -0.082f, 0f), 0.041f, 0.041f, wrap, 18).Tube(new Vector3(0.021f, -0.082f, 0f), new Vector3(0.03f, -0.082f, 0f), 0.041f, 0.039f, wrap, 18)
                .Tube(new Vector3(0.03f, -0.082f, 0f), new Vector3(0.036f, -0.082f, 0f), 0.016f, 0.013f, metal, 12);
            GameObject made = mesh.Make("iiMenu_Rod", ToyWorld.Root);
            Mesh shape = mesh.Build(true);
            OwnedAssets.Track(made, shape);
            made.GetComponent<MeshFilter>().sharedMesh = shape;

            GameObject handle = new ToyMesh().Tube(Vector3.zero, Vector3.right * 0.014f, 0.006f, 0.006f, metal).Tube(new Vector3(0.011f, 0.004f, 0f), new Vector3(0.011f, 0.056f, 0f), 0.005f, 0.004f, metal).Tube(new Vector3(0.01f, 0.054f, 0f), new Vector3(0.05f, 0.054f, 0f), 0.009f, 0.0105f, dark, 10).Make("Crank", made.transform);
            handle.transform.localPosition = new Vector3(0.034f, -0.082f, 0f);

            LineRenderer line = new GameObject("Line").AddComponent<LineRenderer>();
            line.transform.SetParent(made.transform, false);
            line.sharedMaterial = Painted;
            line.startColor = line.endColor = new Color(0.94f, 0.97f, 1f, 0.85f);
            line.positionCount = 12;
            line.useWorldSpace = true;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            made.AddComponent<RodBody>().Take(shape, line, handle.transform);
            return made;
        }

        public static GameObject BobberModel()
        {
            ToyMesh mesh = new ToyMesh().Tube(new Vector3(0f, 0.016f, 0f), new Vector3(0f, 0.052f, 0f), 0.0028f, 0.002f, Rgb(250, 232, 90), 7);
            // Two halves of one ball
            for (int ring = 0; ring < 10; ring++)
            {
                float a = Mathf.PI * ring / 10f, b = Mathf.PI * (ring + 1) / 10f;
                mesh.Tube(Vector3.up * (Mathf.Cos(a) * 0.022f), Vector3.up * (Mathf.Cos(b) * 0.022f), Mathf.Sin(a) * 0.022f, Mathf.Sin(b) * 0.022f, ring < 5 ? Rgb(232, 44, 40) : Rgb(248, 248, 244), 16, caps: false);
            }
            mesh.Tube(new Vector3(0f, -0.02f, 0f), new Vector3(0f, -0.036f, 0f), 0.003f, 0.002f, Rgb(60, 62, 68), 7);
            return mesh.Make("iiMenu_Bobber", ToyWorld.Root);
        }

        public static void Forget(int actor) { }

        public static void ShowOthers()
        {
            foreach (PropNet.Peer peer in PropNet.Peers.Values)
            {
                PropThing held = null, floats = null;
                foreach (PropThing thing in peer.things)
                    if (thing.kind == PropKind.Rod)
                        held = thing;
                    else if (thing.kind == PropKind.Bobber)
                        floats = thing;
                if (held == null || held.model == null || !held.model.TryGetComponent(out RodBody look))
                    continue;
                Vector3 end = floats != null && floats.model != null ? floats.model.transform.position : look.Tip;
                look.Show(end, Mathf.Min((int)held.extra, 100) * 0.01f, held.extra > 10 ? 0f : 1f, Time.deltaTime);
            }
        }

        #endregion

        public static void Enable()
        {
            PropNet.Use(User);
            Water.Look();
            Warm("water", "click", "swing", "twang", "pat");
        }

        public static void Disable()
        {
            PutAway();
            foreach (Fish fish in loose)
                Remove(fish);
            loose.Clear();
            PropNet.Drop(User);
        }

        private static void Remove(Fish fish)
        {
            fish.grab.Release();
            PropNet.Remove(fish.thing);
            if (fish.model != null)
                Object.Destroy(fish.model);
        }

        private static void PutAway()
        {
            if (hooked != null)
                Remove(hooked);
            hooked = null;
            if (side >= 0)
                ToyGrab.Busy[side] = false;
            side = -1;
            if (rod != null)
                Object.Destroy(rod);
            if (bobber != null)
                Object.Destroy(bobber);
            rod = bobber = null;
            PropNet.Remove(rodThing);
            PropNet.Remove(bobberThing);
            rodThing = bobberThing = null;
            state = State.Hang;
        }

        public static void Update()
        {
            PropNet.Update();
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            float delta = Mathf.Min(Time.deltaTime, 0.05f), scale = ToyPlayer.Scale;
            Water.Refresh();
            for (int i = loose.Count - 1; i >= 0; i--)
                if (!Move(loose[i], scale, delta))
                {
                    Remove(loose[i]);
                    loose.RemoveAt(i);
                }

            if (side >= 0 && !ToyPlayer.Grip(side == 0))
            {
                if (hooked != null && state == State.Landed)
                    Unhook(Vector3.zero);
                PutAway();
            }
            for (int i = 1; i >= 0 && side < 0; i--)
                if (ToyPlayer.Grip(i == 0) && !ToyGrab.Busy[i])
                    TakeOut(i, scale);
            if (side >= 0)
                Hold(side == 0, scale, delta);
        }

        private static void TakeOut(int hand, float scale)
        {
            side = hand;
            ToyGrab.Busy[hand] = true;
            rod = RodModel();
            body = rod.GetComponent<RodBody>();
            bobber = BobberModel();
            Place(hand == 0, scale);
            at = lastTip = body.Tip;
            velocity = tipSpeed = Vector3.zero;
            rodThing = PropNet.Add(PropKind.Rod, Vector3.zero, Quaternion.identity, scale);
            bobberThing = PropNet.Add(PropKind.Bobber, at, Quaternion.identity, scale);
            triggerHeld = ToyPlayer.Trigger(hand == 0);
            armed = cranking = false;
            state = State.Hang;
            ToyPlayer.Vibrate(hand == 0, 0.3f, 0.04f);
        }

        private static void Place(bool left, float scale)
        {
            ToyPlayer.Hand(left, out Vector3 hand, out Quaternion turn);
            rod.transform.SetPositionAndRotation(hand, turn * Quaternion.Euler(-32f, 0f, 0f));
            rod.transform.localScale = Vector3.one * scale;
        }

        private static void Hold(bool left, float scale, float delta)
        {
            Place(left, scale);
            Vector3 tip = body.Tip;
            tipSpeed = Vector3.Lerp(tipSpeed, (tip - lastTip) / Mathf.Max(delta, 0.001f) - ToyPlayer.Velocity, 0.45f);
            lastTip = tip;
            bool trigger = ToyPlayer.Trigger(left), pressed = trigger && !triggerHeld, released = !trigger && triggerHeld;
            triggerHeld = trigger;
            float reel = Reel(left, trigger, scale, delta), pull = 0.02f, slack = 1f;
            Vector3 before = at;

            switch (state)
            {
                case State.Hang:
                    armed |= pressed;
                    Swing(tip, scale, delta);
                    pull = 0.05f;
                    slack = 0f;
                    if (!released || !armed)
                        break;
                    armed = false;
                    Vector3 way = tipSpeed.magnitude > 2.6f * scale ? Vector3.ClampMagnitude(tipSpeed * 1.25f, 17f * scale) : (rod.transform.forward * 7f + Vector3.up * 2.5f) * scale;
                    // Most people let go a little late, when the tip already goes down
                    way.y = Mathf.Max(way.y, new Vector2(way.x, way.z).magnitude * 0.3f);
                    velocity = way + ToyPlayer.Velocity;
                    at = tip;
                    state = State.Air;
                    ToyWorld.Play("swing", tip, 0.6f, 1.3f);
                    ToyPlayer.Vibrate(left, 0.4f, 0.05f);
                    break;
                case State.Air:
                    Fly(tip, scale, delta);
                    slack = 0.5f;
                    break;
                case State.Lie:
                case State.Float:
                    if (state == State.Float)
                        Wait(left, pressed, scale);
                    if (state == State.Fight)
                        break;
                    PullIn(tip, reel, scale);
                    break;
                case State.Fight:
                    pull = Fight(left, tip, reel, scale, delta);
                    slack = 0f;
                    break;
                case State.Landed:
                    Swing(tip, scale, delta);
                    pull = Mathf.Clamp(0.15f + hooked.size * 0.004f, 0.15f, 0.8f);
                    slack = 0f;
                    Dangle(scale);
                    if (pressed)
                        Unhook(tipSpeed * 0.8f);
                    break;
            }

            if (rod == null)
                return;
            bool floats = state == State.Float || state == State.Fight;
            dip = Mathf.Lerp(dip, state == State.Fight || dipped ? 0.09f : 0f, 1f - Mathf.Exp(-16f * delta));
            bobber.transform.localScale = Vector3.one * scale;
            bobber.transform.position = floats ? at + Vector3.up * ((Mathf.Sin(Time.time * 2.3f) * 0.006f - dip) * scale) : at;
            Vector3 up = floats ? Vector3.up + new Vector3(Mathf.Sin(Time.time * 1.7f), 0f, Mathf.Cos(Time.time * 1.3f)) * 0.12f : tip - at;
            bobber.transform.rotation = Quaternion.FromToRotation(Vector3.up, up.sqrMagnitude > 0.0001f ? up : Vector3.up);
            body.Show(bobber.transform.position, pull, slack, delta);
            PropNet.Hold(rodThing, left, rod.transform);
            rodThing.size = scale;
            rodThing.extra = (ushort)(Mathf.Clamp01(pull) * 100f);
            bobberThing.position = bobber.transform.position;
            bobberThing.rotation = bobber.transform.rotation;
            bobberThing.size = scale;
        }

        /// <summary>How much line comes in, from the trigger or from turning the handle with the other hand.</summary>
        private static float Reel(bool left, bool trigger, float scale, float delta)
        {
            float length = 0f;
            int other = left ? 1 : 0;
            ToyPlayer.Hand(!left, out Vector3 hand, out _);
            Vector3 local = rod.transform.InverseTransformPoint(hand) - new Vector3(0f, -0.082f, 0f);
            bool grip = ToyPlayer.Grip(!left);
            if (!cranking && grip && !ToyGrab.Busy[other] && Mathf.Abs(local.x) < 0.2f && new Vector2(local.y, local.z).magnitude < 0.17f)
            {
                cranking = ToyGrab.Busy[other] = true;
                crankAngle = Mathf.Atan2(local.z, local.y) * Mathf.Rad2Deg;
                ToyPlayer.Vibrate(!left, 0.3f, 0.04f);
            }
            else if (cranking && (!grip || local.magnitude > 0.5f))
                cranking = ToyGrab.Busy[other] = false;
            if (cranking)
            {
                float angle = Mathf.Atan2(local.z, local.y) * Mathf.Rad2Deg, turned = Mathf.Clamp(Mathf.DeltaAngle(crankAngle, angle), -50f, 50f);
                crankAngle = angle;
                body.Turn(turned);
                length = Mathf.Abs(turned) / 360f * 0.75f * scale;
            }
            else if (trigger && state != State.Hang && state != State.Landed && state != State.Air)
            {
                length = ReelSpeed * scale * delta;
                body.Turn(length / scale / 0.75f * 360f);
            }
            reeled += length / scale;
            if (reeled > 0.16f)
            {
                reeled = 0f;
                ToyWorld.Play("click", rod.transform.position, 0.12f, 2.1f, share: null);
                ToyPlayer.Vibrate(left, 0.12f, 0.015f);
            }
            return length;
        }

        /// <summary>The bobber hangs from the tip on a short piece of line.</summary>
        private static void Swing(Vector3 tip, float scale, float delta)
        {
            velocity += Physics.gravity * delta;
            velocity *= Mathf.Exp(-2.2f * delta);
            Vector3 next = at + velocity * delta, off = next - tip;
            float length = Hangs * scale;
            if (off.magnitude > length)
                next = tip + off.normalized * length;
            velocity = Vector3.ClampMagnitude((next - at) / Mathf.Max(delta, 0.001f), 25f);
            at = next;
        }

        private static void Fly(Vector3 tip, float scale, float delta)
        {
            velocity += Physics.gravity * (0.75f * delta);
            Vector3 move = velocity * delta;
            bool water = Water.At(at, out float surface);
            bool hits = Physics.Raycast(at, move.normalized, out RaycastHit hit, move.magnitude + 0.02f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            Vector3 next = hits ? hit.point + hit.normal * (0.02f * scale) : at + move;
            if (!water)
                water = Water.At(next, out surface);
            if (water && next.y <= surface && at.y > surface - 0.6f)
            {
                at = new Vector3(next.x, surface, next.z);
                Splash(at, 0.5f, scale);
                state = State.Float;
                velocity = Vector3.zero;
                Wait();
                return;
            }
            at = next;
            if (hits)
            {
                velocity = Vector3.Reflect(velocity, hit.normal) * 0.25f;
                if (velocity.magnitude < 1f && hit.normal.y > 0.4f)
                {
                    state = State.Lie;
                    ToyWorld.Play("click", at, 0.3f, 0.8f);
                }
            }
            if ((at - tip).magnitude > LongestLine * scale)
            {
                at = tip + (at - tip).normalized * (LongestLine * scale);
                velocity = new Vector3(0f, Mathf.Min(0f, velocity.y), 0f);
            }
        }

        private static void Splash(Vector3 spot, float size, float scale)
        {
            ToyWorld.Play("water", spot, Mathf.Clamp(0.25f + size * 0.35f, 0f, 0.9f), Mathf.Lerp(1.7f, 0.9f, size));
            ToyWorld.Sparks(spot, Vector3.up, new Color(0.8f, 0.93f, 1f), (int)(8 + size * 26), (1.4f + size * 1.8f) * scale, 0.02f * scale, 0.55f);
            ToyWorld.Puff(spot, Vector3.up * 0.3f, new Color(0.88f, 0.96f, 1f, 0.5f), (0.12f + size * 0.25f) * scale, 0.5f);
        }

        private static void Wait()
        {
            dipped = false;
            nibbles = Random.Range(0, 4);
            nibbleAt = Time.time + Random.Range(2.5f, 9f);
            biteAt = biteUntil = 0f;
        }

        private static void Wait(bool left, bool pressed, float scale)
        {
            float now = Time.time;
            if (biteUntil > 0f)
            {
                if (now > buzzAt)
                {
                    buzzAt = now + 0.09f;
                    ToyPlayer.Vibrate(left, 1.5f, 0.08f);
                }
                bool flicked = tipSpeed.y > 1.7f * scale;
                if (flicked || pressed)
                {
                    Hook(left, scale);
                    return;
                }
                if (now > biteUntil)
                {
                    ToyWorld.Say(at + Vector3.up * (0.4f * scale), "It got away", Color.white, 0.6f);
                    Wait();
                }
                return;
            }
            dipped = now < nibbleAt + 0.16f && now > nibbleAt && nibbleAt > 0f;
            if (now < nibbleAt + 0.16f)
                return;
            if (nibbles-- > 0)
            {
                nibbleAt = now + Random.Range(0.5f, 1.6f);
                ToyPlayer.Vibrate(left, 0.45f, 0.07f);
                ToyWorld.Play("water", at, 0.1f, 2.2f);
                ToyWorld.Puff(at, Vector3.zero, new Color(0.9f, 0.97f, 1f, 0.4f), 0.1f * scale, 0.5f);
                return;
            }
            dipped = true;
            biteUntil = now + HookTime;
            Splash(at, 0.25f, scale);
        }

        private static void PullIn(Vector3 tip, float reel, float scale)
        {
            if (state == State.Lie && Water.At(at, out float surface) && at.y <= surface)
                state = State.Float;
            if (reel <= 0f && (at - tip).magnitude < LongestLine * scale)
                return;
            Vector3 off = tip - at, flat = new Vector3(off.x, 0f, off.z);
            if (reel > 0f && biteUntil == 0f)
                nibbleAt = Mathf.Max(nibbleAt, Time.time + 1.5f);
            if (flat.magnitude < 0.8f * scale || (at - tip).magnitude < 1.1f * scale)
            {
                state = State.Hang;
                armed = false;
                velocity = Vector3.zero;
                return;
            }
            Vector3 next = at + flat.normalized * Mathf.Max(reel, (at - tip).magnitude - LongestLine * scale);
            if (Water.At(next, out surface) && Water.Deep(next, surface, 0.03f))
                at = new Vector3(next.x, surface, next.z);
            else
            {
                // Out of the water it is dragged over the ground
                state = State.Lie;
                Vector3 above = new Vector3(next.x, Mathf.Max(at.y, next.y) + 0.5f * scale, next.z);
                at = Physics.Raycast(above, Vector3.down, out RaycastHit floor, 3f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? floor.point + Vector3.up * (0.02f * scale) : Vector3.MoveTowards(at, tip, reel);
            }
        }

        #region The fight

        private static void Hook(bool left, float scale)
        {
            int kind = Pick(Water.Kind(), Random.value, Random.value);
            FishKind fish = FishModels.All[kind];
            float size = Mathf.Lerp(fish.least, fish.most, Mathf.Pow(Random.value, 1.7f));
            hooked = MakeFish(kind, size, at + Vector3.down * 0.2f, scale);
            strength = Mathf.Clamp01(Mathf.Sqrt(size / 200f)) * 0.75f + fish.rarity * 0.08f;
            stamina = 1f;
            tension = slackFor = 0f;
            swims = Vector3.ProjectOnPlane(at - lastTip, Vector3.up).normalized;
            runUntil = Time.time + 1.2f;
            state = State.Fight;
            dipped = false;
            Splash(at, 0.4f + strength * 0.6f, scale);
            ToyPlayer.Vibrate(left, 2f, 0.2f);
        }

        private static Fish MakeFish(int kind, float size, Vector3 spot, float scale)
        {
            Fish fish = new Fish { kind = kind, size = size, model = FishModels.Make(kind) };
            fish.look = fish.model.GetComponent<FishBody>();
            fish.model.transform.localScale = Vector3.one * (size * 0.01f * scale);
            fish.model.transform.position = spot;
            FishKind made = FishModels.All[kind];
            fish.grab.half = new Vector3(0.1f, Mathf.Max(made.top[2], made.bottom[2]), 0.5f);
            fish.thing = PropNet.Add(PropKind.Fish, spot, Quaternion.identity, Mathf.Clamp(size * 0.01f * scale, 0.02f, 6f), (ushort)kind);
            return fish;
        }

        /// <summary>Which fish bites. Both rolls go from 0 to 1.</summary>
        public static int Pick(FishWater water, float rarityRoll, float kindRoll)
        {
            int rarity = rarityRoll < 0.02f ? 3 : rarityRoll < 0.11f ? 2 : rarityRoll < 0.4f ? 1 : 0;
            for (; rarity >= 0; rarity--)
            {
                int count = 0;
                foreach (FishKind fish in FishModels.All)
                    if (fish.rarity == rarity && (fish.water & water) != 0)
                        count++;
                if (count == 0)
                    continue;
                int chosen = Mathf.Min((int)(kindRoll * count), count - 1);
                for (int i = 0; i < FishModels.All.Length; i++)
                    if (FishModels.All[i].rarity == rarity && (FishModels.All[i].water & water) != 0 && chosen-- == 0)
                        return i;
            }
            return 0;
        }

        /// <summary>How hard the line is pulled after this moment. At 1 it snaps.</summary>
        public static float Tension(float now, bool runs, bool reels, float strength, float delta) =>
            Mathf.Clamp(now + (runs && reels ? 0.28f + strength * 0.55f : runs ? -0.25f : reels ? -0.12f + strength * 0.1f : -0.7f) * delta, 0f, 1.01f);

        private static float Fight(bool left, Vector3 tip, float reel, float scale, float delta)
        {
            bool runs = Time.time < runUntil, reels = reel > 0f;
            Vector3 flat = Vector3.ProjectOnPlane(at - tip, Vector3.up), out_ = flat.normalized;
            if (!runs && Time.time > restUntil)
            {
                // A tired fish runs shorter and rests longer
                runUntil = Time.time + Random.Range(0.6f, 1.6f) * (0.35f + stamina * 0.65f);
                restUntil = runUntil + Random.Range(0.8f, 1.9f) * (1.7f - stamina);
                swims = Quaternion.Euler(0f, Random.Range(-75f, 75f), 0f) * out_;
                Splash(at, 0.2f + strength * 0.5f, scale);
            }
            if (Time.time > runUntil && restUntil < runUntil)
                restUntil = runUntil + 1f;

            tension = Tension(tension, runs, reels, strength, delta);
            stamina = Mathf.Max(0f, stamina - delta * (reels ? 0.13f : 0.045f) / (0.45f + strength));
            Vector3 move = swims * ((runs ? 1.3f + strength * 2.6f : 0.25f) * (0.35f + stamina * 0.65f) * scale * delta) - out_ * (reel * (runs ? 0.45f : 1f) * (1f - strength * 0.3f));
            Vector3 next = at + move;
            if (Water.At(next, out float surface) && Water.Deep(next, surface, 0.15f) && !Physics.Linecast(at, next, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                at = new Vector3(next.x, surface, next.z);
            else
                swims = Quaternion.Euler(0f, 130f, 0f) * swims;

            if (Time.time > buzzAt)
            {
                buzzAt = Time.time + 0.06f;
                ToyPlayer.Vibrate(left, runs ? 0.45f + tension * 1.3f : 0.1f + tension * 0.5f, 0.06f);
            }
            if (Time.time > soundAt && runs)
            {
                soundAt = Time.time + Random.Range(0.25f, 0.6f);
                Splash(at, 0.15f + strength * 0.3f, scale);
            }

            Transform model = hooked.model.transform;
            Vector3 way = move.sqrMagnitude > 0.0000001f && (runs || !reels) ? swims : -out_;
            Quaternion turn = Quaternion.LookRotation(Vector3.Slerp(model.forward, way, 1f - Mathf.Exp(-6f * delta)));
            model.SetPositionAndRotation(at - turn * Vector3.forward * (0.5f * model.localScale.x) + Vector3.down * ((0.16f + hooked.size * 0.0012f) * scale), turn);
            hooked.look.wild = runs ? 0.9f : 0.35f;
            Tell(hooked);

            if (tension >= 1f)
            {
                ToyWorld.Play("twang", tip, 0.8f, 1.5f);
                ToyWorld.Say(tip, "The line snapped", new Color(1f, 0.5f, 0.45f), 0.6f);
                ToyPlayer.Vibrate(left, 2f, 0.12f);
                Lose(tip);
                return 0f;
            }
            slackFor = flat.magnitude > LongestLine * 1.15f * scale ? slackFor + delta : 0f;
            if (slackFor > 2.5f)
            {
                ToyWorld.Say(tip, "It got away", Color.white, 0.6f);
                Lose(tip);
                return 0f;
            }
            if (flat.magnitude < 1.5f * scale && (stamina < 0.5f || !runs))
                Land(left, scale);
            return Mathf.Clamp01(0.28f + strength * 0.3f + tension * 0.5f);
        }

        private static void Lose(Vector3 tip)
        {
            Remove(hooked);
            hooked = null;
            state = State.Hang;
            armed = false;
            at = tip;
            velocity = Vector3.zero;
        }

        private static void Land(bool left, float scale)
        {
            Splash(at, 0.5f + strength * 0.5f, scale);
            state = State.Landed;
            armed = false;
            velocity = Vector3.up * (3f * scale);
            FishKind fish = FishModels.All[hooked.kind];
            FishBook.Add(hooked.kind, hooked.size, out bool first, out bool record);
            string note = first ? "\nNew in your fish book!" : record ? "\nYour biggest one!" : "";
            ToyWorld.Say(lastTip + Vector3.up * (0.25f * scale), $"{fish.name}, {FishBook.Size(hooked.size)}{note}", FishModels.RarityColors[fish.rarity], 0.8f, 2.5f);
            if (first || fish.rarity > 1)
                ToyWorld.Sparks(at, Vector3.up, FishModels.RarityColors[fish.rarity], 30, 3f * scale, 0.025f * scale, 1f);
            ToyPlayer.Vibrate(left, 1f, 0.25f);
        }

        /// <summary>It hangs on the hook with its mouth. Take it with the other hand or press the trigger to let it off.</summary>
        private static void Dangle(float scale)
        {
            Transform model = hooked.model.transform;
            int other = 1 - side;
            if (ToyPlayer.Grip(other == 0) && !ToyGrab.Busy[other])
            {
                hooked.grab.Update(model);
                if (hooked.grab.Hand >= 0)
                {
                    Unhook(Vector3.zero);
                    return;
                }
            }
            hooked.look.wild = 0.45f + 0.4f * Mathf.PerlinNoise(Time.time * 0.8f, 3f);
            Quaternion turn = Quaternion.LookRotation((lastTip - at).normalized + Vector3.up * 0.3f, model.up);
            model.SetPositionAndRotation(at - turn * Vector3.forward * (0.48f * model.localScale.x), turn);
            Tell(hooked);
        }

        private static void Unhook(Vector3 speed)
        {
            Fish fish = hooked;
            hooked = null;
            fish.velocity = speed;
            fish.landedAt = Time.time;
            if (loose.Count >= MostFish)
            {
                Remove(loose[0]);
                loose.RemoveAt(0);
            }
            loose.Add(fish);
            state = State.Hang;
            armed = false;
        }

        #endregion

        private static void Tell(Fish fish)
        {
            Transform model = fish.model.transform;
            if (fish.grab.Hand >= 0)
                PropNet.Hold(fish.thing, fish.grab.Hand == 0, model);
            else
                (fish.thing.hand, fish.thing.position, fish.thing.rotation) = (0, model.position, model.rotation);
        }

        /// <summary>A fish out of the water. You can take it, throw it around or give it back to the water. False when it is gone.</summary>
        private static bool Move(Fish fish, float scale, float delta)
        {
            Transform model = fish.model.transform;
            fish.grab.Update(model);
            if (fish.grab.Hand >= 0)
            {
                fish.held = true;
                fish.rests = false;
                fish.landedAt = Time.time;
                fish.look.wild = 0.4f + 0.5f * Mathf.PerlinNoise(Time.time, fish.size);
                if (fish.look.wild > 0.7f && Time.time > fish.flopAt)
                {
                    fish.flopAt = Time.time + 0.12f;
                    ToyPlayer.Vibrate(fish.grab.Hand == 0, 0.25f, 0.05f);
                }
                Tell(fish);
                return true;
            }
            if (fish.held)
            {
                fish.held = false;
                fish.velocity = fish.grab.Velocity * 1.2f;
            }
            if (Time.time > fish.landedAt + 90f || (model.position - ToyPlayer.Head).sqrMagnitude > 3600f)
                return false;

            if (fish.rests)
            {
                fish.look.wild = Mathf.Max(0f, 0.7f - (Time.time - fish.landedAt) * 0.012f);
                if (Time.time > fish.flopAt && fish.look.wild > 0.1f)
                {
                    fish.flopAt = Time.time + Random.Range(0.4f, 1.8f);
                    fish.velocity = (Vector3.up * Random.Range(1f, 2.1f) + Random.insideUnitSphere * 0.6f) * Mathf.Sqrt(scale);
                    fish.rests = false;
                    ToyWorld.Play("pat", model.position, 0.25f, 1.6f);
                }
                Tell(fish);
                return true;
            }
            fish.velocity += Physics.gravity * delta;
            Vector3 move = fish.velocity * delta;
            float thick = Mathf.Max(0.02f, model.localScale.x * 0.06f);
            if (Water.At(model.position, out float surface) && model.position.y < surface)
            {
                Splash(new Vector3(model.position.x, surface, model.position.z), Mathf.Clamp01(fish.size * 0.006f), scale);
                return false;
            }
            if (Physics.SphereCast(model.position, thick * 0.9f, move.normalized, out RaycastHit hit, move.magnitude + 0.005f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
            {
                model.position += move.normalized * Mathf.Max(0f, hit.distance - 0.003f);
                fish.velocity = Vector3.Reflect(fish.velocity, hit.normal) * 0.25f;
                if (hit.normal.y > 0.5f && fish.velocity.magnitude < 1.2f)
                {
                    fish.rests = true;
                    // It lies on its side
                    Vector3 along = Vector3.ProjectOnPlane(model.forward, hit.normal);
                    model.rotation = Quaternion.LookRotation(along.sqrMagnitude > 0.001f ? along : Vector3.forward, Vector3.Cross(hit.normal, along));
                }
            }
            else
            {
                model.position += move;
                model.Rotate(new Vector3(90f, 0f, 160f) * delta, Space.Self);
            }
            Tell(fish);
            return true;
        }

        /// <summary>The water of the map that is loaded.</summary>
        private static class Water
        {
            private static readonly List<WaterVolume> volumes = new List<WaterVolume>();
            private static float lookAt;
            private static GTZone zone = GTZone.none;

            private static GTZone Zone => References.LocalRig.zoneEntity != null ? References.LocalRig.zoneEntity.currentZone : GTZone.none;

            public static void Look()
            {
                lookAt = Time.time + 30f;
                volumes.Clear();
                foreach (WaterVolume volume in Object.FindObjectsByType<WaterVolume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (volume.LiquidType == GTPlayer.LiquidType.Water)
                        volumes.Add(volume);
            }

            public static void Refresh()
            {
                if (zone != Zone)
                {
                    zone = Zone;
                    // The new map is not there yet in this frame
                    lookAt = Mathf.Min(lookAt, Time.time + 2f);
                }
                if (Time.time > lookAt && (state == State.Hang || state == State.Landed))
                    Look();
            }

            public static bool At(Vector3 point, out float surface)
            {
                surface = 0f;
                foreach (WaterVolume volume in volumes)
                {
                    if (volume == null || !volume.isActiveAndEnabled)
                        continue;
                    foreach (Collider collider in volume.volumeColliders)
                    {
                        if (collider == null || !collider.enabled)
                            continue;
                        Bounds box = collider.bounds;
                        if (point.x < box.min.x || point.x > box.max.x || point.z < box.min.z || point.z > box.max.z || point.y < box.min.y - 0.5f || point.y > box.max.y + 1.5f)
                            continue;
                        surface = volume.GetSurfaceQueryForPoint(point, out WaterVolume.SurfaceQuery query) ? query.surfacePoint.y : volume.surfacePlane != null ? volume.surfacePlane.position.y : box.max.y;
                        return true;
                    }
                }
                return false;
            }

            public static bool Deep(Vector3 point, float surface, float depth) => !Physics.Raycast(new Vector3(point.x, surface + 0.02f, point.z), Vector3.down, depth + 0.02f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);

            public static FishWater Kind()
            {
                switch (Zone)
                {
                    case GTZone.beach:
                        return FishWater.Sea;
                    case GTZone.cave:
                    case GTZone.mines:
                    case GTZone.basement:
                    case GTZone.ghostReactor:
                        return FishWater.Cave;
                    case GTZone.customMaps:
                    case GTZone.none:
                        return FishWater.Lake | FishWater.Sea;
                    default:
                        return FishWater.Lake;
                }
            }
        }
    }
}
