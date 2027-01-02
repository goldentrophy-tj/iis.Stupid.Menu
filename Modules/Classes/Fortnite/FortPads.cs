/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortPads.cs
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
using iiMenu.Core;
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Fortnite
{
    public enum FortPadKind : byte { Bouncer, Directional, Jump, Launch }
    public enum FortGrenadeKind : byte { Shockwave, Impulse }

    /// <summary>A bounce, jump or launch pad on a surface. +Y points away from the surface and +Z is where a directional pad throws you.</summary>
    public sealed class FortPad : MonoBehaviour, IFortTarget
    {
        public FortPadKind Kind;
        public ushort Id;
        public bool Mine;
        public int GuestOwner;
        public int Owner => Mine ? Fort.Me : GuestOwner;

        internal Collider anchor;
        internal bool hadAnchor;
        internal Vector3 anchorPosition;
        internal Quaternion anchorRotation;
        internal Transform visual;
        internal float firedAt = -9f;

        // A pad covers what it is on, so whatever is behind it takes the hit
        public void Hit(FortHit hit)
        {
            if (anchor != null)
                Fort.HitCollider(anchor, hit);
        }

        private void OnCollisionEnter(Collision collision)
        {
            Rigidbody body = collision.rigidbody;
            if (body == null || body.isKinematic || body == References.Rigidbody)
                return;
            body.linearVelocity = FortPads.BounceVelocity(Kind, body.linearVelocity, transform.up, transform.forward);
            FortPads.FireAndTell(this);
        }
    }

    /// <summary>Bouncers, jump pads, launch pads, shockwave and impulse grenades. The numbers come from the game's AthenaGameData table.</summary>
    public static class FortPads
    {
        private const string Folder = "Pads/", User = "Fortnite Pads";
        private const int MostPads = 20, MostGrenades = 12;
        private const float Reach = 6f, GrenadeSize = 0.7f;

        // Fortnite falls with 28 m/s2 and Gorilla Tag with 9.81, so this speed gives the same path at Fort.World size.
        // Bouncers also turn gravity down to 40% for 2 seconds, and that is in their speed
        public static readonly float Speed = Mathf.Sqrt(Fort.World * 9.81f / 28f), Floaty = Mathf.Sqrt(Fort.World * 9.81f / 11.2f);

        /// <summary>Your own pads and grenades. The networking listens to these.</summary>
        public static event Action<ushort, FortPadKind, Vector3, Quaternion> Placed;
        public static event Action<ushort> Removed;
        /// <summary>You or something of yours bounced on a pad. The first number is the owner of the pad.</summary>
        public static event Action<int, ushort> Fired;
        public static event Action<ushort, FortGrenadeKind, Vector3, Vector3> Thrown;
        public static event Action<ushort, FortGrenadeKind, Vector3> Exploded;

        private static readonly List<FortPad> pads = new List<FortPad>();
        /// <summary>Every pad there is, for telling somebody who joins later about the ones that are Mine.</summary>
        public static IReadOnlyList<FortPad> Pads => pads;

        private static bool on;

        #region Items
        private static readonly FortItemDef[] items =
        {
            Pad("bouncer", "Bouncer", FortPadKind.Bouncer, FortRarity.Rare, 999, 0.06f),
            Pad("directional", "Directional Jump Pad", FortPadKind.Directional, FortRarity.Rare, 20, 0.12f),
            Pad("jump", "Jump Pad", FortPadKind.Jump, FortRarity.Rare, 20, 0.12f),
            Pad("launch", "Launch Pad", FortPadKind.Launch, FortRarity.Epic, 20, 0.1f),
            Grenade("shockwave", "Shockwave Grenade", FortGrenadeKind.Shockwave, FortRarity.Epic, 3),
            Grenade("impulse", "Impulse Grenade", FortGrenadeKind.Impulse, FortRarity.Rare, 9)
        };

        private static FortItemDef Pad(string id, string name, FortPadKind kind, FortRarity rarity, int stack, float size) => new FortItemDef
        {
            id = id, name = name, icon = $"{Folder}icon_{id}.png", kind = FortItemKind.Trap, rarity = rarity, stack = stack,
            model = parent => FortAssets.Spawn($"{Folder}{id}.fnm", parent, size),
            equip = item => { Hold(item); MakeGhost(kind); },
            hold = item => Aim(item, kind),
            unequip = item => PutAway()
        };

        private static FortItemDef Grenade(string id, string name, FortGrenadeKind kind, FortRarity rarity, int stack) => new FortItemDef
        {
            id = id, name = name, icon = $"{Folder}icon_{id}.png", kind = FortItemKind.Throwable, rarity = rarity, stack = stack,
            model = parent => FortAssets.Spawn($"{Folder}{id}.fnm", parent, GrenadeSize),
            equip = Hold,
            hold = item => HoldGrenade(item, kind),
            unequip = item => PutAway()
        };

        public static void Enable()
        {
            on = true;
            Fort.Set("Pads", true);
            Listen();
            foreach (FortItemDef def in items)
                Fort.Add(def);
            FortAssets.Warm("Pads/bouncer.fnm", "Pads/bouncerwall.fnm", "Pads/directional.fnm", "Pads/launch.fnm", "Pads/umbrella.fnm", "Pads/shockwave.fnm", "Pads/bounce1.ogg", "Pads/bounce2.ogg",
                "Pads/bounceplace.ogg", "Pads/jump1.ogg", "Pads/jump2.ogg", "Pads/jumpplace.ogg", "Pads/launch1.ogg", "Pads/launchlayer.ogg", "Pads/launchplace.ogg", "Pads/shock1.ogg", "Pads/shock2.ogg",
                "Pads/shockwub.ogg", "Pads/whoosh.ogg", "Pads/shockalarm.ogg", "Pads/stick.ogg", "Pads/throw.ogg");
            if (Fort.Chests)
                return;
            foreach (int index in new[] { 0, 1, 4 })
                Fort.Give(new FortItem { def = items[index], count = Mathf.Min(items[index].stack, 10) });
            if (Fort.Held == null)
                Fort.Select(SlotOf(items[0]) + 1);
        }

        public static void Update() => Fort.Tick();

        public static void Disable()
        {
            on = false;
            PutAway();
            RemoveAll();
            for (int i = grenades.Count - 1; i >= 0; i--)
                if (grenades[i].mine)
                    Drop(i);
            foreach (FortItemDef def in items)
            {
                Fort.Items.Remove(def.id);
                int slot = SlotOf(def);
                if (slot >= 0)
                    Fort.Slots[slot] = null;
            }
            canGlide = false;
            Fold();
            if (pads.Count == 0 && grenades.Count == 0)
                ToyWorld.Tick -= Tick;
            Fort.Set("Pads", false);
        }

        private static int SlotOf(FortItemDef def) => Array.FindIndex(Fort.Slots, slot => slot != null && slot.def == def);

        /// <summary>Puts one of the items in your hand. It takes the slot you hold when there is no free one.</summary>
        public static void Get(string id)
        {
            if (!on)
                ToyPlayer.TurnOn(User);
            if (!on)
                return;
            if (Fort.Chests)
            {
                ToyPlayer.Error("You have to find this in a chest while the chests are on.");
                return;
            }
            FortItemDef def = Fort.Items[id];
            int slot = SlotOf(def);
            if (slot < 0)
                slot = Array.IndexOf(Fort.Slots, null);
            if (slot < 0)
                slot = Mathf.Max(Fort.Selected - 1, 0);
            Fort.Slots[slot] = new FortItem { def = def, count = Mathf.Min(def.stack, 10) };
            Fort.Mode = FortMode.Combat;
            Fort.Select(slot + 1);
        }

        private static void Spend(FortItem item)
        {
            if (!Fort.FreeAmmo)
                Fort.Use(item);
        }
        #endregion

        #region In the hand
        private static GameObject held, ghost;
        private static Material blueprint;
        private static bool triggerHeld, armed;
        private static Vector3 lastHand, handVelocity;
        private static float readyAt;
        private static readonly Color fits = new Color(0.1f, 0.45f, 1f, 0.55f), blocked = new Color(1f, 0.12f, 0.08f, 0.55f);

        private static void Hold(FortItem item)
        {
            PutAway();
            held = new GameObject("iiMenu_FortHeld");
            held.transform.SetParent(ToyWorld.Root, false);
            item.def.model(held.transform);
            ToyPlayer.Hand(false, out lastHand, out _);
            triggerHeld = true;
        }

        private static void PutAway()
        {
            if (held != null)
                Object.Destroy(held);
            if (ghost != null)
                Object.Destroy(ghost);
            held = ghost = null;
            armed = false;
        }

        private static bool Pressed(out bool released)
        {
            bool trigger = ToyPlayer.Trigger(false), pressed = trigger && !triggerHeld;
            released = !trigger && triggerHeld;
            triggerHeld = trigger;
            return pressed;
        }

        private static void MakeGhost(FortPadKind kind)
        {
            ghost = new GameObject("iiMenu_FortBlueprint");
            ghost.transform.SetParent(ToyWorld.Root, false);
            blueprint = ToyKit.Blended(null, true);
            OwnedAssets.Track(ghost, blueprint);
            Look(ghost.transform, kind == FortPadKind.Bouncer ? "bouncer" : File(kind, Vector3.up), true);
            if (kind == FortPadKind.Bouncer)
                Look(ghost.transform, "bouncerwall", true);
            else if (kind == FortPadKind.Directional)
                Arrow(ghost.transform);
            ghost.SetActive(false);
        }

        private static GameObject Look(Transform parent, string file, bool asBlueprint)
        {
            if (!asBlueprint)
                return FortAssets.Spawn($"{Folder}{file}.fnm", parent);
            GameObject look = new GameObject(file);
            look.transform.SetParent(parent, false);
            look.transform.localScale = Vector3.one * Fort.World;
            Material material = blueprint;
            FortAssets.Model($"{Folder}{file}.fnm", model =>
            {
                if (look == null)
                    return;
                Material[] all = new Material[model.materials.Length];
                for (int i = 0; i < all.Length; i++)
                    all[i] = material;
                look.AddComponent<MeshFilter>().sharedMesh = model.mesh;
                look.AddComponent<MeshRenderer>().sharedMaterials = all;
            });
            return look;
        }

        private static void Arrow(Transform parent)
        {
            Color32 color = ToyKit.Rgb(255, 150, 40);
            GameObject arrow = new ToyMesh().Tri(new Vector3(-0.16f, 0f, 0f), new Vector3(0f, 0f, 0.24f), new Vector3(0.16f, 0f, 0f), color, true)
                .Quad(new Vector3(-0.06f, 0f, -0.26f), new Vector3(-0.06f, 0f, 0f), new Vector3(0.06f, 0f, 0f), new Vector3(0.06f, 0f, -0.26f), color, true).Make("Arrow", parent);
            arrow.transform.localPosition = new Vector3(0f, 0.3f, 0.1f);
            arrow.transform.localRotation = Quaternion.Euler(-35f, 0f, 0f);
        }

        private static void Aim(FortItem item, FortPadKind kind)
        {
            if (held == null || ghost == null)
                return;
            ToyPlayer.Hand(false, out Vector3 hand, out Quaternion rotation);
            held.transform.SetPositionAndRotation(hand + rotation * new Vector3(0f, 0f, 0.1f * ToyPlayer.Scale), rotation * Quaternion.Euler(-50f, 0f, 0f));
            held.transform.localScale = Vector3.one * ToyPlayer.Scale;
            bool pressed = Pressed(out _);

            Vector3 way = rotation * Vector3.forward;
            if (!Physics.Raycast(hand, way, out RaycastHit hit, Reach, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
            {
                ghost.SetActive(false);
                return;
            }

            bool free = Spot(kind, hit, way, out Vector3 position, out Quaternion turn);
            ghost.SetActive(true);
            ghost.transform.SetPositionAndRotation(position, turn);
            blueprint.color = free ? fits : blocked;
            if (kind == FortPadKind.Bouncer)
            {
                bool wall = OnWall(turn * Vector3.up);
                ghost.transform.GetChild(0).gameObject.SetActive(!wall);
                ghost.transform.GetChild(1).gameObject.SetActive(wall);
            }

            if (!pressed || !free || Time.time < readyAt)
                return;
            readyAt = Time.time + 0.2f;
            int mine = 0;
            FortPad oldest = null;
            foreach (FortPad pad in pads)
                if (pad != null && pad.Mine)
                {
                    mine++;
                    if (oldest == null)
                        oldest = pad;
                }
            if (mine >= MostPads)
                Remove(oldest);
            ushort id = Fort.NextId();
            Place(true, 0, id, kind, position, turn);
            Placed?.Invoke(id, kind, position, turn);
            ToyPlayer.Vibrate(false, 1f, 0.08f);
            Spend(item);
        }

        private static bool OnWall(Vector3 up) => Mathf.Abs(up.y) < 0.5f;

        /// <summary>Where the pad would go. On a building piece it goes in the middle and turns along with it.</summary>
        private static bool Spot(FortPadKind kind, RaycastHit hit, Vector3 way, out Vector3 position, out Quaternion rotation)
        {
            Vector3 up = hit.normal, forward = Vector3.ProjectOnPlane(way, up);
            if (forward.sqrMagnitude < 0.01f)
                forward = Vector3.ProjectOnPlane(ToyPlayer.Forward, up);
            position = hit.point;

            Component piece = hit.collider.GetComponentInParent<IFortTarget>() as Component;
            Vector3 size = hit.collider.bounds.size;
            float widest = Mathf.Max(size.x, size.y, size.z), tile = 5.12f * Fort.World;
            if (piece != null && !(piece is FortPad) && hit.collider.attachedRigidbody == null && widest > tile * 0.85f && widest < tile * 1.5f)
            {
                position = hit.collider.bounds.center;
                position -= up * Vector3.Dot(position - hit.point, up);
                Vector3 best = forward;
                float most = 0f;
                for (int i = 0; i < 6; i++)
                {
                    Vector3 axis = Vector3.zero;
                    axis[i / 2] = i % 2 == 0 ? 1f : -1f;
                    axis = Vector3.ProjectOnPlane(piece.transform.rotation * axis, up);
                    float near = Vector3.Dot(axis, forward);
                    if (axis.sqrMagnitude < 0.5f || near <= most)
                        continue;
                    most = near;
                    best = axis;
                }
                forward = best;
            }
            if (kind == FortPadKind.Bouncer && OnWall(up))
                forward = Vector3.ProjectOnPlane(Vector3.up, up);
            rotation = Quaternion.LookRotation(forward, up);

            // Only bouncers hold on to walls and ceilings
            if (piece is FortPad || kind != FortPadKind.Bouncer && up.y < 0.6f)
                return false;
            foreach (FortPad pad in pads)
                if (pad != null && (pad.transform.position - position).magnitude < Width(kind, up).x * 0.8f && Vector3.Dot(pad.transform.up, up) > 0.5f)
                    return false;
            return true;
        }

        private static void HoldGrenade(FortItem item, FortGrenadeKind kind)
        {
            if (held == null)
                return;
            ToyPlayer.Hand(false, out Vector3 hand, out Quaternion rotation);
            handVelocity = Vector3.Lerp(handVelocity, (hand - lastHand) / Mathf.Max(Time.deltaTime, 0.001f), 0.4f);
            lastHand = hand;
            held.transform.SetPositionAndRotation(hand + rotation * new Vector3(0f, 0f, 0.05f * ToyPlayer.Scale), rotation);
            held.transform.localScale = Vector3.one * ToyPlayer.Scale;
            bool ready = Time.time >= readyAt;
            if (held.activeSelf != ready)
                held.SetActive(ready);

            if (Pressed(out bool released) && ready)
            {
                armed = true;
                ToyPlayer.Vibrate(false, 0.6f, 0.05f);
            }
            if (!released || !armed)
                return;
            armed = false;
            readyAt = Time.time + 0.5f;

            Vector3 body = ToyPlayer.Velocity;
            // Without a swing it flies like Fortnite throws it, 40 m/s
            Vector3 velocity = (handVelocity - body).magnitude > 1.8f * ToyPlayer.Scale ? Vector3.ClampMagnitude(handVelocity * 1.5f, 26f) : rotation * Vector3.forward * (40f * Speed) + body;
            int mine = 0, oldest = -1;
            for (int i = grenades.Count - 1; i >= 0; i--)
                if (grenades[i].mine)
                {
                    mine++;
                    oldest = i;
                }
            if (mine >= MostGrenades)
                Drop(oldest);
            ushort id = Fort.NextId();
            Vector3 from = held.transform.position;
            Throw(true, 0, id, kind, from, velocity);
            Thrown?.Invoke(id, kind, from, velocity);
            Spend(item);
        }
        #endregion

        #region Pads
        private static void Listen()
        {
            ToyWorld.Tick -= Tick;
            ToyWorld.Tick += Tick;
        }

        private static string File(FortPadKind kind, Vector3 up) =>
            kind == FortPadKind.Bouncer ? OnWall(up) ? "bouncerwall" : "bouncer" : kind == FortPadKind.Directional ? "directional" : kind == FortPadKind.Jump ? "jump" : "launch";

        /// <summary>Half its width, how far its top is from the surface, and half its length, in meters.</summary>
        private static Vector3 Width(FortPadKind kind, Vector3 up) =>
            (kind == FortPadKind.Bouncer ? new Vector3(2.4f, 0.17f, OnWall(up) ? 1.7f : 2.4f) : kind == FortPadKind.Launch ? new Vector3(1.2f, 0.76f, 1.2f) : new Vector3(1.25f, 0.27f, 1.25f)) * Fort.World;

        private static FortPad Find(int owner, ushort id)
        {
            foreach (FortPad pad in pads)
                if (pad != null && pad.Id == id && pad.Owner == owner)
                    return pad;
            return null;
        }

        /// <summary>Another player placed a pad.</summary>
        public static void Place(int owner, ushort id, FortPadKind kind, Vector3 position, Quaternion rotation)
        {
            if (ToyWorld.Exists && Find(owner, id) == null)
                Place(false, owner, id, kind, position, rotation);
        }

        private static void Place(bool mine, int owner, ushort id, FortPadKind kind, Vector3 position, Quaternion rotation)
        {
            Listen();
            Vector3 up = rotation * Vector3.up;
            GameObject made = new GameObject("iiMenu_FortPad");
            made.transform.SetParent(ToyWorld.Root, false);
            made.transform.SetPositionAndRotation(position, rotation);
            FortPad pad = made.AddComponent<FortPad>();
            pad.Mine = mine;
            pad.GuestOwner = owner;
            pad.Id = id;
            pad.Kind = kind;
            pad.visual = Look(made.transform, File(kind, up), false).transform;
            if (kind == FortPadKind.Directional)
                Arrow(made.transform);

            if (Physics.Raycast(position + up * 0.1f, -up, out RaycastHit floor, 0.4f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && floor.collider.GetComponentInParent<FortPad>() == null)
            {
                Transform on = floor.collider.transform;
                pad.anchor = floor.collider;
                pad.hadAnchor = true;
                pad.anchorPosition = on.InverseTransformPoint(position);
                pad.anchorRotation = Quaternion.Inverse(on.rotation) * rotation;
            }

            Vector3 width = Width(kind, up);
            BoxCollider solid = made.AddComponent<BoxCollider>();
            solid.center = Vector3.up * (width.y * 0.5f);
            solid.size = new Vector3(width.x * 2f, width.y, width.z * 2f);
            pads.Add(pad);

            FortAssets.Play($"{Folder}{(kind == FortPadKind.Bouncer ? "bounceplace" : kind == FortPadKind.Launch ? "launchplace" : "jumpplace")}.ogg", position, 0.8f);
            ToyWorld.Light(position, up, Glow(kind), width.x * 3f, 0.4f);
        }

        private static Color Glow(FortPadKind kind) =>
            kind == FortPadKind.Directional ? new Color(1f, 0.5f, 0.1f, 0.8f) : kind == FortPadKind.Jump ? new Color(0.1f, 0.9f, 1f, 0.8f) : new Color(0.2f, 0.45f, 1f, 0.8f);

        public static void Remove(int owner, ushort id)
        {
            FortPad pad = Find(owner, id);
            if (pad != null)
                Remove(pad);
        }

        private static void Remove(FortPad pad)
        {
            pads.Remove(pad);
            if (ToyWorld.Exists)
                ToyWorld.Sparks(pad.transform.position, pad.transform.up, Glow(pad.Kind), 14, 3f, 0.05f);
            bool mine = pad.Mine;
            ushort id = pad.Id;
            Object.Destroy(pad.gameObject);
            if (mine)
                Removed?.Invoke(id);
        }

        /// <summary>Takes away all your pads.</summary>
        public static void RemoveAll()
        {
            for (int i = pads.Count - 1; i >= 0; i--)
                if (pads[i] != null && pads[i].Mine)
                    Remove(pads[i]);
        }

        /// <summary>Takes away the pads and grenades of another player.</summary>
        public static void RemoveFrom(int owner)
        {
            for (int i = pads.Count - 1; i >= 0; i--)
                if (pads[i] != null && !pads[i].Mine && pads[i].GuestOwner == owner)
                    Remove(pads[i]);
            for (int i = grenades.Count - 1; i >= 0; i--)
                if (!grenades[i].mine && grenades[i].owner == owner)
                    Drop(i);
        }

        /// <summary>Only the look and sound of a pad being used.</summary>
        public static void Fire(int owner, ushort id)
        {
            FortPad pad = Find(owner, id);
            if (pad != null)
                Fire(pad);
        }

        internal static void FireAndTell(FortPad pad)
        {
            Fire(pad);
            Fired?.Invoke(pad.Owner, pad.Id);
        }

        private static void Fire(FortPad pad)
        {
            pad.firedAt = Time.time;
            Vector3 position = pad.transform.position, up = pad.transform.up;
            bool second = Random.value > 0.5f;
            FortAssets.Play($"{Folder}{(pad.Kind == FortPadKind.Bouncer ? second ? "bounce1" : "bounce2" : pad.Kind == FortPadKind.Launch ? "launch1" : second ? "jump1" : "jump2")}.ogg", position);
            if (pad.Kind == FortPadKind.Launch)
                FortAssets.Play($"{Folder}launchlayer.ogg", position, 0.8f);
            Color color = Glow(pad.Kind);
            Vector3 width = Width(pad.Kind, up);
            ToyWorld.Light(position + up * width.y, up, color, width.x * 3.5f, 0.5f);
            for (int i = 0; i < 12; i++)
            {
                Vector3 from = position + pad.transform.rotation * new Vector3(Random.Range(-width.x, width.x), width.y, Random.Range(-width.z, width.z));
                ToyWorld.Puff(from, up * Random.Range(2f, 6f), color, Random.Range(0.1f, 0.25f), Random.Range(0.3f, 0.6f));
            }
        }

        /// <summary>The speed something leaves a pad with.</summary>
        public static Vector3 BounceVelocity(FortPadKind kind, Vector3 velocity, Vector3 up, Vector3 forward)
        {
            Vector3 along = velocity - up * Vector3.Dot(velocity, up);
            switch (kind)
            {
                case FortPadKind.Directional:
                    return (forward * Mathf.Cos(35f * Mathf.Deg2Rad) + up * Mathf.Sin(35f * Mathf.Deg2Rad)) * (25f * Speed);
                case FortPadKind.Jump:
                    return up * (21.5f * Speed) + Vector3.ClampMagnitude(along, 8f * Speed);
                case FortPadKind.Launch:
                    return up * (45f * Speed) + Vector3.ClampMagnitude(along, 8f * Speed);
            }
            if (OnWall(up))
                return new Vector3(up.x, 0f, up.z).normalized * (16f * Floaty) + Vector3.up * Mathf.Clamp(velocity.y, 8f * Floaty, 9f * Floaty);
            return Vector3.ClampMagnitude(up * (15f * Floaty) + Vector3.ClampMagnitude(along, 8f * Floaty), (up.y > 0f ? 16f : 18f) * Floaty);
        }

        public static bool Touches(Vector3 local, Vector3 width, float margin) =>
            Mathf.Abs(local.x) < width.x + 0.05f && Mathf.Abs(local.z) < width.z + 0.05f && local.y > -0.1f && local.y < width.y + margin;

        private static readonly Vector3[] touching = new Vector3[6];
        private static float slipUntil, nextBounce, trailUntil, trailAt;
        private static Color trailColor;

        private static void Tick(float delta)
        {
            for (int i = pads.Count - 1; i >= 0; i--)
            {
                if (i >= pads.Count)
                    continue;
                FortPad pad = pads[i];
                if (pad == null)
                {
                    pads.RemoveAt(i);
                    continue;
                }
                if (pad.hadAnchor)
                {
                    if (pad.anchor == null || !pad.anchor.enabled || !pad.anchor.gameObject.activeInHierarchy)
                    {
                        FortAssets.Play($"{Folder}destroy.ogg", pad.transform.position, 0.7f);
                        Remove(pad);
                        continue;
                    }
                    Transform on = pad.anchor.transform;
                    if ((on.TransformPoint(pad.anchorPosition) - pad.transform.position).sqrMagnitude > 0.000001f)
                        pad.transform.SetPositionAndRotation(on.TransformPoint(pad.anchorPosition), on.rotation * pad.anchorRotation);
                }
                float age = Time.time - pad.firedAt;
                if (age < 0.5f && pad.visual != null)
                    pad.visual.localPosition = Vector3.up * (age < 0.35f ? Mathf.Sin(age / 0.35f * Mathf.PI) * 0.12f : 0f);
            }

            if (Time.time < slipUntil)
                References.Player.SetMaximumSlipThisFrame();
            if (Time.time >= nextBounce && Fort.Mode != FortMode.Drive && pads.Count > 0)
                BounceMe(delta);
            MoveGrenades(delta);
            Glide(delta);

            if (Time.time >= trailUntil || Time.time < trailAt)
                return;
            trailAt = Time.time + 0.04f;
            ToyWorld.Puff(References.BodyCollider.bounds.center - ToyPlayer.Velocity * 0.06f, Vector3.zero, trailColor, 0.22f, 0.5f);
        }

        private static void BounceMe(float delta)
        {
            Bounds body = References.BodyCollider.bounds;
            ToyPlayer.Hand(true, out touching[0], out _);
            ToyPlayer.Hand(false, out touching[1], out _);
            touching[2] = ToyPlayer.Finger(true);
            touching[3] = ToyPlayer.Finger(false);
            touching[4] = body.center;
            touching[5] = new Vector3(body.center.x, body.min.y, body.center.z);
            Vector3 velocity = ToyPlayer.Velocity;
            float margin = 0.1f + velocity.magnitude * delta;

            foreach (FortPad pad in pads)
            {
                if (pad == null)
                    continue;
                Vector3 up = pad.transform.up, width = Width(pad.Kind, up);
                Quaternion back = Quaternion.Inverse(pad.transform.rotation);
                bool touches = false;
                for (int i = 0; i < touching.Length && !touches; i++)
                    touches = Touches(back * (touching[i] - pad.transform.position), width, margin);
                if (!touches)
                    continue;
                Vector3 wanted = BounceVelocity(pad.Kind, velocity, up, pad.transform.forward);
                if (Vector3.Dot(velocity, up) > Vector3.Dot(wanted, up) * 0.6f)
                    continue;
                LaunchMe(wanted, Glow(pad.Kind));
                canGlide |= pad.Kind == FortPadKind.Launch;
                FireAndTell(pad);
                return;
            }
        }

        private static void LaunchMe(Vector3 velocity, Color color)
        {
            if (References.Player.isClimbing)
                References.Player.EndClimbing(References.Player.CurrentClimber, false);
            // Hands that hold on to something would stop you right away
            References.Player.SetMaximumSlipThisFrame();
            slipUntil = Time.time + 0.2f;
            nextBounce = Time.time + 0.3f;
            trailUntil = Time.time + 1.2f;
            trailColor = color;
            airSince = Time.time;
            References.Rigidbody.linearVelocity = velocity;
            ToyPlayer.Vibrate(true, 1.5f, 0.15f);
            ToyPlayer.Vibrate(false, 1.5f, 0.15f);
        }
        #endregion

        #region Glider
        private static GameObject glider;
        private static bool canGlide;
        private static float airSince;

        private static void Glide(float delta)
        {
            if (!canGlide)
                return;
            if (Time.time > airSince + 0.5f && (References.Player.IsHandTouching(true) || References.Player.IsHandTouching(false) || References.Player.BodyOnGround))
            {
                canGlide = false;
                Fold();
                return;
            }
            if (!ToyPlayer.Grip(true) || !ToyPlayer.Grip(false) || Fort.Mode == FortMode.Drive || !Fort.TakeGrip("Glider"))
            {
                Fold();
                return;
            }

            ToyPlayer.Hand(true, out Vector3 left, out _);
            ToyPlayer.Hand(false, out Vector3 right, out _);
            Vector3 look = Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up).normalized;
            if (glider == null)
            {
                glider = FortAssets.Spawn("Pads/umbrella.fnm", ToyWorld.Root);
                FortAssets.Play("Pads/glideropen.ogg", ToyPlayer.Head, 0.5f);
            }
            glider.transform.localScale = Vector3.one * (0.8f * ToyPlayer.Scale);
            glider.transform.position = (left + right) * 0.5f;
            if (look != Vector3.zero)
                glider.transform.rotation = Quaternion.LookRotation(look);
            References.Rigidbody.linearVelocity = GlideVelocity(ToyPlayer.Velocity, look, delta);
        }

        /// <summary>The parachute numbers after a launch pad: 5 m/s down, up to 18 m/s forward, 20.48 m/s2 to get there, slowing down with 30 m/s2.</summary>
        public static Vector3 GlideVelocity(Vector3 velocity, Vector3 look, float delta)
        {
            const float push = 9.81f / 28f;
            float down = -5f * Speed;
            Vector3 flat = Vector3.MoveTowards(new Vector3(velocity.x, 0f, velocity.z), look * (18f * Speed), 20.48f * push * delta);
            flat.y = velocity.y < down ? Mathf.MoveTowards(velocity.y, down, (30f * push + 9.81f) * delta) : velocity.y;
            return flat;
        }

        private static void Fold()
        {
            if (glider != null)
                Object.Destroy(glider);
            glider = null;
        }
        #endregion

        #region Grenades
        private sealed class Flying
        {
            public FortGrenadeKind kind;
            public bool mine, stuck;
            public int owner;
            public ushort id;
            public Transform visual, anchor;
            public Vector3 position, velocity, spin, anchorPosition;
            public float age, blowAt, trailAt;
        }

        private static readonly List<Flying> grenades = new List<Flying>();
        private static readonly Color shock = new Color(0.45f, 0.5f, 1f, 0.9f), impulse = new Color(0.55f, 0.9f, 1f, 0.9f);

        /// <summary>Another player threw a grenade. It waits for Explode.</summary>
        public static void Throw(int owner, ushort id, FortGrenadeKind kind, Vector3 position, Vector3 velocity)
        {
            if (ToyWorld.Exists)
                Throw(false, owner, id, kind, position, velocity);
        }

        private static void Throw(bool mine, int owner, ushort id, FortGrenadeKind kind, Vector3 position, Vector3 velocity)
        {
            Listen();
            int guests = 0;
            foreach (Flying other in grenades)
                if (!other.mine && other.owner == owner)
                    guests++;
            if (!mine && guests >= MostGrenades)
                return;
            GameObject visual = FortAssets.Spawn(kind == FortGrenadeKind.Shockwave ? "Pads/shockwave.fnm" : "Pads/impulse.fnm", ToyWorld.Root, GrenadeSize);
            visual.transform.position = position;
            grenades.Add(new Flying { kind = kind, mine = mine, owner = owner, id = id, visual = visual.transform, position = position, velocity = velocity, spin = Random.onUnitSphere * 500f });
            FortAssets.Play("Pads/throw.ogg", position, 0.7f);
        }

        private static void Drop(int index)
        {
            if (grenades[index].visual != null)
                Object.Destroy(grenades[index].visual.gameObject);
            grenades.RemoveAt(index);
        }

        private static void MoveGrenades(float delta)
        {
            for (int i = grenades.Count - 1; i >= 0; i--)
            {
                if (i >= grenades.Count)
                    continue;
                Flying flying = grenades[i];
                Fort.Guest = !flying.mine;
                flying.age += delta;
                if (flying.visual == null || flying.age > 10f)
                {
                    Drop(i);
                    continue;
                }

                if (flying.stuck)
                {
                    if (flying.anchor != null)
                        flying.position = flying.anchor.TransformPoint(flying.anchorPosition);
                    flying.visual.position = flying.position;
                    if (flying.age < flying.blowAt || !flying.mine)
                        continue;
                    FortGrenadeKind kind = flying.kind;
                    ushort id = flying.id;
                    Vector3 at = flying.position;
                    Drop(i);
                    Blow(kind, at, true);
                    Exploded?.Invoke(id, kind, at);
                    continue;
                }

                flying.velocity += Vector3.down * (0.8f * 9.81f * delta);
                Vector3 step = flying.velocity * delta;
                if (Physics.SphereCast(flying.position, 0.04f, step, out RaycastHit hit, step.magnitude, ToyPlayer.MapMask | ToyPlayer.PropMask, QueryTriggerInteraction.Ignore))
                {
                    flying.position = hit.point + hit.normal * 0.04f;
                    flying.stuck = true;
                    flying.blowAt = flying.age + 0.5f;
                    flying.anchor = hit.collider.transform;
                    flying.anchorPosition = flying.anchor.InverseTransformPoint(flying.position);
                    FortAssets.Play("Pads/stick.ogg", flying.position, 0.8f);
                    FortAssets.Play(flying.kind == FortGrenadeKind.Shockwave ? "Pads/shockalarm.ogg" : "Pads/impulsebeep.ogg", flying.position, 0.7f);
                }
                else
                    flying.position += step;
                flying.visual.position = flying.position;
                flying.visual.Rotate(flying.spin * delta);
                if (flying.age < flying.trailAt)
                    continue;
                flying.trailAt = flying.age + 0.02f;
                ToyWorld.Puff(flying.position, Vector3.zero, flying.kind == FortGrenadeKind.Shockwave ? shock : impulse, 0.08f, 0.35f);
            }
            Fort.Guest = false;
        }

        /// <summary>The grenade of another player went off. It throws you around here, and everything else is up to its owner.</summary>
        public static void Explode(int owner, ushort id, FortGrenadeKind kind, Vector3 position)
        {
            int index = grenades.FindIndex(flying => !flying.mine && flying.owner == owner && flying.id == id);
            if (index >= 0)
                Drop(index);
            if (ToyWorld.Exists)
            {
                Listen();
                Blow(kind, position, false);
            }
        }

        /// <summary>Away from the grenade, always a bit up. Zero when it is too far.</summary>
        public static Vector3 BlastVelocity(FortGrenadeKind kind, Vector3 grenade, Vector3 center)
        {
            Vector3 away = center - grenade;
            if (away.magnitude > 5f * Fort.World + 0.25f)
                return Vector3.zero;
            return (away + Vector3.up * (0.5f * Fort.World)).normalized * ((kind == FortGrenadeKind.Shockwave ? 38f : 25f) * Speed);
        }

        private static readonly Collider[] near = new Collider[32];
        private static readonly HashSet<IFortTarget> pushed = new HashSet<IFortTarget>();

        private static void Blow(FortGrenadeKind kind, Vector3 position, bool mine)
        {
            bool big = kind == FortGrenadeKind.Shockwave, second = Random.value > 0.5f;
            Color color = big ? shock : impulse;
            const float radius = 5f * Fort.World;
            FortAssets.Play(big ? second ? "Pads/shock1.ogg" : "Pads/shock2.ogg" : second ? "Pads/impulse1.ogg" : "Pads/impulse2.ogg", position);
            if (big)
                FortAssets.Play("Pads/shockwub.ogg", position, 0.8f);
            ToyWorld.Shake(position, 0.5f, radius * 3f);
            ToyWorld.Puff(position, Vector3.zero, new Color(1f, 1f, 1f, 0.9f), radius * 0.8f, 0.15f);
            ToyWorld.Puff(position, Vector3.zero, color, radius * 1.6f, 0.3f);
            for (int i = 0; i < 28; i++)
            {
                Vector3 way = Random.onUnitSphere;
                ToyWorld.Puff(position + way * 0.2f, way * (radius * 5f), color, Random.Range(0.25f, 0.5f), Random.Range(0.3f, 0.6f));
            }
            ToyWorld.Sparks(position, Vector3.up * 0.3f, color, 20, 9f, 0.04f, 0.6f);
            if (Physics.Raycast(position + Vector3.up * 0.2f, Vector3.down, out RaycastHit floor, 1f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                ToyWorld.Light(floor.point, floor.normal, color, radius * 2.4f, 0.5f);

            if (Fort.Mode != FortMode.Drive)
            {
                Vector3 velocity = BlastVelocity(kind, position, References.BodyCollider.bounds.center);
                if (velocity != Vector3.zero)
                {
                    LaunchMe(velocity, color);
                    FortAssets.Play("Pads/whoosh.ogg", ToyPlayer.Head, 0.7f);
                }
            }
            if (!mine)
                return;

            for (int i = ToyWorld.Targets.Count - 1; i >= 0; i--)
            {
                if (i >= ToyWorld.Targets.Count)
                    continue;
                IToyTarget target = ToyWorld.Targets[i];
                Vector3 push = BlastVelocity(kind, position, target.Center);
                if (push != Vector3.zero)
                    target.Hit(new ToyHit { point = target.Center, push = push, blast = true });
            }

            pushed.Clear();
            int count = Physics.OverlapSphereNonAlloc(position, radius, near, ToyPlayer.MapMask | ToyPlayer.PropMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (near[i].attachedRigidbody == null)
                    continue;
                IFortTarget target = near[i].GetComponentInParent<IFortTarget>();
                if (target == null || target is IToyTarget || !pushed.Add(target))
                    continue;
                Vector3 center = near[i].bounds.center;
                target.Hit(new FortHit { point = center, push = BlastVelocity(kind, position, near[i].ClosestPoint(position)), blast = true, from = Fort.Me, weapon = big ? "Shockwave Grenade" : "Impulse Grenade" });
            }
        }
        #endregion
    }
}
