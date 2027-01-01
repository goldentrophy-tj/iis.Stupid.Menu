/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbWolf.cs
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
    internal static class VbWolf
    {
        private const int Body = 0, Head = 1, Mane = 2, Tail = 3, FirstLeg = 4;
        private const float ShakeTime = 1.6f;

        private static readonly VbMobLook tame = Skin("wolf_tame", 0f), angry = Skin("wolf_angry", 0f), collar = Skin("wolf_collar", 0.05f);

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = m => Build(m, 0f), pose = Pose, skin = "wolf", wide = 64, tall = 32, plain = new Color32(206, 200, 198, 255),
            radius = 0.25f, height = 0.45f, side = 0.1f, over = collar
        };

        private static VbMobLook Skin(string name, float more) => new VbMobLook { build = m => Build(m, more), skin = name, wide = 64, tall = 32, plain = new Color32(206, 200, 198, 255) };

        private static void Build(VbMobModels.Shape m, float more)
        {
            Vector3 lies = new Vector3(90f, 0f, 0f);
            m.Bone("body", 0f, 10f, -2f);
            m.Box(18, 14, new Vector3(-3f, 5.5f, -7.5f), new Vector3(6f, 9f, 6f), more, turn: lies);
            m.Bone("head", 0f, 10.5f, 7f);
            m.Box(0, 0, new Vector3(-3f, 7.5f, 5f), new Vector3(6f, 6f, 4f), more);
            m.Box(16, 14, new Vector3(1f, 13.5f, 6f), new Vector3(2f, 2f, 1f));
            m.Box(16, 14, new Vector3(-3f, 13.5f, 6f), new Vector3(2f, 2f, 1f));
            m.Box(0, 10, new Vector3(-1.5f, 7.5f, 8f), new Vector3(3f, 3f, 4f));
            m.Bone("mane", 0f, 10f, 3f);
            m.Box(21, 0, new Vector3(-4f, 7.5f, -0.5f), new Vector3(8f, 6f, 7f), more, turn: lies);
            m.Bone("tail", 0f, 12f, -8f);
            m.Box(9, 18, new Vector3(-1f, 4f, -9f), new Vector3(2f, 8f, 2f));
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? 1.5f : -1.5f, z = i < 2 ? 4f : -7f;
                m.Bone((i < 2 ? "front " : "back ") + (x > 0f ? "right leg" : "left leg"), x, 8f, z);
                m.Box(0, 18, new Vector3(x - 1f, 0f, z - 1f), new Vector3(2f, 8f, 2f));
            }
        }

        private static void Pose(VbMobModel m)
        {
            bool isTame = (m.marks & VbMob.TameMark) != 0, isAngry = (m.marks & VbMob.AngryMark) != 0, sits = (m.marks & VbMob.SitMark) != 0;
            VbMobModels.Wear(m.skin, isAngry ? angry : isTame ? tame : Look);
            m.over.enabled = isTame;
            m.blend = Mathf.MoveTowards(m.blend, sits ? 1f : 0f, m.delta * 6f);
            float down = VbMobModel.Ease(m.blend), bite = m.pose == VbMobPose.Strike ? 1f - VbMobModel.Ease(m.poseTime / 0.3f) : 0f;
            // The tail hangs lower the less health it has
            float tail = isAngry ? 88f : isTame ? (0.55f - (1f - m.health) * 0.4f) * 180f : 36f, wag = isAngry || sits ? 0f : Mathf.Cos(m.stride * 5.3f) * 40f * Mathf.Clamp01(m.speed * 0.5f);
            m.Shift(Body, 0f, down * -4f * VbMobModels.Pixel, down * 2f * VbMobModels.Pixel);
            m.Turn(Body, down * -45f - m.hurt * 6f, 0f, Roll(m, 0.16f));
            m.Shift(Mane, 0f, down * -2f * VbMobModels.Pixel);
            m.Turn(Mane, down * -18f - m.hurt * 6f, 0f, Roll(m, 0.08f));
            m.Shift(Tail, 0f, down * -9f * VbMobModels.Pixel, down * 2f * VbMobModels.Pixel);
            m.Turn(Tail, tail, 0f, Roll(m, 0.2f) + wag);
            m.Shift(Head, 0f, 0f, bite * 2f * VbMobModels.Pixel);
            m.Turn(Head, m.breathe * 2.5f - m.hurt * 16f - bite * 14f, Mathf.Sin(m.clock * 0.6f) * 16f * (1f - m.pace), Roll(m, 0f));
            for (int i = 0; i < 4; i++)
            {
                m.Shift(FirstLeg + i, 0f, down * (i < 2 ? -1f : -6.7f) * VbMobModels.Pixel, down * (i < 2 ? 0f : 5f) * VbMobModels.Pixel);
                m.Turn(FirstLeg + i, Mathf.Lerp(m.Leg(i == 1 || i == 2), i < 2 ? -27f : -90f, down));
            }
        }

        private static float Roll(VbMobModel m, float late)
        {
            if (m.pose != VbMobPose.Shake)
                return 0f;
            float t = Mathf.Clamp01((m.poseTime / ShakeTime - late) / 0.8f);
            return Mathf.Sin(t * Mathf.PI) * Mathf.Sin(t * Mathf.PI * 11f) * 27f;
        }
    }

    public sealed partial class VbMob
    {
        private const float PackReach = 8f, FollowFrom = 5f, FollowTo = 1f, LeapFrom = 6f, ShakeFor = 2f;

        private int owner, grudge;
        /// <summary>It belongs to who runs the world, whose number changes with the room.</summary>
        private bool mine, follows, soaked;
        private float angryUntil;
        private VbMob prey;

        internal bool Owns(int actor) => Tame && (mine ? actor == VbWorld.Me() : actor == owner);
        private VbTarget AsPrey => new VbTarget(-Id, Center);

        private bool Befriend(int actor)
        {
            if (VbMobs.Dice.Next(3) != 0)
            {
                Mark(RefusedMark, !Has(RefusedMark));
                return true;
            }
            Mark(TameMark | SitMark, true);
            owner = actor;
            mine = actor == VbWorld.Me();
            Health = Most;
            hunting = false;
            prey = null;
            return true;
        }

        /// <summary>Everyone wild around here goes after this player. A tame one only by itself.</summary>
        private void Rage(int actor)
        {
            if (Owns(actor))
                return;
            foreach (VbMob wolf in VbMobs.All)
                if (wolf == this || !Tame && wolf.Kind == VbMobKind.Wolf && !wolf.Tame && !wolf.Baby && (wolf.Position - Position).sqrMagnitude < PackReach * PackReach)
                {
                    wolf.grudge = actor;
                    wolf.angryUntil = VbMobs.Now + VbMobs.Roll(20f, 39f);
                    wolf.Mark(AngryMark, true);
                    wolf.thinkAt = 0f;
                }
        }

        /// <summary>Goes after another creature.</summary>
        internal void Hunt(VbMob other)
        {
            if (Kind != VbMobKind.Wolf || Dying || other == this || other.Dying || other.Sort.side == VbMobSide.Thing || Tame && other.Kind == VbMobKind.Creeper || Tame && other.Tame && (mine ? other.mine : !other.mine && other.owner == owner))
                return;
            prey = other;
            thinkAt = 0f;
        }

        internal bool Helps(int actor, VbMob other) => Kind == VbMobKind.Wolf && !Sits && Owns(actor) && (other.Position - Position).sqrMagnitude < PackReach * PackReach * 4f;

        private bool Shakes()
        {
            bool water = VbWorld.Block(VbWorld.Get(VbWorld.CellAt(Position + Vector3.up * 0.2f))) == VbData.Water;
            if (Pose == VbMobPose.Shake)
            {
                if (PoseTime > ShakeFor || water)
                    SetPose(VbMobPose.Calm);
                return true;
            }
            soaked |= water;
            if (!soaked || water || !grounded || Pose != VbMobPose.Calm)
                return false;
            soaked = false;
            SetPose(VbMobPose.Shake);
            return true;
        }

        private void TickWolf(float seconds)
        {
            if (Angry && VbMobs.Now > angryUntil)
                Mark(AngryMark, false);
            if (Sits && !hunting || !hunting && Shakes())
                return;
            if (Melee(0.4f, 0.1f, 0.9f))
                return;
            if (hunting)
            {
                if (!Touches(target.head, 0.3f))
                    Walk(target.head - Position, Sort.speed, seconds, 3f);
                else
                    Face(target.head - Position);
                return;
            }
            if (Tame)
                foreach (VbTarget one in VbMobs.Targets)
                {
                    if (!Owns(one.actor))
                        continue;
                    float far = Vector3.Distance(one.head, Position);
                    if (far > LeapFrom && Beside(one.head))
                        return;
                    follows = far > (follows ? FollowTo + 1f : FollowFrom);
                    if (!follows)
                        break;
                    Walk(one.head - Position, Sort.speed, seconds, 3f);
                    return;
                }
            Wander(Sort.speed * 0.4f, seconds);
        }

        private bool Beside(Vector3 head)
        {
            for (int i = 0; i < 10; i++)
            {
                Vector3 at = head + new Vector3(VbMobs.Roll(-1.5f, 1.5f), 0f, VbMobs.Roll(-1.5f, 1.5f));
                if (Flat(at - head).magnitude < 0.7f || !VbMobs.Floor(at, 0f, 2f, out at.y) || !VbMobs.Fits(at, Sort.height))
                    continue;
                Position = home = at;
                fall = 0f;
                follows = false;
                return true;
            }
            return false;
        }
    }
}
