/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbEnderDragon.cs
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
    internal static class VbEnderDragon
    {
        private const int Body = 0, Neck = 1, Necks = 5, Head = 6, Jaw = 7, Tail = 8, Tails = 12, Wing = 20, Leg = 24, Arm = 30;
        private const float Link = 10f;
        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "ender_dragon", eyes = "ender_dragon_eyes", wide = 256, tall = 256, plain = new Color32(24, 24, 26, 255),
            radius = 1.2f, height = 1.2f, flies = true, end = VbMobEnd.Stays
        };

        private static void Build(VbMobModels.Shape m)
        {
            m.Bone("body", 0f, 26f, 0f);
            m.Box(0, 0, new Vector3(-12f, 14f, -34f), new Vector3(24f, 24f, 64f));
            for (int i = 0; i < 3; i++)
                m.Box(220, 53, new Vector3(-1f, 38f, 12f - i * 20f), new Vector3(2f, 6f, 12f));

            for (int i = 0; i < Necks; i++)
            {
                float at = 30f + i * Link;
                m.Bone("neck", 0f, 24f, at, i == 0 ? Body : Neck + i - 1);
                m.Box(192, 104, new Vector3(-5f, 19f, at), new Vector3(10f, 10f, 10f));
                m.Box(48, 0, new Vector3(-1f, 29f, at + 2f), new Vector3(2f, 4f, 6f));
            }
            float z = 86f;
            m.Bone("head", 0f, 24f, z - 6f, Neck + Necks - 1);
            m.Box(112, 30, new Vector3(-8f, 16f, z - 6f), new Vector3(16f, 16f, 16f));
            m.Box(176, 44, new Vector3(-6f, 20f, z + 8f), new Vector3(12f, 5f, 16f));
            for (int s = 1; s >= -1; s -= 2)
            {
                m.Box(0, 0, new Vector3(s * 4f - 1f, 32f, z - 2f), new Vector3(2f, 4f, 6f), mirror: s < 0);
                m.Box(112, 0, new Vector3(s * 4f - 1f, 25f, z + 18f), new Vector3(2f, 2f, 4f), mirror: s < 0);
            }
            m.Bone("jaw", 0f, 20f, z + 8f, Head);
            m.Box(176, 65, new Vector3(-6f, 16f, z + 8f), new Vector3(12f, 4f, 16f));

            for (int i = 0; i < Tails; i++)
            {
                float at = -34f - i * Link;
                m.Bone("tail", 0f, 31f, at, i == 0 ? Body : Tail + i - 1);
                m.Box(192, 104, new Vector3(-5f, 26f, at - Link), new Vector3(10f, 10f, 10f));
                m.Box(48, 0, new Vector3(-1f, 36f, at - 8f), new Vector3(2f, 4f, 6f));
            }

            for (int s = 1; s >= -1; s -= 2)
            {
                int near = m.Bone(s > 0 ? "right wing" : "left wing", s * 12f, 37f, 20f, Body);
                float from = s > 0 ? 12f : -68f;
                m.Box(112, 88, new Vector3(from, 33f, 16f), new Vector3(56f, 8f, 8f), mirror: s < 0);
                m.Box(-56, 88, new Vector3(from, 37f, -38f), new Vector3(56f, 0f, 56f), mirror: s < 0);
                m.Bone(s > 0 ? "right wing tip" : "left wing tip", s * 68f, 37f, 20f, near);
                from = s > 0 ? 68f : -124f;
                m.Box(112, 136, new Vector3(from, 35f, 18f), new Vector3(56f, 4f, 4f), mirror: s < 0);
                m.Box(-56, 144, new Vector3(from, 37f, -38f), new Vector3(56f, 0f, 56f), mirror: s < 0);
            }
            for (int s = 1; s >= -1; s -= 2)
            {
                int thigh = m.Bone(s > 0 ? "right leg" : "left leg", s * 16f, 26f, -20f, Body);
                m.Box(0, 0, new Vector3(s * 16f - 8f, -2f, -28f), new Vector3(16f, 32f, 16f), mirror: s < 0);
                int shin = m.Bone(s > 0 ? "right shin" : "left shin", s * 16f, -6f, -16f, thigh);
                m.Box(196, 0, new Vector3(s * 16f - 6f, -36f, -28f), new Vector3(12f, 32f, 12f), mirror: s < 0);
                m.Bone(s > 0 ? "right foot" : "left foot", s * 16f, -37f, -20f, shin);
                m.Box(112, 0, new Vector3(s * 16f - 9f, -43f, -24f), new Vector3(18f, 6f, 24f), mirror: s < 0);
            }
            for (int s = 1; s >= -1; s -= 2)
            {
                int upper = m.Bone(s > 0 ? "right arm" : "left arm", s * 12f, 22f, 20f, Body);
                m.Box(112, 104, new Vector3(s * 12f - 4f, 2f, 16f), new Vector3(8f, 24f, 8f), mirror: s < 0);
                int lower = m.Bone(s > 0 ? "right forearm" : "left forearm", s * 12f, 2f, 21f, upper);
                m.Box(226, 138, new Vector3(s * 12f - 3f, -21f, 18f), new Vector3(6f, 24f, 6f), mirror: s < 0);
                m.Bone(s > 0 ? "right hand" : "left hand", s * 12f, -21f, 21f, lower);
                m.Box(144, 104, new Vector3(s * 12f - 4f, -25f, 17f), new Vector3(8f, 4f, 16f), mirror: s < 0);
            }
        }

        private static void Pose(VbMobModel m)
        {
            bool dying = m.pose == VbMobPose.Dying, tired = m.pose == VbMobPose.Tired, windup = m.pose == VbMobPose.Windup, sweep = m.pose == VbMobPose.Sweep;
            m.blend = Mathf.MoveTowards(m.blend, tired ? 1f : 0f, m.delta * (dying ? 5f : 1.4f));
            float sit = VbMobModel.Ease(m.blend), fly = 1f - sit, soft = 1f - Mathf.Exp(-6f * m.delta), beat = m.clock * 2.6f;
            float death = dying ? m.poseTime / VbMob.DyingTime : 0f, rear = dying ? VbMobModel.Ease(death * 4f) : 0f;
            if (!tired && !dying && !sweep && Mathf.Floor(beat / (Mathf.PI * 2f)) > Mathf.Floor((beat - m.delta * 2.6f) / (Mathf.PI * 2f)))
                VbSounds.Play("mob_enderdragon_flap", m.root.position, 0.6f);

            m.Shift(Body, 0f, -Mathf.Sin(beat - 0.4f) * 0.12f * fly * (sweep ? 0.2f : 1f) + sit * 0.42f + rear * 0.7f);
            m.Turn(Body, m.breathe * sit - rear * 24f);

            float swing = sweep ? 5f : windup ? 32f : 24f, up = windup ? 18f : sweep ? 8f : 4f;
            Flap(m, Wing, 1f, soft, Mathf.Lerp(Mathf.Sin(beat) * swing + up, 42f + m.breathe * 2f, sit), Mathf.Lerp(Mathf.Sin(beat - 0.9f) * swing * 1.1f, -100f, sit), sit, sweep ? 16f : 0f, rear);

            Chain(m, sit, soft);
            float lift = windup ? -17f : sweep ? 2f : Mathf.Lerp(-5f, 7f + m.breathe, sit);
            lift = Mathf.Lerp(lift, -15f, rear);
            for (int i = 0; i < Necks; i++)
            {
                // The neck goes on with the bend that the tail has behind the body
                float bend = -Mathf.DeltaAngle(0f, m.bones[Tail + i].localEulerAngles.y) * 0.8f;
                float curve = i < 2 ? lift * 1.3f : lift * 0.8f;
                Ease(m, Neck + i, Quaternion.Euler(curve + Mathf.Sin(m.clock * 1.5f - i * 0.6f) * 2f * fly, bend, 0f), soft);
            }
            Ease(m, Head, Quaternion.Euler(dying ? -12f : windup ? 72f : sweep ? -6f : Mathf.Lerp(16f, -22f, sit), Mathf.Sin(m.clock * 0.8f) * 7f * (windup ? 0f : 1f), Mathf.Sin(death * 40f) * 10f * rear), soft);
            float open = dying ? 46f : windup ? 42f * VbMobModel.Ease(m.poseTime * 1.6f) : sweep ? 38f : tired ? 9f + m.breathe * 6f : 3f + m.hurt * 24f;
            Ease(m, Jaw, Quaternion.Euler(open, 0f, 0f), Mathf.Min(1f, soft * 2f));

            for (int i = 0; i < 2; i++)
            {
                float kick = Mathf.Sin(beat - 1.2f + i) * 4f * fly;
                Limb(m, Leg + i * 3, Mathf.Lerp(sweep ? 62f : 72f, -58f, sit) + kick, Mathf.Lerp(28f, 78f, sit), Mathf.Lerp(42f, -20f, sit), soft);
                Limb(m, Arm + i * 3, Mathf.Lerp(sweep ? 20f : 68f, 48f, sit) + kick, Mathf.Lerp(sweep ? -40f : -24f, -66f, sit), Mathf.Lerp(38f, 18f, sit), soft);
            }
            Burn(m, death);
        }

        private static void Ease(VbMobModel m, int bone, Quaternion to, float soft) => m.bones[bone].localRotation = Quaternion.Slerp(m.bones[bone].localRotation, to, soft);

        private static void Limb(VbMobModel m, int bone, float upper, float lower, float foot, float soft)
        {
            Ease(m, bone, Quaternion.Euler(upper, 0f, 0f), soft);
            Ease(m, bone + 1, Quaternion.Euler(lower, 0f, 0f), soft);
            Ease(m, bone + 2, Quaternion.Euler(foot, 0f, 0f), soft);
        }

        private static void Flap(VbMobModel m, int bone, float side, float soft, float near, float far, float sit, float back, float rear)
        {
            near = Mathf.Lerp(near, 38f, rear);
            far = Mathf.Lerp(far, 12f, rear);
            sit *= 1f - rear;
            for (int i = 0; i < 2; i++, side = -side)
            {
                Ease(m, bone + i * 2, Quaternion.Euler(0f, side * (back + sit * 48f), side * near), Mathf.Min(1f, soft * 2f));
                Ease(m, bone + i * 2 + 1, Quaternion.Euler(0f, side * (back * 1.4f + sit * 34f), side * far), Mathf.Min(1f, soft * 2f));
            }
        }

        /// <summary>Each joint of the tail is dragged behind the one before it, so the tail goes where the body went.</summary>
        private static void Chain(VbMobModel m, float sit, float soft)
        {
            float length = Link * VbMobModels.Pixel * m.root.localScale.x, ground = m.root.position.y + 0.12f;
            Vector3 along = m.bones[Body].rotation * Vector3.back, at = m.bones[Tail].position;
            Vector3[] path = m.path;
            if (path == null || (path[0] - at).sqrMagnitude > 9f)
            {
                path = m.path = path ?? new Vector3[Tails + 1];
                for (int i = 0; i <= Tails; i++)
                    path[i] = at + along * (length * i);
            }
            path[0] = at;
            for (int i = 0; i < Tails; i++)
            {
                Vector3 way = (path[i + 1] - path[i]).normalized;
                Vector3 rest = Quaternion.AngleAxis(Mathf.Sin(m.clock * 1.5f - i * 0.7f) * (6f + sit * 3f), Vector3.up) * along;
                if (sit > 0f)
                    rest.y = Mathf.Lerp(rest.y, Mathf.Clamp((ground - path[i].y) / length, -0.6f, 0.6f), sit);
                way = Vector3.Slerp(way, rest.normalized, soft * Mathf.Lerp(0.3f, 1f, sit));
                way = Vector3.RotateTowards(along, way, 0.5f, 0f).normalized;
                m.bones[Tail + i].rotation = Quaternion.LookRotation(-way, m.root.up);
                path[i + 1] = path[i] + way * length;
                along = way;
            }
        }

        /// <summary>It breaks up from the tips to the body.</summary>
        private static void Burn(VbMobModel m, float death)
        {
            for (int i = 0; i < Tails; i++)
                m.bones[Tail + i].localScale = Gone(death, 0.2f + (Tails - 1 - i) * 0.035f);
            for (int i = 0; i < Necks; i++)
                m.bones[Neck + i].localScale = Gone(death, 0.55f + (Necks - 1 - i) * 0.04f);
            for (int i = 0; i < 2; i++)
            {
                m.bones[Wing + i * 2].localScale = Gone(death, 0.6f);
                m.bones[Wing + i * 2 + 1].localScale = Gone(death, 0.42f);
            }
        }

        private static Vector3 Gone(float death, float from) => Vector3.one * Mathf.Max(0.001f, 1f - VbMobModel.Ease((death - from) * 6f));
    }
}
