/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Play/VbEndPlay.cs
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
using iiMenu.Modules.Classes.Toys;
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Minecraft.Play
{
    /// <summary>The stronghold of the map, the way to the End and the fight with its dragon.</summary>
    internal static class VbEndPlay
    {
        private const float NearHold = 16f, DragonHealth = 200f;
        private const int Batch = 16, Numbers = 200;
        private static readonly Vector3 middle = VbWorld.Middle(VbEndRealm.Middle);
        private static readonly Vector3Int[] sides = { new Vector3Int(3, 1, 0), new Vector3Int(-3, 1, 0), new Vector3Int(0, 1, 3), new Vector3Int(0, 1, -3) };

        private static readonly HashSet<Vector3Int> frames = new HashSet<Vector3Int>();
        private static List<(Vector3Int at, int turn)> tries = new List<(Vector3Int, int)>();
        private static (Vector3Int at, int turn)? place;
        private static bool on, wanted, fresh;
        private static GTZone zone;
        private static float soundAt, voidAt, portalAt;

        private static VbMob dragon;
        private static readonly VbMob[] crystals = new VbMob[VbEnd.Pillars];
        private static readonly bool[] broken = new bool[VbEnd.Pillars];
        private static float health = DragonHealth, ticked;
        private static LineRenderer beam;
        private static ParticleSystem sparks;

        #region On and off
        public static void Enable()
        {
            if (on)
                return;
            on = true;
            VbEnd.Hold = Nearest;
            VbEnd.PlaceCrystal = cell => Crystal(cell + Vector3Int.up) != null;
            VbEnd.Blinked = Blinked;
            VbStronghold.Mine = Mine;
            VbStronghold.Maybe = Maybe;
            VbWorld.Changed += OnChanged;
            VbWorld.Cleared += OnCleared;
            OnCleared();
            foreach (VbChunk chunk in VbWorld.Chunks.Values)
                for (int i = 0; chunk.filled > 0 && i < VbChunk.Cells; i++)
                    if (VbWorld.Block(chunk.cells[i]) == VbData.EndPortalFrame)
                        frames.Add(chunk.CellOf(i));
        }

        public static void Disable()
        {
            if (!on)
                return;
            on = false;
            VbWorld.Changed -= OnChanged;
            VbWorld.Cleared -= OnCleared;
            VbEnd.Hold = _ => null;
            VbEnd.PlaceCrystal = _ => false;
            VbEnd.Blinked = (_, __) => { };
            OnCleared();
            if (beam != null)
            {
                Object.Destroy(beam.sharedMaterial);
                Object.Destroy(beam.gameObject);
            }
            beam = null;
        }

        private static void OnCleared()
        {
            frames.Clear();
            place = null;
            wanted = false;
            fresh = true;
            tries = new List<(Vector3Int, int)>();
            dragon = null;
            health = DragonHealth;
            Array.Clear(crystals, 0, crystals.Length);
            Array.Clear(broken, 0, broken.Length);
        }

        private static void OnChanged(Vector3Int cell, ushort before, ushort now)
        {
            byte was = VbWorld.Block(before), block = VbWorld.Block(now);
            if (block == VbData.EndPortalFrame)
                frames.Add(cell);
            else if (was == VbData.EndPortalFrame)
                frames.Remove(cell);
            if (Time.time < soundAt || (VbWorld.Middle(cell) - ToyPlayer.Head).sqrMagnitude > 900f)
                return;
            if (block == VbData.EndPortal && was != VbData.EndPortal)
            {
                soundAt = Time.time + 1f;
                VbSounds.Play("end_portal", VbWorld.Middle(cell));
            }
            else if (block == VbData.EndPortalFrame && was == block && (VbWorld.Meta(now) & 4) != 0 && (VbWorld.Meta(before) & 4) == 0)
                VbSounds.Play("eye_place", VbWorld.Middle(cell));
        }

        private static void Blinked(Vector3 from, Vector3 to)
        {
            foreach (Vector3 at in new[] { from, to })
            {
                VbSounds.Play("mob_enderman_teleport", at, 0.6f);
                for (int i = 0; i < 24; i++)
                {
                    float bright = Random.Range(0.4f, 1f);
                    VbMusicPlay.Puff(ref sparks, VbGear.SparkPicture, 200).Emit(new ParticleSystem.EmitParams
                    {
                        position = at + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0f, 1.4f), Random.Range(-0.3f, 0.3f)), velocity = Random.insideUnitSphere * 0.4f, startLifetime = Random.Range(0.5f, 1f), startSize = 0.05f,
                        startColor = new Color(0.9f * bright, 0.3f * bright, bright)
                    }, 1);
                }
            }
        }
        #endregion

        public static void Update()
        {
            if (!on)
                return;
            Walk();
            Beam();
            if (!VbWorld.Hosting)
                return;
            wanted |= VbBag.Held.id == VbData.EnderEye;
            Search();
            if (Time.time < ticked)
                return;
            ticked = Time.time + 0.1f;
            Fight();
        }

        #region The stronghold
        /// <summary>The middle of the nearest portal in the ground, or of the one that will be there.</summary>
        private static Vector3? Nearest(Vector3 from)
        {
            wanted = true;
            Vector3? best = place.HasValue ? VbWorld.Middle(place.Value.at + Vector3Int.up) : (Vector3?)null;
            float near = float.MaxValue;
            foreach (Vector3Int frame in frames)
                if (VbWorld.IsDug(frame) && (VbWorld.Middle(frame) - from).sqrMagnitude is float far && far < near && VbEnd.Whole(frame, false, out Vector3Int found))
                    (best, near) = (VbWorld.Middle(found), far);
            return best;
        }

        private static bool Mine(Vector3 point) => ZoneGraphBSP.Instance.FindZoneAtPoint(point) is ZoneDef there && there != null && there.zoneId == zone;

        private static bool Maybe(Vector3Int at, int turn)
        {
            VbStronghold.Box(at, turn, 1, out Vector3 min, out Vector3 max);
            int mask = ToyPlayer.MapMask;
            if (Physics.CheckBox((min + max) * 0.5f, (max - min) * 0.5f, Quaternion.identity, mask, QueryTriggerInteraction.Ignore))
                return false;
            // In the air there is a surface that looks at you somewhere, in the ground there are only backs
            Vector3 from = VbWorld.Middle(at + Vector3Int.up * 2);
            for (int i = 0; i < 4; i++)
                if (Physics.Raycast(from, Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward, 14f, mask, QueryTriggerInteraction.Ignore))
                    return false;
            return Physics.Raycast(VbWorld.Middle(at + Vector3Int.up * VbStronghold.Most), Vector3.down, (VbStronghold.Most - VbEnd.High.y) * VbWorld.Cell, mask, QueryTriggerInteraction.Ignore);
        }

        private static void Search()
        {
            if (VbTravel.In != null || !wanted && VbWorld.DugCount == 0 || ZoneGraphBSP.Instance == null || !Enum.TryParse(VbSave.Map, out GTZone map) || map == GTZone.customMaps)
                return;
            if (fresh || map != zone)
            {
                (zone, fresh, place) = (map, false, null);
                tries = new List<(Vector3Int, int)>();
                VbStronghold.Restart();
            }
            if (place.HasValue)
            {
                foreach (VbTarget one in VbMobs.Targets)
                    if ((one.head - VbWorld.Middle(place.Value.at)).sqrMagnitude < NearHold * NearHold)
                    {
                        Build(place.Value.at, place.Value.turn);
                        return;
                    }
                return;
            }
            foreach (Vector3Int frame in frames)
                if (VbWorld.IsDug(frame))
                    return;
            for (int left = Numbers; tries.Count < Batch && left > 0 && !VbStronghold.Over; left -= 20)
                if (VbStronghold.Next(20, out Vector3Int at, out int turn))
                    tries.Add((at, turn));
            if (tries.Count < Batch && !VbStronghold.Over || tries.Count == 0 || !VbGround.Test(tries, out int first))
                return;
            if (first >= 0)
                place = tries[first];
            tries = new List<(Vector3Int, int)>();
        }

        /// <summary>Digs the rooms and puts the bricks, where nobody changed anything before.</summary>
        internal static void Build(Vector3Int at, int turn)
        {
            List<(Vector3Int cell, ushort value, int chest)> plan = VbEnd.Plan(at, turn);
            if (VbWorld.DugCount + plan.Count > VbWorld.MostDug || VbWorld.Count + plan.Count > VbWorld.MostBlocks)
                return;
            place = null;
            plan.RemoveAll(one => VbWorld.IsDug(one.cell) || VbWorld.Get(one.cell) != 0);
            foreach ((Vector3Int cell, _, _) in plan)
                VbWorld.SetDug(cell, true);
            foreach ((Vector3Int cell, ushort value, int chest) in plan)
            {
                if (value != 0)
                    VbWorld.Set(cell, value);
                if (chest == 0 || !(VbWorld.BoxAt(cell) is VbBox box))
                    continue;
                VbEnd.Fill(box, chest == 2);
                VbWorld.TellBox(cell);
            }
        }
        #endregion

        #region Going there and back
        private static void Walk()
        {
            if (!ToyPlayer.Ready || !VbPlayer.Alive || VbTravel.Going)
                return;
            bool there = VbTravel.In is VbEndRealm;
            Vector3 head = ToyPlayer.Head;
            if (there && head.y < middle.y - 24f && Time.time > voidAt)
            {
                voidAt = Time.time + 0.5f;
                if (VbPlayer.IsCreative)
                    VbTravel.Go(Landing);
                else
                    VbPlayer.Hurt(1000f, "Void", Vector3.zero, false);
                return;
            }
            if (Time.time < portalAt)
                return;
            for (int i = 0; i < 3; i++)
            {
                if (!VbEnd.IsSky(VbWorld.CellAt(head + Vector3.down * (i * 0.25f * ToyPlayer.Scale))))
                    continue;
                portalAt = Time.time + 3f;
                if (there)
                    VbPlayer.GoHome();
                else
                    VbTravel.Go(Landing);
                return;
            }
        }

        private static Vector3 Landing => middle + new Vector3(VbEnd.LandsAt * VbWorld.Cell, 0.6f * ToyPlayer.Scale, 0f);
        #endregion

        #region The dragon
        private static VbMob Crystal(Vector3Int cell)
        {
            Vector3 at = VbWorld.Middle(cell) + Vector3.down * (VbWorld.Cell * 0.5f);
            int count = 0;
            foreach (VbMob mob in VbMobs.All)
                if (mob.Kind == VbMobKind.EndCrystal && !mob.Dying)
                {
                    count++;
                    if ((mob.Position - at).sqrMagnitude < 0.25f)
                        return null;
                }
            return count >= 20 ? null : VbMobs.Spawn(VbMobKind.EndCrystal, at, 0f);
        }

        /// <summary>The way home is open, which also says that the dragon is beaten.</summary>
        private static bool Open => VbEnd.IsSky(VbEndRealm.Middle + Vector3Int.right);

        private static void Fight()
        {
            bool someone = false;
            foreach (VbTarget one in VbMobs.Targets)
                someone |= VbRealm.Of(one.head) is VbEndRealm;
            if (!someone)
            {
                // The fight waits for whoever comes back
                foreach (VbMob crystal in crystals)
                    if (crystal != null)
                        crystal.Gone = true;
                if (dragon != null && !dragon.Dying)
                    dragon.Gone = true;
                Array.Clear(crystals, 0, crystals.Length);
                dragon = null;
                return;
            }
            if (Open)
            {
                Again();
                return;
            }
            if (dragon != null && dragon.Dying)
            {
                dragon = null;
                Beaten();
                return;
            }
            if (dragon == null || dragon.Gone)
            {
                dragon = VbMobs.Spawn(VbMobKind.EnderDragon, middle + Vector3.up * 5f, 0f);
                if (dragon != null)
                    dragon.Health = health;
            }
            else
                health = dragon.Health;
            for (int i = 0; i < crystals.Length; i++)
            {
                if (crystals[i] != null && crystals[i].Dying)
                    (broken[i], crystals[i]) = (true, null);
                else if (!broken[i] && (crystals[i] == null || crystals[i].Gone))
                    crystals[i] = Crystal(VbEndRealm.Middle + VbEnd.Pillar(i) + Vector3Int.up);
            }
        }

        private static void Beaten()
        {
            for (int x = -3; x <= 3; x++)
                for (int z = -3; z <= 3; z++)
                    if (VbEnd.Exit(x, 0, z))
                        VbWorld.Set(VbEndRealm.Middle + new Vector3Int(x, 0, z), VbEnd.Sky(VbEndRealm.Middle + new Vector3Int(x, 0, z)));
            if (VbWorld.Get(VbEndRealm.Middle + VbEnd.EggAt) == 0)
                VbWorld.Set(VbEndRealm.Middle + VbEnd.EggAt, VbData.DragonEgg);
        }

        /// <summary>Four crystals around the way home bring the dragon back.</summary>
        private static void Again()
        {
            List<VbMob> four = new List<VbMob>();
            foreach (Vector3Int side in sides)
                foreach (VbMob mob in VbMobs.All)
                    if (mob.Kind == VbMobKind.EndCrystal && !mob.Dying && VbWorld.CellAt(mob.Position + Vector3.up * 0.1f) == VbEndRealm.Middle + side)
                        four.Add(mob);
            if (four.Count < sides.Length)
                return;
            foreach (VbMob mob in four)
                mob.Gone = true;
            for (int x = -3; x <= 3; x++)
                for (int z = -3; z <= 3; z++)
                    if (VbEnd.Exit(x, 0, z))
                        VbWorld.Set(VbEndRealm.Middle + new Vector3Int(x, 0, z), 0);
            health = DragonHealth;
            Array.Clear(broken, 0, broken.Length);
        }

        /// <summary>From the crystal to the dragon it heals.</summary>
        private static void Beam()
        {
            VbMob hurt = null, from = null;
            if (VbTravel.In is VbEndRealm)
                foreach (VbMob mob in VbMobs.All)
                    if (mob.Kind == VbMobKind.EnderDragon && !mob.Dying && (from = VbMob.HealerAt(mob.Center)) != null)
                        hurt = mob;
            if (hurt != null && beam == null)
            {
                beam = new GameObject("iiMenu_VbBeam").AddComponent<LineRenderer>();
                beam.transform.SetParent(ToyWorld.Root, false);
                beam.sharedMaterial = new Material(ToyPlayer.UnlitShader) { name = "iiMenu_VbBeam", color = new Color(0.85f, 0.5f, 0.95f) };
                beam.startWidth = beam.endWidth = 0.12f;
                beam.positionCount = 2;
            }
            if (beam == null)
                return;
            beam.enabled = hurt != null;
            if (hurt == null)
                return;
            beam.SetPosition(0, from.Center);
            beam.SetPosition(1, hurt.Shown);
        }
        #endregion
    }
}
