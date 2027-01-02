/*
 * ii's Stupid Menu  Modules/Categories/Presets.cs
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

using iiMenu.Modules.Classes.Lighting;
using iiMenu.Core;
using UnityEngine;
using iiMenu.Backend;
using iiMenu.Libraries.Interface;
using iiMenu.Modules.Classes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static iiMenu.Modules.Manager;

namespace iiMenu.Modules.Categories
{
    public static class Presets
    {
        #region Shader Presets
        public static readonly string[] ShaderPresetNames = { "None", "Goldentrophy", "Shiny", "Ultra", "Nothing" };

        private static readonly Dictionary<string, object> goldentrophyShaders = new Dictionary<string, object>
        {
            ["Exclude Menu From Shaders"] = false,
            ["Change Lighting Bounce"] = 2,
            ["Change Lighting Reflections"] = 2,
            ["Change Lighting Ray Steps"] = 10,
            ["Change Lighting Aperture"] = 2,
            ["Change Lighting Focus Distance"] = 26,
            ["Change Lighting Exposure"] = 150,
            ["Change Lighting Saturation"] = 110,
            ["Change Shader Sharpness"] = 0,
            ["Change Map Saturation"] = 10,
            ["Change Lighting Reference Finish"] = 37,
            ["Change Lighting Shadow Strength"] = 78,
            ["Change Lighting Shadow Radius"] = 42,
            ["Change Shader Ambient Occlusion"] = 14,
            ["Change Shader Occlusion Radius"] = 6,
            ["Change Shader Sun Shadows"] = 15,
            ["Change Shader Sun Direction"] = 5,
            ["Change Shader Sun Height"] = 15,
            ["Change Shader Subsurface Scattering"] = 8,
            ["Change Shader Rim Light"] = 0,
            ["Change Shader Reflection Stretch"] = 9,
            ["Change Shader Water Reflections"] = 17,
            ["Mirror Floors"] = false,
            ["Change Shader Water Caustics"] = 12,
            ["Disable Water Particles"] = false,
            ["Change Shader Fog"] = 0,
            ["Change Shader Light Shafts"] = 0,
            ["Change Shader Bloom"] = 4,
            ["Change Shader Lens Flare"] = 10,
            ["Change Shader Light Sparkles"] = 3,
            ["Disable Smooth Baked Shadows"] = false,
            ["Bloom Everything Bright"] = true,
            ["ACES Tone Mapping"] = true,
            ["Change Shader Motion Blur"] = 4,
            ["Disable Player Motion Blur"] = false,
            ["Change Shader Normal Mapping"] = 0,
            ["Change Shader Roughness Mapping"] = 0,
            ["Change Shader Slippery Reflections"] = 10,
            ["Disable Custom Rain"] = false,
            ["Rain On Camera"] = true,
            ["Disable Custom Snow"] = false,
            ["Change Shader Sky"] = "Procedural",
            ["Change Shader Sky Rotation"] = 8,
            ["Change Shader Sky Brightness"] = 10,
            ["Change Shader Moonlight"] = 9,
            ["Change Shader Clouds"] = 5,
            ["Change Shader Cloud Speed"] = 10,
            ["Change Shader Stars"] = 10,
            ["Change Shader Star Speed"] = 5,
            ["Change Shader Star Twinkle"] = 10,
            ["Change Shader Sun And Moon Size"] = 10,
            ["Change Shader Sky Glow"] = 10,
            ["Change Shader Moon Phase"] = "Full",
        };

        private static readonly Dictionary<string, object> shinyShaders = new Dictionary<string, object>(goldentrophyShaders)
        {
            ["Change Lighting Reflections"] = 20,
            ["Change Lighting Ray Steps"] = 32,
            ["Change Shader Reflection Stretch"] = 20,
            ["Change Shader Water Reflections"] = 20,
            ["Mirror Floors"] = true,
            ["Change Shader Normal Mapping"] = 6,
            ["Change Shader Roughness Mapping"] = 20,
            ["Change Shader Slippery Reflections"] = 20,
            ["Change Shader Rim Light"] = 10,
            ["Change Shader Bloom"] = 10,
            ["Change Shader Lens Flare"] = 20,
            ["Change Shader Light Sparkles"] = 20,
        };

        private static readonly Dictionary<string, object> ultraShaders = new Dictionary<string, object>(goldentrophyShaders)
        {
            ["Change Shader Sharpness"] = 5,
            ["Change Shader Rim Light"] = 7,
            ["Mirror Floors"] = true,
            ["Change Shader Fog"] = 5,
            ["Change Shader Light Shafts"] = 7,
            ["Change Shader Normal Mapping"] = 10,
            ["Change Shader Roughness Mapping"] = 10,
        };

        // Turns off everything that changes the picture. The sky type goes first, because it decides what the settings after it get.
        private static readonly Dictionary<string, object> nothingShaders = new Dictionary<string, object>
        {
            ["Change Shader Sky Type"] = "None",
            ["Change Shader Sky"] = "Off",
            ["Change Super Secret Shader"] = "None",
            ["Change Lighting Bounce"] = 0,
            ["Change Lighting Reflections"] = 0,
            ["Change Lighting Aperture"] = 0,
            ["Change Lighting Exposure"] = 100,
            ["Change Lighting Saturation"] = 100,
            ["Change Shader Sharpness"] = 0,
            ["Change Map Saturation"] = 10,
            ["Change Lighting Reference Finish"] = 0,
            ["Change Lighting Shadow Strength"] = 0,
            ["Change Shader Ambient Occlusion"] = 0,
            ["Change Shader Sun Shadows"] = 0,
            ["Change Shader Subsurface Scattering"] = 0,
            ["Change Shader Rim Light"] = 0,
            ["Change Shader Water Reflections"] = 0,
            ["Mirror Floors"] = false,
            ["Change Shader Water Caustics"] = 0,
            ["Change Shader Fog"] = 0,
            ["Change Shader Light Shafts"] = 0,
            ["Change Shader Bloom"] = 0,
            ["Change Shader Lens Flare"] = 0,
            ["Change Shader Light Sparkles"] = 0,
            ["Disable Smooth Baked Shadows"] = true,
            ["ACES Tone Mapping"] = false,
            ["Change Shader Motion Blur"] = 0,
            ["Change Shader Normal Mapping"] = 0,
            ["Change Shader Roughness Mapping"] = 0,
            ["Change Shader Slippery Reflections"] = 0,
            ["Disable Custom Rain"] = true,
            ["Rain On Camera"] = false,
            ["Disable Custom Snow"] = true,
        };

        private static readonly Dictionary<string, object>[] shaderPresets = { null, goldentrophyShaders, shinyShaders, ultraShaders, nothingShaders };
        private static readonly string[] shaderSettings = nothingShaders.Keys.Union(goldentrophyShaders.Keys).ToArray();
        private static int shaderPreset;
        private static bool overridingShaders, shadersPending;

        /// <summary>What was changed since the Nothing preset was picked. These settings keep their own value under it.</summary>
        public static readonly HashSet<string> ShaderExtras = new HashSet<string>();
        private static readonly Dictionary<string, object> lastShaderValues = new Dictionary<string, object>();
        public static bool PlainShaders => shaderPresets[shaderPreset] == nothingShaders;

        public static void SetShaderSkyType(int index)
        {
            LightingDriver.SkyType = index == 0 ? null : LightingSkyType.All[index - 1];
            RunShaderSettings();
        }

        public static void SetShaderPreset(int index)
        {
            bool forget = index != shaderPreset && !Preferences.IsApplyingPreferences && ShaderExtras.Count > 0;
            if (forget)
                ShaderExtras.Clear();
            shaderPreset = index;
            lastShaderValues.Clear();
            RunShaderSettings();
            if (forget)
                Preferences.Save();
        }

        // Shader settings call this after every change, so the preset and sky type win over whatever was just set
        public static void OverrideShaders()
        {
            if (shaderPreset != 0 || LightingDriver.SkyType != null)
                RunShaderSettings();
        }

        private static void FindShaderExtras()
        {
            bool found = false;
            foreach (string name in nothingShaders.Keys)
            {
                Module setting = GetIndex(name);
                if (setting == null) continue;

                object value = setting.isTogglable ? setting.enabled : setting.value;
                if (!Preferences.IsApplyingPreferences && lastShaderValues.TryGetValue(name, out object last) && !Equals(value, last))
                    found |= ShaderExtras.Add(name);
                lastShaderValues[name] = value;
            }
            if (found)
                Preferences.Save();
        }

        // Runs every setting with the value of the sky type, then the preset, or its own without either. The settings themselves keep their value and label.
        private static void RunShaderSettings()
        {
            if (overridingShaders) return;
            if (Preferences.IsApplyingPreferences)
            {
                shadersPending = true;
                return;
            }
            ApplyShaderSettings();
        }

        public static void FinishShaderSettings()
        {
            if (!shadersPending) return;
            shadersPending = false;
            ApplyShaderSettings();
        }

        private static void ApplyShaderSettings()
        {
            overridingShaders = true;
            try
            {
                if (PlainShaders)
                    FindShaderExtras();
                foreach (string name in shaderSettings)
                {
                    Module setting = GetIndex(name);
                    if (setting == null) continue;

                    object forced = null;
                    if (!PlainShaders || !ShaderExtras.Contains(name))
                        shaderPresets[shaderPreset]?.TryGetValue(name, out forced);
                    if (LightingDriver.SkyType != null && LightingDriver.SkyType.Settings.TryGetValue(name, out object sky))
                        forced = sky;
                    if (setting.isTogglable)
                    {
                        if (forced is bool on ? on : setting.enabled) setting.enableMethod?.Invoke();
                        else setting.disableMethod?.Invoke();
                        continue;
                    }

                    object value = setting.value;
                    string label = setting.displayName;
                    try
                    {
                        setting.value = forced ?? value;
                        setting.onValueChanged?.Invoke();
                    }
                    finally
                    {
                        setting.value = value;
                        setting.displayName = label;
                    }
                }
            }
            finally { overridingShaders = false; }
        }
        #endregion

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

        private static void AskToApplyConfig(string title, string json) =>
            Frontend.Prompts.Prompt($"Use {title}? This replaces your current mods and settings. A backup is saved first.", ("Yes", () =>
            {
                if (Preferences.ImportShared(json))
                    Notifications.SendFormat("green", "CONFIGS", "Config loaded.");
                else
                    Notifications.SendFormat("red", "ERROR", "That is not a valid config.");
            }), ("No", null));

        public static void CopyConfig()
        {
            GUIUtility.systemCopyBuffer = Preferences.ExportPreset();
            Notifications.SendFormat("green", "CONFIGS", "Copied your config to your clipboard.");
        }

        public static void PasteConfig() => AskToApplyConfig("the config in your clipboard", GUIUtility.systemCopyBuffer);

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
