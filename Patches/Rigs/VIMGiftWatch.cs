/*
 * ii's Stupid Menu  Patches/Rigs/VIMGiftWatch.cs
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

using HarmonyLib;

namespace iiMenu.Patches.Rigs
{
    [HarmonyPatch(typeof(VRRig), nameof(VRRig.EnableVimGiftWatch))]
    public class VIMGiftWatch
    {
        public static bool enabled;
        private static bool wanted;

        public static void Prefix(ref bool on)
        {
            wanted = on;
            if (enabled)
                on = false;
        }

        public static void SetHidden(bool hidden)
        {
            VRRig rig = VRRig.LocalRig;
            if (hidden && !enabled)
                wanted = rig != null && rig.vimGiftWatch != null && rig.vimGiftWatch.gameObject.activeSelf;

            enabled = hidden;
            if (rig != null)
                rig.EnableVimGiftWatch(wanted);
        }
    }
}
