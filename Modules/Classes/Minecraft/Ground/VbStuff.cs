/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Ground/VbStuff.cs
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

using iiMenu.Modules.Classes.Minecraft.Blocks;
using System;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Ground
{
    /// <summary>What a surface of the map is made of.</summary>
    public enum VbStuff : byte { Stone, Grass, Dirt, Sand, Dark, Trunk, Planks, Leaves, Metal, Crystal, Cloth, Brick, Snow, Window }

    /// <summary>Turns the game's surfaces into blocks. The same place gives the same block on every PC.</summary>
    public static class VbStuffs
    {
        // First match wins. The game's own surface names come first because they are the most exact
        private static readonly (VbStuff stuff, string[] words)[] surfaces =
        {
            (VbStuff.Snow, new[] { "winter", "snowman", "snowball" }),
            (VbStuff.Leaves, new[] { "leaf", "christmastree", "plantcrunch", "vine", "branches", "bush", "treetopper" }),
            (VbStuff.Trunk, new[] { "bark", "cactus" }),
            (VbStuff.Crystal, new[] { "crystal", "crystall", "ice", "mirror", "shinyrocks", "jar" }),
            (VbStuff.Window, new[] { "window" }),
            (VbStuff.Brick, new[] { "concrete", "mallfloor" }),
            (VbStuff.Dark, new[] { "planetrock", "lavarock" }),
            (VbStuff.Sand, new[] { "beachsand", "cloudfloor" }),
            (VbStuff.Grass, new[] { "metrograss", "hill", "pitgroundfall" }),
            (VbStuff.Dirt, new[] { "pitground" }),
            (VbStuff.Stone, new[] { "rockwall", "canyon", "minewall", "tombstone", "drumgiant" }),
            (VbStuff.Planks, new[] { "log", "table", "wood", "crate", "carttexture", "panel", "lumber", "shelf", "stool", "hut", "crane", "walljump", "pivotplatform", "platform", "piano", "pier" }),
            (VbStuff.Metal, new[] { "metal", "bronze", "rusty", "cauldron", "couldron", "gear", "fence", "tracks", "supports", "heater", "pipes", "escalator", "trashcan", "tv", "coin", "dryer", "quiet_metal" }),
            (VbStuff.Cloth, new[] { "pillow", "rug", "carpet", "beanbag", "couch", "tent", "haybale", "stocking", "umbrella", "web", "tire", "bounc", "giftbox", "neon", "ornament", "plastic", "candycane", "hatlas", "shinyatlas" })
        };

        // For surfaces the game gives no name: the object, its parents and its material
        private static readonly (VbStuff stuff, string[] words)[] names =
        {
            (VbStuff.Leaves, new[] { "leaf", "leaves", "foliage", "bush", "fern", "ivy", "shrub", "flower", "seaweed", "kelp", "canopy", "pcone" }),
            (VbStuff.Crystal, new[] { "crystal", "icicle", "_ice", "iceblock", "gemstone" }),
            (VbStuff.Window, new[] { "glass", "window" }),
            (VbStuff.Trunk, new[] { "trunk", "trnk", "bark", "stump", "treeroot", "smalltree", "treebranch", "_log", "log_", "cactus" }),
            (VbStuff.Planks, new[] { "wood", "plank", "crate", "barrel", "table", "bench", "fence", "shelf", "cabin", "log", "pier", "bridge", "deck", "ladder", "door", "desk", "chair", "hut", "roof", "treehouse", "boat", "sign" }),
            (VbStuff.Metal, new[] { "metal", "steel", "iron", "pipe", "rail", "cart", "vent", "elevator", "train", "machine", "lamp", "light", "pole", "duct", "beam", "girder", "container", "car_", "vehicle", "satellite", "ship" }),
            (VbStuff.Cloth, new[] { "pillow", "rug", "carpet", "couch", "tent", "cloth", "curtain", "cushion", "sofa", "gift", "ornament", "hay", "balloon", "rope", "mat_" }),
            (VbStuff.Snow, new[] { "snow" }),
            (VbStuff.Sand, new[] { "sand", "beach", "cloud", "dune" }),
            (VbStuff.Dark, new[] { "lava", "basalt", "volcan", "meteor", "planet", "asteroid" }),
            (VbStuff.Grass, new[] { "grass", "lawn", "moss", "meadow" }),
            (VbStuff.Dirt, new[] { "dirt", "mud", "soil", "ground", "terrain", "earth", "path" }),
            (VbStuff.Brick, new[] { "brick", "concrete", "city", "building", "tile", "sidewalk", "street", "road", "mall", "basement", "arcade", "tunnel", "floor", "wall_", "stairs" }),
            (VbStuff.Stone, new[] { "rock", "stone", "cliff", "cave", "boulder", "canyon", "mountain", "wall", "gravel" })
        };

        /// <summary>The surface is the game's name for it, empty for its default. The names go from the object up to its parents.</summary>
        public static VbStuff Of(string surface, params string[] objects)
        {
            if (!string.IsNullOrEmpty(surface) && surface != "default" && Find(surfaces, surface, out VbStuff stuff))
                return stuff;
            foreach (string name in objects)
                if (!string.IsNullOrEmpty(name) && Find(names, name, out stuff))
                    return stuff;
            return VbStuff.Stone;
        }

        private static bool Find((VbStuff stuff, string[] words)[] table, string name, out VbStuff stuff)
        {
            foreach ((VbStuff kind, string[] words) in table)
                foreach (string word in words)
                    if (name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        stuff = kind;
                        return true;
                    }
            stuff = VbStuff.Stone;
            return false;
        }

        /// <summary>The block at a cell of the map, from what its nearest surface is made of and how far that is in meters.</summary>
        public static byte Block(VbStuff stuff, float deep, Vector3Int cell)
        {
            uint luck = Hash(cell);
            switch (stuff)
            {
                case VbStuff.Trunk:
                    return VbData.Heartwood;
                case VbStuff.Leaves:
                    return VbData.Fronds;
                case VbStuff.Crystal when deep < 0.25f:
                case VbStuff.Window when deep < 0.25f:
                    return VbData.Glass;
                case VbStuff.Planks when deep < 2f:
                    return VbData.Planks;
                case VbStuff.Cloth when deep < 2f:
                    return VbData.Thatch;
                case VbStuff.Metal when deep < 2f:
                    return VbData.IronVein;
                case VbStuff.Brick when deep < 1.5f:
                    return VbData.Brick;
                case VbStuff.Sand when deep < 2.2f:
                    return Soil(cell, VbData.Silt);
                // What touches the surface is 0 deep. VbPit puts the grass below it
                case VbStuff.Snow when deep < 0.25f:
                    return VbData.Snow;
                case VbStuff.Grass when deep < 0.5f:
                    return VbData.MossLoam;
                case VbStuff.Grass when deep < 1.6f + luck % 3 * 0.3f:
                case VbStuff.Snow when deep < 1.6f + luck % 3 * 0.3f:
                case VbStuff.Dirt when deep < 1.6f + luck % 3 * 0.3f:
                    return Soil(cell, VbData.Loam);
                case VbStuff.Stone when deep < 0.5f:
                    return VbData.Rubble;
            }
            return Rock(deep, cell, stuff == VbStuff.Dark);
        }

        /// <summary>If the map can be made of this block here at all, whatever its surface is.</summary>
        public static bool Can(Vector3Int cell, byte block)
        {
            for (int stuff = 0; stuff <= (int)VbStuff.Snow; stuff++)
                for (float deep = 0f; deep <= 16f; deep += 0.5f)
                    if (Block((VbStuff)stuff, deep, cell) == block)
                        return true;
            return false;
        }

        /// <summary>Patches of clay, like those in Minecraft's sand and dirt.</summary>
        private static byte Soil(Vector3Int cell, byte usual) => Hash(new Vector3Int(Mathf.FloorToInt(cell.x / 4f), Mathf.FloorToInt(cell.y / 2f), Mathf.FloorToInt(cell.z / 4f))) % 100 < 5 && Hash(cell) % 100 < 85 ? VbData.Clay : usual;

        private static byte Rock(float deep, Vector3Int cell, bool dark)
        {
            bool slate = dark || deep >= 8f;
            byte ore = VbOres.At(cell, deep, slate);
            return ore != 0 ? ore : slate ? VbData.Basalt : VbData.Shale;
        }

        private static uint Hash(Vector3Int cell)
        {
            unchecked
            {
                uint hash = (uint)cell.x * 374761393u + (uint)cell.y * 668265263u + (uint)cell.z * 2147483647u;
                hash = (hash ^ hash >> 13) * 1274126177u;
                hash = (hash ^ hash >> 16) * 2246822519u;
                return hash ^ hash >> 15;
            }
        }
    }
}
