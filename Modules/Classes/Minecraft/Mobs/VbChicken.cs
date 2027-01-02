/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbChicken.cs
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
    internal static class VbChicken
    {
        private const int Body = 0, Head = 1, RightWing = 2, LeftWing = 3, RightLeg = 4, LeftLeg = 5;

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "chicken", wide = 64, tall = 32, plain = new Color32(236, 236, 236, 255),
            radius = 0.17f, height = 0.47f, side = 0.1f
        };

        private static void Build(VbMobModels.Shape m)
        {
            m.Bone("body", 0f, 8f, 0f);
            m.Box(0, 9, new Vector3(-3f, 4f, -3f), new Vector3(6f, 8f, 6f), turn: new Vector3(90f, 0f, 0f));
            m.Bone("head", 0f, 9f, 4f, Body);
            m.Box(0, 0, new Vector3(-2f, 9f, 3f), new Vector3(4f, 6f, 3f));
            m.Box(14, 0, new Vector3(-2f, 11f, 6f), new Vector3(4f, 2f, 2f));
            m.Box(14, 4, new Vector3(-1f, 9f, 5f), new Vector3(2f, 2f, 2f));
            m.Bone("right wing", 3f, 11f, 0f, Body);
            m.Box(24, 13, new Vector3(3f, 7f, -3f), new Vector3(1f, 4f, 6f));
            m.Bone("left wing", -3f, 11f, 0f, Body);
            m.Box(24, 13, new Vector3(-4f, 7f, -3f), new Vector3(1f, 4f, 6f));
            // Only the back of this box is a leg and only its floor is a foot, the rest of the skin is clear
            m.Bone("right leg", 1.5f, 5f, -1f);
            m.Box(26, 0, new Vector3(0f, 0f, -1f), new Vector3(3f, 5f, 3f), inside: true);
            m.Bone("left leg", -1.5f, 5f, -1f);
            m.Box(26, 0, new Vector3(-3f, 0f, -1f), new Vector3(3f, 5f, 3f), inside: true);
        }

        private static void Pose(VbMobModel m)
        {
            m.blend = Mathf.MoveTowards(m.blend, Mathf.Abs(m.rise) > 0.8f || m.hurt > 0f ? 1f : 0f, m.delta * 6f);
            float flap = m.blend * (Mathf.Sin(m.clock * 26f) * 0.5f + 0.5f) * 105f + m.breathe + 1f, peck = Mathf.Max(0f, Mathf.Sin(m.clock * 0.9f) - 0.8f) * 5f * (1f - m.pace);
            m.Turn(Body, -m.blend * 6f);
            m.Turn(Head, peck * (26f + Mathf.Sin(m.clock * 15f) * 14f) + Mathf.Sin(m.stride * 10.6f) * 5f * m.pace, Mathf.Sin(m.clock * 0.6f) * 22f * (1f - m.pace));
            m.Turn(RightWing, 0f, 0f, flap);
            m.Turn(LeftWing, 0f, 0f, -flap);
            m.Turn(RightLeg, m.Leg(false));
            m.Turn(LeftLeg, m.Leg(true));
        }
    }
}
