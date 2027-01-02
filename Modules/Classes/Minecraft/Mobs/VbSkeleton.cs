/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbSkeleton.cs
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
    internal static class VbSkeleton
    {
        private const int Body = 0, Head = 1, RightArm = 2, LeftArm = 3, RightLeg = 4, LeftLeg = 5, Bow = 6, Bows = 4;
        /// <summary>How long it takes to draw the bow.</summary>
        internal const float Draw = 1f;

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "skeleton", held = "bow", wide = 64, tall = 32, plain = new Color32(188, 188, 188, 255),
            radius = 0.22f, height = 1f, side = 0.19f
        };

        internal static void Bones(VbMobModels.Shape m)
        {
            m.Bone("body", 0f, 12f, 0f);
            m.Box(16, 16, new Vector3(-4f, 12f, -2f), new Vector3(8f, 12f, 4f));
            m.Bone("head", 0f, 24f, 0f, Body);
            m.Box(0, 0, new Vector3(-4f, 24f, -4f), new Vector3(8f, 8f, 8f));
            m.Bone("right arm", 5f, 22f, 0f, Body);
            m.Box(40, 16, new Vector3(4f, 12f, -1f), new Vector3(2f, 12f, 2f));
            m.Bone("left arm", -5f, 22f, 0f, Body);
            m.Box(40, 16, new Vector3(-6f, 12f, -1f), new Vector3(2f, 12f, 2f), mirror: true);
            m.Bone("right leg", 2f, 12f, 0f);
            m.Box(0, 16, new Vector3(1f, 0f, -1f), new Vector3(2f, 12f, 2f));
            m.Bone("left leg", -2f, 12f, 0f);
            m.Box(0, 16, new Vector3(-3f, 0f, -1f), new Vector3(2f, 12f, 2f), mirror: true);
        }

        private static void Build(VbMobModels.Shape m)
        {
            Bones(m);
            // The bow shoots to the top left of its picture, which is the way the arm points
            Vector3 right = new Vector3(0f, 0.64f, 0.64f), down = new Vector3(0f, 0.64f, -0.64f);
            for (int i = 0; i < Bows; i++)
            {
                m.Bone("bow " + i, 5f, 13f, 0f, RightArm);
                m.Held(i * 16, 16, new Vector3(5f, 13f, 0f) - right * 5f - down * 5.5f, right, down, 0.9f);
            }
        }

        private static void Pose(VbMobModel m)
        {
            bool aims = m.pose == VbMobPose.Rooted || m.pose == VbMobPose.Windup || m.pose == VbMobPose.Strike;
            m.blend = Mathf.MoveTowards(m.blend, aims ? 1f : 0f, m.delta * 4f);
            float up = VbMobModel.Ease(m.blend), pull = m.pose == VbMobPose.Windup ? Mathf.Clamp01(m.poseTime / Draw) : 0f, kick = m.pose == VbMobPose.Strike ? 1f - VbMobModel.Ease(m.poseTime / 0.3f) : 0f;
            int bow = pull >= 0.8f ? 3 : pull >= 0.5f ? 2 : pull > 0.15f ? 1 : 0;
            for (int i = 0; i < Bows; i++)
                m.bones[Bow + i].localScale = i == bow ? Vector3.one : Vector3.zero;

            float step = m.Leg(false), sway = Mathf.Cos(m.clock * 1.8f) * 2f + 2f, bob = Mathf.Sin(m.clock * 1.3f) * 2f;
            m.Turn(Body, -m.hurt * 12f - kick * 3f, step * 0.05f);
            m.Turn(Head, m.breathe * 2f + m.hurt * 18f, Mathf.Sin(m.clock * 0.7f) * 9f * (1f - up), Mathf.Sin(m.clock * 1.1f) * 3f);
            m.Turn(RightArm, Mathf.Lerp(-step * 0.4f - m.hurt * 30f, -90f + bob - kick * 7f, up), -6f * up, sway * (1f - up));
            m.Turn(LeftArm, Mathf.Lerp(step * 0.5f - m.hurt * 30f, -90f + bob * 0.6f, up), Mathf.Lerp(38f, 64f, pull) * up - kick * 16f, -sway * (1f - up));
            m.Turn(RightLeg, step);
            m.Turn(LeftLeg, m.Leg(true));
        }
    }
}
