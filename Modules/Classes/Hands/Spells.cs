/*
 * ii's Stupid Menu  Modules/Classes/Hands/Spells.cs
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
using iiMenu.Libraries.Audio;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes
{
    /// <summary>They are sent as numbers, so only add new ones at the end.</summary>
    public enum Spell : byte { None, Shield, Lightning, Wind, Fire }

    /// <summary>A wand that casts what you draw: a circle is a shield, a zigzag lightning, a spiral wind and a check mark fire.</summary>
    public static class Spells
    {
        private const string User = "Spells";
        private const float Rest = 0.4f, ShieldTime = 6f, WindReach = 8f, FireSpeed = 14f, FireRadius = 1.8f, WandLength = 0.3f, HardestPush = 5.5f, PushGap = 0.6f;
        private static readonly Color blue = new Color(0.45f, 0.8f, 1f, 0.9f), yellow = new Color(0.8f, 0.9f, 1f, 1f), grey = new Color(0.8f, 0.9f, 0.92f, 0.45f), orange = new Color(1f, 0.55f, 0.15f, 0.9f);

        private sealed class Shield
        {
            public Transform holder;
            public LineRenderer edge;
            public MeshRenderer glow;
            public float until;
        }

        private sealed class Fireball
        {
            public Vector3 at, way;
            public float left, scale, trailAt;
            public bool guest;
        }

        private static readonly Dictionary<VRRig, Shield> shields = new Dictionary<VRRig, Shield>();
        private static readonly List<VRRig> gone = new List<VRRig>();
        private static readonly List<Fireball> fires = new List<Fireball>();
        private static HandDrawing drawing;
        private static GameObject wand;
        private static float readyAt, pushedAt;
        private static bool holding;

        public static bool LeftHand, Pushes = true;
        public static bool On { get; private set; }

        /// <summary>The hand that holds the wand. It draws spells and nothing else.</summary>
        public static bool Uses(bool left) => On && left == LeftHand;

        public static void Enable()
        {
            ToyWorld.Use(User);
            ToyKit.Warm("tesla", "swing", "explosion", "clang", "click");
            drawing = new HandDrawing(blue);
            On = true;
        }

        public static void Disable()
        {
            On = false;
            if (holding)
                DesktopHands.Release(LeftHand);
            holding = false;
            drawing?.Remove();
            foreach (Shield shield in shields.Values)
                if (shield.holder != null)
                    Object.DestroyImmediate(shield.holder.gameObject);
            shields.Clear();
            fires.Clear();
            if (wand != null)
                Object.DestroyImmediate(wand);
            ToyWorld.Drop(User);
        }

        public static void ChangeHand(bool left)
        {
            if (holding)
                DesktopHands.Release(LeftHand);
            holding = false;
            drawing?.Clear();
            LeftHand = left;
        }

        private static Spell Of(HandShape shape) => shape switch
        {
            HandShape.Circle => Spell.Shield,
            HandShape.Zigzag => Spell.Lightning,
            HandShape.Spiral => Spell.Wind,
            HandShape.Check => Spell.Fire,
            _ => Spell.None
        };

        public static void Update()
        {
            if (!ToyPlayer.Ready)
                return;
            float scale = ToyPlayer.Scale;
            bool draws = Draws(scale);
            ToyPlayer.Hand(LeftHand, out Vector3 hand, out Quaternion turn);
            if (wand == null)
                wand = MakeWand();
            turn *= Quaternion.Euler(-35f, 0f, 0f);
            wand.transform.SetPositionAndRotation(hand, turn);
            wand.transform.localScale = Vector3.one * scale;
            Vector3 tip = hand + turn * Vector3.forward * (WandLength * scale);

            if (draws && Time.frameCount % 3 == 0)
                ToyWorld.Puff(tip, Random.insideUnitSphere * (0.1f * scale), blue, 0.03f * scale, 0.35f);
            if (drawing.Step(draws, tip, out HandShape shape))
                Finish(Of(shape), tip);
            drawing.Keep();
            Shine();
            Burn();
        }

        private static bool Draws(float scale)
        {
            if (Frontend.Settings.menu != null)
                return false;
            if (DesktopHands.InVR)
                return ToyPlayer.Trigger(LeftHand);
            bool key = DesktopHands.Key(Key.J);
            if (key && HandDrawing.MouseTip(out Vector3 tip))
            {
                // Puts the tip of the wand on the cursor
                Quaternion view = ToyPlayer.Camera.rotation;
                var state = LeftHand ? References.Player.LeftHand : References.Player.RightHand;
                Quaternion controller = view * Quaternion.Inverse(state.handRotOffset);
                DesktopHands.Hold(LeftHand, tip - view * Quaternion.Euler(-35f, 0f, 0f) * Vector3.forward * (WandLength * scale) - controller * state.handOffset * scale, controller);
                holding = true;
            }
            else if (holding)
            {
                DesktopHands.Release(LeftHand);
                holding = false;
            }
            return key;
        }

        private static void Finish(Spell spell, Vector3 tip)
        {
            if (spell == Spell.None || Time.time < readyAt)
            {
                ToyWorld.Puff(tip, Vector3.up * 0.2f, new Color(0.4f, 0.4f, 0.4f, 0.5f), 0.12f * ToyPlayer.Scale, 0.5f);
                ToyWorld.Play("click", tip, 0.3f, 0.6f);
                return;
            }
            readyAt = Time.time + Rest;
            Vector3 look = ToyPlayer.Camera.forward;
            SpellCast cast = new SpellCast
            {
                spell = spell,
                left = LeftHand,
                yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg,
                pitch = Mathf.Asin(Mathf.Clamp(look.y, -1f, 1f)) * Mathf.Rad2Deg,
                distance = spell == Spell.Lightning || spell == Spell.Fire ? Aim(ToyPlayer.Head, look) : 0f
            };
            Cast(cast, null);
            SpellNet.Send(cast);
            ToyPlayer.Vibrate(LeftHand, 2f, 0.12f);
        }

        // The first thing in the way: the map, a prop, a dummy or somebody
        private static float Aim(Vector3 from, Vector3 way)
        {
            float reach = Physics.Raycast(from, way, out RaycastHit hit, SpellCast.Furthest, ToyPlayer.MapMask | ToyPlayer.PropMask, QueryTriggerInteraction.Ignore) ? hit.distance : SpellCast.Furthest;
            foreach ((VRRig rig, string _) in ToyPlayer.Others())
            {
                Vector3 off = rig.transform.position - from;
                float along = Vector3.Dot(off, way);
                if (along > 0.3f && along < reach && (off - way * along).magnitude < 0.5f * Mathf.Clamp(rig.scaleFactor, 0.2f, 5f))
                    reach = along;
            }
            return reach;
        }

        /// <param name="rig">Who cast it, or nothing for you. Someone else's spell never touches your props, they run it on their side.</param>
        public static void Cast(SpellCast cast, VRRig rig)
        {
            bool guest = rig != null;
            string share = guest ? null : SharedSounds.Toys;
            float scale = guest ? Mathf.Clamp(rig.scaleFactor, 0.1f, 5f) : ToyPlayer.Scale;
            Vector3 head = guest ? rig.headMesh.transform.position : ToyPlayer.Head, way = Quaternion.Euler(-cast.pitch, cast.yaw, 0f) * Vector3.forward;
            Vector3 tip = guest ? (cast.left ? rig.leftHandTransform : rig.rightHandTransform).position : wand.transform.TransformPoint(0f, 0f, WandLength);
            switch (cast.spell)
            {
                case Spell.Shield:
                    Protect(guest ? rig : References.LocalRig);
                    ToyWorld.Play("clang", head, 0.5f, 1.6f, share);
                    return;
                case Spell.Lightning:
                    Vector3 end = head + way * cast.distance;
                    for (int i = 0; i < 3; i++)
                        ToyWorld.Bolt(tip, end, i == 0 ? Color.white : yellow, i == 0 ? 0.03f : 0.015f, 0.18f + 0.07f * i);
                    ToyWorld.Sparks(end, -way, yellow, 16, 4f * scale, 0.03f * scale);
                    ToyWorld.Light(end - way * 0.05f, -way, yellow, 2f * scale, 0.25f, true);
                    ToyWorld.Play("tesla", end, 0.9f, 1f, share);
                    Strike(guest, end, 1.3f * scale, way * 4f + Vector3.up * 2f, 60f);
                    return;
                case Spell.Wind:
                    Blow(head, way, scale);
                    ToyWorld.Play("swing", head + way * scale, 1f, 0.5f, share);
                    Strike(guest, head, 0f, way * 7f + Vector3.up * 2f, 5f, way, WindReach * scale);
                    return;
                case Spell.Fire:
                    if (fires.Count >= 24)
                        return;
                    // Starts at the wand and ends where you looked
                    Vector3 path = head + way * cast.distance - tip;
                    fires.Add(new Fireball { at = tip, way = path.normalized, left = path.magnitude, scale = scale, guest = guest });
                    ToyWorld.Play("swing", tip, 0.7f, 0.8f, share);
                    return;
            }
        }

        // Everything near a point, or in front of the caster when there is a direction
        private static void Strike(bool guest, Vector3 from, float radius, Vector3 push, float damage, Vector3 way = default, float reach = 0f)
        {
            float Part(Vector3 at)
            {
                Vector3 off = at - from;
                float away = off.magnitude;
                if (reach <= 0f)
                    return away < radius ? 1f - 0.5f * away / radius : 0f;
                return away < reach && away > 0.05f && Vector3.Dot(off / away, way) > 0.8f ? 1f - 0.7f * away / reach : 0f;
            }

            if (guest)
            {
                float part = Part(References.BodyCollider.transform.position);
                if (part <= 0f)
                    return;
                if (Protected(References.LocalRig))
                    ToyWorld.Play("clang", ToyPlayer.Head, 0.6f, 1.3f, null);
                else if (Pushes && !HandPoses.RealTag && Time.time > pushedAt + PushGap)
                {
                    pushedAt = Time.time;
                    ToyPlayer.Push(Vector3.ClampMagnitude(push * part, HardestPush) * ToyPlayer.Scale);
                    ToyPlayer.Vibrate(true, 2f, 0.15f);
                    ToyPlayer.Vibrate(false, 2f, 0.15f);
                }
                return;
            }

            for (int i = ToyWorld.Targets.Count - 1; i >= 0; i--)
            {
                if (i >= ToyWorld.Targets.Count)
                    continue;
                IToyTarget target = ToyWorld.Targets[i];
                float part = Part(target.Center);
                if (part > 0f)
                    target.Hit(new ToyHit { point = target.Center - push.normalized * 0.2f, push = push * part, damage = damage * part, blast = true });
            }
        }

        private static void Blow(Vector3 head, Vector3 way, float scale)
        {
            Quaternion turn = Quaternion.LookRotation(way);
            for (int i = 0; i < 48; i++)
            {
                float along = i / 48f, angle = along * 1440f;
                Vector3 around = turn * Quaternion.Euler(0f, 0f, angle) * Vector3.right;
                ToyWorld.Puff(head + (way * (0.6f + along * 2f) + around * (0.2f + along * 0.8f)) * scale, (way * 9f + Vector3.Cross(way, around) * 3f) * scale, grey, (0.25f + 0.4f * along) * scale, 0.55f);
            }
        }

        private static void Burn()
        {
            for (int i = fires.Count - 1; i >= 0; i--)
            {
                Fireball fire = fires[i];
                float step = Mathf.Min(FireSpeed * fire.scale * Time.deltaTime, fire.left);
                fire.at += fire.way * step;
                fire.left -= step;
                if (Time.time >= fire.trailAt)
                {
                    fire.trailAt = Time.time + 0.02f;
                    ToyWorld.Puff(fire.at, Random.insideUnitSphere * (0.4f * fire.scale), orange, 0.3f * fire.scale, 0.25f);
                    ToyWorld.Puff(fire.at, Vector3.zero, new Color(1f, 0.9f, 0.6f, 1f), 0.18f * fire.scale, 0.06f);
                }
                if (fire.left > 0f)
                    continue;
                fires.RemoveAt(i);
                ToyWorld.Flames(fire.at, FireRadius * fire.scale * 0.7f, false, fire.guest ? null : SharedSounds.Toys);
                Strike(fire.guest, fire.at, FireRadius * fire.scale, fire.way * 3f + Vector3.up * 4f, 70f);
            }
        }

        private static bool Protected(VRRig rig) => shields.TryGetValue(rig, out Shield shield) && Time.time < shield.until;

        private static void Protect(VRRig rig)
        {
            if (!shields.TryGetValue(rig, out Shield shield))
            {
                shield = new Shield { holder = new GameObject("iiMenu_Shield").transform };
                shield.holder.SetParent(ToyWorld.Root, false);
                shield.glow = ToyKit.Quad("Glow", shield.holder, ToyKit.Glow);
                MaterialPropertyBlock tint = new MaterialPropertyBlock();
                tint.SetColor("_BaseColor", new Color(blue.r, blue.g, blue.b, 0.16f));
                shield.glow.SetPropertyBlock(tint);
                shield.edge = shield.holder.gameObject.AddComponent<LineRenderer>();
                shield.edge.sharedMaterial = AnimeFx.LineMaterial;
                shield.edge.useWorldSpace = false;
                shield.edge.loop = true;
                // A circle with eight small points, so it does not look like a plain ring
                shield.edge.positionCount = 64;
                for (int i = 0; i < 64; i++)
                {
                    float angle = Mathf.PI * 2f * i / 64f;
                    shield.edge.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * (i % 8 == 0 ? 0.62f : 0.55f));
                }
                shields[rig] = shield;
            }
            shield.until = Time.time + ShieldTime;
        }

        private static void Shine()
        {
            gone.Clear();
            foreach (KeyValuePair<VRRig, Shield> pair in shields)
            {
                VRRig rig = pair.Key;
                Shield shield = pair.Value;
                float left = shield.until - Time.time;
                if (rig == null || !rig.gameObject.activeInHierarchy || left <= 0f || shield.holder == null)
                {
                    gone.Add(rig);
                    continue;
                }
                bool mine = rig == References.LocalRig;
                Transform head = mine ? ToyPlayer.Camera : rig.headMesh.transform;
                float scale = mine ? ToyPlayer.Scale : Mathf.Clamp(rig.scaleFactor, 0.1f, 5f);
                Vector3 front = Vector3.ProjectOnPlane(head.forward, Vector3.up);
                if (front.sqrMagnitude < 0.01f)
                    front = head.up;
                front.Normalize();
                shield.holder.SetPositionAndRotation(head.position + (front * 0.75f + Vector3.down * 0.25f) * scale, Quaternion.LookRotation(front) * Quaternion.Euler(0f, 0f, Time.time * 25f));
                shield.holder.localScale = Vector3.one * scale;
                float shine = Mathf.Clamp01(left) * (0.8f + 0.2f * Mathf.Sin(Time.time * 7f));
                shield.edge.widthMultiplier = 0.025f * scale;
                shield.edge.startColor = shield.edge.endColor = new Color(blue.r, blue.g, blue.b, shine);
                shield.glow.transform.localScale = Vector3.one * (1.5f * Mathf.Clamp01(left * 3f));
            }
            foreach (VRRig rig in gone)
            {
                if (shields[rig].holder != null)
                    Object.Destroy(shields[rig].holder.gameObject);
                shields.Remove(rig);
            }
        }

        private static GameObject MakeWand()
        {
            Color32 wood = ToyKit.Rgb(92, 58, 34), dark = ToyKit.Rgb(54, 33, 20), tip = ToyKit.Rgb(190, 235, 255);
            return new ToyMesh()
                .Tube(new Vector3(0f, 0f, -0.05f), new Vector3(0f, 0f, 0.05f), 0.011f, 0.01f, dark)
                .Ball(new Vector3(0f, 0f, -0.055f), Vector3.one * 0.014f, wood)
                .Tube(new Vector3(0f, 0f, 0.05f), new Vector3(0f, 0f, 0.058f), 0.014f, 0.013f, wood)
                .Tube(new Vector3(0f, 0f, 0.058f), new Vector3(0f, 0.004f, 0.16f), 0.008f, 0.0065f, wood)
                .Tube(new Vector3(0f, 0.004f, 0.16f), new Vector3(0f, 0f, WandLength), 0.0065f, 0.0035f, wood)
                .Ball(new Vector3(0f, 0f, WandLength), Vector3.one * 0.006f, tip, 5, 8, true)
                .Make("iiMenu_Wand", ToyWorld.Root);
        }
    }
}
