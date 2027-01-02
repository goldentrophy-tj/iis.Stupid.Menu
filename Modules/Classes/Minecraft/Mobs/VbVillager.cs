/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbVillager.cs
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
using iiMenu.Modules.Classes.Minecraft.Play;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Mobs
{
    internal static class VbVillager
    {
        private const int Body = 0, Head = 1, RightLeg = 3, LeftLeg = 4;

        // The base skin with the clothes of each job over it, and the badge on the belt for each level
        private static readonly VbMobLook[] jobs = { null, Job("farmer"), Job("librarian"), Job("toolsmith"), Job("cleric"), Job("fisherman"), Job("fletcher") },
            badges = { Skin("villager_level_1"), Skin("villager_level_2"), Skin("villager_level_3"), Skin("villager_level_4"), Skin("villager_level_5") };

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = m => Build(m, 0f), pose = Pose, skin = "villager", plain = new Color32(110, 78, 58, 255),
            radius = 0.25f, height = 0.975f, side = 0.15f, size = 0.9375f, over = badges[0]
        };

        private static VbMobLook Skin(string name, string coat = null) => new VbMobLook { build = m => Build(m, coat == null ? 0.06f : 0f), skin = name, coat = coat, size = 0.9375f, plain = new Color32(110, 78, 58, 255) };
        private static VbMobLook Job(string name) => Skin("villager", "villager_" + name);

        // More keeps the badges off the clothes
        private static void Build(VbMobModels.Shape m, float more)
        {
            m.Bone("body", 0f, 24f, 0f);
            m.Box(16, 20, new Vector3(-4f, 12f, -3f), new Vector3(8f, 12f, 6f));
            m.Box(0, 38, new Vector3(-4f, 4f, -3f), new Vector3(8f, 20f, 6f), 0.5f + more);
            m.Bone("head", 0f, 24f, 0f, Body);
            m.Box(0, 0, new Vector3(-4f, 24f, -4f), new Vector3(8f, 10f, 8f));
            m.Box(24, 0, new Vector3(-1f, 23f, 4f), new Vector3(2f, 4f, 2f));
            m.Box(32, 0, new Vector3(-4f, 24f, -4f), new Vector3(8f, 10f, 8f), 0.51f);
            // The brim of a hat lies flat around the head
            m.Box(30, 47, new Vector3(-8f, 21.5f, -0.5f), new Vector3(16f, 16f, 1f), 0.01f, turn: new Vector3(-90f, 0f, 0f));
            m.Bone("arms", 0f, 21f, 1f, Body);
            Vector3 folded = new Vector3(-43f, 0f, 0f);
            m.Box(44, 22, new Vector3(4f, 15f, -1f), new Vector3(4f, 8f, 4f), held: folded);
            m.Box(44, 22, new Vector3(-8f, 15f, -1f), new Vector3(4f, 8f, 4f), mirror: true, held: folded);
            m.Box(40, 38, new Vector3(-4f, 15f, -1f), new Vector3(8f, 4f, 4f), held: folded);
            m.Bone("right leg", 2f, 12f, 0f);
            m.Box(0, 22, new Vector3(0f, 0f, -2f), new Vector3(4f, 12f, 4f));
            m.Bone("left leg", -2f, 12f, 0f);
            m.Box(0, 22, new Vector3(-4f, 0f, -2f), new Vector3(4f, 12f, 4f), mirror: true);
        }

        private static void Pose(VbMobModel m)
        {
            int job = m.marks >> 8 & 15, level = m.marks >> 12 & 7;
            VbMobModels.Wear(m.skin, jobs[job] ?? Look);
            m.over.enabled = job != 0;
            if (job != 0)
                VbMobModels.Wear(m.over, badges[level]);
            m.Turn(Body, -m.hurt * 8f);
            m.Turn(Head, m.breathe * 2f + m.hurt * 14f, Mathf.Sin(m.clock * 0.5f) * 14f * (1f - m.pace));
            m.Turn(2, -43f);
            m.Turn(RightLeg, m.Leg(false) * 0.5f);
            m.Turn(LeftLeg, m.Leg(true) * 0.5f);
        }
    }

    public sealed partial class VbMob
    {
        internal const float TalkReach = 4.5f;
        private const float WorkReach = 24f, FearReach = 4f, StockGap = 120f, Day = 1200f;

        private VbShop shop;
        private Vector3Int? work, door;
        private bool served;
        private int customer, stocked, stockDay;
        private float seekAt, walkUntil, workAt, stockAt = -StockGap, riseAt;

        #region Trading
        private void SetJob(int job, int level) => Marks = (ushort)(Marks & 255 | job << JobShift | level - 1 << LevelShift);

        private VbShop Shop => shop ??= VbVillage.Start(Id, Job, Level, VbMobs.Dice);

        private bool Serve(int actor)
        {
            if (Scared || served && customer != actor)
                return false;
            served = true;
            customer = actor;
            VbVillage.Show(actor, Shop);
            return true;
        }

        /// <summary>Host only. Value is which trade from 1, or 0 when they are done.</summary>
        internal bool Trade(VbAction action, int actor)
        {
            if (Dying || Gone || shop == null || served && customer != actor)
                return false;
            if (action.value == 0)
            {
                if (served)
                    Leave();
                return true;
            }
            if (Scared)
                return false;
            (served, customer) = (true, actor);
            bool done = VbVillage.Trade(Shop, action.value - 1, action.stack, VbWorld.Second(action), actor);
            VbSounds.Play(done ? "mob_villager_yes" : "mob_villager_no", Center, 0.7f);
            VbVillage.Show(actor, Shop);
            return done;
        }

        private void Leave()
        {
            served = false;
            riseAt = VbMobs.Now + 2f;
        }
        #endregion

        private void Fear()
        {
            foreach (VbMob mob in VbMobs.All)
                if (mob.Kind == VbMobKind.Zombie && !mob.Dying && (mob.Position - Position).sqrMagnitude < FearReach * FearReach && VbMobs.Sees(Center, mob.Center))
                {
                    scare = mob.Position;
                    scaredUntil = VbMobs.Now + 2f;
                    if (served)
                        Leave();
                    return;
                }
        }

        /// <summary>Opens a wooden door on its way, and shuts it behind itself.</summary>
        private void OpenDoor(Vector3 ahead)
        {
            Vector3Int cell = VbWorld.CellAt(ahead + Vector3.up * 0.3f);
            if (Trail.at >= Trail.count || VbWorld.Block(VbWorld.Get(cell)) != VbData.Door || !VbMobs.Full(cell))
                return;
            Swing(cell);
            door = cell;
        }

        private static void Swing(Vector3Int cell)
        {
            ushort value = (ushort)(VbWorld.Get(cell) ^ 4 << 8);
            (Vector3Int other, ushort half) = VbData.Blocks[VbData.Door].pair(cell, value);
            VbWorld.Set(cell, value);
            if (VbWorld.Block(VbWorld.Get(other)) == VbData.Door)
                VbWorld.Set(other, half);
        }

        private void ShutDoor()
        {
            if (!(door is Vector3Int cell) || Flat(VbWorld.Middle(cell) - Position).sqrMagnitude < 0.5f)
                return;
            foreach (VbMob mob in VbMobs.All)
                if ((mob.Position - VbWorld.Middle(cell)).sqrMagnitude < 0.4f)
                    return;
            door = null;
            if (VbWorld.Block(VbWorld.Get(cell)) == VbData.Door && !VbMobs.Full(cell))
                Swing(cell);
        }

        private void TickVillager(float seconds)
        {
            ShutDoor();
            if (Flees(1.6f, seconds))
                return;
            if (served)
            {
                foreach (VbTarget one in VbMobs.Targets)
                    if (one.actor == customer && (one.head - Center).sqrMagnitude < TalkReach * TalkReach)
                    {
                        Face(one.head - Position);
                        return;
                    }
                Leave();
            }
            if (shop != null && VbMobs.Now > riseAt && VbVillage.CanRise(shop))
            {
                VbVillage.Rise(shop, VbMobs.Dice);
                SetJob(shop.job, shop.level);
            }
            if (!ToWork(seconds))
                Wander(Sort.speed * 0.6f, seconds);
        }

        /// <summary>Finds a free work block and goes there now and then. True while it walks or works.</summary>
        private bool ToWork(float seconds)
        {
            if (work is Vector3Int old && VbVillage.JobAt(VbWorld.Block(VbWorld.Get(old))) is int there && (there == 0 || Job != 0 && there != Job))
            {
                work = null;
                seekAt = 0f;
                // Who never traded can learn something else
                if (Level == 1 && (shop == null || shop.learned == 0))
                {
                    shop = null;
                    SetJob(0, 1);
                }
            }
            if (work == null)
            {
                if (VbMobs.Now < seekAt)
                    return false;
                seekAt = VbMobs.Now + 3f;
                float near = WorkReach * WorkReach;
                foreach (Vector3Int cell in VbMobs.Jobs)
                {
                    float away = (VbWorld.Middle(cell) - Position).sqrMagnitude;
                    if (away >= near || Job != 0 && VbVillage.JobAt(VbWorld.Block(VbWorld.Get(cell))) != Job || Taken(cell))
                        continue;
                    near = away;
                    work = cell;
                }
                if (work == null)
                    return false;
                workAt = VbMobs.Now;
                walkUntil = VbMobs.Now + 60f;
            }
            if (VbMobs.Now < workAt || VbMobs.Night && Job != 0)
                return false;
            Vector3 way = VbWorld.Middle(work.Value) - Position;
            if (Flat(way).magnitude > Sort.radius + VbWorld.Cell * 1.1f || Mathf.Abs(way.y) > 1f)
            {
                if (VbMobs.Now < walkUntil)
                    return Seek(VbWorld.Middle(work.Value), Sort.speed, seconds);
                // It can not get there
                if (Job == 0)
                    work = null;
                seekAt = workAt = VbMobs.Now + 30f;
                walkUntil = workAt + 60f;
                return false;
            }
            Face(way);
            if (Job == 0)
                SetJob(VbVillage.JobAt(VbWorld.Block(VbWorld.Get(work.Value))), 1);
            home = Position;
            Stock();
            workAt = VbMobs.Now + VbMobs.Roll(15f, 40f);
            walkUntil = workAt + 60f;
            until = VbMobs.Now + VbMobs.Roll(4f, 8f);
            roams = false;
            return true;
        }

        private static bool Taken(Vector3Int cell)
        {
            foreach (VbMob mob in VbMobs.All)
                if (mob.work == cell)
                    return true;
            return false;
        }

        private void Stock()
        {
            int day = Mathf.FloorToInt(VbMobs.Now / Day);
            if (day != stockDay)
                (stockDay, stocked) = (day, 0);
            if (shop == null || stocked > 1 || stocked == 1 && VbMobs.Now < stockAt + StockGap || !VbVillage.Sold(shop))
                return;
            stocked++;
            stockAt = VbMobs.Now;
            VbVillage.Restock(shop);
        }
    }
}
