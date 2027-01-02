/*
 * ii's Stupid Menu  Modules/Classes/Minigames/MiniArena.cs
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
using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minigames
{
    public enum MiniShape : byte { Box, Hex, Round }

    /// <summary>What a block is made of. Plain is flat colored, and Hidden is only solid, for where a model stands.</summary>
    public enum MiniStuff : byte { Plain, Hidden, Plaster, Paper, Planks, Wood, Grass, Dirt, Stone, Rock, Concrete, Fabric, Metal, Hazard }

    /// <summary>A model to look at. The same key is the same mesh. Its front is at -Z.</summary>
    public struct MiniModel
    {
        public string key;
        public System.Func<ToyMesh> make;
        public Vector3 at;
        public float yaw;
    }

    /// <summary>One solid piece of an arena. size.x is the width across for Hex and Round.</summary>
    public struct MiniBlock
    {
        public Vector3 center, size;
        public float yaw;
        public Color32 color;
        public MiniShape shape;
        /// <summary>Only to look at.</summary>
        public bool ghost;
        public bool glow;
        public MiniStuff stuff;
        /// <summary>How round its edges are.</summary>
        public float edge;

        public float Top => center.y + size.y * 0.5f;

        /// <summary>A point seen from the block, without its turn.</summary>
        public Vector3 Local(Vector3 point)
        {
            Vector3 way = point - center;
            if (yaw == 0f)
                return way;
            float angle = yaw * Mathf.Deg2Rad, sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
            return new Vector3(way.x * cos - way.z * sin, way.y, way.x * sin + way.z * cos);
        }

        public bool Over(Vector3 point, float margin = 0f)
        {
            Vector3 local = Local(point);
            if (shape == MiniShape.Box)
                return Mathf.Abs(local.x) <= size.x * 0.5f + margin && Mathf.Abs(local.z) <= size.z * 0.5f + margin;
            float reach = size.x * 0.5f + margin;
            return local.x * local.x + local.z * local.z <= reach * reach;
        }

        /// <summary>Hex and Round count as their box here.</summary>
        public bool Crosses(Vector3 from, Vector3 to, float margin = 0f)
        {
            Vector3 a = Local(from), way = Local(to) - a, half = (shape == MiniShape.Box ? size : new Vector3(size.x, size.y, size.x)) * 0.5f + Vector3.one * margin;
            float enter = 0f, leave = 1f;
            for (int axis = 0; axis < 3; axis++)
            {
                if (Mathf.Abs(way[axis]) < 1e-6f)
                {
                    if (Mathf.Abs(a[axis]) > half[axis])
                        return false;
                    continue;
                }
                float one = (-half[axis] - a[axis]) / way[axis], two = (half[axis] - a[axis]) / way[axis];
                enter = Mathf.Max(enter, Mathf.Min(one, two));
                leave = Mathf.Min(leave, Mathf.Max(one, two));
            }
            return enter <= leave;
        }
    }

    public struct MiniPickup
    {
        public Vector3 at;
        /// <summary>A weapon of MiniArms, or 0 when it heals or shields.</summary>
        public byte weapon;
        public byte health, shield;
    }

    /// <summary>Where a round is played, as plain numbers. Everyone builds the same one from the same seed, so it is never sent.</summary>
    public sealed class MiniArena
    {
        /// <summary>Joined into one mesh, never changes.</summary>
        public readonly List<MiniBlock> blocks = new List<MiniBlock>();
        /// <summary>Can change color or vanish, see MiniMode.Tile.</summary>
        public readonly List<MiniBlock> tiles = new List<MiniBlock>();
        public readonly List<MiniModel> models = new List<MiniModel>();
        /// <summary>Where a lamp makes the walls around it brighter, and how far.</summary>
        public readonly List<(Vector3 at, float far)> lamps = new List<(Vector3, float)>();
        private MiniStuff stuff;
        private float edge;
        public readonly List<MiniPickup> pickups = new List<MiniPickup>();
        /// <summary>Points on the ground.</summary>
        public readonly List<Vector3> spawns = new List<Vector3>();
        /// <summary>Points on the ground the bots walk between.</summary>
        public readonly List<Vector3> spots = new List<Vector3>();
        /// <summary>The middle of the ground of the place the ones who are out watch from.</summary>
        public Vector3 stand;
        /// <summary>Below this you fell off.</summary>
        public float floor = -12f;
        /// <summary>How far from the middle the arena goes.</summary>
        public float reach = 30f;
        public float height = 12f;
        public Vector3 look;

        /// <summary>What the next blocks are made of.</summary>
        public MiniArena Of(MiniStuff stuff, float edge = 0f)
        {
            this.stuff = stuff;
            this.edge = edge;
            return this;
        }

        public MiniArena Model(string key, System.Func<ToyMesh> make, Vector3 at, float yaw = 0f)
        {
            models.Add(new MiniModel { key = key, make = make, at = at, yaw = yaw });
            return this;
        }

        public MiniArena Box(Vector3 center, Vector3 size, Color32 color, float yaw = 0f, bool ghost = false, bool glow = false)
        {
            blocks.Add(new MiniBlock { center = center, size = size, color = color, yaw = yaw, ghost = ghost, glow = glow, stuff = stuff, edge = edge });
            return this;
        }

        public MiniArena Round(Vector3 center, float width, float height, Color32 color, MiniShape shape = MiniShape.Round, bool ghost = false, bool glow = false)
        {
            blocks.Add(new MiniBlock { center = center, size = new Vector3(width, height, width), color = color, shape = shape, ghost = ghost, glow = glow, stuff = stuff, edge = edge });
            return this;
        }

        public int Tile(Vector3 center, Vector3 size, Color32 color, MiniShape shape = MiniShape.Box, float yaw = 0f, bool glow = false, bool ghost = false)
        {
            tiles.Add(new MiniBlock { center = center, size = size, color = color, shape = shape, yaw = yaw, glow = glow, ghost = ghost });
            return tiles.Count - 1;
        }

        /// <summary>A platform with a railing to watch from. Its floor is at the height of at.</summary>
        public MiniArena Stand(Vector3 at, float width = 8f, float depth = 4f)
        {
            Color32 floorColor = new Color32(70, 76, 90, 255), rail = new Color32(150, 158, 175, 255);
            stand = at;
            Box(at + Vector3.down * 0.25f, new Vector3(width, 0.5f, depth), floorColor);
            Box(at + new Vector3(0f, 0.2f, depth * 0.5f), new Vector3(width, 0.4f, 0.15f), rail);
            Box(at + new Vector3(0f, 0.2f, -depth * 0.5f), new Vector3(width, 0.4f, 0.15f), rail);
            Box(at + new Vector3(width * 0.5f, 0.2f, 0f), new Vector3(0.15f, 0.4f, depth), rail);
            Box(at + new Vector3(-width * 0.5f, 0.2f, 0f), new Vector3(0.15f, 0.4f, depth), rail);
            return this;
        }

        /// <summary>Puts spawns evenly on a circle, on whatever ground is there.</summary>
        public void Ring(int count, float radius, float y, float turn = 0f)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = turn + i * Mathf.PI * 2f / count;
                Vector3 at = new Vector3(Mathf.Sin(angle) * radius, y, Mathf.Cos(angle) * radius);
                spawns.Add(Ground(at + Vector3.up * 3f, out float ground) ? new Vector3(at.x, ground, at.z) : at);
            }
        }

        /// <summary>The highest solid ground at or below a point.</summary>
        public bool Ground(Vector3 point, out float y)
        {
            y = float.MinValue;
            foreach (MiniBlock block in blocks)
                if (!block.ghost && block.Top <= point.y && block.Top > y && block.Over(point))
                    y = block.Top;
            foreach (MiniBlock block in tiles)
                if (!block.ghost && block.Top <= point.y && block.Top > y && block.Over(point))
                    y = block.Top;
            return y > float.MinValue;
        }

        public bool Clear(Vector3 from, Vector3 to, float margin = 0f)
        {
            foreach (MiniBlock block in blocks)
                if (!block.ghost && block.Crosses(from, to, margin))
                    return false;
            return true;
        }
    }
}
