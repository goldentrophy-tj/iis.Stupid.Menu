/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbBlaze.cs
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
    internal static class VbBlaze
    {
        private const int Head = 0, Rods = 2;

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "blaze", bright = true, wide = 64, tall = 32, plain = new Color32(222, 166, 44, 255),
            radius = 0.25f, height = 0.9f
        };

        private static void Build(VbMobModels.Shape m)
        {
            m.Bone("head", 0f, 24f, 0f);
            m.Box(0, 0, new Vector3(-4f, 20f, -4f), new Vector3(8f, 8f, 8f));
            m.Bone("middle", 0f, 0f, 0f);
            for (int i = 0; i < 12; i++)
            {
                m.Bone("rod " + i, 0f, 0f, 0f, 1);
                m.Box(0, 16, new Vector3(-1f, 0f, -1f), new Vector3(2f, 8f, 2f));
            }
        }

        private static void Pose(VbMobModel m)
        {
            m.Turn(Head, m.hurt * 20f + m.breathe * 3f, Mathf.Sin(m.clock * 0.7f) * 10f);
            bool burns = m.pose == VbMobPose.Windup || m.pose == VbMobPose.Strike;
            float fast = burns ? 2f : 1f;
            // Three rings of four around it, the lowest one the other way round
            for (int i = 0; i < 12; i++)
            {
                int ring = i / 4;
                float turn = m.clock * fast * (ring == 0 ? -5.65f : ring == 1 ? 1.88f : 3.14f) + (i & 3) * Mathf.PI * 0.5f + ring * 0.8f, far = ring == 0 ? 9f : ring == 1 ? 7f : 5f;
                float up = (ring == 0 ? 18f : ring == 1 ? 11f : 3f) + Mathf.Cos(i * 2f + m.clock * 5f) * 1.5f;
                m.Shift(Rods + i, Mathf.Cos(turn) * far * VbMobModels.Pixel, up * VbMobModels.Pixel, Mathf.Sin(turn) * far * VbMobModels.Pixel);
            }
        }
    }

    public sealed partial class VbMob
    {
        private const float FireballSpeed = 7f;

        /// <summary>Lava and fire do nothing to what lives in the Nether.</summary>
        private bool Fireproof => Kind >= VbMobKind.Blaze && Kind <= VbMobKind.WitherSkeleton;

        // Glows for a while, throws three small ones, and rests
        private void TickBlaze(float seconds)
        {
            bool sees = hunting && VbMobs.Now < seenAt + 0.7f;
            float away = hunting ? Vector3.Distance(target.head, Center) : 99f;
            if (Pose == VbMobPose.Windup || Pose == VbMobPose.Strike)
            {
                Face(target.head - Position);
                Fly(Position, 0.5f, 6f, seconds);
                if (!sees)
                    SetPose(VbMobPose.Calm);
                else if (Pose == VbMobPose.Windup && PoseTime > 1.2f || Pose == VbMobPose.Strike && PoseTime > 0.35f)
                {
                    if (step++ < 3)
                    {
                        SetPose(VbMobPose.Calm);
                        SetPose(VbMobPose.Strike);
                        Throw(true);
                        return;
                    }
                    SetPose(VbMobPose.Calm);
                }
                if (Pose == VbMobPose.Calm)
                    nextAct = VbMobs.Now + 3f;
                return;
            }
            if (sees && away < 1f && VbMobs.Now > restUntil)
            {
                restUntil = VbMobs.Now + 1f;
                Strike(target, Sort.damage, 4f);
            }
            else if (sees && away < 14f && VbMobs.Now > nextAct)
            {
                step = 0;
                SetPose(VbMobPose.Windup);
                return;
            }
            if (VbMobs.Now >= until)
            {
                until = VbMobs.Now + VbMobs.Roll(1f, 3f);
                goal = (hunting ? target.head : home) + new Vector3(VbMobs.Roll(-4f, 4f), VbMobs.Roll(0f, 1.5f), VbMobs.Roll(-4f, 4f));
            }
            Fly(hunting && away < 1.5f ? target.head + Vector3.down * 0.5f : goal, Sort.speed, 5f, seconds);
            if (hunting)
                Face(target.head - Position);
        }

        /// <summary>Small ones set you on fire, big ones explode and can be hit back.</summary>
        private void Throw(bool small)
        {
            Vector3 mouth = Center + Forward * (Sort.radius + (small ? 0.1f : 0.2f)) + Vector3.up * (small ? 0.2f : -0.1f), way = target.head + Vector3.down * 0.15f - mouth;
            if (small)
                way += new Vector3(VbMobs.Roll(-0.3f, 0.3f), VbMobs.Roll(-0.2f, 0.2f), VbMobs.Roll(-0.3f, 0.3f));
            VbMob ball = VbMobs.Spawn(VbMobKind.Fireball, mouth, Facing);
            if (ball == null)
                return;
            ball.Mark(BabyMark, small);
            ball.shooter = this;
            ball.straight = true;
            ball.velocity = way.normalized * FireballSpeed;
        }
    }
}
