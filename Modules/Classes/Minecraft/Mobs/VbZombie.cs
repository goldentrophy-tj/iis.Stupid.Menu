/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbZombie.cs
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
    internal static class VbZombie
    {
        private const int Body = 0, Head = 1, RightArm = 2, LeftArm = 3, RightLeg = 4, LeftLeg = 5;

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "zombie", wide = 64, tall = 64, plain = new Color32(78, 122, 62, 255),
            radius = 0.25f, height = 1f, side = 0.25f
        };

        private static void Build(VbMobModels.Shape m)
        {
            m.Bone("body", 0f, 12f, 0f);
            m.Box(16, 16, new Vector3(-4f, 12f, -2f), new Vector3(8f, 12f, 4f));
            m.Bone("head", 0f, 24f, 0f, Body);
            m.Box(0, 0, new Vector3(-4f, 24f, -4f), new Vector3(8f, 8f, 8f));
            m.Box(32, 0, new Vector3(-4f, 24f, -4f), new Vector3(8f, 8f, 8f), 0.5f);
            // Shaded for arms that are held out in front
            Vector3 held = new Vector3(-90f, 0f, 0f);
            m.Bone("right arm", 5f, 22f, 0f, Body);
            m.Box(40, 16, new Vector3(4f, 12f, -2f), new Vector3(4f, 12f, 4f), held: held);
            m.Bone("left arm", -5f, 22f, 0f, Body);
            m.Box(40, 16, new Vector3(-8f, 12f, -2f), new Vector3(4f, 12f, 4f), mirror: true, held: held);
            m.Bone("right leg", 1.9f, 12f, 0f);
            m.Box(0, 16, new Vector3(-0.1f, 0f, -2f), new Vector3(4f, 12f, 4f));
            m.Bone("left leg", -1.9f, 12f, 0f);
            m.Box(0, 16, new Vector3(-3.9f, 0f, -2f), new Vector3(4f, 12f, 4f), mirror: true);
        }

        private static void Pose(VbMobModel m)
        {
            float lift = m.pose == VbMobPose.Windup ? VbMobModel.Ease(m.poseTime / 0.35f) : 0f, slam = m.pose == VbMobPose.Strike ? 1f - VbMobModel.Ease(m.poseTime / 0.35f) : 0f;
            float step = m.Leg(false), sway = Mathf.Cos(m.clock * 1.8f) * 2.5f + 2.5f, bob = Mathf.Sin(m.clock * 1.3f) * 3f;
            m.Turn(Body, slam * 14f - lift * 6f - m.hurt * 14f, step * 0.06f);
            m.Turn(Head, m.breathe * 2f + lift * 6f + m.hurt * 20f, Mathf.Sin(m.clock * 0.7f) * 8f, Mathf.Sin(m.clock * 1.1f) * 4f);
            float arms = -86f - lift * 48f + slam * 44f - m.hurt * 30f;
            m.Turn(RightArm, arms + bob + step * 0.06f, -4f - slam * 10f, sway);
            m.Turn(LeftArm, arms - bob - step * 0.06f, 4f + slam * 10f, -sway);
            m.Turn(RightLeg, step);
            m.Turn(LeftLeg, m.Leg(true));
        }
    }
}
