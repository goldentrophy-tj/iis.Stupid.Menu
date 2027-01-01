/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbCow.cs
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
    internal static class VbCow
    {
        private const int Body = 0, Head = 1, FirstLeg = 2;

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "cow", wide = 64, tall = 32, plain = new Color32(68, 52, 38, 255),
            radius = 0.3f, height = 0.78f, side = 0.19f
        };

        private static void Build(VbMobModels.Shape m)
        {
            // Turns around its back end, so the front goes down when it grazes
            m.Bone("body", 0f, 12f, -7f);
            m.Box(18, 4, new Vector3(-6f, 8f, -6f), new Vector3(12f, 18f, 10f), turn: new Vector3(90f, 0f, 0f));
            m.Box(52, 0, new Vector3(-2f, 8.5f, -7.5f), new Vector3(4f, 6f, 1f), turn: new Vector3(90f, 0f, 0f));
            m.Bone("head", 0f, 20f, 8f, Body);
            m.Box(0, 0, new Vector3(-4f, 16f, 8f), new Vector3(8f, 8f, 6f));
            m.Box(22, 0, new Vector3(4f, 22f, 11f), new Vector3(1f, 3f, 1f));
            m.Box(22, 0, new Vector3(-5f, 22f, 11f), new Vector3(1f, 3f, 1f));
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? 4f : -4f, z = i < 2 ? 6f : -7f;
                m.Bone((i < 2 ? "front " : "back ") + (x > 0f ? "right leg" : "left leg"), x, 12f, z);
                m.Box(0, 16, new Vector3(x - 2f, 0f, z - 2f), new Vector3(4f, 12f, 4f));
            }
        }

        private static void Pose(VbMobModel m)
        {
            m.blend = Mathf.MoveTowards(m.blend, m.pose == VbMobPose.Feed ? 1f : 0f, m.delta * 2.5f);
            float down = VbMobModel.Ease(m.blend), calm = 1f - down;
            m.Turn(Body, down * 7f - m.hurt * 6f);
            m.Shift(Head, 0f, down * -8f * VbMobModels.Pixel, down * 4f * VbMobModels.Pixel);
            m.Turn(Head, m.breathe * 2.5f * calm + down * (42f + Mathf.Sin(m.clock * 9f) * 6f) - m.hurt * 16f, Mathf.Sin(m.clock * 0.6f) * 16f * calm + Mathf.Sin(m.clock * 2f) * 7f * down);
            for (int i = 0; i < 4; i++)
                m.Turn(FirstLeg + i, m.Leg(i == 1 || i == 2));
        }
    }
}
