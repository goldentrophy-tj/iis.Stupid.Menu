/*
 * ii's Stupid Menu  Frontend/Classes/KeyboardCollider.cs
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

using iiMenu.Core;
using System.Collections.Generic;
using UnityEngine;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Settings;

namespace iiMenu.Frontend.Classes
{
    public class KeyboardKey : MonoBehaviour
    {
        public static readonly Dictionary<string, KeyboardKey> keyLookupDictionary = new Dictionary<string, KeyboardKey>();
        public string key;
        public static float delay;

        public void Start() =>
            keyLookupDictionary[gameObject.name] = this;

        public void OnTriggerEnter(Collider collider)
        {
            if ((collider != lKeyCollider && collider != rKeyCollider) || menu == null || !(Time.time > delay)) return;
            if (!iiMenu.Modules.Manager.GetIndex("Disable Keyboard Delay").enabled)
                delay = Time.time + 0.1f;

            if (doButtonsVibrate)
                References.Tagger.StartVibration(collider == lKeyCollider, References.Tagger.tagHapticStrength / 2f, References.Tagger.tagHapticDuration / 2f);

            References.LocalRig.PlayHandTapLocal(66, collider == lKeyCollider, buttonClickVolume / 10f);
            ButtonCollider.AfterPhysics(() => PressKeyboardKey(key));
        }
    }
}
