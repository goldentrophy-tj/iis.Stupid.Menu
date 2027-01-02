/*
 * ii's Stupid Menu  Modules/Classes/Minecraft/Play/VbVillagePlay.cs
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
using iiMenu.Modules.Classes.Minecraft.Mobs;
using iiMenu.Modules.Classes.Toys;
using UnityEngine;
using Random = UnityEngine.Random;

namespace iiMenu.Modules.Classes.Minecraft.Play
{
    /// <summary>What the player does with creatures besides hitting them: feeding, taming, shearing and trading.</summary>
    internal static class VbVillagePlay
    {
        private static ParticleSystem hearts, smoke;
        private static int asked;
        private static float askedAt, beatAt;

        public static void Enable()
        {
            VbVillage.Show = Show;
            for (int i = 0; i < VbMobSort.All.Length; i++)
            {
                int kind = i;
                if (VbData.Item((ushort)(VbData.SpawnEgg + kind)) is VbItem egg)
                    egg.cast = () => Hatch(kind);
            }
        }

        public static void Disable() => VbVillage.Show = (_, __) => { };

        internal static string Hint()
        {
            string hint = null;
            VbPlayer.Facing()?.Ask(VbBag.HeldItem, out hint);
            return hint;
        }

        /// <summary>True when the creature in front of the hand took the press.</summary>
        internal static bool Use()
        {
            VbMob mob = VbPlayer.Facing();
            VbItem held = VbBag.HeldItem;
            VbAsk answer = mob?.Ask(held, out _) ?? VbAsk.No;
            if (answer == VbAsk.No)
                return false;
            if (mob.Kind == VbMobKind.Villager)
                (asked, askedAt) = (mob.Id, Time.time);
            VbAction action = new VbAction { kind = VbAct.UseMob, id = mob.Id, value = held?.id ?? 0, point = mob.Center };
            if (answer == VbAsk.Takes && !VbPlayer.IsCreative)
                action.stack = VbBag.TakeHeld();
            VbWorld.Do(action);
            if (answer == VbAsk.Wears && !VbPlayer.IsCreative)
                VbPlayer.WearTool();
            ToyPlayer.Vibrate(false, 0.6f, 0.05f);
            return true;
        }

        /// <summary>A spawn egg, on the side you point at.</summary>
        private static bool Hatch(int kind)
        {
            if (!VbPlayer.look.any)
                return false;
            Vector3 normal = VbPlayer.look.normal, point = VbPlayer.look.point + new Vector3(normal.x, 0f, normal.z) * VbMobSort.All[kind].radius;
            if (normal.y < -0.5f)
                point.y -= VbMobSort.All[kind].height;
            VbWorld.Do(new VbAction { kind = VbAct.SpawnMob, id = kind, stack = VbPlayer.IsCreative ? default : VbBag.TakeHeld(), point = point });
            ToyPlayer.Vibrate(false, 0.5f, 0.05f);
            return true;
        }

        /// <summary>From the host: the trades of a villager for this player.</summary>
        private static void Show(int actor, VbShop shop)
        {
            if (actor != VbWorld.Me())
                VbNet.Tell(actor, shop);
            else if (!VbHud.Update(shop) && asked == shop.id && Time.time < askedAt + 5f)
            {
                asked = 0;
                VbHud.OpenShop(shop);
            }
        }

        public static void Update()
        {
            bool beat = Time.time >= beatAt;
            if (beat)
                beatAt = Time.time + 0.5f;
            foreach (VbMob mob in VbMobs.All)
            {
                int now = mob.Marks, changed = mob.seenMarks < 0 ? 0 : now ^ mob.seenMarks;
                mob.seenMarks = now;
                if ((changed & now & (VbMob.LoveMark | VbMob.TameMark)) != 0)
                    Puff(ref hearts, VbVillage.HeartPicture, mob, 7);
                else if ((changed & VbMob.RefusedMark) != 0)
                    Puff(ref smoke, VbData.SmokePicture, mob, 7);
                else if (beat && mob.InLove)
                    Puff(ref hearts, VbVillage.HeartPicture, mob, 1);
            }
        }

        private static void Puff(ref ParticleSystem system, int picture, VbMob mob, int count)
        {
            if (!VbTiles.Ready || (mob.Center - ToyPlayer.Head).sqrMagnitude > 400f)
                return;
            float wide = mob.Sort.radius;
            for (int i = 0; i < count; i++)
                VbMusicPlay.Puff(ref system, picture, 200).Emit(new ParticleSystem.EmitParams
                {
                    position = mob.Position + new Vector3(Random.Range(-wide, wide), 0.25f + Random.Range(0f, mob.Sort.height), Random.Range(-wide, wide)), velocity = Vector3.up * 0.25f,
                    startLifetime = 1f, startSize = Random.Range(0.1f, 0.16f), startColor = Color.white
                }, 1);
        }
    }
}
