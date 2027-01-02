/*
 * ii's Stupid Menu  Modules/Classes/Minigames/Modes/MiniTower.cs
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
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames.Modes
{
    /// <summary>How you get to a step of a tower from the one before.</summary>
    public enum MiniLink : byte { Jump, Post, Brace }

    public struct MiniStep
    {
        /// <summary>The middle of the ground of it.</summary>
        public Vector3 at;
        public MiniLink link;
    }

    /// <summary>The colors of a part of a tower.</summary>
    public struct MiniLook
    {
        public Color32 main, second, trim, glow;
        public MiniShape shape;

        public MiniLook(Color32 main, Color32 second, Color32 trim, Color32 glow, MiniShape shape)
        {
            this.main = main;
            this.second = second;
            this.trim = trim;
            this.glow = glow;
            this.shape = shape;
        }
    }

    /// <summary>A pillar with ways up that wind around it, for Only Up and Lava Rising.</summary>
    public sealed class MiniTower
    {
        // How much a way goes up for every meter around. It keeps the ways and the turns of one way apart.
        private const float Slope = 0.28f;

        public readonly List<List<MiniStep>> ways = new List<List<MiniStep>>();
        public readonly float top, topRadius;

        private readonly MiniArena arena;
        private readonly System.Random random;
        private readonly MiniLook[] looks;
        private readonly float radius;
        private readonly bool nets;

        // Where the way is now
        private List<MiniStep> way;
        private Vector3 at;
        private float half;

        public MiniTower(MiniArena arena, System.Random random, int count, float radius, float top, bool nets, MiniLook[] looks)
        {
            this.arena = arena;
            this.random = random;
            this.radius = radius;
            this.top = top;
            this.nets = nets;
            this.looks = looks;
            topRadius = radius - 2.2f;
            float ground = radius + 11f;
            arena.reach = ground;
            arena.height = top + 8f;
            arena.look = Vector3.up * top * 0.4f;

            arena.Round(Vector3.down * 0.5f, ground * 2f, 1f, looks[0].second);
            arena.Round(Vector3.up * 0.02f, radius * 2f + 5f, 0.04f, looks[0].main, MiniShape.Round, true);
            for (int i = 0; i < 24; i++)
            {
                float angle = i * Mathf.PI / 12f;
                arena.Box(Around(angle, ground - 0.3f, 0.6f), new Vector3(ground * 0.265f, 1.2f, 0.5f), i % 2 == 0 ? looks[0].main : looks[0].trim, angle * Mathf.Rad2Deg);
            }
            for (float y = 0f; y < top - 0.8f; y += 4f)
            {
                float high = Mathf.Min(4f, top - 0.8f - y);
                MiniLook look = LookAt(y + high * 0.5f);
                arena.Round(Vector3.up * (y + high * 0.5f), topRadius * 1.1f, high, (int)(y / 4f) % 2 == 0 ? look.second : look.main, look.shape == MiniShape.Hex ? MiniShape.Hex : MiniShape.Round);
                arena.Round(Vector3.up * (y + 0.15f), topRadius * 1.1f + 0.3f, 0.3f, look.trim, look.shape == MiniShape.Hex ? MiniShape.Hex : MiniShape.Round, true);
            }
            for (int i = 0; i < count; i++)
                Way(i * Mathf.PI * 2f / count);
            MiniLook last = looks[looks.Length - 1];
            arena.Round(Vector3.up * (top - 0.4f), topRadius * 2f, 0.8f, last.main);
            arena.Round(Vector3.up * (top - 0.55f), topRadius * 2f + 0.3f, 0.3f, last.trim, MiniShape.Round, true, true);

            for (float y = 5f; y < top; y += 3f)
            {
                MiniLook look = LookAt(y);
                float size = Roll(0.6f, 1.8f);
                arena.Round(Around(Roll(0f, 6.28f), radius + Roll(7f, 11f), y), size, size * Roll(0.4f, 1.2f), random.Next(2) == 0 ? look.main : look.glow, look.shape == MiniShape.Box ? MiniShape.Hex : look.shape, true);
            }
        }

        private float Roll(float from, float to) => from + (float)random.NextDouble() * (to - from);
        private MiniLook LookAt(float y) => looks[Mathf.Clamp((int)(y / top * looks.Length), 0, looks.Length - 1)];
        private static Vector3 Around(float angle, float away, float y) => new Vector3(Mathf.Sin(angle) * away, y, Mathf.Cos(angle) * away);

        private void Way(float start)
        {
            way = new List<MiniStep>();
            ways.Add(way);
            at = Around(start, radius, 0.6f);
            half = 1.3f;
            Pad(at, start * Mathf.Rad2Deg, half * 2f, 2.4f, MiniShape.Box);
            Add(at, MiniLink.Jump);

            float gone = 0f, rest = 0f, angle = start;
            int climbs = 0;
            while (top - at.y > 1.05f)
            {
                // No climbs fit in the last part, so the jumps have to keep up
                float y = at.y + Mathf.Min(top - at.y > 6.5f ? Roll(0.4f, 0.9f) : Roll(0.7f, 1.05f), top - at.y - 0.4f);
                if (top - y > 5.5f && at.y < 0.6f + gone * Slope - 1.2f)
                {
                    if (climbs++ % 2 == 0)
                        Post(y);
                    else
                        Brace(y);
                }
                else if (y > rest + 12f && top - y > 4f)
                {
                    rest = y;
                    float turn = Next(1.7f, radius + 0.4f, y);
                    Pad(at, turn * Mathf.Rad2Deg, 3.4f, 3.2f, MiniShape.Box);
                    Lamp(at, turn);
                    if (nets)
                        Net(turn, y);
                }
                else
                {
                    int kind = random.Next(5);
                    float turn;
                    if (kind == 0)
                    {
                        turn = Next(0.25f, radius, y);
                        Hanging(at, turn, 0.5f, 3f);
                    }
                    else if (kind == 1)
                    {
                        turn = Next(1.5f, radius, y);
                        Hanging(at, turn, 3f, 0.55f);
                    }
                    else
                    {
                        float size = Roll(1.5f, 2.2f);
                        turn = Next(size * 0.5f, radius + Roll(-0.4f, 0.4f), y);
                        Pad(at, turn * Mathf.Rad2Deg, size, Roll(1.5f, 2.2f), LookAt(y).shape);
                        if (random.Next(4) == 0)
                            arena.Round(at + Around(turn, 0.6f, 0.12f), 0.3f, 0.24f, LookAt(y).glow, MiniShape.Hex, true, true);
                    }
                }
                float now = Mathf.Atan2(at.x, at.z);
                gone += Mathf.Repeat(now - angle, Mathf.PI * 2f) * radius;
                angle = now;
            }
            Add(Around(angle, topRadius - 0.7f, top), MiniLink.Jump);
        }

        private void Add(Vector3 step, MiniLink link) => way.Add(new MiniStep { at = step, link = link });

        /// <summary>Jumps on to the next place, and gives its angle.</summary>
        private float Next(float nextHalf, float away, float y)
        {
            float far = half + nextHalf + Roll(0.7f, 1.5f);
            float angle = Mathf.Atan2(at.x, at.z) + 2f * Mathf.Asin(far * 0.5f / radius);
            at = Around(angle, away, y);
            half = nextHalf;
            Add(at, MiniLink.Jump);
            return angle;
        }

        private void Pad(Vector3 ground, float yaw, float along, float deep, MiniShape shape)
        {
            MiniLook look = LookAt(ground.y);
            if (shape == MiniShape.Box)
            {
                arena.Box(ground + Vector3.down * 0.15f, new Vector3(along, 0.3f, deep), look.main, yaw);
                arena.Box(ground + Vector3.down * 0.4f, new Vector3(along - 0.3f, 0.2f, deep - 0.3f), look.trim, yaw);
                return;
            }
            arena.Round(ground + Vector3.down * 0.15f, along, 0.3f, look.main, shape);
            arena.Round(ground + Vector3.down * 0.4f, along - 0.4f, 0.2f, look.trim, shape);
        }

        private void Hanging(Vector3 ground, float angle, float along, float deep)
        {
            MiniLook look = LookAt(ground.y);
            arena.Box(ground + Vector3.down * 0.175f, new Vector3(along, 0.35f, deep), look.second, angle * Mathf.Rad2Deg);
            Vector3 reach = along > deep ? Around(angle + Mathf.PI * 0.5f, along * 0.5f - 0.2f, 0f) : Around(angle, deep * 0.5f - 0.2f, 0f);
            for (int i = -1; i < 2; i += 2)
                arena.Box(ground + reach * i + Vector3.up * 1.6f, new Vector3(0.06f, 3.2f, 0.06f), look.trim, 0f, true);
        }

        private void Lamp(Vector3 ground, float angle)
        {
            MiniLook look = LookAt(ground.y);
            Vector3 foot = ground + Around(angle, 1.3f, 0f);
            arena.Box(foot + Vector3.up * 1.1f, new Vector3(0.12f, 2.2f, 0.12f), look.trim, 0f, true);
            arena.Round(foot + Vector3.up * 2.35f, 0.5f, 0.45f, look.glow, MiniShape.Hex, true, true);
            arena.Box(ground + Vector3.up * 0.02f, new Vector3(1.6f, 0.04f, 1.6f), look.second, angle * Mathf.Rad2Deg, true);
        }

        private void Net(float angle, float y)
        {
            MiniLook look = LookAt(y);
            for (int i = -1; i < 2; i++)
            {
                float turn = angle + i * 0.69f;
                arena.Box(Around(turn, radius + 4.8f, y - 0.1f), new Vector3(7.6f, 0.12f, 3.8f), look.trim, turn * Mathf.Rad2Deg);
                for (int n = -2; n < 3; n++)
                    arena.Box(Around(turn, radius + 4.8f, y - 0.03f) + Around(turn + Mathf.PI * 0.5f, n * 1.8f, 0f), new Vector3(0.1f, 0.06f, 3.8f), look.second, turn * Mathf.Rad2Deg, true);
            }
        }

        // A thin post you climb by holding both sides
        private void Post(float y)
        {
            float turn = Next(1.1f, radius, y), up = Mathf.Min(Roll(2.8f, 3.8f), top - y - 1.5f), yaw = turn * Mathf.Rad2Deg;
            MiniLook look = LookAt(y);
            Pad(at, yaw, 2.2f, 2f, MiniShape.Box);
            Vector3 along = Around(turn + Mathf.PI * 0.5f, 1f, 0f);
            arena.Box(at + along * 0.8f + Vector3.up * (up + 0.3f) * 0.5f, new Vector3(0.38f, up + 0.3f, 0.38f), look.second, yaw);
            for (float ring = 0.5f; ring < up; ring += 0.8f)
                arena.Box(at + along * 0.8f + Vector3.up * ring, new Vector3(0.44f, 0.12f, 0.44f), look.glow, yaw, true);
            Above(along * 2.4f + Vector3.up * up, yaw, 2f, MiniLink.Post);
        }

        // Two walls you push against to get up between them
        private void Brace(float y)
        {
            float turn = Next(0.9f, radius, y), up = Mathf.Min(Roll(3f, 4f), top - y - 1.5f), yaw = turn * Mathf.Rad2Deg;
            MiniLook look = LookAt(y);
            Vector3 along = Around(turn + Mathf.PI * 0.5f, 1f, 0f), side = Around(turn, 1f, 0f);
            Pad(at + along * 0.95f, yaw, 3.7f, 2f, MiniShape.Box);
            for (int i = -1; i < 2; i += 2)
            {
                arena.Box(at + along * 1.85f + side * i * 0.7f + Vector3.up * up * 0.5f, new Vector3(1.8f, up, 0.4f), look.main, yaw);
                for (float line = 0.6f; line < up; line += 0.9f)
                    arena.Box(at + along * 1.85f + side * i * 0.7f + Vector3.up * line, new Vector3(1.84f, 0.12f, 0.44f), look.glow, yaw, true);
            }
            Above(along * 3.85f + Vector3.up * up, yaw, 2f, MiniLink.Brace);
        }

        private void Above(Vector3 move, float yaw, float along, MiniLink link)
        {
            at += move;
            half = along * 0.5f;
            Pad(at, yaw, along, 2.2f, MiniShape.Box);
            Add(at, link);
        }

        /// <summary>Where a bot is on its way from one place to another, part 0 to 1.</summary>
        public static Vector3 Hop(Vector3 from, Vector3 to, float part, float high) => Vector3.Lerp(from, to, part) + Vector3.up * (high * 4f * part * (1f - part));
    }
}
