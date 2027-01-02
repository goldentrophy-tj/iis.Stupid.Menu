/*
 * ii's Stupid Menu  Modules/Classes/Disasters/Disaster.cs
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
using iiMenu.Libraries.Core;
using UnityEngine;

namespace iiMenu.Modules.Classes.Disasters
{
    /// <summary>They are sent as numbers, so only add new ones at the end.</summary>
    public enum DisasterKind : byte { Tornado, Thunderstorm, Earthquake, Tsunami, Volcano, Meteors, Blizzard, Sandstorm }

    /// <summary>What the weather looks like right now. Every disaster adds its part with the Add methods, and the strongest one wins.</summary>
    public sealed class DisasterMood
    {
        /// <summary>How much of the light is gone, how thick the haze is for each meter, and how much of the sky is covered.</summary>
        public float dark, haze, sky;
        public Color hazeColor, skyDark, skyLight, light;
        /// <summary>How fast the clouds move, how much they turn around the spot, and how much rain hangs under them far away.</summary>
        public float cloudSpeed, cloudTurn, cloudRain;
        public Vector3 cloudSpot;
        /// <summary>How much falls from the sky, from 0 to 1.</summary>
        public float rain, snow, sand, ash, hail;
        private float hazeWeight, skyWeight;

        public void Clear()
        {
            dark = haze = sky = cloudSpeed = cloudTurn = cloudRain = rain = snow = sand = ash = hail = hazeWeight = skyWeight = 0f;
            hazeColor = skyDark = skyLight = Color.clear;
            light = Color.white;
        }

        public void AddHaze(Color color, float thickness)
        {
            hazeWeight += thickness;
            hazeColor = Color.Lerp(hazeColor, color, hazeWeight > 0f ? thickness / hazeWeight : 0f);
            haze = Mathf.Max(haze, thickness);
        }

        public void AddSky(float cover, Color darkest, Color lightest, float speed = 1f, float rainFar = 0f)
        {
            skyWeight += cover;
            float share = skyWeight > 0f ? cover / skyWeight : 0f;
            skyDark = Color.Lerp(skyDark, darkest, share);
            skyLight = Color.Lerp(skyLight, lightest, share);
            cloudSpeed = Mathf.Lerp(cloudSpeed, speed, share);
            cloudRain = Mathf.Max(cloudRain, rainFar * cover);
            sky = Mathf.Max(sky, cover);
        }

        public void AddDark(float amount, Color color)
        {
            if (amount <= dark)
                return;
            dark = amount;
            light = color;
        }
    }

    /// <summary>
    /// One disaster. Where it goes and when something happens in it must only depend on the seed and the age, never on UnityEngine.Random or on a player.
    /// That way everyone it is shared with sees the same one without any more packets.
    /// </summary>
    public abstract class Disaster
    {
        public DisasterKind kind;
        /// <summary>0 is your own, everything else is the actor number of who started it.</summary>
        public int owner;
        public uint seed;
        public Vector3 spot;
        /// <summary>Heading is in degrees. Length is how many seconds it lasts.</summary>
        public float heading, size = 1f, strength = 1f, length = 60f, age;
        /// <summary>Everything it makes goes under this. It is destroyed with the disaster.</summary>
        public Transform root;

        protected virtual float Rise => 6f;
        protected virtual float Fade => 8f;

        /// <summary>1 near the spot, and 0 so far away that it is another map.</summary>
        public float Close => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(170f, 260f, Vector3.Distance(ToyPlayer.Head, spot)));
        /// <summary>0 before it starts, after it ends and far away from it, 1 in between.</summary>
        public float Life => Ease(Rise, Fade) * Close;
        /// <summary>Like Life, but with its own times, and the same for everyone.</summary>
        protected float Ease(float rise, float fade) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / rise)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((length - age) / fade));
        public bool Done => age >= length;
        public Vector3 Facing => Quaternion.Euler(0f, heading, 0f) * Vector3.forward;

        public void Stop() => length = Mathf.Min(length, age + Fade * Mathf.Clamp01(age / Rise));

        /// <summary>The materials are ready when this is called.</summary>
        public abstract void Begin();
        /// <summary>Every frame, for looks and sounds. Age is already moved on.</summary>
        public abstract void Tick(float delta);
        public virtual void Paint(DisasterMood mood) { }
        /// <summary>How the air moves at a point, in meters per second. Walls and roofs are taken care of by who asks.</summary>
        public virtual Vector3 Wind(Vector3 point) => Vector3.zero;
        /// <summary>Every physics step, for everything that moves the player and is not wind. Return the new velocity. Use DisasterForce for it.</summary>
        public virtual Vector3 Push(Vector3 velocity, float delta) => velocity;
        /// <summary>Free the meshes and materials you made and stop your sounds.</summary>
        public virtual void End() { }

        /// <summary>A random number from 0 to 1 that is always the same one for this disaster.</summary>
        public float Roll(int number)
        {
            unchecked
            {
                uint value = seed * 2654435761u + (uint)number * 374761393u;
                value = (value ^ value >> 15) * 2246822519u;
                value = (value ^ value >> 13) * 3266489917u;
                return ((value ^ value >> 16) & 0xFFFFFF) / 16777216f;
            }
        }

        public float Roll(int number, float from, float to) => Mathf.Lerp(from, to, Roll(number));

        /// <summary>Wanders smoothly between -1 and 1 and starts at 0. One step of time is about one turn.</summary>
        public float Drift(float time, int channel)
        {
            float a = Roll(9000 + channel) * 6.28f, b = Roll(9100 + channel) * 6.28f, c = Roll(9200 + channel) * 6.28f;
            float At(float t) => Mathf.Sin(t * 2.1f + a) * 0.5f + Mathf.Sin(t * 3.7f + b) * 0.3f + Mathf.Sin(t * 6.9f + c) * 0.2f;
            return Mathf.Clamp(At(time) - At(0f), -1f, 1f);
        }

        /// <summary>The floor under a point, or its own height when there is none.</summary>
        public static Vector3 Ground(Vector3 point, float above = 12f, float below = 40f)
        {
            if (Physics.Raycast(point + Vector3.up * above, Vector3.down, out RaycastHit hit, above + below, ToyPlayer.MapMask, QueryTriggerInteraction.Ignore))
                point.y = hit.point.y;
            return point;
        }

        protected T Own<T>(T asset) where T : Object
        {
            OwnedAssets.Track(root.gameObject, asset);
            return asset;
        }
    }
}
