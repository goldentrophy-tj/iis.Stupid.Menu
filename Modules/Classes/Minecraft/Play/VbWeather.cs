/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Play/VbWeather.cs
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

using System;
using System.Collections.Generic;
using iiMenu.Modules.Categories;
using iiMenu.Modules.Classes.Disasters;
using iiMenu.Modules.Classes.Minecraft.Blocks;
using iiMenu.Modules.Classes.Minecraft.Mobs;
using iiMenu.Modules.Classes.Toys;
using UnityEngine;
using Object = UnityEngine.Object;

namespace iiMenu.Modules.Classes.Minecraft.Play
{
    /// <summary>Rain and storms. The rain itself is the one of the game.</summary>
    public static class VbWeather
    {
        private const float Shown = 0.3f, Reach = 1.6f;
        private const int Thunders = 3, Around = 3;
        private static readonly List<(float at, Vector2 place, int seed)> coming = new List<(float, Vector2, int)>();
        private static readonly AudioClip[] thunder = new AudioClip[Thunders];
        private static bool? shown;
        private static bool asked;
        private static int slot;
        private static float gone;
        private static LineRenderer bolt;
        private static AudioSource speaker;

        public static void Update()
        {
            if (!VbGame.On)
            {
                Disable();
                return;
            }
            double seconds = (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds;
            (bool rain, bool storm) = VbRain.At(seconds);
            VbRain.Open = cell => !VbMobs.Covered(VbWorld.Middle(cell));
            VbRain.Set(rain, storm);
            bool falls = rain && ToyPlayer.Ready && VbRealm.Of(VbWorld.CellAt(ToyPlayer.Head)) == null;
            if (shown != falls)
            {
                shown = falls;
                Visual.WeatherChange(falls);
            }
            if (storm && falls)
                Storm(seconds);
            else
                coming.Clear();
            if (bolt != null)
            {
                float left = gone - Time.time;
                bolt.enabled = left > 0f && (DisasterFx.NoFlash || left > Shown * 0.66f || left < Shown * 0.4f);
            }
        }

        public static void Disable()
        {
            if (shown != null)
                Visual.ResetWeather();
            shown = null;
            VbRain.Set(false, false);
            coming.Clear();
            if (bolt != null)
            {
                Object.Destroy(bolt.sharedMaterial);
                Object.Destroy(bolt.gameObject);
            }
            if (speaker != null)
                Object.Destroy(speaker.gameObject);
            bolt = null;
            speaker = null;
            foreach (AudioClip clip in thunder)
                if (clip != null)
                    Object.Destroy(clip);
            Array.Clear(thunder, 0, Thunders);
            asked = false;
        }

        private static void Storm(double seconds)
        {
            if (!asked)
            {
                asked = true;
                for (int i = 0; i < Thunders; i++)
                {
                    int at = i;
                    Libraries.Core.Assets.LoadServerSound($"Audio/Mods/Disasters/thunder_near{i + 1}.ogg", clip =>
                    {
                        if (asked && thunder[at] == null)
                            thunder[at] = clip;
                        else
                            Object.Destroy(clip);
                    });
                }
            }
            int now = (int)(seconds / VbRain.Slot % 100000000);
            Vector3 head = ToyPlayer.Head;
            if (now != slot)
            {
                slot = now;
                int x = Mathf.FloorToInt(head.x / VbRain.Square), z = Mathf.FloorToInt(head.z / VbRain.Square);
                float into = (float)(seconds % VbRain.Slot);
                for (int i = -Around; i <= Around; i++)
                    for (int j = -Around; j <= Around; j++)
                        if (VbRain.Strikes(slot, x + i, z + j, out Vector2 place, out float late))
                            coming.Add((Time.time + late - into, place, slot * 31 + i * 7 + j));
            }
            for (int i = coming.Count - 1; i >= 0; i--)
                if (Time.time >= coming[i].at)
                {
                    (float _, Vector2 place, int seed) = coming[i];
                    coming.RemoveAt(i);
                    if (Ground(new Vector3(place.x, head.y, place.y), out Vector3 hit))
                        Strike(hit, seed);
                }
        }

        /// <summary>The top of the map or of what is built on it.</summary>
        private static bool Ground(Vector3 at, out Vector3 hit)
        {
            bool found = Physics.Raycast(at + Vector3.up * 70f, Vector3.down, out RaycastHit ray, 190f, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore);
            hit = ray.point;
            if (!found)
                return false;
            Vector3Int cell = VbWorld.CellAt(hit);
            for (int up = 64; up >= 0; up--)
                if (VbWorld.BlockAt(cell + Vector3Int.up * up)?.Solid == true)
                {
                    hit.y = (cell.y + up + 1) * VbWorld.Cell;
                    break;
                }
            return true;
        }

        private static void Strike(Vector3 hit, int seed)
        {
            System.Random random = new System.Random(seed);
            float Next(float most) => ((float)random.NextDouble() * 2f - 1f) * most;
            if (bolt == null)
            {
                bolt = new GameObject("iiMenu_VbLightning").AddComponent<LineRenderer>();
                bolt.transform.SetParent(ToyWorld.Root, false);
                bolt.sharedMaterial = new Material(ToyPlayer.UnlitShader) { name = "iiMenu_VbLightning", color = new Color(0.78f, 0.82f, 1f) };
                bolt.startWidth = 0.7f;
                bolt.endWidth = 0.25f;
                bolt.positionCount = 14;
            }
            for (int i = 0; i < bolt.positionCount; i++)
            {
                float up = 1f - i / (bolt.positionCount - 1f);
                bolt.SetPosition(i, hit + Vector3.up * (up * 80f) + (up > 0f ? new Vector3(Next(2.5f), 0f, Next(2.5f)) : Vector3.zero));
            }
            gone = Time.time + Shown;
            bolt.enabled = true;

            Vector3 head = ToyPlayer.Head, way = hit - head;
            if (speaker == null)
            {
                speaker = new GameObject("iiMenu_VbThunder").AddComponent<AudioSource>();
                speaker.transform.SetParent(ToyWorld.Root, false);
                speaker.spatialBlend = 0.6f;
                speaker.minDistance = 10f;
            }
            speaker.transform.position = head + way.normalized * 8f;
            if (thunder[random.Next(Thunders)] is AudioClip clip && clip != null)
                speaker.PlayOneShot(clip, VbSounds.Volume * Mathf.Lerp(1f, 0.35f, way.magnitude / 100f));

            Vector3 body = head + Vector3.down * (0.4f * ToyPlayer.Scale);
            if ((body - hit).sqrMagnitude < Reach * Reach)
            {
                VbPlayer.Hurt(5f, "Lightning", Vector3.zero);
                VbPlayer.Body.Burning = Mathf.Max(VbPlayer.Body.Burning, 8f);
            }
            if (!VbWorld.Hosting)
                return;
            VbFire.Strike(hit + Vector3.up * 0.1f, 0f);
            foreach (VbMob mob in VbMobs.All.ToArray())
                if ((mob.Position - hit).sqrMagnitude < Reach * Reach)
                {
                    if (mob.Kind == VbMobKind.Pig && VbMobs.Spawn(VbMobKind.Piglin, mob.Position) != null)
                        mob.Gone = true;
                    else
                        mob.Hurt(5f, Vector3.zero, null);
                }
        }
    }
}
