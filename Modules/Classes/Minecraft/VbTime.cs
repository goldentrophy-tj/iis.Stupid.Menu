/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/VbTime.cs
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

using iiMenu.Modules.Classes.Lighting;
using iiMenu.Modules.Classes.Minecraft.Mobs;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft
{
    /// <summary>A day of 20 minutes like in Minecraft. It moves the game's own clock, so the sky and the light of the map follow. Everyone gets the same time from the world clock.</summary>
    public static class VbTime
    {
        public const int Day = 24000, Length = 1200;
        private const float SleepFor = 15f;
        private static readonly Dictionary<int, float> asleep = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> rested = new Dictionary<int, float>();
        private static string[] names;
        private static float[] keys;

        public static bool On { get; private set; }

        /// <summary>0 is sunrise, 6000 noon, 12000 sunset and 18000 midnight.</summary>
        public static float Ticks => (float)(((DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds + VbWorld.Slept) % Length) * 20f;

        public static bool Night => Ticks > 13188f && Ticks < 22812f;
        public static bool CanSleep => Ticks > 12542f && Ticks < 23460f;

        /// <summary>Light of the sky from 4 to 15.</summary>
        public static int Sky => Mathf.RoundToInt(Mathf.Lerp(4f, 15f, Ticks < 18000f ? Mathf.InverseLerp(13670f, 12040f, Ticks) : Mathf.InverseLerp(22331f, 23961f, Ticks)));

        public static void Enable()
        {
            On = true;
            VbWorld.Rests = Sleep;
        }

        public static void Update() => Turn(Ticks / Day * 360f);

        /// <summary>Puts the sun of the game at this angle. 0 is sunrise and 90 noon.</summary>
        internal static void Turn(float angle)
        {
            BetterDayNightManager clock = BetterDayNightManager.instance;
            if (clock == null || !clock.computerInit || clock.totalSeconds <= 0 || clock.timeOfDayRange == null || clock.dayNightLightmapNames == null)
                return;
            int count = Mathf.Min(clock.timeOfDayRange.Length, clock.dayNightLightmapNames.Length);
            if (names != clock.dayNightLightmapNames || keys.Length != count)
                keys = LightingSky.Keys(names = clock.dayNightLightmapNames, count);
            double wanted = Seconds(angle, keys, clock.timeOfDayRange), base0 = (wanted - Time.realtimeSinceStartup * clock.timeMultiplier) % clock.totalSeconds;
            clock.baseSeconds = base0 < 0 ? base0 + clock.totalSeconds : base0;
        }

        public static void Disable()
        {
            On = false;
            VbWorld.Rests = null;
            asleep.Clear();
            rested.Clear();
            GiveBack();
        }

        /// <summary>The game reads the real time again.</summary>
        internal static void GiveBack()
        {
            if (BetterDayNightManager.instance != null)
                BetterDayNightManager.instance.computerInit = false;
        }

        /// <summary>The seconds of the game's day where the sun is at this angle. Every time of day starts at its own angle.</summary>
        internal static double Seconds(float angle, float[] keys, double[] hours)
        {
            double at = 0;
            for (int i = 0; i < keys.Length; i++)
            {
                float long1 = Mathf.Repeat(keys[(i + 1) % keys.Length] - keys[i], 360f), into = Mathf.Repeat(angle - keys[i], 360f);
                if (into < long1)
                    return (at + hours[i] * (into / long1)) * 3600.0;
                at += hours[i];
            }
            return 0;
        }

        /// <summary>True for who was here for three days without sleeping, like in Minecraft.</summary>
        internal static bool Tired(int actor)
        {
            if (!On)
                return false;
            if (!rested.TryGetValue(actor, out float since))
                rested[actor] = since = Time.time;
            return Time.time - since >= Length * 3;
        }

        private static bool Sleep(int actor)
        {
            if (!CanSleep)
                return false;
            asleep[actor] = Time.time + SleepFor;
            if (!VbNet.All(who => asleep.TryGetValue(who, out float until) && until > Time.time))
                return true;
            asleep.Clear();
            rested.Clear();
            VbMobs.Morning();
            VbWorld.Slept = (VbWorld.Slept + Mathf.CeilToInt((Day - Ticks) / 20f)) % Length;
            return true;
        }
    }
}
