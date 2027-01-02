/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortHealth.cs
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
using iiMenu.Libraries.Audio;
using iiMenu.Patches.Netcode;
using Photon.Pun;
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Fortnite
{
    /// <summary>Health, shield, heals and dying of the Fortnite mods, and what they do to the tag game.</summary>
    public static class FortHealth
    {
        public const float Most = 100f, RespawnTime = 5f;
        private const float TagTime = 4.5f, SplashSpeed = 40f * Fort.World, SplashGravity = 9.81f * 0.8f * Fort.World, SplashReach = 5f * Fort.World, SplashHeal = 20f, SlurpTotal = 75f, SlurpStep = 2f, SlurpEvery = 0.5f;

        private sealed class Heal
        {
            public string id;
            public float seconds, health, shield, healthCap = Most, shieldCap = Most, height;
            public bool drink = true, slurp, splash, doneSound = true;
            public FortItemDef def;
        }

        private sealed class Splash
        {
            public int owner;
            public Vector3 position, velocity;
            public float age;
            public GameObject model;
        }

        private sealed class Drone
        {
            public Transform model;
            public Vector3 body;
            public float age, nextBits;
        }

        private static readonly Heal[] heals =
        {
            Make(new Heal { id = "small_shield", seconds = 2f, shield = 25f, shieldCap = 50f, height = 0.38f }, "Small Shield Potion", FortRarity.Uncommon, 6, 1.5f),
            Make(new Heal { id = "shield", seconds = 5f, shield = 50f, height = 0.39f }, "Shield Potion", FortRarity.Rare, 3, 1.2f),
            Make(new Heal { id = "bandage", seconds = 3.5f, health = 15f, healthCap = 75f, height = 0.45f, drink = false, doneSound = false }, "Bandage", FortRarity.Common, 15, 1.5f),
            Make(new Heal { id = "medkit", seconds = 10f, health = 100f, height = 0.35f, drink = false, doneSound = false }, "Med Kit", FortRarity.Uncommon, 3, 1f),
            Make(new Heal { id = "slurp", seconds = 2f, slurp = true, height = 0.5f }, "Slurp Juice", FortRarity.Epic, 3, 0.5f),
            Make(new Heal { id = "chug_jug", seconds = 15f, health = 100f, shield = 100f, height = 0.58f }, "Chug Jug", FortRarity.Legendary, 1, 0.15f),
            Make(new Heal { id = "chug_splash", splash = true, height = 0.22f, drink = false }, "Chug Splash", FortRarity.Rare, 6, 0.6f)
        };

        /// <summary>How far the heal in the hand is, 0 to 1. 0 when nothing is being used.</summary>
        public static float Using { get; private set; }
        public static FortItemDef UsingItem => Using > 0f ? inUse.def : null;
        /// <summary>Seconds until you are back. 0 when alive or when respawning is off.</summary>
        public static float RespawnIn => Fort.Alive || RespawnMode == 2 ? 0f : Mathf.Max(0f, respawnAt - Time.time);
        /// <summary>What is left in the slurp juice you drank.</summary>
        public static float SlurpLeft { get; private set; }

        /// <summary>0 comes back where you died, 1 somewhere near, 2 not at all.</summary>
        public static int RespawnMode;
        public static bool FallDamage;

        /// <summary>You died: where, who did it (0 for nobody), and if you want to be tagged for it.</summary>
        public static event Action<Vector3, int, bool> Eliminated;
        /// <summary>You threw a chug splash: id, from, velocity.</summary>
        public static event Action<ushort, Vector3, Vector3> SplashThrown;

        private static readonly List<Splash> splashes = new List<Splash>();
        private static readonly List<Drone> drones = new List<Drone>();
        private static readonly Vector3[] arc = new Vector3[25];
        private static AudioSource useSpeaker, heartSpeaker;
        private static LineRenderer ring;
        private static GameObject model;
        private static Heal inUse;
        private static float respawnAt, nextSlurp, fell, tagUntil;
        private static int countdown;
        private static bool on, spent;

        private static Heal Make(Heal heal, string name, FortRarity rarity, int stack, float weight)
        {
            heal.def = new FortItemDef
            {
                id = heal.id,
                name = name,
                icon = $"Health/{heal.id}.png",
                kind = FortItemKind.Heal,
                rarity = rarity,
                stack = stack,
                weight = weight,
                model = parent => Model(heal, parent),
                equip = _ => Equip(heal),
                hold = item => Hold(heal, item),
                unequip = _ => PutAway()
            };
            return heal;
        }

        private static GameObject Model(Heal heal, Transform parent)
        {
            GameObject holder = new GameObject(heal.id);
            holder.transform.SetParent(parent, false);
            FortAssets.Spawn($"Health/{heal.id}.fnm", holder.transform).transform.localPosition = Vector3.down * (heal.height * 0.5f * Fort.World);
            return holder;
        }

        #region On and off
        public static void Enable()
        {
            Fort.Set("Health", true);
            on = true;
            foreach (Heal heal in heals)
                Fort.Add(heal.def);
            Fort.HurtMeHandler = Hurt;
            Fort.MyHealth = Most;
            Fort.MyShield = SlurpLeft = fell = 0f;
            Fort.Alive = true;
            FortAssets.Warm("Health/shield_hit.ogg", "Health/shield_break.ogg", "Health/hurt.ogg", "Health/eliminated.ogg", "Health/beam_out.ogg", "Health/drone.fnm");
        }

        public static void Disable()
        {
            on = false;
            StopTagging();
            PutAway();
            for (int i = 0; i < Fort.Slots.Length; i++)
                if (Fort.Slots[i]?.def.kind == FortItemKind.Heal)
                    Fort.Slots[i] = null;
            foreach (Heal heal in heals)
                Fort.Items.Remove(heal.id);
            Fort.HurtMeHandler = null;
            Fort.MyHealth = Most;
            Fort.MyShield = SlurpLeft = 0f;
            Fort.Alive = true;
            foreach (Splash splash in splashes)
                Object.Destroy(splash.model);
            splashes.Clear();
            foreach (Drone drone in drones)
                if (drone.model != null)
                    Object.Destroy(drone.model.gameObject);
            drones.Clear();
            if (useSpeaker != null)
                Object.Destroy(useSpeaker.gameObject);
            if (heartSpeaker != null)
                Object.Destroy(heartSpeaker.gameObject);
            if (ring != null)
                Object.Destroy(ring.gameObject);
            Fort.Set("Health", false);
        }

        public static void Update()
        {
            Fort.Tick();
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;

            Fall();
            Slurp();
            Heartbeat();
            MoveSplashes();
            MoveDrones();
            if (tagUntil > 0f && (Time.time > tagUntil || Manager.GetIndex("Tag Self")?.enabled != true))
                StopTagging();
            if (Fort.Alive || RespawnMode == 2)
                return;

            int left = Mathf.CeilToInt(RespawnIn);
            if (left <= 0)
                Respawn();
            else if (left != countdown)
            {
                countdown = left;
                ToyWorld.Say(ToyPlayer.Head + ToyPlayer.Forward * (0.8f * ToyPlayer.Scale), $"Back in {left}", Color.white, 0.5f * ToyPlayer.Scale);
            }
        }
        #endregion

        #region Damage and dying
        public static void HurtTest()
        {
            if (on)
                Fort.HurtMe(new FortHit { damage = 30f, point = ToyPlayer.Head, weapon = "Test" });
            else
                ToyPlayer.Error("Turn on Fortnite Health first.");
        }

        private static void Hurt(FortHit hit) => Hurt(hit, false);

        private static void Hurt(FortHit hit, bool skipShield)
        {
            if (!Fort.Alive || !(hit.damage > 0f) || !ToyPlayer.Ready || !ToyWorld.Exists)
                return;

            float blocked = skipShield ? 0f : Mathf.Min(Fort.MyShield, hit.damage);
            Fort.MyShield -= blocked;
            Fort.MyHealth = Mathf.Max(0f, Fort.MyHealth - (hit.damage - blocked));
            if (blocked > 0f)
                FortAssets.Play(Fort.MyShield <= 0f ? "Health/shield_break.ogg" : "Health/shield_hit.ogg", ToyPlayer.Head, 1f, 1f);
            if (hit.damage > blocked)
                FortAssets.Play(skipShield ? "Health/fall.ogg" : "Health/hurt.ogg", ToyPlayer.Head, 1f, 1f);
            ToyPlayer.Vibrate(true, 1f, 0.12f);
            ToyPlayer.Vibrate(false, 1f, 0.12f);
            Show();
            if (Fort.MyHealth < 0.5f)
                Die(hit.from);
        }

        private static void Show()
        {
            ToyPlayer.Hand(true, out Vector3 hand, out _);
            ToyWorld.Say(hand + Vector3.up * (0.15f * ToyPlayer.Scale), $"{Mathf.CeilToInt(Fort.MyHealth)} + {Mathf.CeilToInt(Fort.MyShield)}",
                Fort.MyShield > 0f ? new Color32(90, 190, 255, 255) : new Color32(120, 235, 110, 255), 0.35f * ToyPlayer.Scale);
        }

        private static void Die(int killer)
        {
            Vector3 body = ToyPlayer.Head + Vector3.down * (0.25f * ToyPlayer.Scale);
            Fort.Alive = false;
            Fort.MyHealth = Fort.MyShield = SlurpLeft = 0f;
            respawnAt = Time.time + RespawnTime;
            countdown = 0;
            PutAway();
            if (Fort.Mode == FortMode.Build || Fort.Mode == FortMode.Edit)
                Fort.Mode = FortMode.Combat;

            // Without chests there is no way to find anything again, so you keep it
            if (Fort.Chests)
                Fort.TellDropped(body, Fort.Empty());
            ShowElimination(body);
            bool tag = InInfection && !Fort.IsTagged(References.LocalRig);
            Eliminated?.Invoke(body, killer, tag);
            Fort.TellDied();
            if (tag)
                TagMe();
        }

        public static void Respawn()
        {
            if (!on || Fort.Alive || !ToyPlayer.Ready)
                return;
            StopTagging();
            Fort.MyHealth = Most;
            Fort.Alive = true;
            fell = 0f;
            if (RespawnMode == 1 && FindPlace(out Vector3 place))
                ToyPlayer.Carry(place, Vector3.zero);
            FortAssets.Play("Health/slurp_done.ogg", ToyPlayer.Head, 0.6f, 1f);
            Show();
        }

        private static bool FindPlace(out Vector3 place)
        {
            float scale = ToyPlayer.Scale;
            Vector3 head = ToyPlayer.Head;
            for (int i = 0; i < 16; i++)
            {
                Vector3 way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                Vector3 above = head + (way * Random.Range(6f, 15f) + Vector3.up * 2f) * scale;
                if (Physics.Linecast(head, above, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) ||
                    !Physics.Raycast(above, Vector3.down, out RaycastHit floor, 12f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) || floor.normal.y < 0.7f)
                    continue;
                place = floor.point + Vector3.up * (0.7f * scale);
                if (!Physics.CheckSphere(place, 0.35f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                    return true;
            }
            place = default;
            return false;
        }

        private static readonly float[] fallHeights = { 13f, 15.36f, 19.2f, 23.04f }, fallDamages = { 10f, 20f, 50f, 100f };

        /// <summary>Damage of a fall in Fortnite meters.</summary>
        public static float DamageOf(float meters)
        {
            if (meters < fallHeights[0])
                return 0f;
            for (int i = 1; i < fallHeights.Length; i++)
                if (meters < fallHeights[i])
                    return Mathf.Lerp(fallDamages[i - 1], fallDamages[i], (meters - fallHeights[i - 1]) / (fallHeights[i] - fallHeights[i - 1]));
            return fallDamages[fallDamages.Length - 1];
        }

        private static void Fall()
        {
            float before = fell, scale = ToyPlayer.Scale;
            fell = ToyPlayer.Velocity.y;
            if (!FallDamage || !Fort.Alive || Fort.Mode == FortMode.Drive || before > -5f || fell < before * 0.5f ||
                !Physics.CheckSphere(ToyPlayer.Head + Vector3.down * (0.4f * scale), 0.8f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                return;
            float damage = DamageOf(before * before / (2f * Mathf.Max(1f, -Physics.gravity.y)) / (Fort.World * scale));
            Hurt(new FortHit { damage = damage, point = ToyPlayer.Head, weapon = "Fall" }, true);
        }

        private static void Heartbeat()
        {
            bool low = Fort.Alive && Fort.MyHealth <= 25f;
            if (heartSpeaker == null)
            {
                if (!low)
                    return;
                AudioSource made = heartSpeaker = ToyWorld.Speaker("Heartbeat", ToyWorld.Root);
                made.loop = true;
                made.spatialBlend = 0f;
                FortAssets.Sound("Health/heartbeat.ogg", clip =>
                {
                    if (made != null)
                        made.clip = clip;
                });
            }
            heartSpeaker.volume = 0.5f * ToyWorld.Volume;
            if (low && heartSpeaker.clip != null && !heartSpeaker.isPlaying)
                heartSpeaker.Play();
            else if (!low && heartSpeaker.isPlaying)
                heartSpeaker.Stop();
        }
        #endregion

        #region Tag game
        /// <summary>True in the modes where the tagged chase the others. Prop hunt has its own rules and is left alone.</summary>
        public static bool InInfection => PhotonNetwork.InRoom && ManagerRegistry.GorillaGameManager is GorillaTagManager manager && manager.GameType() != GorillaGameModes.GameModeType.PropHunt;

        /// <summary>If your own touch must not tag this player. Dead ones let themselves be tagged, that is how dying tags them.</summary>
        public static bool BlocksTouch(VRRig rig)
        {
            NetPlayer player = rig != null ? rig.creator : null;
            if (player == null || !(Fort.Health || Fort.Networked) || !InInfection || !ManagerRegistry.GorillaGameManager.LocalIsTagged(NetworkSystem.Instance.LocalPlayer))
                return false;
            Fort.Players.TryGetValue(player.ActorNumber, out FortPlayer other);
            return other == null ? Fort.Health : other.alive && (Fort.Health || other.healthOn);
        }

        /// <summary>If you, as master client, turn down a tag on yourself by someone with the networking on.</summary>
        public static bool RefusesTag(NetPlayer tagged, NetPlayer tagging) =>
            Fort.Health && Fort.Alive && tagged != null && tagging != null && tagged.IsLocal && InInfection && Fort.Players.ContainsKey(tagging.ActorNumber);

        private static void TagMe()
        {
            if (Manager.GetIndex("Tag Self")?.enabled != false)
                return;
            tagUntil = Time.time + TagTime;
            ToyPlayer.TurnOn("Tag Self");
        }

        private static void StopTagging()
        {
            if (tagUntil <= 0f)
                return;
            tagUntil = 0f;
            if (Manager.GetIndex("Tag Self")?.enabled != true)
                return;
            ToyPlayer.TurnOff("Tag Self");
            ViewSerialization.OverrideSerialization = null;
        }
        #endregion

        #region Heals
        /// <summary>Gives a full stack, for when there are no chests.</summary>
        public static void Get(string id)
        {
            if (!on || Fort.Chests)
            {
                ToyPlayer.Error(on ? "Chests are on, so heals come from those." : "Turn on Fortnite Health first.");
                return;
            }
            if (!Fort.Alive)
                return;
            FortItemDef def = Fort.Items[id];
            if (!Fort.Give(new FortItem { def = def, count = def.stack }))
                ToyPlayer.Error("There is no room for more.");
            if (Fort.Held == null)
                Fort.Select(Array.FindIndex(Fort.Slots, slot => slot?.def == def) + 1);
        }

        private static void Equip(Heal heal)
        {
            PutAway();
            model = Model(heal, ToyWorld.Root);
            spent = true;
            if (heal.splash)
                FortAssets.Warm("Health/chug_splash_throw.ogg", "Health/chug_splash_burst.ogg");
            else
                FortAssets.Warm($"Health/{heal.id}_use.ogg");
            if (heal.doneSound && !heal.splash)
                FortAssets.Warm($"Health/{heal.id}_done.ogg");
        }

        private static void PutAway()
        {
            Stop(true);
            if (model != null)
                Object.Destroy(model);
            model = null;
        }

        private static void Stop(bool quiet)
        {
            Using = 0f;
            if (inUse != null)
                Fort.UseText = null;
            inUse = null;
            if (quiet && useSpeaker != null)
                useSpeaker.Stop();
            if (ring != null)
                ring.enabled = false;
        }

        private static void Hold(Heal heal, FortItem item)
        {
            if (model == null || !ToyWorld.Exists)
                return;

            float scale = ToyPlayer.Scale;
            ToyPlayer.Hand(false, out Vector3 hand, out Quaternion rotation);
            Vector3 mouth = ToyPlayer.Head + (ToyPlayer.Forward * 0.08f - ToyPlayer.Camera.up * 0.06f) * scale;
            bool wants = ToyPlayer.Trigger(false) || heal.drink && (hand - mouth).sqrMagnitude < 0.0484f * scale * scale;

            if (!wants)
            {
                spent = false;
                if (inUse != null)
                    Stop(true);
            }
            else if (!spent)
            {
                if (heal.splash)
                {
                    spent = true;
                    Throw(item, hand, rotation * Vector3.forward);
                    return;
                }
                if (inUse == null && !Start(heal))
                    ToyWorld.Say(hand + Vector3.up * (0.15f * scale), heal.shieldCap < Most ? "No more than 50 shield" : heal.healthCap < Most ? "No more than 75 health" : "Already full", Color.white, 0.35f * scale);
                if (inUse != null)
                {
                    Fort.UseProgress = Using = Mathf.Min(1f, Using + Time.deltaTime / heal.seconds);
                    useSpeaker.transform.position = hand;
                    ShowRing(hand + Vector3.up * (0.13f * scale), scale);
                    if (Using >= 1f)
                        Finish(heal, item, hand);
                }
            }

            Quaternion turn = inUse == null ? rotation : heal.drink
                ? Quaternion.FromToRotation(rotation * Vector3.up, mouth - hand) * rotation
                : rotation * Quaternion.Euler(Mathf.Sin(Time.time * 9f) * 8f, 0f, 0f);
            if (model == null)
                return;
            model.transform.SetPositionAndRotation(hand + rotation * Vector3.forward * (0.04f * scale), turn);
            model.transform.localScale = Vector3.one * scale;
        }

        private static bool Start(Heal heal)
        {
            bool useful = heal.slurp ? Fort.MyHealth < Most || Fort.MyShield < Most
                : heal.health > 0f && Fort.MyHealth < heal.healthCap || heal.shield > 0f && Fort.MyShield < heal.shieldCap;
            if (!useful)
            {
                spent = true;
                return false;
            }

            inUse = heal;
            Fort.UseText = heal.def.name;
            if (useSpeaker == null)
            {
                useSpeaker = ToyWorld.Speaker("Heal", ToyWorld.Root);
                SharedSounds.Share(useSpeaker, Fort.Shared);
            }
            FortAssets.Sound($"Health/{heal.id}_use.ogg", clip =>
            {
                if (inUse != heal || useSpeaker == null)
                    return;
                useSpeaker.clip = clip;
                useSpeaker.volume = ToyWorld.Volume;
                useSpeaker.time = Mathf.Min(Using * heal.seconds, clip.length * 0.9f);
                useSpeaker.Play();
            });
            return true;
        }

        private static void Finish(Heal heal, FortItem item, Vector3 hand)
        {
            spent = true;
            Stop(false);
            if (heal.slurp)
            {
                SlurpLeft += SlurpTotal;
                nextSlurp = Time.time;
            }
            Fort.MyHealth = Mathf.Max(Fort.MyHealth, Mathf.Min(heal.healthCap, Fort.MyHealth + heal.health));
            Fort.MyShield = Mathf.Max(Fort.MyShield, Mathf.Min(heal.shieldCap, Fort.MyShield + heal.shield));
            if (heal.doneSound)
                FortAssets.Play($"Health/{heal.id}_done.ogg", hand, 1f, 1f);
            ToyPlayer.Vibrate(false, 0.6f, 0.1f);
            Show();
            Fort.Use(item);
        }

        /// <summary>Health first, and what is left of it goes to the shield.</summary>
        private static void HealEither(float amount)
        {
            float health = Mathf.Min(amount, Most - Fort.MyHealth);
            Fort.MyHealth += health;
            Fort.MyShield = Mathf.Min(Most, Fort.MyShield + amount - health);
        }

        private static void Slurp()
        {
            if (SlurpLeft <= 0f || !Fort.Alive || Time.time < nextSlurp)
                return;
            nextSlurp = Time.time + SlurpEvery;
            float step = Mathf.Min(SlurpStep, SlurpLeft);
            SlurpLeft -= step;
            HealEither(step);
        }

        private static void ShowRing(Vector3 middle, float scale)
        {
            if (ring == null)
            {
                ring = new GameObject("Heal Ring").AddComponent<LineRenderer>();
                ring.transform.SetParent(ToyWorld.Root, false);
                Material material = new Material(ToyPlayer.SpriteShader);
                OwnedAssets.Track(ring.gameObject, material);
                ring.sharedMaterial = material;
                ring.positionCount = arc.Length;
                ring.startColor = ring.endColor = new Color32(120, 235, 255, 255);
                ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Transform camera = ToyPlayer.Camera;
            for (int i = 0; i < arc.Length; i++)
            {
                float angle = Using * i / (arc.Length - 1f) * Mathf.PI * 2f;
                arc[i] = middle + (camera.right * Mathf.Sin(angle) + camera.up * Mathf.Cos(angle)) * (0.04f * scale);
            }
            ring.SetPositions(arc);
            ring.startWidth = ring.endWidth = 0.009f * scale;
            ring.enabled = true;
        }
        #endregion

        #region Chug splash
        private static void Throw(FortItem item, Vector3 from, Vector3 way)
        {
            ushort id = Fort.NextId();
            Vector3 velocity = way * SplashSpeed + ToyPlayer.Velocity;
            ThrowSplash(Fort.Me, from, velocity);
            SplashThrown?.Invoke(id, from, velocity);
            Fort.Use(item);
        }

        /// <summary>Everyone works out the flight alone, and heals only themselves when it bursts near them.</summary>
        public static void ThrowSplash(int owner, Vector3 from, Vector3 velocity)
        {
            if (!on || !ToyWorld.Exists || splashes.Count >= 24)
                return;
            splashes.Add(new Splash { owner = owner, position = from, velocity = velocity, model = Model(heals[heals.Length - 1], ToyWorld.Root) });
            FortAssets.Play("Health/chug_splash_throw.ogg", from, 1f, 1f);
        }

        public static void RemoveFrom(int owner)
        {
            for (int i = splashes.Count - 1; i >= 0; i--)
                if (splashes[i].owner == owner)
                {
                    Object.Destroy(splashes[i].model);
                    splashes.RemoveAt(i);
                }
        }

        private static void MoveSplashes()
        {
            for (int i = splashes.Count - 1; i >= 0; i--)
            {
                Splash splash = splashes[i];
                splash.age += Time.deltaTime;
                splash.velocity += Vector3.down * (SplashGravity * Time.deltaTime);
                Vector3 step = splash.velocity * Time.deltaTime;
                bool burst = Physics.Raycast(splash.position, step, out RaycastHit hit, step.magnitude, ToyPlayer.MapMask | ToyPlayer.PropMask, QueryTriggerInteraction.Ignore);
                splash.position = burst ? hit.point : splash.position + step;
                if (!burst && splash.age > 0.1f)
                    foreach ((VRRig rig, string _) in ToyPlayer.Others())
                        burst |= (rig.transform.position - splash.position).sqrMagnitude < 0.16f;
                if (!burst && splash.age < 8f)
                {
                    splash.model.transform.SetPositionAndRotation(splash.position, Quaternion.Euler(splash.age * 500f, splash.age * 160f, 0f));
                    continue;
                }

                Object.Destroy(splash.model);
                splashes.RemoveAt(i);
                Fort.Guest = splash.owner != Fort.Me;
                if (burst)
                    Burst(splash.position);
                Fort.Guest = false;
            }
        }

        private static void Burst(Vector3 position)
        {
            FortAssets.Play("Health/chug_splash_burst.ogg", position, 1f, 1f);
            Color blue = new Color32(70, 200, 255, 220), pink = new Color32(235, 70, 190, 255);
            for (int i = 0; i < 14; i++)
                ToyWorld.Puff(position, Random.insideUnitSphere * (SplashReach * 2f), blue, SplashReach * 0.4f, Random.Range(0.4f, 0.8f));
            ToyWorld.Sparks(position, Vector3.up * 0.7f, blue, 14, 4f, 0.04f, 0.7f);
            ToyWorld.Sparks(position, Vector3.up * 0.7f, pink, 8, 4f, 0.04f, 0.7f);
            if (!Fort.Alive || Vector3.Distance(position, ToyPlayer.Head) > SplashReach)
                return;
            HealEither(SplashHeal);
            Show();
        }
        #endregion

        #region Elimination
        /// <summary>The drone that beams someone away.</summary>
        public static void ShowElimination(Vector3 body)
        {
            if (!on || !ToyWorld.Exists || drones.Count >= 8)
                return;
            Transform drone = FortAssets.Spawn("Health/drone.fnm", ToyWorld.Root).transform;
            drone.localScale = Vector3.zero;
            drones.Add(new Drone { model = drone, body = body });
            FortAssets.Play("Health/eliminated.ogg", body, 1f, 1f);
            FortAssets.Play("Health/beam_out.ogg", body, 0.8f, 1f);
            ToyWorld.Trace(body + Vector3.up * 1.1f, body + Vector3.down * 0.4f, new Color32(60, 170, 255, 150), 0.35f, 2.2f);
        }

        private static void MoveDrones()
        {
            for (int i = drones.Count - 1; i >= 0; i--)
            {
                Drone drone = drones[i];
                drone.age += Time.deltaTime;
                if (drone.age > 3f)
                {
                    Object.Destroy(drone.model.gameObject);
                    drones.RemoveAt(i);
                    continue;
                }
                float away = Mathf.Max(0f, drone.age - 2.2f);
                drone.model.position = drone.body + Vector3.up * (1.2f + Mathf.Sin(drone.age * 5f) * 0.03f + away * away * 6f);
                drone.model.rotation = Quaternion.Euler(0f, drone.age * 40f, 0f);
                drone.model.localScale = Vector3.one * (Fort.World * Mathf.Clamp01(Mathf.Min(drone.age * 5f, (3f - drone.age) * 3f)));
                if (drone.age > 2f || drone.age < drone.nextBits)
                    continue;
                drone.nextBits = drone.age + 0.06f;
                ToyWorld.Sparks(drone.body + Random.insideUnitSphere * 0.25f, Vector3.up * 1.5f, new Color32(70, 180, 255, 255), 3, 1.6f, 0.045f, 0.7f);
            }
        }
        #endregion
    }
}
