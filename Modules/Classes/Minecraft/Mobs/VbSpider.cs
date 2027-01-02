/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbSpider.cs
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
    internal static class VbSpider
    {
        private const int Body = 0, Head = 1, Legs = 2;
        private static readonly float[] spread = { 45f, 22.5f, -22.5f, -45f }, droop = { 45f, 33.3f, 33.3f, 45f };

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "spider", eyes = "spider_eyes", wide = 64, tall = 32, plain = new Color32(52, 45, 40, 255),
            radius = 0.38f, height = 0.42f, side = 0.2f
        };

        private static void Build(VbMobModels.Shape m)
        {
            m.Bone("body", 0f, 9f, 0f);
            m.Box(0, 0, new Vector3(-3f, 6f, -3f), new Vector3(6f, 6f, 6f));
            m.Box(0, 12, new Vector3(-5f, 5f, -15f), new Vector3(10f, 8f, 12f));
            m.Bone("head", 0f, 9f, 0f, Body);
            m.Box(32, 4, new Vector3(-4f, 5f, 0f), new Vector3(8f, 8f, 8f));
            for (int i = 0; i < 4; i++)
            {
                m.Bone("right leg " + i, 4f, 9f, i - 2f, Body);
                m.Box(18, 0, new Vector3(3f, 8f, i - 3f), new Vector3(16f, 2f, 2f), held: new Vector3(0f, 0f, -35f));
                m.Bone("left leg " + i, -4f, 9f, i - 2f, Body);
                m.Box(18, 0, new Vector3(-19f, 8f, i - 3f), new Vector3(16f, 2f, 2f), mirror: true, held: new Vector3(0f, 0f, 35f));
            }
        }

        private static void Pose(VbMobModel m)
        {
            bool climbs = m.pose == VbMobPose.Climb;
            m.blend = Mathf.MoveTowards(m.blend, !climbs && Mathf.Abs(m.rise) > 1.2f && m.speed > 1f ? 1f : 0f, m.delta * 7f);
            float rear = m.pose == VbMobPose.Windup ? VbMobModel.Ease(m.poseTime / 0.2f) : 0f, snap = m.pose == VbMobPose.Strike ? 1f - VbMobModel.Ease(m.poseTime / 0.3f) : 0f;
            float run = climbs ? 1f : Mathf.Clamp01(m.speed * 0.6f + m.hurt) * (1f - m.blend), curl = m.pose == VbMobPose.Dying ? VbMobModel.Ease(m.poseTime * 2f) : 0f, leap = m.blend;
            m.Shift(Body, 0f, m.breathe * 0.006f - rear * 0.03f, snap * 0.16f - rear * 0.06f);
            m.Turn(Body, -rear * 10f + snap * 6f - leap * Mathf.Clamp(m.rise * 6f, -22f, 22f) - m.hurt * 8f);
            m.Turn(Head, -rear * 14f + snap * 12f + m.breathe * 1.5f, Mathf.Sin(m.clock * 0.8f) * 7f * (1f - run));
            for (int i = 0; i < 4; i++)
            {
                float phase = m.stride * 5.3f + (i == 0 ? 0f : i == 1 ? Mathf.PI : i == 2 ? Mathf.PI * 0.5f : Mathf.PI * 1.5f);
                float swing = -Mathf.Cos(phase * 2f) * 23f * run, lift = Mathf.Abs(Mathf.Sin(phase)) * 23f * run;
                // The front legs go up before a bite, in a leap all of them stretch out behind and in front
                float front = i == 3 ? rear * 48f + snap * 20f : 0f, down = Mathf.Lerp(droop[i] - front - leap * 22f, 84f, curl), turn = spread[i] * (1f + leap * 0.35f) - (i == 3 ? (rear + snap) * 12f : 0f);
                Leg(m, Legs + i * 2, turn + swing, lift - down);
                Leg(m, Legs + i * 2 + 1, -turn - swing, down - lift);
            }
        }

        // First around its own root, then down, so all feet reach the ground
        private static void Leg(VbMobModel m, int bone, float turn, float down) => m.bones[bone].localRotation = Quaternion.Euler(0f, 0f, down) * Quaternion.Euler(0f, turn, 0f);
    }
}
