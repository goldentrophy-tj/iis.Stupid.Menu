/*
 * ii's Stupid Menu  Modules/Classes/Minigames/MiniPause.cs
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

using iiMenu.Modules.Classes.Social;
using iiMenu.Core;
using iiMenu.Libraries.Interface;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.XR;

namespace iiMenu.Modules.Classes.Minigames
{
    /// <summary>Turns off everything that changes how you move while you are in a round, and back on after it. What is saved does not change.</summary>
    public static class MiniPause
    {
        private static readonly string[] categories = { "Movement Mods", "Rig Mods", "Rope Mods" };
        private static readonly string[] others = { "Fortnite Building", "Fortnite Pads", "Cars", "Portal Gun", "Gum-Gum Arms", "Ride Bat", "Ride Firefly", "Infinite Platforms", "Infinite Zipline Uses", "Fast Zipline", "Fast Gliders", "Disable Space Gravity" };
        // They do not help anyone, or break something to turn off halfway
        private static readonly HashSet<string> harmless = new HashSet<string>
        {
            "Timer", "Rumble", "Fake Grey Screen", "Low FPS Movement Fix", "Laggy Rig", "Smooth Rig", "Update Rig", "Face Tracking", "Full Body Tracking", "Semi Full Body", "Static Body Tracking", "Rec Room Body",
            "Ghost Animations", "Minecraft Animations", "Eye Contact"
        };
        // Without a headset these are the only way to get around
        private static readonly HashSet<string> desktop = new HashSet<string> { "WASD Fly", "Walk Simulator", "Human Rig" };

        private static readonly List<Module> paused = new List<Module>();
        private static float checkAt;

        public static bool IsPaused(Module module) => paused.Contains(module);

        internal static void Forget(Module module) => paused.Remove(module);

        /// <summary>On because a setup or a trial turned it on, so it pauses like your own mods but is not saved as on.</summary>
        internal static bool Lent(Module module) => AutoSetups.Holds(module) || ModOfTheDay.Holds(module);

        /// <summary>You still have something on that moves you, so the others get to see that.</summary>
        public static bool Modded => !XRSettings.isDeviceActive && Movers().Any(module => desktop.Contains(module.name));

        private static IEnumerable<Module> Movers()
        {
            foreach (string category in categories)
                foreach (Module module in Manager.modules[category])
                    if (module.enabled && (!module.borrowed || Lent(module)) && module.isTogglable && !module.label && !harmless.Contains(module.name))
                        yield return module;
            foreach (string name in others)
                if (Manager.GetIndex(name) is Module module && module.enabled && (!module.borrowed || Lent(module)))
                    yield return module;
        }

        /// <summary>Call every frame of a round.</summary>
        public static void Hold()
        {
            if (Time.unscaledTime < checkAt)
                return;
            checkAt = Time.unscaledTime + 0.5f;
            Module[] found = Movers().Where(module => XRSettings.isDeviceActive || !desktop.Contains(module.name)).Distinct().ToArray();
            if (found.Length == 0)
                return;
            foreach (Module module in found)
            {
                GunLibrary.Release(module);
                module.enabled = false;
                Run(module, module.disableMethod);
                if (!paused.Contains(module))
                    paused.Add(module);
            }
            Notifications.arraylistVersion++;
            Notifications.SendFormat("yellow", "MINIGAMES", found.Length == 1 ? $"{found[0].name} is paused until the round is over." : $"{found.Length} movement and rig mods are paused until the round is over.");
        }

        public static void Release()
        {
            checkAt = 0f;
            if (paused.Count == 0)
                return;
            foreach (Module module in paused)
            {
                if (module.enabled)
                    continue;
                bool lent = Lent(module);
                module.enabled = true;
                module.borrowed = lent;
                Run(module, module.enableMethod);
            }
            paused.Clear();
            Notifications.arraylistVersion++;
        }

        private static void Run(Module module, Action action)
        {
            try { action?.Invoke(); }
            catch (Exception e) { Logs.LogError($"Error pausing {module.name}: {e}"); }
        }
    }
}
