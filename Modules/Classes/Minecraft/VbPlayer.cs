/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/VbPlayer.cs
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

using iiMenu.Modules.Classes.Minecraft.Blocks;
using iiMenu.Modules.Classes.Minecraft.Ground;
using iiMenu.Modules.Classes.Minecraft.Mobs;
using iiMenu.Modules.Classes.Minecraft.Play;
using iiMenu.Modules.Classes.Movement;
using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Categories;
using iiMenu.Patches.Locomotion;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Minecraft
{
    /// <summary>The rules of staying alive, without anything of the game in it.</summary>
    public sealed class VbBody
    {
        public const float Most = 20f, MostAir = 15f;
        // Effort is what Minecraft calls exhaustion: 4 of it cost one point of saturation, or of food when there is none left
        public const float DigEffort = 0.005f, HitEffort = 0.1f, HurtEffort = 0.1f;
        private const float MoveEffort = 0.1f, Tiring = 4f, FastHealEvery = 0.5f, FastHealMost = 6f, SlowHealEvery = 4f, SlowHealFrom = 18f, SlowHealEffort = 6f, StarveEvery = 4f, StarveTo = 1f, Filling = 1.2f, AirBack = 4f, BurnFor = 4f;

        public float Health = Most, Food = Most, Air = MostAir, Burning;
        /// <summary>Food you can not see. It goes first, and it heals fast while you are full.</summary>
        public float Saturation = 5f;
        public int Learned;
        /// <summary>What the enchanting table offers comes from this. It changes each time you enchant.</summary>
        public int Seed = VbMagic.Dice.Next();
        /// <summary>The levels of Respiration and Fire Protection you wear.</summary>
        public int Breath, Cool;
        public readonly VbEffects Effects = new VbEffects();
        private float tired, heal, starve, drown, scorch;

        /// <summary>The head is in water or magma.</summary>
        public bool Under { get; private set; }

        public bool Alive => Health > 0f;
        public int Level => LevelOf(Learned);
        /// <summary>How far it is to the next level, 0 to 1.</summary>
        public float ToNext => (Learned - Needed(Level)) / (float)(Needed(Level + 1) - Needed(Level));
        public static int Needed(int level) => level <= 16 ? level * (level + 6) : level <= 31 ? (level * (5 * level - 81) + 720) / 2 : (level * (9 * level - 325) + 4440) / 2;
        public static int LevelOf(int learned)
        {
            int level = (int)(learned < 353 ? Math.Sqrt(Math.Max(0, learned) + 9.0) - 3.0 : learned < 1508 ? 8.1 + Math.Sqrt(0.4 * (learned - 195.975)) : 325.0 / 18.0 + Math.Sqrt(2.0 / 9.0 * (learned - 54215.0 / 72.0)));
            return Needed(level + 1) <= learned ? level + 1 : Needed(level) > learned ? level - 1 : level;
        }

        /// <summary>Takes levels and leaves the bar as full as it is.</summary>
        public void Pay(int levels)
        {
            int left = Math.Max(0, Level - levels);
            Learned = levels > Level ? 0 : Needed(left) + (int)(ToNext * (Needed(left + 1) - Needed(left)));
        }

        /// <summary>Every level digs a little faster, up to a third.</summary>
        public float DigSpeed => 1f + Math.Min(Level, 15) * 0.022f;

        /// <summary>Gorillas jump and climb a lot, so only real falls hurt.</summary>
        public static float FallDamage(float meters) => meters > 5f ? (meters - 5f) * 1.5f : 0f;

        public void Hurt(float damage)
        {
            if (!Alive || !(damage > 0f))
                return;
            Health = Math.Max(0f, Health - damage);
            if (Health < 0.05f)
                Health = 0f;
            Work(HurtEffort);
        }

        /// <summary>What the effects of potions do in this time. Poison leaves half a heart.</summary>
        public void Feel(float seconds, Action<float, string> hurt)
        {
            Effects.Tick(seconds, out int poison, out int healed);
            Health = Math.Min(Most, Health + healed);
            for (; poison > 0 && Health > 1f; poison--)
                hurt(Math.Min(1f, Health - 1f), "Poison");
        }

        public void Work(float effort)
        {
            for (tired += effort; tired >= Tiring; tired -= Tiring)
                if (Saturation > 0f)
                    Saturation = Math.Max(0f, Saturation - 1f);
                else
                    Food = Math.Max(0f, Food - 1f);
        }

        public bool Eat(int food)
        {
            if (food <= 0 || Food >= Most - 0.01f)
                return false;
            Food = Math.Min(Most, Food + food);
            Saturation = Math.Min(Food, Saturation + food * Filling);
            return true;
        }

        public void Tick(float seconds, bool headUnder, bool inWater, bool inMagma, Action<float, string> hurt)
        {
            Under = headUnder;
            if (!Alive || !(seconds > 0f))
                return;
            Work(seconds * MoveEffort);
            bool fast = Food >= Most && Saturation > 0f;
            if (Health >= Most || Food < SlowHealFrom)
                heal = 0f;
            else if ((heal += seconds) >= (fast ? FastHealEvery : SlowHealEvery))
            {
                heal = 0f;
                float spent = fast ? Math.Min(Saturation, FastHealMost) : SlowHealEffort;
                Health = Math.Min(Most, Health + (fast ? spent / FastHealMost : 1f));
                Work(spent);
            }

            if (Food > 0f)
                starve = 0f;
            else if ((starve += seconds) >= StarveEvery)
            {
                starve = 0f;
                if (Health > StarveTo)
                    hurt(Math.Min(1f, Health - StarveTo), "Hunger");
            }

            if (!headUnder || Effects.Has(VbEffect.WaterBreathing) > 0)
            {
                Air = Math.Min(MostAir, Air + seconds * AirBack);
                drown = 0f;
            }
            else if ((Air = Math.Max(0f, Air - seconds / (Breath + 1))) <= 0f && (drown += seconds / (Breath + 1)) >= 1f)
            {
                drown = 0f;
                hurt(2f, "Drowning");
            }

            if (inMagma)
            {
                Burning = BurnFor * (1f - 0.15f * Cool);
                if ((scorch -= seconds) <= 0f)
                {
                    scorch = 0.5f;
                    hurt(3f, "Lava");
                }
                return;
            }
            scorch = 0f;
            if (inWater)
                Burning = 0f;
            if (Burning <= 0f)
                return;
            double left = Math.Ceiling(Burning);
            Burning = Math.Max(0f, Burning - seconds);
            left -= Math.Ceiling(Burning);
            if (left > 0)
                hurt((float)left, "Fire");
        }

        /// <summary>A new body that remembers what it learned. Dying costs half of it, unless you keep everything.</summary>
        public static VbBody After(VbBody old) => new VbBody { Learned = VbPlayer.KeepInventory ? old.Learned : old.Learned / 2, Seed = old.Seed };

        public void Write(BinaryWriter to)
        {
            to.Write(Health);
            to.Write(Food);
            to.Write(Air);
            to.Write(Learned);
        }

        public static VbBody Read(BinaryReader from)
        {
            VbBody body = new VbBody { Health = from.ReadSingle(), Food = from.ReadSingle(), Air = from.ReadSingle(), Learned = from.ReadInt32() };
            if (!(body.Health >= 0f && body.Health <= Most && body.Food >= 0f && body.Food <= Most && body.Air >= 0f && body.Air <= MostAir && body.Learned >= 0 && body.Learned < 10000000))
                throw new InvalidDataException("body");
            return body;
        }

        /// <summary>At the end of the save, where older ones have nothing.</summary>
        public void WriteMore(BinaryWriter to)
        {
            to.Write(Saturation);
            to.Write(tired);
            to.Write(Seed);
            Effects.Write(to);
        }

        public void ReadMore(BinaryReader from)
        {
            Saturation = from.ReadSingle();
            tired = from.ReadSingle();
            if (!(Saturation >= 0f && Saturation <= Most && tired >= 0f && tired < Tiring))
                throw new InvalidDataException("body");
            if (from.BaseStream.Position < from.BaseStream.Length)
                Seed = from.ReadInt32();
            if (from.BaseStream.Position < from.BaseStream.Length)
                Effects.Read(from);
        }
    }

    /// <summary>Your hands and your body in Minecraft: aiming, digging, placing, hitting, moving and staying alive.</summary>
    public static class VbPlayer
    {
        public const float Reach = 2.6f, MobReach = 2.2f;
        private const float RepeatPlace = 0.25f, RepeatBreak = 0.25f, EatTime = 1.2f, HitEvery = 0.5f, RespawnTime = 4f, PourTime = 4f, DrinkTime = 1.6f;
        // Parts of the whole pull and meters between the hands. A shorter pull than the least puts the arrow back
        internal const float LeastPull = 0.15f, StringRest = VbMesh.BowSize * VbMesh.StringAt, FullPull = 0.5f, StringNear = 0.12f;
        private const float ArrowSize = 0.6f;

        private sealed class Shot
        {
            public GameObject model;
            public Vector3 position, velocity;
            public float age, damage, fall = 7f;
            public ulong magic;
            /// <summary>A potion that breaks where it lands.</summary>
            public VbStack potion;
        }

        public struct Look
        {
            /// <summary>Mine is a part of the map that can be dug, and ground its cell.</summary>
            public bool any, map, mine;
            public Vector3Int cell, before, ground;
            public Vector3 point, normal;
            public float far;
        }

        public static VbBody Body = new VbBody();
        public static bool Alive => Body.Alive;
        public static float Health => Body.Health;
        public static float Food => Body.Food;
        public static float Air => Body.Air;
        public static int Level => Body.Level;
        /// <summary>What you asked for. The world that is open only follows it while this PC hosts.</summary>
        public static bool Creative;
        public static bool IsCreative => VbWorld.Creative;
        /// <summary>Invisible and without armour, so no creature notices you.</summary>
        public static bool Hidden => Body.Effects.Has(VbEffect.Invisibility) > 0 && VbBag.Armour == 0;
        /// <summary>Seconds until you are back.</summary>
        public static float RespawnIn => Alive ? 0f : Mathf.Max(0f, respawnAt - Time.time);
        /// <summary>How far eating or pulling the slinger is, 0 to 1.</summary>
        public static float Using { get; private set; }
        /// <summary>What right grip would do here, or null.</summary>
        public static string Hint { get; private set; }
        /// <summary>A bucket is on its way to the host.</summary>
        public static bool Waiting => pouring;
        public static Vector3Int? Home;
        public static bool KeepInventory;
        public static bool Vr => XRSettings.isDeviceActive;

        private static readonly Dictionary<int, float> dropSince = new Dictionary<int, float>(), askedDrop = new Dictionary<int, float>();
        private static readonly List<int> wanted = new List<int>();
        private static readonly List<Shot> shots = new List<Shot>();
        private static readonly Vector3[] edges = new Vector3[16];
        private static readonly Vector3[] stroke = new Vector3[2], grabbed = new Vector3[2];
        private static readonly bool[] climbing = new bool[2], stroked = new bool[2];
        internal static bool Climbs(bool left) => climbing[left ? 0 : 1];

        /// <summary>A block that was dug a bit and left.</summary>
        private struct Dent
        {
            public Vector3Int cell;
            public ushort with;
            public float dug, at;
        }

        private static readonly Dent[] dents = new Dent[6];
        private static readonly VbSwing[] swings = { new VbSwing(), new VbSwing() };
        private static readonly VbSwing.Ray ray = (from, way, reach) => Cast(from, way, reach, false);
        private static Look late;
        private static Vector3Int lateCell;
        private static float lateWorth, lateUntil, struckAt, dugAt, carried, steadyFrom, steadyUntil;
        private static bool lateLeft, steadyLeft, digMap;
        private static ushort swungWith;
        private static Vector3 steadyWay, steadyAt;

        private static Action<int, VbStack> before, mine;
        private static GameObject root, model, arrow;
        private static LineRenderer frame;
        private static GameObject cross;
        private static Material frameMaterial;
        private static VbMob lastHit;
        private static ushort shown;
        private static bool shines;
        internal static Look look;
        private static Vector3Int digging, broken, framed, pourCell;
        private static ushort digWith;
        private static float dug, brokeAt, nextDigSound, nextChip, nextHit, nextPlace, nextDrops, nextSpill, respawnAt, safeUntil, fell, lastHurtSound, mineDropsUntil, nextBreak;
        private static bool on, hadTrigger, hadGrip, placing, eating, pulling, strung, stickOut, hadBag, overUi, floating, pouring;
        private static int pullSlot, pullButtons, hadButtons, slotButtons;
        private static float pulled, pullFrom;
        private static Vector3 pullWay;
        private static VbStack pour;
        private static float pourAt, touchedAt, stoodAt;
        private static Vector3 lastBody, diedAt;
        private static float pickUntil;
        private static bool hadPick;

        #region On and off
        public static void Enable()
        {
            if (on)
                return;
            on = true;
            mine = Receive;
            before = VbWorld.Give;
            VbWorld.Give = mine;
            VbWorld.Changed += OnChanged;
            VbWorld.Cleared += OnCleared;
            VbWorld.DropAdded += OnDrop;
            VbWorld.DropGone += OnDropGone;
            VbWorld.Exploded += OnExploded;
            VbMobs.HurtPlayer += OnMob;
            if (!Alive)
                Body = VbBody.After(Body);

            root = new GameObject("iiMenu_VbPlayer");
            root.transform.SetParent(ToyWorld.Root, false);
            VbMusicPlay.Enable(root.transform);
            VbSignsPlay.Enable(root.transform);
            VbGearPlay.Enable(root.transform);
            VbBlasts.Enable();
            frameMaterial = new Material(ToyPlayer.SpriteShader);
            frame = new GameObject("Aim").AddComponent<LineRenderer>();
            frame.transform.SetParent(root.transform, false);
            frame.sharedMaterial = frameMaterial;
            frame.useWorldSpace = true;
            frame.positionCount = edges.Length;
            frame.widthMultiplier = 0.007f;
            frame.startColor = frame.endColor = new Color32(0, 0, 0, 210);
            frame.enabled = false;
            cross = Cross();
            fell = dug = 0f;
            lastBody = Vector3.zero;
            safeUntil = Time.time + 2f;
        }

        public static void Disable()
        {
            if (!on)
                return;
            on = Flying = false;
            VbMusicPlay.Disable();
            VbSignsPlay.Disable();
            VbGearPlay.Disable();
            VbBlasts.Disable();
            // Someone who came later may have wrapped this one, then Receive passes everything on
            if (VbWorld.Give == mine)
                VbWorld.Give = before;
            VbWorld.Changed -= OnChanged;
            VbWorld.Cleared -= OnCleared;
            VbWorld.DropAdded -= OnDrop;
            VbWorld.DropGone -= OnDropGone;
            VbWorld.Exploded -= OnExploded;
            VbMobs.HurtPlayer -= OnMob;
            if (pouring)
                EndPour(new VbStack(VbData.Bucket));
            StopWork();
            Float(false);
            climbing[0] = climbing[1] = false;
            foreach (Shot shot in shots)
                Object.Destroy(shot.model);
            shots.Clear();
            dropSince.Clear();
            askedDrop.Clear();
            lastHit = null;
            shown = 0;
            Hint = null;
            if (root != null)
                Object.Destroy(root);
            if (model != null)
                Object.Destroy(model);
            if (frameMaterial != null)
                Object.Destroy(frameMaterial);
            if (cross != null)
                Object.Destroy(cross.GetComponent<MeshFilter>().sharedMesh);
            root = model = null;
            VbWorld.Creative = false;
        }

        private static void Receive(int actor, VbStack stack)
        {
            if (!on || actor != VbWorld.Me())
            {
                before?.Invoke(actor, stack);
                return;
            }
            if (pouring && !stack.Empty && stack.id == pour.id)
                pouring = false;
            VbBag.Give(stack);
        }

        private static void OnCleared()
        {
            dropSince.Clear();
            askedDrop.Clear();
            StopWork();
        }
        #endregion

        public static void Update()
        {
            if (!on || !ToyPlayer.Ready || root == null)
                return;
            if (VbWorld.Hosting)
                VbWorld.Creative = Creative;

            float step = Mathf.Min(Time.deltaTime, 0.1f);
            if (References.Player.IsHandTouching(false))
                touchedAt = stoodAt = Time.time;
            if (References.Player.IsHandTouching(true))
                stoodAt = Time.time;
            VbOreTouch.Walk();
            Live(step);
            Drag(step);
            Move(step);
            PickSlot();
            ShowHeld();
            MoveShots(step);
            Drops();
            VbMusicPlay.Update();
            VbSignsPlay.Update();
            VbGearPlay.Update(step);
            VbBlasts.Update();
            if (pouring && Time.time > pourAt + PourTime)
                EndPour(new VbStack(VbData.Bucket));

            // Your body is not in the way of the keys that open the bag, so this works while the rest is busy
            bool bag = ToyPlayer.Primary(true) && menu == null && !Casting.Typing;
            if (bag && !hadBag && Alive)
                VbHud.Toggle();
            hadBag = bag;

            bool free = Alive && menu == null && !VbHud.IsOpen && !Casting.Typing && !ToyGrab.Busy[1];
            if (!free)
            {
                StopWork();
                hadTrigger = hadGrip = hadPick = true;
                pickUntil = 0f;
                hadButtons = 3;
                if (frame.enabled)
                    frame.enabled = false;
                if (cross.activeSelf)
                    cross.SetActive(false);
                Hint = null;
                swings[0].Reset();
                swings[1].Reset();
                return;
            }

            look = Aim(out Vector3 from, out Vector3 way);
            Frame();
            PlaceCross();
            Hint = VbVillagePlay.Hint() ?? VbVehiclesPlay.Hint(from, way, look.any ? look.far : Reach) ?? HintFor();
            bool trigger = ToyPlayer.Trigger(false) || Click(0), grip = ToyPlayer.Grip(false) || Click(1), pick = StickClick(false) && !joystickMenu || Click(2) && !MouseHands.enabled;
            if (pick && !hadPick)
                pickUntil = Time.time + 1f;
            hadPick = pick;
            if (Time.time < pickUntil && Pick(from, way))
                pickUntil = 0f;
            Work(trigger, step, from, way);
            if (!grip || hadGrip || climbing[1] || !VbVillagePlay.Use())
                Use(grip && !climbing[1] && !VbVehiclesPlay.Grip(grip, grip && !hadGrip, from, way, look.any ? look.far : Reach), step);
            Swing(trigger, step);
            hadTrigger = trigger;
            hadGrip = grip;
            hadButtons = LeftButtons;
        }

        /// <summary>The mouse only counts on desktop, while no menu, gun mod or camera wants it.</summary>
        private static bool Click(int which)
        {
            Mouse mouse = Mouse.current;
            if (Vr || mouse == null || Casting.Active || GunLibrary.GunSpawned || GunLibrary.lastGunSpawned)
                return false;
            UnityEngine.InputSystem.Controls.ButtonControl button = which == 0 ? mouse.leftButton : which == 1 ? mouse.rightButton : mouse.middleButton;
            if (button.wasPressedThisFrame)
                overUi = Cursor.lockState != CursorLockMode.Locked && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            return button.isPressed && !overUi;
        }

        /// <summary>Not while the ring opens with it, or when it is the same button as the first one.</summary>
        private static bool StickClick(bool left) => (left ? Controllers.leftJoystickClick : Controllers.rightJoystickClick) && !ToyPlayer.Primary(left) && !UtilityRing.Takes(left);

        /// <summary>Takes what you point at in the hand. False while the map has not said yet what it is.</summary>
        private static bool Pick(Vector3 from, Vector3 way)
        {
            VbStack found = default;
            if (VbVehiclesPlay.Aimed(from, way, look.any ? look.far : Reach) is VbVehicle ride)
                found = new VbStack(ride.Item);
            else if (Facing() is VbMob mob)
                found = new VbStack((ushort)(VbData.SpawnEgg + (int)mob.Kind));
            else if (look.mine)
            {
                if (!VbGround.Ask(look.ground, out VbGround.Answer map))
                    return false;
                found = new VbStack(VbData.ItemOf(map.block));
            }
            else if (look.any && !look.map)
                found = VbWorld.Block(VbWorld.Get(look.cell)) == VbData.ItemFrame && VbWorld.Boxes.TryGetValue(look.cell, out VbBox box) && !box.slots[0].Empty ? box.slots[0].With(1) : new VbStack(VbData.ItemAt(VbWorld.Get(look.cell)));
            if (!found.Empty && found.Item != null && VbBag.Pick(found, IsCreative))
                ToyPlayer.Vibrate(false, 0.3f, 0.03f);
            return true;
        }

        #region Aiming
        private static Look Aim(out Vector3 from, out Vector3 way)
        {
            float reach = Reach * Mathf.Max(1f, ToyPlayer.Scale);
            if (!Vr && TPC != null && Mouse.current != null)
            {
                Ray ray = MouseRay();
                way = ray.direction;
                from = ray.origin + way * Mathf.Max(0f, Vector3.Dot(ToyPlayer.Head - ray.origin, way));
            }
            else
            {
                ToyPlayer.Hand(false, out from, out Quaternion rotation);
                way = rotation * Vector3.forward;
            }
            ushort held = VbBag.HeldItem?.id ?? 0;
            return Cast(from, way, reach, held == VbData.Bucket || held == VbData.GlassBottle);
        }

        public static Ray MouseRay() => TPC.ScreenPointToRay(Cursor.lockState == CursorLockMode.Locked ? new Vector2(Screen.width, Screen.height) * 0.5f : Mouse.current.position.ReadValue());

        // shortcut: doors, torches and ladders count as their whole cell, use their real shape when aiming past them matters
        private static Look Cells(Vector3 from, Vector3 way, float reach, bool springs)
        {
            Look found = new Look { far = reach };
            Vector3 at = from / VbWorld.Cell;
            Vector3Int cell = Vector3Int.FloorToInt(at), last = cell;
            Vector3 next = default, each = default;
            Vector3Int turn = default;
            for (int i = 0; i < 3; i++)
            {
                turn[i] = way[i] > 0f ? 1 : -1;
                each[i] = Mathf.Abs(way[i]) < 1e-5f ? float.MaxValue : 1f / Mathf.Abs(way[i]);
                next[i] = Mathf.Abs(way[i]) < 1e-5f ? float.MaxValue : (way[i] > 0f ? cell[i] + 1 - at[i] : at[i] - cell[i]) * each[i];
            }
            float gone = 0f, most = reach / VbWorld.Cell;
            for (int i = 0; i < 64 && gone <= most; i++)
            {
                ushort value = VbWorld.Get(cell);
                if (!VbWorld.Open(value) || VbWorld.Block(value) == VbData.Fire || springs && value != 0 && VbWorld.Meta(value) == 0)
                {
                    if (VbData.Blocks[VbWorld.Block(value)].reach is Func<int, Bounds> part)
                    {
                        if (!Through(part(VbWorld.Meta(value)), (at - cell) * 16f, way, out float enters, out int front))
                            goto next;
                        // The side of the box it hits, which may be another one than that of the cell
                        if (enters > 0f)
                        {
                            gone = enters / 16f;
                            last = cell;
                            last[front] -= turn[front];
                        }
                    }
                    found.any = true;
                    found.cell = cell;
                    found.before = last;
                    found.normal = last - cell;
                    found.far = gone * VbWorld.Cell;
                    break;
                }
                next:
                last = cell;
                int axis = next.x < next.y ? next.x < next.z ? 0 : 2 : next.y < next.z ? 1 : 2;
                gone = next[axis];
                next[axis] += each[axis];
                cell[axis] += turn[axis];
            }
            found.point = from + way * found.far;
            return found;
        }

        private static int Widest(Vector3 way) => Mathf.Abs(way.x) > Mathf.Abs(way.y) ? Mathf.Abs(way.x) > Mathf.Abs(way.z) ? 0 : 2 : Mathf.Abs(way.y) > Mathf.Abs(way.z) ? 1 : 2;

        private static bool Through(Bounds box, Vector3 from, Vector3 way, out float first, out int front)
        {
            first = front = 0;
            float last = float.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                if (Mathf.Abs(way[i]) < 1e-5f)
                {
                    if (from[i] < box.min[i] || from[i] > box.max[i])
                        return false;
                    continue;
                }
                float a = (box.min[i] - from[i]) / way[i], b = (box.max[i] - from[i]) / way[i];
                if (Mathf.Min(a, b) > first)
                {
                    first = Mathf.Min(a, b);
                    front = i;
                }
                last = Mathf.Min(last, Mathf.Max(a, b));
            }
            return first <= last;
        }

        /// <summary>The first block or piece of map on a line.</summary>
        private static Look Cast(Vector3 from, Vector3 way, float reach, bool springs)
        {
            Look found = Cells(from, way, reach, springs);
            if (!Physics.Raycast(from, way, out RaycastHit hit, reach, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) || hit.distance > found.far - 0.02f)
                return found;
            Vector3Int beside = VbWorld.CellAt(hit.point + hit.normal * 0.03f);
            // The grid does not line up with the map, so a cell that is half in the ground moves out of it
            if (VbWorld.MapSolid(beside))
            {
                Vector3 off = hit.normal;
                int axis = Widest(off);
                Vector3Int push = default;
                push[axis] = off[axis] > 0f ? 1 : -1;
                beside += push;
            }
            found = new Look { any = true, map = true, cell = beside, before = beside, point = hit.point, normal = hit.normal, far = hit.distance };
            found.mine = VbGround.Hit(hit, out found.ground);
            return found;
        }

        /// <summary>Minecraft's crosshair, 9 pixels wide and one thick.</summary>
        private static GameObject Cross()
        {
            const float thin = 0.5f / 9f;
            GameObject made = new GameObject("Cross");
            made.transform.SetParent(root.transform, false);
            Mesh mesh = new Mesh { name = "iiMenu_VbCross" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -thin), new Vector3(-0.5f, thin), new Vector3(0.5f, thin), new Vector3(0.5f, -thin),
                new Vector3(-thin, thin), new Vector3(-thin, 0.5f), new Vector3(thin, 0.5f), new Vector3(thin, thin),
                new Vector3(-thin, -0.5f), new Vector3(-thin, -thin), new Vector3(thin, -thin), new Vector3(thin, -0.5f)
            };
            mesh.colors32 = Enumerable.Repeat(new Color32(255, 255, 255, 255), 12).ToArray();
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7, 8, 9, 10, 8, 10, 11 };
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            made.AddComponent<MeshRenderer>().sharedMaterial = frameMaterial;
            made.SetActive(false);
            return made;
        }

        private static void PlaceCross()
        {
            Transform eye = Vr || TPC == null ? ToyPlayer.Camera : TPC.transform;
            Vector3 way = look.point - eye.position;
            // As big from everywhere, and out of the wall it is on
            float size = way.magnitude * 0.035f;
            cross.transform.SetPositionAndRotation(look.point - way.normalized * (size * 0.7f), eye.rotation);
            cross.transform.localScale = Vector3.one * size;
            if (!cross.activeSelf)
                cross.SetActive(true);
        }

        private static void Frame()
        {
            bool place = look.map && Placeable(VbBag.HeldItem) && VbWorld.Open(VbWorld.Get(look.cell)) && !VbWorld.MapSolid(look.cell), show = look.any && (!look.map || place || look.mine);
            Vector3Int around = look.mine && !place ? look.ground : look.cell;
            if (frame.enabled != show)
            {
                frame.enabled = show;
                framed = around + Vector3Int.one;
            }
            if (!show || framed == around)
                return;
            framed = around;
            Vector3 middle = VbWorld.Middle(framed);
            const float half = VbWorld.Cell * 0.505f;
            // One line over all twelve edges
            const string path = "0132046267375154";
            for (int i = 0; i < edges.Length; i++)
            {
                int corner = path[i] - '0';
                edges[i] = middle + new Vector3((corner & 1) == 0 ? -half : half, (corner & 2) == 0 ? -half : half, (corner & 4) == 0 ? -half : half);
            }
            frame.SetPositions(edges);
        }

        private static bool Placeable(VbItem item) => item != null && (item.id < 256 || item.places != 0 || item.id == VbData.WaterBucket || item.id == VbData.MagmaBucket);

        private static string HintFor()
        {
            VbItem held = VbBag.HeldItem;
            if (look.any && !look.map && !ToyPlayer.Grip(true) && VbWorld.BlockAt(look.cell)?.hint is Func<int, VbItem, string> hint)
                return hint(VbWorld.Meta(VbWorld.Get(look.cell)), held);
            if (look.any && !look.map && !ToyPlayer.Grip(true))
                switch (VbWorld.Block(VbWorld.Get(look.cell)))
                {
                    case VbData.Door: return (VbWorld.Meta(VbWorld.Get(look.cell)) & 4) != 0 ? "Close" : "Open";
                    case VbData.Crate:
                    case VbData.EnderChest:
                    case VbData.Kiln: return "Open";
                    case VbData.Cake: return Food < VbBody.Most - 0.5f || IsCreative ? "Eat" : null;
                    case VbData.Workbench: return "Craft";
                    case VbData.Bedroll: return Home == look.cell ? null : "Wake up here";
                    case VbData.BlastKeg: return Lights(held) ? "Light" : null;
                }
            return VbBrewingPlay.Drinks(held) ? "Hold to drink" : held != null && held.food > 0 && Food < VbBody.Most - 0.5f ? "Hold to eat" : held != null && held.wear != VbWear.None && !Placeable(held) ? "Wear" : null;
        }

        private static bool Lights(VbItem held) => held != null && (held.id == VbData.Torch || held.id == VbData.Ember || held.id == VbData.Flint || held.id == VbData.FlintAndSteel);
        #endregion

        #region Digging and hitting
        private static void StopWork()
        {
            if (dug > 0f)
                VbMesh.Crack(digging, 0f);
            dug = Using = lateUntil = struckAt = 0f;
            Array.Clear(dents, 0, dents.Length);
            eating = placing = Idle = false;
            LetGo();
        }

        private static void Work(bool trigger, float step, Vector3 from, Vector3 way)
        {
            VbItem held = VbBag.HeldItem;
            if (held?.id == VbData.Slinger)
            {
                Sling(trigger, step, from, way);
                return;
            }
            if (!trigger)
            {
                nextBreak = 0f;
                // It is read while you aim, so digging starts at once
                if (look.mine && held != null && (held.tool != VbTool.None || held.ask != null || held.id < 256 && VbData.Blocks[held.id].stays != null))
                    VbGround.Ask(look.ground, out _);
                if (held != null && held.tool != VbTool.None)
                    VbGround.Ready(from);
                if (dug > 0f && Time.time > dugAt + VbSwing.Keep)
                    StopDig();
                return;
            }
            if (VbVehiclesPlay.Hit(from, way, look.any ? look.far : Reach))
                return;
            VbMob mob = VbMobs.Aim(from, way, Mathf.Min(MobReach * Mathf.Max(1f, ToyPlayer.Scale), look.any ? look.far : Reach), 0.08f, out float _);
            if (mob != null)
            {
                if (Time.time >= nextHit)
                    Strike(mob, way, 1f);
                return;
            }
            if (!hadTrigger && !look.any)
                VbSounds.Play("swing", from, 0.4f);
            VbGround.Answer map = default;
            // Swinging with the trigger held digs what was hit, not what the hand happens to point at
            if (Time.time < struckAt + 0.6f && !IsCreative)
            {
                if (!digMap || VbGround.Ask(digging, out map) && map.block != 0)
                    Dig(digging, step, late, map);
            }
            else if (look.mine)
            {
                if (VbGround.Ask(look.ground, out map) && map.block != 0)
                    Dig(look.ground, step, look, map);
                else if (dug > 0f)
                    StopDig();
            }
            else if (look.any && !look.map)
                Dig(look.cell, step, look);
            else if (dug > 0f)
                StopDig();
        }

        /// <summary>Leaves the block. What was dug stays for a while.</summary>
        private static void StopDig()
        {
            if (dug <= 0f)
                return;
            VbMesh.Crack(digging, 0f);
            int oldest = 0;
            for (int i = 1; i < dents.Length; i++)
                if (dents[i].at < dents[oldest].at)
                    oldest = i;
            dents[oldest] = new Dent { cell = digging, with = digWith, dug = dug, at = dugAt };
            dug = 0f;
        }

        private static void Begin(Vector3Int cell, ushort with)
        {
            if (cell == digging && with == digWith)
                return;
            StopDig();
            digging = cell;
            digWith = with;
            for (int i = 0; i < dents.Length; i++)
                if (dents[i].cell == cell && dents[i].with == with)
                {
                    dug = Time.time < dents[i].at + VbSwing.Keep ? dents[i].dug : 0f;
                    dents[i] = default;
                }
        }

        private static void Forget(Vector3Int cell)
        {
            if (dug > 0f && cell == digging)
            {
                VbMesh.Crack(cell, 0f);
                dug = 0f;
            }
            for (int i = 0; i < dents.Length; i++)
                if (dents[i].cell == cell)
                    dents[i] = default;
        }

        /// <summary>The map is set when it is a piece of the map and not a block.</summary>
        private static void Dig(Vector3Int cell, float seconds, Look at, VbGround.Answer map = default, bool hit = false, bool left = false)
        {
            VbBlock block = map.block != 0 ? VbData.Blocks[map.block] : VbWorld.BlockAt(cell);
            // A client waits for the host to say that it is gone
            if (block == null || cell == broken && Time.time < brokeAt + 1f || IsCreative && Time.time < nextBreak)
                return;
            if (map.block == 0)
                VbOreTouch.Touch(cell);
            VbItem held = VbBag.HeldItem;
            ushort with = held?.id ?? 0;
            Begin(cell, with);
            digMap = map.block != 0;
            dugAt = Time.time;
            float time = IsCreative ? 0f : VbData.DigTime(block, held, VbBag.Held.magic) / Body.DigSpeed;
            if (block.hardness < 0f && !IsCreative || time < 0f)
                return;
            dug += IsCreative ? 1f : seconds / Mathf.Max(time, 0.05f);
            string kind = VbSounds.Kind(block);
            if (hit || Time.time >= nextDigSound)
            {
                nextDigSound = Time.time + 0.26f;
                VbSounds.Play("dig_" + kind, VbWorld.Middle(cell), 0.6f);
                if (!hit)
                    ToyPlayer.Vibrate(false, 0.35f, 0.04f);
            }
            if (dug < 1f)
            {
                VbMesh.Crack(cell, dug, map.cover);
                if (hit || Time.time >= nextChip)
                {
                    nextChip = Time.time + 0.05f;
                    for (int i = hit ? 6 : 1; i > 0; i--)
                        VbMesh.Chip(at.point, at.normal, map.block != 0 ? VbWorld.Value(map.block) : VbWorld.Get(cell));
                }
                return;
            }
            Forget(cell);
            struckAt = 0f;
            broken = cell;
            brokeAt = Time.time;
            nextBreak = Time.time + RepeatBreak;
            if (!IsCreative)
            {
                Body.Work(VbBody.DigEffort);
                if (VbData.Harvests(block, held) && VbMagic.Level(VbBag.Held.magic, VbSpell.SilkTouch) == 0)
                    Learn(block.learn + Random.Range(0, block.learnMore + 1));
            }
            if (block.id == VbData.Fire)
                VbSounds.Play("fizz", VbWorld.Middle(cell), 0.5f);
            ToyPlayer.Vibrate(left, 0.9f, 0.07f);
            VbWorld.Do(new VbAction { kind = map.block != 0 ? VbAct.Mine : VbAct.Break, cell = cell, value = with, id = map.block, point = VbWorld.Middle(cell), magic = VbBag.Held.magic });
            if (!IsCreative && held != null && (held.tool != VbTool.None || VbGear.Cuts(block, held)))
                WearTool();
        }

        internal static void WearTool()
        {
            if (!VbBag.WearHeld())
                return;
            VbSounds.Play("break_wood", ToyPlayer.HandTransform(false).position, 0.7f);
            VbHud.Say("Your tool broke");
        }

        private static void Strike(VbMob mob, Vector3 way, float power, bool left = false)
        {
            nextHit = Time.time + HitEvery;
            VbItem held = VbBag.HeldItem;
            ulong magic = held != null && held.tool != VbTool.None ? VbBag.Held.magic : 0;
            float damage = (VbBrewingPlay.Blow(held?.damage ?? 1f) + VbMobs.Edge(magic, mob.Kind)) * power;
            lastHit = mob;
            VbSounds.Play("swing", mob.Center, 0.5f);
            ToyPlayer.Vibrate(left, 1f, 0.08f);
            // As fast as a sprint in Minecraft
            bool runs = Vector3.Dot(ToyPlayer.Velocity, Vector3.ProjectOnPlane(mob.Center - ToyPlayer.Head, Vector3.up).normalized) > 0.28f * VbGear.Unit;
            float push = VbGear.HitPush + 0.5f * VbGear.Unit * (VbMagic.Level(magic, VbSpell.Knockback) + (runs ? 1 : 0));
            VbWorld.Do(new VbAction { kind = VbAct.HitMob, id = mob.Id, value = held?.id ?? 0, amount = damage, point = mob.Center, push = Vector3.ProjectOnPlane(way, Vector3.up).normalized * push + Vector3.up * 1.6f, magic = magic });
            if (IsCreative)
                return;
            Body.Work(VbBody.HitEffort);
            if (held != null && held.tool != VbTool.None)
                WearTool();
        }

        /// <summary>Really hitting with a tool or a fist counts too, but not walking or climbing on your hands.</summary>
        private static void Swing(bool trigger, float step)
        {
            if (!Vr)
                return;
            float scale = ToyPlayer.Scale, now = Time.time;
            // The game throws the body off what a hand hits, and the next hit would miss
            Vector3 back = steadyAt - References.Player.transform.position;
            bool steady = now < steadyUntil;
            if (steady && VbSwing.Climbs(back, steadyWay, scale))
            {
                steadyUntil = 0f;
                steady = false;
                carried = 2f;
            }
            carried = VbSwing.Carry(carried, now < steadyUntil + 0.15f ? 0f : References.Player.AveragedVelocity.magnitude / scale, step);
            if (steady && !References.Player.IsHandTouching(steadyLeft))
                ToyPlayer.Push(Vector3.ClampMagnitude(back, 0.3f * scale) * 15f - ToyPlayer.Velocity);
            else if (steady && now < steadyFrom + 1f)
                steadyUntil = Mathf.Max(steadyUntil, now + 0.2f);
            VbGround.Answer map = default;
            if (now < lateUntil && !IsCreative && VbGround.Ask(lateCell, out map))
            {
                lateUntil = 0f;
                if (map.block != 0)
                    Dig(lateCell, lateWorth, late, map, true, lateLeft);
            }
            VbItem held = VbBag.HeldItem;
            bool tool = held != null && held.tool != VbTool.None;
            ushort with = held?.id ?? 0;
            if (with != swungWith || with == VbData.Slinger || eating)
            {
                swungWith = with;
                swings[0].Reset();
                swings[1].Reset();
                return;
            }
            Transform turn = References.Player.turnParent.transform;
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                VbSwing swing = swings[i];
                if (climbing[i] || ToyGrab.Busy[i] || left && tool)
                {
                    swing.Reset();
                    continue;
                }
                ToyPlayer.Hand(left, out Vector3 hand, out Quaternion rotation);
                Vector3 tip = tool ? VbMesh.HeldEnd(hand, rotation, scale) : hand;
                swing.Track(Quaternion.Inverse(turn.rotation) * (tip - turn.position) / scale, now);
                if (!swing.Ready)
                    continue;
                Vector3 move = turn.rotation * swing.Move * scale, velocity = turn.rotation * swing.Velocity, from = tip - move, way = velocity.normalized;
                float speed = velocity.magnitude, far = move.magnitude + VbSwing.Lead(tool) * scale;
                Look hit = default;
                // A tool in a hand that just held on to something is not swung
                bool free = tool ? now > touchedAt + 0.25f : carried < VbSwing.Still, found = free && VbSwing.Find(ray, tip, hand, move, velocity, scale, tool, ToyPlayer.Grip(left), carried, now - stoodAt, out hit);
                if (found)
                    far = Mathf.Clamp(Vector3.Dot(hit.point - from, way), 0f, far);
                if (free && speed > VbSwing.Fast)
                {
                    VbMob mob = VbMobs.Aim(from, way, far, 0.1f, out float _);
                    if (mob != null && Vector3.Dot(way, mob.Center - from) > 0f)
                    {
                        if (now < nextHit)
                            continue;
                        swing.Spend(now);
                        Strike(mob, way, Mathf.Clamp(speed / 5f, 0.6f, 1.3f), left);
                        continue;
                    }
                    if (VbVehiclesPlay.Hit(from, way, far))
                    {
                        swing.Spend(now);
                        continue;
                    }
                }
                if (!found)
                {
                    // The map takes a moment to answer, so ask before the hit
                    if (carried < VbSwing.Still && (hit = Cast(tip, way, 0.6f * scale, false)).mine)
                        VbGround.Ask(hit.ground, out _);
                    continue;
                }
                if (hit.map && !hit.mine || IsCreative)
                    continue;
                swing.Spend(now);
                if (!tool && hit.normal.y > -0.6f)
                {
                    steadyFrom = now;
                    steadyUntil = now + 0.4f;
                    steadyLeft = left;
                    steadyWay = hit.normal;
                    steadyAt = References.Player.transform.position;
                }
                ToyPlayer.Vibrate(left, 0.8f, 0.06f);
                Vector3Int cell = dug > 0f && hit.mine == digMap && VbSwing.Stays(hit.point, digging) ? digging : hit.mine ? hit.ground : hit.cell;
                late = hit;
                if (trigger)
                {
                    Begin(cell, with);
                    digMap = hit.mine;
                    struckAt = now;
                    nextDigSound = nextChip = 0f;
                    continue;
                }
                float worth = VbSwing.Worth(now - dugAt);
                if (!hit.mine || VbGround.Ask(cell, out map) && map.block != 0)
                    Dig(cell, worth, hit, hit.mine ? map : default, true, left);
                else
                {
                    lateCell = cell;
                    lateWorth = worth;
                    lateLeft = left;
                    lateUntil = now + 1f;
                }
            }
        }
        #endregion

        #region Slinger
        private static void Sling(bool trigger, float step, Vector3 from, Vector3 way)
        {
            StopDig();
            bool hold = trigger, start = trigger && !hadTrigger;
            if (Vr)
            {
                if (start && !pulling)
                    VbHud.Say("Pull the string back with your left hand");
                if (!pulling)
                    pullButtons = LeftButtons & ~hadButtons;
                hold = (LeftButtons & pullButtons) != 0;
                start = hold && !pulling && !ToyGrab.Busy[0] && !climbing[0] && !climbing[1] && !References.Player.IsHandTouching(true) && Time.time > touchedAt + 0.25f && AtString(from = Hand(false, out Quaternion turn), turn, Hand(true, out _), ToyPlayer.Scale, out pullFrom);
            }
            if (start && !pulling)
            {
                pulling = IsCreative || VbBag.Count(VbData.Thorn) > 0;
                Using = pulled = 0f;
                pullSlot = VbBag.Selected;
                if (!pulling)
                    VbHud.Say("You need arrows to shoot");
                else
                {
                    VbSounds.Play("frame_turn", from, 0.6f, 0.8f);
                    if (Vr)
                        strung = ToyGrab.Busy[0] = true;
                }
            }
            if (!pulling)
                return;
            if (hold)
            {
                int notch = (int)(Using * 8f);
                Using = Vr ? pulled : Mathf.Min(1f, Using + step / 0.9f);
                if ((int)(Using * 8f) > notch)
                    ToyPlayer.Vibrate(Vr, 0.15f + 0.35f * Using, 0.03f);
                return;
            }
            float power = Using;
            LetGo();
            Using = 0f;
            if (Vr)
            {
                from = arrow.transform.position;
                way = pullWay;
            }
            if (power < LeastPull || shots.Count >= 12 || !IsCreative && VbMagic.Level(VbBag.Held.magic, VbSpell.Infinity) == 0 && !VbBag.Take(VbData.Thorn, 1))
                return;
            GameObject thorn = Arrow(root.transform);
            thorn.transform.localScale = Vector3.one * ToyPlayer.Scale;
            shots.Add(new Shot { model = thorn, position = Vr ? from : from + way * (0.15f * ToyPlayer.Scale), velocity = way * (8f + 18f * power) + ToyPlayer.Velocity, damage = (2f + 6f * power) * VbMagic.Pull(VbBag.Held.magic), magic = VbBag.Held.magic });
            thorn.transform.SetPositionAndRotation(from, Quaternion.LookRotation(way));
            VbSounds.Play("throw", from, 0.8f, 1f / (Random.value * 0.4f + 1.2f) + power * 0.5f);
            ToyPlayer.Vibrate(false, 0.8f, 0.07f);
            if (Vr)
                ToyPlayer.Vibrate(true, 0.8f, 0.07f);
            if (!IsCreative)
                WearTool();
        }

        private static int LeftButtons => (ToyPlayer.Grip(true) ? 1 : 0) | (ToyPlayer.Trigger(true) ? 2 : 0);

        private static GameObject Arrow(Transform parent)
        {
            GameObject thorn = new GameObject("Thorn");
            thorn.transform.SetParent(parent, false);
            Transform look = VbMesh.ItemModel(VbData.Thorn, thorn.transform).transform;
            // The picture goes from the bottom left to the tip at the top right
            look.localRotation = Quaternion.Euler(0f, -90f, 0f) * Quaternion.Euler(0f, 0f, -45f);
            look.localScale = Vector3.one * ArrowSize;
            return thorn;
        }

        private static void LetGo()
        {
            pulling = false;
            if (strung)
                strung = ToyGrab.Busy[0] = false;
        }

        /// <summary>The middle of a closed hand.</summary>
        private static Vector3 Hand(bool left, out Quaternion rotation)
        {
            ToyPlayer.Hand(left, out Vector3 hand, out rotation);
            Vector3 fist = VbMesh.Fist;
            if (left)
                fist.x = -fist.x;
            return hand + rotation * fist * ToyPlayer.Scale;
        }

        /// <summary>True when the hand can take the string. It then starts from how far that is from the bow.</summary>
        internal static bool AtString(Vector3 bow, Quaternion rotation, Vector3 hand, float scale, out float start)
        {
            start = Mathf.Max(StringRest, (hand - bow).magnitude / scale);
            return (hand - (bow - rotation * Vector3.forward * (StringRest * scale))).sqrMagnitude < StringNear * StringNear * scale * scale;
        }

        /// <summary>How far the string is pulled, 0 to 1, and where the arrow goes: along the line between the hands.</summary>
        internal static float Pull(Vector3 bow, Quaternion rotation, Vector3 hand, float scale, float start, out Vector3 way)
        {
            Vector3 line = bow - hand;
            way = rotation * Vector3.forward;
            float pull = Vector3.Dot(line, way) <= 0f ? 0f : Mathf.Clamp01((line.magnitude / scale - start) / (FullPull - start));
            way = Vector3.Lerp(way, line.normalized, pull / LeastPull).normalized;
            return pull;
        }

        private static void ShowBow()
        {
            Transform bow = model.transform.GetChild(0);
            Vector3 fist = Hand(false, out Quaternion rotation), ahead = rotation * Vector3.forward, hand = fist;
            pullWay = ahead;
            pulled = 0f;
            if (strung)
                pulled = Pull(fist, rotation, hand = Hand(true, out _), ToyPlayer.Scale, pullFrom, out pullWay);
            else if (pulling)
                hand = fist - ahead * (Mathf.Lerp(StringRest, FullPull, pulled = Using) * ToyPlayer.Scale);
            bow.SetPositionAndRotation(fist, Quaternion.FromToRotation(ahead, pullWay) * rotation);
            Vector3 to = Vector3.Lerp(Vector3.back * VbMesh.StringAt, bow.InverseTransformPoint(hand), pulled / LeastPull);
            VbMesh.Bend(bow.gameObject, pulled, to);
            if (pulling && arrow == null)
                arrow = Arrow(model.transform);
            if (arrow == null)
                return;
            if (arrow.activeSelf != pulling)
                arrow.SetActive(pulling);
            arrow.transform.SetPositionAndRotation(bow.TransformPoint(to) + pullWay * (ArrowSize * 0.5f * ToyPlayer.Scale), bow.rotation);
        }

        /// <summary>Throws a potion a little above where you aim, as fast as in Minecraft.</summary>
        internal static void Hurl(VbStack potion)
        {
            Aim(out Vector3 from, out Vector3 way);
            GameObject bottle = new GameObject("Potion");
            bottle.transform.SetParent(root.transform, false);
            VbMesh.ItemModel(VbBrewing.Look(potion), bottle.transform).transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            Vector3 up = Quaternion.AngleAxis(-20f, Vector3.Cross(Vector3.up, way).normalized) * way;
            shots.Add(new Shot { model = bottle, position = from + way * (0.15f * ToyPlayer.Scale), velocity = up * (10f * VbWorld.Cell) + ToyPlayer.Velocity, fall = 20f * VbWorld.Cell, potion = potion });
            bottle.transform.SetPositionAndRotation(from, Quaternion.LookRotation(way));
            ToyPlayer.Vibrate(false, 0.6f, 0.05f);
        }

        /// <summary>The creature your hand points at, when nothing is in between.</summary>
        internal static VbMob Facing()
        {
            look = Aim(out Vector3 from, out Vector3 way);
            return VbMobs.Aim(from, way, Mathf.Min(MobReach * Mathf.Max(1f, ToyPlayer.Scale), look.any ? look.far : Reach), 0.08f, out float _);
        }

        private static void MoveShots(float step)
        {
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                Shot shot = shots[i];
                shot.velocity += Vector3.down * (shot.fall * step);
                Vector3 move = shot.velocity * step, way = move.normalized;
                float length = move.magnitude;
                Look wall = Cast(shot.position, way, length, false);
                VbMob mob = VbMobs.Aim(shot.position, way, wall.any ? wall.far : length, 0.05f, out float _);
                if (!shot.potion.Empty && (mob != null || wall.any))
                {
                    Vector3Int cell = wall.any && mob == null ? wall.before : VbWorld.CellAt(mob.Center);
                    VbWorld.Do(new VbAction { kind = VbAct.Apply, cell = cell, value = shot.potion.id, stack = shot.potion, id = 2, point = VbWorld.Middle(cell) });
                }
                else if (mob != null)
                {
                    lastHit = mob;
                    VbWorld.Do(new VbAction { kind = VbAct.HitMob, id = mob.Id, value = VbData.Slinger, amount = shot.damage, point = mob.Center, push = way * (2.5f * VbMagic.Push(shot.magic)), magic = shot.magic });
                }
                if (mob != null || wall.any || (shot.age += step) > 6f)
                {
                    if (mob == null && wall.any && shot.potion.Empty)
                    {
                        VbSounds.Play("dig_wood", wall.point, 0.4f);
                        Vector3Int cell = VbWorld.CellAt(wall.point + way * 0.01f);
                        if (VbWorld.Block(VbWorld.Get(cell)) == VbData.Target)
                            VbWorld.Do(new VbAction { kind = VbAct.Apply, cell = cell, value = VbData.Thorn, id = VbRedstone.TargetPower(cell, wall.point), point = wall.point });
                    }
                    Object.Destroy(shot.model);
                    shots.RemoveAt(i);
                    continue;
                }
                shot.position += move;
                shot.model.transform.SetPositionAndRotation(shot.position, Quaternion.LookRotation(way));
            }
        }
        #endregion

        #region Placing and using
        /// <summary>The right grip or button is down and there was nothing to do with it, so it can raise a shield.</summary>
        internal static bool Idle { get; private set; }

        private static void Use(bool grip, float step)
        {
            if (!grip)
            {
                Idle = false;
                if (eating)
                    Using = 0f;
                eating = placing = false;
                return;
            }
            VbItem held = VbBag.HeldItem;
            if (!hadGrip)
            {
                // With the left grip held too it places instead of opening
                if (!ToyPlayer.Grip(true) && look.any && !look.map && UseBlock(look.cell, held))
                    return;
                Idle = held == null || held.id == VbData.Shield;
                if (held == null)
                    return;
                if (look.any && held.ask != null)
                {
                    Vector3Int on = look.map ? look.ground : look.cell;
                    if ((!look.map || look.mine) && Apply(held.ask(on, look.map), on, held))
                        return;
                }
                if (held.cast != null && held.cast())
                    return;
                if (held.wear != VbWear.None && !Placeable(held))
                {
                    if (VbBag.WearHeldArmour())
                        VbSounds.Play("pickup", ToyPlayer.Head, 0.7f);
                    return;
                }
                if (held.food > 0 || VbBrewingPlay.Drinks(held))
                {
                    eating = held.food == 0 || Food < VbBody.Most - 0.5f || IsCreative;
                    Using = 0f;
                }
                else if (held.id == VbData.Bucket)
                    Scoop();
                else if (held.id == VbData.WaterBucket || held.id == VbData.MagmaBucket)
                    Pour(held);
                else
                    placing = Placeable(held);
                nextPlace = 0f;
                Idle = !eating && !placing && held.id != VbData.Bucket && held.id != VbData.WaterBucket && held.id != VbData.MagmaBucket;
            }

            if (eating)
            {
                if (held == null || held.food <= 0 && !VbBrewingPlay.Drinks(held))
                    eating = false;
                else if ((Using += step / (held.food > 0 ? EatTime : DrinkTime)) >= 1f)
                {
                    eating = false;
                    VbSounds.Play(held.food > 0 ? "eat" : "drink", ToyPlayer.Head);
                    Body.Eat(held.food);
                    VbBrewingPlay.Swallow(VbBag.Held);
                    if (!IsCreative)
                    {
                        VbBag.TakeHeld();
                        if (held.leaves != 0)
                            VbBag.Give(new VbStack(held.leaves));
                    }
                }
                if (!eating)
                    Using = 0f;
            }
            else if (placing && Time.time >= nextPlace && held != null && (held.id < 256 || held.places != 0))
                Place(held);
        }

        private static bool Apply(VbAsk answer, Vector3Int cell, VbItem held)
        {
            if (answer == VbAsk.No)
                return false;
            VbStack stack = answer == VbAsk.Takes && !IsCreative ? VbBag.TakeHeld() : default;
            Vector3 off = look.point - VbWorld.Middle(cell);
            int axis = Widest(off);
            VbWorld.Do(new VbAction { kind = VbAct.Apply, cell = cell, value = held?.id ?? 0, stack = stack, id = axis * 2 + (off[axis] > 0f ? 0 : 1), point = VbWorld.Middle(cell) });
            ToyPlayer.Vibrate(false, 0.4f, 0.04f);
            if (!VbWorld.Hosting && held?.id == VbData.FlintAndSteel)
                VbSounds.Play("flint", VbWorld.Middle(cell), 0.7f);
            if (answer == VbAsk.Wears && !IsCreative)
                WearTool();
            return true;
        }

        private static bool UseBlock(Vector3Int cell, VbItem held)
        {
            VbOreTouch.Touch(cell);
            VbBlock block = VbWorld.BlockAt(cell);
            if (block?.opens != null && block.opens(cell))
                return true;
            if (block?.ask != null)
                return Apply(block.ask(VbWorld.Meta(VbWorld.Get(cell)), held), cell, held);
            switch (VbWorld.Block(VbWorld.Get(cell)))
            {
                case VbData.Door:
                    VbWorld.Do(new VbAction { kind = VbAct.Use, cell = cell, point = VbWorld.Middle(cell) });
                    return true;
                case VbData.Crate:
                case VbData.Kiln:
                    VbHud.OpenBox(cell);
                    return true;
                case VbData.EnderChest:
                    VbHud.OpenBox(cell);
                    return true;
                case VbData.Cake:
                    if (!IsCreative && Food >= VbBody.Most - 0.5f)
                        return false;
                    Body.Eat(VbHome.SliceFood);
                    VbSounds.Play("eat", ToyPlayer.Head);
                    return Apply(VbAsk.Yes, cell, null);
                case VbData.Workbench:
                    VbHud.Toggle();
                    return true;
                case VbData.Bedroll:
                    if (VbRealm.Of(cell) != null)
                    {
                        VbHud.Say("You can not sleep here");
                        return true;
                    }
                    Home = cell;
                    if (VbTime.On && VbTime.CanSleep)
                        Apply(VbAsk.Yes, cell, held);
                    VbHud.Say(VbTime.On && !VbTime.CanSleep ? "You can sleep only at night" : "You will wake up here");
                    VbSounds.Play("place", VbWorld.Middle(cell), 0.6f);
                    return true;
                case VbData.BlastKeg:
                    if (!Lights(held))
                        return false;
                    VbWorld.Do(new VbAction { kind = VbAct.Ignite, cell = cell, point = VbWorld.Middle(cell) });
                    if (held.id == VbData.FlintAndSteel)
                    {
                        VbSounds.Play("flint", VbWorld.Middle(cell), 0.7f);
                        if (!IsCreative)
                            WearTool();
                    }
                    return true;
            }
            return false;
        }

        private static int Turn => Mathf.RoundToInt(ToyPlayer.Camera.eulerAngles.y / 90f) & 3;

        /// <summary>The value for this block here, or 0 when it can not go there.</summary>
        private static ushort ValueFor(VbBlock block, Vector3Int cell, Vector3Int against)
        {
            if (!VbWorld.InReach(cell) || !VbWorld.Open(VbWorld.Get(cell)) || VbWorld.MapSolid(cell))
                return 0;
            if (block.Solid && InSomeone(cell))
                return 0;
            if (block.aim != null)
            {
                int side = Array.IndexOf(VbWorld.Sides, cell - against);
                ushort value = block.aim(new VbSpot { cell = cell, against = against, side = Mathf.Max(0, side), turn = Turn, yaw = ToyPlayer.Camera.eulerAngles.y, pitch = Mathf.DeltaAngle(0f, ToyPlayer.Camera.eulerAngles.x), point = look.point });
                if (value == 0 || block.stays != null && !block.stays(cell, value))
                    return 0;
                if (block.pair == null)
                    return value;
                Vector3Int half = block.pair(cell, value).cell;
                return VbWorld.Open(VbWorld.Get(half)) && !VbWorld.MapSolid(half) && !(block.Solid && InSomeone(half)) ? value : (ushort)0;
            }
            if (block.stays != null && !block.stays(cell, block.id))
                return 0;
            switch (block.shape)
            {
                case VbShape.Door:
                    Vector3Int top = cell + Vector3Int.up;
                    return VbWorld.Open(VbWorld.Get(top)) && !VbWorld.MapSolid(top) && !InSomeone(top) ? VbWorld.Value(block.id, Turn) : (ushort)0;
                case VbShape.Torch:
                case VbShape.Ladder:
                    int first = Array.IndexOf(VbWorld.Sides, against - cell);
                    for (int i = -1; i < VbWorld.Sides.Length; i++)
                    {
                        int side = i < 0 ? first : i;
                        if (side >= 0 && VbWorld.Sides[side].y != 1 && (block.shape == VbShape.Torch || VbWorld.Sides[side].y == 0) && VbWorld.Solid(cell + VbWorld.Sides[side]))
                            return VbWorld.Value(block.id, side + 1);
                    }
                    return 0;
            }
            return VbWorld.Value(block.id, block.id == VbData.Kiln ? Turn : 0);
        }

        private static void Place(VbItem held)
        {
            if (!look.any)
                return;
            // A slab on the free half of the same one, or into the cell next to it that already has one
            bool flat = Mathf.Abs(look.normal.y) > 0.5f, whole = !look.map && flat && VbBuild.Fills(look.cell, held, look.normal.y > 0f);
            if (whole || VbBuild.Fills(look.before, held, flat ? look.normal.y < 0f : Mathf.Repeat(look.point.y / VbWorld.Cell, 1f) > 0.5f))
            {
                Vector3Int other = whole ? look.cell : look.before;
                if (InSomeone(other))
                    return;
                nextPlace = Time.time + RepeatPlace;
                Apply(VbAsk.Takes, other, held);
                return;
            }
            ushort value = ValueFor(VbData.Blocks[held.places != 0 ? held.places : held.id], look.before, look.cell);
            if (value == 0)
                return;
            value |= (ushort)(held.meta << 8);
            nextPlace = Time.time + RepeatPlace;
            VbStack stack = IsCreative ? default : VbBag.TakeHeld();
            ToyPlayer.Vibrate(false, 0.5f, 0.05f);
            VbWorld.Do(new VbAction { kind = VbAct.Place, cell = look.before, value = value, stack = stack, point = VbWorld.Middle(look.before) });
            if (VbSigns.Is(VbWorld.Block(value)))
                VbSignsPlay.Ask(look.before);
        }

        private static bool InSomeone(Vector3Int cell)
        {
            if (VbNet.Inside(cell, ToyPlayer.Head, ToyPlayer.Scale))
                return true;
            foreach ((VRRig rig, string _) in ToyPlayer.Others())
                if (VbNet.Inside(cell, rig.headMesh != null ? rig.headMesh.transform.position : rig.transform.position, rig.scaleFactor))
                    return true;
            return false;
        }

        private static void Scoop()
        {
            if (pouring || !look.any || look.map)
                return;
            ushort value = VbWorld.Get(look.cell);
            if (value == 0 || VbData.Blocks[VbWorld.Block(value)].shape != VbShape.Fluid || VbWorld.Meta(value) != 0)
                return;
            VbSounds.Play("splash", VbWorld.Middle(look.cell), 0.7f);
            // In creative the bucket stays and so does the full one you get
            VbStack bucket = IsCreative ? new VbStack(VbData.Bucket) : VbBag.TakeHeld();
            VbWorld.Do(new VbAction { kind = VbAct.Scoop, cell = look.cell, stack = bucket, point = VbWorld.Middle(look.cell) });
        }

        /// <summary>The empty bucket comes back when the fluid is there, or the full one when the host says no.</summary>
        private static void Pour(VbItem held)
        {
            if (pouring || !look.any)
                return;
            byte fluid = held.id == VbData.WaterBucket ? VbData.Water : VbData.Magma;
            Vector3Int cell = look.before;
            ushort now = VbWorld.Get(cell);
            if (ValueFor(VbData.Blocks[fluid], cell, cell) == 0 || now == fluid || VbWorld.Fluids >= VbWorld.MostFluid)
                return;
            VbStack full = default;
            if (!IsCreative)
            {
                pour = full = VbBag.TakeHeld();
                pourCell = cell;
                pourAt = Time.time;
                pouring = true;
            }
            VbSounds.Play("splash", VbWorld.Middle(cell), 0.7f);
            VbWorld.Do(new VbAction { kind = VbAct.Place, cell = cell, value = fluid, stack = full, point = VbWorld.Middle(cell) });
        }

        private static void EndPour(VbStack back)
        {
            pouring = false;
            VbBag.Give(back);
        }

        private static void OnChanged(Vector3Int cell, ushort was, ushort now)
        {
            if (pouring && cell == pourCell && now == (pour.id == VbData.WaterBucket ? VbData.Water : VbData.Magma))
                EndPour(new VbStack(VbData.Bucket));
            if (VbWorld.Block(was) != VbWorld.Block(now))
                Forget(cell);
            if (cell == broken && VbWorld.Block(was) != VbWorld.Block(now))
                brokeAt = 0f;
        }
        #endregion

        #region Hotbar and the hand
        private static void PickSlot()
        {
            if (menu != null || Casting.Typing)
            {
                slotButtons = 3;
                return;
            }
            // The left hand's second button opens other mods' rings, which use the same stick
            int move = SlotStep(Flying, ToyPlayer.Secondary(true) ? 0f : ToyPlayer.Stick(true).x, ToyPlayer.Primary(false), ToyPlayer.Trigger(true));
            if (!Flying || move >= 0 || !TakesString())
                VbBag.Selected += move;
            Keyboard keys = Keyboard.current;
            if (Casting.Active || keys == null)
                return;
            if (keys.anyKey.wasPressedThisFrame)
                for (int i = 0; i < VbBag.Bar; i++)
                    if (keys[Key.Digit1 + i].wasPressedThisFrame)
                        VbBag.Selected = i;
            if (!Vr && Mouse.current != null && !keys.cKey.isPressed && !VbHud.IsOpen)
            {
                float scroll = Mouse.current.scroll.ReadValue().y;
                if (scroll != 0f)
                    VbBag.Selected -= scroll > 0f ? 1 : -1;
            }
        }

        /// <summary>The left stick changes the slot, but it moves you while you fly, so then two buttons do.</summary>
        internal static int SlotStep(bool flying, float stick, bool next, bool back)
        {
            int now = (next ? 1 : 0) | (back ? 2 : 0), pressed = now & ~slotButtons;
            slotButtons = now;
            if (flying)
            {
                stickOut = true;
                return (pressed & 1) - (pressed >> 1);
            }
            if (Mathf.Abs(stick) < 0.4f)
                stickOut = false;
            else if (!stickOut && Mathf.Abs(stick) > 0.75f)
            {
                stickOut = true;
                return stick > 0f ? 1 : -1;
            }
            return 0;
        }

        private static bool TakesString() => ToyGrab.Busy[0] || Vr && VbBag.HeldItem?.id == VbData.Slinger && AtString(Hand(false, out Quaternion turn), turn, Hand(true, out _), ToyPlayer.Scale, out _);

        private static void ShowHeld()
        {
            ushort id = Alive && !VbBag.Held.Empty ? VbGearPlay.InHand(VbBrewing.Look(VbBag.Held)) : (ushort)0;
            bool shiny = id != 0 && VbMagic.Any(VbBag.Held.magic);
            if (pulling && pullSlot != VbBag.Selected)
                StopWork();
            if (id != shown || shiny != shines || id != 0 && model == null)
            {
                if (model != null)
                    Object.Destroy(model);
                model = null;
                shown = id;
                shines = shiny;
                StopWork();
                if (id != 0)
                {
                    model = new GameObject("Held");
                    model.transform.SetParent(root.transform, false);
                    VbMesh.HeldModel(id, model.transform, false, shiny);
                }
            }
            if (model == null)
                return;
            ToyPlayer.Hand(false, out Vector3 hand, out Quaternion rotation);
            model.transform.SetPositionAndRotation(hand, rotation);
            model.transform.localScale = Vector3.one * ToyPlayer.Scale;
            if (id == VbData.Slinger)
                ShowBow();
        }
        #endregion

        #region Things on the ground
        private static void OnDrop(VbDrop drop) => dropSince[drop.id] = Time.time < mineDropsUntil ? Time.time + 1.5f : Time.time;

        private static void OnDropGone(int id, int actor)
        {
            dropSince.Remove(id);
            if (askedDrop.Remove(id) && actor == VbWorld.Me())
                VbSounds.Play("pickup", ToyPlayer.Head, 0.5f);
        }

        private static void Drops()
        {
            if (VbBag.Spill.Count > 0 && Time.time >= nextSpill)
            {
                nextSpill = Time.time + 0.08f;
                VbStack stack = VbBag.Spill[0];
                VbBag.Spill.RemoveAt(0);
                if (Alive)
                    stack = VbBag.Add(stack);
                if (!stack.Empty)
                {
                    nextSpill = Time.time + (Alive ? 0.5f : 0.08f);
                    if (VbWorld.Drops.Count >= VbWorld.MostDrops)
                        VbBag.Spill.Add(stack);
                    else
                        Put(stack, Alive ? ToyPlayer.Head + Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up).normalized * 1.4f : diedAt + Vector3.ProjectOnPlane(Random.insideUnitSphere, Vector3.up) * 0.7f);
                }
            }

            if (!Alive || pouring || Time.time < nextDrops || VbWorld.Drops.Count == 0)
                return;
            nextDrops = Time.time + 0.15f;
            float reach = 0.8f * Mathf.Max(1f, ToyPlayer.Scale);
            Vector3 head = ToyPlayer.Head;
            wanted.Clear();
            foreach (VbDrop drop in VbWorld.Drops.Values)
            {
                Vector3 off = drop.position - head;
                off.y = Mathf.Max(0f, Mathf.Abs(off.y + 0.35f) - 0.5f);
                if (off.sqrMagnitude > reach * reach && (drop.position - ToyPlayer.HandTransform(true).position).sqrMagnitude > 0.09f && (drop.position - ToyPlayer.HandTransform(false).position).sqrMagnitude > 0.09f)
                    continue;
                if (dropSince.TryGetValue(drop.id, out float since) && Time.time < since + 0.5f || askedDrop.TryGetValue(drop.id, out float asked) && Time.time < asked + 2f)
                    continue;
                wanted.Add(drop.id);
            }
            foreach (int id in wanted)
            {
                if (!VbWorld.Drops.TryGetValue(id, out VbDrop drop) || VbBag.Room(drop.stack) < drop.stack.count)
                    continue;
                askedDrop[id] = Time.time;
                VbWorld.Do(new VbAction { kind = VbAct.PickUp, id = id, point = drop.position });
            }
        }

        private static void Put(VbStack stack, Vector3 at)
        {
            mineDropsUntil = Time.time + 0.5f;
            VbWorld.Do(new VbAction { kind = VbAct.Drop, stack = stack, point = at });
        }

        /// <summary>Throws something you already took out of the bag in front of you.</summary>
        public static void Throw(VbStack stack)
        {
            if (stack.Empty)
                return;
            if (VbWorld.Drops.Count >= VbWorld.MostDrops)
                VbBag.Give(stack);
            else
                Put(stack, ToyPlayer.Head + Vector3.ProjectOnPlane(ToyPlayer.Forward, Vector3.up).normalized * 1.4f);
        }
        #endregion

        #region Staying alive
        private static void Live(float step)
        {
            if (lastHit != null && (lastHit.Dying || lastHit.Gone))
            {
                if (lastHit.Dying && !IsCreative)
                    Learn(lastHit.Sort.side == VbMobSide.Boss ? 120 : lastHit.Sort.side == VbMobSide.Hostile ? 6 : 2);
                lastHit = null;
            }
            if (!Alive)
            {
                if (Time.time >= respawnAt && (VbBag.Spill.Count == 0 || Time.time > respawnAt + 6f))
                    Respawn();
                return;
            }
            Fall();
            Body.Feel(step, hurtInside);
            if (IsCreative)
            {
                Body.Health = Body.Food = VbBody.Most;
                Body.Air = VbBody.MostAir;
                Body.Burning = 0f;
                return;
            }
            VbPlantTouch.Prick();
            Vector3 head = ToyPlayer.Head, feet = head + Vector3.down * (0.4f * ToyPlayer.Scale);
            byte up = VbWorld.Block(VbWorld.Get(VbWorld.CellAt(head))), down = VbWorld.Block(VbWorld.Get(VbWorld.CellAt(feet)));
            Body.Breath = VbMagic.Best(VbBag.Worn, VbSpell.Respiration);
            Body.Cool = VbMagic.Best(VbBag.Worn, VbSpell.FireProtection);
            Body.Tick(step, up == VbData.Water || up == VbData.Magma, up == VbData.Water || down == VbData.Water || Body.Burning > 0f && VbRain.Falls(VbWorld.CellAt(head)), up == VbData.Magma || down == VbData.Magma, hurtInside);
        }

        internal static readonly Action<float, string> hurtInside = (damage, cause) => Hurt(damage, cause, Vector3.zero, false);

        private static void Fall()
        {
            Vector3 head = ToyPlayer.Head;
            float now = ToyPlayer.Velocity.y, was = fell;
            bool jumped = (head - lastBody).sqrMagnitude > 9f;
            fell = now;
            lastBody = head;
            if (jumped || floating || Flying || VbVehiclesPlay.Riding || Body.Effects.Has(VbEffect.SlowFalling) > 0 || was > -5f || now < was * 0.5f)
                return;
            Vector3 feet = head + Vector3.down * (0.4f * ToyPlayer.Scale);
            if (!Physics.CheckSphere(feet, 0.8f * ToyPlayer.Scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && !VbWorld.Solid(VbWorld.CellAt(feet)) && !VbWorld.Solid(VbWorld.CellAt(feet + Vector3.down * 0.5f)))
                return;
            for (int i = 0; i < 2; i++)
                if (VbWorld.CellAt(feet + Vector3.down * (i * 0.5f)) is Vector3Int field && VbWorld.Block(VbWorld.Get(field)) == VbData.Farmland)
                    VbWorld.Do(new VbAction { kind = VbAct.Apply, cell = field, id = 2, point = VbWorld.Middle(field) });
            byte soft = VbWorld.Block(VbWorld.Get(VbWorld.CellAt(feet + Vector3.down * 0.1f)));
            if (soft != VbData.SlimeBlock && soft != VbData.HoneyBlock)
                soft = VbWorld.Block(VbWorld.Get(VbWorld.CellAt(feet + Vector3.down * 0.5f)));
            if (soft == VbData.SlimeBlock)
            {
                ToyPlayer.Push(Vector3.up * (-was - Mathf.Max(now, 0f)));
                fell = 0f;
                return;
            }
            float damage = VbBody.FallDamage(was * was / (2f * Mathf.Max(1f, -Physics.gravity.y)) / Mathf.Max(0.1f, ToyPlayer.Scale) - Body.Effects.Has(VbEffect.JumpBoost) * VbWorld.Cell) * (soft == VbData.HoneyBlock ? 0.2f : 1f);
            if (damage > 0.5f)
                Hurt(damage, "Fall", Vector3.zero, false);
        }

        private static void OnMob(int actor, float damage, string cause, Vector3 push)
        {
            if (actor != VbWorld.Me())
                return;
            Hurt(damage, cause, push);
            if (cause == "Fireball")
                Body.Burning = Mathf.Max(Body.Burning, 5f);
            Prick(cause);
        }

        /// <summary>Thorns hurt whoever hit you. Each part does it by itself, and wears for it.</summary>
        private static void Prick(string cause)
        {
            for (int i = 0; i < VbBag.Worn.Length; i++)
            {
                VbStack part = VbBag.Worn[i];
                int level = part.Empty || IsCreative ? 0 : VbMagic.Level(part.magic, VbSpell.Thorns);
                if (level == 0 || Random.value >= level * 0.15f)
                    continue;
                VbMob mob = null;
                foreach (VbMob one in VbMobs.All)
                    if (one.Sort.name == cause && !one.Dying && (one.Center - ToyPlayer.Head).sqrMagnitude < 36f && (mob == null || (one.Center - ToyPlayer.Head).sqrMagnitude < (mob.Center - ToyPlayer.Head).sqrMagnitude))
                        mob = one;
                if (mob == null)
                    return;
                lastHit = mob;
                VbWorld.Do(new VbAction { kind = VbAct.HitMob, id = mob.Id, value = part.id, amount = Random.Range(1, VbMagic.ThornDamage + 1), point = mob.Center, magic = part.magic });
                VbBag.WearPart(i, 2);
            }
        }

        private static void OnExploded(Vector3 center, float reach, float damage)
        {
            if (!on || !Alive || !ToyPlayer.Ready)
                return;
            Vector3 head = ToyPlayer.Head, push = VbMobs.Blast(center, reach, head + Vector3.down * (0.4f * ToyPlayer.Scale), 0.2f * ToyPlayer.Scale, 0.47f * ToyPlayer.Scale);
            if (push.sqrMagnitude > 0.01f && !Flying)
                Shove(Vector3.ClampMagnitude(push * (1f - 0.15f * VbMagic.Best(VbBag.Worn, VbSpell.BlastProtection)), 7f), true);
            float near = 1f - (head - center).magnitude / (reach * VbWorld.Cell * 1.6f);
            if (near > 0f)
                Hurt(damage * near, "Blast", push);
        }

        public static void Hurt(float damage, string cause, Vector3 push) => Hurt(damage, cause, push, true);

        internal static void Hurt(float damage, string cause, Vector3 push, bool armour)
        {
            if (!on || !Alive || IsCreative || Time.time < safeUntil || !(damage > 0f) || float.IsInfinity(damage) || !ToyPlayer.Ready || (cause == "Fire" || cause == "Lava") && Body.Effects.Has(VbEffect.FireResistance) > 0 || armour && VbGearPlay.Blocks(damage, push))
                return;
            if (armour && VbBag.Armour > 0)
            {
                damage = VbData.AfterArmour(damage, VbBag.Armour);
                if (VbBag.WearWorn())
                    VbHud.Say("Your armour broke");
            }
            damage *= VbMagic.Guard(VbBag.Worn, cause);
            float length = push.sqrMagnitude;
            if (length > 0.01f && length < 1e6f && cause != "Blast")
                Shove(Vector3.ClampMagnitude(push, 7f), false);
            Body.Hurt(VbGearPlay.Absorb(damage));
            if (Time.time > lastHurtSound + 0.25f)
            {
                lastHurtSound = Time.time;
                VbSounds.Play("hurt", ToyPlayer.Head, 0.8f);
                ToyPlayer.Vibrate(true, 1f, 0.12f);
                ToyPlayer.Vibrate(false, 1f, 0.12f);
            }
            if (!Alive && !VbGearPlay.Revive())
                Die(cause);
        }

        private static Vector3 shoved;
        private static float gripUntil, pushUntil;

        private static void Shove(Vector3 push, bool blast)
        {
            if (KnockbackMultiplier.enabled)
                push *= Categories.Movement.multiplicationAmount / 10f;
            if (KnockbackOverride.enabled || push == Vector3.zero || VbVehiclesPlay.Riding || !blast && Time.time < pushUntil)
                return;
            bool stands = Time.time < stoodAt + 0.15f || References.Player.BodyOnGround;
            // Lower than Minecraft's, because less gravity pulls it down again. It gets as high
            float lift = Mathf.Sqrt(Mathf.Max(0f, -Physics.gravity.y) / 13.7f);
            Vector3 now = ToyPlayer.Velocity, next = now + new Vector3(push.x, push.y * lift, push.z);
            if (!blast)
            {
                pushUntil = Time.time + 0.5f;
                int netherite = VbBag.Worn.Count(part => part.id >= VbData.NetheriteArmour && part.id < VbData.NetheriteArmour + 3);
                next = VbGear.Knock(now, stands, push, Vector3.ProjectOnPlane(push, Vector3.up).magnitude / VbGear.Unit * (1f - 0.1f * netherite));
                if (stands)
                    next.y *= lift;
            }
            Vector3 flat = Vector3.ProjectOnPlane(next, Vector3.up);
            if (Physics.SphereCast(ToyPlayer.Head, 0.15f * ToyPlayer.Scale, flat, out RaycastHit wall, 0.4f * ToyPlayer.Scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && Mathf.Abs(wall.normal.y) < 0.5f)
                flat -= wall.normal * Mathf.Min(0f, Vector3.Dot(flat, wall.normal));
            shoved = new Vector3(flat.x, 0f, flat.z);
            gripUntil = Time.time + (stands ? 0.05f : 0f);
            if (stands)
                References.Player.ApplyKnockback(Vector3.up, 0f, true);
            ToyPlayer.Push(new Vector3(flat.x, next.y, flat.z) - now);
        }

        /// <summary>The drag of Minecraft on a push, until a hand takes hold again.</summary>
        private static void Drag(float step)
        {
            if (shoved == Vector3.zero)
                return;
            if (!Alive || floating || VbGearPlay.Gliding || VbVehiclesPlay.Riding || stoodAt == Time.time && Time.time > gripUntil + 0.05f)
            {
                shoved = Vector3.zero;
                return;
            }
            Vector3 way = shoved.normalized, left = shoved * Mathf.Pow(Time.time < gripUntil || References.Player.BodyOnGround ? 0.546f : 0.91f, step * 20f);
            ToyPlayer.Push(way * -Mathf.Clamp(Vector3.Dot(ToyPlayer.Velocity, way), 0f, (shoved - left).magnitude));
            shoved = left.sqrMagnitude < 0.01f ? Vector3.zero : left;
        }

        private static void Die(string cause)
        {
            diedAt = ToyPlayer.Head + Vector3.down * (0.3f * ToyPlayer.Scale);
            respawnAt = Time.time + RespawnTime;
            VbBlasts.Died(ToyPlayer.Head, ToyPlayer.Scale);
            StopWork();
            VbMobs.Forget(VbWorld.Me());
            Float(false);
            VbHud.Close();
            if (!KeepInventory)
                VbBag.Empty();
            VbHud.Died(cause);
        }

        private static void Respawn()
        {
            Body = VbBody.After(Body);
            safeUntil = Time.time + 3f;
            GoHome();
        }

        /// <summary>To your bed, or to where you came from in another world, or to some place near.</summary>
        internal static void GoHome()
        {
            Vector3 scale = Vector3.up * (0.7f * ToyPlayer.Scale);
            if (Home.HasValue && VbWorld.Block(VbWorld.Get(Home.Value)) == VbData.Bedroll)
            {
                LocalPlayer.TeleportPlayer(VbWorld.Middle(Home.Value) + scale);
                return;
            }
            if (Home.HasValue)
                VbHud.Say("Your bed is gone");
            Home = null;
            if (VbTravel.In != null)
                VbTravel.Home();
            else if (FindPlace(out Vector3 place))
                LocalPlayer.TeleportPlayer(place);
        }

        private static bool FindPlace(out Vector3 place)
        {
            float scale = ToyPlayer.Scale;
            for (int i = 0; i < 24; i++)
            {
                Vector3 above = ToyPlayer.Head + (Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(1f, 9f) + Vector3.up * 2f) * scale;
                if (!Physics.Raycast(above, Vector3.down, out RaycastHit floor, 12f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) || floor.normal.y < 0.7f)
                    continue;
                place = floor.point + Vector3.up * (0.7f * scale);
                if (!Physics.CheckSphere(place, 0.35f * scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && VbWorld.Get(VbWorld.CellAt(place)) == 0 && VbWorld.Get(VbWorld.CellAt(floor.point + Vector3.up * 0.1f)) == 0)
                    return true;
            }
            place = default;
            return false;
        }

        public static void Learn(int amount)
        {
            if (amount <= 0 || !Alive)
                return;
            amount = VbBag.Mend(amount);
            int level = Level;
            Body.Learned = Math.Min(Body.Learned + amount, 9999999);
            if (Level > level)
                VbHud.Say("Level " + Level);
        }

        public static void Reset()
        {
            Body = new VbBody();
            Home = null;
        }

        /// <summary>How you are and where you wake up. The bag calls it.</summary>
        public static void Write(BinaryWriter to)
        {
            Body.Write(to);
            to.Write(Home.HasValue);
            if (Home.HasValue)
            {
                to.Write(Home.Value.x);
                to.Write(Home.Value.y);
                to.Write(Home.Value.z);
            }
            Body.WriteMore(to);
        }

        /// <summary>Changes nothing when the data is broken, and throws then.</summary>
        public static void Read(BinaryReader from)
        {
            VbBody body = VbBody.Read(from);
            Vector3Int? home = null;
            if (from.ReadBoolean())
            {
                Vector3Int cell = new Vector3Int(from.ReadInt32(), from.ReadInt32(), from.ReadInt32());
                if (!VbWorld.InReach(cell))
                    throw new InvalidDataException("home");
                home = cell;
            }
            if (from.BaseStream.Position < from.BaseStream.Length)
                body.ReadMore(from);
            Body = body.Alive ? body : VbBody.After(body);
            Home = home;
        }
        #endregion

        #region Ladders and water
        private static void Float(bool now)
        {
            if (floating == now)
                return;
            floating = now;
            if (References.Player == null)
                return;
            if (now)
                References.Player.SetGravityOverride(root, _ => { });
            else
                References.Player.UnsetGravityOverride(root);
        }

        private static bool LadderAt(Vector3 point)
        {
            if (VbWorld.Chunks.Count == 0 && VbTravel.In == null)
                return false;
            foreach (Vector3 off in near)
                if (VbWorld.Block(VbWorld.Get(VbWorld.CellAt(point + off * (0.12f * ToyPlayer.Scale)))) == VbData.Ladder)
                    return true;
            return false;
        }

        private static readonly Vector3[] near = { Vector3.zero, Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        private static void Move(float step)
        {
            if (VbGearPlay.Gliding && Alive)
            {
                climbing[0] = climbing[1] = stroked[0] = stroked[1] = false;
                Float(true);
                References.Rigidbody.linearVelocity = VbGearPlay.Glide(step);
                return;
            }
            if (!Alive || VbWorld.Chunks.Count == 0 && VbTravel.In == null || VbVehiclesPlay.Riding || Flying)
            {
                climbing[0] = climbing[1] = stroked[0] = stroked[1] = false;
                Float(false);
                return;
            }
            Vector3 speed = ToyPlayer.Velocity, pull = Vector3.zero;
            int holds = 0;
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                ToyPlayer.Hand(left, out Vector3 hand, out _);
                bool grip = ToyPlayer.Grip(left) && Vr && !ToyGrab.Busy[i];
                if (!climbing[i] && grip && !(left ? hadLeft : hadGrip) && LadderAt(hand))
                {
                    climbing[i] = true;
                    grabbed[i] = hand;
                    ToyPlayer.Vibrate(left, 0.5f, 0.05f);
                }
                else if (climbing[i] && (!grip || (hand - grabbed[i]).sqrMagnitude > 1f))
                    climbing[i] = false;
                if (!climbing[i])
                    continue;
                // The body goes the other way, so the hand stays where it took hold
                pull += (grabbed[i] - hand) * 18f;
                holds++;
            }
            hadLeft = ToyPlayer.Grip(true);
            bool up = !Vr && !Casting.Typing && menu == null && Keyboard.current?.spaceKey.isPressed == true;
            Vector3 head = ToyPlayer.Head, chest = head + Vector3.down * (0.25f * ToyPlayer.Scale);
            bool ladder = !Vr && LadderAt(chest);
            bool under = Fluid(head), water = under || Fluid(chest);
            if (holds == 0 && !ladder && !water)
            {
                stroked[0] = stroked[1] = false;
                Float(false);
                return;
            }
            Float(true);
            if (holds > 0)
                speed = Vector3.ClampMagnitude(pull / holds, 6f);
            else if (ladder)
                speed = new Vector3(speed.x * Mathf.Exp(-4f * step), up ? 2.4f : -0.9f, speed.z * Mathf.Exp(-4f * step));
            else
            {
                speed *= Mathf.Exp(-1.6f * step);
                speed += Vector3.up * ((under ? 1.6f : -0.9f) * step);
                if (up)
                    speed += Vector3.up * (7f * step);
                for (int i = 0; i < 2; i++)
                {
                    ToyPlayer.Hand(i == 0, out Vector3 hand, out _);
                    Vector3 at = hand - References.Rigidbody.position, moved = (at - stroke[i]) / Mathf.Max(step, 0.001f);
                    if (stroked[i] && Fluid(hand) && moved.sqrMagnitude > 0.5f && moved.sqrMagnitude < 400f)
                        speed -= moved * (2.4f * step);
                    stroke[i] = at;
                    stroked[i] = true;
                }
                speed = Vector3.ClampMagnitude(speed, 4.5f);
            }
            References.Rigidbody.linearVelocity = speed;
        }

        private static bool hadLeft;

        /// <summary>Flying as in creative.</summary>
        internal static bool Flying { get; private set; }

#if LEGAL || LEGAL_DEBUG
        public const string FlyTip = "";
        public static void Fly() { }
#else
        public const string FlyTip = " Click <color=green>left joystick</color> twice to fly, and change slots with <color=green>A</color> (next) and <color=green>left trigger</color> (back) while you do.";
        private static float flyTap;
        private static bool hadFly;

        public static void Fly()
        {
            if (!on || !ToyPlayer.Ready)
                return;
            bool free = menu == null && !VbHud.IsOpen && !Casting.Typing, may = Alive && IsCreative && !VbVehiclesPlay.Riding && !VbGearPlay.Gliding;
            Keyboard keys = Vr || !free ? null : Keyboard.current;
            bool tap = StickClick(true) || keys?.spaceKey.isPressed == true;
            if (tap && !hadFly && free && may)
            {
                bool twice = Time.time < flyTap + 0.35f;
                Flying ^= twice;
                flyTap = twice ? 0f : Time.time;
            }
            hadFly = tap;
            if (!Flying)
                return;
            Vector2 left = Controllers.leftJoystick, right = Controllers.rightJoystick;
            if (!free)
                Controllers.leftJoystick = Controllers.rightJoystick = Vector2.zero;
            else if (ToyPlayer.Secondary(true))
                Controllers.leftJoystick = Vector2.zero;
            if (keys != null)
            {
                Controllers.leftJoystick += new Vector2((keys.dKey.isPressed ? 1f : 0f) - (keys.aKey.isPressed ? 1f : 0f), (keys.wKey.isPressed ? 1f : 0f) - (keys.sKey.isPressed ? 1f : 0f));
                Controllers.rightJoystick.y += (keys.spaceKey.isPressed ? 1f : 0f) - (keys.leftCtrlKey.isPressed ? 1f : 0f);
            }
            Flying = may && !(Controllers.rightJoystick.y < -0.3f && VbGearPlay.OnFloor(ToyPlayer.Head));
            if (Flying)
                Categories.Movement.BarkFly();
            (Controllers.leftJoystick, Controllers.rightJoystick) = (left, right);
        }
#endif

        private static bool Fluid(Vector3 point) => VbWorld.BlockAt(VbWorld.CellAt(point))?.shape == VbShape.Fluid;
        #endregion
    }
}
