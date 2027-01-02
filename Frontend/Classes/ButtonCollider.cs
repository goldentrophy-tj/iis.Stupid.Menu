/*
 * ii's Stupid Menu  Frontend/Classes/ButtonCollider.cs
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

using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using UnityEngine;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Settings;
using static iiMenu.Modules.Manager;
using Random = UnityEngine.Random;

namespace iiMenu.Frontend.Classes
{
    public class ButtonCollider : MonoBehaviour
    {
        public string relatedText;
        public string settingsFor;
        public string favoriteFor;
        public string bindFor;
        public string dropdownFor;
        public bool dropdownClose;

        public bool incremental;
        public bool positive;

        // Set by Menu.AddButton. Optimized Loading uses these to recolor a button in place instead of rebuilding the menu.
        public bool tracked;
        public int buttonIndex;
        public iiMenu.Frontend.Colors.ExtGradient appliedColors;
        public iiMenu.Frontend.Colors.ExtGradient templateColors;

        private static readonly Queue<Action> touches = new Queue<Action>();

        // Unity refuses DestroyImmediate inside a physics callback, so mods turned off by a touch would keep their objects
        public static void AfterPhysics(Action touch) => touches.Enqueue(touch);

        public static void RunTouches()
        {
            while (touches.Count > 0)
                try { touches.Dequeue()(); }
                catch (Exception e) { iiMenu.Core.Logs.LogError($"Error with a button: {e}"); }
        }

        private static (string, string, string, string, string, bool) held;
        private static float heldAt = -1f;

        // A press rebuilds the menu under the finger, and the new button must not take the same touch as another press
        private bool Hold(Collider collider)
        {
            if (collider != buttonCollider && collider != lKeyCollider && collider != rKeyCollider)
                return false;
            var me = (relatedText, settingsFor, favoriteFor, bindFor, dropdownFor, positive);
            bool still = held.Equals(me) && Time.fixedTime - heldAt < Time.fixedDeltaTime * 1.5f;
            (held, heldAt) = (me, Time.fixedTime);
            return still;
        }

        public void OnTriggerStay(Collider collider) => Hold(collider);

        public void OnTriggerEnter(Collider collider)
        {
            if (!Hold(collider))
                AfterPhysics(() => Touch(collider));
        }

        public void Touch(Collider collider)
        {
            if (collider == null)
                return;
            if (!(Time.time > buttonCooldown) ||
                (collider != buttonCollider && collider != lKeyCollider && collider != rKeyCollider) || joystickMenu ||
                menu == null) return;
            Press(false, collider.transform.parent == iiMenu.Core.References.LeftHand);
        }

        public void Press(bool fromRay = false, bool? leftHand = null)
        {
            if (menu == null || Time.time <= buttonCooldown) return;
            buttonCooldown = Time.time + Mathf.Max(buttonPressDelay, Time.smoothDeltaTime * 1.5f);
            if (relatedText != "Global Return" && relatedText != "Global Home")
                Sounds.Play(Sounds.DefaultSounds["Button"], buttonText: relatedText, overlapHand: leftHand.HasValue, leftOverlap: leftHand ?? false);

            if (annoyingMode)
            {
                if (Random.Range(1, 5) == 2)
                {
                    Notifications.Send("Error");
                    return;
                }
            }

            if (!string.IsNullOrEmpty(settingsFor))
            {
                Modules.Categories.Settings.OpenSettingsFor(settingsFor);
                return;
            }

            if (!string.IsNullOrEmpty(favoriteFor))
            {
                if (!favorites.Remove(favoriteFor))
                    favorites.Add(favoriteFor);

                Backend.Preferences.Save();
                iiMenu.Frontend.Core.ReloadMenu();
                return;
            }

            if (!string.IsNullOrEmpty(bindFor))
            {
                Modules.Categories.Settings.OpenBindMenu(bindFor);
                return;
            }

            if (!string.IsNullOrEmpty(dropdownFor))
            {
                Modules.Categories.Settings.OpenDropdownFor(dropdownFor);
                return;
            }

            if (dropdownClose)
            {
                Modules.Categories.Settings.CloseDropdownButton();
                return;
            }

            if (incremental)
                ToggleIncremental(relatedText, positive, ignoreForce: fromRay);
            else
                Toggle(relatedText, true, fromRay);
        }
    }
}
