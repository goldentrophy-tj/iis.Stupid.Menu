/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortLoot.cs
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
using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Fortnite
{
    public enum FortLootKind : byte { Item, Ammo, Mats }

    /// <summary>One thing on the ground.</summary>
    public sealed class FortDrop
    {
        public int owner;
        public ushort id;
        public FortLootKind kind;
        /// <summary>For items. Null when you do not have the mod that makes it.</summary>
        public FortItemDef def;
        public string item;
        /// <summary>FortAmmo or FortMat for the other two kinds.</summary>
        public byte type;
        public int count, loaded;
        public Vector3 position, velocity;

        internal Transform body, model, glow, pool;
        internal bool resting, bounced;
        internal float born, touchAt, askAt;
    }

    /// <summary>What chests and players put on the ground, and picking it up.</summary>
    public static class FortLoot
    {
        /// <summary>You put something on the ground.</summary>
        public static event Action<FortDrop> Dropped;
        /// <summary>You want something of someone else. Its owner answers with Answer.</summary>
        public static event Action<int, ushort> Asked;
        /// <summary>Something of yours is gone: owner, id, and who has it now, or -1 for nobody.</summary>
        public static event Action<int, ushort, int> Taken;

        public static readonly List<FortDrop> Drops = new List<FortDrop>();

        private const int Most = 120;
        private const float Gravity = 9.81f, TouchRange = 0.375f, GrabRange = 0.4f, DropDelay = 10f;
        private const string Folder = "Chests/";
        private static readonly string[] ammoNames = { "light", "medium", "heavy", "shells", "rockets" }, matNames = { "wood", "stone", "metal" };
        private static readonly Color32[] rarities =
        {
            new Color32(160, 144, 128, 255), new Color32(98, 179, 69, 255), new Color32(44, 120, 255, 255), new Color32(153, 39, 255, 255), new Color32(255, 135, 0, 255)
        };
        private static readonly Color32 plain = new Color32(200, 200, 200, 255);

        private static Transform root;
        private static string label;
        private static FortDrop labeled;
        private static int labeledCount, nextCheck;
        private static float stickHeld;
        private static MaterialPropertyBlock paint;

        #region Rolling
        /// <summary>The loot of one chest. The numbers are from the loot tables of the game files.</summary>
        public static List<FortDrop> Roll(FortChestKind chest)
        {
            List<FortDrop> loot = new List<FortDrop>();
            if (chest == FortChestKind.AmmoBox)
            {
                int first = Pick(ammoBox, -1);
                loot.Add(Ammo(first));
                loot.Add(Ammo(Pick(ammoBox, first)));
                return loot;
            }

            bool rare = chest == FortChestKind.Rare;
            FortItemDef gun = Pick(true, rare ? FortRarity.Rare : FortRarity.Common) ?? Pick(true, FortRarity.Common);
            if (gun != null)
                loot.Add(new FortDrop { def = gun, item = gun.id, count = 1, loaded = gun.magazine });
            loot.Add(Ammo(gun != null ? (int)gun.ammo : Pick(ammoBox, -1)));

            for (int i = 0; i < (rare ? 2 : 1); i++)
            {
                FortItemDef other = Pick(false, FortRarity.Common);
                loot.Add(other != null ? new FortDrop { def = other, item = other.id, count = Mathf.Max(1, Mathf.RoundToInt(other.stack / 3f)) } : Mats());
                loot.Add(Mats());
            }
            return loot;
        }

        private static readonly float[] ammoBox = { 0.5f, 3f, 1f, 0.5f, 0.75f }, mats = { 1f, 0.75f, 0.5f };

        private static int Pick(float[] weights, int not)
        {
            float total = 0f;
            for (int i = 0; i < weights.Length; i++)
                total += i == not ? 0f : weights[i];
            float at = Random.value * total;
            int last = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                if (i == not)
                    continue;
                last = i;
                at -= weights[i];
                if (at < 0f)
                    break;
            }
            return last;
        }

        private static FortItemDef Pick(bool gun, FortRarity least)
        {
            float total = 0f;
            foreach (FortItemDef def in Fort.Items.Values)
                if (Fits(def, gun, least))
                    total += def.weight;
            float at = Random.value * total;
            FortItemDef last = null;
            foreach (FortItemDef def in Fort.Items.Values)
            {
                if (!Fits(def, gun, least))
                    continue;
                last = def;
                at -= def.weight;
                if (at < 0f)
                    break;
            }
            return last;
        }

        private static bool Fits(FortItemDef def, bool gun, FortRarity least) => def.weight > 0f && def.kind == FortItemKind.Gun == gun && def.rarity >= least;

        private static FortDrop Ammo(int type) => new FortDrop
        {
            kind = FortLootKind.Ammo,
            type = (byte)type,
            count = type == 0 ? 20 : type == 1 ? 10 + 4 * Random.Range(0, 3) : type == 2 ? 6 : type == 3 ? 4 : 2
        };

        private static FortDrop Mats() => new FortDrop { kind = FortLootKind.Mats, type = (byte)Pick(mats, -1), count = 30 };
        #endregion

        #region Dropping
        public static void Drop(FortItem item, Vector3 position, Vector3 velocity)
        {
            if (item?.def != null && item.count > 0)
                Throw(new FortDrop { def = item.def, item = item.def.id, count = item.count, loaded = item.loaded }, position, velocity, DropDelay);
        }

        public static void DropAll(List<FortItem> items, Vector3 position)
        {
            for (int i = 0; i < items.Count; i++)
                Drop(items[i], position, Quaternion.Euler(0f, 360f * i / items.Count, 0f) * new Vector3(0f, 2f, 1.2f));
        }

        /// <summary>All your ammo and materials, for when you die.</summary>
        public static void DropCounts(Vector3 position)
        {
            for (int i = 0; i < Fort.Ammo.Length + Fort.Mats.Length; i++)
            {
                bool ammo = i < Fort.Ammo.Length;
                int type = ammo ? i : i - Fort.Ammo.Length;
                int[] all = ammo ? Fort.Ammo : Fort.Mats;
                if (all[type] <= 0)
                    continue;
                Throw(new FortDrop { kind = ammo ? FortLootKind.Ammo : FortLootKind.Mats, type = (byte)type, count = all[type] }, position, Quaternion.Euler(0f, 45f * i + 20f, 0f) * new Vector3(0f, 1.6f, 0.8f), DropDelay);
                all[type] = 0;
            }
            Fort.AddMats(FortMat.Wood, 0);
        }

        /// <summary>Puts something of yours on the ground for everyone.</summary>
        internal static void Throw(FortDrop drop, Vector3 position, Vector3 velocity, float untouched)
        {
            if (!Fort.Chests || !ToyWorld.Exists)
                return;
            drop.owner = Fort.Me;
            drop.id = Fort.NextId();
            drop.position = position;
            drop.velocity = velocity;
            Make(drop);
            drop.touchAt = Time.time + untouched;
            Dropped?.Invoke(drop);
        }

        /// <summary>Shows something another player dropped. item is the id of an item, type the ammo or material.</summary>
        public static void Place(int owner, ushort id, FortLootKind kind, string item, byte type, int count, int loaded, Vector3 position, Vector3 velocity)
        {
            if (!Fort.Chests || !ToyWorld.Exists || Find(owner, id) != null || (kind == FortLootKind.Ammo && type >= ammoNames.Length) || (kind == FortLootKind.Mats && type >= matNames.Length))
                return;
            FortItemDef def = null;
            if (kind == FortLootKind.Item && item != null)
                Fort.Items.TryGetValue(item, out def);
            Make(new FortDrop { owner = owner, id = id, kind = kind, item = item, def = def, type = type, count = Mathf.Clamp(count, 1, 999), loaded = def == null ? 0 : Mathf.Clamp(loaded, 0, def.magazine), position = position, velocity = velocity });
        }

        private static FortDrop Find(int owner, ushort id)
        {
            foreach (FortDrop drop in Drops)
                if (drop.id == id && drop.owner == owner)
                    return drop;
            return null;
        }

        private static void Make(FortDrop drop)
        {
            if (Drops.Count >= Most)
                Lose(Drops[0]);
            if (root == null)
            {
                root = new GameObject("Fortnite Loot").transform;
                root.SetParent(ToyWorld.Root, false);
            }
            drop.born = Time.time;
            drop.body = new GameObject("Loot").transform;
            drop.body.SetParent(root, false);
            drop.body.position = drop.position;
            drop.model = new GameObject("Model").transform;
            drop.model.SetParent(drop.body, false);

            if (drop.kind != FortLootKind.Item)
                FortAssets.Spawn($"{Folder}{(drop.kind == FortLootKind.Ammo ? ammoNames[drop.type] : matNames[drop.type])}.fnm", drop.model);
            else
                drop.def?.model?.Invoke(drop.model);

            Color32 color = ColorOf(drop);
            drop.glow = Shine("Glow", drop.body, color, drop.kind == FortLootKind.Item ? 0.55f : 0.35f, 0.35f);
            drop.pool = Shine("Pool", drop.body, color, drop.kind == FortLootKind.Item ? 0.6f : 0.4f, 0.5f);
            drop.pool.localRotation = Quaternion.Euler(90f, 0f, 0f);
            drop.pool.gameObject.SetActive(false);
            Drops.Add(drop);
        }

        internal static Transform Shine(string name, Transform parent, Color color, float size, float strength)
        {
            MeshRenderer renderer = ToyKit.Quad(name, parent, ToyKit.Glow);
            paint ??= new MaterialPropertyBlock();
            color.a = strength;
            paint.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(paint);
            renderer.transform.localScale = Vector3.one * size;
            return renderer.transform;
        }

        private static Color32 ColorOf(FortDrop drop) => drop.def != null ? rarities[(int)drop.def.rarity] : plain;
        #endregion

        #region Picking up
        /// <summary>Someone wants something of yours. The first one gets it.</summary>
        public static void Answer(ushort id, int actor)
        {
            FortDrop drop = Find(Fort.Me, id);
            if (drop == null)
                return;
            Take(drop.owner, id, actor);
            Taken?.Invoke(drop.owner, id, actor);
        }

        /// <summary>The owner said who gets it. You get it when that is you, and everyone else sees it go.</summary>
        public static void Take(int owner, ushort id, int by)
        {
            FortDrop drop = Find(owner, id);
            if (drop == null)
                return;
            Remove(drop);
            if (by == Fort.Me)
                Receive(drop);
        }

        public static void Remove(int owner, ushort id) => Take(owner, id, -1);

        /// <summary>Owners that leave take the things on the ground with them.</summary>
        public static void RemoveFrom(int owner)
        {
            for (int i = Drops.Count - 1; i >= 0; i--)
                if (Drops[i].owner == owner)
                    Remove(Drops[i]);
        }

        public static void Clear()
        {
            while (Drops.Count > 0)
                Remove(Drops[Drops.Count - 1]);
            if (root != null)
                UnityEngine.Object.Destroy(root.gameObject);
            root = null;
            labeled = null;
            stickHeld = 0f;
        }

        private static void Remove(FortDrop drop)
        {
            Drops.Remove(drop);
            if (labeled == drop)
                labeled = null;
            if (drop.body != null)
                UnityEngine.Object.Destroy(drop.body.gameObject);
        }

        private static void Lose(FortDrop drop)
        {
            Remove(drop);
            if (drop.owner == Fort.Me)
                Taken?.Invoke(drop.owner, drop.id, -1);
        }

        private static bool HasRoom(FortDrop drop)
        {
            if (drop.kind == FortLootKind.Mats)
                return Fort.Mats[drop.type] < Fort.MostMats;
            if (drop.kind == FortLootKind.Ammo)
                return Fort.Ammo[drop.type] < 999;
            if (Fort.Held != null)
                return true;
            foreach (FortItem slot in Fort.Slots)
                if (slot == null || (slot.def == drop.def && slot.count < drop.def.stack))
                    return true;
            return false;
        }

        private static void Want(FortDrop drop)
        {
            if (Time.time < drop.askAt)
                return;
            drop.askAt = Time.time + 1f;
            if (drop.owner == Fort.Me)
                Answer(drop.id, Fort.Me);
            else
                Asked?.Invoke(drop.owner, drop.id);
        }

        private static void Receive(FortDrop drop)
        {
            ToyPlayer.Vibrate(true, 0.5f, 0.06f);
            if (drop.kind == FortLootKind.Ammo)
            {
                Fort.AddAmmo((FortAmmo)drop.type, drop.count);
                FortAssets.Play($"{Folder}ammo.ogg", drop.position, 0.6f);
                return;
            }
            if (drop.kind == FortLootKind.Mats)
            {
                Fort.AddMats((FortMat)drop.type, drop.count);
                FortAssets.Play($"{Folder}{matNames[drop.type]}.ogg", drop.position, 0.6f);
                return;
            }
            if (drop.def == null)
                return;

            FortItem item = new FortItem { def = drop.def, count = drop.count, loaded = drop.loaded };
            FortAssets.Play($"{Folder}pickup{Random.Range(1, 3)}.ogg", drop.position, 0.7f);
            bool gotNew = Array.IndexOf(Fort.Slots, null) >= 0;
            if (Fort.Give(item))
            {
                int slot = Array.FindLastIndex(Fort.Slots, other => other != null && other.def == item.def);
                if (gotNew && Fort.Held == null && !Fort.Mining && slot >= 0)
                    Fort.Select(slot + 1);
                return;
            }

            Vector3 up = Vector3.up * 1.5f;
            FortItem held = Fort.Held;
            if (item.count < drop.count || held == null)
            {
                Drop(item, drop.position + Vector3.up * 0.1f, up);
                return;
            }
            Fort.Slots[Fort.Selected - 1] = item;
            Fort.Select(Fort.Selected);
            Drop(held, drop.position + Vector3.up * 0.1f, up);
        }
        #endregion

        #region Every frame
        /// <summary>grab is true in the frame the left grip closes. True when it took something.</summary>
        internal static void Update(bool grab)
        {
            float scale = ToyPlayer.Scale, now = Time.time, delta = Mathf.Min(Time.deltaTime, 0.05f);
            Vector3 left = ToyPlayer.Finger(true), right = ToyPlayer.Finger(false), head = ToyPlayer.Head, eyes = ToyPlayer.Camera.position;
            Vector3 body = head + Vector3.down * (0.35f * scale);
            float touch = TouchRange * TouchRange * scale * scale, reach = GrabRange * GrabRange * scale * scale, closest = reach * 6f;
            FortDrop near = null;

            for (int i = Drops.Count - 1; i >= 0; i--)
            {
                FortDrop drop = Drops[i];
                if (!drop.resting && !Fall(drop, delta, now))
                    continue;

                float far = (drop.position - eyes).sqrMagnitude;
                bool visible = far < 1600f;
                if (drop.body.gameObject.activeSelf != visible)
                    drop.body.gameObject.SetActive(visible);
                if (!visible)
                    continue;
                if (far < 400f)
                {
                    float bob = drop.resting ? Mathf.Sin((now + drop.id) * 2f) * 0.015f : 0f;
                    Vector3 up = new Vector3(0f, drop.resting ? 0.17f + bob : 0.05f, 0f), glow = drop.position + up;
                    drop.model.SetLocalPositionAndRotation(up, Quaternion.Euler(0f, (now * 45f + drop.id * 71f) % 360f, 0f));
                    drop.glow.SetPositionAndRotation(glow, Quaternion.LookRotation(glow - eyes));
                }

                if (!Fort.Alive || drop.kind == FortLootKind.Item && drop.def == null)
                    continue;
                float hand = (drop.position + Vector3.up * 0.15f - left).sqrMagnitude;
                if (drop.kind == FortLootKind.Item)
                {
                    if (hand < closest)
                    {
                        closest = hand;
                        near = drop;
                    }
                }
                else if (now > drop.touchAt && now > drop.born + 0.4f && now > drop.askAt && HasRoom(drop)
                    && (hand < touch || (drop.position - right).sqrMagnitude < touch || (drop.position - body).sqrMagnitude < touch))
                    Want(drop);
            }

            if (near != null)
                ShowLabel(near, scale, closest < reach);
            if (grab && near != null && closest < reach)
            {
                if (!HasRoom(near))
                    ToyWorld.Say(near.position + Vector3.up * 0.45f, "Inventory full", Color.white, 0.4f * scale);
                else if (Fort.TakeGrip("Loot"))
                    Want(near);
            }

            CheckGround();
            DropHeld(delta, scale);
        }

        private static bool Fall(FortDrop drop, float delta, float now)
        {
            drop.velocity += Vector3.down * (Gravity * delta);
            Vector3 move = drop.velocity * delta;
            float length = move.magnitude;
            if (length > 0.0001f && Physics.SphereCast(drop.position, 0.04f, move / length, out RaycastHit hit, length, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
            {
                drop.position = hit.point + hit.normal * 0.045f;
                bool floor = hit.normal.y > 0.5f;
                if (floor && !drop.bounced)
                    FortAssets.Play($"{Folder}land.ogg", drop.position, 0.35f);
                if (floor && (drop.bounced || drop.velocity.y > -1.5f))
                {
                    drop.position = hit.point;
                    drop.velocity = Vector3.zero;
                    drop.resting = true;
                    drop.pool.gameObject.SetActive(true);
                    drop.pool.localPosition = Vector3.up * 0.015f;
                    drop.pool.rotation = Quaternion.LookRotation(-hit.normal);
                }
                else
                    drop.velocity = Vector3.Reflect(drop.velocity, hit.normal) * 0.3f;
                drop.bounced |= floor;
                drop.born = now;
            }
            else
                drop.position += move;
            drop.body.position = drop.position;

            if (now - drop.born < 8f)
                return true;
            Lose(drop);
            return false;
        }

        // The ground can go away when it was a building
        private static void CheckGround()
        {
            if (Drops.Count == 0)
                return;
            FortDrop drop = Drops[nextCheck++ % Drops.Count];
            if (!drop.resting || Physics.Raycast(drop.position + Vector3.up * 0.1f, Vector3.down, 0.2f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                return;
            drop.resting = drop.bounced = false;
            drop.born = Time.time;
            drop.pool.gameObject.SetActive(false);
        }

        private static void ShowLabel(FortDrop drop, float scale, bool ready)
        {
            if (labeled != drop || labeledCount != drop.count)
            {
                labeled = drop;
                labeledCount = drop.count;
                label = drop.count > 1 ? $"{drop.def.name} x{drop.count}" : drop.def.name;
            }
            FortPrompts.Show(drop.position + Vector3.up * (0.42f * scale), "LG", label, ready, ColorOf(drop));
        }

        private static void DropHeld(float delta, float scale)
        {
            Vector2 stick = ToyPlayer.Stick(true);
            FortItem held = Fort.Held;
            if (held == null || Fort.Mode != FortMode.Combat || Fort.Busy || !Fort.Alive || stick.y > -0.75f || Mathf.Abs(stick.x) > 0.4f)
            {
                stickHeld = 0f;
                return;
            }
            float before = stickHeld;
            stickHeld += delta;
            if (before >= 0.5f || stickHeld < 0.5f)
                return;
            ToyPlayer.Hand(false, out Vector3 hand, out Quaternion _);
            Vector3 forward = ToyPlayer.Forward;
            forward.y = 0f;
            Fort.Slots[Fort.Selected - 1] = null;
            Fort.Select(Fort.Selected);
            Drop(held, hand, forward.normalized * (1.8f * scale) + Vector3.up);
            FortAssets.Play($"{Folder}drop.ogg", hand, 0.6f);
        }
        #endregion
    }
}
