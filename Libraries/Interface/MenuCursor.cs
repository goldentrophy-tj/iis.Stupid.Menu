/*
 * ii's Stupid Menu  Libraries/Interface/MenuCursor.cs
 * A mod menu for Gorilla Tag with over 2000+ mods
 *
 * Copyright (C) 2026  Goldentrophy Software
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

using System.Collections.Generic;
using UnityEngine;

namespace iiMenu.Libraries.Interface
{
    public static class MenuCursor
    {
        private static readonly HashSet<object> owners = new HashSet<object>();
        private static CursorLockMode previousLock;
        private static bool previousVisible;

        public static void Hide(object owner)
        {
            if (owners.Count == 0)
            {
                previousLock = Cursor.lockState;
                previousVisible = Cursor.visible;
            }

            owners.Add(owner);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = false;
        }

        public static void Restore(object owner)
        {
            if (!owners.Remove(owner) || owners.Count > 0)
                return;

            Cursor.lockState = previousLock;
            Cursor.visible = previousVisible;
        }
    }
}
