/*
 * ii's Stupid Menu  Modules/Manager.cs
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

using GorillaLocomotion;
using GorillaTagScripts.ObstacleCourse;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using iiMenu.Backend;
using iiMenu.Core;
using iiMenu.Extensions;
using iiMenu.Frontend.Classes;
using iiMenu.Frontend.Colors;
using iiMenu.Frontend.Resources;
using iiMenu.Libraries.Audio;
using iiMenu.Libraries.Controls;
using iiMenu.Libraries.Core;
using iiMenu.Libraries.Entities;
using iiMenu.Libraries.Holdables;
using iiMenu.Libraries.Interface;
using iiMenu.Libraries.Language;
using iiMenu.Libraries.Networking;
using iiMenu.Modules.Categories;
using iiMenu.Modules.Categories.Gamemode;
using iiMenu.Modules.Classes;
using iiMenu.Modules.Categories.Regional;
using iiMenu.Patches.Building;
using iiMenu.Patches.Economics;
using iiMenu.Patches.Events;
using iiMenu.Patches.Gadgets;
using iiMenu.Patches.Interface;
using iiMenu.Patches.Locomotion;
using iiMenu.Patches.Netcode;
using iiMenu.Patches.Rigs;
using iiMenu.Patches.Safety.AntiBan;
using iiMenu.Patches.Safety.AntiCheat;
using iiMenu.Patches.Safety.AntiCrash;
using iiMenu.Patches.Safety.AntiGhost;
using iiMenu.Patches.Safety.Telemetry;
using iiMenu.Patches.Tagging;
using iiMenu.Patches.Terms;
using iiMenu.Patches.Voice;
using iiMenu.Patches.Weapons;
using System;
using System.Collections.Generic;
using Valve.Newtonsoft.Json;
using UnityEngine.Networking;
using System.Collections;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using static iiMenu.Backend.Preferences;
using static iiMenu.Core.Instance;
using static iiMenu.Extensions.Colors;
using static iiMenu.Extensions.GameObj;
using static iiMenu.Extensions.Players;
using static iiMenu.Extensions.Random;
using static iiMenu.Extensions.Strings;
using static iiMenu.Frontend.Core;
using static iiMenu.Frontend.Keyboard;
using static iiMenu.Frontend.Prompts;
using static iiMenu.Frontend.Resources.Fonts;
using static iiMenu.Frontend.Settings;
using static iiMenu.Libraries.Audio.Transcription;
using static iiMenu.Libraries.Controls.Controllers;
using static iiMenu.Libraries.Networking.LocalPlayer;
using static iiMenu.Libraries.Networking.Rooms;
using static iiMenu.Modules.Categories.Settings;
using static iiMenu.Modules.Classes.GunLibrary;
using Audio = iiMenu.Modules.Categories.Sound.Audio;
using Microphone = iiMenu.Modules.Categories.Sound.Microphone;
using Random = UnityEngine.Random;
using Room = iiMenu.Modules.Categories.Room;
using Security = iiMenu.Core.Security;
using Soundboard = iiMenu.Modules.Categories.Sound.Soundboard;
using MidiPlayer = iiMenu.Modules.Categories.Sound.MidiPlayer;
using Piano = iiMenu.Modules.Categories.Sound.Piano;
using TextMeshPro = TMPro.TextMeshPro;

namespace iiMenu.Modules
{
    using Cosmetics = iiMenu.Libraries.Entities.Cosmetics;
    using Critters = iiMenu.Libraries.Entities.Critters;
    [HarmonyPatch(typeof(GTPlayer), nameof(GTPlayer.LateUpdate))]
    public static class Manager
    {
        public static Dictionary<string, Module[]> modules = new Dictionary<string, Module[]>
        {
            ["Main"] = new[]
            {
                new Module { name = "Join Discord", method = Important.JoinDiscord, isTogglable = false, toolTip = "Invites you to join the <b>iiDk²</b> Discord server.", legal = true},

                new Module { name = "Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Opens the settings tab.", legal = true},
                new Module { name = "Friends", method =() => CurrentCategoryName = "Friends", isTogglable = false, toolTip = "Opens the friends tab.", legal = true},
                new Module { name = "Players", method = Modules.Categories.Settings.PlayersTab, isTogglable = false, toolTip = "Opens the players tab.", legal = true},
                new Module { name = "Favorite Mods", method =() => CurrentCategoryName = "Favorite Mods", isTogglable = false, toolTip = "Opens your favorite mods. Favorite mods with left grip.", legal = true},
                new Module { name = "Enabled Mods", method =() => CurrentCategoryName = "Enabled Mods", isTogglable = false, toolTip = "Shows all mods you have enabled.", legal = true},
                new Module { name = "New Mods", method =() => CurrentCategoryName = "New Mods", isTogglable = false, toolTip = "Shows unused mods that still have the New label.", legal = true},
                new Module { name = "Room Mods", method =() => CurrentCategoryName = "Room Mods", isTogglable = false, toolTip = "Opens the room mods.", legal = true},
                new Module { name = "Important Mods", method =() => CurrentCategoryName = "Important Mods", isTogglable = false, toolTip = "Opens the important mods.", legal = true},
                new Module { name = "Safety Mods", method =() => CurrentCategoryName = "Safety Mods", isTogglable = false, toolTip = "Opens the safety mods.", legal = true},
                new Module { name = "Movement Mods", method =() => CurrentCategoryName = "Movement Mods", isTogglable = false, toolTip = "Opens the movement mods."},
                new Module { name = "Rig Mods", method =() => CurrentCategoryName = "Rig Mods", isTogglable = false, toolTip = "Opens the rig mods."},
                new Module { name = "Gamemode Mods", method =() => CurrentCategoryName = "Gamemode Mods", isTogglable = false, toolTip = "Opens the gamemode mods."},
                new Module { name = "Visual Mods", method =() => CurrentCategoryName = "Visual Mods", isTogglable = false, toolTip = "Opens the visual mods.", legal = true},
                new Module { name = "Fun Mods", method =() => CurrentCategoryName = "Fun Mods", isTogglable = false, toolTip = "Opens the fun mods.", legal = true},
                new Module { name = "Seasonal Mods", method =() => CurrentCategoryName = "Seasonal Mods", isTogglable = false, toolTip = "Opens the seasonal mods."},
                new Module { name = "Regional Mods", method =() => CurrentCategoryName = "Regional Mods", isTogglable = false, toolTip = "Opens the regional mods."},
                new Module { name = "Holdable Mods", method =() => CurrentCategoryName = "Holdable Mods", isTogglable = false, toolTip = "Opens the holdable mods."},
                new Module { name = "Identity & Cosmetic Mods", method =() => CurrentCategoryName = "Identity & Cosmetic Mods", isTogglable = false, toolTip = "Opens the identity and cosmetic mods."},
                new Module { name = "Sound Mods", method =() => CurrentCategoryName = "Sound Mods", isTogglable = false, toolTip = "Opens the sound mods."},
                new Module { name = "Projectile Mods", method =() => CurrentCategoryName = "Projectile Mods", isTogglable = false, toolTip = "Opens the projectile mods."},
                new Module { name = "Building Block Mods", method =() => CurrentCategoryName = "Building Block Mods", isTogglable = false, toolTip = "Opens the building block mods."},
                new Module { name = "Entity Mods", method =() => CurrentCategoryName = "Entity Mods", isTogglable = false, toolTip = "Opens the entity mods."},

                new Module { name = "Overpowered Mods", method =() => CurrentCategoryName = "Overpowered Mods", isTogglable = false, toolTip = "Opens the overpowered mods."},
                new Module { name = "Experimental Mods", method =() => CurrentCategoryName = "Experimental Mods", isTogglable = false, toolTip = "Opens the experimental mods.", legal = true},
                new Module { name = "Detected Mods", displayName = "<color=red>Detected Mods</color>", method = Detected.EnterDetectedTab, isTogglable = false, toolTip = "Opens the detected mods."},
                new Module { name = "Legacy Mods", displayName = "<color=orange>Legacy Mods</color>", method = EnterLegacyTab, isTogglable = false, toolTip = "Opens the legacy mods."},

                new Module { name = "Achievements", method = Achievements.LoadTab, isTogglable = false, toolTip = "Opens the achievements page.", legal = true},
                new Module { name = "Credits", method =() => CurrentCategoryName = "Credits", isTogglable = false, toolTip = "Opens the credits page.", legal = true},
                new Module { name = "Patreon Mods", method = Patreon.OpenMods, isTogglable = false, toolTip = "Opens the patreon mods. Asks you to log in with Discord first.", legal = true}
            },

            ["Settings"] = new[]
            {
                new Module { name = "Exit Settings", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},

                new Module { name = "Menu Settings", method =() => CurrentCategoryName = "Menu Settings", isTogglable = false, toolTip = "Opens the settings for the menu.", legal = true},
                new Module { name = "Category Settings", method = Modules.Categories.Settings.CategorySettings, isTogglable = false, toolTip = "Opens the settings for the categories.", legal = true},

                new Module { name = "Keybind Settings", method =() => CurrentCategoryName = "Keybind Settings", isTogglable = false, toolTip = "Opens the settings for the keybinds.", legal = true},
                new Module { name = "Rebind Settings", method =() => CurrentCategoryName = "Rebind Settings", isTogglable = false, toolTip = "Opens the settings for rebinds.", legal = true},
                new Module { name = "Friend Settings", method =() => CurrentCategoryName = "Friend Settings", isTogglable = false, toolTip = "Opens the settings for the friend system.", legal = true},
                new Module { name = "Plugin Settings", method =() => CurrentCategoryName = "Plugin Settings", isTogglable = false, toolTip = "Opens the settings for the plugins.", legal = true},
                new Module { name = "Script Settings", method =() => CurrentCategoryName = "Script Settings", isTogglable = false, toolTip = "Opens the settings for the scripts.", legal = true},

                new Module { name = "Soundboard Settings", method =() => CurrentCategoryName = "Soundboard Settings", isTogglable = false, toolTip = "Opens the settings for the soundboard."},
                new Module { name = "Room Settings", method =() => CurrentCategoryName = "Room Settings", isTogglable = false, toolTip = "Opens the settings for the room mods.", legal = true},
                new Module { name = "Safety Settings", method =() => CurrentCategoryName = "Safety Settings", isTogglable = false, toolTip = "Opens the settings for the safety mods."},
                new Module { name = "Movement Settings", method =() => CurrentCategoryName = "Movement Settings", isTogglable = false, toolTip = "Opens the settings for the movement mods."},
                new Module { name = "Rig Settings", method =() => CurrentCategoryName = "Rig Settings", isTogglable = false, toolTip = "Opens the settings for the rig mods."},
                new Module { name = "Advantage Settings", method =() => CurrentCategoryName = "Advantage Settings", isTogglable = false, toolTip = "Opens the settings for the advantage mods.", legal = true},
                new Module { name = "Visual Settings", method =() => CurrentCategoryName = "Visual Settings", isTogglable = false, toolTip = "Opens the settings for the visual mods.", legal = true},
                new Module { name = "Fun Settings", method =() => CurrentCategoryName = "Fun Settings", isTogglable = false, toolTip = "Opens the settings for the fun mods.", legal = true},
                new Module { name = "Holdable Settings", method =() => CurrentCategoryName = "Holdable Settings", isTogglable = false, toolTip = "Opens the settings for the holdable mods."},
                new Module { name = "Entity & Gadget Settings", method =() => CurrentCategoryName = "Entity & Gadget Settings", isTogglable = false, toolTip = "Opens the settings for the entity and gadget mods."},
                new Module { name = "Identity & Cosmetic Settings", method =() => CurrentCategoryName = "Identity & Cosmetic Settings", isTogglable = false, toolTip = "Opens the settings for the identity and cosmetic mods."},
                new Module { name = "Overpowered Settings", method =() => CurrentCategoryName = "Overpowered Settings", isTogglable = false, toolTip = "Opens the settings for the overpowered mods."},
                new Module { name = "Detected Settings", method =() => CurrentCategoryName = "Detected Settings", isTogglable = false, toolTip = "Opens the settings for the detected mods."},
                new Module { name = "Projectile Settings", method =() => CurrentCategoryName = "Projectile Settings", isTogglable = false, toolTip = "Opens the settings for the projectiles."},
            },

            ["Menu Settings"] = new[]
            {
                new Module { name = "Exit Menu Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings menu.", legal = true },
                new Module { name = "Menu Functionality Settings", displayName = "Menu Functionality", method =() => CurrentCategoryName = "Menu Functionality Settings", isTogglable = false, toolTip = "Opens the Menu Functionality settings.", legal = true },
                new Module { name = "Menu Layout Settings", displayName = "Menu Layout", method =() => CurrentCategoryName = "Menu Layout Settings", isTogglable = false, toolTip = "Opens the Menu Layout settings.", legal = true },
                new Module { name = "Menu Theme Settings", displayName = "Menu Theme", method =() => CurrentCategoryName = "Menu Theme Settings", isTogglable = false, toolTip = "Opens the Menu Theme settings.", legal = true },
                new Module { name = "Menu Effects Settings", displayName = "Menu Effects", method =() => CurrentCategoryName = "Menu Effects Settings", isTogglable = false, toolTip = "Opens the Menu Effects settings.", legal = true },
                new Module { name = "Menu Interface Settings", displayName = "Menu Interface", method =() => CurrentCategoryName = "Menu Interface Settings", isTogglable = false, toolTip = "Opens the Menu Interface settings.", legal = true },
                new Module { name = "Menu Notification Settings", displayName = "Menu Notifications", method =() => CurrentCategoryName = "Menu Notification Settings", isTogglable = false, toolTip = "Opens the Menu Notifications settings.", legal = true },
                new Module { name = "Menu Sound Settings", displayName = "Menu Sounds", method =() => CurrentCategoryName = "Menu Sound Settings", isTogglable = false, toolTip = "Opens the Menu Sounds settings.", legal = true },
                new Module { name = "Menu Gun Settings", displayName = "Menu Guns", method =() => CurrentCategoryName = "Menu Gun Settings", isTogglable = false, toolTip = "Opens the Menu Guns settings.", legal = true },
                new Module { name = "Voice & AI Settings", displayName = "Voice & AI", method =() => CurrentCategoryName = "Voice & AI Settings", isTogglable = false, toolTip = "Opens the Voice & AI settings.", legal = true },
                new Module { name = "Menu Advanced Settings", displayName = "Menu Advanced", method =() => CurrentCategoryName = "Menu Advanced Settings", isTogglable = false, toolTip = "Opens the Menu Advanced settings.", legal = true },
                new Module { name = "Menu Presets", method =() => CurrentCategoryName = "Menu Presets", isTogglable = false, toolTip = "Opens the page of presets."},
            },

            ["Menu Functionality Settings"] = new[]
            {
                new Module { name = "Exit Menu Functionality Settings", method =() => CurrentCategoryName = "Menu Settings", isTogglable = false, toolTip = "Returns you back to the menu settings.", legal = true },
                new Module { name = "Right Hand", enableMethod = Modules.Categories.Settings.RightHand, disableMethod = Modules.Categories.Settings.LeftHand, toolTip = "Puts the menu on your right hand.", legal = true},
                new Module { name = "Both Hands", enableMethod =() => bothHands = true, disableMethod =() => bothHands = false, toolTip = "Puts the menu on your both of your hands.", legal = true},
                new Module { name = "Menu Networking", enableMethod =() => MenuNetworking.Enabled = true, disableMethod =() => MenuNetworking.Enabled = false, toolTip = "Shares your open menu with other menu users and shows theirs on their hands.", legal = true},
                new Module { name = "Remember Last Category", enableMethod = Modules.Categories.Settings.EnableRememberLastCategory, disableMethod = Modules.Categories.Settings.DisableRememberLastCategory, toolTip = "Reopens the category you last had open the next time you launch the menu.", legal = true},
                new Module { name = "Disable Menu Indicators", enableMethod =() => MenuNetworking.IndicatorsEnabled = false, disableMethod =() => MenuNetworking.IndicatorsEnabled = true, toolTip = "Disables the rocking icon that appears above the head of people sharing their menu through Menu Networking."},
                new Module { name = "Disable Bridge Menus", enableMethod =() => ExternalMenus.BridgesEnabled = false, disableMethod =() => ExternalMenus.BridgesEnabled = true, toolTip = "Stops the menu from adding itself to other menus like Computer Interface and BananaOS.", legal = true},
                new Module { name = "One Handed Menu", enableMethod =() => oneHand = true, disableMethod =() => oneHand = false, toolTip = "Makes the menu open in front of you, so you can use it with one hand.", legal = true},
                new Module { name = "Joystick Menu", enableMethod =() => joystickMenu = true, disableMethod = Modules.Categories.Settings.JoystickMenuOff, toolTip = "Makes the menu into something like Colossal, click your joysticks to open, joysticks to move between mods and pages, and click your left joystick to toggle a mod.", legal = true},
                new Module { name = "Gamepad Support", toolTip = "Lets you use a controller (Xbox, PlayStation, Steam Deck and others) with the menu and mods. The menu works like Joystick Menu: click the right stick to open, use the left stick or d-pad to move, click the left stick to toggle, and hold the left trigger while toggling to decrease. Face buttons, triggers, bumpers and stick clicks act as the matching VR controller buttons.", legal = true},
                new Module { name = "Physical Menu", enableMethod = Modules.Categories.Settings.PhysicalMenuOn, disableMethod = Modules.Categories.Settings.PhysicalMenuOff, toolTip = "Freezes the menu in world space.", legal = true},
                new Module { name = "Bark Menu", enableMethod =() => barkMenu = true, disableMethod =() => barkMenu = false, toolTip = "Allows you to spawn the menu similar to bark by banging on your chest.", legal = true},
                new Module { name = "Throwable Ring Menu", aliases = new[] { "Ring Menu" }, enableMethod =() => ringMenu = true, disableMethod =() => { ringMenu = false; Frontend.VR.CloseRingMenu(); }, toolTip = "Hold your menu button to get a ring, then throw it. The menu opens where it lands. Press the button again to close it.", legal = true},
                new Module { name = "Wrist Menu", enableMethod =() => wristMenu = true, disableMethod =() => wristMenu = false, toolTip = "Turns the menu into a weird wrist watch, click your hand to open it.", legal = true},
                new Module { name = "Watch Menu", enableMethod = Modules.Categories.Settings.WatchMenuOn, method = Modules.Categories.Settings.CheckWatchMenu, disableMethod = Modules.Categories.Settings.WatchMenuOff, toolTip = "Turns the menu into a watch, click your joystick to toggle, and move your joystick to select a mod."},
                new Module { name = "Flip Menu", enableMethod =() => flipMenu = true, disableMethod =() => flipMenu = false, toolTip = "Flips the menu to the back of your hand.", legal = true},
                new Module { name = "Smooth Menu Position", enableMethod =() => smoothMenuPosition = true, disableMethod =() => smoothMenuPosition = false, toolTip = "Smoothes the menu's position.", legal = true},
                new Module { name = "Smooth Menu Rotation", enableMethod =() => smoothMenuRotation = true, disableMethod =() => smoothMenuRotation = false, toolTip = "Smoothes the menu's rotation.", legal = true},
                new Module { name = "Freeze Player in Menu", method = Modules.Categories.Settings.FreezePlayerInMenu, enableMethod =() => closePosition = References.Rigidbody.transform.position, toolTip = "Freezes your character when inside the menu.", legal = true},
                new Module { name = "Freeze Rig in Menu", displayName = "Ghost Rig in Menu", method = Modules.Categories.Settings.FreezeRigInMenu, disableMethod = Rig.EnableRig, toolTip = "Freezes your rig when inside the menu.", legal = true},
                new Module { name = "Zero Gravity Menu", enableMethod =() => zeroGravityMenu = true, disableMethod =() => zeroGravityMenu = false, toolTip = "Disables gravity on the menu when dropping it.", legal = true},
                new Module { name = "Menu Collisions", enableMethod =() => menuCollisions = true, disableMethod =() => menuCollisions = false, toolTip = "Gives the menu collisions when dropping it.", legal = true},
                new Module { name = "Disable Player Scale Menu", enableMethod =() => scaleWithPlayer = false, disableMethod =() => scaleWithPlayer = true, toolTip = "Stops the menu from scaling with your player scale.", legal = true},
                new Module { name = "Disable Adaptive Buttons", enableMethod =() => adaptiveButtons = false, disableMethod =() => adaptiveButtons = true, toolTip = "Disables the rebinding of buttons to make your experience better based on what controllers you're using.", legal = true},
                new Module { name = "Player Select", method = Modules.Categories.Settings.PlayerSelect, toolTip = "Spawns a line in your hand when moving your hand away from the menu that you can select players with.", legal = true},
                ButtonHelper.Create("Change Menu Button", () => Modules.Categories.Settings.MenuButtonNames, menuButtonIndex, Modules.Categories.Settings.ApplyMenuButton, "Changes the button used to open menu.", legal: true),
                new Module { name = "Menu Toggle Button", enableMethod =() => toggleButton = true, disableMethod =() => toggleButton = false, toolTip = "Allows the menu to be toggled on and off with the menu button.", legal = true},
                ButtonHelper.CreateNumeric("Change Joystick Menu Position", 0, joystickMenuPositions.Length - 1, joystickMenuPosition, Modules.Categories.Settings.ApplyJoystickMenuPosition, toolTip: "Changes the position of the joystick menu.", legal: true),
                ButtonHelper.CreateNumeric("Change Menu Pointer Size", 2, 50, 10, ApplyPointerSize, v => (v / 10f).ToString("0.0") + "x", "Changes the size of the pointer above your hand, which is also what presses the buttons. 1.0x is the default.", legal: true),
                ButtonHelper.Create("Change Menu Pointer Shape", () => PointerShapeNames, pointerShape, ApplyPointerShape, "Changes the shape of the pointer above your hand. The sphere collider that presses buttons stays the same.", true),
                ButtonHelper.CreateNumeric("Change VR Button Delay", 0, 10, 4, v => buttonPressDelay = v * 0.05f, v => v == 0 ? "0" : (v * 0.05f).ToString("0.00") + "s", "Changes how long you have to wait between pressing VR buttons. 0 still waits a frame so rebuilt buttons can't spam.", legal: true),
                ButtonHelper.CreateNumeric("Change Pointer Position", 0, Modules.Categories.Settings.PointerPositions.Length - 1, pointerIndex, Modules.Categories.Settings.ApplyPointerPosition, toolTip: "Changes the position of the pointer.", legal: true),
                new Module { name = "Menu Pointer", method = Modules.Categories.Settings.MenuPointer, disableMethod = Modules.Categories.Settings.DisableMenuPointer, toolTip = "Adds a line from the hand with the pointer while the menu is open. Point at a button and pull the trigger to press it. Tapping a button with your hand still works.", legal = true},
                new Module { name = "Smooth Pointer", enableMethod =() => smoothPointer = true, disableMethod =() => smoothPointer = false, toolTip = "Smooths the line from your hand on the Click GUI, ImGui menu, Menu Pointer and Player Select.", legal = true},
                new Module { name = "Hide Pointer", enableMethod =() => hidePointer = true, disableMethod =() => hidePointer = false, toolTip = "Hides the pointer above your hand.", legal = true},
                new Module { name = "Disable Drop Menu", enableMethod =() => dropOnRemove = false, disableMethod =() => dropOnRemove = true, toolTip = "Makes the menu despawn instead of falling.", legal = true},
            },

            ["Menu Layout Settings"] = new[]
            {
                new Module { name = "Exit Menu Layout Settings", method =() => CurrentCategoryName = "Menu Settings", isTogglable = false, toolTip = "Returns you back to the menu settings.", legal = true },
                new Module { name = "Thick Menu", enableMethod =() => thinMenu = false, disableMethod =() => thinMenu = true, toolTip = "Makes the menu thin.", legal = true},
                new Module { name = "Stretch Menu Size", enableMethod =() => stretchMenuSize = true, disableMethod =() => stretchMenuSize = false, toolTip = "Makes Change Page Size stretch the menu vertically instead of resizing the buttons.", legal = true},
                new Module { name = "Lock Button Size", enableMethod =() => lockButtonSize = true, disableMethod =() => lockButtonSize = false, toolTip = "Keeps the buttons the same size as with a page size of 8. A smaller page size then spaces the buttons out instead of making them bigger.", legal = true},
                new Module { name = "Settings Button", enableMethod =() => settingsButton = true, disableMethod =() => settingsButton = false, toolTip = "Adds a button next to mods that have settings which takes you straight to them.", legal = true},
                new Module { name = "Favorite Button", enableMethod =() => favoriteButton = true, disableMethod =() => favoriteButton = false, toolTip = "Adds a heart button next to mods that favorites them without needing the left grip.", legal = true },
                new Module { name = "Bind Button", enableMethod =() => bindButton = true, disableMethod =() => bindButton = false, toolTip = "Adds a button next to mods that opens a keybind and rebind picker.", legal = true },
                new Module { name = "Confirm Disconnect", toolTip = "Asks you to confirm before the disconnect button at the top of the menu disconnects you.", legal = true},
                new Module { name = "Long Menu", enableMethod =() => longMenu = true, disableMethod =() => longMenu = false, toolTip = "Makes the menu long.", legal = true},
                new Module { name = "Double Menu", enableMethod =() => doubleMenu = true, disableMethod =() => doubleMenu = false, toolTip = "Doubles the width of the menu and shows two pages of buttons side by side. The second page's buttons sit to the right of the current page's.", legal = true},
                new Module { name = "Disable Favorite Keybind", enableMethod =() => Manager.disableFavoritingKeybind = true, disableMethod =() => Manager.disableFavoritingKeybind = false, toolTip = "Makes it so toggling a button while holding left grip does nothing.", legal = true},
                new Module { name = "Alphabetize Menu", toolTip = "Alphabetizes the entire menu.", legal = true},
                new Module { name = "Incremental Boost", enableMethod =() => incrementalBoost = true, disableMethod =() => incrementalBoost = false, toolTip = "Allows you to increment faster by holding down your <color=green>grip</color>.", legal = true},
                new Module { name = "Page Scrolling", enableMethod =() => pageScrolling = true, disableMethod =() => { pageScrolling = false; pageOffset = 0; }, toolTip = "Allows you to scroll through the mods with your joystick instead of flipping through pages.", legal = true},
                ButtonHelper.CreateNumeric("Change Menu Scale", 2, 30, 10, Modules.Categories.Settings.ApplyMenuScale, v => (v / 10f).ToString(), "Changes the scale of the menu.", legal: true),
                ButtonHelper.CreateNumeric("Change Menu Width", 1, 20, 10, v => menuWidth = v / 10f, v => (v / 10f).ToString("0.0") + "x", "Changes the menu width from 0.1x to 2.0x in 0.1x steps. 1.0x is the default.", legal: true),
                ButtonHelper.CreateNumeric("Change Menu Height", 1, 20, 10, v => menuHeight = v / 10f, v => (v / 10f).ToString("0.0") + "x", "Changes the menu height from 0.1x to 2.0x in 0.1x steps. 1.0x is the default.", legal: true),
                ButtonHelper.CreateNumeric("Change Page Size", 4, 16, _pageSize, Modules.Categories.Settings.ApplyPageSize, v => v.ToString(), "Changes the amount of rows per page, from 4 to 16. Search uses one row for the query. The Modern theme is still capped at 8 rows.", legal: true),
                ButtonHelper.CreateNumeric("Change Character Distance", 0, 15, characterDistance, Modules.Categories.Settings.ApplyCharacterDistance, v => (v + 1).ToString(), "Changes the distance between characters on the menu.", legal: true),
                ButtonHelper.CreateNumeric("Change Page Type", 1, 13, pageButtonType, Modules.Categories.Settings.ApplyPageType, v => v + " - " + Modules.Categories.Settings.PageTypeNames[v - 1], "Changes the type of page buttons. Grips and Triggers change the page with your grips or triggers instead of buttons.", legal: true),
                new Module { name = "Checkbox Buttons", enableMethod =() => checkMode = true, disableMethod =() => checkMode = false, toolTip = "Turns the buttons into checkboxes.", legal = true},
                new Module { name = "Incremental Sliders", enableMethod =() => incrementalSliders = true, disableMethod =() => incrementalSliders = false, toolTip = "Turns the increment and decrement buttons into sliders you can drag with your hand, pointer or mouse.", legal = true},
                new Module { name = "Incremental Dropdowns", enableMethod =() => incrementalDropdowns = true, disableMethod =() => incrementalDropdowns = false, toolTip = "Puts a V next to incremental buttons that opens a temporary category listing every option to pick from.", legal = true},
                new Module { name = "Disable Incremental Buttons", enableMethod =() => incrementalButtons = false, disableMethod =() => incrementalButtons = true, toolTip = "Disables the buttons with the increment and decrement buttons next to it.", legal = true},
                new Module { name = "Disable Disconnect Button", enableMethod =() => disableDisconnectButton = true, disableMethod =() => disableDisconnectButton = false, toolTip = "Disables the disconnect button at the top of the menu.", legal = true},
                new Module { name = "Disable Menu Title", enableMethod =() => { buttonOffset = pageButtonType == 2 ? 1 : -1; hideTitle = true; }, method =() => { buttonOffset = pageButtonType == 2 ? 1 : -1; hideTitle = true; }, disableMethod =() => { buttonOffset = pageButtonType == 2 ? 2 : 0; hideTitle = false; }, toolTip = "Hides the menu title, allowing for more buttons per page.", legal = true},
                new Module { name = "Disable Search Button", enableMethod =() => disableSearchButton = true, disableMethod =() => disableSearchButton = false, toolTip = "Disables the search button at the bottom of the menu.", legal = true},
                new Module { name = "Home Button", enableMethod =() => homeButton = true, disableMethod =() => homeButton = false, toolTip = "Adds a home button next to the return button that takes you straight to the home page.", legal = true},
                new Module { name = "Left Home Button", enableMethod =() => leftHomeButton = true, disableMethod =() => leftHomeButton = false, toolTip = "Moves the home button to the left side of the menu.", legal = true},
                new Module { name = "Left Exit Button", enableMethod =() => leftExitButton = true, disableMethod =() => leftExitButton = false, toolTip = "Moves the return button to the left corner opposite Search. Press it to go back to the previous category.", legal = true},
                new Module { name = "Disable Return Button", enableMethod =() => disableReturnButton = true, disableMethod =() => disableReturnButton = false, toolTip = "Disables the return button at the bottom of the menu.", legal = true},
                new Module { name = "Disable Page Buttons", enableMethod = Modules.Categories.Settings.DisablePageButtons, disableMethod =() => disablePageButtons = false, toolTip = "Disables the page buttons. Recommended with Joystick Menu.", legal = true},
                new Module { name = "Disable Page Number", enableMethod =() => noPageNumber = true, disableMethod =() => noPageNumber = false, toolTip = "Disables the current page number in the title text.", legal = true},
                new Module { name = "No Global Search", enableMethod =() => nonGlobalSearch = true, disableMethod =() => nonGlobalSearch = false, toolTip = "Makes the search button only search for mods in the current subcategory, unless on the main page.", legal = true},
                new Module { name = "Joystick Menu Search", enableMethod =() => joystickMenuSearching = true, disableMethod =() => joystickMenuSearching = false, toolTip = "Allows you to move your selected item down to the search button with joystick menu.", legal = true},
            },

            ["Menu Theme Settings"] = new[]
            {
                new Module { name = "Exit Menu Theme Settings", method =() => CurrentCategoryName = "Menu Settings", isTogglable = false, toolTip = "Returns you back to the menu settings.", legal = true },
                new Module { name = "Shiny Menu", enableMethod =() => shinyMenu = true, disableMethod =() => shinyMenu = false, toolTip = "Makes the menu's textures use the old shader.", legal = true},
                ButtonHelper.CreateNumeric("Change Menu Transparency", 1, 10, 10, v => menuAlpha = v / 10f, v => (v * 10) + "%", "Changes how opaque the menu is. 100% is fully solid. Below that the menu becomes see-through.", legal: true),
                new Module { name = "Crystallize Menu", enableMethod =() => { crystallizeMenu = true; CustomBoards.BoardMaterial = CrystalMaterial; }, disableMethod =() => { crystallizeMenu = false ; CustomBoards.BoardMaterial = null; }, toolTip = "Turns the menu into crystals.", legal = true},
                ButtonHelper.Create("Change Menu Shape", () => Modules.Categories.Settings.MenuShapeNames, menuShape, Modules.Categories.Settings.ApplyMenuShape, "Changes the shape of the menu background, just for fun. Round Menu overrides it.", true),
                new Module { name = "Round Menu", enableMethod =() => roundMenu = true, disableMethod =() => roundMenu = false, toolTip = "Makes the menu objects round.", legal = true},
                new Module { name = "Menu Through Walls", postMethod = Modules.Categories.Settings.MenuThroughWalls, disableMethod = ReloadMenu, toolTip = "Shows the menu and pointer through walls.", legal = true},
                new Module { name = "Outline Menu", settings = "Change Outline Color", enableMethod =() => outlineMenu = true, disableMethod =() => outlineMenu = false, toolTip = "Gives the menu objects an outline.", legal = true},
                ButtonHelper.Create("Change Outline Color", () => Modules.Categories.Settings.OutlineColorNames, Modules.Categories.Settings.outlineMenuColorInt, Modules.Categories.Settings.ApplyOutlineMenuColor, "Changes the color of the menu outline. Default follows the theme.", legal: true),
                ButtonHelper.Create("Change Seasonal Theme", () => MenuSeasonalDecor.ThemeNames, seasonalThemeIndex, v => seasonalThemeIndex = v, "Auto decorates the menu for the time of year: Christmas lights in December, cobwebs for Halloween, hearts around Valentine's Day and a rainbow border in June. Pick a theme to always show it, or None to turn it off."),
                new Module { name = "Outline Text", settings = "Change Outline Text Color", enableMethod =() => outlineText = true, disableMethod =() => outlineText = false, toolTip = "Gives the text objects an outline.", legal = true},
                ButtonHelper.Create("Change Outline Text Color", () => Modules.Categories.Settings.OutlineTextColorNames, Modules.Categories.Settings.outlineColorInt, Modules.Categories.Settings.ApplyOutlineColor, "Changes the color of the text outline. Default is black.", legal: true),
                new Module { name = "Strikethrough Text", enableMethod =() => strikethroughText = true, disableMethod =() => strikethroughText = false, toolTip = "Strikes out all text on the menu.", legal = true},
                new Module { name = "Underline Text", enableMethod =() => underlineText = true, disableMethod =() => underlineText = false, toolTip = "Underlines all text on the menu.", legal = true},
                new Module { name = "Small-Caps Text", enableMethod =() => smallCapsText = true, disableMethod =() => smallCapsText = false, toolTip = "Turns all text into a small capital version.", legal = true},
                new Module { name = "Redact Text", enableMethod =() => redactText = true, disableMethod =() => redactText = false, toolTip = "Redacts all text on the menu.", legal = true},
                new Module { name = "Inner Outline Menu", enableMethod =() => innerOutline = true, disableMethod =() => innerOutline = false, toolTip = "Gives the menu an outline on the inside.", legal = true},
                new Module { name = "Custom Menu Name", aliases = new[] { "Change Menu Name", "Custom Menu Title" }, enableMethod = Modules.Categories.Settings.CustomMenuName, disableMethod =() => doCustomName = false, toolTip = $"Changes the name of the menu to whatever. You can change the text inside of your Gorilla Tag files ({PluginInfo.BaseDirectory}/iiMenu_CustomMenuName.txt). The name can include {{page}}, {{pages}}, {{fps}}, {{category}}, {{time}}, {{ping}}, {{players}}, {{room}}, {{mods}}, {{enabled}}, {{version}} and {{name}}, which are replaced live.", legal = true},
                new Module { name = "Dynamic Gradients", enableMethod =() => dynamicGradients = true, disableMethod =() => dynamicGradients = false, toolTip = "Makes gradients dynamic, showing you the full gradient instead of a pulsing color.", legal = true},
                new Module { name = "Horizontal Gradients", enableMethod =() => { horizontalGradients = true; cacheGradients.Clear(); }, disableMethod =() => { horizontalGradients = false; cacheGradients.Clear(); }, toolTip = "Rotates the dynamic gradients by 90 degrees.", legal = true},
                new Module { name = "Scrolling Gradients", enableMethod =() => scrollingGradients = true, disableMethod =() => scrollingGradients = false, toolTip = "Scrolls the dynamic gradients over time.", legal = true},
                new Module { name = "Loop Gradients", enableMethod =() => { loopGradients = true; cacheGradients.Clear(); }, disableMethod =() => { loopGradients = false; cacheGradients.Clear(); }, toolTip = "Keeps the final color point of dynamic gradients, so cyclic themes (e.g. red to blue to red) loop back instead of only showing the first half.", legal = true},
                new Module { name = "Flip Gradients", enableMethod = Modules.Categories.Settings.FlipGradients, disableMethod = Modules.Categories.Settings.FlipGradients, toolTip = "Flips every dynamic gradient's color points in reverse order.", legal = true},
                new Module { name = "Gradient Title", enableMethod =() => gradientTitle = true, disableMethod =() => gradientTitle = false, toolTip = "Gives a gradient to the title of the menu depending on your theme.", legal = true},
                new Module { name = "Gradient Text", enableMethod =() => gradientText = true, disableMethod =() => gradientText = false, toolTip = "Fades all of the menu's text from its first color to its second color.", legal = true},
                new Module { name = "Rainbow Text", enableMethod =() => rainbowText = true, disableMethod =() => rainbowText = false, toolTip = "Makes all of the menu's text a scrolling rainbow gradient.", legal = true},
                new Module { name = "Search Bar", enableMethod =() => searchBarMode = true, disableMethod =() => searchBarMode = false, toolTip = "Turns the search button into a \"Search...\" bar.", legal = true},
                new Module { name = "Lowercase Mode", enableMethod =() => lowercaseMode = true, disableMethod =() => lowercaseMode = false, toolTip = "Makes the entire menu's text lowercase.", legal = true},
                new Module { name = "Uppercase Mode", enableMethod =() => uppercaseMode = true, disableMethod =() => uppercaseMode = false, toolTip = "Makes the entire menu's text uppercase.", legal = true},
                new Module { name = "Overflow Mode", enableMethod =() => noAutoSizeText = true, disableMethod =() => noAutoSizeText = false, toolTip = "Makes the entire menu's text overflow.", legal = true},
                ButtonHelper.CreateNumeric("Change Menu Thickness", 1, 100, 10, Modules.Categories.Settings.ApplyMenuThickness, v => (v / 10f).ToString("0.0") + "x", "Changes how thick the menu is. The front stays where it is and the menu grows backwards. 1.0x is the default.", legal: true),
                ButtonHelper.CreateNumeric("Change Menu Outline Amount", 1, 50, 10, Modules.Categories.Settings.ApplyMenuOutlineAmount, v => (v / 10f).ToString("0.0") + "x", "Changes how thick the menu outline is when Outline Menu is on. 1.0x is the default.", legal: true),
                ButtonHelper.CreateNumeric("Change Text Outline Amount", 1, 50, 10, Modules.Categories.Settings.ApplyTextOutlineAmount, v => (v / 10f).ToString("0.0") + "x", "Changes how thick the text outline is when Outline Text is on. 1.0x is the default.", legal: true),
                ButtonHelper.CreateNumeric("Change Rounding Amount", 1, 40, 10, Modules.Categories.Settings.ApplyRoundingAmount, v => (v / 10f).ToString("0.0") + "x", "Changes how round the corners are when Round Menu is on. 1.0x is the default.", legal: true),
                ButtonHelper.CreateNumeric("Change Overflow Text Scale", 1, 30, 10, Modules.Categories.Settings.ApplyOverflowTextScale, v => (v / 10f).ToString("0.0") + "x", "Changes the text scale used by Overflow Mode. 1.0x is the default.", legal: true),
                ButtonHelper.Create("Change Menu Language", () => Modules.Categories.Settings.LanguageNames, 0, Modules.Categories.Settings.ApplyMenuLanguage, "Changes the language of the menu.", legal: true),
                ButtonHelper.Create("Change Menu Theme", () => Modules.Categories.Settings.Themes.Select(t => t.Name).ToArray(), themeType, Modules.Categories.Settings.ApplyMenuTheme, toolTip: "Changes the theme of the menu.", legal: true),
                new Module { name = "Templates Keep Menu Name", enableMethod =() => { templateKeepsName = true; Modules.Categories.Settings.ApplyMenuTemplate(menuTemplateIndex); }, disableMethod =() => { templateKeepsName = false; Modules.Categories.Settings.ApplyMenuTemplate(menuTemplateIndex); }, toolTip = "Stops menu templates from changing the menu name, so your own name stays.", legal = true},
                ButtonHelper.Create("Change Menu Template", () => Modules.Categories.Settings.MenuTemplateNames, 0, Modules.Categories.Settings.ApplyMenuTemplate, "Applies a preset look and layout to the menu. It only overrides menu visual settings while active, without changing or toggling your own settings. Default uses your own settings.", legal: true),
                new Module { name = "Slow Gradient Fade", enableMethod =() => slowFadeColors = true, disableMethod =() => slowFadeColors = false, toolTip = "Makes gradient themes fade slower on the background.", legal = true},
                new Module { name = "Custom Menu Theme", enableMethod = Modules.Categories.Settings.CustomMenuTheme, disableMethod = Modules.Categories.Settings.FixTheme, toolTip = "Changes the theme of the menu to a custom one.", legal = true},
                new Module { name = "Change Custom Menu Theme", method = Modules.Categories.Settings.ChangeCustomMenuTheme, isTogglable = false, toolTip = "Changes the theme of custom the menu.", legal = true},
                new Module { name = "Custom Menu Background", enableMethod = Modules.Categories.Settings.CustomMenuBackground, disableMethod = Modules.Categories.Settings.FixMenuBackground, toolTip = $"Changes the background of the menu to a custom image. You can change the photo inside of your Gorilla Tag files ({PluginInfo.BaseDirectory}/CustomBackground.png).", legal = true},
                new Module { name = "Custom Watermark", enableMethod = Modules.Categories.Settings.CustomWatermark, method = Modules.Categories.Settings.UpdateCustomWatermark, disableMethod = Modules.Categories.Settings.DisableCustomWatermark, toolTip = $"Changes the watermark on the UI and the back of the menu to a custom image. You can change the photo inside of your Gorilla Tag files ({PluginInfo.BaseDirectory}/CustomWatermark.png, or CustomWatermark.gif for a moving one, which is used first).", legal = true},
                new Module { name = "Disable Watermark", enableMethod =() => disableWatermark = true, disableMethod =() => disableWatermark = false, toolTip = "Disables the watermark on the UI and the back of the menu.", legal = true},
                new Module { name = "Disable Watermark Animation", enableMethod =() => rockWatermark = false, disableMethod =() => rockWatermark = true, toolTip = "Stops the watermark on the UI and the back of the menu from rocking back and forth.", legal = true},
                ButtonHelper.CreateNumeric("Change Arrow Type", 0, arrowTypes.Length - 1, arrowType, Modules.Categories.Settings.ApplyArrowType, toolTip: "Changes the type of arrows on the page buttons.", legal: true),
                ButtonHelper.CreateNumeric("Change Font Type", 0, Fonts.MaxFontIndex, 0, Fonts.ApplyFontType, display: Fonts.GetFontName, toolTip: "Changes the type of font. After the built in fonts it goes through every font installed on your PC.", legal: true),
                new Module { name = "Rapid Font Changer", method = Modules.Categories.Settings.ChangeFontRapid, toolTip = "Changes the type of font every menu refresh.", legal = true},
                new Module { name = "Custom Font Type", enableMethod = Modules.Categories.Settings.CustomFontType, method = Modules.Categories.Settings.PersistCustomFont, disableMethod = Modules.Categories.Settings.DisableCustomFont, toolTip = $"Changes the font type on the menu to a custom font. You can change the photo inside of your Gorilla Tag files ({PluginInfo.BaseDirectory}/iiMenu_CustomWatermark.txt).", legal = true},
                ButtonHelper.CreateNumeric("Change Font Style Type", 0, 3, Modules.Categories.Settings.fontStyleType, Fonts.ApplyFontStyleType, toolTip: "Changes the style of the font.", legal: true),
                new Module { name = "Pixel Fonts", enableMethod =() => Fonts.SetPixelFonts(true), disableMethod =() => Fonts.SetPixelFonts(false), toolTip = "Renders the font with point sampling so pixel fonts stay sharp instead of being blurred.", legal = true},
                ButtonHelper.Create("Change Input Text Color", () => Modules.Categories.Settings.InputColorNames, Modules.Categories.Settings.inputTextColorInt, Modules.Categories.Settings.ApplyInputTextColor, "Changes the color of the input indicator next to the buttons.", legal: true),
                new Module { name = "Vibrant Text Colors", enableMethod =() => vibrantColors = true, disableMethod =() => vibrantColors = false, toolTip = "Makes certain green and purple colors more vibrant.", legal = true},
                new Module { name = "Swap GUI Colors", toolTip = "Swaps the GUI's colors to the enabled color, for darker themes.", legal = true},
                new Module { name = "Button GUI Colors", toolTip = "Changes the GUI's colors to the enabled button gradient.", legal = true},
                new Module { name = "Swap Button Colors", enableMethod =() => swapButtonColors = true, disableMethod =() => swapButtonColors = false, toolTip = "Swaps the colors of the page buttons, disconnect button, search button, and return button to be the opposite color.", legal = true},
                new Module { name = "Swap Ghostview Colors", toolTip = "Swaps the ghostview's colors to the enabled color, for darker themes.", legal = true},
            },

            ["Menu Effects Settings"] = new[]
            {
                new Module { name = "Exit Menu Effects Settings", method =() => CurrentCategoryName = "Menu Settings", isTogglable = false, toolTip = "Returns you back to the menu settings.", legal = true },
                new Module { name = "Explode Menu", enableMethod =() => explodeMenu = true, disableMethod =() => explodeMenu = false, toolTip = "Makes the menu explode when closing it.", legal = true},
                new Module { name = "Menu Snow", enableMethod =() => menuSnow = true, disableMethod =() => menuSnow = false, toolTip = "Snow falls from the top of the menu to the bottom.", legal = true},
                new Module { name = "Topographic Background", settings = "Change Topographic Speed", aliases = new[] { "Contour Lines", "Map Lines" }, enableMethod =() => topographic = true, disableMethod =() => topographic = false, toolTip = "Draws slowly moving map contour lines on the menu background, in the title color.", legal = true},
                ButtonHelper.CreateNumeric("Change Topographic Speed", 0, 50, topographicSpeed, v => topographicSpeed = v, v => v == 0 ? "Still" : (v / 10f).ToString("0.0") + "x", "Changes how fast the lines on the topographic background move. 1.0x is the default.", legal: true),
                new Module { name = "Particle Network", settings = "Change Outline Color", enableMethod =() => particleNetwork = true, disableMethod =() => particleNetwork = false, toolTip = "Draws drifting dots joined by lines on every side of the menu background, in the outline color. Follows round menus and other menu shapes.", legal = true},
                ButtonHelper.CreateNumeric("Change Particle Dot Size", 1, 30, particleDotSize, v => particleDotSize = v, v => $"{v}mm", "Changes the width of the dots in the particle network.", overlapText: "Change Dot Size"),
                ButtonHelper.CreateNumeric("Change Particle Line Size", 1, 30, particleLineSize, v => particleLineSize = v, v => $"{v}mm", "Changes the thickness of the lines in the particle network. Lines are never thicker than the dots.", overlapText: "Change Line Size"),
                new Module { name = "Menu Satellite", aliases = new[] { "Orbitting Orb", "Menu Orb" }, method = OrbittingOrb, disableMethod = DisableOrbittingOrb, toolTip = "A small orb in the menu's background color circles the menu, leaving a fading trail.", legal = true},
                new Module { name = "Menu Trail", enableMethod =() => menuTrail = true, disableMethod =() => menuTrail = false, toolTip = "Gives the menu a trail when you drop.", legal = true},
                new Module { name = "Dynamic Animations", enableMethod =() => dynamicAnimations = true, disableMethod =() => dynamicAnimations = false, toolTip = "Adds more animations to the menu, giving you a better sense of control.", legal = true},
                ButtonHelper.CreateNumeric("Change Animation Speed", 1, 30, 10, Modules.Categories.Settings.ApplyAnimationSpeed, v => (v / 10f).ToString("0.0") + "x", "Changes how fast Dynamic Animations play. 1.0x is normal, higher is faster and lower is slower.", legal: true),
                ButtonHelper.Create("Change Animation Type", () => Modules.Categories.Settings.AnimationTypeNames, animationType, Modules.Categories.Settings.ApplyAnimationType, "Changes how Dynamic Animations open and close the menu. Linear is the original.", legal: true),
                new Module { name = "Particle Spawn Effect", enableMethod =() => particleSpawnEffect = true, disableMethod =() => particleSpawnEffect = false, toolTip = "Spawns particles when opening the menu.", legal = true},
                new Module { name = "Animated Title", enableMethod =() => animatedTitle = true, disableMethod =() => animatedTitle = false, toolTip = "Animates the title of the menu.", legal = true},
                new Module { name = "Menu Intro", enableMethod = Modules.Categories.Settings.MenuIntro, toolTip = "Plays an intro for the menu.", legal = true},
            },

            ["Menu Interface Settings"] = new[]
            {
                new Module { name = "Exit Menu Interface Settings", method =() => CurrentCategoryName = "Menu Settings", isTogglable = false, toolTip = "Returns you back to the menu settings.", legal = true },
                new Module { name = "ImGui Menu", enableMethod = Libraries.Interface.ImGuiLoader.Enable, disableMethod = Libraries.Interface.ImGuiLoader.Disable, toolTip = "Replaces the menu with a Dear ImGui window that is drawn in the world in VR and over the screen on PC. Downloads ImGui from nuget.org the first time it is enabled."},
                new Module { name = "Dropdown Menu", aliases = new[] { "Mega Hack Menu", "Dropdown GUI" }, enableMethod = Libraries.Interface.DropdownMenu.Enable, disableMethod = Libraries.Interface.DropdownMenu.Disable, toolTip = "Replaces the menu with draggable dropdown windows, one per category, like Minecraft mod clients and Mega Hack. Drag a header to move it, click the arrow to collapse it, and scroll a long list. Works with the mouse on PC and the hand ray in VR.", legal = true},
                new Module { name = "Xbox Guide Menu", aliases = new[] { "Xbox 360 Guide", "Xbox Menu" }, enableMethod = Libraries.Interface.XboxGuide.Enable, disableMethod = Libraries.Interface.XboxGuide.Disable, toolTip = "Replaces the menu with a GUI styled after the Xbox 360 Guide, with tabs on both sides and a list in the middle. Works with the mouse on PC and the hand ray in VR.", legal = true},
                new Module { name = "LMAOBOX UI", aliases = new[] { "Lmaobox Menu", "Lmaobox GUI" }, enableMethod = Libraries.Interface.LmaoboxUI.Enable, disableMethod = Libraries.Interface.LmaoboxUI.Disable, toolTip = "Replaces the menu with a GUI styled after LMAOBOX, with categories down the left and two columns of mods. Works with the mouse on PC and the hand ray in VR.", legal = true},
                new Module { name = "GameSense Menu", aliases = new[] { "GameSense UI", "Skeet Menu", "Skeet UI" }, enableMethod = Libraries.Interface.GameSenseUI.Enable, disableMethod = Libraries.Interface.GameSenseUI.Disable, toolTip = "Replaces the menu with a GUI styled after GameSense, with a category icon rail on the left and a cycling pastel rainbow accent. Works with the mouse on PC and the hand ray in VR.", legal = true},
                new Module { name = "Dim World in GUIs", method = Modules.Categories.Settings.GuiDim, disableMethod = Modules.Categories.Settings.DisableGuiDim, toolTip = "Dims everything around you by half while a GUI like Click GUI, ImGui, Dropdown or Xbox Guide is open.", legal = true},
                new Module { name = "Click GUI", method = Modules.Categories.Settings.ClickGUI, enableMethod = Modules.Categories.Settings.EnableClickGUI, disableMethod = Modules.Categories.Settings.DisableClickGUI, toolTip = "Replaces the menu with a flat, mouse-clickable desktop GUI.", legal = true},
                new Module { name = "Web Interface", enableMethod = Libraries.Networking.WebInterface.Enable, disableMethod = Libraries.Networking.WebInterface.Disable, toolTip = "Opens the menu in your browser, themed like the menu. Browse every category and switch mods on and off from this PC or any phone on the same network. Needs the key in the address it opens, which is shown in the notification."},
                new Module { name = "Hide PC Watermark", enableMethod =() => hidePCWatermark = true, disableMethod =() => hidePCWatermark = false, toolTip = "Hides the watermark and build text in the bottom left on the PC UI.", legal = true},
                new Module { name = "Hide PC Controls", enableMethod =() => hidePCControls = true, disableMethod =() => hidePCControls = false, toolTip = "Hides the room, color and name controls in the top right on the PC UI.", legal = true},
                new Module { name = "Info Overlay Background", enableMethod =() => infoBackground = true, disableMethod =() => infoBackground = false, toolTip = "Adds a dark background behind the stats overlay and the room and build text on the PC interface.", legal = true},
                new Module { name = "Hide PC Room Status", enableMethod =() => hidePCRoomStatus = true, disableMethod =() => hidePCRoomStatus = false, toolTip = "Hides the connection status text in the bottom left on the PC UI.", legal = true},
                new Module { name = "Hide PC Arraylist", enableMethod =() => hidePCArraylist = true, disableMethod =() => hidePCArraylist = false, toolTip = "Hides the enabled mods list in the top left on the PC UI.", legal = true},
                new Module { name = "Hide Settings on Arraylist", enableMethod =() => hideArraylistSettings = true, disableMethod =() => hideArraylistSettings = false, toolTip = "Hides enabled settings from the PC and VR arraylists.", legal = true},
                ButtonHelper.CreateNumeric("Change PC Control Panel Scale", 1, 30, 10, v => pcUIScale[0] = v / 10f, v => (v / 10f).ToString("0.0") + "x", "Changes the size of the control panel on the PC interface. 1.0x is the default.", legal: true),
                ButtonHelper.CreateNumeric("Change PC Arraylist Scale", 1, 30, 10, v => pcUIScale[1] = v / 10f, v => (v / 10f).ToString("0.0") + "x", "Changes the size of the arraylist on the PC interface. 1.0x is the default.", legal: true),
                ButtonHelper.CreateNumeric("Change PC Room Status Scale", 1, 30, 10, v => pcUIScale[2] = v / 10f, v => (v / 10f).ToString("0.0") + "x", "Changes the size of the room status on the PC interface. 1.0x is the default.", legal: true),
                ButtonHelper.CreateNumeric("Change PC Build Label Scale", 1, 30, 10, v => pcUIScale[3] = v / 10f, v => (v / 10f).ToString("0.0") + "x", "Changes the size of the build label on the PC interface. 1.0x is the default.", legal: true),
                ButtonHelper.CreateNumeric("Change PC Watermark Scale", 1, 30, 10, v => pcUIScale[4] = v / 10f, v => (v / 10f).ToString("0.0") + "x", "Changes the size of the watermark on the PC interface. 1.0x is the default.", legal: true),
                ButtonHelper.CreateNumeric("Change PC Info Screen Scale", 1, 30, 10, v => pcUIScale[5] = v / 10f, v => (v / 10f).ToString("0.0") + "x", "Changes the size of the info screen on the PC interface. 1.0x is the default.", legal: true),
                ButtonHelper.CreateNumeric("Change PC Menu Background", 0, 5, pcBackgroundIndex, Modules.Categories.Settings.ApplyPCUI, toolTip: "Changes the background of the PC ui.", legal: true),
                ButtonHelper.CreateNumeric("Change Arraylist Scale", 1, 20, 4, Modules.Categories.Settings.ApplyArraylistScale, v => v.ToString(), "Changes the scale of the arraylist.", legal: true),
                ButtonHelper.CreateNumeric("Change Overlay Scale", 1, 20, 6, Modules.Categories.Settings.ApplyOverlayScale, v => v.ToString(), "Changes the scale of the overlay.", legal: true),
                new Module { name = "Disable Enabled GUI", displayName = "Disable Arraylist GUI", enableMethod =() => showEnabledModsVR = false, disableMethod =() => showEnabledModsVR = true, toolTip = "Disables the GUI that shows the enabled mods.", legal = true},
                new Module { name = "Disable FPS Counter", enableMethod =() => disableFpsCounter = true, disableMethod =() => disableFpsCounter = false, toolTip = "Disables the FPS counter.", legal = true},
                new Module { name = "Info Hide ID", enableMethod =() => Modules.Categories.Settings.hideId = true, disableMethod =() => Modules.Categories.Settings.hideId = false, toolTip = "Hides your ID in the information page."},
                new Module { name = "Conduct Info", method = Modules.Categories.Settings.ConductDebug, toolTip = "Shows debug information on the code of conduct."},
                new Module { name = "Info Button", enableMethod =() => enableDebugButton = true, disableMethod =() => enableDebugButton = false, toolTip = "Shows an information button at the bottom of the menu."},
                new Module { name = "Hide Text on Camera", enableMethod =() => hideTextOnCamera = true, disableMethod =() => hideTextOnCamera = false, displayName = "Streamer Mode Menu Text", toolTip = "Makes the menu's text only render on VR."},
                new Module { name = "Advanced Arraylist", enableMethod =() => advancedArraylist = true, disableMethod =() => advancedArraylist = false, toolTip = "Updates the FPS Counter less, making it easier to read.", legal = true},
                new Module { name = "Arraylist Background", enableMethod =() => arraylistBackground = true, disableMethod =() => arraylistBackground = false, toolTip = "Adds a dark background behind the arraylist.", legal = true},
                new Module { name = "Flip Arraylist", enableMethod =() => flipArraylist = true, disableMethod =() => flipArraylist = false, toolTip = "Flips the arraylist at the top of the screen.", legal = true},
                new Module { name = "Slow FPS Counter", enableMethod =() => fpsCountTimed = true, disableMethod =() => fpsCountTimed = false, toolTip = "Updates the FPS Counter less, making it easier to read.", legal = true},
                new Module { name = "Average FPS Counter", enableMethod =() => fpsCountAverage = true, disableMethod =() => fpsCountAverage = false, toolTip = "Smooths out the FPS Counter, making it easier to read.", legal = true},
                new Module { name = "Frametime Counter", enableMethod =() => ftCount = true, disableMethod =() => ftCount = false, toolTip = "Replace the FPS Counter to show frametime in ms instead.", legal = true},
                new Module { name = "Ping Counter", enableMethod =() => pingCount = true, disableMethod =() => pingCount = false, toolTip = "Shows your ping to the right of the FPS Counter.", legal = true},
                new Module { name = "Disable PC Keyboard Sounds", enableMethod =() => pcKeyboardSounds = false, disableMethod =() => pcKeyboardSounds = true, toolTip = "Disables the sound for pressing keys on PC.", legal = true},
            },

            ["Menu Notification Settings"] = new[]
            {
                new Module { name = "Exit Menu Notification Settings", method =() => CurrentCategoryName = "Menu Settings", isTogglable = false, toolTip = "Returns you back to the menu settings.", legal = true },
                ButtonHelper.CreateNumeric("Change Notification Scale", 1, 20, 6, Modules.Categories.Settings.ApplyNotificationScale, v => v.ToString(), "Changes the scale of the notifications.", legal: true),
                ButtonHelper.CreateNumeric("Change Notification Time", 0, 5, notificationDecayTime / 1000, Modules.Categories.Settings.ApplyNotificationTime, v => v.ToString(), "Changes the time before a notification is removed.", legal: true),
                ButtonHelper.Create("Change Notification Sound", () => Sounds.SoundList["Notifications"].Keys.ToArray(), 0, v => Modules.Categories.Settings.ApplyNotificationSound(Sounds.SoundList["Notifications"].Keys.ToArray()[v]), toolTip: "Changes the sound that plays when receiving a notification.", legal: true, onCycle: _ => { References.LocalRig?.leftHandPlayer?.Stop(); References.LocalRig?.rightHandPlayer?.Stop(); Sounds.Play(Sounds.DefaultSounds["Notification"], action: clip => Sounds.Play2DAudio(clip, buttonClickVolume / 10f), vibrate: false); }),
                new Module { name = "Notification Sound on Error", enableMethod =() => Notifications.soundOnError = true, disableMethod =() => Notifications.soundOnError = false, toolTip = "Plays your target notification sound when an error happens.", legal = true},
                new Module { name = "Clear Notifications on Disconnect", enableMethod =() => clearNotificationsOnDisconnect = true, disableMethod =() => clearNotificationsOnDisconnect = false, toolTip = "Clears all notifications on disconnect.", legal = true},
                new Module { name = "Hide Notifications on Camera", displayName = "Streamer Mode Notifications", toolTip = "Makes notifications only render in VR.", legal = true},
                new Module { name = "Stack Notifications", enableMethod =() => stackNotifications = true, disableMethod =() => stackNotifications = false, toolTip = "Stacks repeated notifications into one notification.", legal = true},
                new Module { name = "Narrate Notifications", enableMethod =() => Notifications.narrateNotifications = true, disableMethod =() => Notifications.narrateNotifications = false, toolTip = "Narrates all notifications with text to speech.", legal = true},
                new Module { name = "No Prefix Narration", enableMethod =() => Notifications.noPrefix = true, disableMethod =() => Notifications.noPrefix = false, toolTip = "Stops the prefix on notifications from narrating itself.", legal = true},
                new Module { name = "Hide Notification Brackets", enableMethod =() => hideBrackets = true, disableMethod =() => hideBrackets = false, toolTip = "Hides brackets on all notifications.", legal = true},
                new Module { name = "Conduct Notifications", enableMethod =() => { GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/CodeOfConductHeadingText").GetComponent<TextMeshPro>().text = "ii's Stupid Menu²"; GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/COCBodyText_TitleData").GetComponent<TextMeshPro>().richText = true; }, method =() => GetObject("Environment Objects/LocalObjects_Prefab/TreeRoom/COCBodyText_TitleData").GetComponent<TextMeshPro>().text = Notifications.notificationText.text, toolTip = "Shows notifications on the code of conduct instead.", legal = true},
                new Module { name = "Disable Notification Rich Text", enableMethod =() => Notifications.noRichText = true, disableMethod =() => Notifications.noRichText = false, toolTip = "Removes rich text from notifications.", legal = true},
                new Module { name = "Disable Notifications", enableMethod =() => disableNotifications = true, disableMethod =() => disableNotifications = false, toolTip = "Disables all notifications.", legal = true},
                new Module { name = "Disable Master Client Notifications", enableMethod =() => disableMasterClientNotifications = true, disableMethod =() => disableMasterClientNotifications = false, toolTip = "Disables all notifications regarding master client.", legal = true},
                new Module { name = "Disable Room Notifications", enableMethod =() => disableRoomNotifications = true, disableMethod =() => disableRoomNotifications = false, toolTip = "Disables all notifications regarding the room.", legal = true},
                new Module { name = "Disable Server Error Notifications", enableMethod =() => disableServerErrorNotifications = true, disableMethod =() => disableServerErrorNotifications = false, toolTip = "Disables the notifications that tell you why the server refused you or kicked you.", legal = true},
                new Module { name = "Disable Player Notifications", enableMethod =() => disablePlayerNotifications = true, disableMethod =() => disablePlayerNotifications = false, toolTip = "Disables all notifications regarding players.", legal = true},
                new Module { name = "Disable Tip Notifications", enableMethod =() => disableTips = true, disableMethod =() => disableTips = false, toolTip = "Disables the tips that explain confusing parts of the menu.", legal = true},
                new Module { name = "Notification Background", enableMethod =() => notificationBackground = true, disableMethod =() => notificationBackground = false, toolTip = "Adds a dark background behind notifications.", legal = true},
                new Module { name = "Flip Notifications", enableMethod =() => flipNotifications = true, disableMethod =() => flipNotifications = false, toolTip = "Moves the notifications to the other side of the screen.", legal = true},
            },

            ["Menu Sound Settings"] = new[]
            {
                new Module { name = "Exit Menu Sound Settings", method =() => CurrentCategoryName = "Menu Settings", isTogglable = false, toolTip = "Returns you back to the menu settings.", legal = true },
                new Module { name = "Dynamic Sounds", enableMethod =() => dynamicSounds = true, disableMethod =() => dynamicSounds = false, toolTip = "Adds more sounds to the menu, giving you a better sense of control.", legal = true},
                new Module { name = "Exclusive Page Sounds", enableMethod =() => exclusivePageSounds = true, disableMethod =() => exclusivePageSounds = false, toolTip = "Makes the sound that joystick menu makes when switching pages using the menu.", legal = true},
                ButtonHelper.Create("Change Open Sound", () => Sounds.OpenCloseStyles, 0, Modules.Categories.Settings.ApplyOpenSound, "Changes the sound that plays when the menu opens with Dynamic Sounds on.", legal: true, onCycle: _ => Sounds.Play(Sounds.DefaultSounds["Open"], global: true, vibrate: false)),
                ButtonHelper.Create("Change Close Sound", () => Sounds.OpenCloseStyles, 0, Modules.Categories.Settings.ApplyCloseSound, "Changes the sound that plays when the menu closes with Dynamic Sounds on.", legal: true, onCycle: _ => Sounds.Play(Sounds.DefaultSounds["Close"], global: true, vibrate: false)),
                new Module { name = "Global Dynamic Sounds", toolTip = "Plays the dynamic sounds through your microphone.", legal = true},
                ButtonHelper.Create("Change Narration Voice", () => Modules.Categories.Settings.NarratorNames, narratorIndex, Modules.Categories.Settings.ApplyNarrationVoice, "Changes the voice of the narrator.", legal: true),
                ButtonHelper.Create("Change Button Sound", () => Sounds.SoundList["Buttons"].Keys.ToArray(), 0, v => Modules.Categories.Settings.ApplyButtonSound(Sounds.SoundList["Buttons"].Keys.ToArray()[v]), toolTip: "Changes the button click sound.", legal: true,
                    onCycle: _ =>
                    {
                        if (References.LocalRig == null) return;
                        References.LocalRig.leftHandPlayer?.Stop();
                        References.LocalRig.rightHandPlayer?.Stop();
                        Sounds.Play(Sounds.DefaultSounds["Button"]);
                    }, aliases: new[] { "Button Click Sounds" }),
                ButtonHelper.CreateNumeric("Change Button Volume", 0, 10, buttonClickVolume, Modules.Categories.Settings.ApplyButtonVolume, v => v.ToString(), "Changes the volume of the buttons.", legal: true, onCycle: Modules.Categories.Settings.PreviewButtonVolume),
                new Module { name = "Serversided Button Sounds", aliases = new[] { "Serversided Click Sounds" }, enableMethod =() => serversidedButtonSounds = true, disableMethod =() => serversidedButtonSounds = false, toolTip = "Lets everyone in the the room hear the buttons."},
                new Module { name = "Disable Button Vibration", enableMethod =() => doButtonsVibrate = false, disableMethod =() => doButtonsVibrate = true, toolTip = "Disables the slight vibration that happens when you click a button."},
                ButtonHelper.Create("Change Menu Soundpack", () => Sounds.Soundpacks.Keys.ToArray(), Sounds.DefaultSoundpack, v => Modules.Categories.Settings.ApplyMenuSoundpack(Sounds.Soundpacks.Keys.ToArray()[v]), toolTip: "Changes the sound pack used for the menu.", legal: true,
                    onCycle: _ =>
                    {
                        if (References.LocalRig == null) return;
                        References.LocalRig.leftHandPlayer?.Stop();
                        References.LocalRig.rightHandPlayer?.Stop();
                        Sounds.Play("Default");
                    }
                ),
            },

            ["Menu Gun Settings"] = new[]
            {
                new Module { name = "Exit Menu Gun Settings", method =() => CurrentCategoryName = "Menu Settings", isTogglable = false, toolTip = "Returns you back to the menu settings.", legal = true },
                ButtonHelper.Create("Change Gun Line Quality", () => Modules.Categories.Settings.GunQualityNames, 2, Modules.Categories.Settings.ApplyGunLineQuality, "Changes the amount of points on your gun.", legal: true),
                ButtonHelper.Create("Change Gun Variation", () => Modules.Categories.Settings.GunVariationNames, gunVariation, Modules.Categories.Settings.ApplyGunVariation, "Changes the look of the gun.", legal: true),
                ButtonHelper.Create("Change Gun Direction", () => Modules.Categories.Settings.GunDirectionNames, GunDirection, Modules.Categories.Settings.ApplyGunDirection, "Changes the direction of the gun.", legal: true),
                new Module { name = "Realistic Gun", enableMethod = RealisticGun.Enable, method = RealisticGun.Update, disableMethod = RealisticGun.Disable, toolTip = "Turns the gun every gun mod uses into a real pistol. Aims from the barrel and works in either hand with Swap Gun Hand.", legal = true},
                new Module { name = "Gun Sounds", enableMethod =() => GunSounds = true, disableMethod =() => GunSounds = false, toolTip = "Plays laser sounds when interacting with the gun.", legal = true},
                new Module { name = SharedSounds.Guns, toolTip = "Also sends the sounds of Gun Sounds and Realistic Gun to other players through your microphone, mixed in with your voice."},
                new Module { name = "Gun Vibrations", enableMethod =() => GunVibrations = true, disableMethod =() => GunVibrations = false, toolTip = "Vibrates your controller when interacting with the gun.", legal = true},
                new Module { name = "Gun Particles", enableMethod =() => GunParticles = true, disableMethod =() => GunParticles = false, toolTip = "Gives the gun particles when you shoot it.", legal = true},
                new Module { name = "Swap Gun Hand", enableMethod =() => SwapGunHand = true, disableMethod =() => SwapGunHand = false, toolTip = "Swaps the hand gun mods work with.", legal = true},
                new Module { name = "Gripless Guns", enableMethod =() => GriplessGuns = true, disableMethod =() => GriplessGuns = false, toolTip = "Forces your grip to be held for guns.", legal = true},
                new Module { name = "Triggerless Guns", enableMethod =() => TriggerlessGuns = true, disableMethod =() => TriggerlessGuns = false, toolTip = "Forces your trigger to be held for guns.", legal = true},
                new Module { name = "Anime Attacks Aim Guns", aliases = new[] { "Anime Gun Target", "Gun Override" }, enableMethod =() => AttacksForceTarget = true, disableMethod =() => AttacksForceTarget = false, toolTip = "When an anime attack hits someone, every gun mod you have on fires at them, even if you are aiming somewhere else.", legal = true},
                new Module { name = "Hard Gun Lock", enableMethod =() => HardGunLocks = true, disableMethod =() => HardGunLocks = false, toolTip = "Locks the guns even when letting go of grip until you press <color=green>B</color>.", legal = true},
                ButtonHelper.CreateNumeric("Change Gun Pointer Size", 2, 50, 10, ApplyGunPointerSize, v => (v / 10f).ToString("0.0") + "x", "Changes the size of the ball at the end of every gun mod. 1.0x is the default.", legal: true),
                new Module { name = "Disable Gun Warning", enableMethod =() => disableGunWarning = true, disableMethod =() => disableGunWarning = false, toolTip = "Stops the warning that shows when more than one gun mod is enabled at once.", legal = true},
                ButtonHelper.Create("Change Gun Pointer Shape", () => GunPointerShapeNames, gunPointerShape, ApplyGunPointerShape, "Changes the shape of the pointer at the end of every gun mod. Anything but the sphere slowly tumbles in place.", true),
                ButtonHelper.CreateNumeric("Change Gun Line Width", 1, 40, 10, ApplyGunLineWidth, v => (v / 10f).ToString("0.0") + "x", "Changes how thick the line from your hand to the gun pointer is. 1.0x is the default.", legal: true),
                ButtonHelper.Create("Change Gun Assist", () => GunAssistNames, gunAssistIndex, ApplyGunAssist, "After holding the gun for a few seconds, slowly pulls it toward the player closest to where you are aiming. The pull grows exponentially the longer you hold it. Higher settings start sooner and ramp faster.", true),
                ButtonHelper.CreateNumeric("Change Gun Transparency", 1, 10, 10, ApplyGunTransparency, v => (v * 10) + "%", "Changes how opaque the gun pointer and line are. 100% is fully solid.", legal: true),
                new Module { name = "Smooth Gun Pointer", enableMethod =() => SmoothGunPointer = true, disableMethod =() => SmoothGunPointer = false, toolTip = "Makes the ball at the end of every gun mod smoother.", legal = true},
                new Module { name = "Disable Gun Pointer", enableMethod =() => disableGunPointer = true, disableMethod =() => disableGunPointer = false, toolTip = "Disables the ball at the end of every gun mod.", legal = true},
                new Module { name = "Disable Gun Line", enableMethod =() => disableGunLine = true, disableMethod =() => disableGunLine = false, toolTip = "Disables the gun from your hand to the end of every gun mod.", legal = true},
            },

            ["Voice & AI Settings"] = new[]
            {
                new Module { name = "Exit Voice & AI Settings", method =() => CurrentCategoryName = "Menu Settings", isTogglable = false, toolTip = "Returns you back to the menu settings.", legal = true },
                new Module { name = "Voice Commands", enableMethod = Modules.Categories.Settings.VoiceRecognitionOn, method = Modules.Categories.Settings.CheckFocus, disableMethod = Modules.Categories.Settings.VoiceRecognitionOff, toolTip = "Enable and disable mods using your voice. Activate it like how you would any other voice assistant, such as \"Jarvis, Platforms\".", legal = true},
                new Module { name = "Chain Voice Commands", toolTip = "Makes voice commands chain together, so you don't have to repeatedly ask it to listen to you.", legal = true},
                new Module { name = "AI Assistant", enableMethod = Modules.Categories.Settings.DictationOn, method = Modules.Categories.Settings.CheckFocus, disableMethod = Modules.Categories.Settings.DictationOff, toolTip = "A voice assistant with artificial intelligence capabilities.", legal = true},
                new Module { name = "Narrate Assistant", toolTip = "Narrates what the voice assistant says locally.", legal = true},
                new Module { name = "Global Narrate Assistant", toolTip = "Narrates what the voice assistant says globally.", legal = true},
                new Module { name = "Legacy Dictation", enableMethod =() => Libraries.Audio.SpeechListener.legacyDictation = true, disableMethod =() => Libraries.Audio.SpeechListener.legacyDictation = false, toolTip = "Uses the old Windows dictation engine for speech instead of QuickVosk.", legal = true},
                new Module { name = "Debug Dictation", enableMethod =() => Modules.Categories.Settings.debugDictation = true, disableMethod =() => Modules.Categories.Settings.debugDictation = false, toolTip = "Debug what you say to the AI Assistant in your Unity console.", legal = true},
                new Module { name = "Custom System Prompt", enableMethod =() => LanguageModel.customPrompt = true, disableMethod =() => LanguageModel.customPrompt = false, toolTip = "Never resets the system prompt, allowing you to edit the file.", legal = true},
                new Module { name = "Reset Voice Commands Keywords", method = Modules.Categories.Settings.ResetVoiceCommandsKeywords, isTogglable = false, toolTip = "Resets the keywords for all the voice command related mods.", legal = true},
                new Module { name = "Reset System Prompt", method = Modules.Categories.Settings.ResetSystemPrompt, isTogglable = false, toolTip = "Resets the system prompt for the AI Assistant.", legal = true},
                new Module { name = "Set Up AI Provider", method = Libraries.Language.AIProvider.Setup, isTogglable = false, toolTip = "Connects your own AI provider and API key to the AI Assistant.", legal = true},
                new Module { name = "Remove AI Provider", method = Libraries.Language.AIProvider.Remove, isTogglable = false, toolTip = "Deletes your saved AI provider and API key.", legal = true},
                ButtonHelper.Create("Change AI Reasoning", () => Libraries.Language.AIProvider.ReasoningLevels, Libraries.Language.AIProvider.ReasoningLevel, Libraries.Language.AIProvider.ApplyReasoningLevel, "Changes how long your AI provider thinks before answering. Higher is slower.", legal: true),
                new Module { name = "AI Game Awareness", enableMethod =() => Libraries.Language.AIAwareness.enabled = true, disableMethod =() => Libraries.Language.AIAwareness.enabled = false, toolTip = "Lets the AI Assistant see who is in your room and look up mods, and teleport you to players. Player names and IDs are sent to your AI service." },
                new Module { name = "Set Up AI Image API", method = Libraries.Language.AIImage.Setup, isTogglable = false, toolTip = "Uses your own image API when the AI Assistant makes pictures.", legal = true},
                new Module { name = "Reset AI Image API", method = Libraries.Language.AIImage.Reset, isTogglable = false, toolTip = "Goes back to the free default image API.", legal = true},
                new Module { name = "AI Memory", enableMethod =() => Libraries.Language.AIProvider.Require("AI Memory"), toolTip = "Lets the AI Assistant remember things about you between sessions. Needs your own provider.", legal = true},
                new Module { name = "AI Script Writing", enableMethod =() => Libraries.Language.AIProvider.Require("AI Script Writing"), toolTip = "Lets the AI Assistant write menu scripts. Needs your own provider.", legal = true},
                new Module { name = "AI Code Execution", enableMethod =() => Libraries.Language.AIProvider.Require("AI Code Execution"), toolTip = "Lets the AI Assistant run code in your game, asking you first every time. Needs your own provider.", legal = true},
                new Module { name = "Clear AI Conversation", method = Libraries.Language.AIProvider.ClearConversation, isTogglable = false, toolTip = "Starts a new conversation with your AI provider.", legal = true},
                new Module { name = "Forget AI Memories", method = Libraries.Language.AIProvider.ForgetMemories, isTogglable = false, toolTip = "Deletes everything the AI Assistant remembered.", legal = true},
            },

            ["Menu Advanced Settings"] = new[]
            {
                new Module { name = "Exit Menu Advanced Settings", method =() => CurrentCategoryName = "Menu Settings", isTogglable = false, toolTip = "Returns you back to the menu settings.", legal = true },
                new Module { name = "Annoying Mode", enableMethod =() => annoyingMode = true, disableMethod = Modules.Categories.Settings.AnnoyingModeOff, toolTip = "Turns on the April Fools 2024 settings.", legal = true},
                new Module { name = "Disable Usage Telemetry", enableMethod =() => Backend.Telemetry.SetDisabled(true), disableMethod =() => Backend.Telemetry.SetDisabled(false), toolTip = "Stops the menu from sending anonymous usage statistics and crash reports. See iidk.online/policy for exactly what is sent.", legal = true},
                new Module { name = "Disable RPC Protection", enableMethod =() => iiMenu.Patches.Safety.RPC.OpRaiseEventPatch.enabled = false, disableMethod =() => iiMenu.Patches.Safety.RPC.OpRaiseEventPatch.enabled = true, toolTip = "Disables the client-side protection limiting you to sending 500 RPCs a second.", legal = true},
                new Module { name = "Legacy Menu Loading", enableMethod =() => legacyMenuLoading = true, disableMethod =() => legacyMenuLoading = false, toolTip = "Rebuilds the whole menu every time you toggle a mod, like older versions did. By default the buttons are recolored in place and the menu only rebuilds when its layout changes.", legal = true},
                new Module { name = "Disable Board Colors", displayName = "Disable Custom Boards", enableMethod =() => CustomBoards.CustomBoardsEnabled = false, disableMethod =() => CustomBoards.CustomBoardsEnabled = true, toolTip = "Disables the board colors to look legitimate on screen share.", legal = true},
                new Module { name = "Disable Custom Text Colors", enableMethod =() => CustomBoards.CustomBoardTextEnabled = false, disableMethod =() => CustomBoards.CustomBoardTextEnabled = true, toolTip = "Disables the text colors on the boards to make them match their original theme.", legal = true},
                new Module { name = "Custom Board Fonts", enableMethod =() => CustomBoards.CustomBoardFonts = true, disableMethod =() => CustomBoards.CustomBoardFonts = false, toolTip = "Applies the menu's font to the boards.", legal = true},
                new Module { name = "Disable Keyboard Delay", toolTip = "Disables the delay between pressing keys on the keyboard.", legal = true},
                new Module { name = "Show Stump Status", enableMethod = () => Admin.ShowStumpStatus = true, disableMethod = () => Admin.ShowStumpStatus = false, toolTip = "Shows the floating menu status board in stump with the thank-you message, menu status, and menu users online. Off by default.", legal = true},
                new Module { name = "Hide Settings", enableMethod =() => hideSettings = true, disableMethod =() => hideSettings = false, toolTip = "Hides all settings from the Enabled Mods tab, and all arraylists.", legal = true},
                new Module { name = "Hide Macros", enableMethod =() => hideMacros = true, disableMethod =() => hideMacros = false, toolTip = "Hides all macros from the Enabled Mods tab." },
                new Module { name = "Disable Ghostview", enableMethod =() => disableGhostview = true, disableMethod =() => disableGhostview = false, toolTip = "Disables the transparent rig when you're in ghost."},
                new Module { name = "Legacy Ghostview", enableMethod =() => legacyGhostview = true, disableMethod =() => legacyGhostview = false, toolTip = "Reverts the transparent rig to the two balls when you're in ghost."},
                new Module { name = "Disable Ghost Rig Buttons", enableMethod =() => iiMenu.Patches.Rigs.GhostFingers.enabled = false, disableMethod =() => iiMenu.Patches.Rigs.GhostFingers.enabled = true, toolTip = "Makes your rig press the buttons in the game while it is disabled, instead of the hands you see as the ghost rig.", legal = true},
                new Module { name = "Backup Preferences", enableMethod =() => backupPreferences = true, disableMethod =() => backupPreferences = false, toolTip = "Automatically saves a copy of your preferences every minute.", legal = true},
                new Module { name = "Save Preferences", method = Preferences.Save, isTogglable = false, toolTip = "Saves your preferences to a file.", legal = true},
                new Module { name = "Load Preferences", method = Preferences.Load, isTogglable = false, toolTip = "Loads your preferences from a file.", legal = true},
                new Module { name = "Disable Autosave", enableMethod = () => Preferences.DisableAutoSave = true, disableMethod = () => Preferences.DisableAutoSave = false, toolTip = "Disables the auto save mechanism.", legal = true},
                new Module { name = "Import External Preferences", aliases = new[] { "Import Seralyth Settings", "Import Seralyth", "Import Poison", "Import Qubit" }, method = Preferences.ImportExternal, isTogglable = false, toolTip = "Copies your enabled mods and UI settings from iisStupidMenu, SeralythMenu, or Poison in your Gorilla Tag folder.", legal = true},
                new Module { name = "Panic", method = Modules.Categories.Settings.Panic, isTogglable = false, toolTip = "Disables every single active mod.", legal = true},
                new Module { name = "Disorganize Menu", enableMethod = Experimental.DisorganizeMenu, disableMethod = Experimental.ReorganizeMenu, toolTip = "Moves every mod into the main page. Toggle off to restore the original layout.", legal = true},
            },

            ["Room Settings"] = new[]
            {
                new Module { name = "Exit Room Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings menu.", legal = true},

                new Module { name = "20 Player Rooms", toolTip = "Changes Create Public and Create Private to support 20 players." },
                ButtonHelper.CreateNumeric("Change Reconnect Time", 1, 5, Important.reconnectDelay, Modules.Categories.Settings.ApplyReconnectTime, v => v.ToString(), "Changes the amount of time waited before attempting to reconnect again.", legal: true),
            },

            ["Movement Settings"] = new[]
            {
                new Module { name = "Exit Movement Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings menu.", legal = true},

                ButtonHelper.Create("Change Platform Type", () => Movement.PlatformTypeNames, Movement.platformMode, Movement.ApplyPlatformType, "Changes the type of the platforms."),
                ButtonHelper.Create("Change Platform Shape", () => Movement.PlatformShapeNames, Movement.platformShape, Movement.ApplyPlatformShape, "Changes the shape of the platforms."),

                new Module { name = "Platform Gravity", toolTip = "Makes platforms fall instead of instantly deleting them."},
                new Module { name = "Platform Outlines", toolTip = "Makes platforms have outlines."},
                new Module { name = "Non-Sticky Platforms", toolTip = "Makes your platforms no longer sticky."},

                ButtonHelper.CreateNumeric("Slide Control Amount", 0, 20, 10, Movement.SetSlideControlAmount, v => (v / 10f).ToString("0.0"), "Controls how much slide grip is applied by Slide Control. 1.0 is perfect grip, 0.0 is the vanilla slide."),

                new Module { name = "Disable Source BGM", toolTip = "Stops Source Movement from playing its soundtrack when you build up speed."},
                new Module { name = "Disable Source SFX", toolTip = "Mutes the jump, walk and startup sounds of Source Movement."},
                new Module { name = "Disable Source Networked BGM", toolTip = "Stops the Source Movement soundtrack from being sent through your microphone to other players."},
                new Module { name = "Network All Source Sounds", toolTip = "Also sends the jump, walk and startup sounds of Source Movement to other players through your microphone, mixed in with your voice."},
                new Module { name = SharedSounds.Portals, toolTip = "Also sends the sounds of the Portal Gun to other players through your microphone, mixed in with your voice."},
                new Module { name = "Disable Networked Emote Sounds", toolTip = "Stops the sound of your Fortnite emotes from being sent through your microphone to other players."},
                new Module { name = "Source Head Rotation", toolTip = "Makes your head follow your camera while using Source Movement on PC."},
                ButtonHelper.CreateNumeric("Change Source Jump Height", 1, 16, 4, v => Movement.sourceJumpHeight = v * 0.25f, v => v * 25 + "%", "Changes how high Source Movement jumps."),
                ButtonHelper.CreateNumeric("Change Source Speed", 1, 16, 4, v => Movement.sourceSpeed = v * 0.25f, v => v * 25 + "%", "Changes the top running speed of Source Movement."),
                ButtonHelper.CreateNumeric("Change Source Acceleration", 1, 16, 4, v => Movement.sourceAcceleration = v * 0.25f, v => v * 25 + "%", "Changes how fast Source Movement gets up to speed on the ground."),
                ButtonHelper.CreateNumeric("Change Source Speed Gain", 1, 16, 4, v => Movement.sourceAirAcceleration = v * 0.25f, v => v * 25 + "%", "Changes how much speed air strafing gains in Source Movement."),
                ButtonHelper.CreateNumeric("Change Source Friction", 0, 16, 4, v => Movement.sourceFriction = v * 0.25f, v => v * 25 + "%", "Changes how quickly Source Movement slows you down on the ground."),
                new Module { name = "Grip Noclip", toolTip = "Activates noclip with your <color=green>grip</color> instead."},
                new Module { name = "Instant Teleport", toolTip = "Instantly teleports your rig when teleporting."},
                new Module { name = "Serialize Fix", toolTip = "Resets serialization delay when manually serializing."},
                new Module { name = "Constant Noclip", toolTip = "Keeps your noclip activated even when not holding any buttons."},
                new Module { name = "Legacy Spider Webs", aliases = new[] { "Legacy Spider Man" }, toolTip = "Makes the spider man webs use plain lines instead of rope physics."},
                new Module { name = "Left Hand Wall Walk", method =() => Movement.leftWallWalk = true, disableMethod =() => Movement.leftWallWalk = false, toolTip = "Swaps the wall walk mod to your left hand."},
                new Module { name = "Both Hands Wall Walk", method =() => Movement.bothWallWalk = true, disableMethod =() => Movement.bothWallWalk = false, toolTip = "Allows you to use wall walk with both of your hands."},
                new Module { name = "Wall Walk Keeps Gravity", method =() => Movement.wallWalkKeepGravity = true, disableMethod =() => Movement.wallWalkKeepGravity = false, toolTip = "Makes the wall walk mod keep your normal gravity instead of turning it off while you walk."},

                ButtonHelper.Create("Change Fly Speed", () => Movement.FlySpeedNames, Movement.flySpeedCycle, Movement.ApplyFlySpeed, "Changes the speed of the fly mods, such as Iron Man."),
                ButtonHelper.Create("Change Playspace Abuse Speed", () => Movement.PlayspaceAbuseNames, Movement.playspaceAbuseIndex, Movement.ApplyPlayspaceAbuseSpeed, "Changes the speed of the playspace abuse mods."),
                ButtonHelper.Create("Change Speed Boost Amount", () => Movement.SpeedBoostNames, Movement.speedboostCycle, Movement.ApplySpeedBoostAmount, "Changes the speed of the speed boost mod."),
                ButtonHelper.Create("Change Wall Walk Strength", () => Movement.WallWalkStrengthNames, Movement.wallWalkStrengthIndex, Movement.ApplyWallWalkStrength, "Changes the strength of the wall walk mod."),
                ButtonHelper.Create("Change Wall Helper Strength", () => Movement.WallHelperStrengthNames, Movement.wallHelperStrengthIndex, Movement.ApplyWallHelperStrength, "Changes how much of the velocity pushing you off the wall the wall helper cancels."),
                ButtonHelper.Create("Change Self Bot Mode", () => Movement.BotModeNames, (int)Movement.botMode, Movement.ApplyBotMode, "Changes how the self bot behaves."),
                new Module { name = "Lock Bot Owner", toolTip = "Stops the self bot's owner from changing."},
                ButtonHelper.Create("Change Pull Mod Method", () => Movement.PullMethodNames, Movement.pullMethod, Movement.ApplyPullMethod, "Changes how the pull mod moves you."),
                ButtonHelper.CreateNumeric("Change Pull Mod Power", 1, 32, 4, v => Movement.pullPowerScale = v * 0.25f, v => v * 25 + "%", "Changes the power of the pull mod."),
                ButtonHelper.CreateNumeric("Change Pull Mod Uphill Power", 0, 16, 4, v => Movement.pullUphillScale = v * 0.25f, v => v * 25 + "%", "Changes how much the pull mod pulls you upwards."),
                ButtonHelper.CreateNumeric("Change Timer Speed", 1, 50, Movement.timerPowerIndex, Movement.ApplyTimerSpeed, v => (v / 10f).ToString(), "Changes the speed of the timer mod."),
                ButtonHelper.CreateNumeric("Change Vel Boost Multiplier", 10, 30, Fun.VelBoostIndex, Fun.SetVelBoost, v => (v / 10f).ToString("0.0") + "x", "Changes the multiplier of the vel boost mod."),
                ButtonHelper.CreateNumeric("Change Teleport Distance", 1, 50, Fun.TeleportDistanceIndex, Fun.SetTeleportDistance, v => v + "m", "Changes the distance of the TP Up and TP Down mods."),
                ButtonHelper.CreateNumeric("Change Launch Strength", 5, 40, Fun.LaunchStrengthIndex, Fun.SetLaunchStrength, v => v.ToString(), "Changes the strength of the launch mod."),
                ButtonHelper.CreateNumeric("Change Wingsuit Speed", 5, 20, 10, v => Wingsuit.SpeedScale = v * 0.1f, v => (v * 10) + "%", "Changes how fast Wingsuit flies. Faster wings also need more room to turn."),
                ButtonHelper.CreateNumeric("Change Nail Limit", 2, 40, 20, v => Builds.SetLimit(BuildKind.Nail, v), v => v.ToString(), "Changes how many nails of Nail Gun stay in. The oldest one drops out first."),
                ButtonHelper.CreateNumeric("Change Zipline Limit", 1, 12, 6, v => Builds.SetLimit(BuildKind.Zipline, v), v => v.ToString(), "Changes how many of your ziplines can be up. The oldest one goes first."),
                ButtonHelper.CreateNumeric("Change Zipline Speed", 4, 30, 12, v => Ziplines.Speed = v, v => v + " m/s", "Changes how fast you can get on the ziplines of Zipline Builder."),
                ButtonHelper.CreateNumeric("Change Rail Limit", 1, 24, 12, v => Builds.SetLimit(BuildKind.Rail, v), v => v.ToString(), "Changes how many of your rails can stand. The oldest one goes first."),
                new Module { name = "Disable Edge Grinding", enableMethod =() => RailGrind.NoEdges = true, disableMethod =() => RailGrind.NoEdges = false, toolTip = "Makes Rail Grinding only work on rails and ziplines, and not on the edges of the map."},
                ButtonHelper.CreateNumeric("Change Pogo Height", 2, 12, 5, v => PogoStick.Top = v, v => v + "m", "Changes how high Pogo Stick can get you. Lower it if you feel sick."),
                ButtonHelper.CreateNumeric("Change Cannon Power", 6, 40, 16, v => HumanCannon.Power = v, v => v + " m/s", "Changes how fast a cannon shoots you out."),
                ButtonHelper.Create("cdSpeed", () => Movement.DriveSpeedNames, Movement.driveInt, Movement.ApplyDriveSpeed, "Changes the speed of the drive mod.", overlapText: "Change Drive Speed"),
                ButtonHelper.Create("Change Fast Ropes Speed", () => Movement.FastRopesSpeedNames, Movement.fastRopesInt, Movement.ApplyFastRopesSpeed, "Changes the speed of the Fast Ropes mod."),
                new Module { name = "Factored Speed Boost", toolTip = "Factors your current speed into the speed boost, giving you a positive effect even if you're tagged."},
                new Module { name = "Disable Max Speed Modification", toolTip = "Makes your max speed not change, so you can't be detected of using a speed boost."},
                ButtonHelper.CreateNumeric("Change Practice Players", 2, 20, 10, v => TagSpeedPractice.Players = v, v => v.ToString(), "Changes how many players Tag Speed Practice pretends are in the round."),
                ButtonHelper.CreateNumeric("Change Practice Tagged", 1, 20, 1, v => TagSpeedPractice.Tagged = v, v => v.ToString(), "Changes how many of them are tagged already."),
                new Module { name = "Practice As Tagger", enableMethod =() => TagSpeedPractice.Tagger = true, disableMethod =() => TagSpeedPractice.Tagger = false, toolTip = "Gives you the speed of a tagger instead of a runner."},
                ButtonHelper.CreateNumeric("Change Coach Jumps", 3, 10, 5, v => MovementCoach.Shown = v, v => v.ToString(), "Changes how many of your last jumps Movement Coach lists.", legal: true),
                new Module { name = "Disable Coach Line", enableMethod =() => MovementCoach.Line = false, disableMethod =() => MovementCoach.Line = true, toolTip = "Hides the line Movement Coach draws along your way.", legal = true},
                new Module { name = "Disable Trick Sounds", enableMethod =() => TrickScore.Sounds = false, disableMethod =() => TrickScore.Sounds = true, toolTip = "Turns off the sounds of Trick Score.", legal = true},
                new Module { name = "Friends Only Trick Score", enableMethod =() => TrickNet.FriendsOnly = true, disableMethod =() => TrickNet.FriendsOnly = false, toolTip = "Only shows your rank to your friends, and only shows you theirs.", legal = true},
                new Module { name = "Disable Size Changer Buttons", toolTip = "Disables the size changer's buttons, so hitting grip or trigger or whatever won't do anything."},

                new Module { name = "Macro Framestepper", enableMethod =() => Movement.frameStepper = true, disableMethod =() => Movement.frameStepper = false, toolTip = "Allows you to progress the macro frame by frame."},
                new Module { name = "Midpoint Macros", enableMethod =() => Movement.midpointMacros = true, disableMethod =() => Movement.midpointMacros = false, toolTip = "Allows for macros to be played from their middles." },
                new Module { name = "Direction Based Macros", enableMethod =() => Movement.directionBased = true, disableMethod =() => Movement.directionBased = false, toolTip = "Only plays macros if you match their velocity direction." },
                ButtonHelper.Create("Change Macro Playback Range", () => Movement.MacroPlaybackRangeNames, Movement.macroPlaybackRangeIndex, Movement.ApplyMacroPlaybackRange, "Changes the range where macros can play."),

                new Module { name = "Hand Oriented Strafe", toolTip = "Makes the strafe mods move you in the forward direction of your hand."},
                new Module { name = "Disable Camera Zoom", enableMethod =() => Important.disableCameraZoom = true, disableMethod =() => Important.disableCameraZoom = false, toolTip = "Stops the first person camera from zooming when holding C and scrolling."},
                ButtonHelper.CreateNumeric("Change First Person FOV", 3, 14, 9, v => Important.cameraFOV = v * 10f, v => (v * 10).ToString(), "Changes the field of view of the first person camera."),
                new Module { name = "FOV In Headset", aliases = new[] { "VR FOV", "Headset FOV", "VR Field of View", "High FOV" }, postMethod = Visual.HeadsetFOV, disableMethod = HeadsetFov.Hide, toolTip = "Makes the FOV mods, first person camera and Camera Mod change what you see in VR too. 90 is normal. This can cause motion sickness."},
                ButtonHelper.CreateNumeric("Change Headset FOV Strength", 1, 10, 10, v => HeadsetFov.strength = v / 10f, v => v * 10 + "%", "Changes how much of the field of view reaches your headset. Lower it if you feel sick."),
                ButtonHelper.CreateNumeric("Change Headset FOV Edge Darkening", 0, 10, 0, v => HeadsetFov.darkness = v / 10f, v => v == 0 ? "Off" : v * 10 + "%", "Darkens the edges of your view while your headset's field of view is changed, for comfort."),
                ButtonHelper.CreateNumeric("Change First Person Smoothing", 0, 10, 6, v => Important.cameraSmoothing = v, v => v == 0 ? "Off" : v.ToString(), "Changes how much the first person camera smooths your head movement."),
                new Module { name = "Remove First Person Roll", enableMethod =() => Important.removeCameraRoll = true, disableMethod =() => Important.removeCameraRoll = false, toolTip = "Keeps the first person camera level when you tilt your head."},
                ButtonHelper.CreateNumeric("Change Action Menu Hold Time", 2, 15, 5, v => Libraries.Interface.ActionMenu.holdTime = v / 10f, v => $"{v / 10f:0.0}s", "Changes how long you hold your right secondary button to open the Action Menu.", legal: true),
                new Module { name = "Action Menu Trigger Select", aliases = new[] { "Radial Menu Trigger Select" }, enableMethod =() => Libraries.Interface.ActionMenu.triggerOnly = true, disableMethod =() => Libraries.Interface.ActionMenu.triggerOnly = false, toolTip = "Makes the Action Menu only pick an option when you point at it and pull your <color=green>trigger</color>.", legal = true},
                ButtonHelper.Create("Change Utility Pad Button", () => Modules.Categories.Settings.MenuButtonNames, 2, v => Libraries.Interface.UtilityPad.button = v, "Changes which button opens the Utility Pad.", legal: true),
                ButtonHelper.Create("Change Utility Pad Hand", () => new[] { "Left", "Right" }, 0, v => Libraries.Interface.UtilityPad.rightHand = v == 1, "Changes which hand holds the Utility Pad and opens it. The other hand presses its buttons.", legal: true),
                new Module { name = "Disable Utility Pad Notifications", enableMethod =() => Libraries.Interface.UtilityPad.notify = false, disableMethod =() => Libraries.Interface.UtilityPad.notify = true, toolTip = "Stops the Utility Pad from telling you who in the room has mods or cheats.", legal = true},
                new Module { name = "Disable Stationary WASD Fly", toolTip = "Disables WASD Fly keeping you in-place when not moving."},
                new Module { name = "Mouse Hands", aliases = new[] { "PC Hands", "Cursor Hands", "Desktop Hands", "Pose Hands", "Walk Simulator Hands" }, enableMethod =() => MouseHands.enabled = true, disableMethod =() => { MouseHands.enabled = false; MouseHands.Stop(); }, toolTip = "Hold <color=green>left</color> or <color=green>right click</color> in Walk Simulator or WASD Fly to move that hand with your cursor and push off things. <color=green>Scroll</color> changes its reach, holding <color=green>Z</color> rotates it with the mouse and <color=green>middle click</color> looks around."},
                ButtonHelper.CreateNumeric("Change Two Mouse Arms Speed", 2, 30, 10, v => TwoMice.Speed = v / 10f, v => v * 10 + "%", "Changes how far your arms move with the mice of Two Mouse Arms."),
                new Module { name = "Swap Two Mouse Arms", enableMethod =() => TwoMice.Swap = true, disableMethod =() => TwoMice.Swap = false, toolTip = "Swaps which mouse moves which arm in Two Mouse Arms."},
                ButtonHelper.Create("Change One Controller Motion", () => OneController.Motions, 0, v => OneController.Motion = v, "Mirror moves the copied hand with yours. Opposite Step swings it the other way, so you can walk with one arm."),
                ButtonHelper.Create("Change One Controller Hand", () => OneController.Hands, 0, v => OneController.Holding = v, "Changes which controller you hold. Automatic takes the one that moves while the other lies still for 3 seconds."),
                ButtonHelper.Create("Change One Controller Button", () => OneController.Buttons, 0, v => OneController.Button = v, "Changes which button freezes the copied hand with a press and swaps hands when held."),
                new Module { name = "Disable Copied Grip", enableMethod =() => OneController.CopyGrip = false, disableMethod =() => OneController.CopyGrip = true, toolTip = "Stops the copied hand of One Controller Play from gripping and pulling the trigger with yours."},
                ButtonHelper.CreateNumeric("Change Triangle Teleport Time", 5, 30, 10, v => TriangleTeleport.HoldTime = v / 10f, v => $"{v / 10f:0.0}s", "Changes how long you look through Finger Triangle Teleport before you go."),
                ButtonHelper.Create("Change Left Toggle Button", () => ToggleGrip.Choices, 0, v => ToggleGrip.Choice[0] = v, "Changes which buttons of your left hand stay held with Hold To Toggle Grip.", legal: true),
                ButtonHelper.Create("Change Right Toggle Button", () => ToggleGrip.Choices, 0, v => ToggleGrip.Choice[1] = v, "Changes which buttons of your right hand stay held with Hold To Toggle Grip.", legal: true),
                ButtonHelper.CreateNumeric("Change Steady Hands Strength", 1, 10, 5, v => SteadyHands.Strength = v, v => v.ToString(), "Changes how much shaking Steady Hands takes out. Higher is calmer but your hand follows a bit later.", legal: true),
                new Module { name = "Steady Hands While Moving", enableMethod =() => SteadyHands.Walking = true, disableMethod =() => SteadyHands.Walking = false, toolTip = "Makes Steady Hands also filter the hands you move with, at a low strength.", legal = true},
                ButtonHelper.Create("Change Hand Drawing Button", () => HandShortcuts.DrawButtons, 0, v => HandShortcuts.DrawButton = v, "Changes what you hold to draw a shape for Hand Shortcuts.", legal: true),
                ButtonHelper.CreateNumeric("Change Hand Sign Time", 3, 20, 6, v => HandShortcuts.HoldTime = v / 10f, v => $"{v / 10f:0.0}s", "Changes how long you hold a hand sign before Hand Shortcuts counts it.", legal: true),

                new Module { name = "Networked Grapple Mods", method = Movement.NetworkedGrappleMods, toolTip = "Makes the spider man and grappling hook mods networked, showing the line for everyone. This requires a balloon."},

                new Module { name = "Elevated Sticky Drive", toolTip = "Makes you float higher in the air whenever you use Sticky Drive."},
                ButtonHelper.CreateNumeric("Change Hamster Ball Push", 5, 30, 15, v => HamsterBall.Strength = v / 10f, v => (v / 10f).ToString("0.0") + "x", "Changes how much faster than your hands the hamster ball turns."),
                ButtonHelper.CreateNumeric("Change Hamster Ball Visibility", 0, 10, 4, HamsterBall.SetVisible, v => v == 0 ? "Hidden" : v * 10 + "%", "Changes how well you see the ball around you. Lower is easier on your stomach. Others always see it."),
                new Module { name = "Disable Hamster Ball Bumps", enableMethod =() => HamsterBall.NoBumps = true, disableMethod =() => HamsterBall.NoBumps = false, toolTip = "Stops the hamster balls of others from pushing yours."},
                ButtonHelper.CreateNumeric("Change Paint Gel Bounce", 4, 16, 8, v => PaintGels.Power = v, v => v + " m/s", "Changes how hard blue gel throws you."),
                ButtonHelper.CreateNumeric("Change Paint Gel Speed", 6, 25, 14, v => PaintGels.TopSpeed = v, v => v + " m/s", "Changes how fast you can get on orange gel."),
                ButtonHelper.CreateNumeric("Change Gravity Planet Size", 15, 80, 35, v => GravityPlanets.Size = v / 10f, v => (v / 10f).ToString("0.0") + "m", "Changes the radius of the next planet you place.", getStep: () => 5),
                ButtonHelper.Create("Change Gravity Planet Look", () => GravityPlanets.LookNames, 5, v => GravityPlanets.Style = v, "Changes how the next planet you place looks."),
                ButtonHelper.CreateNumeric("Change Gravity Planet Turn Speed", 1, 10, 3, GravityPlanets.SetTurnSpeed, v => v.ToString(), "Changes how fast you get turned upright when you land on a planet or leave it. Lower is slower and easier on your stomach."),
                new Module { name = "Friends Only Gels, Balls And Planets", enableMethod =() => GelNet.FriendsOnly = true, disableMethod =() => GelNet.FriendsOnly = false, toolTip = "Only shows your hamster ball, paint gels and planets to your friends, and only shows you theirs."},
                new Module { name = "Disable Gels And Planets Of Others", enableMethod =() => GelNet.OnlyMine = true, disableMethod =() => GelNet.OnlyMine = false, toolTip = "Hides the paint gels and planets of other people, so they never move you."},
                new Module { name = "High Quality Portals", toolTip = "Makes the view through the portals sharper and shows portals inside portals up to three deep. Costs more frames." },

            },
            ["Rig Settings"] = new[]
            {
                new Module { name = "Exit Rig Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings page."},
                new Module { name = "Disable Networked Ragdoll Sounds", toolTip = "Stops the sound of Ragdoll Rig from being sent through your microphone to other players."},
                new Module { name = "Move Hands With PC Click", enableMethod =() => Important.movePCHandsWithClick = true, disableMethod =() => Important.movePCHandsWithClick = false, toolTip = "Moves your right hand to where your cursor is pointing when using PC Button Click."},

                ButtonHelper.Create("Change Arm Length", () => Movement.ArmLengthNames, Movement.longarmCycle, Movement.ApplyArmLength, "Changes the length of the long arm mods."),
                ButtonHelper.CreateNumeric("Change Seated Height", 0, SeatedHeight.Limit, SeatedHeight.Amount, v => SeatedHeight.Amount = v, v => v + " cm", "Changes how much higher Seated Height puts your head above your hands."),
                ButtonHelper.Create("Change Human Rig Mode", () => HumanRig.ModeNames, HumanRig.Mode, mode => HumanRig.Mode = mode, "Changes who your legs are. Double Rig flashes your own rig between both halves. Photon Bot uses one of your Internal or External Photon Bots, which looks solid."),
                new Module { name = "Human Rig Show Real Flicker", enableMethod =() => HumanRig.ShowFlicker = true, disableMethod =() => HumanRig.ShowFlicker = false, toolTip = "Shows your human rig flickering between both halves the way others see it, instead of both halves at once. Only for the double rig mode."},
                ButtonHelper.Create("Change Mech Mode", () => MechRig.ModeNames, MechRig.Mode, mode => MechRig.Mode = mode, "Changes who the parts of your mech are. Double Rig flashes your own rig between all of them. Photon Bots uses three of your Internal or External Photon Bots, which looks solid."),
                ButtonHelper.Create("Change Prediction Amount", () => Movement.PredictionAmountNames, Movement.predInt, Movement.ApplyPredictionAmount, "Changes the power of the predictions."),
                new Module { name = "Pass World Scale Checks", enableMethod =() => Movement.passWorldScaleCheck = true, disableMethod =() => Movement.passWorldScaleCheck = false, toolTip = "Disables the Steam Long Arms mod when your hands are close to your head."},
                new Module { name = "Non-Togglable Ghost", toolTip = "Makes the ghost mod only activate when holding down the button."},
                new Module { name = "Non-Togglable Invisible", toolTip = "Makes the invisible mod only activate when holding down the button"},
                new Module { name = "Splash Intercourse", toolTip = "Splashes water when \"impacting\" another player with the intercourse gun."},
                new Module { name = "Reverse Intercourse", toolTip = "Turns you into the receiver when using the intercourse gun."},
                new Module { name = "Silent Flip", aliases = new[] { "Silent Backflip" }, toolTip = "Makes you backflip without rotating your camera" },
                ButtonHelper.CreateNumeric("Joystick Rotation Speed", 1, 5, 1, null, v => v.ToString(), "Changes the speed of the joystick rotation."),
                ButtonHelper.CreateNumeric("Change Spin Speed", 10, 720, Rig.SpinBotSpeed, v => Rig.SpinBotSpeed = v, v => v + "°", "Changes how fast the Spin Bot spins your body. Higher is faster."),

            },

            ["Projectile Settings"] = new[]
            {
                new Module { name = "Exit Projectile Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings menu.", legal = true},

                ButtonHelper.Create("Change Projectile", () => ThrowableProjectiles.GetAll()?.Select(e => e.Name).ToArray() ?? Array.Empty<string>(), Projectile.ProjectileMode, v => Projectile.ProjectileMode = v, toolTip: "Changes the projectile of the projectile mods."),
                new Module { name = "Random Projectile", toolTip = "Makes the projectiles random." },
                new Module { name = "Random Direction", toolTip = "Makes the projectiles go everywhere." },
                new Module { name = "Random Color", toolTip = "Makes the projectiles random colors." },

                new Module { name = "Alternate Projectile Hand", toolTip = "Constantly swaps the hand that the projectile mods shoot from." },
                new Module { name = "Left Handed Projectile", toolTip = "Allows you to shoot projectiles from your left hand as well." },

                new Module { name = "Both Handed Projectile", toolTip = "Allows you to shoot projectiles from your both hands." },

                ButtonHelper.Create("Change Shoot Speed", () => Projectile.ShootStrengthNames, Projectile.shootCycle, Projectile.ApplyShootSpeed, "Changes the speed of shooting projectiles."),
                new Module { name = "Shoot Projectile", toolTip = "Shoots projectiles like a gun." },

                new Module { name = "Include Hand Velocity", toolTip = "Adds the hand velocity to the projectile velocity." },

                new Module { name = "Rainbow Projectile", toolTip = "Makes the projectiles' color be rainbow." },
                new Module { name = "Hard Rainbow Projectile", toolTip = "Makes the projectiles' color be a harsher form of rainbow." },

                new Module { name = "Custom Colored Projectile", toolTip = "Makes the projectile color the custom color (buttons above)." },

                ButtonHelper.CreateNumeric("RedProj", 0, 10, Fun.red, Projectile.ApplyRed, v => v.ToString(), "Makes projectiles more red.", overlapText: "Red"),
                ButtonHelper.CreateNumeric("GreenProj", 0, 10, Fun.green, Projectile.ApplyGreen, v => v.ToString(), "Makes projectiles more green.", overlapText: "Green"),
                ButtonHelper.CreateNumeric("BlueProj", 0, 10, Fun.blue, Projectile.ApplyBlue, v => v.ToString(), "Makes projectiles more blue.", overlapText: "Blue"),

                new Module { name = "Friend Sided Projectile", enableMethod =() => Projectile.friendSided = true, disableMethod =() => Projectile.friendSided = false, toolTip = "Makes projectiles only appear for you and your friends on the menu." },
                ButtonHelper.CreateNumeric("Friend Projectile Scale", 1, 5, Projectile.friendProjectileScale, Projectile.ApplyFriendProjectileScale, v => v.ToString(), "Changes the scale of projectiles sent by the Friend system."),
                new Module { name = "Client Sided Projectile", enableMethod =() => Projectile.clientSided = true, disableMethod =() => Projectile.clientSided = false, toolTip = "Makes projectiles only appear for you." },

                new Module { name = "Override Projectile Index", method =() => SnowballModels.enabled = true, disableMethod =() => SnowballModels.enabled = false, toolTip = "Forces a specific projectile index on the random projectiles you pick up. The projectile mods use the one picked in Change Projectile." },
                ButtonHelper.CreateNumeric("Change Projectile Index", 0, 15, Projectile.targetProjectileIndex, Projectile.ApplyProjectileIndex, v => (v + 1).ToString(), "Changes the targetted projectile index on the \"Override Projectile Index\" mod."),

                ButtonHelper.CreateNumeric("Change Projectile Delay", -1, 20, Projectile.projDebounceIndex, Projectile.ApplyProjectileDelay, Projectile.DisplayProjectileDelay, "Gives the projectiles a delay before spawning another.", onCycle: Projectile.ProjectileDelayWarning),
                new Module { name = "Send Projectiles With Bots", enableMethod =() => Projectile.sendWithBots = true, disableMethod =() => Projectile.sendWithBots = false, toolTip = "Your photon bots launch the projectiles you can't send yet because of the rate limit, with the same position, direction, color and size. Works with every projectile mod." },

                ButtonHelper.CreateNumeric("Change Snowball Size", 0, Projectile.MaximumSnowballSize, Projectile._snowballSize, Projectile.ApplySnowballSize, v => (v + 1).ToString(), "Changes the size of the growing snowballs.", overlapText: "Change Growing Snowball Size"),
                new Module { name = "Random Growing Snowball Size", isTogglable = false, toolTip = "Randomizes the size of the growing snowballs." },
                ButtonHelper.CreateNumeric("Change Snowball Multiplication Factor", 1, 5, Projectile.snowballMultiplicationFactor, Projectile.ApplySnowballMultiplicationFactor, v => v.ToString(), "Changes the multiplication factor of the snowballs."),

                new Module { name = "Disable Snowball Impact Effect", method = Projectile.DisableSnowballImpactEffect, toolTip = "Disables the impact effect that people get when hit with snowballs."},
            },

            ["Room Mods"] = new[]
            {
                new Module { name = "Exit Room Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},

                new Module { name = "Room Creator", method = Room.RoomCreator, isTogglable = false, toolTip = "Create your own custom room!"},

                new Module { name = "Disconnect", method =() => { if (Manager.GetIndex("Confirm Disconnect").enabled && ManagerRegistry.NetworkSystem.InRoom) Prompt("Are you sure you want to disconnect from the room?", ("Disconnect", () => ManagerRegistry.NetworkSystem.ReturnToSinglePlayer()), ("Cancel", null)); else ManagerRegistry.NetworkSystem.ReturnToSinglePlayer(); }, isTogglable = false, toolTip = "Disconnects you from the the room.", legal = true},
                new Module { name = "Reconnect", aliases = new[] { "Rejoin" }, method = Room.Reconnect, isTogglable = false, toolTip = "Reconnects you from and to the the room.", legal = true},

                new Module { name = "Cancel Reconnect", method = Room.CancelReconnect, isTogglable = false, toolTip = "Cancels the reconnection loop.", legal = true},

                new Module { name = "Join Last Room", method =() => Rejoin(lastRoom), isTogglable = false, toolTip = "Joins the last room you left.", legal = true},
                new Module { name = "Room History", aliases = new[] { "Recent Rooms" }, method = Room.ShowRoomHistory, isTogglable = false, toolTip = "Shows the last 30 rooms you were in. Click one to join it.", legal = true},
                new Module { name = "Join Random", method = JoinRandom, isTogglable = false, toolTip = "Joins a random public room.", legal = true},
                new Module { name = "Lobby Hopper", enableMethod = Room.EnableLobbyHopper, method = Room.LobbyHopper, toolTip = "Joins a random public room every 30 seconds.", legal = true},

                new Module { name = "Room Vote", aliases = new[] { "Poll", "Vote Board" }, enableMethod = RoomVote.Enable, method = RoomVote.Update, disableMethod = RoomVote.Disable, toolTip = "Lets you and others with this on ask the room a question. Press an answer with a finger or your mouse.", legal = true},
                new Module { name = "Ask the Room", aliases = new[] { "Start Vote", "Start Poll" }, method = RoomVote.AskRoom, isTogglable = false, toolTip = "Asks everyone with Room Vote on a question with two to four answers.", legal = true},
                new Module { name = "Vote on Map", method = RoomVote.AskMap, isTogglable = false, toolTip = "Asks everyone with Room Vote on which of four maps to play next.", legal = true},
                new Module { name = "Vote on Minigame", method = RoomVote.AskMinigame, isTogglable = false, toolTip = "Asks everyone with Room Vote on which of four minigames to play next.", legal = true},
                new Module { name = "Ready Check", method = RoomVote.ReadyCheck, isTogglable = false, toolTip = "Asks everyone with Room Vote on if they are ready, and shows who you are waiting for.", legal = true},
                new Module { name = "End Room Vote", method = RoomVote.EndVote, isTogglable = false, toolTip = "Ends your vote now and shows the result.", legal = true},
                ButtonHelper.CreateNumeric("Change Vote Time", 2, 12, 3, v => RoomVote.Seconds = v * 10, v => (v * 10) + "s", "Changes how long your votes last. 30s is the default.", legal: true),
                new Module { name = "Friends Only Social Mods", enableMethod =() => SocialNet.FriendsOnly = true, disableMethod =() => SocialNet.FriendsOnly = false, toolTip = "Only shares your Room Vote, Entrance Card and Scrim Brackets with your friends.", legal = true},


                new Module { name = "Create Public", method =() => CreateRoom(RandomRoomName(), true), isTogglable = false, toolTip = "Creates a public room."},
                new Module { name = "Create Private", method =() => CreateRoom(RandomRoomName(), false), isTogglable = false, toolTip = "Creates a private room.", legal = true},

                new Module { name = "Fast Disconnect", method =() => SinglePlayer.enabled = true, disableMethod =() =>  SinglePlayer.enabled = false, toolTip = "Uses the fastest method of disconnecting possible.", legal = true},
                new Module { name = "Quick Join Room", enableMethod =() => RoomConnection.FindRoom.quick = true, disableMethod =() => RoomConnection.FindRoom.quick = false, toolTip = "Makes joining rooms by code faster. Remembers which region each room is in and checks the closest regions first.", legal = true},
                new Module { name = "Join Menu Room", method =() => JoinRoom($"<$iiMenu^2_{PluginInfo.Version}>"), isTogglable = false, toolTip = "Connects you to a room that is exclusive to <b>ii's Stupid Menu²</b> users.", legal = true},

                new Module { name = "Bypass Join Room Type", enableMethod =() => JoinedRoom.enabled = true, disableMethod =() => JoinedRoom.enabled = false, toolTip = "Bypasses the immediate disconnection when trying to join a room that is in another map."},

                new Module { name = "Auto Join Room", method =() => Prompt("What room would you like to join?", true, ("Done", () => Room.QueueRoom(keyboardInput)), ("Cancel", null)), isTogglable = false, toolTip = "Automatically attempts to connect to whatever room you desire every couple of seconds until connected.", legal = true},

                new Module { name = "Auto Join Room \"RUN\"", method =() => Room.QueueRoom("RUN"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"RUN\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"HIDE\"", method =() => Room.QueueRoom("HIDE"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"HIDE\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"DAISY\"", method =() => Room.QueueRoom("DAISY"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"DAISY\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"DAISY09\"", method =() => Room.QueueRoom("DAISY09"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"DAISY09\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"JV3U\"", method =() => Room.QueueRoom("JV3U"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"JV3U\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"J3VU\"", method =() => Room.QueueRoom("J3VU"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"J3VU\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"PBBV\"", method =() => Room.QueueRoom("PBBV"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"PBBV\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"BOT\"", method =() => Room.QueueRoom("BOT"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"BOT\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"LUCIO\"", method =() => Room.QueueRoom("LUCIO"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"LUCIO\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"MBEACHY\"", method =() => Room.QueueRoom("MBEACHY"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"MBEACHY\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"CREATOR\"", method =() => Room.QueueRoom("CREATOR"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"CREATOR\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"VEN1\"", method =() => Room.QueueRoom("VEN1"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"VEN1\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"SREN16\"", method =() => Room.QueueRoom("SREN16"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"SREN16\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"SREN17\"", method =() => Room.QueueRoom("SREN17"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"SREN17\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"SREN18\"", method =() => Room.QueueRoom("SREN18"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"SREN18\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"HELP\"", method =() => Room.QueueRoom("HELP"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"HELP\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"STATUE\"", method =() => Room.QueueRoom("STATUE"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"STATUE\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"ECHO\"", method =() => Room.QueueRoom("ECHO"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"ECHO\" every couple of seconds until connected." },

                new Module { name = "Auto Join Room \"MOD\"", method =() => Room.QueueRoom("MOD"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"MOD\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"MODS\"", method =() => Room.QueueRoom("MODS"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"MODS\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"HACK\"", method =() => Room.QueueRoom("HACK"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"HACK\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"HACKER\"", method =() => Room.QueueRoom("HACKER"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"HACKER\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"LEMUR\"", method =() => Room.QueueRoom("LEMUR"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"LEMUR\" every couple of seconds until connected. Lemming joins this code very often." },
                new Module { name = "Auto Join Room \"JMANCURLY\"", method =() => Room.QueueRoom("JMANCURLY"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"JMANCURLY\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"JMAN\"", method =() => Room.QueueRoom("JMAN"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"JMAN\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"ELLIOT\"", method =() => Room.QueueRoom("ELLIOT"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"ELLIOT\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"TYLERVR\"", method =() => Room.QueueRoom("TYLERVR"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"TYLERVR\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"JUANGTAG\"", method =() => Room.QueueRoom("JUANGTAG"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"JUANGTAG\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"GHOST\"", method =() => Room.QueueRoom("GHOST"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"GHOST\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"GULLIBLE\"", method =() => Room.QueueRoom("GULLIBLE"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"GULLIBLE\" every couple of seconds until connected." },

                new Module { name = "Auto Join Room \"GAY\"", method =() => Room.QueueRoom("GAY"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"GAY\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"FURRY\"", method =() => Room.QueueRoom("FURRY"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"FURRY\" every couple of seconds until connected." },
                new Module { name = "Auto Join Room \"FORSAKEN\"", method =() => Room.QueueRoom("FORSAKEN"), isTogglable = false, toolTip = "Automatically attempts to connect to room \"FORSAKEN\" every couple of seconds until connected." },
            },

            ["Important Mods"] = new[]
            {
                new Module { name = "Exit Important Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},

                new Module { name = "Exit Gorilla Tag", aliases = new[] { "Quit Gorilla Tag", "Exit Game", "Quit Game", "Exit App", "Quit App", "LOSERCORE Playlist" }, method = () => Prompt("Are you sure you want to exit Gorilla Tag?", ("Yes", () => { Preferences.Save(); Application.Quit(); }), ("No", null)), isTogglable = false, toolTip = "Closes Gorilla Tag.", legal = true},
                new Module { name = "Restart Gorilla Tag", aliases = new[] { "Restart Game", "Restart App" }, method = () => Prompt("Are you sure you want to restart Gorilla Tag?", ("Yes", Important.RestartGame), ("No", null)), isTogglable = false, toolTip = "Restarts Gorilla Tag.", legal = true},
                new Module { name = "Open Gorilla Tag Folder", method = Important.OpenGorillaTagFolder, isTogglable = false, toolTip = "Opens the folder in which your game is located.", legal = true},

                new Module { name = "Discord RPC", aliases = new[] { "Self Tracker" }, method = Important.DiscordRPC, disableMethod = Important.DisableDiscordRPC, toolTip = "Gives you a indicator on Discord that you are using ii's Stupid Menu.", legal = true},
                new Module { name = "Utility Ring", aliases = new[] { "Sentinel Client", "Sentinel Ring" }, method = Libraries.Interface.UtilityRing.Run, disableMethod = Libraries.Interface.UtilityRing.Disable, toolTip = "A ring of players, room, music and settings controls on your hand. Click the joystick of the menu hand to open it, and point with the other hand." },
                new Module { name = "Utility Pad", aliases = new[] { "LibrePad", "Utility Tablet", "Info Tablet", "Info Checker" }, enableMethod = Libraries.Interface.UtilityPad.Enable, postMethod = Libraries.Interface.UtilityPad.Run, disableMethod = Libraries.Interface.UtilityPad.Disable, toolTip = "A tablet on your hand with room, player and music controls. Press <color=green>left grip</color> to open or close it, and press its buttons with your other hand.", legal = true, settings = "Change Utility Pad Button"},
                new Module { name = "Action Menu", aliases = new[] { "VRChat Action Menu", "Radial Menu", "Expression Menu" }, enableMethod = Libraries.Interface.ActionMenu.Enable, method = Libraries.Interface.ActionMenu.Run, disableMethod = Libraries.Interface.ActionMenu.Disable, toolTip = "Hold your right secondary button to open a wheel on your right hand. Point the joystick at an option and let go to pick it, or pull the trigger. Press the button again to close it. If that button opens your menu, tap it to open or close the menu." },

                new Module { name = "Auto Setups", aliases = new[] { "Mod Profiles", "Context Profiles", "Auto Presets" }, enableMethod = AutoSetups.Enable, method = AutoSetups.Update, disableMethod = AutoSetups.Disable, toolTip = "Turns on mods you picked while you are in a map, mode or kind of room, and off again when you leave. It never turns on detected mods.", legal = true},
                new Module { name = "Edit Auto Setups", method = AutoSetups.ShowSetups, isTogglable = false, toolTip = "Shows your setups and what they changed, so you can make and change them.", legal = true},
                new Module { name = "Mod Of The Day", aliases = new[] { "Random Mod", "Suggested Mod" }, enableMethod = ModOfTheDay.Enable, method = ModOfTheDay.Update, disableMethod = ModOfTheDay.Disable, toolTip = "Shows a mod you never used on the main page each day, with a button to try it for a minute and a surprise button.", legal = true},
                new Module { name = "Player Journal", aliases = new[] { "Play Streak", "Lifetime Stats", "Stats Page" }, enableMethod = PlayerJournal.Enable, method = PlayerJournal.Update, disableMethod = PlayerJournal.Disable, toolTip = "Counts your play time, tags, speed, maps, friends and mods for each day. It stays on your computer and only counts while this is on.", legal = true},
                new Module { name = "Open Player Journal", aliases = new[] { "Journal Page" }, method = PlayerJournal.Open, isTogglable = false, toolTip = "Puts your journal in front of you. Press it with a finger or your mouse, and carry it with <color=green>grip</color>.", legal = true},
                new Module { name = "Clear Player Journal", method = PlayerJournal.Clear, isTogglable = false, toolTip = "Deletes everything in your journal.", legal = true},

                new Module { name = "Media Integration", aliases = new[] { "Spotify" }, enableMethod =() => Libraries.QuickSongWS.QuickSong.EnsureInstalled("Media Integration"), method = Important.MediaIntegration, disableMethod = Important.DisableMediaIntegration, toolTip = "Shows you what media you are watching/listening to in the top left. To switch media, open the menu and use your left joystick.", legal = true},
                new Module { name = "Haptic Suit", aliases = new[] { "bHaptics", "TactSuit", "Haptic Vest", "Haptic Feedback", "TactGlove", "Tactosy" }, enableMethod = HapticSuit.Enable, method = HapticSuit.Update, disableMethod = HapticSuit.Disable, toolTip = "Plays what happens to you in the game on your bHaptics vest, arms, hands, head and feet. Open the bHaptics Player on this PC first.", legal = true, settings = "Change Haptic Suit Strength"},
                new Module { name = "Hold To Toggle Grip", aliases = new[] { "Toggle Grip", "Sticky Grip", "Grip Toggle", "Toggle Trigger", "Accessibility" }, enableMethod = ToggleGrip.Enable, method = ToggleGrip.Update, disableMethod = ToggleGrip.Disable, toolTip = "Press <color=green>grip</color> once to keep holding and again to let go. A small hand floats over your hand while it is held.", settings = "Change Left Toggle Button", legal = true},
                new Module { name = "Steady Hands", aliases = new[] { "Tremor Filter", "Hand Smoothing", "Smooth Hands", "Shaky Hands", "Accessibility" }, enableMethod =() => SteadyHands.On = true, disableMethod =() => SteadyHands.On = false, toolTip = "Takes the shaking out of your hands for the menu, guns and drawing. How you move stays the same.", settings = "Change Steady Hands Strength", legal = true},
                new Module { name = "Hand Shortcuts", aliases = new[] { "Hand Gestures", "Hand Signs", "Gesture Binds", "Draw Shortcuts", "Thumbs Up" }, enableMethod = HandShortcuts.Enable, method = HandShortcuts.Update, disableMethod = HandShortcuts.Disable, toolTip = "Hold <color=green>grip</color> and <color=green>trigger</color> and draw a shape, or hold a thumbs up, thumbs down or a finger up, to switch the mods you bound to it in the Keybind Settings. On PC hold <color=green>J</color> and draw with the mouse.", settings = "Change Hand Drawing Button", legal = true},

                new Module { name = "Anti Hand Tap", enableMethod =() => HandTaps.enabled = true, disableMethod =() => HandTaps.enabled = false, toolTip = "Stops all hand tap sounds from being played."},
                new Module { name = "Replays", method = Libraries.Core.Replays.OpenReplays, isTogglable = false, toolTip = "Opens your saved replays.", legal = true},
                new Module { name = "Camera Tools", aliases = new[] { "Camera Paths", "Green Screen", "Vertical Camera", "Video Export" }, method =() => CurrentCategoryName = "Camera Category", isTogglable = false, toolTip = "Opens camera paths, photos, video export, the drone, the auto director, vertical video and the green screen.", legal = true},
                new Module { name = "Camera Mod", enableMethod = Important.EnableCameraMod, postMethod = Important.CameraModUpdate, disableMethod = Important.DisableCameraMod, toolTip = "Spawns a physical camera you can hold. Grab the handles with <color=green>grip</color> and press the buttons with your finger. Hold <color=green>X</color> and <color=green>Y</color> and pull your <color=green>right joystick</color> down to bring it back in front of you. The red button controls OBS, turn on its WebSocket server first.", legal = true},
                new Module { name = "Minimap", aliases = new[] { "Mini Map", "Top Down Camera" }, method = Important.Minimap, disableMethod = Important.DisableMinimap, toolTip = "Shows a camera above you in the top corner of your computer screen.", settings = "Change Minimap Side"},
                new Module { name = "Custom Computer", enableMethod = CustomComputer.Enable, method = CustomComputer.Update, disableMethod = CustomComputer.Disable, toolTip = "Replaces every computer with one that matches your menu. Use the <color=green>arrow keys</color> to move, <color=green>Enter</color> to open and <color=green>Back</color> to return. You can change game settings, toggle mods, type commands and turn plugins on or off.", legal = true},
                new Module { name = "Casting Mod", aliases = new[] { "Caster", "Broadcast Camera" }, enableMethod = Important.EnableCastingMod, postMethod = Important.CastingModUpdate, disableMethod = Important.DisableCastingMod, toolTip = "Puts your computer's camera on any player, with overlays for people watching your screen. Press <color=green>C</color> on your keyboard for the window, or <color=green>X</color> in VR for a camera you can hold.", legal = true},
                new Module { name = "First Person Camera", enableMethod = Important.EnableFPC, postMethod = Important.MoveFPC, disableMethod = Important.DisableFPC, toolTip = "Makes your camera output what you see in VR.", legal = true, settings = "Change First Person FOV"},
                new Module { name = "Force Enable Hands", enableMethod =() => Important.ForceEnableHands(), disableMethod =() => Important.ForceEnableHands(false), toolTip = "Prevents your hands from disconnecting.", legal = true},
                new Module { name = "Visible In Steam Overlay", aliases = new[] { "Visible Gorilla", "Stay Visible", "SteamVR Menu", "SteamVR Dashboard", "Show Body In Overlay" }, enableMethod =() => OverlayBody.enabled = true, disableMethod =() => OverlayBody.enabled = false, toolTip = "Keeps your body and your moving hands visible while the Steam overlay is open, for you and everyone else. Your hands still can't touch anything until you close it.", legal = true},

                new Module { name = $"Oculus Report Menu {Bracket("green", "X")}", method = Important.OculusReportMenu, toolTip = "Opens the Oculus report menu when holding <color=green>X</color>."},

                new Module { name = "Accept TOS", enableMethod =() => TermsOfService.enabled = true, method = Important.AcceptTOS, disableMethod =() => TermsOfService.enabled = false, toolTip = "Accepts the Terms of Service for you."},
                new Module { name = "Bypass K-ID Restrictions", displayName = "Bypass k-ID Restrictions", method =() => Permissions.enabled = true, disableMethod =() => Permissions.enabled = false, toolTip = "Bypasses the permission restrictions held by k-ID for underage users."},

                new Module { name = "Custom Servers", enableMethod = CustomServers.Enable, disableMethod = CustomServers.Disable, toolTip = "Plays on a custom server instead of the game's own servers. Your game login is never sent to it."},
                new Module { name = "Custom Server Address", method =() => Prompt($"What custom server would you like to use? Currently {CustomServers.Address}", true, ("Done", () => CustomServers.Address = keyboardInput), ("Cancel", null)), isTogglable = false, toolTip = "Sets the server that <color=green>Custom Servers</color> connects to."},

                new Module { name = "Copy Player Position", method = Important.CopyPlayerPosition, isTogglable = false, toolTip = "Copies the current player position to the clipboard.", legal = true },
                new Module { name = "Copy My Nickname", method = Fun.CopyMyNickname, isTogglable = false, toolTip = "Copies your nickname to the clipboard.", legal = true},
                new Module { name = "Copy My ID", method = Fun.CopyMyId, isTogglable = false, toolTip = "Copies your userid to the clipboard.", legal = true},
                new Module { name = "Copy Room Name", method = Fun.CopyRoomName, isTogglable = false, toolTip = "Copies the current room name to the clipboard.", legal = true},
                new Module { name = "Copy Room Size", method = Fun.CopyRoomSize, isTogglable = false, toolTip = "Copies the current room's player count (n/m) to the clipboard.", legal = true},
                new Module { name = "Copy Master Name", method = Fun.CopyMasterName, isTogglable = false, toolTip = "Copies the master client's nickname to the clipboard.", legal = true},
                new Module { name = "Copy All Nicknames", method = Fun.CopyAllNicknames, isTogglable = false, toolTip = "Copies every player's nickname in the room to the clipboard.", legal = true},
                new Module { name = "Mothership ID Gun", method = Fun.MothershipIdGun, toolTip = "Copies the mothership ID of whoever your hand desires to your clipboard.", legal = true},
                new Module { name = "Copy Current Time", method = Fun.CopyCurrentTime, isTogglable = false, toolTip = "Copies your current local time to the clipboard.", legal = true},
                new Module { name = "Copy Current Scene", method = Fun.CopyCurrentScene, isTogglable = false, toolTip = "Copies the active scene name to the clipboard.", legal = true},
                new Module { name = "Copy Head Position", method = Fun.CopyHeadPosition, isTogglable = false, toolTip = "Copies your head's rig target position to the clipboard.", legal = true},
                new Module { name = "Copy Body Position", method = Fun.CopyBodyPosition, isTogglable = false, toolTip = "Copies your body's transform position to the clipboard.", legal = true},
                new Module { name = "Copy My Color", method = Fun.CopyMyColor, isTogglable = false, toolTip = "Copies your player color hex code to the clipboard.", legal = true},
                new Module { name = "Copy My Ping", method = Fun.CopyMyPing, isTogglable = false, toolTip = "Copies your current ping to the clipboard.", legal = true},
                new Module { name = "Copy My FPS", method = Fun.CopyMyFps, isTogglable = false, toolTip = "Copies your current frame rate to the clipboard.", legal = true},
                new Module { name = "Copy My Scale", method = Fun.CopyMyScale, isTogglable = false, toolTip = "Copies your current rig scale to the clipboard.", legal = true},
                new Module { name = "Clear Clipboard", method = Fun.ClearClipboard, isTogglable = false, toolTip = "Wipes your clipboard.", legal = true},
                new Module { name = "Property Viewer", method = Fun.PropertyViewer, isTogglable = false, toolTip = "Copies every custom property of the current room to your clipboard.", legal = true},
                new Module { name = "Player Property Viewer", method = Fun.PlayerPropertyViewer, isTogglable = false, toolTip = "Copies every custom property of every player in the room to your clipboard.", legal = true},

                new Module { name = "Clear Notifications", method = Notifications.Clear, isTogglable = false, toolTip = "Clears your notifications.", legal = true},
                new Module { name = "Rejoin Room", method = Fun.RejoinRoom, isTogglable = false, toolTip = "Leaves the current room and rejoins it instantly.", legal = true},

                new Module { name = "Anti AFK", enableMethod =() => ManagerRegistry.PhotonNetworkController.disableAFKKick = true, disableMethod =() => ManagerRegistry.PhotonNetworkController.disableAFKKick = false, toolTip = "Doesn't let you get kicked for being AFK."},
                new Module { name = "Disable Network Triggers", enableMethod =() => JoinTriggers.enabled = true, disableMethod =() => JoinTriggers.enabled = false, toolTip = "Disables the network triggers, so you can change maps without disconnecting."},
                new Module { name = "Disable Map Triggers", enableMethod =() => GetObject("Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab").SetActive(false), disableMethod =() => GetObject("Environment Objects/TriggerZones_Prefab/ZoneTransitions_Prefab").SetActive(true), toolTip = "Disables the map triggers, so you can change maps without loading them."},
                new Module { name = "Remove Ads", enableMethod =() => GetObject("Networking Scripts/BundleManager").SetActive(false), disableMethod =() => GetObject("Networking Scripts/BundleManager").SetActive(true), toolTip = "Disables the BundleManager object, which removes the game's ads."},
                new Module { name = "Disable Quit Box", enableMethod =() => QuitBoxes.enabled = false, disableMethod =() => QuitBoxes.enabled = true, toolTip = "Disables the box under the map that closes your game."},
                new Module { name = "Physical Quit Box", enableMethod = Important.PhysicalQuitbox, disableMethod = Important.DisablePhysicalQuitbox, toolTip = "Makes the quitbox physical, letting you see and walk on it."},
                new Module { name = "Stump Quit Box", enableMethod =() => QuitBoxes.teleportToStump = true, disableMethod =() => QuitBoxes.teleportToStump = false, toolTip = "Disables the box under the map that closes your game."},
                new Module { name = "Block on Mute", method = Important.BlockOnMute, toolTip = "Disables any muted players' rig unless you need to see them."},

                new Module { name = "Steam Refund Timer", method =() => { if (playTime > 6000f) { Notifications.information["REFUND"] = "Refund soon"; } else { Notifications.information.Remove("REFUND"); } }, enableMethod = Important.CheckNewAcc, disableMethod =() => Notifications.information.Remove("REFUND"), toolTip = "Alerts you when you are nearby the steam refund time."},
                new Module { name = "Advanced Ban Message", enableMethod =() => ErrorMessages.enabled = true, disableMethod =() => ErrorMessages.enabled = false, toolTip = "Shows more information, such as remaining time and unban date, when banned.", legal = true},

                new Module { name = "120 FPS", method =() => Important.CapFPS(120), toolTip = "Caps your FPS at 120 frames per second."},
                new Module { name = "90 FPS", method =() => Important.CapFPS(90), toolTip = "Caps your FPS at 90 frames per second."},
                new Module { name = "72 FPS", method =() => Important.CapFPS(72), toolTip = "Caps your FPS at 72 frames per second."},
                new Module { name = "60 FPS", method =() => Important.CapFPS(60), toolTip = "Caps your FPS at 60 frames per second."},
                new Module { name = "45 FPS", method =() => Important.CapFPS(45), toolTip = "Caps your FPS at 45 frames per second."},
                new Module { name = "30 FPS", method =() => Important.CapFPS(30), toolTip = "Caps your FPS at 30 frames per second."},
                new Module { name = "15 FPS", method =() => Important.CapFPS(15), toolTip = "Caps your FPS at 15 frames per second."},
                new Module { name = "Unlock FPS", method = Important.UncapFPS, disableMethod =() => Application.targetFrameRate = 144, toolTip = "Unlocks your FPS."},

                new Module { name = "PC Button Click", aliases = new[] { "PC Click" }, method = Important.PCButtonClick, disableMethod = Important.DisablePCButtonClick, toolTip = "Lets you click in-game buttons with your mouse."},
                new Module { name = "PC Controller Emulation", method = Important.PCControllerEmulation, toolTip = "Emulates controller buttons using the configured PC controller keys."},
                new Module { name = "Unlock Competitive Queue", method =() => References.Computer.CompQueueUnlockButtonPress(), isTogglable = false, toolTip = "Permanently unlocks the competitive queue."},
                new Module { name = "Change Queue to Default", displayName = $"Change Queue {Bracket("green", "Default")}", method =() => References.Computer.currentQueue = "DEFAULT", isTogglable = false, toolTip = "Changes your queue to default."},
                new Module { name = "Change Queue to Minigames", displayName = $"Change Queue {Bracket("green", "Minigames")}", method =() => References.Computer.currentQueue = "MINIGAMES", isTogglable = false, toolTip = "Changes your queue to minigames."},
                new Module { name = "Change Queue to Competitive", displayName = $"Change Queue {Bracket("green", "Competitive")}", method =() => References.Computer.currentQueue = "COMPETITIVE", isTogglable = false, toolTip = "Changes your queue to competitive."},

                new Module { name = $"Change Target Gamemode {Bracket("green", "Casual")}", method =() => References.Computer.SetGameModeWithoutButton("Casual"), isTogglable = false, toolTip = "Changes your target gamemode to casual."},
                new Module { name = $"Change Target Gamemode {Bracket("green", "Infection")}", method =() => References.Computer.SetGameModeWithoutButton("Infection"), isTogglable = false, toolTip = "Changes your target gamemode to infection."},
                new Module { name = $"Change Target Gamemode {Bracket("green", "Hunt")}", method =() => References.Computer.SetGameModeWithoutButton("HuntDown"), isTogglable = false, toolTip = "Changes your target gamemode to hunt."},
                new Module { name = $"Change Target Gamemode {Bracket("green", "Paintbrawl")}", method =() => References.Computer.SetGameModeWithoutButton("Paintbrawl"), isTogglable = false, toolTip = "Changes your target gamemode to paintbrawl."},
                new Module { name = $"Change Target Gamemode {Bracket("green", "Ambush")}", method =() => References.Computer.SetGameModeWithoutButton("Ambush"), isTogglable = false, toolTip = "Changes your target gamemode to ambush."},
                new Module { name = $"Change Target Gamemode {Bracket("green", "Freeze Tag")}", method =() => References.Computer.SetGameModeWithoutButton("FreezeTag"), isTogglable = false, toolTip = "Changes your target gamemode to freeze tag."},
                new Module { name = $"Change Target Gamemode {Bracket("green", "Ghost Tag")}", method =() => References.Computer.SetGameModeWithoutButton("Ghost"), isTogglable = false, toolTip = "Changes your target gamemode to ghost tag."},
                new Module { name = $"Change Target Gamemode {Bracket("green", "Custom")}", method =() => References.Computer.SetGameModeWithoutButton("Custom"), isTogglable = false, toolTip = "Changes your target gamemode to custom."},
                new Module { name = $"Change Target Gamemode {Bracket("green", "Guardian")}", method =() => References.Computer.SetGameModeWithoutButton("Guardian"), isTogglable = false, toolTip = "Changes your target gamemode to guardian."},
                new Module { name = $"Change Target Gamemode {Bracket("green", "Prop Hunt")}", method =() => References.Computer.SetGameModeWithoutButton("PropHunt"), isTogglable = false, toolTip = "Changes your target gamemode to prop hunt."},
                new Module { name = $"Change Target Gamemode {Bracket("green", "Super Infection")}", method =() => References.Computer.SetGameModeWithoutButton("SuperInfect"), isTogglable = false, toolTip = "Changes your target gamemode to super infection."},
                new Module { name = $"Change Target Gamemode {Bracket("green", "Error")}", method =() => References.Computer.SetGameModeWithoutButton("None"), isTogglable = false, toolTip = "Changes your target gamemode to none."},

                new Module { name = "Connect to US", aliases = new[] { "US VPN", "Connect to United States", "United States VPN" }, method =() => Important.ConnectToRegion("us"), toolTip = "Connects you to the United States servers."},
                new Module { name = "Connect to US West", aliases = new[] { "Connect to USW", "USW VPN", "US West VPN", "Connect to United States West", "United States West VPN" }, method =() => Important.ConnectToRegion("usw"), toolTip = "Connects you to the western United States servers."},
                new Module { name = "Connect to EU", aliases = new[] { "EU VPN", "Connect to Europe", "Europe VPN" }, method =() => Important.ConnectToRegion("eu"), toolTip = "Connects you to the Europe servers."},

                new Module { name = "Reauthenticate", method = () => ManagerRegistry.MothershipAuthenticator.BeginLoginFlow(), isTogglable = false, toolTip = "Restarts the login flow that happens at the beginning of the game.", legal = true},
            },

            ["Safety Mods"] = new[]
            {
                new Module { name = "Exit Safety Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},

                new Module { name = "Event Logger", enableMethod = Safety.EnableEventLogger, disableMethod = Safety.DisableEventLogger, toolTip = "Logs every network event and RPC other players send to the console, with who sent it and its arguments.", legal = true},
                new Module { name = "Disable Mothership Socket", enableMethod =() => iiMenu.Patches.Safety.DisableMothershipSocket.enabled = true, disableMethod =() => iiMenu.Patches.Safety.DisableMothershipSocket.enabled = false, toolTip = "Stops the game from opening its Mothership notifications websocket. Takes effect on launch, so restart after toggling." },
                new Module { name = "Disable Crash Handler", enableMethod = Safety.DisableCrashHandler, toolTip = "Closes Unity's crash handler so crash dumps are never uploaded. Also runs at launch when saved as enabled. Crashes will not write dumps while it is off." },
                new Module { name = "Anti Break Audio", enableMethod =() => iiMenu.Patches.Safety.AntiBreakAudio.enabled = true, disableMethod =() => iiMenu.Patches.Safety.AntiBreakAudio.enabled = false, toolTip = "Makes it so your audio wont break from modders."},
                new Module { name = "Anti Break Movement", enableMethod =() => iiMenu.Patches.Safety.AntiBreakAudio.enabledBreakMovement = true, disableMethod =() => iiMenu.Patches.Safety.AntiBreakAudio.enabledBreakMovement = false, toolTip = "Makes it so your movement wont get broken from modders."},
                new Module { name = "Anti Zone Kick", enableMethod =() => iiMenu.Patches.Safety.AntiBreakAudio.enabledKick = true, disableMethod =() => iiMenu.Patches.Safety.AntiBreakAudio.enabledKick = false, toolTip = "Makes it so you cant get kicked from modders using kick mods."},
                new Module { name = "Watchdog Auto-Leave", method = Safety.WatchdogAutoLeave, toolTip = "Automatically leaves the room whenever a player on your watchlist joins or is already in it." },
                new Module { name = "Watchdog Mark All", aliases = new[] { "Mark All Players" }, method = Safety.WatchdogMarkAll, isTogglable = false, toolTip = "Adds everyone currently in the room to your watchlist." },
                new Module { name = "Watchdog Clear", method = Safety.WatchdogClear, isTogglable = false, toolTip = "Clears your watchlist." },
                new Module { name = "Public Room Guard", method = Safety.PublicRoomGuard, disableMethod = Safety.DisablePublicRoomGuard, toolTip = "Turns off your detected and risky mods when you join a public room.", legal = true},
                new Module { name = "Mod History", aliases = new[] { "Module History Log" }, enableMethod = Safety.EnableModHistory, disableMethod = Safety.DisableModHistory, toolTip = "Writes down which mods you use and when to a file on your computer.", legal = true},
                new Module { name = "Open Mod History", method = Safety.OpenModHistory, isTogglable = false, toolTip = "Opens the file made by Mod History.", legal = true},
                new Module { name = "Microphone Safety Gate", aliases = new[] { "Mic Safety Gate" }, method = Safety.MicSafetyGate, disableMethod = Safety.DisableMicSafetyGate, toolTip = "Mutes your microphone whenever someone can reach your report button, unmutes once they can't." },
                new Module { name = "Anti Microphone Spam", method = Safety.AntiMicrophoneSpam, disableMethod = Safety.DisableAntiMicrophoneSpam, toolTip = "Mutes anyone whose microphone stays far louder than their usual for a few seconds, using the normal mute button so the mute still counts." },

                new Module { name = "No Finger Movement", aliases = new[] { "Disable Fingers" }, postMethod = Safety.NoFinger, toolTip = "Makes your fingers not move, so you can use wall walk without getting called out." },

                new Module { name = $"Fake Oculus Menu {Bracket("green", "X")}", method = Safety.FakeOculusMenu, toolTip = "Imitates opening your Oculus menu when holding <color=green>X</color>."},
                new Module { name = $"Fake Report Menu {Bracket("green", "Y")}", method = Safety.FakeReportMenu, toolTip = "Imitates opening the report menu when holding <color=green>Y</color>."},
                new Module { name = $"Fake Broken Controller {Bracket("green", "X")}", enableMethod =() => GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/LeftHandTriggerCollider").GetComponent<Collider>().enabled = false, method = Safety.FakeBrokenController, disableMethod =() => GetObject("Player Objects/Player VR Controller/GorillaPlayer/TurnParent/LeftHandTriggerCollider").GetComponent<Collider>().enabled = true, toolTip = "Makes you look like your left controller is broken, hold <color=green>X</color> to move your right hand with your left hand."},
                new Module { name = $"Fake Power Off {Bracket("green", "J")}", method = Safety.FakePowerOff, toolTip = "Imitates turning off your headset when holding down your <color=green>joystick</color>."},
                new Module { name = $"Fake Valve Tracking {Bracket("green", "J")}", enableMethod =() => Torso.VRRigLateUpdate += Safety.FakeValveTracking, disableMethod =() => Torso.VRRigLateUpdate -= Safety.FakeValveTracking, toolTip = "Imitates what happens when your headset disconnects on a Valve Index when holding your <color=green>right joystick</color>."},

                new Module { name = "Disable Gamemode Buttons", enableMethod =() => Safety.SetGamemodeButtonActive(false), disableMethod =() => Safety.SetGamemodeButtonActive(), toolTip = "Disables the gamemode buttons."},
                new Module { name = "Support Page Spoof", method = Safety.SpoofSupportPage, toolTip = "Makes the support page appear as if you are on Oculus."},

                new Module { name = "Flush RPCs", method = Security.RPCProtection, isTogglable = false, toolTip = "Flushes all RPC calls, good after you stop spamming." },
                new Module { name = "Anti Crash",  aliases = new[] { "Anti Crash", "Anti App Quit", "Exploit Guard" }, enableMethod =() => { AntiCrashPatches.enabled = true; AntiAppQuitFloat.enabled = true; }, disableMethod =() => { AntiCrashPatches.enabled = false; AntiAppQuitFloat.enabled = false; }, toolTip = "Prevents crashers from completely annihilating your computer, including the mines skeleton force quit.", legal = true},
                new Module { name = "Anti Ban Crash", enableMethod =() => AntiBanCrash1.enabled = true, disableMethod =() => AntiBanCrash1.enabled = false, toolTip = "Prevents your game from crashing when you are banned."},
                new Module { name = "Anti Link", disableMethod = Safety.RevertAntiLink, toolTip = "Slightly scrambles your name and shifts your color each time you join a room so it cannot be linked to you, and puts them back when you leave. Nothing is saved."},
                new Module { name = "Anti Kick", enableMethod = Safety.OnlySerializeNecessary, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Only networks the necessities to prevent getting kicked."},
                new Module { name = "Anti RPC Spam", enableMethod =() => Patches.Safety.RPC.OpRaiseEventPatch.enabled = true, disableMethod =() => Patches.Safety.RPC.OpRaiseEventPatch.enabled = false, toolTip = "Prevents events from being sent if you are sending too many."},
                new Module { name = "Anti Name Ban", enableMethod =() => BanPatches.enabled = true, method = Safety.AntiNameBan, disableMethod =() => BanPatches.enabled = false, toolTip = "Prevents you from getting banned for setting your name to bad things."},
                new Module { name = "Anti Ghost", enableMethod =() => GhostProtection.enabled = true, disableMethod =() => GhostProtection.enabled = false, toolTip = "Ignores ghost and isolate events that were not sent by the master client, keeping everyone visible.", legal = true},
                new Module { name = $"Anti Ghost {Bracket("green", "Notify")}", enableMethod =() => GhostProtection.Notify = true, disableMethod =() => GhostProtection.Notify = false, toolTip = "Notifies you whenever someone tries to ghost or isolate a player."},
                new Module { name = "Anti Stump Kick", enableMethod =() => GroupSearch.enabled = true, disableMethod =() => GroupSearch.enabled = false, toolTip = "Stops people from group kicking you.", legal = true},
                new Module { name = "Master Switch Protection", enableMethod = Safety.EnableMasterSwitchProtection, disableMethod = Safety.DisableMasterSwitchProtection, toolTip = "Disconnects you if the master client changes several times in a short time, which is used to crash rooms.", legal = true},
                new Module { name = "Block Group Shuttling", enableMethod =() => ShuttleSearch.enabled = true, disableMethod =() => ShuttleSearch.enabled = false, toolTip = "Stops people from moving you into their group's room with the shuttle.", legal = true},
                new Module { name = "Auto Clear Cache", method = Safety.AutoClearCache, toolTip = "Automatically clears your game's cache (garbage collector) every minute to prevent memory leaks.", legal = true},
                new Module { name = "Anti Moderator", method = Safety.AntiModerator, toolTip = "When someone with the stick joins, you get disconnected and their player ID and room code gets saved to a file."},
                new Module { name = "Anti Content Creator", method = Safety.AntiContentCreator, toolTip = "When a content creator joins, you get disconnected and their player ID and room code gets saved to a file."},
                new Module { name = "Known Person Notifications", method = Safety.KnownPersonNotifications, disableMethod = Safety.DisableKnownPersonNotifications, toolTip = "Sends you a notification if a known person is in your room."},
                new Module { name = "Cosmetic Notifications", method = Safety.CosmeticNotifications, toolTip = "Sends you a notification if there is a Finger Painter, Illustrator, Administrator, Stick, Forest Guide, or Another Axiom Creator in your room."},

                new Module { name = "Steam Detector", method = Safety.SteamDetector, toolTip = "Detects when a player in your room is on Steam.", legal = true},

                new Module { name = "Bypass Automod", method = Safety.BypassAutomod, toolTip = "Attempts to bypass automod muting yourself and others."},
                new Module { name = "Negate Automod Warnings", enableMethod =() => Patches.Safety.AutomodWarnings.enabled = true, disableMethod =() => Patches.Safety.AutomodWarnings.enabled = false, toolTip = "Replaces the big automod warning and mute screen with a notification."},
                new Module { name = "Bypass Mod Checkers", enableMethod =() => PropertyOverrides.enabled = true, method = Safety.BypassModCheckers, disableMethod =() => PropertyOverrides.enabled = false, toolTip = "Tells players using mod checkers that you have no mods."},
                new Module { name = "Bypass Cosmetic Check", method =() => CosmeticRequests.bypassCosmeticCheck = true, disableMethod =() => CosmeticRequests.bypassCosmeticCheck = false, toolTip = "Turns off the networking for any cosmetic mods, stopping people from seeing if you're using one."},

                new Module { name = "Anti Predictions", enableMethod = Safety.AntiPredictions, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Prevents people from checking if your predictions are too high."},

                new Module { name = $"Anti Report {Bracket("green", "Disconnect")}", method = Safety.AntiReportDisconnect, toolTip = "Disconnects you from the room when anyone comes near your report button.", settings = "Change Anti Report Distance"},
                new Module { name = $"Anti Report {Bracket("green", "Reconnect")}", method = Safety.AntiReportReconnect, toolTip = "Disconnects and reconnects you from the room when anyone comes near your report button.", settings = "Change Anti Report Distance"},
                new Module { name = $"Anti Report {Bracket("green", "Join Random")}", method = Safety.AntiReportJoinRandom, toolTip = "Connects you to a random the room when anyone comes near your report button.", settings = "Change Anti Report Distance"},

                new Module { name = $"Anti Report {Bracket("green", "Oculus")}", enableMethod = Safety.EnableAntiOculusReport, disableMethod = Safety.DisableAntiOculusReport, toolTip = "Disconnects you from the room when you get reported with the Oculus report menu.", settings = "Change Anti Report Distance"},
                new Module { name = $"Anti Report {Bracket("green", "Anti Cheat")}", enableMethod =() => SendReport.AntiACReport = true, disableMethod =() => SendReport.AntiACReport = false, toolTip = "Disconnects you from the room when you get reported by the anti cheat.", settings = "Change Anti Report Distance"},
                new Module { name = "Enable Anti Cheat Reports", enableMethod =() => SendReport.AllowReports = true, disableMethod =() => SendReport.AllowReports = false, toolTip = "Lets the anti cheat send its reports. Some patches block them by default, which can make the game think you are on a modified client when it should have reported you."},
                new Module { name = $"Anti Report {Bracket("green", "Quit")}", enableMethod =() => SendReport.AntiReportQuit = true, disableMethod =() => SendReport.AntiReportQuit = false, toolTip = "Quits Gorilla Tag the instant you get reported.", settings = "Change Anti Report Distance"},
                new Module { name = "Disable Message Limit", method = Safety.DisableMessageLimit, isTogglable = false, toolTip = "Removes the retry limit on submitting developer messages."},
                new Module { name = $"Anti Report {Bracket("green", "Notify")}", method = Safety.AntiReportNotify, toolTip = "Tells you when people come near your report button, but doesn't do anything.", settings = "Change Anti Report Distance"},
                new Module { name = "Report Counter", enableMethod = Safety.EnableReportCounter, method = Safety.ReportCounter, disableMethod = Safety.DisableReportCounter, toolTip = "Changes the REPORT text on each scoreboard line to show how many different people have reported them this room, like REPORT (x8)."},
                new Module { name = "Report Reputation Bot", enableMethod = Safety.EnableReportReputationBot, disableMethod = Safety.DisableReportReputationBot, toolTip = "When two other players report the same player for the same reason, you report them alongside them so your own reports keep their weight." },
                new Module { name = $"Anti Report {Bracket("green", "Overlay")}", method = Safety.AntiReportOverlay, toolTip = "Shows you an overlay when people come near your report button, but doesn't do anything.", settings = "Change Anti Report Distance"},
                new Module { name = "Anti Report Nametags", method = Safety.AntiReportNametags, disableMethod = Safety.DisableAntiReportNametags, toolTip = "Watches who disconnects while a hand is near their report button, flags them as having anti report, saves them to a file, and shows a purple Anti Report nametag above anyone flagged before."},

                new Module { name = "Anti Guardian Fling", enableMethod =() => AntiGuardianFling.enabled = true, disableMethod =() => AntiGuardianFling.enabled = false, toolTip = "Prevents guardians from grabbing and flinging you."},
                new Module { name = $"Anti Deep Check {Bracket("green", "Overlay")}", method = Safety.ToggleAntiDeepCheckMenu, toolTip = "Hides the menu file from deep checks."},
                new Module { name = $"Anti Deep Check {Bracket("green", "All")}", method = Safety.ToggleAntiDeepCheckPlugins, toolTip = "Hides all the files inside your plugins folder from deep checks."},
                new Module { name = $"Anti Deep Check {Bracket("green", "BepInEx")}", method = Safety.ToggleAntiDeepCheckBepInEx, toolTip = "Hides the BepInEx folder from your Gorilla Tag game folder."},

                new Module { name = "Anti Cheat", method =() => CurrentCategoryName = "Anti Cheat", isTogglable = false, toolTip = "Opens the anti cheat, which watches other players for cheats.", legal = true},

                new Module { name = $"Show Anti Cheat Reports {Bracket("green", "Self")}", enableMethod =() => SendReport.AntiCheatSelf = true, disableMethod =() => SendReport.AntiCheatSelf = false, toolTip = "Gives you a notification every time you have been reported by the anti cheat."},
                new Module { name = $"Show Anti Cheat Reports {Bracket("green", "All")}", enableMethod =() => SendReport.AntiCheatAll = true, disableMethod =() => SendReport.AntiCheatAll = false, toolTip = "Gives you a notification every time anyone has been reported by the anti cheat."},

                new Module { name = "Change Identity", method = Safety.ChangeIdentity, isTogglable = false, toolTip = "Changes your name and color to something a new player would have."},
                new Module { name = $"Change Identity {Bracket("green", "Normal")}", method = Safety.ChangeIdentityRegular, isTogglable = false, toolTip = "Changes your name and color to something a regular player would have."},
                new Module { name = $"Change Identity {Bracket("green", "Custom")}", method = Safety.ChangeIdentityCustom, isTogglable = false, toolTip = "Changes your name and color to whatever you desire."},

                new Module { name = "Change Identity on Disconnect", method =() => Safety.ChangeIdentityOnDisconnect(Safety.ChangeIdentity), toolTip = "When you leave, your name and color will be set to something a new player would have."},
                new Module { name = $"Change Identity on Disconnect {Bracket("green", "Normal")}", method =() => Safety.ChangeIdentityOnDisconnect(Safety.ChangeIdentityRegular), toolTip = "When you leave, your name and color will be set to something a regular player would have."},
                new Module { name = $"Change Identity on Disconnect {Bracket("green", "Child")}", method =() => Safety.ChangeIdentityOnDisconnect(Safety.ChangeIdentityCustom), toolTip = "When you leave, your name and color will be set to whatever you desire."},

                new Module { name = "FPS Spoof", enableMethod =() => PlayerStats.SpoofFPS = true, disableMethod =() => PlayerStats.SpoofFPS = false, toolTip = "Makes your FPS appear different for other players.", settings = "Change FPS Spoof Value"},
                new Module { name = "Target FPS Spoof", enableMethod =() => PlayerStats.SpoofTargetFPS = true, disableMethod =() => PlayerStats.SpoofTargetFPS = false, toolTip = "Makes your FPS appear different for other players.", settings = "Change Target FPS Spoof Value"},
                new Module { name = "Ping Spoof", enableMethod = Safety.PingSpoof, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Makes your ping appear different for other players.", settings = "Change Ping Spoof Value"},

                new Module { name = "FPS Spaz", enableMethod =() => PlayerStats.SpazFPS = true, disableMethod =() => PlayerStats.SpazFPS = false, toolTip = "Randomizes your FPS between the lowest and highest possible values for other players."},
                new Module { name = "Target FPS Spaz", enableMethod =() => PlayerStats.SpazTargetFPS = true, disableMethod =() => PlayerStats.SpazTargetFPS = false, toolTip = "Randomizes your target FPS between the lowest and highest possible values for other players."},
                new Module { name = "Ping Spaz", enableMethod =() => PlayerStats.SpazPing = true, disableMethod =() => PlayerStats.SpazPing = false, toolTip = "Randomizes your ping between the lowest and highest possible values for other players."},
                new Module { name = "System Properties Spaz", aliases = new[] { "System Flags Spaz" }, enableMethod =() => PlayerStats.SpazSystemProperties = true, disableMethod =() => PlayerStats.SpazSystemProperties = false, toolTip = "Randomizes the system property flags (GPU level, headlock, phase sync and so on) shown in your player stats."},

                new Module { name = "Name Spoof", method = Safety.NameSpoof, toolTip = "Changes your name on the leaderboard to something random, but not on your rig."},
                new Module { name = "Color Spoof", method = Safety.ColorSpoof, toolTip = "Makes your color appear different to every player."},
                new Module { name = $"Invert Color {Bracket("green", "T")}", method = Safety.InvertColor, toolTip = "Press <color=green>trigger</color> to invert your player color. Only works once per room, and not inside the stump."},

                new Module { name = "Unload Menu", method = () => Prompt("Are you sure you want to unload the menu?", ("Yes", UnloadMenu), ("No", null)), isTogglable = false, toolTip = "Unloads the menu from your game."},
                new Module { name = "Disable Anti Telemetry", aliases = new[] { "Mothership Anti-Ban" }, enableMethod =() => TelemetryPatches.enabled = false, disableMethod =() => TelemetryPatches.enabled = true, toolTip = "Allows the game to send log data to Gorilla Tag's servers." }
            },

            ["Movement Mods"] = new[]
            {
                new Module { name = "Exit Movement Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},

                new Module { name = "Internal Photon Bots", method =() => CurrentCategoryName = "Internal Photon Bots", isTogglable = false, toolTip = "Opens the Internal Photon Bots controls. Run the menu on PC as extra clients and control them from your VR client."},
                new Module { name = "External Photon Bots", method =() => CurrentCategoryName = "External Photon Bots", isTogglable = false, toolTip = "Opens the External Photon Bots controls. Real bot clients authenticate through the Steam, Mothership, PlayFab and Photon chain and join your room from outside the game."},

                new Module { name = "Platforms", displayName = $"Platforms {Bracket("green", "G")}", postMethod =() => Movement.Platforms(), toolTip = "Spawns platforms on your hands when holding <color=green>grip</color>.", settings = "Change Platform Type"},
                new Module { name = "Trigger Platforms", displayName = $"Trigger Platforms {Bracket("green", "T")}", postMethod =() => Movement.Platforms(leftTrigger > 0.5f, rightTrigger > 0.5f), toolTip = "Spawns platforms on your hands when holding <color=green>trigger</color>.", settings = "Change Platform Type"},
                new Module { name = "Frozone", displayName = $"Frozone {Bracket("green", "G")}", method = Movement.Frozone, toolTip = "Spawns slippery blocks under your hands using <color=green>grip</color>."},
                new Module { name = $"Platform Spam {Bracket("green", "G")}", method = Movement.PlatformSpam, toolTip = "Spawns legacy platforms rapidly at your hand for those who have networked platforms.", settings = "Change Platform Type"},
                new Module { name = "Platform Gun", method = Movement.PlatformGun, toolTip = "Spawns legacy platforms rapidly wherever your hand desires for those who have networked platforms.", settings = "Change Platform Type"},

                new Module { name = $"Fly {Bracket("green", "A")}", aliases = new[] { "Super Monke" }, method = Movement.Fly, toolTip = "Sends your character forwards when holding <color=green>A</color>.", settings = "Change Fly Speed"},
                new Module { name = $"Trigger Fly {Bracket("green", "T")}", method = Movement.TriggerFly, toolTip = "Sends your character forwards when holding <color=green>trigger</color>.", settings = "Change Fly Speed"},
                new Module { name = "Up & Down Fly", method = Movement.UpDownFly, toolTip = "Right trigger to fly up, left trigger to fly down.", settings = "Change Fly Speed"},
                new Module { name = "Right & Left Fly", method = Movement.RightLeftFly, toolTip = "Right trigger to fly right, left trigger to fly left.", settings = "Change Fly Speed"},
                new Module { name = "Forward & Backward Fly", method = Movement.ForwardBackwardFly, toolTip = "Right trigger to fly forward, left trigger to fly backward.", settings = "Change Fly Speed"},
                new Module { name = "Set Alarm Clock", method = Movement.SetAlarmClock, isTogglable = false, toolTip = "Sets your spawn point with the different alarm clocks."},
                new Module { name = $"Noclip Fly {Bracket("green", "A")}", method = Movement.NoclipFly, toolTip = "Sends your character forwards and makes you go through objects when holding <color=green>A</color>.", settings = "Change Fly Speed"},
                new Module { name = $"Joystick Fly {Bracket("green", "J")}", method = Movement.JoystickFly, toolTip = "Sends your character in whatever direction you are pointing your <color=green>joystick</color> in.", settings = "Change Fly Speed"},
                new Module { name = $"Bark Fly {Bracket("green", "J")}", postMethod = Movement.BarkFly, toolTip = "Acts like the fly that Bark has. Credits to KyleTheScientist.", settings = "Change Fly Speed"},
                new Module { name = $"Hand Fly {Bracket("green", "A")}", method = Movement.HandFly, toolTip = "Sends your character in your hand's direction when holding <color=green>A</color>.", settings = "Change Fly Speed"},
                new Module { name = "Fly Towards Gun", method = Movement.FlyTowardsGun, toolTip = "Sends your character towards whoever your hand desires.", settings = "Change Fly Speed"},
                new Module { name = $"Slingshot Fly {Bracket("green", "A")}", method = Movement.SlingshotFly, toolTip = "Sends your character forwards, in a more elastic manner, when holding <color=green>A</color>.", settings = "Change Fly Speed"},
                new Module { name = $"Zero Gravity Slingshot Fly {Bracket("green", "A")}", method = Movement.ZeroGravitySlingshotFly, toolTip = "Sends your character forwards, in a more elastic manner without gravity, when holding <color=green>A</color>.", settings = "Change Fly Speed"},
                new Module { name = $"Slingshot Bark Fly {Bracket("green", "J")}", method = Movement.VelocityBarkFly, toolTip = "Acts like the fly that Bark has, mixed with slingshot fly. Credits to KyleTheScientist.", settings = "Change Fly Speed"},
                new Module { name = "WASD Fly", aliases = new[] { "PC Fly" }, enableMethod = Movement.EnableWASDFly, method = Movement.WASDFly, disableMethod = Movement.DisableWASDFly, toolTip = "Moves your rig with <color=green>WASD</color>.", settings = "Disable Stationary WASD Fly"},
                new Module { name = $"Dash Fly {Bracket("green", "A")}", method = Fun.DashFly, disableMethod = Fun.DashFlyOff, toolTip = "While holding <color=green>A</color>, you fly forward and keep your momentum when you let go."},

                new Module { name = $"Dash {Bracket("green", "A")}", method = Movement.Dash, toolTip = "Flings your character forwards when pressing <color=green>A</color>."},
                new Module { name = $"Dash Back {Bracket("green", "A")}", method = Movement.DashBack, toolTip = "Flings your character backwards when pressing <color=green>A</color>."},
                new Module { name = $"Dash Left {Bracket("green", "A")}", method = Movement.DashLeft, toolTip = "Flings your character left when pressing <color=green>A</color>."},
                new Module { name = $"Dash Right {Bracket("green", "A")}", method = Movement.DashRight, toolTip = "Flings your character right when pressing <color=green>A</color>."},
                new Module { name = $"Noclip Dash {Bracket("green", "A")}", method = Fun.NoclipDash, disableMethod = Fun.NoclipDashOff, toolTip = "While holding <color=green>A</color>, you dash forward and clip through objects."},
                new Module { name = $"Play Space Drag {Bracket("green", "G")}", method = Movement.PlaySpaceDrag, toolTip = "Lets you swim through the air by dragging your hands while holding <color=green>grip</color>."},
                new Module { name = $"Reverse Velocity {Bracket("green", "A")}", method = Movement.ReverseVelocity, toolTip = "Reverses your current velocity when you press <color=green>A</color>."},
                new Module { name = $"Air Stuck {Bracket("green", "A")}", method = Fun.AirStuck, disableMethod = Fun.AirStuckOff, toolTip = "While holding <color=green>A</color>, cancels your velocity and holds you still in mid-air."},
                new Module { name = "Bird Fly", method = Movement.BirdFly, toolTip = "Makes you fly like a bird when you flap your wings."},
                new Module { name = "Iron Man", aliases = new[] { "Iron Monke" }, method = Movement.IronMan, toolTip = "Turns you into iron man, rotate your hands around to change direction."},
                new Module { name = "Wingsuit", aliases = new[] { "Wing Suit", "Glide", "Gliding", "Squirrel Suit", "Flying Squirrel", "Hang Glider" }, enableMethod = Wingsuit.Enable, disableMethod = Wingsuit.Disable, toolTip = "Spread your arms in the air to glide. Raise both hands to climb, lower them to dive, and lower one to turn. On PC hold <color=green>space</color> and steer with <color=green>WASD</color>.", settings = "Change Wingsuit Speed"},
                new Module { name = "Wall Run", aliases = new[] { "Wall Running", "Parkour", "Titanfall", "Mirrors Edge" }, enableMethod = WallRun.Enable, disableMethod = WallRun.Disable, toolTip = "Jump past a wall with some speed to run along it. Press <color=green>A</color> or push off the wall to jump away. On PC press <color=green>space</color>."},
                new Module { name = "Ground Pound", displayName = $"Ground Pound {Bracket("green", "G")}", aliases = new[] { "Slam", "Ground Slam", "Smash", "Butt Stomp" }, enableMethod = GroundPound.Enable, disableMethod = GroundPound.Disable, toolTip = "Hold both <color=green>grips</color> in the air and push your fists down to slam into the ground, or press <color=green>X</color> on PC. It knocks over test dummies and monsters, never players."},
                new Module { name = "Nail Gun", displayName = $"Nail Gun {Bracket("green", "G")}", aliases = new[] { "Climbing Holds", "Piton", "Nailgun", "Wall Nails" }, enableMethod = NailGun.Enable, disableMethod = NailGun.Disable, toolTip = "Hold <color=green>grip</color> and press <color=green>trigger</color> to shoot nails into the map, then grab them to climb. On PC press <color=green>E</color> to hang on one or let go.", settings = "Change Nail Limit"},
                new Module { name = "Zipline Builder", displayName = $"Zipline Builder {Bracket("green", "G")}", aliases = new[] { "Zip Line", "Cable", "Zipline Gun", "Rope Slide" }, enableMethod = Ziplines.EnableZiplines, method = Ziplines.UpdateZiplines, disableMethod = Ziplines.DisableZiplines, toolTip = "Shoot both ends of a zipline with <color=green>trigger</color>, then hold <color=green>grip</color> on it to slide down. On PC press <color=green>E</color> to hang on it or let go.", settings = "Change Zipline Speed"},
                new Module { name = "Rail Builder", displayName = $"Rail Builder {Bracket("green", "G")}", aliases = new[] { "Grind Rail", "Rail Gun", "Place Rails" }, enableMethod = Ziplines.EnableRails, method = Ziplines.UpdateRails, disableMethod = Ziplines.DisableRails, toolTip = "Shoot both ends of a rail with <color=green>trigger</color>. Turn on Rail Grinding to slide along it.", settings = "Change Rail Limit"},
                new Module { name = "Rail Grinding", displayName = $"Rail Grinding {Bracket("green", "A")}", aliases = new[] { "Grind", "Jet Set Radio", "Skate Rails", "Edge Grinding" }, enableMethod = RailGrind.Enable, disableMethod = RailGrind.Disable, toolTip = "Jump onto rails, ziplines and the edges of the map with some speed to slide along them. Press <color=green>A</color> to jump off, or <color=green>space</color> on PC.", settings = "Disable Edge Grinding"},
                new Module { name = "Pogo Stick", displayName = $"Pogo Stick {Bracket("green", "G")}", aliases = new[] { "Pogo", "Jump Stick", "Spring Stick" }, enableMethod = PogoStick.Enable, disableMethod = PogoStick.Disable, toolTip = "Hold both <color=green>grips</color> together to ride. Lean to steer and push down as you land to go higher. On PC press <color=green>space</color> to ride and push, <color=green>WASD</color> to lean and <color=green>ctrl</color> to get off.", settings = "Change Pogo Height"},
                new Module { name = "Human Cannon", displayName = $"Human Cannon {Bracket("green", "G")}", aliases = new[] { "Circus Cannon", "Cannonball", "Launch Cannon" }, enableMethod = HumanCannon.Enable, method = HumanCannon.Place, disableMethod = HumanCannon.Disable, toolTip = "Shoot the ground to place a cannon. Grip its mouth to climb in, its back to aim and its cord to fire. Inside, <color=green>A</color> lights the fuse, <color=green>B</color> gets you out and the left <color=green>joystick</color> aims. On PC use <color=green>E</color>, <color=green>F</color>, <color=green>R</color> and <color=green>WASD</color>.", settings = "Change Cannon Power"},
                new Module { name = "Cannon Target", displayName = $"Cannon Target {Bracket("green", "G")}", aliases = new[] { "Landing Target", "Bullseye" }, enableMethod = HumanCannon.EnableTarget, method = HumanCannon.PlaceTarget, disableMethod = HumanCannon.DisableTarget, toolTip = "Shoot a surface with <color=green>trigger</color> to put a target there. Land on it out of the Human Cannon for points."},
                new Module { name = "Remove Build Gun", aliases = new[] { "Remove Nail Gun", "Remove Zipline Gun", "Remove Rail Gun" }, method = Builds.RemoveGun, toolTip = "Removes the nail, zipline, rail, cannon or target of yours that your hand desires."},
                new Module { name = "Remove All Builds", aliases = new[] { "Remove All Nails", "Remove All Ziplines", "Remove All Rails" }, method = Builds.RemoveAll, isTogglable = false, toolTip = "Removes every nail, zipline, rail, cannon and target you placed."},
                new Module { name = "Hamster Ball", aliases = new[] { "Monkey Ball", "Zorb", "Bubble", "Roll" }, enableMethod = HamsterBall.Enable, disableMethod = HamsterBall.Disable, toolTip = "Puts you in a clear ball. Wipe your hands over the inside or use the <color=green>left joystick</color> to roll, and press <color=green>A</color> to hop. On PC use <color=green>WASD</color> and <color=green>space</color>.", settings = "Change Hamster Ball Push"},
                new Module { name = "Paint Gels", displayName = $"Paint Gels {Bracket("green", "T")}", aliases = new[] { "Portal Gel", "Repulsion Gel", "Propulsion Gel", "Bounce Paint", "Speed Paint" }, enableMethod = PaintGels.Enable, disableMethod = PaintGels.Disable, toolTip = "Hold <color=green>trigger</color> to spray gel and press <color=green>B or Y</color> to change it. Blue bounces, orange speeds you up, white holds your hands until you swing off or press <color=green>grip</color>, and water washes it off. On PC hold <color=green>F</color> and press <color=green>G</color>.", settings = "Change Paint Gel Bounce"},
                new Module { name = "Clear Paint Gels", method = PaintGels.Clear, isTogglable = false, toolTip = "Removes all gel that you sprayed."},
                new Module { name = "Gravity Planets", aliases = new[] { "Planet Gun", "Planetoids", "Mario Galaxy", "Small Planets" }, enableMethod = GravityPlanets.Enable, method = GravityPlanets.Aim, disableMethod = GravityPlanets.Disable, toolTip = "Hold <color=green>right grip</color> and press <color=green>right trigger</color> to place a small planet you can walk all the way around. Aim at one of yours to remove it.", settings = "Change Gravity Planet Size"},
                new Module { name = "Clear Gravity Planets", method = GravityPlanets.Clear, isTogglable = false, toolTip = "Removes all planets that you placed."},
                new Module { name = "Spider Man", aliases = new[] { "Spider Monke" }, method = Movement.SpiderMan, disableMethod = Movement.DisableSpiderMan, toolTip = "Turns you into spider man, use your <color=green>grips</color> to shoot webs.", settings = "Legacy Spider Webs"},
                new Module { name = "Grappling Hooks", method = Movement.GrapplingHooks, disableMethod = Movement.DisableSpiderMan, toolTip = "Gives you grappling hooks, use your <color=green>grips</color> to shoot them.", settings = "Networked Grapple Mods"},
                new Module { name = "Portal Gun", aliases = new[] { "Portals" }, method = Movement.PortalGun, disableMethod = Portals.Disable, toolTip = "Gives you a portal gun. Shoot with <color=green>right trigger</color>, and the other color with <color=green>left trigger</color>. Right <color=green>grip</color> swaps the two, <color=green>A</color> closes them.", settings = "High Quality Portals"},

                new Module { name = $"Drive {Bracket("green", "J")}", aliases = new[] { "Car Monke" }, method = Movement.Drive, toolTip = "Lets you drive around in your invisible car. Use the <color=green>joystick</color> to move.", settings = "cdSpeed"},
                new Module { name = $"Hard Drive {Bracket("green", "J")}", displayName = $"Sticky Drive {Bracket("green", "J")}", method = Movement.HardDrive, toolTip = "Similar to drive, but locks you to the ground.", settings = "cdSpeed"},

                new Module { name = $"Noclip {Bracket("green", "T")}", method = Movement.Noclip, toolTip = "Makes you go through objects when holding <color=green>trigger</color>.", settings = "Grip Noclip"},
                new Module { name = "Up And Down", method = Movement.UpAndDown, toolTip = "Makes you go up when holding your <color=green>trigger</color>, and down when holding your <color=green>grip</color>."},
                new Module { name = "Left And Right", method = Movement.LeftAndRight, toolTip = "Makes you go left when holding your <color=green>trigger</color>, and right when holding your <color=green>grip</color>."},
                new Module { name = "Forwards And Backwards", method = Movement.ForwardsAndBackwards, toolTip = "Makes you go forwards when holding your <color=green>trigger</color>, and backwards when holding your <color=green>grip</color>."},

                new Module { name = "Size Changer", method = Movement.SizeChanger, enableMethod = Movement.DisableSizeChanger, disableMethod = Movement.DisableSizeChanger, toolTip = "Increase your size by holding <color=green>trigger</color>, and decrease your size by holding <color=green>grip</color>.", settings = "Disable Size Changer Buttons"},

                new Module { name = $"Auto Walk {Bracket("green", "J")}", aliases = new[] { "Ghost Walk", "Walk Simulator" }, method = Movement.AutoWalk, toolTip = "Makes your character automatically walk when using the <color=green>joystick</color>."},
                new Module { name = $"Auto Funny Run {Bracket("green", "G")}", method = Movement.AutoFunnyRun, toolTip = "Makes your character automatically funny run when holding <color=green>grip</color>."},
                new Module { name = $"Auto Pinch Climb {Bracket("green", "G")}", method = Movement.AutoPinchClimb, toolTip = "Makes your character automatically pinch climb when holding <color=green>grip</color>."},
                new Module { name = $"Auto Elevator Climb {Bracket("green", "G")}", method = Movement.AutoElevatorClimb, toolTip = "Makes your character automatically elevator climb when holding <color=green>grip</color>."},
                new Module { name = $"Auto Branch {Bracket("green", "G")}", method = Movement.AutoBranch, disableMethod = BranchHands.Stop, toolTip = "Climbs and swings through trees for you while you hold <color=green>grip</color>."},

                new Module { name = "Force Tag Freeze", method = Movement.ForceTagFreeze, disableMethod = Movement.NoTagFreeze, toolTip = "Forces tag freeze on your character."},
                new Module { name = "No Tag Freeze", method = Movement.NoTagFreeze, toolTip = "Disables tag freeze on your character."},
                new Module { name = "Feather Falling", postMethod = Movement.FeatherFalling, toolTip = "Makes you fall like a feather."},
                new Module { name = "Low Gravity", aliases = new[] { "Moon Gravity" }, postMethod = Movement.LowGravity, toolTip = "Makes gravity lower on your character."},
                new Module { name = "Zero Gravity", aliases = new[] { "No Gravity" }, postMethod = Movement.ZeroGravity, toolTip = "Disables gravity on your character."},
                new Module { name = "High Gravity", aliases = new[] { "Mars Gravity" }, postMethod = Movement.HighGravity, toolTip = "Makes gravity higher on your character."},
                new Module { name = "Reverse Gravity", aliases = new[] { "Flip Gravity" }, enableMethod = Movement.ReverseGravity, disableMethod = Movement.UnflipCharacter, toolTip = "Reverses gravity on your character."},

                new Module { name = $"Rewind {Bracket("green", "T")}", aliases = new[] { "Reverse" }, method = Movement.Rewind, disableMethod = Movement.ClearRewind, toolTip = "Brings you back in time when holding <color=green>trigger</color>."},
                new Module { name = "Macros", method =() => CurrentCategoryName = "Macros", isTogglable = false, toolTip = "Opens a category to manage your macros."},

                new Module { name = $"Wall Walk {Bracket("green", "G")}", postMethod = Movement.WallWalk, toolTip = "Makes you get brought towards any wall you touch when holding <color=green>grip</color>.", settings = "Change Wall Walk Strength"},
                new Module { name = $"Legitimate Wall Walk {Bracket("green", "G")}", method = Movement.LegitimateWallWalk, toolTip = "Makes you get brought towards any wall you touch when holding <color=green>grip</color>, but less noticable.", settings = "Change Wall Walk Strength"},
                new Module { name = $"Wall Helper {Bracket("green", "G")}", method = Movement.WallHelper, disableMethod = Movement.DisableWallHelper, settings = "Change Wall Helper Strength", toolTip = "When you let go of a surface while holding <color=green>grip</color>, cancels the velocity that would push you off of it so you can keep walking along the wall. Hold <color=green>trigger</color> to boost your vertical speed by 1.5x, up to your maximum speed."},
                new Module { name = "Directive Strafe", method = Movement.DirectiveStrafe, disableMethod = Movement.DisableDirectiveStrafe, toolTip = "When you jump off the ground, redirects your movement towards the closest untagged player if you are tagged, or away from the closest tagged player if you are not. A line under you shows the direction."},
                new Module { name = "Spider Walk", aliases = new[] { "Spider Monke", "Spider Monkey" }, method = Movement.SpiderWalk, disableMethod = Movement.UnflipCharacter, toolTip = "Makes your gravity and character towards any wall you touch. This may cause motion sickness."},

                new Module { name = "Source Movement", aliases = new[] { "Bunny Hop", "Bhop", "Strafe Movement", "GorillaSource" }, enableMethod = Movement.EnableSourceMovement, disableMethod = Movement.DisableSourceMovement, toolTip = "Ports Source and GoldSrc bunny hopping. On PC use <color=green>WASD</color>, the mouse and <color=green>space</color> (<color=green>C</color> toggles the cursor lock, <color=green>V</color> toggles noclip). In VR use the <color=green>left joystick</color> and <color=green>A</color> to jump, and click the <color=green>left joystick</color> for noclip, where the <color=green>right joystick</color> moves you up and down. Chain jumps while strafing to build speed.", settings = "Disable Source BGM"},
                new Module { name = "Walk Simulator",enableMethod = Movement.EnableWalkSimulator, method = Movement.WalkSimulator, disableMethod = Movement.DisableWalkSimulator, toolTip = "Looks around like <color=green>WASD Fly</color> but walks with <color=green>WASD</color> like the self bot, with your hands held out in front of you. <color=green>Space</color> jumps, <color=green>Shift</color> sprints and <color=green>left click</color> grips.", settings = "Mouse Hands"},
                new Module { name = "Two Mouse Arms", aliases = new[] { "Dual Mouse Arms", "Two Mice", "Second Mouse" }, enableMethod = TwoMice.Enable, method = TwoMice.Update, disableMethod = TwoMice.Disable, toolTip = "Plug in a second mouse and each one moves an arm on PC. <color=green>Left click</color> puts the hand down, <color=green>right click</color> grips, <color=green>scroll</color> lifts it, <color=green>WASD</color> or <color=green>middle click</color> looks, <color=green>space</color> jumps and <color=green>alt</color> frees the cursor.", settings = "Change Two Mouse Arms Speed"},
                new Module { name = "One Controller Play", aliases = new[] { "One Hand Mode", "Single Controller", "Broken Controller", "Accessibility" }, enableMethod = OneController.Enable, method = OneController.Update, disableMethod = OneController.Disable, toolTip = "Plays with one controller, your other hand copies it. Put the other controller down, then click your <color=green>joystick</color> to freeze the copied hand or hold it to swap hands.", settings = "Change One Controller Motion"},
                new Module { name = "Neural Assist", method =() => CurrentCategoryName = "Neural Assist", isTogglable = false, toolTip = "Opens a movement model that learns from how you and others play."},
                new Module { name = "Self Bot", aliases = new[] { "AI Bot" }, method = Movement.SelfBot, disableMethod = Movement.StopBot, toolTip = "Turns your character into a bot that wanders, greets players and follows its owner. Hold your <color=green>right trigger</color> near the bot for a few seconds to become its owner.", settings = "Change Self Bot Mode"},
                new Module { name = "Infection Chase Bot", method = Movement.InfectionChaseBot, disableMethod = Movement.StopBot, toolTip = "Turns your character into a bot that chases players when infected and runs away from them when not."},
                new Module { name = "Freeze Tag Chase Bot", method = Movement.FreezeTagChaseBot, disableMethod = Movement.StopBot, toolTip = "Turns your character into a bot that chases players when tagged and runs away from them when not, in freeze tag."},
                new Module { name = "Ghost Chase Bot", method = Movement.GhostChaseBot, disableMethod = Movement.StopBot, toolTip = "Turns your character into a bot that chases players when you are the ghost and runs away from them when not."},
                new Module { name = "Guardian Play Bot", method = Movement.GuardianPlayBot, disableMethod = Movement.StopBot, toolTip = "Turns your character into a bot that chases players when you are the guardian and runs away from guardians when not."},
                new Module { name = "Hunt Chase Bot", method = Movement.HuntChaseBot, disableMethod = Movement.StopBot, toolTip = "Turns your character into a bot that chases your hunt target."},
                new Module { name = "Paintbrawl Kill Bot", method = Movement.PaintbrawlKillBot, disableMethod = Movement.StopBot, toolTip = "Turns your character into a bot that chases the closest player in paintbrawl and kills them when in range."},
                new Module { name = "Pathfind to Closest", aliases = new[] { "Pathfinding Test" }, method = Movement.PathfindToClosest, toolTip = "Makes your character walk to the closest player, avoiding walls."},

                new Module { name = "Teleport to Random", method = Movement.TeleportToRandom, isTogglable = false, toolTip = "Teleports you to a random player."},
                new Module { name = "Teleport to Map", method = Movement.EnterTeleportToMap, isTogglable = false, toolTip = "Teleports you to a map of your choosing."},
                new Module { name = "Teleport Gun", method = Movement.TeleportGun, toolTip = "Teleports to wherever your hand desires."},
                new Module { name = "Finger Triangle Teleport", aliases = new[] { "Triangle Teleport", "Hand Triangle", "Bark Teleport", "Look Teleport" }, enableMethod = TriangleTeleport.Enable, method = TriangleTeleport.Update, disableMethod = TriangleTeleport.Disable, toolTip = "Make a triangle with both thumbs and index fingers, look through it at a spot and hold still to go there. On PC hold <color=green>T</color>. Off in public rooms with a game mode.", settings = "Change Triangle Teleport Time"},
                new Module { name = "Airstrike", method = Movement.Airstrike, toolTip = "Teleports to wherever your hand desires, except farther up, then launches you back down."},

                new Module { name = $"Checkpoint {Bracket("green", "G")}", method = Movement.Checkpoint, disableMethod = Movement.DisableCheckpoint, toolTip = "Place a checkpoint with <color=green>grip</color> and teleport to it with <color=green>A</color>."},
                new Module { name = $"Advanced Checkpoints {Bracket("green", "G")}", method = Movement.AdvancedCheckpoints, disableMethod = Movement.DisableAdvancedCheckpoints, toolTip = "Place checkpoints with <color=green>grip</color>, use your joystick to swap between checkpoints, and teleport to your selected checkpoint with <color=green>A</color>."},
                new Module { name = $"Ender Pearl {Bracket("green", "G")}", method = Movement.EnderPearl, disableMethod = Movement.DestroyEnderPearl, toolTip = "Gives you a throwable ender pearl when holding <color=green>grip</color>."},
                new Module { name = $"Ice Skate {Bracket("green", "G")}", method = Movement.IceSkate, toolTip = "Hold <color=green>grip</color> near the ground to glide. Push your hands backwards to speed up and look to steer."},
                new Module { name = "Handcuff Gun", method = Movement.HandcuffGun, disableMethod = Movement.ReleaseHandcuff, toolTip = "Cuffs you to whoever your hand desires, so you get dragged along with them. Turn it off to let go."},
                new Module { name = $"Lap Timer {Bracket("green", "G")}", method = Movement.LapTimer, disableMethod = Movement.DisableLapTimer, toolTip = "Hold both <color=green>grips</color> to place the start line. Your laps are timed on your screen.", legal = true},
                new Module { name = "Parkour Trials", aliases = new[] { "GorillaTrials", "Time Trials", "Parkour Course", "Speedrun Timer", "Race Ghost" }, enableMethod = Trials.Enable, method = Trials.Update, disableMethod = Trials.Disable, toolTip = "Shows timed courses in the maps. Step into a green box and leave it to start, then touch every checkpoint. Hold both <color=green>grips</color> and <color=green>triggers</color> (<color=green>R</color> on PC) to start over.", settings = "Change Trial Ghost", legal = true},
                new Module { name = "Trial List", aliases = new[] { "GorillaTrials", "Trial Leaderboard", "Trial Times", "Parkour Trials Menu" }, method = Trials.OpenPage, isTogglable = false, toolTip = "Opens the parkour trials, your times and the trial editor.", legal = true},
                new Module { name = $"C4 {Bracket("green", "G")}", aliases = new[] { "Bomb" }, method = Movement.Bomb, disableMethod = Movement.DisableBomb, toolTip = "Place a C4 with <color=green>grip</color> and detonate it with <color=green>A</color>."},

                new Module { name = "Punch Mod", method = Movement.PunchMod, toolTip = "Lets people punch you across the map."},
                new Module { name = "Telekinesis", method = Movement.Telekinesis, toolTip = "Lets people control you with nothing but the power of their finger."},
                new Module { name = "Safety Bubble", method = Movement.SafetyBubble, toolTip = "Moves you away from players if they get too close to you."},
                new Module { name = "Solid Players", aliases = new[] { "Solid Monke" }, method = Movement.SolidPlayers, disableMethod = Movement.DisableSolidPlayers, toolTip = "Lets you walk on top of other players."},
                new Module { name = $"Pull Mod {Bracket("green", "G")}", method = Movement.PullMod, toolTip = "Pulls you more whenever you walk to simulate speed without modifying your velocity.", settings = "Change Pull Mod Power"},
                new Module { name = $"Long Jump {Bracket("green", "A")}", displayName = $"Playspace Abuse {Bracket("green", "A")}", aliases = new[] { "Long Jump" }, method = Movement.PlayspaceAbuse, toolTip = "Makes you look like you're legitimately long jumping when holding <color=green>A</color>."},
                new Module { name = "Velocity Long Arms", displayName = "Predictions", aliases = new[] { "Velocity Long Arms" }, enableMethod = Movement.CreateVelocityTrackers, method = Movement.VelocityLongArms, disableMethod = Movement.DestroyVelocityTrackers, toolTip = "Moves your arms farther depending on how fast you move them.", settings = "Change Arm Length"},

                new Module { name = "Uncap Arm Length", aliases = new[] { "Armmax" }, method =() => { References.Player.leftHand.maxArmLength = float.MaxValue; References.Player.rightHand.maxArmLength = float.MaxValue; }, disableMethod =() => { References.Player.leftHand.maxArmLength = 1; References.Player.rightHand.maxArmLength = 1; }, toolTip = "Removes the arm distance limit."},
                new Module { name = "Steam Long Arms", method = Movement.EnableSteamLongArms, disableMethod = Movement.DisableSteamLongArms, toolTip = "Gives you long arms similar to override world scale.", settings = "Change Arm Length"},
                new Module { name = "Stick Long Arms", method = Movement.StickLongArms, toolTip = "Makes you look like you're using sticks.", settings = "Change Arm Length"},
                new Module { name = "Multiplied Long Arms", method = Movement.MultipliedLongArms, toolTip = "Gives you a weird version of long arms.", settings = "Change Arm Length"},
                new Module { name = "Vertical Long Arms", method = Movement.VerticalLongArms, toolTip = "Gives you a version of long arms to help you vertically.", settings = "Change Arm Length"},
                new Module { name = "Horizontal Long Arms", method = Movement.HorizontalLongArms, toolTip = "Gives you a version of long arms to help you horizontally.", settings = "Change Arm Length"},
                new Module { name = $"Extenders {Bracket("green", "J")}", method = Movement.Extenders, enableMethod =() => Movement.extendingTime = 0f, disableMethod = Movement.DisableSteamLongArms, toolTip = "Steam long arms, but it slowly disables when holding the right trigger."},
                new Module { name = "Seated Height", aliases = new[] { "Sitting Height", "Sit Down", "Chair Mode", "Height Offset" }, enableMethod = SeatedHeight.Enable, disableMethod = SeatedHeight.Disable, toolTip = "Raises your head above your hands while you sit, so your hands reach the ground like when you stand.", settings = "Change Seated Height"},
                new Module { name = "Measure Seated Height", method = SeatedHeight.Measure, isTogglable = false, toolTip = "Sit with your arms hanging down. It measures how far your hands reach and sets your seated height."},

                new Module { name = "Timer", enableMethod =() => TaggerTimer.enabled = true, method = Movement.Timer, disableMethod =() => { TaggerTimer.enabled = false; Time.timeScale = 1f; References.Player.debugMovement = false;  }, toolTip = "Speeds up or slows down the time of your game.", settings = "Change Timer Speed"},

                new Module { name = "Speed Boost", method = Movement.SpeedBoost, toolTip = "Changes your speed to whatever you set it to.", settings = "Change Speed Boost Amount"},
                new Module { name = "Grip Speed Boost", method =() => { if (rightGrab) { Movement.SpeedBoost(); } }, toolTip = "Changes your speed to whatever you set it to, if you're holding right grip.", settings = "Change Speed Boost Amount"},
                new Module { name = "Dynamic Speed Boost", method = Movement.DynamicSpeedBoost, toolTip = "Dynamically changes your speed to whatever you set it to when tagged players get closer to you.", settings = "Change Speed Boost Amount"},
                new Module { name = "Velocity Fly", postMethod = Movement.VelocityFly, toolTip = "Flies you around with lots of velocity while holding <color=green>A</color>, keeping your momentum."},
                new Module { name = "PBBV Walk", enableMethod = Movement.PBBVWalk, disableMethod = Movement.PBBVWalk, toolTip = "Limits your movement speed so you can only turn in place, like PBBV."},
                new Module { name = "Anti Planet Pull", method = Movement.ToggleAntiPlanetPull, disableMethod = Movement.ToggleAntiPlanetPull, toolTip = "Stops planets in the space map from pulling you in."},
                new Module { name = "No Slippery Walls", enableMethod = Movement.EnableNoSlipperyWalls, disableMethod = Movement.DisableNoSlipperyWalls, toolTip = "Makes the slippery walls in the forest pit non slippery."},
                new Module { name = "Uncap Max Velocity", aliases = new[] { "Velmax" }, method =() => References.Player.maxJumpSpeed = float.MaxValue, toolTip = "Removes the velocity limit of walking."},
                new Module { name = "Always Max Velocity", method = Movement.AlwaysMaxVelocity, toolTip = "Always makes you go as fast as the velocity limit."},
                new Module { name = "Disable Velocity Cap", enableMethod = Movement.DisableVelocityCap, disableMethod =() => Movement.playspace.enabled = true, toolTip = "Lets you go as fast as you want without hitting the velocity limit."},
                new Module { name = "Tag Speed Practice", aliases = new[] { "PracticeMod", "Practice Speed", "Infection Speed", "Runner Speed", "Tagger Speed" }, method = TagSpeedPractice.Update, disableMethod = TagSpeedPractice.Disable, toolTip = "Gives you the exact speed of a round of infection with the players you picked. Only works while you are alone in a private room.", settings = "Change Practice Players" },
                new Module { name = "Movement Coach", aliases = new[] { "Jump Stats", "Push Angle", "Hand Speed", "Movement Analysis" }, enableMethod = MovementCoach.Enable, disableMethod = MovementCoach.Disable, toolTip = "Stand still after a run to see the numbers of your last jumps and a line along your way.", legal = true, settings = "Change Coach Jumps" },
                new Module { name = "Trick Score", aliases = new[] { "Combo Meter", "Style Meter", "Parkour Score", "Flip Score", "Trick Combo" }, enableMethod = TrickScore.Enable, disableMethod = TrickScore.Disable, toolTip = "Gives points for flips, wall runs, pinch climbs and long gaps. The combo ends when you stop moving.", legal = true },

                new Module { name = "Funny Movement", displayName = "Exponential Movement", aliases = new[] { "Funny Movement" }, method = Movement.FunMove, toolTip = "Multiplies your velocity every frame, making you exponential."},
                new Module { name = "Fake Grey Screen", method = Rig.FakeGreyScreen, disableMethod = Rig.FixHead, toolTip = "Makes your head flick backwards when you click your right joystick."},

                new Module { name = "Slip Slap", enableMethod = Movement.SlipSlap, disableMethod = Movement.DisableSlipSlap, toolTip = "Allows you to slip slap again."},
                new Module { name = "Slippery Hands", displayName = "Slippery Surfaces", aliases = new[] { "Slippery Hands" }, enableMethod =() => SlidePercentage.everythingSlippery = true, disableMethod =() => SlidePercentage.everythingSlippery = false, toolTip = "Makes everything ice, as in extremely slippery."},
                new Module { name = "Grippy Hands", displayName = "No Slippery Surfaces", aliases = new[] { "Grippy Hands" }, enableMethod =() => SlidePercentage.everythingGrippy = true, disableMethod =() => SlidePercentage.everythingGrippy = false, toolTip = "Disables any slipperiness of any surfaces."},
                new Module { name = "Slippery Surface Helper", aliases = new[] { "Slippery Wall Helper" }, enableMethod =() => SlidePercentage.minimalSlip = true, disableMethod =() => SlidePercentage.minimalSlip = false, toolTip = "Helps you stick to slippery walls more, but doesn't remove the slipperiness."},
                new Module { name = "Sticky Hands", method = Movement.StickyHands, disableMethod = Movement.DisableStickyHands, toolTip = "Makes your hands really sticky."},
                new Module { name = "Climby Hands", method = Movement.ClimbyHands, disableMethod = Movement.DisableClimbyHands, toolTip = "Lets you climb everything like a rope."},
                new Module { name = "Disable Hands", method =() => Movement.SetHandEnabled(false), disableMethod =() => Movement.SetHandEnabled(true), toolTip = "Disables your hand colliders."},
                new Module { name = "Disable Body Collider", method =() => References.BodyCollider.enabled = false, disableMethod =() => References.BodyCollider.enabled = true, toolTip = "Disables your body's collider."},
                new Module { name = "Disable Head Collider", method =() => References.HeadCollider.enabled = false, disableMethod =() => References.HeadCollider.enabled = true, toolTip = "Disables your head's collider."},

                new Module { name = "Slide Control Helper", aliases = new[] { "Slide Helper" }, enableMethod = SlideControlHelper.Start, disableMethod = SlideControlHelper.Stop, toolTip = "Hold <color=green>right grip</color> to steer your slide in the direction you are looking."},
                new Module { name = "Slide Control", enableMethod = Movement.EnableSlideControl, disableMethod = Movement.DisableSlideControl, toolTip = "Lets you control yourself on ice. Use Slide Control Amount in Movement Settings to pick how much grip.", settings = "Slide Control Amount"},

                new Module { name = $"Launch {Bracket("green", "A")}", method = Fun.Launch, toolTip = "Launches you straight up when you press <color=green>A</color>.", settings = "Change Launch Strength"},
                new Module { name = "Backwards", method = Fun.Backwards, toolTip = "Flips your horizontal velocity every frame: forward becomes backward, left becomes right."},
                new Module { name = $"Drop Platform {Bracket("green", "A")}", method = Fun.DropPlatform, disableMethod = Fun.DropPlatformOff, toolTip = "Press <color=green>A</color> to drop a solid platform under your feet. Spawns up to twelve before recycling.", settings = "Change Platform Type"},
                new Module { name = "Velocity Boost", aliases = new[] { "Vel Boost" }, enableMethod = Movement.EnableVelMaxBoost, disableMethod = Movement.DisableVelMaxBoost, toolTip = "Raises your velocity cap. You can change the multiplier in Movement Settings.", settings = "Change Vel Boost Multiplier"},
                new Module { name = "Clockwise Rotating Playspace", method = Fun.FastTurn, toolTip = "Continuously rotates your playspace clockwise."},
                new Module { name = "Counter Clockwise Rotating Playspace", method = Fun.ReverseTurn, toolTip = "Continuously rotates your playspace counter-clockwise."},
                new Module { name = "Sync Body", method = Fun.ForceRigidbodySync, isTogglable = false, toolTip = "Forces an immediate rigidbody sync on the local player."},
                new Module { name = "Reset Hands", method = Fun.ResetRigHands, isTogglable = false, toolTip = "Resets both your hand positions."},
                new Module { name = "Reset Interp", method = Fun.ResetRigidbodyInterpolation, isTogglable = false, toolTip = "Resets the player's rigidbody interpolation."},
                new Module { name = "Max Slip", method = Fun.MaximumSlip, toolTip = "Keeps both hands at maximum slip every frame."},
                new Module { name = "Teleport Origin", aliases = new[] { "TP Origin" }, method = Fun.TeleportToOrigin, isTogglable = false, toolTip = "Teleports you to world origin."},
                new Module { name = "Teleport Up", aliases = new[] { "TP Up" }, method = Fun.TeleportUp, isTogglable = false, toolTip = "Teleports you ten meters straight up."},
                new Module { name = "Teleport Down", aliases = new[] { "TP Down" }, method = Fun.TeleportDown, isTogglable = false, toolTip = "Teleports you ten meters straight down."},
                new Module { name = "Lock Height", method = Fun.LockHeight, disableMethod =() => Fun.lockHeightY = null, toolTip = "Locks your Y position to where you were when enabled so you can't rise or fall."},
                new Module { name = "Rumble", method = Fun.RumbleHands, toolTip = "Sends max-amplitude haptic vibration to both controllers every frame."},
                new Module { name = $"Freeze Left Hand {Bracket("green", "Hold")}", method = Fun.FreezeLeftHand, toolTip = "Keeps your left hand position frozen every frame via GTPlayer's TempFreezeHand."},
                new Module { name = $"Freeze Right Hand {Bracket("green", "Hold")}", method = Fun.FreezeRightHand, toolTip = "Keeps your right hand position frozen every frame via GTPlayer's TempFreezeHand."},

                new Module { name = "Throw Controllers", method = Movement.ThrowControllers, toolTip = "Lets you throw your controllers with <color=green>X</color> or <color=green>A</color>."},
                new Module { name = "Controller Flick", aliases = new[] { "DC Flick", "Disconnect Flick" }, enableMethod = Movement.EnableControllerFlick, method = Movement.ControllerFlick, disableMethod = Movement.DisableControllerFlick, toolTip = "Flicks your controllers in a similar way to disconnecting them with <color=green>X</color> or <color=green>A</color>."},

                new Module { name = $"Flick Jump {Bracket("green", "A")}", method = Movement.FlickJump, toolTip = "Makes your hand go down really fast when holding <color=green>A</color>."},

                new Module { name = "Bunny Hop", aliases = new[] { "Bhop" }, method = Movement.BunnyHop, toolTip = "Makes you automatically jump when on the ground."},
                new Module { name = "Strafe", method = Movement.Strafe, toolTip = "Makes you strafe when in the air.", settings = "Hand Oriented Strafe"},
                new Module { name = "Dynamic Strafe", method = Movement.DynamicStrafe, toolTip = "Makes you dynamically strafe when in the air.", settings = "Hand Oriented Strafe"},
                new Module { name = $"Ground Helper {Bracket("green", "G")}", method = Movement.GroundHelper, toolTip = "Helps you run on ground when holding <color=green>grip</color>."},

                new Module { name = "Low FPS Movement", enableMethod = Movement.LowFPSMovement, disableMethod =() => References.Tagger._forceFramerateCheck = true, toolTip = "Simulates movement at low FPS by changing how your velocity is stored."},
                new Module { name = "Low FPS Movement Fix", aliases = new[] { "Lag Fix", "Lag Movement", "Frame Drop Fix", "FPS Drop Fix" }, enableMethod =() => LowFPSFix.enabled = true, disableMethod =() => LowFPSFix.enabled = false, toolTip = "Keeps your jumps and smooth turning at their normal speed when your FPS drops."},
                new Module { name = "Dynamic Turn Speed", aliases = new[] { "Smooth Turn Speed", "Analog Turning", "Joystick Turn Speed" }, enableMethod =() => SmoothTurnPatch.dynamicSpeed = true, disableMethod =() => SmoothTurnPatch.dynamicSpeed = false, toolTip = "Turns you slower the less you push the <color=green>joystick</color>. Needs smooth turning.", legal = true},

                new Module { name = "Bouncy", enableMethod = Movement.PreBouncy, method = Movement.Bouncy, disableMethod = Movement.PostBouncy, toolTip = "Makes you really bouncy when on the ground."},
                new Module { name = "Solid Water", aliases = new[] { "Jesus" }, enableMethod = Movement.SolidWater, disableMethod = Movement.FixWater, toolTip = "Makes the water solid in the beach map." },
                new Module { name = "Disable Water", enableMethod = Movement.DisableWater, disableMethod = Movement.FixWater, toolTip = "Disables the water in the beach map." },
                new Module { name = "Air Swim", aliases = new[] { "Fish" }, method = Movement.AirSwim, disableMethod = Movement.DisableAirSwim, toolTip = "Puts you in a block of water, letting you swim in the air." },
                new Module { name = "Fast Swim", method =() => Movement.SetSwimSpeed(10f), disableMethod =() => Movement.SetSwimSpeed(), toolTip = "Lets you swim faster in water." },
                new Module { name = "Liquid Run Helper", enableMethod =() => Movement.LiquidRunHelper(true), disableMethod =() => Movement.LiquidRunHelper(false), toolTip = "Adds back the nostalgic water running to the game." },
                new Module { name = "Disable Air", displayName = "Disable Wind Barriers", aliases = new[] { "Disable Air" }, enableMethod =() => { ForceVolumes.enabled = true; GetObject("Environment Objects/LocalObjects_Prefab/Forest/Environment/Forest_ForceVolumes/").SetActive(false); GetObject("Environment Objects/LocalObjects_Prefab/ForestToHoverboard/TurnOnInForestAndHoverboard/ForestDome_CollisionOnly").SetActive(false); }, disableMethod =() => { ForceVolumes.enabled = false; GetObject("Environment Objects/LocalObjects_Prefab/Forest/Environment/Forest_ForceVolumes/").SetActive(true); GetObject("Environment Objects/LocalObjects_Prefab/ForestToHoverboard/TurnOnInForestAndHoverboard/ForestDome_CollisionOnly").SetActive(true); }, toolTip = "Disables the wind barriers in every map." },

            },

            [Movement.FortniteEmotes.Category] = Movement.FortniteEmotes.BuildModules(),
            [Movement.FortniteEmotes.SelectCategory] = Movement.FortniteEmotes.SelectModules(),
            [Animations.Category] = Animations.BuildModules(),
            ["Rig Mods"] = new[]
            {
                new Module { name = "Exit Rig Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page."},

                new Module { name = $"Ghost {Bracket("green", "A")}", method = Rig.Ghost, disableMethod = Rig.EnableRig, toolTip = "Keeps your rig still when holding <color=green>A</color>.", settings = "Non-Togglable Ghost"},
                new Module { name = $"Invisible {Bracket("green", "B")}", method = Rig.Invisible, disableMethod = Rig.EnableRig, toolTip = "Makes you go invisible when holding <color=green>B</color>.", settings = "Non-Togglable Invisible"},
                new Module { name = "Weeping Angel", method = Rig.WeepingAngel, disableMethod = Rig.DisableWeepingAngel, toolTip = "Freezes your rig in place whenever someone is watching you." },
                new Module { name = "Weeping Angel Chase", toolTip = "Makes the weeping angel mod chase whoever isn't watching you instead of staying still." },
                ButtonHelper.Create("cwaMode", () => Rig.WeepingAngelModeNames, Rig.weepingAngelMode, Rig.ApplyWeepingAngelMode, "Changes who can trigger the weeping angel mod.", overlapText: "Change Weeping Angel Mode"),
                new Module { name = "Rig Gun", method = Rig.RigGun, toolTip = "Moves your rig to wherever your hand desires."},
                new Module { name = "Become Player Gun", method = Rig.BecomePlayerGun, disableMethod =() => References.LocalRig.enabled = true, toolTip = "Copies the pose and position of whoever your hand desires, becoming them."},
                new Module { name = "Reset Rig", method = Rig.ResetRig, isTogglable = false, toolTip = "Resets your rig back to normal if it's stuck from another mod."},
                new Module { name = "Ragdoll Rig", enableMethod = Ragdoll.EnableRagdollRig, method = Ragdoll.RagdollRig, disableMethod = Ragdoll.DisableRagdollRig, excludeFromSave = true, toolTip = "Downloads the RagdollMod assets on first use. Click the right joystick or press keyboard B to ragdoll or stand up."},
                new Module { name = $"Rig Physics {Bracket("green", "T")}", method = Rig.RigPhysics, disableMethod = Rig.DisableRigPhysics, toolTip = "Turns your rig into a physical object when holding <color=green>trigger</color>."},
                new Module { name = $"Grab Rig {Bracket("green", "G")}", method = Rig.GrabRig, toolTip = "Lets you grab your rig when holding <color=green>grip</color>."},
                new Module { name = "Spin Head X", method =() => Rig.SpinHead("x"), disableMethod = Rig.FixHead, toolTip = "Spins your head on the X axis."},
                new Module { name = "Spin Head Y", method =() => Rig.SpinHead("y"), disableMethod = Rig.FixHead, toolTip = "Spins your head on the Y axis."},
                new Module { name = "Spin Head Z", method =() => Rig.SpinHead("z"), disableMethod = Rig.FixHead, toolTip = "Spins your head on the Z axis."},
                new Module { name = $"Spaz Rig {Bracket("green", "A")}", enableMethod = Rig.EnableSpazRig, method = Rig.SpazRig, disableMethod = Rig.DisableSpazRig, toolTip = "Makes every part of your rig spaz out a little bit when holding <color=green>A</color>."},
                new Module { name = "Spaz Full Body", enableMethod =() => Torso.VRRigLateUpdate += Rig.VRRigLateUpdate_SpazBody, method =() => ghostException = true, disableMethod =() => { Torso.VRRigLateUpdate -= Rig.VRRigLateUpdate_SpazBody; ghostException = false; }, toolTip = "Makes your body spaz in a bunch of different directions."},
                new Module { name = $"Spaz Rig Hands {Bracket("green", "A")}", method = Rig.SpazHands, toolTip = "Makes your rig's hands spaz out everywhere when holding <color=green>A</color>."},
                new Module { name = $"Spaz Hands {Bracket("green", "A")}", method = Rig.SpazRealHands, toolTip = "Makes your hands spaz out everywhere when holding <color=green>A</color>."},
                new Module { name = "Random Spaz Head Position", enableMethod = Rig.EnableSpazHead, method = Rig.RandomSpazHeadPosition, disableMethod = Rig.FixHeadPosition, toolTip = "Makes your head position spaz out for 0 to 1 seconds every 1 to 4 seconds."},
                new Module { name = "Random Spaz Head", displayName = "Random Spaz Head Rotation", method = Rig.RandomSpazHead, disableMethod = Rig.FixHead, toolTip = "Makes your head rotation spaz out for 0 to 1 seconds every 1 to 4 seconds."},
                new Module { name = "Spaz Head Position", enableMethod = Rig.EnableSpazHead, method = Rig.SpazHeadPosition, disableMethod = Rig.FixHeadPosition, toolTip = "Makes your head position spaz out."},
                new Module { name = "Spaz Head", displayName = "Spaz Head Rotation", method = Rig.SpazHead, disableMethod = Rig.FixHead, toolTip = "Makes your head rotation spaz out."},
                new Module { name = "Spaz Head X", method =() => Rig.SpazHead("x"), disableMethod = Rig.FixHead, toolTip = "Spaz your head on the X axis."},
                new Module { name = "Spaz Head Y", method =() => Rig.SpazHead("y"), disableMethod = Rig.FixHead, toolTip = "Spaz your head on the Y axis."},
                new Module { name = "Spaz Head Z", method =() => Rig.SpazHead("z"), disableMethod = Rig.FixHead, toolTip = "Spaz your head on the Z axis."},
                new Module { name = "Laggy Rig", method = Rig.LaggyRig, disableMethod = Rig.EnableRig, toolTip = "Makes your rig laggy."},
                new Module { name = "Smooth Rig", method =() => PhotonNetwork.SerializationRate = 30, disableMethod =() => PhotonNetwork.SerializationRate = 10, toolTip = "Sends your rig 30 times a second while every other networked object stays at 10."},
                new Module { name = "Snappy Rig", enableMethod = Rig.SnappyRig, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Sends your rig 30 times a second while every other networked object stays at 10."},
                new Module { name = "Instant Teleport on Speed", method =() => References.LocalRig.justTeleportedSendsRemaining = 3, toolTip = "Instantly teleports your rig when moving too fast."},
                new Module { name = "Flash Rig", method = Rig.FlashRig, disableMethod = Rig.EnableRig, toolTip = "Flashes your rig rapidly."},
                new Module { name = "Double Rig", method = Rig.DoubleRig, disableMethod = Rig.EnableRig, toolTip = "Flashes your rig rapidly in two positions at once, making it look like there is a clone of you orbitting you."},
                new Module { name = "Double Orbit Rig", method = Rig.DoubleOrbitRig, disableMethod = Rig.EnableRig, toolTip = "Flashes your rig rapidly in two positions at once, making it look like there is a clone of you orbitting you."},
                new Module { name = "Human Rig", aliases = new[] { "Legs", "Kyle Rig", "Walking Rig" }, enableMethod = HumanRig.Enable, method = HumanRig.Update, disableMethod = HumanRig.Disable, settings = "Change Human Rig Mode", toolTip = "Gives you legs by using a second upside-down gorilla, with real walking, running, jumping and falling. On PC use <color=green>WASD</color>, <color=green>shift</color> to run, <color=green>space</color> to jump and <color=green>right click</color> to look. In VR use the <color=green>left joystick</color> and <color=green>A</color>. Source Movement takes over the movement if it is on. Works with emotes."},
                new Module { name = "Mech", aliases = new[] { "Robot", "Mecha" }, enableMethod = MechRig.Enable, method = MechRig.Update, disableMethod = MechRig.Disable, settings = "Change Mech Mode", toolTip = "Makes you the head of a floating mech, with one gorilla as the body and one as each arm. In VR the arms copy yours and the claws close with <color=green>grip</color> or <color=green>trigger</color>, and you move with <color=green>left joystick</color>. On PC use <color=green>WASD</color> and punch with the <color=green>mouse buttons</color>."},
                new Module { name = "Rig Duplicator", enableMethod = Rig.EnableRigDuplicator, method = Rig.RigDuplicator, disableMethod = Rig.EnableRig, toolTip = "Press <color=green>right primary</color> to save your current rig pose. Every frame it cycles your rig through the saved poses and back to your current position, making clones of yourself."},
                new Module { name = $"Update Rig {Bracket("green", "A")}", method = Rig.UpdateRig, disableMethod = Rig.EnableRig, toolTip = "Freezes your rig in place. Whenever you click <color=green>A</color>, your rig will update."},
                new Module { name = "Freeze Rig Limbs", method = Rig.FreezeRigLimbs, disableMethod =() => References.LocalRig.enabled = true, toolTip = "Makes your hands and head freeze on your rig, but not your body."},
                new Module { name = "Freeze Rig Body", method = Rig.FreezeRigBody, disableMethod =() => References.LocalRig.enabled = true, toolTip = "Makes your body freeze on your rig, but not your hands and head."},
                new Module { name = "Freeze Rig", method = Rig.FreezeRig, disableMethod =() => { References.LocalRig.enabled = true; Rig.startPosition = null; }, toolTip = "Makes your body freeze on your rig, but not your hands and head."},
                new Module { name = "Paralyze Rig", aliases = new[] { "Remove Arms", "Remove Limbs" }, method = Rig.ParalyzeRig, disableMethod =() => References.LocalRig.enabled = true, toolTip = "Removes your arms from your rig."},
                new Module { name = "Remove Left Arm", enableMethod =() => Torso.VRRigLateUpdate += Rig.RemoveLeftArmUpdate, disableMethod =() => Torso.VRRigLateUpdate -= Rig.RemoveLeftArmUpdate, toolTip = "Removes your left arm from your rig."},
                new Module { name = "Remove Right Arm", enableMethod =() => Torso.VRRigLateUpdate += Rig.RemoveRightArmUpdate, disableMethod =() => Torso.VRRigLateUpdate -= Rig.RemoveRightArmUpdate, toolTip = "Removes your right arm from your rig."},
                new Module { name = "Chicken Rig", method = Rig.ChickenRig, disableMethod =() => References.LocalRig.enabled = true, toolTip = "Makes your rig look like a chicken."},
                new Module { name = "Amputate Rig", aliases = new[] { "Remove Limbs" }, method = Rig.AmputateRig, disableMethod =() => References.LocalRig.enabled = true, toolTip = "Removes all of your limbs from your rig."},
                new Module { name = "Decapitate Rig", aliases = new[] { "Headless", "Remove Head" }, enableMethod =() => Torso.VRRigLateUpdate += Rig.DecapitateRigUpdate, disableMethod =() => Torso.VRRigLateUpdate -= Rig.DecapitateRigUpdate, toolTip = "Removes the head from your rig."},
                new Module { name = "Static Body Tracking", enableMethod =() => Torso.VRRigLateUpdate += Rig.VRRigLateUpdate_FakeFBT, disableMethod =() => Torso.VRRigLateUpdate -= Rig.VRRigLateUpdate_FakeFBT, toolTip = "Fakes full body tracking by making your rig follow your camera orientation."},
                new Module { name = "Z Fighting Gun", method = Rig.ZFightingGun, disableMethod =() => References.LocalRig.enabled = true, settings = "zFightFace", toolTip = "Points at a surface and embeds your rig just into it so it z-fights. Pick which face in settings."},
                new Module { name = "Freeze Rig Height", enableMethod =() => Torso.VRRigLateUpdate += Rig.FreezeRigHeight, method =() => ghostException = true, disableMethod =() => { Torso.VRRigLateUpdate -= Rig.FreezeRigHeight; ghostException = false; Rig.rigLockHeightY = null; }, toolTip = "Freezes your rig's Y position where it was when enabled, while your real body keeps moving."},
                new Module { name = "Control Rig Rotation", enableMethod =() => Torso.VRRigLateUpdate += Rig.VRRigLateUpdate_Control, disableMethod =() => Torso.VRRigLateUpdate -= Rig.VRRigLateUpdate_Control, toolTip = "Control your rig rotation with your joysticks or arrow keys. Click either joystick or enter to reset rotation."},
                new Module { name = "Control Body Rotation", postMethod = Rig.ControlBodyRotation, toolTip = "Control your body rotation with your joysticks or arrow keys. Click either joystick or enter to reset rotation."},
                new Module { name = "Flip", enableMethod =() => Torso.VRRigLateUpdate += Rig.Flip, disableMethod =() => { Torso.VRRigLateUpdate -= Rig.Flip; Movement.UnflipCharacter(); }, toolTip = "Makes you flip back when you click your A button, flip forwards when you click your B button."},
                new Module { name = "Spider Crawl", aliases = new[] { "Crawl" }, postMethod = Rig.SpiderCrawl, toolTip = "Makes you look like a spider."},
                new Module { name = "Butt Head", postMethod =() => Rig.ButtHead(), toolTip = "Flips your rig so your head is where your butt should be."},
                new Module { name = "Flat On Back", postMethod =() => Rig.FlatOnBack(), toolTip = "Lays your rig flat on its back."},
                new Module { name = "Lay Down", postMethod =() => Rig.LayDown(), toolTip = "Lays your rig down."},
                new Module { name = "Sideways", postMethod =() => Rig.Sideways(), toolTip = "Tips your rig onto its side."},
                new Module { name = "Tilt Left", postMethod =() => Rig.TiltLeft(), toolTip = "Tilts your rig to the left."},
                new Module { name = "Tilt Right", postMethod =() => Rig.TiltRight(), toolTip = "Tilts your rig to the right."},
                new Module { name = "Lean Forward", postMethod =() => Rig.LeanForward(), toolTip = "Leans your rig forward."},
                new Module { name = "Lean Back", postMethod =() => Rig.LeanBack(), toolTip = "Leans your rig backward."},
                new Module { name = "Upwards Body", postMethod = Rig.UpwardsBody, toolTip = "Makes your body point upwards."},
                new Module { name = "Spin Rig Body", method =() => Rig.SetSpinBodyPatch(true), disableMethod =() => Rig.SetSpinBodyPatch(false), toolTip = "Makes your body spin around, but not your head."},
                new Module { name = "Spaz Rig Body", method =() => Rig.SetBodyPatch(true, Torso.PoseMode.Spaz), disableMethod =() => Rig.SetBodyPatch(false), toolTip = "Gives your body a seizure, randomizing its rotation."},
                new Module { name = "Reverse Rig Body", method =() => Rig.SetBodyPatch(true, Torso.PoseMode.BackwardsBody), disableMethod =() => Rig.SetBodyPatch(false), toolTip = "Flips your body around backwards, but not your head."},
                new Module { name = "Backwards Rig", method =() => Rig.SetBodyPatch(true, Torso.PoseMode.BackwardsRig), disableMethod =() => Rig.SetBodyPatch(false), toolTip = "Flips your whole rig around backwards, head included."},
                new Module { name = "Upside Down Body", method =() => Rig.SetBodyPatch(true, Torso.PoseMode.UpsideDownBody), disableMethod =() => Rig.SetBodyPatch(false), toolTip = "Flips your body upside down, but not your head."},
                new Module { name = "Upside Down Rig Full", method =() => Rig.SetBodyPatch(true, Torso.PoseMode.UpsideDownRig), disableMethod =() => Rig.SetBodyPatch(false), toolTip = "Flips your whole rig upside down, head included."},
                new Module { name = "Forwards Body", method =() => Rig.SetBodyPatch(true, Torso.PoseMode.ForwardsBody), disableMethod =() => Rig.SetBodyPatch(false), toolTip = "Makes your body point forwards, but not your head."},
                new Module { name = "Forwards Rig", method =() => Rig.SetBodyPatch(true, Torso.PoseMode.ForwardsRig), disableMethod =() => Rig.SetBodyPatch(false), toolTip = "Makes your whole rig point forwards, head included."},
                new Module { name = "Bellydance Body", method =() => Rig.SetBodyPatch(true, Torso.PoseMode.BellydanceBody), disableMethod =() => Rig.SetBodyPatch(false), toolTip = "Leans your body forwards and shakes it in a small circle, like a twerk."},
                new Module { name = "Twerk Body", method =() => Rig.SetBodyPatch(true, Torso.PoseMode.TwerkBody), disableMethod =() => Rig.SetBodyPatch(false), toolTip = "Leans your body backwards and shakes it in a small circle, like a twerk."},
                new Module { name = "Crawling Body", method =() => Rig.SetBodyPatch(true, Torso.PoseMode.CrawlingBody), disableMethod =() => Rig.SetBodyPatch(false), toolTip = "Makes your body point backwards like you're crawling, but not your head."},
                new Module { name = "Crawling Rig", method =() => Rig.SetBodyPatch(true, Torso.PoseMode.CrawlingRig), disableMethod =() => Rig.SetBodyPatch(false), toolTip = "Makes your whole rig point backwards like you're crawling, head included."},
                new Module { name = "Spaz Rig Full", method =() => Rig.SetBodyPatch(true, Torso.PoseMode.SpazRig), disableMethod =() => Rig.SetBodyPatch(false), toolTip = "Gives your whole rig a seizure, head included."},
                new Module { name = "Spin Body Y", method =() => Rig.SetSpinBodyPatch(true, Torso.PoseMode.SpinBotY), disableMethod =() => Rig.SetSpinBodyPatch(false), toolTip = "Spins your whole rig on the y axis, head included."},
                new Module { name = "Spin Body Z", method =() => Rig.SetSpinBodyPatch(true, Torso.PoseMode.SpinBotZ), disableMethod =() => Rig.SetSpinBodyPatch(false), toolTip = "Spins your whole rig on the z axis, head included."},
                new Module { name = "Spin Body X", method =() => Rig.SetSpinBodyPatch(true, Torso.PoseMode.SpinBotX), disableMethod =() => Rig.SetSpinBodyPatch(false), toolTip = "Spins your whole rig on the x axis, head included."},
                new Module { name = "Spin Body Forwards", method =() => Rig.SetSpinBodyPatch(true, Torso.PoseMode.SpinBotForwards), disableMethod =() => Rig.SetSpinBodyPatch(false), toolTip = "Spins your whole rig on the y axis while leaning forwards, head included."},
                new Module { name = "Spin Body Crawling", method =() => Rig.SetSpinBodyPatch(true, Torso.PoseMode.SpinBotCrawling), disableMethod =() => Rig.SetSpinBodyPatch(false), toolTip = "Spins your whole rig on the y axis while leaning backwards, head included."},

                new Module { name = $"Draw Line {Bracket("green", "G")}", method = Fun.DrawLine, disableMethod = Rig.EnableRig, toolTip = "Draws a line with your rig's trail while holding <color=green>grip</color>."},
                new Module { name = $"Draw Circle {Bracket("green", "G")}", method = Fun.DrawCircle, disableMethod = Rig.EnableRig, toolTip = "Draws a circle with your rig's trail while holding <color=green>grip</color>."},

                new Module { name = "Upside Down Spin Bot", method =() => Rig.SetSpinBodyPatch(true, Torso.PoseMode.UpsideDownSpinBot), disableMethod =() => Rig.SetSpinBodyPatch(false), toolTip = "Spins your whole upside down rig on the y axis, head included."},
                new Module { name = "Rec Room Body", method = Rig.RecRoomBody, disableMethod =() => Rig.SetBodyPatch(false), toolTip = "Makes your rig like how the Rec Room bodies are."},
                new Module { name = "Semi Full Body", method = Rig.SemiFullBody, disableMethod =() => Rig.SetBodyPatch(false), toolTip = "Turns your torso toward your hands when they are both below your head, and follows your head otherwise."},
                new Module { name = "Full Body Tracking", aliases = new[] { "FBT", "Trackers", "Vive Trackers", "SlimeVR" }, enableMethod = Rig.BodyTracking.Enable, method = Rig.BodyTracking.Update, disableMethod = Rig.BodyTracking.Disable, toolTip = "Moves your body with the SteamVR trackers you have on. Your waist, chest and elbows always work, and your feet and knees do too with Human Rig on. Stand in a T-pose and press <color=green>both triggers</color> to calibrate."},
                new Module { name = "Recalibrate Full Body Tracking", aliases = new[] { "FBT" }, method = Rig.BodyTracking.Recalibrate, isTogglable = false, toolTip = "Lets you calibrate your trackers again, or add ones you turned on later."},
                new Module { name = "Face Tracking", aliases = new[] { "Mouth Tracking", "Quest Pro" }, enableMethod = Microphone.FaceTracking.Enable, method = Microphone.FaceTracking.Update, disableMethod = Microphone.FaceTracking.Disable, toolTip = "Opens your gorilla's mouth with yours while you are not talking, using face tracking from Virtual Desktop or Steam Link. Close your eyes with your mouth open to scream."},
                ButtonHelper.CreateNumeric("Face Tracking Sensitivity", 5, 30, 10, v => Microphone.FaceTracking.Sensitivity = v / 10f, v => (v / 10f).ToString("0.0") + "x", "Changes how little you have to open your mouth for Face Tracking.", true),
                new Module { name = "Upside Down Rig", aliases = new[] { "Dinnerbone" }, enableMethod =() => Torso.VRRigLateUpdate += Rig.VRRigLateUpdate_Dinnerbone, method =() => ghostException = true, disableMethod =() => { Torso.VRRigLateUpdate -= Rig.VRRigLateUpdate_Dinnerbone; ghostException = false;  }, toolTip = "Flips you upside down, inspired by the easter egg in Minecraft."},
                new Module { name = $"Freeze Body Rotation {Bracket("green", "G")}", method = Rig.FreezeBodyRotation, disableMethod =() => Rig.SetBodyPatch(false), toolTip = "Freezes your body rotation in place, but not your head, when holding <color=green>grip</color>."},
                new Module { name = $"Auto Dance {Bracket("green", "A")}", aliases = new[] { "Emote" }, method = Rig.AutoDance, toolTip = "Makes you dance when holding <color=green>A</color>."},
                new Module { name = $"Auto Griddy {Bracket("green", "A")}", method = Rig.AutoGriddy, toolTip = "Makes you griddy when holding <color=green>A</color>."},
                new Module { name = "Fortnite Emotes", method =() => CurrentCategoryName = Movement.FortniteEmotes.Category, isTogglable = false, toolTip = "Opens the Fortnite emotes." },
                new Module { name = "Animations", method =() => CurrentCategoryName = Animations.Category, isTogglable = false, toolTip = "Plays animations from your Animations folder, and records your own." },
                new Module { name = $"Auto T Pose {Bracket("green", "A")}", displayName = $"T Pose {Bracket("green", "A")}", method = Rig.AutoTPose, toolTip = "Makes you t pose when holding <color=green>A</color>. Good for fly trolling."},
                new Module { name = $"Helicopter {Bracket("green", "A")}", method = Rig.Helicopter, toolTip = "Turns you into a helicopter when holding <color=green>A</color>."},
                new Module { name = $"Beyblade {Bracket("green", "A")}", method = Rig.Beyblade, toolTip = "Turns you into a beyblade when holding <color=green>A</color>."},
                new Module { name = $"Still Beyblade {Bracket("green", "A")}", method = Rig.StillBeyblade, disableMethod =() => Rig.stillBeybladeStartPos = Vector3.zero, toolTip = "Turns you into a beyblade when holding <color=green>A</color>. Doesn't move you."},
                new Module { name = "Spin Bot", enableMethod =() => Torso.VRRigLateUpdate += Rig.SpinBot, method =() => ghostException = true, disableMethod =() => { Torso.VRRigLateUpdate -= Rig.SpinBot; ghostException = false; }, toolTip = "Makes your body spin around, but not your head."},
                new Module { name = "Elbow Spin Bot", enableMethod =() => Torso.VRRigLateUpdate += Rig.ElbowSpinBot, disableMethod =() => { Torso.VRRigLateUpdate -= Rig.ElbowSpinBot; Rig.ResetElbows(); }, toolTip = "Spins your elbow directions around."},
                new Module { name = "Spaz Elbows", enableMethod =() => Torso.VRRigLateUpdate += Rig.SpazElbows, disableMethod =() => { Torso.VRRigLateUpdate -= Rig.SpazElbows; Rig.ResetElbows(); }, toolTip = "Randomizes your elbow directions every frame."},
                new Module { name = "Anti Aim", enableMethod =() => Torso.VRRigLateUpdate += Rig.AntiAim, method =() => ghostException = true, disableMethod =() => { Torso.VRRigLateUpdate -= Rig.AntiAim; ghostException = false; }, toolTip = "Makes your body spaz rotation, like some combat clients, to prevent being hit by projectiles."},
                new Module { name = $"Fan {Bracket("green", "A")}", method = Rig.Fan, toolTip = "Turns you into a fan when holding <color=green>A</color>."},
                new Module { name = "Ghost Animations", method = Rig.GhostAnimations, disableMethod = Rig.DisableGhostAnimations, toolTip = "Makes you look like a ghost, making your movement snappy and slow."},
                new Module { name = "Minecraft Animations", method = Rig.MinecraftAnimations, disableMethod = Rig.EnableRig, toolTip = "Puts your hands down, and makes you walk when holding <color=green>A</color>. You can also point with <color=green>B</color>."},
                new Module { name = "Stare at Nearby", displayName = "Stare At Player Nearby", enableMethod =() => Torso.VRRigLateUpdate += Rig.StareAtNearby, disableMethod =() => Torso.VRRigLateUpdate -= Rig.StareAtNearby, toolTip = "Makes you stare at the nearest player."},
                new Module { name = "Stare at Player Gun", method = Rig.StareAtGun, disableMethod =() => Torso.VRRigLateUpdate -= Rig.StareAtTarget, toolTip = "Makes you stare at whoever your hand desires."},
                new Module { name = "Stare at All Players", aliases = new[] { "Owl" }, enableMethod = Rig.StareAtAll, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Makes you stare at everyone in the room."},
                new Module { name = "Eye Contact", enableMethod =() => Torso.VRRigLateUpdate += Rig.EyeContact, disableMethod =() => Torso.VRRigLateUpdate -= Rig.EyeContact, toolTip = "Makes you stare at anyone who is looking at you."},
                new Module { name = "Floating Rig", enableMethod = Rig.EnableFloatingRig, method = Rig.FloatingRig, disableMethod = Rig.DisableFloatingRig, toolTip = "Makes your rig float."},
                new Module { name = "Bees", method = Rig.Bees, disableMethod = Rig.EnableRig, toolTip = "Makes your rig teleport to random players, imitating the bees ghost."},
                new Module { name = "Piggyback Gun", aliases = new[] { "Ride Gun" }, method = Rig.PiggybackGun, toolTip = "Teleports you on top of whoever your hand desires repeatedly."},
                new Module { name = "Piggyback All", aliases = new[] { "Ride All" }, enableMethod = Rig.PiggybackAll, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Makes you appear on top of everyone in the room"},
                new Module { name = "Copy Movement Gun", method = Rig.CopyMovementGun, toolTip = "Makes your rig copy the movement of whoever your hand desires."},
                new Module { name = "Shadow Clone Gun", method = Rig.ShadowCloneGun, disableMethod = Rig.DisableShadowCloneGun, toolTip = "Makes your rig mirror whoever your hand desires while standing beside them." },
                new Module { name = "PC Avatar Pose", enableMethod =() => Torso.VRRigLateUpdate += Rig.PCAvatarPose, disableMethod =() => Torso.VRRigLateUpdate -= Rig.PCAvatarPose, toolTip = "Holds your hands out at your sides instead of the default PC pose." },
                new Module { name = "Copy Movement All", enableMethod = Rig.CopyMovementAll, disableMethod =() => { ViewSerialization.OverrideSerialization = null; Rig.followPositions.Clear(); }, toolTip = "Makes your rig copy the movement of every player in the room."},
                new Module { name = "Follow Player Gun", method = Rig.FollowPlayerGun, toolTip = "Flies your rig towards whoever your hand desires."},
                new Module { name = "Follow All Players", enableMethod = Rig.FollowAllPlayers, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Flies your rig towards everyone in the room."},
                new Module { name = "Orbit Player Gun", method = Rig.OrbitPlayerGun, toolTip = "Orbits your rig around whoever your hand desires."},
                new Module { name = "Orbit All Players", enableMethod = Rig.OrbitAllPlayers, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Orbits your rig around everyone in the room."},
                new Module { name = "Jumpscare Gun", method = Rig.JumpscareGun, toolTip = "Makes you jumpscare whoever your hand desires."},
                new Module { name = "Ghost Shapeshift Gun", enableMethod = Rig.PreloadGhostShapeshift, method = Rig.GhostShapeshiftGun, disableMethod = Rig.StopGhostShapeshift, toolTip = "Hold <color=green>grip</color> to ghost your rig and select a player. You will stare at them, press <color=green>B</color> to jumpscare them with static, then copy their identity and position. Letting go of <color=green>grip</color> cancels."},
                new Module { name = "Jumpscare All", enableMethod = Rig.JumpscareAll, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Makes you jumpscare everyone in the room."},
                new Module { name = "Annoy Player Gun", method = Rig.AnnoyPlayerGun, toolTip = "Spazzes your body around whoever your hand desires, with sounds."},
                new Module { name = "Annoy All Players", enableMethod = Rig.AnnoyAllPlayers, method =() => Audio.SoundSpam(337, true), disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Spazzes your body around everyone in the room, with sounds."},
                new Module { name = "Masturbate", method = Rig.JerkOffAnimation, toolTip = "Makes you masturbate."},
                new Module { name = "Intercourse Gun", aliases = new[] { "Sex Gun" }, method = Rig.IntercourseGun, toolTip = "Makes you thrust whoever your hand desires, with sounds."},
                new Module { name = "Intercourse All", aliases = new[] { "Sex All" }, enableMethod = Rig.IntercourseAll, method = Rig.IntercourseNoises, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Makes you thrust everyone in the room, with sounds."},
                new Module { name = "Head Gun", aliases = new[] { "Blowjob Gun" }, method = Rig.HeadGun, toolTip = "Makes you thrust whoever your hand desires, but lower, with sounds."},
                new Module { name = "Head All", aliases = new[] { "Blowjob All" }, enableMethod = Rig.HeadAll, method = Rig.IntercourseNoises, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Makes you thrust everyone in the room, but lower, with sounds."}
            },

            ["Gamemode Mods"] = new[]
            {
                new Module { name = "Exit Gamemode Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},

                new Module { name = "Infection & Tag Mods", method =() => CurrentCategoryName = "Infection & Tag Mods", isTogglable = false, toolTip = "Opens the infection and tag mods. These also work in hunt."},
                new Module { name = "Hunt Mods", method =() => CurrentCategoryName = "Hunt Mods", isTogglable = false, toolTip = "Opens the hunt specific mods."},
                new Module { name = "Guardian Mods", method =() => CurrentCategoryName = "Guardian Mods", isTogglable = false, toolTip = "Opens the guardian specific mods."},
                new Module { name = "Super Infection Mods", method =() => CurrentCategoryName = "Super Infection Mods", isTogglable = false, toolTip = "Opens the super infection mods."},
                new Module { name = "Paintbrawl Mods", method =() => CurrentCategoryName = "Paintbrawl Mods", isTogglable = false, toolTip = "Opens the paintbrawl mods."},
            },

            ["Infection & Tag Mods"] = new[]
            {
                new Module { name = "Exit Infection & Tag Mods", method =() => CurrentCategoryName = "Gamemode Mods", isTogglable = false, toolTip = "Returns you back to the gamemode mods."},

                new Module { name = "Tag Self", method = Tag.TagSelf, disableMethod = Rig.EnableRig, toolTip = "Attempts to tags yourself."},
                new Module { name = "Tag Gun", method = Tag.TagGun, toolTip = "Tags whoever your hand desires."},
                new Module { name = "Tag All", method = Tag.TagAll, disableMethod = Rig.EnableRig, toolTip = "Attempts to tag everyone in the the room."},

                new Module { name = "Snowball Tag", method = Tag.SnowballTagUpdate, enableMethod =() => SnowballTag.enabled = true, disableMethod =() => { SnowballTag.enabled = false; Tag.SnowballTagStop(); }, toolTip = "Tags untagged players when you hit them with a snowball or any other throwable."},
                new Module { name = "Tag Aura", aliases = new[] { "Tag Range" }, method = Tag.TagAura, toolTip = "Moves your hand into nearby players when tagged.", settings = "ctaRange"},
                new Module { name = $"Grip Tag Aura {Bracket("green", "G")}", aliases = new[] { "Grip Tag Range" }, method = Tag.GripTagAura, toolTip = "Moves your hand into nearby players when tagged and when holding <color=green>grip</color>.", settings = "ctaRange"},

                new Module { name = "Tag Aura Gun", method = Tag.TagAuraGun, toolTip = "Gives a player tag aura.", settings = "ctaRange"},
                new Module { name = "Tag Random", method = Tag.TagRandom, isTogglable = false, toolTip = "Tags a random untagged player in the room."},
                new Module { name = "Tag Nearest", method = Tag.TagNearest, isTogglable = false, toolTip = "Tags the nearest untagged player to you."},
                new Module { name = "Tag Farthest", method = Tag.TagFarthest, isTogglable = false, toolTip = "Tags the farthest untagged player from you."},
                new Module { name = "Tag Aura All", method = Tag.TagAuraAll, toolTip = "Gives all players tag aura.", settings = "ctaRange"},

                new Module { name = "Tag Reach", method = Tag.TagReach, disableMethod =() => References.Tagger.maxTagDistance = 2.2f, toolTip = "Makes your hand tag hitbox larger.", settings = "ctrRange"},
                new Module { name = "Velocity Tag Reach", method = Tag.VelocityTagReach, disableMethod =() => References.Tagger.maxTagDistance = 2.2f, toolTip = "Makes your hand tag hitbox larger the faster you swing.", settings = "ctrRange"},

                new Module { name = "Flick Tag Gun", method = Tag.FlickTagGun, toolTip = "Moves your hand to wherever your hand desires in an attempt to tag whoever your hand desires."},

                new Module { name = "Tag Bot", method = Tag.TagBot, disableMethod = Rig.EnableRig, toolTip = "Automatically tags yourself and everyone else on a loop, use <color=green>B</color> to turn it off."},

                new Module { name = "No Tag on Join", method = Tag.NoTagOnJoin, disableMethod = Tag.TagOnJoin, toolTip = "When you join a the room, you won't be tagged when you join."},
                new Module { master = true, name = "Untag Self", method = Tag.UntagSelf, isTogglable = false, toolTip = "Removes you from the list of tagged players."},

                new Module { name = "Anti Tag", method = Tag.AntiTag, disableMethod = Tag.DisableAntiTag, toolTip = "Removes you from the list of tagged players when tagged."},
                new Module { name = "Report Anti Tag", enableMethod = Tag.ReportAntiTag, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Prevents you from getting tagged, and whoever tries to tag you will just get reported."},

                new Module { name = "No Tag Limit", aliases = new[] { "Tagmax" }, method =() => References.Tagger.maxTagDistance = float.MaxValue, disableMethod =() => References.Tagger.maxTagDistance = 1.2f, toolTip = "Removes the distance check when tagging players."},
                new Module { name = "Tag Radius", method = Fun.TagRadius, toolTip = "Changes your tag radius. You can change the radius in Advantage Settings.", settings = "Change Tag Radius"},
                new Module { name = "Tag Lag Detector", method = Tag.TagLagDetector, toolTip = "Detects when the master client is not currently allowing tag requests."},

                new Module { name = "Fake Lag", method = Tag.FakeLag, disableMethod =() => { ViewSerialization.OverrideSerialization = null; RigSerialization.delay = null; LagGhost.Clear(); }, toolTip = "Forces your ping to be high.", settings = "Change Fake Lag Strength"},
                new Module { name = "Lag Range", method = Tag.LagRange, toolTip = "Dynamically changes how much your rig updates depending on how close you are to others."},
                new Module { name = "Blink", method = Tag.Blink, disableMethod = Tag.DisableBlink, toolTip = "Stops your client from sending and receiving player update packets."},
                new Module { name = "Lava Distance Ping", disableMethod =() => Notifications.information.Remove("Lava"), method = Tag.LavaDistancePing, toolTip = "Notifies you of the distance to the nearest tagged player."},

                new Module { name = "Slingshot Helper", method = Paintbrawl.SlingshotHelper, toolTip = "Helps you grab the small paintball on your slingshot."},
                new Module { name = "Slingshot Trigger Bot", method = Paintbrawl.SlingshotTriggerBot, toolTip = "Releases the small paintball on your slingshot when hovering over another player."},

                // Former Master Mods
                new Module { master = true, name = "Infection to Tag", method = Master.InfectionToTag, disableMethod = Master.FixThreshold, toolTip = "Turns the game into tag instead of infection." },
                new Module { master = true, name = "Tag to Infection", method = Master.TagToInfection, disableMethod = Master.FixThreshold, toolTip = "Turns the game into infection instead of tag." },
                new Module { master = true, name = "Untag Gun", method = Master.UntagGun, toolTip = "Untags whoever your hand desires."},
                new Module { master = true, name = "Untag All", method = Master.UntagAll, isTogglable = false, toolTip = "Removes everyone from the list of tagged players."},
                new Module { master = true, name = "Untag Others", method = Master.UntagOthers, isTogglable = false, toolTip = "Untags everyone besides you. Requires master client."},
                new Module { master = true, name = "Untag Aura", method = Master.UntagAura, toolTip = "Untags whoever gets near you when holding <color=green>grip</color>. Requires master client."},
                new Module { master = true, name = "Tag Others", method = Master.TagOthers, isTogglable = false, toolTip = "Tags everyone besides you. Requires master client."},
                new Module { master = true, name = "Tag All Except Gun", method = Master.TagAllExceptGun, toolTip = "Tags everyone besides whoever your hand desires. Requires master client."},
                new Module { master = true, name = "Mat Gun", method = Master.MatGun, toolTip = "Spams tag and untag on whoever your hand desires. Requires master client."},
                new Module { master = true, name = "Mat Aura", method = Master.MatAura, toolTip = "Hold <color=green>grip</color> and spam tag and untag everyone nearby. Requires master client."},
                new Module { master = true, name = "Break Tag", method = Master.UntagAll, toolTip = "Constantly removes everyone from the list of tagged players."},
                new Module { master = true, name = "Spam Tag Self", method = Master.SpamTagSelf, toolTip = "Adds and removes you from the list of tagged players."},
                new Module { master = true, name = "Spam Tag Gun", method = Master.SpamTagGun, toolTip = "Adds and removes you from the list of tagged players."},
                new Module { master = true, name = "Spam Tag All", method = Master.SpamTagAll, toolTip = "Adds and removes everyone from the list of tagged players."},
                new Module { master = true, name = "Rock Self", method = Master.RockSelf, isTogglable = false, toolTip = "Sets yourself to rock."},
                new Module { master = true, name = "Rock Gun", method = Master.RockGun, toolTip = "Sets whoever your hand desires to rock."},
                new Module { master = true, name = "Rock All", method = Master.RockAll, toolTip = "Sets everyone in the room to rock."},
                new Module { master = true, name = "Rock Aura", method = Master.RockAura, toolTip = "Sets players nearby you to rock."},
                new Module { master = true, name = "Rock On Touch", method = Master.RockOnTouch, toolTip = "Sets whoever you touch to rock."},
                new Module { master = true, name = "Tag Lag Gun", method = Master.TagLagGun, toolTip = "Forces tag lag on whoever your hand desires, letting them not be able to tag anyone."},
                new Module { master = true, name = "Give Tag Lag Gun", method = Master.GiveTagLagGun, toolTip = "Makes whoever your hand desires immune to being tagged. Requires master client." },
                new Module { master = true, name = "Tag Lag", displayName = "Tag Lag All", method =() => Master.SetTagCooldown(float.MaxValue), disableMethod =() => Master.SetTagCooldown(5f), toolTip = "Forces tag lag in the everyone in the room, letting no one get tagged."},
            },

            ["Hunt Mods"] = new[]
            {
                new Module { name = "Exit Hunt Mods", method =() => CurrentCategoryName = "Gamemode Mods", isTogglable = false, toolTip = "Returns you back to the gamemode mods."},

                new Module { name = "Hunt Target Overlay", method = Hunt.HuntTargetOverlay, disableMethod = Hunt.DisableHuntTargetOverlay, toolTip = "Shows an overlay of your current hunt target, and who is targeting you."},
                new Module { name = "Get Hunt Target Gun", method = Hunt.GetHuntTargetGun, toolTip = "Gets the hunt target of whoever your hand desires, and whoever is targeting them."},
                new Module { name = "Hunt Target Name Tags", method = Hunt.HuntTargetNameTags, disableMethod = Hunt.DisableHuntTargetNameTags, toolTip = "Shows name tags above the head of your hunt target, and whoever is targeting you."},

                // Former Master Mods
                new Module { master = true, name = "VIM Block Gun", method = Master.VIMBlockGun, toolTip = "Blocks whoever your hand desires if you created the room as a fan club subscriber.", subscription = true },
                new Module { master = true, name = "VIM Block All", method = Master.VIMBlockAll, isTogglable = false, toolTip = "Blocks everyone if you created the room as a fan club subscriber.", subscription = true },
                new Module { master = true, name = "VIM Mute Gun", method = Master.VIMMuteGun, toolTip = "Mutes whoever your hand desires if you created the room as a fan club subscriber.", subscription = true },
                new Module { master = true, name = "VIM Mute All", enableMethod = Master.VIMMuteAll, disableMethod = Master.VIMUnmuteAll, toolTip = "Mutes everyone if you created the room as a fan club subscriber.", subscription = true },
                
            },

            ["Guardian Mods"] = new[]
            {
                new Module { name = "Exit Guardian Mods", method =() => CurrentCategoryName = "Gamemode Mods", isTogglable = false, toolTip = "Returns you back to the gamemode mods."},

                new Module { name = "Always Guardian", method = Overpowered.AlwaysGuardian, disableMethod = Rig.EnableRig, toolTip = "Makes you always the guardian."},
                new Module { master = true, name = "Guardian Spam", enableMethod = Master.EnableGuardianSpam, disableMethod = Master.DisableGuardianSpam, toolTip = "Repeatedly makes random players the guardian for a moment. Requires master client." },
                new Module { name = "Guardian Protector", method = Overpowered.GuardianProtector, toolTip = "Pushes people away from the guardian moon if they try to approach it."},

                new Module { name = "Guardian Grab Gun", method = Overpowered.GuardianGrabGun, toolTip = "Grabs whoever your hand desires if you're the guardian."},
                new Module { name = $"Guardian Grab All {Bracket("green", "G")}", method = Overpowered.GuardianGrabAll, toolTip = "Grabs everyone in the room if you're the guardian."},

                new Module { name = "Guardian Release Gun", method = Overpowered.GuardianReleaseGun, toolTip = "Releases whoever your hand desires if you're the guardian."},
                new Module { name = $"Guardian Release All {Bracket("green", "T")}", method = Overpowered.GuardianReleaseAll, toolTip = "Releases everyone in the room if you're the guardian."},

                new Module { name = "Guardian Fling Gun", method = Overpowered.GuardianFlingGun, toolTip = "Flings whoever your hand desires."},
                new Module { name = $"Guardian Fling All {Bracket("green", "T")}", method = Overpowered.GuardianFlingAll, toolTip = "Flings everyone in the room."},

                new Module { name = "Guardian Bring Gun", method = Overpowered.GuardianBringGun, toolTip = "Brings whoever your hand desires towards you."},
                new Module { name = $"Guardian Bring All {Bracket("green", "T")}", method = Overpowered.GuardianBringAll, toolTip = "Brings everyone in the room towards you."},

                new Module { name = "Guardian Bring All Gun", method = Overpowered.GuardianBringAllGun, toolTip = "Brings everyone in the room towards wherever your hand desires."},

                new Module { name = "Guardian Bring Away Gun", method = Overpowered.GuardianBringAwayGun, toolTip = "Brings whoever your hand desires towards you."},
                new Module { name = $"Guardian Bring Away All {Bracket("green", "T")}", method = Overpowered.GuardianBringAwayAll, toolTip = "Brings everyone in the room towards you."},

                new Module { name = "Bring Away All Gun", method = Overpowered.GuardianBringAwayAllGun, toolTip = "Brings everyone in the room towards wherever your hand desires."},

                new Module { name = "Guardian Anti Stump", method = Overpowered.GuardianAntiStump, toolTip = "Anyone who gets too close to the stump entrance will be launched away."},

                new Module { name = $"Guardian Orbit All {Bracket("green", "T")}", method = Overpowered.GuardianOrbitAll, toolTip = "Orbits everyone in the room around you."},

                new Module { name = "Guardian Punch Mod", method = Overpowered.GuardianPunchMod, toolTip = "Flings people when you punch them."},
                new Module { name = "Guardian Boxing", method = Overpowered.GuardianBoxing, toolTip = "Lets everyone in the room punch eachother."},

                new Module { name = "Guardian Give Fly Gun", method = Overpowered.GuardianGiveFlyGun, toolTip = "Gives whoever you want fly when they hold their right thumb down."},
                new Module { name = "Guardian Give Fly All", method = Overpowered.GuardianGiveFlyAll, toolTip = "Gives everyone in the room fly when they hold their right thumb down."},

                new Module { name = "Guardian Spaz Player Gun", method = Overpowered.GuardianSpazPlayerGun, toolTip = "Spazzes out whoever your hand desires."},
                new Module { name = $"Guardian Spaz All Players {Bracket("green", "T")}", method = Overpowered.GuardianSpazAllPlayers, toolTip = "Spazzes out everyone in the room."},

                new Module { name = $"Guardian Effect Spam Hands {Bracket("green", "G")}", method = Overpowered.GuardianEffectSpamHands, toolTip = "Spawns effects when holding <color=green>grip</color>."},
                new Module { name = "Effect Spam Gun", method = Overpowered.GuardianEffectSpamGun, displayName = "Guardian Effect Spam Gun", toolTip = "Spawns effects wherever your hand desires."},

                new Module { name = "Guardian Freeze Gun", method = Overpowered.GuardianPhysicalFreezeGun, toolTip = "Freezes whoever your hand desires." },
                new Module { name = $"Guardian Freeze All {Bracket("green", "T")}", method = Overpowered.GuardianPhysicalFreezeAll, toolTip = "Freezes everyone in the room when holding <color=green>trigger</color>." },

                new Module { master = true, name = "Guardian Self", method = Master.GuardianSelf, isTogglable = false, toolTip = "Makes you red."},
                new Module { master = true, name = "Guardian Gun", method = Master.GuardianGun, toolTip = "Makes whoever your hand desires the guardian."},
                new Module { master = true, name = "Guardian All", method = Master.GuardianAll, isTogglable = false, toolTip = "Makes everyone in the room the guardian."},
                new Module { master = true, name = "Unguardian Self", method = Master.UnguardianSelf, isTogglable = false, toolTip = "Removes you from the guardian position."},
                new Module { master = true, name = "Unguardian Gun", method = Master.UnguardianGun, toolTip = "Removes whoever your hand desires from the guardian position."},
                new Module { master = true, name = "Unguardian All", method = Master.UnguardianAll, isTogglable = false, toolTip = "Removes everyone in the room from the guardian position."},
                new Module { master = true, name = "Guardian Spaz", method = Master.GuardianSpaz, toolTip = "Spams the guardian position for everyone in the room."}
            },

            ["Super Infection Mods"] = new[]
            {
                new Module { name = "Exit Super Infection Mods", method =() => CurrentCategoryName = "Gamemode Mods", isTogglable = false, toolTip = "Returns you back to the gamemode mods."},

                new Module { name = "Infinite Jet Fuel", method =() => WristJetFuel.enabled = true, disableMethod =() => WristJetFuel.enabled = false, toolTip = "Gives the jet gadgets in Super Infection infinite fuel."},
                new Module { name = "Infinite Platforms", method =() => PlatformDeployer.enabled = true, disableMethod =() => PlatformDeployer.enabled = false, toolTip = "Gives the platform spawner gadgets in Super Infection infinite platforms."},
                new Module { name = "Infinite Resources", method = SIGadgets.InfiniteResources, toolTip = "Gives you infinite resources in the Super Infection gamemode."},
                new Module { name = "Complete All Quests", method = SIGadgets.CompleteAllQuests, isTogglable = false, toolTip = "Completes every quest in the Super Infection gamemode."},
                new Module { name = "Claim All Terminals", method = SIGadgets.ClaimAllTerminals, isTogglable = false, toolTip = "Claims every terminal in the Super Infection gamemode."},
                new Module { name = "Unlock All Gadgets", method = SIGadgets.UnlockAllGadgets, toolTip = "Unlocks every gadget in the Super Infection gamemode."},
                new Module { name = "No Blaster Cooldown", method =() => ChargeBlasterCooldown.enabled = true, disableMethod =() => ChargeBlasterCooldown.enabled = false, toolTip = "Removes the cooldown on the blaster."},
                new Module { name = "Blaster Aimbot", enableMethod =() => ChargeBlasterFire.enabled = true, method = SIGadgets.DebugBlasterAimbot, disableMethod =() => ChargeBlasterFire.enabled = false, toolTip = "Automatically aims the blaster towards players."},
                new Module { name = $"Blaster Laser Spam {Bracket("green", "G")}", method = SIGadgets.BlasterLaserSpam, toolTip = "Spams lasers out of your hand when holding <color=green>grip</color>."},
                new Module { name = "Blaster Float Gun", method =() => SIGadgets.BlasterFlingGun(Vector3.up), toolTip = "Uses the blasters to fling whoever your hand desires vertically."},
                new Module { name = "Blaster Float All", method =() => SIGadgets.BlasterFlingAll(Vector3.up), disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Uses the blasters to fling everyone in the room vertically."},
                new Module { name = "Blaster Control Gun", method = SIGadgets.BlasterControlGun, toolTip = "Uses the blasters to control whoever your hand desires."},
                new Module { name = "Blaster Fling Gun", method =() => SIGadgets.BlasterFlingGun(RandomVector3()), toolTip = "Uses the blasters to fling whoever your hand desires."},
                new Module { name = "Blaster Fling All", method =() => SIGadgets.BlasterFlingAll(RandomVector3()), disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Uses the blasters to fling everyone in the room."},
                new Module { name = "Blaster Fling Towards Gun", displayName = "Blaster Bring Gun", aliases = new[] { "Blaster Fling Towards Gun" }, method = SIGadgets.BlasterFlingTowardsGun, toolTip = "Uses the blasters to fling whoever your hand desires towards you."},
                new Module { name = "Blaster Fling Towards All", displayName = "Blaster Bring All", aliases = new[] { "Blaster Fling Towards All" }, method = SIGadgets.BlasterFlingTowardsAll, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Uses the blasters to fling everyone in the room towards you."},
                new Module { name = "Blaster Fling Away Gun", displayName = "Blaster Push Gun", aliases = new[] { "Blaster Fling Towards Gun" }, method = SIGadgets.BlasterFlingAwayGun, toolTip = "Uses the blasters to fling whoever your hand desires away from you."},
                new Module { name = "Blaster Fling Away All", displayName = "Blaster Push All", aliases = new[] { "Blaster Fling Towards All" }, method = SIGadgets.BlasterFlingAwayAll, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Uses the blasters to fling everyone in the room away from you."},
                new Module { name = "Blaster Kick Gun", method = SIGadgets.BlasterKickGun, toolTip = "Kicks whoever your hand desires using the blasters." },
                new Module { name = $"Blaster Kick All {Bracket("green", "T")}", method = SIGadgets.BlasterKickAll, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Kicks everyone in the room when holding <color=green>trigger</color> using the blasters." },
                new Module { name = "Blaster Crash Gun", method = SIGadgets.BlasterCrashGun, toolTip = "Crashes whoever your hand desires using the blasters." },
                new Module { name = $"Blaster Crash All {Bracket("green", "T")}", method = SIGadgets.BlasterCrashAll, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Crashes everyone in the room when holding <color=green>trigger</color> using the blasters." },
                new Module { name = "Entity Mods", method =() => CurrentCategoryName = "Entity Mods", isTogglable = false, toolTip = "Opens the entity mods."},

                new Module { name = "Infinite Thruster Fuel", enableMethod =() => iiMenu.Patches.GadgetPatches.infiniteThrusterFuel = true, disableMethod =() => iiMenu.Patches.GadgetPatches.infiniteThrusterFuel = false, toolTip = "Never runs out of fuel for the thrusters."},
                ButtonHelper.Create("Change Thrusters Speed", () => new[] { "Normal", "Fast", "Super Fast", "Slow" }, 0, v => iiMenu.Patches.GadgetPatches.thrusterSpeedMode = v, "Changes how fast the thrusters send you when used."),
                new Module { name = "Disable Yo-Yo Cooldown", enableMethod =() => iiMenu.Patches.GadgetPatches.noYoyoCooldown = true, disableMethod =() => iiMenu.Patches.GadgetPatches.noYoyoCooldown = false, toolTip = "Lets you use the Yo-Yo without having a cooldown."},
                ButtonHelper.Create("Change Yo-Yo Strength", () => new[] { "Normal", "Strong", "Super Strong" }, 0, v => iiMenu.Patches.GadgetPatches.yoyoStrengthMode = v, "Changes how far the Yo-Yo launches you when used."),
                ButtonHelper.Create("Change Yo-Yo Distance", () => new[] { "Normal", "Far", "Super Far" }, 0, v => iiMenu.Patches.GadgetPatches.yoyoDistanceMode = v, "Changes how hard the Yo-Yo gets thrown when used."),
                ButtonHelper.Create("Change Stilt Length", () => new[] { "Normal", "Long", "Super Long", "Max" }, 0, v => iiMenu.Patches.GadgetPatches.stiltLengthMode = v, "Changes how far the stilts extend."),
                new Module { name = "Fast Stilt Extension", enableMethod =() => iiMenu.Patches.GadgetPatches.fastStiltExtension = true, disableMethod =() => iiMenu.Patches.GadgetPatches.fastStiltExtension = false, toolTip = "Makes the extendo stilts extend faster."},
                new Module { name = "Fast Motorized Stilt", enableMethod =() => iiMenu.Patches.GadgetPatches.fastMotorizedStilt = true, disableMethod =() => iiMenu.Patches.GadgetPatches.fastMotorizedStilt = false, toolTip = "Makes the motorized stilt spin a lot faster."},
                new Module { name = "Anti Blaster Knockback", enableMethod =() => iiMenu.Patches.GadgetPatches.antiBlasterKnockback = true, disableMethod =() => iiMenu.Patches.GadgetPatches.antiBlasterKnockback = false, toolTip = "Stops anyone from flinging you around with the blaster."},
                new Module { name = "Infinite Tentacle Fuel", enableMethod =() => iiMenu.Patches.GadgetPatches.infiniteTentacleFuel = true, disableMethod =() => iiMenu.Patches.GadgetPatches.infiniteTentacleFuel = false, toolTip = "Never runs out of fuel for the tentacles."},
                ButtonHelper.Create("Change Tentacle Length", () => new[] { "Normal", "Long", "Super Long", "Very Long", "Max" }, 0, v => iiMenu.Patches.GadgetPatches.tentacleLengthMode = v, "Changes how far the tentacles go."),
                ButtonHelper.Create("Change Tentacle Speed", () => new[] { "Normal", "Fast", "Super Fast" }, 0, v => iiMenu.Patches.GadgetPatches.tentacleSpeedMode = v, "Changes how fast you move with the tentacles."),
                new Module { name = "Infinite Zipline Uses", enableMethod =() => iiMenu.Patches.GadgetPatches.infiniteZiplineUses = true, disableMethod =() => iiMenu.Patches.GadgetPatches.infiniteZiplineUses = false, toolTip = "Gives you infinite uses on the zipline gadget."},
                new Module { name = "Fast Zipline", enableMethod =() => iiMenu.Patches.GadgetPatches.fastZipline = true, disableMethod =() => iiMenu.Patches.GadgetPatches.fastZipline = false, toolTip = "Makes the zipline gadget a lot faster."},
                new Module { name = "Infinite AirGrab Uses", enableMethod =() => iiMenu.Patches.GadgetPatches.infiniteAirGrabUses = true, disableMethod =() => iiMenu.Patches.GadgetPatches.infiniteAirGrabUses = false, toolTip = "Gives you infinite uses on the AirGrab gadget."},
                new Module { name = "No AirGrab Decay", enableMethod =() => iiMenu.Patches.GadgetPatches.noAirGrabDecay = true, disableMethod =() => iiMenu.Patches.GadgetPatches.noAirGrabDecay = false, toolTip = "Gives you unlimited time to be in the air with AirGrab."},
                new Module { name = "Infinite AirJuke Uses", enableMethod =() => iiMenu.Patches.GadgetPatches.infiniteAirJukeUses = true, disableMethod =() => iiMenu.Patches.GadgetPatches.infiniteAirJukeUses = false, toolTip = "Gives you infinite uses on the AirJuke gadget."},
                new Module { name = "Stronger AirJuke", enableMethod =() => iiMenu.Patches.GadgetPatches.strongerAirJuke = true, disableMethod =() => iiMenu.Patches.GadgetPatches.strongerAirJuke = false, toolTip = "Makes the AirJuke gadget a lot stronger."},

                new Module { master = true, name = "Break SuperGameMode", method = SIGadgets.BreakSuperGameMode, isTogglable = false, toolTip = "Makes the terminals unusable, items wont spawn, and cant claim resources. Requires master client."},
                new Module { name = "Disable Map Barriers", method = SIGadgets.DisableMapBarriers, isTogglable = false, toolTip = "Removes the map barriers in super infection."},
                new Module { name = "Complete Bonus Points", method = SIGadgets.CompleteBonusPoints, isTogglable = false, toolTip = "Instantly completes your bonus points progress."},

                new Module { name = "Ghost Reactor Break Audio Gun", method = SIGadgets.BreakAudioGun, toolTip = "Breaks whoever your hand desires's audio in ghost reactor."},
                new Module { name = "Ghost Reactor Break Audio All", method = SIGadgets.BreakAudioAll, isTogglable = false, toolTip = "Breaks everyones audio in ghost reactor."},
                new Module { name = "Ghost Reactor Instant Crash Gun", method = SIGadgets.InstantCrashGun, toolTip = "Practically instantly crashes whoever your hand desires in ghost reactor."},
                new Module { name = "Ghost Reactor Instant Crash All", method = SIGadgets.InstantCrashAll, isTogglable = false, toolTip = "Practically instantly crashes everyone in ghost reactor."},
                new Module { name = "Item Insta Sphere Gun", method = SIGadgets.ItemInstaSphereGun, isTogglable = false, toolTip = "Shoot and instantly spawn a sphere of 102 selected items."},
                new Module { name = "Item Ellipsoid Gun", method = SIGadgets.ItemEllipsoidGun, isTogglable = false, toolTip = "Shoot and make circles along each axis with selected items."},
                new Module { name = "Destroy Gadget Gun", method = SIGadgets.DestroyGadgetGun, toolTip = "Destroys any gadget which your hand desires."},

                // Former Master Mods
                new Module { master = true, name = "Super Infection Crash Gun", method = Master.SuperInfectionCrashGun, toolTip = "Crashes whoever your hand desires in the Super Infection gamemode."},
                new Module { master = true, name = "Super Infection Crash All", method = Master.SuperInfectionCrashAll, toolTip = "Crashes everyone in the Super Infection gamemode."},
                new Module { master = true, name = "Super Infection Break Audio Gun", method = Master.SuperInfectionBreakAudioGun, toolTip = "Breaks the audio of whoever your hand desires in the Super Infection gamemode."},
                new Module { master = true, name = "Super Infection Break Audio All", method = Master.SuperInfectionBreakAudioAll, toolTip = "Breaks the audio of everyone in the Super Infection gamemode."},
                new Module { master = true, name = "Entity Crash Gun", method = SIGadgets.ActiveEntityCrashGun, toolTip = "Crashes whoever your hand desires using the global active entity manager."},
                new Module { master = true, name = "Entity Crash All", method = SIGadgets.ActiveEntityCrashAll, isTogglable = false, toolTip = "Crashes everyone using the global active entity manager."},
                new Module { master = true, name = "Entity Break Audio Gun", method = SIGadgets.ActiveEntityBreakAudioGun, toolTip = "Breaks the audio of whoever your hand desires using the global active entity manager."},
                new Module { master = true, name = "Entity Break Audio All", method = SIGadgets.ActiveEntityBreakAudioAll, isTogglable = false, toolTip = "Breaks everyone's audio using the global active entity manager."},
            },

            ["Paintbrawl Mods"] = new[]
            {
                new Module { name = "Exit Paintbrawl Mods", method =() => CurrentCategoryName = "Gamemode Mods", isTogglable = false, toolTip = "Returns you back to the gamemode mods."},

                new Module { name = "Paintbrawl Aimbot", displayName = "Slingshot Aimbot", enableMethod =() => SlingshotLaunch.enabled = true, method = Paintbrawl.DebugSlingshotAimbot, disableMethod =() => SlingshotLaunch.enabled = false, toolTip = "Redirects your slingshot to the closest nearby players."},
                new Module { name = "Paintbrawl Kill Self", method = Paintbrawl.PaintbrawlKillSelf, toolTip = "Kills yourself in paintbrawl." },
                new Module { master = true, name = "Paintbrawl Kill Gun", method = Paintbrawl.PaintbrawlKillGun, toolTip = "Kills whoever your hand desires in paintbrawl." },
                new Module { master = true, name = "Paintbrawl Kill All", method = Paintbrawl.PaintbrawlKillAll, toolTip = "Kills everyone in the room in paintbrawl." },

                new Module { name = "Paintbrawl Team Battle", method = Paintbrawl.TeamBattle, isTogglable = false, toolTip = "Forces teams on and starts a team battle of paintbrawl." },
                new Module { master = true, name = "Paintbrawl Undo Team Battle", method = Paintbrawl.UndoTeamBattle, isTogglable = false, toolTip = "Turns off team battle and resets the game of paintbrawl." },
                new Module { name = "Paintbrawl Randomize Teams", method = Paintbrawl.RandomizeTeams, isTogglable = false, toolTip = "Randomizes everyone onto red and blue teams." },
                new Module { name = "Set Blue Team Self", method = Paintbrawl.SetBlueTeamSelf, isTogglable = false, toolTip = "Puts yourself on the blue team." },
                new Module { name = "Set Blue Team Gun", method = Paintbrawl.SetBlueTeamGun, toolTip = "Puts whoever your hand desires on the blue team." },
                new Module { name = "Set Blue Team All", method = Paintbrawl.SetBlueTeamAll, isTogglable = false, toolTip = "Puts everyone on the blue team." },
                new Module { name = "Set Orange Team Self", method = Paintbrawl.SetOrangeTeamSelf, isTogglable = false, toolTip = "Puts yourself on the orange team." },
                new Module { name = "Set Orange Team Gun", method = Paintbrawl.SetOrangeTeamGun, toolTip = "Puts whoever your hand desires on the orange team." },
                new Module { name = "Set Orange Team All", method = Paintbrawl.SetOrangeTeamAll, isTogglable = false, toolTip = "Puts everyone on the orange team." },
                new Module { name = "Set No Team Self", method = Paintbrawl.SetNoTeamSelf, isTogglable = false, toolTip = "Takes yourself off of any team." },
                new Module { name = "Set No Team Gun", method = Paintbrawl.SetNoTeamGun, toolTip = "Takes whoever your hand desires off of any team." },
                new Module { master = true, name = "Set No Team All", method = Paintbrawl.SetNoTeamAll, isTogglable = false, toolTip = "Takes everyone off of any team." },
                new Module { name = "Stun Self", method = Paintbrawl.SetStunnedSelf, isTogglable = false, toolTip = "Stuns yourself in paintbrawl." },
                new Module { name = "Stun Gun", method = Paintbrawl.SetStunGun, isTogglable = false, toolTip = "Stuns whoever your hand desires in paintbrawl." },
                new Module { name = "Stun All", method = Paintbrawl.SetStunnedAll, isTogglable = false, toolTip = "Stuns everyone in paintbrawl." },
                new Module { name = "Unstun All", method = Paintbrawl.UnstunAll, isTogglable = false, toolTip = "Unstuns everyone in paintbrawl." },

                // Former Master Mods
                new Module { master = true, name = "Paintbrawl Start Game", method = Master.PaintbrawlStartGame, isTogglable = false, toolTip = "Starts a game of paintbrawl." },
                new Module { master = true, name = "Paintbrawl End Game", method = Master.PaintbrawlEndGame, isTogglable = false, toolTip = "Ends the current game of paintbrawl." },
                new Module { master = true, name = "Paintbrawl Restart Game", method = Master.PaintbrawlRestartGame, isTogglable = false, toolTip = "Restarts the current game of paintbrawl." },
                new Module { master = true, name = "Paintbrawl Restart Spam", method = Master.PaintbrawlRestartGame, toolTip = "Spam starts and ends games of paintbrawl." },
                new Module { master = true, name = "Paintbrawl Balloon Spam Self", method = Master.PaintbrawlBalloonSpamSelf, toolTip = "Spam pops and unpops your balloons in paintbrawl." },
                new Module { master = true, name = "Paintbrawl Balloon Spam Gun", method = Master.PaintbrawlBalloonSpamGun, toolTip = "Spam pops and unpops whoever your hand desires' balloons in paintbrawl." },
                new Module { master = true, name = "Paintbrawl Balloon Spam All", method = Master.PaintbrawlBalloonSpam, toolTip = "Spam pops and unpops everyone's balloons in paintbrawl." },
                new Module { master = true, name = "Paintbrawl Revive Self", method = Master.PaintbrawlReviveSelf, isTogglable = false, toolTip = "Revives yourself in paintbrawl." },
                new Module { master = true, name = "Paintbrawl Revive Gun", method = Master.PaintbrawlReviveGun, toolTip = "Revives whoever your hand desires in paintbrawl." },
                new Module { master = true, name = "Paintbrawl Revive All", method = Master.PaintbrawlReviveAll, isTogglable = false, toolTip = "Revives everyone in paintbrawl." },
                new Module { master = true, name = "Paintbrawl No Delay", method = Master.PaintbrawlNoDelay, disableMethod = Master.DisablePaintbrawlNoDelay, toolTip = "Revives everyone in paintbrawl." },
                new Module { master = true, name = "Paintbrawl God Mode", method = Master.PaintbrawlGodMode, toolTip = "Gives you god mode in paintbrawl." },
                new Module { master = true, name = "Paintbrawl God Mode Gun", method = Master.PaintbrawlGodModeGun, toolTip = "Gives whoever your hand desires god mode in paintbrawl." },
                new Module { master = true, name = "Paintbrawl God Mode All", method = Master.PaintbrawlGodModeAll, isTogglable = false, toolTip = "Gives everyone god mode in paintbrawl." },
                new Module { master = true, name = "Paintbrawl No God Mode Gun", method = Paintbrawl.UnGodModeGun, toolTip = "Undoes god mode for whoever your hand desires in paintbrawl."},
                new Module { master = true, name = "Paintbrawl No All", method = Paintbrawl.UnGodModeAll, isTogglable = false, toolTip = "Undoes god mode for everyone in paintbrawl."},
                new Module { master = true, name = "Paintbrawl No Self", method = Paintbrawl.UnGodModeSelf, isTogglable = false, toolTip = "Undoes god mode for yourself in paintbrawl."}
            },

            ["Visual Mods"] = new[]
            {
                new Module { name = "Exit Visual Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},

                new Module { name = "Morning Time", method =() => ManagerRegistry.BetterDayNightManager.SetTimeOfDay(1), toolTip = "Sets your time of day to morning."},
                new Module { name = "Day Time", method =() => ManagerRegistry.BetterDayNightManager.SetTimeOfDay(3), toolTip = "Sets your time of day to daytime."},
                new Module { name = "Noon Time", method =() => ManagerRegistry.BetterDayNightManager.SetTimeOfDay(4), toolTip = "Sets your time of day to noon."},
                new Module { name = "Evening Time", method =() => ManagerRegistry.BetterDayNightManager.SetTimeOfDay(7), toolTip = "Sets your time of day to evening."},
                new Module { name = "Night Time", method =() => ManagerRegistry.BetterDayNightManager.SetTimeOfDay(0), toolTip = "Sets your time of day to night."},
                new Module { name = "Fullbright", method =() => Visual.SetFullbrightStatus(true), disableMethod =() => Visual.SetFullbrightStatus(false), toolTip = "Lights up every map by removing its shadows and darkness."},
                new Module { name = "Time Freeze", method = Visual.TimeFreeze, disableMethod = Visual.DisableTimeFreeze, toolTip = "Allows you to Freeze Time which turns your screen gray and freezes all rigs when you click <color=green>right trigger</color>.", settings = "timeFreezeHand"},
                new Module { name = "Shaders", settings = "Exclude Menu From Shaders", aliases = new[] { "Lighting", "Gorilla Lighting" }, enableMethod = Visual.EnableShaders, disableMethod = Visual.DisableShaders, toolTip = "Adds ambient occlusion, sun shadows, light shafts, fog, bloom, water reflections, custom rain, custom skies, depth of field and color grading, client sided. Change them in Visual Settings."},
                new Module { name = "Realistic Textures", aliases = new[] { "HD Textures", "Texture Pack" }, settings = "Change Realistic Texture Quality", enableMethod = Visual.EnableRealisticTextures, disableMethod = Visual.DisableRealisticTextures, toolTip = "Redraws the map's textures with real looking rock, wood, metal, grass and more, with bumps, shine and shading, client sided. They load in over a few seconds. Change them in Visual Settings."},
                new Module { name = "Wet World", enableMethod = Visual.EnableWetWorld, disableMethod = Visual.DisableWetWorld, toolTip = "Makes floors wet and mirror-like with live reflections and adds a light haze over the map, client sided."},
                new Module { name = "Realistic Fur", enableMethod = RealisticFur.Enable, disableMethod = RealisticFur.Disable, excludeFromSave = true, toolTip = "Adds layered fur to gorillas while keeping lava, paintbrawl, rock and hunt skins visible. Client sided."},
                new Module { name = "Rig Glow", enableMethod = Visual.EnableRigGlow, disableMethod = Visual.DisableRigGlow, toolTip = "Makes every rig glow its own color with a bloom halo and soft colored light on nearby surfaces, client sided."},
                new Module { name = "OG Textures", enableMethod = Visual.EnableOGTextures, disableMethod = Visual.DisableOGTextures, toolTip = "Makes the map and every rig look like old Gorilla Tag with small crisp textures, flat fur and a matte surface, client sided."},

                new Module { name = "Legs", enableMethod = Legs.Enable, method = Legs.Update, disableMethod = Legs.Disable, toolTip = "Gives everyone legs by dropping their arms down to their sides. Based on GorillaLegs by PurpleMoonieee-Real."},
                new Module { name = "Wide Monkes", postMethod = Visual.MonkeScales, disableMethod = Visual.DisableMonkeScales, toolTip = "Makes every rig in the room wide, client sided."},
                new Module { name = "Tall Monkes", postMethod = Visual.MonkeScales, disableMethod = Visual.DisableMonkeScales, toolTip = "Makes every rig in the room tall, client sided."},
                new Module { name = "Short Monkes", postMethod = Visual.MonkeScales, disableMethod = Visual.DisableMonkeScales, toolTip = "Makes every rig in the room short, client sided."},
                new Module { name = "Thin Monkes", postMethod = Visual.MonkeScales, disableMethod = Visual.DisableMonkeScales, toolTip = "Makes every rig in the room thin, client sided."},
                new Module { name = "Long Monkes", postMethod = Visual.MonkeScales, disableMethod = Visual.DisableMonkeScales, toolTip = "Makes every rig in the room long, client sided."},
                new Module { name = "Flat Monkes", postMethod = Visual.MonkeScales, disableMethod = Visual.DisableMonkeScales, toolTip = "Flattens every rig in the room, client sided."},
                new Module { name = "2D Monkes", postMethod = Visual.MonkeScales, disableMethod = Visual.DisableMonkeScales, toolTip = "Turns every rig in the room 2D, client sided."},
                new Module { name = "Personal Space", aliases = new[] { "Get Out Of My Personal Space", "Hide Nearby Players" }, method = () => Visual.GOOMPS(), disableMethod = () => Visual.DisableGOOMPS(), toolTip = "Hides players that get too close to you. Credits to BzzzThe18th for the original mod. And .kingofcode1 for this mod"},
                new Module { name = "Remove Blindfold", method = Visual.RemoveBlindfold, toolTip = "Disables the blindfold in the prop hunt map."},

                new Module { name = "Core ESP", method = Visual.CoreESP, toolTip = "Puts dots on your screen at where all of the cores in the ghost reactor map are."},
                new Module { name = "Critter ESP", method = Visual.CritterESP, toolTip = "Puts dots on your screen at where all of the critters in the critter map are."},
                new Module { name = "Creature ESP", method = Visual.CreatureESP, toolTip = "Puts dots on your screen at where all of the creatures, critters, and balls are in forest and caves."},
                new Module { name = "Enemy ESP", method = Visual.EnemyESP, toolTip = "Puts dots on your screen at where all of the cores in the ghost reactor map are."},
                new Module { name = "Crystal Ball Vision", method = Visual.CrystalBallVision, disableMethod = Visual.DisableCrystalBallVision, toolTip = "Allows you to see objects that are normally only visible through the crystal ball."},
                new Module { name = "Resource ESP", method = Visual.ResourceESP, toolTip = "Puts dots on your screen at where all of the resources are in the Super Infection gamemode."},
                new Module { name = "Lucy ESP", method = Visual.LucyESP, toolTip = "Puts a dot on your screen at where Lucy is, even when she's hiding underground.", legal = true},
                new Module { name = "Lucy Overlay", method = Visual.LucyOverlay, disableMethod = Visual.DisableLucyOverlay, toolTip = "Displays Lucy's current state, speed, and target on your screen.", legal = true},

                new Module { name = "Enable Snow", aliases = new[] { "Winter" }, enableMethod =() => Visual.ToggleSnow(true), disableMethod =() => Visual.ToggleSnow(false), toolTip = "Forcibly enables the snow."},
                new Module { name = "Rainy Weather", aliases = new[] { "Enable Rain" }, method =() => Visual.WeatherChange(true), disableMethod = Visual.ResetWeather, toolTip = "Forces the weather to rain."},
                new Module { name = "Clear Weather", aliases = new[] { "Disable Rain" }, method =() => Visual.WeatherChange(false), disableMethod = Visual.ResetWeather, toolTip = "Forces the weather to sunny skies all day."},
                new Module { name = "Disable Fog", method = Visual.DisableFog, disableMethod = Visual.ResetFog, toolTip = "Disables the fog."},
                new Module { name = "Enable Fog", method = Visual.EnableFog, disableMethod = Visual.ResetFog, toolTip = "Enables the fog."},

                new Module { name = "Disable Ambience", enableMethod = Visual.DisableAmbience, disableMethod = Visual.EnableAmbience, toolTip = "Disables all ambient effects.", legal = true},

                new Module { name = "Custom Skybox Color", aliases = new[] { "Custom Sky Color" }, enableMethod = Visual.DoCustomSkyboxColor, method = Visual.CustomSkyboxColor, disableMethod = Visual.UnCustomSkyboxColor, toolTip = "Changes the skybox color to match the menu.", legal = true},
                new Module { name = "Draw Gun", method = Visual.DrawGun, disableMethod = Visual.DisableDrawGun, toolTip = "Lets you draw on whatever your hand desires.", legal = true},
                new Module { name = "Gamesense Ring", aliases = new[] { "Fortnite Ring" }, enableMethod =() => HandTaps.OnHandTap += Visual.OnHandTapGamesenseRing, method = Visual.GamesenseRing, disableMethod = Visual.DisableGamesenseRing, toolTip = "Shows the direction of where people walk around you." },

                new Module { name = "Velocity Label", method = Visual.VelocityLabel, toolTip = "Puts text on your right hand, showing your velocity.", legal = true},
                new Module { name = "Nearby Label", method = Visual.NearbyTaggerLabel, toolTip = "Puts text on your left hand, showing you the distance of the nearest tagger."},
                new Module { name = "Last Label", method = Visual.LastLabel, toolTip = "Puts text on your left hand, showing you how many untagged people are left.", legal = true},
                new Module { name = "Time Label", method = Visual.TimeLabel, toolTip = "Puts text on your right hand, showing how long you've been playing for without getting tagged.", legal = true},

                new Module { name = "FPS Overlay", method =() => Notifications.information["FPS"] = lastDeltaTime.ToString(), disableMethod =() => Notifications.information.Remove("FPS"), toolTip = "Displays your FPS on your screen.", legal = true},
                new Module { name = "Ping Overlay", method = Visual.PingOverlay, disableMethod =() => Notifications.information.Remove("Ping"), toolTip = "Displays the server's ping on your screen.", legal = true},
                new Module { name = "Time Overlay", method =() => Notifications.information["Time"] = DateTime.Now.ToString("hh:mm tt"), disableMethod =() => Notifications.information.Remove("Time"), toolTip = "Displays your current time on your screen.", legal = true},
                new Module { name = "Playtime Overlay", method =() => { Notifications.information["Playtime"] = Visual.OverallPlaytime; Visual.UpdatePlaytime(); }, disableMethod =() => Notifications.information.Remove("Playtime"), toolTip = "Displays your play time from when the mod was enabled on your screen.", legal = true},
                new Module { name = "Room Information Overlay", displayName = "Important Room Info Overlay", method =() => { if (Networking.InRoom) { Notifications.information["Room Code"] = PhotonNetwork.CurrentRoom.Name; Notifications.information["Players"] = PhotonNetwork.CurrentRoom.PlayerCount.ToString(); } else { Notifications.information.Remove("Room Code"); Notifications.information.Remove("Players"); } }, disableMethod =() => { Notifications.information.Remove("Room Code"); Notifications.information.Remove("Players"); }, toolTip = "Displays basic information about the room on your screen.", legal = true},
                new Module { name = "Extra Room Info Overlay", method =() => Visual.ExtraRoomInfo(), disableMethod =() => Visual.ExtraRoomInfo(false), toolTip = "Displays extra information about the room on your screen."},
                new Module { name = "Networking Overlay", method =() => { Notifications.information["Ping"] = PhotonNetwork.GetPing().ToString(); Notifications.information["Region"] = ManagerRegistry.NetworkSystem.regionNames[ManagerRegistry.NetworkSystem.currentRegionIndex].ToUpper(); }, disableMethod =() => { Notifications.information.Remove("Ping"); Notifications.information.Remove("Region"); }, toolTip = "Displays information about networking on your screen.", legal = true},
                new Module { name = "Clipboard Overlay", method =() => Notifications.information["Clip"] = GUIUtility.systemCopyBuffer.Length > 20 ? GUIUtility.systemCopyBuffer[..20] : GUIUtility.systemCopyBuffer, disableMethod =() => Notifications.information.Remove("Clip"), toolTip = "Displays your current clipboard on your screen.", legal = true},
                new Module { name = "Velocity Overlay", method =() => Notifications.information["Velocity"] = $"{References.Rigidbody.linearVelocity.magnitude:F1}m/s", disableMethod =() => Notifications.information.Remove("Velocity"), toolTip = "Displays your velocity on your screen.", legal = true},
                new Module { name = "G-Force Overlay", method = Movement.GForceOverlay, disableMethod = Movement.HideGForceOverlay, toolTip = "Displays the G-force you are feeling on your screen.", legal = true},
                new Module { name = "Nearby Overlay", method = Visual.NearbyTaggerOverlay, disableMethod =() => Notifications.information.Remove("Nearby"), toolTip = "Displays the distance to the nearest tagger/target on your screen."},
                new Module { name = "Coordinate Overlay", method = Fun.CoordinateOverlay, disableMethod = Fun.HideCoordinateOverlay, toolTip = "Displays your current XYZ position on your screen.", legal = true},
                new Module { name = "Heading Overlay", method = Fun.HeadingOverlay, disableMethod = Fun.HideHeadingOverlay, toolTip = "Displays your current yaw angle on your screen.", legal = true},
                new Module { name = "Memory Overlay", method = Fun.MemoryOverlay, disableMethod = Fun.HideMemoryOverlay, toolTip = "Displays the current managed heap usage on your screen.", legal = true},
                new Module { name = "Battery Overlay", aliases = new[] { "Headset Battery" }, method =() => Notifications.information["Battery"] = HeadsetBattery.Text, disableMethod =() => Notifications.information.Remove("Battery"), toolTip = "Displays the battery of your headset and controllers on your screen, if your headset reports it.", legal = true},
                new Module { name = "Low Battery Notification", method = HeadsetBattery.WarnLow, disableMethod = HeadsetBattery.ResetWarnings, toolTip = "Notifies you when the battery of your headset or a controller gets low, if your headset reports it.", legal = true, settings = "Change Low Battery Level"},
                new Module { name = "Scene Overlay", method = Fun.SceneOverlay, disableMethod = Fun.HideSceneOverlay, toolTip = "Displays the active scene name on your screen.", legal = true},
                new Module { name = "Frame Counter Overlay", method = Fun.FrameCounterOverlay, disableMethod = Fun.HideFrameCounterOverlay, toolTip = "Displays the total frame count on your screen.", legal = true},
                new Module { name = "Nickname Overlay", method = Fun.NicknameOverlay, disableMethod = Fun.HideNicknameOverlay, toolTip = "Displays your current nickname on your screen.", legal = true},
                new Module { name = "Color Overlay", method = Fun.ColorOverlay, disableMethod = Fun.HideColorOverlay, toolTip = "Displays your current color code on your screen.", legal = true},
                new Module { name = "Master Name Overlay", method = Fun.MasterNameOverlay, disableMethod = Fun.HideMasterNameOverlay, toolTip = "Displays the current master client's nickname on your screen.", legal = true},
                new Module { name = "Heartbeat Overlay", method = Fun.HeartbeatOverlay, disableMethod = Fun.HideHeartbeatOverlay, toolTip = "Puts a little pulsing indicator in the overlay.", legal = true},
                new Module { name = "Nickname Length Overlay", method = Fun.NicknameLengthOverlay, disableMethod = Fun.HideNicknameLengthOverlay, toolTip = "Displays your current nickname's character count on your screen.", legal = true},
                new Module { name = "Gravity Overlay", method = Fun.GravityOverlay, disableMethod = Fun.HideGravityOverlay, toolTip = "Displays the current world gravity on your screen.", legal = true},
                new Module { name = "Time Scale Overlay", method = Fun.TimeScaleOverlay, disableMethod = Fun.HideTimeScaleOverlay, toolTip = "Displays the current time scale on your screen.", legal = true},
                new Module { name = "Info Overlay Gun", method = Visual.InfoOverlayGun, toolTip = "Displays an overlay, showing the information of whoever your hand desires."},

                new Module { name = "Stream Chat", aliases = new[] { "Twitch Chat", "YouTube Chat", "Live Chat" }, method = StreamChat.Update, disableMethod = StreamChat.Disable, toolTip = "Shows Twitch and YouTube live chat on a panel that only you see. No account is needed.", legal = true, settings = "Twitch Chat Channel"},
                new Module { name = "Bring Stream Chat Here", method = StreamChat.MoveHere, isTogglable = false, toolTip = "Moves the stream chat panel in front of you.", legal = true},

                new Module { name = "Teleprompter", aliases = new[] { "Script Reader", "Autocue" }, enableMethod = Teleprompter.Enable, method = Teleprompter.Update, disableMethod = Teleprompter.Disable, toolTip = "Shows a scrolling script only in your headset, not on your computer screen. With the default controls, click the <color=green>left joystick</color> to start or pause and push it to step or change the speed.", legal = true, settings = "Change Teleprompter Script"},
                new Module { name = "Teleprompter Play or Pause", method = Teleprompter.TogglePlay, isTogglable = false, toolTip = "Starts or pauses the teleprompter.", legal = true},
                new Module { name = "Teleprompter Restart", method = Teleprompter.Restart, isTogglable = false, toolTip = "Puts the teleprompter back at the start of the script.", legal = true},
                new Module { name = "Teleprompter Step Back", method =() => Teleprompter.Step(-3), isTogglable = false, toolTip = "Moves the teleprompter back by three lines.", legal = true},
                new Module { name = "Bring Teleprompter Here", method = Teleprompter.MoveHere, isTogglable = false, toolTip = "Moves the teleprompter in front of you.", legal = true},
                new Module { name = "Open Teleprompter Folder", method = Teleprompter.OpenFolder, isTogglable = false, toolTip = "Opens the folder your scripts go in. Every text file is one script.", legal = true},

                new Module { name = $"Placeable Mirror {Bracket("green", "G")}", aliases = new[] { "Hand Mirror", "Selfie Mirror" }, enableMethod = PlaceableMirror.Enable, method = PlaceableMirror.Update, disableMethod = PlaceableMirror.Disable, toolTip = "Puts a mirror in front of you that only you see. Hold <color=green>grip</color> on it to move it, and hold it with both hands to resize it.", legal = true, settings = "Change Mirror Size"},
                new Module { name = "Add Mirror", method = PlaceableMirror.Add, isTogglable = false, toolTip = "Puts another mirror in front of you. You can have up to four.", legal = true},
                new Module { name = "Remove Last Mirror", method = PlaceableMirror.RemoveLast, isTogglable = false, toolTip = "Removes the mirror you added last.", legal = true},
                new Module { name = "Bring Mirror Here", method = PlaceableMirror.BringHere, isTogglable = false, toolTip = "Moves the mirror you added last in front of you.", legal = true},

                new Module { name = "Comfort Vignette", aliases = new[] { "Tunnel Vision", "Motion Sickness", "Comfort Mode", "Tunneling" }, enableMethod = ComfortVignette.Enable, method = ComfortVignette.Update, disableMethod = ComfortVignette.Disable, toolTip = "Darkens the edges of your view while you move or turn fast, so you feel less sick.", legal = true, settings = "Change Vignette Strength"},
                new Module { name = "Steady Frame", aliases = new[] { "Rest Frame", "Comfort Cage", "Virtual Nose", "Motion Sickness", "Static Grid" }, enableMethod = SteadyFrame.Enable, method = SteadyFrame.Update, disableMethod = SteadyFrame.Disable, toolTip = "Shows a faint cage, floor or nose that stays still while you fly or spin, so you feel less sick.", legal = true, settings = "Change Steady Frame Look"},
                new Module { name = "Real Room Edge", aliases = new[] { "Chaperone", "Guardian Boundary", "Play Area", "Room Bounds", "Wall Warning" }, enableMethod = RoomEdge.Enable, method = RoomEdge.Update, disableMethod = RoomEdge.Disable, toolTip = "Draws a line where your real play space ends and buzzes a hand that gets near it.", legal = true, settings = "Change Room Edge Distance"},
                new Module { name = "Session Coach", aliases = new[] { "Break Reminder", "Take A Break", "Play Timer", "Workout Counter", "Hand Distance" }, enableMethod = SessionCoach.Enable, method = SessionCoach.Update, disableMethod = SessionCoach.Disable, toolTip = "Reminds you to rest, drink and stretch, and counts how far your hands moved and how often they swung.", legal = true, settings = "Change Session Play Time"},
                new Module { name = "Session Coach Summary", method = SessionCoach.Summary, isTogglable = false, toolTip = "Shows what each hand did since you started Session Coach.", legal = true},
                new Module { name = "Restart Session Coach", method = SessionCoach.Restart, isTogglable = false, toolTip = "Sets the time and the counters of Session Coach back to zero.", legal = true},
                new Module { name = $"Spyglass {Bracket("green", "G")}", aliases = new[] { "Telescope", "Binoculars", "Zoom Lens" }, enableMethod = Spyglass.Enable, method = Spyglass.Update, disableMethod = Spyglass.Disable, toolTip = "Hold <color=green>grip</color> and put the spyglass to your eye. Twist its ring with your other <color=green>grip</color> or push the <color=green>stick</color> to zoom. On PC <color=green>scroll</color>."},
                new Module { name = "Rear View Mirror", aliases = new[] { "Wrist Mirror", "Car Mirror", "See Behind You", "Back Mirror" }, enableMethod = RearMirror.Enable, disableMethod = RearMirror.Disable, toolTip = "Puts a small mirror above your view or on your wrist that shows what is behind you. Look at it to wake it up.", settings = "Change Rear Mirror Place"},

                new Module { name = "Handprints In Snow", aliases = new[] { "Snow Prints", "Footprints" }, enableMethod = SnowPrints.Enable, method = SnowPrints.Update, disableMethod = SnowPrints.Disable, toolTip = "Hands leave prints in snow that fade over time, and faster while it snows.", legal = true, settings = "Change Handprint Fade Time"},
                new Module { name = "Show Controllers", aliases = new[] { "SteamVR Controllers", "Controller Models" }, enableMethod = ControllerModels.Enable, method = ControllerModels.Update, disableMethod = ControllerModels.Disable, toolTip = "Shows your real controllers in game with their SteamVR models, or the one picked with <color=green>Change Controller Model</color>. SteamVR only, and only you see them.", legal = true},
                new Module { name = "Hide Controllers Behind Hands", enableMethod =() => ControllerModels.HideBehindHands = true, disableMethod =() => ControllerModels.HideBehindHands = false, toolTip = "Stops Show Controllers from drawing your controllers through your gorilla hands.", legal = true},
                new Module { name = "Networked Controllers", aliases = new[] { "Show Controllers To Others", "Controller Props" }, enableMethod = NetworkedControllers.Enable, method = NetworkedControllers.Update, disableMethod = NetworkedControllers.Disable, toolTip = "Shows your controllers in game, and on the hands of others with this mod on. Others with the menu can see which controllers you use.", legal = true, settings = "Change Controller Model"},

                new Module { name = "Debug HUD", aliases = new[] { "Developer HUD", "Debug UI", "Developer UI" }, enableMethod = Visual.EnableDebugHUD, disableMethod = Visual.DisableDebugHUD, toolTip = "Displays the developer debug HUD."},
                new Module { name = "Skeet HUD", aliases = new[] { "GameSense HUD", "Cheat HUD" }, enableMethod = Libraries.Interface.SkeetHud.Enable, disableMethod = Libraries.Interface.SkeetHud.Disable, toolTip = "Shows a compact Skeet style HUD overlay with live telemetry and a list of active modules.", legal = true},

                new Module { name = "Disable VIM Gift Watch", aliases = new[] { "Hide VIM Gift Watch" }, enableMethod =() => Patches.Rigs.VIMGiftWatch.SetHidden(true), disableMethod =() => Patches.Rigs.VIMGiftWatch.SetHidden(false), toolTip = "Hides the VIM gifting watch on your hand.", subscription = true },
                new Module { name = "Info Watch", enableMethod = Visual.WatchOn, method = Visual.WatchStep, disableMethod = Visual.WatchOff, toolTip = "Puts a watch on your hand that tells you the time and your FPS."},
                new Module { name = "Speed Lines", aliases = new[] { "Wind Lines", "Motion Lines", "Whoosh Lines", "Anime Speed Lines" }, settings = "Change Speed Line Amount", enableMethod = Visual.SpeedLines.Enable, disableMethod = Visual.SpeedLines.Disable, toolTip = "Makes thin lines rush past the edges of your view when you move fast.", legal = true},
                new Module { name = "Proximity Alert", method = Visual.ProximityAlert, disableMethod = Visual.DisableProximityAlert, toolTip = "Turns the edges of your screen red when someone is close behind you.", settings = "Change Proximity Alert Range"},
                new Module { name = "Movement Heatmap", method = Visual.MovementHeatmap, disableMethod = Visual.DisableMovementHeatmap, toolTip = "Colors the ground where you spend the most time."},
                new Module { name = "Leaderboard Info", enableMethod =() => ScoreboardLines.enabled = true, method = Visual.LeaderboardInfo, disableMethod =() => ScoreboardLines.enabled = false, toolTip = "Shows info next to players' names on the leaderboard."},

                new Module { name = "Low Quality", enableMethod =() => QualitySettings.globalTextureMipmapLimit = int.MaxValue, disableMethod =() => QualitySettings.globalTextureMipmapLimit = 1, toolTip = "Makes everything low quality in an attempt to boost your FPS.", },
                new Module { name = "FPS Boost", settings = "Change FPS Boost Power", enableMethod = Visual.EnableFPSBoost, method = Visual.UpdateFPSBoost, disableMethod = Visual.DisableFPSBoost, toolTip = "Stops Unity logging and turns graphics down for more FPS. On medium it blurs the headset slightly and turns off the desktop camera (the VR camera without a headset), mirrors, particles and far players' cosmetics. Change how far it goes with Change FPS Boost Power."},
                new Module { name = "Freeze In Background", enableMethod =() => Application.runInBackground = false, disableMethod =() => Application.runInBackground = true, toolTip = "Freezes the game when the application is not focused.", legal = true},

                new Module { name = "Fake Unban Self", method = Visual.FakeUnbanSelf, isTogglable = false, toolTip = "Makes it appear as if you're not banned." },

                new Module { name = "Jump Predictions", displayName = "Jump Trajectories", method = Visual.JumpPredictions, disableMethod = Visual.DisableJumpPredictions, toolTip = "Shows a visualizer of where the other players will jump."},
                new Module { name = "Hitbox Predictions", method = Visual.HitboxPredictions, disableMethod = Visual.DisableHitboxPredictions, toolTip = "Shows capsules where other players' hitboxes are."},
                new Module { name = "Paintbrawl Trajectories", displayName = "Projectile Trajectories", method = Visual.PaintbrawlTrajectories, disableMethod = Visual.DisablePaintbrawlTrajectories, toolTip = "Shows a visualizer of where all projectiles and your slingshot will hit."},

                new Module { name = "Audio Visualizer", enableMethod = Visual.CreateAudioVisualizer, method = Visual.AudioVisualizer, disableMethod = Visual.DestroyAudioVisualizer, toolTip = "Shows a visualizer of your microphone loudness below your player.", legal = true},
                new Module { name = "Media Audio Visualizer", enableMethod = Visual.CreateMediaVisualizer, method = Visual.MediaVisualizer, disableMethod = Visual.DestroyMediaVisualizer, toolTip = "Shows a visualizer of your music and video players below your player.", legal = true},
                new Module { name = "Show Server Position", method = Visual.ShowServerPosition, disableMethod = Visual.DisableShowServerPosition, toolTip = "Shows your current syncronized position on the server.", legal = true},
                new Module { name = "Show Scheduled Objects", enableMethod = Visual.ShowScheduledObjects, toolTip = "Shows all scheduled and planned objects before their target date."},

                new Module { name = "Visualize Network Triggers", method = Visual.VisualizeNetworkTriggers, toolTip = "Visualizes the network joining and leaving triggers."},
                new Module { name = "Visualize Wind Barriers", aliases = new[] { "Visualize Air" }, method = Visual.VisualizeWindBarriers, toolTip = "Visualizes the wind barriers."},
                new Module { name = "Visualize Map Triggers", method = Visual.VisualizeMapTriggers, toolTip = "Visualizes the map loading and unloading triggers."},
                new Module { name = "Map Hole Finder", aliases = new[] { "Hole Finder", "Out Of Map Finder" }, method = Visual.MapHoleFinder, disableMethod = Visual.DisableMapHoleFinder, toolTip = "Looks in every direction for holes in the map that your head fits through, and draws a line from your right hand to each one. Look around for a few seconds to find them all.", settings = "Change Tracer Thickness"},

                new Module { name = "Gorillaware Nametags", method = () => Visual.PlayerCards(true), disableMethod = () => Visual.PlayerCards(false), toolTip = "Shows each player's name, distance, and a flame when tagged." },
                new Module { name = "Gorillaware Box ESP", method = () => Visual.GorillawareBoxESP(true), disableMethod = () => Visual.GorillawareBoxESP(false), toolTip = "Draws a menu-gradient box with corner brackets around each player." },
                new Module { name = "Name Tags", method = Visual.NameTags, disableMethod = Visual.DisableNameTags, toolTip = "Gives players name tags above their heads that show their nickname.", legal = true},
                new Module { name = "Too Much Info", method = Visual.TooMuchInfo, disableMethod = Visual.DisableTooMuchInfo, clientSided = true, toolTip = "Shows too much info about everyone on their name tag."},
                new Module { name = "Fortnite Name Tags", method = Visual.FortniteNameTags, disableMethod = Visual.DisableFortniteNameTags, clientSided = true, toolTip = "Shows compact white player names with a blue teammate dot and dark shadow, inspired by Fortnite. Only visible to you.", legal = true},
                new Module { name = "Velocity Name Tags", method = Visual.VelocityTags, disableMethod = Visual.DisableVelocityTags, toolTip = "Gives players name tags above their heads that show their velocity."},
                new Module { name = "FPS Name Tags", method = Visual.FPSTags, disableMethod = Visual.DisableFPSTags, toolTip = "Gives players name tags above their heads that show their FPS."},
                new Module { name = "Target FPS Name Tags", method = Visual.TargetFPSTags, disableMethod = Visual.DisableTargetFPSTags, toolTip = "Gives players name tags above their heads that show their maximum FPS."},
                new Module { name = "Quest Score Name Tags", method = Visual.QuestScoreTags, disableMethod = Visual.DisableQuestScoreTags, toolTip = "Gives players name tags above their heads that show their quest score."},
                new Module { name = "ID Name Tags", method = Visual.IDTags, disableMethod = Visual.DisableIDTags, toolTip = "Gives players name tags above their heads that show their ID."},
                new Module { name = "Shiny Rock Nametags", method = Visual.ShinyRockTags, disableMethod = Visual.DisableShinyRockTags, toolTip = "Gives players name tags above their heads that show how many shiny rocks their cosmetics are worth."},
                new Module { name = "Miniprofile", method = Visual.Miniprofile, disableMethod = Visual.DisableMiniprofile, toolTip = "Shows the name, color, platform, FPS, ping and creation date of whoever you look at."},
                new Module { name = "Last Seen Name Tags", method = Visual.LastSeenTags, disableMethod = Visual.DisableLastSeenTags, toolTip = "Gives players name tags above their heads that show when you last played with them."},
                new Module { name = "Player Note Gun", method = Visual.PlayerNoteGun, toolTip = "Lets you write a note about whoever your hand desires."},
                new Module { name = "Player Note Name Tags", method = Visual.PlayerNoteTags, disableMethod = Visual.DisablePlayerNoteTags, toolTip = "Gives players name tags above their heads that show the note you wrote about them."},
                new Module { name = "Platform Name Tags", method = Visual.PlatformTags, disableMethod = Visual.DisablePlatformTags, toolTip = "Gives players name tags above their heads that show what platform they're playing on.", legal = true},
                new Module { name = "k-ID Name Tags", method = Visual.KIDNameTags, disableMethod = Visual.DisableKIDNameTags, toolTip = "Gives players name tags above their heads that show if they have k-ID restrictions."},
                new Module { name = "Subscriber Name Tags", method = Visual.SubscriberNameTags, disableMethod = Visual.DisableSubscriberNameTags, toolTip = "Gives players name tags above their heads that show if they're subscribed to the fan club."},
                new Module { name = "Creation Date Name Tags", method = Visual.CreationDateTags, disableMethod = Visual.DisableCreationDateTags, toolTip = "Gives players name tags above their heads that show their creation date."},
                new Module { name = "Cosmetic-Based Creation Date", method = Visual.CosmeticCreationDateTags, disableMethod = Visual.DisableCosmeticCreationDateTags, toolTip = "Gives players name tags above their heads that estimate their creation date based on their legacy cosmetic code, instead of querying their account."},
                new Module { name = "System Flags Name Tags", method = Visual.SystemFlagTags, disableMethod = Visual.DisableSystemFlagTags, toolTip = "Gives players name tags above their heads that show their system property flags."},
                new Module { name = "Ping Name Tags", method = Visual.PingTags, disableMethod = Visual.DisablePingTags, toolTip = "Gives players name tags above their heads that show their ping."},
                new Module { name = "Turn Name Tags", method = Visual.TurnTags, disableMethod = Visual.DisableTurnTags, toolTip = "Gives players name tags above their heads that show their turn settings."},
                new Module { name = "Tagged Name Tags", method = Visual.TaggedTags, disableMethod = Visual.DisableTaggedTags, toolTip = "Gives players name tags above their heads that show who tagged them."},
                new Module { name = "Mod Name Tags", method = Visual.ModTags, disableMethod = Visual.DisableModTags, toolTip = "Gives players name tags above their heads that show what mods they have."},
                new Module { name = "Capture Vanilla Props", method = Visual.CaptureVanillaProps, isTogglable = false, toolTip = "Captures the current Photon player custom properties as the vanilla baseline. Run this once on a clean session (no mods/spoofers active) so Mod Name Tags can flag any non-vanilla props on other players."},
                new Module { name = "Cosmetic Name Tags", method = Visual.CosmeticTags, disableMethod = Visual.DisableCosmeticTags, toolTip = "Gives players name tags above their heads that show what special cosmetics they have."},
                new Module { name = "Verified Name Tags", method = Visual.VerifiedTags, disableMethod = Visual.DisableVerifiedTags, toolTip = "Gives players name tags above their heads if they are a verified player."},
                new Module { name = "Lag Name Tags", method = Visual.CrashedTags, disableMethod = Visual.DisableCrashedTags, toolTip = "Gives players name tags above their heads if they are lagging."},
                new Module { name = "Compact Name Tags", displayName = "VRChat Name Tags", aliases = new[] { "Compact Name Tags" }, method = Visual.CompactTags, disableMethod = Visual.DisableCompactTags, toolTip = "Gives players name tags above their heads that show a lot of information compactly. Credits to snake for the mod idea."},
                new Module { name = "Minecraft Name Tags", method = Visual.MinecraftTags, disableMethod = Visual.DisableMinecraftTags, toolTip = "Gives players the same nametags that are shown in Minecraft.", legal = true},
                new Module { name = "Casting Name Tags", method = Visual.CastingTags, disableMethod = Visual.DisableCastingTags, toolTip = "Gives players a very simplistic nametag, only showing platform and name. Inspired by BingusNameTags++.", legal = true},
                new Module { name = "Sakuraa Name Tags", method = Visual.SakuraaTags, disableMethod = Visual.DisableSakuraaTags, toolTip = "Gives players name tags with their platform and name, in a brighter version of their color. Inspired by Sakuraa's camera mod.", legal = true},

                new Module { name = "Fix Rig Colors", method = Visual.FixRigColors, toolTip = "Fixes a Steam bug where other players' color would be wrong between servers.", legal = true},
                new Module { name = "Disable Rig Lerping", displayName = "Disable Rig Smoothing", method = Visual.NoSmoothRigs, disableMethod = Visual.ReSmoothRigs, toolTip = "Disable the smoothing on the other player's rigs."},
                new Module { name = "Better Rig Lerping", displayName = "Better Rig Smoothing", enableMethod =() => RigSerialization.OnPlayerSerialize += Visual.BetterRigLerping, disableMethod =() => RigSerialization.OnPlayerSerialize -= Visual.BetterRigLerping, toolTip = "Estimates the inbetween positions using a real velocity emulator on the other player's rigs."},
                new Module { name = "Anti Body Tracking", enableMethod =() => RigSerialization.antiBodyTracking = true, disableMethod =() => RigSerialization.antiBodyTracking = false, toolTip = "Keeps other players' bodies upright and facing where their head looks, even if they use body tracking. Only you see it."},
                new Module { name = "Remove Leaves", enableMethod = Visual.EnableRemoveLeaves, disableMethod = Visual.DisableRemoveLeaves, toolTip = "Removes leaves on trees, good for branching."},
                new Module { name = "Streamer Remove Leaves", enableMethod = Visual.EnableStreamerRemoveLeaves, disableMethod = Visual.DisableStreamerRemoveLeaves, toolTip = "Removes leaves on trees in VR, but not on the camera. Good for streaming."},
                new Module { name = "Remove Cosmetics", enableMethod = Visual.DisableCosmetics, disableMethod = Visual.EnableCosmetics, toolTip = "Locally toggles off your cosmetics, so you can wear sight-blocking cosmetics such as the eyepatch."},
                new Module { name = $"X-Ray {Bracket("green", "T")}", aliases = new[] { "See Through" }, method = Visual.Xray, toolTip = "Lets you see through objects when holding <color=green>trigger</color>."},

                new Module { name = "Special Cosmetic Indicators", aliases = new[] { "Cosmetic ESP" }, method = Visual.CosmeticIndicators, disableMethod = Visual.DisableCosmeticIndicators, toolTip = "Shows icons above people's heads if they are a Finger Painter, Illustrator, Administrator, Stick, Forest Guide, or Another Axiom Creator."},

                new Module { name = "Voice ESP", method = Visual.VoiceESP, disableMethod = Visual.DisableVoiceIndicators, toolTip = "Puts voice indicators above people's heads when they're talking.", legal = true},

                new Module { name = "TF2 Speaking Indicator", method = Visual.TF2SpeakingHud, disableMethod = Visual.DisableTF2SpeakingHud, toolTip = "Shows a TF2 style list of who is talking in the bottom right, each in their player color.", legal = true},
                new Module { name = "TF2 Speech Bubble", method = Visual.SpeechBubbleIndicators, disableMethod = Visual.DisableSpeechBubbles, toolTip = "Puts a TF2 style speech bubble above people's heads when they're talking.", legal = true},
                new Module { name = "TF2 Tab Menu", method = Visual.Tf2TabMenu, disableMethod = Visual.DisableTf2TabMenu, toolTip = "Shows a TF2 style scoreboard while you hold <color=green>tab</color> or click your <color=green>left joystick</color>. Stats are counted while this is on.", legal = true},
                new Module { name = "TF2 Killfeed", method = Visual.Tf2Killfeed, disableMethod = Visual.DisableTf2Killfeed, toolTip = "Shows who tagged who in a TF2 style feed in the top right.", legal = true},
                new Module { name = "Hit Marks", aliases = new[] { "Hit Markers", "Hitmarker", "Damage Numbers", "Tag Streaks", "Double Tag", "Multikill" }, enableMethod = HitMarks.Enable, disableMethod = HitMarks.Disable, toolTip = "Shows a mark where your toy weapons hit, and a text when you tag several people in a row.", legal = true, settings = "Change Tag Streak Time" },
                new Module { name = "Tag Cam", aliases = new[] { "Kill Cam", "Killcam", "Instant Replay", "Best Tag", "Play of the Game" }, enableMethod = TagCam.Enable, disableMethod = TagCam.Disable, toolTip = "Shows the last seconds from the tagger's eyes on a small screen over your hand when you get tagged.", legal = true, settings = "Change Tag Cam Hand" },
                new Module { name = "Replay Last Tag", method = TagCam.PlayAgain, isTogglable = false, toolTip = "Plays the last time you got tagged again. Needs Tag Cam.", legal = true},
                new Module { name = "Entrance Card", aliases = new[] { "Walk On", "Intro Card", "Join Card", "Versus Screen" }, enableMethod = EntranceCard.Enable, method = EntranceCard.Update, disableMethod = EntranceCard.Disable, settings = "Preview Entrance Card", toolTip = "Slides in a name card when a friend joins. If they have this on too, it has the title, color and sound they picked.", legal = true},
                new Module { name = "Casting Scoreboard", method = Visual.CastingScoreboard, disableMethod = Visual.DisableCastingScoreboard, toolTip = "Shows a numbered list of everyone in the room with their color, in the bottom left of your computer screen.", legal = true},
                new Module { name = "Match Scoreboard", aliases = new[] { "Team Scoreboard", "Scrim Scoreboard" }, method = MatchBoard.Scoreboard, disableMethod = MatchBoard.DisableScoreboard, toolTip = "Shows two teams, their scores and a timer on your computer screen. On your keyboard, <color=green>F5</color> starts or stops the timer, <color=green>F6</color> resets it, <color=green>F7</color> and <color=green>F8</color> give a point and <color=green>F9</color> goes to the next round. Hold <color=green>shift</color> to go back.", legal = true, settings = "Start Match"},
                new Module { name = "Auto-Ref", aliases = new[] { "Auto Referee", "Scrim Referee" }, method = MatchBoard.AutoRef, disableMethod = MatchBoard.DisableAutoRef, toolTip = "Referees a scrim for you. It times the rounds, counts the score and tells you when something looks wrong. Put players on teams, then press Start Match or <color=green>F5</color>. Only you hear and see it.", legal = true, settings = "Start Match"},
                new Module { name = "Team Gun", method = MatchBoard.TeamGun, toolTip = "Puts whoever your hand desires on the next team of the Match Scoreboard.", legal = true, settings = "Match Teams"},
                new Module { name = "Scrim Brackets", aliases = new[] { "Tournament", "Knockout", "Bracket Board" }, enableMethod = ScrimBrackets.Enable, method = ScrimBrackets.Update, disableMethod = ScrimBrackets.Disable, settings = "Open Bracket Board", toolTip = "Runs a knockout bracket for up to 16 players or teams. Others with this on see it, and Auto-Ref fills in the winners.", legal = true},

                new Module { name = "Grabbable Indicators", method = Visual.GripESP, disableMethod = Visual.DisableGripESP, toolTip = "Puts indicators above people's heads when they can be grabbed."},

                new Module { name = "Platform Indicators", method = Visual.PlatformIndicators, disableMethod = Visual.DisablePlatformIndicators, toolTip = "Puts indicators above people's heads that show what platform they are playing on."},
                new Module { name = "Platform ESP", method = Visual.PlatformESP, disableMethod = Visual.DisablePlatformIndicators, toolTip = "Puts indicators above people's heads that show what platform they are playing on, but now they go through walls."},

                new Module { name = "No Limb Mode", enableMethod = Visual.StartNoLimb, method = Visual.NoLimbMode, disableMethod = Visual.EndNoLimb, toolTip = "Makes your regular rig invisible, and puts balls on your hands."},

                new Module { name = "Casual Tracers", method = Visual.CasualTracers, disableMethod =() => {Visual.isLineRenderQueued = true;}, toolTip = "Puts tracers on your right hand. Shows everyone.", settings = "Change Tracer Thickness"},
                new Module { name = "Infection Tracers", method = Visual.InfectionTracers, disableMethod =() => {Visual.isLineRenderQueued = true;}, toolTip = "Puts tracers on your right hand. Shows untagged when tagged, vice versa.", settings = "Change Tracer Thickness"},
                new Module { name = "Hunt Tracers", method = Visual.HuntTracers, disableMethod =() => {Visual.isLineRenderQueued = true;}, toolTip = "Puts tracers on your right hand. Shows your target and who is hunting you.", settings = "Change Tracer Thickness"},
                new Module { name = "Automatic Tracers", method =() => Visual.AutomaticESP(Visual.InfectionTracers, Visual.HuntTracers, Visual.CasualTracers), disableMethod =() => {Visual.isLineRenderQueued = true;}, toolTip = "Puts tracers on your right hand. Shows targets for the current gamemode.", settings = "Change Tracer Thickness"},
                new Module { name = "Nearest Tracer", method = Visual.NearestTracer, disableMethod =() => {Visual.isLineRenderQueued = true;}, toolTip = "Puts tracers on your right hand. Shows the nearest player.", settings = "Change Tracer Thickness"},

                new Module { name = "Player Outlines", settings = "Change Player Outline Thickness", method = Visual.PlayerOutlines.Update, isTogglable = true, disableMethod = Visual.PlayerOutlines.Disable, toolTip = "Creates an outlne around other players. Credits Colossus for the idea"},
                new Module { name = "Star of David ESP", settings = "Change Star of David Thickness", method = Visual.StarOfDavidESP.Update, disableMethod = Visual.StarOfDavidESP.Disable, toolTip = "Shows a camera-facing Star of David over every other player. Uses your ESP theme and transparency settings."},
                new Module { name = "Casual Box ESP", method = Visual.CasualBoxESP, disableMethod = Visual.DisableBoxESP, toolTip = "Puts boxes over players. Shows everyone."},
                new Module { name = "Infection Box ESP", method = Visual.InfectionBoxESP, disableMethod = Visual.DisableBoxESP, toolTip = "Puts boxes over players. Shows untagged when tagged, vice versa."},
                new Module { name = "Hunt Box ESP", method = Visual.HuntBoxESP, disableMethod = Visual.DisableBoxESP, toolTip = "Puts boxes over players. Shows your target and who is hunting you."},
                new Module { name = "Automatic Box ESP", method =() => Visual.AutomaticESP(Visual.InfectionBoxESP, Visual.HuntBoxESP, Visual.CasualBoxESP), disableMethod = Visual.DisableBoxESP, toolTip = "Puts boxes over players. Shows targets for the current gamemode."},

                new Module { name = "Casual Hollow Box ESP", method = Visual.CasualHollowBoxESP, disableMethod = Visual.DisableHollowBoxESP, toolTip = "Puts hollow boxes over players. Shows everyone."},
                new Module { name = "Infection Hollow Box ESP", method = Visual.HollowInfectionBoxESP, disableMethod = Visual.DisableHollowBoxESP, toolTip = "Puts hollow boxes over players. Shows untagged when tagged, vice versa."},
                new Module { name = "Hunt Hollow Box ESP", method = Visual.HollowHuntBoxESP, disableMethod = Visual.DisableHollowBoxESP, toolTip = "Puts hollow boxes over players. Shows your target and who is hunting you."},
                new Module { name = "Automatic Hollow Box ESP", method =() => Visual.AutomaticESP(Visual.HollowInfectionBoxESP, Visual.HollowHuntBoxESP, Visual.CasualHollowBoxESP), disableMethod = Visual.DisableHollowBoxESP, toolTip = "Puts hollow boxes over players. Shows targets for the current gamemode."},

                new Module { name = "Casual Breadcrumbs", method = Visual.CasualBreadcrumbs, disableMethod = Visual.DisableBreadcrumbs, toolTip = "Puts breadcrumb trails over players. Shows everyone.", settings = "Change Breadcrumb Length"},
                new Module { name = "Infection Breadcrumbs", method = Visual.InfectionBreadcrumbs, disableMethod = Visual.DisableBreadcrumbs, toolTip = "Puts breadcrumb trails over players. Shows untagged when tagged, vice versa.", settings = "Change Breadcrumb Length"},
                new Module { name = "Hunt Breadcrumbs", method = Visual.HuntBreadcrumbs, disableMethod = Visual.DisableBreadcrumbs, toolTip = "Puts breadcrumb trails over players. Shows your target and who is hunting you.", settings = "Change Breadcrumb Length"},
                new Module { name = "Automatic Breadcrumbs", method =() => Visual.AutomaticESP(Visual.InfectionBreadcrumbs, Visual.HuntBreadcrumbs, Visual.CasualBreadcrumbs), disableMethod = Visual.DisableBreadcrumbs, toolTip = "Puts breadcrumb trails over players. Shows targets for the current gamemode.", settings = "Change Breadcrumb Length"},

                new Module { name = "Casual Bone ESP", method = Visual.CasualBoneESP, disableMethod = Visual.DisableBoneESP, toolTip = "Puts bones over players. Shows everyone."},
                new Module { name = "Infection Bone ESP", method = Visual.InfectionBoneESP, disableMethod = Visual.DisableBoneESP, toolTip = "Puts bones over players. Shows untagged when tagged, vice versa."},
                new Module { name = "Hunt Bone ESP", method = Visual.HuntBoneESP, disableMethod = Visual.DisableBoneESP, toolTip = "Puts bones over players. Shows your target and who is hunting you."},
                new Module { name = "Automatic Bone ESP", method =() => Visual.AutomaticESP(Visual.InfectionBoneESP, Visual.HuntBoneESP, Visual.CasualBoneESP), disableMethod = Visual.DisableBoneESP, toolTip = "Puts bones over players. Shows targets for the current gamemode."},

                new Module { name = "Casual Skeleton ESP", method = Visual.CasualSkeletonESP, disableMethod = Visual.DisableSkeletonESP, toolTip = "Lets you see players skeletons through walls. Shows everyone."},
                new Module { name = "Infection Skeleton ESP", method = Visual.InfectionSkeletonESP, disableMethod = Visual.DisableChams, toolTip = "Lets you see players skeletons through walls. Shows untagged when tagged, vice versa."},
                new Module { name = "Hunt Skeleton ESP", method = Visual.HuntSkeletonESP, disableMethod = Visual.DisableChams, toolTip = "Lets you see players skeletons through walls. Shows your target and who is hunting you."},
                new Module { name = "Automatic Skeleton ESP", method =() => Visual.AutomaticESP(Visual.InfectionSkeletonESP, Visual.HuntSkeletonESP, Visual.CasualSkeletonESP), disableMethod = Visual.DisableSkeletonESP, toolTip = "Lets you see players skeletons through walls. Shows targets for the current gamemode."},

                new Module { name = "Casual Wireframe ESP", method = Visual.CasualWireframeESP, disableMethod = Visual.DisableWireframeESP, toolTip = "Puts wireframes over players. Shows everyone."},
                new Module { name = "Infection Wireframe ESP", method = Visual.InfectionWireframeESP, disableMethod = Visual.DisableWireframeESP, toolTip = "Puts wireframes over players. Shows untagged when tagged, vice versa."},
                new Module { name = "Hunt Wireframe ESP", method = Visual.HuntWireframeESP, disableMethod = Visual.DisableWireframeESP, toolTip = "Puts wireframes over players. Shows your target and who is hunting you."},
                new Module { name = "Automatic Wireframe ESP", method =() => Visual.AutomaticESP(Visual.InfectionWireframeESP, Visual.HuntWireframeESP, Visual.CasualWireframeESP), disableMethod = Visual.DisableWireframeESP, toolTip = "Puts wireframes over players. Shows targets for the current gamemode."},

                new Module { name = "Chams", method = Visual.Chams, disableMethod = Visual.DisableShaderChams, toolTip = "Lets you see players through walls."},
                new Module { name = "30 FOV", method =() => Visual.SetFOV(30f), disableMethod = Visual.ResetFOV, toolTip = "Sets your camera's field of view to 30."},
                new Module { name = "40 FOV", method =() => Visual.SetFOV(40f), disableMethod = Visual.ResetFOV, toolTip = "Sets your camera's field of view to 40."},
                new Module { name = "50 FOV", method =() => Visual.SetFOV(50f), disableMethod = Visual.ResetFOV, toolTip = "Sets your camera's field of view to 50."},
                new Module { name = "60 FOV", method =() => Visual.SetFOV(60f), disableMethod = Visual.ResetFOV, toolTip = "Sets your camera's field of view to 60."},
                new Module { name = "70 FOV", method =() => Visual.SetFOV(70f), disableMethod = Visual.ResetFOV, toolTip = "Sets your camera's field of view to 70."},
                new Module { name = "80 FOV", method =() => Visual.SetFOV(80f), disableMethod = Visual.ResetFOV, toolTip = "Sets your camera's field of view to 80."},
                new Module { name = "90 FOV", method =() => Visual.SetFOV(90f), disableMethod = Visual.ResetFOV, toolTip = "Sets your camera's field of view to 90."},
                new Module { name = "100 FOV", method =() => Visual.SetFOV(100f), disableMethod = Visual.ResetFOV, toolTip = "Sets your camera's field of view to 100."},
                new Module { name = "110 FOV", method =() => Visual.SetFOV(110f), disableMethod = Visual.ResetFOV, toolTip = "Sets your camera's field of view to 110."},
                new Module { name = "120 FOV", method =() => Visual.SetFOV(120f), disableMethod = Visual.ResetFOV, toolTip = "Sets your camera's field of view to 120."},
                new Module { name = "Reset FOV", method = Visual.ResetFOV, isTogglable = false, toolTip = "Resets your camera's field of view back to default."},

                new Module { name = "Casual Chams", method = Visual.CasualChams, disableMethod = Visual.DisableChams, toolTip = "Lets you see players fur through walls. Shows everyone."},
                new Module { name = "Cosmetic Chams", method = Visual.CosmeticChams, disableMethod = Visual.DisableCosmeticChams, toolTip = "Lets you see the cosmetics other players are wearing through walls."},
                new Module { name = "Rare Cosmetic Chams", method = Visual.RareCosmeticChams, disableMethod = Visual.DisableCosmeticChams, toolTip = "Lets you see rare cosmetics other players are wearing through walls."},
                new Module { name = "Infection Chams", method = Visual.InfectionChams, disableMethod = Visual.DisableChams, toolTip = "Lets you see players fur through walls. Shows untagged when tagged, vice versa."},
                new Module { name = "Hunt Chams", method = Visual.HuntChams, disableMethod = Visual.DisableChams, toolTip = "Lets you see players fur through walls. Shows your target and who is hunting you."},
                new Module { name = "Automatic Chams", method =() => Visual.AutomaticESP(Visual.InfectionChams, Visual.HuntChams, Visual.CasualChams), disableMethod = Visual.DisableChams, toolTip = "Lets you see players fur through walls. Shows targets for the current gamemode."},

                new Module { name = "Casual Beacons", method = Visual.CasualBeacons, disableMethod =() => Visual.isLineRenderQueued = true, toolTip = "Puts a beacon above players. Shows everyone."},
                new Module { name = "Infection Beacons", method = Visual.InfectionBeacons, disableMethod =() => Visual.isLineRenderQueued = true, toolTip = "Puts a beacon above players. Shows untagged when tagged, vice versa."},
                new Module { name = "Hunt Beacons", method = Visual.HuntBeacons, disableMethod =() => Visual.isLineRenderQueued = true, toolTip = "Puts a beacon above players. Shows your target and who is hunting you."},
                new Module { name = "Automatic Beacons", method =() => Visual.AutomaticESP(Visual.InfectionBeacons, Visual.HuntBeacons, Visual.CasualBeacons), disableMethod =() => Visual.isLineRenderQueued = true, toolTip = "Puts a beacon above players. Shows targets for the current gamemode."},

                new Module { name = "Casual Distance ESP", method = Visual.CasualDistanceESP, disableMethod =() => Visual.isNameTagQueued = true, toolTip = "Shows your distance from players. Shows everyone."},
                new Module { name = "Infection Distance ESP", method = Visual.InfectionDistanceESP, disableMethod =() => Visual.isNameTagQueued = true, toolTip = "Shows your distance from players. Shows untagged when tagged, vice versa."},
                new Module { name = "Hunt Distance ESP", method = Visual.HuntDistanceESP, disableMethod =() => Visual.isNameTagQueued = true, toolTip = "Shows your distance from players. Shows your target and who is hunting you."},
                new Module { name = "Automatic Distance ESP", method =() => Visual.AutomaticESP(Visual.InfectionDistanceESP, Visual.HuntDistanceESP, Visual.CasualDistanceESP), disableMethod =() => Visual.isNameTagQueued = true, toolTip = "Shows your distance from players. Shows targets for the current gamemode."},

                new Module { name = "Show Pointers", method = Visual.ShowButtonColliders, disableMethod = Visual.HideButtonColliders, toolTip = "Shows dots near your hands, such as when you open the menu."},

                new Module { name = "Spawn Test Dummy", method =() => { if (ToyPlayer.Ready) TestDummy.SpawnAhead(); }, isTogglable = false, toolTip = "Puts a gorilla on a stick in front of you. Hit it, or aim any gun mod at it as if it was a player. Only you see it.", settings = "Change Test Dummy Limit", legal = true},
                new Module { name = "Spawn Test Dummy Gun", method = Fun.SpawnTestDummyGun, toolTip = "Puts a test dummy wherever your hand desires.", legal = true},
                new Module { name = "Remove Test Dummy Gun", method = Fun.RemoveTestDummyGun, toolTip = "Removes whichever test dummy your hand desires.", legal = true},
                new Module { name = "Remove Test Dummies", method =() => TestDummy.ClearAll(true), isTogglable = false, toolTip = "Removes every test dummy.", legal = true},
                new Module { name = "Reset Test Dummies", method =() => TestDummy.ClearAll(false), isTogglable = false, toolTip = "Makes every test dummy untagged and gives it all its lives back.", legal = true},

                new Module { name = "Info Watch Menu Name", enableMethod =() => Visual.infoWatchMenuName = true, disableMethod =() => Visual.infoWatchMenuName = false, toolTip = "Shows the menu name on the Info Watch mod."},
                new Module { name = "Info Watch FPS", enableMethod =() => Visual.infoWatchFPS = true, disableMethod =() => Visual.infoWatchFPS = false, toolTip = "Shows your framerate on the Info Watch mod."},
                new Module { name = "Info Watch Time", enableMethod =() => Visual.infoWatchTime = true, disableMethod =() => Visual.infoWatchTime = false, toolTip = "Shows the current time on the Info Watch mod."},
                new Module { name = "Info Watch Clipboard", enableMethod =() => Visual.infoWatchClip = true, disableMethod =() => Visual.infoWatchClip = false, toolTip = "Shows your clipboard on the Info Watch mod."},
                new Module { name = "Info Watch Code", enableMethod =() => Visual.infoWatchCode = true, disableMethod =() => Visual.infoWatchCode = false, toolTip = "Shows the lobby code on the Info Watch mod."},
                new Module { name = "Info Watch Speed", aliases = new[] { "Wrist Speedometer" }, enableMethod =() => Visual.infoWatchSpeed = true, disableMethod =() => Visual.infoWatchSpeed = false, toolTip = "Shows your speed on the Info Watch mod."},
                new Module { name = "Info Watch Battery", aliases = new[] { "Headset Battery" }, enableMethod =() => Visual.infoWatchBattery = true, disableMethod =() => Visual.infoWatchBattery = false, toolTip = "Shows the battery of your headset and controllers on the Info Watch mod, if your headset reports it."},
            },

            ["Fun Mods"] = new[]
            {
                new Module { name = "Exit Fun Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},
                new Module { name = "Lyrics", enableMethod =() => Libraries.Audio.Lyrics.Enable("Lyrics"), method = Libraries.Audio.Lyrics.ShowLyrics, disableMethod = Libraries.Audio.Lyrics.HideLyrics, toolTip = "Shows the lyrics of the song you're listening to at the bottom of your screen.", legal = true},
                new Module { name = "Sky Lyrics", enableMethod =() => Libraries.Audio.Lyrics.Enable("Sky Lyrics"), method = Libraries.Audio.Lyrics.ShowSkyLyrics, disableMethod = Libraries.Audio.Lyrics.HideSkyLyrics, toolTip = "Writes the lyrics of the song you're listening to in huge text in the sky around you.", legal = true},

                new Module { name = "Music Mods", aliases = new[] { "Band", "Instruments", "Radio", "Rhythm Game" }, method =() => CurrentCategoryName = "Music Mods", isTogglable = false, toolTip = "Opens the boombox, the band instruments, the rhythm game and the karaoke screen.", legal = true},
                new Module { name = "Desktop TV", aliases = new[] { "Monitor", "PC Screen" }, enableMethod = ToyTV.Enable, method = ToyTV.Update, disableMethod = ToyTV.Disable, toolTip = "Puts a TV in front of you that shows your PC screen. Touch it to click, hold <color=green>grip</color> to move it and use both hands to resize it. Recordings of your headset view will show your desktop.", settings = "Change TV Frame Rate", excludeFromSave = true, legal = true},
                new Module { name = "Fortnite Mods", method =() => CurrentCategoryName = "Fortnite Mods", isTogglable = false, toolTip = "Opens the Fortnite mods.", legal = true},
                new Module { name = "Natural Disasters", aliases = new[] { "Weather", "Storms" }, method =() => CurrentCategoryName = "Natural Disasters", isTogglable = false, toolTip = "Opens the natural disasters.", legal = true},
                new Module { name = "Weapon Mods", method =() => CurrentCategoryName = "Weapon Mods", isTogglable = false, toolTip = "Opens the weapon mods. Only you and your friends see the weapons, and they do nothing to other players.", legal = true},
                new Module { name = "Prop Mods", aliases = new[] { "Toys", "Cardboard Box", "Fishing Rod", "Tool Gun", "Gravity Gloves" }, method =() => CurrentCategoryName = "Prop Mods", isTogglable = false, toolTip = "Opens the prop mods: a cardboard box, a fishing rod, gravity gloves and a tool gun.", legal = true},
                new Module { name = "Monster Mods", method =() => CurrentCategoryName = "Monster Mods", isTogglable = false, toolTip = "Opens the nextbots and monsters. Only you and your friends see them.", legal = true},
                new Module { name = "Gore Mods", aliases = new[] { "Blood", "MonkeRip", "Dismember" }, method =() => CurrentCategoryName = "Gore Mods", isTogglable = false, toolTip = "Opens the gore mods. They are graphic and meant for people 16 and older. Nobody else sees them."},
                new Module { name = "Minecraft Mods", aliases = new[] { "Minecraft", "Block Survival", "Mining", "Voxel" }, method =() => CurrentCategoryName = "Minecraft Mods", isTogglable = false, toolTip = "Opens Minecraft, a block survival game in the maps.", legal = true},
                new Module { name = "Anime Mods", method =() => CurrentCategoryName = "Anime Mods", isTogglable = false, toolTip = "Opens the anime mods. Only you and your friends see them.", legal = true},
                new Module { name = "Minigame Mods", aliases = new[] { "Minigames", "Party Games" }, method =() => CurrentCategoryName = "Minigames", isTogglable = false, toolTip = "Opens the minigames to play with others in the room who have this menu, with bots, or alone." },
                new Module { name = "Table Games", aliases = new[] { "Chess", "Checkers", "Connect Four", "Reversi", "Battleship", "Monopoly", "Uno", "Blackjack", "Poker", "Go Fish", "Deck of Cards", "Board Games", "Card Games", "Bots", "Roulette", "Craps", "Baccarat", "Sic Bo", "Three Card Poker", "Casino War", "Big Six", "Slots", "Slot Machine", "Crash", "Mines", "Plinko", "Dice", "Hi-Lo", "Keno", "Video Poker", "Limbo", "Coin Flip", "Casino", "Digital Casino", "Gambling" }, enableMethod = TableGames.Enable, method = TableGames.Update, disableMethod = TableGames.Disable, toolTip = "Puts a table in front of you to play board, card and casino games on with anyone in the room who has this mod on too. Playing alone? Press <color=green>Bots</color> before you start to add computer players. Hold <color=green>grip</color> to move it, use both hands to resize it, then lock it. Pick pieces up with <color=green>trigger</color>.", settings = "Friends Only Tables", excludeFromSave = true, legal = true},
                new Module { name = "Bring Table Here", method = TableGames.Summon, isTogglable = false, toolTip = "Moves your table from Table Games in front of you.", legal = true},
                new Module { name = "Phone", aliases = new[] { "Smartphone", "Snake", "2048", "Texting", "Minesweeper" }, enableMethod = ToyPhone.Enable, method = ToyPhone.UpdatePhone, disableMethod = ToyPhone.Disable, toolTip = "Gives you a small phone with a camera, music, games, notes and more. People in the room who have this mod on too see it, and you can text, call and play with them. Hold <color=green>grip</color> to pick it up and let go to throw it.", settings = "Change Phone Scale", legal = true},
                new Module { name = "Bring Phone Here", method = ToyPhone.Summon, isTogglable = false, toolTip = "Brings your phone back to you.", legal = true},
                new Module { name = "Flags", displayName = $"Flags {Bracket("green", "G")}", aliases = new[] { "Banner", "Country Flag", "Pride Flag", "Pirate Flag", "White Flag", "Checkered Flag", "Flagpole", "Gorilla Flags" }, enableMethod = FlagMod.Enable, method = FlagMod.Update, disableMethod = FlagMod.Disable, toolTip = "Hold <color=green>grip</color> behind your shoulder to take out a flag, then let go to plant it, throw it or put it on your back. Press <color=green>A</color> or <color=green>X</color> while you hold one to pick another flag. Everyone in the room with Flags on sees it.", settings = "Change Flag Size", legal = true},
                new Module { name = "Flag Picker", aliases = new[] { "Change Flag", "Flag Search", "Favorite Flags" }, method = FlagMod.OpenPicker, isTogglable = false, toolTip = "Opens or closes a board with every flag. Touch one to use it, or click it on desktop.", legal = true},
                new Module { name = "Take Flag", method = FlagMod.TakeOut, isTogglable = false, toolTip = "Puts a flag in your hand. Press <color=green>grip</color> and let go to let go of it.", legal = true},
                new Module { name = "Plant Flag", method = FlagMod.PlantAhead, isTogglable = false, toolTip = "Plants a flag in the ground or wall you are looking at.", legal = true},
                new Module { name = "Throw Flag", method = FlagMod.ThrowAhead, isTogglable = false, toolTip = "Throws a flag where you are looking.", legal = true},
                new Module { name = "Wear Flag", aliases = new[] { "Flag On Back", "Cape" }, method = FlagMod.WearOne, isTogglable = false, toolTip = "Puts a flag on your back.", legal = true},
                new Module { name = "Remove All Flags", method = FlagMod.RemoveAll, isTogglable = false, toolTip = "Removes every flag you have out.", legal = true},

                new Module { name = "Challenge Mode", aliases = new[] { "Every Time I Get Tagged", "Faster Each Tag", "More Realistic Each Tag", "Random Effects" }, enableMethod = ChallengeMode.Enable, method = ChallengeMode.Update, disableMethod = ChallengeMode.Disable, toolTip = "Changes one more thing every time you get tagged, like your speed, your size or how real the game looks.", settings = "Change Challenge Style"},
                new Module { name = "Undo Challenge Step", method = ChallengeMode.Undo, isTogglable = false, toolTip = "Takes back the last change of Challenge Mode."},
                new Module { name = "Reset Challenge", aliases = new[] { "Restart Challenge" }, method = ChallengeMode.Reset, isTogglable = false, toolTip = "Ends every change of Challenge Mode and counts from zero again."},
                new Module { name = "Stream Chat Control", aliases = new[] { "Twitch Plays", "Chat Votes", "Twitch Poll", "YouTube Poll", "Chat Picks Effects", "Crowd Control" }, enableMethod = ChatControl.Enable, method = ChatControl.Update, disableMethod = ChatControl.Disable, toolTip = "Lets viewers in Twitch or YouTube chat vote on the next effect you get. No account is needed.", settings = "Change Chat Control Mode"},

                new Module { name = "Echolocation", enableMethod = Echolocation.Enable, method = Echolocation.Update, disableMethod = Echolocation.Disable, toolTip = "Turns your screen black like a bat. Players are highlighted, and the world around sounds or movement lights up for a moment.", settings = "Change Echolocation Mode"},

                new Module { name = "Force Friend", enableMethod =() => Friending.forceFriendEnabled = true, method = Friending.ForceFriend, disableMethod =() => Friending.forceFriendEnabled = false, toolTip = "Instantly friends anyone standing at the friend machine with you, without them pressing the button."},

                new Module { name = "Upside Down Head", method = Fun.UpsideDownHead, disableMethod = Rig.FixHead, toolTip = "Flips your head upside down on the Z axis."},
                new Module { name = "Backwards Head", method = Fun.BackwardsHead, disableMethod = Rig.FixHead, toolTip = "Rotates your head 180 degrees on the Y axis."},
                new Module { name = "Sideways Head", method = Fun.SidewaysHead, disableMethod = Rig.FixHead, toolTip = "Rotates your head 90 degrees on the Y axis."},

                new Module { name = "Broken Neck", method = Fun.BrokenNeck, disableMethod = Rig.FixHead, toolTip = "Rotates your head 90 degrees on the Z axis."},

                new Module { name = "Head Bang", method = Fun.HeadBang, disableMethod = Rig.FixHead, toolTip = "Bangs your head at the BPM of Paint it Black (159)."},

                new Module { name = "Flip Hands", aliases = new[] { "Fish Arms" }, method = Fun.FlipHands, toolTip = "Swaps your hands, left is right and right is left."},
                new Module { name = "Loud Hand Taps", method = Fun.LoudHandTaps, disableMethod = Fun.FixHandTaps, toolTip = "Makes your hand taps really loud."},
                new Module { name = "Silent Hand Taps", aliases = new[] { "No Hand Taps" }, method = Fun.SilentHandTaps, disableMethod = Fun.FixHandTaps, toolTip = "Makes your hand taps really quiet."},
                new Module { name = "Instant Hand Taps", method =() => References.Tagger.tapCoolDown = 0f, disableMethod =() => References.Tagger.tapCoolDown = 0.33f, toolTip = "Removes the hand tap cooldown."},
                new Module { name = "Instant Lab Doors", enableMethod = Fun.InstantLabDoors, method = Fun.InstantLabDoors, disableMethod = Fun.SlowLabDoors, toolTip = "Makes the stump lab doors open at warp speed.", legal = true},
                new Module { name = "Silent Hand Taps on Tag", aliases = new[] { "No Hand Taps on Tag" }, method = Fun.SilentHandTapsOnTag, disableMethod = Fun.FixHandTaps, toolTip = "Makes your hand taps really quiet when you're tagged, good for ambush."},
                new Module { name = $"Water Splash Hands {Bracket("green", "G")}", method = Fun.WaterSplashHands, toolTip = "Splashes water when holding <color=green>grip</color>.", settings = "Change Splash Size"},
                new Module { name = "Sparkle Hands", displayName = $"Sparkle Hands {Bracket("green", "G")}", method = Fun.SparkleHands, disableMethod = Fun.DisableSparkleHands, toolTip = "Flickers a candy cane in your hands while you hold <color=green>grip</color>, making them sparkle."},
                new Module { name = "Give Water Splash Hands Gun", method = Fun.GiveWaterSplashHandsGun, toolTip = "Gives whoever your hand desires the water splash hands mod.", settings = "Change Splash Size" },

                new Module { name = "Water Splash Walk", method = Fun.WaterSplashWalk, toolTip = "Splashes water whenever you take a step."},
                new Module { name = "Water Splash Aura", method = Fun.WaterSplashAura, toolTip = "Splashes water around you at random positions.", settings = "Change Splash Size"},
                new Module { name = "Orbit Water Splash", method = Fun.OrbitWaterSplash, toolTip = "Splashes water orbitally around you.", settings = "Change Splash Size"},
                new Module { name = "Water Splash Gun", method = Fun.WaterSplashGun, toolTip = "Splashes water wherever your hand desires.", settings = "Change Splash Size"},
                new Module { name = "Water Splash All", method = Fun.WaterSplashAll, isTogglable = false, toolTip = "Splashes water on everyone in the room."},
                new Module { name = "Water Splash On Touch", method = Fun.WaterSplashOnTouch, toolTip = "Splashes water whoever your hand touches.", settings = "Change Splash Size"},

                new Module { name = "Headpats", aliases = new[] { "Head Pats", "Pat", "Petting", "Pet Players", "Gorilla Headpats" }, enableMethod = Headpats.Enable, disableMethod = Headpats.Disable, toolTip = "Stroke someone's head with an open hand to pat them, or look at them and hold <color=green>H</color> on PC. They feel it if they have this menu.", settings = "Disable Being Patted", legal = true},
                new Module { name = "Drawn Spells", displayName = $"Drawn Spells {Bracket("green", "T")}", aliases = new[] { "Magic Wand", "Draw Magic", "Runes", "Wizard", "Arx Fatalis" }, enableMethod = Spells.Enable, method = Spells.Update, disableMethod = Spells.Disable, toolTip = "Hold <color=green>trigger</color> and draw with the wand, or hold <color=green>J</color> and use the mouse on PC. A circle is a shield, a zigzag lightning, a spiral wind and a check mark fire. They push props, dummies and people who have this on.", settings = "Change Wand Hand"},
                new Module { name = "Physical Fingers", aliases = new[] { "Finger Physics", "Finger Collision", "Wrapping Fingers" }, enableMethod =() => PhysicalFingers.On = true, disableMethod =() => PhysicalFingers.On = false, toolTip = "Makes your fingers stop at what they touch, so your hands wrap around things. Only you see it.", legal = true},

                new Module { name = "Render Line Gun", displayName = $"Render Line Gun {Bracket("green", "Balloon")}", method = Fun.RenderLineGun, disableMethod = Fun.StopRenderLine, toolTip = "Renders a line from your hand to wherever your hand desires, showing it for everyone. This requires a balloon."},
                new Module { name = "Render Line Gun Projectile", displayName = $"Render Line Gun {Bracket("green", "Projectile")}", method = Fun.RenderProjectileLineGun, disableMethod = Fun.StopProjectileLine, toolTip = "Renders a line of sparks from your hand to wherever your hand desires, showing it for everyone. This uses the firework projectile."},

                new Module { name = "Confuse Player Gun", method = Fun.ConfusePlayerGun, toolTip = "Makes whoever your hand desires look like they're going crazy by splashing water on their screen."},
                new Module { name = "Confuse All Players", enableMethod = Fun.ConfuseAllPlayers, method = Fun.ConfuseAllPlayersSplash, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Splashes water on everyone's screens, making them look like they're going crazy."},

                new Module { name = "Tinnitus Gun", aliases = new[] { "Ear Rape Gun", "Earrape Gun" }, method = Fun.TinnitusGun, disableMethod = Fun.DisableTinnitus, toolTip = "Plays high pitched noises for whoever your hand desires.", settings = "Change Tinnitus Hertz"},
                new Module { name = "Tinnitus All", aliases = new[] { "Ear Rape All", "Earrape All" }, method = Fun.TinnitusAll, disableMethod = Fun.DisableTinnitus, toolTip = "Plays high pitched noises for everyone in the room.", settings = "Change Tinnitus Hertz"},

                new Module { name = "Overstimulate Gun", method = Fun.OverstimulateGun, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Overstimulates whoever your hand desires."},
                new Module { name = "Overstimulate All", method = Fun.OverstimulateAll, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Overstimulates everyone in the room."},

                new Module { name = "Shutdown Headset Gun", method = Fun.ShutdownHeadsetGun, disableMethod = Fun.DisableTinnitus, toolTip = "Pretends to shut down the headset of whoever your hand desires."},
                new Module { name = "Shutdown Headset All", enableMethod =() => Libraries.Core.Assets.LoadServerSound("Audio/Mods/Fun/shutdown.ogg", clip => Fun.PlayAudio(clip)), method = Fun.ShutdownHeadsetAll, disableMethod = Fun.DisableTinnitus, toolTip = "Pretends to shut down the headset of everyone in the room."},

                new Module { name = "Schizophrenic Gun", method = Fun.SchizophrenicGun, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Makes you disappear for whoever your hand desires."},
                new Module { name = "Reverse Schizophrenic Gun", method = Fun.ReverseSchizophrenicGun, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Makes you only appear for whoever your hand desires."},
                new Module { name = "True Invisible", aliases = new[] { "Invisible Body", "Hide Skin" }, method = Fun.HideRigSkinNoMaster, isTogglable = false, settings = "True Invisible Cosmetics", toolTip = "Hides your rig's body mesh while keeping your cosmetics visible."},
                new Module { name = "True Invisible Cosmetics", enableMethod =() => Fun.trueInvisibleShowCosmetics = true, disableMethod =() => Fun.trueInvisibleShowCosmetics = false, toolTip = "Makes True Invisible show your cosmetics to others again after hiding you."},

                new Module { name = $"Auto Clicker {Bracket("green", "T")}", method = Fun.AutoClicker, toolTip = "Automatically presses  trigger for you when holding <color=green>trigger</color>."},

                new Module { name = "Keyboard Tracker", enableMethod = Fun.EnableKeyboardTracker, method = Fun.KeyboardTracker, disableMethod = Fun.DisableKeyboardTracker, toolTip = "Tracks everyone's keyboard inputs in the lobby."},

                new Module { name = "Tag Sounds", enableMethod = Fun.PreloadTagSounds, method =() => GameModeTagging.enabled = true, disableMethod =() => GameModeTagging.enabled = false, toolTip = "Plays a selection of dramatic sound effects when tagging players. Credits to Wyndigo for the idea."},

                new Module { name = $"Free Camera {Bracket("green", "J")}", postMethod = Fun.Freecam, disableMethod = Fun.DisableFreecam, toolTip = "Exit your own body and fly around to your free will.", legal = true},
                new Module { name = "Third Person Camera", postMethod = Fun.ThirdPersonCamera, disableMethod = Fun.DisableFreecam, toolTip = "Moves your camera to behind your head."},
                new Module { name = "Flip Camera", postMethod = Fun.FlipCamera, disableMethod = Fun.DisableFreecam, toolTip = "Flips your camera 180 degrees."},
                new Module { name = "Camera FOV", postMethod = Fun.CameraFOV, disableMethod = Fun.FixCameraFOV, toolTip = "Changes the FOV of your PC camera.", legal = true, settings = "Change Target FOV"},
                new Module { name = "Speed FOV", aliases = new[] { "Dynamic FOV", "Velocity FOV", "Sprint FOV", "Speed Effect", "Camera Mod FOV" }, enableMethod = SpeedFov.Enable, disableMethod = SpeedFov.Disable, toolTip = "Widens the view on your computer's screen the faster you move. Works with the Camera Mod, Casting Mod and First Person Camera while they follow you.", legal = true, settings = "Change Speed FOV Strength"},
                new Module { name = "Stretchres", aliases = new[] { "Stretched Res", "Stretched Resolution", "4:3" }, postMethod = Fun.Stretchres, disableMethod = Fun.DisableStretchres, toolTip = "Stretches a 4:3 view across your PC window without changing the window size.", legal = true},
                new Module { name = "Low Resolution", aliases = new[] { "800x600", "Low Quality PC" }, enableMethod =() => LowResolution.enabled = true, disableMethod =() => LowResolution.enabled = false, toolTip = "Renders your PC window at a height of 600 pixels, like an 800x600 screen. Your headset is not affected.", legal = true},
                new Module { name = "Spectate Gun", postMethod = Fun.SpectateGun, disableMethod = Fun.DisableFreecam, toolTip = "Lets you see through the eyes of whoever your hand desires."},
                new Module { name = "Spectate Tablet", aliases = new[] { "Spectate Camera", "Camera View", "Tablet View" }, postMethod = LckCamera.SpectateTablet, disableMethod = LckCamera.DisableSpectateTablet, toolTip = "Shows what someone's camera tablet sees while anyone in the room has theirs out."},
                new Module { name = "Spectate Tablet Gun", aliases = new[] { "Spectate Camera Gun" }, postMethod = LckCamera.SpectateTabletGun, toolTip = "Shows what the camera tablet of whoever your hand desires sees."},

                new Module { name = "Nausea", aliases = new[] { "Sick", "Nautious", "Drunk" }, postMethod = Fun.Nausea, disableMethod = Fun.DisableFreecam, toolTip = "Gives you the Nausea effect from Minecraft."},
                new Module { name = "LSD", aliases = new[] { "Drugs", "High" }, method =() => { Color rgb = Color.HSVToRGB(Time.frameCount / 180f % 1f, 1f, 1f); Fun.HueShift(new Color(rgb.r, rgb.g, rgb.b, 0.1f)); }, disableMethod =() => Fun.HueShift(Color.clear), toolTip = "Hue shifts your game to a rainbow color.", legal = true},
                new Module { name = "Jumpscare on Tag", enableMethod = Fun.PreloadJumpscareData, method = Fun.JumpscareOnTag, toolTip = "Gives a 1/2000 chance of a jumpscare happening when getting tagged."},
                new Module { name = "Spam Jumpscare", method = Fun.Jumpscare, toolTip = "Repeatedly jumpscares you.", legal = true},
                new Module { name = "Jumpscare", method = Fun.Jumpscare, isTogglable = false, toolTip = "Jumpscares you.", legal = true},

                new Module { name = "Prioritize Voice Gun", method = Fun.PrioritizeVoiceGun, toolTip = "Prioritizes whoever your hand desires' voice.", legal = true},
                new Module { name = "Deprioritize Voice Gun", method = Fun.DeprioritizeVoiceGun, toolTip = "Deprioritizes whoever your hand desires' voice.", legal = true},
                new Module { name = "Reset Voice", isTogglable = false, method = Fun.ResetVoiceAll, toolTip = "Resets everyones voice back to normal.", legal = true},
                new Module { name = "Proximity Chat", aliases = new[] { "Realistic Proximity Chat" }, method = Fun.ProximityChat, disableMethod = Fun.DisableProximityChat, toolTip = "Makes voices fade out the further away people are.", legal = true, settings = "Change Proximity Chat Range"},
                new Module { name = "Player Volumes", aliases = new[] { "Voice Volume", "Volume Mixer", "Remember Volume", "Loud Player", "Quiet Player" }, method = PlayerVolumes.Update, disableMethod = PlayerVolumes.Disable, toolTip = "Plays everyone at the volume you gave them in Change Player Volumes.", legal = true},
                new Module { name = "Change Player Volumes", method = PlayerVolumes.Open, isTogglable = false, toolTip = "Opens a volume slider for each player in the room, from silent to three times as loud.", legal = true},
                new Module { name = "Forget Player Volumes", method =() => Prompt("Are you sure you want to forget the volume of every player?", ("Yes", PlayerVolumes.Forget), ("No", null)), isTogglable = false, toolTip = "Puts everyone you gave a volume back to normal.", legal = true},
                new Module { name = "Room Acoustics", aliases = new[] { "Reverb", "Cave Echo", "Muffled Voices", "Occlusion", "Sound Physics", "Underwater Sound" }, enableMethod = RoomAcoustics.Enable, method = RoomAcoustics.Update, disableMethod = RoomAcoustics.Disable, toolTip = "Makes voices and hand taps echo in caves and sound dull through walls and under water.", legal = true, settings = "Change Room Acoustics Strength"},
                new Module { name = $"Fidget Spinner {Bracket("green", "G")}", method = Fun.FidgetSpinner, disableMethod = Fun.DisableFidgetSpinner, toolTip = "Hold <color=green>grip</color> to hold a fidget spinner and <color=green>trigger</color> to spin it."},
                new Module { name = "Magic 8 Ball", method = Fun.MagicEightBall, isTogglable = false, toolTip = "Answers your question.", legal = true},
                new Module { name = "Roll Dice", method = Fun.RollDice, isTogglable = false, toolTip = "Rolls two dice.", legal = true},
                new Module { name = "Flip Coin", method = Fun.FlipCoin, isTogglable = false, toolTip = "Flips a coin.", legal = true},

                new Module { name = "Mute Gun", method = Fun.MuteGun, toolTip = "Mutes or unmutes whoever your hand desires.", legal = true},
                new Module { name = "Mute All", method = Fun.MuteAll, disableMethod = Fun.UnmuteAll, toolTip = "Mutes everyone in the room.", legal = true},
                new Module { name = "Mute All TVs", method = Fun.MuteAllTVs, disableMethod = Fun.UnmuteAllTVs, toolTip = "Mutes every TV screen in the map."},
                new Module { name = "Hide Weather Text", method = Fun.HideWeatherText, disableMethod = Fun.ShowWeatherText, toolTip = "Hides the weather controls text on the scoreboard."},

                new Module { name = "Join Ghost Code", method = MiscMap.JoinGhostCode, isTogglable = false, toolTip = "Joins a random ghost code room."},
                new Module { name = "Complete Scavenger Hunt", method = MiscMap.CompleteScavengerHunt, isTogglable = false, toolTip = "Completes the current active scavenger hunt."},
                new Module { name = "Complete MonkeBiz Quests", method = MiscMap.CompleteMonkeBizQuests, isTogglable = false, toolTip = "Completes all of the MonkeBiz quests for you."},
                new Module { name = "Normal Voxel Dig Gun", method = MiscMap.NormalVoxelDigGun, isTogglable = false, toolTip = "Digs voxels wherever your hand desires in a normal radius."},
                new Module { name = "Big Voxel Dig Gun", method = MiscMap.BigVoxelDigGun, isTogglable = false, toolTip = "Digs voxels wherever your hand desires in a big radius."},
                new Module { name = "Big Mining Radius", enableMethod = MiscMap.BigMiningRadius, disableMethod = MiscMap.DisableBigMiningRadius, toolTip = "Makes the mining pickaxe dig voxels in a big radius."},
                new Module { name = "Auto Big Snowballs", method = MiscMap.AutoBigSnowballs, toolTip = "Pick up a snowball and instantly make it big.", settings = "Change Snowball Size"},
                new Module { name = "Snowball Forest Ground", enableMethod = MiscMap.SnowballForestGround, disableMethod = MiscMap.DisableSnowballForestGround, toolTip = "Be able to pick up snowballs from the forest ground."},
                new Module { name = "Kill All GhostReactor Enemies", method = MiscMap.KillAllGhostReactorEnemies, isTogglable = false, toolTip = "Kills all the enemies in ghost reactor, only for you."},
                new Module { name = "Grab GhostReactor Cores", method = MiscMap.GrabGhostReactorCores, toolTip = "Grabs cores for the ghost reactor when holding <color=green>grip</color>."},
                new Module { name = "Grab GhostReactor Seeds", method = MiscMap.GrabGhostReactorSeeds, toolTip = "Grabs seeds for the ghost reactor when holding <color=green>grip</color>."},

                new Module { name = "Report Gun", method = Fun.ReportGun, toolTip = "Reports whoever your hand desires for cheating."},
                new Module { name = "Automatic Reporting", enableMethod = Fun.EnableAutoReporting, method = Fun.AutoReporting, disableMethod = Fun.DisableAutoReporting, toolTip = "Reports anyone in the room that is on the community report list." },
                new Module { name = "Report All", method = Fun.ReportAll, isTogglable = false, toolTip = "Reports everyone in the room for cheating."},

                new Module { name = "Trigger Anti Report Gun", method = Fun.TriggerAntiReportGun, toolTip = "Triggers whoever your hand desires' anti report if enabled."},
                new Module { name = "Trigger Anti Report All", method = Fun.TriggerAntiReportAll, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Triggers everyone in the room's anti report if enabled."},
                new Module { name = "Trigger Anti Report on Join", enableMethod =() => Fun.TriggerAntiReportOnJoin(true), disableMethod =() => Fun.TriggerAntiReportOnJoin(false), toolTip = "Triggers players' anti report if enabled when they join your room."},
                new Module { name = "Trigger Anti Report All on Room Join", enableMethod =() => Fun.TriggerAntiReportOnRoomJoin(true), disableMethod =() => Fun.TriggerAntiReportOnRoomJoin(false), toolTip = "Triggers everyone in the room's anti report if enabled."},
                new Module { name = "Bypass Anti Report", method = Fun.BypassAntiReport, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Bypasses anti report mods when reporting players."},

                new Module { name = "Break Mod Checkers", enableMethod = Fun.BreakModCheckers, disableMethod = Safety.BypassModCheckers, toolTip = "Tells players using mod checkers that you have every mod possible."},
                new Module { name = "Custom Mod Spoofer", method = Fun.CustomModSpoofer, isTogglable = false, toolTip = "Make mod checkers see only what you allow."},

                new Module { name = "Mute DJ Sets", method = Fun.MuteDJSets, disableMethod = Fun.UnmuteDJSets, toolTip = "Mutes every DJ set so you don't have to hear the worst music known to man."},
                new Module { name = "Infinite Dreidel", method =() => Dreidels.enabled = true, disableMethod =() => Dreidels.enabled = false, toolTip = "Makes the dreidel cosmetic spin forever."},

                new Module { name = "Disable Pitch Scaling", method = Fun.DisablePitchScaling, disableMethod = Fun.EnablePitchScaling, toolTip = "Disables the pitch effects on players' voices when they are a different scale."},
                new Module { name = "Disable Mouth Movement", method = Fun.DisableMouthMovement, disableMethod = Fun.EnableMouthMovement, toolTip = "Disables your mouth from moving."},

                new Module { name = $"Get Bracelet {Bracket("green", "G")}", method =() => Fun.GetBracelet(true), toolTip = "Gives you a party bracelet without needing to be in a party."},
                new Module { name = $"Spam Bracelet {Bracket("green", "G")}", method = Fun.BraceletSpam, toolTip = "Spams the party bracelet on and off."},

                new Module { name = "Rainbow Bracelet", method = Fun.RainbowBracelet, disableMethod = Fun.RemoveRainbowBracelet, toolTip = "Gives you a rainbow party bracelet."},

                new Module { name = $"Quest Noises {Bracket("green", "T")}", method = Fun.QuestNoises, toolTip = "Makes noises at the quest machine in city when holding <color=green>trigger</color>."},
                new Module { name = $"Sparkly Rig", method = Fun.SparklyRig, toolTip = "Makes your rig sparkle."},
                new Module { name = "Max Quest Score", method = Fun.MaxQuestScore, toolTip = "Gives you the maximum quest score in the game (99999)."},
                new Module { name = "Custom Quest Score", method = Fun.CustomQuestScore, toolTip = "Gives you a custom quest score. You can change this in the settings.", settings = "Change Custom Quest Score"},

                new Module { name = "Matchmaking Tier Spoof", method =() => Fun.SpoofRank(true, Fun.targetRank), disableMethod =() => Fun.SpoofRank(false), toolTip = "Spoofs your rank for competitive lobbies, letting you join higher or lower lobbies."},
                new Module { name = "Player Platform Spoof", method = Fun.SpoofPlayerPlatform, disableMethod = Fun.RestorePlayerPlatform, toolTip = "Changes the platform in your custom properties to Quest." },
                new Module { name = "Matchmaking Platform Spoof", method =() => Fun.SpoofPlatform(true, "Quest"), disableMethod =() => Fun.SpoofPlatform(false), toolTip = "Spoofs your platform for competitive lobbies, letting you join quest lobbies."},

                new Module { name = "Badge Tier Spoof", method = Fun.SpoofBadge, disableMethod =() => RankedProgression.enabled = false, toolTip = "Spoofs your competitive badge, showing that you have a higher rank than you really do.", settings = "Change Badge Tier"},
                new Module { name = "Ignore Friend Privacy", method =() => FriendCards.enabled = true, disableMethod =() => FriendCards.enabled = false, toolTip = "Allows you to join friends that have their privacy setting set to private."},

                new Module { name = "Flood Developer Messages", method = Fun.EnableFloodDeveloperMessages, disableMethod = Fun.DisableFloodDeveloperMessages, toolTip = "Repeatedly submits developer messages to flood the report queue."},
                new Module { name = "Flood Logs Gun", method = Fun.FloodLogsGun, toolTip = "Floods whoever your hand desires's client logs."},
                new Module { name = "Flood Logs All", method = Fun.FloodLogsAll, toolTip = "Floods everyone in the room's client logs."},

                new Module { name = "Custom Virtual Stump Video", enableMethod = Fun.CustomVirtualStumpVideo, disableMethod = Fun.DisableCustomVirtualStumpVideo, toolTip = "Plays a video by the virtual stump VR headset in stump."},

                new Module { name = "Slingshot Self", clientSided = true, enableMethod =() => Fun.SlingshotSelf(), disableMethod =() => Fun.SlingshotSelf(false), toolTip = "Gives you a client sided slingshot."},
                new Module { name = "Angry Birds", enableMethod =() => ProjectileLaunch.enabled = true, method = Fun.AngryBirdsSounds, disableMethod =() => ProjectileLaunch.enabled = false, toolTip = "Flings you in whatever direction your slingshot's projectiles are heading."},

                new Module { name = "Projectile Range", method = Fun.ProjectileRange, toolTip = "Increases the hitbox scale of your projectiles."},

                new Module { name = "Rainbow Held Projectile", enableMethod = Projectile.HookProjectileColors, method =() => Fun.projHookColor = Color.HSVToRGB(Time.frameCount / 180f % 1f, 1f, 1f), disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Changes your projectile's color to be rainbow"},
                new Module { name = "Flash Held Projectile", enableMethod = Projectile.HookProjectileColors, method =() => Fun.projHookColor = Time.time % 0.2f > 0.1f ? Color.white : Color.black, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Changes your projectile's color to be rainbow"},
                new Module { name = "Strobe Held Projectile", enableMethod = Projectile.HookProjectileColors, method =() => Fun.projHookColor = RandomColor(), disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Changes your projectile's color to be rainbow"},
                new Module { name = "Custom Held Projectile", enableMethod = Projectile.HookProjectileColors, method =() => Fun.projHookColor = new Color(Fun.red / 10f, Fun.green / 10f, Fun.blue / 10f), disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Changes your projectile's color to be whatever your custom projectile color is set to in the projectile settings."},

                new Module { name = "Entity Reach", method =() => EntityGrabbing.enabled = true, disableMethod =() => EntityGrabbing.enabled = false, toolTip = "Gives you the ability to grab entities from farther away in the horror map." },

                new Module { name = "Infinite Prop Distance", method =() => Fun.SetPropDistanceLimit(float.MaxValue), disableMethod =() => Fun.SetPropDistanceLimit(0.35f), toolTip = "Removes the distance limit of props in the prop hunt map." },
                new Module { name = "Prop Noclip", method =() => PropHuntFollower.enabled = true, disableMethod =() => PropHuntFollower.enabled = false, toolTip = "Allows you to put props in walls in the prop hunt map." },

                new Module { name = "Spaz Tool Stations", method = Fun.SpazToolStations, toolTip = "Spazzes out the tool purchase stations in the horror map." },
                new Module { name = "Purchase All Tool Stations", method = Fun.PurchaseAllToolStations, toolTip = "Makes every tool purchase station force purchase in the horror map." },

                new Module { name = "Spaz All Moles", method = Fun.SpazMoleMachines, toolTip = "Gives the moles a seizure."},
                new Module { name = "Auto Start Moles", method = Fun.AutoStartMoles, toolTip = "Automatically starts the mole games."},
                new Module { name = "Auto Hit Moles", method =() => Fun.AutoHitMoleType(false), toolTip = "Hits all of the moles automatically."},
                new Module { name = "Auto Hit Hazards", method =() => Fun.AutoHitMoleType(true), toolTip = "Hits all of the hazards automatically."},

                new Module { name = "Disable Mining Cooldown", enableMethod = ()=> Fun.DisableMiningCooldown(false), disableMethod =() => Fun.DisableMiningCooldown(true), toolTip = "Remove the cooldown on your pickaxe for mining."},
                new Module { name = "Instant Mining", enableMethod = ()=> Fun.StationaryMining(true), disableMethod =() => Fun.StationaryMining(false), toolTip = "Be able to mine by swinging your pickaxe at any speed."},

                // Former Master Mods
                new Module { master = true, name = "Material Self", method =() => { if (!(Time.time > Master.materialDelay)) return; Master.MaterialTarget(References.LocalRig); Master.materialDelay = Time.time + 0.1f; }, toolTip = "Flashes the materials of yourself."},
                new Module { master = true, name = "Material Gun", method = Master.MaterialGun, toolTip = "Flashes the materials of whoever your hand desires."},
                new Module { master = true, name = "Material All", method = Master.MaterialAll, toolTip = "Flashes the materials of everyone in the room."},
                new Module { master = true, name = "Grey Screen Gun", method = ()=> Master.ActivateGreyZoneGun(true), disableMethod =() => ViewSerialization.OverrideSerialization = null,  toolTip = "Makes whoever your hand desires' screen grey." },
                new Module { master = true, name = "Fix Screen Gun", aliases = new[] { "Ungrey Screen Gun" }, method = ()=> Master.ActivateGreyZoneGun(false), toolTip = "Makes whoever your hand desires' screen normal again." },
                new Module { master = true, name = "Grey Screen All", enableMethod = ()=> Master.ActivateGreyZone(true), disableMethod =() => Master.ActivateGreyZone(false), toolTip = "Makes everyone's screen grey." },
                new Module { master = true, name = "Spaz Grey Screen Gun", method = Master.SpazGreyZoneGun, disableMethod = () => ViewSerialization.OverrideSerialization = null, toolTip = "Makes whoever your hand desires' screen flash grey." },
                new Module { master = true, name = "Spaz Grey Screen All", method = Master.SpazGreyZone, disableMethod =() => Master.ActivateGreyZone(false), toolTip = "Makes everyone's screen flash grey." },
                new Module { master = true, name = "Grey Zone Lock", method = Master.GreyZoneLock, disableMethod = Master.DisableGreyZoneLock, toolTip = "Keeps the grey zone event running forever at night time with normal gravity. Requires master client." },
                new Module { master = true, name = "Spaz Prop Hunt", method = Master.SpazPropHunt, toolTip = "Repeatedly starts and ends the prop hunt gamemode."},
                new Module { master = true, name = "Spaz Prop Hunt Objects", method = Master.SpazPropHuntObjects, toolTip = "Repeatedly randomizes everyone's selected object in the prop hunt gamemode."},
                new Module { master = true, name = "Invincibility", method = Master.Invincibility, toolTip = "Makes you unable to die in the ghost reactor."},
                new Module { master = true, name = "Unlock Driver", method =() => Master.DriverStatus(false), isTogglable = false, toolTip = "Unlocks the driver in the virtual stump."},
                new Module { master = true, name = "Become Driver", method =() => Master.DriverStatus(true), isTogglable = false, toolTip = "Makes you the driver in the virtual stump."},
                new Module { master = true, name = "Spaz Driver", method = Master.SpazDriver, isTogglable = true, toolTip = "Spaz makes and unmakes you the driver in the virtual stump."},
                new Module { master = true, name = "Become Driver Gun", method =() => Master.DriverStatusGun(true), isTogglable = true, toolTip = "Makes whoever your hand desires the driver in the virtual stump."},
                new Module { master = true, name = "Unlock Driver Gun", method =() => Master.DriverStatusGun(false), isTogglable = true, toolTip = "Unlocks the driver for whoever your hand desires in the virtual stump."},
                new Module { master = true, name = "Spaz Driver Gun", method = Master.SpazDriverStatusGun, isTogglable = true, toolTip = "Spaz makes and unmakes whoever your hand desires the driver in the virtual stump."},
                new Module { master = true, name = "Move Player Forwards Gun", method = Master.MovePlayerForwardsGun, toolTip = "Pushes whoever your hand desires forwards using the guardian launch."},
                new Module { master = true, name = "Move Player Backwards Gun", method = Master.MovePlayerBackwardsGun, toolTip = "Pushes whoever your hand desires backwards using the guardian launch."},
                new Module { master = true, name = "Move Player Upwards Gun", method = Master.MovePlayerUpwardsGun, toolTip = "Pushes whoever your hand desires upwards using the guardian launch."},
                new Module { master = true, name = "Move Player Random Gun", method = Master.MovePlayerRandomGun, toolTip = "Pushes whoever your hand desires in a random direction using the guardian launch."},
                new Module { master = true, name = $"Move Player Controllable {Bracket("green", "T")}", method = Master.MovePlayerControllable, toolTip = "Pushes the closest player around with your joystick when holding <color=green>trigger</color>, using the guardian launch."},
                new Module { master = true, name = $"Bonk Sound Spam {Bracket("green", "G")}", method =() => Master.SoundSpam(4), toolTip = "Plays the bonk sound when holding <color=green>grip</color>." },
                new Module { master = true, name = $"Count Sound Spam {Bracket("green", "G")}", method =() => Master.SoundSpam(1), toolTip = "Plays the count sound when holding <color=green>grip</color>." },
                new Module { master = true, name = $"Brawl Count Sound Spam {Bracket("green", "G")}", method =() => Master.SoundSpam(6), toolTip = "Plays the brawl count sound when holding <color=green>grip</color>." },
                new Module { master = true, name = $"Brawl Start Sound Spam {Bracket("green", "G")}", method =() => Master.SoundSpam(7), toolTip = "Plays the brawl start sound when holding <color=green>grip</color>." },
                new Module { master = true, name = $"Tag Sound Spam {Bracket("green", "G")}", method =() => Master.SoundSpam(0), toolTip = "Plays the tag sound when holding <color=green>grip</color>." },
                new Module { master = true, name = $"Round End Sound Spam {Bracket("green", "G")}", method =() => Master.SoundSpam(2), toolTip = "Plays the round end sound when holding <color=green>grip</color>." },
                new Module { master = true, name = "Slow Self", method = Master.SlowSelf, isTogglable = false, toolTip = "Forces tag freeze on yourself." },
                new Module { master = true, name = "Slow Gun", method = Master.SlowGun, toolTip = "Forces tag freeze on whoever your hand desires." },
                new Module { master = true, name = "Slow All", method = Master.SlowAll, toolTip = "Forces tag freeze on everyone in the the room." },
                new Module { master = true, name = "Slow Aura", method = Master.SlowAura, toolTip = "Forces tag freeze on players nearby you."},
                new Module { master = true, name = "Slow On Touch", method = Master.SlowOnTouch, toolTip = "Forces tag freeze on whoever you touch."},
                new Module { master = true, name = "Vibrate Self", method = Master.VibrateSelf, isTogglable = false, toolTip = "Makes your controllers vibrate." },
                new Module { master = true, name = "Vibrate Gun", method = Master.VibrateGun, toolTip = "Makes whoever your hand desires' controllers vibrate." },
                new Module { master = true, name = "Vibrate All", method = Master.VibrateAll, toolTip = "Makes everyone in the the room's controllers vibrate." },
                new Module { master = true, name = "Vibrate Aura", method = Master.VibrateAura, toolTip = "Makes players nearby you controllers vibrate."},
                new Module { master = true, name = "Vibrate On Touch", method = Master.VibrateOnTouch, toolTip = "Makes whoever you touch controllers vibrate."},
            },

            ["Music Mods"] = new[]
            {
                new Module { name = "Exit Music Mods", method =() => CurrentCategoryName = "Fun Mods", isTogglable = false, toolTip = "Returns you back to the fun mods.", legal = true},

                new Module { name = "Boombox", displayName = $"Boombox {Bracket("green", "G")}", aliases = new[] { "Radio", "Cassette Player", "Music Player", "Speaker", "MP3 Player" }, enableMethod = Boombox.Enable, method = Boombox.Update, disableMethod = Boombox.Disable, toolTip = "Gives you a radio that plays your music folder. Hold <color=green>grip</color> to carry it and press its buttons with a finger. Friends with this mod hear it if they have the same file.", settings = "Change Boombox Volume", legal = true},
                new Module { name = "Bring Boombox Here", method = Boombox.Summon, isTogglable = false, toolTip = "Puts the Boombox in front of you.", legal = true},
                new Module { name = "Open Music Folder", method = MusicFiles.OpenFolder, isTogglable = false, toolTip = "Opens the folder for mp3, ogg and wav files. Songs in your MIDI and Windows music folders are found too.", legal = true},
                new Module { name = "Reload Music", method = MusicFiles.Scan, isTogglable = false, toolTip = "Looks for new songs in your music folders.", legal = true},
                ButtonHelper.CreateNumeric("Change Boombox Volume", 0, 20, 12, v => Boombox.Volume = v / 20f, v => v * 5 + "%", "Changes how loud every Boombox is for you.", legal: true),
                new Module { name = "Mute Other Boomboxes", enableMethod =() => Boombox.MuteOthers = true, disableMethod =() => Boombox.MuteOthers = false, toolTip = "Only plays your own Boombox.", legal = true},

                new Module { name = "Band Kit", displayName = $"Band Kit {Bracket("green", "T")}", aliases = new[] { "Drums", "Drum Kit", "Theremin", "Guitar", "Instrument", "Drumsticks" }, enableMethod = BandKit.Enable, method = BandKit.Update, disableMethod = BandKit.Disable, toolTip = "Gives you drums, a theremin or a guitar to play by hand. Hit the drums with the sticks and press <color=green>trigger</color> for the kick. Move the kit with <color=green>grip</color> on the orange bar.", settings = "Change Band Instrument", legal = true},
                new Module { name = "Bring Band Kit Here", method = BandKit.Summon, isTogglable = false, toolTip = "Puts your instrument in front of you.", legal = true},
                ButtonHelper.Create("Change Band Instrument", () => BandKit.Names, 0, BandKit.ChangeInstrument, "Changes what you play with Band Kit. Guitar: slide one hand along the neck for the chord and strum with the other. Theremin: one hand is the pitch and the other the volume.", legal: true),
                ButtonHelper.Create("Change Guitar Key", () => BandKit.KeyNames, 7, BandKit.ChangeKey, "Changes which chords are on the neck of the guitar.", legal: true),
                ButtonHelper.CreateNumeric("Change Band Volume", 0, 10, 7, v => BandKit.Volume = v / 10f, v => v * 10 + "%", "Changes how loud the instruments of Band Kit are for you.", legal: true),
                new Module { name = "Left Handed Band", enableMethod =() => BandKit.ChangeSide(true), disableMethod =() => BandKit.ChangeSide(false), toolTip = "Swaps the hands for the guitar and the theremin.", legal = true},
                new Module { name = "Band Hand Taps", aliases = new[] { "Network Band Kit" }, enableMethod =() => BandKit.HandTaps = true, disableMethod =() => BandKit.HandTaps = false, toolTip = "Also sends your Band Kit notes as hand tap sounds so everyone hears them. Fast notes are left out, like with the MIDI Player."},

                new Module { name = "Rhythm Blades", aliases = new[] { "Beat Saber", "Rhythm Game", "Block Cutting" }, enableMethod = RhythmBlades.Enable, method = RhythmBlades.Update, disableMethod = RhythmBlades.Disable, toolTip = "Cut the blocks that fly at you in time with a MIDI song, in the direction of their arrow. The orange blade is your left hand.", settings = "Change Blade Audio Offset", legal = true},
                new Module { name = "Bring Rhythm Blades Here", method = RhythmBlades.Summon, isTogglable = false, toolTip = "Puts the song list of Rhythm Blades in front of you.", legal = true},
                ButtonHelper.CreateNumeric("Change Blade Audio Offset", -30, 30, 0, v => RhythmBlades.Offset = v / 100f, v => v * 10 + " ms", "Moves the blocks to match your headset. Go up if you hear the notes after the blocks reach you.", legal: true),
                ButtonHelper.Create("Change Rhythm Difficulty", () => RhythmMap.Names, 1, RhythmBlades.ChangeDifficulty, "Changes how many blocks Rhythm Blades makes.", legal: true),
                ButtonHelper.Create("Change Rhythm Blade", () => RhythmBlades.BladeNames, 0, RhythmBlades.ChangeBlade, "Changes what you cut the blocks with.", legal: true),
                ButtonHelper.CreateNumeric("Change Rhythm Blades Volume", 0, 10, 6, v => RhythmBlades.Volume = v / 10f, v => v * 10 + "%", "Changes how loud the songs of Rhythm Blades are.", legal: true),

                new Module { name = "Karaoke Screen", displayName = $"Karaoke Screen {Bracket("green", "G")}", aliases = new[] { "Sing Along", "Singing Game", "Lyrics Screen", "SingStar" }, enableMethod = KaraokeScreen.Enable, method = KaraokeScreen.Update, disableMethod = KaraokeScreen.Disable, toolTip = "Shows the words of the song from a Boombox or your music player on a big screen, with a mark for your voice and points. Move it with <color=green>grip</color> on the orange bar.", legal = true},
                new Module { name = "Bring Karaoke Screen Here", method = KaraokeScreen.Summon, isTogglable = false, toolTip = "Puts your Karaoke Screen in front of you.", legal = true},

                new Module { name = "Music Ducking", aliases = new[] { "Lower Music When Talking", "Quieter Music", "Auto Volume" }, enableMethod = MusicDuck.Enable, method = MusicDuck.Update, disableMethod = MusicDuck.Disable, toolTip = "Turns down the Boombox and the music and video players on your PC while someone near you talks.", settings = "Change Ducking Volume", legal = true},
                ButtonHelper.CreateNumeric("Change Ducking Volume", 0, 9, 3, v => MusicDuck.Quiet = v / 10f, v => v * 10 + "%", "Changes how loud your music stays while someone talks.", legal: true),
                ButtonHelper.CreateNumeric("Change Ducking Range", 2, 40, 10, v => MusicDuck.Range = v, v => v + "m", "Changes how close someone has to be to turn your music down.", legal: true),

                new Module { name = "Friends Only Music", enableMethod =() => MusicNet.FriendsOnly = true, disableMethod =() => MusicNet.FriendsOnly = false, toolTip = "Only shows your music mods to your friends, and only shows you theirs.", legal = true},
            },

            ["Weapon Mods"] = new[]
            {
                new Module { name = "Exit Weapon Mods", method =() => CurrentCategoryName = "Fun Mods", isTogglable = false, toolTip = "Returns you back to the fun mods.", legal = true},

                new Module { name = "Weapon Sandbox", displayName = $"Weapon Sandbox {Bracket("green", "G")}", aliases = new[] { "Guns", "Toy Weapons", "Bow", "Throwing Hammer", "Boomerang" }, enableMethod = ToyHolder.Enable, method = ToyHolder.Update, disableMethod = ToyHolder.Disable, toolTip = "Hold <color=green>grip</color> to hold a toy weapon and <color=green>trigger</color> to use it. <color=green>B or Y</color> switches weapon and <color=green>A or X</color> reloads or sets off charges. Only you see it.", settings = "Change Right Weapon", legal = true},
                ButtonHelper.Create("Change Right Weapon", () => ToyArsenal.Names, 1, index => ToyHolder.RightWeapon = index, "Changes the weapon in your right hand.", legal: true),
                ButtonHelper.Create("Change Left Weapon", () => ToyArsenal.Names, 0, index => ToyHolder.LeftWeapon = index, "Changes the weapon in your left hand.", legal: true),
                new Module { name = "Endless Ammo", enableMethod =() => ToyHolder.EndlessAmmo = true, disableMethod =() => ToyHolder.EndlessAmmo = false, toolTip = "Weapons from the Weapon Sandbox never have to reload.", legal = true},

                new Module { name = "Spawn Shooting Range", method =() => ToyHolder.Place(ToyProp.SpawnRange), isTogglable = false, toolTip = "Puts targets, dummies and bottles in front of you. The targets give points.", legal = true},
                new Module { name = "Spawn Target", method =() => ToyHolder.Place(() => ToyProp.SpawnAhead(ToyProp.Kind.Target)), isTogglable = false, toolTip = "Puts a target in front of you that gives points.", legal = true},
                new Module { name = "Spawn Dummy", method =() => ToyHolder.Place(() => ToyProp.SpawnAhead(ToyProp.Kind.Dummy)), isTogglable = false, toolTip = "Puts a training dummy in front of you.", legal = true},
                new Module { name = "Remove Dummies", method =() => ToyProp.Clear(ToyProp.Kind.Dummy), isTogglable = false, toolTip = "Removes every training dummy.", legal = true},
                new Module { name = "Spawn Crate", method =() => ToyHolder.Place(() => ToyProp.SpawnAhead(ToyProp.Kind.Crate)), isTogglable = false, toolTip = "Puts a wooden crate in front of you.", legal = true},
                new Module { name = "Spawn Barrel", method =() => ToyHolder.Place(() => ToyProp.SpawnAhead(ToyProp.Kind.Barrel)), isTogglable = false, toolTip = "Puts an explosive barrel in front of you.", legal = true},
                new Module { name = "Spawn Bottle", method =() => ToyHolder.Place(() => ToyProp.SpawnAhead(ToyProp.Kind.Bottle)), isTogglable = false, toolTip = "Puts a glass bottle in front of you.", legal = true},
                new Module { name = "Spawn Tank", method =() => ToyHolder.Place(ToyTank.Spawn), isTogglable = false, toolTip = "Puts a tank in front of you. Hold <color=green>grip</color> at the hatch to climb in, drive with the left joystick, aim with your right hand, shoot with <color=green>trigger</color> and get out with <color=green>B or Y</color>. Your friends see the tank, and everyone else only sees your gorilla move along.", legal = false},
                new Module { name = "Remove Tank", method = ToyTank.Remove, isTogglable = false, toolTip = "Removes your tank.", legal = true},
                new Module { name = "Clear Weapon Props", method = ToyProp.Clear, isTogglable = false, toolTip = "Removes every target, dummy, crate, barrel and bottle.", legal = true}
            },

            ["Monster Mods"] = new[]
            {
                new Module { name = "Exit Monster Mods", method =() => CurrentCategoryName = "Fun Mods", isTogglable = false, toolTip = "Returns you back to the fun mods.", legal = true},

                new Module { name = "Monster Flashlight", displayName = $"Monster Flashlight {Bracket("green", "LT")}", enableMethod = ToyFlashlight.Enable, method = ToyFlashlight.Update, disableMethod = ToyFlashlight.Disable, toolTip = "Puts a flashlight in your left hand that some monsters do not like. Press <color=green>left trigger</color> to turn it on or off.", legal = true},

                ButtonHelper.Create("Change Nextbot", ToyNextbot.Names, 0, index => ToyNextbot.Chosen = index, "Changes which nextbot is spawned. Images in the Nextbots folder show up here.", legal: true),
                new Module { name = "Spawn Nextbot", method = ToyNextbot.SpawnChosen, isTogglable = false, toolTip = "Spawns the chosen nextbot, which hunts you and your friends. Only you and your friends see it.", settings = "Change Nextbot", legal = true},
                new Module { name = "Spawn Random Nextbot", method = ToyNextbot.SpawnRandom, isTogglable = false, toolTip = "Spawns a random nextbot, which hunts you and your friends. Only you and your friends see it.", legal = true},
                new Module { name = "Remove Nextbots", method = ToyHunters.RemoveAll<ToyNextbot>, isTogglable = false, toolTip = "Removes every nextbot.", legal = true},
                new Module { name = "Open Nextbot Folder", method = ToyNextbot.OpenFolder, isTogglable = false, toolTip = "Opens the folder for your own nextbots. Put a PNG, JPG or GIF in it, and a sound with the same name if you want one.", legal = true},

                new Module { name = "Spawn Zombie Pack", method =() => ToyMonster.SpawnOrTell(ToyMonsterKind.Zombies), isTogglable = false, toolTip = "Spawns a pack of zombie gorillas that surround you or a friend. Only you and your friends see them.", legal = true},
                new Module { name = "Spawn Watcher", method =() => ToyMonster.SpawnOrTell(ToyMonsterKind.Watcher), isTogglable = false, toolTip = "Spawns a tall figure that comes closer when you look away. Hold a flashlight on it to send it off. Only you and your friends see it.", legal = true},
                new Module { name = "Spawn Ceiling Dropper", method =() => ToyMonster.SpawnOrTell(ToyMonsterKind.Dropper), isTogglable = false, toolTip = "Spawns a crawler that waits on the ceiling and drops when you walk under it. Only you and your friends see it.", legal = true},
                new Module { name = "Spawn Brute", method =() => ToyMonster.SpawnOrTell(ToyMonsterKind.Brute), isTogglable = false, toolTip = "Spawns a giant gorilla that charges at you. Only you and your friends see it.", legal = true},
                new Module { name = "Spawn Statue", method =() => ToyMonster.SpawnOrTell(ToyMonsterKind.Statue), isTogglable = false, toolTip = "Spawns a statue that only moves while you are not looking at it. Only you and your friends see it.", legal = true},
                new Module { name = "Remove Monsters", method = ToyHunters.RemoveAll<ToyMonster>, isTogglable = false, toolTip = "Removes every monster.", legal = true}
            },

            ["Minecraft Mods"] = new[]
            {
                new Module { name = "Exit Minecraft Mods", method =() => CurrentCategoryName = "Fun Mods", isTogglable = false, toolTip = "Returns you back to the fun mods.", legal = true},

                new Module { name = "Minecraft", aliases = new[] { "Block Survival", "Mining", "Crafting" }, enableMethod = VbGame.Enable, method = VbGame.Update, disableMethod = VbGame.Disable, toolTip = "Dig with <color=green>right trigger</color>, place and use with <color=green>right grip</color>, and change slots with <color=green>left joystick</color>.", legal = true},
                new Module { name = "Minecraft Creative", enableMethod =() => VbPlayer.Creative = true, disableMethod =() => VbPlayer.Creative = false, toolTip = "Gives you every block, and nothing hurts you in Minecraft.", legal = true},
                new Module { name = "Minecraft Keep Inventory", aliases = new[] { "Keep Items" }, enableMethod =() => VbPlayer.KeepInventory = true, disableMethod =() => VbPlayer.KeepInventory = false, toolTip = "Keeps your items and levels when you die in Minecraft.", legal = true},
                new Module { name = "Minecraft BGM", method = VbSounds.PlayMusic, disableMethod = VbSounds.StopMusic, toolTip = "Plays background music while Minecraft is on, with other songs in creative.", legal = true},
                new Module { name = "Minecraft Day Cycle", aliases = new[] { "Minecraft Time", "Day And Night" }, enableMethod = VbTime.Enable, method = VbTime.Update, disableMethod = VbTime.Disable, toolTip = "Makes a day and a night last 20 minutes together, like in Minecraft. Use a Minecraft bed at night to skip to the morning.", legal = true},
                new Module { name = "Clear Minecraft World", method =() => VbGame.ClearWorld(), isTogglable = false, toolTip = "Removes every block, item and creature of Minecraft.", legal = true},

                new Module { name = "Disable Minecraft Networking", enableMethod =() => VbNet.Off = true, disableMethod =() => VbNet.Off = false, toolTip = "Keeps your Minecraft world to yourself. Without this, everyone on the same map who has Minecraft on is in one world.", legal = true},
                new Module { name = "Friends Only Minecraft", enableMethod =() => VbNet.FriendsOnly = true, disableMethod =() => VbNet.FriendsOnly = false, toolTip = "Only shares Minecraft with your friends.", legal = true},
                ButtonHelper.Create("Change Minecraft Building Permission", () => new[] { "Everyone", "Friends", "Only Me" }, 0, index => VbNet.Permission = index, "Changes who can change the Minecraft world while you host it.", legal: true),

                new Module { name = "Disable Minecraft Saving", enableMethod =() => VbSave.Saving = false, disableMethod =() => VbSave.Saving = true, toolTip = "Stops saving your Minecraft worlds on this PC on their own.", legal = true},
                ButtonHelper.Create("Change Minecraft World", () => VbSave.Names(), 0, index => VbSave.Pick(index), "Changes which of your worlds for this map is open.", legal: true),
                new Module { name = "New Minecraft World", method =() => VbSave.New(), isTogglable = false, toolTip = "Saves the open world and starts an empty one.", legal = true},
                new Module { name = "Save Minecraft World Now", method =() => VbSave.Save(), isTogglable = false, toolTip = "Saves the open world right away.", legal = true},
                new Module { name = "Delete Minecraft World", method =() => VbSave.Delete(), isTogglable = false, toolTip = "Deletes the open world from this PC. Press it twice to confirm.", legal = true},

                new Module { name = "Disable Minecraft Creatures", enableMethod =() => VbMobs.NaturalSpawns = false, disableMethod =() => VbMobs.NaturalSpawns = true, toolTip = "Stops creatures from appearing on their own in Minecraft.", legal = true},
                new Module { name = "Spawn Cow", method =() => VbGame.SpawnMob(VbMobKind.Cow), isTogglable = false, toolTip = "Spawns a Cow in front of you.", legal = true},
                new Module { name = "Spawn Chicken", method =() => VbGame.SpawnMob(VbMobKind.Chicken), isTogglable = false, toolTip = "Spawns a Chicken in front of you.", legal = true},
                new Module { name = "Spawn Sheep", method =() => VbGame.SpawnMob(VbMobKind.Sheep), isTogglable = false, toolTip = "Spawns a Sheep in front of you.", legal = true},
                new Module { name = "Spawn Wolf", method =() => VbGame.SpawnMob(VbMobKind.Wolf), isTogglable = false, toolTip = "Spawns a Wolf in front of you.", legal = true},
                new Module { name = "Spawn Villager", method =() => VbGame.SpawnMob(VbMobKind.Villager), isTogglable = false, toolTip = "Spawns a Villager in front of you.", legal = true},
                new Module { name = "Spawn Pig", method =() => VbGame.SpawnMob(VbMobKind.Pig), isTogglable = false, toolTip = "Spawns a Pig in front of you.", legal = true},
                new Module { name = "Spawn Zombie", method =() => VbGame.SpawnMob(VbMobKind.Zombie), isTogglable = false, toolTip = "Spawns a Zombie in front of you.", legal = true},
                new Module { name = "Spawn Skeleton", method =() => VbGame.SpawnMob(VbMobKind.Skeleton), isTogglable = false, toolTip = "Spawns a Skeleton in front of you.", legal = true},
                new Module { name = "Spawn Creeper", method =() => VbGame.SpawnMob(VbMobKind.Creeper), isTogglable = false, toolTip = "Spawns a Creeper in front of you.", legal = true},
                new Module { name = "Spawn Spider", method =() => VbGame.SpawnMob(VbMobKind.Spider), isTogglable = false, toolTip = "Spawns a Spider in front of you.", legal = true},
                new Module { name = "Spawn Phantom", method =() => VbGame.SpawnMob(VbMobKind.Phantom), isTogglable = false, toolTip = "Spawns a Phantom in front of you.", legal = true},
                new Module { name = "Spawn Blaze", method =() => VbGame.SpawnMob(VbMobKind.Blaze), isTogglable = false, toolTip = "Spawns a Blaze in front of you.", legal = true},
                new Module { name = "Spawn Ghast", method =() => VbGame.SpawnMob(VbMobKind.Ghast), isTogglable = false, toolTip = "Spawns a Ghast in front of you.", legal = true},
                new Module { name = "Spawn Zombified Piglin", method =() => VbGame.SpawnMob(VbMobKind.Piglin), isTogglable = false, toolTip = "Spawns a Zombified Piglin in front of you.", legal = true},
                new Module { name = "Spawn Magma Cube", method =() => VbGame.SpawnMob(VbMobKind.MagmaCube), isTogglable = false, toolTip = "Spawns a Magma Cube in front of you.", legal = true},
                new Module { name = "Spawn Wither Skeleton", method =() => VbGame.SpawnMob(VbMobKind.WitherSkeleton), isTogglable = false, toolTip = "Spawns a Wither Skeleton in front of you.", legal = true},
                new Module { name = "Spawn Enderman", method =() => VbGame.SpawnMob(VbMobKind.Enderman), isTogglable = false, toolTip = "Spawns an Enderman in front of you.", legal = true},
                new Module { name = "Spawn Wither", aliases = new[] { "Boss Fight" }, method =() => VbGame.SpawnMob(VbMobKind.Wither), isTogglable = false, toolTip = "Starts the Wither boss fight in front of you.", legal = true},
                new Module { name = "Spawn Ender Dragon", aliases = new[] { "Boss Fight" }, method =() => VbGame.SpawnMob(VbMobKind.EnderDragon), isTogglable = false, toolTip = "Starts the Ender Dragon boss fight in front of you.", legal = true},
                new Module { name = "Remove Minecraft Creatures", method = VbMobs.Clear, isTogglable = false, toolTip = "Removes every creature and boss of Minecraft.", legal = true}
            },

            ["Fortnite Mods"] = new[]
            {
                new Module { name = "Exit Fortnite Mods", method =() => CurrentCategoryName = "Fun Mods", isTogglable = false, toolTip = "Returns you back to the fun mods.", legal = true},

                new Module { name = "Fortnite Building", displayName = $"Fortnite Building {Bracket("green", "A")}", aliases = new[] { "Fortnite Editing", "Build Battle" }, enableMethod = FortBuilding.Enable, method = FortBuilding.Update, disableMethod = FortBuilding.Disable, toolTip = "Builds like in Fortnite. Press <color=green>A</color> to go in and out of building, point with your right hand and hold <color=green>right trigger</color> to place. <color=green>Left stick</color> picks wall, floor, stairs or roof, <color=green>X</color> changes the material and <color=green>left trigger</color> rotates. Hold <color=green>left grip</color> on your own piece to edit it: draw over the tiles with <color=green>right trigger</color>, reset with <color=green>left trigger</color>, and let go of grip to confirm or press <color=green>A</color> to cancel. Outside of building, <color=green>left grip</color> opens doors.", legal = true},
                new Module { name = "Remove Fortnite Builds", method = FortPieces.Clear, isTogglable = false, toolTip = "Removes everything you built with Fortnite Building.", legal = true},
                new Module { name = "Disable Fortnite Turbo Building", aliases = new[] { "Fortnite Turbo Building" }, enableMethod =() => FortBuilding.Turbo = false, disableMethod =() => FortBuilding.Turbo = true, toolTip = "Places one piece each time you press right trigger in Fortnite Building, instead of more while you hold it.", legal = true},
                new Module { name = "Fortnite Confirm Edit on Release", enableMethod =() => FortBuilding.ConfirmOnRelease = true, disableMethod =() => FortBuilding.ConfirmOnRelease = false, toolTip = "Confirms an edit in Fortnite Building as soon as you let go of right trigger.", legal = true},

                new Module { name = "Fortnite Guns", enableMethod = FortGuns.Enable, method = FortGuns.Update, disableMethod = FortGuns.Disable, toolTip = "Puts a gun from Fortnite in your right hand. Shoot with <color=green>right trigger</color>, reload with <color=green>X</color>, change slots with <color=green>left joystick</color>. Hold <color=green>left grip</color> at the front to use both hands.", legal = true},
                new Module { name = "Fortnite Guns Aim Guns", enableMethod =() => Fort.AimGuns = true, disableMethod =() => Fort.AimGuns = false, toolTip = "Hitting a player with a gun from Fortnite makes every gun mod you have on fire at them.", legal = true},
                ButtonHelper.Create("Change Fortnite Gun", () => FortGuns.Names, 0, index => FortGuns.Choice = index, "Changes which gun the give button hands you.", legal: true),
                ButtonHelper.Create("Change Fortnite Gun Rarity", () => FortGuns.Rarities, 2, index => FortGuns.RarityChoice = index, "Changes the rarity of the gun you get. Guns that do not come in it use the closest one.", legal: true),
                new Module { name = "Give Fortnite Gun", method = FortGuns.GiveChosen, isTogglable = false, toolTip = "Gives you the chosen gun with a full magazine. When all slots are full it replaces the one in your hand.", legal = true},

                new Module { name = "Fortnite Pads", enableMethod = FortPads.Enable, method = FortPads.Update, disableMethod = FortPads.Disable, toolTip = "Bounce pads, jump pads and shockwave grenades from Fortnite. Left stick left or right picks an item. Point your right hand and press the right trigger to place a pad. For grenades hold the right trigger, swing and let go, or just tap it to throw straight ahead.", legal = true},
                new Module { name = "Get Bouncer", method =() => FortPads.Get("bouncer"), isTogglable = false, toolTip = "Puts a bouncer in your hand. It goes on floors, walls and ceilings. Right trigger places it.", legal = true},
                new Module { name = "Get Directional Jump Pad", method =() => FortPads.Get("directional"), isTogglable = false, toolTip = "Puts a directional jump pad in your hand. It throws you where the arrow points. Right trigger places it.", legal = true},
                new Module { name = "Get Jump Pad", method =() => FortPads.Get("jump"), isTogglable = false, toolTip = "Puts a jump pad in your hand. It throws you straight up. Right trigger places it.", legal = true},
                new Module { name = "Get Launch Pad", method =() => FortPads.Get("launch"), isTogglable = false, toolTip = "Puts a launch pad in your hand. Right trigger places it. Hold both grips in the air after a launch to glide where you look.", legal = true},
                new Module { name = "Get Shockwave Grenades", method =() => FortPads.Get("shockwave"), isTogglable = false, toolTip = "Puts shockwave grenades in your hand. Hold the right trigger, swing and let go, or tap it to throw straight ahead.", legal = true},
                new Module { name = "Get Impulse Grenades", method =() => FortPads.Get("impulse"), isTogglable = false, toolTip = "Puts impulse grenades in your hand. Hold the right trigger, swing and let go, or tap it to throw straight ahead.", legal = true},
                new Module { name = "Remove Pads", method =() => FortPads.RemoveAll(), isTogglable = false, toolTip = "Removes every pad you placed.", legal = true},

                new Module { name = "Cars", enableMethod = FortCars.Enable, method = FortCars.Update, disableMethod = FortCars.Disable, toolTip = "Lets you spawn and drive cars. Hold your left hand to a door and press <color=green>left grip</color> to get in or out. <color=green>Right trigger</color> is gas, <color=green>left trigger</color> brakes and reverses, the left joystick steers, <color=green>X</color> drifts, <color=green>A</color> honks, and <color=green>right grip</color> boosts in the Comet.", legal = true},
                ButtonHelper.Create("Change Car Type", () => new[] { "Pebble", "Comet", "Mule" }, 0, v => FortCars.kind = v, "Changes which car Spawn Car makes. The Pebble is a small four seater, the Comet is fast and has a boost, and the Mule is a slow and tough truck.", legal: true),
                new Module { name = "Spawn Car", method = FortCars.Spawn, isTogglable = false, toolTip = "Puts a car in front of you. You can have up to four.", legal = true},
                new Module { name = "Refuel Cars", method = FortCars.Refuel, isTogglable = false, toolTip = "Fills up the tank of your cars, and patches them up if they are about to blow up.", legal = true},
                new Module { name = "Remove Cars", method = FortCars.RemoveAll, isTogglable = false, toolTip = "Removes all of your cars.", legal = true},

                new Module { name = "Fortnite Health", enableMethod = FortHealth.Enable, method = FortHealth.Update, disableMethod = FortHealth.Disable, toolTip = "Gives you 100 health and up to 100 shield like in Fortnite. Hold a drink at your mouth or hold <color=green>right trigger</color> to use a heal, and change slots with the <color=green>left joystick</color>. In infection your touch no longer tags anyone, and dying tags you.", settings = "Change Fortnite Respawn", legal = true},
                ButtonHelper.Create("Change Fortnite Respawn", () => new[] { "Same Place", "Nearby", "Off" }, 0, index => FortHealth.RespawnMode = index, "Changes where you come back 5 seconds after you die, or if you do at all.", legal: true),
                new Module { name = "Fortnite Fall Damage", enableMethod =() => FortHealth.FallDamage = true, disableMethod =() => FortHealth.FallDamage = false, toolTip = "Falling from high up takes health away in Fortnite Health. It goes through your shield.", legal = true},
                new Module { name = "Respawn Now", method = FortHealth.Respawn, isTogglable = false, toolTip = "Brings you back right away when you are dead in Fortnite Health.", legal = true},
                new Module { name = "Hurt Me", method = FortHealth.HurtTest, isTogglable = false, toolTip = "Takes 30 health or shield from you, to try out Fortnite Health.", legal = true},
                new Module { name = "Get Small Shields", method =() => FortHealth.Get("small_shield"), isTogglable = false, toolTip = "Gives you 6 small shields. Each takes 2 seconds and gives 25 shield, up to 50. Only works while Fortnite chests are off.", legal = true},
                new Module { name = "Get Shield Potions", method =() => FortHealth.Get("shield"), isTogglable = false, toolTip = "Gives you 3 shield potions. Each takes 5 seconds and gives 50 shield. Only works while Fortnite chests are off.", legal = true},
                new Module { name = "Get Bandages", method =() => FortHealth.Get("bandage"), isTogglable = false, toolTip = "Gives you 15 bandages. Each takes 3.5 seconds and gives 15 health, up to 75. Only works while Fortnite chests are off.", legal = true},
                new Module { name = "Get Med Kits", method =() => FortHealth.Get("medkit"), isTogglable = false, toolTip = "Gives you 3 med kits. Each takes 10 seconds and gives all your health back. Only works while Fortnite chests are off.", legal = true},
                new Module { name = "Get Slurp Juice", method =() => FortHealth.Get("slurp"), isTogglable = false, toolTip = "Gives you 3 slurp juices. Each takes 2 seconds and slowly gives 75 health and shield. Only works while Fortnite chests are off.", legal = true},
                new Module { name = "Get Chug Jug", method =() => FortHealth.Get("chug_jug"), isTogglable = false, toolTip = "Gives you a chug jug. It takes 15 seconds and fills up your health and shield. Only works while Fortnite chests are off.", legal = true},
                new Module { name = "Get Chug Splashes", method =() => FortHealth.Get("chug_splash"), isTogglable = false, toolTip = "Gives you 6 chug splashes. Throw them with <color=green>right trigger</color> to give everyone near 20 health or shield. Only works while Fortnite chests are off.", legal = true},

                new Module { name = "Fortnite HUD", aliases = new[] { "Heads Up Display", "Health Bar", "Compass", "Crosshair", "Hotbar" }, enableMethod = FortHud.Enable, method = FortHud.Update, disableMethod = FortHud.Disable, toolTip = "Shows the Fortnite HUD: compass, health and shield, slots, ammo, materials, build pieces, reticle and elimination feed. Only the parts of the Fortnite mods you have on show up. It hides while the menu is open.", settings = "Change Fortnite HUD Position", legal = true},
                ButtonHelper.Create("Change Fortnite HUD Position", () => new[] { "Follow Head", "Locked to Head", "Left Wrist" }, 0, index => FortHud.Follow = index, "Changes where the Fortnite HUD is. Follow Head only turns with you when you look far enough away from it.", legal: true),
                ButtonHelper.CreateNumeric("Change Fortnite HUD Distance", 5, 30, 12, v => FortHud.Distance = v / 10f, v => (v / 10f).ToString("0.0") + "m", "Changes how far away the Fortnite HUD floats. It looks the same size at every distance. 1.2m is the default.", legal: true),
                ButtonHelper.CreateNumeric("Change Fortnite HUD Size", 5, 20, 10, v => FortHud.Size = v / 10f, v => (v / 10f).ToString("0.0") + "x", "Changes how big the Fortnite HUD and its reticle are. 1.0x is the default.", legal: true),

                new Module { name = "Fortnite Emote Wheel", displayName = $"Fortnite Emote Wheel {Bracket("green", "RJ")}", aliases = new[] { "Dance Wheel" }, method = FortEmoteWheel.Update, disableMethod = FortEmoteWheel.Disable, toolTip = "The emote wheel from Fortnite. Hold the <color=green>right joystick</color> down, point it at an emote and let go to play it. <color=green>Left joystick</color> left or right turns the page, up or down goes to the next letter. Press the <color=green>left joystick</color> down to stop emoting. If the right joystick opens your menu, press the left one instead. On PC hold <color=green>B</color>, and stop with <color=green>V</color>."},

                new Module { name = "Fortnite Mining", aliases = new[] { "Pickaxe", "Harvesting" }, enableMethod = FortMining.Enable, method = FortMining.Update, disableMethod = FortMining.Disable, toolTip = "Gives you a Fortnite pickaxe in your right hand. Swing it at the map by hand, or hold <color=green>right trigger</color> and point, to get wood, stone and metal. Hit the blue circle for double. Building costs materials while this is on.", legal = true},
                ButtonHelper.Create("Fortnite Pickaxe", () => FortMining.LookNames, FortMining.Chosen, v => FortMining.Chosen = v, "Changes which pickaxe Fortnite Mining gives you.", true),
                ButtonHelper.Create("Fortnite Pickaxe Swing", () => FortMining.SwingNames, FortMining.SwingMode, v => FortMining.SwingMode = v, "Changes if you swing the pickaxe with your hand, with the right trigger, or both.", true),
                ButtonHelper.Create("Fortnite Mining Yield", () => FortMining.YieldNames, 0, v => FortMining.Yield = FortMining.Yields[v], "Changes how many materials every hit gives. 1x is like the real game.", true),
                new Module { name = "Fortnite Infinite Materials", aliases = new[] { "Infinite Wood", "Infinite Stone", "Infinite Metal", "Free Building" }, enableMethod =() => Fort.InfiniteMats = true, disableMethod =() => Fort.InfiniteMats = false, toolTip = "Makes building free while Fortnite Mining is on, so you never have to farm wood, stone or metal.", legal = true},

                new Module { name = "Fortnite Chests", displayName = $"Fortnite Chests {Bracket("green", "LG")}", aliases = new[] { "Loot", "Ammo Box", "Battle Royale" }, enableMethod = FortChests.Enable, method = FortChests.Update, disableMethod = FortChests.Disable, toolTip = "Puts chests and ammo boxes all over the map. Hold <color=green>left grip</color> on one to open it. Press <color=green>left grip</color> near an item to pick it up, and touch ammo and materials. Hold the <color=green>left joystick</color> down to drop what you hold.", settings = "Chest Count", legal = true},
                ButtonHelper.CreateNumeric("Chest Count", 5, 60, 30, count => FortChests.CountSetting = count, count => $"{count}", "Changes how many chests and ammo boxes a map has. In a room, the settings of the host count.", legal: true),
                ButtonHelper.CreateNumeric("Chest Refill Time", 1, 30, 3, minutes => FortChests.RefillMinutes = minutes, minutes => $"{minutes} min", "Changes how long it takes until an open chest is full again.", legal: true),
                new Module { name = "Respawn Chests", method = FortChests.Respawn, isTogglable = false, toolTip = "Fills every chest and puts them in new places.", legal = true},
                new Module { name = "Fortnite Networking", aliases = new[] { "Fortnite Multiplayer", "Networked Fortnite" }, enableMethod = FortNet.Enable, method = FortNet.Update, disableMethod = FortNet.Disable, toolTip = "Plays the Fortnite mods together with everyone in the room who has this on too. You see each other's builds, guns, cars, pads and health, and can eliminate each other. In infection tagged players can not hurt anyone. Nobody else sees any of it.", legal = true},
                new Module { name = "Friends Only Fortnite", enableMethod =() => FortNet.FriendsOnly = true, disableMethod =() => FortNet.FriendsOnly = false, toolTip = "Only plays Fortnite Networking with your friends.", legal = true},
            },

            ["Minigames"] = new[]
            {
                new Module { name = "Exit Minigames", method =() => CurrentCategoryName = "Fun Mods", isTogglable = false, toolTip = "Returns you back to the fun mods." },

                new Module { name = Minigames.User, aliases = new[] { "Minigame Lobby", "Party Games" }, enableMethod = Minigames.Enable, method = Minigames.Update, disableMethod = Minigames.Disable, toolTip = "Puts a lobby screen in front of you to play minigames with anyone in the room who has this mod on too. Nothing happens to you until you join and press <color=green>Ready</color>. Movement and rig mods are paused during a round.", settings = "Change Minigame HUD Size" },
                new Module { name = "Bring Minigame Lobby Here", method = Minigames.Summon, isTogglable = false, toolTip = "Opens the lobby screen in front of you." },
                new Module { name = "Join or Leave Minigame", method = Minigames.JoinOrLeave, isTogglable = false, toolTip = "Joins the lobby in this room, or leaves the one you are in. Opens one when there is none." },
                new Module { name = "Ready for Minigame", method = Minigames.Ready, isTogglable = false, toolTip = "Tells the host that you want to play, or that you do not. Only players who are ready are moved into a round." },
                new Module { name = "Start or Stop Minigame", method = Minigames.StartOrStop, isTogglable = false, toolTip = "Starts the round of your lobby with everyone who is ready, or stops it." },

                new Module { name = "Host Capture the Flag", aliases = new[] { "CTF", "Flag Carrier", "Teams" }, method =() => Minigames.Host("Capture the Flag"), isTogglable = false, toolTip = "Opens a lobby for Capture the Flag. Bring the flag of the other team to your base, in an arena or on the map you are on." },
                new Module { name = "Plant Red Base Here", aliases = new[] { "Capture the Flag", "CTF", "Place Flag" }, method =() => Minigames.PlantBase(0), isTogglable = false, toolTip = "Puts the base of the red team where you stand, for Capture the Flag on the map. Without it the host's game picks a place." },
                new Module { name = "Plant Blue Base Here", aliases = new[] { "Capture the Flag", "CTF", "Place Flag" }, method =() => Minigames.PlantBase(1), isTogglable = false, toolTip = "Puts the base of the blue team where you stand, for Capture the Flag on the map. Without it the host's game picks a place." },
                new Module { name = "Forget Planted Bases", aliases = new[] { "Capture the Flag", "CTF", "Remove Flags" }, method = MiniBases.Clear, isTogglable = false, toolTip = "Takes away the bases you planted for Capture the Flag." },
                new Module { name = "Host Hidden Killer", aliases = new[] { "Murder", "Murderer", "Impostor", "Secret Role", "Mafia", "Traitor", "Detective" }, method =() => Minigames.Host("Hidden Killer"), isTogglable = false, toolTip = "Opens a lobby for Hidden Killer. One player has a knife and one a pistol, and only they know. They take it out with <color=green>A</color> or <color=green>X</color>." },
                new Module { name = "Host Camo Hide and Seek", aliases = new[] { "Camouflage", "Chameleon", "Paint Yourself", "Meccha Chameleon", "Prop Hunt" }, method =() => Minigames.Host("Camo Hide and Seek"), isTogglable = false, toolTip = "Opens a lobby for Camo Hide and Seek. Paint your gorilla like the wall with <color=green>trigger</color>, pick colors with <color=green>grip</color> and hold still." },
                new Module { name = "Host Battle Royale", aliases = new[] { "Zone", "Loot", "Last Man Standing" }, method =() => Minigames.Host("Battle Royale"), isTogglable = false, toolTip = "Opens a lobby for Battle Royale. Loot weapons on an island while the zone shrinks. The last one alive wins." },
                new Module { name = "Host Gun Game", aliases = new[] { "Arms Race" }, method =() => Minigames.Host("Gun Game"), isTogglable = false, toolTip = "Opens a lobby for Gun Game. Every kill gives you the next weapon. The first kill with the last one wins." },
                new Module { name = "Host King of the Hill", aliases = new[] { "KOTH" }, method =() => Minigames.Host("King of the Hill"), isTogglable = false, toolTip = "Opens a lobby for King of the Hill. Hold the hill alone to get points." },
                new Module { name = "Host Juggernaut", aliases = new[] { "Boss" }, method =() => Minigames.Host("Juggernaut"), isTogglable = false, toolTip = "Opens a lobby for Juggernaut. One player has lots of health and a strong weapon. Who beats it becomes it." },
                new Module { name = "Host Duel", aliases = new[] { "1v1", "Versus" }, method =() => Minigames.Host("Duel"), isTogglable = false, toolTip = "Opens a lobby for Duel. Two players fight while the rest watch and wait for their turn." },
                new Module { name = "Host Horde Survival", aliases = new[] { "Zombies", "Waves" }, method =() => Minigames.Host("Horde Survival"), isTogglable = false, toolTip = "Opens a lobby for Horde Survival. Fight waves of zombies together." },
                new Module { name = "Host Red Light Green Light", aliases = new[] { "Squid Game", "Statues" }, method =() => Minigames.Host("Red Light Green Light"), isTogglable = false, toolTip = "Opens a lobby for Red Light Green Light. Run on green and stand still on red." },
                new Module { name = "Host Falling Floor", aliases = new[] { "Hex-a-gone", "Spleef", "Tiles" }, method =() => Minigames.Host("Falling Floor"), isTogglable = false, toolTip = "Opens a lobby for Falling Floor. The floor falls away where you stand. Stay up the longest." },
                new Module { name = "Host Only Up", aliases = new[] { "Tower", "Parkour", "Climb" }, method =() => Minigames.Host("Only Up"), isTogglable = false, toolTip = "Opens a lobby for Only Up. Climb a tower. The first one on top wins." },
                new Module { name = "Host Lava Rising", aliases = new[] { "Floor is Lava" }, method =() => Minigames.Host("Lava Rising"), isTogglable = false, toolTip = "Opens a lobby for Lava Rising. Climb away from the lava. The last one up wins." },
                new Module { name = "Host Simon Says", aliases = new[] { "Orders" }, method =() => Minigames.Host("Simon Says"), isTogglable = false, toolTip = "Opens a lobby for Simon Says. Do what Simon says, and nothing else." },
                new Module { name = "Host Hide and Seek", aliases = new[] { "Hide & Seek", "Seeker" }, method =() => Minigames.Host("Hide and Seek"), isTogglable = false, toolTip = "Opens a lobby for Hide and Seek. Hide on the map or in a maze while the seekers wait." }
            },

            ["Gore Mods"] = new[]
            {
                new Module { name = "Exit Gore Mods", method =() => CurrentCategoryName = "Fun Mods", isTogglable = false, toolTip = "Returns you back to the fun mods."},

                new Module { name = "Spawn Gore Dummy", aliases = new[] { "MonkeRip", "Ragdoll" }, method = GoreMods.SpawnDummy, isTogglable = false, graphic = true, toolTip = "Spawns a gorilla in front of you that you can tear apart."},
                new Module { name = "Spawn Gore Dummy Gun", method = GoreMods.SpawnDummyGun, graphic = true, toolTip = "Spawns a gorilla you can tear apart wherever your hand desires."},
                new Module { name = "Tear Dummies", aliases = new[] { "MonkeRip", "Rip", "Dismember", "Blood" }, enableMethod = GoreMods.Enable, disableMethod = GoreMods.Disable, graphic = true, toolTip = "Hold an arm or the head of a dummy with one <color=green>grip</color> and the body with the other, then pull your hands apart to tear it off. Two hands on the body tear it in half, and a closed fist punches.", settings = "Change Gore Blood Amount"},
                new Module { name = "Tear Dummy Gun", method = GoreMods.TearGun, graphic = true, toolTip = "Tears off the part of a dummy you shoot."},
                new Module { name = "Tear Real Players", aliases = new[] { "MonkeRip" }, enableMethod = GoreMods.EnablePlayers, disableMethod = GoreMods.DisablePlayers, graphic = true, toolTip = "Lets you tear other players apart too. Only you see it, nothing happens to them, and they grow back."},
                new Module { name = "Rip Heads Off on Tag", aliases = new[] { "Tag Gore", "Behead", "Decapitate", "Rip Head", "Headless", "Gore Tag", "Tag Ragdoll" }, enableMethod = GoreMods.EnableTags, disableMethod = GoreMods.DisableTags, graphic = true, toolTip = "Rips the head off whoever you tag. Only you see it, and the real player shows again after 8 seconds or when they come back to you."},
                new Module { name = "Clear All Gore", aliases = new[] { "Clear Blood", "Remove Dummies" }, method = GoreMods.ClearAll, isTogglable = false, toolTip = "Removes every dummy, loose piece and blood stain."},

                ButtonHelper.Create("Change Gore Blood Amount", () => GoreMods.AmountNames, 2, GoreMods.ApplyAmount, "Changes how much blood there is. None turns it off.", aliases: new[] { "Blood" }),
                ButtonHelper.Create("Change Gore Blood Time", () => GoreMods.TimeNames, 2, GoreMods.ApplyTime, "Changes how long blood stays on the floor and walls."),
                ButtonHelper.CreateNumeric("Change Gore Dummy Limit", 1, 10, 5, GoreMods.ApplyMost, toolTip: "Changes how many dummies there can be. The oldest one goes away when you spawn too many."),
                new Module { name = "Ask Gore Warning Again", method = GoreMods.AskAgain, isTogglable = false, toolTip = "Turns the gore mods off and shows the warning again the next time you open them."},
            },

            ["Natural Disasters"] = new[]
            {
                new Module { name = "Exit Natural Disasters", method =() => CurrentCategoryName = "Fun Mods", isTogglable = false, toolTip = "Returns you back to the fun mods.", legal = true},

                new Module { name = "Spawn Tornado", aliases = new[] { "Twister" }, method =() => Disasters.Start(DisasterKind.Tornado), isTogglable = false, toolTip = "Starts a tornado in front of you. It pulls you in, lifts you up and throws you.", legal = true},
                new Module { name = "Spawn Thunderstorm", aliases = new[] { "Lightning", "Rain", "Storm" }, method =() => Disasters.Start(DisasterKind.Thunderstorm), isTogglable = false, toolTip = "Starts a storm with rain, gusts and lightning that knocks you away.", legal = true},
                new Module { name = "Spawn Earthquake", aliases = new[] { "Quake" }, method =() => Disasters.Start(DisasterKind.Earthquake), isTogglable = false, toolTip = "Starts an earthquake that shakes you off your feet.", legal = true},
                new Module { name = "Spawn Tsunami", aliases = new[] { "Flood", "Wave" }, method =() => Disasters.Start(DisasterKind.Tsunami), isTogglable = false, toolTip = "Sends a giant wave that carries you away.", legal = true},
                new Module { name = "Spawn Volcano", aliases = new[] { "Lava", "Eruption" }, method =() => Disasters.Start(DisasterKind.Volcano), isTogglable = false, toolTip = "Makes a volcano break out of the ground in front of you.", legal = true},
                new Module { name = "Spawn Meteor Shower", aliases = new[] { "Meteorites", "Asteroids" }, method =() => Disasters.Start(DisasterKind.Meteors), isTogglable = false, toolTip = "Drops burning meteors around you that throw you away when they hit.", legal = true},
                new Module { name = "Spawn Blizzard", aliases = new[] { "Snowstorm" }, method =() => Disasters.Start(DisasterKind.Blizzard), isTogglable = false, toolTip = "Starts a snowstorm with strong wind.", legal = true},
                new Module { name = "Spawn Sandstorm", aliases = new[] { "Dust Storm", "Haboob" }, method =() => Disasters.Start(DisasterKind.Sandstorm), isTogglable = false, toolTip = "Sends a wall of dust over you with strong wind.", legal = true},
                new Module { name = "Spawn Random Disaster", method = Disasters.StartRandom, isTogglable = false, toolTip = "Starts one of the disasters, picked at random.", legal = true},
                new Module { name = "Stop Disasters", method = Disasters.StopAll, isTogglable = false, toolTip = "Ends every disaster, also the ones others share with you.", legal = true},

                new Module { name = "Disaster Gun", method = Disasters.Gun, settings = "Change Gun Disaster", toolTip = "Starts a disaster wherever your hand desires.", legal = true},
                ButtonHelper.Create("Change Gun Disaster", () => Disasters.Names, 0, index => Disasters.Chosen = index, "Changes which disaster the gun starts.", legal: true),

                ButtonHelper.CreateNumeric("Change Disaster Strength", 25, 200, 100, v => Disasters.Strength = v / 100f, v => v + "%", "Changes how strong the next disasters are and how hard they throw you.", legal: true, getStep: () => 25),
                ButtonHelper.CreateNumeric("Change Disaster Size", 50, 250, 100, v => Disasters.Size = v / 100f, v => v + "%", "Changes how big the next disasters are.", legal: true, getStep: () => 25),
                ButtonHelper.Create("Change Disaster Time", () => Disasters.TimeNames, 2, Disasters.ChangeTime, "Changes how long the next disasters last.", legal: true),
                ButtonHelper.CreateNumeric("Change Disaster Volume", 0, 10, 7, v => DisasterAudio.Volume = v / 10f, v => v == 0 ? "Off" : (v * 10) + "%", "Changes how loud disasters are.", legal: true),
                ButtonHelper.Create("Change Disaster Quality", () => DisasterFx.QualityNames, 1, index => DisasterFx.Quality = index, "Changes how much rain, snow and detail there is. Lower is faster.", legal: true),
                new Module { name = "Background Disasters", aliases = new[] { "Disable Disaster Forces" }, enableMethod =() => DisasterPlayer.Disabled = true, disableMethod =() => DisasterPlayer.Disabled = false, toolTip = "Makes disasters only for show. They don't move you, shake your view, vibrate your controllers or block your way.", legal = true},
                new Module { name = "Disable Lightning Flash", aliases = new[] { "Photosensitive" }, enableMethod =() => DisasterFx.NoFlash = true, disableMethod =() => DisasterFx.NoFlash = false, toolTip = "Takes away the bright flashes of lightning and explosions in disasters.", legal = true},
                new Module { name = "Ragdoll In Disasters", enableMethod =() => { Ragdoll.PrepareFall(); DisasterPlayer.Ragdolls = true; }, disableMethod =() => DisasterPlayer.Ragdolls = false, toolTip = "Makes you fall over when a disaster hits you hard. Others see your gorilla fall. Downloads the files of the Ragdoll Rig mod."},

                new Module { name = "Disaster Networking", aliases = new[] { "Disaster Multiplayer" }, enableMethod = DisasterNet.Enable, method = DisasterNet.Update, disableMethod = DisasterNet.Disable, toolTip = "Shares disasters with everyone in the room who has this on too. You see and feel theirs, and they see and feel yours. Nobody else notices anything.", legal = true},
                new Module { name = "Friends Only Disasters", enableMethod =() => DisasterNet.FriendsOnly = true, disableMethod =() => DisasterNet.FriendsOnly = false, toolTip = "Only shares disasters with your friends.", legal = true},
            },

            ["Prop Mods"] = new[]
            {
                new Module { name = "Exit Prop Mods", method =() => CurrentCategoryName = "Fun Mods", isTogglable = false, toolTip = "Returns you back to the fun mods.", legal = true},

                new Module { name = "Cardboard Box", aliases = new[] { "Hide", "Metal Gear", "Prop Hunt", "Disguise" }, enableMethod = CardboardBox.Enable, method = CardboardBox.Update, disableMethod = CardboardBox.Disable, toolTip = "Hides you under a box. Stand still to look like part of the map, and hold both <color=green>grips</color> to lift it.", legal = true},
                new Module { name = "Gravity Gloves", displayName = $"Gravity Gloves {Bracket("green", "G")}", aliases = new[] { "Russells", "Half-Life", "Alyx", "Pull Props" }, enableMethod = GravityGloves.Enable, method = GravityGloves.Update, disableMethod = GravityGloves.Disable, toolTip = "Point at a loose prop of this menu, hold <color=green>grip</color> and flick your wrist or press <color=green>trigger</color> to pull it into your hand.", legal = true},

                new Module { name = "Fishing Rod", displayName = $"Fishing Rod {Bracket("green", "G")}", aliases = new[] { "Fish", "Cast", "Angler" }, enableMethod = Fishing.Enable, method = Fishing.Update, disableMethod = Fishing.Disable, toolTip = "Hold <color=green>grip</color> for the rod, hold <color=green>trigger</color> and let go in a swing to cast. Flick up when it bites, then reel with <color=green>trigger</color> or by turning the handle.", legal = true},
                new Module { name = "Fish Book", aliases = new[] { "Fishing Rod", "Fish Collection" }, method = FishBook.Open, isTogglable = false, toolTip = "Opens the book with every fish you caught and your biggest ones.", legal = true},

                new Module { name = "Tool Gun", displayName = $"Tool Gun {Bracket("green", "G")}", aliases = new[] { "Garry's Mod", "Gmod", "Build Machine", "Weld", "Thruster", "Sandbox" }, enableMethod = ToolGun.Enable, method = ToolGun.Update, disableMethod = ToolGun.Disable, toolTip = "Hold <color=green>grip</color> for the tool and press <color=green>trigger</color> to use it. <color=green>B</color> changes the tool and <color=green>A</color> the part. Grip a seat to sit on it, drive with the left stick and <color=green>trigger</color>, and press <color=green>B</color> to get off.", legal = true},
                ButtonHelper.Create("Change Machine Slot", () => new[] { "1", "2", "3", "4", "5" }, 0, index => ToolGun.Slot = index, "Changes which file Save Machine and Load Machine use.", legal: true),
                new Module { name = "Save Machine", method = ToolGun.Save, isTogglable = false, toolTip = "Saves what you built with the Tool Gun to a file.", legal = true},
                new Module { name = "Load Machine", method = ToolGun.Load, isTogglable = false, toolTip = "Puts your saved machine in front of you. This replaces the one you have.", legal = true},
                new Module { name = "Clear Machine", method = ToolGun.Clear, isTogglable = false, toolTip = "Removes everything you built with the Tool Gun.", legal = true},

                new Module { name = "Friends Only Props", enableMethod =() => PropNet.FriendsOnly = true, disableMethod =() => PropNet.FriendsOnly = false, toolTip = "Only shows your prop mods to your friends, and only shows you theirs. Without this, everyone in the room who uses a prop mod of this menu sees them.", legal = true}
            },

            ["Fish Book"] = new[]
            {
                new Module { name = "Exit Fish Book", method =() => CurrentCategoryName = "Prop Mods", isTogglable = false, toolTip = "Returns you back to the prop mods.", legal = true}
            },

            ["Anime Mods"] = new[]
            {
                new Module { name = "Exit Anime Mods", method =() => CurrentCategoryName = "Fun Mods", isTogglable = false, toolTip = "Returns you back to the fun mods.", legal = true},

                new Module { name = "Domain Expansion", displayName = $"Domain Expansion {Bracket("green", "A+X")}", aliases = new[] { "Jujutsu Kaisen", "JJK", "Infinite Void", "Malevolent Shrine", "Gojo", "Sukuna", "Mahito" }, enableMethod = Anime.DomainEnable, method = Anime.Domain, disableMethod = Anime.DomainDisable, toolTip = "Put your hands together and hold <color=green>A</color> and <color=green>X</color> to open a domain around you. Do it again to close it. The domain hits weapon targets and monsters.", settings = "Change Domain", legal = true},
                ButtonHelper.Create("Change Domain", () => Anime.DomainNames, 0, index => Anime.domainIndex = index, "Changes which domain you open.", legal: true),
                new Module { name = "Black Flash", displayName = $"Black Flash {Bracket("green", "G")}", aliases = new[] { "Jujutsu Kaisen", "JJK", "Black Slash", "Yuji" }, enableMethod = Anime.FlashEnable, method = Anime.BlackFlash, disableMethod = Anime.FlashDisable, toolTip = "Hold <color=green>grip</color> and punch a wall, a player, a target or a monster to set off a black flash.", legal = true},
                new Module { name = "Hollow Purple", displayName = $"Hollow Purple {Bracket("green", "T")}", aliases = new[] { "Jujutsu Kaisen", "JJK", "Gojo", "Blue", "Red" }, enableMethod = Anime.PurpleEnable, method = Anime.HollowPurple, disableMethod = Anime.PurpleDisable, toolTip = "Hold <color=green>left trigger</color> for blue and <color=green>right trigger</color> for red. Let go to throw one, or push them together to make purple and let go to shoot it.", legal = true},
                new Module { name = "Dismantle", displayName = $"Dismantle {Bracket("green", "T")}", aliases = new[] { "Jujutsu Kaisen", "JJK", "Sukuna", "Cleave", "Slash" }, enableMethod = Anime.SlashEnable, method = Anime.Slashes, disableMethod = Anime.SlashDisable, toolTip = "Hold <color=green>trigger</color> and swing your hand to send out a slash.", legal = true},

                new Module { name = "DBZ Aura", aliases = new[] { "Dragon Ball", "Super Saiyan", "Goku" }, enableMethod = Anime.AuraEnable, method = Anime.Aura, disableMethod = Anime.AuraDisable, toolTip = "Puts a Dragon Ball aura around you.", settings = "Change DBZ Aura", legal = true},
                ButtonHelper.Create("Change DBZ Aura", () => Anime.AuraNames, 0, Anime.ChangeAura, "Changes which form your aura is.", legal: true),
                new Module { name = "DBZ Attacks", displayName = $"DBZ Attacks {Bracket("green", "G")}", aliases = new[] { "Dragon Ball", "Kamehameha", "Special Beam Cannon", "Goku", "Piccolo" }, enableMethod = Anime.AttackEnable, method = Anime.Attack, disableMethod = Anime.AttackDisable, toolTip = "Put your hands together and hold both <color=green>grips</color> to charge, then let go to shoot where you look.", settings = "Change DBZ Attack", legal = true},
                ButtonHelper.Create("Change DBZ Attack", () => Anime.AttackNames, 0, index => Anime.attackIndex = index, "Changes which attack you use.", legal: true),
                new Module { name = "Spirit Bomb", displayName = $"Spirit Bomb {Bracket("green", "G")}", aliases = new[] { "Dragon Ball", "DBZ", "Goku" }, enableMethod = Anime.BombEnable, method = Anime.SpiritBomb, disableMethod = Anime.BombDisable, toolTip = "Hold both <color=green>grips</color> with your hands over your head to grow a spirit bomb, then let go to throw it where you look.", legal = true},
                new Module { name = "Instant Transmission", displayName = $"Instant Transmission {Bracket("green", "RT")}", aliases = new[] { "Dragon Ball", "DBZ", "Goku", "Teleport" }, enableMethod = Anime.JumpEnable, method = Anime.InstantTransmission, disableMethod = Anime.JumpDisable, toolTip = "Put your right hand on your forehead, hold <color=green>right trigger</color> and look somewhere, then let go to teleport there."},

                new Module { name = "Rasengan and Chidori", displayName = $"Rasengan and Chidori {Bracket("green", "G")}", aliases = new[] { "Naruto", "Sasuke", "Kakashi" }, enableMethod = Anime.NinjaEnable, method = Anime.Ninja, disableMethod = Anime.NinjaDisable, toolTip = "Hold <color=green>right grip</color> for a Rasengan that blows up on what it touches, and <color=green>left grip</color> for a Chidori.", legal = true},
                new Module { name = "Gum-Gum Arms", displayName = $"Gum-Gum Arms {Bracket("green", "T")}", aliases = new[] { "One Piece", "Luffy", "Rubber Arms", "Gum-Gum Pistol", "Gomu Gomu" }, enableMethod = Anime.RubberEnable, method = Anime.Rubber, disableMethod = Anime.RubberDisable, toolTip = "Hold <color=green>trigger</color> and punch to stretch your arm. Hold <color=green>grip</color> when it hits a wall to hang on, then let go to launch yourself."},
                new Module { name = "Conquerors Haki", displayName = $"Conquerors Haki {Bracket("green", "G+T")}", aliases = new[] { "One Piece", "Luffy", "Haoshoku" }, enableMethod = Anime.HakiEnable, method = Anime.Haki, disableMethod = Anime.HakiDisable, toolTip = "Hold both <color=green>grips</color> and <color=green>triggers</color> with your hands apart to let out a burst that throws monsters away.", legal = true},
                new Module { name = "Explosion Magic", displayName = $"Explosion Magic {Bracket("green", "A")}", aliases = new[] { "Konosuba", "Megumin", "Explosion" }, enableMethod = Anime.ExplosionEnable, method = Anime.Explosion, disableMethod = Anime.ExplosionDisable, toolTip = "Hold <color=green>A</color> to aim and build up the magic circles, then let go to blow it up. At full power you fall over after.", legal = true},
                new Module { name = "Death Note", aliases = new[] { "Kira", "Light Yagami", "Ryuk" }, enableMethod = Anime.NoteEnable, method = Anime.DeathNote, disableMethod = Anime.NoteDisable, toolTip = "Puts the Death Note in your left hand. Touch a name with your right finger, and 40 seconds later they have a heart attack. It is only an effect and does nothing to them. Others with an anime mod on see the book, but not the names in it.", legal = true},
                new Module { name = "Shinigami Eyes", aliases = new[] { "Death Note", "Ryuk" }, enableMethod = Anime.EyesEnable, method = Anime.ShinigamiEyes, disableMethod = Anime.EyesDisable, toolTip = "Shows names and lifespans over everyone. The numbers are made up. Only you see them, but others with an anime mod on see your eyes glow.", legal = true},
                new Module { name = "Menacing", aliases = new[] { "JoJo", "Gogogo", "Jotaro", "Dio" }, enableMethod = Anime.MenacingEnable, method = Anime.Menacing, disableMethod = Anime.MenacingDisable, toolTip = "Puts the floating JoJo letters behind you.", legal = true},
                new Module { name = "Water Breathing", displayName = $"Water Breathing {Bracket("green", "T")}", aliases = new[] { "Demon Slayer", "Tanjiro" }, enableMethod = Anime.WaterEnable, method = Anime.WaterBreathing, disableMethod = Anime.WaterDisable, toolTip = "Hold <color=green>trigger</color> and swing your hands to leave water behind them.", legal = true},
                new Module { name = "Anime Pet", displayName = $"Anime Pet {Bracket("green", "B")}", aliases = new[] { "Shoulder Pet", "Head Pet", "Fabulous Beasts", "You Shou Yan", "Tianlu", "Bixie", "Pixiu Pet", "Chomusuke", "KonoSuba", "Megumin", "Cat", "Wheatley", "Space Core", "Portal 2", "Personality Core", "Robot", "Roblox", "Pokemon", "Phineas and Ferb", "Adventure Time", "SpongeBob", "Blocky", "Noob", "Pichu", "Pikachu", "Cubone", "Vulpix", "Minccino", "Emolga", "Poipole", "Squirtle", "Cubchoo", "Dedenne", "Buneary", "Sprigatito", "Riolu", "Mimikyu", "Eevee", "Sylveon", "Jigglypuff", "Garfield", "Perry", "Jake", "Gary", "Luna", "Jiji", "Happy", "Kirara", "Pochita", "Akamaru", "Appa", "Totoro", "Chopper", "Ranga", "Ryo-Ohki", "Ein", "Kilala", "Gigi" }, enableMethod = Anime.PetEnable, method = Anime.Pet, disableMethod = Anime.PetDisable, toolTip = "A pet follows you around, like Tianlu, Pikachu, Garfield, Wheatley or a noob. Pick one in the settings. Rub it to pet it. Hold both <color=green>grips</color> around its chest to pick it up, or press one <color=green>grip</color> on the back of its neck to lift it by the scruff. Let go of it at your shoulder or on top of your head and it stays there. The two cores roll around, and you grab them by their handles with either <color=green>grip</color>, or both. Throw one up and it is knocked out for a bit if you do not catch it. The Space Core never stops talking until you pick it up. Pets use your portals too. Hold <color=green>B</color> and let go to throw it some food.", settings = "Change Anime Pet", legal = true},
                new Module { name = "Pet Fetch", displayName = $"Pet Fetch {Bracket("green", "X, T")}", aliases = new[] { "Throw Ball", "Laser Dot", "Laser Pointer", "Anime Pet" }, enableMethod = PetFetch.Enable, method = PetFetch.Update, disableMethod = PetFetch.Disable, toolTip = "Hold <color=green>X</color> for a ball and let go to throw it, and your Anime Pet brings it back. Hold <color=green>trigger</color> to shine a laser dot for it to hunt. Pets of others with this mod join in.", legal = true},

                new Module { name = "No Anime Music", enableMethod =() => Anime.ToggleMusic(false), disableMethod =() => Anime.ToggleMusic(true), toolTip = "Turns off the music of the auras and domains. Works on the next one you make.", legal = true},
                new Module { name = "Friends Only Anime", enableMethod =() => AnimeNet.FriendsOnly = true, disableMethod =() => AnimeNet.FriendsOnly = false, toolTip = "Only shows your anime mods and pet to your friends, and only shows you theirs. Without this, everyone in the room who uses an anime mod of this menu sees them.", legal = true},
                new Module { name = "No Explosion Collapse", enableMethod =() => Anime.CollapseAfter = false, disableMethod =() => Anime.CollapseAfter = true, toolTip = "Stops you from falling over after a full Explosion Magic.", legal = true}
            },

            ["Legacy Mods"] = new[]
            {
                new Module { name = "Exit Legacy Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},

                new Module { master = true, name = "Zone Instant Crash Gun", aliases = new[] { "Crash Gun", "App Quit Gun" }, method = Master.ZoneAppQuitGun, legacy = true, toolTip = "Shoot someone to instantly crash them."},
                new Module { master = true, name = "Zone Instant Crash All", aliases = new[] { "Crash All", "App Quit All" }, method = Master.ZoneAppQuitAll, isTogglable = false, legacy = true, toolTip = "Instantly crashes everyone in ghost reactor."},
                new Module { master = true, name = "Zone Instant Crash Touch", aliases = new[] { "Crash Touch", "App Quit Touch" }, method = Master.ZoneAppQuitTouch, legacy = true, toolTip = "Touch someone to instantly crash them."},
                new Module { master = true, name = "Zone Instant Crash On Touch", aliases = new[] { "Crash On Touch", "App Quit On Touch" }, method = Master.ZoneAppQuitOnTouch, legacy = true, toolTip = "When someone touches you, they will instantly crash."},
                new Module { master = true, name = "Zone Instant Crash Aura", aliases = new[] { "Crash Aura", "App Quit Aura" }, method = Master.InstantCrashAura, legacy = true, toolTip = "Instantly crashes everyone that comes near you."},
                new Module { master = true, name = "Zone Instant Crash On Enter", aliases = new[] { "Crash On Enter", "App Quit On Enter" }, enableMethod =() => iiMenu.Patches.Safety.AppQuitOnEnter.enabled = true, disableMethod =() => iiMenu.Patches.Safety.AppQuitOnEnter.enabled = false, legacy = true, toolTip = "When someone enters your zone, they will instantly crash."},

                new Module { master = true, name = "Beach Score Orange", method =() => Master.BeachScore(1), isTogglable = false, legacy = true, toolTip = "Makes the orange team in beach score by 1. Requires master client."},
                new Module { master = true, name = "Beach Score Blue", method =() => Master.BeachScore(0), isTogglable = false, legacy = true, toolTip = "Makes the blue team in beach score by 1. Requires master client."},

                new Module { name = "Arcade Teleporter Effect Spam", method = Fun.ArcadeTeleporterEffectSpam, legacy = true, toolTip = "Spams the effects on the virtual stump teleporters in the arcade when holding <color=green>trigger</color>."},
                new Module { name = "Stump Teleporter Effect Spam", method = Fun.StumpTeleporterEffectSpam, legacy = true, toolTip = "Spams the effects on the virtual stump teleporter in forest when holding <color=green>trigger</color>."},

                new Module { name = "Unload Map Gun", method = iiMenu.Modules.Categories.Legacy.UnloadMapGun, legacy = true, toolTip = "Forcefully unloads the current custom map when your hand points at someone." },
                new Module { name = "Unload Map All", aliases = new[] { "Force Unload Custom Map" }, method = iiMenu.Modules.Categories.Legacy.ForceUnloadCustomMap, isTogglable = false, legacy = true, toolTip = "Forcefully unloads the current custom map for everyone." },
                new Module { name = "Unload Map Aura", method = iiMenu.Modules.Categories.Legacy.UnloadMapAura, legacy = true, toolTip = "Forcefully unloads the current custom map whenever someone gets near you." },
                new Module { name = "Serversided Size Changer", method = iiMenu.Modules.Categories.Legacy.SizeChanger, enableMethod = iiMenu.Modules.Categories.Legacy.SizeChanger, disableMethod = iiMenu.Modules.Categories.Legacy.DisableSizeChanger, legacy = true, toolTip = "Increase your size by holding <color=green>trigger</color>, and decrease your size by holding <color=green>grip</color>. Everyone can see you grow or shrink." },
                new Module { name = "Long Name", method = iiMenu.Modules.Categories.Legacy.LongName, isTogglable = false, legacy = true, toolTip = "Makes your name really long." },


                new Module { name = "Guardian Kick Gun", method = Overpowered.GuardianKickGun, legacy = true, toolTip = "Kicks whoever your hand desires if you're the guardian." },
                new Module { name = "Guardian Kick All", method = Overpowered.GuardianKickAll, isTogglable = false, legacy = true, toolTip = "Kicks everyone in the room if you're the guardian, while holding <color=green>trigger</color>." },
                new Module { name = "Guardian Crash Gun", method = Overpowered.GuardianCrashGun, legacy = true, toolTip = "Crashes whoever your hand desires if you're the guardian." },
                new Module { name = "Guardian Crash All", method = Overpowered.GuardianCrashAll, isTogglable = false, legacy = true, toolTip = "Crashes everyone in the room if you're the guardian, while holding <color=green>trigger</color>." },
                new Module { name = "Guardian Kick Aura", method = Overpowered.GuardianKickAura, isTogglable = false, legacy = true, toolTip = "Kicks nearby players if you're the guardian." },
                new Module { name = "Guardian Kick On Touch", method = Overpowered.GuardianKickOnTouch, isTogglable = false, legacy = true, toolTip = "Kicks players that touch you if you're the guardian." },
                new Module { name = "Guardian Crash Aura", method = Overpowered.GuardianCrashAura, isTogglable = false, legacy = true, toolTip = "Crashes nearby players if you're the guardian." },
                new Module { name = "Guardian Crash On Touch", method = Overpowered.GuardianCrashOnTouch, isTogglable = false, legacy = true, toolTip = "Crashes players that touch you if you're the guardian." },
                new Module { name = "Guardian Obliterate Gun", method = Overpowered.GuardianObliterateGun, legacy = true, toolTip = "Obliterates whoever your hand desires if you're the guardian." },
                new Module { name = "Guardian Obliterate All", method = Overpowered.GuardianObliterateAll, isTogglable = false, legacy = true, toolTip = "Obliterates everyone in the room if you're the guardian, while holding <color=green>trigger</color>." },
                new Module { name = "Undo Guardian", method = Overpowered.UndoGuardian, isTogglable = false, legacy = true, toolTip = "Ejects you from the guardian role."},
                new Module { name = "Guardian Spaz Gun", method = Overpowered.GuardianSpazGun, legacy = true, toolTip = "Flings whoever your hand desires in a random direction if you're the guardian."},
                new Module { name = "Guardian Spaz All", method = Overpowered.GuardianSpazAll, isTogglable = false, legacy = true, toolTip = "Flings everyone in the room in random directions if you're the guardian."},
                new Module { name = "Guardian Orbit Gun", method = Overpowered.GuardianOrbitGun, legacy = true, toolTip = "Flings whoever your hand desires away from you if you're the guardian."},
                new Module { name = "Guardian To Point All", method = Overpowered.GuardianToPointAll, legacy = true, toolTip = "Flings everyone in the room towards wherever your hand desires if you're the guardian."},

                new Module { name = "Team Color Self", method = Overpowered.TeamColorSelf, isTogglable = false, legacy = true, toolTip = "Sets your monke ball team color." },
                new Module { name = "Team Color Gun", method = Overpowered.TeamColorGun, legacy = true, toolTip = "Sets the monke ball team color of whoever your hand desires." },
                new Module { name = "Team Color All", method = Overpowered.TeamColorAll, isTogglable = false, legacy = true, toolTip = "Sets everyone's monke ball team color in the room." },
                ButtonHelper.Create("ctcColor", () => Overpowered.TeamColorNames, Overpowered.teamColorIndex, Overpowered.ApplyTeamColor, "Changes the team color used by the team color mods.", overlapText: "Change Team Color"),

                new Module { name = "Strobe Color Self", method = Overpowered.StrobeColorSelf, isTogglable = false, legacy = true, toolTip = "Strobes your color." },
                new Module { name = "Strobe Color Gun", method = Overpowered.StrobeColorGun, legacy = true, toolTip = "Strobes the color of whoever your hand desires." },
                new Module { name = "Strobe Color All", method = Overpowered.StrobeColorAll, isTogglable = false, legacy = true, toolTip = "Strobes everyone's color in the room." },

            },
            ["Seasonal Mods"] = new[]
            {
                new Module { name = "Exit Seasonal Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page."},

                new Module { name = "Disable Christmas Lights", enableMethod = Important.DisableChristmasLights, disableMethod = Important.EnableChristmasLights, toolTip = "Hides the Christmas lights and their wires on every map."},

                // Halloween (Lucy)
                new Module { name = "Spawn Red Lucy", method = Fun.SpawnRedLucy, isTogglable = false, toolTip = "Summons the red lucy in forest." },
                new Module { name = "Spawn Blue Lucy", method = Fun.SpawnBlueLucy, isTogglable = false, toolTip = "Summons the blue lucy in forest." },
                new Module { name = "Despawn Lucy", method = Fun.DespawnLucy, isTogglable = false, toolTip = "Despawns lucy in forest." },
                new Module { name = "Lucy Chase Self", method =() => Fun.LucyChase(Networking.LocalPlayer), isTogglable = false, toolTip = "Makes lucy chase you." },
                new Module { name = "Lucy Chase Gun", method = Fun.LucyChaseGun, toolTip = "Makes lucy chase whoever your hand desires." },
                new Module { name = "Lucy Attack Self", method =() => Fun.LucyAttack(Networking.LocalPlayer), isTogglable = false, toolTip = "Makes lucy attack you." },
                new Module { name = "Lucy Attack Gun", method = Fun.LucyAttackGun, toolTip = "Makes lucy attack whoever your hand desires." },
                new Module { name = "Lucy Attack All", method = Fun.LucyAttackAll, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Makes lucy attack everyone in the room." },
                new Module { name = "Lucy Harass Gun", method = Fun.LucyHarassGun, toolTip = "Makes lucy attack harass your hand desires." },
                new Module { name = "Move Lucy Gun", method = Fun.MoveLucyGun, toolTip = "Moves lucy to wherever your hand desires." },
                new Module { name = "Spaz Lucy", method = Fun.SpazLucy, toolTip = "Gives lucy a seizure." },
                new Module { name = "Break Lucy", method =() => { Fun.SpazLucy(); Fun.lucyDelay = 0f; }, toolTip = "Breaks lucy." },
                new Module { name = "Annoying Lucy", method = Fun.AnnoyingLucy, toolTip = "Makes lucy really annoying, by attacking everyone and making sounds of the bells." },
                new Module { name = LucyGhost.Name, enableMethod = LucyGhost.Enable, method = LucyGhost.Update, disableMethod = LucyGhost.Disable, toolTip = "Turns you into Lucy, with her sounds played through your microphone. Fly where you look with your <color=green>left joystick</color> or <color=green>WASD</color>, you get faster the longer you chase. Anyone you touch gets grabbed. Press <color=green>A</color> or <color=green>E</color> to vanish and rise again, press <color=green>X</color> or <color=green>F</color> to ring the bells and rise red." },
                new Module { name = "Fast Lucy", method = Fun.FastLucy, toolTip = "Makes lucy become really fast." },
                new Module { name = "Slow Lucy", method = Fun.SlowLucy, toolTip = "Makes lucy become really slow." },
                new Module { name = "Freeze Lucy", method = Fun.FreezeLucy, toolTip = "Makes lucy stop moving." },
                new Module { master = true, name = "Restless Lucy", enableMethod = Lucy.EnableRestless, disableMethod = Lucy.DisableRestless, toolTip = "Makes Lucy rise way more often, never giving anyone a break. Requires master client." },
                new Module { master = true, name = "Hyper Lucy", enableMethod = Lucy.EnableHyper, disableMethod = Lucy.DisableHyper, toolTip = "Makes Lucy permanently accelerate, until she's breaking the sound barrier. Requires master client." },
                new Module { master = true, name = "Lucy Rain", method = Lucy.Rain, toolTip = "Makes Lucy gong teleport between her spawn points over and over. Requires master client." },
                new Module { master = true, name = "Banish Lucy", method = Lucy.Banish, isTogglable = false, toolTip = "Sends Lucy 50 meters into the ground. Requires master client." },
                new Module { name = "Rainbow Lucy", method = Lucy.RainbowColor, disableMethod = Lucy.ResetColor, toolTip = "Makes Lucy cycle through the colors of the rainbow." },
                new Module { master = true, name = "Lucy Pet", enableMethod = Lucy.EnablePet, disableMethod = Lucy.DisablePet, toolTip = "Makes Lucy follow you around like a pet, and she can never grab you. Requires master client." },
                new Module { master = true, name = "Lucy Steer Gun", method = Lucy.SteerGun, toolTip = "Remote control Lucy, sending her wherever your hand desires. Hold trigger to steer. Requires master client." },
                new Module { master = true, name = "Lucy Grab Gun", method = Lucy.GrabGun, toolTip = "Teleports Lucy straight at whoever your hand desires and makes her grab them. Requires master client." },
                new Module { master = true, name = "Lucy Bodyguard", method = Lucy.Bodyguard, disableMethod = Fun.DespawnLucy, toolTip = "Makes Lucy hunt down anyone who gets within 25 meters of you. Requires master client." },
                new Module { master = true, name = "Lucy Siege", method = Lucy.Siege, disableMethod = Fun.DespawnLucy, toolTip = "Makes Lucy grab a random player every 2 seconds, non stop. Requires master client." },
                new Module { master = true, name = "Carry Lucy", enableMethod = Lucy.EnableCarry, method = Lucy.Carry, disableMethod = Lucy.DisableCarry, toolTip = "Picks Lucy up and lets everyone watch you carry the ghost around in your hand. Requires master client." },
                new Module { name = "Lucy Flight", enableMethod = Lucy.EnableFlight, method = Lucy.Flight, disableMethod = Lucy.DisableFlight, toolTip = "Makes Lucy carry you up into the sky. Everyone sees you levitating, and she grabs you on your screen." },
                new Module { name = "Ride Lucy", method = Lucy.RideLucy, toolTip = "Repeatedly teleports you on top of Lucy's head." },
                new Module { name = "Lucy Physics", enableMethod = Lucy.Enable_LucyPhysics, method = Lucy.LucyPhysToggle, disableMethod = Lucy.Disable_LucyPhysics, toolTip = "Gives Lucy a rigidbody, letting her tumble and ragdoll around under real physics." },
                new Module { name = "Bouncy Lucy", method = Lucy.BouncyLucy, isTogglable = false, toolTip = "Launches Lucy straight up into the air." },
                new Module { master = true, name = "Lucy Follow Me", method = Lucy.LucyFollowMe, isTogglable = false, toolTip = "Makes Lucy start chasing you. Requires master client." },
                new Module { master = true, name = "Lucy Float On Touch", method = Lucy.FloatOnTouch, toolTip = "Makes Lucy grab whoever touches you. Requires master client." },
                new Module { master = true, name = "Lucy Orbit", method = Lucy.Orbit, toolTip = "Makes Lucy orbit around you. Requires master client." },
                new Module { master = true, name = "Lucy Target Gun", method = Lucy.TargetGun, toolTip = "Makes Lucy chase whoever your hand desires without grabbing them. Requires master client." },
                new Module { master = true, name = "Lucy Target Spaz", method = Lucy.TargetSpaz, toolTip = "Randomizes Lucy's chase target constantly. Requires master client." },
                new Module { master = true, name = "Lucy Gun", method = Lucy.LucyGun, toolTip = "Moves Lucy to wherever your hand desires. Requires master client." },
                new Module { name = "Anti Lucy", enableMethod =() => LucyRise.enabled = true, disableMethod =() => LucyRise.enabled = false, toolTip = "Prevents Lucy from rising and carrying you off when she grabs you." },

                new Module { name = "Lurker Attack Self", method =() => Overpowered.LurkerAttack(Networking.LocalPlayer), isTogglable = false, toolTip = "Makes the lurker ghost attack you." },
                new Module { name = "Lurker Attack Gun", method = Overpowered.LurkerAttackGun, toolTip = "Makes the lurker ghost attack whoever your hand desires." },
                new Module { name = "Lurker Attack All", method = Overpowered.LurkerAttackAll, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Makes the lurker ghost attack everyone in the room." },
                new Module { name = "Move Lurker Gun", method = Overpowered.MoveLurkerGun, toolTip = "Moves the lurker ghost to wherever your hand desires." },
                new Module { name = "Despawn Lurker", method = Overpowered.DespawnLurker, isTogglable = false, toolTip = "Despawns the lurker ghost." },
                new Module { name = "Spaz Lurker", method = Overpowered.SpazLurker, toolTip = "Gives the lurker ghost a seizure." },
                new Module { name = "Break Lurker", method = Overpowered.BreakLurker, toolTip = "Breaks the lurker ghost." },
                new Module { name = "Annoying Lurker", method = Overpowered.AnnoyingLurker, toolTip = "Makes the lurker ghost really annoying, by attacking everyone." },
                new Module { name = "Become Lurker", method = Overpowered.BecomeLurker, disableMethod =() => { Rig.EnableRig(); ViewSerialization.OverrideSerialization = null; }, toolTip = "Turns you into the lurker ghost." },
                new Module { name = "Anti Lurker", enableMethod =() => LurkerStates.enabled = true, disableMethod =() => LurkerStates.enabled = false, toolTip = "Prevents the lurker ghost from possessing you." },

                new Module { name = "No Respawn Purple Flower", enableMethod =() => Flowers.SetRespawnDistance("PurpleFlowerThrowable"), disableMethod =() => Flowers.SetRespawnDistance("PurpleFlowerThrowable", 50f), toolTip = "Doesn't respawn the purple flower if it goes too far outside the bounds of forest."},
                new Module { name = "No Respawn Yellow Flower", enableMethod =() => Flowers.SetRespawnDistance("YellowFlowerThrowable"), disableMethod =() => Flowers.SetRespawnDistance("YellowFlowerThrowable", 50f), toolTip = "Doesn't respawn the yellow flower if it goes too far outside the bounds of forest."},
                new Module { name = "No Respawn Red Flower", enableMethod =() => Flowers.SetRespawnDistance("RedFlowerThrowable"), disableMethod =() => Flowers.SetRespawnDistance("RedFlowerThrowable", 50f), toolTip = "Doesn't respawn the red flower if it goes too far outside the bounds of forest."},
                new Module { name = "No Respawn Green Flower", enableMethod =() => Flowers.SetRespawnDistance("GreenFlowerThrowable"), disableMethod =() => Flowers.SetRespawnDistance("GreenFlowerThrowable", 50f), toolTip = "Doesn't respawn the green flower if it goes too far outside the bounds of forest."},

                new Module { name = "Permanent Purple Flower", method =() => Flowers.PermanentOwnership("PurpleFlowerThrowable"), disableMethod =() => Ownership.blacklistedGuards.Clear(), toolTip = "Disables other players from grabbing the purple flower."},
                new Module { name = "Permanent Yellow Flower", method =() => Flowers.PermanentOwnership("YellowFlowerThrowable"), disableMethod =() => Ownership.blacklistedGuards.Clear(), toolTip = "Disables other players from grabbing the yellow flower."},
                new Module { name = "Permanent Red Flower", method =() => Flowers.PermanentOwnership("RedFlowerThrowable"), disableMethod =() => Ownership.blacklistedGuards.Clear(), toolTip = "Disables other players from grabbing the red flower."},
                new Module { name = "Permanent Green Flower", method =() => Flowers.PermanentOwnership("GreenFlowerThrowable"), disableMethod =() => Ownership.blacklistedGuards.Clear(), toolTip = "Disables other players from grabbing the green flower."},

                new Module { name = "Steal Purple Flower", method =() => Flowers.StealObject("PurpleFlowerThrowable"), isTogglable = false, toolTip = "Forcefully takes ownership of the purple flower from whoever has it."},
                new Module { name = "Steal Yellow Flower", method =() => Flowers.StealObject("YellowFlowerThrowable"), isTogglable = false, toolTip = "Forcefully takes ownership of the yellow flower from whoever has it."},
                new Module { name = "Steal Red Flower", method =() => Flowers.StealObject("RedFlowerThrowable"), isTogglable = false, toolTip = "Forcefully takes ownership of the red flower from whoever has it."},
                new Module { name = "Steal Green Flower", method =() => Flowers.StealObject("GreenFlowerThrowable"), isTogglable = false, toolTip = "Forcefully takes ownership of the green flower from whoever has it."},

                new Module { name = "Holster Purple Flower", method =() => Flowers.HolsterObject("PurpleFlowerThrowable", TransferrableObject.PositionState.OnRightArm), toolTip = "Holsters the purple flower on your right arm." },
                new Module { name = "Holster Yellow Flower", method =() => Flowers.HolsterObject("YellowFlowerThrowable", TransferrableObject.PositionState.OnRightArm), toolTip = "Holsters the yellow flower on your right arm." },
                new Module { name = "Holster Red Flower", method =() => Flowers.HolsterObject("RedFlowerThrowable", TransferrableObject.PositionState.OnRightArm), toolTip = "Holsters the red flower on your right arm." },
                new Module { name = "Holster Green Flower", method =() => Flowers.HolsterObject("GreenFlowerThrowable", TransferrableObject.PositionState.OnRightArm), toolTip = "Holsters the green flower on your right arm." },

                new Module { name = $"Grab Purple Flower {Bracket("green", "G")}", method =() => Flowers.ObjectToHand("PurpleFlowerThrowable"), toolTip = "Forces the purple flower into your hand when holding <color=green>grip</color>." },
                new Module { name = $"Grab Yellow Flower {Bracket("green", "G")}", method =() => Flowers.ObjectToHand("YellowFlowerThrowable"), toolTip = "Forces the yellow flower into your hand when holding <color=green>grip</color>." },
                new Module { name = $"Grab Red Flower {Bracket("green", "G")}", method =() => Flowers.ObjectToHand("RedFlowerThrowable"), toolTip = "Forces the red flower into your hand when holding <color=green>grip</color>." },
                new Module { name = $"Grab Green Flower {Bracket("green", "G")}", method =() => Flowers.ObjectToHand("GreenFlowerThrowable"), toolTip = "Forces the green flower into your hand when holding <color=green>grip</color>." },

                new Module { name = "Purple Flower Gun", method =() => Flowers.ObjectToPointGun("PurpleFlowerThrowable"), toolTip = "Moves the purple flower to wherever your hand desires." },
                new Module { name = "Yellow Flower Gun", method =() => Flowers.ObjectToPointGun("YellowFlowerThrowable"), toolTip = "Moves the yellow flower to wherever your hand desires." },
                new Module { name = "Red Flower Gun", method =() => Flowers.ObjectToPointGun("RedFlowerThrowable"), toolTip = "Moves the red flower to wherever your hand desires." },
                new Module { name = "Green Flower Gun", method =() => Flowers.ObjectToPointGun("GreenFlowerThrowable"), toolTip = "Moves the green flower to wherever your hand desires." },

                new Module { name = "Spaz Purple Flower", method =() => Flowers.SpazObject("PurpleFlowerThrowable"), toolTip = "Gives the purple flower a seizure." },
                new Module { name = "Spaz Yellow Flower", method =() => Flowers.SpazObject("YellowFlowerThrowable"), toolTip = "Gives the yellow flower a seizure." },
                new Module { name = "Spaz Red Flower", method =() => Flowers.SpazObject("RedFlowerThrowable"), toolTip = "Gives the red flower a seizure." },
                new Module { name = "Spaz Green Flower", method =() => Flowers.SpazObject("GreenFlowerThrowable"), toolTip = "Gives the green flower a seizure." },

                new Module { name = "Orbit Purple Flower", method =() => Flowers.OrbitObject("PurpleFlowerThrowable"), toolTip = "Orbits the purple flower around you." },
                new Module { name = "Orbit Yellow Flower", method =() => Flowers.OrbitObject("YellowFlowerThrowable", 90f), toolTip = "Orbits the yellow flower around you." },
                new Module { name = "Orbit Red Flower", method =() => Flowers.OrbitObject("RedFlowerThrowable", 180f), toolTip = "Orbits the red flower around you." },
                new Module { name = "Orbit Green Flower", method =() => Flowers.OrbitObject("GreenFlowerThrowable", 270f), toolTip = "Orbits the green flower around you." },

                new Module { name = "Purple Flower Aura", method =() => Flowers.ObjectAura("PurpleFlowerThrowable"), toolTip = "Teleports the purple flower around you in random positions." },
                new Module { name = "Yellow Flower Aura", method =() => Flowers.ObjectAura("YellowFlowerThrowable"), toolTip = "Teleports the yellow flower around you in random positions." },
                new Module { name = "Red Flower Aura", method =() => Flowers.ObjectAura("RedFlowerThrowable"), toolTip = "Teleports the red flower around you in random positions." },
                new Module { name = "Green Flower Aura", method =() => Flowers.ObjectAura("GreenFlowerThrowable"), toolTip = "Teleports the green flower around you in random positions." },

                new Module { name = "Ride Purple Flower", method =() => Flowers.RideObject("PurpleFlowerThrowable"), toolTip = "Repeatedly teleports you on top of the purple flower." },
                new Module { name = "Ride Yellow Flower", method =() => Flowers.RideObject("YellowFlowerThrowable"), toolTip = "Repeatedly teleports you on top of the yellow flower." },
                new Module { name = "Ride Red Flower", method =() => Flowers.RideObject("RedFlowerThrowable"), toolTip = "Repeatedly teleports you on top of the red flower." },
                new Module { name = "Ride Green Flower", method =() => Flowers.RideObject("GreenFlowerThrowable"), toolTip = "Repeatedly teleports you on top of the green flower." },

                new Module { name = "Become Purple Flower", method =() => Flowers.BecomeObject("PurpleFlowerThrowable"), disableMethod = Rig.EnableRig, toolTip = "Turns you into the purple flower." },
                new Module { name = "Become Yellow Flower", method =() => Flowers.BecomeObject("YellowFlowerThrowable"), disableMethod = Rig.EnableRig, toolTip = "Turns you into the yellow flower." },
                new Module { name = "Become Red Flower", method =() => Flowers.BecomeObject("RedFlowerThrowable"), disableMethod = Rig.EnableRig, toolTip = "Turns you into the red flower." },
                new Module { name = "Become Green Flower", method =() => Flowers.BecomeObject("GreenFlowerThrowable"), disableMethod = Rig.EnableRig, toolTip = "Turns you into the green flower." },

                new Module { name = "Destroy Purple Flower", method =() => Flowers.DestroyObject("PurpleFlowerThrowable"), toolTip = "Sends the purple flower to hell." },
                new Module { name = "Destroy Yellow Flower", method =() => Flowers.DestroyObject("YellowFlowerThrowable"), toolTip = "Sends the yellow flower to hell." },
                new Module { name = "Destroy Red Flower", method =() => Flowers.DestroyObject("RedFlowerThrowable"), toolTip = "Sends the red flower to hell." },
                new Module { name = "Destroy Green Flower", method =() => Flowers.DestroyObject("GreenFlowerThrowable"), toolTip = "Sends the green flower to hell." },

                new Module { name = "Purple Flower Size Changer", clientSided = true, method =() => Flowers.ObjectSizeChanger("PurpleFlowerThrowable"), toolTip = "Changes the purple flower's size with <color=green>trigger</color> and <color=green>grip</color>. This mod is client sided." },
                new Module { name = "Yellow Flower Size Changer", clientSided = true, method =() => Flowers.ObjectSizeChanger("YellowFlowerThrowable"), toolTip = "Changes the yellow flower's size with <color=green>trigger</color> and <color=green>grip</color>. This mod is client sided." },
                new Module { name = "Red Flower Size Changer", clientSided = true, method =() => Flowers.ObjectSizeChanger("RedFlowerThrowable"), toolTip = "Changes the red flower's size with <color=green>trigger</color> and <color=green>grip</color>. This mod is client sided." },
                new Module { name = "Green Flower Size Changer", clientSided = true, method =() => Flowers.ObjectSizeChanger("GreenFlowerThrowable"), toolTip = "Changes the green flower's size with <color=green>trigger</color> and <color=green>grip</color>. This mod is client sided." },

                new Module { name = "Lightning Time Overlay", method = Visual.StrikeTimeOverlay, disableMethod =() => Notifications.information.Remove("Lightning"), toolTip = "Displays the time until lightning strikes again." },
                new Module { name = "Spawn Lightning", clientSided = true, method = Visual.SpawnLightning, isTogglable = false, toolTip = "Spawns a manual lightning strike client sided." },

                new Module { name = "Pumpkin Watcher", enableMethod =() => WatcherEyes.enabled = true, disableMethod =() => WatcherEyes.enabled = false, toolTip = "Makes the pumpkin in stump always look at you." },
                new Module { name = "Pumpkin Gazer", enableMethod = WatcherEyes.EnableGazer, disableMethod = WatcherEyes.DisableGazer, toolTip = "Makes the pumpkin in stump instantly look at you when you look away." },
                new Module { name = "Disable Halloween Terraformer", enableMethod =() => Fun.SetHalloweenTerraformer(false), disableMethod =() => Fun.SetHalloweenTerraformer(true), toolTip = "Hides the Halloween terraformer in forest." },
                new Module { name = "Fast Broomsticks", enableMethod = Fun.FastBroomsticks, disableMethod = Fun.ResetBroomsticks, toolTip = "Makes the Halloween broomsticks in forest travel faster. Requires master client." },
                new Module { name = "Slow Broomsticks", enableMethod = Fun.SlowBroomsticks, disableMethod = Fun.ResetBroomsticks, toolTip = "Makes the Halloween broomsticks in forest travel slower. Requires master client." },

                // April Fools
                new Module { name = "Disable April Fools FX", enableMethod = Important.DisableAprilFoolsFX, disableMethod = Important.EnableAprilFoolsFX, toolTip = "Disables the April Fools effect in Gorilla Tag 2026."},

                // Other seasons/events
                new Module { name = $"Lava Splash Hands {Bracket("green", "G")}", method = Fun.LavaSplashHands, toolTip = "Splashes lava when holding <color=green>grip</color>, if you're near the lava forest map." },
                new Module { name = "Lava Splash Aura", method = Fun.LavaSplashAura, toolTip = "Splashes lava around you at random positions, if you're near the lava forest map." },
                new Module { name = "Lava Splash Gun", method = Fun.LavaSplashGun, toolTip = "Splashes lava wherever your hand desires, if you're near the lava forest map." },
                new Module { name = "Spaz Lava", method = Master.SpazLava, toolTip = "Spazzes out the lava, rapidly flooding and draining it." },
                new Module { name = "Kill Bees", method = iiMenu.Modules.Categories.Legacy.KillBees, isTogglable = false, toolTip = "Sends the bees to hell. Only works during a bee swarm event." },
                new Module { name = "Anger Bees Self", method = iiMenu.Modules.Categories.Legacy.AngerBees, isTogglable = false, toolTip = "Angers the bees on you. Only works during a bee swarm event." },
                new Module { name = "Anger Bees Gun", method = iiMenu.Modules.Categories.Legacy.AngerBeesGun, toolTip = "Angers the bees wherever your hand desires. Only works during a bee swarm event." },
                new Module { name = "Anger Bees All", method = iiMenu.Modules.Categories.Legacy.AngerBeesAll, isTogglable = false, toolTip = "Angers the bees on everyone. Only works during a bee swarm event." },
            },
            ["Regional Mods"] = new[]
            {
                new Module { name = "Exit Regional Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page."},

                new Module { name = "City Mods", method =() => CurrentCategoryName = "City Mods", isTogglable = false, toolTip = "Opens the city mods."},
                new Module { name = "Ghost Reactor Mods", method =() => CurrentCategoryName = "Ghost Reactor Mods", isTogglable = false, toolTip = "Opens the ghost reactor mods."},
                new Module { name = "Critter Mods", method =() => CurrentCategoryName = "Critter Mods", isTogglable = false, toolTip = "Opens the critters mods."},
                new Module { name = "Custom Map Mods", aliases = new[] { "Virtual Stump Mods" }, method =() => CurrentCategoryName = "Custom Map Mods", isTogglable = false, toolTip = "Opens the custom map mods tab."},
                new Module { name = "Misc Map Mods", method =() => CurrentCategoryName = "Misc Map Mods", isTogglable = false, toolTip = "Opens miscellaneous map-specific mods."},
            },

            ["Misc Map Mods"] = new[]
            {
                new Module { name = "Exit Misc Map Mods", method =() => CurrentCategoryName = "Regional Mods", isTogglable = false, toolTip = "Returns you back to the regional mods."},

                new Module { name = "Disable Space Gravity", method =() => MiscMap.ToggleSpaceGravity(false), disableMethod =() => MiscMap.ToggleSpaceGravity(true), toolTip = "Disables the main space map zone. This may fix fly."},
                new Module { name = "Disable Planet Zones", method =() => MiscMap.TogglePlanetZones(false), disableMethod =() => MiscMap.TogglePlanetZones(true), toolTip = "Disables the planet zones that rotate your character and change the velocity in the space map."},

                new Module { name = "Remove Forest Colliders", enableMethod = MiscMap.RemoveForestColliders, disableMethod = MiscMap.RestoreForestColliders, toolTip = "Removes the colliders on the roof and the entrance to tutorial inside Forest."},

                new Module { name = "Enable Forest Dome", enableMethod =() => GetObject("Environment Objects/LocalObjects_Prefab/Forest/Super Infection Zone - Forest Variant/ForestDome_Prefab").SetActive(true), disableMethod =() => GetObject("Environment Objects/LocalObjects_Prefab/Forest/Super Infection Zone - Forest Variant/ForestDome_Prefab").SetActive(false), toolTip = "Enables the dome in forest." },

                new Module { name = $"Activate All Doors {Bracket("green", "G")}", method = MiscMap.ActivateAllDoors, toolTip = "Activates all doors when holding <color=green>grip</color>."},
                new Module { name = $"Tap All Crystals {Bracket("green", "G")}", method = MiscMap.TapAllClass<GorillaCaveCrystal>, toolTip = "Taps all crystals when holding <color=green>grip</color>."},
                new Module { name = $"Tap All Bells {Bracket("green", "G")}", method = MiscMap.TapAllClass<TappableBell>, toolTip = "Taps all bells when holding <color=green>grip</color>."},
                new Module { name = "Trigger Leaf Pile Gun", method = MiscMap.TriggerLeafPileGun, toolTip = "Shows the effects on whatever leaf pile you desire."},
            },

            ["Microphone Mods"] = new[]
            {
                new Module { name = "Exit Microphone Mods", method =() => CurrentCategoryName = "Sound Mods", isTogglable = false, toolTip = "Returns you back to the sound mods."},

                new Module { name = "Soundboard", method =() => Soundboard.LoadSoundboard(), isTogglable = false, toolTip = "A working, customizable soundboard that lets you play audios through your microphone."},

                new Module { name = "Voice Jammer", enableMethod = Microphone.EnableVoiceJammer, method = Microphone.VoiceJammer, disableMethod = Microphone.DisableVoiceJammer, toolTip = "Hides static under your voice while you talk, opposite in each ear. It cancels out when heard in mono. Does not work with Legacy Microphone."},
                new Module { name = "Legacy Microphone", enableMethod =() => { VoiceRecorder.enabled = false; Microphone.ReloadMicrophone();  }, disableMethod =() => { VoiceRecorder.enabled = true; Microphone.ReloadMicrophone(); }, toolTip = "Reverts the microphone system into using the legacy input switcher. This is generally not recommended unless you know what you are doing.", legal = true },
                new Module { name = "Low Quality Microphone", enableMethod =() => Microphone.SetLowQualityMicrophone(true), disableMethod =() => Microphone.SetLowQualityMicrophone(false), toolTip = "Makes your microphone have really bad quality."},
                new Module { name = "Standalone Microphone", aliases = new[] { "Quest Microphone" }, enableMethod =() => Microphone.SetStandaloneMicrophone(true), disableMethod =() => Microphone.SetStandaloneMicrophone(false), toolTip = "Makes your microphone sound like you are playing on a standalone Quest. Does not work with Legacy Microphone."},
                new Module { name = "High Quality Microphone", enableMethod =() => Microphone.SetMicrophoneQuality(30000, 24000), disableMethod =() => Microphone.SetMicrophoneQuality(20000, 16000), toolTip = "Makes your microphone have really high quality."},
                ButtonHelper.CreateNumeric("Microphone Gain", 1, 16, 1, v => Microphone.SetMicrophoneAmplification(v), v => v <= 1 ? "None" : $"{v}x", "Amplifies your microphone. None leaves it unchanged.", true),
                ButtonHelper.CreateNumeric("Microphone Bass", -12, 12, 0, v => Microphone.SetMicrophoneBass(v), v => (v > 0 ? "+" : "") + v + "dB", "Boosts or cuts the low frequencies of your microphone.", true),
                ButtonHelper.CreateNumeric("Microphone Treble", -12, 12, 0, v => Microphone.SetMicrophoneTreble(v), v => (v > 0 ? "+" : "") + v + "dB", "Boosts or cuts the high frequencies of your microphone.", true),
                new Module { name = "Microphone Low Pass", aliases = new[] { "Muffled Microphone" }, enableMethod =() => Microphone.SetMicrophoneLowPass(true), disableMethod =() => Microphone.SetMicrophoneLowPass(false), toolTip = "Cuts the highs of your microphone. Change how much with Microphone Low Pass Power. Does not work with Legacy Microphone."},
                ButtonHelper.CreateNumeric("Microphone Low Pass Power", 1, 10, 5, v => Microphone.SetMicrophoneLowPassPower(v), v => $"{v}, {Microphone.LowPassCutoff(v) / 1000:0.0} kHz", "Changes how much Microphone Low Pass cuts. Higher sounds more muffled.", true),
                new Module { name = "Microphone Limiter", enableMethod =() => Microphone.SetMicrophoneLimiter(true), disableMethod =() => Microphone.SetMicrophoneLimiter(false), toolTip = "Levels and limits your microphone so it stays clear and loud without clipping."},
                new Module { name = "Microphone Noise Removal", aliases = new[] { "Noise Suppression", "Denoise", "Noise Gate", "Background Noise", "Krisp" }, enableMethod =() => Microphone.SetNoiseRemoval(true), disableMethod =() => Microphone.SetNoiseRemoval(false), toolTip = "Takes fan, breath and keyboard noise out of your microphone.", legal = true, settings = "Change Noise Removal Strength"},
                ButtonHelper.Create("Change Noise Removal Strength", () => Microphone.NoiseRemovalNames, 1, Microphone.ApplyNoiseRemovalStrength, "Light only takes out steady noise like fans. Strong also closes your microphone between words.", true),
                new Module { name = "Media Passthrough", enableMethod = Microphone.EnableMediaPassthrough, disableMethod = Microphone.DisableMediaPassthrough, toolTip = "Plays your music and video players (Spotify, browsers, VLC and more) through your microphone."},
                ButtonHelper.CreateNumeric("Media Passthrough Volume", 1, 50, 10, v => Microphone.SetMediaVolume(v), v => $"{v * 10}%", "Changes how loud Media Passthrough is.", true),
                ButtonHelper.CreateNumeric("Voice Detection Threshold", 0, 30, 7, v => Microphone.voiceThreshold = v / 100f, v => (v / 100f).ToString("0.00"), "Changes how loud you have to be before your microphone sends. Lower picks up quieter sounds, the game uses 0.07.", true),

                new Module { name = "Mute Microphone", method =() => Microphone.MuteMicrophone(true), disableMethod =() => Microphone.MuteMicrophone(false), toolTip = "Disables your microphone.", legal = true},
                new Module { name = "Reload Microphone", aliases = new[] { "Restart Microphone" }, method = Microphone.ReloadMicrophone, isTogglable = false,  toolTip = "Restarts / fixes your microphone.", legal = true},

                new Module { name = "Voice Changers", method =() => CurrentCategoryName = "Voice Changers", isTogglable = false, toolTip = "Brings you into a category with voice changers."},
                new Module { name = "VRChat Mic Indicators", aliases = new[] { "VRChat Microphone Indicators" }, method = Categories.Sound.MicrophoneToggle.Update, enableMethod = Categories.Sound.MicrophoneToggle.Enable, disableMethod = Categories.Sound.MicrophoneToggle.Disable, toolTip = "Tap B on your controller or press F2 on your keyboard to toggle your microphone. Orange is on; red is muted. Plays a soft chime.", legal = true},
                new Module { name = "Microphone Feedback", aliases = new[] { "Hear Self" }, method =() => Microphone.SetDebugEchoMode(true), disableMethod =() => Microphone.SetDebugEchoMode(false), toolTip = "Plays sound coming through your microphone back to your speakers.", legal = true},
                new Module { name = "Self Mute", enableMethod = Microphone.SelfMute, disableMethod = Microphone.DisableSelfMute, toolTip = "Mutes your own rig's voice audio for yourself."},
                new Module { name = "Copy Voice Gun", method = Microphone.CopyVoiceGun, disableMethod = Microphone.DisableCopyVoice, toolTip = "Copies the voice of whoever your hand desires."},

                new Module { name = "Narrate Text", aliases = new[] { "Text to Speech", "Speech Text" }, method =() => Prompt("What would you like to be narrated?", true, ("Done", () => SpeakText(keyboardInput)), ("Cancel", null)), isTogglable = false, toolTip = "Narrates the text of your desire."},
                new Module { name = "Save Narration", method =() => Prompt("What would you like the narration to say?", true, ("Yes", () => Microphone.SaveNarration(keyboardInput)), ("No", null)), isTogglable = false, toolTip = "Saves whatever you want to narrate to your soundboard."},
                new Module { name = "Mask Voice", enableMethod = Microphone.MaskVoice, disableMethod = Microphone.DisableMaskVoice, toolTip = "Masks your voice with a TTS voice."},
            },

            ["City Mods"] = new[]
            {
                new Module { name = "Exit City Mods", method =() => CurrentCategoryName = "Regional Mods", isTogglable = false, toolTip = "Returns you back to the regional mods."},


                new Module { name = "Open Basement Door", method =() => City.SetBasementDoorState(true), isTogglable = false, toolTip = "Opens the basement door."},
                new Module { name = "Open Elevator Door", method =() => City.SetElevatorDoorState(true), isTogglable = false, toolTip = "Opens the elevator door."},

                new Module { name = "Close Basement Door", method =() => City.SetBasementDoorState(false), isTogglable = false, toolTip = "Closes the basement door."},
                new Module { name = "Close Elevator Door", method =() => City.SetElevatorDoorState(false), isTogglable = false, toolTip = "Closes the elevator door."},

                new Module { name = "Spam Open Basement Door", method =() => City.SetBasementDoorState(true), toolTip = "Repeatedly opens the basement door."},
                new Module { name = "Spam Open Elevator Door", method =() => City.SetElevatorDoorState(true), toolTip = "Repeatedly opens the elevator door."},

                new Module { name = "Spam Close Basement Door", method =() => City.SetBasementDoorState(false), toolTip = "Repeatedly closes the basement door."},
                new Module { name = "Spam Close Elevator Door", method =() => City.SetElevatorDoorState(false), toolTip = "Repeatedly closes the elevator door."},

                new Module { name = "Basement Door Spam", method = City.BasementDoorSpam, toolTip = "Repeatedly opens and closes the basement door."},
                new Module { name = "Elevator Door Spam", method = City.ElevatorDoorSpam, toolTip = "Repeatedly opens and closes the elevator door."},
                new Module { name = "Elevator Proximity Sensor", method = City.ElevatorProximitySensor, disableMethod = City.DisableElevatorProximitySensor, toolTip = "Opens the ghost reactor elevator door when you get near it, and closes it when you walk away." },

                new Module { name = "Send Elevator To Mall", method = City.SendElevatorToMall, isTogglable = false, toolTip = "Sends the city elevator to the mall." },
                new Module { name = "Send Elevator To City", method = City.SendElevatorToCity, isTogglable = false, toolTip = "Sends the city elevator to the city." },
                new Module { name = "Send Elevator To Ghost Reactor", method = City.SendElevatorToGhostReactor, isTogglable = false, toolTip = "Sends the city elevator to the ghost reactor." },
                new Module { name = "Send Elevator To Monke Blocks", method = City.SendElevatorToMonkeBlocks, isTogglable = false, toolTip = "Sends the city elevator to monke blocks." },
                new Module { name = "Send Elevator To Ghost Entrance", method = City.SendElevatorToGhostEntrance, isTogglable = false, toolTip = "Sends the city elevator to the ghost entrance." },
                new Module { name = "Send Elevator To Fossil Hunt", method = City.SendElevatorToFossilHunt, isTogglable = false, toolTip = "Sends the city elevator to the fossil hunt map." },
                new Module { name = "Send Elevator To GravDash", method = City.SendElevatorToGravDash, isTogglable = false, toolTip = "Sends the city elevator to the gravdash map." },
                new Module { name = "Send Elevator To OG Basement", method = City.SendElevatorToOGBasement, isTogglable = false, toolTip = "Sends the city elevator to the OG basement." },
                new Module { name = "Send Elevator To Lava", method = City.SendElevatorToLava, isTogglable = false, toolTip = "Sends the lava map elevator." },

                new Module { name = "Cosmetic Spoof", enableMethod = Cosmetics.TryOnAnywhere, disableMethod = Cosmetics.TryOffAnywhere, toolTip = "Lets you try on cosmetics from anywhere. Enable this mod after wearing the cosmetics." },
                new Module { name = "Break Tryon", method = Fun.BreakTryon, isTogglable = false, toolTip = "Breaks the tryon stand and allows you to steal cosmetics, or wear multiple at the same time."},
                new Module { name = "Fix Tryon", method = Fun.FixTryon, isTogglable = false, toolTip = "Fixes the tryon stand."},
                new Module { name = "Get All Tryon Cosmetics", method = Fun.GetAllTryonCosmetics, isTogglable = false, toolTip = "Equips every tryon cosmetic, all server sided."},
                new Module { name = "Remove All Tryon Cosmetics", method = Fun.RemoveAllTryonCosmetics, isTogglable = false, toolTip = "Removes all the tryon cosmetics."},
                new Module { name = "Add VIM Cosmetics To Cart", method = Fun.AddVIMCosmeticsToCart, isTogglable = false, toolTip = "Adds the VIM cosmetics to your cart."},
                new Module { name = "Hear Server Mic", aliases = new[] { "Hear Server Microphone" }, method = Fun.HearServerMic, isTogglable = false, toolTip = "Lets you hear how you sound to others."},
                new Module { name = "Deafen Master", method = Fun.DeafenMaster, isTogglable = false, toolTip = "Makes the current master client not be able to hear anyone."},
                new Module { name = "Spawn Bracelet", method =() => Fun.SetBracelet(true), isTogglable = false, toolTip = "Gives you the friendship bracelet."},
                new Module { name = "Remove Bracelet", method =() => Fun.SetBracelet(false), isTogglable = false, toolTip = "Removes the friendship bracelet."},
                new Module { name = "Spam Bracelet", method = Fun.SpamBracelet, toolTip = "Toggles the friendship bracelet on and off constantly."},

                new Module { name = "Store Free Cosmetic Effect Spam", method = City.StoreFreeCosmeticEffectSpam, toolTip = "Spams the free cosmetic claim effect at the city department store kiosk."},
                new Module { name = "City Free Cosmetic Effect Spam", method = City.CityFreeCosmeticEffectSpam, toolTip = "Spams the free cosmetic claim effect at the city VIM Week claim kiosk."},
            },


            ["Ghost Reactor Mods"] = new[]
            {
                new Module { name = "Exit Ghost Reactor Mods", method =() => CurrentCategoryName = "Regional Mods", isTogglable = false, toolTip = "Returns you back to the regional mods."},

                new Module { name = "Entity Mods", method =() => CurrentCategoryName = "Entity Mods", isTogglable = false, toolTip = "Opens the entity mods."},
                new Module { name = "Destroy All Enemies", method = GhostReactorMods.DestroyAllEnemies, isTogglable = false, toolTip = "Destroys every enemy entity in the ghost reactor."},

                new Module { master = true, name = "Ghost Reactor Freeze Gun", method = Master.GhostReactorFreezeGun, toolTip = "Freezes whoever your hand desires in the ghost reactor."},
                new Module { master = true, name = "Ghost Reactor Freeze All", method = Master.GhostReactorFreezeAll, toolTip = "Freezes everyone in the ghost reactor."},
                new Module { master = true, name = "Ghost Reactor Crash Gun", method = Master.GhostReactorCrashGun, toolTip = "Crashes whoever your hand desires in the ghost reactor."},
                new Module { master = true, name = "Ghost Reactor Crash All", method = Master.GhostReactorCrashAll, toolTip = "Crashes everyone in the ghost reactor."},
                new Module { master = true, name = "Ghost Reactor Kick Gun", method = Master.ZoneKickGun, toolTip = "Shoot someone in ghost reactor to kick them from the lobby."},
                new Module { master = true, name = "Ghost Reactor Kick All", method = Master.ZoneKickAll, isTogglable = false, toolTip = "Kicks everyone in ghost reactor from the lobby, starting from the top down."},
                new Module { master = true, name = "Ghost Reactor Kick Touch", method = Master.ZoneKickTouch, toolTip = "Touch someone in ghost reactor to kick them from the lobby."},
                new Module { master = true, name = "Ghost Reactor Kick On Touch", method = Master.ZoneKickOnTouch, toolTip = "When someone in ghost reactor touches you, they will get kicked from the lobby."},
                new Module { master = true, name = "Ghost Reactor Kick Aura", method = Master.ZoneKickAura, toolTip = "Kicks everyone that comes near you in ghost reactor."},
                new Module { master = true, name = "Ghost Reactor Break Movement Gun", method = Master.BreakMovementGun, toolTip = "Breaks the movement of whoever your hand desires. The target must be in ghost reactor. Requires master client."},
                new Module { master = true, name = "Ghost Reactor Break Movement All", method = Master.BreakMovementAll, isTogglable = false, toolTip = "Breaks the movement of everyone in ghost reactor. Requires master client."},
                new Module { master = true, name = "Ghost Reactor Break Movement All Except Gun", method = Master.BreakMovementAllExceptGun, toolTip = "Breaks the movement of everyone except whoever your hand desires. Targets must be in ghost reactor. Requires master client."},
                new Module { master = true, name = "Ghost Reactor Break Movement Touch", method = Master.BreakMovementTouch, toolTip = "Breaks the movement of whoever you touch. They must be in ghost reactor. Requires master client."},
                new Module { master = true, name = "Ghost Reactor Break Movement On Touch", method = Master.BreakMovementOnTouch, toolTip = "Breaks the movement of whoever touches you. They must be in ghost reactor. Requires master client."},
                new Module { master = true, name = "Ghost Reactor Fix Movement All", method = Master.FixMovementAll, isTogglable = false, toolTip = "Fixes everyone movement. Requires master client."},
            },

            ["Critter Mods"] = new[]
            {
                new Module { name = "Exit Critter Mods", method =() => CurrentCategoryName = "Regional Mods", isTogglable = false, toolTip = "Returns you back to the regional mods."},
                new Module { master = true, name = "Break Critters", method = Critters.BreakCritters, isTogglable = false, toolTip = "Breaks the critters equipment. Requires master client."},

                new Module { name = $"Critter Spam {Bracket("green", "G")}", method = Critters.CritterSpam, toolTip = "Spawns critters on your hand when holding <color=green>grip</color>"},
                new Module { name = $"Critter Minigun {Bracket("green", "G")}", method = Critters.CritterMinigun, toolTip = "Shoots critters out of your hand when holding <color=green>grip</color>"},
                new Module { name = "Critter Gun", method = Critters.CritterGun, toolTip = "Spawns critters at wherever your hand desires."},
                new Module { name = $"Critter Sticky Goo Spam {Bracket("green", "G")}", method =() => Critters.ObjectSpam(CrittersActor.CrittersActorType.StickyGoo), toolTip = "Spams sticky goo in your hand when holding <color=green>grip</color>"},
                new Module { name = $"Critter Food Spam {Bracket("green", "G")}", method =() => Critters.ObjectSpam(CrittersActor.CrittersActorType.Food), toolTip = "Spams food in your hand when holding <color=green>grip</color>"},
                new Module { name = $"Critter Noise Maker Spam {Bracket("green", "G")}", method =() => Critters.ObjectSpam(CrittersActor.CrittersActorType.NoiseMaker), toolTip = "Spams noise makers in your hand when holding <color=green>grip</color>"},
                new Module { name = $"Critter Stun Bomb Spam {Bracket("green", "G")}", method =() => Critters.ObjectSpam(CrittersActor.CrittersActorType.StunBomb), toolTip = "Spams stun bombs in your hand when holding <color=green>grip</color>"},
                new Module { name = $"Critter Sticky Trap Spam {Bracket("green", "G")}", method =() => Critters.ObjectSpam(CrittersActor.CrittersActorType.StickyTrap), toolTip = "Spams sticky traps in your hand when holding <color=green>grip</color>"},
                new Module { name = "Critter Sticky Goo Gun", method =() => Critters.ObjectGun(CrittersActor.CrittersActorType.StickyGoo), toolTip = "Spams sticky goo at wherever your hand desires."},
                new Module { name = "Critter Food Gun", method =() => Critters.ObjectGun(CrittersActor.CrittersActorType.Food), toolTip = "Spams food at wherever your hand desires."},
                new Module { name = "Critter Noise Maker Gun", method =() => Critters.ObjectGun(CrittersActor.CrittersActorType.NoiseMaker), toolTip = "Spams noise makers at wherever your hand desires."},
                new Module { name = "Critter Stun Bomb Gun", method =() => Critters.ObjectGun(CrittersActor.CrittersActorType.StunBomb), toolTip = "Spams stun bombs at wherever your hand desires."},
                new Module { name = "Critter Sticky Trap Gun", method =() => Critters.ObjectGun(CrittersActor.CrittersActorType.StickyTrap), toolTip = "Spams sticky traps at wherever your hand desires."},
                new Module { name = $"Critter Shockwave Effect Spam {Bracket("green", "G")}", method =() => Critters.EffectSpam(CrittersManager.CritterEvent.StunExplosion), toolTip = "Spams the shockwave particles in your hand when holding <color=green>grip</color>."},
                new Module { name = $"Critter Sticky Effect Spam {Bracket("green", "G")}", method =() => Critters.EffectSpam(CrittersManager.CritterEvent.StickyDeployed), toolTip = "Spams the sticky particles in your hand when holding <color=green>grip</color>"},
                new Module { name = $"Critter Eating Effect Spam {Bracket("green", "G")}", method =() => Critters.EffectSpam(CrittersManager.CritterEvent.StickyTriggered), toolTip = "Spams the sticky eating particles in your hand when holding <color=green>grip</color>"},
                new Module { name = $"Critter Noise Effect Spam {Bracket("green", "G")}", method =() => Critters.EffectSpam(CrittersManager.CritterEvent.NoiseMakerTriggered), toolTip = "Spams the noise particles in your hand when holding <color=green>grip</color>"},
                new Module { name = $"Critter Particle Effect Spam {Bracket("green", "G")}", method =() => Critters.EffectSpam((CrittersManager.CritterEvent)Random.Range(0, 4)), toolTip = "Spams every particle in your hand when holding <color=green>grip</color>"},
                new Module { name = "Critter Shockwave Effect Gun", method =() => Critters.EffectGun(CrittersManager.CritterEvent.StunExplosion), toolTip = "Spams the shockwave particles at wherever your hand desires."},
                new Module { name = "Critter Sticky Effect Gun", method =() => Critters.EffectGun(CrittersManager.CritterEvent.StickyDeployed), toolTip = "Spams the sticky particles at wherever your hand desires."},
                new Module { name = "Critter Eating Effect Gun", method =() => Critters.EffectGun(CrittersManager.CritterEvent.StickyTriggered), toolTip = "Spams the sticky eating particles at wherever your hand desires."},
                new Module { name = "Critter Noise Effect Gun", method =() => Critters.EffectGun(CrittersManager.CritterEvent.NoiseMakerTriggered), toolTip = "Spams the noise particles at wherever your hand desires."},
                new Module { name = "Critter Particle Effect Gun", method =() => Critters.EffectGun((CrittersManager.CritterEvent)Random.Range(0, 4)), toolTip = "Spams every particle at wherever your hand desires."},

                new Module { name = "Disable Critters Dome", enableMethod =() => GetObject("Critters/Critters_Environment/Landscape/Critters_Landscape_Dome").SetActive(false), disableMethod =() => GetObject("Critters/Critters_Environment/Landscape/Critters_Landscape_Dome").SetActive(true), toolTip = "Disables the critters dome." },
            },

            ["Rope Mods"] = new[]
            {
                new Module { name = "Exit Rope Mods", method =() => CurrentCategoryName = "Holdable Mods", isTogglable = false, toolTip = "Returns you back to the holdable mods."},

                new Module { name = "Fast Ropes", enableMethod =() => RopeAttach.enabled = true, disableMethod =() => RopeAttach.enabled = false, toolTip = "Makes ropes go five times faster when jumping on them.", settings = "Change Fast Ropes Speed"},
                new Module { name = "Joystick Rope Control", method = Rope.JoystickRopeControl, isTogglable = false, toolTip = "Controls the nearest rope with your joystick." },
                new Module { name = "Spaz Rope Gun", method = Rope.SpazRopeGun, toolTip = "Spazzes out whatever rope your hand desires." },
                new Module { name = "Spaz All Ropes", method = Rope.SpazAllRopes, isTogglable = false, toolTip = "Spazzes out a random rope while holding <color=green>trigger</color>." },
                new Module { name = "Spaz Grabbed Ropes", method = Rope.SpazGrabbedRopes, isTogglable = false, toolTip = "Spazzes out a random rope someone's currently holding." },
                new Module { name = "Fling Rope Gun", method = Rope.FlingRopeGun, toolTip = "Flings whatever rope your hand desires." },
                new Module { name = "Fling Rope Up Gun", method = Rope.FlingRopeUpGun, isTogglable = false, toolTip = "Flings whatever rope your hand desires upwards." },
                new Module { name = "Freeze Rope Gun", method = Rope.FreezeRopeGun, isTogglable = false, toolTip = "Freezes whatever rope your hand desires." },
                new Module { name = "Control Rope Gun", method = Rope.ControlRopeGun, isTogglable = false, toolTip = "Flings whatever rope your hand desires in the direction your hand is pointing." },
                new Module { name = "Fling Held Rope Up", method = Rope.FlingHeldRopeUp, toolTip = "Flings the rope you are holding upwards when holding <color=green>trigger</color>." },
                new Module { name = "Fling Held Rope Forwards", method = Rope.FlingHeldRopeForwards, toolTip = "Flings the rope you are holding in the direction your head is facing when holding <color=green>trigger</color>." },
                new Module { name = "Freeze Held Rope", method = Rope.FreezeHeldRope, toolTip = "Freezes the rope you are holding when holding <color=green>trigger</color>." },
                new Module { name = "Fling All Ropes Gun", method = Rope.FlingAllRopesGun, toolTip = "Flings a random rope towards wherever your hand desires." },
                new Module { name = "Rope Grab Reach", method = Rope.RopeGrabReach, disableMethod =() => Climbing.enabled = false, toolTip = "Allows you to grab ropes from farther away."},
            },

            ["Holdable Mods"] = new[]
            {
                new Module { name = "Exit Holdable Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page."},

                new Module { name = "Rope Mods", method =() => CurrentCategoryName = "Rope Mods", isTogglable = false, toolTip = "Opens the rope mods."},

                new Module { name = "Fast Gliders", enableMethod =() => Gliders.ModifyGliderSpeed(0.5f, 0.5f), disableMethod =() => Gliders.ModifyGliderSpeed(0.1f, 0.2f), toolTip = "Makes the gliders fast."},
                new Module { name = "Slow Gliders", enableMethod =() => Gliders.ModifyGliderSpeed(0.05f, 0.05f), disableMethod =() => Gliders.ModifyGliderSpeed(0.1f, 0.2f), toolTip = "Makes the gliders slow."},
                new Module { name = "Glider Blind Gun", method = Gliders.GliderBlindGun, toolTip = "Moves all of the gliders to whoever your hand desires' faces." },
                new Module { name = "Glider Blind All", method = Gliders.GliderBlindAll, toolTip = "Moves all of the gliders to everyone's faces." },
                new Module { name = "No Respawn Gliders", enableMethod =() => GliderRespawn.enabled = true, disableMethod =() => GliderRespawn.enabled = false, toolTip = "Doesn't respawn gliders that go too far outside the bounds of clouds."},
                new Module { name = "Anti Grab", enableMethod =() => GuardianGrabs.enabled = true, disableMethod =() => GuardianGrabs.enabled = false, toolTip = "Prevents players from picking you up in guardian."},
                new Module { name = "Anti Knockback", enableMethod =() => KnockbackOverride.enabled = true, disableMethod =() => KnockbackOverride.enabled = false, toolTip = "Prevents any force from knocking you back."},
                new Module { name = "Multiply Knockback", enableMethod =() => KnockbackMultiplier.enabled = true, disableMethod =() => KnockbackMultiplier.enabled = false, toolTip = "Multiplies your knockback by an amount set in settings.", settings = "Knockback Multiplication Amount"},
                new Module { name = "Multiply Self Knockback", enableMethod =() => SelfKnockback.enabled = true, disableMethod =() => SelfKnockback.enabled = false, toolTip = "Multiplies your projectile knockback by an amount set in settings."},
                new Module { name = "Fast Throw", method =() => { VelocityTracking.enabled = true; VelocityTracking.multipleFactor = 10f; }, disableMethod =() => VelocityTracking.enabled = false, toolTip = "Multiplies your throw factor by 10."},
                new Module { name = "Slow Throw", method =() => { VelocityTracking.enabled = true; VelocityTracking.multipleFactor = 0.1f; }, disableMethod =() => VelocityTracking.enabled = false, toolTip = "Multiplies your throw factor by 0.1."},
                new Module { name = "Steal Hoverboard Skin Gun", method = Hoverboards.StealHoverboardSkinGun, toolTip = "Lets you steal whoever your hand desires' skin of their hoverboard."},
                new Module { name = "Small Hoverboards", enableMethod =() => HoverboardScale.enabled = true, disableMethod =() => HoverboardScale.enabled = false, toolTip = "Lets you grab hoverboards of any size, no matter how big or small you are."},
                new Module { name = "Fast Hoverboard", method = Hoverboards.FastHoverboard, disableMethod = Hoverboards.FixHoverboard, toolTip = "Makes your hoverboard go really fast."},
                new Module { name = "Slow Hoverboard", method = Hoverboards.SlowHoverboard, disableMethod = Hoverboards.FixHoverboard, toolTip = "Makes your hoverboard go really slow."},
                new Module { name = "Rainbow Hoverboard", method = Hoverboards.RainbowHoverboard, toolTip = "Changes your hoverboard's color to be rainbow."},
                new Module { name = "Strobe Hoverboard", displayName = "Flash Hoverboard", method = Hoverboards.StrobeHoverboard, toolTip = "Changes your hoverboard's color to flash between black and white."},
                new Module { name = "Random Hoverboard", displayName = "Strobe Hoverboard", method = Hoverboards.RandomHoverboard, toolTip = "Changes your hoverboard's color to flash random colors."},
                new Module { name = "Black Screen Gun", method =() => Hoverboards.HoverboardScreenGun(Color.black), toolTip = "Uses the hoverboards to blind whoever your hand desires."},
                new Module { name = "Black Screen All", method =() => Hoverboards.HoverboardScreenAll(Color.black), disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Uses the hoverboards to blind everyone in the room."},
                new Module { name = "Tablet Blind Gun", method = LckCamera.TabletBlindGun, toolTip = "Holds your camera tablet in front of the face of whoever your hand desires."},
                new Module { name = "Tablet Blind All", method = LckCamera.TabletBlindAll, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Holds your camera tablet in front of the face of everyone in the room."},
                new Module { name = "White Screen Gun", method =() => Hoverboards.HoverboardScreenGun(Color.white), toolTip = "Uses the hoverboards to make whoever your hand desires' screen white."},
                new Module { name = "White Screen All", method =() => Hoverboards.HoverboardScreenAll(Color.white), disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Uses the hoverboards to flash the screen of everyone in the room."},
                new Module { name = "Flash Screen Gun", method =() => Hoverboards.HoverboardScreenGun(Time.time % 0.2f > 0.1f ? Color.white : Color.black), toolTip = "Uses the hoverboards to flash the screen of whoever your hand desires."},
                new Module { name = "Flash Screen All", method =() => Hoverboards.HoverboardScreenAll(Time.time % 0.2f > 0.1f ? Color.white : Color.black), disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Uses the hoverboards to blind everyone in the room."},
                new Module { name = "Strobe Screen Gun", method =() => Hoverboards.HoverboardScreenGun(RandomColor()), toolTip = "Uses the hoverboards to flash the screen of whoever your hand desires."},
                new Module { name = "Strobe Screen All", method =() => Hoverboards.HoverboardScreenAll(RandomColor()), disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Uses the hoverboards to blind everyone in the room."},
                new Module { name = "Rainbow Screen Gun", method =() => Hoverboards.HoverboardScreenGun(Color.HSVToRGB(Time.frameCount / 180f % 1f, 1f, 1f)), toolTip = "Uses the hoverboards to make the screen of whoever your hand desires rainbow."},
                new Module { name = "Rainbow Screen All", method =() => Hoverboards.HoverboardScreenAll(Color.HSVToRGB(Time.frameCount / 180f % 1f, 1f, 1f)), disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Uses the hoverboards to make the screen of everyone in the room rainbow."},
                new Module { name = $"Hoverboard Spam {Bracket("green", "G")}", method = Hoverboards.HoverboardSpam, toolTip = "Spams hoverboards from your hand when holding <color=green>grip</color>."},
                new Module { name = "Spam Spawn Hoverboards", method = Hoverboards.SpawnHoverboard, toolTip = "Spam spawns hoverboards at your player position."},
                new Module { name = "Spawn Hoverboard", method = Hoverboards.SpawnHoverboard, isTogglable = false, toolTip = "Spawns a hoverboard at your player position."},
                new Module { name = "Start All Races", method = Fun.StartAllRaces, isTogglable = false, toolTip = "Starts every race in the hoverboard map."},
                new Module { name = "Small Hand Links", enableMethod =() => HandLinkScale.enabled = true, disableMethod =() => HandLinkScale.enabled = false, toolTip = "Lets you hold hands with players of any size, no matter how big or small you are."},
                new Module { name = "Override Hand Link", method =() => HandLinkGrounded.enabled = true, disableMethod =() => HandLinkGrounded.enabled = false, toolTip = "Prioritizes you when you or others grab onto you."},
                new Module { name = "Disable Hand Link", method =() => { References.LocalRig.leftHandLink.BreakLink(); References.LocalRig.rightHandLink.BreakLink(); }, toolTip = "Disables you from grabbing onto other players and them from grabbing onto you."},
                new Module { name = "Anti Hand Link", method =() => HandLink.enabled = true, disableMethod =() => HandLink.enabled = false, toolTip = "Disables you from moving when grabbing onto other players."},
                new Module { name = "Fast Throw Players", method =() => HandLinkRelease.enabled = true, disableMethod =() => HandLinkRelease.enabled = false, toolTip = "Makes players go really fast when you throw them."},
                new Module { name = "No Respawn Bug", enableMethod =() => Bugs.SetRespawnDistance("Floating Bug Holdable"), disableMethod =() => Bugs.SetRespawnDistance("Floating Bug Holdable", 50f), toolTip = "Doesn't respawn the bug if it goes too far outside the bounds of forest."},
                new Module { name = "No Respawn Bat", enableMethod =() => Bugs.SetRespawnDistance("Cave Bat Holdable"), disableMethod =() => Bugs.SetRespawnDistance("Cave Bat Holdable", 50f), toolTip = "Doesn't respawn the bat if it goes too far outside the bounds of caves."},
                new Module { name = "No Respawn Firefly", enableMethod =() => Bugs.SetRespawnDistance("Firefly"), disableMethod =() => Bugs.SetRespawnDistance("Firefly", 50f), toolTip = "Doesn't respawn the firefly if it goes too far outside the bounds of forest."},
                new Module { name = "Permanent Bug", method =() => Bugs.PermanentOwnership("Floating Bug Holdable"), disableMethod =() => Ownership.blacklistedGuards.Clear(), toolTip = "Disables other players from grabbing the bug."},
                new Module { name = "Permanent Bat", method =() => Bugs.PermanentOwnership("Cave Bat Holdable"), disableMethod =() => Ownership.blacklistedGuards.Clear(), toolTip = "Disables other players from grabbing the bat."},
                new Module { name = "Permanent Firefly", method =() => Bugs.PermanentOwnership("Firefly"), disableMethod =() => Ownership.blacklistedGuards.Clear(), toolTip = "Disables other players from grabbing the firefly."},
                new Module { name = $"Bug Spam {Bracket("green", "G")}", method = Bugs.BugSpam, disableMethod = Bugs.DisableBugSpam, toolTip = "Shoots the bug and firefly out of your hand repeatedly.", settings = "Zero Gravity Bugs" },
                new Module { name = $"Camera Spam {Bracket("green", "G")}", method = LckCamera.CameraSpam, disableMethod = LckCamera.DisableCameraSpam, toolTip = "Shoots the camera out of your hand repeatedly." },
                new Module { name = $"Everything Spam {Bracket("green", "G")}", method = Fun.EverythingSpam, disableMethod = Fun.DisableEverythingSpam, toolTip = "Shoots everything out of your hand repeatedly." },
                new Module { name = "Bug Phallus", method = Bugs.BugPhallus, toolTip = "Gives you a phallus in the form of the bugs." },
                new Module { name = "Bug Phallus Gun", method = Bugs.BugPhallusGun, toolTip = "Gives whoever your hand desires a phallus in the form of the bugs." },
                new Module { name = "Bug Vibrate Gun", method = Bugs.BugVibrateGun, toolTip = "Vibrates the controllers of whoever your hand desires using the bugs." },
                new Module { name = "Bug Vibrate All", enableMethod = Bugs.EnableBugVibrateAll, method = Bugs.BugVibrateAll, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Vibrates the controllers of everyone in the room using the bugs." },
                new Module { name = "Holster Bug", method =() => Bugs.HolsterObject("Floating Bug Holdable", TransferrableObject.PositionState.OnLeftArm), toolTip = "Holsters the bug on your left arm." },
                new Module { name = "Holster Bat", method =() => Bugs.HolsterObject("Cave Bat Holdable", TransferrableObject.PositionState.OnChest), toolTip = "Holsters the bat on your chest." },
                new Module { name = "Holster Firefly", method =() => Bugs.HolsterObject("Firefly", TransferrableObject.PositionState.OnRightArm), toolTip = "Holsters the firefly on your right arm." },
                new Module { name = "Freeze Bug", method =() => Bugs.FreezeObject("Floating Bug Holdable"), toolTip = "Freezes the bug in place." },
                new Module { name = "Freeze Bat", method =() => Bugs.FreezeObject("Cave Bat Holdable"), toolTip = "Freezes the bat in place." },
                new Module { name = "Freeze Firefly", method =() => Bugs.FreezeObject("Firefly"), toolTip = "Freezes the firefly in place." },
                new Module { name = "Fast Bug", method =() => Bugs.SetObjectSpeed("Floating Bug Holdable", 5f), disableMethod =() => Bugs.SetObjectSpeed("Floating Bug Holdable"), toolTip = "Speeds up the bug." },
                new Module { name = "Fast Bat", method =() => Bugs.SetObjectSpeed("Cave Bat Holdable", 5f), disableMethod =() => Bugs.SetObjectSpeed("Cave Bat Holdable"), toolTip = "Speeds up the bat." },
                new Module { name = "Fast Firefly", method =() => Bugs.SetObjectSpeed("Firefly", 5f), disableMethod =() => Bugs.SetObjectSpeed("Firefly"), toolTip = "Speeds up the firefly." },
                new Module { name = "Slow Bug", method =() => Bugs.SetObjectSpeed("Floating Bug Holdable", 0.1f), disableMethod =() => Bugs.SetObjectSpeed("Floating Bug Holdable"), toolTip = "Slows down the bug." },
                new Module { name = "Slow Bat", method =() => Bugs.SetObjectSpeed("Cave Bat Holdable", 0.1f), disableMethod =() => Bugs.SetObjectSpeed("Cave Bat Holdable"), toolTip = "Slows down the bat." },
                new Module { name = "Slow Firefly", method =() => Bugs.SetObjectSpeed("Firefly", 0.1f), disableMethod =() => Bugs.SetObjectSpeed("Firefly"), toolTip = "Slows down the firefly." },
                new Module { name = "Physical Bug", method =() => Bugs.PhysicalObject("Floating Bug Holdable"), toolTip = "Gives the bug physics, letting you grab onto it and throw it." },
                new Module { name = "Physical Bat", method =() => Bugs.PhysicalObject("Cave Bat Holdable"), toolTip = "Gives the bat physics, letting you grab onto it and throw it." },
                new Module { name = "Physical Firefly", method =() => Bugs.PhysicalObject("Firefly"), toolTip = "Gives the firefly physics, letting you grab onto it and throw it." },
                new Module { name = "Physical Camera", method = LckCamera.PhysicalCamera, disableMethod = LckCamera.DisableCameraSpam, toolTip = "Gives the camera physics, letting you grab onto it and throw it." },
                new Module { name = $"Grab Bug {Bracket("green", "G")}", method =() => Bugs.ObjectToHand("Floating Bug Holdable"), toolTip = "Forces the bug into your hand when holding <color=green>grip</color>." },
                new Module { name = $"Grab Bat {Bracket("green", "G")}", method =() => Bugs.ObjectToHand("Cave Bat Holdable"), toolTip = "Forces the bat into your hand when holding <color=green>grip</color>." },
                new Module { name = $"Grab Firefly {Bracket("green", "G")}", method =() => Bugs.ObjectToHand("Firefly"), toolTip = "Forces the firefly into your hand when holding <color=green>grip</color>." },
                new Module { name = $"Grab Camera {Bracket("green", "G")}", method = LckCamera.GrabCamera, toolTip = "Forces the camera into your hand when holding <color=green>grip</color>." },
                new Module { name = $"Grab Tablet {Bracket("green", "G")}", method = LckCamera.GrabTablet, toolTip = "Forces the tablet into your hand when holding <color=green>grip</color>." },
                new Module { name = $"Grab Balloons {Bracket("green", "G")}", method = Balloons.GrabBalloons, toolTip = "Forces every single balloon cosmetic into your hand when holding <color=green>grip</color>." },
                new Module { name = $"Grab Gliders {Bracket("green", "G")}", method = Gliders.GrabGliders, toolTip = "Forces the bug into your hand when holding <color=green>grip</color>." },
                new Module { name = "Bug Gun", method =() => Bugs.ObjectToPointGun("Floating Bug Holdable"), toolTip = "Moves the bug to wherever your hand desires." },
                new Module { name = "Bat Gun", method =() => Bugs.ObjectToPointGun("Cave Bat Holdable"), toolTip = "Moves the bat to wherever your hand desires." },
                new Module { name = "Firefly Gun", method =() => Bugs.ObjectToPointGun("Firefly"), toolTip = "Moves the firefly to wherever your hand desires." },
                new Module { name = "Camera Gun", method = LckCamera.CameraGun, toolTip = "Moves the camera to wherever your hand desires." },
                new Module { name = "Tablet Gun", method = LckCamera.TabletGun, toolTip = "Moves the tablet to wherever your hand desires." },
                new Module { name = "Balloon Gun", method = Balloons.BalloonGun, toolTip = "Moves every single balloon cosmetic to wherever your hand desires." },
                new Module { name = "Glider Gun", method = Gliders.GliderGun, toolTip = "Moves the gliders to wherever your hand desires." },
                new Module { name = "Glider Annoy Gun", method = Gliders.GliderAnnoyGun, toolTip = "Annoys whoever your hand desires with gliders." },
                new Module { name = "Glider Minigun", method = Gliders.GliderMinigun, toolTip = "Shoots gliders like a minigun when holding <color=green>grip</color>." },
                new Module { name = "Hoverboard Gun", method = Hoverboards.HoverboardGun, toolTip = "Spawns hoverboards at wherever your hand desires."},
                new Module { name = "Spaz Bug", method =() => Bugs.SpazObject("Floating Bug Holdable"), toolTip = "Gives the bug a seizure." },
                new Module { name = "Spaz Bat", method =() => Bugs.SpazObject("Cave Bat Holdable"), toolTip = "Gives the bat a seizure." },
                new Module { name = "Spaz Firefly", method =() => Bugs.SpazObject("Firefly"), toolTip = "Gives the firefly a seizure." },
                new Module { name = "Spaz Camera", method = LckCamera.SpazCamera, toolTip = "Gives the camera a seizure." },
                new Module { name = "Spaz Tablet", method = LckCamera.SpazTablet, toolTip = "Gives the tablet a seizure." },
                new Module { name = "Spaz Balloons", method = Balloons.SpazBalloons, toolTip = "Gives the balloons a seizure." },
                new Module { name = "Spaz Gliders", method = Gliders.SpazGliders, toolTip = "Gives the gliders a seizure." },
                new Module { name = "Spaz Hoverboard", method = Hoverboards.SpazHoverboard, toolTip = "Gives your hoverboard a seizure while holding it."},
                new Module { name = "Orbit Bug", method =() => Bugs.OrbitObject("Floating Bug Holdable"), toolTip = "Orbits the bug around you." },
                new Module { name = "Orbit Bat", method =() => Bugs.OrbitObject("Cave Bat Holdable", 240f), toolTip = "Orbits the bat around you." },
                new Module { name = "Orbit Firefly", method =() => Bugs.OrbitObject("Firefly", 120f), toolTip = "Orbits the firefly around you." },
                new Module { name = "Orbit Camera", method = LckCamera.OrbitCamera, toolTip = "Orbits the camera around you." },
                new Module { name = "Orbit Tablet", method = LckCamera.OrbitTablet, toolTip = "Orbits the tablet around you." },
                new Module { name = "Orbit Balloons", method = Balloons.OrbitBalloons, toolTip = "Orbits the balloons around you." },
                new Module { name = "Orbit Gliders", method = Gliders.OrbitGliders, toolTip = "Orbits the gliders around you." },
                new Module { name = "Glider Audio Visualizer", method = Gliders.GliderAudioVisualizer, toolTip = "Rings the gliders around your head, rising and falling with your microphone volume." },
                new Module { name = "Orbit Hoverboards", method = Hoverboards.OrbitHoverboards, toolTip = "Orbits the hoverboards around you."},
                new Module { name = "Bug Aura", method =() => Bugs.ObjectAura("Floating Bug Holdable"), toolTip = "Teleports the bug around you in random positions." },
                new Module { name = "Bat Aura", method =() => Bugs.ObjectAura("Cave Bat Holdable"), toolTip = "Teleports the bat around you in random positions." },
                new Module { name = "Firefly Aura", method =() => Bugs.ObjectAura("Firefly"), toolTip = "Teleports the firefly around you in random positions." },
                new Module { name = "Camera Aura", method = LckCamera.CameraAura, toolTip = "Teleports the camera around you in random positions." },
                new Module { name = "Tablet Aura", method = LckCamera.TabletAura, toolTip = "Teleports the tablet around you in random positions." },
                new Module { name = "Balloon Aura", method = Balloons.BalloonAura, toolTip = "Teleports the balloons around you in random positions." },
                new Module { name = "Glider Aura", method = Gliders.GliderAura, toolTip = "Teleports the camera around you in random positions." },
                new Module { name = "Hoverboard Aura", method = Hoverboards.HoverboardAura, toolTip = "Teleports the hoverboards around you in random positions."},
                new Module { name = "Ride Bug", method =() => Bugs.RideObject("Floating Bug Holdable"), toolTip = "Repeatedly teleports you on top of the bug." },
                new Module { name = "Ride Bat", method =() => Bugs.RideObject("Cave Bat Holdable"), toolTip = "Repeatedly teleports you on top of the bat." },
                new Module { name = "Ride Firefly", method =() => Bugs.RideObject("Firefly"), toolTip = "Repeatedly teleports you on top of the firefly." },
                new Module { name = "Become Bug", method =() => Bugs.BecomeObject("Floating Bug Holdable"), disableMethod = Rig.EnableRig, toolTip = "Turns you into the bug." },
                new Module { name = "Become Bat", method =() => Bugs.BecomeObject("Cave Bat Holdable"), disableMethod = Rig.EnableRig, toolTip = "Turns you into the bat." },
                new Module { name = "Become Firefly", method =() => Bugs.BecomeObject("Firefly"), disableMethod = Rig.EnableRig, toolTip = "Turns you into the firefly." },
                new Module { name = "Become Camera", method = LckCamera.BecomeCamera, disableMethod = Rig.EnableRig, toolTip = "Turns you into the camera." },
                new Module { name = "Become Tablet", method = LckCamera.BecomeTablet, disableMethod = Rig.EnableRig, toolTip = "Turns you into the tablet." },
                new Module { name = "Become Balloon", method = Balloons.BecomeBalloon, disableMethod = Rig.EnableRig, toolTip = "Turns you into a balloon when holding <color=green>trigger</color>." },
                new Module { name = "Become Hoverboard", method = Hoverboards.BecomeHoverboard, disableMethod = Rig.EnableRig, toolTip = "Turns you into a hoverboard when holding <color=green>trigger</color>." },
                new Module { name = "Destroy Bug", method =() => Bugs.DestroyObject("Floating Bug Holdable"), toolTip = "Sends the bug to hell." },
                new Module { name = "Destroy Firefly", method =() => Bugs.DestroyObject("Firefly"), toolTip = "Sends the bug to hell." },
                new Module { name = "Destroy Bat", method =() => Bugs.DestroyObject("Cave Bat Holdable"), toolTip = "Sends the bat to hell." },
                new Module { name = "Destroy Camera", method = LckCamera.DestroyCamera, toolTip = "Sends the camera to hell." },
                new Module { name = "Destroy Tablet", method = LckCamera.DestroyTablet, toolTip = "Sends the tablet to hell." },
                new Module { name = "Destroy Shark", method =() => Bugs.DestroyObject("Swimming Shark prefab"), toolTip = "Sends the shark to hell." },

                new Module { name = "Steal Bug", method =() => Bugs.StealObject("Floating Bug Holdable"), isTogglable = false, toolTip = "Forcefully takes ownership of the bug from whoever has it." },
                new Module { name = "Steal Bat", method =() => Bugs.StealObject("Cave Bat Holdable"), isTogglable = false, toolTip = "Forcefully takes ownership of the bat from whoever has it." },
                new Module { name = "Steal Firefly", method =() => Bugs.StealObject("Firefly"), isTogglable = false, toolTip = "Forcefully takes ownership of the firefly from whoever has it." },
                new Module { name = "Steal Shark", method =() => Bugs.StealObject("Swimming Shark prefab"), isTogglable = false, toolTip = "Forcefully takes ownership of the shark from whoever has it." },

                new Module { name = "Bug Size Changer", clientSided = true, method =() => Bugs.ObjectSizeChanger("Floating Bug Holdable"), toolTip = "Changes the bug's size with <color=green>trigger</color> and <color=green>grip</color>. This mod is client sided." },
                new Module { name = "Bat Size Changer", clientSided = true, method =() => Bugs.ObjectSizeChanger("Cave Bat Holdable"), toolTip = "Changes the bat's size with <color=green>trigger</color> and <color=green>grip</color>. This mod is client sided." },
                new Module { name = "Firefly Size Changer", clientSided = true, method =() => Bugs.ObjectSizeChanger("Firefly"), toolTip = "Changes the firefly's size with <color=green>trigger</color> and <color=green>grip</color>. This mod is client sided." },
                new Module { name = "Shark Size Changer", method =() => Bugs.ObjectSizeChanger("Swimming Shark prefab"), toolTip = "Changes the shark's size with <color=green>trigger</color> and <color=green>grip</color>." },

                new Module { name = "Grab Shark", method =() => Bugs.ObjectToHand("Swimming Shark prefab"), toolTip = "Forces the shark into your hand when holding <color=green>grip</color>." },
                new Module { name = "Shark Gun", method =() => Bugs.ObjectToPointGun("Swimming Shark prefab"), toolTip = "Moves the shark to wherever your hand desires." },
                new Module { name = "Spaz Shark", method =() => Bugs.SpazObject("Swimming Shark prefab"), toolTip = "Gives the shark a seizure." },
                new Module { name = "Orbit Shark", method =() => Bugs.OrbitObject("Swimming Shark prefab", 180f), toolTip = "Orbits the shark around you." },
                new Module { name = "Shark Aura", method =() => Bugs.ObjectAura("Swimming Shark prefab"), toolTip = "Teleports the shark around you in random positions." },
                new Module { name = "Ride Shark", method =() => Bugs.RideObject("Swimming Shark prefab"), toolTip = "Repeatedly teleports you on top of the shark." },
                new Module { name = "Become Shark", method =() => Bugs.BecomeObject("Swimming Shark prefab"), disableMethod = Rig.EnableRig, toolTip = "Turns you into the shark." },
                new Module { name = "Freeze Shark", method =() => Bugs.FreezeObject("Swimming Shark prefab"), toolTip = "Freezes the shark in place." },
                new Module { name = "Fast Shark", method =() => Bugs.SetObjectSpeed("Swimming Shark prefab", 5f), disableMethod =() => Bugs.SetObjectSpeed("Swimming Shark prefab"), toolTip = "Speeds up the shark." },
                new Module { name = "Slow Shark", method =() => Bugs.SetObjectSpeed("Swimming Shark prefab", 0.1f), disableMethod =() => Bugs.SetObjectSpeed("Swimming Shark prefab"), toolTip = "Slows down the shark." },
                new Module { name = "Physical Shark", method =() => Bugs.PhysicalObject("Swimming Shark prefab"), toolTip = "Gives the shark physics, letting you grab onto it and throw it." },

                new Module { name = "Ball Gun", method = Balls.BallGun, toolTip = "Moves the ball to wherever your hand desires." },
                new Module { name = $"Grab Ball {Bracket("green", "G")}", method = Balls.GrabBalls, toolTip = "Forces the ball into your hand when holding <color=green>grip</color>." },
                new Module { name = "Steal Ball", method = Balls.StealBalls, isTogglable = false, toolTip = "Forcefully takes ownership of the ball from whoever has it." },
                new Module { name = "Spaz Ball", method = Balls.SpazBalls, toolTip = "Gives the ball a seizure." },
                new Module { name = "Orbit Ball", method = Balls.OrbitBalls, toolTip = "Orbits the ball around you." },
                new Module { name = "Ball Aura", method = Balls.BallAura, toolTip = "Teleports the ball around you in random positions." },
                new Module { name = "Ball Size Changer", method = Balls.BallSizeChanger, toolTip = "Changes the ball's size with <color=green>trigger</color> and <color=green>grip</color>." },
                new Module { name = "Become Ball", method = Balls.BecomeBall, disableMethod = Rig.EnableRig, toolTip = "Turns you into the ball." },
                new Module { name = "Destroy Ball", method = Balls.DestroyBalls, isTogglable = false, toolTip = "Sends the ball to hell." },

                new Module { master = true, name = "Beach Ball Gun", method = Balls.BeachBallGun, toolTip = "Moves the beach ball to wherever your hand desires." },
                new Module { master = true, name = $"Grab Beach Ball {Bracket("green", "G")}", method = Balls.GrabBeachBall, toolTip = "Forces the beach ball into your hand when holding <color=green>grip</color>." },
                new Module { master = true, name = "Spaz Beach Ball", method = Balls.SpazBeachBall, toolTip = "Gives the beach ball a seizure." },
                new Module { master = true, name = "Orbit Beach Ball", method = Balls.OrbitBeachBall, toolTip = "Orbits the beach ball around you." },
                new Module { master = true, name = "Beach Ball Aura", method = Balls.BeachBallAura, toolTip = "Teleports the beach ball around you in random positions." },
                new Module { master = true, name = "Ride Beach Ball", method = Balls.RideBeachBall, toolTip = "Repeatedly teleports you on top of the beach ball." },
                new Module { master = true, name = "Become Beach Ball", method = Balls.BecomeBeachBall, disableMethod = Rig.EnableRig, toolTip = "Turns you into the beach ball." },
                new Module { master = true, name = "Freeze Beach Ball", method = Balls.FreezeBeachBall, disableMethod = Balls.UnfreezeBeachBall, toolTip = "Freezes the beach ball's position and velocity." },
                new Module { master = true, name = "Destroy Beach Ball", method = Balls.DestroyBeachBall, isTogglable = false, toolTip = "Sends the beach ball to hell." },


                new Module { master = true, name = "Slow Monsters", enableMethod = Fun.SlowMonsters, disableMethod = Fun.FixMonsters, toolTip = "Slows down the basement monsters." },
                new Module { master = true, name = "Fast Monsters", enableMethod = Fun.FastMonsters, disableMethod = Fun.FixMonsters, toolTip = "Speeds up the basement monsters." },
                new Module { master = true, name = $"Grab Monsters {Bracket("green", "G")}", method = Fun.GrabMonsters, toolTip = "Puts the basement monsters in your hand." },
                new Module { master = true, name = "Monster Gun", method = Fun.MonsterGun, toolTip = "Moves the basement monsters to wherever your hand desires." },
                new Module { master = true, name = "Spaz Monsters", method = Fun.SpazMonsters, toolTip = "Gives the basement monsters a seizure." },
                new Module { master = true, name = "Orbit Monsters", method = Fun.OrbitMonsters, toolTip = "Orbits the basement monsters around you." },
                new Module { master = true, name = "Destroy Monsters", method = Fun.DestroyMonsters, isTogglable = false, toolTip = "Sends the basement monsters to hell." },
                new Module { master = true, name = "Monster Stack Gun", method = Fun.MonsterStackGun, toolTip = "Stacks the OG basement monsters at wherever your hand desires. Requires master client and the OG basement."},
                new Module { master = true, name = "Monster Float Gun", method = Fun.MonsterFloatGun, toolTip = "Floats whoever your hand desires using the OG basement monsters. Requires master client and the OG basement."},
                new Module { master = true, name = "Monster Orbit", method = Fun.OrbitMonsters, toolTip = "Orbits the OG basement monsters around you. Requires master client and the OG basement."},
                new Module { master = true, name = "Monster Break Movement Gun", method = Fun.MonsterBreakMovementGun, toolTip = "Breaks the movement of whoever your hand desires using the OG basement monsters. The target must be inside the maze. Requires master client and the OG basement."},
                new Module { master = true, name = "Drop Player Gun", method = Fun.DropPlayerGun, toolTip = "Instantly drops whoever your hand desires using the OG basement monsters. The target must be inside the maze. Requires master client and the OG basement."},
                new Module { master = true, name = "Reset Monsters", method = Fun.ResetMonsters, isTogglable = false, toolTip = "Resets the OG basement monsters to their home positions. Requires master client and the OG basement."},


                new Module { name = "ID Card Gun", method = IDCard.IDCardGun, toolTip = "Moves the ID card to wherever your hand desires." },
                new Module { name = $"Grab ID Card {Bracket("green", "G")}", method = IDCard.GrabIDCard, toolTip = "Forces the ID card into your hand when holding <color=green>grip</color>." },
                new Module { name = "Orbit ID Card", method = IDCard.OrbitIDCard, toolTip = "Orbits the ID card around you." },
                new Module { name = "Destroy Balloons", method = Balloons.DestroyBalloons, isTogglable = false, toolTip = "Sends every single balloon cosmetic to hell." },
                new Module { name = "Destroy Gliders", method = Gliders.DestroyGliders, isTogglable = false, toolTip = "Sends every single glider to hell." },
                new Module { name = "Respawn Gliders", method = Gliders.RespawnGliders, isTogglable = false, toolTip = "Respawns all the gliders." },
                new Module { name = "Pop All Balloons", method = Balloons.PopAllBalloons, isTogglable = false, toolTip = "Pops every single balloon cosmetic." },

            },
            ["Identity & Cosmetic Mods"] = new[]
            {
                new Module { name = "Exit Identity & Cosmetic Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page."},
                new Module { name = "Cone Holdable", enableMethod = ConeHoldable.Enable, method = ConeHoldable.Update, disableMethod = ConeHoldable.Disable, toolTip = "Equips a local-only cone holdable in your right hand. Disable to remove it.", legal = true},
                new Module { name = "Custom Shirts", aliases = new[] { "GorillaShirts", "Gorilla Shirts", "Hoodie", "Clothes" }, enableMethod = CustomShirts.Enable, method = CustomShirts.Update, disableMethod = CustomShirts.Disable, toolTip = "Lets you wear shirts made for the GorillaShirts mod by dev9998. Pick them in the Shirt Wardrobe. People with that mod or this menu see them.", settings = "Friends Only Shirts", legal = true},
                new Module { name = "Shirt Wardrobe", aliases = new[] { "GorillaShirts", "Gorilla Shirts" }, method =() => CurrentCategoryName = CustomShirts.Wardrobe, isTogglable = false, toolTip = "Opens the shirts you can wear.", legal = true},

                new Module { name = "Golden Name Tag", method =() => Fun.GoldenNameTag(true), disableMethod =() => Fun.GoldenNameTag(false), toolTip = "Changes your name tag to a golden color. This mod only works if you are subscribed to the fan club.", subscription = true },
                new Module { name = "Flash Name Tag", method = Fun.FlashNameTag, toolTip = "Flashes your name tag to between golden and white. This mod only works if you are subscribed to the fan club.", subscription = true },
                new Module { name = "Set Name to \"STATUE\"", method =() => ChangeName("STATUE"), isTogglable = false, toolTip = "Sets your name to \"STATUE\"." },
                new Module { name = "Set Name to \"HIDE\"", method =() => ChangeName("HIDE"), isTogglable = false, toolTip = "Sets your name to \"HIDE\"." },
                new Module { name = "Set Name to \"RUN\"", method =() => ChangeName("RUN"), isTogglable = false, toolTip = "Sets your name to \"RUN\"." },
                new Module { name = "Set Name to \"BEHINDYOU\"", method =() => ChangeName("BEHINDYOU"), isTogglable = false, toolTip = "Sets your name to \"BEHINDYOU\"." },
                new Module { name = "Lowercase Name", method = Fun.LowercaseName, isTogglable = false, toolTip = "Makes your name lowercase." },
                new Module { name = "PBBV Name Cycle", method =() => Fun.NameCycle(new[] { "PBBV", "IS", "HERE" }), toolTip = "Sets your name on a loop to \"PBBV\", \"IS\", and \"HERE\".", settings = "Change Cycle Delay" },
                new Module { name = "J3VU Name Cycle", method =() => Fun.NameCycle(new[] { "J3VU", "HAS", "BECOME", "HOSTILE" }), toolTip = "Sets your name on a loop to \"J3VU\", \"HAS\", \"BECOME\", and \"HOSTILE\"", settings = "Change Cycle Delay" },
                new Module { name = "H1D3 Name Cycle", method =() => Fun.NameCycle(new[] { "H1D3", "HE", "HAS", "AWOKEN" }), toolTip = "Sets your name on a loop to \"H1D3\", \"HE\", \"HAS\", and \"AWOKEN\"", settings = "Change Cycle Delay" },
                new Module { name = "No Escape Name Cycle", method =() => Fun.NameCycle(new[] { "THERE", "IS", "NO", "ESCAPE" }), toolTip = "Sets your name on a loop to \"THERE\", \"IS\", \"NO\", and \"ESCAPE\"", settings = "Change Cycle Delay" },
                new Module { name = "Run Rabbit Name Cycle", method =() => Fun.NameCycle(new[] { "RUN", "RABBIT" }), toolTip = "Sets your name on a loop to \"RUN\" and \"RABBIT\".", settings = "Change Cycle Delay" },
                new Module { name = "Random Name Cycle", method = Fun.RandomNameCycle, toolTip = "Sets your name on a loop to a bunch of random characters.", settings = "Change Cycle Delay" },
                new Module { name = "Custom Name Cycle", enableMethod = Fun.EnableCustomNameCycle, method =() => Fun.NameCycle(Fun.names), toolTip = "Sets your name on a loop to words you choose.", settings = "Change Cycle Delay" },
                new Module { name = "Text Cycle Gun", enableMethod =() => Fun.EnableTextCycle("Text Cycle Gun"), method = Fun.TextCycleGun, disableMethod = Fun.StopTextCycleGun, toolTip = "Puts your name in front of the face of whoever your hand desires, cycling through your words.", settings = "Change Cycle Delay" },
                new Module { name = "Text Cycle All", enableMethod =() => Fun.EnableTextCycle("Text Cycle All"), method = Fun.TextCycleAll, disableMethod = Fun.DisableTextCycleAll, toolTip = "Puts your name in front of everyone's face, cycling through your words.", settings = "Change Cycle Delay" },
                new Module { name = "Text Cycle Lyrics", enableMethod =() => Fun.textCycleLyrics = true, disableMethod =() => Fun.textCycleLyrics = false, toolTip = "Makes the text cycle gun and all use the lyrics of the song you're listening to." },
                new Module { name = "Lyric Name Cycle", enableMethod =() => Libraries.Audio.Lyrics.Enable("Lyric Name Cycle"), method = Libraries.Audio.Lyrics.CycleName, disableMethod = Libraries.Audio.Lyrics.StopNameCycle, toolTip = "Changes your name to the lyrics of the song you're listening to.", settings = "Skip Banned Lyrics" },
                new Module { name = "Animated Name", method = Fun.AnimatedName, disableMethod =() => { ChangeName(Fun.name); Fun.name = null;  }, toolTip = "Animates your current username." },
                new Module { name = "Flash Color", method = Fun.FlashColor, toolTip = "Makes your character flash.", settings = "Change Color Delay" },
                new Module { name = "Strobe Color", method = Fun.StrobeColor, toolTip = "Makes your character random colors.", settings = "Change Color Delay" },
                new Module { name = "Rainbow Color", method = Fun.RainbowColor, toolTip = "Makes your character rainbow.", settings = "Change Color Delay" },
                new Module { name = "Hard Rainbow Color", method = Fun.HardRainbowColor, toolTip = "Makes your character flash from red, green, blue, and magenta.", settings = "Change Color Delay" },
                new Module { name = "Fade Color To Black", displayName = $"Fade Color To Black {Bracket("green", "J")}", method = Fun.FadeColorToBlack, disableMethod = Fun.StopColorFade, toolTip = "Fades your color to black over 2 seconds when you click your <color=green>left joystick</color>. Click your <color=green>right joystick</color> to restore it.", settings = "Change Color Delay" },
                new Module { name = "Gradient Cosmetics", clientSided = true, method = Fun.GradientCosmetics, disableMethod = Fun.DisableGradientCosmetics, toolTip = "Colors your cosmetics with the enabled button gradient. Client side only, nobody else sees it.", legal = true},
                new Module { name = "Impossible Colors", clientSided = true, enableMethod =() => { RigColorFX.PresetActive = true; RigColorFX.ApplyPreset(); }, method = RigColorFX.ApplyPreset, disableMethod = RigColorFX.StopPreset, toolTip = "Sets your rig to a broken color combo like NaN or infinity for effects like black with a colored outline. Client side only, nobody else sees it.", legal = true},
                ButtonHelper.Create("Impossible Colors Combo", () => RigColorFX.PresetNames, RigColorFX.PresetIndex, i => RigColorFX.PresetIndex = i, "Which broken color combo to use. Client side only.", true),
                new Module { name = "Neon Rig Color", clientSided = true, enableMethod = RigColorFX.StartNeon, method = RigColorFX.ApplyNeon, disableMethod = RigColorFX.StopNeon, toolTip = "Colors your rig your normal color times the neon multiplier. Client side only, nobody else sees it.", legal = true},
                ButtonHelper.CreateNumeric("Neon Multiplier", 1, 50, RigColorFX.NeonMultiplier, v => RigColorFX.NeonMultiplier = v, v => v + "x", "How many times brighter your neon rig color is.", true),
                new Module { name = "Become \"goldentrophy\"", method =() => Fun.BecomePlayer("goldentrophy", new Color32(255, 128, 0, 255)), isTogglable = false, toolTip = "Sets your name to \"goldentrophy\" and color to orange." },
                new Module { name = "Become \"NOESCAPE\"", method =() => Fun.BecomePlayer("NOESCAPE", Color.black), isTogglable = false, toolTip = "Sets your name to \"NOESCAPE\" and color to black." },
                new Module { name = "Become \"H1D3\"", method =() => Fun.BecomePlayer("H1D3", Color.black), isTogglable = false, toolTip = "Sets your name to \"H1D3\" and color to black." },
                new Module { name = "Become \"PBBV\"", method =() => Fun.BecomePlayer("PBBV", new Color32(230, 127, 102, 255)), isTogglable = false, toolTip = "Sets your name to \"PBBV\" and color to salmon." },
                new Module { name = "Become \"J3VU\"", method =() => Fun.BecomePlayer("J3VU", Color.green), isTogglable = false, toolTip = "Sets your name to \"J3VU\" and color to green." },
                new Module { name = "Become \"ECHO\"", method =() => Fun.BecomePlayer("ECHO", new Color32(0, 150, 255, 255)), isTogglable = false, toolTip = "Sets your name to \"ECHO\" and color to sky blue." },
                new Module { name = "Become \"DAISY09\"", method =() => Fun.BecomePlayer("DAISY09", new Color32(255, 81, 231, 255)), isTogglable = false, toolTip = "Sets your name to \"DAISY09\" and color to a light pink." },
                new Module { name = "Become \"STATUE\"", method =() => Fun.BecomePlayer("STATUE", Color.black), isTogglable = false, toolTip = "Sets your name to \"STATUE\" and color to black." },
                new Module { name = "Become Child", method = Fun.BecomeMinigamesKid, isTogglable = false, toolTip = "Sets your name and color to something a child would pick." },
                new Module { name = "Become Hidden on Leaderboard", method =() => Fun.BecomePlayer("I", new Color32(0, 53, 2, 255)), isTogglable = false, toolTip = "Sets your name to \"I\" and your color to a dark green, matching the leaderboard." },
                new Module { name = "Copy Identity Gun", method = Fun.CopyIdentityGun, toolTip = "Steals the identity of whoever your hand desires." },
                new Module { name = "Data Gun", method = Fun.DataGun, toolTip = "Aims at a player and copies their nickname, userid, color and actor number to your clipboard." },
                new Module { name = "Copy Cosmetics Gun", method = Fun.CopyCosmeticsGun, toolTip = "Steals the cosmetics of whoever your hand desires." },
                new Module { name = "Change Accessories", displayName = "Change Cosmetics", method = Fun.ChangeAccessories, toolTip = "Use your grips to change what hat you're wearing." },
                new Module { name = "Spaz Accessories", displayName = $"Spaz Cosmetics {Bracket("green", "All")}", method = Cosmetics.SpazAccessories, toolTip = "Spazzes your hats out for everyone when holding <color=green>trigger</color>." },
                new Module { name = $"Spaz Cosmetics {Bracket("green", "Others")}", method = Cosmetics.SpazAccessoriesOthers, toolTip = "Spazzes your hats out for everyone except you when holding <color=green>trigger</color>." },
                new Module { name = $"Spaz Balloon Cosmetics {Bracket("green", "T")}", method = Cosmetics.SpazAccessoriesBalloon, toolTip = "Spazzes your balloons out for everyone when holding <color=green>trigger</color>." },
                new Module { name = "Cosmetic Browser", method = Cosmetics.CosmeticBrowser, isTogglable = false, toolTip = "Browse through every cosmetic that you can try on and add it to your cart." },
                new Module { name = "Auto Spoof Cosmetics", enableMethod = Fun.AutoLoadCosmetics, disableMethod = Fun.NoAutoLoadCosmetics, toolTip = "Automatically spoofs your cosmetics, making you appear with anything you're able to try-on." },
                new Module { name = "Auto Purchase Cosmetics", displayName = "Auto Purchase Free Cosmetics", method = Cosmetics.AutoPurchaseCosmetics, toolTip = "Automatically purchases any free cosmetics." },
                new Module { name = "Auto Purchase Current Cosmetics", method = Cosmetics.AutoPurchasePaidCosmetics, toolTip = "Automatically purchases all cosmetics on your outfit until you own everything. This does use shiny rocks." },
                new Module { name = "Disable Cosmetics on Tag", method = Cosmetics.DisableCosmeticsOnTag, toolTip = "Disables your cosmetics when you get tagged, good for ambush." },

                new Module { name = $"Fire Sound Spam {Bracket("green", "T")}", enableMethod =() => Cosmetics.CheckOwnedCosmetic("LBALH."), method = Fun.FireSoundSpam, toolTip = "Spams fire sounds when holding <color=green>trigger</color>."},

                new Module { name = "Bubble Gun", enableMethod =() => Projectile.CheckOwnedThrowable(33), method =() => Fun.BubblerGun(33, Quaternion.identity, 0.1f), toolTip = "Uses the bubbler to spawn bubbles at wherever your hand desires."},
                new Module { name = "Fire Gun", enableMethod =() => Projectile.CheckOwnedThrowable(175), method =() => Fun.BubblerGun(175, Quaternion.Euler(180f, 0f, 0f)), toolTip = "Uses the bubbler to spawn bubbles at wherever your hand desires."},

                new Module { name = "White Color Gun", enableMethod =() => Projectile.CheckOwnedThrowable(629), method = Fun.WhiteColorGun, toolTip = "Sprays whoever your hand desires with the sunblock spray cosmetic."},
                new Module { name = "White Color All", enableMethod =() => Projectile.CheckOwnedThrowable(629), method =() => Fun.WhiteColorTarget(GetTargetPlayer()), disableMethod =() => References.LocalRig.enabled = false, toolTip = "Sprays everyone in the room with the sunblock spray cosmetic."},

                new Module { name = "Black Color Gun", enableMethod =() => Projectile.CheckOwnedThrowable(600), method = Fun.BlackColorGun, toolTip = "Uses the smoke bomb to make whoever your hand desires black."},
                new Module { name = "Black Color All", enableMethod =() => Projectile.CheckOwnedThrowable(600), method =() => Fun.BlackColorTarget(GetTargetPlayer()), disableMethod =() => References.LocalRig.enabled = false, toolTip = "Uses the smoke bomb to make everyone in the room black."},

                new Module { name = "Chicken Gun", enableMethod =() => Projectile.CheckOwnedThrowable(651), method = Fun.ChickenGun, toolTip = "Uses the smoke bomb to make whoever your hand desires black."},
                new Module { name = "Chicken All", enableMethod =() => Projectile.CheckOwnedThrowable(651), method =() => Fun.ChickenTarget(GetTargetPlayer()), disableMethod =() => References.LocalRig.enabled = false, toolTip = "Uses the smoke bomb to make everyone in the room black."},

                new Module { name = $"Whoopee Cushion Spam {Bracket("green", "G")}", enableMethod =() => Projectile.CheckOwnedThrowable(626), method =() => Projectile.ThrowableProjectileSpam(626), toolTip = "Spawns whoopee cushions on your hand when holding <color=green>grip</color>."},
                new Module { name = $"Whoopee Cushion Minigun {Bracket("green", "G")}", enableMethod =() => Projectile.CheckOwnedThrowable(626), method =() => Projectile.ThrowableProjectileMinigun(626), toolTip = "Shoots whoopee cushions out of your hand when holding <color=green>grip</color>."},
                new Module { name = "Whoopee Cushion Gun", enableMethod =() => Projectile.CheckOwnedThrowable(626), method =() => Projectile.ThrowableProjectileGun(626), toolTip = "Spawns whoopee cushions at wherever your hand desires."},

                new Module { name = $"Smoke Bomb Spam {Bracket("green", "G")}", enableMethod =() => Projectile.CheckOwnedThrowable(600), method =() => Projectile.ThrowableProjectileSpam(600), toolTip = "Spawns smoke bombs on your hand when holding <color=green>grip</color>."},
                new Module { name = $"Smoke Bomb Minigun {Bracket("green", "G")}", enableMethod =() => Projectile.CheckOwnedThrowable(600), method =() => Projectile.ThrowableProjectileMinigun(600), toolTip = "Shoots smoke bombs out of your hand when holding <color=green>grip</color>."},
                new Module { name = "Smoke Bomb Gun", enableMethod =() => Projectile.CheckOwnedThrowable(600), method =() => Projectile.ThrowableProjectileGun(600), toolTip = "Spawns smoke bombs at wherever your hand desires."},

                new Module { name = $"Firecracker Spam {Bracket("green", "G")}", enableMethod =() => Projectile.CheckOwnedThrowable(587), method =() => Projectile.ThrowableProjectileSpam(587), toolTip = "Spawns firecrackers on your hand when holding <color=green>grip</color>."},
                new Module { name = $"Firecracker Minigun {Bracket("green", "G")}", enableMethod =() => Projectile.CheckOwnedThrowable(587), method =() => Projectile.ThrowableProjectileMinigun(587), toolTip = "Shoots firecrackers out of your hand when holding <color=green>grip</color>."},
                new Module { name = "Firecracker Gun", enableMethod =() => Projectile.CheckOwnedThrowable(587), method =() => Projectile.ThrowableProjectileGun(587), toolTip = "Spawns firecrackers at wherever your hand desires."},
                new Module { name = "Unlock Fan Club Subscription", aliases = new[] { "Unlock VIM", "Unlock Very Cool Monke", "Free VIM" }, enableMethod =() => SubscriptionStatus.enabled = true, disableMethod =() => SubscriptionStatus.enabled = false, toolTip = "Unlocks the Gorilla Tag fan club subscription." },
                new Module { name = "Join Quest Rooms", aliases = new[] { "Quest Crossplay", "Join Protected Rooms" }, toolTip = "Makes public room searches look in the Quest rooms that have crossplay turned off, instead of the Steam and PC ones. Join a public room after turning it on."},
                new Module { name = "Unlock All Cosmetics", clientSided = true, method = Cosmetics.UnlockAllCosmetics, toolTip = "Unlocks every cosmetic in the game. This mod is client-sided." },
                new Module { name = "Unlimited Shiny Rocks", clientSided = true, enableMethod =() => Purchasing.enabled = true, method =() => ManagerRegistry.CosmeticsController.currencyBalance = int.MaxValue, disableMethod =() => Purchasing.enabled = false, toolTip = "Gives you 2 billion shiny rocks. This mod is client sided." },
                new Module { name = "Redeem Shiny Rocks", method = Important.RedeemAllShinyRocks, isTogglable = false, toolTip = "Redeems your real-world shiny rocks reward from the server." },
                new Module { name = "Sticky Holdables", enableMethod =() => StickyHoldables.enabled = true, method = Fun.StickyHoldables, disableMethod =() => StickyHoldables.enabled = false, toolTip = "Makes your holdables sticky.", legal = true},
                new Module { name = "Spaz Holdables", method = Fun.SpazHoldables, toolTip = "Spazzes out the positions of your holdables." },
                new Module { name = "Get ID Self", method = Fun.CopySelfID, isTogglable = false, toolTip = "Gets your player ID and copies it to the clipboard.", legal = true},
                new Module { name = "Get ID Gun", method = Fun.CopyIDGun, toolTip = "Gets the player ID of whoever your hand desires and copies it to the clipboard." },
                new Module { name = "Get ID All", method = Fun.CopyIDAll, isTogglable = false, toolTip = "Gets the player IDs of everyone and copies them to the clipboard." },
                new Module { name = "Get ID Aura", method = Fun.CopyIDAura, toolTip = "Gets the player ID of players nearby you and copies it to the clipboard." },
                new Module { name = "Get ID On Touch", method = Fun.CopyIDOnTouch, toolTip = "Gets the player ID of players you touch and copies it to the clipboard." },
                new Module { name = "Narrate ID Self", method = Fun.NarrateSelfID, isTogglable = false, toolTip = "Gets your player ID and speaks it through your microphone."},
                new Module { name = "Narrate ID Gun", method = Fun.NarrateIDGun, toolTip = "Gets the player ID of whoever your hand desires and speaks it through your microphone." },
                new Module { name = "Narrate ID All", method = Fun.NarrateIDAll, isTogglable = false, toolTip = "Gets the player IDs of everyone and speaks them through your microphone." },
                new Module { name = "Narrate ID Aura", method = Fun.NarrateIDAura, toolTip = "Gets the player ID of players nearby you and speaks it through your microphone." },
                new Module { name = "Narrate ID On Touch", method = Fun.NarrateIDOnTouch, toolTip = "Gets the player ID of players you touch and speaks it through your microphone." },
                new Module { name = "Narrate Fake IP Self", method = Fun.NarrateFakeDoxxSelf, isTogglable = false, toolTip = "Gets random numbers that look like an IP address and speaks it through your microphone."},
                new Module { name = "Narrate Fake IP Gun", method = Fun.NarrateFakeDoxxGun, toolTip = "Gets random numbers that look like an IP address and speaks it through your microphone towards whoever your hand desires." },
                new Module { name = "Narrate Fake IP All", method = Fun.NarrateFakeDoxxAll, isTogglable = false, toolTip = "Gets random numbers that look like an IP address for everyone and speaks it through your microphone." },
                new Module { name = "Narrate Fake IP Aura", method = Fun.NarrateFakeDoxxAura, toolTip = "Gets random numbers that look like an IP address and speaks it through your microphone." },
                new Module { name = "Narrate Fake IP On Touch", method = Fun.NarrateFakeDoxxOnTouch, toolTip = "Gets random numbers that look like an IP address and speaks it through your microphone." },
                new Module { name = "Get Creation Date Self", method = Fun.CopyCreationDateSelf, isTogglable = false, toolTip = "Gets the creation date of your account and copies it to the clipboard."},
                new Module { name = "Get Creation Date Gun", method = Fun.CopyCreationDateGun, toolTip = "Gets the creation date of whoever your hand desires' account and copies it to the clipboard." },
                new Module { name = "Get Creation Date All", method = Fun.CopyCreationDateAll, isTogglable = false, toolTip = "Gets the creation date of everyones account and copies it to the clipboard." },
                new Module { name = "Get Creation Date Aura", method = Fun.CopyCreationDateAura, toolTip = "Gets the creation date of nearby players accounts and copies it to the clipboard." },
                new Module { name = "Get Creation Date On Touch", method = Fun.CopyCreationDateOnTouch, toolTip = "Gets the creation date of players you touch accounts and copies it to the clipboard." },
                new Module { name = "Narrate Creation Date Self", method = Fun.NarrateCreationDateSelf, isTogglable = false, toolTip = "Gets the creation date of your account and speaks it through your microphone." },
                new Module { name = "Narrate Creation Date Gun", method = Fun.NarrateCreationDateGun, toolTip = "Gets the creation date of whoever your hand desires' account and speaks it through your microphone." },
                new Module { name = "Narrate Creation Date All", method = Fun.NarrateCreationDateAll, isTogglable = false, toolTip = "Gets the creation date of everyones account and speaks it through your microphone." },
                new Module { name = "Narrate Creation Date Aura", method = Fun.NarrateCreationDateAura, toolTip = "Gets the creation date of nearby players accounts and speaks it through your microphone." },
                new Module { name = "Narrate Creation Date On Touch", method = Fun.NarrateCreationDateOnTouch, toolTip = "Gets the creation date of players you touch accounts and speaks it through your microphone." },
                new Module { name = "Grab Player Info", aliases = new[] { "Get All IDs", "Grab All IDs", "Get Player Info", "Dump Player Info", "Dump Room Info" }, method = Fun.GrabPlayerInfo, isTogglable = false, toolTip = "Saves every player's name, color, and player ID as a text file and opens it." },

            },

            ["Rebind Settings"] = new[]
            {
                new Module { name = "Exit Rebind Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings menu.", legal = true},

                new Module { name = "Rebind A", enableMethod =() => Modules.Categories.Settings.StartRebind("A"), disableMethod =() => IsRebinding = false, toolTip = "Enables rebinding mode, letting you change a mod's button.", legal = true},
                new Module { name = "Rebind B", enableMethod =() => Modules.Categories.Settings.StartRebind("B"), disableMethod =() => IsRebinding = false, toolTip = "Enables rebinding mode, letting you change a mod's button.", legal = true},
                new Module { name = "Rebind X", enableMethod =() => Modules.Categories.Settings.StartRebind("X"), disableMethod =() => IsRebinding = false, toolTip = "Enables rebinding mode, letting you change a mod's button.", legal = true},
                new Module { name = "Rebind Y", enableMethod =() => Modules.Categories.Settings.StartRebind("Y"), disableMethod =() => IsRebinding = false, toolTip = "Enables rebinding mode, letting you change a mod's button.", legal = true},
                new Module { name = "Rebind Left Grip", enableMethod =() => Modules.Categories.Settings.StartRebind("LG"), disableMethod =() => IsRebinding = false, toolTip = "Enables rebinding mode, letting you change a mod's button.", legal = true},
                new Module { name = "Rebind Right Grip", enableMethod =() => Modules.Categories.Settings.StartRebind("RG"), disableMethod =() => IsRebinding = false, toolTip = "Enables rebinding mode, letting you change a mod's button.", legal = true},
                new Module { name = "Rebind Left Trigger", enableMethod =() => Modules.Categories.Settings.StartRebind("LT"), disableMethod =() => IsRebinding = false, toolTip = "Enables rebinding mode, letting you change a mod's button.", legal = true},
                new Module { name = "Rebind Right Trigger", enableMethod =() => Modules.Categories.Settings.StartRebind("RT"), disableMethod =() => IsRebinding = false, toolTip = "Enables rebinding mode, letting you change a mod's button.", legal = true},
                new Module { name = "Rebind Left Joystick", enableMethod =() => Modules.Categories.Settings.StartRebind("LJ"), disableMethod =() => IsRebinding = false, toolTip = "Enables rebinding mode, letting you change a mod's button.", legal = true},
                new Module { name = "Rebind Right Joystick", enableMethod =() => Modules.Categories.Settings.StartRebind("RJ"), disableMethod =() => IsRebinding = false, toolTip = "Enables rebinding mode, letting you change a mod's button.", legal = true},

                new Module { name = "Clear Rebinds", method = Modules.Categories.Settings.RemoveRebinds, isTogglable = false, toolTip = "Removes all rebinds.", legal = true},
            },

            ["Sound Mods"] = new[]
            {
                new Module { name = "Exit Sound Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},

                new Module { name = "Voice Captions", enableMethod = Voice.EnableCaptions, method = Voice.TickCaptions, disableMethod = Voice.DisableCaptions, toolTip = "Notifies you with what other players say, labeled with their name in their player color. Runs offline through the QuickVosk speech recognizer, which is downloaded the first time you use it.", legal = true },
                new Module { name = "Profanity Reporter", enableMethod = Voice.EnableProfanityReporter, method = Voice.TickProfanityReporter, disableMethod = Voice.DisableProfanityReporter, toolTip = "Listens to what players say and reports them for toxicity after their language is repeatedly flagged as profane, or immediately when they use slurs." },
                new Module { name = "Profanity Muter", enableMethod = Voice.EnableProfanityMuter, method = Voice.TickProfanityMuter, disableMethod = Voice.DisableProfanityMuter, toolTip = "Mutes players as soon as what they say is flagged as profane or as a slur." },
                
                new Module { name = "Microphone Mods", method =() => CurrentCategoryName = "Microphone Mods", isTogglable = false, toolTip = "Opens the microphone mods."},

                new Module { name = "Fix Audio Doubling", aliases = new[] { "Fix Slow Audio", "Fix Audio Stutter", "Anti Audio Doubling" }, enableMethod = Audio.EnableAudioRepair, method = Audio.AudioRepair, disableMethod = Audio.DisableAudioRepair, toolTip = "Stops all sound from randomly repeating and playing at half speed by giving it a bigger buffer, and restarts it if it still happens. Sound plays a tiny bit later.", legal = true},
                new Module { name = "Restart Audio", aliases = new[] { "Reload Audio", "Fix Audio" }, method = Audio.RestartAudioNow, isTogglable = false, toolTip = "Restarts all sound with a bigger buffer. Press it when your sound repeats or plays at half speed.", legal = true},
                new Module { name = "Audio Boost", aliases = new[] { "Volume Boost", "Louder Game", "Sound Boost" }, method = Audio.AudioBoost, disableMethod = Audio.DisableAudioBoost, toolTip = "Makes all game sound louder than the game allows, only for you.", legal = true, settings = "Change Audio Boost"},

                new Module { name = "MIDI Player", method =() => MidiPlayer.LoadMidiPlayer(), isTogglable = false, toolTip = "A networked MIDI player. Drop .mid files into your MIDI folder and play them for everyone." },

                new Module { name = "Piano", method =() => Piano.LoadPiano(), isTogglable = false, toolTip = "A playable piano. Tap a note to play it for everyone." },

                new Module { name = $"Bass Sound Spam {Bracket("green", "G")}", method =() => Audio.SoundSpam(68), toolTip = "Plays the loud drum sound when holding <color=green>grip</color>." },
                new Module { name = $"Metal Sound Spam {Bracket("green", "G")}", method =() => Audio.SoundSpam(18), toolTip = "Plays the metal sound when holding <color=green>grip</color>." },
                new Module { name = $"Wolf Sound Spam {Bracket("green", "G")}", method =() => Audio.SoundSpam(195), toolTip = "Plays the wolf howl when holding <color=green>grip</color>." },
                new Module { name = $"Cat Sound Spam {Bracket("green", "G")}", method =() => Audio.SoundSpam(236), toolTip = "Plays the cat meow when holding <color=green>grip</color>." },
                new Module { name = $"Turkey Sound Spam {Bracket("green", "G")}", method =() => Audio.SoundSpam(83), toolTip = "Plays the turkey sound when holding <color=green>grip</color>." },
                new Module { name = $"Frog Sound Spam {Bracket("green", "G")}", method =() => Audio.SoundSpam(91), toolTip = "Plays the frog creak when holding <color=green>grip</color>." },
                new Module { name = $"Bee Sound Spam {Bracket("green", "G")}", method =() => Audio.SoundSpam(191), toolTip = "Plays the bee buzz when holding <color=green>grip</color>." },
                new Module { name = $"Squeak Sound Spam {Bracket("green", "G")}", method = Audio.SqueakSoundSpam, toolTip = "Plays the squeak sound when holding <color=green>grip</color>." },
                new Module { name = $"Okay Sound Spam {Bracket("green", "G")}", method =() => Audio.SoundSpam(336), toolTip = "Plays the sound of jmancurly saying \"okay\" with autotune when holding <color=green>grip</color>." },
                new Module { name = $"Scream Sound Spam {Bracket("green", "G")}", method =() => Audio.SoundSpam(337), toolTip = "Plays the sound of jmancurly screaming when holding <color=green>grip</color>." },
                new Module { name = $"Slap Sound Spam {Bracket("green", "G")}", method =() => Audio.SoundSpam(338), toolTip = "Plays the slap sound when holding <color=green>grip</color>." },
                new Module { name = $"Jmancurly Sound Spam {Bracket("green", "G")}", method = Audio.JmancurlySoundSpam, toolTip = "Plays the sounds from the jmancurly statue when holding <color=green>grip</color>." },
                new Module { name = $"Random Sound Spam {Bracket("green", "G")}", method = Audio.RandomSoundSpam, toolTip = "Plays random sounds when holding <color=green>grip</color>." },
                new Module { name = $"Earrape Sound Spam {Bracket("green", "G")}", method =() => Audio.SoundSpam(215), toolTip = "Plays a high-pitched sound when holding <color=green>grip</color>." },
                new Module { name = $"Ding Sound Spam {Bracket("green", "G")}", method =() => Audio.SoundSpam(244), toolTip = "Plays a ding sound when holding <color=green>grip</color>." },
                new Module { name = $"Crystal Sound Spam {Bracket("green", "G")}", method = Audio.CrystalSoundSpam, toolTip = "Plays some crystal noises when holding <color=green>grip</color>." },
                new Module { name = $"Piano Sound Spam {Bracket("green", "G")}", method =() => Audio.SoundSpam(Random.Range(295, 307)), toolTip = "Plays some terrible piano when holding <color=green>grip</color>." },
                new Module { name = $"Big Crystal Sound Spam {Bracket("green", "G")}", method =() => Audio.SoundSpam(213), toolTip = "Plays a long crystal sound when holding <color=green>grip</color>." },
                new Module { name = $"Pan Sound Spam {Bracket("green", "G")}", method =() => Audio.SoundSpam(248), toolTip = "Plays a pan sound when holding <color=green>grip</color>." },
                new Module { name = $"AK-47 Sound Spam {Bracket("green", "G")}", method =() => Audio.SoundSpam(203), toolTip = "Plays a sound that sounds like an AK-47 when holding <color=green>grip</color>." },
                new Module { name = $"Siren Sound Spam {Bracket("green", "G")}", method = Audio.SirenSoundSpam, toolTip = "Plays a siren sound when holding <color=green>grip</color>." },
                new Module { name = $"Tick Sound Spam {Bracket("green", "G")}", method =() => Audio.SoundSpam(148), toolTip = "Plays a tick sound when holding <color=green>grip</color>." },

                new Module { name = "Boop", method =() => Fun.Boop(), toolTip = "Makes a pop sound when you touch someone's nose."},
                new Module { name = "Gong", method =() => Fun.Boop(248), toolTip = "Makes a gong sound when you hit someone's face."},
                new Module { name = "Slap", method =() => Fun.Boop(338), toolTip = "Makes a slap sound when you hit someone's face."},

                ButtonHelper.Create("Custom Sound ID",
                    () => Enumerable.Range(0, References.Player?.materialData?.Count ?? 0).Select(i => i.ToString()).ToArray(),
                    Audio.soundId,
                    v => Audio.soundId = v,
                    toolTip: "Changes the Sound ID of the Custom Sound Spam."
                ),
                new Module { name = "Custom Sound Spam", method = Audio.CustomSoundSpam, toolTip = "Plays the selected sound when holding <color=green>grip</color>." },

                new Module { name = "Hand Tap Gun", method = Audio.HandTapGun, disableMethod = Audio.StopHandTapGun, toolTip = "Moves your rig below whoever your hand desires, puts your right hand on the target, then plays the selected Custom Sound ID when holding <color=green>trigger</color>." },
                new Module { name = "Hand Tap Point Gun", method = Fun.HandTapGun, disableMethod =() => References.LocalRig.enabled = true, toolTip = "Plays the selected Sound ID wherever your hand desires." },
                new Module { name = "Override Tap Sound", method =() => { HandEffects.enabled = true; HandEffects.material = Audio.soundId; }, disableMethod =() => {  HandEffects.enabled = false;  HandEffects.material = -1; }, toolTip = "Plays the selected sound when holding <color=green>grip</color>." },
            },

            ["Projectile Mods"] = new[]
            {
                new Module { name = "Exit Projectile Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},

                new Module { name = $"Grab Projectile {Bracket("green", "G")}", method = Projectile.GrabProjectile, disableMethod = () => Projectile.previousGripHeld.Clear(), toolTip = "Grabs your selected projectile holding <color=green>grip</color>.", settings = "Change Projectile" },
                new Module { name = $"Projectile Spam {Bracket("green", "G")}", method = Projectile.ProjectileSpam, toolTip = "Spams your selected projectile when holding <color=green>grip</color>.", settings = "Change Projectile" },
                new Module { name = "Projectile Gun", method = Projectile.ProjectileGun, toolTip = "Spams your selected projectile at wherever your hand desires.", settings = "Change Projectile" },
                new Module { name = $"Laser Spam {Bracket("green", "G")}", method = Projectile.LazerSpam, toolTip = "Spams your selected projectile out of your eyes like lasers when holding <color=green>grip</color>.", settings = "Change Projectile" },
                new Module { name = "Give Projectile Spam Gun", method = Projectile.GiveProjectileSpamGun, toolTip = "Acts like the projectile spam, but you can give it to whoever your hand desires when they hold <color=green>grip</color>.", settings = "Change Projectile" },
                new Module { name = $"Impact Spam {Bracket("green", "G")}", method = Projectile.ImpactSpam, toolTip = "Acts like the projectile spam, but uses the impacts instead." },
                new Module { name = $"Impact Orbit {Bracket("green", "G")}", method = Projectile.ImpactOrbit, toolTip = "Orbits impact effects around you" },
                new Module { name = $"Laser Eyes {Bracket("green", "G")}", method = Projectile.LazerEyes, toolTip = "Makes you shoot lasers out of your eyes when holding <color=green>grip</color>." },
                new Module { name = $"Urine {Bracket("green", "G")}", aliases = new[] { "Pee", "Piss" }, method = Projectile.Urine, toolTip = "Makes you pee when holding <color=green>grip</color>." },
                new Module { name = $"Feces {Bracket("green", "G")}", aliases = new[] { "Poop", "Shit" }, method = Projectile.Feces, toolTip = "Makes you poo when holding <color=green>grip</color>." },
                new Module { name = $"Period {Bracket("green", "G")}", method = Projectile.Period, toolTip = "Makes you have your period when holding <color=green>grip</color>." },
                new Module { name = $"Semen {Bracket("green", "G")}", aliases = new[] { "Cum", "Ejaculate" }, method = Projectile.Semen, toolTip = "Makes you ejaculate when holding <color=green>grip</color>." },
                new Module { name = $"Vomit {Bracket("green", "G")}", method = Projectile.Vomit, toolTip = "Makes you throw up when holding <color=green>grip</color>." },
                new Module { name = $"Spit {Bracket("green", "G")}", method = Projectile.Spit, toolTip = "Makes you spit when holding <color=green>grip</color>." },

                new Module { name = "Laser Eyes Gun", method = Projectile.LazerEyesGun, toolTip = "Makes whoever your hand desires shoot lasers out of their eyes." },
                new Module { name = "Urine Gun", aliases = new[] { "Pee Gun", "Piss Gun" }, method = Projectile.UrineGun, toolTip = "Makes whoever your hand desires pee." },
                new Module { name = "Feces Gun", aliases = new[] { "Poop Gun", "Shit Gun" }, method = Projectile.FecesGun, toolTip = "Makes whoever your hand desires poo." },
                new Module { name = "Period Gun", method = Projectile.PeriodGun, toolTip = "Makes whoever your hand desires have their period." },
                new Module { name = "Semen Gun", aliases = new[] { "Cum Gun", "Ejaculate Gun" }, method = Projectile.SemenGun, toolTip = "Makes whoever your hand desires ejaculate." },
                new Module { name = "Vomit Gun", method = Projectile.VomitGun, toolTip = "Makes whoever your hand desires throw up." },
                new Module { name = "Spit Gun", method = Projectile.SpitGun, toolTip = "Makes whoever your hand desires spit." },

                new Module { name = "Projectile Blind Gun", method = Projectile.ProjectileBlindGun, toolTip = "Blinds whoever your hand desires using the egg projectiles."},
                new Module { name = "Projectile Blind All", enableMethod = Projectile.ProjectileBlindAll, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Blinds everybody in the room using the egg projectiles."},

                new Module { name = "Projectile Nuke Gun", method = Projectile.ProjectileNukeGun, toolTip = "Spawns a lot of projectiles airstriking from the sky at wherever your hand desires.", settings = "Change Projectile" },

                new Module { name = $"Projectile Rain {Bracket("green", "T")}", method = Projectile.ProjectileRain, toolTip = "Rains projectiles around you when holding <color=green>trigger</color>.", settings = "Change Projectile"},
                new Module { name = $"Projectile Hail {Bracket("green", "T")}", method = Projectile.ProjectileHail, toolTip = "Hails projectiles around you when holding <color=green>trigger</color>.", settings = "Change Projectile"},
                new Module { name = $"Projectile Fountain {Bracket("green", "T")}", method = Projectile.ProjectileFountain, toolTip = "Fountains projectiles above you when holding <color=green>trigger</color>.", settings = "Change Projectile"},
                new Module { name = $"Projectile Positional Fountain {Bracket("green", "G")}", method = Projectile.ProjectilePositionalFountain, disableMethod = Projectile.DisableProjectilePositionalFountain, toolTip = "Place a fountain <color=green>grip</color> and use it with <color=green>trigger</color>. It will fountain projectiles at wherever the fountain is.", settings = "Change Projectile"},

                new Module { name = $"Projectile Orbit {Bracket("green", "T")}", method = Projectile.ProjectileOrbit, toolTip = "Orbits projectiles around you when holding <color=green>trigger</color>.", settings = "Change Projectile"},
                new Module { name = $"Projectile Aura {Bracket("green", "T")}", method = Projectile.ProjectileAura, toolTip = "Randomly spawns projectiles around you when holding <color=green>trigger</color>.", settings = "Change Projectile"},

                new Module { name = "Large Snowballs", enableMethod =() => SnowballGrowth.enabled = true, disableMethod =() => SnowballGrowth.enabled = false, toolTip = "Makes snowballs by default the largest size.", settings = "Change Snowball Size"},

                new Module { name = "Fast Snowballs", displayName = "Fast Projectiles", method = Projectile.FastSnowballs, disableMethod = Projectile.FixSnowballs, toolTip = "Makes projectiles go really fast when thrown."},
                new Module { name = "Slow Snowballs", displayName = "Slow Projectiles", method = Projectile.SlowSnowballs, disableMethod = Projectile.FixSnowballs, toolTip = "Makes projectiles go really slow when thrown."},
                new Module { name = "Snowball Aimbot", enableMethod =() => SnowballLaunch.enabled = true, method = SnowballLaunch.Debug, disableMethod =() => SnowballLaunch.enabled = false, toolTip = "Redirects your snowballs to the closest nearby players when you throw them."},

                new Module { name = "Snowball Punch Mod", method = Projectile.SnowballPunchMod, toolTip = "Flings people when you punch them."},
                new Module { name = "Snowball Boxing", method = Projectile.SnowballBoxing, toolTip = "Gives everyone the punch mod by using snowballs."},
                new Module { name = $"Snowball Dash {Bracket("green", "A")}", method = Projectile.SnowballDash, toolTip = "Allows other players to dash themself into the air with the snowballs."},
                new Module { name = "Snowball High Jump", method = Projectile.SnowballHighJump, toolTip = "Allow everyone to jump higher using snowballs."},
                new Module { name = "Snowball Particle Gun", method = Projectile.SnowballParticleGun, toolTip = "Spawns snowball particles wherever your hand desires."},
                new Module { name = "Snowball Impact Effect Gun", method = Projectile.SnowballImpactEffectGun, toolTip = "Spawns snowball impact events on whoever your hand desires."},

                new Module { name = $"Snowball Fling Zone {Bracket("green", "G")}", method = Projectile.SnowballFlingZone, disableMethod = Projectile.DisableSnowballFlingZone, toolTip = "Spawn and move fling zones with your <color=green>right grip</color>. Press <color=green>trigger</color> to remove fling zones."},

                new Module { name = "Snowball Fling Gun", method = Projectile.SnowballFlingGun, toolTip = "Flings whoever your hand desires."},
                new Module { name = $"Snowball Fling All {Bracket("green", "T")}", method = Projectile.SnowballFlingAll, toolTip = "Flings everybody when holding <color=green>trigger</color>."},
                new Module { name = "Snowball Safety Bubble", aliases = new[] { "Snowball Fling Aura" }, method = Projectile.SnowballSafetyBubble, toolTip = "Anyone who gets too close to you will be launched away."},

                new Module { name = "Snowball Protect Gun", method = Projectile.SnowballProtectGun, toolTip = "Protects whoever your hand desires by flinging anyone who gets too close. "},
                new Module { name = "Snowball Protect All", method = Projectile.SnowballProtectAll, toolTip = "Protects everyone by flinging anyone who gets too close. "},

                new Module { name = "Snowball Fling Vertical Gun", method = Projectile.SnowballFlingVerticalGun, toolTip = "Flings whoever your hand desires vertically."},
                new Module { name = $"Snowball Fling Vertical All {Bracket("green", "T")}", method = Projectile.SnowballFlingVerticalAll, toolTip = "Flings everybody vertically when holding <color=green>trigger</color>."},
                new Module { name = "Snowball Bring Gun", method = Projectile.SnowballBringGun, toolTip = "Flings everybody towards wherever your hand desires."},
                new Module { name = "Snowball Push Gun", method = Projectile.SnowballPushGun, aliases = new[] { "Snowball Fling Away Gun" }, toolTip = "Flings everybody away from wherever your hand desires."},

                new Module { name = "Snowball Bring Player Gun", method = Projectile.SnowballBringPlayerGun, toolTip = "Flings whoever your hand desires towards you."},
                new Module { name = "Snowball Bring All Players", method = Projectile.SnowballBringAllPlayers, toolTip = "Flings everyone towards you."},

                new Module { name = "Snowball Push Player Gun", method = Projectile.SnowballPushPlayerGun, toolTip = "Flings whoever your hand desires away from you."},
                new Module { name = "Snowball Push All Players", method = Projectile.SnowballPushAllPlayers, toolTip = "Flings everyone away from you."},

                new Module { name = "Snowball Buttocks", method = Projectile.SnowballButtocks, disableMethod = Projectile.DisableSnowballGenitals, toolTip = "Gives you fake buttocks using the snowballs." },
                new Module { name = "Snowball Breasts", method = Projectile.SnowballBreasts, disableMethod = Projectile.DisableSnowballGenitals, toolTip = "Gives you fake breasts using the snowballs." },

                new Module { name = $"Anti Report {Bracket("green", "Snowball Fling")}", method = Projectile.AntiReportSnowballFling, toolTip = "Flings whoever tries to report you with the snowballs.", settings = "Change Anti Report Distance"}
            },
            ["Building Block Mods"] = new[]
            {
                new Module { name = "Exit Building Block Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page."},

                new Module { name = "Get Builder Watch", method = Blocks.GiveBuilderWatch, isTogglable = false, toolTip = "Gives you the builder watch without needing to be in attic."},
                new Module { name = "Remove Builder Watch", method = Blocks.RemoveBuilderWatch, isTogglable = false, toolTip = "Disables the builder watch."},

                new Module { name = "Noclip Building", method = Blocks.NoclipBuilding, disableMethod = Blocks.DisableNoclipBuilding, toolTip = "Disables the colliders of every block in the block map."},
                new Module { name = "Overlap Building", enableMethod =() => PieceOverlap.enabled = true, disableMethod =() => PieceOverlap.enabled = false, toolTip = "Lets you place pieces inside of each other in the attic."},
                new Module { name = "Small Building", enableMethod =() => PieceInteraction.enabled = true, disableMethod =() => PieceInteraction.enabled = false, toolTip = "Lets you build in the block map while small."},
                new Module { name = "Multi Grab", method = Blocks.MultiGrab, toolTip = "Lets you grab multiple objects."},

                new Module { name = "Block Size Toggle", method = Fun.AtticSizeToggle, toolTip = "Toggles your scale when pressing <color=green>grip</color> or <color=green>trigger</color>."},
                new Module { name = $"Grab All Nearby Blocks {Bracket("green", "G")}", method = Blocks.GrabAllBlocksNearby, toolTip = "Grabs every nearby building block when holding <color=green>G</color>."},
                new Module { name = $"Grab All Selected Blocks {Bracket("green", "G")}", method = Blocks.GrabAllSelectedNearby, toolTip = "Grabs every nearby building block that matches your selection when holding <color=green>G</color>."},

                new Module { name = $"Massive Block {Bracket("green", "G")}", method = Blocks.MassiveBlock, toolTip = "Spawns you a massive block when you press <color=green>grip</color>."},
                new Module { name = "Select Block Gun", method = Blocks.SelectBlockGun, toolTip = "Selects whatever building block your hand desires to be used for the building mods." },
                new Module { name = "Copy Block Info Gun", method = Blocks.CopyBlockInfoGun, toolTip = "Copies whatever building block your hand desires to be used for the building mods to your clipboard." },
                new Module { name = "Building Block Browser", method = Blocks.BlockBrowser, isTogglable = false, toolTip = "Browse through every block that you can spawn and select it." },

                new Module { name = $"Grab Building Blocks {Bracket("green", "G")}", method = Blocks.SpamGrabBlocks, toolTip = "Forces the building block into your hand when holding <color=green>grip</color>." },
                new Module { name = $"Building Block Minigun {Bracket("green", "G")}", method = Blocks.BuildingBlockMinigun, toolTip = "Spams building blocks out of your hand when holding <color=green>grip</color>." },
                new Module { name = "Building Block Gun", method = Blocks.BlocksGun, toolTip = "Moves the building blocks to wherever your hand desires." },

                new Module { name = "Orbit Building Blocks", method = Blocks.OrbitBlocks, toolTip = "Orbits the building blocks around you." },
                new Module { name = "Rain Building Blocks", method = Blocks.RainBuildingBlocks, toolTip = "Makes the building blocks fall around you like rain." },
                new Module { name = "Building Block Fountain", method = Blocks.BuildingBlockFountain, toolTip = "Spurts building blocks out of your head like a fountain." },
                new Module { name = "Building Block Aura", method = Blocks.BuildingBlockAura, toolTip = "Moves the building blocks around you at random positions." },
                new Module { name = "Block Trail", enableMethod = Blocks.EnableBlockTrail, method = Blocks.BlockTrail, toolTip = "Places building blocks behind you as you move." },
                new Module { name = "Block Firework", method = Blocks.BlockFirework, isTogglable = false, toolTip = "Launches a ring of building blocks out of your right hand like a firework." },

                new Module { master = true, name = "Block Sphere", method = Blocks.BlockSphere, toolTip = "Spawns blocks in a sphere around you. Requires master client."},
                new Module { master = true, name = "Block Sphere Gun", method = Blocks.BlockSphereGun, toolTip = "Spawns blocks in a sphere at wherever your hand desires. Requires master client."},
                new Module { master = true, name = "Block Igloo Gun", method = Blocks.IglooGun, toolTip = "Encases whoever your hand desires in an igloo of blocks. Requires master client."},
                new Module { master = true, name = "Block Ellipsoid Gun", method = Blocks.EllipsoidGun, toolTip = "Makes circles of blocks along each axis at wherever your hand desires. Requires master client."},
                new Module { master = true, name = "Suffocate Gun", method = Blocks.SuffocateGun, toolTip = "Suffocates whoever your hand desires with blocks. Requires master client."},
                new Module { master = true, name = "Float Gun", method = Blocks.FloatGun, toolTip = "Floats whoever your hand desires with a block. Requires master client."},

                new Module { name = "Building Block Text Gun", enableMethod =() => Prompt("What text would you like to show?", true, ("Done", () => Fun.textToRender = keyboardInput.ToUpper()), ("Cancel", null)), method = Blocks.BuildingBlockTextGun, toolTip = "Spawns entities in the shape of the text you desire in the ghost reactor."},

                new Module { name = "3D Printer", method =() => CurrentCategoryName = "3D Printer", isTogglable = false, toolTip = "Opens the 3D printer, which builds STL, OBJ, FBX and G-code files out of building blocks."},

                new Module { name = "Place Building Block Gun", method = Blocks.PlaceBlockGun, toolTip = "Places whatever building block your hand desires on the last grid space you have placed blocks on." },

                new Module { name = "Destroy Building Block Gun", method = Blocks.DestroyBlockGun, toolTip = "Shreds whatever building block your hand desires." },
                new Module { name = "Destroy Building Blocks", displayName = "Destroy All Building Blocks", method = Blocks.DestroyBlocks, toolTip = "Shreds every building block." },

                new Module { name = "Save Builder Table Data", method = Blocks.SaveBuilderTableData, isTogglable = false, toolTip = "Dumps the data of your current build to a JSON file." },
                new Module { name = "Load Builder Table Data", method = Blocks.LoadBuilderTableData, isTogglable = false, toolTip = "Loads the data of the dumped JSON files in your game directory and saves it to your current slot." },

                // Former Master Mods
                new Module { master = true, name = "Virtual Stump Crash Gun", method = Master.MasterVirtualStumpCrashGun, toolTip = "Crashes whoever your hand desires in the virtual stump."},
                new Module { master = true, name = "Virtual Stump Crash All", method = Master.MasterVirtualStumpCrashAll, toolTip = "Crashes everyone in the virtual stump."},
                new Module { master = true, name = "Unlimited Building", enableMethod = Blocks.UnlimitedBuilding, disableMethod = Blocks.DisableUnlimitedBuilding, toolTip = "Unlimits building, disabling drop zones and letting you place on people's plots." },
                new Module { master = true, name = $"Shotgun {Bracket("green", "G")}", method = Master.Shotgun, toolTip = "Spawns you a shotgun when you press <color=green>grip</color>."},
                new Module { master = true, name = "Building Block Crash Gun", method = Blocks.BlockCrashGun, toolTip = "Crashes whoever your hand desires if they are inside of the block map."},
                new Module { master = true, name = $"Building Block Crash All {Bracket("green", "T")}", method = Blocks.BlockCrashAll, toolTip = "Crashes everybody inside of the block map."},
                new Module { master = true, name = $"Building Block Crash All Except You {Bracket("green", "T")}", method = Blocks.BlockCrashAllExcept, toolTip = "Crashes everybody except you inside of the block map, one at a time."},
                new Module { master = true, name = $"Building Block Crash On Touch {Bracket("green", "T")}", method = Blocks.BlockCrashOnTouch, toolTip = "Crashes whoever touches you inside of the block map."},
                new Module { master = true, name = "Building Block Crash Touch Gun", method = Blocks.BlockCrashTouchGun, toolTip = "Crashes whoever your hand desires inside of the block map on contact."},
                new Module { master = true, name = "Building Block Trap Gun", method = Blocks.BlockTrapGun, toolTip = "Traps whoever your hand desires in a box of crash blocks."},
                new Module { master = true, name = "Give Building Block Crash Touch", method = Blocks.GiveBlockCrashTouch, isTogglable = false, toolTip = "Gives everyone a touching crash block at your position."},
                new Module { master = true, name = "Block Anti Report", enableMethod = Master.EnableAtticAntiReport, method = Master.AtticAntiReport, toolTip = "Automatically builds blocks around your report button."},
                new Module { master = true, name = "Block Draw Gun", displayName = "Building Block Draw Gun", method = Master.AtticDrawGun, toolTip = "Draw wherever your hand desires."},
                new Module { master = true, name = "Block Build Gun", displayName = "Building Block Build Gun",method = Master.AtticBuildGun, toolTip = "Draw wherever your hand desires with no delay."},
                new Module { master = true, name = "Block Tower Gun", displayName = "Building Block Tower Gun",method = Master.AtticTowerGun, toolTip = "Builds a tower wherever your hand desires."},
                new Module { master = true, name = "Block Freeze Gun", displayName = "Building Block Freeze Gun", method = Master.AtticFreezeGun, toolTip = "Freeze whoever your hand desires."},
                new Module { master = true, name = $"Block Freeze All {Bracket("green", "T")}", displayName = $"Building Block Freeze All {Bracket("green", "T")}", method = Master.AtticFreezeAll, toolTip = "Freezes everyone in the lobby when holding <color=green>trigger</color>."},
                new Module { master = true, name = "Block Float Gun", displayName = "Building Block Float Gun", method = Master.AtticFloatGun, toolTip = "Makes whoever your hand desires float using the building blocks."},
                new Module { master = true, name = "Building Block Fling Gun", method = Master.AtticFlingGun, toolTip = "Flings whoever your hand desires using the building blocks."},
                new Module { master = true, name = "Building Block Bring Gun", method = Master.AtticBringGun, toolTip = "Brings whoever your hand desires using the building blocks."},
                new Module { master = true, name = "Building Block Push Gun", method = Master.AtticPushGun, toolTip = "Pushes whoever your hand desires using the building blocks."},
                new Module { master = true, name = "Cover Entrance", enableMethod =() => Master.CoverObject(0), disableMethod =() => Master.UncoverObject(0), toolTip = "Blocks off the monke blocks entrance so no one can leave. Requires master client."},
                new Module { master = true, name = "Cover Board", enableMethod =() => Master.CoverObject(1), disableMethod =() => Master.UncoverObject(1), toolTip = "Blocks off the monke blocks board so no one can access it. Requires master client."},
                new Module { master = true, name = "Cover Computer", enableMethod =() => Master.CoverObject(2), disableMethod =() => Master.UncoverObject(2), toolTip = "Blocks off the monke blocks computer so no one can access it. Requires master client."},
                new Module { master = true, name = "Cover GameMode", enableMethod =() => Master.CoverObject(3), disableMethod =() => Master.UncoverObject(3), toolTip = "Blocks off the monke blocks gamemode changer so no one can access it. Requires master client."},
                new Module { master = true, name = "Cover SizeChangers", enableMethod =() => Master.CoverObject(4), disableMethod =() => Master.UncoverObject(4), toolTip = "Blocks off the monke blocks size changers so no one can access them. Requires master client."},
                new Module { master = true, name = "Cover Private Plots", enableMethod =() => Master.CoverObject(5), disableMethod =() => Master.UncoverObject(5), toolTip = "Blocks off the monke blocks private plots. Requires master client."},
                new Module { master = true, name = "Cover Elevator", enableMethod =() => Master.CoverObject(6), disableMethod =() => Master.UncoverObject(6), toolTip = "Blocks off the monke blocks elevator so no one can access it. Requires master client."},
                new Module { master = true, name = "Cover ShareMyBlocks", enableMethod =() => Master.CoverObject(7), disableMethod =() => Master.UncoverObject(7), toolTip = "Blocks off the ShareMyBlocks entrance. Requires master client."},
                new Module { master = true, name = "Cover All", method =() => Master.CoverObject(Random.Range(0, 8)), isTogglable = false, toolTip = "Blocks off a random monke blocks object. Requires master client."},
            },

            ["3D Printer"] = new[]
            {
                new Module { name = "Exit 3D Printer", method =() => CurrentCategoryName = "Building Block Mods", isTogglable = false, toolTip = "Returns you back to the building block mods."},

                new Module { name = "Select Printer Model", method = Blocks.ModelBrowser, isTogglable = false, toolTip = "Browse through the STL, OBJ, FBX and G-code files in your models folder and pick one to print."},
                new Module { name = "Open Printer Models Folder", method = Blocks.OpenModelFolder, isTogglable = false, toolTip = "Opens the folder to put your 3D models in."},

                new Module { master = true, name = "3D Printer Gun", method = Blocks.PrinterGun, toolTip = "Prints the selected model out of floating blocks at wherever your hand desires. Requires master client."},
                new Module { name = "Stop Printing", method = Blocks.StopPrinting, isTogglable = false, toolTip = "Stops the current print. The blocks that are already there stay."},
                new Module { master = true, name = "Remove Printed Models", method = Blocks.RemovePrints, isTogglable = false, toolTip = "Removes every block you printed in this room. Requires master client."},

                ButtonHelper.CreateNumeric("Change Printer Size", 1, 20, Blocks.printerSize, v => Blocks.printerSize = v, v => v * 5 + " Blocks", "Changes how many blocks long the longest side of the model is. Bigger prints have more detail."),
                ButtonHelper.Create("Change Printer Blocks", () => Blocks.PrinterBlockNames, Blocks.printerBlocks, v => Blocks.printerBlocks = v, "Mixed uses cubes, columns and walls to need fewer blocks. Selected Block uses the block from the building block browser."),
                ButtonHelper.Create("Change Printer Material", () => Blocks.PrinterMaterialNames, Blocks.printerMaterial, v => Blocks.printerMaterial = v, "Changes the material of the printed blocks."),
                ButtonHelper.Create("Change Printer Rotation", () => Blocks.PrinterRotationNames, Blocks.printerRotation, v => Blocks.printerRotation = v, "Turns the model if it prints lying down or upside down."),
            },

            ["Entity Mods"] = new[]
            {
                new Module { name = "Exit Entity Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page."},

                new Module { name = "Entity Browser", method = SIGadgets.EntityBrowser, isTogglable = false, toolTip = "Browse through every spawnable entity and select it."},
                new Module { name = "Select Entity Gun", method = SIGadgets.SelectEntityGun, toolTip = "Selects the entity you aim at to be used for the entity mods."},
                new Module { name = "Entity Gun", method = SIGadgets.ItemGun, toolTip = "Spawns the selected entity at wherever your hand desires."},
                new Module { name = $"Entity Spam {Bracket("green", "G")}", method = SIGadgets.ItemSpammer, toolTip = "Spawns the selected entity out of your hand when holding <color=green>grip</color>."},
                new Module { name = $"Entity Minigun {Bracket("green", "G")}", method = SIGadgets.ItemMinigun, toolTip = "Shoots the selected entity out of your hand when holding <color=green>grip</color>."},
                new Module { name = $"Entity Orbit {Bracket("green", "G")}", method = SIGadgets.ItemOrbit, toolTip = "Spams the selected entity around you when holding <color=green>grip</color>."},
                new Module { name = $"Entity Trail {Bracket("green", "G")}", enableMethod = SIGadgets.EnableItemTrail, method = SIGadgets.ItemTrail, toolTip = "Leaves a trail of the selected entity behind you when moving."},
                new Module { name = "Entity Aura", method = SIGadgets.ItemAura, toolTip = "Creates a ball of the selected entity around you."},
                new Module { name = "Entity Fountain", method = SIGadgets.ItemFountain, toolTip = "Spurts the selected entity out of your head like a fountain."},
                new Module { name = "Rain Entities", method = SIGadgets.ItemRain, toolTip = "Makes the selected entity fall around you like rain."},
                new Module { name = "Entity Sphere", method = SIGadgets.ItemSphere, toolTip = "Spawns the selected entity in a ball around you."},
                new Module { name = "Entity Sphere Gun", method = SIGadgets.ItemSphereGun, toolTip = "Spawns the selected entity in a sphere at wherever your hand desires."},
                new Module { name = "Entity Insta Sphere Gun", method = SIGadgets.ItemInstaSphereGun, isTogglable = false, toolTip = "Shoot and instantly spawn a sphere of 102 selected entities."},
                new Module { name = "Entity Ellipsoid Gun", method = SIGadgets.ItemEllipsoidGun, isTogglable = false, toolTip = "Shoot and make circles along each axis with the selected entity."},
                new Module { name = "Entity Text Gun", enableMethod =() => Prompt("What text would you like to show?", true, ("Done", () => Fun.textToRender = keyboardInput.ToUpper()), ("Cancel", null)), method = SIGadgets.ItemTextGun, toolTip = "Spawns the selected entity in the shape of the text you desire."},
                new Module { name = "Entity Draw Gun", method = SIGadgets.ItemDrawGun, toolTip = "Allows you to draw with the selected entity."},
                new Module { name = $"Gadget Spam {Bracket("green", "G")}", method = SIGadgets.GadgetSpamGrip, toolTip = "Spawns random gadgets out of your hand when holding <color=green>grip</color>."},
                new Module { name = "Gadget Gun", method = SIGadgets.GadgetSpamGun, toolTip = "Spawns random gadgets at wherever your hand desires."},
                new Module { name = "Rain Gadgets", method = SIGadgets.RainGadgets, toolTip = "Makes random gadgets fall around you like rain."},
                new Module { master = true, name = "Destroy All Items", method = SIGadgets.DestroyAllItems, isTogglable = false, toolTip = "Destroys all the items."},
                new Module { name = "Destroy Entity Gun", method = GhostReactorMods.DestroyEntityGun, toolTip = "Destroys any entity which your hand desires."},
                new Module { master = true, name = "Entity Crash Gun", method = SIGadgets.ActiveEntityCrashGun, toolTip = "Crashes whoever your hand desires using the global active entity manager."},
                new Module { master = true, name = "Entity Crash All", method = SIGadgets.ActiveEntityCrashAll, isTogglable = false, toolTip = "Crashes everyone using the global active entity manager."},
                new Module { master = true, name = "Entity Break Audio Gun", method = SIGadgets.ActiveEntityBreakAudioGun, toolTip = "Breaks the audio of whoever your hand desires using the global active entity manager."},
                new Module { master = true, name = "Entity Break Audio All", method = SIGadgets.ActiveEntityBreakAudioAll, isTogglable = false, toolTip = "Breaks everyone's audio using the global active entity manager."},
                new Module { master = true, name = "Entity Lag Gun", method = SIGadgets.EntityLagGun, toolTip = "Spawns a random entity at your position, only for whoever your hand desires."},
                new Module { master = true, name = "Entity Lag All", method = SIGadgets.EntityLagAll, isTogglable = false, toolTip = "Spawns a random entity at your position for everyone else."},
                new Module { master = true, name = "Entity Crash Gun", displayName = "Entity Crash Gun", method = SIGadgets.EntityCrashDupeGun, toolTip = "Spawns 8 random entities at a fixed spot, only for whoever your hand desires."},
                new Module { master = true, name = "Entity Crash All", displayName = "Entity Crash All", method = SIGadgets.EntityCrashDupeAll, isTogglable = false, toolTip = "Spawns 8 random entities at a fixed spot for everyone else."},
                new Module { name = "Item ESP", method = Fun.ItemESP, toolTip = "Puts dots on your screen at where all of the entities are."},
                new Module { name = "Item Grab Gun", method = Fun.ItemPointGun, toolTip = "Grabs whatever entity your hand desires."},
            },

            ["Overpowered Mods"] = new[]
            {
                new Module { name = "Exit Overpowered Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},

                new Module { master = true, name = "VIM Kick Gun", method = Overpowered.VIMKickGun, toolTip = "Kicks whoever your hand desires if you created the room as a fan club subscriber.", subscription = true },
                new Module { master = true, name = "VIM Kick All", method = Overpowered.VIMKickAll, isTogglable = false, toolTip = "Kicks everyone if you created the room as a fan club subscriber.", subscription = true },
                new Module { master = true, name = "Virtual Stump Kick Gun", method = Overpowered.VirtualStumpKickGun, toolTip = "Kicks whoever your hand desires in the virtual stump."},
                new Module { master = true, name = "Virtual Stump Kick All", method = Overpowered.VirtualStumpKickAll, toolTip = "Kicks everyone in the virtual stump."},
                new Module { master = true, name = "Zone Table Crash Gun", method = Overpowered.ZoneTableCrashGun, toolTip = "Crashes whoever your hand desires with a poisoned zone table stream."},
                new Module { master = true, name = "Zone Table Crash All", method = Overpowered.ZoneTableCrashAll, isTogglable = false, toolTip = "Crashes everyone with a poisoned zone table stream."},
                new Module { master = true, name = "Set Master Client", method = Overpowered.SetMasterClientByKick, isTogglable = false, detected = true, toolTip = "Kicks everyone above you on the leaderboard from the top down until you have master client."},
                new Module { master = true, name = "Auto Try Get Zone Auth", enableMethod =() => iiMenu.Patches.Safety.AutoZoneAuth.enabled = true, disableMethod =() => iiMenu.Patches.Safety.AutoZoneAuth.enabled = false, toolTip = "When you go into a map by yourself, you will have zone auth."},
                new Module { master = true, name = "Spaz Targets", method = Overpowered.TargetSpam, toolTip = "Gives the targets a seizure."},
                new Module { master = true, name = "Log Spam All", method = Overpowered.LogSpamAll, disableMethod = Overpowered.DisableLogSpamAll, toolTip = "Teleports your rig to random map join triggers, filling everyone logs with errors."},
                new Module { master = true, name = "Log Spam All V2", method = Overpowered.LogSpamTargets, toolTip = "Cycles the target range scores, filling everyone logs with errors. Requires master client."},
                new Module { master = true, name = "Log Spam All V3", method = Overpowered.LogSpamVoice, isTogglable = false, toolTip = "Spams the voice chat event with invalid data, filling everyone logs with errors."},
                new Module { master = true, name = "Log Spam All V4", method = Overpowered.LogSpamBlocks, isTogglable = false, toolTip = "Drops a logging block in monke blocks, filling everyone logs with errors. Requires master client."},
                new Module { master = true, name = "Log Spam All V5", method =() => Overpowered.LogSpamEntities(46876848), isTogglable = false, toolTip = "Spawns broken entities above you, filling everyone logs with errors."},
                new Module { master = true, name = "Log Spam All V6", method =() => Overpowered.LogSpamEntities(618507822), isTogglable = false, toolTip = "Spawns broken entities above you, filling everyone logs with errors."},
                new Module { master = true, name = "Hit Target Gun", method = Overpowered.HitTargetGun, toolTip = "Hits the target your hand desires. Requires master client."},
                new Module { master = true, name = "Hit All Targets", method = Overpowered.HitAllTargets, isTogglable = false, toolTip = "Hits all the targets. Requires master client."},
                new Module { master = true, name = "Spaz Target Gun", method = Overpowered.SpazTargetGun, toolTip = "Spazzes the score of the target your hand desires. Requires master client."},
                new Module { master = true, name = "Spaz All Targets", method = Overpowered.SpazAllTargets, isTogglable = false, toolTip = "Spazzes the score of all the targets. Requires master client."},
                new Module { master = true, name = "Break Target Gun", method = Overpowered.BreakTargetGun, toolTip = "Breaks the target your hand desires. Requires master client."},
                new Module { master = true, name = "Break All Targets", method = Overpowered.BreakAllTargets, isTogglable = false, toolTip = "Breaks all the targets. Requires master client."},
                new Module { master = true, name = "Reset Target Gun", method = Overpowered.ResetTargetGun, toolTip = "Resets the target your hand desires. Requires master client."},
                new Module { master = true, name = "Reset All Targets", method = Overpowered.ResetAllTargets, isTogglable = false, toolTip = "Resets all the targets. Requires master client."},
                new Module { master = true, name = "Spaz Ranked State", method = Overpowered.SpazRankedState, toolTip = "Spazzes the state of ranked. Requires master client."},

                new Module { master = true, name = "Skeleton Drag Player", method = MinesSkeleton.AppQuitGun, toolTip = "Shoot someone to make the mines skeleton drag them under the map, force quitting their game if their skeleton urn is opened. Requires master client." },
                new Module { master = true, name = "Activate Mines Skeleton", method =() => MinesSkeleton.Catch(true), isTogglable = false, toolTip = "Wakes up the mines skeleton for everyone. Requires master client." },
                new Module { master = true, name = "Reset Mines Skeleton", method =() => MinesSkeleton.Catch(false), isTogglable = false, toolTip = "Puts the mines skeleton back to sleep for everyone. Requires master client." },

                new Module { master = true, name = "Room Morning Time", method =() => Overpowered.SetRoomTimeOfDay(1), isTogglable = false, toolTip = "Sets the time of day to morning for everyone in the room. Requires master client.", subscription = true },
                new Module { master = true, name = "Room Day Time", method =() => Overpowered.SetRoomTimeOfDay(3), isTogglable = false, toolTip = "Sets the time of day to daytime for everyone in the room. Requires master client.", subscription = true },
                new Module { master = true, name = "Room Evening Time", method =() => Overpowered.SetRoomTimeOfDay(7), isTogglable = false, toolTip = "Sets the time of day to evening for everyone in the room. Requires master client.", subscription = true },
                new Module { master = true, name = "Room Night Time", method =() => Overpowered.SetRoomTimeOfDay(0), isTogglable = false, toolTip = "Sets the time of day to night for everyone in the room. Requires master client.", subscription = true },
                new Module { master = true, name = "Spaz Room Time", method = Overpowered.SpazRoomTime, disableMethod = Overpowered.StopSpazRoomTime, toolTip = "Changes the time of day for everyone in the room to a random one every 0.1 seconds. Requires master client.", subscription = true },
                new Module { master = true, name = "Reset Room Time", method =() => Overpowered.SetRoomTimeOfDay(-1), isTogglable = false, toolTip = "Returns the time of day to normal for everyone in the room. Requires master client.", subscription = true },

                new Module { master = true, name = "Critters Crash Gun", method = Overpowered.CritterCrashGun, toolTip = "Crashes whoever your hand desires using critter ownership. Requires master client." },
                new Module { master = true, name = "Critters Crash All", method = Overpowered.CritterCrashLobby, isTogglable = false, toolTip = "Crashes everyone in the room using critter ownership. Requires master client." },
                new Module { name = "Critters Freeze Master", method = Overpowered.CrittersFreeze, isTogglable = false, toolTip = "Repeatedly crashes whoever owns the critters guard until nobody is left. Works without master client." },

                new Module { name = "Projectile Lag Gun", method = Projectile.ProjectileLagGun, toolTip = "Lags whoever your hand desires using the balloon animal projectiles."},
                new Module { name = "Projectile Lag All", method = Projectile.ProjectileLagAll, toolTip = "Lags everybody in the room using the balloon animal projectiles."},
                new Module { name = "Projectile Crash Gun", method = Projectile.ProjectileCrashGun, toolTip = "Lags whoever your hand desires using the popcorn projectiles."},
                new Module { name = "Projectile Crash All", method = Projectile.ProjectileCrashAll, toolTip = "Lags everybody in the room using the popcorn projectiles."},
                new Module { name = "Tag State Gun", method = Overpowered.TagStateGun, toolTip = "Corrupts the master client's last-tagged-by state for whoever your hand desires, no distance check." },
                new Module { name = "Tag State All", method = Overpowered.TagStateAll, toolTip = "Corrupts the master client's last-tagged-by state for everyone in the room, no distance check." },

                new Module { name = "Ghost Lab Doors Open", method = Overpowered.GhostLabDoorsOpen, isTogglable = false, toolTip = "Opens the Ghost Lab entrance doors for everyone." },
                new Module { name = "Ghost Lab Doors Close", method = Overpowered.GhostLabDoorsClose, isTogglable = false, toolTip = "Closes the Ghost Lab entrance doors for everyone." },
                new Module { name = "Ghost Lab Doors Spam", method = Overpowered.GhostLabDoorsSpam, toolTip = "Rapidly toggles the Ghost Lab entrance doors for everyone." },
                new Module { name = "Ghost Lab Door Crash Gun", method = Overpowered.GhostLabDoorCrashGun, toolTip = "Crashes the Ghost Lab door state for whoever your hand desires." },
                new Module { name = "Ghost Lab Door Crash All", method = Overpowered.GhostLabDoorCrashAll, toolTip = "Spams a negative door index to crash whoever owns the Ghost Lab door state." },
                new Module { name = "Open All Doors", method = Overpowered.DoorsOpenAll, isTogglable = false, toolTip = "Opens every door in the map for everyone." },
                new Module { name = "Close All Doors", method = Overpowered.DoorsCloseAll, isTogglable = false, toolTip = "Closes every door in the map for everyone." },
                new Module { name = "Door Spam", method = Overpowered.DoorsSpam, toolTip = "Rapidly opens and closes every door in the map for everyone." },
                new Module { name = "Whack-a-Mole Gun", method = Overpowered.WhackAMoleGun, toolTip = "Starts whack-a-mole for whoever your hand desires." },
                new Module { name = "Whack-a-Mole All", method = Overpowered.WhackAMoleAll, toolTip = "Starts whack-a-mole for everyone in the room." },
                new Module { name = "Cauldron Ingredients Gun", method = Overpowered.CauldronGun, toolTip = "Throws random ingredients into the magic cauldron for whoever your hand desires." },
                new Module { name = "Cauldron Ingredients All", method = Overpowered.CauldronAll, toolTip = "Throws random ingredients into the magic cauldron for everyone." },
                new Module { name = "Skeleton Scare Gun", method = Overpowered.SkeletonScareGun, toolTip = "Triggers the second-look skeleton ghost on whoever your hand desires." },
                new Module { name = "Skeleton Scare All", method = Overpowered.SkeletonScareAll, toolTip = "Triggers the second-look skeleton ghost on everyone." },
                new Module { name = "Party Merge Pollution", method = Overpowered.PartyMergeAll, toolTip = "Floods everyone's party merge data with junk actor numbers." },

                new Module { name = "Fake Kick Gun", clientSided = true, method = Overpowered.FakeKickGun, toolTip = "Makes whoever your hand desires appear to have left the game. This mod is client sided." },
                new Module { name = "Fake Kick All", clientSided = true, method = Overpowered.FakeKickAll, isTogglable = false, toolTip = "Makes everyone in the room appear to have left the game. This mod is client sided." },
                new Module { name = "Fake Crash Gun", clientSided = true, method = Overpowered.FakeCrashGun, disableMethod = Overpowered.DisableFakeFreeze, toolTip = "Makes whoever your hand desires appear to crash, then leave the game. This mod is client sided." },
                new Module { name = "Fake Crash All", clientSided = true, method = Overpowered.FakeCrashAll, disableMethod = Overpowered.DisableFakeFreeze, isTogglable = false, toolTip = "Makes everyone in the room appear to crash, then leave the game. This mod is client sided." },
                new Module { name = "Fake Freeze Gun", clientSided = true, method = Overpowered.FakeFreezeGun, disableMethod = Overpowered.DisableFakeFreeze, toolTip = "Makes whoever your hand desires appear frozen in place. This mod is client sided." },
                new Module { name = "Fake Freeze All", clientSided = true, method = Overpowered.FakeFreezeAll, disableMethod = Overpowered.DisableFakeFreeze, isTogglable = false, toolTip = "Makes everyone in the room appear frozen in place. This mod is client sided." },

                new Module { name = "Voice Hijack Gun", method = Overpowered.VoiceHijackGun, disableMethod = Overpowered.DisableVoiceHijack, toolTip = "Makes your voice play through whoever your hand desires' voice slot."},

                new Module { name = "Open All Elevators", method = Fun.OpenAllElevators, isTogglable = false, toolTip = "Opens every elevator door on the map."},
                new Module { name = "Close All Elevators", method = Fun.CloseAllElevators, isTogglable = false, toolTip = "Closes every elevator door on the map."},


                new Module { name = "Delay Ban Gun", method = Overpowered.DelayBanGun, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Delay bans whoever your hand desires."},
                new Module { name = "Delay Ban All", enableMethod = Overpowered.DelayBanAll, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Delay bans everyone in the room."},

                new Module { name = "Force Grab", method =()=> Grabbing.ForceGrab(References.LocalRig.transform.position), toolTip = "Attempts to grab the hand of anyone who presses their grips." },
                new Module { name = "Force Grab Gun", postMethod = Grabbing.ForceGrabGun, disableMethod =() => References.LocalRig.enabled = true, toolTip = "Forcibly grab whoever your hand desires." },
                new Module { name = "Fling on Grab", method = Grabbing.FlingOnGrab, toolTip = "Flings the player when they grab you." },
                new Module { name = "Give Fly on Grab", method = Grabbing.GiveFlyOnGrab, toolTip = "When someone is holding you, they can fly by pressing their trigger." },

                new Module { name = "Lag Server", method =() => Overpowered.FreezeServer(1f, 11), toolTip = "Lags the room." },
                new Module { name = "Freeze Server", enableMethod =() => ViewSerialization.OverrideSerialization = () => false, method =() => Overpowered.FreezeServer(), disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Freezes the room." },
                new Module { name = "Crash Server", enableMethod =() => ViewSerialization.OverrideSerialization = () => false, method =() => Overpowered.FreezeServer(0.5f, 40), disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Crashes the room." },
                new Module { name = $"Za Warudo {Bracket("green", "T")}", enableMethod = Overpowered.ZaWarudo_enableMethod, method = Overpowered.ZaWarudo, toolTip = "Freeze all, but with special effects.", settings = "No Freeze Za Warudo" },

                new Module { name = $"Anti Report {Bracket("green", "Fling")}", method = Overpowered.AntiReportFling, toolTip = "Flings whoever tries to report you.", settings = "Change Anti Report Distance"},

                new Module { name = "Grab Fling Gun", enableMethod =() => Grabbing.GrabStatus = true, method = Grabbing.GrabFlingGun, disableMethod =() => Grabbing.GrabStatus = false, toolTip = "Tries to fling whoever your hand desires."},
                new Module { name = "Grab Fling All", enableMethod =() => Grabbing.GrabStatus = true, postMethod = Grabbing.GrabFlingAll, disableMethod =() => Grabbing.GrabStatus = false, toolTip = "Tries to fling everyone in the room."},
                //new Module { name = "Grab Tornado", aliases = new[] { "Tornado", "Grab Spin" }, enableMethod = Grabbing.EnableGrabTornado, postMethod = Grabbing.GrabTornado, disableMethod = Grabbing.DisableGrabTornado, toolTip = "Grabs players with both hands and spins you around, swinging them in a tornado."},

                //new ButtonInfo { name = "Grab Crash Gun", enableMethod =() => Grabbing.GrabStatus = true, postMethod = Grabbing.GrabCrashGun, disableMethod =() => Grabbing.GrabStatus = false, toolTip = "Tries to crash whoever your hand desires."},
                //new ButtonInfo { name = "Grab Crash All", enableMethod =() => Grabbing.GrabStatus = true, postMethod = Grabbing.GrabCrashAll, disableMethod =() => Grabbing.GrabStatus = false, toolTip = "Tries to crash everyone in the room."},

                new Module { name = "Deafen Gun", method = Overpowered.DeafenGun, toolTip = "Makes whoever your hand desires unable to hear anyone else." },
                new Module { name = "Deafen All", method = Overpowered.DeafenAll, toolTip = "Makes everyone in the room unable to hear anyone else." },

                new Module { name = "Lag Gun", method = Overpowered.LagGun, toolTip = "Lags whoever your hand desires.", settings = "Change Lag Power"},
                new Module { name = "Lag All", method = Overpowered.LagAll, toolTip = "Lags everyone in the room.", settings = "Change Lag Power"},
                new Module { name = "Lag Aura", method = Overpowered.LagAura, toolTip = "Lags players nearby.", settings = "Change Lag Power"},
                new Module { name = "Lag On Touch", method = Overpowered.LagOnTouch, toolTip = "Lags whoever you touch.", settings = "Change Lag Power" },
                new Module { name = "Leaderboard Lag", method = Overpowered.LeaderboardLag, disableMethod = Overpowered.DisableLeaderboardLag, toolTip = "Turns the Report button red and lags them until clicked again." },
                new Module { name = "Anti Report Lag", method = Overpowered.AntiReportLag, toolTip = "Lags whoever tries to report you." },

                new Module { name = "Crash Gun", method = Overpowered.CrashGun, toolTip = "Crashes whoever your hand desires using the selected crash method." },
                new Module { name = "Crash All", method = Overpowered.CrashAll, isTogglable = false, toolTip = "Crashes everyone in the room using the selected crash method." },
                new Module { name = "Crash Aura", method = Overpowered.CrashAura, toolTip = "Crashes nearby players using the selected crash method." },
                new Module { name = "Crash On Touch", method = Overpowered.CrashOnTouch, toolTip = "Crashes whoever you touch using the selected crash method." },
                new Module { name = "Leaderboard Crash", method = Overpowered.LeaderboardCrash, disableMethod = Overpowered.DisableLeaderboardCrash, toolTip = "Crashes anyone who hits Report on the scoreboard." },
                new Module { name = "Anti Report Crash", method = Overpowered.AntiReportCrash, toolTip = "Crashes whoever tries to report you." },
                
                new Module { name = "Server Mute All", method = VoiceControl.ServerMuteAll, toolTip = "Mutes everyone in the server."},
                new Module { name = "Lock Room", method =() => Overpowered.SetRoomStatus(false), isTogglable = false, toolTip = "Locks the room so no one else can join."},
                new Module { name = "Unlock Room", method =() => Overpowered.SetRoomStatus(true), isTogglable = false, toolTip = "Unlocks the room so anyone can join."},
                new Module { name = "Close Room", enableMethod =() => ViewSerialization.OverrideSerialization = () => false, method = Overpowered.CloseRoom, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Kicks everyone in the room." },
                new Module { name = "Spy Room", enableMethod =() => Overpowered.CreatePeerBase(), disableMethod =() => Overpowered.UnloadPeerBase(), toolTip = "Allows you to hear people whilst being disconnected from the room." },
                new Module { name = "Wiretap Room", enableMethod = Overpowered.PromptWiretapRoom, disableMethod = Overpowered.StopWiretap, toolTip = "Joins a room's voice chat without joining the game room, letting you listen in. You stay in your current room." },

                new Module { name = "Destroy Gun", method = Overpowered.DestroyGun, toolTip = "Block new players from seeing whoever your hand desires."},
                new Module { name = "Destroy All", method = Overpowered.DestroyAll, isTogglable = false, toolTip = "Block new players from seeing everyone."},
                new Module { name = "Destroy Aura", method = Overpowered.DestroyAura, toolTip = "Block new players from seeing players nearby you."},
                new Module { name = "Destroy On Touch", method = Overpowered.DestroyOnTouch, toolTip = "Block new players from seeing players you touch."},

                new Module { name = "Stump Kick Gun", method = Overpowered.StumpKickGun, toolTip = "Kicks whoever your hand desires if they are in stump." },
                new Module { name = "Stump Kick All", method = Overpowered.StumpKickAll, isTogglable = false, toolTip = "Kicks everyone in stump." },
                new Module { name = "Stump Anti Ban", method = Overpowered.StumpAntiBan, isTogglable = false, toolTip = "Sends everyone in stump to a modded lobby, invalidating their reports." },

                new Module { name = "Kick All to Orange", method =() => Overpowered.KickAllToScrewedRoom(0), isTogglable = false, toolTip = "Kicks everyone nearby into a room with a giant orange MENU name." },
                new Module { name = "Kick All to Sprite 1", method =() => Overpowered.KickAllToScrewedRoom(1), isTogglable = false, toolTip = "Kicks everyone nearby into a room named with a giant sprite." },
                new Module { name = "Kick All to Sprite 2", method =() => Overpowered.KickAllToScrewedRoom(2), isTogglable = false, toolTip = "Kicks everyone nearby into a room named with a giant sprite." },
                new Module { name = "Kick All to Bold", method =() => Overpowered.KickAllToScrewedRoom(3), isTogglable = false, toolTip = "Kicks everyone nearby into a room with a giant bold MENU name." },
                new Module { name = "Kick All to Rainbow", method =() => Overpowered.KickAllToScrewedRoom(4), isTogglable = false, toolTip = "Kicks everyone nearby into a room with a giant rainbow MENU name." },
                new Module { name = "Kick All to Sprite Wall", method =() => Overpowered.KickAllToScrewedRoom(5), isTogglable = false, toolTip = "Kicks everyone nearby into a room with every sprite from 1 to 16 at max size." },

                new Module { name = "Create Orange Room", method =() => Overpowered.CreateScrewedRoom(0), isTogglable = false, toolTip = "Creates a public lobby with a giant orange MENU name." },
                new Module { name = "Create Sprite 1 Room", method =() => Overpowered.CreateScrewedRoom(1), isTogglable = false, toolTip = "Creates a public lobby named with a giant sprite." },
                new Module { name = "Create Sprite 2 Room", method =() => Overpowered.CreateScrewedRoom(2), isTogglable = false, toolTip = "Creates a public lobby named with a giant sprite." },
                new Module { name = "Create Bold Room", method =() => Overpowered.CreateScrewedRoom(3), isTogglable = false, toolTip = "Creates a public lobby with a giant bold MENU name." },
                new Module { name = "Create Rainbow Room", method =() => Overpowered.CreateScrewedRoom(4), isTogglable = false, toolTip = "Creates a public lobby with a giant rainbow MENU name." },
                new Module { name = "Create Sprite Wall Room", method =() => Overpowered.CreateScrewedRoom(5), isTogglable = false, toolTip = "Creates a public lobby named with every sprite from 1 to 16 at max size." },

                new Module { name = "Elevator Kick Gun", method = Overpowered.ElevatorKickGun, toolTip = "Kicks whoever your hand desires if they are in the elevator."},
                new Module { name = "Elevator Kick All", method = Overpowered.ElevatorKickAll, isTogglable = false, toolTip = "Kicks everyone in the elevator."},
                new Module { name = "Elevator Kick Aura", method = Overpowered.ElevatorKickAura, toolTip = "Kicks players nearby you if they are in the elevator."},
                new Module { name = "Elevator Kick On Touch", method = Overpowered.ElevatorKickOnTouch, toolTip = "Kicks players you touch if they are in the elevator."},

                new Module { name = "Instant Party", method = Overpowered.InstantParty, toolTip = "Makes parties form instantly, instead of having to wait a couple of seconds." },
                new Module { name = "Leave Party", method =() => ManagerRegistry.FriendshipGroupDetection.LeaveParty(), isTogglable = false, toolTip = "Leaves the party, incase you can't pull off the string." },
                new Module { name = "Party Break Network Triggers", method = Overpowered.PartyBreakNetworkTriggers, toolTip = "Breaks the network triggers for anyone in your party." },

                new Module { name = "Party Kick Gun", method = Overpowered.PartyKickGun, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Kicks whoever your hand desires if they're in your party from the room."},
                new Module { name = "Party Kick All", method = Overpowered.PartyKickAll, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Kicks everyone in your party from the room."},
                new Module { name = "Party Kick Aura", method = Overpowered.PartyKickAura, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Kicks nearby party members from the room."},
                new Module { name = "Party Kick On Touch", method = Overpowered.PartyKickOnTouch, disableMethod =() => ViewSerialization.OverrideSerialization = null, toolTip = "Kicks party members you touch from the room."},

                new Module { name = "Kick All in Party", displayName = "Party Send All", method = Overpowered.KickAllInParty, isTogglable = false, toolTip = "Sends everyone in your party to a random room." },
                new Module { name = "Ban All in Party", displayName = "Party Ban All", method = Overpowered.BanAllInParty, isTogglable = false, toolTip = "Sends everyone in your party to a bannable code." },
                new Module { name = "Party Anti Ban", method = Overpowered.PartyAntiBan, isTogglable = false, toolTip = "Sends everyone in your party to a modded lobby, invalidating their reports." },

                new Module { name = "Auto Party Kick", method = Overpowered.AutoPartyKick, toolTip = "When you party, you will automatically send everyone in your party to a random room." },
                new Module { name = "Auto Party Ban", method = Overpowered.AutoPartyBan, toolTip = "When you party, you will automatically send everyone in your party to a bannable code." },

                new Module { name = "Break Audio Gun", method = Overpowered.BreakAudioGun, toolTip = "Attempts to break the audio of whoever your hand desires." },
                new Module { name = $"Break Audio All {Bracket("green", "T")}", method = Overpowered.BreakAudioAll, toolTip = "Attempts to break everyone's audio when holding trigger." },

                new Module { name = "Snowball Overload", aliases = new[] { "Effect Overload" }, enableMethod =() => Notifications.SendFormat("green", "SNOWBALL SPAM", "Enabled."), method = Overpowered.EffectOverload, disableMethod =() => { Overpowered.SnowballSpamOff(); Notifications.SendFormat("red", "SNOWBALL SPAM", "Disabled."); }, toolTip = "Rapidly spams snowballs around you for a chaotic, hard to moderate effect." },

                // Former Master Mods
                new Module { master = true, name = "Max Currency Self", method =() => Master.SetCurrencySelf(int.MaxValue), isTogglable = false, toolTip = "Gives you the maximum amount of currency in the ghost reactor (2 billion)."},
                new Module { master = true, name = "Max Currency Gun", method =() => Master.SetCurrencyGun(int.MaxValue), toolTip = "Gives whoever your hand desires the maximum amount of currency in the ghost reactor (2 billion)."},
                new Module { master = true, name = "Max Currency All", method =() => Master.SetCurrencyAll(int.MaxValue), isTogglable = false, toolTip = "Gives everyone in the room the maximum amount of currency in the ghost reactor (2 billion)."},
                new Module { master = true, name = "Add Currency Self", method =() => Master.AddCurrencySelf(100), isTogglable = false, toolTip = "Gives you 100 more currency in the ghost reactor."},
                new Module { master = true, name = "Add Currency Gun", method =() => Master.AddCurrencyGun(100), toolTip = "Gives whoever your hand desires 100 more currency in the ghost reactor."},
                new Module { master = true, name = "Add Currency All", method =() => Master.AddCurrencyAll(100), isTogglable = false, toolTip = "Gives everyone in the room 100 more currency in the ghost reactor."},
                new Module { master = true, name = "Remove Currency Self", method =() => Master.SetCurrencySelf(), isTogglable = false, toolTip = "Removes all currency in the ghost reactor from yourself."},
                new Module { master = true, name = "Remove Currency Gun", method =() => Master.SetCurrencyGun(), toolTip = "Removes all currency in the ghost reactor from whoever your hand desires."},
                new Module { master = true, name = "Remove Currency All", method =() => Master.SetCurrencyAll(), isTogglable = false, toolTip = "Removes all currency in the ghost reactor from everyone in the room."},
                new Module { master = true, name = "Start Shift", method = Master.StartShift, isTogglable = false, toolTip = "Starts a new ghost reactor shift."},
                new Module { master = true, name = "End Shift", method = Master.EndShift, isTogglable = false, toolTip = "Ends the current ghost reactor shift."},
                new Module { master = true, name = "Set Quota", method = Master.SetQuota, toolTip = "Meets the quota for you."},
                new Module { master = true, name = "Rise Lava", method =() => Master.ChangeLavaState(InfectionLavaController.RisingLavaState.Rising), isTogglable = false, toolTip = "Raises the lava in the forest lava map."},
                new Module { master = true, name = "Flood Lava", method =() => Master.ChangeLavaState(InfectionLavaController.RisingLavaState.Full), isTogglable = false, toolTip = "Makes the lava in the forest lava map at the top."},
                new Module { master = true, name = "Drain Lava", method =() => Master.ChangeLavaState(InfectionLavaController.RisingLavaState.Draining), isTogglable = false, toolTip = "Drains the lava in the forest lava map."},
                new Module { master = true, name = "Empty Lava", method =() => Master.ChangeLavaState(InfectionLavaController.RisingLavaState.Drained), isTogglable = false, toolTip = "Makes the lava in the forest lava map drained."},
                new Module { master = true, name = "Erupt Lava", method =() => Master.ChangeLavaState(InfectionLavaController.RisingLavaState.Erupting), isTogglable = false, toolTip = "Erupts the lava in the forest lava map."},
                new Module { master = true, name = "Kill Self", method =() => Master.SetStateSelf(1), isTogglable = false, toolTip = "Turns you into a ghost."},
                new Module { master = true, name = "Kill Gun", method =() => Master.SetStateGun(1), toolTip = "Turns whoever your hand desires into a ghost."},
                new Module { master = true, name = "Kill All", method =() => Master.SetStateAll(1), isTogglable = false, toolTip = "Turns everyone in the room into a ghost."},
                new Module { master = true, name = "Revive Self", method =() => Master.SetStateSelf(0), isTogglable = false, toolTip = "Revives you from death."},
                new Module { master = true, name = "Revive Gun", method =() => Master.SetStateGun(0), toolTip = "Revives whoever your hand desires from death."},
                new Module { master = true, name = "Revive All", method =() => Master.SetStateAll(0), isTogglable = false, toolTip = "Revives everyone in the room from death."},
                new Module { master = true, name = "Spaz Kill Self", method = Master.SpazKillSelf, toolTip = "Repeatedly kills and revives you."},
                new Module { master = true, name = "Spaz Kill Gun", method = Master.SpazKillGun, toolTip = "Repeatedly kills and revives whoever your hand desires."},
                new Module { master = true, name = "Spaz Kill All", method = Master.SpazKillAll, toolTip = "Repeatedly kills and revives everyone in the room."},
                new Module { master = true, name = "Beach Score Spaz", method = Master.BeachScoreSpaz, toolTip = "Makes the scoreboard in beach spaz out. Requires master client."},
                new Module { master = true, name = "Beach Win Orange", method =() => { for (int i = 0; i < 3; i++) Master.BeachScore(1); }, isTogglable = false, toolTip = "Makes the orange team in beach win. Requires master client."},
                new Module { master = true, name = "Beach Win Blue", method =() => { for (int i = 0; i < 3; i++) Master.BeachScore(0); }, isTogglable = false, toolTip = "Makes the blue team in beach win. Requires master client."},
                new Module { master = true, name = "Beach Reset Score", method =() => Master.BeachScore(2), isTogglable = false, toolTip = "Resets the scores in beach. Requires master client."},
                new Module { master = true, name = "Add 1 Fossils Collected", method =() => Master.SetFossils(0, "Add 1"), isTogglable = false, toolTip = "Adds 1 fossil to the fossil hunt deposit. Requires master client."},
                new Module { master = true, name = "Remove 1 Fossils Collected", method =() => Master.SetFossils(0, "Remove 1"), isTogglable = false, toolTip = "Removes 1 fossil from the fossil hunt deposit. Requires master client."},
                new Module { master = true, name = "Max Fossils Collected", method =() => Master.SetFossils(100), isTogglable = false, toolTip = "Sets the fossil hunt deposit to max fossils. Requires master client."},
                new Module { master = true, name = "Reset Fossils Collected", method =() => Master.SetFossils(0), isTogglable = false, toolTip = "Resets the fossil hunt deposit to 0 fossils. Requires master client."},
                new Module { master = true, name = "Spaz Fossils Collected", method = Master.FossilSpaz, toolTip = "Randomizes the fossil hunt deposit count constantly. Requires master client."},
                new Module { master = true, name = "Set Fossils Collected", method =() => Prompt("How many fossils would you like to set the deposit to?", true, ("Yes", () => Master.SetFossils(int.Parse(keyboardInput))), ("No", null)), isTogglable = false, toolTip = "Sets the fossil hunt deposit to your number of choice. Requires master client."},
                new Module { master = true, name = "Break Fossil Hunt", method = Master.BreakFossilHunt, isTogglable = false, toolTip = "Breaks the fossil hunt deposit for everyone. Requires master client."},
                new Module { master = true, name = "Start Ranked", method =() => Master.SetRankedThreshold(-67f), isTogglable = false, toolTip = "Starts the ranked match early. Requires master client."},
                new Module { master = true, name = "Break Ranked Countdown", method =() => Master.SetRankedThreshold(1e9f), isTogglable = false, toolTip = "Makes the ranked countdown a huge number that never goes down. Requires master client."},
                new Module { master = true, name = "Fix Ranked Countdown", method =() => Master.SetRankedThreshold(3f), isTogglable = false, toolTip = "Fixes the ranked countdown. Requires master client."},
                new Module { master = true, name = "Spaz Ranked Countdown", method = Master.SpazRankedCountdown, toolTip = "Makes the ranked countdown a bunch of random numbers. Requires master client."},
                new Module { master = true, name = "Change Ranked State", method =() => Master.SetRankedThreshold(0.001f), isTogglable = false, toolTip = "Changes the state of ranked. Requires master client."},
                new Module { master = true, name = "Destroy Player Gun", method = Master.DestroyPlayerGun, isTogglable = false, toolTip = "Any new players to the lobby wont see the person your hand desires."},
                new Module { master = true, name = "Destroy All Players", method = Master.DestroyAllPlayers, isTogglable = false, toolTip = "Any new players to the lobby will only see you."},
            },

            ["Soundboard"] = new[]
            {
                new Module { name = "Exit Soundboard", method = () => CurrentCategoryName = "Fun Mods", isTogglable = false, toolTip = "Returns you back to the fun mods.", legal = true}
            },

            ["Favorite Mods"] = new[]
            {
                new Module { name = "Exit Favorite Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},
            },

            ["Menu Presets"] = new[]
            {
                new Module { name = "Exit Menu Presets", method =() => CurrentCategoryName = "Menu Settings", isTogglable = false, toolTip = "Returns to the settings for the menu.", legal = true},
                
                new Module { name = "Copy Config", method = Presets.CopyConfig, isTogglable = false, toolTip = "Copies your mods and settings to your clipboard, so you can share them."},
                new Module { name = "Paste Config", method = Presets.PasteConfig, isTogglable = false, toolTip = "Loads the config in your clipboard."},

                new Module { name = "Legitimate Preset", method = Presets.LegitimatePreset, isTogglable = false, toolTip = "Enables a bunch of mods that make it impossible to mod check you."},
                new Module { name = "Performance Preset", method = Presets.PerformancePreset, isTogglable = false, toolTip = "Enables some mods that attempt to maximize your FPS as much as possible."},
                new Module { name = "Safety Preset", method = Presets.SafetyPreset, isTogglable = false, toolTip = "Enables some mods that attempt to keep you as safe as possible."},
                new Module { name = "Ghost Preset", method = Presets.GhostPreset, isTogglable = false, toolTip = "Enables a bunch of mods that are commonly used for ghost trolling."},

                new Module { name = "Save Custom Preset 1", method =() => Presets.SaveCustomPreset(1), isTogglable = false, toolTip = "Saves a custom preset."},
                new Module { name = "Load Custom Preset 1", method =() => Presets.LoadCustomPreset(1), isTogglable = false, toolTip = "Loads a custom preset."},

                new Module { name = "Save Custom Preset 2", method =() => Presets.SaveCustomPreset(2), isTogglable = false, toolTip = "Saves a custom preset."},
                new Module { name = "Load Custom Preset 2", method =() => Presets.LoadCustomPreset(2), isTogglable = false, toolTip = "Loads a custom preset."},

                new Module { name = "Save Custom Preset 3", method =() => Presets.SaveCustomPreset(3), isTogglable = false, toolTip = "Saves a custom preset."},
                new Module { name = "Load Custom Preset 3", method =() => Presets.LoadCustomPreset(3), isTogglable = false, toolTip = "Loads a custom preset."},

                new Module { name = "Save Custom Preset 4", method =() => Presets.SaveCustomPreset(4), isTogglable = false, toolTip = "Saves a custom preset."},
                new Module { name = "Load Custom Preset 4", method =() => Presets.LoadCustomPreset(4), isTogglable = false, toolTip = "Loads a custom preset."},

                new Module { name = "Save Custom Preset 5", method =() => Presets.SaveCustomPreset(5), isTogglable = false, toolTip = "Saves a custom preset."},
                new Module { name = "Load Custom Preset 5", method =() => Presets.LoadCustomPreset(5), isTogglable = false, toolTip = "Loads a custom preset."},

                new Module { name = "Save Custom Preset 6", method =() => Presets.SaveCustomPreset(6), isTogglable = false, toolTip = "Saves a custom preset."},
                new Module { name = "Load Custom Preset 6", method =() => Presets.LoadCustomPreset(6), isTogglable = false, toolTip = "Loads a custom preset."},

                new Module { name = "Save Custom Preset 7", method =() => Presets.SaveCustomPreset(7), isTogglable = false, toolTip = "Saves a custom preset."},
                new Module { name = "Load Custom Preset 7", method =() => Presets.LoadCustomPreset(7), isTogglable = false, toolTip = "Loads a custom preset."},

                new Module { name = "Save Custom Preset 8", method =() => Presets.SaveCustomPreset(8), isTogglable = false, toolTip = "Saves a custom preset."},
                new Module { name = "Load Custom Preset 8", method =() => Presets.LoadCustomPreset(8), isTogglable = false, toolTip = "Loads a custom preset."},

                new Module { name = "Save Custom Preset 9", method =() => Presets.SaveCustomPreset(9), isTogglable = false, toolTip = "Saves a custom preset."},
                new Module { name = "Load Custom Preset 9", method =() => Presets.LoadCustomPreset(9), isTogglable = false, toolTip = "Loads a custom preset."},

                new Module { name = "Save Custom Preset 10", method =() => Presets.SaveCustomPreset(10), isTogglable = false, toolTip = "Saves a custom preset."},
                new Module { name = "Load Custom Preset 10", method =() => Presets.LoadCustomPreset(10), isTogglable = false, toolTip = "Loads a custom preset."},

                new Module { name = "Quick Start Mods", method = Presets.SimplePreset, isTogglable = false, toolTip = "Enables some mods that attempt to improve your experience using the menu."},
            },

            ["Advantage Settings"] = new[]
            {
                new Module { name = "Exit Advantage Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings menu.", legal = true},

                new Module { name = "Disable Instant Tag", enableMethod =() => Tag.instantTag = false, disableMethod =() => Tag.instantTag = true, toolTip = "Makes the tag mods visibly teleport to the player instead of instantly tagging them."},
                new Module { name = "Obnoxious Tag", toolTip = "Makes the tag mods more obnoxious. Instead of hiding in the ground, you teleport around the player like crazy."},
                new Module { name = "Prettier Visualize", toolTip = "Makes the visualizers look prettier."},
                new Module { name = "Visualize Tag Aura", toolTip = "Visualizes the distance threshold for the tag aura."},
                new Module { name = "Visualize Tag Reach", toolTip = "Visualizes the distance threshold for the tag reach."},

                ButtonHelper.Create("ctaRange", () => Tag.TagAuraRangeNames, Tag.tagAuraIndex, Tag.ApplyTagAuraRange, "Changes the range of the tag aura mods.", overlapText: "Change Tag Aura Range"),
                ButtonHelper.Create("ctrRange", () => Tag.TagReachDistanceNames, Tag.tagRangeIndex, Tag.ApplyTagReachDistance, "Changes the range of the tag reach mods.", overlapText: "Change Tag Reach Distance"),
                ButtonHelper.Create("timeFreezeHand", () => Visual.TimeFreezeHandNames, Visual.timeFreezeHand, Visual.ApplyTimeFreezeHand, "Picks which hand's trigger freezes time.", overlapText: "Change Time Freeze Hand"),
                ButtonHelper.Create("zFightFace", () => Rig.ZFightFaceNames, Rig.zFightFace, Rig.ApplyZFightFace, "Picks which face of your rig z-fights the surface.", overlapText: "Change Z Fighting Face"),

                new Module { name = "Fake Lag Others", toolTip = "Makes fake lag affect other players' rigs. A see-through copy shows where they really are."},
                new Module { name = "Disable Fake Lag Self", toolTip = "Excludes yourself from fake lag." },
                ButtonHelper.CreateNumeric("Change Fake Lag Strength", 0, 20, Movement.fakeLagDelayIndex, Movement.ApplyFakeLagStrength, v => v.ToString(), "Changes the ping of the \"Fake Lag\" mod."),
                ButtonHelper.CreateNumeric("Change Tag Radius", 1, 60, Fun.TagRadiusIndex, Fun.SetTagRadius, v => (v / 10f).ToString("0.0") + "m", "Changes the radius of the \"Tag Radius\" mod.")
            },

            ["Visual Settings"] = new[]
            {
                new Module { name = "Exit Visual Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings menu.", legal = true},
                new Module { name = "Shader Settings", aliases = new[] { "Lighting Settings", "Gorilla Lighting Settings" }, method =() => CurrentCategoryName = "Shader Settings", isTogglable = false, toolTip = "Opens the settings for Shaders.", legal = true},
                new Module { name = "Realistic Texture Settings", method =() => CurrentCategoryName = "Realistic Texture Settings", isTogglable = false, toolTip = "Opens the settings for Realistic Textures.", legal = true},
                new Module { name = "Match Settings", aliases = new[] { "Scoreboard Settings", "Auto-Ref Settings" }, method =() => CurrentCategoryName = "Match Settings", isTogglable = false, toolTip = "Opens the controls and settings for Match Scoreboard and Auto-Ref.", legal = true},
                new Module { name = "Scrim Bracket Settings", aliases = new[] { "Tournament Settings" }, method =() => CurrentCategoryName = "Scrim Bracket Settings", isTogglable = false, toolTip = "Opens the controls for Scrim Brackets.", legal = true},
                new Module { name = "Entrance Card Settings", method =() => CurrentCategoryName = "Entrance Card Settings", isTogglable = false, toolTip = "Opens the settings for Entrance Card.", legal = true},
                ButtonHelper.CreateNumeric("Change Proximity Alert Range", 1, 10, 3, v => Visual.proximityAlertRange = v, v => v + "m", "Changes how close someone has to be for Proximity Alert."),

                ButtonHelper.CreateNumeric("Change Test Dummy Limit", 1, TestDummy.MostEver, 5, v => TestDummy.Limit = v, v => v.ToString(), "Changes how many test dummies can be there at once. The oldest one makes room.", legal: true),
                new Module { name = "Test Dummies Never Tag Back", enableMethod =() => TestDummy.TagsBack = false, disableMethod =() => TestDummy.TagsBack = true, toolTip = "Stops tagged test dummies from pretending to tag you when you touch them.", legal = true},
                ButtonHelper.CreateNumeric("Change Tag Streak Time", 3, 60, 12, v => HitMarks.StreakSeconds = v, v => v + "s", "Changes how soon the next tag has to come to count as in a row.", legal: true),
                new Module { name = "Disable Hit Crosses", enableMethod =() => HitMarks.Marks = false, disableMethod =() => HitMarks.Marks = true, toolTip = "Hides the marks and dummy damage of Hit Marks.", legal = true},
                new Module { name = "Disable Tag Streaks", enableMethod =() => HitMarks.Streaks = false, disableMethod =() => HitMarks.Streaks = true, toolTip = "Hides the text of Hit Marks for several tags in a row.", legal = true},
                new Module { name = "Disable Hit Mark Sounds", enableMethod =() => HitMarks.Sounds = false, disableMethod =() => HitMarks.Sounds = true, toolTip = "Turns off the sounds of Hit Marks.", legal = true},
                ButtonHelper.Create("Change Tag Cam Hand", () => new[] { "Left", "Right" }, 0, v => TagCam.RightHand = v == 1, "Changes which hand the screen of Tag Cam floats over.", legal: true),
                new Module { name = "Show Best Tag", aliases = new[] { "Best Tag Of The Round" }, enableMethod =() => TagCam.BestTag = true, disableMethod =() => TagCam.BestTag = false, toolTip = "Tag Cam also plays the best tag when everyone is tagged. Fast taggers and quick tags in a row win.", legal = true},

                new Module { name = "Global Scale", enableMethod =() => GlobalScale.Enabled = true, disableMethod =() => GlobalScale.Enabled = false, toolTip = "Scales visual mods up the further away they are, so they always stay the same size to you.", legal = true},
                ButtonHelper.Create("Change FPS Boost Power", () => Visual.FPSBoostPowers, Visual.FPSBoostPower, Visual.SetFPSBoostPower, "Changes how far FPS Boost goes. Low only changes things you can't see, apart from anti-aliasing. High hides tiny decorations. Extreme blurs everything and hides everyone's cosmetics. Potato also paints every object in one flat color and halves the resolution."),
                ButtonHelper.CreateNumeric("Change Performance Visual Step", 0, 10, Visual.PerformanceModeStepIndex, Visual.ApplyPerformanceModeVisualStep, v => (v / 10f).ToString(), "Changes the time between rendering visual mods.", legal: true),
                new Module { name = "Performance Visual", enableMethod =() => Visual.PerformanceVisuals = true, disableMethod =() => Visual.PerformanceVisuals = false, toolTip = "Makes visual mods render less often, to increase performange and decrease memory usage.", legal = true},
                ButtonHelper.CreateNumeric("Change Speed Line Amount", 1, 20, 12, v => Visual.SpeedLines.Amount = v * 10, v => (v * 10).ToString(), "Changes how many lines Speed Lines shows at most.", legal: true),
                ButtonHelper.CreateNumeric("Change Speed Line Start Speed", 2, 30, 7, v => Visual.SpeedLines.StartSpeed = v, v => v + " m/s", "Changes how fast you have to move before Speed Lines shows up.", legal: true),
                ButtonHelper.Create("Change Speed Line Color", () => Visual.SpeedLines.ColorNames, Visual.SpeedLines.ColorIndex, v => Visual.SpeedLines.ColorIndex = v, "Changes the color of Speed Lines.", legal: true),
                ButtonHelper.CreateNumeric("Change Speed Line Thickness", 5, 30, 10, v => Visual.SpeedLines.Thickness = v * 0.1f, v => (v / 10f).ToString("0.0") + "x", "Changes how thick Speed Lines are.", legal: true),
                ButtonHelper.CreateNumeric("Change Speed Line Length", 5, 30, 10, v => Visual.SpeedLines.Length = v * 0.1f, v => (v / 10f).ToString("0.0") + "x", "Changes how long Speed Lines are.", legal: true),
                ButtonHelper.CreateNumeric("Change Speed Line Opacity", 1, 10, 8, v => Visual.SpeedLines.Opacity = v * 0.1f, v => (v * 10) + "%", "Changes how solid Speed Lines are.", legal: true),
                new Module { name = "Speed Line Wind", aliases = new[] { "Speed Line Sound", "Wind Sound" }, enableMethod =() => Visual.SpeedLines.Wind = true, disableMethod =() => { Visual.SpeedLines.Wind = false; Visual.SpeedLines.StopWind(); }, toolTip = "Plays a soft wind sound while Speed Lines are showing.", legal = true},

                ButtonHelper.CreateNumeric("Change Breadcrumb Length", 1, 30, 10, Visual.ApplyBreadcrumbLength, v => v + "s", "Changes how many seconds breadcrumb trails last. 10s is the default.", legal: true),
                new Module { name = "Follow Menu Theme", toolTip = "Makes visual mods match the theme of the menu, rather than the color of the player.", legal = true},
                new Module { name = "Follow Player Colors", toolTip = "Makes the infection tracers appear their normal color instead of orange for tagged players.", legal = true},
                ButtonHelper.CreateNumeric("GOOMPS Radius", 1, 40, 13, Visual.SetGOOMPSRadius, v => (v / 20f).ToString("0.00") + "m", "Changes how close a player has to get before GOOMPS hides them."),
                new Module { name = "GOOMPS Hide Noise", toolTip = "Plays a sound when GOOMPS hides someone."},
                new Module { name = "GOOMPS Mute Intruders", toolTip = "Mutes players while GOOMPS is hiding them."},
                ButtonHelper.CreateNumeric("Change Visual Transparency", 1, 10, 10, Visual.ApplyVisualTransparency, v => (v * 10) + "%", "Changes how opaque visual mods are. 100% is fully solid.", legal: true),
                ButtonHelper.CreateNumeric("Change Nametag Scale", 1, 40, 10, Visual.ApplyNameTagScale, v => (v / 10f).ToString("0.0") + "x", "Changes how big name tags are. 1.0x is the default.", legal: true),
                ButtonHelper.CreateNumeric("Change Indicator Scale", 1, 40, 10, Visual.ApplyIndicatorScale, v => (v / 10f).ToString("0.0") + "x", "Changes how big the icons above players are, and how far apart they sit. 1.0x is the default.", legal: true),
                new Module { name = "Nametag Chams", enableMethod =() => Visual.nameTagChams = true, disableMethod =() => Visual.nameTagChams = false, toolTip = "Make name tags show through objects."},
                new Module { name = "Anchor Name Tags", enableMethod =() => Visual.anchorNameTag = true, disableMethod =() => Visual.anchorNameTag = false, toolTip = "Anchors nametags to the player's rig instead of the head.", legal = true},
                new Module { name = "Show Self Nametag", enableMethod =() => Visual.selfNameTag = true, disableMethod =() => Visual.selfNameTag = false, toolTip = "Makes all the name tag mods render for you as well.", legal = true},
                new Module { name = "Hidden on Camera", displayName = "Streamer Mode Visual", toolTip = "Makes visual mods only render on VR."},
                new Module { name = "Hidden Labels", displayName = "Streamer Mode Labels", toolTip = "Makes label mods only render on VR."},
                ButtonHelper.CreateNumeric("Change Star of David Thickness", 1, 40, 10, v => Visual.StarOfDavidESP.Thickness = Mathf.Clamp(v, 1, 40) / 10f, v => (v / 10f).ToString("0.0") + "x", "Changes the thickness of Star of David ESP. 1.0x is the default.", legal: true),
                ButtonHelper.CreateNumeric("Change Player Outline Thickness", 1, 40, 10, v => Visual.PlayerOutlines.Thickness = Mathf.Clamp(v, 1, 40) / 10f, v => (v / 10f).ToString("0.0") + "x", "Changes the thickness of player outlines. 1.0x is the default.", legal: true),
                ButtonHelper.CreateNumeric("Change Tracer Thickness", 1, 40, 10, Visual.ApplyTracerThickness, v => (v / 10f).ToString("0.0") + "x", "Changes how thick tracers and other line visuals are. 1.0x is the default.", legal: true),
                new Module { name = "Use Player Stats Ping", enableMethod =() => Players.usePlayerStatsPing = true, disableMethod =() => Players.usePlayerStatsPing = false, toolTip = "Shows each player's reported ping instead of the ping calculated from their serialization time.", legal = true},
                new Module { name = "Smooth Lines", enableMethod =() => smoothLines = true, disableMethod =() => smoothLines = false, toolTip = "Makes every line generated by the menu have smooth ends.", legal = true},
                ButtonHelper.Create("Change Minimap Side", () => new[] { "Right", "Left" }, 0, i => Important.minimapOnLeft = i == 1, "Changes which top corner of the screen the minimap is in."),

                new Module { name = "Twitch Chat Channel", method = StreamChat.AskTwitch, isTogglable = false, toolTip = "Sets the Twitch channel that Stream Chat reads.", legal = true},
                new Module { name = "YouTube Chat Channel", method = StreamChat.AskYouTube, isTogglable = false, toolTip = "Sets the YouTube channel or live video link that Stream Chat reads.", legal = true},
                ButtonHelper.Create("Change Stream Chat Place", () => HeadsetPanel.PlaceNames, StreamChat.Place, v => StreamChat.Place = v, "Changes where the stream chat panel is. In the world you can grab it with <color=green>grip</color>.", legal: true),
                ButtonHelper.CreateNumeric("Change Stream Chat Size", 5, 30, 10, v => StreamChat.Size = v * 0.1f, v => (v * 10) + "%", "Changes how big the stream chat panel is.", legal: true),
                ButtonHelper.CreateNumeric("Change Stream Chat Text Size", 4, 16, 8, v => { StreamChat.TextSize = v * 4f; StreamChat.Redraw(); }, v => (v * 4).ToString(), "Changes how big the text of the stream chat is.", legal: true),
                ButtonHelper.CreateNumeric("Change Stream Chat Opacity", 0, 20, 12, v => StreamChat.Opacity = v * 0.05f, v => (v * 5) + "%", "Changes how solid the background of the stream chat is.", legal: true),
                new Module { name = "Stream Chat On Desktop", enableMethod =() => StreamChat.OnDesktop = true, disableMethod =() => StreamChat.OnDesktop = false, toolTip = "Shows the stream chat panel on your computer screen and in recordings too.", legal = true},

                ButtonHelper.Create("Change Teleprompter Script", Teleprompter.ScriptNames, 0, Teleprompter.SetScript, "Changes which script the teleprompter shows.", legal: true),
                ButtonHelper.CreateNumeric("Change Teleprompter Speed", 1, 20, Teleprompter.Speed, v => Teleprompter.Speed = v, v => v.ToString(), "Changes how fast the teleprompter scrolls.", legal: true),
                ButtonHelper.CreateNumeric("Change Teleprompter Text Size", 6, 24, 12, v => Teleprompter.TextSize = v * 4f, v => (v * 4).ToString(), "Changes how big the text of the teleprompter is.", legal: true),
                ButtonHelper.Create("Change Teleprompter Joystick", () => new[] { "Off", "Left", "Right" }, Teleprompter.Joystick, v => Teleprompter.Joystick = v, "Changes which joystick controls the teleprompter. Click it to start or pause, push it up or down to step, and left or right to change the speed.", legal: true),
                ButtonHelper.Create("Change Teleprompter Place", () => HeadsetPanel.PlaceNames, Teleprompter.Place, v => Teleprompter.Place = v, "Changes where the teleprompter is. In the world you can grab it with <color=green>grip</color>.", legal: true),
                ButtonHelper.CreateNumeric("Change Teleprompter Size", 5, 30, 10, v => Teleprompter.Size = v * 0.1f, v => (v * 10) + "%", "Changes how big the teleprompter is.", legal: true),
                ButtonHelper.CreateNumeric("Change Teleprompter Opacity", 0, 20, 10, v => Teleprompter.Opacity = v * 0.05f, v => (v * 5) + "%", "Changes how solid the background of the teleprompter is.", legal: true),

                ButtonHelper.CreateNumeric("Change Mirror Size", 5, 40, 10, v => PlaceableMirror.ApplySize(v * 10), v => (v * 10) + "%", "Changes how big placeable mirrors are.", legal: true),
                ButtonHelper.Create("Change Mirror Resolution", () => System.Array.ConvertAll(PlaceableMirror.Resolutions, v => v.ToString()), 3, v => PlaceableMirror.Resolution = PlaceableMirror.Resolutions[v], "Changes how sharp placeable mirrors are. Higher costs more performance.", legal: true),
                ButtonHelper.Create("Change Mirror Frame Rate", () => System.Array.ConvertAll(PlaceableMirror.Rates, v => v == 0 ? "Every Frame" : v.ToString()), 2, v => PlaceableMirror.Rate = PlaceableMirror.Rates[v], "Changes how often placeable mirrors update. Higher costs more performance.", legal: true),
                new Module { name = "Disable Mirrors On Desktop", aliases = new[] { "Mirrors On Desktop" }, enableMethod =() => PlaceableMirror.OnDesktop = false, disableMethod =() => PlaceableMirror.OnDesktop = true, toolTip = "Stops giving your computer screen its own view of placeable mirrors. Saves performance, but the reflection looks wrong there.", legal = true},

                ButtonHelper.CreateNumeric("Change Vignette Strength", 1, 10, ComfortVignette.Strength, v => ComfortVignette.Strength = v, v => v * 10 + "%", "Changes how far Comfort Vignette closes and how dark it gets.", legal: true),
                ButtonHelper.Create("Change Vignette Trigger", () => ComfortVignette.TriggerNames, ComfortVignette.Trigger, v => ComfortVignette.Trigger = v, "Changes what makes Comfort Vignette close.", legal: true),
                ButtonHelper.CreateNumeric("Change Vignette Start Speed", 1, 20, ComfortVignette.StartSpeed, v => ComfortVignette.StartSpeed = v, v => v + " m/s", "Changes how fast you have to move or fall before Comfort Vignette closes.", legal: true),
                ButtonHelper.Create("Change Steady Frame Look", () => SteadyFrame.LookNames, 0, SteadyFrame.SetLook, "Changes what stays still around you.", legal: true),
                ButtonHelper.CreateNumeric("Change Steady Frame Opacity", 1, 20, 4, v => SteadyFrame.Opacity = v * 0.05f, v => v * 5 + "%", "Changes how solid Steady Frame is.", legal: true),
                new Module { name = "Always Show Steady Frame", enableMethod =() => SteadyFrame.Always = true, disableMethod =() => SteadyFrame.Always = false, toolTip = "Keeps Steady Frame visible when you are not moving too.", legal = true},
                ButtonHelper.CreateNumeric("Change Room Edge Distance", 1, 8, 3, v => RoomEdge.Distance = v * 0.1f, v => v * 10 + " cm", "Changes how close to the edge of your room a hand has to be before it buzzes.", legal: true),
                new Module { name = "Disable Room Edge Buzz", enableMethod =() => RoomEdge.Buzz = false, disableMethod =() => RoomEdge.Buzz = true, toolTip = "Stops Real Room Edge from buzzing your hands.", legal = true},
                ButtonHelper.CreateNumeric("Change Session Play Time", 0, 24, 6, v => SessionCoach.PlayTime = v * 10, v => v == 0 ? "Off" : v * 10 + " min", "Changes how long you want to play before Session Coach tells you to stop.", legal: true),
                ButtonHelper.CreateNumeric("Change Rest Reminder", 0, 24, 6, v => SessionCoach.Rest = v * 5, v => v == 0 ? "Off" : v * 5 + " min", "Changes how often Session Coach tells you to rest.", legal: true),
                ButtonHelper.CreateNumeric("Change Drink Reminder", 0, 24, 4, v => SessionCoach.Drink = v * 5, v => v == 0 ? "Off" : v * 5 + " min", "Changes how often Session Coach tells you to drink.", legal: true),
                ButtonHelper.CreateNumeric("Change Stretch Reminder", 0, 24, 5, v => SessionCoach.Stretch = v * 5, v => v == 0 ? "Off" : v * 5 + " min", "Changes how often Session Coach tells you to stretch.", legal: true),
                new Module { name = "Disable Session Coach Overlay", enableMethod =() => SessionCoach.ShowOverlay = false, disableMethod =() => SessionCoach.ShowOverlay = true, toolTip = "Hides the numbers of Session Coach. The reminders stay.", legal = true},
                ButtonHelper.Create("Change Rear Mirror Place", () => RearMirror.PlaceNames, 0, v => RearMirror.Place = v, "Changes where Rear View Mirror is. On PC it is always above your view."),
                ButtonHelper.CreateNumeric("Change Rear Mirror Size", 5, 20, 10, v => RearMirror.Size = v * 0.1f, v => v * 10 + "%", "Changes how big Rear View Mirror is."),

                ButtonHelper.Create("Change Handprint Fade Time", () => new[] { "10 Seconds", "30 Seconds", "1 Minute", "3 Minutes", "10 Minutes", "Never" }, 2, v => SnowPrints.FadeTime = SnowPrints.FadeTimes[v], "Changes how long handprints stay in the snow. Falling snow always fills them.", legal: true),
                ButtonHelper.Create("Change Handprint Amount", () => System.Array.ConvertAll(SnowPrints.Amounts, v => v.ToString()), 2, v => SnowPrints.SetAmount(SnowPrints.Amounts[v]), "Changes how many handprints there can be. The oldest one goes first.", legal: true),
                ButtonHelper.Create("Change Controller Model", () => NetworkedControllerData.Names, 0, v => NetworkedControllers.Override = v, "Picks which controllers Show Controllers and Networked Controllers show. Automatic asks your headset, but many headsets give the wrong answer.", legal: true),
                new Module { name = "Disable Handprints From Other Players", aliases = new[] { "Handprints From Other Players" }, enableMethod =() => SnowPrints.OtherPlayers = false, disableMethod =() => SnowPrints.OtherPlayers = true, toolTip = "Hides the handprints of other players, so you only see yours.", legal = true},

                ButtonHelper.CreateNumeric("Change Low Battery Level", 1, 10, 4, v => HeadsetBattery.LowLevel = v * 5, v => (v * 5) + "%", "Changes how low a battery has to be before Low Battery Notification tells you.", legal: true),
                ButtonHelper.CreateNumeric("Change Minimap Size", 4, 24, 8, v => Important.minimapSize = v * 25f, v => (v * 25) + "px", "Changes how big the minimap is. 200px is the default."),
                ButtonHelper.CreateNumeric("Change Minimap Range", 2, 50, 10, v => Important.minimapRange = v, v => v + "m", "Changes how far around you the minimap shows. 10m is the default. Perspective Minimap uses the height instead."),
                ButtonHelper.CreateNumeric("Change Minimap Height", 1, 50, 10, v => Important.minimapHeight = v, v => v + "m", "Changes how high above you the minimap looks from. Lower it if roofs or trees are in the way. 10m is the default."),
                new Module { name = "Perspective Minimap", enableMethod =() => Important.minimapPerspective = true, disableMethod =() => Important.minimapPerspective = false, toolTip = "Makes the minimap look like a normal camera, instead of a flat map."},
                new Module { name = "Show Cosmetics", displayName = "Show Cosmetics on Chams", toolTip = "If enabled, the cosmetics will also show through walls."}
            },

            ["Realistic Texture Settings"] = new[]
            {
                new Module { name = "Exit Realistic Texture Settings", method =() => CurrentCategoryName = "Visual Settings", isTogglable = false, toolTip = "Returns you back to the visual settings.", legal = true},

                ButtonHelper.Create("Change Realistic Texture Quality", () => RealisticTextures.QualityNames, RealisticTextures.Quality, v => RealisticTextures.Set(() => RealisticTextures.Quality = v), "Changes how sharp the realistic textures are. Low is 512, Medium 1024 and High 2048 pixels. Higher uses more graphics memory and takes longer to load in.", legal: true),
                ButtonHelper.CreateNumeric("Change Realistic Texture Bumps", 0, 20, 10, v => RealisticTextures.Set(() => RealisticTextures.Bumps = v * 0.1f), v => v == 0 ? "Off" : (v * 10) + "%", "Changes how deep the bumps look.", legal: true),
                ButtonHelper.CreateNumeric("Change Realistic Texture Shine", 0, 15, 10, v => RealisticTextures.Set(() => RealisticTextures.Shine = v * 0.1f), v => v == 0 ? "Off" : (v * 10) + "%", "Changes how shiny metal, ice, wet and polished surfaces are.", legal: true),
                ButtonHelper.CreateNumeric("Change Realistic Texture Occlusion", 0, 10, 10, v => RealisticTextures.Set(() => RealisticTextures.Occlusion = v * 0.1f), v => v == 0 ? "Off" : (v * 10) + "%", "Changes how dark cracks and gaps get.", legal: true),
                new Module { name = "Disable Realistic Texture Reflections", aliases = new[] { "Realistic Texture Reflections" }, enableMethod =() => RealisticTextures.Set(() => RealisticTextures.LiveReflections = false), disableMethod =() => RealisticTextures.Set(() => RealisticTextures.LiveReflections = true), toolTip = "Stops shiny textures from reflecting the map around you. Saves performance.", legal = true},
                new Module { name = "Disable Realistic Texture Hex Tiling", aliases = new[] { "Realistic Texture Hex Tiling" }, enableMethod =() => RealisticTextures.Set(() => RealisticTextures.HexTiling = false), disableMethod =() => RealisticTextures.Set(() => RealisticTextures.HexTiling = true), toolTip = "Stops shuffling repeating textures like rock, snow, sand and grass, so you can see them repeat.", legal = true}
            },

            ["Haptic Suit Settings"] = new[]
            {
                new Module { name = "Exit Haptic Suit Settings", method =() => CurrentCategoryName = "Fun Settings", isTogglable = false, toolTip = "Returns you back to the fun settings menu.", legal = true},

                new Module { name = "Show Haptic Suit Status", aliases = new[] { "bHaptics Status" }, method = HapticSuit.ShowStatus, isTogglable = false, toolTip = "Tells you if the bHaptics Player is connected and what gear is turned on.", legal = true},

                ButtonHelper.CreateNumeric("Change Haptic Suit Strength", 1, 20, 10, v => HapticSuit.Body.strength = v / 10f, v => (v * 10) + "%", "Changes how strong everything is on Haptic Suit.", legal: true),
                ButtonHelper.CreateNumeric("Change Haptic Suit Vest Strength", 0, 20, 10, v => HapticSuit.Body.partStrength[0] = v / 10f, v => v == 0 ? "Off" : (v * 10) + "%", "Changes how strong your vest is.", legal: true),
                ButtonHelper.CreateNumeric("Change Haptic Suit Arm Strength", 0, 20, 10, v => HapticSuit.Body.partStrength[1] = v / 10f, v => v == 0 ? "Off" : (v * 10) + "%", "Changes how strong your arm sleeves are.", legal: true),
                ButtonHelper.CreateNumeric("Change Haptic Suit Hand Strength", 0, 20, 10, v => HapticSuit.Body.partStrength[2] = v / 10f, v => v == 0 ? "Off" : (v * 10) + "%", "Changes how strong your gloves and hand straps are.", legal: true),
                ButtonHelper.CreateNumeric("Change Haptic Suit Head Strength", 0, 20, 10, v => HapticSuit.Body.partStrength[3] = v / 10f, v => v == 0 ? "Off" : (v * 10) + "%", "Changes how strong your head strap is.", legal: true),
                ButtonHelper.CreateNumeric("Change Haptic Suit Foot Strength", 0, 20, 10, v => HapticSuit.Body.partStrength[4] = v / 10f, v => v == 0 ? "Off" : (v * 10) + "%", "Changes how strong your foot straps are.", legal: true),

                new Module { name = "Test Haptic Suit Vest", method = HapticSuit.TestVest, isTogglable = false, toolTip = "Runs once around your chest, starting at the front and going right.", legal = true},
                new Module { name = "Test Haptic Suit Arms", method = HapticSuit.TestArms, isTogglable = false, toolTip = "Shakes your left arm, then your right arm.", legal = true},
                new Module { name = "Test Haptic Suit Hands", method = HapticSuit.TestHands, isTogglable = false, toolTip = "Shakes your left hand, then your right hand.", legal = true},
                new Module { name = "Test Haptic Suit Head", method = HapticSuit.TestHead, isTogglable = false, toolTip = "Shakes your head strap twice.", legal = true},
                new Module { name = "Test Haptic Suit Feet", method = HapticSuit.TestFeet, isTogglable = false, toolTip = "Shakes your left foot, then your right foot.", legal = true},

                new Module { name = "Disable Haptic Suit Running", enableMethod =() => HapticSuit.noSurfaces = true, disableMethod =() => HapticSuit.noSurfaces = false, toolTip = "Stops Haptic Suit from playing running, climbing and ziplines.", legal = true},
                new Module { name = "Disable Haptic Suit Touches", enableMethod =() => HapticSuit.noTouches = true, disableMethod =() => HapticSuit.noTouches = false, toolTip = "Stops Haptic Suit from playing touches, high fives and fist bumps.", legal = true},
                new Module { name = "Disable Haptic Suit Falling", enableMethod =() => HapticSuit.noMotion = true, disableMethod =() => HapticSuit.noMotion = false, toolTip = "Stops Haptic Suit from playing wind, landing and being launched.", legal = true},
                new Module { name = "Disable Haptic Suit Tagging", enableMethod =() => HapticSuit.noTagging = true, disableMethod =() => HapticSuit.noTagging = false, toolTip = "Stops Haptic Suit from playing being tagged, frozen and slowed.", legal = true},
                new Module { name = "Disable Haptic Suit Heartbeat", enableMethod =() => HapticSuit.noHeartbeat = true, disableMethod =() => HapticSuit.noHeartbeat = false, toolTip = "Stops the heartbeat on Haptic Suit when someone who can tag you is close.", legal = true},
                new Module { name = "Disable Haptic Suit Water", enableMethod =() => HapticSuit.noWater = true, disableMethod =() => HapticSuit.noWater = false, toolTip = "Stops Haptic Suit from playing water.", legal = true},
                new Module { name = "Disable Haptic Suit Hits", enableMethod =() => HapticSuit.noHits = true, disableMethod =() => HapticSuit.noHits = false, toolTip = "Stops Haptic Suit from playing explosions, hits and the weapons of this menu.", legal = true},
            },

            ["Flag Settings"] = new[]
            {
                new Module { name = "Exit Flag Settings", method =() => CurrentCategoryName = "Fun Settings", isTogglable = false, toolTip = "Returns you back to the fun settings menu.", legal = true},

                ButtonHelper.CreateNumeric("Change Flag Size", 2, 30, 10, v => FlagMod.Size = v * 0.1f, v => (v * 10) + "%", "Changes how big the flags you carry are, and the ones you take out next.", legal: true),
                ButtonHelper.CreateNumeric("Change Flag Pole Length", 6, 30, 10, v => FlagMod.Length = v * 0.1f, v => (v * 10) + "%", "Changes how long the pole of a flag is.", legal: true),
                ButtonHelper.CreateNumeric("Change Flag Wind", 0, 20, 6, v => FlagMod.WindStrength = v * 0.5f, v => v == 0 ? "Off" : v.ToString(), "Changes how hard the wind blows on flags. They still move when you do. Only you see this.", legal: true),
                ButtonHelper.CreateNumeric("Change Flag Limit", 1, FlagRecord.MostFlags, 12, v => FlagMod.Most = v, v => v.ToString(), "Changes how many of your flags can be out at once. The oldest one goes first.", legal: true),
                new Module { name = "Climbable Flags", aliases = new[] { "Climb Flags" }, enableMethod =() => FlagMod.Climbable = true, disableMethod =() => FlagMod.Climbable = false, toolTip = "Lets you climb planted flags with <color=green>grip</color>. Hold <color=green>trigger</color> first to pull one out instead."},
                new Module { name = "Open Flag Folder", aliases = new[] { "Custom Flags" }, method = FlagMod.OpenFolder, isTogglable = false, toolTip = "Opens the folder for your own flags. Put a PNG or JPG in it. Others see a plain flag in its main color.", legal = true},
                new Module { name = "Friends Only Flags", enableMethod =() => FlagNet.FriendsOnly = true, disableMethod =() => FlagNet.FriendsOnly = false, toolTip = "Only shows your flags to your friends, and only shows you theirs. Without this, everyone in the room with Flags on sees them.", legal = true}
            },
            ["Shirt Settings"] = new[]
            {
                new Module { name = "Exit Shirt Settings", method =() => CurrentCategoryName = "Identity & Cosmetic Settings", isTogglable = false, toolTip = "Returns you back to the identity and cosmetic settings.", legal = true},

                ButtonHelper.CreateNumeric("Change Shirt Name Tag Offset", 0, ShirtWearer.MostTagOffset, 0, v => CustomShirts.TagOffset = v, v => v.ToString(), "Moves your name tag away from your chest while you wear a shirt, for when it sits inside of it.", legal: true),
                new Module { name = "Shirt Sounds", enableMethod =() => Shirt.Sounds = true, disableMethod =() => Shirt.Sounds = false, toolTip = "Plays the sounds that are in some shirts, yours and other people's.", legal = true},
                new Module { name = "Hide Shirts On Others", enableMethod =() => ShirtNet.HideOthers = true, disableMethod =() => ShirtNet.HideOthers = false, toolTip = "Stops showing the shirts of other people.", legal = true},
                new Module { name = "Friends Only Shirts", enableMethod =() => ShirtNet.FriendsOnly = true, disableMethod =() => ShirtNet.FriendsOnly = false, toolTip = "Only shows your shirts to your friends, and only shows you theirs.", legal = true},
                new Module { name = "Disable GorillaShirts Sharing", enableMethod =() => ShirtNet.NoMod = true, disableMethod =() => ShirtNet.NoMod = false, toolTip = "Only shares shirts with people who have this menu, and not with people who have the GorillaShirts mod.", legal = true},
                new Module { name = "Disable Shirt Networking", enableMethod =() => ShirtNet.Off = true, disableMethod =() => ShirtNet.Off = false, toolTip = "Hides your shirts from everyone and stops showing you theirs.", legal = true}
            },

            [CustomShirts.Wardrobe] = CustomShirts.Start(),

            ["Phone Settings"] = new[]
            {
                new Module { name = "Exit Phone Settings", method =() => CurrentCategoryName = "Fun Settings", isTogglable = false, toolTip = "Returns you back to the fun settings menu.", legal = true},

                ButtonHelper.CreateNumeric("Change Phone Scale", PhoneLook.Smallest, PhoneLook.Biggest, 10, v => PhoneLook.Scale = v, v => (v * 10) + "%", "Changes how big your phone is.", legal: true),
                ButtonHelper.Create("Change Phone Color", () => PhoneLook.CaseNames, 0, v => PhoneLook.Case = v, "Changes the color of the case of your phone.", legal: true),
                ButtonHelper.Create("Change Phone Wallpaper", () => PhoneLook.WallpaperNames, 0, v => PhoneLook.Wallpaper = v, "Changes the background of your phone. Newest Photo uses the last photo you took with it.", legal: true),
                ButtonHelper.CreateNumeric("Change Phone Brightness", 2, 10, 10, v => PhoneLook.Brightness = v / 10f, v => (v * 10) + "%", "Changes how bright the screen of your phone is.", legal: true),
                ButtonHelper.CreateNumeric("Change Phone Volume", 0, 10, 10, v => PhoneLook.Volume = v / 10f, v => v == 0 ? "Off" : (v * 10) + "%", "Changes how loud your phone is. Change Toy Volume counts too.", legal: true),
                ButtonHelper.Create("Change Phone Ringtone", () => PhoneLook.RingtoneNames, 0, v => PhoneLook.Ringtone = v, "Changes what your phone plays for calls, the timer and the alarm.", legal: true),
                ButtonHelper.Create("Change Phone Spot", () => PhoneLook.SpotNames, 0, v => PhoneLook.Spot = v, "Changes where your phone comes back to. On your hip it hangs on a clip: grab it with <color=green>grip</color> and let go near the clip to put it back.", legal: true, aliases: new[] { "Phone Mount", "Phone Holster", "Waist", "Belt" }),
                new Module { name = "Disable Phone Vibration", enableMethod =() => PhoneLook.Vibrate = false, disableMethod =() => PhoneLook.Vibrate = true, toolTip = "Stops your phone from vibrating your controllers.", legal = true},

                new Module { name = "Friends Only Phone", enableMethod =() => PhoneNet.FriendsOnly = true, disableMethod =() => PhoneNet.FriendsOnly = false, toolTip = "Only shows your phone to your friends, and only lets them text, call and play with you.", legal = true},
                new Module { name = "Disable Phone Networking", enableMethod =() => PhoneNet.Disabled = true, disableMethod =() => PhoneNet.Disabled = false, toolTip = "Hides your phone from everyone and turns off texts, calls, photos and games with other people.", legal = true}
            },

            ["Challenge Settings"] = new[]
            {
                new Module { name = "Exit Challenge Settings", method =() => CurrentCategoryName = "Fun Settings", isTogglable = false, toolTip = "Returns you back to the fun settings menu."},

                ButtonHelper.Create("Change Challenge Style", () => ChallengeMode.StyleNames, 0, ChallengeMode.SetStyle, "Changes what Challenge Mode does every time."),
                ButtonHelper.Create("Change Challenge Trigger", () => ChallengeMode.TriggerNames, 0, ChallengeMode.SetTrigger, "Changes when Challenge Mode goes one step further. Death needs Fortnite Health."),

                ButtonHelper.Create("Change Chat Control Mode", () => ChatControl.ModeNames, 0, ChatControl.SetMode, "Votes lets all viewers choose together. Command runs the first !effect a viewer types."),
                ButtonHelper.CreateNumeric("Change Chat Vote Choices", 3, 4, 4, v => ChatControl.Choices = v, v => v.ToString(), "Changes how many effects viewers can vote on."),
                ButtonHelper.CreateNumeric("Change Chat Vote Time", 2, 12, 6, v => ChatControl.VoteTime = v * 5f, v => v * 5 + "s", "Changes how long viewers can vote."),
                ButtonHelper.CreateNumeric("Change Chat Effect Time", 1, 20, 3, v => ChatControl.EffectTime = v * 15f, v => v * 15 + "s", "Changes how long an effect from chat stays on."),
                ButtonHelper.CreateNumeric("Change Chat Cooldown", 1, 24, 4, v => ChatControl.PauseTime = v * 5f, v => v * 5 + "s", "Changes the time between two votes or commands."),

                ButtonHelper.Create("Change Effect Board Place", () => HeadsetPanel.PlaceNames, EffectBoard.Place, v => EffectBoard.Place = v, "Changes where the effect board is in your headset. In the world you can grab it with <color=green>grip</color>."),
                ButtonHelper.CreateNumeric("Change Effect Board Size", 4, 20, 8, v => EffectBoard.Size = v * 0.1f, v => v * 10 + "%", "Changes how big the effect board is in your headset."),
                ButtonHelper.Create("Change Effect Board Corner", () => EffectBoard.CornerNames, EffectBoard.Corner, v => EffectBoard.Corner = v, "Changes where the effect board is on your computer screen and in recordings."),
            }.Concat(ChallengeEffects.Switches()).ToArray(),
            ["Anime Pet Settings"] = new[]
            {
                new Module { name = "Exit Anime Pet Settings", method =() => CurrentCategoryName = "Fun Settings", isTogglable = false, toolTip = "Returns you back to the fun settings menu.", legal = true},

                ButtonHelper.Create("Change Anime Pet", () => Anime.PetNames, 0, Anime.ChangePet, "Changes which pet follows you.", legal: true),
                ButtonHelper.CreateNumeric("Change Pet Scale", 1, 50, 10, v => Anime.PetScale = v * 0.1f, v => (v * 10) + "%", "Changes how big your pet is. Other people with the menu see it too.", legal: true),
                ButtonHelper.CreateNumeric("Change Pet Speed", 1, 30, 10, v => Anime.PetSpeed = v * 0.1f, v => (v * 10) + "%", "Changes how fast your pet walks and runs.", legal: true),
                ButtonHelper.CreateNumeric("Change Pet Distance", 5, 50, 10, v => Anime.PetDistance = v * 0.1f, v => (v * 10) + "%", "Changes how far away from you your pet stays, and how far it wanders.", legal: true),
                ButtonHelper.Create("Change Pet Behavior", () => Anime.PetHabits, 0, v => Anime.PetHabit = v, "Follow stays next to you, Wander walks around you, and Stay waits where you put it.", legal: true),
                ButtonHelper.Create("Change Pet Spot", () => PetPerch.Spots, 0, Anime.ChangePetSpot, "Puts your pet on your shoulder or your head. You can also carry it there and let go. Grab it to take it off.", legal: true),
                ButtonHelper.Create("Change Pet Color", () => Anime.PetColors.Select(color => color.name).ToArray(), 0, v => Anime.PetColor = v, "Tints your pet. Menu Theme uses the color of your menu. Other people with the menu see it too.", legal: true),
                ButtonHelper.CreateNumeric("Change Pet Volume", 0, 20, 10, v => AnimeFx.PetVolume = v * 0.1f, v => v == 0 ? "Off" : (v * 10) + "%", "Changes how loud every sound of pets is, with their voices, purring and landing.", legal: true),
                ButtonHelper.CreateNumeric("Change Pet Purr Volume", 0, 20, 10, v => AnimeFx.PurrVolume = v * 0.1f, v => v == 0 ? "Off" : (v * 10) + "%", "Changes how loud pets purr. That is Luna, Jiji, Kirara and Chomusuke, or more of them with Disable Pet Voices.", legal: true),
                new Module { name = "No Pet Naps", enableMethod =() => Anime.PetNaps = false, disableMethod =() => Anime.PetNaps = true, toolTip = "Stops your pet from falling asleep when you stand still.", legal = true},
                new Module { name = "Disable Pet Sharing", enableMethod =() => AnimeNet.Sharing = false, disableMethod =() => AnimeNet.Sharing = true, toolTip = "Stops other people from petting your pet and picking it up. They still see it. Rub the pet of someone else to pet it, and pick it up like your own.", legal = true},
                new Module { name = "Disable Pet Voices", enableMethod =() => PetVoice.Enabled = false, disableMethod =() => PetVoice.Enabled = true, toolTip = "Pets just purr or click when you pet them, and make no other sounds. Wheatley and the Space Core still talk.", legal = true}
            },

            ["Match Settings"] = new[]
            {
                new Module { name = "Exit Match Settings", method =() => CurrentCategoryName = "Visual Settings", isTogglable = false, toolTip = "Returns you back to the visual settings.", legal = true},

                new Module { name = "Start Match", method = MatchBoard.StartMatch, isTogglable = false, toolTip = "Starts a match with Auto-Ref. The first round begins when the game starts a new round.", legal = true},
                new Module { name = "Start Match Timer", displayName = "Start or Pause Timer", method = MatchBoard.ToggleTimer, isTogglable = false, toolTip = "Starts or stops the timer. During a match, this pauses and resumes it.", legal = true},
                new Module { name = "Reset Match Timer", method = MatchBoard.ResetTimer, isTogglable = false, toolTip = "Puts the timer back to zero. During a match, the round is played again.", legal = true},
                new Module { name = "Reset Match", method = MatchBoard.ResetMatch, isTogglable = false, toolTip = "Puts the scores, rounds and timer back to zero. Teams stay the same.", legal = true},
                new Module { name = "Start Round Now", method = MatchBoard.StartRound, isTogglable = false, toolTip = "Starts the next round of the match without waiting for the game to restart.", legal = true},
                new Module { name = "Swap Match Sides", method = MatchBoard.SwapSides, isTogglable = false, toolTip = "Swaps which team tags. The left team tags first.", legal = true},
                new Module { name = "Change Left Team Score", method =() => MatchBoard.AddScore(0, 1), cycleValue = up => MatchBoard.AddScore(0, up ? 1 : -1), isTogglable = false, incremental = true, toolTip = "Gives or takes a point from the left team.", legal = true},
                new Module { name = "Change Right Team Score", method =() => MatchBoard.AddScore(1, 1), cycleValue = up => MatchBoard.AddScore(1, up ? 1 : -1), isTogglable = false, incremental = true, toolTip = "Gives or takes a point from the right team.", legal = true},
                new Module { name = "Change Match Round", method =() => MatchBoard.AddRound(1), cycleValue = up => MatchBoard.AddRound(up ? 1 : -1), isTogglable = false, incremental = true, toolTip = "Changes which round it is.", legal = true},
                new Module { name = "Copy Match Summary", method = MatchBoard.CopySummary, isTogglable = false, toolTip = "Copies the score and every round of the match.", legal = true},
                new Module { name = "Open Match Logs", method = MatchBoard.OpenLogs, isTogglable = false, toolTip = "Opens the folder with the logs of your matches.", legal = true},

                new Module { name = "Match Teams", method = MatchBoard.ShowTeams, isTogglable = false, toolTip = "Shows everyone in the room, so you can put them on a team.", legal = true},
                new Module { name = "Clear Match Teams", method = MatchBoard.ClearTeams, isTogglable = false, toolTip = "Takes everyone off their team.", legal = true},
                new Module { name = "Edit Left Team Name", method =() => MatchBoard.EditName(0), isTogglable = false, toolTip = "Changes the name of the left team.", legal = true},
                new Module { name = "Edit Left Team Color", method =() => MatchBoard.EditColor(0), isTogglable = false, toolTip = "Changes the color of the left team.", legal = true},
                new Module { name = "Edit Right Team Name", method =() => MatchBoard.EditName(1), isTogglable = false, toolTip = "Changes the name of the right team.", legal = true},
                new Module { name = "Edit Right Team Color", method =() => MatchBoard.EditColor(1), isTogglable = false, toolTip = "Changes the color of the right team.", legal = true},

                ButtonHelper.Create("Change Scoreboard Theme", () => MatchBoard.ThemeNames, 0, v => MatchBoard.theme = v, "Changes how the Match Scoreboard looks.", legal: true),
                ButtonHelper.Create("Change Scoreboard Position", () => MatchBoard.PlaceNames, 0, v => MatchBoard.place = v, "Changes where the Match Scoreboard is on your computer screen.", legal: true),
                ButtonHelper.CreateNumeric("Change Scoreboard Scale", 5, 20, 10, v => MatchBoard.scale = v / 10f, v => (v / 10f).ToString("0.0") + "x", "Changes how big the Match Scoreboard is. 1.0x is the default.", legal: true),
                new Module { name = "Count Up Timer", enableMethod =() => MatchBoard.countUp = true, disableMethod =() => MatchBoard.countUp = false, toolTip = "Makes the match timer count up instead of down.", legal = true},

                ButtonHelper.CreateNumeric("Change Round Length", 1, 120, 12, v => MatchBoard.Rules.RoundSeconds = v * 15f, v => MatchReferee.Clock(v * 15f), "Changes how long a round lasts. 3:00 is the default.", legal: true),
                ButtonHelper.CreateNumeric("Change Match Rounds", 1, 21, 5, v => MatchBoard.Rules.Rounds = v, null, "Changes how many rounds a match has. It ends early when a team can't catch up. 5 is the default.", legal: true),
                ButtonHelper.CreateNumeric("Change Round Countdown", 0, 60, 10, v => MatchBoard.Rules.GraceSeconds = v, v => v == 0 ? "Off" : v + "s", "Changes how long the tagging team has to tag each other before a round. 10s is the default.", legal: true),
                ButtonHelper.Create("Change Round Win Rule", () => new[] { "Best Time", "All Tagged" }, 0, v => MatchBoard.Rules.BestTime = v == 0, "Changes how a round is won. Best Time lets both teams run once, and the one that lasts longer wins. All Tagged gives the round to the tagging team if they get everyone in time.", legal: true),
                ButtonHelper.CreateNumeric("Change Players Per Team", 0, 10, 0, v => MatchBoard.Rules.TeamSize = v, v => v == 0 ? "Even" : v.ToString(), "Changes how many players each team should have. Even only wants both teams to be the same size.", legal: true),
                new Module { name = "Disable Match Overtime", aliases = new[] { "Match Overtime" }, enableMethod =() => MatchBoard.Rules.Overtime = false, disableMethod =() => MatchBoard.Rules.Overtime = true, toolTip = "Ends the match in a tie, instead of playing more rounds.", legal = true},
                new Module { name = "Disable Match Pause on Leave", aliases = new[] { "Pause Match on Leave" }, enableMethod =() => MatchBoard.Rules.PauseOnLeave = false, disableMethod =() => MatchBoard.Rules.PauseOnLeave = true, toolTip = "Keeps the match going when a player on a team leaves, instead of pausing it until they are back.", legal = true},
                ButtonHelper.CreateNumeric("Change Standing Still Warning", 0, 12, 4, v => MatchBoard.Rules.IdleSeconds = v * 5f, v => v == 0 ? "Off" : (v * 5) + "s", "Changes how long a player has to stand still before Auto-Ref tells you. 20s is the default.", legal: true),
                new Module { name = "Disable Off Map Warning", aliases = new[] { "Off Map Warning" }, enableMethod =() => MatchBoard.Rules.ZoneWarnings = false, disableMethod =() => MatchBoard.Rules.ZoneWarnings = true, toolTip = "Stops telling you when a player leaves the map that the match is on.", legal = true},

                new Module { name = "Disable Auto-Ref Voice", aliases = new[] { "Auto-Ref Voice" }, enableMethod =() => MatchBoard.voice = false, disableMethod =() => MatchBoard.voice = true, toolTip = "Stops Auto-Ref from talking.", legal = true},
                ButtonHelper.CreateNumeric("Change Auto-Ref Volume", 1, 10, 5, v => MatchBoard.voiceVolume = v / 10f, v => (v * 10) + "%", "Changes how loud Auto-Ref is for you.", legal: true),
                new Module { name = "Auto-Ref on Microphone", enableMethod =() => MatchBoard.voiceToMicrophone = true, disableMethod =() => MatchBoard.voiceToMicrophone = false, toolTip = "Plays the voice of Auto-Ref through your microphone, so everyone in the room hears it.", legal = true}
            },

            ["Scrim Bracket Settings"] = new[]
            {
                new Module { name = "Exit Scrim Bracket Settings", method =() => CurrentCategoryName = "Visual Settings", isTogglable = false, toolTip = "Returns you back to the visual settings.", legal = true},

                new Module { name = "Open Bracket Board", method = ScrimBrackets.Open, isTogglable = false, toolTip = "Puts the bracket in front of you. Press a match with a finger or your mouse to pick who won, and carry it with <color=green>grip</color>.", legal = true},
                new Module { name = "Add Bracket Players", method = ScrimBrackets.AddNames, isTogglable = false, toolTip = "Adds players or teams to your bracket. Late ones get an empty place if there is a fair one.", legal = true},
                new Module { name = "Add Room to Bracket", method = ScrimBrackets.AddRoom, isTogglable = false, toolTip = "Adds everyone in the room to your bracket.", legal = true},
                new Module { name = "Edit Bracket Players", method = ScrimBrackets.ShowPlayers, isTogglable = false, toolTip = "Shows who is in your bracket, to rename, swap or take them out.", legal = true},
                new Module { name = "Shuffle Bracket", method = ScrimBrackets.Shuffle, isTogglable = false, toolTip = "Puts everyone in your bracket in a random place.", legal = true},
                new Module { name = "Copy Bracket", method = ScrimBrackets.Copy, isTogglable = false, toolTip = "Copies the bracket and its results as text.", legal = true},
                new Module { name = "Delete Bracket", method = ScrimBrackets.Delete, isTogglable = false, toolTip = "Deletes your bracket and its results.", legal = true},
            },

            ["Entrance Card Settings"] = new[]
            {
                new Module { name = "Exit Entrance Card Settings", method =() => CurrentCategoryName = "Visual Settings", isTogglable = false, toolTip = "Returns you back to the visual settings.", legal = true},

                new Module { name = "Preview Entrance Card", method = EntranceCard.Preview, isTogglable = false, toolTip = "Shows your card the way others see it.", legal = true},
                EntranceCard.TitleSetting(),
                EntranceCard.ColorSetting(),
                ButtonHelper.Create("Change Entrance Sound", () => EntranceCard.SoundNames, 0, EntranceCard.SetSound, "Changes the sound others hear with your Entrance Card.", legal: true),
                new Module { name = "Entrance Cards For Everyone", enableMethod =() => EntranceCard.Everyone = true, disableMethod =() => EntranceCard.Everyone = false, toolTip = "Also shows a card for players who are not your friends, if they have Entrance Card on.", legal = true},
                new Module { name = "Disable Entrance Sounds", enableMethod =() => EntranceCard.Quiet = true, disableMethod =() => EntranceCard.Quiet = false, toolTip = "Shows the cards without a sound.", legal = true},
            },

            ["Shader Settings"] = new[]
            {
                new Module { name = "Exit Shader Settings", method =() => CurrentCategoryName = "Visual Settings", isTogglable = false, toolTip = "Returns you back to the visual settings.", legal = true},

                new Module { name = "Exclude Menu From Shaders", aliases = new[] { "Exclude Notifications From Shaders" }, enableMethod =() => LightingDriver.Set(() => LightingDriver.ExcludeOverlay = true), disableMethod =() => LightingDriver.Set(() => LightingDriver.ExcludeOverlay = false), toolTip = "Keeps the menu, notifications and HUDs sharp and unaffected by the shaders.", legal = true},
                ButtonHelper.Create("Change Shader Quality", () => LightingDriver.QualityNames, LightingDriver.QualityMedium, v => LightingDriver.Set(() => LightingDriver.Quality = v), "Changes how good the shaders look and how much they cost. Low turns off mirrors, bounced light and depth of field. Potato only keeps the colors, player shadows, sky and rain.", legal: true, aliases: new[] { "Fast Shaders", "Low Quality Shaders" }),
                ButtonHelper.Create("Change Shader Preset", () => Presets.ShaderPresetNames, 0, Presets.SetShaderPreset, "Overrides every shader setting except quality and view. Your own settings are kept and come back when you pick None. Nothing looks like the regular game until you change a setting, then it only adds the ones you changed.", legal: true, aliases: new[] { "Plain Shaders", "Vanilla Shaders" }),
                ButtonHelper.Create("Change Super Secret Shader", () => LightingDriver.SecretNames, 0, v => LightingDriver.Set(() => LightingDriver.Secret = v), "Puts one of the looks of Minecraft's old Super Secret Settings on top of everything else. Flip, Wobble, Phosphor, Spider, NTSC, Green and Scan Pincushion can cause motion sickness in VR.", legal: true, aliases: new[] { "Super Secret Settings", "Minecraft Shaders" }),
                ButtonHelper.Create("Change Lighting View", () => LightingDriver.ViewNames, LightingDriver.ViewCombined, Visual.ApplyLightingView, "Chooses which view the shaders render on: desktop, VR, or both.", legal: true, overlapText: "Change Shader View"),
                ButtonHelper.CreateNumeric("Change Lighting Bounce", 0, 40, Mathf.RoundToInt(LightingDriver.Bounce / 0.05f), Visual.ApplyLightingBounce, v => (v * 0.05f).ToString("0.00"), "Changes the strength of the shader bounced light. 0 turns it off.", legal: true, overlapText: "Change Shader Bounce"),
                ButtonHelper.CreateNumeric("Change Lighting Reflections", 0, 20, Mathf.RoundToInt(LightingDriver.Reflection / 0.05f), Visual.ApplyLightingReflection, v => (v * 0.05f).ToString("0.00"), "Changes the strength of the shader screen-space reflections. 0 turns them off.", legal: true, overlapText: "Change Shader Reflections"),
                ButtonHelper.CreateNumeric("Change Lighting Ray Steps", 4, 32, LightingDriver.Steps, Visual.ApplyLightingSteps, v => v.ToString(), "Changes the depth samples per shader ray. Lower values use less GPU.", legal: true, overlapText: "Change Shader Ray Steps"),
                ButtonHelper.CreateNumeric("Change Lighting Aperture", 0, 24, Mathf.RoundToInt(LightingDriver.Blur / 0.5f), Visual.ApplyLightingAperture, v => (v * 0.5f).ToString("0.0"), "Changes the maximum shader depth of field blur radius in pixels. 0 turns it off.", legal: true, overlapText: "Change Shader Aperture"),
                ButtonHelper.CreateNumeric("Change Lighting Focus Distance", 1, 250, Mathf.RoundToInt(LightingDriver.Focus * 10f), Visual.ApplyLightingFocus, v => (v * 0.1f).ToString("0.0") + "m", "Changes the distance the shaders keep sharp.", legal: true, overlapText: "Change Shader Focus Distance"),
                ButtonHelper.CreateNumeric("Change Lighting Exposure", 0, 200, Mathf.RoundToInt(LightingDriver.Exposure / 0.02f) + 100, Visual.ApplyLightingExposure, v => ((v - 100) * 0.02f).ToString("+0.00;-0.00;0.00"), "Changes the shader exposure in stops.", legal: true, overlapText: "Change Shader Exposure"),
                ButtonHelper.CreateNumeric("Change Lighting Saturation", 0, 200, Mathf.RoundToInt(LightingDriver.Saturation * 100f), Visual.ApplyLightingSaturation, v => (v * 0.01f).ToString("0.00"), "Changes the shader saturation. 1.00 is normal and 0 is grayscale.", legal: true, overlapText: "Change Shader Saturation"),
                ButtonHelper.CreateNumeric("Change Shader Sharpness", 0, 20, 0, v => LightingDriver.Set(() => LightingDriver.Sharpness = v * 0.1f), v => v == 0 ? "Off" : (v * 10) + "%", "Makes the picture crisper. High values can make edges shimmer.", legal: true),
                ButtonHelper.CreateNumeric("Change Map Saturation", 0, 30, 10, v => LightingDriver.Set(() => LightingDriver.MapSaturation = v * 0.1f), v => (v * 10) + "%", "Makes the map more or less colorful without changing you or other players. 0% is black and white.", legal: true),
                ButtonHelper.CreateNumeric("Change Lighting Reference Finish", 0, 100, Mathf.RoundToInt(LightingDriver.ReferenceFinish * 100f), Visual.ApplyLightingFinish, v => (v * 0.01f).ToString("0.00"), "Changes the shader color grade and edge accent strength.", legal: true, overlapText: "Change Shader Reference Finish"),
                ButtonHelper.CreateNumeric("Change Lighting Shadow Strength", 0, 100, Mathf.RoundToInt(LightingDriver.ShadowStrength * 100f), Visual.ApplyLightingShadowStrength, v => (v * 0.01f).ToString("0.00"), "Changes the opacity of the shader player shadows.", legal: true, overlapText: "Change Shader Shadow Strength"),
                ButtonHelper.CreateNumeric("Change Lighting Shadow Radius", 15, 120, Mathf.RoundToInt(LightingDriver.ShadowWidth * 100f), Visual.ApplyLightingShadowWidth, v => (v * 0.01f).ToString("0.00") + "m", "Changes the radius of the shader player shadows.", legal: true, overlapText: "Change Shader Shadow Radius"),

                ButtonHelper.CreateNumeric("Change Shader Ambient Occlusion", 0, 20, 14, v => LightingDriver.Set(() => LightingDriver.AmbientOcclusion = v * 0.05f), v => (v * 5) + "%", "Changes how dark corners and creases get. 0% turns it off.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Occlusion Radius", 1, 15, 6, v => LightingDriver.Set(() => LightingDriver.AmbientOcclusionRadius = v * 0.1f), v => (v * 0.1f).ToString("0.0") + "m", "Changes how far ambient occlusion reaches.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Sun Shadows", 0, 20, 10, v => LightingDriver.Set(() => LightingDriver.SunShadow = v * 0.05f), v => (v * 5) + "%", "Changes how dark the soft shadows cast by the sun are. 0% turns them off.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Sun Direction", 0, 24, 0, v => LightingDriver.Set(() => LightingDriver.SunAngle = v), v => v == 0 ? "Time of Day" : ((v - 1) * 15) + " degrees", "Changes the compass direction the sun shines from. Time of Day matches the shadows already baked into the map.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Sun Height", 0, 19, 0, v => LightingDriver.Set(() => LightingDriver.SunHeight = v), v => v == 0 ? "Time of Day" : ((v - 1) * 5) + " degrees", "Changes how high the sun is. 90 degrees is straight up. This also sets the time shown by the procedural sky.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Subsurface Scattering", 0, 20, 8, v => LightingDriver.Set(() => LightingDriver.Subsurface = v * 0.05f), v => (v * 5) + "%", "Changes how much light glows through fur and leaves. 0% turns it off.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Rim Light", 0, 20, 7, v => LightingDriver.Set(() => LightingDriver.Rim = v * 0.05f), v => (v * 5) + "%", "Changes the glow around the edges of players. 0% turns it off.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Reflection Stretch", 0, 20, 10, v => LightingDriver.Set(() => LightingDriver.Anisotropy = v * 0.05f), v => (v * 5) + "%", "Stretches reflections along the surface like brushed metal or wet ground. Needs reflections or rain.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Water Reflections", 0, 20, 16, v => LightingDriver.Set(() => LightingDriver.Planar = v * 0.05f), v => (v * 5) + "%", "Changes how mirror-like water is. 0% turns it off. This renders the map again, so turn it off if you lag.", legal: true),
                ButtonHelper.Create("Change Shader Water Reflection Update Rate", () => new[] { "Every Frame", "45 FPS", "30 FPS", "15 FPS" }, 0, index => LightingDriver.Set(() => LightingDriver.PlanarRate = new[] { 0, 45, 30, 15 }[index]), "Changes how often the mirrors on water and mirror floors are drawn. Lower is faster, but moving things look choppier in the reflection. Moving or turning fast still draws them right away. Low and Potato quality have no mirrors.", legal: true),
                new Module { name = "Mirror Floors", enableMethod =() => LightingDriver.Set(() => LightingDriver.PlanarFloor = true), disableMethod =() => LightingDriver.Set(() => LightingDriver.PlanarFloor = false), toolTip = "Makes the floor you are standing on a mirror when no water is in view. Uses the water reflection strength.", legal = true},
                ButtonHelper.CreateNumeric("Change Shader Water Caustics", 0, 20, 12, v => LightingDriver.Set(() => LightingDriver.Caustics = v * 0.05f), v => (v * 5) + "%", "Changes the light patterns on the ground under water. 0% turns them off.", legal: true),
                new Module { name = "Disable Water Particles", enableMethod =() => LightingDriver.Set(() => LightingDriver.WaterParticles = false), disableMethod =() => LightingDriver.Set(() => LightingDriver.WaterParticles = true), toolTip = "Removes the drops, splashes and mist of the shader water. Shader quality Low and Potato never draw them.", legal = true},
                ButtonHelper.CreateNumeric("Change Shader Fog", 0, 20, 5, v => LightingDriver.Set(() => LightingDriver.Fog = v * v * 0.002f), v => (v * 5) + "%", "Changes how thick the volumetric fog is. 0% turns it off.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Light Shafts", 0, 20, 7, v => LightingDriver.Set(() => LightingDriver.Rays = v * 0.05f), v => (v * 5) + "%", "Changes the strength of sun rays in the air. 0% turns them off.", legal: true),
                ButtonHelper.Create("Change Shader Effect Update Rate", () => new[] { "Every Frame", "30 FPS", "15 FPS" }, 0, index => LightingDriver.Set(() => LightingDriver.EffectRate = new[] { 0, 30, 15 }[index]), "Changes how often ambient occlusion, sun shadows, fog, light shafts and bounced light are drawn. Lower is faster, and looking around stays smooth. Shadows around players are always drawn every frame.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Bloom", 0, 20, 10, v => LightingDriver.Set(() => LightingDriver.Bloom = v * 0.05f), v => (v * 5) + "%", "Changes how much things glow. 0% turns it off.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Lens Flare", 0, 20, 10, v => LightingDriver.Set(() => LightingDriver.Flare = v * 0.05f), v => (v * 5) + "%", "Changes how strong the rings and spots are when you look toward the sun. 0% turns them off.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Light Sparkles", 0, 20, 10, v => LightingDriver.Set(() => LightingDriver.Sparkle = v * 0.05f), v => (v * 5) + "%", "Changes the lines that shine out of small bright lights. 0% turns them off.", legal: true),
                new Module { name = "Disable Smooth Baked Shadows", enableMethod =() => LightingDriver.Set(() => LightingDriver.SmoothBaked = false), disableMethod =() => LightingDriver.Set(() => LightingDriver.SmoothBaked = true), toolTip = "Keeps the pixelated edges of the shadows baked into the map. Turn this on if you run out of video memory.", legal = true},
                new Module { name = "Bloom Everything Bright", enableMethod =() => LightingDriver.Set(() => LightingDriver.BloomBright = true), disableMethod =() => LightingDriver.Set(() => LightingDriver.BloomBright = false), toolTip = "Makes any bright or colorful surface glow instead of only glowing materials.", legal = true},
                new Module { name = "ACES Tone Mapping", enableMethod =() => LightingDriver.Set(() => LightingDriver.ToneMap = true), disableMethod =() => LightingDriver.Set(() => LightingDriver.ToneMap = false), toolTip = "Gives colors a film-like contrast curve on top of the color grading.", legal = true},
                ButtonHelper.CreateNumeric("Change Shader Motion Blur", 0, 20, 0, v => LightingDriver.Set(() => LightingDriver.MotionBlur = v * 0.05f), v => (v * 5) + "%", "Changes how much things blur when you move. 0% turns it off. Can cause motion sickness in VR.", legal: true),
                new Module { name = "Disable Player Motion Blur", enableMethod =() => LightingDriver.Set(() => LightingDriver.MotionPlayers = false), disableMethod =() => LightingDriver.Set(() => LightingDriver.MotionPlayers = true), toolTip = "Stops motion blur from blurring players by how fast they move.", legal = true},
                ButtonHelper.CreateNumeric("Change Shader Normal Mapping", 0, 20, 0, v => LightingDriver.Set(() => LightingDriver.NormalMap = v * 0.05f), v => (v * 5) + "%", "Makes bumps out of the textures. 0% turns it off.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Roughness Mapping", 0, 20, 0, v => LightingDriver.Set(() => LightingDriver.RoughnessMap = v * 0.05f), v => (v * 5) + "%", "Guesses how shiny each surface is from how slippery and how bright it is. 0% turns it off.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Slippery Reflections", 0, 20, 10, v => LightingDriver.Set(() => LightingDriver.SlipReflection = v * 0.05f), v => (v * 5) + "%", "Changes how reflective slippery surfaces like ice and slides are. 0% turns it off.", legal: true),
                new Module { name = "Disable Custom Rain", enableMethod =() => LightingDriver.Set(() => LightingDriver.CustomRain = false), disableMethod =() => LightingDriver.Set(() => LightingDriver.CustomRain = true), toolTip = "Keeps the game's own rain while Shaders is on.", legal = true},
                new Module { name = "Rain On Camera", enableMethod =() => LightingDriver.Set(() => LightingDriver.LensRain = true), disableMethod =() => LightingDriver.Set(() => LightingDriver.LensRain = false), toolTip = "Puts raindrops on your view when you are out in the custom rain.", legal = true},
                new Module { name = "Disable Custom Snow", enableMethod =() => LightingDriver.Set(() => LightingDriver.CustomSnow = false), disableMethod =() => LightingDriver.Set(() => LightingDriver.CustomSnow = true), toolTip = "Keeps the game's own snow while Shaders is on.", legal = true},
                ButtonHelper.Create("Change Shader Sky", LightingEnvironment.SkyNames, LightingEnvironment.SkyOff, LightingDriver.SetSky, "Replaces the sky. Put .hdr, .png or .jpg panoramas in the sky folder to use your own.", legal: true),
                ButtonHelper.Create("Change Shader Sky Type", () => LightingSkyType.Names, 0, Presets.SetShaderSkyType, "Turns on the procedural sky with a painted look, like an aurora or a sunset. Overrides the sky settings, even the ones from a preset. Your own settings are kept and come back when you pick None.", legal: true),
                ButtonHelper.Create("Change Shader Sky Update Rate", () => new[] { "Every Frame", "30 FPS", "15 FPS" }, 0, index => LightingDriver.Set(() => LightingDriver.SkyRate = new[] { 0, 30, 15 }[index]), "Changes how often the clouds, aurora and nebulas of the procedural sky are drawn in VR. Lower is faster, and looking around stays smooth. The desktop view always draws them every frame.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Sky Rotation", 0, 23, 0, v => LightingDriver.Set(() => LightingDriver.SkyRotation = v * 15f), v => (v * 15) + " degrees", "Turns the custom sky.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Sky Brightness", 1, 40, 10, v => LightingDriver.Set(() => LightingDriver.SkyExposure = v * 0.1f), v => (v * 0.1f).ToString("0.0") + "x", "Changes how bright the custom sky is.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Moonlight", 0, 20, 10, v => LightingDriver.Set(() => LightingDriver.Moonlight = v * 0.1f), v => (v * 10) + "%", "Changes how strong the moon's light and rays are at night.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Clouds", 0, 20, 10, v => LightingDriver.Set(() => LightingDriver.Clouds = v * 0.1f), v => (v * 10) + "%", "Changes how cloudy the procedural sky is. 0% clears it.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Cloud Speed", 0, 20, 10, v => LightingDriver.Set(() => LightingDriver.CloudSpeed = v * 0.1f), v => (v * 10) + "%", "Changes how fast clouds move across the procedural sky.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Stars", 0, 20, 10, v => LightingDriver.Set(() => LightingDriver.Stars = v * 0.1f), v => (v * 10) + "%", "Changes how bright the stars in the procedural sky are.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Star Speed", 0, 20, 3, v => LightingDriver.Set(() => LightingDriver.StarSpeed = v * 0.1f), v => (v * 0.1f).ToString("0.0") + " deg/s", "Changes how fast the stars turn on their own. They also follow the time of day.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Star Twinkle", 0, 20, 10, v => LightingDriver.Set(() => LightingDriver.Twinkle = v * 0.1f), v => (v * 10) + "%", "Changes how much the stars twinkle.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Sun And Moon Size", 0, 20, 10, v => LightingDriver.Set(() => LightingDriver.DiscSize = v * 0.1f), v => (v * 10) + "%", "Changes how big the sun and moon are in the procedural sky.", legal: true),
                ButtonHelper.CreateNumeric("Change Shader Sky Glow", 0, 20, 10, v => LightingDriver.Set(() => LightingDriver.SkyGlow = v * 0.1f), v => (v * 10) + "%", "Changes the glow around the sun and moon and along the horizon.", legal: true),
                ButtonHelper.Create("Change Shader Moon Phase", () => LightingDriver.MoonPhaseNames, 1, LightingDriver.SetMoonPhase, "Changes how much of the moon is lit in the procedural sky.", legal: true),
                new Module { name = "Open Sky Folder", method = LightingDriver.OpenSkyFolder, isTogglable = false, toolTip = "Opens the folder your sky panoramas go in.", legal = true}
            },

            ["Daily Mod"] = new[]
            {
                new Module { name = "Exit Mod Of The Day", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},
                new Module { name = "Try Mod Of The Day", method = ModOfTheDay.TryToday, isTogglable = false, toolTip = "Turns on the mod of the day for a minute.", legal = true},
                new Module { name = "Surprise Me", aliases = new[] { "Random Mod For A Minute" }, method = ModOfTheDay.Surprise, isTogglable = false, toolTip = "Turns on a random mod you never used for a minute.", legal = true},
            },

            ["New Mods"] = new[]
            {
                new Module { name = "Exit New Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},
            },

            ["Enabled Mods"] = new[]
            {
                new Module { name = "Exit Enabled Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},
                new Module { name = "Enabled Settings", method =() => CurrentCategoryName = "Enabled Settings", isTogglable = false, toolTip = "Shows the settings you have enabled.", legal = true},
            },

            ["Enabled Settings"] = new[]
            {
                new Module { name = "Exit Enabled Settings", method =() => CurrentCategoryName = "Enabled Mods", isTogglable = false, toolTip = "Returns you back to the enabled mods.", legal = true},
            },

            ["Anti Cheat"] = new[]
            {
                new Module { name = "Exit Anti Cheat", method =() => CurrentCategoryName = "Safety Mods", isTogglable = false, toolTip = "Returns you back to the safety mods.", legal = true},
                new Module { name = "Enable Anti Cheat", enableMethod = Safety.AntiCheat.Enable, disableMethod = Safety.AntiCheat.Disable, toolTip = "Watches other players' movement and flags cheats like flying, speeding, teleporting, long arms, wall walking and noclipping." },
                new Module { name = "Report Cheaters", enableMethod =() => Safety.AntiCheat.ReportCheaters = true, disableMethod =() => Safety.AntiCheat.ReportCheaters = false, toolTip = "Reports players to the game's report system for cheating when they fill one of the anti cheat checks' flag quota." },
                new Module { name = "Notify Cheaters Once", enableMethod =() => Safety.AntiCheat.NotifyOnce = true, disableMethod =() => Safety.AntiCheat.NotifyOnce = false, toolTip = "Only notifies you the first time a player fails each check." },
                new Module { name = "Dedupe Cheat Notifications", enableMethod =() => Safety.AntiCheat.Dedupe = true, disableMethod =() => Safety.AntiCheat.Dedupe = false, toolTip = "Shows at most one cheat notification per player every second."},
                new Module { name = "Show Check Progress", enableMethod =() => Safety.AntiCheat.ShowProgress = true, disableMethod =() => Safety.AntiCheat.ShowProgress = false, toolTip = "Notifies you of every failed check as it counts up, instead of only once it reaches the limit." },
                new Module { name = "Checks", method =() => CurrentCategoryName = "Anti Cheat Checks", isTogglable = false, toolTip = "Chooses which anti cheat checks run." },
            },

            ["Anti Cheat Checks"] = new[]
            {
                new Module { name = "Exit Anti Cheat Checks", method =() => CurrentCategoryName = "Anti Cheat", isTogglable = false, toolTip = "Returns you back to the anti cheat page.", legal = true},
                new Module { name = "Timer Check", enableMethod =() => Safety.AntiCheat.TimerCheck = true, disableMethod =() => Safety.AntiCheat.TimerCheck = false, toolTip = "Flags players whose serialization timing is too fast." },
                new Module { name = "Fly Check", enableMethod =() => Safety.AntiCheat.FlyCheck = true, disableMethod =() => Safety.AntiCheat.FlyCheck = false, toolTip = "Flags players who move upwards without jumping or who fight gravity." },
                new Module { name = "Gravity Check", enableMethod =() => Safety.AntiCheat.GravityCheck = true, disableMethod =() => Safety.AntiCheat.GravityCheck = false, toolTip = "Flags players whose vertical acceleration does not match gravity while airborne." },
                new Module { name = "Long Arms Check", enableMethod =() => Safety.AntiCheat.LongArmsCheck = true, disableMethod =() => Safety.AntiCheat.LongArmsCheck = false, toolTip = "Flags players whose hands reach too far from their body." },
                new Module { name = "Speed Check", enableMethod =() => Safety.AntiCheat.SpeedCheck = true, disableMethod =() => Safety.AntiCheat.SpeedCheck = false, toolTip = "Flags players who move horizontally faster than their speed limit." },
                new Module { name = "Teleport Check", enableMethod =() => Safety.AntiCheat.TeleportCheck = true, disableMethod =() => Safety.AntiCheat.TeleportCheck = false, toolTip = "Flags players who jump far in one serialization step." },
                new Module { name = "Wall Walk Check", enableMethod =() => Safety.AntiCheat.WallWalkCheck = true, disableMethod =() => Safety.AntiCheat.WallWalkCheck = false, toolTip = "Flags players whose horizontal velocity snaps to a new direction mid air." },
                new Module { name = "Phase Check", enableMethod =() => Safety.AntiCheat.PhaseCheck = true, disableMethod =() => Safety.AntiCheat.PhaseCheck = false, toolTip = "Flags players who move through solid geometry." },
                new Module { name = "Tag Reach Check", enableMethod =() => Safety.AntiCheat.TagReachCheck = true, disableMethod =() => Safety.AntiCheat.TagReachCheck = false, toolTip = "Flags players who tag someone from further than the game allows." },
                new Module { name = "Hand Teleport Check", enableMethod =() => Safety.AntiCheat.HandTeleportCheck = true, disableMethod =() => Safety.AntiCheat.HandTeleportCheck = false, toolTip = "Flags players whose hands repeatedly jump further than an arm can move." },
            },

            ["Internal Mods"] = new[]
            {
                new Module { excludeFromSearch = true, name = "Search", method = Modules.Categories.Settings.Search, isTogglable = false, toolTip = "Lets you search for specific mods.", legal = true},
                new Module { excludeFromSearch = true, name = "Global Return", method = Modules.Categories.Settings.GlobalReturn, isTogglable = false, toolTip = "Returns you to the previous category.", legal = true},
                new Module { excludeFromSearch = true, name = "Global Home", method = Modules.Categories.Settings.GlobalHome, isTogglable = false, toolTip = "Takes you to the home page.", legal = true},
                new Module { excludeFromSearch = true, name = "Info Screen", method = Modules.Categories.Settings.Debug, enableMethod = Modules.Categories.Settings.ShowDebug, disableMethod = Modules.Categories.Settings.HideDebug, toolTip = "Shows game and modding related information.", legal = true},
                new Module { excludeFromSearch = true, name = "Donate Button", method =() => { Notifications.Clear(); acceptedDonations = true; File.WriteAllText($"{PluginInfo.BaseDirectory}/iiMenu_HideDonationButton.txt", "true"); Prompt($"If you like this menu and would like to support, you should join our Patreon! ", ("Yes", () => Files.Start(PluginInfo.DonateMaster)), ("No", null)); }, isTogglable = false, toolTip = "An advertisement for iiMenu's Patreon.", legal = true},
                new Module { excludeFromSearch = true, name = "Update Button", method =() => UpdatePrompt(), isTogglable = false, toolTip = "Prompts you to update the menu.", legal = true },

            },

            ["Sound Library"] = new[]
            {
                new Module { name = "Exit Sound Library", method =() => Soundboard.LoadSoundboard(), isTogglable = false, toolTip = "Returns you back to the soundboard.", legal = true}
            },

            ["Experimental Mods"] = new[]
            {
                new Module { name = "Exit Experimental Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},

                new Module { name = "Entity Table Crash Gun", master = true, method = Experimental.EntityTableCrashGun, toolTip = "Overflows the game-entity state buffer so it throws on the target. Needs you to be master, in a map with entities (GhostReactor / entity zones)."},
                new Module { name = "Entity Table Crash All", master = true, postMethod = Experimental.EntityTableCrashAll, toolTip = "Entity table buffer overflow on everyone. Needs master + entity map."},

                new Module { name = "Voxel Chunk Crash Gun", master = true, method = Experimental.VoxelChunkCrashGun, toolTip = "Sends an oversized voxel chunk size so the target allocates a huge buffer. Needs master, in a voxel map."},
                new Module { name = "Voxel Chunk Crash All", master = true, postMethod = Experimental.VoxelChunkCrashAll, toolTip = "Oversized voxel chunk size on everyone. Needs master + voxel map."},

                new Module { name = "Voxel Density Crash Gun", master = true, method = Experimental.VoxelDensityCrashGun, toolTip = "Sends overflowing voxel bounds. Needs master + voxel map. May only throw, test it."},
                new Module { name = "Voxel Density Crash All", master = true, postMethod = Experimental.VoxelDensityCrashAll, toolTip = "Overflowing voxel bounds on everyone. Needs master + voxel map."},

                new Module { name = "Event Flood Kick Gun", method = Experimental.EventFloodKickGun, toolTip = "Floods a tracked event at whoever your hand desires to trip their anti-cheat spam report. Works without master."},
                new Module { name = "Event Flood Kick All", postMethod = Experimental.EventFloodKickAll, toolTip = "Floods everyone with a tracked event to trip spam reports. Works without master."},

                new Module { name = "Hit Lag Gun", method = Experimental.HitLagGun, toolTip = "Spams player-hit knockback events at whoever your hand desires. Uses your Change Lag Power. Works without master."},
                new Module { name = "Hit Lag All", postMethod = Experimental.HitLagAll, toolTip = "Spams player-hit knockback events at everyone. Uses your Change Lag Power. Works without master."},

                new Module { name = "Effect Lag Gun", method = Experimental.EffectLagGun, toolTip = "Spams networked effect spawns at whoever your hand desires. Uses your Change Lag Power. Needs an effect in the map."},
                new Module { name = "Effect Lag All", postMethod = Experimental.EffectLagAll, toolTip = "Spams networked effect spawns at everyone. Uses your Change Lag Power. Needs an effect in the map."},

                new Module { name = "Luau Lag Gun", method = Experimental.LuauLagGun, toolTip = "Spams custom-map Luau onEvent at whoever your hand desires. Uses your Change Lag Power. Custom maps only."},
                new Module { name = "Luau Lag All", postMethod = Experimental.LuauLagAll, toolTip = "Spams custom-map Luau onEvent at everyone. Uses your Change Lag Power. Custom maps only."},

                new Module { name = "Attach Cycle Crash Gun", master = true, method = Experimental.AttachCycleGun, toolTip = "Attaches the entity you aim at to its neighbour, then the neighbour back onto it, creating a transform cycle Unity then recurses into. Needs master, entity map."},
                new Module { name = "Attach Cycle Crash All", master = true, postMethod = Experimental.AttachCycleAll, toolTip = "Creates a transform cycle between the two nearest entities. Needs master, entity map. Hold to fire both halves."},

                new Module { name = "Voxel Lag Gun", master = true, method = Experimental.VoxelLagGun, toolTip = "Spams voxel density updates at whoever your hand desires to force mesh rebuilds. Uses your Change Lag Power. Needs master + voxel map."},
                new Module { name = "Voxel Lag All", master = true, postMethod = Experimental.VoxelLagAll, toolTip = "Spams voxel density updates at everyone to force mesh rebuilds. Needs master + voxel map."},

                new Module { name = "Safe Restart Game", enableMethod =() => { Experimental.restartDelay = Time.time; Experimental.restartIndex = 0; }, method = Experimental.SafeRestartGame, toolTip = "Restarts Gorilla Tag, saving room and position data.", legal = true},

                new Module { name = "Fix Broken Buttons", method = Experimental.FixDuplicateButtons, isTogglable = false, toolTip = "Fixes any duplicate or broken buttons.", legal = true},

                new Module { name = "Get Sound Data", method = Experimental.DumpSoundData, isTogglable = false, toolTip = "Dumps the hand tap sounds to a file.", legal = true},
                new Module { name = "Get Cosmetic Data", method = Cosmetics.DumpCosmeticData, isTogglable = false, toolTip = "Dumps the cosmetics and their data to a file.", legal = true},
                new Module { name = "Get Decryptable Cosmetic Data", method = Cosmetics.DecryptableCosmeticData, isTogglable = false, toolTip = "Dumps the cosmetics and their data to a easily decryptable file for databases.", legal = true},
                new Module { name = "Get RPC Data", method = Experimental.DumpRPCData, isTogglable = false, toolTip = "Dumps the data of every RPC to a file.", legal = true},

                new Module { name = "Copy Custom Gamemode Script", method = Experimental.CopyCustomGamemodeScript, isTogglable = false, toolTip = "Copies the Lua script source code of the current custom map being played."},
                new Module { name = "Copy Custom Map ID", method = Experimental.CopyCustomMapID, isTogglable = false, toolTip = "Copies the map ID of the current custom map being played."},

                new Module { name = "Better FPS Boost", enableMethod = Experimental.BetterFPSBoost, disableMethod = Experimental.DisableBetterFPSBoost, toolTip = "Makes everything one color, boosting your FPS."},
            },

            ["Safety Settings"] = new[]
            {
                new Module { name = "Exit Safety Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings menu.", legal = true},

                ButtonHelper.Create("Change Anti Report Distance", () => Safety.AntiReportRangeNames, Safety.antiReportRangeIndex, Safety.ApplyAntiReportRange, "Changes the distance threshold for the anti report mods."),
                ButtonHelper.CreateNumeric("Change FPS Spoof Value", 1, 120, 90, v => PlayerStats.FPS = (short)v, v => v.ToString(), toolTip: "Changes the target FPS for the FPS Spoof mod."),
                ButtonHelper.CreateNumeric("Change Target FPS Spoof Value", 1, 120, 90, v => PlayerStats.TargetFPS = (short)v, v => v.ToString(), toolTip: "Changes the target FPS used by the FPS Spoof mod."),
                ButtonHelper.CreateNumeric("Change Ping Spoof Value", 1, 100, 90, v => Safety.pingSpoofValue = v*100, v => (v*100).ToString(), toolTip: "Changes the target ping for the Ping Spoof mod."),

                new Module { name = "Hide Anti Cheat Report Reasons", enableMethod =() => SendReport.AntiCheatReasonHide = true, disableMethod =() => SendReport.AntiCheatReasonHide = false, toolTip = "Hides the reason for Show Anti Cheat Reports."},

                new Module { name = "Visualize Anti Report", method = Safety.VisualizeAntiReport, toolTip = "Visualizes the distance threshold for the anti report mods."},
                new Module { name = "Smart Anti Report", enableMethod = Safety.EnableSmartAntiReport, disableMethod = Safety.DisableSmartAntiReport, toolTip = "Makes the anti report mods only activate in non-modded public lobbies."},
                new Module { name = "Remember Reporters", method = Safety.FlagKnownReporters, enableMethod =() => Safety.rememberReporters = true, disableMethod =() => { Safety.rememberReporters = false; Safety.ClearReporterFlags(); }, toolTip = "Remembers who the anti report mods catch. When they are in a room again, their name turns red and you get a warning." },
                new Module { name = "Anti Mute Button", enableMethod =() => Safety.antiMute = true, disableMethod =() => Safety.antiMute = false, toolTip = "Includes the mute button with the anti report mods." },
                new Module { name = "Anti Force Friend", enableMethod =() => iiMenu.Patches.Safety.AntiForceFriend.enabled = true, disableMethod =() => iiMenu.Patches.Safety.AntiForceFriend.enabled = false, toolTip = "Prevents modders from instantly friending you through the friend machine without your consent." }
            },

            ["Temporary Category"] = new Module[] { },

            ["Replay Category"] = new[]
            {
                new Module { name = "Clip Recorder", enableMethod = Libraries.Core.Replays.StartRecording, postMethod = Libraries.Core.Replays.RecordUpdate, disableMethod = Libraries.Core.Replays.StopRecording, toolTip = "Records the room. Click your <color=green>right joystick</color> to save the last moments as a replay.", legal = true},
                ButtonHelper.CreateNumeric("Change Clip Length", 3, 12, 6, v => Libraries.Core.Replays.clipLength = v * 5, v => $"{v * 5}s", "Changes how many seconds a clip saves."),
            },

            ["Camera Category"] = new[]
            {
                new Module { name = "Exit Camera Tools", method =() => CurrentCategoryName = "Important Mods", isTogglable = false, toolTip = "Returns you back to the important mods.", legal = true},

                new Module { name = "Camera Paths", method = CameraPaths.OpenPage, isTogglable = false, toolTip = "Opens the camera paths. Drop points for the casting camera and let it fly through them, also during a replay.", legal = true},
                new Module { name = "Video Export", aliases = new[] { "Save Replay As Video", "MP4", "Render Replay", "Record Video" }, method =() => CurrentCategoryName = "Video Export Category", isTogglable = false, toolTip = "Opens the video export. Save a replay or a camera path as a video.", legal = true},
                new Module { name = "Take Photo", aliases = new[] { "Screenshot", "Selfie Timer" }, method = CameraPhotos.Take, isTogglable = false, toolTip = "Saves a photo from the camera on your computer's screen. Press it again to stop the timer.", legal = true},
                ButtonHelper.Create("Change Photo Timer", () => CameraPhotos.TimerNames, 0, v => CameraPhotos.timer = v, "Changes how long the camera waits before it takes a photo.", legal: true),
                new Module { name = "Open Photos Folder", method = CameraPhotos.OpenFolder, isTogglable = false, toolTip = "Opens the folder your photos are saved in.", legal = true},

                new Module { name = "Tripod View", method =() => Casting.Open(Casting.View.Tripod), isTogglable = false, toolTip = "Leaves the casting camera where it is, and turns it to follow the player you are watching.", legal = true},
                new Module { name = "Drone View", aliases = new[] { "FPV Drone" }, method =() => Casting.Open(Casting.View.Drone), isTogglable = false, toolTip = "Flies the casting camera like a small drone. Use WASD, Space, Ctrl and the arrow keys, a gamepad, or your VR joysticks if you turn that on.", legal = true},
                new Module { name = "Third Person View", method =() => Casting.Open(Casting.View.ThirdPerson), isTogglable = false, toolTip = "Puts the casting camera behind the player you are watching.", legal = true},
                new Module { name = "Watch Next Player", method =() => { if (Casting.Open()) Casting.Cycle(1); }, isTogglable = false, toolTip = "Moves the casting camera to the next player.", legal = true},
                new Module { name = "Auto Director", aliases = new[] { "Auto Casting", "Auto Spectate" }, enableMethod =() => AutoDirector.enabled = true, disableMethod =() => AutoDirector.enabled = false, toolTip = "Picks who the Casting Mod watches for you, like someone who is about to get tagged.", legal = true},
                ButtonHelper.CreateNumeric("Change Director Shot Length", 2, 15, 4, v => AutoDirector.shortestShot = v, v => $"{v}s", "Changes how long the auto director stays on a player at least.", legal: true),

                new Module { name = "Drone VR Joysticks", enableMethod =() => DroneCamera.vrSticks = true, disableMethod =() => DroneCamera.vrSticks = false, toolTip = "Flies the drone with your VR joysticks. Left climbs and turns, right leans. You can't turn with your joystick while the drone is flying.", legal = true},
                ButtonHelper.CreateNumeric("Change Drone Speed", 3, 30, 10, v => DroneCamera.speed = v, v => v.ToString(), "Changes how fast the drone flies.", legal: true),
                ButtonHelper.CreateNumeric("Change Drone Camera Tilt", 0, 9, 3, v => DroneCamera.cameraTilt = v * 5, v => (v * 5).ToString(), "Changes how far up the camera on the drone looks.", legal: true),

                ButtonHelper.Create("Change Camera Frame", () => CameraFrame.Names, 0, v => CameraFrame.mode = v, "Changes the shape of the picture on your computer's screen for the Camera Mod, Casting Mod and First Person Camera. 9:16 is for TikTok and Shorts.", legal: true),
                new Module { name = "Resize Window To Frame", enableMethod =() => CameraFrame.resizeWindow = true, disableMethod =() => CameraFrame.resizeWindow = false, toolTip = "Changes the size of the game's window to the camera frame instead of adding black bars.", legal = true},

                new Module { name = "Green Screen", aliases = new[] { "Chroma Key" }, enableMethod = GreenScreen.Enable, method = GreenScreen.Update, disableMethod = GreenScreen.Disable, toolTip = "Shows only players on a flat color on your computer's screen. Your headset stays the same.", legal = true},
                ButtonHelper.Create("Change Green Screen Players", () => GreenScreen.WhoNames, 0, v => GreenScreen.who = v, "Changes who is in front of the green screen.", legal: true),
                ButtonHelper.Create("Change Green Screen Color", () => GreenScreen.ColorNames, 0, v => GreenScreen.color = v, "Changes the color of the green screen.", legal: true),
            },

            ["Video Export Category"] = new[]
            {
                new Module { name = "Exit Video Export", method =() => CurrentCategoryName = "Camera Category", isTogglable = false, toolTip = "Returns you back to the camera tools.", legal = true},

                new Module { name = "Export Video", aliases = new[] { "Save Video", "MP4", "Render Replay", "Record Video" }, enableMethod = VideoExport.Begin, disableMethod = VideoExport.Cancel, excludeFromSave = true, toolTip = "Saves the replay you are playing, or your camera path, as a smooth video on your computer. Turn it off to stop.", legal = true},
                new Module { name = "Open Videos Folder", method = VideoExport.OpenFolder, isTogglable = false, toolTip = "Opens the folder your videos are saved in.", legal = true},
                new Module { name = "Choose Replay", method = Libraries.Core.Replays.OpenReplays, isTogglable = false, toolTip = "Opens your saved replays. Play the one you want to export.", legal = true},

                new Module { name = "Set Export Start", method =() => VideoExport.SetRange(false), isTogglable = false, toolTip = "Starts the video at the moment the replay is at now.", legal = true},
                new Module { name = "Set Export End", method =() => VideoExport.SetRange(true), isTogglable = false, toolTip = "Ends the video at the moment the replay is at now.", legal = true},
                new Module { name = "Export Whole Replay", method = VideoExport.ClearRange, isTogglable = false, toolTip = "Forgets the start and end you set.", legal = true},

                ButtonHelper.Create("Change Export Camera", () => VideoExport.ViewNames, 0, v => VideoExport.view = v, "Changes where the video is filmed from. Screen Camera is the camera on your computer's screen, so keep it still.", legal: true),
                ButtonHelper.Create("Change Export Player", VideoExport.PlayerNames, 0, VideoExport.PickPlayer, "Changes who the video follows. Play a replay first to see its players.", legal: true),
                ButtonHelper.Create("Change Video Resolution", () => VideoExport.SizeNames, 1, v => VideoExport.size = v, "Changes how sharp the video is. 4K needs a strong graphics card.", legal: true),
                ButtonHelper.Create("Change Video Frame Rate", () => VideoExport.RateNames, 1, v => VideoExport.rate = v, "Changes how many pictures a second the video has.", legal: true),
                ButtonHelper.Create("Change Video Shape", () => VideoExport.ShapeNames, 0, v => VideoExport.shape = v, "Changes the shape of the video. 9:16 is for TikTok and Shorts.", legal: true),
                ButtonHelper.Create("Change Video Quality", () => VideoExport.QualityNames, 1, v => VideoExport.quality = v, "Changes how good the video looks and how big the file gets.", legal: true),
                ButtonHelper.Create("Change Video Motion Blur", () => VideoExport.BlurNames, 0, v => VideoExport.blur = v, "Blurs fast movement like a real camera. Light takes 4 times as long and Smooth 8 times.", legal: true),

                new Module { name = "Export As Pictures", aliases = new[] { "PNG Sequence" }, enableMethod =() => VideoExport.pictures = true, disableMethod =() => VideoExport.pictures = false, toolTip = "Saves a folder with a picture for every frame instead of a video. This takes a lot of space.", legal = true},
                new Module { name = "Hide Names In Video", enableMethod =() => VideoExport.hideNames = true, disableMethod =() => VideoExport.hideNames = false, toolTip = "Leaves the names on players out of the video.", legal = true},
                new Module { name = "Show Menu In Video", enableMethod =() => VideoExport.showMenu = true, disableMethod =() => VideoExport.showMenu = false, toolTip = "Keeps your menu and notifications in the video.", legal = true},
                new Module { name = "Disable Video Sound", enableMethod =() => VideoExport.noSound = true, disableMethod =() => VideoExport.noSound = false, toolTip = "Leaves the voices and hand sounds out of the video.", legal = true},
                new Module { name = "Disable Hardware Encoding", enableMethod =() => VideoExport.software = true, disableMethod =() => VideoExport.software = false, toolTip = "Makes the video with your processor instead of your graphics card. Use this if your headset stutters while exporting.", legal = true},
            },

            ["Camera Path Category"] = new[]
            {
                new Module { name = "Exit Camera Paths", method =() => CurrentCategoryName = "Camera Category", isTogglable = false, toolTip = "Returns you back to the camera tools.", legal = true},

                new Module { name = "Drop Path Point", method = CameraPaths.Drop, isTogglable = false, toolTip = "Adds a point where the casting camera is now. Use Hand Cam or First Person to place it yourself.", legal = true},
                new Module { name = "Play Path", method = CameraPaths.Play, isTogglable = false, toolTip = "Flies the casting camera through the points.", legal = true},
                new Module { name = "Stop Path", method = CameraPaths.Stop, isTogglable = false, toolTip = "Stops the path and goes back to the view from before.", legal = true},
                new Module { name = "Play Path With Replay", enableMethod =() => CameraPaths.withReplay = true, disableMethod =() => CameraPaths.withReplay = false, toolTip = "Keeps the path in time with the replay. A point you drop during a replay belongs to that moment of it.", legal = true},
                new Module { name = "Open Replays", method = Libraries.Core.Replays.OpenReplays, isTogglable = false, toolTip = "Opens your saved replays.", legal = true},

                new Module { name = "Next Path Point", method =() => CameraPaths.Select(1), isTogglable = false, toolTip = "Picks the next point. The picked point is green.", legal = true},
                new Module { name = "Previous Path Point", method =() => CameraPaths.Select(-1), isTogglable = false, toolTip = "Picks the point before.", legal = true},
                new Module { name = "Replace Path Point", method = CameraPaths.Replace, isTogglable = false, toolTip = "Moves the picked point to where the casting camera is now.", legal = true},
                new Module { name = "Delete Path Point", method = CameraPaths.Delete, isTogglable = false, toolTip = "Removes the picked point.", legal = true},
                new Module { name = "Clear Path Points", method = CameraPaths.Clear, isTogglable = false, toolTip = "Removes all points. Saved paths stay.", legal = true},

                new Module { name = "Loop Path", enableMethod =() => CameraPaths.loop = true, disableMethod =() => CameraPaths.loop = false, toolTip = "Flies from the last point back to the first and keeps going.", legal = true},
                new Module { name = "Disable Smooth Path Ends", enableMethod =() => CameraPaths.ease = false, disableMethod =() => CameraPaths.ease = true, toolTip = "Starts and stops the path at full speed instead of speeding up and slowing down.", legal = true},
                ButtonHelper.CreateNumeric("Change Path Speed", 0, 8, 4, v => CameraPaths.speed = v, v => $"{CameraPaths.Speeds[v]}x", "Changes how fast paths play. A path that plays with a replay uses the speed of the replay.", legal: true),
                ButtonHelper.CreateNumeric("Change Path Point Time", 1, 15, 3, v => CameraPaths.gap = v, v => $"{v}s", "Changes how many seconds a new point comes after the last one.", legal: true),
                new Module { name = "Set Path Length", method = CameraPaths.AskLength, isTogglable = false, toolTip = "Changes how many seconds the whole path takes.", legal = true},
                new Module { name = "Even Out Path Speed", method = CameraPaths.EvenOut, isTogglable = false, toolTip = "Changes the times of the points so the camera keeps about the same speed.", legal = true},
                new Module { name = "Show Path On Screen", enableMethod =() => CameraPaths.showOnScreen = true, disableMethod =() => CameraPaths.showOnScreen = false, toolTip = "Also shows the points on your computer's screen while the path is not playing.", legal = true},

                new Module { name = "Save Camera Path", method = CameraPaths.AskSave, isTogglable = false, toolTip = "Saves the points under a name.", legal = true},
                new Module { name = "Delete Camera Path", method = CameraPaths.AskDeleteSaved, isTogglable = false, toolTip = "Deletes the saved path you loaded.", legal = true},
                new Module { name = "Open Camera Paths Folder", method = CameraPaths.OpenFolder, isTogglable = false, toolTip = "Opens the folder your camera paths are saved in.", legal = true},
            },

            ["Trial Category"] = new[]
            {
                new Module { name = "Exit Trials", method =() => CurrentCategoryName = "Movement Mods", isTogglable = false, toolTip = "Returns you back to the movement mods.", legal = true},

                new Module { name = "Restart Trial", method = Trials.Restart, isTogglable = false, toolTip = "Brings you back to the start of the trial you are running.", legal = true},
                new Module { name = "Stop Trial", method = Trials.Stop, isTogglable = false, toolTip = "Stops the trial you are running.", legal = true},

                ButtonHelper.Create("Change Trial Ghost", () => new[] { "My Best", "Fastest In Room", "Shared File", "Off" }, 0, Trials.SetGhost, "Changes who you race against. Shared files go in the Shared Ghosts folder.", legal: true),
                new Module { name = "Disable Ghost Sharing", enableMethod =() => TrialNet.shareGhosts = false, disableMethod =() => TrialNet.shareGhosts = true, toolTip = "Stops others in the room from racing your ghost.", legal = true},
                new Module { name = "Friends Only Trials", enableMethod =() => TrialNet.FriendsOnly = true, disableMethod =() => TrialNet.FriendsOnly = false, toolTip = "Only shares your times with your friends, and only shows you theirs.", legal = true},
                new Module { name = "Disable Trial Teleport", enableMethod =() => Trials.teleport = false, disableMethod =() => Trials.teleport = true, toolTip = "Starting over no longer teleports you to the start."},
                new Module { name = "Disable Trial Sounds", enableMethod =() => TrialView.sounds = false, disableMethod =() => TrialView.sounds = true, toolTip = "Turns off the sounds of the trials.", legal = true},
                ButtonHelper.Create("Change Trial Timer Height", () => new[] { "Bottom", "Low", "Top" }, 1, v => TrialView.hudHeight = v, "Changes where the time is on your screen.", legal: true),

                new Module { name = "Trial Editor", aliases = new[] { "Course Editor", "Checkpoint Editor" }, enableMethod = TrialEditor.Enable, method = TrialEditor.Update, disableMethod = TrialEditor.Disable, toolTip = "Make your own trial with your right hand. <color=green>Trigger</color> places, <color=green>grip</color> moves and turns, also holding <color=green>left grip</color> resizes, <color=green>A</color> deletes.", excludeFromSave = true, legal = true},
                new Module { name = "Place Trial Checkpoint", method = TrialEditor.PlaceHere, isTogglable = false, toolTip = "Places a checkpoint where you are. The first is the start, the last is the finish.", legal = true},
                new Module { name = "Move Trial Checkpoint", method = TrialEditor.MoveHere, isTogglable = false, toolTip = "Moves the picked checkpoint to where you are. The picked one is white.", legal = true},
                new Module { name = "Delete Trial Checkpoint", method = TrialEditor.Delete, isTogglable = false, toolTip = "Removes the picked checkpoint.", legal = true},
                new Module { name = "Next Trial Checkpoint", method =() => TrialEditor.Select(1), isTogglable = false, toolTip = "Picks the next checkpoint.", legal = true},
                new Module { name = "Previous Trial Checkpoint", method =() => TrialEditor.Select(-1), isTogglable = false, toolTip = "Picks the checkpoint before.", legal = true},
                ButtonHelper.Create("Change Checkpoint Size", () => TrialEditor.SizeNames, 1, TrialEditor.SetSize, "Changes the size of the picked checkpoint and the next ones.", legal: true),
                ButtonHelper.Create("Change Checkpoint Touch", () => TrialEditor.TouchNames, 0, TrialEditor.SetTouch, "Changes what has to touch the picked checkpoint and the next ones.", legal: true),
                new Module { name = "Change Trial Difficulty", method = TrialEditor.CycleDifficulty, isTogglable = false, toolTip = "Changes the difficulty of the trial in the editor.", legal = true},
                new Module { name = "Test Trial", method = TrialEditor.Test, isTogglable = false, toolTip = "Runs the trial in the editor. Your time sets the medals.", legal = true},
                new Module { name = "Set Trial Medals", method = TrialEditor.AskMedals, isTogglable = false, toolTip = "Changes the medal times of the trial in the editor.", legal = true},
                new Module { name = "Save Trial", method = TrialEditor.AskSave, isTogglable = false, toolTip = "Names and saves the trial in the editor.", legal = true},
                new Module { name = "Clear Trial Editor", method = TrialEditor.AskClear, isTogglable = false, toolTip = "Removes all checkpoints in the editor.", legal = true},

                new Module { name = "Import Trial", method = Trials.Import, isTogglable = false, toolTip = "Adds the trial you copied as text.", legal = true},
                new Module { name = "Reload Trials", method = Trials.Reload, isTogglable = false, toolTip = "Reads the trials folder again.", legal = true},
                new Module { name = "Open Trials Folder", method = Trials.OpenFolder, isTogglable = false, toolTip = "Opens the folder with your trials and ghosts.", legal = true},
            },

            ["Trial Course Category"] = new Module[] { },

            ["Soundboard Settings"] = new[]
            {
                new Module { name = "Exit Soundboard Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings menu.", legal = true},

                new Module { name = "Legacy Soundboard", enableMethod =() => { Soundboard.LegacySoundboard = true; Soundboard.CachedButtons.Clear(); } , disableMethod =() => { Soundboard.LegacySoundboard = false; Soundboard.CachedButtons.Clear(); }, toolTip = "Enables the legacy soundboard system."},
                new Module { name = "Loop Sounds", enableMethod =() => Soundboard.LoopAudio = true, disableMethod =() => Soundboard.LoopAudio = false, toolTip = "Makes sounds loop forever until stopped."},
                new Module { name = "Overlap Sounds", enableMethod =() => Soundboard.OverlapAudio = true, disableMethod =() => Soundboard.OverlapAudio = false, toolTip = "Makes it so you can play sounds over and over again, making them overlap eachother."},
                ButtonHelper.Create("Sound Bindings", () => Soundboard.BindModeNames, Soundboard.BindMode, Soundboard.ApplySoundBindings, "Changes the button used to play sounds on the soundboard."),
                ButtonHelper.CreateNumeric("Change Soundboard Volume", 0, 100, Mathf.RoundToInt(Fun.soundboardVolumeIndex / 0.05f), Fun.ApplySoundboardVolume, v => (v * 0.05f).ToString(), "Changes the volume of your sounds.", overlapText: "Change Default Soundboard Volume"),

                ButtonHelper.CreateNumeric("Change Soundboard Speed", 0, 100, Mathf.RoundToInt(Fun.soundboardSpeedIndex / 0.05f), Fun.ApplySoundboardSpeed, v => (v * 0.05f).ToString(), "Changes the speed of your sounds.", overlapText: "Change Default Soundboard Speed"),
                new Module { name = "Disable Local Soundboard", enableMethod =() => Soundboard.disableLocalSoundboard = true, disableMethod =()=> Soundboard.disableLocalSoundboard = false, toolTip = "Decides if you should hear your own soundboards or not." },
            },

            ["Overpowered Settings"] = new[]
            {
                new Module { name = "Exit Overpowered Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings menu."},

                new Module { name = Movement.GraphicPunch, enableMethod = Movement.PreloadPunchSounds, toolTip = "Spawns blood projectiles when hitting other players with the allowed punch mods. With Punch Mod you bleed when you get hit, with a punch sound that gets more brutal the harder the hit is. Everyone sees the blood and hears the sound through your microphone."},

                new Module { name = "No Freeze Za Warudo", toolTip = "Disables the freezing on the \"Za Warudo\" mod, turning it into a fun mod." },
                new Module { name = "Disable Networked Za Warudo Sounds", toolTip = "Stops the sounds of Za Warudo from being sent through your microphone to other players."},
                //new ButtonInfo { name = "Legacy Kick Freeze", enableMethod =() => Overpowered.legacyKickFreeze = true, disableMethod =() => Overpowered.legacyKickFreeze = false, toolTip = "Makes call overflow related kick methods freeze the rig instead of putting it in the low event state." },

                ButtonHelper.Create("Change Lag Power", () => Overpowered.LagPowerNames, Overpowered.lagIndex, Overpowered.ApplyLagPower, "Changes the power of the lag mods."),
                ButtonHelper.Create("Change Lag Type", () => Overpowered.LagTypeNames, Overpowered.lagTypeIndex, Overpowered.ApplyLagType, "Changes the method used to lag players."),
                ButtonHelper.Create("Change Crash Type", () => Overpowered.CrashTypeNames, Overpowered.crashTypeIndex, Overpowered.ApplyCrashType, "Changes the method used to crash players."),

                ButtonHelper.Create("Master Visualization Type", () => Overpowered.VisualizationTypeNames, Overpowered.masterVisualizationType, Overpowered.ApplyMasterVisualizationType, "Changes the indicator placed on the master client for mods that show one."),


                new Module { name = "Unlock on Crash", toolTip = "Unlocks the room when crashing someone. This makes the mod more powerful." },
                new Module { name = "Kick to Public", enableMethod =() => Overpowered.kickToPublic = true, disableMethod =() => Overpowered.kickToPublic = false, toolTip = "Makes the kick mods send the user to a public lobby. This allows for chaining of commands." },
                new Module { name = "Kick to Modded", enableMethod =() => Overpowered.kickToModded = true, disableMethod =() => Overpowered.kickToModded = false, toolTip = "Makes the kick mods send the user to a modded lobby. This allows for detected mods to be ran." },
                new Module { name = "Kick to Specific Room", enableMethod = Overpowered.KickToSpecificRoom, disableMethod =() => Overpowered.specificRoom = null, toolTip = "Makes the kick mods send the user to the specific room of your choice." },
                new Module { name = "Rejoin on Kick", enableMethod =() => Overpowered.rejoinOnKick = true, disableMethod =() => Overpowered.rejoinOnKick = false, toolTip = "Makes room based kick mods join the room you kicked the target in once they have been kicked." },
                new Module { name = "Fast Kick", enableMethod =() => Overpowered.instantCreate = true, disableMethod =() => Overpowered.instantCreate = false, toolTip = "Instantly creates a room instead of checking if one already exists." },
                new Module { name = "Kick Fix", enableMethod =() => EntityJoining.enabled = true, disableMethod =() => EntityJoining.enabled = false, toolTip = "Stops the super infection, virtual stump, and other kick mods from breaking." },
            },

            ["Keybind Settings"] = new[]
            {
                new Module { name = "Exit Keybind Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings menu.", legal = true},

                new Module { name = "Non-Toggle Keybinds", enableMethod =() => ToggleBindings = false, disableMethod =() => ToggleBindings = true, toolTip = "Enables mods while holding down the button, instead of toggling them.", legal = true},
                new Module { name = "Overwrite Keybinds", enableMethod =() => OverwriteKeybinds = true, disableMethod =() => OverwriteKeybinds = false, toolTip = "Forces every button to be held down with keybinded mods.", legal = true},
                new Module { name = "Clear All Keybinds", method = Modules.Categories.Settings.ClearAllKeybinds, isTogglable = false, toolTip = "Enables mods while holding down the button, instead of toggling them.", legal = true},

                new Module { name = "Keybind A", enableMethod =() => Modules.Categories.Settings.StartBind("A"), disableMethod =() => IsBinding = false, toolTip = "Enables binding mode, letting you bind a mod to a button.", legal = true},
                new Module { name = "Keybind B", enableMethod =() => Modules.Categories.Settings.StartBind("B"), disableMethod =() => IsBinding = false, toolTip = "Enables binding mode, letting you bind a mod to a button.", legal = true},
                new Module { name = "Keybind X", enableMethod =() => Modules.Categories.Settings.StartBind("X"), disableMethod =() => IsBinding = false, toolTip = "Enables binding mode, letting you bind a mod to a button.", legal = true},
                new Module { name = "Keybind Y", enableMethod =() => Modules.Categories.Settings.StartBind("Y"), disableMethod =() => IsBinding = false, toolTip = "Enables binding mode, letting you bind a mod to a button.", legal = true},
                new Module { name = "Keybind Left Grip", enableMethod =() => Modules.Categories.Settings.StartBind("LG"), disableMethod =() => IsBinding = false, toolTip = "Enables binding mode, letting you bind a mod to a button.", legal = true},
                new Module { name = "Keybind Right Grip", enableMethod =() => Modules.Categories.Settings.StartBind("RG"), disableMethod =() => IsBinding = false, toolTip = "Enables binding mode, letting you bind a mod to a button.", legal = true},
                new Module { name = "Keybind Left Trigger", enableMethod =() => Modules.Categories.Settings.StartBind("LT"), disableMethod =() => IsBinding = false, toolTip = "Enables binding mode, letting you bind a mod to a button.", legal = true},
                new Module { name = "Keybind Right Trigger", enableMethod =() => Modules.Categories.Settings.StartBind("RT"), disableMethod =() => IsBinding = false, toolTip = "Enables binding mode, letting you bind a mod to a button.", legal = true},
                new Module { name = "Keybind Left Joystick", enableMethod =() => Modules.Categories.Settings.StartBind("LJ"), disableMethod =() => IsBinding = false, toolTip = "Enables binding mode, letting you bind a mod to a button.", legal = true},
                new Module { name = "Keybind Right Joystick", enableMethod =() => Modules.Categories.Settings.StartBind("RJ"), disableMethod =() => IsBinding = false, toolTip = "Enables binding mode, letting you bind a mod to a button.", legal = true},

                new Module { name = "Keybind Circle", enableMethod =() => Modules.Categories.Settings.StartBind("Circle"), disableMethod =() => IsBinding = false, toolTip = "Enables binding mode, letting you bind a mod to this for Hand Shortcuts.", legal = true},
                new Module { name = "Keybind Zigzag", enableMethod =() => Modules.Categories.Settings.StartBind("Zigzag"), disableMethod =() => IsBinding = false, toolTip = "Enables binding mode, letting you bind a mod to this for Hand Shortcuts.", legal = true},
                new Module { name = "Keybind Spiral", enableMethod =() => Modules.Categories.Settings.StartBind("Spiral"), disableMethod =() => IsBinding = false, toolTip = "Enables binding mode, letting you bind a mod to this for Hand Shortcuts.", legal = true},
                new Module { name = "Keybind Check Mark", enableMethod =() => Modules.Categories.Settings.StartBind("Check Mark"), disableMethod =() => IsBinding = false, toolTip = "Enables binding mode, letting you bind a mod to this for Hand Shortcuts.", legal = true},
                new Module { name = "Keybind Thumbs Up", enableMethod =() => Modules.Categories.Settings.StartBind("Thumbs Up"), disableMethod =() => IsBinding = false, toolTip = "Enables binding mode, letting you bind a mod to this for Hand Shortcuts.", legal = true},
                new Module { name = "Keybind Thumbs Down", enableMethod =() => Modules.Categories.Settings.StartBind("Thumbs Down"), disableMethod =() => IsBinding = false, toolTip = "Enables binding mode, letting you bind a mod to this for Hand Shortcuts.", legal = true},
                new Module { name = "Keybind Point Up", enableMethod =() => Modules.Categories.Settings.StartBind("Point Up"), disableMethod =() => IsBinding = false, toolTip = "Enables binding mode, letting you bind a mod to this for Hand Shortcuts.", legal = true},
            },

            ["Plugin Settings"] = new[]
            {
                new Module { name = "Exit Plugin Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings menu.", legal = true},
                new Module { name = "Reload Plugins", method = Plugins.ReloadPlugins, isTogglable = false, toolTip = "Reloads all of your plugins.", legal = true}
            },

            ["Script Settings"] = new[]
            {
                new Module { name = "Exit Script Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings menu.", legal = true},
                new Module { name = "Open Scripts Folder", method = Scripts.OpenFolder, isTogglable = false, toolTip = "Opens a folder containing all of your scripts.", legal = true},
                new Module { name = "Reload Scripts", method = Scripts.Load, isTogglable = false, toolTip = "Reloads all of your scripts.", legal = true},
                new Module { name = "Create Example Script", method = Scripts.CreateExample, isTogglable = false, toolTip = "Creates an example script json in your scripts folder.", legal = true}
            },

            ["Internal Photon Bots"] = new[]
            {
                new Module { name = "Exit Internal Photon Bots", method =() => CurrentCategoryName = "Movement Mods", isTogglable = false, toolTip = "Returns you back to the movement mods.", legal = true},
                new Module { name = "Enable Internal Photon Bots", method = PhotonBots.Tick, enableMethod = PhotonBots.Enable, disableMethod = PhotonBots.Disable, toolTip = "Turns on Internal Photon Bots. On your VR client this hosts the control socket, on a PC client it joins as a bot.", legal = true},
                new Module { name = "Internal Photon Bots Status", label = true, displayName = "Internal Photon Bots are off", legal = true},

                ButtonHelper.Create("Bot Mode", () => PhotonBots.ModeNames, PhotonBots.Mode, i => PhotonBots.Mode = i, "What the bots do around you: stay put, follow behind you, orbit you or walk towards you.", true),
                ButtonHelper.CreateNumeric("Bot Distance", 1, 20, PhotonBots.Radius, v => PhotonBots.Radius = v, v => v + "m", "How far from you the bots follow or orbit.", true),
                ButtonHelper.CreateNumeric("Bot Orbit Speed", 1, 20, PhotonBots.OrbitSpeed, v => PhotonBots.OrbitSpeed = v, null, "How fast the bots orbit you.", true),
                ButtonHelper.CreateNumeric("Bot Walk Speed", 1, 10, PhotonBots.WalkSpeed, v => PhotonBots.WalkSpeed = v, v => v + "m/s", "How fast the bots walk towards you.", true),
                new Module { name = "Bots Orbit Me", enableMethod =() => PhotonBots.Mode = 2, disableMethod =() => PhotonBots.Mode = 0, toolTip = "Makes the bots orbit around you.", legal = true },
                new Module { name = "Bots Mic Visualizer", aliases = new[] { "Bots Microphone Visualizer" }, enableMethod =() => PhotonBots.MicVisualizer = true, disableMethod =() => PhotonBots.MicVisualizer = false, toolTip = "The bots jump up and down with how loud you talk into your microphone.", legal = true },
                ButtonHelper.CreateNumeric("Bot Visualizer Strength", 1, 20, PhotonBots.VisualizerStrength, v => PhotonBots.VisualizerStrength = v, null, "How high the bots jump when you talk.", true),
                new Module { name = "Bots Grab And Throw", enableMethod =() => BotGrab.InternalGrab = true, disableMethod =() => BotGrab.InternalGrab = false, toolTip = "Hold grip next to one of the bots to pick it up and turn it with your hand, then let go to throw it. The throw physics are calculated on your client.", legal = true },
                ButtonHelper.CreateNumeric("Bot Throw Power", 1, 20, BotGrab.ThrowPower, v => BotGrab.ThrowPower = v, v => (v / 10f) + "x", "How hard the bots are thrown.", true),
                ButtonHelper.CreateNumeric("Bot Gravity", 1, 30, BotGrab.Gravity, v => BotGrab.Gravity = v, null, "How heavy the thrown bots are.", true),
                ButtonHelper.CreateNumeric("Bot Serialization Rate", 10, 30, PhotonBots.SerializationRate, v => PhotonBots.SerializationRate = v, v => v + "/s", "How many times per second the bot rigs are sent to other players.", true),
                new Module { name = "Bots Snappy Serialization", enableMethod =() => PhotonBots.SnappySerialization = true, disableMethod =() => PhotonBots.SnappySerialization = false, toolTip = "Makes the bots snap to their position instead of sliding. Sends each update 4 meters below, then at the real spot.", legal = true },
                new Module { name = "Bots Spin Bot", enableMethod =() => PhotonBots.SpinBot = true, disableMethod =() => PhotonBots.SpinBot = false, toolTip = "Makes the bot rigs spin around continuously.", legal = true },
                ButtonHelper.CreateNumeric("Bot Spin Speed", 1, 20, PhotonBots.SpinSpeed, v => PhotonBots.SpinSpeed = v, null, "How fast the bots spin.", true),

                new Module { name = "Bots Copy Microphone", enableMethod =() => PhotonBots.CopyMicrophone = true, disableMethod =() => PhotonBots.CopyMicrophone = false, toolTip = "The bots repeat what your microphone picks up.", legal = true},
                new Module { name = "Bots Play Soundboard", enableMethod =() => PhotonBots.PlaySoundboard = true, disableMethod =() => PhotonBots.PlaySoundboard = false, toolTip = "Sounds you play from the soundboard come out of the bots instead of out of you. Needs the menu's own microphone, not the legacy one.", legal = true},
                new Module { name = "Bots Spam Hand Taps", enableMethod =() => PhotonBots.SpamHandTaps = true, disableMethod =() => PhotonBots.SpamHandTaps = false, toolTip = "The bots spam hand taps with your selected Custom Sound ID.", legal = true },
                ButtonHelper.CreateNumeric("Bot Hand Tap Delay", 1, 30, PhotonBots.TapDelay, v => PhotonBots.TapDelay = v, v => (v / 10f) + "s", "How long each bot waits between hand taps. The game only takes one about every 0.3s from each player, so lower than that changes nothing.", true),
                new Module { name = "Bots Join Sound Spam", enableMethod =() => PhotonBots.JoinSoundSpam = true, disableMethod =() => PhotonBots.JoinSoundSpam = false, toolTip = "The bots take turns with you while you use a sound spammer.", legal = true },
                new Module { name = "Bots Take Turns", enableMethod =() => PhotonBots.TakeTurns = true, disableMethod =() => PhotonBots.TakeTurns = false, toolTip = "The bots take turns hand tapping instead of all going at once. 5 bots with a 0.5s delay give one every 0.1s.", legal = true },

                new Module { name = "Disable Bots Auto Join My Room", enableMethod =() => PhotonBots.AutoJoinRoom = false, disableMethod =() => PhotonBots.AutoJoinRoom = true, toolTip = "Stops the bots from joining whatever room you are in. They join your room by default.", legal = true},
                new Module { name = "Bots Join My Room", method = PhotonBots.JoinMyRoom, isTogglable = false, toolTip = "Sends the bots to your current room once.", legal = true},
                new Module { name = "Bots Sync Join My Room", method = PhotonBots.SyncJoinMyRoom, isTogglable = false, toolTip = "Every bot leaves its room right away, then they all join your room at the same moment.", legal = true},
                Movement.FortniteEmotes.Picker("Bot Emote", id => PhotonBots.Emote = id, "Which Fortnite emote the bots play: the one you selected in Fortnite Emotes, or their own. They always use traversal mode, so they keep moving while they emote."),
                new Module { name = "Bots Play Emote", method = PhotonBots.PlayEmote, isTogglable = false, toolTip = "Makes every bot play the selected emote.", legal = true},
                new Module { name = "Bots Stop Emote", method = PhotonBots.StopEmote, isTogglable = false, toolTip = "Makes every bot stop emoting.", legal = true},
                ButtonHelper.CreateNumeric("Bot Emote Volume", 0, 20, PhotonBots.EmoteVolume, v => PhotonBots.EmoteVolume = v, v => $"{v * 5}%", "How loud the emote audio of the bots is.", true),
                ButtonHelper.CreateNumeric("Bot Microphone Volume", 0, 20, PhotonBots.MicVolume, v => PhotonBots.MicVolume = v, v => $"{v * 10}%", "How loud your microphone is when the bots repeat it.", true),

                new Module { name = "Bots Spaz Arms", enableMethod =() => PhotonBots.SpazArms = true, disableMethod =() => PhotonBots.SpazArms = false, toolTip = "The arms of the bots spaz out everywhere.", legal = true},
                new Module { name = "Bots Spaz Rig", enableMethod =() => PhotonBots.SpazRig = true, disableMethod =() => PhotonBots.SpazRig = false, toolTip = "The whole rigs of the bots spaz out.", legal = true},
                new Module { name = "Bots Jumpscare Me", enableMethod =() => PhotonBots.JumpscareMe = true, disableMethod =() => PhotonBots.JumpscareMe = false, toolTip = "The bots put their faces right up in yours.", legal = true},
                new Module { name = "Bots Teleport To Me", method = PhotonBots.TeleportBotsToMe, isTogglable = false, toolTip = "Teleports every bot to you.", legal = true},

                new Module { name = "Disable Bot Low Power Mode", enableMethod =() => PhotonBots.LowPowerBots = false, disableMethod =() => PhotonBots.LowPowerBots = true, toolTip = "On the bot clients: stops the lowest graphics quality, no rendering and no game audio. Low power mode is on by default so many bots can run on one machine.", legal = true},
                new Module { name = "Disable Bot 30 FPS Limit", enableMethod =() => PhotonBots.LimitBotFps = false, disableMethod =() => PhotonBots.LimitBotFps = true, toolTip = "On the bot clients: removes the 30 FPS lock. The lock is on by default.", legal = true},
                new Module { name = "Bots Leave Room", method = PhotonBots.DisconnectBots, isTogglable = false, toolTip = "Makes the bots leave their room.", legal = true},
            },

            ["External Photon Bots"] = new[]
            {
                new Module { name = "Exit External Photon Bots", method =() => CurrentCategoryName = "Movement Mods", isTogglable = false, toolTip = "Returns you back to the movement mods.", legal = true},

                new Module { name = "Enable External Photon Bots", method = ExternalPhotonBots.Tick, enableMethod = ExternalPhotonBots.Enable, disableMethod = ExternalPhotonBots.Disable, toolTip = "Runs real external bot clients through the full auth chain. Accounts go in iisStupidMenu/PhotonBots/External/Accounts.", legal = true},
                new Module { name = "External Photon Bots Status", label = true, displayName = "External Photon Bots are off", legal = true},

                new Module { name = "External Bot Room", method =() => Prompt("What room should the bots join? Leave blank to use current room.", true, ("Done", () => ExternalPhotonBots.Room = keyboardInput.IsNullOrEmpty() ? (ExternalPhotonBots.JoinMyRoom ? "" : Core.Networking.RoomName) : keyboardInput), ("Cancel", null)), isTogglable = false, toolTip = "The room the external bots join instead of yours. Leave blank to follow you again. Case sensitive.", legal = true},
                new Module { name = "External Bot Nickname", method =() => Prompt("Bot nickname? Use {RAND(4)} for random letters, one roll per bot.", true, ("Done", () => { ExternalPhotonBots.Nickname = keyboardInput; ExternalPhotonBots.RefreshAppearance(); }), ("Cancel", null)), isTogglable = false, toolTip = "Nickname template for the bots. {RAND(n)} gives each bot n random uppercase letters.", legal = true},
                ButtonHelper.CreateNumeric("External Bot Count", 1, 20, ExternalPhotonBots.BotCount, v => ExternalPhotonBots.BotCount = v, v => v + " bot" + (v == 1 ? "" : "s"), "How many bots join the room. With Phantom accounts on, this is capped at your plan amount.", true),
                new Module { name = "Use Phantom Accounts", enableMethod =() => { ExternalPhotonBots.UsePhantom = true; ExternalPhotonBots.LoadPhantomToken(); }, disableMethod =() => ExternalPhotonBots.UsePhantom = false, toolTip = "Runs the external bots on pooled accounts from your Phantom plan instead of your own account files. Link your Phantom account first."},
                new Module { name = "Link Phantom Account", method = ExternalPhotonBots.LinkPhantom, isTogglable = false, toolTip = "Shows a code to enter on your Phantom dashboard (phantomalts.site) so the bots can use your plan's accounts."},
                ButtonHelper.Create("External Bot Region", () => ExternalPhotonBots.RegionNames, ExternalPhotonBots.Region, i => ExternalPhotonBots.Region = i, "Which region the bots join. Auto walks us, usw, eu like the game does.", true),

                new Module { name = "Disable External Bots Join My Room", enableMethod =() => ExternalPhotonBots.JoinMyRoom = false, disableMethod =() => ExternalPhotonBots.JoinMyRoom = true, toolTip = "Makes the bots join the configured room instead of whatever room you are in. They join your room by default.", legal = true},

                ButtonHelper.Create("External Bot Mode", () => ExternalPhotonBots.ModeNames, ExternalPhotonBots.Mode, i => ExternalPhotonBots.Mode = i, "What the bots do around you: stay put, follow behind you, orbit you or walk towards you.", true),
                ButtonHelper.CreateNumeric("External Bot Distance", 1, 20, ExternalPhotonBots.Radius, v => ExternalPhotonBots.Radius = v, v => v + "m", "How far from you the bots follow or orbit.", true),
                ButtonHelper.CreateNumeric("External Bot Orbit Speed", 1, 20, ExternalPhotonBots.OrbitSpeed, v => ExternalPhotonBots.OrbitSpeed = v, null, "How fast the bots orbit you.", true),
                ButtonHelper.CreateNumeric("External Bot Swarm Range", 1, 100, ExternalPhotonBots.SwarmRange, v => ExternalPhotonBots.SwarmRange = v, v => v + "m", "How far the bots scatter from you in Swarm mode."),
                ButtonHelper.CreateNumeric("External Bot Walk Speed", 1, 10, ExternalPhotonBots.WalkSpeed, v => ExternalPhotonBots.WalkSpeed = v, v => v + "m/s", "How fast the bots walk towards you.", true),
                new Module { name = "External Bots Copy Microphone", enableMethod =() => ExternalPhotonBots.CopyMicrophone = true, disableMethod =() => ExternalPhotonBots.CopyMicrophone = false, toolTip = "The external bots repeat what your microphone picks up.", legal = true },
                new Module { name = "External Bots Play Soundboard", enableMethod =() => ExternalPhotonBots.PlaySoundboard = true, disableMethod =() => ExternalPhotonBots.PlaySoundboard = false, toolTip = "Sounds you play from the soundboard come out of the external bots instead of out of you. Needs the menu's own microphone, not the legacy one.", legal = true },
                new Module { name = "External Bots High Quality Microphone", enableMethod =() => ExternalPhotonBots.HighQualityMicrophone = true, disableMethod =() => ExternalPhotonBots.HighQualityMicrophone = false, toolTip = "Makes the microphone the external bots repeat high quality: 30k bitrate at a 24k sampling rate, like the High Quality Microphone mod.", legal = true },
                new Module { name = "External Bots Mic Visualizer", aliases = new[] { "External Bots Microphone Visualizer" }, enableMethod =() => ExternalPhotonBots.MicVisualizer = true, disableMethod =() => ExternalPhotonBots.MicVisualizer = false, toolTip = "The external bots jump up and down with how loud you talk into your microphone.", legal = true },
                ButtonHelper.CreateNumeric("External Bot Visualizer Strength", 1, 20, ExternalPhotonBots.VisualizerStrength, v => ExternalPhotonBots.VisualizerStrength = v, null, "How high the bots jump when you talk.", true),
                new Module { name = "External Bots Grab And Throw", enableMethod =() => BotGrab.ExternalGrab = true, disableMethod =() => BotGrab.ExternalGrab = false, toolTip = "Hold grip next to one of the external bots to pick it up and turn it with your hand, then let go to throw it. The throw physics are calculated on your client.", legal = true },
                ButtonHelper.CreateNumeric("External Bot Serialization Rate", 1, 30, ExternalPhotonBots.SerializationRate, v => ExternalPhotonBots.SerializationRate = v, v => v + "/s", "How many times per second the external bot rigs are sent to other players.", true),
                new Module { name = "External Bots Snappy Serialization", enableMethod =() => ExternalPhotonBots.SnappySerialization = true, disableMethod =() => ExternalPhotonBots.SnappySerialization = false, toolTip = "Makes the external bots snap to their position instead of sliding. Sends each update 4 meters below, then at the real spot.", legal = true },
                new Module { name = "External Bots Instant Teleport", enableMethod =() => ExternalPhotonBots.InstantTeleport = true, disableMethod =() => ExternalPhotonBots.InstantTeleport = false, toolTip = "Marks every update of the external bots as a teleport, so they jump to their new position instead of sliding there.", legal = true },
                ButtonHelper.Create("External Bot Ping & FPS", () => ExternalPhotonBots.StatsModeNames, ExternalPhotonBots.StatsMode, i => ExternalPhotonBots.StatsMode = i, "What ping and FPS the bots report in their body: match yours, all zero, or valid random values.", true),
                ButtonHelper.Create("External Bot Color", () => ExternalPhotonBots.ColorModeNames, ExternalPhotonBots.ColorMode, i => { ExternalPhotonBots.ColorMode = i; ExternalPhotonBots.RefreshAppearance(); }, "Bot color: default grey, copy your color, or spread across your enabled button theme gradient (one color per bot). Applies live to bots already in the room.", true),
                new Module { name = "External Bots Copy My Name", enableMethod =() => { ExternalPhotonBots.CopyMyName = true; ExternalPhotonBots.RefreshAppearance(); }, disableMethod =() => { ExternalPhotonBots.CopyMyName = false; ExternalPhotonBots.RefreshAppearance(); }, toolTip = "Makes the bots use your current in-game name. Otherwise they use the nickname template.", legal = true },
                new Module { name = "Refresh External Bot Appearance", method = ExternalPhotonBots.RefreshAppearance, isTogglable = false, toolTip = "Re-pushes the current bot color and name to bots already in the room, without re-joining.", legal = true },
                new Module { name = "External Bots Spin Bot", enableMethod =() => ExternalPhotonBots.SpinBot = true, disableMethod =() => ExternalPhotonBots.SpinBot = false, toolTip = "Makes the external bot rigs spin around continuously.", legal = true },
                ButtonHelper.CreateNumeric("External Bot Spin Speed", 1, 20, ExternalPhotonBots.SpinSpeed, v => ExternalPhotonBots.SpinSpeed = v, null, "How fast the external bots spin.", true),
                new Module { name = "External Bots Copy My Movement", enableMethod =() => { ExternalPhotonBots.CopyMovement = true; ExternalPhotonBots.CopyMovementTrail = false; }, disableMethod =() => ExternalPhotonBots.CopyMovement = false, toolTip = "Makes the external bots mirror your exact position and facing as you move.", legal = true },
                new Module { name = "External Bots Copy My Movement Trail", displayName = "External Bots Copy My Movement Delayed", enableMethod =() => { ExternalPhotonBots.CopyMovementTrail = true; ExternalPhotonBots.CopyMovement = false; }, disableMethod =() => ExternalPhotonBots.CopyMovementTrail = false, toolTip = "Makes the external bots copy your movement and your hands, each one with a longer delay than the last.", legal = true },
                ButtonHelper.CreateNumeric("External Bot Trail Spacing", 1, 20, ExternalPhotonBots.TrailDelay, v => ExternalPhotonBots.TrailDelay = v, v => $"{v * 100}ms", "How far apart in time each bot is behind the one before it in the trail.", true),
                new Module { name = "External Bots Hide Hands", enableMethod =() => ExternalPhotonBots.HideHands = true, disableMethod =() => ExternalPhotonBots.HideHands = false, toolTip = "Puts the hands of the external bots inside of their body.", legal = true },
                new Module { name = "External Bots Spam Hand Taps", enableMethod =() => ExternalPhotonBots.SpamHandTaps = true, disableMethod =() => ExternalPhotonBots.SpamHandTaps = false, toolTip = "The external bots spam hand taps with your selected Custom Sound ID.", legal = true },
                ButtonHelper.CreateNumeric("External Bot Hand Tap Delay", 1, 30, ExternalPhotonBots.TapDelay, v => ExternalPhotonBots.TapDelay = v, v => (v / 10f) + "s", "How long each external bot waits between hand taps. The game only takes one about every 0.3s from each player, so lower than that changes nothing.", true),
                new Module { name = "External Bots Join MIDI", enableMethod =() => MidiPlayer.externalBotsJoin = true, disableMethod =() => MidiPlayer.externalBotsJoin = false, toolTip = "The external bots play the MIDI Player notes that you can't send yourself. More bots means more notes at once.", legal = true },
                new Module { name = "External Bots Join Sound Spam", enableMethod =() => ExternalPhotonBots.JoinSoundSpam = true, disableMethod =() => ExternalPhotonBots.JoinSoundSpam = false, toolTip = "The external bots take turns with you while you use a sound spammer.", legal = true },
                new Module { name = "External Bots Take Turns", enableMethod =() => ExternalPhotonBots.TakeTurns = true, disableMethod =() => ExternalPhotonBots.TakeTurns = false, toolTip = "The external bots take turns hand tapping instead of all going at once. 5 bots with a 0.5s delay give one every 0.1s.", legal = true },
                new Module { name = "External Bots Human Rig", enableMethod =() => ExternalPhotonBots.HumanPairs = true, disableMethod =() => ExternalPhotonBots.HumanPairs = false, toolTip = "Every other external bot becomes the legs of the one before it, so two bots make one person.", legal = true },
                Movement.FortniteEmotes.Picker("External Bot Emote", id => ExternalPhotonBots.Emote = id, "Which Fortnite emote the external bots play: the one you selected in Fortnite Emotes, or their own."),
                new Module { name = "External Bots Play Emote", method = ExternalPhotonBots.PlayEmote, isTogglable = false, toolTip = "Makes every external bot play the selected emote with its sound.", legal = true},
                new Module { name = "External Bots Stop Emote", method = ExternalPhotonBots.StopEmote, isTogglable = false, toolTip = "Makes every external bot stop emoting.", legal = true},
                ButtonHelper.CreateNumeric("External Bot Emote Volume", 0, 20, ExternalPhotonBots.EmoteVolume, ExternalPhotonBots.SetEmoteVolume, v => $"{v * 5}%", "How loud the emote audio of the external bots is.", true),
                new Module { name = "Teleport External Bots To Me", method = ExternalPhotonBots.TeleportBotsToMe, isTogglable = false, toolTip = "Snaps all of the external bots to your position at once.", legal = true },

                new Module { name = "Restart External Bot Engine", method = ExternalPhotonBots.RestartEngine, isTogglable = false, toolTip = "Kills and relaunches the node engine, for example after adding accounts to the Accounts folder.", legal = true},
                new Module { name = "Open External Bots Accounts Folder", method = ExternalPhotonBots.OpenAccountsFolder, isTogglable = false, toolTip = "Opens the folder where you drop bot account files.", legal = true},
                new Module { name = "Reload External Bots Accounts", method = ExternalPhotonBots.ReloadAccounts, isTogglable = false, toolTip = "Restarts the engine so it picks up accounts you added or removed.", legal = true},
                new Module { name = "External Bots Leave Room", method = ExternalPhotonBots.Disable, isTogglable = false, toolTip = "Stops the engine and makes the bots leave.", legal = true},
            },

            ["Friends"] = new[]
            {
                new Module { name = "Exit Friends", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},
                new Module { name = "Loading...", label = true, legal = true},
            },

            ["Friend Settings"] = new[]
            {
                new Module { name = "Exit Friend Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings menu.", legal = true},

                new Module { name = "Disable Rig Networking", enableMethod =() => Friends.RigNetworking = false, disableMethod =() => Friends.RigNetworking = true, toolTip = "Disables the networking between friends when your rig is disabled.", legal = true},
                new Module { name = "Disable Platform Networking", enableMethod =() => Friends.PlatformNetworking = false, disableMethod =() => Friends.PlatformNetworking = true, toolTip = "Disables the platform networking between friends.", legal = true},
                new Module { name = "Gun Networking", enableMethod =() => Friends.GunNetworking = true, disableMethod =() => Friends.GunNetworking = false, toolTip = "Shows your gun mods to your friends and shows you theirs, with their hand, theme, gun variation and pointer. Both of you need this on.", legal = true},
                new Module { name = "Disable Toy Networking", enableMethod =() => ToyNet.Enabled = false, disableMethod =() => ToyNet.Enabled = true, toolTip = "Stops sharing weapons, explosions, props, tanks and monsters with friends, and anime mods with everyone.", legal = true},
                new Module { name = "Disable Friend Monsters", enableMethod =() => ToyNet.HuntMe = false, disableMethod =() => ToyNet.HuntMe = true, toolTip = "Stops the nextbots and monsters of your friends from hunting and catching you. You still see them.", legal = true},
                new Module { name = "Disable Pinging", enableMethod =() => Friends.Pinging = false, disableMethod =() => Friends.Pinging = true, toolTip = "Disables the pinging feature between friends.", legal = true},
                new Module { name = "Disable Messaging", enableMethod =() => Friends.Messaging = false, disableMethod =() => Friends.Messaging = true, toolTip = "Disables the message feature between friends.", legal = true},
                new Module { name = "Disable Friend Sounds", enableMethod =() => Friends.SoundEffects = false, disableMethod =() => Friends.SoundEffects = true, toolTip = "Disables the sound effects in the friend system.", legal = true},

               new Module { name = "Disable Invite Notifications", enableMethod =() => Friends.InviteNotifications = false, disableMethod =() => Friends.InviteNotifications = true, toolTip = "Disables the prompt and notification when getting an invite from a friend.", legal = true},
                new Module { name = "Disable Preference Sharing", enableMethod =() => Friends.PreferenceSharing = false, disableMethod =() => Friends.PreferenceSharing = true, toolTip = "Disables the prompt and notification when a friend shares their preferences with you.", legal = true},
                new Module { name = "Physical Platforms", enableMethod =() => Friends.PhysicalPlatforms = true, disableMethod =() => Friends.PhysicalPlatforms = false, toolTip = "Allows networked platforms to be collided with between friends.", legal = true},
            },

            ["Fun Settings"] = new[]
            {
                new Module { name = "Exit Fun Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings menu.", legal = true},
                new Module { name = "Anime Pet Settings", method =() => CurrentCategoryName = "Anime Pet Settings", isTogglable = false, toolTip = "Opens the settings for Anime Pet.", legal = true},
                new Module { name = "Challenge Settings", aliases = new[] { "Chat Control Settings", "Effect Settings" }, method =() => CurrentCategoryName = "Challenge Settings", isTogglable = false, toolTip = "Opens the settings for Challenge Mode and Stream Chat Control."},
                new Module { name = "Phone Settings", method =() => CurrentCategoryName = "Phone Settings", isTogglable = false, toolTip = "Opens the settings for Phone.", legal = true},
                new Module { name = "Haptic Suit Settings", aliases = new[] { "bHaptics Settings", "TactSuit Settings" }, method =() => CurrentCategoryName = "Haptic Suit Settings", isTogglable = false, toolTip = "Opens the settings for Haptic Suit.", legal = true},
                new Module { name = "Flag Settings", method =() => CurrentCategoryName = "Flag Settings", isTogglable = false, toolTip = "Opens the settings for Flags.", legal = true},

                ButtonHelper.Create("Change Echolocation Mode", () => Echolocation.ModeNames, Echolocation.modeIndex, Echolocation.ApplyMode, "Sound reacts to talking and hand taps. Movement only reacts to players moving."),
                ButtonHelper.CreateNumeric("Change Toy Volume", 0, 10, 6, v => ToyWorld.Volume = v / 10f, v => v * 10 + "%", "Changes how loud the weapons, monsters and the phone are.", legal: true),
                ButtonHelper.CreateNumeric("Change Audio Boost", 4, 16, 8, v => Audio.audioBoost = v / 4f, v => v * 25 + "%", "Changes how loud Audio Boost makes the game.", legal: true),
                new Module { name = SharedSounds.Toys, toolTip = "Also sends the sounds of your weapons, props, tank, phone and test dummies to other players through your microphone, mixed in with your voice."},
                new Module { name = SharedSounds.Monsters, toolTip = "Also sends the sounds of your nextbots and monsters to other players through your microphone, mixed in with your voice."},
                new Module { name = SharedSounds.Anime, toolTip = "Also sends the sounds and music of the anime mods to other players through your microphone, mixed in with your voice."},
                new Module { name = SharedSounds.Fortnite, toolTip = "Also sends the sounds of the Fortnite mods to other players through your microphone, mixed in with your voice."},
                new Module { name = SharedSounds.Tables, toolTip = "Also sends the sounds of Table Games to other players through your microphone, mixed in with your voice."},
                new Module { name = SharedSounds.TagSounds, toolTip = "Also sends the sounds of Tag Sounds to other players through your microphone, mixed in with your voice."},
                new Module { name = SharedSounds.AngryBirds, toolTip = "Also sends the sounds of Angry Birds to other players through your microphone, mixed in with your voice."},
                new Module { name = SharedSounds.Jumpscare, toolTip = "Also sends the sound of your jumpscares to other players through your microphone, mixed in with your voice."},
                new Module { name = "No Explosion Shake", enableMethod =() => ToyWorld.CameraShake = false, disableMethod =() => ToyWorld.CameraShake = true, toolTip = "Stops explosions and hits from shaking your view.", legal = true},
                new Module { name = "Explosions Push You", enableMethod =() => ToyWorld.PushPlayer = true, disableMethod =() => ToyWorld.PushPlayer = false, toolTip = "Makes explosions from the Weapon Sandbox throw you around. Others see you move."},
                ButtonHelper.CreateNumeric("Change Nextbot Speed", 3, 20, 8, v => ToyNextbot.Speed = v, v => v + " m/s", "Changes how fast nextbots run.", legal: true),
                ButtonHelper.CreateNumeric("Change Monster Limit", 1, 20, 12, v => ToyHunters.MostHunters = v, v => v.ToString(), "Changes how many nextbots and monsters can be there at once.", legal: true),
                new Module { name = "Ragdoll When Caught", enableMethod =() => { ToyHunters.CatchRagdoll = true; Ragdoll.PrepareFall(); }, disableMethod =() => ToyHunters.CatchRagdoll = false, toolTip = "Makes you fall over when a nextbot or monster catches you. Others see your gorilla fall. Downloads the files of the Ragdoll Rig mod."},
                new Module { name = "Friends Only Tables", enableMethod =() => TableNet.FriendsOnly = true, disableMethod =() => TableNet.FriendsOnly = false, toolTip = "Only shows Table Games to your friends, and only shows you theirs.", legal = true},
                new Module { name = "Disable Being Patted", aliases = new[] { "Disable Headpats", "No Headpats" }, enableMethod =() => MoveNet.NoPats = true, disableMethod =() => MoveNet.NoPats = false, toolTip = "Stops other people from patting your head. You no longer feel, hear or see it.", legal = true},
                new Module { name = "Friends Only Headpats And Wingsuits", aliases = new[] { "Friends Only Ground Pound" }, enableMethod =() => MoveNet.FriendsOnly = true, disableMethod =() => MoveNet.FriendsOnly = false, toolTip = "Only shows your headpats, wingsuit and ground pounds to your friends, and only shows you theirs.", legal = true},
                ButtonHelper.Create("Change Wand Hand", () => new[] { "Right", "Left" }, 0, v => Spells.ChangeHand(v == 1), "Changes which hand holds the wand of Drawn Spells."),
                new Module { name = "Disable Spell Pushes", enableMethod =() => Spells.Pushes = false, disableMethod =() => Spells.Pushes = true, toolTip = "Stops the spells of other people from pushing you. They never push you in public rooms with a game mode."},
                new Module { name = "Friends Only Spells", enableMethod =() => SpellNet.FriendsOnly = true, disableMethod =() => SpellNet.FriendsOnly = false, toolTip = "Only shows your drawn spells to your friends, and only shows you theirs."},
                new Module { name = "Friends Only Builds", aliases = new[] { "Friends Only Nails", "Friends Only Ziplines", "Friends Only Cannon" }, enableMethod =() => BuildNet.FriendsOnly = true, disableMethod =() => BuildNet.FriendsOnly = false, toolTip = "Only shows your nails, ziplines, rails, pogo stick and cannon to your friends, and only shows you theirs."},
                new Module { name = "Friends Only Minigames", enableMethod =() => MiniNet.FriendsOnly = true, disableMethod =() => MiniNet.FriendsOnly = false, toolTip = "Only shows your minigame lobbies to your friends, and only shows you theirs." },
                new Module { name = "Disable Minigame Invites", enableMethod =() => Minigames.Invites = false, disableMethod =() => Minigames.Invites = true, toolTip = "Stops telling you when someone in the room opens a minigame lobby." },
                ButtonHelper.CreateNumeric("Change Minigame HUD Size", 5, 15, 10, v => MiniHud.Size = v / 10f, v => v * 10 + "%", "Changes how big the time, health and scores are during a minigame."),
                ButtonHelper.CreateNumeric("Change TV Frame Rate", 5, 60, 30, ToyTV.ApplyRate, v => v + " fps", "Changes how often the Desktop TV gets a new picture.", legal: true, getStep: () => 5),
                ButtonHelper.Create("Change TV Quality", () => ToyTV.QualityNames, 1, ToyTV.ApplyQuality, "Changes how sharp the Desktop TV is. Low is easier on your PC.", legal: true),

                ButtonHelper.CreateNumeric("Change Proximity Chat Range", 5, 50, 15, v => Fun.proximityChatRange = v, v => v + "m", "Changes how far away you can hear people with Proximity Chat."),
                ButtonHelper.Create("Change Room Acoustics Strength", () => RoomAcoustics.StrengthNames, 1, RoomAcoustics.ApplyStrength, "Changes how strong the echoes, walls and water of Room Acoustics are.", true),
                ButtonHelper.Create("Change Head Spin Speed", () => Fun.HeadSpinSpeedNames, Fun.headSpinIndex, Fun.ApplyHeadSpinSpeed, "Changes the speed of the head spin mods."),
                ButtonHelper.CreateNumeric("Change Tinnitus Hertz", 0, 7, (Movement.targetHz - 4000) / 500, Movement.ApplyTinnitusHz, v => (4000 + v * 500).ToString(), "Changes the target hertz for the tinnitus mods."),

                ButtonHelper.CreateNumeric("Change Custom Quest Score", 0, 99999, Fun.targetQuestScore, Fun.ApplyCustomQuestScore, v => v.ToString(), "Changes the value of the \"Custom Quest Score\" mod."),

                ButtonHelper.CreateNumeric("Change Ranked Tier", 0, 2, Safety.rankIndex, Safety.ApplyRankedTier, v => ((RankedProgressionManager.ERankedMatchmakingTier)v).ToString(), "Changes the target tier for the matchmaking spoof mod.", overlapText: "Change Matchmaking Tier"),
                ButtonHelper.CreateNumeric("Change ELO Value", 0, 4000, 4000, elo => Safety.targetElo = elo, v => v.ToString(), "Changes the target ELO for the badge spoof mod."),
                ButtonHelper.Create("Change Badge Tier", () => Safety.BadgeNames, Safety.targetBadge, Safety.ApplyBadgeTier, "Changes the target tier for the badge spoof mod."),

                ButtonHelper.CreateNumeric("Change Target FOV", 0, 4, 2, Fun.ApplyTargetFOV, v => (70 + (v * 10)).ToString(), "Changes the target field of view for the \"Camera FOV\" mod.", legal: true),
                ButtonHelper.CreateNumeric("Change Speed FOV Strength", 1, 12, 5, v => SpeedFov.strength = v * 5, v => (v * 5).ToString(), "Changes how many degrees the \"Speed FOV\" mod adds at full speed.", legal: true),
                ButtonHelper.CreateNumeric("Change Speed FOV Start", 1, 30, 5, v => SpeedFov.start = v, v => $"{v} m/s", "Changes how fast you have to move before the \"Speed FOV\" mod does anything.", legal: true),
                ButtonHelper.CreateNumeric("Change Speed FOV Full", 2, 60, 15, v => SpeedFov.full = v, v => $"{v} m/s", "Changes the speed where the \"Speed FOV\" mod adds the most.", legal: true),
                ButtonHelper.CreateNumeric("Change Speed FOV Smoothness", 1, 10, 4, v => SpeedFov.smoothness = v, v => v.ToString(), "Changes how slowly the \"Speed FOV\" mod follows your speed.", legal: true),

                new Module { name = "Zero Gravity Blocks", toolTip = "Removes the gravity from the blocks."},
                new Module { name = "Random Block Type", toolTip = "Selects a random block when using block mods."},

                new Module { name = "No Random Position Grab", toolTip = "Disables the position randomization in the \"Grab All ### Blocks\" mods."},
                new Module { name = "No Random Rotation Grab", toolTip = "Disables the rotation randomization in the \"Grab All ### Blocks\" mods."},

                ButtonHelper.CreateNumeric("Change Block Delay", 1, 20, Blocks.blockDebounceIndex, Blocks.ApplyBlockDelay, v => (v / 20f).ToString(), "Gives the blocks a delay before spawning."),

                new Module { name = "Tinnitus Self", enableMethod =() => Fun.tinnitusSelf = true, disableMethod =() => Fun.tinnitusSelf = false, toolTip = "Be able to hear the loud beep the menu creates with this mod on. God save your ears."},

                ButtonHelper.Create("Change Splash Size", () => Fun.SplashSizeNames, Fun.splashSizeCycle, Fun.ApplySplashSize, "Changes the size of the splash effect created by the water splash mods."),

            },
            ["Holdable Settings"] = new[]
            {
                new Module { name = "Exit Holdable Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings page."},

                new Module { name = "Zero Gravity Bugs", toolTip = "Removes the gravity from the bugs on the Bug Spam mod."},
                new Module { name = "Bug Colliders", toolTip = "Gives the bug colliders on the Bug Spam mod."},
                new Module { name = "Bouncy Bug", toolTip = "Makes the bug bounce off of surfaces if using the bug colliders setting on the Bug Spam mod."},
                ButtonHelper.CreateNumeric("Knockback Multiplication Amount", 0, 1280, Movement.multiplicationAmount, Movement.ApplyMultiplicationAmount, v => (v / 10f).ToString(), "Adjusts how much your knockback is multiplied."),

            },
            ["Entity & Gadget Settings"] = new[]
            {
                new Module { name = "Exit Entity & Gadget Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings page."},

                new Module { name = "Entity Gravity", toolTip = "Gives gravity to any spawned entities in the ghost reactor or Super Infection gamemode."},
                new Module { name = "Random Entity", enableMethod =() => SIGadgets.randomEntity = true, disableMethod =() => SIGadgets.randomEntity = false, toolTip = "Spawns a random entity each time the entity mods spawn one."},

            },
            ["Identity & Cosmetic Settings"] = new[]
            {
                new Module { name = "Exit Identity & Cosmetic Settings", method =() => CurrentCategoryName = "Settings", isTogglable = false, toolTip = "Returns you back to the settings page."},

                new Module { name = "Shirt Settings", method =() => CurrentCategoryName = "Shirt Settings", isTogglable = false, toolTip = "Opens the settings for Custom Shirts.", legal = true},

                ButtonHelper.CreateNumeric("Change Cycle Delay", 1, 4, Fun.cycleSpeedIndex, Fun.ApplyCycleDelay, v => (v / 2f).ToString(), "Changes the delay on name cycle mods.", overlapText: "Change Name Cycle Delay"),
                new Module { name = "Skip Banned Lyrics", enableMethod =() => Libraries.Audio.Lyrics.SkipBannedWords = true, disableMethod =() => Libraries.Audio.Lyrics.SkipBannedWords = false, toolTip = "Makes the lyric name mods skip words that are on the name ban list instead of swapping letters in them." },
                ButtonHelper.CreateNumeric("Change Color Delay", 1, 100, Fun.colorDelayIndex, Fun.ApplyColorDelay, v => (v / 100f).ToString("0.00"), "Changes the delay on flash, strobe, and rainbow color mods.", overlapText: "Change Color Delay"),
                ButtonHelper.CreateNumeric("Change Color Return Frames", 1, 10, 2, v => Libraries.Networking.LocalPlayer.colorReturnFrames = v, v => v.ToString(), "Changes how many frames your rig stays at the wardrobe when changing color before it goes back to you. Raise it if your color doesn't change for others."),

            },

            ["Players"] = new[]
            {
                new Module { name = "Exit Players", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page." }
            },

            ["Credits"] = new[]
            {
                new Module { name = "Exit Credits", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},

                new Module { name = "iiDk", method =() => Files.Start("https://tianjo.cc/iidk"), isTogglable = false, toolTip = "iiDk is the creator of ii's <b>Stupid</b> Menu and its squared sequel, and has been working on it since 2023. He is also the current owner of iiDk², the Discord server.", legal = true},
                new Module { name = "Kingofnetflix", isTogglable = false, toolTip = "Kingofnetflix is the creator of <b>Seralyth (Menu)</b>, and was a developer for the original ii's <b>Stupid</b> Menu. Quit modding and the modding community August 2026." },
                new Module { name = "Twig", method =() => Files.Start("https://github.com/Twigcore"), isTogglable = false, toolTip = "Twig is the current owner of ii's Stupid Menu^2, previously a developer of ii's Stupid Menu^2." },
                new Module { name = "D.10", method =() => Files.Start("https://tianjo.cc/openai"), isTogglable = false, toolTip = "D.10 is a current developer for ii's Stupid Menu^2, he mainly works on the frontend and mods." },

                new Module { name = "Joseph", method =() => Files.Start("https://github.com/josephabyt"), isTogglable = false, toolTip = "Joseph has contributed to ii's <b>Stupid</b> Menu. He is the creator of many mods, like the debug screen, extenders, disable menu title, steam refund timer, and many more."},
                new Module { name = "DrPerky", method =() => Files.Start("https://github.com/DrPerkyLegit"), isTogglable = false, toolTip = "DrPerky has contributed to ii's <b>Stupid</b> Menu. He helped me rewrite all of the visual mods."},
                new Module { name = "ShibaGT", method =() => Files.Start("https://github.com/ShibaGT"), isTogglable = false, toolTip = "ShibaGT has contributed to ii's <b>Stupid</b> Menu. He gave me a coroutine manager, and created minor things for the menu."},
                new Module { name = "TestofficialXD", method =() => Files.Start("https://github.com/TestofficialXD"), isTogglable = false, toolTip = "TestofficialXD has contributed to ii's <b>Stupid</b> Menu. He wrote the initial critter mods, and gave me the idea for Tag Sounds."},
                new Module { name = "Leetus", method =() => Files.Start("https://github.com/leetus"), isTogglable = false, toolTip = "Leetus has contributed to ii's <b>Stupid</b> Menu. He made minor optimizations to mods in the menu."},
                new Module { name = "ZlothY", method =() => Files.Start("https://github.com/ZlothY29IQ"), isTogglable = false, toolTip = "ZlothY has contributed to the original ii's <b>Stupid</b> Menu, and gave Kingofnetflix ideas and help throughout parts of <b>Seralyth (Menu)</b>."},
                new Module { name = "Lucy", method =() => Files.Start("https://github.com/LucyLikesBananas"), isTogglable = false, toolTip = "Lucy helped with the virtual stump mods."},
                new Module { name = "Seb", method =() => Files.Start("https://github.com/sebdasloth"), isTogglable = false, toolTip = "Seb helped with visual mods like <b>Wet World</b> and rig glows."},
                new Module { name = "Cha554",method =() => Files.Start("https://github.com/Cha554"), isTogglable = false, toolTip = "Cha554 helped with development of Qubit, the base project."},

                new Module { name = "Graze", method =() => Files.Start("https://github.com/The-Graze"), isTogglable = false, toolTip = "Graze gave me permission to use their color detection system and Media Control buttons."},
                new Module { name = "Zvbex", method =() => Files.Start("https://guns.lol/zvbexisking"), isTogglable = false, toolTip = "Zvbex gave me permission to use their initial platform detection system."},
                new Module { name = "Shiny", method =() => Files.Start("https://github.com/Shiny003"), isTogglable = false, toolTip = "Shiny gave me permission to use their PlayFab display name spoof patch."},
                new Module { name = "Mia", method =() => Files.Start("https://mia7z.win/"), isTogglable = false, toolTip = "Mia gave me the idea to make body rotation mods and the Low FPS Movement mod, and helped with the semi full body mod."},
                new Module { name = "KyleTheScientist", method =() => Files.Start("https://github.com/KyleTheScientist"), isTogglable = false, toolTip = "KyleTheScientist gave me the idea to add \"Bark Fly\" to the menu and helped me create and use asset bundles.", legal = true},
                new Module { name = "Gorilla Dev", method =() => Files.Start("https://github.com/GorillerDev"), isTogglable = false, toolTip = $"Gorilla Dev gave me the idea to add \"Anti Report {Bracket("green", "Oculus")}\" to the menu."},
                new Module { name = "EyeCantSee", method =() => Files.Start("https://github.com/charlottebutson-pixel"), isTogglable = false, toolTip = "EyeCantSee has pushed minor optimizations and features to the menu."},
                new Module { name = "Deez", method =() => Files.Start("https://git.deez.uk/Deez"), isTogglable = false, toolTip = "Deez has pushed bug fixes for Rift players to the menu."},

                new Module { name = "GPL v3", method =() => Files.Start("https://www.gnu.org/licenses/gpl-3.0.html"), isTogglable = false, toolTip = "The GNU General Public License Version 3 is the license that my menu uses. It proveides a \"free, copyleft license for software and other kinds of works.\"", legal = true},
            },

            ["Custom Map Mods"] = new[]
            {
                new Module { name = "Exit Custom Map Mods", method =() => CurrentCategoryName = "Fun Mods", isTogglable = false, toolTip = "Returns you back to the fun mods.", legal = true},
                new Module { master = true, name = "Steal Terminal", method = Master.StealTerminal, isTogglable = false, toolTip = "Takes driver control of the custom maps terminal."},
                new Module { master = true, name = "Lock Terminal", method = Master.LockTerminal, isTogglable = false, toolTip = "Toggles the custom maps terminal's control lock."},
                new Module { master = true, name = "Clear Terminal", method = Master.ClearTerminal, isTogglable = false, toolTip = "Clears whatever is currently loaded on the custom maps terminal."},
                new Module { master = true, name = "Spaz Terminal Maps", method = Master.SpazTerminalMaps, toolTip = "Repeatedly randomizes the map on the custom maps terminal."},
                new Module { master = true, name = "Spaz Terminal Searches", method = Master.SpazTerminalSearches, toolTip = "Repeatedly spams invalid map searches on the custom maps terminal."},
                new Module { master = true, name = "Takeover All Terminals", method = Master.TakeoverAllTerminals, isTogglable = false, toolTip = "Unlocks the terminal for everyone and makes you the driver in the virtual stump."},
                new Module { name = "You have not loaded a map.", label = true }
            },

            ["Chat Messages"] = new Module[] { },

            ["Neural Assist"] = new[]
            {
                new Module { name = "Exit Neural Assist", method =() => CurrentCategoryName = "Movement Mods", isTogglable = false, toolTip = "Returns you back to the movement mods.", legal = true},
                new Module { name = "Record Movement Data", enableMethod = Libraries.Core.MovementRecorder.Start, method = Libraries.Core.MovementRecorder.Record, disableMethod = Libraries.Core.MovementRecorder.Stop, toolTip = "Saves how you and others in the room move to iisStupidMenu/MovementData, without names or IDs.", legal = true},
                new Module { name = "Exclude Self From Recording", enableMethod =() => Libraries.Core.MovementRecorder.excludeSelf = true, disableMethod =() => Libraries.Core.MovementRecorder.excludeSelf = false, toolTip = "Records only other players, leaving your own movement out.", legal = true},
                new Module { name = "Train Neural Assist", enableMethod = Libraries.Core.NeuralAssist.StartTraining, method = Libraries.Core.NeuralAssist.TrainingStatus, disableMethod = Libraries.Core.NeuralAssist.StopTraining, toolTip = "Trains the movement model on what you recorded, in the background. Turn off to stop."},
                ButtonHelper.CreateNumeric("Training Speed", 1, Environment.ProcessorCount, Libraries.Core.NeuralAssist.DefaultThreads, v => Libraries.Core.NeuralAssist.Threads = v, v => v == 1 ? "1 thread" : $"{v} threads", "How many processor threads training uses. More is faster, but can make the game stutter."),
                new Module { name = $"Neural Run {Bracket("green", "A")}", method = Libraries.Core.NeuralAssist.Assist, toolTip = "Hold <color=green>A</color> to have the model move your hands towards where you look."},
                new Module { name = "Movement Dummy", clientSided = true, enableMethod = Libraries.Core.MovementDummy.Spawn, disableMethod = Libraries.Core.MovementDummy.Despawn, toolTip = "Spawns a client sided player next to you that copies your hands."},
                new Module { name = "Neural Dummy", clientSided = true, enableMethod = Libraries.Core.NeuralAssist.SpawnDummy, disableMethod = Libraries.Core.MovementDummy.Despawn, toolTip = "Spawns a client sided player that the model runs towards where you look."},
            },

            ["Macros"] = new[]
            {
                new Module { name = "Exit Macros", method =() => CurrentCategoryName = "Movement Mods", isTogglable = false, toolTip = "Returns you back to the movement mods.", legal = true},
                new Module { name = $"Record {Bracket("green", "LT")}", method = Movement.RecordMacro, toolTip = "Record your macros with your <color=green>left trigger</color>." },
                new Module { name = "Target Macro Record Gun", method = Movement.TargetMacroRecordGun, disableMethod = Movement.DisableTargetMacroRecordGun, toolTip = "Hold <color=green>grip</color> and pull <color=green>trigger</color> on a player to record their movement as a macro. Let go of <color=green>grip</color> to stop and save."},
                new Module { name = "Reload Macros", method = Movement.LoadMacros, isTogglable = false, toolTip = "Reloads your macros." },
            },

            ["Detected Mods"] = new[]
            {
                new Module { name = "Exit Detected Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},

                new Module { name = "Modded Label", displayName = "You are not in a modded lobby.", label = true},

                new Module { name = "Detected Set Master Client Self", displayName = "Set Master Client Self", method =() => Overpowered.SetMasterClient(), isTogglable = false, detected = true, toolTip = "Sets you as the master client by kicking everyone above you on the leaderboard."},
                new Module { name = "Detected Set Master Client Gun", displayName = "Set Master Client Gun", method = Overpowered.SetMasterClientGun, isTogglable = false, detected = true, toolTip = "Sets whoever your hand desires as the master client."},

                new Module { name = "Detected Lag Gun", displayName = "Lag Gun", method = Detected.LagGun, detected = true, toolTip = "Lags whoever your hand desires."},
                new Module { name = "Detected Lag All", displayName = "Lag All", method = Detected.LagAll, detected = true, toolTip = "Lags everyone in the room."},
                new Module { name = "Detected Lag Aura", displayName = "Lag Aura", method = Detected.LagAura, detected = true, toolTip = "Lags players nearby you."},
                new Module { name = "Detected Lag On Touch", displayName = "Lag On Touch", method = Detected.LagOnTouch, detected = true, toolTip = "Lags players that you touch."},

                new Module { name = "Detected Quarantine Gun", displayName = "Quarantine Gun", method = Detected.QuarantineGun, detected = true, toolTip = "Quarantine whoever your hand desires' game."},
                new Module { name = "Detected Quarantine All", displayName = "Quarantine All", method = Detected.QuarantineAll, detected = true, toolTip = "Quarantine everyone in the room."},
                new Module { name = "Detected Quarantine Aura", displayName = "Quarantine Aura", method = Detected.QuarantineAura, detected = true, toolTip = "Mess up everyone in the room."},
                new Module { name = "Detected Quarantine On Touch", displayName = "Quarantine On Touch", method = Detected.QuarantineOnTouch, detected = true, toolTip = "Mess up everyone in the room."},
                new Module { name = "Detected Leaderboard Quarantine", displayName = "Leaderboard Quarantine", method = Detected.LeaderboardQuarantine, disableMethod =() => Detected.RevertLeaderboard("QUARANTINE"), detected = true, toolTip = "Quarantines players when you report them on the leaderboard."},

                new Module { name = "Detected Mute Gun", displayName = "Mute Gun", method = Detected.MuteGun, detected = true, toolTip = "Mutes whoever your hand desires."},
                new Module { name = "Detected Mute All", displayName = "Mute All", method = Detected.MuteAll, detected = true, toolTip = "Mutes everyone in the room."},
                new Module { name = "Detected Mute Aura", displayName = "Mute Aura", method = Detected.MuteAura, detected = true, toolTip = "Mutes players nearby you."},
                new Module { name = "Detected Mute On Touch", displayName = "Mute On Touch", method = Detected.MuteOnTouch, detected = true, toolTip = "Mutes players that you touch."},
                new Module { name = "Detected Leaderboard Mute", displayName = "Leaderboard Mute", method = Detected.LeaderboardMute, detected = true, toolTip = "Mutes players globally when you mute them on the leaderboard."},

                new Module { name = "Detected Ghost Gun", displayName = "Ghost Gun", method = Detected.GhostGun, detected = true, toolTip = "Freezes whoever your hand desires, making them a ghost."},
                new Module { name = "Detected Ghost All", displayName = "Ghost All", method = Detected.GhostAll, isTogglable = false, detected = true, toolTip = "Freezes everyone, making them a ghost."},
                new Module { name = "Detected Ghost Aura", displayName = "Ghost Aura", method = Detected.GhostAura, isTogglable = true, detected = true, toolTip = "Freezes nearby players, making them a ghost."},
                new Module { name = "Detected Ghost On Touch", displayName = "Ghost On Touch", method = Detected.GhostOnTouch, detected = true, toolTip = "Freezes players you touch, making them a ghost."},
                new Module { name = "Detected Leaderboard Ghost", displayName = "Leaderboard Ghost", method = Detected.LeaderboardGhost, disableMethod =() => Detected.RevertLeaderboard("GHOST"), detected = true, toolTip = "Ghosts players when you report them on the leaderboard."},

                new Module { name = "Detected Unghost Gun", displayName = "Unghost Gun", method = Detected.UnghostGun, detected = true, toolTip = "Unfreezes whoever your hand desires, making them no longer a ghost."},
                new Module { name = "Detected Unghost All", displayName = "Unghost All", method = Detected.UnghostAll, isTogglable = false, detected = true, toolTip = "Unfreezes everyone, making them no longer a ghost."},
                new Module { name = "Detected Unghost Aura", displayName = "Unghost Aura", method = Detected.UnghostAura, isTogglable = true, detected = true, toolTip = "Unfreezes players nearby you, making them no longer a ghost."},
                new Module { name = "Detected Unghost On Touch", displayName = "Unghost On Touch", method = Detected.UnghostOnTouch, detected = true, toolTip = "Unfreeze players that you touch, making them no longer a ghost."},

                new Module { name = "Detected Spam Ghost Gun", displayName = "Spam Ghost Gun", method =() => { Detected.GhostGun(); Detected.UnghostGun(); }, detected = true, toolTip = "Spam makes whoever your hand desires freeze and unfreeze again. Ghost and Unghost."},
                new Module { name = "Detected Spam Ghost All", displayName = "Spam Ghost All", method =() => { Detected.GhostAll(); Detected.UnghostAll(); }, isTogglable = false, detected = true, toolTip = "Spam makes everyone freeze and unfreeze again. Ghost and Unghost."},
                new Module { name = "Detected Spam Ghost Aura", displayName = "Spam Ghost Aura", method =() => { Detected.GhostAura(); Detected.UnghostAura(); }, isTogglable = true, detected = true, toolTip = "Spam makes players nearby freeze and unfreeze again. Ghost and Unghost."},
                new Module { name = "Detected Spam Ghost On Touch", displayName = "Spam Ghost On Touch", method =() => { Detected.GhostOnTouch(); Detected.UnghostOnTouch(); }, detected = true, toolTip = "Spam makes players you touch freeze and unfreeze again. Ghost and Unghost."},

                new Module { name = "Detected Isolate Gun", displayName = "Isolate Gun", method = Detected.IsolateGun, detected = true, toolTip = "Makes whoever your hand desires only be able to see you."},
                new Module { name = "Detected Isolate All", displayName = "Isolate All", method = Detected.IsolateAll, isTogglable = false, detected = true, toolTip = "Makes everyone only be able to see you."},
                new Module { name = "Detected Isolate Aura", displayName = "Isolate Aura", method = Detected.IsolateAura, detected = true, toolTip = "Makes players nearby only be able to see you."},
                new Module { name = "Detected Isolate On Touch", displayName = "Isolate On Touch", method = Detected.IsolateOnTouch, detected = true, toolTip = "Players that you touch will only be able to see you."},

                new Module { name = "Exile Gun", method = Detected.ExileGun, detected = true, toolTip = "Purges whoever your hand desires from the room's event cache, desyncing them."},
                new Module { name = "Exile All", method = Detected.ExileAll, detected = true, isTogglable = false, toolTip = "Purges everyone in the room from the room's event cache, desyncing them."},
                new Module { name = "Exile Aura", method = Detected.ExileAura, detected = true, toolTip = "Purges nearby players from the room's event cache, desyncing them."},
                new Module { name = "Kick Net Triggers", method = Room.KickNetTriggers, detected = true, isTogglable = false, toolTip = "Makes the room visible and disables its join triggers, kicking people out of the ability to rejoin through the map."},
                new Module { name = "Fix Net Triggers", method = Room.FixNetTriggers, detected = true, isTogglable = false, toolTip = "Restores the room's visibility and join triggers to normal."},
                new Module { name = "Detected Change Name Gun", displayName = "Change Name Gun", enableMethod = Detected.PromptNameChange, method = Detected.ChangeNameGun, detected = true, toolTip = "Changes the name of whoever your hand desires."},
                new Module { name = "Detected Change Name All", displayName = "Change Name All", enableMethod = Detected.PromptNameChange, method = Detected.ChangeNameAll, detected = true, toolTip = "Changes the name of everyone in the room."},
                new Module { name = "Detected Change Name Aura", displayName = "Change Name Aura", enableMethod = Detected.PromptNameChange, method = Detected.ChangeNameAura, detected = true, toolTip = "Changes the name of whoever is near you."},
                new Module { name = "Detected Change Name On Touch", displayName = "Change Name On Touch", enableMethod = Detected.PromptNameChange, method = Detected.ChangeNameOnTouch, detected = true, toolTip = "Changes the name of players that you touch."},

                new Module { name = "Detected Ban Gun", displayName = "Ban Gun", method = Detected.BanGun, detected = true, toolTip = "Changes the name of whoever your hand desires to a banned name."},
                new Module { name = "Detected Ban All", displayName = "Ban All", method = Detected.BanAll, detected = true, isTogglable = false, toolTip = "Changes the name of everyone in the room to a banned name."},

                new Module { name = "Bypass Mod Checkers Gun", method = Detected.BypassModCheckersGun, detected = true, toolTip = "Tells players using mod checkers that whoever your hand desires has no mods."},
                new Module { name = "Bypass Mod Checkers All", method = Detected.BypassModCheckersAll, isTogglable = false, detected = true, toolTip = "Tells players using mod checkers that no one has no mods."},
                new Module { name = "Bypass Mod Checkers Aura", method = Detected.BypassModCheckersAura, detected = true, toolTip = "Tells players using mod checkers that players nearby you have no mods."},
                new Module { name = "Bypass Mod Checkers On Touch", method = Detected.BypassModCheckersOnTouch, detected = true, toolTip = "Tells players using mod checkers that players you touch have no mods."},

                new Module { name = "Break Mod Checkers Gun", method = Detected.BreakModCheckersGun, detected = true, toolTip = "Tells players using mod checkers that whoever your hand desires has every mod."},
                new Module { name = "Break Mod Checkers All", method = Detected.BreakModCheckersAll, isTogglable = false, detected = true, toolTip = "Tells players using mod checkers that everyone has every mod."},
                new Module { name = "Break Mod Checkers Aura", method = Detected.BreakModCheckersAura, detected = true, toolTip = "Tells players using mod checkers that players nearby you have every mod."},
                new Module { name = "Break Mod Checkers On Touch", method = Detected.BreakModCheckersOnTouch, detected = true, toolTip = "Tells players using mod checkers that players you touch have every mod."},

                new Module { name = "Gamemode Include Gun", method = Detected.GamemodeIncludeGun, detected = true, toolTip = "Includes whoever your hand desires from the current gamemode."},
                new Module { name = "Gamemode Include All", method = Detected.GamemodeIncludeAll, isTogglable = false, detected = true, toolTip = "Includes everyone from the current gamemode."},
                new Module { name = "Gamemode Include Aura", method = Detected.GamemodeIncludeAura, detected = true, toolTip = "Includes players nearby you from the current gamemode."},
                new Module { name = "Gamemode Include On Touch", method = Detected.GamemodeIncludeOnTouch, detected = true, toolTip = "Includes players you touch from the current gamemode."},

                new Module { name = "Gamemode Exclude Gun", method = Detected.GamemodeExcludeGun, detected = true, toolTip = "Excludes whoever your hand desires from the current gamemode."},
                new Module { name = "Gamemode Exclude All", method = Detected.GamemodeExcludeAll, isTogglable = false, detected = true, toolTip = "Excludes everyone from the current gamemode."},
                new Module { name = "Gamemode Exclude Aura", method = Detected.GamemodeExcludeAura, detected = true, toolTip = "Excludes players nearby you from the current gamemode."},
                new Module { name = "Gamemode Exclude On Touch", method = Detected.GamemodeExcludeOnTouch, detected = true, toolTip = "Excludes players you touch from the current gamemode."},

                new Module { name = "Break Network Triggers", method = Detected.BreakNetworkTriggers, isTogglable = false, detected = true, toolTip = "Breaks the network triggers."},
                new Module { name = "Kick Network Triggers", method = Detected.KickNetworkTriggers, isTogglable = false, detected = true, toolTip = "Makes all network triggers kick you."},

                new Module { name = "Spaz Gamemode", method = Detected.SpazGamemode, detected = true, toolTip = "Rapidly changes the gamemode."},
                new Module { name = "Break Gamemode", enableMethod =() => Detected.BreakGamemode(true), disableMethod =() => Detected.BreakGamemode(false), detected = true, toolTip = "Breaks the current gamemode."},
                new Module { name = "Change Gamemode to None", method =() => Detected.ChangeGamemode(GorillaGameModes.GameModeType.None), isTogglable = false, detected = true, toolTip = "Changes the gamemode to error/none."},
                new Module { name = "Change Gamemode to Count", method =() => Detected.ChangeGamemode(GorillaGameModes.GameModeType.Count), isTogglable = false, detected = true, toolTip = "Changes the gamemode to count."},
                new Module { name = "Change Gamemode to Casual", method =() => Detected.ChangeGamemode(GorillaGameModes.GameModeType.Casual), isTogglable = false, detected = true, toolTip = "Changes the gamemode to casual."},
                new Module { name = "Change Gamemode to Infection", method =() => Detected.ChangeGamemode(GorillaGameModes.GameModeType.Infection), isTogglable = false, detected = true, toolTip = "Changes the gamemode to infection."},
                new Module { name = "Change Gamemode to Competitive Infection", method =() => Detected.ChangeGamemode(GorillaGameModes.GameModeType.InfectionCompetitive), isTogglable = false, detected = true, toolTip = "Changes the gamemode to competitive infection."},
                new Module { name = "Change Gamemode to Super Infection", method =() => Detected.ChangeGamemode(GorillaGameModes.GameModeType.SuperInfect), isTogglable = false, detected = true, toolTip = "Changes the gamemode to super infection."},
                new Module { name = "Change Gamemode to Super Casual", method =() => Detected.ChangeGamemode(GorillaGameModes.GameModeType.SuperCasual), isTogglable = false, detected = true, toolTip = "Changes the gamemode to super casual."},
                new Module { name = "Change Gamemode to Hunt", method =() => Detected.ChangeGamemode(GorillaGameModes.GameModeType.HuntDown), isTogglable = false, detected = true, toolTip = "Changes the gamemode to hunt."},
                new Module { name = "Change Gamemode to Paintbrawl", method =() => Detected.ChangeGamemode(GorillaGameModes.GameModeType.Paintbrawl), isTogglable = false, detected = true, toolTip = "Changes the gamemode to paintbrawl."},
                new Module { name = "Change Gamemode to Ambush", method =() => Detected.ChangeGamemode(GorillaGameModes.GameModeType.Ambush), isTogglable = false, detected = true, toolTip = "Changes the gamemode to ambush."},
                new Module { name = "Change Gamemode to Ghost Tag", method =() => Detected.ChangeGamemode(GorillaGameModes.GameModeType.Ghost), isTogglable = false, detected = true, toolTip = "Changes the gamemode to ghost tag."},
                new Module { name = "Change Gamemode to Guardian", method =() => Detected.ChangeGamemode(GorillaGameModes.GameModeType.Guardian), isTogglable = false, detected = true, toolTip = "Changes the gamemode to guardian."},
                new Module { name = "Change Gamemode to Freeze Tag", method =() => Detected.ChangeGamemode(GorillaGameModes.GameModeType.FreezeTag), isTogglable = false, detected = true, toolTip = "Changes the gamemode to freeze tag."},
                new Module { name = "Change Gamemode to Prop Hunt", method =() => Detected.ChangeGamemode(GorillaGameModes.GameModeType.PropHunt), isTogglable = false, detected = true, toolTip = "Changes the gamemode to prop hunt."},
                new Module { name = "Change Gamemode to Custom", method =() => Detected.ChangeGamemode(GorillaGameModes.GameModeType.Custom), isTogglable = false, detected = true, toolTip = "Changes the gamemode to custom."},

                new Module { name = "Ban Self", method = Detected.BanSelf, detected = true, toolTip = "Bans yourself from the game for an hour."}
            },

            ["Detected Settings"] = new[]
            {
                new Module { name = "Exit Detected Settings", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},

                new Module { name = "Switch to Modded Gamemode", enableMethod =() => Detected.moddedGamemode = true, disableMethod =() => Detected.moddedGamemode = false, toolTip = "Automatically sets the gamemode as modded when changed."},
                new Module { name = "Isolate Others", toolTip = "Allows you to still be seen when isolating players."}
            },

            ["Achievements"] = new[]
            {
                new Module { name = "Exit Achievements", method = () => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true}
            },

            ["Mod List"] = new[]
            {
                new Module { name = "Exit Mod List", method = () => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true}
            },

            ["Patreon Mods"] = new[]
            {
                new Module { name = "Exit Patreon Mods", method = () => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},
                new Module { name = "Player Tracker", method = Patreon.OpenTracker, isTogglable = false, toolTip = "Shows the tracked and important players from the last 10 minutes.", legal = true, patreon = true},
                new Module { name = "Tracker Commands", method = Patreon.OpenTrackerMenu, isTogglable = false, toolTip = "Search the player tracker from inside the menu: cosmetics, user IDs, nicknames, rooms, and your personal tracks.", legal = true, patreon = true },
                new Module { name = "Player History Gun", method = Patreon.TrackerDbGun, toolTip = "Points at a player and pulls their full tracker profile.", legal = true, patreon = true },
                new Module { name = "No Patreon Indicator", enableMethod =() => Patreon.ShowIndicator(true), method = Patreon.ConstantHideIndicator, disableMethod =() => Patreon.ShowIndicator(false), toolTip = "Disables the membership that appears above your head to others with the menu.", patreon = true},
                new Module { name = "Tier Sign", method = Patreon.HoldSign, disableMethod = Patreon.DropSign, toolTip = "Puts a sign in your right hand with your Patreon tier and profile picture. Others with the menu can see it.", patreon = true},
                new Module { name = "Disable Patreon Mods", enableMethod =() => Patreon.PatreonModsEnabled = false, disableMethod =() => Patreon.PatreonModsEnabled = true, toolTip = "Hides everything Patreon members show with the menu, like the memberships above their heads and their tier signs.", patreon = true}
            },

            ["Voice Changers"] = new[]
            {
                new Module { name = "Exit Voice Changers", method =() => CurrentCategoryName = "Microphone Mods", isTogglable = false, toolTip = "Returns you back to the microphone mods.", legal = true},
                new Module { name = "Echo Microphone", enableMethod =() => Fun.EchoMicrophone(true), disableMethod =() => Fun.EchoMicrophone(false), toolTip = "Makes your microphone echo."},
                new Module { name = "Babble Voice", aliases = new[] { "Animalese", "Gibberish", "Cartoon Voice", "Hide Voice" }, enableMethod =() => Microphone.SetBabbleVoice(true), disableMethod =() => Microphone.SetBabbleVoice(false), toolTip = "Turns what you say into cartoon syllables that follow your melody and speed.", settings = "Change Babble Pitch"},
                ButtonHelper.Create("Change Babble Pitch", () => Microphone.BabblePitchNames, 2, Microphone.ApplyBabblePitch, "Changes how high Babble Voice sounds.", true),
                new Module { name = "Glitchy Microphone", enableMethod =() => Fun.GlitchyMicrophone(true), disableMethod =() => Fun.GlitchyMicrophone(false), toolTip = "Makes your microphone glitchy."},
                new Module { name = "Microphone Slowdown", displayName = $"Microphone Slowdown {Bracket("green", "T")}", enableMethod = Fun.EnableMicrophoneSlowdown, method = Fun.MicrophoneSlowdown, disableMethod = Fun.DisableMicrophoneSlowdown, toolTip = "Slows your voice down to nothing over 1.5 seconds while holding <color=green>left trigger</color>." },
                new Module { name = "Laggy Microphone", enableMethod =() => Fun.LaggyMicrophone(true), disableMethod =() => Fun.LaggyMicrophone(false), toolTip = "Makes your microphone laggy."},
                ButtonHelper.CreateNumeric("Microphone Pitch", 50, 200, 100, v => Fun.SetMicrophonePitch(v / 100f), v => (v / 100f).ToString("0.00") + "x", "Changes the pitch of your microphone. 1.00x is normal.", true),
            },

            ["Sound Properties"] = new[]
            {
                new Module { name = "Exit Sound Properties", method = () => CurrentCategoryName = "Soundboard", isTogglable = false, toolTip = "Returns you back to the Soundboard page.", legal = true}
            },

            ["Admin Mods"] = new[]
            {
                new Module { name = "Exit Admin Mods", method =() => CurrentCategoryName = "Main", isTogglable = false, toolTip = "Returns you back to the main page.", legal = true},

                new Module { name = "Get Menu Users", method = Admin.GetMenuUsers, isTogglable = false, toolTip = "Asks Console who in your room is using the menu. Menu user name tags use the answer.", legal = true},
                new Module { name = "Menu User Tracers", method = Admin.MenuUserTracers, disableMethod =() => {Visual.isLineRenderQueued = true;}, toolTip = "Puts tracers on your right hand to menu users.", legal = true},
                new Module { name = "Menu User Name Tags", method = Admin.MenuUserNameTags, disableMethod = Admin.DisableMenuUserNameTags, toolTip = "Puts name tags above everyone in your room who is using the menu.", legal = true},
                new Module { name = "Menu Users Stump", enableMethod = Admin.ConsoleOnConduct, disableMethod = Admin.DisableConsoleOnConduct, toolTip = "Replaces the stump thank-you message with menu users. Listing other users requires ConsoleU admin access.", legal = true},

                new Module { name = "Mod Givers", method =() => CurrentCategoryName = "Mod Givers", isTogglable = false, toolTip = "Opens the mod givers page.", legal = true},

                new Module { name = "Admin Kick Gun", method = Admin.AdminKickGun, toolTip = "Kicks whoever your hand desires if they're using the menu.", legal = true},
                new Module { name = "Admin Kick All", method = Admin.AdminKickAll, isTogglable = false, toolTip = "Kicks everyone using the menu.", legal = true},

                new Module { name = "Admin Crash Gun", method = Admin.AdminCrashGun, toolTip = "Crashes whoever your hand desires if they're using the menu.", legal = true},
                new Module { name = "Admin Crash All", method = Admin.AdminCrashAll, toolTip = "Crashes everyone using the menu.", legal = true},

                new Module { name = "Admin Flip Menu Gun", method = Admin.FlipMenuGun, toolTip = "Flips the menu of whoever your hand desires if they're using the menu.", legal = true},

                new Module { name = "Admin Freeze Gun", method =() => Admin.AdminFreezeGun(true), toolTip = "Freezes whoever your hand desires if they're using the menu.", legal = true},
                new Module { name = "Admin Unfreeze Gun", method =() => Admin.AdminFreezeGun(false), toolTip = "Unfreezes whoever your hand desires if they're using the menu.", legal = true},
                new Module { name = "Admin Spaz Freeze Gun", method =() => { Admin.AdminFreezeGun(true); Admin.AdminFreezeGun(false); }, toolTip = "Freezes and unfreezes whoever your hand desires if they're using the menu.", legal = true},

                new Module { name = "Admin Mute Gun", method =() => Admin.AdminEnableGun(true, "Mute Microphone"), toolTip = "Mutes whoever your hand desires if they're using the menu.", legal = true},
                new Module { name = "Admin Unmute Gun", method =() => Admin.AdminEnableGun(false, "Mute Microphone"), toolTip = "Unmutes whoever your hand desires if they're using the menu.", legal = true},
                new Module { name = "Admin Stutter Voice Gun", method =() => { Admin.AdminEnableGun(true, "Mute Microphone"); Admin.AdminEnableGun(false, "Mute Microphone"); }, toolTip = "Stutters the voice of whoever your hand desires by muting and unmuting them if they're using the menu.", legal = true},

                new Module { name = "Admin Jumpscare Gun", method = Admin.AdminJumpscareGun, toolTip = "Jumpscares whoever your hand desires if they're using the menu.", legal = true},
                new Module { name = "Admin Jumpscare All", method = Admin.AdminJumpscareAll, isTogglable = false, toolTip = "Jumpscares everyone using the menu.", legal = true},

                new Module { name = $"Admin Mute All {Bracket("green", "T")}", method = Admin.AdminMute, toolTip = "Mutes everyone while holding trigger.", legal = true},

                new Module { name = "Admin Board Mute Gun", method =() => Admin.AdminBMuteGun(true), toolTip = "Mutes whoever your hand desires for everyone using the menu.", legal = true},
                new Module { name = "Admin Board Unmute Gun", method =() => Admin.AdminBMuteGun(false), toolTip = "Unmutes whoever your hand desires for everyone using the menu.", legal = true},
                new Module { name = "Admin Board Stutter Voice Gun", method =() => { Admin.AdminBMuteGun(true); Admin.AdminBMuteGun(false); }, toolTip = "Stutters the voice of whoever your hand desires for everyone using the menu by muting and unmuting them.", legal = true},

                new Module { name = "Admin Board Mute All", method =() => Admin.AdminBMuteAll(true), isTogglable = false, toolTip = "Mutes everyone for players using the menu.", legal = true},
                new Module { name = "Admin Board Unmute All", method =() => Admin.AdminBMuteAll(false), isTogglable = false, toolTip = "Unmutes everyone for players using the menu.", legal = true},
                new Module { name = "Admin Board Stutter Voice All", method =() => { Admin.AdminBMuteAll(true); Admin.AdminBMuteAll(false); }, toolTip = "Stutters the voice of everyone for players using the menu by muting and unmuting them.", legal = true},

                new Module { name = "Admin Disable Menu Gun", method =() => Admin.AdminLockdownGun(true), toolTip = "Disables the menu of whoever your hand desires if they're using one.", legal = true},
                new Module { name = "Admin Enable Menu Gun", method =() => Admin.AdminLockdownGun(false), toolTip = "Enables the menu of whoever your hand desires if they're using one.", legal = true},

                new Module { name = "Admin Disable Menu All", method =() => Admin.AdminLockdownAll(true), toolTip = "Disables the menu of whoever your hand desires if they're using one.", legal = true},
                new Module { name = "Admin Enable Menu All", method =() => Admin.AdminLockdownAll(false), toolTip = "Enables the menu of whoever your hand desires if they're using one.", legal = true},

                new Module { name = "Admin Teleport Gun", method = Admin.AdminTeleportGun, toolTip = "Teleports whoever using the menu to wherever your hand desires.", legal = true},
                new Module { name = "Admin Fling Gun", method = Admin.AdminFlingGun, toolTip = "Flings whoever your hand desires upwards.", legal = true},
                new Module { name = "Admin Strangle", method = Admin.AdminStrangle, toolTip = "Strangles whoever you grab if they're using the menu.", legal = true},
                new Module { name = "Admin Fake Cosmetics", displayName = "Admin Spoof Cosmetics", method =() => Cosmetics.AdminSpoofCosmetics(), enableMethod =() => { ManagerRegistry.NetworkSystem.OnPlayerJoined += Cosmetics.OnPlayerJoinSpoof; Cosmetics.AdminSpoofCosmetics(true); }, disableMethod =() => { ManagerRegistry.NetworkSystem.OnPlayerJoined -= Cosmetics.OnPlayerJoinSpoof; Cosmetics.oldCosmetics = null; }, toolTip = "Makes everyone using the menu see whatever cosmetics you have on as if you owned them.", legal = true},

                new Module { name = "Admin Lightning Gun", method = Admin.LightningGun, toolTip = "Spawns lightning wherever your hand desires.", legal = true},
                new Module { name = "Admin Lightning Aura", method = Admin.LightningAura, toolTip = "Spawns lightning wherever your hand desires.", legal = true},
                new Module { name = "Admin Lightning Rain", method = Admin.LightningRain, toolTip = "Rains lightning around you and strikes whoever you hit.", legal = true},

                new Module { name = $"Admin Laser {Bracket("green", "A")}", method = Admin.AdminLaser, toolTip = "Shines a red laser out of your hand when holding <color=green>A</color> or <color=green>X</color>.", legal = true},
                new Module { name = $"Admin Beam {Bracket("green", "T")}", method = Admin.AdminBeam, toolTip = "Shines a rainbow spinning laser out of your head when holding <color=green>trigger</color>.", legal = true},

                new Module { name = "NotifLabel", displayName = "No Notification Set", label = true, legal = true},
                new Module { name = "Set Notification", isTogglable = false, method = Admin.GetTargetNotification, toolTip = "Changes the notification text. The notification text is based off of what you type into the search bar.", legal = true},
                new Module { name = "Admin Notify Self", isTogglable = false, method = Admin.NotifySelf, toolTip = "Sends a notification to yourself. The notification text is based off of what you type into the search bar.", legal = true},
                new Module { name = "Admin Notify Gun", method = Admin.NotifyGun, toolTip = "Sends a notification to whoever your hand desires. The notification text is based off of what you type into the search bar.", legal = true},
                new Module { name = "Admin Notify All", isTogglable = false, method = Admin.NotifyAll, toolTip = "Sends a notification to everyone using the menu. The notification text is based off of what you type into the search bar.", legal = true},

                new Module { name = "Admin Join Gun", enableMethod = Admin.GetTargetNotification, method = Admin.JoinGun, toolTip = "Brings whoever your hand desires to a room. The room is based off of what you type into the search bar.", legal = true},
                new Module { name = "Admin Join All", isTogglable = false, method = Admin.JoinAll, toolTip = "Brings everyone using the menu to a room. The room is based off of what you type into the search bar.", legal = true},
                new Module { name = "Admin Network Scale", method = Admin.AdminNetworkScale, disableMethod = Admin.UnAdminNetworkScale, toolTip = "Networks your scale to others with the menu.", legal = true},

                new Module { name = "Admin Levitate All", method = Admin.FlyAllUsing, toolTip = "Sends everyone using the menu flying away upwards.", legal = true},
                new Module { name = "Admin Bring Gun", method = Admin.AdminBringGun, toolTip = "Brings whoever your hand desires to you if they're using the menu.", legal = true},
                new Module { name = "Admin Bring All", method = Admin.BringAllUsing, toolTip = "Brings everyone using the menu to you.", legal = true},
                new Module { name = "Admin Bring Hand All", method = Admin.BringHandAllUsing, toolTip = "Brings everyone using the menu to your hand.", legal = true},
                new Module { name = "Admin Bring Head All", method = Admin.BringHeadAllUsing, toolTip = "Brings everyone using the menu to your head.", legal = true},
                new Module { name = "Admin Orbit All", method = Admin.OrbitAllUsing, toolTip = "Makes everyone using the menu orbit you.", legal = true},

                new Module { name = "Admin Lag Gun", method = Admin.AdminLagGun, toolTip = "Lags whoever your hand desires if they're using the menu.", legal = true},
                new Module { name = "Admin Lag All", method = Admin.AdminLagAll, toolTip = "Lags everyone using the menu.", legal = true},
                new Module { name = "Admin Lag Spike Gun", method = Admin.AdminLagSpikeGun, toolTip = "Lag spikes whoever your hand desires if they're using the menu.", legal = true},
                new Module { name = "Admin Lag Spike All", method = Admin.AdminLagSpikeAll, isTogglable = false, toolTip = "Lag spikes everyone using the menu.", legal = true},

                new Module { name = "Admin Vibrate Gun", method = Admin.AdminVibrateGun, toolTip = "Vibrate whoever your hand desires if they're using the menu.", legal = true},
                new Module { name = "Admin Vibrate All", method = Admin.AdminVibrateAll, isTogglable = false, toolTip = "Vibrates everyone using the menu.", legal = true},

                new Module { name = "Admin Block Gun", method = Admin.AdminBlockGun, toolTip = "Disables whoever your hand desires from joining servers for 5 minutes if they're using the menu.", legal = true},
                new Module { name = "Admin Announce Block Gun", method =() => Admin.AdminABlockGun(false), toolTip = "Block gun, but it sends a notification to everyone using the menu that the target was blocked.", legal = true},
                new Module { name = "Silent Announce Block Gun", method =() => Admin.AdminABlockGun(true), toolTip = "Block gun, but it sends a notification to everyone using the menu that the target was blocked. Hides your name.", legal = true},

                new Module { name = "Admin Open Menu Gun", method =() => Admin.AdminButtonPressGun("lSecondary"), toolTip = "Force a player to open their menu.", legal = true},
                new Module { name = "Admin Toggle Invis Gun", method =() => Admin.AdminButtonPressGun("rSecondary"), toolTip = "Force a player to toggle invisibility mod.", legal = true},

                new Module { name = "Admin Punch Mod", method = Admin.AdminPunchMod, toolTip = "Flings people when you punch them if they're using the menu.", legal = true},

                new Module { name = "No Admin Indicator", enableMethod = Admin.EnableNoAdminIndicator, method = Admin.NoAdminIndicator, disableMethod = Admin.AdminIndicatorBack, toolTip = "Disables the cone that appears above your head to others with the menu.", legal = true}
            },

            ["Mod Givers"] = new[]
            {
                new Module { name = "Exit Admin Mod Givers", method =() => CurrentCategoryName = "Admin Mods", isTogglable = false, toolTip = "Returns you back to the Admin mods.", legal = true},
                new Module { name = "Give Fly Gun", method = Admin.AdminGiveFlyGun, toolTip = "Gives whoever you want fly when they hold their right thumb down if they're using console."},
                new Module { name = "Give Trigger Fly Gun", method = Admin.AdminGiveTriggerFlyGun, toolTip = "Gives whoever you want fly when they hold their trigger down if they're using console."},
                new Module { name = "Give Speed Boost Gun", method = Admin.AdminGiveSpeedGun, toolTip = "Gives whoever you want speed boost if they're using console."},
                new Module { name = "Give Low Gravity Gun", method = Admin.AdminGiveLowGravity, toolTip = "Gives whoever you want low gravity if they're using console."},
            },

        };

        public static bool IsEnabledCategory(string category) => category == "Enabled Mods" || category == "Enabled Settings";

        private static readonly Module favoriteHint = new Module { name = "Use left grip to favorite mods", label = true, legal = true };

        public static Module[] FavoriteRows()
        {
            List<Module> rows = favorites.Select(GetIndex).Where(module => module != null).ToList();
            if (rows.All(module => module.name == "Exit Favorite Mods"))
                rows.Add(favoriteHint);
            return rows.ToArray();
        }

        public static IEnumerable<Module> GetEnabledRows(string category, bool includeBack = true)
        {
            bool settings = category == "Enabled Settings";
            if (includeBack)
                yield return modules[category][0];
            if (!settings && !hideSettings)
                yield return GetIndex("Enabled Settings");

            var enabled = modules
                .Where(entry => entry.Key != "Anti Cheat Checks" && entry.Key.Contains("Settings") == settings && (!hideMacros || !entry.Key.Contains("Macro")))
                .SelectMany(entry => entry.Value)
                .Where(module => module != null && module.enabled && module.isTogglable)
                .Distinct()
                .OrderBy(module => module.RenderName);
            foreach (Module module in enabled)
                yield return module;
        }

        private static string _currentCategoryName = "Main";
        public static event Action OnCategoryChanged;

        private static int categoryChanges;

        // These change how the menu opens in VR, the PC menu still opens normally
        private static readonly HashSet<string> stuckMenuModes = new HashSet<string> { "Joystick Menu", "Watch Menu", "Physical Menu", "Bark Menu", "Wrist Menu", "Throwable Ring Menu" };

        public static string CurrentCategoryName
        {
            get => _currentCategoryName;
            set
            {
                if (value == GoreMods.Category && !GoreMods.Accepted)
                {
                    GoreMods.Ask(value, () => CurrentCategoryName = value);
                    return;
                }

                _currentCategoryName = value;
                categoryChanges++;
                pageNumber = 0;
                pageOffset = 0;

                OnCategoryChanged?.Invoke();
            }
        }

        private class CachedIndex
        {
            public string Name;
            public string Category;
            public int Index;
            public Module[] List;
            public int Version;
        }

        private static readonly Dictionary<string, CachedIndex> cacheGetIndex = new Dictionary<string, CachedIndex>();
        private static readonly CachedIndex[] indexSlots = new CachedIndex[1024];

        private static readonly AccessTools.FieldRef<Dictionary<string, Module[]>, int> dictionaryVersion = AccessTools.FieldRefAccess<Dictionary<string, Module[]>, int>("_version");
        private static Dictionary<string, Module[]> versionedModules;
        private static int versionedDictionary, versionedCount;
        private static int listsVersion;

        // Goes up whenever a category is added, removed or given a new array, no matter who did it
        private static int ListsVersion()
        {
            int version = dictionaryVersion(modules);
            if (version != versionedDictionary || modules.Count != versionedCount || !ReferenceEquals(modules, versionedModules))
            {
                versionedModules = modules;
                versionedDictionary = version;
                versionedCount = modules.Count;
                listsVersion++;
            }

            return listsVersion;
        }

        public static void EnterLegacyTab()
        {
            if (!allowLegacy)
            {
                iiMenu.Libraries.Audio.Sounds.PlayDanger();
                Prompt("The mods in this category are from older versions of the game and may not work, may be unstable, or may behave unexpectedly. Are you sure you would like to continue?", ("Yes", () =>
                    {
                        allowLegacy = true; CurrentCategoryName = "Legacy Mods";
                    }), ("No", null));
            }
            else CurrentCategoryName = "Legacy Mods";
        }

        public static Module GetIndex(string buttonText)
        {
            if (modules == null)
                return null;
            if (buttonText == null)
                return null;

            int version = ListsVersion();
            int slot = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(buttonText) & (indexSlots.Length - 1);
            CachedIndex cached = indexSlots[slot];
            if (!ReferenceEquals(cached?.Name, buttonText) && cacheGetIndex.TryGetValue(buttonText, out cached))
            {
                cached.Name = buttonText;
                indexSlots[slot] = cached;
            }

            if (cached != null)
            {
                if (cached.Version != version)
                {
                    modules.TryGetValue(cached.Category, out cached.List);
                    cached.Version = version;
                }

                if (cached.List != null && cached.Index < cached.List.Length)
                {
                    Module found = cached.List[cached.Index];
                    if (found != null && found.name == buttonText)
                        return found;
                }
            }

            Movement.FortniteEmotes.ReadListFor(buttonText);
            if (cacheGetIndex.Count == 0)
            {
                version = ListsVersion();
                foreach (KeyValuePair<string, Module[]> category in modules)
                    for (int i = 0; i < category.Value.Length; i++)
                    {
                        string name = category.Value[i]?.name;
                        if (name != null && !cacheGetIndex.ContainsKey(name))
                            cacheGetIndex[name] = new CachedIndex { Category = category.Key, Index = i, List = category.Value, Version = version };
                    }

                if (cacheGetIndex.TryGetValue(buttonText, out cached))
                    return cached.List[cached.Index];
            }

            foreach (KeyValuePair<string, Module[]> category in modules)
            {
                int moduleIndex = 0;
                foreach (Module module in category.Value)
                {
                    if (module.name == buttonText)
                    {
                        cached ??= cacheGetIndex[buttonText] = new CachedIndex();
                        cached.Category = category.Key;
                        cached.Index = moduleIndex;
                        cached.List = category.Value;
                        cached.Version = ListsVersion();
                        return module;
                    }
                    moduleIndex++;
                }
            }

            return null;
        }

        private const string DetectedCategory = "Detected Mods";
        private const string LegacyCategory = "Legacy Mods";

        /// <summary>Detected and legacy mods only turn on from inside their own category, or from a bind once it has been opened.</summary>
        public static bool IsLocked(Module module, string category = null)
        {
            if (module.enabled || !(module.detected || module.legacy)) return false;
            if ((module.detected && !allowDetected) || (module.legacy && !allowLegacy)) return true;

            return !toggledByBind && (category ?? CurrentCategoryName) != (module.detected ? DetectedCategory : LegacyCategory);
        }

        private static void RefuseLocked(Module module, string category)
        {
            string home = module.detected ? DetectedCategory : LegacyCategory;
            if ((category ?? CurrentCategoryName) != home)
                Notifications.SendFormat("red", "ERROR", $"This mod can only be turned on from the {home} category.");
            else if (module.detected && !allowDetected)
                Detected.EnterDetectedTab();
            else
                EnterLegacyTab();
        }

        // Anything flagged detected lives in the Detected Mods category, wherever it was declared
        [RunOnLaunch(LaunchPriority.Scene)]
        public static void MoveDetectedModules()
        {
            List<Module> moved = new List<Module>();
            foreach (string category in modules.Keys.ToList())
            {
                if (category == DetectedCategory) continue;

                Module[] detected = modules[category].Where(module => module.detected).ToArray();
                if (detected.Length == 0) continue;

                modules[category] = modules[category].Where(module => !module.detected).ToArray();
                moved.AddRange(detected);
            }

            if (moved.Count == 0) return;

            modules[DetectedCategory] = modules[DetectedCategory].Concat(moved).ToArray();
            cacheGetIndex.Clear();
            Array.Clear(indexSlots, 0, indexSlots.Length);
            Logs.Log($"Moved {moved.Count} detected mod(s) into the Detected Mods category.");
        }

        public static void AddCategory(string categoryName) =>
            modules.Add(categoryName, new Module[] { });

        public static void RemoveCategory(string categoryName) =>
            modules.Remove(categoryName);

        private static void MakeNameUnique(Module module)
        {
            if (GetIndex(module.name) == null)
                return;

            string baseName = module.name;
            int suffix = 2;
            while (GetIndex($"{baseName} ({suffix})") != null)
                suffix++;

            module.displayName ??= baseName;
            module.name = $"{baseName} ({suffix})";
            Logs.Log($"Duplicate button '{baseName}' renamed to '{module.name}'.");
        }

        public static void AddModule(string category, Module module, int index = -1)
        {
            MakeNameUnique(module);
            if (module.detected && category != DetectedCategory)
            {
                category = DetectedCategory;
                index = -1;
            }

            List<Module> moduleList = modules[category].ToList();
            if (index > 0)
                moduleList.Insert(index, module);
            else
                moduleList.Add(module);

            modules[category] = moduleList.ToArray();
        }

        public static void AddModules(string category, Module[] modulesToAdd, int index = -1)
        {
            foreach (Module module in modulesToAdd)
                MakeNameUnique(module);

            Module[] detectedToAdd = modulesToAdd.Where(module => module.detected).ToArray();
            if (category != DetectedCategory && detectedToAdd.Length > 0)
            {
                AddModules(DetectedCategory, detectedToAdd);
                modulesToAdd = modulesToAdd.Where(module => !module.detected).ToArray();
            }

            List<Module> moduleList = modules[category].ToList();
            if (index > 0)
            {
                for (int i = 0; i < modulesToAdd.Length; i++)
                    moduleList.Insert(index + i, modulesToAdd[i]);
            }
            else
                moduleList.AddRange(modulesToAdd);

            modules[category] = moduleList.ToArray();
        }

        public static void RemoveModule(string category, string name, int index = -1)
        {
            List<Module> moduleList = modules[category].ToList();
            if (index > 0)
                moduleList.RemoveAt(index);
            else
            {
                foreach (var module in moduleList.Where(module => module.name == name))
                {
                    moduleList.Remove(module);
                    break;
                }
            }

            modules[category] = moduleList.ToArray();
        }

        private static readonly List<Module> postActions = new List<Module>();
        public static void Postfix()
        {
            SpeedFov.Restore();
            try
            {
                foreach (Module button in postActions)
                {
                    if (button.postMethod == null) continue;

                    try { InvokeModule(button, button.postMethod); }
                    catch (Exception exc)
                    {
                        Logs.LogError($"Error with mod postMethod {button.name} at {exc.StackTrace}: {exc.Message}");
                    }
                }
            }
            catch (Exception exc)
            {
                Logs.LogError($"Error with postfix at {exc.StackTrace}: {exc.Message}");
            }

            postActions.Clear();
            SpeedFov.Update();
        }

        private static void InvokeModule(Module button, Action invoke)
        {
            if (button.rebindKey == null && button.customBind == null)
            {
                try { invoke(); }
                catch (Exception exc)
                {
                    Logs.LogError($"Error with mod {button.name} at {exc.StackTrace}: {exc.Message}");
                }
                return;
            }

            bool _leftPrimary = leftPrimary, _leftSecondary = leftSecondary;
            bool _rightPrimary = rightPrimary, _rightSecondary = rightSecondary;
            bool _leftGrab = leftGrab, _rightGrab = rightGrab;
            float _leftTrigger = leftTrigger, _rightTrigger = rightTrigger;
            bool _leftJoystickClick = leftJoystickClick, _rightJoystickClick = rightJoystickClick;

            if (OverwriteKeybinds && button.customBind != null)
            {
                leftPrimary = leftSecondary = rightPrimary = rightSecondary = true;
                leftGrab = rightGrab = true;
                leftTrigger = rightTrigger = 1f;
                leftJoystickClick = rightJoystickClick = true;
            }

            if (button.rebindKey != null)
            {
                float buttonAmount = button.rebindKey switch
                {
                    "A" => _rightPrimary ? 1f : 0f,
                    "B" => _rightSecondary ? 1f : 0f,
                    "X" => _leftPrimary ? 1f : 0f,
                    "Y" => _leftSecondary ? 1f : 0f,
                    "LG" => _leftGrab ? 1f : 0f,
                    "RG" => _rightGrab ? 1f : 0f,
                    "LT" => _leftTrigger,
                    "RT" => _rightTrigger,
                    "LJ" => _leftJoystickClick ? 1f : 0f,
                    "RJ" => _rightJoystickClick ? 1f : 0f,
                    _ => 0f
                };
                leftPrimary = leftSecondary = rightPrimary = rightSecondary = buttonAmount > 0.5f;
                leftGrab = rightGrab = buttonAmount > 0.5f;
                leftTrigger = rightTrigger = buttonAmount;
                leftJoystickClick = rightJoystickClick = buttonAmount > 0.5f;
            }

            try { invoke(); }
            catch (Exception exc)
            {
                Logs.LogError($"Error with mod {button.name} at {exc.StackTrace}: {exc.Message}");
            }

            if (button.rebindKey != null)
            {
                leftPrimary = _leftPrimary; leftSecondary = _leftSecondary;
                rightPrimary = _rightPrimary; rightSecondary = _rightSecondary;
                leftGrab = _leftGrab; rightGrab = _rightGrab;
                leftTrigger = _leftTrigger; rightTrigger = _rightTrigger;
                leftJoystickClick = _leftJoystickClick; rightJoystickClick = _rightJoystickClick;
            }

            if (!OverwriteKeybinds || button.customBind == null) return;
            leftPrimary = _leftPrimary; leftSecondary = _leftSecondary;
            rightPrimary = _rightPrimary; rightSecondary = _rightSecondary;
            leftGrab = _leftGrab; rightGrab = _rightGrab;
            leftTrigger = _leftTrigger; rightTrigger = _rightTrigger;
            leftJoystickClick = _leftJoystickClick; rightJoystickClick = _rightJoystickClick;
        }

        public static bool toggledByBind;
        public static bool enabledDirectly;

        public static void Toggle(string buttonText, bool fromMenu = false, bool ignoreForce = false, string category = null)
        {
            switch (buttonText)
            {
                case string option when option.StartsWith("PromptOption"):
                    {
                        Frontend.Prompts.SelectOption(int.Parse(option["PromptOption".Length..]));
                        break;
                    }
                case string field when field.StartsWith("ColorField"):
                    {
                        Frontend.Prompts.EditField(int.Parse(field["ColorField".Length..]));
                        break;
                    }
                case "PreviousPage":
                    {
                        if (dynamicAnimations)
                            lastClickedName = "PreviousPage";

                        pageNumber--;
                        if (pageNumber < 0)
                            pageNumber = LastPage;
                        break;
                    }
                case "QuickLeftWing":
                    quickLeftOpen = !quickLeftOpen;
                    break;
                case "QuickRightWing":
                    quickRightOpen = !quickRightOpen;
                    break;
                case "QuickCategoriesUp":
                    Frontend.Menu.quickCategoryOffset = Mathf.Max(0, Frontend.Menu.quickCategoryOffset - 6);
                    break;
                case "QuickCategoriesDown":
                    Frontend.Menu.quickCategoryOffset += 6;
                    break;
                case "QuickPlayersUp":
                    Frontend.Menu.quickPlayerOffset = Mathf.Max(0, Frontend.Menu.quickPlayerOffset - 6);
                    break;
                case "QuickPlayersDown":
                    Frontend.Menu.quickPlayerOffset += 6;
                    break;
                case "NextPage":
                    {
                        if (dynamicAnimations)
                            lastClickedName = "NextPage";

                        pageNumber++;
                        pageNumber %= LastPage + 1;
                        break;
                    }
                default:
                    {
                        Module target = Manager.GetIndex(buttonText);
                        if (target != null)
                        {
                            string newIndicator = $" {Bracket("green", "New")}";
                            if (target.displayName != null && target.displayName.Contains(newIndicator))
                            {
                                target.displayName = target.displayName.Replace(newIndicator, "");
                                if (target.displayName == target.name)
                                    target.displayName = target.name;
                            }

                            if (target.label)
                                return;

                            if (target.patreon && !Libraries.Networking.Patreon.LoggedIn)
                            {
                                if (fromMenu)
                                    Libraries.Networking.Patreon.RequestAccess(() => Toggle(target.name, false));
                                return;
                            }

                            if (fromMenu)
                                Backend.Telemetry.RecordModule(target.name, target.legacy, target.detected);

                            switch (fromMenu)
                            {
                                case true when !ignoreForce && menuButtonIndex != 2 && ((leftGrab && !joystickMenu) || (joystickMenu && rightJoystick.y > 0.5f && leftTrigger > 0.5f)):
                                    {
                                        if (IsBinding)
                                        {
                                            bool AlreadyBinded = false;
                                            string BindedTo = "";
                                            foreach (var Bind in ModBindings.Where(Bind => Bind.Value.Contains(target.name)))
                                            {
                                                AlreadyBinded = true;
                                                BindedTo = Bind.Key;
                                                break;
                                            }

                                            if (AlreadyBinded)
                                            {
                                                target.customBind = null;
                                                ModBindings[BindedTo].Remove(target.name);
                                                References.LocalRig.PlayHandTapLocal(48, rightHand, 0.4f);
                                                Preferences.Save();
                                                Notifications.SendFormat("purple", "BINDS", "Successfully unbinded mod.");
                                            }
                                            else
                                            {
                                                target.customBind = BindInput;
                                                ModBindings[BindInput].Add(target.name);
                                                References.LocalRig.PlayHandTapLocal(50, rightHand, 0.4f);
                                                Preferences.Save();
                                                Notifications.SendFormat("purple", "BINDS", $"Successfully binded mod to <color=green>{BindInput}</color>.");
                                            }
                                        }
                                        else
                                        {
                                            if (IsRebinding)
                                            {
                                                if (target.rebindKey != null)
                                                {
                                                    target.rebindKey = null;
                                                    References.LocalRig.PlayHandTapLocal(48, rightHand, 0.4f);
                                                    Preferences.Save();
                                                    Notifications.SendFormat("purple", "REBINDS", "Successfully rebinded mod to deafult.");
                                                }
                                                else
                                                {
                                                    target.rebindKey = BindInput;
                                                    References.LocalRig.PlayHandTapLocal(50, rightHand, 0.4f);
                                                    Preferences.Save();
                                                    Notifications.SendFormat("purple", "BINDS", "Successfully rebinded mod to {BindInput}.");
                                                }
                                            }
                                            else
                                            {
                                                if (target.name != "Exit Favorite Mods" && !disableFavoritingKeybind)
                                                {
                                                    if (favorites.Contains(target.name))
                                                    {
                                                        favorites.Remove(target.name);
                                                        References.LocalRig.PlayHandTapLocal(48, rightHand, 0.4f);
                                                        Preferences.Save();
                                                        Notifications.SendFormat("yellow", "FAVORITES", "Removed from favorites.");
                                                    }
                                                    else
                                                    {
                                                        favorites.Add(target.name);
                                                        References.LocalRig.PlayHandTapLocal(50, rightHand, 0.4f);
                                                        Preferences.Save();
                                                        Notifications.SendFormat("yellow", "FAVORITES", "Added to favorites.");
                                                    }
                                                }
                                            }
                                        }

                                        break;
                                    }
                                case true when !ignoreForce && menuButtonIndex != 3 && leftTrigger > 0.5f && !joystickMenu:
                                    {
                                        if (!quickActions.Contains(target.name))
                                        {
                                            quickActions.Add(target.name);
                                            References.LocalRig.PlayHandTapLocal(50, rightHand, 0.4f);
                                            Preferences.Save();
                                            Notifications.SendFormat("purple", "QUICK ACTIONS", "Added quick action button.");
                                        }
                                        else
                                        {
                                            quickActions.Remove(target.name);
                                            References.LocalRig.PlayHandTapLocal(48, rightHand, 0.4f);
                                            Preferences.Save();
                                            Notifications.SendFormat("purple", "QUICK ACTIONS", "Removed quick action button.");
                                        }

                                        break;
                                    }
                                case true when IsLocked(target, category):
                                    {
                                        RefuseLocked(target, category);
                                        break;
                                    }
                                case bool _ when !target.enabled && GoreMods.Blocked(target):
                                    {
                                        GoreMods.Ask(target.name, () => { if (!target.enabled) Toggle(target.name, false, true, category); });
                                        break;
                                    }
                                default:
                                    {
                                        if (target.isTogglable)
                                        {
                                            target.enabled = !target.enabled;
                                            Safety.RecordModUse(target.name, target.enabled ? "on" : "off");
                                            if (target.enabled)
                                            {
                                                if (fromMenu)
                                                    Notifications.SendFormat("green", "ENABLE", $"{target.toolTip}");

                                                enabledDirectly = fromMenu && !toggledByBind;
                                                if (target.enableMethod != null)
                                                    try { target.enableMethod.Invoke(); }
                                                    catch (Exception exc)
                                                    {
                                                        Logs.LogError(
                                                        $"Error with mod enableMethod {target.name} at {exc.StackTrace}: {exc.Message}");
                                                    }

                                                if (enabledDirectly && stuckMenuModes.Contains(target.name))
                                                    Notifications.SendTip($"If you get stuck with this mod on, press {KeyboardBind} on your keyboard to turn it off.");
                                            }
                                            else
                                            {
                                                if (fromMenu)
                                                    Notifications.SendFormat("red", "DISABLE", $"{target.toolTip}");

                                                Classes.GunLibrary.Release(target);

                                                if (target.disableMethod != null)
                                                    try { target.disableMethod.Invoke(); }
                                                    catch (Exception exc)
                                                    {
                                                        Logs.LogError(
                                                        $"Error with mod disableMethod {target.name} at {exc.StackTrace}: {exc.Message}");
                                                    }
                                            }

                                            if (!target.excludeFromSave)
                                                Preferences.SaveButton(target);

                                            int enabledButtons = 0;
                                            foreach (Module[] list in Manager.modules.Values)
                                                foreach (Module button in list)
                                                    if (button.enabled) enabledButtons++;

                                            if (enabledButtons >= 50)
                                                Achievements.Unlock(new Achievements.Achievement
                                                {
                                                    name = "Dedicated",
                                                    description = "Enable 50 mods at the same time.",
                                                    icon = "Images/Achievements/award.png"
                                                });

                                            if (enabledButtons >= 100)
                                                Achievements.Unlock(new Achievements.Achievement
                                                {
                                                    name = "Too Dedicated",
                                                    description = "Enable 100 mods at the same time.",
                                                    icon = "Images/Achievements/red-award.png"
                                                });
                                        }
                                        else
                                        {
                                            if (dynamicAnimations)
                                                lastClickedName = target.name;

                                            if (fromMenu)
                                                Notifications.SendFormat("green", "ENABLE", "" + target.toolTip);

                                            int categoryChangesBefore = categoryChanges;

                                            if (target.method != null)
                                                try { target.method.Invoke(); }
                                                catch (Exception exc)
                                                {
                                                    Logs.LogError(
                                                    $"Error with mod {target.name} at {exc.StackTrace}: {exc.Message}");
                                                }

                                            if (categoryChanges == categoryChangesBefore)
                                                Safety.RecordModUse(target.name, "used");

                                            if (fromMenu && isSearching && !clickGUI && !target.excludeFromSearch && categoryChanges != categoryChangesBefore)
                                                Notifications.SendTip("If you're trying to search for a category, you must exit searching to view its mods.");
                                        }

                                        if (target.warning && !warnedButtons.Contains(target.name))
                                        {
                                            warnedButtons.Add(target.name);
                                            Preferences.Save();

                                            Prompt($"<color=yellow>{target.name}</color> could get your account banned. This is not guaranteed. Do you still want to use it?", ("Yes", null), ("No", () => { if (target.isTogglable && target.enabled) Toggle(target.name); }));
                                        }

                                        break;
                                    }
                            }
                        }
                        else
                            Logs.LogError($"{buttonText} does not exist");

                        break;
                    }
            }

            iiMenu.Libraries.Interface.Notifications.arraylistVersion++;

            if (clickGUI) return;
            if (reloadHolds > 0) reloadHeld = true;
            else SoftReloadMenu();
        }

        private static int reloadHolds;
        private static bool reloadHeld;

        /// <summary>Runs something that toggles many mods, and rebuilds the menu once at the end instead of after every mod.</summary>
        public static void ReloadOnce(Action action)
        {
            reloadHolds++;
            try { action(); }
            finally
            {
                if (--reloadHolds == 0 && reloadHeld)
                {
                    reloadHeld = false;
                    if (!clickGUI) SoftReloadMenu();
                }
            }
        }

        public static void Toggle(Module buttonInfo, bool fromMenu = false, bool ignoreForce = false) =>
            Toggle(buttonInfo.name, fromMenu, ignoreForce);

        public static void ToggleIncremental(string buttonText, bool increment, bool reload = true, bool ignoreForce = false, string category = null)
        {
            Module target = Manager.GetIndex(buttonText);
            if (target != null)
            {
                if (isSearching)
                    LockSearch();

                string newIndicator = $" {Bracket("green", "New")}";
                if (target.displayName != null && target.displayName.Contains(newIndicator))
                {
                    target.displayName = target.displayName.Replace(newIndicator, "");
                    if (target.displayName == target.name)
                        target.displayName = target.name;
                }

                if (target.label)
                    return;

                switch (true)
                {
                    case true when !ignoreForce && menuButtonIndex != 2 && ((leftGrab && !joystickMenu) || (joystickMenu && rightJoystick.y > 0.5f && leftTrigger > 0.5f)):
                        {
                            if (IsBinding)
                            {
                                bool AlreadyBinded = false;
                                string BindedTo = "";
                                foreach (var Bind in ModBindings.Where(Bind => Bind.Value.Contains(target.name)))
                                {
                                    AlreadyBinded = true;
                                    BindedTo = Bind.Key;
                                    break;
                                }

                                if (AlreadyBinded)
                                {
                                    target.customBind = null;
                                    ModBindings[BindedTo].Remove(target.name);
                                    References.LocalRig.PlayHandTapLocal(48, rightHand, 0.4f);

                                    Notifications.SendFormat("purple", "BINDS", "Successfully unbinded mod.");
                                }
                                else
                                {
                                    target.customBind = BindInput;
                                    ModBindings[BindInput].Add(target.name);
                                    References.LocalRig.PlayHandTapLocal(50, rightHand, 0.4f);

                                    Notifications.SendFormat("purple", "BINDS", $"Successfully binded mod to <color=green>{BindInput}</color>.");
                                }
                            }
                            else
                            {
                                if (IsRebinding)
                                {
                                    if (target.rebindKey != null)
                                    {
                                        target.rebindKey = null;
                                        References.LocalRig.PlayHandTapLocal(48, rightHand, 0.4f);
                                        Notifications.SendFormat("purple", "REBINDS", "Successfully rebinded mod to deafult.");
                                    }
                                    else
                                    {
                                        target.rebindKey = BindInput;
                                        References.LocalRig.PlayHandTapLocal(50, rightHand, 0.4f);
                                        Notifications.SendFormat("purple", "BINDS", "Successfully rebinded mod to {BindInput}.");
                                    }
                                }
                                else
                                {
                                    if (target.name != "Exit Favorite Mods")
                                    {
                                        if (favorites.Contains(target.name))
                                        {
                                            favorites.Remove(target.name);
                                            References.LocalRig.PlayHandTapLocal(48, rightHand, 0.4f);

                                            Notifications.SendFormat("yellow", "FAVORITES", "Removed from favorites.");
                                        }
                                        else
                                        {
                                            favorites.Add(target.name);
                                            References.LocalRig.PlayHandTapLocal(50, rightHand, 0.4f);

                                            Notifications.SendFormat("yellow", "FAVORITES", "Added to favorites.");
                                        }
                                    }
                                }
                            }

                            break;
                        }
                    case true when !ignoreForce && menuButtonIndex != 3 && leftTrigger > 0.5f && !joystickMenu:
                        {
                            if (!quickActions.Contains(target.name))
                            {
                                quickActions.Add(target.name);
                                References.LocalRig.PlayHandTapLocal(50, rightHand, 0.4f);

                                Notifications.SendFormat("purple", "QUICK ACTIONS", "Added quick action button.");
                            }
                            else
                            {
                                quickActions.Remove(target.name);
                                References.LocalRig.PlayHandTapLocal(48, rightHand, 0.4f);

                                Notifications.SendFormat("purple", "QUICK ACTIONS", "Removed quick action button.");
                            }

                            break;
                        }
                    case true when IsLocked(target, category):
                        {
                            RefuseLocked(target, category);
                            break;
                        }
                    default:
                        {
                            if (dynamicAnimations)
                                lastClickedName = buttonText + (increment ? "+" : "-");

                            bool boost = incrementalBoost && rightGrab;
                            if (increment)
                            {
                                Notifications.SendFormat("green", "INCREMENT", $"{target.toolTip}");

                                if (target.enableMethod != null)
                                {
                                    if (boost)
                                        for (int i = 0; i < 5; i++)
                                        {
                                            try { target.enableMethod.Invoke(); }
                                            catch (Exception exc)
                                            {
                                                Logs.LogError($"Error with a mod's enableMethod {target.name} at {exc.StackTrace}: {exc.Message}");
                                            }
                                        }
                                    else
                                        try { target.enableMethod.Invoke(); }
                                        catch (Exception exc)
                                        {
                                            Logs.LogError($"Error with a mod's enableMethod {target.name} at {exc.StackTrace}: {exc.Message}");
                                        }
                                }
                                else if (target.cycleValue != null)
                                {
                                    int steps = boost ? 5 : 1;
                                    for (int i = 0; i < steps; i++)
                                    {
                                        try { target.cycleValue.Invoke(true); }
                                        catch (Exception exc)
                                        {
                                            Logs.LogError($"Error with a mod's cycleValue {target.name} at {exc.StackTrace}: {exc.Message}");
                                        }
                                    }
                                }
                            }
                            else
                            {
                                Notifications.SendFormat("red", "DECREMENT", $"{target.toolTip}");

                                if (target.disableMethod != null)
                                {
                                    if (boost)
                                        for (int i = 0; i < 5; i++)
                                        {
                                            try { target.disableMethod.Invoke(); }
                                            catch (Exception exc)
                                            {
                                                Logs.LogError($"Error with a mod's disableMethod {target.name} at {exc.StackTrace}: {exc.Message}");
                                            }
                                        }
                                    else
                                        try { target.disableMethod.Invoke(); }
                                        catch (Exception exc)
                                        {
                                            Logs.LogError($"Error with a mod's disableMethod {target.name} at {exc.StackTrace}: {exc.Message}");
                                        }
                                }
                                else if (target.cycleValue != null)
                                {
                                    int steps = boost ? 5 : 1;
                                    for (int i = 0; i < steps; i++)
                                    {
                                        try { target.cycleValue.Invoke(false); }
                                        catch (Exception exc)
                                        {
                                            Logs.LogError($"Error with a mod's cycleValue {target.name} at {exc.StackTrace}: {exc.Message}");
                                        }
                                    }
                                }
                            }

                            break;
                        }
                }
            }
            else
                Logs.LogError($"{buttonText} does not exist");

            if (!clickGUI && reload)
                SoftReloadMenu();
        }

        private static readonly List<Module> activeModules = new List<Module>();
        private static readonly List<int> activeRanks = new List<int>();
        private static int activeVersion = -1;
        private static int activeLists = -1;

        private static void RefreshActiveModules(bool force = false)
        {
            int lists = ListsVersion();
            if (!force && activeVersion == Module.StateVersion && activeLists == lists)
                return;

            activeModules.Clear();
            activeRanks.Clear();

            int rank = 0;
            foreach (Module[] buttonList in modules.Values)
            {
                foreach (Module button in buttonList)
                {
                    if (button.enabled || button.label)
                    {
                        activeModules.Add(button);
                        activeRanks.Add(rank);
                    }
                    rank++;
                }
            }

            activeVersion = Module.StateVersion;
            activeLists = lists;
        }

        private static int FirstActiveIndexAfter(int rank)
        {
            int index = 0;
            while (index < activeRanks.Count && activeRanks[index] <= rank)
                index++;

            return index;
        }

        public static void Prefix()
        {
            if (!HasLoaded)
            {
                HasLoaded = true;

                try
                {
                    Instance.Launch();
                }
                catch (Exception exc)
                {
                    Logs.LogError($"Error with prefix at {exc.StackTrace}: {exc.Message}");
                    return;
                }
            }

            bool frameReady;
            try { frameReady = Frontend.Core.UpdateFrame(); }
            catch (Exception exc) { Logs.LogError($"Error with UpdateFrame at {exc.StackTrace}: {exc.Message}"); return; }
            if (!frameReady) return;

            try
            {
                #region Execute Mods

                Plugins.ExecuteUpdate();

                RefreshActiveModules();
                for (int i = 0; i < activeModules.Count; i++)
                {
                    Module button = activeModules[i];
                    if (!(button.enabled || button.label)) continue;
                    if (button.method == null && button.postMethod == null) continue;
                    if (button.patreon && !Libraries.Networking.Patreon.LoggedIn) continue;
                    if (button.postMethod != null) postActions.Add(button);
                    if (button.firstFrame) button.firstFrame = false;
                    else if (button.method != null)
                    {
                        if (button.detected && !allowDetected) continue;
                        if (button.legacy && !allowLegacy) continue;
                        if (GoreMods.Blocked(button)) continue;
                        Classes.GunLibrary.RunningModule = button;
                        InvokeModule(button, button.method);
                        Classes.GunLibrary.RunningModule = null;
                    }

                    // A mod toggled something: rebuild and resume after this module, like a live walk of every module would.
                    if (activeVersion == Module.StateVersion) continue;
                    int rank = activeRanks[i];
                    RefreshActiveModules(true);
                    i = FirstActiveIndexAfter(rank) - 1;
                }
                #endregion
            }
            catch (Exception exc)
            {
                Logs.LogError($"Error with prefix at {exc.StackTrace}: {exc.Message}");
            }
        }

        /// <summary>Modules matching the current search text, honoring No Global Search, detected and legacy gating.</summary>
        public static List<Module> SearchModules()
        {
            if (lockedSearch != null)
            {
                if (lockedSearchKey == SearchKey)
                    return lockedSearch;

                lockedSearch = null;
            }

            if (SearchUnchanged())
                return foundModules;

            string query = keyboardInput.Replace(" ", "").ToLower();
            List<Module> results = new List<Module>();

            if (nonGlobalSearch && CurrentCategoryName != "Main")
            {
                foreach (Module v in modules[CurrentCategoryName])
                    if (SearchMatches(v, query))
                        results.Add(v);

                SortSearchResults(results, query);
                return foundModules = results;
            }

            foreach (KeyValuePair<string, Module[]> categoryEntry in modules)
            {
                if ((categoryEntry.Key == "Admin Mods" || categoryEntry.Key == "Mod Givers") && !Backend.Console.IsAdmin)
                    continue;

                foreach (Module v in categoryEntry.Value)
                {
                    if ((v.detected && !allowDetected) || (v.legacy && !allowLegacy))
                        continue;

                    if (SearchMatches(v, query))
                        results.Add(v);
                }
            }

            SortSearchResults(results, query);
            return foundModules = results;
        }

        private static List<Module> foundModules;
        private static (string, string, bool, bool, bool) foundKey;
        private static bool foundAdmin;
        private static int foundDetected;
        private static Dictionary<string, int> foundPriorities;
        private static readonly List<Module> searchedModules = new List<Module>();
        private static readonly List<string> searchedNames = new List<string>();

        // Labels can change at any time, so every one is compared with what the last search saw
        private static bool SearchUnchanged()
        {
            bool unchanged = foundModules != null && foundKey == SearchKey && foundAdmin == Backend.Console.IsAdmin && foundPriorities == SearchPriorities;
            int count = 0, detected = 0;
            foreach (Module[] list in modules.Values)
                foreach (Module module in list)
                {
                    if (module.detected) detected++;
                    string name = module.RenderName;
                    if (count == searchedModules.Count)
                    {
                        searchedModules.Add(module);
                        searchedNames.Add(name);
                        unchanged = false;
                    }
                    else if (!ReferenceEquals(searchedModules[count], module) || (!ReferenceEquals(searchedNames[count], name) && searchedNames[count] != name))
                    {
                        searchedModules[count] = module;
                        searchedNames[count] = name;
                        unchanged = false;
                    }
                    count++;
                }

            unchanged &= detected == foundDetected;
            foundDetected = detected;
            if (count != searchedModules.Count)
            {
                searchedModules.RemoveRange(count, searchedModules.Count - count);
                searchedNames.RemoveRange(count, searchedNames.Count - count);
                unchanged = false;
            }

            foundKey = SearchKey;
            foundAdmin = Backend.Console.IsAdmin;
            foundPriorities = SearchPriorities;
            if (!unchanged) foundModules = null;
            return unchanged;
        }

        private static List<Module> lockedSearch;
        private static (string, string, bool, bool, bool) lockedSearchKey;
        private static (string, string, bool, bool, bool) SearchKey =>
            (keyboardInput, CurrentCategoryName, nonGlobalSearch, allowDetected, allowLegacy);

        /// <summary>Keeps the search results as they are until the search changes, so a button that renames itself stays in place.</summary>
        private static void LockSearch()
        {
            lockedSearch = SearchModules();
            lockedSearchKey = SearchKey;
        }

        public static void UnlockSearch() => lockedSearch = null;

        private static void SortSearchResults(List<Module> results, string query)
        {
            var keyed = results
                .Select(m => (module: m, rank: SearchRank(m, query), name: m.RenderName.ClearTags()))
                .ToList();

            keyed.Sort((a, b) =>
            {
                int rank = b.rank.CompareTo(a.rank);
                return rank != 0 ? rank : string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase);
            });

            results.Clear();
            for (int i = 0; i < keyed.Count; i++)
                results.Add(keyed[i].module);
        }

        private static Dictionary<string, int> SearchPriorities = BuildSearchPriorities();

        private static Dictionary<string, int> BuildSearchPriorities()
        {
            string[] names =
            {
                "Disconnect", "Tag All", "Platforms", "Soundboard", "Speed Boost", "Players", "Tag Gun", "Join Random",
                "Trigger Platforms", "Weeping Angel", "Steam Long Arms", "Grip Speed Boost", "Menu Settings",
                "Instant Crash Gun", "Tag Self", "Spider Walk", "Fortnite Emotes", "Shaders", "Weeping Angel Chase",
                "120 FOV", "WASD Fly", "Join Last Room", "Walk Simulator", "Projectile Lag Gun", "120 FPS",
                "PBBV Walk", "Emote TAKE THE L", "Flip", "Multiplied Long Arms", "Lag Gun", "Head Gun", "Frozone",
                "Stick Long Arms", "Rig Gun", "Fake Kick Gun", "Become Player Gun", "Rainbow Color",
                "No Finger Movement", "Air Swim", "Shiny Menu", "Water Splash All", "Spider Crawl", "Self Bot",
                "Annoy Player Gun", "Strobe Color", "Narrate Text", "Constant Noclip", "Spider Man", "Iron Man",
                "Velocity Long Arms", "Intercourse Gun", "Round Menu", "Flush RPCs", "Crystallize Menu",
                "Portal Gun", "Dynamic Speed Boost", "Tag Bot", "Flash Color", "Day Time", "Size Changer",
                "Projectile Gun", "Fullbright", "Jumpscare Gun", "Masturbate", "Slap", "Menu Networking",
                "Grappling Hooks", "Horizontal Long Arms", "Spaz Full Body", "Schizophrenic Gun",
                "Shutdown Headset Gun", "Upside Down Head", "Emote DANCE MOVES", "Broken Neck", "Spin Head X"
            };

            return RankSearchNames(names);
        }

        private static Dictionary<string, int> RankSearchNames(string[] names)
        {
            Dictionary<string, int> priorities = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < names.Length; i++)
                priorities[names[i]] = Mathf.Max(1, 100 - i);

            return priorities;
        }

        public static IEnumerator LoadSearchPriorities()
        {
            using UnityWebRequest request = UnityWebRequest.Get(PluginInfo.ServerAPI + "/popularmods");
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Logs.LogError($"Could not load /popularmods: {request.error}");
                yield break;
            }

            try
            {
                string[] names = JsonConvert.DeserializeObject<string[]>(request.downloadHandler.text);
                if (names != null && names.Length > 0)
                    SearchPriorities = RankSearchNames(names);
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }

        private static int SearchRank(Module v, string query)
        {
            string name = v.name.Replace(" ", "").ToLower();
            string render = v.RenderName.ClearTags().Replace(" ", "").ToLower();

            int match = render == query || name == query ? 4
                : render.StartsWith(query) || name.StartsWith(query) ? 3
                : v.aliases != null && v.aliases.Any(a => a.Replace(" ", "").ToLower().StartsWith(query)) ? 2
                : 1;

            int priority = v.searchPriority > 0 ? v.searchPriority
                : SearchPriorities.TryGetValue(v.name, out int known) ? known : 0;

            int score = match * 1000 + Mathf.Min(priority, 100) * 2 - Mathf.Min(render.Length, 99);
            return name.StartsWith("exit ") || name.EndsWith(" mods") ? score - 100000 : score;
        }

        private static bool SearchName(string name, string query)
        {
            string clean = name.ClearTags();
            if (clean.Replace(" ", "").ToLower().Contains(query))
                return true;

            if (!clean.Contains("Scale") && !clean.Contains("Size"))
                return false;

            string swapped = System.Text.RegularExpressions.Regex.Replace(clean, @"Scale|Size", m => m.Value == "Scale" ? "Size" : "Scale");
            return swapped != clean && swapped.Replace(" ", "").ToLower().Contains(query);
        }

        private static bool SearchMatches(Module v, string query)
        {
            if (v.excludeFromSearch)
                return false;

            try
            {
                if (SearchName(v.RenderName, query))
                    return true;

                if (v.aliases != null)
                    foreach (string alias in v.aliases)
                        if (SearchName(alias, query))
                            return true;
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }

            return false;
        }

        public static Module[] AlphabetizeModules(Module[] array)
        {
            if (array.Length <= 1)
                return array;

            return new[] { array[0] }.Concat(array.Skip(1).OrderBy(m => m.name)).ToArray();
        }

        public static string[] InfosToStrings(Module[] array) =>
            array.Select(button => button.name).ToArray();

        public static Module[] StringsToInfos(string[] array) =>
            array.Select(Manager.GetIndex).ToArray();

        public static string[] Alphabetize(string[] array)
        {
            if (array.Length <= 1)
                return array;

            string first = array[0];
            string[] others = array.Skip(1).OrderBy(s => s).ToArray();
            return new[] { first }.Concat(others).ToArray();
        }

        public static string[] AlphabetizeNoSkip(string[] array)
        {
            if (array.Length <= 1)
                return array;

            string[] others = array.OrderBy(s => s).ToArray();
            return others.ToArray();
        }

        public static int LastPage => Math.Max(0, (DisplayedItemCount + MenuPageSpan - 1) / MenuPageSpan - 1);
        public static bool incrementalBoost;
        public static bool OverwriteKeybinds;
        public static bool disableFavoritingKeybind;

        [RunOnLaunch(LaunchPriority.ModuleTags)]
        public static void TagNewModules()
        {
            try
            {
                string allButtonsPath = $"{PluginInfo.BaseDirectory}/AllButtons.txt";

                string[] newButtonNames = modules.Values
                        .SelectMany(list => list)
                        .Select(button => button.name)
                        .ToArray();

                if (File.Exists(allButtonsPath))
                {
                    HashSet<string> oldButtonNames = new HashSet<string>(File.ReadAllText(allButtonsPath).Split("\n"));

                    foreach (string name in newButtonNames)
                    {
                        if (oldButtonNames.Contains(name)) continue;
                        Module button = GetIndex(name);
                        string buttonText = button.RenderName;
                        button.displayName ??= buttonText + $" {Bracket("green", "New")}";
                    }
                }

                File.WriteAllText(allButtonsPath, string.Join("\n", newButtonNames));
            }
            catch (Exception swallowed) { Logs.Debug(swallowed); }
        }
    }
}

namespace iiMenu.Modules
{
public class UpdateButtonText : MonoBehaviour
{
    public Module button;
    public int buttonIndex;
    public float offset;
    public float columnY;
    public bool hasSettingsButton;

    private TextMeshPro tmp;
    private UIColors colorChanger;
    private bool initialized;
    private string lastRendered;
    private string lastName, lastRebind, lastBind;
    private float nextTextCheck;

    public float widthScale = 1f;
    public void Init(Module b, int idx, float off, float colY = 0f)
    {
        button = b;
        buttonIndex = idx;
        offset = off;
        columnY = colY;

        EnsureReferences();
        ApplyLayout();
        initialized = true;
    }

    private void EnsureReferences()
    {
        if (tmp == null) tmp = GetComponent<TextMeshPro>();
        if (colorChanger == null)
            colorChanger = GetComponent<UIColors>() ?? gameObject.AddComponent<UIColors>();
    }

    private void ApplyLayout()
    {
        RectTransform textTransform = tmp.rectTransform;
        textTransform.localPosition = Vector3.zero;
        textTransform.sizeDelta = new Vector2(button != null && button.incremental && incrementalButtons || hasSettingsButton ? .18f : .2f, .03f * (ButtonSize / 0.1f));
        textTransform.sizeDelta = new Vector2(textTransform.sizeDelta.x * widthScale, textTransform.sizeDelta.y);
        if (noAutoSizeText) textTransform.sizeDelta = new Vector2(9f, 0.015f * overflowTextScale);
        if (hideTextOnCamera) textTransform.gameObject.layer = 19;
        textTransform.localPosition = new Vector3(.064f, columnY * menuLayout.localScale.y, .111f - offset / 2.6f);
        textTransform.localRotation = Quaternion.Euler(180f, 90f, 90f);

        tmp.font = activeFont;
        tmp.spriteAsset = ButtonSpriteSheet;
        tmp.richText = true;
        tmp.fontSize = 1;
        bool leftRow = (templateQuirks & QuirkLeftRows) != 0 && buttonIndex > -1 && !(button != null && button.incremental && incrementalButtons);
        if (leftRow) textTransform.sizeDelta = new Vector2((thinMenu ? 0.9f : 1.3f) * 0.27f, textTransform.sizeDelta.y * 0.65f);
        tmp.alignment = checkMode || leftRow ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
        tmp.fontStyle = activeFontStyle;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0;

        if (iiMenu.Frontend.Menu.QuickActive && buttonIndex > -1)
            iiMenu.Frontend.Menu.PlaceQuickTileText(tmp, button, buttonIndex);
    }

    public void UpdateText()
    {
        if (!initialized || button == null) return;
        EnsureReferences();
        ApplyLayout();

        string targetButtonText = ButtonText();
        lastRendered = targetButtonText;
        tmp.SafeSetText(targetButtonText);
        FollowMenuSettings(tmp);

        if (joystickMenu && buttonIndex == joystickButtonSelected && themeType == 30)
            tmp.color = Color.red;
        else
            colorChanger.colors = textColors[button.enabled ? 2 : 1];
    }

    private void LateUpdate()
    {
        if (!initialized || button == null || tmp == null) return;

        if (Time.unscaledTime >= nextTextCheck || button.RenderName != lastName || button.rebindKey != lastRebind || button.customBind != lastBind || string.IsNullOrEmpty(tmp.text))
        {
            nextTextCheck = Time.unscaledTime + 0.1f;
            lastName = button.RenderName;
            lastRebind = button.rebindKey;
            lastBind = button.customBind;

            string targetButtonText = ButtonText();

            if (lastRendered != targetButtonText || string.IsNullOrEmpty(tmp.text))
            {
                lastRendered = targetButtonText;
                tmp.SafeSetText(targetButtonText);
                FollowMenuSettings(tmp);
            }
        }

        if (joystickMenu && buttonIndex == joystickButtonSelected && themeType == 30)
            tmp.color = Color.red;
        else
        {
            ExtGradient colors = textColors[button.enabled ? 2 : 1];
            if (colorChanger == null && AlreadyColored(colors)) return;

            EnsureReferences();
            colorChanger.colors = colors;
        }
    }

    // UIColors removes itself after applying a flat color, so only add it again when it would change something
    private bool AlreadyColored(ExtGradient colors)
    {
        if (rainbowText || colors == null || colors.customColor != null || colors.transparent || !colors.IsFlat()) return false;

        Color flat = colors.colors[0].color;
        if (!gradientText) return tmp.color == flat;

        VertexGradient applied = tmp.colorGradient;
        return tmp.color == Color.white && tmp.enableVertexGradient && applied.topLeft == flat && applied.topRight == flat && applied.bottomLeft == flat && applied.bottomRight == flat;
    }

    private string ButtonText()
    {
        string targetButtonText = button.RenderName;

        if ((templateQuirks & QuirkLeftRows) != 0 && buttonIndex > -1 && Manager.modules.ContainsKey(button.name) && button.name != Manager.CurrentCategoryName)
            targetButtonText += "<pos=92%>›";

        if (button.detected)
            targetButtonText = $"<color=red>{targetButtonText}</color>";

        if (adaptiveButtons)
        {
            switch (Controllers.GetLeftControllerType())
            {
                case Controllers.ControllerType.ValveIndex:
                    targetButtonText = targetButtonText.Replace("<color=green>X</color>", "<color=green>LA</color>");
                    targetButtonText = targetButtonText.Replace("<color=green>Y</color>", "<color=green>LB</color>");
                    break;
                case Controllers.ControllerType.VIVE:
                    targetButtonText = targetButtonText.Replace("<color=green>X</color>", "<color=green>LTP</color>");
                    break;
                case Controllers.ControllerType.SteamFrame:
                    targetButtonText = targetButtonText.Replace("<color=green>X</color>", "<color=green>DD</color>");
                    targetButtonText = targetButtonText.Replace("<color=green>Y</color>", "<color=green>DU</color>");
                    break;
            }
            switch (Controllers.GetRightControllerType())
            {
                case Controllers.ControllerType.ValveIndex:
                    targetButtonText = targetButtonText.Replace("<color=green>A</color>", "<color=green>RA</color>");
                    targetButtonText = targetButtonText.Replace("<color=green>B</color>", "<color=green>RB</color>");
                    break;
                case Controllers.ControllerType.VIVE:
                    targetButtonText = targetButtonText.Replace("<color=green>A</color>", "<color=green>RTP</color>");
                    break;
            }
        }

        if (button.rebindKey != null && targetButtonText.Contains("</color><color=grey>]</color>"))
        {
            targetButtonText = targetButtonText.Split("<color=grey>[</color><color=green>")[0]
                + "<color=grey>[</color><color=green>"
                + button.rebindKey
                + "</color><color=grey>]</color>";
        }

        if (button.customBind != null)
        {
            if (targetButtonText.Contains("</color><color=grey>]</color>"))
                targetButtonText = targetButtonText.Replace("</color><color=grey>]</color>", $"/{button.customBind}</color><color=grey>]</color>");
            else
                targetButtonText += $" {Bracket("green", button.customBind)}";
        }

        if (inputTextColor != "green")
            targetButtonText = targetButtonText.Replace(" <color=grey>[</color><color=green>", $" <color=grey>[</color><color={inputTextColor}>");

        if (button.master)
            targetButtonText += $" {Bracket(iiMenu.Core.Networking.IsMasterClient ? inputTextColor : "red", "Master")}";

        if (button.subscription)
            targetButtonText += $" {Bracket(GorillaTagScripts.SubscriptionManager.IsLocalSubscribed() ? inputTextColor : "yellow", "VIM")}";

        if (button.clientSided)
            targetButtonText += $" {Bracket("#00FFFF", "CS")}";

        targetButtonText = FixTMProTags(targetButtonText);
        targetButtonText = FollowMenuSettings(targetButtonText, true);

        if (button.warning)
            targetButtonText = $"<color=yellow>{targetButtonText}</color>";

        if (favorites.Contains(button.name))
            targetButtonText = $"    {targetButtonText}    <sprite name=\"Favorite\">";

        return targetButtonText;
    }
}
}

/*
The mod cemetary
Every mod listed below has been removed from the menu, for one reason or another

new Module { name = "Free Up Room", method =() => Overpowered.PromptWiretapCrash(Overpowered.WiretapCrashMode.Highest), isTogglable = false, toolTip = "Joins a room voice lobby (no PUN join) and crashes the highest-actor player, freeing a slot." },
new Module { name = "Crash Master in Room", method =() => Overpowered.PromptWiretapCrash(Overpowered.WiretapCrashMode.Lowest), isTogglable = false, toolTip = "Joins a room voice lobby (no PUN join) and crashes the lowest-actor player (the master)." },
new Module { name = "Crash All in Room", method =() => Overpowered.PromptWiretapCrash(Overpowered.WiretapCrashMode.All), isTogglable = false, toolTip = "Joins a room voice lobby (no PUN join) and crashes everyone in it." },
new Module { name = "Crash Room", method = Overpowered.CrashRoomPrompt, isTogglable = false, toolTip = "Crashes an entire room voice lobby from the outside, without joining their game." },
new Module { name = "Instant Crash Gun", method = Overpowered.InstantCrashGun, toolTip = "Crashes whoever your hand desires, using the right payload for their platform." },
new Module { name = "Instant Crash All", method = Overpowered.InstantCrashAll, toolTip = "Crashes everyone in the room, using the right payload for each player." },
new Module { name = "Instant Crash On Touch", method = Overpowered.InstantCrashOnTouch, toolTip = "Crashes whoever touches you, using the right payload for their platform." },
new Module { name = "Instant Crash on Cosmetic Touch", method = Overpowered.InstantCrashOnCosmeticTouch, toolTip = "Hitting a player on the head with a held holdable cosmetic crashes them, using the right payload." },
new Module { name = "Leaderboard Crash", method = Overpowered.LeaderboardCrash, disableMethod = Overpowered.DisableLeaderboardCrash, toolTip = "Crashes anyone who hits Report on the scoreboard." },
new Module { name = "Anti Report Crash", method = Overpowered.AntiReportCrash, toolTip = "Crashes whoever tries to report you." },

new Module { name = "Steam Crash Gun", method = Overpowered.SteamCrashGun, toolTip = "Crashes whoever your hand desires using the selected crash method." },
new Module { name = "Steam Crash All", method = Overpowered.SteamCrashAll, toolTip = "Crashes everyone in the room using the selected crash method." },
new Module { name = "Steam Crash On Touch", method = Overpowered.SteamCrashOnTouch, toolTip = "Crashes whoever touches you using the voice stream. Steam/PC/Rift only." },
new Module { name = "Steam Crash on Cosmetic Touch", method = Overpowered.CrashOnCosmeticTouch, toolTip = "Hitting a Steam/PC/Rift player on the head with a held holdable cosmetic crashes them." },

new Module { name = "Quest Crash Gun", method = Overpowered.QuestCrashGun, toolTip = "Crashes whoever your hand desires using the voice stream. Quest only." },
new Module { name = "Quest Crash All", method = Overpowered.QuestCrashAll, toolTip = "Crashes every Quest player in the room using the voice stream." },
new Module { name = "Quest Crash On Touch", method = Overpowered.QuestCrashOnTouch, toolTip = "Crashes whoever touches you using the voice stream. Quest only." },
new Module { name = "Quest Crash on Cosmetic Touch", method = Overpowered.QuestCrashOnCosmeticTouch, toolTip = "Hitting a Quest player on the head with a held holdable cosmetic crashes them." },
//new Module { name = $"Projectile Crash Gun", method = Projectile.ProjectileCrashGun, toolTip = "Lags whoever your hand desires using the popcorn ball projectiles."},
//new Module { name = $"Projectile Crash All", method = Projectile.ProjectileCrashAll, toolTip = "Lags everybody in the room using the popcorn ball projectiles."},
new ButtonInfo { name = "Kick Master Client", enableMethod = () => Overpowered.kickCoroutine = Coroutines.instance.StartCoroutine(Overpowered.KickMasterClient()), method =() => { if (Overpowered.kickCoroutine == null) Toggle("Kick Master Client"); }, disableMethod =() => { ViewSerialization.OverrideSerialization = null; Overpowered.kickCoroutine = null; }, toolTip = "Kicks the master client from the room." },
new ButtonInfo { name = "Kick Gun", method = Overpowered.KickGun, disableMethod =() => { ViewSerialization.OverrideSerialization = null; Overpowered.kickCoroutine = null; }, toolTip = "Kick whoever your hand desires, if they are master client. Credits to Rexon for making such a stupid mod." },
new ButtonInfo { name = "Kick All", enableMethod = () => Overpowered.kickCoroutine = Coroutines.instance.StartCoroutine(Overpowered.KickAll()), method =() => { if (Overpowered.kickCoroutine == null) Toggle("Kick All"); }, disableMethod =() => { ViewSerialization.OverrideSerialization = null; Overpowered.kickCoroutine = null; }, toolTip = "Kicks everyone above you from the room." },

new ButtonInfo { name = "Lag Gun", method = Overpowered.LagGun, toolTip = "Lags whoever your hand desires."},
new ButtonInfo { name = "Lag All", method = Overpowered.LagAll, toolTip = "Lags everyone in the room."},
new ButtonInfo { name = "Lag Aura", method = Overpowered.LagAura, toolTip = "Lags players nearby you."},

new ButtonInfo { name = "Core Minigun <color=grey>[</color><color=green>G</color><color=grey>]</color>", method =() => OverpoweredObjectMinigun(166197108), toolTip = "Spawns collectible cores out of your hand."},

new ButtonInfo { name = "Noclip Gun", method =() => Overpowered.NoclipGun(), toolTip = "Makes whoever your hand desires clip through the floor."},
new ButtonInfo { name = "Noclip All <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.NoclipAll(), toolTip = "Makes everyone clip through the floor when holding <color=green>trigger</color>."},

new ButtonInfo { name = "Lag Gun", method =() => Overpowered.LagGun(), toolTip = "Lags whoever your hand desires."},
new ButtonInfo { name = "Lag All <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.LagAll(), toolTip = "Lags everybody in the lobby when holding <color=green>trigger</color>."},

new ButtonInfo { name = "Lag Spike Gun", method =() => Overpowered.LagSpikeGun(), toolTip = "Lags whoever your hand desires hard, but with a delay."},
new ButtonInfo { name = "Lag Spike All <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.LagSpikeAll(), toolTip = "Lags everybody in the lobby when holding <color=green>trigger</color> hard, but with a delay."},

new ButtonInfo { name = "Virtual Stump Kick Gun", method =() => Overpowered.VirtualStumpKickGun(), toolTip = "Kicks whoever your hand desires in the custom map."},
new ButtonInfo { name = "Virtual Stump Kick All <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.VirtualStumpKickAll(), toolTip = "Kicks everybody in the custom map when holding <color=green>trigger</color>."},

new ButtonInfo { name = "Crash All <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.CrashAll(), toolTip = "Crashes everybody in the room when holding <color=green>trigger</color>."},

new ButtonInfo { name = "Rec Room Body", method =() => Rig.RecRoomBody(), disableMethod =() => Movement.FixBody(), toolTip = "Makes your body rotate like a Rec Room character."},
new ButtonInfo { name = "Glasses on Grip <color=grey>[</color><color=green>G</color><color=grey>]</color>", method =() => Fun.GlassesOnGrip(), toolTip = "Equips glasses when you put your hand up to your face and press <color=green>grip</color>."},

new ButtonInfo { name = "Master Crash Gun", method =() => Overpowered.MasterCrashGun(), toolTip = "Crashes whoever your hand desires if you're master client."},
new ButtonInfo { name = "Master Crash All <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.MasterCrashAll(), toolTip = "Crashes everybody in the room when holding <color=green>trigger</color> if you're master client."},

new ButtonInfo { name = "Attic Anti Report", enableMethod =() => Master.EnableAtticAntiReport(), method =() => Master.AtticAntiReport(), toolTip = "Automatically builds a block around your report button."},

new ButtonInfo { name = "Attic Draw Gun", method =() => Master.AtticDrawGun(), toolTip = "Draw wherever your hand desires."},
new ButtonInfo { name = "Attic Build Gun", method =() => Master.AtticBuildGun(), toolTip = "Draw wherever your hand desires with no delay."},
new ButtonInfo { name = "Attic Tower Gun", method =() => Master.AtticTowerGun(), toolTip = "Builds a tower wherever your hand desires."},

new ButtonInfo { name = "Attic Freeze Gun", method =() => Master.AtticFreezeGun(), toolTip = "Freeze whoever your hand desires."},
new ButtonInfo { name = "Attic Freeze All <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Master.AtticFreezeAll(), toolTip = "Freezes everyone in the room when holding <color=green>trigger</color>."},

new ButtonInfo { name = "Attic Float Gun", method =() => Master.AtticFloatGun(), toolTip = "Makes whoever your hand desires float."},
new ButtonInfo { name = "Attic Float All <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Fun.AtticFloatAll(), toolTip = "Makes everyone in the room float when holding <color=green>trigger</color>."},

new ButtonInfo { name = "Spaz Gamemode <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.SpazGamemode(), toolTip = "Spam changes the gamemode every tenth of a second when holding <color=green>trigger</color>."},
new ButtonInfo { name = "Change Gamemode to Casual", method =() => Overpowered.ChangeGamemode("Casual"), isTogglable = false, toolTip = "Changes the gamemode to casual."},
new ButtonInfo { name = "Change Gamemode to Infection", method =() => Overpowered.ChangeGamemode("Infection"), isTogglable = false, toolTip = "Changes the gamemode to infection."},
new ButtonInfo { name = "Change Gamemode to Hunt", method =() => Overpowered.ChangeGamemode("Hunt"), isTogglable = false, toolTip = "Changes the gamemode to hunt."},
new ButtonInfo { name = "Change Gamemode to Paintbrawl", method =() => Overpowered.ChangeGamemode("Paintbrawl"), isTogglable = false, toolTip = "Changes the gamemode to paintbrawl."},
new ButtonInfo { name = "Change Gamemode to Ambush", method =() => Overpowered.ChangeGamemode("Ambush"), isTogglable = false, toolTip = "Changes the gamemode to ambush."},
new ButtonInfo { name = "Change Gamemode to Ghost Tag", method =() => Overpowered.ChangeGamemode("Ghost"), isTogglable = false, toolTip = "Changes the gamemode to ghost tag."},
new ButtonInfo { name = "Change Gamemode to Guardian", method =() => Overpowered.ChangeGamemode("Guardian"), isTogglable = false, toolTip = "Changes the gamemode to guardian."},
new ButtonInfo { name = "Change Gamemode to Freeze Tag", method =() => Overpowered.ChangeGamemode("FreezeTag"), isTogglable = false, toolTip = "Changes the gamemode to freeze tag."},

new ButtonInfo { name = "Attic Serversided Blocks", method =() => Overpowered.AtticServersidedBlocks(), toolTip = "Lets you spawn and do anything with blocks in any map."},

new ButtonInfo { name = "Change Text Location", displayName = "Change Text Location <color=grey>[</color><color=green>Forest</color><color=grey>]</color>", method =() => Overpowered.ChangeFriendStationPosition(), isTogglable = false, toolTip = "Changes the friend position of where the text spawns."},
new ButtonInfo { name = "Big Emoji <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.BigEmoji(), toolTip = "Spawns a really big emoji at stump when holding <color=green>trigger</color>."},
new ButtonInfo { name = "Black Box <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.BlackScreenAll(), toolTip = "Spawns a really big black emoji when holding <color=green>trigger</color>."},
new ButtonInfo { name = "Transgender Flag <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.TransgenderFlag(), toolTip = "Spawns a transgender flag when holding <color=green>trigger</color>."},
new ButtonInfo { name = "Strobe <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.Strobe(), toolTip = "Spawns a rave when holding <color=green>trigger</color>."},

new ButtonInfo { name = "Advertisement <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.Advertisement(), toolTip = "Spawns a really big advertisement when holding <color=green>trigger</color>."},
new ButtonInfo { name = "Silly Face <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.SillyFace(), toolTip = "Spawns a silly face when holding <color=green>trigger</color>."},
new ButtonInfo { name = "Testicles <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.Testicles(), toolTip = "Spawns male testicles when holding <color=green>trigger</color>."},

new ButtonInfo { name = "Firecracker Spam <color=grey>[</color><color=green>G</color><color=grey>]</color>", method =() => Overpowered.FirecrackerSpam(), toolTip = "Spams firecrackers out of your hand when holding <color=green>grip</color>."},
new ButtonInfo { name = "Firecracker Spray <color=grey>[</color><color=green>G</color><color=grey>]</color>", method =() => Overpowered.FirecrackerSpray(), toolTip = "Sprays firecrackers out of your hand when holding <color=green>grip</color>."},

new ButtonInfo { name = "Firecracker Fountain <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.FirecrackerFountain(), toolTip = "Spams a fountain of firecrackers when holding <color=green>trigger</color>."},
new ButtonInfo { name = "Firecracker Rain <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.FirecrackerRain(), toolTip = "Rains firecrackers when holding <color=green>trigger</color>."},

new ButtonInfo { name = "Firecracker Gun", method =() => Overpowered.FirecrackerGun(), toolTip = "Spams firecrackers at wherever your hand desires."},
new ButtonInfo { name = "Firecracker Airstrike Gun", method =() => Overpowered.FirecrackerAirstrikeGun(), toolTip = "Spams firecrackers down from the heavens at wherever your hand desires."},

new ButtonInfo { name = "Become Firecrackers <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.BecomeFirecrackers(), toolTip = "Turns you into a bunch of firecrackers when holding <color=green>trigger</color>."},

new ButtonInfo { name = "Firecracker Crash Gun", method =() => Overpowered.FirecrackerCrashGun(), toolTip = "Crashes whoever your hand desires with the firecrackers."},
new ButtonInfo { name = "Firecracker Crash All <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.FirecrackerCrashAll(), toolTip = "Crashes everybody in the room when holding <color=green>trigger</color> with the firecrackers."},

new ButtonInfo { name = "Firecracker Instant Crash Gun", method =() => Overpowered.FirecrackerInstantCrashGun(), toolTip = "Crashes whoever your hand desires with the firecrackers."},
new ButtonInfo { name = "Firecracker Instant Crash All <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.FirecrackerInstantCrashAll(), toolTip = "Crashes everybody in the room when holding <color=green>trigger</color> with the firecrackers."},
new ButtonInfo { name = "Repair Kick", method =() => Overpowered.RepairKick(), isTogglable = false, toolTip = "Swaps the target used for kicking, to hopefully repair any kick mods."},
new ButtonInfo { name = "Auto Repair Kick", method =() => Overpowered.AutoRepairKick(), toolTip = "Automatically swaps the target used for kicking, to hopefully repair any kick mods without needing to manually press that button."},

new ButtonInfo { name = "Anti Report <color=grey>[</color><color=green>Kick</color><color=grey>]</color>", method =() => Overpowered.AntiReportKick(), toolTip = "Kicks whoever tries to report you."},
new ButtonInfo { name = "Leaderboard Kick", method =() => Overpowered.LeaderboardKick(), disableMethod =() => Overpowered.DisableLeaderboardKick(), toolTip = "Changes the report button into a kick button."},

new ButtonInfo { name = "Kick Gun", method =() => Overpowered.KickGun(), toolTip = "Kicks whoever your hand desires."},
new ButtonInfo { name = "Kick All <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.KickAll(), toolTip = "Kicks everybody in the lobby when holding <color=green>trigger</color>."},

new ButtonInfo { name = "Crash Gun", method =() => Overpowered.CrashGun(), toolTip = "Crashes whoever your hand desires." },
new ButtonInfo { name = "Crash All <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.CrashAll(), toolTip = "Crashes everyone in the room when holding <color=green>grip</color>." },

new ButtonInfo { name = "Instant Crash Gun", method =() => Overpowered.InstantCrashGun(), toolTip = "Crashes whoever your hand desires instantly." },
new ButtonInfo { name = "Instant Crash All <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.InstantCrashAll(), toolTip = "Crashes everyone in the room instantly when holding <color=green>grip</color>." },

new ButtonInfo { name = "Instant Crank Elves", method =() => Projectile.InstantCrankElf(), disableMethod =() => Projectile.DisableInstantCrankElf(), toolTip = "Makes the elf launcher instantly spawn elves when barely moving the handle." },
new ButtonInfo { name = "Elf Launcher Spam <color=grey>[</color><color=green>G</color><color=grey>]</color>", method =() => Projectile.ElfLauncherSpam(), toolTip = "Spams the elf launcher cosmetic when holding <color=green>grip</color>." },
new ButtonInfo { name = "Elf Gun", method =() => Projectile.ElfGun(), toolTip = "Spams elves wherever your hand desires." },
new ButtonInfo { name = "Elf Annoy Gun", method =() => Projectile.ElfAnnoyGun(), toolTip = "Spams the elf launcher cosmetic around and towards whoever your hand desires." },
new ButtonInfo { name = "Elf Airstrike Gun", method =() => Projectile.ElfAirstrikeGun(), toolTip = "Spams the elf launcher cosmetic above and down towards whoever your hand desires." },

new ButtonInfo { name = "Piece Name Helper", method =() => Fun.PieceNameHelper(), toolTip = "Remove me later."},

new ButtonInfo { name = "Crash Amount", displayName = "Crash Amount <color=grey>[</color><color=green>2</color><color=grey>]</color>", method =() => Settings.CrashAmount(), isTogglable = false, toolTip = "Changes the amount of projectiles the crash mods send."},
new ButtonInfo { name = "Projectile Gun", method =() => Projectile.ProjectileGun(), toolTip = "Acts like the projectile spam, but the projectiles only show up for you and whoever your hand desires." },

new ButtonInfo { name = "Anti Ban", displayName = "Anti Ban <color=grey>[</color><color=red>Risky</color><color=grey>]</color>", method =() => Overpowered.AntiBan(), isTogglable = false, toolTip = "Prevents you from getting banned. This mod is very experimental, if you get banned, I take ZERO responsibility."},
new ButtonInfo { name = "Anti Ban Check", method =() => Overpowered.AntiBanCheck(), isTogglable = false, toolTip = "Tests if the the room is modded or not."},

new ButtonInfo { name = "Set Master", displayName = "Set Master <color=grey>[</color><color=red>Risky</color><color=grey>]</color>", method =() => Overpowered.FastMaster(), isTogglable = false, toolTip = "Sets you as master client."},
new ButtonInfo { name = "Set Master Gun", displayName = "Set Master Gun <color=grey>[</color><color=red>Risky</color><color=grey>]</color>", method =() => Overpowered.SetMasterGun(), toolTip = "Sets whoever your hand desires as master client."},
new ButtonInfo { name = "Auto Set Master", displayName = "Auto Set Master <color=grey>[</color><color=red>Risky</color><color=grey>]</color>", method =() => Experimental.AutoSetMaster(), toolTip = "Sets you as master client when in modded lobbies or when using the anti ban."},

new ButtonInfo { name = "Infection Gamemode", method =() => Overpowered.InfectionGamemode(), isTogglable = false, toolTip = "Sets the gamemode to infection."},
new ButtonInfo { name = "Casual Gamemode", method =() => Overpowered.CasualGamemode(), isTogglable = false, toolTip = "Sets the gamemode to casual."},
new ButtonInfo { name = "Hunt Gamemode", method =() => Overpowered.HuntGamemode(), isTogglable = false, toolTip = "Sets the gamemode to hunt."},
new ButtonInfo { name = "Paintbrawl Gamemode", method =() => Overpowered.PaintbrawlGamemode(), isTogglable = false, toolTip = "Sets the gamemode to paintbrawl."},

new ButtonInfo { name = "Break Network Triggers", method =() => Overpowered.SSDisableNetworkTriggers(), isTogglable = false, toolTip = "Disables network triggers for everyone."},
new ButtonInfo { name = "Trap Stump", method =() => Overpowered.TrapStump(), isTogglable = false, toolTip = "Anyone who enters the stump will be kicked."},

new ButtonInfo { name = "Make Room Private", method =() => Overpowered.MakeRoomPrivate(), isTogglable = false, toolTip = "Makes the room private."},
new ButtonInfo { name = "Make Room Public", method =() => Overpowered.MakeRoomPublic(), isTogglable = false, toolTip = "Makes the room private."},

new ButtonInfo { name = "Lag Gun", method =() => Experimental.LagGun(), toolTip = "Lags whoever your hand desires." },
new ButtonInfo { name = "Lag All <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Experimental.LagAll(), toolTip = "Lags everyone when holding <color=green>trigger</color>." },

new ButtonInfo { name = "Crash Gun", method =() => Experimental.CrashGun(), toolTip = "Crashes whoever your hand desires." },
new ButtonInfo { name = "Crash All <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Experimental.CrashAll(), toolTip = "Crashes everyone when holding <color=green>trigger</color>." },

new ButtonInfo { name = "Change Name Gun", method =() => Experimental.ChangeNameGun(), toolTip = "Changes whoever your hand desires' name to your name. Credits to kman for creating the original method." },
new ButtonInfo { name = "Change Name All <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Experimental.ChangeNameAll(), toolTip = "Changes everyone's name to your name. Credits to kman for creating the original method." },

new ButtonInfo { name = "Destroy Gun", method =() => Overpowered.DestroyGun(), toolTip = "Makes new players not see whoever your hand desires." },
new ButtonInfo { name = "Destroy All", method =() => Overpowered.DestroyAll(), isTogglable = false, toolTip = "Every player that joins after you will not be able to see anyone." },

new ButtonInfo { name = "Acid Self", method =() => Overpowered.AcidSelf(), isTogglable = false, toolTip = "Turns you into acid." },
new ButtonInfo { name = "Acid Gun", method =() => Overpowered.AcidGun(), toolTip = "Turns whoever your hand desires into acid." },
new ButtonInfo { name = "Acid All", method =() => Overpowered.AcidAll(), isTogglable = false, toolTip = "Turns everyone into acid." },

new ButtonInfo { name = "Lag Gun <color=grey>[</color><color=purple>Experimental</color><color=grey>]</color>", method =() => Overpowered.LagGun(), toolTip = "Lags whoever your hand desires." },
new ButtonInfo { name = "Lag All <color=grey>[</color><color=purple>Experimental</color><color=grey>]</color> <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.LagAll(), toolTip = "Lags everyone when holding <color=green>trigger</color>." },

new ButtonInfo { name = "Crash Gun <color=grey>[</color><color=purple>Experimental</color><color=grey>]</color>", method =() => Overpowered.CrashGun(), toolTip = "Crashes whoever your hand desires." },
new ButtonInfo { name = "Crash All <color=grey>[</color><color=purple>Experimental</color><color=grey>]</color> <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.CrashAll(), toolTip = "Crashes everyone when holding <color=green>trigger</color>." },

new ButtonInfo { name = "Unacid Self", method =() => Fun.UnacidSelf(), isTogglable = false, toolTip = "Unturns you into acid." },
new ButtonInfo { name = "Unacid Gun", method =() => Fun.UnacidGun(), toolTip = "Unturns whoever your hand desires into acid." },
new ButtonInfo { name = "Unacid All", method =() => Fun.UnacidAll(), isTogglable = false, toolTip = "Unturns everyone into acid." },

new ButtonInfo { name = "Anti Report <color=grey>[</color><color=green>Lag</color><color=grey>]</color>", method =() => Safety.AntiReportLag(), toolTip = "Lags whoever comes near your report button."},
new ButtonInfo { name = "Anti Report <color=grey>[</color><color=green>Crash</color><color=grey>]</color>", method =() => Safety.AntiReportCrash(), toolTip = "Crashes whoever comes near your report button."}

new ButtonInfo { name = "Crash Gun", method =() => Overpowered.CrashGun(), toolTip = "Crashes or lags whoever your hand desires." },
new ButtonInfo { name = "Crash All <color=grey>[</color><color=green>T</color><color=grey>]</color>", method =() => Overpowered.CrashAll(), toolTip = "Crashes every quest player, and lags/crashes every steam player when holding <color=green>trigger</color>" },
new ButtonInfo { name = "Random Color Snowballs", enableMethod =() => Projectile.RandomColorSnowballs(), disableMethod =() => Projectile.NoRandomColorSnowballs(), toolTip = "Makes your snowballs random colors." },
new ButtonInfo { name = "Black Snowballs", enableMethod =() => Projectile.BlackSnowballs(), disableMethod =() => Projectile.FixBlackSnowballs(), toolTip = "Makes your snowballs black." },

new ButtonInfo { name = "Lag Gun", method =() => Overpowered.BubbleGun(), toolTip = "Spawns a massive bubble which lags whoever your hand desires." },
new ButtonInfo { name = "Lag All", method =() => Overpowered.BubbleAll(), toolTip = "Spawns a massive bubble which lags everyone." },

new ButtonInfo { name = "Break Bug", method =() => Fun.BreakBug(), isTogglable = false, toolTip = "Breaks the bug." },
new ButtonInfo { name = "Break Bat", method =() => Fun.BreakBat(), isTogglable = false, toolTip = "Breaks the bat." },

new ButtonInfo { name = "Steal Bug", method =() => Fun.StealBug(), toolTip = "Steals the bug." },
new ButtonInfo { name = "Steal Bat", method =() => Fun.StealBat(), toolTip = "Steals the bat." },

new ButtonInfo { name = "Spaz Voice", method =() => Fun.SpazVoice(), disableMethod =() => Fun.UnspazVoice(), toolTip = "Spazzes your voice out. Only works with monke speak on."},

new ButtonInfo { name = "Acid Self", method =() => Basement.SodaSelf(), isTogglable = false, toolTip = "Turns you into soda."},
new ButtonInfo { name = "Unacid Self", method =() => Basement.UnsodaSelf(), isTogglable = false, toolTip = "Turns you not into soda."},

new ButtonInfo { name = "Grab Train", method =() => Fun.GrabTrain(), toolTip = "Puts the train in your hand." },
new ButtonInfo { name = "Train Gun", method =() => Fun.TrainGun(), toolTip = "Moves the train to wherever your hand desires." },
new ButtonInfo { name = "Destroy Train", method =() => Fun.DestroyTrain(), isTogglable = false, toolTip = "Sends the train to hell." },
new ButtonInfo { name = "Slow Train", enableMethod =() => Fun.SlowTrain(), disableMethod =() => Fun.FixTrain(), toolTip = "Makes the train slower." },
new ButtonInfo { name = "Fast Train", enableMethod =() => Fun.FastTrain(), disableMethod =() => Fun.FixTrain(), toolTip = "Makes the train faster." },

new ButtonInfo { name = "Sting Self", method =() => Fun.StingSelf(), isTogglable = false, toolTip = "Makes the bees attack you."},
new ButtonInfo { name = "Sting Gun", method =() => Fun.StingGun(), toolTip = "Makes the bees attack whoever your hand desires."},
new ButtonInfo { name = "Sting All", method =() => Fun.StingAll(), toolTip = "Makes the bees attack everyone."},

new ButtonInfo { name = "Remove Christmas Lights", enableMethod =() => Tag.EnableRemoveChristmasLights(), disableMethod =() => Tag.DisableRemoveChristmasLights(), toolTip = "Removes lights, good for walls."},
new ButtonInfo { name = "Remove Winter Decorations", enableMethod =() => Tag.EnableRemoveChristmasDecorations(), disableMethod =() => Tag.DisableRemoveChristmasDecorations(), toolTip = "Removes snowmen and such, good for anyone but very obvious."},
new ButtonInfo { name = "Projectile Bomb <color=grey>[</color><color=green>A</color><color=grey>]</color>", method =() => Projectile.ProjectileBomb(), disableMethod =() => Projectile.DisableProjectileBomb(), toolTip = "Acts like C4, but instead of launching you, it spawns 5 projectiles in random directions." },

new ButtonInfo { name = "Gorilla Voice <color=grey>[</color><color=green>A</color><color=grey>]</color>", method =() => Fun.GorillaVoice(), toolTip = "Turns your voice into the gorilla voice when holding <color=green>A</color>."},
new ButtonInfo { name = "Spam Eat Honey Comb", method =() => Fun.HoneycombSpam(), toolTip = "Spam eats the honey comb when holding <color=green>grip</color>."},

new ButtonInfo { name = "Remove Self from Leaderboard", method =() => Overpowered.RemoveSelfFromLeaderboard(), isTogglable = false, toolTip = "Removes yourself from the leaderboard." },

new ButtonInfo { name = "Start Moon Event", method =() => Overpowered.StartMoonEvent(), isTogglable = false, toolTip = "Starts the moon event."},
new ButtonInfo { name = "End Moon Event", method =() => Overpowered.EndMoonEvent(), isTogglable = false, toolTip = "Ends the moon event."},
new ButtonInfo { name = "Spaz Moon Event", method =() => Overpowered.FlashScreen(), toolTip = "Spazzes out the moon event."},

new ButtonInfo { name = "Spawn Red Lucy", method =() => Fun.SpawnRedLucy(), isTogglable = false, toolTip = "Summons the red Lucy in forest." },
new ButtonInfo { name = "Spawn Blue Lucy", method =() => Fun.SpawnBlueLucy(), isTogglable = false, toolTip = "Summons the blue Lucy in forest." },
new ButtonInfo { name = "Despawn Lucy", method =() => Fun.DespawnLucy(), isTogglable = false, toolTip = "Despawns lucy in forest." },
new ButtonInfo { name = "Spaz Lucy", method =() => Fun.SpazLucy(), toolTip = "Gives lucy a seizure." },

new ButtonInfo { name = "Lucy Chase Self", method =() => Overpowered.LucyChaseSelf(), isTogglable = false, toolTip = "Makes lucy chase you." },
new ButtonInfo { name = "Lucy Chase Gun", method =() => Fun.LucyChaseGun(), toolTip = "Makes lucy chase whoever your hand desires." },

new ButtonInfo { name = "Lucy Attack Self", method =() => Overpowered.LucyAttackSelf(), isTogglable = false, toolTip = "Makes lucy attack you." },
new ButtonInfo { name = "Lucy Attack Gun", method =() => Fun.LucyAttackGun(), toolTip = "Makes lucy attack whoever your hand desires." },
new ButtonInfo { name = "Annoying Lucy", method =() => Fun.AnnoyingLucy(), toolTip = "Makes lucy really annoying, by attacking everyone and making sounds of the bells." },

new ButtonInfo { name = "Fast Lucy", method =() => Fun.FastLucy(), toolTip = "Makes lucy become really fast." },
new ButtonInfo { name = "Slow Lucy", method =() => Fun.SlowLucy(), toolTip = "Makes lucy become really slow." },
new ButtonInfo { name = "Anti Lucy", enableMethod =() => LucyRise.enabled = true, disableMethod =() => LucyRise.enabled = false, toolTip = "Prevents lucy from moving you."},
new ButtonInfo { name = "Disable Lucy",  enableMethod =() => LucyChaser.enabled = true, disableMethod =() => LucyChaser.enabled = false, toolTip = "Prevents lucy from spawning."},
new ButtonInfo { name = "Anti Lurker", enableMethod =() => LurkerStates.enabled = true, method = Safety.AntiLurker, disableMethod =() => LurkerStates.enabled = false, toolTip = "Prevents the lurker ghost from possessing you."},
new ButtonInfo { name = "Kick on Grab", postMethod =() => Overpowered.TowardsPositionOnGrab(new Vector3(-71.33718f, 101.4977f, -93.09029f)), disableMethod =() => References.LocalRig.enabled = true, toolTip = "Kicks the player when they grab you." },
new ButtonInfo { name = "Crash on Grab", postMethod =() => Overpowered.DirectionOnGrab(new Vector3(10000, 10000, 10000)), disableMethod =() => References.LocalRig.enabled = true, toolTip = "Crashes the player when they grab you." },
new ButtonInfo { name = "Destroy on Grab", postMethod =() => Overpowered.DirectionOnGrab(new Vector3(1f, -1f, 1f)), disableMethod =() => References.LocalRig.enabled = true, toolTip = "Destroys the player when they grab you." },
new ButtonInfo { name = "Obliterate on Grab", postMethod =() => Overpowered.DirectionOnGrab(Vector3.up), disableMethod =() => References.LocalRig.enabled = true, toolTip = "Obliterates the player when they grab you." },
new ButtonInfo { name = "Towards Point on Grab Gun", postMethod = Overpowered.TowardsPointOnGrab, disableMethod = Overpowered.DisableTowardsPointOnGrab, toolTip = "Sends the player to your target position when they grab you." },
 */

