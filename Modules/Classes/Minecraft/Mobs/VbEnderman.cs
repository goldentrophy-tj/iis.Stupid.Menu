/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbEnderman.cs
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
    internal static class VbEnderman
    {
        private const int Body = 0, Head = 1, Jaw = 2, RightArm = 3, LeftArm = 4, RightLeg = 5, LeftLeg = 6;

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "enderman", eyes = "enderman_eyes", wide = 64, tall = 32, plain = new Color32(18, 18, 20, 255),
            radius = 0.2f, height = 1.45f, side = 0.15f
        };

        private static void Build(VbMobModels.Shape m)
        {
            m.Bone("body", 0f, 30f, 0f);
            m.Box(32, 16, new Vector3(-4f, 30f, -2f), new Vector3(8f, 12f, 4f));
            m.Bone("head", 0f, 42f, 0f, Body);
            m.Box(0, 0, new Vector3(-4f, 42f, -4f), new Vector3(8f, 8f, 8f));
            // What is left behind when the mouth opens
            m.Bone("jaw", 0f, 42f, 0f, Body);
            m.Box(0, 16, new Vector3(-4f, 42f, -4f), new Vector3(8f, 8f, 8f), -0.5f);
            m.Bone("right arm", 5f, 40f, 0f, Body);
            m.Box(56, 0, new Vector3(4f, 12f, -1f), new Vector3(2f, 30f, 2f));
            m.Bone("left arm", -5f, 40f, 0f, Body);
            m.Box(56, 0, new Vector3(-6f, 12f, -1f), new Vector3(2f, 30f, 2f), mirror: true);
            m.Bone("right leg", 2f, 30f, 0f);
            m.Box(56, 0, new Vector3(1f, 0f, -1f), new Vector3(2f, 30f, 2f));
            m.Bone("left leg", -2f, 30f, 0f);
            m.Box(56, 0, new Vector3(-3f, 0f, -1f), new Vector3(2f, 30f, 2f), mirror: true);
        }

        private static void Pose(VbMobModel m)
        {
            bool angry = (m.marks & VbMob.AngryMark) != 0;
            m.blend = Mathf.MoveTowards(m.blend, angry ? 1f : 0f, m.delta * 8f);
            float step = m.Leg(false) * 0.4f, shake = angry ? Mathf.Sin(m.clock * 47f) * 0.006f : 0f, sway = m.breathe * 2f + 2f;
            m.Turn(Head, m.hurt * 20f, angry ? 0f : Mathf.Sin(m.clock * 0.6f) * 12f);
            m.Shift(Head, shake, 5f * VbMobModels.Pixel * m.blend);
            m.Shift(Jaw, shake, 0f);
            m.Turn(Body, -m.hurt * 10f);
            float reach = m.pose == VbMobPose.Windup ? -70f : m.pose == VbMobPose.Strike ? -25f : 0f;
            m.Turn(RightArm, -step + reach, 0f, sway);
            m.Turn(LeftArm, step + reach, 0f, -sway);
            m.Turn(RightLeg, step);
            m.Turn(LeftLeg, -step);
        }
    }

    public sealed partial class VbMob
    {
        private const float StareFar = 32f, StareFor = 0.25f;
        private float stared, blinkAt;

        /// <summary>Who looks it into the eyes from here.</summary>
        internal static bool Stares(VbTarget who, Vector3 eyes)
        {
            Vector3 way = eyes - who.head;
            float far = way.magnitude;
            return !who.creative && who.look.sqrMagnitude > 0.5f && far > 0.1f && far < StareFar && Vector3.Dot(who.look.normalized, way / far) > 1f - 0.025f * VbWorld.Cell / far - 0.0008f;
        }

        private void Provoke(int actor)
        {
            grudge = actor;
            angryUntil = VbMobs.Now + VbMobs.Roll(20f, 39f);
            Mark(AngryMark, true);
            thinkAt = 0f;
        }

        /// <summary>What is thrown or shot at it never hits. True, so that nothing is given back.</summary>
        internal bool Dodge(int actor)
        {
            if (Dying)
                return false;
            Provoke(actor);
            Blink(Position, 8f);
            return true;
        }

        private bool Blink(Vector3 around, float far)
        {
            blinkAt = VbMobs.Now + 2f;
            for (int i = 0; i < 16; i++)
            {
                Vector3 at = around + new Vector3(VbMobs.Roll(-far, far), VbMobs.Roll(0f, far * 0.5f), VbMobs.Roll(-far, far));
                if (!VbMobs.Floor(at, 0f, far, out float y))
                    continue;
                at.y = y;
                if (!VbMobs.Fits(at, Sort.height) || VbWorld.Get(VbWorld.CellAt(at + Vector3.up * 0.1f)) != 0)
                    continue;
                Position = at;
                fall = 0f;
                knock = Vector3.zero;
                flung = false;
                return true;
            }
            return false;
        }

        private void TickEnderman(float seconds)
        {
            if (VbMobs.Now >= blinkAt && VbWorld.CellAt(Position + Vector3.up * 0.2f) is Vector3Int feet && (VbWorld.Block(VbWorld.Get(feet)) == VbData.Water || VbRain.Falls(feet)))
            {
                Blink(Position, 8f);
                Hurt(1f, Vector3.zero, null);
                return;
            }
            if (Angry && VbMobs.Now > angryUntil)
            {
                Mark(AngryMark, false);
                hunting = false;
            }
            if (!Angry)
            {
                Vector3 eyes = Position + Vector3.up * (46f * VbMobModels.Pixel);
                bool seen = false;
                foreach (VbTarget one in VbMobs.Targets)
                {
                    if (!Stares(one, eyes) || !VbMobs.Sees(eyes, one.head))
                        continue;
                    seen = true;
                    Face(one.head - Position);
                    if ((stared += seconds) >= StareFor)
                        Provoke(one.actor);
                    break;
                }
                if (seen)
                    return;
                stared = 0f;
                SetPose(VbMobPose.Calm);
                Wander(Sort.speed * 0.35f, seconds);
                return;
            }
            if (Melee(0.7f, 0.25f, 0.8f))
                return;
            if (!hunting)
                Wander(Sort.speed * 0.5f, seconds);
            else if (VbMobs.Now >= blinkAt && (target.head - Position).sqrMagnitude > 36f)
                Blink(target.head, 3f);
            else if (!Touches(target.head, 0.45f))
                Walk(target.head - Position, Sort.speed, seconds, 3f);
            else
                Face(target.head - Position);
        }
    }
}
