/*
 * ii's Stupid Menu  Modules/Classes/Fortnite/FortGunData.cs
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

using UnityEngine;

namespace iiMenu.Modules.Classes.Fortnite
{
    public enum FortFlight : byte { Bullet, Sniper, Rocket, Grenade }

    /// <summary>One kind of gun. Lists go up with the rarity, starting at the first one it comes in. Ranges are real Fortnite meters.</summary>
    public sealed class FortGun
    {
        public string id, name, top;
        public FortAmmo ammo;
        public FortRarity first;
        public FortFlight flight;
        public bool shells, pumps, loops;
        public int magazine, pellets = 1, burst = 1;
        public float rate, burstRate, head, recoil;
        public float[] damage, structure, reload, cap, range, fall, spread;
        /// <summary>Spread is the whole cone in degrees: up to most, grow per second of firing, cool per second of rest.</summary>
        public float most, grow, cool, aimed = 1f, still = 1f;
        /// <summary>From the grip with +Z forward, in real meters.</summary>
        public Vector3 muzzle, topMuzzle, lens, topLens;

        public int Rarities => damage.Length;
        public int Index(FortRarity rarity) => Mathf.Clamp((int)rarity - (int)first, 0, Rarities - 1);
        public FortRarity Rarity(int index) => (FortRarity)((int)first + index);

        /// <summary>Epic and legendary ones often have another model.</summary>
        public bool IsTop(FortRarity rarity) => top != null && rarity >= FortRarity.Epic;
        public string File(FortRarity rarity) => IsTop(rarity) ? top : id;
        public Vector3 Muzzle(FortRarity rarity) => IsTop(rarity) ? topMuzzle : muzzle;
        public Vector3 Lens(FortRarity rarity) => IsTop(rarity) ? topLens : lens;
        public string Item(FortRarity rarity) => $"gun_{id}_{rarity}".ToLowerInvariant();

        /// <summary>How much of the damage is left that many real meters away.</summary>
        public float Falloff(float meters)
        {
            if (range == null || meters <= range[0])
                return 1f;
            for (int i = 1; i < range.Length; i++)
                if (meters < range[i])
                    return Mathf.Lerp(fall[i - 1], fall[i], (meters - range[i - 1]) / (range[i] - range[i - 1]));
            return fall[fall.Length - 1];
        }

        public float Reach => range == null ? 275f : range[range.Length - 1];

        private float Loose(int index) => spread[0] > 0f ? spread[index] / spread[0] : 1f;

        /// <summary>The heat after one more round.</summary>
        public float Heat(float heat, int index) => Mathf.Min(heat + grow * Loose(index) / (burst > 1 ? burstRate : rate), most * Loose(index) - spread[index]);
        public float Cool(float heat, int index, float seconds) => Mathf.Max(0f, heat - cool * Loose(index) * seconds);

        /// <summary>The cone of the next round. The first one from a calm hand goes straight.</summary>
        public float Cone(float heat, int index, bool aiming, bool calm)
        {
            if (calm && heat <= 0f && pellets == 1 && flight != FortFlight.Sniper)
                return 0f;
            return (spread[index] + heat) * (aiming ? aimed : 1f) * (calm ? still : 1f);
        }

        /// <summary>Where the pellets of a shotgun go, up and sideways, in parts of the cone.</summary>
        public static readonly Vector2[] Pattern =
        {
            new Vector2(0f, 0f), new Vector2(0.15f, 0f), new Vector2(-0.11f, -0.08f), new Vector2(-0.11f, 0.08f), new Vector2(0.05f, 0.13f),
            new Vector2(0.05f, -0.13f), new Vector2(0.19f, -0.19f), new Vector2(-0.19f, -0.19f), new Vector2(0.19f, 0.19f), new Vector2(-0.19f, 0.19f)
        };

        /// <summary>How far along the ray a capsule starts, or -1. The way has a length of one. A capsule without a length is a ball.</summary>
        public static float Capsule(Vector3 from, Vector3 way, Vector3 a, Vector3 b, float radius)
        {
            Vector3 line = b - a, off = from - a;
            float length = line.sqrMagnitude, best = -1f;
            if (length > 0.000001f)
            {
                Vector3 flatWay = way - line * (Vector3.Dot(way, line) / length), flatOff = off - line * (Vector3.Dot(off, line) / length);
                float middle = Vector3.Dot(off, line) / length;
                if (flatOff.sqrMagnitude <= radius * radius && middle >= 0f && middle <= 1f)
                    return 0f;
                float square = flatWay.sqrMagnitude, half = Vector3.Dot(flatWay, flatOff), root = half * half - square * (flatOff.sqrMagnitude - radius * radius);
                if (square > 0.000001f && root >= 0f)
                {
                    float at = (-half - Mathf.Sqrt(root)) / square, along = Vector3.Dot(off + way * at, line) / length;
                    if (at >= 0f && along >= 0f && along <= 1f)
                        best = at;
                }
            }
            best = Nearest(best, Ball(from, way, a, radius));
            return Nearest(best, Ball(from, way, b, radius));
        }

        private static float Ball(Vector3 from, Vector3 way, Vector3 center, float radius)
        {
            Vector3 off = from - center;
            float half = Vector3.Dot(way, off), outside = off.sqrMagnitude - radius * radius, root = half * half - outside;
            if (outside <= 0f)
                return 0f;
            return root < 0f || half > 0f ? -1f : -half - Mathf.Sqrt(root);
        }

        private static float Nearest(float a, float b) => a < 0f ? b : b < 0f ? a : Mathf.Min(a, b);

        /// <summary>How far your own head or chest is from the muzzle, or -1. The barrel has to point within 45 degrees of it, so a gun held against the body never counts.</summary>
        public static float Self(Vector3 muzzle, Vector3 way, Vector3 skull, float size, out bool head)
        {
            Vector3 middle = skull + Vector3.up * (0.04f * size);
            float top = Aimed(muzzle, way, middle, middle, 0.13f * size), body = Aimed(muzzle, way, skull + Vector3.down * (0.48f * size), skull + Vector3.down * (0.24f * size), 0.15f * size);
            head = top >= 0f && (body < 0f || top <= body);
            return head ? top : body;
        }

        private static float Aimed(Vector3 muzzle, Vector3 way, Vector3 low, Vector3 high, float radius)
        {
            Vector3 nearest = new Vector3(low.x, Mathf.Clamp(muzzle.y, low.y, high.y), low.z);
            return Vector3.Dot((nearest - muzzle).normalized, way) > 0.707f ? Capsule(muzzle, way, low, high, radius) : -1f;
        }

        // The numbers are from AthenaRangedWeapons in the data of Fortnite 44.10
        public static readonly FortGun[] All =
        {
            new FortGun { id = "ar", name = "Assault Rifle", ammo = FortAmmo.Medium, first = FortRarity.Common, magazine = 30, rate = 5.5f, head = 1.5f, recoil = 4f,
                damage = new[] { 30f, 31f, 33f }, structure = new[] { 30f, 31f, 33f }, reload = new[] { 2.75f, 2.625f, 2.5f },
                range = new[] { 50f, 75f, 100f, 275f }, fall = new[] { 1f, 0.8f, 0.68f, 0.68f }, spread = new[] { 2.993f, 2.921f, 2.85f }, most = 5.775f, grow = 7.35f, cool = 3.413f, aimed = 0.6f, still = 0.55f,
                muzzle = new Vector3(0f, 0.071f, 0.6f) },
            new FortGun { id = "scar", name = "SCAR", ammo = FortAmmo.Medium, first = FortRarity.Epic, magazine = 25, rate = 5.5f, head = 1.5f, recoil = 4f,
                damage = new[] { 35f, 36f }, structure = new[] { 35f, 36f }, reload = new[] { 2.375f, 2.25f },
                range = new[] { 50f, 75f, 100f, 275f }, fall = new[] { 1f, 0.8f, 0.68f, 0.68f }, spread = new[] { 2.28f, 2.138f }, most = 4.4f, grow = 5.6f, cool = 2.6f, aimed = 0.3f, still = 0.85f,
                muzzle = new Vector3(0f, 0.074f, 0.685f) },
            new FortGun { id = "burst", name = "Burst Assault Rifle", ammo = FortAmmo.Medium, first = FortRarity.Common, magazine = 20, rate = 2.4f, head = 1.5f, burst = 2, burstRate = 8f, recoil = 3f,
                damage = new[] { 31f, 32f, 34f, 36f, 37f }, structure = new[] { 31f, 32f, 34f, 36f, 37f }, reload = new[] { 2.75f, 2.625f, 2.5f, 2.375f, 2.25f },
                range = new[] { 50f, 75f, 100f, 275f }, fall = new[] { 1f, 0.95f, 0.9f, 0.9f }, spread = new[] { 2.708f, 2.565f, 2.422f, 2.28f, 2.138f }, most = 5.225f, grow = 6.65f, cool = 3.087f, aimed = 0.4f, still = 0.6f,
                muzzle = new Vector3(0f, 0.095f, 0.578f) },
            new FortGun { id = "pump", name = "Pump Shotgun", ammo = FortAmmo.Shells, first = FortRarity.Common, top = "pump_top", shells = true, pumps = true, magazine = 5, rate = 0.7f, head = 2f, pellets = 10, cap = new[] { 165f, 175f, 185f, 195f, 205f }, recoil = 9f,
                damage = new[] { 8.7f, 9.5f, 10.3f, 11.1f, 11.9f }, structure = new[] { 4.5f, 4.8f, 5f, 5.3f, 5.5f }, reload = new[] { 5.22f, 4.86f, 4.5f, 4.14f, 3.78f },
                range = new[] { 6.4f, 12.8f, 17.92f, 30.72f }, fall = new[] { 1f, 0.6f, 0.35f, 0.11f }, spread = new[] { 4.176f, 3.888f, 3.6f, 3.312f, 3.024f }, most = 5.568f, grow = 4.93f, cool = 7.395f, aimed = 0.78f, still = 0.92f,
                muzzle = new Vector3(0f, 0.055f, 0.742f), topMuzzle = new Vector3(0f, 0.075f, 0.718f) },
            new FortGun { id = "tac", name = "Tactical Shotgun", ammo = FortAmmo.Shells, first = FortRarity.Common, shells = true, pumps = true, magazine = 8, rate = 1.5f, head = 1.75f, pellets = 10, cap = new[] { 120f, 125f, 130f, 135f, 140f }, recoil = 4f,
                damage = new[] { 7.9f, 8.4f, 8.8f, 9.2f, 9.7f }, structure = new[] { 5f, 5.2f, 5.5f, 5.8f, 6.1f }, reload = new[] { 6.27f, 5.985f, 5.7f, 5.415f, 5.13f },
                range = new[] { 7.68f, 17.92f, 25f, 30.72f }, fall = new[] { 1f, 0.6f, 0.25f, 0.13f }, spread = new[] { 5.4f, 5.13f, 4.86f, 4.59f, 4.32f }, most = 10.75f, grow = 4.25f, cool = 8.5f, aimed = 0.72f, still = 0.92f,
                muzzle = new Vector3(0f, 0.07f, 0.533f) },
            new FortGun { id = "smg", name = "Submachine Gun", ammo = FortAmmo.Light, first = FortRarity.Common, top = "smg_top", loops = true, magazine = 36, rate = 11f, head = 1.75f, recoil = 8f,
                damage = new[] { 15f, 16f, 17f, 18f, 19f }, structure = new[] { 15f, 16f, 17f, 18f, 19f }, reload = new[] { 2.42f, 2.31f, 2.2f, 2.09f, 1.98f },
                range = new[] { 20f, 30f, 40f, 275f }, fall = new[] { 1f, 0.7f, 0.45f, 0.45f }, spread = new[] { 2.975f, 2.8f, 2.625f, 2.45f, 2.275f }, most = 3.697f, grow = 3.4f, cool = 4.361f, aimed = 0.725f, still = 0.9f,
                muzzle = new Vector3(0f, 0.064f, 0.43f), topMuzzle = new Vector3(0f, 0.078f, 0.442f) },
            new FortGun { id = "pistol", name = "Pistol", ammo = FortAmmo.Light, first = FortRarity.Common, magazine = 16, rate = 6.75f, head = 2f, recoil = 3f,
                damage = new[] { 24f, 25f, 26f }, structure = new[] { 24f, 25f, 26f }, reload = new[] { 1.54f, 1.47f, 1.4f },
                range = new[] { 28f, 47.5f, 70f, 275f }, fall = new[] { 1f, 0.85f, 0.75f, 0.65f }, spread = new[] { 3.465f, 3.308f, 3.15f }, most = 7.04f, grow = 4.95f, cool = 3.465f, aimed = 0.6f, still = 0.85f,
                muzzle = new Vector3(0.005f, 0.086f, 0.255f) },
            new FortGun { id = "deagle", name = "Hand Cannon", ammo = FortAmmo.Heavy, first = FortRarity.Rare, magazine = 7, rate = 0.8f, head = 2f, recoil = 8f,
                damage = new[] { 76f, 80f, 84f }, structure = new[] { 95f, 100f, 105f }, reload = new[] { 2.2f, 2.09f, 1.98f },
                range = new[] { 35f, 60f, 85f, 275f }, fall = new[] { 1f, 0.8f, 0.67f, 0.67f }, spread = new[] { 2.52f, 2.362f, 2.205f }, most = 5.2f, grow = 10.2f, cool = 2.2f, aimed = 0.55f, still = 0.85f,
                muzzle = new Vector3(0f, 0.091f, 0.28f) },
            new FortGun { id = "sniper", name = "Bolt-Action Sniper Rifle", ammo = FortAmmo.Heavy, first = FortRarity.Common, top = "sniper_top", flight = FortFlight.Sniper, magazine = 1, rate = 0.75f, head = 2.5f, recoil = 5f,
                damage = new[] { 99f, 105f, 110f, 116f, 121f }, structure = new[] { 95f, 100f, 105f, 110f, 116f }, reload = new[] { 3.3f, 3.15f, 3f, 2.5f, 2.35f },
                spread = new[] { 33f, 31.5f, 30f, 28.5f, 27f }, most = 55f, grow = 22f, cool = 4.4f, aimed = 0f, still = 0.4f,
                muzzle = new Vector3(0f, 0.094f, 0.897f), topMuzzle = new Vector3(0f, 0.091f, 1.002f), lens = new Vector3(0f, 0.185f, -0.073f), topLens = new Vector3(0f, 0.193f, -0.003f) },
            new FortGun { id = "minigun", name = "Minigun", ammo = FortAmmo.Light, first = FortRarity.Rare, loops = true, magazine = 0, rate = 12f, head = 1.5f, recoil = 4f,
                damage = new[] { 19f, 20f, 21f }, structure = new[] { 30f, 32f, 33f }, reload = new[] { 5f, 4.75f, 4.5f },
                spread = new[] { 2.8f, 2.625f, 2.45f }, most = 7.2f, grow = 4f, cool = 1.6f, aimed = 0.65f, still = 0.55f,
                muzzle = new Vector3(0f, 0.048f, 1.298f) },
            new FortGun { id = "rocket", name = "Rocket Launcher", ammo = FortAmmo.Rockets, first = FortRarity.Common, top = "rocket_top", flight = FortFlight.Rocket, magazine = 1, rate = 0.75f, head = 1f, recoil = 4.5f,
                damage = new[] { 74f, 89f, 105f, 121f, 137f }, structure = new[] { 270f, 285f, 300f, 315f, 330f }, reload = new[] { 4.55f, 4.025f, 3.5f, 2.975f, 2.45f },
                spread = new[] { 1.4f, 1.3f, 1.2f, 1f, 1.1f }, most = 4.2f, grow = 0f, cool = 2.8f, aimed = 1f, still = 1f,
                muzzle = new Vector3(0f, 0.134f, 0.45f), topMuzzle = new Vector3(0f, 0.147f, 0.42f) },
            new FortGun { id = "gl", name = "Grenade Launcher", ammo = FortAmmo.Rockets, first = FortRarity.Rare, flight = FortFlight.Grenade, magazine = 6, rate = 1f, head = 1f, recoil = 11f,
                damage = new[] { 70f, 74f, 77f }, structure = new[] { 200f, 210f, 220f }, reload = new[] { 3f, 2.85f, 2.7f },
                spread = new[] { 0f, 0f, 0f }, most = 0f, grow = 0f, cool = 0f, aimed = 1f, still = 1f,
                muzzle = new Vector3(0f, 0.106f, 0.469f) }
        };
    }
}
