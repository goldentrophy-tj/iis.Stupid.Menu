/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortChests.cs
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

using iiMenu.Modules.Classes.Making;
using iiMenu.Modules.Classes.Toys;
using GorillaNetworking;
using GorillaTagScripts.Subscription.AlarmClocks;
using iiMenu.Extensions;
using Photon.Pun;
using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Fortnite
{
    public enum FortChestKind : byte { Chest, AmmoBox, Rare }

    public sealed class FortChest : MonoBehaviour, IFortTarget
    {
        public ushort id;
        public FortChestKind kind;
        public bool open;

        internal Transform hinge;
        internal GameObject glow;
        internal Vector3 spot;
        internal float health = 100f, turned, askAt;

        public void Hit(FortHit hit)
        {
            if (open)
                return;
            health -= hit.structure > 0f ? hit.structure : hit.damage;
            ToyWorld.Sparks(hit.point, Vector3.up, new Color32(255, 193, 83, 255), 5, 1.2f);
            if (health <= 0f)
                FortChests.Want(this);
        }
    }

    /// <summary>
    /// Chests all over the map. Everyone in a room works out the same places from the room name and the map, so only who opened which
    /// has to be sent. One player, the host, decides that.
    /// </summary>
    public static class FortChests
    {
        /// <summary>You are not the host and want this chest. The host answers with Decide.</summary>
        public static event Action<ushort> Asked;
        /// <summary>You are the host and this chest goes to that actor.</summary>
        public static event Action<ushort, int> Opened;
        /// <summary>You are the host and this chest is full again.</summary>
        public static event Action<ushort> Refilled;
        /// <summary>You are the host and there is a new round or another count, so the chests are somewhere else.</summary>
        public static event Action<int, int> RulesChanged;
        /// <summary>The places on a map are worked out: the zone, and where they are.</summary>
        public static event Action<GTZone, List<FortSpots.Spot>> Found;

        /// <summary>Actor number of who decides about the chests. Without networking that is always you.</summary>
        public static Func<int> Host = () => Fort.Me;
        /// <summary>The settings. Only those of the host count.</summary>
        public static int CountSetting = 30, RefillMinutes = 3;

        public static int Round { get; private set; }
        public static int Count { get; private set; } = 30;
        /// <summary>Every open chest and when it was opened, for players that join later.</summary>
        public static readonly Dictionary<ushort, float> OpenSince = new Dictionary<ushort, float>();

        private sealed class Map
        {
            public GTZone zone;
            public FortSpots spots;
            public List<FortSpots.Spot> sent;
            public readonly Dictionary<int, bool> fixedParts = new Dictionary<int, bool>();
            public readonly List<FortChest> chests = new List<FortChest>();
            public bool walked, choosing, ready;
            public float readyAt;
        }

        private const string Folder = "Chests/";
        private const float Budget = 1.5f, OpenTime = 0.5f, OpenRange = 0.45f;
        private static readonly Color32 gold = new Color32(255, 193, 83, 255);
        private static readonly Dictionary<GTZone, Map> maps = new Dictionary<GTZone, Map>();
        private static readonly Dictionary<ushort, FortChest> chests = new Dictionary<ushort, FortChest>();
        private static readonly List<FortChest> turning = new List<FortChest>();
        private static readonly List<ushort> full = new List<ushort>();
        private static readonly HashSet<Transform> roots = new HashSet<Transform>();
        private static readonly Dictionary<GTZone, List<Vector3>> starts = new Dictionary<GTZone, List<Vector3>>();

        private static Transform root;
        private static AudioSource hum;
        private static FortChest nearest, opening;
        private static string room;
        private static uint seed;
        private static float held, lookAt, sparkleAt;
        private static bool gripped;

        private static bool Hosting => Host() == Fort.Me;

        #region Mod
        public static void Enable()
        {
            Fort.Set("Chests", true);
            Fort.Dropped += OnDropped;
            room = null;
            Count = CountSetting;
            FortAssets.Warm(Folder + "chest.fnm", Folder + "chest_lid.fnm", Folder + "ammobox.fnm", Folder + "ammobox_lid.fnm", Folder + "wood.fnm", Folder + "stone.fnm", Folder + "metal.fnm",
                Folder + "light.fnm", Folder + "medium.fnm", Folder + "heavy.fnm", Folder + "shells.fnm", Folder + "rockets.fnm", Folder + "latch.ogg", Folder + "box.ogg", Folder + "open1.ogg", Folder + "open2.ogg",
                Folder + "pickup1.ogg", Folder + "pickup2.ogg", Folder + "ammo.ogg", Folder + "land.ogg");
        }

        public static void Disable()
        {
            Fort.Dropped -= OnDropped;
            StopOpening();
            FortLoot.Clear();
            Forget();
            maps.Clear();
            starts.Clear();
            roots.Clear();
            if (root != null)
                UnityEngine.Object.Destroy(root.gameObject);
            root = null;
            hum = null;
            Fort.Set("Chests", false);
        }

        private static void OnDropped(Vector3 position, List<FortItem> items)
        {
            FortLoot.DropAll(items, position);
            FortLoot.DropCounts(position);
        }

        public static void Update()
        {
            Fort.Tick();
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            if (root == null)
            {
                root = new GameObject("Fortnite Chests").transform;
                root.SetParent(ToyWorld.Root, false);
            }

            string now = PhotonNetwork.InRoom ? PhotonNetwork.CurrentRoom.Name : "";
            if (room != now)
            {
                room = now;
                Round = 0;
                FortLoot.Clear();
                Restart();
            }
            if (Hosting && Count != CountSetting)
                NewRound(Round);

            Look();
            Find();
            Refill();
            Turn();

            bool grip = ToyPlayer.Grip(true) && (Fort.Mode == FortMode.Combat || Fort.Mode == FortMode.Drive) && Fort.Alive;
            bool pressed = grip && !gripped;
            gripped = grip;
            Hold(grip, pressed);
            FortLoot.Update(pressed && opening == null);
            Shine();
        }
        #endregion

        #region Rounds
        /// <summary>The button. Fills every chest and puts them in other places.</summary>
        public static void Respawn()
        {
            if (!Fort.Chests)
                ToyPlayer.Error("Turn on Fortnite Chests first.");
            else if (!Hosting)
                ToyPlayer.Error("Someone else in the room decides about the chests.");
            else
                NewRound(Round + 1);
        }

        private static void NewRound(int round)
        {
            SetRules(round, CountSetting);
            RulesChanged?.Invoke(Round, Count);
        }

        /// <summary>What the host uses.</summary>
        public static void SetRules(int round, int count)
        {
            count = Mathf.Clamp(count, 1, 60);
            if (round == Round && count == Count)
                return;
            // The first chests of a list stay the same when only the count changes
            bool same = round == Round;
            Round = round;
            Count = count;
            if (same)
                Again();
            else
                Restart();
        }

        private static void Restart()
        {
            Forget();
            seed = 2166136261u;
            foreach (char letter in room ?? "")
                seed = (seed ^ letter) * 16777619u;
            seed = FortSpots.Mix(seed, (uint)Round);
            Again();
        }

        private static void Again()
        {
            StopOpening();
            foreach (Map map in maps.Values)
            {
                Empty(map);
                map.choosing = map.ready = false;
                map.sent = null;
            }
        }

        private static void Forget()
        {
            StopOpening();
            foreach (Map map in maps.Values)
                Empty(map);
            OpenSince.Clear();
        }

        private static void Empty(Map map)
        {
            foreach (FortChest chest in map.chests)
            {
                chests.Remove(chest.id);
                turning.Remove(chest);
                if (chest != null)
                    UnityEngine.Object.Destroy(chest.gameObject);
            }
            map.chests.Clear();
            nearest = null;
        }
        #endregion

        #region Places
        private static void Look()
        {
            if (Time.time < lookAt)
                return;
            lookAt = Time.time + 0.25f;

            ZoneManagement zones = ZoneManagement.instance;
            if (zones == null)
                return;
            foreach (Map map in maps.Values)
                if (!zones.activeZones.Contains(map.zone))
                {
                    if (map.chests.Count > 0)
                        Empty(map);
                    map.ready = false;
                    map.readyAt = Time.time + 1f;
                }
            foreach (GTZone zone in zones.activeZones)
            {
                if (!maps.TryGetValue(zone, out Map map))
                    maps[zone] = map = new Map { zone = zone };
                if (!Loaded(zones, zone))
                    map.readyAt = Time.time + 2f;
            }

            Vector3 eyes = ToyPlayer.Head;
            float closest = 225f;
            nearest = null;
            foreach (FortChest chest in chests.Values)
            {
                float far = (chest.spot - eyes).sqrMagnitude;
                if (chest.gameObject.activeSelf != far < 3600f)
                    chest.gameObject.SetActive(far < 3600f);
                if (chest.open || chest.kind == FortChestKind.AmmoBox || far > closest)
                    continue;
                closest = far;
                nearest = chest;
            }
        }

        private static bool Loaded(ZoneManagement zones, GTZone zone) =>
            zone == GTZone.customMaps ? CustomMapLoader.IsMapLoaded() : zones.IsSceneLoaded(zone) && !zones.AnyActiveLoadOps();

        private static void Find()
        {
            ZoneManagement zones = ZoneManagement.instance;
            if (zones == null)
                return;
            foreach (Map map in maps.Values)
            {
                bool active = zones.activeZones.Contains(map.zone);
                if (!map.walked && map.spots != null && (!active || Time.time < map.readyAt))
                    map.spots = null;
                if (map.zone == GTZone.customMaps && !active)
                {
                    map.spots = null;
                    map.walked = map.choosing = false;
                }
                if (!active || map.ready || Time.time < map.readyAt)
                    continue;

                if (map.sent != null)
                    Fill(map, map.sent);
                else if (map.spots == null)
                    map.spots = Begin(zones, map);
                else if (!map.walked)
                    map.walked = map.spots.Walk(Budget);
                else if (!map.choosing)
                {
                    map.spots.Choose(FortSpots.Mix(seed, (uint)map.zone), Count);
                    map.choosing = true;
                }
                else if (map.spots.Pick(Budget))
                {
                    Fill(map, map.spots.Picked);
                    Found?.Invoke(map.zone, map.spots.Picked);
                }
                return;
            }
        }

        /// <summary>For when the maps of two players are not the same after all: puts the chests of a map where the host has them.</summary>
        public static void SetSpots(GTZone zone, List<FortSpots.Spot> spots)
        {
            if (!maps.TryGetValue(zone, out Map map))
                maps[zone] = map = new Map { zone = zone };
            Empty(map);
            map.sent = spots;
            map.ready = false;
        }

        private static FortSpots Begin(ZoneManagement zones, Map map)
        {
            if (starts.Count == 0)
                FindStarts(zones);

            GTZone zone = map.zone;
            SerializableBSPTree tree = ZoneGraphBSP.Instance == null ? null : ZoneGraphBSP.Instance.GetBSPTree();
            List<Vector3> spare = new List<Vector3>();
            bool drawn = false;
            if (tree != null)
            {
                foreach (ZoneDef area in tree.zones)
                    drawn |= area != null && area.zoneId == zone;
                foreach (MatrixZonePair box in tree.matrices)
                    if (box.zoneIndex >= 0 && box.zoneIndex < tree.zones.Length && tree.zones[box.zoneIndex].zoneId == zone)
                        spare.Add(box.matrix.inverse.MultiplyPoint3x4(Vector3.zero));
            }

            List<Vector3> from = starts.TryGetValue(zone, out List<Vector3> known) ? known : new List<Vector3>();
            bool custom = zone == GTZone.customMaps;
            if (custom && CustomMapLoader.GetCustomMapsDefaultSpawnLocation() is Transform spawn && spawn != null)
                from = new List<Vector3> { spawn.position + Vector3.up * 0.5f };

            HashSet<Transform> own = new HashSet<Transform>();
            string scene = "";
            foreach (ZoneData data in zones.zones)
            {
                if (data == null || data.zone != zone)
                    continue;
                scene = data.sceneName;
                foreach (GameObject part in data.rootGameObjects ?? Array.Empty<GameObject>())
                    if (part != null)
                        own.Add(part.transform);
            }

            map.fixedParts.Clear();
            return new FortSpots((int)zone, ToyPlayer.MapMask, collider =>
            {
                int key = collider.GetInstanceID();
                if (!map.fixedParts.TryGetValue(key, out bool mine))
                    map.fixedParts[key] = mine = IsFixed(collider, own, scene, custom);
                return mine;
            }, point => !drawn || custom || (tree.FindZone(point) is ZoneDef area && area != null && area.zoneId == zone), from, spare);
        }

        // Everyone has to answer this the same way, no matter which other maps they have loaded and what their mods made
        private static bool IsFixed(Collider collider, HashSet<Transform> own, string scene, bool custom)
        {
            if (collider.attachedRigidbody != null || collider.name.Contains("Blocker") || collider.transform.IsChildOf(ToyWorld.Root))
                return false;
            string from = collider.gameObject.scene.name;
            if (custom)
                return from != "GorillaTag" && from != "DontDestroyOnLoad";
            if (from != "GorillaTag")
                return from == scene;

            bool other = false;
            Transform top = collider.transform;
            for (Transform part = top; part != null; part = part.parent)
            {
                if (own.Contains(part))
                    return true;
                other |= roots.Contains(part);
                top = part;
            }
            return !other && top.name == "Environment Objects";
        }

        private static void FindStarts(ZoneManagement zones)
        {
            foreach (ZoneData data in zones.zones)
                foreach (GameObject part in data?.rootGameObjects ?? Array.Empty<GameObject>())
                    if (part != null)
                        roots.Add(part.transform);

            void Add(GTZone zone, Vector3 position)
            {
                if (!starts.TryGetValue(zone, out List<Vector3> list))
                    starts[zone] = list = new List<Vector3>();
                list.Add(position);
            }

            Add(GTZone.none, Vector3.zero);
            foreach (GorillaNetworkJoinTrigger trigger in UnityEngine.Object.FindObjectsByType<GorillaNetworkJoinTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (trigger.gameObject.scene.name == "GorillaTag")
                    Add(trigger.zone, trigger.transform.position);
            if (AlarmClockManager.Instance != null)
                foreach (AlarmClockManager.AlarmClockData clock in AlarmClockManager.Instance._clockData)
                    if (clock.SpawnPoint != null && clock.Zones.Length > 0)
                        Add(clock.Zones[0], clock.SpawnPoint.position);
        }
        #endregion

        #region Making them
        private static void Fill(Map map, List<FortSpots.Spot> spots)
        {
            Empty(map);
            map.ready = true;
            map.fixedParts.Clear();
            foreach (FortSpots.Spot spot in spots)
                if (!chests.ContainsKey(spot.id))
                    map.chests.Add(chests[spot.id] = Make(spot));
            lookAt = 0f;
        }

        private static FortChest Make(FortSpots.Spot spot)
        {
            uint luck = FortSpots.Mix(seed, spot.id) % 100u;
            FortChestKind kind = luck < 3 ? FortChestKind.Rare : luck < 36 ? FortChestKind.AmmoBox : FortChestKind.Chest;

            GameObject made = new GameObject("Chest") { layer = 0 };
            made.transform.SetParent(root, false);
            made.transform.SetPositionAndRotation(spot.position, Quaternion.Euler(0f, spot.yaw, 0f));
            BoxCollider box = made.AddComponent<BoxCollider>();
            box.size = kind == FortChestKind.AmmoBox ? new Vector3(0.18f, 0.24f, 0.26f) : new Vector3(0.41f, 0.33f, 0.34f);
            box.center = new Vector3(0f, box.size.y / 2f, 0f);

            // The boxes of the game files do not all face the same way, and their lids turn around the hinge at the back
            Transform look = new GameObject("Look").transform;
            look.SetParent(made.transform, false);
            look.localScale = Vector3.one * Fort.World;
            look.localRotation = kind == FortChestKind.AmmoBox ? Quaternion.identity : Quaternion.Euler(0f, -90f, 0f);
            Vector3 pivot = Pivot(kind);
            FortChest chest = made.AddComponent<FortChest>();
            chest.id = spot.id;
            chest.kind = kind;
            chest.spot = made.transform.position;
            chest.hinge = new GameObject("Hinge").transform;
            chest.hinge.SetParent(look, false);
            chest.hinge.localPosition = pivot;
            string file = kind == FortChestKind.Rare ? "rare" : kind == FortChestKind.AmmoBox ? "ammobox" : "chest";
            FortAssets.Spawn($"{Folder}{file}.fnm", look, 1f);
            FortAssets.Spawn($"{Folder}{file}_lid.fnm", chest.hinge, 1f).transform.localPosition = -pivot;

            chest.glow = new GameObject("Glow");
            chest.glow.transform.SetParent(made.transform, false);
            if (kind != FortChestKind.AmmoBox)
            {
                Transform pool = FortLoot.Shine("Pool", chest.glow.transform, gold, 1.5f, 0.45f);
                pool.localPosition = new Vector3(0f, 0.02f, 0.1f);
                pool.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Transform back = FortLoot.Shine("Halo", chest.glow.transform, gold, 0.9f, 0.3f);
                back.localPosition = new Vector3(0f, 0.22f, 0f);
            }

            chest.open = OpenSince.ContainsKey(spot.id);
            chest.turned = chest.open ? 1f : 0f;
            Pose(chest);
            return chest;
        }

        private static Vector3 Pivot(FortChestKind kind) => kind == FortChestKind.Chest ? new Vector3(-0.5164f, 0.2237f, 0f) : kind == FortChestKind.Rare ? new Vector3(-0.3182f, 0.3723f, 0f) : new Vector3(0f, 0.3616f, -0.2238f);

        private static void Pose(FortChest chest)
        {
            // Swings a bit too far and comes back
            float at = chest.turned - 1f, eased = 1f + 2.7f * at * at * at + 1.7f * at * at;
            chest.hinge.localRotation = chest.kind == FortChestKind.AmmoBox ? Quaternion.AngleAxis(-33.33f * eased, Vector3.right) : Quaternion.AngleAxis((chest.kind == FortChestKind.Rare ? 35f : 13.9f) * eased, Vector3.forward);
            chest.glow.SetActive(!chest.open);
        }

        private static void Turn()
        {
            for (int i = turning.Count - 1; i >= 0; i--)
            {
                FortChest chest = turning[i];
                chest.turned = Mathf.MoveTowards(chest.turned, chest.open ? 1f : 0f, Time.deltaTime / 0.3f);
                Pose(chest);
                if (chest.turned == (chest.open ? 1f : 0f))
                    turning.RemoveAt(i);
            }
        }
        #endregion

        #region Opening
        private static void Hold(bool grip, bool pressed)
        {
            Vector3 hand = ToyPlayer.Finger(true), head = ToyPlayer.Head;
            float range = OpenRange * ToyPlayer.Scale, seen = FortPrompts.Range * ToyPlayer.Scale;
            foreach (FortChest chest in chests.Values)
                if (!chest.open)
                {
                    Vector3 middle = chest.spot + Vector3.up * 0.2f, at = middle + Vector3.up * 0.35f;
                    if ((at - head).sqrMagnitude > seen * seen)
                        continue;
                    FortPrompts.Show(at, "LG", chest.kind == FortChestKind.AmmoBox ? "Open Ammo Box" : "Open Chest", (middle - hand).sqrMagnitude < range * range);
                }
            if (pressed)
            {
                float closest = range * range;
                FortChest found = null;
                foreach (FortChest chest in chests.Values)
                {
                    float far = (chest.spot + Vector3.up * 0.2f - hand).sqrMagnitude;
                    if (chest.open || far > closest)
                        continue;
                    closest = far;
                    found = chest;
                }
                if (found != null && Fort.TakeGrip("Chest"))
                {
                    opening = found;
                    held = 0f;
                    Fort.UseText = found.kind == FortChestKind.AmmoBox ? "Ammo Box" : "Chest";
                }
            }
            if (opening == null)
                return;
            if (!grip || opening.open || (opening.transform.position + Vector3.up * 0.2f - hand).sqrMagnitude > range * range * 2f)
            {
                StopOpening();
                return;
            }
            held += Time.deltaTime;
            Fort.UseProgress = Mathf.Clamp01(held / OpenTime);
            ToyPlayer.Vibrate(true, 0.1f + 0.3f * Fort.UseProgress, Time.deltaTime);
            if (held < OpenTime)
                return;
            FortChest done = opening;
            StopOpening();
            Want(done);
        }

        private static void StopOpening()
        {
            if (!ReferenceEquals(opening, null))
                Fort.UseText = null;
            opening = null;
        }

        internal static void Want(FortChest chest)
        {
            if (chest.open || Time.time < chest.askAt)
                return;
            chest.askAt = Time.time + 1f;
            if (Hosting)
                Decide(chest.id, Fort.Me);
            else
                Asked?.Invoke(chest.id);
        }

        /// <summary>Only for the host: gives a chest to who asked first. It works for chests on maps the host is not on.</summary>
        public static void Decide(ushort id, int actor)
        {
            if (!Hosting || OpenSince.ContainsKey(id))
                return;
            Open(id, actor);
            Opened?.Invoke(id, actor);
        }

        /// <summary>The host gave a chest to that actor. When it is you the loot comes out, and FortLoot says so to the others.</summary>
        public static void Open(ushort id, int actor)
        {
            if (!Fort.Chests || OpenSince.ContainsKey(id))
                return;
            OpenSince[id] = Time.time;
            if (!chests.TryGetValue(id, out FortChest chest) || !ToyWorld.Exists)
                return;

            chest.open = true;
            turning.Add(chest);
            Vector3 at = chest.transform.position, front = chest.transform.forward;
            bool box = chest.kind == FortChestKind.AmmoBox;
            FortAssets.Play(Folder + (box ? "box.ogg" : "latch.ogg"), at, 0.8f);
            if (!box)
            {
                FortAssets.Play($"{Folder}open{Random.Range(1, 3)}.ogg", at, 0.9f);
                ToyWorld.Sparks(at + Vector3.up * 0.3f, Vector3.up * 1.2f + front * 0.4f, gold, 24, 2f, 0.03f, 0.8f);
                ToyWorld.Light(at, Vector3.up, gold, 2.3f, 0.8f, true);
            }
            if (actor != Fort.Me)
                return;
            ToyPlayer.Vibrate(true, 0.8f, 0.1f);
            FortChestKind kind = chest.kind;
            ToyWorld.Later(0.25f, () => Spill(kind, at, front));
        }

        // Out of the front in a fan, like the toss of the game: 4 m/s and 25 degrees up, at half size
        private static void Spill(FortChestKind kind, Vector3 at, Vector3 front)
        {
            if (!Fort.Chests)
                return;
            List<FortDrop> loot = FortLoot.Roll(kind);
            for (int i = 0; i < loot.Count; i++)
            {
                float side = loot.Count > 1 ? Mathf.Lerp(-50f, 50f, i / (loot.Count - 1f)) : 0f;
                Vector3 way = Quaternion.AngleAxis(side + Random.Range(-8f, 8f), Vector3.up) * front;
                FortLoot.Throw(loot[i], at + Vector3.up * 0.4f, (way * Mathf.Cos(25f * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(25f * Mathf.Deg2Rad)) * Random.Range(1.6f, 2.2f) + Vector3.up, 0f);
            }
        }

        private static void Refill()
        {
            if (!Hosting || OpenSince.Count == 0)
                return;
            full.Clear();
            foreach (KeyValuePair<ushort, float> chest in OpenSince)
                if (Time.time - chest.Value > RefillMinutes * 60f)
                    full.Add(chest.Key);
            foreach (ushort id in full)
            {
                Close(id);
                Refilled?.Invoke(id);
            }
        }

        /// <summary>The host filled a chest again.</summary>
        public static void Close(ushort id)
        {
            if (!OpenSince.Remove(id) || !chests.TryGetValue(id, out FortChest chest))
                return;
            chest.open = false;
            chest.health = 100f;
            chest.askAt = 0f;
            if (!turning.Contains(chest))
                turning.Add(chest);
        }
        #endregion

        private static void Shine()
        {
            if (nearest != null && nearest.open)
                nearest = null;
            if (nearest == null)
            {
                if (hum != null && hum.isPlaying)
                    hum.Stop();
                return;
            }

            Vector3 at = nearest.transform.position;
            if (hum == null)
            {
                hum = ToyWorld.Speaker("Chest Hum", root);
                hum.loop = true;
                hum.rolloffMode = AudioRolloffMode.Linear;
                hum.minDistance = 0.8f;
                hum.maxDistance = 6f;
                AudioSource speaker = hum;
                FortAssets.Sound($"{Folder}hum.ogg", clip =>
                {
                    if (speaker != null)
                        speaker.clip = clip;
                });
            }
            hum.transform.position = at + Vector3.up * 0.2f;
            hum.volume = 0.7f * ToyWorld.Volume;
            if (!hum.isPlaying && hum.clip != null)
                hum.Play();

            Vector3 eyes = ToyPlayer.Camera.position;
            nearest.glow.transform.GetChild(1).rotation = Quaternion.LookRotation(at + Vector3.up * 0.22f - eyes);
            if (Time.time < sparkleAt || (at - eyes).sqrMagnitude > 64f)
                return;
            sparkleAt = Time.time + 0.2f;
            ToyWorld.Puff(at + new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.05f, 0.35f), Random.Range(-0.25f, 0.25f)), Vector3.up * 0.25f, gold, 0.03f, 1.2f);
        }
    }
}
