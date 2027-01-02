/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbIronGolem.cs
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
using iiMenu.Modules.Classes.Minecraft.Play;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Mobs
{
    internal static class VbIronGolem
    {
        private const int Body = 0, Head = 1, RightArm = 2, LeftArm = 3, RightLeg = 4, LeftLeg = 5;
        private const float SwingTime = 0.5f;

        private static readonly VbMobLook[] cracks = { Skin("iron_golem_cracks_1", 0.03f), Skin("iron_golem_cracks_2", 0.03f), Skin("iron_golem_cracks_3", 0.03f) };

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = m => Build(m, 0f), pose = Pose, skin = "iron_golem", wide = 128, tall = 128, plain = new Color32(206, 200, 192, 255),
            radius = 0.35f, height = 1.35f, side = 0.3f, over = cracks[0]
        };

        private static VbMobLook Skin(string name, float more) => new VbMobLook { build = m => Build(m, more), skin = name, wide = 128, tall = 128, plain = new Color32(206, 200, 192, 255) };

        private static void Build(VbMobModels.Shape m, float more)
        {
            m.Bone("body", 0f, 31f, 0f);
            m.Box(0, 40, new Vector3(-9f, 21f, -5f), new Vector3(18f, 12f, 11f), more);
            m.Box(0, 70, new Vector3(-4.5f, 16f, -3f), new Vector3(9f, 5f, 6f), 0.5f + more);
            m.Bone("head", 0f, 31f, 2f);
            m.Box(0, 0, new Vector3(-4f, 33f, -0.5f), new Vector3(8f, 10f, 8f), more);
            m.Box(24, 0, new Vector3(-1f, 32f, 7.5f), new Vector3(2f, 4f, 2f), more);
            m.Bone("right arm", 0f, 31f, 0f);
            m.Box(60, 21, new Vector3(9f, 3.5f, -3f), new Vector3(4f, 30f, 6f), more);
            m.Bone("left arm", 0f, 31f, 0f);
            m.Box(60, 58, new Vector3(-13f, 3.5f, -3f), new Vector3(4f, 30f, 6f), more);
            m.Bone("right leg", 4f, 13f, 0f);
            m.Box(37, 0, new Vector3(1f, 0f, -2f), new Vector3(6f, 16f, 5f), more);
            m.Bone("left leg", -5f, 13f, 0f);
            m.Box(60, 0, new Vector3(-8f, 0f, -2f), new Vector3(6f, 16f, 5f), more, mirror: true);
        }

        private static void Pose(VbMobModel m)
        {
            m.over.enabled = m.health < 0.75f;
            if (m.over.enabled)
                VbMobModels.Wear(m.over, cracks[m.health < 0.25f ? 2 : m.health < 0.5f ? 1 : 0]);
            // Both arms go up over its head and down on what is in front of it
            float swing = m.pose == VbMobPose.Strike ? Mathf.Clamp01(m.poseTime / SwingTime) : 1f, hit = -28f - 172f * (1f - Mathf.Abs(1f - 2f * swing)), step = m.Leg(false) * 0.9f, arms = swing < 1f ? 1f : 0f;
            m.Turn(Body, 0f, 0f, step * 0.04f);
            m.Turn(Head, m.breathe - m.hurt * 8f, Mathf.Sin(m.clock * 0.6f) * 16f * (1f - m.pace));
            m.Turn(RightArm, Mathf.Lerp(-step, hit, arms));
            m.Turn(LeftArm, Mathf.Lerp(step, hit, arms));
            m.Turn(RightLeg, step);
            m.Turn(LeftLeg, -step);
        }
    }

    public sealed partial class VbMob
    {
        private bool Golem => Kind == VbMobKind.IronGolem || Kind == VbMobKind.SnowGolem;
        /// <summary>It looks for other creatures to go after.</summary>
        private bool Preys => Golem || Kind == VbMobKind.Zombie || Kind == VbMobKind.Skeleton || Kind == VbMobKind.Spider || Kind == VbMobKind.Slime || Kind == VbMobKind.MagmaCube;
        private bool Wants(VbMob other) => Golem ? other.Sort.side == VbMobSide.Hostile && (Kind == VbMobKind.SnowGolem || other.Kind != VbMobKind.Creeper) : other.Kind == VbMobKind.IronGolem || Kind == VbMobKind.Zombie && other.Kind == VbMobKind.Villager;

        private void TickIronGolem(float seconds)
        {
            if (Melee(0.55f, 0.1f, 0.9f))
                return;
            if (!hunting)
                Wander(Sort.speed * 0.4f, seconds);
            else if (Near(0.4f) || !Seek(target.head, Sort.speed, seconds, 3f))
                Face(target.head - Position);
        }

        private void Fling(VbMob other)
        {
            other.Hurt(VbMobs.Roll(7.5f, 21.5f), Vector3.zero, null, this);
            other.Toss(Vector3.up * (0.4f * VbGear.Unit));
        }

        private bool Repair()
        {
            Health = Mathf.Min(Most, Health + 25f);
            VbSounds.Play("mob_iron_golem_repair", Center, 0.8f);
            return true;
        }
    }
}
