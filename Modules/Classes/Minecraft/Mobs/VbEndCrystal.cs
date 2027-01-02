/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbEndCrystal.cs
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
    internal static class VbEndCrystal
    {
        internal static readonly VbMobLook Look = new VbMobLook
        {
            build = Build, pose = Pose, skin = "end_crystal", eyes = "end_crystal_eyes", wide = 64, tall = 32, plain = new Color32(190, 120, 200, 255),
            radius = 0.35f, height = 1f, end = VbMobEnd.Pops
        };

        private static void Build(VbMobModels.Shape m)
        {
            m.Bone("base", 0f, 0f, 0f);
            m.Box(0, 16, new Vector3(-6f, 0f, -6f), new Vector3(12f, 4f, 12f));
            m.Bone("outer", 0f, 17f, 0f);
            m.Box(0, 0, new Vector3(-4f, 13f, -4f), new Vector3(8f, 8f, 8f), 3f);
            m.Bone("inner", 0f, 17f, 0f);
            m.Box(0, 0, new Vector3(-4f, 13f, -4f), new Vector3(8f, 8f, 8f), 1.2f);
            m.Bone("core", 0f, 17f, 0f);
            m.Box(32, 0, new Vector3(-4f, 13f, -4f), new Vector3(8f, 8f, 8f), -1f);
        }

        private static void Pose(VbMobModel m)
        {
            float up = Mathf.Sin(m.clock * 2f) * 0.05f, turn = m.clock * 60f;
            for (int i = 1; i <= 3; i++)
            {
                m.Shift(i, 0f, up);
                m.bones[i].localRotation = Quaternion.Euler(0f, i == 2 ? -turn : turn, 0f) * Quaternion.Euler(45f + i * 20f, 0f, 35f);
            }
        }
    }

    public sealed partial class VbMob
    {
        internal const float HealFar = 16f;
        private VbMob healer;

        /// <summary>The crystal that heals the dragon at this place, which is the nearest one.</summary>
        internal static VbMob HealerAt(Vector3 at)
        {
            VbMob best = null;
            float near = HealFar * HealFar;
            foreach (VbMob mob in VbMobs.All)
                if (mob.Kind == VbMobKind.EndCrystal && !mob.Dying && (mob.Center - at).sqrMagnitude is float away && away < near)
                    (best, near) = (mob, away);
            return best;
        }

        private void Heal(float seconds)
        {
            // It hurts to lose the one that heals it right now
            VbMob before = healer;
            healer = HealerAt(Center);
            if (before != null && before.Dying)
                Hurt(20f, Vector3.zero, null);
            else if (healer != null && !Dying)
                Health = Mathf.Min(Most, Health + 2f * seconds);
        }

        private void Burst()
        {
            stage = 1;
            VbWorld.Explode(Center, 6f, 20f);
        }
    }
}
