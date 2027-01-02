/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbPhantom.cs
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
    internal static class VbPhantom
    {
        private const int Body = 0, Tail = 1, Tip = 2, Head = 3, Wing = 4;
        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "phantom", eyes = "phantom_eyes", wide = 64, tall = 64, plain = new Color32(70, 84, 142, 255),
            radius = 0.35f, height = 0.4f, flies = true, end = VbMobEnd.Stays
        };

        private static void Build(VbMobModels.Shape m)
        {
            m.Bone("body", 0f, 6.5f, 3f);
            m.Box(0, 8, new Vector3(-2f, 5f, -1f), new Vector3(5f, 3f, 9f));
            m.Bone("tail", 0.5f, 8f, -1f, Body);
            m.Box(3, 20, new Vector3(-1f, 6f, -7f), new Vector3(3f, 2f, 6f));
            m.Bone("tail tip", 0.5f, 7.5f, -7f, Tail);
            m.Box(4, 29, new Vector3(0f, 6.5f, -13f), new Vector3(1f, 1f, 6f));
            m.Bone("head", 0.5f, 5f, 7f, Body);
            m.Box(0, 0, new Vector3(-3f, 4f, 7f), new Vector3(7f, 3f, 5f));
            int near = m.Bone("right wing", 3f, 8f, 8f, Body);
            m.Box(23, 12, new Vector3(3f, 6f, -1f), new Vector3(6f, 2f, 9f), mirror: true);
            m.Bone("right wing tip", 9f, 8f, 8f, near);
            m.Box(16, 24, new Vector3(9f, 7f, -1f), new Vector3(13f, 1f, 9f), mirror: true);
            near = m.Bone("left wing", -2f, 8f, 8f, Body);
            m.Box(23, 12, new Vector3(-8f, 6f, -1f), new Vector3(6f, 2f, 9f));
            m.Bone("left wing tip", -8f, 8f, 8f, near);
            m.Box(16, 24, new Vector3(-21f, 7f, -1f), new Vector3(13f, 1f, 9f));
        }

        private static void Pose(VbMobModel m)
        {
            bool strike = m.pose == VbMobPose.Strike, feed = m.pose == VbMobPose.Feed;
            m.blend = Mathf.MoveTowards(m.blend, strike || m.pose == VbMobPose.Dying || m.rise < -0.7f ? 1f : 0f, m.delta * 4f);
            float dive = VbMobModel.Ease(m.blend), beat = m.clock * (feed ? 6f : 2.6f);
            float flap = Mathf.Lerp(Mathf.Sin(beat) * 20f, 14f, dive) + m.hurt * 25f, bend = Mathf.Lerp(Mathf.Sin(beat - 0.6f) * 20f, 6f, dive), trail = Mathf.Cos(beat - 0.8f) * 6f + 5f;
            m.Shift(Body, 0f, -Mathf.Sin(beat - 0.3f) * 0.025f * (1f - dive));
            m.Turn(Body, strike ? -30f * VbMobModel.Ease(1f - m.poseTime * 2f) : 5f);
            m.Turn(Tail, trail);
            m.Turn(Tip, trail);
            m.Turn(Head, 9f + (feed ? Mathf.Sin(m.clock * 14f) * 8f : 0f), Mathf.Sin(m.clock * 0.9f) * 5f);
            m.Turn(Wing, 0f, dive * 14f, flap);
            m.Turn(Wing + 1, 0f, dive * 10f, bend);
            m.Turn(Wing + 2, 0f, -dive * 14f, -flap);
            m.Turn(Wing + 3, 0f, -dive * 10f, -bend);
        }
    }
}
