/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbSheep.cs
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
    internal static class VbSheep
    {
        private const int Body = 0, Head = 1, FirstLeg = 2;

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = m => Build(m, false), pose = Pose, skin = "sheep", wide = 64, tall = 32, plain = new Color32(222, 190, 170, 255),
            radius = 0.25f, height = 0.65f, side = 0.15f,
            over = new VbMobLook { build = m => Build(m, true), skin = "sheep_fur", wide = 64, tall = 32, plain = new Color32(236, 236, 236, 255) }
        };

        private static void Build(VbMobModels.Shape m, bool fur)
        {
            m.Bone("body", 0f, 12f, -7f);
            m.Box(28, 8, new Vector3(-4f, 7f, -3f), new Vector3(8f, 16f, 6f), fur ? 1.75f : 0f, turn: new Vector3(90f, 0f, 0f));
            m.Bone("head", 0f, 18f, 8f, Body);
            m.Box(0, 0, new Vector3(-3f, 16f, 6f), new Vector3(6f, 6f, fur ? 6f : 8f), fur ? 0.6f : 0f);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? 3f : -3f, z = i < 2 ? 5f : -7f;
                m.Bone((i < 2 ? "front " : "back ") + (x > 0f ? "right leg" : "left leg"), x, 12f, z);
                m.Box(0, 16, new Vector3(x - 2f, fur ? 6f : 0f, z - 2f), new Vector3(4f, fur ? 6f : 12f, 4f), fur ? 0.5f : 0f);
            }
        }

        private static void Pose(VbMobModel m)
        {
            m.over.enabled = (m.marks & VbMob.ShornMark) == 0;
            m.blend = Mathf.MoveTowards(m.blend, m.pose == VbMobPose.Feed ? 1f : 0f, m.delta * 5f);
            float down = VbMobModel.Ease(m.blend), calm = 1f - down;
            m.Turn(Body, -m.hurt * 6f);
            m.Shift(Head, 0f, down * -9f * VbMobModels.Pixel);
            m.Turn(Head, m.breathe * 2.5f * calm + down * (36f + Mathf.Sin(m.clock * 28.7f) * 12.5f) - m.hurt * 16f, Mathf.Sin(m.clock * 0.6f) * 16f * calm);
            for (int i = 0; i < 4; i++)
                m.Turn(FirstLeg + i, m.Leg(i == 1 || i == 2));
        }
    }

    public sealed partial class VbMob
    {
        private const float GrazeTime = 2f;

        private static bool Grass(Vector3Int cell) => VbWorld.Block(VbWorld.Get(cell)) == VbData.MossLoam || VbWorld.Get(cell) == 0 && VbWorld.MapHas(cell, VbData.MossLoam);

        // It eats about once in 50 seconds and a lamb every 2.5, but only on grass
        private void TickSheep(float seconds)
        {
            if (Scared)
            {
                Flee(Sort.speed * 2.2f, seconds);
                return;
            }
            Vector3Int under = VbWorld.CellAt(Position + Vector3.down * 0.1f);
            if (Pose == VbMobPose.Feed)
            {
                if (PoseTime < GrazeTime)
                    return;
                SetPose(VbMobPose.Calm);
                nextAct = 0f;
                if (!Grass(under))
                    return;
                if (VbWorld.Block(VbWorld.Get(under)) == VbData.MossLoam)
                    VbWorld.Set(under, VbData.Loam);
                Mark(ShornMark, false);
                if (Baby)
                    grownAt -= 60f;
            }
            if (nextAct == 0f)
                nextAct = VbMobs.Now + (Baby ? VbMobs.Roll(0.5f, 5f) : VbMobs.Roll(5f, 95f));
            if (grounded && VbMobs.Now > nextAct)
            {
                nextAct = 0f;
                if (Grass(under))
                    SetPose(VbMobPose.Feed);
            }
            else
                Wander(Sort.speed, seconds);
        }
    }
}
