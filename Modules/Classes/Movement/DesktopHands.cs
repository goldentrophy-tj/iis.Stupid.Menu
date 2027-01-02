/*
 * ii's Stupid Menu  Modules/Classes/Movement/DesktopHands.cs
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

using iiMenu.Modules.Classes.Toys;
using iiMenu.Core;
using iiMenu.Libraries.Controls;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace iiMenu.Modules.Classes.Movement
{
    /// <summary>Puts your hands somewhere while you play without a headset, so mods that read the hands work there too.</summary>
    public static class DesktopHands
    {
        private static readonly Vector3[] restAt = new Vector3[2];
        private static readonly Quaternion[] restTurn = new Quaternion[2];
        private static readonly bool[] held = new bool[2];

        public static bool InVR => XRSettings.isDeviceActive;

        public static bool Key(Key key) => !InVR && Frontend.Settings.menu == null && !Frontend.Keyboard.inTextInput && UnityInput.GetKey(key);

        public static bool Held(bool left) => held[left ? 0 : 1];

        public static void Hold(bool left, Vector3 position, Quaternion rotation)
        {
            int side = left ? 0 : 1;
            Transform hand = ToyPlayer.HandTransform(left);
            if (!held[side])
                hand.GetLocalPositionAndRotation(out restAt[side], out restTurn[side]);
            held[side] = true;
            hand.SetPositionAndRotation(position, rotation);
        }

        public static void Release(bool left)
        {
            int side = left ? 0 : 1;
            if (!held[side])
                return;
            held[side] = false;
            if (References.Player != null)
                ToyPlayer.HandTransform(left).SetLocalPositionAndRotation(restAt[side], restTurn[side]);
        }
    }
}
