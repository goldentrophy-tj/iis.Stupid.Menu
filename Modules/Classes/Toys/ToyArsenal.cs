/*
 * ii's Stupid Menu  Modules/Classes/Toys/ToyArsenal.cs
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
using System.Linq;
using UnityEngine;
using static iiMenu.Modules.Classes.ToyKit;

namespace iiMenu.Modules.Classes
{
    public enum ToyFire { Bullet, Shot, Beam, Rail, Arc, Melee, Throw, Shield, Return, Bow }

    public sealed class ToyShotSpec
    {
        public float speed = 20f, gravity = 1f, size = 0.05f, blast, fuse = 8f, bounce = -1f;
        public bool sticky, remote, hole, nuke, trail;
        /// <summary>0 is no arrow, then the kinds of ToyBow plus one.</summary>
        public byte arrow;
    }

    /// <summary>One line of the weapon table. +Z is where it points, +Y is up and the fist is at zero.</summary>
    public sealed class ToyWeapon
    {
        public string name, sound;
        public ToyFire fire;
        public float damage, rate = 4f, spread, reload = 1.2f, kick = 1f, warmup, pitch;
        public int magazine, pellets = 1;
        public bool auto, comesBack;
        public Color color = new Color(1f, 0.8f, 0.4f);
        public Vector3 muzzle, bladeStart, bladeEnd, spinAt, scopeAt;
        public float bladeRadius = 0.06f;
        public ToyShotSpec shot;
        public Action<ToyMesh> build, spin;
    }

    public static class ToyArsenal
    {
        private static readonly Color32 Black = Rgb(38, 40, 46), Gray = Rgb(92, 98, 108), Silver = Rgb(176, 184, 194), Wood = Rgb(150, 92, 48), DarkWood = Rgb(98, 58, 32),
            Orange = Rgb(255, 128, 32), Yellow = Rgb(252, 204, 56), Red = Rgb(214, 52, 46), Olive = Rgb(104, 116, 66), White = Rgb(236, 240, 244), Cyan = Rgb(70, 226, 255),
            Purple = Rgb(170, 84, 255), Blue = Rgb(56, 112, 226), Green = Rgb(80, 220, 110), Tan = Rgb(196, 168, 120);

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static Vector2 P(float z, float y) => new Vector2(z, y);

        private static ToyMesh Grip(this ToyMesh mesh, Color32 color, float z = 0f) =>
            mesh.At(V(0f, -0.045f, z - 0.012f), V(14f, 0f, 0f)).Box(Vector3.zero, V(0.032f, 0.11f, 0.044f), color)
                .At(V(0f, 0.004f, z + 0.045f)).Box(V(0f, -0.034f, 0f), V(0.01f, 0.006f, 0.05f), color).Box(V(0f, -0.018f, 0.026f), V(0.01f, 0.036f, 0.006f), color).Box(V(0f, -0.014f, 0f), V(0.007f, 0.026f, 0.008f), Silver)
                .At(Vector3.zero);

        public static readonly ToyWeapon[] All =
        {
            new ToyWeapon
            {
                name = "Pistol", fire = ToyFire.Bullet, sound = "pistol", damage = 24, rate = 7, magazine = 12, spread = 0.4f, kick = 1f, muzzle = V(0, 0.034f, 0.17f),
                build = m => m.Grip(Black).Box(V(0, 0.036f, 0.055f), V(0.034f, 0.036f, 0.215f), Silver).Box(V(0, 0.012f, 0.06f), V(0.028f, 0.02f, 0.18f), Black)
                    .Tube(V(0, 0.036f, 0.16f), V(0, 0.036f, 0.17f), 0.011f, 0.011f, Black).Box(V(0, 0.058f, 0.15f), V(0.006f, 0.01f, 0.012f), Orange, glow: true)
                    .Box(V(-0.011f, 0.058f, -0.04f), V(0.007f, 0.01f, 0.01f), Black).Box(V(0.011f, 0.058f, -0.04f), V(0.007f, 0.01f, 0.01f), Black)
                    .Box(V(0, 0.036f, -0.02f), V(0.036f, 0.028f, 0.035f), Gray)
            },
            new ToyWeapon
            {
                name = "SMG", fire = ToyFire.Bullet, sound = "smg", damage = 13, rate = 14, auto = true, magazine = 32, spread = 1.8f, kick = 0.45f, muzzle = V(0, 0.034f, 0.28f),
                build = m => m.Grip(Black).Box(V(0, 0.034f, 0.05f), V(0.042f, 0.06f, 0.26f), Gray).Tube(V(0, 0.034f, 0.18f), V(0, 0.034f, 0.28f), 0.014f, 0.014f, Black)
                    .Tube(V(0, 0.034f, 0.19f), V(0, 0.034f, 0.25f), 0.021f, 0.021f, Orange).Box(V(0, -0.075f, 0.1f), V(0.024f, 0.17f, 0.034f), Black).Box(V(0, 0.072f, 0.03f), V(0.014f, 0.018f, 0.12f), Black)
                    .Box(V(0, 0.03f, -0.13f), V(0.012f, 0.014f, 0.12f), Black).Box(V(0, 0f, -0.19f), V(0.02f, 0.085f, 0.014f), Black)
            },
            new ToyWeapon
            {
                name = "Rifle", fire = ToyFire.Bullet, sound = "rifle", damage = 27, rate = 9, auto = true, magazine = 30, spread = 0.7f, kick = 0.8f, muzzle = V(0, 0.04f, 0.5f),
                build = m => m.Grip(Black).Box(V(0, 0.036f, 0.06f), V(0.044f, 0.066f, 0.26f), Olive).Box(V(0, 0.038f, 0.27f), V(0.04f, 0.052f, 0.18f), Black, 0.85f, 0.85f)
                    .Tube(V(0, 0.04f, 0.34f), V(0, 0.04f, 0.47f), 0.011f, 0.011f, Gray).Tube(V(0, 0.04f, 0.46f), V(0, 0.04f, 0.5f), 0.018f, 0.018f, Black)
                    .Box(V(0, 0.022f, -0.17f), V(0.034f, 0.07f, 0.2f), Olive, 0.9f, 0.55f).Box(V(0, 0.016f, -0.275f), V(0.038f, 0.11f, 0.018f), Black)
                    .At(V(0, -0.07f, 0.125f), V(-12f, 0, 0)).Box(Vector3.zero, V(0.026f, 0.15f, 0.05f), Black).At(Vector3.zero)
                    .Box(V(0, 0.08f, 0.07f), V(0.02f, 0.014f, 0.2f), Black).Tube(V(0, 0.105f, 0.03f), V(0, 0.105f, 0.09f), 0.021f, 0.021f, Black, 10).Tube(V(0, 0.105f, 0.029f), V(0, 0.105f, 0.03f), 0.016f, 0.016f, Red, 10, true)
            },
            new ToyWeapon
            {
                name = "Shotgun", fire = ToyFire.Bullet, sound = "shotgun", damage = 13, pellets = 9, rate = 1.3f, magazine = 6, spread = 4.5f, reload = 1.8f, kick = 2.6f, muzzle = V(0, 0.045f, 0.52f),
                build = m => m.Grip(Wood).Box(V(0, 0.03f, 0.06f), V(0.046f, 0.062f, 0.2f), Gray).Tube(V(0, 0.046f, 0.14f), V(0, 0.046f, 0.52f), 0.016f, 0.016f, Black).Tube(V(0, 0.014f, 0.14f), V(0, 0.014f, 0.47f), 0.014f, 0.014f, Black)
                    .Box(V(0, 0.012f, 0.29f), V(0.05f, 0.045f, 0.13f), Wood).Box(V(0, 0.01f, -0.14f), V(0.038f, 0.075f, 0.22f), Wood, 0.85f, 0.6f).Box(V(0, 0.004f, -0.255f), V(0.04f, 0.095f, 0.015f), DarkWood)
                    .Box(V(0, 0.068f, 0.51f), V(0.007f, 0.012f, 0.012f), Orange, glow: true)
            },
            new ToyWeapon
            {
                name = "Sniper", fire = ToyFire.Bullet, sound = "sniper", damage = 130, rate = 0.9f, magazine = 5, reload = 2f, kick = 3.2f, muzzle = V(0, 0.04f, 0.74f), scopeAt = V(0, 0.112f, -0.045f),
                build = m => m.Grip(Black).Box(V(0, 0.03f, 0.08f), V(0.044f, 0.06f, 0.34f), Tan).Tube(V(0, 0.04f, 0.24f), V(0, 0.04f, 0.68f), 0.013f, 0.011f, Black).Box(V(0, 0.04f, 0.71f), V(0.036f, 0.026f, 0.06f), Black)
                    .Box(V(0, 0.022f, 0.3f), V(0.036f, 0.034f, 0.16f), Tan, 0.7f, 0.7f).Box(V(0, 0.012f, -0.2f), V(0.036f, 0.075f, 0.26f), Tan, 0.9f, 0.6f).Box(V(0, 0.062f, -0.23f), V(0.03f, 0.022f, 0.11f), Black).Box(V(0, 0.01f, -0.335f), V(0.04f, 0.11f, 0.016f), Black)
                    .Box(V(0, -0.03f, 0.11f), V(0.028f, 0.07f, 0.07f), Black).Tube(V(0, 0.112f, -0.04f), V(0, 0.112f, 0.17f), 0.02f, 0.02f, Black, 14).Tube(V(0, 0.112f, -0.044f), V(0, 0.112f, 0f), 0.031f, 0.027f, Black, 16, false, false)
                    .Tube(V(0, 0.112f, 0.13f), V(0, 0.112f, 0.2f), 0.024f, 0.035f, Black, 14).Tube(V(0, 0.112f, 0.2f), V(0, 0.112f, 0.201f), 0.029f, 0.029f, Cyan, 14, true)
                    .Box(V(0, 0.078f, 0.02f), V(0.014f, 0.036f, 0.024f), Gray).Box(V(0, 0.078f, 0.12f), V(0.014f, 0.036f, 0.024f), Gray).Tube(V(0.02f, 0.045f, 0f), V(0.065f, 0.03f, -0.01f), 0.006f, 0.006f, Silver).Ball(V(0.068f, 0.029f, -0.01f), Vector3.one * 0.011f, Black)
            },
            new ToyWeapon
            {
                name = "Minigun", fire = ToyFire.Bullet, sound = "smg", pitch = 0.85f, damage = 11, rate = 32, auto = true, magazine = 250, reload = 3f, spread = 2.4f, kick = 0.3f, warmup = 0.7f, muzzle = V(0, -0.02f, 0.62f), spinAt = V(0, -0.02f, 0.16f),
                build = m => m.Tube(V(0, -0.02f, -0.12f), V(0, -0.02f, 0.16f), 0.075f, 0.075f, Gray, 12).Tube(V(0, -0.02f, 0.06f), V(0, -0.02f, 0.09f), 0.082f, 0.082f, Yellow, 12).Tube(V(0, -0.02f, -0.15f), V(0, -0.02f, -0.12f), 0.05f, 0.075f, Black, 12)
                    .Box(V(0, 0.1f, 0f), V(0.026f, 0.02f, 0.2f), Black).Box(V(0, 0.075f, 0.09f), V(0.026f, 0.05f, 0.02f), Black).Box(V(0, 0.075f, -0.09f), V(0.026f, 0.05f, 0.02f), Black)
                    .Box(V(0.11f, -0.05f, 0.02f), V(0.1f, 0.13f, 0.16f), Olive).Box(V(0.11f, 0.02f, 0.02f), V(0.105f, 0.012f, 0.165f), Black),
                spin = m =>
                {
                    for (int i = 0; i < 6; i++)
                    {
                        Vector3 out_ = Quaternion.Euler(0, 0, i * 60f) * V(0, 0.045f, 0);
                        m.Tube(out_, out_ + V(0, 0, 0.46f), 0.013f, 0.013f, Black);
                    }
                    m.Tube(V(0, 0, 0.14f), V(0, 0, 0.17f), 0.066f, 0.066f, Gray, 12).Tube(V(0, 0, 0.39f), V(0, 0, 0.42f), 0.066f, 0.066f, Gray, 12);
                }
            },
            new ToyWeapon
            {
                name = "Rocket Launcher", fire = ToyFire.Shot, sound = "launcher", damage = 110, rate = 1f, magazine = 4, reload = 2.2f, kick = 2.4f, muzzle = V(0, 0.075f, 0.42f),
                shot = new ToyShotSpec { speed = 24f, gravity = 0.05f, size = 0.05f, blast = 4.5f, trail = true },
                build = m => m.Grip(Black).Tube(V(0, 0.075f, -0.42f), V(0, 0.075f, 0.4f), 0.058f, 0.058f, Olive, 12).Tube(V(0, 0.075f, 0.36f), V(0, 0.075f, 0.42f), 0.062f, 0.075f, Black, 12, false, false).Tube(V(0, 0.075f, -0.5f), V(0, 0.075f, -0.41f), 0.085f, 0.058f, Black, 12, false, false)
                    .Tube(V(0, 0.075f, 0.12f), V(0, 0.075f, 0.16f), 0.061f, 0.061f, Yellow, 12).Tube(V(0, 0.075f, 0.36f), V(0, 0.075f, 0.45f), 0.035f, 0.006f, Red, 10).Box(V(-0.075f, 0.12f, 0.06f), V(0.02f, 0.07f, 0.05f), Black).Box(V(-0.075f, 0.13f, 0.034f), V(0.012f, 0.04f, 0.004f), Cyan, glow: true)
                    .Box(V(0, -0.01f, 0.2f), V(0.03f, 0.09f, 0.035f), Black)
            },
            new ToyWeapon
            {
                name = "Grenade Launcher", fire = ToyFire.Shot, sound = "launcher", pitch = 1.4f, damage = 75, rate = 2.4f, magazine = 6, reload = 2.4f, kick = 1.6f, muzzle = V(0, 0.045f, 0.34f), spinAt = V(0, 0.02f, 0.05f),
                shot = new ToyShotSpec { speed = 17f, gravity = 1f, size = 0.035f, blast = 3.2f, bounce = 0.4f, fuse = 1.6f },
                build = m => m.Grip(Black).Tube(V(0, 0.045f, 0.14f), V(0, 0.045f, 0.34f), 0.032f, 0.032f, Gray, 12).Tube(V(0, 0.045f, 0.31f), V(0, 0.045f, 0.345f), 0.038f, 0.038f, Orange, 12).Tube(V(0, 0.045f, 0.345f), V(0, 0.045f, 0.346f), 0.025f, 0.025f, Black, 12)
                    .Box(V(0, 0.07f, 0.04f), V(0.022f, 0.02f, 0.22f), Gray).Box(V(0, 0.03f, -0.05f), V(0.04f, 0.07f, 0.03f), Gray).Box(V(0, 0.01f, -0.17f), V(0.034f, 0.07f, 0.2f), Black, 0.8f, 0.6f).Box(V(0, 0f, 0.2f), V(0.03f, 0.07f, 0.035f), Black),
                spin = m =>
                {
                    m.Tube(V(0, 0, -0.045f), V(0, 0, 0.075f), 0.062f, 0.062f, Olive, 12);
                    for (int i = 0; i < 6; i++)
                        m.Tube(Quaternion.Euler(0, 0, i * 60f) * V(0, 0.04f, 0) + V(0, 0, 0.074f), Quaternion.Euler(0, 0, i * 60f) * V(0, 0.04f, 0) + V(0, 0, 0.078f), 0.015f, 0.015f, Black);
                }
            },
            new ToyWeapon
            {
                name = "Laser", fire = ToyFire.Beam, sound = "laser", damage = 60, auto = true, magazine = 100, rate = 20, color = new Color(1f, 0.18f, 0.16f), kick = 0.05f, muzzle = V(0, 0.04f, 0.33f),
                build = m => m.Grip(Black).Box(V(0, 0.04f, 0.06f), V(0.046f, 0.064f, 0.24f), White).Box(V(0, 0.04f, 0.2f), V(0.036f, 0.046f, 0.08f), Black, 0.6f, 0.6f).Tube(V(0, 0.04f, 0.23f), V(0, 0.04f, 0.33f), 0.012f, 0.008f, Red, 8, true)
                    .Box(V(0.024f, 0.045f, 0.06f), V(0.004f, 0.014f, 0.18f), Red, glow: true).Box(V(-0.024f, 0.045f, 0.06f), V(0.004f, 0.014f, 0.18f), Red, glow: true).Box(V(0, 0.082f, 0.05f), V(0.02f, 0.02f, 0.1f), Black).Box(V(0, 0.02f, -0.1f), V(0.034f, 0.055f, 0.1f), White, 0.9f, 0.9f)
            },
            new ToyWeapon
            {
                name = "Plasma Blaster", fire = ToyFire.Shot, sound = "plasma", damage = 34, rate = 6, auto = true, magazine = 24, color = new Color(0.3f, 1f, 0.45f), kick = 0.7f, muzzle = V(0, 0.04f, 0.29f),
                shot = new ToyShotSpec { speed = 30f, gravity = 0f, size = 0.06f, blast = 0.9f, fuse = 3f },
                build = m => m.Grip(Black).Box(V(0, 0.036f, 0.03f), V(0.05f, 0.07f, 0.17f), Purple).Tube(V(0, 0.04f, 0.1f), V(0, 0.04f, 0.23f), 0.02f, 0.02f, Green, 10, true).Tube(V(0, 0.04f, 0.13f), V(0, 0.04f, 0.145f), 0.034f, 0.034f, Black, 10)
                    .Tube(V(0, 0.04f, 0.17f), V(0, 0.04f, 0.185f), 0.034f, 0.034f, Black, 10).Tube(V(0, 0.04f, 0.21f), V(0, 0.04f, 0.29f), 0.03f, 0.042f, Black, 10, false, false).Ball(V(0, 0.085f, 0f), V(0.018f, 0.018f, 0.045f), Green, glow: true).Box(V(0, 0.03f, -0.07f), V(0.034f, 0.05f, 0.05f), Black)
            },
            new ToyWeapon
            {
                name = "Railgun", fire = ToyFire.Rail, sound = "railgun", damage = 160, rate = 1f, magazine = 5, reload = 2f, kick = 3f, warmup = 0.8f, color = new Color(0.35f, 0.75f, 1f), muzzle = V(0, 0.045f, 0.62f),
                build = m =>
                {
                    m.Grip(Black).Box(V(0, 0.04f, 0.04f), V(0.054f, 0.08f, 0.26f), Gray).Box(V(0, 0.075f, 0.39f), V(0.03f, 0.022f, 0.46f), Silver).Box(V(0, 0.012f, 0.39f), V(0.03f, 0.022f, 0.46f), Silver).Box(V(0, 0.044f, 0.38f), V(0.01f, 0.018f, 0.42f), Blue, glow: true)
                        .Box(V(0, 0.02f, -0.17f), V(0.036f, 0.075f, 0.2f), Black, 0.9f, 0.7f);
                    for (int i = 0; i < 4; i++)
                        m.Box(V(0, 0.044f, 0.22f + i * 0.11f), V(0.046f, 0.095f, 0.016f), Black);
                }
            },
            new ToyWeapon
            {
                name = "Tesla Gun", fire = ToyFire.Arc, sound = "tesla", damage = 11, rate = 11, auto = true, magazine = 80, color = new Color(0.65f, 0.75f, 1f), kick = 0.2f, muzzle = V(0, 0.045f, 0.31f),
                build = m =>
                {
                    m.Grip(Wood).Box(V(0, 0.036f, 0.03f), V(0.05f, 0.07f, 0.18f), Rgb(168, 112, 52)).Tube(V(0, 0.045f, 0.11f), V(0, 0.045f, 0.29f), 0.012f, 0.012f, Silver).Ball(V(0, 0.045f, 0.31f), Vector3.one * 0.03f, Rgb(150, 190, 255), glow: true);
                    for (int i = 0; i < 5; i++)
                        m.Tube(V(0, 0.045f, 0.125f + i * 0.03f), V(0, 0.045f, 0.138f + i * 0.03f), 0.042f - i * 0.005f, 0.042f - i * 0.005f, Rgb(210, 120, 60), 12);
                    m.Tube(V(0, 0.075f, 0f), V(0, 0.115f, 0f), 0.016f, 0.016f, Rgb(150, 190, 255), 8, true).Tube(V(0, 0.115f, 0f), V(0, 0.122f, 0f), 0.02f, 0.02f, Silver);
                }
            },
            new ToyWeapon
            {
                name = "Black Hole Gun", fire = ToyFire.Shot, sound = "launcher", pitch = 0.6f, damage = 60, rate = 0.5f, magazine = 2, reload = 2.5f, color = new Color(0.6f, 0.3f, 1f), kick = 2f, muzzle = V(0, 0.05f, 0.3f),
                shot = new ToyShotSpec { speed = 11f, gravity = 0f, size = 0.09f, hole = true, fuse = 1.4f },
                build = m =>
                {
                    m.Grip(Black).Box(V(0, 0.045f, 0.02f), V(0.07f, 0.09f, 0.2f), Black).Ball(V(0, 0.05f, 0.18f), Vector3.one * 0.045f, Purple, glow: true).Box(V(0, 0.1f, 0f), V(0.03f, 0.02f, 0.12f), Purple, glow: true);
                    for (int i = 0; i < 3; i++)
                        m.At(V(0, 0.05f, 0.12f), V(0, 0, i * 120f)).Box(V(0, 0.062f, 0.08f), V(0.026f, 0.02f, 0.2f), White, 0.6f, 0.6f);
                    m.At(Vector3.zero);
                }
            },
            new ToyWeapon
            {
                name = "Katana", fire = ToyFire.Melee, sound = "swing", damage = 55, bladeStart = V(0, 0, 0.1f), bladeEnd = V(0, 0.05f, 0.88f), color = new Color(0.9f, 0.95f, 1f, 0.5f),
                build = m => m.Tube(V(0, 0, -0.13f), V(0, 0, 0.09f), 0.016f, 0.016f, Red, 8).Box(V(0, 0, -0.08f), V(0.036f, 0.036f, 0.015f), Black).Box(V(0, 0, -0.02f), V(0.036f, 0.036f, 0.015f), Black).Box(V(0, 0, 0.04f), V(0.036f, 0.036f, 0.015f), Black)
                    .Tube(V(0, 0, 0.09f), V(0, 0, 0.1f), 0.045f, 0.045f, Yellow, 12).Plate(new[] { P(0.1f, -0.014f), P(0.5f, -0.002f), P(0.8f, 0.024f), P(0.9f, 0.066f), P(0.79f, 0.052f), P(0.5f, 0.028f), P(0.1f, 0.014f) }, 0.006f, White)
            },
            new ToyWeapon
            {
                name = "Axe", fire = ToyFire.Melee, sound = "swing", pitch = 0.8f, damage = 80, bladeStart = V(0, -0.06f, 0.5f), bladeEnd = V(0, 0.18f, 0.5f), bladeRadius = 0.12f, color = new Color(1f, 1f, 1f, 0.35f),
                build = m => m.Tube(V(0, 0, -0.16f), V(0, 0, 0.58f), 0.018f, 0.016f, Wood).Box(V(0, 0, -0.08f), V(0.042f, 0.042f, 0.12f), DarkWood).Box(V(0, 0, 0.5f), V(0.045f, 0.06f, 0.08f), Gray)
                    .Plate(new[] { P(0.46f, 0.02f), P(0.38f, 0.17f), P(0.44f, 0.2f), P(0.5f, 0.21f), P(0.56f, 0.2f), P(0.62f, 0.17f), P(0.54f, 0.02f) }, 0.024f, Red).Plate(new[] { P(0.38f, 0.17f), P(0.44f, 0.225f), P(0.5f, 0.235f), P(0.56f, 0.225f), P(0.62f, 0.17f), P(0.56f, 0.198f), P(0.44f, 0.198f) }, 0.014f, White)
                    .Plate(new[] { P(0.47f, -0.02f), P(0.48f, -0.11f), P(0.53f, -0.02f) }, 0.022f, Gray)
            },
            new ToyWeapon
            {
                name = "Hammer", fire = ToyFire.Melee, sound = "swing", pitch = 0.7f, damage = 95, bladeStart = V(0, -0.13f, 0.62f), bladeEnd = V(0, 0.13f, 0.62f), bladeRadius = 0.13f, color = new Color(1f, 1f, 1f, 0.35f),
                build = m => m.Tube(V(0, 0, -0.2f), V(0, 0, 0.6f), 0.02f, 0.02f, Wood).Box(V(0, 0, -0.1f), V(0.046f, 0.046f, 0.14f), Black).Box(V(0, 0, 0.62f), V(0.15f, 0.2f, 0.15f), Gray)
                    .Box(V(0, 0.115f, 0.62f), V(0.18f, 0.05f, 0.18f), Yellow).Box(V(0, -0.115f, 0.62f), V(0.18f, 0.05f, 0.18f), Yellow)
            },
            new ToyWeapon
            {
                name = "Bat", fire = ToyFire.Melee, sound = "swing", damage = 48, bladeStart = V(0, 0, 0.25f), bladeEnd = V(0, 0, 0.72f), bladeRadius = 0.07f, color = new Color(1f, 0.9f, 0.7f, 0.35f),
                build = m => m.Tube(V(0, 0, -0.13f), V(0, 0, -0.11f), 0.027f, 0.027f, Wood).Tube(V(0, 0, -0.11f), V(0, 0, 0.08f), 0.017f, 0.017f, Black).Tube(V(0, 0, 0.08f), V(0, 0, 0.42f), 0.017f, 0.04f, Rgb(214, 164, 98), 10)
                    .Tube(V(0, 0, 0.42f), V(0, 0, 0.7f), 0.04f, 0.044f, Rgb(214, 164, 98), 10).Tube(V(0, 0, 0.7f), V(0, 0, 0.73f), 0.044f, 0.028f, Rgb(214, 164, 98), 10).Tube(V(0, 0, 0.5f), V(0, 0, 0.53f), 0.0445f, 0.045f, Red, 10)
            },
            new ToyWeapon
            {
                name = "Energy Sword", fire = ToyFire.Melee, sound = "hum", damage = 90, bladeStart = V(0, 0, 0.12f), bladeEnd = V(0, 0, 1f), bladeRadius = 0.07f, color = new Color(0.3f, 0.85f, 1f, 0.6f),
                build = m => m.Tube(V(0, 0, -0.12f), V(0, 0, 0.1f), 0.02f, 0.022f, Silver, 10).Tube(V(0, 0, -0.09f), V(0, 0, -0.03f), 0.024f, 0.024f, Black, 10).Tube(V(0, 0, 0f), V(0, 0, 0.03f), 0.025f, 0.025f, Black, 10).Box(V(0, 0.022f, 0.05f), V(0.012f, 0.01f, 0.03f), Red, glow: true)
                    .Tube(V(0, 0, 0.1f), V(0, 0, 0.96f), 0.018f, 0.018f, Cyan, 8, true).Tube(V(0, 0, 0.96f), V(0, 0, 1f), 0.018f, 0.004f, Cyan, 8, true)
            },
            new ToyWeapon
            {
                name = "Frying Pan", fire = ToyFire.Melee, sound = "clang", damage = 62, bladeStart = V(0, 0, 0.34f), bladeEnd = V(0, 0, 0.52f), bladeRadius = 0.15f, color = new Color(1f, 1f, 1f, 0.25f),
                build = m => m.Box(V(0, 0, -0.02f), V(0.03f, 0.018f, 0.2f), Black).Box(V(0, 0, 0.17f), V(0.026f, 0.014f, 0.2f), Gray).Tube(V(0, 0.0f, 0.42f), V(0, 0.012f, 0.42f), 0.14f, 0.15f, Black, 18)
                    .Tube(V(0, 0.012f, 0.42f), V(0, 0.05f, 0.42f), 0.15f, 0.165f, Black, 18, false, false).Tube(V(0, 0.012f, 0.42f), V(0, 0.015f, 0.42f), 0.138f, 0.138f, Gray, 18)
            },
            new ToyWeapon
            {
                name = "Grenade", fire = ToyFire.Throw, sound = "click", damage = 90, shot = new ToyShotSpec { gravity = 1f, size = 0.045f, blast = 4f, bounce = 0.45f, fuse = 2.4f },
                build = m => m.Ball(V(0, 0, 0.03f), V(0.042f, 0.052f, 0.042f), Olive).Tube(V(0, 0.045f, 0.03f), V(0, 0.07f, 0.03f), 0.018f, 0.016f, Gray).Box(V(0, 0.052f, 0.06f), V(0.012f, 0.05f, 0.008f), Silver).Tube(V(0.02f, 0.062f, 0.03f), V(0.026f, 0.062f, 0.03f), 0.016f, 0.016f, Yellow, 10)
            },
            new ToyWeapon
            {
                name = "Sticky Bomb", fire = ToyFire.Throw, sound = "click", damage = 100, shot = new ToyShotSpec { gravity = 1f, size = 0.045f, blast = 3.6f, sticky = true, fuse = 3f },
                build = m =>
                {
                    m.Ball(V(0, 0, 0.03f), Vector3.one * 0.045f, Rgb(46, 60, 92)).Tube(V(0, 0, 0.03f), V(0, 0.047f, 0.03f), 0.018f, 0.018f, Red, 10, true);
                    foreach (Vector3 spike in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back, Vector3.down })
                        m.Tube(spike * 0.04f + V(0, 0, 0.03f), spike * 0.062f + V(0, 0, 0.03f), 0.012f, 0.003f, Green, 6, true);
                }
            },
            new ToyWeapon
            {
                name = "Remote Charge", fire = ToyFire.Throw, sound = "click", damage = 130, shot = new ToyShotSpec { gravity = 1f, size = 0.05f, blast = 5f, sticky = true, remote = true, fuse = 600f },
                build = m => m.Box(V(0, 0, 0.03f), V(0.13f, 0.045f, 0.09f), Tan).Box(V(-0.035f, 0, 0.03f), V(0.012f, 0.049f, 0.094f), Black).Box(V(0.035f, 0, 0.03f), V(0.012f, 0.049f, 0.094f), Black).Box(V(0, 0.028f, 0.03f), V(0.04f, 0.016f, 0.05f), Black)
                    .Box(V(-0.008f, 0.038f, 0.035f), V(0.012f, 0.006f, 0.012f), Red, glow: true).Box(V(0.01f, 0.038f, 0.02f), V(0.01f, 0.005f, 0.01f), Green, glow: true)
            },
            new ToyWeapon
            {
                name = "Nuke", fire = ToyFire.Throw, sound = "click", damage = 1000, shot = new ToyShotSpec { gravity = 1f, size = 0.1f, blast = 22f, bounce = 0.2f, fuse = 6f, nuke = true },
                build = m =>
                {
                    m.Tube(V(0, 0, -0.1f), V(0, 0, 0.14f), 0.085f, 0.085f, Olive, 12).Tube(V(0, 0, 0.14f), V(0, 0, 0.2f), 0.085f, 0.05f, Olive, 12).Tube(V(0, 0, 0.2f), V(0, 0, 0.225f), 0.05f, 0.012f, Red, 12).Tube(V(0, 0, -0.17f), V(0, 0, -0.1f), 0.045f, 0.085f, Olive, 12)
                        .Tube(V(0, 0, 0.07f), V(0, 0, 0.1f), 0.087f, 0.087f, Yellow, 12);
                    for (int i = 0; i < 4; i++)
                        m.At(Vector3.zero, V(0, 0, 45f + i * 90f)).Box(V(0, 0.075f, -0.17f), V(0.01f, 0.09f, 0.1f), Black);
                    m.At(Vector3.zero);
                }
            },
            new ToyWeapon
            {
                name = "Shield", fire = ToyFire.Shield, sound = "clang", damage = 15, bladeRadius = 0.42f, bladeStart = V(0, 0, 0.12f), bladeEnd = V(0, 0, 0.12f),
                build = m => m.Box(V(0, 0, 0.02f), V(0.03f, 0.14f, 0.03f), Black).Box(V(0, 0.07f, 0.055f), V(0.03f, 0.02f, 0.09f), Black).Box(V(0, -0.07f, 0.055f), V(0.03f, 0.02f, 0.09f), Black)
                    .At(V(0, 0, 0.1f)).Box(Vector3.zero, V(0.3f, 0.9f, 0.02f), Blue).At(V(0.21f, 0, 0.083f), V(0, 18f, 0)).Box(Vector3.zero, V(0.14f, 0.86f, 0.02f), Blue).At(V(-0.21f, 0, 0.083f), V(0, -18f, 0)).Box(Vector3.zero, V(0.14f, 0.86f, 0.02f), Blue)
                    .At(V(0, 0, 0.115f)).Box(V(0, 0, 0), V(0.05f, 0.88f, 0.012f), White).Box(V(0, 0.08f, 0), V(0.28f, 0.05f, 0.014f), White).Ball(V(0, 0.08f, 0.006f), V(0.07f, 0.07f, 0.03f), Yellow).At(Vector3.zero)
            },
            new ToyWeapon
            {
                name = "Knife", fire = ToyFire.Melee, sound = "swing", pitch = 1.3f, damage = 40, bladeStart = V(0, 0, 0.06f), bladeEnd = V(0, 0.01f, 0.3f), color = new Color(0.9f, 0.95f, 1f, 0.5f),
                build = m => m.Tube(V(0, 0, -0.08f), V(0, 0, 0.05f), 0.015f, 0.014f, DarkWood, 8).Box(V(0, 0, 0.055f), V(0.022f, 0.07f, 0.014f), Gray).Box(V(0, 0, -0.082f), V(0.032f, 0.034f, 0.012f), Gray)
                    .Plate(new[] { P(0.06f, -0.02f), P(0.22f, -0.02f), P(0.28f, -0.004f), P(0.31f, 0.018f), P(0.06f, 0.018f) }, 0.005f, Silver).Plate(new[] { P(0.07f, -0.02f), P(0.22f, -0.02f), P(0.28f, -0.004f), P(0.22f, -0.012f), P(0.07f, -0.012f) }, 0.006f, White)
            },
            // Friends and saved settings know these by their place, so only add new ones at the end
            new ToyWeapon
            {
                name = "Throwing Hammer", fire = ToyFire.Return, sound = "swing", pitch = 0.7f, damage = 85, bladeStart = V(0, -0.09f, 0.3f), bladeEnd = V(0, 0.09f, 0.3f), bladeRadius = 0.11f, color = new Color(0.55f, 0.85f, 1f, 0.4f),
                build = m =>
                {
                    m.Tube(V(0, 0, -0.1f), V(0, 0, 0.24f), 0.015f, 0.016f, DarkWood, 10).Ball(V(0, 0, -0.11f), V(0.022f, 0.022f, 0.018f), Silver, 6, 10);
                    for (int i = 0; i < 7; i++)
                        m.Tube(V(0, 0, -0.08f + i * 0.026f), V(0, 0, -0.066f + i * 0.026f), 0.0185f, 0.0185f, i % 2 == 0 ? Rgb(122, 74, 46) : Rgb(94, 56, 36), 10);
                    m.Box(V(0, 0, 0.3f), V(0.1f, 0.17f, 0.105f), Rgb(128, 138, 152)).Box(V(0, 0, 0.3f), V(0.108f, 0.03f, 0.113f), Rgb(84, 92, 106));
                    foreach (float side in new[] { -1f, 1f })
                        m.At(V(0, side * 0.085f, 0.3f), V(side > 0 ? -90f : 90f, 0, 0)).Box(V(0, 0, 0.012f), V(0.116f, 0.12f, 0.024f), Silver).Box(V(0, 0, 0.032f), V(0.116f, 0.12f, 0.018f), Silver, 0.72f, 0.72f);
                    foreach (float side in new[] { -1f, 1f })
                        m.At(V(side * 0.0555f, 0, 0.3f)).Box(Vector3.zero, V(0.002f, 0.008f, 0.07f), Cyan, glow: true).Box(V(0, 0.034f, 0), V(0.01f, 0.008f, 0.05f), Cyan, glow: true).Box(V(0, -0.034f, 0), V(0.01f, 0.008f, 0.05f), Cyan, glow: true);
                    m.At(Vector3.zero).Tube(V(0, 0, 0.352f), V(0, 0, 0.368f), 0.022f, 0.018f, DarkWood, 10);
                }
            },
            new ToyWeapon
            {
                name = "Boomerang", fire = ToyFire.Return, comesBack = true, sound = "swing", pitch = 1.4f, damage = 45, bladeStart = V(0, 0, 0.05f), bladeEnd = V(0, 0, 0.3f), bladeRadius = 0.09f, color = new Color(1f, 0.75f, 0.35f, 0.35f),
                build = m =>
                {
                    Vector2[] shape = new Vector2[24];
                    for (int i = 0; i < 12; i++)
                    {
                        float along = i / 11f, bend = (along - 0.5f) * 2f, wide = 0.033f * Mathf.Min(1f, Mathf.Sqrt(Mathf.Max(0.04f, (1f - Mathf.Abs(bend)) * 7f))) + 0.008f * (1f - Mathf.Abs(bend));
                        Vector2 middle = P(0.145f + bend * 0.19f, 0.15f - 0.17f * Mathf.Sqrt(bend * bend + 0.05f));
                        Vector2 way = P(0.19f, -0.17f * bend / Mathf.Sqrt(bend * bend + 0.05f)).normalized, across = P(-way.y, way.x);
                        shape[i] = middle + across * wide;
                        shape[23 - i] = middle - across * wide;
                    }
                    for (int i = 0; i < 11; i++)
                    {
                        Color32 color = i == 2 || i == 8 ? Red : i == 1 || i == 9 ? White : i == 5 ? Yellow : Rgb(196, 128, 62);
                        Vector3 T(Vector2 p, float high) => V(p.y - 0.06f, high, p.x);
                        Vector2 a = shape[i], b = shape[i + 1], c = shape[22 - i], d = shape[23 - i];
                        Vector2 e = (a + d) * 0.5f, f = (b + c) * 0.5f;
                        foreach (float side in new[] { -1f, 1f })
                            m.Quad(T(a, 0), T(b, 0), T(f, side * 0.009f), T(e, side * 0.009f), color).Quad(T(e, side * 0.009f), T(f, side * 0.009f), T(b, 0), T(a, 0), color)
                                .Quad(T(d, 0), T(c, 0), T(f, side * 0.009f), T(e, side * 0.009f), color).Quad(T(e, side * 0.009f), T(f, side * 0.009f), T(c, 0), T(d, 0), color);
                    }
                }
            },
            new ToyWeapon { name = "Bow", fire = ToyFire.Bow, sound = "twang", damage = 70, color = new Color(1f, 0.95f, 0.8f, 0.4f), build = ToyBow.Build }
        };

        public static readonly string[] Names = All.Select(weapon => weapon.name).Prepend("None").ToArray();
    }
}
