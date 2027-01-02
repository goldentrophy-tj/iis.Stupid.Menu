/*
 * ii's Stupid Menu  Modules/Classes/Props/GravityGloves.cs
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

using System.Collections.Generic;
using UnityEngine;
using static iiMenu.Modules.Classes.ToyKit;

namespace iiMenu.Modules.Classes
{
    /// <summary>Point at something loose far away, close your hand and flick your wrist. It flies over in an arc and you catch it.</summary>
    public sealed class GravityGloves
    {
        private const string User = "Gravity Gloves";
        private const float Reach = 30f, Nearest = 0.6f, FlickSpeed = 1.4f, CatchRange = 0.38f;

        private static readonly GravityGloves[] gloves = { new GravityGloves(0), new GravityGloves(1) };
        private static readonly Dictionary<int, GameObject[]> others = new Dictionary<int, GameObject[]>();
        private static readonly RaycastHit[] seen = new RaycastHit[24];

        private readonly int side;
        private readonly bool left;
        private GameObject model;
        private Renderer ring;
        private Rigidbody aimed, locked, flying, held;
        private float flyLeft, aimAt, buzzAt, lostAt;
        private bool grip, trigger, busy;
        private Vector3 lastTip, hold, lastHand, speed;
        private Quaternion holdTurn;

        private GravityGloves(int side) => (this.side, left) = (side, side == 0);

        public static void Enable()
        {
            PropNet.Use(User);
            Warm("charge", "click", "pat", "swing");
        }

        public static void Disable()
        {
            foreach (GravityGloves glove in gloves)
                glove.Clear();
            PropNet.Look(PropNet.Gloves, false);
            PropNet.Drop(User);
        }

        public static void Update()
        {
            PropNet.Update();
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            PropNet.Look(PropNet.Gloves, true);
            foreach (GravityGloves glove in gloves)
                glove.Frame(Mathf.Max(Time.deltaTime, 0.001f), ToyPlayer.Scale);
        }

        /// <summary>A plate with a small engine on the back of the hand, and a ring in the palm.</summary>
        public static GameObject Model(Transform parent, out Renderer ring)
        {
            Color32 cloth = Rgb(52, 56, 62), metal = Rgb(150, 156, 164), copper = Rgb(196, 118, 62), wire = Rgb(214, 62, 48);
            ToyMesh mesh = new ToyMesh().Box(new Vector3(0f, 0.034f, -0.015f), new Vector3(0.062f, 0.012f, 0.085f), cloth, 0.85f).Box(new Vector3(0f, 0.043f, -0.02f), new Vector3(0.044f, 0.01f, 0.055f), metal, 0.9f, 0.8f)
                .Tube(new Vector3(0f, 0.046f, -0.02f), new Vector3(0f, 0.056f, -0.02f), 0.017f, 0.015f, copper, 12).Tube(new Vector3(0f, 0.056f, -0.02f), new Vector3(0f, 0.0575f, -0.02f), 0.01f, 0.01f, Rgb(120, 226, 255), 12, true)
                .Tube(new Vector3(0f, 0f, -0.085f), new Vector3(0f, 0f, -0.06f), 0.042f, 0.041f, cloth, 12, false, false).Tube(new Vector3(0f, 0f, -0.078f), new Vector3(0f, 0f, -0.07f), 0.044f, 0.044f, copper, 12, false, false);
            foreach (float x in new[] { -0.02f, 0.02f })
                mesh.Tube(new Vector3(x, 0.041f, 0.02f), new Vector3(x * 0.9f, 0.032f, 0.056f), 0.006f, 0.005f, metal).Tube(new Vector3(x, 0.046f, -0.045f), new Vector3(x * 1.3f, 0.03f, -0.072f), 0.003f, 0.003f, wire, 6);
            GameObject made = mesh.Make("iiMenu_Glove", parent);
            ring = Quad("Ring", made.transform, Glow);
            ring.transform.localPosition = new Vector3(0f, 0.06f, -0.02f);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = Vector3.one * 0.07f;
            return made;
        }

        public static void Forget(int actor)
        {
            if (!others.TryGetValue(actor, out GameObject[] pair))
                return;
            foreach (GameObject glove in pair)
                if (glove != null)
                    Object.Destroy(glove);
            others.Remove(actor);
        }

        public static void ShowOthers()
        {
            foreach (PropNet.Peer peer in PropNet.Peers.Values)
            {
                if ((peer.look & PropNet.Gloves) == 0 || peer.rig == null)
                {
                    if (others.Count > 0)
                        Forget(peer.actor);
                    continue;
                }
                if (!others.TryGetValue(peer.actor, out GameObject[] pair))
                    others[peer.actor] = pair = new[] { Model(ToyWorld.Root, out _), Model(ToyWorld.Root, out _) };
                for (int i = 0; i < 2; i++)
                {
                    bool shown = ToyPlayer.RigHand(peer.rig, i == 0, out Vector3 hand, out Quaternion turn) && (peer.look & PropNet.Boxed) == 0;
                    if (pair[i].activeSelf != shown)
                        pair[i].SetActive(shown);
                    pair[i].transform.SetPositionAndRotation(hand, turn);
                    pair[i].transform.localScale = Vector3.one * Mathf.Clamp(peer.rig.scaleFactor, 0.05f, 6f);
                }
            }
        }

        private void Take(bool now)
        {
            if (now == busy)
                return;
            busy = ToyGrab.Busy[side] = now;
        }

        private void Clear()
        {
            LetGo(Vector3.zero);
            aimed = locked = flying = null;
            Take(false);
            if (model != null)
                Object.Destroy(model);
            model = null;
        }

        private void LetGo(Vector3 way)
        {
            if (held != null)
            {
                held.isKinematic = false;
                held.linearVelocity = way;
            }
            held = null;
        }

        /// <summary>The speed that brings something from one point to another in this time, with gravity on the way.</summary>
        public static Vector3 Arc(Vector3 from, Vector3 to, float seconds) => (to - from) / seconds - Physics.gravity * (seconds * 0.5f);

        public static float FlightTime(float distance) => Mathf.Clamp(0.5f + distance * 0.045f, 0.5f, 1.4f);

        private void Frame(float delta, float scale)
        {
            ToyPlayer.Hand(left, out Vector3 hand, out Quaternion turn);
            if (model == null)
                model = Model(ToyWorld.Root, out ring);
            model.transform.SetPositionAndRotation(hand, turn);
            model.transform.localScale = Vector3.one * scale;

            // Measured in front of the hand, so that turning the wrist counts as much as moving the arm
            Vector3 tip = hand + turn * Vector3.forward * (0.2f * scale) - ToyPlayer.Head, flick = (tip - lastTip) / delta;
            lastTip = tip;
            speed = Vector3.Lerp(speed, (hand - lastHand) / delta, 0.4f);
            lastHand = hand;
            bool grips = ToyPlayer.Grip(left), closes = grips && !grip, pulls = ToyPlayer.Trigger(left), pulled = pulls && !trigger;
            (grip, trigger) = (grips, pulls);

            if (held != null)
            {
                if (grips)
                {
                    held.transform.SetPositionAndRotation(hand + turn * hold, turn * holdTurn);
                    return;
                }
                ToyWorld.Play("swing", hand, 0.25f);
                LetGo(Vector3.ClampMagnitude(speed * 1.25f, 22f));
            }
            held = null;

            if (flying != null)
                Fly(hand, turn, delta, scale, grips, closes);
            else if (locked != null)
                Pull(hand, flick, scale, grips, pulled);
            else
                Aim(hand, turn, scale, closes);
            Take(held != null || locked != null || flying != null && grips);
            Glowing(locked != null ? 1f : aimed != null ? 0.5f : 0.12f);
        }

        private void Glowing(float strength)
        {
            float size = 0.05f + 0.06f * strength * (1f + 0.15f * Mathf.Sin(Time.time * 11f));
            ring.transform.localScale = Vector3.one * size;
        }

        private static bool Loose(Rigidbody body) => body != null && !body.isKinematic && body.gameObject.activeInHierarchy;

        private void Aim(Vector3 hand, Quaternion turn, float scale, bool closes)
        {
            if (Time.time > aimAt || closes)
            {
                aimAt = Time.time + 0.05f;
                aimed = Find(hand, turn * Vector3.forward, scale);
            }
            if (!Loose(aimed))
            {
                aimed = null;
                return;
            }
            Mark(aimed, 0.35f);
            if (!closes || ToyGrab.Busy[side])
                return;
            locked = aimed;
            lostAt = Time.time;
            ToyWorld.Play("click", hand, 0.5f, 0.8f);
            ToyPlayer.Vibrate(left, 0.7f, 0.06f);
        }

        private static void Mark(Rigidbody body, float strength)
        {
            Color color = new Color(1f, 0.62f, 0.2f, strength);
            ToyWorld.Puff(body.worldCenterOfMass, Vector3.zero, color, 0.55f, 0.05f);
        }

        /// <summary>The loose thing closest to where the hand points, with more room for error far away.</summary>
        private static Rigidbody Find(Vector3 hand, Vector3 way, float scale)
        {
            Rigidbody best = null;
            float bestAngle = 14f;
            int count = Physics.SphereCastNonAlloc(hand, 1.4f, way, seen, Reach * Mathf.Max(1f, scale), ToyPlayer.PropMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Rigidbody body = seen[i].rigidbody;
                if (!Loose(body) || ToyWorld.TargetOf(seen[i].collider) == null)
                    continue;
                Vector3 to = body.worldCenterOfMass - hand;
                float angle = Vector3.Angle(way, to) - Mathf.Atan2(0.25f, to.magnitude) * Mathf.Rad2Deg;
                if (to.magnitude < Nearest * scale || angle >= bestAngle || Physics.Linecast(hand, body.worldCenterOfMass, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    continue;
                (best, bestAngle) = (body, angle);
            }
            return best;
        }

        private void Pull(Vector3 hand, Vector3 flick, float scale, bool grips, bool pulled)
        {
            if (!grips || !Loose(locked) || Time.time > lostAt + 12f)
            {
                locked = null;
                return;
            }
            Vector3 at = locked.worldCenterOfMass, way = (hand - at).normalized;
            Mark(locked, 0.8f);
            ToyWorld.Trace(hand, at, new Color(1f, 0.6f, 0.2f, 0.25f), 0.006f, 0.03f);
            if (Time.time > buzzAt)
            {
                buzzAt = Time.time + 0.1f;
                ToyPlayer.Vibrate(left, 0.15f, 0.04f);
            }
            if (!pulled && Mathf.Max(Vector3.Dot(flick, way), Vector3.Dot(flick, (way + Vector3.up * 1.4f).normalized)) < FlickSpeed * scale)
                return;
            flying = locked;
            locked = null;
            flyLeft = FlightTime(Vector3.Distance(hand, at));
            flying.angularVelocity = Random.insideUnitSphere * 5f;
            flying.linearVelocity = Arc(at, hand, flyLeft);
            ToyWorld.Play("charge", hand, 0.3f, 1.8f);
            ToyWorld.Play("swing", at, 0.5f);
            ToyPlayer.Vibrate(left, 1.2f, 0.1f);
        }

        private void Fly(Vector3 hand, Quaternion turn, float delta, float scale, bool grips, bool closes)
        {
            flyLeft -= delta;
            if (!Loose(flying) || flyLeft < -0.5f)
            {
                flying = null;
                return;
            }
            Vector3 at = flying.worldCenterOfMass;
            float away = Vector3.Distance(at, hand);
            // The hand moves while it flies, so it is aimed again all the way
            if (flyLeft > 0.08f)
                flying.linearVelocity = Arc(at, hand, flyLeft);
            Mark(flying, 0.5f);
            if (!(closes && away < CatchRange * scale || grips && away < CatchRange * 0.6f * scale))
                return;

            held = flying;
            flying = null;
            held.linearVelocity = held.angularVelocity = Vector3.zero;
            held.isKinematic = true;
            Transform thing = held.transform;
            // Its surface comes to the palm, not its middle
            Vector3 near = held.ClosestPointOnBounds(hand), middle = thing.position;
            hold = Quaternion.Inverse(turn) * (middle + (hand + turn * Vector3.forward * (0.05f * scale) - near) - hand);
            hold = Vector3.ClampMagnitude(hold, 0.6f);
            holdTurn = Quaternion.Inverse(turn) * thing.rotation;
            ToyWorld.Play("pat", hand, 0.8f);
            ToyPlayer.Vibrate(left, 1.6f, 0.08f);
        }
    }
}
