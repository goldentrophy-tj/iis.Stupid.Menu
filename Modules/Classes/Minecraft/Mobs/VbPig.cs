/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbPig.cs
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

namespace iiMenu.Modules.Classes
{
    internal static class VbPig
    {
        private const int Body = 0, Head = 1, FirstLeg = 2;

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "pig", wide = 64, tall = 32, plain = new Color32(232, 150, 146, 255),
            radius = 0.28f, height = 0.5f, side = 0.16f
        };

        private static void Build(VbMobModels.Shape m)
        {
            // Turns around its back end, so the front goes down when it digs
            m.Bone("body", 0f, 8f, -7f);
            m.Box(28, 8, new Vector3(-5f, 2f, -4f), new Vector3(10f, 16f, 8f), turn: new Vector3(90f, 0f, 0f));
            m.Bone("head", 0f, 12f, 6f, Body);
            m.Box(0, 0, new Vector3(-4f, 8f, 6f), new Vector3(8f, 8f, 8f));
            m.Box(16, 16, new Vector3(-2f, 9f, 14f), new Vector3(4f, 3f, 1f));
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? 3f : -3f, z = i < 2 ? 5f : -7f;
                m.Bone((i < 2 ? "front " : "back ") + (x > 0f ? "right leg" : "left leg"), x, 6f, z);
                m.Box(0, 16, new Vector3(x - 2f, 0f, z - 2f), new Vector3(4f, 6f, 4f));
            }
        }

        private static void Pose(VbMobModel m)
        {
            m.blend = Mathf.MoveTowards(m.blend, m.pose == VbMobPose.Dig ? 1f : 0f, m.delta * 4f);
            float root = Mathf.Sin(m.clock * 9f), calm = 1f - m.blend;
            m.Turn(Body, m.blend * 11f - m.hurt * 8f);
            m.Turn(Head, m.breathe * 3f * calm + m.blend * (44f + root * 9f) - m.hurt * 18f, Mathf.Sin(m.clock * 0.8f) * 16f * calm + Mathf.Sin(m.clock * 5f) * 9f * m.blend);
            for (int i = 0; i < 4; i++)
                m.Turn(FirstLeg + i, m.Leg(i == 1 || i == 2) + (i < 2 ? m.blend * Mathf.Max(0f, Mathf.Sin(m.clock * 6f + i * Mathf.PI)) * -28f : 0f));
        }
    }
}
