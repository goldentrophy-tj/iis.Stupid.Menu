/*
 * ii's Stupid Menu  Modules/Classes/Props/CardboardBox.cs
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

using iiMenu.Modules.Classes.Toys;
using System.Collections.Generic;
using UnityEngine;
using static iiMenu.Modules.Classes.Toys.ToyKit;

namespace iiMenu.Modules.Classes.Props
{
    /// <summary>A box over your gorilla. It stands on the floor like any other box while you stand still, and two feet stick out while you walk.</summary>
    public static class CardboardBox
    {
        private const string User = "Cardboard Box";
        private const float Wide = 0.78f, Deep = 0.66f, Tall = 0.9f, Wall = 0.012f, Slot = 0.7f;

        private static Worn own;
        private static readonly Dictionary<int, Worn> others = new Dictionary<int, Worn>();
        private static readonly Dictionary<int, float> lifters = new Dictionary<int, float>();
        private static int lifting;
        private static float liftSent;
        private static readonly bool[] gripped = new bool[2];

        public static void Enable()
        {
            PropNet.Use(User);
            Warm("cardboard");
        }

        public static void Disable()
        {
            own?.Remove();
            own = null;
            lifters.Clear();
            PropNet.Look(PropNet.Boxed | PropNet.Lifted, false);
            PropNet.Drop(User);
        }

        public static void Update()
        {
            PropNet.Update();
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            own ??= new Worn(true);
            bool lifted = ToyPlayer.Grip(true) && ToyPlayer.Grip(false) && !ToyGrab.Busy[0] && !ToyGrab.Busy[1];
            foreach (float until in lifters.Values)
                lifted |= Time.unscaledTime < until;
            PropNet.Look(PropNet.Boxed, true);
            PropNet.Look(PropNet.Lifted, lifted);
            own.Show(ToyPlayer.Head, ToyPlayer.Forward, ToyPlayer.Scale, lifted, Time.deltaTime);
        }

        /// <summary>Someone next to you holds your box up. It falls back when they stop saying so.</summary>
        public static void LiftedBy(PropNet.Peer peer, bool on)
        {
            if (own == null || peer.rig == null || Vector3.Distance(peer.rig.transform.position, ToyPlayer.Head) > 4f * Mathf.Max(1f, ToyPlayer.Scale))
                return;
            lifters[peer.actor] = on ? Time.unscaledTime + 0.8f : 0f;
        }

        public static void Forget(int actor)
        {
            lifters.Remove(actor);
            if (!others.TryGetValue(actor, out Worn worn))
                return;
            worn.Remove();
            others.Remove(actor);
        }

        public static void ShowOthers()
        {
            foreach (PropNet.Peer peer in PropNet.Peers.Values)
            {
                bool on = (peer.look & PropNet.Boxed) != 0 && peer.rig != null && peer.rig.headMesh != null;
                if (!on)
                {
                    if (others.Count > 0)
                        Forget(peer.actor);
                    continue;
                }
                if (!others.TryGetValue(peer.actor, out Worn worn))
                    others[peer.actor] = worn = new Worn(false);
                Transform head = peer.rig.headMesh.transform;
                worn.Hide(peer.rig);
                worn.Show(head.position, head.forward, peer.rig.scaleFactor, (peer.look & PropNet.Lifted) != 0, Time.deltaTime);
            }
            Reach();
        }

        /// <summary>Lets you lift the box of someone else by its side.</summary>
        private static void Reach()
        {
            for (int i = 0; i < 2; i++)
            {
                bool grip = ToyPlayer.Grip(i == 0), pressed = grip && !gripped[i];
                gripped[i] = grip;
                if (!pressed || lifting != 0 || ToyGrab.Busy[i])
                    continue;
                ToyPlayer.Hand(i == 0, out Vector3 hand, out _);
                foreach (KeyValuePair<int, Worn> pair in others)
                    if (pair.Value.Touches(hand))
                    {
                        lifting = pair.Key;
                        liftSent = 0f;
                        ToyPlayer.Vibrate(i == 0, 0.5f, 0.06f);
                    }
            }
            if (lifting == 0)
                return;
            bool on = gripped[0] || gripped[1];
            if (on && Time.unscaledTime < liftSent)
                return;
            liftSent = Time.unscaledTime + 0.3f;
            PropNet.Tell(PropNet.Part.Lift, writer => writer.Write(on), true, lifting);
            if (!on)
                lifting = 0;
        }

        /// <summary>The printed banana on the box, a bent outline.</summary>
        private static Vector2[] Banana(float size)
        {
            Vector2[] points = new Vector2[18];
            for (int i = 0; i < 9; i++)
            {
                float along = i / 8f, angle = Mathf.Lerp(200f, 340f, along) * Mathf.Deg2Rad, thick = Mathf.Sin(along * Mathf.PI) * 0.34f + 0.05f;
                Vector2 way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                points[i] = way * size;
                points[17 - i] = way * (size * (1f - thick)) + Vector2.up * (size * 0.04f);
            }
            return points;
        }

        /// <summary>A flat outline printed on a side. It is drawn for the +Z side and turned to the others.</summary>
        private static void Print(ToyMesh mesh, Vector2[] shape, Vector3 middle, float yaw, Color32 color)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            mesh.At(turn * middle, new Vector3(0f, yaw - 90f, 0f));
            // Plate lies in the YZ plane, so it is turned a quarter to face the side
            for (int i = 0; i < shape.Length; i++)
                shape[i].x = -shape[i].x;
            mesh.Plate(shape, 0.002f, color).At(Vector3.zero);
        }

        public static GameObject Model(bool inside, out Transform[] feet)
        {
            Color32 card = Rgb(196, 152, 100), dark = Rgb(168, 126, 80), edge = Rgb(222, 184, 134), tape = Rgb(222, 200, 152), ink = Rgb(112, 74, 44), black = Rgb(16, 13, 12);
            float x = Wide * 0.5f, z = Deep * 0.5f, tall = inside ? 0.15f : 0.07f;
            ToyMesh mesh = new ToyMesh();
            void Side(float yaw, float half, float away, float slot)
            {
                mesh.At(Vector3.zero, new Vector3(0f, yaw, 0f));
                float low = Slot - tall * 0.5f, high = Slot + tall * 0.5f;
                mesh.Box(new Vector3(0f, low * 0.5f, away), new Vector3(half * 2f, low, Wall), card).Box(new Vector3(0f, (high + Tall) * 0.5f, away), new Vector3(half * 2f, Tall - high, Wall), card);
                foreach (float side in new[] { -1f, 1f })
                    mesh.Box(new Vector3(side * (half + slot) * 0.5f, Slot, away), new Vector3(half - slot, tall, Wall), card);
                if (!inside)
                    mesh.Box(new Vector3(0f, Slot, away - 0.03f), new Vector3(slot * 2f + 0.04f, tall + 0.04f, 0.004f), black, glow: true);
                // The wavy middle of the board shows at the bottom edge
                for (float at = -half + 0.01f; at < half; at += 0.028f)
                    mesh.Box(new Vector3(at, 0.004f, away), new Vector3(0.012f, 0.012f, Wall * 1.15f), edge);
                mesh.At(Vector3.zero);
            }
            Side(0f, x, z, inside ? 0.3f : 0.075f);
            Side(180f, x, z, inside ? 0.3f : 0.075f);
            Side(90f, z, x, inside ? 0.24f : 0.075f);
            Side(270f, z, x, inside ? 0.24f : 0.075f);

            // Two flaps that do not quite close, with tape over the gap
            mesh.At(new Vector3(-x, Tall, 0f), new Vector3(0f, 0f, 1.6f)).Box(new Vector3(x * 0.495f, 0f, 0f), new Vector3(x * 0.99f, Wall, Deep), card)
                .At(new Vector3(x, Tall, 0f), new Vector3(0f, 0f, -2.4f)).Box(new Vector3(-x * 0.495f, 0f, 0f), new Vector3(x * 0.99f, Wall, Deep), dark).At(Vector3.zero)
                .Box(new Vector3(0f, Tall + 0.019f, 0f), new Vector3(0.07f, 0.002f, Deep + 0.014f), tape);
            foreach (float side in new[] { -1f, 1f })
                mesh.Box(new Vector3(0.004f * side, Tall - 0.055f, side * (z + 0.0075f)), new Vector3(0.07f, 0.15f, 0.002f), tape);

            float face = z + Wall * 0.5f + 0.001f, flank = x + Wall * 0.5f + 0.001f;
            foreach (float yaw in new[] { 0f, 180f })
            {
                Vector2[] banana = Banana(0.16f);
                mesh.At(Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0.5f, face), new Vector3(0f, yaw, 0f));
                for (int i = 0; i < 8; i++)
                    mesh.Quad(banana[i], banana[i + 1], banana[16 - i], banana[17 - i], ink);
                mesh.At(Vector3.zero);
            }
            foreach (float yaw in new[] { 90f, 270f })
                foreach (float side in new[] { -0.06f, 0.06f })
                {
                    Print(mesh, new[] { new Vector2(-0.05f, 0f), new Vector2(0f, 0.06f), new Vector2(0.05f, 0f) }, new Vector3(side, 0.45f, flank), yaw, ink);
                    Print(mesh, new[] { new Vector2(-0.018f, -0.07f), new Vector2(-0.018f, 0.002f), new Vector2(0.018f, 0.002f), new Vector2(0.018f, -0.07f) }, new Vector3(side, 0.45f, flank), yaw, ink);
                    Print(mesh, new[] { new Vector2(-0.05f, 0f), new Vector2(-0.05f, 0.012f), new Vector2(0.05f, 0.012f), new Vector2(0.05f, 0f) }, new Vector3(side, 0.35f, flank), yaw, ink);
                }
            // A torn shipping label
            mesh.At(new Vector3(0.24f, 0.24f, face), new Vector3(0f, 0f, -4f)).Box(Vector3.zero, new Vector3(0.17f, 0.11f, 0.002f), Rgb(236, 232, 220));
            for (int i = 0; i < 9; i++)
                mesh.Box(new Vector3(-0.06f + i * 0.013f, -0.022f, 0.0015f), new Vector3(i % 3 == 0 ? 0.007f : 0.004f, 0.035f, 0.001f), Rgb(40, 38, 36));
            foreach (float line in new[] { 0.035f, 0.018f })
                mesh.Box(new Vector3(-0.015f, line, 0.0015f), new Vector3(0.1f, 0.006f, 0.001f), Rgb(120, 116, 108));
            mesh.At(Vector3.zero);

            GameObject model = mesh.Make("iiMenu_Box", ToyWorld.Root);
            feet = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                Color32 skin = Rgb(66, 58, 56), fur = Rgb(44, 38, 38);
                float side = i == 0 ? -1f : 1f;
                ToyMesh foot = new ToyMesh().Ball(new Vector3(0f, 0.035f, 0.02f), new Vector3(0.052f, 0.036f, 0.085f), skin, 8, 12).Ball(new Vector3(0f, 0.075f, -0.02f), new Vector3(0.05f, 0.065f, 0.055f), fur, 8, 12)
                    .Ball(new Vector3(-side * 0.056f, 0.026f, 0.045f), new Vector3(0.02f, 0.018f, 0.036f), skin, 6, 9);
                for (int toe = 0; toe < 4; toe++)
                    foot.Ball(new Vector3(side * (-0.032f + toe * 0.022f), 0.02f, 0.105f - toe * 0.007f), new Vector3(0.0135f, 0.016f, 0.024f), skin, 6, 9);
                feet[i] = foot.Make("Foot", ToyWorld.Root).transform;
            }
            return model;
        }

        /// <summary>One box on one player.</summary>
        internal sealed class Worn
        {
            private readonly Transform box;
            private readonly Transform[] feet;
            private readonly bool mine;
            private readonly List<Renderer> hidden = new List<Renderer>();
            private VRRig rig;
            private Vector3 spot, lastHead;
            private float yaw, lift, pace, step, stillFor, tall = Tall, hideAt, scale = 1f, high;
            private bool started, walking, wasLifted;

            public Worn(bool mine)
            {
                this.mine = mine;
                box = Model(mine, out feet).transform;
            }

            /// <summary>Its feet are out and it moves. Only for the tests.</summary>
            internal bool Walking => walking;
            internal Transform Box => box;

            public bool Touches(Vector3 hand)
            {
                Vector3 local = box.InverseTransformPoint(hand);
                return Mathf.Abs(local.x) < Wide * 0.5f + 0.15f && Mathf.Abs(local.z) < Deep * 0.5f + 0.15f && local.y > -0.15f && local.y < Tall + 0.2f;
            }

            /// <summary>The gorilla inside is not drawn while the box is over it.</summary>
            public void Hide(VRRig who)
            {
                if (lift > 0.35f)
                {
                    Unhide();
                    return;
                }
                if (rig == who && Time.time < hideAt)
                    return;
                if (rig != who)
                    Unhide();
                rig = who;
                hideAt = Time.time + 0.5f;
                foreach (Renderer part in who.GetComponentsInChildren<Renderer>(false))
                    if (!part.forceRenderingOff)
                    {
                        part.forceRenderingOff = true;
                        hidden.Add(part);
                    }
            }

            private void Unhide()
            {
                foreach (Renderer part in hidden)
                    if (part != null)
                        part.forceRenderingOff = false;
                hidden.Clear();
                hideAt = 0f;
            }

            public void Show(Vector3 head, Vector3 forward, float size, bool lifted, float delta)
            {
                scale = Mathf.Clamp(size, 0.05f, 6f);
                Vector3 moved = head - lastHead;
                lastHead = head;
                bool jumped = !started || moved.sqrMagnitude > 4f * scale * scale;
                float speed = jumped ? 0f : new Vector2(moved.x, moved.z).magnitude / Mathf.Max(delta, 0.001f) / scale;
                pace = Mathf.Lerp(pace, speed, 1f - Mathf.Exp(-9f * delta));
                bool ground = Physics.Raycast(head, Vector3.down, out RaycastHit hit, 1.7f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.5f;
                Vector3 flat = Vector3.ProjectOnPlane(forward, Vector3.up);
                float facing = flat.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flat).eulerAngles.y : yaw;

                // Looking around inside of it must not move it, so it stays until the head leaves its middle
                float off = new Vector2(head.x - spot.x, head.z - spot.z).magnitude / scale;
                stillFor = ground && pace < 0.22f ? stillFor + delta : 0f;
                walking = jumped || !ground || (walking ? stillFor < 0.25f : pace > 0.35f && off > 0.1f || off > 0.24f);
                if (jumped)
                    (spot, yaw, started) = (head, facing, true);

                float floor = ground ? hit.point.y : head.y - 0.75f * scale;
                float want = Mathf.Clamp((head.y - floor) / scale + 0.17f, 0.62f, 1.25f), bottom = floor;
                if (walking)
                {
                    Vector3 goal = Vector3.Lerp(spot, head, 1f - Mathf.Exp(-22f * delta));
                    spot = new Vector3(goal.x, 0f, goal.z);
                    yaw = Mathf.LerpAngle(yaw, facing, 1f - Mathf.Exp(-7f * delta));
                    step += delta * Mathf.Clamp(5f + pace * 3.2f, 5f, 17f);
                    want -= 0.2f;
                    bottom += (0.2f + Mathf.Abs(Mathf.Sin(step)) * 0.025f) * scale;
                }
                tall = Mathf.Lerp(tall, want, 1f - Mathf.Exp(-10f * delta));
                float height = high = Mathf.Lerp(high, bottom, jumped ? 1f : 1f - Mathf.Exp((walking ? -20f : -14f) * delta));

                if (lifted != wasLifted)
                {
                    wasLifted = lifted;
                    ToyWorld.Play("cardboard", new Vector3(spot.x, height + 0.4f * scale, spot.z), 0.5f, lifted ? 1.05f : 0.85f, share: mine ? Libraries.Audio.SharedSounds.Toys : null);
                }
                lift = Mathf.MoveTowards(lift, lifted ? 1f : 0f, delta * (lifted ? 4.5f : 6f));
                float ease = Mathf.SmoothStep(0f, 1f, lift), sway = walking ? Mathf.Sin(step) * 3.2f : 0f;
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-58f * ease + (walking ? 2.5f : 0f), 0f, sway);
                // It tips over its back edge, and rises a bit with it
                Vector3 hinge = new Vector3(0f, 0f, -Deep * 0.5f * scale), at = new Vector3(spot.x, height, spot.z) + Quaternion.Euler(0f, yaw, 0f) * hinge + Vector3.up * (0.42f * ease * scale);
                box.SetPositionAndRotation(at - turn * hinge, turn);
                box.localScale = new Vector3(scale, scale * tall / Tall, scale);

                bool shown = walking && lift < 0.35f && !mine || walking && mine;
                for (int i = 0; i < 2; i++)
                {
                    if (feet[i].gameObject.activeSelf != shown)
                        feet[i].gameObject.SetActive(shown);
                    if (!shown)
                        continue;
                    float side = i == 0 ? -1f : 1f, phase = step + i * Mathf.PI, stride = ground ? Mathf.Clamp01(pace) * 0.13f : 0.02f;
                    Quaternion way = Quaternion.Euler(0f, yaw, 0f);
                    Vector3 foot = new Vector3(spot.x, ground ? floor : height - 0.06f * scale, spot.z) + way * new Vector3(side * 0.13f, Mathf.Max(0f, Mathf.Cos(phase)) * 0.055f * (ground ? 1f : 0.3f), Mathf.Sin(phase) * stride) * scale;
                    feet[i].SetPositionAndRotation(foot, way * Quaternion.Euler(ground ? Mathf.Cos(phase) * -14f : 28f, side * 9f, 0f));
                    feet[i].localScale = Vector3.one * (scale * 1.2f);
                }
            }

            public void Remove()
            {
                Unhide();
                if (box != null)
                    Object.Destroy(box.gameObject);
                foreach (Transform foot in feet)
                    if (foot != null)
                        Object.Destroy(foot.gameObject);
            }
        }
    }
}
