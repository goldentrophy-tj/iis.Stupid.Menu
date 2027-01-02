/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortGuns.cs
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
using iiMenu.Modules.Classes.Training;
using iiMenu.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules.Classes.Fortnite
{
    /// <summary>The guns of Fortnite in your right hand.</summary>
    public static class FortGuns
    {
        private sealed class Kind
        {
            public FortGun gun;
            public FortRarity rarity;
            public int index;
            public FortItemDef def;
        }

        private static readonly Dictionary<string, Kind> kinds = new Dictionary<string, Kind>();
        private static readonly float[] Chance = { 1f, 0.8f, 0.5f, 0.2f, 0.08f };
        private static readonly Color32[] Colors = { new Color32(178, 184, 190, 255), new Color32(96, 200, 60, 255), new Color32(60, 150, 255, 255), new Color32(190, 90, 255, 255), new Color32(255, 165, 50, 255) };
        private static readonly Color32 Shielded = new Color32(80, 180, 255, 255), Critical = new Color32(255, 220, 40, 255), Tracer = new Color32(255, 225, 150, 220);

        public static string[] Names => FortGun.All.Select(gun => gun.name).ToArray();
        public static string[] Rarities => Enum.GetNames(typeof(FortRarity));
        public static int Choice, RarityChoice = (int)FortRarity.Rare;

        private static Dictionary<string, Kind> Kinds
        {
            get
            {
                if (kinds.Count > 0)
                    return kinds;
                foreach (FortGun gun in FortGun.All)
                    for (int i = 0; i < gun.Rarities; i++)
                    {
                        FortRarity rarity = gun.Rarity(i);
                        bool rare = gun.magazine == 0 || gun.flight == FortFlight.Rocket || gun.flight == FortFlight.Grenade;
                        kinds[gun.Item(rarity)] = new Kind
                        {
                            gun = gun,
                            rarity = rarity,
                            index = i,
                            def = new FortItemDef
                            {
                                id = gun.Item(rarity), name = gun.name, icon = $"Guns/{gun.File(rarity)}.png", kind = FortItemKind.Gun, rarity = rarity, ammo = gun.ammo,
                                magazine = gun.magazine, weight = Chance[(int)rarity] * (rare ? 0.3f : 1f),
                                model = parent => FortGunLook.Make(gun, rarity, parent).gameObject,
                                equip = Equip, hold = Hold, unequip = PutAway
                            }
                        };
                    }
                return kinds;
            }
        }

        #region Mod
        public static void Enable()
        {
            Fort.Set("Guns", true);
            foreach (Kind kind in Kinds.Values)
                Fort.Add(kind.def);
            FortAssets.Warm("Guns/hit.ogg", "Guns/hit_head.ogg", "Guns/hit_shield.ogg", "Guns/empty.ogg");
            if (!Fort.Chests && !Fort.Slots.Any(IsGun))
                GiveChosen();
        }

        public static void Update() => Fort.Tick();

        public static void Disable()
        {
            PutAway(null);
            for (int i = 0; i < Fort.Slots.Length; i++)
                if (IsGun(Fort.Slots[i]))
                    Fort.Slots[i] = null;
            foreach (string id in Kinds.Keys)
                Fort.Items.Remove(id);
            for (int i = flights.Count - 1; i >= 0; i--)
                if (flights[i].mine)
                    End(i);
            Fort.Set("Guns", false);
        }

        private static bool IsGun(FortItem item) => item != null && item.def.kind == FortItemKind.Gun;

        /// <summary>Hands you the chosen gun. With full slots it takes the place of the one you hold.</summary>
        public static void GiveChosen()
        {
            if (!Fort.Guns)
            {
                ToyPlayer.Error("Turn on Fortnite Guns first.");
                return;
            }
            FortGun gun = FortGun.All[Mathf.Clamp(Choice, 0, FortGun.All.Length - 1)];
            FortItemDef def = Kinds[gun.Item(gun.Rarity(gun.Index((FortRarity)RarityChoice)))].def;
            int slot = Array.IndexOf(Fort.Slots, null);
            if (slot < 0)
                slot = Mathf.Max(Fort.Selected, 1) - 1;
            Fort.Slots[slot] = new FortItem { def = def, loaded = def.magazine };
            Fort.Select(slot + 1);
        }
        #endregion

        #region In the hand
        private static FortItem held;
        private static Kind kind;
        private static FortGunLook look;
        private static Transform barrelEnd;
        private static TextMeshPro counter;
        private static int counted, rounds, inserted, stage;
        private static float kick, heat, nextShot, warm, hot, hotAt, lockedUntil, reloadAt, reloadFor;
        private static bool triggerHeld, reloadHeld, twoHands, reloading, looping;
        private static Vector3 lastHand;
        private static float handSpeed;

        /// <summary>The gun in your hand, for whoever shows it to others. Null when there is none.</summary>
        public static Transform Shown => look != null ? look.transform : null;

        /// <summary>If the left hand steadies it.</summary>
        public static bool TwoHands => twoHands;

        private static string Sound(string what) => $"Guns/{kind.gun.id}_{what}.ogg";

        // The hand cannon has no reload sounds of its own, and the submachine gun takes one of another gun
        private static void ReloadSound(string what)
        {
            string id = kind.gun.id == "deagle" ? "pistol" : kind.gun.id == "smg" && what == "in" ? "burst" : kind.gun.id;
            FortAssets.Play($"Guns/{id}_{what}.ogg", look.transform.position, 0.8f);
        }

        private static void Equip(FortItem item)
        {
            PutAway(null);
            held = item;
            kind = Kinds[item.def.id];
            look = FortGunLook.Make(kind.gun, kind.rarity, ToyWorld.Root);
            if (kind.gun.lens != Vector3.zero)
                BuildScope(kind.gun.Lens(kind.rarity));

            Fort.Muzzle = barrelEnd = new GameObject("Muzzle").transform;
            barrelEnd.SetParent(look.Model, false);
            barrelEnd.position = look.Muzzle;

            GameObject holder = new GameObject("Ammo");
            holder.transform.SetParent(look.Model, false);
            holder.transform.localPosition = new Vector3(-0.09f, kind.gun.Muzzle(kind.rarity).y, 0.06f);
            counter = holder.AddComponent<TextMeshPro>();
            counter.rectTransform.sizeDelta = new Vector2(0.3f, 0.06f);
            counter.alignment = TextAlignmentOptions.Center;
            counter.fontSize = 0.34f;
            counter.color = Colors[(int)kind.rarity];
            counted = int.MinValue;

            kick = heat = warm = hot = 0f;
            rounds = 0;
            nextShot = Time.time + 0.35f;
            triggerHeld = reloadHeld = true;
            ToyPlayer.Hand(false, out lastHand, out _);
            ToyWorld.Say(lastHand + Vector3.up * (0.2f * ToyPlayer.Scale), $"{kind.rarity} {kind.gun.name}", Colors[(int)kind.rarity], 0.4f);

            if (kind.gun.loops)
                FortAssets.Warm(Sound("loop"), Sound("stop"));
            else
                FortAssets.Warm(Sound("fire"));
            if (kind.gun.flight == FortFlight.Rocket || kind.gun.flight == FortFlight.Grenade)
                FortAssets.Warm(Sound("boom"));
        }

        private static void PutAway(FortItem item)
        {
            if (look != null)
                Object.Destroy(look.gameObject);
            if (Fort.Muzzle == barrelEnd)
                Fort.Muzzle = null;
            barrelEnd = null;
            look = null;
            counter = null;
            held = null;
            reloading = twoHands = looping = false;
            RemoveScope();
        }

        private static void Hold(FortItem item)
        {
            if (held != item || look == null)
                Equip(item);
            FortGun gun = kind.gun;
            float delta = Mathf.Max(Time.deltaTime, 0.001f), scale = ToyPlayer.Scale;
            ToyPlayer.Hand(false, out Vector3 hand, out Quaternion rotation);
            handSpeed = Mathf.Lerp(handSpeed, ((hand - lastHand) / delta - ToyPlayer.Velocity).magnitude, 0.2f);
            lastHand = hand;

            Vector3 muzzle = gun.Muzzle(kind.rarity) * FortGunLook.Size, fore = Fore(muzzle) * scale;
            ToyPlayer.Hand(true, out Vector3 left, out _);
            twoHands = muzzle.z > 0.28f && ToyPlayer.Grip(true) && (twoHands || Vector3.Distance(left, hand + rotation * fore) < 0.16f * scale) && Fort.TakeGrip("Gun");
            if (twoHands)
                rotation = Steady(fore, hand, rotation, left, scale);

            kick = Mathf.Lerp(kick, 0f, 1f - Mathf.Exp(-14f * delta));
            float dip = reloading ? Mathf.Sin(Mathf.PI * Mathf.Clamp01((Time.time - reloadAt) / reloadFor)) * 14f : 0f;
            look.transform.localScale = Vector3.one * scale;
            look.transform.SetPositionAndRotation(hand - rotation * Vector3.forward * (kick * 0.022f * scale), rotation * Quaternion.Euler(-dip - kick * 5f, 0f, 0f));

            bool trigger = ToyPlayer.Trigger(false), reload = ToyPlayer.Primary(true), pressed = trigger && !triggerHeld;
            bool wantsReload = reload && !reloadHeld;
            triggerHeld = trigger;
            reloadHeld = reload;

            if (gun.magazine > 0)
                Reload(item, wantsReload, pressed);
            Shoot(item, trigger, pressed, delta, scale);
            look.loaded = item.loaded > 0 || gun.magazine == 0;

            int number = gun.magazine > 0 ? item.loaded : Mathf.RoundToInt(hot);
            if (number != counted)
            {
                counted = number;
                ToyPlayer.StyleText(counter, gun.magazine > 0 ? $"{number} / {gun.magazine}" : $"{number}%");
            }
            RenderScope(scale);
        }

        private static Vector3 Fore(Vector3 muzzle) => new Vector3(0f, muzzle.y - 0.03f, muzzle.z * 0.55f);

        private static Quaternion Steady(Vector3 fore, Vector3 hand, Quaternion rotation, Vector3 left, float scale) =>
            Vector3.Dot(left - hand, rotation * Vector3.forward) > 0.05f * scale ? Quaternion.FromToRotation(rotation * fore, left - hand) * rotation : rotation;

        private static bool Aiming(float scale)
        {
            Vector3 lens = kind.gun.Lens(kind.rarity), sight = look.Model.TransformPoint(lens != Vector3.zero ? lens : new Vector3(0f, kind.gun.Muzzle(kind.rarity).y + 0.05f, 0.05f));
            Vector3 toSight = sight - ToyPlayer.Camera.position;
            return toSight.magnitude < 0.6f * scale && Vector3.Dot(toSight.normalized, look.transform.forward) > 0.96f;
        }
        #endregion

        #region Reload
        private static void Reload(FortItem item, bool wanted, bool pressed)
        {
            FortGun gun = kind.gun;
            if (!reloading)
            {
                if (item.loaded >= gun.magazine || rounds > 0 || !wanted && (item.loaded > 0 || Time.time < nextShot && !pressed))
                    return;
                if (!Fort.FreeAmmo && Fort.Ammo[(int)gun.ammo] <= 0)
                {
                    if (wanted || pressed)
                        FortAssets.Play("Guns/empty.ogg", look.transform.position, 0.7f);
                    return;
                }
                reloading = true;
                reloadAt = Time.time;
                stage = inserted = 0;
                reloadFor = gun.reload[kind.index] * (gun.shells ? (gun.magazine - item.loaded) / (float)gun.magazine : 1f);
                look.Reload(reloadFor);
                if (gun.id != "tac")
                    ReloadSound("out");
                Reloaded?.Invoke(item.def.id, reloadFor);
                return;
            }

            float passed = Time.time - reloadAt;
            if (gun.shells)
            {
                float each = gun.reload[kind.index] / gun.magazine;
                if (pressed && item.loaded > 0)
                {
                    StopReload();
                    return;
                }
                if (passed < each * (inserted + 1))
                    return;
                inserted++;
                if (Fort.TakeAmmo(gun.ammo, 1) > 0)
                {
                    item.loaded++;
                    ReloadSound("in");
                    ToyPlayer.Vibrate(false, 0.4f, 0.03f);
                }
                if (item.loaded < gun.magazine && (Fort.FreeAmmo || Fort.Ammo[(int)gun.ammo] > 0))
                    return;
                StopReload();
                look.Pump();
                ReloadSound("end");
                return;
            }

            float part = passed / reloadFor;
            if (stage == 0 && part > 0.5f)
            {
                stage = 1;
                ReloadSound("in");
                ToyPlayer.Vibrate(false, 0.5f, 0.04f);
            }
            if (stage == 1 && part > 0.78f)
            {
                stage = 2;
                ReloadSound("end");
            }
            if (part < 1f)
                return;
            item.loaded += Fort.TakeAmmo(gun.ammo, gun.magazine - item.loaded);
            StopReload();
        }

        private static void StopReload()
        {
            reloading = false;
            look.StopReload();
            nextShot = Mathf.Max(nextShot, Time.time + 0.1f);
            Fort.AddAmmo(kind.gun.ammo, 0);
        }
        #endregion

        #region Shooting
        /// <summary>The spin up of the minigun in seconds, and how it heats up.</summary>
        private const float SpinUp = 0.625f, HeatShot = 1.45f, HeatLoss = 40f, HeatWait = 0.4f, Overheated = 2.5f;

        private static void Shoot(FortItem item, bool trigger, bool pressed, float delta, float scale)
        {
            FortGun gun = kind.gun;
            bool minigun = gun.magazine == 0, ready = !reloading && Fort.CanAttack;
            heat = gun.Cool(heat, kind.index, delta);
            if (minigun)
            {
                if (Time.time > hotAt + HeatWait)
                    hot = Mathf.Max(0f, hot - HeatLoss * delta);
                bool spinning = trigger && ready && Time.time > lockedUntil;
                if (spinning && warm <= 0f)
                    FortAssets.Play(Sound("spin"), look.transform.position, 0.7f);
                warm = Mathf.Clamp01(warm + (spinning ? delta / SpinUp : -delta));
                look.spin = warm;
                ready &= spinning && warm >= 1f;
                if (spinning && pressed && !Fort.FreeAmmo && Fort.Ammo[(int)gun.ammo] <= 0)
                    FortAssets.Play("Guns/empty.ogg", look.transform.position, 0.7f);
            }

            bool has = minigun ? Fort.FreeAmmo || Fort.Ammo[(int)gun.ammo] > 0 : item.loaded > 0, firing = ready && has && (trigger || rounds > 0);
            if (gun.loops && firing != looping)
            {
                looping = firing;
                look.Loop(firing);
                if (!firing)
                    FortAssets.Play(Sound("stop"), look.transform.position);
            }
            if (!firing)
            {
                rounds = 0;
                return;
            }
            if (Time.time < nextShot)
                return;

            if (rounds <= 0)
                rounds = gun.burst;
            rounds--;
            float wait = rounds > 0 ? 1f / gun.burstRate : 1f / gun.rate - (gun.burst - 1) / Mathf.Max(gun.burstRate, 1f);
            nextShot = Mathf.Max(nextShot + wait, Time.time + wait - delta);

            if (minigun)
            {
                Fort.TakeAmmo(gun.ammo, 1);
                hot += HeatShot;
                hotAt = Time.time;
                if (hot >= 100f)
                {
                    lockedUntil = Time.time + Overheated;
                    hot = 100f;
                    warm = 0f;
                }
            }
            else
            {
                item.loaded--;
                Fort.AddAmmo(gun.ammo, 0);
                if (item.loaded <= 0)
                    rounds = 0;
            }

            float cone = gun.Cone(heat, kind.index, Aiming(scale), handSpeed < 0.35f * scale && ToyPlayer.Velocity.magnitude < 0.5f * scale);
            heat = gun.Heat(heat, kind.index);

            Transform barrel = look.transform;
            Vector3 muzzle = look.Muzzle, way = barrel.forward;
            // The barrel can be through a wall, so the shot starts at the hand
            Vector3 start = muzzle - way * Vector3.Dot(muzzle - barrel.position, way);
            if (gun.pellets == 1)
                way = Bend(way, barrel.up, Random.insideUnitCircle * (cone * 0.5f));

            ShowShot(kind, look, muzzle, way, true);
            if (gun.flight == FortFlight.Bullet)
            {
                Trace(kind, start, muzzle, way, barrel.up, cone, true);
                Fired?.Invoke(item.def.id, muzzle, way);
            }
            else
            {
                ushort id = Fort.NextId();
                Vector3 velocity = way * (Speed(gun.flight) * Fort.World);
                Vector3 from = Physics.Raycast(start, way, Vector3.Distance(start, muzzle), ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ? start : muzzle;
                Send(Fort.Me, id, kind, from, velocity, true);
                Launched?.Invoke(id, item.def.id, from, velocity);
            }

            kick = Mathf.Min(kick + gun.recoil * (twoHands ? 0.18f : 0.3f), 4f);
            ToyPlayer.Vibrate(false, Mathf.Clamp(0.4f + gun.recoil * 0.12f, 0.4f, 2f), 0.05f);
        }

        private static Vector3 Bend(Vector3 way, Vector3 up, Vector2 degrees) => Quaternion.LookRotation(way, up) * Quaternion.Euler(-degrees.x, degrees.y, 0f) * Vector3.forward;

        private static void ShowShot(Kind kind, FortGunLook look, Vector3 muzzle, Vector3 way, bool mine)
        {
            float scale = ToyPlayer.Scale, size = kind.gun.pellets > 1 || kind.gun.flight != FortFlight.Bullet ? 0.22f : 0.13f;
            ToyWorld.Puff(muzzle + way * (0.03f * scale), Vector3.zero, new Color(1f, 0.8f, 0.4f, 0.95f), size * scale, 0.05f);
            ToyWorld.Puff(muzzle + way * (0.08f * scale), way * (0.6f * scale), new Color(1f, 0.6f, 0.25f, 0.8f), size * 0.6f * scale, 0.06f);
            ToyWorld.Puff(muzzle, way * (0.4f * scale) + Vector3.up * 0.15f, new Color(0.8f, 0.8f, 0.8f, 0.2f), size * 0.7f * scale, 0.4f);
            if (look != null)
            {
                look.Shoot();
                if (kind.gun.flight == FortFlight.Bullet)
                    ToyWorld.Sparks(look.transform.position + look.transform.rotation * new Vector3(0.03f, 0.06f, 0.1f) * scale, look.transform.right, new Color(0.85f, 0.62f, 0.25f), 1, 1.4f * scale, 0.014f * scale);
            }
            if (!kind.gun.loops || !mine && look == null)
                FortAssets.Play($"Guns/{kind.gun.id}_{(kind.gun.loops ? "stop" : "fire")}.ogg", muzzle, 1f, Random.Range(0.97f, 1.03f));
        }

        /// <summary>If your own bullets can hit you.</summary>
        public static bool FriendlyFire;

        private static bool AtMe(Vector3 muzzle, Vector3 way, float before, ref float reach, ref bool head)
        {
            VRRig me = Core.References.LocalRig;
            if (!FriendlyFire || me == null || me.headMesh == null)
                return false;
            float at = FortGun.Self(muzzle, way, me.headMesh.transform.position, me.scaleFactor, out bool skull);
            if (at < 0f || before + at >= reach)
                return false;
            reach = before + at;
            head = skull;
            return true;
        }

        private static readonly VRRig[] rigs = new VRRig[10];
        private static readonly Collider[] things = new Collider[10];
        private static readonly FortHit[] rigHits = new FortHit[10], thingHits = new FortHit[10];

        private static void Trace(Kind kind, Vector3 start, Vector3 muzzle, Vector3 way, Vector3 up, float cone, bool mine, int owner = 0)
        {
            FortGun gun = kind.gun;
            int rigCount = 0, thingCount = 0;
            for (int i = 0; i < gun.pellets; i++)
            {
                Vector3 line = gun.pellets == 1 ? way : Bend(way, up, FortGun.Pattern[i] * cone);
                float reach = gun.Reach * Fort.World;
                bool touched = Physics.Raycast(start, line, out RaycastHit hit, reach, ToyPlayer.MapMask | ToyPlayer.PropMask, QueryTriggerInteraction.Ignore);
                if (touched)
                    reach = hit.distance;
                TestDummy dummy = touched ? hit.collider.GetComponentInParent<TestDummy>() : null;

                VRRig rig = FindRig(start, line, 0f, ref reach, out bool head);
                if (rig == null && dummy != null)
                    rig = dummy.Rig;
                if (mine && AtMe(muzzle, line, Vector3.Distance(start, muzzle), ref reach, ref head))
                    rig = Core.References.LocalRig;
                Vector3 end = start + line * reach;
                ToyWorld.Trace(muzzle, end, Tracer, gun.pellets > 1 ? 0.006f : 0.01f, 0.07f);
                if (rig == null && !touched)
                    continue;
                ToyWorld.Sparks(end, rig != null ? -line : hit.normal, rig != null ? new Color(1f, 1f, 1f) : new Color(1f, 0.8f, 0.45f), gun.pellets > 1 ? 1 : 4, 2f);
                if (rig == null && dummy == null && hit.collider.gameObject.layer != ToyPlayer.PropLayer)
                    ToyWorld.Mark(end, hit.normal, 0.05f);
                if (!mine && !GunGore.On)
                    continue;

                float left = gun.Falloff(reach / Fort.World), damage = gun.damage[kind.index] * left;
                FortHit one = new FortHit { damage = damage * (head ? gun.head : 1f), structure = gun.structure[kind.index] * left, point = end, push = line * (damage * 0.05f), head = head, weapon = kind.def.id };
                if (rig != null)
                    Add(rigs, rigHits, ref rigCount, rig, one);
                else
                    Add(things, thingHits, ref thingCount, hit.collider, one);
            }

            float most = gun.cap != null ? gun.cap[kind.index] : float.MaxValue;
            for (int i = 0; i < rigCount; i++)
            {
                rigHits[i].damage = Mathf.Min(rigHits[i].damage, most);
                if (mine)
                    HitRig(rigs[i], rigHits[i]);
                else if (!Owns(owner, rigs[i]))
                    GunGore.Hit(rigs[i], rigHits[i]);
                rigs[i] = null;
            }
            for (int i = 0; i < thingCount; i++)
            {
                if (mine && Fort.HitCollider(things[i], thingHits[i]))
                    FortAssets.Play("Guns/hit.ogg", ToyPlayer.Head, 0.35f);
                if (!mine || Fort.CanAttack)
                    GunGore.Hit(things[i], thingHits[i]);
                things[i] = null;
            }
        }

        private static void Add<T>(T[] all, FortHit[] hits, ref int count, T target, FortHit hit) where T : Object
        {
            for (int i = 0; i < count; i++)
                if (all[i] == target)
                {
                    hits[i].damage += hit.damage;
                    hits[i].structure += hit.structure;
                    hits[i].push += hit.push;
                    hits[i].head |= hit.head;
                    return;
                }
            all[count] = target;
            hits[count++] = hit;
        }

        private static bool Owns(int owner, VRRig rig) => rig.creator != null && rig.creator.ActorNumber == owner;

        private static FortPlayer Info(VRRig rig) => rig.creator != null && Fort.Players.TryGetValue(rig.creator.ActorNumber, out FortPlayer player) ? player : null;

        /// <summary>The first other gorilla along the ray that is closer than reach.</summary>
        private static VRRig FindRig(Vector3 from, Vector3 way, float wider, ref float reach, out bool head)
        {
            VRRig found = null;
            head = false;
            foreach (VRRig rig in Players.SeenRigs)
            {
                if (rig == null || rig.IsLocal() || rig.headMesh == null)
                    continue;
                Vector3 skull = rig.headMesh.transform.position;
                float size = rig.scaleFactor;
                Vector3 toRig = skull - from;
                float along = Mathf.Clamp(Vector3.Dot(toRig, way), 0f, reach);
                if ((toRig - way * along).sqrMagnitude > size * size + wider || Info(rig) is FortPlayer player && player.healthOn && !player.alive)
                    continue;

                float body = FortGun.Capsule(from, way, skull + Vector3.down * (0.24f * size), skull + Vector3.down * (0.48f * size), 0.19f * size + wider);
                float top = FortGun.Capsule(from, way, skull + Vector3.up * (0.04f * size), skull + Vector3.up * (0.04f * size), 0.17f * size + wider);
                bool isHead = top >= 0f && (body < 0f || top <= body);
                float at = isHead ? top : body;
                if (at < 0f || at >= reach)
                    continue;
                reach = at;
                found = rig;
                head = isHead;
            }
            return found;
        }

        private static void HitRig(VRRig rig, FortHit hit, bool toy = true)
        {
            if (!Fort.CanAttack)
                return;
            if (rig.IsLocal())
            {
                hit.from = Fort.Me;
                Fort.HurtMe(hit);
                return;
            }
            bool shield = Info(rig) is FortPlayer player && player.shield > 0f;
            Fort.HitPlayer(rig, hit);
            HitMarks.Hit(hit.point, hit.damage);
            // The number comes from here already
            HitMarks.Skip = true;
            try
            {
                if (toy && TestDummy.Of(rig) is TestDummy dummy)
                    dummy.Hit(new ToyHit { point = hit.point, push = hit.push, damage = hit.damage, blast = hit.blast });
            }
            finally { HitMarks.Skip = false; }
            ToyWorld.Say(rig.headMesh.transform.position + Vector3.up * (0.35f * rig.scaleFactor) + Random.insideUnitSphere * 0.12f, Mathf.RoundToInt(hit.damage).ToString(), hit.head ? Critical : shield ? Shielded : (Color32)Color.white, hit.head ? 1.2f : 1f);
            FortAssets.Play(hit.head ? "Guns/hit_head.ogg" : shield ? "Guns/hit_shield.ogg" : "Guns/hit.ogg", ToyPlayer.Head, 0.6f);
            GunGore.Hit(rig, hit);
        }
        #endregion

        #region Things that fly
        private const int MostFlights = 32;
        /// <summary>Real Fortnite meters.</summary>
        private const float BlastRadius = 5.12f;

        private sealed class Flight
        {
            public int owner;
            public ushort id;
            public Kind kind;
            public GameObject look;
            public AudioSource sound;
            public Vector3 position, velocity;
            public float age, smokeAt;
            public bool mine, landed;
        }

        private static readonly List<Flight> flights = new List<Flight>();
        private static bool listening;

        private static float Speed(FortFlight flight) => flight == FortFlight.Sniper ? 450f : flight == FortFlight.Rocket ? 21.5f : 45f;
        private static float Fall(FortFlight flight) => flight == FortFlight.Sniper ? 0.12f : flight == FortFlight.Rocket ? 0f : 0.4f;
        private static float Life(FortFlight flight) => flight == FortFlight.Sniper ? 3f : flight == FortFlight.Rocket ? 15f : 2.75f;

        private static void Send(int owner, ushort id, Kind kind, Vector3 from, Vector3 velocity, bool mine)
        {
            if (!listening)
            {
                listening = true;
                ToyWorld.Tick += Move;
            }
            if (flights.Count >= MostFlights)
                End(Mathf.Max(0, flights.FindIndex(flight => !flight.mine)));

            Flight made = new Flight { owner = owner, id = id, kind = kind, position = from, velocity = velocity, mine = mine };
            if (kind.gun.flight == FortFlight.Rocket)
            {
                made.look = FortAssets.Spawn("Guns/rocket_shot.fnm", ToyWorld.Root);
                AudioSource source = made.sound = ToyWorld.Speaker("Rocket", made.look.transform);
                source.loop = true;
                FortAssets.Sound("Guns/rocket_air.ogg", clip =>
                {
                    if (source == null)
                        return;
                    source.clip = clip;
                    source.volume = ToyWorld.Volume;
                    source.Play();
                    iiMenu.Libraries.Audio.SharedSounds.Share(source, mine ? Fort.Shared : null);
                });
            }
            else if (kind.gun.flight == FortFlight.Grenade)
                made.look = new ToyMesh().Tube(new Vector3(0f, 0f, -0.05f), new Vector3(0f, 0f, 0.03f), 0.035f, 0.035f, new Color32(66, 78, 52, 255)).Ball(new Vector3(0f, 0f, 0.03f), Vector3.one * 0.035f, new Color32(212, 160, 60, 255)).Make("Grenade", ToyWorld.Root);
            if (made.look != null)
                made.look.transform.SetPositionAndRotation(from, Quaternion.LookRotation(velocity));
            flights.Add(made);
        }

        private static void End(int index)
        {
            if (flights[index].look != null)
                Object.Destroy(flights[index].look);
            flights.RemoveAt(index);
        }

        private static void Move(float delta)
        {
            for (int i = flights.Count - 1; i >= 0; i--)
            {
                // Losing the target of an explosion can clear the list
                if (i >= flights.Count)
                    continue;
                Flight flight = flights[i];
                Fort.Guest = !flight.mine;
                FortFlight type = flight.kind.gun.flight;
                flight.age += delta;
                if (flight.landed || flight.age > Life(type))
                {
                    if (flight.mine && type != FortFlight.Sniper)
                        Boom(flight);
                    // Others wait a moment for the owner to say where it went off
                    else if (flight.age > Life(type) + 1f || type == FortFlight.Sniper)
                        End(i);
                    continue;
                }

                if (type == FortFlight.Rocket)
                    flight.velocity = flight.velocity.normalized * (Mathf.Lerp(21.5f, 28f, flight.age) * Fort.World);
                flight.velocity += Physics.gravity * (Fall(type) * Fort.World * delta);
                Step(flight, type, delta);
            }
            Fort.Guest = false;
        }

        private static void Step(Flight flight, FortFlight type, float delta)
        {
            Vector3 before = flight.position, way = flight.velocity.normalized;
            float reach = flight.velocity.magnitude * delta;
            bool touched = Physics.Raycast(before, way, out RaycastHit hit, reach, ToyPlayer.MapMask | ToyPlayer.PropMask, QueryTriggerInteraction.Ignore);
            if (touched)
                reach = hit.distance;
            VRRig rig = FindRig(before, way, type == FortFlight.Sniper ? 0f : 0.04f, ref reach, out bool head);
            TestDummy dummy = touched && rig == null ? hit.collider.GetComponentInParent<TestDummy>() : null;
            if (dummy != null)
                rig = dummy.Rig;
            if (flight.mine && AtMe(before, way, 0f, ref reach, ref head))
                rig = Core.References.LocalRig;
            flight.position = before + way * reach;

            if (type == FortFlight.Sniper)
            {
                ToyWorld.Trace(before, flight.position, Tracer, 0.014f, 0.12f);
                if (rig == null && !touched)
                    return;
                flight.landed = true;
                flight.age = Life(type);
                ToyWorld.Sparks(flight.position, rig != null ? -way : hit.normal, new Color(1f, 0.85f, 0.5f), 8, 3f);
                if (!flight.mine && !GunGore.On)
                    return;
                FortGun gun = flight.kind.gun;
                FortHit shot = new FortHit { damage = gun.damage[flight.kind.index] * (head ? gun.head : 1f), structure = gun.structure[flight.kind.index], point = flight.position, push = way * 5f, head = head, weapon = flight.kind.def.id };
                if (!flight.mine)
                {
                    if (rig == null)
                        GunGore.Hit(hit.collider, shot);
                    else if (!Owns(flight.owner, rig))
                        GunGore.Hit(rig, shot);
                    return;
                }
                if (rig != null)
                    HitRig(rig, shot);
                else
                {
                    if (Fort.HitCollider(hit.collider, shot))
                        FortAssets.Play("Guns/hit.ogg", ToyPlayer.Head, 0.35f);
                    if (Fort.CanAttack)
                        GunGore.Hit(hit.collider, shot);
                }
                return;
            }

            if (flight.look != null)
                flight.look.transform.SetPositionAndRotation(flight.position, type == FortFlight.Rocket ? Quaternion.LookRotation(way) : Quaternion.LookRotation(way) * Quaternion.Euler(flight.age * 500f, 0f, 0f));
            if (flight.age > flight.smokeAt)
            {
                flight.smokeAt = flight.age + 0.03f;
                ToyWorld.Puff(flight.position - way * 0.1f, Vector3.zero, new Color(0.85f, 0.85f, 0.85f, 0.35f), type == FortFlight.Rocket ? 0.16f : 0.05f, 0.6f);
            }

            if (type == FortFlight.Rocket || rig != null)
            {
                if (rig == null && !touched)
                    return;
                flight.landed = true;
                flight.position -= way * 0.05f;
                if (!flight.mine)
                {
                    flight.age = Life(type);
                    if (flight.look != null)
                        flight.look.SetActive(false);
                }
                return;
            }
            if (!touched)
                return;
            flight.position = hit.point + hit.normal * 0.03f;
            if (flight.velocity.magnitude > 1f)
                FortAssets.Play("Guns/gl_bounce.ogg", flight.position, 0.6f);
            flight.velocity = Vector3.Reflect(flight.velocity, hit.normal) * 0.45f;
        }

        private static readonly Collider[] near = new Collider[96];
        private static readonly HashSet<object> blasted = new HashSet<object>();

        private static void Boom(Flight flight)
        {
            Vector3 point = flight.position;
            Kind kind = flight.kind;
            int index = flights.IndexOf(flight);
            End(index);
            ShowBoom(kind, point);
            Exploded?.Invoke(flight.id, point);

            float radius = BlastRadius * Fort.World, damage = kind.gun.damage[kind.index];
            FortHit Hit(Vector3 at)
            {
                Vector3 away = at - point;
                return new FortHit { damage = damage * Blast(away.magnitude / radius), structure = kind.gun.structure[kind.index], point = at, push = (away.normalized + Vector3.up * 0.4f) * (11f * Fort.World * Blast(away.magnitude / radius)), blast = true, weapon = kind.def.id };
            }
            bool Open(Vector3 at) => !Physics.Linecast(point, at, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);

            foreach (VRRig rig in Players.SeenRigs)
            {
                if (rig == null || rig.IsLocal() || rig.headMesh == null || Info(rig) is FortPlayer player && player.healthOn && !player.alive)
                    continue;
                Vector3 chest = rig.headMesh.transform.position + Vector3.down * (0.2f * rig.scaleFactor);
                if ((chest - point).magnitude < radius && Open(chest))
                    HitRig(rig, Hit(chest), false);
            }
            Vector3 me = ToyPlayer.Head + Vector3.down * (0.2f * ToyPlayer.Scale);
            if ((me - point).magnitude < radius && Open(me))
            {
                FortHit own = Hit(me);
                own.from = Fort.Me;
                Fort.HurtMe(own);
                ToyPlayer.Push(own.push);
            }

            blasted.Clear();
            int count = Physics.OverlapSphereNonAlloc(point, radius, near, ToyPlayer.MapMask | ToyPlayer.PropMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (near[i] == null)
                    continue;
                object target = near[i].GetComponentInParent<IFortTarget>() ?? (object)ToyWorld.TargetOf(near[i]);
                if (target != null && blasted.Add(target))
                    Fort.HitCollider(near[i], Hit(near[i].bounds.ClosestPoint(point)));
                object body = target == null && Fort.CanAttack ? GunGore.BodyOf(near[i]) : null;
                if (body != null && Open(near[i].bounds.center) && blasted.Add(body))
                    GunGore.Hit(near[i], Hit(near[i].bounds.center));
            }
            blasted.Clear();
        }

        /// <summary>Full in the inner half, down to 40 percent at the edge.</summary>
        private static float Blast(float part) => Mathf.Lerp(1f, 0.4f, (part - 0.5f) * 2f);

        private static void ShowBoom(Kind kind, Vector3 point)
        {
            // The flames bring the sound of the toy weapons along, and this has its own
            float volume = ToyWorld.Volume;
            ToyWorld.Volume = 0f;
            ToyWorld.Explode(point, BlastRadius * Fort.World, 0f, guest: true);
            ToyWorld.Volume = volume;
            FortAssets.Play($"Guns/{kind.gun.id}_boom.ogg", point);
        }
        #endregion

        #region Scope
        private static RenderTexture scopeTexture;
        private static Camera scopeCamera;
        private static Material scopeMaterial;
        private static float scopeAt;

        private static void BuildScope(Vector3 lens)
        {
            scopeTexture = new RenderTexture(384, 384, 24);
            scopeCamera = ToyPlayer.MakeCamera("iiMenu_FortScope", ToyWorld.Root, scopeTexture);
            scopeCamera.fieldOfView = 7.5f;
            scopeMaterial = new Material(ToyPlayer.UnlitShader) { color = Color.white, mainTexture = scopeTexture };
            scopeMaterial.SetFloat("_Cull", 0f);

            const int sides = 24;
            const float radius = 0.036f;
            Vector3[] points = new Vector3[sides + 1];
            Vector2[] uvs = new Vector2[sides + 1];
            int[] triangles = new int[sides * 3];
            uvs[0] = Vector2.one * 0.5f;
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                Vector2 way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                points[i + 1] = way * radius;
                uvs[i + 1] = Vector2.one * 0.5f + way * 0.5f;
                triangles[i * 3 + 1] = (i + 1) % sides + 1;
                triangles[i * 3 + 2] = i + 1;
            }
            Mesh mesh = new Mesh { vertices = points, uv = uvs, triangles = triangles };
            MeshRenderer glass = ToyKit.Quad("Lens", look.Model, scopeMaterial);
            glass.GetComponent<MeshFilter>().sharedMesh = mesh;
            glass.transform.localPosition = lens;
            OwnedAssets.Track(glass.gameObject, mesh);

            Color32 line = new Color32(20, 20, 20, 255);
            Vector3 front = new Vector3(0f, 0f, -0.0008f);
            new ToyMesh().Box(front, new Vector3(radius * 2f, 0.0005f, 0.0001f), line).Box(front, new Vector3(0.0005f, radius * 2f, 0.0001f), line)
                .Box(front * 1.4f, new Vector3(0.0012f, 0.0012f, 0.0001f), new Color32(255, 40, 30, 255), glow: true).Make("Cross", look.Model).transform.localPosition = lens;
        }

        private static void RenderScope(float scale)
        {
            if (scopeCamera == null || Time.unscaledTime < scopeAt)
                return;
            Vector3 toLens = look.Model.TransformPoint(kind.gun.Lens(kind.rarity)) - ToyPlayer.Camera.position;
            if (toLens.magnitude > 0.7f * scale || Vector3.Dot(toLens.normalized, look.transform.forward) < 0.6f)
                return;
            scopeAt = Time.unscaledTime + 1f / 45f;
            scopeCamera.transform.SetPositionAndRotation(look.Muzzle, look.transform.rotation);
            scopeCamera.Render();
        }

        private static void RemoveScope()
        {
            ToyPlayer.RemoveCamera(scopeCamera);
            scopeCamera = null;
            if (scopeTexture != null)
            {
                scopeTexture.Release();
                Object.Destroy(scopeTexture);
            }
            if (scopeMaterial != null)
                Object.Destroy(scopeMaterial);
            scopeTexture = null;
            scopeMaterial = null;
        }
        #endregion

        #region Others
        /// <summary>You shot a gun that hits right away: item, muzzle and direction.</summary>
        public static event Action<string, Vector3, Vector3> Fired;
        /// <summary>You shot something that flies: id, item, position and velocity.</summary>
        public static event Action<ushort, string, Vector3, Vector3> Launched;
        /// <summary>Your rocket or grenade went off: id and position.</summary>
        public static event Action<ushort, Vector3> Exploded;
        /// <summary>You started to reload: item and seconds.</summary>
        public static event Action<string, float> Reloaded;

        private static readonly Dictionary<int, FortGunLook> looks = new Dictionary<int, FortGunLook>();

        /// <summary>Puts a gun in the hand of someone else. Null as item takes it away.</summary>
        public static Transform Show(int owner, string item, Transform hand)
        {
            if (looks.TryGetValue(owner, out FortGunLook old) && old != null)
                Object.Destroy(old.gameObject);
            looks.Remove(owner);
            if (item == null || !Kinds.TryGetValue(item, out Kind kind))
                return null;
            return (looks[owner] = FortGunLook.Make(kind.gun, kind.rarity, hand)).transform;
        }

        /// <summary>Holds the gun of someone else like they do. Call it every frame, without a hand it is hidden.</summary>
        public static void Follow(int owner, bool shown, Vector3 hand, Quaternion rotation, bool twoHands, Vector3 left, float scale)
        {
            if (!looks.TryGetValue(owner, out FortGunLook look) || look == null)
                return;
            if (look.gameObject.activeSelf != shown)
                look.gameObject.SetActive(shown);
            if (!shown)
                return;
            if (twoHands)
                rotation = Steady(Fore(look.transform.InverseTransformPoint(look.Muzzle)) * scale, hand, rotation, left, scale);
            look.transform.localScale = Vector3.one * scale;
            look.transform.SetPositionAndRotation(hand, rotation);
        }

        private static string[] ids;
        /// <summary>Every gun in every rarity, in the same order for everyone.</summary>
        public static string[] Ids => ids ?? (ids = Kinds.Keys.ToArray());

        /// <summary>What a gun can do, for checking what others say they did. The index is its place in the lists of numbers.</summary>
        public static FortGun GunOf(string item, out int index)
        {
            Kind kind = item != null && Kinds.TryGetValue(item, out Kind found) ? found : null;
            index = kind == null ? 0 : kind.index;
            return kind?.gun;
        }

        public static void Fire(int owner, string item, Vector3 muzzle, Vector3 way)
        {
            if (!ToyWorld.Exists || way == Vector3.zero || !Kinds.TryGetValue(item, out Kind kind) || kind.gun.flight != FortFlight.Bullet)
                return;
            looks.TryGetValue(owner, out FortGunLook look);
            ShowShot(kind, look, muzzle, way, false);
            if (kind.gun.loops && look != null)
            {
                look.spin = 1f;
                look.Loop(true);
                look.loopUntil = Time.time + 0.2f;
            }
            Trace(kind, muzzle, muzzle, way, Vector3.up, kind.gun.spread[kind.index], false, owner);
        }

        public static void Launch(int owner, ushort id, string item, Vector3 from, Vector3 velocity)
        {
            if (!ToyWorld.Exists || velocity == Vector3.zero || !Kinds.TryGetValue(item, out Kind kind) || kind.gun.flight == FortFlight.Bullet)
                return;
            looks.TryGetValue(owner, out FortGunLook look);
            ShowShot(kind, look, from, velocity.normalized, false);
            Send(owner, id, kind, from, velocity, false);
        }

        public static void Explode(int owner, ushort id, Vector3 point)
        {
            int index = flights.FindIndex(flight => flight.owner == owner && flight.id == id && !flight.mine);
            if (index < 0 || !ToyWorld.Exists)
                return;
            Kind kind = flights[index].kind;
            End(index);
            ShowBoom(kind, point);
        }

        public static void Reload(int owner, float seconds)
        {
            if (looks.TryGetValue(owner, out FortGunLook look) && look != null)
                look.Reload(Mathf.Clamp(seconds, 0.1f, 10f));
        }

        public static void RemoveFrom(int owner)
        {
            Show(owner, null, null);
            for (int i = flights.Count - 1; i >= 0; i--)
                if (flights[i].owner == owner && !flights[i].mine)
                    End(i);
        }
        #endregion
    }
}
