/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbPiglin.cs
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
    internal static class VbPiglin
    {
        private const int Body = 0, Head = 1, RightArm = 2, LeftArm = 3, RightLeg = 4, LeftLeg = 5, RightEar = 6, LeftEar = 7;

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "zombified_piglin", held = "sword_gold", wide = 64, tall = 64, plain = new Color32(206, 134, 118, 255),
            radius = 0.25f, height = 1f, side = 0.25f
        };

        private static void Build(VbMobModels.Shape m)
        {
            m.Bone("body", 0f, 12f, 0f);
            m.Box(16, 16, new Vector3(-4f, 12f, -2f), new Vector3(8f, 12f, 4f));
            m.Bone("head", 0f, 24f, 0f, Body);
            m.Box(0, 0, new Vector3(-5f, 24f, -4f), new Vector3(10f, 8f, 8f));
            m.Box(31, 1, new Vector3(-2f, 24f, 4f), new Vector3(4f, 4f, 1f));
            m.Box(2, 4, new Vector3(-3f, 24f, 4f), new Vector3(1f, 2f, 1f));
            m.Box(2, 0, new Vector3(2f, 24f, 4f), new Vector3(1f, 2f, 1f));
            m.Bone("right arm", 5f, 22f, 0f, Body);
            m.Box(40, 16, new Vector3(4f, 12f, -2f), new Vector3(4f, 12f, 4f));
            m.Bone("left arm", -5f, 22f, 0f, Body);
            m.Box(32, 48, new Vector3(-8f, 12f, -2f), new Vector3(4f, 12f, 4f));
            m.Bone("right leg", 1.9f, 12f, 0f);
            m.Box(0, 16, new Vector3(-0.1f, 0f, -2f), new Vector3(4f, 12f, 4f));
            m.Bone("left leg", -1.9f, 12f, 0f);
            m.Box(16, 48, new Vector3(-3.9f, 0f, -2f), new Vector3(4f, 12f, 4f));
            m.Bone("right ear", 4.5f, 30f, 0f, Head);
            m.Box(39, 6, new Vector3(4.5f, 25f, -2f), new Vector3(1f, 5f, 4f));
            m.Bone("left ear", -4.5f, 30f, 0f, Head);
            m.Box(51, 6, new Vector3(-5.5f, 25f, -2f), new Vector3(1f, 5f, 4f));
            Sword(m, 6f);
        }

        /// <summary>The handle is at the lower left of its picture and the blade goes to the front and up.</summary>
        internal static void Sword(VbMobModels.Shape m, float x)
        {
            m.Bone("sword", x, 13f, 0f, RightArm);
            Vector3 right = new Vector3(0f, 0.25f, 0.8f), down = new Vector3(0f, -0.8f, 0.25f);
            m.Held(0, 16, new Vector3(x, 13f, 0f) - right * 3f - down * 13f, right, down, 0.9f);
        }

        internal static void Swing(VbMobModel m, out float up, out float cut)
        {
            m.blend = Mathf.MoveTowards(m.blend, m.pose == VbMobPose.Windup ? 1f : 0f, m.delta * 4f);
            up = VbMobModel.Ease(m.blend);
            cut = m.pose == VbMobPose.Strike ? 1f - VbMobModel.Ease(m.poseTime / 0.35f) : 0f;
        }

        private static void Pose(VbMobModel m)
        {
            Swing(m, out float up, out float cut);
            float step = m.Leg(false), sway = Mathf.Cos(m.clock * 1.8f) * 2.5f + 2.5f, bob = Mathf.Sin(m.clock * 1.3f) * 3f;
            m.Turn(Body, -m.hurt * 14f, step * 0.06f);
            m.Turn(Head, m.breathe * 2f + m.hurt * 20f, Mathf.Sin(m.clock * 0.7f) * 8f);
            m.Turn(RightArm, -step * 0.4f - 20f - up * 120f + cut * 20f, 0f, sway);
            m.Turn(LeftArm, (m.marks & VbMob.AngryMark) != 0 ? -80f - bob : step * 0.5f, 0f, -sway);
            m.Turn(RightLeg, step);
            m.Turn(LeftLeg, m.Leg(true));
            m.Turn(RightEar, 0f, 0f, 30f + bob * 2f);
            m.Turn(LeftEar, 0f, 0f, -30f + bob * 2f);
        }
    }

    public sealed partial class VbMob
    {
        private void TickPiglin(float seconds)
        {
            if (Angry && VbMobs.Now > angryUntil)
                Mark(AngryMark, false);
            TickZombie(seconds);
        }
    }
}
