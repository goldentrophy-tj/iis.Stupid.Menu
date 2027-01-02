/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbFangs.cs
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
    internal static class VbFangs
    {
        private const int Base = 0, Right = 1, Left = 2;
        // 10 pixels out of the ground and 14 of jaw make it as high as it reaches
        private const float Size = 2.35f, High = 10f * Size * VbMobModels.Pixel;

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "fangs", wide = 64, tall = 32, plain = new Color32(86, 78, 72, 255), size = Size,
            radius = 0.6f, height = 1.8f, end = VbMobEnd.Pops
        };

        private static void Build(VbMobModels.Shape m)
        {
            m.Bone("base", 0f, 10f, 0f);
            m.Box(0, 0, new Vector3(-5f, -2f, -5f), new Vector3(10f, 12f, 10f));
            // The jaws are upside down on the skin
            m.Bone("right jaw", -1.5f, 10f, 0f, Base);
            m.Box(40, 0, new Vector3(-1.5f, 10f, -4f), new Vector3(4f, 14f, 8f), turn: new Vector3(0f, 0f, 180f));
            m.Bone("left jaw", 1.5f, 10f, 0f, Base);
            m.Box(40, 0, new Vector3(-2.5f, 10f, -4f), new Vector3(4f, 14f, 8f), turn: new Vector3(180f, 0f, 0f));
        }

        // The ground breaks up, the jaws come out open, snap shut when they hit, and sink
        private static void Pose(VbMobModel m)
        {
            bool bites = m.pose != VbMobPose.Calm;
            float show = bites ? 1f : VbMobModel.Ease((m.poseTime - 0.3f) * 2f), sink = bites ? VbMobModel.Ease((m.poseTime - 0.7f) * 2.2f) : 0f;
            float up = bites ? Mathf.Lerp(0.5f, 1f, VbMobModel.Ease(m.poseTime * 9f)) : show * 0.5f, wide = bites ? 1f : VbMobModel.Ease(m.poseTime * 5f);
            m.Shift(Base, 0f, High * (up - 1f) + 0.02f - sink * 1.9f);
            m.bones[Base].localScale = new Vector3(wide, 1f, wide);
            float gape = bites ? 63f * (1f - VbMobModel.Ease(m.poseTime * 9f)) : 63f + Mathf.Sin(m.clock * 40f) * 2f;
            m.bones[Right].localScale = m.bones[Left].localScale = Vector3.one * Mathf.Max(0.001f, show);
            m.Turn(Right, 0f, 0f, -gape);
            m.Turn(Left, 0f, 0f, gape);
        }
    }
}
