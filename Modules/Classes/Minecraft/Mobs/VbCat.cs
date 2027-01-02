/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Mobs/VbCat.cs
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
using System;
using UnityEngine;

namespace iiMenu.Modules.Classes.Minecraft.Mobs
{
    internal static class VbCat
    {
        private const int Body = 0, Head = 1, Tail = 2, Tip = 3, FirstLeg = 4;
        private const float Size = 0.8f, Pixel = VbMobModels.Pixel * Size;

        private static readonly VbMobLook collar = Skin("cat_collar", 0.03f);

        /// <summary>The number of a coat is in Marks.</summary>
        internal static readonly VbMobLook[] Coats = Array.ConvertAll(new[] { "tabby", "tuxedo", "red", "siamese", "british_shorthair", "calico", "persian", "ragdoll", "white", "black", "jellie" }, name => Skin("cat_" + name, 0f));

        internal static readonly VbMobLook Look = Coats[0];

        internal static bool Likes(ushort id) => id == VbData.RawCod || id == VbData.RawSalmon;

        private static VbMobLook Skin(string name, float more) => new VbMobLook
        {
            build = m => Build(m, more), pose = Pose, skin = name, wide = 64, tall = 32, size = Size, plain = new Color32(150, 128, 100, 255),
            radius = 0.18f, height = 0.35f, side = 0.08f, over = more == 0f ? collar : null
        };

        private static void Build(VbMobModels.Shape m, float more)
        {
            m.Bone("body", 0f, 12f, 10f);
            m.Box(20, 0, new Vector3(-2f, -1f, -4f), new Vector3(4f, 16f, 6f), more, turn: new Vector3(90f, 0f, 0f));
            m.Bone("head", 0f, 9f, 9f);
            m.Box(0, 0, new Vector3(-2.5f, 7f, 7f), new Vector3(5f, 4f, 5f), more);
            m.Box(0, 24, new Vector3(-1.5f, 7f, 11f), new Vector3(3f, 2f, 2f), more);
            m.Box(0, 10, new Vector3(1f, 11f, 7f), new Vector3(1f, 1f, 2f), more);
            m.Box(6, 10, new Vector3(-2f, 11f, 7f), new Vector3(1f, 1f, 2f), more);
            m.Bone("tail", 0f, 9f, -8f);
            m.Box(0, 15, new Vector3(-0.5f, 1f, -9f), new Vector3(1f, 8f, 1f), more);
            m.Bone("tail tip", 0f, 4f, -14f);
            m.Box(4, 15, new Vector3(-0.5f, -4f, -15f), new Vector3(1f, 8f, 1f), more);
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? 1.2f : -1.2f;
                m.Bone(i == 0 ? "front right leg" : "front left leg", x, 9.9f, 5f);
                m.Box(40, 0, new Vector3(x - 1f, -0.1f, 3f), new Vector3(2f, 10f, 2f), more);
            }
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? 1.1f : -1.1f;
                m.Bone(i == 0 ? "back right leg" : "back left leg", x, 6f, -5f);
                m.Box(8, 13, new Vector3(x - 1f, 0f, -8f), new Vector3(2f, 6f, 2f), more);
            }
        }

        private static void Pose(VbMobModel m)
        {
            VbMobModels.Wear(m.skin, Coats[Mathf.Min(m.marks >> 8, Coats.Length - 1)]);
            m.over.enabled = (m.marks & VbMob.TameMark) != 0;
            m.blend = Mathf.MoveTowards(m.blend, (m.marks & VbMob.SitMark) != 0 ? 1f : 0f, m.delta * 6f);
            float down = VbMobModel.Ease(m.blend), runs = Mathf.Clamp01(m.speed - 1.4f) * (1f - down), swing = Mathf.Cos(m.stride * 5.3f) * m.pace;
            m.Shift(Body, 0f, down * 4f * Pixel, down * -5f * Pixel);
            m.Turn(Body, down * -45f);
            m.Shift(Head, 0f, down * 3.3f * Pixel, down * -1f * Pixel);
            m.Turn(Head, m.breathe * 2f - m.hurt * 16f, Mathf.Sin(m.clock * 0.6f) * 18f * (1f - m.pace));
            m.Shift(Tail, 0f, down * -8f * Pixel, down * 2f * Pixel);
            m.Turn(Tail, Mathf.Lerp(Mathf.Lerp(51.6f, 90f, runs), 99f, down), 0f, Mathf.Sin(m.clock * 1.3f) * 4f);
            // While it runs the tail is one line, and it lies on the ground when it sits
            m.Shift(Tip, 0f, (runs * 5f - down * 2f) * Pixel, (runs * -2f + down * 0.8f) * Pixel);
            m.Turn(Tip, Mathf.Lerp(Mathf.Lerp(99f + swing * 27f, 90f, runs), 153f, down), 0f, Mathf.Sin(m.clock * 1.3f - 0.8f) * 9f);
            for (int i = 0; i < 4; i++)
            {
                m.Shift(FirstLeg + i, 0f, down * (i < 2 ? -2f : -3f) * Pixel, down * (i < 2 ? 2f : 4f) * Pixel);
                m.Turn(FirstLeg + i, Mathf.Lerp(m.Leg(i == 1 || i == 2), i < 2 ? -9f : -90f, down));
            }
        }
    }

    public sealed partial class VbMob
    {
        private float catsAt;
        internal int Coat => Kind == VbMobKind.Cat ? Marks >> JobShift : 0;

        /// <summary>What only some of a kind have: the coat of a cat and the size of a slime.</summary>
        internal void Vary()
        {
            if (Kind == VbMobKind.Cat)
                Marks = (ushort)(VbMobs.Dice.Next(VbCat.Coats.Length) << JobShift);
            else if (Kind == VbMobKind.Slime)
                Shrink(VbMobs.Dice.Next(3));
        }

        private void TickCat(float seconds)
        {
            if (Sits || Flees(1.3f, seconds) || Tame && Follows(seconds))
                return;
            Wander(Sort.speed * 0.35f, seconds);
        }

        /// <summary>If a cat is this near. Then it is scared for a second.</summary>
        private bool FearsCats(float far)
        {
            if (VbMobs.Now >= catsAt)
            {
                catsAt = VbMobs.Now + 0.5f;
                if (VbMobs.Nearest(VbMobKind.Cat, Position, far) is VbMob cat)
                {
                    scare = cat.Position;
                    scaredUntil = VbMobs.Now + 1f;
                }
            }
            return Scared;
        }
    }

    public static partial class VbMobs
    {
        private static readonly ushort[] gifts = { VbData.RabbitFoot, VbData.RawChicken, VbData.Tuft, VbData.RottenFlesh, VbData.String };

        /// <summary>Everyone slept until the sun came up. Seven of ten cats that are with their owner then bring something.</summary>
        internal static void Morning()
        {
            if (!on || !VbWorld.Hosting)
                return;
            foreach (VbMob cat in All)
                if (cat.Kind == VbMobKind.Cat && cat.Tame && !cat.Sits && !cat.Dying)
                    foreach (VbTarget one in Targets)
                        if (cat.Owns(one.actor) && (one.head - cat.Position).sqrMagnitude < 25f && Chance(0.7f))
                        {
                            int luck = Dice.Next(gifts.Length * 10 + 2);
                            VbWorld.AddDrop(new VbStack(luck < gifts.Length * 10 ? gifts[luck / 10] : VbData.PhantomMembrane), cat.Center);
                        }
        }
    }
}
