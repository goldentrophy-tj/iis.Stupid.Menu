/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbGhast.cs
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

using iiMenu.Modules.Classes.Minecraft.Play;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Mobs
{
    internal static class VbGhast
    {
        private const int Legs = 1;
        private static readonly int[] longs = { 9, 12, 8, 13, 10, 14, 8, 11, 13 };

        private static VbMobLook Made(string skin) => new VbMobLook
        {
            build = Build, pose = Pose, skin = skin, wide = 64, tall = 32, plain = new Color32(240, 240, 240, 255),
            radius = 1f, height = 2.1f, size = 4.5f
        };

        internal static readonly VbMobLook Look = Made("ghast");
        static VbGhast() => Look.other = Made("ghast_shooting");

        private static void Build(VbMobModels.Shape m)
        {
            m.Bone("body", 0f, 0f, 0f);
            m.Box(0, 0, new Vector3(-8f, -1f, -8f), new Vector3(16f, 16f, 16f));
            for (int i = 0; i < longs.Length; i++)
            {
                float x = ((i % 3 - i / 3 % 2 * 0.5f + 0.25f) - 1f) * 5f, z = (i / 3 - 1f) * 5f;
                m.Bone("leg " + i, x, 0f, z, 0);
                m.Box(0, 0, new Vector3(x - 1f, -longs[i], z - 1f), new Vector3(2f, longs[i], 2f));
            }
        }

        private static void Pose(VbMobModel m)
        {
            m.Wear(m.pose == VbMobPose.Windup || m.pose == VbMobPose.Strike);
            m.Shift(0, 0f, m.breathe * 0.04f);
            for (int i = 0; i < longs.Length; i++)
                m.Turn(Legs + i, (0.2f * Mathf.Sin(m.clock * 2f + i) + 0.4f) * Mathf.Rad2Deg * 0.7f);
        }
    }

    public sealed partial class VbMob
    {
        private void TickGhast(float seconds)
        {
            bool sees = hunting && VbMobs.Now < seenAt + 0.7f;
            if (Pose != VbMobPose.Calm)
            {
                Face(target.head - Position, 15f);
                if (!sees)
                    SetPose(VbMobPose.Calm);
                else if (Pose == VbMobPose.Windup && PoseTime > 0.8f)
                {
                    SetPose(VbMobPose.Strike);
                    Throw(false);
                }
                else if (Pose == VbMobPose.Strike && PoseTime > 0.5f)
                {
                    SetPose(VbMobPose.Calm);
                    nextAct = VbMobs.Now + 2.5f;
                }
                return;
            }
            if (sees && VbMobs.Now > nextAct)
            {
                SetPose(VbMobPose.Windup);
                return;
            }
            if (VbMobs.Now >= until || (goal - Position).sqrMagnitude < 1f)
            {
                until = VbMobs.Now + VbMobs.Roll(3f, 7f);
                goal = Position;
                for (int i = 0; i < 8 && goal == Position; i++)
                {
                    Vector3 to = (hunting ? target.head : home) + new Vector3(VbMobs.Roll(-9f, 9f), VbMobs.Roll(-2f, 5f), VbMobs.Roll(-9f, 9f));
                    if (Room(to) && VbMobs.Sees(Center, to + Vector3.up))
                        goal = to;
                }
            }
            Fly(goal, Sort.speed, 1.5f, seconds);
            if (hunting)
                Face(target.head - Position, 15f);
        }

        /// <summary>If a ghast fits there with its feet at this place.</summary>
        internal static bool Room(Vector3 feet)
        {
            for (int i = 0; i < 27; i++)
                if (VbWorld.Get(VbWorld.CellAt(feet + new Vector3(i % 3 - 1, i / 9 * 1.1f, i / 3 % 3 - 1))) != 0)
                    return false;
            return true;
        }
    }
}
