/*
 * ii's Stupid Menu  Modules/Categories/Presets.cs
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

using iiMenu.Core;
using iiMenu.Backend;
using iiMenu.Libraries.Interface;
using System;
using System.IO;
using static iiMenu.Modules.Manager;

namespace iiMenu.Modules.Categories
{
    public static class Presets
    {
        #region Methods
        private static void SetCycle(string name, int value)
        {
            Module button = GetIndex(name);
            button.value = value;
            button.onValueChanged();
            Preferences.SaveButton(button);
        }
        public static void LegitimatePreset()
        {
            string[] presetMods = {
                "Joystick Menu",
                "Thin Menu",
                "Disable Enabled GUI",
                "Disable Board Colors",
                "Disable Disconnect Button",
                "Disable Page Buttons",
                "Disable Search Button",
                "Disable Return Button",
                "Hidden on Camera",
                "Hide Notifications on Camera",
                "Hide Text on Camera",
                "Disable FPS Counter",
                "Fix Rig Colors",
            };

            SetCycle("Change Menu Theme", 28);
            SetCycle("Change Page Type", 1);
            SetCycle("Change Font Type", -1);

            Settings.Panic();

            foreach (string mod in presetMods)
                Toggle(mod);

            Notifications.SendFormat("purple", "PRESET", "Legitimate preset enabled successfully.");
        }

        public static void GhostPreset()
        {
            string[] presetMods = {
                $"Ghost {iiMenu.Extensions.Strings.Bracket("green", "A")}",
                $"Invisible {iiMenu.Extensions.Strings.Bracket("green", "B")}",
                $"Noclip {iiMenu.Extensions.Strings.Bracket("green", "T")}",
                "Steam Long Arms",
                "Break Audio Gun",
                "No Finger Movement",
                "Platforms",
                "Change Arm Length"
            };

            Movement.longarmCycle = 2;

            Settings.Panic();

            foreach (string mod in presetMods)
                Toggle(mod);

            Notifications.SendFormat("purple", "PRESET", "Ghost preset enabled successfully.");
        }

        public static void SaveCustomPreset(int id)
        {
            try
            {
                string directory = Path.Combine(PluginInfo.BaseDirectory, "SavedPresets");
                Directory.CreateDirectory(directory);

                string file = Path.Combine(directory, $"Preset_{id}.json");
                File.WriteAllText(file, Preferences.ExportPreset());

                Notifications.SendFormat("purple", "PRESET", "Custom preset saved successfully.");
            }
            catch (Exception ex)
            {
                Logs.LogError($"Failed to save custom preset {id}: {ex}");
                Notifications.SendFormat("red", "ERROR", "Failed to save custom preset.");
            }
        }

        public static void LoadCustomPreset(int id)
        {
            try
            {
                string directory = Path.Combine(PluginInfo.BaseDirectory, "SavedPresets");
                string file = Path.Combine(directory, $"Preset_{id}.json");
                string legacyFile = Path.Combine(directory, $"Preset_{id}.txt");

                if (File.Exists(file))
                    Preferences.ImportFromText(File.ReadAllText(file));
                else if (File.Exists(legacyFile))
                {
                    Settings.LoadPreferencesFromText(File.ReadAllText(legacyFile));
                    File.WriteAllText(file, Preferences.ExportPreset());
                    File.Move(legacyFile, legacyFile + ".migrated");
                    Preferences.Save();
                }
                else
                {
                    Notifications.SendFormat("red", "ERROR", "Custom preset not found.");
                    return;
                }

                Notifications.SendFormat("purple", "PRESET", "Custom preset loaded successfully.");
            }
            catch (Exception ex)
            {
                Logs.LogError($"Failed to load custom preset {id}: {ex}");
                Notifications.SendFormat("red", "ERROR", "Failed to load custom preset.");
            }
        }

        public static void PerformancePreset()
        {
            string[] presetMods = {
                "Disable Enabled GUI",
                "Disable Board Colors",
                "Disable FPS Counter",
                "Low Quality",
                "FPS Boost",
                "Disable Ghostview"
            };

            SetCycle("Change Menu Theme", 30);
            SetCycle("Change Page Type", 1);
            SetCycle("Change Font Type", 0);

            Settings.Panic();

            foreach (string mod in presetMods)
                Toggle(mod);

            Notifications.SendFormat("purple", "PRESET", "Performance preset enabled successfully.");
        }

        public static void SafetyPreset()
        {
            string[] presetMods = {
                "No Finger Movement",
                $"Fake Oculus Menu {iiMenu.Extensions.Strings.Bracket("green", "X")}",
                "Disable Gamemode Buttons",
                "Anti Crash",
                "Anti Moderator",
                $"Anti Report {iiMenu.Extensions.Strings.Bracket("green", "Disconnect")}",
                $"Show Anti Cheat Reports {iiMenu.Extensions.Strings.Bracket("green", "Self")}"
            };

            SetCycle("Change Menu Theme", 33);
            SetCycle("Change Page Type", 1);
            SetCycle("Change Font Type", 0);

            Settings.Panic();

            foreach (string mod in presetMods)
                Toggle(mod);

            Notifications.SendFormat("purple", "PRESET", "Safety preset enabled successfully.");
        }

        public static void SimplePreset()
        {
            string[] presetMods = {
                "Disable Enabled GUI",
                "Accept TOS",
                "PC Button Click"
            };

            SetCycle("Change Page Type", 2);

            foreach (string mod in presetMods)
                Toggle(mod);

            Notifications.SendFormat("purple", "PRESET", "Simple preset enabled successfully.");
        }
        #endregion
    }
}
