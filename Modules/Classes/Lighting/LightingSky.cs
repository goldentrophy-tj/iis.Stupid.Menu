/*
 * ii's Stupid Menu  Modules/Classes/Lighting/LightingSky.cs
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
using UnityEngine;

namespace iiMenu.Modules.Classes.Lighting
{
    /// <summary>
    /// Turns the game's clock into a sun, a moon and a star field that move without jumps.
    /// Sun and moon share one angle: 0 is sunrise, 90 is noon, 180 is sunset and 270 is midnight.
    /// </summary>
    public sealed class LightingSky
    {
        private const float SunriseHeading = 56f;
        private const float SunTilt = 18f;
        private const float MoonTilt = -24f;
        private const float SettleTime = 1.4f;

        // Where the moon is painted on the forest's night sky, and the middle of that dome
        private static readonly Vector3 GameMoon = new Vector3(-47.1f, 282f, 15.6f);
        private static readonly Vector3 GameDome = new Vector3(-45.2f, -50.9f, -69.3f);
        private const float GameDomeRadius = 350f;

        private static readonly Color SunLow = new Color(1f, 0.42f, 0.16f);
        private static readonly Color SunMiddle = new Color(1f, 0.76f, 0.50f);
        private static readonly Color SunHigh = new Color(1f, 0.95f, 0.86f);
        private static readonly Color MoonColor = new Color(0.40f, 0.52f, 0.84f);

        public Vector3 Sun { get; private set; } = Vector3.up;
        public Vector3 Moon { get; private set; } = Vector3.down;
        public Matrix4x4 Stars { get; private set; } = Matrix4x4.identity;

        /// <summary>Direction the strongest light travels in.</summary>
        public Vector3 LightDirection { get; private set; } = Vector3.down;
        public Color LightColor { get; private set; } = Color.white;
        /// <summary>0 while the light changes over from sun to moon, so shadows never jump.</summary>
        public float LightStrength { get; private set; } = 1f;
        public float Day { get; private set; } = 1f;

        private string[] names;
        private float[] keys = Array.Empty<float>();
        private float angle;
        private float velocity;
        private float drift;
        private bool ready;
        private Vector3 bakedLight = Vector3.down;

        /// <param name="ownSky">True when the procedural sky is showing, false when the game's sky or a picture is.</param>
        /// <param name="heading">Compass direction the light comes from, or null to follow the time of day.</param>
        /// <param name="height">Degrees above the horizon, or null to follow the time of day.</param>
        public void Update(BetterDayNightManager clock, bool ownSky, float? heading, float? height, Vector3 head)
        {
            float dt = Time.unscaledDeltaTime;
            float target = 60f;
            int index = 0;
            int next = 0;
            float blend = 0f;

            if (clock != null && clock.dayNightLightmapNames != null && clock.dayNightLightmapNames.Length > 0)
            {
                if (names != clock.dayNightLightmapNames)
                    keys = Keys(names = clock.dayNightLightmapNames, clock.timeOfDayRange.Length);

                index = Mathf.Clamp(clock.currentTimeIndex, 0, keys.Length - 1);
                next = (index + 1) % keys.Length;
                blend = Mathf.Clamp01(clock.currentLerp);
                target = Sample(index, blend);
            }

            angle = ready ? Mathf.SmoothDampAngle(angle, target, ref velocity, SettleTime, Mathf.Infinity, dt) : target;
            drift = Mathf.Repeat(drift + dt * LightingDriver.StarSpeed, 360f);

            float east = SunriseHeading;
            if (heading.HasValue)
                east = Mathf.Sin(angle * Mathf.Deg2Rad) >= 0f == Mathf.Cos(angle * Mathf.Deg2Rad) >= 0f ? heading.Value : heading.Value + 180f;

            // No tilt with a fixed heading, or the sun would jump across the zenith at noon
            Sun = OnArc(angle, east, heading.HasValue ? 0f : SunTilt);
            Moon = OnArc(angle + 180f, east, heading.HasValue ? 0f : MoonTilt);
            if (height.HasValue)
            {
                Sun = OnArc(height.Value, heading ?? SunriseHeading, 0f);
                Moon = -Sun;
            }
            Stars = Matrix4x4.Rotate(Quaternion.Inverse(Quaternion.AngleAxis(-(angle + drift), Axis(SunriseHeading, SunTilt))));

            float sunHeight = Mathf.Asin(Mathf.Clamp(Sun.y, -1f, 1f)) * Mathf.Rad2Deg;
            float moonHeight = Mathf.Asin(Mathf.Clamp(Moon.y, -1f, 1f)) * Mathf.Rad2Deg;
            float sunUp = Smooth(-1f, 9f, sunHeight);
            float moonUp = 1f - Smooth(-10f, -2f, sunHeight);
            Day = Smooth(-9f, 16f, sunHeight);

            Color sun = Color.Lerp(Color.Lerp(SunLow, SunMiddle, Smooth(0f, 14f, sunHeight)), SunHigh, Smooth(12f, 45f, sunHeight));
            Color moon = MoonColor * LightingDriver.Moonlight;

            if (ownSky)
            {
                moonUp *= Smooth(2f, 14f, moonHeight);
                bool sunRules = sunHeight > -1.5f;
                LightDirection = -(sunRules ? Sun : Moon);
                LightColor = sunRules ? sun * sunUp : moon * moonUp;
                LightStrength = sunRules ? sunUp : moonUp;
            }
            else
            {
                Vector3 baked = Vector3.Slerp(Baked(index, head), Baked(next, head), Mathf.SmoothStep(0f, 1f, blend));
                if (heading.HasValue || height.HasValue)
                    baked = -OnArc(Mathf.Max(height ?? 35f, 5f), heading ?? Mathf.Atan2(-baked.x, -baked.z) * Mathf.Rad2Deg, 0f);

                bakedLight = ready ? Vector3.Slerp(bakedLight, baked, 1f - Mathf.Exp(-dt * 0.8f)) : baked;
                LightDirection = bakedLight.normalized;
                LightColor = Color.Lerp(moon * moonUp, sun, sunUp);
                LightStrength = 1f;
            }

            ready = true;
        }

        /// <summary>The angle of the sun at the start of each time of day.</summary>
        internal static float[] Keys(string[] times, int count)
        {
            count = Mathf.Clamp(count, 1, times.Length);
            float[] keys = new float[count];

            string At(int i) => (times[(i + count) % count] ?? "").ToLowerInvariant();

            for (int i = 0; i < count; i++)
            {
                string time = At(i);
                float value;
                if (time.Contains("sunrise")) value = At(i - 1).Contains("sunrise") ? 16f : 3f;
                else if (time.Contains("10am")) value = 58f;
                else if (time.Contains("3pm")) value = 122f;
                else if (time.Contains("sunset")) value = At(i + 1).Contains("sunset") ? 164f : 177f;
                else if (!time.Contains("night")) value = 90f;
                else if (!At(i - 1).Contains("night")) value = 207f;
                else if (!At(i + 1).Contains("night")) value = 330f;
                else value = 270f;

                keys[i] = value;
            }
            return keys;
        }

        // Eased through the neighbouring times, so the sun does not change speed at each one
        private float Sample(int index, float t)
        {
            float Step(int i) => Mathf.Repeat(keys[(i + 1) % keys.Length] - keys[(i + keys.Length) % keys.Length], 360f);

            float before = Step(index - 1 + keys.Length);
            float here = Step(index);
            float after = Step(index + 1);
            float start = Mathf.Min((before + here) * 0.5f, 3f * Mathf.Min(before, here));
            float end = Mathf.Min((here + after) * 0.5f, 3f * Mathf.Min(here, after));
            float t2 = t * t;
            float t3 = t2 * t;
            return keys[index] + (t3 - 2f * t2 + t) * start + (3f * t2 - 2f * t3) * here + (t3 - t2) * end;
        }

        private static Vector3 East(float heading) => Quaternion.Euler(0f, heading, 0f) * Vector3.forward;

        private static Vector3 Top(float heading, float tilt) => Quaternion.AngleAxis(tilt, East(heading)) * Vector3.up;

        private static Vector3 Axis(float heading, float tilt) => Vector3.Cross(Top(heading, tilt), East(heading));

        private static Vector3 OnArc(float degrees, float heading, float tilt)
        {
            float radians = degrees * Mathf.Deg2Rad;
            return East(heading) * Mathf.Cos(radians) + Top(heading, tilt) * Mathf.Sin(radians);
        }

        private static float Smooth(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        // Directions the game's own lightmaps were baked with, so shadows fall the same way as the baked ones
        private Vector3 Baked(int index, Vector3 head)
        {
            string time = names != null && index < names.Length ? names[index] ?? "" : "";
            bool Is(string part) => time.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
            if (Is("night"))
                return (head - GameDome).sqrMagnitude < GameDomeRadius * GameDomeRadius * 0.8f
                    ? (head - GameMoon).normalized
                    : (GameDome - GameMoon).normalized;
            if (Is("sunrise")) return new Vector3(-0.486f, -0.806f, -0.342f);
            if (Is("10am")) return new Vector3(-0.347f, -0.896f, -0.277f);
            if (Is("3pm")) return new Vector3(0.346f, -0.922f, 0.179f);
            if (Is("sunset")) return new Vector3(0.541f, -0.817f, 0.197f);
            return new Vector3(0.18f, -0.96f, 0.14f);
        }
    }
}
