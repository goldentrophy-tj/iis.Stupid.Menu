/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/Fort.cs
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
using iiMenu.Extensions;
using iiMenu.Libraries.Networking;
using Photon.Pun;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Fortnite
{
    public enum FortMat : byte { Wood, Stone, Metal }
    public enum FortAmmo : byte { Light, Medium, Heavy, Shells, Rockets }
    public enum FortRarity : byte { Common, Uncommon, Rare, Epic, Legendary }
    public enum FortItemKind : byte { Gun, Throwable, Trap, Heal }
    public enum FortMode : byte { Combat, Build, Edit, Drive }

    public struct FortHit
    {
        /// <summary>Damage to players, and to buildings and cars.</summary>
        public float damage, structure;
        public Vector3 point, push;
        public bool head, pickaxe, blast;
        /// <summary>Actor number of who did it, 0 for nobody.</summary>
        public int from;
        public string weapon;
    }

    /// <summary>Anything of the Fortnite mods that is not a player and can be hit: buildings, cars, chests, map objects that can be mined.</summary>
    public interface IFortTarget
    {
        void Hit(FortHit hit);
    }

    /// <summary>Something of the Fortnite mods that gives materials when a pickaxe hits it.</summary>
    public interface IFortMined
    {
        FortMat Mined { get; }
    }

    /// <summary>What an item is. Whoever makes the item adds it with Fort.Add.</summary>
    public sealed class FortItemDef
    {
        public string id, name, icon;
        public FortItemKind kind;
        public FortRarity rarity;
        public FortAmmo ammo;
        public int magazine, stack = 1;
        /// <summary>How often chests roll it. 0 is never.</summary>
        public float weight = 1f;
        /// <summary>The look in a hand or on the ground, grip at zero and +Z forward. It fills in when the download is done.</summary>
        public Func<Transform, GameObject> model;
        /// <summary>Runs once when it is taken in the hand, every frame while it is there, and once when it is put away.</summary>
        public Action<FortItem> equip, hold, unequip;
    }

    public sealed class FortItem
    {
        public FortItemDef def;
        public int count = 1, loaded;
    }

    /// <summary>One other player who has the Fortnite networking on. Only the networking fills these in.</summary>
    public sealed class FortPlayer
    {
        public int actor;
        public VRRig rig;
        public bool healthOn, alive = true;
        public float health = 100f, shield;
    }

    /// <summary>What the Fortnite mods share. Every one of them works alone, and they only know each other through this.</summary>
    public static class Fort
    {
        /// <summary>Size of the things next to the real Fortnite, since a gorilla is about half as tall as a Fortnite character.</summary>
        public const float World = 0.5f;
        public const string Sounds = "Network Fortnite Sounds";

        /// <summary>True while something of another player is worked on. They send their own sounds, so yours only sends yours.</summary>
        public static bool Guest;
        public static string Shared => Guest ? null : Sounds;

        private static readonly HashSet<string> on = new HashSet<string>();

        public static bool Building => on.Contains("Building");
        public static bool Guns => on.Contains("Guns");
        public static bool Health => on.Contains("Health");
        public static bool Mining => on.Contains("Mining");
        public static bool Chests => on.Contains("Chests");
        public static bool Car => on.Contains("Car");
        public static bool Networked => on.Contains("Networking");

        /// <summary>Call it from the enable and disable methods of a mod.</summary>
        public static void Set(string feature, bool enabled)
        {
            if (enabled)
            {
                on.Add(feature);
                ToyWorld.Use("Fortnite " + feature);
            }
            else
            {
                on.Remove(feature);
                ToyWorld.Drop("Fortnite " + feature);
            }
            if (on.Count == 0)
                Reset();
            Changed?.Invoke();
        }

        /// <summary>Something the HUD shows is different now.</summary>
        public static event Action Changed;

        private static void Reset()
        {
            Mode = FortMode.Combat;
            Array.Clear(Slots, 0, Slots.Length);
            Array.Clear(Mats, 0, Mats.Length);
            Array.Clear(Ammo, 0, Ammo.Length);
            Selected = 0;
            UseText = null;
        }

        #region For the HUD
        /// <summary>What the building mod has selected: 0 wall, 1 floor, 2 stair, 3 roof.</summary>
        public static int BuildPiece;
        public static FortMat BuildMat;

        /// <summary>How far opening a chest or using an item is, 0 to 1. The ring is only there while UseText is not empty.</summary>
        public static float UseProgress;
        public static string UseText;

        /// <summary>Where the held item shoots from, +Z forward. Without it the reticle follows the right hand.</summary>
        public static Transform Muzzle;

        /// <summary>A line in the elimination feed.</summary>
        public static event Action<string> Fed;
        public static void Feed(string text) => Fed?.Invoke(text);

        /// <summary>You eliminated somebody.</summary>
        public static event Action<string> Eliminated;
        public static void TellEliminated(string name) => Eliminated?.Invoke(name);

        /// <summary>Something hurt you.</summary>
        public static event Action<FortHit> Hurt;
        #endregion

        #region Mode
        private static FortMode mode;
        public static event Action<FortMode, FortMode> ModeChanged;

        public static FortMode Mode
        {
            get => mode;
            set
            {
                if (mode == value)
                    return;
                FortMode before = mode;
                mode = value;
                ModeChanged?.Invoke(before, value);
                Changed?.Invoke();
            }
        }
        #endregion

        #region Materials and ammo
        public const int MostMats = 500;
        public static readonly int[] Mats = new int[3], Ammo = new int[5];

        /// <summary>Building is free until mining is on, and ammo never runs out until chests are on.</summary>
        public static bool InfiniteMats;
        public static bool FreeMats => InfiniteMats || !Mining;
        public static bool FreeAmmo => !Chests;

        public static void AddMats(FortMat mat, int count)
        {
            Mats[(int)mat] = Mathf.Clamp(Mats[(int)mat] + count, 0, MostMats);
            Changed?.Invoke();
        }

        public static bool SpendMats(FortMat mat, int count)
        {
            if (FreeMats)
                return true;
            if (Mats[(int)mat] < count)
                return false;
            AddMats(mat, -count);
            return true;
        }

        public static void AddAmmo(FortAmmo ammo, int count)
        {
            Ammo[(int)ammo] = Mathf.Clamp(Ammo[(int)ammo] + count, 0, 999);
            Changed?.Invoke();
        }

        /// <summary>Takes up to that much and says how much there was.</summary>
        public static int TakeAmmo(FortAmmo ammo, int count)
        {
            if (FreeAmmo)
                return count;
            int taken = Mathf.Min(count, Ammo[(int)ammo]);
            AddAmmo(ammo, -taken);
            return taken;
        }
        #endregion

        #region Left grip
        private static string gripUser;
        public static bool GripFree => gripUser == null;

        /// <summary>One squeeze of the left grip does one thing. The first who asks has it until it is let go. Ask last, when the hand is already in the right place.</summary>
        public static bool TakeGrip(string user) => (gripUser = gripUser ?? user) == user;
        #endregion

        #region Items
        public static readonly Dictionary<string, FortItemDef> Items = new Dictionary<string, FortItemDef>();
        public static readonly FortItem[] Slots = new FortItem[5];
        /// <summary>0 is the pickaxe, 1 to 5 are the slots.</summary>
        public static int Selected { get; private set; }

        public static FortItem Held => Selected > 0 ? Slots[Selected - 1] : null;

        public static void Add(FortItemDef def) => Items[def.id] = def;

        /// <summary>Puts it in the inventory. False when there is no room, and count is what is left of it then.</summary>
        public static bool Give(FortItem item)
        {
            foreach (FortItem slot in Slots)
                if (slot != null && slot.def == item.def && item.def.stack > 1)
                {
                    int moved = Mathf.Min(item.count, item.def.stack - slot.count);
                    slot.count += moved;
                    item.count -= moved;
                }
            int free = Array.IndexOf(Slots, null);
            if (item.count > 0 && free >= 0)
            {
                Slots[free] = new FortItem { def = item.def, count = item.count, loaded = item.loaded };
                item.count = 0;
            }
            Changed?.Invoke();
            return item.count <= 0;
        }

        /// <summary>Uses up some of a stack, and empties the slot when it was the last one.</summary>
        public static void Use(FortItem item, int count = 1)
        {
            item.count -= count;
            int slot = Array.IndexOf(Slots, item);
            if (item.count <= 0 && slot >= 0)
                Slots[slot] = null;
            Changed?.Invoke();
        }

        public static void Select(int slot)
        {
            Selected = Mathf.Clamp(slot, 0, Slots.Length);
            Changed?.Invoke();
        }

        /// <summary>Takes everything out and hands it over, for dropping it when you die.</summary>
        public static List<FortItem> Empty()
        {
            List<FortItem> all = new List<FortItem>();
            for (int i = 0; i < Slots.Length; i++)
            {
                if (Slots[i] != null)
                    all.Add(Slots[i]);
                Slots[i] = null;
            }
            Changed?.Invoke();
            return all;
        }

        private static FortItem inHand;
        private static int tickFrame;

        /// <summary>Every mod calls this from its method. It runs once a frame no matter how many do.</summary>
        public static void Tick()
        {
            if (tickFrame == Time.frameCount || !ToyPlayer.Ready)
                return;
            tickFrame = Time.frameCount;
            FortPrompts.Tick();
            if (!ToyPlayer.Grip(true))
                gripUser = null;
            if (mode == FortMode.Combat && !Busy)
                PickSlot();

            FortItem item = mode == FortMode.Combat && Alive ? Held : null;
            if (item != inHand)
            {
                inHand?.def.unequip?.Invoke(inHand);
                inHand = item;
                item?.def.equip?.Invoke(item);
            }
            item?.def.hold?.Invoke(item);
        }

        /// <summary>Set while an item needs the sticks for itself or can not be put away.</summary>
        public static bool Busy;
        private static bool stickOut;

        private static void PickSlot()
        {
            float stick = ToyPlayer.Stick(true).x;
            if (Mathf.Abs(stick) < 0.4f)
                stickOut = false;
            if (stickOut || Mathf.Abs(stick) < 0.75f)
                return;
            stickOut = true;
            int way = stick > 0f ? 1 : -1, slot = Selected;
            for (int i = 0; i <= Slots.Length; i++)
            {
                slot = (slot + way + Slots.Length + 1) % (Slots.Length + 1);
                if (slot == 0 ? Mining : Slots[slot - 1] != null)
                    break;
            }
            if (slot > 0 && Slots[slot - 1] == null)
                slot = 0;
            Select(slot);
        }
        #endregion

        #region Players
        public static int Me => PhotonNetwork.InRoom ? PhotonNetwork.LocalPlayer.ActorNumber : 0;
        /// <summary>The others with the networking on, by actor number. Empty without networking.</summary>
        public static readonly Dictionary<int, FortPlayer> Players = new Dictionary<int, FortPlayer>();

        /// <summary>The health mod writes these. Without it you are always alive.</summary>
        public static float MyHealth = 100f, MyShield;
        public static bool Alive = true;

        /// <summary>In infection the tagged can not hurt others, and the dead never can.</summary>
        public static bool CanAttack => Alive && !(Networked && IsTagged(iiMenu.Core.References.LocalRig));

        public static bool IsTagged(VRRig rig) => rig != null && PhotonNetwork.InRoom && iiMenu.Core.ManagerRegistry.GorillaGameManager is GorillaTagManager && rig.IsTagged();

        /// <summary>Set by the health mod. Everything that hurts you goes through HurtMe.</summary>
        public static Action<FortHit> HurtMeHandler;
        public static void HurtMe(FortHit hit)
        {
            HurtMeHandler?.Invoke(hit);
            Hurt?.Invoke(hit);
        }

        /// <summary>You hit another player. The networking listens to this, guns do not care who does.</summary>
        public static event Action<VRRig, FortHit> PlayerHit;
        public static event Action Died;
        public static void TellDied() => Died?.Invoke();

        /// <summary>What you had when you died, and where. The chests put it on the ground.</summary>
        public static event Action<Vector3, List<FortItem>> Dropped;
        public static void TellDropped(Vector3 position, List<FortItem> items) => Dropped?.Invoke(position, items);

        public static bool AimGuns;

        public static void HitPlayer(VRRig rig, FortHit hit)
        {
            if (!CanAttack)
                return;
            hit.from = Me;
            if (AimGuns)
                GunLibrary.ForceTarget(rig, true);
            PlayerHit?.Invoke(rig, hit);
        }

        /// <summary>Hurts whatever a collider belongs to, toys included. False when it is just the map.</summary>
        public static bool HitCollider(Collider collider, FortHit hit)
        {
            if (collider == null || !CanAttack)
                return false;
            hit.from = Me;
            IFortTarget target = collider.GetComponentInParent<IFortTarget>();
            if (target != null)
            {
                target.Hit(hit);
                return true;
            }
            IToyTarget toy = ToyWorld.TargetOf(collider);
            toy?.Hit(new ToyHit { point = hit.point, push = hit.push, damage = hit.damage, blast = hit.blast, melee = hit.pickaxe });
            return toy != null;
        }
        #endregion

        private static ushort lastId;
        /// <summary>Ids are only unique together with the actor number of the owner.</summary>
        public static ushort NextId() => ++lastId == 0 ? ++lastId : lastId;
    }
}
