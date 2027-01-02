/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbWither.cs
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
    internal static class VbWither
    {
        private const int Body = 0, Ribs = 1, Tail = 2, Head = 3, RightHead = 4, LeftHead = 5;

        private static readonly VbMobLook pale = new VbMobLook { build = m => Boxes(m, 0f), skin = "wither_invulnerable", plain = new Color32(78, 118, 170, 255), size = 2f };
        private static readonly VbMobLook armor = new VbMobLook { build = m => Boxes(m, 0.5f), skin = "wither_armor", shine = true, size = 2f };

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = m => Boxes(m, 0f), pose = Pose, skin = "wither", plain = new Color32(30, 30, 30, 255), size = 2f, other = pale, over = armor,
            radius = 0.5f, height = 1.75f, end = VbMobEnd.Stays
        };

        private static void Boxes(VbMobModels.Shape m, float grow)
        {
            m.Bone("body", 0f, 18f, 0f);
            m.Box(0, 16, new Vector3(-10f, 17.1f, -2.5f), new Vector3(20f, 3f, 3f), grow);
            m.Bone("ribs", 0f, 17.1f, 0.5f, Body);
            m.Box(0, 22, new Vector3(-1f, 7.1f, -2.5f), new Vector3(3f, 10f, 3f), grow);
            for (int i = 0; i < 3; i++)
                m.Box(24, 22, new Vector3(-5f, 13.6f - i * 2.5f, -2f), new Vector3(11f, 2f, 2f), grow);
            m.Bone("tail", 0f, 7.1f, 0.5f, Ribs);
            m.Box(12, 22, new Vector3(-1f, 1.1f, -2.5f), new Vector3(3f, 6f, 3f), grow, held: new Vector3(45f, 0f, 0f));
            m.Bone("head", 0f, 24f, 0f, Body);
            m.Box(0, 0, new Vector3(-4f, 20f, -4f), new Vector3(8f, 8f, 8f), grow);
            m.Bone("right head", 8f, 20f, 0f, Body);
            m.Box(32, 0, new Vector3(6f, 18f, -2f), new Vector3(6f, 6f, 6f), grow);
            m.Bone("left head", -10f, 20f, 0f, Body);
            m.Box(32, 0, new Vector3(-12f, 18f, -2f), new Vector3(6f, 6f, 6f), grow);
        }

        private static void Pose(VbMobModel m)
        {
            bool open = m.pose == VbMobPose.Open, dying = m.pose == VbMobPose.Dying;
            m.blend = Mathf.MoveTowards(m.blend, open ? 1f : 0f, m.delta * 2f);
            // It flickers when the time to hit it starts and runs out
            float rest = VbMob.OpenTime(VbMob.PhaseOf(m.health)) - m.poseTime;
            m.Wear(open && (m.poseTime > 0.5f && rest > 1.2f || Mathf.Repeat(m.poseTime, 0.2f) < 0.1f));
            m.over.enabled = m.health <= 0.5f && !open && !dying;
            if (m.over.enabled)
                m.over.sharedMaterial.mainTextureOffset = new Vector2(Mathf.Cos(m.clock * 0.4f) * 1.5f, Mathf.Repeat(m.clock * 0.2f, 1f));

            float tired = VbMobModel.Ease(m.blend), shoot = m.pose == VbMobPose.Windup ? VbMobModel.Ease(m.poseTime * 3f) : 0f;
            float call = m.pose == VbMobPose.Strike ? VbMobModel.Ease(m.poseTime * 4f) : 0f, slam = m.pose == VbMobPose.Sweep ? VbMobModel.Ease(m.poseTime * 3f) : 0f, slow = Mathf.Sin(m.clock * 1.1f);
            float shake = (call + slam * 0.5f + m.hurt + (dying ? 1.5f : 0f)) * Mathf.Sin(m.clock * 38f);
            m.Shift(Body, Mathf.Sin(m.clock * 0.7f) * 0.03f, slow * 0.05f * (1f - tired * 0.6f) + call * 0.15f - slam * 0.05f);
            m.Turn(Body, m.pace * 9f + tired * 10f + slam * 16f - shoot * 5f - call * 12f + Mathf.Cos(m.clock * 1.1f) * 2f, 0f, Mathf.Sin(m.clock * 0.7f) * 3f + shake);
            m.Turn(Ribs, 11.7f + Mathf.Sin(m.clock * 1.6f) * 5f + m.pace * 6f - slam * 14f);
            m.Turn(Tail, 40f + Mathf.Sin(m.clock * 1.6f - 0.9f) * 14f - tired * 22f + call * 20f, slow * 6f);

            Gaze(m, Head, 0, tired, call, slam, shake);
            Gaze(m, RightHead, 1, tired, call, slam, -shake);
            Gaze(m, LeftHead, 2, tired, call, slam, shake);
        }

        // Each head has its own player: the middle one the nearest, the others the next ones, or the same when there are no more
        private static void Gaze(VbMobModel m, int bone, int order, float tired, float call, float slam, float shake)
        {
            float x = Mathf.Sin(m.clock * 0.6f + order * 2f) * 9f + 6f, y = Mathf.Sin(m.clock * 0.43f + order * 2.4f) * 32f;
            if (tired <= 0f && m.pose != VbMobPose.Dying && Seen(m.root.position, order, out Vector3 head))
            {
                Vector3 way = m.bones[Body].InverseTransformPoint(head) - m.bones[bone].localPosition;
                float side = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(side) < 120f)
                {
                    y = Mathf.Clamp(side, -75f, 75f);
                    x = Mathf.Clamp(-Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg, -45f, 45f);
                }
            }
            x = Mathf.Lerp(Mathf.Lerp(x, 30f + Mathf.Sin(m.clock * 1.3f + order) * 5f, tired), -28f, call) + slam * 10f;
            y = Mathf.Lerp(y, Mathf.Sin(m.clock * 0.8f + order) * 10f, tired);
            m.bones[bone].localRotation = Quaternion.Slerp(m.bones[bone].localRotation, Quaternion.Euler(x, y, tired * (order == 0 ? 8f : 0f) + shake * 4f), 1f - Mathf.Exp(-(5f - order) * m.delta));
        }

        private static bool Seen(Vector3 from, int order, out Vector3 head)
        {
            head = default;
            bool found = false;
            float past = -1f;
            for (int i = 0; i <= order; i++)
            {
                float best = 50f * 50f;
                bool more = false;
                foreach (VbTarget one in VbMobs.Targets)
                {
                    float far = (one.head - from).sqrMagnitude;
                    if (one.creative || far <= past || far >= best)
                        continue;
                    best = far;
                    head = one.head;
                    more = found = true;
                }
                if (!more)
                    break;
                past = best;
            }
            return found;
        }
    }
}
