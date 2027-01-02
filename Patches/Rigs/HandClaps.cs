/*
 * ii's Stupid Menu  Patches/Rigs/HandClaps.cs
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

using iiMenu.Modules.Classes.Haptics;
using HarmonyLib;
using iiMenu.Modules.Classes;
using TagEffects;

namespace iiMenu.Patches.Rigs
{
    [HarmonyPatch(typeof(HandEffectsTrigger), nameof(HandEffectsTrigger.PlayHandEffects))]
    public class HandClaps
    {
        public static void Postfix(HandEffectsTrigger __instance, TagEffectsLibrary.EffectType effectType, IHandEffectsTrigger other)
        {
            if (__instance.rig != null && __instance.rig.isOfflineVRRig)
                HapticSuit.Clap(!__instance.rightHand, effectType);
            else if (other?.Rig != null && other.Rig.isOfflineVRRig)
                HapticSuit.Clap(!other.RightHand, effectType);
        }
    }
}
