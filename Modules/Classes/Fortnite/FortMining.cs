/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortMining.cs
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
using iiMenu.Core;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Fortnite
{
    /// <summary>One hit with a pickaxe, enough to show it to others.</summary>
    public struct FortStrike
    {
        public const byte Nothing = 3;

        public Vector3 point, normal;
        /// <summary>A FortMat, or Nothing.</summary>
        public byte surface;
        /// <summary>How many weak points in a row, 0 when it was a normal hit.</summary>
        public byte critical;
        /// <summary>The last bit of the spot came off.</summary>
        public bool broke;
    }

    /// <summary>The pickaxe in slot 0, and getting materials out of the maps with it.</summary>
    public static class FortMining
    {
        #region Numbers

        // AthenaMeleeWeapons, row Harvest_Pickaxe_Athena_C_T01
        private const float SwingTime = 0.56666666f, PlayerDamage = 20f, StructureDamage = 50f, Range = 2.96f * Fort.World, WeakRange = 4f * Fort.World;
        // ResourceWood/Stone/Metal.2 in AttributesBuildingProps, and ResourceWood/Stone/MetalMedium in AthenaResourceRates
        private static readonly float[] SpotHealth = { 200f, 300f, 400f };
        private static readonly int[] SpotMats = { 39, 33, 28 };

        private const float SpotSize = 1f, RefillTime = 60f, StrikeAt = 0.45f, Size = 0.7f, WeakRadius = 0.2f, WeakTime = 6f;
        private const float SwingSpeed = 3f, RestSpeed = 1.2f;

        #endregion

        #region Settings

        private sealed class Look
        {
            public string name, file;
            public Vector3 tip;
        }

        private static readonly Look[] looks =
        {
            new Look { name = "Default", file = "Mining/default.fnm", tip = new Vector3(0.38f, 0.33f, 0f) },
            new Look { name = "Mark III", file = "Mining/mark3.fnm", tip = new Vector3(0.44f, 0.39f, 0f) },
            new Look { name = "Candy Axe", file = "Mining/candy.fnm", tip = new Vector3(0.47f, 0.31f, 0f) },
            new Look { name = "Reaper", file = "Mining/reaper.fnm", tip = new Vector3(0.51f, 0.5f, 0f) },
            new Look { name = "AC/DC", file = "Mining/acdc.fnm", tip = new Vector3(0.28f, 0.55f, 0f) },
            new Look { name = "Raider's Revenge", file = "Mining/raider.fnm", tip = new Vector3(0.39f, 0.45f, 0f) },
            new Look { name = "Rainbow Smash", file = "Mining/rainbow.fnm", tip = new Vector3(0.33f, 0.53f, 0f) }
        };

        public static readonly string[] LookNames = Array.ConvertAll(looks, look => look.name);
        public static readonly string[] SwingNames = { "Hand and Trigger", "Hand", "Trigger" };
        public static readonly int[] Yields = { 1, 2, 5, 10, 25 };
        public static readonly string[] YieldNames = Array.ConvertAll(Yields, yield => yield + "x");
        public static int Chosen, SwingMode, Yield = 1;

        #endregion

        #region Networking

        /// <summary>You took a pickaxe in your hand (its look), or put it away (-1).</summary>
        public static event Action<int> Equipped;
        /// <summary>You swung. True when the trigger did it, so the pickaxe has to be animated.</summary>
        public static event Action<bool> Swung;
        public static event Action<FortStrike> Struck;

        /// <summary>The look in your hand right now, or -1. For players who join later.</summary>
        public static int Current { get; private set; } = -1;

        private static readonly Dictionary<int, Pickaxe> others = new Dictionary<int, Pickaxe>();

        /// <summary>Shows a pickaxe in the hand of another player, -1 takes it away.</summary>
        public static void Equip(int owner, int look)
        {
            if (look < 0 || look >= looks.Length)
            {
                RemoveFrom(owner);
                return;
            }
            if (!ToyWorld.Exists)
                return;
            if (!others.TryGetValue(owner, out Pickaxe pickaxe))
            {
                if (others.Count == 0)
                    ToyWorld.Tick += FollowOthers;
                others[owner] = pickaxe = new Pickaxe();
            }
            pickaxe.Show(look);
        }

        public static void Swing(int owner, bool animated)
        {
            if (!ToyWorld.Exists || !others.TryGetValue(owner, out Pickaxe pickaxe) || !pickaxe.Exists)
                return;
            if (animated)
                pickaxe.swungAt = Time.time;
            PlaySwing(pickaxe.Hand);
        }

        public static void Strike(int owner, FortStrike strike)
        {
            if (ToyWorld.Exists && owner != Fort.Me && strike.surface <= FortStrike.Nothing)
                ShowStrike(strike);
        }

        public static void RemoveFrom(int owner)
        {
            if (!others.TryGetValue(owner, out Pickaxe pickaxe))
                return;
            pickaxe.Remove();
            others.Remove(owner);
            if (others.Count == 0)
                ToyWorld.Tick -= FollowOthers;
        }

        private static void FollowOthers(float delta)
        {
            foreach (KeyValuePair<int, Pickaxe> other in others)
            {
                VRRig rig = Fort.Players.TryGetValue(other.Key, out FortPlayer player) && player.alive ? player.rig : null;
                if (ToyPlayer.RigHand(rig, false, out Vector3 hand, out Quaternion rotation))
                    other.Value.Follow(hand, rotation, rig.scaleFactor);
                else
                    other.Value.Hide();
            }
        }

        #endregion

        #region Pickaxe

        private static readonly Quaternion Held = Quaternion.Euler(-48f, 0f, 0f) * Quaternion.LookRotation(Vector3.left, Vector3.forward);
        private static readonly Vector3 Grip = new Vector3(0.07f, -0.25f, 0f);

        private sealed class Pickaxe
        {
            private GameObject root;
            private TrailRenderer trail;
            private int look = -1;
            public float swungAt = -9f;

            public bool Exists => root != null;
            public Vector3 Hand => root.transform.position;
            public Vector3 Tip => root.transform.TransformPoint(looks[look].tip - Grip);
            public Vector3 Head => root.transform.TransformPoint(new Vector3(0f, looks[look].tip.y - Grip.y, 0f));
            public bool Swinging => Time.time < swungAt + SwingTime;

            public void Show(int wanted)
            {
                if (root != null && look == wanted)
                    return;
                Remove();
                look = wanted;
                root = new GameObject("Pickaxe");
                root.transform.SetParent(ToyWorld.Root, false);
                FortAssets.Spawn(looks[look].file, root.transform, 1f).transform.localPosition = -Grip;

                GameObject tip = new GameObject("Trail");
                tip.transform.SetParent(root.transform, false);
                tip.transform.localPosition = Vector3.Lerp(looks[look].tip, new Vector3(0f, looks[look].tip.y, 0f), 0.4f) - Grip;
                trail = tip.AddComponent<TrailRenderer>();
                trail.sharedMaterial = ToyKit.Painted;
                trail.time = 0.12f;
                trail.minVertexDistance = 0.03f;
                trail.startWidth = 0.2f;
                trail.endWidth = 0f;
                trail.startColor = new Color(1f, 1f, 1f, 0.35f);
                trail.endColor = new Color(1f, 1f, 1f, 0f);
                trail.emitting = false;
                root.SetActive(false);
            }

            /// <summary>False the first time, when there is no movement to measure yet.</summary>
            public bool Follow(Vector3 hand, Quaternion rotation, float scale)
            {
                if (root == null)
                    return false;
                bool drawn = !root.activeSelf;
                float time = (Time.time - swungAt) / SwingTime;
                root.transform.SetPositionAndRotation(hand, rotation * Quaternion.Euler(Angle(time), 0f, 0f) * Held);
                root.transform.localScale = Vector3.one * (Size * scale);
                root.SetActive(true);
                trail.widthMultiplier = 0.2f * Size * scale;
                trail.emitting = time > 0.25f && time < 0.6f;
                if (drawn)
                    trail.Clear();
                return !drawn;
            }

            public void Trail() => trail.emitting = true;

            private static float Angle(float time)
            {
                if (time < 0f || time >= 1f)
                    return 0f;
                if (time < 0.25f)
                    return Mathf.SmoothStep(0f, -45f, time / 0.25f);
                return time < StrikeAt ? Mathf.Lerp(-45f, 60f, (time - 0.25f) / (StrikeAt - 0.25f)) : Mathf.SmoothStep(60f, 0f, (time - StrikeAt) / (1f - StrikeAt));
            }

            public void Hide()
            {
                if (root != null)
                    root.SetActive(false);
            }

            public void Remove()
            {
                if (root != null)
                    UnityEngine.Object.Destroy(root);
                root = null;
            }
        }

        private static readonly Pickaxe mine = new Pickaxe();
        private static Vector3 lastTip, lastHead;
        private static bool spent, whooshed, struckThisSwing;
        private static float lastHit;

        public static void Enable()
        {
            Fort.Set("Mining", true);
            spent = true;
            FortAssets.Warm("Mining/ring.fnm", "Mining/dot.fnm", "Mining/cross.fnm", "Mining/wood.png", "Mining/stone.png", "Mining/metal.png");
            FortAssets.Warm(swings);
            FortAssets.Warm(thuds);
            FortAssets.Warm(criticals);
            foreach (string[] files in impacts)
                FortAssets.Warm(files);
        }

        public static void Disable()
        {
            PutAway();
            mine.Remove();
            RemoveWeakPoint();
            foreach (Gain gain in gains)
                gain.Remove();
            spots.Clear();
            materialSurfaces.Clear();
            indexSurfaces.Clear();
            Fort.Set("Mining", false);
        }

        private static void PutAway()
        {
            mine.Hide();
            HideWeakPoint();
            if (Current < 0)
                return;
            Current = -1;
            Equipped?.Invoke(-1);
        }

        public static void Update()
        {
            Fort.Tick();
            if (!ToyPlayer.Ready || !ToyWorld.Exists)
                return;
            foreach (Gain gain in gains)
                gain.Update();

            if (Fort.Mode != FortMode.Combat || Fort.Selected != 0 || !Fort.Alive)
            {
                PutAway();
                return;
            }

            if (Current != Chosen)
            {
                mine.Show(Chosen);
                Current = Chosen;
                Equipped?.Invoke(Chosen);
            }
            else if (!mine.Exists)
                mine.Show(Chosen);

            ToyPlayer.Hand(false, out Vector3 hand, out Quaternion rotation);
            bool moved = mine.Follow(hand, rotation, ToyPlayer.Scale);
            UpdateWeakPoint();

            if (SwingMode != 1)
                TriggerSwing(hand, rotation);
            if (moved && SwingMode != 2 && !mine.Swinging)
                HandSwing();
            lastTip = mine.Tip;
            lastHead = mine.Head;
        }

        private static void TriggerSwing(Vector3 hand, Quaternion rotation)
        {
            if (!mine.Swinging)
            {
                if (!ToyPlayer.Trigger(false))
                    return;
                mine.swungAt = Time.time;
                struckThisSwing = false;
                spent = true;
                PlaySwing(hand);
                Swung?.Invoke(true);
                return;
            }

            if (struckThisSwing || Time.time < mine.swungAt + SwingTime * StrikeAt)
                return;
            struckThisSwing = true;
            Vector3 way = rotation * Vector3.forward;
            float scale = ToyPlayer.Scale;
            if (HitPlayers(hand, hand + way * (Range * scale), out RaycastHit hit, out bool map))
                return;
            if (map)
                Hit(hit, way, 1f);
            else if (weak.shown && Physics.Raycast(hand, way, out hit, WeakRange * scale, HitMask, QueryTriggerInteraction.Ignore) && OnWeakPoint(hit))
                Hit(hit, way, 1f);
        }

        private static void HandSwing()
        {
            float scale = ToyPlayer.Scale;
            Vector3 tip = mine.Tip, head = mine.Head, move = tip - lastTip;
            float speed = (move / Mathf.Max(Time.deltaTime, 0.001f) - ToyPlayer.Velocity).magnitude / scale;
            if (speed < RestSpeed)
                spent = whooshed = false;
            // Teleports and snap turns are not swings, and neither is climbing with the pickaxe in the hand
            if (speed < SwingSpeed || move.magnitude > scale || References.Player.IsHandTouching(false))
                return;

            mine.Trail();
            if (!whooshed)
            {
                whooshed = true;
                PlaySwing(tip);
                Swung?.Invoke(false);
            }
            if (spent)
                return;

            // Hits faster than the real rate count for less, so waving fast does not mine faster
            float power = Mathf.Clamp01((Time.time - lastHit) / SwingTime);
            Vector3 way = move.normalized;
            if (HitPlayers(lastTip, tip, out RaycastHit hit, out bool map, power))
                spent = true;
            else if (map || Physics.Linecast(lastHead, head, out hit, HitMask, QueryTriggerInteraction.Ignore))
            {
                spent = true;
                Hit(hit, way, power);
            }
        }

        private static int HitMask => ToyPlayer.MapMask | ToyPlayer.PropMask;

        /// <summary>True when a player was in the way first. Otherwise hit is what the line reached, if map is true.</summary>
        private static bool HitPlayers(Vector3 from, Vector3 to, out RaycastHit hit, out bool map, float power = 1f)
        {
            map = Physics.Linecast(from, to, out hit, HitMask, QueryTriggerInteraction.Ignore);
            Vector3 end = map ? hit.point : to, way = (to - from).normalized;
            VRRig found = null;
            Vector3 point = Vector3.zero;
            float nearest = float.MaxValue;
            foreach ((VRRig rig, string _) in ToyPlayer.Others())
            {
                float size = rig.scaleFactor;
                for (int part = 0; part < 2; part++)
                {
                    Vector3 center = part == 0 ? rig.transform.position : rig.headMesh.transform.position;
                    Vector3 near = from + way * Mathf.Clamp(Vector3.Dot(center - from, way), 0f, (end - from).magnitude);
                    float distance = (near - from).sqrMagnitude;
                    if ((center - near).sqrMagnitude > 0.0784f * size * size || distance >= nearest)
                        continue;
                    nearest = distance;
                    found = rig;
                    point = near;
                }
            }
            if (found == null)
                return false;

            lastHit = Time.time;
            Fort.HitPlayer(found, new FortHit { damage = PlayerDamage * power, structure = StructureDamage * power, point = point, push = way * 2f, pickaxe = true, weapon = "Pickaxe" });
            FinishStrike(new FortStrike { point = point, normal = -way, surface = FortStrike.Nothing });
            return true;
        }

        #endregion

        #region Hits

        private sealed class Spot
        {
            public float damage, hitAt;
            public int given;
            public byte surface;
        }

        private static readonly Dictionary<(int, int, int, int, byte), Spot> spots = new Dictionary<(int, int, int, int, byte), Spot>();

        private static Spot SpotAt(RaycastHit hit, byte surface)
        {
            // Just under the surface, so a wall that lies right on a border does not flip between two spots
            Vector3 point = (hit.point - hit.normal * 0.05f) / SpotSize;
            (int, int, int, int, byte) key = (hit.collider.GetInstanceID(), Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y), Mathf.FloorToInt(point.z), surface);
            if (!spots.TryGetValue(key, out Spot spot))
            {
                if (spots.Count >= 512)
                    spots.Clear();
                spots[key] = spot = new Spot { surface = surface };
            }
            else if (Time.time > spot.hitAt + RefillTime)
            {
                spot.damage = 0f;
                spot.given = 0;
            }
            return spot;
        }

        /// <summary>What a spot gives for some damage. All the hits together add up to exactly what it holds.</summary>
        private static int Mine(Spot spot, float damage)
        {
            spot.damage = Mathf.Min(SpotHealth[spot.surface], spot.damage + damage);
            int total = Mathf.RoundToInt(SpotMats[spot.surface] * spot.damage / SpotHealth[spot.surface]), added = total - spot.given;
            spot.given = total;
            return added;
        }

        private static void Hit(RaycastHit hit, Vector3 way, float power)
        {
            lastHit = Time.time;
            bool critical = OnWeakPoint(hit);
            weak.streak = critical ? Mathf.Min(weak.streak + 1, criticals.Length) : 0;
            float damage = StructureDamage * power * (critical ? 2f : 1f);
            FortStrike strike = new FortStrike { point = hit.point, normal = hit.normal, surface = FortStrike.Nothing, critical = (byte)weak.streak };

            if (Fort.HitCollider(hit.collider, new FortHit { damage = PlayerDamage * power, structure = damage, point = hit.point, push = way * 5f, pickaxe = true, weapon = "Pickaxe" }))
            {
                FinishStrike(strike);
                MoveWeakPoint(hit, null);
                // Cars give metal like in the game. Buildings and chests give nothing there either
                if (hit.collider.GetComponentInParent<IFortMined>() is IFortMined mined)
                {
                    int metal = Mathf.RoundToInt(damage * SpotMats[(int)mined.Mined] / SpotHealth[(int)mined.Mined]) * Yield;
                    Fort.AddMats(mined.Mined, metal);
                    ShowGain(hit.point + hit.normal * (0.15f * ToyPlayer.Scale), mined.Mined, metal);
                }
                return;
            }

            // Those who are tagged can not hit Fortnite things, and those things are never part of the map
            bool map = hit.collider.gameObject.layer != ToyPlayer.PropLayer && hit.collider.GetComponentInParent<IFortTarget>() == null;
            strike.surface = map ? Surface(hit) : FortStrike.Nothing;
            if (strike.surface == FortStrike.Nothing)
            {
                FinishStrike(strike);
                HideWeakPoint();
                return;
            }

            Spot spot = critical && weak.spot != null && weak.spot.surface == strike.surface ? weak.spot : SpotAt(hit, strike.surface);
            bool full = spot.damage >= SpotHealth[strike.surface];
            int added = full ? 0 : Mine(spot, damage);
            if (!full)
                spot.hitAt = Time.time;
            strike.broke = !full && spot.damage >= SpotHealth[strike.surface];
            FinishStrike(strike);

            if (added > 0)
            {
                FortMat mat = (FortMat)strike.surface;
                Fort.AddMats(mat, added * Yield);
                ShowGain(hit.point + hit.normal * (0.15f * ToyPlayer.Scale), mat, added * Yield);
            }
            if (full || strike.broke)
                HideWeakPoint();
            else
                MoveWeakPoint(hit, spot);
        }

        #endregion

        #region Surfaces

        private static readonly Dictionary<int, byte> indexSurfaces = new Dictionary<int, byte>();
        private static readonly Dictionary<Material, byte> materialSurfaces = new Dictionary<Material, byte>();
        private static readonly List<Material> shared = new List<Material>();
        private const byte Unknown = 255;

        private static readonly Regex Soft = new Regex(@"pillow|softhit|rughit|carpet|cloud|snowstep|snowman|grass|sand(?!wich|stone)|beanbag|bounc|balloon|squee?z|release|food|fruit|web|slip|purple_step|trampoline|button|key(board|click)|(?<!under|below|above|no)water|curtain|cloth(?!es)|tent(?!acle)|goo(?!d)|_grab", RegexOptions.IgnoreCase),
            Metals = new Regex(@"metal|steel|iron|bronze|gold|rusty|pipe|crane|ornament|cauldron|cymbal|coin|bell|washing|tire|escalator|sign(?!al)|light|lamp|neon|glass|window|globe|mirror|jar|dent|screen|monitor|kiosk|terminal|machine|train|eltrack|chain|duct|antenna|satellite|plastic|speaker|cable|dispenser|vending|atm\b", RegexOptions.IgnoreCase),
            Woods = new Regex(@"wood|bark|tree|\blog|logs?\b|lumber|plank|crate|barrel|box|(?<!por)table|shelf|shelves|branch|leaf|leaves|vine|bush|plant|hay|hut|roofhit|pumpkin|cactus|book|rope|gift|corral|stool|chair|bench|desk", RegexOptions.IgnoreCase),
            Stones = new Regex(@"stone|rock|concrete|brick|crystal|canyon|cave|cliff|dirt|\bice|icicle|bone|lava|planet|geode|pillar|building|wall|coral|statue|crypt|catacomb", RegexOptions.IgnoreCase);

        private static byte ByName(string name) =>
            Soft.IsMatch(name) ? FortStrike.Nothing : Metals.IsMatch(name) ? (byte)FortMat.Metal : Woods.IsMatch(name) ? (byte)FortMat.Wood : Stones.IsMatch(name) ? (byte)FortMat.Stone : Unknown;

        /// <summary>The surface the game plays a hand tap sound for, by the name of the material and the sound in its list. 0 is its default and says nothing.</summary>
        private static byte ByIndex(int index)
        {
            List<GorillaLocomotion.GTPlayer.MaterialData> surfaces = References.Player.materialData;
            if (index <= 0 || index >= surfaces.Count)
                return Unknown;
            if (!indexSurfaces.TryGetValue(index, out byte surface))
                indexSurfaces[index] = surface = ByName($"{surfaces[index].matName} {(surfaces[index].audio != null ? surfaces[index].audio.name : "")}");
            return surface;
        }

        private static byte ByMaterial(Material material)
        {
            if (materialSurfaces.TryGetValue(material, out byte surface))
                return surface;
            string name = material.name;
            if (name.EndsWith("Uber"))
                name = name[..^4];
            surface = ByIndex(References.Player.materialData.FindIndex(entry => entry.matName == name));
            return materialSurfaces[material] = surface != Unknown ? surface : ByName(name);
        }

        /// <summary>The same steps the game takes for hand taps: the override on the object, then the material of the triangle. Whatever it has no answer for sounds like concrete there, so it is stone here.</summary>
        private static byte Surface(RaycastHit hit)
        {
            byte surface = hit.collider.TryGetComponent(out GorillaSurfaceOverride tap) ? ByIndex(tap.overrideIndex) : Unknown;
            if (surface == Unknown && MaterialAt(hit) is Material material && material != null)
                surface = ByMaterial(material);
            if (surface == Unknown)
                surface = ByName(hit.collider.name);
            return surface == Unknown ? (byte)FortMat.Stone : surface;
        }

        // The game compares the triangle with every triangle of every submesh. The submesh ranges say the same without reading the mesh
        private static Material MaterialAt(RaycastHit hit)
        {
            if (!hit.collider.TryGetComponent(out Renderer renderer))
                return null;
            renderer.GetSharedMaterials(shared);
            if (shared.Count == 0)
                return null;
            Mesh mesh = hit.collider is MeshCollider collider && !collider.convex ? collider.sharedMesh : null;
            if (mesh == null || hit.triangleIndex < 0)
                return shared[0];
            long index = hit.triangleIndex * 3L;
            for (int part = 0; part < mesh.subMeshCount && part < shared.Count; part++)
            {
                index -= mesh.GetIndexCount(part);
                if (index < 0)
                    return shared[part];
            }
            return shared[0];
        }

        #endregion

        #region Effects

        private static readonly string[] swings = { "Mining/swing1.ogg", "Mining/swing2.ogg", "Mining/swing3.ogg" },
            thuds = { "Mining/hit1.ogg", "Mining/hit2.ogg", "Mining/hit3.ogg" },
            criticals = { "Mining/crit1.ogg", "Mining/crit2.ogg", "Mining/crit3.ogg", "Mining/crit4.ogg", "Mining/crit5.ogg", "Mining/crit6.ogg", "Mining/crit7.ogg", "Mining/crit8.ogg" };
        private static readonly string[][] impacts =
        {
            new[] { "Mining/wood1.ogg", "Mining/wood2.ogg", "Mining/wood3.ogg" },
            new[] { "Mining/stone1.ogg", "Mining/stone2.ogg", "Mining/stone3.ogg" },
            new[] { "Mining/metal1.ogg", "Mining/metal2.ogg", "Mining/metal3.ogg" },
            thuds
        };
        private static readonly Color[] chips = { new Color32(176, 118, 64, 255), new Color32(168, 160, 150, 255), new Color32(255, 208, 120, 255), new Color32(225, 225, 225, 255) },
            dusts = { new Color32(150, 112, 74, 120), new Color32(150, 145, 138, 140), new Color32(140, 146, 156, 90), new Color32(190, 190, 190, 80) };

        private static void PlaySwing(Vector3 hand) => FortAssets.Play(swings[Random.Range(0, swings.Length)], hand, 0.5f, Random.Range(0.95f, 1.05f));

        private static void FinishStrike(FortStrike strike)
        {
            ShowStrike(strike);
            bool critical = strike.critical > 0;
            ToyPlayer.Vibrate(false, critical ? 2f : 1.2f, critical ? 0.12f : 0.06f);
            ToyWorld.Shake(strike.point, critical ? 0.12f : 0.06f, 4f);
            Struck?.Invoke(strike);
        }

        private static void ShowStrike(FortStrike strike)
        {
            string[] sounds = impacts[strike.surface];
            FortAssets.Play(sounds[Random.Range(0, sounds.Length)], strike.point, 0.75f, strike.broke ? 0.75f : Random.Range(0.9f, 1.1f));
            bool critical = strike.critical > 0;
            if (critical)
                FortAssets.Play(criticals[Mathf.Min(strike.critical, criticals.Length) - 1], strike.point, 0.8f);

            float scale = ToyPlayer.Scale;
            int count = strike.broke ? 26 : critical ? 16 : 9;
            ToyWorld.Sparks(strike.point, strike.normal, chips[strike.surface], count, 2.2f * scale, 0.035f * scale, 0.6f);
            for (int i = 0; i < (strike.broke ? 6 : 2); i++)
                ToyWorld.Puff(strike.point, (strike.normal + Random.insideUnitSphere * 0.6f) * (0.6f * scale), dusts[strike.surface], (strike.broke ? 0.35f : 0.2f) * scale, 0.6f);
            ToyWorld.Light(strike.point, strike.normal, critical ? new Color(0.36f, 0.64f, 1f, 0.9f) : new Color(1f, 1f, 1f, 0.45f), (critical ? 0.9f : 0.5f) * scale, 0.15f);
            if (strike.surface != FortStrike.Nothing)
                ToyWorld.Mark(strike.point, strike.normal, 0.08f * scale);
        }

        private sealed class Gain
        {
            private GameObject root;
            private TextMeshPro text;
            private Material icon;
            private float age;
            public float Age => root == null || !root.activeSelf ? 9f : age;

            public void Show(Vector3 position, FortMat mat, int count)
            {
                float scale = ToyPlayer.Scale;
                if (root == null)
                {
                    root = new GameObject("Mats");
                    root.transform.SetParent(ToyWorld.Root, false);
                    icon = ToyKit.Blended(null, false);
                    OwnedAssets.Track(root, icon);
                    Transform picture = ToyKit.Quad("Icon", root.transform, icon).transform;
                    picture.localPosition = new Vector3(-0.09f, 0f, 0f);
                    picture.localScale = Vector3.one * 0.14f;
                    GameObject label = new GameObject("Text");
                    label.transform.SetParent(root.transform, false);
                    text = label.AddComponent<TextMeshPro>();
                    text.alignment = TextAlignmentOptions.Left;
                    text.rectTransform.sizeDelta = new Vector2(1f, 0.2f);
                    text.rectTransform.pivot = new Vector2(0f, 0.5f);
                    text.transform.localPosition = Vector3.zero;
                    text.fontSize = 1f;
                }
                icon.mainTexture = FortAssets.Picture(icons[(int)mat]);
                int have = Fort.Mats[(int)mat];
                text.color = Color.white;
                ToyPlayer.StyleText(text, $"+{count} <size=60%>{(have >= Fort.MostMats ? "MAX" : have.ToString())}</size>");
                root.transform.position = position;
                root.transform.localScale = Vector3.one * scale;
                root.SetActive(true);
                age = 0f;
            }

            public void Update()
            {
                if (root == null || !root.activeSelf)
                    return;
                age += Time.deltaTime;
                root.transform.position += Vector3.up * (Time.deltaTime * 0.35f * ToyPlayer.Scale);
                root.transform.rotation = Quaternion.LookRotation(root.transform.position - ToyPlayer.Camera.position);
                float left = Mathf.Clamp01(2.5f - age * 2.5f);
                text.alpha = left;
                icon.color = new Color(1f, 1f, 1f, left);
                if (age > 1f)
                    root.SetActive(false);
            }

            public void Remove()
            {
                if (root != null)
                    UnityEngine.Object.Destroy(root);
                root = null;
            }
        }

        private static readonly string[] icons = { "Mining/wood.png", "Mining/stone.png", "Mining/metal.png" };
        private static readonly Gain[] gains = { new Gain(), new Gain(), new Gain() };

        private static void ShowGain(Vector3 position, FortMat mat, int count)
        {
            Gain oldest = gains[0];
            foreach (Gain gain in gains)
                if (gain.Age > oldest.Age)
                    oldest = gain;
            oldest.Show(position, mat, count);
        }

        #endregion

        #region Weak point

        private struct WeakPoint
        {
            public GameObject root;
            public bool shown;
            public Collider collider;
            public Spot spot;
            public Vector3 point;
            public float movedAt;
            public int streak;
        }

        private static WeakPoint weak;

        private static bool OnWeakPoint(RaycastHit hit) => weak.shown && hit.collider == weak.collider && (hit.point - weak.point).sqrMagnitude < Mathf.Pow(WeakRadius * ToyPlayer.Scale, 2f);

        /// <summary>Puts it somewhere else on the same surface, next to where you hit.</summary>
        private static void MoveWeakPoint(RaycastHit hit, Spot spot)
        {
            if (hit.collider == null)
            {
                HideWeakPoint();
                return;
            }

            float scale = ToyPlayer.Scale;
            Vector3 point = hit.point, normal = hit.normal;
            Vector3 right = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.right : Vector3.up).normalized, up = Vector3.Cross(right, normal);
            for (int i = 0; i < 8; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f), away = Random.Range(0.25f, 0.45f) * scale * (i < 4 ? 1f : 0.5f);
                Vector3 from = hit.point + (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * away + hit.normal * (0.3f * scale);
                if (!hit.collider.Raycast(new Ray(from, -hit.normal), out RaycastHit found, 0.6f * scale) || Physics.Linecast(from, found.point + found.normal * 0.02f, HitMask, QueryTriggerInteraction.Ignore))
                    continue;
                point = found.point;
                normal = found.normal;
                break;
            }

            if (weak.root == null)
                BuildWeakPoint();
            weak.shown = true;
            weak.collider = hit.collider;
            weak.spot = spot;
            weak.point = point;
            weak.movedAt = Time.time;
            weak.root.transform.SetPositionAndRotation(point + normal * (0.02f * scale), Quaternion.LookRotation(-normal));
            weak.root.SetActive(true);
        }

        private static void BuildWeakPoint()
        {
            weak.root = new GameObject("Weak Point");
            weak.root.transform.SetParent(ToyWorld.Root, false);
            Part("Mining/ring.fnm", new Color32(46, 140, 255, 255), 0f);
            Part("Mining/cross.fnm", new Color32(150, 205, 255, 255), 0.002f);
            Part("Mining/dot.fnm", new Color32(255, 72, 28, 255), -0.004f, 0.45f);
        }

        private static void Part(string file, Color color, float depth, float size = 1f)
        {
            Transform part = new GameObject("Part").transform;
            part.SetParent(weak.root.transform, false);
            part.localPosition = new Vector3(0f, 0f, depth);
            part.localScale = Vector3.one * size;
            Material material = new Material(ToyPlayer.UnlitShader) { color = color };
            material.SetFloat("_Cull", 0f);
            OwnedAssets.Track(part.gameObject, material);
            FortAssets.Model(file, model =>
            {
                if (part == null)
                    return;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = model.mesh;
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            });
        }

        private static void UpdateWeakPoint()
        {
            if (!weak.shown)
                return;
            float age = Time.time - weak.movedAt;
            if (age > WeakTime || weak.collider == null || !weak.collider.enabled || !weak.collider.gameObject.activeInHierarchy || weak.root == null)
            {
                HideWeakPoint();
                return;
            }
            float pop = Mathf.Lerp(1.8f, 1f, age * 6f), pulse = 1f + Mathf.Sin(age * 9f) * 0.06f;
            weak.root.transform.localScale = Vector3.one * (pop * pulse * ToyPlayer.Scale);
        }

        private static void HideWeakPoint()
        {
            weak.shown = false;
            weak.collider = null;
            weak.spot = null;
            weak.streak = 0;
            if (weak.root != null)
                weak.root.SetActive(false);
        }

        private static void RemoveWeakPoint()
        {
            HideWeakPoint();
            if (weak.root != null)
                UnityEngine.Object.Destroy(weak.root);
            weak.root = null;
        }

        #endregion
    }
}
