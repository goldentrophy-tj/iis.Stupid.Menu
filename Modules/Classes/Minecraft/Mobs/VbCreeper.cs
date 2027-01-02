/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbCreeper.cs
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
    internal static class VbCreeper
    {
        private const int Body = 0, Head = 1, FirstLeg = 2;
        private const float Fuse = 1.4f;
        private static Texture2D pale;

        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "creeper", wide = 64, tall = 32, plain = new Color32(88, 180, 76, 255),
            radius = 0.22f, height = 0.81f, side = 0.13f
        };

        private static void Build(VbMobModels.Shape m)
        {
            // Everything hangs on the body, so it can swell from the ground up
            m.Bone("body", 0f, 0f, 0f);
            m.Box(16, 16, new Vector3(-4f, 6f, -2f), new Vector3(8f, 12f, 4f));
            m.Bone("head", 0f, 18f, 0f, Body);
            m.Box(0, 0, new Vector3(-4f, 18f, -4f), new Vector3(8f, 8f, 8f));
            m.Legs(0, 16, 2f, 4f, -4f, new Vector3(4f, 6f, 4f), parent: Body);
        }

        private static void Pose(VbMobModel m)
        {
            if (m.pose == VbMobPose.Swell && (m.blend <= 0f || pale == null))
                Bleach((Texture2D)m.skin.sharedMaterial.mainTexture);
            if (m.pose == VbMobPose.Swell)
                m.blend = Mathf.Max(Mathf.Min(1f, m.blend), Mathf.Clamp01(m.poseTime / Fuse));
            else if (m.pose != VbMobPose.Dying)
                m.blend = Mathf.MoveTowards(m.blend, 0f, m.delta / Fuse * 2f);
            float swell = m.blend * m.blend * m.blend, shake = 1f + Mathf.Sin(m.clock * 90f) * m.blend * 0.015f;
            m.bones[Body].localScale = new Vector3((1f + swell * 0.4f) * shake, (1f + swell * 0.1f) / shake, (1f + swell * 0.4f) * shake);
            m.Turn(Head, m.breathe * 2f - m.hurt * 14f, Mathf.Sin(m.clock * 0.7f) * 12f * (1f - m.pace) * (1f - m.blend));
            for (int i = 0; i < 4; i++)
                m.Turn(FirstLeg + i, m.Leg(i == 1 || i == 2));

            // The red of a hit goes first
            m.bleached = m.hurt < 1f && m.pose != VbMobPose.Dying && (int)(m.blend * 10f) % 2 == 1 ? pale : null;
            // It blew up, so nothing is left to fall over
            if (m.pose == VbMobPose.Dying && m.blend >= 0.95f)
                m.root.localScale = Vector3.one * 0.001f;
        }

        // A tint only multiplies, so black and pure green would never get white
        private static void Bleach(Texture2D cloth)
        {
            if (pale == null)
                pale = new Texture2D(cloth.width, cloth.height, TextureFormat.RGBA32, false) { name = "iiMenu_VbCreeperWhite", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            else if (pale.width != cloth.width || pale.height != cloth.height)
                pale.Reinitialize(cloth.width, cloth.height);
            Color32[] colors = cloth.GetPixels32();
            for (int i = 0; i < colors.Length; i++)
                colors[i] = Color32.Lerp(colors[i], new Color32(255, 255, 255, 255), 0.7f);
            pale.SetPixels32(colors);
            pale.Apply(false);
        }
    }
}
