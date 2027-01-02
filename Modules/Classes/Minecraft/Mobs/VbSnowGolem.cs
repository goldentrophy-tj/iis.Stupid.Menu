/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbSnowGolem.cs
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
    internal static class VbSnowGolem
    {
        private const int Body = 0, Head = 1, Chest = 2, RightArm = 3, LeftArm = 4;

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = m => Build(m, false), pose = Pose, skin = "snow_golem", wide = 64, tall = 64, plain = new Color32(240, 250, 250, 255),
            radius = 0.18f, height = 0.95f, side = 0.25f,
            // Its boxes are 10 pixels wide and wear a picture of a block with 16
            over = new VbMobLook { build = m => Build(m, true), skin = "snow_golem_pumpkin", wide = 40, tall = 20, plain = new Color32(214, 124, 26, 255) }
        };

        private static void Build(VbMobModels.Shape m, bool pumpkin)
        {
            m.Bone("body", 0f, 0f, 0f);
            if (!pumpkin)
                m.Box(0, 36, new Vector3(-6f, 0f, -6f), new Vector3(12f, 12f, 12f), -0.5f);
            m.Bone("head", 0f, 20f, 0f);
            if (pumpkin)
                m.Box(0, 0, new Vector3(-5f, 20.5f, -5f), new Vector3(10f, 10f, 10f));
            else
                m.Box(0, 0, new Vector3(-4f, 20f, -4f), new Vector3(8f, 8f, 8f), -0.5f);
            m.Bone("chest", 0f, 11f, 0f);
            if (!pumpkin)
                m.Box(0, 16, new Vector3(-5f, 11f, -5f), new Vector3(10f, 10f, 10f), -0.5f);
            m.Bone("right arm", 5f, 18f, 0f, Chest);
            if (!pumpkin)
                m.Box(32, 0, new Vector3(4f, 16f, -1f), new Vector3(12f, 2f, 2f), -0.5f, mirror: true);
            m.Bone("left arm", -5f, 18f, 0f, Chest);
            if (!pumpkin)
                m.Box(32, 0, new Vector3(-16f, 16f, -1f), new Vector3(12f, 2f, 2f), -0.5f);
        }

        private static void Pose(VbMobModel m)
        {
            m.over.enabled = (m.marks & VbMob.ShornMark) == 0;
            float look = Mathf.Sin(m.clock * 0.6f) * 20f * (1f - m.pace), wag = m.pose == VbMobPose.Strike ? Mathf.Sin(Mathf.Clamp01(m.poseTime / 0.35f) * Mathf.PI) * 70f : 0f;
            m.Turn(Head, m.breathe * 2f - m.hurt * 14f, look);
            m.Turn(Chest, 0f, look * 0.25f, Mathf.Sin(m.stride * 5f) * 3f * m.pace);
            m.Turn(RightArm, 0f, 0f, -57.3f + wag);
            m.Turn(LeftArm, 0f, 0f, 57.3f);
        }
    }

    public sealed partial class VbMob
    {
        private const float ThrowFrom = 5f;
        private float meltAt;

        private void TickSnowGolem(float seconds)
        {
            if (VbMobs.Now >= meltAt)
            {
                meltAt = VbMobs.Now + 0.5f;
                if (VbRealm.Of(Position) is VbNether || VbWorld.Block(VbWorld.Get(VbWorld.CellAt(Position + Vector3.up * 0.2f))) == VbData.Water || VbRain.Falls(VbWorld.CellAt(Position + Vector3.up * Sort.height)))
                    Hurt(1f, Vector3.zero, null);
                if (Dying)
                    return;
            }
            if (Pose == VbMobPose.Strike && PoseTime > 0.35f)
                SetPose(VbMobPose.Calm);
            if (!hunting)
            {
                Wander(Sort.speed * 0.5f, seconds);
                return;
            }
            bool sees = VbMobs.Now < seenAt + 0.7f && Vector3.Distance(target.head, Center) < ThrowFrom;
            if (!sees)
            {
                if (!Seek(target.head, Sort.speed, seconds, 3f))
                    Face(target.head - Position);
                return;
            }
            Face(target.head - Position);
            if (VbMobs.Now < nextAct)
                return;
            nextAct = VbMobs.Now + 1f;
            SetPose(VbMobPose.Strike);
            Vector3 eyes = Position + Vector3.up * (Sort.height * 0.85f), way = target.head - eyes;
            eyes += Flat(way).normalized * (Sort.radius + 0.15f);
            // As much higher as it falls on the way
            way.y += way.sqrMagnitude * 0.0117f;
            way = way.normalized + new Vector3(VbMobs.Roll(-0.07f, 0.07f), VbMobs.Roll(-0.07f, 0.07f), VbMobs.Roll(-0.07f, 0.07f));
            VbThrown.Spawn(VbGear.Snow, Nobody, eyes, way * (1.6f * VbGear.Unit));
            VbSounds.Play("throw", eyes, 0.5f);
        }

        /// <summary>No player has this number, so a snowball of a golem is nobody's.</summary>
        private const int Nobody = 65535;
    }
}
