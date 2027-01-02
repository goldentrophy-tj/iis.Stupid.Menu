/*
 * ii's Stupid Menu  Modules/Classes/Emulators/EmulatorModels.cs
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
using System;
using System.Collections.Generic;
using UnityEngine;
using static iiMenu.Modules.Classes.Toys.ToyKit;

namespace iiMenu.Modules.Classes.Emulators
{
    /// <summary>Soft shapes that melt into each other, for controllers with grips.</summary>
    public sealed class Clay
    {
        private readonly List<(Vector3 a, Vector3 b, float start, float end, float flat, Vector3 box)> parts = new List<(Vector3, Vector3, float, float, float, Vector3)>();
        private readonly float blend;

        public Clay(float blend) => this.blend = blend;

        /// <summary>A rod with round ends. Flat is how much thinner it is from front to back.</summary>
        public Clay Rod(Vector3 a, Vector3 b, float start, float end, float flat = 1f)
        {
            parts.Add((a, b, start, end, flat, Vector3.zero));
            return this;
        }

        /// <summary>The same on both sides.</summary>
        public Clay Rods(Vector3 a, Vector3 b, float start, float end, float flat = 1f)
        {
            Vector3 Other(Vector3 at) => new Vector3(-at.x, at.y, at.z);
            return Rod(a, b, start, end, flat).Rod(Other(a), Other(b), start, end, flat);
        }

        public Clay Box(Vector3 center, Vector3 size, float round)
        {
            parts.Add((center, center, round, round, 1f, size * 0.5f - Vector3.one * round));
            return this;
        }

        public float Away(Vector3 at)
        {
            float away = 1000f;
            foreach ((Vector3 a, Vector3 b, float start, float end, float flat, Vector3 box) in parts)
            {
                float one;
                if (box != Vector3.zero)
                {
                    Vector3 far = new Vector3(Mathf.Abs(at.x - a.x) - box.x, Mathf.Abs(at.y - a.y) - box.y, Mathf.Abs(at.z - a.z) - box.z);
                    one = Vector3.Max(far, Vector3.zero).magnitude + Mathf.Min(Mathf.Max(far.x, Mathf.Max(far.y, far.z)), 0f) - start;
                }
                else
                {
                    Vector3 from = at - a, along = b - a;
                    from.z *= flat;
                    along.z *= flat;
                    float t = along == Vector3.zero ? 0f : Mathf.Clamp01(Vector3.Dot(from, along) / along.sqrMagnitude);
                    one = (from - along * t).magnitude - Mathf.Lerp(start, end, t);
                }
                float mix = Mathf.Max(blend - Mathf.Abs(away - one), 0f) / blend;
                away = Mathf.Min(away, one) - mix * mix * blend * 0.25f;
            }
            return away;
        }

        /// <summary>How deep the front is here.</summary>
        public float Front(float x, float y)
        {
            Vector3 at = new Vector3(x, y, -80f);
            for (int i = 0; i < 90 && at.z < 40f; i++)
            {
                float away = Away(at);
                if (away < 0.05f)
                    return at.z;
                at.z += Mathf.Max(away * 0.6f, 0.05f);
            }
            return 0f;
        }
    }

    /// <summary>
    /// The consoles and their controllers, in millimeters. Consoles stand on y 0 with their front to -z. Controllers are upright with their buttons to -z.
    /// Made after photos of the real ones, without names or logos.
    /// </summary>
    public static class EmulatorModels
    {
        public sealed class Design
        {
            public Func<ToyMesh> console, pad;
            /// <summary>Where the cable goes in, and where it comes out of the controller.</summary>
            public Vector3 port, plug;
            /// <summary>Where the right hand holds the controller.</summary>
            public Vector3 grip;
            public bool sticks;
        }

        private static readonly Color32 black = Rgb(28, 29, 32), coal = Rgb(44, 45, 49), iron = Rgb(74, 76, 82), ash = Rgb(128, 130, 136), silver = Rgb(190, 193, 199), white = Rgb(238, 239, 241), cream = Rgb(204, 200, 190),
            red = Rgb(214, 42, 46), blue = Rgb(44, 92, 210), green = Rgb(38, 168, 92), yellow = Rgb(248, 200, 40), indigo = Rgb(84, 74, 168), glass = Rgb(46, 50, 60);

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static Vector2 P(float x, float y) => new Vector2(x, y);
        private static ToyMesh New(ToyFinish finish = ToyFinish.Satin) => new ToyMesh().With(finish, 0.55f);

        #region Parts

        /// <summary>Puts buttons on the front of a controller.</summary>
        private sealed class Face
        {
            public readonly ToyMesh mesh;
            private readonly Func<float, float, float> front;

            public Face(ToyMesh mesh, Func<float, float, float> front) => (this.mesh, this.front) = (mesh, front);

            public Face Key(float x, float y, float radius, Color32 color, float high = 2.6f)
            {
                float z = front(x, y);
                mesh.With(ToyFinish.Gloss).Turned(V(x, y, z + 3f), Vector3.back, color, 0.9f, P(0f, 0f), P(radius, 0f), P(radius, high + 2.6f), P(radius * 0.55f, high + 3.1f), P(0f, high + 3.2f));
                return this;
            }

            /// <summary>Four buttons around a middle: down, right, left, up.</summary>
            public Face Four(float x, float y, float away, float radius, Color32 down, Color32 right, Color32 left, Color32 up) =>
                Key(x, y - away, radius, down).Key(x + away, y, radius, right).Key(x - away, y, radius, left).Key(x, y + away, radius, up);

            public Face Cross(float x, float y, float size, float wide, Color32 color, float high = 2.6f)
            {
                float z = front(x, y) - high * 0.5f + 1.5f;
                mesh.With(ToyFinish.Satin).Block(V(x, y, z), V(size, wide, high + 3f), 1.1f, color).Block(V(x, y, z), V(wide, size, high + 3f), 1.1f, color);
                return Dip(x, y, wide * 0.3f, color, high);
            }

            private Face Dip(float x, float y, float radius, Color32 color, float high)
            {
                mesh.Torus(V(x, y, front(x, y) - high), Vector3.back, radius, 0.5f, color, 0.4f, 24, 8);
                return this;
            }

            /// <summary>The four separate arrows of a PlayStation.</summary>
            public Face Arrows(float x, float y, float away, float size, Color32 color)
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector3 way = Quaternion.Euler(0f, 0f, i * 90f) * Vector3.up;
                    float z = front(x + way.x * away, y + way.y * away);
                    mesh.At(V(x, y, z - 0.6f), V(0f, 0f, i * 90f)).With(ToyFinish.Satin).Board(new[] { P(-size, away + size), P(-size, away - size * 0.2f), P(0f, away - size * 1.2f), P(size, away - size * 0.2f), P(size, away + size) }, 5f, 1f, color).At(Vector3.zero);
                }
                return this;
            }

            /// <summary>Circle, cross, square and triangle on four buttons.</summary>
            public Face Signs(float x, float y, float away, float size)
            {
                mesh.With(ToyFinish.Gloss, 0f);
                void Stroke(float atX, float atY, Color32 color, params Vector2[] line)
                {
                    Vector3 at = V(atX, atY, front(atX, atY) - 3.4f);
                    for (int i = 0; i + 1 < line.Length; i++)
                        mesh.Rod(at + (Vector3)line[i] * size, at + (Vector3)line[i + 1] * size, 0.45f * size, 0.45f * size, color, 0.1f, 8);
                }
                Color32 sky = Rgb(120, 160, 236);
                mesh.Torus(V(x + away, y, front(x + away, y) - 3.4f), Vector3.back, 2.7f * size, 0.4f * size, Rgb(232, 88, 88), 0.3f, 24, 6);
                Stroke(x, y - away, sky, P(-2.3f, -2.3f), P(2.3f, 2.3f));
                Stroke(x, y - away, sky, P(-2.3f, 2.3f), P(2.3f, -2.3f));
                Stroke(x - away, y, Rgb(232, 130, 190), P(-2.2f, -2.2f), P(2.2f, -2.2f), P(2.2f, 2.2f), P(-2.2f, 2.2f), P(-2.2f, -2.2f));
                Stroke(x, y + away, Rgb(70, 200, 160), P(-2.7f, -1.8f), P(2.7f, -1.8f), P(0f, 2.8f), P(-2.7f, -1.8f));
                mesh.With(ToyFinish.Satin, 0.55f);
                return this;
            }

            public Face Bean(float x, float y, float wide, float high, float turn, Color32 color, float out_ = 1.6f, bool glow = false)
            {
                mesh.At(V(x, y, front(x, y)), V(0f, 0f, turn)).With(ToyFinish.Satin).Block(Vector3.zero, V(wide, high, out_ * 2f), Mathf.Min(high, out_ * 2f) * 0.45f, color, glow: glow).At(Vector3.zero);
                return this;
            }

            /// <summary>A flat part laid into the front.</summary>
            public Face Plate(float x, float y, float radius, Color32 color, float out_ = 0.6f)
            {
                mesh.With(ToyFinish.Satin).Rod(V(x, y, front(x, y) + 3f), V(x, y, front(x, y) - out_), radius, radius, color, 0.5f, 40);
                return this;
            }

            public Face Stick(float x, float y, float radius, Color32 cap, Color32 ring, float high = 11f)
            {
                float z = front(x, y);
                mesh.With(ToyFinish.Satin).Torus(V(x, y, z), Vector3.back, radius * 1.22f, 1.5f, ring, 1.3f).With(ToyFinish.Matte).Rod(V(x, y, z + 4f), V(x, y, z - 0.6f), radius * 1.16f, radius * 1.16f, black, 0.4f);
                mesh.With(ToyFinish.Satin).Turned(V(x, y, z + 2f), Vector3.back, cap, 0.8f, P(0f, 0f), P(radius * 0.9f, 0f), P(radius * 0.5f, 5f), P(radius * 0.5f, high - 2f), P(radius, high), P(radius, high + 2.6f), P(radius * 0.8f, high + 3.2f), P(radius * 0.6f, high + 2.4f), P(0f, high + 2.1f));
                return this;
            }
        }

        private static (ToyMesh mesh, Face face) Molded(Clay clay, Vector3 size, Vector3 center, Color32 color, ToyFinish finish = ToyFinish.Satin, float cell = 2.6f)
        {
            ToyMesh mesh = New(finish).Molded(new Bounds(center, size), cell, clay.Away, color);
            return (mesh, new Face(mesh, clay.Front));
        }

        private static ToyMesh Flat(Vector2[] outline, float thick, float bevel, Color32 color, int detail = 8) => New().Board(ToyMesh.Round(detail, true, outline), thick, bevel, color);

        private static Vector2[] Mirror(params Vector2[] right)
        {
            Vector2[] all = new Vector2[right.Length * 2];
            for (int i = 0; i < right.Length; i++)
            {
                all[i] = right[i];
                all[all.Length - 1 - i] = P(-right[i].x, right[i].y);
            }
            return all;
        }

        private static Vector2[] RoundBox(float wide, float high, float corner, int steps = 7)
        {
            List<Vector2> points = new List<Vector2>();
            for (int i = 0; i < 4; i++)
                for (int step = 0; step <= steps; step++)
                {
                    float angle = (i + step / (float)steps) * Mathf.PI * 0.5f;
                    points.Add(P((i == 0 || i == 3 ? 1f : -1f) * (wide * 0.5f - corner) + Mathf.Cos(angle) * corner, (i < 2 ? 1f : -1f) * (high * 0.5f - corner) + Mathf.Sin(angle) * corner));
                }
            return points.ToArray();
        }

        /// <summary>A box lying on y with round corners seen from above.</summary>
        private static ToyMesh Lid(ToyMesh m, Vector3 bottom, float wide, float high, float deep, float corner, float bevel, Color32 color) =>
            m.At(bottom + Vector3.up * (high * 0.5f), V(90f, 0f, 0f)).Board(RoundBox(wide, deep, corner), high, bevel, color).At(Vector3.zero);

        private static ToyMesh Disc(ToyMesh m, float x, float y, float z, float radius, float high, Color32 color, float bevel = 0.8f) => m.Rod(V(x, y, z), V(x, y + high, z), radius, radius, color, bevel, 56);

        /// <summary>Thin lines on the top, one behind the other.</summary>
        private static ToyMesh Ribs(ToyMesh m, Vector3 first, Vector3 step, int count, Vector3 size, Color32 color)
        {
            for (int i = 0; i < count; i++)
                m.Block(first + step * i, size, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.3f, color, steps: 1);
            return m;
        }

        private static ToyMesh Hole(ToyMesh m, float x, float y, float z, float radius, Color32 ring) =>
            m.With(ToyFinish.Satin).Torus(V(x, y, z), Vector3.back, radius, 1.6f, ring).With(ToyFinish.Matte).Rod(V(x, y, z + 1f), V(x, y, z - 0.5f), radius, radius, black, 0.2f);

        private static ToyMesh Slot(ToyMesh m, float x, float y, float z, float wide, float high, Color32 ring) =>
            m.With(ToyFinish.Satin).Block(V(x, y, z), V(wide + 4f, high + 4f, 2.4f), 1f, ring).With(ToyFinish.Matte).Block(V(x, y, z - 0.9f), V(wide, high, 1.6f), 0.6f, black);

        private static ToyMesh Light(ToyMesh m, Vector3 at, Vector3 size, Color32 color) => m.With(ToyFinish.Gloss).Block(at, size, Mathf.Min(size.x, size.y) * 0.45f, color, glow: true);

        /// <summary>A handheld has no console, so its charger and a game stand there.</summary>
        private static ToyMesh Cradle(Color32 color, Color32 trim, Vector3 game, Color32 label)
        {
            ToyMesh m = New();
            Lid(m, Vector3.zero, 130f, 14f, 84f, 20f, 4f, color);
            m.Block(V(0f, 24f, 20f), V(104f, 44f, 14f), 5f, color).Block(V(0f, 18f, -6f), V(96f, 10f, 30f), 3f, trim).With(ToyFinish.Matte).Block(V(0f, 23f, 4f), V(86f, 4f, 14f), 1.2f, black);
            Light(m, V(0f, 8f, -41.6f), V(9f, 2.6f, 2f), green);
            m.At(V(96f, game.z * 0.5f, -14f), V(90f, 24f, 0f)).With(ToyFinish.Satin).Block(Vector3.zero, game, 1.6f, trim).Block(V(0f, -game.y * 0.06f, -game.z * 0.5f), V(game.x * 0.78f, game.y * 0.62f, 1f), 0.4f, label);
            return m.At(Vector3.zero);
        }

        private static ToyMesh Screen(ToyMesh m, Vector3 at, Vector2 size, Color32 color, float corner = 1f) =>
            m.With(ToyFinish.Gloss).Block(at, V(size.x, size.y, 1.4f), Mathf.Min(corner, 0.65f), color);

        #endregion

        public static readonly Dictionary<GameConsole, Design> All = new Dictionary<GameConsole, Design>
        {
            [GameConsole.Nes] = new Design { console = Nes, pad = NesPad, port = V(66f, 24f, -102f), plug = V(0f, 27f, 2f), grip = V(56f, -6f, 4f) },
            [GameConsole.Snes] = new Design { console = Snes, pad = SnesPad, port = V(-38f, 20f, -121f), plug = V(0f, 28f, 4f), grip = V(58f, -6f, 5f) },
            [GameConsole.N64] = new Design { console = N64, pad = N64Pad, port = V(-64f, 26f, -100f), plug = V(0f, 34f, 4f), grip = V(62f, -40f, 12f), sticks = true },
            [GameConsole.GameCube] = new Design { console = Cube, pad = CubePad, port = V(-42f, 56f, -82f), plug = V(0f, 30f, 4f), grip = V(56f, -30f, 12f), sticks = true },
            [GameConsole.Wii] = new Design { console = Wii, pad = WiiPad, port = V(0f, 20f, 108f), plug = V(75f, 0f, 2f), grip = V(58f, -4f, 8f), sticks = true },
            [GameConsole.WiiU] = new Design { console = WiiU, pad = WiiUPad, port = V(40f, 20f, -134f), plug = V(0f, 66f, 6f), grip = V(112f, -22f, 8f), sticks = true },
            [GameConsole.Switch] = new Design { console = Dock, pad = JoyGrip, port = V(-60f, 16f, -28f), plug = V(0f, 46f, 4f), grip = V(64f, -24f, 10f), sticks = true },
            [GameConsole.GameBoy] = new Design { console = () => Cradle(cream, Rgb(150, 150, 152), V(57f, 65f, 8f), Rgb(214, 60, 70)), pad = Brick, port = V(0f, 14f, 42f), plug = V(0f, 72f, 2f), grip = V(44f, -28f, 6f) },
            [GameConsole.GameBoyAdvance] = new Design { console = () => Cradle(indigo, silver, V(57f, 34f, 8f), Rgb(66, 170, 90)), pad = Advance, port = V(0f, 14f, 42f), plug = V(0f, 40f, 2f), grip = V(66f, -8f, 6f) },
            [GameConsole.Ds] = new Design { console = () => Cradle(white, silver, V(33f, 35f, 4f), blue), pad = DsLite, port = V(0f, 14f, 42f), plug = V(0f, -2f, 8f), grip = V(62f, -40f, 6f) },
            [GameConsole.ThreeDs] = new Design { console = () => Cradle(coal, black, V(33f, 35f, 4f), red), pad = ThreeDs, port = V(0f, 14f, 42f), plug = V(0f, -2f, 8f), grip = V(62f, -40f, 6f), sticks = true },
            [GameConsole.MasterSystem] = new Design { console = Master, pad = MasterPad, port = V(-46f, 24f, -84f), plug = V(55f, 8f, 2f), grip = V(50f, -6f, 5f) },
            [GameConsole.Genesis] = new Design { console = Genesis, pad = GenesisPad, port = V(56f, 20f, -106f), plug = V(0f, 34f, 4f), grip = V(56f, -18f, 8f) },
            [GameConsole.Saturn] = new Design { console = Saturn, pad = SaturnPad, port = V(-40f, 26f, -115f), plug = V(0f, 34f, 4f), grip = V(56f, -18f, 8f) },
            [GameConsole.Dreamcast] = new Design { console = Dream, pad = DreamPad, port = V(-54f, 24f, -98f), plug = V(0f, -38f, 4f), grip = V(62f, -32f, 12f), sticks = true },
            [GameConsole.PlayStation] = new Design { console = Station, pad = () => DualShock(Rgb(172, 170, 172), Rgb(62, 63, 70), false), port = V(-52f, 22f, -94f), plug = V(0f, 36f, 2f), grip = V(58f, -34f, 10f), sticks = true },
            [GameConsole.PlayStation2] = new Design { console = Station2, pad = () => DualShock(coal, black, false), port = V(-112f, 24f, -91f), plug = V(0f, 36f, 2f), grip = V(58f, -34f, 10f), sticks = true },
            [GameConsole.PlayStation3] = new Design { console = Station3, pad = () => DualShock(coal, black, true), port = V(-112f, 18f, -146f), plug = V(0f, 36f, 2f), grip = V(58f, -34f, 10f), sticks = true },
            [GameConsole.PlayStation4] = new Design { console = Station4, pad = DualShock4, port = V(-20f, 27f, -152f), plug = V(0f, 38f, 2f), grip = V(64f, -34f, 10f), sticks = true },
            [GameConsole.Psp] = new Design { console = () => Cradle(black, silver, V(64f, 65f, 4f), silver), pad = Psp, port = V(0f, 14f, 42f), plug = V(40f, -37f, 2f), grip = V(74f, -8f, 6f), sticks = true },
            [GameConsole.Vita] = new Design { console = () => Cradle(black, iron, V(22f, 30f, 3f), blue), pad = Vita, port = V(0f, 14f, 42f), plug = V(0f, -42f, 2f), grip = V(80f, -10f, 6f), sticks = true },
            [GameConsole.Xbox] = new Design { console = XBox, pad = XBoxPad, port = V(-104f, 30f, -132f), plug = V(0f, 44f, 2f), grip = V(58f, -34f, 10f), sticks = true },
            [GameConsole.Xbox360] = new Design { console = XBox360, pad = XBox360Pad, port = V(-112f, 18f, -130f), plug = V(0f, 42f, 2f), grip = V(60f, -34f, 10f), sticks = true },
            [GameConsole.Atari2600] = new Design { console = Atari, pad = AtariStick, port = V(-110f, 34f, 116f), plug = V(0f, 46f, 8f), grip = V(46f, -6f, 10f) },
            [GameConsole.Arcade] = new Design { console = Cabinet, pad = ArcadeStick, port = V(0f, 40f, -90f), plug = V(0f, 64f, 14f), grip = V(118f, -20f, 14f) }
        };

        #region Nintendo

        private static ToyMesh Nes()
        {
            Color32 light = Rgb(206, 203, 197), dark = Rgb(116, 114, 113);
            ToyMesh m = New().Block(V(0f, 21f, 0f), V(238f, 38f, 192f), 2.5f, dark).Block(V(0f, 40f, 0f), V(246f, 5f, 197f), 1f, black).Block(V(0f, 65f, 0f), V(256f, 47f, 203f), 2.5f, light);
            // Door for the games, the strip over it and the lines on the top
            m.Block(V(-38f, 62f, -101.5f), V(164f, 36f, 3f), 1.2f, light).Block(V(-38f, 46f, -102.6f), V(164f, 3f, 2f), 0.6f, dark).Block(V(88f, 65f, -101.6f), V(76f, 47f, 1.6f), 0.5f, Rgb(190, 187, 181));
            Ribs(m, V(66f, 88.6f, -86f), V(0f, 0f, 9f), 20, V(104f, 1.6f, 3.4f), dark);
            m.Block(V(0f, 88.6f, 0f), V(1.4f, 1f, 200f), 0.3f, dark);
            foreach (float x in new[] { -88f, -56f })
                m.Block(V(x, 23f, -97.5f), V(24f, 12f, 6f), 1.6f, light);
            Light(m, V(-108f, 23f, -96.6f), V(5f, 5f, 2f), red);
            Slot(m, 66f, 24f, -96.5f, 18f, 22f, iron);
            return Slot(m, 100f, 24f, -96.5f, 18f, 22f, iron);
        }

        private static ToyMesh NesPad()
        {
            Color32 light = Rgb(206, 203, 197), dark = Rgb(120, 119, 119);
            ToyMesh m = New().Block(Vector3.zero, V(124f, 54f, 17f), 2f, light).Block(V(0f, -3f, -8.6f), V(116f, 42f, 1.4f), 0.5f, black);
            foreach (float y in new[] { 14.5f, 7.5f, -19.5f })
                m.Block(V(-4f, y, -9.2f), V(36f, 4.4f, 1f), 0.4f, dark);
            m.Block(V(-4f, -6.5f, -9.2f), V(36f, 12f, 1f), 0.4f, light);
            foreach (float x in new[] { 29f, 46f })
                m.Block(V(x, -8f, -9.2f), V(15.5f, 15.5f, 1f), 0.4f, light);
            Face f = new Face(m, (x, y) => -9.6f);
            f.Cross(-40f, -3f, 21f, 7f, coal).Bean(-13f, -6.5f, 11f, 4f, 0f, coal).Bean(5f, -6.5f, 11f, 4f, 0f, coal).Key(29f, -8f, 5.6f, red).Key(46f, -8f, 5.6f, red);
            return m;
        }

        private static ToyMesh Snes()
        {
            Color32 light = Rgb(200, 198, 204), dark = Rgb(150, 148, 158), purple = Rgb(104, 92, 172);
            ToyMesh m = New().Block(V(0f, 19f, 0f), V(200f, 36f, 242f), 3f, light).Block(V(0f, 46f, 14f), V(168f, 22f, 206f), 4f, light).Block(V(0f, 40f, 0f), V(196f, 6f, 236f), 1.5f, light);
            // The hump in the middle with the cartridge slot and a switch on each side of it
            m.At(V(0f, 0f, 20f), V(0f, 90f, 0f)).Board(new[] { P(-88f, 48f), P(88f, 48f), P(86f, 60f), P(56f, 69f), P(-56f, 72f), P(-88f, 69f) }, 92f, 2f, dark).At(Vector3.zero);
            m.With(ToyFinish.Matte).Block(V(0f, 71.5f, 14f), V(76f, 2f, 24f), 0.8f, black).With(ToyFinish.Satin).Block(V(0f, 70f, -32f), V(40f, 5f, 16f), 1.8f, light);
            foreach (float x in new[] { -66f, 66f })
                m.Block(V(x, 57f, -38f), V(26f, 3f, 52f), 1f, dark).Block(V(x, 60f, -42f), V(18f, 7f, 30f), 2.4f, purple);
            Ribs(m, V(-66f, 57.4f, 34f), V(0f, 0f, 9f), 8, V(26f, 1.4f, 4f), dark);
            Ribs(m, V(66f, 57.4f, 34f), V(0f, 0f, 9f), 8, V(26f, 1.4f, 4f), dark);
            m.Block(V(0f, 20f, -121f), V(150f, 26f, 3f), 1.2f, dark);
            Slot(m, -38f, 20f, -122.4f, 44f, 13f, iron);
            Slot(m, 38f, 20f, -122.4f, 44f, 13f, iron);
            return Light(m, V(0f, 11f, -122.6f), V(6f, 2.6f, 2f), red);
        }

        private static ToyMesh SnesPad()
        {
            Color32 light = Rgb(204, 203, 206), gray = Rgb(160, 159, 172), deep = Rgb(84, 62, 170), pale = Rgb(176, 166, 226);
            ToyMesh m = New();
            foreach (float side in new[] { -1f, 1f })
                m.At(V(side * 40f, 28f, 1f), V(0f, 0f, side * -5f)).Block(Vector3.zero, V(44f, 9f, 13f), 4f, gray).At(Vector3.zero);
            m.Board(ToyMesh.Round(8, true, Mirror(P(16f, 27f), P(42f, 30f), P(62f, 21f), P(72f, 0f), P(63f, -22f), P(42f, -31f), P(24f, -26f), P(10f, -22.5f))), 19f, 6f, light);
            Face f = new Face(m, (x, y) => -9.4f);
            f.Plate(-41f, 0f, 19f, light, 0.5f).Plate(41f, 0f, 27f, gray, 0.6f);
            foreach (float way in new[] { -1f, 1f })
                f.Bean(41f + way * 7.5f, -way * 7.5f, 38f, 15f, 45f, light, 1.3f);
            f.Cross(-41f, 0f, 25f, 8f, coal).Bean(-9f, -4f, 13f, 5f, 45f, coal).Bean(7f, -4f, 13f, 5f, 45f, coal);
            f.Key(41f, -14.5f, 5.8f, deep, 3.4f).Key(55.5f, 0f, 5.8f, deep, 3.4f).Key(26.5f, 0f, 5.8f, pale, 3.4f).Key(41f, 14.5f, 5.8f, pale, 3.4f);
            return m;
        }

        private static ToyMesh N64()
        {
            Color32 body = Rgb(62, 62, 66), line = Rgb(40, 40, 44);
            ToyMesh m = New();
            // Low in the front with four feet, high in the back
            m.At(Vector3.zero, V(0f, 90f, 0f)).Board(ToyMesh.Round(7, true, P(84f, 14f), P(92f, 26f), P(84f, 40f), P(60f, 48f), P(10f, 57f), P(-40f, 67f), P(-78f, 67f), P(-92f, 54f), P(-92f, 28f), P(-84f, 14f)), 244f, 9f, body).At(Vector3.zero);
            foreach (float x in new[] { -104f, 104f })
                foreach (float z in new[] { -74f, 70f })
                    m.Block(V(x, 19f, z), V(50f, 37f, 46f), 12f, body);
            m.Block(V(0f, 26f, -90f), V(200f, 34f, 20f), 5f, line).Block(V(0f, 28f, -99f), V(32f, 26f, 6f), 2.4f, coal);
            foreach (float x in new[] { -78f, -42f, 42f, 78f })
                Hole(m, x, 26f, -101f, 9f, silver);
            Light(m, V(0f, 20f, -102.4f), V(8f, 2.4f, 1.6f), red);
            m.With(ToyFinish.Satin).Block(V(0f, 77f, 44f), V(120f, 30f, 24f), 8f, Rgb(150, 150, 154)).Block(V(0f, 67f, 44f), V(136f, 8f, 38f), 3f, line);
            foreach (float x in new[] { -66f, 66f })
                m.At(V(x, 53.5f, -34f), V(-12f, 0f, 0f)).Block(Vector3.zero, V(18f, 9f, 30f), 4f, line).At(Vector3.zero);
            m.At(V(0f, 52.5f, -36f), V(-12f, 0f, 0f)).Block(Vector3.zero, V(56f, 4f, 40f), 1.6f, line).Block(V(0f, 0.9f, 0f), V(53f, 4f, 37f), 1.6f, body).At(Vector3.zero);
            return m;
        }

        private static ToyMesh N64Pad()
        {
            Color32 body = Rgb(168, 168, 172);
            Clay clay = new Clay(16f).Rod(V(-44f, 6f, 0f), V(44f, 6f, 0f), 27f, 27f, 2f).Box(V(0f, 14f, 0f), V(64f, 44f, 22f), 9f)
                .Rods(V(56f, -4f, 4f), V(62f, -66f, 16f), 19f, 11.5f, 1.15f).Rod(V(0f, -12f, 4f), V(0f, -84f, 16f), 20f, 11.5f, 1.15f);
            (ToyMesh m, Face f) = Molded(clay, V(190f, 190f, 84f), V(0f, -28f, 6f), body);
            f.Cross(-54f, 7f, 25f, 8.4f, coal).Key(0f, 12f, 6f, red).Key(30f, -3f, 6.4f, blue).Key(20f, 7.5f, 6.4f, green);
            f.Key(54f, -2f, 4.6f, yellow).Key(64f, 8f, 4.6f, yellow).Key(44f, 8f, 4.6f, yellow).Key(54f, 18f, 4.6f, yellow);
            f.Stick(0f, -24f, 7.6f, Rgb(206, 206, 208), iron, 12f);
            foreach (float side in new[] { -1f, 1f })
                m.With(ToyFinish.Satin).At(V(side * 47f, 31f, 2f), V(0f, 0f, side * -8f)).Block(Vector3.zero, V(36f, 9f, 15f), 4f, ash).At(Vector3.zero);
            return m.Block(V(0f, 14f, 20f), V(46f, 42f, 20f), 4f, body);
        }

        private static ToyMesh Cube()
        {
            Color32 deep = Rgb(66, 58, 138);
            ToyMesh m = New().Block(V(0f, 57f, 0f), V(150f, 102f, 158f), 4f, indigo).Block(V(0f, 7f, 0f), V(138f, 10f, 146f), 2f, deep);
            foreach (float x in new[] { -58f, 58f })
                foreach (float z in new[] { -62f, 62f })
                    m.Rod(V(x, 0f, z), V(x, 6f, z), 7f, 7f, black);
            // Handle in the back, lid with its disc, buttons
            m.Pipe(new[] { V(-58f, 84f, 74f), V(-54f, 84f, 102f), V(0f, 84f, 108f), V(54f, 84f, 102f), V(58f, 84f, 74f) }, _ => 7f, _ => coal);
            Disc(m, 0f, 106.6f, 0f, 62f, 3f, indigo, 1.2f);
            m.Torus(V(0f, 109.4f, 0f), Vector3.up, 62f, 0.8f, deep);
            Disc(m.With(ToyFinish.Gloss), 0f, 108.6f, 0f, 32f, 2.4f, glass);
            Disc(m.With(ToyFinish.Satin), -58f, 106f, -62f, 9f, 5f, silver);
            Disc(m, 58f, 106f, -62f, 9f, 3.6f, indigo);
            // Front plate
            m.Block(V(0f, 48f, -79f), V(126f, 62f, 3f), 1.2f, silver);
            foreach (float x in new[] { -42f, -14f, 14f, 42f })
                Hole(m, x, 60f, -81f, 8f, iron);
            m.With(ToyFinish.Satin);
            foreach (float x in new[] { -28f, 28f })
                m.Block(V(x, 32f, -81f), V(46f, 17f, 2f), 0.8f, ash).Block(V(x, 32f, -82f), V(43f, 14f, 2f), 0.8f, silver);
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < 6; i++)
                    Ribs(m, V(side * 75.2f, 34f + i * 10f, -28f), V(0f, 0f, 11f), 7, V(1.6f, 7f, 7.6f), black);
            return m;
        }

        private static ToyMesh CubePad()
        {
            Clay clay = new Clay(14f).Rod(V(-36f, 12f, 0f), V(36f, 12f, 0f), 23f, 23f, 1.7f).Rods(V(44f, 12f, 0f), V(44f, 12f, 1f), 27f, 27f, 1.9f).Rods(V(54f, 4f, 6f), V(64f, -54f, 20f), 17f, 10f, 1f)
                .Rods(V(24f, -14f, 2f), V(24f, -16f, 2f), 18f, 18f, 1.5f);
            (ToyMesh m, Face f) = Molded(clay, V(184f, 136f, 78f), V(0f, -10f, 6f), indigo);
            foreach (float side in new[] { -1f, 1f })
                m.With(ToyFinish.Satin).Block(V(side * 47f, 34f, 5f), V(38f, 13f, 20f), 6f, silver);
            m.Block(V(30f, 33f, -8f), V(28f, 7f, 8f), 3f, Rgb(104, 84, 196));
            f.Stick(-44f, 14f, 9f, silver, Rgb(66, 58, 138)).Stick(24f, -17f, 8f, yellow, Rgb(66, 58, 138)).Cross(-24f, -17f, 18f, 6.4f, silver).Key(0f, 14f, 4f, silver);
            return f.Key(44f, 14f, 9.4f, green, 3.6f).Key(28f, 6f, 5.4f, red, 3.4f).Bean(60f, 17f, 8f, 17f, 12f, silver, 3.4f).Bean(40f, 30f, 17f, 8f, 14f, silver, 3.4f).mesh;
        }

        private static ToyMesh Wii()
        {
            ToyMesh m = New(ToyFinish.Gloss);
            m.At(V(0f, 0f, 0f), V(0f, 90f, 0f)).With(ToyFinish.Satin).Board(new[] { P(-96f, 0f), P(104f, 0f), P(96f, 22f), P(-96f, 46f) }, 58f, 2f, ash).At(Vector3.zero);
            // The console stands a bit tilted in its gray foot
            m.At(V(0f, 18f, 0f), V(-8f, 0f, 0f)).With(ToyFinish.Gloss).Block(V(0f, 79f, 0f), V(44f, 157f, 215f), 3f, white).With(ToyFinish.Satin).Block(V(0f, 79f, -107.4f), V(34f, 150f, 1.4f), 0.5f, Rgb(226, 227, 230));
            Light(m, V(6f, 92f, -108.4f), V(3.4f, 122f, 1.4f), Rgb(96, 190, 255));
            m.With(ToyFinish.Matte).Block(V(6f, 92f, -108.9f), V(1.4f, 120f, 1.2f), 0.4f, black).With(ToyFinish.Satin);
            m.Block(V(-10f, 142f, -108.3f), V(8f, 8f, 2f), 0.9f, white).Block(V(-10f, 118f, -108.3f), V(6f, 6f, 2f), 0.9f, silver).Block(V(-10f, 30f, -108.3f), V(8f, 8f, 2f), 0.9f, silver);
            Light(m, V(-10f, 152f, -108.4f), V(3f, 3f, 1.4f), green);
            return m.At(Vector3.zero);
        }

        // Held sideways, like for old games
        private static ToyMesh WiiPad()
        {
            ToyMesh m = New(ToyFinish.Gloss).Block(Vector3.zero, V(148f, 36f, 27f), 6f, white);
            Face f = new Face(m, (x, y) => -13.6f);
            m.With(ToyFinish.Matte).Block(V(-74f, 0f, -3f), V(2f, 30f, 14f), 0.8f, black);
            f.Cross(-54f, 0f, 20f, 7f, Rgb(226, 227, 230)).Key(-30f, 0f, 7.6f, Rgb(214, 224, 230), 2f).Key(-6f, -10f, 3.4f, white, 1.4f).Key(-6f, 0f, 3.4f, Rgb(140, 200, 236), 1.4f).Key(-6f, 10f, 3.4f, white, 1.4f);
            for (int i = 0; i < 5; i++)
                f.Plate(10f, i * 4f - 8f, 0.9f, ash, 0.3f);
            f.Key(32f, 0f, 5.6f, white).Key(48f, 0f, 5.6f, white).Key(-62f, 12f, 3f, red, 1.2f);
            for (int i = 0; i < 4; i++)
                f.Bean(64f, i * 5f - 7.5f, 3f, 3f, 0f, i == 0 ? Rgb(96, 190, 255) : silver, 0.6f, i == 0);
            return m.With(ToyFinish.Satin).Block(V(-30f, 0f, 15f), V(30f, 20f, 12f), 5f, white);
        }

        private static ToyMesh WiiU()
        {
            ToyMesh m = New(ToyFinish.Gloss);
            Lid(m, V(0f, 2f, 0f), 172f, 44f, 269f, 12f, 5f, black);
            m.With(ToyFinish.Satin).Block(V(0f, 24f, -133.4f), V(162f, 34f, 3f), 1.2f, coal).With(ToyFinish.Matte).Block(V(18f, 32f, -135f), V(122f, 2.4f, 1.6f), 0.5f, Rgb(8, 8, 10));
            m.With(ToyFinish.Satin).Block(V(18f, 17f, -135f), V(122f, 12f, 1.6f), 0.5f, black).Key(V(-66f, 33f, -134.6f), 5f, iron).Key(V(-66f, 16f, -134.6f), 4f, iron);
            Light(m, V(-66f, 24.6f, -135f), V(4f, 2f, 1.4f), Rgb(96, 190, 255));
            return Ribs(m.With(ToyFinish.Matte), V(40f, 46.2f, 60f), V(0f, 0f, 7f), 7, V(56f, 1.2f, 3f), Rgb(8, 8, 10));
        }

        private static ToyMesh Key(this ToyMesh m, Vector3 at, float radius, Color32 color) => m.Rod(at, at + Vector3.back * 2f, radius, radius, color, 0.7f);

        private static ToyMesh WiiUPad()
        {
            ToyMesh m = New(ToyFinish.Gloss).Board(ToyMesh.Round(8, true, Mirror(P(44f, 67f), P(104f, 66f), P(126f, 50f), P(130f, 0f), P(126f, -50f), P(104f, -66f), P(44f, -67f))), 22f, 7f, black);
            foreach (float side in new[] { -1f, 1f })
                m.With(ToyFinish.Satin).Block(V(side * 108f, -12f, 13f), V(34f, 90f, 18f), 8f, black).Block(V(side * 104f, 60f, 6f), V(44f, 14f, 16f), 6f, coal);
            m.With(ToyFinish.Gloss).Block(V(0f, 2f, -11.2f), V(146f, 88f, 1.6f), 0.7f, coal);
            Screen(m, V(0f, 2f, -12f), P(137f, 77f), glass);
            Face f = new Face(m, (x, y) => -11.4f);
            f.Stick(-101f, 36f, 8.6f, iron, coal, 8f).Stick(101f, 36f, 8.6f, iron, coal, 8f).Cross(-101f, 4f, 22f, 7.4f, iron).Four(101f, 4f, 11f, 5.4f, iron, iron, iron, iron);
            f.Key(92f, -28f, 3f, iron, 1.4f).Key(92f, -40f, 3f, iron, 1.4f).Key(0f, -54f, 5f, iron, 1.4f).Key(64f, -56f, 3.4f, iron, 1.4f);
            return f.Bean(0f, 56f, 9f, 4f, 0f, glass, 1f).mesh;
        }

        private static ToyMesh Dock()
        {
            Color32 body = Rgb(52, 53, 57);
            ToyMesh m = New().Block(V(0f, 52f, -18f), V(173f, 104f, 16f), 3.5f, body).Block(V(0f, 48f, 17f), V(173f, 96f, 20f), 3.5f, body).Block(V(0f, 8f, 0f), V(170f, 16f, 50f), 3f, body);
            // The screen stands in it and looks out of the top
            m.With(ToyFinish.Gloss).Block(V(0f, 66f, -1f), V(172f, 102f, 13.9f), 3f, black).With(ToyFinish.Satin);
            m.Block(V(-87.4f, 62f, -1f), V(3f, 100f, 10f), 1.2f, iron).Block(V(87.4f, 62f, -1f), V(3f, 100f, 10f), 1.2f, iron);
            Light(m, V(74f, 10f, -26.2f), V(3f, 3f, 1.2f), green);
            return Slot(m, -60f, 16f, -25.6f, 12f, 5f, iron);
        }

        private static ToyMesh JoyGrip()
        {
            Color32 neonBlue = Rgb(20, 190, 226), neonRed = Rgb(250, 84, 78), body = Rgb(50, 51, 55);
            Clay clay = new Clay(10f).Box(V(0f, 6f, 2f), V(84f, 88f, 22f), 7f).Rods(V(50f, 20f, 7f), V(56f, -46f, 20f), 15f, 12.5f, 1f);
            (ToyMesh m, _) = Molded(clay, V(150f, 130f, 72f), V(0f, -4f, 10f), body);
            foreach (float side in new[] { -1f, 1f })
            {
                Color32 color = side < 0f ? neonBlue : neonRed;
                // Round on the outside and straight where it slides on
                Vector2[] outline = ToyMesh.Round(1, true, RoundBox(36f, 102f, 15f));
                for (int i = 0; i < outline.Length; i++)
                    if (outline[i].x * side < 0f)
                        outline[i] = P(Mathf.Abs(outline[i].y) > 49f || Mathf.Abs(outline[i].x) < 18f ? -side * 18f * Mathf.Clamp01(Mathf.Abs(outline[i].x) / 3f) : outline[i].x, Mathf.Abs(outline[i].y) > 36f ? Mathf.Sign(outline[i].y) * 51f : outline[i].y);
                m.With(ToyFinish.Satin).At(V(side * 54f, 6f, -5f)).Board(RoundBox(35f, 102f, 14f), 15f, 4f, color).At(Vector3.zero).Block(V(side * 42f, 6f, -5f), V(10f, 101f, 15f), 3f, color);
                m.Block(V(side * 52f, 56f, 1f), V(30f, 8f, 12f), 3.4f, coal);
            }
            Face f = new Face(m, (x, y) => Mathf.Abs(x) > 36f ? -12.6f : clay.Front(x, y));
            f.Stick(-54f, 30f, 7.4f, coal, black, 8f).Stick(54f, -4f, 7.4f, coal, black, 8f).Four(-54f, -4f, 9.6f, 4.2f, coal, coal, coal, coal).Four(54f, 30f, 9.6f, 4.2f, coal, coal, coal, coal);
            return f.Bean(-42f, 50f, 7f, 2f, 0f, black, 1.2f).Bean(42f, 50f, 7f, 2f, 0f, black, 1.2f).Bean(42f, 50f, 2f, 7f, 0f, black, 1.2f).Bean(-44f, -24f, 6f, 6f, 0f, coal, 1.2f).Key(44f, -24f, 3.4f, coal, 1f).mesh;
        }

        private static ToyMesh Brick()
        {
            Color32 body = Rgb(198, 195, 190), frame = Rgb(112, 112, 128), berry = Rgb(150, 28, 82);
            ToyMesh m = New();
            // Only the corner at the bottom right is big and round
            List<Vector2> outline = new List<Vector2> { P(-45f, 70f), P(-42f, 74f), P(42f, 74f), P(45f, 70f) };
            for (int i = 0; i <= 10; i++)
                outline.Add(P(25f + Mathf.Cos(i * Mathf.PI * 0.05f) * 20f, -54f - Mathf.Sin(i * Mathf.PI * 0.05f) * 20f));
            outline.Add(P(-42f, -74f));
            outline.Add(P(-45f, -70f));
            m.Board(outline.ToArray(), 27f, 3f, body).Block(V(0f, 66.6f, -13.6f), V(88f, 1.2f, 1f), 0.3f, frame);
            m.With(ToyFinish.Gloss).At(V(0f, 33f, -13.6f)).Board(RoundBox(78f, 58f, 6f), 2f, 0.6f, frame).At(Vector3.zero);
            m.Block(V(0f, 56f, -14.8f), V(70f, 0.8f, 0.8f), 0.2f, berry).Block(V(0f, 53.6f, -14.8f), V(70f, 0.8f, 0.8f), 0.2f, blue);
            Screen(m, V(2f, 31f, -14.6f), P(49f, 44f), Rgb(140, 158, 42));
            Light(m, V(-32f, 38f, -14.8f), V(2.6f, 2.6f, 1f), red);
            Face f = new Face(m.With(ToyFinish.Satin), (x, y) => -13.5f);
            f.Plate(-27f, -18f, 13f, Rgb(188, 185, 180), 0.3f).Cross(-27f, -18f, 22f, 7.4f, black).Key(33f, -12f, 5.4f, berry).Key(18f, -19f, 5.4f, berry).Bean(-9f, -49f, 11f, 3.6f, 25f, ash).Bean(7f, -49f, 11f, 3.6f, 25f, ash);
            for (int i = 0; i < 6; i++)
                f.Bean(18f + i * 4.6f, -58f + i * 2.1f, 1.8f, 15f, -28f, Rgb(120, 118, 116), 0.4f);
            return m;
        }

        private static ToyMesh Advance()
        {
            Color32 pale = Rgb(214, 214, 220);
            ToyMesh m = New();
            foreach (float side in new[] { -1f, 1f })
                m.At(V(side * 54f, 31f, 3f), V(0f, 0f, side * -14f)).Block(Vector3.zero, V(38f, 15f, 16f), 6f, pale).At(Vector3.zero);
            m.Board(ToyMesh.Round(8, true, Mirror(P(30f, 41f), P(58f, 37f), P(70f, 22f), P(72f, -4f), P(64f, -26f), P(44f, -35f), P(20f, -40f))), 23f, 6f, indigo);
            m.With(ToyFinish.Gloss).At(V(0f, 3f, -11.8f)).Board(ToyMesh.Round(7, true, Mirror(P(30f, 30f), P(38f, 27f), P(38f, -18f), P(32f, -27f), P(12f, -30f))), 1.8f, 0.6f, black).At(Vector3.zero);
            Screen(m, V(0f, 6f, -12.4f), P(61f, 41f), Rgb(92, 98, 96));
            Face f = new Face(m, (x, y) => -11.4f);
            f.Cross(-55f, 12f, 17f, 5.8f, pale).Key(58f, 12f, 5f, pale).Key(47f, 7f, 5f, pale).Key(-46f, -8f, 2.4f, pale, 1.2f).Key(-46f, -17f, 2.4f, pale, 1.2f);
            for (int i = 0; i < 5; i++)
                f.Bean(50f, -10f - i * 4f, 16f, 1.6f, -8f, Rgb(52, 46, 112), 0.4f);
            return Light(m, V(48f, 27f, -11.8f), V(2.4f, 2.4f, 1f), green);
        }

        private static ToyMesh Clam(Color32 body, Color32 inner, Vector2 top, Vector2 bottom, bool slide)
        {
            ToyMesh m = New(ToyFinish.Gloss);
            m.At(V(0f, -38f, 0f)).Board(RoundBox(133f, 73f, 9f), 12f, 3.6f, body).At(Vector3.zero);
            Vector3 lean = V(-24f, 0f, 0f);
            m.At(V(0f, 0f, 0f), lean).Board(Array.ConvertAll(RoundBox(133f, 73f, 9f), point => point + P(0f, 39f)), 9f, 3f, body);
            m.With(ToyFinish.Satin).Block(V(0f, 40f, -4.2f), V(124f, 64f, 1.4f), 0.6f, inner);
            Screen(m, V(0f, 41f, -5f), top, glass);
            if (slide)
                Light(m, V(56f, 62f, -5f), V(2f, 6f, 1f), Rgb(80, 220, 120));
            for (int side = -1; side < 2; side += 2)
                for (int i = 0; i < 3; i++)
                    m.With(ToyFinish.Matte).Key(V(side * 58f, 36f + i * 5f, -4.4f), 1f, black);
            m.At(Vector3.zero).With(ToyFinish.Satin).Rod(V(-46f, 0f, -1f), V(46f, 0f, -1f), 5.4f, 5.4f, body, 1f);
            m.Block(V(0f, -38f, -5.6f), V(124f, 64f, 1.4f), 0.6f, inner);
            Screen(m, V(0f, slide ? -35f : -36f, -6.4f), bottom, glass);
            return m;
        }

        private static ToyMesh DsLite()
        {
            ToyMesh m = Clam(white, Rgb(226, 227, 230), P(62f, 47f), P(62f, 47f), false);
            return new Face(m, (x, y) => -6.2f).Cross(-49f, -26f, 18f, 6f, white).Four(49f, -26f, 7.4f, 3.4f, white, white, white, white).Key(42f, -52f, 2.2f, silver, 1f).Key(42f, -60f, 2.2f, silver, 1f).mesh;
        }

        private static ToyMesh ThreeDs()
        {
            Color32 aqua = Rgb(0, 148, 170);
            ToyMesh m = Clam(aqua, black, P(77f, 46f), P(62f, 47f), true);
            Face f = new Face(m, (x, y) => -6.2f);
            f.Plate(-49f, -20f, 9.6f, coal, 0.4f).Key(-49f, -20f, 7.4f, ash, 1.4f).Cross(-49f, -48f, 15f, 5f, coal, 1.8f).Four(49f, -22f, 7.4f, 3.6f, coal, coal, coal, coal);
            return f.Bean(-14f, -65f, 14f, 4f, 0f, coal, 0.9f).Bean(0f, -65f, 13f, 4f, 0f, coal, 0.9f).Bean(14f, -65f, 14f, 4f, 0f, coal, 0.9f).mesh;
        }

        #endregion

        #region Sega and Atari

        private static ToyMesh Master()
        {
            ToyMesh m = New();
            // Slanted ends, and a red field with the slot to the right of the middle
            m.At(V(0f, 0f, 0f), V(0f, 90f, 0f)).Board(new[] { P(84f, 8f), P(84f, 34f), P(66f, 52f), P(-80f, 66f), P(-85f, 60f), P(-85f, 8f) }, 300f, 2f, black).At(Vector3.zero);
            m.Block(V(0f, 24f, 0f), V(364f, 32f, 168f), 5f, black, 0.97f).Block(V(0f, 5f, 0f), V(340f, 10f, 150f), 2f, coal);
            foreach (float side in new[] { -1f, 1f })
                m.At(V(side * 160f, 40f, 6f), V(-5f, 0f, side * -22f)).Block(Vector3.zero, V(46f, 16f, 150f), 3f, iron).At(Vector3.zero);
            m.At(V(38f, 57f, -14f), V(-5.5f, 0f, 0f)).Block(Vector3.zero, V(116f, 6f, 92f), 1f, red).Block(V(0f, 2.6f, 20f), V(104f, 3f, 13f), 0.8f, black).Block(V(-20f, 2.8f, -20f), V(34f, 3f, 22f), 0.8f, black)
                .Block(V(30f, 3.4f, -20f), V(26f, 4f, 16f), 1.4f, coal).Block(V(-30f, 2.8f, 38f), V(38f, 2.6f, 6f), 0.8f, Rgb(244, 226, 224)).At(Vector3.zero);
            m.With(ToyFinish.Matte).Block(V(38f, 65f, 50f), V(112f, 4f, 15f), 1f, Rgb(8, 8, 10)).With(ToyFinish.Satin).Block(V(38f, 66f, 60f), V(118f, 4f, 4f), 1f, ash);
            m.Block(V(0f, 33f, -84.4f), V(352f, 1.4f, 1f), 0.3f, red);
            Slot(m, -46f, 22f, -84.6f, 24f, 10f, iron);
            Slot(m, -10f, 22f, -84.6f, 24f, 10f, iron);
            return Light(m, V(-140f, 26f, -84.6f), V(8f, 3f, 1.4f), red);
        }

        private static ToyMesh MasterPad()
        {
            ToyMesh m = New().Block(Vector3.zero, V(112f, 48f, 16f), 2.4f, black).Block(V(-31f, 0f, -8.4f), V(42f, 42f, 1.6f), 0.6f, red).Block(V(-31f, 0f, -9f), V(40f, 40f, 1.6f), 0.6f, black);
            m.Block(V(34f, 13f, -8.4f), V(36f, 5f, 1.4f), 0.5f, red);
            Ribs(m, V(-5f, -14f, -8.3f), V(0f, 5f, 0f), 7, V(8f, 2.4f, 1.2f), iron);
            Face f = new Face(m, (x, y) => -9.6f);
            f.Plate(-31f, 0f, 17f, coal, 0.8f).Bean(-31f, 0f, 26f, 26f, 0f, black, 3f).Key(-31f, 0f, 3.4f, iron, 7f);
            foreach (float x in new[] { 25f, 43f })
                m.Block(V(x, -4f, -8.6f), V(16f, 16f, 1.6f), 0.6f, iron);
            return f.Key(25f, -4f, 6f, coal).Key(43f, -4f, 6f, coal).mesh;
        }

        private static ToyMesh Genesis()
        {
            ToyMesh m = New().Block(V(0f, 25f, 0f), V(280f, 42f, 212f), 4f, black).Block(V(0f, 5f, 0f), V(262f, 10f, 196f), 2f, coal).Block(V(-62f, 48f, 0f), V(150f, 6f, 206f), 2f, black);
            // The big circle with its slot, and the slanted ribs on the left
            Disc(m, 30f, 44f, 14f, 92f, 12f, coal, 3f);
            Disc(m.With(ToyFinish.Gloss), 30f, 52f, 14f, 84f, 7f, black, 2.4f);
            m.With(ToyFinish.Satin).Torus(V(30f, 58.6f, 14f), Vector3.up, 76f, 0.9f, red, 0.5f);
            m.Block(V(30f, 61f, 32f), V(122f, 8f, 30f), 3f, coal).With(ToyFinish.Matte).Block(V(30f, 65f, 32f), V(112f, 1.6f, 15f), 0.6f, Rgb(8, 8, 10));
            m.With(ToyFinish.Gloss).Block(V(30f, 59f, -28f), V(66f, 2f, 30f), 0.8f, glass).Block(V(30f, 59f, -50f), V(50f, 2.4f, 9f), 1f, silver);
            Ribs(m.With(ToyFinish.Satin), V(-98f, 52f, 6f), V(0f, 0f, 11f), 8, V(58f, 4f, 5f), coal);
            m.Block(V(-96f, 51.6f, -50f), V(50f, 2f, 46f), 0.8f, coal).Block(V(-108f, 53.6f, -50f), V(10f, 5f, 22f), 2f, iron).Block(V(-84f, 53f, -58f), V(16f, 4f, 10f), 1.6f, Rgb(200, 200, 204));
            Light(m, V(-84f, 53f, -38f), V(8f, 2f, 3f), red);
            Slot(m, 56f, 20f, -106f, 24f, 10f, iron);
            return Slot(m, 100f, 20f, -106f, 24f, 10f, iron);
        }

        private static ToyMesh Bow(Color32 body, Color32 trim) =>
            New().Board(ToyMesh.Round(9, true, Mirror(P(20f, 32f), P(46f, 34f), P(68f, 18f), P(74f, -10f), P(66f, -36f), P(50f, -42f), P(36f, -30f), P(14f, -19f))), 24f, 9f, body)
                .Block(V(0f, 35f, 2f), V(36f, 5f, 12f), 2f, trim);

        private static ToyMesh GenesisPad()
        {
            ToyMesh m = Bow(black, coal);
            Face f = new Face(m, (x, y) => -11.9f);
            f.Plate(-42f, 4f, 20f, coal, 0.7f).Plate(-42f, 4f, 15f, black, 1.6f).Cross(-42f, 4f, 25f, 8f, coal, 3.4f);
            return f.Bean(8f, 15f, 15f, 5f, 0f, iron).Key(26f, -6f, 6.6f, iron).Key(42f, 2f, 6.6f, iron).Key(58f, 10f, 6.6f, iron).mesh;
        }

        private static ToyMesh Saturn()
        {
            ToyMesh m = New();
            Lid(m, V(0f, 4f, 0f), 260f, 50f, 230f, 14f, 5f, black);
            m.Block(V(0f, 58f, 8f), V(250f, 16f, 206f), 6f, black).Block(V(0f, 3f, 0f), V(240f, 6f, 210f), 1.5f, coal);
            // The disc lid is a rounded square
            Lid(m, V(0f, 64f, -4f), 148f, 5f, 146f, 42f, 1.6f, coal);
            Lid(m, V(0f, 65.4f, -4f), 142f, 5f, 140f, 40f, 2f, black);
            Disc(m.With(ToyFinish.Gloss), 0f, 69.6f, 14f, 14f, 1.6f, iron);
            m.With(ToyFinish.Satin).Block(V(0f, 66.4f, 92f), V(122f, 3f, 18f), 1.2f, coal).With(ToyFinish.Matte).Block(V(0f, 67.4f, 92f), V(112f, 2f, 10f), 0.8f, Rgb(8, 8, 10));
            m.With(ToyFinish.Satin);
            foreach (float side in new[] { -1f, 1f })
            {
                m.Block(V(side * 88f, 66f, -76f), V(30f, 4f, 13f), 1.8f, iron);
                Ribs(m, V(side * 130f, 36f, -60f), V(0f, 0f, 14f), 8, V(1.4f, 20f, 6f), coal);
            }
            Light(m, V(-112f, 66f, -88f), V(6f, 2f, 3f), green);
            m.Block(V(0f, 28f, -115f), V(132f, 26f, 3f), 1.2f, coal);
            Slot(m, -40f, 26f, -116.6f, 32f, 9f, iron);
            return Slot(m, 40f, 26f, -116.6f, 32f, 9f, iron);
        }

        private static ToyMesh SaturnPad()
        {
            ToyMesh m = Bow(black, coal);
            foreach (float side in new[] { -1f, 1f })
                m.At(V(side * 46f, 32f, 2f), V(0f, 0f, side * -16f)).Block(Vector3.zero, V(36f, 9f, 15f), 4f, coal).At(Vector3.zero);
            Face f = new Face(m, (x, y) => -11.9f);
            f.Plate(-42f, 4f, 20f, coal, 0.7f).Cross(-42f, 4f, 27f, 9f, black, 3.2f).Bean(0f, 2f, 15f, 6f, 0f, iron);
            for (int i = 0; i < 3; i++)
                f.Key(28f + i * 15f, -10f + i * 6f, 6.2f, coal, 3f).Key(25f + i * 13f, 7f + i * 5f, 4.6f, iron, 2.6f);
            return m;
        }

        private static ToyMesh Dream()
        {
            Color32 body = Rgb(226, 227, 226), gray = Rgb(176, 178, 180);
            ToyMesh m = New();
            Lid(m, V(0f, 3f, 0f), 190f, 56f, 195f, 16f, 6f, body);
            m.Block(V(0f, 3f, 0f), V(172f, 6f, 178f), 1.5f, ash);
            Disc(m, 0f, 57f, 8f, 82f, 4f, gray, 1f);
            Disc(m, 0f, 58f, 8f, 79f, 5f, body, 2.2f);
            m.At(V(0f, 63f, -58f), V(90f, 0f, 0f)).Board(new[] { P(-9f, 5f), P(9f, 5f), P(0f, -7f) }, 1.6f, 0.5f, Rgb(244, 126, 40), true).At(Vector3.zero);
            Disc(m, -74f, 57f, -76f, 10f, 4f, gray);
            Disc(m, 74f, 57f, -76f, 10f, 4f, gray);
            m.Block(V(0f, 26f, -97f), V(168f, 26f, 4f), 1.6f, gray);
            foreach (float x in new[] { -60f, -20f, 20f, 60f })
                Slot(m, x, 24f, -99.4f, 24f, 11f, iron);
            Ribs(m.With(ToyFinish.Satin), V(95f, 30f, -40f), V(0f, 0f, 9f), 12, V(1.4f, 22f, 4f), gray);
            return m;
        }

        private static ToyMesh DreamPad()
        {
            Color32 body = Rgb(226, 227, 226), gray = Rgb(176, 178, 180);
            Clay clay = new Clay(14f).Box(V(0f, 8f, 2f), V(112f, 74f, 30f), 12f).Rods(V(46f, 14f, 2f), V(48f, 12f, 2f), 31f, 31f, 2f).Rods(V(58f, 0f, 8f), V(62f, -32f, 20f), 21f, 14f, 1f);
            (ToyMesh m, Face f) = Molded(clay, V(190f, 136f, 90f), V(0f, -4f, 8f), body);
            m.With(ToyFinish.Gloss).Block(V(0f, 22f, -13.4f), V(48f, 36f, 3f), 1.3f, gray).Block(V(0f, 22f, -14.6f), V(40f, 28f, 3f), 1.3f, Rgb(128, 146, 122));
            f.Stick(-52f, 23f, 8.4f, gray, gray, 8f).Cross(-52f, -8f, 23f, 7.6f, gray, 3.4f).Four(52f, 10f, 12.6f, 6f, red, blue, yellow, green);
            m.With(ToyFinish.Gloss).At(V(0f, -12f, clay.Front(0f, -12f))).Board(new[] { P(-6f, -4f), P(6f, -4f), P(0f, 6f) }, 4f, 1f, Rgb(244, 126, 40)).At(Vector3.zero).With(ToyFinish.Satin);
            foreach (float side in new[] { -1f, 1f })
                m.Block(V(side * 50f, 34f, 14f), V(26f, 16f, 20f), 6f, gray);
            return m;
        }

        private static ToyMesh Atari()
        {
            Color32 wood = Rgb(126, 76, 40), grain = Rgb(92, 52, 28), orange = Rgb(226, 120, 50);
            ToyMesh m = New();
            // Low in the front, and a raised strip with the switches in the back
            m.At(Vector3.zero, V(0f, 90f, 0f)).Board(new[] { P(112f, 6f), P(116f, 36f), P(108f, 42f), P(-18f, 58f), P(-40f, 84f), P(-100f, 88f), P(-116f, 70f), P(-108f, 6f) }, 340f, 2.4f, black).At(Vector3.zero);
            for (int i = 0; i < 12; i++)
            {
                float z = -100f + i * 9.6f;
                m.Block(V(0f, 43.6f + (z + 100f) * 0.127f, z), V(334f, 4f, 5.4f), 1.4f, coal);
            }
            m.With(ToyFinish.Satin).Block(V(0f, 24f, -114.6f), V(334f, 26f, 4f), 1.4f, wood);
            for (int i = 0; i < 4; i++)
                m.Block(V(i * 30f - 45f, 15.5f + i * 5.6f, -116.5f), V(220f, 0.9f, 0.8f), 0.2f, grain);
            m.At(V(0f, 86.6f, 70f), V(-4f, 0f, 0f)).Block(Vector3.zero, V(322f, 2f, 54f), 0.7f, orange).Block(V(0f, 0.6f, 0f), V(318f, 2f, 50f), 0.7f, black).Block(V(0f, 1.4f, -2f), V(112f, 3f, 32f), 1f, coal)
                .With(ToyFinish.Matte).Block(V(0f, 2.4f, 0f), V(96f, 2f, 16f), 0.7f, Rgb(6, 6, 8)).With(ToyFinish.Metal);
            foreach (float x in new[] { -132f, -98f, 98f, 132f })
                m.Torus(V(x, 1.8f, 0f), Vector3.up, 5f, 1.2f, silver).Pipe(silver, 2.8f, V(x, 1f, 0f), V(x, 10f, -3f), V(x, 18f, -8f));
            return m.At(Vector3.zero);
        }

        private static ToyMesh AtariStick()
        {
            Color32 orange = Rgb(226, 120, 50);
            ToyMesh m = New().Block(Vector3.zero, V(92f, 92f, 32f), 5f, coal).Block(V(0f, 0f, 9f), V(95f, 95f, 15f), 5f, black);
            m.Torus(V(0f, 0f, -16f), Vector3.back, 35f, 0.9f, orange, 0.6f).With(ToyFinish.Matte);
            m.Turned(V(0f, 0f, -14f), Vector3.back, black, 0.9f, P(31f, 0f), P(31f, 3f), P(26f, 4f), P(26f, 7f), P(21f, 8f), P(21f, 11f), P(16f, 12f), P(16f, 15f), P(11f, 17f), P(10f, 20f));
            m.With(ToyFinish.Satin).Turned(V(0f, 0f, -30f), Vector3.back, _ => black, 1.6f, new[] { P(0f, 0f), P(9.5f, 0f), P(8f, 30f), P(10f, 62f), P(10f, 78f), P(7f, 82f), P(0f, 82f) }, 6);
            return new Face(m, (x, y) => -16f).Plate(-34f, 34f, 9.6f, black, 1f).Key(-34f, 34f, 7.6f, Rgb(232, 66, 36), 4f).mesh;
        }

        #endregion

        #region Sony

        private static ToyMesh Station()
        {
            Color32 body = Rgb(178, 176, 178), dark = Rgb(126, 125, 130);
            ToyMesh m = New().Block(V(0f, 27f, 0f), V(270f, 46f, 188f), 4f, body).Block(V(0f, 4f, 0f), V(252f, 8f, 172f), 1.5f, dark).Block(V(0f, 51f, 0f), V(262f, 5f, 180f), 2f, body);
            Disc(m, 0f, 52f, 4f, 76f, 4f, dark, 1f);
            Disc(m, 0f, 53f, 4f, 73f, 6f, body, 2.4f);
            m.Torus(V(0f, 58.6f, 4f), Vector3.up, 52f, 0.6f, dark);
            Disc(m, -106f, 52f, -58f, 14f, 4f, body);
            Disc(m, -106f, 52f, -22f, 9f, 3.4f, dark);
            Disc(m, 106f, 52f, -58f, 14f, 4f, body);
            Light(m, V(-106f, 54f, -38f), V(6f, 2f, 3f), green);
            for (int side = -1; side < 2; side += 2)
                Ribs(m.With(ToyFinish.Satin), V(side * 106f, 53.4f, 20f), V(0f, 0f, 8f), 8, V(34f, 1.4f, 3.4f), dark);
            m.Block(V(0f, 26f, -93f), V(176f, 36f, 4f), 1.6f, dark);
            foreach (float x in new[] { -46f, 46f })
            {
                m.With(ToyFinish.Satin).Block(V(x, 36f, -95.4f), V(74f, 9f, 2f), 0.8f, body);
                Slot(m, x, 20f, -95.4f, 50f, 9f, iron);
            }
            return m;
        }

        private static ToyMesh Station2()
        {
            Color32 side = Rgb(30, 31, 36), line = Rgb(60, 70, 130);
            ToyMesh m = New().Block(V(0f, 21f, 4f), V(282f, 36f, 174f), 2f, side).Block(V(0f, 59f, 0f), V(301f, 38f, 182f), 2f, side).Block(V(0f, 39.5f, 2f), V(292f, 3f, 176f), 0.8f, black);
            foreach (float x in new[] { -120f, 120f })
                m.Block(V(x, 1.5f, 0f), V(20f, 3f, 130f), 1f, black);
            // Grooves all around the upper part, the tray, and the ports below
            for (int i = 0; i < 6; i++)
            {
                m.With(ToyFinish.Matte).Block(V(42f, 46f + i * 5.2f, -90.8f), V(214f, 1.6f, 1.4f), 0.4f, black);
                foreach (float x in new[] { -150.3f, 150.3f })
                    m.Block(V(x, 46f + i * 5.2f, 0f), V(1.4f, 1.6f, 178f), 0.4f, black);
            }
            m.With(ToyFinish.Satin).Block(V(-108f, 62f, -91f), V(78f, 20f, 2f), 0.8f, black).Block(V(-108f, 62f, -91.8f), V(76f, 18f, 2f), 0.8f, side);
            m.Block(V(0f, 78.3f, 0f), V(1.6f, 0.8f, 180f), 0.2f, line);
            m.Key(V(134f, 66f, -90.6f), 4f, iron).Key(V(134f, 53f, -90.6f), 4f, iron);
            Light(m, V(122f, 66f, -91.4f), V(3f, 5f, 1.4f), green);
            Light(m, V(122f, 53f, -91.4f), V(3f, 5f, 1.4f), blue);
            foreach (float x in new[] { -112f, -52f })
            {
                Slot(m, x, 27f, -83.4f, 44f, 5f, coal);
                Slot(m, x, 15f, -83.4f, 46f, 9f, coal);
            }
            foreach (float x in new[] { 30f, 50f })
                Slot(m, x, 20f, -83.4f, 13f, 5f, iron);
            return m;
        }

        private static ToyMesh DualShock(Color32 body, Color32 parts, bool home)
        {
            Clay clay = new Clay(10f).Box(V(0f, 12f, 3f), V(92f, 34f, 24f), 10f).Rods(V(50f, 14f, 2f), V(50f, 13f, 2f), 24f, 24f, 1.75f).Rods(V(54f, 2f, 6f), V(67f, -56f, 20f), 17f, 12.5f, 1.05f).Rods(V(27f, -13f, 2f), V(27f, -14f, 2f), 15.5f, 15.5f, 1.15f);
            (ToyMesh m, Face f) = Molded(clay, V(190f, 140f, 80f), V(0f, -14f, 8f), body);
            f.Arrows(-50f, 14f, 9f, 4.2f, parts).Four(50f, 14f, 12.6f, 5.4f, parts, parts, parts, parts).Stick(-27f, -14f, 9.4f, parts, body).Stick(27f, -14f, 9.4f, parts, body);
            f.Signs(50f, 14f, 12.6f, 1f);
            m.With(ToyFinish.Satin, 0.55f);
            foreach (float side in new[] { -1f, 1f })
                m.Block(V(side * 50f, 35f, 0f), V(26f, 9f, 10f), 3.4f, parts).Block(V(side * 50f, 35f, 14f), V(27f, 12f, 14f), 4.4f, parts);
            f.Bean(-13f, 12f, 9f, 4.4f, 0f, parts).Bean(13f, 12f, 9f, 4.4f, 0f, parts);
            return home ? f.Key(0f, 5f, 4.6f, ash, 1f).mesh : f.Bean(0f, -4f, 8f, 4f, 0f, parts, 1.2f).mesh;
        }

        private static ToyMesh Station3()
        {
            ToyMesh m = New(ToyFinish.Matte);
            // A bow over the whole width, matte with a shiny front that steps back at the bottom
            List<Vector2> outline = new List<Vector2> { P(-145f, 22f) };
            for (int i = 0; i <= 14; i++)
                outline.Add(P(-145f + i * 290f / 14f, 46f + Mathf.Sin(i / 14f * Mathf.PI) * 19f));
            outline.Add(P(145f, 22f));
            m.At(V(0f, 0f, 2f)).Board(outline.ToArray(), 286f, 2f, coal).At(Vector3.zero);
            m.With(ToyFinish.Gloss).Block(V(0f, 14f, 6f), V(286f, 24f, 280f), 2.4f, black);
            m.With(ToyFinish.Matte).Block(V(24f, 32f, -141.6f), V(150f, 2.6f, 1.6f), 0.5f, Rgb(6, 6, 8)).With(ToyFinish.Metal).Block(V(0f, 24f, -139f), V(284f, 2.4f, 6f), 0.8f, silver).With(ToyFinish.Satin);
            m.Key(V(112f, 32f, -140.8f), 4f, iron).Key(V(98f, 32f, -140.8f), 4f, iron);
            Light(m, V(126f, 32f, -141.4f), V(4f, 2f, 1.4f), green);
            Slot(m, -112f, 14f, -134f, 13f, 5f, iron);
            return Slot(m, -88f, 14f, -134f, 13f, 5f, iron);
        }

        private static ToyMesh Station4()
        {
            ToyMesh m = New();
            // Two leaning slabs with a gap between them
            void Slab(float low, float high, float wide, float x, Color32 color, ToyFinish finish) =>
                m.With(finish).At(V(x, 0f, 0f), V(0f, 90f, 0f)).Board(new[] { P(138f + low * 0.28f, low), P(138f + high * 0.28f, high), P(-150f + high * 0.28f, high), P(-150f + low * 0.28f, low) }, wide, 1f, color).At(Vector3.zero);
            Slab(3f, 25f, 275f, 0f, coal, ToyFinish.Satin);
            Slab(24f, 30f, 268f, 0f, Rgb(8, 8, 10), ToyFinish.Matte);
            Slab(29f, 53f, 184f, 45.5f, coal, ToyFinish.Satin);
            Slab(29f, 53f, 90f, -92.5f, black, ToyFinish.Gloss);
            Light(m.At(V(-46.8f, 53.2f, 0f)), Vector3.zero, V(1.6f, 0.8f, 280f), Rgb(110, 170, 255));
            return m.At(Vector3.zero);
        }

        private static ToyMesh DualShock4()
        {
            Color32 body = Rgb(40, 41, 45);
            Clay clay = new Clay(13f).Box(V(0f, 14f, 3f), V(112f, 46f, 26f), 11f).Rods(V(56f, 14f, 3f), V(56f, 13f, 3f), 24f, 24f, 1.6f).Rods(V(60f, 2f, 6f), V(69f, -52f, 20f), 18f, 14f, 1.05f).Rods(V(27f, -9f, 2f), V(27f, -10f, 2f), 16f, 16f, 1.2f);
            (ToyMesh m, Face f) = Molded(clay, V(196f, 140f, 84f), V(0f, -12f, 8f), body);
            m.With(ToyFinish.Gloss).Block(V(0f, 21f, clay.Front(0f, 21f)), V(54f, 27f, 3f), 1.3f, black);
            Light(m, V(0f, 36f, 9f), V(46f, 6f, 8f), blue);
            f.Arrows(-55f, 18f, 9f, 4.2f, iron).Four(55f, 18f, 12.6f, 5.2f, black, black, black, black).Signs(55f, 18f, 12.6f, 0.95f).Stick(-27f, -10f, 9.6f, coal, black).Stick(27f, -10f, 9.6f, coal, black);
            m.With(ToyFinish.Satin);
            foreach (float side in new[] { -1f, 1f })
                m.Block(V(side * 55f, 37f, -1f), V(30f, 8f, 10f), 3.4f, black).Block(V(side * 55f, 36f, 13f), V(30f, 13f, 16f), 5f, black);
            return f.Bean(-33f, 31f, 3.4f, 7f, 0f, iron, 1f).Bean(33f, 31f, 3.4f, 7f, 0f, iron, 1f).Key(0f, -3f, 4.4f, iron, 1f).mesh;
        }

        private static ToyMesh Psp()
        {
            ToyMesh m = New(ToyFinish.Gloss);
            Vector2[] outline = ToyMesh.Round(8, true, Mirror(P(40f, 36.5f), P(66f, 35f), P(82f, 20f), P(85f, 0f), P(82f, -20f), P(66f, -35f), P(40f, -36.5f)));
            m.At(V(0f, 0f, 5f)).With(ToyFinish.Metal).Board(Array.ConvertAll(outline, point => point * 1.012f), 9f, 3f, silver).At(Vector3.zero).With(ToyFinish.Gloss).Board(outline, 17f, 4f, black);
            Screen(m, V(0f, 3f, -8.6f), P(96f, 55f), Rgb(58, 62, 70));
            Face f = new Face(m, (x, y) => -8.4f);
            f.Arrows(-64f, 10f, 8f, 3.8f, coal).Four(64f, 10f, 10f, 4.4f, coal, coal, coal, coal).Signs(64f, 10f, 10f, 0.8f).Plate(-64f, -17f, 7.6f, iron, 0.5f).Key(-64f, -17f, 6f, coal, 1.2f);
            for (int i = 0; i < 7; i++)
                f.Bean(-42f + i * 14f, -31f, 9f, 3.4f, 0f, coal, 0.9f);
            return m;
        }

        private static ToyMesh Vita()
        {
            ToyMesh m = New(ToyFinish.Gloss).Board(RoundBox(182f, 84f, 40f, 14), 17f, 5f, black);
            m.At(V(0f, 0f, 1f)).With(ToyFinish.Metal).Board(RoundBox(183.6f, 85.6f, 41f, 14), 3f, 1.4f, iron).At(Vector3.zero);
            Screen(m, V(0f, 3f, -8.8f), P(111f, 63f), Rgb(40, 46, 62));
            Face f = new Face(m, (x, y) => -8.4f);
            f.Arrows(-73f, 14f, 7.4f, 3.5f, coal).Four(73f, 14f, 9f, 4f, coal, coal, coal, coal).Signs(73f, 14f, 9f, 0.72f).Stick(-70f, -12f, 5.6f, iron, coal, 4f).Stick(70f, -12f, 5.6f, iron, coal, 4f);
            return f.Key(-74f, -29f, 3.6f, iron, 0.8f).Key(68f, -31f, 2.6f, iron, 0.8f).Key(77f, -26f, 2.6f, iron, 0.8f).mesh;
        }

        #endregion

        #region Microsoft and arcade

        private static ToyMesh XBox()
        {
            Color32 body = Rgb(38, 39, 40), rib = Rgb(24, 25, 26);
            ToyMesh m = New().Block(V(0f, 46f, 0f), V(320f, 84f, 260f), 5f, body).Block(V(0f, 3f, 0f), V(290f, 6f, 230f), 1.5f, black);
            // The X on the top stands out between four fields with ribs
            for (int i = 0; i < 4; i++)
            {
                bool wide = i % 2 == 0;
                float turn = i * 90f, away = wide ? 130f : 160f;
                Vector3 way = Quaternion.Euler(0f, turn, 0f) * Vector3.forward, across = Quaternion.Euler(0f, turn, 0f) * Vector3.right;
                if (!wide)
                    for (int n = 0; n < 11; n++)
                    {
                        float far = away - 8f - n * 9f, long_ = far * (130f / 160f) * 1.5f - 26f;
                        m.At(way * far + Vector3.up * 88.4f, V(0f, turn, 0f)).Block(Vector3.zero, V(long_, 3f, 4.4f), 1f, rib).At(Vector3.zero);
                    }
            }
            foreach (float turn in new[] { -52f, 52f })
                m.At(V(0f, 88f, 0f), V(0f, turn, 0f)).Block(Vector3.zero, V(36f, 8f, 378f), 3f, body, 1f).At(Vector3.zero);
            Disc(m, 0f, 86f, 0f, 44f, 8f, body, 2.4f);
            m.With(ToyFinish.Metal).Torus(V(0f, 94f, 0f), Vector3.up, 30f, 2.4f, silver, 1.6f).With(ToyFinish.Gloss).Orb(V(0f, 93f, 0f), V(29f, 6f, 29f), Rgb(74, 170, 40), 12, 48);
            // Front with the tray, two round buttons and four ports
            m.With(ToyFinish.Satin).Block(V(0f, 46f, -130f), V(46f, 84f, 6f), 2.4f, rib).Block(V(-86f, 62f, -130.4f), V(118f, 22f, 2.4f), 1f, rib).Block(V(-86f, 62f, -131.2f), V(115f, 19f, 2.4f), 1f, body);
            m.Key(V(0f, 58f, -132.6f), 8f, silver).Key(V(0f, 34f, -132.6f), 5.4f, silver);
            m.Torus(V(0f, 58f, -133.6f), Vector3.back, 10f, 1f, Rgb(80, 220, 60), 0.6f, glow: true);
            foreach (float x in new[] { -124f, -84f, 84f, 124f })
                Hole(m, x, 30f, -131f, 10f, iron);
            return m;
        }

        private static ToyMesh XBoxPad()
        {
            Color32 body = Rgb(36, 37, 38);
            Clay clay = new Clay(15f).Rod(V(-34f, 14f, 2f), V(34f, 14f, 2f), 27f, 27f, 1.7f).Rods(V(46f, 14f, 3f), V(47f, 12f, 3f), 27f, 27f, 1.6f).Rods(V(52f, 0f, 6f), V(64f, -52f, 20f), 18f, 12f, 1f).Rods(V(26f, -12f, 2f), V(26f, -12f, 2f), 17f, 17f, 1.25f);
            (ToyMesh m, Face f) = Molded(clay, V(186f, 140f, 84f), V(0f, -10f, 8f), body);
            f.Plate(0f, 18f, 15f, iron, 0.8f);
            m.With(ToyFinish.Gloss).Orb(V(0f, 18f, clay.Front(0f, 18f) - 0.4f), V(13f, 13f, 3f), Rgb(74, 170, 40), 12, 40);
            f.Stick(-46f, 17f, 9.4f, coal, black).Stick(25f, -13f, 9.4f, coal, black).Plate(-25f, -13f, 13f, black, 0.6f).Cross(-25f, -13f, 21f, 7f, coal);
            f.Four(47f, 15f, 11.4f, 5.4f, green, red, blue, yellow).Key(62f, -5f, 3.4f, white, 1.6f).Key(54f, -13f, 3.4f, black, 1.6f).Key(-58f, -7f, 3.2f, iron, 1.4f).Key(-52f, -14f, 3.2f, iron, 1.4f);
            m.With(ToyFinish.Satin);
            foreach (float side in new[] { -1f, 1f })
                m.Block(V(side * 48f, 35f, 11f), V(28f, 14f, 20f), 6f, black);
            return m;
        }

        private static ToyMesh XBox360()
        {
            Color32 body = Rgb(236, 236, 232), gray = Rgb(168, 172, 174);
            ToyMesh m = New();
            // Its waist: every side bends in a bit
            List<Vector2> outline = new List<Vector2>();
            for (int i = 0; i <= 12; i++)
                outline.Add(P(-148f + i * 296f / 12f, 83f - Mathf.Sin(i / 12f * Mathf.PI) * 6f));
            for (int i = 0; i <= 12; i++)
                outline.Add(P(148f - i * 296f / 12f, 2f + Mathf.Sin(i / 12f * Mathf.PI) * 5f));
            m.Board(outline.ToArray(), 256f, 5f, body);
            foreach (float side in new[] { -1f, 1f })
            {
                m.Block(V(side * 150f, 42.5f, 0f), V(8f, 77f, 246f), 3f, gray);
                for (int i = 0; i < 6; i++)
                    Ribs(m.With(ToyFinish.Matte), V(side * 154f, 16f + i * 10.5f, -104f), V(0f, 0f, 16f), 14, V(1f, 5f, 9f), iron);
                m.With(ToyFinish.Satin);
            }
            m.With(ToyFinish.Metal).Block(V(-38f, 52f, -128.2f), V(176f, 15f, 2.6f), 1.2f, silver).With(ToyFinish.Satin);
            m.Block(V(-112f, 24f, -128f), V(22f, 10f, 2f), 0.9f, iron).Block(V(-50f, 24f, -128f), V(44f, 9f, 2f), 0.9f, Rgb(216, 217, 214)).Block(V(2f, 24f, -128f), V(44f, 9f, 2f), 0.9f, Rgb(216, 217, 214));
            m.With(ToyFinish.Metal).Torus(V(92f, 40f, -128.4f), Vector3.back, 14f, 1.6f, silver, 1f).With(ToyFinish.Satin).Key(V(92f, 40f, -127.4f), 11f, body);
            for (int i = 0; i < 4; i++)
                m.At(V(92f, 40f, -129.6f), V(0f, 0f, i * 90f)).Torus(V(5f, 5f, 0f), Vector3.back, 1f, 0.8f, i == 1 ? Rgb(90, 220, 70) : gray, 0.5f, 12, 6, i == 1).At(Vector3.zero);
            return m.Block(V(-126f, 84f, 34f), V(50f, 18f, 184f), 6f, gray);
        }

        private static ToyMesh XBox360Pad()
        {
            Color32 body = Rgb(236, 236, 232), gray = Rgb(150, 154, 158);
            Clay clay = new Clay(16f).Rod(V(-34f, 14f, 3f), V(34f, 14f, 3f), 25f, 25f, 1.45f).Rods(V(48f, 14f, 3f), V(49f, 12f, 3f), 26f, 26f, 1.5f).Rods(V(56f, 0f, 7f), V(68f, -52f, 22f), 19f, 11.5f, 1f).Rods(V(26f, -10f, 3f), V(26f, -11f, 3f), 18f, 18f, 1.25f);
            (ToyMesh m, Face f) = Molded(clay, V(196f, 140f, 90f), V(0f, -10f, 8f), body);
            m.With(ToyFinish.Metal).Torus(V(0f, 19f, clay.Front(0f, 19f)), Vector3.back, 9f, 1.2f, silver, 1f).With(ToyFinish.Gloss).Orb(V(0f, 19f, clay.Front(0f, 19f)), V(8.4f, 8.4f, 2.4f), silver, 10, 32);
            f.Stick(-49f, 18f, 9.8f, gray, silver).Stick(25f, -12f, 9.8f, gray, silver).Plate(-25f, -12f, 14f, silver, 1.8f).Cross(-25f, -12f, 21f, 7f, gray);
            f.Four(49f, 16f, 11.6f, 5.5f, green, red, blue, Rgb(250, 170, 30)).Key(-19f, 17f, 3.2f, silver, 1.4f).Key(19f, 17f, 3.2f, silver, 1.4f);
            m.With(ToyFinish.Satin).Block(V(0f, 38f, 6f), V(58f, 9f, 14f), 4f, gray);
            foreach (float side in new[] { -1f, 1f })
                m.Block(V(side * 48f, 37f, 2f), V(36f, 8f, 12f), 3.4f, gray).Block(V(side * 50f, 34f, 16f), V(24f, 15f, 18f), 6f, gray);
            return m;
        }

        private static ToyMesh Cabinet()
        {
            Color32 body = Rgb(34, 40, 92), edge = Rgb(240, 190, 50);
            ToyMesh m = New();
            Vector2[] side = { P(86f, 0f), P(86f, 150f), P(112f, 176f), P(108f, 196f), P(66f, 206f), P(50f, 316f), P(92f, 336f), P(92f, 390f), P(-86f, 390f), P(-86f, 0f) };
            foreach (float x in new[] { -74f, 74f })
                m.At(V(x, 0f, 0f), V(0f, 90f, 0f)).Board(side, 8f, 1f, (point, rim) => rim ? edge : body).At(Vector3.zero);
            m.Block(V(0f, 76f, 0f), V(142f, 150f, 166f), 1f, black).Block(V(0f, 290f, 20f), V(142f, 190f, 126f), 1f, black).Block(V(0f, 363f, -4f), V(142f, 48f, 168f), 1f, black);
            m.At(V(0f, 186f, -84f), V(-12f, 0f, 0f)).Block(Vector3.zero, V(142f, 20f, 50f), 2f, coal);
            m.With(ToyFinish.Gloss).Rod(V(-40f, 9f, -2f), V(-40f, 24f, -2f), 1.8f, 1.8f, silver, 0.3f).Orb(V(-40f, 27f, -2f), Vector3.one * 5.4f, red, 12, 20);
            for (int i = 0; i < 6; i++)
                m.Rod(V(-6f + i % 3 * 17f, 9f, i / 3 * 15f - 8f), V(-6f + i % 3 * 17f, 12.6f, i / 3 * 15f - 8f), 5.4f, 5.4f, i < 3 ? yellow : blue, 0.9f);
            // Screen leans back, and the sign over it is lit
            m.At(V(0f, 262f, -50f), V(9f, 0f, 0f)).With(ToyFinish.Satin).Block(V(0f, 0f, 6f), V(140f, 112f, 10f), 2f, coal);
            m.With(ToyFinish.Gloss).Block(Vector3.zero, V(112f, 86f, 4f), 1.8f, Rgb(40, 92, 128), glow: true).At(Vector3.zero);
            m.Block(V(0f, 363f, -90f), V(138f, 42f, 4f), 1.6f, edge, glow: true).Block(V(0f, 363f, -92.2f), V(112f, 20f, 1.6f), 0.7f, red, glow: true);
            m.With(ToyFinish.Satin).Block(V(0f, 62f, -84f), V(74f, 76f, 3f), 1.2f, coal).With(ToyFinish.Metal);
            foreach (float x in new[] { -16f, 16f })
                m.Block(V(x, 76f, -86f), V(20f, 30f, 2.4f), 1f, iron);
            foreach (float x in new[] { -16f, 16f })
                Light(m, V(x, 80f, -87.4f), V(9f, 12f, 1.6f), red);
            return m;
        }

        private static ToyMesh ArcadeStick()
        {
            ToyMesh m = New().Block(V(0f, 0f, 6f), V(260f, 138f, 34f), 7f, coal).Block(V(0f, 0f, -12f), V(246f, 124f, 4f), 1.6f, Rgb(34, 40, 92));
            Face f = new Face(m, (x, y) => -14f);
            m.With(ToyFinish.Metal).Torus(V(-74f, 0f, -14f), Vector3.back, 15f, 1.6f, silver, 1f).Rod(V(-74f, 0f, -10f), V(-74f, 0f, -52f), 4.4f, 4.4f, silver, 0.6f);
            m.With(ToyFinish.Gloss).Orb(V(-74f, 0f, -62f), Vector3.one * 17f, red, 20, 36);
            for (int i = 0; i < 8; i++)
            {
                float x = -14f + i % 4 * 33f, y = (i < 4 ? 20f : -15f) + new[] { -12f, 0f, 1f, -6f }[i % 4];
                m.With(ToyFinish.Satin).Torus(V(x, y, -14f), Vector3.back, 13.4f, 1.8f, white, 1.6f);
                f.Key(x, y, 11.6f, i < 4 ? yellow : blue, 4f);
            }
            return f.Key(84f, 54f, 5f, white).Key(102f, 54f, 5f, white).mesh;
        }

        #endregion
    }
}
