/*
 * ii's Stupid Menu  Modules/Classes/VoxelBlocks/VbPlayer.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Networking;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using static iiMenu.Frontend.Settings;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes
{
    /// <summary>The rules of staying alive, without anything of the game in it.</summary>
    public sealed class VbBody
    {
        public const float Most = 20f, MostAir = 12f;
        private const float HungerEvery = 45f, HealFrom = 12f, HealAfter = 5f, HealEvery = 2.5f, HealCost = 0.3f, StarveEvery = 5f, StarveTo = 2f, BurnFor = 4f;

        public float Health = Most, Food = Most, Air = MostAir, Burning;
        public int Learned;
        private float calm, heal, starve, drown, scorch;

        public bool Alive => Health > 0f;
        public int Level => LevelOf(Learned);
        /// <summary>How far it is to the next level, 0 to 1.</summary>
        public float ToNext => (Learned - Needed(Level)) / (float)(Needed(Level + 1) - Needed(Level));
        public static int Needed(int level) => 8 * level * level;
        public static int LevelOf(int learned) => (int)Math.Sqrt(Math.Max(0, learned) / 8.0);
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
            calm = heal = 0f;
        }

        public void Work(float effort) => Food = Math.Max(0f, Food - effort);

        public bool Eat(int food)
        {
            if (food <= 0 || Food >= Most - 0.01f)
                return false;
            Food = Math.Min(Most, Food + food);
            return true;
        }

        public void Tick(float seconds, bool headUnder, bool inWater, bool inMagma, Action<float, string> hurt)
        {
            if (!Alive || !(seconds > 0f))
                return;
            Work(seconds / HungerEvery);
            calm += seconds;
            if (Food >= HealFrom && calm >= HealAfter && Health < Most)
            {
                if ((heal += seconds) >= HealEvery)
                {
                    heal = 0f;
                    Health = Math.Min(Most, Health + 1f);
                    Work(HealCost);
                }
            }
            else
                heal = 0f;

            if (Food > 0f)
                starve = 0f;
            else if ((starve += seconds) >= StarveEvery)
            {
                starve = 0f;
                if (Health > StarveTo)
                    hurt(Math.Min(1f, Health - StarveTo), "Hunger");
            }

            if (!headUnder)
            {
                Air = Math.Min(MostAir, Air + seconds * 5f);
                drown = 0f;
            }
            else if ((Air = Math.Max(0f, Air - seconds)) <= 0f && (drown += seconds) >= 1f)
            {
                drown = 0f;
                hurt(2f, "Drowning");
            }

            if (inMagma)
            {
                Burning = BurnFor;
                if ((scorch -= seconds) <= 0f)
                {
                    scorch = 0.5f;
                    hurt(3f, "Magma");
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

        /// <summary>A new body that remembers what it learned. Dying costs half of it.</summary>
        public static VbBody After(VbBody old) => new VbBody { Learned = old.Learned / 2 };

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
    }

    /// <summary>Your hands and your body in VoxelBlocks: aiming, digging, placing, hitting, moving and staying alive.</summary>
    public static class VbPlayer
    {
        public const float Reach = 2.6f, MobReach = 2.2f;
        private const float RepeatPlace = 0.25f, EatTime = 1.2f, HitEvery = 0.45f, RespawnTime = 4f, SwingSpeed = 2.8f, PourTime = 4f;

        private sealed class Shot
        {
            public GameObject model;
            public Vector3 position, velocity;
            public float age, damage;
        }

        private struct Look
        {
            public bool any, map;
            public Vector3Int cell, before;
            public Vector3 point;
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
        /// <summary>Seconds until you are back.</summary>
        public static float RespawnIn => Alive ? 0f : Mathf.Max(0f, respawnAt - Time.time);
        /// <summary>How far eating or pulling the slinger is, 0 to 1.</summary>
        public static float Using { get; private set; }
        /// <summary>What right grip would do here, or null.</summary>
        public static string Hint { get; private set; }
        /// <summary>A bucket is on its way to the host.</summary>
        public static bool Waiting => pouring;
        public static Vector3Int? Home;
        public static bool Vr => XRSettings.isDeviceActive;

        private static readonly Dictionary<int, float> dropSince = new Dictionary<int, float>(), askedDrop = new Dictionary<int, float>();
        private static readonly List<int> wanted = new List<int>();
        private static readonly List<Shot> shots = new List<Shot>();
        private static readonly Vector3[] edges = new Vector3[16];
        private static readonly Vector3[] stroke = new Vector3[2], grabbed = new Vector3[2];
        private static readonly bool[] climbing = new bool[2], stroked = new bool[2];

        private static Action<int, VbStack> before, mine;
        private static GameObject root, model;
        private static LineRenderer frame;
        private static Material frameMaterial;
        private static VbMob lastHit;
        private static ushort shown;
        private static Look look;
        private static Vector3Int digging, broken, framed, pourCell;
        private static ushort digWith;
        private static float dug, brokeAt, nextDigSound, nextHit, nextPlace, nextDrops, nextSpill, respawnAt, safeUntil, fell, lastHurtSound, mineDropsUntil;
        private static bool on, hadTrigger, hadGrip, placing, eating, pulling, stickOut, hadBag, overUi, floating, swung, pouring;
        private static VbStack pour;
        private static float pourAt, touchedAt;
        private static Vector3 lastTip, lastBody, diedAt;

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
            frameMaterial = new Material(ToyPlayer.SpriteShader);
            frame = new GameObject("Aim").AddComponent<LineRenderer>();
            frame.transform.SetParent(root.transform, false);
            frame.sharedMaterial = frameMaterial;
            frame.useWorldSpace = true;
            frame.positionCount = edges.Length;
            frame.widthMultiplier = 0.007f;
            frame.startColor = frame.endColor = new Color32(255, 196, 92, 210);
            frame.enabled = false;
            fell = dug = 0f;
            lastBody = Vector3.zero;
            safeUntil = Time.time + 2f;
        }

        public static void Disable()
        {
            if (!on)
                return;
            on = false;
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
                touchedAt = Time.time;
            Live(step);
            Move(step);
            PickSlot();
            ShowHeld();
            MoveShots(step);
            Drops();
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
                hadTrigger = hadGrip = true;
                if (frame.enabled)
                    frame.enabled = false;
                Hint = null;
                Tip(out lastTip);
                return;
            }

            look = Aim(out Vector3 from, out Vector3 way);
            Frame();
            Hint = HintFor();
            bool trigger = ToyPlayer.Trigger(false) || Click(false), grip = ToyPlayer.Grip(false) || Click(true);
            Work(trigger, step, from, way);
            Use(grip && !climbing[1], step);
            Swing();
            hadTrigger = trigger;
            hadGrip = grip;
        }

        /// <summary>The mouse only counts on desktop, while no menu, gun mod or camera wants it.</summary>
        private static bool Click(bool right)
        {
            Mouse mouse = Mouse.current;
            if (Vr || mouse == null || Casting.Active || GunLibrary.GunSpawned || GunLibrary.lastGunSpawned)
                return false;
            UnityEngine.InputSystem.Controls.ButtonControl button = right ? mouse.rightButton : mouse.leftButton;
            if (button.wasPressedThisFrame)
                overUi = Cursor.lockState != CursorLockMode.Locked && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            return button.isPressed && !overUi;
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
            return Cast(from, way, reach, VbBag.HeldItem?.id == VbData.Bucket);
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
                if (!VbWorld.Open(value) || springs && value != 0 && VbWorld.Meta(value) == 0)
                {
                    found.any = true;
                    found.cell = cell;
                    found.before = last;
                    found.far = gone * VbWorld.Cell;
                    break;
                }
                last = cell;
                int axis = next.x < next.y ? next.x < next.z ? 0 : 2 : next.y < next.z ? 1 : 2;
                gone = next[axis];
                next[axis] += each[axis];
                cell[axis] += turn[axis];
            }
            found.point = from + way * found.far;
            return found;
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
                int axis = Mathf.Abs(off.x) > Mathf.Abs(off.y) ? Mathf.Abs(off.x) > Mathf.Abs(off.z) ? 0 : 2 : Mathf.Abs(off.y) > Mathf.Abs(off.z) ? 1 : 2;
                Vector3Int push = default;
                push[axis] = off[axis] > 0f ? 1 : -1;
                beside += push;
            }
            return new Look { any = true, map = true, cell = beside, before = beside, point = hit.point, far = hit.distance };
        }

        private static void Frame()
        {
            bool show = look.any && (!look.map || Placeable(VbBag.HeldItem) && VbWorld.Open(VbWorld.Get(look.cell)) && !VbWorld.MapSolid(look.cell));
            if (frame.enabled != show)
            {
                frame.enabled = show;
                framed = look.cell + Vector3Int.one;
            }
            if (!show || framed == look.cell)
                return;
            framed = look.cell;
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

        private static bool Placeable(VbItem item) => item != null && (item.id < 256 || item.id == VbData.WaterBucket || item.id == VbData.MagmaBucket);

        private static string HintFor()
        {
            VbItem held = VbBag.HeldItem;
            if (look.any && !look.map && !ToyPlayer.Grip(true))
                switch (VbWorld.Block(VbWorld.Get(look.cell)))
                {
                    case VbData.Door: return (VbWorld.Meta(VbWorld.Get(look.cell)) & 4) != 0 ? "Close" : "Open";
                    case VbData.Crate:
                    case VbData.Kiln: return "Open";
                    case VbData.Workbench: return "Craft";
                    case VbData.Bedroll: return Home == look.cell ? null : "Wake up here";
                    case VbData.BlastKeg: return Lights(held) ? "Light" : null;
                }
            return held != null && held.food > 0 && Food < VbBody.Most - 0.5f ? "Hold to eat" : held != null && held.wear != VbWear.None ? "Wear" : null;
        }

        private static bool Lights(VbItem held) => held != null && (held.id == VbData.Torch || held.id == VbData.Ember || held.id == VbData.Flint);
        #endregion

        #region Digging and hitting
        private static void StopWork()
        {
            if (dug > 0f)
                VbMesh.Crack(digging, 0f);
            dug = Using = 0f;
            eating = pulling = placing = false;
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
                if (dug > 0f && (!swung || Time.time > nextHit + 3f))
                    StopDig();
                return;
            }
            VbMob mob = VbMobs.Aim(from, way, Mathf.Min(MobReach * Mathf.Max(1f, ToyPlayer.Scale), look.any ? look.far : Reach), 0.08f, out float _);
            if (mob != null)
            {
                if (Time.time >= nextHit)
                    Strike(mob, way, 1f);
                return;
            }
            if (!hadTrigger && !look.any)
                VbSounds.Play("swing", from, 0.4f);
            if (look.any && !look.map)
                Dig(look.cell, step);
            else if (dug > 0f)
                StopDig();
        }

        private static void StopDig()
        {
            if (dug > 0f)
                VbMesh.Crack(digging, 0f);
            dug = 0f;
            swung = false;
        }

        private static void Dig(Vector3Int cell, float seconds)
        {
            VbBlock block = VbWorld.BlockAt(cell);
            // A client waits for the host to say that it is gone
            if (block == null || cell == broken && Time.time < brokeAt + 1f)
                return;
            VbItem held = VbBag.HeldItem;
            ushort with = held?.id ?? 0;
            if (cell != digging || with != digWith)
            {
                StopDig();
                digging = cell;
                digWith = with;
            }
            float time = IsCreative ? 0.2f : VbData.DigTime(block, held) / Body.DigSpeed;
            if (block.hardness < 0f || time < 0f)
                return;
            dug += seconds / Mathf.Max(time, 0.05f);
            string kind = VbSounds.Kind(block);
            if (Time.time >= nextDigSound)
            {
                nextDigSound = Time.time + 0.26f;
                VbSounds.Play("dig_" + kind, VbWorld.Middle(cell), 0.6f);
                ToyPlayer.Vibrate(false, 0.35f, 0.04f);
            }
            if (dug < 1f)
            {
                VbMesh.Crack(cell, dug);
                return;
            }
            StopDig();
            broken = cell;
            brokeAt = Time.time;
            if (!IsCreative)
            {
                Body.Work(0.02f);
                if (VbData.Harvests(block, held))
                    Learn(block.id == VbData.SunstoneVein ? 8 : block.id == VbData.IronVein ? 4 : block.id == VbData.CopperVein ? 3 : block.id == VbData.EmberSeam ? 2 : 0);
            }
            ToyPlayer.Vibrate(false, 0.9f, 0.07f);
            VbWorld.Do(new VbAction { kind = VbAct.Break, cell = cell, value = with, point = VbWorld.Middle(cell) });
            if (!IsCreative && held != null && held.tool != VbTool.None)
                WearTool();
        }

        private static void WearTool()
        {
            if (!VbBag.WearHeld())
                return;
            VbSounds.Play("break_wood", ToyPlayer.HandTransform(false).position, 0.7f);
            VbHud.Say("Your tool broke");
        }

        private static void Strike(VbMob mob, Vector3 way, float power)
        {
            nextHit = Time.time + HitEvery;
            VbItem held = VbBag.HeldItem;
            float damage = (held?.damage ?? 1f) * power;
            lastHit = mob;
            VbSounds.Play("swing", mob.Center, 0.5f);
            ToyPlayer.Vibrate(false, 1f, 0.08f);
            VbWorld.Do(new VbAction { kind = VbAct.HitMob, id = mob.Id, value = held?.id ?? 0, amount = damage, point = mob.Center, push = (Vector3.ProjectOnPlane(way, Vector3.up).normalized + Vector3.up * 0.4f) * 3.5f });
            if (IsCreative)
                return;
            Body.Work(0.03f);
            if (held != null && held.tool != VbTool.None)
                WearTool();
        }

        private static void Tip(out Vector3 tip)
        {
            ToyPlayer.Hand(false, out Vector3 hand, out Quaternion rotation);
            tip = hand + rotation * Vector3.forward * (0.32f * ToyPlayer.Scale);
        }

        /// <summary>Really swinging a tool counts too, but not pushing yourself along the ground with it.</summary>
        private static void Swing()
        {
            Tip(out Vector3 tip);
            Vector3 from = lastTip, move = tip - from;
            lastTip = tip;
            VbItem held = VbBag.HeldItem;
            float length = move.magnitude;
            if (!Vr || held == null || held.tool == VbTool.None || hadTrigger || Time.time < nextHit || Time.time < touchedAt + 0.25f || length < 0.001f || length > ToyPlayer.Scale)
                return;
            float speed = (move / Mathf.Max(Time.deltaTime, 0.001f) - ToyPlayer.Velocity).magnitude / ToyPlayer.Scale;
            if (speed < SwingSpeed)
                return;
            Vector3 way = move / length;
            float power = Mathf.Clamp(speed / 5f, 0.6f, 1.3f);
            VbMob mob = VbMobs.Aim(from, way, length, 0.1f, out float _);
            if (mob != null)
            {
                Strike(mob, way, power);
                return;
            }
            Look hit = Cast(from, way, length, false);
            if (!hit.any || hit.map)
                return;
            nextHit = Time.time + 0.3f;
            ToyPlayer.Vibrate(false, 0.8f, 0.06f);
            // What was dug stays for the next swing
            Dig(hit.cell, 0.55f * power);
            swung = dug > 0f;
        }
        #endregion

        #region Slinger
        private static void Sling(bool trigger, float step, Vector3 from, Vector3 way)
        {
            StopDig();
            bool ready = IsCreative || VbBag.Count(VbData.Thorn) > 0;
            if (trigger && !hadTrigger)
            {
                pulling = ready;
                Using = 0f;
                if (!ready)
                    VbHud.Say("You need thorns to shoot");
            }
            if (!pulling)
                return;
            if (trigger)
            {
                Using = Mathf.Min(1f, Using + step / 0.9f);
                return;
            }
            float power = Using;
            pulling = false;
            Using = 0f;
            if (power < 0.15f || shots.Count >= 12 || !IsCreative && !VbBag.Take(VbData.Thorn, 1))
                return;
            GameObject thorn = new GameObject("Thorn");
            thorn.transform.SetParent(root.transform, false);
            VbMesh.ItemModel(VbData.Thorn, thorn.transform);
            shots.Add(new Shot { model = thorn, position = from + way * (0.15f * ToyPlayer.Scale), velocity = way * (8f + 18f * power) + ToyPlayer.Velocity, damage = 2f + 6f * power });
            thorn.transform.SetPositionAndRotation(from, Quaternion.LookRotation(way));
            VbSounds.Play("swing", from, 0.8f);
            ToyPlayer.Vibrate(false, 0.8f, 0.07f);
            if (!IsCreative)
                WearTool();
        }

        private static void MoveShots(float step)
        {
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                Shot shot = shots[i];
                shot.velocity += Vector3.down * (7f * step);
                Vector3 move = shot.velocity * step, way = move.normalized;
                float length = move.magnitude;
                Look wall = Cast(shot.position, way, length, false);
                VbMob mob = VbMobs.Aim(shot.position, way, wall.any ? wall.far : length, 0.05f, out float _);
                if (mob != null)
                {
                    lastHit = mob;
                    VbWorld.Do(new VbAction { kind = VbAct.HitMob, id = mob.Id, value = VbData.Slinger, amount = shot.damage, point = mob.Center, push = way * 2.5f });
                }
                if (mob != null || wall.any || (shot.age += step) > 6f)
                {
                    if (mob == null && wall.any)
                        VbSounds.Play("dig_wood", wall.point, 0.4f);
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
        private static void Use(bool grip, float step)
        {
            if (!grip)
            {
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
                if (held == null)
                    return;
                if (held.wear != VbWear.None)
                {
                    if (VbBag.WearHeldArmour())
                        VbSounds.Play("pickup", ToyPlayer.Head, 0.7f);
                    return;
                }
                if (held.food > 0)
                {
                    eating = Food < VbBody.Most - 0.5f || IsCreative;
                    Using = 0f;
                }
                else if (held.id == VbData.Bucket)
                    Scoop();
                else if (held.id == VbData.WaterBucket || held.id == VbData.MagmaBucket)
                    Pour(held);
                else
                    placing = Placeable(held);
                nextPlace = 0f;
            }

            if (eating)
            {
                if (held == null || held.food <= 0)
                    eating = false;
                else if ((Using += step / EatTime) >= 1f)
                {
                    eating = false;
                    VbSounds.Play("eat", ToyPlayer.Head);
                    Body.Eat(held.food);
                    if (!IsCreative)
                        VbBag.TakeHeld();
                }
                if (!eating)
                    Using = 0f;
            }
            else if (placing && Time.time >= nextPlace && held != null && held.id < 256)
                Place(held);
        }

        private static bool UseBlock(Vector3Int cell, VbItem held)
        {
            switch (VbWorld.Block(VbWorld.Get(cell)))
            {
                case VbData.Door:
                    VbWorld.Do(new VbAction { kind = VbAct.Use, cell = cell, point = VbWorld.Middle(cell) });
                    return true;
                case VbData.Crate:
                case VbData.Kiln:
                    VbHud.OpenBox(cell);
                    return true;
                case VbData.Workbench:
                    VbHud.Toggle();
                    return true;
                case VbData.Bedroll:
                    Home = cell;
                    VbHud.Say("You will wake up here");
                    VbSounds.Play("place", VbWorld.Middle(cell), 0.6f);
                    return true;
                case VbData.BlastKeg:
                    if (!Lights(held))
                        return false;
                    VbWorld.Do(new VbAction { kind = VbAct.Ignite, cell = cell, point = VbWorld.Middle(cell) });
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
            ushort value = ValueFor(VbData.Blocks[held.id], look.before, look.cell);
            if (value == 0)
                return;
            nextPlace = Time.time + RepeatPlace;
            VbStack stack = IsCreative ? default : VbBag.TakeHeld();
            ToyPlayer.Vibrate(false, 0.5f, 0.05f);
            VbWorld.Do(new VbAction { kind = VbAct.Place, cell = look.before, value = value, stack = stack, point = VbWorld.Middle(look.before) });
        }

        private static bool InSomeone(Vector3Int cell)
        {
            if (Inside(cell, ToyPlayer.Head, ToyPlayer.Scale))
                return true;
            foreach ((VRRig rig, string _) in ToyPlayer.Others())
                if (Inside(cell, rig.headMesh != null ? rig.headMesh.transform.position : rig.transform.position, rig.scaleFactor))
                    return true;
            return false;
        }

        private static bool Inside(Vector3Int cell, Vector3 head, float scale)
        {
            Vector3 middle = VbWorld.Middle(cell);
            for (int i = 0; i < 4; i++)
            {
                Vector3 off = head + Vector3.down * (i * 0.16f * scale) - middle;
                for (int axis = 0; axis < 3; axis++)
                    off[axis] = Mathf.Max(0f, Mathf.Abs(off[axis]) - VbWorld.Cell * 0.5f);
                if (off.sqrMagnitude < 0.15f * 0.15f * scale * scale)
                    return true;
            }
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
            if (dug > 0f && cell == digging && VbWorld.Block(was) != VbWorld.Block(now))
                StopDig();
            if (cell == broken && VbWorld.Block(was) != VbWorld.Block(now))
                brokeAt = 0f;
        }
        #endregion

        #region Hotbar and the hand
        private static void PickSlot()
        {
            if (menu != null || Casting.Typing)
                return;
            // The left hand's second button opens other mods' rings, which use the same stick
            float stick = ToyPlayer.Secondary(true) ? 0f : ToyPlayer.Stick(true).x;
            if (Mathf.Abs(stick) < 0.4f)
                stickOut = false;
            else if (!stickOut && Mathf.Abs(stick) > 0.75f)
            {
                stickOut = true;
                VbBag.Selected += stick > 0f ? 1 : -1;
            }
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

        private static void ShowHeld()
        {
            ushort id = Alive && !VbBag.Held.Empty ? VbBag.Held.id : (ushort)0;
            if (id != shown || id != 0 && model == null)
            {
                if (model != null)
                    Object.Destroy(model);
                model = null;
                shown = id;
                StopWork();
                if (id != 0)
                {
                    model = new GameObject("Held");
                    model.transform.SetParent(root.transform, false);
                    VbMesh.ItemModel(id, model.transform);
                }
            }
            if (model == null)
                return;
            ToyPlayer.Hand(false, out Vector3 hand, out Quaternion rotation);
            model.transform.SetPositionAndRotation(hand, rotation);
            model.transform.localScale = Vector3.one * ToyPlayer.Scale;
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
            if (IsCreative)
            {
                Body.Health = Body.Food = VbBody.Most;
                Body.Air = VbBody.MostAir;
                Body.Burning = 0f;
                return;
            }
            Vector3 head = ToyPlayer.Head, feet = head + Vector3.down * (0.4f * ToyPlayer.Scale);
            byte up = VbWorld.Block(VbWorld.Get(VbWorld.CellAt(head))), down = VbWorld.Block(VbWorld.Get(VbWorld.CellAt(feet)));
            Body.Tick(step, up == VbData.Water || up == VbData.Magma, up == VbData.Water || down == VbData.Water, up == VbData.Magma || down == VbData.Magma, hurtInside);
        }

        private static readonly Action<float, string> hurtInside = (damage, cause) => Hurt(damage, cause, Vector3.zero, false);

        private static void Fall()
        {
            Vector3 head = ToyPlayer.Head;
            float now = ToyPlayer.Velocity.y, was = fell;
            bool jumped = (head - lastBody).sqrMagnitude > 9f;
            fell = now;
            lastBody = head;
            if (jumped || floating || was > -5f || now < was * 0.5f)
                return;
            Vector3 feet = head + Vector3.down * (0.4f * ToyPlayer.Scale);
            if (!Physics.CheckSphere(feet, 0.8f * ToyPlayer.Scale, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore) && !VbWorld.Solid(VbWorld.CellAt(feet)) && !VbWorld.Solid(VbWorld.CellAt(feet + Vector3.down * 0.5f)))
                return;
            float damage = VbBody.FallDamage(was * was / (2f * Mathf.Max(1f, -Physics.gravity.y)) / Mathf.Max(0.1f, ToyPlayer.Scale));
            if (damage > 0.5f)
                Hurt(damage, "Fall", Vector3.zero, false);
        }

        private static void OnMob(int actor, float damage, string cause, Vector3 push)
        {
            if (actor == VbWorld.Me())
                Hurt(damage, cause, push);
        }

        private static void OnExploded(Vector3 center, float reach, float damage)
        {
            Vector3 way = ToyPlayer.Head - center;
            float near = 1f - way.magnitude / (reach * VbWorld.Cell * 1.6f);
            if (near > 0f)
                Hurt(damage * near, "Blast", (way.normalized + Vector3.up * 0.5f) * (7f * near));
        }

        public static void Hurt(float damage, string cause, Vector3 push) => Hurt(damage, cause, push, true);

        private static void Hurt(float damage, string cause, Vector3 push, bool armour)
        {
            if (!on || !Alive || IsCreative || Time.time < safeUntil || !(damage > 0f) || float.IsInfinity(damage) || !ToyPlayer.Ready)
                return;
            if (armour && VbBag.Armour > 0)
            {
                damage = VbData.AfterArmour(damage, VbBag.Armour);
                if (VbBag.WearWorn())
                    VbHud.Say("Your armour broke");
            }
            float length = push.sqrMagnitude;
            if (length > 0.01f && length < 1e6f)
                ToyPlayer.Push(Vector3.ClampMagnitude(push, 7f));
            Body.Hurt(damage);
            if (Time.time > lastHurtSound + 0.25f)
            {
                lastHurtSound = Time.time;
                VbSounds.Play("hurt", ToyPlayer.Head, 0.8f);
                ToyPlayer.Vibrate(true, 1f, 0.12f);
                ToyPlayer.Vibrate(false, 1f, 0.12f);
            }
            if (!Alive)
                Die(cause);
        }

        private static void Die(string cause)
        {
            diedAt = ToyPlayer.Head + Vector3.down * (0.3f * ToyPlayer.Scale);
            respawnAt = Time.time + RespawnTime;
            StopWork();
            Float(false);
            VbHud.Close();
            VbBag.Empty();
            VbHud.Died(cause);
        }

        private static void Respawn()
        {
            Body = VbBody.After(Body);
            safeUntil = Time.time + 3f;
            Vector3 scale = Vector3.up * (0.7f * ToyPlayer.Scale);
            if (Home.HasValue && VbWorld.Block(VbWorld.Get(Home.Value)) == VbData.Bedroll)
            {
                LocalPlayer.TeleportPlayer(VbWorld.Middle(Home.Value) + scale);
                return;
            }
            if (Home.HasValue)
                VbHud.Say("Your bedroll is gone");
            Home = null;
            if (FindPlace(out Vector3 place))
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
            if (!Home.HasValue)
                return;
            to.Write(Home.Value.x);
            to.Write(Home.Value.y);
            to.Write(Home.Value.z);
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
            if (VbWorld.Chunks.Count == 0)
                return false;
            foreach (Vector3 off in near)
                if (VbWorld.Block(VbWorld.Get(VbWorld.CellAt(point + off * (0.12f * ToyPlayer.Scale)))) == VbData.Ladder)
                    return true;
            return false;
        }

        private static readonly Vector3[] near = { Vector3.zero, Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        private static void Move(float step)
        {
            if (!Alive || VbWorld.Chunks.Count == 0)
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

        private static bool Fluid(Vector3 point) => VbWorld.BlockAt(VbWorld.CellAt(point))?.shape == VbShape.Fluid;
        #endregion
    }
}
