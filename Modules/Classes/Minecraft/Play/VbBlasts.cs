/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Play/VbBlasts.cs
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
using iiMenu.Modules.Classes.Minecraft.Mobs;
using iiMenu.Modules.Classes.Toys;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Minecraft.Play
{
    /// <summary>The clouds of explosions, and the white smoke a creature or a player leaves when it dies. Numbers are those of Minecraft.</summary>
    internal static class VbBlasts
    {
        private const float See = 40f, Beat = 0.05f;

        private sealed class Blast
        {
            public Vector3 center;
            public float reach, next;
            public int turn;
        }

        private static readonly List<Blast> blasts = new List<Blast>();
        private static ParticleSystem clouds, poofs, smoke;
        private static float dragonAt;

        internal static void Enable()
        {
            VbWorld.Exploded += OnExploded;
            VbMobs.Faded = OnFaded;
            VbGear.Died = OnDied;
        }

        internal static void Disable()
        {
            VbWorld.Exploded -= OnExploded;
            VbMobs.Faded = _ => { };
            VbGear.Died = _ => { };
            blasts.Clear();
            VbMusicPlay.Drop(clouds, poofs, smoke);
            clouds = poofs = smoke = null;
        }

        private static bool Near(Vector3 at) => VbTiles.Ready && (at - ToyPlayer.Head).sqrMagnitude < See * See;

        private static void OnExploded(Vector3 center, float reach, float damage)
        {
            if (!Near(center) || blasts.Count > 20)
                return;
            blasts.Add(new Blast { center = center, reach = reach, turn = reach < 2f ? 7 : 0 });
            float wide = reach * VbWorld.Cell;
            for (int i = 0; i < 40; i++)
            {
                Vector3 way = Random.insideUnitSphere;
                Poof(center + way * (wide * 0.6f), way * wide);
            }
            for (int i = 0; i < 24; i++)
            {
                Vector3 way = Random.insideUnitSphere;
                VbMusicPlay.Puff(ref smoke, VbData.SmokePicture, 300).Emit(new ParticleSystem.EmitParams
                {
                    position = center + way * (wide * 0.5f), velocity = way * (wide * 0.7f) + Vector3.up * 0.3f,
                    startLifetime = Random.Range(0.4f, 1.6f), startSize = Random.Range(0.1f, 0.25f), startColor = Color.white * 0.35f + Color.black
                }, 1);
            }
        }

        private static void OnFaded(VbMob mob)
        {
            if (!Near(mob.Position))
                return;
            float size = mob.Baby ? 0.5f : 1f, wide = mob.Sort.radius * size, high = mob.Sort.height * size;
            for (int i = mob.Sort.side == VbMobSide.Boss ? 80 : 20; i > 0; i--)
                Poof(mob.Position + new Vector3(Random.Range(-wide, wide), Random.Range(0f, high), Random.Range(-wide, wide)), Random.insideUnitSphere * 0.3f);
        }

        private static void OnDied(int actor)
        {
            if (VbNet.RigOf(actor) is VRRig rig && rig != null)
                Died(rig.headMesh.transform.position, rig.scaleFactor);
        }

        internal static void Died(Vector3 head, float scale)
        {
            if (!Near(head))
                return;
            for (int i = 0; i < 20; i++)
                Poof(head + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(-0.8f, 0.1f), Random.Range(-0.3f, 0.3f)) * scale, Random.insideUnitSphere * 0.3f);
        }

        private static void Poof(Vector3 at, Vector3 way)
        {
            Color color = VbMesh.LightAt(at).gamma * Random.Range(0.7f, 1f);
            color.a = 1f;
            float size = Random.value;
            ParticleSystem system = VbMusicPlay.Puff(ref poofs, VbGear.PoofPictures, 600, VbGear.PoofFrames);
            ParticleSystem.LimitVelocityOverLifetimeModule slow = system.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.drag = 2f;
            system.Emit(new ParticleSystem.EmitParams
            {
                position = at, velocity = way + Vector3.up * 0.4f,
                startLifetime = 0.8f / Random.Range(0.4f, 1f) + 0.1f, startSize = (size * size * 6f + 1f) * 0.2f * VbWorld.Cell, startColor = color
            }, 1);
        }

        private static void Cloud(Vector3 at, float size)
        {
            float shade = Random.Range(0.4f, 1f);
            VbMusicPlay.Puff(ref clouds, VbGear.BlastPictures, 300, VbGear.BlastFrames).Emit(new ParticleSystem.EmitParams
            {
                position = at, startLifetime = Random.Range(0.3f, 0.5f), startSize = size, startColor = new Color(shade, shade, shade)
            }, 1);
        }

        internal static void Update()
        {
            for (int i = blasts.Count - 1; i >= 0; i--)
            {
                Blast blast = blasts[i];
                if (Time.time < blast.next)
                    continue;
                blast.next = Time.time + Beat;
                float wide = blast.reach * VbWorld.Cell;
                if (blast.reach < 2f)
                    Cloud(blast.center, wide);
                else
                    for (int n = 0; n < 6; n++)
                        Cloud(blast.center + new Vector3(Random.value - Random.value, Random.value - Random.value, Random.value - Random.value) * wide, 4f * VbWorld.Cell * (1f - blast.turn / 16f));
                if (++blast.turn >= 8)
                    blasts.RemoveAt(i);
            }
            if (Time.time < dragonAt)
                return;
            dragonAt = Time.time + 0.1f;
            foreach (VbMob mob in VbMobs.All)
                if (mob.Dying && mob.Kind == VbMobKind.EnderDragon && Near(mob.Position))
                    Cloud(mob.Center + Random.insideUnitSphere * mob.Sort.radius, 2f);
        }
    }
}
