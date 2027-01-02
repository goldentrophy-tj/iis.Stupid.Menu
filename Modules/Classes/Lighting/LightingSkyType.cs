/*
 * ii's Stupid Menu  Modules/Classes/Lighting/LightingSkyType.cs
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

using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace iiMenu.Modules.Classes.Lighting
{
    /// <summary>
    /// A fixed look for the procedural sky. Settings overrides the shader settings like a preset does,
    /// the rest swaps the colors of the sky and adds what the settings can't make.
    /// </summary>
    public sealed class LightingSkyType
    {
        public string Name;
        public Dictionary<string, object> Settings;
        // Degrees above the horizon. Below 0 it is night and the moon or planet is up instead.
        public float SunHeight = 40f;
        // Degrees from the brightest side of the horizon to the sun or moon
        public float GlowTurn;
        public Color Zenith, Middle, Horizon, Warm;
        public Color Light = Color.white;
        public Color CloudLit, CloudDark, Streak;
        public float Heaps, Streaks, Aurora, Nebula;
        // Fade into the horizon color, and rain falling far away
        public float Haze = 0.25f, Rain;
        // Which clouds, how many towers fit around the horizon, how much of it they take, height of their base
        public Vector4 Layout = new Vector4(3.5f, 16f, 0.36f, 0f);
        // 0 nothing, 1 moon, 2 ringed planet
        public float Body;

        private static Color C(byte r, byte g, byte b) => ((Color)new Color32(r, g, b, 255)).linear;

        private static Dictionary<string, object> Tune(int clouds, int stars, int size, int glow, string moon = "Full") => new Dictionary<string, object>
        {
            ["Change Shader Sky"] = "Procedural",
            ["Change Shader Sky Brightness"] = 10,
            ["Change Shader Clouds"] = clouds,
            ["Change Shader Stars"] = stars,
            ["Change Shader Sun And Moon Size"] = size,
            ["Change Shader Sky Glow"] = glow,
            ["Change Shader Moon Phase"] = moon,
        };

        public static readonly LightingSkyType[] All =
        {
            new LightingSkyType
            {
                Name = "Aurora", Settings = Tune(0, 20, 20, 16, "Crescent"), SunHeight = -42f, GlowTurn = 115f, Aurora = 1f, Body = 1f,
                Haze = 0.15f,
                Zenith = C(4, 34, 92), Middle = C(10, 58, 134), Horizon = C(20, 84, 165), Warm = C(16, 112, 190), Light = new Color(0.32f, 0.45f, 0.95f)
            },
            new LightingSkyType
            {
                Name = "Cotton Candy", Settings = Tune(0, 0, 10, 8), SunHeight = 30f, GlowTurn = 60f, Heaps = 0.8f, Streaks = 0.7f,
                Layout = new Vector4(11.5f, 27f, 0.5f, 0f), Haze = 0.45f,
                Zenith = C(128, 186, 226), Middle = C(184, 184, 234), Horizon = C(252, 186, 222), Warm = C(255, 192, 205), Light = new Color(1f, 0.80f, 0.78f),
                CloudLit = C(255, 212, 200), CloudDark = C(236, 150, 180), Streak = C(250, 160, 200)
            },
            new LightingSkyType
            {
                Name = "Clear Day", Settings = Tune(0, 0, 14, 16), SunHeight = 36f, GlowTurn = 25f, Heaps = 0.45f,
                Layout = new Vector4(19.5f, 21f, 0.38f, 0.04f), Haze = 0.55f,
                Zenith = C(0, 112, 216), Middle = C(4, 136, 234), Horizon = C(112, 182, 242), Warm = C(136, 194, 244), Light = new Color(0.86f, 0.93f, 1f),
                CloudLit = C(250, 253, 255), CloudDark = C(196, 220, 248)
            },
            new LightingSkyType
            {
                Name = "Sunset", Settings = Tune(0, 0, 10, 10), SunHeight = 7f, Heaps = 0.7f, Streaks = 1f,
                Layout = new Vector4(27.5f, 12f, 0.42f, 0f), Haze = 0.35f,
                Zenith = C(28, 104, 146), Middle = C(66, 124, 152), Horizon = C(214, 140, 100), Warm = C(244, 140, 56), Light = new Color(1f, 0.55f, 0.22f),
                CloudLit = C(246, 164, 74), CloudDark = C(205, 100, 105), Streak = C(238, 124, 84)
            },
            new LightingSkyType
            {
                Name = "Warm Day", Settings = Tune(0, 0, 12, 20), SunHeight = 24f, GlowTurn = -40f, Heaps = 1.35f, Streaks = 0.1f,
                Layout = new Vector4(43.5f, 9f, 0.36f, 0f), Haze = 0.35f,
                Zenith = C(30, 122, 218), Middle = C(62, 140, 226), Horizon = C(150, 182, 226), Warm = C(214, 204, 206), Light = new Color(1f, 0.84f, 0.48f),
                CloudLit = C(255, 240, 215), CloudDark = C(186, 184, 226), Streak = C(235, 240, 250)
            },
            new LightingSkyType
            {
                Name = "Storm", Settings = Tune(8, 2, 10, 5), SunHeight = -38f, Heaps = 1.05f,
                Layout = new Vector4(51.5f, 8f, 0.52f, 0f), Haze = 0.6f, Rain = 0.8f,
                Zenith = C(22, 28, 52), Middle = C(34, 42, 68), Horizon = C(72, 82, 124), Warm = C(110, 112, 170), Light = new Color(0.28f, 0.31f, 0.46f),
                CloudLit = C(146, 148, 208), CloudDark = C(40, 47, 76)
            },
            new LightingSkyType
            {
                Name = "Purple Nebula", Settings = Tune(0, 18, 10, 10), SunHeight = -40f, Nebula = 1f,
                Haze = 0.15f,
                Zenith = C(4, 12, 38), Middle = C(8, 20, 56), Horizon = C(16, 30, 84), Warm = C(24, 34, 98), Light = new Color(0.52f, 0.36f, 0.95f)
            },
            new LightingSkyType
            {
                Name = "Rainbow Nebula", Settings = Tune(0, 18, 10, 10), SunHeight = -40f, Nebula = 2f,
                Haze = 0.15f,
                Zenith = C(18, 10, 34), Middle = C(32, 18, 54), Horizon = C(60, 28, 88), Warm = C(92, 36, 108), Light = new Color(0.62f, 0.38f, 0.78f)
            },
            new LightingSkyType
            {
                Name = "Ringed Planet", Settings = Tune(0, 14, 10, 10), SunHeight = -26f, GlowTurn = 60f, Streaks = 1f, Body = 2f,
                Haze = 0.35f,
                Zenith = C(30, 26, 74), Middle = C(66, 54, 122), Horizon = C(178, 84, 172), Warm = C(240, 124, 146), Light = new Color(0.80f, 0.50f, 0.72f),
                Streak = C(226, 114, 158)
            },
            new LightingSkyType
            {
                Name = "Inferno", Settings = Tune(7, 0, 10, 10), SunHeight = 14f, Heaps = 0.95f, Streaks = 1f,
                Layout = new Vector4(67.5f, 10f, 0.48f, 0f), Haze = 0.4f,
                Zenith = C(58, 34, 54), Middle = C(196, 62, 72), Horizon = C(192, 44, 20), Warm = C(240, 100, 28), Light = new Color(1f, 0.28f, 0.06f),
                CloudLit = C(244, 92, 22), CloudDark = C(92, 12, 18), Streak = C(222, 64, 34)
            },
            new LightingSkyType
            {
                Name = "Neon Dusk", Settings = Tune(0, 10, 10, 10), SunHeight = -28f, GlowTurn = 60f, Heaps = 0.75f, Streaks = 1f,
                Layout = new Vector4(83.5f, 18f, 0.44f, 0f), Haze = 0.4f,
                Zenith = C(28, 20, 92), Middle = C(70, 40, 154), Horizon = C(188, 52, 172), Warm = C(228, 76, 180), Light = new Color(0.90f, 0.25f, 0.85f),
                CloudLit = C(244, 124, 178), CloudDark = C(132, 40, 146), Streak = C(214, 54, 192)
            },
            new LightingSkyType
            {
                Name = "Mint", Settings = Tune(0, 0, 10, 8), SunHeight = 34f, GlowTurn = 50f, Heaps = 1.25f,
                Layout = new Vector4(103.5f, 8f, 0.42f, 0.03f), Haze = 0.4f,
                Zenith = C(64, 190, 208), Middle = C(92, 212, 216), Horizon = C(134, 226, 218), Warm = C(172, 230, 224), Light = new Color(0.98f, 0.94f, 0.88f),
                CloudLit = C(246, 202, 236), CloudDark = C(182, 158, 218), Streak = C(240, 220, 250)
            }
        };

        public static readonly string[] Names = new[] { "None" }.Concat(All.Select(type => type.Name)).ToArray();

        /// <param name="sun">Direction to the sun.</param>
        /// <param name="moon">Direction to the moon or planet.</param>
        public static void Send(Material material, LightingSkyType type, Vector3 sun, Vector3 moon)
        {
            if (type == null)
            {
                material.SetVector("_SkyZenith", Vector4.zero);
                return;
            }

            Vector4 With(Color color, float w) => new Vector4(color.r, color.g, color.b, w);
            Vector3 light = type.SunHeight < 0f ? moon : sun;
            material.SetVector("_SkyZenith", With(type.Zenith, 1f));
            material.SetVector("_SkyMiddle", With(type.Middle, type.Heaps));
            material.SetVector("_SkyHorizon", With(type.Horizon, type.Streaks));
            material.SetVector("_SkyWarm", With(type.Warm, type.Nebula));
            material.SetVector("_SkyLight", With(type.Light, type.Aurora));
            material.SetVector("_SkyCloudLit", With(type.CloudLit, type.Body));
            material.SetVector("_SkyCloudDark", With(type.CloudDark, type.Haze));
            material.SetVector("_SkyStreak", With(type.Streak, type.Rain));
            material.SetVector("_SkyHeap", type.Layout);
            material.SetVector("_SkyGlowTo", Quaternion.Euler(0f, type.GlowTurn, 0f) * new Vector3(light.x, 0f, light.z).normalized);
        }
    }
}
